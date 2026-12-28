using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Disguise
{
    /// <summary>
    /// Manages Hider clutch abilities (Decoy Prop Drop [X] and Smoke Puff [C]),
    /// server-authoritative charge tracking, VFX playback, and blocking the vanilla sit emote on [X].
    /// </summary>
    public static class HiderAbilityController
    {
        private const float PracticeCooldownSeconds = 3.0f;
        private const float ServerPracticeCooldownSeconds = 2.75f;
        private const float LocalMinReuseSeconds = 0.5f;
        private const float SmokeSpeedBurstDurationSeconds = 1.5f;
        private const float SmokeVfxLifetimeSeconds = 2.2f;

        private static readonly int HashVfxOdinDespawn = "vfx_odin_despawn".GetStableHashCode();

        private static readonly Dictionary<long, int> ServerDecoyUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, int> ServerSmokeUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> ServerLastDecoyTimeByPlayer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastSmokeTimeByPlayer = new Dictionary<long, float>();

        private static float _nextLocalDecoyTime;
        private static float _nextLocalSmokeTime;

        public static event Action<ClutchAbilityType, int, Vector3, float, float> OnLocalClutchAbilityRequested;

        public static void ResetLocalRoundCharges()
        {
            PropHuntState.LocalDecoyCharges = Mathf.Max(0, PropHuntConfig.EffectiveDecoyChargesPerRound);
            PropHuntState.LocalSmokeCharges = Mathf.Max(0, PropHuntConfig.EffectiveSmokeChargesPerRound);
            _nextLocalDecoyTime = 0f;
            _nextLocalSmokeTime = 0f;
        }

        public static void ResetServerRoundCharges()
        {
            ServerDecoyUsedByPlayer.Clear();
            ServerSmokeUsedByPlayer.Clear();
            ServerLastDecoyTimeByPlayer.Clear();
            ServerLastSmokeTimeByPlayer.Clear();
        }

        public static void ResetServerPlayerCharges(long playerId)
        {
            if (playerId == 0L)
            {
                return;
            }

            ServerDecoyUsedByPlayer.Remove(playerId);
            ServerSmokeUsedByPlayer.Remove(playerId);
            ServerLastDecoyTimeByPlayer.Remove(playerId);
            ServerLastSmokeTimeByPlayer.Remove(playerId);
        }

        public static void ResetAll()
        {
            PropHuntState.LocalDecoyCharges = 0;
            PropHuntState.LocalSmokeCharges = 0;
            PropHuntState.SmokeSpeedBurstUntil = 0f;
            _nextLocalDecoyTime = 0f;
            _nextLocalSmokeTime = 0f;
            ResetServerRoundCharges();
        }

        public static bool TryConsumeServerCharge(long playerId, ClutchAbilityType type, bool isPracticeHider)
        {
            if (type != ClutchAbilityType.DecoyDrop && type != ClutchAbilityType.SmokePuff)
            {
                return false;
            }

            float now = Time.realtimeSinceStartup;
            Dictionary<long, float> lastTimeMap = type == ClutchAbilityType.DecoyDrop
                ? ServerLastDecoyTimeByPlayer
                : ServerLastSmokeTimeByPlayer;

            if (isPracticeHider)
            {
                if (lastTimeMap.TryGetValue(playerId, out float prevPracticeTime) &&
                    now - prevPracticeTime < ServerPracticeCooldownSeconds)
                {
                    return false;
                }

                lastTimeMap[playerId] = now;
                return true;
            }

            if (lastTimeMap.TryGetValue(playerId, out float prevTime) &&
                now - prevTime < LocalMinReuseSeconds * 0.8f)
            {
                return false;
            }

            int maxCharges = type == ClutchAbilityType.DecoyDrop
                ? Mathf.Max(0, PropHuntConfig.EffectiveDecoyChargesPerRound)
                : Mathf.Max(0, PropHuntConfig.EffectiveSmokeChargesPerRound);

            if (maxCharges <= 0)
            {
                return false;
            }

            Dictionary<long, int> usedMap = type == ClutchAbilityType.DecoyDrop
                ? ServerDecoyUsedByPlayer
                : ServerSmokeUsedByPlayer;

            usedMap.TryGetValue(playerId, out int usedCount);
            if (usedCount >= maxCharges)
            {
                return false;
            }

            usedMap[playerId] = usedCount + 1;
            lastTimeMap[playerId] = now;
            return true;
        }

        public static void UpdateInput()
        {
            Player local = Player.m_localPlayer;
            if (local == null ||
                !PropHuntState.IsRoundActive ||
                PropHuntState.GetRole(local) != PlayerRole.Hider ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                PropHuntState.IsPlayerPetrified(local) ||
                IsUiBlockingInput())
            {
                return;
            }

            bool isPractice = PropHuntState.CurrentMode == MatchMode.PracticeHider;
            float now = Time.unscaledTime;

            KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
            if (Input.GetKeyDown(decoyKey))
            {
                TryTriggerLocalDecoyDrop(local, isPractice, now);
            }

            KeyCode smokeKey = PropHuntConfig.SmokePuffKey != null ? PropHuntConfig.SmokePuffKey.Value : KeyCode.C;
            if (Input.GetKeyDown(smokeKey))
            {
                TryTriggerLocalSmokePuff(local, isPractice, now);
            }
        }

        public static void PlaySmokePuffAt(Vector3 worldPos)
        {
            if (ZNetScene.instance != null)
            {
                GameObject vfxPrefab = ZNetScene.instance.GetPrefab(HashVfxOdinDespawn);
                if (vfxPrefab != null)
                {
                    SpawnGuardedVfx(vfxPrefab, worldPos, SmokeVfxLifetimeSeconds);
                    SpawnGuardedVfx(vfxPrefab, worldPos + Vector3.up * 0.55f, SmokeVfxLifetimeSeconds);
                }
            }

            TauntAudioManager.PlaySpatialTauntAt(worldPos, 4, 1.25f, 0.45f);
        }

        private static void TryTriggerLocalDecoyDrop(Player local, bool isPractice, float now)
        {
            int prefabHash = PropHuntState.GetDisguiseHash(local);
            if (!PropHuntState.IsDisguised(local) || prefabHash == 0)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Disguise as a prop first to drop a decoy!",
                    0,
                    null,
                    false);
                return;
            }

            if (isPractice)
            {
                if (now < _nextLocalDecoyTime)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Decoy cooldown: {(_nextLocalDecoyTime - now):0.0}s",
                        0,
                        null,
                        false);
                    return;
                }

                _nextLocalDecoyTime = now + PracticeCooldownSeconds;
            }
            else
            {
                if (PropHuntState.LocalDecoyCharges <= 0)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        "No Decoy charges remaining!",
                        0,
                        null,
                        false);
                    return;
                }

                if (now < _nextLocalDecoyTime)
                {
                    return;
                }

                PropHuntState.LocalDecoyCharges--;
                _nextLocalDecoyTime = now + LocalMinReuseSeconds;
            }

            Vector3 worldPos = local.transform.position;
            float lockedYaw = PropHuntState.GetLockedYaw(local);
            float scaleHint = PropHuntState.GetScaleHint(local);

            OnLocalClutchAbilityRequested?.Invoke(
                ClutchAbilityType.DecoyDrop,
                prefabHash,
                worldPos,
                lockedYaw,
                scaleHint);

            string msg = isPractice
                ? "Dropped Decoy Prop! (Practice)"
                : $"Dropped Decoy Prop! ({PropHuntState.LocalDecoyCharges} left)";
            local.Message(MessageHud.MessageType.TopLeft, msg, 0, null, false);
        }

        private static void TryTriggerLocalSmokePuff(Player local, bool isPractice, float now)
        {
            if (isPractice)
            {
                if (now < _nextLocalSmokeTime)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Smoke Puff cooldown: {(_nextLocalSmokeTime - now):0.0}s",
                        0,
                        null,
                        false);
                    return;
                }

                _nextLocalSmokeTime = now + PracticeCooldownSeconds;
            }
            else
            {
                if (PropHuntState.LocalSmokeCharges <= 0)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        "No Smoke Puff charges remaining!",
                        0,
                        null,
                        false);
                    return;
                }

                if (now < _nextLocalSmokeTime)
                {
                    return;
                }

                PropHuntState.LocalSmokeCharges--;
                _nextLocalSmokeTime = now + LocalMinReuseSeconds;
            }

            PropHuntState.SmokeSpeedBurstUntil = now + SmokeSpeedBurstDurationSeconds;

            int prefabHash = PropHuntState.GetDisguiseHash(local);
            Vector3 worldPos = local.transform.position;
            float lockedYaw = PropHuntState.GetLockedYaw(local);
            float scaleHint = PropHuntState.GetScaleHint(local);

            OnLocalClutchAbilityRequested?.Invoke(
                ClutchAbilityType.SmokePuff,
                prefabHash,
                worldPos,
                lockedYaw,
                scaleHint);

            string msg = isPractice
                ? "Smoke Puff! (+20% Speed for 1.5s)"
                : $"Smoke Puff! (+20% Speed, {PropHuntState.LocalSmokeCharges} left)";
            local.Message(MessageHud.MessageType.TopLeft, msg, 0, null, false);
        }

        private static void SpawnGuardedVfx(GameObject prefab, Vector3 position, float lifetime)
        {
            if (prefab == null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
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

        [HarmonyPatch(typeof(Player), nameof(Player.StartEmote), new[] { typeof(string), typeof(bool) })]
        private static class BlockSitEmotePatch
        {
            private static bool Prefix(Player __instance, string emote, ref bool __result)
            {
                if (__instance != null &&
                    __instance == Player.m_localPlayer &&
                    PropHuntState.IsRoundActive &&
                    PropHuntState.GetRole(__instance) == PlayerRole.Hider &&
                    string.Equals(emote, "sit", StringComparison.OrdinalIgnoreCase))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }
    }
}
