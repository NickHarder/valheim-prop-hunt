using System;
using System.Collections.Generic;
using System.Linq;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class MatchAwardsAndVoteTests
    {
        private static readonly string[] FiveBuiltInArenas =
        {
            "TavernCourtyard",
            "BlackForestOutpost",
            "VikingMeadhall",
            "MountainKeep",
            "DvergrDockyard"
        };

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

        [Fact]
        public void BeginMapVote_FiveBuiltInArenas_ProducesFourOptionsExcludingJustPlayedWithRandomLast()
        {
            var engine = new MatchSessionEngine();

            for (int seed = 1; seed <= 25; seed++)
            {
                engine.BeginMapVote(FiveBuiltInArenas, "BlackForestOutpost", new Random(seed));

                Assert.True(engine.HasActiveMapVote);
                Assert.Equal(0, engine.TotalVotesCast);
                Assert.Equal(4, engine.CurrentVoteOptions.Count);
                Assert.Equal("Random", engine.CurrentVoteOptions[3]);

                var arenaOptions = engine.CurrentVoteOptions.Take(3).ToList();
                Assert.Equal(3, arenaOptions.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.DoesNotContain("BlackForestOutpost", arenaOptions, StringComparer.OrdinalIgnoreCase);
                foreach (string arena in arenaOptions)
                {
                    Assert.Contains(arena, FiveBuiltInArenas);
                }
            }
        }

        [Fact]
        public void BeginMapVote_NormalizedJustPlayedMatch_StillExcludedWhenMoreThanThreeArenas()
        {
            var engine = new MatchSessionEngine();
            engine.BeginMapVote(FiveBuiltInArenas, "black forest outpost", new Random(42));

            Assert.Equal(4, engine.CurrentVoteOptions.Count);
            Assert.Equal("Random", engine.CurrentVoteOptions[3]);
            Assert.DoesNotContain("BlackForestOutpost", engine.CurrentVoteOptions);
        }

        [Fact]
        public void BeginMapVote_ThreeOrFewerArenas_IncludesJustPlayedAndRandomLast()
        {
            var engine = new MatchSessionEngine();
            string[] threeArenas = { "TavernCourtyard", "MountainKeep", "DvergrDockyard" };

            engine.BeginMapVote(threeArenas, "MountainKeep", new Random(7));

            Assert.Equal(4, engine.CurrentVoteOptions.Count);
            Assert.Equal("Random", engine.CurrentVoteOptions[3]);
            Assert.Contains("MountainKeep", engine.CurrentVoteOptions);
            Assert.Contains("TavernCourtyard", engine.CurrentVoteOptions);
            Assert.Contains("DvergrDockyard", engine.CurrentVoteOptions);
        }

        [Fact]
        public void CastMapVote_HandlesInitialVotesRevotingAndOutOfRangeRejection()
        {
            var engine = new MatchSessionEngine();

            // Rejected when no vote is active
            Assert.False(engine.HasActiveMapVote);
            Assert.False(engine.CastMapVote(100L, 0));
            Assert.Equal("Random", engine.PeekLeadingVoteOption());

            engine.BeginMapVote(FiveBuiltInArenas, "TavernCourtyard", new Random(9));

            // Out-of-range indices rejected
            Assert.False(engine.CastMapVote(100L, -1));
            Assert.False(engine.CastMapVote(100L, 4));
            Assert.Equal(0, engine.TotalVotesCast);

            // Initial votes (including host voterKey 0L)
            Assert.True(engine.CastMapVote(0L, 1));
            Assert.True(engine.CastMapVote(1001L, 1));
            Assert.True(engine.CastMapVote(1002L, 2));
            Assert.Equal(3, engine.TotalVotesCast);
            Assert.Equal(new[] { 0, 2, 1, 0 }, engine.GetVoteCounts());
            Assert.Equal(engine.CurrentVoteOptions[1], engine.PeekLeadingVoteOption());

            // Re-voting moves the vote cleanly without double counting
            Assert.True(engine.CastMapVote(1001L, 2));
            Assert.Equal(3, engine.TotalVotesCast);
            Assert.Equal(new[] { 0, 1, 2, 0 }, engine.GetVoteCounts());
            Assert.Equal(engine.CurrentVoteOptions[2], engine.PeekLeadingVoteOption());

            // Idempotent same-option vote does not change counts
            Assert.True(engine.CastMapVote(1001L, 2));
            Assert.Equal(3, engine.TotalVotesCast);
            Assert.Equal(new[] { 0, 1, 2, 0 }, engine.GetVoteCounts());
        }

        [Fact]
        public void ResolveWinningMapVote_PicksClearWinnerAndClearsVoteState()
        {
            var engine = new MatchSessionEngine();
            engine.BeginMapVote(FiveBuiltInArenas, "TavernCourtyard", new Random(15));
            string expectedWinner = engine.CurrentVoteOptions[2];

            Assert.True(engine.CastMapVote(0L, 2));
            Assert.True(engine.CastMapVote(1001L, 2));
            Assert.True(engine.CastMapVote(1002L, 0));

            int cursor = 1;
            string winner = engine.ResolveWinningMapVote(FiveBuiltInArenas, ref cursor, new Random(100));

            Assert.Equal(expectedWinner, winner);
            Assert.Equal(1, cursor); // Voting does not advance round-robin cursor
            Assert.False(engine.HasActiveMapVote);
            Assert.Equal(0, engine.TotalVotesCast);
            Assert.Empty(engine.CurrentVoteOptions);
        }

        [Fact]
        public void ResolveWinningMapVote_BreaksTiesCleanlyAcrossSeeds()
        {
            var observedWinners = new HashSet<string>(StringComparer.Ordinal);
            int cursor = 0;

            for (int seed = 1; seed <= 40; seed++)
            {
                var engine = new MatchSessionEngine();
                engine.BeginMapVote(FiveBuiltInArenas, "TavernCourtyard", new Random(55));
                string optA = engine.CurrentVoteOptions[0];
                string optB = engine.CurrentVoteOptions[1];

                Assert.True(engine.CastMapVote(10L, 0));
                Assert.True(engine.CastMapVote(20L, 1));

                string picked = engine.ResolveWinningMapVote(FiveBuiltInArenas, ref cursor, new Random(seed));
                Assert.True(picked == optA || picked == optB, $"Unexpected tie winner '{picked}'.");
                observedWinners.Add(picked);
            }

            Assert.Equal(2, observedWinners.Count);
        }

        [Fact]
        public void ResolveWinningMapVote_RandomOptionWins_ResolvesToRealArena()
        {
            var engine = new MatchSessionEngine();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int cursor = 2;

            for (int seed = 1; seed <= 30; seed++)
            {
                engine.BeginMapVote(FiveBuiltInArenas, "TavernCourtyard", new Random(seed));
                int randomIdx = engine.CurrentVoteOptions.Count - 1;
                Assert.Equal("Random", engine.CurrentVoteOptions[randomIdx]);

                Assert.True(engine.CastMapVote(100L, randomIdx));
                string picked = engine.ResolveWinningMapVote(FiveBuiltInArenas, ref cursor, new Random(seed * 17));

                Assert.NotEqual("Random", picked);
                Assert.Contains(picked, FiveBuiltInArenas);
                Assert.False(engine.HasActiveMapVote);
                seen.Add(picked);
            }

            Assert.True(seen.Count >= 3, $"Expected Random winner to span multiple arenas, saw {seen.Count}.");
        }

        [Fact]
        public void ResolveWinningMapVote_ZeroVotesCast_FallsBackToRoundRobinAndClearsVote()
        {
            var engine = new MatchSessionEngine();
            int cursor = 0;

            for (int i = 0; i < FiveBuiltInArenas.Length; i++)
            {
                engine.BeginMapVote(FiveBuiltInArenas, FiveBuiltInArenas[i], new Random(10 + i));
                string resolved = engine.ResolveWinningMapVote(FiveBuiltInArenas, ref cursor, new Random(99));

                Assert.Equal(FiveBuiltInArenas[i], resolved);
                Assert.False(engine.HasActiveMapVote);
            }

            Assert.Equal(0, cursor);
        }

        [Fact]
        public void ResetSession_ClearsActiveMapVote()
        {
            var engine = new MatchSessionEngine();
            engine.BeginMapVote(FiveBuiltInArenas, "TavernCourtyard", new Random(3));
            engine.CastMapVote(100L, 0);

            Assert.True(engine.HasActiveMapVote);
            Assert.Equal(1, engine.TotalVotesCast);

            engine.ResetSession();

            Assert.False(engine.HasActiveMapVote);
            Assert.Equal(0, engine.TotalVotesCast);
            Assert.Empty(engine.CurrentVoteOptions);
        }

        [Fact]
        public void PartyAwards_TracksThresholdsFormattingSurvivalScoreAndSummaryIntegration()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(6), MatchMode.Standard, new Random(1337));

            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            var seekers = engine.Participants.Where(p => p.Role == PlayerRole.Seeker).ToList();

            MatchParticipant stealthHider = hiders[0];
            MatchParticipant tauntingHider = hiders[1];
            MatchParticipant decoyHider = hiders[2];
            MatchParticipant whiffSeeker = seekers[0];
            MatchParticipant otherSeeker = seekers[1];

            // Below 3.0s threshold should not trigger Hidden in Plain Sight
            engine.RecordPlainSightTick(stealthHider.PlayerId, 2.9f);
            // Non-Hider (Seeker) must be ignored by RecordPlainSightTick and RecordSurvivalTick
            engine.RecordPlainSightTick(whiffSeeker.PlayerId, 15.0f);
            engine.RecordSurvivalTick(whiffSeeker.PlayerId, PropSizeTier.Small, 10.0f, 1.5f);
            Assert.Empty(engine.BuildPartyAwards());
            Assert.Equal(0f, whiffSeeker.PlainSightSeconds, 3);
            Assert.Equal(0f, whiffSeeker.SurvivalScore, 3);

            // Cross 3.0s threshold for stealthHider (2.9 + 5.7 = 8.6 -> rounds to 9s)
            engine.RecordPlainSightTick(stealthHider.PlayerId, 5.7f);
            // Survival ticks accumulate seconds * tierMultiplier for alive Hider
            engine.RecordSurvivalTick(stealthHider.PlayerId, PropSizeTier.Small, 10.0f, 1.5f);
            engine.RecordSurvivalTick(stealthHider.PlayerId, PropSizeTier.Large, 4.0f, 1.25f);
            Assert.Equal(20.0f, stealthHider.SurvivalScore, 3);

            // Single taunt & single whiff & single decoy bait check singular wording
            engine.RecordTaunt(tauntingHider.PlayerId);
            engine.RecordWhiff(0L, whiffSeeker.PeerUid != 0L ? whiffSeeker.PeerUid : 0L);
            if (whiffSeeker.PeerUid == 0L)
            {
                engine.RecordWhiff(whiffSeeker.PlayerId);
            }
            engine.RecordDecoyBaited(decoyHider.PlayerId);

            List<string> singularAwards = engine.BuildPartyAwards();
            Assert.True(singularAwards.Count >= 4, $"Expected at least 4 party awards, got {singularAwards.Count}.");
            Assert.Contains($"Hidden in Plain Sight: {stealthHider.PlayerName} (9s near Seeker)", singularAwards);
            Assert.Contains($"Boldest Taunter: {tauntingHider.PlayerName} (1 taunt)", singularAwards);
            Assert.Contains($"Furniture Destroyer: {whiffSeeker.PlayerName} (1 whiff)", singularAwards);
            Assert.Contains($"Master Trickster: {decoyHider.PlayerName} (1 decoy bait)", singularAwards);

            // Add more counts to verify plural wording and highest-winner selection
            engine.RecordTaunt(tauntingHider.PlayerId);
            engine.RecordTaunt(tauntingHider.PlayerId); // 3 taunts
            engine.RecordTaunt(stealthHider.PlayerId);  // 1 taunt
            engine.RecordWhiff(otherSeeker.PlayerId);
            engine.RecordWhiff(otherSeeker.PlayerId);   // 2 whiffs beats 1
            engine.RecordDecoyBaited(decoyHider.PlayerId); // 2 decoy baits

            // Eliminate one hider so Top Hunter also appears in BuildRichRoundSummary
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: hiders[3].PeerUid,
                isServerLocal: hiders[3].PeerUid == 0L,
                victimPlayerId: hiders[3].PlayerId,
                victimName: hiders[3].PlayerName,
                killerPlayerId: otherSeeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true));

            // Dead Hider should not accumulate further PlainSightSeconds or SurvivalScore
            engine.RecordPlainSightTick(hiders[3].PlayerId, 20f);
            engine.RecordSurvivalTick(hiders[3].PlayerId, PropSizeTier.Small, 20f, 1.5f);
            Assert.Equal(0f, hiders[3].PlainSightSeconds, 3);
            Assert.Equal(0f, hiders[3].SurvivalScore, 3);

            string summary = engine.BuildRichRoundSummary(
                WinningTeam.Hiders,
                0f,
                "3 Hider(s) survived the hunt!");

            Assert.Contains("3 Hider(s) survived the hunt!", summary);
            Assert.Contains("Survivors: ", summary);
            Assert.Contains($"Top Hunter: {otherSeeker.PlayerName} (1 elim)", summary);
            Assert.Contains($"Hidden in Plain Sight: {stealthHider.PlayerName} (9s near Seeker)", summary);
            Assert.Contains($"Boldest Taunter: {tauntingHider.PlayerName} (3 taunts)", summary);
            Assert.Contains($"Furniture Destroyer: {otherSeeker.PlayerName} (2 whiffs)", summary);
            Assert.Contains($"Master Trickster: {decoyHider.PlayerName} (2 decoy baits)", summary);
        }

        [Fact]
        public void AssignRoles_ResetsAllPerRoundSuperlativeAndSurvivalStats()
        {
            var engine = new MatchSessionEngine();
            var players = MakePlayers(4);
            engine.AssignRoles(players, MatchMode.Standard, new Random(10));

            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider);
            MatchParticipant seeker = engine.Participants.First(p => p.Role == PlayerRole.Seeker);

            engine.RecordPlainSightTick(hider.PlayerId, 12.0f);
            engine.RecordSurvivalTick(hider.PlayerId, PropSizeTier.Small, 10.0f, 1.5f);
            engine.RecordTaunt(hider.PlayerId);
            engine.RecordWhiff(seeker.PlayerId);
            engine.RecordDecoyBaited(hider.PlayerId);

            Assert.True(engine.BuildPartyAwards().Count >= 4);

            // Start next round -> all per-round stats must reset to 0
            engine.AssignRoles(players, MatchMode.Standard, new Random(11));

            foreach (MatchParticipant p in engine.Participants)
            {
                Assert.Equal(0f, p.PlainSightSeconds, 3);
                Assert.Equal(0, p.RoundTaunts);
                Assert.Equal(0, p.RoundWhiffs);
                Assert.Equal(0, p.RoundDecoysBaited);
                Assert.Equal(0f, p.SurvivalScore, 3);
                Assert.Equal(0, p.RoundEliminations);
            }

            Assert.Empty(engine.BuildPartyAwards());
        }
    }
}
