using System;
using System.Collections.Generic;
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

    public static class PropCatalog
    {
        public static readonly IReadOnlyList<PropSeedDefinition> DefaultProps = Array.AsReadOnly(new[]
        {
            // Small (15 props, 50 HP default)
            new PropSeedDefinition("piece_chair", PropSizeTier.Small, 50f, 0.28f, 0.55f),
            new PropSeedDefinition("piece_chair02", PropSizeTier.Small, 50f, 0.32f, 0.80f),
            new PropSeedDefinition("piece_chair03", PropSizeTier.Small, 50f, 0.32f, 0.85f),
            new PropSeedDefinition("piece_chest_wood", PropSizeTier.Small, 50f, 0.38f, 0.65f),
            new PropSeedDefinition("piece_chest_private", PropSizeTier.Small, 50f, 0.35f, 0.60f),
            new PropSeedDefinition("piece_chest_barrel", PropSizeTier.Small, 50f, 0.35f, 0.80f),
            new PropSeedDefinition("piece_workbench_ext1", PropSizeTier.Small, 50f, 0.35f, 0.65f),
            new PropSeedDefinition("forge_ext1", PropSizeTier.Small, 50f, 0.35f, 0.75f),
            new PropSeedDefinition("forge_ext3", PropSizeTier.Small, 50f, 0.32f, 0.75f),
            new PropSeedDefinition("piece_workbench_ext3", PropSizeTier.Small, 50f, 0.30f, 0.70f),
            new PropSeedDefinition("piece_groundtorch_wood", PropSizeTier.Small, 50f, 0.25f, 0.85f),
            new PropSeedDefinition("piece_brazierfloor01", PropSizeTier.Small, 50f, 0.35f, 0.70f),
            new PropSeedDefinition("guard_stone", PropSizeTier.Small, 50f, 0.32f, 0.85f),
            new PropSeedDefinition("piece_beehive", PropSizeTier.Small, 50f, 0.36f, 0.85f),
            new PropSeedDefinition("Rock_3", PropSizeTier.Small, 50f, 0.40f, 0.65f),

            // Medium (15 props, 85 HP default)
            new PropSeedDefinition("piece_chest", PropSizeTier.Medium, 85f, 0.45f, 0.90f),
            new PropSeedDefinition("piece_table", PropSizeTier.Medium, 85f, 0.48f, 0.95f),
            new PropSeedDefinition("piece_table_round", PropSizeTier.Medium, 85f, 0.48f, 0.95f),
            new PropSeedDefinition("piece_bench01", PropSizeTier.Medium, 85f, 0.42f, 0.85f),
            new PropSeedDefinition("piece_logbench01", PropSizeTier.Medium, 85f, 0.42f, 0.80f),
            new PropSeedDefinition("piece_workbench", PropSizeTier.Medium, 85f, 0.50f, 1.15f),
            new PropSeedDefinition("piece_stonecutter", PropSizeTier.Medium, 85f, 0.48f, 1.10f),
            new PropSeedDefinition("piece_workbench_ext2", PropSizeTier.Medium, 85f, 0.48f, 1.25f),
            new PropSeedDefinition("forge_ext2", PropSizeTier.Medium, 85f, 0.42f, 1.05f),
            new PropSeedDefinition("forge_ext4", PropSizeTier.Medium, 85f, 0.45f, 1.10f),
            new PropSeedDefinition("fermenter", PropSizeTier.Medium, 85f, 0.48f, 1.30f),
            new PropSeedDefinition("wood_stack", PropSizeTier.Medium, 85f, 0.50f, 0.95f),
            new PropSeedDefinition("stone_pile", PropSizeTier.Medium, 85f, 0.50f, 0.90f),
            new PropSeedDefinition("RaspberryBush", PropSizeTier.Medium, 85f, 0.45f, 1.10f),
            new PropSeedDefinition("Beech_Sapling", PropSizeTier.Medium, 85f, 0.40f, 1.30f),

            // Large (15 props, 120 HP default)
            new PropSeedDefinition("piece_table_oak", PropSizeTier.Large, 120f, 0.55f, 1.15f),
            new PropSeedDefinition("bed", PropSizeTier.Large, 120f, 0.55f, 1.00f),
            new PropSeedDefinition("piece_bed02", PropSizeTier.Large, 120f, 0.55f, 1.15f),
            new PropSeedDefinition("piece_spinningwheel", PropSizeTier.Large, 120f, 0.48f, 1.40f),
            new PropSeedDefinition("piece_artisanstation", PropSizeTier.Large, 120f, 0.55f, 1.50f),
            new PropSeedDefinition("forge", PropSizeTier.Large, 120f, 0.55f, 1.55f),
            new PropSeedDefinition("piece_oven", PropSizeTier.Large, 120f, 0.55f, 1.65f),
            new PropSeedDefinition("piece_bathtub", PropSizeTier.Large, 120f, 0.55f, 1.25f),
            new PropSeedDefinition("hearth", PropSizeTier.Large, 120f, 0.55f, 1.45f),
            new PropSeedDefinition("bonfire", PropSizeTier.Large, 120f, 0.55f, 1.35f),
            new PropSeedDefinition("Cart", PropSizeTier.Large, 120f, 0.55f, 1.40f),
            new PropSeedDefinition("smelter", PropSizeTier.Large, 120f, 0.55f, 1.75f),
            new PropSeedDefinition("charcoal_kiln", PropSizeTier.Large, 120f, 0.55f, 1.80f),
            new PropSeedDefinition("Rock_4", PropSizeTier.Large, 120f, 0.55f, 1.45f),
            new PropSeedDefinition("piece_cartographytable", PropSizeTier.Large, 120f, 0.55f, 1.30f),
        });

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
            "wood_wall_log",
            "wood_wall_log_4x0.5",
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

        private static IReadOnlyDictionary<string, PropSeedDefinition> BuildByPrefabName()
        {
            var map = new Dictionary<string, PropSeedDefinition>(DefaultProps.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < DefaultProps.Count; i++)
            {
                PropSeedDefinition prop = DefaultProps[i];
                map[prop.PrefabName] = prop;
            }

            return map;
        }
    }
}
