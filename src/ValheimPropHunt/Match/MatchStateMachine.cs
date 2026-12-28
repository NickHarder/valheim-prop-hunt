using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Stealth;
using ValheimPropHunt.UI;

namespace ValheimPropHunt.Match
{
    public static class MatchStateMachine
    {
        private const float WinPollIntervalSec = 0.5f;
        private const float StateSyncIntervalSec = 2.5f;
        private const float ZoneReadyTimeoutSec = 2.5f;
        private const float PracticeDecoyTauntIntervalSec = 12f;
        private const int PracticeDecoyCount = 6;
        private const int ClientEliminatedOpCode = 1;
        private const int ClientDecoyHitOpCode = 2;

        private static readonly int HashPlayerId = "playerID".GetStableHashCode();
        private static readonly MatchSessionEngine SessionEngine = new MatchSessionEngine();
        private static readonly System.Random SessionRng = new System.Random();

        private static CustomRPC _rpcMatchState;
        private static CustomRPC _rpcRoundEnd;
        private static CustomRPC _rpcTriggerTaunt;
        private static CustomRPC _rpcArenaWarp;
        private static CustomRPC _rpcScoreboard;
        private static CustomRPC _rpcConfigSync;
        private static CustomRPC _rpcAdminCommand;
        private static CustomRPC _rpcKillFeed;

        private static bool _rpcsInitialized;
        private static bool _isStartingMatch;
        private static float _winPollTimer;
        private static float _stateSyncTimer;
        private static float _decoyTauntTimer;
        private static int _arenaRotationCursor;
        private static Coroutine _startRoutine;
        private static PropHuntPhase _lastHandledClientPhase = PropHuntPhase.Lobby;

        private static string _cachedRoleCsv = string.Empty;
        private static bool _roleCsvDirty = true;
        private static string _lastParsedRoleCsv;
        private static long _lastParsedLocalId;
        private static PlayerRole _cachedLocalAssignedRole = PlayerRole.None;
        private static bool _cachedLocalAlive = true;

        public static void InitializeRpcs()
        {
            if (_rpcsInitialized)
            {
                return;
            }

            _rpcsInitialized = true;

            _rpcMatchState = NetworkManager.Instance.AddRPC("PH_MatchState", OnMatchStateServer, OnMatchStateClient);
            _rpcRoundEnd = NetworkManager.Instance.AddRPC("PH_RoundEnd", OnRoundEndServer, OnRoundEndClient);
            _rpcTriggerTaunt = NetworkManager.Instance.AddRPC("PH_TriggerTaunt", OnTriggerTauntServer, OnTriggerTauntClient);
            _rpcArenaWarp = NetworkManager.Instance.AddRPC("PH_ArenaWarp", OnArenaWarpServer, OnArenaWarpClient);
            _rpcScoreboard = NetworkManager.Instance.AddRPC("PH_Scoreboard", OnScoreboardServer, OnScoreboardClient);
            _rpcConfigSync = NetworkManager.Instance.AddRPC("PH_ConfigSync", OnConfigSyncServer, OnConfigSyncClient);
            _rpcAdminCommand = NetworkManager.Instance.AddRPC("PH_AdminCommand", OnAdminCommandServer, OnAdminCommandClient);
            _rpcKillFeed = NetworkManager.Instance.AddRPC("PH_KillFeed", OnKillFeedServer, OnKillFeedClient);

            SwingWrongHitDebouncer.OnDecoyPropHit += HandleLocalDecoyHit;
        }

        public static void ResetClientSessionState()
        {
            _lastHandledClientPhase = PropHuntPhase.Lobby;
            _lastParsedRoleCsv = null;
            _lastParsedLocalId = 0L;
            _cachedLocalAssignedRole = PlayerRole.None;
            _cachedLocalAlive = true;
            _cachedRoleCsv = string.Empty;
            _roleCsvDirty = true;
            SessionEngine.ResetSession();
        }

        public static void Shutdown()
        {
            if (_startRoutine != null && ZNet.instance != null)
            {
                ZNet.instance.StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            _isStartingMatch = false;

            if (ZNet.instance != null && ZNet.instance.IsServer() && PropHuntState.IsInMatch)
            {
                SkyArenaManager.CleanupCurrentArena(
                    PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                        ? PropHuntState.ArenaOrigin
                        : SkyArenaManager.GetConfiguredArenaOrigin());
            }

            SwingWrongHitDebouncer.OnDecoyPropHit -= HandleLocalDecoyHit;
            _rpcsInitialized = false;

            CharacterSnapshotService.CancelWarpHold();
            SkyArenaManager.ResetDaylightOverride();
            ResetClientSessionState();
            PropHuntState.ResetWorldSession();
        }

        public static List<string> GetAvailableArenas()
        {
            return SkyArenaManager.GetAvailableArenas();
        }

        public static bool StartMatch(string arenaName = null)
        {
            return BeginMatchInternal(MatchMode.Standard, arenaName);
        }

        public static bool StartPracticeMatch(MatchMode mode, string arenaName = null)
        {
            MatchMode effectiveMode = mode == MatchMode.Standard ? MatchMode.PracticeHider : mode;
            return BeginMatchInternal(effectiveMode, arenaName);
        }

        public static void RequestAdminCommand(string commandArgs)
        {
            if (ZNet.instance == null)
            {
                return;
            }

            string trimmed = commandArgs?.Trim() ?? string.Empty;
            if (ZNet.instance.IsServer())
            {
                ExecuteAdminCommandServer(0L, isServerLocal: true, trimmed);
                return;
            }

            if (_rpcAdminCommand != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(trimmed);
                _rpcAdminCommand.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static bool BeginMatchInternal(MatchMode requestedMode, string arenaName)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                Jotunn.Logger.LogWarning("[MatchStateMachine] Match start can only be invoked on the server/host.");
                return false;
            }

            if (_isStartingMatch || PropHuntState.IsInMatch)
            {
                Jotunn.Logger.LogWarning("[MatchStateMachine] Match already in progress.");
                return false;
            }

            _isStartingMatch = true;

            if (_startRoutine != null)
            {
                ZNet.instance.StopCoroutine(_startRoutine);
            }

            _startRoutine = ZNet.instance.StartCoroutine(StartMatchServerRoutine(requestedMode, arenaName));
            return true;
        }

        public static void StopMatch()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            bool wasStarting = _isStartingMatch;
            if (_startRoutine != null)
            {
                ZNet.instance.StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            _isStartingMatch = false;

            if (!PropHuntState.IsInMatch)
            {
                if (wasStarting && !GUIManager.IsHeadless() && Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
                }

                SkyArenaManager.ResetDaylightOverride();
                SkyArenaManager.CleanupCurrentArena(SkyArenaManager.GetConfiguredArenaOrigin());
                return;
            }

            TransitionToResetServer();
        }

        public static void TickServer(float dt)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || !PropHuntState.IsInMatch)
            {
                return;
            }

