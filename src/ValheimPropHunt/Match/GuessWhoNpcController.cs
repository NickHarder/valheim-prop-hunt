using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;

namespace ValheimPropHunt.Match
{
    /// <summary>
    /// Zero-ZDO Guess Who crowd controller:
    /// - Server owns a <see cref="GuessWhoSimulation"/> and packs 10 Hz snapshots into a pre-allocated reusable <see cref="ZPackage"/>.
    /// - Client renders 24–36 zero-ZDO stylized Viking/Dvergr villager proxies (6 tunic/cloak variants) with 60+ FPS interpolation
    ///   plus subtle Nordic gold runic Rune-Touch objective beacons exclusively for alive local Hiders.
    /// </summary>
    public static class GuessWhoNpcController
    {
        public sealed class VillagerVisualRig
        {
            public GameObject Root;
            public Transform BodyPivot;
            public Transform HeadPivot;
            public Transform LeftArmPivot;
            public Transform RightArmPivot;
            public Transform LeftLegPivot;
            public Transform RightLegPivot;
            public Renderer CloakRenderer;
            public Renderer TunicRenderer;
            public Renderer HoodRenderer;
        }

        private sealed class ClientNpcVisual
        {
            public byte Id;
            public byte VariantId;
            public VikingVisualCloneFactory.ClonedVikingVisual VikingVisual;
            public VillagerVisualRig Rig;
            public Vector3 TargetPos;
            public Vector3 PredictedPos;
            public Vector3 Velocity;
            public float LastSyncTime;
            public float TargetYaw;
            public GuessWhoNpcAnimState AnimState;
            public GuessWhoNpcAnimState LastAnimState;
            public float AnimPhase;
            public float HopElapsed;
            public float NextEmoteTime;
            public float NextHammerSwingTime;
            public bool HasHammerEquipped;
            public int EmoteCycle;

            public GameObject Root => VikingVisual != null && VikingVisual.Root != null
                ? VikingVisual.Root
                : (Rig != null ? Rig.Root : null);
        }

        private sealed class ClientTaskBeacon
        {
            public int TaskIndex;
            public Vector3 Position;
            public bool Completed;
            public GameObject Root;
            public Transform CrystalTransform;
            public Light AuraLight;
        }

        private sealed class GroundedNpcNavState
        {
            public Vector3 PrevPosition;
            public Vector3 StuckAnchorPos;
            public float StuckWindowTimer;
            public float UnwedgeUntilTime;
            public float UnwedgeYawDeg;
            public int UnwedgeAttemptCount;
            public bool Initialized;
        }

        private const float SyncIntervalSec = 0.10f; // 10 Hz compact crowd snapshots
        private const float TeleportSnapDistSq = 3.5f * 3.5f;
        private const float HammerSwingIntervalMinSec = 0.95f;
        private const float HammerSwingIntervalMaxSec = 1.32f;
        private const float SawDustVfxLifetimeSec = 1.4f;
        private const float ClientPoiCacheRefreshSec = 1.5f;
        private const float MaxGuessWhoParticleStartSize = 0.14f;
        private const float IndoorHallRayCeilingOffsetY = 2.6f;
        private const int FloorRayMask = ~((1 << 9) | (1 << 26));
        private const int NpcObstacleWhiskerMask = (1 << 0) | (1 << 10) | (1 << 15);
        private static readonly int ShaderPropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int HashVfxSawDust = "vfx_SawDust".GetStableHashCode();
        private static readonly int HashPrefabArmorStand = "armor_stand".GetStableHashCode();
        private static readonly int HashPrefabGuardStone = "guard_stone".GetStableHashCode();
        private static readonly int HashPrefabSurtlingCore = "SurtlingCore".GetStableHashCode();
        private static readonly int HashPrefabDragonEgg = "DragonEgg".GetStableHashCode();

        // Authentic weathered Valheim Norse cloak palette for fallback villager rigs (zero neon lime/cyan/canary, olive/blue troll-hide, or blown-out white).
        private static readonly Color[] VariantCloakColors =
        {
            new Color(0.52f, 0.14f, 0.12f, 1f), // 0: Weathered Oxblood Red
            new Color(0.42f, 0.30f, 0.20f, 1f), // 1: Deer Hide Brown
            new Color(0.38f, 0.27f, 0.18f, 1f), // 2: Weathered Woodsman Deer Hide (replaces blue/olive troll-hide)
            new Color(0.34f, 0.24f, 0.17f, 1f), // 3: Weathered Dark Leather (replaces blown-out white wolf pelt)
            new Color(0.16f, 0.16f, 0.18f, 1f), // 4: Dark Charcoal Linen
            new Color(0.46f, 0.28f, 0.18f, 1f)  // 5: Heavy Lox Russet Fur
        };

        // Cohesive dark/earthy Nordic fur & hide cape palette shared across Guess Who crowd NPCs, AI Hider bots, and human Hiders
        // (zero blown-out white CapeWolf, zero bright blue/olive-shifting CapeTrollHide, zero dyed CapeLinen).
        public static readonly string[] GuessWhoNpcCapePalette =
        {
            "CapeLox",       // 0: Heavy dark russet Lox fur
            "CapeDeerHide",  // 1: Weathered earthy deer hide
            "CapeDeerHide",  // 2: Weathered earthy deer hide (replaces bright blue/olive-shifting CapeTrollHide)
            "",              // 3: Capeless weathered huskarl (replaces blown-out white CapeWolf)
            "CapeDeerHide",  // 4: Weathered earthy deer hide over charcoal rags
            "CapeLox"        // 5: Heavy dark russet Lox fur
        };

        // VikingGreatHall central hearth aisle, banquet table exclusion & non-clumping spacing (local to ArenaOrigin).
        public const float GreatHallHearthExclusionHalfZ = 2.4f;
        public const float GreatHallMinNpcSeparationMeters = 2.0f;
        private const float GreatHallMinNpcSeparationSq = GreatHallMinNpcSeparationMeters * GreatHallMinNpcSeparationMeters;
        private const float GreatHallHearthExclusionMinX = -6.5f;
        private const float GreatHallHearthExclusionMaxX = 8.0f;
        private const float GreatHallInteriorHalfX = 13.2f;
        private const float GreatHallInteriorHalfZ = 9.2f;

        private readonly struct GreatHallRect2D
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public GreatHallRect2D(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
        }

        private static readonly GreatHallRect2D[] GreatHallBlockedFootprints =
        {
            // Central roaring hearth aisle (twin hearths at X=-2, X=4 + 3 central floor braziers at X=-4.4, 1, 6.4)
            new GreatHallRect2D(GreatHallHearthExclusionMinX, GreatHallHearthExclusionMaxX, -GreatHallHearthExclusionHalfZ, GreatHallHearthExclusionHalfZ),
            // Six custom 3D oak feast tables (3.46m along X x 1.265m along Z + 0.55m clearance buffer)
            new GreatHallRect2D(-9.25f, -4.75f, -4.95f, -2.65f),
            new GreatHallRect2D(-2.25f,  2.25f, -4.95f, -2.65f),
            new GreatHallRect2D( 4.75f,  9.25f, -4.95f, -2.65f),
            new GreatHallRect2D(-9.25f, -4.75f,  2.65f,  4.95f),
            new GreatHallRect2D(-2.25f,  2.25f,  2.65f,  4.95f),
            new GreatHallRect2D( 4.75f,  9.25f,  2.65f,  4.95f),
            // Fixed blueprint oak & round banquet tables along side aisles
            new GreatHallRect2D(-5.25f, -1.75f,  5.45f,  7.75f),
            new GreatHallRect2D( 1.75f,  5.25f,  5.45f,  7.75f),
            new GreatHallRect2D(-5.25f, -1.75f, -7.75f, -5.45f),
            new GreatHallRect2D( 1.75f,  5.25f, -7.75f, -5.45f)
        };

        // 38 curated VikingGreatHall floor waypoints: every pair >= 2.40m apart, strictly outside blocked hearth/table footprints,
        // evenly distributed across both North (+Z) and South (-Z) sides of the central nave.
        private static readonly Vector2[] CuratedGreatHallWaypointsXZ =
        {
            // West & East open nave approaches (clear of hearths and tables)
            new Vector2(-11.2f, -2.8f), new Vector2(-11.2f, 0.0f), new Vector2(-11.2f, 2.8f),
            new Vector2( 10.6f, -2.8f), new Vector2( 10.6f, 0.0f), new Vector2( 10.6f, 2.8f),
            // North & South hearthside viewing lanes (just outside |Z| <= 2.4f hearth aisle, between table bays)
            new Vector2(-3.5f,  2.60f), new Vector2( 3.5f,  2.60f),
            new Vector2(-3.5f, -2.60f), new Vector2( 3.5f, -2.60f),
            // Wide North & South banquet aisles (between feast tables and colonnade/alcoves)
            new Vector2(-12.6f,  5.25f), new Vector2(-10.2f,  5.25f), new Vector2(-6.4f,  5.25f), new Vector2(-3.2f,  5.25f),
            new Vector2(  0.0f,  5.25f), new Vector2(  3.2f,  5.25f), new Vector2( 6.4f,  5.25f), new Vector2(10.2f,  5.25f), new Vector2(12.6f,  5.25f),
            new Vector2(-12.6f, -5.25f), new Vector2(-10.2f, -5.25f), new Vector2(-6.4f, -5.25f), new Vector2(-3.2f, -5.25f),
            new Vector2(  0.0f, -5.25f), new Vector2(  3.2f, -5.25f), new Vector2( 6.4f, -5.25f), new Vector2(10.2f, -5.25f), new Vector2(12.6f, -5.25f),
            // North & South outer stone ambulatories
            new Vector2(-10.5f,  8.15f), new Vector2(-5.5f,  8.15f), new Vector2( 0.0f,  8.15f), new Vector2( 5.5f,  8.15f), new Vector2( 10.5f,  8.15f),
            new Vector2(-10.5f, -8.15f), new Vector2(-5.5f, -8.15f), new Vector2( 0.0f, -8.15f), new Vector2( 5.5f, -8.15f), new Vector2( 10.5f, -8.15f)
        };

