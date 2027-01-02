using System;
using System.Collections.Generic;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.UI
{
    /// <summary>
    /// Zero-allocation 4 Hz 128x128 tactical minimap radar swapped onto
    /// <see cref="Minimap.m_mapImageSmall"/> during active Prop Hunt rounds.
    /// Enforces strict role privacy: Seekers NEVER see hidden Hiders—only
    /// friendly Seekers, public arena landmarks, Echo Recon pings, and Munin alerts.
    /// </summary>
    public static class PropHuntTacticalRadar
    {
        public const int RadarTextureSize = 128;
        public const float DefaultArenaRadiusMeters = 48f;
        public const float DefaultRadarHalfSpanMeters = 60f;

        private const float UpdateIntervalSec = 0.25f; // 4 Hz
        private const float RadarCenterCoord = 63.5f;
        private const float RadarUsableRadiusPx = 58f;
        private const float RadarOuterRadiusSq = 62.5f * 62.5f;
        private const int MaxFermenters = 8;
        private const int MaxPings = 16;

        private static readonly Color32 OuterCornerObsidianOakColor = new Color32(14, 10, 7, 252);
        private static readonly Color32 BezelColor = new Color32(166, 124, 55, 250);
        private static readonly Color32 BackgroundColor = new Color32(14, 20, 28, 228);
        private static readonly Color32 RangeRingColor = new Color32(30, 44, 58, 228);
        private static readonly Color32 CrosshairColor = new Color32(24, 34, 46, 228);
        private static readonly Color32 NorthTickColor = new Color32(236, 212, 134, 255);
        private static readonly Color32 ArenaBoundaryColor = new Color32(92, 136, 174, 230);
        private static readonly Color32 StormSafeCyanColor = new Color32(64, 226, 255, 245);
        private static readonly Color32 StormDangerRedColor = new Color32(255, 68, 56, 250);
        private static readonly Color32 PortalPurpleColor = new Color32(192, 92, 255, 255);
        private static readonly Color32 PortalCoreColor = new Color32(238, 198, 255, 255);
        private static readonly Color32 FermenterAmberColor = new Color32(255, 182, 48, 255);
        private static readonly Color32 WardBellGoldColor = new Color32(255, 224, 72, 255);
        private static readonly Color32 DarkOutlineColor = new Color32(12, 14, 18, 240);
        private static readonly Color32 FriendlyTeammateGreenColor = new Color32(72, 238, 114, 255);
        private static readonly Color32 SpectatorSeekerRedColor = new Color32(255, 108, 68, 255);
        private static readonly Color32 LocalPlayerWhiteColor = new Color32(255, 255, 255, 255);
        private static readonly Color32 EchoPingColor = new Color32(255, 242, 92, 245);
        private static readonly Color32 MuninAlertColor = new Color32(255, 102, 42, 250);
        private static readonly Color32 WardBellPulseColor = new Color32(255, 224, 72, 235);

        private enum RadarPingKind : byte
        {
            None = 0,
            EchoRecon = 1,
            MuninAlert = 2,
            WardBellPulse = 3
        }

        private struct RadarPing
        {
            public RadarPingKind Kind;
            public Vector3 WorldPos;
            public float StartTime;
            public float Duration;
            public float ExpireTime;
        }

        private static readonly Color32[] PixelBuffer = new Color32[RadarTextureSize * RadarTextureSize];
        private static readonly Color32[] BackgroundTemplate = BuildBackgroundTemplate();
        private static readonly Vector3[] FermenterPositions = new Vector3[MaxFermenters];
        private static readonly RadarPing[] ActivePings = new RadarPing[MaxPings];

        private static readonly Rect FullUvRect = new Rect(0f, 0f, 1f, 1f);
        private static readonly Vector3[] ScratchMinimapBoundsCorners = new Vector3[4];
        public const float MinLegendWidthPx = 120f;
        public const float MaxLegendWidthPx = 320f;

        private static Texture2D _radarTex;
        private static Texture _originalSmallMapTex;
        private static Material _originalSmallMapMat;
        private static Rect _originalSmallMapUvRect = new Rect(0f, 0f, 1f, 1f);
        private static bool _originalBiomeNameSmallActive = true;
        private static bool _biomeNameSmallHidden;
        private static bool _originalPinRootSmallActive = true;
        private static bool _pinRootSmallHidden;
        private static bool _originalPinNameRootSmallActive = true;
        private static bool _pinNameRootSmallHidden;
        private static bool _isSwapped;
        private static bool _echoEventHooked;
        private static float _accumSec;

        private static float _arenaRadiusMeters = DefaultArenaRadiusMeters;
        private static bool _hasPortalA;
        private static Vector3 _portalAPos;
        private static bool _hasPortalB;
        private static Vector3 _portalBPos;
        private static int _fermenterCount;
        private static bool _hasWardBell;
        private static Vector3 _wardBellPos;
        private static int _nextPingSlot;

        public static bool IsRadarActive => _isSwapped;

        /// <summary>
        /// Computes HUD legend horizontal offsets anchored to the top-right corner so the legend strip
        /// never overhangs wider than the tactical radar square itself.
        /// </summary>
        public static void ComputeClampedLegendHorizontalOffsets(
            float mapLeftLocalX,
            float mapRightLocalX,
            float rootRightLocalX,
            float minWidthPx,
            float maxWidthPx,
            out float leftOffsetFromRight,
            out float rightOffsetFromRight)
        {
            float radarWidth = mapRightLocalX - mapLeftLocalX;
            float clampedRight = Mathf.Min(-4f, mapRightLocalX - rootRightLocalX);
            float safeMin = minWidthPx > 1f ? minWidthPx : MinLegendWidthPx;
            float safeMax = maxWidthPx > safeMin ? maxWidthPx : MaxLegendWidthPx;
            float clampedWidth = Mathf.Clamp(radarWidth, safeMin, safeMax);
            // Guarantee legend width never exceeds the actual radar square width.
            if (radarWidth > 1f && clampedWidth > radarWidth)
            {
                clampedWidth = radarWidth;
            }

            rightOffsetFromRight = clampedRight;
            leftOffsetFromRight = clampedRight - clampedWidth;
        }

        /// <summary>
        /// Projects Valheim's active <see cref="Minimap.m_mapImageSmall"/> square into the HUD root's
        /// local coordinate space so the radar legend matches the radar square width without overhang.
        /// </summary>
        public static bool TryComputeSmallMinimapHudBounds(
            RectTransform rootRt,
            out float leftOffsetFromRight,
            out float rightOffsetFromRight,
            out float bottomDistFromTop)
        {
            leftOffsetFromRight = 0f;
            rightOffsetFromRight = 0f;
            bottomDistFromTop = 0f;

            if (GUIManager.IsHeadless() ||
                rootRt == null ||
                Minimap.instance == null ||
                Minimap.instance.m_mapImageSmall == null)
            {
                return false;
            }

            RectTransform mapRt = Minimap.instance.m_mapImageSmall.rectTransform;
            if (mapRt == null)
            {
                return false;
            }

            mapRt.GetWorldCorners(ScratchMinimapBoundsCorners);
            // World corners: 0=bottom-left, 1=top-left, 2=top-right, 3=bottom-right.
            Vector3 mapBottomLeft = rootRt.InverseTransformPoint(ScratchMinimapBoundsCorners[0]);
            Vector3 mapBottomRight = rootRt.InverseTransformPoint(ScratchMinimapBoundsCorners[3]);

            float distBelowTop = rootRt.rect.yMax - mapBottomLeft.y;
            float mapWidth = mapBottomRight.x - mapBottomLeft.x;
            if (float.IsNaN(distBelowTop) || float.IsInfinity(distBelowTop) ||
                distBelowTop <= 60f || distBelowTop >= 540f ||
                float.IsNaN(mapWidth) || float.IsInfinity(mapWidth) ||
                mapWidth < 80f || mapWidth > 420f)
            {
                return false;
            }

            ComputeClampedLegendHorizontalOffsets(
                mapBottomLeft.x,
                mapBottomRight.x,
                rootRt.rect.xMax,
                MinLegendWidthPx,
                MaxLegendWidthPx,
                out leftOffsetFromRight,
                out rightOffsetFromRight);
            bottomDistFromTop = distBelowTop;
            return true;
        }

        public static void SetArenaLandmarks(
            Vector3 portalA,
            Vector3 portalB,
            IReadOnlyList<Vector3> fermenterPositions,
            bool hasWardBell,
            Vector3 wardBellPos,
            float arenaRadiusMeters = DefaultArenaRadiusMeters)
        {
            SetPortalsAndFermenters(portalA, portalB, fermenterPositions);
            SetWardBellPosition(hasWardBell, wardBellPos);
            _arenaRadiusMeters = Mathf.Clamp(arenaRadiusMeters, 16f, 120f);
        }

        public static void SetPortalsAndFermenters(
            Vector3 portalA,
            Vector3 portalB,
            IReadOnlyList<Vector3> fermenterPositions)
        {
            _hasPortalA = IsValidWorldPos(portalA);
            _portalAPos = _hasPortalA ? portalA : Vector3.zero;
            _hasPortalB = IsValidWorldPos(portalB);
            _portalBPos = _hasPortalB ? portalB : Vector3.zero;

            _fermenterCount = 0;
            if (fermenterPositions != null)
            {
                int count = Math.Min(fermenterPositions.Count, MaxFermenters);
                for (int i = 0; i < count; i++)
                {
                    Vector3 pos = fermenterPositions[i];
                    if (IsValidWorldPos(pos))
                    {
                        FermenterPositions[_fermenterCount++] = pos;
                    }
                }
            }
        }

        public static void SetWardBellPosition(bool active, Vector3 worldPos)
        {
            _hasWardBell = active && IsValidWorldPos(worldPos);
            _wardBellPos = _hasWardBell ? worldPos : Vector3.zero;
        }

        public static void RecordEchoReconPing(Vector3 worldPos, float durationSec = 4.0f)
        {
            AddPing(RadarPingKind.EchoRecon, worldPos, durationSec);
        }

        public static void RecordMuninAlertPing(Vector3 worldPos, float durationSec = 6.0f)
        {
            AddPing(RadarPingKind.MuninAlert, worldPos, durationSec);
        }

        public static void RecordWardBellPulse(Vector3 worldPos, float durationSec = 3.5f)
        {
            AddPing(RadarPingKind.WardBellPulse, worldPos, durationSec);
        }

        public static void ClearRoundMarkers()
        {
            _hasPortalA = false;
            _portalAPos = Vector3.zero;
            _hasPortalB = false;
            _portalBPos = Vector3.zero;
            _fermenterCount = 0;
            _hasWardBell = false;
            _wardBellPos = Vector3.zero;
            _arenaRadiusMeters = DefaultArenaRadiusMeters;
            _nextPingSlot = 0;

            for (int i = 0; i < MaxPings; i++)
            {
                ActivePings[i].Kind = RadarPingKind.None;
                ActivePings[i].ExpireTime = 0f;
            }
        }

        /// <summary>
        /// Strict role-privacy gate for plotting other players on the tactical radar.
        /// Seekers NEVER receive Hider positions; Hiders only see friendly Hiders.
        /// </summary>
        public static bool ShouldPlotPlayerForViewer(PlayerRole viewerRole, PlayerRole targetRole, bool targetAlive)
        {
            if (!targetAlive)
            {
                return false;
            }

            switch (viewerRole)
            {
                case PlayerRole.Seeker:
                    return targetRole == PlayerRole.Seeker;
                case PlayerRole.Hider:
                    return targetRole == PlayerRole.Hider;
                case PlayerRole.Spectator:
                    return targetRole == PlayerRole.Seeker || targetRole == PlayerRole.Hider;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Pure north-up projection from world (X, Z) to clamped 128x128 pixel coordinates [0..127].
        /// </summary>
        public static void WorldToPixel(
            Vector3 worldPos,
            Vector3 centerPos,
            float halfSpanMeters,
            out int px,
            out int py)
        {
            float safeSpan = halfSpanMeters > 1f ? halfSpanMeters : DefaultRadarHalfSpanMeters;
            float normX = (worldPos.x - centerPos.x) / safeSpan;
            float normZ = (worldPos.z - centerPos.z) / safeSpan;

            float rawX = RadarCenterCoord + normX * RadarUsableRadiusPx;
            float rawY = RadarCenterCoord + normZ * RadarUsableRadiusPx;

            px = ClampPixel(Mathf.RoundToInt(rawX));
            py = ClampPixel(Mathf.RoundToInt(rawY));
        }

        public static void UpdateRadar(float dt)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            bool shouldRun =
                PropHuntState.IsRoundActive &&
                PropHuntConfig.EffectiveTacticalRadarEnabled &&
                (PropHuntState.IsLocalParticipant || PropHuntState.IsLocalSpectatingLateJoin) &&
                Player.m_localPlayer != null &&
                Minimap.instance != null &&
                Minimap.instance.m_mapImageSmall != null;

            if (!shouldRun)
            {
                if (_isSwapped)
                {
                    RestoreOriginalMap();
                }

                return;
            }

            EnsureEchoEventHooked();
            EnsureRadarTextureAndSwap(Minimap.instance.m_mapImageSmall);

            _accumSec += dt > 0f ? dt : 0f;
            if (_accumSec < UpdateIntervalSec)
            {
                return;
            }

            _accumSec %= UpdateIntervalSec;
            RenderRadarFrame(Player.m_localPlayer);
        }

        public static void RestoreOriginalMap()
        {
            _accumSec = 0f;

            if (!_isSwapped)
            {
                return;
            }

            if (!GUIManager.IsHeadless() &&
                Minimap.instance != null &&
                Minimap.instance.m_mapImageSmall != null &&
                Minimap.instance.m_mapImageSmall.texture == _radarTex)
            {
                if (_originalSmallMapTex != null)
                {
                    Minimap.instance.m_mapImageSmall.texture = _originalSmallMapTex;
                }

                Minimap.instance.m_mapImageSmall.material = _originalSmallMapMat;
                Minimap.instance.m_mapImageSmall.uvRect = _originalSmallMapUvRect;
            }

            if (!GUIManager.IsHeadless() &&
                _biomeNameSmallHidden &&
                Minimap.instance != null &&
                Minimap.instance.m_biomeNameSmall != null)
            {
                Minimap.instance.m_biomeNameSmall.gameObject.SetActive(_originalBiomeNameSmallActive);
            }

            if (!GUIManager.IsHeadless() &&
                _pinRootSmallHidden &&
                Minimap.instance != null &&
                Minimap.instance.m_pinRootSmall != null)
            {
                Minimap.instance.m_pinRootSmall.gameObject.SetActive(_originalPinRootSmallActive);
            }

            if (!GUIManager.IsHeadless() &&
                _pinNameRootSmallHidden &&
                Minimap.instance != null &&
                Minimap.instance.m_pinNameRootSmall != null)
            {
                Minimap.instance.m_pinNameRootSmall.gameObject.SetActive(_originalPinNameRootSmallActive);
            }

            _biomeNameSmallHidden = false;
            _originalBiomeNameSmallActive = true;
            _pinRootSmallHidden = false;
            _originalPinRootSmallActive = true;
            _pinNameRootSmallHidden = false;
            _originalPinNameRootSmallActive = true;
            _isSwapped = false;
            _originalSmallMapTex = null;
            _originalSmallMapMat = null;
            _originalSmallMapUvRect = FullUvRect;
        }

        public static void Dispose()
        {
            if (_echoEventHooked)
            {
                ForcedPvpPatches.OnLocalSeekerEchoPulse -= HandleLocalSeekerEchoPulse;
                _echoEventHooked = false;
            }

            RestoreOriginalMap();
            ClearRoundMarkers();

            if (_radarTex != null)
            {
                UnityEngine.Object.Destroy(_radarTex);
                _radarTex = null;
            }
        }

        private static void EnsureEchoEventHooked()
        {
            if (_echoEventHooked)
            {
                return;
            }

            _echoEventHooked = true;
            ForcedPvpPatches.OnLocalSeekerEchoPulse += HandleLocalSeekerEchoPulse;
        }

        private static void HandleLocalSeekerEchoPulse(Vector3 pulsePos)
        {
            RecordEchoReconPing(pulsePos, 4.0f);
        }

        private static void EnsureRadarTextureAndSwap(RawImage smallMapImage)
        {
            if (_radarTex == null)
            {
                _radarTex = new Texture2D(RadarTextureSize, RadarTextureSize, TextureFormat.RGBA32, false)
                {
                    name = "PropHuntTacticalRadarTex",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            if (!_isSwapped)
            {
                if (smallMapImage.texture != _radarTex)
                {
                    _originalSmallMapTex = smallMapImage.texture;
                }

                _originalSmallMapMat = smallMapImage.material;
                _originalSmallMapUvRect = smallMapImage.uvRect;

                smallMapImage.texture = _radarTex;
                smallMapImage.material = null;
                smallMapImage.uvRect = FullUvRect;
                SuppressVanillaBiomeLabel(Minimap.instance);
                SuppressVanillaSmallPins(Minimap.instance);
                _isSwapped = true;
                // Force immediate first paint on swap.
                _accumSec = UpdateIntervalSec;
            }
            else
            {
                if (smallMapImage.texture != _radarTex)
                {
                    if (smallMapImage.texture != null)
                    {
                        _originalSmallMapTex = smallMapImage.texture;
                    }

                    smallMapImage.texture = _radarTex;
                }

                if (smallMapImage.material != null)
                {
                    smallMapImage.material = null;
                }

                if (smallMapImage.uvRect != FullUvRect)
                {
                    smallMapImage.uvRect = FullUvRect;
                }

                SuppressVanillaBiomeLabel(Minimap.instance);
                SuppressVanillaSmallPins(Minimap.instance);
            }
        }

        private static void SuppressVanillaSmallPins(Minimap minimap)
        {
            if (minimap == null)
            {
                return;
            }

            if (minimap.m_pinRootSmall != null)
            {
                GameObject pinRootGo = minimap.m_pinRootSmall.gameObject;
                if (!_pinRootSmallHidden)
                {
                    _originalPinRootSmallActive = pinRootGo.activeSelf;
                    _pinRootSmallHidden = true;
                }

                if (pinRootGo.activeSelf)
                {
                    pinRootGo.SetActive(false);
                }
            }

            if (minimap.m_pinNameRootSmall != null)
            {
                GameObject pinNameRootGo = minimap.m_pinNameRootSmall.gameObject;
                if (!_pinNameRootSmallHidden)
                {
                    _originalPinNameRootSmallActive = pinNameRootGo.activeSelf;
                    _pinNameRootSmallHidden = true;
                }

                if (pinNameRootGo.activeSelf)
                {
                    pinNameRootGo.SetActive(false);
                }
            }
        }

        private static void SuppressVanillaBiomeLabel(Minimap minimap)
        {
            if (minimap == null || minimap.m_biomeNameSmall == null)
            {
                return;
            }

            GameObject biomeLabelGo = minimap.m_biomeNameSmall.gameObject;
            if (!_biomeNameSmallHidden)
            {
                _originalBiomeNameSmallActive = biomeLabelGo.activeSelf;
                _biomeNameSmallHidden = true;
            }

            if (biomeLabelGo.activeSelf)
            {
                biomeLabelGo.SetActive(false);
            }
        }

        private static void RenderRadarFrame(Player localPlayer)
        {
            if (_radarTex == null || localPlayer == null)
            {
                return;
            }

            Array.Copy(BackgroundTemplate, PixelBuffer, PixelBuffer.Length);

            Vector3 localPos = localPlayer.transform.position;
            Vector3 centerPos = IsValidWorldPos(PropHuntState.ArenaOrigin)
                ? PropHuntState.ArenaOrigin
                : localPos;
            float halfSpanMeters = Mathf.Max(DefaultRadarHalfSpanMeters, _arenaRadiusMeters * 1.25f);
            PlayerRole localRole = PropHuntState.GetRole(localPlayer);
            float now = Time.unscaledTime;

            // 1. Arena boundary circle
            int arenaRadiusPx = Mathf.Clamp(
                Mathf.RoundToInt((_arenaRadiusMeters / halfSpanMeters) * RadarUsableRadiusPx),
                6,
                58);
            DrawRing(64, 64, arenaRadiusPx, ArenaBoundaryColor);

            // 2. Odin's Storm Ring safe circle (cyan when inside, red when outside or tight danger)
            if (PropHuntState.IsStormRingActive && PropHuntState.StormRingRadius > 0.5f)
            {
                WorldToPixel(PropHuntState.StormRingCenter, centerPos, halfSpanMeters, out int sx, out int sy);
                int stormRadiusPx = Mathf.Clamp(
                    Mathf.RoundToInt((PropHuntState.StormRingRadius / halfSpanMeters) * RadarUsableRadiusPx),
                    2,
                    60);

                Vector3 delta = localPos - PropHuntState.StormRingCenter;
                delta.y = 0f;
                bool isOutsideOrDanger = delta.magnitude > PropHuntState.StormRingRadius ||
                                         PropHuntState.StormRingRadius <= 16f;
                Color32 stormColor = isOutsideOrDanger ? StormDangerRedColor : StormSafeCyanColor;

                DrawRing(sx, sy, stormRadiusPx, stormColor);
                if (stormRadiusPx > 3)
                {
                    DrawRing(sx, sy, stormRadiusPx - 1, stormColor);
                }
            }

            // 3. Bifrost Portals (purple)
            if (_hasPortalA)
            {
                WorldToPixel(_portalAPos, centerPos, halfSpanMeters, out int px, out int py);
                DrawDisc(px, py, 3, PortalPurpleColor);
                SetPixelMasked(px, py, PortalCoreColor);
            }

            if (_hasPortalB)
            {
                WorldToPixel(_portalBPos, centerPos, halfSpanMeters, out int px, out int py);
                DrawDisc(px, py, 3, PortalPurpleColor);
                SetPixelMasked(px, py, PortalCoreColor);
            }

            // 4. Fermenter Mead Taps (amber)
            for (int i = 0; i < _fermenterCount; i++)
            {
                WorldToPixel(FermenterPositions[i], centerPos, halfSpanMeters, out int fx, out int fy);
                DrawDisc(fx, fy, 2, FermenterAmberColor);
            }

            // 5. Dvergr Ward Bell (gold)
            if (_hasWardBell)
            {
                WorldToPixel(_wardBellPos, centerPos, halfSpanMeters, out int bx, out int by);
                DrawDisc(bx, by, 3, DarkOutlineColor);
                DrawDiamond(bx, by, 3, WardBellGoldColor);
            }

            // 6. Transient Pings (Echo Recon & Munin alerts visible ONLY to Seekers / Spectators; Ward Bell pulse public)
            bool canSeeSeekerIntel = localRole == PlayerRole.Seeker || localRole == PlayerRole.Spectator;
            for (int i = 0; i < MaxPings; i++)
            {
                RadarPing ping = ActivePings[i];
                if (ping.Kind == RadarPingKind.None || now >= ping.ExpireTime)
                {
                    continue;
                }

                if ((ping.Kind == RadarPingKind.EchoRecon || ping.Kind == RadarPingKind.MuninAlert) &&
                    !canSeeSeekerIntel)
                {
                    continue;
                }

                float duration = ping.Duration > 0.1f ? ping.Duration : 3.5f;
                float progress01 = Mathf.Clamp01((now - ping.StartTime) / duration);
                int ringRadiusPx = 3 + Mathf.RoundToInt(progress01 * 11f);
                WorldToPixel(ping.WorldPos, centerPos, halfSpanMeters, out int px, out int py);

                Color32 pingColor;
                switch (ping.Kind)
                {
                    case RadarPingKind.EchoRecon:
                        pingColor = EchoPingColor;
                        break;
                    case RadarPingKind.MuninAlert:
                        pingColor = MuninAlertColor;
                        break;
                    default:
                        pingColor = WardBellPulseColor;
                        break;
                }

                DrawRing(px, py, ringRadiusPx, pingColor);
                if (ping.Kind == RadarPingKind.MuninAlert)
                {
                    DrawDisc(px, py, 2, MuninAlertColor);
                }
                else if (ping.Kind == RadarPingKind.EchoRecon)
                {
                    DrawDisc(px, py, 1, EchoPingColor);
                }
            }

            // 7. Friendly teammates (green) — STRICT privacy via ShouldPlotPlayerForViewer
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player other = allPlayers[i];
                    if (other == null || other == localPlayer)
                    {
                        continue;
                    }

                    PlayerRole otherRole = PropHuntState.GetRole(other);
                    bool otherAlive = PropHuntState.IsAlive(other);
                    if (!ShouldPlotPlayerForViewer(localRole, otherRole, otherAlive))
                    {
                        continue;
                    }

                    WorldToPixel(other.transform.position, centerPos, halfSpanMeters, out int ox, out int oy);
                    Color32 teammateColor = (localRole == PlayerRole.Spectator && otherRole == PlayerRole.Seeker)
                        ? SpectatorSeekerRedColor
                        : FriendlyTeammateGreenColor;

                    DrawDisc(ox, oy, 3, DarkOutlineColor);
                    DrawDisc(ox, oy, 2, teammateColor);
                }
            }

            // 8. Local player directional arrow (white)
            WorldToPixel(localPos, centerPos, halfSpanMeters, out int lpx, out int lpy);
            float yawDeg = localPlayer.transform.eulerAngles.y;
            DrawLocalPlayerArrow(lpx, lpy, yawDeg);

            _radarTex.SetPixels32(PixelBuffer);
            _radarTex.Apply(false, false);
        }

        private static void AddPing(RadarPingKind kind, Vector3 worldPos, float durationSec)
        {
            if (!IsValidWorldPos(worldPos))
            {
                return;
            }

            float now = Time.unscaledTime;
            float safeDur = Mathf.Clamp(durationSec, 0.5f, 15f);

            // Deduplicate rapid duplicate pings from overlapping event sources.
            for (int i = 0; i < MaxPings; i++)
            {
                if (ActivePings[i].Kind == kind &&
                    now - ActivePings[i].StartTime < 0.25f &&
                    (ActivePings[i].WorldPos - worldPos).sqrMagnitude < 2.25f)
                {
                    ActivePings[i].WorldPos = worldPos;
                    ActivePings[i].StartTime = now;
                    ActivePings[i].Duration = safeDur;
                    ActivePings[i].ExpireTime = now + safeDur;
                    return;
                }
            }

            int slot = _nextPingSlot % MaxPings;
            _nextPingSlot = (slot + 1) % MaxPings;

            ActivePings[slot] = new RadarPing
            {
                Kind = kind,
                WorldPos = worldPos,
                StartTime = now,
                Duration = safeDur,
                ExpireTime = now + safeDur
            };
        }

        private static Color32[] BuildBackgroundTemplate()
        {
            var buf = new Color32[RadarTextureSize * RadarTextureSize];
            for (int y = 0; y < RadarTextureSize; y++)
            {
                float dy = y - RadarCenterCoord;
                for (int x = 0; x < RadarTextureSize; x++)
                {
                    float dx = x - RadarCenterCoord;
                    float distSq = dx * dx + dy * dy;
                    int idx = y * RadarTextureSize + x;

                    if (distSq > RadarOuterRadiusSq)
                    {
                        buf[idx] = OuterCornerObsidianOakColor;
                        continue;
                    }

                    float dist = Mathf.Sqrt(distSq);
                    if (dist >= 60.2f)
                    {
                        buf[idx] = BezelColor;
                    }
                    else if (Mathf.Abs(dist - 20f) <= 0.65f || Mathf.Abs(dist - 40f) <= 0.65f)
                    {
                        buf[idx] = RangeRingColor;
                    }
                    else if (x == 64 || y == 64)
                    {
                        buf[idx] = CrosshairColor;
                    }
                    else
                    {
                        buf[idx] = BackgroundColor;
                    }
                }
            }

            // Cardinal north marker tick at top of bezel
            for (int y = 120; y <= 125; y++)
            {
                buf[y * RadarTextureSize + 63] = NorthTickColor;
                buf[y * RadarTextureSize + 64] = NorthTickColor;
            }

            return buf;
        }

        private static void DrawLocalPlayerArrow(int cx, int cy, float yawDeg)
        {
            float rad = yawDeg * Mathf.Deg2Rad;
            float fx = Mathf.Sin(rad);
            float fy = Mathf.Cos(rad);
            float rx = fy;
            float ry = -fx;

            int tipX = Mathf.RoundToInt(cx + fx * 5.0f);
            int tipY = Mathf.RoundToInt(cy + fy * 5.0f);
            int leftX = Mathf.RoundToInt(cx - fx * 3.0f - rx * 3.2f);
            int leftY = Mathf.RoundToInt(cy - fy * 3.0f - ry * 3.2f);
            int rightX = Mathf.RoundToInt(cx - fx * 3.0f + rx * 3.2f);
            int rightY = Mathf.RoundToInt(cy - fy * 3.0f + ry * 3.2f);

            DrawDisc(cx, cy, 3, DarkOutlineColor);
            DrawLine(cx, cy, tipX, tipY, LocalPlayerWhiteColor);
            DrawLine(tipX, tipY, leftX, leftY, LocalPlayerWhiteColor);
            DrawLine(tipX, tipY, rightX, rightY, LocalPlayerWhiteColor);
            DrawDisc(cx, cy, 1, LocalPlayerWhiteColor);
        }

        private static void DrawDisc(int cx, int cy, int radius, Color32 color)
        {
            int rSq = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= RadarTextureSize)
                {
                    continue;
                }

                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > rSq)
                    {
                        continue;
                    }

                    SetPixelMasked(cx + dx, py, color);
                }
            }
        }

        private static void DrawDiamond(int cx, int cy, int radius, Color32 color)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                int rem = radius - Math.Abs(dy);
                for (int dx = -rem; dx <= rem; dx++)
                {
                    SetPixelMasked(cx + dx, cy + dy, color);
                }
            }
        }

        private static void DrawRing(int cx, int cy, int radius, Color32 color)
        {
            if (radius <= 0)
            {
                SetPixelMasked(cx, cy, color);
                return;
            }

            int x = radius;
            int y = 0;
            int err = 1 - x;
            while (x >= y)
            {
                SetPixelMasked(cx + x, cy + y, color);
                SetPixelMasked(cx + y, cy + x, color);
                SetPixelMasked(cx - y, cy + x, color);
                SetPixelMasked(cx - x, cy + y, color);
                SetPixelMasked(cx - x, cy - y, color);
                SetPixelMasked(cx - y, cy - x, color);
                SetPixelMasked(cx + y, cy - x, color);
                SetPixelMasked(cx + x, cy - y, color);

                y++;
                if (err < 0)
                {
                    err += 2 * y + 1;
                }
                else
                {
                    x--;
                    err += 2 * (y - x + 1);
                }
            }
        }

        private static void DrawLine(int x0, int y0, int x1, int y1, Color32 color)
        {
            int dx = Math.Abs(x1 - x0);
            int sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0);
            int sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            for (int steps = 0; steps < 64; steps++)
            {
                SetPixelMasked(x0, y0, color);
                if (x0 == x1 && y0 == y1)
                {
                    break;
                }

                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }

                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private static void SetPixelMasked(int x, int y, Color32 color)
        {
            if (x < 0 || x >= RadarTextureSize || y < 0 || y >= RadarTextureSize)
            {
                return;
            }

            float dx = x - RadarCenterCoord;
            float dy = y - RadarCenterCoord;
            if (dx * dx + dy * dy > 60.0f * 60.0f)
            {
                return;
            }

            PixelBuffer[y * RadarTextureSize + x] = color;
        }

        private static int ClampPixel(int p)
        {
            if (p < 0) return 0;
            if (p >= RadarTextureSize) return RadarTextureSize - 1;
            return p;
        }

        private static bool IsValidWorldPos(Vector3 pos)
        {
            return !float.IsNaN(pos.x) &&
                   !float.IsNaN(pos.y) &&
                   !float.IsNaN(pos.z) &&
                   !float.IsInfinity(pos.x) &&
                   !float.IsInfinity(pos.y) &&
                   !float.IsInfinity(pos.z) &&
                   pos.sqrMagnitude > 1f;
        }

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.CenterMap), new[] { typeof(Vector3) })]
        private static class MinimapCenterMapPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Minimap __instance)
            {
                if (!GUIManager.IsHeadless() &&
                    _isSwapped &&
                    __instance != null &&
                    __instance.m_mapImageSmall != null &&
                    __instance.m_mapImageSmall.texture == _radarTex)
                {
                    __instance.m_mapImageSmall.material = null;
                    __instance.m_mapImageSmall.uvRect = FullUvRect;
                    SuppressVanillaBiomeLabel(__instance);
                    SuppressVanillaSmallPins(__instance);
                }
            }
        }
    }
}
