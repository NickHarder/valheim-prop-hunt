#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    /// <summary>
    /// Human-Parity AI, Predictive Crowd Avoidance, Animation Desynchronization,
    /// and Spatial Emote Anti-Echo verification suite.
    /// </summary>
    public sealed class AiRealismAndCrowdParityTests
    {
        // ==================================================================
        // 1. Predictive Crowd Avoidance & Anti-Stacking
        // ==================================================================

        [Fact]
        public void PredictiveCrowdAvoidance_HeadOnActorsPassLaterallyWithAtLeast125mSeparation()
        {
            float ax = 0f, az = -4.0f, avx = 0f, avz = 2.4f;
            float bx = 0f, bz = 4.0f, bvx = 0f, bvz = -2.4f;
            const float speed = 2.4f;
            const float dt = 0.05f;

            float minSeparation = float.MaxValue;
            var neighborsA = new List<(float X, float Y, float Z, float Vx, float Vz)>(1);
            var neighborsB = new List<(float X, float Y, float Z, float Vx, float Vz)>(1);

            for (int tick = 0; tick < 120; tick++)
            {
                float dGoalAx = 0f - ax;
                float dGoalAz = 4.0f - az;
                float dGoalBx = 0f - bx;
                float dGoalBz = -4.0f - bz;

                neighborsA.Clear();
                neighborsA.Add((bx, 0f, bz, bvx, bvz));
                neighborsB.Clear();
                neighborsB.Add((ax, 0f, az, avx, avz));

                GroundedBotNavMath.ComputePredictiveCrowdAvoidanceSteer(
                    ax, 0f, az, avx, avz,
                    dGoalAx, dGoalAz,
                    selfSeed: 1,
                    neighborsA,
                    out float steerAx, out float steerAz);

                GroundedBotNavMath.ComputePredictiveCrowdAvoidanceSteer(
                    bx, 0f, bz, bvx, bvz,
                    dGoalBx, dGoalBz,
                    selfSeed: 2,
                    neighborsB,
                    out float steerBx, out float steerBz);

                avx = steerAx * speed;
                avz = steerAz * speed;
                bvx = steerBx * speed;
                bvz = steerBz * speed;

                ax += avx * dt;
                az += avz * dt;
                bx += bvx * dt;
                bz += bvz * dt;

                float dist = MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
                if (dist < minSeparation)
                {
                    minSeparation = dist;
                }
            }

            Assert.True(minSeparation >= 1.25f, $"Head-on actors approached too closely: min separation = {minSeparation:0.000}m (< 1.25m).");
            Assert.True(az > 2.0f, $"Actor A failed to cross past origin (ended at Z={az:0.00}).");
            Assert.True(bz < -2.0f, $"Actor B failed to cross past origin (ended at Z={bz:0.00}).");
        }

        [Fact]
        public void PredictiveCrowdAvoidance_ClusteredRingActorsMaintainSeparationAndIgnoreOtherFloors()
        {
            const int count = 6;
            const float radius = 4.5f;
            const float speed = 2.4f;
            const float dt = 0.05f;

            var xs = new float[count];
            var zs = new float[count];
            var vxs = new float[count];
            var vzs = new float[count];
            var gxs = new float[count];
            var gzs = new float[count];

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * MathF.PI * 2f;
                xs[i] = MathF.Cos(ang) * radius;
                zs[i] = MathF.Sin(ang) * radius;
                gxs[i] = -xs[i];
                gzs[i] = -zs[i];
            }

            float minPairwise = float.MaxValue;
            var snapshot = new List<(float X, float Y, float Z, float Vx, float Vz)>(count + 1);

            for (int tick = 0; tick < 140; tick++)
            {
                snapshot.Clear();
                for (int i = 0; i < count; i++)
                {
                    snapshot.Add((xs[i], 0f, zs[i], vxs[i], vzs[i]));
                }
                // Add an upper-floor mezzanine actor directly above origin (|dy| = 3.2m > 2.4m) — must be ignored!
                snapshot.Add((0f, 3.2f, 0f, 0f, 0f));

                for (int i = 0; i < count; i++)
                {
                    GroundedBotNavMath.ComputePredictiveCrowdAvoidanceSteer(
                        xs[i], 0f, zs[i], vxs[i], vzs[i],
                        gxs[i] - xs[i], gzs[i] - zs[i],
                        selfSeed: i + 1,
                        snapshot,
                        out float sx, out float sz);

                    Assert.True(float.IsFinite(sx) && float.IsFinite(sz));
                    vxs[i] = sx * speed;
                    vzs[i] = sz * speed;
                }

                for (int i = 0; i < count; i++)
                {
                    xs[i] += vxs[i] * dt;
                    zs[i] += vzs[i] * dt;
                }

                for (int i = 0; i < count; i++)
                {
                    for (int j = i + 1; j < count; j++)
                    {
                        float d = MathF.Sqrt((xs[i] - xs[j]) * (xs[i] - xs[j]) + (zs[i] - zs[j]) * (zs[i] - zs[j]));
                        if (d < minPairwise)
                        {
                            minPairwise = d;
                        }
                    }
                }
            }

            Assert.True(minPairwise >= 1.25f, $"Converging cluster breached personal space: min pairwise = {minPairwise:0.000}m (< 1.25m).");

            // Explicit vertical ignore check: neighbor at Y = 3.0m directly ahead causes zero deflection.
            var upperOnly = new List<(float X, float Y, float Z, float Vx, float Vz)>
            {
                (0f, 3.0f, 0.5f, 0f, -2.4f)
            };
            GroundedBotNavMath.ComputePredictiveCrowdAvoidanceSteer(
                0f, 0f, 0f, 0f, 2.4f, 0f, 1f, selfSeed: 1, upperOnly, out float upSteerX, out float upSteerZ);
            Assert.Equal(0f, upSteerX, 4);
            Assert.Equal(1f, upSteerZ, 4);
        }

        // ==================================================================
        // 2. GuessWhoSimulation 600-Tick Crowd Parity & Social Spacing
        // ==================================================================

        [Fact]
        public void GuessWhoSimulation_SixHundredTickCrowdRun_EnforcesSocialSpacingWaypointDedupAndSpeedParity()
        {
            Assert.Equal(2.40f, GuessWhoSimulation.NormalStrollSpeed, 3);
            Assert.Equal(4.60f, GuessWhoSimulation.JogBurstSpeed, 3);

            var waypoints = new List<GuessWhoVec3>(42);
            for (int gx = -3; gx <= 3; gx++)
            {
                for (int gz = -2; gz <= 3; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 3.0f, 0f, gz * 3.0f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(waypoints, npcCount: 28, hiderPlayerIds: new[] { 9001L }, tasksPerHider: 3, seed: 2027);

            // Deterministic +/-4% per-NPC speed micro-variance
            var distinctSpeedFactors = sim.Npcs.Select(n => MathF.Round(n.SpeedFactor, 4)).Distinct().ToList();
            Assert.True(distinctSpeedFactors.Count >= 10, $"Expected deterministic +/-4% speed diversity, found only {distinctSpeedFactors.Count} distinct factors.");
            Assert.All(sim.Npcs, n => Assert.InRange(n.SpeedFactor, 0.959f, 1.041f));

            // Initial waypoint targets are deduplicated across the 28 NPCs on 42 waypoints
            int uniqueInitialTargets = sim.Npcs.Select(n => n.TargetWaypointIndex).Distinct().Count();
            Assert.Equal(sim.Npcs.Count, uniqueInitialTargets);

            const float dt = 0.05f;
            float minSocialPartnerDist = float.MaxValue;
            int socialPairsChecked = 0;
            var observedWalkSpeeds = new HashSet<int>();
            var externalActors = new List<(float X, float Y, float Z, float Vx, float Vz)>
            {
                (0f, 0f, 0f, 1.8f, 0f)
            };

            for (int tick = 0; tick < 600; tick++)
            {
                float now = tick * dt;
                externalActors[0] = (MathF.Cos(now * 0.4f) * 4.5f, 0f, MathF.Sin(now * 0.4f) * 4.5f, -MathF.Sin(now * 0.4f) * 1.8f, MathF.Cos(now * 0.4f) * 1.8f);
                sim.Tick(dt, now, seekerPositions: null, externalActors: externalActors);

                for (int i = 0; i < sim.Npcs.Count; i++)
                {
                    GuessWhoNpcState a = sim.Npcs[i];
                    if (a.AnimState == GuessWhoNpcAnimState.Walk && a.CurrentSpeed > 2.20f)
                    {
                        observedWalkSpeeds.Add((int)MathF.Round(a.CurrentSpeed * 100f));
                    }

                    if (a.AnimState == GuessWhoNpcAnimState.SocialChat)
                    {
                        for (int j = i + 1; j < sim.Npcs.Count; j++)
                        {
                            GuessWhoNpcState b = sim.Npcs[j];
                            if (b.AnimState != GuessWhoNpcAnimState.SocialChat)
                            {
                                continue;
                            }

                            bool areClusterPartners =
                                a.SocialPartnerId == b.Id ||
                                b.SocialPartnerId == a.Id ||
                                (a.SocialPartnerId != 0 && a.SocialPartnerId == b.SocialPartnerId);
                            if (!areClusterPartners)
                            {
                                continue;
                            }

                            float d = a.Position.HorizontalDistance(b.Position);
                            socialPairsChecked++;
                            if (d < minSocialPartnerDist)
                            {
                                minSocialPartnerDist = d;
                            }
                        }
                    }
                }
            }

            Assert.True(observedWalkSpeeds.Count >= 5, $"Expected non-zero +/-4% walk speed diversity during 600-tick run; observed {observedWalkSpeeds.Count} distinct speeds.");
            if (socialPairsChecked > 0)
            {
                Assert.True(
                    minSocialPartnerDist >= 1.25f,
                    $"SocialChat partners stood too close: min distance = {minSocialPartnerDist:0.000}m (< 1.25m).");
            }
        }

        [Fact]
        public void GuessWhoSimulation_SocialClustersEnforceConversationCircleFloorOnTightGrid()
        {
            // Tight 3x3 grid forces frequent SocialChat formation and verifies >= 1.25m circle floor
            var waypoints = new List<GuessWhoVec3>(9);
            for (int gx = 0; gx < 3; gx++)
            {
                for (int gz = 0; gz < 3; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 1.5f, 0f, gz * 1.5f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(waypoints, npcCount: 24, hiderPlayerIds: new[] { 9002L }, tasksPerHider: 3, seed: 4242);

            int verifiedPartnerPairs = 0;
            float minPartnerDist = float.MaxValue;

            for (int tick = 0; tick < 120; tick++)
            {
                sim.Tick(0.1f, tick * 0.1f);
                for (int i = 0; i < sim.Npcs.Count; i++)
                {
                    GuessWhoNpcState a = sim.Npcs[i];
                    if (a.AnimState != GuessWhoNpcAnimState.SocialChat)
                    {
                        continue;
                    }

                    for (int j = i + 1; j < sim.Npcs.Count; j++)
                    {
                        GuessWhoNpcState b = sim.Npcs[j];
                        if (b.AnimState != GuessWhoNpcAnimState.SocialChat)
                        {
                            continue;
                        }

                        // Check directly paired cluster members
                        if (a.SocialPartnerId == b.Id || b.SocialPartnerId == a.Id)
                        {
                            float d = a.Position.HorizontalDistance(b.Position);
                            verifiedPartnerPairs++;
                            if (d < minPartnerDist)
                            {
                                minPartnerDist = d;
                            }
                        }
                    }
                }
            }

            Assert.True(verifiedPartnerPairs > 0, "Expected SocialChat partner pairs to form on tight grid.");
            Assert.True(minPartnerDist >= 1.25f, $"Paired SocialChat villagers stood at {minPartnerDist:0.000}m (< 1.25m floor).");
        }

        // ==================================================================
        // 3. Spatial/Temporal Emote Anti-Echo Registry
        // ==================================================================

        [Fact]
        public void SpatialEmoteAntiEchoRegistry_RejectsDuplicateWithinRadiusAndWindowAndAllowsDistinctOrDistant()
        {
            var registry = new SpatialEmoteAntiEchoRegistry();

            // First villager reserves emote_wave at (0, 0, 0) at t=10.0s
            Assert.True(registry.TryReserveEmote("emote_wave", 0f, 0f, 0f, nowTime: 10.0f, actorId: 1));

            // Duplicate emote_wave within 7.5m and 4.5s -> REJECTED
            Assert.False(registry.TryReserveEmote("emote_wave", 4.0f, 0f, 3.0f, nowTime: 11.5f, actorId: 2)); // dist = 5.0m <= 7.5m

            // Distinct emote within 7.5m and 4.5s -> ALLOWED
            Assert.True(registry.TryReserveEmote("emote_cheer", 2.0f, 0f, 1.0f, nowTime: 11.5f, actorId: 2));

            // Same emote_wave outside 7.5m (8.5m away) -> ALLOWED
            Assert.True(registry.TryReserveEmote("emote_wave", 8.5f, 0f, 0f, nowTime: 11.5f, actorId: 3));

            // Same emote_wave near origin AFTER 4.5s window expires (t=14.6s) -> ALLOWED
            Assert.True(registry.TryReserveEmote("emote_wave", 1.0f, 0f, 1.0f, nowTime: 14.6f, actorId: 4));

            // PickNonEchoEmote skips recently used emotes and selects an unblocked candidate
            string[] candidates = { "emote_wave", "emote_cheer", "emote_toast" };
            string? picked = registry.PickNonEchoEmote(candidates, startIndex: 0, x: 1.0f, y: 0f, z: 1.0f, nowTime: 15.0f, actorId: 5);
            Assert.Equal("emote_toast", picked);
        }

        // ==================================================================
        // 4. Deterministic Phase & Cadence Diversity (VikingVisualCloneFactory)
        // ==================================================================

        [Fact]
        public void VikingAnimDesyncMath_TwelveActorIdsProduceDistinctPhasesAndInRangeCadenceSpeeds()
        {
            var speeds = new List<float>(12);
            var offsets = new HashSet<int>();

            for (int actorId = 1; actorId <= 12; actorId++)
            {
                VikingAnimDesyncMath.ComputeDeterministicCadence(actorId, out float speed, out float offset);
                VikingAnimDesyncMath.ComputeDeterministicCadence(actorId, out float repeatSpeed, out float repeatOffset);

                // Strictly deterministic
                Assert.Equal(speed, repeatSpeed, 6);
                Assert.Equal(offset, repeatOffset, 6);

                // Strictly in [0.94, 1.06] and [0, 1)
                Assert.InRange(speed, 0.94f, 1.06f);
                Assert.InRange(offset, 0.0f, 1.0f);

                speeds.Add(speed);
                offsets.Add((int)MathF.Round(offset * 10000f));
            }

            Assert.Equal(12, offsets.Count);
            Assert.True(speeds.Max() - speeds.Min() >= 0.04f, $"Expected meaningful cadence spread across 12 actors, got min={speeds.Min():0.000}, max={speeds.Max():0.000}.");
        }

        // ==================================================================
        // 5. Mono.Cecil Static Audit for Human-Parity AI & Crowd Wiring
        // ==================================================================

        [Fact]
        public void CecilAudit_HumanParityAiCrowdAvoidanceAndAnimDesyncWiring()
        {
            using var modAssembly = LoadModAssembly();

            // 1. VikingVisualCloneFactory exposes BaseAnimSpeed, CycleOffset01, calls Animator.Play/Update & 4-arg SetFloat
            TypeDefinition? factoryType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.VikingVisualCloneFactory");
            Assert.NotNull(factoryType);
            TypeDefinition? cloneVisualType = factoryType!.NestedTypes.FirstOrDefault(t => t.Name == "ClonedVikingVisual");
            Assert.NotNull(cloneVisualType);
            Assert.Contains(cloneVisualType!.Fields, f => f.Name == "BaseAnimSpeed");
            Assert.Contains(cloneVisualType.Fields, f => f.Name == "CycleOffset01");

            MethodDefinition updateLoco = GetMethod(factoryType, "UpdateLocomotion");
            bool usesDampedSetFloat = updateLoco.Body.Instructions.Any(i =>
                i.Operand is MethodReference mr &&
                mr.DeclaringType?.Name == "Animator" &&
                mr.Name == "SetFloat" &&
                mr.Parameters.Count == 4);
            Assert.True(usesDampedSetFloat, "VikingVisualCloneFactory.UpdateLocomotion must damp Animator float parameters via 4-arg SetFloat.");

            MethodDefinition tryCreateClone = GetMethod(factoryType, "TryCreateRealVikingClone");
            Assert.True(CallsMethod(tryCreateClone, "Animator", "Play"));
            Assert.True(CallsMethod(tryCreateClone, "Animator", "Update"));
            Assert.True(CallsMethod(tryCreateClone, "Animator", "set_speed"));

            // Variant 2 no longer equips bright blue ArmorTrollLeatherChest / HelmetTrollLeather
            MethodDefinition factoryCctor = GetMethod(factoryType, ".cctor");
            HashSet<string> factoryCctorStrings = CollectStringLiterals(factoryCctor);
            Assert.DoesNotContain("ArmorTrollLeatherChest", factoryCctorStrings);
            Assert.DoesNotContain("HelmetTrollLeather", factoryCctorStrings);

            // 2. PropHuntBotController & GuessWhoNpcController wire predictive crowd avoidance & anti-echo registry
            TypeDefinition? botCtrlType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.PropHuntBotController");
            TypeDefinition? gwNpcType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.GuessWhoNpcController");
            Assert.NotNull(botCtrlType);
            Assert.NotNull(gwNpcType);

            Assert.True(CallsMethod(GetMethod(botCtrlType!, "AdvanceGroundedOrSkyAgent"), "GroundedBotNavMath", "ComputePredictiveCrowdAvoidanceSteer"));
            Assert.True(CallsMethod(GetMethod(botCtrlType!, "AdvanceGroundedOrSkyAgent"), "GuessWhoNpcController", "PushOutOfGreatHallBlockedFootprint"));
            Assert.True(CallsMethod(GetMethod(botCtrlType!, "TickClientVisuals"), "SpatialEmoteAntiEchoRegistry", "PickNonEchoEmote"));
            Assert.True(CallsMethod(GetMethod(gwNpcType!, "TickClient"), "SpatialEmoteAntiEchoRegistry", "PickNonEchoEmote"));

            // 3. DisguiseVisualController gates TickWeatherFootprints off for GuessWho (UsesVillagerDisguise)
            TypeDefinition? disguiseType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.DisguiseVisualController");
            Assert.NotNull(disguiseType);
            Assert.True(CallsMethod(GetMethod(disguiseType!, "TickWeatherFootprints"), "MatchModeExtensions", "UsesVillagerDisguise"));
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
    }
}
