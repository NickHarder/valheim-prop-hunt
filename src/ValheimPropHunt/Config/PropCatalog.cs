using System;
using System.Collections.Generic;
using System.Globalization;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Config
{
    public readonly struct PropSeedDefinition
    {
        public PropSeedDefinition(
            string prefabName,
            PropSizeTier tier,
            float defaultMaxHp,
            float radiusHint,
            float heightHint)
        {
            PrefabName = prefabName;
            Tier = tier;
            DefaultMaxHp = defaultMaxHp;
            RadiusHint = radiusHint;
            HeightHint = heightHint;
        }

        public string PrefabName { get; }
        public PropSizeTier Tier { get; }
        public float DefaultMaxHp { get; }
        public float RadiusHint { get; }
        public float HeightHint { get; }
    }

    public readonly struct RulePresetValues
    {
        public RulePresetValues(
            RulePreset preset,
            string displayName,
            float preHideSeconds,
            float activeHuntSeconds,
            float autoTauntReminderSeconds,
            bool forceAutoTaunt,
            float wrongHitPenaltyHp,
            bool penalizeAirSwings,
            float disguiseCooldownSeconds,
            float tauntHealHp,
            float seekerSpeedMultiplier,
            float smallPropHp,
            float mediumPropHp,
            float largePropHp,
            int decoyChargesPerRound,
            int smokeChargesPerRound,
            int maxHuntDisguiseSwaps,
            ArenaWeatherPreset weatherPreset,
            PropTierFilter tierFilter,
            bool allowHiderJump,
            bool allowHiderSprint,
            bool possessPropMode = false,
            bool boobyTrapDecoys = true,
            float seekerEchoCooldownSeconds = 20f,
            bool ankleBiterEnabled = false,
            bool odinStormRingEnabled = false,
            bool odinRavensEnabled = false,
            bool forsakenSurgesEnabled = false,
            bool arenaPortalsAndMeadEnabled = false)
        {
            Preset = preset;
            DisplayName = displayName;
            PreHideSeconds = preHideSeconds;
            ActiveHuntSeconds = activeHuntSeconds;
            AutoTauntReminderSeconds = autoTauntReminderSeconds;
            ForceAutoTaunt = forceAutoTaunt;
            WrongHitPenaltyHp = wrongHitPenaltyHp;
            PenalizeAirSwings = penalizeAirSwings;
            DisguiseCooldownSeconds = disguiseCooldownSeconds;
            TauntHealHp = tauntHealHp;
            SeekerSpeedMultiplier = seekerSpeedMultiplier;
            SmallPropHp = smallPropHp;
            MediumPropHp = mediumPropHp;
            LargePropHp = largePropHp;
            DecoyChargesPerRound = decoyChargesPerRound;
            SmokeChargesPerRound = smokeChargesPerRound;
            MaxHuntDisguiseSwaps = maxHuntDisguiseSwaps;
            WeatherPreset = weatherPreset;
            TierFilter = tierFilter;
            AllowHiderJump = allowHiderJump;
            AllowHiderSprint = allowHiderSprint;
            PossessPropMode = possessPropMode;
            BoobyTrapDecoys = boobyTrapDecoys;
            SeekerEchoCooldownSeconds = seekerEchoCooldownSeconds;
            AnkleBiterEnabled = ankleBiterEnabled;
            OdinStormRingEnabled = odinStormRingEnabled;
            OdinRavensEnabled = odinRavensEnabled;
            ForsakenSurgesEnabled = forsakenSurgesEnabled;
            ArenaPortalsAndMeadEnabled = arenaPortalsAndMeadEnabled;
        }

        public RulePreset Preset { get; }
        public string DisplayName { get; }
        public float PreHideSeconds { get; }
        public float ActiveHuntSeconds { get; }
        public float AutoTauntReminderSeconds { get; }
        public bool ForceAutoTaunt { get; }
        public float WrongHitPenaltyHp { get; }
        public bool PenalizeAirSwings { get; }
        public float DisguiseCooldownSeconds { get; }
        public float TauntHealHp { get; }
        public float SeekerSpeedMultiplier { get; }
        public float SmallPropHp { get; }
        public float MediumPropHp { get; }
        public float LargePropHp { get; }
        public int DecoyChargesPerRound { get; }
        public int SmokeChargesPerRound { get; }
        public int MaxHuntDisguiseSwaps { get; }
        public ArenaWeatherPreset WeatherPreset { get; }
        public PropTierFilter TierFilter { get; }
        public bool AllowHiderJump { get; }
        public bool AllowHiderSprint { get; }
        public bool PossessPropMode { get; }
        public bool BoobyTrapDecoys { get; }
        public float SeekerEchoCooldownSeconds { get; }
        public bool AnkleBiterEnabled { get; }
        public bool OdinStormRingEnabled { get; }
        public bool OdinRavensEnabled { get; }
        public bool ForsakenSurgesEnabled { get; }
        public bool ArenaPortalsAndMeadEnabled { get; }
    }

    public static class PropCatalog
    {
        public static readonly IReadOnlyList<PropSeedDefinition> DefaultProps = Array.AsReadOnly(new[]
        {
            // Small (15 props, 60 HP default)
            new PropSeedDefinition("piece_chair", PropSizeTier.Small, 60f, 0.30f, 0.55f),
            new PropSeedDefinition("piece_chair02", PropSizeTier.Small, 60f, 0.32f, 0.80f),
            new PropSeedDefinition("piece_chair03", PropSizeTier.Small, 60f, 0.32f, 0.85f),
            new PropSeedDefinition("piece_chest_wood", PropSizeTier.Small, 60f, 0.38f, 0.65f),
            new PropSeedDefinition("piece_chest_private", PropSizeTier.Small, 60f, 0.35f, 0.60f),
            new PropSeedDefinition("piece_chest_barrel", PropSizeTier.Small, 60f, 0.35f, 0.80f),
            new PropSeedDefinition("piece_workbench_ext1", PropSizeTier.Small, 60f, 0.35f, 0.65f),
            new PropSeedDefinition("forge_ext1", PropSizeTier.Small, 60f, 0.35f, 0.75f),
            new PropSeedDefinition("forge_ext3", PropSizeTier.Small, 60f, 0.32f, 0.75f),
            new PropSeedDefinition("piece_workbench_ext3", PropSizeTier.Small, 60f, 0.30f, 0.70f),
            new PropSeedDefinition("piece_groundtorch_wood", PropSizeTier.Small, 60f, 0.30f, 0.85f),
            new PropSeedDefinition("piece_brazierfloor01", PropSizeTier.Small, 60f, 0.35f, 0.70f),
            new PropSeedDefinition("guard_stone", PropSizeTier.Small, 60f, 0.32f, 0.85f),
            new PropSeedDefinition("piece_beehive", PropSizeTier.Small, 60f, 0.36f, 0.85f),
            new PropSeedDefinition("Rock_3", PropSizeTier.Small, 60f, 0.40f, 0.65f),

            // Medium (15 props, 100 HP default)
            new PropSeedDefinition("piece_chest", PropSizeTier.Medium, 100f, 0.45f, 0.90f),
            new PropSeedDefinition("piece_table", PropSizeTier.Medium, 100f, 0.48f, 0.95f),
            new PropSeedDefinition("piece_table_round", PropSizeTier.Medium, 100f, 0.48f, 0.95f),
            new PropSeedDefinition("piece_bench01", PropSizeTier.Medium, 100f, 0.42f, 0.85f),
            new PropSeedDefinition("piece_logbench01", PropSizeTier.Medium, 100f, 0.42f, 0.80f),
            new PropSeedDefinition("piece_workbench", PropSizeTier.Medium, 100f, 0.50f, 1.15f),
            new PropSeedDefinition("piece_stonecutter", PropSizeTier.Medium, 100f, 0.48f, 1.10f),
            new PropSeedDefinition("piece_workbench_ext2", PropSizeTier.Medium, 100f, 0.48f, 1.25f),
            new PropSeedDefinition("forge_ext2", PropSizeTier.Medium, 100f, 0.42f, 1.05f),
            new PropSeedDefinition("forge_ext4", PropSizeTier.Medium, 100f, 0.45f, 1.10f),
            new PropSeedDefinition("fermenter", PropSizeTier.Medium, 100f, 0.48f, 1.30f),
            new PropSeedDefinition("wood_stack", PropSizeTier.Medium, 100f, 0.50f, 0.95f),
            new PropSeedDefinition("stone_pile", PropSizeTier.Medium, 100f, 0.50f, 0.90f),
            new PropSeedDefinition("RaspberryBush", PropSizeTier.Medium, 100f, 0.45f, 1.10f),
            new PropSeedDefinition("Beech_Sapling", PropSizeTier.Medium, 100f, 0.40f, 1.30f),

            // Large (15 props, 150 HP default)
            new PropSeedDefinition("piece_table_oak", PropSizeTier.Large, 150f, 0.55f, 1.15f),
            new PropSeedDefinition("bed", PropSizeTier.Large, 150f, 0.55f, 1.00f),
            new PropSeedDefinition("piece_bed02", PropSizeTier.Large, 150f, 0.55f, 1.15f),
            new PropSeedDefinition("piece_spinningwheel", PropSizeTier.Large, 150f, 0.48f, 1.40f),
            new PropSeedDefinition("piece_artisanstation", PropSizeTier.Large, 150f, 0.55f, 1.50f),
            new PropSeedDefinition("forge", PropSizeTier.Large, 150f, 0.55f, 1.55f),
            new PropSeedDefinition("piece_oven", PropSizeTier.Large, 150f, 0.55f, 1.65f),
            new PropSeedDefinition("piece_bathtub", PropSizeTier.Large, 150f, 0.55f, 1.25f),
            new PropSeedDefinition("hearth", PropSizeTier.Large, 150f, 0.55f, 1.45f),
            new PropSeedDefinition("bonfire", PropSizeTier.Large, 150f, 0.55f, 1.35f),
            new PropSeedDefinition("Cart", PropSizeTier.Large, 150f, 0.55f, 1.40f),
            new PropSeedDefinition("smelter", PropSizeTier.Large, 150f, 0.55f, 1.75f),
            new PropSeedDefinition("charcoal_kiln", PropSizeTier.Large, 150f, 0.55f, 1.80f),
            new PropSeedDefinition("Rock_4", PropSizeTier.Large, 150f, 0.55f, 1.45f),
            new PropSeedDefinition("piece_cartographytable", PropSizeTier.Large, 150f, 0.55f, 1.30f),
        });

        public static readonly IReadOnlyList<PropSeedDefinition> NaturalOpenWorldProps = Array.AsReadOnly(new[]
        {
            new PropSeedDefinition("BlueberryBush", PropSizeTier.Medium, 100f, 0.45f, 1.05f),
            new PropSeedDefinition("CloudberryBush", PropSizeTier.Small, 60f, 0.36f, 0.65f),
            new PropSeedDefinition("stubbe", PropSizeTier.Medium, 100f, 0.45f, 0.85f),
            new PropSeedDefinition("FirTree_small", PropSizeTier.Large, 150f, 0.50f, 1.85f),
            new PropSeedDefinition("FirTree_oldLog", PropSizeTier.Large, 150f, 0.52f, 1.15f),
            new PropSeedDefinition("PineTree_log", PropSizeTier.Large, 150f, 0.52f, 1.15f),
            new PropSeedDefinition("Pickable_Branch", PropSizeTier.Small, 60f, 0.30f, 0.50f),
            new PropSeedDefinition("Pickable_Stone", PropSizeTier.Small, 60f, 0.30f, 0.50f),
            new PropSeedDefinition("Pickable_Mushroom", PropSizeTier.Small, 60f, 0.30f, 0.48f),
            new PropSeedDefinition("Pickable_Mushroom_yellow", PropSizeTier.Small, 60f, 0.30f, 0.48f),
            new PropSeedDefinition("Pickable_Dandelion", PropSizeTier.Small, 60f, 0.30f, 0.50f),
            new PropSeedDefinition("Pickable_Thistle", PropSizeTier.Small, 60f, 0.32f, 0.60f),
            new PropSeedDefinition("wood_stack", PropSizeTier.Medium, 100f, 0.50f, 0.95f),
            new PropSeedDefinition("stone_pile", PropSizeTier.Medium, 100f, 0.50f, 0.90f),
        });

        /// <summary>
        /// Authentic Valheim 1.0 in-game assets across Feast Hall / Homestead, Meadows / Black Forest,
        /// Mistlands / Dvergr, and Plains / Mountain / Ashlands biomes. Merged into <see cref="PropWhitelist"/>
        /// at runtime only when the prefab exists in <c>ZNetScene.instance</c>.
        /// </summary>
        public static readonly IReadOnlyList<PropSeedDefinition> BiomeAndFeastHallVanillaProps = Array.AsReadOnly(new[]
        {
            // Feast Hall / Homestead (11)
            new PropSeedDefinition("piece_throne01", PropSizeTier.Medium, 100f, 0.45f, 1.35f),
            new PropSeedDefinition("piece_throne02", PropSizeTier.Medium, 100f, 0.45f, 1.40f),
            new PropSeedDefinition("armor_stand", PropSizeTier.Medium, 100f, 0.40f, 1.65f),
            new PropSeedDefinition("piece_cauldron", PropSizeTier.Small, 60f, 0.35f, 0.70f),
            new PropSeedDefinition("piece_cookingstation", PropSizeTier.Small, 60f, 0.36f, 0.75f),
            new PropSeedDefinition("piece_cookingstation_iron", PropSizeTier.Medium, 100f, 0.42f, 0.85f),
            new PropSeedDefinition("rug_deer", PropSizeTier.Small, 60f, 0.40f, 0.50f),
            new PropSeedDefinition("rug_wolf", PropSizeTier.Small, 60f, 0.42f, 0.50f),
            new PropSeedDefinition("rug_lox", PropSizeTier.Medium, 100f, 0.48f, 0.52f),
            new PropSeedDefinition("treasure_chest_stone", PropSizeTier.Medium, 100f, 0.45f, 0.85f),
            new PropSeedDefinition("piece_jackoturnip", PropSizeTier.Small, 60f, 0.30f, 0.55f),

            // Meadows / Black Forest (7)
            new PropSeedDefinition("Beech_small2", PropSizeTier.Large, 150f, 0.46f, 1.65f),
            new PropSeedDefinition("Birch1", PropSizeTier.Large, 150f, 0.50f, 1.80f),
            new PropSeedDefinition("Bush01", PropSizeTier.Small, 60f, 0.38f, 0.75f),
            new PropSeedDefinition("Bush02_en", PropSizeTier.Medium, 100f, 0.42f, 0.95f),
            new PropSeedDefinition("Pickable_Flint", PropSizeTier.Small, 60f, 0.30f, 0.45f),
            new PropSeedDefinition("Beech_log", PropSizeTier.Large, 150f, 0.52f, 1.10f),
            new PropSeedDefinition("Birch_log", PropSizeTier.Large, 150f, 0.52f, 1.10f),

            // Mistlands / Dvergr (11)
            new PropSeedDefinition("dvergrprops_crate", PropSizeTier.Small, 60f, 0.38f, 0.75f),
            new PropSeedDefinition("dvergrprops_barrel", PropSizeTier.Small, 60f, 0.36f, 0.85f),
            new PropSeedDefinition("dvergrprops_stool", PropSizeTier.Small, 60f, 0.30f, 0.55f),
            new PropSeedDefinition("dvergrprops_chair", PropSizeTier.Small, 60f, 0.32f, 0.80f),
            new PropSeedDefinition("dvergrprops_table", PropSizeTier.Medium, 100f, 0.48f, 0.95f),
            new PropSeedDefinition("dvergrprops_lantern_standing", PropSizeTier.Small, 60f, 0.30f, 1.15f),
            new PropSeedDefinition("piece_blackmarble_bench", PropSizeTier.Medium, 100f, 0.42f, 0.85f),
            new PropSeedDefinition("piece_blackmarble_table", PropSizeTier.Medium, 100f, 0.48f, 0.95f),
            new PropSeedDefinition("piece_blackmarble_throne", PropSizeTier.Large, 150f, 0.50f, 1.45f),
            new PropSeedDefinition("piece_wisplight", PropSizeTier.Small, 60f, 0.30f, 0.85f),
            new PropSeedDefinition("piece_magetable", PropSizeTier.Large, 150f, 0.52f, 1.20f),

            // Plains / Mountain / Ashlands (5)
            new PropSeedDefinition("goblin_totemholder", PropSizeTier.Medium, 100f, 0.38f, 1.30f),
            new PropSeedDefinition("goblin_bed", PropSizeTier.Medium, 100f, 0.48f, 0.75f),
            new PropSeedDefinition("piece_pot1", PropSizeTier.Small, 60f, 0.30f, 0.55f),
            new PropSeedDefinition("piece_pot2", PropSizeTier.Small, 60f, 0.30f, 0.60f),
            new PropSeedDefinition("piece_pot3", PropSizeTier.Small, 60f, 0.32f, 0.65f),
        });

        public static List<PropSeedDefinition> GetEffectivePropSeeds(bool includeNaturalOpenWorld)
        {
            var merged = new List<PropSeedDefinition>(
                DefaultProps.Count + (includeNaturalOpenWorld ? NaturalOpenWorldProps.Count : 0));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < DefaultProps.Count; i++)
            {
                PropSeedDefinition seed = DefaultProps[i];
                if (seen.Add(seed.PrefabName))
                {
                    merged.Add(seed);
                }
            }

            if (includeNaturalOpenWorld)
            {
                for (int i = 0; i < NaturalOpenWorldProps.Count; i++)
                {
                    PropSeedDefinition seed = NaturalOpenWorldProps[i];
                    if (seen.Add(seed.PrefabName))
                    {
                        merged.Add(seed);
                    }
                }
            }

            return merged;
        }

        public const float DynamicVillagePropMinMaxAxisMeters = 0.25f;
        public const float DynamicVillagePropMaxMaxAxisMeters = 5.50f;
        public const float DynamicVillagePropMinAxisMeters = 0.08f;

        /// <summary>
        /// Pure-C# bounds &amp; prefab-name guardrail for dynamic Open-World real-village prop morphing.
        /// Allows authentic village props (barrels, tables, benches, stools, chests, crates, wood stacks,
        /// beehives, banners, tanning racks, cooking stations, cauldrons, shields, targets, rocks, bushes,
        /// stumps, torches, campfires, baskets, pots, decorative carts, etc.) while rejecting players,
        /// creatures, doors, portals, beds, ships, live vagons, tombstones, wards, ore veins, structural
        /// walls/roofs/floors/houses/dungeons, and oversized or microscopic meshes.
        /// </summary>
        public static bool IsSafeDynamicVillagePropNameAndBounds(
            string prefabName,
            float maxAxisMeters,
            float minAxisMeters,
            bool isCharacterOrPlayer,
            bool isDoorOrPortal)
        {
            if (isCharacterOrPlayer || isDoorOrPortal || string.IsNullOrWhiteSpace(prefabName))
            {
                return false;
            }

            if (float.IsNaN(maxAxisMeters) || float.IsInfinity(maxAxisMeters) ||
                float.IsNaN(minAxisMeters) || float.IsInfinity(minAxisMeters))
            {
                return false;
            }

            if (maxAxisMeters < DynamicVillagePropMinMaxAxisMeters ||
                maxAxisMeters > DynamicVillagePropMaxMaxAxisMeters ||
                minAxisMeters < DynamicVillagePropMinAxisMeters ||
                minAxisMeters > maxAxisMeters + 0.001f)
            {
                return false;
            }

            string normalized = prefabName.Trim();
            if (normalized.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(0, normalized.Length - "(Clone)".Length).Trim();
            }

            if (normalized.Length == 0)
            {
                return false;
            }

            string lower = normalized.ToLowerInvariant();

            // Players, characters, spawners
            if (lower == "player" ||
                lower.StartsWith("player_", StringComparison.Ordinal) ||
                lower.Contains("character") ||
                lower.Contains("spawner"))
            {
                return false;
            }

            // Wall-mounted & ceiling-hung prefabs (never disguise as a hanging banner/torch/brazier/sign upright on dirt)
            if (lower.Contains("piece_banner") ||
                lower.Contains("piece_walltorch") ||
                lower.Contains("piece_brazierceiling") ||
                lower == "sign" ||
                lower.StartsWith("sign_", StringComparison.Ordinal) ||
                lower.EndsWith("_sign", StringComparison.Ordinal))
            {
                return false;
            }

            // Doors, gates, portals, beds, ships, vagons, tombstones, wards, ore veins
            if (lower.Contains("door") ||
                lower.Contains("gate") ||
                lower.Contains("shutter") ||
                lower.Contains("teleport") ||
                lower.Contains("portal") ||
                lower.Contains("bed") ||
                lower.Contains("ship") ||
                lower.Contains("karve") ||
                lower.Contains("drakkar") ||
                lower == "raft" ||
                lower.StartsWith("raft_", StringComparison.Ordinal) ||
                lower.EndsWith("_raft", StringComparison.Ordinal) ||
                lower.Contains("vagon") ||
                lower.Contains("tombstone") ||
                lower.Contains("privatearea") ||
                lower.Contains("minerock"))
            {
                return false;
            }

            // Large structural walls, roofs, floors, houses, terrain, locations, dungeons
            if (lower.Contains("wood_wall") ||
                lower.Contains("woodwall") ||
                lower.Contains("wood_roof") ||
                lower.Contains("wood_floor") ||
                lower.Contains("stone_wall") ||
                lower.Contains("stone_floor") ||
                lower.Contains("stone_roof") ||
                lower.Contains("stone_arch") ||
                lower.Contains("stone_stair") ||
                lower.Contains("stone_pillar") ||
                lower.Contains("wood_stair") ||
                lower.Contains("wood_stepladder") ||
                lower.Contains("wood_beam") ||
                lower.Contains("wood_pole") ||
                lower.Contains("darkwood_roof") ||
                lower.Contains("darkwood_beam") ||
                lower.Contains("darkwood_pole") ||
                lower.Contains("darkwood_arch") ||
                lower.Contains("grausten") ||
                lower.Contains("blackmarble") ||
                lower.Contains("terrain") ||
                lower.Contains("heightmap") ||
                lower.Contains("location") ||
                lower.Contains("dungeon") ||
                lower.Contains("house") ||
                lower.Contains("village") ||
                lower.Contains("ruin") ||
                lower.Contains("tower") ||
                lower.Contains("crypt") ||
                lower.Contains("_wall") ||
                lower.StartsWith("wall_", StringComparison.Ordinal) ||
                lower.Contains("_roof") ||
                lower.StartsWith("roof_", StringComparison.Ordinal) ||
                lower.Contains("_floor") ||
                lower.StartsWith("floor_", StringComparison.Ordinal) ||
                lower == "floor")
            {
                return false;
            }

            return true;
        }

        public static PropSizeTier ClassifyDynamicPropTier(float maxAxisMeters)
        {
            if (maxAxisMeters <= 1.15f)
            {
                return PropSizeTier.Small;
            }

            if (maxAxisMeters <= 2.35f)
            {
                return PropSizeTier.Medium;
            }

            return PropSizeTier.Large;
        }

        public static readonly IReadOnlyDictionary<string, PropSeedDefinition> ByPrefabName = BuildByPrefabName();

        public static readonly HashSet<string> AllowedStructuralPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "stone_floor_2x2",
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
            "wood_wall_roof",
            "wood_wall_roof_45",
            "wood_wall_roof_top",
            "wood_wall_log",
            "wood_wall_log_4x0.5",
            "wood_fence",
            "wood_pole",
            "wood_pole2",
            "wood_pole_log_4",
            "wood_beam",
            "wood_beam_26",
            "wood_beam_45",
            "wood_stair",
            "wood_stepladder",
            "wood_roof_45",
            "wood_roof_top_45",
            "darkwood_roof",
            "darkwood_roof_top",
            "darkwood_roof_45",
            "darkwood_roof_top_45",
            "darkwood_beam",
            "darkwood_pole",
            "darkwood_arch",
            "darkwood_gate",
            "blackmarble_floor",
            "blackmarble_2x2x2",
            "blackmarble_2x2x1",
            "blackmarble_2x1x1",
            "blackmarble_1x1",
            "blackmarble_column_2",
            "blackmarble_stair",
            "blackmarble_arch",
            "wood_door",
            "iron_grate",
            "piece_brazierceiling01",
            "piece_banner01",
            "piece_banner02",
            "piece_banner04",
        };

        public static readonly IReadOnlyList<string> VerifiedTauntPrefabs = Array.AsReadOnly(new[]
        {
            "sfx_greydwarf_alerted",
            "sfx_boar_alerted",
            "sfx_neck_alerted",
            "sfx_deer_alerted",
            "sfx_wood_break",
            "sfx_coins_placed"
        });

        public static readonly IReadOnlyList<string> VerifiedVfxPrefabs = Array.AsReadOnly(new[]
        {
            "vfx_odin_despawn",
            "vfx_SawDust"
        });

        public static readonly IReadOnlyList<string> VerifiedWeaponAndUtilityPrefabs = Array.AsReadOnly(new[]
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
        });

        public static RulePresetValues GetRulePresetValues(RulePreset preset)
        {
            switch (preset)
            {
                case RulePreset.PartyChaos:
                    return new RulePresetValues(
                        RulePreset.PartyChaos,
                        "Party Chaos",
                        preHideSeconds: 25f,
                        activeHuntSeconds: 180f,
                        autoTauntReminderSeconds: 35f,
                        forceAutoTaunt: true,
                        wrongHitPenaltyHp: 3f,
                        penalizeAirSwings: false,
                        disguiseCooldownSeconds: 1f,
                        tauntHealHp: 12f,
                        seekerSpeedMultiplier: 1.12f,
                        smallPropHp: 70f,
                        mediumPropHp: 110f,
                        largePropHp: 160f,
                        decoyChargesPerRound: 3,
                        smokeChargesPerRound: 3,
                        maxHuntDisguiseSwaps: -1,
                        weatherPreset: ArenaWeatherPreset.GoldenSunset,
                        tierFilter: PropTierFilter.All,
                        allowHiderJump: true,
                        allowHiderSprint: true,
                        possessPropMode: false,
                        boobyTrapDecoys: true,
                        seekerEchoCooldownSeconds: 15f,
                        ankleBiterEnabled: true,
                        odinStormRingEnabled: false,
                        odinRavensEnabled: true,
                        forsakenSurgesEnabled: true,
                        arenaPortalsAndMeadEnabled: true);

                case RulePreset.Hardcore:
                    return new RulePresetValues(
                        RulePreset.Hardcore,
                        "Hardcore",
                        preHideSeconds: 30f,
                        activeHuntSeconds: 210f,
                        autoTauntReminderSeconds: 45f,
                        forceAutoTaunt: true,
                        wrongHitPenaltyHp: 12f,
                        penalizeAirSwings: true,
                        disguiseCooldownSeconds: 5f,
                        tauntHealHp: 0f,
                        seekerSpeedMultiplier: 1.05f,
                        smallPropHp: 45f,
                        mediumPropHp: 85f,
                        largePropHp: 130f,
                        decoyChargesPerRound: 0,
                        smokeChargesPerRound: 0,
                        maxHuntDisguiseSwaps: 1,
                        weatherPreset: ArenaWeatherPreset.MistyFog,
                        tierFilter: PropTierFilter.All,
                        allowHiderJump: false,
                        allowHiderSprint: true,
                        possessPropMode: false,
                        boobyTrapDecoys: false,
                        seekerEchoCooldownSeconds: 0f,
                        ankleBiterEnabled: false,
                        odinStormRingEnabled: false,
                        odinRavensEnabled: false,
                        forsakenSurgesEnabled: false,
                        arenaPortalsAndMeadEnabled: false);

                case RulePreset.NightHunt:
                    return new RulePresetValues(
                        RulePreset.NightHunt,
                        "Night Hunt",
                        preHideSeconds: 40f,
                        activeHuntSeconds: 240f,
                        autoTauntReminderSeconds: 45f,
                        forceAutoTaunt: true,
                        wrongHitPenaltyHp: 6f,
                        penalizeAirSwings: false,
                        disguiseCooldownSeconds: 3f,
                        tauntHealHp: 8f,
                        seekerSpeedMultiplier: 1.08f,
                        smallPropHp: 60f,
                        mediumPropHp: 100f,
                        largePropHp: 150f,
                        decoyChargesPerRound: 1,
                        smokeChargesPerRound: 2,
                        maxHuntDisguiseSwaps: 3,
                        weatherPreset: ArenaWeatherPreset.MidnightTorchlight,
                        tierFilter: PropTierFilter.All,
                        allowHiderJump: true,
                        allowHiderSprint: true,
                        possessPropMode: false,
                        boobyTrapDecoys: true,
                        seekerEchoCooldownSeconds: 18f,
                        ankleBiterEnabled: false,
                        odinStormRingEnabled: false,
                        odinRavensEnabled: true,
                        forsakenSurgesEnabled: false,
                        arenaPortalsAndMeadEnabled: false);

                case RulePreset.TinyTerror:
                    return new RulePresetValues(
                        RulePreset.TinyTerror,
                        "Tiny Terror",
                        preHideSeconds: 30f,
                        activeHuntSeconds: 180f,
                        autoTauntReminderSeconds: 30f,
                        forceAutoTaunt: true,
                        wrongHitPenaltyHp: 4f,
                        penalizeAirSwings: false,
                        disguiseCooldownSeconds: 1.5f,
                        tauntHealHp: 5f,
                        seekerSpeedMultiplier: 1.12f,
                        smallPropHp: 50f,
                        mediumPropHp: 80f,
                        largePropHp: 120f,
                        decoyChargesPerRound: 2,
                        smokeChargesPerRound: 1,
                        maxHuntDisguiseSwaps: 2,
                        weatherPreset: ArenaWeatherPreset.ClearNoon,
                        tierFilter: PropTierFilter.SmallOnly,
                        allowHiderJump: true,
                        allowHiderSprint: true,
                        possessPropMode: false,
                        boobyTrapDecoys: true,
                        seekerEchoCooldownSeconds: 15f,
                        ankleBiterEnabled: true,
                        odinStormRingEnabled: false,
                        odinRavensEnabled: false,
                        forsakenSurgesEnabled: false,
                        arenaPortalsAndMeadEnabled: false);

                case RulePreset.Classic:
                default:
                    return new RulePresetValues(
                        RulePreset.Classic,
                        "Classic",
                        preHideSeconds: 35f,
                        activeHuntSeconds: 240f,
                        autoTauntReminderSeconds: 60f,
                        forceAutoTaunt: true,
                        wrongHitPenaltyHp: 5f,
                        penalizeAirSwings: false,
                        disguiseCooldownSeconds: 2f,
                        tauntHealHp: 8f,
                        seekerSpeedMultiplier: 1.07f,
                        smallPropHp: 60f,
                        mediumPropHp: 100f,
                        largePropHp: 150f,
                        decoyChargesPerRound: 1,
                        smokeChargesPerRound: 1,
                        maxHuntDisguiseSwaps: -1,
                        weatherPreset: ArenaWeatherPreset.ClearNoon,
                        tierFilter: PropTierFilter.All,
                        allowHiderJump: true,
                        allowHiderSprint: true,
                        possessPropMode: false,
                        boobyTrapDecoys: true,
                        seekerEchoCooldownSeconds: 20f,
                        ankleBiterEnabled: false,
                        odinStormRingEnabled: false,
                        odinRavensEnabled: false,
                        forsakenSurgesEnabled: false,
                        arenaPortalsAndMeadEnabled: false);
            }
        }

        public static string GetModeDescription(MatchMode mode)
        {
            return GetModeDescription(mode, "G");
        }

        public static string GetModeDescription(MatchMode mode, string disguiseKeyLabel)
        {
            string swapKey = string.IsNullOrWhiteSpace(disguiseKeyLabel) ? "G" : disguiseKeyLabel;
            switch (mode)
            {
                case MatchMode.Standard:
                    return "Classic Prop Hunt: Hiders disguise as props while Seekers hunt before time expires.";
                case MatchMode.PracticeHider:
                    return "Solo Hider sandbox: practice disguises, prop rotation, locking, and escapes.";
                case MatchMode.PracticeSeeker:
                    return "Solo Seeker sandbox: hunt moving decoy props across the sky arena.";
                case MatchMode.Infected:
                    return "Eliminated Hiders respawn as Seekers until everyone is caught or time runs out.";
                case MatchMode.PropRoulette:
                    return "Hiders automatically morph into a random prop on a repeating timer.";
                case MatchMode.Doppelganger:
                    return "Extra mimic props clutter the arena and emit phantom taunts to fool Seekers.";
                case MatchMode.TagSwap:
                    return "Tagging a Hider swaps roles instead of eliminating — stay a Hider when the clock hits zero.";
                case MatchMode.FreezeTag:
                    return "Caught Hiders freeze into statues; teammates can stand nearby to thaw them out.";
                case MatchMode.HunterRevenge:
                    return "Small-prop Hiders can Ankle-Biter Tackle Seekers to stun and fight back during the hunt.";
                case MatchMode.StormRoyale:
                    return "Odin's closing storm ring forces Hiders and Seekers inward as the clock counts down.";
                case MatchMode.WispHunt:
                    return "Thick Mistlands fog blankets the arena while Seekers carry glowing Dvergr Wisplights that part the shroud.";
                case MatchMode.GuessWho:
                    return $"Blend into a crowd of 24–36 wandering Dvergr & Viking villagers, swap bodies with [{swapKey}], and complete covert Rune-Touch tasks while Seekers hunt.";
                default:
                    return "Prop Hunt match mode.";
            }
        }

        /// <summary>
        /// Pure-C# keycap label formatter for Unity <c>KeyCode</c> enum names (shared by tests &amp; UI).
        /// </summary>
        public static string FormatKeyLabelName(string rawKeyName)
        {
            if (string.IsNullOrWhiteSpace(rawKeyName))
            {
                return "None";
            }

            switch (rawKeyName)
            {
                case "None": return "None";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "BackQuote": return "`";
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
                case "Backslash": return "\\";
                case "Minus": return "-";
                case "Equals": return "=";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Alpha0": return "0";
                case "Alpha1": return "1";
                case "Alpha2": return "2";
                case "Alpha3": return "3";
                case "Alpha4": return "4";
                case "Alpha5": return "5";
                case "Alpha6": return "6";
                case "Alpha7": return "7";
                case "Alpha8": return "8";
                case "Alpha9": return "9";
                case "Keypad0": return "Num0";
                case "Keypad1": return "Num1";
                case "Keypad2": return "Num2";
                case "Keypad3": return "Num3";
                case "Keypad4": return "Num4";
                case "Keypad5": return "Num5";
                case "Keypad6": return "Num6";
                case "Keypad7": return "Num7";
                case "Keypad8": return "Num8";
                case "Keypad9": return "Num9";
                case "LeftControl": return "LCtrl";
                case "RightControl": return "RCtrl";
                case "LeftShift": return "LShift";
                case "RightShift": return "RShift";
                case "LeftAlt": return "LAlt";
                case "RightAlt": return "RAlt";
                case "LeftCommand": return "LCmd";
                case "RightCommand": return "RCmd";
                case "Return": return "Enter";
                case "Escape": return "Esc";
                case "Backspace": return "Bksp";
                case "Delete": return "Del";
                case "Space": return "Space";
                case "Tab": return "Tab";
                case "UpArrow": return "Up";
                case "DownArrow": return "Down";
                case "LeftArrow": return "Left";
                case "RightArrow": return "Right";
                case "Mouse0": return "LMB";
                case "Mouse1": return "RMB";
                case "Mouse2": return "MMB";
                case "Mouse3": return "MB4";
                case "Mouse4": return "MB5";
                default: return rawKeyName;
            }
        }

        /// <summary>
        /// Pure-C# 1-line newcomer role, objective, and primary-keybind cue for round start &amp; HUD clarity
        /// across all 12 <see cref="MatchMode"/> values for both Hider and Seeker roles.
        /// </summary>
        public static string FormatRoleObjectiveCue(MatchMode mode, bool isSeeker)
        {
            return FormatRoleObjectiveCue(mode, isSeeker, "G", "Q", "E", "F", "T", "C", "K", "R", "E");
        }

        public static string FormatRoleObjectiveCue(
            MatchMode mode,
            bool isSeeker,
            string disguiseKey,
            string rotLeftKey,
            string rotRightKey,
            string lockKey,
            string tauntKey,
            string smokeKey,
            string tackleKey,
            string reconKey,
            string useKey = "E")
        {
            string g = string.IsNullOrWhiteSpace(disguiseKey) ? "G" : disguiseKey;
            string q = string.IsNullOrWhiteSpace(rotLeftKey) ? "Q" : rotLeftKey;
            string e = string.IsNullOrWhiteSpace(rotRightKey) ? "E" : rotRightKey;
            string f = string.IsNullOrWhiteSpace(lockKey) ? "F" : lockKey;
            string t = string.IsNullOrWhiteSpace(tauntKey) ? "T" : tauntKey;
            string c = string.IsNullOrWhiteSpace(smokeKey) ? "C" : smokeKey;
            string k = string.IsNullOrWhiteSpace(tackleKey) ? "K" : tackleKey;
            string r = string.IsNullOrWhiteSpace(reconKey) ? "R" : reconKey;
            string u = string.IsNullOrWhiteSpace(useKey) ? "E" : useKey;

            if (isSeeker)
            {
                switch (mode)
                {
                    case MatchMode.Standard:
                        return $"SEEKER — Hunt disguised props with your weapons & [{r}] Recon Ping! Beware decoy traps!";
                    case MatchMode.PracticeHider:
                        return $"SEEKER PRACTICE — Test weapon swings, [2] utility & [{r}] Recon Ping around the arena!";
                    case MatchMode.PracticeSeeker:
                        return $"SEEKER PRACTICE — Track taunting decoy props with weapons & [{r}] Recon Ping to clear them all!";
                    case MatchMode.Infected:
                        return $"SEEKER (INFECTED) — Hunt props with weapons & [{r}] Recon Ping! Every catch grows the Seeker pack!";
                    case MatchMode.PropRoulette:
                        return $"SEEKER (ROULETTE) — Watch for props auto-morphing on the timer! Sweep with weapons & [{r}] Recon Ping!";
                    case MatchMode.Doppelganger:
                        return $"SEEKER (DOPPELGANGER) — Extra mimic props clutter the arena! Use [{r}] Recon Ping & watch for fake taunts!";
                    case MatchMode.TagSwap:
                        return $"SEEKER (TAG SWAP) — Tag any disguised prop with weapons or [{r}] Recon Ping to swap into a Hider!";
                    case MatchMode.FreezeTag:
                        return $"SEEKER (FREEZE TAG) — Freeze every Hider with weapons & [{r}] Recon Ping—guard statues from rescues!";
                    case MatchMode.HunterRevenge:
                        return $"SEEKER (REVENGE) — Hunt props with weapons & [{r}] Recon Ping—watch out for small-prop [{k}] tackles!";
                    case MatchMode.StormRoyale:
                        return $"SEEKER (STORM) — Odin's storm pushes props inward! Hunt inside the ring with weapons & [{r}] Recon Ping!";
                    case MatchMode.WispHunt:
                        return $"SEEKER (WISPLIGHT) — Your Wisplight parts the fog! Hunt props with weapons & [{r}] Recon Ping!";
                    case MatchMode.GuessWho:
                        return $"SEEKER (GUESS WHO) — Spot human players acting odd in the villager crowd! Use weapons & [{r}] Recon Ping!";
                    default:
                        return $"SEEKER — Hunt disguised props with your weapons & [{r}] Recon Ping! Beware decoy traps!";
                }
            }

            switch (mode)
            {
                case MatchMode.Standard:
                    return $"HIDER — Aim at any village prop & press [{u}]/[{g}] to disguise, [{f}] to lock! Outlast the Seekers!";
                case MatchMode.PracticeHider:
                    return $"HIDER PRACTICE — Aim at any prop & press [{u}]/[{g}] to disguise, [{q}]/[{e}] to rotate, [{f}] to lock!";
                case MatchMode.PracticeSeeker:
                    return $"HIDER PRACTICE — Aim at any prop & press [{u}]/[{g}] to disguise, [{f}] to lock & test escape tools!";
                case MatchMode.Infected:
                    return $"HIDER (INFECTED) — Disguise with [{u}]/[{g}] & [{f}] lock! Caught Hiders turn into Seekers—survive!";
                case MatchMode.PropRoulette:
                    return $"HIDER (ROULETTE) — Your disguise auto-morphs on a timer! Use [{f}] lock & [{c}] smoke to reposition!";
                case MatchMode.Doppelganger:
                    return $"HIDER (DOPPELGANGER) — Blend among mimic decoys with [{u}]/[{g}], [{f}] lock & [{t}] phantom taunts!";
                case MatchMode.TagSwap:
                    return $"HIDER (TAG SWAP) — Disguise with [{u}]/[{g}] & evade tags—be a Hider when the clock hits zero!";
                case MatchMode.FreezeTag:
                    return $"HIDER (FREEZE TAG) — Disguise with [{u}]/[{g}] & [{f}] lock! Stand near frozen allies for 2s to thaw them!";
                case MatchMode.HunterRevenge:
                    return $"HIDER (REVENGE) — Morph into a small prop with [{u}]/[{g}] & press [{k}] to Ankle-Biter tackle Seekers!";
                case MatchMode.StormRoyale:
                    return $"HIDER (STORM) — Disguise with [{u}]/[{g}] & stay inside Odin's shrinking storm ring! Outlast Seekers!";
                case MatchMode.WispHunt:
                    return $"HIDER (WISPLIGHT) — Use the Mistlands fog, [{u}]/[{g}] disguise & [{f}] lock to slip past Seeker lanterns!";
                case MatchMode.GuessWho:
                    return $"HIDER (GUESS WHO) — Blend into the villager crowd, press [{g}] to body-swap & [{u}] on Rune Tasks!";
                default:
                    return $"HIDER — Aim at any village prop & press [{u}]/[{g}] to disguise, [{f}] to lock! Outlast the Seekers!";
            }
        }

        public static string GetPresetDescription(RulePreset preset)
        {
            switch (preset)
            {
                case RulePreset.Custom:
                    return "Custom ruleset modified from a base preset.";
                case RulePreset.Classic:
                    return "Balanced Valheim Prop Hunt rules, clear noon skies, and standard timers.";
                case RulePreset.PartyChaos:
                    return "Fast swaps, extra decoys & smoke puffs, low whiff penalty, and golden sunset skies.";
                case RulePreset.Hardcore:
                    return "Steep whiff penalties, air swings punished, misty fog, no decoys, and no echo pulse.";
                case RulePreset.NightHunt:
                    return "Torchlit midnight hunt with extra smoke escapes and atmospheric shadows.";
                case RulePreset.TinyTerror:
                    return "Small props only, brisk hunt timer, extra decoys, and frantic chases.";
                default:
                    return "Prop Hunt rule preset.";
            }
        }

        public static string NormalizeToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            char[] buf = new char[raw.Length];
            int count = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c))
                {
                    buf[count++] = char.ToLowerInvariant(c);
                }
            }

            return new string(buf, 0, count);
        }

        public static bool TryParseBoolValue(string rawValue, bool currentValue, out bool parsed)
        {
            if (string.IsNullOrEmpty(rawValue) || string.Equals(rawValue, "toggle", StringComparison.OrdinalIgnoreCase))
            {
                parsed = !currentValue;
                return true;
            }

            if (string.Equals(rawValue, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "yes", StringComparison.OrdinalIgnoreCase) ||
                rawValue == "1")
            {
                parsed = true;
                return true;
            }

            if (string.Equals(rawValue, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "no", StringComparison.OrdinalIgnoreCase) ||
                rawValue == "0")
            {
                parsed = false;
                return true;
            }

            parsed = currentValue;
            return false;
        }

        public static bool TryParseCompetitiveMode(string rawValue, out MatchMode mode)
        {
            mode = MatchMode.Standard;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) &&
                Enum.IsDefined(typeof(MatchMode), num))
            {
                MatchMode numericMode = (MatchMode)num;
                if (numericMode.IsCompetitive())
                {
                    mode = numericMode;
                    return true;
                }
                return false;
            }

            switch (NormalizeToken(rawValue))
            {
                case "standard":
                case "classic":
                    mode = MatchMode.Standard;
                    return true;
                case "infected":
                case "infection":
                    mode = MatchMode.Infected;
                    return true;
                case "proproulette":
                case "roulette":
                    mode = MatchMode.PropRoulette;
                    return true;
                case "doppelganger":
                case "mimic":
                case "mimics":
                    mode = MatchMode.Doppelganger;
                    return true;
                case "tagswap":
                case "swap":
                case "tag":
                    mode = MatchMode.TagSwap;
                    return true;
                case "freezetag":
                case "freeze":
                    mode = MatchMode.FreezeTag;
                    return true;
                case "hunterrevenge":
                case "revenge":
                case "anklebiter":
                    mode = MatchMode.HunterRevenge;
                    return true;
                case "stormroyale":
                case "odinstorm":
                case "odinsstorm":
                case "storm":
                case "royale":
                    mode = MatchMode.StormRoyale;
                    return true;
                case "wisphunt":
                case "wisplight":
                case "wisplighthunt":
                case "shroud":
                    mode = MatchMode.WispHunt;
                    return true;
                case "guesswho":
                case "villager":
                case "crowd":
                    mode = MatchMode.GuessWho;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryParseWeatherPreset(string rawValue, out ArenaWeatherPreset preset)
        {
            preset = ArenaWeatherPreset.ClearNoon;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) &&
                Enum.IsDefined(typeof(ArenaWeatherPreset), num))
            {
                preset = (ArenaWeatherPreset)num;
                return true;
            }

            switch (NormalizeToken(rawValue))
            {
                case "clearnoon":
                case "clear":
                case "noon":
                case "day":
                    preset = ArenaWeatherPreset.ClearNoon;
                    return true;
                case "goldensunset":
                case "sunset":
                case "dusk":
                    preset = ArenaWeatherPreset.GoldenSunset;
                    return true;
                case "midnighttorchlight":
                case "midnight":
                case "night":
                case "torchlight":
                    preset = ArenaWeatherPreset.MidnightTorchlight;
                    return true;
                case "mistyfog":
                case "misty":
                case "fog":
                    preset = ArenaWeatherPreset.MistyFog;
                    return true;
                case "thunderstorm":
                case "thunder":
                case "storm":
                    preset = ArenaWeatherPreset.Thunderstorm;
                    return true;
                case "blizzard":
                case "snow":
                case "snowstorm":
                    preset = ArenaWeatherPreset.Blizzard;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryParseTierFilter(string rawValue, out PropTierFilter filter)
        {
            filter = PropTierFilter.All;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) &&
                Enum.IsDefined(typeof(PropTierFilter), num))
            {
                filter = (PropTierFilter)num;
                return true;
            }

            switch (NormalizeToken(rawValue))
            {
                case "all":
                    filter = PropTierFilter.All;
                    return true;
                case "smallonly":
                case "small":
                    filter = PropTierFilter.SmallOnly;
                    return true;
                case "mediumonly":
                case "medium":
                    filter = PropTierFilter.MediumOnly;
                    return true;
                case "largeonly":
                case "large":
                    filter = PropTierFilter.LargeOnly;
                    return true;
                case "smallandmedium":
                case "smallmedium":
                    filter = PropTierFilter.SmallAndMedium;
                    return true;
                case "mediumandlarge":
                case "mediumlarge":
                    filter = PropTierFilter.MediumAndLarge;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryParseLoadoutMode(string rawValue, out SeekerLoadoutMode mode)
        {
            mode = SeekerLoadoutMode.MatchKitSelector;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) &&
                Enum.IsDefined(typeof(SeekerLoadoutMode), num))
            {
                mode = (SeekerLoadoutMode)num;
                return true;
            }

            switch (NormalizeToken(rawValue))
            {
                case "matchkitselector":
                case "matchkits":
                case "kits":
                case "kit":
                    mode = SeekerLoadoutMode.MatchKitSelector;
                    return true;
                case "survivalgearnormalized":
                case "survivalgear":
                case "survival":
                case "gear":
                    mode = SeekerLoadoutMode.SurvivalGearNormalized;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryParseRulePreset(string rawValue, out RulePreset preset)
        {
            preset = RulePreset.Classic;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) &&
                num != (int)RulePreset.Custom &&
                Enum.IsDefined(typeof(RulePreset), num))
            {
                preset = (RulePreset)num;
                return true;
            }

            switch (NormalizeToken(rawValue))
            {
                case "classic":
                case "default":
                    preset = RulePreset.Classic;
                    return true;
                case "partychaos":
                case "party":
                case "chaos":
                    preset = RulePreset.PartyChaos;
                    return true;
                case "hardcore":
                case "hc":
                    preset = RulePreset.Hardcore;
                    return true;
                case "nighthunt":
                case "night":
                    preset = RulePreset.NightHunt;
                    return true;
                case "tinyterror":
                case "tiny":
                    preset = RulePreset.TinyTerror;
                    return true;
                default:
                    return false;
            }
        }

        public static float GetDefaultTierMaxHp(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return 60f;
                case PropSizeTier.Medium:
                    return 100f;
                case PropSizeTier.Large:
                    return 150f;
                default:
                    return 100f;
            }
        }

        public static float GetTierSpeedMultiplier(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return 1.05f;
                case PropSizeTier.Medium:
                    return 1.00f;
                case PropSizeTier.Large:
                    return 0.96f;
                default:
                    return 1.00f;
            }
        }

        public static float GetTierSurvivalPointsMultiplier(PropSizeTier tier)
        {
            switch (tier)
            {
                case PropSizeTier.Small:
                    return 1.50f;
                case PropSizeTier.Medium:
                    return 1.00f;
                case PropSizeTier.Large:
                    return 1.25f;
                default:
                    return 1.00f;
            }
        }

        public static float ComputeProportionalSwappedHp(
            float currentHp,
            float currentMaxHp,
            float nextMaxHp,
            bool isPreHide)
        {
            float safeNextMax = float.IsNaN(nextMaxHp) || float.IsInfinity(nextMaxHp)
                ? 1f
                : Math.Max(1f, nextMaxHp);

            if (isPreHide || float.IsNaN(currentMaxHp) || float.IsInfinity(currentMaxHp) || currentMaxHp <= 0.5f)
            {
                return safeNextMax;
            }

            if (float.IsNaN(currentHp) || float.IsInfinity(currentHp))
            {
                return 1f;
            }

            float ratio = currentHp / currentMaxHp;
            if (ratio < 0f)
            {
                ratio = 0f;
            }
            else if (ratio > 1f)
            {
                ratio = 1f;
            }

            float scaled = ratio * safeNextMax;
            if (scaled < 1f)
            {
                return 1f;
            }

            if (scaled > safeNextMax)
            {
                return safeNextMax;
            }

            return scaled;
        }

        public static float ComputeOdinStormRadius(
            float initialRadius,
            float minRadius,
            float startRemainingSeconds,
            float currentRemainingSeconds)
        {
            float safeMin = float.IsNaN(minRadius) || float.IsInfinity(minRadius)
                ? 1f
                : Math.Max(0.01f, minRadius);

            float safeInitial = float.IsNaN(initialRadius) || float.IsInfinity(initialRadius)
                ? safeMin
                : Math.Max(safeMin, initialRadius);

            if (float.IsNaN(startRemainingSeconds) ||
                float.IsInfinity(startRemainingSeconds) ||
                startRemainingSeconds <= 0f ||
                float.IsNaN(currentRemainingSeconds) ||
                float.IsInfinity(currentRemainingSeconds) ||
                currentRemainingSeconds >= startRemainingSeconds)
            {
                return safeInitial;
            }

            if (currentRemainingSeconds <= 0f)
            {
                return safeMin;
            }

            float t = currentRemainingSeconds / startRemainingSeconds;
            return safeMin + ((safeInitial - safeMin) * t);
        }

        private static IReadOnlyDictionary<string, PropSeedDefinition> BuildByPrefabName()
        {
            var map = new Dictionary<string, PropSeedDefinition>(
                DefaultProps.Count + BiomeAndFeastHallVanillaProps.Count,
                StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < DefaultProps.Count; i++)
            {
                PropSeedDefinition prop = DefaultProps[i];
                map[prop.PrefabName] = prop;
            }

            for (int i = 0; i < BiomeAndFeastHallVanillaProps.Count; i++)
            {
                PropSeedDefinition prop = BiomeAndFeastHallVanillaProps[i];
                if (!map.ContainsKey(prop.PrefabName))
                {
                    map[prop.PrefabName] = prop;
                }
            }

            return map;
        }
    }
}
