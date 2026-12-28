#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class SmokeSimulationTests
    {
        private static readonly string[] AllFiveArenas =
        {
            "TavernCourtyard",
            "BlackForestOutpost",
            "VikingMeadhall",
            "MountainKeep",
            "DvergrDockyard"
        };

        [Fact]
        public void Smoke_SoloPracticeHider_AllFiveArenas_NoWinInflation()
        {
            var engine = new MatchSessionEngine();
            var solo = MakePlayers(1);
            var rng = new Random(2026);

            foreach (string arenaId in AllFiveArenas)
            {
                BlueprintDefinition def = LoadArenaBlueprint(arenaId);
                Assert.True(def.TryGetSnapPoint("HiderSpawn", out _), $"{arenaId}: missing HiderSpawn.");
                Assert.True(def.TryGetSnapPoint("SeekerSpawn", out _), $"{arenaId}: missing SeekerSpawn.");

                var resolved = BlueprintParser.ResolvePieces(def, rng);
                Assert.True(resolved.Count > 150, $"{arenaId}: unexpected small resolved piece count {resolved.Count}.");
                Assert.All(resolved, p =>
                    Assert.True(
                        PropCatalog.ByPrefabName.ContainsKey(p.Prefab) ||
                        PropCatalog.AllowedStructuralPrefabs.Contains(p.Prefab),
                        $"{arenaId}: unresolved/invalid prefab '{p.Prefab}'."));

                engine.AssignRoles(solo, MatchMode.PracticeHider, rng);
                Assert.Single(engine.Participants);
                Assert.Equal(PlayerRole.Hider, engine.Participants[0].Role);
                Assert.True(engine.Participants[0].Alive);
                Assert.Equal(1, engine.HidersAlive);
                Assert.Equal(0, engine.SeekersAlive);

                // Mid-round tick does not end practice
                Assert.False(engine.EvaluateWinCondition(MatchMode.PracticeHider, 120f, 0, out _, out _));

                // Timer expiry ends practice cleanly as Draw without inflating wins
                Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeHider, 0f, 0, out WinningTeam winner, out _));
                Assert.Equal(WinningTeam.Draw, winner);

                engine.AwardRoundWins(winner, MatchMode.PracticeHider);
                engine.AwardRoundWins(WinningTeam.Hiders, MatchMode.PracticeHider);
                Assert.Equal(0, engine.Participants[0].Wins);
            }
        }

        [Fact]
        public void Smoke_SoloPracticeSeeker_SixDecoyHunt_WhiffPenaltiesAndNoWinInflation()
        {
            var engine = new MatchSessionEngine();
            var solo = MakePlayers(1);
            var rng = new Random(404);

            BlueprintDefinition def = LoadArenaBlueprint("TavernCourtyard");
            var resolved = BlueprintParser.ResolvePieces(def, rng);
            Assert.True(resolved.Count > 150);

            engine.AssignRoles(solo, MatchMode.PracticeSeeker, rng);
            Assert.Single(engine.Participants);
            Assert.Equal(PlayerRole.Seeker, engine.Participants[0].Role);
            Assert.Equal(1, engine.SeekersAlive);

            var debouncer = new SwingDebounceTracker();
            float seekerHp = 150f;
            const float whiffPenaltyHp = 5f;
            int decoysRemaining = 6;
            int swingId = 0;

            // 2 wrong-prop whiffs (one single prop hit, one 3-prop cleave) -> -5 HP each, once per swing
            debouncer.BeginSwing(++swingId);
            debouncer.RecordWrongPropHit(swingId);
            float p1 = debouncer.ResolveSwingPenalty(swingId, whiffPenaltyHp);
            Assert.Equal(5f, p1, 3);
            seekerHp -= p1;

            debouncer.BeginSwing(++swingId);
            debouncer.RecordWrongPropHit(swingId);
            debouncer.RecordWrongPropHit(swingId);
            debouncer.RecordWrongPropHit(swingId);
            float p2 = debouncer.ResolveSwingPenalty(swingId, whiffPenaltyHp);
            Assert.Equal(5f, p2, 3);
            seekerHp -= p2;

            Assert.Equal(140f, seekerHp, 3);

            // 6 decoy hits (including cleaves that also clip adjacent props) -> 0 penalty each
            for (int d = 0; d < 6; d++)
            {
                Assert.False(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 180f - d * 15f, decoysRemaining, out _, out _));

                debouncer.BeginSwing(++swingId);
                if (d % 2 == 0)
                {
                    debouncer.RecordWrongPropHit(swingId);
                }
                debouncer.RecordValidHiderHit(swingId);
                float penalty = debouncer.ResolveSwingPenalty(swingId, whiffPenaltyHp);
                Assert.Equal(0f, penalty, 3);
                seekerHp -= penalty;

                decoysRemaining--;
            }

            Assert.Equal(0, decoysRemaining);
            Assert.Equal(140f, seekerHp, 3);

            Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 75f, decoysRemaining, out WinningTeam winner, out _));
            Assert.Equal(WinningTeam.Seekers, winner);

            // PracticeSeeker must never inflate lifetime leaderboard wins
            engine.AwardRoundWins(winner, MatchMode.PracticeSeeker);
            Assert.Equal(0, engine.Participants[0].Wins);
        }

        [Fact]
        public void Smoke_FiveRoundSixPlayerStandardTournament_AllFiveArenasRotationDisconnectsAndInfectedMode()
        {
            var engine = new MatchSessionEngine();
            var players = MakePlayers(6);
            var rng = new Random(1337);

            int arenaCursor = 0;
            var visitedArenas = new List<string>();
            var previousSeekers = new HashSet<long>();
            var cumulativeWins = players.ToDictionary(p => p.PlayerId, _ => 0);

            for (int round = 1; round <= 5; round++)
            {
                string arenaId = MatchSessionEngine.SelectArenaName(AllFiveArenas, null, ref arenaCursor, rng);
                visitedArenas.Add(arenaId);

                BlueprintDefinition bp = LoadArenaBlueprint(arenaId);
                var resolvedPieces = BlueprintParser.ResolvePieces(bp, rng);
                Assert.True(resolvedPieces.Count > 150, $"Round {round} ({arenaId}): expected >150 resolved pieces.");

                // All 6 players active at start of every round (including previously disconnected player rejoining)
                engine.AssignRoles(players, MatchMode.Standard, rng);

                var currentSeekers = engine.Participants.Where(p => p.Role == PlayerRole.Seeker).ToList();
                var currentHiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
                Assert.Equal(2, currentSeekers.Count);
                Assert.Equal(4, currentHiders.Count);

                // Seeker fairness: never repeat Seeker back-to-back across 6-player rounds
                var currentSeekerIds = currentSeekers.Select(s => s.PlayerId).ToHashSet();
                Assert.Empty(currentSeekerIds.Intersect(previousSeekers));
                previousSeekers = currentSeekerIds;

                WinningTeam expectedWinner;

                switch (round)
                {
                    case 1:
                        // Round 1 (TavernCourtyard): Seekers eliminate all 4 Hiders with killer credit
                        for (int h = 0; h < currentHiders.Count; h++)
                        {
                            MatchParticipant killer = currentSeekers[h % currentSeekers.Count];
                            MatchParticipant victim = currentHiders[h];
                            int elimsBefore = killer.Eliminations;

                            Assert.True(engine.TryEliminateParticipant(
                                senderPeerUid: victim.PeerUid,
                                isServerLocal: victim.PeerUid == 0L,
                                victimPlayerId: victim.PlayerId,
                                victimName: victim.PlayerName,
                                killerPlayerId: killer.PlayerId,
                                infectedMode: false,
                                isActiveHunt: true));

                            Assert.Equal(elimsBefore + 1, killer.Eliminations);
                            Assert.Equal(PlayerRole.Spectator, victim.Role);
                            Assert.False(victim.Alive);
                        }

                        Assert.True(engine.EvaluateWinCondition(MatchMode.Standard, 110f, 0, out WinningTeam r1Winner, out _));
                        Assert.Equal(WinningTeam.Seekers, r1Winner);
                        expectedWinner = WinningTeam.Seekers;
                        break;

                    case 2:
                        // Round 2 (BlackForestOutpost): Seeker whiff-KO -> Spectator with 0 credit; Hiders win on timeout
                        {
                            MatchParticipant whiffSeeker = currentSeekers[0];
                            MatchParticipant otherSeeker = currentSeekers[1];
                            int otherElimsBefore = otherSeeker.Eliminations;
                            int whiffElimsBefore = whiffSeeker.Eliminations;

                            Assert.True(engine.TryEliminateParticipant(
                                senderPeerUid: whiffSeeker.PeerUid,
                                isServerLocal: whiffSeeker.PeerUid == 0L,
                                victimPlayerId: whiffSeeker.PlayerId,
                                victimName: whiffSeeker.PlayerName,
                                killerPlayerId: 0L,
                                infectedMode: false,
                                isActiveHunt: true));

                            Assert.Equal(PlayerRole.Spectator, whiffSeeker.Role);
                            Assert.False(whiffSeeker.Alive);
                            Assert.Equal(1, engine.SeekersAlive);
                            Assert.Equal(whiffElimsBefore, whiffSeeker.Eliminations);
                            Assert.Equal(otherElimsBefore, otherSeeker.Eliminations);

                            // Round still ongoing while 1 Seeker and 4 Hiders alive
                            Assert.False(engine.EvaluateWinCondition(MatchMode.Standard, 45f, 0, out _, out _));

                            // Timer expires -> Hiders win
                            Assert.True(engine.EvaluateWinCondition(MatchMode.Standard, 0f, 0, out WinningTeam r2Winner, out _));
                            Assert.Equal(WinningTeam.Hiders, r2Winner);
                            expectedWinner = WinningTeam.Hiders;
                        }
                        break;

                    case 3:
                        // Round 3 (VikingMeadhall): Mid-round disconnect demotes Hider to dead Spectator; OOB death gives 0 credit; Seekers eliminate rest
                        {
                            MatchParticipant dcHider = currentHiders.First(h => h.PeerUid != 0L);
                            Assert.True(engine.MarkDisconnected(dcHider.PeerUid));
                            Assert.False(dcHider.Alive);
                            Assert.Equal(PlayerRole.Spectator, dcHider.Role);
                            Assert.Equal(3, engine.HidersAlive);

                            // Environmental / OOB Hider death gives 0 elimination credit
                            MatchParticipant oobHider = currentHiders.First(h => h.Alive);
                            var seekerElimsSnapshot = currentSeekers.ToDictionary(s => s.PlayerId, s => s.Eliminations);
                            Assert.True(engine.TryEliminateParticipant(
                                senderPeerUid: oobHider.PeerUid,
                                isServerLocal: oobHider.PeerUid == 0L,
                                victimPlayerId: oobHider.PlayerId,
                                victimName: oobHider.PlayerName,
                                killerPlayerId: 0L,
                                infectedMode: false,
                                isActiveHunt: true));
                            foreach (MatchParticipant s in currentSeekers)
                            {
                                Assert.Equal(seekerElimsSnapshot[s.PlayerId], s.Eliminations);
                            }

                            // Seekers eliminate remaining 2 Hiders
                            foreach (MatchParticipant rem in currentHiders.Where(h => h.Alive).ToList())
                            {
                                Assert.True(engine.TryEliminateParticipant(
                                    senderPeerUid: rem.PeerUid,
                                    isServerLocal: rem.PeerUid == 0L,
                                    victimPlayerId: rem.PlayerId,
                                    victimName: rem.PlayerName,
                                    killerPlayerId: currentSeekers[0].PlayerId,
                                    infectedMode: false,
                                    isActiveHunt: true));
                            }

                            Assert.True(engine.EvaluateWinCondition(MatchMode.Standard, 65f, 0, out WinningTeam r3Winner, out _));
                            Assert.Equal(WinningTeam.Seekers, r3Winner);
                            expectedWinner = WinningTeam.Seekers;
                        }
                        break;

                    case 4:
                        // Round 4 (MountainKeep): InfectedMode converts Hiders to Seekers, who then help eliminate remaining Hiders
                        {
                            MatchParticipant firstVictim = currentHiders[0];
                            MatchParticipant origSeeker = currentSeekers[0];
                            int origElims = origSeeker.Eliminations;
                            int victimElimsBefore = firstVictim.Eliminations;

                            Assert.True(engine.TryEliminateParticipant(
                                senderPeerUid: firstVictim.PeerUid,
                                isServerLocal: firstVictim.PeerUid == 0L,
                                victimPlayerId: firstVictim.PlayerId,
                                victimName: firstVictim.PlayerName,
                                killerPlayerId: origSeeker.PlayerId,
                                infectedMode: true,
                                isActiveHunt: true));

                            // Converted Hider is now an alive Seeker with no self-credit
                            Assert.Equal(PlayerRole.Seeker, firstVictim.Role);
                            Assert.True(firstVictim.Alive);
                            Assert.Equal(victimElimsBefore, firstVictim.Eliminations);
                            Assert.Equal(origElims + 1, origSeeker.Eliminations);
                            Assert.Equal(3, engine.SeekersAlive);
                            Assert.Equal(3, engine.HidersAlive);

                            // Converted Seeker eliminates remaining 3 Hiders
                            for (int h = 1; h < currentHiders.Count; h++)
                            {
                                MatchParticipant nextVictim = currentHiders[h];
                                Assert.True(engine.TryEliminateParticipant(
                                    senderPeerUid: nextVictim.PeerUid,
                                    isServerLocal: nextVictim.PeerUid == 0L,
                                    victimPlayerId: nextVictim.PlayerId,
                                    victimName: nextVictim.PlayerName,
                                    killerPlayerId: firstVictim.PlayerId,
                                    infectedMode: true,
                                    isActiveHunt: true));
                                Assert.Equal(PlayerRole.Seeker, nextVictim.Role);
                                Assert.True(nextVictim.Alive);
                            }

                            Assert.Equal(6, engine.SeekersAlive);
                            Assert.Equal(0, engine.HidersAlive);
                            Assert.True(engine.EvaluateWinCondition(MatchMode.Standard, 40f, 0, out WinningTeam r4Winner, out _));
                            Assert.Equal(WinningTeam.Seekers, r4Winner);
                            expectedWinner = WinningTeam.Seekers;
                        }
                        break;

                    default:
                        // Round 5 (DvergrDockyard): Hiders survive to timer expiry -> Hiders win
                        Assert.True(engine.EvaluateWinCondition(MatchMode.Standard, 0f, 0, out WinningTeam r5Winner, out _));
                        Assert.Equal(WinningTeam.Hiders, r5Winner);
                        expectedWinner = WinningTeam.Hiders;
                        break;
                }

                var winsBefore = engine.Participants.ToDictionary(p => p.PlayerId, p => p.Wins);
                engine.AwardRoundWins(expectedWinner, MatchMode.Standard);

                foreach (MatchParticipant p in engine.Participants)
                {
                    bool onWinningTeam =
                        (expectedWinner == WinningTeam.Hiders && p.Role == PlayerRole.Hider) ||
                        (expectedWinner == WinningTeam.Seekers && p.Role == PlayerRole.Seeker);

                    Assert.Equal(winsBefore[p.PlayerId] + (onWinningTeam ? 1 : 0), p.Wins);
                    if (onWinningTeam)
                    {
                        cumulativeWins[p.PlayerId]++;
                    }
                }
            }

            // All 5 distinct arenas were visited in exact round-robin order
            Assert.Equal(AllFiveArenas, visitedArenas.ToArray());
            Assert.True(cumulativeWins.Values.Sum() > 0, "Expected players to earn wins across the 5-round tournament.");
        }

        private static List<MatchParticipant> MakePlayers(int count)
        {
            var list = new List<MatchParticipant>(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(new MatchParticipant
                {
                    PeerUid = i == 0 ? 0L : 1000L + i,
                    PlayerId = 100L + i,
                    PlayerName = $"Viking{i + 1}",
                    Alive = true
                });
            }

            return list;
        }

        private static BlueprintDefinition LoadArenaBlueprint(string arenaId)
        {
            string path = Path.Combine(
                FindRepoRoot(),
                "src",
                "ValheimPropHunt",
                "Arena",
                "DefaultArenas",
                arenaId + ".blueprint");
            Assert.True(File.Exists(path), $"Missing arena blueprint: {path}");
            return BlueprintParser.ParseFile(path);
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
