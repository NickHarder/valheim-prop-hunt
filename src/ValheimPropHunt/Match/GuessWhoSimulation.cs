using System;
using System.Collections.Generic;

namespace ValheimPropHunt.Match
{
    /// <summary>
    /// Pure C# 3D vector struct for Guess Who crowd simulation (zero UnityEngine dependency
    /// so ValheimPropHunt.Tests on net8.0 can compile and unit-test it directly).
    /// </summary>
    public struct GuessWhoVec3
    {
        public float X;
        public float Y;
        public float Z;

        public GuessWhoVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float HorizontalDistanceSq(GuessWhoVec3 other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return dx * dx + dz * dz;
        }

        public float HorizontalDistance(GuessWhoVec3 other)
        {
            return (float)Math.Sqrt(HorizontalDistanceSq(other));
        }

        public float DistanceSq(GuessWhoVec3 other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        public static GuessWhoVec3 operator +(GuessWhoVec3 a, GuessWhoVec3 b)
        {
            return new GuessWhoVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static GuessWhoVec3 operator -(GuessWhoVec3 a, GuessWhoVec3 b)
        {
            return new GuessWhoVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static GuessWhoVec3 operator *(GuessWhoVec3 v, float scale)
        {
            return new GuessWhoVec3(v.X * scale, v.Y * scale, v.Z * scale);
        }

        public override string ToString()
        {
            return $"({X:0.##}, {Y:0.##}, {Z:0.##})";
        }
    }

    public enum GuessWhoNpcAnimState : byte
    {
        Idle = 0,
        Walk = 1,
        Emote = 2,
        Scatter = 3,
        InspectTask = 4,
        SocialChat = 5,
        JogBurst = 6,
        Hop = 7,
        SitBench = 8,
        HammerWork = 9,
        WarmHearth = 10
    }

    public enum GuessWhoPoiKind : byte
    {
        None = 0,
        Bench = 1,
        Workbench = 2,
        Hearth = 3
    }

    public readonly struct GuessWhoPoiNode
    {
        public readonly GuessWhoPoiKind Kind;
        public readonly GuessWhoVec3 Position;
        public readonly float FacingYawDeg;

        public GuessWhoPoiNode(GuessWhoPoiKind kind, GuessWhoVec3 position, float facingYawDeg)
        {
            Kind = kind;
            Position = position;
            FacingYawDeg = facingYawDeg;
        }
    }

    public sealed class GuessWhoNpcState
    {
        public byte Id;
        public byte VariantId;
        public GuessWhoVec3 Position;
        public float YawDeg;
        public GuessWhoNpcAnimState AnimState;
        public int TargetWaypointIndex;
        public float StateTimer;
        public float ScatterUntil;
        public byte EmoteVariant;
        public float CurrentSpeed;

        internal float DesiredYawDeg;
        internal bool IsTurning;
        internal float ScatterDirX;
        internal float ScatterDirZ;
        internal bool HasScatterDir;
        internal float JogBurstUntil;
        internal float HopUntil;
        internal float StepAsideCooldownUntil;
        internal float RedirectCooldownUntil;
        internal float SocialCooldownUntil;
        internal float SuspicionClearUntil;
        internal float AmbientPoiCooldownUntil;
        internal int TargetAmbientPoiIndex = -1;
        internal byte SocialPartnerId;
    }

    public sealed class GuessWhoTaskNode
    {
        public int TaskIndex;
        public GuessWhoVec3 Position;
        public bool Completed;
    }

    /// <summary>
    /// Pure C# server-authoritative simulation for Guess Who mode:
    /// crowd NPC stroll/pause/emote/turn/scatter state machine, Hider body-swap,
    /// and per-Hider Rune-Touch task nodes.
    /// </summary>
    public sealed class GuessWhoSimulation
    {
        public const int MinNpcCount = 24;
        public const int MaxNpcCount = 36;
        public const int VariantCount = 6;

        public const float NormalStrollSpeed = 2.3f;
        public const float JogBurstSpeed = 4.8f;
        public const float ScatterSpeed = 4.8f;
        public const float DefaultScatterDurationSec = 3.5f;
        public const float DefaultBodySwapRangeMeters = 5.0f;
        public const float DefaultBodySwapCooldownSec = 4.0f;
        public const float DefaultInteractRadius = 2.6f;

        private const float PauseMinSec = 2.0f;
        private const float PauseMaxSec = 6.0f;
        private const float EmoteMinSec = 1.6f;
        private const float EmoteMaxSec = 3.2f;
        private const float InspectTaskMinSec = 2.5f;
        private const float InspectTaskMaxSec = 4.5f;
        private const float SitBenchMinSec = 6.0f;
        private const float SitBenchMaxSec = 13.0f;
        private const float HammerWorkMinSec = 4.5f;
        private const float HammerWorkMaxSec = 8.5f;
        private const float WarmHearthMinSec = 5.5f;
        private const float WarmHearthMaxSec = 11.0f;
        private const float SocialChatMinSec = 4.0f;
        private const float SocialChatMaxSec = 7.0f;
        private const float SocialClusterRangeMeters = 2.4f;
        private const float JogBurstMinSec = 1.2f;
        private const float JogBurstMaxSec = 2.2f;
        private const float HopDurationSec = 0.45f;
        private const float SeekerGazeRadiusMeters = 5.0f;
        private const float SeekerStepAsideRadiusMeters = 1.8f;
        private const float TurnSpeedDegPerSec = 220f;
        private const float ScatterTurnSpeedDegPerSec = 540f;
        private const float WaypointArrivalRadius = 0.45f;
        private const float VerticalToleranceMeters = 3.2f;

        private static readonly IReadOnlyList<GuessWhoTaskNode> EmptyTasks = Array.Empty<GuessWhoTaskNode>();

        private readonly List<GuessWhoNpcState> _npcs = new List<GuessWhoNpcState>(MaxNpcCount);
        private readonly List<GuessWhoVec3> _waypoints = new List<GuessWhoVec3>(64);
        private readonly List<GuessWhoVec3> _taskPoiPositions = new List<GuessWhoVec3>(16);
        private readonly List<GuessWhoPoiNode> _ambientPois = new List<GuessWhoPoiNode>(48);
        private readonly Dictionary<long, List<GuessWhoTaskNode>> _hiderTasks = new Dictionary<long, List<GuessWhoTaskNode>>();
        private readonly Dictionary<long, byte> _hiderVariants = new Dictionary<long, byte>();
        private readonly Dictionary<long, float> _hiderSwapReadyTime = new Dictionary<long, float>();
        private float _socialClusterCheckAccum;

        private Random _rng = new Random(1337);
        private float _centerX;
        private float _centerY;
        private float _centerZ;
        private float _arenaRadius = 16f;

        public IReadOnlyList<GuessWhoNpcState> Npcs => _npcs;
        public IReadOnlyList<GuessWhoVec3> Waypoints => _waypoints;
        public IReadOnlyList<GuessWhoPoiNode> AmbientPois => _ambientPois;
        public bool IsInitialized { get; private set; }

        public void SetAmbientPois(IReadOnlyList<GuessWhoPoiNode> pois)
        {
            _ambientPois.Clear();
            if (pois == null)
            {
                return;
            }

            for (int i = 0; i < pois.Count; i++)
            {
                if (pois[i].Kind != GuessWhoPoiKind.None)
                {
                    _ambientPois.Add(pois[i]);
                }
            }
        }

        public void Initialize(
            IReadOnlyList<GuessWhoVec3> floorWaypoints,
            int npcCount,
            IReadOnlyList<long> hiderPlayerIds,
            int tasksPerHider = 3,
            int seed = 0)
        {
            Reset();

            _rng = seed != 0
                ? new Random(seed)
                : new Random(unchecked(Environment.TickCount * 397 ^ Guid.NewGuid().GetHashCode()));

            if (floorWaypoints != null && floorWaypoints.Count > 0)
            {
                for (int i = 0; i < floorWaypoints.Count; i++)
                {
                    _waypoints.Add(floorWaypoints[i]);
                }
            }
            else
            {
                // Fallback ring of 24 floor waypoints around origin when none are provided.
                for (int i = 0; i < 24; i++)
                {
                    double angle = (i / 24.0) * Math.PI * 2.0;
                    float radius = (i % 2 == 0) ? 10.0f : 5.5f;
                    _waypoints.Add(new GuessWhoVec3(
                        (float)(Math.Cos(angle) * radius),
                        0f,
                        (float)(Math.Sin(angle) * radius)));
                }
            }

            ComputeArenaBounds();

            int clampedCount = npcCount < MinNpcCount
                ? MinNpcCount
                : (npcCount > MaxNpcCount ? MaxNpcCount : npcCount);

            // Build a shuffled waypoint index order so initial NPC spawns are evenly spread.
            int wpCount = _waypoints.Count;
            int[] shuffledOrder = new int[wpCount];
            for (int i = 0; i < wpCount; i++)
            {
                shuffledOrder[i] = i;
            }
            ShuffleIndices(shuffledOrder);

            int variantOffset = _rng.Next(0, VariantCount);
            for (int i = 0; i < clampedCount; i++)
            {
                int wpIdx = shuffledOrder[i % wpCount];
                GuessWhoVec3 spawnPos = _waypoints[wpIdx];
                if (i >= wpCount)
                {
                    // Slight deterministic jitter when more NPCs than distinct waypoints.
                    double jitterAngle = _rng.NextDouble() * Math.PI * 2.0;
                    float jitterDist = 0.65f + (float)_rng.NextDouble() * 0.85f;
                    spawnPos = new GuessWhoVec3(
                        spawnPos.X + (float)(Math.Cos(jitterAngle) * jitterDist),
                        spawnPos.Y,
                        spawnPos.Z + (float)(Math.Sin(jitterAngle) * jitterDist));
                }

                int targetIdx = PickDifferentWaypointIndex(wpIdx);
                float initialYaw = ComputeYawDeg(spawnPos, _waypoints[targetIdx]);

                // Stagger initial animation states so the crowd feels immediately alive.
                int roll = i % 5;
                GuessWhoNpcAnimState initialAnim;
                float stateTimer;
                if (roll == 0)
                {
                    initialAnim = GuessWhoNpcAnimState.Idle;
                    stateTimer = NextRange(PauseMinSec, PauseMaxSec);
                }
                else if (roll == 1)
                {
                    initialAnim = GuessWhoNpcAnimState.Emote;
                    stateTimer = NextRange(EmoteMinSec, EmoteMaxSec);
                }
                else
                {
                    initialAnim = GuessWhoNpcAnimState.Walk;
                    stateTimer = 0f;
                }

                _npcs.Add(new GuessWhoNpcState
                {
                    Id = (byte)(i + 1),
                    VariantId = (byte)((i + variantOffset) % VariantCount),
                    Position = spawnPos,
                    YawDeg = initialYaw,
                    DesiredYawDeg = initialYaw,
                    AnimState = initialAnim,
                    TargetWaypointIndex = targetIdx,
                    StateTimer = stateTimer,
                    ScatterUntil = float.NegativeInfinity,
                    IsTurning = false,
                    HasScatterDir = false
                });
            }

            int clampedTasks = tasksPerHider < 0 ? 0 : tasksPerHider;
            if (hiderPlayerIds != null)
            {
                for (int i = 0; i < hiderPlayerIds.Count; i++)
                {
                    long hiderId = hiderPlayerIds[i];
                    if (hiderId == 0L || _hiderVariants.ContainsKey(hiderId))
                    {
                        continue;
                    }

                    _hiderVariants[hiderId] = (byte)_rng.Next(0, VariantCount);
                    _hiderSwapReadyTime[hiderId] = float.NegativeInfinity;
                    List<GuessWhoTaskNode> assigned = AssignDistinctTaskNodes(clampedTasks);
                    _hiderTasks[hiderId] = assigned;
                    for (int t = 0; t < assigned.Count; t++)
                    {
                        AddUniqueTaskPoi(assigned[t].Position);
                    }
                }
            }

            if (_taskPoiPositions.Count == 0 && _waypoints.Count > 0)
            {
                int fallbackPoiCount = Math.Min(4, _waypoints.Count);
                for (int p = 0; p < fallbackPoiCount; p++)
                {
                    AddUniqueTaskPoi(_waypoints[shuffledOrder[p % wpCount]]);
                }
            }

            IsInitialized = true;
        }

        public void Tick(float dt, float nowTime)
        {
            Tick(dt, nowTime, null);
        }

        public void Tick(float dt, float nowTime, IReadOnlyList<GuessWhoVec3> seekerPositions)
        {
            if (!IsInitialized ||
                dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt) ||
                float.IsNaN(nowTime) || float.IsInfinity(nowTime))
            {
                return;
            }

            float safeDt = dt > 0.25f ? 0.25f : dt;
            int wpCount = _waypoints.Count;
            if (wpCount == 0)
            {
                return;
            }

            _socialClusterCheckAccum += safeDt;
            if (_socialClusterCheckAccum >= 2.0f)
            {
                _socialClusterCheckAccum = 0f;
                TryFormSocialClusters(nowTime);
            }

            float gazeRadiusSq = SeekerGazeRadiusMeters * SeekerGazeRadiusMeters;
            float stepAsideRadiusSq = SeekerStepAsideRadiusMeters * SeekerStepAsideRadiusMeters;

            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];
                GuessWhoVec3 startPos = npc.Position;

                // 1. StartledScatter state (highest priority while timer active)
                if (nowTime < npc.ScatterUntil)
                {
                    npc.AnimState = GuessWhoNpcAnimState.Scatter;
                    npc.IsTurning = false;
                    npc.SocialPartnerId = 0;
                    npc.TargetAmbientPoiIndex = -1;

                    if (!npc.HasScatterDir)
                    {
                        double angle = _rng.NextDouble() * Math.PI * 2.0;
                        npc.ScatterDirX = (float)Math.Cos(angle);
                        npc.ScatterDirZ = (float)Math.Sin(angle);
                        npc.HasScatterDir = true;
                    }

                    float nextX = npc.Position.X + npc.ScatterDirX * ScatterSpeed * safeDt;
                    float nextZ = npc.Position.Z + npc.ScatterDirZ * ScatterSpeed * safeDt;

                    // Keep startled NPCs inside arena bounds by deflecting smoothly inward.
                    float fromCenterX = nextX - _centerX;
                    float fromCenterZ = nextZ - _centerZ;
                    float maxDist = _arenaRadius * 0.96f;
                    float distSq = fromCenterX * fromCenterX + fromCenterZ * fromCenterZ;
                    if (maxDist > 1.0f && distSq > maxDist * maxDist)
                    {
                        float dist = (float)Math.Sqrt(distSq);
                        float nx = fromCenterX / dist;
                        float nz = fromCenterZ / dist;
                        nextX = _centerX + nx * maxDist;
                        nextZ = _centerZ + nz * maxDist;

                        // Reflect scatter vector inward along perimeter tangent.
                        float dot = npc.ScatterDirX * nx + npc.ScatterDirZ * nz;
                        if (dot > 0f)
                        {
                            npc.ScatterDirX -= 2f * dot * nx;
                            npc.ScatterDirZ -= 2f * dot * nz;
                            NormalizeHorizontal(ref npc.ScatterDirX, ref npc.ScatterDirZ);
                        }
                    }

                    float targetYaw = NormalizeAngle((float)(Math.Atan2(npc.ScatterDirX, npc.ScatterDirZ) * (180.0 / Math.PI)));
                    npc.YawDeg = MoveTowardsAngle(npc.YawDeg, targetYaw, ScatterTurnSpeedDegPerSec * safeDt);
                    npc.Position = new GuessWhoVec3(nextX, npc.Position.Y, nextZ);
                    npc.CurrentSpeed = ScatterSpeed;
                    continue;
                }

                // Exit scatter when duration expires -> pick fresh stroll waypoint.
                if (npc.AnimState == GuessWhoNpcAnimState.Scatter)
                {
                    npc.HasScatterDir = false;
                    npc.TargetWaypointIndex = PickDifferentWaypointIndex(npc.TargetWaypointIndex);
                    npc.DesiredYawDeg = ComputeYawDeg(npc.Position, _waypoints[npc.TargetWaypointIndex]);
                    npc.IsTurning = true;
                    npc.AnimState = GuessWhoNpcAnimState.Idle;
                    npc.StateTimer = 0f;
                }

                // Seeker Reactive Gaze & Step-Aside (within 5.0m gaze, within 1.8m step aside)
                if (seekerPositions != null && seekerPositions.Count > 0)
                {
                    bool foundNearestSeeker = false;
                    GuessWhoVec3 nearestSeeker = default;
                    float nearestSeekerDistSq = gazeRadiusSq;

                    for (int s = 0; s < seekerPositions.Count; s++)
                    {
                        GuessWhoVec3 sp = seekerPositions[s];
                        if (Math.Abs(sp.Y - npc.Position.Y) > VerticalToleranceMeters)
                        {
                            continue;
                        }

                        float dSq = npc.Position.HorizontalDistanceSq(sp);
                        if (dSq <= nearestSeekerDistSq)
                        {
                            nearestSeekerDistSq = dSq;
                            nearestSeeker = sp;
                            foundNearestSeeker = true;
                        }
                    }

                    if (foundNearestSeeker)
                    {
                        if (nearestSeekerDistSq <= stepAsideRadiusSq && nowTime >= npc.StepAsideCooldownUntil)
                        {
                            // Smooth perpendicular/away step-aside when a Seeker crowds within 1.8m
                            float awayX = npc.Position.X - nearestSeeker.X;
                            float awayZ = npc.Position.Z - nearestSeeker.Z;
                            if (awayX * awayX + awayZ * awayZ < 1e-4f)
                            {
                                double ang = _rng.NextDouble() * Math.PI * 2.0;
                                awayX = (float)Math.Cos(ang);
                                awayZ = (float)Math.Sin(ang);
                            }
                            else
                            {
                                NormalizeHorizontal(ref awayX, ref awayZ);
                            }

                            // Add perpendicular component for natural polite step-aside
                            float sideSign = (npc.Id % 2 == 0) ? 1f : -1f;
                            float stepDirX = awayX * 0.65f + (-awayZ * sideSign) * 0.76f;
                            float stepDirZ = awayZ * 0.65f + (awayX * sideSign) * 0.76f;
                            NormalizeHorizontal(ref stepDirX, ref stepDirZ);

                            float stepX = npc.Position.X + stepDirX * NormalStrollSpeed * safeDt;
                            float stepZ = npc.Position.Z + stepDirZ * NormalStrollSpeed * safeDt;
                            ClampInsideArenaBounds(ref stepX, ref stepZ);
                            npc.Position = new GuessWhoVec3(stepX, npc.Position.Y, stepZ);
                            float glanceYaw = ComputeYawDeg(npc.Position, nearestSeeker);
                            npc.YawDeg = MoveTowardsAngle(npc.YawDeg, glanceYaw, TurnSpeedDegPerSec * safeDt);
                            npc.CurrentSpeed = NormalStrollSpeed;
                            npc.AnimState = GuessWhoNpcAnimState.Walk;
                            npc.SocialPartnerId = 0;
                            npc.TargetAmbientPoiIndex = -1;
                            if (nearestSeekerDistSq > stepAsideRadiusSq * 0.65f)
                            {
                                npc.StepAsideCooldownUntil = nowTime + 0.65f;
                            }
                            continue;
                        }

                        // Subtle gaze orientation toward nearby Seeker while Idle / Emote / SocialChat
                        if (npc.AnimState == GuessWhoNpcAnimState.Idle ||
                            npc.AnimState == GuessWhoNpcAnimState.Emote ||
                            npc.AnimState == GuessWhoNpcAnimState.SocialChat)
                        {
                            float gazeYaw = ComputeYawDeg(npc.Position, nearestSeeker);
                            npc.YawDeg = MoveTowardsAngle(npc.YawDeg, gazeYaw, TurnSpeedDegPerSec * 0.7f * safeDt);
                        }
                    }
                }

                // 2. Smooth turning-while-walking phase (>= 55% speed during < 75 deg turns instead of stopping dead)
                if (npc.IsTurning)
                {
                    npc.YawDeg = MoveTowardsAngle(npc.YawDeg, npc.DesiredYawDeg, TurnSpeedDegPerSec * safeDt);
                    float absTurnDelta = Math.Abs(DeltaAngle(npc.YawDeg, npc.DesiredYawDeg));
                    if (absTurnDelta <= 4.0f)
                    {
                        npc.YawDeg = npc.DesiredYawDeg;
                        npc.IsTurning = false;
                        // 16% chance to start a short human-like JogBurst
                        if (_rng.NextDouble() < 0.16)
                        {
                            npc.AnimState = GuessWhoNpcAnimState.JogBurst;
                            npc.JogBurstUntil = nowTime + NextRange(JogBurstMinSec, JogBurstMaxSec);
                            npc.CurrentSpeed = JogBurstSpeed * 0.55f;
                        }
                        else
                        {
                            npc.AnimState = GuessWhoNpcAnimState.Walk;
                            npc.CurrentSpeed = NormalStrollSpeed * 0.55f;
                        }
                    }
                    else if (absTurnDelta < 75.0f)
                    {
                        float speedRatio = 0.55f + 0.45f * (1f - (absTurnDelta / 75.0f));
                        float turnWalkSpeed = NormalStrollSpeed * speedRatio;
                        double yawRad = npc.YawDeg * (Math.PI / 180.0);
                        float stepX = npc.Position.X + (float)Math.Sin(yawRad) * turnWalkSpeed * safeDt;
                        float stepZ = npc.Position.Z + (float)Math.Cos(yawRad) * turnWalkSpeed * safeDt;
                        ClampInsideArenaBounds(ref stepX, ref stepZ);
                        npc.Position = new GuessWhoVec3(stepX, npc.Position.Y, stepZ);
                        npc.CurrentSpeed = turnWalkSpeed;
                        npc.AnimState = GuessWhoNpcAnimState.Walk;
                    }
                    else
                    {
                        npc.CurrentSpeed = 0f;
                    }

                    continue;
                }

                // 3. Hop pulse (brief playful hop while traversing)
                if (npc.AnimState == GuessWhoNpcAnimState.Hop)
                {
                    if (nowTime >= npc.HopUntil)
                    {
                        npc.AnimState = nowTime < npc.JogBurstUntil
                            ? GuessWhoNpcAnimState.JogBurst
                            : GuessWhoNpcAnimState.Walk;
                    }
                }

                // 4. Walking / JogBurst / Hop -> PausingAtPoi or InspectTask
                if (npc.AnimState == GuessWhoNpcAnimState.Walk ||
                    npc.AnimState == GuessWhoNpcAnimState.JogBurst ||
                    npc.AnimState == GuessWhoNpcAnimState.Hop)
                {
                    if (npc.AnimState == GuessWhoNpcAnimState.JogBurst && nowTime >= npc.JogBurstUntil)
                    {
                        npc.AnimState = GuessWhoNpcAnimState.Walk;
                    }

                    if (npc.TargetWaypointIndex < 0 || npc.TargetWaypointIndex >= wpCount)
                    {
                        npc.TargetWaypointIndex = PickDifferentWaypointIndex(-1);
                    }

                    bool hasTargetAmbientPoi = npc.TargetAmbientPoiIndex >= 0 && npc.TargetAmbientPoiIndex < _ambientPois.Count;

                    // Human-like mid-path waypoint redirect (occasional spontaneous course change)
                    if (!hasTargetAmbientPoi &&
                        npc.AnimState == GuessWhoNpcAnimState.Walk &&
                        nowTime >= npc.RedirectCooldownUntil &&
                        _rng.NextDouble() < 0.08 * safeDt)
                    {
                        npc.RedirectCooldownUntil = nowTime + 4.5f;
                        npc.TargetWaypointIndex = PickDifferentWaypointIndex(npc.TargetWaypointIndex);
                    }

                    // Rare playful hop pulse while moving
                    if (npc.AnimState != GuessWhoNpcAnimState.Hop &&
                        _rng.NextDouble() < 0.035 * safeDt)
                    {
                        npc.AnimState = GuessWhoNpcAnimState.Hop;
                        npc.HopUntil = nowTime + HopDurationSec;
                    }

                    GuessWhoVec3 target = hasTargetAmbientPoi
                        ? _ambientPois[npc.TargetAmbientPoiIndex].Position
                        : _waypoints[npc.TargetWaypointIndex];
                    float dx = target.X - npc.Position.X;
                    float dz = target.Z - npc.Position.Z;
                    float distSq = dx * dx + dz * dz;

                    if (distSq <= WaypointArrivalRadius * WaypointArrivalRadius)
                    {
                        npc.Position = new GuessWhoVec3(target.X, target.Y, target.Z);
                        npc.CurrentSpeed = 0f;

                        if (hasTargetAmbientPoi)
                        {
                            EnterAmbientPoiActivity(npc, _ambientPois[npc.TargetAmbientPoiIndex]);
                            continue;
                        }

                        // Ambient POI interaction if arriving near a free bench / workbench / lit hearth
                        if (_ambientPois.Count > 0 &&
                            nowTime >= npc.AmbientPoiCooldownUntil &&
                            TryFindNearestAvailableAmbientPoi(npc.Id, npc.Position, 2.8f, out int nearPoiIdx) &&
                            _rng.NextDouble() < 0.55)
                        {
                            npc.TargetAmbientPoiIndex = nearPoiIdx;
                            GuessWhoPoiNode nearPoi = _ambientPois[nearPoiIdx];
                            npc.Position = nearPoi.Position;
                            EnterAmbientPoiActivity(npc, nearPoi);
                            continue;
                        }

                        // Fake Rune-Touch Task Inspecting when arriving near a task node (or 14% fallback)
                        if (TryFindNearestTaskPoi(npc.Position, 2.8f, out GuessWhoVec3 poiPos) && _rng.NextDouble() < 0.45)
                        {
                            npc.AnimState = GuessWhoNpcAnimState.InspectTask;
                            npc.StateTimer = NextRange(InspectTaskMinSec, InspectTaskMaxSec);
                            npc.EmoteVariant = 3; // point / inspect
                            npc.YawDeg = ComputeYawDeg(npc.Position, poiPos);
                        }
                        else if (_rng.NextDouble() < 0.14)
                        {
                            npc.AnimState = GuessWhoNpcAnimState.InspectTask;
                            npc.StateTimer = NextRange(InspectTaskMinSec, InspectTaskMaxSec);
                            npc.EmoteVariant = 3;
                        }
                        else
                        {
                            npc.AnimState = GuessWhoNpcAnimState.Idle;
                            npc.StateTimer = NextRange(PauseMinSec, PauseMaxSec);
                        }
                    }
                    else
                    {
                        float moveSpeed = (npc.AnimState == GuessWhoNpcAnimState.JogBurst || nowTime < npc.JogBurstUntil)
                            ? JogBurstSpeed
                            : NormalStrollSpeed;
                        float dist = (float)Math.Sqrt(distSq);
                        float dirX = dx / dist;
                        float dirZ = dz / dist;
                        float step = moveSpeed * safeDt;
                        if (step > dist)
                        {
                            step = dist;
                        }

                        float tY = dist > 0.001f ? Math.Min(1f, step / dist) : 1f;
                        float nextY = npc.Position.Y + (target.Y - npc.Position.Y) * tY;
                        npc.Position = new GuessWhoVec3(
                            npc.Position.X + dirX * step,
                            nextY,
                            npc.Position.Z + dirZ * step);

                        float desiredYaw = NormalizeAngle((float)(Math.Atan2(dirX, dirZ) * (180.0 / Math.PI)));
                        npc.YawDeg = MoveTowardsAngle(npc.YawDeg, desiredYaw, TurnSpeedDegPerSec * safeDt);
                        npc.CurrentSpeed = moveSpeed;
                    }
                    continue;
                }

                // 5. Ambient POI states (SitBench / HammerWork / WarmHearth) -> Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.SitBench ||
                    npc.AnimState == GuessWhoNpcAnimState.HammerWork ||
                    npc.AnimState == GuessWhoNpcAnimState.WarmHearth)
                {
                    npc.CurrentSpeed = 0f;
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        npc.TargetAmbientPoiIndex = -1;
                        npc.AmbientPoiCooldownUntil = nowTime + 9.0f;
                        BeginTurnToNewWaypoint(npc, nowTime);
                    }
                    continue;
                }