        public static bool IsGreatHallBlockedFootprint(float localX, float localZ)
        {
            for (int i = 0; i < GreatHallBlockedFootprints.Length; i++)
            {
                if (GreatHallBlockedFootprints[i].Contains(localX, localZ))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool PushOutOfGreatHallBlockedFootprint(
            float localX,
            float localZ,
            out float safeLocalX,
            out float safeLocalZ)
        {
            safeLocalX = localX;
            safeLocalZ = localZ;
            bool pushedAny = false;

            for (int pass = 0; pass < 3; pass++)
            {
                bool pushedPass = false;
                for (int i = 0; i < GreatHallBlockedFootprints.Length; i++)
                {
                    GreatHallRect2D rect = GreatHallBlockedFootprints[i];
                    if (!rect.Contains(safeLocalX, safeLocalZ))
                    {
                        continue;
                    }

                    const float margin = 0.18f;
                    float distLeft = (safeLocalX - rect.MinX) + margin;
                    float distRight = (rect.MaxX - safeLocalX) + margin;
                    float distDown = (safeLocalZ - rect.MinZ) + margin;
                    float distUp = (rect.MaxZ - safeLocalZ) + margin;

                    float best = distDown;
                    int dir = 2; // -Z
                    if (distUp < best) { best = distUp; dir = 3; } // +Z
                    if (distLeft < best) { best = distLeft; dir = 0; } // -X
                    if (distRight < best) { dir = 1; } // +X

                    switch (dir)
                    {
                        case 0: safeLocalX = rect.MinX - margin; break;
                        case 1: safeLocalX = rect.MaxX + margin; break;
                        case 2: safeLocalZ = rect.MinZ - margin; break;
                        default: safeLocalZ = rect.MaxZ + margin; break;
                    }

                    safeLocalX = Mathf.Clamp(safeLocalX, -GreatHallInteriorHalfX, GreatHallInteriorHalfX);
                    safeLocalZ = Mathf.Clamp(safeLocalZ, -GreatHallInteriorHalfZ, GreatHallInteriorHalfZ);
                    pushedAny = true;
                    pushedPass = true;
                }

                if (!pushedPass)
                {
                    break;
                }
            }

            return pushedAny;
        }

        private static bool IsActiveArenaVikingGreatHall()
        {
            string activeName = PropHuntState.ActiveArenaName;
            if (string.IsNullOrWhiteSpace(activeName))
            {
                return false;
            }

            string normalized = activeName.Trim()
                .Replace(" ", string.Empty)
                .Replace("_", string.Empty)
                .Replace("-", string.Empty);
            return string.Equals(normalized, "VikingGreatHall", StringComparison.OrdinalIgnoreCase);
        }

        private static readonly Color[] VariantTunicColors =
        {
            new Color(0.28f, 0.22f, 0.20f, 1f),
            new Color(0.20f, 0.25f, 0.32f, 1f),
            new Color(0.29f, 0.24f, 0.18f, 1f),
            new Color(0.36f, 0.24f, 0.16f, 1f),
            new Color(0.26f, 0.19f, 0.30f, 1f),
            new Color(0.27f, 0.28f, 0.25f, 1f)
        };

        private static readonly GuessWhoSimulation ServerSim = new GuessWhoSimulation();
        private static readonly ZPackage _reusableNpcSyncPkg = new ZPackage();
        private static readonly List<GuessWhoVec3> ScratchFloorWaypoints = new List<GuessWhoVec3>(64);
        private static readonly List<GuessWhoVec3> ScratchClaimedPatrolTargets = new List<GuessWhoVec3>(GuessWhoSimulation.MaxNpcCount);
        private static readonly List<GuessWhoPoiNode> ScratchAmbientPois = new List<GuessWhoPoiNode>(48);
        private static readonly List<Vector3> ScratchUnitySeekerPositions = new List<Vector3>(16);
        private static readonly List<GuessWhoVec3> ScratchSimSeekerPositions = new List<GuessWhoVec3>(16);
        private static readonly List<(float X, float Y, float Z, float Vx, float Vz)> ScratchExternalActors =
            new List<(float X, float Y, float Z, float Vx, float Vz)>(32);
        private static readonly Dictionary<long, Vector3> LastExternalPlayerPos = new Dictionary<long, Vector3>(16);
        private static readonly List<(long Id, GuessWhoVec3 Pos, float Speed)> ScratchSimHiderCandidates =
            new List<(long Id, GuessWhoVec3 Pos, float Speed)>(16);
        private static readonly Dictionary<byte, ClientNpcVisual> ClientNpcs = new Dictionary<byte, ClientNpcVisual>(GuessWhoSimulation.MaxNpcCount);
        private static readonly Dictionary<byte, GroundedNpcNavState> GroundedNpcNavStates =
            new Dictionary<byte, GroundedNpcNavState>(GuessWhoSimulation.MaxNpcCount);
        private static readonly HashSet<byte> ScratchSeenNpcIds = new HashSet<byte>();
        private static readonly List<byte> ScratchRemoveNpcIds = new List<byte>(GuessWhoSimulation.MaxNpcCount);
        private static readonly List<ClientTaskBeacon> ClientTaskBeacons = new List<ClientTaskBeacon>(8);

        internal static readonly SpatialEmoteAntiEchoRegistry ClientEmoteAntiEcho = new SpatialEmoteAntiEchoRegistry();
        internal static Vector3 LastServerScatterPos { get; private set; }
        internal static float LastServerScatterTime { get; private set; } = float.NegativeInfinity;
        internal static float LastServerScatterRadius { get; private set; }
        internal static IReadOnlyList<GuessWhoVec3> ServerWaypoints => ServerSim.Waypoints;
        internal static IReadOnlyList<GuessWhoPoiNode> ServerAmbientPois => ServerSim.AmbientPois;

        // Subtle local-Hider-only warm hearth-amber MaterialPropertyBlock glint for closest [G] Body-Swap villager (<= 5.0m);
        // kept low-intensity & warm-amber (never yellow-green) so dark brown deer-hide cloaks stay visually uniform.
        private static readonly Color BodySwapHighlightEmission = new Color(0.08f, 0.045f, 0.015f, 1.0f);
        private static MaterialPropertyBlock _bodySwapHighlightBlock;
        private static byte _highlightedSwapNpcId;
        private static readonly List<Renderer> _highlightedSwapRenderers = new List<Renderer>(16);
        private static bool _hasClosestSwapVillager;
        private static Vector3 _closestSwapVillagerPos;
        private static float _closestSwapVillagerDist;
        private static bool _hasProximityTaskBeacon;
        private static Vector3 _proximityTaskBeaconPos;
        private const float TaskBeaconProximityGlowRadius = 3.0f;
        private const float HopArcDurationSec = 0.45f;
        private const float HopArcPeakHeightMeters = 0.36f;

        // Subtle Nordic gold runic beacon palette (translucent hammered-gold aura, never garish/opaque neon cyan)
        internal const float BeaconRingWidthMeters = 0.042f;
        internal const float BeaconRingAlpha = 0.42f;
        internal const float BeaconIdleLightIntensity = 0.85f;
        internal const float BeaconNearLightIntensity = 1.35f;
        private static readonly Color NordicGoldBeaconCoreColor = new Color(0.96f, 0.82f, 0.42f, 0.62f);
        private static readonly Color NordicGoldBeaconCoreEmission = new Color(0.68f, 0.50f, 0.16f, 1.0f);
        private static readonly Color NordicGoldBeaconRingMaterialColor = new Color(0.95f, 0.78f, 0.34f, 0.56f);
        private static readonly Color NordicGoldBeaconRingEmission = new Color(0.56f, 0.40f, 0.14f, 1.0f);
        private static readonly Color NordicGoldBeaconRingVertexColor = new Color(1.0f, 0.88f, 0.56f, 0.75f);
        private static readonly Color NordicGoldBeaconLightColor = new Color(1.0f, 0.82f, 0.40f, 1.0f);
        private static readonly Color NordicGoldBeaconParticleStartA = new Color(0.98f, 0.84f, 0.44f, 0.52f);
        private static readonly Color NordicGoldBeaconParticleStartB = new Color(0.88f, 0.68f, 0.26f, 0.28f);

        public static bool TryGetLocalClosestSwapVillager(out Vector3 worldPos, out float distMeters)
        {
            if (_hasClosestSwapVillager)
            {
                worldPos = _closestSwapVillagerPos;
                distMeters = _closestSwapVillagerDist;
                return true;
            }

            worldPos = Vector3.zero;
            distMeters = 0f;
            return false;
        }

        public static bool TryGetLocalProximityTaskBeacon(out Vector3 worldPos)
        {
            if (_hasProximityTaskBeacon)
            {
                worldPos = _proximityTaskBeaconPos;
                return true;
            }

            worldPos = Vector3.zero;
            return false;
        }

        private static readonly List<Vector3> CachedClientBenches = new List<Vector3>(24);
        private static readonly List<Vector3> CachedClientWorkbenches = new List<Vector3>(24);
        private static readonly List<Fireplace> CachedClientFireplaces = new List<Fireplace>(16);
        private static float _nextClientPoiCacheRefreshTime;

        // Verified Valheim 1.0 natural standing social emotes (zero floor-lying poses; never uses "clap" or "relax").
        internal static readonly string[] SocialEmoteNames =
        {
            "emote_cheer",
            "emote_wave",
            "emote_toast",
            "emote_point",
            "emote_thumbsup",
            "emote_challenge"
        };

        // Verified Valheim 1.0 standing hearthside emotes (never lies flat via "emote_relax" on open hall walkways).
        internal static readonly string[] HearthEmoteNames =
        {
            "emote_toast",
            "emote_cheer",
            "emote_thumbsup"
        };

        // Verified Valheim 1.0 inspect-task emote variety (zero "clap").
        internal static readonly string[] InspectTaskEmoteNames =
        {
            "emote_point",
            "emote_shrug",
            "emote_thumbsup",
            "emote_kneel"
        };

        internal static float ComputeJitteredHammerSwingInterval(int actorSeed, int swingIndex)
        {
            // Deterministic varied hammer cadence in [0.95, 1.32] seconds so workers never swing in unison.
            int hash = Math.Abs(actorSeed * 29 + swingIndex * 13 + 7);
            float t = (hash % 38) / 37f;
            return HammerSwingIntervalMinSec + t * (HammerSwingIntervalMaxSec - HammerSwingIntervalMinSec);
        }

        public static Action<List<Vector3>> PopulateServerSeekerPositions;

        private static float _serverSyncAccum;
        private static float _serverArenaRadius = 24f;
        private static float _beaconAnimPhase;

        private static Material[] _variantCloakMaterials;
        private static Material[] _variantTunicMaterials;
        private static Material _matBeaconCore;
        private static Material _matBeaconRing;

        public static event Action OnLocalRequestGuessWhoSwap;
        public static event Action<byte> OnLocalHitGuessWhoNpc;
        public static event Action OnLocalRequestGuessWhoTask;

        public static bool IsServerRoundActive => ServerSim.IsInitialized;
        public static IReadOnlyList<GuessWhoNpcState> ServerNpcs => ServerSim.Npcs;

        public static Color GetVariantCloakColor(byte variantId)
        {
            return VariantCloakColors[variantId % VariantCloakColors.Length];
        }

        public static Color GetVariantTunicColor(byte variantId)
        {
            return VariantTunicColors[variantId % VariantTunicColors.Length];
        }

        public static string GetGuessWhoNpcCapeItem(byte variantId)
        {
            return GuessWhoNpcCapePalette[variantId % GuessWhoNpcCapePalette.Length];
        }

        public static void RequestLocalBodySwap()
        {
            OnLocalRequestGuessWhoSwap?.Invoke();
        }

        public static void RequestLocalTaskComplete()
        {
            OnLocalRequestGuessWhoTask?.Invoke();
        }

        public static void NotifyLocalHitGuessWhoNpc(byte npcId)
        {
            if (npcId != 0)
            {
                OnLocalHitGuessWhoNpc?.Invoke(npcId);
            }
        }

        // -----------------------------------------------------------------
        // Server Authority API
        // -----------------------------------------------------------------

        public static void StartRoundServer(
            Vector3 arenaCenter,
            float arenaRadius,
            IReadOnlyList<Vector3> floorWaypoints,
            IReadOnlyList<long> hiderPlayerIds,
            int npcCount = 0,
            int tasksPerHider = 0,
            int seed = 0)
        {
            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            int effectiveNpcCount = npcCount > 0 ? npcCount : balance.GuessWhoDefaultNpcCount;
            int effectiveTasksPerHider = tasksPerHider > 0 ? tasksPerHider : balance.GuessWhoTaskCount;

            bool isGrounded = arenaCenter.y < PropHuntState.SkyArenaMinAltitudeY;
            bool isGreatHall = IsActiveArenaVikingGreatHall();

            ScratchFloorWaypoints.Clear();
            if (floorWaypoints != null && floorWaypoints.Count > 0)
            {
                for (int i = 0; i < floorWaypoints.Count; i++)
                {
                    Vector3 rawWp = floorWaypoints[i];
                    if (isGrounded &&
                        GroundedArenaLocator.TrySampleGroundHeight(rawWp, out float rawY) &&
                        rawY < GroundedArenaLocator.BotWaterAvoidanceY)
                    {
                        continue;
                    }

                    if (isGreatHall && IsGreatHallBlockedFootprint(rawWp.x - arenaCenter.x, rawWp.z - arenaCenter.z))
                    {
                        continue;
                    }

                    Vector3 wp = SnapToArenaFloor(rawWp, arenaCenter.y);
                    GuessWhoVec3 simWp = ToSimVec(wp);
                    if (isGreatHall && IsWithinHorizontalDistanceOfAny(simWp, ScratchFloorWaypoints, GreatHallMinNpcSeparationSq))
                    {
                        continue;
                    }

                    ScratchFloorWaypoints.Add(simWp);
                }
            }

            if (isGreatHall)
            {
                for (int i = 0; i < CuratedGreatHallWaypointsXZ.Length; i++)
                {
                    Vector2 localXz = CuratedGreatHallWaypointsXZ[i];
                    if (IsGreatHallBlockedFootprint(localXz.x, localXz.y))
                    {
                        continue;
                    }

                    Vector3 raw = new Vector3(arenaCenter.x + localXz.x, arenaCenter.y, arenaCenter.z + localXz.y);
                    GuessWhoVec3 simWp = ToSimVec(SnapToArenaFloor(raw, arenaCenter.y));
                    if (IsWithinHorizontalDistanceOfAny(simWp, ScratchFloorWaypoints, GreatHallMinNpcSeparationSq))
                    {
                        continue;
                    }

                    ScratchFloorWaypoints.Add(simWp);
                }
            }

            if (ScratchFloorWaypoints.Count < 16)
            {
                float safeRadius = Mathf.Max(8f, arenaRadius * 0.76f);
                const int ringOuterCount = 16;
                const int ringInnerCount = 10;

                for (int i = 0; i < ringOuterCount; i++)
                {
                    float angle = (i / (float)ringOuterCount) * Mathf.PI * 2f;
                    Vector3 raw = new Vector3(
                        arenaCenter.x + Mathf.Cos(angle) * safeRadius,
                        arenaCenter.y,
                        arenaCenter.z + Mathf.Sin(angle) * safeRadius);
                    if (isGrounded &&
                        GroundedArenaLocator.TrySampleGroundHeight(raw, out float rawY) &&
                        rawY < GroundedArenaLocator.BotWaterAvoidanceY)
                    {
                        continue;
                    }

                    if (isGreatHall && IsGreatHallBlockedFootprint(raw.x - arenaCenter.x, raw.z - arenaCenter.z))
                    {
                        continue;
                    }

                    GuessWhoVec3 simWp = ToSimVec(SnapToArenaFloor(raw, arenaCenter.y));
                    if (isGreatHall && IsWithinHorizontalDistanceOfAny(simWp, ScratchFloorWaypoints, GreatHallMinNpcSeparationSq))
                    {
                        continue;
                    }

                    ScratchFloorWaypoints.Add(simWp);
                }

                for (int i = 0; i < ringInnerCount; i++)
                {
                    float angle = ((i + 0.5f) / ringInnerCount) * Mathf.PI * 2f;
                    float dist = safeRadius * 0.45f;
                    Vector3 raw = new Vector3(
                        arenaCenter.x + Mathf.Cos(angle) * dist,
                        arenaCenter.y,
                        arenaCenter.z + Mathf.Sin(angle) * dist);
                    if (isGrounded &&
                        GroundedArenaLocator.TrySampleGroundHeight(raw, out float rawY) &&
                        rawY < GroundedArenaLocator.BotWaterAvoidanceY)
                    {
                        continue;
                    }

                    if (isGreatHall && IsGreatHallBlockedFootprint(raw.x - arenaCenter.x, raw.z - arenaCenter.z))
                    {
                        continue;
                    }

                    GuessWhoVec3 simWp = ToSimVec(SnapToArenaFloor(raw, arenaCenter.y));
                    if (isGreatHall && IsWithinHorizontalDistanceOfAny(simWp, ScratchFloorWaypoints, GreatHallMinNpcSeparationSq))
                    {
                        continue;
                    }

                    ScratchFloorWaypoints.Add(simWp);
                }

                if (ScratchFloorWaypoints.Count == 0)
                {
                    Vector3 fallbackPos = isGreatHall
                        ? new Vector3(arenaCenter.x - 10.2f, arenaCenter.y, arenaCenter.z + 5.25f)
                        : arenaCenter;
                    ScratchFloorWaypoints.Add(ToSimVec(SnapToArenaFloor(fallbackPos, arenaCenter.y)));
                }
            }

            GroundedNpcNavStates.Clear();
            _serverArenaRadius = Mathf.Max(8f, arenaRadius);
            ServerSim.Initialize(ScratchFloorWaypoints, effectiveNpcCount, hiderPlayerIds, effectiveTasksPerHider, seed);
            CollectServerAmbientPois(arenaCenter, arenaRadius);
            ServerSim.SetAmbientPois(ScratchAmbientPois);
            if (isGreatHall)
            {
                EnforceGreatHallSpawnSeparation(arenaCenter);
                EnforceGreatHallPatrolTargetSeparation(arenaCenter);
            }
            _serverSyncAccum = SyncIntervalSec; // Force immediate initial snapshot on first tick.
        }

        public static bool TickServer(float dt, float nowTime, out ZPackage snapshotPkg)
        {
            ScratchUnitySeekerPositions.Clear();
            PopulateServerSeekerPositions?.Invoke(ScratchUnitySeekerPositions);
            return TickServer(dt, nowTime, ScratchUnitySeekerPositions, out snapshotPkg);
        }

        public static bool TickServer(
            float dt,
            float nowTime,
            IReadOnlyList<Vector3> seekerPositions,
            out ZPackage snapshotPkg)
        {
            snapshotPkg = null;
            if (!ServerSim.IsInitialized || dt <= 0f)
            {
                return false;
            }

            ScratchSimSeekerPositions.Clear();
            if (seekerPositions != null)
            {
                for (int i = 0; i < seekerPositions.Count; i++)
                {
                    ScratchSimSeekerPositions.Add(ToSimVec(seekerPositions[i]));
                }
            }

            bool isGrounded = PropHuntState.ArenaOrigin.y < PropHuntState.SkyArenaMinAltitudeY;
            CaptureGroundedNpcPreTickPositions();

            PopulateServerExternalActors(dt);
            ServerSim.Tick(dt, nowTime, ScratchSimSeekerPositions, ScratchExternalActors);

            bool isGreatHall = IsActiveArenaVikingGreatHall();
            Vector3 arenaOrigin = PropHuntState.ArenaOrigin;
            if (isGreatHall)
            {
                EnforceGreatHallPatrolTargetSeparation(arenaOrigin);
            }
            else
            {
                EnforceGeneralPatrolTargetSeparation();
            }

            // Apply corridor routing, 3-ray whisker avoidance, stuck-unwedge, and floor snapping across ALL arenas.
            if (isGrounded)
            {
                ApplyGroundedNpcNavigation(dt, nowTime);
            }
            else
            {
                ApplySkyNpcNavigation(dt, nowTime);
                SnapSkyHallNpcsToFloor();
            }

            if (isGreatHall)
            {
                EnforceGreatHallRuntimeNpcSeparation(arenaOrigin, isGrounded);
            }
            else
            {
                EnforceGeneralRuntimeNpcSeparation(arenaOrigin, isGrounded);
            }

            _serverSyncAccum += dt;
            if (_serverSyncAccum < SyncIntervalSec)
            {
                return false;
            }

            _serverSyncAccum = 0f;
            _reusableNpcSyncPkg.Clear();
            WriteNpcSyncPackageServer(_reusableNpcSyncPkg);
            snapshotPkg = _reusableNpcSyncPkg;
            return true;
        }

        public static bool TryPickAiSeekerGuessWhoTargetServer(
            Vector3 seekerPos,
            float visionRange,
            IReadOnlyList<(long Id, Vector3 Pos, float Speed)> humanHiders,
            out bool isNpcTarget,
            out byte npcId,
            out long hiderId,
            out Vector3 targetPos)
        {
            isNpcTarget = false;
            npcId = 0;
            hiderId = 0L;
            targetPos = Vector3.zero;

            if (!ServerSim.IsInitialized)
            {
                return false;
            }

            ScratchSimHiderCandidates.Clear();
            if (humanHiders != null)
            {
                for (int i = 0; i < humanHiders.Count; i++)
                {
                    var entry = humanHiders[i];
                    ScratchSimHiderCandidates.Add((entry.Id, ToSimVec(entry.Pos), entry.Speed));
                }
            }

            bool found = ServerSim.EvaluateSeekerSuspicionTarget(
                ToSimVec(seekerPos),
                visionRange,
                ScratchSimHiderCandidates,
                Time.realtimeSinceStartup,
                out isNpcTarget,
                out npcId,
                out hiderId,
                out GuessWhoVec3 simTarget);

            if (found)
            {
                targetPos = ToUnityVec(simTarget);
            }

            return found;
        }

        public static void MarkNpcClearedForAiSeekerServer(byte npcId, float nowTime, float durationSec = 10.0f)
        {
            if (ServerSim.IsInitialized && npcId != 0)
            {
                ServerSim.MarkNpcClearedForAiSeeker(npcId, nowTime, durationSec);
            }
        }

        public static void CopyServerHiderVariants(Dictionary<long, byte> destination)
        {
            ServerSim.CopyHiderVariants(destination);
        }

        public static ZPackage BuildNpcSyncPackageServer()
        {
            _reusableNpcSyncPkg.Clear();
            WriteNpcSyncPackageServer(_reusableNpcSyncPkg);
            return _reusableNpcSyncPkg;
        }

        public static void WriteNpcSyncPackageServer(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            int count = ServerSim.IsInitialized ? Mathf.Min(npcs.Count, byte.MaxValue) : 0;
            pkg.Write((byte)count);

            for (int i = 0; i < count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                byte packedVariantState = (byte)((npc.VariantId & 0x0F) | (((byte)npc.AnimState & 0x0F) << 4));
                byte quantizedYaw = (byte)Mathf.RoundToInt(Mathf.Repeat(npc.YawDeg, 360f) * (255f / 360f));

                pkg.Write(npc.Id);
                pkg.Write(packedVariantState);
                pkg.Write(npc.Position.X);
                pkg.Write(npc.Position.Y);
                pkg.Write(npc.Position.Z);
                pkg.Write(quantizedYaw);
            }
        }

        public static void WriteHiderTasksPackageServer(ZPackage pkg, long hiderPlayerId)
        {
            if (pkg == null)
            {
                return;
            }

            byte variantId = ServerSim.GetHiderVariant(hiderPlayerId);
            IReadOnlyList<GuessWhoTaskNode> tasks = ServerSim.GetTasksForHider(hiderPlayerId);
            int count = Mathf.Min(tasks.Count, byte.MaxValue);

            pkg.Write(variantId);
            pkg.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                GuessWhoTaskNode node = tasks[i];
                pkg.Write(node.TaskIndex);
                pkg.Write(node.Position.X);
                pkg.Write(node.Position.Y);
                pkg.Write(node.Position.Z);
                pkg.Write(node.Completed);
            }
        }

        public static void ResetServer()
        {
            ServerSim.Reset();
            GroundedNpcNavStates.Clear();
            LastExternalPlayerPos.Clear();
            ScratchExternalActors.Clear();
            LastServerScatterPos = Vector3.zero;
            LastServerScatterTime = float.NegativeInfinity;
            LastServerScatterRadius = 0f;
            _serverArenaRadius = 24f;
            _serverSyncAccum = 0f;
            _reusableNpcSyncPkg.Clear();
            ScratchFloorWaypoints.Clear();
            ScratchClaimedPatrolTargets.Clear();
            ScratchAmbientPois.Clear();
        }

        internal static bool TryBotBodySwapWithNearestNpcServer(
            int hiderBotId,
            Vector3 botPos,
            byte currentVariantId,
            float maxRange,
            out Vector3 newBotPos,
            out byte newVariantId)
        {
            newBotPos = botPos;
            newVariantId = currentVariantId;
            if (!ServerSim.IsInitialized || maxRange <= 0f)
            {
                return false;
            }

            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            float maxRangeSq = maxRange * maxRange;
            GuessWhoNpcState nearest = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                if (Mathf.Abs(npc.Position.Y - botPos.y) > 3.2f)
                {
                    continue;
                }

                float dx = npc.Position.X - botPos.x;
                float dz = npc.Position.Z - botPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= maxRangeSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = npc;
                }
            }

