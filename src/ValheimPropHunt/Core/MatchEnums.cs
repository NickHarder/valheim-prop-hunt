using System;
using System.Collections.Generic;

namespace ValheimPropHunt.Core
{
    public enum PropHuntPhase
    {
        Lobby = 0,
        PreHide = 1,
        ActiveHunt = 2,
        RoundEnd = 3,
        Reset = 4
    }

    public enum PlayerRole
    {
        None = 0,
        Hider = 1,
        Seeker = 2,
        Spectator = 3
    }

    public enum PropSizeTier
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum WinningTeam
    {
        Draw = 0,
        Hiders = 1,
        Seekers = 2
    }

    public enum MatchMode
    {
        Standard = 0,
        PracticeHider = 1,
        PracticeSeeker = 2,
        Infected = 3,
        PropRoulette = 4,
        Doppelganger = 5,
        TagSwap = 6,
        FreezeTag = 7,
        HunterRevenge = 8,
        StormRoyale = 9,
        WispHunt = 10,
        GuessWho = 11
    }

    public static class MatchModeExtensions
    {
        public static bool IsPractice(this MatchMode mode)
        {
            return mode == MatchMode.PracticeHider || mode == MatchMode.PracticeSeeker;
        }

        public static bool IsCompetitive(this MatchMode mode)
        {
            return !mode.IsPractice();
        }

        public static bool ShouldBlockPropSampling(this MatchMode mode, PropHuntPhase phase)
        {
            if (mode == MatchMode.GuessWho)
            {
                return true;
            }

            return mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt;
        }

        public static bool SupportsPropSampling(this MatchMode mode)
        {
            return mode != MatchMode.GuessWho;
        }

        public static bool UsesVillagerDisguise(this MatchMode mode)
        {
            return mode == MatchMode.GuessWho;
        }

        public static bool SupportsHiderBots(this MatchMode mode)
        {
            return mode.IsCompetitive();
        }

        public static bool SupportsFreezeRescue(this MatchMode mode)
        {
            return mode == MatchMode.FreezeTag;
        }

        public static bool IsTagSwapMode(this MatchMode mode)
        {
            return mode == MatchMode.TagSwap;
        }

        public static bool UsesWisplightShroud(this MatchMode mode)
        {
            return mode == MatchMode.WispHunt;
        }

        public static string[] GetPartyHubSubModes()
        {
            return new[]
            {
                "Standard",
                "GuessWho",
                "Infected",
                "PropRoulette",
                "Doppelganger",
                "TagSwap",
                "FreezeTag",
                "HunterRevenge",
                "StormRoyale",
                "WispHunt"
            };
        }

