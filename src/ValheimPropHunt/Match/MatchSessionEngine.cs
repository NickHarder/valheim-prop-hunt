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
        private readonly Dictionary<string, int> _lifetimeWinsByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _lifetimeElimsByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<MatchParticipant> Participants => _participants;
        public IReadOnlyCollection<long> PreviousSeekerKeys => _previousSeekerKeys;

        public int HidersAlive
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (_participants[i].Alive && _participants[i].Role == PlayerRole.Hider)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int SeekersAlive
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _participants.Count; i++)
                {
                    if (_participants[i].Alive && _participants[i].Role == PlayerRole.Seeker)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int GetLifetimeWins(string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
            {
                return 0;
            }

            return _lifetimeWinsByName.TryGetValue(playerName, out int value) ? value : 0;
        }

        public int GetLifetimeEliminations(string playerName)
        {
            if (string.IsNullOrEmpty(playerName))
            {
                return 0;
            }

            return _lifetimeElimsByName.TryGetValue(playerName, out int value) ? value : 0;
        }

        public void ClearCurrentParticipants()
        {
            _participants.Clear();
        }

        public void ResetSession()
        {
            _participants.Clear();
            _previousSeekerKeys.Clear();
            _lifetimeWinsByName.Clear();
            _lifetimeElimsByName.Clear();
        }

        public static int ComputeSeekerCount(int playerCount, MatchMode mode)
        {
            if (playerCount <= 0)
            {
                return 0;
            }

            if (playerCount == 1)
            {
                return mode == MatchMode.PracticeSeeker ? 1 : 0;
            }

            return Math.Min(playerCount - 1, Math.Max(1, (playerCount + 2) / 4));
        }

        public void AssignRoles(IReadOnlyList<MatchParticipant> incoming, MatchMode mode, Random rng)
        {
            _participants.Clear();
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

                int wins = Math.Max(src.Wins, GetLifetimeWins(name));
                int elims = Math.Max(src.Eliminations, GetLifetimeEliminations(name));
                if (!string.IsNullOrEmpty(name))
                {
                    _lifetimeWinsByName[name] = wins;
                    _lifetimeElimsByName[name] = elims;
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
                    RoundEliminations = 0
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

            int seekerTargetCount = ComputeSeekerCount(_participants.Count, mode);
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

        public bool TryEliminateParticipant(
            long senderPeerUid,
            bool isServerLocal,
            long victimPlayerId,
            string victimName,
            long killerPlayerId,
            bool infectedMode,
            bool isActiveHunt)
        {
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
                return true;
            }

            if (prevRole == PlayerRole.Hider)
            {
                CreditKillerForHiderElimination(victim, killerPlayerId);

                if (infectedMode && isActiveHunt)
                {
                    victim.Role = PlayerRole.Seeker;
                    victim.Alive = true;
                }
                else
                {
                    victim.Role = PlayerRole.Spectator;
                    victim.Alive = false;
                }

                return true;
            }

            return false;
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

                if (p.Alive || p.Role == PlayerRole.Hider || p.Role == PlayerRole.Seeker)
                {
                    p.Alive = false;
                    if (p.Role == PlayerRole.Hider || p.Role == PlayerRole.Seeker)
                    {
                        p.Role = PlayerRole.Spectator;
                    }

                    changed = true;
                }
            }

            return changed;
        }

        public bool EvaluateWinCondition(
            MatchMode mode,
            float remainingSec,
            int decoysRemaining,
            out WinningTeam winner,
            out string summary)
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

            int hiders = HidersAlive;
            int seekers = SeekersAlive;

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
            if (mode != MatchMode.Standard || winner == WinningTeam.Draw)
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
                    if (!string.IsNullOrEmpty(p.PlayerName))
                    {
                        _lifetimeWinsByName[p.PlayerName] = p.Wins;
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
                var survivors = new List<string>();
                for (int i = 0; i < _participants.Count; i++)
                {
                    MatchParticipant p = _participants[i];
                    if (p.Alive && p.Role == PlayerRole.Hider && !string.IsNullOrWhiteSpace(p.PlayerName))
                    {
                        survivors.Add(p.PlayerName);
                    }
                }

                if (survivors.Count > 0)
                {
                    parts.Add("Survivors: " + string.Join(", ", survivors));
                }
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

            return string.Join(" | ", parts);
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
                    if (!string.IsNullOrEmpty(candidate.PlayerName))
                    {
                        _lifetimeElimsByName[candidate.PlayerName] = candidate.Eliminations;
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
