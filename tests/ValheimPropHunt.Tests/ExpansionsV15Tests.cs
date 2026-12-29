#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public sealed class ExpansionsV15Tests
    {
        [Theory]
        [InlineData("GuessWho")]
        [InlineData("guess_who")]
        [InlineData("Guess Who")]
        [InlineData("villager")]
        [InlineData("crowd")]
        [InlineData("11")]
        public void PropCatalog_TryParseCompetitiveMode_ParsesGuessWhoAliasesAndNumber(string rawToken)
        {
            Assert.True(PropCatalog.TryParseCompetitiveMode(rawToken, out MatchMode parsed));
            Assert.Equal(MatchMode.GuessWho, parsed);

            string guessWhoDesc = PropCatalog.GetModeDescription(MatchMode.GuessWho);
            Assert.False(string.IsNullOrWhiteSpace(guessWhoDesc));

            foreach (MatchMode other in (MatchMode[])Enum.GetValues(typeof(MatchMode)))
            {
                if (other == MatchMode.GuessWho)
                {
                    continue;
                }

                string otherDesc = PropCatalog.GetModeDescription(other);
                Assert.NotEqual(guessWhoDesc.Trim(), otherDesc.Trim(), StringComparer.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void PropHuntBalanceConfig_JsonRoundTripClampingAndDeflateSync_WorkDeterministically()
        {
            try
            {
                PropHuntBalanceConfig.ResetToDefaults(saveToDisk: false, out _);

                var custom = new PropHuntBalanceData
                {
                    SchemaVersion = 1,
                    TackleDashDistance = 5.75f,
                    TackleLungeDurationSec = 0.18f,
                    TackleHitRadiusMeters = 4.1f,
                    TackleSlowMultiplier = 0.35f,
                    TacklePushForce = 16.5f,
                    MuninCampRadiusMeters = 3.5f,
                    MuninVisitDurationSec = 7.5f,
                    MuninSurvivalScoreBonus = 55f,
                    HuginBaitCooldownSec = 18.0f,
                    ForsakenHiderNearChargePerSec = 5.5f,
                    ForsakenSeekerPassiveChargePerSec = 2.25f,
                    ForsakenTauntChargeGain = 30f,
                    ForsakenHitChargeGain = 45f,
                    ForsakenTackleChargeGain = 40f,
                    EikthyrSpeedMultiplier = 1.32f,
                    BonemassWhiffMultiplier = 0.50f,
                    PortalCooldownSec = 15.0f,
                    PortalArrivalOffsetMeters = 3.0f,
                    MeadCooldownSec = 20.0f,
                    MeadBuffDurationSec = 10.0f,
                    LightfootJumpMultiplier = 1.60f,
                    RatatoskSpeedMultiplier = 1.25f,
                    FreezeTagThawRadiusMeters = 4.0f,
                    FreezeTagThawDurationSec = 2.5f,
                    MaxHiderSpeedMultiplier = 1.70f,
                    BotSeekerSpeed = 6.2f,
                    BotSeekerVisionRange = 11.5f,
                    BotSeekerSwingCooldownSec = 1.8f,
                    BotHiderScurrySpeed = 5.6f,
                    BotHiderFleeSpeed = 7.1f,
                    BotHiderSmokeFleeCooldownSec = 12.5f,
                    GuessWhoDefaultNpcCount = 34,
                    GuessWhoBodySwapRangeMeters = 6.5f,
                    GuessWhoBodySwapCooldownSec = 3.25f,
                    GuessWhoInnocentWhiffMultiplier = 1.75f,
                    GuessWhoScatterRadiusMeters = 12.0f,
                    GuessWhoScatterDurationSec = 4.25f,
                    GuessWhoTaskCount = 4,
                    GuessWhoTaskScoreBonus = 45f
                };

                // 1. JSON round-trip
                string json = PropHuntBalanceConfig.SerializeToJson(custom);
                Assert.False(string.IsNullOrWhiteSpace(json));
                Assert.True(PropHuntBalanceConfig.TryDeserializeFromJson(json, out PropHuntBalanceData decoded, out string parseError));
                Assert.Equal(string.Empty, parseError);

                Assert.Equal(custom.SchemaVersion, decoded.SchemaVersion);
                Assert.Equal(custom.TackleDashDistance, decoded.TackleDashDistance, 3);
                Assert.Equal(custom.TackleSlowMultiplier, decoded.TackleSlowMultiplier, 3);
                Assert.Equal(custom.MuninSurvivalScoreBonus, decoded.MuninSurvivalScoreBonus, 3);
                Assert.Equal(custom.EikthyrSpeedMultiplier, decoded.EikthyrSpeedMultiplier, 3);
                Assert.Equal(custom.BonemassWhiffMultiplier, decoded.BonemassWhiffMultiplier, 3);
                Assert.Equal(custom.PortalCooldownSec, decoded.PortalCooldownSec, 3);
                Assert.Equal(custom.MaxHiderSpeedMultiplier, decoded.MaxHiderSpeedMultiplier, 3);
                Assert.Equal(custom.BotSeekerSpeed, decoded.BotSeekerSpeed, 3);
                Assert.Equal(custom.GuessWhoDefaultNpcCount, decoded.GuessWhoDefaultNpcCount);
                Assert.Equal(custom.GuessWhoBodySwapRangeMeters, decoded.GuessWhoBodySwapRangeMeters, 3);
                Assert.Equal(custom.GuessWhoBodySwapCooldownSec, decoded.GuessWhoBodySwapCooldownSec, 3);
                Assert.Equal(custom.GuessWhoInnocentWhiffMultiplier, decoded.GuessWhoInnocentWhiffMultiplier, 3);
                Assert.Equal(custom.GuessWhoScatterRadiusMeters, decoded.GuessWhoScatterRadiusMeters, 3);
                Assert.Equal(custom.GuessWhoScatterDurationSec, decoded.GuessWhoScatterDurationSec, 3);
                Assert.Equal(custom.GuessWhoTaskCount, decoded.GuessWhoTaskCount);
                Assert.Equal(custom.GuessWhoTaskScoreBonus, decoded.GuessWhoTaskScoreBonus, 3);

                // Invalid JSON rejected gracefully
                Assert.False(PropHuntBalanceConfig.TryDeserializeFromJson("", out _, out _));
                Assert.False(PropHuntBalanceConfig.TryDeserializeFromJson("[1,2,3]", out _, out _));

                // 2. NaN, Infinity, negative, and out-of-range clamping
                var dirty = new PropHuntBalanceData
                {
                    SchemaVersion = -3,
                    TackleDashDistance = float.NaN,
                    TackleSlowMultiplier = -1.0f,
                    MuninCampRadiusMeters = float.NegativeInfinity,
                    EikthyrSpeedMultiplier = 99.0f,
                    MaxHiderSpeedMultiplier = -5.0f,
                    GuessWhoDefaultNpcCount = 5,
                    GuessWhoBodySwapRangeMeters = -10.0f,
                    GuessWhoBodySwapCooldownSec = float.PositiveInfinity,
                    GuessWhoScatterRadiusMeters = 500.0f,
                    GuessWhoTaskCount = 99,
                    GuessWhoTaskScoreBonus = -50.0f
                };

                PropHuntBalanceData clean = PropHuntBalanceConfig.Sanitize(dirty);
                Assert.Equal(1, clean.SchemaVersion);
                Assert.Equal(4.2f, clean.TackleDashDistance, 3);
                Assert.Equal(0.05f, clean.TackleSlowMultiplier, 3);
                Assert.Equal(2.5f, clean.MuninCampRadiusMeters, 3);
                Assert.Equal(2.0f, clean.EikthyrSpeedMultiplier, 3);
                Assert.Equal(1.05f, clean.MaxHiderSpeedMultiplier, 3);
                Assert.Equal(24, clean.GuessWhoDefaultNpcCount);
                Assert.Equal(1.0f, clean.GuessWhoBodySwapRangeMeters, 3);
                Assert.Equal(4.0f, clean.GuessWhoBodySwapCooldownSec, 3);
                Assert.Equal(40.0f, clean.GuessWhoScatterRadiusMeters, 3);
                Assert.Equal(10, clean.GuessWhoTaskCount);
                Assert.Equal(0f, clean.GuessWhoTaskScoreBonus, 3);

                // 3. DeflateStream ToCompressedBytes / ApplyCompressedBytes round-trip
                byte[] compressed = PropHuntBalanceConfig.ToCompressedBytes(custom);
                Assert.NotNull(compressed);
                Assert.True(compressed.Length > 0);

                Assert.True(PropHuntBalanceConfig.ApplyCompressedBytes(compressed));
                Assert.Equal(custom.TackleDashDistance, PropHuntBalanceConfig.Current.TackleDashDistance, 3);
                Assert.Equal(custom.GuessWhoDefaultNpcCount, PropHuntBalanceConfig.Current.GuessWhoDefaultNpcCount);
                Assert.Equal(custom.GuessWhoBodySwapRangeMeters, PropHuntBalanceConfig.Current.GuessWhoBodySwapRangeMeters, 3);
                Assert.Equal(custom.GuessWhoBodySwapCooldownSec, PropHuntBalanceConfig.Current.GuessWhoBodySwapCooldownSec, 3);
                Assert.Equal(custom.GuessWhoTaskCount, PropHuntBalanceConfig.Current.GuessWhoTaskCount);
                Assert.Equal(custom.GuessWhoTaskScoreBonus, PropHuntBalanceConfig.Current.GuessWhoTaskScoreBonus, 3);

                // Invalid compressed payloads return false without throwing
                Assert.False(PropHuntBalanceConfig.ApplyCompressedBytes(Array.Empty<byte>()));
                Assert.False(PropHuntBalanceConfig.ApplyCompressedBytes(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }));
            }
            finally
            {
                PropHuntBalanceConfig.ResetToDefaults(saveToDisk: false, out _);
            }
        }

        [Fact]
        public void PropHuntProfileManager_SaveListLoadDeleteAndSanitize_WorkInTempDir()
        {
            string tempRoot = Path.Combine(
                Path.GetTempPath(),
                "ValheimPropHunt_ProfileTests_" + Guid.NewGuid().ToString("N"));

            try
            {
                // Sanitization tests
                Assert.Equal(string.Empty, PropHuntProfileManager.SanitizeProfileName(null));
                Assert.Equal(string.Empty, PropHuntProfileManager.SanitizeProfileName("   "));
                Assert.Equal(string.Empty, PropHuntProfileManager.SanitizeProfileName("!@#$%^&*()"));
                Assert.Equal("etcpasswd", PropHuntProfileManager.SanitizeProfileName("../../etc/passwd"));
                Assert.Equal("Friday_Night-2026", PropHuntProfileManager.SanitizeProfileName("  Friday_Night-2026! "));
                Assert.Equal(
                    PropHuntProfileManager.MaxProfileNameLength,
                    PropHuntProfileManager.SanitizeProfileName(new string('a', 64)).Length);

                // Invalid names rejected
                Assert.False(PropHuntProfileManager.SaveProfile("!!!", null, new PropHuntBalanceData(), out _, tempRoot));
                Assert.False(PropHuntProfileManager.TryLoadProfile("///", out _, out _, out _, tempRoot));
                Assert.False(PropHuntProfileManager.DeleteProfile("...", out _, tempRoot));

                // Empty directory returns zero profiles
                Assert.Empty(PropHuntProfileManager.ListProfiles(tempRoot));

                var rules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["SelectedMatchMode"] = ((int)MatchMode.GuessWho).ToString(),
                    ["ActiveHuntSeconds"] = "210",
                    ["GuessWhoNpcCount"] = "34",
                    ["OdinRavensEnabled"] = "true"
                };

                var balance = new PropHuntBalanceData
                {
                    TackleDashDistance = 6.0f,
                    GuessWhoDefaultNpcCount = 34,
                    GuessWhoBodySwapCooldownSec = 3.5f,
                    GuessWhoTaskScoreBonus = 42f
                };

                Assert.True(PropHuntProfileManager.SaveProfile("GuessWho_Night!", rules, balance, out string saveFb, tempRoot));
                Assert.Contains("GuessWho_Night", saveFb);
                Assert.True(PropHuntProfileManager.SaveProfile("AlphaClassic", null, new PropHuntBalanceData(), out _, tempRoot));

                List<string> profiles = PropHuntProfileManager.ListProfiles(tempRoot);
                Assert.Equal(new[] { "AlphaClassic", "GuessWho_Night" }, profiles);

                Assert.True(PropHuntProfileManager.TryLoadProfile(
                    "GuessWho_Night",
                    out Dictionary<string, string> loadedRules,
                    out PropHuntBalanceData loadedBalance,
                    out string loadFb,
                    tempRoot));
                Assert.Contains("GuessWho_Night", loadFb);

                Assert.Equal("11", loadedRules["SelectedMatchMode"]);
                Assert.Equal("210", loadedRules["ActiveHuntSeconds"]);
                Assert.Equal("34", loadedRules["GuessWhoNpcCount"]);
                Assert.Equal("true", loadedRules["OdinRavensEnabled"]);

                Assert.Equal(6.0f, loadedBalance.TackleDashDistance, 3);
                Assert.Equal(34, loadedBalance.GuessWhoDefaultNpcCount);
                Assert.Equal(3.5f, loadedBalance.GuessWhoBodySwapCooldownSec, 3);
                Assert.Equal(42f, loadedBalance.GuessWhoTaskScoreBonus, 3);

                // Delete and confirm removal
                Assert.True(PropHuntProfileManager.DeleteProfile("GuessWho_Night", out string delFb, tempRoot));
                Assert.Contains("GuessWho_Night", delFb);
                Assert.Equal(new[] { "AlphaClassic" }, PropHuntProfileManager.ListProfiles(tempRoot));
                Assert.False(PropHuntProfileManager.TryLoadProfile("GuessWho_Night", out _, out _, out _, tempRoot));
                Assert.False(PropHuntProfileManager.DeleteProfile("GuessWho_Night", out _, tempRoot));
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
        }

        [Fact]
        public void GuessWhoSimulation_SpawnsCrowdPatrolsBodySwapsCompletesTasksAndScattersOnInnocentHit()
        {
            const long hiderId = 70001L;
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
                npcCount: 30,
                hiderPlayerIds: new[] { hiderId },
                tasksPerHider: 3,
                seed: 2026);

            Assert.True(sim.IsInitialized);
            Assert.Equal(30, sim.Npcs.Count);

            // 1. Patrol movement over simulated ticks
            var initialPositions = sim.Npcs.Select(n => n.Position).ToArray();
            float now = 0f;
            for (int step = 0; step < 20; step++)
            {
                now += 0.2f;
                sim.Tick(0.2f, now);
            }

            int movedCount = 0;
            for (int i = 0; i < sim.Npcs.Count; i++)
            {
                if (sim.Npcs[i].Position.HorizontalDistance(initialPositions[i]) > 0.25f)
                {
                    movedCount++;
                }
            }

            Assert.True(movedCount >= 10, $"Expected patrolling crowd NPCs to move, but only {movedCount}/30 moved.");

            // 2. [G] TryBodySwap: rejects > 5m, succeeds <= 5m, swaps position + variantId, enforces 4s cooldown
            byte originalHiderVariant = sim.GetHiderVariant(hiderId);
            GuessWhoVec3 farAwayPos = new GuessWhoVec3(500.0f, 5600.0f, 500.0f);
            Assert.False(sim.TryBodySwap(
                hiderId,
                farAwayPos,
                now,
                maxRange: 5.0f,
                cooldownSec: 4.0f,
                out _,
                out _,
                out _,
                out float farCd));
            Assert.Equal(0f, farCd, 3);

            // Pick a distinct-variant NPC and stand 0.05m beside it so it is unambiguously the closest target <= 5m
            GuessWhoNpcState targetNpc = sim.Npcs
                .Where(n => n.VariantId != originalHiderVariant)
                .OrderByDescending(n => sim.Npcs
                    .Where(other => other.Id != n.Id)
                    .Min(other => other.Position.HorizontalDistanceSq(n.Position)))
                .First();
            GuessWhoVec3 targetOrigPos = targetNpc.Position;
            byte targetOrigVariant = targetNpc.VariantId;
            Assert.NotEqual(originalHiderVariant, targetOrigVariant);
            GuessWhoVec3 closeHiderPos = new GuessWhoVec3(targetOrigPos.X + 0.05f, targetOrigPos.Y, targetOrigPos.Z);

            float swapTime = now;
            Assert.True(sim.TryBodySwap(
                hiderId,
                closeHiderPos,
                swapTime,
                maxRange: 5.0f,
                cooldownSec: 4.0f,
                out byte swappedNpcId,
                out GuessWhoVec3 newHiderPos,
                out byte newVariantId,
                out float cooldownRemaining));

            Assert.Equal(targetNpc.Id, swappedNpcId);
            Assert.Equal(targetOrigPos.X, newHiderPos.X, 3);
            Assert.Equal(targetOrigPos.Z, newHiderPos.Z, 3);
            Assert.Equal(closeHiderPos.X, targetNpc.Position.X, 3);
            Assert.Equal(closeHiderPos.Z, targetNpc.Position.Z, 3);
            Assert.Equal(targetOrigVariant, newVariantId);
            Assert.Equal(targetOrigVariant, sim.GetHiderVariant(hiderId));
            Assert.Equal(originalHiderVariant, targetNpc.VariantId);
            Assert.Equal(4.0f, cooldownRemaining, 3);

            // Cooldown rejects immediate repeat swap within 4s
            Assert.False(sim.TryBodySwap(
                hiderId,
                newHiderPos,
                swapTime + 1.5f,
                maxRange: 5.0f,
                cooldownSec: 4.0f,
                out _,
                out _,
                out _,
                out float midCooldown));
            Assert.InRange(midCooldown, 2.4f, 2.6f);

            // Swap succeeds again once the 4s cooldown expires
            Assert.Equal(0f, sim.GetBodySwapCooldownRemaining(hiderId, swapTime + 4.1f), 3);
            Assert.True(sim.TryBodySwap(
                hiderId,
                new GuessWhoVec3(targetNpc.Position.X + 0.10f, targetNpc.Position.Y, targetNpc.Position.Z),
                swapTime + 4.1f,
                maxRange: 5.0f,
                cooldownSec: 4.0f,
                out _,
                out _,
                out _,
                out _));

            // 3. Rune-Touch tasks: 1/3 -> 2/3 -> 3/3
            IReadOnlyList<GuessWhoTaskNode> tasks = sim.GetTasksForHider(hiderId);
            Assert.Equal(3, tasks.Count);
            Assert.All(tasks, t => Assert.False(t.Completed));

            // Too far from any task -> rejected
            Assert.False(sim.TryCompleteNearbyTask(
                hiderId,
                farAwayPos,
                GuessWhoSimulation.DefaultInteractRadius,
                out int noneDone,
                out int totalTasks));
            Assert.Equal(0, noneDone);
            Assert.Equal(3, totalTasks);

            for (int tIdx = 0; tIdx < tasks.Count; tIdx++)
            {
                Assert.True(sim.TryCompleteNearbyTask(
                    hiderId,
                    tasks[tIdx].Position,
                    GuessWhoSimulation.DefaultInteractRadius,
                    out int completedCount,
                    out int totalCount));
                Assert.Equal(tIdx + 1, completedCount);
                Assert.Equal(3, totalCount);
                Assert.True(tasks[tIdx].Completed);
            }

            // Re-interacting after 3/3 does not double-complete
            Assert.False(sim.TryCompleteNearbyTask(
                hiderId,
                tasks[0].Position,
                GuessWhoSimulation.DefaultInteractRadius,
                out int finalCompleted,
                out int finalTotal));
            Assert.Equal(3, finalCompleted);
            Assert.Equal(3, finalTotal);

            // 4. TriggerScatter startles nearby NPCs into GuessWhoNpcAnimState.Scatter
            float scatterTime = swapTime + 5.0f;
            var arenaCenter = new GuessWhoVec3(10.0f, 5600.0f, 10.0f);
            GuessWhoNpcState hitNpc = sim.Npcs
                .OrderBy(n => n.Position.HorizontalDistanceSq(arenaCenter))
                .First();
            GuessWhoVec3 impactPos = hitNpc.Position;
            int startledCount = sim.TriggerScatter(impactPos, scatterTime, radiusMeters: 10.0f, durationSec: 3.5f);

            Assert.True(startledCount >= 1);
            Assert.Equal(GuessWhoNpcAnimState.Scatter, hitNpc.AnimState);

            foreach (GuessWhoNpcState npc in sim.Npcs)
            {
                if (npc.Position.HorizontalDistance(impactPos) <= 9.9f)
                {
                    Assert.Equal(GuessWhoNpcAnimState.Scatter, npc.AnimState);
                }
            }

            // During scatter window, startled NPC stays in Scatter and runs away
            GuessWhoVec3 preScatterPos = hitNpc.Position;
            sim.Tick(0.2f, scatterTime + 0.2f);
            Assert.Equal(GuessWhoNpcAnimState.Scatter, hitNpc.AnimState);
            Assert.True(hitNpc.Position.HorizontalDistance(preScatterPos) > 0.4f);

            // After scatter duration expires, NPC leaves Scatter state
            sim.Tick(0.2f, scatterTime + 4.0f);
            Assert.NotEqual(GuessWhoNpcAnimState.Scatter, hitNpc.AnimState);
        }
    }
}
