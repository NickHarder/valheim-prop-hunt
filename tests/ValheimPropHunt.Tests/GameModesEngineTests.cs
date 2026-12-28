using System;
using System.Collections.Generic;
using System.Linq;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class GameModesEngineTests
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
        [InlineData(2, MatchMode.Infected, 0, 1)]
        [InlineData(6, MatchMode.Infected, 0, 1)]
        [InlineData(10, MatchMode.Infected, 0, 1)]
        [InlineData(2, MatchMode.TagSwap, 0, 1)]
        [InlineData(6, MatchMode.TagSwap, 0, 1)]
        [InlineData(10, MatchMode.TagSwap, 0, 1)]
        [InlineData(6, MatchMode.PropRoulette, 0, 2)]
        [InlineData(6, MatchMode.Doppelganger, 0, 2)]
        [InlineData(6, MatchMode.FreezeTag, 0, 2)]
        [InlineData(6, MatchMode.PracticeHider, 0, 0)]
        [InlineData(6, MatchMode.PracticeSeeker, 0, 1)]
        [InlineData(6, MatchMode.Standard, 1, 1)]
        [InlineData(6, MatchMode.Standard, 3, 3)]
        [InlineData(6, MatchMode.Standard, 99, 5)]
        [InlineData(2, MatchMode.Standard, 5, 1)]
        [InlineData(6, MatchMode.Infected, 2, 2)]
        [InlineData(6, MatchMode.TagSwap, 4, 4)]
        [InlineData(6, MatchMode.PracticeHider, 3, 0)]
        [InlineData(6, MatchMode.PracticeSeeker, 3, 1)]
        [InlineData(1, MatchMode.Standard, 3, 0)]
        [InlineData(1, MatchMode.PracticeSeeker, 3, 1)]
        [InlineData(0, MatchMode.Standard, 3, 0)]
        public void ComputeSeekerCount_MultiModeAndOverrideClamping(
            int playerCount,
            MatchMode mode,
            int seekerCountOverride,
            int expectedSeekers)
        {
            Assert.Equal(expectedSeekers, MatchSessionEngine.ComputeSeekerCount(playerCount, mode, seekerCountOverride));
        }

        [Fact]
        public void AssignRoles_RespectsInfectedTagSwapSingleSeekerAndOverride()
        {
            var engine = new MatchSessionEngine();
            var players = MakePlayers(6);

            engine.AssignRoles(players, MatchMode.Infected, new Random(11));
            Assert.Equal(1, engine.SeekersAlive);
            Assert.Equal(5, engine.HidersAlive);

            engine.AssignRoles(players, MatchMode.TagSwap, new Random(12));
            Assert.Equal(1, engine.SeekersAlive);
            Assert.Equal(5, engine.HidersAlive);

            engine.AssignRoles(players, MatchMode.Standard, new Random(13), seekerCountOverride: 3);
            Assert.Equal(3, engine.SeekersAlive);
            Assert.Equal(3, engine.HidersAlive);

            // Override above playerCount - 1 clamps to playerCount - 1
            engine.AssignRoles(players, MatchMode.Standard, new Random(14), seekerCountOverride: 10);
            Assert.Equal(5, engine.SeekersAlive);
            Assert.Equal(1, engine.HidersAlive);
        }

        [Fact]
        public void Infected_ConvertsHiderWithBonusTimeAndAwardsCompetitiveWins()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(6), MatchMode.Infected, new Random(42));

            Assert.Equal(1, engine.SeekersAlive);
            Assert.Equal(5, engine.HidersAlive);
            Assert.Equal(0f, engine.LastEliminationBonusSeconds, 3);

            MatchParticipant alphaSeeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();

            // PreHide elimination does not infect or grant +15s bonus
            MatchParticipant preHideVictim = hiders[0];
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: preHideVictim.PeerUid,
                isServerLocal: preHideVictim.PeerUid == 0L,
                victimPlayerId: preHideVictim.PlayerId,
                victimName: preHideVictim.PlayerName,
                killerPlayerId: alphaSeeker.PlayerId,
                infectedMode: false,
                isActiveHunt: false,
                mode: MatchMode.Infected));
            Assert.Equal(PlayerRole.Spectator, preHideVictim.Role);
            Assert.False(preHideVictim.Alive);
            Assert.Equal(0f, engine.LastEliminationBonusSeconds, 3);

            // ActiveHunt elimination converts Hider to alive Seeker and grants +15s bonus
            MatchParticipant firstConverted = hiders[1];
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: firstConverted.PeerUid,
                isServerLocal: firstConverted.PeerUid == 0L,
                victimPlayerId: firstConverted.PlayerId,
                victimName: firstConverted.PlayerName,
                killerPlayerId: alphaSeeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.Infected));

            Assert.Equal(PlayerRole.Seeker, firstConverted.Role);
            Assert.True(firstConverted.Alive);
            Assert.False(firstConverted.IsFrozen);
            Assert.Equal(15f, engine.LastEliminationBonusSeconds, 3);
            Assert.Equal(2, engine.SeekersAlive);
            Assert.Equal(3, engine.HidersAlive);

            // Convert remaining Hiders so Seekers win
            for (int i = 2; i < hiders.Count; i++)
            {
                MatchParticipant victim = hiders[i];
                Assert.True(engine.TryEliminateParticipant(
                    senderPeerUid: victim.PeerUid,
                    isServerLocal: victim.PeerUid == 0L,
                    victimPlayerId: victim.PlayerId,
                    victimName: victim.PlayerName,
                    killerPlayerId: firstConverted.PlayerId,
                    infectedMode: false,
                    isActiveHunt: true,
                    mode: MatchMode.Infected));
                Assert.Equal(15f, engine.LastEliminationBonusSeconds, 3);
            }

            Assert.Equal(0, engine.HidersAlive);
            Assert.True(engine.EvaluateWinCondition(MatchMode.Infected, 45f, 0, out WinningTeam winner, out _));
            Assert.Equal(WinningTeam.Seekers, winner);

            engine.AwardRoundWins(winner, MatchMode.Infected);
            foreach (MatchParticipant p in engine.Participants)
            {
                Assert.Equal(p.Role == PlayerRole.Seeker ? 1 : 0, p.Wins);
            }
        }

        [Theory]
        [InlineData(MatchMode.PropRoulette)]
        [InlineData(MatchMode.Doppelganger)]
        public void PropRouletteAndDoppelganger_UseCompetitiveWinAndAwardRules(MatchMode mode)
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(6), mode, new Random(77));

            Assert.Equal(2, engine.SeekersAlive);
            Assert.Equal(4, engine.HidersAlive);

            MatchParticipant seeker = engine.Participants.First(p => p.Role == PlayerRole.Seeker);
            MatchParticipant hider = engine.Participants.First(p => p.Role == PlayerRole.Hider);

            // Standard spectator elimination with 0 bonus seconds
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: hider.PeerUid,
                isServerLocal: hider.PeerUid == 0L,
                victimPlayerId: hider.PlayerId,
                victimName: hider.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: mode));

            Assert.Equal(PlayerRole.Spectator, hider.Role);
            Assert.False(hider.Alive);
            Assert.Equal(0f, engine.LastEliminationBonusSeconds, 3);
            Assert.Equal(1, seeker.Eliminations);

            // Ongoing while both teams have alive players
            Assert.False(engine.EvaluateWinCondition(mode, 60f, 0, out _, out _));

            // Timer expiry awards Hider win and increments wins for Hiders
            Assert.True(engine.EvaluateWinCondition(mode, 0f, 0, out WinningTeam winner, out string summary));
            Assert.Equal(WinningTeam.Hiders, winner);
            Assert.Equal("3 Hider(s) survived the hunt!", summary);

            engine.AwardRoundWins(winner, mode);
            foreach (MatchParticipant p in engine.Participants)
            {
                Assert.Equal(p.Role == PlayerRole.Hider ? 1 : 0, p.Wins);
            }
        }

        [Fact]
        public void TagSwap_SwapsRolesCleanlyAndAwardsCurrentHidersAtZeroTimer()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(5), MatchMode.TagSwap, new Random(101));

            Assert.Equal(1, engine.SeekersAlive);
            Assert.Equal(4, engine.HidersAlive);

            MatchParticipant initialSeeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            MatchParticipant taggedHider = engine.Participants.First(p => p.Role == PlayerRole.Hider);

            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: taggedHider.PeerUid,
                isServerLocal: taggedHider.PeerUid == 0L,
                victimPlayerId: taggedHider.PlayerId,
                victimName: taggedHider.PlayerName,
                killerPlayerId: initialSeeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.TagSwap));

            // Roles swapped cleanly, both alive, zero Spectators
            Assert.Equal(PlayerRole.Seeker, taggedHider.Role);
            Assert.True(taggedHider.Alive);
            Assert.Equal(PlayerRole.Hider, initialSeeker.Role);
            Assert.True(initialSeeker.Alive);
            Assert.Equal(1, initialSeeker.Eliminations);
            Assert.Equal(0f, engine.LastEliminationBonusSeconds, 3);
            Assert.Equal(1, engine.SeekersAlive);
            Assert.Equal(4, engine.HidersAlive);
            Assert.DoesNotContain(engine.Participants, p => p.Role == PlayerRole.Spectator);

            // Match continues while time remains
            Assert.False(engine.EvaluateWinCondition(MatchMode.TagSwap, 30f, 0, out _, out _));

            // Timer expiry awards win to whoever holds Hider role at 0:00
            Assert.True(engine.EvaluateWinCondition(MatchMode.TagSwap, 0f, 0, out WinningTeam winner, out string summary));
            Assert.Equal(WinningTeam.Hiders, winner);
            Assert.Equal("4 Hider(s) held the disguise at 0:00!", summary);

            engine.AwardRoundWins(winner, MatchMode.TagSwap);
            Assert.Equal(1, initialSeeker.Wins);
            Assert.Equal(0, taggedHider.Wins);
        }

        [Fact]
        public void TagSwap_DisconnectEdgeCases_HandleSeekerLeaveHiderLeaveAndAllLeftDraw()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(2), MatchMode.TagSwap, new Random(5));

            MatchParticipant seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            MatchParticipant hider = engine.Participants.Single(p => p.Role == PlayerRole.Hider);

            // All Hiders leave -> Seekers win
            Assert.True(engine.MarkDisconnected(hider.PeerUid));
            Assert.True(engine.EvaluateWinCondition(MatchMode.TagSwap, 90f, 0, out WinningTeam seekerWin, out string hidersLeftSummary));
            Assert.Equal(WinningTeam.Seekers, seekerWin);
            Assert.Equal("All Hiders left the match!", hidersLeftSummary);

            // All participants leave -> Draw
            Assert.True(engine.MarkDisconnected(seeker.PeerUid));
            Assert.True(engine.EvaluateWinCondition(MatchMode.TagSwap, 90f, 0, out WinningTeam drawWin, out string allLeftSummary));
            Assert.Equal(WinningTeam.Draw, drawWin);
            Assert.Equal("All participants left the match.", allLeftSummary);

            // Fresh round: all Seekers leave -> Hiders win
            engine.AssignRoles(MakePlayers(2), MatchMode.TagSwap, new Random(6));
            MatchParticipant seeker2 = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            Assert.True(engine.MarkDisconnected(seeker2.PeerUid));
            Assert.True(engine.EvaluateWinCondition(MatchMode.TagSwap, 90f, 0, out WinningTeam hiderWin, out string seekersLeftSummary));
            Assert.Equal(WinningTeam.Hiders, hiderWin);
            Assert.Equal("All Seekers left or were knocked out!", seekersLeftSummary);
        }

        [Fact]
        public void FreezeTag_PetrifiesRejectsDuplicateRescuesWithTeamSaviorAndTriggersImmediateWin()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.FreezeTag, new Random(88));

            MatchParticipant seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            Assert.Equal(3, hiders.Count);

            MatchParticipant h0 = hiders[0];
            MatchParticipant h1 = hiders[1];
            MatchParticipant h2 = hiders[2];

            // Freeze h0
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: h0.PeerUid,
                isServerLocal: h0.PeerUid == 0L,
                victimPlayerId: h0.PlayerId,
                victimName: h0.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.FreezeTag));

            Assert.True(h0.Alive);
            Assert.True(h0.IsFrozen);
            Assert.Equal(PlayerRole.Hider, h0.Role);
            Assert.Equal(1, seeker.Eliminations);
            Assert.Equal(1, engine.FrozenHidersCount);
            Assert.Equal(2, engine.UnfrozenHidersAlive);
            Assert.Equal(3, engine.HidersAlive);

            // Duplicate hit on already-frozen Hider returns false with no extra credit
            Assert.False(engine.TryEliminateParticipant(
                senderPeerUid: h0.PeerUid,
                isServerLocal: h0.PeerUid == 0L,
                victimPlayerId: h0.PlayerId,
                victimName: h0.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.FreezeTag));
            Assert.Equal(1, seeker.Eliminations);

            // Invalid rescue checks
            Assert.False(engine.TryRescueFrozenHider(h0.PlayerId, h0.PlayerId));       // self-rescue
            Assert.False(engine.TryRescueFrozenHider(seeker.PlayerId, h0.PlayerId));   // Seeker cannot rescue
            Assert.False(engine.TryRescueFrozenHider(h1.PlayerId, h2.PlayerId));       // target not frozen

            // Valid rescue by unfrozen teammate h1
            Assert.True(engine.TryRescueFrozenHider(h1.PlayerId, h0.PlayerId));
            Assert.False(h0.IsFrozen);
            Assert.Equal(1, h1.RoundRescues);
            Assert.Equal(0, engine.FrozenHidersCount);
            Assert.Equal(3, engine.UnfrozenHidersAlive);

            List<string> singularAwards = engine.BuildPartyAwards();
            Assert.Contains($"Team Savior: {h1.PlayerName} (1 rescue)", singularAwards);

            // Freeze h0 again and rescue a second time to verify plural formatting
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: h0.PeerUid,
                isServerLocal: h0.PeerUid == 0L,
                victimPlayerId: h0.PlayerId,
                victimName: h0.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.FreezeTag));
            Assert.True(engine.TryRescueFrozenHider(h1.PlayerId, h0.PlayerId));
            Assert.Equal(2, h1.RoundRescues);
            Assert.Contains($"Team Savior: {h1.PlayerName} (2 rescues)", engine.BuildPartyAwards());

            // Freeze all three Hiders simultaneously -> immediate Seeker win
            foreach (MatchParticipant h in hiders)
            {
                Assert.True(engine.TryEliminateParticipant(
                    senderPeerUid: h.PeerUid,
                    isServerLocal: h.PeerUid == 0L,
                    victimPlayerId: h.PlayerId,
                    victimName: h.PlayerName,
                    killerPlayerId: seeker.PlayerId,
                    infectedMode: false,
                    isActiveHunt: true,
                    mode: MatchMode.FreezeTag));
            }

            Assert.Equal(0, engine.UnfrozenHidersAlive);
            Assert.Equal(3, engine.FrozenHidersCount);
            Assert.True(engine.EvaluateWinCondition(MatchMode.FreezeTag, 110f, 0, out WinningTeam winner, out string summary));
            Assert.Equal(WinningTeam.Seekers, winner);
            Assert.Equal("All Hiders were petrified!", summary);

            // Next round resets IsFrozen and RoundRescues
            engine.AssignRoles(MakePlayers(4), MatchMode.FreezeTag, new Random(89));
            Assert.All(engine.Participants, p =>
            {
                Assert.False(p.IsFrozen);
                Assert.Equal(0, p.RoundRescues);
            });
            Assert.Empty(engine.BuildPartyAwards());
        }

        [Fact]
        public void FreezeTag_DisconnectingLastUnfrozenHiderWhileAnotherIsFrozen_TriggersSeekerWin()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(3), MatchMode.FreezeTag, new Random(202));

            MatchParticipant seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            Assert.Equal(2, hiders.Count);

            // Freeze first Hider
            MatchParticipant frozenHider = hiders[0];
            MatchParticipant lastUnfrozen = hiders[1];

            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: frozenHider.PeerUid,
                isServerLocal: frozenHider.PeerUid == 0L,
                victimPlayerId: frozenHider.PlayerId,
                victimName: frozenHider.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.FreezeTag));

            Assert.Equal(1, engine.FrozenHidersCount);
            Assert.Equal(1, engine.UnfrozenHidersAlive);
            Assert.False(engine.EvaluateWinCondition(MatchMode.FreezeTag, 90f, 0, out _, out _));

            // Timer expiry while 1 unfrozen Hider remains -> Hiders win
            Assert.True(engine.EvaluateWinCondition(MatchMode.FreezeTag, 0f, 0, out WinningTeam timeoutWinner, out string timeoutSummary));
            Assert.Equal(WinningTeam.Hiders, timeoutWinner);
            Assert.Equal("1 unfrozen Hider(s) survived the hunt!", timeoutSummary);

            // Disconnect the last unfrozen Hider -> Seekers immediately win because all remaining Hiders are frozen
            Assert.True(engine.MarkDisconnected(lastUnfrozen.PeerUid));
            Assert.Equal(0, engine.UnfrozenHidersAlive);
            Assert.Equal(1, engine.FrozenHidersCount);

            Assert.True(engine.EvaluateWinCondition(MatchMode.FreezeTag, 75f, 0, out WinningTeam dcWinner, out string dcSummary));
            Assert.Equal(WinningTeam.Seekers, dcWinner);
            Assert.Equal("All Hiders were petrified!", dcSummary);

            // Disconnecting the frozen Hider clears IsFrozen too
            Assert.True(engine.MarkDisconnected(frozenHider.PeerUid));
            Assert.False(frozenHider.IsFrozen);
            Assert.Equal(0, engine.FrozenHidersCount);
            Assert.True(engine.EvaluateWinCondition(MatchMode.FreezeTag, 75f, 0, out WinningTeam allGoneWinner, out string allGoneSummary));
            Assert.Equal(WinningTeam.Seekers, allGoneWinner);
            Assert.Equal("All Hiders were eliminated!", allGoneSummary);
        }
    }
}
