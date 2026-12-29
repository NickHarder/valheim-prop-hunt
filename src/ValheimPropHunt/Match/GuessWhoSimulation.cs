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
        Scatter = 3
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

        internal float DesiredYawDeg;
        internal bool IsTurning;
        internal float ScatterDirX;
        internal float ScatterDirZ;
        internal bool HasScatterDir;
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
        public const float ScatterSpeed = 4.8f;
        public const float DefaultScatterDurationSec = 3.5f;
        public const float DefaultBodySwapRangeMeters = 5.0f;
        public const float DefaultBodySwapCooldownSec = 4.0f;
        public const float DefaultInteractRadius = 2.6f;

        private const float PauseMinSec = 2.0f;
        private const float PauseMaxSec = 6.0f;
        private const float EmoteMinSec = 1.6f;
        private const float EmoteMaxSec = 3.2f;
        private const float TurnSpeedDegPerSec = 220f;
        private const float ScatterTurnSpeedDegPerSec = 540f;
        private const float WaypointArrivalRadius = 0.45f;
        private const float VerticalToleranceMeters = 3.2f;

        private static readonly IReadOnlyList<GuessWhoTaskNode> EmptyTasks = Array.Empty<GuessWhoTaskNode>();

        private readonly List<GuessWhoNpcState> _npcs = new List<GuessWhoNpcState>(MaxNpcCount);
        private readonly List<GuessWhoVec3> _waypoints = new List<GuessWhoVec3>(64);
        private readonly Dictionary<long, List<GuessWhoTaskNode>> _hiderTasks = new Dictionary<long, List<GuessWhoTaskNode>>();
        private readonly Dictionary<long, byte> _hiderVariants = new Dictionary<long, byte>();
        private readonly Dictionary<long, float> _hiderSwapReadyTime = new Dictionary<long, float>();

        private Random _rng = new Random(1337);
        private float _centerX;
        private float _centerY;
        private float _centerZ;
        private float _arenaRadius = 16f;

        public IReadOnlyList<GuessWhoNpcState> Npcs => _npcs;
        public IReadOnlyList<GuessWhoVec3> Waypoints => _waypoints;
        public bool IsInitialized { get; private set; }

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
                    _hiderTasks[hiderId] = AssignDistinctTaskNodes(clampedTasks);
                }
            }

            IsInitialized = true;
        }

        public void Tick(float dt, float nowTime)
        {
            if (!IsInitialized || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            {
                return;
            }

            float safeDt = dt > 0.25f ? 0.25f : dt;
            int wpCount = _waypoints.Count;
            if (wpCount == 0)
            {
                return;
            }

            for (int i = 0; i < _npcs.Count; i++)
            {
                GuessWhoNpcState npc = _npcs[i];

                // 1. StartledScatter state (highest priority while timer active)
                if (nowTime < npc.ScatterUntil)
                {
                    npc.AnimState = GuessWhoNpcAnimState.Scatter;
                    npc.IsTurning = false;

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

                // 2. Turning phase before resuming Walk
                if (npc.IsTurning)
                {
                    npc.YawDeg = MoveTowardsAngle(npc.YawDeg, npc.DesiredYawDeg, TurnSpeedDegPerSec * safeDt);
                    if (Math.Abs(DeltaAngle(npc.YawDeg, npc.DesiredYawDeg)) <= 4.0f)
                    {
                        npc.YawDeg = npc.DesiredYawDeg;
                        npc.IsTurning = false;
                        npc.AnimState = GuessWhoNpcAnimState.Walk;
                    }
                    continue;
                }

                // 3. Walking -> PausingAtPoi
                if (npc.AnimState == GuessWhoNpcAnimState.Walk)
                {
                    if (npc.TargetWaypointIndex < 0 || npc.TargetWaypointIndex >= wpCount)
                    {
                        npc.TargetWaypointIndex = PickDifferentWaypointIndex(-1);
                    }

                    GuessWhoVec3 target = _waypoints[npc.TargetWaypointIndex];
                    float dx = target.X - npc.Position.X;
                    float dz = target.Z - npc.Position.Z;
                    float distSq = dx * dx + dz * dz;

                    if (distSq <= WaypointArrivalRadius * WaypointArrivalRadius)
                    {
                        npc.Position = new GuessWhoVec3(target.X, target.Y, target.Z);
                        npc.AnimState = GuessWhoNpcAnimState.Idle;
                        npc.StateTimer = NextRange(PauseMinSec, PauseMaxSec);
                    }
                    else
                    {
                        float dist = (float)Math.Sqrt(distSq);
                        float dirX = dx / dist;
                        float dirZ = dz / dist;
                        float step = NormalStrollSpeed * safeDt;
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
                    }
                    continue;
                }

                // 4. PausingAtPoi (Idle) -> IdleEmote or Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.Idle)
                {
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        if (_rng.NextDouble() < 0.55)
                        {
                            npc.AnimState = GuessWhoNpcAnimState.Emote;
                            npc.StateTimer = NextRange(EmoteMinSec, EmoteMaxSec);
                        }
                        else
                        {
                            BeginTurnToNewWaypoint(npc);
                        }
                    }
                    continue;
                }

                // 5. IdleEmote -> Turning -> Walk
                if (npc.AnimState == GuessWhoNpcAnimState.Emote)
                {
                    npc.StateTimer -= safeDt;
                    if (npc.StateTimer <= 0f)
                    {
                        BeginTurnToNewWaypoint(npc);
                    }
                }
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

            if (!IsInitialized || hiderPlayerId == 0L || maxRange <= 0f)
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
            if (nowTime >= nearest.ScatterUntil)
            {
                nearest.TargetWaypointIndex = PickDifferentWaypointIndex(nearest.TargetWaypointIndex);
                nearest.AnimState = GuessWhoNpcAnimState.Walk;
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
            _hiderTasks.Clear();
            _hiderVariants.Clear();
            _hiderSwapReadyTime.Clear();
            _centerX = 0f;
            _centerY = 0f;
            _centerZ = 0f;
            _arenaRadius = 16f;
            IsInitialized = false;
        }

        private void BeginTurnToNewWaypoint(GuessWhoNpcState npc)
        {
            npc.TargetWaypointIndex = PickDifferentWaypointIndex(npc.TargetWaypointIndex);
            npc.DesiredYawDeg = ComputeYawDeg(npc.Position, _waypoints[npc.TargetWaypointIndex]);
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
