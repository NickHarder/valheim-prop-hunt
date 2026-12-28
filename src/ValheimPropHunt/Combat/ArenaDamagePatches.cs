using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Makes arena structures and props indestructible during an active Prop Hunt match
    /// or anywhere at sky-arena altitude (Y >= 5450m) by blocking all 6 Valheim 1.0 world damage RPCs
    /// as well as deconstruction and hammer placement.
    /// </summary>
    [HarmonyPatch]
    public static class ArenaDamagePatches
    {
        private static bool ShouldBlockWorldDamage(Component target)
        {
            if (target != null && target.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                return true;
            }

            return PropHuntState.IsLocalParticipant;
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool WearNTear_RPC_Damage_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(Destructible), nameof(Destructible.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Destructible_RPC_Damage_Prefix(Destructible __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(TreeBase), nameof(TreeBase.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeBase_RPC_Damage_Prefix(TreeBase __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(TreeLog), nameof(TreeLog.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool TreeLog_RPC_Damage_Prefix(TreeLog __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(MineRock5), nameof(MineRock5.RPC_Damage), new[] { typeof(long), typeof(HitData), typeof(int) })]
        [HarmonyPrefix]
        private static bool MineRock5_RPC_Damage_Prefix(MineRock5 __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(MineRock), nameof(MineRock.RPC_Hit), new[] { typeof(long), typeof(HitData), typeof(int) })]
        [HarmonyPrefix]
        private static bool MineRock_RPC_Hit_Prefix(MineRock __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Remove), new[] { typeof(bool) })]
        [HarmonyPrefix]
        private static bool WearNTear_Remove_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.RPC_Remove), new[] { typeof(long), typeof(bool) })]
        [HarmonyPrefix]
        private static bool WearNTear_RPC_Remove_Prefix(WearNTear __instance)
        {
            return !ShouldBlockWorldDamage(__instance);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacement), new[] { typeof(bool), typeof(float) })]
        [HarmonyPrefix]
        private static bool Player_UpdatePlacement_Prefix(Player __instance)
        {
            if (__instance != null && PropHuntState.IsParticipant(__instance))
            {
                if (__instance.m_placementGhost != null)
                {
                    UnityEngine.Object.Destroy(__instance.m_placementGhost);
                    __instance.m_placementGhost = null;
                }

                return false;
            }

            return true;
        }
    }
}