        public static string ToDisplayName(this MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.Standard:
                    return "Standard";
                case MatchMode.PracticeHider:
                    return "Hider Practice";
                case MatchMode.PracticeSeeker:
                    return "Seeker Practice";
                case MatchMode.Infected:
                    return "Infected";
                case MatchMode.PropRoulette:
                    return "Prop Roulette";
                case MatchMode.Doppelganger:
                    return "Doppelganger";
                case MatchMode.TagSwap:
                    return "Tag Swap";
                case MatchMode.FreezeTag:
                    return "Freeze Tag";
                case MatchMode.HunterRevenge:
                    return "Hunter Revenge";
                case MatchMode.StormRoyale:
                    return "Odin's Storm";
                case MatchMode.WispHunt:
                    return "Wisplight Hunt";
                case MatchMode.GuessWho:
                    return "Guess Who";
                default:
                    return mode.ToString();
            }
        }
    }

    public enum ClutchAbilityType
    {
        DecoyDrop = 1,
        SmokePuff = 2
    }

    public enum SeekerLoadoutClass
    {
        ScoutBlade = 0,
        WardenSword = 1,
        BreakerMace = 2,
        SweeperPolearm = 3
    }

    public enum SeekerUtilityType
    {
        FrostTagBow = 0,
        HarpoonTether = 1
    }

    public enum SeekerLoadoutMode
    {
        MatchKitSelector = 0,
        SurvivalGearNormalized = 1
    }

    public enum ArenaWeatherPreset
    {
        ClearNoon = 0,
        GoldenSunset = 1,
        MidnightTorchlight = 2,
        MistyFog = 3,
        Thunderstorm = 4,
        Blizzard = 5
    }

    public enum PropTierFilter
    {
        All = 0,
        SmallOnly = 1,
        MediumOnly = 2,
        LargeOnly = 3,
        SmallAndMedium = 4,
        MediumAndLarge = 5
    }

    public enum RulePreset
    {
        Custom = 0,
        Classic = 1,
        PartyChaos = 2,
        Hardcore = 3,
        NightHunt = 4,
        TinyTerror = 5
    }

    /// <summary>
    /// Pure-C# grounded bot &amp; villager navigation 3.0 math (zero UnityEngine dependency
    /// so xUnit tests can verify dual-layer ground/stair snapping, 3-ray whisker obstacle
    /// avoidance, stuck-unwedge rotation, and coastal/pond water recovery directly).
    /// </summary>
    public static class GroundedBotNavMath
    {
        public const float MaxStepUpMeters = 1.4f;
        public const float OverheadRejectHeightMeters = 1.8f;
        public const float DefaultVerticalSnapRate = 8.0f;
        public const float WhiskerForwardRangeMeters = 1.5f;
        public const float WhiskerAngleDegrees = 35.0f;
        public const float AllBlockedTurnDegrees = 105.0f;
        public const float AllBlockedImmediateEscapeDistMeters = 0.48f;
        public const float StuckWindowSeconds = 1.1f;
        public const float StuckMinDisplacementMeters = 0.35f;
        public const float UnwedgeDurationSeconds = 0.85f;
        public const float WaterSubmergeThresholdY = 29.8f;
        public const float SwimSurfaceClampY = 29.6f;

        public const float ClosePropInspectionRangeMeters = 2.1f;
        public const float SameFloorVerticalToleranceMeters = 2.4f;
        public const float TauntVerticalToleranceMeters = 3.8f;
        public const float MeleeVerticalToleranceMeters = 2.8f;
        public const float WitnessedMotionMemorySeconds = 5.0f;
        public const float WitnessedMorphMemorySeconds = 4.0f;
        public const float WitnessedTauntMemorySeconds = 8.0f;
        public const float WitnessedTauntRadiusMeters = 4.5f;

        public const float GreatHallHiderHalfX = 13.5f;
        public const float GreatHallHiderHalfZ = 9.2f;
        public const float GreatHallGroundCeilingThresholdY = 1.8f;
        public const float GreatHallMezzanineThresholdY = 2.2f;

        /// <summary>
        /// Non-X-ray AI Hunter detection rule for prop Hiders:
        /// rejects targets without clear line-of-sight, restricts close 2.1m physical inspection
        /// strictly to same-floor vertical proximity (&lt;= 2.4m), and detects disguised props at
        /// range only via witnessed movement, witnessed morph, undisguised form, or recent nearby
        /// same-floor taunt noise.
        /// </summary>
        public static bool CanHunterDetectPropHiderNonXray(
            float horizontalDistSq,
            float verticalDeltaAbs,
            bool hasClearLineOfSight,
            bool isDisguised,
            float secondsSinceLastMove,
            float secondsSinceLastMorph,
            bool hasRecentNearbySameFloorTaunt)
        {
            if (!hasClearLineOfSight ||
                !IsFinite(horizontalDistSq) ||
                horizontalDistSq < 0f ||
                !IsFinite(verticalDeltaAbs) ||
                verticalDeltaAbs < 0f)
            {
                return false;
            }

            if (horizontalDistSq <= ClosePropInspectionRangeMeters * ClosePropInspectionRangeMeters &&
                verticalDeltaAbs <= SameFloorVerticalToleranceMeters)
            {
                return true;
            }

            if (!isDisguised)
            {
                return true;
            }

            if (IsFinite(secondsSinceLastMove) &&
                secondsSinceLastMove >= 0f &&
                secondsSinceLastMove <= WitnessedMotionMemorySeconds)
            {
                return true;
            }

            if (IsFinite(secondsSinceLastMorph) &&
                secondsSinceLastMorph >= 0f &&
                secondsSinceLastMorph <= WitnessedMorphMemorySeconds)
            {
                return true;
            }

            return hasRecentNearbySameFloorTaunt;
        }

        /// <summary>
        /// Prevents AI Hunters from swinging blindly through floors/ceilings (e.g., ground floor
        /// hitting mezzanine targets or decoys at Y=+3.0m) by enforcing both planar melee reach
        /// and vertical elevation tolerance (&lt;= 2.8m).
        /// </summary>
        public static bool CanHunterMeleeTargetAtElevation(
            float horizontalDistSq,
            float verticalDeltaAbs,
            float meleeRangeMeters = 2.6f)
        {
            if (!IsFinite(horizontalDistSq) ||
                !IsFinite(verticalDeltaAbs) ||
                !IsFinite(meleeRangeMeters) ||
                horizontalDistSq < 0f ||
                verticalDeltaAbs < 0f ||
                meleeRangeMeters <= 0f)
            {
                return false;
            }

            const float boundaryEpsilon = 1e-4f;
            return horizontalDistSq <= meleeRangeMeters * meleeRangeMeters + boundaryEpsilon &&
                   verticalDeltaAbs <= MeleeVerticalToleranceMeters + boundaryEpsilon;
        }

        private readonly struct NavRect2D
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public NavRect2D(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool Contains(float x, float z)
            {
                return x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
            }
        }

        private readonly struct NavNode2D
        {
            public readonly float X;
            public readonly float Z;

            public NavNode2D(float x, float z)
            {
                X = x;
                Z = z;
            }
        }

        // Exact VikingGreatHall ground-floor solid footprints (central hearth aisle, 6 feast tables, 4 side tables).
        private static readonly NavRect2D[] GreatHallObstacleRects =
        {
            new NavRect2D(-6.5f,  8.0f, -2.4f,  2.4f),
            new NavRect2D(-9.25f, -4.75f, -4.95f, -2.65f),
            new NavRect2D(-2.25f,  2.25f, -4.95f, -2.65f),
            new NavRect2D( 4.75f,  9.25f, -4.95f, -2.65f),
            new NavRect2D(-9.25f, -4.75f,  2.65f,  4.95f),
            new NavRect2D(-2.25f,  2.25f,  2.65f,  4.95f),
            new NavRect2D( 4.75f,  9.25f,  2.65f,  4.95f),
            new NavRect2D(-5.25f, -1.75f,  5.45f,  7.75f),
            new NavRect2D( 1.75f,  5.25f,  5.45f,  7.75f),
            new NavRect2D(-5.25f, -1.75f, -7.75f, -5.45f),
            new NavRect2D( 1.75f,  5.25f, -7.75f, -5.45f)
        };

        // Upper/mid stair ramp footprints avoided during ground-to-ground travel so bots do not accidentally
        // step partway up a staircase and trigger mezzanine descent oscillation.
        private static readonly NavRect2D[] GreatHallStairAvoidRects =
        {
            new NavRect2D(-11.6f, -8.4f,  2.0f,  7.6f),
            new NavRect2D(-11.6f, -8.4f, -7.6f, -2.0f),
            new NavRect2D(  8.4f, 11.6f,  2.0f,  7.6f)
        };

        // 29 unobstructed VikingGreatHall ground-floor corridor junctions (strictly clear of hearth, tables & stairs).
        private static readonly NavNode2D[] GreatHallCorridorNodes =
        {
            // West outer spine (X = -12.4)
            new NavNode2D(-12.4f,  8.15f), // 0
            new NavNode2D(-12.4f,  5.20f), // 1
            new NavNode2D(-12.4f,  0.00f), // 2
            new NavNode2D(-12.4f, -5.20f), // 3
            new NavNode2D(-12.4f, -8.15f), // 4
            // East outer spine (X = +12.4)
            new NavNode2D( 12.4f,  8.15f), // 5
            new NavNode2D( 12.4f,  5.20f), // 6
            new NavNode2D( 12.4f,  0.00f), // 7
            new NavNode2D( 12.4f, -5.20f), // 8
            new NavNode2D( 12.4f, -8.15f), // 9
            // North main banquet aisle (Z = +5.20)
            new NavNode2D( -6.4f,  5.20f), // 10
            new NavNode2D( -3.5f,  5.20f), // 11
            new NavNode2D(  0.0f,  5.20f), // 12
            new NavNode2D(  3.5f,  5.20f), // 13
            new NavNode2D(  6.4f,  5.20f), // 14
            // South main banquet aisle (Z = -5.20)
            new NavNode2D( -6.4f, -5.20f), // 15
            new NavNode2D( -3.5f, -5.20f), // 16
            new NavNode2D(  0.0f, -5.20f), // 17
            new NavNode2D(  3.5f, -5.20f), // 18
            new NavNode2D(  6.4f, -5.20f), // 19
            // North & South outer stone ambulatories (Z = +/-8.15)
            new NavNode2D( -6.4f,  8.15f), // 20
            new NavNode2D(  0.0f,  8.15f), // 21
            new NavNode2D(  6.4f,  8.15f), // 22
            new NavNode2D( -6.4f, -8.15f), // 23
            new NavNode2D(  0.0f, -8.15f), // 24
            new NavNode2D(  6.4f, -8.15f), // 25
            // West & East nave stair-entry approaches + South-East open lane
            new NavNode2D(-10.0f,  0.00f), // 26
            new NavNode2D( 10.0f,  0.00f), // 27
            new NavNode2D( 10.4f, -5.20f)  // 28
        };

        private static readonly float[,] GreatHallCorridorDist;
        private static readonly sbyte[,] GreatHallCorridorNext;

        static GroundedBotNavMath()
        {
            int n = GreatHallCorridorNodes.Length;
            GreatHallCorridorDist = new float[n, n];
            GreatHallCorridorNext = new sbyte[n, n];

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    GreatHallCorridorDist[i, j] = i == j ? 0f : 1e9f;
                    GreatHallCorridorNext[i, j] = i == j ? (sbyte)i : (sbyte)-1;
                }
            }

            int[,] edges =
            {
                // West & East outer spines
                { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 4 },
                { 5, 6 }, { 6, 7 }, { 7, 8 }, { 8, 9 },
                // North & South main aisles
                { 10, 11 }, { 11, 12 }, { 12, 13 }, { 13, 14 },
                { 15, 16 }, { 16, 17 }, { 17, 18 }, { 18, 19 }, { 19, 28 }, { 28, 8 },
                // North & South outer aisles (clear of staircase landings)
                { 0, 20 }, { 20, 21 }, { 21, 22 }, { 22, 5 },
                { 4, 23 }, { 23, 24 }, { 24, 25 }, { 25, 9 },
                // North & South cross-aisle connectors
                { 10, 20 }, { 12, 21 }, { 14, 22 },
                { 15, 23 }, { 17, 24 }, { 19, 25 },
                // Nave stair-entry & SE connectors
                { 2, 26 }, { 7, 27 }, { 27, 28 }
            };

            int edgeCount = edges.GetLength(0);
            for (int e = 0; e < edgeCount; e++)
            {
                int a = edges[e, 0];
                int b = edges[e, 1];
                float dx = GreatHallCorridorNodes[a].X - GreatHallCorridorNodes[b].X;
                float dz = GreatHallCorridorNodes[a].Z - GreatHallCorridorNodes[b].Z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                GreatHallCorridorDist[a, b] = d;
                GreatHallCorridorDist[b, a] = d;
                GreatHallCorridorNext[a, b] = (sbyte)b;
                GreatHallCorridorNext[b, a] = (sbyte)a;
            }

            for (int k = 0; k < n; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    float dik = GreatHallCorridorDist[i, k];
                    if (dik >= 1e8f)
                    {
                        continue;
                    }

                    for (int j = 0; j < n; j++)
                    {
                        float nd = dik + GreatHallCorridorDist[k, j];
                        if (nd < GreatHallCorridorDist[i, j])
                        {
                            GreatHallCorridorDist[i, j] = nd;
                            GreatHallCorridorNext[i, j] = GreatHallCorridorNext[i, k];
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Zero-allocation ground-floor corridor router for VikingGreatHall. Passes straight when
        /// line-of-sight is clear; otherwise routes cleanly around the central hearth, feast tables,
        /// side tables, and stair footprints along open Great Hall aisles.
        /// </summary>
        public static bool ResolveGreatHallGroundCorridorGoal(
            float botLocalX,
            float botLocalZ,
            float goalLocalX,
            float goalLocalZ,
            out float navLocalX,
            out float navLocalZ)
        {
            float bx = IsFinite(botLocalX) ? botLocalX : 0f;
            float bz = IsFinite(botLocalZ) ? botLocalZ : 0f;
            float gx = IsFinite(goalLocalX) ? goalLocalX : 0f;
            float gz = IsFinite(goalLocalZ) ? goalLocalZ : 0f;

            bool avoidStairs = !IsInsideGreatHallStairAvoid(bx, bz) && !IsInsideGreatHallStairAvoid(gx, gz);
            if (IsGreatHallSegmentClear(bx, bz, gx, gz, avoidStairs, 0.12f))
            {
                navLocalX = gx;
                navLocalZ = gz;
                return false;
            }

            int n = GreatHallCorridorNodes.Length;
            uint startMask = CollectVisibleGreatHallNodes(bx, bz, avoidStairs);
            uint endMask = CollectVisibleGreatHallNodes(gx, gz, avoidStairs);

            if (startMask == 0u && avoidStairs)
            {
                startMask = CollectVisibleGreatHallNodes(bx, bz, avoidStairs: false);
            }

            if (endMask == 0u && avoidStairs)
            {
                endMask = CollectVisibleGreatHallNodes(gx, gz, avoidStairs: false);
            }

            if (startMask == 0u)
            {
                startMask = 1u << FindNearestGreatHallCorridorNode(bx, bz);
            }

            if (endMask == 0u)
            {
                endMask = 1u << FindNearestGreatHallCorridorNode(gx, gz);
            }

            float bestCost = float.MaxValue;
            int bestStart = 0;
            int bestEnd = 0;

            for (int si = 0; si < n; si++)
            {
                if ((startMask & (1u << si)) == 0u)
                {
                    continue;
                }

                float sdx = GreatHallCorridorNodes[si].X - bx;
                float sdz = GreatHallCorridorNodes[si].Z - bz;
                float sd = (float)Math.Sqrt(sdx * sdx + sdz * sdz);

                for (int ei = 0; ei < n; ei++)
                {
                    if ((endMask & (1u << ei)) == 0u)
                    {
                        continue;
                    }

                    float edx = GreatHallCorridorNodes[ei].X - gx;
                    float edz = GreatHallCorridorNodes[ei].Z - gz;
                    float ed = (float)Math.Sqrt(edx * edx + edz * edz);
                    float cost = sd + GreatHallCorridorDist[si, ei] + ed;
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        bestStart = si;
                        bestEnd = ei;
                    }
                }
            }

            int targetNode = bestStart;
            int cur = bestStart;
            for (int hops = 0; hops < n && cur != bestEnd; hops++)
            {
                int nxt = GreatHallCorridorNext[cur, bestEnd];
                if (nxt < 0)
                {
                    break;
                }

                float cdx = GreatHallCorridorNodes[cur].X - bx;
                float cdz = GreatHallCorridorNodes[cur].Z - bz;
                bool closeToCur = (cdx * cdx + cdz * cdz) <= 0.45f * 0.45f;
                if (closeToCur || IsGreatHallSegmentClear(
                        bx,
                        bz,
                        GreatHallCorridorNodes[nxt].X,
                        GreatHallCorridorNodes[nxt].Z,
                        avoidStairs,
                        0.14f))
                {
                    targetNode = nxt;
                    cur = nxt;
                }
                else
                {
                    break;
                }
            }

            if (targetNode == bestEnd)
            {
                float bdx = GreatHallCorridorNodes[bestEnd].X - bx;
                float bdz = GreatHallCorridorNodes[bestEnd].Z - bz;
                if (bdx * bdx + bdz * bdz <= 0.45f * 0.45f)
                {
                    navLocalX = gx;
                    navLocalZ = gz;
                    return false;
                }
            }

            navLocalX = GreatHallCorridorNodes[targetNode].X;
            navLocalZ = GreatHallCorridorNodes[targetNode].Z;
            return true;
        }

        private static bool IsInsideGreatHallStairAvoid(float x, float z)
        {
            for (int i = 0; i < GreatHallStairAvoidRects.Length; i++)
            {
                if (GreatHallStairAvoidRects[i].Contains(x, z))
                {
                    return true;
                }
            }

            return false;
        }

        private static uint CollectVisibleGreatHallNodes(float x, float z, bool avoidStairs)
        {
            uint mask = 0u;
            int n = GreatHallCorridorNodes.Length;
            for (int i = 0; i < n; i++)
            {
                if (IsGreatHallSegmentClear(x, z, GreatHallCorridorNodes[i].X, GreatHallCorridorNodes[i].Z, avoidStairs, 0.04f))
                {
                    mask |= 1u << i;
                }
            }

            return mask;
        }

        private static int FindNearestGreatHallCorridorNode(float x, float z)
        {
            int bestIdx = 0;
            float bestDistSq = float.MaxValue;
            int n = GreatHallCorridorNodes.Length;
            for (int i = 0; i < n; i++)
            {
                float dx = GreatHallCorridorNodes[i].X - x;
                float dz = GreatHallCorridorNodes[i].Z - z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        private static bool IsGreatHallSegmentClear(
            float x0,
            float z0,
            float x1,
            float z1,
            bool avoidStairs,
            float pad)
        {
            for (int i = 0; i < GreatHallObstacleRects.Length; i++)
            {
                if (SegmentIntersectsRect(x0, z0, x1, z1, GreatHallObstacleRects[i], pad))
                {
                    return false;
                }
            }

            if (avoidStairs)
            {
                for (int i = 0; i < GreatHallStairAvoidRects.Length; i++)
                {
                    if (SegmentIntersectsRect(x0, z0, x1, z1, GreatHallStairAvoidRects[i], pad))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool SegmentIntersectsRect(
            float x0,
            float z0,
            float x1,
            float z1,
            NavRect2D rect,
            float pad)
        {
            float minX = rect.MinX - pad;
            float maxX = rect.MaxX + pad;
            float minZ = rect.MinZ - pad;
            float maxZ = rect.MaxZ + pad;

            float dx = x1 - x0;
            float dz = z1 - z0;
            float tMin = 0f;
            float tMax = 1f;

            if (Math.Abs(dx) < 1e-6f)
            {
                if (x0 < minX || x0 > maxX)
                {
                    return false;
                }
            }
            else
            {
                float inv = 1f / dx;
                float t1 = (minX - x0) * inv;
                float t2 = (maxX - x0) * inv;
                if (t1 > t2)
                {
                    float tmp = t1;
                    t1 = t2;
                    t2 = tmp;
                }

                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax)
                {
                    return false;
                }
            }

            if (Math.Abs(dz) < 1e-6f)
            {
                if (z0 < minZ || z0 > maxZ)
                {
                    return false;
                }
            }
            else
            {
                float inv = 1f / dz;
                float t1 = (minZ - z0) * inv;
                float t2 = (maxZ - z0) * inv;
                if (t1 > t2)
                {
                    float tmp = t1;
                    t1 = t2;
                    t2 = tmp;
                }

                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Multi-story stair routing for VikingGreatHall (North &amp; South 2nd-story mezzanines at
        /// Y=3.0m, Z=+/-8..10m; three 3-step staircases at West-North X=-10 Z=+2..+6,
        /// West-South X=-10 Z=-2..-6, and East-North X=+10 Z=+2..+6). Routes cross-story goals
        /// cleanly up/down the matching staircase instead of walking blindly underneath a balcony.
        /// </summary>
        public static bool ResolveGreatHallMezzanineNavGoal(
            float botLocalX,
            float botLocalY,
            float botLocalZ,
            float goalLocalX,
            float goalLocalY,
            float goalLocalZ,
            out float navLocalX,
            out float navLocalY,
            out float navLocalZ)
        {
            float bx = IsFinite(botLocalX) ? botLocalX : 0f;
            float by = IsFinite(botLocalY) ? botLocalY : 0f;
            float bz = IsFinite(botLocalZ) ? botLocalZ : 0f;
            float gx = IsFinite(goalLocalX) ? goalLocalX : 0f;
            float gy = IsFinite(goalLocalY) ? goalLocalY : 0f;
            float gz = IsFinite(goalLocalZ) ? goalLocalZ : 0f;

            bool botAtMezzTop = by >= 2.75f;
            bool botAtGroundBottom = by <= 0.65f;
            bool goalOnMezzanine = gy >= GreatHallMezzanineThresholdY;
            bool goalOnGround = gy < GreatHallGroundCeilingThresholdY;
            bool oppositeMezzanineSide = botAtMezzTop && goalOnMezzanine && ((bz >= 0f) != (gz >= 0f));

            // Ground (or mid-climb) -> Mezzanine: approach nearest matching stair base, then climb
            // centered on the staircase all the way until safely on the upper landing (Y >= 2.75m).
            if (!botAtMezzTop && goalOnMezzanine)
            {
                bool northGoal = gz >= 0f;
                float stairX = northGoal
                    ? (Math.Abs(bx - 10.0f) < Math.Abs(bx + 10.0f) ? 10.0f : -10.0f)
                    : -10.0f;
                float entryZ = northGoal ? 1.2f : -1.2f;
                float landingZ = northGoal ? 8.6f : -8.6f;

                bool alignedX = Math.Abs(bx - stairX) <= 1.35f;
                // A ground-floor bot standing underneath the mezzanine (|bz| > 3.2m at Y < 0.75m)
                // cannot climb up through the overhead balcony; route it back to the stair base first.
                bool onStairRampOrEntry = northGoal
                    ? (bz >= 0.8f && (bz <= 3.2f || by >= 0.75f))
                    : (bz <= -0.8f && (bz >= -3.2f || by >= 0.75f));
                if (!alignedX || !onStairRampOrEntry)
                {
                    navLocalX = stairX;
                    navLocalY = 0.2f;
                    navLocalZ = entryZ;
                    return true;
                }

                navLocalX = stairX;
                navLocalY = 3.1f;
                navLocalZ = landingZ;
                return true;
            }

            // Mezzanine (or mid-descent) -> Ground (or opposite North/South mezzanine):
            // walk along upper balcony to stair landing, then descend stair centerline until Y <= 0.65m.
            if ((!botAtGroundBottom && goalOnGround) || oppositeMezzanineSide)
            {
                bool onNorthMezz = bz >= 0f;
                float stairX = onNorthMezz
                    ? (Math.Abs(bx - 10.0f) < Math.Abs(bx + 10.0f) ? 10.0f : -10.0f)
                    : -10.0f;
                float landingZ = onNorthMezz ? 8.2f : -8.2f;
                float entryZ = onNorthMezz ? 1.2f : -1.2f;

                bool alignedX = Math.Abs(bx - stairX) <= 1.5f;
                if (!alignedX && by >= GreatHallMezzanineThresholdY)
                {
                    navLocalX = stairX;
                    navLocalY = 3.1f;
                    navLocalZ = landingZ;
                    return true;
                }

                navLocalX = stairX;
                navLocalY = 0.2f;
                navLocalZ = entryZ;
                return true;
            }

            navLocalX = gx;
            navLocalY = gy;
            navLocalZ = gz;
            return false;
        }

        /// <summary>
        /// Clamps a VikingGreatHall local XZ coordinate strictly inside the hall's interior bounds
        /// (+/-13.5m X, +/-9.2m Z) so Hider or Hunter bots never drift out of bounds.
        /// </summary>
        public static void ClampInsideGreatHallInterior(
            float localX,
            float localZ,
            out float clampedX,
            out float clampedZ)
        {
            float sx = IsFinite(localX) ? localX : 0f;
            float sz = IsFinite(localZ) ? localZ : 0f;
            clampedX = sx < -GreatHallHiderHalfX ? -GreatHallHiderHalfX : (sx > GreatHallHiderHalfX ? GreatHallHiderHalfX : sx);
            clampedZ = sz < -GreatHallHiderHalfZ ? -GreatHallHiderHalfZ : (sz > GreatHallHiderHalfZ ? GreatHallHiderHalfZ : sz);
        }

        /// <summary>
        /// Combines downward structure/piece floor raycast hits (porch steps, WoodVillage1
        /// floorboards, stairs) with terrain height, taking the higher walkable surface
        /// within &lt;= <paramref name="maxStepUp"/> above <paramref name="currentY"/> while
        /// rejecting overhead roofs (&gt; <paramref name="overheadRejectDelta"/>) and smoothing
        /// vertical displacement at <paramref name="maxStepRate"/> m/s.
        /// </summary>
        public static float ComputeSmoothedVerticalSnap(
            float currentY,
            bool hasTerrainHeight,
            float terrainY,
            bool hasStructureHit,
            float structureHitY,
            float fallbackY,
            float dt,
            float maxStepRate = DefaultVerticalSnapRate,
            float maxStepUp = MaxStepUpMeters,
            float overheadRejectDelta = OverheadRejectHeightMeters)
        {
            float safeCurrentY = IsFinite(currentY)
                ? currentY
                : (IsFinite(fallbackY) ? fallbackY : 0f);
            float safeFallbackY = IsFinite(fallbackY) ? fallbackY : safeCurrentY;
            bool validTerrain = hasTerrainHeight && IsFinite(terrainY);
            float baseGroundY = validTerrain ? terrainY : safeFallbackY;

            float effectiveMaxStepUp = IsFinite(maxStepUp) && maxStepUp > 0f ? maxStepUp : MaxStepUpMeters;
            float effectiveOverhead = IsFinite(overheadRejectDelta) && overheadRejectDelta > 0f
                ? overheadRejectDelta
                : OverheadRejectHeightMeters;
            float maxWalkableY = safeCurrentY + Math.Min(effectiveMaxStepUp, effectiveOverhead);

            bool walkableStructure =
                hasStructureHit &&
                IsFinite(structureHitY) &&
                structureHitY <= safeCurrentY + effectiveOverhead &&
                structureHitY <= maxWalkableY;

            float targetY;
            if (walkableStructure)
            {
                targetY = validTerrain ? Math.Max(baseGroundY, structureHitY) : structureHitY;
            }
            else
            {
                targetY = baseGroundY;
            }

            if (!IsFinite(dt) || dt <= 0f)
            {
                return safeCurrentY;
            }

            if (!IsFinite(maxStepRate) || maxStepRate <= 0f)
            {
                return targetY;
            }

            float diff = targetY - safeCurrentY;
            float maxDelta = maxStepRate * dt;
            if (Math.Abs(diff) <= maxDelta)
            {
                return targetY;
            }

            return safeCurrentY + (diff > 0f ? maxDelta : -maxDelta);
        }

        /// <summary>
        /// 3-ray horizontal whisker obstacle avoidance (forward 1.5m and +/-35 deg left/right).
        /// Passes straight when forward is open, steers smoothly toward the clearer whisker when
        /// blocked, and rotates cleanly away (+/-105 deg) when all 3 rays are blocked.
        /// </summary>
        public static void ComputeWhiskerSteerDirection(
            float desiredDirX,
            float desiredDirZ,
            bool forwardBlocked,
            float forwardClearDist,
            bool leftBlocked,
            float leftClearDist,
            bool rightBlocked,
            float rightClearDist,
            int preferTurnSign,
            out float steerDirX,
            out float steerDirZ)
        {
            NormalizeHorizontal(desiredDirX, desiredDirZ, out float nx, out float nz);

            if (!forwardBlocked)
            {
                steerDirX = nx;
                steerDirZ = nz;
                return;
            }

            int defaultSign = preferTurnSign < 0 ? -1 : 1;
            float safeForward = IsFinite(forwardClearDist) ? Math.Max(0f, forwardClearDist) : 0f;
            float safeLeft = IsFinite(leftClearDist) ? Math.Max(0f, leftClearDist) : 0f;
            float safeRight = IsFinite(rightClearDist) ? Math.Max(0f, rightClearDist) : 0f;

            if (!leftBlocked && rightBlocked)
            {
                RotateHorizontal(nx, nz, -WhiskerAngleDegrees, out steerDirX, out steerDirZ);
                return;
            }

            if (leftBlocked && !rightBlocked)
            {
                RotateHorizontal(nx, nz, WhiskerAngleDegrees, out steerDirX, out steerDirZ);
                return;
            }

            if (!leftBlocked && !rightBlocked)
            {
                float turnDeg;
                if (safeLeft > safeRight + 0.05f)
                {
                    turnDeg = -WhiskerAngleDegrees;
                }
                else if (safeRight > safeLeft + 0.05f)
                {
                    turnDeg = WhiskerAngleDegrees;
                }
                else
                {
                    turnDeg = defaultSign * WhiskerAngleDegrees;
                }

                RotateHorizontal(nx, nz, turnDeg, out steerDirX, out steerDirZ);
                return;
            }

            // All 3 rays blocked: if there is still > 0.48m of clear space ahead (e.g. entering a
            // narrow corridor/T-junction whose far wall lies beyond the junction), keep advancing
            // rather than oscillating backward prematurely; once <= 0.48m, rotate cleanly away (+/-105 deg).
            if (safeForward > AllBlockedImmediateEscapeDistMeters)
            {
                steerDirX = nx;
                steerDirZ = nz;
                return;
            }

            // All 3 rays blocked at close range: rotate cleanly away (+/-105 deg) toward the slightly clearer side.
            int escapeSign;
            if (safeLeft > safeRight + 0.05f)
            {
                escapeSign = -1;
            }
            else if (safeRight > safeLeft + 0.05f)
            {
                escapeSign = 1;
            }
            else
            {
                escapeSign = defaultSign;
            }

            RotateHorizontal(nx, nz, escapeSign * AllBlockedTurnDegrees, out steerDirX, out steerDirZ);
        }

        /// <summary>
        /// Evaluates whether a moving bot made &lt; 0.35m horizontal progress over a 1.1s window
        /// and, if stuck, computes a deterministic 80-115 deg sidestep/unwedge heading.
        /// </summary>
        public static bool ComputeUnwedgeHeading(
            float currentYawDeg,
            float anchorX,
            float anchorZ,
            float currentX,
            float currentZ,
            float elapsedInWindowSec,
            bool isAttemptingMove,
            int attemptSeed,
            out float newYawDeg,
            out bool resetWindow)
        {
            newYawDeg = NormalizeYawDeg(currentYawDeg);
            resetWindow = false;

            if (!isAttemptingMove)
            {
                resetWindow = true;
                return false;
            }

            if (!IsFinite(elapsedInWindowSec) || elapsedInWindowSec < StuckWindowSeconds)
            {
                return false;
            }

            resetWindow = true;
            float dx = (IsFinite(currentX) ? currentX : 0f) - (IsFinite(anchorX) ? anchorX : 0f);
            float dz = (IsFinite(currentZ) ? currentZ : 0f) - (IsFinite(anchorZ) ? anchorZ : 0f);
            float distSq = dx * dx + dz * dz;
            if (distSq >= StuckMinDisplacementMeters * StuckMinDisplacementMeters)
            {
                return false;
            }

            int absSeed = attemptSeed == int.MinValue ? 0 : Math.Abs(attemptSeed);
            float sign = (absSeed % 2 == 0) ? 1f : -1f;
            float turnMagnitudeDeg = 80f + (absSeed % 8) * 5f; // Deterministic in [80, 115] degrees.
            newYawDeg = NormalizeYawDeg(currentYawDeg + sign * turnMagnitudeDeg);
            return true;
        }

        /// <summary>
        /// Detects coastal/pond water submersion (&lt; 29.8f), clamps Y to swim surface (29.6f),
        /// and biases horizontal steering back uphill toward the dry arena center.
        /// </summary>
        public static bool ComputeWaterRecoverySteer(
            float botX,
            float botY,
            float botZ,
            float arenaCenterX,
            float arenaCenterZ,
            float desiredDirX,
            float desiredDirZ,
            out float clampedY,
            out float steerDirX,
            out float steerDirZ)
        {
            NormalizeHorizontal(desiredDirX, desiredDirZ, out float ndx, out float ndz);

            float safeY = IsFinite(botY) ? botY : WaterSubmergeThresholdY;
            if (safeY >= WaterSubmergeThresholdY)
            {
                clampedY = safeY;
                steerDirX = ndx;
                steerDirZ = ndz;
                return false;
            }

            clampedY = SwimSurfaceClampY;

            float toCenterX = (IsFinite(arenaCenterX) ? arenaCenterX : 0f) - (IsFinite(botX) ? botX : 0f);
            float toCenterZ = (IsFinite(arenaCenterZ) ? arenaCenterZ : 0f) - (IsFinite(botZ) ? botZ : 0f);
            float centerDistSq = toCenterX * toCenterX + toCenterZ * toCenterZ;
            if (centerDistSq <= 1e-6f)
            {
                steerDirX = ndx;
                steerDirZ = ndz;
                return true;
            }

            float invCenterDist = 1f / (float)Math.Sqrt(centerDistSq);
            float tcx = toCenterX * invCenterDist;
            float tcz = toCenterZ * invCenterDist;

            float alignment = tcx * ndx + tcz * ndz;
            if (alignment <= 0f)
            {
                steerDirX = tcx;
                steerDirZ = tcz;
                return true;
            }

            float blendX = tcx * 0.78f + ndx * 0.22f;
            float blendZ = tcz * 0.78f + ndz * 0.22f;
            NormalizeHorizontal(blendX, blendZ, out steerDirX, out steerDirZ);
            return true;
        }

        /// <summary>
        /// Predictive crowd avoidance and anti-stacking steering for grounded and sky-arena actors.
        /// Ignores neighbors with |dy| &gt; 2.4m or distSq &lt; 0.0001m, applies smooth inverse-distance
        /// repulsion inside <paramref name="personalSpaceMeters"/>, and adds a predictive time-to-closest-approach
        /// lateral tangent impulse before contact inside <paramref name="passRadiusMeters"/> * 2.4.
        /// </summary>
        public static void ComputePredictiveCrowdAvoidanceSteer(
            float selfX,
            float selfY,
            float selfZ,
            float selfVx,
            float selfVz,
            float desiredDirX,
            float desiredDirZ,
            int selfSeed,
            IReadOnlyList<(float X, float Y, float Z, float Vx, float Vz)> neighbors,
            out float steerDirX,
            out float steerDirZ,
            float personalSpaceMeters = 1.40f,
            float passRadiusMeters = 1.65f,
            float lookaheadSec = 1.15f)
        {
            NormalizeHorizontal(desiredDirX, desiredDirZ, out float desX, out float desZ);

            if (neighbors == null || neighbors.Count == 0 ||
                !IsFinite(selfX) || !IsFinite(selfY) || !IsFinite(selfZ))
            {
                steerDirX = desX;
                steerDirZ = desZ;
                return;
            }

            float svx = IsFinite(selfVx) ? selfVx : 0f;
            float svz = IsFinite(selfVz) ? selfVz : 0f;
            float personalSpace = IsFinite(personalSpaceMeters) && personalSpaceMeters > 0.05f
                ? personalSpaceMeters
                : 1.40f;
            float passRadius = IsFinite(passRadiusMeters) && passRadiusMeters > 0.05f
                ? passRadiusMeters
                : 1.65f;
            float lookahead = IsFinite(lookaheadSec) && lookaheadSec >= 0f
                ? lookaheadSec
                : 1.15f;

            float personalSpaceSq = personalSpace * personalSpace;
            float passRadiusSq = passRadius * passRadius;
            float maxCheckRange = Math.Max(personalSpace, passRadius * 2.4f);
            float maxCheckRangeSq = maxCheckRange * maxCheckRange;

            // Unity XZ right-hand vector for forward (desX, desZ): right = (desZ, -desX)
            float rightX = desZ;
            float rightZ = -desX;
            float seedSign = (selfSeed & 1) == 0 ? 1f : -1f;

            float avoidX = 0f;
            float avoidZ = 0f;
            bool hadInfluence = false;

            int count = neighbors.Count;
            for (int i = 0; i < count; i++)
            {
                var n = neighbors[i];
                if (!IsFinite(n.X) || !IsFinite(n.Y) || !IsFinite(n.Z))
                {
                    continue;
                }

                float dy = n.Y - selfY;
                if (Math.Abs(dy) > SameFloorVerticalToleranceMeters)
                {
                    continue;
                }

                float relPx = n.X - selfX;
                float relPz = n.Z - selfZ;
                float distSq = relPx * relPx + relPz * relPz;
                if (distSq < 0.0001f || distSq > maxCheckRangeSq)
                {
                    continue;
                }

                float dist = (float)Math.Sqrt(distSq);
                float invDist = 1f / dist;
                float toNeighborX = relPx * invDist;
                float toNeighborZ = relPz * invDist;

                // 1. Personal-space inverse-distance repulsion
                if (distSq < personalSpaceSq)
                {
                    float closeness = (personalSpace - dist) / personalSpace;
                    float repulseMag = closeness * (1.35f + 0.95f / Math.Max(0.25f, dist));
                    avoidX -= toNeighborX * repulseMag;
                    avoidZ -= toNeighborZ * repulseMag;
                    hadInfluence = true;
                }

                // 2. Predictive CPA lateral tangent steering before contact
                float nvx = IsFinite(n.Vx) ? n.Vx : 0f;
                float nvz = IsFinite(n.Vz) ? n.Vz : 0f;
                float relVx = nvx - svx;
                float relVz = nvz - svz;
                float relVSq = relVx * relVx + relVz * relVz;

                float tCpa = 0f;
                if (relVSq > 1e-4f)
                {
                    float rawT = -(relPx * relVx + relPz * relVz) / relVSq;
                    if (rawT > 0f)
                    {
                        tCpa = rawT > lookahead ? lookahead : rawT;
                    }
                }

                float cpaX = relPx + relVx * tCpa;
                float cpaZ = relPz + relVz * tCpa;
                float distAtCpaSq = cpaX * cpaX + cpaZ * cpaZ;

                if (distAtCpaSq < passRadiusSq)
                {
                    float forwardDot = desX * toNeighborX + desZ * toNeighborZ;
                    if (forwardDot > -0.25f || dist < passRadius)
                    {
                        float distAtCpa = (float)Math.Sqrt(distAtCpaSq);
                        float urgency = (passRadius - distAtCpa) / passRadius;
                        float timeWeight = 1f / (1f + tCpa * 0.70f);

                        float lateralOffset = relPx * rightX + relPz * rightZ;
                        float nSpeedSq = nvx * nvx + nvz * nvz;
                        float sideSign;

                        if (nSpeedSq < 0.25f && Math.Abs(lateralOffset) > 0.30f)
                        {
                            // Pass stationary obstacle on its clearer side
                            sideSign = lateralOffset > 0f ? -1f : 1f;
                        }
                        else if (nSpeedSq >= 0.25f && (desX * nvx + desZ * nvz) > 0.60f && Math.Abs(lateralOffset) <= 0.35f)
                        {
                            // Co-moving neighbor directly ahead: break symmetry deterministically via actor seed
                            sideSign = seedSign;
                        }
                        else
                        {
                            // Consistent right-hand passing rule so head-on actors always steer to opposite sides
                            sideSign = 1f;
                        }

                        float tangentMag = urgency * timeWeight * 1.75f;
                        avoidX += rightX * (sideSign * tangentMag);
                        avoidZ += rightZ * (sideSign * tangentMag);

                        if (distAtCpa > 0.01f && dist < passRadius)
                        {
                            float awayMag = urgency * 0.50f;
                            avoidX -= (cpaX / distAtCpa) * awayMag;
                            avoidZ -= (cpaZ / distAtCpa) * awayMag;
                        }

                        hadInfluence = true;
                    }
                }
            }

            if (!hadInfluence)
            {
                steerDirX = desX;
                steerDirZ = desZ;
                return;
            }

            float avoidMagSq = avoidX * avoidX + avoidZ * avoidZ;
            const float maxAvoidMag = 3.2f;
            if (avoidMagSq > maxAvoidMag * maxAvoidMag)
            {
                float scale = maxAvoidMag / (float)Math.Sqrt(avoidMagSq);
                avoidX *= scale;
                avoidZ *= scale;
            }

            float blendX = desX + avoidX;
            float blendZ = desZ + avoidZ;
            float blendSq = blendX * blendX + blendZ * blendZ;
            if (blendSq <= 1e-6f || !IsFinite(blendX) || !IsFinite(blendZ))
            {
                steerDirX = rightX * seedSign;
                steerDirZ = rightZ * seedSign;
                NormalizeHorizontal(steerDirX, steerDirZ, out steerDirX, out steerDirZ);
                return;
            }

            float invBlend = 1f / (float)Math.Sqrt(blendSq);
            steerDirX = blendX * invBlend;
            steerDirZ = blendZ * invBlend;
        }

        public static void NormalizeHorizontal(float x, float z, out float nx, out float nz)
        {
            float sx = IsFinite(x) ? x : 0f;
            float sz = IsFinite(z) ? z : 0f;
            float sq = sx * sx + sz * sz;
            if (sq <= 1e-8f)
            {
                nx = 0f;
                nz = 1f;
                return;
            }

            float inv = 1f / (float)Math.Sqrt(sq);
            nx = sx * inv;
            nz = sz * inv;
        }

        /// <summary>
        /// Rotates horizontal direction (x, z) around Unity's +Y up axis:
        /// positive <paramref name="angleDeg"/> turns right (clockwise), negative turns left.
        /// </summary>
        public static void RotateHorizontal(float x, float z, float angleDeg, out float outX, out float outZ)
        {
            NormalizeHorizontal(x, z, out float nx, out float nz);
            double rad = (IsFinite(angleDeg) ? angleDeg : 0f) * (Math.PI / 180.0);
            float c = (float)Math.Cos(rad);
            float s = (float)Math.Sin(rad);
            outX = nx * c + nz * s;
            outZ = -nx * s + nz * c;
            NormalizeHorizontal(outX, outZ, out outX, out outZ);
        }

        public static float NormalizeYawDeg(float yawDeg)
        {
            if (!IsFinite(yawDeg))
            {
                return 0f;
            }

            float mod = yawDeg % 360f;
            return mod < 0f ? mod + 360f : mod;
        }

        public static void YawToHorizontalDir(float yawDeg, out float dirX, out float dirZ)
        {
            double rad = NormalizeYawDeg(yawDeg) * (Math.PI / 180.0);
            dirX = (float)Math.Sin(rad);
            dirZ = (float)Math.Cos(rad);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
