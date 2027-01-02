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
        private const float RadarInnerBezelRadius = 58.0f;
        private const float RadarOuterBezelRadius = 63.5f;
        private const float RadarOuterAaSpanPx = 1.5f;
        private const float RadarInnerClipRadiusSq = 57.5f * 57.5f;
        private const int MaxFermenters = 8;
        private const int MaxPings = 16;

        private static readonly Color32 OuterCornerObsidianOakColor = new Color32(0, 0, 0, 0);
        private static readonly Color32 BezelDarkBronzeColor = new Color32(0x6E, 0x4E, 0x1E, 255);
        private static readonly Color32 BezelMidBronzeColor = new Color32(0xC8, 0x9B, 0x4C, 255);
        private static readonly Color32 BezelHighlightGoldColor = new Color32(0xFF, 0xE0, 0x82, 255);
        private static readonly Color32 DiscCenterForestSlateColor = new Color32(22, 34, 36, 232);
        private static readonly Color32 DiscEdgeMidnightSlateColor = new Color32(11, 18, 24, 244);
        private static readonly Color32 RangeRingColor = new Color32(34, 52, 62, 236);
        private static readonly Color32 CrosshairColor = new Color32(26, 40, 48, 236);
        private static readonly Color32 NorthTickColor = new Color32(0xFF, 0xEC, 0xA2, 255);
        private static readonly Color32 CardinalTickGoldColor = new Color32(0xF0, 0xCE, 0x72, 255);
        private static readonly Color32 HallFootprintFillColor = new Color32(32, 42, 48, 236);
        private static readonly Color32 HallFootprintOutlineColor = new Color32(168, 134, 76, 240);
        private static readonly Color32 HallHearthSpineColor = new Color32(204, 132, 56, 230);
        private static readonly Color32 VillageSettlementFillColor = new Color32(26, 40, 36, 234);
        private static readonly Color32 VillageSettlementOutlineColor = new Color32(106, 134, 114, 224);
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

        private struct SavedSmallMapImage
        {
            public Image Image;
            public bool PrevEnabled;
        }

        private static readonly Color32[] PixelBuffer = new Color32[RadarTextureSize * RadarTextureSize];
        private static readonly Color32[] BackgroundTemplate = BuildBackgroundTemplate();
        private static readonly Vector3[] FermenterPositions = new Vector3[MaxFermenters];
        private static readonly RadarPing[] ActivePings = new RadarPing[MaxPings];
        private static readonly List<SavedSmallMapImage> SuppressedSmallMapImages = new List<SavedSmallMapImage>(16);
        private static readonly List<Image> ScratchSmallMapImages = new List<Image>(16);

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
        private static bool _originalWindMarkerActive = true;
        private static bool _windMarkerHidden;
        private static bool _smallMapImagesSuppressed;
        private static bool _isSwapped;
        private static bool _echoEventHooked;
        private static float _accumSec;
        private static string _cachedFootprintArenaName;
        private static bool _cachedIsVikingGreatHall;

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

            if (!GUIManager.IsHeadless() &&
                _windMarkerHidden &&
                Minimap.instance != null &&
                Minimap.instance.m_windMarker != null)
            {
                Minimap.instance.m_windMarker.gameObject.SetActive(_originalWindMarkerActive);
            }

            if (!GUIManager.IsHeadless() && _smallMapImagesSuppressed)
            {
                for (int i = 0; i < SuppressedSmallMapImages.Count; i++)
                {
                    SavedSmallMapImage entry = SuppressedSmallMapImages[i];
                    if (entry.Image != null)
                    {
                        entry.Image.enabled = entry.PrevEnabled;
                    }
                }
            }

            SuppressedSmallMapImages.Clear();
            ScratchSmallMapImages.Clear();
            _smallMapImagesSuppressed = false;
            _biomeNameSmallHidden = false;
            _originalBiomeNameSmallActive = true;
            _pinRootSmallHidden = false;
            _originalPinRootSmallActive = true;
            _pinNameRootSmallHidden = false;
            _originalPinNameRootSmallActive = true;
            _windMarkerHidden = false;
            _originalWindMarkerActive = true;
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
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            if (!_isSwapped)
            {
                if (smallMapImage.texture != _radarTex)
                {
                    _originalSmallMapTex = smallMapImage.texture;
                }

                _originalSmallMapMat = smallMapImage.material != smallMapImage.defaultMaterial
                    ? smallMapImage.material
                    : null;
                _originalSmallMapUvRect = smallMapImage.uvRect;

                smallMapImage.texture = _radarTex;
                if (smallMapImage.material != smallMapImage.defaultMaterial)
                {
                    smallMapImage.material = null;
                }
                smallMapImage.uvRect = FullUvRect;
                SuppressVanillaMinimapOverlays(Minimap.instance, smallMapImage);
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

                if (smallMapImage.material != smallMapImage.defaultMaterial)
                {
                    smallMapImage.material = null;
                }

                if (smallMapImage.uvRect != FullUvRect)
                {
                    smallMapImage.uvRect = FullUvRect;
                }

                SuppressVanillaMinimapOverlays(Minimap.instance, smallMapImage);
            }
        }

        private static void SuppressVanillaMinimapOverlays(Minimap minimap, RawImage smallMapImage)
        {
            SuppressVanillaBiomeLabel(minimap);
            SuppressVanillaSmallPins(minimap);
            SuppressVanillaWindMarker(minimap);
            SuppressVanillaSmallMapBackdropImages(minimap, smallMapImage);
        }

        private static void SuppressVanillaWindMarker(Minimap minimap)
        {
            if (minimap == null || minimap.m_windMarker == null)
            {
                return;
            }

            GameObject windMarkerGo = minimap.m_windMarker.gameObject;
            if (!_windMarkerHidden)
            {
                _originalWindMarkerActive = windMarkerGo.activeSelf;
                _windMarkerHidden = true;
            }

            if (windMarkerGo.activeSelf)
            {
                windMarkerGo.SetActive(false);
            }
        }

        private static void SuppressVanillaSmallMapBackdropImages(Minimap minimap, RawImage smallMapImage)
        {
            if (minimap == null || smallMapImage == null)
            {
                return;
            }

            if (!_smallMapImagesSuppressed)
            {
                SuppressedSmallMapImages.Clear();
                CollectBackdropImagesUnder(minimap.m_mapSmall, minimap, smallMapImage);
                if (minimap.m_smallRoot != null && minimap.m_smallRoot != minimap.m_mapSmall)
                {
                    CollectBackdropImagesUnder(minimap.m_smallRoot, minimap, smallMapImage);
                }

                _smallMapImagesSuppressed = true;
                return;
            }

            for (int i = 0; i < SuppressedSmallMapImages.Count; i++)
            {
                Image img = SuppressedSmallMapImages[i].Image;
                if (img != null && img.enabled)
                {
                    img.enabled = false;
                }
            }
        }

        private static void CollectBackdropImagesUnder(GameObject container, Minimap minimap, RawImage smallMapImage)
        {
            if (container == null)
            {
                return;
            }

            ScratchSmallMapImages.Clear();
            container.GetComponentsInChildren<Image>(true, ScratchSmallMapImages);
            for (int i = 0; i < ScratchSmallMapImages.Count; i++)
            {
                Image img = ScratchSmallMapImages[i];
                if (img == null || img.gameObject == smallMapImage.gameObject)
                {
                    continue;
                }

                if (img.GetComponent<Mask>() != null || img.GetComponent<RectMask2D>() != null)
                {
                    continue;
                }

                Transform tr = img.transform;
                if (IsTransformInside(tr, minimap.m_pinRootSmall) ||
                    IsTransformInside(tr, minimap.m_pinNameRootSmall) ||
                    IsTransformInside(tr, minimap.m_windMarker) ||
                    IsTransformInside(tr, minimap.m_smallMarker) ||
                    IsTransformInside(tr, minimap.m_smallShipMarker))
                {
                    continue;
                }

                bool alreadyTracked = false;
                for (int j = 0; j < SuppressedSmallMapImages.Count; j++)
                {
                    if (SuppressedSmallMapImages[j].Image == img)
                    {
                        alreadyTracked = true;
                        break;
                    }
                }

                if (alreadyTracked)
                {
                    continue;
                }

                SuppressedSmallMapImages.Add(new SavedSmallMapImage
                {
                    Image = img,
                    PrevEnabled = img.enabled
                });

                if (img.enabled)
                {
                    img.enabled = false;
                }
            }

            ScratchSmallMapImages.Clear();
        }

        private static bool IsTransformInside(Transform candidate, Transform ancestor)
        {
            if (candidate == null || ancestor == null)
            {
                return false;
            }

            return candidate == ancestor || candidate.IsChildOf(ancestor);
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

            // 1. Arena boundary circle & architectural footprint (Great Hall 30x22m floorplan or village settlement circle)
            int arenaRadiusPx = Mathf.Clamp(
                Mathf.RoundToInt((_arenaRadiusMeters / halfSpanMeters) * RadarUsableRadiusPx),
                6,
                56);

            if (IsActiveArenaVikingGreatHall())
            {
                WorldToPixel(new Vector3(centerPos.x - 15f, centerPos.y, centerPos.z - 11f), centerPos, halfSpanMeters, out int hx0, out int hy0);
                WorldToPixel(new Vector3(centerPos.x + 15f, centerPos.y, centerPos.z + 11f), centerPos, halfSpanMeters, out int hx1, out int hy1);
                DrawFilledRect(hx0, hy0, hx1, hy1, HallFootprintFillColor);
                DrawRectOutline(hx0, hy0, hx1, hy1, HallFootprintOutlineColor);

                // Subtle central nave hearth spine inside the Great Hall floorplan
                WorldToPixel(new Vector3(centerPos.x - 7f, centerPos.y, centerPos.z), centerPos, halfSpanMeters, out int sx0, out int sy0);
                WorldToPixel(new Vector3(centerPos.x + 7f, centerPos.y, centerPos.z), centerPos, halfSpanMeters, out int sx1, out int sy1);
                DrawLine(sx0, sy0, sx1, sy1, HallHearthSpineColor);
            }
            else
            {
                int settlementRadiusPx = Mathf.Clamp(Mathf.RoundToInt(arenaRadiusPx * 0.56f), 6, 34);
                DrawDisc(64, 64, settlementRadiusPx, VillageSettlementFillColor);
                DrawRing(64, 64, settlementRadiusPx, VillageSettlementOutlineColor);
            }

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
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    int idx = y * RadarTextureSize + x;

                    if (dist >= RadarOuterBezelRadius)
                    {
                        buf[idx] = OuterCornerObsidianOakColor;
                        continue;
                    }

                    if (dist >= RadarInnerBezelRadius - 0.5f)
                    {
                        // Multi-ring hammered-bronze bezel (r = 58..63px: #6E4E1E -> #C89B4C -> #FFE082)
                        // with subtle top-left directional metallic highlight and smooth 1.5px outer anti-aliasing.
                        Color32 bezelCol;
                        if (dist < 59.2f)
                        {
                            float t = Mathf.Clamp01((dist - (RadarInnerBezelRadius - 0.5f)) / 1.7f);
                            bezelCol = LerpColor32(BezelDarkBronzeColor, BezelMidBronzeColor, t);
                        }
                        else if (dist < 60.6f)
                        {
                            float t = Mathf.Clamp01((dist - 59.2f) / 1.4f);
                            bezelCol = LerpColor32(BezelMidBronzeColor, BezelHighlightGoldColor, t);
                        }
                        else if (dist < 62.0f)
                        {
                            float t = Mathf.Clamp01((dist - 60.6f) / 1.4f);
                            bezelCol = LerpColor32(BezelHighlightGoldColor, BezelMidBronzeColor, t);
                        }
                        else
                        {
                            float t = Mathf.Clamp01((dist - 62.0f) / 1.0f);
                            bezelCol = LerpColor32(BezelMidBronzeColor, BezelDarkBronzeColor, t);
                        }

                        // Subtle directional specular sheen across the hammered bronze ring
                        float dirSheen = ((-dx + dy) / (dist + 0.001f)) * 0.09f;
                        bezelCol = AdjustBrightness(bezelCol, 1f + dirSheen);

                        // Smooth 1.5px outer anti-aliasing into full transparency
                        float outerAlpha01 = Mathf.Clamp01((RadarOuterBezelRadius - dist) / RadarOuterAaSpanPx);
                        bezelCol.a = (byte)Mathf.RoundToInt(255f * outerAlpha01);

                        // Smooth inner edge transition from forested-slate disc into bronze bezel
                        if (dist < RadarInnerBezelRadius + 0.5f)
                        {
                            float innerT = Mathf.Clamp01(dist - (RadarInnerBezelRadius - 0.5f));
                            bezelCol = LerpColor32(DiscEdgeMidnightSlateColor, bezelCol, innerT);
                        }

                        buf[idx] = bezelCol;
                        continue;
                    }

                    // Forested-slate radial gradient disc inside the compass bezel
                    float radialT = Mathf.Clamp01(dist / RadarInnerBezelRadius);
                    Color32 baseCol = LerpColor32(DiscCenterForestSlateColor, DiscEdgeMidnightSlateColor, radialT * radialT * 0.75f + radialT * 0.25f);

                    if (Mathf.Abs(dist - 20f) <= 0.65f || Mathf.Abs(dist - 40f) <= 0.65f)
                    {
                        float ringStrength = 1f - Mathf.Min(Mathf.Abs(dist - 20f), Mathf.Abs(dist - 40f)) / 0.65f;
                        buf[idx] = LerpColor32(baseCol, RangeRingColor, ringStrength * 0.85f);
                    }
                    else if (x == 63 || x == 64 || y == 63 || y == 64)
                    {
                        buf[idx] = LerpColor32(baseCol, CrosshairColor, 0.65f);
                    }
                    else
                    {
                        buf[idx] = baseCol;
                    }
                }
            }

            // Cardinal gold compass ticks (N/E/S/W) around the hammered-bronze bezel
            // North (prominent gold chevron/tick at top)
            for (int y = 119; y <= 125; y++)
            {
                buf[y * RadarTextureSize + 63] = NorthTickColor;
                buf[y * RadarTextureSize + 64] = NorthTickColor;
            }
            for (int y = 121; y <= 124; y++)
            {
                buf[y * RadarTextureSize + 62] = CardinalTickGoldColor;
                buf[y * RadarTextureSize + 65] = CardinalTickGoldColor;
            }

            // South tick (bottom)
            for (int y = 2; y <= 7; y++)
            {
                buf[y * RadarTextureSize + 63] = CardinalTickGoldColor;
                buf[y * RadarTextureSize + 64] = CardinalTickGoldColor;
            }

            // East tick (right)
            for (int x = 120; x <= 125; x++)
            {
                buf[63 * RadarTextureSize + x] = CardinalTickGoldColor;
                buf[64 * RadarTextureSize + x] = CardinalTickGoldColor;
            }

            // West tick (left)
            for (int x = 2; x <= 7; x++)
            {
                buf[63 * RadarTextureSize + x] = CardinalTickGoldColor;
                buf[64 * RadarTextureSize + x] = CardinalTickGoldColor;
            }

            // Subtle intercardinal (NE/NW/SE/SW) bronze compass pips
            const float diag = 0.70710678f;
            for (int r = 58; r <= 61; r++)
            {
                int off = Mathf.RoundToInt(r * diag);
                SetTemplatePixelSafe(buf, 64 + off, 64 + off, CardinalTickGoldColor);
                SetTemplatePixelSafe(buf, 63 - off, 64 + off, CardinalTickGoldColor);
                SetTemplatePixelSafe(buf, 64 + off, 63 - off, CardinalTickGoldColor);
                SetTemplatePixelSafe(buf, 63 - off, 63 - off, CardinalTickGoldColor);
            }

            return buf;
        }

        private static void SetTemplatePixelSafe(Color32[] buf, int x, int y, Color32 color)
        {
            if (x >= 0 && x < RadarTextureSize && y >= 0 && y < RadarTextureSize)
            {
                buf[y * RadarTextureSize + x] = color;
            }
        }

        private static Color32 LerpColor32(Color32 a, Color32 b, float t)
        {
            float clamped = Mathf.Clamp01(t);
            return new Color32(
                (byte)Mathf.RoundToInt(a.r + (b.r - a.r) * clamped),
                (byte)Mathf.RoundToInt(a.g + (b.g - a.g) * clamped),
                (byte)Mathf.RoundToInt(a.b + (b.b - a.b) * clamped),
                (byte)Mathf.RoundToInt(a.a + (b.a - a.a) * clamped));
        }

        private static Color32 AdjustBrightness(Color32 c, float factor)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * factor), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * factor), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * factor), 0, 255),
                c.a);
        }

        private static bool IsActiveArenaVikingGreatHall()
        {
            string arenaName = PropHuntState.ActiveArenaName;
            if (ReferenceEquals(arenaName, _cachedFootprintArenaName))
            {
                return _cachedIsVikingGreatHall;
            }

            _cachedFootprintArenaName = arenaName;
            if (string.IsNullOrEmpty(arenaName))
            {
                _cachedIsVikingGreatHall = false;
                return false;
            }

            _cachedIsVikingGreatHall =
                string.Equals(arenaName, "VikingGreatHall", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arenaName, "Viking Great Hall", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arenaName, "viking_great_hall", StringComparison.OrdinalIgnoreCase);
            return _cachedIsVikingGreatHall;
        }

        private static void DrawFilledRect(int x0, int y0, int x1, int y1, Color32 color)
        {
            int minX = x0 < x1 ? x0 : x1;
            int maxX = x0 > x1 ? x0 : x1;
            int minY = y0 < y1 ? y0 : y1;
            int maxY = y0 > y1 ? y0 : y1;

            for (int y = minY; y <= maxY; y++)
            {
                if (y < 0 || y >= RadarTextureSize)
                {
                    continue;
                }

                for (int x = minX; x <= maxX; x++)
                {
                    SetPixelMasked(x, y, color);
                }
            }
        }

        private static void DrawRectOutline(int x0, int y0, int x1, int y1, Color32 color)
        {
            int minX = x0 < x1 ? x0 : x1;
            int maxX = x0 > x1 ? x0 : x1;
            int minY = y0 < y1 ? y0 : y1;
            int maxY = y0 > y1 ? y0 : y1;

            for (int x = minX; x <= maxX; x++)
            {
                SetPixelMasked(x, minY, color);
                SetPixelMasked(x, maxY, color);
            }

            for (int y = minY; y <= maxY; y++)
            {
                SetPixelMasked(minX, y, color);
                SetPixelMasked(maxX, y, color);
            }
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
            if (dx * dx + dy * dy > RadarInnerClipRadiusSq)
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
                    if (__instance.m_mapImageSmall.material != __instance.m_mapImageSmall.defaultMaterial)
                    {
                        __instance.m_mapImageSmall.material = null;
                    }
                    __instance.m_mapImageSmall.uvRect = FullUvRect;
                    SuppressVanillaMinimapOverlays(__instance, __instance.m_mapImageSmall);
                }
            }
        }
    }
}
