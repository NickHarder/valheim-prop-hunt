using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
        private const float DoppelgangerMimicTauntIntervalSec = 15f;
        private const float DoppelgangerDecoyRechargeIntervalSec = 25f;
        private const float FreezeRescueRadiusSq = 3.0f * 3.0f;
        private const float FreezeRescueDurationSec = 2.0f;
        private const float FreezeRescueSpeedBurstSec = 1.5f;
        private const float AutoChainDelaySec = 1.5f;
        private const float ClutchAbilityMaxDistanceSq = 10f * 10f;
        private const float PlainSightRadiusSq = 14f * 14f;
        private const int PracticeDecoyCount = 6;
        private const int MaxDecoyChargeCap = 5;
        private const int ClientEliminatedOpCode = 1;
        private const int ClientDecoyHitOpCode = 2;
        private const int ClientHiderDecoyHitOpCode = 3;
        private const int ClientWhiffOpCode = 4;
        private const int AdminClientReplyOpCode = 1;
        private const int AdminClientArenaListOpCode = 2;
        private const int ModeEventRouletteMorph = 1;
        private const int ModeEventDoppelgangerRecharge = 2;
        private const int ModeEventTagSwapToHider = 3;
        private const int ModeEventFreezeUnfreeze = 4;
        private const int ModeEventFreezeRescueProgress = 5;

        private static readonly int HashPlayerId = "playerID".GetStableHashCode();
        private static readonly MatchSessionEngine SessionEngine = new MatchSessionEngine();
        private static readonly System.Random SessionRng = new System.Random();
        private static readonly List<Vector3> ScratchSeekerPositions = new List<Vector3>(8);
        private static readonly Dictionary<long, int> DoppelgangerBonusDecoysUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> DoppelgangerLastBonusDecoyTimeByPlayer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> FreezeRescueTimersByVictimId = new Dictionary<long, float>();
        private static readonly Dictionary<long, long> FreezeLastRescuerByVictimId = new Dictionary<long, long>();
        private static readonly HashSet<long> FreezeActiveProgressTargets = new HashSet<long>();
        private static readonly List<long> ScratchProgressCleanupIds = new List<long>(8);

        private static CustomRPC _rpcMatchState;
        private static CustomRPC _rpcRoundEnd;
        private static CustomRPC _rpcTriggerTaunt;
        private static CustomRPC _rpcArenaWarp;
        private static CustomRPC _rpcScoreboard;
        private static CustomRPC _rpcConfigSync;
        private static CustomRPC _rpcAdminCommand;
        private static CustomRPC _rpcKillFeed;
        private static CustomRPC _rpcClutchAbility;
        private static CustomRPC _rpcMapVote;
        private static CustomRPC _rpcModeEvent;

        private static bool _rpcsInitialized;
        private static bool _isStartingMatch;
        private static bool _explicitStopRequested;
        private static float _winPollTimer;
        private static float _stateSyncTimer;
        private static float _decoyTauntTimer;
        private static float _rouletteMorphTimer;
        private static float _doppelgangerMimicTauntTimer;
        private static float _doppelgangerRechargeTimer;
        private static int _doppelgangerBonusDecoysGranted;
        private static int _arenaRotationCursor;
        private static int _localMapVoteIndex = -1;
        private static Coroutine _startRoutine;
        private static Coroutine _autoChainRoutine;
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
            _rpcClutchAbility = NetworkManager.Instance.AddRPC("PH_ClutchAbility", OnClutchAbilityServer, OnClutchAbilityClient);
            _rpcMapVote = NetworkManager.Instance.AddRPC("PH_MapVote", OnMapVoteServer, OnMapVoteClient);
            _rpcModeEvent = NetworkManager.Instance.AddRPC("PH_ModeEvent", OnModeEventServer, OnModeEventClient);

            SwingWrongHitDebouncer.OnDecoyPropHit += HandleLocalDecoyHit;
            SwingWrongHitDebouncer.OnHiderCloneDecoyHit += HandleLocalHiderCloneDecoyHit;
            SwingWrongHitDebouncer.OnLocalWhiffPenaltyApplied += HandleLocalWhiffPenaltyApplied;
            HiderAbilityController.OnLocalClutchAbilityRequested += HandleLocalClutchAbilityRequested;
            TauntAudioManager.OnServerTauntAccepted += HandleServerTauntAccepted;
            PropHuntMenuPanel.OnLocalMapVoteSelected += SendMapVoteSelection;
            PropHuntMenuPanel.OnLocalHostCommandRequested += RequestAdminCommand;
            PropHuntMenuPanel.OnLocalLoadoutSelected += HandleLocalLoadoutSelected;
            PropHuntMenuPanel.OnLocalUtilitySelected += HandleLocalUtilitySelected;
        }

        private static void HandleLocalLoadoutSelected(SeekerLoadoutClass cls)
        {
            SeekerLoadoutService.SelectLoadout(Player.m_localPlayer, cls);
        }

        private static void HandleLocalUtilitySelected(SeekerUtilityType util)
        {
            SeekerLoadoutService.SelectUtility(Player.m_localPlayer, util);
        }

        private static void ResetServerModeState()
        {
            _rouletteMorphTimer = 0f;
            _doppelgangerMimicTauntTimer = 0f;
            _doppelgangerRechargeTimer = 0f;
            _doppelgangerBonusDecoysGranted = 0;
            DoppelgangerBonusDecoysUsedByPlayer.Clear();
            DoppelgangerLastBonusDecoyTimeByPlayer.Clear();
            FreezeRescueTimersByVictimId.Clear();
            FreezeLastRescuerByVictimId.Clear();
            FreezeActiveProgressTargets.Clear();
            PropHuntState.PropRouletteNextMorphSec = 0f;
            PropHuntState.FreezeRescueProgress01 = 0f;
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
            _localMapVoteIndex = -1;
            _explicitStopRequested = false;
            ResetServerModeState();
            HiderAbilityController.ResetAll();
            PropHuntMenuPanel.ResetState();
            SessionEngine.ResetSession();
        }

        public static void Shutdown()
        {
            if (_startRoutine != null && ZNet.instance != null)
            {
                ZNet.instance.StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            if (_autoChainRoutine != null && ZNet.instance != null)
            {
                ZNet.instance.StopCoroutine(_autoChainRoutine);
                _autoChainRoutine = null;
            }

            _isStartingMatch = false;
            _explicitStopRequested = true;

            if (ZNet.instance != null && ZNet.instance.IsServer() && PropHuntState.IsInMatch)
            {
                SkyArenaManager.CleanupCurrentArena(
                    PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                        ? PropHuntState.ArenaOrigin
                        : SkyArenaManager.GetConfiguredArenaOrigin());
            }

            SwingWrongHitDebouncer.OnDecoyPropHit -= HandleLocalDecoyHit;
            SwingWrongHitDebouncer.OnHiderCloneDecoyHit -= HandleLocalHiderCloneDecoyHit;
            SwingWrongHitDebouncer.OnLocalWhiffPenaltyApplied -= HandleLocalWhiffPenaltyApplied;
            HiderAbilityController.OnLocalClutchAbilityRequested -= HandleLocalClutchAbilityRequested;
            TauntAudioManager.OnServerTauntAccepted -= HandleServerTauntAccepted;
            PropHuntMenuPanel.OnLocalMapVoteSelected -= SendMapVoteSelection;
            PropHuntMenuPanel.OnLocalHostCommandRequested -= RequestAdminCommand;
            PropHuntMenuPanel.OnLocalLoadoutSelected -= HandleLocalLoadoutSelected;
            PropHuntMenuPanel.OnLocalUtilitySelected -= HandleLocalUtilitySelected;
            _rpcsInitialized = false;

            CharacterSnapshotService.CancelWarpHold();
            SkyArenaManager.ResetDaylightOverride();
            HiderAbilityController.ResetAll();
            PropHuntMenuPanel.ResetState();
            ResetClientSessionState();
            PropHuntState.ResetWorldSession();
        }

        public static List<string> GetAvailableArenas()
        {
            return SkyArenaManager.GetAvailableArenas();
        }

        public static bool StartMatch(string arenaName = null)
        {
            return StartMatch(arenaName, PropHuntConfig.EffectiveSelectedMatchMode);
        }

        public static bool StartMatch(string arenaName, MatchMode explicitMode)
        {
            MatchMode effectiveMode = explicitMode.IsCompetitive()
                ? explicitMode
                : PropHuntConfig.EffectiveSelectedMatchMode;
            return BeginMatchInternal(effectiveMode, arenaName);
        }

        public static bool StartPracticeMatch(MatchMode mode, string arenaName = null)
        {
            MatchMode effectiveMode = mode.IsPractice() ? mode : MatchMode.PracticeHider;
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
            _explicitStopRequested = false;

            if (_autoChainRoutine != null)
            {
                ZNet.instance.StopCoroutine(_autoChainRoutine);
                _autoChainRoutine = null;
            }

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

            _explicitStopRequested = true;

            if (_autoChainRoutine != null)
            {
                ZNet.instance.StopCoroutine(_autoChainRoutine);
                _autoChainRoutine = null;
            }

            bool wasStarting = _isStartingMatch;
            if (_startRoutine != null)
            {
                ZNet.instance.StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            _isStartingMatch = false;
            SessionEngine.ClearMapVote();
            _localMapVoteIndex = -1;
            BroadcastMapVoteState();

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

        public static void TickClient(float dt)
        {
            if (ZNet.instance == null || ZNet.instance.IsServer() || !PropHuntState.IsActiveHunt)
            {
                return;
            }

            if (PropHuntState.CurrentMode == MatchMode.PropRoulette && PropHuntState.PropRouletteNextMorphSec > 0f)
            {
                PropHuntState.PropRouletteNextMorphSec = Mathf.Max(0f, PropHuntState.PropRouletteNextMorphSec - dt);
            }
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
                    else if (PropHuntState.CurrentMode == MatchMode.PropRoulette)
                    {
                        _rouletteMorphTimer -= dt;
                        PropHuntState.PropRouletteNextMorphSec = Mathf.Max(0f, _rouletteMorphTimer);
                        if (_rouletteMorphTimer <= 0f)
                        {
                            _rouletteMorphTimer = PropHuntConfig.EffectivePropRouletteIntervalSeconds;
                            PropHuntState.PropRouletteNextMorphSec = _rouletteMorphTimer;
                            BroadcastModeEventRouletteMorph();
                            BroadcastMatchState();
                        }
                    }
                    else if (PropHuntState.CurrentMode == MatchMode.Doppelganger)
                    {
                        _doppelgangerMimicTauntTimer += dt;
                        if (_doppelgangerMimicTauntTimer >= DoppelgangerMimicTauntIntervalSec)
                        {
                            _doppelgangerMimicTauntTimer = 0f;
                            if (SkyArenaManager.TryGetRandomMimicPosition(out Vector3 mimicPos))
                            {
                                BroadcastTauntToAll(0L, mimicPos, SessionRng.Next(0, 6), 1.0f);
                            }
                        }

                        _doppelgangerRechargeTimer += dt;
                        if (_doppelgangerRechargeTimer >= DoppelgangerDecoyRechargeIntervalSec)
                        {
                            _doppelgangerRechargeTimer = 0f;
                            _doppelgangerBonusDecoysGranted++;
                            BroadcastModeEventDoppelgangerRecharge();
                        }
                    }

                    _winPollTimer += dt;
                    if (_winPollTimer >= WinPollIntervalSec)
                    {
                        _winPollTimer = 0f;
                        TrackActiveHuntTelemetryServer(WinPollIntervalSec);
                        if (PropHuntState.CurrentMode == MatchMode.FreezeTag)
                        {
                            TickFreezeTagRescuesServer(WinPollIntervalSec);
                        }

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

        private static void HandleLocalHiderCloneDecoyHit(ZDOID zdoId, Vector3 hitPos)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt || zdoId.IsNone())
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleHiderCloneDecoyHitServer(0L, isServerLocal: true, zdoId, hitPos);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientHiderDecoyHitOpCode);
                pkg.Write(zdoId);
                pkg.Write(hitPos);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleHiderCloneDecoyHitServer(long senderPeerUid, bool isServerLocal, ZDOID zdoId, Vector3 hitPos)
        {
            _ = hitPos;
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                zdoId.IsNone())
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant attacker) ||
                attacker == null ||
                !attacker.Alive ||
                attacker.Role != PlayerRole.Seeker)
            {
                return;
            }

            if (SkyArenaManager.TryDestroyHiderCloneDecoyServer(zdoId, out long ownerId) && ownerId != 0L)
            {
                SessionEngine.RecordDecoyBaited(ownerId);
                BroadcastKillFeed("A Seeker was baited by a Decoy Clone!", showCenterBanner: false);
            }
        }

        private static void HandleLocalWhiffPenaltyApplied(float penaltyHp)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt || penaltyHp <= 0f)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleWhiffServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientWhiffOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleWhiffServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant participant) ||
                participant == null ||
                !participant.Alive ||
                participant.Role != PlayerRole.Seeker)
            {
                return;
            }

            SessionEngine.RecordWhiff(participant.PlayerId, participant.PeerUid);
        }

        private static void HandleServerTauntAccepted(long senderPeerUid)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || !PropHuntState.IsRoundActive)
            {
                return;
            }

            bool isServerLocal = senderPeerUid == 0L;
            if (TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant participant) &&
                participant != null)
            {
                SessionEngine.RecordTaunt(participant.PlayerId, participant.PeerUid);
            }
        }

        private static void HandleLocalClutchAbilityRequested(
            ClutchAbilityType abilityType,
            int prefabHash,
            Vector3 worldPos,
            float lockedYaw,
            float scaleHint)
        {
            if (ZNet.instance == null || !PropHuntState.IsRoundActive)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleClutchAbilityServer(0L, isServerLocal: true, abilityType, prefabHash, worldPos, lockedYaw, scaleHint);
            }
            else if (_rpcClutchAbility != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write((int)abilityType);
                pkg.Write(prefabHash);
                pkg.Write(worldPos);
                pkg.Write(lockedYaw);
                pkg.Write(scaleHint);
                _rpcClutchAbility.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleClutchAbilityServer(
            long senderPeerUid,
            bool isServerLocal,
            ClutchAbilityType abilityType,
            int prefabHash,
            Vector3 worldPos,
            float lockedYaw,
            float scaleHint)
        {
            _ = scaleHint;
            if (ZNet.instance == null || !ZNet.instance.IsServer() || !PropHuntState.IsRoundActive)
            {
                return;
            }

            if (abilityType != ClutchAbilityType.DecoyDrop && abilityType != ClutchAbilityType.SmokePuff)
            {
                return;
            }

            if (float.IsNaN(worldPos.x) || float.IsNaN(worldPos.y) || float.IsNaN(worldPos.z) ||
                float.IsInfinity(worldPos.x) || float.IsInfinity(worldPos.y) || float.IsInfinity(worldPos.z))
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant participant, out Vector3 charPos) ||
                participant == null ||
                !participant.Alive ||
                participant.IsFrozen ||
                participant.Role != PlayerRole.Hider)
            {
                return;
            }

            if ((worldPos - charPos).sqrMagnitude > ClutchAbilityMaxDistanceSq)
            {
                return;
            }

            if (abilityType == ClutchAbilityType.DecoyDrop && !PropWhitelist.IsWhitelisted(prefabHash))
            {
                return;
            }

            bool isPracticeHider = PropHuntState.CurrentMode == MatchMode.PracticeHider;
            bool chargeConsumed = HiderAbilityController.TryConsumeServerCharge(participant.PlayerId, abilityType, isPracticeHider);
            if (!chargeConsumed &&
                abilityType == ClutchAbilityType.DecoyDrop &&
                PropHuntState.CurrentMode == MatchMode.Doppelganger &&
                _doppelgangerBonusDecoysGranted > 0)
            {
                float now = Time.realtimeSinceStartup;
                if (!DoppelgangerLastBonusDecoyTimeByPlayer.TryGetValue(participant.PlayerId, out float prevTime) ||
                    now - prevTime >= 0.4f)
                {
                    DoppelgangerBonusDecoysUsedByPlayer.TryGetValue(participant.PlayerId, out int usedBonus);
                    if (usedBonus < _doppelgangerBonusDecoysGranted)
                    {
                        DoppelgangerBonusDecoysUsedByPlayer[participant.PlayerId] = usedBonus + 1;
                        DoppelgangerLastBonusDecoyTimeByPlayer[participant.PlayerId] = now;
                        chargeConsumed = true;
                    }
                }
            }

            if (!chargeConsumed)
            {
                return;
            }

            if (abilityType == ClutchAbilityType.DecoyDrop)
            {
                float safeYaw = (float.IsNaN(lockedYaw) || float.IsInfinity(lockedYaw))
                    ? 0f
                    : Mathf.Repeat(lockedYaw, 360f);

                // Disguised props are always instantiated at natural 1.0 prefab scale in PropCloneFactory
                // (PropHuntState.HashScaleHint stores collider height in meters, not a uniform scale factor).
                SkyArenaManager.SpawnHiderCloneDecoyServer(prefabHash, worldPos, safeYaw, 1f, participant.PlayerId);
            }
            else if (abilityType == ClutchAbilityType.SmokePuff)
            {
                var outPkg = new ZPackage();
                outPkg.Write((int)ClutchAbilityType.SmokePuff);
                outPkg.Write(worldPos);
                BroadcastRpc(_rpcClutchAbility, outPkg, HandleClutchAbilityClient);
            }
        }

        private static void HandleClutchAbilityClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            ClutchAbilityType abilityType = (ClutchAbilityType)pkg.ReadInt();
            if (abilityType == ClutchAbilityType.SmokePuff)
            {
                Vector3 worldPos = pkg.ReadVector3();
                HiderAbilityController.PlaySmokePuffAt(worldPos);
            }
        }

        public static void SendMapVoteSelection(int optionIndex)
        {
            if (ZNet.instance == null || PropHuntState.CurrentPhase != PropHuntPhase.RoundEnd || optionIndex < 0)
            {
                return;
            }

            _localMapVoteIndex = optionIndex;

            if (ZNet.instance.IsServer())
            {
                HandleMapVoteServer(0L, isServerLocal: true, optionIndex);
            }
            else if (_rpcMapVote != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(optionIndex);
                _rpcMapVote.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleMapVoteServer(long senderPeerUid, bool isServerLocal, int optionIndex)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.RoundEnd ||
                !SessionEngine.HasActiveMapVote)
            {
                return;
            }

            long voterKey;
            if (isServerLocal)
            {
                long localId = (!GUIManager.IsHeadless() && Player.m_localPlayer != null)
                    ? Player.m_localPlayer.GetPlayerID()
                    : 0L;
                voterKey = localId != 0L ? localId : -1L;
            }
            else
            {
                ZNetPeer peer = ZNet.instance.GetPeer(senderPeerUid);
                if (peer == null || !peer.IsReady())
                {
                    return;
                }

                long pid = ResolvePeerPlayerId(peer);
                voterKey = pid != 0L ? pid : senderPeerUid;
            }

            if (SessionEngine.CastMapVote(voterKey, optionIndex))
            {
                BroadcastMapVoteState();
            }
        }

        private static void BroadcastMapVoteState()
        {
            if (_rpcMapVote == null)
            {
                return;
            }

            ZPackage pkg = BuildMapVotePackage();
            BroadcastRpc(_rpcMapVote, pkg, HandleMapVoteClient);
        }

        private static ZPackage BuildMapVotePackage()
        {
            var pkg = new ZPackage();
            if (!SessionEngine.HasActiveMapVote)
            {
                pkg.Write(0);
                return pkg;
            }

            IReadOnlyList<string> options = SessionEngine.CurrentVoteOptions;
            int[] counts = SessionEngine.GetVoteCounts();
            int count = options != null ? options.Count : 0;
            pkg.Write(count);
            for (int i = 0; i < count; i++)
            {
                pkg.Write(options[i] ?? string.Empty);
                pkg.Write(i < counts.Length ? counts[i] : 0);
            }

            return pkg;
        }

        private static void HandleMapVoteClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            int count = pkg.ReadInt();
            if (count <= 0)
            {
                _localMapVoteIndex = -1;
                PropHuntMenuPanel.UpdateMapVoteState(Array.Empty<string>(), Array.Empty<int>(), -1);
                return;
            }

            var options = new List<string>(count);
            var counts = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                options.Add(pkg.ReadString() ?? string.Empty);
                counts.Add(pkg.ReadInt());
            }

            if (_localMapVoteIndex >= count)
            {
                _localMapVoteIndex = -1;
            }

            PropHuntMenuPanel.UpdateMapVoteState(options, counts, _localMapVoteIndex);
        }

        private static void TrackActiveHuntTelemetryServer(float dt)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            ScratchSeekerPositions.Clear();
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.Alive || p.Role != PlayerRole.Seeker)
                {
                    continue;
                }

                if (TryGetParticipantZdoAndPosition(p, out _, out Vector3 seekerPos))
                {
                    ScratchSeekerPositions.Add(seekerPos);
                }
            }

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.Alive || p.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(p, out ZDO hiderZdo, out Vector3 hiderPos))
                {
                    continue;
                }

                int disguiseHash = hiderZdo.GetInt(PropHuntState.HashDisguiseHash, 0);
                PropSizeTier tier = PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry entry)
                    ? entry.Tier
                    : PropSizeTier.Medium;

                SessionEngine.RecordSurvivalTick(
                    p.PlayerId,
                    tier,
                    dt,
                    PropCatalog.GetTierSurvivalPointsMultiplier(tier));

                if (disguiseHash != 0 &&
                    hiderZdo.GetBool(PropHuntState.HashPosLocked, false) &&
                    ScratchSeekerPositions.Count > 0)
                {
                    for (int j = 0; j < ScratchSeekerPositions.Count; j++)
                    {
                        if ((hiderPos - ScratchSeekerPositions[j]).sqrMagnitude <= PlainSightRadiusSq)
                        {
                            SessionEngine.RecordPlainSightTick(p.PlayerId, dt);
                            break;
                        }
                    }
                }
            }
        }

        private static bool TryResolveParticipantFromSender(long senderPeerUid, bool isServerLocal, out MatchParticipant participant)
        {
            participant = null;
            if (ZNet.instance == null)
            {
                return false;
            }

            if (isServerLocal)
            {
                if (GUIManager.IsHeadless() || Player.m_localPlayer == null)
                {
                    return false;
                }

                Player local = Player.m_localPlayer;
                participant = SessionEngine.FindParticipant(local.GetPlayerID(), 0L, local.GetPlayerName());
                return participant != null && participant.PeerUid == 0L;
            }

            ZNetPeer peer = ZNet.instance.GetPeer(senderPeerUid);
            if (peer == null || !peer.IsReady())
            {
                return false;
            }

            long playerId = ResolvePeerPlayerId(peer);
            participant = SessionEngine.FindParticipant(playerId, senderPeerUid, peer.m_playerName);
            return participant != null && participant.PeerUid == senderPeerUid;
        }

        private static bool TryResolveParticipantAndPositionFromSender(
            long senderPeerUid,
            bool isServerLocal,
            out MatchParticipant participant,
            out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out participant))
            {
                return false;
            }

            return TryGetParticipantZdoAndPosition(participant, out _, out worldPos);
        }

        private static bool TryGetParticipantZdoAndPosition(MatchParticipant p, out ZDO zdo, out Vector3 worldPos)
        {
            zdo = null;
            worldPos = Vector3.zero;
            if (p == null || ZNet.instance == null)
            {
                return false;
            }

            if (p.PeerUid == 0L)
            {
                if (GUIManager.IsHeadless() || Player.m_localPlayer == null || Player.m_localPlayer.IsDead())
                {
                    return false;
                }

                Player local = Player.m_localPlayer;
                if (local.m_nview == null || !local.m_nview.IsValid())
                {
                    return false;
                }

                zdo = local.m_nview.GetZDO();
                if (zdo == null || !zdo.IsValid())
                {
                    return false;
                }

                worldPos = local.transform.position;
                return true;
            }

            ZNetPeer peer = ZNet.instance.GetPeer(p.PeerUid);
            if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone() || ZDOMan.instance == null)
            {
                return false;
            }

            zdo = ZDOMan.instance.GetZDO(peer.m_characterID);
            if (zdo == null || !zdo.IsValid())
            {
                return false;
            }

            worldPos = zdo.GetPosition();
            return true;
        }

        private static IEnumerator AutoChainNextRoundRoutine()
        {
            yield return new WaitForSeconds(AutoChainDelaySec);
            _autoChainRoutine = null;

            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                !PropHuntState.AutoChainRounds ||
                _explicitStopRequested ||
                PropHuntState.IsInMatch ||
                _isStartingMatch)
            {
                yield break;
            }

            StartMatch(null);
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
                if (effectiveMode.IsCompetitive() && incoming.Count == 1)
                {
                    effectiveMode = MatchMode.PracticeHider;
                    Jotunn.Logger.LogInfo("[MatchStateMachine] Solo player detected; auto-selecting PracticeHider mode.");
                }

                List<string> availableArenas = GetAvailableArenas();
                string selectedArena;
                if (string.IsNullOrWhiteSpace(requestedArena) &&
                    SessionEngine.HasActiveMapVote &&
                    SessionEngine.TotalVotesCast > 0)
                {
                    selectedArena = SessionEngine.ResolveWinningMapVote(
                        availableArenas,
                        ref _arenaRotationCursor,
                        SessionRng);
                }
                else
                {
                    SessionEngine.ClearMapVote();
                    selectedArena = MatchSessionEngine.SelectArenaName(
                        availableArenas,
                        requestedArena,
                        ref _arenaRotationCursor,
                        SessionRng);
                }

                _localMapVoteIndex = -1;
                BroadcastMapVoteState();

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

                SessionEngine.AssignRoles(
                    incoming,
                    effectiveMode,
                    SessionRng,
                    PropHuntConfig.EffectiveSeekerCountOverride);
                HiderAbilityController.ResetServerRoundCharges();
                ResetServerModeState();
                _roleCsvDirty = true;

                if (effectiveMode == MatchMode.PracticeSeeker)
                {
                    SkyArenaManager.SpawnPracticeDecoysServer(builtOrigin, builtDef, PracticeDecoyCount);
                }
                else if (effectiveMode == MatchMode.Doppelganger)
                {
                    SkyArenaManager.SpawnDoppelgangerMimicsServer(
                        builtOrigin,
                        builtDef,
                        PropHuntConfig.EffectiveDoppelgangerMimicCount);
                }

                PropHuntState.RoundNumber++;
                PropHuntState.CurrentMode = effectiveMode;
                PropHuntState.CurrentPhase = PropHuntPhase.PreHide;
                PropHuntState.PhaseRemainingSec = effectiveMode.IsPractice()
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
            ResetServerModeState();

            if (PropHuntState.CurrentMode == MatchMode.PropRoulette)
            {
                _rouletteMorphTimer = PropHuntConfig.EffectivePropRouletteIntervalSeconds;
                PropHuntState.PropRouletteNextMorphSec = _rouletteMorphTimer;
            }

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

            if (PropHuntState.CurrentMode.IsCompetitive())
            {
                _localMapVoteIndex = -1;
                SessionEngine.BeginMapVote(GetAvailableArenas(), PropHuntState.ActiveArenaName, SessionRng);
            }
            else
            {
                _localMapVoteIndex = -1;
                SessionEngine.ClearMapVote();
            }

            BroadcastMatchState();
            BroadcastScoreboard();
            BroadcastMapVoteState();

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
            MatchMode previousMode = PropHuntState.CurrentMode;
            bool shouldAutoChain = PropHuntState.AutoChainRounds &&
                                   previousMode.IsCompetitive() &&
                                   !_explicitStopRequested;

            Vector3 origin = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : SkyArenaManager.GetConfiguredArenaOrigin();

            SkyArenaManager.CleanupCurrentArena(origin);
            if (GUIManager.IsHeadless() && ZNet.instance != null)
            {
                ZNet.instance.SetReferencePosition(Vector3.zero);
            }

            TauntAudioManager.ResetTimers();
            HiderAbilityController.ResetServerRoundCharges();
            ResetServerModeState();
            SpectatorDeathPatches.ExitAllSpectators();
            SessionEngine.ClearCurrentParticipants();
            _roleCsvDirty = true;

            PropHuntState.ResetAllState();
            BroadcastMatchState();

            if (shouldAutoChain && ZNet.instance != null && ZNet.instance.IsServer())
            {
                if (_autoChainRoutine != null)
                {
                    ZNet.instance.StopCoroutine(_autoChainRoutine);
                }

                _autoChainRoutine = ZNet.instance.StartCoroutine(AutoChainNextRoundRoutine());
            }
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
            int prevUnfrozenHiders = SessionEngine.UnfrozenHidersAlive;
            MatchParticipant victimBefore = SessionEngine.FindParticipant(playerId, isServerLocal ? 0L : senderPeerUid, playerName);
            PlayerRole victimPrevRole = victimBefore != null ? victimBefore.Role : PlayerRole.None;
            string resolvedVictimName = victimBefore != null && !string.IsNullOrEmpty(victimBefore.PlayerName)
                ? victimBefore.PlayerName
                : (!string.IsNullOrEmpty(playerName) ? playerName : "Player");

            MatchMode activeMode = PropHuntState.CurrentMode;
            bool changed = SessionEngine.TryEliminateParticipant(
                senderPeerUid,
                isServerLocal,
                playerId,
                playerName,
                killerPlayerId,
                PropHuntConfig.EffectiveInfectedMode,
                PropHuntState.IsActiveHunt,
                activeMode);

            if (changed)
            {
                _roleCsvDirty = true;
                UpdateAliveCountsFromServerParticipants();

                if (SessionEngine.LastEliminationBonusSeconds > 0f && PropHuntState.IsActiveHunt)
                {
                    PropHuntState.PhaseRemainingSec = Mathf.Min(
                        PropHuntConfig.EffectiveActiveHuntSeconds,
                        PropHuntState.PhaseRemainingSec + SessionEngine.LastEliminationBonusSeconds);
                }

                if (victimPrevRole == PlayerRole.Hider)
                {
                    MatchParticipant killer = killerPlayerId != 0L ? SessionEngine.FindParticipant(killerPlayerId) : null;
                    string killerName = killer != null && !string.IsNullOrEmpty(killer.PlayerName) ? killer.PlayerName : null;
                    string propSuffix = !string.IsNullOrWhiteSpace(disguiseName) ? $" (disguised as {disguiseName})" : string.Empty;

                    if (activeMode == MatchMode.FreezeTag && PropHuntState.IsActiveHunt)
                    {
                        int unfrozenLeft = SessionEngine.UnfrozenHidersAlive;
                        string freezeMsg = killerName != null
                            ? $"{killerName} PETRIFIED {resolvedVictimName}{propSuffix}! ({unfrozenLeft} unfrozen left)"
                            : $"{resolvedVictimName}{propSuffix} was PETRIFIED! ({unfrozenLeft} unfrozen left)";
                        BroadcastKillFeed(freezeMsg, showCenterBanner: false);

                        if (prevUnfrozenHiders >= 2 && unfrozenLeft == 1)
                        {
                            BroadcastKillFeed("FINAL UNFROZEN HIDER!", showCenterBanner: true);
                        }
                    }
                    else if (activeMode == MatchMode.TagSwap && PropHuntState.IsActiveHunt)
                    {
                        string swapMsg = killerName != null
                            ? $"{killerName} tagged {resolvedVictimName}{propSuffix}! Roles SWAPPED!"
                            : $"{resolvedVictimName}{propSuffix} was tagged and swapped to Seeker!";
                        BroadcastKillFeed(swapMsg, showCenterBanner: false);

                        if (killer != null && killer.Role == PlayerRole.Hider && killer.Alive)
                        {
                            HiderAbilityController.ResetServerPlayerCharges(killer.PlayerId);
                            BroadcastModeEventTagSwapToHider(killer.PlayerId, PropHuntState.HiderSpawnPos);
                        }
                    }
                    else
                    {
                        int hidersLeft = PropHuntState.HidersAlive;
                        string bonusSuffix = SessionEngine.LastEliminationBonusSeconds > 0f
                            ? $" (+{SessionEngine.LastEliminationBonusSeconds:0}s)"
                            : string.Empty;
                        string killMsg = killerName != null
                            ? $"{killerName} smashed {resolvedVictimName}{propSuffix}! ({hidersLeft} Hider(s) left){bonusSuffix}"
                            : $"{resolvedVictimName}{propSuffix} was eliminated! ({hidersLeft} Hider(s) left){bonusSuffix}";
                        BroadcastKillFeed(killMsg, showCenterBanner: false);

                        if (activeMode.IsCompetitive() && prevHidersAlive >= 2 && hidersLeft == 1)
                        {
                            BroadcastKillFeed("FINAL HIDER REMAINING!", showCenterBanner: true);
                        }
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

        private static void TickFreezeTagRescuesServer(float dt)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            var currentProgressTargets = new HashSet<long>();

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant victim = participants[i];
                if (!victim.Alive || victim.Role != PlayerRole.Hider || !victim.IsFrozen)
                {
                    if (FreezeRescueTimersByVictimId.Remove(victim.PlayerId))
                    {
                        FreezeLastRescuerByVictimId.Remove(victim.PlayerId);
                    }
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(victim, out _, out Vector3 victimPos))
                {
                    continue;
                }

                MatchParticipant closestRescuer = null;
                float bestDistSq = FreezeRescueRadiusSq;

                for (int j = 0; j < participants.Count; j++)
                {
                    MatchParticipant candidate = participants[j];
                    if (candidate == victim || !candidate.Alive || candidate.Role != PlayerRole.Hider || candidate.IsFrozen)
                    {
                        continue;
                    }

                    if (!TryGetParticipantZdoAndPosition(candidate, out _, out Vector3 candPos))
                    {
                        continue;
                    }

                    float distSq = (candPos - victimPos).sqrMagnitude;
                    if (distSq <= bestDistSq)
                    {
                        bestDistSq = distSq;
                        closestRescuer = candidate;
                    }
                }

                if (closestRescuer != null)
                {
                    FreezeRescueTimersByVictimId.TryGetValue(victim.PlayerId, out float elapsed);
                    elapsed += dt;
                    FreezeRescueTimersByVictimId[victim.PlayerId] = elapsed;
                    FreezeLastRescuerByVictimId[victim.PlayerId] = closestRescuer.PlayerId;

                    float progress01 = Mathf.Clamp01(elapsed / FreezeRescueDurationSec);
                    if (elapsed >= FreezeRescueDurationSec)
                    {
                        FreezeRescueTimersByVictimId.Remove(victim.PlayerId);
                        FreezeLastRescuerByVictimId.Remove(victim.PlayerId);

                        if (SessionEngine.TryRescueFrozenHider(closestRescuer.PlayerId, victim.PlayerId))
                        {
                            SendModeEventFreezeRescueProgress(closestRescuer, 0f);
                            SendModeEventFreezeRescueProgress(victim, 0f);
                            BroadcastModeEventFreezeUnfreeze(victim.PlayerId, closestRescuer.PlayerName, victim.PlayerName);
                            BroadcastKillFeed($"RESCUED BY {closestRescuer.PlayerName}! {victim.PlayerName} is back in the hunt!", showCenterBanner: false);
                            BroadcastScoreboard();
                            BroadcastMatchState();
                        }
                    }
                    else
                    {
                        currentProgressTargets.Add(closestRescuer.PlayerId);
                        currentProgressTargets.Add(victim.PlayerId);
                        FreezeActiveProgressTargets.Add(closestRescuer.PlayerId);
                        FreezeActiveProgressTargets.Add(victim.PlayerId);
                        SendModeEventFreezeRescueProgress(closestRescuer, progress01);
                        SendModeEventFreezeRescueProgress(victim, progress01);
                    }
                }
                else
                {
                    FreezeRescueTimersByVictimId.Remove(victim.PlayerId);
                    FreezeLastRescuerByVictimId.Remove(victim.PlayerId);
                }
            }

            if (FreezeActiveProgressTargets.Count > 0)
            {
                ScratchProgressCleanupIds.Clear();
                foreach (long pid in FreezeActiveProgressTargets)
                {
                    if (!currentProgressTargets.Contains(pid))
                    {
                        ScratchProgressCleanupIds.Add(pid);
                    }
                }

                for (int i = 0; i < ScratchProgressCleanupIds.Count; i++)
                {
                    long pid = ScratchProgressCleanupIds[i];
                    FreezeActiveProgressTargets.Remove(pid);
                    MatchParticipant p = SessionEngine.FindParticipant(pid);
                    if (p != null)
                    {
                        SendModeEventFreezeRescueProgress(p, 0f);
                    }
                }

                ScratchProgressCleanupIds.Clear();
            }
        }

        private static void BroadcastModeEventRouletteMorph()
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventRouletteMorph);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void BroadcastModeEventDoppelgangerRecharge()
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventDoppelgangerRecharge);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void BroadcastModeEventTagSwapToHider(long newHiderPlayerId, Vector3 hiderSpawnPos)
        {
            if (_rpcModeEvent == null || newHiderPlayerId == 0L)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventTagSwapToHider);
            pkg.Write(newHiderPlayerId);
            pkg.Write(hiderSpawnPos);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void BroadcastModeEventFreezeUnfreeze(long rescuedPlayerId, string rescuerName, string victimName)
        {
            if (_rpcModeEvent == null || rescuedPlayerId == 0L)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventFreezeUnfreeze);
            pkg.Write(rescuedPlayerId);
            pkg.Write(rescuerName ?? "Teammate");
            pkg.Write(victimName ?? "Hider");
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void SendModeEventFreezeRescueProgress(MatchParticipant target, float progress01)
        {
            if (_rpcModeEvent == null || target == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventFreezeRescueProgress);
            pkg.Write(target.PlayerId);
            pkg.Write(Mathf.Clamp01(progress01));

            if (target.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(target.PeerUid, pkg);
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

        internal static void SyncServerConfigToAll()
        {
            if (_rpcConfigSync == null)
            {
                return;
            }

            var pkg = new ZPackage();
            PropHuntConfig.WriteSyncedConfig(pkg);
            BroadcastRpc(_rpcConfigSync, pkg, HandleConfigSyncClient);
            BroadcastArenaListToAll();
        }

        private static ZPackage BuildArenaListPackage(IReadOnlyList<string> arenas)
        {
            var pkg = new ZPackage();
            pkg.Write(AdminClientArenaListOpCode);
            int count = arenas != null ? arenas.Count : 0;
            pkg.Write(count);
            for (int i = 0; i < count; i++)
            {
                pkg.Write(arenas[i] ?? string.Empty);
            }

            return pkg;
        }

        private static void BroadcastArenaListToAll()
        {
            List<string> arenas = GetAvailableArenas();
            PropHuntState.ServerAvailableArenas = arenas.AsReadOnly();

            if (_rpcAdminCommand == null)
            {
                return;
            }

            ZPackage pkg = BuildArenaListPackage(arenas);
            BroadcastRpc(_rpcAdminCommand, pkg, HandleAdminCommandClient);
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
            pkg.Write(PropHuntState.AutoChainRounds);
            pkg.Write(PropHuntState.PropRouletteNextMorphSec);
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

        private static void SendLobbySyncToPeer(long peerUid)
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

            if (_rpcAdminCommand != null)
            {
                List<string> arenas = GetAvailableArenas();
                PropHuntState.ServerAvailableArenas = arenas.AsReadOnly();
                _rpcAdminCommand.SendPackage(peerUid, BuildArenaListPackage(arenas));
            }
        }

        private static void SendFullSyncToPeer(long peerUid)
        {
            if (peerUid == 0L)
            {
                return;
            }

            SendLobbySyncToPeer(peerUid);

            if (!PropHuntState.IsInMatch)
            {
                return;
            }

            if (_rpcMatchState != null)
            {
                _rpcMatchState.SendPackage(peerUid, BuildMatchStatePackage());
            }

            if (_rpcScoreboard != null)
            {
                _rpcScoreboard.SendPackage(peerUid, BuildScoreboardPackage());
            }

            if (_rpcMapVote != null && SessionEngine.HasActiveMapVote)
            {
                _rpcMapVote.SendPackage(peerUid, BuildMapVotePackage());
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

            if (!isServerLocal && ZNet.instance != null && peer != null)
            {
                if (peer.m_rpc != null)
                {
                    ZNet.instance.RemotePrint(peer.m_rpc, message);
                }

                if (_rpcAdminCommand != null && peer.m_uid != 0L)
                {
                    var replyPkg = new ZPackage();
                    replyPkg.Write(AdminClientReplyOpCode);
                    replyPkg.Write(message);
                    _rpcAdminCommand.SendPackage(peer.m_uid, replyPkg);
                }
            }
            else
            {
                Jotunn.Logger.LogInfo("[MatchStateMachine] " + message);
                if (!GUIManager.IsHeadless() && Player.m_localPlayer != null)
                {
                    Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, message, 0, null, false);
                }
            }
        }

        private static bool IsPeerAdmin(ZNetPeer peer, out string rawHostName)
        {
            rawHostName = peer?.m_socket?.GetHostName() ?? string.Empty;
            if (ZNet.instance == null || peer == null || string.IsNullOrEmpty(rawHostName))
            {
                return false;
            }

            if (CheckAdminId(rawHostName))
            {
                return true;
            }

            if (rawHostName.StartsWith("Steam_", StringComparison.OrdinalIgnoreCase))
            {
                string stripped = rawHostName.Substring("Steam_".Length);
                if (CheckAdminId(stripped))
                {
                    return true;
                }
            }
            else if (rawHostName.StartsWith("PlayFab_", StringComparison.OrdinalIgnoreCase))
            {
                string stripped = rawHostName.Substring("PlayFab_".Length);
                if (CheckAdminId(stripped))
                {
                    return true;
                }
            }
            else
            {
                if (CheckAdminId("Steam_" + rawHostName) || CheckAdminId("PlayFab_" + rawHostName))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool CheckAdminId(string id)
        {
            return !string.IsNullOrEmpty(id) &&
                   ZNet.instance != null &&
                   (ZNet.instance.IsAdmin(id) || ZNet.instance.ListContainsId(ZNet.instance.m_adminList, id));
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
                if (!IsPeerAdmin(peer, out string hostName))
                {
                    string peerName = peer?.m_playerName ?? "Unknown";
                    Jotunn.Logger.LogWarning(
                        $"[MatchStateMachine] Rejected unauthorized PH_AdminCommand from '{peerName}' (peer={senderPeerUid}, hostName='{hostName}'). " +
                        $"Add '{hostName}' to adminlist.txt to grant Prop Hunt admin permissions.");
                    SendCommandReply(
                        peer,
                        isServerLocal: false,
                        "[PropHunt] Admin permission required (your ID was logged on the server for adminlist.txt).");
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

                case "arenas":
                {
                    List<string> arenas = GetAvailableArenas();
                    PropHuntState.ServerAvailableArenas = arenas.AsReadOnly();
                    if (!isServerLocal && _rpcAdminCommand != null && peer != null && peer.m_uid != 0L)
                    {
                        _rpcAdminCommand.SendPackage(peer.m_uid, BuildArenaListPackage(arenas));
                    }

                    SendCommandReply(
                        peer,
                        isServerLocal,
                        "[PropHunt] Available arenas: " + (arenas.Count > 0 ? string.Join(", ", arenas) : "(none)"));
                    break;
                }

                case "mode":
                {
                    if (parts.Length < 2)
                    {
                        SendCommandReply(
                            peer,
                            isServerLocal,
                            $"[PropHunt] Current mode: {PropHuntConfig.EffectiveSelectedMatchMode.ToDisplayName()}. Usage: /ph mode <standard|infected|proproulette|doppelganger|tagswap|freezetag>");
                        break;
                    }

                    string modeArg = string.Join(" ", parts, 1, parts.Length - 1).Trim();
                    if (PropHuntConfig.TryApplyRuntimeSetting("mode", modeArg, out string modeFeedback))
                    {
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                    }

                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + modeFeedback);
                    break;
                }

                case "preset":
                {
                    if (parts.Length < 2)
                    {
                        SendCommandReply(
                            peer,
                            isServerLocal,
                            "[PropHunt] Usage: /ph preset <classic|partychaos|hardcore|nighthunt|tinyterror>");
                        break;
                    }

                    string presetArg = string.Join(" ", parts, 1, parts.Length - 1).Trim();
                    if (PropHuntConfig.TryApplyRulePreset(presetArg, out string presetFeedback))
                    {
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                    }

                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + presetFeedback);
                    break;
                }

                case "reload":
                {
                    if (PropHuntConfig.ReloadFromDisk(out string reloadFeedback))
                    {
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                        if (PropHuntState.IsInMatch)
                        {
                            BroadcastMatchState();
                        }
                    }

                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + reloadFeedback);
                    break;
                }

                case "set":
                {
                    if (parts.Length < 2)
                    {
                        SendCommandReply(
                            peer,
                            isServerLocal,
                            "[PropHunt] Usage: /ph set <mode|weather|seekers|tierfilter|maxswaps|hiderjump|hidersprint|loadoutmode|roulettesec|mimics|infected|huntsec|prehidesec|autotaunt|forceautotaunt|whiff|airwhiff|autochain> [value]");
                        break;
                    }

                    string key = parts[1].Trim().ToLowerInvariant();
                    string rawVal = parts.Length >= 3
                        ? string.Join(" ", parts, 2, parts.Length - 2).Trim()
                        : "toggle";

                    if (PropHuntConfig.TryApplyRuntimeSetting(key, rawVal, out string feedback))
                    {
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                        if (key == "autochain")
                        {
                            BroadcastMatchState();
                        }
                    }

                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + feedback);
                    break;
                }

                case "capture":
                {
                    bool saveOnly = false;
                    var remainingTokens = new List<string>(parts.Length);
                    for (int i = 1; i < parts.Length; i++)
                    {
                        if (string.Equals(parts[i], "--save-only", StringComparison.OrdinalIgnoreCase))
                        {
                            saveOnly = true;
                        }
                        else
                        {
                            remainingTokens.Add(parts[i]);
                        }
                    }

                    float radius = 0f;
                    int nameStartIdx = 0;
                    if (remainingTokens.Count > 0 &&
                        float.TryParse(remainingTokens[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRadius))
                    {
                        radius = parsedRadius;
                        nameStartIdx = 1;
                    }

                    string requestedName = remainingTokens.Count > nameStartIdx
                        ? string.Join("_", remainingTokens.GetRange(nameStartIdx, remainingTokens.Count - nameStartIdx))
                        : "CapturedBase";

                    Vector3 captureOrigin;
                    string creatorName;
                    if (isServerLocal)
                    {
                        if (GUIManager.IsHeadless() || Player.m_localPlayer == null)
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] Cannot capture from headless server console; run /ph capture from an admin client.");
                            break;
                        }

                        captureOrigin = Player.m_localPlayer.transform.position;
                        creatorName = Player.m_localPlayer.GetPlayerName() ?? "Host";
                    }
                    else
                    {
                        if (peer == null || peer.m_characterID.IsNone() || ZDOMan.instance == null)
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] Could not resolve your character position for base capture.");
                            break;
                        }

                        ZDO charZdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                        if (charZdo == null || !charZdo.IsValid())
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] Could not resolve a valid character ZDO for base capture.");
                            break;
                        }

                        captureOrigin = charZdo.GetPosition();
                        creatorName = peer.m_playerName ?? "Admin";
                    }

                    bool captured = ArenaCaptureService.TryCaptureNearbyBase(
                        captureOrigin,
                        radius,
                        requestedName,
                        creatorName,
                        out string savedArenaName,
                        out _,
                        out _,
                        out string statusMessage);

                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + statusMessage);

                    if (captured)
                    {
                        BroadcastArenaListToAll();
                    }

                    if (captured && !saveOnly && !PropHuntState.IsInMatch && !_isStartingMatch)
                    {
                        if (StartMatch(savedArenaName))
                        {
                            SendCommandReply(peer, isServerLocal, $"[PropHunt] Launching captured arena '{savedArenaName}'...");
                        }
                    }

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
                else if (opCode == ClientHiderDecoyHitOpCode)
                {
                    ZDOID zdoId = pkg.ReadZDOID();
                    Vector3 hitPos = pkg.ReadVector3();
                    HandleHiderCloneDecoyHitServer(sender, isServerLocal: false, zdoId, hitPos);
                }
                else if (opCode == ClientWhiffOpCode)
                {
                    HandleWhiffServer(sender, isServerLocal: false);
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
            HandleAdminCommandClient(pkg);
            yield break;
        }

        private static void HandleAdminCommandClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            int opCode = pkg.ReadInt();
            if (opCode == AdminClientReplyOpCode)
            {
                string message = pkg.ReadString() ?? string.Empty;
                if (string.IsNullOrEmpty(message))
                {
                    return;
                }

                Jotunn.Logger.LogInfo(message);
                Player local = Player.m_localPlayer;
                if (local != null)
                {
                    local.Message(MessageHud.MessageType.TopLeft, message, 0, null, false);
                }

                if (Chat.instance != null)
                {
                    Chat.instance.AddString("[PropHunt]", message, Talker.Type.Normal);
                }
            }
            else if (opCode == AdminClientArenaListOpCode)
            {
                int count = pkg.ReadInt();
                var arenas = new List<string>(Mathf.Max(0, count));
                for (int i = 0; i < count; i++)
                {
                    string name = pkg.ReadString();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        arenas.Add(name.Trim());
                    }
                }

                PropHuntState.ServerAvailableArenas = arenas.AsReadOnly();
                if (!string.IsNullOrEmpty(PropHuntState.LobbySelectedArena))
                {
                    bool stillExists = false;
                    for (int i = 0; i < arenas.Count; i++)
                    {
                        if (string.Equals(arenas[i], PropHuntState.LobbySelectedArena, StringComparison.OrdinalIgnoreCase))
                        {
                            stillExists = true;
                            break;
                        }
                    }

                    if (!stillExists)
                    {
                        PropHuntState.LobbySelectedArena = string.Empty;
                    }
                }
            }
        }

        private static IEnumerator OnModeEventServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnModeEventClient(long sender, ZPackage pkg)
        {
            HandleModeEventClient(pkg);
            yield break;
        }

        private static void HandleModeEventClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            int opCode = pkg.ReadInt();
            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            switch (opCode)
            {
                case ModeEventRouletteMorph:
                {
                    if (PropHuntState.IsActiveHunt &&
                        PropHuntState.GetRole(local) == PlayerRole.Hider &&
                        PropHuntState.IsAlive(local) &&
                        !PropHuntState.IsPlayerPetrified(local))
                    {
                        PropSampler.TryApplyRandomRouletteDisguise(local);
                    }
                    break;
                }

                case ModeEventDoppelgangerRecharge:
                {
                    if (PropHuntState.IsActiveHunt &&
                        PropHuntState.GetRole(local) == PlayerRole.Hider &&
                        PropHuntState.IsAlive(local) &&
                        !PropHuntState.IsPlayerPetrified(local))
                    {
                        PropHuntState.LocalDecoyCharges = Mathf.Min(MaxDecoyChargeCap, PropHuntState.LocalDecoyCharges + 1);
                        local.Message(
                            MessageHud.MessageType.TopLeft,
                            $"Doppelganger Recharge! (+1 Decoy — {PropHuntState.LocalDecoyCharges} ready)",
                            0,
                            null,
                            false);
                    }
                    break;
                }

                case ModeEventTagSwapToHider:
                {
                    long newHiderId = pkg.ReadLong();
                    Vector3 hiderSpawn = pkg.ReadVector3();
                    if (local.GetPlayerID() != newHiderId || !PropHuntState.IsActiveHunt)
                    {
                        return;
                    }

                    SpectatorDeathPatches.ExitSpectatorMode(local, cancelInfected: true);
                    SeekerLoadoutService.StripTemporaryKitItems(local);
                    ForcedPvpPatches.ResetFrostSlow();

                    PropHuntState.SetRole(local, PlayerRole.Hider);
                    PropHuntState.SetAlive(local, true);
                    PropHuntState.SetPlayerPetrified(local, false);
                    PropHuntState.SetDisguiseHash(local, 0);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.SetHoverText(local, string.Empty);

                    HiderAbilityController.ResetLocalRoundCharges();
                    PropSampler.ResetCooldown();
                    TauntAudioManager.ResetTimers();

                    float hiderHp = PropHuntConfig.EffectiveMediumPropHp;
                    local.SetMaxHealth(hiderHp);
                    local.SetHealth(hiderHp);
                    local.AddStamina(PropHuntConfig.EffectiveHiderBaseStamina);

                    Vector3 targetPos = hiderSpawn.sqrMagnitude > 1f
                        ? hiderSpawn
                        : (PropHuntState.ArenaOrigin + Vector3.up * 2f);
                    CharacterSnapshotService.WarpPlayerImmediate(local, targetPos, local.transform.rotation);
                    PropSampler.TryApplyFallbackDisguise(local);
                    ForcedPvpPatches.EnsureLocalPvp(true);
                    PropHuntHud.ShowCenterNotification("TAG SWAP! You are now a HIDER — run and hide!");
                    break;
                }

                case ModeEventFreezeUnfreeze:
                {
                    long rescuedPlayerId = pkg.ReadLong();
                    string rescuerName = pkg.ReadString() ?? "Teammate";
                    string victimName = pkg.ReadString() ?? "Hider";
                    _ = victimName;

                    if (local.GetPlayerID() != rescuedPlayerId)
                    {
                        return;
                    }

                    PropHuntState.SetPlayerPetrified(local, false);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.FreezeRescueProgress01 = 0f;
                    PropOrbitCameraPatches.ApplyBodyLockConstraints(local, false);

                    float restoredHp = Mathf.Max(local.GetHealth(), local.GetMaxHealth() * 0.5f);
                    local.SetHealth(Mathf.Min(local.GetMaxHealth(), restoredHp));
                    PropHuntState.SmokeSpeedBurstUntil = Mathf.Max(
                        PropHuntState.SmokeSpeedBurstUntil,
                        Time.unscaledTime + FreezeRescueSpeedBurstSec);

                    HiderAbilityController.PlaySmokePuffAt(local.transform.position);
                    PropHuntHud.ShowCenterNotification($"RESCUED BY {rescuerName}!");
                    break;
                }

                case ModeEventFreezeRescueProgress:
                {
                    long targetPlayerId = pkg.ReadLong();
                    float progress01 = pkg.ReadSingle();
                    if (local.GetPlayerID() == targetPlayerId)
                    {
                        PropHuntState.FreezeRescueProgress01 = Mathf.Clamp01(progress01);
                    }
                    break;
                }
            }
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

        private static IEnumerator OnClutchAbilityServer(long sender, ZPackage pkg)
        {
            if (ZNet.instance != null && ZNet.instance.IsServer() && pkg != null && pkg.Size() > 0)
            {
                ClutchAbilityType abilityType = (ClutchAbilityType)pkg.ReadInt();
                int prefabHash = pkg.ReadInt();
                Vector3 worldPos = pkg.ReadVector3();
                float lockedYaw = pkg.ReadSingle();
                float scaleHint = pkg.ReadSingle();
                HandleClutchAbilityServer(sender, isServerLocal: false, abilityType, prefabHash, worldPos, lockedYaw, scaleHint);
            }

            yield break;
        }

        private static IEnumerator OnClutchAbilityClient(long sender, ZPackage pkg)
        {
            HandleClutchAbilityClient(pkg);
            yield break;
        }

        private static IEnumerator OnMapVoteServer(long sender, ZPackage pkg)
        {
            if (ZNet.instance != null && ZNet.instance.IsServer() && pkg != null && pkg.Size() > 0)
            {
                int optionIndex = pkg.ReadInt();
                HandleMapVoteServer(sender, isServerLocal: false, optionIndex);
            }

            yield break;
        }

        private static IEnumerator OnMapVoteClient(long sender, ZPackage pkg)
        {
            HandleMapVoteClient(pkg);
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
            if (pkg.GetPos() < pkg.Size())
            {
                PropHuntState.AutoChainRounds = pkg.ReadBool();
            }
            if (pkg.GetPos() < pkg.Size())
            {
                PropHuntState.PropRouletteNextMorphSec = pkg.ReadSingle();
            }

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
                    HiderAbilityController.ResetLocalRoundCharges();

                    PropHuntState.SetRole(local, localAssignedRole);
                    PropHuntState.SetAlive(local, localAlive);
                    PropHuntState.SetDisguiseHash(local, 0);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.SetPlayerPetrified(local, false);
                    PropHuntState.SetHoverText(local, string.Empty);
                    PropHuntState.LocalDisguiseSwapsUsed = 0;
                    PropHuntState.FreezeRescueProgress01 = 0f;

                    ForcedPvpPatches.ResetFrostSlow();
                    ForcedPvpPatches.EnsureLocalPvp(false);

                    if (localAssignedRole == PlayerRole.Seeker)
                    {
                        float hp = PropHuntConfig.EffectiveSeekerBaseHp;
                        local.SetMaxHealth(hp);
                        local.SetHealth(hp);
                        local.m_stamina = local.GetMaxStamina();
                        SeekerLoadoutService.ApplySeekerLoadout(local);
                        string msg = nextMode == MatchMode.PracticeSeeker
                            ? "SEEKER PRACTICE! Get ready to hunt hidden decoy props!"
                            : "You are a SEEKER! Press [1-4] to pick a kit while blindfolded.";
                        PropHuntHud.ShowCenterNotification(msg);
                    }
                    else if (localAssignedRole == PlayerRole.Hider)
                    {
                        SeekerLoadoutService.StripTemporaryKitItems(local);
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
                        SeekerLoadoutService.StripTemporaryKitItems(local);
                        local.m_stamina = local.GetMaxStamina();
                    }

                    StealthLeakPatches.PurgeHiderEnemyHuds();
                }
                else if (nextPhase == PropHuntPhase.ActiveHunt && previousPhase != PropHuntPhase.ActiveHunt)
                {
                    ForcedPvpPatches.EnsureLocalPvp(nextMode.IsCompetitive());
                    StealthLeakPatches.PurgeHiderEnemyHuds();

                    PlayerRole currentRole = PropHuntState.GetRole(local);
                    if (currentRole == PlayerRole.Seeker)
                    {
                        ForcedPvpPatches.EnsureSeekerMeleeReady(local);
                        string msg = nextMode == MatchMode.PracticeSeeker
                            ? "PRACTICE HUNT STARTED! Smash all hidden decoy props — listen for taunts!"
                            : nextMode == MatchMode.TagSwap
                                ? "TAG SWAP STARTED! Tag a Hider to swap roles before 0:00!"
                                : nextMode == MatchMode.FreezeTag
                                    ? "FREEZE TAG STARTED! Petrify all Hiders before teammates rescue them!"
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
                            : nextMode == MatchMode.PropRoulette
                                ? "PROP ROULETTE! Auto-morphing every interval — adapt fast!"
                                : nextMode == MatchMode.Doppelganger
                                    ? "DOPPELGANGER! Blend in with mimics — decoys recharge every 25s!"
                                    : nextMode == MatchMode.FreezeTag
                                        ? "FREEZE TAG! Stand near petrified teammates for 2s to rescue them!"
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
                _localMapVoteIndex = -1;
                SkyArenaManager.ResetDaylightOverride();
                HiderAbilityController.ResetAll();
                PropHuntMenuPanel.ResetState();
                PropWhitelist.Initialize();
                PropHuntState.ResetAllState();
            }
        }

        private static void PerformClientMatchCleanup(Player local)
        {
            _lastHandledClientPhase = PropHuntPhase.Lobby;
            _lastParsedRoleCsv = null;
            _lastParsedLocalId = 0L;
            _localMapVoteIndex = -1;

            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();
            SpectatorDeathPatches.ExitAllSpectators();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            HoverSpoofPatches.ClearAllSpoofProxies();
            TauntAudioManager.ResetTimers();
            HiderAbilityController.ResetAll();
            PropSampler.ResetCooldown();
            SkyArenaManager.ResetDaylightOverride();
            SeekerLoadoutService.StripTemporaryKitItems(local);
            ForcedPvpPatches.ResetFrostSlow();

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
            PropHuntMenuPanel.ResetState();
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
                PropHuntState.SetPlayerPetrified(local, false);
            }

            PropHuntState.FreezeRescueProgress01 = 0f;
            PropHuntState.PropRouletteNextMorphSec = 0f;
            ForcedPvpPatches.ResetFrostSlow();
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
                case MatchMode.Infected:
                case MatchMode.PropRoulette:
                case MatchMode.Doppelganger:
                case MatchMode.TagSwap:
                case MatchMode.FreezeTag:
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
                if (__instance == null || !__instance.IsServer() || rpc == null)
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
