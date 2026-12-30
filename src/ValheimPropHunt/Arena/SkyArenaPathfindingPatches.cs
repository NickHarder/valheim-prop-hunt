using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Arena
{
    /// <summary>
    /// Unlocks Valheim 1.0 Recast NavMesh baking for the Y = 5600m Prop Hunt Sky Arena.
    /// Vanilla Pathfinding.GetTilePos centers tiles at Y = 2500m (baking [-500m, +5500m]),
    /// missing Y = 5600m by 100m. Shifting tile center Y to 3000m exclusively within +/-128m
    /// of SkyArenaManager.ArenaOrigin while a match is active expands the bake window to
    /// [0m, +6000m] with zero impact on survival-world or sibling-mod quadrants.
    /// </summary>
    [HarmonyPatch(typeof(Pathfinding))]
    public static class SkyArenaPathfindingPatches
    {
        public const float SkyArenaTileCenterY = 3000f;
        public const float SkyArenaAltitudeFloorY = 5400f;
        public const float ActiveArenaHalfExtentXZ = 128f;

        [HarmonyPatch(nameof(Pathfinding.GetTilePos), new[] { typeof(Vector3Int) })]
        [HarmonyPostfix]
        private static void GetTilePos_Postfix(ref Vector3 __result)
        {
            if (!PropHuntState.IsInMatch)
            {
                return;
            }

            Vector3 origin = SkyArenaManager.ArenaOrigin;
            if (origin.y < SkyArenaAltitudeFloorY)
            {
                return;
            }

            if (Mathf.Abs(__result.x - origin.x) <= ActiveArenaHalfExtentXZ &&
                Mathf.Abs(__result.z - origin.z) <= ActiveArenaHalfExtentXZ)
            {
                __result.y = SkyArenaTileCenterY;
            }
        }

        [HarmonyPatch(nameof(Pathfinding.IsUnderTerrain), new[] { typeof(Vector3) })]
        [HarmonyPostfix]
#pragma warning disable Harmony003
        private static void IsUnderTerrain_Postfix([HarmonyArgument(0)] Vector3 p, ref bool __result)
        {
            if (!__result || !PropHuntState.IsInMatch || p.y < SkyArenaAltitudeFloorY)
            {
                return;
            }

            Vector3 origin = SkyArenaManager.ArenaOrigin;
            if (origin.y < SkyArenaAltitudeFloorY)
            {
                return;
            }

            if (Mathf.Abs(p.x - origin.x) <= ActiveArenaHalfExtentXZ &&
                Mathf.Abs(p.z - origin.z) <= ActiveArenaHalfExtentXZ)
            {
                __result = false;
            }
        }
#pragma warning restore Harmony003
    }
}
