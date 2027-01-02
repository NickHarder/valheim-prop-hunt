using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using ValheimPropHunt.UI;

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
        private const float UtilityTagDamageHp = SeekerWeaponCatalog.UtilityTagDamageHp;
        private const float UtilitySlowDurationSec = SeekerWeaponCatalog.UtilitySlowDurationSeconds;
        private const float HarpoonPullForce = 16f;
        private const float DecoyBoobyTrapSlowMultiplier = 0.75f;
        private const float AnkleBiterTripSlowMultiplier = 0.20f;
        private const float AnkleBiterTripPushForce = 12f;
        private const float EchoVeryCloseDistance = 8f;
        private const float EchoNearbyDistance = 18f;
        private const float BonemassWhiffPenaltyMultiplier = 0.40f;
        private const float EchoVfxLifetimeSeconds = 4.0f;
        private const float BeehiveVfxLifetimeSeconds = 2.8f;
        private const float DefaultBeehiveDistractionDurationSec = 2.5f;
        private const float BeehiveTriggerDebounceSeconds = 0.25f;

        private static readonly int s_hashSfxDvergerHealStart = "sfx_dverger_heal_start".GetStableHashCode();
        private static readonly int s_hashVfxDvergerHealStart = "vfx_dverger_heal_start".GetStableHashCode();
        private static readonly int s_hashSfxGuiButton = "sfx_gui_button".GetStableHashCode();
        private static readonly int s_hashSfxBoarAlert = "sfx_boar_alert".GetStableHashCode();
        private static readonly int s_hashSfxGreydwarfAlert = "sfx_greydwarf_alert".GetStableHashCode();
        private static readonly int s_hashSfxBoarHit = "sfx_boar_hit".GetStableHashCode();
        private static readonly int s_hashSfxHit = "sfx_hit".GetStableHashCode();
        private static readonly int s_hashVfxIceHit = "vfx_ice_hit".GetStableHashCode();
        private static readonly int s_hashSfxBeehiveHit = "sfx_beehive_hit".GetStableHashCode();
        private static readonly int s_hashSfxWoodHit = "sfx_wood_hit".GetStableHashCode();
        private static readonly int s_hashVfxBeehiveHit = "vfx_beehive_hit".GetStableHashCode();
        private static readonly int s_hashPieceBeehive = "piece_beehive".GetStableHashCode();

        private static bool s_bypassSetPvpGuard;
        private static bool s_lockedPvpToggle;
        private static long s_lastKillHealVictimId;
        private static float s_lastKillHealTime = -10f;
        private static float s_localSeekerEchoCooldownUntil;
        private static float _localTripSlowUntil;
        private static float s_lastBeehiveDistractionTime = -10f;

        public static event Action<Vector3> OnLocalSeekerEchoPulse;
        public static Func<Vector3, float, float, bool> TryDamageAiHiderBotAt;
        public static Func<IReadOnlyList<Vector3>> GetAiHiderBotPositionsProvider;

        public static float LocalFrostSlowUntil { get; private set; }
        public static bool IsLocalFrostSlowed => PropHuntState.IsRoundActive && Time.unscaledTime < LocalFrostSlowUntil;

        public static float LocalDecoySlowUntil { get; private set; }
        public static bool IsLocalSeekerBoobyTrapped => PropHuntState.IsActiveHunt && Time.unscaledTime < LocalDecoySlowUntil;
        public static bool IsLocalSeekerTripped => PropHuntState.IsActiveHunt && Time.time < _localTripSlowUntil;

        internal static bool LastAttackWasSecondary { get; private set; }
        internal static bool LastAttackWasUtility { get; private set; }

        public static float GetSeekerEchoCooldownRemaining()
        {
            return Mathf.Max(0f, s_localSeekerEchoCooldownUntil - Time.unscaledTime);
        }

        public static bool IsLocalSeekerBonemassActive =>
            PropHuntState.IsActiveHunt &&
            PropHuntState.IsLocalSeeker &&
            PropHuntState.LocalForsakenActiveRemaining > 0f;

        public static float GetWhiffPenaltyMultiplier()
        {
            if (!IsLocalSeekerBonemassActive)
            {
                return 1f;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            return balance != null ? balance.BonemassWhiffMultiplier : BonemassWhiffPenaltyMultiplier;
        }

        public static float GetLocalDecoySlowMultiplier()
        {
            if (IsLocalSeekerBonemassActive)
            {
                return 1f;
            }

            if (IsLocalSeekerTripped)
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                return balance != null ? balance.TackleSlowMultiplier : AnkleBiterTripSlowMultiplier;
            }

            return IsLocalSeekerBoobyTrapped ? DecoyBoobyTrapSlowMultiplier : 1f;
        }

        public static float GetActiveDecoySlowMultiplier()
        {
            return GetLocalDecoySlowMultiplier();
        }

        public static void ResetEchoAndTrapTimers()
        {
            s_localSeekerEchoCooldownUntil = 0f;
            LocalDecoySlowUntil = 0f;
            _localTripSlowUntil = 0f;
            s_lastBeehiveDistractionTime = -10f;
            PropHuntState.LocalBeehiveDistractionRemaining = 0f;
        }

        public static void TriggerLocalBeehiveDistraction(Vector3 worldPos, string customToast = null)
        {
            if (GUIManager.IsHeadless() || !PropHuntConfig.EffectiveBeehiveBoobyDecoysEnabled)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - s_lastBeehiveDistractionTime < BeehiveTriggerDebounceSeconds)
            {
                return;
            }

            s_lastBeehiveDistractionTime = now;

            PlayGuardedLocalSfx(worldPos, s_hashSfxBeehiveHit, s_hashSfxWoodHit);
            SpawnGuardedLocalVfx(worldPos + Vector3.up * 0.4f, s_hashVfxBeehiveHit, BeehiveVfxLifetimeSeconds);

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float distractionSec = balance != null && balance.BeehiveDistractionDurationSec > 0f
                ? balance.BeehiveDistractionDurationSec
                : DefaultBeehiveDistractionDurationSec;

            PropHuntState.LocalBeehiveDistractionRemaining = Mathf.Max(
                PropHuntState.LocalBeehiveDistractionRemaining,
                distractionSec);

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                local.Message(
                    MessageHud.MessageType.Center,
                    string.IsNullOrEmpty(customToast) ? "The bees are NOT happy!" : customToast,
                    0,
                    null,
                    false);
            }
        }

        public static void ApplyLocalAnkleBiterTrip(Vector3 pushDir, float stunSeconds)
        {
            if (IsLocalSeekerBonemassActive)
            {
                Player bonemassLocal = Player.m_localPlayer;
                if (bonemassLocal != null)
                {
                    bonemassLocal.Message(
                        MessageHud.MessageType.TopLeft,
                        "BONEMASS'S RESOLVE! Resisted Ankle-Biter trip!",
                        0,
                        null,
                        false);
                }
                return;
            }

            float duration = Mathf.Clamp(stunSeconds, 0.5f, 4f);
            _localTripSlowUntil = Mathf.Max(_localTripSlowUntil, Time.time + duration);

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            Vector3 dir = pushDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f)
            {
                dir = -local.transform.forward;
                dir.y = 0f;
            }

            if (dir.sqrMagnitude > 1e-4f)
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                float pushForce = balance != null ? balance.TacklePushForce : AnkleBiterTripPushForce;
                local.ApplyPushback(dir.normalized, pushForce);
            }

            PlayGuardedLocalSfx(local.transform.position, s_hashSfxBoarHit, s_hashSfxHit);
            local.Message(
                MessageHud.MessageType.Center,
                "ANKLE-BITER TACKLED! Tripped!",
                0,
                null,
                false);
        }

        public static void ApplyLocalDecoyBoobyTrapSlow(float durationSeconds)
        {
            if (durationSeconds <= 0f)
            {
                return;
            }

            if (IsLocalSeekerBonemassActive)
            {
                Player bonemassLocal = Player.m_localPlayer;
                if (bonemassLocal != null)
                {
                    bonemassLocal.Message(
                        MessageHud.MessageType.TopLeft,
                        "BONEMASS'S RESOLVE! Resisted Decoy slow!",
                        0,
                        null,
                        false);
                }
                return;
            }

            LocalDecoySlowUntil = Mathf.Max(LocalDecoySlowUntil, Time.unscaledTime + durationSeconds);

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                if (PropHuntConfig.EffectiveBeehiveBoobyDecoysEnabled)
                {
                    TriggerLocalBeehiveDistraction(
                        local.transform.position,
                        "BOOBY-TRAPPED DECOY! The bees are NOT happy!");
                }
                else
                {
                    PlayGuardedLocalSfx(local.transform.position, s_hashSfxBoarAlert, s_hashSfxGreydwarfAlert);
                    local.Message(
                        MessageHud.MessageType.Center,
                        "BOOBY-TRAPPED DECOY! Slowed!",
                        0,
                        null,
                        false);
                }
            }
        }

        public static void UpdateSeekerEchoRecon()
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            if (!PropHuntState.IsInMatch ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntState.IsLocalSeeker)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsAlive(local) || local.IsDead())
            {
                return;
            }

            if (IsUiBlockingInput())
            {
                return;
            }

            float cooldownSec = PropHuntConfig.EffectiveSeekerEchoCooldownSeconds;
            if (cooldownSec <= 0f)
            {
                return;
            }

            KeyCode reconKey = PropHuntConfig.ReconKey != null
                ? PropHuntConfig.ReconKey.Value
                : KeyCode.R;
            if (!Input.GetKeyDown(reconKey))
            {
                return;
            }

            float remaining = GetSeekerEchoCooldownRemaining();
            if (remaining > 0f)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Echo Recon recharging: {remaining:0.0}s",
                    0,
                    null,
                    false);
                return;
            }

            Vector3 localPos = local.transform.position;
            float nearestDist = float.PositiveInfinity;
            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player candidate = players[i];
                    if (candidate == null ||
                        candidate == local ||
                        PropHuntState.GetRole(candidate) != PlayerRole.Hider ||
                        !PropHuntState.IsAlive(candidate) ||
                        candidate.IsDead() ||
                        PropHuntState.IsPlayerPetrified(candidate))
                    {
                        continue;
                    }

                    float dist = Vector3.Distance(localPos, candidate.transform.position);
                    if (dist < nearestDist)
                    {
                        nearestDist = dist;
                    }
                }
            }

            IReadOnlyList<Vector3> aiBotPositions = GetAiHiderBotPositionsProvider?.Invoke();
            if (aiBotPositions != null)
            {
                for (int i = 0; i < aiBotPositions.Count; i++)
                {
                    float dist = Vector3.Distance(localPos, aiBotPositions[i]);
                    if (dist < nearestDist)
                    {
                        nearestDist = dist;
                    }
                }
            }

            string msg;
            if (nearestDist <= EchoVeryCloseDistance)
            {
                msg = "ECHO PULSE: Prop signal VERY CLOSE (<8m)!";
            }
            else if (nearestDist <= EchoNearbyDistance)
            {
                msg = "ECHO PULSE: Prop signal NEARBY (8-18m)!";
            }
            else
            {
                msg = "ECHO PULSE: No Hider signals within 18m.";
            }

            local.Message(MessageHud.MessageType.Center, msg, 0, null, false);
            PlayGuardedLocalSfx(localPos, s_hashSfxDvergerHealStart, s_hashSfxGuiButton);
            SpawnGuardedLocalVfx(localPos, s_hashVfxDvergerHealStart, EchoVfxLifetimeSeconds);

            s_localSeekerEchoCooldownUntil = Time.unscaledTime + cooldownSec;
            OnLocalSeekerEchoPulse?.Invoke(localPos);
        }

        private static bool IsUiBlockingInput()
        {
            return PropHuntMenuPanel.IsMenuOpen ||
                   global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   Menu.IsVisible() ||
                   InventoryGui.IsVisible() ||
                   Minimap.IsOpen() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static void PlayGuardedLocalSfx(Vector3 worldPos, int primaryPrefabHash, int fallbackPrefabHash)
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = primaryPrefabHash != 0 ? ZNetScene.instance.GetPrefab(primaryPrefabHash) : null;
            if (prefab == null && fallbackPrefabHash != 0)
            {
                prefab = ZNetScene.instance.GetPrefab(fallbackPrefabHash);
            }

            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance == null)
            {
                return;
            }

            ZSFX zsfx = instance.GetComponentInChildren<ZSFX>(true);
            AudioSource source = instance.GetComponentInChildren<AudioSource>(true);
            if (source == null || !source.isPlaying)
            {
                if (zsfx != null)
                {
                    zsfx.Play();
                }
                else if (source != null && source.clip != null)
                {
                    source.Play();
                }
            }

            UnityEngine.Object.Destroy(instance, 3.5f);
        }

        private static void SpawnGuardedLocalVfx(Vector3 worldPos, int prefabHash, float lifetime)
        {
            if (ZNetScene.instance == null || prefabHash == 0)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, lifetime);
            }
        }

        public static void ResetFrostSlow()
        {
            LocalFrostSlowUntil = 0f;
        }

        public static void ResetPvpLock()
        {
            if (InventoryGui.instance != null && InventoryGui.instance.m_pvp != null)
            {
                InventoryGui.instance.m_pvp.interactable = true;
            }

            s_lockedPvpToggle = false;
            s_lastKillHealVictimId = 0L;
            s_lastKillHealTime = -10f;
            LocalFrostSlowUntil = 0f;
            ResetEchoAndTrapTimers();
            LastAttackWasSecondary = false;
            LastAttackWasUtility = false;
        }

        public static void EnsureSeekerMeleeReady(Player local)
        {
            ItemDrop.ItemData weapon = local?.GetCurrentWeapon();
            if (weapon == null || weapon == local.m_unarmedWeapon?.m_itemData)
            {
                return;
            }

            SeekerWeaponStats stats = SeekerLoadoutService.ResolveWeaponStats(local, weapon, out bool isUtility);
            if (isUtility)
            {
                return;
            }

            Attack primary = weapon.m_shared?.m_attack;
            if (primary != null &&
                (primary.m_attackType == Attack.AttackType.Projectile ||
                 primary.m_attackType == Attack.AttackType.TriggerProjectile ||
                 (primary.m_attackType == Attack.AttackType.Area && primary.m_attackRange > 2.6f && !stats.AllowSecondaryAreaSpin)))
            {
                local.UnequipItem(weapon, false);
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Ranged/heavy AoE weapon unequipped — use melee, polearm, or fists!",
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

        private static bool IsSecondaryAttackInstance(Attack attack, ItemDrop.ItemData weapon)
        {
            if (attack == null || weapon?.m_shared == null)
            {
                return false;
            }

            Attack sec = weapon.m_shared.m_secondaryAttack;
            if (sec == null || sec.m_attackType == Attack.AttackType.None)
            {
                return false;
            }

            Attack pri = weapon.m_shared.m_attack;
            if (pri == null)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(sec.m_attackAnimation) &&
                string.Equals(attack.m_attackAnimation, sec.m_attackAnimation, StringComparison.Ordinal) &&
                !string.Equals(pri.m_attackAnimation, sec.m_attackAnimation, StringComparison.Ordinal))
            {
                return true;
            }

            return attack.m_attackType == sec.m_attackType &&
                   pri.m_attackType != sec.m_attackType;
        }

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
        private static bool Attack_Start_Prefix(Attack __instance, Humanoid character, ItemDrop.ItemData weapon, ref bool __result)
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

                ItemDrop.ItemData effectiveWeapon = weapon ?? p.GetCurrentWeapon();
                SeekerWeaponStats stats = SeekerLoadoutService.ResolveWeaponStats(p, effectiveWeapon, out bool isUtility);
                bool isSecondary = IsSecondaryAttackInstance(__instance, effectiveWeapon);

                if (isUtility)
                {
                    bool hasDetectedUtil = SeekerLoadoutService.TryGetUtilityTypeForWeapon(effectiveWeapon, out SeekerUtilityType detected);
                    SeekerUtilityType utilType = hasDetectedUtil
                        ? detected
                        : PropHuntState.LocalSeekerUtility;

                    bool isHarpoon = hasDetectedUtil
                        ? detected == SeekerUtilityType.HarpoonTether
                        : (p == Player.m_localPlayer && PropHuntState.LocalSeekerUtility == SeekerUtilityType.HarpoonTether);

                    // Prevent HarpoonTether (SpearChitin) secondary / projectile throw so it is never thrown,
                    // consumed, or dropped as a persistent sky ItemDrop ZDO.
                    if (isHarpoon &&
                        (isSecondary ||
                         __instance.m_attackType == Attack.AttackType.Projectile ||
                         __instance.m_attackType == Attack.AttackType.TriggerProjectile ||
                         (effectiveWeapon?.m_shared != null && ReferenceEquals(__instance, effectiveWeapon.m_shared.m_secondaryAttack))))
                    {
                        if (p == Player.m_localPlayer)
                        {
                            p.Message(
                                MessageHud.MessageType.Center,
                                "Harpoon Tether: Use [LMB] to strike & pull!",
                                0,
                                null,
                                false);
                        }

                        __result = false;
                        return false;
                    }

                    if (p == Player.m_localPlayer)
                    {
                        float now = Time.unscaledTime;
                        if (now < PropHuntState.LocalUtilityCooldownUntil)
                        {
                            float remaining = PropHuntState.LocalUtilityCooldownUntil - now;
                            p.Message(
                                MessageHud.MessageType.TopLeft,
                                $"Utility recharging: {remaining:0.0}s",
                                0,
                                null,
                                false);
                            __result = false;
                            return false;
                        }

                        PropHuntState.LocalUtilityCooldownUntil = now + SeekerWeaponCatalog.GetUtilityCooldownSeconds(utilType);
                        LastAttackWasSecondary = isSecondary;
                        LastAttackWasUtility = true;
                    }

                    return true;
                }

                bool isDisallowedProjectile = __instance.m_attackType == Attack.AttackType.Projectile ||
                                              __instance.m_attackType == Attack.AttackType.TriggerProjectile;
                bool isDisallowedLargeArea = __instance.m_attackType == Attack.AttackType.Area &&
                                             __instance.m_attackRange > 2.6f &&
                                             !stats.AllowSecondaryAreaSpin;

                if (isDisallowedProjectile || isDisallowedLargeArea)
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

                if (p == Player.m_localPlayer)
                {
                    LastAttackWasSecondary = isSecondary;
                    LastAttackWasUtility = false;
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
            if (attacker != null && attacker.GetComponent<MonsterAI>() != null)
            {
                return false;
            }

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
                if (PropHuntState.IsPlayerPetrified(victim))
                {
                    if (attackerPlayer == Player.m_localPlayer)
                    {
                        SwingWrongHitDebouncer.RecordValidHiderHitForActiveSwing();
                        attackerPlayer.Message(
                            MessageHud.MessageType.TopLeft,
                            "Already Petrified!",
                            0,
                            null,
                            false);
                    }

                    return false;
                }

                ItemDrop.ItemData weapon = attackerPlayer.GetCurrentWeapon();
                SeekerWeaponStats stats = SeekerLoadoutService.ResolveWeaponStats(attackerPlayer, weapon, out bool weaponIsUtility);
                bool isUtilityHit = hit.m_skill == Skills.SkillType.Bows ||
                                    (hit.m_skill == Skills.SkillType.Spears &&
                                     (hit.m_ranged || weaponIsUtility || (attackerPlayer == Player.m_localPlayer && LastAttackWasUtility)));

                if (isUtilityHit)
                {
                    hit.m_damage = default;
                    hit.m_damage.m_damage = UtilityTagDamageHp;
                    hit.m_ranged = true;
                    hit.m_blockable = false;
                    hit.m_dodgeable = false;
                    hit.m_statusEffectHash = 0;
                    hit.m_pushForce = 0f;
                    hit.m_staggerMultiplier = 0f;

                    if (attackerPlayer == Player.m_localPlayer)
                    {
                        PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                        float hitCharge = balance != null ? balance.ForsakenHitChargeGain : 40f;
                        MatchStateMachine.AddLocalSeekerForsakenHitCharge(hitCharge);
                        TauntAudioManager.PlaySpatialTauntAt(victim.transform.position, 5, 1.32f);
                        attackerPlayer.Message(
                            MessageHud.MessageType.TopLeft,
                            "TAGGED HIDER! (Slowed 2.5s)",
                            0,
                            null,
                            false);
                    }

                    return true;
                }

                bool isSecondary = attackerPlayer.m_currentAttackIsSecondary ||
                                   (attackerPlayer == Player.m_localPlayer && LastAttackWasSecondary);
                float classDmg = isSecondary ? stats.SecondaryDamage : stats.PrimaryDamage;
                float dmg = SeekerWeaponCatalog.ScaleDamage(classDmg, PropHuntConfig.EffectiveSeekerMeleeDamage);

                hit.m_damage = default;
                hit.m_damage.m_damage = dmg;
                hit.m_ranged = false;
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

                        PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                        float hitCharge = balance != null ? balance.ForsakenHitChargeGain : 40f;
                        MatchStateMachine.AddLocalSeekerForsakenHitCharge(hitCharge);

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
            if (attacker != null && attacker.GetComponent<MonsterAI>() != null)
            {
                return false;
            }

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
                if (!victim.IsOwner() || PropHuntState.IsPlayerPetrified(victim))
                {
                    return false;
                }

                bool isUtilityHit = hit.m_ranged || hit.m_skill == Skills.SkillType.Bows;
                if (isUtilityHit)
                {
                    float remainingTagHp = Mathf.Max(1f, victim.GetHealth() - UtilityTagDamageHp);
                    victim.m_hitEffects?.Create(hit.m_point, Quaternion.identity, victim.transform);
                    DamageText.instance?.ShowText(HitData.DamageModifier.Normal, hit.m_point, UtilityTagDamageHp, true);
                    victim.SetHealth(remainingTagHp);

                    if (hit.m_skill == Skills.SkillType.Spears && victim.m_body != null)
                    {
                        if (!PropHuntState.IsPlayerPetrified(victim))
                        {
                            PropOrbitCameraPatches.ForceUnlockPositionForPull(victim);
                        }

                        Vector3 pullDir = attackerPlayer.transform.position - victim.transform.position;
                        pullDir.y = 0f;
                        if (pullDir.sqrMagnitude > 0.01f)
                        {
                            pullDir.Normalize();
                            victim.ApplyPushback(pullDir, HarpoonPullForce);
                        }
                    }

                    if (victim == Player.m_localPlayer)
                    {
                        LocalFrostSlowUntil = Time.unscaledTime + UtilitySlowDurationSec;
                        GameCamera.instance?.AddShake(victim.transform.position, 2.5f, 0.8f, false);
                        TauntAudioManager.PlaySpatialTauntAt(victim.transform.position, 5, 1.35f);
                        victim.Message(
                            MessageHud.MessageType.TopLeft,
                            "TAGGED & SLOWED!",
                            0,
                            null,
                            false);
                    }

                    return false;
                }

                SpectatorDeathPatches.RecordLastSeekerAttacker(victim, attackerPlayer.GetPlayerID());

                float maxAllowedMeleeDmg = Mathf.Max(
                    1f,
                    SeekerWeaponCatalog.ScaleDamage(60f, PropHuntConfig.EffectiveSeekerMeleeDamage));
                float dmg = hit.m_damage.m_damage > 0f
                    ? Mathf.Clamp(hit.m_damage.m_damage, 1f, maxAllowedMeleeDmg)
                    : Mathf.Max(1f, PropHuntConfig.EffectiveSeekerMeleeDamage);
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
                        string tauntKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.TauntKey, KeyCode.T);
                        victim.Message(
                            MessageHud.MessageType.TopLeft,
                            $"SPOTTED! -{dmg:0} HP ({remaining:0} HP left) — [{tauntKeyLabel}] Taunt Burst or Run!",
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
        // Utility Hits Against AI Hider Bots (Frost Tag Bow & Harpoon Tether)
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.OnHit), new[] { typeof(Collider), typeof(Vector3), typeof(bool), typeof(Vector3) })]
        [HarmonyPrefix]
        private static void Projectile_OnHit_UtilityBot_Prefix(Projectile __instance, Collider collider, Vector3 hitPoint, bool water)
        {
            if (__instance == null ||
                water ||
                __instance.m_didHit ||
                !PropHuntState.IsActiveHunt ||
                !(__instance.m_owner is Player owner) ||
                owner != Player.m_localPlayer ||
                PropHuntState.GetRole(owner) != PlayerRole.Seeker ||
                !PropHuntState.IsAlive(owner))
            {
                return;
            }

            if (collider != null && collider.GetComponentInParent<Player>() != null)
            {
                return;
            }

            if (PropHuntBotController.TryHitAiHiderBotFromUtility(hitPoint, 1.85f, UtilityTagDamageHp, applyFreezeSlow: true))
            {
                SpawnGuardedLocalVfx(hitPoint, s_hashVfxIceHit, 3.5f);
                TauntAudioManager.PlaySpatialTauntAt(hitPoint, 5, 1.32f);
                owner.Message(
                    MessageHud.MessageType.TopLeft,
                    "TAGGED AI HIDER! (Slowed 2.5s)",
                    0,
                    null,
                    false);
            }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack), new Type[0])]
        [HarmonyPostfix]
        private static void Attack_DoMeleeAttack_UtilityBot_Postfix(Attack __instance)
        {
            if (__instance == null ||
                !LastAttackWasUtility ||
                !PropHuntState.IsActiveHunt ||
                !(__instance.m_character is Player local) ||
                local != Player.m_localPlayer ||
                PropHuntState.GetRole(local) != PlayerRole.Seeker ||
                !PropHuntState.IsAlive(local))
            {
                return;
            }

            Vector3 lookDir = local.GetLookDir();
            if (lookDir.sqrMagnitude < 1e-4f)
            {
                lookDir = local.transform.forward;
            }

            lookDir.Normalize();
            float reach = Mathf.Max(2.8f, __instance.m_attackRange);
            Vector3 hitCenter = local.GetCenterPoint() + lookDir * (reach * 0.6f);
            float hitRadius = Mathf.Max(1.6f, reach * 0.55f);

            if (PropHuntBotController.TryHitAiHiderBotFromUtility(hitCenter, hitRadius, UtilityTagDamageHp, applyFreezeSlow: true))
            {
                SpawnGuardedLocalVfx(hitCenter, s_hashVfxIceHit, 3.5f);
                TauntAudioManager.PlaySpatialTauntAt(hitCenter, 5, 1.32f);
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "TAGGED AI HIDER! (Slowed 2.5s)",
                    0,
                    null,
                    false);
            }
        }

        // -----------------------------------------------------------------
        // Beehive Prop Whiff Distraction ("The Bees Are NOT Happy!")
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.Damage), new[] { typeof(HitData) })]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        private static void WearNTear_Damage_BeehiveWhiff_Prefix(WearNTear __instance, HitData hit)
        {
            if (__instance == null ||
                hit == null ||
                GUIManager.IsHeadless() ||
                !PropHuntState.IsActiveHunt ||
                !PropHuntConfig.EffectiveBeehiveBoobyDecoysEnabled)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null ||
                hit.GetAttacker() != local ||
                PropHuntState.GetRole(local) != PlayerRole.Seeker ||
                !PropHuntState.IsAlive(local))
            {
                return;
            }

            ZNetView nv = __instance.GetComponentInParent<ZNetView>();
            ZDO zdo = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            if (zdo != null && zdo.GetInt(PropHuntState.HashDecoyTag, 0) == PropHuntState.DecoyTagPractice)
            {
                return;
            }

            bool isBeehive = (zdo != null && zdo.GetPrefab() == s_hashPieceBeehive) ||
                             __instance.GetComponentInParent<Beehive>() != null;
            if (!isBeehive)
            {
                return;
            }

            TriggerLocalBeehiveDistraction(__instance.transform.position, "The bees are NOT happy!");
        }

        // -----------------------------------------------------------------
        // Booby-Trap / Ankle-Biter Slow Hook
        // -----------------------------------------------------------------

        [HarmonyPatch(
            typeof(SEMan),
            nameof(SEMan.ApplyStatusEffectSpeedMods),
            new[] { typeof(float), typeof(Vector3) },
            new[] { ArgumentType.Ref, ArgumentType.Normal })]
        [HarmonyPostfix]
        private static void SEMan_ApplyStatusEffectSpeedMods_Postfix(SEMan __instance, ref float speed)
        {
            if (!IsLocalSeekerBonemassActive &&
                (IsLocalSeekerTripped || IsLocalSeekerBoobyTrapped) &&
                __instance != null &&
                __instance.m_character is Player p &&
                p == Player.m_localPlayer &&
                PropHuntState.GetRole(p) == PlayerRole.Seeker)
            {
                speed *= GetLocalDecoySlowMultiplier();
            }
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

        internal readonly struct AttackTriggerState
        {
            public readonly float Durability;
            public readonly int SelfDamage;
            public readonly bool RestoreSelfDamage;

            public AttackTriggerState(float durability, int selfDamage, bool restoreSelfDamage)
            {
                Durability = durability;
                SelfDamage = selfDamage;
                RestoreSelfDamage = restoreSelfDamage;
            }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger), new Type[0])]
        [HarmonyPrefix]
        private static void Attack_OnAttackTrigger_Prefix(Attack __instance, out AttackTriggerState __state)
        {
            if (__instance?.m_character is Player p && PropHuntState.IsParticipant(p))
            {
                float durability = __instance.m_weapon != null ? __instance.m_weapon.m_durability : -1f;
                int prevSelfDamage = __instance.m_selfDamage;
                __instance.m_selfDamage = 0;
                __state = new AttackTriggerState(durability, prevSelfDamage, true);
                return;
            }

            __state = new AttackTriggerState(-1f, 0, false);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger), new Type[0])]
        [HarmonyFinalizer]
        private static Exception Attack_OnAttackTrigger_Finalizer(Exception __exception, Attack __instance, AttackTriggerState __state)
        {
            AttackTriggerState state = __state;
            if (__instance != null)
            {
                if (state.Durability >= 0f && __instance.m_weapon != null)
                {
                    __instance.m_weapon.m_durability = state.Durability;
                }

                if (state.RestoreSelfDamage)
                {
                    __instance.m_selfDamage = state.SelfDamage;
                }
            }

            return __exception;
        }
    }
}
