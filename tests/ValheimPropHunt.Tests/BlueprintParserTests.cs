using System;
using System.Globalization;
using System.IO;
using System.Threading;
using ValheimPropHunt.Arena;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class BlueprintParserTests
    {
        [Fact]
        public void Parse_MetadataAndNineColumnRows_ParsesCorrectly()
        {
            const string bp = @"
#Name:Mini Test Arena
#Creator:Tester
#Description:Unit test arena
#Category:PropHunt
#CenterPiece:stone_floor_2x2
#SnapPoints
4;0.2;-2;0;0;0;1;HiderSpawn
-4;0.2;2;SeekerSpawn
#Pieces
stone_floor_2x2;Building;0;0;0;0;0;0;1
Barrel;Furniture;1.5;0.1;-2.25;0;0.7071068;0;0.7071068
";

            BlueprintDefinition def = BlueprintParser.Parse(bp);

            Assert.Equal("Mini Test Arena", def.Name);
            Assert.Equal("Tester", def.Creator);
            Assert.Equal("Unit test arena", def.Description);
            Assert.Equal("PropHunt", def.Category);
            Assert.Equal("stone_floor_2x2", def.CenterPiece);

            Assert.Equal(2, def.SnapPoints.Count);
            Assert.True(def.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSnap));
            Assert.Equal(4f, hiderSnap.Position.X, 3);
            Assert.True(def.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSnap));
            Assert.Equal(-4f, seekerSnap.Position.X, 3);

            Assert.Equal(2, def.Pieces.Count);
            BlueprintPiece barrel = def.Pieces[1];
            Assert.Equal("Barrel", barrel.Prefab);
            Assert.Equal("Furniture", barrel.Category);
            Assert.Equal(1.5f, barrel.Position.X, 3);
            Assert.Equal(0.1f, barrel.Position.Y, 3);
            Assert.Equal(-2.25f, barrel.Position.Z, 3);
            Assert.Equal(0.7071068f, barrel.Rotation.Y, 5);
            Assert.Equal(1f, barrel.Scale.X, 3);
            Assert.Equal(1f, barrel.Chance, 3);
            Assert.Equal(string.Empty, barrel.ChanceGroup);
            Assert.Equal(9, barrel.ColumnCount);
        }

        [Fact]
        public void Parse_FifteenColumnRowsAndChanceGroups_ParsesScaleChanceAndGroup()
        {
            const string bp = @"
#Name:Fifteen Col Test
#Pieces
Barrel;Furniture;2;0;3;0;0;0;1;infoTag;1.25;1.5;1.25;0.5_a;a
piece_chest_wood;Furniture;2;0;3;0;0;0;1;;1;1;1;0.5_a;
piece_stool;Furniture;-1;0;1;0;0;0;1;;1;1;1;0.25;b
";

            BlueprintDefinition def = BlueprintParser.Parse(bp);

            Assert.Equal(3, def.Pieces.Count);

            BlueprintPiece first = def.Pieces[0];
            Assert.Equal(15, first.ColumnCount);
            Assert.Equal("infoTag", first.AdditionalInfo);
            Assert.Equal(1.25f, first.Scale.X, 3);
            Assert.Equal(1.5f, first.Scale.Y, 3);
            Assert.Equal(1.25f, first.Scale.Z, 3);
            Assert.Equal(0.5f, first.Chance, 3);
            Assert.Equal("a", first.ChanceGroup);

            BlueprintPiece second = def.Pieces[1];
            Assert.Equal(0.5f, second.Chance, 3);
            Assert.Equal("a", second.ChanceGroup);

            BlueprintPiece third = def.Pieces[2];
            Assert.Equal(0.25f, third.Chance, 3);
            Assert.Equal("b", third.ChanceGroup);
        }

        [Fact]
        public void ResolvePieces_MutuallyExclusiveGroup_SpawnsAtMostOneMemberAndVariesAcrossSeeds()
        {
            const string bp = @"
#Name:Exclusive Group Test
#Pieces
stone_floor_2x2;Building;0;0;0;0;0;0;1
Barrel;Furniture;1;0;1;0;0;0;1;;1;1;1;0.5_a;a
piece_chest_wood;Furniture;1;0;1;0;0;0;1;;1;1;1;0.5_a;a
";

            BlueprintDefinition def = BlueprintParser.Parse(bp);

            int barrelCount = 0;
            int chestCount = 0;

            for (int seed = 0; seed < 50; seed++)
            {
                var resolved = BlueprintParser.ResolvePieces(def, new Random(seed));
                Assert.Equal(2, resolved.Count);
                Assert.Equal("stone_floor_2x2", resolved[0].Prefab);

                bool hasBarrel = resolved[1].Prefab == "Barrel";
                bool hasChest = resolved[1].Prefab == "piece_chest_wood";
                Assert.True(hasBarrel ^ hasChest);

                if (hasBarrel) barrelCount++;
                if (hasChest) chestCount++;
            }

            Assert.True(barrelCount > 0, "Expected Barrel to win at least once across 50 seeds.");
            Assert.True(chestCount > 0, "Expected piece_chest_wood to win at least once across 50 seeds.");
        }

        [Fact]
        public void Parse_DefaultTavernCourtyardBlueprint_ParsesCleanlyWithSpawnsAndProps()
        {
            string repoRoot = FindRepoRoot();
            string bpPath = Path.Combine(
                repoRoot,
                "src",
                "ValheimPropHunt",
                "Arena",
                "DefaultArenas",
                "TavernCourtyard.blueprint");

            Assert.True(File.Exists(bpPath), $"Missing TavernCourtyard.blueprint at {bpPath}");

            BlueprintDefinition def = BlueprintParser.ParseFile(bpPath);

            Assert.Equal("Tavern Courtyard", def.Name);
            Assert.True(def.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSpawn));
            Assert.True(def.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSpawn));
            Assert.NotEqual(hiderSpawn.Position.X, seekerSpawn.Position.X);
            Assert.True(def.Pieces.Count >= 180);

            var resolved = BlueprintParser.ResolvePieces(def, new Random(42));
            Assert.Contains(resolved, p => p.Prefab == "stone_floor_2x2");
            Assert.Contains(resolved, p => p.Prefab == "stone_wall_4x2");
            Assert.Contains(resolved, p => p.Prefab == "piece_chest_barrel");
            Assert.Contains(resolved, p => p.Prefab == "forge");
        }

        [Theory]
        [InlineData("TavernCourtyard.blueprint", "Tavern Courtyard")]
        [InlineData("BlackForestOutpost.blueprint", "Black Forest Outpost")]
        [InlineData("VikingMeadhall.blueprint", "Viking Meadhall")]
        [InlineData("MountainKeep.blueprint", "Mountain Keep")]
        [InlineData("DvergrDockyard.blueprint", "Dvergr Dockyard")]
        public void Parse_AllFiveDefaultArenaBlueprints_ResolveCleanlyAcrossSeeds(string fileName, string expectedName)
        {
            string repoRoot = FindRepoRoot();
            string bpPath = Path.Combine(
                repoRoot,
                "src",
                "ValheimPropHunt",
                "Arena",
                "DefaultArenas",
                fileName);

            Assert.True(File.Exists(bpPath), $"Missing {fileName} at {bpPath}");
            BlueprintDefinition def = BlueprintParser.ParseFile(bpPath);
            Assert.Equal(expectedName, def.Name);

            var resolvedA = BlueprintParser.ResolvePieces(def, new Random(10));
            var resolvedB = BlueprintParser.ResolvePieces(def, new Random(20));
            Assert.True(resolvedA.Count > 150);
            Assert.Equal(resolvedA.Count, resolvedB.Count);
        }

        [Fact]
        public void Parse_UnderNonDotDecimalCulture_UsesInvariantDecimals()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

                const string bp = @"
