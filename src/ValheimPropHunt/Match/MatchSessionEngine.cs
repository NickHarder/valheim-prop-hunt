using System;
using System.Collections.Generic;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Match
{
    public sealed class MatchParticipant
    {
        public long PeerUid { get; set; }
        public long PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public PlayerRole Role { get; set; } = PlayerRole.None;
        public bool Alive { get; set; } = true;
        public int Wins { get; set; }
        public int Eliminations { get; set; }
        public int RoundEliminations { get; set; }
        public float PlainSightSeconds { get; set; }
        public int RoundTaunts { get; set; }
        public int RoundWhiffs { get; set; }
        public int RoundDecoysBaited { get; set; }
        public float SurvivalScore { get; set; }
        public float TinySurvivalSeconds { get; set; }
        public float DisguiseHoldSeconds { get; set; }
        public bool IsFrozen { get; set; }
        public bool IsDisconnected { get; set; }
        public int RoundRescues { get; set; }
        public int AnkleBiterTackles { get; set; }
        public int GuessWhoTasksCompleted { get; set; }
    }

    /// <summary>
    /// Pure-C# match session state and rules engine (no Unity/BepInEx/Jotunn dependencies)
    /// so all role rotation, combat credit, disconnect, win condition, and arena cycling
    /// invariants can be exhaustively verified in unit tests.
    /// </summary>
    public sealed class MatchSessionEngine
    {
        private readonly List<MatchParticipant> _participants = new List<MatchParticipant>();
        private readonly HashSet<long> _previousSeekerKeys = new HashSet<long>();
        private readonly Dictionary<long, int> _lifetimeWinsByPlayerId = new Dictionary<long, int>();
        private readonly Dictionary<long, int> _lifetimeElimsByPlayerId = new Dictionary<long, int>();
        private readonly Dictionary<long, string> _latestNameByPlayerId = new Dictionary<long, string>();
        private readonly Dictionary<string, int> _legacyWinsByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _legacyElimsByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _voteOptions = new List<string>();
        private readonly Dictionary<long, int> _votesByVoterKey = new Dictionary<long, int>();

        public IReadOnlyList<MatchParticipant> Participants => _participants;
        public IReadOnlyCollection<long> PreviousSeekerKeys => _previousSeekerKeys;
        public IReadOnlyList<string> CurrentVoteOptions => _voteOptions;
        public bool HasActiveMapVote => _voteOptions.Count > 0;
        public int TotalVotesCast => _votesByVoterKey.Count;

        public int HidersAlive
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (!_participants[i].IsDisconnected && _participants[i].Alive && _participants[i].Role == PlayerRole.Hider)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int UnfrozenHidersAlive
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (!_participants[i].IsDisconnected && _participants[i].Alive && _participants[i].Role == PlayerRole.Hider && !_participants[i].IsFrozen)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int FrozenHidersCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (!_participants[i].IsDisconnected && _participants[i].Alive && _participants[i].Role == PlayerRole.Hider && _participants[i].IsFrozen)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public float LastEliminationBonusSeconds { get; private set; }

        public int SeekersAlive
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (!_participants[i].IsDisconnected && _participants[i].Alive && _participants[i].Role == PlayerRole.Seeker)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int GetLifetimeWins(long playerId)
        {
            if (playerId == 0L)
            {
                return 0;
            }

            return _lifetimeWinsByPlayerId.TryGetValue(playerId, out int value) ? value : 0;
        }

        public int GetLifetimeEliminations(long playerId)
        {
            if (playerId == 0L)
            {
                return 0;
            }

            return _lifetimeElimsByPlayerId.TryGetValue(playerId, out int value) ? value : 0;
        }

        public string GetLifetimePlayerName(long playerId)
        {
            if (playerId == 0L)
            {
                return string.Empty;
            }

            return _latestNameByPlayerId.TryGetValue(playerId, out string name) ? name : string.Empty;
        }

        public void GetLifetimeStats(long playerId, out int wins, out int eliminations)
        {
            wins = GetLifetimeWins(playerId);
            eliminations = GetLifetimeEliminations(playerId);
        }

        public int GetLifetimeWins(string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
            {
                return 0;
            }

            int best = -1;
            foreach (KeyValuePair<long, string> kvp in _latestNameByPlayerId)
            {
                if (string.Equals(kvp.Value, playerName, StringComparison.OrdinalIgnoreCase) &&
                    _lifetimeWinsByPlayerId.TryGetValue(kvp.Key, out int val) &&
                    val > best)
                {
                    best = val;
                }
            }

            if (best >= 0)
            {
                return best;
            }

            return _legacyWinsByName.TryGetValue(playerName, out int legacy) ? legacy : 0;
        }

        public int GetLifetimeEliminations(string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
            {
                return 0;
            }

            int best = -1;
            foreach (KeyValuePair<long, string> kvp in _latestNameByPlayerId)
            {
                if (string.Equals(kvp.Value, playerName, StringComparison.OrdinalIgnoreCase) &&
                    _lifetimeElimsByPlayerId.TryGetValue(kvp.Key, out int val) &&
                    val > best)
                {
                    best = val;
                }
            }

            if (best >= 0)
            {
                return best;
            }

            return _legacyElimsByName.TryGetValue(playerName, out int legacy) ? legacy : 0;
        }

        public void ClearCurrentParticipants()
        {
            _participants.Clear();
            LastEliminationBonusSeconds = 0f;
        }

        public void ResetSession()
        {
            _participants.Clear();
            _previousSeekerKeys.Clear();
            _lifetimeWinsByPlayerId.Clear();
            _lifetimeElimsByPlayerId.Clear();
            _latestNameByPlayerId.Clear();
            _legacyWinsByName.Clear();
            _legacyElimsByName.Clear();
            LastEliminationBonusSeconds = 0f;
            ClearMapVote();
        }

        public bool AddLateSpectator(long peerUid, long playerId, string playerName)
        {
            MatchParticipant existing = FindParticipant(playerId, peerUid, playerName);
            if (existing == null && playerId == 0L && !string.IsNullOrEmpty(playerName))
            {
                MatchParticipant byName = FindParticipant(0L, 0L, playerName);
                if (byName != null && byName.IsDisconnected)
                {
                    existing = byName;
                }
            }

            if (existing != null)
            {
                if (existing.IsDisconnected)
                {
                    existing.PeerUid = peerUid;
                    existing.IsDisconnected = false;
                    existing.Role = PlayerRole.Spectator;
                    existing.Alive = false;
                    existing.IsFrozen = false;
                    if (!string.IsNullOrEmpty(playerName))
                    {
                        existing.PlayerName = playerName;
                        if (playerId != 0L)
                        {
                            _latestNameByPlayerId[playerId] = playerName;
                        }
                    }

                    return true;
                }

                return false;
            }

            string name = playerName ?? string.Empty;
            int wins = playerId != 0L ? GetLifetimeWins(playerId) : GetLifetimeWins(name);
            int elims = playerId != 0L ? GetLifetimeEliminations(playerId) : GetLifetimeEliminations(name);

            if (playerId != 0L && !string.IsNullOrEmpty(name))
            {
                _latestNameByPlayerId[playerId] = name;
            }

            _participants.Add(new MatchParticipant
            {
                PeerUid = peerUid,
                PlayerId = playerId,
                PlayerName = name,
                Role = PlayerRole.Spectator,
                Alive = false,
                Wins = wins,
                Eliminations = elims,
                RoundEliminations = 0,
                PlainSightSeconds = 0f,
                RoundTaunts = 0,
                RoundWhiffs = 0,
                RoundDecoysBaited = 0,
                SurvivalScore = 0f,
                TinySurvivalSeconds = 0f,
                DisguiseHoldSeconds = 0f,
                IsFrozen = false,
                IsDisconnected = false,
                RoundRescues = 0,
                AnkleBiterTackles = 0,
                GuessWhoTasksCompleted = 0
            });

            return true;
        }

        public static int ComputeSeekerCount(int playerCount, MatchMode mode)
        {
            return ComputeSeekerCount(playerCount, mode, 0);
        }

        public static int ComputeSeekerCount(int playerCount, MatchMode mode, int seekerCountOverride)
        {
            if (playerCount <= 0)
            {
                return 0;
            }

            if (playerCount == 1)
            {
                return mode == MatchMode.PracticeSeeker ? 1 : 0;
            }

            if (mode == MatchMode.PracticeHider)
            {
                return 0;
            }

            if (mode == MatchMode.PracticeSeeker)
            {
                return 1;
            }

            if (seekerCountOverride > 0)
            {
                return Math.Min(playerCount - 1, Math.Max(1, seekerCountOverride));
            }

            if (mode == MatchMode.Infected || mode == MatchMode.TagSwap)
            {
                return 1;
            }

            return Math.Min(playerCount - 1, Math.Max(1, (playerCount + 2) / 4));
        }

        public void AssignRoles(IReadOnlyList<MatchParticipant> incoming, MatchMode mode, Random rng)
        {
            AssignRoles(incoming, mode, rng, 0);
        }

        public void AssignRoles(IReadOnlyList<MatchParticipant> incoming, MatchMode mode, Random rng, int seekerCountOverride = 0)
        {
            _participants.Clear();
            LastEliminationBonusSeconds = 0f;
            if (incoming == null || incoming.Count == 0)
            {
                return;
            }

            rng = rng ?? new Random();

            for (int i = 0; i < incoming.Count; i++)
            {
                MatchParticipant src = incoming[i];
                if (src == null)
                {
                    continue;
                }

                string name = src.PlayerName ?? string.Empty;
                bool hasIdentity = src.PlayerId != 0L || src.PeerUid != 0L;
                bool duplicate = false;
                for (int j = 0; j < _participants.Count; j++)
                {
                    MatchParticipant existing = _participants[j];
                    if (hasIdentity)
                    {
                        if ((src.PlayerId != 0L && existing.PlayerId == src.PlayerId) ||
                            (src.PeerUid != 0L && existing.PeerUid == src.PeerUid))
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    else if (existing.PlayerId == 0L && existing.PeerUid == 0L &&
                             !string.IsNullOrEmpty(name) &&
                             string.Equals(existing.PlayerName, name, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    continue;
                }

                int wins;
                int elims;
                if (src.PlayerId != 0L)
                {
                    wins = Math.Max(src.Wins, GetLifetimeWins(src.PlayerId));
                    elims = Math.Max(src.Eliminations, GetLifetimeEliminations(src.PlayerId));
                    _lifetimeWinsByPlayerId[src.PlayerId] = wins;
                    _lifetimeElimsByPlayerId[src.PlayerId] = elims;
                    if (!string.IsNullOrEmpty(name))
                    {
                        _latestNameByPlayerId[src.PlayerId] = name;
                    }
                }
                else
                {
                    wins = Math.Max(src.Wins, GetLifetimeWins(name));
                    elims = Math.Max(src.Eliminations, GetLifetimeEliminations(name));
                    if (!string.IsNullOrEmpty(name))
                    {
                        _legacyWinsByName[name] = wins;
                        _legacyElimsByName[name] = elims;
                    }
                }

                _participants.Add(new MatchParticipant
                {
                    PeerUid = src.PeerUid,
                    PlayerId = src.PlayerId,
                    PlayerName = name,
                    Role = PlayerRole.None,
                    Alive = true,
                    Wins = wins,
                    Eliminations = elims,
                    RoundEliminations = 0,
                    PlainSightSeconds = 0f,
                    RoundTaunts = 0,
                    RoundWhiffs = 0,
                    RoundDecoysBaited = 0,
                    SurvivalScore = 0f,
                    TinySurvivalSeconds = 0f,
                    DisguiseHoldSeconds = 0f,
                    IsFrozen = false,
                    RoundRescues = 0,
                    AnkleBiterTackles = 0,
                    GuessWhoTasksCompleted = 0
                });
            }

            if (_participants.Count == 0)
            {
                return;
            }

            if (_participants.Count == 1)
            {
                if (mode == MatchMode.PracticeSeeker)
                {
                    _participants[0].Role = PlayerRole.Seeker;
                    _participants[0].Alive = true;
                }
                else
                {
                    _participants[0].Role = PlayerRole.Hider;
                    _participants[0].Alive = true;
                }

                return;
            }

            int seekerTargetCount = ComputeSeekerCount(_participants.Count, mode, seekerCountOverride);
            var shuffled = new List<MatchParticipant>(_participants);
            ShuffleList(shuffled, rng);

            var nonPrevious = new List<MatchParticipant>();
            var previous = new List<MatchParticipant>();
            for (int i = 0; i < shuffled.Count; i++)
            {
                long key = GetRotationKey(shuffled[i]);
                if (_previousSeekerKeys.Contains(key))
                {
                    previous.Add(shuffled[i]);
                }
                else
                {
                    nonPrevious.Add(shuffled[i]);
                }
            }

            var chosenSeekers = new HashSet<MatchParticipant>();
            for (int i = 0; i < nonPrevious.Count && chosenSeekers.Count < seekerTargetCount; i++)
            {
                chosenSeekers.Add(nonPrevious[i]);
            }

            for (int i = 0; i < previous.Count && chosenSeekers.Count < seekerTargetCount; i++)
            {
                chosenSeekers.Add(previous[i]);
            }

            _previousSeekerKeys.Clear();
            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (chosenSeekers.Contains(p))
                {
                    p.Role = PlayerRole.Seeker;
                    _previousSeekerKeys.Add(GetRotationKey(p));
                }
                else
                {
                    p.Role = PlayerRole.Hider;
                }

                p.Alive = true;
            }
        }

        public void AssignAllHumansAsSeekers(IReadOnlyList<MatchParticipant> incoming)
        {
            _participants.Clear();
            LastEliminationBonusSeconds = 0f;
            if (incoming == null || incoming.Count == 0)
            {
                return;
            }

            for (int i = 0; i < incoming.Count; i++)
            {
                MatchParticipant src = incoming[i];
                if (src == null)
                {
                    continue;
                }

                string name = src.PlayerName ?? string.Empty;
                bool hasIdentity = src.PlayerId != 0L || src.PeerUid != 0L;
                bool duplicate = false;
                for (int j = 0; j < _participants.Count; j++)
                {
                    MatchParticipant existing = _participants[j];
                    if (hasIdentity)
                    {
                        if ((src.PlayerId != 0L && existing.PlayerId == src.PlayerId) ||
                            (src.PeerUid != 0L && existing.PeerUid == src.PeerUid))
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    else if (existing.PlayerId == 0L && existing.PeerUid == 0L &&
                             !string.IsNullOrEmpty(name) &&
                             string.Equals(existing.PlayerName, name, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    continue;
                }

                int wins;
                int elims;
                if (src.PlayerId != 0L)
                {
                    wins = Math.Max(src.Wins, GetLifetimeWins(src.PlayerId));
                    elims = Math.Max(src.Eliminations, GetLifetimeEliminations(src.PlayerId));
                    _lifetimeWinsByPlayerId[src.PlayerId] = wins;
                    _lifetimeElimsByPlayerId[src.PlayerId] = elims;
                    if (!string.IsNullOrEmpty(name))
                    {
                        _latestNameByPlayerId[src.PlayerId] = name;
                    }
                }
                else
                {
                    wins = Math.Max(src.Wins, GetLifetimeWins(name));
                    elims = Math.Max(src.Eliminations, GetLifetimeEliminations(name));
                    if (!string.IsNullOrEmpty(name))
                    {
                        _legacyWinsByName[name] = wins;
                        _legacyElimsByName[name] = elims;
                    }
                }

                _participants.Add(new MatchParticipant
                {
                    PeerUid = src.PeerUid,
                    PlayerId = src.PlayerId,
                    PlayerName = name,
                    Role = PlayerRole.Seeker,
                    Alive = true,
                    Wins = wins,
                    Eliminations = elims,
                    RoundEliminations = 0,
                    PlainSightSeconds = 0f,
                    RoundTaunts = 0,
                    RoundWhiffs = 0,
                    RoundDecoysBaited = 0,
                    SurvivalScore = 0f,
                    TinySurvivalSeconds = 0f,
                    DisguiseHoldSeconds = 0f,
                    IsFrozen = false,
                    RoundRescues = 0,
                    AnkleBiterTackles = 0,
                    GuessWhoTasksCompleted = 0
                });
            }
        }

        public static bool ShouldUseCoopSeekerVsBotHiders(
            MatchMode mode,
            int configuredHiderBots,
            int humanCount,
            bool hiderBotsSupportedForMode)
        {
            return mode.IsCompetitive() &&
                   configuredHiderBots > 0 &&
                   hiderBotsSupportedForMode &&
                   humanCount >= 1;
        }

        public static bool ShouldUseCoopSeekerVsBotHiders(
            MatchMode mode,
            int configuredHiderBots,
            int configuredSeekerBots,
            int humanCount,
            bool hiderBotsSupportedForMode = true)
        {
            return configuredSeekerBots == 0 &&
                   ShouldUseCoopSeekerVsBotHiders(mode, configuredHiderBots, humanCount, hiderBotsSupportedForMode);
        }

        public bool PromoteFallbackHiderFromSeekers(Random rng)
        {
            if (HidersAlive > 0 || _participants.Count == 0)
            {
                return false;
            }

            var aliveSeekers = new List<MatchParticipant>();
            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (!p.IsDisconnected && p.Alive && p.Role == PlayerRole.Seeker)
                {
                    aliveSeekers.Add(p);
                }
            }

            if (aliveSeekers.Count == 0)
            {
                return false;
            }

            int pickIdx = rng != null ? rng.Next(0, aliveSeekers.Count) : 0;
            MatchParticipant chosen = aliveSeekers[pickIdx];
            chosen.Role = PlayerRole.Hider;
            chosen.Alive = true;
            chosen.IsFrozen = false;
            return true;
        }

        public bool TryTagSwapSeekerOntoBotHider(long attackerPlayerId)
        {
            if (attackerPlayerId == 0L)
            {
                return false;
            }

            MatchParticipant attacker = FindParticipant(attackerPlayerId);
            if (attacker == null || attacker.IsDisconnected || !attacker.Alive || attacker.Role != PlayerRole.Seeker)
            {
                return false;
            }

            RecordBotElimination(attackerPlayerId);
            attacker.Role = PlayerRole.Hider;
            attacker.Alive = true;
            attacker.IsFrozen = false;
            return true;
        }

        public bool RecordBotElimination(long killerPlayerId)
        {
            if (killerPlayerId == 0L)
            {
                return false;
            }

            MatchParticipant killer = FindParticipant(killerPlayerId);
            if (killer == null || !killer.Alive || killer.Role != PlayerRole.Seeker)
            {
                return false;
            }

            killer.Eliminations++;
            killer.RoundEliminations++;
            if (killer.PlayerId != 0L)
            {
                _lifetimeElimsByPlayerId[killer.PlayerId] = killer.Eliminations;
                if (!string.IsNullOrEmpty(killer.PlayerName))
                {
                    _latestNameByPlayerId[killer.PlayerId] = killer.PlayerName;
                }
            }
            else if (!string.IsNullOrEmpty(killer.PlayerName))
            {
                _legacyElimsByName[killer.PlayerName] = killer.Eliminations;
            }

            return true;
        }

        public bool RecordAnkleBiterTackle(long playerId)
        {
            if (playerId == 0L)
            {
                return false;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant == null || !participant.Alive || participant.Role != PlayerRole.Hider || participant.IsFrozen)
            {
                return false;
            }

            participant.AnkleBiterTackles++;
            participant.SurvivalScore += 10f;
            return true;
        }

        public bool RecordGuessWhoTaskCompleted(long playerId, float bonusPoints = 30f)
        {
            if (playerId == 0L)
            {
                return false;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant == null ||
                participant.IsDisconnected ||
                !participant.Alive ||
                participant.Role != PlayerRole.Hider ||
                participant.IsFrozen)
            {
                return false;
            }

            participant.GuessWhoTasksCompleted++;
            if (!float.IsNaN(bonusPoints) && !float.IsInfinity(bonusPoints) && bonusPoints > 0f)
            {
                participant.SurvivalScore += bonusPoints;
            }

            return true;
        }

        public bool TryEliminateParticipant(
            long senderPeerUid,
            bool isServerLocal,
            long victimPlayerId,
            string victimName,
            long killerPlayerId,
            bool infectedMode,
            bool isActiveHunt)
        {
            return TryEliminateParticipant(
                senderPeerUid,
                isServerLocal,
                victimPlayerId,
                victimName,
                killerPlayerId,
                infectedMode,
                isActiveHunt,
                infectedMode ? MatchMode.Infected : MatchMode.Standard);
        }

        public bool TryEliminateParticipant(
            long senderPeerUid,
            bool isServerLocal,
            long victimPlayerId,
            string victimName,
            long killerPlayerId,
            bool infectedMode,
            bool isActiveHunt,
            MatchMode mode)
        {
            LastEliminationBonusSeconds = 0f;

            MatchParticipant victim = FindParticipant(victimPlayerId, isServerLocal ? 0L : senderPeerUid, victimName);
            if (victim == null)
            {
                return false;
            }

            if (!isServerLocal && victim.PeerUid != senderPeerUid)
            {
                return false;
            }

            if (!victim.Alive)
            {
                return false;
            }

            PlayerRole prevRole = victim.Role;
            if (prevRole == PlayerRole.Seeker)
            {
                victim.Alive = false;
                victim.Role = PlayerRole.Spectator;
                victim.IsFrozen = false;
                return true;
            }

            if (prevRole == PlayerRole.Hider)
            {
                if (isActiveHunt && mode == MatchMode.FreezeTag)
                {
                    if (victim.IsFrozen)
                    {
                        return false;
                    }

                    CreditKillerForHiderElimination(victim, killerPlayerId);
                    victim.IsFrozen = true;
                    victim.Alive = true;
                    return true;
                }

                if (isActiveHunt && mode == MatchMode.TagSwap)
                {
                    CreditKillerForHiderElimination(victim, killerPlayerId);
                    victim.Role = PlayerRole.Seeker;
                    victim.Alive = true;
                    victim.IsFrozen = false;

                    if (killerPlayerId != 0L)
                    {
                        MatchParticipant killer = FindParticipant(killerPlayerId);
                        if (killer != null && killer != victim && killer.Alive && killer.Role == PlayerRole.Seeker)
                        {
                            killer.Role = PlayerRole.Hider;
                            killer.Alive = true;
                            killer.IsFrozen = false;
                        }
                    }

                    return true;
                }

                if (isActiveHunt && (mode == MatchMode.Infected || infectedMode))
                {
                    CreditKillerForHiderElimination(victim, killerPlayerId);
                    victim.Role = PlayerRole.Seeker;
                    victim.Alive = true;
                    victim.IsFrozen = false;
                    LastEliminationBonusSeconds = 15f;
                    return true;
                }

                CreditKillerForHiderElimination(victim, killerPlayerId);
                victim.Role = PlayerRole.Spectator;
                victim.Alive = false;
                victim.IsFrozen = false;
                return true;
            }

            return false;
        }

        public bool TryRescueFrozenHider(long rescuerPlayerId, long frozenVictimPlayerId)
        {
            if (rescuerPlayerId == 0L || frozenVictimPlayerId == 0L)
            {
                return false;
            }

            MatchParticipant rescuer = FindParticipant(rescuerPlayerId);
            MatchParticipant victim = FindParticipant(frozenVictimPlayerId);
            if (rescuer == null ||
                victim == null ||
                rescuer == victim ||
                !rescuer.Alive ||
                rescuer.Role != PlayerRole.Hider ||
                rescuer.IsFrozen ||
                !victim.Alive ||
                victim.Role != PlayerRole.Hider ||
                !victim.IsFrozen)
            {
                return false;
            }

            victim.IsFrozen = false;
            rescuer.RoundRescues++;
            return true;
        }

        public bool MarkDisconnected(long peerUid)
        {
            bool changed = false;
            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (p.PeerUid != peerUid)
                {
                    continue;
                }

                if (!p.IsDisconnected || p.Alive || p.IsFrozen || p.Role == PlayerRole.Hider || p.Role == PlayerRole.Seeker)
                {
                    p.IsDisconnected = true;
                    p.Alive = false;
                    p.IsFrozen = false;
                    if (p.Role == PlayerRole.Hider || p.Role == PlayerRole.Seeker)
                    {
                        p.Role = PlayerRole.Spectator;
                    }

                    changed = true;
                }
            }

            return changed;
        }

        public bool ShouldAbortPreHideForDisconnects(
            PropHuntPhase phase,
            MatchMode mode,
            int botSeekerCount = 0,
            int botHiderCount = 0)
        {
            if (phase != PropHuntPhase.PreHide || mode.IsPractice())
            {
                return false;
            }

            int connectedSeekers = 0;
            int connectedHiders = 0;
            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (p.IsDisconnected || !p.Alive)
                {
                    continue;
                }

                if (p.Role == PlayerRole.Seeker)
                {
                    connectedSeekers++;
                }
                else if (p.Role == PlayerRole.Hider)
                {
                    connectedHiders++;
                }
            }

            bool noSeekers = connectedSeekers == 0 && botSeekerCount <= 0;
            bool noHiders = connectedHiders == 0 && botHiderCount <= 0;
            return noSeekers || noHiders;
        }

        public static string SanitizeDisguiseName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            const int maxLen = 48;
            var chars = new char[Math.Min(raw.Length, maxLen)];
            int len = 0;
            for (int i = 0; i < raw.Length && len < maxLen; i++)
            {
                char c = raw[i];
                if (c == '<' || c == '>' || c == '\r' || c == '\n')
                {
                    continue;
                }

                chars[len++] = c;
            }

            return new string(chars, 0, len).Trim();
        }

        public static bool IsTagSwapRangeValid(float distanceMeters)
        {
            return !float.IsNaN(distanceMeters) &&
                   !float.IsInfinity(distanceMeters) &&
                   distanceMeters >= 0f &&
                   distanceMeters <= 9.5f;
        }

        public static bool ShouldAutoChainNextRound(
            bool partyHubLegActive,
            int completedRounds,
            int targetRounds,
            bool autoChainRounds,
            bool explicitStopRequested)
        {
            if (explicitStopRequested)
            {
                return false;
            }

            if (partyHubLegActive)
            {
                return completedRounds < targetRounds;
            }

            return autoChainRounds;
        }

        public void AddSurvivalScoreBonus(long playerId, float bonusPoints)
        {
            if (playerId == 0L || bonusPoints <= 0f || float.IsNaN(bonusPoints) || float.IsInfinity(bonusPoints))
            {
                return;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant != null && !participant.IsDisconnected && participant.Alive && participant.Role == PlayerRole.Hider)
            {
                participant.SurvivalScore += bonusPoints;
            }
        }

        public bool EvaluateWinCondition(
            MatchMode mode,
            float remainingSec,
            int decoysRemaining,
            out WinningTeam winner,
            out string summary)
        {
            return EvaluateWinCondition(mode, remainingSec, decoysRemaining, out winner, out summary, 0, 0);
        }

        public bool EvaluateWinCondition(
            MatchMode mode,
            float remainingSec,
            int decoysRemaining,
            out WinningTeam winner,
            out string summary,
            int activeBotSeekers)
        {
            return EvaluateWinCondition(mode, remainingSec, decoysRemaining, out winner, out summary, activeBotSeekers, 0);
        }

        public bool EvaluateWinCondition(
            MatchMode mode,
            float remainingSec,
            int decoysRemaining,
            out WinningTeam winner,
            out string summary,
            int activeBotSeekers,
            int activeBotHiders)
        {
            winner = WinningTeam.Draw;
            summary = string.Empty;

            if (mode == MatchMode.PracticeHider)
            {
                if (remainingSec <= 0f)
                {
                    winner = WinningTeam.Draw;
                    summary = "Practice session complete.";
                    return true;
                }

                return false;
            }

            if (mode == MatchMode.PracticeSeeker)
            {
                if (decoysRemaining <= 0)
                {
                    winner = WinningTeam.Seekers;
                    summary = "All decoy props found! Seeker practice complete!";
                    return true;
                }

                if (SeekersAlive <= 0)
                {
                    winner = WinningTeam.Draw;
                    summary = "Seeker knocked out! Practice session ended.";
                    return true;
                }

                if (remainingSec <= 0f)
                {
                    winner = WinningTeam.Draw;
                    summary = $"Time expired with {decoysRemaining} decoy prop(s) remaining.";
                    return true;
                }

                return false;
            }

            int botHiders = Math.Max(0, activeBotHiders);
            int hiders = HidersAlive + botHiders;
            int seekers = SeekersAlive + Math.Max(0, activeBotSeekers);

            if (mode == MatchMode.TagSwap)
            {
                if (seekers <= 0 && hiders <= 0)
                {
                    winner = WinningTeam.Draw;
                    summary = "All participants left the match.";
                    return true;
                }

                if (seekers <= 0)
                {
                    winner = WinningTeam.Hiders;
                    summary = "All Seekers left or were knocked out!";
                    return true;
                }

                if (hiders <= 0)
                {
                    winner = WinningTeam.Seekers;
                    summary = "All Hiders left the match!";
                    return true;
                }

                if (remainingSec <= 0f)
                {
                    winner = WinningTeam.Hiders;
                    MatchParticipant topHolder = FindTopDisguiseHolder();
                    if (topHolder != null && topHolder.DisguiseHoldSeconds > 0f && !string.IsNullOrWhiteSpace(topHolder.PlayerName))
                    {
                        int holdSec = (int)Math.Round(topHolder.DisguiseHoldSeconds, MidpointRounding.AwayFromZero);
                        summary = $"{hiders} Hider(s) held the disguise at 0:00! Longest hold: {topHolder.PlayerName} ({holdSec}s)";
                    }
                    else
                    {
                        summary = $"{hiders} Hider(s) held the disguise at 0:00!";
                    }

                    return true;
                }

                return false;
            }

            if (mode == MatchMode.FreezeTag)
            {
                int unfrozenHiders = UnfrozenHidersAlive + botHiders;
                if (unfrozenHiders <= 0)
                {
                    winner = WinningTeam.Seekers;
                    summary = FrozenHidersCount > 0 ? "All Hiders were petrified!" : "All Hiders were eliminated!";
                    return true;
                }

                if (seekers <= 0)
                {
                    winner = WinningTeam.Hiders;
                    summary = "All Seekers left or were knocked out!";
                    return true;
                }

                if (remainingSec <= 0f)
                {
                    winner = WinningTeam.Hiders;
                    summary = $"{unfrozenHiders} unfrozen Hider(s) survived the hunt!";
                    return true;
                }

                return false;
            }

            if (hiders <= 0)
            {
                winner = WinningTeam.Seekers;
                summary = "All Hiders were eliminated!";
                return true;
            }

            if (seekers <= 0)
            {
                winner = WinningTeam.Hiders;
                summary = "All Seekers left or were knocked out!";
                return true;
            }

            if (remainingSec <= 0f)
            {
                winner = WinningTeam.Hiders;
                summary = $"{hiders} Hider(s) survived the hunt!";
                return true;
            }

            return false;
        }

        public void AwardRoundWins(WinningTeam winner, MatchMode mode)
        {
            if (!mode.IsCompetitive() || winner == WinningTeam.Draw)
            {
                return;
            }

            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                bool won = (winner == WinningTeam.Hiders && p.Role == PlayerRole.Hider) ||
                           (winner == WinningTeam.Seekers && p.Role == PlayerRole.Seeker);
                if (won)
                {
                    p.Wins++;
                    if (p.PlayerId != 0L)
                    {
                        _lifetimeWinsByPlayerId[p.PlayerId] = p.Wins;
                        if (!string.IsNullOrEmpty(p.PlayerName))
                        {
                            _latestNameByPlayerId[p.PlayerId] = p.PlayerName;
                        }
                    }
                    else if (!string.IsNullOrEmpty(p.PlayerName))
                    {
                        _legacyWinsByName[p.PlayerName] = p.Wins;
                    }
                }
            }
        }

        public string BuildRichRoundSummary(WinningTeam winner, float remainingSec, string baseSummary)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(baseSummary))
            {
                parts.Add(baseSummary.Trim());
            }

            if (winner == WinningTeam.Hiders)
            {
                var survivorParticipants = new List<MatchParticipant>();
                for (int i = 0; i < _participants.Count; i++)
                {
                    MatchParticipant p = _participants[i];
                    if (p.Alive && p.Role == PlayerRole.Hider && !string.IsNullOrWhiteSpace(p.PlayerName))
                    {
                        survivorParticipants.Add(p);
                    }
                }

                if (survivorParticipants.Count > 1)
                {
                    survivorParticipants.Sort((a, b) =>
                    {
                        int holdCmp = b.DisguiseHoldSeconds.CompareTo(a.DisguiseHoldSeconds);
                        if (holdCmp != 0)
                        {
                            return holdCmp;
                        }

                        return b.SurvivalScore.CompareTo(a.SurvivalScore);
                    });
                }

                if (survivorParticipants.Count > 0)
                {
                    var survivorNames = new List<string>(survivorParticipants.Count);
                    for (int i = 0; i < survivorParticipants.Count; i++)
                    {
                        survivorNames.Add(survivorParticipants[i].PlayerName);
                    }

                    parts.Add("Survivors: " + string.Join(", ", survivorNames));
                }
            }

            MatchParticipant topHolder = FindTopDisguiseHolder();
            if (topHolder != null &&
                topHolder.DisguiseHoldSeconds > 0f &&
                !string.IsNullOrWhiteSpace(topHolder.PlayerName) &&
                (string.IsNullOrEmpty(baseSummary) ||
                 baseSummary.IndexOf("Longest hold:", StringComparison.OrdinalIgnoreCase) < 0))
            {
                int holdSec = (int)Math.Round(topHolder.DisguiseHoldSeconds, MidpointRounding.AwayFromZero);
                parts.Add($"Longest Hold: {topHolder.PlayerName} ({holdSec}s)");
            }

            if (winner == WinningTeam.Seekers || winner == WinningTeam.Hiders)
            {
                MatchParticipant mvp = null;
                for (int i = 0; i < _participants.Count; i++)
                {
                    MatchParticipant p = _participants[i];
                    if (p.RoundEliminations > 0 && (mvp == null || p.RoundEliminations > mvp.RoundEliminations))
                    {
                        mvp = p;
                    }
                }

                if (mvp != null && !string.IsNullOrWhiteSpace(mvp.PlayerName))
                {
                    string elimWord = mvp.RoundEliminations == 1 ? "elim" : "elims";
                    parts.Add($"Top Hunter: {mvp.PlayerName} ({mvp.RoundEliminations} {elimWord})");
                }
            }

            List<string> awards = BuildPartyAwards();
            for (int i = 0; i < awards.Count; i++)
            {
                parts.Add(awards[i]);
            }

            return string.Join(" | ", parts);
        }

        public void RecordPlainSightTick(long playerId, float seconds)
        {
            if (playerId == 0L || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds))
            {
                return;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant != null && participant.Alive && participant.Role == PlayerRole.Hider)
            {
                participant.PlainSightSeconds += seconds;
            }
        }

        public void RecordTaunt(long playerId, long peerUid = 0L)
        {
            MatchParticipant participant = FindParticipantByIdOrPeer(playerId, peerUid);
            if (participant != null)
            {
                participant.RoundTaunts++;
            }
        }

        public void RecordWhiff(long playerId, long peerUid = 0L)
        {
            MatchParticipant participant = FindParticipantByIdOrPeer(playerId, peerUid);
            if (participant != null)
            {
                participant.RoundWhiffs++;
            }
        }

        public void RecordDecoyBaited(long ownerPlayerId)
        {
            if (ownerPlayerId == 0L)
            {
                return;
            }

            MatchParticipant participant = FindParticipant(ownerPlayerId);
            if (participant != null)
            {
                participant.RoundDecoysBaited++;
            }
        }

        public void RecordTagSwapHoldTick(long playerId, float dt)
        {
            if (playerId == 0L || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            {
                return;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant != null && participant.Alive && participant.Role == PlayerRole.Hider && !participant.IsFrozen)
            {
                participant.DisguiseHoldSeconds += dt;
            }
        }

        public void RecordSurvivalTick(long playerId, PropSizeTier tier, float seconds, float tierMultiplier)
        {
            if (playerId == 0L ||
                seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds) ||
                tierMultiplier <= 0f || float.IsNaN(tierMultiplier) || float.IsInfinity(tierMultiplier))
            {
                return;
            }

            MatchParticipant participant = FindParticipant(playerId);
            if (participant != null && participant.Alive && participant.Role == PlayerRole.Hider && !participant.IsFrozen)
            {
                participant.SurvivalScore += seconds * tierMultiplier;
                if (tier == PropSizeTier.Small)
                {
                    participant.TinySurvivalSeconds += seconds;
                }
            }
        }

        private MatchParticipant FindTopDisguiseHolder()
        {
            MatchParticipant best = null;
            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (p.DisguiseHoldSeconds <= 0f || string.IsNullOrWhiteSpace(p.PlayerName))
                {
                    continue;
                }

                if (best == null ||
                    p.DisguiseHoldSeconds > best.DisguiseHoldSeconds ||
                    (Math.Abs(p.DisguiseHoldSeconds - best.DisguiseHoldSeconds) < 0.01f && p.SurvivalScore > best.SurvivalScore))
                {
                    best = p;
                }
            }

            return best;
        }

        public List<string> BuildPartyAwards()
        {
            var awards = new List<string>();

            MatchParticipant bestPlainSight = null;
            MatchParticipant bestTaunter = null;
            MatchParticipant bestWhiffer = null;
            MatchParticipant bestTrickster = null;
            MatchParticipant bestSavior = null;
            MatchParticipant bestDaredevil = null;
            MatchParticipant bestEscapist = null;
            MatchParticipant bestAnkleBreaker = null;
            MatchParticipant bestCrowdImpostor = null;

            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant p = _participants[i];
                if (string.IsNullOrWhiteSpace(p.PlayerName))
                {
                    continue;
                }

                if (p.PlainSightSeconds >= 3.0f &&
                    (bestPlainSight == null || p.PlainSightSeconds > bestPlainSight.PlainSightSeconds))
                {
                    bestPlainSight = p;
                }

                if (p.RoundTaunts >= 1 &&
                    (bestTaunter == null || p.RoundTaunts > bestTaunter.RoundTaunts))
                {
                    bestTaunter = p;
                }

                if (p.RoundWhiffs >= 1 &&
                    (bestWhiffer == null || p.RoundWhiffs > bestWhiffer.RoundWhiffs))
                {
                    bestWhiffer = p;
                }

                if (p.RoundDecoysBaited >= 1 &&
                    (bestTrickster == null || p.RoundDecoysBaited > bestTrickster.RoundDecoysBaited))
                {
                    bestTrickster = p;
                }

                if (p.RoundRescues >= 1 &&
                    (bestSavior == null || p.RoundRescues > bestSavior.RoundRescues))
                {
                    bestSavior = p;
                }

                if (p.SurvivalScore >= 10f &&
                    (bestDaredevil == null || p.SurvivalScore > bestDaredevil.SurvivalScore))
                {
                    bestDaredevil = p;
                }

                if (p.DisguiseHoldSeconds >= 10f &&
                    (bestEscapist == null ||
                     p.DisguiseHoldSeconds > bestEscapist.DisguiseHoldSeconds ||
                     (Math.Abs(p.DisguiseHoldSeconds - bestEscapist.DisguiseHoldSeconds) < 0.01f && p.SurvivalScore > bestEscapist.SurvivalScore)))
                {
                    bestEscapist = p;
                }

                if (p.AnkleBiterTackles >= 1 &&
                    (bestAnkleBreaker == null || p.AnkleBiterTackles > bestAnkleBreaker.AnkleBiterTackles))
                {
                    bestAnkleBreaker = p;
                }

                if (p.GuessWhoTasksCompleted >= 1 &&
                    (bestCrowdImpostor == null || p.GuessWhoTasksCompleted > bestCrowdImpostor.GuessWhoTasksCompleted))
                {
                    bestCrowdImpostor = p;
                }
            }

            if (bestPlainSight != null)
            {
                int seconds = (int)Math.Round(bestPlainSight.PlainSightSeconds, MidpointRounding.AwayFromZero);
                awards.Add($"Hidden in Plain Sight: {bestPlainSight.PlayerName} ({seconds}s near Seeker)");
            }

            if (bestTaunter != null)
            {
                string tauntWord = bestTaunter.RoundTaunts == 1 ? "taunt" : "taunts";
                awards.Add($"Boldest Taunter: {bestTaunter.PlayerName} ({bestTaunter.RoundTaunts} {tauntWord})");
            }

            if (bestWhiffer != null)
            {
                string whiffWord = bestWhiffer.RoundWhiffs == 1 ? "whiff" : "whiffs";
                awards.Add($"Furniture Destroyer: {bestWhiffer.PlayerName} ({bestWhiffer.RoundWhiffs} {whiffWord})");
            }

            if (bestTrickster != null)
            {
                string baitWord = bestTrickster.RoundDecoysBaited == 1 ? "decoy bait" : "decoy baits";
                awards.Add($"Master Trickster: {bestTrickster.PlayerName} ({bestTrickster.RoundDecoysBaited} {baitWord})");
            }

            if (bestSavior != null)
            {
                string rescueWord = bestSavior.RoundRescues == 1 ? "rescue" : "rescues";
                awards.Add($"Team Savior: {bestSavior.PlayerName} ({bestSavior.RoundRescues} {rescueWord})");
            }

            if (bestDaredevil != null)
            {
                int pts = (int)Math.Round(bestDaredevil.SurvivalScore, MidpointRounding.AwayFromZero);
                awards.Add($"Tiny Daredevil: {bestDaredevil.PlayerName} ({pts} survival pts)");
            }

            if (bestEscapist != null)
            {
                int holdSec = (int)Math.Round(bestEscapist.DisguiseHoldSeconds, MidpointRounding.AwayFromZero);
                awards.Add($"Master Escapist: {bestEscapist.PlayerName} ({holdSec}s disguised)");
            }

            if (bestAnkleBreaker != null)
            {
                string tackleWord = bestAnkleBreaker.AnkleBiterTackles == 1 ? "tackle" : "tackles";
                awards.Add($"Ankle Breaker: {bestAnkleBreaker.PlayerName} ({bestAnkleBreaker.AnkleBiterTackles} {tackleWord})");
            }

            if (bestCrowdImpostor != null)
            {
                string taskWord = bestCrowdImpostor.GuessWhoTasksCompleted == 1 ? "task" : "tasks";
                awards.Add($"Crowd Impostor: {bestCrowdImpostor.PlayerName} ({bestCrowdImpostor.GuessWhoTasksCompleted} {taskWord})");
            }

            return awards;
        }

        public void BeginMapVote(IReadOnlyList<string> availableArenas, string justPlayedArena, Random rng)
        {
            ClearMapVote();
            rng = rng ?? new Random();

            var preferred = new List<string>();
            var fallback = new List<string>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            string justPlayedKey = NormalizeArenaKey(justPlayedArena);

            if (availableArenas != null)
            {
                for (int i = 0; i < availableArenas.Count; i++)
                {
                    string raw = availableArenas[i];
                    if (string.IsNullOrWhiteSpace(raw))
                    {
                        continue;
                    }

                    string trimmed = raw.Trim();
                    if (string.Equals(trimmed, "Random", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string normalized = NormalizeArenaKey(trimmed);
                    if (string.IsNullOrEmpty(normalized) || !seenKeys.Add(normalized))
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(justPlayedKey) &&
                        string.Equals(normalized, justPlayedKey, StringComparison.Ordinal))
                    {
                        fallback.Add(trimmed);
                    }
                    else
                    {
                        preferred.Add(trimmed);
                    }
                }
            }

            ShuffleList(preferred, rng);
            ShuffleList(fallback, rng);

            int totalDistinct = preferred.Count + fallback.Count;
            int arenaSlots = Math.Min(3, totalDistinct);

            for (int i = 0; i < preferred.Count && _voteOptions.Count < arenaSlots; i++)
            {
                _voteOptions.Add(preferred[i]);
            }

            if (totalDistinct <= 3)
            {
                for (int i = 0; i < fallback.Count && _voteOptions.Count < arenaSlots; i++)
                {
                    _voteOptions.Add(fallback[i]);
                }
            }

            _voteOptions.Add("Random");
        }

        public bool CastMapVote(long voterKey, int optionIndex)
        {
            if (!HasActiveMapVote || optionIndex < 0 || optionIndex >= _voteOptions.Count)
            {
                return false;
            }

            _votesByVoterKey[voterKey] = optionIndex;
            return true;
        }

        public int[] GetVoteCounts()
        {
            var counts = new int[_voteOptions.Count];
            foreach (int optionIndex in _votesByVoterKey.Values)
            {
                if (optionIndex >= 0 && optionIndex < counts.Length)
                {
                    counts[optionIndex]++;
                }
            }

            return counts;
        }

        public string PeekLeadingVoteOption()
        {
            if (!HasActiveMapVote || _votesByVoterKey.Count == 0)
            {
                return "Random";
            }

            int[] counts = GetVoteCounts();
            int bestIndex = 0;
            int bestCount = -1;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > bestCount)
                {
                    bestCount = counts[i];
                    bestIndex = i;
                }
            }

            return bestCount > 0 ? _voteOptions[bestIndex] : "Random";
        }

        public string ResolveWinningMapVote(IReadOnlyList<string> availableArenas, ref int rotationCursor, Random rng)
        {
            if (!HasActiveMapVote || TotalVotesCast == 0)
            {
                ClearMapVote();
                return SelectArenaName(availableArenas, null, ref rotationCursor, rng);
            }

            rng = rng ?? new Random();
            int[] counts = GetVoteCounts();
            int maxVotes = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > maxVotes)
                {
                    maxVotes = counts[i];
                }
            }

            var tiedWinners = new List<int>();
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == maxVotes)
                {
                    tiedWinners.Add(i);
                }
            }

            int winningIndex = tiedWinners.Count == 1
                ? tiedWinners[0]
                : tiedWinners[rng.Next(0, tiedWinners.Count)];
            string winningOption = _voteOptions[winningIndex];
            ClearMapVote();

            if (string.Equals(winningOption, "Random", StringComparison.OrdinalIgnoreCase))
            {
                return SelectArenaName(availableArenas, "random", ref rotationCursor, rng);
            }

            return winningOption;
        }

        public void ClearMapVote()
        {
            _voteOptions.Clear();
            _votesByVoterKey.Clear();
        }

        public static string NormalizeArenaKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var chars = new char[value.Length];
            int count = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == ' ' || c == '-' || c == '_' || char.IsWhiteSpace(c))
                {
                    continue;
                }

                chars[count++] = char.ToLowerInvariant(c);
            }

            return new string(chars, 0, count);
        }

        public static string SelectArenaName(
            IReadOnlyList<string> availableArenas,
            string requestedArena,
            ref int rotationCursor,
            Random rng)
        {
            if (availableArenas == null || availableArenas.Count == 0)
            {
                return string.IsNullOrWhiteSpace(requestedArena) ? "TavernCourtyard" : requestedArena.Trim();
            }

            if (!string.IsNullOrWhiteSpace(requestedArena))
            {
                string trimmed = requestedArena.Trim();
                if (string.Equals(trimmed, "random", StringComparison.OrdinalIgnoreCase))
                {
                    rng = rng ?? new Random();
                    int idx = rng.Next(0, availableArenas.Count);
                    return availableArenas[idx];
                }

                string normalizedRequested = NormalizeArenaKey(trimmed);
                for (int i = 0; i < availableArenas.Count; i++)
                {
                    if (string.Equals(availableArenas[i], trimmed, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(normalizedRequested) &&
                         string.Equals(NormalizeArenaKey(availableArenas[i]), normalizedRequested, StringComparison.Ordinal)))
                    {
                        return availableArenas[i];
                    }
                }

                return trimmed;
            }

            int count = availableArenas.Count;
            int selectedIndex = ((rotationCursor % count) + count) % count;
            rotationCursor = (selectedIndex + 1) % count;
            return availableArenas[selectedIndex];
        }

        private void CreditKillerForHiderElimination(MatchParticipant victim, long killerPlayerId)
        {
            if (killerPlayerId == 0L)
            {
                return;
            }

            for (int i = 0; i < _participants.Count; i++)
            {
                MatchParticipant candidate = _participants[i];
                if (candidate != victim &&
                    candidate.Alive &&
                    candidate.Role == PlayerRole.Seeker &&
                    candidate.PlayerId == killerPlayerId)
                {
                    candidate.Eliminations++;
                    candidate.RoundEliminations++;
                    if (candidate.PlayerId != 0L)
                    {
                        _lifetimeElimsByPlayerId[candidate.PlayerId] = candidate.Eliminations;
                        if (!string.IsNullOrEmpty(candidate.PlayerName))
                        {
                            _latestNameByPlayerId[candidate.PlayerId] = candidate.PlayerName;
                        }
                    }
                    else if (!string.IsNullOrEmpty(candidate.PlayerName))
                    {
                        _legacyElimsByName[candidate.PlayerName] = candidate.Eliminations;
                    }

                    return;
                }
            }
        }

        public MatchParticipant FindParticipant(long playerId, long peerUid = 0L, string playerName = null)
        {
            if (playerId != 0L)
            {
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (_participants[i].PlayerId == playerId)
                    {
                        return _participants[i];
                    }
                }

                return null;
            }

            if (peerUid != 0L)
            {
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (_participants[i].PeerUid == peerUid)
                    {
                        return _participants[i];
                    }
                }

                return null;
            }

            if (!string.IsNullOrEmpty(playerName))
            {
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (string.Equals(_participants[i].PlayerName, playerName, StringComparison.OrdinalIgnoreCase))
                    {
                        return _participants[i];
                    }
                }
            }

            return null;
        }

        private MatchParticipant FindParticipantByIdOrPeer(long playerId, long peerUid)
        {
            if (playerId != 0L)
            {
                MatchParticipant byId = FindParticipant(playerId);
                if (byId != null)
                {
                    return byId;
                }
            }

            if (peerUid != 0L)
            {
                return FindParticipant(0L, peerUid);
            }

            return null;
        }

        private static long GetRotationKey(MatchParticipant p)
        {
            return p.PlayerId != 0L ? p.PlayerId : p.PeerUid;
        }

        private static void ShuffleList<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