                // 6. InspectTask (Fake Rune-Touch Task channeling 2.5-4.5s) -> Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.InspectTask)
                {
                    npc.CurrentSpeed = 0f;
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        BeginTurnToNewWaypoint(npc, nowTime);
                    }
                    continue;
                }

                // 7. SocialChat (Paired 2-3 NPC conversation clusters) -> Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.SocialChat)
                {
                    npc.CurrentSpeed = 0f;
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        npc.SocialPartnerId = 0;
                        npc.SocialCooldownUntil = nowTime + 6.0f;
                        BeginTurnToNewWaypoint(npc, nowTime);
                    }
                    continue;
                }

                // 8. PausingAtPoi (Idle) -> IdleEmote or Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.Idle)
                {
                    npc.CurrentSpeed = 0f;
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        if (_rng.NextDouble() < 0.55)
                        {
                            npc.AnimState = GuessWhoNpcAnimState.Emote;
                            npc.EmoteVariant = (byte)_rng.Next(0, 9);
                            npc.StateTimer = NextRange(EmoteMinSec, EmoteMaxSec);
                        }
                        else
                        {
                            BeginTurnToNewWaypoint(npc, nowTime);
                        }
                    }
                    continue;
                }

                // 9. IdleEmote -> Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.Emote)
                {
                    npc.CurrentSpeed = 0f;
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        BeginTurnToNewWaypoint(npc, nowTime);
                    }
                }

                // Recompute realized horizontal speed for suspicion evaluation parity
                float movedSq = startPos.HorizontalDistanceSq(npc.Position);
                npc.CurrentSpeed = movedSq > 1e-6f ? (float)Math.Sqrt(movedSq) / safeDt : 0f;
            }
        }

        public void MarkNpcClearedForAiSeeker(byte npcId, float nowTime, float durationSec = 10.0f)
        {
            if (npcId == 0)
            {
                return;
            }

            for (int i = 0; i < _npcs.Count; i++)
            {
                if (_npcs[i].Id == npcId)
                {
                    _npcs[i].SuspicionClearUntil = nowTime + Math.Max(1.0f, durationSec);
                    return;
                }
            }
        }

        /// <summary>
        /// Non-omniscient AI Seeker suspicion evaluator for Guess Who mode.
        /// Scores BOTH crowd NPCs and Hiders strictly by observable kinematics, isolation,
        /// and task-node proximity without peeking at ground-truth Hider flags.
        /// </summary>
        public bool EvaluateSeekerSuspicionTarget(
            GuessWhoVec3 seekerPos,
            float visionRange,
            IReadOnlyList<(long Id, GuessWhoVec3 Pos, float Speed)> humanHiders,
            out bool isNpcTarget,
            out byte npcId,
            out long hiderId,
            out GuessWhoVec3 targetPos)
        {
            return EvaluateSeekerSuspicionTarget(
                seekerPos,
                visionRange,
                humanHiders,
                nowTime: 0f,
                out isNpcTarget,
                out npcId,
                out hiderId,
                out targetPos);
        }

        public bool EvaluateSeekerSuspicionTarget(
            GuessWhoVec3 seekerPos,
            float visionRange,
            IReadOnlyList<(long Id, GuessWhoVec3 Pos, float Speed)> humanHiders,
            float nowTime,
            out bool isNpcTarget,
            out byte npcId,
            out long hiderId,
            out GuessWhoVec3 targetPos)
        {
            isNpcTarget = false;
            npcId = 0;
            hiderId = 0L;
            targetPos = default;

            if (!IsInitialized || visionRange <= 0f)
            {
                return false;
            }

            float visionRangeSq = visionRange * visionRange;
            float bestScore = 0.85f; // Minimum suspicion score required to trigger pursuit/swing
            bool found = false;

            // Evaluate crowd NPCs on observable kinematics & isolation
            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];
                if (nowTime > 0f && nowTime < npc.SuspicionClearUntil)
                {
                    continue;
                }

                if (Math.Abs(npc.Position.Y - seekerPos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                float distSq = npc.Position.HorizontalDistanceSq(seekerPos);
                if (distSq > visionRangeSq)
                {
                    continue;
                }

                bool isScattering = npc.AnimState == GuessWhoNpcAnimState.Scatter;
                bool isCalmAmbient = npc.AnimState == GuessWhoNpcAnimState.SocialChat ||
                                     npc.AnimState == GuessWhoNpcAnimState.SitBench ||
                                     npc.AnimState == GuessWhoNpcAnimState.HammerWork ||
                                     npc.AnimState == GuessWhoNpcAnimState.WarmHearth;
                float score = ComputeObservableSuspicionScore(
                    npc.Position,
                    npc.CurrentSpeed,
                    isScattering,
                    isSocialCluster: isCalmAmbient,
                    excludeNpcId: npc.Id,
                    distSq: distSq,
                    visionRangeSq: visionRangeSq);

                if (score > bestScore)
                {
                    bestScore = score;
                    isNpcTarget = true;
                    npcId = npc.Id;
                    hiderId = 0L;
                    targetPos = npc.Position;
                    found = true;
                }
            }

            // Evaluate human / bot Hiders using the EXACT same observable heuristic (no X-ray!)
            if (humanHiders != null)
            {
                for (int i = 0; i < humanHiders.Count; i++)
                {
                    var candidate = humanHiders[i];
                    if (Math.Abs(candidate.Pos.Y - seekerPos.Y) > VerticalToleranceMeters)
                    {
                        continue;
                    }

                    float distSq = candidate.Pos.HorizontalDistanceSq(seekerPos);
                    if (distSq > visionRangeSq)
                    {
                        continue;
                    }

                    float safeSpeed = (float.IsNaN(candidate.Speed) || float.IsInfinity(candidate.Speed))
                        ? 0f
                        : Math.Max(0f, candidate.Speed);

                    float score = ComputeObservableSuspicionScore(
                        candidate.Pos,
                        safeSpeed,
                        isScattering: false,
                        isSocialCluster: false,
                        excludeNpcId: 0,
                        distSq: distSq,
                        visionRangeSq: visionRangeSq);

                    if (score > bestScore)
                    {
                        bestScore = score;
                        isNpcTarget = false;
                        npcId = 0;
                        hiderId = candidate.Id;
                        targetPos = candidate.Pos;
                        found = true;
                    }
                }
            }

            return found;
        }

        public void CopyHiderVariants(Dictionary<long, byte> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            foreach (KeyValuePair<long, byte> kvp in _hiderVariants)
            {
                destination[kvp.Key] = kvp.Value;
            }
        }

        public bool TryBodySwap(
            long hiderPlayerId,
            GuessWhoVec3 hiderPos,
            float nowTime,
            float maxRange,
            float cooldownSec,
            out byte swappedNpcId,
            out GuessWhoVec3 newHiderPos,
            out byte newVariantId,
            out float cooldownRemaining)
        {
            swappedNpcId = 0;
            newHiderPos = hiderPos;
            newVariantId = GetHiderVariant(hiderPlayerId);
            cooldownRemaining = 0f;

            if (!IsInitialized ||
                hiderPlayerId == 0L ||
                maxRange <= 0f ||
                float.IsNaN(maxRange) || float.IsInfinity(maxRange) ||
                float.IsNaN(nowTime) || float.IsInfinity(nowTime) ||
                float.IsNaN(hiderPos.X) || float.IsInfinity(hiderPos.X) ||
                float.IsNaN(hiderPos.Y) || float.IsInfinity(hiderPos.Y) ||
                float.IsNaN(hiderPos.Z) || float.IsInfinity(hiderPos.Z))
            {
                return false;
            }

            if (_hiderSwapReadyTime.TryGetValue(hiderPlayerId, out float readyAt) && nowTime < readyAt)
            {
                cooldownRemaining = readyAt - nowTime;
                return false;
            }

            float maxRangeSq = maxRange * maxRange;
            GuessWhoNpcState nearest = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];
                if (Math.Abs(npc.Position.Y - hiderPos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                float dSq = npc.Position.HorizontalDistanceSq(hiderPos);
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

            byte oldHiderVariant = GetHiderVariant(hiderPlayerId);
            byte targetNpcVariant = nearest.VariantId;
            GuessWhoVec3 targetNpcPos = nearest.Position;

            // Swap position & variant seamlessly between Hider and NPC.
            nearest.Position = hiderPos;
            nearest.VariantId = oldHiderVariant;
            nearest.IsTurning = false;
            nearest.HasScatterDir = false;
            nearest.SocialPartnerId = 0;
            nearest.TargetAmbientPoiIndex = -1;
            if (nowTime >= nearest.ScatterUntil)
            {
                nearest.TargetWaypointIndex = PickDifferentWaypointIndex(nearest.TargetWaypointIndex);
                nearest.AnimState = GuessWhoNpcAnimState.Walk;
                nearest.CurrentSpeed = NormalStrollSpeed;
                nearest.StateTimer = 0f;
            }

            _hiderVariants[hiderPlayerId] = targetNpcVariant;
            float safeCooldown = cooldownSec < 0f ? 0f : cooldownSec;
            _hiderSwapReadyTime[hiderPlayerId] = nowTime + safeCooldown;

            swappedNpcId = nearest.Id;
            newHiderPos = targetNpcPos;
            newVariantId = targetNpcVariant;
            cooldownRemaining = safeCooldown;
            return true;
        }

        public float GetBodySwapCooldownRemaining(long hiderPlayerId, float nowTime)
        {
            if (hiderPlayerId == 0L || !_hiderSwapReadyTime.TryGetValue(hiderPlayerId, out float readyAt))
            {
                return 0f;
            }

            float remaining = readyAt - nowTime;
            return remaining > 0f ? remaining : 0f;
        }

        public bool TryCompleteNearbyTask(
            long hiderPlayerId,
            GuessWhoVec3 hiderPos,
            float interactRadius,
            out int completedCount,
            out int totalCount)
        {
            completedCount = 0;
            totalCount = 0;

            if (!IsInitialized ||
                hiderPlayerId == 0L ||
                interactRadius <= 0f ||
                !_hiderTasks.TryGetValue(hiderPlayerId, out List<GuessWhoTaskNode> tasks) ||
                tasks.Count == 0)
            {
                return false;
            }

            totalCount = tasks.Count;
            float radiusSq = interactRadius * interactRadius;
            GuessWhoTaskNode bestTask = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < tasks.Count; i++)
            {
                GuessWhoTaskNode node = tasks[i];
                if (node.Completed)
                {
                    completedCount++;
                    continue;
                }

                if (Math.Abs(node.Position.Y - hiderPos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                float dSq = node.Position.HorizontalDistanceSq(hiderPos);
                if (dSq <= radiusSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestTask = node;
                }
            }

            if (bestTask == null)
            {
                return false;
            }

            bestTask.Completed = true;
            completedCount++;
            return true;
        }

        public IReadOnlyList<GuessWhoTaskNode> GetTasksForHider(long hiderPlayerId)
        {
            if (hiderPlayerId != 0L && _hiderTasks.TryGetValue(hiderPlayerId, out List<GuessWhoTaskNode> tasks))
            {
                return tasks;
            }

            return EmptyTasks;
        }

        public byte GetHiderVariant(long hiderPlayerId)
        {
            if (hiderPlayerId != 0L && _hiderVariants.TryGetValue(hiderPlayerId, out byte variantId))
            {
                return variantId;
            }

            return 0;
        }

        public int TriggerScatter(GuessWhoVec3 impactPos, float nowTime, float radiusMeters, float durationSec)
        {
            if (!IsInitialized || radiusMeters <= 0f)
            {
                return 0;
            }

            float safeDuration = durationSec > 0f ? durationSec : DefaultScatterDurationSec;
            float radiusSq = radiusMeters * radiusMeters;
            int startledCount = 0;

            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];
                if (Math.Abs(npc.Position.Y - impactPos.Y) > 4.0f)
                {
                    continue;
                }

                float dSq = npc.Position.HorizontalDistanceSq(impactPos);
                if (dSq > radiusSq)
                {
                    continue;
                }

                float dx = npc.Position.X - impactPos.X;
                float dz = npc.Position.Z - impactPos.Z;
                if (dx * dx + dz * dz < 1e-4f)
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    dx = (float)Math.Cos(angle);
                    dz = (float)Math.Sin(angle);
                }
                else
                {
                    NormalizeHorizontal(ref dx, ref dz);
                }

                npc.ScatterDirX = dx;
                npc.ScatterDirZ = dz;
                npc.HasScatterDir = true;
                npc.ScatterUntil = nowTime + safeDuration;
                npc.AnimState = GuessWhoNpcAnimState.Scatter;
                npc.IsTurning = false;
                npc.StateTimer = 0f;
                npc.YawDeg = NormalizeAngle((float)(Math.Atan2(dx, dz) * (180.0 / Math.PI)));
                startledCount++;
            }

            return startledCount;
        }

        public bool TryFindNearestNpcAt(GuessWhoVec3 pos, float hitRadius, out byte npcId, out GuessWhoVec3 npcPos)
        {
            npcId = 0;
            npcPos = default;

            if (!IsInitialized || hitRadius <= 0f)
            {
                return false;
            }

            float radiusSq = hitRadius * hitRadius;
            float maxVert = Math.Max(hitRadius, 2.4f);
            float bestDistSq = float.MaxValue;
            bool found = false;

            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];
                if (Math.Abs(npc.Position.Y - pos.Y) > maxVert)
                {
                    continue;
                }

                float dSq = npc.Position.HorizontalDistanceSq(pos);
                if (dSq <= radiusSq && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    npcId = npc.Id;
                    npcPos = npc.Position;
                    found = true;
                }
            }

            return found;
        }

        public void Reset()
        {
            _npcs.Clear();
            _waypoints.Clear();
            _taskPoiPositions.Clear();
            _ambientPois.Clear();
            _hiderTasks.Clear();
            _hiderVariants.Clear();
            _hiderSwapReadyTime.Clear();
            _socialClusterCheckAccum = 0f;
            _centerX = 0f;
            _centerY = 0f;
            _centerZ = 0f;
            _arenaRadius = 16f;
            IsInitialized = false;
        }

        private void AddUniqueTaskPoi(GuessWhoVec3 pos)
        {
            for (int i = 0; i < _taskPoiPositions.Count; i++)
            {
                if (_taskPoiPositions[i].HorizontalDistanceSq(pos) <= 1.0f)
                {
                    return;
                }
            }

            _taskPoiPositions.Add(pos);
        }

        private bool TryFindNearestTaskPoi(GuessWhoVec3 pos, float maxRange, out GuessWhoVec3 poiPos)
        {
            poiPos = default;
            if (_taskPoiPositions.Count == 0 || maxRange <= 0f)
            {
                return false;
            }

            float maxSq = maxRange * maxRange;
            float bestSq = float.MaxValue;
            bool found = false;
            for (int i = 0; i < _taskPoiPositions.Count; i++)
            {
                if (Math.Abs(_taskPoiPositions[i].Y - pos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                float dSq = _taskPoiPositions[i].HorizontalDistanceSq(pos);
                if (dSq <= maxSq && dSq < bestSq)
                {
                    bestSq = dSq;
                    poiPos = _taskPoiPositions[i];
                    found = true;
                }
            }

            return found;
        }

        private void TryFormSocialClusters(float nowTime)
        {
            float rangeSq = SocialClusterRangeMeters * SocialClusterRangeMeters;
            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState a = _npcs[i];
                if (a.AnimState != GuessWhoNpcAnimState.Idle ||
                    a.IsTurning ||
                    nowTime < a.ScatterUntil ||
                    nowTime < a.SocialCooldownUntil)
                {
                    continue;
                }

                GuessWhoNpcState b = null;
                GuessWhoNpcState c = null;
                for (int j = i + 1; j < _npcs.Count; j++)
                {
                    GuessWhoNpcState cand = _npcs[j];
                    if ((cand.AnimState != GuessWhoNpcAnimState.Idle && cand.AnimState != GuessWhoNpcAnimState.Emote) ||
                        cand.IsTurning ||
                        nowTime < cand.ScatterUntil ||
                        nowTime < cand.SocialCooldownUntil)
                    {
                        continue;
                    }

                    if (Math.Abs(cand.Position.Y - a.Position.Y) > VerticalToleranceMeters)
                    {
                        continue;
                    }

                    if (a.Position.HorizontalDistanceSq(cand.Position) <= rangeSq)
                    {
                        if (b == null)
                        {
                            b = cand;
                        }
                        else if (c == null)
                        {
                            c = cand;
                            break;
                        }
                    }
                }

                if (b == null)
                {
                    continue;
                }

                float count = c != null ? 3f : 2f;
                float cx = (a.Position.X + b.Position.X + (c != null ? c.Position.X : 0f)) / count;
                float cy = (a.Position.Y + b.Position.Y + (c != null ? c.Position.Y : 0f)) / count;
                float cz = (a.Position.Z + b.Position.Z + (c != null ? c.Position.Z : 0f)) / count;
                var centroid = new GuessWhoVec3(cx, cy, cz);

                float duration = NextRange(SocialChatMinSec, SocialChatMaxSec);
                EnterSocialChat(a, centroid, b.Id, duration, 0);
                EnterSocialChat(b, centroid, a.Id, duration, 1);
                if (c != null)
                {
                    EnterSocialChat(c, centroid, a.Id, duration, 2);
                }
            }
        }

        private static void EnterSocialChat(
            GuessWhoNpcState npc,
            GuessWhoVec3 centroid,
            byte partnerId,
            float duration,
            byte emoteVariant)
        {
            npc.AnimState = GuessWhoNpcAnimState.SocialChat;
            npc.StateTimer = duration;
            npc.SocialPartnerId = partnerId;
            npc.EmoteVariant = emoteVariant;
            npc.IsTurning = false;
            npc.YawDeg = ComputeYawDeg(npc.Position, centroid);
        }

        private void ClampInsideArenaBounds(ref float x, ref float z)
        {
            float dx = x - _centerX;
            float dz = z - _centerZ;
            float maxDist = _arenaRadius * 0.96f;
            float distSq = dx * dx + dz * dz;
            if (maxDist > 1.0f && distSq > maxDist * maxDist)
            {
                float dist = (float)Math.Sqrt(distSq);
                x = _centerX + (dx / dist) * maxDist;
                z = _centerZ + (dz / dist) * maxDist;
            }
        }

        private float ComputeObservableSuspicionScore(
            GuessWhoVec3 candidatePos,
            float candidateSpeed,
            bool isScattering,
            bool isSocialCluster,
            byte excludeNpcId,
            float distSq,
            float visionRangeSq)
        {
            float score = 0.25f;

            // 1. Speed anomaly: sprinting or jogging faster than normal stroll speed
            if (!isScattering)
            {
                if (candidateSpeed >= 5.0f)
                {
                    score += 1.45f;
                }
                else if (candidateSpeed >= 3.4f)
                {
                    score += 0.70f;
                }
                else if (candidateSpeed >= 0.4f)
                {
                    score += 0.20f;
                }
            }
            else
            {
                score += 0.30f;
            }

            // 2. Crowd isolation check (count nearby NPCs within 4.5m)
            int nearbyCrowd = 0;
            float crowdRadiusSq = 4.5f * 4.5f;
            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState other = _npcs[i];
                if (excludeNpcId != 0 && other.Id == excludeNpcId)
                {
                    continue;
                }

                if (Math.Abs(other.Position.Y - candidatePos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                if (other.Position.HorizontalDistanceSq(candidatePos) <= crowdRadiusSq)
                {
                    nearbyCrowd++;
                }
            }

            if (nearbyCrowd == 0)
            {
                score += 0.75f;
            }
            else if (nearbyCrowd >= 2 || isSocialCluster)
            {
                score -= 0.35f;
            }

            // 3. Isolated task-beacon hovering
            if (nearbyCrowd <= 1 && TryFindNearestTaskPoi(candidatePos, 2.6f, out _))
            {
                score += 0.65f;
            }

            // 4. Perimeter corner hugging
            float fromCenterSq = (candidatePos.X - _centerX) * (candidatePos.X - _centerX) +
                                 (candidatePos.Z - _centerZ) * (candidatePos.Z - _centerZ);
            float rimThreshold = _arenaRadius * 0.88f;
            if (fromCenterSq > rimThreshold * rimThreshold && nearbyCrowd == 0)
            {
                score += 0.45f;
            }

            // 5. Mild proximity weighting within visionRange
            float normDist = visionRangeSq > 1e-3f ? (float)Math.Sqrt(distSq / visionRangeSq) : 1f;
            score += (1.0f - Math.Min(1.0f, normDist)) * 0.30f;

            return score;
        }

        private void EnterAmbientPoiActivity(GuessWhoNpcState npc, GuessWhoPoiNode poi)
        {
            npc.YawDeg = NormalizeAngle(poi.FacingYawDeg);
            npc.DesiredYawDeg = npc.YawDeg;
            npc.IsTurning = false;
            npc.CurrentSpeed = 0f;

            switch (poi.Kind)
            {
                case GuessWhoPoiKind.Bench:
                    npc.AnimState = GuessWhoNpcAnimState.SitBench;
                    npc.StateTimer = NextRange(SitBenchMinSec, SitBenchMaxSec);
                    break;
                case GuessWhoPoiKind.Workbench:
                    npc.AnimState = GuessWhoNpcAnimState.HammerWork;
                    npc.StateTimer = NextRange(HammerWorkMinSec, HammerWorkMaxSec);
                    break;
                case GuessWhoPoiKind.Hearth:
                    npc.AnimState = GuessWhoNpcAnimState.WarmHearth;
                    npc.StateTimer = NextRange(WarmHearthMinSec, WarmHearthMaxSec);
                    break;
                default:
                    npc.AnimState = GuessWhoNpcAnimState.Idle;
                    npc.StateTimer = NextRange(PauseMinSec, PauseMaxSec);
                    break;
            }
        }

        private bool IsAmbientPoiOccupied(byte excludeNpcId, int poiIndex)
        {
            if (poiIndex < 0 || poiIndex >= _ambientPois.Count)
            {
                return true;
            }

            GuessWhoVec3 poiPos = _ambientPois[poiIndex].Position;
            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState other = _npcs[i];
                if (other.Id == excludeNpcId)
                {
                    continue;
                }

                if (other.TargetAmbientPoiIndex == poiIndex)
                {
                    return true;
                }

                if ((other.AnimState == GuessWhoNpcAnimState.SitBench ||
                     other.AnimState == GuessWhoNpcAnimState.HammerWork ||
                     other.AnimState == GuessWhoNpcAnimState.WarmHearth) &&
                    other.Position.HorizontalDistanceSq(poiPos) <= 1.25f * 1.25f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryFindNearestAvailableAmbientPoi(byte npcId, GuessWhoVec3 pos, float maxRange, out int poiIndex)
        {
            poiIndex = -1;
            if (_ambientPois.Count == 0 || maxRange <= 0f)
            {
                return false;
            }

            float maxSq = maxRange * maxRange;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _ambientPois.Count; i++)
            {
                GuessWhoPoiNode poi = _ambientPois[i];
                if (Math.Abs(poi.Position.Y - pos.Y) > VerticalToleranceMeters)
                {
                    continue;
                }

                float dSq = poi.Position.HorizontalDistanceSq(pos);
                if (dSq > maxSq || dSq >= bestSq)
                {
                    continue;
                }

                if (IsAmbientPoiOccupied(npcId, i))
                {
                    continue;
                }

                bestSq = dSq;
                poiIndex = i;
            }

            return poiIndex >= 0;
        }

        private bool TryPickRandomAvailableAmbientPoi(byte npcId, out int poiIndex)
        {
            poiIndex = -1;
            int count = _ambientPois.Count;
            if (count == 0)
            {
                return false;
            }

            int start = _rng.Next(0, count);
            for (int offset = 0; offset < count; offset++)
            {
                int idx = (start + offset) % count;
                if (!IsAmbientPoiOccupied(npcId, idx))
                {
                    poiIndex = idx;
                    return true;
                }
            }

            return false;
        }

        private void BeginTurnToNewWaypoint(GuessWhoNpcState npc, float nowTime = 0f)
        {
            GuessWhoVec3 destination;
            if (_ambientPois.Count > 0 &&
                nowTime >= npc.AmbientPoiCooldownUntil &&
                _rng.NextDouble() < 0.30 &&
                TryPickRandomAvailableAmbientPoi(npc.Id, out int poiIdx))
            {
                npc.TargetAmbientPoiIndex = poiIdx;
                destination = _ambientPois[poiIdx].Position;
            }
            else
            {
                npc.TargetAmbientPoiIndex = -1;
                npc.TargetWaypointIndex = PickDifferentWaypointIndex(npc.TargetWaypointIndex);
                destination = _waypoints[npc.TargetWaypointIndex];
            }

            npc.DesiredYawDeg = ComputeYawDeg(npc.Position, destination);
            if (Math.Abs(DeltaAngle(npc.YawDeg, npc.DesiredYawDeg)) <= 10.0f)
            {
                npc.YawDeg = npc.DesiredYawDeg;
                npc.IsTurning = false;
                npc.AnimState = GuessWhoNpcAnimState.Walk;
            }
            else
            {
                npc.IsTurning = true;
                npc.AnimState = GuessWhoNpcAnimState.Idle;
            }
        }

        private List<GuessWhoTaskNode> AssignDistinctTaskNodes(int count)
        {
            int wpCount = _waypoints.Count;
            int actualCount = count < wpCount ? count : wpCount;
            var result = new List<GuessWhoTaskNode>(actualCount);
            if (actualCount <= 0)
            {
                return result;
            }

            var usedIndices = new List<int>(actualCount);
            for (int t = 0; t < actualCount; t++)
            {
                int bestIdx = -1;
                float bestMinDistSq = -1f;

                // Sample candidates to pick well-separated distinct waypoints across the arena.
                int attempts = Math.Min(wpCount, 12);
                for (int a = 0; a < attempts; a++)
                {
                    int candidate = _rng.Next(0, wpCount);
                    if (usedIndices.Contains(candidate))
                    {
                        continue;
                    }

                    if (usedIndices.Count == 0)
                    {
                        bestIdx = candidate;
                        break;
                    }

                    float minDistSq = float.MaxValue;
                    GuessWhoVec3 candPos = _waypoints[candidate];
                    for (int u = 0; u < usedIndices.Count; u++)
                    {
                        float dSq = candPos.HorizontalDistanceSq(_waypoints[usedIndices[u]]);
                        if (dSq < minDistSq)
                        {
                            minDistSq = dSq;
                        }
                    }

                    if (minDistSq > bestMinDistSq)
                    {
                        bestMinDistSq = minDistSq;
                        bestIdx = candidate;
                    }
                }

                if (bestIdx < 0)
                {
                    for (int idx = 0; idx < wpCount; idx++)
                    {
                        if (!usedIndices.Contains(idx))
                        {
                            bestIdx = idx;
                            break;
                        }
                    }
                }

                if (bestIdx >= 0)
                {
                    usedIndices.Add(bestIdx);
                    result.Add(new GuessWhoTaskNode
                    {
                        TaskIndex = t,
                        Position = _waypoints[bestIdx],
                        Completed = false
                    });
                }
            }

            return result;
        }

        private void ComputeArenaBounds()
        {
            if (_waypoints.Count == 0)
            {
                _centerX = 0f;
                _centerY = 0f;
                _centerZ = 0f;
                _arenaRadius = 16f;
                return;
            }

            double sumX = 0.0;
            double sumY = 0.0;
            double sumZ = 0.0;
            for (int i = 0; i < _waypoints.Count; i++)
            {
                sumX += _waypoints[i].X;
                sumY += _waypoints[i].Y;
                sumZ += _waypoints[i].Z;
            }

            _centerX = (float)(sumX / _waypoints.Count);
            _centerY = (float)(sumY / _waypoints.Count);
            _centerZ = (float)(sumZ / _waypoints.Count);

            float maxDistSq = 16f;
            for (int i = 0; i < _waypoints.Count; i++)
            {
                float dx = _waypoints[i].X - _centerX;
                float dz = _waypoints[i].Z - _centerZ;
                float dSq = dx * dx + dz * dz;
                if (dSq > maxDistSq)
                {
                    maxDistSq = dSq;
                }
            }

            _arenaRadius = Math.Max(6.0f, (float)Math.Sqrt(maxDistSq));
        }

        private int PickDifferentWaypointIndex(int currentIdx)
        {
            int wpCount = _waypoints.Count;
            if (wpCount <= 1)
            {
                return 0;
            }

            int next = _rng.Next(0, wpCount);
            if (next == currentIdx)
            {
                next = (next + 1 + _rng.Next(0, wpCount - 1)) % wpCount;
            }

            return next;
        }

        private void ShuffleIndices(int[] indices)
        {
            for (int i = indices.Length - 1; i > 0; i--)
            {
                int j = _rng.Next(0, i + 1);
                int tmp = indices[i];
                indices[i] = indices[j];
                indices[j] = tmp;
            }
        }

        private float NextRange(float min, float max)
        {
            return min + (float)_rng.NextDouble() * (max - min);
        }

        private static float ComputeYawDeg(GuessWhoVec3 from, GuessWhoVec3 to)
        {
            float dx = to.X - from.X;
            float dz = to.Z - from.Z;
            if (dx * dx + dz * dz < 1e-5f)
            {
                return 0f;
            }

            return NormalizeAngle((float)(Math.Atan2(dx, dz) * (180.0 / Math.PI)));
        }

        private static void NormalizeHorizontal(ref float x, ref float z)
        {
            float magSq = x * x + z * z;
            if (magSq < 1e-6f)
            {
                x = 0f;
                z = 1f;
                return;
            }

            float inv = 1f / (float)Math.Sqrt(magSq);
            x *= inv;
            z *= inv;
        }

        private static float NormalizeAngle(float deg)
        {
            float r = deg % 360f;
            return r < 0f ? r + 360f : r;
        }

        private static float DeltaAngle(float current, float target)
        {
            float diff = (target - current) % 360f;
            if (diff > 180f)
            {
                diff -= 360f;
            }
            else if (diff < -180f)
            {
                diff += 360f;
            }

            return diff;
        }

        private static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float delta = DeltaAngle(current, target);
            if (Math.Abs(delta) <= maxDelta)
            {
                return NormalizeAngle(target);
            }

            return NormalizeAngle(current + Math.Sign(delta) * maxDelta);
        }
    }
}