            PropHuntState.PhaseRemainingSec = Mathf.Max(0f, PropHuntState.PhaseRemainingSec - dt);

            switch (PropHuntState.CurrentPhase)
            {
                case PropHuntPhase.PreHide:
                    _winPollTimer += dt;
                    if (_winPollTimer >= WinPollIntervalSec)
                    {
                        _winPollTimer = 0f;
                        if (RefreshParticipantConnectivity())
                        {
                            _roleCsvDirty = true;
                            UpdateAliveCountsFromServerParticipants();
                            BroadcastScoreboard();
                            BroadcastMatchState();
                        }
                    }

                    _stateSyncTimer += dt;
                    if (_stateSyncTimer >= StateSyncIntervalSec)
                    {
                        _stateSyncTimer = 0f;
                        BroadcastMatchState();
                    }

                    if (PropHuntState.PhaseRemainingSec <= 0f)
                    {
                        TransitionToActiveHuntServer();
                    }
                    break;

                case PropHuntPhase.ActiveHunt:
                    if (PropHuntState.CurrentMode == MatchMode.PracticeSeeker)
                    {
                        _decoyTauntTimer += dt;
                        if (_decoyTauntTimer >= PracticeDecoyTauntIntervalSec)
                        {
                            _decoyTauntTimer = 0f;
                            if (SkyArenaManager.TryGetRandomDecoyPosition(out Vector3 decoyPos))
                            {
                                BroadcastTauntToAll(0L, decoyPos, SessionRng.Next(0, 6), 1.0f);
                            }
                        }
                    }

                    _winPollTimer += dt;
                    if (_winPollTimer >= WinPollIntervalSec)
                    {
                        _winPollTimer = 0f;
                        EvaluateWinConditionsServer();
                    }

                    _stateSyncTimer += dt;
                    if (_stateSyncTimer >= StateSyncIntervalSec)
                    {
                        _stateSyncTimer = 0f;
                        BroadcastMatchState();
                    }
                    break;

                case PropHuntPhase.RoundEnd:
                    if (PropHuntState.PhaseRemainingSec <= 0f)
                    {
                        TransitionToResetServer();
                    }
                    break;

                case PropHuntPhase.Reset:
                    CompleteResetToLobbyServer();
                    break;
            }
        }

