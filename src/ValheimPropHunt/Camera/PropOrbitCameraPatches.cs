using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Camera
{
    public static class PropOrbitCameraPatches
    {
        private const float DefaultOrbitDistance = 3.5f;
        private const float MinOrbitDistance = 1.5f;
        private const float MaxOrbitDistance = 7.0f;
        private const float MinOrbitPitch = -35f;
        private const float MaxOrbitPitch = 75f;
        private const float MouseSensitivity = 2.5f;
        private const float StickYawSpeed = 150f;
        private const float StickPitchSpeed = 120f;
        private const float StickDeadzone = 0.10f;
        private const float RotationStepDegrees = 15f;
        private const float SmoothRotationSpeed = 90f;
        private const float YawZdoSyncIntervalSec = 0.075f;
        private const float LockedMoveToastCooldownSec = 2.0f;
        private const float CameraGroundClearance = 0.35f;
        private const int CharacterLayerBit = 1 << 9;
        private const int StepAssistMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);
        private const float SpectatorNormalSpeed = 9f;
        private const float SpectatorBoostSpeed = 18f;
        private const float SpectatorArenaRadius = 90f;
        private const float SpectatorFollowDistance = 3.8f;

        private const float WedgeStuckDurationSeconds = 2.5f;
        private const float WedgeMaxDisplacementMeters = 0.25f;
        private const float WedgeUnstuckCooldownSeconds = 15.0f;
        private const float WedgeSeekerSafeDistanceSq = 5.0f * 5.0f;
        private const float WedgeProbeDistanceMeters = 0.85f;
        private const float WedgeFallbackHopY = 0.8f;

        private static readonly Vector3[] WedgeProbeOffsets =
        {
            new Vector3(0f, WedgeProbeDistanceMeters, 0f),
            new Vector3(WedgeProbeDistanceMeters, 0.25f, 0f),
            new Vector3(-WedgeProbeDistanceMeters, 0.25f, 0f),
            new Vector3(0f, 0.25f, WedgeProbeDistanceMeters),
            new Vector3(0f, 0.25f, -WedgeProbeDistanceMeters),
            new Vector3(WedgeProbeDistanceMeters, WedgeProbeDistanceMeters, 0f),
            new Vector3(-WedgeProbeDistanceMeters, WedgeProbeDistanceMeters, 0f),
            new Vector3(0f, WedgeProbeDistanceMeters, WedgeProbeDistanceMeters),
            new Vector3(0f, WedgeProbeDistanceMeters, -WedgeProbeDistanceMeters)
        };

        private static float _wedgeTrackStartTime = -1f;
        private static Vector3 _wedgeTrackAnchorPos;
        private static float _nextWedgeUnstuckTime;

        private static bool _orbitInitialized;
        private static float _orbitYaw;
        private static float _orbitPitch = 18f;
        private static float _orbitDistance = DefaultOrbitDistance;
        private static float _currentOrbitDistance = DefaultOrbitDistance;

        private static float _localLockedYaw;
        private static bool _hasLocalLockedYaw;
        private static bool _hasPendingYawSync;
        private static float _nextYawZdoSyncTime;
        private static bool _bodyLockApplied;
        private static float _nextLockedMoveToastTime;

        private static bool _spectatorInitialized;
        private static Vector3 _spectatorAnchor;
        private static Vector3 _spectatorPosition;
        private static float _spectatorYaw;
        private static float _spectatorPitch = 15f;
        private static Player _spectatorFollowTarget;
        private static Player _cachedSpectateTarget;
        private static PlayerRole _cachedSpectateRole = PlayerRole.None;
        private static readonly List<Player> SpectateCandidates = new List<Player>();

        private static int _lastControlFrame = -1;

        public static string CurrentSpectateTargetLabel { get; private set; } = "Free-Fly";

        public static void ApplyBodyLockConstraints(Player player, bool locked)
        {
            if (!locked && !_bodyLockApplied)
            {
                return;
            }

            if (player == null || player.m_body == null)
            {
                if (!locked)
                {
                    _bodyLockApplied = false;
                }
                return;
            }

            RigidbodyConstraints target = locked
                ? (RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation)
                : RigidbodyConstraints.FreezeRotation;

            if (player.m_body.constraints != target)
            {
                player.m_body.constraints = target;
            }

            _bodyLockApplied = locked;
        }

        public static void ForceUnlockPositionForPull(Player target)
        {
            if (target == null)
            {
                return;
            }

            PropHuntState.SetPositionLocked(target, false);
            if (target.m_body != null && target.m_body.constraints != RigidbodyConstraints.FreezeRotation)
            {
                target.m_body.constraints = RigidbodyConstraints.FreezeRotation;
            }

            if (target == Player.m_localPlayer)
            {
                _bodyLockApplied = false;
            }
        }

        public static void SyncLocalLockedYaw(float yaw)
        {
            _localLockedYaw = Mathf.Repeat(yaw, 360f);
            _hasLocalLockedYaw = true;
            _hasPendingYawSync = false;
        }

        public static void ReleaseAllBodyLocks()
        {
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player p = allPlayers[i];
                    if (p != null && p.m_body != null && p.m_body.constraints != RigidbodyConstraints.FreezeRotation)
                    {
                        p.m_body.constraints = RigidbodyConstraints.FreezeRotation;
                    }
                }
            }

            _bodyLockApplied = false;
        }

        public static void ResetOrbit()
        {
            if (!_orbitInitialized && !_spectatorInitialized && !_bodyLockApplied && !_hasLocalLockedYaw)
            {
                return;
            }

            _orbitInitialized = false;
            _orbitPitch = 18f;
            _orbitDistance = DefaultOrbitDistance;
            _currentOrbitDistance = DefaultOrbitDistance;
            _spectatorInitialized = false;
            _spectatorFollowTarget = null;
            _cachedSpectateTarget = null;
            _cachedSpectateRole = PlayerRole.None;
            CurrentSpectateTargetLabel = "Free-Fly";
            _hasLocalLockedYaw = false;
            _hasPendingYawSync = false;
            _nextYawZdoSyncTime = 0f;
            _wedgeTrackStartTime = -1f;
            _nextWedgeUnstuckTime = 0f;

            if (Player.m_localPlayer != null)
            {
                ApplyBodyLockConstraints(Player.m_localPlayer, false);
            }
            else
            {
                _bodyLockApplied = false;
            }
        }

        public static void UpdateLocalPropControls()
        {
            if (Time.frameCount == _lastControlFrame)
            {
                return;
            }
            _lastControlFrame = Time.frameCount;

            Player local = Player.m_localPlayer;
            if (local == null || !PropHuntState.IsInMatch)
            {
                ResetOrbit();
                return;
            }

            if (!PropHuntState.IsLocalDisguised || PropHuntState.GetRole(local) != PlayerRole.Hider)
            {
                ApplyBodyLockConstraints(local, false);
                _hasLocalLockedYaw = false;
                _hasPendingYawSync = false;
                _wedgeTrackStartTime = -1f;
                return;
            }

            if (PropHuntState.IsPlayerPetrified(local))
            {
                _wedgeTrackStartTime = -1f;
                if (!PropHuntState.IsPositionLocked(local))
                {
                    PropHuntState.SetPositionLocked(local, true);
                }

                ApplyBodyLockConstraints(local, true);
                if (local.m_body != null && !local.m_body.isKinematic)
                {
                    Vector3 vel = local.m_body.linearVelocity;
                    local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                }

                if (!IsUiBlockingInput() &&
                    Time.unscaledTime >= _nextLockedMoveToastTime &&
                    (IsAnyMovementInputHeld() ||
                     Input.GetKeyDown(PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F)))
                {
                    _nextLockedMoveToastTime = Time.unscaledTime + LockedMoveToastCooldownSec;
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        "Petrified! Wait for an alive Hider to stand near you for 2s!",
                        0,
                        null,
                        false);
                }

                return;
            }

            if (PropHuntState.IsPositionLocked(local) && !local.IsOnGround())
            {
                PropHuntState.SetPositionLocked(local, false);
                ApplyBodyLockConstraints(local, false);
            }

            if (IsUiBlockingInput())
            {
                if (_hasPendingYawSync && _hasLocalLockedYaw)
                {
                    PropHuntState.SetLockedYaw(local, _localLockedYaw);
                    _hasPendingYawSync = false;
                }
                return;
            }

            KeyCode rotLeftKey = PropHuntConfig.RotateLeftKey != null ? PropHuntConfig.RotateLeftKey.Value : KeyCode.Q;
            KeyCode rotRightKey = PropHuntConfig.RotateRightKey != null ? PropHuntConfig.RotateRightKey.Value : KeyCode.E;
            KeyCode lockPosKey = PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F;

            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float yaw = _hasLocalLockedYaw ? _localLockedYaw : PropHuntState.GetLockedYaw(local);
            bool smoothRotating = false;
            bool discreteRotated = false;

            if (shiftHeld)
            {
                if (Input.GetKey(rotLeftKey))
                {
                    yaw -= SmoothRotationSpeed * Time.deltaTime;
                    smoothRotating = true;
                }
                if (Input.GetKey(rotRightKey))
                {
                    yaw += SmoothRotationSpeed * Time.deltaTime;
                    smoothRotating = true;
                }
            }
            else
            {
                if (Input.GetKeyDown(rotLeftKey))
                {
                    yaw -= RotationStepDegrees;
                    discreteRotated = true;
                }
                if (Input.GetKeyDown(rotRightKey))
                {
                    yaw += RotationStepDegrees;
                    discreteRotated = true;
                }
            }

            if (discreteRotated)
            {
                _localLockedYaw = Mathf.Repeat(yaw, 360f);
                _hasLocalLockedYaw = true;
                _hasPendingYawSync = false;
                _nextYawZdoSyncTime = Time.unscaledTime + YawZdoSyncIntervalSec;
                PropHuntState.SetLockedYaw(local, _localLockedYaw);
                local.transform.rotation = Quaternion.Euler(0f, _localLockedYaw, 0f);
            }
            else if (smoothRotating)
            {
                _localLockedYaw = Mathf.Repeat(yaw, 360f);
                _hasLocalLockedYaw = true;
                local.transform.rotation = Quaternion.Euler(0f, _localLockedYaw, 0f);

                if (Time.unscaledTime >= _nextYawZdoSyncTime)
                {
                    PropHuntState.SetLockedYaw(local, _localLockedYaw);
                    _nextYawZdoSyncTime = Time.unscaledTime + YawZdoSyncIntervalSec;
                    _hasPendingYawSync = false;
                }
                else
                {
                    _hasPendingYawSync = true;
                }
            }
            else if (_hasPendingYawSync)
            {
                PropHuntState.SetLockedYaw(local, _localLockedYaw);
                _hasPendingYawSync = false;
            }

            if (Input.GetKeyDown(lockPosKey))
            {
                bool nextLocked = !PropHuntState.IsPositionLocked(local);
                if (nextLocked && !local.IsOnGround())
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        "Must be on the ground to lock position",
                        0,
                        null,
                        false);
                }
                else
                {
                    PropHuntState.SetPositionLocked(local, nextLocked);
                    ApplyBodyLockConstraints(local, nextLocked);

                    if (nextLocked && local.m_body != null && !local.m_body.isKinematic)
                    {
                        Vector3 vel = local.m_body.linearVelocity;
                        local.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                    }

                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        nextLocked ? "Position Locked" : "Position Unlocked",
                        0,
                        null,
                        false);
                }
            }
            else if (PropHuntState.IsPositionLocked(local) &&
                     Time.unscaledTime >= _nextLockedMoveToastTime &&
                     IsAnyMovementInputHeld())
            {
                _nextLockedMoveToastTime = Time.unscaledTime + LockedMoveToastCooldownSec;
                string toast = lockPosKey == KeyCode.F
                    ? "Position Locked — press [F] to unlock and move!"
                    : $"Position Locked — press [{lockPosKey}] to unlock and move!";
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    toast,
                    0,
                    null,
                    false);
            }

            if (!PropHuntState.IsPositionLocked(local))
            {
                TryAssistStairStepUp(local);
                TryAirborneWedgeUnstuck(local);
            }
            else
            {
                _wedgeTrackStartTime = -1f;
            }
        }

        private static void TryAirborneWedgeUnstuck(Player local)
        {
            if (local == null ||
                !PropHuntState.IsRoundActive ||
                !PropHuntState.IsAlive(local) ||
                local.IsDead() ||
                PropHuntState.IsPositionLocked(local) ||
                PropHuntState.IsPlayerPetrified(local) ||
                local.IsOnGround())
            {
                _wedgeTrackStartTime = -1f;
                return;
            }

            if (GetMovementInputMagnitude(local) <= 0.2f)
            {
                _wedgeTrackStartTime = -1f;
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextWedgeUnstuckTime)
            {
                _wedgeTrackStartTime = -1f;
                return;
            }

            Vector3 currentPos = local.transform.position;
            if (_wedgeTrackStartTime < 0f)
            {
                _wedgeTrackStartTime = now;
                _wedgeTrackAnchorPos = currentPos;
                return;
            }

            if (Vector3.Distance(currentPos, _wedgeTrackAnchorPos) >= WedgeMaxDisplacementMeters)
            {
                _wedgeTrackStartTime = now;
                _wedgeTrackAnchorPos = currentPos;
                return;
            }

            if (now - _wedgeTrackStartTime < WedgeStuckDurationSeconds)
            {
                return;
            }

            // Never allow unstuck nudge when an alive Seeker is within 5.0m (prevents combat escape abuse).
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player candidate = allPlayers[i];
                    if (candidate == null ||
                        candidate == local ||
                        PropHuntState.GetRole(candidate) != PlayerRole.Seeker ||
                        !PropHuntState.IsAlive(candidate) ||
                        candidate.IsDead())
                    {
                        continue;
                    }

                    if ((candidate.transform.position - currentPos).sqrMagnitude <= WedgeSeekerSafeDistanceSq)
                    {
                        _wedgeTrackStartTime = now;
                        _wedgeTrackAnchorPos = currentPos;
                        return;
                    }
                }
            }

            GameObject visualHolder = DisguiseVisualController.GetActiveVisualHolder(local);
            float scaleHint = PropHuntState.GetScaleHint(local);
            float radiusHint = PropColliderController.GetCurrentPropRadius(local);

            Vector3 destPos = currentPos;
            bool foundFit = false;
            for (int i = 0; i < WedgeProbeOffsets.Length; i++)
            {
                Vector3 probeBase = currentPos + WedgeProbeOffsets[i];
                if (PropColliderController.CanFitPropBoundsAt(
                        local,
                        probeBase,
                        visualHolder,
                        scaleHint,
                        out Vector3 safePos,
                        radiusHint))
                {
                    destPos = safePos;
                    foundFit = true;
                    break;
                }
            }

            if (!foundFit)
            {
                Vector3 hiderSpawn = PropHuntState.HiderSpawnPos;
                if (hiderSpawn.sqrMagnitude > 1f &&
                    Vector3.Distance(currentPos, hiderSpawn) < 120f &&
                    PropColliderController.CanFitPropBoundsAt(
                        local,
                        hiderSpawn + Vector3.up * 0.25f,
                        visualHolder,
                        scaleHint,
                        out Vector3 spawnSafePos,
                        radiusHint))
                {
                    destPos = spawnSafePos;
                }
                else
                {
                    destPos = currentPos + Vector3.up * WedgeFallbackHopY;
                }
            }

            local.transform.position = destPos;
            local.m_maxAirAltitude = destPos.y;
            if (local.m_body != null && !local.m_body.isKinematic)
            {
                local.m_body.linearVelocity = Vector3.zero;
            }

            _nextWedgeUnstuckTime = now + WedgeUnstuckCooldownSeconds;
            _wedgeTrackStartTime = -1f;

            local.Message(
                MessageHud.MessageType.TopLeft,
                "Unstuck nudge applied!",
                0,
                null,
                false);
        }

        private static float GetMovementInputMagnitude(Player local)
        {
            float moveMag = local != null ? local.GetMoveDir().magnitude : 0f;
            if (moveMag > 0.2f)
            {
                return moveMag;
            }

            float x = 0f;
            float z = 0f;
            if (IsMoveRightHeld()) x += 1f;
            if (IsMoveLeftHeld()) x -= 1f;
            if (IsMoveForwardHeld()) z += 1f;
            if (IsMoveBackwardHeld()) z -= 1f;

            float keyMag = Mathf.Sqrt(x * x + z * z);
            if (keyMag > 0.2f)
            {
                return keyMag;
            }

            float joyX = ZInput.GetJoyLeftStickX();
            float joyY = ZInput.GetJoyLeftStickY();
            return Mathf.Sqrt(joyX * joyX + joyY * joyY);
        }

        private static void TryAssistStairStepUp(Player local)
        {
            if (local == null || !local.IsOnGround() || local.m_body == null || local.m_body.isKinematic)
            {
                return;
            }

            Vector3 moveDir = local.GetMoveDir();
            if (moveDir.sqrMagnitude <= 0.1f)
            {
                return;
            }

            Vector3 horizMove = new Vector3(moveDir.x, 0f, moveDir.z);
            if (horizMove.sqrMagnitude <= 0.1f)
            {
                return;
            }

            Vector3 vel = local.m_body.linearVelocity;
            if (vel.x * vel.x + vel.z * vel.z >= 0.36f)
            {
                return;
            }

            float radius = PropColliderController.GetCurrentPropRadius(local);
            float castDist = radius + 0.18f;
            Vector3 forward = horizMove.normalized;
            Vector3 pos = local.transform.position;

            Vector3 lowOrigin = pos + Vector3.up * 0.12f;
            Vector3 highOrigin = pos + Vector3.up * 0.42f;

            if (Physics.Raycast(lowOrigin, forward, out RaycastHit lowHit, castDist, StepAssistMask, QueryTriggerInteraction.Ignore) &&
                lowHit.collider != null &&
                !lowHit.collider.transform.IsChildOf(local.transform) &&
                !Physics.Raycast(highOrigin, forward, castDist + 0.04f, StepAssistMask, QueryTriggerInteraction.Ignore))
            {
                float stepY = Mathf.Min(0.16f, 2.4f * Time.deltaTime);
                float stepForward = Mathf.Min(0.05f, 0.9f * Time.deltaTime);
                local.transform.position = pos + Vector3.up * stepY + forward * stepForward;
                if (vel.y < 0f)
                {
                    local.m_body.linearVelocity = new Vector3(vel.x, 0f, vel.z);
                }
            }
        }

        private static bool IsMoveForwardHeld() =>
            Input.GetKey(KeyCode.W) || ZInput.GetButton("Forward");

        private static bool IsMoveBackwardHeld() =>
            Input.GetKey(KeyCode.S) || ZInput.GetButton("Backward");

        private static bool IsMoveLeftHeld() =>
            Input.GetKey(KeyCode.A) || ZInput.GetButton("Left");

        private static bool IsMoveRightHeld() =>
            Input.GetKey(KeyCode.D) || ZInput.GetButton("Right");

        private static bool IsMoveUpHeld() =>
            Input.GetKey(KeyCode.Space) || ZInput.GetButton("Jump");

        private static bool IsMoveDownHeld() =>
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C) || ZInput.GetButton("Crouch");

        private static bool IsAnyMovementInputHeld()
        {
            if (IsMoveForwardHeld() ||
                IsMoveBackwardHeld() ||
                IsMoveLeftHeld() ||
                IsMoveRightHeld() ||
                IsMoveUpHeld())
            {
                return true;
            }

            float joyX = ZInput.GetJoyLeftStickX();
            float joyY = ZInput.GetJoyLeftStickY();
            return Mathf.Abs(joyX) > StickDeadzone || Mathf.Abs(joyY) > StickDeadzone;
        }

        private static bool IsAnySpectatorMoveInputHeld()
        {
            return IsAnyMovementInputHeld() || IsMoveDownHeld();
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

        private static void ReadOrbitLookInput(float dt, ref float yaw, ref float pitch)
        {
            if (IsUiBlockingInput())
            {
                return;
            }

            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            yaw += mouseX * MouseSensitivity;
            pitch -= mouseY * MouseSensitivity;

            // Valheim 1.0.14+ parameterless right stick axes
            float stickX = ZInput.GetJoyRightStickX();
            float stickY = ZInput.GetJoyRightStickY();

            if (Mathf.Abs(stickX) > StickDeadzone)
            {
                yaw += stickX * StickYawSpeed * dt;
            }
            if (Mathf.Abs(stickY) > StickDeadzone)
            {
                pitch -= stickY * StickPitchSpeed * dt;
            }

            yaw = Mathf.Repeat(yaw, 360f);
            pitch = Mathf.Clamp(pitch, MinOrbitPitch, MaxOrbitPitch);
        }

        private static float GetSkyArenaFloorBase(Player player)
        {
            if (PropHuntState.ArenaOrigin.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                return PropHuntState.ArenaOrigin.y;
            }

            if (PropHuntConfig.ArenaAltitudeY != null && PropHuntConfig.ArenaAltitudeY.Value >= PropHuntState.SkyArenaMinAltitudeY)
            {
                return PropHuntConfig.ArenaAltitudeY.Value;
            }

            return player.transform.position.y;
        }

        private static Vector3 ClampCameraFloor(Vector3 camPos, Vector3 pivot, Player player, int collisionMask)
        {
            if (player.transform.position.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                float skyBase = GetSkyArenaFloorBase(player);
                if (camPos.y < skyBase + CameraGroundClearance)
                {
                    camPos.y = skyBase + CameraGroundClearance;
                }

                Vector3 rayStart = new Vector3(camPos.x, Mathf.Max(camPos.y, pivot.y) + 0.5f, camPos.z);
                if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit floorHit, 6.0f, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    if (floorHit.point.y <= pivot.y + 0.25f && camPos.y < floorHit.point.y + CameraGroundClearance)
                    {
                        camPos.y = floorHit.point.y + CameraGroundClearance;
                    }
                }
            }
            else if (ZoneSystem.instance != null)
            {
                float groundY = ZoneSystem.instance.GetGroundHeight(camPos);
                if (camPos.y < groundY + CameraGroundClearance)
                {
                    camPos.y = groundY + CameraGroundClearance;
                }
            }

            return camPos;
        }

        private static void UpdateDisguisedOrbitCamera(GameCamera cam, Player player, float dt)
        {
            _spectatorInitialized = false;

            if (!_orbitInitialized)
            {
                Vector3 currentAngles = cam.transform.eulerAngles;
                _orbitYaw = currentAngles.y;
                _orbitPitch = Mathf.Clamp(currentAngles.x > 180f ? currentAngles.x - 360f : currentAngles.x, MinOrbitPitch, MaxOrbitPitch);
                _orbitDistance = Mathf.Clamp(cam.m_distance > 0.1f ? cam.m_distance : DefaultOrbitDistance, MinOrbitDistance, MaxOrbitDistance);
                _currentOrbitDistance = _orbitDistance;
                _orbitInitialized = true;
            }

            ReadOrbitLookInput(dt, ref _orbitYaw, ref _orbitPitch);

            if (!IsUiBlockingInput())
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    _orbitDistance = Mathf.Clamp(_orbitDistance - scroll * 3.0f, MinOrbitDistance, MaxOrbitDistance);
                }
            }

            float propHeight = PropColliderController.GetCurrentPropHeight(player);
            float pivotOffsetY = Mathf.Clamp(propHeight * 0.65f + 0.32f, 0.68f, 1.55f);
            Vector3 desiredPivot = player.transform.position + Vector3.up * pivotOffsetY;

            int mask = cam.m_blockCameraMask.value != 0
                ? (cam.m_blockCameraMask.value & ~CharacterLayerBit)
                : ((1 << 0) | (1 << 10) | (1 << 11) | (1 << 12) | (1 << 15) | (1 << 20));

            Vector3 pivot = desiredPivot;
            Vector3 upStart = player.transform.position + Vector3.up * 0.25f;
            Vector3 upDelta = desiredPivot - upStart;
            float upDist = upDelta.magnitude;
            if (upDist > 0.01f &&
                Physics.SphereCast(upStart, 0.15f, upDelta / upDist, out RaycastHit upHit, upDist, mask, QueryTriggerInteraction.Ignore))
            {
                pivot.y = Mathf.Max(player.transform.position.y + 0.28f, upHit.point.y - 0.16f);
            }

            Quaternion orbitRot = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
            player.m_lookYaw = Quaternion.Euler(0f, _orbitYaw, 0f);
            player.m_lookPitch = _orbitPitch;
            player.UpdateEyeRotation();
            player.m_lookDir = orbitRot * Vector3.forward;

            Vector3 desiredOffset = orbitRot * (Vector3.back * _orbitDistance);
            float targetDist = _orbitDistance;
            bool hitWall = false;

            if (desiredOffset.sqrMagnitude > 1e-4f &&
                Physics.SphereCast(pivot, 0.20f, desiredOffset.normalized, out RaycastHit hit, _orbitDistance, mask, QueryTriggerInteraction.Ignore))
            {
                targetDist = Mathf.Clamp(hit.distance - 0.16f, 0.05f, _orbitDistance);
                hitWall = true;
            }

            if (hitWall && targetDist < _currentOrbitDistance)
            {
                _currentOrbitDistance = targetDist;
            }
            else
            {
                _currentOrbitDistance = Mathf.Lerp(_currentOrbitDistance, targetDist, Mathf.Clamp01(10f * Time.deltaTime));
            }

            Vector3 desiredPos = pivot + (desiredOffset.sqrMagnitude > 1e-4f
                ? desiredOffset.normalized * _currentOrbitDistance
                : Vector3.zero);

            desiredPos = ClampCameraFloor(desiredPos, pivot, player, mask);

            cam.transform.position = desiredPos;
            cam.transform.LookAt(pivot);
        }

        private static void UpdateSpectateTargetLabel(Player target, PlayerRole role)
        {
            if (target == null)
            {
                if (_cachedSpectateTarget != null || _cachedSpectateRole != PlayerRole.None)
                {
                    _cachedSpectateTarget = null;
                    _cachedSpectateRole = PlayerRole.None;
                    CurrentSpectateTargetLabel = "Free-Fly";
                }
                return;
            }

            if (!ReferenceEquals(_cachedSpectateTarget, target) || _cachedSpectateRole != role)
            {
                _cachedSpectateTarget = target;
                _cachedSpectateRole = role;
                CurrentSpectateTargetLabel = $"{target.GetPlayerName()} ({PropHuntState.RoleToString(role)})";
            }
        }

        private static void CycleSpectateTarget(Player localSpectator, int direction)
        {
            SpectateCandidates.Clear();
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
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
                        SpectateCandidates.Add(candidate);
                    }
                }
            }

            if (SpectateCandidates.Count == 0)
            {
                _spectatorFollowTarget = null;
                UpdateSpectateTargetLabel(null, PlayerRole.None);
                return;
            }

            int currentIndex = -1;
            if (_spectatorFollowTarget != null)
            {
                for (int i = 0; i < SpectateCandidates.Count; i++)
                {
                    if (SpectateCandidates[i] == _spectatorFollowTarget)
                    {
                        currentIndex = i;
                        break;
                    }
                }
            }

            int nextIndex;
            if (currentIndex < 0)
            {
                nextIndex = direction >= 0 ? 0 : SpectateCandidates.Count - 1;
            }
            else
            {
                nextIndex = (currentIndex + direction + SpectateCandidates.Count) % SpectateCandidates.Count;
            }

            _spectatorFollowTarget = SpectateCandidates[nextIndex];
        }

        private static void UpdateSpectatorCamera(GameCamera cam, Player player, float dt)
        {
            _orbitInitialized = false;

            if (!_spectatorInitialized)
            {
                _spectatorAnchor = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                    ? PropHuntState.ArenaOrigin
                    : player.transform.position;
                _spectatorPosition = player.transform.position + Vector3.up * 2.5f;
                Vector3 angles = cam.transform.eulerAngles;
                _spectatorYaw = angles.y;
                _spectatorPitch = Mathf.Clamp(angles.x > 180f ? angles.x - 360f : angles.x, -80f, 80f);
                _spectatorFollowTarget = null;
                UpdateSpectateTargetLabel(null, PlayerRole.None);
                _spectatorInitialized = true;
            }

            Vector3 arenaCenter = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : _spectatorAnchor;

            // Keep the physical spectator body parked safely above the arena, decoupled from free-fly camera.
            Vector3 parkPos = arenaCenter + Vector3.up * 45f;
            player.transform.position = parkPos;
            player.m_maxAirAltitude = parkPos.y;
            if (player.m_body != null)
            {
                player.m_body.useGravity = false;
                player.m_body.linearVelocity = Vector3.zero;
            }

            ReadOrbitLookInput(dt, ref _spectatorYaw, ref _spectatorPitch);
            _spectatorPitch = Mathf.Clamp(_spectatorPitch, -80f, 80f);

            bool uiBlocked = IsUiBlockingInput();
            if (!uiBlocked)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    CycleSpectateTarget(player, 1);
                }
                else if (Input.GetMouseButtonDown(1))
                {
                    CycleSpectateTarget(player, -1);
                }

                if (IsAnySpectatorMoveInputHeld())
                {
                    if (_spectatorFollowTarget != null)
                    {
                        _spectatorPosition = cam.transform.position;
                        _spectatorFollowTarget = null;
                    }
                    UpdateSpectateTargetLabel(null, PlayerRole.None);
                }
            }

            PlayerRole targetRole = PlayerRole.None;
            if (_spectatorFollowTarget != null)
            {
                targetRole = PropHuntState.GetRole(_spectatorFollowTarget);
                if (!PropHuntState.IsAlive(_spectatorFollowTarget) ||
                    (targetRole != PlayerRole.Hider && targetRole != PlayerRole.Seeker))
                {
                    _spectatorFollowTarget = null;
                }
            }

            if (_spectatorFollowTarget != null)
            {
                float followPitch = Mathf.Clamp(_spectatorPitch, MinOrbitPitch, MaxOrbitPitch);
                float targetHeight = PropHuntState.IsDisguised(_spectatorFollowTarget)
                    ? PropColliderController.GetCurrentPropHeight(_spectatorFollowTarget)
                    : 1.5f;
                Vector3 pivot = _spectatorFollowTarget.transform.position + Vector3.up * Mathf.Max(0.45f, targetHeight * 0.65f);

                int mask = cam.m_blockCameraMask.value != 0
                    ? (cam.m_blockCameraMask.value & ~CharacterLayerBit)
                    : ((1 << 0) | (1 << 10) | (1 << 11) | (1 << 12) | (1 << 15) | (1 << 20));

                Quaternion orbitRot = Quaternion.Euler(followPitch, _spectatorYaw, 0f);
                Vector3 desiredOffset = orbitRot * (Vector3.back * SpectatorFollowDistance);
                Vector3 desiredPos = pivot + desiredOffset;

                if (desiredOffset.sqrMagnitude > 1e-4f &&
                    Physics.SphereCast(pivot, 0.20f, desiredOffset.normalized, out RaycastHit hit, SpectatorFollowDistance, mask, QueryTriggerInteraction.Ignore))
                {
                    float clippedDist = Mathf.Clamp(hit.distance - 0.16f, 0.05f, SpectatorFollowDistance);
                    desiredPos = pivot + desiredOffset.normalized * clippedDist;
                }

                desiredPos = ClampCameraFloor(desiredPos, pivot, _spectatorFollowTarget, mask);

                cam.transform.position = desiredPos;
                cam.transform.LookAt(pivot);
                _spectatorPosition = desiredPos;
                UpdateSpectateTargetLabel(_spectatorFollowTarget, targetRole);
                return;
            }

            UpdateSpectateTargetLabel(null, PlayerRole.None);
            Quaternion lookRot = Quaternion.Euler(_spectatorPitch, _spectatorYaw, 0f);

            if (!uiBlocked)
            {
                Vector3 move = Vector3.zero;
                if (IsMoveForwardHeld()) move += lookRot * Vector3.forward;
                if (IsMoveBackwardHeld()) move += lookRot * Vector3.back;
                if (IsMoveRightHeld()) move += lookRot * Vector3.right;
                if (IsMoveLeftHeld()) move += lookRot * Vector3.left;

                float joyX = ZInput.GetJoyLeftStickX();
                float joyY = ZInput.GetJoyLeftStickY();
                if (Mathf.Abs(joyX) > StickDeadzone) move += (lookRot * Vector3.right) * joyX;
                if (Mathf.Abs(joyY) > StickDeadzone) move += (lookRot * Vector3.forward) * (-joyY);

                if (IsMoveUpHeld()) move += Vector3.up;
                if (IsMoveDownHeld()) move += Vector3.down;

                if (move.sqrMagnitude > 1e-4f)
                {
                    float speed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || ZInput.GetButton("Run"))
                        ? SpectatorBoostSpeed
                        : SpectatorNormalSpeed;
                    _spectatorPosition += move.normalized * (speed * dt);
                }
            }

            Vector2 horizOffset = new Vector2(_spectatorPosition.x - arenaCenter.x, _spectatorPosition.z - arenaCenter.z);
            if (horizOffset.magnitude > SpectatorArenaRadius)
            {
                horizOffset = horizOffset.normalized * SpectatorArenaRadius;
                _spectatorPosition.x = arenaCenter.x + horizOffset.x;
                _spectatorPosition.z = arenaCenter.z + horizOffset.y;
            }

            if (arenaCenter.y >= PropHuntState.SkyArenaMinAltitudeY)
            {
                float skyBase = GetSkyArenaFloorBase(player);
                _spectatorPosition.y = Mathf.Clamp(_spectatorPosition.y, skyBase + 0.5f, skyBase + 60f);
            }
            else if (ZoneSystem.instance != null)
            {
                float groundY = ZoneSystem.instance.GetGroundHeight(_spectatorPosition);
                if (_spectatorPosition.y < groundY + 0.5f)
                {
                    _spectatorPosition.y = groundY + 0.5f;
                }
            }

            cam.transform.position = _spectatorPosition;
            cam.transform.rotation = lookRot;
        }

        [HarmonyPatch(typeof(Character), nameof(Character.UpdateRotation), new[] { typeof(float), typeof(float), typeof(bool) })]
        private static class UpdateRotationPatch
        {
            private static bool Prefix(Character __instance)
            {
                if (__instance is Player player && PropHuntState.IsDisguised(player))
                {
                    float lockedYaw = (player == Player.m_localPlayer && _hasLocalLockedYaw)
                        ? _localLockedYaw
                        : PropHuntState.GetLockedYaw(player);
                    __instance.transform.rotation = Quaternion.Euler(0f, lockedYaw, 0f);
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.FaceLookDirection), new Type[0])]
        private static class FaceLookDirectionPatch
        {
            private static bool Prefix(Player __instance)
            {
                if (__instance != null && PropHuntState.IsDisguised(__instance))
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.ApplyPushback), new[] { typeof(Vector3), typeof(float) })]
        private static class ApplyPushbackPatch
        {
            private static bool Prefix(Character __instance)
            {
                if (__instance is Player p &&
                    PropHuntState.IsDisguised(p) &&
                    PropHuntState.IsPositionLocked(p))
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(
            typeof(Player),
            nameof(Player.SetControls),
            new[]
            {
                typeof(Vector3),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool),
                typeof(bool)
            })]
        private static class SetControlsPatch
        {
            private static void Prefix(
                Player __instance,
                ref Vector3 movedir,
                ref bool attack,
                ref bool attackHold,
                ref bool secondaryAttack,
                ref bool secondaryAttackHold,
                ref bool block,
                ref bool blockHold,
                ref bool jump,
                ref bool crouch,
                ref bool run,
                ref bool autoRun,
                ref bool dodge)
            {
                if (__instance == null || !PropHuntState.IsInMatch)
                {
                    return;
                }

                Player player = __instance;
                PlayerRole role = PropHuntState.GetRole(player);

                if (role == PlayerRole.Spectator ||
                    (role == PlayerRole.Seeker && PropHuntState.CurrentPhase == PropHuntPhase.PreHide))
                {
                    movedir = Vector3.zero;
                    attack = false;
                    attackHold = false;
                    secondaryAttack = false;
                    secondaryAttackHold = false;
                    block = false;
                    blockHold = false;
                    jump = false;
                    crouch = false;
                    run = false;
                    autoRun = false;
                    dodge = false;
                    player.m_autoRun = false;

                    if (role == PlayerRole.Seeker && player.m_body != null && !player.m_body.isKinematic)
                    {
                        Vector3 vel = player.m_body.linearVelocity;
                        player.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                    }

                    return;
                }

                if (role == PlayerRole.Hider)
                {
                    attack = false;
                    attackHold = false;
                    secondaryAttack = false;
                    secondaryAttackHold = false;
                    block = false;
                    blockHold = false;
                    dodge = false;

                    if (PropHuntState.IsPlayerPetrified(player))
                    {
                        movedir = Vector3.zero;
                        jump = false;
                        crouch = false;
                        run = false;
                        autoRun = false;
                        player.m_autoRun = false;
                        ApplyBodyLockConstraints(player, true);

                        if (player.m_body != null && !player.m_body.isKinematic)
                        {
                            Vector3 vel = player.m_body.linearVelocity;
                            player.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                        }

                        return;
                    }

                    if (!PropHuntConfig.EffectiveAllowHiderJump)
                    {
                        jump = false;
                    }

                    if (!PropHuntConfig.EffectiveAllowHiderSprint)
                    {
                        run = false;
                        autoRun = false;
                        player.m_autoRun = false;
                    }

                    if (PropHuntState.IsDisguised(player))
                    {
                        crouch = false;

                        if (PropHuntState.IsPositionLocked(player))
                        {
                            if (!player.IsOnGround())
                            {
                                PropHuntState.SetPositionLocked(player, false);
                                ApplyBodyLockConstraints(player, false);
                            }
                            else
                            {
                                movedir = Vector3.zero;
                                jump = false;
                                run = false;
                                autoRun = false;
                                player.m_autoRun = false;
                                ApplyBodyLockConstraints(player, true);

                                if (player.m_body != null && !player.m_body.isKinematic)
                                {
                                    Vector3 vel = player.m_body.linearVelocity;
                                    player.m_body.linearVelocity = new Vector3(0f, vel.y, 0f);
                                }
                            }
                        }
                        else
                        {
                            ApplyBodyLockConstraints(player, false);
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Interact), new[] { typeof(GameObject), typeof(bool), typeof(bool) })]
        private static class InteractPatch
        {
            private static bool Prefix(Player __instance, GameObject go)
            {
                if (__instance == null || !PropHuntState.IsParticipant(__instance))
                {
                    return true;
                }

                PlayerRole role = PropHuntState.GetRole(__instance);
                if (role == PlayerRole.Spectator)
                {
                    return false;
                }

                if (role == PlayerRole.Seeker && PropHuntState.CurrentPhase == PropHuntPhase.PreHide)
                {
                    return false;
                }

                // Allow doors AND the Dvergr Ward Bell BEFORE blocking disguised Hiders or active-hunt participants.
                if (go != null &&
                    (go.GetComponentInParent<Door>() != null ||
                     go.GetComponentInParent<ValheimPropHunt.Arena.SkyArenaManager.DvergrWardBellInteractable>() != null))
                {
                    return true;
                }

                if (role == PlayerRole.Hider && PropHuntState.IsDisguised(__instance))
                {
                    return false;
                }

                return false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.StartEmote), new[] { typeof(string), typeof(bool) })]
        private static class StartEmotePatch
        {
            private static bool Prefix(Player __instance, ref bool __result)
            {
                if (__instance != null && PropHuntState.IsParticipant(__instance))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.StartGuardianPower), new Type[0])]
        private static class StartGuardianPowerPatch
        {
            private static bool Prefix(Player __instance, ref bool __result)
            {
                if (__instance != null && PropHuntState.IsParticipant(__instance))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.ActivateGuardianPower), new Type[0])]
        private static class ActivateGuardianPowerPatch
        {
            private static bool Prefix(Player __instance, ref bool __result)
            {
                if (__instance != null && PropHuntState.IsParticipant(__instance))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.AutoPickup), new[] { typeof(float) })]
        private static class AutoPickupPatch
        {
            private static bool Prefix(Player __instance)
            {
                if (__instance != null && PropHuntState.IsParticipant(__instance))
                {
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.ConsumeItem), new[] { typeof(Inventory), typeof(ItemDrop.ItemData), typeof(bool) })]
        private static class ConsumeItemPatch
        {
            private static bool Prefix(Humanoid __instance, ref bool __result)
            {
                if (__instance is Player p && PropHuntState.IsParticipant(p))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.DropItem), new[] { typeof(Inventory), typeof(ItemDrop.ItemData), typeof(int) })]
        private static class DropItemPatch
        {
            private static bool Prefix(Humanoid __instance, ref bool __result)
            {
                if (__instance is Player p && PropHuntState.IsParticipant(p))
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateCamera), new[] { typeof(float) })]
        private static class UpdateCameraPatch
        {
            private static void Postfix(GameCamera __instance, float dt)
            {
                if (__instance == null)
                {
                    return;
                }

                Player local = Player.m_localPlayer;
                if (local == null || !PropHuntState.IsInMatch)
                {
                    ResetOrbit();
                    return;
                }

                if (PropHuntState.CurrentPhase == PropHuntPhase.PreHide && PropHuntState.IsLocalSeeker)
                {
                    __instance.transform.position =
                        (PropHuntState.ArenaOrigin.sqrMagnitude > 1f ? PropHuntState.ArenaOrigin : local.transform.position) +
                        Vector3.up * 600f;
                    __instance.transform.rotation = Quaternion.LookRotation(Vector3.up);
                    return;
                }

                if (PropHuntState.IsLocalSpectator)
                {
                    UpdateSpectatorCamera(__instance, local, dt);
                    return;
                }

                if (PropHuntState.IsLocalDisguised && PropHuntState.GetRole(local) == PlayerRole.Hider)
                {
                    UpdateDisguisedOrbitCamera(__instance, local, dt);
                    return;
                }

                ResetOrbit();
            }
        }
    }
}
