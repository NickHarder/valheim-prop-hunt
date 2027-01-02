#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public sealed class GroundedAndOpenWorldTests
    {
        // ------------------------------------------------------------------
        // 1. Biome Profiles & Open-World Arena Recognition
        // ------------------------------------------------------------------

        [Theory]
        [InlineData("TavernCourtyard", GroundedBiomeKind.Meadows, false, false)]
        [InlineData("VikingMeadhall", GroundedBiomeKind.Meadows, false, false)]
        [InlineData("VikingGreatHall", GroundedBiomeKind.Meadows, false, false)]
        [InlineData("BlackForestOutpost", GroundedBiomeKind.BlackForest, false, false)]
        [InlineData("DvergrDockyard", GroundedBiomeKind.BlackForest, true, false)]
        [InlineData("SunkenCryptCourtyard", GroundedBiomeKind.Swamp, false, false)]
        [InlineData("MountainKeep", GroundedBiomeKind.Mountain, false, false)]
        [InlineData("DeepNorthMeadhall", GroundedBiomeKind.Mountain, false, false)]
        [InlineData("MistlandsLibrary", GroundedBiomeKind.Mistlands, false, true)]
        [InlineData("AshlandsCitadel", GroundedBiomeKind.Plains, false, true)]
        [InlineData("OpenWorldMeadows", GroundedBiomeKind.Meadows, false, false)]
        [InlineData("OpenWorldBlackForest", GroundedBiomeKind.BlackForest, false, false)]
        [InlineData("OpenWorldPlains", GroundedBiomeKind.Plains, false, false)]
        public void GroundedArenaLocator_GetBiomeProfileForArena_MapsAllBuiltInAndOpenWorldArenas(
            string arenaName,
            GroundedBiomeKind expectedPrimary,
            bool expectedCoastal,
            bool expectedBlackMarbleSkirt)
        {
            ArenaBiomeProfile profile = GroundedArenaLocator.GetBiomeProfileForArena(arenaName);

            Assert.Equal(expectedPrimary, profile.PrimaryBiome);
            Assert.Equal(expectedCoastal, profile.PreferCoastal);
            Assert.Equal(expectedBlackMarbleSkirt, profile.UseBlackMarbleSkirt);

            if (expectedCoastal)
            {
                Assert.Equal(31.0f, profile.MinGroundY, 2);
                Assert.Equal(36.0f, profile.MaxGroundY, 2);
            }
            else
            {
                Assert.Equal(32.5f, profile.MinGroundY, 2);
            }
        }

        [Theory]
        [InlineData("OpenWorldHere", true)]
        [InlineData("OpenWorldRealVillage", true)]
        [InlineData("OpenWorldMeadows", true)]
        [InlineData("OpenWorldBlackForest", true)]
        [InlineData("OpenWorldPlains", true)]
        [InlineData("openworld_here", true)]
        [InlineData("openworld-real-village", true)]
        [InlineData("OPENWORLD-PLAINS", true)]
        [InlineData("TavernCourtyard", false)]
        [InlineData("VikingMeadhall", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void GroundedArenaLocator_IsOpenWorldArenaName_RecognizesAllFiveVirtualArenas(
            string? arenaName,
            bool expected)
        {
            Assert.Equal(expected, GroundedArenaLocator.IsOpenWorldArenaName(arenaName!));
        }

        [Fact]
        public void GroundedArenaLocator_OpenWorldArenaNames_HasAllFiveExpectedEntries()
        {
            Assert.Equal(5, GroundedArenaLocator.OpenWorldArenaNames.Length);
            Assert.Contains("OpenWorldHere", GroundedArenaLocator.OpenWorldArenaNames);
            Assert.Contains("OpenWorldRealVillage", GroundedArenaLocator.OpenWorldArenaNames);
            Assert.Contains("OpenWorldMeadows", GroundedArenaLocator.OpenWorldArenaNames);
            Assert.Contains("OpenWorldBlackForest", GroundedArenaLocator.OpenWorldArenaNames);
            Assert.Contains("OpenWorldPlains", GroundedArenaLocator.OpenWorldArenaNames);
        }

        // ------------------------------------------------------------------
        // 2. Site Scoring & Deterministic NE Quadrant Site Scouting
        // ------------------------------------------------------------------

        [Fact]
        public void GroundedArenaLocator_EvaluateSiteCandidate_PrefersFlatPrimaryClearingAndRejectsWaterAndPrivateAreas()
        {
            ArenaBiomeProfile meadows = GroundedArenaLocator.GetBiomeProfileForArena("TavernCourtyard");

            float[] flatSamples = { 42.0f, 42.2f, 41.9f, 42.1f, 42.0f, 42.1f, 41.8f, 42.0f };
            float[] steepSamples = { 42.0f, 50.0f, 36.0f, 48.0f, 38.0f, 49.0f, 37.0f, 47.0f };
            float[] wetSamples = { 42.0f, 30.1f, 41.8f, 42.0f, 42.0f, 42.0f, 42.0f, 42.0f };

            SiteCandidateEvaluation flatPrimary = GroundedArenaLocator.EvaluateSiteCandidate(
                42.0f, flatSamples, matchesPrimaryBiome: true, matchesFallbackBiome: false, hasNearbyPrivateArea: false, meadows);
            SiteCandidateEvaluation flatFallback = GroundedArenaLocator.EvaluateSiteCandidate(
                42.0f, flatSamples, matchesPrimaryBiome: false, matchesFallbackBiome: true, hasNearbyPrivateArea: false, meadows);
            SiteCandidateEvaluation steepPrimary = GroundedArenaLocator.EvaluateSiteCandidate(
                42.0f, steepSamples, matchesPrimaryBiome: true, matchesFallbackBiome: false, hasNearbyPrivateArea: false, meadows);
            SiteCandidateEvaluation wetCandidate = GroundedArenaLocator.EvaluateSiteCandidate(
                42.0f, wetSamples, matchesPrimaryBiome: true, matchesFallbackBiome: false, hasNearbyPrivateArea: false, meadows);
            SiteCandidateEvaluation wardedCandidate = GroundedArenaLocator.EvaluateSiteCandidate(
                42.0f, flatSamples, matchesPrimaryBiome: true, matchesFallbackBiome: false, hasNearbyPrivateArea: true, meadows);
            SiteCandidateEvaluation submergedCenter = GroundedArenaLocator.EvaluateSiteCandidate(
                31.0f, flatSamples, matchesPrimaryBiome: true, matchesFallbackBiome: false, hasNearbyPrivateArea: false, meadows);

            Assert.True(flatPrimary.Accepted);
            Assert.True(flatFallback.Accepted);
            Assert.True(steepPrimary.Accepted);
            Assert.True(flatPrimary.Score > flatFallback.Score, "Primary biome clearing must outscore fallback biome.");
            Assert.True(flatPrimary.Score > steepPrimary.Score, "Flat clearing must outscore sloped terrain.");
            Assert.True(flatFallback.Score > steepPrimary.Score, "Flat clearing (relief <= 6m) must strongly outscore steep hillside (> 6m) even across fallback biome.");
            Assert.False(wetCandidate.Accepted, "Candidate with any sample below WaterAvoidanceY (30.5m) must be rejected.");
            Assert.False(wardedCandidate.Accepted, "Candidate near a player PrivateArea must be rejected.");
            Assert.False(submergedCenter.Accepted, "Candidate below MinSafeGroundY (32.5m) must be rejected for inland arenas.");
        }

        [Fact]
        public void GroundedArenaLocator_TrySelectBestSite_PicksUnwardedFlatBiomeClearingInNeQuadrant()
        {
            ArenaBiomeProfile profile = GroundedArenaLocator.GetBiomeProfileForArena("BlackForestOutpost");

            GroundedBiomeKind BiomeSampler(float x, float z)
            {
                if (x >= 2000f && x <= 4000f && z >= 2000f && z <= 4000f)
                {
                    return GroundedBiomeKind.BlackForest;
                }

                return GroundedBiomeKind.Meadows;
            }

            float HeightSampler(float x, float z)
            {
                // Perfectly flat plateau centered near (3000, 3000) and a warded flat plateau near (2400, 2400)
                if (Math.Abs(x - 2400f) <= 60f && Math.Abs(z - 2400f) <= 60f)
                {
                    return 45.0f;
                }

                if (Math.Abs(x - 3000f) <= 60f && Math.Abs(z - 3000f) <= 60f)
                {
                    return 46.0f;
                }

                // Sloped hills everywhere else
                return 42.0f + (float)Math.Sin(x * 0.08f) * 4.5f + (float)Math.Cos(z * 0.08f) * 4.5f;
            }

            bool PrivateAreaBlocked(float x, float z)
            {
                float dx = x - 2400f;
                float dz = z - 2400f;
                return (dx * dx + dz * dz) <= GroundedArenaLocator.PrivateAreaExclusionRadius * GroundedArenaLocator.PrivateAreaExclusionRadius;
            }

            bool found = GroundedArenaLocator.TrySelectBestSite(
                GroundedArenaLocator.NeScanMinCoord,
                GroundedArenaLocator.NeScanMaxCoord,
                step: 100f,
                profile: profile,
                biomeSampler: BiomeSampler,
                heightSampler: HeightSampler,
                privateAreaBlocked: PrivateAreaBlocked,
                out float bestX,
                out float bestY,
                out float bestZ,
                out float bestScore);

            Assert.True(found);
            Assert.InRange(bestX, 2940f, 3060f);
            Assert.InRange(bestZ, 2940f, 3060f);
            Assert.Equal(46.0f, bestY, 2);
            Assert.True(bestScore > 120f);
        }

        [Fact]
        public void GroundedArenaLocator_OpenWorldRealVillage_ScoresPrioritizesAndRejectsWardedVillages()
        {
            string[] expectedLocations =
            {
                "WoodVillage1",
                "WoodFarm1",
                "DraugrVillage",
                "GoblinCamp2",
                "StoneTowerRuins03",
                "StoneTowerRuins07",
                "StoneTowerRuins08",
                "DvergrTown",
                "Mistlands_Harbor1"
            };

            foreach (string loc in expectedLocations)
            {
                Assert.True(
                    GroundedArenaLocator.IsRealValheimVillageLocationName(loc),
                    $"Expected '{loc}' to be recognized as a real Valheim village/ruin location.");
            }

            Assert.False(GroundedArenaLocator.IsRealValheimVillageLocationName("Eikthyrnir"));
            Assert.False(GroundedArenaLocator.IsRealValheimVillageLocationName("Dolmen01"));
            Assert.False(GroundedArenaLocator.IsRealValheimVillageLocationName(string.Empty));

            var candidates = new List<RealVillageCandidate>
            {
                // Closest WoodVillage1 is warded by a player PrivateArea -> must be rejected
                new RealVillageCandidate("WoodVillage1", 200f, 40f, 200f, GroundedBiomeKind.Meadows, isPlaced: true, hasNearbyPrivateArea: true),
                // Submerged village -> must be rejected
                new RealVillageCandidate("WoodFarm1", 250f, 28f, 250f, GroundedBiomeKind.Meadows, isPlaced: true, hasNearbyPrivateArea: false),
                // Non-village location -> must be rejected
                new RealVillageCandidate("Dolmen01", 100f, 42f, 100f, GroundedBiomeKind.Meadows, isPlaced: true, hasNearbyPrivateArea: false),
                // Mistlands harbor (lower biome priority than Meadows WoodVillage1)
                new RealVillageCandidate("Mistlands_Harbor1", 1200f, 35f, 1200f, GroundedBiomeKind.Mistlands, isPlaced: true, hasNearbyPrivateArea: false),
                // BlackForest tower ruins (lower weight than full village)
                new RealVillageCandidate("StoneTowerRuins03", 800f, 44f, 800f, GroundedBiomeKind.BlackForest, isPlaced: true, hasNearbyPrivateArea: false),
                // Unwarded Meadows WoodVillage1 -> should win
                new RealVillageCandidate("WoodVillage1", 1500f, 41f, 1500f, GroundedBiomeKind.Meadows, isPlaced: true, hasNearbyPrivateArea: false),
                // Unwarded Plains GoblinCamp2
                new RealVillageCandidate("GoblinCamp2", 1400f, 39f, 1400f, GroundedBiomeKind.Plains, isPlaced: false, hasNearbyPrivateArea: false)
            };

            bool selected = GroundedArenaLocator.TrySelectBestRealVillage(
                candidates,
                nearX: 0f,
                nearZ: 0f,
                out RealVillageCandidate best,
                out float bestScore);

            Assert.True(selected);
            Assert.Equal("WoodVillage1", best.LocationName);
            Assert.Equal(1500f, best.X, 1);
            Assert.Equal(1500f, best.Z, 1);
            Assert.False(best.HasNearbyPrivateArea);
            Assert.True(bestScore > 150f);

            // Verify fallback returns false when every village is warded
            var allWarded = new List<RealVillageCandidate>
            {
                new RealVillageCandidate("WoodVillage1", 500f, 40f, 500f, GroundedBiomeKind.Meadows, isPlaced: true, hasNearbyPrivateArea: true)
            };
            Assert.False(GroundedArenaLocator.TrySelectBestRealVillage(allWarded, 0f, 0f, out _, out _));
        }

        [Fact]
        public void GroundedArenaLocator_ZoneHasLocationGuard_Blocks3x3ZoneGridAndSkipsOccupiedClearings()
        {
            // A vanilla location at zone (11, 19) must block center zone (10, 20) via 3x3 grid check
            Assert.True(GroundedArenaLocator.IsZoneGridBlockedByLocation(10, 20, (zx, zz) => zx == 11 && zz == 19));
            // A vanilla location two zones away (12, 20) must NOT block center zone (10, 20)
            Assert.False(GroundedArenaLocator.IsZoneGridBlockedByLocation(10, 20, (zx, zz) => zx == 12 && zz == 20));

            ArenaBiomeProfile profile = GroundedArenaLocator.GetBiomeProfileForArena("TavernCourtyard");

            GroundedBiomeKind BiomeSampler(float x, float z) => GroundedBiomeKind.Meadows;

            float HeightSampler(float x, float z)
            {
                // Two flat plateaus: (2200, 2200) has a vanilla Dolmen, (3200, 3200) is clean
                if (Math.Abs(x - 2200f) <= 60f && Math.Abs(z - 2200f) <= 60f) return 45.0f;
                if (Math.Abs(x - 3200f) <= 60f && Math.Abs(z - 3200f) <= 60f) return 44.0f;
                return 42.0f + (float)Math.Sin(x * 0.08f) * 5.0f + (float)Math.Cos(z * 0.08f) * 5.0f;
            }

            bool LocationBlocked(float x, float z)
            {
                int zx = (int)Math.Floor((x + 32f) / 64f);
                int zz = (int)Math.Floor((z + 32f) / 64f);
                int blockedZx = (int)Math.Floor((2200f + 32f) / 64f);
                int blockedZz = (int)Math.Floor((2200f + 32f) / 64f);
                return GroundedArenaLocator.IsZoneGridBlockedByLocation(
                    zx,
                    zz,
                    (cx, cz) => cx == blockedZx && cz == blockedZz);
            }

            bool found = GroundedArenaLocator.TrySelectBestSite(
                GroundedArenaLocator.NeScanMinCoord,
                GroundedArenaLocator.NeScanMaxCoord,
                step: 100f,
                profile: profile,
                biomeSampler: BiomeSampler,
                heightSampler: HeightSampler,
                privateAreaBlocked: null,
                locationBlocked: LocationBlocked,
                out float bestX,
                out float bestY,
                out float bestZ,
                out _);

            Assert.True(found);
            Assert.InRange(bestX, 3140f, 3260f);
            Assert.InRange(bestZ, 3140f, 3260f);
            Assert.Equal(44.0f, bestY, 2);
        }

        [Fact]
        public void GroundedArenaLocator_ComputeExteriorEntranceSteps_ConnectsThresholdsToGroundWithStoneStairs()
        {
            var footprint = new FootprintBounds(-12f, 12f, -10f, 10f, valid: true);
            float originY = 48.48f;

            // Ground drops 3.5m down on the South side and is flat 48.0m on the North side
            List<SkirtPiecePlacement> steps = GroundedArenaLocator.ComputeExteriorEntranceSteps(
                footprint,
                originX: 2000f,
                originY: originY,
                originZ: 2000f,
                groundHeightSampler: (wx, wz) => wz < 2000f ? 45.0f : 48.0f);

            Assert.NotEmpty(steps);
            Assert.All(steps, s => Assert.Equal("stone_stair", s.Prefab));
            Assert.Contains(steps, s => s.Z < footprint.MinZ && Math.Abs(s.RotYawDeg) < 0.01f);
            Assert.Contains(steps, s => s.Z > footprint.MaxZ && Math.Abs(s.RotYawDeg - 180f) < 0.01f);
            Assert.True(steps.Count(s => s.Z < footprint.MinZ) >= 3, "Sloped south threshold should descend multiple steps to ground.");
        }

        // ------------------------------------------------------------------
        // 3. Foundation Skirt Calculation & Bottom-Pivot Wall Compensation
        // ------------------------------------------------------------------

        [Fact]
        public void GroundedArenaLocator_ComputeFoundationSkirtPieces_SealsSlopedPerimeterWithExpectedPrefab()
        {
            var footprint = new FootprintBounds(-12f, 12f, -10f, 10f, valid: true);
            float maxGroundY = 48.0f;
            float minGroundY = 43.0f;
            float originY = GroundedArenaLocator.ComputeGroundedOriginY(maxGroundY);

            Assert.Equal(48.48f, originY, 3);

            List<SkirtPiecePlacement> stoneSkirt = GroundedArenaLocator.ComputeFoundationSkirtPieces(
                footprint, originY, minGroundY, useBlackMarble: false);
            List<SkirtPiecePlacement> marbleSkirt = GroundedArenaLocator.ComputeFoundationSkirtPieces(
                footprint, originY, minGroundY, useBlackMarble: true);

            Assert.NotEmpty(stoneSkirt);
            Assert.NotEmpty(marbleSkirt);

            // Top row starts at originY - 1.0f and descends to <= minGroundY - 2.0f (with 2m vertical step)
            Assert.Equal(originY - 1.0f, stoneSkirt.Max(p => p.Y), 3);
            Assert.True(stoneSkirt.Min(p => p.Y) <= minGroundY - 1.0f, "Skirt must descend below minGroundY to bury foundation edges.");
            Assert.Contains(stoneSkirt, p => p.Prefab == "stone_wall_4x2");
            Assert.Contains(stoneSkirt, p => p.Prefab == "stone_pillar");
            Assert.All(marbleSkirt, p => Assert.Equal("blackmarble_2x2x2", p.Prefab));
        }

        [Theory]
        [InlineData("woodwall", 1.0f, -1.0f)]
        [InlineData("woodwall", 3.0f, -1.0f)]
        [InlineData("woodwall", 5.0f, -1.0f)]
        [InlineData("woodwall", 7.0f, -1.0f)]
        [InlineData("wood_wall_half", 1.0f, -1.0f)]
        [InlineData("ashwood_wall_2x2", 3.0f, -1.0f)]
        [InlineData("WOODWALL", 5.0f, -1.0f)]
        [InlineData("woodwall", 0.0f, 0.0f)]
        [InlineData("woodwall", 2.0f, 0.0f)]
        [InlineData("woodwall", 4.0f, 0.0f)]
        [InlineData("stone_wall_4x2", 1.0f, 0.0f)]
        [InlineData("blackmarble_2x2x2", 3.0f, 0.0f)]
        public void GroundedArenaLocator_ComputeBottomPivotWallYOffset_CompensatesOnlyBottomPivotTimberOddRows(
            string prefabName,
            float localY,
            float expectedOffset)
        {
            float actual = GroundedArenaLocator.ComputeBottomPivotWallYOffset(prefabName, localY);
            Assert.Equal(expectedOffset, actual, 4);
        }

        // ------------------------------------------------------------------
        // 4. Natural Open-World Prop Catalog & Whitelist Merging
        // ------------------------------------------------------------------

        [Fact]
        public void GroundedArenaLocator_IndoorHallArenaFilter_ExcludesOutdoorRocksAndTreesWhileAllowingFeastHallProps()
        {
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("VikingGreatHall"));
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("Viking Great Hall"));
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("VikingMeadhall"));
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("Viking Meadhall"));
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("DeepNorthMeadhall"));
            Assert.True(GroundedArenaLocator.IsIndoorHallArenaName("Deep North Meadhall"));
            Assert.False(GroundedArenaLocator.IsIndoorHallArenaName("TavernCourtyard"));
            Assert.False(GroundedArenaLocator.IsIndoorHallArenaName("OpenWorldMeadows"));

            string[] outdoorNature = { "Rock_4", "Rock_3", "stubbe", "shrub_2", "Beech_small1", "FirTree_small", "Birch1", "RaspberryBush", "Beech_Sapling" };
            foreach (string prefab in outdoorNature)
            {
                Assert.True(GroundedArenaLocator.IsOutdoorNaturePropName(prefab), $"Expected '{prefab}' to be classified as outdoor nature.");
                Assert.False(GroundedArenaLocator.IsAllowedPropInArena("VikingGreatHall", prefab), $"Expected '{prefab}' to be excluded inside VikingGreatHall.");
            }

            string[] indoorFeastHallProps = { "piece_chest_barrel", "piece_chair", "piece_chest_wood", "wood_stack", "piece_table", "piece_table_oak", "piece_spinningwheel", "piece_artisanstation", "fermenter" };
            foreach (string prefab in indoorFeastHallProps)
            {
                Assert.False(GroundedArenaLocator.IsOutdoorNaturePropName(prefab), $"Expected indoor feast-hall prop '{prefab}' not to be classified as outdoor nature.");
                Assert.True(GroundedArenaLocator.IsAllowedPropInArena("VikingGreatHall", prefab), $"Expected '{prefab}' to be allowed inside VikingGreatHall.");
            }

            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);
        }

        [Fact]
        public void PropCatalog_NaturalOpenWorldProps_Preserves45DefaultPropsAndMerges14NaturalPropsCleanly()
        {
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);

            string[] requiredNaturalPrefabs =
            {
                "BlueberryBush",
                "CloudberryBush",
                "stubbe",
                "FirTree_small",
                "FirTree_oldLog",
                "PineTree_log",
                "Pickable_Branch",
                "Pickable_Stone",
                "Pickable_Mushroom",
                "Pickable_Mushroom_yellow",
                "Pickable_Dandelion",
                "Pickable_Thistle",
                "wood_stack",
                "stone_pile"
            };

            foreach (string prefab in requiredNaturalPrefabs)
            {
                Assert.Contains(PropCatalog.NaturalOpenWorldProps, p =>
                    string.Equals(p.PrefabName, prefab, StringComparison.Ordinal));
            }

            List<PropSeedDefinition> standardSeeds = PropCatalog.GetEffectivePropSeeds(includeNaturalOpenWorld: false);
            List<PropSeedDefinition> openWorldSeeds = PropCatalog.GetEffectivePropSeeds(includeNaturalOpenWorld: true);

            Assert.Equal(45, standardSeeds.Count);
            // wood_stack and stone_pile already exist in DefaultProps, so merging adds 12 unique natural prefabs = 57 total
            Assert.Equal(57, openWorldSeeds.Count);
            Assert.DoesNotContain(standardSeeds, p => p.PrefabName == "BlueberryBush");
            Assert.Contains(openWorldSeeds, p => p.PrefabName == "BlueberryBush");
            Assert.Contains(openWorldSeeds, p => p.PrefabName == "Pickable_Mushroom");
            Assert.Contains(openWorldSeeds, p => p.PrefabName == "stubbe");
        }

        // ------------------------------------------------------------------
        // 5. Tag-Safe ZdoArenaCleaner Logic (Ground vs Sky Altitude)
        // ------------------------------------------------------------------

        [Fact]
        public void ZdoArenaCleaner_TagSafePredicate_DestroysTaggedZdosAtAnyAltitudeAndProtectsUntaggedWorldZdos()
        {
            const float skyMinY = 5450f;

            // Grounded tagged arena ZDO (Y = 38m) -> MUST destroy
            Assert.True(GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                isProtectedPlayer: false,
                hasRoleTag: false,
                isPlayerPrefab: false,
                zdoArenaTag: 7,
                zdoDecoyTag: 0,
                targetArenaInstanceId: 7,
                isPersistent: false,
                posY: 38.0f,
                skyMinAltY: skyMinY,
                withinCleanupRadius: true,
                isTransientSkyDebris: false));

            // Grounded decoy ZDO (Y = 38m) -> MUST destroy
            Assert.True(GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                isProtectedPlayer: false,
                hasRoleTag: false,
                isPlayerPrefab: false,
                zdoArenaTag: 0,
                zdoDecoyTag: 2,
                targetArenaInstanceId: 7,
                isPersistent: false,
                posY: 38.0f,
                skyMinAltY: skyMinY,
                withinCleanupRadius: false,
                isTransientSkyDebris: false));

            // Grounded UNTAGGED world ZDO (even non-persistent and inside cleanup radius!) -> MUST NOT destroy
            Assert.False(GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                isProtectedPlayer: false,
                hasRoleTag: false,
                isPlayerPrefab: false,
                zdoArenaTag: 0,
                zdoDecoyTag: 0,
                targetArenaInstanceId: 7,
                isPersistent: false,
                posY: 38.0f,
                skyMinAltY: skyMinY,
                withinCleanupRadius: true,
                isTransientSkyDebris: true));

            // Sky untagged non-persistent ZDO above Y=5450m within radius -> MUST destroy
            Assert.True(GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                isProtectedPlayer: false,
                hasRoleTag: false,
                isPlayerPrefab: false,
                zdoArenaTag: 0,
                zdoDecoyTag: 0,
                targetArenaInstanceId: 7,
                isPersistent: false,
                posY: 5600.0f,
                skyMinAltY: skyMinY,
                withinCleanupRadius: true,
                isTransientSkyDebris: false));

            // Player ZDO is ALWAYS protected even if tagged
            Assert.False(GroundedArenaLocator.ShouldDestroyZdoInArenaCleanup(
                isProtectedPlayer: true,
                hasRoleTag: false,
                isPlayerPrefab: false,
                zdoArenaTag: 7,
                zdoDecoyTag: 1,
                targetArenaInstanceId: 7,
                isPersistent: false,
                posY: 38.0f,
                skyMinAltY: skyMinY,
                withinCleanupRadius: true,
                isTransientSkyDebris: false));

            // Orphan cleanup sweeps non-persistent tagged ZDOs at ground altitude, never untagged or persistent world ZDOs
            Assert.True(GroundedArenaLocator.ShouldDestroyOrphanedArenaZdo(false, false, false, isPersistent: false, zdoArenaTag: 4, zdoDecoyTag: 0));
            Assert.True(GroundedArenaLocator.ShouldDestroyOrphanedArenaZdo(false, false, false, isPersistent: false, zdoArenaTag: 0, zdoDecoyTag: 1));
            Assert.False(GroundedArenaLocator.ShouldDestroyOrphanedArenaZdo(false, false, false, isPersistent: false, zdoArenaTag: 0, zdoDecoyTag: 0));
            Assert.False(GroundedArenaLocator.ShouldDestroyOrphanedArenaZdo(false, false, false, isPersistent: true, zdoArenaTag: 4, zdoDecoyTag: 0));
        }

        // ------------------------------------------------------------------
        // 6. Mono.Cecil Static Audits on Compiled ValheimPropHunt.dll
        // ------------------------------------------------------------------

        [Fact]
        public void CecilAudit_CompiledAssembly_ExposesGroundedAndOpenWorldConfigAndHooks()
        {
            using var modAssembly = LoadModAssembly();

            // 1. PropHuntConfig binds ArenaPlacementMode ("Grounded") and OpenWorldRadius (42f)
            TypeDefinition? configType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(configType);
            Assert.NotNull(configType!.Properties.FirstOrDefault(p => p.Name == "ArenaPlacementMode"));
            Assert.NotNull(configType.Properties.FirstOrDefault(p => p.Name == "OpenWorldRadius"));

            MethodDefinition? bindMethod = configType.Methods.FirstOrDefault(m => m.Name == "Bind" && m.HasBody);
            Assert.NotNull(bindMethod);
            var bindStrings = bindMethod!.Body.Instructions
                .Where(i => i.OpCode == OpCodes.Ldstr && i.Operand is string)
                .Select(i => (string)i.Operand)
                .ToList();
            Assert.Contains("ArenaPlacementMode", bindStrings);
            Assert.Contains("Grounded", bindStrings);
            Assert.Contains("OpenWorldRadius", bindStrings);

            // 2. GroundedArenaLocator runtime methods compiled cleanly
            TypeDefinition? locatorType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.GroundedArenaLocator");
            Assert.NotNull(locatorType);
            Assert.NotNull(locatorType!.Methods.FirstOrDefault(m => m.Name == "TryScoutBiomeSite"));
            Assert.NotNull(locatorType.Methods.FirstOrDefault(m => m.Name == "HideOverlappingWorldFoliage"));
            Assert.NotNull(locatorType.Methods.FirstOrDefault(m => m.Name == "RestoreHiddenWorldFoliage"));
            Assert.NotNull(locatorType.Methods.FirstOrDefault(m => m.Name == "ShouldSnapOutdoorPropToTerrain"));

            // 3. ArenaDamagePatches includes Pickable.Interact protection
            TypeDefinition? damageType = modAssembly.MainModule.GetType("ValheimPropHunt.Combat.ArenaDamagePatches");
            Assert.NotNull(damageType);
            Assert.NotNull(damageType!.Methods.FirstOrDefault(m => m.Name == "Pickable_Interact_Prefix"));

            // 4. VikingVisualCloneFactory binds dummy zero-ZDO ZNetView to VisEquipment.m_nViewOverride & m_nview (never null)
            TypeDefinition? cloneFactoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            Assert.NotNull(cloneFactoryType);

            bool assignsNViewOverride = false;
            bool referencesDummyHolderName = false;
            bool assignsNullToVisEquipmentNView = false;

            foreach (MethodDefinition method in cloneFactoryType!.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                var instrs = method.Body.Instructions;
                for (int i = 0; i < instrs.Count; i++)
                {
                    Instruction instr = instrs[i];
                    if (instr.OpCode == OpCodes.Ldstr &&
                        instr.Operand is string s &&
                        string.Equals(s, "PH_ZeroZdoNetViewHolder", StringComparison.Ordinal))
                    {
                        referencesDummyHolderName = true;
                    }

                    if (instr.OpCode == OpCodes.Stfld && instr.Operand is FieldReference fr &&
                        string.Equals(fr.DeclaringType?.Name, "VisEquipment", StringComparison.Ordinal))
                    {
                        if (string.Equals(fr.Name, "m_nViewOverride", StringComparison.Ordinal))
                        {
                            assignsNViewOverride = true;
                        }

                        if (string.Equals(fr.Name, "m_nview", StringComparison.Ordinal) &&
                            i > 0 && instrs[i - 1].OpCode == OpCodes.Ldnull)
                        {
                            assignsNullToVisEquipmentNView = true;
                        }
                    }
                }
            }

            Assert.True(referencesDummyHolderName, "VikingVisualCloneFactory must create PH_ZeroZdoNetViewHolder.");
            Assert.True(assignsNViewOverride, "VikingVisualCloneFactory must assign VisEquipment.m_nViewOverride to dummy zero-ZDO ZNetView.");
            Assert.False(assignsNullToVisEquipmentNView, "VikingVisualCloneFactory must never assign null to VisEquipment.m_nview.");

            // 5. PropCloneFactory strips MaterialVariation and StaticPhysics before ZNetView in StripInDependencyOrder
            TypeDefinition? propCloneType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropCloneFactory");
            Assert.NotNull(propCloneType);
            MethodDefinition? stripMethod = propCloneType!.Methods.FirstOrDefault(m => m.Name == "StripInDependencyOrder" && m.HasBody);
            Assert.NotNull(stripMethod);

            int materialVariationIdx = -1;
            int staticPhysicsIdx = -1;
            int zNetViewIdx = -1;
            var stripInstrs = stripMethod!.Body.Instructions;
            for (int i = 0; i < stripInstrs.Count; i++)
            {
                if (stripInstrs[i].OpCode == OpCodes.Isinst && stripInstrs[i].Operand is TypeReference tr)
                {
                    if (tr.Name == "MaterialVariation" && materialVariationIdx < 0) materialVariationIdx = i;
                    if (tr.Name == "StaticPhysics" && staticPhysicsIdx < 0) staticPhysicsIdx = i;
                    if (tr.Name == "ZNetView" && zNetViewIdx < 0) zNetViewIdx = i;
                }
            }

            Assert.True(materialVariationIdx >= 0, "PropCloneFactory.StripInDependencyOrder must strip MaterialVariation.");
            Assert.True(staticPhysicsIdx >= 0, "PropCloneFactory.StripInDependencyOrder must strip StaticPhysics.");
            Assert.True(zNetViewIdx >= 0, "PropCloneFactory.StripInDependencyOrder must strip ZNetView.");
            Assert.True(materialVariationIdx < zNetViewIdx, "MaterialVariation must be classified into a pre-ZNetView stage.");
            Assert.True(staticPhysicsIdx < zNetViewIdx, "StaticPhysics must be classified into a pre-ZNetView stage.");

            // 6. ZdoArenaCleaner cleans ZNetScene.m_instances before ZDOMan.DestroyZDO
            TypeDefinition? cleanerType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.ZdoArenaCleaner");
            Assert.NotNull(cleanerType);
            bool cleanerTouchesInstances = cleanerType!.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(instr => instr.Operand is FieldReference fr && fr.DeclaringType?.Name == "ZNetScene" && fr.Name == "m_instances");
            Assert.True(cleanerTouchesInstances, "ZdoArenaCleaner must cleanly remove destroyed ZDOs from ZNetScene.m_instances.");

            // 7. GroundedArenaLocator calls ZoneSystem.GetLocationList & ZoneSystem.ZoneHasLocation
            bool locatorCallsGetLocationList = locatorType.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(instr => instr.Operand is MethodReference mr && mr.DeclaringType?.Name == "ZoneSystem" && mr.Name == "GetLocationList");
            bool locatorCallsZoneHasLocation = locatorType.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(instr => instr.Operand is MethodReference mr && mr.DeclaringType?.Name == "ZoneSystem" && mr.Name == "ZoneHasLocation");
            Assert.True(locatorCallsGetLocationList, "GroundedArenaLocator must scan ZoneSystem.GetLocationList() for OpenWorldRealVillage.");
            Assert.True(locatorCallsZoneHasLocation, "GroundedArenaLocator must guard built arenas with ZoneSystem.ZoneHasLocation.");

            // 8. CharacterSnapshotService syncs ZDO.SetPosition in WarpPlayerImmediate
            TypeDefinition? snapshotType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.CharacterSnapshotService");
            Assert.NotNull(snapshotType);
            MethodDefinition? warpMethod = snapshotType!.Methods.FirstOrDefault(m => m.Name == "WarpPlayerImmediate" && m.HasBody);
            Assert.NotNull(warpMethod);
            bool warpCallsZdoSetPosition = warpMethod!.Body.Instructions.Any(instr =>
                instr.Operand is MethodReference mr && mr.DeclaringType?.Name == "ZDO" && mr.Name == "SetPosition");
            Assert.True(warpCallsZdoSetPosition, "WarpPlayerImmediate must call ZDO.SetPosition alongside ZNet.SetReferencePosition.");

            // 9. PropHuntMenuPanel exposes 1-click Open-World & Placement controls
            TypeDefinition? menuType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntMenuPanel");
            Assert.NotNull(menuType);
            var menuStrings = menuType!.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Where(i => i.OpCode == OpCodes.Ldstr && i.Operand is string)
                .Select(i => (string)i.Operand)
                .ToList();
            Assert.Contains("Play Right Here (Open World)", menuStrings);
            Assert.Contains("Real Valheim Village", menuStrings);
            Assert.Contains("Placement: Grounded", menuStrings);
        }

        [Theory]
        [InlineData("Bush01(Clone)", true)]
        [InlineData("Bush02_en(Clone)", true)]
        [InlineData("shrub_2(Clone)", true)]
        [InlineData("stubbe(Clone)", true)]
        [InlineData("Beech_Sapling(Clone)", true)]
        [InlineData("Birch_Sapling(Clone)", true)]
        [InlineData("Beech_small1(Clone)", true)]
        [InlineData("FirTree_small(Clone)", true)]
        [InlineData("PineTree_01(Clone)", true)]
        [InlineData("Oak1(Clone)", true)]
        [InlineData("Pickable_Branch(Clone)", true)]
        [InlineData("piece_chair(Clone)", false)]
        [InlineData("guard_stone(Clone)", false)]
        [InlineData("portal_wood(Clone)", false)]
        [InlineData("ward_stone(Clone)", false)]
        public void GroundedArenaLocator_IsShrubOrBushDestructibleName_MatchesWorldFoliageAndSkipsPieces(
            string name,
            bool expected)
        {
            Assert.Equal(expected, GroundedArenaLocator.IsShrubOrBushDestructibleName(name));
        }

        [Theory]
        [InlineData("piece_chest_barrel", 0.0f)]
        [InlineData("wood_stack", 0.0f)]
        [InlineData("stone_pile", 0.25f)]
        [InlineData("piece_chair", 0.60f)]
        [InlineData("fire_pit", 0.0f)]
        [InlineData("dvergrprops_crate", 0.45f)]
        public void GroundedArenaLocator_ShouldSnapOutdoorPropToTerrain_SnapsOutdoorYardPropsAtOrBelowThreshold(
            string prefabName,
            float localY)
        {
            var distantFloors = new List<(float X, float Z)>
            {
                (0.0f, 0.0f),
                (-8.0f, -8.0f)
            };

            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                prefabName, localY, localX: 12.0f, localZ: 12.0f, floorTileXZ: distantFloors));
            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                prefabName, localY, localX: 0.0f, localZ: 0.0f, floorTileXZ: Array.Empty<(float X, float Z)>()));
            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                prefabName, localY, localX: 0.0f, localZ: 0.0f, floorTileXZ: null!));
        }

        [Theory]
        [InlineData(0.61f)]
        [InlineData(1.2f)]
        [InlineData(3.0f)]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void GroundedArenaLocator_ShouldSnapOutdoorPropToTerrain_RejectsPropsAboveHeightThresholdOrNonFiniteY(
            float localY)
        {
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chest_barrel",
                localY,
                localX: 20.0f,
                localZ: 20.0f,
                floorTileXZ: Array.Empty<(float X, float Z)>()));
        }

        [Theory]
        [InlineData("wood_floor")]
        [InlineData("woodwall")]
        [InlineData("wood_roof_45")]
        [InlineData("wood_beam")]
        [InlineData("wood_pole2")]
        [InlineData("wood_stair")]
        [InlineData("wood_door")]
        [InlineData("wood_gate")]
        [InlineData("stone_arch")]
        [InlineData("stone_pillar")]
        [InlineData("darkwood_window")]
        [InlineData("hearth")]
        [InlineData("stone_chimney")]
        [InlineData("stone_foundation")]
        [InlineData("roundlog_fence")]
        [InlineData("wood_stakewall")]
        [InlineData("wood_bridge")]
        [InlineData("dock_plank")]
        [InlineData("pier_post")]
        [InlineData("WOOD_FLOOR")]
        public void GroundedArenaLocator_ShouldSnapOutdoorPropToTerrain_RejectsAllStructuralPieceCategoriesEvenAtGroundLevel(
            string structuralPrefab)
        {
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                structuralPrefab,
                localY: 0.0f,
                localX: 50.0f,
                localZ: 50.0f,
                floorTileXZ: Array.Empty<(float X, float Z)>()));
        }

        [Fact]
        public void GroundedArenaLocator_ShouldSnapOutdoorPropToTerrain_RespectsFloorSnapRadiusAndCustomRadius()
        {
            var singleTile = new List<(float X, float Z)> { (0.0f, 0.0f) };
            var multiTiles = new List<(float X, float Z)> { (10.0f, 10.0f), (0.0f, 0.0f), (-10.0f, -10.0f) };

            // Inside default 2.35f radius: (1.5, 1.5) -> dist ~2.12m <= 2.35m -> indoor, do NOT snap to terrain
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chair", localY: 0.0f, localX: 1.5f, localZ: 1.5f, floorTileXZ: singleTile));
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chair", localY: 0.0f, localX: 1.5f, localZ: 1.5f, floorTileXZ: multiTiles));
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chest_barrel", localY: 0.0f, localX: 0.0f, localZ: 0.0f, floorTileXZ: singleTile));
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chest_barrel", localY: 0.0f, localX: 2.35f, localZ: 0.0f, floorTileXZ: singleTile));

            // Just outside default 2.35f radius: (2.4, 0.0) -> 2.4m > 2.35m -> outdoor, snap to terrain
            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "piece_chair", localY: 0.0f, localX: 2.4f, localZ: 0.0f, floorTileXZ: singleTile));

            // Custom floorSnapRadius overrides default 2.35f
            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "wood_stack", localY: 0.0f, localX: 3.0f, localZ: 0.0f, floorTileXZ: singleTile));
            Assert.False(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "wood_stack", localY: 0.0f, localX: 3.0f, localZ: 0.0f, floorTileXZ: singleTile, floorSnapRadius: 3.5f));
            Assert.True(GroundedArenaLocator.ShouldSnapOutdoorPropToTerrain(
                "wood_stack", localY: 0.0f, localX: 1.5f, localZ: 0.0f, floorTileXZ: singleTile, floorSnapRadius: 1.0f));
        }

        // ------------------------------------------------------------------
        // 7. Milestone M2: Dynamic Real-Village Prop Morphing & Runic Boundary Ring
        // ------------------------------------------------------------------

        [Theory]
        [InlineData("dvergrprops_barrel", 1.0f, 0.65f, false, false, true)]
        [InlineData("piece_chest_barrel(Clone)", 0.95f, 0.60f, false, false, true)]
        [InlineData("Beehive", 0.90f, 0.55f, false, false, true)]
        [InlineData("piece_beehive", 0.95f, 0.55f, false, false, true)]
        [InlineData("piece_bench01", 1.60f, 0.45f, false, false, true)]
        [InlineData("dvergrprops_stool", 0.60f, 0.40f, false, false, true)]
        [InlineData("wood_stack", 1.80f, 0.75f, false, false, true)]
        [InlineData("TreasureChest_meadows", 1.15f, 0.55f, false, false, true)]
        [InlineData("dvergrprops_crate", 1.25f, 0.70f, false, false, true)]
        [InlineData("piece_table_round", 1.50f, 0.85f, false, false, true)]
        [InlineData("piece_banner01", 2.20f, 0.12f, false, false, false)]
        [InlineData("piece_walltorch", 0.90f, 0.25f, false, false, false)]
        [InlineData("piece_brazierceiling01", 1.10f, 0.50f, false, false, false)]
        [InlineData("Sign", 0.80f, 0.15f, false, false, false)]
        [InlineData("piece_workbench_ext2", 1.90f, 0.60f, false, false, true)]
        [InlineData("piece_cookingstation", 1.10f, 0.40f, false, false, true)]
        [InlineData("piece_cauldron", 0.85f, 0.50f, false, false, true)]
        [InlineData("piece_brazierfloor01", 0.95f, 0.55f, false, false, true)]
        [InlineData("fire_pit", 1.30f, 0.35f, false, false, true)]
        [InlineData("Rock_3", 1.40f, 0.60f, false, false, true)]
        [InlineData("RaspberryBush", 1.20f, 0.70f, false, false, true)]
        [InlineData("stubbe", 1.10f, 0.65f, false, false, true)]
        [InlineData("dvergrprops_cart", 2.10f, 0.95f, false, false, true)]
        [InlineData("dvergrprops_pot", 0.45f, 0.30f, false, false, true)]
        [InlineData("wood_basket", 0.55f, 0.35f, false, false, true)]
        // Rejected prefabs & bounds
        [InlineData("Player", 1.80f, 0.50f, false, false, false)]
        [InlineData("Character", 1.80f, 0.50f, false, false, false)]
        [InlineData("dvergrprops_barrel", 1.0f, 0.65f, true, false, false)]
        [InlineData("dvergrprops_barrel", 1.0f, 0.65f, false, true, false)]
        [InlineData("wood_door", 2.10f, 0.20f, false, false, false)]
        [InlineData("TeleportWorld", 2.60f, 0.45f, false, false, false)]
        [InlineData("portal_wood", 2.60f, 0.45f, false, false, false)]
        [InlineData("bed", 2.00f, 0.50f, false, false, false)]
        [InlineData("piece_bed02", 2.10f, 0.55f, false, false, false)]
        [InlineData("VikingShip", 5.00f, 2.00f, false, false, false)]
        [InlineData("Karve", 4.50f, 1.80f, false, false, false)]
        [InlineData("Vagon", 2.20f, 1.10f, false, false, false)]
        [InlineData("TombStone", 0.90f, 0.35f, false, false, false)]
        [InlineData("PrivateArea", 1.40f, 0.40f, false, false, false)]
        [InlineData("MineRock5", 4.00f, 2.00f, false, false, false)]
        [InlineData("WoodHouse1", 5.00f, 3.00f, false, false, false)]
        [InlineData("wood_wall", 2.00f, 0.20f, false, false, false)]
        [InlineData("wood_roof_45", 2.40f, 0.20f, false, false, false)]
        [InlineData("wood_floor", 2.00f, 0.15f, false, false, false)]
        [InlineData("stone_wall_4x2", 4.00f, 1.00f, false, false, false)]
        [InlineData("stone_floor_2x2", 2.00f, 0.40f, false, false, false)]
        [InlineData("grausten_wall_4x2", 4.00f, 0.80f, false, false, false)]
        [InlineData("blackmarble_2x2x2", 2.00f, 2.00f, false, false, false)]
        [InlineData("terrain_chunk", 4.00f, 1.00f, false, false, false)]
        [InlineData("LocationProxy", 4.00f, 2.00f, false, false, false)]
        [InlineData("Dungeon_sunkencrypt", 5.00f, 3.00f, false, false, false)]
        // Out-of-bounds giant boulder & microscopic speck
        [InlineData("Rock_4", 6.20f, 2.50f, false, false, false)]
        [InlineData("Pickable_Stone", 0.20f, 0.10f, false, false, false)]
        [InlineData("piece_banner01", 2.20f, 0.04f, false, false, false)]
        [InlineData("", 1.00f, 0.50f, false, false, false)]
        public void PropCatalog_IsSafeDynamicVillagePropNameAndBounds_ValidatesVillagePropsAndRejectsUnsafeTargets(
            string prefabName,
            float maxAxisMeters,
            float minAxisMeters,
            bool isCharacterOrPlayer,
            bool isDoorOrPortal,
            bool expected)
        {
            Assert.Equal(
                expected,
                PropCatalog.IsSafeDynamicVillagePropNameAndBounds(
                    prefabName,
                    maxAxisMeters,
                    minAxisMeters,
                    isCharacterOrPlayer,
                    isDoorOrPortal));
        }

        [Fact]
        public void PropCatalog_DefaultPropsCount_RemainsStrictly45AfterM2DynamicVillageMorphing()
        {
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
        }

        [Fact]
        public void GroundedArenaLocator_ComputeRunicBoundaryStoneRing_Generates16EvenlySpacedSnappedStones()
        {
            const float originX = 1200f;
            const float originY = 42.5f;
            const float originZ = -650f;
            const float radius = 42f;

            // Every even-indexed angle gets a terrain sample; odd indices return null and fall back to originY.
            List<RunicBoundaryStonePlacement> ring = GroundedArenaLocator.ComputeRunicBoundaryStoneRing(
                originX,
                originY,
                originZ,
                radius,
                GroundedArenaLocator.RunicBoundaryStoneCount,
                (x, z) => (x > originX) ? 46.25f : (float?)null);

            Assert.Equal(16, GroundedArenaLocator.RunicBoundaryStoneCount);
            Assert.Equal(16, ring.Count);

            for (int i = 0; i < ring.Count; i++)
            {
                RunicBoundaryStonePlacement p = ring[i];
                Assert.Equal(i, p.Index);

                float dx = p.X - originX;
                float dz = p.Z - originZ;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                Assert.Equal(radius, dist, 2);

                if (p.X > originX)
                {
                    Assert.Equal(46.25f, p.Y, 3);
                }
                else
                {
                    Assert.Equal(originY, p.Y, 3);
                }

                Assert.InRange(p.YawDeg, 0f, 360f);

                // Verify even angular spacing against the next stone around the ring (chord length = 2*R*sin(pi/16))
                RunicBoundaryStonePlacement next = ring[(i + 1) % ring.Count];
                float cdx = next.X - p.X;
                float cdz = next.Z - p.Z;
                float chord = (float)Math.Sqrt(cdx * cdx + cdz * cdz);
                float expectedChord = (float)(2.0 * radius * Math.Sin(Math.PI / 16.0));
                Assert.Equal(expectedChord, chord, 2);
            }

            // Invalid radius or count returns empty cleanly
            Assert.Empty(GroundedArenaLocator.ComputeRunicBoundaryStoneRing(0f, 40f, 0f, 0f));
            Assert.Empty(GroundedArenaLocator.ComputeRunicBoundaryStoneRing(0f, 40f, 0f, 42f, count: 0));
        }

        [Fact]
        public void CecilAudit_M2DiegeticOpenWorld_WiresDynamicMorphingAndZeroZdoRunicBoundaryStones()
        {
            using var modAssembly = LoadModAssembly();

            // 1. PropSampler exposes TrySamplePropUnderCrosshair and invokes PropCatalog.IsSafeDynamicVillagePropNameAndBounds
            TypeDefinition? samplerType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropSampler");
            Assert.NotNull(samplerType);
            Assert.NotNull(samplerType!.Methods.FirstOrDefault(m => m.Name == "TrySamplePropUnderCrosshair"));

            bool samplerCallsDynamicGuard = samplerType.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(instr => instr.Operand is MethodReference mr &&
                              mr.DeclaringType?.Name == "PropCatalog" &&
                              mr.Name == "IsSafeDynamicVillagePropNameAndBounds");
            Assert.True(samplerCallsDynamicGuard, "PropSampler must invoke PropCatalog.IsSafeDynamicVillagePropNameAndBounds.");

            // 2. PropCloneFactory.StripInDependencyOrder strips all M2-required village components before ZNetView
            TypeDefinition? cloneType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropCloneFactory");
            Assert.NotNull(cloneType);
            MethodDefinition? stripMethod = cloneType!.Methods.FirstOrDefault(m => m.Name == "StripInDependencyOrder" && m.HasBody);
            Assert.NotNull(stripMethod);

            var typeIndices = new Dictionary<string, int>(StringComparer.Ordinal);
            var instrs = stripMethod!.Body.Instructions;
            for (int i = 0; i < instrs.Count; i++)
            {
                if (instrs[i].OpCode == OpCodes.Isinst && instrs[i].Operand is TypeReference tr && !typeIndices.ContainsKey(tr.Name))
                {
                    typeIndices[tr.Name] = i;
                }
            }

            Assert.True(typeIndices.TryGetValue("ZNetView", out int zNetViewIdx), "PropCloneFactory must strip ZNetView.");
            string[] preZNetViewRequired =
            {
                "RandomMaterialValues",
                "MaterialVariation",
                "StaticPhysics",
                "EffectArea",
                "Piece",
                "WearNTear",
                "Fireplace",
                "SmokeSpawner",
                "Container",
                "CraftingStation",
                "Beehive"
            };
            foreach (string req in preZNetViewRequired)
            {
                Assert.True(
                    typeIndices.TryGetValue(req, out int idx) && idx < zNetViewIdx,
                    $"PropCloneFactory.StripInDependencyOrder must strip '{req}' before ZNetView.");
            }

            // 3. SkyArenaManager exposes SyncOpenWorldRunicBoundaryVisual & ClearOpenWorldRunicBoundaryVisual
            //    and strips PrivateArea before ZNetView in StripVisualCloneComponents
            TypeDefinition? skyType = modAssembly.MainModule.GetType("ValheimPropHunt.Arena.SkyArenaManager");
            Assert.NotNull(skyType);
            MethodDefinition? syncBoundary = skyType!.Methods.FirstOrDefault(m => m.Name == "SyncOpenWorldRunicBoundaryVisual" && m.HasBody);
            MethodDefinition? clearBoundary = skyType.Methods.FirstOrDefault(m => m.Name == "ClearOpenWorldRunicBoundaryVisual" && m.HasBody);
            Assert.NotNull(syncBoundary);
            Assert.NotNull(clearBoundary);

            var syncStrings = syncBoundary!.Body.Instructions
                .Where(i => i.OpCode == OpCodes.Ldstr && i.Operand is string)
                .Select(i => (string)i.Operand)
                .ToList();
            Assert.Contains("guard_stone", syncStrings);
            Assert.Contains("stone_pillar", syncStrings);

            MethodDefinition? visualStrip = skyType.Methods.FirstOrDefault(m => m.Name == "StripVisualCloneComponents" && m.HasBody);
            Assert.NotNull(visualStrip);
            var visualStripTypes = new Dictionary<string, int>(StringComparer.Ordinal);
            var vInstrs = visualStrip!.Body.Instructions;
            for (int i = 0; i < vInstrs.Count; i++)
            {
                if (vInstrs[i].OpCode == OpCodes.Isinst && vInstrs[i].Operand is TypeReference tr && !visualStripTypes.ContainsKey(tr.Name))
                {
                    visualStripTypes[tr.Name] = i;
                }
            }

            Assert.True(visualStripTypes.TryGetValue("ZNetView", out int vZNetViewIdx));
            string[] boundaryPreZNetView =
            {
                "RandomMaterialValues",
                "MaterialVariation",
                "StaticPhysics",
                "EffectArea",
                "PrivateArea",
                "Piece",
                "WearNTear"
            };
            foreach (string req in boundaryPreZNetView)
            {
                Assert.True(
                    visualStripTypes.TryGetValue(req, out int idx) && idx < vZNetViewIdx,
                    $"SkyArenaManager.StripVisualCloneComponents must strip '{req}' before ZNetView.");
            }
            Assert.True(visualStripTypes.ContainsKey("Collider"));
            Assert.True(visualStripTypes.ContainsKey("Rigidbody"));
        }

        // ------------------------------------------------------------------
        // 8. Milestone M4: Live Venue Readiness Badge, Role Objective Cues & Input Hygiene
        // ------------------------------------------------------------------

        [Fact]
        public void GroundedArenaLocator_FormatLiveVenueReadinessLine_FormatsAllStatesCleanly()
        {
            string readyLine = GroundedArenaLocator.FormatLiveVenueReadinessLine(
                biomeName: "Meadows",
                elevationY: 34.2f,
                wardClear: true,
                nearestVillageName: "WoodVillage1",
                nearestVillageDistMeters: 410.4f,
                placementMode: "Grounded");

            Assert.Equal(
                "Here: Meadows (Y=34m, Ward-Clear) | Nearest Village: WoodVillage1 (410m) | Placement: Grounded",
                readyLine);

            string wardedLine = GroundedArenaLocator.FormatLiveVenueReadinessLine(
                biomeName: "BlackForest",
                elevationY: 51.6f,
                wardClear: false,
                nearestVillageName: "StoneTowerRuins03",
                nearestVillageDistMeters: 185.0f,
                placementMode: "OpenWorld");

            Assert.Equal(
                "Here: BlackForest (Y=52m, Ward-Blocked) | Nearest Village: StoneTowerRuins03 (185m) | Placement: OpenWorld",
                wardedLine);

            string noVillageLine = GroundedArenaLocator.FormatLiveVenueReadinessLine(
                biomeName: "",
                elevationY: float.NaN,
                wardClear: true,
                nearestVillageName: "",
                nearestVillageDistMeters: -1f,
                placementMode: "");

            Assert.Equal(
                "Here: Unknown (Y=?m, Ward-Clear) | Nearest Village: None | Placement: Grounded",
                noVillageLine);

            string villageNoDistLine = GroundedArenaLocator.FormatLiveVenueReadinessLine(
                biomeName: "Plains",
                elevationY: 39.0f,
                wardClear: true,
                nearestVillageName: "GoblinCamp2",
                nearestVillageDistMeters: float.NaN,
                placementMode: "SkyPlatform");

            Assert.Equal(
                "Here: Plains (Y=39m, Ward-Clear) | Nearest Village: GoblinCamp2 | Placement: SkyPlatform",
                villageNoDistLine);
        }

        [Fact]
        public void PropCatalog_FormatRoleObjectiveCue_CoversAll12MatchModesForBothHiderAndSeeker()
        {
            MatchMode[] allModes = (MatchMode[])Enum.GetValues(typeof(MatchMode));
            Assert.Equal(12, allModes.Length);

            var seenHiderCues = new HashSet<string>(StringComparer.Ordinal);
            var seenSeekerCues = new HashSet<string>(StringComparer.Ordinal);

            foreach (MatchMode mode in allModes)
            {
                string hiderCue = PropCatalog.FormatRoleObjectiveCue(mode, isSeeker: false);
                string seekerCue = PropCatalog.FormatRoleObjectiveCue(mode, isSeeker: true);

                Assert.False(string.IsNullOrWhiteSpace(hiderCue), $"Hider cue missing for {mode}.");
                Assert.False(string.IsNullOrWhiteSpace(seekerCue), $"Seeker cue missing for {mode}.");

                // Single crisp line, readable in 3 seconds
                Assert.DoesNotContain("\n", hiderCue);
                Assert.DoesNotContain("\r", hiderCue);
                Assert.DoesNotContain("\n", seekerCue);
                Assert.DoesNotContain("\r", seekerCue);
                Assert.InRange(hiderCue.Length, 32, 130);
                Assert.InRange(seekerCue.Length, 32, 130);

                // Clear role prefix & primary keybind prompt
                Assert.StartsWith("HIDER", hiderCue, StringComparison.Ordinal);
                Assert.StartsWith("SEEKER", seekerCue, StringComparison.Ordinal);
                Assert.Contains("[", hiderCue, StringComparison.Ordinal);
                Assert.Contains("]", hiderCue, StringComparison.Ordinal);
                Assert.Contains("[", seekerCue, StringComparison.Ordinal);
                Assert.Contains("]", seekerCue, StringComparison.Ordinal);

                // Hider and Seeker cues must differ
                Assert.NotEqual(hiderCue, seekerCue);

                seenHiderCues.Add(hiderCue);
                seenSeekerCues.Add(seekerCue);
            }

            // Every single one of the 12 modes has a tailored Hider cue and a tailored Seeker cue
            Assert.Equal(12, seenHiderCues.Count);
            Assert.Equal(12, seenSeekerCues.Count);
        }

        [Fact]
        public void CecilAudit_M4UxHygiene_WiresLiveReadinessRoleCuesAndFullModalInputGates()
        {
            using var modAssembly = LoadModAssembly();

            // 1. PropHuntMenuPanel wires FormatLiveVenueReadinessLine, TryLocateRealValheimVillage, IsWardClearNear
            TypeDefinition? menuType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntMenuPanel");
            Assert.NotNull(menuType);

            var menuCalls = menuType!.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Select(i => i.Operand as MethodReference)
                .Where(mr => mr != null)
                .ToList();

            Assert.Contains(menuCalls, mr => mr!.DeclaringType?.Name == "GroundedArenaLocator" && mr.Name == "FormatLiveVenueReadinessLine");
            Assert.Contains(menuCalls, mr => mr!.DeclaringType?.Name == "GroundedArenaLocator" && mr.Name == "TryLocateRealValheimVillage");
            Assert.Contains(menuCalls, mr => mr!.DeclaringType?.Name == "GroundedArenaLocator" && mr.Name == "IsWardClearNear");

            MethodDefinition? menuInputGate = menuType.Methods.FirstOrDefault(m => m.Name == "IsTextInputBlocking" && m.HasBody);
            Assert.NotNull(menuInputGate);
            AssertModalInputGateCoversAllFiveModals(menuInputGate!, "PropHuntMenuPanel.IsTextInputBlocking");

            // 2. PropHuntHud wires FormatRoleObjectiveCue and full 5-modal input gate
            TypeDefinition? hudType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntHud");
            Assert.NotNull(hudType);
            bool hudCallsRoleCue = hudType!.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(i => i.Operand is MethodReference mr &&
                          mr.DeclaringType?.Name == "PropCatalog" &&
                          mr.Name == "FormatRoleObjectiveCue");
            Assert.True(hudCallsRoleCue, "PropHuntHud must invoke PropCatalog.FormatRoleObjectiveCue.");

            MethodDefinition? hudInputGate = hudType.Methods.FirstOrDefault(m => m.Name == "IsTextInputBlocking" && m.HasBody);
            Assert.NotNull(hudInputGate);
            AssertModalInputGateCoversAllFiveModals(hudInputGate!, "PropHuntHud.IsTextInputBlocking");

            // 3. PropSampler also enforces full 5-modal input gate
            TypeDefinition? samplerType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropSampler");
            Assert.NotNull(samplerType);
            MethodDefinition? samplerInputGate = samplerType!.Methods.FirstOrDefault(m => m.Name == "IsUiBlockingInput" && m.HasBody);
            Assert.NotNull(samplerInputGate);
            AssertModalInputGateCoversAllFiveModals(samplerInputGate!, "PropSampler.IsUiBlockingInput");
        }

        private static void AssertModalInputGateCoversAllFiveModals(MethodDefinition gateMethod, string label)
        {
            var calls = gateMethod.Body.Instructions
                .Select(i => i.Operand as MethodReference)
                .Where(mr => mr != null)
                .ToList();

            Assert.True(calls.Any(mr => mr!.DeclaringType?.Name == "Console" && mr.Name == "IsVisible"), $"{label} must check Console.IsVisible().");
            Assert.True(calls.Any(mr => mr!.DeclaringType?.Name == "Chat" && mr.Name == "HasFocus"), $"{label} must check Chat.HasFocus().");
            Assert.True(calls.Any(mr => mr!.DeclaringType?.Name == "TextInput" && mr.Name == "IsVisible"), $"{label} must check TextInput.IsVisible().");
            Assert.True(calls.Any(mr => mr!.DeclaringType?.Name == "Minimap" && mr.Name == "IsOpen"), $"{label} must check Minimap.IsOpen().");
            Assert.True(calls.Any(mr => mr!.DeclaringType?.Name == "Menu" && mr.Name == "IsVisible"), $"{label} must check Menu.IsVisible().");
        }

        private static AssemblyDefinition LoadModAssembly()
        {
            string repoRoot = FindRepoRoot();
            string releaseDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Release", "net48", "ValheimPropHunt.dll");
            string debugDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Debug", "net48", "ValheimPropHunt.dll");

            bool runningDebug = AppContext.BaseDirectory.Contains(
                $"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase);

            string? modPath = runningDebug
                ? (File.Exists(debugDll) ? debugDll : File.Exists(releaseDll) ? releaseDll : null)
                : (File.Exists(releaseDll) ? releaseDll : File.Exists(debugDll) ? debugDll : null);

            Assert.True(
                modPath != null && File.Exists(modPath),
                $"Built ValheimPropHunt.dll not found at '{releaseDll}' or '{debugDll}'. Run dotnet build first.");

            return AssemblyDefinition.ReadAssembly(modPath!, new ReaderParameters { ReadSymbols = false });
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
