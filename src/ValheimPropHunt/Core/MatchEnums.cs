using System;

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
        public const float StuckWindowSeconds = 1.1f;
        public const float StuckMinDisplacementMeters = 0.35f;
        public const float UnwedgeDurationSeconds = 0.85f;
        public const float WaterSubmergeThresholdY = 29.8f;
        public const float SwimSurfaceClampY = 29.6f;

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
            _ = forwardClearDist;
            NormalizeHorizontal(desiredDirX, desiredDirZ, out float nx, out float nz);

            if (!forwardBlocked)
            {
                steerDirX = nx;
                steerDirZ = nz;
                return;
            }

            int defaultSign = preferTurnSign < 0 ? -1 : 1;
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

            // All 3 rays blocked: rotate cleanly away (+/-105 deg) toward the slightly clearer side.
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
