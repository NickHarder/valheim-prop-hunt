#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    /// <summary>
    /// Phase 5 Milestone M3 deterministic deep AI, Guess Who crowd zero-tell parity,
    /// non-X-ray Hunter mezzanine sweeps, wall-tucked Hider prop, and 5-submode
    /// (Standard, GuessWho, Infected, PropRoulette, TagSwap) 1,000-tick stress suite.
    /// </summary>
    public sealed class M3DeepAiAndCrowdStressTests
    {
        private readonly struct Rect2D
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public Rect2D(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
        }

        // Exact VikingGreatHall ground-floor obstacles (central hearth aisle + 6 feast tables + 4 side tables).
        private static readonly Rect2D[] GreatHallObstacles =
        {
            new Rect2D(-6.5f,  8.0f, -2.4f,  2.4f),
            new Rect2D(-9.25f, -4.75f, -4.95f, -2.65f),
            new Rect2D(-2.25f,  2.25f, -4.95f, -2.65f),
            new Rect2D( 4.75f,  9.25f, -4.95f, -2.65f),
            new Rect2D(-9.25f, -4.75f,  2.65f,  4.95f),
            new Rect2D(-2.25f,  2.25f,  2.65f,  4.95f),
            new Rect2D( 4.75f,  9.25f,  2.65f,  4.95f),
            new Rect2D(-5.25f, -1.75f,  5.45f,  7.75f),
            new Rect2D( 1.75f,  5.25f,  5.45f,  7.75f),
            new Rect2D(-5.25f, -1.75f, -7.75f, -5.45f),
            new Rect2D( 1.75f,  5.25f, -7.75f, -5.45f)
        };

        private static readonly (float X, float Y, float Z)[] GreatHallMezzanineWaypoints =
        {
            (-10.0f, 0.2f,  1.2f),
            (-10.0f, 3.1f,  8.6f),
            ( -6.0f, 3.1f,  8.8f),
            (  0.0f, 3.1f,  8.8f),
            (  6.0f, 3.1f,  8.8f),
            ( 10.0f, 3.1f,  8.6f),
            ( 10.0f, 0.2f,  1.2f),
            (-10.0f, 0.2f, -1.2f),
            (-10.0f, 3.1f, -8.6f),
            ( -6.0f, 3.1f, -8.8f),
            (  0.0f, 3.1f, -8.8f),
            (  6.0f, 3.1f, -8.8f)
        };

        private static readonly (float X, float Z)[] GreatHallGroundWaypoints =
        {
            (-11.2f, -2.8f), (-11.2f, 0.0f), (-11.2f, 2.8f),
            ( 10.6f, -2.8f), ( 10.6f, 0.0f), ( 10.6f, 2.8f),
            ( -3.5f,  2.6f), (  3.5f, 2.6f), ( -3.5f, -2.6f), ( 3.5f, -2.6f),
            (-12.2f,  5.2f), ( -6.4f, 5.2f), (  0.0f,  5.2f), ( 6.4f,  5.2f), (12.2f,  5.2f),
            (-12.2f, -5.2f), ( -6.4f,-5.2f), (  0.0f, -5.2f), ( 6.4f, -5.2f), (12.2f, -5.2f),
            (-10.5f,  8.1f), (  0.0f, 8.1f), ( 10.5f,  8.1f),
            (-10.5f, -8.1f), (  0.0f,-8.1f), ( 10.5f, -8.1f)
        };

        private sealed class SimNavAgent
        {
            public int Id;
            public bool IsHunter;
            public float X;
            public float Y;
            public float Z;
            public float YawDeg;
            public float GoalX;
            public float GoalY;
            public float GoalZ;
            public float WaypointTimer;
            public float AnchorX;
            public float AnchorZ;
            public float StuckTimer;
            public float UnwedgeUntil;
            public float UnwedgeYawDeg;
            public int UnwedgeAttempts;
            public bool Settled;
        }

        // ==================================================================
        // 1. 1,000-Tick Multi-Round Bot Navigation Stress (Stuck < 0.5%)
        // ==================================================================

        [Theory]
        [InlineData(101)]
        [InlineData(202)]
        [InlineData(303)]
        [InlineData(404)]
        [InlineData(505)]
        [InlineData(606)]
        public void BotNav_ThousandTickMultiRound_VikingGreatHall_StuckRateUnderHalfPercent(int seed)
        {
            var rng = new Random(seed);
            const int rounds = 3;
            const int ticksPerRound = 1000;
            const float dt = 0.05f;

            int totalMovingTicks = 0;
            int totalUnwedgeTriggers = 0;
            bool anyHunterReachedMezzanine = false;
            bool anyHiderSettledNearOuterWall = false;
            float maxSingleTickRise = 0f;

            for (int round = 0; round < rounds; round++)
            {
                var agents = new List<SimNavAgent>(6);

                // 2 AI Seekers starting on ground floor
                for (int s = 0; s < 2; s++)
                {
                    var wp = PickGreatHallWaypoint(rng, allowMezzanine: true);
                    agents.Add(new SimNavAgent
                    {
                        Id = s + 1,
                        IsHunter = true,
                        X = s == 0 ? -11.2f : 10.6f,
                        Y = 0f,
                        Z = 0f,
                        YawDeg = 0f,
                        GoalX = wp.X,
                        GoalY = wp.Y,
                        GoalZ = wp.Z,
                        WaypointTimer = 6.0f,
                        AnchorX = s == 0 ? -11.2f : 10.6f,
                        AnchorZ = 0f
                    });
                }

                // 4 AI Hiders tucking into outer walls/alcoves
                for (int h = 0; h < 4; h++)
                {
                    var tuck = PickGreatHallWallTuckWaypoint(rng);
                    float sx = (h % 2 == 0) ? -11.0f : 10.4f;
                    float sz = (h < 2) ? 5.2f : -5.2f;
                    agents.Add(new SimNavAgent
                    {
                        Id = 101 + h,
                        IsHunter = false,
                        X = sx,
                        Y = 0f,
                        Z = sz,
                        YawDeg = 0f,
                        GoalX = tuck.X,
                        GoalY = 0f,
                        GoalZ = tuck.Z,
                        WaypointTimer = 999f,
                        AnchorX = sx,
                        AnchorZ = sz
                    });
                }

                for (int tick = 0; tick < ticksPerRound; tick++)
                {
                    float now = tick * dt;
                    for (int a = 0; a < agents.Count; a++)
                    {
                        SimNavAgent ag = agents[a];

                        if (!ag.IsHunter && ag.Settled)
                        {
                            // Periodic flee re-tuck mid-round to stress Hider roaming + tucking
                            if (tick == 400 + a * 20)
                            {
                                var nextTuck = PickGreatHallWallTuckWaypoint(rng);
                                ag.GoalX = nextTuck.X;
                                ag.GoalY = 0f;
                                ag.GoalZ = nextTuck.Z;
                                ag.Settled = false;
                                ag.AnchorX = ag.X;
                                ag.AnchorZ = ag.Z;
                                ag.StuckTimer = 0f;
                            }
                            else
                            {
                                continue;
                            }
                        }

                        if (ag.IsHunter)
                        {
                            ag.WaypointTimer -= dt;
                            float dGoalSq = (ag.GoalX - ag.X) * (ag.GoalX - ag.X) + (ag.GoalZ - ag.Z) * (ag.GoalZ - ag.Z);
                            if (ag.WaypointTimer <= 0f ||
                                (dGoalSq <= 1.6f && MathF.Abs(ag.GoalY - ag.Y) <= GroundedBotNavMath.SameFloorVerticalToleranceMeters))
                            {
                                var nextWp = PickGreatHallWaypoint(rng, allowMezzanine: true);
                                ag.GoalX = nextWp.X;
                                ag.GoalY = nextWp.Y;
                                ag.GoalZ = nextWp.Z;
                                ag.WaypointTimer = 6.0f + (float)rng.NextDouble() * 2.5f;
                            }
                        }

                        float navX = ag.GoalX;
                        float navY = ag.GoalY;
                        float navZ = ag.GoalZ;
                        if (ag.IsHunter)
                        {
                            GroundedBotNavMath.ResolveGreatHallMezzanineNavGoal(
                                ag.X, ag.Y, ag.Z,
                                ag.GoalX, ag.GoalY, ag.GoalZ,
                                out navX, out navY, out navZ);
                        }

                        if (!ag.IsHunter)
                        {
                            float goalDx = ag.GoalX - ag.X;
                            float goalDz = ag.GoalZ - ag.Z;
                            if (goalDx * goalDx + goalDz * goalDz <= 0.55f * 0.55f)
                            {
                                ag.Settled = true;
                                ag.YawDeg = GroundedBotNavMath.NormalizeYawDeg(MathF.Round(ag.YawDeg / 90f) * 90f);
                                if (MathF.Abs(ag.X) >= 9.0f || MathF.Abs(ag.Z) >= 5.0f)
                                {
                                    anyHiderSettledNearOuterWall = true;
                                }
                                continue;
                            }
                        }

                        if (ag.Y <= 0.65f && navY < GroundedBotNavMath.GreatHallGroundCeilingThresholdY)
                        {
                            GroundedBotNavMath.ResolveGreatHallGroundCorridorGoal(
                                ag.X, ag.Z,
                                navX, navZ,
                                out navX, out navZ);
                        }

                        float dx = navX - ag.X;
                        float dz = navZ - ag.Z;
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        totalMovingTicks++;

                        float moveX = dist > 1e-4f ? dx / dist : 0f;
                        float moveZ = dist > 1e-4f ? dz / dist : 1f;

                        ag.StuckTimer += dt;
                        bool unwedged = GroundedBotNavMath.ComputeUnwedgeHeading(
                            ag.YawDeg,
                            ag.AnchorX,
                            ag.AnchorZ,
                            ag.X,
                            ag.Z,
                            ag.StuckTimer,
                            isAttemptingMove: true,
                            attemptSeed: ag.Id * 17 + ag.UnwedgeAttempts,
                            out float newUnwedgeYaw,
                            out bool resetWindow);

                        if (unwedged)
                        {
                            totalUnwedgeTriggers++;
                            ag.UnwedgeAttempts++;
                            ag.UnwedgeYawDeg = newUnwedgeYaw;
                            ag.UnwedgeUntil = now + GroundedBotNavMath.UnwedgeDurationSeconds;
                            if (ag.UnwedgeAttempts % 2 == 0)
                            {
                                if (ag.IsHunter)
                                {
                                    var fresh = PickGreatHallWaypoint(rng, allowMezzanine: true);
                                    ag.GoalX = fresh.X;
                                    ag.GoalY = fresh.Y;
                                    ag.GoalZ = fresh.Z;
                                    ag.WaypointTimer = 5.5f;
                                }
                                else
                                {
                                    var fresh = PickGreatHallWallTuckWaypoint(rng);
                                    ag.GoalX = fresh.X;
                                    ag.GoalY = 0f;
                                    ag.GoalZ = fresh.Z;
                                }
                            }
                        }

                        if (resetWindow)
                        {
                            ag.AnchorX = ag.X;
                            ag.AnchorZ = ag.Z;
                            ag.StuckTimer = 0f;
                        }

                        if (now < ag.UnwedgeUntil)
                        {
                            GroundedBotNavMath.YawToHorizontalDir(ag.UnwedgeYawDeg, out moveX, out moveZ);
                        }

                        // 3-ray analytical whisker obstacle avoidance on ground floor
                        bool groundFloorObstacles = ag.Y < GroundedBotNavMath.GreatHallGroundCeilingThresholdY;
                        CastGreatHallWhiskers(
                            ag.X, ag.Z, moveX, moveZ, groundFloorObstacles,
                            out bool fwdBlk, out float fwdClr,
                            out bool leftBlk, out float leftClr,
                            out bool rightBlk, out float rightClr);

                        GroundedBotNavMath.ComputeWhiskerSteerDirection(
                            moveX, moveZ,
                            fwdBlk, fwdClr,
                            leftBlk, leftClr,
                            rightBlk, rightClr,
                            preferTurnSign: (ag.Id % 2 == 0) ? 1 : -1,
                            out float steerX,
                            out float steerZ);

                        float speed = ag.IsHunter ? 5.8f : 5.2f;
                        float step = MathF.Min(MathF.Max(dist, 0.25f), speed * dt);
                        float candX = ag.X + steerX * step;
                        float candZ = ag.Z + steerZ * step;

                        GroundedBotNavMath.ClampInsideGreatHallInterior(candX, candZ, out candX, out candZ);

                        // Block solid penetration of ground obstacles (with smooth wall slide)
                        if (groundFloorObstacles && IsInsideAnyRect(candX, candZ, GreatHallObstacles))
                        {
                            if (!IsInsideAnyRect(candX, ag.Z, GreatHallObstacles))
                            {
                                candZ = ag.Z;
                            }
                            else if (!IsInsideAnyRect(ag.X, candZ, GreatHallObstacles))
                            {
                                candX = ag.X;
                            }
                            else
                            {
                                candX = ag.X;
                                candZ = ag.Z;
                            }
                        }

                        float prevY = ag.Y;
                        float floorProbeY = SampleGreatHallWalkableFloorY(candX, candZ, prevY);
                        float nextY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                            currentY: prevY,
                            hasTerrainHeight: false,
                            terrainY: 0f,
                            hasStructureHit: true,
                            structureHitY: floorProbeY,
                            fallbackY: 0f,
                            dt: dt);

                        float rise = nextY - prevY;
                        if (rise > maxSingleTickRise)
                        {
                            maxSingleTickRise = rise;
                        }

                        ag.X = candX;
                        ag.Y = nextY;
                        ag.Z = candZ;
                        ag.YawDeg = GroundedBotNavMath.NormalizeYawDeg(MathF.Atan2(steerX, steerZ) * (180f / MathF.PI));

                        Assert.True(float.IsFinite(ag.X) && float.IsFinite(ag.Y) && float.IsFinite(ag.Z));
                        Assert.InRange(ag.X, -GroundedBotNavMath.GreatHallHiderHalfX - 0.01f, GroundedBotNavMath.GreatHallHiderHalfX + 0.01f);
                        Assert.InRange(ag.Z, -GroundedBotNavMath.GreatHallHiderHalfZ - 0.01f, GroundedBotNavMath.GreatHallHiderHalfZ + 0.01f);
                        Assert.InRange(ag.Y, -0.05f, 3.25f);

                        if (ag.IsHunter && ag.Y >= 2.8f)
                        {
                            anyHunterReachedMezzanine = true;
                        }
                    }
                }
            }

            double stuckRate = totalMovingTicks > 0 ? (double)totalUnwedgeTriggers / totalMovingTicks : 0.0;
            Assert.True(
                stuckRate < 0.005,
                $"Seed {seed}: Bot stuck/unwedge rate {stuckRate:P3} ({totalUnwedgeTriggers}/{totalMovingTicks}) exceeded < 0.5% threshold.");
            Assert.True(
                maxSingleTickRise <= GroundedBotNavMath.DefaultVerticalSnapRate * dt + 0.02f,
                $"Seed {seed}: Detected vertical ceiling teleport spike of {maxSingleTickRise:F2}m in a single tick.");
            Assert.True(anyHunterReachedMezzanine, $"Seed {seed}: Expected AI Hunters to climb stairs and sweep the Y=3.0m Great Hall mezzanine.");
            Assert.True(anyHiderSettledNearOuterWall, $"Seed {seed}: Expected AI Hiders to settle neatly tucked along outer walls/alcoves.");
        }

        [Theory]
        [InlineData(11, 22f)]
        [InlineData(22, 26f)]
        [InlineData(33, 30f)]
        [InlineData(44, 24f)]
        [InlineData(55, 28f)]
        public void BotNav_ThousandTickGroundedCoastalTerrain_StuckRateAndWaterRecovery(int seed, float arenaRadius)
        {
            var rng = new Random(seed);
            const int ticks = 1000;
            const float dt = 0.05f;
            float maxDist = arenaRadius * 0.88f;

            // Grounded village obstacles: 3 small boulder/fence boxes scattered around center
            Rect2D[] boulders =
            {
                new Rect2D(-4.5f, -2.5f, -3.5f, -1.5f),
                new Rect2D( 3.0f,  5.0f,  2.0f,  4.0f),
                new Rect2D(-1.5f,  0.5f,  5.5f,  7.5f)
            };

            var agents = new List<SimNavAgent>(4);
            for (int i = 0; i < 4; i++)
            {
                // Agent 0 deliberately starts knee-deep in coastal water on the -Z shore to verify uphill recovery!
                float startX = i == 0 ? 0f : (i - 2) * 3.5f;
                float startZ = i == 0 ? -(arenaRadius * 0.78f) : 2.0f;
                float startY = SampleCoastalTerrainY(startX, startZ, arenaRadius);
                agents.Add(new SimNavAgent
                {
                    Id = i + 1,
                    IsHunter = i < 2,
                    X = startX,
                    Y = startY,
                    Z = startZ,
                    GoalX = 2.0f,
                    GoalY = 32.0f,
                    GoalZ = 3.0f,
                    WaypointTimer = 5.0f,
                    AnchorX = startX,
                    AnchorZ = startZ
                });
            }

            int totalMovingTicks = 0;
            int totalUnwedgeTriggers = 0;
            bool waterAgentRecoveredDry = false;

            for (int tick = 0; tick < ticks; tick++)
            {
                float now = tick * dt;
                for (int i = 0; i < agents.Count; i++)
                {
                    SimNavAgent ag = agents[i];
                    ag.WaypointTimer -= dt;
                    float dSq = (ag.GoalX - ag.X) * (ag.GoalX - ag.X) + (ag.GoalZ - ag.Z) * (ag.GoalZ - ag.Z);
                    if (ag.WaypointTimer <= 0f || dSq <= 1.6f)
                    {
                        double ang = rng.NextDouble() * Math.PI * 2.0;
                        float rad = (float)(Math.Sqrt(rng.NextDouble()) * arenaRadius * 0.60);
                        ag.GoalX = (float)Math.Cos(ang) * rad;
                        ag.GoalZ = (float)Math.Sin(ang) * rad + 2.5f; // Bias toward dry side
                        ag.WaypointTimer = 5.5f;
                    }

                    totalMovingTicks++;
                    float dx = ag.GoalX - ag.X;
                    float dz = ag.GoalZ - ag.Z;
                    float dist = MathF.Sqrt(dx * dx + dz * dz);
                    float moveX = dist > 1e-4f ? dx / dist : 0f;
                    float moveZ = dist > 1e-4f ? dz / dist : 1f;

                    ag.StuckTimer += dt;
                    bool unwedged = GroundedBotNavMath.ComputeUnwedgeHeading(
                        ag.YawDeg, ag.AnchorX, ag.AnchorZ, ag.X, ag.Z,
                        ag.StuckTimer, isAttemptingMove: true,
                        attemptSeed: ag.Id * 17 + ag.UnwedgeAttempts,
                        out float newYaw, out bool resetWindow);
                    if (unwedged)
                    {
                        totalUnwedgeTriggers++;
                        ag.UnwedgeAttempts++;
                        ag.UnwedgeYawDeg = newYaw;
                        ag.UnwedgeUntil = now + GroundedBotNavMath.UnwedgeDurationSeconds;
                    }

                    if (resetWindow)
                    {
                        ag.AnchorX = ag.X;
                        ag.AnchorZ = ag.Z;
                        ag.StuckTimer = 0f;
                    }

                    if (now < ag.UnwedgeUntil)
                    {
                        GroundedBotNavMath.YawToHorizontalDir(ag.UnwedgeYawDeg, out moveX, out moveZ);
                    }

                    CastRectArrayWhiskers(
                        ag.X, ag.Z, moveX, moveZ, boulders, maxDist,
                        out bool fB, out float fC, out bool lB, out float lC, out bool rB, out float rC);
                    GroundedBotNavMath.ComputeWhiskerSteerDirection(
                        moveX, moveZ, fB, fC, lB, lC, rB, rC,
                        preferTurnSign: (ag.Id % 2 == 0) ? 1 : -1,
                        out moveX, out moveZ);

                    if (GroundedBotNavMath.ComputeWaterRecoverySteer(
                            ag.X, ag.Y, ag.Z, 0f, 0f, moveX, moveZ,
                            out float swimY, out moveX, out moveZ))
                    {
                        ag.Y = swimY;
                    }

                    float step = 5.4f * dt;
                    float candX = ag.X + moveX * step;
                    float candZ = ag.Z + moveZ * step;
                    float radial = MathF.Sqrt(candX * candX + candZ * candZ);
                    if (radial > maxDist)
                    {
                        candX = candX / radial * maxDist;
                        candZ = candZ / radial * maxDist;
                    }

                    if (IsInsideAnyRect(candX, candZ, boulders))
                    {
                        candX = ag.X;
                        candZ = ag.Z;
                    }

                    float terrainY = SampleCoastalTerrainY(candX, candZ, arenaRadius);
                    // Simulate raised wooden porch floor (+1.05m) near (0, 0) and overhead cabin roof (+4.2m) near (6, 6)
                    bool onPorch = candX >= -2f && candX <= 2f && candZ >= -2f && candZ <= 2f;
                    bool underRoof = candX >= 4f && candX <= 8f && candZ >= 4f && candZ <= 8f;
                    bool hasStruct = onPorch || underRoof;
                    float structY = onPorch ? terrainY + 1.05f : (underRoof ? terrainY + 4.2f : 0f);

                    float snappedY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                        ag.Y, hasTerrainHeight: true, terrainY: terrainY,
                        hasStructureHit: hasStruct, structureHitY: structY,
                        fallbackY: 32.0f, dt: dt);
                    if (snappedY < GroundedBotNavMath.WaterSubmergeThresholdY)
                    {
                        snappedY = GroundedBotNavMath.SwimSurfaceClampY;
                    }

                    // Never snap onto overhead +4.2m roof
                    Assert.True(
                        snappedY <= terrainY + 1.55f,
                        $"Seed {seed}: Agent {ag.Id} snapped onto overhead roof (Y={snappedY:F2}, terrain={terrainY:F2}).");

                    ag.X = candX;
                    ag.Y = snappedY;
                    ag.Z = candZ;
                    ag.YawDeg = GroundedBotNavMath.NormalizeYawDeg(MathF.Atan2(moveX, moveZ) * (180f / MathF.PI));

                    if (i == 0 && tick > 40 && ag.Y >= 30.2f)
                    {
                        waterAgentRecoveredDry = true;
                    }
                }
            }

            double stuckRate = (double)totalUnwedgeTriggers / totalMovingTicks;
            Assert.True(
                stuckRate < 0.005,
                $"Seed {seed}: Grounded coastal stuck/unwedge rate {stuckRate:P3} ({totalUnwedgeTriggers}/{totalMovingTicks}) exceeded < 0.5%.");
            Assert.True(waterAgentRecoveredDry, $"Seed {seed}: Coastal water-submerged bot failed to recover uphill onto dry terrain.");
        }

        [Fact]
        public void BotNav_GreatHallMezzanineCeiling_NeverTeleportsUpThroughThreeMeterFloor()
        {
            // Sky-arena bot on ground floor (5600.0m) walks underneath a 3.0m mezzanine (5603.0m):
            // ComputeSmoothedVerticalSnap MUST reject the overhead 3.0m slab (> 1.8m overheadRejectDelta).
            float groundUnderMezz = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 5600.0f,
                hasTerrainHeight: false,
                terrainY: 0f,
                hasStructureHit: true,
                structureHitY: 5603.0f,
                fallbackY: 5600.0f,
                dt: 0.05f);
            Assert.Equal(5600.0f, groundUnderMezz, 3);

            // Stepping up a 3-step staircase (0 -> 1.0 -> 2.0 -> 3.0) succeeds smoothly step-by-step
            float y = 5600.0f;
            float[] stairHeights = { 5601.0f, 5602.0f, 5603.0f };
            foreach (float stepHeight in stairHeights)
            {
                for (int t = 0; t < 6; t++)
                {
                    y = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                        currentY: y,
                        hasTerrainHeight: false,
                        terrainY: 0f,
                        hasStructureHit: true,
                        structureHitY: stepHeight,
                        fallbackY: 5600.0f,
                        dt: 0.05f);
                }

                Assert.Equal(stepHeight, y, 2);
            }
        }

        // ==================================================================
        // 2. Smart Non-X-Ray AI Hunter Mezzanine Sweeps & Detection Matrix
        // ==================================================================

        [Theory]
        [InlineData(25.0f, 0.2f, true,  true,  99f, 99f, false, false)] // Motionless disguised prop at 5.0m -> ZERO X-ray!
        [InlineData( 3.2f, 0.2f, true,  true,  99f, 99f, false, true)]  // Close 1.79m same-floor physical inspection -> detects!
        [InlineData( 2.2f, 3.0f, true,  true,  99f, 99f, false, false)] // 1.48m horiz BUT 3.0m vertical (mezzanine!) -> NO ceiling X-ray!
        [InlineData(36.0f, 0.3f, true,  true,  2.0f, 99f, false, true)] // Witnessed motion 2.0s ago -> detects!
        [InlineData(36.0f, 0.3f, true,  true,  99f, 3.5f, false, true)] // Witnessed morph 3.5s ago -> detects!
        [InlineData(36.0f, 0.3f, true,  true,  6.0f, 5.0f, false, false)] // Expired motion & morph memory -> no X-ray!
        [InlineData(49.0f, 0.5f, true,  true,  99f, 99f, true,  true)]  // Recent same-floor taunt noise -> detects!
        [InlineData(16.0f, 0.1f, false, false, 0.1f, 0.1f, true, false)] // Blocked LOS (behind wall/floor) -> NEVER detects!
        public void NonXrayHunterDetection_MatrixAcrossMotionMorphTauntFloorAndLos(
            float horizDistSq,
            float vertDeltaAbs,
            bool hasLos,
            bool isDisguised,
            float secSinceMove,
            float secSinceMorph,
            bool hasRecentTaunt,
            bool expectedDetected)
        {
            bool actual = GroundedBotNavMath.CanHunterDetectPropHiderNonXray(
                horizDistSq,
                vertDeltaAbs,
                hasLos,
                isDisguised,
                secSinceMove,
                secSinceMorph,
                hasRecentTaunt);

            Assert.Equal(expectedDetected, actual);
        }

        [Theory]
        [InlineData(3.24f, 0.2f, 2.6f, true)]   // Same floor 1.8m -> valid melee
        [InlineData(6.76f, 2.8f, 2.6f, true)]   // Exact 2.6m reach & 2.8m elevation boundary -> valid
        [InlineData(0.25f, 3.0f, 2.6f, false)]  // Directly underneath mezzanine (3.0m vertical) -> BLOCKED!
        [InlineData(0.00f, 3.4f, 2.6f, false)]  // Ground floor vs upper balcony decoy/hider (3.4m) -> BLOCKED!
        [InlineData(8.41f, 0.0f, 2.6f, false)]  // Beyond 2.6m horizontal reach -> BLOCKED!
        [InlineData(float.NaN, 0.0f, 2.6f, false)] // Non-finite guard -> BLOCKED!
        public void HunterMeleeElevation_BlocksCrossFloorSwingsAcrossHidersNpcsAndDecoys(
            float horizDistSq,
            float vertDeltaAbs,
            float meleeRange,
            bool expectedAllowed)
        {
            Assert.Equal(
                expectedAllowed,
                GroundedBotNavMath.CanHunterMeleeTargetAtElevation(horizDistSq, vertDeltaAbs, meleeRange));
        }

        [Theory]
        [InlineData(-4.0f, 0.0f,  0.0f, -2.0f, 3.1f,  8.8f, true,  -10.0f, 0.2f,  1.2f)] // Ground West -> North Mezz via West-North stair
        [InlineData( 5.0f, 0.0f,  0.0f,  4.0f, 3.1f,  8.8f, true,   10.0f, 0.2f,  1.2f)] // Ground East -> North Mezz via East-North stair
        [InlineData( 2.0f, 0.0f, -1.0f,  2.0f, 3.1f, -8.8f, true,  -10.0f, 0.2f, -1.2f)] // Ground -> South Mezz via West-South stair
        [InlineData(-10.0f, 1.9f, 4.5f,  0.0f, 3.1f,  8.8f, true,  -10.0f, 3.1f,  8.6f)] // Mid-staircase -> stays centered to landing
        [InlineData( 0.0f, 3.1f,  8.8f,  0.0f, 0.0f,  0.0f, true,  -10.0f, 3.1f,  8.2f)] // North Mezz -> Ground routes to landing first
        [InlineData( 6.0f, 3.1f,  8.8f,  0.0f, 3.1f, -8.8f, true,   10.0f, 3.1f,  8.2f)] // North Mezz -> South Mezz descends stairs first
        public void GreatHallMezzanineRouting_RoutesAllThreeStaircasesAndSameStoryDirect(
            float bx, float by, float bz,
            float gx, float gy, float gz,
            bool expectedRerouted,
            float expectedNavX, float expectedNavY, float expectedNavZ)
        {
            bool rerouted = GroundedBotNavMath.ResolveGreatHallMezzanineNavGoal(
                bx, by, bz, gx, gy, gz,
                out float nx, out float ny, out float nz);

            Assert.Equal(expectedRerouted, rerouted);
            Assert.Equal(expectedNavX, nx, 2);
            Assert.Equal(expectedNavY, ny, 2);
            Assert.Equal(expectedNavZ, nz, 2);
        }

        [Fact]
        public void GreatHallMezzanineSweep_HunterClimbsSweepsNorthAndSouthGalleriesAndDescends()
        {
            var goals = new (float X, float Y, float Z)[]
            {
                ( 6.0f, 3.0f,  8.8f), // North mezzanine east prop cluster
                ( 0.0f, 0.0f,  5.2f), // Ground floor aisle check
                ( 0.0f, 3.0f, -8.8f), // South mezzanine center prop cluster
                (-11.0f, 0.0f, 0.0f)  // Return to west nave ground
            };

            float x = 5.0f;
            float y = 0.0f;
            float z = 5.2f;
            const float dt = 0.05f;
            const float speed = 5.8f;

            foreach (var goal in goals)
            {
                bool reached = false;
                for (int step = 0; step < 300; step++)
                {
                    GroundedBotNavMath.ResolveGreatHallMezzanineNavGoal(
                        x, y, z, goal.X, goal.Y, goal.Z,
                        out float navX, out float navY, out float navZ);

                    float dx = navX - x;
                    float dz = navZ - z;
                    float dist = MathF.Sqrt(dx * dx + dz * dz);
                    if (dist > 0.05f)
                    {
                        float move = MathF.Min(dist, speed * dt);
                        x += (dx / dist) * move;
                        z += (dz / dist) * move;
                    }

                    float targetFloorY = SampleGreatHallWalkableFloorY(x, z, y);
                    float nextY = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                        y, false, 0f, true, targetFloorY, 0f, dt);

                    // Assert smooth stair climb without ever jumping > 0.45m per 0.05s tick
                    Assert.True(nextY - y <= 0.45f, $"Unexpected ceiling jump: {y:F2} -> {nextY:F2}.");
                    y = nextY;

                    float goalDistSq = (goal.X - x) * (goal.X - x) + (goal.Z - z) * (goal.Z - z);
                    if (goalDistSq <= 0.8f * 0.8f && MathF.Abs(goal.Y - y) <= 0.5f)
                    {
                        reached = true;
                        break;
                    }
                }

                Assert.True(reached, $"Hunter failed to reach mezzanine/ground sweep goal ({goal.X},{goal.Y},{goal.Z}); ended at ({x:F2},{y:F2},{z:F2}).");
            }
        }

        // ==================================================================
        // 3. Guess Who 1,000-Tick Crowd & Zero-Tell Parity Stress
        // ==================================================================

        [Theory]
        [InlineData(1001, 24)]
        [InlineData(1002, 30)]
        [InlineData(1003, 36)]
        [InlineData(2001, 24)]
        [InlineData(2002, 30)]
        [InlineData(2003, 36)]
        public void GuessWho_ThousandTickCrowdStress_ZeroNaNZeroOobAndFullAmbientStateCoverage(int seed, int npcCount)
        {
            var sim = new GuessWhoSimulation();
            var waypoints = BuildGreatHallGuessWhoWaypoints();
            var hiders = new long[] { 1001L, 1002L };
            sim.Initialize(waypoints, npcCount, hiders, tasksPerHider: 3, seed: seed);

            var ambientPois = new List<GuessWhoPoiNode>
            {
                new GuessWhoPoiNode(GuessWhoPoiKind.Bench, new GuessWhoVec3(-6.4f, 0f, 5.2f), 180f),
                new GuessWhoPoiNode(GuessWhoPoiKind.Bench, new GuessWhoVec3( 6.4f, 0f, -5.2f), 0f),
                new GuessWhoPoiNode(GuessWhoPoiKind.Workbench, new GuessWhoVec3(-11.2f, 0f, 2.8f), 90f),
                new GuessWhoPoiNode(GuessWhoPoiKind.Hearth, new GuessWhoVec3(-3.5f, 0f, 2.6f), 180f),
                new GuessWhoPoiNode(GuessWhoPoiKind.Hearth, new GuessWhoVec3( 3.5f, 0f, -2.6f), 0f)
            };
            sim.SetAmbientPois(ambientPois);

            Assert.Equal(npcCount, sim.Npcs.Count);
            Assert.Equal(npcCount, sim.Npcs.Select(n => n.Id).Distinct().Count());

            var observedStates = new HashSet<GuessWhoNpcAnimState>();
            const float dt = 0.05f;
            const int ticks = 1000;
            var seekers = new List<GuessWhoVec3>(1);

            for (int tick = 0; tick < ticks; tick++)
            {
                float now = tick * dt;
                float angle = now * 0.45f;
                seekers.Clear();
                seekers.Add(new GuessWhoVec3(MathF.Cos(angle) * 7.5f, 0f, MathF.Sin(angle) * 5.0f));

                if (tick == 300 || tick == 700)
                {
                    sim.TriggerScatter(seekers[0], now, radiusMeters: 10.0f, durationSec: 3.5f);
                }

                sim.Tick(dt, now, seekers);

                for (int i = 0; i < sim.Npcs.Count; i++)
                {
                    GuessWhoNpcState npc = sim.Npcs[i];
                    Assert.True(float.IsFinite(npc.Position.X) && float.IsFinite(npc.Position.Y) && float.IsFinite(npc.Position.Z));
                    Assert.True(float.IsFinite(npc.YawDeg) && float.IsFinite(npc.CurrentSpeed));
                    Assert.InRange(npc.VariantId, (byte)0, (byte)(GuessWhoSimulation.VariantCount - 1));
                    Assert.True(
                        npc.Position.X >= -18f && npc.Position.X <= 18f &&
                        npc.Position.Z >= -15f && npc.Position.Z <= 15f,
                        $"Seed {seed}: NPC {npc.Id} drifted OOB to {npc.Position} at tick {tick}.");
                    observedStates.Add(npc.AnimState);
                }
            }

            Assert.Contains(GuessWhoNpcAnimState.Walk, observedStates);
            Assert.Contains(GuessWhoNpcAnimState.Idle, observedStates);
            Assert.Contains(GuessWhoNpcAnimState.Emote, observedStates);
            Assert.Contains(GuessWhoNpcAnimState.Scatter, observedStates);
            Assert.Contains(GuessWhoNpcAnimState.JogBurst, observedStates);
            bool sawAmbient =
                observedStates.Contains(GuessWhoNpcAnimState.SitBench) ||
                observedStates.Contains(GuessWhoNpcAnimState.HammerWork) ||
                observedStates.Contains(GuessWhoNpcAnimState.WarmHearth);
            Assert.True(sawAmbient, $"Seed {seed}: Expected Guess Who crowd to exercise ambient POI states (SitBench/HammerWork/WarmHearth).");
        }

        [Fact]
        public void GuessWho_ZeroTellSuspicionParity_IdenticalKinematicsScoreIdenticallyAndIsolateFloors()
        {
            var sim = new GuessWhoSimulation();
            var waypoints = BuildGreatHallGuessWhoWaypoints();
            sim.Initialize(waypoints, npcCount: 24, hiderPlayerIds: new[] { 501L }, tasksPerHider: 3, seed: 4242);

            // Pack 4 crowd NPCs tightly around (0, 0, 5.2) on the ground floor; park remaining NPCs far out of vision range
            for (int i = 0; i < sim.Npcs.Count; i++)
            {
                if (i < 4)
                {
                    sim.Npcs[i].Position = new GuessWhoVec3(0.4f * i, 0f, 5.2f);
                    sim.Npcs[i].CurrentSpeed = GuessWhoSimulation.NormalStrollSpeed;
                    sim.Npcs[i].AnimState = GuessWhoNpcAnimState.Walk;
                }
                else
                {
                    sim.Npcs[i].Position = new GuessWhoVec3(-12.0f, 0f, -8.5f);
                    sim.Npcs[i].CurrentSpeed = 0f;
                    sim.Npcs[i].AnimState = GuessWhoNpcAnimState.Idle;
                }
            }

            // 1. Calm blended Hider strolling at 2.3 m/s inside the crowd vs sprinting Hider at 5.8 m/s
            var seekerPos = new GuessWhoVec3(0f, 0f, 2.0f);
            var candidates = new List<(long Id, GuessWhoVec3 Pos, float Speed)>
            {
                (501L, new GuessWhoVec3(0.5f, 0f, 5.2f), GuessWhoSimulation.NormalStrollSpeed),
                (502L, new GuessWhoVec3(-2.5f, 0f, 5.2f), 5.8f)
            };

            bool found = sim.EvaluateSeekerSuspicionTarget(
                seekerPos, 10.0f, candidates, nowTime: 10.0f,
                out bool isNpc, out _, out long pickedHiderId, out _);
            Assert.True(found);
            Assert.False(isNpc);
            Assert.Equal(502L, pickedHiderId);

            // 2. Cross-floor isolation: Hider alone on Y=3.4m mezzanine directly above the 4 ground-floor villagers
            // must NOT be shielded by the ground-floor crowd (must score as isolated -> targeted by a mezzanine Seeker!).
            var mezzSeekerPos = new GuessWhoVec3(2.0f, 3.4f, 5.2f);
            var mezzHider = new List<(long Id, GuessWhoVec3 Pos, float Speed)>
            {
                (501L, new GuessWhoVec3(0.5f, 3.4f, 5.2f), GuessWhoSimulation.NormalStrollSpeed)
            };

            bool mezzFound = sim.EvaluateSeekerSuspicionTarget(
                mezzSeekerPos, 9.0f, mezzHider, nowTime: 10.0f,
                out bool mezzIsNpc, out _, out long mezzPickedId, out _);
            Assert.True(mezzFound);
            Assert.False(mezzIsNpc);
            Assert.Equal(501L, mezzPickedId);

            // 3. NaN/Infinity resilience
            sim.Tick(0.05f, float.NaN);
            sim.Tick(float.NaN, 10.0f);
            Assert.Equal(24, sim.Npcs.Count);
        }

        [Fact]
        public void GuessWho_QuietBodySwap_SwapsPositionsVariantsClearsSocialAndRejectsInvalidInputs()
        {
            var sim = new GuessWhoSimulation();
            sim.Initialize(BuildGreatHallGuessWhoWaypoints(), npcCount: 24, hiderPlayerIds: new[] { 701L, 702L }, tasksPerHider: 3, seed: 777);

            // Reject NaN position cleanly without mutating state
            Assert.False(sim.TryBodySwap(
                701L, new GuessWhoVec3(float.NaN, 0f, 0f), 5.0f,
                GuessWhoSimulation.DefaultBodySwapRangeMeters,
                GuessWhoSimulation.DefaultBodySwapCooldownSec,
                out _, out _, out _, out _));

            // Park all other NPCs away so NPC #1 is deterministically nearest to Hider 701
            for (int i = 1; i < sim.Npcs.Count; i++)
            {
                sim.Npcs[i].Position = new GuessWhoVec3(-11.0f, 0f, -8.0f);
            }

            // Place NPC #1 right next to Hider 701 in SocialChat to verify partner cleanup & clean Walk transition
            GuessWhoNpcState targetNpc = sim.Npcs[0];
            targetNpc.Position = new GuessWhoVec3(3.0f, 0f, 5.2f);
            targetNpc.VariantId = 4;
            targetNpc.AnimState = GuessWhoNpcAnimState.SocialChat;
            byte oldHiderVariant = sim.GetHiderVariant(701L);
            if (oldHiderVariant == 4)
            {
                targetNpc.VariantId = 2;
            }
            byte expectedNewVariant = targetNpc.VariantId;

            var hiderStartPos = new GuessWhoVec3(1.5f, 0f, 5.2f);
            bool swapped = sim.TryBodySwap(
                701L, hiderStartPos, nowTime: 10.0f,
                maxRange: GuessWhoSimulation.DefaultBodySwapRangeMeters,
                cooldownSec: GuessWhoSimulation.DefaultBodySwapCooldownSec,
                out byte swappedNpcId, out GuessWhoVec3 newHiderPos, out byte newVariantId, out float cdRem);

            Assert.True(swapped);
            Assert.Equal(targetNpc.Id, swappedNpcId);
            Assert.Equal(expectedNewVariant, newVariantId);
            Assert.Equal(3.0f, newHiderPos.X, 3);
            Assert.Equal(5.2f, newHiderPos.Z, 3);
            Assert.Equal(GuessWhoSimulation.DefaultBodySwapCooldownSec, cdRem, 3);
            Assert.Equal(oldHiderVariant, targetNpc.VariantId);
            Assert.Equal(1.5f, targetNpc.Position.X, 3);
            Assert.Equal(GuessWhoNpcAnimState.Walk, targetNpc.AnimState);
            Assert.Equal(GuessWhoSimulation.NormalStrollSpeed, targetNpc.CurrentSpeed, 3);

            // Immediate retry during cooldown is rejected with accurate remaining cooldown
            bool retryEarly = sim.TryBodySwap(
                701L, newHiderPos, nowTime: 11.5f,
                maxRange: GuessWhoSimulation.DefaultBodySwapRangeMeters,
                cooldownSec: GuessWhoSimulation.DefaultBodySwapCooldownSec,
                out _, out _, out _, out float earlyRem);
            Assert.False(retryEarly);
            Assert.Equal(2.5f, earlyRem, 2);

            // After cooldown expires, swap succeeds again
            bool retryAfterCd = sim.TryBodySwap(
                701L, newHiderPos, nowTime: 14.5f,
                maxRange: GuessWhoSimulation.DefaultBodySwapRangeMeters,
                cooldownSec: GuessWhoSimulation.DefaultBodySwapCooldownSec,
                out _, out _, out _, out _);
            Assert.True(retryAfterCd);
        }

        [Fact]
        public void GuessWho_MultiRoundReset_ZeroStateLeakAcrossFiveConsecutiveRounds()
        {
            var sim = new GuessWhoSimulation();
            var waypoints = BuildGreatHallGuessWhoWaypoints();

            for (int round = 1; round <= 5; round++)
            {
                long hiderId = 900L + round;
                sim.Initialize(waypoints, npcCount: 24 + round * 2, hiderPlayerIds: new[] { hiderId }, tasksPerHider: 3, seed: 3000 + round);

                Assert.Equal(24 + round * 2, sim.Npcs.Count);
                Assert.Equal(0f, sim.GetBodySwapCooldownRemaining(hiderId, 0f), 3);

                IReadOnlyList<GuessWhoTaskNode> tasks = sim.GetTasksForHider(hiderId);
                Assert.Equal(3, tasks.Count);
                Assert.All(tasks, t => Assert.False(t.Completed));

                // Complete one task, trigger scatter, tick 200 times
                Assert.True(sim.TryCompleteNearbyTask(hiderId, tasks[0].Position, GuessWhoSimulation.DefaultInteractRadius, out int done, out int total));
                Assert.Equal(1, done);
                Assert.Equal(3, total);

                sim.TriggerScatter(tasks[0].Position, nowTime: 2.0f, radiusMeters: 10f, durationSec: 3.5f);
                for (int t = 0; t < 200; t++)
                {
                    sim.Tick(0.05f, 2.0f + t * 0.05f);
                }

                // Previous round's hider must not leak tasks into next round
                if (round > 1)
                {
                    Assert.Empty(sim.GetTasksForHider(900L + round - 1));
                }
            }

            sim.Reset();
            Assert.False(sim.IsInitialized);
            Assert.Empty(sim.Npcs);
            Assert.Empty(sim.Waypoints);
            Assert.Empty(sim.AmbientPois);
        }

        // ==================================================================
        // 4. All 5 Submodes Multi-Round 1,000-Tick Behavioral Stress
        // ==================================================================

        [Theory]
        [InlineData(MatchMode.Standard,     1101)]
        [InlineData(MatchMode.Standard,     1102)]
        [InlineData(MatchMode.GuessWho,     2101)]
        [InlineData(MatchMode.GuessWho,     2102)]
        [InlineData(MatchMode.Infected,     3101)]
        [InlineData(MatchMode.Infected,     3102)]
        [InlineData(MatchMode.PropRoulette, 4101)]
        [InlineData(MatchMode.PropRoulette, 4102)]
        [InlineData(MatchMode.TagSwap,      5101)]
        [InlineData(MatchMode.TagSwap,      5102)]
        public void AllFiveSubmodes_MultiRoundThousandTickStress_RoleFairnessWinConditionsAndZeroLeaks(
            MatchMode mode,
            int seed)
        {
            var engine = new MatchSessionEngine();
            var rng = new Random(seed);
            var players = MakePlayers(6);
            var gwSim = new GuessWhoSimulation();

            Assert.True(mode.IsCompetitive());
            Assert.True(mode.SupportsHiderBots());
            Assert.Equal(mode == MatchMode.GuessWho, mode.UsesVillagerDisguise());
            Assert.Equal(mode == MatchMode.TagSwap, mode.IsTagSwapMode());
            Assert.Equal(mode == MatchMode.GuessWho || mode == MatchMode.PropRoulette, mode.ShouldBlockPropSampling(PropHuntPhase.ActiveHunt));

            const int rounds = 4;
            const int ticksPerRound = 250; // 4 * 250 = 1,000 ticks per submode seed!
            const float dt = 0.2f;

            for (int round = 0; round < rounds; round++)
            {
                engine.AssignRoles(players, mode, rng);

                int expectedSeekers = (mode == MatchMode.Infected || mode == MatchMode.TagSwap) ? 1 : 2;
                Assert.Equal(expectedSeekers, engine.SeekersAlive);
                Assert.Equal(6 - expectedSeekers, engine.HidersAlive);
                Assert.All(engine.Participants, p =>
                {
                    Assert.False(p.IsFrozen);
                    Assert.Equal(0, p.RoundEliminations);
                    Assert.Equal(0f, p.DisguiseHoldSeconds, 3);
                });

                int botSeekers = 1;
                int botHiders = 2;
                float remainingSec = 180f;
                float rouletteAccum = 0f;
                int rouletteMorphWaves = 0;

                if (mode == MatchMode.GuessWho)
                {
                    var hiderIds = engine.Participants.Where(p => p.Role == PlayerRole.Hider).Select(p => p.PlayerId).ToList();
                    gwSim.Initialize(BuildGreatHallGuessWhoWaypoints(), npcCount: 28, hiderPlayerIds: hiderIds, tasksPerHider: 3, seed: seed + round);
                }

                bool roundEnded = false;
                WinningTeam roundWinner = WinningTeam.Draw;

                for (int tick = 0; tick < ticksPerRound && !roundEnded; tick++)
                {
                    remainingSec = MathF.Max(0f, remainingSec - dt);

                    // Record survival/hold ticks for alive Hiders
                    foreach (MatchParticipant h in engine.Participants.Where(p => p.Alive && p.Role == PlayerRole.Hider))
                    {
                        if (mode == MatchMode.TagSwap)
                        {
                            engine.RecordTagSwapHoldTick(h.PlayerId, dt);
                        }
                        else
                        {
                            engine.RecordSurvivalTick(h.PlayerId, PropSizeTier.Small, dt, 1.5f);
                        }
                    }

                    if (mode == MatchMode.GuessWho)
                    {
                        gwSim.Tick(dt, tick * dt);
                        if (tick == 40)
                        {
                            MatchParticipant firstHider = engine.Participants.First(p => p.Role == PlayerRole.Hider);
                            var tasks = gwSim.GetTasksForHider(firstHider.PlayerId);
                            if (tasks.Count > 0 &&
                                gwSim.TryCompleteNearbyTask(firstHider.PlayerId, tasks[0].Position, GuessWhoSimulation.DefaultInteractRadius, out _, out _))
                            {
                                Assert.True(engine.RecordGuessWhoTaskCompleted(firstHider.PlayerId, 30f));
                            }
                        }
                    }
                    else if (mode == MatchMode.PropRoulette)
                    {
                        rouletteAccum += dt;
                        if (rouletteAccum >= 15f)
                        {
                            rouletteAccum = 0f;
                            rouletteMorphWaves++;
                            // Verify proportional HP scaling across roulette tier morphs (Small <-> Medium <-> Large)
                            float morphedHp = PropCatalog.ComputeProportionalSwappedHp(45f, 60f, 150f, isPreHide: false);
                            Assert.InRange(morphedHp, 1f, 150f);
                        }
                    }

                    // Trigger mid-round combat events tailored to each submode
                    if (tick == 60 || tick == 120 || tick == 180)
                    {
                        MatchParticipant? seeker = engine.Participants.FirstOrDefault(p => p.Alive && p.Role == PlayerRole.Seeker);
                        MatchParticipant? hider = engine.Participants.FirstOrDefault(p => p.Alive && p.Role == PlayerRole.Hider);

                        if (mode == MatchMode.TagSwap && seeker != null)
                        {
                            if (tick == 60 && hider != null)
                            {
                                Assert.True(MatchSessionEngine.IsTagSwapRangeValid(4.5f));
                                Assert.False(MatchSessionEngine.IsTagSwapRangeValid(12.0f));
                                Assert.True(engine.TryEliminateParticipant(
                                    hider.PeerUid, hider.PeerUid == 0L, hider.PlayerId, hider.PlayerName,
                                    seeker.PlayerId, infectedMode: false, isActiveHunt: true, mode: MatchMode.TagSwap));
                                Assert.Equal(PlayerRole.Seeker, hider.Role);
                                Assert.Equal(PlayerRole.Hider, seeker.Role);
                            }
                            else if (tick == 120 && botHiders > 0)
                            {
                                // Human Seeker kills AI Hider Bot -> swaps to Hider, replacement Seeker bot spawns
                                MatchParticipant curSeeker = engine.Participants.First(p => p.Alive && p.Role == PlayerRole.Seeker);
                                Assert.True(engine.TryTagSwapSeekerOntoBotHider(curSeeker.PlayerId));
                                Assert.Equal(PlayerRole.Hider, curSeeker.Role);
                                botHiders--;
                                botSeekers++;
                            }
                        }
                        else if (mode == MatchMode.Infected && seeker != null)
                        {
                            if (hider != null)
                            {
                                Assert.True(engine.TryEliminateParticipant(
                                    hider.PeerUid, hider.PeerUid == 0L, hider.PlayerId, hider.PlayerName,
                                    seeker.PlayerId, infectedMode: true, isActiveHunt: true, mode: MatchMode.Infected));
                                Assert.Equal(PlayerRole.Seeker, hider.Role);
                                Assert.True(hider.Alive);
                                Assert.Equal(15f, engine.LastEliminationBonusSeconds, 3);
                                remainingSec = MathF.Min(180f, remainingSec + engine.LastEliminationBonusSeconds);
                            }
                            else if (botHiders > 0)
                            {
                                // Infected AI Hider Bot flips to AI Seeker Bot + 15s bonus
                                Assert.True(engine.RecordBotElimination(seeker.PlayerId));
                                botHiders--;
                                botSeekers++;
                                remainingSec = MathF.Min(180f, remainingSec + 15f);
                            }
                        }
                        else if (seeker != null && hider != null)
                        {
                            Assert.True(engine.TryEliminateParticipant(
                                hider.PeerUid, hider.PeerUid == 0L, hider.PlayerId, hider.PlayerName,
                                seeker.PlayerId, infectedMode: false, isActiveHunt: true, mode: mode));
                            Assert.Equal(PlayerRole.Spectator, hider.Role);
                            Assert.False(hider.Alive);
                        }
                    }

                    if (engine.EvaluateWinCondition(mode, remainingSec, 0, out roundWinner, out _, botSeekers, botHiders))
                    {
                        roundEnded = true;
                    }
                }

                if (!roundEnded)
                {
                    Assert.True(engine.EvaluateWinCondition(mode, 0f, 0, out roundWinner, out string summary, botSeekers, botHiders));
                    Assert.Equal(WinningTeam.Hiders, roundWinner);
                    Assert.False(string.IsNullOrWhiteSpace(summary));
                }

                if (mode == MatchMode.PropRoulette)
                {
                    Assert.True(rouletteMorphWaves >= 2, "Expected multiple Prop Roulette morph waves per round.");
                }

                engine.AwardRoundWins(roundWinner, mode);
            }

            // Lifetime wins accumulated cleanly across the 4-round session
            Assert.True(engine.Participants.Sum(p => p.Wins) > 0);
        }

        [Theory]
        [InlineData("VikingGreatHall.blueprint")]
        [InlineData("TavernCourtyard.blueprint")]
        [InlineData("BlackForestOutpost.blueprint")]
        [InlineData("DvergrDockyard.blueprint")]
        [InlineData("MistlandsLibrary.blueprint")]
        public void AllFiveArenas_BlueprintHiderPropPoolsAndWallTuckBounds(string blueprintFile)
        {
            BlueprintDefinition def = BlueprintParser.ParseFile(GetArenaBlueprintPath(blueprintFile));
            Assert.True(def.TryGetSnapPoint("HiderSpawn", out _), $"{blueprintFile}: Missing HiderSpawn.");
            Assert.True(def.TryGetSnapPoint("SeekerSpawn", out _), $"{blueprintFile}: Missing SeekerSpawn.");

            var resolved = BlueprintParser.ResolvePieces(def, new Random(909));
            var validProps = resolved
                .Select(p => p.Prefab)
                .Where(pf => PropCatalog.ByPrefabName.ContainsKey(pf))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            Assert.True(
                validProps.Count >= 8,
                $"{blueprintFile}: Expected >= 8 distinct valid Hider props for bot disguising, found {validProps.Count}.");

            // Verify proportional HP preservation across Small/Medium/Large prop swaps (e.g. smoke-flee & PropRoulette)
            float[] maxHps = { 60f, 100f, 150f };
            foreach (float fromMax in maxHps)
            {
                foreach (float toMax in maxHps)
                {
                    float nextHp = PropCatalog.ComputeProportionalSwappedHp(fromMax * 0.5f, fromMax, toMax, isPreHide: false);
                    Assert.InRange(nextHp, 1f, toMax);
                    Assert.Equal(toMax * 0.5f, nextHp, 1);
                }
            }
        }

        // ==================================================================
        // 5. Mono.Cecil 0.11.6 Static Audits (Parity, Non-X-Ray, Guardrails)
        // ==================================================================

        [Fact]
        public void CecilAudit_GuessWhoZeroTellParity_AllEightInvariantsWired()
        {
            using var modAssembly = LoadModAssembly();

            TypeDefinition? disguiseType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.DisguiseVisualController");
            TypeDefinition? botCtrlType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.PropHuntBotController");
            TypeDefinition? gwNpcType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            TypeDefinition? stealthType = modAssembly.MainModule.GetType("ValheimPropHunt.Stealth.StealthLeakPatches");
            TypeDefinition? vikingFactoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            TypeDefinition? statNormType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.StatNormalizationPatches");
            TypeDefinition? msmType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");

            Assert.NotNull(disguiseType);
            Assert.NotNull(botCtrlType);
            Assert.NotNull(gwNpcType);
            Assert.NotNull(stealthType);
            Assert.NotNull(vikingFactoryType);
            Assert.NotNull(statNormType);
            Assert.NotNull(msmType);

            // 1. Cape parity across human Hiders, AI Hider Bots, and crowd NPCs (zero white CapeWolf, zero blue/olive CapeTrollHide, zero dyed CapeLinen)
            Assert.True(CallsMethod(GetMethod(disguiseType!, "ApplyGuessWhoVariantVisual"), "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"));
            Assert.True(CallsMethod(GetMethod(botCtrlType!, "CreateClientHiderBotVisual"), "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"));
            Assert.True(CallsMethod(GetMethod(botCtrlType!, "ApplyClientHiderBotSync"), "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"));
            Assert.True(CallsMethod(GetMethod(gwNpcType!, "ApplyNpcSyncClient"), "GuessWhoNpcController", "ApplyGuessWhoNpcCapeOverride"));
            MethodDefinition gwCctor = GetMethod(gwNpcType!, ".cctor");
            HashSet<string> gwCctorStrings = CollectStringLiterals(gwCctor);
            Assert.DoesNotContain("CapeWolf", gwCctorStrings);
            Assert.DoesNotContain("CapeTrollHide", gwCctorStrings);
            Assert.DoesNotContain("CapeLinen", gwCctorStrings);
            Assert.Contains("CapeDeerHide", gwCctorStrings);
            Assert.Contains("CapeLox", gwCctorStrings);

            // 2. Footstep cadence & audio suppression parity
            Assert.True(CallsMethod(GetMethod(stealthType!, "ShouldSuppressWorldLeaks"), "PropHuntState", "TryGetGuessWhoVariant"));
            bool factoryDisablesAnimEvents = vikingFactoryType!.Methods
                .Where(m => m.HasBody)
                .Any(m => CallsMethod(m, "Animator", "set_fireEvents"));
            Assert.True(factoryDisablesAnimEvents);

            // 3. Collision bypass parity (Seeker cannot bump-check Hider vs NPCs)
            Assert.True(CallsMethod(GetMethod(disguiseType!, "SyncGuessWhoPlayerCollisionBypass"), "Physics", "IgnoreCollision"));

            // 4. Speed curve parity
            MethodDefinition speedModPrefix = GetMethod(statNormType!, "SEMan_ApplyStatusEffectSpeedMods_Prefix");
            Assert.True(CallsMethod(speedModPrefix, "Character", "IsRunning") || CallsMethod(speedModPrefix, "Player", "IsRunning"));

            // 5. Bench-front sit parity (IsNearCachedBenchClient check in TickClient + CollectServerAmbientPois)
            MethodDefinition gwTickClient = GetMethod(gwNpcType!, "TickClient");
            Assert.True(CallsMethod(gwTickClient, "GuessWhoNpcController", "IsNearCachedBenchClient"));
            Assert.NotNull(gwNpcType!.Methods.FirstOrDefault(m => m.Name == "CollectServerAmbientPois" && m.HasBody));

            // 6. Parabolic hop arc constants present on GuessWhoNpcController
            FieldDefinition? hopDur = gwNpcType.Fields.FirstOrDefault(f => f.Name == "HopArcDurationSec" && f.HasConstant);
            FieldDefinition? hopPeak = gwNpcType.Fields.FirstOrDefault(f => f.Name == "HopArcPeakHeightMeters" && f.HasConstant);
            Assert.NotNull(hopDur);
            Assert.NotNull(hopPeak);
            Assert.InRange(Convert.ToSingle(hopDur!.Constant), 0.30f, 0.65f);
            Assert.InRange(Convert.ToSingle(hopPeak!.Constant), 0.20f, 0.55f);

            // 7. Quiet body-swap parity: server never broadcasts smoke puff VFX; client plays local-only shimmer
            MethodDefinition bodySwapServer = GetMethod(msmType!, "HandleGuessWhoBodySwapServer");
            Assert.False(
                CallsMethod(bodySwapServer, "MatchStateMachine", "BroadcastSmokePuffVfxServer"),
                "Guess Who Body-Swap MUST remain quiet (never broadcast smoke puff VFX on server).");
            bool playsLocalShimmer = msmType!.Methods
                .Where(m => m.HasBody)
                .Any(m => CallsMethod(m, "DisguiseVisualController", "PlayLocalGuessWhoSwapShimmer"));
            Assert.True(playsLocalShimmer, "Guess Who Body-Swap client must play quiet local-only PlayLocalGuessWhoSwapShimmer.");
        }

        [Fact]
        public void CecilAudit_SmartHunterMezzanineNonXrayAndPropHiderWiring()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? botCtrlType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.PropHuntBotController");
            Assert.NotNull(botCtrlType);

            var calledNav = new HashSet<string>(
                botCtrlType!.Methods
                    .Where(m => m.HasBody)
                    .SelectMany(m => m.Body.Instructions)
                    .Select(i => i.Operand as MethodReference)
                    .Where(mr => mr != null && mr.DeclaringType?.Name == "GroundedBotNavMath")
                    .Select(mr => mr!.Name),
                StringComparer.Ordinal);

            Assert.Contains("CanHunterDetectPropHiderNonXray", calledNav);
            Assert.Contains("CanHunterMeleeTargetAtElevation", calledNav);
            Assert.Contains("ResolveGreatHallMezzanineNavGoal", calledNav);
            Assert.Contains("ClampInsideGreatHallInterior", calledNav);

            Assert.True(CallsMethod(GetMethod(botCtrlType, "TickBotsServer"), "PropHuntBotController", "TryPickNearbyRealArenaPropForInspection"));
            Assert.NotNull(botCtrlType.Methods.FirstOrDefault(m => m.Name == "TriggerRouletteMorphForHiderBotsServer" && m.HasBody));
            Assert.True(CallsMethod(GetMethod(botCtrlType, "CreateClientHiderBotVisual"), "PropHuntBotController", "AttachBotPropHoverCollider"));
            Assert.True(CallsMethod(GetMethod(botCtrlType, "ClearAll"), "PropHuntBotController", "SetActiveArenaGadgetsServer"));
        }

        [Fact]
        public void CecilAudit_SubmodeBotParity_RouletteMorphAndInfectedBotFlipWiredInMatchStateMachine()
        {
            using var modAssembly = LoadModAssembly();
            TypeDefinition? msmType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(msmType);

            // PropRoulette morphs AI Hider Bots alongside humans
            MethodDefinition tickServer = GetMethod(msmType!, "TickServer");
            Assert.True(
                CallsMethod(tickServer, "PropHuntBotController", "TriggerRouletteMorphForHiderBotsServer"),
                "MatchStateMachine.TickServer must invoke PropHuntBotController.TriggerRouletteMorphForHiderBotsServer during PropRoulette.");

            // Both human-vs-bot and bot-vs-bot eliminations wire Infected team-flip + TagSwap swap helpers
            MethodDefinition hitBotServer = GetMethod(msmType!, "HandleHitHiderBotServer");
            MethodDefinition botHitBotServer = GetMethod(msmType!, "HandleBotMeleeHitHiderBotServer");

            Assert.True(CallsMethod(hitBotServer, "MatchSessionEngine", "TryTagSwapSeekerOntoBotHider"));
            Assert.True(CallsMethod(hitBotServer, "PropHuntBotController", "SpawnReplacementSeekerBotServer"));
            Assert.Contains("infected AI Hider", string.Join(" ", CollectStringLiterals(hitBotServer)), StringComparison.OrdinalIgnoreCase);

            Assert.True(CallsMethod(botHitBotServer, "PropHuntBotController", "ConvertSeekerBotToHiderBotServer"));
            Assert.True(CallsMethod(botHitBotServer, "PropHuntBotController", "SpawnReplacementSeekerBotServer"));
            Assert.Contains("infected AI Hider", string.Join(" ", CollectStringLiterals(botHitBotServer)), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void CecilAudit_AllMandatoryM3Guardrails_CatalogCountsKeybindsHoverablesAndForbiddenApis()
        {
            // 1. Exact PropCatalog counts preserved
            Assert.Equal(45, PropCatalog.DefaultProps.Count);
            Assert.Equal(14, PropCatalog.NaturalOpenWorldProps.Count);

            using var modAssembly = LoadModAssembly();

            // 2. Exact 12 ConfigEntry<KeyCode> properties in PropHuntConfig
            TypeDefinition? cfgType = modAssembly.MainModule.GetType("ValheimPropHunt.Config.PropHuntConfig");
            Assert.NotNull(cfgType);
            int keyCodeCount = cfgType!.Properties.Count(p =>
                p.PropertyType is GenericInstanceType git &&
                git.ElementType.Name == "ConfigEntry`1" &&
                git.GenericArguments.Count == 1 &&
                git.GenericArguments[0].Name == "KeyCode");
            Assert.Equal(12, keyCodeCount);

            var allTypes = CollectAllTypes(modAssembly.MainModule).ToList();

            // 3. Every Hoverable implements all 3 Valheim 1.0 methods & localizes any $KEY_Use
            var hoverableTypes = allTypes.Where(t =>
                t.Interfaces.Any(i => string.Equals(i.InterfaceType.Name, "Hoverable", StringComparison.Ordinal))).ToList();
            Assert.NotEmpty(hoverableTypes);
            foreach (TypeDefinition ht in hoverableTypes)
            {
                Assert.Contains(ht.Methods, m => m.Name == "GetHoverText");
                Assert.Contains(ht.Methods, m => m.Name == "GetHoverName");
                Assert.Contains(ht.Methods, m => m.Name == "GetHoverOffset");

                MethodDefinition getHoverText = GetMethod(ht, "GetHoverText");
                bool mentionsKeyUse = CollectStringLiterals(getHoverText).Any(s => s.Contains("$KEY_Use", StringComparison.Ordinal));
                if (mentionsKeyUse)
                {
                    bool localizes = CallsMethod(getHoverText, "Localization", "Localize") ||
                                     CallsMethod(getHoverText, "SkyArenaManager", "LocalizeHoverText");
                    Assert.True(localizes, $"{ht.FullName}.GetHoverText references $KEY_Use without Localization.Localize.");
                }
            }

            // 4. ZERO GameObject.CreatePrimitive, ZERO Time.timeScale, ZERO ZNet.IsDedicated(),
            //    ZERO Renderer.material / Renderer.materials in Update/LateUpdate
            var violations = new List<string>();
            foreach (TypeDefinition type in allTypes)
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    bool isPerFrameLoop = string.Equals(method.Name, "Update", StringComparison.Ordinal) ||
                                          string.Equals(method.Name, "LateUpdate", StringComparison.Ordinal);

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is not MethodReference mr)
                        {
                            continue;
                        }

                        string decl = mr.DeclaringType?.FullName ?? string.Empty;
                        if (decl == "UnityEngine.GameObject" && mr.Name == "CreatePrimitive")
                        {
                            violations.Add($"{type.FullName}.{method.Name}: GameObject.CreatePrimitive");
                        }
                        else if (decl == "UnityEngine.Time" && (mr.Name == "set_timeScale" || mr.Name == "get_timeScale"))
                        {
                            violations.Add($"{type.FullName}.{method.Name}: Time.timeScale");
                        }
                        else if (mr.DeclaringType?.Name == "ZNet" && mr.Name == "IsDedicated")
                        {
                            violations.Add($"{type.FullName}.{method.Name}: ZNet.IsDedicated()");
                        }
                        else if (isPerFrameLoop &&
                                 (decl == "UnityEngine.Renderer" || decl == "UnityEngine.MeshRenderer" || decl == "UnityEngine.SkinnedMeshRenderer") &&
                                 (mr.Name == "get_material" || mr.Name == "set_material" || mr.Name == "get_materials" || mr.Name == "set_materials"))
                        {
                            violations.Add($"{type.FullName}.{method.Name}: Renderer.material(s) in {method.Name}");
                        }
                    }
                }
            }

            Assert.True(violations.Count == 0, "Mandatory M3 guardrails violated:\n" + string.Join("\n", violations));
        }

        // ==================================================================
        // Deterministic Simulation & Cecil Helpers
        // ==================================================================

        private static (float X, float Y, float Z) PickGreatHallWaypoint(Random rng, bool allowMezzanine)
        {
            if (allowMezzanine && rng.NextDouble() < 0.28)
            {
                return GreatHallMezzanineWaypoints[rng.Next(0, GreatHallMezzanineWaypoints.Length)];
            }

            var ground = GreatHallGroundWaypoints[rng.Next(0, GreatHallGroundWaypoints.Length)];
            return (ground.X, 0f, ground.Z);
        }

        private static (float X, float Z) PickGreatHallWallTuckWaypoint(Random rng)
        {
            var outerCandidates = GreatHallGroundWaypoints
                .Where(p => MathF.Abs(p.X) >= 10.0f || MathF.Abs(p.Z) >= 5.0f)
                .ToArray();
            return outerCandidates[rng.Next(0, outerCandidates.Length)];
        }

        private static List<GuessWhoVec3> BuildGreatHallGuessWhoWaypoints()
        {
            var list = new List<GuessWhoVec3>(GreatHallGroundWaypoints.Length);
            for (int i = 0; i < GreatHallGroundWaypoints.Length; i++)
            {
                list.Add(new GuessWhoVec3(GreatHallGroundWaypoints[i].X, 0f, GreatHallGroundWaypoints[i].Z));
            }
            return list;
        }

        private static float SampleGreatHallWalkableFloorY(float x, float z, float currentY)
        {
            // Stair ramps (West-North, West-South, East-North)
            bool inWestStairX = MathF.Abs(x + 10.0f) <= 1.6f;
            bool inEastStairX = MathF.Abs(x - 10.0f) <= 1.6f;

            if ((inWestStairX || inEastStairX) && z >= 1.2f && z <= 7.6f)
            {
                float t = Math.Clamp((z - 1.2f) / (7.6f - 1.2f), 0f, 1f);
                return t * 3.0f;
            }

            if (inWestStairX && z <= -1.2f && z >= -7.6f)
            {
                float t = Math.Clamp((-1.2f - z) / (7.6f - 1.2f), 0f, 1f);
                return t * 3.0f;
            }

            // North & South 2nd-story mezzanine slabs at Y=3.0m
            bool underMezzSlab = MathF.Abs(x) <= 11.2f && (z >= 7.2f || z <= -7.2f);
            if (underMezzSlab && currentY >= 1.65f)
            {
                return 3.0f;
            }

            return 0f;
        }

        private static float SampleCoastalTerrainY(float x, float z, float arenaRadius)
        {
            // Gentle rolling terrain (31.5..33.0m) sloping down into coastal water (<29.8m) on far -Z shore
            float shoreRatio = z / MathF.Max(1f, arenaRadius);
            if (shoreRatio < -0.55f)
            {
                return 28.6f + (shoreRatio + 0.85f) * 4.0f;
            }

            return 31.8f + MathF.Sin(x * 0.15f) * 0.5f + MathF.Cos(z * 0.15f) * 0.4f;
        }

        private static bool IsInsideAnyRect(float x, float z, Rect2D[] rects)
        {
            for (int i = 0; i < rects.Length; i++)
            {
                if (rects[i].Contains(x, z))
                {
                    return true;
                }
            }
            return false;
        }

        private static void CastGreatHallWhiskers(
            float x, float z, float dirX, float dirZ, bool checkObstacles,
            out bool fwdBlocked, out float fwdClear,
            out bool leftBlocked, out float leftClear,
            out bool rightBlocked, out float rightClear)
        {
            GroundedBotNavMath.NormalizeHorizontal(dirX, dirZ, out float fx, out float fz);
            GroundedBotNavMath.RotateHorizontal(fx, fz, -GroundedBotNavMath.WhiskerAngleDegrees, out float lx, out float lz);
            GroundedBotNavMath.RotateHorizontal(fx, fz, GroundedBotNavMath.WhiskerAngleDegrees, out float rx, out float rz);

            ProbeGreatHallRay(x, z, fx, fz, checkObstacles, out fwdBlocked, out fwdClear);
            ProbeGreatHallRay(x, z, lx, lz, checkObstacles, out leftBlocked, out leftClear);
            ProbeGreatHallRay(x, z, rx, rz, checkObstacles, out rightBlocked, out rightClear);
        }

        private static void ProbeGreatHallRay(
            float x, float z, float dx, float dz, bool checkObstacles,
            out bool blocked, out float clearDist)
        {
            float range = GroundedBotNavMath.WhiskerForwardRangeMeters;
            const int samples = 6;
            for (int s = 1; s <= samples; s++)
            {
                float d = range * (s / (float)samples);
                float px = x + dx * d;
                float pz = z + dz * d;
                bool outOfWall = MathF.Abs(px) > GroundedBotNavMath.GreatHallHiderHalfX ||
                                 MathF.Abs(pz) > GroundedBotNavMath.GreatHallHiderHalfZ;
                if (outOfWall || (checkObstacles && IsInsideAnyRect(px, pz, GreatHallObstacles)))
                {
                    blocked = true;
                    clearDist = range * ((s - 1) / (float)samples);
                    return;
                }
            }

            blocked = false;
            clearDist = range;
        }

        private static void CastRectArrayWhiskers(
            float x, float z, float dirX, float dirZ, Rect2D[] rects, float maxRadial,
            out bool fwdBlocked, out float fwdClear,
            out bool leftBlocked, out float leftClear,
            out bool rightBlocked, out float rightClear)
        {
            GroundedBotNavMath.NormalizeHorizontal(dirX, dirZ, out float fx, out float fz);
            GroundedBotNavMath.RotateHorizontal(fx, fz, -GroundedBotNavMath.WhiskerAngleDegrees, out float lx, out float lz);
            GroundedBotNavMath.RotateHorizontal(fx, fz, GroundedBotNavMath.WhiskerAngleDegrees, out float rx, out float rz);

            ProbeRadialRay(x, z, fx, fz, rects, maxRadial, out fwdBlocked, out fwdClear);
            ProbeRadialRay(x, z, lx, lz, rects, maxRadial, out leftBlocked, out leftClear);
            ProbeRadialRay(x, z, rx, rz, rects, maxRadial, out rightBlocked, out rightClear);
        }

        private static void ProbeRadialRay(
            float x, float z, float dx, float dz, Rect2D[] rects, float maxRadial,
            out bool blocked, out float clearDist)
        {
            float range = GroundedBotNavMath.WhiskerForwardRangeMeters;
            const int samples = 6;
            for (int s = 1; s <= samples; s++)
            {
                float d = range * (s / (float)samples);
                float px = x + dx * d;
                float pz = z + dz * d;
                if (px * px + pz * pz > maxRadial * maxRadial || IsInsideAnyRect(px, pz, rects))
                {
                    blocked = true;
                    clearDist = range * ((s - 1) / (float)samples);
                    return;
                }
            }

            blocked = false;
            clearDist = range;
        }

        private static List<MatchParticipant> MakePlayers(int count)
        {
            var list = new List<MatchParticipant>(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(new MatchParticipant
                {
                    PeerUid = i == 0 ? 0L : 2000L + i,
                    PlayerId = 300L + i,
                    PlayerName = $"Einherjar{i + 1}",
                    Alive = true
                });
            }
            return list;
        }

        private static MethodDefinition GetMethod(TypeDefinition type, string name)
        {
            MethodDefinition? method = type.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, name, StringComparison.Ordinal) && m.HasBody);
            Assert.NotNull(method);
            return method!;
        }

        private static bool CallsMethod(MethodDefinition method, string declaringTypeName, string methodName)
        {
            if (!method.HasBody) return false;
            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.Operand is MethodReference mr &&
                    string.Equals(mr.DeclaringType?.Name, declaringTypeName, StringComparison.Ordinal) &&
                    string.Equals(mr.Name, methodName, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<string> CollectStringLiterals(MethodDefinition method)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (!method.HasBody) return set;
            foreach (Instruction instr in method.Body.Instructions)
            {
                if (instr.OpCode == OpCodes.Ldstr && instr.Operand is string s)
                {
                    set.Add(s);
                }
            }
            return set;
        }

        private static IEnumerable<TypeDefinition> CollectAllTypes(ModuleDefinition module)
        {
            foreach (TypeDefinition type in module.Types)
            {
                yield return type;
                foreach (TypeDefinition nested in CollectNestedTypes(type))
                {
                    yield return nested;
                }
            }
        }

        private static IEnumerable<TypeDefinition> CollectNestedTypes(TypeDefinition parent)
        {
            foreach (TypeDefinition nested in parent.NestedTypes)
            {
                yield return nested;
                foreach (TypeDefinition deeper in CollectNestedTypes(nested))
                {
                    yield return deeper;
                }
            }
        }

        private static AssemblyDefinition LoadModAssembly()
        {
            string repoRoot = FindRepoRoot();
            string releaseDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Release", "net48", "ValheimPropHunt.dll");
            string debugDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Debug", "net48", "ValheimPropHunt.dll");

            bool runningDebug = AppContext.BaseDirectory.Contains(
                $"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase);

            string? modPath = runningDebug
                ? (File.Exists(debugDll) ? debugDll : File.Exists(releaseDll) ? releaseDll : null)
                : (File.Exists(releaseDll) ? releaseDll : File.Exists(debugDll) ? debugDll : null);

            Assert.True(
                modPath != null && File.Exists(modPath),
                $"Built ValheimPropHunt.dll not found at '{releaseDll}' or '{debugDll}'. Run dotnet build first.");

            return AssemblyDefinition.ReadAssembly(modPath!, new ReaderParameters { ReadSymbols = false });
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln.");
        }

        private static string GetArenaBlueprintPath(string fileName)
        {
            return Path.Combine(FindRepoRoot(), "src", "ValheimPropHunt", "Arena", "DefaultArenas", fileName);
        }
    }
}
