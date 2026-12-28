using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using ValheimPropHunt.Arena;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class ArenaCaptureTests
    {
        [Theory]
        [InlineData(null, "CapturedBase")]
        [InlineData("", "CapturedBase")]
        [InlineData("   ", "CapturedBase")]
        [InlineData("///...***", "CapturedBase")]
        [InlineData("../../etc/passwd", "etcpasswd")]
        [InlineData("..\\..\\Windows\\System32", "WindowsSystem32")]
        [InlineData("  My Viking Village!  ", "My_Viking_Village")]
        [InlineData("Meadows_Keep-01", "Meadows_Keep-01")]
        [InlineData("A   B\tC", "A_B_C")]
        public void SanitizeArenaName_CleansPathTraversalSpacesAndFallbacks(string raw, string expected)
        {
            string actual = BlueprintParser.SanitizeArenaName(raw);
            Assert.Equal(expected, actual);
            Assert.DoesNotContain("/", actual);
            Assert.DoesNotContain("\\", actual);
            Assert.DoesNotContain("..", actual);
            Assert.True(actual.Length <= 40);
        }

        [Fact]
        public void SanitizeArenaName_TruncatesOverFortyCharactersCleanly()
        {
            string veryLong = new string('A', 38) + "_ExtraLongSuffix";
            string actual = BlueprintParser.SanitizeArenaName(veryLong);

            Assert.True(actual.Length <= 40, $"Expected <= 40 chars, got {actual.Length}.");
            Assert.StartsWith(new string('A', 38), actual);
            Assert.False(actual.EndsWith("_", StringComparison.Ordinal));
        }

        [Fact]
        public void SerializeAndParse_FullDefinition_RoundTripsExactlyIncludingCultureInvariantDecimals()
        {
            var original = new BlueprintDefinition
            {
                Name = "Captured Village",
                Creator = "VikingHost",
                Description = "Custom sky arena with scale and chance groups",
                Category = "PropHuntArena",
                CenterPiece = "stone_floor_2x2"
            };

            original.SnapPoints.Add(new BlueprintSnapPoint
            {
                Name = "HiderSpawn",
                Position = new BlueprintVector3(9.5f, 0.25f, -3.25f),
                Rotation = new BlueprintQuaternion(0f, -0.7071068f, 0f, 0.7071068f)
            });
            original.SnapPoints.Add(new BlueprintSnapPoint
            {
                Name = "SeekerSpawn",
                Position = new BlueprintVector3(-9.5f, 0.25f, 1.5f),
                Rotation = new BlueprintQuaternion(0f, 0.7071068f, 0f, 0.7071068f)
            });

            original.Pieces.Add(new BlueprintPiece
            {
                Prefab = "stone_floor_2x2",
                Category = "Building",
                Position = new BlueprintVector3(-3f, -0.05f, 5f),
                Rotation = BlueprintQuaternion.Identity,
                AdditionalInfo = "baseplate",
                Scale = BlueprintVector3.One,
                Chance = 1f,
                ChanceGroup = string.Empty
            });
            original.Pieces.Add(new BlueprintPiece
            {
                Prefab = "piece_chest_barrel",
                Category = "Furniture",
                Position = new BlueprintVector3(2.25f, 0.1f, -4.75f),
                Rotation = new BlueprintQuaternion(0f, 0.3826834f, 0f, 0.9238795f),
                AdditionalInfo = "slotA",
                Scale = new BlueprintVector3(1.25f, 1.5f, 1.25f),
                Chance = 0.5f,
                ChanceGroup = "barrelGroup"
            });
            original.Pieces.Add(new BlueprintPiece
            {
                Prefab = "wood_stack",
                Category = "Misc",
                Position = new BlueprintVector3(-4.5f, 0f, -2.5f),
                Rotation = BlueprintQuaternion.Identity,
                Scale = new BlueprintVector3(0.8f, 1f, 0.9f),
                Chance = 0.75f,
                ChanceGroup = string.Empty
            });

            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

                string text = BlueprintParser.Serialize(original);
                BlueprintDefinition parsed = BlueprintParser.Parse(text);

                Assert.Equal(original.Name, parsed.Name);
                Assert.Equal(original.Creator, parsed.Creator);
                Assert.Equal(original.Description, parsed.Description);
                Assert.Equal(original.Category, parsed.Category);
                Assert.Equal(original.CenterPiece, parsed.CenterPiece);

                Assert.Equal(2, parsed.SnapPoints.Count);
                Assert.True(parsed.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hider));
                Assert.Equal(9.5f, hider.Position.X, 4);
                Assert.Equal(0.25f, hider.Position.Y, 4);
                Assert.Equal(-3.25f, hider.Position.Z, 4);
                Assert.Equal(-0.7071068f, hider.Rotation.Y, 5);

                Assert.True(parsed.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seeker));
                Assert.Equal(-9.5f, seeker.Position.X, 4);
                Assert.Equal(1.5f, seeker.Position.Z, 4);

                Assert.Equal(3, parsed.Pieces.Count);
                Assert.All(parsed.Pieces, p => Assert.Equal(15, p.ColumnCount));

                BlueprintPiece barrel = parsed.Pieces[1];
                Assert.Equal("piece_chest_barrel", barrel.Prefab);
                Assert.Equal("Furniture", barrel.Category);
                Assert.Equal("slotA", barrel.AdditionalInfo);
                Assert.Equal(2.25f, barrel.Position.X, 4);
                Assert.Equal(0.1f, barrel.Position.Y, 4);
                Assert.Equal(-4.75f, barrel.Position.Z, 4);
                Assert.Equal(1.25f, barrel.Scale.X, 4);
                Assert.Equal(1.5f, barrel.Scale.Y, 4);
                Assert.Equal(1.25f, barrel.Scale.Z, 4);
                Assert.Equal(0.5f, barrel.Chance, 4);
                Assert.Equal("barrelGroup", barrel.ChanceGroup);

                BlueprintPiece woodStack = parsed.Pieces[2];
                Assert.Equal(0.75f, woodStack.Chance, 4);
                Assert.Equal(string.Empty, woodStack.ChanceGroup);
                Assert.Equal(0.8f, woodStack.Scale.X, 4);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Fact]
        public void BuildCapturedArenaDefinition_MockVillage_FillsCourtyardGapsWrapsPerimeterAndPlacesValidSpawns()
        {
            // Mock player village: two small wood buildings separated by an outdoor dirt courtyard gap.
            var captured = new List<BlueprintPiece>();

            // West house floor & walls around X in [-9..-5], Z in [-3..1]
            for (int x = -9; x <= -5; x += 2)
            {
                for (int z = -3; z <= 1; z += 2)
                {
                    captured.Add(MakePiece("wood_floor", "Building", x, 0f, z));
                }
            }

            captured.Add(MakePiece("woodwall", "Building", -10f, 1f, -1f));
            captured.Add(MakePiece("piece_chest_wood", "Furniture", -7f, 0f, -1f));
            captured.Add(MakePiece("bed", "Furniture", -7f, 0f, 1f));

            // East workshop floor & props around X in [5..9], Z in [-1..3] (leaving outdoor gap in X in [-3..3])
            for (int x = 5; x <= 9; x += 2)
            {
                for (int z = -1; z <= 3; z += 2)
                {
                    captured.Add(MakePiece("wood_floor", "Building", x, 0f, z));
                }
            }

            captured.Add(MakePiece("forge", "Crafting", 7f, 0f, 1f));
            captured.Add(MakePiece("piece_chest_barrel", "Furniture", 6f, 0f, -1f));
            captured.Add(MakePiece("wood_floor", "Building", 7f, 3f, 1f)); // second-story loft

            BlueprintDefinition def = BlueprintParser.BuildCapturedArenaDefinition(
                "Viking Village!!",
                "HostPlayer",
                captured);

            Assert.Equal("Viking_Village", def.Name);
            Assert.Equal("HostPlayer", def.Creator);
            Assert.Equal("PropHuntArena", def.Category);

            // Verify every captured piece is preserved.
            Assert.Contains(def.Pieces, p => p.Prefab == "forge");
            Assert.Contains(def.Pieces, p => p.Prefab == "bed");
            Assert.Contains(def.Pieces, p => p.Prefab == "piece_chest_barrel");

            // Extract perimeter bounds from generated wall pieces.
            var wallPieces = def.Pieces
                .Where(p => p.Prefab == "stone_wall_4x2" || p.Prefab == "stone_wall_2x1")
                .ToList();
            Assert.NotEmpty(wallPieces);

            int minX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Min(p => p.Position.X));
            int maxX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Max(p => p.Position.X));
            int minZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Min(p => p.Position.Z));
            int maxZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Max(p => p.Position.Z));

            Assert.True(minX % 2 == 0 && maxX % 2 == 0 && minZ % 2 == 0 && maxZ % 2 == 0, "Bounds must snap to even multiples of 2m.");
            Assert.True((maxX - minX) >= 20 && (maxZ - minZ) >= 20, "Courtyard must be at least 20m x 20m.");
            Assert.True(minX >= -46 && maxX <= 46 && minZ >= -46 && maxZ <= 46, "Bounds must stay within 46m half-extent.");

            // 1. Verify solid floor coverage across the ENTIRE courtyard including the outdoor gap (X in [-3..3]).
            var groundFloors = def.Pieces
                .Where(p => BlueprintParser.IsFloorLikePrefab(p.Prefab) && p.Position.Y >= -0.6f && p.Position.Y <= 0.6f)
                .ToList();

            for (int gx = minX + 1; gx <= maxX - 1; gx += 2)
            {
                for (int gz = minZ + 1; gz <= maxZ - 1; gz += 2)
                {
                    bool covered = groundFloors.Any(f =>
                    {
                        float dx = f.Position.X - gx;
                        float dz = f.Position.Z - gz;
                        return (dx * dx + dz * dz) <= (1.6f * 1.6f);
                    });
                    Assert.True(covered, $"Floor gap detected at courtyard grid cell ({gx}, {gz}).");
                }
            }

            // Outdoor courtyard center (0, 0) must have a generated stone_floor_2x2 at Y = -0.05f.
            Assert.Contains(
                def.Pieces,
                p => p.Prefab == "stone_floor_2x2" &&
                     Math.Abs(p.Position.Y - (-0.05f)) < 0.001f &&
                     Math.Abs(p.Position.X) <= 1.5f &&
                     Math.Abs(p.Position.Z) <= 1.5f);

            // 2. Verify gap-free 8m-tall perimeter enclosure along all 4 walls and all 4 corners.
            AssertPerimeterGapFree(def.Pieces, minX, maxX, minZ, maxZ);

            // 3. Verify HiderSpawn and SeekerSpawn exist >= 12m apart on clear floor tiles facing inward.
            Assert.True(def.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSpawn));
            Assert.True(def.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSpawn));

            float spawnDx = hiderSpawn.Position.X - seekerSpawn.Position.X;
            float spawnDz = hiderSpawn.Position.Z - seekerSpawn.Position.Z;
            float spawnDist = (float)Math.Sqrt(spawnDx * spawnDx + spawnDz * spawnDz);
            Assert.True(spawnDist >= 12f, $"Expected spawns >= 12m apart, got {spawnDist:F2}m.");

            AssertSpawnInsideAndSupported(hiderSpawn, minX, maxX, minZ, maxZ, groundFloors);
            AssertSpawnInsideAndSupported(seekerSpawn, minX, maxX, minZ, maxZ, groundFloors);
            AssertFacingTowardOrigin(hiderSpawn);
            AssertFacingTowardOrigin(seekerSpawn);

            // 4. Verify serialized output parses cleanly back into an equivalent blueprint.
            string serialized = BlueprintParser.Serialize(def);
            BlueprintDefinition reparsed = BlueprintParser.Parse(serialized);
            Assert.Equal(def.Name, reparsed.Name);
            Assert.Equal(def.Pieces.Count, reparsed.Pieces.Count);
            Assert.Equal(2, reparsed.SnapPoints.Count);
        }

        [Fact]
        public void BuildCapturedArenaDefinition_NonMultipleOfFourEdgeLength_SealsPerimeterWithZeroGaps()
        {
            // Pieces spanning X in [-6, 8] -> padded [-10, 12] -> width 22m (not divisible by 4m!).
            var captured = new List<BlueprintPiece>
            {
                MakePiece("wood_floor", "Building", -6f, 0f, -6f),
                MakePiece("wood_floor", "Building", 8f, 0f, 8f)
            };

            BlueprintDefinition def = BlueprintParser.BuildCapturedArenaDefinition("OddSpanBase", "Tester", captured);

            var wallPieces = def.Pieces
                .Where(p => p.Prefab == "stone_wall_4x2" || p.Prefab == "stone_wall_2x1")
                .ToList();

            int minX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Min(p => p.Position.X));
            int maxX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Max(p => p.Position.X));
            int minZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Min(p => p.Position.Z));
            int maxZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Max(p => p.Position.Z));

            Assert.Equal(22, maxX - minX);
            Assert.Equal(22, maxZ - minZ);
            Assert.Contains(wallPieces, p => p.Prefab == "stone_wall_2x1");

            AssertPerimeterGapFree(def.Pieces, minX, maxX, minZ, maxZ);
        }

        [Fact]
        public void BuildCapturedArenaDefinition_UnalignedFloorsAnd1x1Tiles_HasZeroSkyVoidGaps()
        {
            // Regression test: unaligned 2x2 wood_floor, rotated floor, and wood_floor_1x1 tiles must
            // NEVER cause adjacent 2x2 baseplate cells to be omitted or leave sky-void holes.
            var captured = new List<BlueprintPiece>
            {
                MakePiece("wood_floor", "Building", 0.1f, 0f, 0.5f),
                MakePiece("wood_floor_1x1", "Building", 0f, 0f, 0f),
                MakePiece("wood_floor_1x1", "Building", 3.3f, 0f, -2.4f),
                new BlueprintPiece
                {
                    Prefab = "wood_floor",
                    Category = "Building",
                    Position = new BlueprintVector3(-2.7f, 0f, -1.3f),
                    Rotation = new BlueprintQuaternion(0f, 0.3826834f, 0f, 0.9238795f),
                    Scale = BlueprintVector3.One,
                    Chance = 1f
                }
            };

            BlueprintDefinition def = BlueprintParser.BuildCapturedArenaDefinition("UnalignedBase", "Tester", captured);

            var wallPieces = def.Pieces
                .Where(p => p.Prefab == "stone_wall_4x2" || p.Prefab == "stone_wall_2x1")
                .ToList();
            int minX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Min(p => p.Position.X));
            int maxX = (int)Math.Round(wallPieces.Where(IsVerticalZWall).Max(p => p.Position.X));
            int minZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Min(p => p.Position.Z));
            int maxZ = (int)Math.Round(wallPieces.Where(IsHorizontalXWall).Max(p => p.Position.Z));

            var baseplateTiles = def.Pieces
                .Where(p => p.Prefab == "stone_floor_2x2" && Math.Abs(p.Position.Y - (-0.05f)) < 0.001f)
                .ToList();

            // Every single 2m grid cell must have an exact stone_floor_2x2 baseplate tile.
            for (int gx = minX + 1; gx <= maxX - 1; gx += 2)
            {
                for (int gz = minZ + 1; gz <= maxZ - 1; gz += 2)
                {
                    Assert.Contains(
                        baseplateTiles,
                        t => Math.Abs(t.Position.X - gx) < 0.001f && Math.Abs(t.Position.Z - gz) < 0.001f);
                }
            }

            // Sample dense 0.25m grid across the entire interior to assert zero holes anywhere.
            for (float sx = minX + 0.25f; sx <= maxX - 0.25f; sx += 0.25f)
            {
                for (float sz = minZ + 0.25f; sz <= maxZ - 0.25f; sz += 0.25f)
                {
                    bool supported = baseplateTiles.Any(t =>
                        Math.Abs(sx - t.Position.X) <= 1.001f &&
                        Math.Abs(sz - t.Position.Z) <= 1.001f);
                    Assert.True(supported, $"Sky-void hole detected at ({sx:F2}, {sz:F2}).");
                }
            }
        }

        [Fact]
        public void BuildCapturedArenaDefinition_OversizedFootprint_ClampsWithinMaxHalfExtentAndInterior()
        {
            var captured = new List<BlueprintPiece>
            {
                MakePiece("piece_chest_barrel", "Furniture", -54f, 0f, -52f),
                MakePiece("piece_chest_barrel", "Furniture", 53f, 0f, 55f)
            };

            BlueprintDefinition def = BlueprintParser.BuildCapturedArenaDefinition("GiantBase", "Tester", captured);

            foreach (BlueprintPiece p in def.Pieces)
            {
                Assert.True(p.Position.X >= -46.5f && p.Position.X <= 46.5f, $"Piece {p.Prefab} X={p.Position.X} exceeded max arena extent.");
                Assert.True(p.Position.Z >= -46.5f && p.Position.Z <= 46.5f, $"Piece {p.Prefab} Z={p.Position.Z} exceeded max arena extent.");
            }

            var barrels = def.Pieces.Where(p => p.Prefab == "piece_chest_barrel").ToList();
            Assert.Equal(2, barrels.Count);
            Assert.All(barrels, b =>
            {
                Assert.True(b.Position.X >= -44.5f && b.Position.X <= 44.5f);
                Assert.True(b.Position.Z >= -44.5f && b.Position.Z <= 44.5f);
            });
        }

        private static BlueprintPiece MakePiece(string prefab, string category, float x, float y, float z)
        {
            return new BlueprintPiece
            {
                Prefab = prefab,
                Category = category,
                Position = new BlueprintVector3(x, y, z),
                Rotation = BlueprintQuaternion.Identity,
                Scale = BlueprintVector3.One,
                Chance = 1f
            };
        }

        private static bool IsHorizontalXWall(BlueprintPiece p) => Math.Abs(p.Rotation.Y) < 0.1f;
        private static bool IsVerticalZWall(BlueprintPiece p) => Math.Abs(p.Rotation.Y) > 0.5f;

        private static void AssertPerimeterGapFree(List<BlueprintPiece> pieces, int minX, int maxX, int minZ, int maxZ)
        {
            var walls = pieces.Where(p => p.Prefab == "stone_wall_4x2" || p.Prefab == "stone_wall_2x1").ToList();

            // Sample every 0.5m horizontally and every 1.0m vertically across [0.5 .. 7.5] on all 4 edges.
            for (float sy = 0.5f; sy <= 7.5f; sy += 1.0f)
            {
                for (float sx = minX + 0.5f; sx <= maxX - 0.5f; sx += 0.5f)
                {
                    Assert.True(IsWallCovered(walls, sx, sy, minZ, alongX: true), $"Gap on South wall at x={sx}, y={sy}.");
                    Assert.True(IsWallCovered(walls, sx, sy, maxZ, alongX: true), $"Gap on North wall at x={sx}, y={sy}.");
                }

                for (float sz = minZ + 0.5f; sz <= maxZ - 0.5f; sz += 0.5f)
                {
                    Assert.True(IsWallCovered(walls, sz, sy, minX, alongX: false), $"Gap on West wall at z={sz}, y={sy}.");
                    Assert.True(IsWallCovered(walls, sz, sy, maxX, alongX: false), $"Gap on East wall at z={sz}, y={sy}.");
                }
            }

            // Corner pillars present at all 4 corners across all 4 vertical tiers (Y = 1, 3, 5, 7).
            int cornerPillars = pieces.Count(p => p.Prefab == "stone_pillar");
            Assert.Equal(16, cornerPillars);
        }

        private static bool IsWallCovered(List<BlueprintPiece> walls, float edgePos, float y, float fixedCoord, bool alongX)
        {
            for (int i = 0; i < walls.Count; i++)
            {
                BlueprintPiece w = walls[i];
                if (alongX && !IsHorizontalXWall(w)) continue;
                if (!alongX && !IsVerticalZWall(w)) continue;

                float wallFixed = alongX ? w.Position.Z : w.Position.X;
                if (Math.Abs(wallFixed - fixedCoord) > 0.05f) continue;

                float halfWidth = w.Prefab == "stone_wall_4x2" ? 2.0f : 1.0f;
                float halfHeight = w.Prefab == "stone_wall_4x2" ? 1.0f : 0.5f;
                float wallEdge = alongX ? w.Position.X : w.Position.Z;

                if (Math.Abs(edgePos - wallEdge) <= halfWidth + 0.01f &&
                    Math.Abs(y - w.Position.Y) <= halfHeight + 0.01f)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AssertSpawnInsideAndSupported(
            BlueprintSnapPoint snap,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            List<BlueprintPiece> groundFloors)
        {
            Assert.True(snap.Position.X > minX + 1f && snap.Position.X < maxX - 1f, $"{snap.Name} X outside interior.");
            Assert.True(snap.Position.Z > minZ + 1f && snap.Position.Z < maxZ - 1f, $"{snap.Name} Z outside interior.");

            bool supported = groundFloors.Any(f =>
            {
                float dx = f.Position.X - snap.Position.X;
                float dz = f.Position.Z - snap.Position.Z;
                return (dx * dx + dz * dz) <= (1.6f * 1.6f);
            });
            Assert.True(supported, $"{snap.Name} at ({snap.Position.X}, {snap.Position.Z}) lacks floor support.");
        }

        private static void AssertFacingTowardOrigin(BlueprintSnapPoint snap)
        {
            // Forward vector of Y-axis rotation (0, qy, 0, qw) applied to (0, 0, 1) is (2*qy*qw, 0, 1 - 2*qy*qy).
            float qy = snap.Rotation.Y;
            float qw = snap.Rotation.W;
            float fwdX = 2f * qy * qw;
            float fwdZ = 1f - 2f * qy * qy;

            float toOriginX = -snap.Position.X;
            float toOriginZ = -snap.Position.Z;
            float dot = fwdX * toOriginX + fwdZ * toOriginZ;
            Assert.True(dot > 0f, $"{snap.Name} should face inward toward (0,0,0), got dot={dot:F3}.");
        }
    }
}