            if (nearest == null)
            {
                return false;
            }

            newBotPos = ToUnityVec(nearest.Position);
            newVariantId = nearest.VariantId;

            nearest.Position = ToSimVec(botPos);
            nearest.VariantId = (byte)(currentVariantId % GuessWhoSimulation.VariantCount);
            nearest.IsTurning = false;
            nearest.HasScatterDir = false;
            nearest.SocialPartnerId = 0;
            nearest.TargetAmbientPoiIndex = -1;
            nearest.AnimState = GuessWhoNpcAnimState.Walk;
            nearest.CurrentSpeed = GuessWhoSimulation.NormalStrollSpeed;
            nearest.StateTimer = 0f;
            if (ServerSim.Waypoints.Count > 1)
            {
                int wpCount = ServerSim.Waypoints.Count;
                nearest.TargetWaypointIndex = (nearest.TargetWaypointIndex + 1 + ((hiderBotId + nearest.Id) % (wpCount - 1))) % wpCount;
            }

            if (GroundedNpcNavStates.TryGetValue(nearest.Id, out GroundedNpcNavState nav))
            {
                nav.PrevPosition = botPos;
                nav.StuckAnchorPos = botPos;
                nav.StuckWindowTimer = 0f;
            }

            return true;
        }

        public static bool TryHandleBodySwapServer(
            long hiderPlayerId,
            Vector3 hiderPos,
            float nowTime,
            out byte swappedNpcId,
            out Vector3 newHiderPos,
            out byte newVariantId,
            out float cooldownRemaining)
        {
            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            bool swapped = ServerSim.TryBodySwap(
                hiderPlayerId,
                ToSimVec(hiderPos),
                nowTime,
                balance.GuessWhoBodySwapRangeMeters,
                balance.GuessWhoBodySwapCooldownSec,
                out swappedNpcId,
                out GuessWhoVec3 simNewPos,
                out newVariantId,
                out cooldownRemaining);

            newHiderPos = ToUnityVec(simNewPos);
            return swapped;
        }

        public static bool TryHandleTaskInteractServer(
            long hiderPlayerId,
            Vector3 hiderPos,
            out int completedCount,
            out int totalCount)
        {
            return ServerSim.TryCompleteNearbyTask(
                hiderPlayerId,
                ToSimVec(hiderPos),
                GuessWhoSimulation.DefaultInteractRadius,
                out completedCount,
                out totalCount);
        }

        public static bool TryHandleSeekerNpcHitServer(
            byte npcId,
            Vector3 impactPos,
            float nowTime,
            out int startledCount)
        {
            startledCount = 0;
            if (!ServerSim.IsInitialized)
            {
                return false;
            }

            bool matchedNpc = false;
            Vector3 scatterCenter = impactPos;
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;

            if (npcId != 0)
            {
                for (int i = 0; i < npcs.Count; i++)
                {
                    if (npcs[i].Id == npcId)
                    {
                        matchedNpc = true;
                        scatterCenter = ToUnityVec(npcs[i].Position);
                        break;
                    }
                }
            }

            if (!matchedNpc &&
                ServerSim.TryFindNearestNpcAt(ToSimVec(impactPos), 2.5f, out byte nearestId, out GuessWhoVec3 nearestPos) &&
                nearestId != 0)
            {
                matchedNpc = true;
                scatterCenter = ToUnityVec(nearestPos);
            }

            if (!matchedNpc)
            {
                return false;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            LastServerScatterPos = scatterCenter;
            LastServerScatterTime = Time.unscaledTime;
            LastServerScatterRadius = balance.GuessWhoScatterRadiusMeters;
            startledCount = ServerSim.TriggerScatter(
                ToSimVec(scatterCenter),
                nowTime,
                balance.GuessWhoScatterRadiusMeters,
                balance.GuessWhoScatterDurationSec);
            return true;
        }

        public static int TriggerScatterServer(Vector3 impactPos, float nowTime)
        {
            if (!ServerSim.IsInitialized)
            {
                return 0;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            LastServerScatterPos = impactPos;
            LastServerScatterTime = Time.unscaledTime;
            LastServerScatterRadius = balance.GuessWhoScatterRadiusMeters;
            return ServerSim.TriggerScatter(
                ToSimVec(impactPos),
                nowTime,
                balance.GuessWhoScatterRadiusMeters,
                balance.GuessWhoScatterDurationSec);
        }

        public static IReadOnlyList<GuessWhoTaskNode> GetServerTasksForHider(long hiderPlayerId)
        {
            return ServerSim.GetTasksForHider(hiderPlayerId);
        }

        public static byte GetServerHiderVariant(long hiderPlayerId)
        {
            return ServerSim.GetHiderVariant(hiderPlayerId);
        }

        // -----------------------------------------------------------------
        // Client Sync, 60+ FPS Visuals, Beacons & Hit Detection
        // -----------------------------------------------------------------

        public static void ApplyNpcSyncClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0 || GUIManager.IsHeadless())
            {
                return;
            }

            if (pkg.GetPos() >= pkg.Size())
            {
                return;
            }

            byte count = pkg.ReadByte();
            if (count == 0)
            {
                ClearClientNpcVisualsOnly();
                return;
            }

            ScratchSeenNpcIds.Clear();
            float nowSync = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                if (pkg.GetPos() + 15 > pkg.Size())
                {
                    break;
                }

                byte id = pkg.ReadByte();
                byte packedVariantState = pkg.ReadByte();
                float x = pkg.ReadSingle();
                float y = pkg.ReadSingle();
                float z = pkg.ReadSingle();
                byte quantizedYaw = pkg.ReadByte();

                byte variantId = (byte)((packedVariantState & 0x0F) % GuessWhoSimulation.VariantCount);
                GuessWhoNpcAnimState animState = (GuessWhoNpcAnimState)((packedVariantState >> 4) & 0x0F);
                float yawDeg = quantizedYaw * (360f / 255f);
                Vector3 pos = SnapClientNpcPositionToFloor(new Vector3(x, y, z));

                ScratchSeenNpcIds.Add(id);

                if (!ClientNpcs.TryGetValue(id, out ClientNpcVisual vis) || vis == null || vis.Root == null)
                {
                    VikingVisualCloneFactory.ClonedVikingVisual vikingVisual =
                        VikingVisualCloneFactory.CreateVillagerClone(variantId, null, actorSeed: id);
                    ApplyGuessWhoNpcCapeOverride(vikingVisual, variantId);
                    VillagerVisualRig fallbackRig = null;
                    if (vikingVisual == null || vikingVisual.Root == null)
                    {
                        fallbackRig = CreateVillagerVisualRig($"PH_GuessWhoNpc_{id}", variantId, null);
                    }

                    GameObject rootObj = vikingVisual != null && vikingVisual.Root != null
                        ? vikingVisual.Root
                        : fallbackRig.Root;
                    rootObj.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));