#Pieces
Barrel;Misc;1.25;-2.5;3.75;0;0.7071068;0;0.7071068;;1.5;2.5;0.5;0.75_g;g
";
                BlueprintDefinition def = BlueprintParser.Parse(bp);

                Assert.Equal(1, def.Pieces.Count);
                Assert.Equal(1.25f, def.Pieces[0].Position.X, 3);
                Assert.Equal(-2.5f, def.Pieces[0].Position.Y, 3);
                Assert.Equal(3.75f, def.Pieces[0].Position.Z, 3);
                Assert.Equal(1.5f, def.Pieces[0].Scale.X, 3);
                Assert.Equal(0.75f, def.Pieces[0].Chance, 3);
                Assert.Equal("g", def.Pieces[0].ChanceGroup);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Fact]
        public void Parse_MalformedInputs_ThrowsExpectedExceptions()
        {
            Assert.Throws<ArgumentNullException>(() => BlueprintParser.Parse(null));
            Assert.Throws<ArgumentException>(() => BlueprintParser.ParseFile("   "));
            Assert.Throws<FormatException>(() => BlueprintParser.Parse("#Pieces\nBarrel;Misc;1;2;3;0;0;0\n"));
            Assert.Throws<FormatException>(() => BlueprintParser.Parse("#Pieces\n;Misc;1;2;3;0;0;0;1\n"));
            Assert.Throws<FormatException>(() => BlueprintParser.Parse("#Pieces\nBarrel;Misc;not_a_float;2;3;0;0;0;1\n"));
            Assert.Throws<FormatException>(() => BlueprintParser.Parse("#SnapPoints\n1;2\n"));
        }

        [Fact]
        public void Parse_FifteenColumnWithEmptyOptionalColumns_DefaultsScaleChanceAndGroup()
        {
            const string bp = @"
#Pieces
Barrel;;0;0;0;0;0;0;1;;;;;;
";
            BlueprintDefinition def = BlueprintParser.Parse(bp);

            Assert.Equal(1, def.Pieces.Count);
            BlueprintPiece piece = def.Pieces[0];
            Assert.Equal(15, piece.ColumnCount);
            Assert.Equal(string.Empty, piece.AdditionalInfo);
            Assert.Equal(1f, piece.Scale.X, 3);
            Assert.Equal(1f, piece.Scale.Y, 3);
            Assert.Equal(1f, piece.Scale.Z, 3);
            Assert.Equal(1f, piece.Chance, 3);
            Assert.Equal(string.Empty, piece.ChanceGroup);
        }

        [Fact]
        public void ResolvePieces_ChanceGroupSummingLessThanOne_AllowsNoSpawn()
        {
            const string bp = @"
#Pieces
Barrel;Misc;0;0;0;0;0;0;1;;1;1;1;0.2_a;a
piece_stool;Misc;0;0;0;0;0;0;1;;1;1;1;0.2_a;a
";
            BlueprintDefinition def = BlueprintParser.Parse(bp);

            int noneCount = 0;
            int singleCount = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var resolved = BlueprintParser.ResolvePieces(def, new Random(seed));
                Assert.True(resolved.Count <= 1, "Exclusive group must never spawn multiple entries.");
                if (resolved.Count == 0) noneCount++;
                else singleCount++;
            }

            Assert.True(noneCount > 0, "Expected sub-1.0 chance group to occasionally spawn nothing.");
            Assert.True(singleCount > 0, "Expected sub-1.0 chance group to occasionally spawn one prop.");
        }

        [Fact]
        public void ResolvePieces_ChanceGroupSummingGreaterThanOne_NormalizesAndAlwaysSpawnsOne()
        {
            const string bp = @"
#Pieces
Barrel;Misc;0;0;0;0;0;0;1;;1;1;1;0.8_a;a
piece_stool;Misc;0;0;0;0;0;0;1;;1;1;1;0.8_a;a
";
            BlueprintDefinition def = BlueprintParser.Parse(bp);

            int barrelCount = 0;
            int stoolCount = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var resolved = BlueprintParser.ResolvePieces(def, new Random(seed));
                Assert.Equal(1, resolved.Count);
                if (resolved[0].Prefab == "Barrel") barrelCount++;
                else if (resolved[0].Prefab == "piece_stool") stoolCount++;
            }

            Assert.True(barrelCount > 50, $"Expected Barrel to win roughly half of rolls, got {barrelCount}.");
            Assert.True(stoolCount > 50, $"Expected piece_stool to win roughly half of rolls, got {stoolCount}.");
        }

        [Fact]
        public void Parse_NaNOrInfinityFloats_ThrowsFormatException()
        {
            Assert.Throws<FormatException>(() =>
                BlueprintParser.Parse("#Pieces\nBarrel;Misc;NaN;0;0;0;0;0;1\n"));
            Assert.Throws<FormatException>(() =>
                BlueprintParser.Parse("#Pieces\nBarrel;Misc;0;Infinity;0;0;0;0;1\n"));
            Assert.Throws<FormatException>(() =>
                BlueprintParser.Parse("#Pieces\nBarrel;Misc;0;0;0;0;0;0;1;;-Infinity;1;1;1;\n"));
            Assert.Throws<FormatException>(() =>
                BlueprintParser.Parse("#Pieces\nBarrel;Misc;0;0;0;0;0;0;1;;1;1;1;NaN_a;a\n"));
            Assert.Throws<FormatException>(() =>
                BlueprintParser.Parse("#Pieces\nBarrel;Misc;0;0;0;0;0;0;1;;1;1;1;Infinity_a;a\n"));
        }
        [Fact]
        public void Parse_PlanBuildTerrainSection_IsCleanlySkipped()
        {
            const string bp = @"
#Name:PlanBuild With Terrain
#Creator:PlanBuild
#SnapPoints
4;0.2;0;0;0;0;1;HiderSpawn
-4;0.2;0;0;0;0;1;SeekerSpawn
#Terrain
Circle;0;0;8;Flatten;0;0;0
Square;2;2;4;Paint;Paved;0;0
#Pieces
stone_floor_2x2;Building;0;0;0;0;0;0;1
piece_chest_barrel;Furniture;1;0;1;0;0;0;1
#Terrain
Circle;5;5;3;Raise;1.5;0;0
";

            BlueprintDefinition def = BlueprintParser.Parse(bp);

            Assert.Equal("PlanBuild With Terrain", def.Name);
            Assert.Equal(2, def.SnapPoints.Count);
            Assert.Equal(2, def.Pieces.Count);
            Assert.Equal("stone_floor_2x2", def.Pieces[0].Prefab);
            Assert.Equal("piece_chest_barrel", def.Pieces[1].Prefab);
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln walking up from test directory.");
        }
    }
}
