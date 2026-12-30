#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    /// <summary>
    /// Milestone M3 xUnit + Mono.Cecil 0.11.6 verification suite for:
    /// - GroundedBotNavMath (dual-layer floor/stair snapping, 3-ray whisker obstacle avoidance,
    ///   stuck-unwedge rotation, and coastal/pond water recovery)
    /// - VikingVisualCloneFactory ObjectDB.GetItemPrefab VisEquipment validation
    /// - Live wiring into PropHuntBotController &amp; GuessWhoNpcController
    /// </summary>
    public sealed class BotAi3NavigationTests
    {
        // ------------------------------------------------------------------
        // 1. Dual-Layer Ground & Stair Snapping (ComputeSmoothedVerticalSnap)
        // ------------------------------------------------------------------

        [Fact]
        public void ComputeSmoothedVerticalSnap_StepsUpOntoPorchAndFloorboardsSmoothly()
        {
            // Bot at terrain Y=40.0 approaches a WoodVillage1 raised floorboard at Y=41.2 (delta=+1.2m <= 1.4m)
            float step1 = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 40.0f,
                hasTerrainHeight: true,
                terrainY: 40.0f,
                hasStructureHit: true,
                structureHitY: 41.2f,
                fallbackY: 40.0f,
                dt: 0.05f,
                maxStepRate: 8.0f);

            // Max vertical move in 0.05s at 8 m/s is 0.4m -> moves smoothly to 40.4m
            Assert.Equal(40.4f, step1, 3);

            // Continue stepping until reaching the 41.2m floorboard cleanly
            float step2 = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: step1,
                hasTerrainHeight: true,
                terrainY: 40.0f,
                hasStructureHit: true,
                structureHitY: 41.2f,
                fallbackY: 40.0f,
                dt: 0.15f,
                maxStepRate: 8.0f);

            Assert.Equal(41.2f, step2, 3);

            // Exact 1.4m boundary step-up is accepted
            float stepMax = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 40.0f,
                hasTerrainHeight: true,
                terrainY: 40.0f,
                hasStructureHit: true,
                structureHitY: 41.4f,
                fallbackY: 40.0f,
                dt: 1.0f,
                maxStepRate: 8.0f);

            Assert.Equal(41.4f, stepMax, 3);
        }

        [Fact]
        public void ComputeSmoothedVerticalSnap_RejectsOverheadRoofsAndFallsBackToTerrainSmoothly()
        {
            // Overhead roof at Y=44.5 (+4.5m > 1.8m) must be rejected; bot smoothly follows terrain at 40.6m
            float underRoof = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 40.0f,
                hasTerrainHeight: true,
                terrainY: 40.6f,
                hasStructureHit: true,
                structureHitY: 44.5f,
                fallbackY: 40.0f,
                dt: 0.05f,
                maxStepRate: 8.0f);

            Assert.Equal(40.4f, underRoof, 3);

            // Low eaves/balcony at +1.9m (> 1.8m) also rejected
            float lowRoof = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 40.0f,
                hasTerrainHeight: true,
                terrainY: 40.0f,
                hasStructureHit: true,
                structureHitY: 41.9f,
                fallbackY: 40.0f,
                dt: 0.5f,
                maxStepRate: 8.0f);

            Assert.Equal(40.0f, lowRoof, 3);

            // Stepping down off a porch onto rolling terrain smoothly descends without teleporting
            float descending = GroundedBotNavMath.ComputeSmoothedVerticalSnap(
                currentY: 42.0f,
                hasTerrainHeight: true,
                terrainY: 40.5f,
                hasStructureHit: false,
                structureHitY: 0f,
                fallbackY: 40.0f,
                dt: 0.05f,
                maxStepRate: 8.0f);

            Assert.Equal(41.6f, descending, 3);
        }

        // ------------------------------------------------------------------
        // 2. 3-Ray Whisker Obstacle Avoidance (ComputeWhiskerSteerDirection)
        // ------------------------------------------------------------------

        [Fact]
        public void ComputeWhiskerSteerDirection_OpenForwardPassesStraightThrough()
        {
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                desiredDirX: 0f,
                desiredDirZ: 1f,
                forwardBlocked: false,
                forwardClearDist: 1.5f,
                leftBlocked: true,
                leftClearDist: 0.4f,
                rightBlocked: false,
                rightClearDist: 1.5f,
                preferTurnSign: 1,
                out float steerX,
                out float steerZ);

            Assert.Equal(0f, steerX, 4);
            Assert.Equal(1f, steerZ, 4);
        }

        [Fact]
        public void ComputeWhiskerSteerDirection_BlockedForwardSteersTowardClearWhisker()
        {
            // Forward & right blocked -> steer left (-35 deg, negative X when heading +Z)
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                desiredDirX: 0f,
                desiredDirZ: 1f,
                forwardBlocked: true,
                forwardClearDist: 0.6f,
                leftBlocked: false,
                leftClearDist: 1.5f,
                rightBlocked: true,
                rightClearDist: 0.5f,
                preferTurnSign: 1,
                out float leftX,
                out float leftZ);

            Assert.True(leftX < -0.5f, $"Expected left steer (X < -0.5), got ({leftX:0.###}, {leftZ:0.###}).");
            Assert.True(leftZ > 0.7f, $"Expected forward-left steer (Z > 0.7), got ({leftX:0.###}, {leftZ:0.###}).");
            Assert.Equal(1f, MathF.Sqrt(leftX * leftX + leftZ * leftZ), 3);

            // Forward & left blocked -> steer right (+35 deg, positive X when heading +Z)
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                desiredDirX: 0f,
                desiredDirZ: 1f,
                forwardBlocked: true,
                forwardClearDist: 0.6f,
                leftBlocked: true,
                leftClearDist: 0.5f,
                rightBlocked: false,
                rightClearDist: 1.5f,
                preferTurnSign: -1,
                out float rightX,
                out float rightZ);

            Assert.True(rightX > 0.5f, $"Expected right steer (X > 0.5), got ({rightX:0.###}, {rightZ:0.###}).");
            Assert.True(rightZ > 0.7f, $"Expected forward-right steer (Z > 0.7), got ({rightX:0.###}, {rightZ:0.###}).");
            Assert.Equal(1f, MathF.Sqrt(rightX * rightX + rightZ * rightZ), 3);
        }

        [Fact]
        public void ComputeWhiskerSteerDirection_AllThreeBlockedRotatesCleanlyAway105Deg()
        {
            GroundedBotNavMath.ComputeWhiskerSteerDirection(
                desiredDirX: 0f,
                desiredDirZ: 1f,
                forwardBlocked: true,
                forwardClearDist: 0.4f,
                leftBlocked: true,
                leftClearDist: 0.5f,
                rightBlocked: true,
                rightClearDist: 0.9f,
                preferTurnSign: -1,
                out float escapeX,
                out float escapeZ);

            // Right had greater clearance -> rotates +105 deg (positive X, negative Z)
            float expectedCos = MathF.Cos(105f * MathF.PI / 180f);
            float expectedSin = MathF.Sin(105f * MathF.PI / 180f);
            Assert.Equal(expectedSin, escapeX, 3);
            Assert.Equal(expectedCos, escapeZ, 3);
            Assert.True(escapeZ < -0.2f, "All-blocked escape must reverse/sidestep away from the obstacle.");
        }

        // ------------------------------------------------------------------
        // 3. Stuck-Unwedge Rotation (ComputeUnwedgeHeading)
        // ------------------------------------------------------------------

        [Fact]
        public void ComputeUnwedgeHeading_TriggersClean80To115DegTurnAfterStuckWindow()
        {
            // Before 1.1s window -> should not trigger or reset
            bool early = GroundedBotNavMath.ComputeUnwedgeHeading(
                currentYawDeg: 40f,
                anchorX: 10f,
                anchorZ: 10f,
                currentX: 10.05f,
                currentZ: 10.05f,
                elapsedInWindowSec: 0.8f,
                isAttemptingMove: true,
                attemptSeed: 2,
                out _,
                out bool earlyReset);

            Assert.False(early);
            Assert.False(earlyReset);

            // Moving freely (>= 0.35m in 1.1s) -> does not trigger unwedge, resets anchor window
            bool movingFine = GroundedBotNavMath.ComputeUnwedgeHeading(
                currentYawDeg: 40f,
                anchorX: 10f,
                anchorZ: 10f,
                currentX: 10.6f,
                currentZ: 10.0f,
                elapsedInWindowSec: 1.15f,
                isAttemptingMove: true,
                attemptSeed: 2,
                out float unchangedYaw,
                out bool resetMoving);

            Assert.False(movingFine);
            Assert.True(resetMoving);
            Assert.Equal(40f, unchangedYaw, 3);

            // Stuck (< 0.35m displacement over >= 1.1s) -> deterministic 80..115 deg turn
            for (int seed = 0; seed < 12; seed++)
            {
                bool stuck = GroundedBotNavMath.ComputeUnwedgeHeading(
                    currentYawDeg: 180f,
                    anchorX: 10f,
                    anchorZ: 10f,
                    currentX: 10.12f,
                    currentZ: 10.08f,
                    elapsedInWindowSec: 1.15f,
                    isAttemptingMove: true,
                    attemptSeed: seed,
                    out float newYaw,
                    out bool resetStuck);

                Assert.True(stuck);
                Assert.True(resetStuck);

                float delta = MathF.Abs(((newYaw - 180f + 540f) % 360f) - 180f);
                Assert.InRange(delta, 80f, 115f);
            }
        }

        // ------------------------------------------------------------------
        // 4. Coastal/Pond Water Recovery (ComputeWaterRecoverySteer)
        // ------------------------------------------------------------------

        [Fact]
        public void ComputeWaterRecoverySteer_ClampsSwimYAndSteersUphillTowardArenaCenter()
        {
            // Dry land (>= 29.8f) -> no water recovery
            bool dry = GroundedBotNavMath.ComputeWaterRecoverySteer(
                botX: 100f,
                botY: 31.2f,
                botZ: 50f,
                arenaCenterX: 100f,
                arenaCenterZ: 100f,
                desiredDirX: 1f,
                desiredDirZ: 0f,
                out float dryY,
                out float dryX,
                out float dryZ);

            Assert.False(dry);
            Assert.Equal(31.2f, dryY, 3);
            Assert.Equal(1f, dryX, 3);
            Assert.Equal(0f, dryZ, 3);

            // Submerged in pond/coast (< 29.8f) heading away from dry center -> clamps Y to 29.6f and steers directly to center (+Z)
            bool submerged = GroundedBotNavMath.ComputeWaterRecoverySteer(
                botX: 100f,
                botY: 28.4f,
                botZ: 50f,
                arenaCenterX: 100f,
                arenaCenterZ: 100f,
                desiredDirX: 0f,
                desiredDirZ: -1f,
                out float swimY,
                out float rescueX,
                out float rescueZ);

            Assert.True(submerged);
            Assert.Equal(29.6f, swimY, 3);
            Assert.Equal(0f, rescueX, 3);
            Assert.Equal(1f, rescueZ, 3);

            // Shallow coastal edge (29.75f < 29.8f) -> also clamps Y to 29.6f and strongly biases uphill toward center
            bool shallow = GroundedBotNavMath.ComputeWaterRecoverySteer(
                botX: 100f,
                botY: 29.75f,
                botZ: 50f,
                arenaCenterX: 100f,
                arenaCenterZ: 100f,
                desiredDirX: 0.7071f,
                desiredDirZ: 0.7071f,
                out float shallowY,
                out float biasX,
                out float biasZ);

            Assert.True(shallow);
            Assert.Equal(29.6f, shallowY, 3);
            Assert.True(biasZ > 0.90f, $"Expected strong uphill bias toward arena center (+Z), got ({biasX:0.###}, {biasZ:0.###}).");
        }

        // ------------------------------------------------------------------
        // 5. Mono.Cecil Static Audits (VisEquipment Validation & Bot AI 3.0 Wiring)
        // ------------------------------------------------------------------

        [Fact]
        public void CecilAudit_VikingVisualCloneFactory_ValidatesItemsViaObjectDbGetItemPrefab()
        {
            using var modAssembly = LoadModAssembly();

            TypeDefinition? factoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            Assert.NotNull(factoryType);

            MethodDefinition? resolveMethod = factoryType!.Methods.FirstOrDefault(m =>
                m.Name == "ResolveSafeVisItemName" && m.HasBody);
            Assert.NotNull(resolveMethod);

            // ResolveSafeVisItemName must call ObjectDB::GetItemPrefab
            bool callsGetItemPrefab = resolveMethod!.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                mr.DeclaringType?.Name == "ObjectDB" &&
                mr.Name == "GetItemPrefab");
            Assert.True(callsGetItemPrefab, "VikingVisualCloneFactory.ResolveSafeVisItemName must call ObjectDB::GetItemPrefab.");

            // ApplyOutfitPreset must validate every outfit item via ResolveSafeVisItemName
            MethodDefinition? applyPreset = factoryType.Methods.FirstOrDefault(m =>
                m.Name == "ApplyOutfitPreset" && m.HasBody);
            Assert.NotNull(applyPreset);

            int presetResolveCalls = applyPreset!.Body.Instructions.Count(i =>
                i.Operand is MethodReference mr &&
                mr.DeclaringType?.Name == "VikingVisualCloneFactory" &&
                mr.Name == "ResolveSafeVisItemName");
            Assert.True(presetResolveCalls >= 8, $"Expected >= 8 ResolveSafeVisItemName calls in ApplyOutfitPreset, found {presetResolveCalls}.");

            // SetRightHandItem must also validate via ResolveSafeVisItemName
            MethodDefinition? setRightItem = factoryType.Methods.FirstOrDefault(m =>
                m.Name == "SetRightHandItem" && m.HasBody);
            Assert.NotNull(setRightItem);
            bool setRightCallsResolve = setRightItem!.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                mr.DeclaringType?.Name == "VikingVisualCloneFactory" &&
                mr.Name == "ResolveSafeVisItemName");
            Assert.True(setRightCallsResolve, "VikingVisualCloneFactory.SetRightHandItem must call ResolveSafeVisItemName.");

            // EnsureDummyZeroZdoNetView and animator.fireEvents = false must remain intact
            Assert.NotNull(factoryType.Methods.FirstOrDefault(m => m.Name == "EnsureDummyZeroZdoNetView" && m.HasBody));
            bool disablesFireEvents = factoryType.Methods
                .Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions)
                .Any(i => i.Operand is MethodReference mr &&
                          mr.DeclaringType?.Name == "Animator" &&
                          mr.Name == "set_fireEvents");
            Assert.True(disablesFireEvents, "VikingVisualCloneFactory must continue setting animator.fireEvents = false.");
        }

        [Fact]
        public void CecilAudit_BotControllers_WireAllFourGroundedBotNavMathHelpers()
        {
            using var modAssembly = LoadModAssembly();

            string[] requiredNavMethods =
            {
                "ComputeSmoothedVerticalSnap",
                "ComputeWhiskerSteerDirection",
                "ComputeUnwedgeHeading",
                "ComputeWaterRecoverySteer"
            };

            string[] controllerTypes =
            {
                "ValheimPropHunt.Match.PropHuntBotController",
                "ValheimPropHunt.Match.GuessWhoNpcController"
            };

            foreach (string typeName in controllerTypes)
            {
                TypeDefinition? controllerType = modAssembly.MainModule.GetType(typeName);
                Assert.NotNull(controllerType);

                var calledNavMethods = new HashSet<string>(
                    controllerType!.Methods
                        .Where(m => m.HasBody)
                        .SelectMany(m => m.Body.Instructions)
                        .Select(i => i.Operand as MethodReference)
                        .Where(mr => mr != null && mr.DeclaringType?.Name == "GroundedBotNavMath")
                        .Select(mr => mr!.Name),
                    StringComparer.Ordinal);

                foreach (string req in requiredNavMethods)
                {
                    Assert.True(
                        calledNavMethods.Contains(req),
                        $"{typeName} must invoke GroundedBotNavMath.{req}.");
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

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln walking up from test directory.");
        }
    }
}