                    vis = new ClientNpcVisual
                    {
                        Id = id,
                        VariantId = variantId,
                        VikingVisual = vikingVisual,
                        Rig = fallbackRig,
                        TargetPos = pos,
                        PredictedPos = pos,
                        Velocity = Vector3.zero,
                        LastSyncTime = nowSync,
                        TargetYaw = yawDeg,
                        AnimState = animState,
                        LastAnimState = animState,
                        AnimPhase = (id * 0.73f) % (Mathf.PI * 2f),
                        NextEmoteTime = 0f,
                        EmoteCycle = id % SocialEmoteNames.Length
                    };
                    ClientNpcs[id] = vis;
                }
                else
                {
                    if (vis.VariantId != variantId)
                    {
                        vis.VariantId = variantId;
                        if (vis.VikingVisual != null && vis.VikingVisual.Root != null)
                        {
                            VikingVisualCloneFactory.ApplyVillagerVariant(vis.VikingVisual, variantId);
                            ApplyGuessWhoNpcCapeOverride(vis.VikingVisual, variantId);
                        }
                        else if (vis.Rig != null)
                        {
                            ApplyVariantColorsToRig(vis.Rig, variantId);
                        }
                    }

                    float syncDt = Mathf.Clamp(nowSync - vis.LastSyncTime, 0.04f, 0.35f);
                    Vector3 syncDelta = pos - vis.TargetPos;
                    syncDelta.y = 0f;

                    // Snap immediately on Body-Swap teleports instead of interpolating across the arena.
                    if ((vis.Root.transform.position - pos).sqrMagnitude >= TeleportSnapDistSq)
                    {
                        vis.Root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
                        vis.PredictedPos = pos;
                        vis.Velocity = Vector3.zero;
                    }
                    else
                    {
                        bool isMovingState = animState == GuessWhoNpcAnimState.Walk ||
                                             animState == GuessWhoNpcAnimState.JogBurst ||
                                             animState == GuessWhoNpcAnimState.Hop ||
                                             animState == GuessWhoNpcAnimState.Scatter;
                        if (isMovingState && syncDelta.sqrMagnitude > 0.0004f)
                        {
                            Vector3 estVel = syncDelta / syncDt;
                            float maxSpeed = GuessWhoSimulation.ScatterSpeed * 1.25f;
                            if (estVel.sqrMagnitude > maxSpeed * maxSpeed)
                            {
                                estVel = estVel.normalized * maxSpeed;
                            }

                            vis.Velocity = Vector3.Lerp(vis.Velocity, estVel, 0.65f);
                        }
                        else
                        {
                            vis.Velocity = Vector3.zero;
                        }

                        vis.PredictedPos = pos;
                    }

                    vis.LastSyncTime = nowSync;
                    vis.TargetPos = pos;
                    vis.TargetYaw = yawDeg;
                    vis.AnimState = animState;
                }
            }

            ScratchRemoveNpcIds.Clear();
            foreach (KeyValuePair<byte, ClientNpcVisual> kvp in ClientNpcs)
            {
                if (!ScratchSeenNpcIds.Contains(kvp.Key))
                {
                    ScratchRemoveNpcIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < ScratchRemoveNpcIds.Count; i++)
            {
                byte removeId = ScratchRemoveNpcIds[i];
                if (ClientNpcs.TryGetValue(removeId, out ClientNpcVisual vis) && vis?.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }

                ClientNpcs.Remove(removeId);
            }

            ScratchRemoveNpcIds.Clear();
            ScratchSeenNpcIds.Clear();
        }

        public static void ApplyHiderTasksClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            if (pkg.GetPos() + 2 > pkg.Size())
            {
                return;
            }

            byte variantId = (byte)(pkg.ReadByte() % GuessWhoSimulation.VariantCount);
            byte count = pkg.ReadByte();

            var parsed = new List<GuessWhoTaskNode>(count);
            for (int i = 0; i < count; i++)
            {
                if (pkg.GetPos() + 17 > pkg.Size())
                {
                    break;
                }

                int taskIndex = pkg.ReadInt();
                float x = pkg.ReadSingle();
                float y = pkg.ReadSingle();
                float z = pkg.ReadSingle();
                bool completed = pkg.ReadBool();
                parsed.Add(new GuessWhoTaskNode
                {
                    TaskIndex = taskIndex,
                    Position = new GuessWhoVec3(x, y, z),
                    Completed = completed
                });
            }

            SetLocalTasksClient(parsed, variantId);
        }

        public static void SetLocalTasksClient(IReadOnlyList<GuessWhoTaskNode> tasks, byte variantId)
        {
            byte clampedVariant = (byte)(variantId % GuessWhoSimulation.VariantCount);
            PropHuntState.LocalGuessWhoVariantId = clampedVariant;

            ClearClientTaskBeaconsOnly();

            int completed = 0;
            int total = tasks != null ? tasks.Count : 0;
            bool canRenderBeacons = !GUIManager.IsHeadless();

            if (tasks != null)
            {
                for (int i = 0; i < tasks.Count; i++)
                {
                    GuessWhoTaskNode node = tasks[i];
                    if (node == null)
                    {
                        continue;
                    }

                    if (node.Completed)
                    {
                        completed++;
                    }

                    Vector3 worldPos = ToUnityVec(node.Position);
                    GameObject root = null;
                    Transform crystal = null;
                    Light auraLight = null;
                    if (canRenderBeacons)
                    {
                        root = CreateTaskBeaconVisual(node.TaskIndex, worldPos, out crystal, out auraLight);
                    }

                    ClientTaskBeacons.Add(new ClientTaskBeacon
                    {
                        TaskIndex = node.TaskIndex,
                        Position = worldPos,
                        Completed = node.Completed,
                        Root = root,
                        CrystalTransform = crystal,
                        AuraLight = auraLight
                    });
                }
            }

            PropHuntState.LocalGuessWhoTasksCompleted = completed;
            PropHuntState.LocalGuessWhoTasksTotal = total;
            UpdateBeaconVisibility();
        }

        public static bool HasNearbyUncompletedTaskBeacon(
            Vector3 worldPos,
            float interactRadius = GuessWhoSimulation.DefaultInteractRadius)
        {
            if (ClientTaskBeacons.Count == 0 || interactRadius <= 0f)
            {
                return false;
            }

            float radiusSq = interactRadius * interactRadius;
            for (int i = 0; i < ClientTaskBeacons.Count; i++)
            {
                ClientTaskBeacon beacon = ClientTaskBeacons[i];
                if (beacon == null || beacon.Completed)
                {
                    continue;
                }

                if (Mathf.Abs(beacon.Position.y - worldPos.y) > 3.2f)
                {
                    continue;
                }

                if (HorizontalDistSq(beacon.Position, worldPos) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        public static void TickClient(float dt)
        {
            if (GUIManager.IsHeadless() || dt <= 0f)
            {
                return;
            }

            float safeDt = Mathf.Min(dt, 0.25f);

            if (PropHuntState.LocalGuessWhoSwapCooldownRemaining > 0f)
            {
                PropHuntState.LocalGuessWhoSwapCooldownRemaining = Mathf.Max(
                    0f,
                    PropHuntState.LocalGuessWhoSwapCooldownRemaining - safeDt);
            }

            if (ClientNpcs.Count > 0)
            {
                float yawLerp = Mathf.Clamp01(safeDt * 15f);
                float nowUnscaled = Time.unscaledTime;

                Player localPlayer = Player.m_localPlayer;
                bool canHighlightSwapVillager =
                    localPlayer != null &&
                    !localPlayer.IsDead() &&
                    PropHuntState.IsRoundActive &&
                    PropHuntState.CurrentMode == MatchMode.GuessWho &&
                    PropHuntState.IsLocalHider &&
                    PropHuntState.IsAlive(localPlayer);
                Vector3 localPos = canHighlightSwapVillager ? localPlayer.transform.position : Vector3.zero;
                float swapRangeSq = GuessWhoSimulation.DefaultBodySwapRangeMeters * GuessWhoSimulation.DefaultBodySwapRangeMeters;
                ClientNpcVisual closestSwapVis = null;
                float closestSwapDistSq = swapRangeSq;

                foreach (ClientNpcVisual vis in ClientNpcs.Values)
                {
                    GameObject rootObj = vis != null ? vis.Root : null;
                    if (vis == null || rootObj == null)
                    {
                        continue;
                    }

                    Transform rootTf = rootObj.transform;
                    Vector3 prevPos = rootTf.position;
                    float prevYaw = rootTf.eulerAngles.y;

                    bool stateEntered = vis.AnimState != vis.LastAnimState;
                    GuessWhoNpcAnimState previousState = vis.LastAnimState;
                    vis.LastAnimState = vis.AnimState;

                    // Constant-velocity dead-reckoning smoothing (eliminates 10 Hz exponential Lerp speed pulsing)
                    float extrapAge = Mathf.Clamp(nowUnscaled - vis.LastSyncTime, 0f, 0.14f);
                    Vector3 deadReckoned = vis.TargetPos + vis.Velocity * extrapAge;
                    Vector3 planarErr = new Vector3(deadReckoned.x - prevPos.x, 0f, deadReckoned.z - prevPos.z);
                    float errDist = planarErr.magnitude;
                    float baseSpeed = vis.Velocity.magnitude;
                    float maxStep = Mathf.Max(baseSpeed + errDist * 6.5f, GuessWhoSimulation.NormalStrollSpeed * 1.1f) * safeDt;
                    Vector3 nextPos;
                    if (errDist <= maxStep || errDist < 0.002f)
                    {
                        nextPos = new Vector3(deadReckoned.x, prevPos.y, deadReckoned.z);
                    }
                    else
                    {
                        Vector3 stepVec = planarErr * (maxStep / errDist);
                        nextPos = new Vector3(prevPos.x + stepVec.x, prevPos.y, prevPos.z + stepVec.z);
                    }

                    nextPos = SnapClientNpcPositionToFloor(nextPos);

                    // Real parabolic vertical Hop jump arc (0.36m peak over 0.45s)
                    if (vis.AnimState == GuessWhoNpcAnimState.Hop)
                    {
                        if (stateEntered)
                        {
                            vis.HopElapsed = 0f;
                        }
                        else
                        {
                            vis.HopElapsed += safeDt;
                        }

                        float u = Mathf.Clamp01(vis.HopElapsed / HopArcDurationSec);
                        float hopArcY = 4f * u * (1f - u) * HopArcPeakHeightMeters;
                        nextPos.y += hopArcY;
                    }
                    else
                    {
                        vis.HopElapsed = 0f;
                    }

                    rootTf.position = nextPos;

                    float nextYaw = Mathf.LerpAngle(prevYaw, vis.TargetYaw, yawLerp);
                    rootTf.rotation = Quaternion.Euler(0f, nextYaw, 0f);

                    Vector3 planarDelta = new Vector3(nextPos.x - prevPos.x, 0f, nextPos.z - prevPos.z);
                    Vector3 planarVel = planarDelta / Mathf.Max(0.001f, safeDt);
                    float horizSpeed = planarVel.magnitude;
                    float forwardSpeed = Vector3.Dot(planarVel, rootTf.forward);
                    float sidewaySpeed = Vector3.Dot(planarVel, rootTf.right);
                    float turnSpeed = Mathf.DeltaAngle(prevYaw, nextYaw) * Mathf.Deg2Rad / Mathf.Max(0.001f, safeDt);

                    if (canHighlightSwapVillager && Mathf.Abs(nextPos.y - localPos.y) <= 3.2f)
                    {
                        float dSq = HorizontalDistSq(nextPos, localPos);
                        if (dSq <= closestSwapDistSq)
                        {
                            closestSwapDistSq = dSq;
                            closestSwapVis = vis;
                        }
                    }

                    // Clear any looping seated/hearth emote cleanly when transitioning out of an ambient posture.
                    if (stateEntered &&
                        (previousState == GuessWhoNpcAnimState.SitBench ||
                         previousState == GuessWhoNpcAnimState.WarmHearth ||
                         previousState == GuessWhoNpcAnimState.SocialChat ||
                         previousState == GuessWhoNpcAnimState.Emote) &&
                        vis.AnimState != GuessWhoNpcAnimState.SitBench &&
                        vis.AnimState != GuessWhoNpcAnimState.WarmHearth &&
                        vis.VikingVisual != null)
                    {
                        VikingVisualCloneFactory.ClearLoopEmote(vis.VikingVisual);
                    }

                    // Manage temporary Hammer equip & rhythmic swings during workbench/fence hammering.
                    if (vis.AnimState == GuessWhoNpcAnimState.HammerWork)
                    {
                        if (!vis.HasHammerEquipped && vis.VikingVisual != null && vis.VikingVisual.Root != null)
                        {
                            VikingVisualCloneFactory.SetRightHandItem(vis.VikingVisual, "Hammer", 1);
                            vis.HasHammerEquipped = true;
                        }

                        if (stateEntered || nowUnscaled >= vis.NextHammerSwingTime)
                        {
                            if (vis.VikingVisual != null && vis.VikingVisual.Root != null)
                            {
                                VikingVisualCloneFactory.TriggerAttack(vis.VikingVisual, "swing_hammer");
                            }

                            Vector3 dustPos = rootTf.position + rootTf.forward * 0.55f + Vector3.up * 0.90f;
                            SpawnZeroZdoSawDustPuff(dustPos);
                            vis.EmoteCycle++;
                            vis.NextHammerSwingTime = nowUnscaled + ComputeJitteredHammerSwingInterval(vis.Id, vis.EmoteCycle);
                        }
                    }
                    else if (vis.HasHammerEquipped)
                    {
                        if (vis.VikingVisual != null && vis.VikingVisual.Root != null)
                        {
                            VikingVisualCloneFactory.SetRightHandItem(vis.VikingVisual, string.Empty, 1);
                        }

                        vis.HasHammerEquipped = false;
                        vis.NextHammerSwingTime = 0f;
                    }

                    string emoteTrigger = null;
                    if (vis.AnimState == GuessWhoNpcAnimState.SitBench)
                    {
                        if (IsNearCachedBenchClient(nextPos))
                        {
                            emoteTrigger = "emote_sit";
                        }
                        else if (stateEntered || nowUnscaled >= vis.NextEmoteTime)
                        {
                            emoteTrigger = ClientEmoteAntiEcho.PickNonEchoEmote(
                                SocialEmoteNames,
                                vis.Id + vis.EmoteCycle,
                                nextPos.x,
                                nextPos.y,
                                nextPos.z,
                                nowUnscaled,
                                vis.Id);
                            vis.EmoteCycle++;
                            vis.NextEmoteTime = nowUnscaled + 2.8f + (vis.Id % 3) * 0.35f;
                        }
                    }
                    else if (vis.AnimState == GuessWhoNpcAnimState.WarmHearth)
                    {
                        if (stateEntered || nowUnscaled >= vis.NextEmoteTime)
                        {
                            emoteTrigger = ClientEmoteAntiEcho.PickNonEchoEmote(
                                HearthEmoteNames,
                                vis.Id + vis.EmoteCycle,
                                nextPos.x,
                                nextPos.y,
                                nextPos.z,
                                nowUnscaled,
                                vis.Id);
                            vis.EmoteCycle++;
                            vis.NextEmoteTime = nowUnscaled + 4.8f + (vis.Id % 4) * 0.45f;
                        }
                    }
                    else if (vis.AnimState == GuessWhoNpcAnimState.InspectTask)
                    {
                        if (stateEntered || nowUnscaled >= vis.NextEmoteTime)
                        {
                            emoteTrigger = ClientEmoteAntiEcho.PickNonEchoEmote(
                                InspectTaskEmoteNames,
                                vis.Id + vis.EmoteCycle,
                                nextPos.x,
                                nextPos.y,
                                nextPos.z,
                                nowUnscaled,
                                vis.Id);
                            vis.EmoteCycle++;
                            vis.NextEmoteTime = nowUnscaled + 2.6f + (vis.Id % 3) * 0.35f;
                        }
                    }
                    else if (vis.AnimState == GuessWhoNpcAnimState.SocialChat)
                    {
                        if (stateEntered)
                        {
                            // Stagger SocialChat partners: speaker gestures at 0.0..0.3s, listeners reply at 1.4..2.9s.
                            bool isListener = HasLowerIdSocialChatPartnerNearby(vis.Id, nextPos);
                            float stagger = isListener
                                ? 1.4f + ((vis.Id * 37) % 16) * 0.10f
                                : (vis.Id % 4) * 0.10f;
                            vis.NextEmoteTime = nowUnscaled + stagger;
                        }
                        else if (nowUnscaled >= vis.NextEmoteTime)
                        {
                            emoteTrigger = ClientEmoteAntiEcho.PickNonEchoEmote(
                                SocialEmoteNames,
                                vis.Id + vis.EmoteCycle,
                                nextPos.x,
                                nextPos.y,
                                nextPos.z,
                                nowUnscaled,
                                vis.Id);
                            vis.EmoteCycle++;
                            vis.NextEmoteTime = nowUnscaled + 2.5f + (vis.Id % 4) * 0.40f;
                        }
                    }
                    else if (vis.AnimState == GuessWhoNpcAnimState.Emote)
                    {
                        if (stateEntered || nowUnscaled >= vis.NextEmoteTime)
                        {
                            emoteTrigger = ClientEmoteAntiEcho.PickNonEchoEmote(
                                SocialEmoteNames,
                                vis.Id + vis.EmoteCycle,
                                nextPos.x,
                                nextPos.y,
                                nextPos.z,
                                nowUnscaled,
                                vis.Id);
                            vis.EmoteCycle++;
                            vis.NextEmoteTime = nowUnscaled + 2.9f + (vis.Id % 3) * 0.35f;
                        }
                    }
                    else
                    {
                        vis.NextEmoteTime = 0f;
                    }

                    bool isGrounded = vis.AnimState != GuessWhoNpcAnimState.Hop;
                    if (vis.VikingVisual != null && vis.VikingVisual.Root != null)
                    {
                        VikingVisualCloneFactory.UpdateLocomotion(
                            vis.VikingVisual,
                            forwardSpeed,
                            turnSpeed,
                            isGrounded,
                            isAttacking: false,
                            emoteTrigger: emoteTrigger,
                            sidewaySpeed: sidewaySpeed);
                    }
                    else if (vis.Rig != null)
                    {
                        AnimateVillagerRig(vis.Rig, vis.AnimState, horizSpeed, safeDt, ref vis.AnimPhase);
                    }
                }

                UpdateLocalBodySwapVillagerHighlight(closestSwapVis, closestSwapDistSq);
            }
            else
            {
                ClearLocalBodySwapVillagerHighlight();
            }

            _hasProximityTaskBeacon = false;
            _proximityTaskBeaconPos = Vector3.zero;
            if (ClientTaskBeacons.Count > 0)
            {
                bool showBeacons = ShouldShowLocalTaskBeacons();
                Player localHider = Player.m_localPlayer;
                bool checkProx = showBeacons && localHider != null && !localHider.IsDead();
                Vector3 hiderPos = checkProx ? localHider.transform.position : Vector3.zero;
                float proxRadiusSq = TaskBeaconProximityGlowRadius * TaskBeaconProximityGlowRadius;
                float bestBeaconDistSq = proxRadiusSq;

                _beaconAnimPhase += safeDt * 2.6f;
                if (_beaconAnimPhase > Mathf.PI * 200f)
                {
                    _beaconAnimPhase -= Mathf.PI * 200f;
                }

                for (int i = 0; i < ClientTaskBeacons.Count; i++)
                {
                    ClientTaskBeacon beacon = ClientTaskBeacons[i];
                    if (beacon == null || beacon.Root == null)
                    {
                        continue;
                    }

                    bool active = showBeacons && !beacon.Completed;
                    if (beacon.Root.activeSelf != active)
                    {
                        beacon.Root.SetActive(active);
                    }

                    bool isNearBeacon = false;
                    if (active && checkProx && Mathf.Abs(beacon.Position.y - hiderPos.y) <= 3.2f)
                    {
                        float dSq = HorizontalDistSq(beacon.Position, hiderPos);
                        if (dSq <= proxRadiusSq)
                        {
                            isNearBeacon = true;
                            if (dSq <= bestBeaconDistSq)
                            {
                                bestBeaconDistSq = dSq;
                                _hasProximityTaskBeacon = true;
                                _proximityTaskBeaconPos = beacon.Position;
                            }
                        }
                    }

                    if (active && beacon.CrystalTransform != null)
                    {
                        float phase = _beaconAnimPhase + i * 1.4f;
                        float bobY = 1.18f + Mathf.Sin(phase) * (isNearBeacon ? 0.22f : 0.16f);
                        beacon.CrystalTransform.localPosition = new Vector3(0f, bobY, 0f);
                        beacon.CrystalTransform.localRotation = Quaternion.Euler(0f, phase * (isNearBeacon ? 72f : 42f), 0f);
                        float baseScale = isNearBeacon ? 0.92f : 0.75f;
                        float pulse = 1f + Mathf.Sin(phase * 2.2f) * (isNearBeacon ? 0.16f : 0.10f);
                        beacon.CrystalTransform.localScale = new Vector3(baseScale * pulse, baseScale * pulse, baseScale * pulse);
                    }

                    if (active && beacon.AuraLight != null)
                    {
                        float glowPulse = 0.5f + 0.5f * Mathf.Sin(_beaconAnimPhase * 2.0f + i);
                        beacon.AuraLight.intensity = isNearBeacon ? (BeaconNearLightIntensity + glowPulse * 0.30f) : BeaconIdleLightIntensity;
                        beacon.AuraLight.range = isNearBeacon ? 3.6f : 2.6f;
                    }
                }
            }
        }

        private static void UpdateLocalBodySwapVillagerHighlight(ClientNpcVisual closestVis, float distSq)
        {
            if (closestVis == null || closestVis.Root == null)
            {
                ClearLocalBodySwapVillagerHighlight();
                return;
            }

            _hasClosestSwapVillager = true;
            _closestSwapVillagerPos = closestVis.Root.transform.position;
            _closestSwapVillagerDist = Mathf.Sqrt(Mathf.Max(0f, distSq));

            if (_highlightedSwapNpcId == closestVis.Id && _highlightedSwapRenderers.Count > 0)
            {
                return;
            }

            ClearLocalBodySwapVillagerHighlightVisualsOnly();

            if (_bodySwapHighlightBlock == null)
            {
                _bodySwapHighlightBlock = new MaterialPropertyBlock();
                _bodySwapHighlightBlock.SetColor(ShaderPropEmissionColor, BodySwapHighlightEmission);
            }

            _highlightedSwapNpcId = closestVis.Id;
            closestVis.Root.GetComponentsInChildren(false, _highlightedSwapRenderers);
            for (int i = 0; i < _highlightedSwapRenderers.Count; i++)
            {
                Renderer r = _highlightedSwapRenderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                {
                    continue;
                }

                r.SetPropertyBlock(_bodySwapHighlightBlock);
            }
        }

        private static void ClearLocalBodySwapVillagerHighlightVisualsOnly()
        {
            for (int i = 0; i < _highlightedSwapRenderers.Count; i++)
            {
                Renderer r = _highlightedSwapRenderers[i];
                if (r != null)
                {
                    r.SetPropertyBlock(null);
                }
            }

            _highlightedSwapRenderers.Clear();
            _highlightedSwapNpcId = 0;
        }

        private static void ClearLocalBodySwapVillagerHighlight()
        {
            ClearLocalBodySwapVillagerHighlightVisualsOnly();
            _hasClosestSwapVillager = false;
            _closestSwapVillagerPos = Vector3.zero;
            _closestSwapVillagerDist = 0f;
        }

        public static bool TryFindClientNpcHitAt(Vector3 hitPos, float radius, out byte npcId)
        {
            npcId = 0;
            if (ClientNpcs.Count == 0 || radius <= 0f)
            {
                return false;
            }

            float radiusSq = radius * radius;
            float maxVertDiff = Mathf.Max(radius, 2.4f);
            float bestDistSq = float.MaxValue;
            bool found = false;

            foreach (ClientNpcVisual vis in ClientNpcs.Values)
            {
                GameObject rootObj = vis != null ? vis.Root : null;
                if (rootObj == null)
                {
                    continue;
                }

                Vector3 pos = rootObj.transform.position;
                if (Mathf.Abs(hitPos.y - pos.y) > maxVertDiff)
                {
                    continue;
                }

                float dSq = HorizontalDistSq(hitPos, pos);
                if (dSq <= radiusSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    npcId = vis.Id;
                    found = true;
                }
            }

            return found;
        }

        public static void ClearClientVisuals()
        {
            ClearClientNpcVisualsOnly();
            ClearClientTaskBeaconsOnly();
            ClientEmoteAntiEcho.Clear();
            CachedClientBenches.Clear();
            CachedClientWorkbenches.Clear();
            CachedClientFireplaces.Clear();
            _nextClientPoiCacheRefreshTime = 0f;
        }

        private static bool HasLowerIdSocialChatPartnerNearby(byte selfId, Vector3 selfPos)
        {
            const float partnerRadiusSq = 2.8f * 2.8f;
            foreach (ClientNpcVisual other in ClientNpcs.Values)
            {
                if (other == null || other.Id >= selfId || other.AnimState != GuessWhoNpcAnimState.SocialChat || other.Root == null)
                {
                    continue;
                }

                Vector3 otherPos = other.Root.transform.position;
                if (Mathf.Abs(otherPos.y - selfPos.y) <= 2.4f && HorizontalDistSq(otherPos, selfPos) <= partnerRadiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool ResolveHiderContextActivityClient(
            Vector3 worldPos,
            int variantSeed,
            bool allowGenericTavernEmote,
            out string emoteName,
            out bool isHammerWork)
        {
            emoteName = null;
            isHammerWork = false;

            if (GUIManager.IsHeadless())
            {
                return false;
            }

            float now = Time.unscaledTime;
            if (now >= _nextClientPoiCacheRefreshTime)
            {
                RefreshClientPoiCache();
                _nextClientPoiCacheRefreshTime = now + ClientPoiCacheRefreshSec;
            }

            // 1. Bench sitting within 2.2m
            const float benchRadiusSq = 2.2f * 2.2f;
            for (int i = 0; i < CachedClientBenches.Count; i++)
            {
                Vector3 p = CachedClientBenches[i];
                if (Mathf.Abs(p.y - worldPos.y) <= 2.4f && HorizontalDistSq(p, worldPos) <= benchRadiusSq)
                {
                    emoteName = "emote_sit";
                    return true;
                }
            }

            // 2. Workbench / fence hammering within 2.5m
            const float workRadiusSq = 2.5f * 2.5f;
            for (int i = 0; i < CachedClientWorkbenches.Count; i++)
            {
                Vector3 p = CachedClientWorkbenches[i];
                if (Mathf.Abs(p.y - worldPos.y) <= 2.6f && HorizontalDistSq(p, worldPos) <= workRadiusSq)
                {
                    isHammerWork = true;
                    return true;
                }
            }

            // 3. Lit hearth warming within 4.5m
            const float hearthRadiusSq = 4.5f * 4.5f;
            for (int i = CachedClientFireplaces.Count - 1; i >= 0; i--)
            {
                Fireplace fp = CachedClientFireplaces[i];
                if (fp == null)
                {
                    CachedClientFireplaces.RemoveAt(i);
                    continue;
                }

                if (!fp.gameObject.activeInHierarchy || fp.m_nview == null || !fp.m_nview.IsValid() || !fp.IsBurning())
                {
                    continue;
                }

                Vector3 p = fp.transform.position;
                if (Mathf.Abs(p.y - worldPos.y) <= 3.0f && HorizontalDistSq(p, worldPos) <= hearthRadiusSq)
                {
                    int idx = ((variantSeed % HearthEmoteNames.Length) + HearthEmoteNames.Length) % HearthEmoteNames.Length;
                    emoteName = HearthEmoteNames[idx];
                    return true;
                }
            }

            if (!allowGenericTavernEmote)
            {
                return false;
            }

            int socialIdx = ((variantSeed % SocialEmoteNames.Length) + SocialEmoteNames.Length) % SocialEmoteNames.Length;
            emoteName = SocialEmoteNames[socialIdx];
            return true;
        }

        internal static void SpawnZeroZdoSawDustPuff(Vector3 worldPos)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(HashVfxSawDust);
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

            ZNetView[] views = instance.GetComponentsInChildren<ZNetView>(true);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(views[i], false);
                }
            }

            instance.hideFlags = HideFlags.HideAndDontSave;
            ClampParticleSystemsStartSize(instance, MaxGuessWhoParticleStartSize);
            UnityEngine.Object.Destroy(instance, SawDustVfxLifetimeSec);
        }

        public static void DestroyMaterials()
        {
            if (_variantCloakMaterials != null)
            {
                for (int i = 0; i < _variantCloakMaterials.Length; i++)
                {
                    DestroyMaterial(ref _variantCloakMaterials[i]);
                }

                _variantCloakMaterials = null;
            }

            if (_variantTunicMaterials != null)
            {
                for (int i = 0; i < _variantTunicMaterials.Length; i++)
                {
                    DestroyMaterial(ref _variantTunicMaterials[i]);
                }

                _variantTunicMaterials = null;
            }

            DestroyMaterial(ref _matBeaconCore);
            DestroyMaterial(ref _matBeaconRing);
        }

        // -----------------------------------------------------------------
        // Shared Zero-ZDO Stylized Villager/Dvergr Rig Helpers
        // (Used by both Crowd NPCs and DisguiseVisualController for Hiders)
        // -----------------------------------------------------------------

        internal static VillagerVisualRig CreateVillagerVisualRig(string name, byte variantId, Transform parent)
        {
            EnsureMaterials();

            var root = new GameObject(name);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;
            }

            var bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(root.transform, false);
            bodyPivot.transform.localPosition = Vector3.zero;
            bodyPivot.transform.localRotation = Quaternion.identity;

            var headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(bodyPivot.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.48f, 0f);

            var leftLegPivot = new GameObject("LeftLegPivot");
            leftLegPivot.transform.SetParent(bodyPivot.transform, false);
            leftLegPivot.transform.localPosition = new Vector3(-0.13f, 0.66f, 0f);

            var rightLegPivot = new GameObject("RightLegPivot");
            rightLegPivot.transform.SetParent(bodyPivot.transform, false);
            rightLegPivot.transform.localPosition = new Vector3(0.13f, 0.66f, 0f);

            var leftArmPivot = new GameObject("LeftArmPivot");
            leftArmPivot.transform.SetParent(bodyPivot.transform, false);
            leftArmPivot.transform.localPosition = new Vector3(-0.33f, 1.26f, 0f);

            var rightArmPivot = new GameObject("RightArmPivot");
            rightArmPivot.transform.SetParent(bodyPivot.transform, false);
            rightArmPivot.transform.localPosition = new Vector3(0.33f, 1.26f, 0f);

            GameObject visualClone =
                PropCloneFactory.CreateVisualPropClone(HashPrefabArmorStand, bodyPivot.transform) ??
                PropCloneFactory.CreateVisualPropClone(HashPrefabGuardStone, bodyPivot.transform);
            if (visualClone != null)
            {
                visualClone.name = "FallbackVillagerVisual";
                visualClone.transform.localPosition = Vector3.zero;
                visualClone.transform.localRotation = Quaternion.identity;
            }
            else
            {
                Color warmColor = Color.Lerp(GetVariantCloakColor(variantId), new Color(1.0f, 0.78f, 0.42f, 1f), 0.55f);
                CreateGlowParticleMarker("FallbackVillagerGlow", bodyPivot.transform, new Vector3(0f, 1.15f, 0f), warmColor, 2.2f, 1.0f, _matBeaconCore);
            }

            return new VillagerVisualRig
            {
                Root = root,
                BodyPivot = bodyPivot.transform,
                HeadPivot = headPivot.transform,
                LeftArmPivot = leftArmPivot.transform,
                RightArmPivot = rightArmPivot.transform,
                LeftLegPivot = leftLegPivot.transform,
                RightLegPivot = rightLegPivot.transform,
                CloakRenderer = null,
                TunicRenderer = null,
                HoodRenderer = null
            };
        }

        internal static void ApplyVariantColorsToRig(VillagerVisualRig rig, byte variantId)
        {
            if (rig == null)
            {
                return;
            }

            EnsureMaterials();
            int idx = variantId % GuessWhoSimulation.VariantCount;
            Material cloakMat = _variantCloakMaterials[idx];
            Material tunicMat = _variantTunicMaterials[idx];

            if (rig.CloakRenderer != null)
            {
                rig.CloakRenderer.sharedMaterial = cloakMat;
            }

            if (rig.HoodRenderer != null)
            {
                rig.HoodRenderer.sharedMaterial = cloakMat;
            }

            if (rig.TunicRenderer != null)
            {
                rig.TunicRenderer.sharedMaterial = tunicMat;
            }

            if (rig.LeftArmPivot != null)
            {
                Renderer r = rig.LeftArmPivot.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = tunicMat;
                }
            }

            if (rig.RightArmPivot != null)
            {
                Renderer r = rig.RightArmPivot.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = tunicMat;
                }
            }
        }

        internal static void AnimateVillagerRig(
            VillagerVisualRig rig,
            GuessWhoNpcAnimState animState,
            float horizSpeed,
            float dt,
            ref float animPhase)
        {
            if (rig == null)
            {
                return;
            }

            bool isScattering = animState == GuessWhoNpcAnimState.Scatter || animState == GuessWhoNpcAnimState.JogBurst;
            bool isHop = animState == GuessWhoNpcAnimState.Hop;
            bool isSitting = animState == GuessWhoNpcAnimState.SitBench;
            bool isHammering = animState == GuessWhoNpcAnimState.HammerWork;
            bool isWarmingHearth = animState == GuessWhoNpcAnimState.WarmHearth;
            bool isEmoting = animState == GuessWhoNpcAnimState.Emote ||
                             animState == GuessWhoNpcAnimState.SocialChat ||
                             animState == GuessWhoNpcAnimState.InspectTask;
            bool isWalking = !isSitting && !isHammering && !isWarmingHearth &&
                             (isScattering || isHop || animState == GuessWhoNpcAnimState.Walk || horizSpeed > 0.30f);

            if (isScattering)
            {
                animPhase += dt * 13.5f;
            }
            else if (isWalking)
            {
                animPhase += dt * Mathf.Clamp(horizSpeed * 2.8f, 4.5f, 11.5f);
            }
            else if (isHammering)
            {
                animPhase += dt * 5.7f;
            }
            else if (isEmoting)
            {
                animPhase += dt * 6.5f;
            }
            else
            {
                animPhase += dt * 1.8f;
            }

            if (animPhase > Mathf.PI * 200f)
            {
                animPhase -= Mathf.PI * 200f;
            }

            if (isSitting)
            {
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, -0.34f, 0f);
                    rig.BodyPivot.localRotation = Quaternion.identity;
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(animPhase * 0.5f) * 14f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                }
            }
            else if (isHammering)
            {
                float swing = Mathf.Sin(animPhase);
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = Vector3.zero;
                    rig.BodyPivot.localRotation = Quaternion.Euler(6f + swing * 4f, 0f, 0f);
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(10f, 0f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-38f, 0f, 6f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(-75f + swing * 52f, 0f, 0f);
                }
            }
            else if (isWarmingHearth)
            {
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, Mathf.Sin(animPhase) * 0.015f, 0f);
                    rig.BodyPivot.localRotation = Quaternion.Euler(6f, 0f, 0f);
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(4f, Mathf.Sin(animPhase * 0.5f) * 8f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-52f + Mathf.Sin(animPhase * 1.4f) * 4f, 0f, 10f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(-52f - Mathf.Sin(animPhase * 1.4f) * 4f, 0f, -10f);
                }
            }
            else if (isScattering)
            {
                float legSwing = Mathf.Sin(animPhase) * 44f;
                float bobY = Mathf.Abs(Mathf.Sin(animPhase)) * 0.08f;
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, bobY, 0f);
                    rig.BodyPivot.localRotation = Quaternion.Euler(14f, 0f, Mathf.Sin(animPhase) * 4f);
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(-8f, Mathf.Sin(animPhase * 0.7f) * 18f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-120f + Mathf.Sin(animPhase) * 24f, 0f, -18f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(-120f - Mathf.Sin(animPhase) * 24f, 0f, 18f);
                }
            }
            else if (isWalking)
            {
                float legSwing = Mathf.Sin(animPhase) * 26f;
                float armSwing = Mathf.Sin(animPhase) * 20f;
                float bobY = Mathf.Abs(Mathf.Sin(animPhase)) * (isHop ? 0.24f : 0.045f);
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, bobY, 0f);
                    rig.BodyPivot.localRotation = Quaternion.identity;
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.identity;
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-armSwing, 0f, 0f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(armSwing, 0f, 0f);
                }
            }
            else if (isEmoting)
            {
                // Tavern wave / friendly gesture animation
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, Mathf.Sin(animPhase) * 0.02f, 0f);
                    rig.BodyPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(animPhase * 0.5f) * 3.5f);
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(Mathf.Sin(animPhase) * 6f, Mathf.Sin(animPhase * 0.5f) * 14f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.Euler(-12f, 0f, -6f);
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.Euler(-135f, 0f, 18f + Mathf.Sin(animPhase * 1.6f) * 22f);
                }
            }
            else
            {
                // Calm Idle breathing + subtle head glance
                if (rig.BodyPivot != null)
                {
                    rig.BodyPivot.localPosition = new Vector3(0f, Mathf.Sin(animPhase) * 0.012f, 0f);
                    rig.BodyPivot.localRotation = Quaternion.identity;
                }

                if (rig.HeadPivot != null)
                {
                    rig.HeadPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(animPhase * 0.65f) * 16f, 0f);
                }

                if (rig.LeftLegPivot != null)
                {
                    rig.LeftLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.RightLegPivot != null)
                {
                    rig.RightLegPivot.localRotation = Quaternion.identity;
                }

                if (rig.LeftArmPivot != null)
                {
                    rig.LeftArmPivot.localRotation = Quaternion.identity;
                }

                if (rig.RightArmPivot != null)
                {
                    rig.RightArmPivot.localRotation = Quaternion.identity;
                }
            }
        }

        // -----------------------------------------------------------------
        // Internal Helpers
        // -----------------------------------------------------------------

        private static bool ShouldShowLocalTaskBeacons()
        {
            Player local = Player.m_localPlayer;
            return PropHuntState.IsRoundActive &&
                   PropHuntState.CurrentMode == MatchMode.GuessWho &&
                   local != null &&
                   !local.IsDead() &&
                   PropHuntState.GetRole(local) == PlayerRole.Hider &&
                   PropHuntState.IsAlive(local);
        }

        private static void UpdateBeaconVisibility()
        {
            bool showBeacons = ShouldShowLocalTaskBeacons();
            for (int i = 0; i < ClientTaskBeacons.Count; i++)
            {
                ClientTaskBeacon beacon = ClientTaskBeacons[i];
                if (beacon?.Root != null)
                {
                    beacon.Root.SetActive(showBeacons && !beacon.Completed);
                }
            }
        }

        private static GameObject CreateTaskBeaconVisual(int taskIndex, Vector3 worldPos, out Transform crystalTransform, out Light auraLight)
        {
            EnsureMaterials();
            auraLight = null;

            var root = new GameObject($"PH_GuessWhoTaskBeacon_{taskIndex}");
            root.transform.position = worldPos;

            var ringObj = new GameObject("RuneRing");
            ringObj.transform.SetParent(root.transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ringObj.transform.localRotation = Quaternion.identity;

            LineRenderer lr = ringObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int ringSegments = 32;
            lr.positionCount = ringSegments;
            lr.startWidth = BeaconRingWidthMeters;
            lr.endWidth = BeaconRingWidthMeters;
            lr.startColor = NordicGoldBeaconRingVertexColor;
            lr.endColor = NordicGoldBeaconRingVertexColor;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (_matBeaconRing != null)
            {
                lr.sharedMaterial = _matBeaconRing;
            }

            const float ringRadius = 0.58f;
            for (int i = 0; i < ringSegments; i++)
            {
                float angle = (i / (float)ringSegments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius));
            }

            var crystal = new GameObject("RuneCrystal");
            crystal.transform.SetParent(root.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 1.18f, 0f);
            crystal.transform.localRotation = Quaternion.identity;

            GameObject crystalVisual =
                PropCloneFactory.CreateVisualPropClone(HashPrefabSurtlingCore, crystal.transform) ??
                PropCloneFactory.CreateVisualPropClone(HashPrefabDragonEgg, crystal.transform) ??
                PropCloneFactory.CreateVisualPropClone(HashPrefabGuardStone, crystal.transform);
            if (crystalVisual != null)
            {
                crystalVisual.name = "RuneCrystalPrefab";
                crystalVisual.transform.localPosition = Vector3.zero;
                crystalVisual.transform.localRotation = Quaternion.identity;
                DisableShadowsRecursive(crystalVisual);
            }

            auraLight = CreateGlowParticleMarker(
                "RuneCrystalAura",
                crystal.transform,
                Vector3.zero,
                NordicGoldBeaconLightColor,
                2.6f,
                BeaconIdleLightIntensity,
                _matBeaconCore);

            ClampParticleSystemsStartSize(root, MaxGuessWhoParticleStartSize);
            crystalTransform = crystal.transform;
            return root;
        }

        private static void ClampParticleSystemsStartSize(GameObject root, float maxSize)
        {
            if (root == null || maxSize <= 0f)
            {
                return;
            }

            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null)
                {
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                ParticleSystem.MinMaxCurve sizeCurve = main.startSize;
                switch (sizeCurve.mode)
                {
                    case ParticleSystemCurveMode.Constant:
                        if (sizeCurve.constant > maxSize)
                        {
                            sizeCurve.constant = maxSize;
                            main.startSize = sizeCurve;
                        }
                        break;

                    case ParticleSystemCurveMode.TwoConstants:
                        float cMin = Mathf.Min(sizeCurve.constantMin, maxSize);
                        float cMax = Mathf.Min(sizeCurve.constantMax, maxSize);
                        main.startSize = new ParticleSystem.MinMaxCurve(cMin, cMax);
                        break;

                    default:
                        if (sizeCurve.curveMultiplier > maxSize)
                        {
                            sizeCurve.curveMultiplier = maxSize;
                            main.startSize = sizeCurve;
                        }
                        break;
                }
            }
        }

        private static Light CreateGlowParticleMarker(
            string name,
            Transform parent,
            Vector3 localPos,
            Color color,
            float lightRange,
            float lightIntensity,
            Material particleMaterial)
        {
            var marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = localPos;
            marker.transform.localRotation = Quaternion.identity;

            Light pointLight = marker.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = color;
            pointLight.range = lightRange;
            pointLight.intensity = lightIntensity;
            pointLight.shadows = LightShadows.None;

            ParticleSystem ps = marker.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(NordicGoldBeaconParticleStartA, NordicGoldBeaconParticleStartB);
            main.gravityModifier = -0.08f;
            main.maxParticles = 8;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f;

            ParticleSystemRenderer psRenderer = marker.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                psRenderer.maxParticleSize = 0.12f;
                psRenderer.shadowCastingMode = ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
                if (particleMaterial != null)
                {
                    psRenderer.sharedMaterial = particleMaterial;
                }
            }

            ps.Play();
            return pointLight;
        }

        private static void DisableShadowsRecursive(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    renderers[i].receiveShadows = false;
                }
            }
        }

        private static void ClearClientNpcVisualsOnly()
        {
            ClearLocalBodySwapVillagerHighlight();
            foreach (ClientNpcVisual vis in ClientNpcs.Values)
            {
                if (vis?.Root != null)
                {
                    UnityEngine.Object.Destroy(vis.Root);
                }
            }

            ClientNpcs.Clear();
        }

        private static void ClearClientTaskBeaconsOnly()
        {
            _hasProximityTaskBeacon = false;
            _proximityTaskBeaconPos = Vector3.zero;
            for (int i = 0; i < ClientTaskBeacons.Count; i++)
            {
                if (ClientTaskBeacons[i]?.Root != null)
                {
                    UnityEngine.Object.Destroy(ClientTaskBeacons[i].Root);
                }
            }

            ClientTaskBeacons.Clear();
        }

        private static void EnsureMaterials()
        {
            if (_variantCloakMaterials != null && _variantCloakMaterials.Length == GuessWhoSimulation.VariantCount && _variantCloakMaterials[0] != null)
            {
                return;
            }

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Shader fxShader = Shader.Find("Sprites/Default") ?? shader;
            _variantCloakMaterials = new Material[GuessWhoSimulation.VariantCount];
            _variantTunicMaterials = new Material[GuessWhoSimulation.VariantCount];

            for (int i = 0; i < GuessWhoSimulation.VariantCount; i++)
            {
                _variantCloakMaterials[i] = CreateMaterial(shader, VariantCloakColors[i]);
                _variantTunicMaterials[i] = CreateMaterial(shader, VariantTunicColors[i]);
            }

            _matBeaconCore = CreateEmissiveMaterial(
                fxShader,
                NordicGoldBeaconCoreColor,
                NordicGoldBeaconCoreEmission);
            _matBeaconRing = CreateEmissiveMaterial(
                fxShader,
                NordicGoldBeaconRingMaterialColor,
                NordicGoldBeaconRingEmission);
        }

        private static Material CreateMaterial(Shader shader, Color color)
        {
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/Internal-Colored"));
            mat.hideFlags = HideFlags.HideAndDontSave;
            mat.color = color;
            return mat;
        }

        private static Material CreateEmissiveMaterial(Shader shader, Color color, Color emissionColor)
        {
            Material mat = CreateMaterial(shader, color);
            if (mat.HasProperty(ShaderPropEmissionColor))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(ShaderPropEmissionColor, emissionColor);
            }

            return mat;
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                UnityEngine.Object.Destroy(mat);
                mat = null;
            }
        }

        private static void CollectServerAmbientPois(Vector3 arenaCenter, float arenaRadius)
        {
            ScratchAmbientPois.Clear();
            float maxDist = Mathf.Max(12f, arenaRadius + 4.0f);
            float maxDistSq = maxDist * maxDist;

            // 1. Benches & chairs
            Chair[] chairs = UnityEngine.Object.FindObjectsByType<Chair>(FindObjectsSortMode.None);
            if (chairs != null)
            {
                for (int i = 0; i < chairs.Length && ScratchAmbientPois.Count < 48; i++)
                {
                    Chair chair = chairs[i];
                    if (chair == null || !chair.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Vector3 pos = chair.m_attachPoint != null ? chair.m_attachPoint.position : chair.transform.position;
                    if (Mathf.Abs(pos.y - arenaCenter.y) > 6.0f || HorizontalDistSq(pos, arenaCenter) > maxDistSq)
                    {
                        continue;
                    }

                    Transform facingTf = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
                    Vector3 frontOffset = facingTf.forward;
                    frontOffset.y = 0f;
                    if (frontOffset.sqrMagnitude > 1e-4f)
                    {
                        frontOffset.Normalize();
                    }
                    else
                    {
                        frontOffset = Vector3.forward;
                    }

                    // Snap 0.48m in front of chair/bench clamped to arenaFloorY + 0.12m (never on top of chair backs)
                    Vector3 sitCandidate = pos + frontOffset * 0.48f;
                    Vector3 snapped = SnapToArenaFloor(sitCandidate, arenaCenter.y);
                    float maxFloorY = arenaCenter.y + 0.12f;
                    if (snapped.y > maxFloorY && Mathf.Abs(pos.y - arenaCenter.y) <= 1.8f)
                    {
                        snapped.y = maxFloorY;
                    }

                    AddAmbientPoiUnique(GuessWhoPoiKind.Bench, snapped, facingTf.eulerAngles.y);
                }
            }

            // 2. Workbenches / forges / fences
            Piece[] pieces = UnityEngine.Object.FindObjectsByType<Piece>(FindObjectsSortMode.None);
            if (pieces != null)
            {
                for (int i = 0; i < pieces.Length && ScratchAmbientPois.Count < 48; i++)
                {
                    Piece piece = pieces[i];
                    if (piece == null || !piece.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Vector3 pos = piece.transform.position;
                    if (Mathf.Abs(pos.y - arenaCenter.y) > 6.0f || HorizontalDistSq(pos, arenaCenter) > maxDistSq)
                    {
                        continue;
                    }

                    string objName = piece.gameObject.name;
                    if (string.IsNullOrEmpty(objName))
                    {
                        continue;
                    }

                    if (IsBenchPrefabName(objName))
                    {
                        Vector3 benchFront = piece.transform.forward;
                        benchFront.y = 0f;
                        benchFront = benchFront.sqrMagnitude > 1e-4f ? benchFront.normalized : Vector3.forward;
                        Vector3 snapped = SnapToArenaFloor(pos + benchFront * 0.48f, arenaCenter.y);
                        float maxFloorY = arenaCenter.y + 0.12f;
                        if (snapped.y > maxFloorY && Mathf.Abs(pos.y - arenaCenter.y) <= 1.8f)
                        {
                            snapped.y = maxFloorY;
                        }

                        AddAmbientPoiUnique(GuessWhoPoiKind.Bench, snapped, piece.transform.eulerAngles.y);
                    }
                    else if (IsWorkbenchOrFencePrefabName(objName))
                    {
                        Vector3 toCenter = arenaCenter - pos;
                        toCenter.y = 0f;
                        Vector3 standOffset = toCenter.sqrMagnitude > 0.01f
                            ? toCenter.normalized * 0.95f
                            : piece.transform.forward * 0.95f;
                        Vector3 standPos = SnapToArenaFloor(pos + standOffset, arenaCenter.y);
                        float faceYaw = Mathf.Atan2(pos.x - standPos.x, pos.z - standPos.z) * Mathf.Rad2Deg;
                        AddAmbientPoiUnique(GuessWhoPoiKind.Workbench, standPos, faceYaw);
                    }
                }
            }

            // 3. Lit fireplaces / hearths
            Fireplace[] fireplaces = UnityEngine.Object.FindObjectsByType<Fireplace>(FindObjectsSortMode.None);
            if (fireplaces != null)
            {
                for (int i = 0; i < fireplaces.Length && ScratchAmbientPois.Count < 48; i++)
                {
                    Fireplace fp = fireplaces[i];
                    if (fp == null || !fp.gameObject.activeInHierarchy || fp.m_nview == null || !fp.m_nview.IsValid() || !fp.IsBurning())
                    {
                        continue;
                    }

                    Vector3 fpPos = fp.transform.position;
                    if (Mathf.Abs(fpPos.y - arenaCenter.y) > 6.0f || HorizontalDistSq(fpPos, arenaCenter) > maxDistSq)
                    {
                        continue;
                    }

                    for (int s = 0; s < 2 && ScratchAmbientPois.Count < 48; s++)
                    {
                        float ang = (s * Mathf.PI) + (i * 0.7f);
                        float standDist = IsActiveArenaVikingGreatHall() ? 2.65f : 2.1f;
                        Vector3 rawStand = IsActiveArenaVikingGreatHall()
                            ? new Vector3(fpPos.x + (s == 0 ? -1.4f : 1.4f), fpPos.y, arenaCenter.z + (s == 0 ? 2.58f : -2.58f))
                            : new Vector3(fpPos.x + Mathf.Cos(ang) * standDist, fpPos.y, fpPos.z + Mathf.Sin(ang) * standDist);
                        if (IsActiveArenaVikingGreatHall() &&
                            IsGreatHallBlockedFootprint(rawStand.x - arenaCenter.x, rawStand.z - arenaCenter.z))
                        {
                            continue;
                        }

                        Vector3 standPos = SnapToArenaFloor(rawStand, arenaCenter.y);
                        float faceYaw = Mathf.Atan2(fpPos.x - standPos.x, fpPos.z - standPos.z) * Mathf.Rad2Deg;
                        AddAmbientPoiUnique(GuessWhoPoiKind.Hearth, standPos, faceYaw);
                    }
                }
            }
        }

        private static void AddAmbientPoiUnique(GuessWhoPoiKind kind, Vector3 pos, float facingYawDeg)
        {
            bool isGreatHall = IsActiveArenaVikingGreatHall();
            if (isGreatHall)
            {
                Vector3 origin = PropHuntState.ArenaOrigin;
                if (IsGreatHallBlockedFootprint(pos.x - origin.x, pos.z - origin.z))
                {
                    return;
                }
            }

            float minSepSq = isGreatHall ? GreatHallMinNpcSeparationSq : (1.2f * 1.2f);
            GuessWhoVec3 simPos = ToSimVec(pos);
            for (int i = 0; i < ScratchAmbientPois.Count; i++)
            {
                if (ScratchAmbientPois[i].Position.HorizontalDistanceSq(simPos) < minSepSq)
                {
                    return;
                }
            }

            ScratchAmbientPois.Add(new GuessWhoPoiNode(kind, simPos, facingYawDeg));
        }

        private static void RefreshClientPoiCache()
        {
            CachedClientBenches.Clear();
            CachedClientWorkbenches.Clear();
            CachedClientFireplaces.Clear();

            Chair[] chairs = UnityEngine.Object.FindObjectsByType<Chair>(FindObjectsSortMode.None);
            if (chairs != null)
            {
                for (int i = 0; i < chairs.Length; i++)
                {
                    Chair chair = chairs[i];
                    if (chair != null && chair.gameObject.activeInHierarchy)
                    {
                        Vector3 p = chair.m_attachPoint != null ? chair.m_attachPoint.position : chair.transform.position;
                        CachedClientBenches.Add(p);
                    }
                }
            }

            Piece[] pieces = UnityEngine.Object.FindObjectsByType<Piece>(FindObjectsSortMode.None);
            if (pieces != null)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    Piece piece = pieces[i];
                    if (piece == null || !piece.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    string objName = piece.gameObject.name;
                    if (string.IsNullOrEmpty(objName))
                    {
                        continue;
                    }

                    if (IsBenchPrefabName(objName))
                    {
                        CachedClientBenches.Add(piece.transform.position);
                    }
                    else if (IsWorkbenchOrFencePrefabName(objName))
                    {
                        CachedClientWorkbenches.Add(piece.transform.position);
                    }
                }
            }

            Fireplace[] fireplaces = UnityEngine.Object.FindObjectsByType<Fireplace>(FindObjectsSortMode.None);
            if (fireplaces != null)
            {
                for (int i = 0; i < fireplaces.Length; i++)
                {
                    if (fireplaces[i] != null)
                    {
                        CachedClientFireplaces.Add(fireplaces[i]);
                    }
                }
            }
        }

        internal static bool IsNearCachedBenchForClient(Vector3 worldPos)
        {
            return IsNearCachedBenchClient(worldPos);
        }

        internal static Vector3 SnapClientPositionToArenaFloor(Vector3 pos)
        {
            return SnapClientNpcPositionToFloor(pos);
        }

        private static bool IsNearCachedBenchClient(Vector3 worldPos)
        {
            float now = Time.unscaledTime;
            if (now >= _nextClientPoiCacheRefreshTime)
            {
                RefreshClientPoiCache();
                _nextClientPoiCacheRefreshTime = now + ClientPoiCacheRefreshSec;
            }

            const float seatRadiusSq = 1.15f * 1.15f;
            for (int i = 0; i < CachedClientBenches.Count; i++)
            {
                Vector3 p = CachedClientBenches[i];
                if (Mathf.Abs(p.y - worldPos.y) <= 1.6f && HorizontalDistSq(p, worldPos) <= seatRadiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsBenchPrefabName(string name)
        {
            return name.IndexOf("bench", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("chair", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("stool", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("throne", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsWorkbenchOrFencePrefabName(string name)
        {
            return name.IndexOf("workbench", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("forge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("stonecutter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("artisan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("fence", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("stakewall", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void CaptureGroundedNpcPreTickPositions()
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                Vector3 pos = ToUnityVec(npc.Position);
                if (!GroundedNpcNavStates.TryGetValue(npc.Id, out GroundedNpcNavState nav))
                {
                    nav = new GroundedNpcNavState
                    {
                        PrevPosition = pos,
                        StuckAnchorPos = pos,
                        Initialized = true
                    };
                    GroundedNpcNavStates[npc.Id] = nav;
                }
                else
                {
                    nav.PrevPosition = pos;
                    if (!nav.Initialized)
                    {
                        nav.StuckAnchorPos = pos;
                        nav.Initialized = true;
                    }
                }
            }
        }

        private static void PopulateServerExternalActors(float dt)
        {
            ScratchExternalActors.Clear();
            float invDt = 1f / Mathf.Max(0.01f, dt);

            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (p == null || p.IsDead() || !PropHuntState.IsAlive(p))
                    {
                        continue;
                    }

                    long pid = p.GetPlayerID();
                    Vector3 curPos = p.transform.position;
                    float vx = 0f;
                    float vz = 0f;
                    if (LastExternalPlayerPos.TryGetValue(pid, out Vector3 prevPos))
                    {
                        float dx = curPos.x - prevPos.x;
                        float dz = curPos.z - prevPos.z;
                        if (dx * dx + dz * dz < 16f)
                        {
                            vx = Mathf.Clamp(dx * invDt, -10f, 10f);
                            vz = Mathf.Clamp(dz * invDt, -10f, 10f);
                        }
                    }

                    LastExternalPlayerPos[pid] = curPos;
                    ScratchExternalActors.Add((curPos.x, curPos.y, curPos.z, vx, vz));
                }
            }

            IReadOnlyList<PropHuntBotController.BotHiderAgent> hiderBots = PropHuntBotController.ServerHiderAgents;
            if (hiderBots != null)
            {
                for (int i = 0; i < hiderBots.Count; i++)
                {
                    PropHuntBotController.BotHiderAgent hb = hiderBots[i];
                    if (hb == null || !hb.Alive)
                    {
                        continue;
                    }

                    float rad = hb.Yaw * Mathf.Deg2Rad;
                    float vx = Mathf.Sin(rad) * hb.CurrentHorizSpeed;
                    float vz = Mathf.Cos(rad) * hb.CurrentHorizSpeed;
                    ScratchExternalActors.Add((hb.Position.x, hb.Position.y, hb.Position.z, vx, vz));
                }
            }

            IReadOnlyList<PropHuntBotController.BotSeekerAgent> seekerBots = PropHuntBotController.ServerSeekerAgents;
            if (seekerBots != null)
            {
                for (int i = 0; i < seekerBots.Count; i++)
                {
                    PropHuntBotController.BotSeekerAgent sb = seekerBots[i];
                    if (sb == null)
                    {
                        continue;
                    }

                    float rad = sb.Yaw * Mathf.Deg2Rad;
                    float vx = Mathf.Sin(rad) * 4.5f;
                    float vz = Mathf.Cos(rad) * 4.5f;
                    ScratchExternalActors.Add((sb.Position.x, sb.Position.y, sb.Position.z, vx, vz));
                }
            }
        }

        private static void ApplySkyNpcNavigation(float dt, float nowTime)
        {
            Vector3 arenaOrigin = PropHuntState.ArenaOrigin;
            bool isGreatHall = IsActiveArenaVikingGreatHall();
            float maxArenaRadius = Mathf.Max(12f, _serverArenaRadius * 0.94f);
            float maxArenaRadiusSq = maxArenaRadius * maxArenaRadius;
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;

            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                Vector3 simPos = ToUnityVec(npc.Position);
                if (!GroundedNpcNavStates.TryGetValue(npc.Id, out GroundedNpcNavState nav))
                {
                    nav = new GroundedNpcNavState
                    {
                        PrevPosition = simPos,
                        StuckAnchorPos = simPos,
                        Initialized = true
                    };
                    GroundedNpcNavStates[npc.Id] = nav;
                }

                Vector3 prevPos = nav.PrevPosition;
                float dx = simPos.x - prevPos.x;
                float dz = simPos.z - prevPos.z;
                float moveDistSq = dx * dx + dz * dz;
                bool isMoving = moveDistSq > 0.00001f;

                Vector3 nextPos = simPos;
                if (isMoving)
                {
                    float moveDist = Mathf.Sqrt(moveDistSq);
                    float moveX = dx / moveDist;
                    float moveZ = dz / moveDist;
                    bool steered = false;

                    // Great Hall ground-floor corridor routing around hearth & banquet tables
                    if (isGreatHall &&
                        (prevPos.y - arenaOrigin.y) < GroundedBotNavMath.GreatHallGroundCeilingThresholdY &&
                        TryGetNpcTargetPosition(npc, out GuessWhoVec3 targetPos) &&
                        GroundedBotNavMath.ResolveGreatHallGroundCorridorGoal(
                            prevPos.x - arenaOrigin.x,
                            prevPos.z - arenaOrigin.z,
                            targetPos.X - arenaOrigin.x,
                            targetPos.Z - arenaOrigin.z,
                            out float corrLx,
                            out float corrLz))
                    {
                        float cdx = (arenaOrigin.x + corrLx) - prevPos.x;
                        float cdz = (arenaOrigin.z + corrLz) - prevPos.z;
                        if (cdx * cdx + cdz * cdz > 0.04f)
                        {
                            GroundedBotNavMath.NormalizeHorizontal(cdx, cdz, out moveX, out moveZ);
                            steered = true;
                        }
                    }

                    // Stuck-unwedge rotation in Sky Arenas
                    nav.StuckWindowTimer += dt;
                    if (GroundedBotNavMath.ComputeUnwedgeHeading(
                            npc.YawDeg,
                            nav.StuckAnchorPos.x,
                            nav.StuckAnchorPos.z,
                            prevPos.x,
                            prevPos.z,
                            nav.StuckWindowTimer,
                            isAttemptingMove: true,
                            attemptSeed: npc.Id * 23 + nav.UnwedgeAttemptCount,
                            out float unwedgeYaw,
                            out bool resetWindow))
                    {
                        nav.UnwedgeAttemptCount++;
                        nav.UnwedgeYawDeg = unwedgeYaw;
                        nav.UnwedgeUntilTime = nowTime + GroundedBotNavMath.UnwedgeDurationSeconds;
                        if (nav.UnwedgeAttemptCount % 2 == 0 && ServerSim.Waypoints.Count > 1)
                        {
                            npc.TargetAmbientPoiIndex = -1;
                            int wpCount = ServerSim.Waypoints.Count;
                            int stepOffset = 1 + (npc.Id % (wpCount - 1));
                            npc.TargetWaypointIndex = (npc.TargetWaypointIndex + stepOffset) % wpCount;
                        }
                    }

                    if (resetWindow)
                    {
                        nav.StuckAnchorPos = prevPos;
                        nav.StuckWindowTimer = 0f;
                    }

                    if (nowTime < nav.UnwedgeUntilTime)
                    {
                        GroundedBotNavMath.YawToHorizontalDir(nav.UnwedgeYawDeg, out moveX, out moveZ);
                        steered = true;
                    }

                    // 3-Ray whisker obstacle avoidance in Sky Arenas
                    float preWhiskerX = moveX;
                    float preWhiskerZ = moveZ;
                    EvaluateNpcHorizontalWhiskers(prevPos, moveX, moveZ, npc.Id, out moveX, out moveZ);
                    if (Mathf.Abs(moveX - preWhiskerX) > 0.02f || Mathf.Abs(moveZ - preWhiskerZ) > 0.02f)
                    {
                        steered = true;
                    }

                    nextPos = new Vector3(
                        prevPos.x + moveX * moveDist,
                        prevPos.y,
                        prevPos.z + moveZ * moveDist);

                    if (isGreatHall)
                    {
                        float lx = Mathf.Clamp(nextPos.x - arenaOrigin.x, -GreatHallInteriorHalfX, GreatHallInteriorHalfX);
                        float lz = Mathf.Clamp(nextPos.z - arenaOrigin.z, -GreatHallInteriorHalfZ, GreatHallInteriorHalfZ);
                        nextPos.x = arenaOrigin.x + lx;
                        nextPos.z = arenaOrigin.z + lz;
                    }
                    else
                    {
                        Vector3 fromCenter = nextPos - arenaOrigin;
                        fromCenter.y = 0f;
                        if (fromCenter.sqrMagnitude > maxArenaRadiusSq)
                        {
                            fromCenter = fromCenter.normalized * maxArenaRadius;
                            nextPos = new Vector3(arenaOrigin.x + fromCenter.x, nextPos.y, arenaOrigin.z + fromCenter.z);
                        }
                    }

                    if (steered)
                    {
                        float steeredYaw = Mathf.Atan2(moveX, moveZ) * Mathf.Rad2Deg;
                        npc.YawDeg = Mathf.MoveTowardsAngle(npc.YawDeg, steeredYaw, 320f * dt);
                    }
                }
                else
                {
                    nav.StuckAnchorPos = prevPos;
                    nav.StuckWindowTimer = 0f;
                }

                npc.Position = new GuessWhoVec3(nextPos.x, nextPos.y, nextPos.z);
                nav.PrevPosition = nextPos;
            }
        }

        private static bool TryGetNpcTargetPosition(GuessWhoNpcState npc, out GuessWhoVec3 targetPos)
        {
            IReadOnlyList<GuessWhoPoiNode> pois = ServerSim.AmbientPois;
            if (npc.TargetAmbientPoiIndex >= 0 && npc.TargetAmbientPoiIndex < pois.Count)
            {
                targetPos = pois[npc.TargetAmbientPoiIndex].Position;
                return true;
            }

            IReadOnlyList<GuessWhoVec3> waypoints = ServerSim.Waypoints;
            if (npc.TargetWaypointIndex >= 0 && npc.TargetWaypointIndex < waypoints.Count)
            {
                targetPos = waypoints[npc.TargetWaypointIndex];
                return true;
            }

            targetPos = npc.Position;
            return false;
        }

        private static void ApplyGroundedNpcNavigation(float dt, float nowTime)
        {
            Vector3 arenaOrigin = PropHuntState.ArenaOrigin;
            float maxArenaRadius = Mathf.Max(12f, _serverArenaRadius * 0.92f);
            float maxArenaRadiusSq = maxArenaRadius * maxArenaRadius;
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;

            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                Vector3 simPos = ToUnityVec(npc.Position);
                if (!GroundedNpcNavStates.TryGetValue(npc.Id, out GroundedNpcNavState nav))
                {
                    nav = new GroundedNpcNavState
                    {
                        PrevPosition = simPos,
                        StuckAnchorPos = simPos,
                        Initialized = true
                    };
                    GroundedNpcNavStates[npc.Id] = nav;
                }

                Vector3 prevPos = nav.PrevPosition;
                float dx = simPos.x - prevPos.x;
                float dz = simPos.z - prevPos.z;
                float moveDistSq = dx * dx + dz * dz;
                bool isMoving = moveDistSq > 0.00001f;

                Vector3 nextPos = simPos;
                if (isMoving)
                {
                    float moveDist = Mathf.Sqrt(moveDistSq);
                    float moveX = dx / moveDist;
                    float moveZ = dz / moveDist;
                    bool steered = false;

                    // 0. Great Hall ground-floor corridor routing around hearth & banquet tables
                    if (IsActiveArenaVikingGreatHall() &&
                        (prevPos.y - arenaOrigin.y) < GroundedBotNavMath.GreatHallGroundCeilingThresholdY &&
                        TryGetNpcTargetPosition(npc, out GuessWhoVec3 targetPos) &&
                        GroundedBotNavMath.ResolveGreatHallGroundCorridorGoal(
                            prevPos.x - arenaOrigin.x,
                            prevPos.z - arenaOrigin.z,
                            targetPos.X - arenaOrigin.x,
                            targetPos.Z - arenaOrigin.z,
                            out float corrLx,
                            out float corrLz))
                    {
                        float cdx = (arenaOrigin.x + corrLx) - prevPos.x;
                        float cdz = (arenaOrigin.z + corrLz) - prevPos.z;
                        if (cdx * cdx + cdz * cdz > 0.04f)
                        {
                            GroundedBotNavMath.NormalizeHorizontal(cdx, cdz, out moveX, out moveZ);
                            steered = true;
                        }
                    }

                    // 1. Stuck-unwedge rotation (1.1s window, < 0.35m displacement -> deterministic 80-115 deg turn)
                    nav.StuckWindowTimer += dt;
                    if (GroundedBotNavMath.ComputeUnwedgeHeading(
                            npc.YawDeg,
                            nav.StuckAnchorPos.x,
                            nav.StuckAnchorPos.z,
                            prevPos.x,
                            prevPos.z,
                            nav.StuckWindowTimer,
                            isAttemptingMove: true,
                            attemptSeed: npc.Id * 23 + nav.UnwedgeAttemptCount,
                            out float unwedgeYaw,
                            out bool resetWindow))
                    {
                        nav.UnwedgeAttemptCount++;
                        nav.UnwedgeYawDeg = unwedgeYaw;
                        nav.UnwedgeUntilTime = nowTime + GroundedBotNavMath.UnwedgeDurationSeconds;
                        if (nav.UnwedgeAttemptCount % 2 == 0 && ServerSim.Waypoints.Count > 1)
                        {
                            npc.TargetAmbientPoiIndex = -1;
                            int wpCount = ServerSim.Waypoints.Count;
                            int stepOffset = 1 + (npc.Id % (wpCount - 1));
                            npc.TargetWaypointIndex = (npc.TargetWaypointIndex + stepOffset) % wpCount;
                        }
                    }

                    if (resetWindow)
                    {
                        nav.StuckAnchorPos = prevPos;
                        nav.StuckWindowTimer = 0f;
                    }

                    if (nowTime < nav.UnwedgeUntilTime)
                    {
                        GroundedBotNavMath.YawToHorizontalDir(nav.UnwedgeYawDeg, out moveX, out moveZ);
                        steered = true;
                    }

                    // 2. 3-Ray whisker obstacle avoidance (forward 1.5m, +/-35 deg)
                    float preWhiskerX = moveX;
                    float preWhiskerZ = moveZ;
                    EvaluateNpcHorizontalWhiskers(prevPos, moveX, moveZ, npc.Id, out moveX, out moveZ);
                    if (Mathf.Abs(moveX - preWhiskerX) > 0.02f || Mathf.Abs(moveZ - preWhiskerZ) > 0.02f)
                    {
                        steered = true;
                    }

                    // 3. Coastal/pond water recovery (< 29.8f -> clamp swim Y 29.6f + steer uphill toward dry arena center)
                    if (GroundedBotNavMath.ComputeWaterRecoverySteer(
                            prevPos.x,
                            prevPos.y,
                            prevPos.z,
                            arenaOrigin.x,
                            arenaOrigin.z,
                            moveX,
                            moveZ,
                            out float waterClampedY,
                            out moveX,
                            out moveZ))
                    {
                        prevPos.y = waterClampedY;
                        steered = true;
                    }

                    nextPos = new Vector3(
                        prevPos.x + moveX * moveDist,
                        prevPos.y,
                        prevPos.z + moveZ * moveDist);

                    Vector3 fromCenter = nextPos - arenaOrigin;
                    fromCenter.y = 0f;
                    if (fromCenter.sqrMagnitude > maxArenaRadiusSq)
                    {
                        fromCenter = fromCenter.normalized * maxArenaRadius;
                        nextPos = new Vector3(arenaOrigin.x + fromCenter.x, nextPos.y, arenaOrigin.z + fromCenter.z);
                    }

                    if (steered)
                    {
                        float steeredYaw = Mathf.Atan2(moveX, moveZ) * Mathf.Rad2Deg;
                        npc.YawDeg = Mathf.MoveTowardsAngle(npc.YawDeg, steeredYaw, 320f * dt);
                    }
                }
                else
                {
                    GroundedBotNavMath.ComputeUnwedgeHeading(
                        npc.YawDeg,
                        nav.StuckAnchorPos.x,
                        nav.StuckAnchorPos.z,
                        prevPos.x,
                        prevPos.z,
                        nav.StuckWindowTimer,
                        isAttemptingMove: false,
                        attemptSeed: npc.Id,
                        out _,
                        out bool resetWindow);
                    if (resetWindow)
                    {
                        nav.StuckAnchorPos = prevPos;
                        nav.StuckWindowTimer = 0f;
                    }

                    if (GroundedBotNavMath.ComputeWaterRecoverySteer(
                            prevPos.x,
                            prevPos.y,
                            prevPos.z,
                            arenaOrigin.x,
                            arenaOrigin.z,
                            0f,
                            1f,
                            out float waterClampedY,
                            out float rescueX,
                            out float rescueZ))
                    {
                        float step = GuessWhoSimulation.NormalStrollSpeed * dt;
                        nextPos = new Vector3(
                            prevPos.x + rescueX * step,
                            waterClampedY,
                            prevPos.z + rescueZ * step);
                        prevPos.y = waterClampedY;
                    }
                }

                // 4. Dual-layer ground & stair snapping (rayStartY capped below hall roof height so villagers
                // never float in mid-air or snap onto an 8m roof!)
                bool hasGround = GroundedArenaLocator.TrySampleGroundHeight(nextPos, out float groundY);
                float rayStartY = ComputeRoofSafeRayStartY(prevPos.y, arenaOrigin.y);
                bool hasStructureHit = Physics.Raycast(
                    new Vector3(nextPos.x, rayStartY, nextPos.z),
                    Vector3.down,
                    out RaycastHit floorHit,
                    8.0f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore);
                float structureY = hasStructureHit ? floorHit.point.y : 0f;

                float snappedY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                    prevPos.y,
                    hasGround,
                    groundY,
                    hasStructureHit,
                    structureY,
                    arenaOrigin.y,
                    dt);
                if (hasStructureHit && !PropHuntState.IsOpenWorldMatch && structureY <= arenaOrigin.y + IndoorHallRayCeilingOffsetY)
                {
                    snappedY = structureY;
                }

                if (snappedY < GroundedBotNavMath.WaterSubmergeThresholdY)
                {
                    snappedY = GroundedBotNavMath.SwimSurfaceClampY;
                }

                // Prevent any VikingGreatHall villager from stepping inside the roaring central hearth aisle or clipping through banquet tables.
                if (IsActiveArenaVikingGreatHall() &&
                    PushOutOfGreatHallBlockedFootprint(
                        nextPos.x - arenaOrigin.x,
                        nextPos.z - arenaOrigin.z,
                        out float safeLx,
                        out float safeLz))
                {
                    nextPos.x = arenaOrigin.x + safeLx;
                    nextPos.z = arenaOrigin.z + safeLz;
                }

                npc.Position = new GuessWhoVec3(nextPos.x, snappedY, nextPos.z);
                nav.PrevPosition = new Vector3(nextPos.x, snappedY, nextPos.z);
            }
        }

        private static float ComputeRoofSafeRayStartY(float currentY, float arenaOriginY)
        {
            if (!PropHuntState.IsOpenWorldMatch && arenaOriginY > -500f)
            {
                return Mathf.Min(currentY + 1.2f, arenaOriginY + IndoorHallRayCeilingOffsetY);
            }

            return currentY + 1.2f;
        }

        private static void SnapSkyHallNpcsToFloor()
        {
            Vector3 arenaOrigin = PropHuntState.ArenaOrigin;
            bool isGreatHall = IsActiveArenaVikingGreatHall();
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                Vector3 pos = ToUnityVec(npc.Position);
                if (isGreatHall &&
                    PushOutOfGreatHallBlockedFootprint(
                        pos.x - arenaOrigin.x,
                        pos.z - arenaOrigin.z,
                        out float safeLx,
                        out float safeLz))
                {
                    pos.x = arenaOrigin.x + safeLx;
                    pos.z = arenaOrigin.z + safeLz;
                }

                float rayStartY = ComputeRoofSafeRayStartY(pos.y, arenaOrigin.y);
                if (Physics.Raycast(
                        new Vector3(pos.x, rayStartY, pos.z),
                        Vector3.down,
                        out RaycastHit hit,
                        8.0f,
                        FloorRayMask,
                        QueryTriggerInteraction.Ignore) &&
                    hit.point.y >= arenaOrigin.y - 2.5f)
                {
                    npc.Position = new GuessWhoVec3(pos.x, hit.point.y, pos.z);
                }
                else if (isGreatHall)
                {
                    npc.Position = new GuessWhoVec3(pos.x, pos.y, pos.z);
                }
            }
        }

        private static Vector3 SnapClientNpcPositionToFloor(Vector3 pos)
        {
            Vector3 arenaOrigin = PropHuntState.ArenaOrigin;
            bool hasOrigin = arenaOrigin.sqrMagnitude > 1f;
            float rayStartY = hasOrigin
                ? ComputeRoofSafeRayStartY(pos.y, arenaOrigin.y)
                : (pos.y + 1.2f);

            if (Physics.Raycast(
                    new Vector3(pos.x, rayStartY, pos.z),
                    Vector3.down,
                    out RaycastHit hit,
                    8.0f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (!hasOrigin ||
                    arenaOrigin.y < PropHuntState.SkyArenaMinAltitudeY ||
                    hit.point.y >= arenaOrigin.y - 2.5f)
                {
                    pos.y = hit.point.y;
                }

                return pos;
            }

            if (hasOrigin &&
                arenaOrigin.y < PropHuntState.SkyArenaMinAltitudeY &&
                GroundedArenaLocator.TrySampleGroundHeight(pos, out float groundY))
            {
                pos.y = Mathf.Max(groundY, GroundedBotNavMath.SwimSurfaceClampY);
            }

            return pos;
        }

        private static void EvaluateNpcHorizontalWhiskers(
            Vector3 currentPos,
            float desiredDirX,
            float desiredDirZ,
            byte npcId,
            out float steerX,
            out float steerZ)
        {
            GroundedBotNavMath.NormalizeHorizontal(desiredDirX, desiredDirZ, out float fwdX, out float fwdZ);
            GroundedBotNavMath.RotateHorizontal(fwdX, fwdZ, -GroundedBotNavMath.WhiskerAngleDegrees, out float leftX, out float leftZ);
            GroundedBotNavMath.RotateHorizontal(fwdX, fwdZ, GroundedBotNavMath.WhiskerAngleDegrees, out float rightX, out float rightZ);

            Vector3 rayOrigin = currentPos + Vector3.up * 0.85f;
            float range = GroundedBotNavMath.WhiskerForwardRangeMeters;

            bool fwdBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(fwdX, 0f, fwdZ),
                out RaycastHit fwdHit,
                range,
                NpcObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float fwdClear = fwdBlocked ? fwdHit.distance : range;

            bool leftBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(leftX, 0f, leftZ),
                out RaycastHit leftHit,
                range,
                NpcObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float leftClear = leftBlocked ? leftHit.distance : range;

            bool rightBlocked = Physics.Raycast(
                rayOrigin,
                new Vector3(rightX, 0f, rightZ),
                out RaycastHit rightHit,
                range,
                NpcObstacleWhiskerMask,
                QueryTriggerInteraction.Ignore);
            float rightClear = rightBlocked ? rightHit.distance : range;

            int preferTurnSign = (npcId % 2 == 0) ? 1 : -1;
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                fwdX,
                fwdZ,
                fwdBlocked,
                fwdClear,
                leftBlocked,
                leftClear,
                rightBlocked,
                rightClear,
                preferTurnSign,
                out steerX,
                out steerZ);
        }

        private static Vector3 SnapToArenaFloor(Vector3 pos, float fallbackY)
        {
            if (fallbackY < PropHuntState.SkyArenaMinAltitudeY)
            {
                bool hasGround = GroundedArenaLocator.TrySampleGroundHeight(pos, out float groundY);
                float refY = hasGround ? groundY : fallbackY;
                float currentRefY = pos.y > -500f && Mathf.Abs(pos.y - refY) <= 4.0f ? pos.y : refY;
                float rayStartY = ComputeRoofSafeRayStartY(currentRefY, fallbackY);
                bool hasStructureHit = Physics.Raycast(
                    new Vector3(pos.x, rayStartY, pos.z),
                    Vector3.down,
                    out RaycastHit groundHit,
                    8.0f,
                    FloorRayMask,
                    QueryTriggerInteraction.Ignore);
                float structureY = hasStructureHit ? groundHit.point.y : 0f;

                float snappedY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                    currentRefY,
                    hasGround,
                    groundY,
                    hasStructureHit,
                    structureY,
                    fallbackY,
                    dt: 1.0f,
                    maxStepRate: 0f);
                if (hasStructureHit && !PropHuntState.IsOpenWorldMatch && structureY <= fallbackY + IndoorHallRayCeilingOffsetY)
                {
                    snappedY = structureY;
                }

                float clampedY = Mathf.Max(snappedY, GroundedBotNavMath.SwimSurfaceClampY);
                return new Vector3(pos.x, clampedY, pos.z);
            }

            float skyRayStartY = ComputeRoofSafeRayStartY(pos.y, fallbackY);
            if (Physics.Raycast(new Vector3(pos.x, skyRayStartY, pos.z), Vector3.down, out RaycastHit hit, 8.0f, FloorRayMask))
            {
                if (hit.point.y >= fallbackY - 2.5f)
                {
                    return new Vector3(pos.x, hit.point.y, pos.z);
                }
            }

            return new Vector3(pos.x, Mathf.Max(fallbackY, pos.y), pos.z);
        }

        internal static void ApplyGuessWhoNpcCapeOverride(
            VikingVisualCloneFactory.ClonedVikingVisual visual,
            byte variantId)
        {
            if (visual == null ||
                !visual.IsRealPlayerMesh ||
                visual.VisEquipment == null ||
                GUIManager.IsHeadless())
            {
                return;
            }

            string capeName = GetGuessWhoNpcCapeItem(variantId);
            string resolvedCape = string.IsNullOrEmpty(capeName)
                ? string.Empty
                : VikingVisualCloneFactory.ResolveSafeVisItemName(capeName);
            int capeHash = string.IsNullOrEmpty(resolvedCape) ? 0 : resolvedCape.GetStableHashCode();

            visual.VisEquipment.m_isPlayer = true;
            visual.VisEquipment.SetShoulderItem(capeHash, 0, 1);
            visual.VisEquipment.UpdateVisuals();
        }

        private static bool IsWithinHorizontalDistanceOfAny(
            GuessWhoVec3 candidate,
            IReadOnlyList<GuessWhoVec3> existing,
            float minDistSq)
        {
            for (int i = 0; i < existing.Count; i++)
            {
                if (candidate.HorizontalDistanceSq(existing[i]) < minDistSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static void EnforceGreatHallSpawnSeparation(Vector3 arenaOrigin)
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            IReadOnlyList<GuessWhoVec3> waypoints = ServerSim.Waypoints;
            if (npcs.Count == 0 || waypoints.Count == 0)
            {
                return;
            }

            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                bool blocked = IsGreatHallBlockedFootprint(
                    npc.Position.X - arenaOrigin.x,
                    npc.Position.Z - arenaOrigin.z);
                bool tooClose = false;
                for (int prev = 0; prev < i; prev++)
                {
                    if (npc.Position.HorizontalDistanceSq(npcs[prev].Position) < GreatHallMinNpcSeparationSq)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (!blocked && !tooClose)
                {
                    continue;
                }

                int bestIdx = -1;
                float bestMinDistSq = -1f;
                int startOffset = (npc.Id * 7) % waypoints.Count;
                for (int step = 0; step < waypoints.Count; step++)
                {
                    int wpIdx = (startOffset + step) % waypoints.Count;
                    GuessWhoVec3 cand = waypoints[wpIdx];
                    if (IsGreatHallBlockedFootprint(cand.X - arenaOrigin.x, cand.Z - arenaOrigin.z))
                    {
                        continue;
                    }

                    float minDistSq = float.MaxValue;
                    for (int prev = 0; prev < i; prev++)
                    {
                        float dSq = cand.HorizontalDistanceSq(npcs[prev].Position);
                        if (dSq < minDistSq)
                        {
                            minDistSq = dSq;
                        }
                    }

                    if (minDistSq >= GreatHallMinNpcSeparationSq)
                    {
                        bestIdx = wpIdx;
                        break;
                    }

                    if (minDistSq > bestMinDistSq)
                    {
                        bestMinDistSq = minDistSq;
                        bestIdx = wpIdx;
                    }
                }

                if (bestIdx >= 0)
                {
                    Vector3 snapped = SnapToArenaFloor(ToUnityVec(waypoints[bestIdx]), arenaOrigin.y);
                    npc.Position = ToSimVec(snapped);
                }
            }
        }

        private static void EnforceGreatHallPatrolTargetSeparation(Vector3 arenaOrigin)
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            IReadOnlyList<GuessWhoVec3> waypoints = ServerSim.Waypoints;
            IReadOnlyList<GuessWhoPoiNode> ambientPois = ServerSim.AmbientPois;
            if (npcs.Count == 0 || waypoints.Count == 0)
            {
                return;
            }

            ScratchClaimedPatrolTargets.Clear();
            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                bool hasAmbientTarget = npc.TargetAmbientPoiIndex >= 0 && npc.TargetAmbientPoiIndex < ambientPois.Count;
                bool hasWaypointTarget = npc.TargetWaypointIndex >= 0 && npc.TargetWaypointIndex < waypoints.Count;
                GuessWhoVec3 target = hasAmbientTarget
                    ? ambientPois[npc.TargetAmbientPoiIndex].Position
                    : (hasWaypointTarget ? waypoints[npc.TargetWaypointIndex] : npc.Position);

                bool blocked = IsGreatHallBlockedFootprint(target.X - arenaOrigin.x, target.Z - arenaOrigin.z);
                bool collidesWithClaimed = IsWithinHorizontalDistanceOfAny(
                    target,
                    ScratchClaimedPatrolTargets,
                    GreatHallMinNpcSeparationSq);

                if (blocked || collidesWithClaimed || (!hasAmbientTarget && !hasWaypointTarget))
                {
                    int bestIdx = -1;
                    float bestScoreDistSq = -1f;
                    int startOffset = (npc.Id * 11 + i * 3) % waypoints.Count;
                    for (int step = 0; step < waypoints.Count; step++)
                    {
                        int wpIdx = (startOffset + step) % waypoints.Count;
                        GuessWhoVec3 cand = waypoints[wpIdx];
                        if (IsGreatHallBlockedFootprint(cand.X - arenaOrigin.x, cand.Z - arenaOrigin.z))
                        {
                            continue;
                        }

                        if (cand.HorizontalDistanceSq(npc.Position) < 1.5f * 1.5f)
                        {
                            continue;
                        }

                        float minClaimedSq = float.MaxValue;
                        for (int c = 0; c < ScratchClaimedPatrolTargets.Count; c++)
                        {
                            float dSq = cand.HorizontalDistanceSq(ScratchClaimedPatrolTargets[c]);
                            if (dSq < minClaimedSq)
                            {
                                minClaimedSq = dSq;
                            }
                        }

                        if (minClaimedSq >= GreatHallMinNpcSeparationSq)
                        {
                            bestIdx = wpIdx;
                            break;
                        }

                        if (minClaimedSq > bestScoreDistSq)
                        {
                            bestScoreDistSq = minClaimedSq;
                            bestIdx = wpIdx;
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        npc.TargetAmbientPoiIndex = -1;
                        npc.TargetWaypointIndex = bestIdx;
                        target = waypoints[bestIdx];
                        float dx = target.X - npc.Position.X;
                        float dz = target.Z - npc.Position.Z;
                        if (dx * dx + dz * dz > 1e-4f)
                        {
                            npc.DesiredYawDeg = Mathf.Repeat(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 360f);
                        }
                    }
                }

                ScratchClaimedPatrolTargets.Add(target);
            }
        }

        private static void EnforceGreatHallRuntimeNpcSeparation(Vector3 arenaOrigin, bool isGrounded)
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            int count = npcs.Count;
            if (count < 2)
            {
                return;
            }

            const float targetSep = GreatHallMinNpcSeparationMeters + 0.04f;
            for (int pass = 0; pass < 2; pass++)
            {
                bool anyMoved = false;
                for (int i = 0; i < count; i++)
                {
                    GuessWhoNpcState a = npcs[i];
                    for (int j = i + 1; j < count; j++)
                    {
                        GuessWhoNpcState b = npcs[j];
                        float dx = b.Position.X - a.Position.X;
                        float dz = b.Position.Z - a.Position.Z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq >= GreatHallMinNpcSeparationSq)
                        {
                            continue;
                        }

                        float nx;
                        float nz;
                        float dist;
                        if (distSq < 1e-5f)
                        {
                            float ang = ((a.Id * 37 + b.Id * 13) % 360) * Mathf.Deg2Rad;
                            nx = Mathf.Cos(ang);
                            nz = Mathf.Sin(ang);
                            dist = 0f;
                        }
                        else
                        {
                            dist = Mathf.Sqrt(distSq);
                            nx = dx / dist;
                            nz = dz / dist;
                        }

                        float halfPush = (targetSep - dist) * 0.5f;
                        float aLocalX = Mathf.Clamp((a.Position.X - nx * halfPush) - arenaOrigin.x, -GreatHallInteriorHalfX, GreatHallInteriorHalfX);
                        float aLocalZ = Mathf.Clamp((a.Position.Z - nz * halfPush) - arenaOrigin.z, -GreatHallInteriorHalfZ, GreatHallInteriorHalfZ);
                        PushOutOfGreatHallBlockedFootprint(aLocalX, aLocalZ, out aLocalX, out aLocalZ);

                        float bLocalX = Mathf.Clamp((b.Position.X + nx * halfPush) - arenaOrigin.x, -GreatHallInteriorHalfX, GreatHallInteriorHalfX);
                        float bLocalZ = Mathf.Clamp((b.Position.Z + nz * halfPush) - arenaOrigin.z, -GreatHallInteriorHalfZ, GreatHallInteriorHalfZ);
                        PushOutOfGreatHallBlockedFootprint(bLocalX, bLocalZ, out bLocalX, out bLocalZ);

                        Vector3 aPos = SnapToArenaFloor(new Vector3(arenaOrigin.x + aLocalX, a.Position.Y, arenaOrigin.z + aLocalZ), arenaOrigin.y);
                        Vector3 bPos = SnapToArenaFloor(new Vector3(arenaOrigin.x + bLocalX, b.Position.Y, arenaOrigin.z + bLocalZ), arenaOrigin.y);

                        a.Position = ToSimVec(aPos);
                        b.Position = ToSimVec(bPos);
                        if (isGrounded)
                        {
                            if (GroundedNpcNavStates.TryGetValue(a.Id, out GroundedNpcNavState navA))
                            {
                                navA.PrevPosition = aPos;
                            }

                            if (GroundedNpcNavStates.TryGetValue(b.Id, out GroundedNpcNavState navB))
                            {
                                navB.PrevPosition = bPos;
                            }
                        }

                        anyMoved = true;
                    }
                }

                if (!anyMoved)
                {
                    break;
                }
            }
        }

        private static void EnforceGeneralPatrolTargetSeparation()
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            IReadOnlyList<GuessWhoVec3> waypoints = ServerSim.Waypoints;
            IReadOnlyList<GuessWhoPoiNode> ambientPois = ServerSim.AmbientPois;
            if (npcs.Count == 0 || waypoints.Count <= 1)
            {
                return;
            }

            const float minSepSq = 1.60f * 1.60f;
            ScratchClaimedPatrolTargets.Clear();
            for (int i = 0; i < npcs.Count; i++)
            {
                GuessWhoNpcState npc = npcs[i];
                bool hasAmbientTarget = npc.TargetAmbientPoiIndex >= 0 && npc.TargetAmbientPoiIndex < ambientPois.Count;
                bool hasWaypointTarget = npc.TargetWaypointIndex >= 0 && npc.TargetWaypointIndex < waypoints.Count;
                GuessWhoVec3 target = hasAmbientTarget
                    ? ambientPois[npc.TargetAmbientPoiIndex].Position
                    : (hasWaypointTarget ? waypoints[npc.TargetWaypointIndex] : npc.Position);

                bool collidesWithClaimed = IsWithinHorizontalDistanceOfAny(target, ScratchClaimedPatrolTargets, minSepSq);
                if (collidesWithClaimed || (!hasAmbientTarget && !hasWaypointTarget))
                {
                    int bestIdx = -1;
                    float bestScoreDistSq = -1f;
                    int startOffset = (npc.Id * 11 + i * 3) % waypoints.Count;
                    for (int step = 0; step < waypoints.Count; step++)
                    {
                        int wpIdx = (startOffset + step) % waypoints.Count;
                        GuessWhoVec3 cand = waypoints[wpIdx];
                        if (cand.HorizontalDistanceSq(npc.Position) < 1.5f * 1.5f)
                        {
                            continue;
                        }

                        float minClaimedSq = float.MaxValue;
                        for (int c = 0; c < ScratchClaimedPatrolTargets.Count; c++)
                        {
                            float dSq = cand.HorizontalDistanceSq(ScratchClaimedPatrolTargets[c]);
                            if (dSq < minClaimedSq)
                            {
                                minClaimedSq = dSq;
                            }
                        }

                        if (minClaimedSq >= minSepSq)
                        {
                            bestIdx = wpIdx;
                            break;
                        }

                        if (minClaimedSq > bestScoreDistSq)
                        {
                            bestScoreDistSq = minClaimedSq;
                            bestIdx = wpIdx;
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        npc.TargetAmbientPoiIndex = -1;
                        npc.TargetWaypointIndex = bestIdx;
                        target = waypoints[bestIdx];
                        float dx = target.X - npc.Position.X;
                        float dz = target.Z - npc.Position.Z;
                        if (dx * dx + dz * dz > 1e-4f)
                        {
                            npc.DesiredYawDeg = Mathf.Repeat(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 360f);
                        }
                    }
                }

                ScratchClaimedPatrolTargets.Add(target);
            }
        }

        private static void EnforceGeneralRuntimeNpcSeparation(Vector3 arenaOrigin, bool isGrounded)
        {
            IReadOnlyList<GuessWhoNpcState> npcs = ServerSim.Npcs;
            int count = npcs.Count;
            if (count < 2)
            {
                return;
            }

            const float minSep = 1.38f;
            const float minSepSq = minSep * minSep;
            const float targetSep = minSep + 0.04f;
            float maxRadius = Mathf.Max(8f, _serverArenaRadius * 0.94f);
            float maxRadiusSq = maxRadius * maxRadius;

            for (int pass = 0; pass < 2; pass++)
            {
                bool anyMoved = false;
                for (int i = 0; i < count; i++)
                {
                    GuessWhoNpcState a = npcs[i];
                    for (int j = i + 1; j < count; j++)
                    {
                        GuessWhoNpcState b = npcs[j];
                        if (Mathf.Abs(a.Position.Y - b.Position.Y) > 2.4f)
                        {
                            continue;
                        }

                        float dx = b.Position.X - a.Position.X;
                        float dz = b.Position.Z - a.Position.Z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq >= minSepSq)
                        {
                            continue;
                        }

                        float nx;
                        float nz;
                        float dist;
                        if (distSq < 1e-5f)
                        {
                            float ang = ((a.Id * 37 + b.Id * 13) % 360) * Mathf.Deg2Rad;
                            nx = Mathf.Cos(ang);
                            nz = Mathf.Sin(ang);
                            dist = 0f;
                        }
                        else
                        {
                            dist = Mathf.Sqrt(distSq);
                            nx = dx / dist;
                            nz = dz / dist;
                        }

                        float halfPush = (targetSep - dist) * 0.5f;
                        Vector3 aRaw = new Vector3(a.Position.X - nx * halfPush, a.Position.Y, a.Position.Z - nz * halfPush);
                        Vector3 bRaw = new Vector3(b.Position.X + nx * halfPush, b.Position.Y, b.Position.Z + nz * halfPush);

                        Vector3 aOff = aRaw - arenaOrigin;
                        aOff.y = 0f;
                        if (aOff.sqrMagnitude > maxRadiusSq)
                        {
                            aOff = aOff.normalized * maxRadius;
                            aRaw = new Vector3(arenaOrigin.x + aOff.x, aRaw.y, arenaOrigin.z + aOff.z);
                        }

                        Vector3 bOff = bRaw - arenaOrigin;
                        bOff.y = 0f;
                        if (bOff.sqrMagnitude > maxRadiusSq)
                        {
                            bOff = bOff.normalized * maxRadius;
                            bRaw = new Vector3(arenaOrigin.x + bOff.x, bRaw.y, arenaOrigin.z + bOff.z);
                        }

                        Vector3 aPos = SnapToArenaFloor(aRaw, arenaOrigin.y);
                        Vector3 bPos = SnapToArenaFloor(bRaw, arenaOrigin.y);
                        a.Position = ToSimVec(aPos);
                        b.Position = ToSimVec(bPos);

                        if (GroundedNpcNavStates.TryGetValue(a.Id, out GroundedNpcNavState navA))
                        {
                            navA.PrevPosition = aPos;
                        }

                        if (GroundedNpcNavStates.TryGetValue(b.Id, out GroundedNpcNavState navB))
                        {
                            navB.PrevPosition = bPos;
                        }

                        _ = isGrounded;
                        anyMoved = true;
                    }
                }

                if (!anyMoved)
                {
                    break;
                }
            }
        }

        private static float HorizontalDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static GuessWhoVec3 ToSimVec(Vector3 v)
        {
            return new GuessWhoVec3(v.x, v.y, v.z);
        }

        private static Vector3 ToUnityVec(GuessWhoVec3 v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }
    }
}
