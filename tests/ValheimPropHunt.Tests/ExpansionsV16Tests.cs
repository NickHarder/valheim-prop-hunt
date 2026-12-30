#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public sealed class ExpansionsV16Tests
    {
        // ------------------------------------------------------------------
        // 1. GuessWhoSimulation v2 Crowd Realism & Non-Omniscient Suspicion
        // ------------------------------------------------------------------

        [Fact]
        public void GuessWhoSimulation_V2Crowd_ActivatesInspectTaskAndJogBurstCadence()
        {
            var waypoints = new List<GuessWhoVec3>(16);
            for (int gx = 0; gx < 4; gx++)
            {
                for (int gz = 0; gz < 4; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 2.5f, 5600.0f, gz * 2.5f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(
                floorWaypoints: waypoints,
                npcCount: 30,
                hiderPlayerIds: new[] { 70001L },
                tasksPerHider: 3,
                seed: 2026);

            bool sawInspectTask = false;
            bool sawJogBurst = false;
            bool sawJogBurstSpeed = false;

            float now = 0f;
            for (int step = 0; step < 300; step++)
            {
                now += 0.2f;
                sim.Tick(0.2f, now);

                for (int i = 0; i < sim.Npcs.Count; i++)
                {
                    GuessWhoNpcState npc = sim.Npcs[i];
                    if (npc.AnimState == GuessWhoNpcAnimState.InspectTask)
                    {
                        sawInspectTask = true;
                    }
                    else if (npc.AnimState == GuessWhoNpcAnimState.JogBurst)
                    {
                        sawJogBurst = true;
                        if (npc.CurrentSpeed >= GuessWhoSimulation.JogBurstSpeed - 0.05f)
                        {
                            sawJogBurstSpeed = true;
                        }
                    }
                }
            }

            Assert.True(sawInspectTask, "Expected GuessWhoSimulation v2 crowd NPCs to trigger fake Rune-Touch InspectTask state.");
            Assert.True(sawJogBurst, "Expected GuessWhoSimulation v2 crowd NPCs to trigger human-like JogBurst state.");
            Assert.True(sawJogBurstSpeed, "Expected JogBurst NPCs to move at GuessWhoSimulation.JogBurstSpeed (4.8 m/s).");
        }

        [Fact]
        public void GuessWhoSimulation_V2Crowd_FormsSocialChatClustersAndExitsCleanly()
        {
            // Tight 3x3 grid (1.5m spacing) guarantees idle villagers are within SocialClusterRangeMeters (2.4m).
            var waypoints = new List<GuessWhoVec3>(9);
            for (int gx = 0; gx < 3; gx++)
            {
                for (int gz = 0; gz < 3; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 1.5f, 5600.0f, gz * 1.5f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(
                floorWaypoints: waypoints,
                npcCount: 24,
                hiderPlayerIds: new[] { 70002L },
                tasksPerHider: 3,
                seed: 4242);

            int maxSimultaneousSocialChat = 0;
            byte sampleClusterNpcId = 0;
            float clusterFormedTime = 0f;

            float now = 0f;
            for (int step = 0; step < 30; step++)
            {
                now += 0.2f;
                sim.Tick(0.2f, now);

                int currentSocial = 0;
                for (int i = 0; i < sim.Npcs.Count; i++)
                {
                    if (sim.Npcs[i].AnimState == GuessWhoNpcAnimState.SocialChat)
                    {
                        currentSocial++;
                        if (sampleClusterNpcId == 0)
                        {
                            sampleClusterNpcId = sim.Npcs[i].Id;
                            clusterFormedTime = now;
                        }
                    }
                }

                if (currentSocial > maxSimultaneousSocialChat)
                {
                    maxSimultaneousSocialChat = currentSocial;
                }
            }

            Assert.True(
                maxSimultaneousSocialChat >= 2,
                $"Expected at least 2 NPCs to form a SocialChat cluster simultaneously, observed max={maxSimultaneousSocialChat}.");
            Assert.NotEqual((byte)0, sampleClusterNpcId);

            // Advance past SocialChatMaxSec (7.0s) and confirm the clustered NPC exits SocialChat cleanly.
            GuessWhoNpcState clusteredNpc = sim.Npcs.First(n => n.Id == sampleClusterNpcId);
            while (now < clusterFormedTime + 8.0f)
            {
                now += 0.2f;
                sim.Tick(0.2f, now);
            }

            Assert.NotEqual(GuessWhoNpcAnimState.SocialChat, clusteredNpc.AnimState);
        }

        [Fact]
        public void GuessWhoSimulation_V2Crowd_ReactsToSeekerProximityWithGazeAndStepAside()
        {
            var waypoints = new List<GuessWhoVec3>(25);
            for (int gx = 0; gx < 5; gx++)
            {
                for (int gz = 0; gz < 5; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 4.0f, 5600.0f, gz * 4.0f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(
                floorWaypoints: waypoints,
                npcCount: 24,
                hiderPlayerIds: new[] { 70003L },
                tasksPerHider: 3,
                seed: 777);

            var arenaCenter = new GuessWhoVec3(8.0f, 5600.0f, 8.0f);
            GuessWhoNpcState npc = sim.Npcs
                .OrderBy(n => n.Position.HorizontalDistanceSq(arenaCenter))
                .First();

            // 1. Reactive Gaze within 5.0m (> 1.8m): Idle NPC turns smoothly toward Seeker due East (90 deg).
            npc.Position = arenaCenter;
            npc.AnimState = GuessWhoNpcAnimState.Idle;
            npc.StateTimer = 5.0f;
            npc.YawDeg = 0.0f;

            var seekerGazePos = new GuessWhoVec3(arenaCenter.X + 3.2f, arenaCenter.Y, arenaCenter.Z);
            sim.Tick(0.2f, 0.2f, new[] { seekerGazePos });

            Assert.InRange(npc.YawDeg, 15.0f, 90.5f);

            // 2. Step-Aside within 1.8m: crowding Seeker triggers polite side/away step-aside into Walk.
            GuessWhoVec3 beforeStepPos = npc.Position;
            var seekerClosePos = new GuessWhoVec3(beforeStepPos.X + 0.75f, beforeStepPos.Y, beforeStepPos.Z);
            sim.Tick(0.2f, 0.4f, new[] { seekerClosePos });

            Assert.True(
                npc.Position.HorizontalDistance(beforeStepPos) > 0.25f,
                "Expected NPC within 1.8m of Seeker to step aside.");
            Assert.True(
                npc.Position.HorizontalDistance(seekerClosePos) > 0.75f,
                "Expected NPC step-aside to increase distance from the crowding Seeker.");
            Assert.Equal(GuessWhoNpcAnimState.Walk, npc.AnimState);
        }

        [Fact]
        public void GuessWhoSimulation_V2Suspicion_NonOmniscientEvaluatorSelectsAcrossBothNpcsAndHiders()
        {
            const long hiderId = 90001L;
            var waypoints = new List<GuessWhoVec3>(36);
            for (int gx = 0; gx < 6; gx++)
            {
                for (int gz = 0; gz < 6; gz++)
                {
                    waypoints.Add(new GuessWhoVec3(gx * 4.0f, 5600.0f, gz * 4.0f));
                }
            }

            var sim = new GuessWhoSimulation();
            sim.Initialize(
                floorWaypoints: waypoints,
                npcCount: 24,
                hiderPlayerIds: new[] { hiderId },
                tasksPerHider: 3,
                seed: 1600);

            // Cluster 23 calm NPCs together at (10, 5600, 10) while placing NPC[0] isolated & sprinting at (18, 5600, 18).
            var crowdCenter = new GuessWhoVec3(10.0f, 5600.0f, 10.0f);
            for (int i = 1; i < sim.Npcs.Count; i++)
            {
                sim.Npcs[i].Position = new GuessWhoVec3(
                    crowdCenter.X + (i % 3) * 0.4f,
                    crowdCenter.Y,
                    crowdCenter.Z + (i / 3) * 0.2f);
                sim.Npcs[i].AnimState = GuessWhoNpcAnimState.Idle;
                sim.Npcs[i].CurrentSpeed = 0f;
            }

            GuessWhoNpcState suspiciousNpc = sim.Npcs[0];
            suspiciousNpc.Position = new GuessWhoVec3(18.0f, 5600.0f, 18.0f);
            suspiciousNpc.AnimState = GuessWhoNpcAnimState.JogBurst;
            suspiciousNpc.CurrentSpeed = 5.4f;

            var seekerPos = new GuessWhoVec3(14.0f, 5600.0f, 14.0f);

            // Case A: Real Hider blends calmly inside the crowd -> AI Seeker picks the suspicious innocent NPC (non-omniscient!).
            var blendedHiderPos = new GuessWhoVec3(10.2f, 5600.0f, 10.1f);
            bool foundNpc = sim.EvaluateSeekerSuspicionTarget(
                seekerPos,
                visionRange: 15.0f,
                humanHiders: new[] { (hiderId, blendedHiderPos, 0.2f) },
                nowTime: 10.0f,
                out bool isNpcTargetA,
                out byte npcIdA,
                out long hiderIdA,
                out GuessWhoVec3 targetPosA);

            Assert.True(foundNpc);
            Assert.True(isNpcTargetA);
            Assert.Equal(suspiciousNpc.Id, npcIdA);
            Assert.Equal(0L, hiderIdA);
            Assert.True(targetPosA.HorizontalDistance(suspiciousNpc.Position) < 0.01f);

            // Case B: After wrong-hit clearing that NPC, a calm blended crowd produces no suspect.
            sim.MarkNpcClearedForAiSeeker(suspiciousNpc.Id, nowTime: 10.0f, durationSec: 10.0f);
            bool foundAfterClear = sim.EvaluateSeekerSuspicionTarget(
                seekerPos,
                visionRange: 15.0f,
                humanHiders: new[] { (hiderId, blendedHiderPos, 0.2f) },
                nowTime: 11.0f,
                out _,
                out _,
                out _,
                out _);
            Assert.False(foundAfterClear);

            // Case C: Real Hider sprints suspiciously in isolation -> AI Seeker locks onto the Hider!
            var sprintingHiderPos = new GuessWhoVec3(18.5f, 5600.0f, 10.0f);
            bool foundHider = sim.EvaluateSeekerSuspicionTarget(
                seekerPos,
                visionRange: 15.0f,
                humanHiders: new[] { (hiderId, sprintingHiderPos, 6.2f) },
                nowTime: 11.0f,
                out bool isNpcTargetC,
                out byte npcIdC,
                out long hiderIdC,
                out GuessWhoVec3 targetPosC);

            Assert.True(foundHider);
            Assert.False(isNpcTargetC);
            Assert.Equal((byte)0, npcIdC);
            Assert.Equal(hiderId, hiderIdC);
            Assert.True(targetPosC.HorizontalDistance(sprintingHiderPos) < 0.01f);
        }

        // ------------------------------------------------------------------
        // 2. PropHuntBalanceConfig v1.6.0 JSON Round-Trip & Sanitization
        // ------------------------------------------------------------------

        [Fact]
        public void PropHuntBalanceConfig_V16Fields_RoundTripSanitizeAndCompressDeterministically()
        {
            try
            {
                PropHuntBalanceConfig.ResetToDefaults(saveToDisk: false, out _);

                var custom = new PropHuntBalanceData
                {
                    SchemaVersion = 2,
                    WispHuntBotVisionRange = 7.25f,
                    FogBotVisionRange = 8.5f,
                    GuessWhoNpcJogChance = 0.22f,
                    GuessWhoNpcSocialClusterChance = 0.35f,
                    GuessWhoNpcFakeTaskChance = 0.30f,
                    FootprintLifetimeSec = 5.25f,
                    HearthDryRadiusMeters = 6.5f,
                    MirageSwapCooldownSec = 24.0f,
                    BeehiveDistractionDurationSec = 4.25f,
                    WardBellCooldownSec = 45.0f,
                    WardBellRadiusMeters = 14.5f,
                    WardBellForsakenGrant = 42.0f
                };

                // 1. JSON round-trip
                string json = PropHuntBalanceConfig.SerializeToJson(custom);
                Assert.False(string.IsNullOrWhiteSpace(json));
                Assert.True(PropHuntBalanceConfig.TryDeserializeFromJson(json, out PropHuntBalanceData decoded, out string parseError));
                Assert.Equal(string.Empty, parseError);

                Assert.Equal(custom.WispHuntBotVisionRange, decoded.WispHuntBotVisionRange, 3);
                Assert.Equal(custom.FogBotVisionRange, decoded.FogBotVisionRange, 3);
                Assert.Equal(custom.GuessWhoNpcJogChance, decoded.GuessWhoNpcJogChance, 3);
                Assert.Equal(custom.GuessWhoNpcSocialClusterChance, decoded.GuessWhoNpcSocialClusterChance, 3);
                Assert.Equal(custom.GuessWhoNpcFakeTaskChance, decoded.GuessWhoNpcFakeTaskChance, 3);
                Assert.Equal(custom.FootprintLifetimeSec, decoded.FootprintLifetimeSec, 3);
                Assert.Equal(custom.HearthDryRadiusMeters, decoded.HearthDryRadiusMeters, 3);
                Assert.Equal(custom.MirageSwapCooldownSec, decoded.MirageSwapCooldownSec, 3);
                Assert.Equal(custom.BeehiveDistractionDurationSec, decoded.BeehiveDistractionDurationSec, 3);
                Assert.Equal(custom.WardBellCooldownSec, decoded.WardBellCooldownSec, 3);
                Assert.Equal(custom.WardBellRadiusMeters, decoded.WardBellRadiusMeters, 3);
                Assert.Equal(custom.WardBellForsakenGrant, decoded.WardBellForsakenGrant, 3);

                // 2. Clone preserves all v1.6 fields
                PropHuntBalanceData cloned = custom.Clone();
                Assert.Equal(custom.FootprintLifetimeSec, cloned.FootprintLifetimeSec, 3);
                Assert.Equal(custom.HearthDryRadiusMeters, cloned.HearthDryRadiusMeters, 3);
                Assert.Equal(custom.MirageSwapCooldownSec, cloned.MirageSwapCooldownSec, 3);
                Assert.Equal(custom.BeehiveDistractionDurationSec, cloned.BeehiveDistractionDurationSec, 3);
                Assert.Equal(custom.WardBellCooldownSec, cloned.WardBellCooldownSec, 3);
                Assert.Equal(custom.WardBellRadiusMeters, cloned.WardBellRadiusMeters, 3);
                Assert.Equal(custom.WardBellForsakenGrant, cloned.WardBellForsakenGrant, 3);
                Assert.Equal(custom.WispHuntBotVisionRange, cloned.WispHuntBotVisionRange, 3);
                Assert.Equal(custom.FogBotVisionRange, cloned.FogBotVisionRange, 3);

                // 3. Sanitization clamps NaN, Infinity, negative, and out-of-range values safely
                var dirty = new PropHuntBalanceData
                {
                    WispHuntBotVisionRange = float.NaN,
                    FogBotVisionRange = 999.0f,
                    GuessWhoNpcJogChance = -0.5f,
                    GuessWhoNpcSocialClusterChance = 5.0f,
                    GuessWhoNpcFakeTaskChance = float.PositiveInfinity,
                    FootprintLifetimeSec = -2.0f,
                    HearthDryRadiusMeters = 100.0f,
                    MirageSwapCooldownSec = float.NegativeInfinity,
                    BeehiveDistractionDurationSec = 0.01f,
                    WardBellCooldownSec = 999.0f,
                    WardBellRadiusMeters = 0.5f,
                    WardBellForsakenGrant = 250.0f
                };

                PropHuntBalanceData clean = PropHuntBalanceConfig.Sanitize(dirty);
                Assert.Equal(5.5f, clean.WispHuntBotVisionRange, 3);
                Assert.Equal(25.0f, clean.FogBotVisionRange, 3);
                Assert.Equal(0.0f, clean.GuessWhoNpcJogChance, 3);
                Assert.Equal(0.85f, clean.GuessWhoNpcSocialClusterChance, 3);
                Assert.Equal(0.22f, clean.GuessWhoNpcFakeTaskChance, 3);
                Assert.Equal(0.5f, clean.FootprintLifetimeSec, 3);
                Assert.Equal(15.0f, clean.HearthDryRadiusMeters, 3);
                Assert.Equal(18.0f, clean.MirageSwapCooldownSec, 3);
                Assert.Equal(0.5f, clean.BeehiveDistractionDurationSec, 3);
                Assert.Equal(180.0f, clean.WardBellCooldownSec, 3);
                Assert.Equal(3.0f, clean.WardBellRadiusMeters, 3);
                Assert.Equal(100.0f, clean.WardBellForsakenGrant, 3);

                // 4. Compressed DeflateStream sync preserves v1.6 fields
                byte[] compressed = PropHuntBalanceConfig.ToCompressedBytes(custom);
                Assert.True(PropHuntBalanceConfig.ApplyCompressedBytes(compressed));
                Assert.Equal(custom.FootprintLifetimeSec, PropHuntBalanceConfig.Current.FootprintLifetimeSec, 3);
                Assert.Equal(custom.HearthDryRadiusMeters, PropHuntBalanceConfig.Current.HearthDryRadiusMeters, 3);
                Assert.Equal(custom.MirageSwapCooldownSec, PropHuntBalanceConfig.Current.MirageSwapCooldownSec, 3);
                Assert.Equal(custom.BeehiveDistractionDurationSec, PropHuntBalanceConfig.Current.BeehiveDistractionDurationSec, 3);
                Assert.Equal(custom.WardBellCooldownSec, PropHuntBalanceConfig.Current.WardBellCooldownSec, 3);
                Assert.Equal(custom.WispHuntBotVisionRange, PropHuntBalanceConfig.Current.WispHuntBotVisionRange, 3);
                Assert.Equal(custom.FogBotVisionRange, PropHuntBalanceConfig.Current.FogBotVisionRange, 3);
            }
            finally
            {
                PropHuntBalanceConfig.ResetToDefaults(saveToDisk: false, out _);
            }
        }

        // ------------------------------------------------------------------
        // 3. PartyHubBridge Pure-BCL AppDomain Registration & Event Bus
        // ------------------------------------------------------------------

        [Fact]
        public void PartyHubBridge_RegisterInvokePublishAndUnregister_WorkWithPureBclTypes()
        {
            object? priorProviders = AppDomain.CurrentDomain.GetData(PartyHubBridge.ProvidersKey);
            object? priorListeners = AppDomain.CurrentDomain.GetData(PartyHubBridge.RoundCompletedKey);

            try
            {
                AppDomain.CurrentDomain.SetData(PartyHubBridge.ProvidersKey, null);
                AppDomain.CurrentDomain.SetData(PartyHubBridge.RoundCompletedKey, null);

                bool activeFlag = false;
                string? startedSubMode = null;
                string? stoppedReason = null;

                PartyHubBridge.Register(
                    displayName: "Prop Hunt",
                    version: "1.6.0",
                    menuKey: "F4",
                    subModes: new[] { "Standard", "GuessWho", "WispHunt" },
                    getArenas: () => new[] { "TavernCourtyard", "VikingMeadhall" },
                    startLegServer: args =>
                    {
                        startedSubMode = args.TryGetValue("SubMode", out object? m) ? m?.ToString() : null;
                        activeFlag = true;
                        return true;
                    },
                    stopLegServer: reason =>
                    {
                        stoppedReason = reason;
                        activeFlag = false;
                    },
                    isActive: () => activeFlag);

                // Verify pure-BCL provider dictionary registration
                var providers = AppDomain.CurrentDomain.GetData(PartyHubBridge.ProvidersKey)
                    as ConcurrentDictionary<string, IDictionary<string, object>>;
                Assert.NotNull(providers);
                Assert.True(providers!.TryGetValue(PartyHubBridge.ModId, out IDictionary<string, object>? entry));
                Assert.NotNull(entry);

                Assert.Equal("PropHunt", entry!["ModId"]);
                Assert.Equal("Prop Hunt", entry["DisplayName"]);
                Assert.Equal("1.6.0", entry["Version"]);
                Assert.Equal("F4", entry["MenuKey"]);
                Assert.Equal(new[] { "Standard", "GuessWho", "WispHunt" }, (string[])entry["SubModes"]);

                // Invoke all registered provider delegates
                var getArenas = Assert.IsType<Func<string[]>>(entry["GetArenas"]);
                var startLeg = Assert.IsType<Func<IDictionary<string, object>, bool>>(entry["StartLegServer"]);
                var stopLeg = Assert.IsType<Action<string>>(entry["StopLegServer"]);
                var isActive = Assert.IsType<Func<bool>>(entry["IsActive"]);

                Assert.Equal(new[] { "TavernCourtyard", "VikingMeadhall" }, getArenas());
                Assert.False(isActive());

                bool started = startLeg(new Dictionary<string, object> { ["SubMode"] = "GuessWho", ["Rounds"] = 2 });
                Assert.True(started);
                Assert.Equal("GuessWho", startedSubMode);
                Assert.True(isActive());

                stopLeg("PlaylistRotate");
                Assert.Equal("PlaylistRotate", stoppedReason);
                Assert.False(isActive());

                // Verify PublishRoundCompleted delivery & subscriber exception isolation
                IDictionary<string, object>? receivedByHealthyListener = null;
                var listeners = new List<Action<IDictionary<string, object>>>
                {
                    _ => throw new InvalidOperationException("Simulated faulty subscriber"),
                    summary => receivedByHealthyListener = summary
                };
                AppDomain.CurrentDomain.SetData(PartyHubBridge.RoundCompletedKey, listeners);

                IDictionary<string, object> player1 = PartyHubBridge.BuildPlayerEntry(
                    steamId: "Steam_76561198000000001",
                    displayName: "Bjorn",
                    wonRound: true,
                    placement: 1,
                    rawScore: 145.5f,
                    isMvp: true,
                    mvpTitle: "Crowd Impostor");
                IDictionary<string, object> playerNan = PartyHubBridge.BuildPlayerEntry(
                    steamId: "Steam_76561198000000002",
                    displayName: "Astrid",
                    wonRound: false,
                    placement: -2,
                    rawScore: float.NaN,
                    isMvp: false);

                Assert.Equal(0, playerNan["Placement"]);
                Assert.Equal(0f, (float)playerNan["RawScore"], 3);

                IDictionary<string, object> payload = PartyHubBridge.BuildRoundCompletedPayload(
                    subMode: "GuessWho",
                    arena: "TavernCourtyard",
                    roundIndex: 2,
                    targetRounds: 2,
                    isLegComplete: true,
                    humanPlayers: new List<IDictionary<string, object>> { player1, playerNan });

                PartyHubBridge.PublishRoundCompleted(payload);

                Assert.NotNull(receivedByHealthyListener);
                Assert.Equal("PropHunt", receivedByHealthyListener!["ModId"]);
                Assert.Equal("GuessWho", receivedByHealthyListener["SubMode"]);
                Assert.Equal("TavernCourtyard", receivedByHealthyListener["Arena"]);
                Assert.Equal(2, receivedByHealthyListener["RoundIndex"]);
                Assert.Equal(true, receivedByHealthyListener["IsLegComplete"]);

                // Verify Unregister removes PropHunt while leaving sibling mod providers untouched
                providers["TTT"] = new Dictionary<string, object> { ["ModId"] = "TTT" };
                PartyHubBridge.Unregister();
                Assert.False(providers.ContainsKey(PartyHubBridge.ModId));
                Assert.True(providers.ContainsKey("TTT"));
            }
            finally
            {
                AppDomain.CurrentDomain.SetData(PartyHubBridge.ProvidersKey, priorProviders);
                AppDomain.CurrentDomain.SetData(PartyHubBridge.RoundCompletedKey, priorListeners);
            }
        }

        // ------------------------------------------------------------------
        // 4. Mono.Cecil 0.11.6 Static Valheim 1.0 Audits on ValheimPropHunt.dll
        // ------------------------------------------------------------------

        [Fact]
        public void CecilAudit_DvergrWardBellInteractable_ImplementsAllThreeHoverableMethods()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });

            TypeDefinition? bellType = CollectAllTypes(modAssembly.MainModule)
                .FirstOrDefault(t => string.Equals(t.Name, "DvergrWardBellInteractable", StringComparison.Ordinal));
            Assert.NotNull(bellType);

            bool implementsHoverable = bellType!.Interfaces.Any(i =>
                string.Equals(i.InterfaceType.Name, "Hoverable", StringComparison.Ordinal));
            Assert.True(implementsHoverable, "DvergrWardBellInteractable must implement Valheim 1.0 Hoverable.");

            AssertImplementsThreeHoverableMethods(bellType);

            // Also verify EVERY Hoverable implementation in ValheimPropHunt.dll complies with Valheim 1.0's 3-method contract.
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                if (type.IsInterface)
                {
                    continue;
                }

                if (type.Interfaces.Any(i => string.Equals(i.InterfaceType.Name, "Hoverable", StringComparison.Ordinal)))
                {
                    AssertImplementsThreeHoverableMethods(type);
                }
            }
        }

        [Fact]
        public void CecilAudit_SkyArenaPathfindingPatches_TargetsValidPathfindingMethodsInAssemblyValheim()
        {
            var (modPath, managedDir) = LocateArtifacts();
            string valheimDll = Path.Combine(managedDir, "assembly_valheim.dll");
            Assert.True(File.Exists(valheimDll), $"assembly_valheim.dll not found at '{valheimDll}'.");

            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });
            using var valheimAssembly = AssemblyDefinition.ReadAssembly(valheimDll, new ReaderParameters { ReadSymbols = false });

            TypeDefinition? patchType = CollectAllTypes(modAssembly.MainModule)
                .FirstOrDefault(t => string.Equals(t.Name, "SkyArenaPathfindingPatches", StringComparison.Ordinal));
            Assert.NotNull(patchType);

            TypeDefinition? pathfindingType = valheimAssembly.MainModule.GetType("Pathfinding");
            Assert.NotNull(pathfindingType);

            // Verify assembly_valheim.dll Pathfinding defines GetTilePos(Vector3Int) and IsUnderTerrain(Vector3)
            MethodDefinition? valheimGetTilePos = pathfindingType!.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "GetTilePos", StringComparison.Ordinal) &&
                m.Parameters.Count == 1 &&
                string.Equals(m.Parameters[0].ParameterType.Name, "Vector3Int", StringComparison.Ordinal));
            Assert.NotNull(valheimGetTilePos);

            MethodDefinition? valheimIsUnderTerrain = pathfindingType.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "IsUnderTerrain", StringComparison.Ordinal) &&
                m.Parameters.Count == 1 &&
                string.Equals(m.Parameters[0].ParameterType.Name, "Vector3", StringComparison.Ordinal));
            Assert.NotNull(valheimIsUnderTerrain);

            // Verify SkyArenaPathfindingPatches declares HarmonyPatch attributes targeting both methods
            var targetedNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (MethodDefinition method in patchType!.Methods)
            {
                foreach (CustomAttribute attr in method.CustomAttributes)
                {
                    if (!string.Equals(attr.AttributeType.FullName, "HarmonyLib.HarmonyPatch", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (CustomAttributeArgument arg in attr.ConstructorArguments)
                    {
                        if (arg.Value is string s && !string.IsNullOrEmpty(s))
                        {
                            targetedNames.Add(s);
                        }
                    }
                }
            }

            Assert.Contains("GetTilePos", targetedNames);
            Assert.Contains("IsUnderTerrain", targetedNames);
        }

        [Fact]
        public void CecilAudit_PropSampler_GuardsAgainstGuessWhoMode()
        {
            string repoRoot = FindRepoRoot();
            string propSamplerPath = Path.Combine(repoRoot, "src", "ValheimPropHunt", "Disguise", "PropSampler.cs");
            Assert.True(File.Exists(propSamplerPath), $"Missing {propSamplerPath}");

            string propSamplerSource = File.ReadAllText(propSamplerPath);
            Assert.Contains("MatchMode.GuessWho", propSamplerSource, StringComparison.Ordinal);

            var (modPath, _) = LocateArtifacts();
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });

            TypeDefinition? samplerType = modAssembly.MainModule.GetType("ValheimPropHunt.Disguise.PropSampler");
            Assert.NotNull(samplerType);

            int guessWhoEnumValue = (int)MatchMode.GuessWho;
            bool ilReferencesGuessWhoConstant = false;
            foreach (MethodDefinition method in samplerType!.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                foreach (Instruction instr in method.Body.Instructions)
                {
                    if (TryReadInt32Constant(instr, out int literal) && literal == guessWhoEnumValue)
                    {
                        ilReferencesGuessWhoConstant = true;
                        break;
                    }
                }

                if (ilReferencesGuessWhoConstant)
                {
                    break;
                }
            }

            Assert.True(
                ilReferencesGuessWhoConstant,
                $"Expected compiled PropSampler IL to guard against MatchMode.GuessWho ({guessWhoEnumValue}).");
        }

        [Fact]
        public void CecilAudit_CompiledAssembly_NeverCallsTimeSetTimeScaleOrZNetIsDedicated()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });

            var violations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is not MethodReference mr)
                        {
                            continue;
                        }

                        if (string.Equals(mr.DeclaringType?.Name, "Time", StringComparison.Ordinal) &&
                            string.Equals(mr.Name, "set_timeScale", StringComparison.Ordinal))
                        {
                            violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} -> {mr.FullName} (multiplayer desync hazard)");
                        }

                        if (string.Equals(mr.DeclaringType?.Name, "ZNet", StringComparison.Ordinal) &&
                            string.Equals(mr.Name, "IsDedicated", StringComparison.Ordinal))
                        {
                            violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} -> {mr.FullName} (use ZNet.IsServer / GUIManager.IsHeadless)");
                        }
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                "Forbidden Time.set_timeScale or ZNet.IsDedicated calls detected in ValheimPropHunt.dll:\n" +
                string.Join("\n", violations));
        }

        // ------------------------------------------------------------------
        // 5. v1.6.1 PartyHub Multi-Round Auto-Chain & Minimap.CenterMap Hook
        // ------------------------------------------------------------------

        [Theory]
        [InlineData(true, 0, 2, false, false, true)]
        [InlineData(true, 1, 2, false, false, true)]
        [InlineData(true, 1, 3, false, false, true)]
        [InlineData(true, 2, 2, false, false, false)]
        [InlineData(true, 2, 2, true, false, false)]
        [InlineData(true, 1, 2, false, true, false)]
        [InlineData(false, 0, 1, true, false, true)]
        [InlineData(false, 0, 1, false, false, false)]
        [InlineData(false, 0, 1, true, true, false)]
        public void ShouldAutoChainNextRound_HandlesPartyHubMultiRoundLegsIndependentlyOfAutoChainConfig(
            bool partyHubLegActive,
            int completedRounds,
            int targetRounds,
            bool autoChainRounds,
            bool explicitStopRequested,
            bool expected)
        {
            bool actual = MatchSessionEngine.ShouldAutoChainNextRound(
                partyHubLegActive,
                completedRounds,
                targetRounds,
                autoChainRounds,
                explicitStopRequested);

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void CecilAudit_MatchStateMachine_ExposesPartyHubLegAutoChainHelpers()
        {
            var (modPath, _) = LocateArtifacts();
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });

            TypeDefinition? smType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(smType);

            MethodDefinition? helper = smType!.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "ShouldAutoChainNextRound", StringComparison.Ordinal) &&
                m.IsStatic &&
                m.Parameters.Count == 5 &&
                string.Equals(m.ReturnType.FullName, "System.Boolean", StringComparison.Ordinal));
            Assert.NotNull(helper);

            PropertyDefinition? activeProp = smType.Properties.FirstOrDefault(p =>
                string.Equals(p.Name, "IsPartyHubLegOrStartActive", StringComparison.Ordinal));
            Assert.NotNull(activeProp);
            Assert.NotNull(activeProp!.GetMethod);
            Assert.Equal("System.Boolean", activeProp.PropertyType.FullName);
        }

        [Fact]
        public void CecilAudit_PropHuntTacticalRadar_TargetsValidMinimapCenterMapInAssemblyValheim()
        {
            var (modPath, managedDir) = LocateArtifacts();
            string valheimDll = Path.Combine(managedDir, "assembly_valheim.dll");
            Assert.True(File.Exists(valheimDll), $"assembly_valheim.dll not found at '{valheimDll}'.");

            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, new ReaderParameters { ReadSymbols = false });
            using var valheimAssembly = AssemblyDefinition.ReadAssembly(valheimDll, new ReaderParameters { ReadSymbols = false });

            TypeDefinition? minimapType = valheimAssembly.MainModule.GetType("Minimap");
            Assert.NotNull(minimapType);

            MethodDefinition? valheimCenterMap = minimapType!.Methods.FirstOrDefault(m =>
                string.Equals(m.Name, "CenterMap", StringComparison.Ordinal) &&
                m.Parameters.Count == 1 &&
                string.Equals(m.Parameters[0].ParameterType.Name, "Vector3", StringComparison.Ordinal));
            Assert.NotNull(valheimCenterMap);

            TypeDefinition? radarType = modAssembly.MainModule.GetType("ValheimPropHunt.UI.PropHuntTacticalRadar");
            Assert.NotNull(radarType);

            bool foundCenterMapPatch = false;
            foreach (TypeDefinition nested in radarType!.NestedTypes)
            {
                bool targetsMinimapCenterMap = false;
                foreach (CustomAttribute attr in nested.CustomAttributes)
                {
                    if (!string.Equals(attr.AttributeType.FullName, "HarmonyLib.HarmonyPatch", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bool hasMinimapType = attr.ConstructorArguments.Any(a =>
                        a.Value is TypeReference tr && string.Equals(tr.Name, "Minimap", StringComparison.Ordinal));
                    bool hasCenterMapName = attr.ConstructorArguments.Any(a =>
                        a.Value is string s && string.Equals(s, "CenterMap", StringComparison.Ordinal));

                    if (hasMinimapType && hasCenterMapName)
                    {
                        targetsMinimapCenterMap = true;
                        break;
                    }
                }

                if (targetsMinimapCenterMap)
                {
                    bool hasPostfix = nested.Methods.Any(m =>
                        m.CustomAttributes.Any(a => string.Equals(a.AttributeType.FullName, "HarmonyLib.HarmonyPostfix", StringComparison.Ordinal)));
                    Assert.True(hasPostfix, $"Nested patch {nested.FullName} targeting Minimap.CenterMap must define a [HarmonyPostfix] method.");
                    foundCenterMapPatch = true;
                    break;
                }
            }

            Assert.True(
                foundCenterMapPatch,
                "Expected PropHuntTacticalRadar to define a nested [HarmonyPatch(typeof(Minimap), nameof(Minimap.CenterMap), ...)] postfix locking material/uvRect.");
        }

        // ------------------------------------------------------------------
        // Static Cecil Helpers (Zero System.Reflection of Game Assemblies)
        // ------------------------------------------------------------------

        private static void AssertImplementsThreeHoverableMethods(TypeDefinition type)
        {
            MethodDefinition? getHoverText = FindHoverableMethod(type, "GetHoverText");
            MethodDefinition? getHoverName = FindHoverableMethod(type, "GetHoverName");
            MethodDefinition? getHoverOffset = FindHoverableMethod(type, "GetHoverOffset");

            Assert.True(getHoverText != null, $"{type.FullName} is missing Hoverable.GetHoverText().");
            Assert.Equal("System.String", getHoverText!.ReturnType.FullName);
            Assert.Empty(getHoverText.Parameters);

            Assert.True(getHoverName != null, $"{type.FullName} is missing Hoverable.GetHoverName().");
            Assert.Equal("System.String", getHoverName!.ReturnType.FullName);
            Assert.Empty(getHoverName.Parameters);

            Assert.True(getHoverOffset != null, $"{type.FullName} is missing Valheim 1.0 Hoverable.GetHoverOffset() -> Single.");
            Assert.Equal("System.Single", getHoverOffset!.ReturnType.FullName);
            Assert.Empty(getHoverOffset.Parameters);
        }

        private static MethodDefinition? FindHoverableMethod(TypeDefinition type, string shortName)
        {
            return type.Methods.FirstOrDefault(m =>
                m.Parameters.Count == 0 &&
                (string.Equals(m.Name, shortName, StringComparison.Ordinal) ||
                 m.Name.EndsWith("." + shortName, StringComparison.Ordinal)));
        }

        private static bool TryReadInt32Constant(Instruction instr, out int value)
        {
            if (instr.OpCode == OpCodes.Ldc_I4 && instr.Operand is int i)
            {
                value = i;
                return true;
            }

            if (instr.OpCode == OpCodes.Ldc_I4_S && instr.Operand is sbyte sb)
            {
                value = sb;
                return true;
            }

            value = 0;
            return false;
        }

        private static IEnumerable<TypeDefinition> CollectAllTypes(ModuleDefinition module)
        {
            foreach (TypeDefinition t in module.Types)
            {
                foreach (TypeDefinition nested in WalkType(t))
                {
                    yield return nested;
                }
            }
        }

        private static IEnumerable<TypeDefinition> WalkType(TypeDefinition type)
        {
            yield return type;
            foreach (TypeDefinition nested in type.NestedTypes)
            {
                foreach (TypeDefinition child in WalkType(nested))
                {
                    yield return child;
                }
            }
        }

        private static (string ModPath, string ManagedDir) LocateArtifacts()
        {
            string repoRoot = FindRepoRoot();

            string? managedDir = Environment.GetEnvironmentVariable("MANAGED_DIR");
            if (string.IsNullOrWhiteSpace(managedDir) || !File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")))
            {
                string parentManaged = Path.GetFullPath(Path.Combine(repoRoot, "..", ".valheim-server", "valheim_server_Data", "Managed"));
                string localManaged = Path.GetFullPath(Path.Combine(repoRoot, ".valheim-server", "valheim_server_Data", "Managed"));

                if (File.Exists(Path.Combine(parentManaged, "assembly_valheim.dll")))
                {
                    managedDir = parentManaged;
                }
                else if (File.Exists(Path.Combine(localManaged, "assembly_valheim.dll")))
                {
                    managedDir = localManaged;
                }
            }

            Assert.True(
                !string.IsNullOrWhiteSpace(managedDir) && File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")),
                $"Valheim 1.0 ManagedDir not found. Set MANAGED_DIR or populate .valheim-server/valheim_server_Data/Managed. RepoRoot={repoRoot}");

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

            return (modPath!, managedDir!);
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
