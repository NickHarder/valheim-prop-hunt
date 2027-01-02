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
        private const float TackleLungeDurationSeconds = 0.12f;
        private const float TackleStepOverLift = 0.22f;
        private const float SawDustVfxLifetimeSeconds = 2.5f;
        private const float HuginDoubleTapWindowSeconds = 0.45f;
        private const float HuginBaitCooldownSeconds = 20.0f;
        private const float ForsakenVfxLifetimeSeconds = 4.0f;
        // Solid walls/terrain/pieces: Default (0), piece (10), terrain (11), Default_small (15), static_solid (20)
        private const int AnkleBiterWallLayerMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);

        private static readonly int HashVfxOdinDespawn = "vfx_odin_despawn".GetStableHashCode();
        private static readonly int HashVfxSawDust = "vfx_SawDust".GetStableHashCode();
        private static readonly int HashSfxBoarAttack = "sfx_boar_attack".GetStableHashCode();
        private static readonly int HashVfxGpEikthyr = "vfx_GP_Eikthyr".GetStableHashCode();
        private static readonly int HashVfxGpBonemass = "vfx_GP_Bonemass".GetStableHashCode();
        private static readonly int HashSfxGpActivation = "sfx_GP_Activation".GetStableHashCode();
        private static readonly RaycastHit[] TackleHitBuffer = new RaycastHit[16];

        private static readonly Dictionary<long, int> ServerDecoyUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, int> ServerSmokeUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> ServerLastDecoyTimeByPlayer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastSmokeTimeByPlayer = new Dictionary<long, float>();

        private static float _nextLocalDecoyTime;
        private static float _nextLocalSmokeTime;
        private static float _ankleBiterCooldownUntil;

        private static bool _tackleLungeActive;
        private static Vector3 _tackleLungeStart;
        private static Vector3 _tackleLungeEnd;
        private static float _tackleLungeElapsed;

        private static float _lastTauntTapTime = -10f;
        private static float _nextLocalHuginBaitTime;
        private static float _lastForsakenVfxTime = -10f;
        private static int _lastInputFrame = -1;

        public static event Action<ClutchAbilityType, int, Vector3, float, float> OnLocalClutchAbilityRequested;
        public static event Action<Vector3, Vector3> OnLocalAnkleBiterTackle;
        public static event Action OnLocalRequestHuginBait;
        public static event Action OnLocalRequestForsakenSurge;
        public static event Action OnLocalRequestMirageSwap;

        public static bool IsAnkleBiterActiveNow()
        {
            if (PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                return false;
            }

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

        public static float GetHuginBaitCooldownRemaining()
        {
            return Mathf.Max(0f, _nextLocalHuginBaitTime - Time.unscaledTime);
        }

        public static void ResetLocalRoundCharges()
        {
            PropHuntState.LocalDecoyCharges = Mathf.Max(0, PropHuntConfig.EffectiveDecoyChargesPerRound);
            PropHuntState.LocalSmokeCharges = Mathf.Max(0, PropHuntConfig.EffectiveSmokeChargesPerRound);
            _nextLocalDecoyTime = 0f;
            _nextLocalSmokeTime = 0f;
            _ankleBiterCooldownUntil = 0f;
            _tackleLungeActive = false;
            _tackleLungeElapsed = 0f;
            _lastTauntTapTime = -10f;
            _nextLocalHuginBaitTime = 0f;
            _lastForsakenVfxTime = -10f;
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
            _tackleLungeActive = false;
            _tackleLungeElapsed = 0f;
            _lastTauntTapTime = -10f;
            _nextLocalHuginBaitTime = 0f;
            _lastForsakenVfxTime = -10f;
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
            TickLocalInput();
        }

        public static void TickLocalInput()
        {
            if (Time.frameCount == _lastInputFrame)
            {
                return;
            }
            _lastInputFrame = Time.frameCount;

            Player local = Player.m_localPlayer;
            TickSmoothTackleLunge(local);

            if (local == null ||
                !PropHuntState.IsRoundActive ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                IsUiBlockingInput())
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(local);
            bool isPetrified = PropHuntState.IsPlayerPetrified(local);

            // Forsaken Surge [U]: single authoritative keypress handler for BOTH alive non-petrified Hiders and alive Seekers.
            if (PropHuntState.IsActiveHunt &&
                ((role == PlayerRole.Hider && !isPetrified) || role == PlayerRole.Seeker) &&
                PropHuntConfig.EffectiveForsakenSurgesEnabled &&
                PropHuntState.LocalForsakenCharge >= PropHuntState.ForsakenReadyThreshold &&
                PropHuntState.LocalForsakenActiveRemaining <= 0f)
            {
                KeyCode surgeKey = PropHuntConfig.ForsakenSurgeKey != null
                    ? PropHuntConfig.ForsakenSurgeKey.Value
                    : KeyCode.U;
                if (surgeKey != KeyCode.None && Input.GetKeyDown(surgeKey))
                {
                    OnLocalRequestForsakenSurge?.Invoke();
                    PlayLocalForsakenSurgeVfx(role);
                }
            }

            if (role != PlayerRole.Hider || isPetrified)
            {
                return;
            }

            bool isPractice = PropHuntState.CurrentMode == MatchMode.PracticeHider;
            float now = Time.unscaledTime;

            if (PropHuntState.CurrentMode == MatchMode.GuessWho)
            {
                KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null
                    ? PropHuntConfig.DisguiseKey.Value
                    : KeyCode.G;
                if (disguiseKey != KeyCode.None && Input.GetKeyDown(disguiseKey))
                {
                    if (PropHuntState.LocalGuessWhoSwapCooldownRemaining > 0.05f)
                    {
                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            $"Body-Swap recharging ({PropHuntState.LocalGuessWhoSwapCooldownRemaining:0.0}s)...",
                            0,
                            null,
                            false);
                    }
                    else if (!GuessWhoNpcController.TryGetLocalClosestSwapVillager(out _, out _))
                    {
                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            "No villager within 5.0m to Body-Swap!",
                            0,
                            null,
                            false);
                    }
                    else
                    {
                        GuessWhoNpcController.RequestLocalBodySwap();
                    }
                }

                if (Input.GetKeyDown(KeyCode.E) &&
                    GuessWhoNpcController.HasNearbyUncompletedTaskBeacon(local.transform.position))
                {
                    GuessWhoNpcController.RequestLocalTaskComplete();
                }
            }

            KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
            if (Input.GetKeyDown(tauntKey))
            {
                float tauntCooldown = PropHuntConfig.EffectiveTauntCooldownSeconds;
                if (TauntAudioManager.CooldownRemaining <= 0.05f ||
                    TauntAudioManager.CooldownRemaining >= Mathf.Max(0f, tauntCooldown - 0.25f))
                {
                    DisguiseVisualController.TriggerLocalTauntBounce(local);
                }

                if (PropHuntConfig.EffectiveOdinRavensEnabled &&
                    now - _lastTauntTapTime <= HuginDoubleTapWindowSeconds)
                {
                    _lastTauntTapTime = -10f;
                    if (now >= _nextLocalHuginBaitTime)
                    {
                        float huginCooldown = PropHuntBalanceConfig.Current.HuginBaitCooldownSec > 0f
                            ? PropHuntBalanceConfig.Current.HuginBaitCooldownSec
                            : HuginBaitCooldownSeconds;
                        _nextLocalHuginBaitTime = now + huginCooldown;
                        DisguiseVisualController.TriggerLocalTauntBounce(local);
                        OnLocalRequestHuginBait?.Invoke();
                    }
                    else
                    {
                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            $"Hugin Decoy Bait ready in {(_nextLocalHuginBaitTime - now):0.0}s",
                            0,
                            null,
                            false);
                    }
                }
                else
                {
                    _lastTauntTapTime = now;
                }
            }

            KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
            if (Input.GetKeyDown(decoyKey))
            {
                bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                if (altHeld && PropHuntConfig.EffectiveMirageDecoySwapEnabled)
                {
                    TryTriggerLocalMirageSwap(local);
                }
                else
                {
                    TryTriggerLocalDecoyDrop(local, isPractice, now);
                }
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

        public static void PlayLocalForsakenSurgeVfx(PlayerRole role)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastForsakenVfxTime < 0.5f)
            {
                return;
            }

            _lastForsakenVfxTime = now;
            Vector3 surgePos = local.transform.position;
            int surgeVfxHash = role == PlayerRole.Hider ? HashVfxGpEikthyr : HashVfxGpBonemass;
            SpawnGuardedVfxByHash(surgeVfxHash, surgePos, ForsakenVfxLifetimeSeconds);
            PlayGuardedLocalSfx(surgePos, HashSfxGpActivation, ForsakenVfxLifetimeSeconds);
        }

        private static void TickSmoothTackleLunge(Player local)
        {
            if (!_tackleLungeActive)
            {
                return;
            }

            if (local == null ||
                !PropHuntState.IsRoundActive ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                PropHuntState.IsPlayerPetrified(local))
            {
                _tackleLungeActive = false;
                return;
            }

            float lungeDuration = PropHuntBalanceConfig.Current.TackleLungeDurationSec >= 0.03f
                ? PropHuntBalanceConfig.Current.TackleLungeDurationSec
                : TackleLungeDurationSeconds;

            _tackleLungeElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_tackleLungeElapsed / lungeDuration);
            float eased = 1f - (1f - t) * (1f - t);
            Vector3 nextPos = Vector3.Lerp(_tackleLungeStart, _tackleLungeEnd, eased);
            nextPos.y = Mathf.Max(nextPos.y, local.transform.position.y);
            local.transform.position = nextPos;

            if (local.m_body != null && !local.m_body.isKinematic)
            {
                Vector3 vel = local.m_body.linearVelocity;
                local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
            }

            if (t >= 1f)
            {
                _tackleLungeActive = false;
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

        private static void TryTriggerLocalMirageSwap(Player local)
        {
            if (local == null)
            {
                return;
            }

            if (PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Mirage Swap unlocks when the hunt begins!",
                    0,
                    null,
                    false);
                return;
            }

            float cooldownRemaining = PropHuntState.LocalMirageSwapCooldownRemaining;
            if (cooldownRemaining > 0f)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Mirage Swap recharging: {cooldownRemaining:0.0}s",
                    0,
                    null,
                    false);
                return;
            }

            OnLocalRequestMirageSwap?.Invoke();
        }

        private static void TryTriggerLocalDecoyDrop(Player local, bool isPractice, float now)
        {
            if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Abilities unlock when the hunt begins!",
                    0,
                    null,
                    false);
                return;
            }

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
            if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide)
            {
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    "Abilities unlock when the hunt begins!",
                    0,
                    null,
                    false);
                return;
            }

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

            float dashDistance = PropHuntBalanceConfig.Current.TackleDashDistance > 0.5f
                ? PropHuntBalanceConfig.Current.TackleDashDistance
                : AnkleBiterDashDistance;
            float clampedDist = ComputeSafeDashDistance(local, origin, forward, dashDistance);
            Vector3 targetPos = origin + forward * clampedDist;

            _tackleLungeStart = origin;
            _tackleLungeEnd = targetPos;
            _tackleLungeElapsed = 0f;
            _tackleLungeActive = clampedDist > 0.05f;

            if (local.m_body != null && !local.m_body.isKinematic)
            {
                Vector3 vel = local.m_body.linearVelocity;
                local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
            }

            SpawnGuardedVfxByHash(HashVfxSawDust, origin + Vector3.up * 0.25f, SawDustVfxLifetimeSeconds);
            PlayGuardedLocalSfx(origin, HashSfxBoarAttack, AnkleBiterSfxLifetimeSeconds);
            _ankleBiterCooldownUntil = Time.time + Mathf.Max(0f, PropHuntConfig.EffectiveAnkleBiterCooldownSeconds);
            OnLocalAnkleBiterTackle?.Invoke(targetPos, forward);
        }

        private static float ComputeSafeDashDistance(Player local, Vector3 origin, Vector3 forward, float maxDist)
        {
            float radius = Mathf.Clamp(PropColliderController.GetCurrentPropRadius(local), 0.20f, 0.55f);
            float height = Mathf.Clamp(PropColliderController.GetCurrentPropHeight(local), radius * 2f, 1.80f);
            float bottomOffsetY = TackleStepOverLift + radius;
            float topOffsetY = Mathf.Max(bottomOffsetY + 0.05f, TackleStepOverLift + height - radius);

            Vector3 p0 = origin + Vector3.up * bottomOffsetY;
            Vector3 p1 = origin + Vector3.up * topOffsetY;
            float castLength = maxDist + AnkleBiterWallClearance;

            int hitCount = Physics.CapsuleCastNonAlloc(
                p0,
                p1,
                radius * 0.92f,
                forward,
                TackleHitBuffer,
                castLength,
                AnkleBiterWallLayerMask,
                QueryTriggerInteraction.Ignore);

            Transform selfTransform = local != null ? local.transform : null;
            float allowed = maxDist;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = TackleHitBuffer[i];
                Collider col = hit.collider;
                if (col == null || (selfTransform != null && col.transform.IsChildOf(selfTransform)))
                {
                    continue;
                }

                float safeDist = Mathf.Max(0f, hit.distance - AnkleBiterWallClearance);
                if (safeDist < allowed)
                {
                    allowed = safeDist;
                }
            }

            return Mathf.Max(0f, allowed);
        }

        private static void SpawnGuardedVfxByHash(int prefabHash, Vector3 worldPos, float lifetime)
        {
            if (ZNetScene.instance == null || prefabHash == 0)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab != null)
            {
                SpawnGuardedVfx(prefab, worldPos, lifetime);
            }
        }

        private static void PlayGuardedLocalSfx(Vector3 worldPos, int prefabHash, float lifetime = AnkleBiterSfxLifetimeSeconds)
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

            UnityEngine.Object.Destroy(instance, lifetime);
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
