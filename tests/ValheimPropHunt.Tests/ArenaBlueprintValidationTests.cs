#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class ArenaBlueprintValidationTests
    {
        private static readonly string[] BuiltInArenaFiles =
        {
            "TavernCourtyard.blueprint",
            "BlackForestOutpost.blueprint",
            "VikingMeadhall.blueprint",
            "VikingGreatHall.blueprint",
            "MountainKeep.blueprint",
            "DvergrDockyard.blueprint",
            "AshlandsCitadel.blueprint",
            "MistlandsLibrary.blueprint",
            "SunkenCryptCourtyard.blueprint",
            "DeepNorthMeadhall.blueprint"
        };

        /// <summary>
        /// Canonical verified Valheim 1.0 prefab IDs (props, structural pieces, and spatial taunt SFX).
        /// Intentionally excludes invalid/pre-1.0/hallucinated IDs such as Barrel, piece_stool, Beehive,
        /// blackmarble_wall_4x2, blackmarble_wall_2x2, and sfx_greydwarf_alert.
        /// </summary>
        private static readonly HashSet<string> Valheim10VerifiedPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Verified 45 Whitelist Props — Small (15)
            "piece_chair",
            "piece_chair02",
            "piece_chair03",
            "piece_chest_wood",
            "piece_chest_private",
            "piece_chest_barrel",
            "piece_workbench_ext1",
            "forge_ext1",
            "forge_ext3",
            "piece_workbench_ext3",
            "piece_groundtorch_wood",
            "piece_brazierfloor01",
            "guard_stone",
            "piece_beehive",
            "Rock_3",

            // Verified 45 Whitelist Props — Medium (15)
            "piece_chest",
            "piece_table",
            "piece_table_round",
            "piece_bench01",
            "piece_logbench01",
            "piece_workbench",
            "piece_stonecutter",
            "piece_workbench_ext2",
            "forge_ext2",
            "forge_ext4",
            "fermenter",
            "wood_stack",
            "stone_pile",
            "RaspberryBush",
            "Beech_Sapling",

            // Verified 45 Whitelist Props — Large (15)
            "piece_table_oak",
            "bed",
            "piece_bed02",
            "piece_spinningwheel",
            "piece_artisanstation",
            "forge",
            "piece_oven",
            "piece_bathtub",
            "hearth",
            "bonfire",
            "Cart",
            "smelter",
            "charcoal_kiln",
            "Rock_4",
            "piece_cartographytable",

            // Verified Biome & Feast-Hall Vanilla Props (Valheim 1.0)
            "piece_throne01",
            "piece_throne02",
            "armor_stand",
            "piece_cauldron",
            "piece_cookingstation",
            "piece_cookingstation_iron",
            "rug_deer",
            "rug_wolf",
            "rug_lox",
            "treasure_chest_stone",
            "piece_jackoturnip",
            "Beech_small2",
            "Birch1",
            "Bush01",
            "Bush02_en",
            "Pickable_Flint",
            "Beech_log",
            "Birch_log",
            "dvergrprops_crate",
            "dvergrprops_barrel",
            "dvergrprops_stool",
            "dvergrprops_chair",
            "dvergrprops_table",
            "dvergrprops_lantern_standing",
            "piece_blackmarble_bench",
            "piece_blackmarble_table",
            "piece_blackmarble_throne",
            "piece_wisplight",
            "piece_magetable",
            "goblin_totemholder",
            "goblin_bed",
            "piece_pot1",
            "piece_pot2",
            "piece_pot3",
            "fire_pit",

            // Verified Valheim 1.0 Structural Prefabs
            "stone_floor_2x2",
            "stone_floor",
            "stone_wall_4x2",
            "stone_wall_2x1",
            "stone_wall_1x1",
            "stone_pillar",
            "stone_arch",
            "stone_stair",
            "wood_floor",
            "wood_floor_1x1",
            "woodwall",
            "wood_wall_half",
            "wood_wall_log",
            "wood_wall_log_4x0.5",
            "wood_wall_roof",
            "wood_wall_roof_45",
            "wood_wall_roof_top",
            "wood_wall_roof_top_45",
            "wood_pole",
            "wood_pole2",
            "wood_pole_log",
            "wood_pole_log_4",
            "wood_beam",
            "wood_beam_4",
            "wood_beam_26",
            "wood_beam_45",
            "wood_stair",
            "wood_stepladder",
            "wood_roof",
            "wood_roof_45",
            "wood_roof_top",
            "wood_roof_top_45",
            "wood_roof_ocorner",
            "wood_roof_ocorner_45",
            "wood_roof_icorner",
            "wood_roof_icorner_45",
            "wood_door",
            "wood_gate",
            "wood_fence",
            "wood_ledge",
            "wood_dragon1",
            "wood_shutter",
            "darkwood_roof",
            "darkwood_roof_45",
            "darkwood_roof_top",
            "darkwood_roof_top_45",
            "darkwood_roof_ocorner",
            "darkwood_roof_ocorner_45",
            "darkwood_roof_icorner",
            "darkwood_roof_icorner_45",
            "darkwood_arch",
            "darkwood_pole",
            "darkwood_pole4",
            "darkwood_beam",
            "darkwood_beam4",
            "darkwood_beam26",
            "darkwood_beam45",
            "darkwood_gate",
            "darkwood_decowall",
            "darkwood_raven",
            "darkwood_wolf",
            "blackmarble_2x2x2",
            "blackmarble_2x2x1",
            "blackmarble_2x1x1",
            "blackmarble_1x1",
            "blackmarble_floor",
            "blackmarble_floor_large",
            "blackmarble_column_1",
            "blackmarble_column_2",
            "blackmarble_column_3",
            "blackmarble_arch",
            "blackmarble_stair",
            "blackmarble_tile_wall_2x4",
            "blackmarble_tile_wall_1x2",
            "blackmarble_tile_floor_2x2",
            "blackmarble_plinth",
            "blackmarble_out_1",
            "blackmarble_out_2",
            "blackmarble_slope_1x2",
            "blackmarble_slope_inverted_1x2",
            "iron_grate",
            "iron_wall_2x2",
            "iron_wall_1x1",
            "iron_floor_2x2",
            "iron_floor_1x1",
            "iron_gate",
            "woodiron_beam",
            "woodiron_pole",
            "woodiron_beam_26",
            "woodiron_beam_45",
            "piece_icecube",
            "piece_groundtorch_blue",
            "piece_brazierceiling01",
            "piece_banner01",
            "piece_banner02",
            "piece_banner04",

            // Verified Valheim 1.0 Spatial Taunt SFX Prefabs
            "sfx_greydwarf_idle",
            "sfx_greydwarf_alerted",
            "sfx_greydwarf_attack",
            "sfx_greydwarf_hit",
            "sfx_greydwarf_death",
            "sfx_greydwarf_throw",
            "sfx_greyling_idle",
            "sfx_greyling_attack",
            "sfx_greyling_hit",
            "sfx_greyling_death",
            "sfx_boar_idle",
            "sfx_boar_alerted",
            "sfx_boar_attack",
            "sfx_boar_hit",
            "sfx_boar_death",
            "sfx_boar_love",
            "sfx_neck_idle",
            "sfx_neck_alerted",
            "sfx_neck_attack",
            "sfx_neck_hit",
            "sfx_neck_death",
            "sfx_deer_idle",
            "sfx_deer_alerted",
            "sfx_deer_hit",
            "sfx_deer_death",
            "sfx_troll_idle",
            "sfx_troll_alerted",
            "sfx_troll_hit",
            "sfx_troll_death",
            "sfx_skeleton_idle",
            "sfx_skeleton_alerted",
            "sfx_skeleton_hit",
            "sfx_skeleton_death",
            "sfx_draugr_idle",
            "sfx_draugr_alerted",
            "sfx_goblin_idle",
            "sfx_goblin_alerted",
            "sfx_goblin_laugh",
            "sfx_goblin_hit",
            "sfx_goblin_death",
            "sfx_wolf_idle",
            "sfx_wolf_alerted",
            "sfx_wolf_howl",
            "sfx_wolf_hit",
            "sfx_wolf_death",
            "sfx_lox_idle",
            "sfx_lox_alerted",
            "sfx_dverger_vo_idle",
            "sfx_dverger_vo_alerted",
            "sfx_dverger_vo_taunt",
            "sfx_dverger_vo_attack",
            "sfx_crow_caw",
            "sfx_seagull_idle",
            "sfx_hen_idle",
            "sfx_hen_alerted",
            "sfx_chicken_idle",
            "sfx_hare_idle",
            "sfx_hare_alerted",
            "sfx_gjall_idle",
            "sfx_gjall_alerted",
            "sfx_seeker_idle",
            "sfx_seeker_alerted",
            "sfx_ulv_idle",
            "sfx_ulv_alerted",
            "sfx_fenring_idle",
            "sfx_fenring_alerted",
            "sfx_deathsquito_idle",
            "sfx_deathsquito_alerted",
            "sfx_blob_idle",
            "sfx_blob_alerted",
            "sfx_surtling_idle",
            "sfx_surtling_alerted",
            "sfx_wood_break",
            "sfx_wood_destroyed",
            "sfx_wood_hit",
            "sfx_wood_blocked",
            "sfx_rock_destroyed",
            "sfx_rock_hit",
            "sfx_stone_hit",
            "sfx_coins_placed",
            "sfx_coin_placed",
            "sfx_lootspawn",
            "sfx_chest_open",
            "sfx_chest_close",
            "sfx_door_open",
            "sfx_door_close",
            "sfx_fermenter_tap",
            "sfx_fermenter_add",
            "sfx_beehive_hit",
            "sfx_build_hammer_wood",
            "sfx_build_hammer_stone",
            "sfx_build_hammer_metal",
            "sfx_build_hammer_crystal",
            "sfx_gui_button",
            "sfx_pot_break",
            "sfx_barrel_hit",
            "sfx_barrel_destroyed",
            "sfx_crate_destroyed",
            "sfx_cart_break",
            "sfx_anvil_hit",
            "sfx_smelter_add",
            "sfx_kiln_add",
            "sfx_cooking_station_done",
            "sfx_haldor_laugh",
            "sfx_haldor_greet",
            "sfx_haldor_goodbye",
            "sfx_hildir_laugh",
            "sfx_hildir_greet",
            "sfx_emote_cheer",
            "sfx_emote_laugh",
            "sfx_emote_wave",
            "sfx_dodge",
            "sfx_jump",
            "sfx_land",
            "sfx_hit",
            "sfx_blocked",
            "sfx_perfectblock",
            "sfx_levelup",
            "sfx_player_death",
            "sfx_pickable_pick",
            "sfx_mead_drink",
            "sfx_eat",
            "sfx_horn_blow",
            "sfx_ward_hit",
            "sfx_portal_teleport",
            "sfx_tombstone_destroyed"
        };

        private static readonly HashSet<string> Valheim10VerifiedVfxPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vfx_odin_despawn",
            "vfx_SawDust",
            "vfx_surtlingcore_explode",
            "vfx_fireball_explode",
            "vfx_blob_attack",
            "vfx_FrostArrow_hit",
            "vfx_ice_destroyed",
            "vfx_ColdBall_Hit",
            "vfx_HitSparks",
            "vfx_Hit_Wood",
            "vfx_Hit_Stone",
            "vfx_Hit_Metal",
            "vfx_RockDestroyed",
            "vfx_RockHit",
            "vfx_WoodDestroyed",
            "vfx_WoodHit",
            "vfx_eikthyr_stomp",
            "vfx_gdking_stomp",
            "vfx_bonemass_aoe",
            "vfx_spawn",
            "vfx_spawn_small",
            "vfx_spawn_large",
            "vfx_prespawn",
            "vfx_portal_teleport",
            "vfx_ward_hit",
            "vfx_player_death",
            "vfx_perfectblock",
            "vfx_blocked",
            "vfx_levelup",
            "vfx_backstab",
            "vfx_crit",
            "vfx_pickable_pick",
            "vfx_lootspawn",
            "vfx_corpse_destruction_small",
            "vfx_corpse_destruction_medium",
            "vfx_corpse_destruction_large",
            "vfx_barrell_destroyed",
            "vfx_pot_break",
            "vfx_cart_break",
            "vfx_FireWork_Rocket",
            "vfx_boar_love",
            "vfx_Potion_health_medium",
            "vfx_HealthUpgrade",
            "vfx_ghost_death",
            "vfx_skeleton_hit",
            "vfx_troll_rock_destroyed",
            "vfx_dverger_heal",
            "vfx_dverger_nova",
            "vfx_demister_ball",
            "vfx_staffshield_break",
            "vfx_yagluth_meteor_explode",
            "vfx_oozer_death",
            "vfx_tar_explode",
            "vfx_tombstone_destroyed",
            "vfx_Place_wood_wall",
            "vfx_Place_stone_wall_2x1",
            "vfx_Place_workbench",
            "vfx_Place_chest",
            "vfx_Place_throne02",
            "fx_guardstone_activate",
            "fx_guardstone_deactivate",
            "fx_guardstone_permitted_add",
            "fx_guardstone_permitted_removed",
            "fx_backstab",
            "fx_crit",
            "fx_sledge_iron_hit",
            "fx_sledge_demolisher_hit",
            "fx_DvergerMage_Nova_ring",
            "fx_DvergerMage_Support_start",
            "fx_shaman_fireball_expl",
            "fx_himminafl_aoe",
            "fx_crystal_destruction",
            "fx_Lightning",
            "fx_eikthyr_stomp",
            "fx_gp_activation",
            "fx_gp_stone",
            "fx_ward_hit",
            "fx_Fader_MeteorSmash",
            "fx_dragon_land",
            "fx_bonemass_aoe",
            "fx_blob_attack",
            "fx_surtling_death",
            "fx_staff_shield_hit"
        };

        private static readonly HashSet<string> Valheim10VerifiedWeaponAndUtilityPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "KnifeChitin",
            "KnifeCopper",
            "KnifeBlackMetal",
            "KnifeSilver",
            "SwordBronze",
            "SwordIron",
            "SwordSilver",
            "SwordBlackMetal",
            "MaceBronze",
            "MaceIron",
            "MaceSilver",
            "SledgeStagbreaker",
            "SledgeIron",
            "SledgeDemolisher",
            "AtgeirBronze",
            "AtgeirIron",
            "AtgeirBlackMetal",
            "AtgeirHimminAfl",
            "BowFineWood",
            "BowHuntsman",
            "BowDraugrFang",
            "ArrowWood",
            "ArrowFire",
            "ArrowFrost",
            "ArrowNeedle",
            "SpearChitin",
            "SpearBronze",
            "SpearFlint",
            "Torch",
            "Lantern",
            "Hammer",
            "Demister",
            "Wishbone"
        };

        private static readonly HashSet<string> FloorPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "stone_floor_2x2",
            "wood_floor",
            "blackmarble_floor"
        };

        private static readonly HashSet<string> StairPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "wood_stair",
            "stone_stair",
            "blackmarble_stair"
        };

        private static readonly Dictionary<string, (float WidthX, float HeightY, float ThicknessZ)> WallDimensions =
            new Dictionary<string, (float, float, float)>(StringComparer.OrdinalIgnoreCase)
            {
                ["stone_wall_4x2"] = (4.0f, 2.0f, 1.0f),
                ["stone_wall_2x1"] = (2.0f, 1.0f, 1.0f),
                ["woodwall"] = (2.0f, 2.0f, 0.5f),
                ["wood_wall_log"] = (4.0f, 1.0f, 0.5f),
                ["blackmarble_2x2x2"] = (2.0f, 2.0f, 2.0f),
                ["blackmarble_2x2x1"] = (2.0f, 1.0f, 2.0f)
            };

        private static readonly HashSet<string> CeilingRoofPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "darkwood_roof",
            "darkwood_roof_top",
            "darkwood_roof_45",
            "darkwood_roof_top_45"
        };

        private static readonly HashSet<string> PerimeterEnclosurePrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "stone_wall_4x2",
            "stone_wall_2x1",
            "woodwall",
            "wood_wall_half",
            "wood_wall_roof",
            "wood_wall_roof_top",
            "wood_wall_log",
            "blackmarble_2x2x2",
            "blackmarble_2x2x1",
            "stone_pillar",
            "wood_pole_log_4",
            "blackmarble_column_2"
        };

        private readonly struct Box3
        {
            public readonly float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;

            public Box3(float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool Contains(float x, float y, float z) =>
                x >= MinX && x <= MaxX &&
                y >= MinY && y <= MaxY &&
                z >= MinZ && z <= MaxZ;
        }

        [Fact]
        public void PropCatalog_AllPropsStructuralAndTauntPrefabs_AreVerifiedValheim10Prefabs()
        {
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.NotEmpty(PropCatalog.AllowedStructuralPrefabs);
            Assert.NotEmpty(PropCatalog.VerifiedTauntPrefabs);

            var unverifiedProps = PropCatalog.DefaultProps
                .Select(p => p.PrefabName)
                .Where(name => !Valheim10VerifiedPrefabs.Contains(name))
                .ToList();
            Assert.True(
                unverifiedProps.Count == 0,
                $"Unverified prop prefabs in PropCatalog.DefaultProps: {string.Join(", ", unverifiedProps)}");

            var unverifiedStructural = PropCatalog.AllowedStructuralPrefabs
                .Where(name => !Valheim10VerifiedPrefabs.Contains(name))
                .ToList();
            Assert.True(
                unverifiedStructural.Count == 0,
                $"Unverified structural prefabs in PropCatalog.AllowedStructuralPrefabs: {string.Join(", ", unverifiedStructural)}");

            var unverifiedTaunts = PropCatalog.VerifiedTauntPrefabs
                .Where(name => !Valheim10VerifiedPrefabs.Contains(name))
                .ToList();
            Assert.True(
                unverifiedTaunts.Count == 0,
                $"Unverified taunt SFX prefabs in PropCatalog.VerifiedTauntPrefabs: {string.Join(", ", unverifiedTaunts)}");

            string[] bannedInvalidPrefabs =
            {
                "Barrel",
                "piece_stool",
                "Beehive",
                "blackmarble_wall_4x2",
                "sfx_greydwarf_alert",
                "piece_hottub",
                "wood_wall",
                "darkwood_roof_26",
                "darkwood_roof_top_26"
            };

            foreach (string banned in bannedInvalidPrefabs)
            {
                Assert.False(Valheim10VerifiedPrefabs.Contains(banned), $"Banned prefab '{banned}' must not be in Valheim10VerifiedPrefabs.");
                Assert.False(PropCatalog.ByPrefabName.ContainsKey(banned), $"Banned prefab '{banned}' must not be in PropCatalog.ByPrefabName.");
                Assert.False(PropCatalog.AllowedStructuralPrefabs.Contains(banned), $"Banned prefab '{banned}' must not be in PropCatalog.AllowedStructuralPrefabs.");
                Assert.False(PropCatalog.VerifiedTauntPrefabs.Contains(banned, StringComparer.OrdinalIgnoreCase), $"Banned prefab '{banned}' must not be in PropCatalog.VerifiedTauntPrefabs.");
            }
        }

        [Fact]
        public void PropCatalog_VerifiedVfxAndWeaponPrefabs_AreNonEmptyUniqueAndValidValheim10Prefabs()
        {
            IReadOnlyList<string> vfxPrefabs = PropCatalog.VerifiedVfxPrefabs;
            Assert.NotEmpty(vfxPrefabs);

            var seenVfx = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var invalidVfx = new List<string>();
            foreach (string prefab in vfxPrefabs)
            {
                Assert.False(string.IsNullOrWhiteSpace(prefab), "VerifiedVfxPrefabs contains an empty/whitespace entry.");
                Assert.True(seenVfx.Add(prefab), $"Duplicate VFX prefab '{prefab}' in PropCatalog.VerifiedVfxPrefabs.");
                if (!Valheim10VerifiedVfxPrefabs.Contains(prefab))
                {
                    invalidVfx.Add(prefab);
                }
            }

            Assert.True(
                invalidVfx.Count == 0,
                $"Unverified VFX prefabs in PropCatalog.VerifiedVfxPrefabs: {string.Join(", ", invalidVfx)}");
            Assert.Contains("vfx_odin_despawn", vfxPrefabs);
            Assert.Contains("vfx_SawDust", vfxPrefabs);

            IReadOnlyList<string> weaponPrefabs = PropCatalog.VerifiedWeaponAndUtilityPrefabs;
            Assert.NotEmpty(weaponPrefabs);

            var seenWeapons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var invalidWeapons = new List<string>();
            foreach (string prefab in weaponPrefabs)
            {
                Assert.False(string.IsNullOrWhiteSpace(prefab), "VerifiedWeaponAndUtilityPrefabs contains an empty/whitespace entry.");
                Assert.True(seenWeapons.Add(prefab), $"Duplicate weapon/utility prefab '{prefab}' in PropCatalog.VerifiedWeaponAndUtilityPrefabs.");
                if (!Valheim10VerifiedWeaponAndUtilityPrefabs.Contains(prefab))
                {
                    invalidWeapons.Add(prefab);
                }
            }

            Assert.True(
                invalidWeapons.Count == 0,
                $"Unverified weapon/utility prefabs in PropCatalog.VerifiedWeaponAndUtilityPrefabs: {string.Join(", ", invalidWeapons)}");

            string[] requiredWeaponsAndUtilities =
            {
                "KnifeChitin",
                "SwordIron",
                "MaceIron",
                "AtgeirIron",
                "BowHuntsman",
                "ArrowFrost",
                "SpearChitin",
                "Torch",
                "Lantern"
            };
            foreach (string required in requiredWeaponsAndUtilities)
            {
                Assert.Contains(required, weaponPrefabs);
            }
        }

        [Theory]
        [InlineData("TavernCourtyard.blueprint")]
        [InlineData("BlackForestOutpost.blueprint")]
        [InlineData("VikingMeadhall.blueprint")]
        [InlineData("VikingGreatHall.blueprint")]
        [InlineData("MountainKeep.blueprint")]
        [InlineData("DvergrDockyard.blueprint")]
        [InlineData("AshlandsCitadel.blueprint")]
        [InlineData("MistlandsLibrary.blueprint")]
        [InlineData("SunkenCryptCourtyard.blueprint")]
        [InlineData("DeepNorthMeadhall.blueprint")]
        public void BuiltInArenaBlueprint_PassesAllGeometryPrefabDiversityAndAntiEscapeInvariants(string fileName)
        {
            string bpPath = GetArenaBlueprintPath(fileName);
            Assert.True(File.Exists(bpPath), $"Missing built-in arena blueprint: {bpPath}");

            BlueprintDefinition def = BlueprintParser.ParseFile(bpPath);
            Assert.False(string.IsNullOrWhiteSpace(def.Name), $"{fileName}: #Name header must not be empty.");
            Assert.True(def.Pieces.Count >= 180, $"{fileName}: expected substantial arena piece count, got {def.Pieces.Count}.");

            // 1. 100% valid & verified Valheim 1.0 prefabs
            var invalidPrefabs = def.Pieces
                .Select(p => p.Prefab)
                .Where(pf => (!PropCatalog.ByPrefabName.ContainsKey(pf) && !PropCatalog.AllowedStructuralPrefabs.Contains(pf))
                             || !Valheim10VerifiedPrefabs.Contains(pf))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            Assert.True(
                invalidPrefabs.Count == 0,
                $"{fileName}: Found unrecognized or unverified prefabs: {string.Join(", ", invalidPrefabs)}");

            // 2. Spawn points exist, have floor support <= 1.5m XZ, and are >= 12m apart
            Assert.True(def.TryGetSnapPoint("HiderSpawn", out BlueprintSnapPoint hiderSpawn), $"{fileName}: Missing HiderSpawn snap point.");
            Assert.True(def.TryGetSnapPoint("SeekerSpawn", out BlueprintSnapPoint seekerSpawn), $"{fileName}: Missing SeekerSpawn snap point.");

            float spawnDist = DistanceXZ(hiderSpawn.Position, seekerSpawn.Position);
            Assert.True(spawnDist >= 12f, $"{fileName}: HiderSpawn and SeekerSpawn must be >= 12m apart (actual {spawnDist:F2}m).");

            var floorPieces = def.Pieces.Where(p => FloorPrefabs.Contains(p.Prefab)).ToList();
            Assert.True(
                floorPieces.Any(f => DistanceXZ(f.Position, hiderSpawn.Position) <= 1.5f && f.Position.Y <= hiderSpawn.Position.Y + 0.5f),
                $"{fileName}: HiderSpawn at ({hiderSpawn.Position.X},{hiderSpawn.Position.Y},{hiderSpawn.Position.Z}) lacks a supporting floor tile within 1.5m XZ.");
            Assert.True(
                floorPieces.Any(f => DistanceXZ(f.Position, seekerSpawn.Position) <= 1.5f && f.Position.Y <= seekerSpawn.Position.Y + 0.5f),
                $"{fileName}: SeekerSpawn at ({seekerSpawn.Position.X},{seekerSpawn.Position.Y},{seekerSpawn.Position.Z}) lacks a supporting floor tile within 1.5m XZ.");

            // 3. At least 16 distinct ChanceGroup IDs
            var distinctGroups = def.Pieces
                .Where(p => !string.IsNullOrWhiteSpace(p.ChanceGroup))
                .Select(p => p.ChanceGroup)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            Assert.True(
                distinctGroups.Count >= 16,
                $"{fileName}: Expected >= 16 distinct ChanceGroup IDs, found {distinctGroups.Count}.");

            // 4. Prop tier diversity (>= 5 Small, >= 5 Medium, >= 4 Large)
            var smallProps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mediumProps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var largeProps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (BlueprintPiece piece in def.Pieces)
            {
                if (PropCatalog.ByPrefabName.TryGetValue(piece.Prefab, out PropSeedDefinition seed))
                {
                    switch (seed.Tier)
                    {
                        case PropSizeTier.Small:
                            smallProps.Add(seed.PrefabName);
                            break;
                        case PropSizeTier.Medium:
                            mediumProps.Add(seed.PrefabName);
                            break;
                        case PropSizeTier.Large:
                            largeProps.Add(seed.PrefabName);
                            break;
                    }
                }
            }

            Assert.True(smallProps.Count >= 5, $"{fileName}: Expected >= 5 distinct Small props, found {smallProps.Count}.");
            Assert.True(mediumProps.Count >= 5, $"{fileName}: Expected >= 5 distinct Medium props, found {mediumProps.Count}.");
            Assert.True(largeProps.Count >= 4, $"{fileName}: Expected >= 4 distinct Large props, found {largeProps.Count}.");

            // 5. Dimension-aware gap-free perimeter wall coverage (Y = 0..7.5m+ across all 4 sides)
            var groundFloors = floorPieces.Where(f => f.Position.Y < 0.5f).ToList();
            Assert.NotEmpty(groundFloors);

            float minX = groundFloors.Min(f => f.Position.X) - 1.0f;
            float maxX = groundFloors.Max(f => f.Position.X) + 1.0f;
            float minZ = groundFloors.Min(f => f.Position.Z) - 1.0f;
            float maxZ = groundFloors.Max(f => f.Position.Z) + 1.0f;

            var wallBoxes = BuildWallBoxes(def.Pieces);
            Assert.NotEmpty(wallBoxes);

            var perimeterGaps = new List<string>();
            for (int yi = 0; yi < 16; yi++)
            {
                float y = 0.25f + yi * 0.5f; // Covers Y in [0.25, 7.75] (full 0..8m wall height)
                for (float x = minX + 0.25f; x <= maxX - 0.25f; x += 0.5f)
                {
                    if (!IsCovered(wallBoxes, x, y, minZ))
                    {
                        perimeterGaps.Add($"South({x:F2},{y:F2},{minZ:F2})");
                    }
                    if (!IsCovered(wallBoxes, x, y, maxZ))
                    {
                        perimeterGaps.Add($"North({x:F2},{y:F2},{maxZ:F2})");
                    }
                }

                for (float z = minZ + 0.25f; z <= maxZ - 0.25f; z += 0.5f)
                {
                    if (!IsCovered(wallBoxes, minX, y, z))
                    {
                        perimeterGaps.Add($"West({minX:F2},{y:F2},{z:F2})");
                    }
                    if (!IsCovered(wallBoxes, maxX, y, z))
                    {
                        perimeterGaps.Add($"East({maxX:F2},{y:F2},{z:F2})");
                    }
                }
            }

            Assert.True(
                perimeterGaps.Count == 0,
                $"{fileName}: Found {perimeterGaps.Count} perimeter wall gaps (first 5: {string.Join(", ", perimeterGaps.Take(5))}).");

            // Anti-escape vertical clearance (>= 2.8m below 8.0m perimeter wall top)
            float perimeterWallTopY = 8.0f;
            float maxElevatedPieceWithin3m = 0f;
            foreach (BlueprintPiece p in def.Pieces)
            {
                if (CeilingRoofPrefabs.Contains(p.Prefab))
                {
                    continue;
                }

                bool onPerimeterPlane =
                    Math.Abs(p.Position.X - minX) <= 1.1f ||
                    Math.Abs(p.Position.X - maxX) <= 1.1f ||
                    Math.Abs(p.Position.Z - minZ) <= 1.1f ||
                    Math.Abs(p.Position.Z - maxZ) <= 1.1f;

                bool isPerimeterCornerColumn =
                    (string.Equals(p.Prefab, "stone_pillar", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(p.Prefab, "wood_pole_log_4", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(p.Prefab, "blackmarble_column_2", StringComparison.OrdinalIgnoreCase)) &&
                    (Math.Abs(p.Position.X - minX) <= 1.6f ||
                     Math.Abs(p.Position.X - maxX) <= 1.6f ||
                     Math.Abs(p.Position.Z - minZ) <= 1.6f ||
                     Math.Abs(p.Position.Z - maxZ) <= 1.6f);

                if ((onPerimeterPlane && PerimeterEnclosurePrefabs.Contains(p.Prefab)) || isPerimeterCornerColumn)
                {
                    continue;
                }

                bool within3mOfWall =
                    (p.Position.X - minX) <= 3.0f ||
                    (maxX - p.Position.X) <= 3.0f ||
                    (p.Position.Z - minZ) <= 3.0f ||
                    (maxZ - p.Position.Z) <= 3.0f;

                if (within3mOfWall && p.Position.Y > maxElevatedPieceWithin3m)
                {
                    maxElevatedPieceWithin3m = p.Position.Y;
                }
            }

            float verticalClearance = perimeterWallTopY - maxElevatedPieceWithin3m;
            Assert.True(
                verticalClearance >= 2.8f,
                $"{fileName}: Anti-escape clearance violated: perimeterWallTopY ({perimeterWallTopY:F2}m) - maxElevatedPieceWithin3m ({maxElevatedPieceWithin3m:F2}m) = {verticalClearance:F2}m < 2.8m.");

            // 6. Staircase climbability for every elevated floor cluster (Y >= 1.5m)
            var elevatedFloors = floorPieces.Where(f => f.Position.Y >= 1.5f).ToList();
            var stairs = def.Pieces.Where(p => StairPrefabs.Contains(p.Prefab)).ToList();
            var clusters = BuildFloorClusters(elevatedFloors);

            for (int ci = 0; ci < clusters.Count; ci++)
            {
                List<BlueprintPiece> cluster = clusters[ci];
                float targetY = cluster.Min(f => f.Position.Y);
                bool reachable = CanClimbStairsToCluster(stairs, cluster, targetY);
                Assert.True(
                    reachable,
                    $"{fileName}: Elevated floor cluster #{ci} at Y={targetY:F2}m ({cluster.Count} tiles) has no valid connected staircase chain (step rise <= 1.1m) reaching it from ground level.");
            }

            // 7. Zero exact co-located (dist < 0.1m) non-floor structural overlaps
            var nonFloorStructural = def.Pieces
                .Where(p => PropCatalog.AllowedStructuralPrefabs.Contains(p.Prefab) && !FloorPrefabs.Contains(p.Prefab))
                .ToList();

            var overlaps = new List<string>();
            for (int i = 0; i < nonFloorStructural.Count; i++)
            {
                for (int j = i + 1; j < nonFloorStructural.Count; j++)
                {
                    BlueprintPiece a = nonFloorStructural[i];
                    BlueprintPiece b = nonFloorStructural[j];
                    float dist = Distance3D(a.Position, b.Position);
                    if (dist < 0.1f)
                    {
                        overlaps.Add($"{a.Prefab}({a.Position.X},{a.Position.Y},{a.Position.Z}) vs {b.Prefab}({b.Position.X},{b.Position.Y},{b.Position.Z}) [d={dist:F3}m]");
                    }
                }
            }

            Assert.True(
                overlaps.Count == 0,
                $"{fileName}: Found co-located non-floor structural overlaps: {string.Join("; ", overlaps.Take(5))}");

            // 8. Clear >= 2.0m head-height Seeker spawn exit along facing direction
            float qy = seekerSpawn.Rotation.Y;
            float qw = seekerSpawn.Rotation.W;
            float fx = 2f * qy * qw;
            float fz = 1f - 2f * qy * qy;
            float fLen = (float)Math.Sqrt(fx * fx + fz * fz);
            if (fLen > 0.001f)
            {
                fx /= fLen;
                fz /= fLen;
            }

            foreach (float step in new[] { 0.5f, 1.0f, 1.5f, 2.0f, 2.5f })
            {
                float px = seekerSpawn.Position.X + fx * step;
                float pz = seekerSpawn.Position.Z + fz * step;
                foreach (float sampleY in new[] { 0.5f, 1.0f, 1.5f, 1.95f })
                {
                    Assert.False(
                        IsCovered(wallBoxes, px, sampleY, pz),
                        $"{fileName}: Seeker exit blocked by solid wall at ({px:F2}, {sampleY:F2}, {pz:F2}).");
                }

                bool blockedByLowArch = def.Pieces.Any(p =>
                    (string.Equals(p.Prefab, "stone_arch", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(p.Prefab, "blackmarble_arch", StringComparison.OrdinalIgnoreCase)) &&
                    p.Position.Y < 2.5f &&
                    DistanceXZ(p.Position, new BlueprintVector3(px, 0f, pz)) < 1.5f);

                Assert.False(
                    blockedByLowArch,
                    $"{fileName}: Seeker exit at ({px:F2}, {pz:F2}) is obstructed by a low stone/blackmarble arch (Y < 2.5m).");
            }
        }

        [Fact]
        public void VikingGreatHall_OverhaulInvariants_SealedGablesBalustradesVaultedBraziersAndNoOutdoorNatureProps()
        {
            BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath("VikingGreatHall.blueprint"));

            // 1. Sealed East/West gable closures with flush Y=8 base and Y=13 ridge peaks (zero odd Y=9/11 bottom-pivot woodwall gaps)
            var gableWalls = def.Pieces.Where(p => Math.Abs(Math.Abs(p.Position.X) - 15.0f) < 0.1f && p.Position.Y >= 8.0f).ToList();
            Assert.Contains(gableWalls, p => string.Equals(p.Prefab, "wood_wall_roof_top", StringComparison.OrdinalIgnoreCase) && Math.Abs(p.Position.X + 15f) < 0.1f);
            Assert.Contains(gableWalls, p => string.Equals(p.Prefab, "wood_wall_roof_top", StringComparison.OrdinalIgnoreCase) && Math.Abs(p.Position.X - 15f) < 0.1f);
            Assert.DoesNotContain(gableWalls, p => string.Equals(p.Prefab, "woodwall", StringComparison.OrdinalIgnoreCase) && (Math.Abs(p.Position.Y - 9f) < 0.1f || Math.Abs(p.Position.Y - 11f) < 0.1f));

            // 2. R9 Full stone_floor_2x2 Viking flagstone ground floor (zero ground wood_floor, upstairs Y=3.0 mezzanine wood_floor intact)
            var groundWoodFloor = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "wood_floor", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y) < 0.05f).ToList();
            Assert.Empty(groundWoodFloor);

            var groundStoneFloor = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "stone_floor_2x2", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y) < 0.05f).ToList();
            Assert.Equal(165, groundStoneFloor.Count);

            var mezzanineWoodFloor = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "wood_floor", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y - 3.0f) < 0.05f).ToList();
            Assert.Equal(66, mezzanineWoodFloor.Count);

            // Zero < 0.1m co-located duplicate stone_floor_2x2 rows
            for (int i = 0; i < groundStoneFloor.Count; i++)
            {
                for (int j = i + 1; j < groundStoneFloor.Count; j++)
                {
                    float d = Distance3D(groundStoneFloor[i].Position, groundStoneFloor[j].Position);
                    Assert.True(d >= 0.1f, $"Co-located duplicate stone_floor_2x2 at ({groundStoneFloor[i].Position.X}, {groundStoneFloor[i].Position.Y}, {groundStoneFloor[i].Position.Z}) [d={d:F3}m].");
                }
            }

            // 2b. R9 Sleek Norse framed gallery balustrades (continuous darkwood_beam handrails Y=3.08/3.98, wood_pole balusters, spaced wood_beam_45 X-braces, zero legacy wood_fence/wood_beam_26 clutter)
            var legacyWoodFence = def.Pieces.Where(p => string.Equals(p.Prefab, "wood_fence", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.Empty(legacyWoodFence);

            var legacyPacked26 = def.Pieces.Where(p => string.Equals(p.Prefab, "wood_beam_26", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.Empty(legacyPacked26);

            var darkwoodLowerRails = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "darkwood_beam", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y - 3.08f) < 0.03f).ToList();
            Assert.True(darkwoodLowerRails.Count >= 28, $"Expected >= 28 continuous darkwood_beam lower handrails at Y=3.08, found {darkwoodLowerRails.Count}.");

            var darkwoodUpperRails = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "darkwood_beam", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y - 3.98f) < 0.03f).ToList();
            Assert.True(darkwoodUpperRails.Count >= 28, $"Expected >= 28 continuous darkwood_beam upper handrails at Y=3.98, found {darkwoodUpperRails.Count}.");

            var slenderBalusters = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "wood_pole", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Position.Y - 3.5f) < 0.05f).ToList();
            Assert.True(slenderBalusters.Count >= 28, $"Expected >= 28 slender wood_pole vertical balusters at Y=3.5, found {slenderBalusters.Count}.");

            var spacedCrossBraces = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "wood_beam_45", StringComparison.OrdinalIgnoreCase) &&
                p.Position.Y >= 2.8f && p.Position.Y <= 3.6f).ToList();
            Assert.True(spacedCrossBraces.Count >= 18 && spacedCrossBraces.Count <= 32, $"Expected clean spaced wood_beam_45 X-braces (18..32 pieces), found {spacedCrossBraces.Count}.");

            var danglingLoftPosts = def.Pieces.Where(p =>
                string.Equals(p.Prefab, "darkwood_pole", StringComparison.OrdinalIgnoreCase) &&
                p.Position.Y > 2.0f && p.Position.Y < 3.0f).ToList();
            Assert.Empty(danglingLoftPosts);

            // 3. Low vanilla piece_brazierceiling01 entries removed (replaced by 4 high vaulted custom 3D ph_iron_chandelier models in SkyArenaManager)
            var vanillaCeilingBraziers = def.Pieces.Where(p => string.Equals(p.Prefab, "piece_brazierceiling01", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.Empty(vanillaCeilingBraziers);

            // Confirm the 4 high vaulted nave crossbeams at X = -9, -3, 3, 9, Y = 8.0, Z = 0 remain intact to support the custom 3D chandeliers
            foreach (float cx in new[] { -9f, -3f, 3f, 9f })
            {
                bool hasCrossbeam = def.Pieces.Any(beam =>
                    string.Equals(beam.Prefab, "darkwood_beam", StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs(beam.Position.Y - 8.0f) <= 0.1f &&
                    Math.Abs(beam.Position.X - cx) <= 0.1f &&
                    Math.Abs(beam.Position.Z) <= 0.1f);
                Assert.True(hasCrossbeam, $"Missing vaulted nave darkwood_beam crossbeam at ({cx}, 8.0, 0) for custom 3D iron chandelier.");
            }

            // 4. Zero outdoor nature prefabs (rocks/trees/bushes) inside VikingGreatHall
            var outdoorProps = def.Pieces.Where(p => GroundedArenaLocator.IsOutdoorNaturePropName(p.Prefab)).ToList();
            Assert.Empty(outdoorProps);
        }

        [Fact]
        public void TavernCourtyard_CoversAll45DefaultWhitelistProps()
        {
            BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath("TavernCourtyard.blueprint"));
            var present = new HashSet<string>(def.Pieces.Select(p => p.Prefab), StringComparer.OrdinalIgnoreCase);

            var missing = PropCatalog.DefaultProps
                .Select(p => p.PrefabName)
                .Where(name => !present.Contains(name))
                .ToList();

            Assert.True(
                missing.Count == 0,
                $"TavernCourtyard.blueprint should cover all 45 PropCatalog.DefaultProps; missing: {string.Join(", ", missing)}");
        }

        [Fact]
        public void CompiledModAssembly_EmbedsAllNineDefaultArenaBlueprints()
        {
            Assert.Equal(10, BuiltInArenaFiles.Length);

            string modPath = LocateCompiledModAssembly();
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });

            var embeddedNames = modAssembly.MainModule.Resources
                .OfType<EmbeddedResource>()
                .Select(r => r.Name)
                .ToList();

            foreach (string fileName in BuiltInArenaFiles)
            {
                bool found = embeddedNames.Any(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
                Assert.True(
                    found,
                    $"Compiled ValheimPropHunt.dll is missing embedded resource for '{fileName}'. Found resources: [{string.Join(", ", embeddedNames)}]");
            }
        }

        private static List<Box3> BuildWallBoxes(IReadOnlyList<BlueprintPiece> pieces)
        {
            var boxes = new List<Box3>();
            foreach (BlueprintPiece p in pieces)
            {
                if (!WallDimensions.TryGetValue(p.Prefab, out var dims))
                {
                    continue;
                }

                bool rotated90 = Math.Abs(Math.Abs(p.Rotation.Y) - 0.7071068f) < 0.15f;
                float hx = (rotated90 ? dims.ThicknessZ : dims.WidthX) * 0.5f + 0.05f;
                float hz = (rotated90 ? dims.WidthX : dims.ThicknessZ) * 0.5f + 0.05f;
                float hy = dims.HeightY * 0.5f + 0.05f;

                boxes.Add(new Box3(
                    p.Position.X - hx, p.Position.X + hx,
                    p.Position.Y - hy, p.Position.Y + hy,
                    p.Position.Z - hz, p.Position.Z + hz));
            }

            return boxes;
        }

        private static bool IsCovered(List<Box3> boxes, float x, float y, float z)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Contains(x, y, z))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<List<BlueprintPiece>> BuildFloorClusters(List<BlueprintPiece> elevatedFloors)
        {
            var clusters = new List<List<BlueprintPiece>>();
            var visited = new bool[elevatedFloors.Count];

            for (int i = 0; i < elevatedFloors.Count; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<BlueprintPiece>();
                var queue = new Queue<int>();
                visited[i] = true;
                queue.Enqueue(i);

                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    cluster.Add(elevatedFloors[cur]);
                    for (int nxt = 0; nxt < elevatedFloors.Count; nxt++)
                    {
                        if (visited[nxt]) continue;
                        if (Math.Abs(elevatedFloors[cur].Position.Y - elevatedFloors[nxt].Position.Y) <= 0.5f &&
                            DistanceXZ(elevatedFloors[cur].Position, elevatedFloors[nxt].Position) <= 2.9f)
                        {
                            visited[nxt] = true;
                            queue.Enqueue(nxt);
                        }
                    }
                }

                clusters.Add(cluster);
            }

            return clusters;
        }

        private static bool CanClimbStairsToCluster(
            List<BlueprintPiece> stairs,
            List<BlueprintPiece> cluster,
            float targetFloorY)
        {
            var queue = new Queue<BlueprintPiece>();
            var visited = new HashSet<int>();

            for (int i = 0; i < stairs.Count; i++)
            {
                if (stairs[i].Position.Y <= 0.2f)
                {
                    visited.Add(i);
                    queue.Enqueue(stairs[i]);
                }
            }

            while (queue.Count > 0)
            {
                BlueprintPiece cur = queue.Dequeue();
                float stepTopY = cur.Position.Y + 1.0f;

                if (Math.Abs(stepTopY - targetFloorY) <= 0.25f &&
                    cluster.Any(tile => DistanceXZ(cur.Position, tile.Position) <= 2.6f))
                {
                    return true;
                }

                for (int i = 0; i < stairs.Count; i++)
                {
                    if (visited.Contains(i)) continue;
                    float dy = stairs[i].Position.Y - cur.Position.Y;
                    if (dy >= 0.5f && dy <= 1.1f && DistanceXZ(cur.Position, stairs[i].Position) <= 2.6f)
                    {
                        visited.Add(i);
                        queue.Enqueue(stairs[i]);
                    }
                }
            }

            return false;
        }

        private static float DistanceXZ(BlueprintVector3 a, BlueprintVector3 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Distance3D(BlueprintVector3 a, BlueprintVector3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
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

        private static string GetArenaBlueprintPath(string fileName)
        {
            return Path.Combine(FindRepoRoot(), "src", "ValheimPropHunt", "Arena", "DefaultArenas", fileName);
        }

        private static string LocateCompiledModAssembly()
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

            return modPath!;
        }
    }
}