        public static void NotifyPlayerEliminated(
            long playerId,
            string playerName,
            long killerPlayerId = 0L,
            string disguiseName = null)
        {
            if (ZNet.instance == null || !PropHuntState.IsInMatch)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandlePlayerEliminatedServer(0L, isServerLocal: true, playerId, playerName, killerPlayerId, disguiseName);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientEliminatedOpCode);
                pkg.Write(playerId);
                pkg.Write(playerName ?? string.Empty);
                pkg.Write(killerPlayerId);
                pkg.Write(disguiseName ?? string.Empty);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        public static void SendTauntRequest(Vector3 worldPos, int tauntIndex, float pitch)
        {
            if (_rpcTriggerTaunt == null || ZNet.instance == null || !PropHuntState.IsRoundActive)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            long senderId = local != null ? local.GetPlayerID() : 0L;

            var pkg = new ZPackage();
            pkg.Write(senderId);
            pkg.Write(worldPos);
            pkg.Write(tauntIndex);
            pkg.Write(pitch);

            if (ZNet.instance.IsServer())
            {
                pkg.SetPos(0);
                TauntAudioManager.HandleTauntServer(0L, pkg);
            }
            else if (ZRoutedRpc.instance != null)
            {
                _rpcTriggerTaunt.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        internal static void BroadcastTauntToAll(long senderZdoId, Vector3 worldPos, int tauntIndex, float pitch)
        {
            if (_rpcTriggerTaunt == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(senderZdoId);
            pkg.Write(worldPos);
            pkg.Write(tauntIndex);
            pkg.Write(pitch);

            BroadcastRpc(_rpcTriggerTaunt, pkg, p => TauntAudioManager.HandleTauntClient(p));
        }

        private static void BroadcastKillFeed(string message, bool showCenterBanner)
        {
            if (_rpcKillFeed == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(message);
            pkg.Write(showCenterBanner);
            BroadcastRpc(_rpcKillFeed, pkg, HandleKillFeedClient);
        }

        private static void HandleLocalDecoyHit(ZDOID zdoId, Vector3 hitPos)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt || PropHuntState.CurrentMode != MatchMode.PracticeSeeker)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleDecoyHitServer(zdoId, hitPos);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientDecoyHitOpCode);
                pkg.Write(zdoId);
                pkg.Write(hitPos);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleDecoyHitServer(ZDOID zdoId, Vector3 hitPos)
        {
            if (PropHuntState.CurrentMode != MatchMode.PracticeSeeker || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            if (SkyArenaManager.TryDestroyDecoyServer(zdoId, out int remaining))
            {
                BroadcastMatchState();
                if (remaining <= 0)
                {
                    EvaluateWinConditionsServer();
                }
            }
        }

        private static IEnumerator StartMatchServerRoutine(MatchMode requestedMode, string requestedArena)
        {
            Vector3 origin = SkyArenaManager.GetConfiguredArenaOrigin();
            bool matchStarted = false;

            try
            {
                List<MatchParticipant> incoming = CollectEligibleParticipants();
                if (incoming.Count == 0)
                {
                    Jotunn.Logger.LogWarning("[MatchStateMachine] No eligible live players found; aborting match start.");
                    yield break;
                }

                MatchMode effectiveMode = requestedMode;
                if (effectiveMode == MatchMode.Standard && incoming.Count == 1)
                {
                    effectiveMode = MatchMode.PracticeHider;
                    Jotunn.Logger.LogInfo("[MatchStateMachine] Solo player detected; auto-selecting PracticeHider mode.");
                }

                List<string> availableArenas = GetAvailableArenas();
                string selectedArena = MatchSessionEngine.SelectArenaName(
                    availableArenas,
                    requestedArena,
                    ref _arenaRotationCursor,
                    SessionRng);

                int arenaIdx = availableArenas.FindIndex(a => string.Equals(a, selectedArena, StringComparison.OrdinalIgnoreCase));
                PropHuntState.ActiveArenaIndex = arenaIdx >= 0 ? arenaIdx : 0;
                PropHuntState.ArenaOrigin = origin;

                SyncServerConfigToAll();

                // Snapshot local listen-server host before any zone/reference-position changes
                if (!GUIManager.IsHeadless() && Player.m_localPlayer != null)
                {
                    CharacterSnapshotService.CaptureLocalSnapshot(Player.m_localPlayer);
                }

                // Load sky arena zones via reference position without warping host into empty sky
                if (ZNet.instance != null)
                {
                    ZNet.instance.SetReferencePosition(origin);
                }

                SkyArenaManager.PokeArenaZones(origin);

                float waited = 0f;
                while (!SkyArenaManager.IsArenaAreaReady(origin) && waited < ZoneReadyTimeoutSec)
                {
                    if (ZNet.instance != null)
                    {
                        ZNet.instance.SetReferencePosition(origin);
                    }

                    SkyArenaManager.PokeArenaZones(origin);
                    waited += Time.deltaTime;
                    yield return null;
                }

                var buildResult = new SkyArenaManager.ArenaBuildResult();
                yield return SkyArenaManager.BuildArenaServerRoutine(selectedArena, buildResult);

                if (!buildResult.Success)
                {
                    Jotunn.Logger.LogError("[MatchStateMachine] Failed to build sky arena; aborting match start.");
                    yield break;
                }

                Vector3 builtOrigin = buildResult.Origin;
                Vector3 hiderSpawn = buildResult.HiderSpawn;
                Vector3 seekerSpawn = buildResult.SeekerSpawn;
                BlueprintDefinition builtDef = buildResult.Definition;

                SessionEngine.AssignRoles(incoming, effectiveMode, SessionRng);
                _roleCsvDirty = true;

                if (effectiveMode == MatchMode.PracticeSeeker)
                {
                    SkyArenaManager.SpawnPracticeDecoysServer(builtOrigin, builtDef, PracticeDecoyCount);
                }

                PropHuntState.RoundNumber++;
                PropHuntState.CurrentMode = effectiveMode;
                PropHuntState.CurrentPhase = PropHuntPhase.PreHide;
                PropHuntState.PhaseRemainingSec = effectiveMode != MatchMode.Standard
                    ? Mathf.Min(5f, PropHuntConfig.EffectivePreHideSeconds)
                    : PropHuntConfig.EffectivePreHideSeconds;
                PropHuntState.ArenaOrigin = builtOrigin;
                PropHuntState.HiderSpawnPos = hiderSpawn;
                PropHuntState.SeekerSpawnPos = seekerSpawn;
                PropHuntState.LastWinningTeam = WinningTeam.Draw;
                PropHuntState.LastRoundSummary = string.Empty;
                _winPollTimer = 0f;
                _stateSyncTimer = 0f;
                _decoyTauntTimer = 0f;

                UpdateAliveCountsFromServerParticipants();

                // Broadcast roles & PreHide phase BEFORE warping clients
                BroadcastMatchState();
                BroadcastScoreboard();

                // Warp every participant to their spawn inside the completed sky arena
                IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
                for (int i = 0; i < participants.Count; i++)
                {
                    MatchParticipant p = participants[i];
                    Vector3 baseSpawn = p.Role == PlayerRole.Seeker ? seekerSpawn : hiderSpawn;
                    float angle = (i * 47f) * Mathf.Deg2Rad;
                    Vector3 jitter = new Vector3(Mathf.Cos(angle) * 0.8f, 0f, Mathf.Sin(angle) * 0.8f);
                    Vector3 targetPos = baseSpawn + jitter;
                    Quaternion targetRot = Quaternion.LookRotation((builtOrigin - targetPos).sqrMagnitude > 0.01f
                        ? new Vector3(builtOrigin.x - targetPos.x, 0f, builtOrigin.z - targetPos.z).normalized
                        : Vector3.forward);

                    SendArenaWarpToParticipant(p, targetPos, targetRot, true, false);
                }

                matchStarted = true;
                Jotunn.Logger.LogInfo(
                    $"[MatchStateMachine] Round {PropHuntState.RoundNumber} started ({selectedArena}, mode={effectiveMode}): {PropHuntState.HidersAlive} Hiders vs {PropHuntState.SeekersCount} Seekers.");
            }
            finally
            {
                if (!matchStarted)
                {
                    if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
                    {
                        CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
                    }

                    SkyArenaManager.ResetDaylightOverride();
                    SkyArenaManager.CleanupCurrentArena(origin);
                }

                _isStartingMatch = false;
                _startRoutine = null;
            }
        }

        private static List<MatchParticipant> CollectEligibleParticipants()
        {
            var incoming = new List<MatchParticipant>();

            if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && !Player.m_localPlayer.IsDead())
            {
                Player local = Player.m_localPlayer;
                string name = local.GetPlayerName() ?? "Host";
                incoming.Add(new MatchParticipant
                {
                    PeerUid = 0L,
                    PlayerId = local.GetPlayerID(),
                    PlayerName = name,
                    Alive = true,
                    Wins = SessionEngine.GetLifetimeWins(name),
                    Eliminations = SessionEngine.GetLifetimeEliminations(name)
                });
            }

            if (ZNet.instance != null)
            {
                List<ZNetPeer> peers = ZNet.instance.GetPeers();
                if (peers != null)
                {
                    for (int i = 0; i < peers.Count; i++)
                    {
                        ZNetPeer peer = peers[i];
                        if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone())
                        {
                            continue;
                        }

                        if (ZDOMan.instance != null)
                        {
                            ZDO charZdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                            if (charZdo != null && charZdo.GetFloat(ZDOVars.s_health, 1f) <= 0f)
                            {
                                continue;
                            }
                        }

                        long playerId = ResolvePeerPlayerId(peer);
                        string name = peer.m_playerName ?? $"Player_{peer.m_uid}";

                        incoming.Add(new MatchParticipant
                        {
                            PeerUid = peer.m_uid,
                            PlayerId = playerId,
                            PlayerName = name,
                            Alive = true,
                            Wins = SessionEngine.GetLifetimeWins(name),
                            Eliminations = SessionEngine.GetLifetimeEliminations(name)
                        });
                    }
                }
            }

            return incoming;
        }

        private static void TransitionToActiveHuntServer()
        {
            PropHuntState.CurrentPhase = PropHuntPhase.ActiveHunt;
            PropHuntState.PhaseRemainingSec = PropHuntConfig.EffectiveActiveHuntSeconds;
            _winPollTimer = 0f;
            _stateSyncTimer = 0f;
            _decoyTauntTimer = 0f;

            UpdateAliveCountsFromServerParticipants();
            BroadcastMatchState();
            BroadcastScoreboard();
        }

        private static void EvaluateWinConditionsServer()
        {
            if (PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            if (RefreshParticipantConnectivity())
            {
                _roleCsvDirty = true;
            }

            UpdateAliveCountsFromServerParticipants();

            if (SessionEngine.EvaluateWinCondition(
                    PropHuntState.CurrentMode,
                    PropHuntState.PhaseRemainingSec,
                    PropHuntState.DecoysRemaining,
                    out WinningTeam winner,
                    out string summary))
            {
                TransitionToRoundEndServer(winner, summary);
            }
        }

        private static void TransitionToRoundEndServer(WinningTeam winner, string summary)
        {
            if (PropHuntState.CurrentPhase == PropHuntPhase.RoundEnd ||
                PropHuntState.CurrentPhase == PropHuntPhase.Reset)
            {
                return;
            }

            string richSummary = SessionEngine.BuildRichRoundSummary(winner, PropHuntState.PhaseRemainingSec, summary);

            PropHuntState.CurrentPhase = PropHuntPhase.RoundEnd;
            PropHuntState.PhaseRemainingSec = PropHuntConfig.EffectiveRoundEndSeconds;
            PropHuntState.LastWinningTeam = winner;
            PropHuntState.LastRoundSummary = richSummary ?? string.Empty;

            SessionEngine.AwardRoundWins(winner, PropHuntState.CurrentMode);

            BroadcastMatchState();
            BroadcastScoreboard();

            var endPkg = new ZPackage();
            endPkg.Write((int)winner);
            endPkg.Write(PropHuntState.LastRoundSummary);
            endPkg.Write(PropHuntState.PhaseRemainingSec);
            BroadcastRpc(_rpcRoundEnd, endPkg, HandleRoundEndClient);
        }

        private static void TransitionToResetServer()
        {
            PropHuntState.CurrentPhase = PropHuntPhase.Reset;
            PropHuntState.PhaseRemainingSec = 0f;
            BroadcastMatchState();

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                SendArenaWarpToParticipant(participants[i], Vector3.zero, Quaternion.identity, false, true);
            }

            CompleteResetToLobbyServer();
        }

        private static void CompleteResetToLobbyServer()
        {
            Vector3 origin = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : SkyArenaManager.GetConfiguredArenaOrigin();

            SkyArenaManager.CleanupCurrentArena(origin);
            TauntAudioManager.ResetTimers();
            SpectatorDeathPatches.ExitAllSpectators();
            SessionEngine.ClearCurrentParticipants();
            _roleCsvDirty = true;

            PropHuntState.ResetAllState();
            BroadcastMatchState();
        }

        private static void HandlePlayerEliminatedServer(
            long senderPeerUid,
            bool isServerLocal,
            long playerId,
            string playerName,
            long killerPlayerId,
            string disguiseName)
        {
            int prevHidersAlive = SessionEngine.HidersAlive;
            MatchParticipant victimBefore = SessionEngine.FindParticipant(playerId, isServerLocal ? 0L : senderPeerUid, playerName);
            PlayerRole victimPrevRole = victimBefore != null ? victimBefore.Role : PlayerRole.None;
            string resolvedVictimName = victimBefore != null && !string.IsNullOrEmpty(victimBefore.PlayerName)
                ? victimBefore.PlayerName
                : (!string.IsNullOrEmpty(playerName) ? playerName : "Player");

            bool changed = SessionEngine.TryEliminateParticipant(
                senderPeerUid,
                isServerLocal,
                playerId,
                playerName,
                killerPlayerId,
                PropHuntConfig.EffectiveInfectedMode,
                PropHuntState.IsActiveHunt);

            if (changed)
            {
                _roleCsvDirty = true;
                UpdateAliveCountsFromServerParticipants();

                if (victimPrevRole == PlayerRole.Hider)
                {
                    MatchParticipant killer = killerPlayerId != 0L ? SessionEngine.FindParticipant(killerPlayerId) : null;
                    string killerName = killer != null && !string.IsNullOrEmpty(killer.PlayerName) ? killer.PlayerName : null;
                    string propSuffix = !string.IsNullOrWhiteSpace(disguiseName) ? $" (disguised as {disguiseName})" : string.Empty;
                    int hidersLeft = PropHuntState.HidersAlive;

                    string killMsg = killerName != null
                        ? $"{killerName} smashed {resolvedVictimName}{propSuffix}! ({hidersLeft} Hider(s) left)"
                        : $"{resolvedVictimName}{propSuffix} was eliminated! ({hidersLeft} Hider(s) left)";
                    BroadcastKillFeed(killMsg, showCenterBanner: false);

                    if (PropHuntState.CurrentMode == MatchMode.Standard && prevHidersAlive >= 2 && hidersLeft == 1)
                    {
                        BroadcastKillFeed("FINAL HIDER REMAINING!", showCenterBanner: true);
                    }
                }
                else if (victimPrevRole == PlayerRole.Seeker)
                {
                    BroadcastKillFeed($"{resolvedVictimName} (Seeker) was knocked out!", showCenterBanner: false);
                }

                BroadcastScoreboard();
                EvaluateWinConditionsServer();
                if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                {
                    BroadcastMatchState();
                }
            }
        }

        private static bool RefreshParticipantConnectivity()
        {
            if (ZNet.instance == null)
            {
                return false;
            }

            bool anyChanged = false;
            List<ZNetPeer> peers = ZNet.instance.GetPeers();
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p.PeerUid == 0L)
                {
                    continue;
                }

                bool connected = false;
                if (peers != null)
                {
                    for (int j = 0; j < peers.Count; j++)
                    {
                        if (peers[j] != null && peers[j].m_uid == p.PeerUid)
                        {
                            connected = true;
                            break;
                        }
                    }
                }

                if (!connected)
                {
                    if (SessionEngine.MarkDisconnected(p.PeerUid))
                    {
                        anyChanged = true;
                    }
                }
            }

