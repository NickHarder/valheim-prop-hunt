using System;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Enforces forced PvP during ActiveHunt, locks the InventoryGui PvP toggle,
    /// restricts attacks to direct melee, applies normalized Seeker->Hider true damage
    /// with hit/kill healing feedback, prevents weapon/armor durability drain,
    /// and blocks friendly fire as well as Hider->Seeker damage during normal rounds.
    /// </summary>
    [HarmonyPatch]
    public static class ForcedPvpPatches
    {
        private static bool s_bypassSetPvpGuard;
        private static bool s_lockedPvpToggle;
        private static long s_lastKillHealVictimId;
        private static float s_lastKillHealTime = -10f;

        public static void ResetPvpLock()
        {
            if (InventoryGui.instance != null && InventoryGui.instance.m_pvp != null)
            {
                InventoryGui.instance.m_pvp.interactable = true;
            }

            s_lockedPvpToggle = false;
            s_lastKillHealVictimId = 0L;
            s_lastKillHealTime = -10f;
        }

        public static void EnsureSeekerMeleeReady(Player local)
        {
            ItemDrop.ItemData weapon = local?.GetCurrentWeapon();
            if (weapon == null || weapon == local.m_unarmedWeapon?.m_itemData)
            {
                return;
            }

            Attack primary = weapon.m_shared?.m_attack;
            if (primary != null &&
                (primary.m_attackType == Attack.AttackType.Projectile ||
                 (primary.m_attackType == Attack.AttackType.Area && primary.m_attackRange > 2.6f)))
            {
                local.UnequipItem(weapon, false);
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Ranged/heavy AoE weapon unequipped — use 1H melee or fists!",
                    0,
                    null,
                    false);
            }
        }

        /// <summary>
        /// Safely updates local player PvP state (bypassing the ActiveHunt disable guard).
        /// </summary>
        public static void EnsureLocalPvp(bool enabled)
        {
            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            s_bypassSetPvpGuard = true;
            try
            {
                local.SetPVP(enabled);
            }
            finally
            {
                s_bypassSetPvpGuard = false;
            }

            InventoryGui gui = InventoryGui.instance;
            if (gui != null && gui.m_pvp != null)
            {
                gui.m_pvp.isOn = enabled;
                if (PropHuntState.IsLocalParticipant)
                {
                    gui.m_pvp.interactable = false;
                    s_lockedPvpToggle = true;
                }
                else if (s_lockedPvpToggle)
                {
                    gui.m_pvp.interactable = true;
                    s_lockedPvpToggle = false;
                }
            }
        }

        private static void UpdatePvpToggleInteractable(InventoryGui gui)
        {
            if (gui == null || gui.m_pvp == null)
            {
                return;
            }

            if (PropHuntState.IsLocalParticipant)
            {
                const bool target = false;
                if (gui.m_pvp.interactable != target)
                {
                    gui.m_pvp.interactable = target;
                }

                s_lockedPvpToggle = true;
            }
            else if (s_lockedPvpToggle)
            {
                const bool target = true;
                if (gui.m_pvp.interactable != target)
                {
                    gui.m_pvp.interactable = target;
                }

                s_lockedPvpToggle = false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.SetPVP), new[] { typeof(bool) })]
        [HarmonyPrefix]
        private static bool Player_SetPVP_Prefix(Player __instance, bool enabled)
        {
            if (s_bypassSetPvpGuard || __instance == null || __instance != Player.m_localPlayer)
            {
                return true;
            }

            if (PropHuntState.IsLocalParticipant && PropHuntState.IsActiveHunt && !enabled)
            {
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Update), new Type[0])]
        [HarmonyPostfix]
        private static void InventoryGui_Update_Postfix(InventoryGui __instance)
        {
            if ((!PropHuntState.IsInMatch && !s_lockedPvpToggle) || !InventoryGui.IsVisible())
            {
                return;
            }

            UpdatePvpToggleInteractable(__instance);
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), new[] { typeof(Container), typeof(int) })]
        [HarmonyPostfix]
        private static void InventoryGui_Show_Postfix(InventoryGui __instance)
        {
            UpdatePvpToggleInteractable(__instance);
        }

        // -----------------------------------------------------------------
        // Direct Melee Enforcement
        // -----------------------------------------------------------------

        [HarmonyPatch(
            typeof(Attack),
            nameof(Attack.Start),
            new[]
            {
                typeof(Humanoid),
                typeof(Rigidbody),
                typeof(ZSyncAnimation),
                typeof(CharacterAnimEvent),
                typeof(VisEquipment),
                typeof(ItemDrop.ItemData),
                typeof(Attack),
                typeof(float),
                typeof(float)
            })]
        [HarmonyPrefix]
        private static bool Attack_Start_Prefix(Attack __instance, Humanoid character, ref bool __result)
        {
            if (__instance == null)
            {
                return true;
            }

            if (character is Player p && PropHuntState.IsParticipant(p))
            {
                if (!PropHuntState.IsActiveHunt || !PropHuntState.IsAlive(p) || PropHuntState.GetRole(p) != PlayerRole.Seeker)
                {
                    __result = false;
                    return false;
                }

                if (__instance.m_attackType == Attack.AttackType.Projectile ||
                    (__instance.m_attackType == Attack.AttackType.Area && __instance.m_attackRange > 2.6f))
                {
                    if (p == Player.m_localPlayer)
                    {
                        ItemDrop.ItemData before = p.GetCurrentWeapon();
                        EnsureSeekerMeleeReady(p);
                        if (p.GetCurrentWeapon() == before)
                        {
                            p.Message(
                                MessageHud.MessageType.TopLeft,
                                "Use direct melee (or fists) to check props!",
                                0,
                                null,
                                false);
                        }
                    }

                    __result = false;
                    return false;
                }
            }

            return true;
        }

        // -----------------------------------------------------------------
        // Normalized True Damage & Seeker Hit/Kill Feedback
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Character), nameof(Character.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Character_Damage_Prefix(Character __instance, HitData hit)
        {
            if (__instance == null || !PropHuntState.IsInMatch)
            {
                return true;
            }

            if (SwingWrongHitDebouncer.IsApplyingWhiffPenalty)
            {
                return true;
            }

            if (!(__instance is Player victim) || !PropHuntState.IsParticipant(victim))
            {
                return true;
            }

            PlayerRole victimRole = PropHuntState.GetRole(victim);
            if (!PropHuntState.IsActiveHunt || victimRole == PlayerRole.Spectator || !PropHuntState.IsAlive(victim))
            {
                return false;
            }

            Character attacker = hit?.GetAttacker();
            if (!(attacker is Player attackerPlayer))
            {
                return false;
            }

            if (attackerPlayer == victim || !PropHuntState.IsParticipant(attackerPlayer) || !PropHuntState.IsAlive(attackerPlayer))
            {
                return false;
            }

            PlayerRole attackerRole = PropHuntState.GetRole(attackerPlayer);
            if (attackerRole == PlayerRole.Spectator)
            {
                return false;
            }

            // Block friendly fire (Seeker->Seeker, Hider->Hider)
            if (attackerRole == victimRole &&
                (attackerRole == PlayerRole.Seeker || attackerRole == PlayerRole.Hider))
            {
                return false;
            }

            // Block Hider->Seeker damage during normal rounds
            if (attackerRole == PlayerRole.Hider && victimRole == PlayerRole.Seeker)
            {
                return false;
            }

            // Seeker->Hider normalized true damage & local feedback
            if (attackerRole == PlayerRole.Seeker && victimRole == PlayerRole.Hider)
            {
                float dmg = Mathf.Max(1f, PropHuntConfig.EffectiveSeekerMeleeDamage);
                hit.m_damage = default;
                hit.m_damage.m_damage = dmg;
                hit.m_blockable = false;
                hit.m_dodgeable = false;
                hit.m_statusEffectHash = 0;
                hit.m_pushForce = 2f;
                hit.m_staggerMultiplier = 0f;

                if (attackerPlayer == Player.m_localPlayer)
                {
                    bool lethal = victim.GetHealth() <= dmg;
                    long victimId = victim.GetPlayerID();
                    float now = Time.unscaledTime;
                    bool duplicateKillHeal = lethal &&
                        victimId == s_lastKillHealVictimId &&
                        (now - s_lastKillHealTime) < 0.30f;

                    if (!duplicateKillHeal)
                    {
                        if (lethal)
                        {
                            s_lastKillHealVictimId = victimId;
                            s_lastKillHealTime = now;
                        }

                        float heal = lethal
                            ? PropHuntConfig.EffectiveSeekerKillHealHp
                            : PropHuntConfig.EffectiveSeekerHitHealHp;
                        if (heal > 0f)
                        {
                            attackerPlayer.SetHealth(Mathf.Min(
                                attackerPlayer.GetMaxHealth(),
                                attackerPlayer.GetHealth() + heal));
                        }

                        TauntAudioManager.PlaySpatialTauntAt(
                            victim.transform.position,
                            lethal ? 4 : 5,
                            lethal ? 1.0f : 1.28f);

                        attackerPlayer.Message(
                            MessageHud.MessageType.TopLeft,
                            lethal ? $"ELIMINATED HIDER! (+{heal:0} HP)" : $"HIT HIDER! (-{dmg:0} HP, +{heal:0} HP)",
                            0,
                            null,
                            false);
                    }
                }

                return true;
            }

            return false;
        }

        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage), new[] { typeof(long), typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Character_RPC_Damage_Prefix(Character __instance, HitData hit)
        {
            if (__instance == null || !PropHuntState.IsInMatch)
            {
                return true;
            }

            if (SwingWrongHitDebouncer.IsApplyingWhiffPenalty)
            {
                return true;
            }

            if (!(__instance is Player victim) || !PropHuntState.IsParticipant(victim))
            {
                return true;
            }

            PlayerRole victimRole = PropHuntState.GetRole(victim);
            if (!PropHuntState.IsActiveHunt || victimRole == PlayerRole.Spectator || !PropHuntState.IsAlive(victim))
            {
                return false;
            }

            Character attacker = hit?.GetAttacker();
            if (!(attacker is Player attackerPlayer))
            {
                return false;
            }

            if (attackerPlayer == victim || !PropHuntState.IsParticipant(attackerPlayer) || !PropHuntState.IsAlive(attackerPlayer))
            {
                return false;
            }

            PlayerRole attackerRole = PropHuntState.GetRole(attackerPlayer);
            if (attackerRole == PlayerRole.Spectator)
            {
                return false;
            }

            // Block friendly fire (Seeker->Seeker, Hider->Hider)
            if (attackerRole == victimRole &&
                (attackerRole == PlayerRole.Seeker || attackerRole == PlayerRole.Hider))
            {
                return false;
            }

            // Block Hider->Seeker damage during normal rounds
            if (attackerRole == PlayerRole.Hider && victimRole == PlayerRole.Seeker)
            {
                return false;
            }

            if (attackerRole == PlayerRole.Seeker && victimRole == PlayerRole.Hider)
            {
                if (!victim.IsOwner())
                {
                    return false;
                }

                SpectatorDeathPatches.RecordLastSeekerAttacker(victim, attackerPlayer.GetPlayerID());

                float dmg = Mathf.Max(1f, PropHuntConfig.EffectiveSeekerMeleeDamage);
                float remaining = victim.GetHealth() - dmg;

                victim.m_hitEffects?.Create(hit.m_point, Quaternion.identity, victim.transform);
                DamageText.instance?.ShowText(HitData.DamageModifier.Normal, hit.m_point, dmg, true);

                if (remaining <= 0f)
                {
                    victim.SetHealth(0f);
                    victim.OnDeath();
                }
                else
                {
                    victim.SetHealth(remaining);
                    if (victim == Player.m_localPlayer)
                    {
                        GameCamera.instance?.AddShake(victim.transform.position, 4f, 1.2f, false);
                        TauntAudioManager.PlaySpatialTauntAt(victim.transform.position, 4, 1.2f);
                        victim.Message(
                            MessageHud.MessageType.TopLeft,
                            $"SPOTTED! -{dmg:0} HP ({remaining:0} HP left) — [T] Taunt Burst or Run!",
                            0,
                            null,
                            false);
                    }
                }

                return false;
            }

            return false;
        }

        // -----------------------------------------------------------------
        // Zero Weapon & Armor Durability Drain
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.DrainEquipedItemDurability), new[] { typeof(ItemDrop.ItemData), typeof(float) })]
        [HarmonyPrefix]
        private static bool Humanoid_DrainEquipedItemDurability_Prefix(Humanoid __instance)
        {
            return !(__instance is Player p && PropHuntState.IsParticipant(p));
        }

        [HarmonyPatch(typeof(Player), nameof(Player.DamageArmorDurability), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        private static bool Player_DamageArmorDurability_Prefix(Player __instance)
        {
            return !PropHuntState.IsParticipant(__instance);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_OnAttackTrigger_Prefix(Attack __instance, out float __state)
        {
            __state = (__instance?.m_character is Player p &&
                       PropHuntState.IsParticipant(p) &&
                       __instance.m_weapon != null)
                ? __instance.m_weapon.m_durability
                : -1f;
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_OnAttackTrigger_Finalizer(Exception __exception, Attack __instance, float __state)
        {
            if (__state >= 0f && __instance?.m_weapon != null)
            {
                __instance.m_weapon.m_durability = __state;
            }

            return __exception;
        }
    }
}
