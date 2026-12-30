using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Splatform;
using UnityEngine;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Match;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Combat
{
    /// <summary>
    /// Prevents tombstone drops and skill loss during active Prop Hunt matches,
    /// strips disguises cleanly on elimination, transitions eliminated players to
    /// arena-bounded Spectator free-fly (or converts Hiders to Seekers in InfectedMode),
    /// and notifies MatchStateMachine.
    /// </summary>
    [HarmonyPatch]
    public static class SpectatorDeathPatches
    {
        private sealed class SpectatorVisualSnapshot
        {
            public readonly List<Renderer> DisabledRenderers = new List<Renderer>();
            public readonly HashSet<Renderer> DisabledRendererSet = new HashSet<Renderer>();
            public readonly List<Light> DisabledLights = new List<Light>();
            public readonly HashSet<Light> DisabledLightSet = new HashSet<Light>();
            public readonly List<ParticleSystem> StoppedParticles = new List<ParticleSystem>();
            public readonly HashSet<ParticleSystem> StoppedParticleSet = new HashSet<ParticleSystem>();
            public float NextSweepTime;
        }

        private static readonly HashSet<Player> s_spectators = new HashSet<Player>();
        private static readonly Dictionary<Player, SpectatorVisualSnapshot> s_suppressedVisuals =
            new Dictionary<Player, SpectatorVisualSnapshot>();
        private static readonly List<Renderer> s_rendererBuffer = new List<Renderer>(32);
        private static readonly List<Light> s_lightBuffer = new List<Light>(8);
        private static readonly List<ParticleSystem> s_particleBuffer = new List<ParticleSystem>(16);
        private static readonly List<Player> s_deadPlayerBuffer = new List<Player>(8);
        private static readonly List<(Vector3 Pos, string Label)> s_botSpectateTargets = new List<(Vector3 Pos, string Label)>(10);
        private static Coroutine s_infectedCoroutine;
        private static bool s_exitingSpectator;
        private static long s_lastSeekerAttackerId;
        private static bool s_awaitingServerTagSwapRespawn;
        private static float s_awaitingServerTagSwapEnteredTime;
        private static float s_awaitingServerTagSwapUntil;

        private static string s_botSpectateLabel = string.Empty;
        private static int s_botSpectateIndex = -1;
        private static float s_botSpectateYaw;
        private static float s_botSpectatePitch = 18f;
        private static bool s_botSpectateAnglesInit;

        private const float VisualSweepIntervalSec = 0.25f;
        private const float BotSpectateFollowDistance = 3.8f;
        private const float BotSpectateMouseSensitivity = 2.5f;
        private const float BotSpectateStickYawSpeed = 150f;
        private const float BotSpectateStickPitchSpeed = 120f;
        private const float BotSpectateStickDeadzone = 0.10f;
        private const int BotSpectateCharacterLayerBit = 1 << 9;

        public static string CurrentBotSpectateLabel { get; private set; } = string.Empty;
        public static bool IsFollowingBotSpectateTarget => !string.IsNullOrEmpty(s_botSpectateLabel);

        public static void ResetBotSpectateTarget()
        {
            s_botSpectateLabel = string.Empty;
            s_botSpectateIndex = -1;
            s_botSpectateAnglesInit = false;
            CurrentBotSpectateLabel = string.Empty;
        }

        private static void ResetLocalTwistState()
        {
            PropHuntState.LocalForsakenCharge = 0f;
            PropHuntState.LocalForsakenActiveRemaining = 0f;
            PropHuntState.LocalMeadBuffRemaining = 0f;
            PropHuntState.LocalMeadBuffLabel = string.Empty;
            PropHuntState.LocalMeadIsLightfoot = false;
        }

        internal static void RecordLastSeekerAttacker(Player victim, long attackerPlayerId)
        {
            if (victim != null && victim == Player.m_localPlayer)
            {
                s_lastSeekerAttackerId = attackerPlayerId;
            }
        }

        public static bool IsInfectedConverting(Player player) =>
            player != null && player == Player.m_localPlayer && s_infectedCoroutine != null;

        public static bool IsSpectator(Player player)
        {
            return player != null && s_spectators.Contains(player);
        }

        private const float InfectedRespawnDelaySec = 3f;
        private const float TagSwapServerConfirmTimeoutSec = 8f;

        private static void SuppressSpectatorVisuals(Player player, bool force = false)
        {
            if (player == null)
            {
                return;
            }

            bool forceSweep = force;
            if (!s_suppressedVisuals.TryGetValue(player, out SpectatorVisualSnapshot snapshot))
            {
                snapshot = new SpectatorVisualSnapshot();
                s_suppressedVisuals[player] = snapshot;
                forceSweep = true;
            }

            float now = Time.unscaledTime;
            if (!forceSweep && now < snapshot.NextSweepTime)
            {
                return;
            }

            snapshot.NextSweepTime = now + VisualSweepIntervalSec;

            s_rendererBuffer.Clear();
            player.GetComponentsInChildren(true, s_rendererBuffer);
            for (int i = 0; i < s_rendererBuffer.Count; i++)
            {
                Renderer r = s_rendererBuffer[i];
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    if (snapshot.DisabledRendererSet.Add(r))
                    {
                        snapshot.DisabledRenderers.Add(r);
                    }
                }
            }
            s_rendererBuffer.Clear();

            s_lightBuffer.Clear();
            player.GetComponentsInChildren(true, s_lightBuffer);
            for (int i = 0; i < s_lightBuffer.Count; i++)
            {
                Light l = s_lightBuffer[i];
                if (l != null && l.enabled)
                {
                    l.enabled = false;
                    if (snapshot.DisabledLightSet.Add(l))
                    {
                        snapshot.DisabledLights.Add(l);
                    }
                }
            }
            s_lightBuffer.Clear();

            s_particleBuffer.Clear();
            player.GetComponentsInChildren(true, s_particleBuffer);
            for (int i = 0; i < s_particleBuffer.Count; i++)
            {
                ParticleSystem ps = s_particleBuffer[i];
                if (ps != null && ps.isPlaying)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (snapshot.StoppedParticleSet.Add(ps))
                    {
                        snapshot.StoppedParticles.Add(ps);
                    }
                }
            }
            s_particleBuffer.Clear();
        }

        private static void RestoreSpectatorVisuals(Player player)
        {
            if (player == null || !s_suppressedVisuals.TryGetValue(player, out SpectatorVisualSnapshot snapshot))
            {
                return;
            }

            for (int i = 0; i < snapshot.DisabledRenderers.Count; i++)
            {
                Renderer r = snapshot.DisabledRenderers[i];
                if (r != null)
                {
                    r.enabled = true;
                }
            }

            for (int i = 0; i < snapshot.DisabledLights.Count; i++)
            {
                Light l = snapshot.DisabledLights[i];
                if (l != null)
                {
                    l.enabled = true;
                }
            }

            for (int i = 0; i < snapshot.StoppedParticles.Count; i++)
            {
                ParticleSystem ps = snapshot.StoppedParticles[i];
                if (ps != null)
                {
                    ps.Play(true);
                }
            }

            s_suppressedVisuals.Remove(player);
        }

        private static void PruneDestroyedSpectators()
        {
            if (s_spectators.Count > 0)
            {
                s_deadPlayerBuffer.Clear();
                foreach (Player p in s_spectators)
                {
                    if (p == null)
                    {
                        s_deadPlayerBuffer.Add(p);
                    }
                }

                for (int i = 0; i < s_deadPlayerBuffer.Count; i++)
                {
                    s_spectators.Remove(s_deadPlayerBuffer[i]);
                }

                s_deadPlayerBuffer.Clear();
            }

            if (s_suppressedVisuals.Count > 0)
            {
                s_deadPlayerBuffer.Clear();
                foreach (KeyValuePair<Player, SpectatorVisualSnapshot> kv in s_suppressedVisuals)
                {
                    if (kv.Key == null)
                    {
                        s_deadPlayerBuffer.Add(kv.Key);
                    }
                }

                for (int i = 0; i < s_deadPlayerBuffer.Count; i++)
                {
                    s_suppressedVisuals.Remove(s_deadPlayerBuffer[i]);
                }

                s_deadPlayerBuffer.Clear();
            }
        }

        public static void SyncAllSpectators()
        {
            if (!PropHuntState.IsInMatch)
            {
                if (s_spectators.Count > 0 || s_suppressedVisuals.Count > 0)
                {
                    ExitAllSpectators();
                }

                return;
            }

            PruneDestroyedSpectators();

            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers == null)
            {
                return;
            }

            for (int i = 0; i < allPlayers.Count; i++)
            {
                Player p = allPlayers[i];
                if (p == null)
                {
                    continue;
                }

                if (PropHuntState.IsParticipant(p) && PropHuntState.GetRole(p) == PlayerRole.Spectator)
                {
                    if (DisguiseVisualController.IsVisuallyDisguised(p))
                    {
                        DisguiseVisualController.ClearDisguise(p);
                    }

                    bool newlyAdded = s_spectators.Add(p);

                    if (p.m_collider != null && p.m_collider.enabled)
                    {
                        p.m_collider.enabled = false;
                    }

                    if (p.m_body != null)
                    {
                        if (p.m_body.useGravity)
                        {
                            p.m_body.useGravity = false;
                        }

                        if (newlyAdded || p != Player.m_localPlayer)
                        {
                            p.m_body.linearVelocity = Vector3.zero;
                        }
                    }

                    if (newlyAdded || p.m_lodVisible)
                    {
                        p.SetVisible(false);
                    }

                    SuppressSpectatorVisuals(p, force: newlyAdded);
                }
                else if (s_spectators.Contains(p) && !IsInfectedConverting(p))
                {
                    if (p == Player.m_localPlayer &&
                        s_awaitingServerTagSwapRespawn &&
                        PropHuntState.CurrentMode == MatchMode.TagSwap &&
                        PropHuntState.IsActiveHunt &&
                        PropHuntState.GetRole(p) == PlayerRole.Seeker)
                    {
                        s_awaitingServerTagSwapRespawn = false;
                        s_awaitingServerTagSwapUntil = 0f;
                        float elapsed = Time.unscaledTime - s_awaitingServerTagSwapEnteredTime;
                        float remainingDelay = Mathf.Max(0f, InfectedRespawnDelaySec - elapsed);
                        if (remainingDelay <= 0.05f)
                        {
                            ApplyLocalConvertedSeekerState(p);
                        }
                        else
                        {
                            s_infectedCoroutine = p.StartCoroutine(InfectedConversionRoutine(p, remainingDelay));
                        }
                    }
                    else
                    {
                        ExitSpectatorMode(p);
                    }
                }
            }

            if (s_awaitingServerTagSwapRespawn && Time.unscaledTime >= s_awaitingServerTagSwapUntil)
            {
                s_awaitingServerTagSwapRespawn = false;
                s_awaitingServerTagSwapUntil = 0f;
            }
        }

        public static void EnterSpectatorMode(Player player)
        {
            if (player == null)
            {
                return;
            }

            if (DisguiseVisualController.IsVisuallyDisguised(player))
            {
                DisguiseVisualController.ClearDisguise(player);
            }

            PropColliderController.RestoreOriginalCollider(player);

            if (player == Player.m_localPlayer)
            {
                SeekerLoadoutService.StripTemporaryKitItems(player);
                ForcedPvpPatches.ResetFrostSlow();
                ResetLocalTwistState();
                ResetBotSpectateTarget();
            }

            PropHuntState.SetDisguiseHash(player, 0);
            PropHuntState.SetPositionLocked(player, false);
            PropHuntState.SetPlayerPetrified(player, false);
            PropHuntState.SetHoverText(player, string.Empty);
            PropHuntState.SetRole(player, PlayerRole.Spectator);
            PropHuntState.SetAlive(player, false);

            s_spectators.Add(player);

            float safeMaxHp = Mathf.Max(100f, player.GetMaxHealth());
            player.SetMaxHealth(safeMaxHp);
            player.SetHealth(safeMaxHp);

            if (player.m_collider != null)
            {
                player.m_collider.enabled = false;
            }

            if (player.m_body != null)
            {
                player.m_body.useGravity = false;
                player.m_body.linearVelocity = Vector3.zero;
            }

            player.SetVisible(false);
            SuppressSpectatorVisuals(player, force: true);

            if (player == Player.m_localPlayer)
            {
                PropOrbitCameraPatches.ResetOrbit();
                ResetBotSpectateTarget();
            }
        }

        public static void ExitSpectatorMode(Player player, bool cancelInfected = true)
        {
            if (player == null)
            {
                return;
            }

            if (cancelInfected && player == Player.m_localPlayer)
            {
                if (s_infectedCoroutine != null)
                {
                    player.StopCoroutine(s_infectedCoroutine);
                    s_infectedCoroutine = null;
                }

                s_awaitingServerTagSwapRespawn = false;
                s_awaitingServerTagSwapUntil = 0f;
            }

            s_spectators.Remove(player);

            if (player.m_collider != null)
            {
                player.m_collider.enabled = true;
            }

            if (player.m_body != null)
            {
                player.m_body.useGravity = true;
                player.m_body.linearVelocity = Vector3.zero;
            }

            player.m_maxAirAltitude = player.transform.position.y;

            RestoreSpectatorVisuals(player);

            player.m_lodVisible = false;
            s_exitingSpectator = true;
            try
            {
                player.SetVisible(true);
            }
            finally
            {
                s_exitingSpectator = false;
            }

            player.m_visEquipment?.UpdateEquipmentVisuals();
            player.m_visEquipment?.UpdateLodgroup();

            if (player == Player.m_localPlayer)
            {
                PropOrbitCameraPatches.ResetOrbit();
                ResetBotSpectateTarget();
            }
        }

        public static void ExitAllSpectators()
        {
            s_lastSeekerAttackerId = 0L;
            s_awaitingServerTagSwapRespawn = false;
            s_awaitingServerTagSwapUntil = 0f;
            ResetBotSpectateTarget();

            if (s_infectedCoroutine != null && Player.m_localPlayer != null)
            {
                Player.m_localPlayer.StopCoroutine(s_infectedCoroutine);
                s_infectedCoroutine = null;
            }

            if (s_spectators.Count > 0)
            {
                var copy = new List<Player>(s_spectators);
                for (int i = 0; i < copy.Count; i++)
                {
                    if (copy[i] != null)
                    {
                        ExitSpectatorMode(copy[i]);
                    }
                }

                s_spectators.Clear();
            }

            s_suppressedVisuals.Clear();
        }

        private static IEnumerator InfectedConversionRoutine(Player player, float delaySeconds = InfectedRespawnDelaySec)
        {
            if (delaySeconds > 0f)
            {
                yield return new WaitForSeconds(delaySeconds);
            }

            s_infectedCoroutine = null;

            if (player == null || player != Player.m_localPlayer)
            {
                yield break;
            }

            if (!PropHuntState.IsActiveHunt)
            {
                yield break;
            }

            ApplyLocalConvertedSeekerState(player);
        }

        private static void ApplyLocalConvertedSeekerState(Player player)
        {
            if (player == null || player != Player.m_localPlayer || !PropHuntState.IsActiveHunt)
            {
                return;
            }

            s_awaitingServerTagSwapRespawn = false;
            s_awaitingServerTagSwapUntil = 0f;

            PropHuntState.SetRole(player, PlayerRole.Seeker);
            PropHuntState.SetAlive(player, true);
            PropHuntState.SetPlayerPetrified(player, false);
            ResetLocalTwistState();
            ExitSpectatorMode(player, cancelInfected: false);
            ResetBotSpectateTarget();
            PropOrbitCameraPatches.ResetOrbit();

            float seekerHp = PropHuntConfig.EffectiveSeekerBaseHp;
            player.SetMaxHealth(seekerHp);
            player.SetHealth(seekerHp);
            player.AddStamina(PropHuntConfig.EffectiveSeekerBaseStamina);

            Vector3 spawnPos = PropHuntState.SeekerSpawnPos.sqrMagnitude > 1f
                ? PropHuntState.SeekerSpawnPos
                : (PropHuntState.ArenaOrigin + Vector3.up * 2f);
            CharacterSnapshotService.WarpPlayerImmediate(player, spawnPos, player.transform.rotation);

            SeekerLoadoutService.ApplySeekerLoadout(player);
            ForcedPvpPatches.ResetFrostSlow();
            ForcedPvpPatches.EnsureLocalPvp(true);
            string convertedMsg = PropHuntState.CurrentMode == MatchMode.TagSwap
                ? "Tag Swap! You are now the SEEKER!"
                : "Infected! You are now a Seeker!";
            player.Message(
                MessageHud.MessageType.Center,
                convertedMsg,
                0,
                null,
                true);
        }

        private static string ResolveDisguiseLabel(Player player)
        {
            if (player == null)
            {
                return "Undisguised";
            }

            string hover = PropHuntState.GetHoverText(player);
            if (!string.IsNullOrWhiteSpace(hover))
            {
                return hover.Trim();
            }

            int hash = PropHuntState.GetDisguiseHash(player);
            if (hash != 0 &&
                PropWhitelist.TryGetEntry(hash, out var entry) &&
                !string.IsNullOrWhiteSpace(entry.PrefabName))
            {
                return entry.PrefabName.Replace('_', ' ').Trim();
            }

            return "Undisguised";
        }

        // -----------------------------------------------------------------
        // Death, Tombstone, Death-Pin & Skill Loss Interception
        // -----------------------------------------------------------------

        private static bool IsSurvivalDeathShieldActive()
        {
            return PropHuntState.IsMatchActive || CharacterSnapshotService.HasActiveSnapshot;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.CreateTombStone), new Type[0])]
        [HarmonyPrefix]
        private static bool Player_CreateTombStone_Prefix(Player __instance)
        {
            if (IsSurvivalDeathShieldActive())
            {
                return false;
            }

            return !PropHuntState.IsParticipant(__instance);
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.OnDeath), new Type[0])]
        [HarmonyPrefix]
        private static bool Skills_OnDeath_Prefix(Skills __instance)
        {
            if (IsSurvivalDeathShieldActive())
            {
                return false;
            }

            return !(__instance != null && __instance.m_player != null && PropHuntState.IsParticipant(__instance.m_player));
        }

        [HarmonyPatch(typeof(Skills), nameof(Skills.Clear), new Type[0])]
        [HarmonyPrefix]
        private static bool Skills_Clear_Prefix(Skills __instance)
        {
            if (IsSurvivalDeathShieldActive())
            {
                return false;
            }

            return !(__instance != null && __instance.m_player != null && PropHuntState.IsParticipant(__instance.m_player));
        }

        [HarmonyPatch(typeof(PlayerProfile), nameof(PlayerProfile.SetDeathPoint), new[] { typeof(Vector3) })]
        [HarmonyPrefix]
        private static bool PlayerProfile_SetDeathPoint_Prefix()
        {
            return !IsSurvivalDeathShieldActive();
        }

        [HarmonyPatch(
            typeof(Minimap),
            nameof(Minimap.AddPin),
            new[]
            {
                typeof(Vector3),
                typeof(Minimap.PinType),
                typeof(string),
                typeof(bool),
                typeof(bool),
                typeof(long),
                typeof(PlatformUserID)
            })]
        [HarmonyPrefix]
        private static bool Minimap_AddPin_Prefix(Minimap.PinType type, ref Minimap.PinData __result)
        {
            if (type == Minimap.PinType.Death && IsSurvivalDeathShieldActive())
            {
                __result = null;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.OnDeath), new Type[0])]
        [HarmonyPrefix]
        private static bool Player_OnDeath_Prefix(Player __instance)
        {
            if (__instance == null || !PropHuntState.IsParticipant(__instance))
            {
                return true;
            }

            PlayerRole role = PropHuntState.GetRole(__instance);
            MatchMode mode = PropHuntState.CurrentMode;
            bool isFreezeTagHider = PropHuntState.IsActiveHunt &&
                                    mode == MatchMode.FreezeTag &&
                                    role == PlayerRole.Hider;

            if (isFreezeTagHider)
            {
                __instance.GetSEMan()?.RemoveAllStatusEffects(true);

                if (__instance != Player.m_localPlayer)
                {
                    return false;
                }

                string frozenDisguiseLabel = ResolveDisguiseLabel(__instance);
                long frozenKillerId = s_lastSeekerAttackerId;
                s_lastSeekerAttackerId = 0L;

                __instance.SetHealth(1f);
                PropHuntState.SetAlive(__instance, true);
                PropHuntState.SetPlayerPetrified(__instance, true);
                PropHuntState.SetPositionLocked(__instance, true);
                ResetLocalTwistState();
                PropOrbitCameraPatches.ApplyBodyLockConstraints(__instance, true);

                if (__instance.m_body != null && !__instance.m_body.isKinematic)
                {
                    Vector3 vel = __instance.m_body.linearVelocity;
                    __instance.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                }

                MatchStateMachine.NotifyPlayerEliminated(
                    __instance.GetPlayerID(),
                    __instance.GetPlayerName(),
                    frozenKillerId,
                    frozenDisguiseLabel);

                __instance.Message(
                    MessageHud.MessageType.Center,
                    "PETRIFIED! Stay put — a Hider standing near you for 2s will rescue you!",
                    0,
                    null,
                    true);
                return false;
            }

            string disguiseLabel = ResolveDisguiseLabel(__instance);

            DisguiseVisualController.ClearDisguise(__instance);
            PropColliderController.RestoreOriginalCollider(__instance);
            __instance.GetSEMan()?.RemoveAllStatusEffects(true);

            if (__instance != Player.m_localPlayer)
            {
                return false;
            }

            PropHuntState.SetDisguiseHash(__instance, 0);
            PropHuntState.SetPositionLocked(__instance, false);
            PropHuntState.SetPlayerPetrified(__instance, false);
            PropHuntState.SetHoverText(__instance, string.Empty);

            if (role == PlayerRole.Hider)
            {
                long killerId = s_lastSeekerAttackerId;
                s_lastSeekerAttackerId = 0L;
                PropHuntState.SetAlive(__instance, false);
                MatchStateMachine.NotifyPlayerEliminated(__instance.GetPlayerID(), __instance.GetPlayerName(), killerId, disguiseLabel);

                bool serverAlreadyConvertedToSeeker =
                    mode == MatchMode.TagSwap &&
                    PropHuntState.IsActiveHunt &&
                    PropHuntState.GetRole(__instance) == PlayerRole.Seeker;

                bool waitForAuthoritativeTagSwap =
                    PropHuntState.IsActiveHunt &&
                    mode == MatchMode.TagSwap &&
                    killerId == 0L &&
                    !serverAlreadyConvertedToSeeker;

                bool convertToSeeker = PropHuntState.IsActiveHunt &&
                                       ((mode == MatchMode.TagSwap && (killerId != 0L || serverAlreadyConvertedToSeeker)) ||
                                        mode == MatchMode.Infected ||
                                        PropHuntConfig.EffectiveInfectedMode);
                if (waitForAuthoritativeTagSwap)
                {
                    EnterSpectatorMode(__instance);
                    if (s_infectedCoroutine != null)
                    {
                        __instance.StopCoroutine(s_infectedCoroutine);
                        s_infectedCoroutine = null;
                    }

                    s_awaitingServerTagSwapRespawn = true;
                    s_awaitingServerTagSwapEnteredTime = Time.unscaledTime;
                    s_awaitingServerTagSwapUntil = Time.unscaledTime + TagSwapServerConfirmTimeoutSec;
                    __instance.Message(
                        MessageHud.MessageType.Center,
                        "Tagged! Waiting for server role swap...",
                        0,
                        null,
                        true);
                }
                else if (convertToSeeker)
                {
                    EnterSpectatorMode(__instance);
                    s_awaitingServerTagSwapRespawn = false;
                    s_awaitingServerTagSwapUntil = 0f;
                    if (s_infectedCoroutine != null)
                    {
                        __instance.StopCoroutine(s_infectedCoroutine);
                    }

                    s_infectedCoroutine = __instance.StartCoroutine(InfectedConversionRoutine(__instance));
                    string convertNotice = mode == MatchMode.TagSwap
                        ? "Tagged! Swapping to Seeker in 3s..."
                        : "Eliminated! Converting to Seeker in 3s...";
                    __instance.Message(
                        MessageHud.MessageType.Center,
                        convertNotice,
                        0,
                        null,
                        true);
                }
                else
                {
                    EnterSpectatorMode(__instance);
                    __instance.Message(
                        MessageHud.MessageType.Center,
                        "You were found! Entering Spectator Mode.",
                        0,
                        null,
                        true);
                }
            }
            else if (role == PlayerRole.Seeker)
            {
                long killerId = s_lastSeekerAttackerId;
                s_lastSeekerAttackerId = 0L;
                PropHuntState.SetAlive(__instance, false);
                MatchStateMachine.NotifyPlayerEliminated(__instance.GetPlayerID(), __instance.GetPlayerName(), killerId);
                EnterSpectatorMode(__instance);
                __instance.Message(
                    MessageHud.MessageType.Center,
                    "Knocked out! Entering Spectator Mode.",
                    0,
                    null,
                    true);
            }
            else
            {
                float safeMaxHp = Mathf.Max(100f, __instance.GetMaxHealth());
                __instance.SetMaxHealth(safeMaxHp);
                __instance.SetHealth(safeMaxHp);
            }

            return false;
        }

        // -----------------------------------------------------------------
        // Spectator Visibility
        // -----------------------------------------------------------------

        [HarmonyPatch(typeof(Character), nameof(Character.SetVisible), new[] { typeof(bool) })]
        [HarmonyPrefix]
        private static void Character_SetVisible_Spectator_Prefix(Character __instance, ref bool visible)
        {
            if (!s_exitingSpectator && __instance is Player player && IsSpectator(player))
            {
                visible = false;
            }
        }

        // -----------------------------------------------------------------
        // Spectator Bot Target Cycling Fallback ([LMB] / [RMB] when 0 live humans)
        // -----------------------------------------------------------------

        private static bool IsSpectatorUiBlockingInput()
        {
            return PropHuntMenuPanel.IsMenuOpen ||
                   global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   Menu.IsVisible() ||
                   InventoryGui.IsVisible() ||
                   Minimap.IsOpen() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static bool IsAnySpectatorFreeFlyInputHeld()
        {
            if (Input.GetKey(KeyCode.W) || ZInput.GetButton("Forward") ||
                Input.GetKey(KeyCode.S) || ZInput.GetButton("Backward") ||
                Input.GetKey(KeyCode.A) || ZInput.GetButton("Left") ||
                Input.GetKey(KeyCode.D) || ZInput.GetButton("Right") ||
                Input.GetKey(KeyCode.Space) || ZInput.GetButton("Jump") ||
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C) || ZInput.GetButton("Crouch"))
            {
                return true;
            }

            float joyX = ZInput.GetJoyLeftStickX();
            float joyY = ZInput.GetJoyLeftStickY();
            return Mathf.Abs(joyX) > BotSpectateStickDeadzone || Mathf.Abs(joyY) > BotSpectateStickDeadzone;
        }

        private static bool HasAnyAliveHumanSpectateTarget(Player localSpectator)
        {
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers == null)
            {
                return false;
            }

            for (int i = 0; i < allPlayers.Count; i++)
            {
                Player candidate = allPlayers[i];
                if (candidate == null || candidate == localSpectator || !PropHuntState.IsAlive(candidate))
                {
                    continue;
                }

                PlayerRole role = PropHuntState.GetRole(candidate);
                if (role == PlayerRole.Hider || role == PlayerRole.Seeker)
                {
                    return true;
                }
            }

            return false;
        }

        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateCamera), new[] { typeof(float) })]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void GameCamera_UpdateCamera_BotSpectateFallback_Postfix(GameCamera __instance, float dt)
        {
            Player local = Player.m_localPlayer;
            bool blockedByTagSwapState = PropHuntState.CurrentMode == MatchMode.TagSwap &&
                                         local != null &&
                                         (PropHuntState.IsAlive(local) ||
                                          IsInfectedConverting(local) ||
                                          s_awaitingServerTagSwapRespawn);

            if (__instance == null ||
                !PropHuntState.IsInMatch ||
                !PropHuntState.IsLocalSpectator ||
                blockedByTagSwapState)
            {
                if (IsFollowingBotSpectateTarget || s_botSpectateAnglesInit)
                {
                    ResetBotSpectateTarget();
                }

                return;
            }

            if (local == null)
            {
                ResetBotSpectateTarget();
                return;
            }

            if (!string.Equals(PropOrbitCameraPatches.CurrentSpectateTargetLabel, "Free-Fly", StringComparison.Ordinal))
            {
                if (IsFollowingBotSpectateTarget)
                {
                    ResetBotSpectateTarget();
                }

                return;
            }

            bool uiBlocked = IsSpectatorUiBlockingInput();
            if (!uiBlocked)
            {
                if (IsAnySpectatorFreeFlyInputHeld())
                {
                    if (IsFollowingBotSpectateTarget)
                    {
                        ResetBotSpectateTarget();
                    }

                    return;
                }

                int cycleDir = 0;
                if (Input.GetMouseButtonDown(0))
                {
                    cycleDir = 1;
                }
                else if (Input.GetMouseButtonDown(1))
                {
                    cycleDir = -1;
                }

                if (cycleDir != 0 && !HasAnyAliveHumanSpectateTarget(local))
                {
                    s_botSpectateTargets.Clear();
                    PropHuntBotController.AppendClientBotSpectatePositions(s_botSpectateTargets);
                    if (s_botSpectateTargets.Count > 0)
                    {
                        int currentIdx = -1;
                        if (!string.IsNullOrEmpty(s_botSpectateLabel))
                        {
                            for (int i = 0; i < s_botSpectateTargets.Count; i++)
                            {
                                if (string.Equals(s_botSpectateTargets[i].Label, s_botSpectateLabel, StringComparison.Ordinal))
                                {
                                    currentIdx = i;
                                    break;
                                }
                            }
                        }

                        int count = s_botSpectateTargets.Count;
                        int nextIdx = currentIdx < 0
                            ? (cycleDir >= 0 ? 0 : count - 1)
                            : (currentIdx + cycleDir + count) % count;

                        s_botSpectateIndex = nextIdx;
                        s_botSpectateLabel = s_botSpectateTargets[nextIdx].Label;
                        CurrentBotSpectateLabel = s_botSpectateLabel;

                        if (!s_botSpectateAnglesInit)
                        {
                            Vector3 angles = __instance.transform.eulerAngles;
                            s_botSpectateYaw = angles.y;
                            s_botSpectatePitch = 18f;
                            s_botSpectateAnglesInit = true;
                        }

                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            $"Spectating: {s_botSpectateLabel}",
                            0,
                            null,
                            false);
                    }
                    else
                    {
                        ResetBotSpectateTarget();
                    }
                }
            }

            if (string.IsNullOrEmpty(s_botSpectateLabel))
            {
                return;
            }

            s_botSpectateTargets.Clear();
            PropHuntBotController.AppendClientBotSpectatePositions(s_botSpectateTargets);
            if (s_botSpectateTargets.Count == 0)
            {
                ResetBotSpectateTarget();
                return;
            }

            int activeIdx = -1;
            for (int i = 0; i < s_botSpectateTargets.Count; i++)
            {
                if (string.Equals(s_botSpectateTargets[i].Label, s_botSpectateLabel, StringComparison.Ordinal))
                {
                    activeIdx = i;
                    break;
                }
            }

            if (activeIdx < 0)
            {
                activeIdx = Mathf.Clamp(s_botSpectateIndex, 0, s_botSpectateTargets.Count - 1);
                s_botSpectateIndex = activeIdx;
                s_botSpectateLabel = s_botSpectateTargets[activeIdx].Label;
                CurrentBotSpectateLabel = s_botSpectateLabel;
            }

            if (!uiBlocked)
            {
                s_botSpectateYaw += Input.GetAxis("Mouse X") * BotSpectateMouseSensitivity;
                s_botSpectatePitch -= Input.GetAxis("Mouse Y") * BotSpectateMouseSensitivity;

                float stickX = ZInput.GetJoyRightStickX();
                float stickY = ZInput.GetJoyRightStickY();
                if (Mathf.Abs(stickX) > BotSpectateStickDeadzone)
                {
                    s_botSpectateYaw += stickX * BotSpectateStickYawSpeed * dt;
                }

                if (Mathf.Abs(stickY) > BotSpectateStickDeadzone)
                {
                    s_botSpectatePitch -= stickY * BotSpectateStickPitchSpeed * dt;
                }

                s_botSpectateYaw = Mathf.Repeat(s_botSpectateYaw, 360f);
                s_botSpectatePitch = Mathf.Clamp(s_botSpectatePitch, -35f, 75f);
            }

            Vector3 targetPos = s_botSpectateTargets[activeIdx].Pos;
            Vector3 pivot = targetPos + Vector3.up * 1.15f;
            int mask = __instance.m_blockCameraMask.value != 0
                ? (__instance.m_blockCameraMask.value & ~BotSpectateCharacterLayerBit)
                : ((1 << 0) | (1 << 10) | (1 << 11) | (1 << 12) | (1 << 15) | (1 << 20));

            Quaternion orbitRot = Quaternion.Euler(s_botSpectatePitch, s_botSpectateYaw, 0f);
            Vector3 desiredOffset = orbitRot * (Vector3.back * BotSpectateFollowDistance);
            Vector3 desiredPos = pivot + desiredOffset;

            if (desiredOffset.sqrMagnitude > 1e-4f &&
                Physics.SphereCast(pivot, 0.20f, desiredOffset.normalized, out RaycastHit hit, BotSpectateFollowDistance, mask, QueryTriggerInteraction.Ignore))
            {
                float clippedDist = Mathf.Clamp(hit.distance - 0.16f, 0.05f, BotSpectateFollowDistance);
                desiredPos = pivot + desiredOffset.normalized * clippedDist;
            }

            float minFloorY = PropHuntState.ArenaOrigin.y >= PropHuntState.SkyArenaMinAltitudeY
                ? PropHuntState.ArenaOrigin.y + 0.35f
                : targetPos.y + 0.35f;
            if (desiredPos.y < minFloorY)
            {
                desiredPos.y = minFloorY;
            }

            __instance.transform.position = desiredPos;
            __instance.transform.LookAt(pivot);
        }
    }
}
