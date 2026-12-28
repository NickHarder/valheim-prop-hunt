using System;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Combat
{
    [HarmonyPatch(typeof(Attack), nameof(Attack.GetMeleeAttackDir))]
    public static class MeleeVerticalityPatches
    {
        private const float SeekerVerticalPitchLimit = 180f;

        private static void Prefix(Attack __instance, out float __state)
        {
            __state = float.NaN;

            if (__instance == null || !PropHuntState.IsActiveHunt)
            {
                return;
            }

            if (__instance.m_character is Player player &&
                PropHuntState.IsParticipant(player) &&
                PropHuntState.GetRole(player) == PlayerRole.Seeker)
            {
                __state = __instance.m_maxYAngle;
                __instance.m_maxYAngle = SeekerVerticalPitchLimit;
            }
        }

        private static Exception Finalizer(Exception __exception, Attack __instance, float __state)
        {
            if (__instance != null && !float.IsNaN(__state))
            {
                __instance.m_maxYAngle = __state;
            }

            return __exception;
        }

        internal sealed class MeleeReachState
        {
            public readonly float Range;
            public readonly float RayWidth;

            public MeleeReachState(float range, float rayWidth)
            {
                Range = range;
                RayWidth = rayWidth;
            }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        private static class DoMeleeAttackReachPatch
        {
            private const float MinSeekerMeleeRange = 2.25f;
            private const float MinSeekerRayWidth = 0.35f;

            [HarmonyPrefix]
            private static void Prefix(Attack __instance, out MeleeReachState __state)
            {
                if (PropHuntState.IsActiveHunt &&
                    __instance?.m_character is Player player &&
                    PropHuntState.IsParticipant(player) &&
                    PropHuntState.GetRole(player) == PlayerRole.Seeker)
                {
                    SeekerWeaponStats stats = SeekerLoadoutService.ResolveWeaponStats(player, __instance.m_weapon, out _);
                    float minRange = stats.MinMeleeRange > 0f ? stats.MinMeleeRange : MinSeekerMeleeRange;
                    __state = new MeleeReachState(__instance.m_attackRange, __instance.m_attackRayWidth);
                    __instance.m_attackRange = Mathf.Max(__instance.m_attackRange, minRange);
                    __instance.m_attackRayWidth = Mathf.Max(__instance.m_attackRayWidth, MinSeekerRayWidth);
                    return;
                }

                __state = null;
            }

            [HarmonyFinalizer]
            private static Exception Finalizer(Exception __exception, Attack __instance, MeleeReachState __state)
            {
                if (__state != null && __instance != null)
                {
                    __instance.m_attackRange = __state.Range;
                    __instance.m_attackRayWidth = __state.RayWidth;
                }

                return __exception;
            }
        }
    }
}
