using System;
using System.Collections.Generic;
using System.Linq;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class MatchSessionEngineTests
    {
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

        [Theory]
        [InlineData(0, MatchMode.Standard, 0)]
        [InlineData(1, MatchMode.Standard, 0)]
        [InlineData(1, MatchMode.PracticeHider, 0)]
        [InlineData(1, MatchMode.PracticeSeeker, 1)]
        [InlineData(2, MatchMode.Standard, 1)]
        [InlineData(3, MatchMode.Standard, 1)]
        [InlineData(4, MatchMode.Standard, 1)]
        [InlineData(5, MatchMode.Standard, 1)]
        [InlineData(6, MatchMode.Standard, 2)]
        [InlineData(7, MatchMode.Standard, 2)]
        [InlineData(8, MatchMode.Standard, 2)]
        [InlineData(9, MatchMode.Standard, 2)]
        [InlineData(10, MatchMode.Standard, 3)]
        public void ComputeSeekerCount_MatchesScalingTable(int playerCount, MatchMode mode, int expectedSeekers)
        {
            Assert.Equal(expectedSeekers, MatchSessionEngine.ComputeSeekerCount(playerCount, mode));
        }

        [Fact]
        public void AssignRoles_TwentyRoundRotation_NeverRepeatsSeekerTwiceInARow()
        {
            var engine = new MatchSessionEngine();
            var rng = new Random(1337);
            var players = MakePlayers(6); // 2 Seekers per round -> 4 eligible non-previous each round

            HashSet<long> prevSeekers = new HashSet<long>();
            for (int round = 0; round < 20; round++)
            {
                engine.AssignRoles(players, MatchMode.Standard, rng);
                var currentSeekers = engine.Participants
                    .Where(p => p.Role == PlayerRole.Seeker)
                    .Select(p => p.PlayerId)
                    .ToHashSet();

                Assert.Equal(2, currentSeekers.Count);
                Assert.Equal(4, engine.HidersAlive);
                Assert.Equal(2, engine.SeekersAlive);
                Assert.Empty(currentSeekers.Intersect(prevSeekers));

                prevSeekers = currentSeekers;
            }
        }

        [Fact]
        public void AssignRoles_TwoPlayerRotation_AlternatesSeekersEveryRound()
        {
            var engine = new MatchSessionEngine();
            var rng = new Random(42);
            var players = MakePlayers(2);

            long lastSeeker = -1L;
            for (int round = 0; round < 20; round++)
            {
                engine.AssignRoles(players, MatchMode.Standard, rng);
                long seekerId = engine.Participants.Single(p => p.Role == PlayerRole.Seeker).PlayerId;
                Assert.NotEqual(lastSeeker, seekerId);
                lastSeeker = seekerId;
            }
        }

        [Fact]
        public void AssignRoles_SoloPracticeModes_AssignExpectedRole()
        {
            var engine = new MatchSessionEngine();
            var solo = MakePlayers(1);

            engine.AssignRoles(solo, MatchMode.PracticeHider, new Random(1));
            Assert.Single(engine.Participants);
            Assert.Equal(PlayerRole.Hider, engine.Participants[0].Role);
            Assert.True(engine.Participants[0].Alive);

            engine.AssignRoles(solo, MatchMode.PracticeSeeker, new Random(1));
            Assert.Single(engine.Participants);
            Assert.Equal(PlayerRole.Seeker, engine.Participants[0].Role);
            Assert.True(engine.Participants[0].Alive);
        }

        [Fact]
        public void TryEliminateParticipant_InfectedMode_ConvertsHiderWithoutSelfCredit()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.Standard, new Random(7));

            MatchParticipant seeker = engine.Participants.First(p => p.Role == PlayerRole.Seeker);
            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider);

            bool eliminated = engine.TryEliminateParticipant(
                senderPeerUid: hider.PeerUid,
                isServerLocal: false,
                victimPlayerId: hider.PlayerId,
                victimName: hider.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: true,
                isActiveHunt: true);

            Assert.True(eliminated);
            Assert.Equal(PlayerRole.Seeker, hider.Role);
            Assert.True(hider.Alive);
            Assert.Equal(0, hider.Eliminations);
            Assert.Equal(1, seeker.Eliminations);
            Assert.Equal(2, engine.SeekersAlive);
            Assert.Equal(2, engine.HidersAlive);
        }

        [Fact]
        public void TryEliminateParticipant_SeekerWhiffKo_BecomesSpectatorWithZeroCredit()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(6), MatchMode.Standard, new Random(99));

            var seekers = engine.Participants.Where(p => p.Role == PlayerRole.Seeker).ToList();
            MatchParticipant victimSeeker = seekers[0];
            MatchParticipant otherSeeker = seekers[1];

            bool eliminated = engine.TryEliminateParticipant(
                senderPeerUid: victimSeeker.PeerUid,
                isServerLocal: false,
                victimPlayerId: victimSeeker.PlayerId,
                victimName: victimSeeker.PlayerName,
                killerPlayerId: 0L,
                infectedMode: true,
                isActiveHunt: true);

            Assert.True(eliminated);
            Assert.False(victimSeeker.Alive);
            Assert.Equal(PlayerRole.Spectator, victimSeeker.Role);
            Assert.Equal(0, victimSeeker.Eliminations);
            Assert.Equal(0, otherSeeker.Eliminations);
            Assert.Equal(1, engine.SeekersAlive);
        }

        [Fact]
        public void TryEliminateParticipant_DuplicateElimination_IsIdempotent()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.Standard, new Random(3));

            MatchParticipant seeker = engine.Participants.First(p => p.Role == PlayerRole.Seeker);
            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider);

            bool first = engine.TryEliminateParticipant(0L, true, hider.PlayerId, hider.PlayerName, seeker.PlayerId, false, true);
            bool second = engine.TryEliminateParticipant(0L, true, hider.PlayerId, hider.PlayerName, seeker.PlayerId, false, true);

            Assert.True(first);
            Assert.False(second);
            Assert.Equal(1, seeker.Eliminations);
            Assert.Equal(PlayerRole.Spectator, hider.Role);
            Assert.False(hider.Alive);
        }

        [Fact]
        public void TryEliminateParticipant_SpoofedSenderUid_IsRejected()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.Standard, new Random(5));

            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider && p.PeerUid != 0L);
            MatchParticipant attacker = engine.Participants.First(p => p.PeerUid != hider.PeerUid);

            bool rejected = engine.TryEliminateParticipant(
                senderPeerUid: attacker.PeerUid,
                isServerLocal: false,
                victimPlayerId: hider.PlayerId,
                victimName: hider.PlayerName,
                killerPlayerId: attacker.PlayerId,
                infectedMode: false,
                isActiveHunt: true);

            Assert.False(rejected);
            Assert.True(hider.Alive);
            Assert.Equal(PlayerRole.Hider, hider.Role);
        }

        [Fact]
        public void MarkDisconnected_MarksActivePlayerAsDeadSpectatorAndTriggersWinIfLast()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(2), MatchMode.Standard, new Random(11));

            MatchParticipant remote = engine.Participants.Single(p => p.PeerUid != 0L);
            PlayerRole initialRole = remote.Role;

            Assert.True(engine.MarkDisconnected(remote.PeerUid));
            Assert.False(remote.Alive);
            Assert.Equal(PlayerRole.Spectator, remote.Role);

            // Second disconnect call is idempotent
            Assert.False(engine.MarkDisconnected(remote.PeerUid));

            bool ended = engine.EvaluateWinCondition(MatchMode.Standard, 120f, 0, out WinningTeam winner, out _);
            Assert.True(ended);
            Assert.Equal(initialRole == PlayerRole.Seeker ? WinningTeam.Hiders : WinningTeam.Seekers, winner);
        }

        [Fact]
        public void EvaluateWinCondition_PracticeHider_EndsOnlyOnTimerExpiryWithDrawAndNoWinCredit()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(1), MatchMode.PracticeHider, new Random(1));

            Assert.False(engine.EvaluateWinCondition(MatchMode.PracticeHider, 60f, 0, out _, out _));

            Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeHider, 0f, 0, out WinningTeam winner, out string summary));
            Assert.Equal(WinningTeam.Draw, winner);
            Assert.Equal("Practice session complete.", summary);

            engine.AwardRoundWins(WinningTeam.Hiders, MatchMode.PracticeHider);
            Assert.Equal(0, engine.Participants[0].Wins);
        }

        [Fact]
        public void EvaluateWinCondition_PracticeSeeker_WinsOnZeroDecoysAndDrawsOnTimeoutOrKoWithoutWinInflation()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(1), MatchMode.PracticeSeeker, new Random(2));

            Assert.False(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 90f, 3, out _, out _));

            Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 90f, 0, out WinningTeam seekerWin, out _));
            Assert.Equal(WinningTeam.Seekers, seekerWin);

            // Practice mode must never inflate lifetime wins
            engine.AwardRoundWins(seekerWin, MatchMode.PracticeSeeker);
            Assert.Equal(0, engine.Participants[0].Wins);

            Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 0f, 2, out WinningTeam timeoutWinner, out _));
            Assert.Equal(WinningTeam.Draw, timeoutWinner);

            // Seeker KO ends PracticeSeeker in Draw
            engine.TryEliminateParticipant(0L, true, engine.Participants[0].PlayerId, engine.Participants[0].PlayerName, 0L, false, true);
            Assert.True(engine.EvaluateWinCondition(MatchMode.PracticeSeeker, 45f, 2, out WinningTeam koWinner, out _));
            Assert.Equal(WinningTeam.Draw, koWinner);
        }

        [Fact]
        public void AwardRoundWins_StandardMode_IncrementsWinningTeamOnly()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.Standard, new Random(21));

            engine.AwardRoundWins(WinningTeam.Hiders, MatchMode.Standard);
            foreach (MatchParticipant p in engine.Participants)
            {
                Assert.Equal(p.Role == PlayerRole.Hider ? 1 : 0, p.Wins);
            }
        }

        [Fact]
        public void SelectArenaName_SupportsRoundRobinExplicitAndRandomAcrossFiveArenas()
        {
            string[] arenas =
            {
                "TavernCourtyard",
                "BlackForestOutpost",
                "VikingMeadhall",
                "MountainKeep",
                "DvergrDockyard"
            };

            int cursor = 0;
            var rng = new Random(123);

            // Round-robin cycles cleanly through all 5 arenas and wraps
            for (int i = 0; i < 10; i++)
            {
                string picked = MatchSessionEngine.SelectArenaName(arenas, null, ref cursor, rng);
                Assert.Equal(arenas[i % arenas.Length], picked);
            }

            // Explicit case-insensitive selection does not advance cursor
            int savedCursor = cursor;
            string explicitPick = MatchSessionEngine.SelectArenaName(arenas, "mountainkeep", ref cursor, rng);
            Assert.Equal("MountainKeep", explicitPick);
            Assert.Equal(savedCursor, cursor);

            // Random selection chooses valid arenas with variety
            var seen = new HashSet<string>();
            for (int i = 0; i < 40; i++)
            {
                string randomPick = MatchSessionEngine.SelectArenaName(arenas, "random", ref cursor, rng);
                Assert.Contains(randomPick, arenas);
                seen.Add(randomPick);
            }

            Assert.True(seen.Count >= 4, $"Expected random selection to cover multiple arenas, saw {seen.Count}.");
        }

        [Fact]
        public void TryEliminateParticipant_HiderEnvironmentalOrOobDeath_GrantsZeroSeekerCredit()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(6), MatchMode.Standard, new Random(77));

            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider);
            var seekers = engine.Participants.Where(p => p.Role == PlayerRole.Seeker).ToList();

            bool eliminated = engine.TryEliminateParticipant(
                senderPeerUid: hider.PeerUid,
                isServerLocal: hider.PeerUid == 0L,
                victimPlayerId: hider.PlayerId,
                victimName: hider.PlayerName,
                killerPlayerId: 0L,
                infectedMode: false,
                isActiveHunt: true);

            Assert.True(eliminated);
            Assert.False(hider.Alive);
            Assert.Equal(PlayerRole.Spectator, hider.Role);
            foreach (MatchParticipant seeker in seekers)
            {
                Assert.Equal(0, seeker.Eliminations);
            }
        }

        [Fact]
        public void AssignRoles_SameNameDistinctPlayerIds_PreservesBothParticipantsIndependently()
        {
            var engine = new MatchSessionEngine();
            var duplicateNamePlayers = new List<MatchParticipant>
            {
                new MatchParticipant { PeerUid = 0L, PlayerId = 500L, PlayerName = "Viking", Alive = true },
                new MatchParticipant { PeerUid = 2001L, PlayerId = 501L, PlayerName = "Viking", Alive = true },
                new MatchParticipant { PeerUid = 2002L, PlayerId = 502L, PlayerName = "Shieldmaiden", Alive = true }
            };

            engine.AssignRoles(duplicateNamePlayers, MatchMode.Standard, new Random(19));

            Assert.Equal(3, engine.Participants.Count);
            Assert.Single(engine.Participants, p => p.PlayerId == 500L);
            Assert.Single(engine.Participants, p => p.PlayerId == 501L);

            MatchParticipant firstViking = engine.Participants.Single(p => p.PlayerId == 500L);
            MatchParticipant secondViking = engine.Participants.Single(p => p.PlayerId == 501L);
            Assert.Equal("Viking", firstViking.PlayerName);
            Assert.Equal("Viking", secondViking.PlayerName);

            // Eliminating one duplicate-named participant must not affect the other
            MatchParticipant victim = engine.Participants.First(p => p.Role == PlayerRole.Hider && p.PlayerName == "Viking");
            MatchParticipant seeker = engine.Participants.First(p => p.Role == PlayerRole.Seeker);
            MatchParticipant otherViking = victim.PlayerId == 500L ? secondViking : firstViking;

            bool eliminated = engine.TryEliminateParticipant(
                senderPeerUid: victim.PeerUid,
                isServerLocal: victim.PeerUid == 0L,
                victimPlayerId: victim.PlayerId,
                victimName: victim.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true);

            Assert.True(eliminated);
            Assert.False(victim.Alive);
            Assert.True(otherViking.Alive);
            Assert.Equal(1, seeker.Eliminations);
        }

        [Theory]
        [InlineData("Black Forest Outpost", "BlackForestOutpost")]
        [InlineData("Tavern Courtyard", "TavernCourtyard")]
        [InlineData("viking meadhall", "VikingMeadhall")]
        [InlineData("Mountain Keep", "MountainKeep")]
        [InlineData("Dvergr Dockyard", "DvergrDockyard")]
        public void SelectArenaName_SpaceNormalizedDisplayNames_MatchCanonicalArenaIds(string requested, string expected)
        {
            string[] arenas =
            {
                "TavernCourtyard",
                "BlackForestOutpost",
                "VikingMeadhall",
                "MountainKeep",
                "DvergrDockyard"
            };

            int cursor = 2;
            var rng = new Random(99);

            string picked = MatchSessionEngine.SelectArenaName(arenas, requested, ref cursor, rng);
            Assert.Equal(expected, picked);
            Assert.Equal(2, cursor);
        }
    }
}
