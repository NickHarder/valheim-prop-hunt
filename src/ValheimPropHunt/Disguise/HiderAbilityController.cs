using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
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
        private const float AnkleBiterDashDistance = 4.2f;
        private const float AnkleBiterWallClearance = 0.55f;
        private const float AnkleBiterSfxLifetimeSeconds = 3.0f;
        // Solid walls/terrain/pieces: Default (0), piece (10), terrain (11), Default_small (15), static_solid (20)
        private const int AnkleBiterWallLayerMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);

        private static readonly int HashVfxOdinDespawn = "vfx_odin_despawn".GetStableHashCode();
        private static readonly int HashSfxBoarAttack = "sfx_boar_attack".GetStableHashCode();
        private static readonly RaycastHit[] TackleHitBuffer = new RaycastHit[16];

        private static readonly Dictionary<long, int> ServerDecoyUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, int> ServerSmokeUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> ServerLastDecoyTimeByPlayer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastSmokeTimeByPlayer = new Dictionary<long, float>();

        private static float _nextLocalDecoyTime;
        private static float _nextLocalSmokeTime;
        private static float _ankleBiterCooldownUntil;

        public static event Action<ClutchAbilityType, int, Vector3, float, float> OnLocalClutchAbilityRequested;
        public static event Action<Vector3, Vector3> OnLocalAnkleBiterTackle;

        public static bool IsAnkleBiterActiveNow()
        {
            return PropHuntState.IsActiveHunt &&
                   (PropHuntState.CurrentMode == MatchMode.HunterRevenge ||
                    (PropHuntConfig.EffectiveAnkleBiterEnabled && PropHuntState.IsHuntOverdrive));
        }

        public static bool IsLocalSmallProp()
        {
            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsDisguised(local))
            {
                return false;
            }

            int prefabHash = PropHuntState.GetDisguiseHash(local);
            return prefabHash != 0 &&
                   PropWhitelist.TryGetEntry(prefabHash, out PropWhitelistEntry entry) &&
                   entry != null &&
                   entry.Tier == PropSizeTier.Small;
        }

        public static float GetAnkleBiterCooldownRemaining()
        {
            return Mathf.Max(0f, _ankleBiterCooldownUntil - Time.time);
        }

        public static void ResetLocalRoundCharges()
        {
            PropHuntState.LocalDecoyCharges = Mathf.Max(0, PropHuntConfig.EffectiveDecoyChargesPerRound);
            PropHuntState.LocalSmokeCharges = Mathf.Max(0, PropHuntConfig.EffectiveSmokeChargesPerRound);
            _nextLocalDecoyTime = 0f;
            _nextLocalSmokeTime = 0f;
            _ankleBiterCooldownUntil = 0f;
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
            _ankleBiterCooldownUntil = 0f;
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

            KeyCode tackleKey = PropHuntConfig.TackleKey != null ? PropHuntConfig.TackleKey.Value : KeyCode.K;
            if (IsAnkleBiterActiveNow() && IsLocalSmallProp() && Input.GetKeyDown(tackleKey))
            {
                TryTriggerLocalAnkleBiterTackle(local);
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

        private static void TryTriggerLocalAnkleBiterTackle(Player local)
        {
            float remaining = GetAnkleBiterCooldownRemaining();
            if (remaining > 0f)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Ankle-Biter ready in {remaining:0.0}s",
                    0,
                    null,
                    false);
                return;
            }

            // Auto-unlock [F] position lock before dashing so physics constraints never trap the Hider.
            PropOrbitCameraPatches.ForceUnlockPositionForPull(local);

            Vector3 origin = local.transform.position;
            Vector3 forward = GameCamera.instance != null
                ? GameCamera.instance.transform.forward
                : local.GetLookDir();
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = local.transform.forward;
                forward.y = 0f;
            }

            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Vector3.forward;
            }

            forward.Normalize();

            float clampedDist = ComputeSafeDashDistance(local.transform, origin, forward, AnkleBiterDashDistance);
            Vector3 targetPos = origin + forward * clampedDist;

            local.transform.position = targetPos;
            if (local.m_body != null && !local.m_body.isKinematic)
            {
                Vector3 vel = local.m_body.linearVelocity;
                local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
            }

            PlayGuardedLocalSfx(targetPos, HashSfxBoarAttack);
            _ankleBiterCooldownUntil = Time.time + Mathf.Max(0f, PropHuntConfig.EffectiveAnkleBiterCooldownSeconds);
            OnLocalAnkleBiterTackle?.Invoke(local.transform.position, forward);
        }

        private static float ComputeSafeDashDistance(Transform selfTransform, Vector3 origin, Vector3 forward, float maxDist)
        {
            float allowed = maxDist;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float rayLength = maxDist + AnkleBiterWallClearance;

            allowed = ClampRayAgainstSolidWalls(selfTransform, origin + Vector3.up * 0.45f, forward, rayLength, allowed);
            allowed = ClampRayAgainstSolidWalls(selfTransform, origin + Vector3.up * 0.90f, forward, rayLength, allowed);
            allowed = ClampRayAgainstSolidWalls(selfTransform, origin + Vector3.up * 0.45f + right * 0.22f, forward, rayLength, allowed);
            allowed = ClampRayAgainstSolidWalls(selfTransform, origin + Vector3.up * 0.45f - right * 0.22f, forward, rayLength, allowed);

            return Mathf.Max(0f, allowed);
        }

        private static float ClampRayAgainstSolidWalls(
            Transform selfTransform,
            Vector3 rayOrigin,
            Vector3 direction,
            float rayLength,
            float currentAllowed)
        {
            int hitCount = Physics.RaycastNonAlloc(
                rayOrigin,
                direction,
                TackleHitBuffer,
                rayLength,
                AnkleBiterWallLayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = TackleHitBuffer[i];
                Collider col = hit.collider;
                if (col == null || (selfTransform != null && col.transform.IsChildOf(selfTransform)))
                {
                    continue;
                }

                float safeDist = Mathf.Max(0f, hit.distance - AnkleBiterWallClearance);
                if (safeDist < currentAllowed)
                {
                    currentAllowed = safeDist;
                }
            }

            return currentAllowed;
        }

        private static void PlayGuardedLocalSfx(Vector3 worldPos, int prefabHash)
        {
            if (ZNetScene.instance == null || prefabHash == 0)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null || prefab.GetComponent<ZNetView>() != null)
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

            UnityEngine.Object.Destroy(instance, AnkleBiterSfxLifetimeSeconds);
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
