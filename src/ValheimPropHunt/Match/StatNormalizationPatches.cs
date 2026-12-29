using System;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Match
{
    /// <summary>
    /// Protects player save files during active Prop Hunt matches and normalizes
    /// food pools, eitr, encumbrance, equipment/status movement modifiers, and stamina consumption.
    /// </summary>
    [HarmonyPatch]
    public static class StatNormalizationPatches
    {
        private const float HiderStaminaScale = 0.85f;
        private const float SeekerStaminaScale = 0.80f;
        private const float TauntBurstSpeedMultiplier = 1.15f;
        private const float SmokeBurstSpeedMultiplier = 1.20f;
        private const float FrostSlowSpeedMultiplier = 0.60f;

        internal static bool BypassSaveBlock { get; set; }

        [HarmonyPatch(typeof(Game), nameof(Game.SavePlayerProfile), new[] { typeof(bool), typeof(bool) })]
        [HarmonyPrefix]
        private static bool Game_SavePlayerProfile_Prefix()
        {
            if (!BypassSaveBlock && (PropHuntState.IsLocalParticipant || CharacterSnapshotService.HasActiveSnapshot))
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(PlayerProfile), nameof(PlayerProfile.SavePlayerData), new[] { typeof(Player) })]
        [HarmonyPrefix]
        private static bool PlayerProfile_SavePlayerData_Prefix()
        {
            if (!BypassSaveBlock && (PropHuntState.IsLocalParticipant || CharacterSnapshotService.HasActiveSnapshot))
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateFood), new[] { typeof(float), typeof(bool) })]
        [HarmonyPrefix]
        private static bool Player_UpdateFood_Prefix(Player __instance)
        {
            if (!PropHuntState.IsInMatch || __instance == null || __instance != Player.m_localPlayer)
            {
                return true;
            }

            PlayerRole role = PropHuntState.GetRole(__instance);
            if (role == PlayerRole.None)
            {
                return true;
            }

            if (role == PlayerRole.Seeker)
            {
                float targetHp = Mathf.Max(1f, PropHuntConfig.EffectiveSeekerBaseHp);
                float targetStamina = Mathf.Max(1f, PropHuntConfig.EffectiveSeekerBaseStamina);
                ApplyNormalizedPools(__instance, targetHp, targetStamina);
            }
            else if (role == PlayerRole.Hider)
            {
                float targetHp = ResolveHiderMaxHp(__instance);
                float targetStamina = Mathf.Max(1f, PropHuntConfig.EffectiveHiderBaseStamina);
                ApplyNormalizedPools(__instance, targetHp, targetStamina);
            }

            if (__instance.GetMaxEitr() != 0f)
            {
                __instance.SetMaxEitr(0f, false);
            }

            return false;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.EatFood), new[] { typeof(ItemDrop.ItemData) })]
        [HarmonyPrefix]
        private static bool Player_EatFood_Prefix(Player __instance, ref bool __result)
        {
            if (PropHuntState.IsInMatch && PropHuntState.IsParticipant(__instance))
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.GetEquipmentMovementModifier), new Type[0])]
        [HarmonyPostfix]
        private static void Player_GetEquipmentMovementModifier_Postfix(Player __instance, ref float __result)
        {
            if (PropHuntState.IsInMatch && PropHuntState.IsParticipant(__instance))
            {
                __result = 0f;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.IsEncumbered), new Type[0])]
        [HarmonyPostfix]
        private static void Player_IsEncumbered_Postfix(Player __instance, ref bool __result)
        {
            if (PropHuntState.IsInMatch && PropHuntState.IsParticipant(__instance))
            {
                __result = false;
            }
        }

        [HarmonyPatch(typeof(SEMan), nameof(SEMan.ApplyStatusEffectSpeedMods), new[] { typeof(float), typeof(Vector3) }, new[] { ArgumentType.Ref, ArgumentType.Normal })]
        [HarmonyPrefix]
        private static bool SEMan_ApplyStatusEffectSpeedMods_Prefix(SEMan __instance, ref float speed)
        {
            if (!PropHuntState.IsInMatch)
            {
                return true;
            }

            if (__instance != null && __instance.m_character is Player p)
            {
                PlayerRole role = PropHuntState.GetRole(p);
                if (role != PlayerRole.None)
                {
                    if (p == Player.m_localPlayer)
                    {
                        if (role == PlayerRole.Hider)
                        {
                            if (PropHuntState.IsDisguised(p))
                            {
                                int disguiseHash = PropHuntState.GetDisguiseHash(p);
                                if (disguiseHash != 0 && PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry entry))
                                {
                                    speed *= PropCatalog.GetTierSpeedMultiplier(entry.Tier);
                                }
                            }

                            if (Time.unscaledTime < PropHuntState.SmokeSpeedBurstUntil)
                            {
                                speed *= SmokeBurstSpeedMultiplier;
                            }

                            if (Time.unscaledTime < PropHuntState.TauntSpeedBurstUntil)
                            {
                                speed *= TauntBurstSpeedMultiplier;
                            }

                            if (ForcedPvpPatches.IsLocalFrostSlowed)
                            {
                                speed *= FrostSlowSpeedMultiplier;
                            }
                        }
                        else if (role == PlayerRole.Seeker && PropHuntState.IsActiveHunt)
                        {
                            speed *= PropHuntConfig.EffectiveSeekerSpeedMultiplier;
                            speed *= SeekerLoadoutService.GetActiveSeekerSpeedMultiplier(p);
                            if (PropHuntState.IsHuntOverdrive)
                            {
                                speed *= PropHuntConfig.EffectiveOverdriveSeekerSpeedBonus;
                            }

                            if (PropHuntState.LocalRole == PlayerRole.Seeker)
                            {
                                speed *= ForcedPvpPatches.GetLocalDecoySlowMultiplier();
                            }
                        }
                    }

                    return false;
                }
            }

            return true;
        }

        [HarmonyPatch(typeof(SEMan), nameof(SEMan.ApplyStatusEffectJumpMods), new[] { typeof(Vector3) }, new[] { ArgumentType.Ref })]
        [HarmonyPrefix]
        private static bool SEMan_ApplyStatusEffectJumpMods_Prefix(SEMan __instance)
        {
            return !(PropHuntState.IsInMatch && __instance != null && __instance.m_character is Player p && PropHuntState.IsParticipant(p));
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UseStamina), new[] { typeof(float) })]
        [HarmonyPrefix]
        private static void Player_UseStamina_Prefix(Player __instance, ref float v)
        {
            if (!PropHuntState.IsInMatch || __instance == null || v <= 0f)
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(__instance);
            if (role == PlayerRole.Hider)
            {
                v *= HiderStaminaScale;
            }
            else if (role == PlayerRole.Seeker)
            {
                v *= SeekerStaminaScale;
            }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.GetAttackStamina), new Type[0])]
        [HarmonyPostfix]
        private static void Attack_GetAttackStamina_Postfix(Attack __instance, ref float __result)
        {
            if (__instance != null &&
                __instance.m_character is Player p &&
                PropHuntState.IsInMatch &&
                PropHuntState.IsHuntOverdrive &&
                PropHuntState.GetRole(p) == PlayerRole.Seeker)
            {
                __result = 0f;
            }
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.GetSkillFactor), new[] { typeof(Skills.SkillType) })]
        [HarmonyPostfix]
        private static void Skills_GetSkillFactor_Postfix(Skills __instance, ref float __result)
        {
            if (PropHuntState.IsInMatch &&
                __instance != null &&
                __instance.m_player != null &&
                PropHuntState.IsParticipant(__instance.m_player))
            {
                __result = 0.35f;
            }
        }

        private static float ResolveHiderMaxHp(Player player)
        {
            int disguiseHash = PropHuntState.GetDisguiseHash(player);
            if (disguiseHash != 0 && PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry entry))
            {
                return PropWhitelist.GetMaxHp(entry.Tier);
            }

            return Mathf.Max(1f, PropHuntConfig.EffectiveMediumPropHp);
        }

        private static void ApplyNormalizedPools(Player player, float targetMaxHp, float targetMaxStamina)
        {
            float currentMaxHp = player.GetMaxHealth();
            if (Mathf.Abs(currentMaxHp - targetMaxHp) > 0.5f)
            {
                bool isPreHide = PropHuntState.CurrentPhase == PropHuntPhase.PreHide;
                float nextHp = PropCatalog.ComputeProportionalSwappedHp(
                    player.GetHealth(),
                    currentMaxHp,
                    targetMaxHp,
                    isPreHide);
                player.SetMaxHealth(targetMaxHp);
                player.SetHealth(nextHp);
            }

            if (Mathf.Abs(player.GetMaxStamina() - targetMaxStamina) > 0.5f)
            {
                player.SetMaxStamina(targetMaxStamina, false);
            }
        }
    }
}