            return anyChanged;
        }

        private static void UpdateAliveCountsFromServerParticipants()
        {
            PropHuntState.HidersAlive = SessionEngine.HidersAlive;
            PropHuntState.SeekersCount = SessionEngine.SeekersAlive;
        }

        private static void SyncServerConfigToAll()
        {
            if (_rpcConfigSync == null)
            {
                return;
            }

            var pkg = new ZPackage();
            PropHuntConfig.WriteSyncedConfig(pkg);
            BroadcastRpc(_rpcConfigSync, pkg, HandleConfigSyncClient);
        }

        private static void BroadcastMatchState()
        {
            if (_rpcMatchState == null)
            {
                return;
            }

            ZPackage pkg = BuildMatchStatePackage();
            BroadcastRpc(_rpcMatchState, pkg, HandleMatchStateClient);
        }

        private static ZPackage BuildMatchStatePackage()
        {
            var pkg = new ZPackage();
            pkg.Write((int)PropHuntState.CurrentPhase);
            pkg.Write((int)PropHuntState.CurrentMode);
            pkg.Write(PropHuntState.PhaseRemainingSec);
            pkg.Write(PropHuntState.RoundNumber);
            pkg.Write(PropHuntState.HidersAlive);
            pkg.Write(PropHuntState.SeekersCount);
            pkg.Write(PropHuntState.ActiveArenaIndex);
            pkg.Write(PropHuntState.ActiveArenaName ?? string.Empty);
            pkg.Write(PropHuntState.ArenaOrigin);
            pkg.Write(PropHuntState.HiderSpawnPos);
            pkg.Write(PropHuntState.SeekerSpawnPos);
            pkg.Write(PropHuntState.DecoysRemaining);
            pkg.Write(PropHuntState.DecoysTotal);
            pkg.Write(BuildRoleAssignmentsCsv());
            return pkg;
        }

        private static void BroadcastScoreboard()
        {
            if (_rpcScoreboard == null)
            {
                return;
            }

            ZPackage pkg = BuildScoreboardPackage();
            BroadcastRpc(_rpcScoreboard, pkg, HandleScoreboardClient);
        }

        private static ZPackage BuildScoreboardPackage()
        {
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            var pkg = new ZPackage();
            pkg.Write(participants.Count);
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                pkg.Write(p.PlayerName ?? string.Empty);
                pkg.Write((int)p.Role);
                pkg.Write(p.Wins);
                pkg.Write(p.Eliminations);
                pkg.Write(p.Alive);
            }

            return pkg;
        }

        private static void SendFullSyncToPeer(long peerUid)
        {
            if (peerUid == 0L)
            {
                return;
            }

            if (_rpcConfigSync != null)
            {
                var cfgPkg = new ZPackage();
                PropHuntConfig.WriteSyncedConfig(cfgPkg);
                _rpcConfigSync.SendPackage(peerUid, cfgPkg);
            }

            if (_rpcMatchState != null)
            {
                _rpcMatchState.SendPackage(peerUid, BuildMatchStatePackage());
            }

            if (_rpcScoreboard != null)
            {
                _rpcScoreboard.SendPackage(peerUid, BuildScoreboardPackage());
            }
        }

        private static void SendArenaWarpToParticipant(
            MatchParticipant p,
            Vector3 targetPos,
            Quaternion targetRot,
            bool forceDaylight,
            bool returnToSnapshot)
        {
            if (p.PeerUid == 0L)
            {
                SkyArenaManager.HandleArenaWarpClient(targetPos, targetRot, forceDaylight, returnToSnapshot);
                return;
            }

            if (_rpcArenaWarp == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(targetPos);
            pkg.Write(targetRot);
            pkg.Write(forceDaylight);
            pkg.Write(returnToSnapshot);
            _rpcArenaWarp.SendPackage(p.PeerUid, pkg);
        }

        private static void BroadcastRpc(CustomRPC rpc, ZPackage pkg, Action<ZPackage> localClientHandler)
        {
            if (rpc == null || pkg == null)
            {
                return;
            }

            if (ZNet.instance != null)
            {
                List<ZNetPeer> peers = ZNet.instance.GetPeers();
                if (peers != null && peers.Count > 0)
                {
                    rpc.SendPackage(peers, pkg);
                }

                if (!GUIManager.IsHeadless() && localClientHandler != null)
                {
                    pkg.SetPos(0);
                    localClientHandler.Invoke(pkg);
                }
            }
        }

        private static string BuildRoleAssignmentsCsv()
        {
            if (!_roleCsvDirty)
            {
                return _cachedRoleCsv;
            }

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            if (participants.Count == 0)
            {
                _cachedRoleCsv = string.Empty;
                _roleCsvDirty = false;
                return _cachedRoleCsv;
            }

            var sb = new StringBuilder(participants.Count * 28);
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(p.PlayerId);
                sb.Append(':');
                sb.Append(p.PeerUid);
                sb.Append(':');
                sb.Append((int)p.Role);
                sb.Append(':');
                sb.Append(p.Alive ? '1' : '0');
            }

            _cachedRoleCsv = sb.ToString();
            _roleCsvDirty = false;
            return _cachedRoleCsv;
        }

        private static void SendCommandReply(ZNetPeer peer, bool isServerLocal, string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (!isServerLocal && ZNet.instance != null && peer?.m_rpc != null)
            {
                ZNet.instance.RemotePrint(peer.m_rpc, message);
            }
            else
            {
                Jotunn.Logger.LogInfo("[MatchStateMachine] " + message);
            }
        }

        private static void ExecuteAdminCommandServer(long senderPeerUid, bool isServerLocal, string commandArgs)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            ZNetPeer peer = isServerLocal ? null : ZNet.instance.GetPeer(senderPeerUid);
            if (!isServerLocal)
            {
                string hostName = peer?.m_socket?.GetHostName();
                bool isAdmin = peer != null &&
                               !string.IsNullOrEmpty(hostName) &&
                               (ZNet.instance.IsAdmin(hostName) ||
                                ZNet.instance.ListContainsId(ZNet.instance.m_adminList, hostName));
                if (!isAdmin)
                {
                    Jotunn.Logger.LogWarning($"[MatchStateMachine] Rejected unauthorized PH_AdminCommand from peer {senderPeerUid}.");
                    SendCommandReply(peer, isServerLocal: false, "[PropHunt] Admin permission required.");
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(commandArgs))
            {
                return;
            }

            string[] parts = commandArgs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return;
            }

            string verb = parts[0].ToLowerInvariant();
            switch (verb)
            {
                case "start":
                {
                    string arenaArg = parts.Length >= 2 ? string.Join(" ", parts, 1, parts.Length - 1) : null;
                    bool ok = StartMatch(arenaArg);
                    SendCommandReply(peer, isServerLocal, ok ? "[PropHunt] Starting match..." : "[PropHunt] Could not start match (already in progress or unavailable).");
                    break;
                }

                case "stop":
                    StopMatch();
                    SendCommandReply(peer, isServerLocal, "[PropHunt] Match stopped.");
                    break;

                case "practice":
                {
                    if (parts.Length >= 2 &&
                        (string.Equals(parts[1], "seeker", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(parts[1], "decoy", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(parts[1], "decoys", StringComparison.OrdinalIgnoreCase)))
                    {
                        string arenaArg = parts.Length >= 3 ? string.Join(" ", parts, 2, parts.Length - 2) : null;
                        bool ok = StartPracticeMatch(MatchMode.PracticeSeeker, arenaArg);
                        SendCommandReply(peer, isServerLocal, ok ? "[PropHunt] Starting Seeker practice..." : "[PropHunt] Could not start Seeker practice.");
                    }
                    else
                    {
                        string arenaArg;
                        if (parts.Length >= 2 && string.Equals(parts[1], "hider", StringComparison.OrdinalIgnoreCase))
                        {
                            arenaArg = parts.Length >= 3 ? string.Join(" ", parts, 2, parts.Length - 2) : null;
                        }
                        else
                        {
                            arenaArg = parts.Length >= 2 ? string.Join(" ", parts, 1, parts.Length - 1) : null;
                        }

                        bool ok = StartPracticeMatch(MatchMode.PracticeHider, arenaArg);
                        SendCommandReply(peer, isServerLocal, ok ? "[PropHunt] Starting Hider practice..." : "[PropHunt] Could not start Hider practice.");
                    }
                    break;
                }

                case "audit":
                {
                    string audit = SkyArenaManager.RunLivePrefabAudit();
                    SendCommandReply(peer, isServerLocal, audit);
                    break;
                }

                default:
                    SendCommandReply(peer, isServerLocal, $"[PropHunt] Unknown admin command '{verb}'.");
                    break;
            }
        }

        // -----------------------------------------------------------------
        // RPC Handlers
        // -----------------------------------------------------------------

        private static IEnumerator OnMatchStateServer(long sender, ZPackage pkg)
        {
            if (ZNet.instance != null && ZNet.instance.IsServer() && pkg != null && pkg.Size() > 0)
            {
                int opCode = pkg.ReadInt();
                if (opCode == ClientEliminatedOpCode)
                {
                    long playerId = pkg.ReadLong();
                    string playerName = pkg.ReadString();
                    long killerPlayerId = pkg.ReadLong();
                    string disguiseName = pkg.GetPos() < pkg.Size() ? pkg.ReadString() : string.Empty;
                    HandlePlayerEliminatedServer(sender, isServerLocal: false, playerId, playerName, killerPlayerId, disguiseName);
                }
                else if (opCode == ClientDecoyHitOpCode)
                {
                    ZDOID zdoId = pkg.ReadZDOID();
                    Vector3 hitPos = pkg.ReadVector3();
                    HandleDecoyHitServer(zdoId, hitPos);
                }
            }

            yield break;
        }

        private static IEnumerator OnMatchStateClient(long sender, ZPackage pkg)
        {
            HandleMatchStateClient(pkg);
            yield break;
        }

        private static IEnumerator OnRoundEndServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnRoundEndClient(long sender, ZPackage pkg)
        {
            HandleRoundEndClient(pkg);
            yield break;
        }

        private static IEnumerator OnTriggerTauntServer(long sender, ZPackage pkg)
        {
            TauntAudioManager.HandleTauntServer(sender, pkg);
            yield break;
        }

        private static IEnumerator OnTriggerTauntClient(long sender, ZPackage pkg)
        {
            TauntAudioManager.HandleTauntClient(pkg);
            yield break;
        }

        private static IEnumerator OnArenaWarpServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnArenaWarpClient(long sender, ZPackage pkg)
        {
            if (pkg != null && pkg.Size() > 0)
            {
                Vector3 targetPos = pkg.ReadVector3();
                Quaternion targetRot = pkg.ReadQuaternion();
                bool forceDaylight = pkg.ReadBool();
                bool returnToSnapshot = pkg.ReadBool();

                Player local = Player.m_localPlayer;
                if (local != null && !returnToSnapshot && !CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.CaptureLocalSnapshot(local);
                }

                SkyArenaManager.HandleArenaWarpClient(targetPos, targetRot, forceDaylight, returnToSnapshot);
            }

            yield break;
        }

        private static IEnumerator OnScoreboardServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnScoreboardClient(long sender, ZPackage pkg)
        {
            HandleScoreboardClient(pkg);
            yield break;
        }

        private static IEnumerator OnConfigSyncServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnConfigSyncClient(long sender, ZPackage pkg)
        {
            HandleConfigSyncClient(pkg);
            yield break;
        }

        private static IEnumerator OnAdminCommandServer(long sender, ZPackage pkg)
        {
            if (ZNet.instance != null && ZNet.instance.IsServer() && pkg != null && pkg.Size() > 0)
            {
                string args = pkg.ReadString();
                ExecuteAdminCommandServer(sender, isServerLocal: false, args);
            }

            yield break;
        }

        private static IEnumerator OnAdminCommandClient(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnKillFeedServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnKillFeedClient(long sender, ZPackage pkg)
        {
            HandleKillFeedClient(pkg);
            yield break;
        }

        // -----------------------------------------------------------------
        // Client State Application
        // -----------------------------------------------------------------

        private static void HandleMatchStateClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            PropHuntPhase previousPhase = _lastHandledClientPhase;
            PropHuntPhase nextPhase = ParsePhase(pkg.ReadInt());
            MatchMode nextMode = ParseMatchMode(pkg.ReadInt());
            float remainingSec = pkg.ReadSingle();
            int roundNumber = pkg.ReadInt();
            int hidersAlive = pkg.ReadInt();
            int seekersCount = pkg.ReadInt();
            int activeArenaIndex = pkg.ReadInt();
            string activeArenaName = pkg.ReadString() ?? string.Empty;
            Vector3 arenaOrigin = pkg.ReadVector3();
            Vector3 hiderSpawnPos = pkg.ReadVector3();
            Vector3 seekerSpawnPos = pkg.ReadVector3();
            int decoysRemaining = pkg.ReadInt();
            int decoysTotal = pkg.ReadInt();
            string roleCsv = pkg.ReadString() ?? string.Empty;

            PropHuntState.CurrentPhase = nextPhase;
            PropHuntState.CurrentMode = nextMode;
            PropHuntState.PhaseRemainingSec = remainingSec;
            PropHuntState.RoundNumber = roundNumber;
            PropHuntState.HidersAlive = hidersAlive;
            PropHuntState.SeekersCount = seekersCount;
            PropHuntState.ActiveArenaIndex = activeArenaIndex;
            PropHuntState.ActiveArenaName = activeArenaName;
            PropHuntState.ArenaOrigin = arenaOrigin;
            PropHuntState.HiderSpawnPos = hiderSpawnPos;
            PropHuntState.SeekerSpawnPos = seekerSpawnPos;
            PropHuntState.DecoysRemaining = decoysRemaining;
            PropHuntState.DecoysTotal = decoysTotal;
            _lastHandledClientPhase = nextPhase;

            Player local = Player.m_localPlayer;
            long localId = local != null ? local.GetPlayerID() : 0L;

            if (!string.Equals(roleCsv, _lastParsedRoleCsv, StringComparison.Ordinal) || localId != _lastParsedLocalId)
            {
                _lastParsedRoleCsv = roleCsv;
                _lastParsedLocalId = localId;
                _cachedLocalAssignedRole = PlayerRole.None;
                _cachedLocalAlive = true;

                if (!string.IsNullOrEmpty(roleCsv))
                {
                    string[] entries = roleCsv.Split(',');
                    for (int i = 0; i < entries.Length; i++)
                    {
                        string[] parts = entries[i].Split(':');
                        if (parts.Length < 3)
                        {
                            continue;
                        }

                        if (!long.TryParse(parts[0], out long pid))
                        {
                            continue;
                        }

                        int roleInt;
                        bool alive;
                        if (parts.Length >= 4)
                        {
                            if (!int.TryParse(parts[2], out roleInt))
                            {
                                continue;
                            }

                            alive = parts[3] == "1";
                        }
                        else
                        {
                            if (!int.TryParse(parts[1], out roleInt))
                            {
                                continue;
                            }

                            alive = parts[2] == "1";
                        }

                        PlayerRole role = ParsePlayerRole(roleInt);
                        PropHuntState.SetSyncedRole(pid, role);

                        if (localId != 0L && pid == localId)
                        {
                            _cachedLocalAssignedRole = role;
                            _cachedLocalAlive = alive;
                        }
                    }
                }
            }

            PlayerRole localAssignedRole = _cachedLocalAssignedRole;
            bool localAlive = _cachedLocalAlive;

            if (local != null)
            {
                if (nextPhase == PropHuntPhase.PreHide && previousPhase != PropHuntPhase.PreHide)
                {
                    if (!CharacterSnapshotService.HasActiveSnapshot)
                    {
                        CharacterSnapshotService.CaptureLocalSnapshot(local);
                    }

                    DisguiseVisualController.ClearDisguise(local);
                    PropColliderController.RestoreOriginalCollider(local);
                    PropOrbitCameraPatches.ResetOrbit();
                    SpectatorDeathPatches.ExitSpectatorMode(local);
                    TauntAudioManager.ResetTimers();

                    PropHuntState.SetRole(local, localAssignedRole);
                    PropHuntState.SetAlive(local, localAlive);
                    PropHuntState.SetDisguiseHash(local, 0);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.SetHoverText(local, string.Empty);

                    ForcedPvpPatches.EnsureLocalPvp(false);

                    if (localAssignedRole == PlayerRole.Seeker)
                    {
                        float hp = PropHuntConfig.EffectiveSeekerBaseHp;
                        local.SetMaxHealth(hp);
                        local.SetHealth(hp);
                        local.m_stamina = local.GetMaxStamina();
                        ForcedPvpPatches.EnsureSeekerMeleeReady(local);
                        string msg = nextMode == MatchMode.PracticeSeeker
                            ? "SEEKER PRACTICE! Get ready to hunt hidden decoy props!"
                            : "You are a SEEKER! Wait for the blindfold to lift.";
                        PropHuntHud.ShowCenterNotification(msg);
                    }
                    else if (localAssignedRole == PlayerRole.Hider)
                    {
                        float hp = PropHuntConfig.EffectiveMediumPropHp;
                        local.SetMaxHealth(hp);
                        local.SetHealth(hp);
                        local.m_stamina = local.GetMaxStamina();
                        string msg = nextMode == MatchMode.PracticeHider
                            ? "HIDER PRACTICE! Press [G] on props to disguise, [F] to lock, [T] to taunt!"
                            : "You are a HIDER! Aim at a prop and press [G] to disguise!";
                        PropHuntHud.ShowCenterNotification(msg);
                    }
                    else
                    {
                        local.m_stamina = local.GetMaxStamina();
                    }

                    StealthLeakPatches.PurgeHiderEnemyHuds();
                }
                else if (nextPhase == PropHuntPhase.ActiveHunt && previousPhase != PropHuntPhase.ActiveHunt)
                {
                    ForcedPvpPatches.EnsureLocalPvp(nextMode == MatchMode.Standard);
                    StealthLeakPatches.PurgeHiderEnemyHuds();

                    PlayerRole currentRole = PropHuntState.GetRole(local);
                    if (currentRole == PlayerRole.Seeker)
                    {
                        ForcedPvpPatches.EnsureSeekerMeleeReady(local);
                        string msg = nextMode == MatchMode.PracticeSeeker
                            ? "PRACTICE HUNT STARTED! Smash all hidden decoy props — listen for taunts!"
                            : "HUNT STARTED! Find and eliminate the disguised props!";
                        PropHuntHud.ShowCenterNotification(msg);
                    }
                    else if (currentRole == PlayerRole.Hider)
                    {
                        if (PropHuntState.IsAlive(local) && PropHuntState.GetDisguiseHash(local) == 0)
                        {
                            PropSampler.TryApplyFallbackDisguise(local);
                        }

                        string msg = nextMode == MatchMode.PracticeHider
                            ? "PRACTICE ACTIVE! Explore hiding spots and test disguises."
                            : "Seekers released! Stay hidden!";
                        PropHuntHud.ShowCenterNotification(msg);
                    }
                }
                else if (nextPhase == PropHuntPhase.Lobby && previousPhase != PropHuntPhase.Lobby)
                {
                    PerformClientMatchCleanup(local);
                }
            }
            else if (nextPhase == PropHuntPhase.Lobby && previousPhase != PropHuntPhase.Lobby)
            {
                _lastParsedRoleCsv = null;
                _lastParsedLocalId = 0L;
                SkyArenaManager.ResetDaylightOverride();
                PropHuntConfig.ClearSyncedOverrides();
                PropWhitelist.Initialize();
                PropHuntState.ResetAllState();
            }
        }

        private static void PerformClientMatchCleanup(Player local)
        {
            _lastHandledClientPhase = PropHuntPhase.Lobby;
            _lastParsedRoleCsv = null;
            _lastParsedLocalId = 0L;

            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();
            SpectatorDeathPatches.ExitAllSpectators();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            HoverSpoofPatches.ClearAllSpoofProxies();
            TauntAudioManager.ResetTimers();
            PropSampler.ResetCooldown();
            SkyArenaManager.ResetDaylightOverride();

            if (local != null && CharacterSnapshotService.HasActiveSnapshot)
            {
                CharacterSnapshotService.RestoreLocalSnapshot(local);
            }
            else
            {
                ForcedPvpPatches.EnsureLocalPvp(false);
            }

            ForcedPvpPatches.ResetPvpLock();
            PropHuntHud.ResetHudState();
            PropHuntConfig.ClearSyncedOverrides();
            PropWhitelist.Initialize();
            PropHuntState.ResetAllState();

            if (Game.instance != null)
            {
                StatNormalizationPatches.BypassSaveBlock = true;
                try
                {
                    Game.instance.SavePlayerProfile(false, false);
                }
                finally
                {
                    StatNormalizationPatches.BypassSaveBlock = false;
                }
            }
        }

        private static void HandleRoundEndClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            int winningTeamInt = pkg.ReadInt();
            string summary = pkg.ReadString();
            float resetCountdown = pkg.ReadSingle();

            PropHuntState.LastWinningTeam = ParseWinningTeam(winningTeamInt);
            PropHuntState.LastRoundSummary = summary ?? string.Empty;
            PropHuntState.PhaseRemainingSec = resetCountdown;

            // Reveal all disguised Hiders at round end
            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                PropHuntState.SetDisguiseHash(local, 0);
                PropHuntState.SetPositionLocked(local, false);
            }

            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            ForcedPvpPatches.EnsureLocalPvp(false);

            string bannerMsg = PropHuntState.LastWinningTeam == WinningTeam.Seekers
                ? "SEEKERS WIN!"
                : PropHuntState.LastWinningTeam == WinningTeam.Hiders
                    ? "HIDERS WIN!"
                    : "ROUND OVER!";
            PropHuntHud.ShowCenterNotification(bannerMsg);
        }

        private static void HandleKillFeedClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            string message = pkg.ReadString();
            bool isCenterBanner = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (isCenterBanner)
            {
                PropHuntHud.ShowCenterNotification(message);
            }

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                local.Message(MessageHud.MessageType.TopLeft, message, 0, null, false);
            }
        }

        private static void HandleScoreboardClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            int count = pkg.ReadInt();
            var entries = new List<PropHuntHud.ScoreboardEntry>(Mathf.Max(0, count));

            for (int i = 0; i < count; i++)
            {
                string name = pkg.ReadString();
                int roleInt = pkg.ReadInt();
                int wins = pkg.ReadInt();
                int elims = pkg.ReadInt();
                bool alive = pkg.ReadBool();

                PlayerRole role = ParsePlayerRole(roleInt);

                entries.Add(new PropHuntHud.ScoreboardEntry
                {
                    PlayerName = name,
                    Role = role,
                    Wins = wins,
                    Eliminations = elims,
                    Alive = alive
                });
            }

            PropHuntHud.UpdateScoreboardEntries(entries);
        }

        private static void HandleConfigSyncClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            PropHuntConfig.ApplySyncedConfig(pkg);
            PropWhitelist.Initialize();
        }

        private static PropHuntPhase ParsePhase(int value)
        {
            switch ((PropHuntPhase)value)
            {
                case PropHuntPhase.Lobby:
                case PropHuntPhase.PreHide:
                case PropHuntPhase.ActiveHunt:
                case PropHuntPhase.RoundEnd:
                case PropHuntPhase.Reset:
                    return (PropHuntPhase)value;
                default:
                    return PropHuntPhase.Lobby;
            }
        }

        private static MatchMode ParseMatchMode(int value)
        {
            switch ((MatchMode)value)
            {
                case MatchMode.Standard:
                case MatchMode.PracticeHider:
                case MatchMode.PracticeSeeker:
                    return (MatchMode)value;
                default:
                    return MatchMode.Standard;
            }
        }

        private static PlayerRole ParsePlayerRole(int value)
        {
            switch ((PlayerRole)value)
            {
                case PlayerRole.None:
                case PlayerRole.Hider:
                case PlayerRole.Seeker:
                case PlayerRole.Spectator:
                    return (PlayerRole)value;
                default:
                    return PlayerRole.None;
            }
        }

        private static WinningTeam ParseWinningTeam(int value)
        {
            switch ((WinningTeam)value)
            {
                case WinningTeam.Draw:
                case WinningTeam.Hiders:
                case WinningTeam.Seekers:
                    return (WinningTeam)value;
                default:
                    return WinningTeam.Draw;
            }
        }

        private static long ResolvePeerPlayerId(ZNetPeer peer)
        {
            if (peer == null)
            {
                return 0L;
            }

            if (!peer.m_characterID.IsNone() && ZDOMan.instance != null)
            {
                ZDO zdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (zdo != null)
                {
                    long pid = zdo.GetLong(HashPlayerId, 0L);
                    if (pid != 0L)
                    {
                        return pid;
                    }
                }
            }

            return peer.m_uid;
        }

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_CharacterID), new[] { typeof(ZRpc), typeof(ZDOID) })]
        private static class LateJoinerSyncPatch
        {
            private static void Postfix(ZNet __instance, ZRpc rpc)
            {
                if (__instance == null || !__instance.IsServer() || !PropHuntState.IsInMatch || rpc == null)
                {
                    return;
                }

                ZNetPeer peer = __instance.GetPeer(rpc);
                if (peer == null || peer.m_uid == 0L)
                {
                    return;
                }

                SendFullSyncToPeer(peer.m_uid);
            }
        }
    }
}
