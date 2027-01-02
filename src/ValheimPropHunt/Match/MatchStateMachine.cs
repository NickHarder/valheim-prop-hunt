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
        private const float FreezeRescueDurationSec = 2.0f;
        private const float FreezeRescueSpeedBurstSec = 1.5f;
        private const float AutoChainDelaySec = 1.5f;
        private const float ClutchAbilityMaxDistanceSq = 10f * 10f;
        private const float PlainSightRadiusSq = 14f * 14f;
        private const float MaxDecoyHitDistanceSq = 6.5f * 6.5f;
        private const float MaxHiderBotHitDistanceSq = 6.5f * 6.5f;
        private const float MaxUtilityHiderBotHitDistanceSq = 45.0f * 45.0f;
        private const float MaxPossessPropDistanceSq = 9.0f * 9.0f;
        private const float SeekerEchoWarningRadiusSq = 12.0f * 12.0f;
        private const float BotSyncIntervalSec = 0.1f;
        private const float HiderBotSyncIntervalSec = 1f / 12f;
        private const float StormSyncIntervalSec = 0.5f;
        private const float StormDamageIntervalSec = 1.0f;
        private const float HitHiderBotPeerCooldownSec = 0.30f;
        private const float MapVotePeerCooldownSec = 0.25f;
        private const float AdminCommandPeerCooldownSec = 0.50f;
        private const float RavenVisitDurationSec = 6.0f;
        private const float HuginBaitCooldownSec = 20.0f;
        private const float MuninSurvivalScoreBonus = 40f;
        private const float PortalTriggerRadiusSq = 1.6f * 1.6f;
        private const float PortalServerValidateRadiusSq = 4.5f * 4.5f;
        private const float PortalCooldownSeconds = 12.0f;
        private const float FermenterTriggerRadiusSq = 2.0f * 2.0f;
        private const float FermenterServerValidateRadiusSq = 4.5f * 4.5f;
        private const float MeadCooldownSeconds = 25.0f;
        private const float MeadBuffDurationSeconds = 8.0f;
        private const int SpawnJitterWallLayerMask = (1 << 0) | (1 << 10) | (1 << 11) | (1 << 15) | (1 << 20);
        private const int PracticeDecoyCount = 6;
        private const int MaxDecoyChargeCap = 5;
        private const int MaxSmokeChargeCap = 5;
        private const int ClientEliminatedOpCode = 1;
        private const int ClientDecoyHitOpCode = 2;
        private const int ClientHiderDecoyHitOpCode = 3;
        private const int ClientWhiffOpCode = 4;
        private const int ClientJoinSpectatorOpCode = 5;
        private const int ClientPossessPropOpCode = 6;
        private const int ClientEchoPulseOpCode = 7;
        private const int ClientHitHiderBotOpCode = 8;
        private const int ClientAnkleBiterOpCode = 9;
        private const int ClientHuginBaitOpCode = 10;
        private const int ClientForsakenSurgeOpCode = 11;
        private const int ClientPortalWarpOpCode = 12;
        private const int ClientMeadSipOpCode = 13;
        private const int ClientGuessWhoBodySwapOpCode = 14;
        private const int ClientGuessWhoTaskCompleteOpCode = 15;
        private const int ClientGuessWhoNpcHitOpCode = 16;
        private const int ClientMirageSwapOpCode = 17;
        private const int ClientWardBellRingOpCode = 18;
        private const int AdminClientReplyOpCode = 1;
        private const int AdminClientArenaListOpCode = 2;
        private const int ModeEventRouletteMorph = 1;
        private const int ModeEventDoppelgangerRecharge = 2;
        private const int ModeEventTagSwapToHider = 3;
        private const int ModeEventFreezeUnfreeze = 4;
        private const int ModeEventFreezeRescueProgress = 5;
        private const int ModeEventBotHit = 6;
        private const int ModeEventBotSync = 7;
        private const int ModeEventDecoyBoobyTrap = 8;
        private const int ModeEventEchoWarning = 9;
        private const int ModeEventHiderBotSync = 10;
        private const int ModeEventStormSync = 11;
        private const int ModeEventAnkleBiterTrip = 12;
        private const int ModeEventRavenSync = 13;
        private const int ModeEventArenaGadgetsSync = 14;
        private const int ModeEventPortalWarp = 15;
        private const int ModeEventForsakenSurgeGranted = 16;
        private const int ModeEventMuninSurvivalReward = 17;
        private const int ModeEventForsakenChargeBonus = 18;
        private const int ModeEventMeadSip = 19;
        private const int ModeEventGuessWhoNpcSync = 20;
        private const int ModeEventGuessWhoHiderTasks = 21;
        private const int ModeEventGuessWhoBodySwapGrant = 22;
        private const int ModeEventGuessWhoTaskReward = 23;
        private const int ModeEventGuessWhoHiderVariants = 24;
        private const int ModeEventWardBellRing = 25;
        private const int ModeEventMirageSwap = 26;
        private const int ModeEventDecoyState = 27;
        private const byte DecoyStateReasonSync = 0;
        private const byte DecoyStateReasonDestroyed = 1;
        private const byte DecoyStateReasonNoDecoyForMirage = 2;
        private const float MirageSwapMaxRangeMeters = 35f;
        private const float WardBellInteractMaxRangeSq = 6.5f * 6.5f;

        private sealed class MuninCampState
        {
            public Vector3 AnchorPos;
            public float StationarySeconds;
            public float MuninSurviveUntil;
            public float HealthAtMuninSpawn;
            public bool HasAnchor;
        }

        private static readonly int HashPlayerId = "playerID".GetStableHashCode();
        private static readonly int HashArenaTag = "ph_arenaTag".GetStableHashCode();
        private static readonly MatchSessionEngine SessionEngine = new MatchSessionEngine();
        private static readonly System.Random SessionRng = new System.Random();
        private static readonly List<Vector3> ScratchSeekerPositions = new List<Vector3>(8);
        private static readonly List<Vector3> ScratchClientSeekerPositions = new List<Vector3>(16);
        private static readonly HashSet<long> ScratchFreezeRescuePeers = new HashSet<long>();
        private static readonly Collider[] ScratchSpawnOverlapColliders = new Collider[8];
        private static readonly ZPackage _scratchBotSyncPkg = new ZPackage();
        private static readonly ZPackage _scratchHiderBotSyncPkg = new ZPackage();
        private static readonly ZPackage _scratchStormSyncPkg = new ZPackage();
        private static readonly ZPackage _scratchGuessWhoSyncPkg = new ZPackage();
        private static readonly Dictionary<long, int> DoppelgangerBonusDecoysUsedByPlayer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> DoppelgangerLastBonusDecoyTimeByPlayer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> FreezeRescueTimersByVictimId = new Dictionary<long, float>();
        private static readonly Dictionary<long, long> FreezeLastRescuerByVictimId = new Dictionary<long, long>();
        private static readonly HashSet<long> FreezeActiveProgressTargets = new HashSet<long>();
        private static readonly List<long> ScratchProgressCleanupIds = new List<long>(8);
        private static readonly Dictionary<long, float> LastEchoPulseTimeBySeekerId = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> LastAnkleBiterTimeByHiderId = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> LastHitHiderBotTimeByPeer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> LastMapVoteTimeByPeer = new Dictionary<long, float>();
        private static readonly Dictionary<long, int> LastMapVoteOptionByPeer = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> LastAdminCommandTimeByPeer = new Dictionary<long, float>();
        private static readonly Dictionary<long, MuninCampState> ServerMuninStateByPlayerId = new Dictionary<long, MuninCampState>();
        private static readonly Dictionary<long, float> ServerLastHuginBaitTimeByPlayerId = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastForsakenSurgeTimeByPlayerId = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastPortalWarpTimeByPeer = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ServerLastMeadSipTimeByPeer = new Dictionary<long, float>();
        private static readonly Dictionary<long, bool> ServerNextMeadLightfootByPlayerId = new Dictionary<long, bool>();
        private static readonly Dictionary<long, int> ServerBonusSmokeChargesByPlayerId = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> ServerLastMirageSwapTimeByPlayerId = new Dictionary<long, float>();
        private static readonly Dictionary<long, byte> ScratchGuessWhoVariantMap = new Dictionary<long, byte>(16);
        private static readonly List<Vector3> ScratchWardBellShiverPositions = new List<Vector3>(16);
        private static readonly List<Vector3> ActiveFermenterPositions = new List<Vector3>(4);
        private static float _serverWardBellReadyTime;
        private static bool _partyHubLegActive;
        private static int _partyHubLegTargetRounds = 1;
        private static int _partyHubLegCompletedRounds;
        private static string _partyHubLegArenaOverride = string.Empty;
        private static MatchMode _partyHubLegMode = MatchMode.Standard;

        public static bool IsPartyHubLegOrStartActive => _partyHubLegActive || _isStartingMatch || _autoChainRoutine != null;

        private static CustomRPC _rpcMatchState;
        private static CustomRPC _rpcRoundEnd;
        private static CustomRPC _rpcTriggerTaunt;
        private static CustomRPC _rpcArenaWarp;
        private static CustomRPC _rpcScoreboard;
        private static CustomRPC _rpcConfigSync;
        private static CustomRPC _rpcBalanceSync;
        private static CustomRPC _rpcAdminCommand;
        private static CustomRPC _rpcKillFeed;
        private static CustomRPC _rpcClutchAbility;
        private static CustomRPC _rpcMapVote;
        private static CustomRPC _rpcModeEvent;

        private static bool _rpcsInitialized;
        private static bool _isStartingMatch;
        private static bool _explicitStopRequested;
        private static bool _soloBotMatchActive;
        private static bool _notifiedLateJoinThisRound;
        private static float _winPollTimer;
        private static float _stateSyncTimer;
        private static float _decoyTauntTimer;
        private static float _rouletteMorphTimer;
        private static float _doppelgangerMimicTauntTimer;
        private static float _doppelgangerRechargeTimer;
        private static float _botSyncTimer;
        private static float _hiderBotSyncTimer;
        private static float _stormSyncTimer;
        private static float _stormDamageTimer;
        private static bool _stormWasActiveThisRound;
        private static float _clientStormRadiusSmoothed;
        private static bool _hasClientStormRadius;
        private static bool _wisplightVisualActive;
        private static bool _arenaGadgetsActive;
        private static Vector3 _portalAPos;
        private static Vector3 _portalBPos;
        private static float _localMeadCooldownRemaining;
        private static float _lastLocalForsakenRequestTime = -10f;
        private static float _lastClientHiderHitChargeTime = -10f;
        private static float _activeArenaBotRadius = 24f;
        private static float _practiceHuntElapsedSec;
        private static int _practiceWhiffs;
        private static int _doppelgangerBonusDecoysGranted;
        private static int _arenaRotationCursor;
        private static int _localMapVoteIndex = -1;
        private static Coroutine _startRoutine;
        private static Coroutine _autoChainRoutine;
        private static Coroutine _tagSwapDisguiseRoutine;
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
            _rpcBalanceSync = NetworkManager.Instance.AddRPC("PH_BalanceSync", OnBalanceSyncServer, OnBalanceSyncClient);
            _rpcAdminCommand = NetworkManager.Instance.AddRPC("PH_AdminCommand", OnAdminCommandServer, OnAdminCommandClient);
            _rpcKillFeed = NetworkManager.Instance.AddRPC("PH_KillFeed", OnKillFeedServer, OnKillFeedClient);
            _rpcClutchAbility = NetworkManager.Instance.AddRPC("PH_ClutchAbility", OnClutchAbilityServer, OnClutchAbilityClient);
            _rpcMapVote = NetworkManager.Instance.AddRPC("PH_MapVote", OnMapVoteServer, OnMapVoteClient);
            _rpcModeEvent = NetworkManager.Instance.AddRPC("PH_ModeEvent", OnModeEventServer, OnModeEventClient);

            SwingWrongHitDebouncer.OnDecoyPropHit += HandleLocalDecoyHit;
            SwingWrongHitDebouncer.OnHiderCloneDecoyHit += HandleLocalHiderCloneDecoyHit;
            SwingWrongHitDebouncer.OnLocalWhiffPenaltyApplied += HandleLocalWhiffPenaltyApplied;
            HiderAbilityController.OnLocalClutchAbilityRequested += HandleLocalClutchAbilityRequested;
            HiderAbilityController.OnLocalAnkleBiterTackle += HandleLocalAnkleBiterTackle;
            HiderAbilityController.OnLocalRequestHuginBait += HandleLocalRequestHuginBait;
            HiderAbilityController.OnLocalRequestForsakenSurge += HandleLocalRequestForsakenSurge;
            HiderAbilityController.OnLocalRequestMirageSwap += HandleLocalRequestMirageSwap;
            SkyArenaManager.OnLocalRingWardBell += HandleLocalRingWardBell;
            TauntAudioManager.OnServerTauntAccepted += HandleServerTauntAccepted;
            TauntAudioManager.ValidateAuthoritativeTauntSender = HandleValidateAuthoritativeTauntSender;
            TauntAudioManager.OnServerTauntBroadcast += PropHuntBotController.NotifyBotOfTaunt;
            PropSampler.OnLocalPossessPropRequested += HandleLocalPossessPropRequested;
            ForcedPvpPatches.OnLocalSeekerEchoPulse += HandleLocalSeekerEchoPulse;
            ForcedPvpPatches.TryDamageAiHiderBotAt = HandleLocalTryDamageAiHiderBotAt;
            ForcedPvpPatches.GetAiHiderBotPositionsProvider = PropHuntBotController.GetAliveHiderBotPositions;
            PropHuntMenuPanel.OnLocalMapVoteSelected += SendMapVoteSelection;
            PropHuntMenuPanel.OnLocalHostCommandRequested += RequestAdminCommand;
            PropHuntMenuPanel.OnLocalLoadoutSelected += HandleLocalLoadoutSelected;
            PropHuntMenuPanel.OnLocalUtilitySelected += HandleLocalUtilitySelected;

            PropHuntBotController.OnPopulateBotTargets = PopulateBotTargetsServer;
            PropHuntBotController.OnPopulateFrozenHumanHiderPositions = PopulateFrozenHumanHiderPositionsServer;
            PropHuntBotController.OnBotMeleeHitHider = HandleBotMeleeHitHiderServer;
            PropHuntBotController.OnBotMeleeHitHiderBot = HandleBotMeleeHitHiderBotServer;
            PropHuntBotController.OnBotMeleeHitGuessWhoNpc = HandleBotMeleeHitGuessWhoNpcServer;
            PropHuntBotController.OnBotMeleeHitDecoy = HandleBotMeleeHitDecoyServer;
            PropHuntBotController.OnHiderBotTaunt = HandleHiderBotTauntServer;
            PropHuntBotController.OnHiderBotSmokePuff = BroadcastSmokePuffVfxServer;
            PropHuntBotController.OnHiderBotAnkleBiterTackle = HandleHiderBotAnkleBiterTackleServer;
            PropHuntBotController.OnBotPortalWarp = HandleBotPortalWarpServer;
            PropHuntBotController.OnHiderBotThawed = HandleHiderBotThawedServer;
            PropHuntBotController.OnClientUtilityHitHiderBot = HandleLocalUtilityHitHiderBot;

            GuessWhoNpcController.PopulateServerSeekerPositions = CollectSeekerPositionsServer;
            GuessWhoNpcController.OnLocalRequestGuessWhoSwap += HandleLocalRequestGuessWhoSwap;
            GuessWhoNpcController.OnLocalRequestGuessWhoTask += HandleLocalRequestGuessWhoTask;
            GuessWhoNpcController.OnLocalHitGuessWhoNpc += HandleLocalHitGuessWhoNpc;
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
            _botSyncTimer = 0f;
            _hiderBotSyncTimer = 0f;
            _stormSyncTimer = 0f;
            _stormDamageTimer = 0f;
            _stormWasActiveThisRound = false;
            _practiceHuntElapsedSec = 0f;
            _practiceWhiffs = 0;
            _doppelgangerBonusDecoysGranted = 0;
            DoppelgangerBonusDecoysUsedByPlayer.Clear();
            DoppelgangerLastBonusDecoyTimeByPlayer.Clear();
            FreezeRescueTimersByVictimId.Clear();
            FreezeLastRescuerByVictimId.Clear();
            FreezeActiveProgressTargets.Clear();
            LastEchoPulseTimeBySeekerId.Clear();
            LastAnkleBiterTimeByHiderId.Clear();
            LastHitHiderBotTimeByPeer.Clear();
            LastMapVoteTimeByPeer.Clear();
            LastMapVoteOptionByPeer.Clear();
            ServerMuninStateByPlayerId.Clear();
            ServerLastHuginBaitTimeByPlayerId.Clear();
            ServerLastForsakenSurgeTimeByPlayerId.Clear();
            ServerLastPortalWarpTimeByPeer.Clear();
            ServerLastMeadSipTimeByPeer.Clear();
            ServerNextMeadLightfootByPlayerId.Clear();
            ServerBonusSmokeChargesByPlayerId.Clear();
            ServerLastMirageSwapTimeByPlayerId.Clear();
            _serverWardBellReadyTime = 0f;
            PropHuntBotController.ResetPracticeArcadeTimers();
            PropHuntState.PropRouletteNextMorphSec = 0f;
            PropHuntState.FreezeRescueProgress01 = 0f;
            PropHuntState.IsStormRingActive = false;
            PropHuntState.StormRingRadius = 0f;
            _clientStormRadiusSmoothed = 0f;
            _hasClientStormRadius = false;
            ResetLocalTwistTimers();
        }

        private static void ResetLocalTwistTimers()
        {
            PropHuntState.LocalForsakenCharge = 0f;
            PropHuntState.LocalForsakenActiveRemaining = 0f;
            PropHuntState.LocalMeadBuffRemaining = 0f;
            PropHuntState.LocalMeadBuffLabel = string.Empty;
            PropHuntState.LocalMeadIsLightfoot = false;
            PropHuntState.LocalPortalCooldownRemaining = 0f;
            PropHuntState.LocalMirageSwapCooldownRemaining = 0f;
            PropHuntState.LocalWardBellCooldownRemaining = 0f;
            PropHuntState.LocalBeehiveDistractionRemaining = 0f;
            _localMeadCooldownRemaining = 0f;
            _lastLocalForsakenRequestTime = -10f;
            _lastClientHiderHitChargeTime = -10f;
        }

        private static void CancelTagSwapDisguiseRoutine()
        {
            if (_tagSwapDisguiseRoutine != null && Plugin.Instance != null)
            {
                Plugin.Instance.StopCoroutine(_tagSwapDisguiseRoutine);
            }

            _tagSwapDisguiseRoutine = null;
        }

        public static void ResetClientSessionState()
        {
            CancelTagSwapDisguiseRoutine();
            _lastHandledClientPhase = PropHuntPhase.Lobby;
            _lastParsedRoleCsv = null;
            _lastParsedLocalId = 0L;
            _cachedLocalAssignedRole = PlayerRole.None;
            _cachedLocalAlive = true;
            _cachedRoleCsv = string.Empty;
            _roleCsvDirty = true;
            _localMapVoteIndex = -1;
            _explicitStopRequested = false;
            _soloBotMatchActive = false;
            _notifiedLateJoinThisRound = false;
            _partyHubLegActive = false;
            _partyHubLegTargetRounds = 1;
            _partyHubLegCompletedRounds = 0;
            _partyHubLegArenaOverride = string.Empty;
            _partyHubLegMode = MatchMode.Standard;
            _isStartingMatch = false;
            CharacterSnapshotService.ClearInMemorySessionOnDisconnect();
            PropHuntState.IsLocalSpectatingLateJoin = false;
            PropHuntState.SetCrossModActiveFlag(false);
            ResetServerModeState();
            LastAdminCommandTimeByPeer.Clear();
            _arenaGadgetsActive = false;
            _portalAPos = Vector3.zero;
            _portalBPos = Vector3.zero;
            ActiveFermenterPositions.Clear();
            _wisplightVisualActive = false;
            PropHuntBotController.ClearAll();
            GuessWhoNpcController.ResetServer();
            GuessWhoNpcController.ClearClientVisuals();
            SkyArenaManager.ClearOdinStormRingVisual();
            SkyArenaManager.ClearWisplightShroudVisual();
            SkyArenaManager.ClearOdinRavenVisuals();
            SkyArenaManager.ClearArenaGadgetVisuals();
            SkyArenaManager.ClearGreatHallCustomDecorVisual();
            PropHuntTacticalRadar.ClearRoundMarkers();
            ForcedPvpPatches.ResetEchoAndTrapTimers();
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

            CancelTagSwapDisguiseRoutine();
            _isStartingMatch = false;
            _explicitStopRequested = true;
            _soloBotMatchActive = false;

            if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
            {
                CharacterSnapshotService.RestoreAndSaveOnDisconnect(Player.m_localPlayer);
            }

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
            HiderAbilityController.OnLocalAnkleBiterTackle -= HandleLocalAnkleBiterTackle;
            HiderAbilityController.OnLocalRequestHuginBait -= HandleLocalRequestHuginBait;
            HiderAbilityController.OnLocalRequestForsakenSurge -= HandleLocalRequestForsakenSurge;
            HiderAbilityController.OnLocalRequestMirageSwap -= HandleLocalRequestMirageSwap;
            SkyArenaManager.OnLocalRingWardBell -= HandleLocalRingWardBell;
            TauntAudioManager.OnServerTauntAccepted -= HandleServerTauntAccepted;
            TauntAudioManager.ValidateAuthoritativeTauntSender = null;
            TauntAudioManager.OnServerTauntBroadcast -= PropHuntBotController.NotifyBotOfTaunt;
            PropSampler.OnLocalPossessPropRequested -= HandleLocalPossessPropRequested;
            ForcedPvpPatches.OnLocalSeekerEchoPulse -= HandleLocalSeekerEchoPulse;
            ForcedPvpPatches.TryDamageAiHiderBotAt = null;
            ForcedPvpPatches.GetAiHiderBotPositionsProvider = null;
            PropHuntMenuPanel.OnLocalMapVoteSelected -= SendMapVoteSelection;
            PropHuntMenuPanel.OnLocalHostCommandRequested -= RequestAdminCommand;
            PropHuntMenuPanel.OnLocalLoadoutSelected -= HandleLocalLoadoutSelected;
            PropHuntMenuPanel.OnLocalUtilitySelected -= HandleLocalUtilitySelected;

            PropHuntBotController.OnPopulateBotTargets = null;
            PropHuntBotController.OnPopulateFrozenHumanHiderPositions = null;
            PropHuntBotController.OnBotMeleeHitHider = null;
            PropHuntBotController.OnBotMeleeHitHiderBot = null;
            PropHuntBotController.OnBotMeleeHitGuessWhoNpc = null;
            PropHuntBotController.OnBotMeleeHitDecoy = null;
            PropHuntBotController.OnHiderBotTaunt = null;
            PropHuntBotController.OnHiderBotSmokePuff = null;
            PropHuntBotController.OnHiderBotAnkleBiterTackle = null;
            PropHuntBotController.OnBotPortalWarp = null;
            PropHuntBotController.OnHiderBotThawed = null;
            PropHuntBotController.OnClientUtilityHitHiderBot = null;
            GuessWhoNpcController.PopulateServerSeekerPositions = null;
            GuessWhoNpcController.OnLocalRequestGuessWhoSwap -= HandleLocalRequestGuessWhoSwap;
            GuessWhoNpcController.OnLocalRequestGuessWhoTask -= HandleLocalRequestGuessWhoTask;
            GuessWhoNpcController.OnLocalHitGuessWhoNpc -= HandleLocalHitGuessWhoNpc;
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                ClearPartyHubLegStateAndRestoreConfigServer();
            }
            else
            {
                _partyHubLegActive = false;
                _partyHubLegCompletedRounds = 0;
                _partyHubLegTargetRounds = 1;
                _partyHubLegArenaOverride = string.Empty;
                _partyHubLegMode = MatchMode.Standard;
            }
            GuessWhoNpcController.ResetServer();
            GuessWhoNpcController.ClearClientVisuals();
            GuessWhoNpcController.DestroyMaterials();
            PropHuntBotController.ClearAll();
            PropHuntBotController.DestroyMaterials();
            DisguiseVisualController.DestroyMaterials();
            SkyArenaManager.ClearOdinStormRingVisual();
            SkyArenaManager.ClearWisplightShroudVisual();
            SkyArenaManager.ClearOdinRavenVisuals();
            SkyArenaManager.ClearArenaGadgetVisuals();
            SkyArenaManager.ClearGreatHallCustomDecorVisual();
            PropHuntTacticalRadar.ClearRoundMarkers();
            _rpcsInitialized = false;

            CharacterSnapshotService.CancelWarpHold();
            SkyArenaManager.ResetDaylightOverride();
            ForcedPvpPatches.ResetEchoAndTrapTimers();
            HiderAbilityController.ResetAll();
            PropHuntMenuPanel.ResetState();
            PropHuntState.SetCrossModActiveFlag(false);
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

        private static void ClearPartyHubLegStateAndRestoreConfigServer()
        {
            _partyHubLegActive = false;
            _partyHubLegTargetRounds = 1;
            _partyHubLegCompletedRounds = 0;
            _partyHubLegArenaOverride = string.Empty;
            _partyHubLegMode = MatchMode.Standard;

            if (PropHuntConfig.RestorePartyHubConfigSnapshot())
            {
                PropWhitelist.Initialize();
                if (ZNet.instance != null && ZNet.instance.IsServer())
                {
                    SyncServerConfigToAll();
                }
            }
        }

        public static bool StartLegFromPartyHub(IDictionary<string, object> spec)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return false;
            }

            if (PropHuntState.IsOtherPartyModActive(out _))
            {
                return false;
            }

            if (_isStartingMatch || PropHuntState.IsInMatch)
            {
                return false;
            }

            PropHuntConfig.CapturePartyHubConfigSnapshot();

            // Always reset baseline rules cleanly so prior twists do not bleed across PartyHub legs.
            PropHuntConfig.ApplyRulePreset(RulePreset.Classic, out _);
            PropHuntConfig.TryApplyRuntimeSetting("wisphunt", "off", out _);
            PropHuntConfig.TryApplyRuntimeSetting("mode", "standard", out _);

            MatchMode resolvedMode = MatchMode.Standard;
            string arenaArg = null;
            int targetRounds = 1;

            if (spec != null)
            {
                if (spec.TryGetValue("TwistPreset", out object twistObj) && twistObj != null)
                {
                    string twistName = twistObj.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(twistName) &&
                        !string.Equals(twistName, "Standard", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(twistName, "Classic", StringComparison.OrdinalIgnoreCase))
                    {
                        PropHuntConfig.TryApplyRulePreset(twistName, out _);
                    }
                }

                if (spec.TryGetValue("SubMode", out object subModeObj) && subModeObj != null)
                {
                    string subModeStr = subModeObj.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(subModeStr) &&
                        PropCatalog.TryParseCompetitiveMode(subModeStr, out MatchMode parsedMode))
                    {
                        resolvedMode = parsedMode;
                        PropHuntConfig.TryApplyRuntimeSetting("mode", subModeStr, out _);
                    }
                }

                if (spec.TryGetValue("Arena", out object arenaObj) && arenaObj != null)
                {
                    string requested = arenaObj.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(requested))
                    {
                        arenaArg = requested;
                    }
                }

                if (spec.TryGetValue("Rounds", out object roundsObj) && roundsObj != null)
                {
                    if (roundsObj is int ri)
                    {
                        targetRounds = Mathf.Clamp(ri, 1, 10);
                    }
                    else if (int.TryParse(roundsObj.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedRounds))
                    {
                        targetRounds = Mathf.Clamp(parsedRounds, 1, 10);
                    }
                }

                if (spec.TryGetValue("Bots", out object botsObj) && botsObj != null)
                {
                    int parsedBots = 0;
                    if (botsObj is int bi)
                    {
                        parsedBots = Mathf.Clamp(bi, 0, 4);
                    }
                    else if (int.TryParse(botsObj.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pb))
                    {
                        parsedBots = Mathf.Clamp(pb, 0, 4);
                    }

                    if (parsedBots >= 0)
                    {
                        PropHuntConfig.TryApplyRuntimeSetting("bots", parsedBots.ToString(CultureInfo.InvariantCulture), out _);
                    }
                }
            }

            PropWhitelist.Initialize();
            SyncServerConfigToAll();

            _partyHubLegActive = true;
            _partyHubLegTargetRounds = targetRounds;
            _partyHubLegCompletedRounds = 0;
            _partyHubLegArenaOverride = arenaArg ?? string.Empty;
            _partyHubLegMode = resolvedMode;

            bool started = StartMatch(arenaArg, resolvedMode);
            if (!started)
            {
                ClearPartyHubLegStateAndRestoreConfigServer();
            }

            return started;
        }

        public static void StopLegFromPartyHub(string reason)
        {
            ClearPartyHubLegStateAndRestoreConfigServer();
            Jotunn.Logger.LogInfo($"[MatchStateMachine] StopLegFromPartyHub invoked (reason='{reason ?? string.Empty}').");
            StopMatch();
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

        public static string HandleBotCountCommand(string arg)
        {
            if (string.IsNullOrWhiteSpace(arg))
            {
                return $"Current AI Seeker bots: {PropHuntConfig.EffectiveBotSeekerCount}. Usage: /ph bots <0-4>";
            }

            if (!int.TryParse(arg.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ||
                parsed < 0 || parsed > 4)
            {
                return "Invalid bot count. Usage: /ph bots <0-4>";
            }

            if (PropHuntConfig.TryApplyRuntimeSetting("bots", parsed.ToString(CultureInfo.InvariantCulture), out string feedback))
            {
                if (ZNet.instance != null && ZNet.instance.IsServer())
                {
                    SyncServerConfigToAll();
                }

                return feedback;
            }

            if (PropHuntConfig.BotSeekerCount != null)
            {
                PropHuntConfig.BotSeekerCount.Value = parsed;
                if (ZNet.instance != null && ZNet.instance.IsServer())
                {
                    SyncServerConfigToAll();
                }

                return $"AI Seeker bot count set to {parsed}.";
            }

            return "Unable to update AI Seeker bot count.";
        }

        public static string HandleHiderBotCountCommand(string arg)
        {
            if (string.IsNullOrWhiteSpace(arg))
            {
                return $"Current AI Hider bots: {PropHuntConfig.EffectiveBotHiderCount}. Usage: /ph hiderbots <0-6>";
            }

            if (!int.TryParse(arg.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ||
                parsed < 0 || parsed > 6)
            {
                return "Invalid hider bot count. Usage: /ph hiderbots <0-6>";
            }

            if (PropHuntConfig.TryApplyRuntimeSetting("hiderbots", parsed.ToString(CultureInfo.InvariantCulture), out string feedback))
            {
                if (ZNet.instance != null && ZNet.instance.IsServer())
                {
                    SyncServerConfigToAll();
                }

                return feedback;
            }

            if (PropHuntConfig.BotHiderCount != null)
            {
                PropHuntConfig.BotHiderCount.Value = parsed;
                if (ZNet.instance != null && ZNet.instance.IsServer())
                {
                    SyncServerConfigToAll();
                }

                return $"AI Hider bot count set to {parsed}.";
            }

            return "Unable to update AI Hider bot count.";
        }

        public static void RequestJoinSpectatorClient()
        {
            if (ZNet.instance == null || !PropHuntState.IsInMatch)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead())
            {
                return;
            }

            if (PropHuntState.LocalRole != PlayerRole.None ||
                CharacterSnapshotService.HasActiveSnapshot ||
                PropHuntState.IsLocalSpectatingLateJoin)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleJoinSpectatorServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientJoinSpectatorOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static bool BeginMatchInternal(MatchMode requestedMode, string arenaName)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                Jotunn.Logger.LogWarning("[MatchStateMachine] Match start can only be invoked on the server/host.");
                return false;
            }

            if (PropHuntState.IsOtherPartyModActive(out string otherMod))
            {
                string activeModName = string.IsNullOrWhiteSpace(otherMod) ? "another party mod" : otherMod;
                string msg = $"Cannot start Prop Hunt while {activeModName} is active! Stop {activeModName} first.";
                Jotunn.Logger.LogWarning("[MatchStateMachine] " + msg);
                if (!GUIManager.IsHeadless())
                {
                    PropHuntHud.ShowCenterNotification(msg);
                    if (Player.m_localPlayer != null)
                    {
                        Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, "[PropHunt] " + msg, 0, null, false);
                    }
                }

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
            _soloBotMatchActive = false;

            if (_partyHubLegActive || PropHuntConfig.HasPartyHubConfigSnapshot)
            {
                ClearPartyHubLegStateAndRestoreConfigServer();
            }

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
            PropHuntBotController.ClearBotsServer();
            PropHuntBotController.ClearHiderBotsServer();
            BroadcastBotSyncServer();
            BroadcastHiderBotSyncServer();
            ClearGuessWhoRoundServer();
            ClearOdinStormRingServer();
            ClearArenaGadgetsServer();

            if (!PropHuntState.IsInMatch)
            {
                if (wasStarting && !GUIManager.IsHeadless() && Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
                }

                PropHuntState.SetCrossModActiveFlag(false);
                SkyArenaManager.ResetDaylightOverride();
                SkyArenaManager.CleanupCurrentArena(SkyArenaManager.GetConfiguredArenaOrigin());
                return;
            }

            TransitionToResetServer();
        }

        public static void TickClient(float dt)
        {
            if (!GUIManager.IsHeadless())
            {
                TickClientVisualsAndTwists(dt);
            }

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
            if (!GUIManager.IsHeadless())
            {
                TickClientVisualsAndTwists(dt);
            }

            if (ZNet.instance == null || !ZNet.instance.IsServer() || !PropHuntState.IsInMatch)
            {
                return;
            }

            PropHuntState.PhaseRemainingSec = Mathf.Max(0f, PropHuntState.PhaseRemainingSec - dt);

            switch (PropHuntState.CurrentPhase)
            {
                case PropHuntPhase.PreHide:
                    if (PropHuntState.CurrentMode == MatchMode.GuessWho && GuessWhoNpcController.IsServerRoundActive)
                    {
                        if (GuessWhoNpcController.TickServer(dt, Time.realtimeSinceStartup, out ZPackage npcSnapshot))
                        {
                            BroadcastGuessWhoNpcSnapshotServer(npcSnapshot);
                        }
                    }

                    if (PropHuntBotController.HasAliveHiderBots)
                    {
                        PropHuntBotController.TickHiderBotsServer(dt, PropHuntState.ArenaOrigin, _activeArenaBotRadius, null);
                        _hiderBotSyncTimer += dt;
                        if (_hiderBotSyncTimer >= HiderBotSyncIntervalSec)
                        {
                            _hiderBotSyncTimer = 0f;
                            BroadcastHiderBotSyncServer();
                        }
                    }

                    _winPollTimer += dt;
                    if (_winPollTimer >= WinPollIntervalSec)
                    {
                        _winPollTimer = 0f;
                        bool connectivityChanged = RefreshParticipantConnectivity();
                        bool headlessEmpty = GUIManager.IsHeadless() &&
                                             (ZNet.instance.GetPeers() == null || ZNet.instance.GetPeers().Count == 0);
                        int plannedBotSeekers = _soloBotMatchActive
                            ? Math.Max(1, PropHuntConfig.EffectiveBotSeekerCount)
                            : PropHuntConfig.EffectiveBotSeekerCount;
                        if (headlessEmpty || SessionEngine.ShouldAbortPreHideForDisconnects(
                                PropHuntState.CurrentPhase,
                                PropHuntState.CurrentMode,
                                plannedBotSeekers,
                                PropHuntBotController.AliveHiderBotCount))
                        {
                            BroadcastKillFeed("Match aborted during Pre-Hide due to player disconnects.", showCenterBanner: true);
                            TransitionToResetServer();
                            break;
                        }

                        if (connectivityChanged)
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
                    if (GUIManager.IsHeadless() &&
                        (ZNet.instance.GetPeers() == null || ZNet.instance.GetPeers().Count == 0))
                    {
                        TransitionToResetServer();
                        break;
                    }

                    if (PropHuntState.CurrentMode == MatchMode.PracticeSeeker)
                    {
                        _practiceHuntElapsedSec += dt;
                        _decoyTauntTimer += dt;
                        if (_decoyTauntTimer >= PracticeDecoyTauntIntervalSec)
                        {
                            _decoyTauntTimer = 0f;
                            if (SkyArenaManager.TryGetRandomDecoyPosition(out Vector3 decoyPos))
                            {
                                BroadcastTauntToAll(0L, decoyPos, SessionRng.Next(0, 6), 1.0f);
                            }
                        }

                        bool hasSeekerPos = TryGetFirstAliveSeekerPosition(out Vector3 practiceSeekerPos);
                        PropHuntBotController.TickPracticeFleeingMimicServer(
                            dt,
                            PropHuntState.ArenaOrigin,
                            _activeArenaBotRadius,
                            practiceSeekerPos,
                            hasSeekerPos,
                            HandlePracticeMimicRelocatedServer);
                    }
                    else if (PropHuntState.CurrentMode == MatchMode.PropRoulette)
                    {
                        _rouletteMorphTimer -= dt;
                        PropHuntState.PropRouletteNextMorphSec = Mathf.Max(0f, _rouletteMorphTimer);
                        if (_rouletteMorphTimer <= 0f)
                        {
                            _rouletteMorphTimer = PropHuntConfig.EffectivePropRouletteIntervalSeconds;
                            PropHuntState.PropRouletteNextMorphSec = _rouletteMorphTimer;
                            if (PropHuntBotController.HasAliveHiderBots &&
                                PropHuntBotController.TriggerRouletteMorphForHiderBotsServer() > 0)
                            {
                                BroadcastHiderBotSyncServer();
                            }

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
                    else if (PropHuntState.CurrentMode == MatchMode.GuessWho && GuessWhoNpcController.IsServerRoundActive)
                    {
                        if (GuessWhoNpcController.TickServer(dt, Time.realtimeSinceStartup, out ZPackage npcSnapshot))
                        {
                            BroadcastGuessWhoNpcSnapshotServer(npcSnapshot);
                        }
                    }

                    if (PropHuntBotController.HasActiveBots)
                    {
                        PropHuntBotController.TickBotsServer(dt, PropHuntState.ArenaOrigin, _activeArenaBotRadius);
                        _botSyncTimer += dt;
                        if (_botSyncTimer >= BotSyncIntervalSec)
                        {
                            _botSyncTimer = 0f;
                            BroadcastBotSyncServer();
                        }
                    }

                    if (PropHuntBotController.HasAliveHiderBots)
                    {
                        CollectSeekerPositionsServer(ScratchSeekerPositions);
                        PropHuntBotController.TickHiderBotsServer(dt, PropHuntState.ArenaOrigin, _activeArenaBotRadius, ScratchSeekerPositions);
                        _hiderBotSyncTimer += dt;
                        if (_hiderBotSyncTimer >= HiderBotSyncIntervalSec)
                        {
                            _hiderBotSyncTimer = 0f;
                            BroadcastHiderBotSyncServer();
                        }
                    }

                    TickOdinStormRingServer(dt);

                    _winPollTimer += dt;
                    if (_winPollTimer >= WinPollIntervalSec)
                    {
                        _winPollTimer = 0f;
                        TrackActiveHuntTelemetryServer(WinPollIntervalSec);
                        TickOdinRavensServer(WinPollIntervalSec);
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

            if (PropHuntState.IsActiveHunt &&
                PropHuntConfig.EffectiveForsakenSurgesEnabled &&
                TauntAudioManager.CooldownRemaining >= PropHuntConfig.EffectiveTauntCooldownSeconds - 0.15f)
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                AddLocalForsakenCharge(balance != null ? balance.ForsakenTauntChargeGain : 25f);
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

            PropHuntBotController.NotifyBotOfTaunt(worldPos);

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

            AddLocalForsakenCharge(25f);

            if (ZNet.instance.IsServer())
            {
                HandleDecoyHitServer(0L, zdoId, hitPos);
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

        private static void HandleDecoyHitServer(long sender, ZDOID zdoId, Vector3 hitPos)
        {
            _ = hitPos;
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentMode != MatchMode.PracticeSeeker ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                zdoId.IsNone())
            {
                return;
            }

            bool isServerLocal = sender == 0L;
            if (!TryResolveParticipantAndPositionFromSender(sender, isServerLocal, out MatchParticipant attacker, out Vector3 attackerPos) ||
                attacker == null ||
                !attacker.Alive ||
                attacker.Role != PlayerRole.Seeker)
            {
                return;
            }

            if (ZDOMan.instance == null)
            {
                return;
            }

            ZDO decoyZdo = ZDOMan.instance.GetZDO(zdoId);
            if (decoyZdo == null || !decoyZdo.IsValid())
            {
                return;
            }

            if ((attackerPos - decoyZdo.GetPosition()).sqrMagnitude > MaxDecoyHitDistanceSq)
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

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant attacker, out Vector3 attackerPos) ||
                attacker == null ||
                !attacker.Alive ||
                attacker.Role != PlayerRole.Seeker)
            {
                return;
            }

            if (ZDOMan.instance == null)
            {
                return;
            }

            ZDO decoyZdo = ZDOMan.instance.GetZDO(zdoId);
            if (decoyZdo == null || !decoyZdo.IsValid())
            {
                return;
            }

            Vector3 decoyPos = decoyZdo.GetPosition();
            if ((attackerPos - decoyPos).sqrMagnitude > MaxDecoyHitDistanceSq)
            {
                return;
            }

            if (SkyArenaManager.TryDestroyHiderCloneDecoyServer(zdoId, out long ownerId))
            {
                PropHuntBotController.UnregisterDecoyForBots(zdoId);
                if (ownerId != 0L)
                {
                    SessionEngine.RecordDecoyBaited(ownerId);
                    if (!PropHuntBotController.TryGetLatestDecoyInfoForOwner(ownerId, out _, out _))
                    {
                        MatchParticipant decoyOwner = SessionEngine.FindParticipant(ownerId);
                        SendModeEventDecoyState(decoyOwner, hasActiveDecoy: false, reason: DecoyStateReasonDestroyed);
                    }
                }

                if (PropHuntConfig.EffectiveBoobyTrapDecoys)
                {
                    SendModeEventDecoyBoobyTrap(attacker, 1.2f);
                    BroadcastSmokePuffVfxServer(decoyPos);
                    BroadcastKillFeed($"{attacker.PlayerName} triggered a Booby-Trap Decoy!", showCenterBanner: false);
                }
                else
                {
                    BroadcastKillFeed("A Seeker was baited by a Decoy Clone!", showCenterBanner: false);
                }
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

            if (PropHuntState.CurrentMode == MatchMode.PracticeSeeker)
            {
                _practiceWhiffs++;
            }

            SessionEngine.RecordWhiff(participant.PlayerId, participant.PeerUid);
        }

        private static bool HandleValidateAuthoritativeTauntSender(long senderPeerUid)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || !PropHuntState.IsRoundActive)
            {
                return false;
            }

            bool isServerLocal = senderPeerUid == 0L;
            return TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant participant) &&
                   participant != null &&
                   participant.Alive &&
                   !participant.IsFrozen &&
                   participant.Role == PlayerRole.Hider;
        }

        private static void HandleLocalPossessPropRequested(ZDOID targetZdoId)
        {
            if (ZNet.instance == null || !PropHuntState.IsRoundActive || targetZdoId.IsNone())
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandlePossessPropServer(0L, isServerLocal: true, targetZdoId);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientPossessPropOpCode);
                pkg.Write(targetZdoId);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandlePossessPropServer(long senderPeerUid, bool isServerLocal, ZDOID targetZdoId)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                !PropHuntState.IsRoundActive ||
                !PropHuntConfig.EffectivePossessPropMode ||
                targetZdoId.IsNone() ||
                ZDOMan.instance == null)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant participant, out Vector3 hiderPos) ||
                participant == null ||
                !participant.Alive ||
                participant.IsFrozen ||
                participant.Role != PlayerRole.Hider)
            {
                return;
            }

            ZDO targetZdo = ZDOMan.instance.GetZDO(targetZdoId);
            if (targetZdo == null || !targetZdo.IsValid())
            {
                return;
            }

            // Require an arena-tagged, non-structural whitelisted prop within 9m
            bool hasArenaTag = targetZdo.GetInt(HashArenaTag, 0) != 0;
            if (!hasArenaTag || !PropWhitelist.IsWhitelisted(targetZdo.GetPrefab()))
            {
                return;
            }

            if ((hiderPos - targetZdo.GetPosition()).sqrMagnitude > MaxPossessPropDistanceSq)
            {
                return;
            }

            ZdoArenaCleaner.DestroyZdo(targetZdo);
        }

        private static void HandleLocalSeekerEchoPulse(Vector3 pulsePos)
        {
            _ = pulsePos;
            if (ZNet.instance == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleEchoPulseServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientEchoPulseOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleEchoPulseServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant seeker, out Vector3 seekerPos) ||
                seeker == null ||
                !seeker.Alive ||
                seeker.Role != PlayerRole.Seeker)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            float minServerCooldown = Mathf.Max(1.0f, PropHuntConfig.EffectiveSeekerEchoCooldownSeconds * 0.75f);
            if (LastEchoPulseTimeBySeekerId.TryGetValue(seeker.PlayerId, out float lastEchoTime) &&
                now - lastEchoTime < minServerCooldown)
            {
                return;
            }

            LastEchoPulseTimeBySeekerId[seeker.PlayerId] = now;

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant hider = participants[i];
                if (!hider.Alive || hider.IsFrozen || hider.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(hider, out _, out Vector3 hiderPos))
                {
                    continue;
                }

                float distSq = (hiderPos - seekerPos).sqrMagnitude;
                if (distSq <= SeekerEchoWarningRadiusSq)
                {
                    SendModeEventEchoWarning(hider, Mathf.Sqrt(distSq));
                }
            }
        }

        private static bool HandleLocalTryDamageAiHiderBotAt(Vector3 hitPos, float damage, float radius)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt)
            {
                return false;
            }

            if (!PropHuntBotController.TryFindClientHiderBotNear(hitPos, radius, out int botId, out _))
            {
                return false;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            AddLocalSeekerForsakenHitCharge(balance != null ? balance.ForsakenHitChargeGain : 40f);

            if (ZNet.instance.IsServer())
            {
                HandleHitHiderBotServer(0L, isServerLocal: true, botId, damage, isUtility: false, applyFreezeSlow: false);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientHitHiderBotOpCode);
                pkg.Write(botId);
                pkg.Write(damage);
                pkg.Write(false);
                pkg.Write(false);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }

            return true;
        }

        private static void HandleLocalUtilityHitHiderBot(int botId, float damage, bool applyFreezeSlow)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt || botId <= 0)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            AddLocalSeekerForsakenHitCharge(balance != null ? balance.ForsakenHitChargeGain : 40f);

            if (ZNet.instance.IsServer())
            {
                HandleHitHiderBotServer(0L, isServerLocal: true, botId, damage, isUtility: true, applyFreezeSlow: applyFreezeSlow);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientHitHiderBotOpCode);
                pkg.Write(botId);
                pkg.Write(damage);
                pkg.Write(true);
                pkg.Write(applyFreezeSlow);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleHitHiderBotServer(
            long senderPeerUid,
            bool isServerLocal,
            int botId,
            float damage,
            bool isUtility = false,
            bool applyFreezeSlow = false)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                botId <= 0)
            {
                return;
            }

            long peerKey = isServerLocal ? 0L : senderPeerUid;
            float now = Time.realtimeSinceStartup;
            if (LastHitHiderBotTimeByPeer.TryGetValue(peerKey, out float lastHitTime) &&
                now - lastHitTime < HitHiderBotPeerCooldownSec)
            {
                return;
            }

            LastHitHiderBotTimeByPeer[peerKey] = now;

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant attacker, out Vector3 attackerPos) ||
                attacker == null ||
                !attacker.Alive ||
                attacker.Role != PlayerRole.Seeker)
            {
                return;
            }

            if (!PropHuntBotController.TryGetServerHiderBot(botId, out PropHuntBotController.BotHiderAgent bot))
            {
                return;
            }

            float maxDistSq = isUtility ? MaxUtilityHiderBotHitDistanceSq : MaxHiderBotHitDistanceSq;
            if ((attackerPos - bot.Position).sqrMagnitude > maxDistSq)
            {
                return;
            }

            float maxAllowedDamage = isUtility
                ? SeekerWeaponCatalog.UtilityTagDamageHp
                : Mathf.Max(20f, PropHuntConfig.EffectiveSeekerMeleeDamage * 2.5f);
            float safeDamage = Mathf.Clamp(damage, 1f, maxAllowedDamage);

            if (applyFreezeSlow)
            {
                PropHuntBotController.ApplyFreezeSlowToHiderBotServer(botId, SeekerWeaponCatalog.UtilitySlowDurationSeconds);
            }

            if (!PropHuntBotController.TryDamageHiderBotServer(botId, safeDamage, attacker.PeerUid, out bool eliminated, out string propName, out Vector3 botPos))
            {
                return;
            }

            float healAmount = eliminated
                ? PropHuntConfig.EffectiveSeekerKillHealHp
                : (isUtility ? 0f : PropHuntConfig.EffectiveSeekerHitHealHp);
            HealParticipantServer(attacker, healAmount);

            BroadcastHiderBotSyncServer();

            if (eliminated)
            {
                if (PropHuntState.CurrentMode == MatchMode.TagSwap && PropHuntState.IsActiveHunt)
                {
                    if (SessionEngine.TryTagSwapSeekerOntoBotHider(attacker.PlayerId))
                    {
                        _roleCsvDirty = true;
                        HiderAbilityController.ResetServerPlayerCharges(attacker.PlayerId);
                        BroadcastModeEventTagSwapToHider(attacker.PlayerId, PropHuntState.HiderSpawnPos);
                        PropHuntBotController.SpawnReplacementSeekerBotServer(
                            PropHuntState.SeekerSpawnPos,
                            PropHuntState.ArenaOrigin,
                            _activeArenaBotRadius);
                        BroadcastBotSyncServer();
                        BroadcastHiderBotSyncServer();
                        UpdateAliveCountsFromServerParticipants();
                        BroadcastKillFeed(
                            $"{attacker.PlayerName} tagged AI Hider ({propName})! Roles SWAPPED!",
                            showCenterBanner: false);
                        BroadcastScoreboard();
                        EvaluateWinConditionsServer();
                        if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                        {
                            BroadcastMatchState();
                        }
                    }

                    return;
                }

                SessionEngine.RecordBotElimination(attacker.PlayerId);
                if (PropHuntState.IsActiveHunt &&
                    (PropHuntState.CurrentMode == MatchMode.Infected || PropHuntConfig.EffectiveInfectedMode))
                {
                    if (PropHuntBotController.ActiveBotCount < 8)
                    {
                        PropHuntBotController.SpawnReplacementSeekerBotServer(
                            botPos.sqrMagnitude > 1f ? botPos : PropHuntState.SeekerSpawnPos,
                            PropHuntState.ArenaOrigin,
                            _activeArenaBotRadius);
                    }

                    PropHuntState.PhaseRemainingSec = Mathf.Min(
                        PropHuntConfig.EffectiveActiveHuntSeconds,
                        PropHuntState.PhaseRemainingSec + 15f);
                    BroadcastBotSyncServer();
                    BroadcastHiderBotSyncServer();
                    UpdateAliveCountsFromServerParticipants();
                    BroadcastKillFeed(
                        $"{attacker.PlayerName} infected AI Hider ({propName})! They joined the Seekers! (+15s)",
                        showCenterBanner: false);
                    BroadcastScoreboard();
                    EvaluateWinConditionsServer();
                    if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                    {
                        BroadcastMatchState();
                    }

                    return;
                }

                UpdateAliveCountsFromServerParticipants();
                BroadcastKillFeed(
                    $"{attacker.PlayerName} smashed AI Hider ({propName})! ({PropHuntState.HidersAlive} Hider(s) left)",
                    showCenterBanner: false);
                BroadcastScoreboard();
                EvaluateWinConditionsServer();
                if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                {
                    BroadcastMatchState();
                }
            }
            else if (PropHuntState.CurrentMode == MatchMode.FreezeTag &&
                     PropHuntState.IsActiveHunt &&
                     PropHuntBotController.TryGetServerHiderBot(botId, out PropHuntBotController.BotHiderAgent maybeFrozen) &&
                     maybeFrozen.IsPetrified)
            {
                BroadcastKillFeed($"{attacker.PlayerName} PETRIFIED AI Hider ({propName})!", showCenterBanner: false);
                EvaluateWinConditionsServer();
                if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                {
                    BroadcastMatchState();
                }
            }
        }

        private static void HandleLocalAnkleBiterTackle(Vector3 origin, Vector3 forward)
        {
            if (ZNet.instance == null || !PropHuntState.IsActiveHunt)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleAnkleBiterServer(0L, isServerLocal: true, origin, forward);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientAnkleBiterOpCode);
                pkg.Write(origin);
                pkg.Write(forward);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleAnkleBiterServer(long senderPeerUid, bool isServerLocal, Vector3 origin, Vector3 forward)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !HiderAbilityController.IsAnkleBiterActiveNow())
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant hider) ||
                hider == null ||
                !hider.Alive ||
                hider.IsFrozen ||
                hider.Role != PlayerRole.Hider)
            {
                return;
            }

            if (!TryGetParticipantZdoAndPosition(hider, out ZDO hiderZdo, out Vector3 hiderPos))
            {
                return;
            }

            int disguiseHash = hiderZdo.GetInt(PropHuntState.HashDisguiseHash, 0);
            if (!PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry entry) || entry.Tier != PropSizeTier.Small)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            float minServerCooldown = Mathf.Max(1.0f, PropHuntConfig.EffectiveAnkleBiterCooldownSeconds * 0.85f);
            if (LastAnkleBiterTimeByHiderId.TryGetValue(hider.PlayerId, out float lastTackleTime) &&
                now - lastTackleTime < minServerCooldown)
            {
                return;
            }

            LastAnkleBiterTimeByHiderId[hider.PlayerId] = now;

            Vector3 safeOrigin = (!float.IsNaN(origin.x) && !float.IsInfinity(origin.x) && (origin - hiderPos).sqrMagnitude <= 4.0f)
                ? origin
                : hiderPos;
            Vector3 safeForward = forward;
            safeForward.y = 0f;
            if (float.IsNaN(safeForward.x) || float.IsInfinity(safeForward.x) || safeForward.sqrMagnitude < 0.001f)
            {
                safeForward = Vector3.forward;
            }
            else
            {
                safeForward.Normalize();
            }

            PropHuntBalanceData tackleBalance = PropHuntBalanceConfig.Current;
            float tackleRadius = tackleBalance != null ? tackleBalance.TackleHitRadiusMeters : 3.2f;
            float tackleRadiusSq = tackleRadius * tackleRadius;
            float stunSec = Mathf.Max(0.4f, PropHuntConfig.EffectiveAnkleBiterStunSeconds);
            int trippedCount = 0;
            string firstVictimName = null;

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant seeker = participants[i];
                if (!seeker.Alive || seeker.Role != PlayerRole.Seeker)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(seeker, out _, out Vector3 seekerPos))
                {
                    continue;
                }

                if (Mathf.Abs(seekerPos.y - safeOrigin.y) > 2.5f)
                {
                    continue;
                }

                Vector3 delta = seekerPos - safeOrigin;
                delta.y = 0f;
                if (delta.sqrMagnitude > tackleRadiusSq)
                {
                    continue;
                }

                Vector3 knockDir = delta.sqrMagnitude > 0.001f ? delta.normalized : safeForward;
                SendModeEventAnkleBiterTrip(seeker, knockDir, stunSec);
                trippedCount++;
                if (firstVictimName == null)
                {
                    firstVictimName = seeker.PlayerName;
                }
            }

            int botsTripped = PropHuntBotController.ApplyAnkleBiterTripToSeekerBots(safeOrigin, safeForward, stunSec);
            trippedCount += botsTripped;

            if (trippedCount > 0)
            {
                SessionEngine.RecordAnkleBiterTackle(hider.PlayerId);
                float tackleCharge = tackleBalance != null ? tackleBalance.ForsakenTackleChargeGain : 35f;
                SendModeEventForsakenChargeBonus(hider, tackleCharge);
                BroadcastSmokePuffVfxServer(safeOrigin);
                string targetLabel = firstVictimName ?? (botsTripped == 1 ? "an AI Seeker Bot" : $"{botsTripped} AI Seeker Bots");
                BroadcastKillFeed($"{hider.PlayerName} ANKLE-BIT {targetLabel}!", showCenterBanner: false);
                BroadcastScoreboard();
            }
        }

        private static void HandleHiderBotTauntServer(Vector3 pos, int tauntIndex, float pitch)
        {
            BroadcastTauntToAll(0L, pos, tauntIndex, pitch);
        }

        private static void CollectSeekerPositionsServer(List<Vector3> output)
        {
            output.Clear();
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
                    output.Add(seekerPos);
                }
            }

            PropHuntBotController.AppendBotPositions(output);
        }

        private static void TickOdinStormRingServer(float dt)
        {
            bool isOpenWorld = PropHuntState.IsOpenWorldMatch;
            bool stormEnabled = PropHuntState.CurrentMode == MatchMode.StormRoyale ||
                                PropHuntConfig.EffectiveOdinStormRingEnabled;
            float startSec = PropHuntConfig.EffectiveOdinStormStartSeconds;
            bool shrinkingActive = stormEnabled && startSec > 0f && PropHuntState.PhaseRemainingSec <= startSec;
            bool shouldBeActive = isOpenWorld || shrinkingActive;

            if (!shouldBeActive)
            {
                if (_stormWasActiveThisRound)
                {
                    ClearOdinStormRingServer();
                }

                return;
            }

            Vector3 center = PropHuntState.ArenaOrigin;
            float radius = shrinkingActive
                ? PropCatalog.ComputeOdinStormRadius(
                    _activeArenaBotRadius,
                    PropHuntConfig.EffectiveOdinStormMinRadiusMeters,
                    startSec,
                    PropHuntState.PhaseRemainingSec)
                : _activeArenaBotRadius;

            PropHuntState.IsStormRingActive = true;
            PropHuntState.StormRingCenter = center;
            PropHuntState.StormRingRadius = radius;

            if (!_stormWasActiveThisRound)
            {
                _stormWasActiveThisRound = true;
                _stormSyncTimer = 0f;
                _stormDamageTimer = 0f;
                BroadcastStormSyncServer(true, center, radius);
                if (shrinkingActive)
                {
                    BroadcastKillFeed("ODIN'S STORM RING CLOSING IN! Move toward the arena center!", showCenterBanner: true);
                }
            }
            else
            {
                _stormSyncTimer += dt;
                if (_stormSyncTimer >= StormSyncIntervalSec)
                {
                    _stormSyncTimer = 0f;
                    BroadcastStormSyncServer(true, center, radius);
                }
            }

            _stormDamageTimer += dt;
            if (_stormDamageTimer >= StormDamageIntervalSec)
            {
                _stormDamageTimer -= StormDamageIntervalSec;
                ApplyOdinStormDamageTickServer(center, radius, PropHuntConfig.EffectiveOdinStormDps);
            }
        }

        private static void ApplyOdinStormDamageTickServer(Vector3 center, float radius, float dps)
        {
            if (dps <= 0f || ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            float radiusSq = radius * radius;
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.Alive || p.IsFrozen || p.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(p, out _, out Vector3 pos))
                {
                    continue;
                }

                float dx = pos.x - center.x;
                float dz = pos.z - center.z;
                if (dx * dx + dz * dz <= radiusSq)
                {
                    continue;
                }

                DamageParticipantLightningServer(p, pos, center, dps);
            }

            bool anyBotChanged = false;
            bool anyBotEliminated = false;
            IReadOnlyList<PropHuntBotController.BotHiderAgent> bots = PropHuntBotController.ServerHiderAgents;
            for (int i = 0; i < bots.Count; i++)
            {
                PropHuntBotController.BotHiderAgent bot = bots[i];
                if (!bot.Alive)
                {
                    continue;
                }

                float dx = bot.Position.x - center.x;
                float dz = bot.Position.z - center.z;
                if (dx * dx + dz * dz <= radiusSq)
                {
                    continue;
                }

                if (PropHuntBotController.TryDamageHiderBotServer(bot.BotId, dps, 0L, out bool eliminated, out string propName, out _))
                {
                    anyBotChanged = true;
                    if (eliminated)
                    {
                        anyBotEliminated = true;
                        UpdateAliveCountsFromServerParticipants();
                        BroadcastKillFeed(
                            $"AI Hider ({propName}) fell to Odin's Storm! ({PropHuntState.HidersAlive} Hider(s) left)",
                            showCenterBanner: false);
                    }
                }
            }

            if (anyBotChanged)
            {
                BroadcastHiderBotSyncServer();
                if (anyBotEliminated)
                {
                    EvaluateWinConditionsServer();
                    if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                    {
                        BroadcastMatchState();
                    }
                }
            }
        }

        private static void ClearOdinStormRingServer()
        {
            _stormWasActiveThisRound = false;
            _stormSyncTimer = 0f;
            _stormDamageTimer = 0f;
            PropHuntState.IsStormRingActive = false;
            PropHuntState.StormRingRadius = 0f;
            _hasClientStormRadius = false;
            _clientStormRadiusSmoothed = 0f;
            BroadcastStormSyncServer(false, Vector3.zero, 0f);
        }

        // -----------------------------------------------------------------
        // v1.4.0 Client Visual Loops & Valheim Twists
        // (60+ FPS Storm Ring, Odin Ravens, Forsaken Surges, Wisplight Shroud, Portals & Mead)
        // -----------------------------------------------------------------

        private static void TickClientVisualsAndTwists(float dt)
        {
            if (PropHuntState.IsInMatch && Player.m_localPlayer != null)
            {
                ArenaDamagePatches.ClearFreezeAndColdQuietly(Player.m_localPlayer);
            }

            PropHuntBotController.TickClientVisuals(dt);
            if (PropHuntState.CurrentMode == MatchMode.GuessWho && PropHuntState.IsRoundActive)
            {
                GuessWhoNpcController.TickClient(dt);
            }

            // 60+ FPS Odin Storm Ring smooth interpolation between 0.5s server syncs
            if (PropHuntState.IsStormRingActive &&
                PropHuntState.IsRoundActive &&
                PropHuntState.StormRingRadius > 0.5f)
            {
                if (!_hasClientStormRadius || _clientStormRadiusSmoothed <= 0.5f)
                {
                    _clientStormRadiusSmoothed = PropHuntState.StormRingRadius;
                    _hasClientStormRadius = true;
                }
                else
                {
                    _clientStormRadiusSmoothed = Mathf.Lerp(
                        _clientStormRadiusSmoothed,
                        PropHuntState.StormRingRadius,
                        Mathf.Clamp01(dt * 6f));
                }

                SkyArenaManager.UpdateOdinStormRingVisual(true, PropHuntState.StormRingCenter, _clientStormRadiusSmoothed);
            }

            bool needClientSeekers = PropHuntState.IsActiveHunt &&
                                     (PropHuntConfig.EffectiveWisplightActive ||
                                      PropHuntState.CurrentMode == MatchMode.WispHunt ||
                                      PropHuntConfig.EffectiveForsakenSurgesEnabled);
            if (needClientSeekers)
            {
                CollectClientSeekerPositions(ScratchClientSeekerPositions);
            }

            TickClientWisplightShroud();
            TickClientForsakenSurge(dt);
            TickClientArenaGadgets(dt);

            if (PropHuntState.LocalMirageSwapCooldownRemaining > 0f)
            {
                PropHuntState.LocalMirageSwapCooldownRemaining = Mathf.Max(0f, PropHuntState.LocalMirageSwapCooldownRemaining - dt);
            }

            if (PropHuntState.LocalWardBellCooldownRemaining > 0f)
            {
                PropHuntState.LocalWardBellCooldownRemaining = Mathf.Max(0f, PropHuntState.LocalWardBellCooldownRemaining - dt);
            }

            if (PropHuntState.LocalBeehiveDistractionRemaining > 0f)
            {
                PropHuntState.LocalBeehiveDistractionRemaining = Mathf.Max(0f, PropHuntState.LocalBeehiveDistractionRemaining - dt);
            }
        }

        private static void CollectClientSeekerPositions(List<Vector3> output)
        {
            output.Clear();
            List<Player> allPlayers = Player.GetAllPlayers();
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    Player p = allPlayers[i];
                    if (p != null &&
                        !p.IsDead() &&
                        PropHuntState.GetRole(p) == PlayerRole.Seeker &&
                        PropHuntState.IsAlive(p))
                    {
                        output.Add(p.transform.position);
                    }
                }
            }

            PropHuntBotController.AppendClientSeekerBotPositions(output);
        }

        private static void TickClientWisplightShroud()
        {
            bool shouldBeActive = PropHuntState.IsActiveHunt &&
                                  (PropHuntConfig.EffectiveWisplightActive || PropHuntState.CurrentMode == MatchMode.WispHunt) &&
                                  Player.m_localPlayer != null;

            if (shouldBeActive)
            {
                SkyArenaManager.UpdateWisplightShroudVisual(true, Player.m_localPlayer, ScratchClientSeekerPositions);
                _wisplightVisualActive = true;
            }
            else if (_wisplightVisualActive)
            {
                SkyArenaManager.ClearWisplightShroudVisual();
                _wisplightVisualActive = false;
            }
        }

        private static void AddLocalForsakenCharge(float delta)
        {
            if (!PropHuntConfig.EffectiveForsakenSurgesEnabled ||
                !PropHuntState.IsActiveHunt ||
                PropHuntState.LocalForsakenActiveRemaining > 0f ||
                delta <= 0f)
            {
                return;
            }

            PropHuntState.LocalForsakenCharge = Mathf.Clamp(PropHuntState.LocalForsakenCharge + delta, 0f, 100f);
        }

        public static void AddLocalSeekerForsakenHitCharge(float amount)
        {
            if (amount <= 0f ||
                !PropHuntConfig.EffectiveForsakenSurgesEnabled ||
                !PropHuntState.IsActiveHunt)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null ||
                local.IsDead() ||
                !PropHuntState.IsAlive(local) ||
                PropHuntState.GetRole(local) != PlayerRole.Seeker)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastClientHiderHitChargeTime < 0.35f)
            {
                return;
            }

            _lastClientHiderHitChargeTime = now;
            AddLocalForsakenCharge(amount);
        }

        private static void TickClientForsakenSurge(float dt)
        {
            if (!PropHuntConfig.EffectiveForsakenSurgesEnabled || !PropHuntState.IsActiveHunt)
            {
                PropHuntState.LocalForsakenActiveRemaining = 0f;
                if (!PropHuntState.IsActiveHunt)
                {
                    PropHuntState.LocalForsakenCharge = 0f;
                }

                return;
            }

            if (PropHuntState.LocalForsakenActiveRemaining > 0f)
            {
                PropHuntState.LocalForsakenActiveRemaining = Mathf.Max(0f, PropHuntState.LocalForsakenActiveRemaining - dt);
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead() || !PropHuntState.IsAlive(local) || PropHuntState.IsPlayerPetrified(local))
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(local);
            if (PropHuntState.LocalForsakenActiveRemaining <= 0f)
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                if (role == PlayerRole.Hider)
                {
                    float hiderRate = balance != null ? balance.ForsakenHiderNearChargePerSec : 4.0f;
                    Vector3 localPos = local.transform.position;
                    for (int i = 0; i < ScratchClientSeekerPositions.Count; i++)
                    {
                        if ((localPos - ScratchClientSeekerPositions[i]).sqrMagnitude <= PlainSightRadiusSq)
                        {
                            AddLocalForsakenCharge(hiderRate * dt);
                            break;
                        }
                    }
                }
                else if (role == PlayerRole.Seeker)
                {
                    float seekerRate = balance != null ? balance.ForsakenSeekerPassiveChargePerSec : 1.5f;
                    AddLocalForsakenCharge(seekerRate * dt);
                }
            }
        }

        private static void TickClientArenaGadgets(float dt)
        {
            if (PropHuntState.LocalPortalCooldownRemaining > 0f)
            {
                PropHuntState.LocalPortalCooldownRemaining = Mathf.Max(0f, PropHuntState.LocalPortalCooldownRemaining - dt);
            }

            if (_localMeadCooldownRemaining > 0f)
            {
                _localMeadCooldownRemaining = Mathf.Max(0f, _localMeadCooldownRemaining - dt);
            }

            if (PropHuntState.LocalMeadBuffRemaining > 0f)
            {
                PropHuntState.LocalMeadBuffRemaining = Mathf.Max(0f, PropHuntState.LocalMeadBuffRemaining - dt);
                if (PropHuntState.LocalMeadBuffRemaining <= 0f)
                {
                    PropHuntState.LocalMeadBuffLabel = string.Empty;
                    PropHuntState.LocalMeadIsLightfoot = false;
                }
            }

            if (!_arenaGadgetsActive ||
                !PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled ||
                !PropHuntState.IsActiveHunt)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null ||
                local.IsDead() ||
                !PropHuntState.IsAlive(local) ||
                PropHuntState.IsPlayerPetrified(local))
            {
                return;
            }

            PlayerRole role = PropHuntState.GetRole(local);
            if (role != PlayerRole.Hider && role != PlayerRole.Seeker)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float portalCooldown = balance != null ? balance.PortalCooldownSec : PortalCooldownSeconds;
            float arrivalOffsetMeters = balance != null ? balance.PortalArrivalOffsetMeters : 2.2f;
            float meadCooldown = balance != null ? balance.MeadCooldownSec : MeadCooldownSeconds;

            Vector3 pos = local.transform.position;

            // Bifrost Portals (1.6m trigger, offset arrival away from exit portal so [F]-locked props never auto-rewarp)
            if (PropHuntState.LocalPortalCooldownRemaining <= 0f &&
                !CharacterSnapshotService.IsWarpHoldActive &&
                _portalAPos.sqrMagnitude > 1f &&
                _portalBPos.sqrMagnitude > 1f)
            {
                bool nearA = Mathf.Abs(pos.y - _portalAPos.y) <= 2.2f &&
                             HorizontalDistSq(pos, _portalAPos) <= PortalTriggerRadiusSq;
                bool nearB = !nearA &&
                             Mathf.Abs(pos.y - _portalBPos.y) <= 2.2f &&
                             HorizontalDistSq(pos, _portalBPos) <= PortalTriggerRadiusSq;

                if (nearA || nearB)
                {
                    Vector3 entryPortal = nearA ? _portalAPos : _portalBPos;
                    Vector3 exitPortal = nearA ? _portalBPos : _portalAPos;
                    Vector3 offsetDir = PropHuntState.ArenaOrigin - exitPortal;
                    offsetDir.y = 0f;
                    if (offsetDir.sqrMagnitude < 0.01f)
                    {
                        offsetDir = entryPortal - exitPortal;
                        offsetDir.y = 0f;
                    }

                    if (offsetDir.sqrMagnitude < 0.01f)
                    {
                        offsetDir = Vector3.forward;
                    }

                    offsetDir.Normalize();
                    float clampedOffset = Mathf.Clamp(arrivalOffsetMeters, 1.5f, 5.0f);
                    Vector3 destination = exitPortal + offsetDir * clampedOffset + Vector3.up * 0.25f;

                    // Keep arrival clamped safely within the arena perimeter
                    Vector3 fromOrigin = destination - PropHuntState.ArenaOrigin;
                    fromOrigin.y = 0f;
                    float maxArrivalDist = Mathf.Max(6f, _activeArenaBotRadius * 0.90f);
                    if (fromOrigin.sqrMagnitude > maxArrivalDist * maxArrivalDist)
                    {
                        fromOrigin = fromOrigin.normalized * maxArrivalDist;
                        destination = new Vector3(
                            PropHuntState.ArenaOrigin.x + fromOrigin.x,
                            destination.y,
                            PropHuntState.ArenaOrigin.z + fromOrigin.z);
                    }

                    PropHuntState.LocalPortalCooldownRemaining = portalCooldown;
                    PropOrbitCameraPatches.ForceUnlockPositionForPull(local);
                    CharacterSnapshotService.WarpPlayerImmediate(local, destination, local.transform.rotation);
                    local.Message(MessageHud.MessageType.TopLeft, $"Bifrost Portal Warp! ({portalCooldown:0}s cooldown)", 0, null, false);

                    if (ZNet.instance != null && ZNet.instance.IsServer())
                    {
                        HandlePortalWarpServer(0L, isServerLocal: true);
                    }
                    else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
                    {
                        var pkg = new ZPackage();
                        pkg.Write(ClientPortalWarpOpCode);
                        _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
                    }
                }
            }

            // Fermenter Mead Taps (server-validated, shared 3D sfx_potion_health_medium broadcast)
            if (_localMeadCooldownRemaining <= 0f && ActiveFermenterPositions.Count > 0)
            {
                for (int i = 0; i < ActiveFermenterPositions.Count; i++)
                {
                    Vector3 fermPos = ActiveFermenterPositions[i];
                    if (Mathf.Abs(pos.y - fermPos.y) <= 2.2f &&
                        HorizontalDistSq(pos, fermPos) <= FermenterTriggerRadiusSq)
                    {
                        _localMeadCooldownRemaining = Mathf.Min(1.5f, meadCooldown);
                        if (ZNet.instance != null && ZNet.instance.IsServer())
                        {
                            HandleMeadSipServer(0L, isServerLocal: true, fermPos);
                        }
                        else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
                        {
                            var pkg = new ZPackage();
                            pkg.Write(ClientMeadSipOpCode);
                            pkg.Write(fermPos);
                            _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
                        }

                        break;
                    }
                }
            }
        }

        private static void TickOdinRavensServer(float dt)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntConfig.EffectiveOdinRavensEnabled ||
                !PropHuntState.CurrentMode.IsCompetitive())
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float campRadius = balance != null ? balance.MuninCampRadiusMeters : 2.5f;
            float campRadiusSq = campRadius * campRadius;
            float visitDurationSec = balance != null ? balance.MuninVisitDurationSec : RavenVisitDurationSec;
            float survivalBonus = balance != null ? balance.MuninSurvivalScoreBonus : MuninSurvivalScoreBonus;

            float thresholdSec = Mathf.Max(5f, PropHuntConfig.EffectiveMuninCampThresholdSeconds);
            float now = Time.realtimeSinceStartup;
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p.IsDisconnected || !p.Alive || p.IsFrozen || p.Role != PlayerRole.Hider)
                {
                    ServerMuninStateByPlayerId.Remove(p.PlayerId);
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(p, out ZDO zdo, out Vector3 pos))
                {
                    continue;
                }

                float currentHp = zdo.GetFloat(ZDOVars.s_health, 100f);
                if (!ServerMuninStateByPlayerId.TryGetValue(p.PlayerId, out MuninCampState state))
                {
                    state = new MuninCampState
                    {
                        AnchorPos = pos,
                        StationarySeconds = 0f,
                        MuninSurviveUntil = 0f,
                        HealthAtMuninSpawn = currentHp,
                        HasAnchor = true
                    };
                    ServerMuninStateByPlayerId[p.PlayerId] = state;
                    continue;
                }

                if (state.MuninSurviveUntil > 0f)
                {
                    if (currentHp < state.HealthAtMuninSpawn - 0.5f)
                    {
                        state.MuninSurviveUntil = 0f;
                    }
                    else if (now >= state.MuninSurviveUntil)
                    {
                        state.MuninSurviveUntil = 0f;
                        SessionEngine.AddSurvivalScoreBonus(p.PlayerId, survivalBonus);
                        ServerBonusSmokeChargesByPlayerId.TryGetValue(p.PlayerId, out int curBonus);
                        ServerBonusSmokeChargesByPlayerId[p.PlayerId] = Math.Min(MaxSmokeChargeCap, curBonus + 1);
                        SendModeEventMuninSurvivalReward(p);
                        BroadcastScoreboard();
                    }
                }

                if (!state.HasAnchor)
                {
                    state.AnchorPos = pos;
                    state.StationarySeconds = 0f;
                    state.HasAnchor = true;
                }
                else if ((pos - state.AnchorPos).sqrMagnitude <= campRadiusSq)
                {
                    state.StationarySeconds += dt;
                    if (state.StationarySeconds >= thresholdSec)
                    {
                        state.StationarySeconds = 0f;
                        state.AnchorPos = pos;
                        state.MuninSurviveUntil = now + visitDurationSec;
                        state.HealthAtMuninSpawn = currentHp;
                        BroadcastModeEventRavenSync(isHugin: false, pos, visitDurationSec);
                        PropHuntBotController.NotifyBotOfTaunt(pos);
                        BroadcastKillFeed("Munin spotted a lingering prop!", showCenterBanner: false);
                    }
                }
                else
                {
                    state.AnchorPos = pos;
                    state.StationarySeconds = 0f;
                }
            }
        }

        private static void HandleLocalRequestHuginBait()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                !PropHuntConfig.EffectiveOdinRavensEnabled)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleHuginBaitServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientHuginBaitOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleHuginBaitServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntConfig.EffectiveOdinRavensEnabled)
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant hider) ||
                hider == null ||
                hider.IsDisconnected ||
                !hider.Alive ||
                hider.IsFrozen ||
                hider.Role != PlayerRole.Hider)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float huginCooldown = balance != null ? balance.HuginBaitCooldownSec : HuginBaitCooldownSec;
            float visitDurationSec = balance != null ? balance.MuninVisitDurationSec : RavenVisitDurationSec;

            float now = Time.realtimeSinceStartup;
            if (ServerLastHuginBaitTimeByPlayerId.TryGetValue(hider.PlayerId, out float lastBaitTime) &&
                now - lastBaitTime < huginCooldown)
            {
                return;
            }

            if (!PropHuntBotController.TryGetLatestDecoyPositionForOwner(hider.PlayerId, out Vector3 decoyPos))
            {
                return;
            }

            ServerLastHuginBaitTimeByPlayerId[hider.PlayerId] = now;
            BroadcastModeEventRavenSync(isHugin: true, decoyPos, visitDurationSec);
            PropHuntBotController.NotifyBotOfTaunt(decoyPos);
        }

        private static void HandleLocalRequestForsakenSurge()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                !PropHuntConfig.EffectiveForsakenSurgesEnabled)
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null ||
                local.IsDead() ||
                !PropHuntState.IsAlive(local) ||
                PropHuntState.IsPlayerPetrified(local) ||
                PropHuntState.LocalForsakenCharge < PropHuntState.ForsakenReadyThreshold ||
                PropHuntState.LocalForsakenActiveRemaining > 0f)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastLocalForsakenRequestTime < 0.35f)
            {
                return;
            }

            _lastLocalForsakenRequestTime = now;

            if (ZNet.instance.IsServer())
            {
                HandleForsakenSurgeServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientForsakenSurgeOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleForsakenSurgeServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntConfig.EffectiveForsakenSurgesEnabled)
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant p) ||
                p == null ||
                p.IsDisconnected ||
                !p.Alive ||
                p.IsFrozen ||
                (p.Role != PlayerRole.Hider && p.Role != PlayerRole.Seeker))
            {
                return;
            }

            float duration = Mathf.Max(2f, PropHuntConfig.EffectiveForsakenSurgeDurationSeconds);
            float now = Time.realtimeSinceStartup;
            float minServerCooldown = duration + 4f;
            if (ServerLastForsakenSurgeTimeByPlayerId.TryGetValue(p.PlayerId, out float lastSurge) &&
                now - lastSurge < minServerCooldown)
            {
                return;
            }

            ServerLastForsakenSurgeTimeByPlayerId[p.PlayerId] = now;
            SendModeEventForsakenSurgeGranted(p, duration);
            string powerTitle = p.Role == PlayerRole.Seeker ? "BONEMASS'S RESOLVE!" : "EIKTHYR'S BOLT!";
            BroadcastKillFeed($"{p.PlayerName} unleashed {powerTitle}", showCenterBanner: false);
        }

        private static void HandlePortalWarpServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !_arenaGadgetsActive ||
                !PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant p, out Vector3 playerPos) ||
                p == null ||
                p.IsDisconnected ||
                !p.Alive ||
                p.IsFrozen ||
                (p.Role != PlayerRole.Hider && p.Role != PlayerRole.Seeker))
            {
                return;
            }

            bool nearPortalA = _portalAPos.sqrMagnitude > 1f &&
                               Mathf.Abs(playerPos.y - _portalAPos.y) <= 3.5f &&
                               HorizontalDistSq(playerPos, _portalAPos) <= PortalServerValidateRadiusSq;
            bool nearPortalB = _portalBPos.sqrMagnitude > 1f &&
                               Mathf.Abs(playerPos.y - _portalBPos.y) <= 3.5f &&
                               HorizontalDistSq(playerPos, _portalBPos) <= PortalServerValidateRadiusSq;
            if (!nearPortalA && !nearPortalB)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float portalCooldown = balance != null ? balance.PortalCooldownSec : PortalCooldownSeconds;

            long peerKey = isServerLocal ? 0L : senderPeerUid;
            float now = Time.realtimeSinceStartup;
            if (ServerLastPortalWarpTimeByPeer.TryGetValue(peerKey, out float prevWarp) &&
                now - prevWarp < portalCooldown * 0.75f)
            {
                return;
            }

            ServerLastPortalWarpTimeByPeer[peerKey] = now;

            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventPortalWarp);
            pkg.Write(_portalAPos);
            pkg.Write(_portalBPos);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void HandleMeadSipServer(long senderPeerUid, bool isServerLocal, Vector3 requestedPos)
        {
            _ = requestedPos;
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !_arenaGadgetsActive ||
                !PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled ||
                ActiveFermenterPositions.Count == 0)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant p, out Vector3 playerPos) ||
                p == null ||
                p.IsDisconnected ||
                !p.Alive ||
                p.IsFrozen ||
                (p.Role != PlayerRole.Hider && p.Role != PlayerRole.Seeker))
            {
                return;
            }

            bool nearFermenter = false;
            Vector3 matchedFermenterPos = Vector3.zero;
            for (int i = 0; i < ActiveFermenterPositions.Count; i++)
            {
                Vector3 fermPos = ActiveFermenterPositions[i];
                if (Mathf.Abs(playerPos.y - fermPos.y) <= 3.5f &&
                    HorizontalDistSq(playerPos, fermPos) <= FermenterServerValidateRadiusSq)
                {
                    nearFermenter = true;
                    matchedFermenterPos = fermPos;
                    break;
                }
            }

            if (!nearFermenter)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float meadCooldown = balance != null ? balance.MeadCooldownSec : MeadCooldownSeconds;
            float meadDuration = balance != null ? balance.MeadBuffDurationSec : MeadBuffDurationSeconds;

            long peerKey = isServerLocal ? 0L : senderPeerUid;
            float now = Time.realtimeSinceStartup;
            if (ServerLastMeadSipTimeByPeer.TryGetValue(peerKey, out float prevSip) &&
                now - prevSip < meadCooldown * 0.75f)
            {
                return;
            }

            ServerLastMeadSipTimeByPeer[peerKey] = now;

            bool isLightfoot = !ServerNextMeadLightfootByPlayerId.TryGetValue(p.PlayerId, out bool nextLight) || nextLight;
            ServerNextMeadLightfootByPlayerId[p.PlayerId] = !isLightfoot;

            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventMeadSip);
            pkg.Write(p.PlayerId);
            pkg.Write(matchedFermenterPos);
            pkg.Write(isLightfoot);
            pkg.Write(meadDuration);
            pkg.Write(meadCooldown);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        // -----------------------------------------------------------------
        // v1.5.0 Guess Who Mode Server & Client Helpers
        // -----------------------------------------------------------------

        private static void ClearGuessWhoRoundServer()
        {
            bool wasActive = GuessWhoNpcController.IsServerRoundActive;
            GuessWhoNpcController.ResetServer();
            if (wasActive && _rpcModeEvent != null)
            {
                _scratchGuessWhoSyncPkg.Clear();
                _scratchGuessWhoSyncPkg.Write(ModeEventGuessWhoNpcSync);
                _scratchGuessWhoSyncPkg.Write((byte)0);
                BroadcastRpc(_rpcModeEvent, _scratchGuessWhoSyncPkg, HandleModeEventClient);
            }
            else if (!GUIManager.IsHeadless())
            {
                GuessWhoNpcController.ClearClientVisuals();
            }
        }

        private static void BroadcastGuessWhoNpcSyncServer()
        {
            if (_rpcModeEvent == null || !GuessWhoNpcController.IsServerRoundActive)
            {
                return;
            }

            _scratchGuessWhoSyncPkg.Clear();
            _scratchGuessWhoSyncPkg.Write(ModeEventGuessWhoNpcSync);
            GuessWhoNpcController.WriteNpcSyncPackageServer(_scratchGuessWhoSyncPkg);
            BroadcastRpc(_rpcModeEvent, _scratchGuessWhoSyncPkg, HandleModeEventClient);
        }

        private static void BroadcastGuessWhoNpcSnapshotServer(ZPackage snapshotPkg)
        {
            _ = snapshotPkg;
            BroadcastGuessWhoNpcSyncServer();
        }

        private static ZPackage BuildGuessWhoHiderVariantsPackageServer()
        {
            var pkg = new ZPackage();
            pkg.Write(ModeEventGuessWhoHiderVariants);

            ScratchGuessWhoVariantMap.Clear();
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count && ScratchGuessWhoVariantMap.Count < 64; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.IsDisconnected && p.Alive && p.Role == PlayerRole.Hider && p.PlayerId != 0L)
                {
                    ScratchGuessWhoVariantMap[p.PlayerId] = GuessWhoNpcController.GetServerHiderVariant(p.PlayerId);
                }
            }

            pkg.Write(ScratchGuessWhoVariantMap.Count);
            foreach (KeyValuePair<long, byte> kv in ScratchGuessWhoVariantMap)
            {
                pkg.Write(kv.Key);
                pkg.Write(kv.Value);
            }

            return pkg;
        }

        private static void BroadcastGuessWhoHiderVariantsServer()
        {
            if (_rpcModeEvent == null ||
                PropHuntState.CurrentMode != MatchMode.GuessWho ||
                !GuessWhoNpcController.IsServerRoundActive)
            {
                return;
            }

            ZPackage pkg = BuildGuessWhoHiderVariantsPackageServer();
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void ShowNoActiveDecoyMirageToast()
        {
            string decoyKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.DecoyDropKey, KeyCode.X);
            PropHuntHud.ShowCenterNotification($"Drop a Decoy Clone [{decoyKeyLabel}] first to Mirage Swap!");
        }

        private static void HandleLocalRequestMirageSwap()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                !PropHuntConfig.EffectiveMirageDecoySwapEnabled)
            {
                return;
            }

            if (!PropHuntHud.IsLocalDecoyCloneActive)
            {
                ShowNoActiveDecoyMirageToast();
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleMirageSwapServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientMirageSwapOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleMirageSwapServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntConfig.EffectiveMirageDecoySwapEnabled ||
                ZDOMan.instance == null)
            {
                return;
            }

            if (!TryResolveParticipantFromSender(senderPeerUid, isServerLocal, out MatchParticipant hider) ||
                hider == null ||
                hider.IsDisconnected ||
                !hider.Alive ||
                hider.IsFrozen ||
                hider.Role != PlayerRole.Hider)
            {
                return;
            }

            if (!TryGetParticipantZdoAndPosition(hider, out ZDO hiderZdo, out Vector3 hiderPos))
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float cooldownSec = balance != null ? balance.MirageSwapCooldownSec : 18.0f;
            float now = Time.realtimeSinceStartup;
            if (ServerLastMirageSwapTimeByPlayerId.TryGetValue(hider.PlayerId, out float lastSwap) &&
                now - lastSwap < cooldownSec * 0.85f)
            {
                return;
            }

            if (!PropHuntBotController.TryGetLatestDecoyInfoForOwner(hider.PlayerId, out ZDOID decoyZdoId, out Vector3 decoyPos) ||
                decoyZdoId.IsNone())
            {
                SendModeEventDecoyState(hider, hasActiveDecoy: false, reason: DecoyStateReasonNoDecoyForMirage);
                return;
            }

            ZDO decoyZdo = ZDOMan.instance.GetZDO(decoyZdoId);
            if (decoyZdo == null || !decoyZdo.IsValid())
            {
                PropHuntBotController.UnregisterDecoyForBots(decoyZdoId);
                SendModeEventDecoyState(hider, hasActiveDecoy: false, reason: DecoyStateReasonNoDecoyForMirage);
                return;
            }

            decoyPos = decoyZdo.GetPosition();
            if ((decoyPos - hiderPos).sqrMagnitude > MirageSwapMaxRangeMeters * MirageSwapMaxRangeMeters)
            {
                return;
            }

            float hiderYaw = hiderZdo != null
                ? hiderZdo.GetFloat(PropHuntState.HashLockedYaw, hiderZdo.GetRotation().eulerAngles.y)
                : 0f;
            float decoyYaw = decoyZdo.GetRotation().eulerAngles.y;

            // Atomically relocate decoy clone to Hider's prior spot
            decoyZdo.SetOwner(ZDOMan.GetSessionID());
            decoyZdo.SetPosition(hiderPos);
            decoyZdo.SetRotation(Quaternion.Euler(0f, hiderYaw, 0f));
            if (ZNetScene.instance != null)
            {
                GameObject decoyInst = ZNetScene.instance.FindInstance(decoyZdoId);
                if (decoyInst != null)
                {
                    decoyInst.transform.SetPositionAndRotation(hiderPos, Quaternion.Euler(0f, hiderYaw, 0f));
                }
            }

            PropHuntBotController.UpdateTrackedDecoyPosition(decoyZdoId, hiderPos);
            ServerLastMirageSwapTimeByPlayerId[hider.PlayerId] = now;

            if (_rpcModeEvent == null)
            {
                return;
            }

            string propPrefabName = string.Empty;
            int disguiseHash = hiderZdo != null ? hiderZdo.GetInt(PropHuntState.HashDisguiseHash, 0) : 0;
            if (disguiseHash == 0 && decoyZdo != null)
            {
                disguiseHash = decoyZdo.GetPrefab();
            }

            if (disguiseHash != 0 &&
                PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry propEntry) &&
                propEntry != null &&
                !string.IsNullOrEmpty(propEntry.PrefabName))
            {
                propPrefabName = propEntry.PrefabName;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventMirageSwap);
            pkg.Write(hider.PlayerId);
            pkg.Write(decoyPos);
            pkg.Write(decoyYaw);
            pkg.Write(hiderPos);
            pkg.Write(cooldownSec);
            pkg.Write(propPrefabName);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void HandleLocalRingWardBell()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                !PropHuntConfig.EffectiveWardBellEnabled)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleWardBellRingServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientWardBellRingOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleWardBellRingServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                !PropHuntConfig.EffectiveWardBellEnabled)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant seeker, out Vector3 seekerPos) ||
                seeker == null ||
                seeker.IsDisconnected ||
                !seeker.Alive ||
                seeker.Role != PlayerRole.Seeker)
            {
                return;
            }

            Vector3 bellPos = SkyArenaManager.ArenaOrigin;
            if (HorizontalDistSq(seekerPos, bellPos) > WardBellInteractMaxRangeSq)
            {
                return;
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float cooldownSec = balance != null ? balance.WardBellCooldownSec : 35.0f;
            float radiusMeters = balance != null ? balance.WardBellRadiusMeters : 11.0f;
            float forsakenGrant = balance != null ? balance.WardBellForsakenGrant : 35.0f;
            float radiusSq = radiusMeters * radiusMeters;

            float now = Time.realtimeSinceStartup;
            if (now < _serverWardBellReadyTime)
            {
                return;
            }

            _serverWardBellReadyTime = now + cooldownSec;
            ScratchWardBellShiverPositions.Clear();

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p.IsDisconnected || !p.Alive || p.IsFrozen || p.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(p, out _, out Vector3 hiderPos))
                {
                    continue;
                }

                if (HorizontalDistSq(hiderPos, bellPos) <= radiusSq &&
                    Mathf.Abs(hiderPos.y - bellPos.y) <= 5.0f)
                {
                    ScratchWardBellShiverPositions.Add(hiderPos);
                    if (forsakenGrant > 0f)
                    {
                        SendModeEventForsakenChargeBonus(p, forsakenGrant);
                    }
                }
            }

            IReadOnlyList<PropHuntBotController.BotHiderAgent> hiderBots = PropHuntBotController.ServerHiderAgents;
            for (int i = 0; i < hiderBots.Count; i++)
            {
                PropHuntBotController.BotHiderAgent hbot = hiderBots[i];
                if (hbot == null || !hbot.Alive || hbot.IsPetrified)
                {
                    continue;
                }

                if (HorizontalDistSq(hbot.Position, bellPos) <= radiusSq &&
                    Mathf.Abs(hbot.Position.y - bellPos.y) <= 5.0f)
                {
                    ScratchWardBellShiverPositions.Add(hbot.Position);
                }
            }

            if (_rpcModeEvent != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ModeEventWardBellRing);
                pkg.Write(bellPos);
                pkg.Write(cooldownSec);
                int count = Math.Min(ScratchWardBellShiverPositions.Count, 16);
                pkg.Write(count);
                for (int i = 0; i < count; i++)
                {
                    pkg.Write(ScratchWardBellShiverPositions[i]);
                }

                BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
            }

            BroadcastKillFeed(
                $"{seeker.PlayerName} rang the Dvergr Ward Bell! ({ScratchWardBellShiverPositions.Count} prop(s) rattled)",
                showCenterBanner: false);
        }

        private static void SendGuessWhoHiderTasksServer(MatchParticipant hider)
        {
            if (_rpcModeEvent == null || hider == null || hider.Role != PlayerRole.Hider)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventGuessWhoHiderTasks);
            GuessWhoNpcController.WriteHiderTasksPackageServer(pkg, hider.PlayerId);

            if (hider.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(hider.PeerUid, pkg);
            }
        }

        private static void SendGuessWhoBodySwapGrantServer(MatchParticipant hider, Vector3 newPos, byte newVariantId, float cooldownSec)
        {
            if (_rpcModeEvent == null || hider == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventGuessWhoBodySwapGrant);
            pkg.Write(newPos);
            pkg.Write(newVariantId);
            pkg.Write(cooldownSec);

            if (hider.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(hider.PeerUid, pkg);
            }
        }

        private static void SendGuessWhoTaskRewardServer(MatchParticipant hider, int completedCount, int totalCount, float bonusScore)
        {
            if (_rpcModeEvent == null || hider == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventGuessWhoTaskReward);
            pkg.Write(completedCount);
            pkg.Write(totalCount);
            pkg.Write(bonusScore);

            if (hider.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(hider.PeerUid, pkg);
            }
        }

        private static void HandleLocalRequestGuessWhoSwap()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsRoundActive ||
                PropHuntState.CurrentMode != MatchMode.GuessWho)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleGuessWhoBodySwapServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientGuessWhoBodySwapOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleLocalRequestGuessWhoTask()
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                PropHuntState.CurrentMode != MatchMode.GuessWho)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleGuessWhoTaskCompleteServer(0L, isServerLocal: true);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientGuessWhoTaskCompleteOpCode);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleLocalHitGuessWhoNpc(byte npcId)
        {
            if (ZNet.instance == null ||
                !PropHuntState.IsActiveHunt ||
                PropHuntState.CurrentMode != MatchMode.GuessWho)
            {
                return;
            }

            if (ZNet.instance.IsServer())
            {
                HandleGuessWhoNpcHitServer(0L, isServerLocal: true, npcId);
            }
            else if (_rpcMatchState != null && ZRoutedRpc.instance != null)
            {
                var pkg = new ZPackage();
                pkg.Write(ClientGuessWhoNpcHitOpCode);
                pkg.Write(npcId);
                _rpcMatchState.SendPackage(ZRoutedRpc.instance.GetServerPeerID(), pkg);
            }
        }

        private static void HandleGuessWhoBodySwapServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                !PropHuntState.IsRoundActive ||
                PropHuntState.CurrentMode != MatchMode.GuessWho ||
                !GuessWhoNpcController.IsServerRoundActive)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant hider, out Vector3 hiderPos) ||
                hider == null ||
                hider.IsDisconnected ||
                !hider.Alive ||
                hider.IsFrozen ||
                hider.Role != PlayerRole.Hider)
            {
                return;
            }

            if (GuessWhoNpcController.TryHandleBodySwapServer(
                    hider.PlayerId,
                    hiderPos,
                    Time.realtimeSinceStartup,
                    out _,
                    out Vector3 newHiderPos,
                    out byte newVariantId,
                    out _))
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                float cooldownSec = balance != null ? balance.GuessWhoBodySwapCooldownSec : 4.0f;
                SendGuessWhoBodySwapGrantServer(hider, newHiderPos, newVariantId, cooldownSec);
                BroadcastGuessWhoNpcSyncServer();
                BroadcastGuessWhoHiderVariantsServer();
            }
        }

        private static void HandleGuessWhoTaskCompleteServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                PropHuntState.CurrentMode != MatchMode.GuessWho ||
                !GuessWhoNpcController.IsServerRoundActive)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant hider, out Vector3 hiderPos) ||
                hider == null ||
                hider.IsDisconnected ||
                !hider.Alive ||
                hider.IsFrozen ||
                hider.Role != PlayerRole.Hider)
            {
                return;
            }

            if (GuessWhoNpcController.TryHandleTaskInteractServer(
                    hider.PlayerId,
                    hiderPos,
                    out int completedCount,
                    out int totalCount))
            {
                PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
                float bonusScore = balance != null ? balance.GuessWhoTaskScoreBonus : 30f;

                SessionEngine.RecordGuessWhoTaskCompleted(hider.PlayerId, bonusScore);
                ServerBonusSmokeChargesByPlayerId.TryGetValue(hider.PlayerId, out int curBonus);
                ServerBonusSmokeChargesByPlayerId[hider.PlayerId] = Math.Min(MaxSmokeChargeCap, curBonus + 1);

                SendGuessWhoHiderTasksServer(hider);
                SendGuessWhoTaskRewardServer(hider, completedCount, totalCount, bonusScore);
                BroadcastScoreboard();
            }
        }

        private static void HandleGuessWhoNpcHitServer(long senderPeerUid, bool isServerLocal, byte npcId)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt ||
                PropHuntState.CurrentMode != MatchMode.GuessWho ||
                !GuessWhoNpcController.IsServerRoundActive)
            {
                return;
            }

            if (!TryResolveParticipantAndPositionFromSender(senderPeerUid, isServerLocal, out MatchParticipant seeker, out Vector3 seekerPos) ||
                seeker == null ||
                seeker.IsDisconnected ||
                !seeker.Alive ||
                seeker.Role != PlayerRole.Seeker)
            {
                return;
            }

            if (GuessWhoNpcController.TryHandleSeekerNpcHitServer(
                    npcId,
                    seekerPos,
                    Time.realtimeSinceStartup,
                    out int startledCount))
            {
                BroadcastGuessWhoNpcSyncServer();
                if (startledCount > 0)
                {
                    BroadcastKillFeed($"{seeker.PlayerName} struck an innocent villager! ({startledCount} startled)", showCenterBanner: false);
                }
            }
        }

        private static void BroadcastModeEventRavenSync(bool isHugin, Vector3 pos, float duration)
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventRavenSync);
            pkg.Write(isHugin);
            pkg.Write(pos);
            pkg.Write(duration);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static ZPackage BuildArenaGadgetsPackage(bool active, Vector3 portalA, Vector3 portalB, List<Vector3> fermenters)
        {
            var pkg = new ZPackage();
            pkg.Write(ModeEventArenaGadgetsSync);
            pkg.Write(active);
            pkg.Write(portalA);
            pkg.Write(portalB);
            int count = active && fermenters != null ? fermenters.Count : 0;
            pkg.Write(count);
            for (int i = 0; i < count; i++)
            {
                pkg.Write(fermenters[i]);
            }

            return pkg;
        }

        private static void BroadcastArenaGadgetsSyncServer(bool active, Vector3 portalA, Vector3 portalB, List<Vector3> fermenters)
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            ZPackage pkg = BuildArenaGadgetsPackage(active, portalA, portalB, fermenters);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void ClearArenaGadgetsServer()
        {
            bool wasActive = _arenaGadgetsActive;
            _arenaGadgetsActive = false;
            _portalAPos = Vector3.zero;
            _portalBPos = Vector3.zero;
            ActiveFermenterPositions.Clear();
            PropHuntBotController.SetActiveArenaGadgetsServer(false, Vector3.zero, Vector3.zero, null);
            if (wasActive)
            {
                BroadcastArenaGadgetsSyncServer(false, Vector3.zero, Vector3.zero, null);
            }
            else if (!GUIManager.IsHeadless())
            {
                SkyArenaManager.ClearArenaGadgetVisuals();
                PropHuntTacticalRadar.ClearRoundMarkers();
            }
        }

        private static void SendModeEventForsakenSurgeGranted(MatchParticipant target, float durationSeconds)
        {
            if (_rpcModeEvent == null || target == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventForsakenSurgeGranted);
            pkg.Write(durationSeconds);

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

        private static void SendModeEventMuninSurvivalReward(MatchParticipant target)
        {
            if (_rpcModeEvent == null || target == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventMuninSurvivalReward);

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

        private static void SendModeEventForsakenChargeBonus(MatchParticipant target, float delta)
        {
            if (_rpcModeEvent == null || target == null || delta <= 0f || !PropHuntConfig.EffectiveForsakenSurgesEnabled)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventForsakenChargeBonus);
            pkg.Write(delta);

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

        private static float HorizontalDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static void PlayGuardedLocalSfx(Vector3 worldPos, string prefabName, float lifetimeSeconds)
        {
            PlayGuardedLocalSfxWithFallback(worldPos, prefabName, null, lifetimeSeconds);
        }

        private static void PlayGuardedLocalSfxWithFallback(
            Vector3 worldPos,
            string primaryPrefabName,
            string fallbackPrefabName,
            float lifetimeSeconds)
        {
            if (GUIManager.IsHeadless() || ZNetScene.instance == null)
            {
                return;
            }

            GameObject prefab = !string.IsNullOrEmpty(primaryPrefabName)
                ? ZNetScene.instance.GetPrefab(primaryPrefabName)
                : null;
            if (prefab == null && !string.IsNullOrEmpty(fallbackPrefabName))
            {
                prefab = ZNetScene.instance.GetPrefab(fallbackPrefabName);
            }

            if (prefab == null || prefab.GetComponent<ZNetView>() != null)
            {
                return;
            }

            GameObject instance = null;
            ZNetView.m_forceDisableInit = true;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab, worldPos, Quaternion.identity);
            }
            finally
            {
                ZNetView.m_forceDisableInit = false;
            }

            if (instance != null)
            {
                UnityEngine.Object.Destroy(instance, Mathf.Clamp(lifetimeSeconds, 3f, 5f));
            }
        }

        private static void HealParticipantServer(MatchParticipant participant, float healAmount)
        {
            if (participant == null || healAmount <= 0f || ZNet.instance == null)
            {
                return;
            }

            if (participant.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && !Player.m_localPlayer.IsDead())
                {
                    Player.m_localPlayer.Heal(healAmount, true);
                }

                return;
            }

            ZNetPeer peer = ZNet.instance.GetPeer(participant.PeerUid);
            if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone() || ZNetScene.instance == null)
            {
                return;
            }

            GameObject go = ZNetScene.instance.FindInstance(peer.m_characterID);
            Character ch = go != null ? go.GetComponent<Character>() : null;
            if (ch != null && !ch.IsDead())
            {
                ch.Heal(healAmount, true);
            }
        }

        private static void DamageParticipantLightningServer(MatchParticipant participant, Vector3 pos, Vector3 center, float damage)
        {
            if (participant == null || damage <= 0f || ZNet.instance == null)
            {
                return;
            }

            Vector3 dir = center - pos;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.up;

            var hit = new HitData();
            hit.m_damage.m_lightning = damage;
            hit.m_point = pos + Vector3.up * 0.5f;
            hit.m_dir = dir;

            if (participant.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && !Player.m_localPlayer.IsDead())
                {
                    Player.m_localPlayer.Damage(hit);
                }

                return;
            }

            ZNetPeer peer = ZNet.instance.GetPeer(participant.PeerUid);
            if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone() || ZNetScene.instance == null)
            {
                return;
            }

            GameObject go = ZNetScene.instance.FindInstance(peer.m_characterID);
            Character ch = go != null ? go.GetComponent<Character>() : null;
            if (ch != null && !ch.IsDead())
            {
                ch.Damage(hit);
            }
        }

        private static void HandleJoinSpectatorServer(long senderPeerUid, bool isServerLocal)
        {
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                !PropHuntState.IsInMatch ||
                PropHuntState.CurrentPhase == PropHuntPhase.Reset)
            {
                return;
            }

            long peerUid;
            long playerId;
            string playerName;

            if (isServerLocal)
            {
                if (GUIManager.IsHeadless() || Player.m_localPlayer == null || Player.m_localPlayer.IsDead())
                {
                    return;
                }

                peerUid = 0L;
                playerId = Player.m_localPlayer.GetPlayerID();
                playerName = Player.m_localPlayer.GetPlayerName() ?? "Host";
            }
            else
            {
                ZNetPeer peer = ZNet.instance.GetPeer(senderPeerUid);
                if (peer == null || !peer.IsReady() || peer.m_characterID.IsNone())
                {
                    return;
                }

                peerUid = peer.m_uid;
                playerId = ResolvePeerPlayerId(peer);
                playerName = peer.m_playerName ?? $"Player_{peer.m_uid}";
            }

            if (!SessionEngine.AddLateSpectator(peerUid, playerId, playerName))
            {
                return;
            }

            _roleCsvDirty = true;
            BroadcastMatchState();
            BroadcastScoreboard();

            MatchParticipant spectator = SessionEngine.FindParticipant(playerId, peerUid, playerName);
            if (spectator != null)
            {
                Vector3 targetPos = PropHuntState.HiderSpawnPos.sqrMagnitude > 1f
                    ? PropHuntState.HiderSpawnPos + Vector3.up * 4.0f
                    : PropHuntState.ArenaOrigin + Vector3.up * 6.0f;
                Quaternion targetRot = Quaternion.LookRotation(
                    (PropHuntState.ArenaOrigin - targetPos).sqrMagnitude > 0.01f
                        ? new Vector3(PropHuntState.ArenaOrigin.x - targetPos.x, 0f, PropHuntState.ArenaOrigin.z - targetPos.z).normalized
                        : Vector3.forward);
                SendArenaWarpToParticipant(spectator, targetPos, targetRot, true, false);
            }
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
                abilityType == ClutchAbilityType.SmokePuff &&
                ServerBonusSmokeChargesByPlayerId.TryGetValue(participant.PlayerId, out int bonusSmokes) &&
                bonusSmokes > 0)
            {
                ServerBonusSmokeChargesByPlayerId[participant.PlayerId] = bonusSmokes - 1;
                chargeConsumed = true;
            }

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
                ZDOID decoyZdoId = SkyArenaManager.SpawnHiderCloneDecoyServer(prefabHash, worldPos, safeYaw, 1f, participant.PlayerId);
                PropHuntBotController.RegisterDecoyForBots(decoyZdoId, worldPos, participant.PlayerId);
            }
            else if (abilityType == ClutchAbilityType.SmokePuff)
            {
                BroadcastSmokePuffVfxServer(worldPos);
            }
        }

        private static void BroadcastSmokePuffVfxServer(Vector3 worldPos)
        {
            if (_rpcClutchAbility == null)
            {
                return;
            }

            var outPkg = new ZPackage();
            outPkg.Write((int)ClutchAbilityType.SmokePuff);
            outPkg.Write(worldPos);
            BroadcastRpc(_rpcClutchAbility, outPkg, HandleClutchAbilityClient);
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

            if (LastMapVoteOptionByPeer.TryGetValue(voterKey, out int prevOption) && prevOption == optionIndex)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            if (LastMapVoteTimeByPeer.TryGetValue(voterKey, out float lastVoteTime) &&
                now - lastVoteTime < MapVotePeerCooldownSec)
            {
                return;
            }

            if (SessionEngine.CastMapVote(voterKey, optionIndex))
            {
                LastMapVoteTimeByPeer[voterKey] = now;
                LastMapVoteOptionByPeer[voterKey] = optionIndex;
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

            PropHuntBotController.AppendBotPositions(ScratchSeekerPositions);

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.Alive || p.IsFrozen || p.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (PropHuntState.CurrentMode == MatchMode.TagSwap)
                {
                    SessionEngine.RecordTagSwapHoldTick(p.PlayerId, dt);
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

        private static bool TryGetFirstAliveSeekerPosition(out Vector3 seekerPos)
        {
            seekerPos = Vector3.zero;
            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p.Alive && p.Role == PlayerRole.Seeker && TryGetParticipantZdoAndPosition(p, out _, out seekerPos))
                {
                    return true;
                }
            }

            return false;
        }

        private static void PopulateBotTargetsServer(List<PropHuntBotController.BotTargetInfo> output)
        {
            if (output == null)
            {
                return;
            }

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.Alive || p.IsFrozen || p.Role != PlayerRole.Hider)
                {
                    continue;
                }

                if (TryGetParticipantZdoAndPosition(p, out _, out Vector3 pos))
                {
                    output.Add(new PropHuntBotController.BotTargetInfo
                    {
                        PlayerId = p.PlayerId,
                        PeerUid = p.PeerUid,
                        Position = pos
                    });
                }
            }
        }

        private static void PopulateFrozenHumanHiderPositionsServer(List<Vector3> output)
        {
            if (output == null)
            {
                return;
            }

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (!p.IsDisconnected && p.Alive && p.Role == PlayerRole.Hider && p.IsFrozen &&
                    TryGetParticipantZdoAndPosition(p, out _, out Vector3 pos))
                {
                    output.Add(pos);
                }
            }
        }

        private static void HandleBotMeleeHitHiderServer(
            PropHuntBotController.BotSeekerAgent bot,
            PropHuntBotController.BotTargetInfo target)
        {
            if (bot == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            SendModeEventBotHit(target.PeerUid, target.PlayerId, bot.Position, PropHuntBotController.EffectiveBotMeleeDamage);
        }

        private static void HandleBotMeleeHitHiderBotServer(
            PropHuntBotController.BotSeekerAgent bot,
            int hiderBotId,
            float damage)
        {
            if (bot == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt || hiderBotId <= 0)
            {
                return;
            }

            if (!PropHuntBotController.TryDamageHiderBotServer(hiderBotId, damage, 0L, out bool eliminated, out string propName, out Vector3 botPos))
            {
                return;
            }

            BroadcastHiderBotSyncServer();

            if (eliminated)
            {
                if (PropHuntState.CurrentMode == MatchMode.TagSwap && PropHuntState.IsActiveHunt)
                {
                    PropHuntBotController.ConvertSeekerBotToHiderBotServer(
                        bot.BotId,
                        PropHuntState.HiderSpawnPos,
                        PropHuntState.ArenaOrigin,
                        _activeArenaBotRadius,
                        PropHuntConfig.EffectivePropTierFilter);
                    PropHuntBotController.SpawnReplacementSeekerBotServer(
                        PropHuntState.SeekerSpawnPos,
                        PropHuntState.ArenaOrigin,
                        _activeArenaBotRadius);
                    BroadcastBotSyncServer();
                    BroadcastHiderBotSyncServer();
                    UpdateAliveCountsFromServerParticipants();
                    BroadcastKillFeed($"{bot.DisplayName} tagged AI Hider ({propName})! Roles SWAPPED!", showCenterBanner: false);
                }
                else if (PropHuntState.IsActiveHunt &&
                         (PropHuntState.CurrentMode == MatchMode.Infected || PropHuntConfig.EffectiveInfectedMode))
                {
                    if (PropHuntBotController.ActiveBotCount < 8)
                    {
                        PropHuntBotController.SpawnReplacementSeekerBotServer(
                            botPos.sqrMagnitude > 1f ? botPos : PropHuntState.SeekerSpawnPos,
                            PropHuntState.ArenaOrigin,
                            _activeArenaBotRadius);
                    }

                    PropHuntState.PhaseRemainingSec = Mathf.Min(
                        PropHuntConfig.EffectiveActiveHuntSeconds,
                        PropHuntState.PhaseRemainingSec + 15f);
                    BroadcastBotSyncServer();
                    BroadcastHiderBotSyncServer();
                    UpdateAliveCountsFromServerParticipants();
                    BroadcastKillFeed(
                        $"{bot.DisplayName} infected AI Hider ({propName})! They joined the Seekers! (+15s)",
                        showCenterBanner: false);
                }
                else
                {
                    UpdateAliveCountsFromServerParticipants();
                    BroadcastKillFeed(
                        $"{bot.DisplayName} smashed AI Hider ({propName})! ({PropHuntState.HidersAlive} Hider(s) left)",
                        showCenterBanner: false);
                }

                EvaluateWinConditionsServer();
                if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                {
                    BroadcastMatchState();
                }
            }
            else if (PropHuntState.CurrentMode == MatchMode.FreezeTag &&
                     PropHuntBotController.TryGetServerHiderBot(hiderBotId, out PropHuntBotController.BotHiderAgent maybeFrozen) &&
                     maybeFrozen.IsPetrified)
            {
                BroadcastKillFeed($"{bot.DisplayName} PETRIFIED AI Hider ({propName})!", showCenterBanner: false);
                EvaluateWinConditionsServer();
                if (PropHuntState.CurrentPhase == PropHuntPhase.ActiveHunt)
                {
                    BroadcastMatchState();
                }
            }
        }

        private static void HandleBotMeleeHitGuessWhoNpcServer(
            PropHuntBotController.BotSeekerAgent bot,
            byte npcId,
            Vector3 npcPos)
        {
            _ = npcId;
            _ = npcPos;
            if (bot == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            BroadcastBotSyncServer();
            BroadcastGuessWhoNpcSyncServer();
            BroadcastKillFeed($"{bot.DisplayName} swung at an innocent villager and stumbled!", showCenterBanner: false);
        }

        private static void HandleHiderBotAnkleBiterTackleServer(
            PropHuntBotController.BotHiderAgent hiderBot,
            Vector3 targetSeekerPos)
        {
            if (hiderBot == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            Vector3 forward = targetSeekerPos - hiderBot.Position;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float tackleRadius = balance != null ? balance.TackleHitRadiusMeters : 3.2f;
            float tackleRadiusSq = tackleRadius * tackleRadius;
            float stunSec = Mathf.Max(0.4f, PropHuntConfig.EffectiveAnkleBiterStunSeconds);

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant seeker = participants[i];
                if (!seeker.Alive || seeker.Role != PlayerRole.Seeker)
                {
                    continue;
                }

                if (!TryGetParticipantZdoAndPosition(seeker, out _, out Vector3 seekerPos))
                {
                    continue;
                }

                Vector3 delta = seekerPos - hiderBot.Position;
                delta.y = 0f;
                if (delta.sqrMagnitude <= tackleRadiusSq)
                {
                    Vector3 knockDir = delta.sqrMagnitude > 0.001f ? delta.normalized : forward;
                    SendModeEventAnkleBiterTrip(seeker, knockDir, stunSec);
                }
            }

            PropHuntBotController.ApplyAnkleBiterTripToSeekerBots(hiderBot.Position, forward, stunSec);
            BroadcastSmokePuffVfxServer(hiderBot.Position);
            BroadcastKillFeed($"{hiderBot.DisplayName} ANKLE-BIT a Seeker!", showCenterBanner: false);
        }

        private static void HandleBotPortalWarpServer(Vector3 entryPos, Vector3 exitPos)
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventPortalWarp);
            pkg.Write(entryPos);
            pkg.Write(exitPos);
            BroadcastRpc(_rpcModeEvent, pkg, HandleModeEventClient);
        }

        private static void HandleHiderBotThawedServer(PropHuntBotController.BotHiderAgent thawedBot)
        {
            if (thawedBot == null)
            {
                return;
            }

            BroadcastSmokePuffVfxServer(thawedBot.Position);
            BroadcastHiderBotSyncServer();
            BroadcastKillFeed($"AI Hider ({thawedBot.PropDisplayName}) was THAWED!", showCenterBanner: false);
            BroadcastMatchState();
        }

        private static void HandleBotMeleeHitDecoyServer(
            PropHuntBotController.BotSeekerAgent bot,
            PropHuntBotController.BotDecoyInfo decoy)
        {
            if (bot == null || PropHuntState.CurrentPhase != PropHuntPhase.ActiveHunt)
            {
                return;
            }

            ZDOID resolvedZdoId = decoy.ZdoId;
            if (resolvedZdoId.IsNone() && ZNetScene.instance != null && ZNetScene.instance.m_instances != null)
            {
                float bestDistSq = 1.6f * 1.6f;
                foreach (KeyValuePair<ZDO, ZNetView> kvp in ZNetScene.instance.m_instances)
                {
                    ZDO zdo = kvp.Key;
                    if (zdo == null || !zdo.IsValid() || !PropWhitelist.IsWhitelisted(zdo.GetPrefab()))
                    {
                        continue;
                    }

                    float dSq = (zdo.GetPosition() - decoy.Position).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        resolvedZdoId = zdo.m_uid;
                    }
                }
            }

            long ownerId = decoy.OwnerPlayerId;
            if (!resolvedZdoId.IsNone() && SkyArenaManager.TryDestroyHiderCloneDecoyServer(resolvedZdoId, out long destroyedOwnerId))
            {
                PropHuntBotController.UnregisterDecoyForBots(resolvedZdoId);
                if (destroyedOwnerId != 0L)
                {
                    ownerId = destroyedOwnerId;
                }
            }

            if (ownerId != 0L)
            {
                SessionEngine.RecordDecoyBaited(ownerId);
                if (!PropHuntBotController.TryGetLatestDecoyInfoForOwner(ownerId, out _, out _))
                {
                    MatchParticipant decoyOwner = SessionEngine.FindParticipant(ownerId);
                    SendModeEventDecoyState(decoyOwner, hasActiveDecoy: false, reason: DecoyStateReasonDestroyed);
                }
            }

            BroadcastSmokePuffVfxServer(decoy.Position);
            if (PropHuntConfig.EffectiveBoobyTrapDecoys)
            {
                PropHuntBotController.ApplyBoobyTrapSlowToBot(bot, 1.5f);
                BroadcastKillFeed($"{bot.DisplayName} was slowed by a Booby-Trap Decoy!", showCenterBanner: false);
            }
            else
            {
                BroadcastKillFeed($"{bot.DisplayName} smashed a Decoy Clone!", showCenterBanner: false);
            }
        }

        private static void HandlePracticeMimicRelocatedServer(Vector3 oldPos, Vector3 newPos)
        {
            BroadcastSmokePuffVfxServer(oldPos);
            BroadcastSmokePuffVfxServer(newPos);
            BroadcastTauntToAll(0L, newPos, SessionRng.Next(0, 6), 1.08f);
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

        internal static bool ShouldAutoChainNextRound(
            bool partyHubLegActive,
            int completedRounds,
            int targetRounds,
            bool autoChainRounds,
            bool explicitStopRequested)
        {
            return MatchSessionEngine.ShouldAutoChainNextRound(
                partyHubLegActive,
                completedRounds,
                targetRounds,
                autoChainRounds,
                explicitStopRequested);
        }

        private static IEnumerator AutoChainNextRoundRoutine()
        {
            yield return new WaitForSeconds(AutoChainDelaySec);
            _autoChainRoutine = null;

            bool partyHubChaining = _partyHubLegActive && _partyHubLegCompletedRounds < _partyHubLegTargetRounds;
            if (ZNet.instance == null ||
                !ZNet.instance.IsServer() ||
                !ShouldAutoChainNextRound(
                    _partyHubLegActive,
                    _partyHubLegCompletedRounds,
                    _partyHubLegTargetRounds,
                    PropHuntState.AutoChainRounds,
                    _explicitStopRequested) ||
                PropHuntState.IsInMatch ||
                _isStartingMatch)
            {
                yield break;
            }

            if (partyHubChaining)
            {
                string nextArena = string.IsNullOrWhiteSpace(_partyHubLegArenaOverride) ? null : _partyHubLegArenaOverride;
                if (!StartMatch(nextArena, _partyHubLegMode))
                {
                    ClearPartyHubLegStateAndRestoreConfigServer();
                    PropHuntState.SetCrossModActiveFlag(false);
                }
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
                int configuredHiderBots = effectiveMode.IsCompetitive()
                    ? Mathf.Clamp(PropHuntConfig.EffectiveBotHiderCount, 0, 6)
                    : 0;
                int configuredSeekerBots = effectiveMode.IsCompetitive()
                    ? Mathf.Clamp(PropHuntConfig.EffectiveBotSeekerCount, 0, 4)
                    : 0;
                bool coopSeekerVsBotHiders = MatchSessionEngine.ShouldUseCoopSeekerVsBotHiders(
                    effectiveMode,
                    configuredHiderBots,
                    configuredSeekerBots,
                    incoming.Count,
                    hiderBotsSupportedForMode: true);

                _soloBotMatchActive = effectiveMode.IsCompetitive() && incoming.Count == 1 && !coopSeekerVsBotHiders;
                if (_soloBotMatchActive)
                {
                    Jotunn.Logger.LogInfo("[MatchStateMachine] Solo player started a competitive match; 1 AI Seeker Bot will spawn during ActiveHunt.");
                }
                else if (coopSeekerVsBotHiders)
                {
                    Jotunn.Logger.LogInfo($"[MatchStateMachine] Solo/Co-op Seeker match vs {configuredHiderBots} AI Hider Bot(s).");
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

                // For SkyPlatform builds, pre-load sky arena zones; Grounded/OpenWorld builds scout & load their own target zone.
                bool preLoadSkyZone = !SkyArenaManager.IsOpenWorldArenaName(selectedArena) &&
                                      (PropHuntConfig.IsSkyPlatformPlacementMode || WorldGenerator.instance == null);
                if (preLoadSkyZone)
                {
                    if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                    {
                        ZNet.instance.SetReferencePosition(origin);
                    }

                    SkyArenaManager.PokeArenaZones(origin);

                    float waited = 0f;
                    while (!SkyArenaManager.IsArenaAreaReady(origin) && waited < ZoneReadyTimeoutSec)
                    {
                        if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
                        {
                            ZNet.instance.SetReferencePosition(origin);
                        }

                        SkyArenaManager.PokeArenaZones(origin);
                        waited += Time.deltaTime;
                        yield return null;
                    }
                }

                var buildResult = new SkyArenaManager.ArenaBuildResult();
                yield return SkyArenaManager.BuildArenaServerRoutine(selectedArena, buildResult);

                if (!buildResult.Success)
                {
                    Jotunn.Logger.LogError("[MatchStateMachine] Failed to build arena; aborting match start.");
                    yield break;
                }

                Vector3 builtOrigin = buildResult.Origin;
                Vector3 hiderSpawn = buildResult.HiderSpawn;
                Vector3 seekerSpawn = buildResult.SeekerSpawn;
                BlueprintDefinition builtDef = buildResult.Definition;
                bool isOpenWorldArena = PropHuntState.IsOpenWorldMatch || SkyArenaManager.IsOpenWorldArenaName(selectedArena);
                if (!isOpenWorldArena)
                {
                    hiderSpawn.y = Mathf.Max(hiderSpawn.y, builtOrigin.y + 0.35f);
                    seekerSpawn.y = Mathf.Max(seekerSpawn.y, builtOrigin.y + 0.35f);
                }

                if (coopSeekerVsBotHiders)
                {
                    SessionEngine.AssignAllHumansAsSeekers(incoming);
                }
                else
                {
                    SessionEngine.AssignRoles(
                        incoming,
                        effectiveMode,
                        SessionRng,
                        PropHuntConfig.EffectiveSeekerCountOverride);
                }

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
                PropHuntState.SetCrossModActiveFlag(true);
                ArenaDamagePatches.SuppressActiveVanillaRaidServer();
                PropHuntState.PhaseRemainingSec = effectiveMode.IsPractice()
                    ? Mathf.Min(5f, PropHuntConfig.EffectivePreHideSeconds)
                    : PropHuntConfig.EffectivePreHideSeconds;
                PropHuntState.ArenaOrigin = builtOrigin;
                PropHuntState.HiderSpawnPos = hiderSpawn;
                PropHuntState.SeekerSpawnPos = seekerSpawn;
                PropHuntState.IsOpenWorldMatch = isOpenWorldArena;
                PropHuntState.LastWinningTeam = WinningTeam.Draw;
                PropHuntState.LastRoundSummary = string.Empty;
                _activeArenaBotRadius = isOpenWorldArena
                    ? PropHuntConfig.EffectiveOpenWorldRadius
                    : Mathf.Clamp(Vector3.Distance(hiderSpawn, seekerSpawn) * 0.65f, 16f, 34f);
                if (isOpenWorldArena)
                {
                    PropHuntState.ActiveArenaRadius = _activeArenaBotRadius;
                }

                PropWhitelist.Initialize();
                _winPollTimer = 0f;
                _stateSyncTimer = 0f;
                _decoyTauntTimer = 0f;
                PropHuntBotController.ClearBotsServer();
                BroadcastBotSyncServer();
                ClearOdinStormRingServer();

                if (isOpenWorldArena)
                {
                    PropHuntState.IsStormRingActive = true;
                    PropHuntState.StormRingCenter = builtOrigin;
                    PropHuntState.StormRingRadius = _activeArenaBotRadius;
                    _stormWasActiveThisRound = true;
                    BroadcastStormSyncServer(true, builtOrigin, _activeArenaBotRadius);
                }

                if (PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled &&
                    SkyArenaManager.SelectArenaGadgetPositions(out Vector3 portalA, out Vector3 portalB, out List<Vector3> fermenters))
                {
                    _arenaGadgetsActive = true;
                    _portalAPos = portalA;
                    _portalBPos = portalB;
                    ActiveFermenterPositions.Clear();
                    if (fermenters != null)
                    {
                        ActiveFermenterPositions.AddRange(fermenters);
                    }

                    PropHuntBotController.SetActiveArenaGadgetsServer(true, _portalAPos, _portalBPos, ActiveFermenterPositions);
                    BroadcastArenaGadgetsSyncServer(true, _portalAPos, _portalBPos, ActiveFermenterPositions);
                }
                else
                {
                    ClearArenaGadgetsServer();
                }

                if (configuredHiderBots > 0)
                {
                    if (effectiveMode == MatchMode.GuessWho)
                    {
                        PropHuntBotController.SpawnGuessWhoHiderBotsServer(
                            configuredHiderBots,
                            builtOrigin,
                            _activeArenaBotRadius);
                    }
                    else
                    {
                        PropHuntBotController.SpawnHiderBotsServer(
                            configuredHiderBots,
                            builtOrigin,
                            _activeArenaBotRadius,
                            PropHuntConfig.EffectivePropTierFilter);
                    }

                    BroadcastHiderBotSyncServer();
                }
                else
                {
                    PropHuntBotController.ClearHiderBotsServer();
                    BroadcastHiderBotSyncServer();
                }

                // Hard zero-Hider failsafe: never launch a competitive round with 0 Hiders.
                UpdateAliveCountsFromServerParticipants();
                if (effectiveMode.IsCompetitive() && PropHuntState.HidersAlive <= 0 && SessionEngine.Participants.Count > 0)
                {
                    if (SessionEngine.PromoteFallbackHiderFromSeekers(SessionRng))
                    {
                        _roleCsvDirty = true;
                        UpdateAliveCountsFromServerParticipants();
                    }
                }

                if (effectiveMode == MatchMode.GuessWho)
                {
                    var guessWhoHiderIds = new List<long>(SessionEngine.Participants.Count);
                    IReadOnlyList<MatchParticipant> allForGuessWho = SessionEngine.Participants;
                    for (int i = 0; i < allForGuessWho.Count; i++)
                    {
                        if (allForGuessWho[i].Alive && allForGuessWho[i].Role == PlayerRole.Hider)
                        {
                            guessWhoHiderIds.Add(allForGuessWho[i].PlayerId);
                        }
                    }

                    PropHuntBalanceData gwBalance = PropHuntBalanceConfig.Current;
                    int taskCount = gwBalance != null ? gwBalance.GuessWhoTaskCount : 3;
                    GuessWhoNpcController.StartRoundServer(
                        builtOrigin,
                        _activeArenaBotRadius,
                        null,
                        guessWhoHiderIds,
                        PropHuntConfig.EffectiveGuessWhoNpcCount,
                        taskCount,
                        SessionRng.Next());
                }
                else
                {
                    ClearGuessWhoRoundServer();
                }

                UpdateAliveCountsFromServerParticipants();

                // Broadcast roles & PreHide phase BEFORE warping clients
                BroadcastMatchState();
                BroadcastScoreboard();

                if (effectiveMode == MatchMode.GuessWho && GuessWhoNpcController.IsServerRoundActive)
                {
                    BroadcastGuessWhoNpcSyncServer();
                    BroadcastGuessWhoHiderVariantsServer();
                    IReadOnlyList<MatchParticipant> gwParts = SessionEngine.Participants;
                    for (int i = 0; i < gwParts.Count; i++)
                    {
                        if (gwParts[i].Alive && gwParts[i].Role == PlayerRole.Hider)
                        {
                            SendGuessWhoHiderTasksServer(gwParts[i]);
                        }
                    }
                }

                // Warp every participant to their spawn inside the completed sky arena
                IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
                for (int i = 0; i < participants.Count; i++)
                {
                    MatchParticipant p = participants[i];
                    Vector3 baseSpawn = p.Role == PlayerRole.Seeker ? seekerSpawn : hiderSpawn;
                    float angle = (i * 47f) * Mathf.Deg2Rad;
                    Vector3 jitter = new Vector3(Mathf.Cos(angle) * 0.8f, 0f, Mathf.Sin(angle) * 0.8f);
                    Vector3 candidatePos = baseSpawn + jitter;
                    int blockedHits = Physics.OverlapCapsuleNonAlloc(
                        candidatePos + Vector3.up * 0.45f,
                        candidatePos + Vector3.up * 1.65f,
                        0.38f,
                        ScratchSpawnOverlapColliders,
                        SpawnJitterWallLayerMask,
                        QueryTriggerInteraction.Ignore);
                    Vector3 targetPos = blockedHits > 0 ? baseSpawn : candidatePos;
                    Quaternion targetRot = Quaternion.LookRotation((builtOrigin - targetPos).sqrMagnitude > 0.01f
                        ? new Vector3(builtOrigin.x - targetPos.x, 0f, builtOrigin.z - targetPos.z).normalized
                        : Vector3.forward);

                    SendArenaWarpToParticipant(
                        p,
                        targetPos,
                        targetRot,
                        builtOrigin.y >= PropHuntState.SkyArenaMinAltitudeY,
                        false);
                }

                matchStarted = true;
                Jotunn.Logger.LogInfo(
                    $"[MatchStateMachine] Round {PropHuntState.RoundNumber} started ({selectedArena}, mode={effectiveMode}): {PropHuntState.HidersAlive} Hiders vs {PropHuntState.SeekersCount} Seekers.");
            }
            finally
            {
                if (!matchStarted)
                {
                    _soloBotMatchActive = false;
                    if (_partyHubLegActive || PropHuntConfig.HasPartyHubConfigSnapshot)
                    {
                        ClearPartyHubLegStateAndRestoreConfigServer();
                    }

                    PropHuntState.SetCrossModActiveFlag(false);
                    if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && CharacterSnapshotService.HasActiveSnapshot)
                    {
                        CharacterSnapshotService.RestoreLocalSnapshot(Player.m_localPlayer);
                    }

                    SkyArenaManager.ResetDaylightOverride();
                    Vector3 cleanupCenter = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                        ? PropHuntState.ArenaOrigin
                        : origin;
                    SkyArenaManager.CleanupCurrentArena(cleanupCenter);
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
                long localId = local.GetPlayerID();
                string name = local.GetPlayerName() ?? "Host";
                incoming.Add(new MatchParticipant
                {
                    PeerUid = 0L,
                    PlayerId = localId,
                    PlayerName = name,
                    Alive = true,
                    Wins = localId != 0L ? SessionEngine.GetLifetimeWins(localId) : SessionEngine.GetLifetimeWins(name),
                    Eliminations = localId != 0L ? SessionEngine.GetLifetimeEliminations(localId) : SessionEngine.GetLifetimeEliminations(name)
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
                            Wins = playerId != 0L ? SessionEngine.GetLifetimeWins(playerId) : SessionEngine.GetLifetimeWins(name),
                            Eliminations = playerId != 0L ? SessionEngine.GetLifetimeEliminations(playerId) : SessionEngine.GetLifetimeEliminations(name)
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

            if (PropHuntState.IsOpenWorldMatch)
            {
                PropHuntState.IsStormRingActive = true;
                PropHuntState.StormRingCenter = PropHuntState.ArenaOrigin;
                PropHuntState.StormRingRadius = _activeArenaBotRadius;
                _stormWasActiveThisRound = true;
                BroadcastStormSyncServer(true, PropHuntState.ArenaOrigin, _activeArenaBotRadius);
            }

            if (PropHuntState.CurrentMode == MatchMode.PropRoulette)
            {
                _rouletteMorphTimer = PropHuntConfig.EffectivePropRouletteIntervalSeconds;
                PropHuntState.PropRouletteNextMorphSec = _rouletteMorphTimer;
            }

            int targetBotCount = 0;
            if (PropHuntState.CurrentMode.IsCompetitive())
            {
                int configuredBots = Mathf.Clamp(PropHuntConfig.EffectiveBotSeekerCount, 0, 4);
                targetBotCount = _soloBotMatchActive ? Mathf.Max(1, configuredBots) : configuredBots;
            }

            if (targetBotCount > 0)
            {
                Vector3 botSpawn = PropHuntState.SeekerSpawnPos.sqrMagnitude > 1f
                    ? PropHuntState.SeekerSpawnPos
                    : PropHuntState.ArenaOrigin + Vector3.up * 1.5f;
                PropHuntBotController.SpawnBotsServer(
                    targetBotCount,
                    botSpawn,
                    PropHuntState.ArenaOrigin,
                    _activeArenaBotRadius,
                    _soloBotMatchActive);
                BroadcastBotSyncServer();

                if (_soloBotMatchActive)
                {
                    string tauntKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.TauntKey, KeyCode.T);
                    string soloToast = targetBotCount == 1
                        ? $"Solo Match: 1 AI Seeker Bot unleashed! Press [{tauntKeyLabel}] to taunt and bait it."
                        : $"Solo Match: {targetBotCount} AI Seeker Bots unleashed! Press [{tauntKeyLabel}] to taunt and bait them.";
                    BroadcastKillFeed(soloToast, showCenterBanner: true);
                }
            }
            else
            {
                PropHuntBotController.ClearBotsServer();
                BroadcastBotSyncServer();
            }

            UpdateAliveCountsFromServerParticipants();
            BroadcastMatchState();
            BroadcastScoreboard();

            if (PropHuntState.CurrentMode == MatchMode.GuessWho && GuessWhoNpcController.IsServerRoundActive)
            {
                BroadcastGuessWhoNpcSyncServer();
                BroadcastGuessWhoHiderVariantsServer();
                IReadOnlyList<MatchParticipant> gwParts = SessionEngine.Participants;
                for (int i = 0; i < gwParts.Count; i++)
                {
                    if (gwParts[i].Alive && gwParts[i].Role == PlayerRole.Hider)
                    {
                        SendGuessWhoHiderTasksServer(gwParts[i]);
                    }
                }
            }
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

            int activeBotHidersForWin = PropHuntState.CurrentMode == MatchMode.FreezeTag
                ? PropHuntBotController.UnfrozenAliveHiderBotCount
                : PropHuntBotController.AliveHiderBotCount;

            if (SessionEngine.EvaluateWinCondition(
                    PropHuntState.CurrentMode,
                    PropHuntState.PhaseRemainingSec,
                    PropHuntState.DecoysRemaining,
                    out WinningTeam winner,
                    out string summary,
                    PropHuntBotController.ActiveBotCount,
                    activeBotHidersForWin))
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

            PropHuntBotController.ClearBotsServer();
            PropHuntBotController.ClearHiderBotsServer();
            BroadcastBotSyncServer();
            BroadcastHiderBotSyncServer();
            ClearGuessWhoRoundServer();
            ClearOdinStormRingServer();
            ClearArenaGadgetsServer();
            LastMapVoteTimeByPeer.Clear();
            LastMapVoteOptionByPeer.Clear();

            string effectiveSummary = summary;
            if (PropHuntState.CurrentMode == MatchMode.PracticeSeeker)
            {
                int total = Mathf.Max(PracticeDecoyCount, PropHuntState.DecoysTotal);
                int found = Mathf.Max(0, total - PropHuntState.DecoysRemaining);
                string arcadeGrade = PropHuntBotController.FormatPracticeArcadeSummary(
                    found,
                    total,
                    _practiceWhiffs,
                    _practiceHuntElapsedSec,
                    PropHuntConfig.EffectiveActiveHuntSeconds);
                effectiveSummary = string.IsNullOrWhiteSpace(effectiveSummary)
                    ? arcadeGrade
                    : effectiveSummary + " | " + arcadeGrade;
            }

            string richSummary = SessionEngine.BuildRichRoundSummary(winner, PropHuntState.PhaseRemainingSec, effectiveSummary);

            PropHuntState.CurrentPhase = PropHuntPhase.RoundEnd;
            PropHuntState.PhaseRemainingSec = PropHuntConfig.EffectiveRoundEndSeconds;
            PropHuntState.LastWinningTeam = winner;
            PropHuntState.LastRoundSummary = richSummary ?? string.Empty;

            SessionEngine.AwardRoundWins(winner, PropHuntState.CurrentMode);
            PublishPartyHubRoundCompletedServer(winner);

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

        private static void PublishPartyHubRoundCompletedServer(WinningTeam winner)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            var humanList = new List<MatchParticipant>(participants.Count);
            MatchParticipant mvpParticipant = null;
            float bestMvpMetric = -1f;
            string mvpTitle = string.Empty;

            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p == null || p.PlayerId == 0L || string.IsNullOrWhiteSpace(p.PlayerName))
                {
                    continue;
                }

                humanList.Add(p);

                float metric = p.RoundEliminations * 60f + p.SurvivalScore + p.GuessWhoTasksCompleted * 35f + p.RoundRescues * 30f;
                if (metric > bestMvpMetric)
                {
                    bestMvpMetric = metric;
                    mvpParticipant = p;
                    if (p.RoundEliminations > 0)
                    {
                        mvpTitle = "Top Hunter";
                    }
                    else if (p.GuessWhoTasksCompleted > 0)
                    {
                        mvpTitle = "Crowd Impostor";
                    }
                    else if (p.RoundRescues > 0)
                    {
                        mvpTitle = "Team Savior";
                    }
                    else
                    {
                        mvpTitle = "Master Mimic";
                    }
                }
            }

            var playerEntries = new List<IDictionary<string, object>>(humanList.Count);
            for (int i = 0; i < humanList.Count; i++)
            {
                MatchParticipant p = humanList[i];
                string steamId = ResolveNormalizedSteamIdForParticipant(p);
                if (string.IsNullOrWhiteSpace(steamId))
                {
                    continue;
                }

                bool wonRound = (winner == WinningTeam.Hiders && p.Role == PlayerRole.Hider) ||
                                (winner == WinningTeam.Seekers && p.Role == PlayerRole.Seeker);
                float rawScore = p.SurvivalScore + p.RoundEliminations * 50f + p.GuessWhoTasksCompleted * 30f;
                bool isMvp = mvpParticipant != null && p == mvpParticipant && bestMvpMetric > 0f;
                int placement = wonRound ? 1 : 2;

                playerEntries.Add(PartyHubBridge.BuildPlayerEntry(
                    steamId,
                    p.PlayerName,
                    wonRound,
                    placement,
                    rawScore,
                    isMvp,
                    isMvp ? mvpTitle : string.Empty));
            }

            int roundIndex;
            int targetRounds;
            bool isLegComplete;
            if (_partyHubLegActive)
            {
                _partyHubLegCompletedRounds++;
                roundIndex = _partyHubLegCompletedRounds;
                targetRounds = Math.Max(1, _partyHubLegTargetRounds);
                isLegComplete = roundIndex >= targetRounds;
            }
            else
            {
                roundIndex = Math.Max(1, PropHuntState.RoundNumber);
                targetRounds = 1;
                isLegComplete = true;
            }

            IDictionary<string, object> payload = PartyHubBridge.BuildRoundCompletedPayload(
                PropHuntState.CurrentMode.ToString(),
                PropHuntState.ActiveArenaName,
                roundIndex,
                targetRounds,
                isLegComplete,
                playerEntries);

            PartyHubBridge.PublishRoundCompleted(payload);
        }

        private static string ResolveNormalizedSteamIdForParticipant(MatchParticipant p)
        {
            if (p == null)
            {
                return string.Empty;
            }

            string raw = string.Empty;
            if (p.PeerUid == 0L)
            {
                try
                {
                    Splatform.IUser localUser = Splatform.PlatformManager.DistributionPlatform?.LocalUser;
                    if (localUser != null)
                    {
                        raw = localUser.PlatformUserID.ToString();
                    }
                }
                catch
                {
                    // Fallback below if Splatform local user is unavailable (e.g. headless)
                }

                if (string.IsNullOrWhiteSpace(raw) && p.PlayerId != 0L)
                {
                    raw = "Steam_" + Math.Abs(p.PlayerId).ToString(CultureInfo.InvariantCulture);
                }
            }
            else if (ZNet.instance != null)
            {
                ZNetPeer peer = ZNet.instance.GetPeer(p.PeerUid);
                raw = peer?.m_socket?.GetHostName() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(raw) && p.PlayerId != 0L)
                {
                    raw = "Steam_" + Math.Abs(p.PlayerId).ToString(CultureInfo.InvariantCulture);
                }
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("Steam_", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("PlayFab_", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            return "Steam_" + trimmed;
        }

        private static void CompleteResetToLobbyServer()
        {
            MatchMode previousMode = PropHuntState.CurrentMode;
            bool partyHubWantsNextRound = _partyHubLegActive &&
                                          _partyHubLegCompletedRounds < _partyHubLegTargetRounds &&
                                          !_explicitStopRequested;
            bool shouldAutoChain = ShouldAutoChainNextRound(
                _partyHubLegActive,
                _partyHubLegCompletedRounds,
                _partyHubLegTargetRounds,
                PropHuntState.AutoChainRounds && previousMode.IsCompetitive(),
                _explicitStopRequested);

            Vector3 origin = PropHuntState.ArenaOrigin.sqrMagnitude > 1f
                ? PropHuntState.ArenaOrigin
                : SkyArenaManager.GetConfiguredArenaOrigin();

            SkyArenaManager.CleanupCurrentArena(origin);
            if (ZNet.instance != null && (GUIManager.IsHeadless() || Player.m_localPlayer == null))
            {
                ZNet.instance.SetReferencePosition(Vector3.zero);
            }

            TauntAudioManager.ResetTimers();
            HiderAbilityController.ResetServerRoundCharges();
            PropHuntBotController.ClearBotsServer();
            PropHuntBotController.ClearHiderBotsServer();
            BroadcastBotSyncServer();
            BroadcastHiderBotSyncServer();
            ClearGuessWhoRoundServer();
            ClearOdinStormRingServer();
            ClearArenaGadgetsServer();
            _soloBotMatchActive = false;
            ResetServerModeState();
            SpectatorDeathPatches.ExitAllSpectators();
            SessionEngine.ClearCurrentParticipants();
            _roleCsvDirty = true;

            PropHuntState.SetCrossModActiveFlag(false);
            PropHuntState.ResetAllState();

            if (partyHubWantsNextRound)
            {
                PropHuntState.SetCrossModActiveFlag(true);
            }
            else if (_partyHubLegActive)
            {
                ClearPartyHubLegStateAndRestoreConfigServer();
            }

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
            string safeDisguiseName = MatchSessionEngine.SanitizeDisguiseName(disguiseName);
            int prevHidersAlive = SessionEngine.HidersAlive;
            int prevUnfrozenHiders = SessionEngine.UnfrozenHidersAlive;
            MatchParticipant victimBefore = SessionEngine.FindParticipant(playerId, isServerLocal ? 0L : senderPeerUid, playerName);
            PlayerRole victimPrevRole = victimBefore != null ? victimBefore.Role : PlayerRole.None;
            string resolvedVictimName = victimBefore != null && !string.IsNullOrEmpty(victimBefore.PlayerName)
                ? victimBefore.PlayerName
                : (!string.IsNullOrEmpty(playerName) ? playerName : "Player");

            MatchMode activeMode = PropHuntState.CurrentMode;

            // Validate TagSwap killer is an alive Seeker (or AI Seeker Bot) within <= 9.5m before allowing role swap.
            int tagSwapBotId = 0;
            string tagSwapBotName = string.Empty;
            if (activeMode == MatchMode.TagSwap &&
                PropHuntState.IsActiveHunt &&
                victimBefore != null &&
                victimBefore.Role == PlayerRole.Hider)
            {
                bool validTagSwapKiller = false;
                if (killerPlayerId != 0L)
                {
                    MatchParticipant candidateKiller = SessionEngine.FindParticipant(killerPlayerId);
                    if (candidateKiller != null &&
                        candidateKiller != victimBefore &&
                        !candidateKiller.IsDisconnected &&
                        candidateKiller.Alive &&
                        candidateKiller.Role == PlayerRole.Seeker &&
                        TryGetParticipantZdoAndPosition(victimBefore, out _, out Vector3 victimPos) &&
                        TryGetParticipantZdoAndPosition(candidateKiller, out _, out Vector3 killerPos))
                    {
                        float distMeters = Vector3.Distance(victimPos, killerPos);
                        validTagSwapKiller = MatchSessionEngine.IsTagSwapRangeValid(distMeters);
                    }
                }
                else if (PropHuntBotController.HasActiveBots &&
                         TryGetParticipantZdoAndPosition(victimBefore, out _, out Vector3 victimBotPos) &&
                         PropHuntBotController.TryFindNearestSeekerBotServer(victimBotPos, 9.5f, out tagSwapBotId, out tagSwapBotName))
                {
                    validTagSwapKiller = true;
                }

                if (!validTagSwapKiller)
                {
                    return;
                }
            }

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
                    string propSuffix = !string.IsNullOrWhiteSpace(safeDisguiseName) ? $" (disguised as {safeDisguiseName})" : string.Empty;

                    if (killer != null && killer.Alive && PropHuntState.IsActiveHunt)
                    {
                        SendModeEventForsakenChargeBonus(killer, 40f);
                    }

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
                        if (killerPlayerId == 0L && tagSwapBotId > 0)
                        {
                            PropHuntBotController.ConvertSeekerBotToHiderBotServer(
                                tagSwapBotId,
                                PropHuntState.HiderSpawnPos,
                                PropHuntState.ArenaOrigin,
                                _activeArenaBotRadius,
                                PropHuntConfig.EffectivePropTierFilter);
                            BroadcastBotSyncServer();
                            BroadcastHiderBotSyncServer();
                            UpdateAliveCountsFromServerParticipants();
                            string botLabel = string.IsNullOrEmpty(tagSwapBotName) ? "AI Seeker Bot" : tagSwapBotName;
                            BroadcastKillFeed($"{botLabel} tagged {resolvedVictimName}{propSuffix}! Roles SWAPPED!", showCenterBanner: false);
                        }
                        else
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

            PropHuntBalanceData balance = PropHuntBalanceConfig.Current;
            float thawRadius = balance != null ? balance.FreezeTagThawRadiusMeters : 3.0f;
            float thawRadiusSq = thawRadius * thawRadius;
            float thawDurationSec = Mathf.Max(0.5f, balance != null ? balance.FreezeTagThawDurationSec : FreezeRescueDurationSec);

            IReadOnlyList<MatchParticipant> participants = SessionEngine.Participants;
            ScratchFreezeRescuePeers.Clear();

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
                float bestDistSq = thawRadiusSq;
                bool rescuedByBot = false;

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

                if (closestRescuer == null)
                {
                    IReadOnlyList<PropHuntBotController.BotHiderAgent> hiderBots = PropHuntBotController.ServerHiderAgents;
                    for (int b = 0; b < hiderBots.Count; b++)
                    {
                        PropHuntBotController.BotHiderAgent hbot = hiderBots[b];
                        if (hbot == null || !hbot.Alive || hbot.IsPetrified)
                        {
                            continue;
                        }

                        if ((hbot.Position - victimPos).sqrMagnitude <= thawRadiusSq)
                        {
                            rescuedByBot = true;
                            break;
                        }
                    }
                }

                if (closestRescuer != null || rescuedByBot)
                {
                    FreezeRescueTimersByVictimId.TryGetValue(victim.PlayerId, out float elapsed);
                    elapsed += dt;
                    FreezeRescueTimersByVictimId[victim.PlayerId] = elapsed;
                    if (closestRescuer != null)
                    {
                        FreezeLastRescuerByVictimId[victim.PlayerId] = closestRescuer.PlayerId;
                    }

                    float progress01 = Mathf.Clamp01(elapsed / thawDurationSec);
                    if (elapsed >= thawDurationSec)
                    {
                        FreezeRescueTimersByVictimId.Remove(victim.PlayerId);
                        FreezeLastRescuerByVictimId.Remove(victim.PlayerId);

                        bool unfreezeOk = closestRescuer != null
                            ? SessionEngine.TryRescueFrozenHider(closestRescuer.PlayerId, victim.PlayerId)
                            : UnfreezeHumanByBot(victim);

                        if (unfreezeOk)
                        {
                            string rescuerLabel = closestRescuer != null ? closestRescuer.PlayerName : "AI Teammate";
                            if (closestRescuer != null)
                            {
                                SendModeEventFreezeRescueProgress(closestRescuer, 0f);
                            }

                            SendModeEventFreezeRescueProgress(victim, 0f);
                            BroadcastModeEventFreezeUnfreeze(victim.PlayerId, rescuerLabel, victim.PlayerName);
                            BroadcastKillFeed($"RESCUED BY {rescuerLabel}! {victim.PlayerName} is back in the hunt!", showCenterBanner: false);
                            BroadcastScoreboard();
                            BroadcastMatchState();
                        }
                    }
                    else
                    {
                        if (closestRescuer != null)
                        {
                            ScratchFreezeRescuePeers.Add(closestRescuer.PlayerId);
                            FreezeActiveProgressTargets.Add(closestRescuer.PlayerId);
                            SendModeEventFreezeRescueProgress(closestRescuer, progress01);
                        }

                        ScratchFreezeRescuePeers.Add(victim.PlayerId);
                        FreezeActiveProgressTargets.Add(victim.PlayerId);
                        SendModeEventFreezeRescueProgress(victim, progress01);
                    }
                }
                else
                {
                    FreezeRescueTimersByVictimId.Remove(victim.PlayerId);
                    FreezeLastRescuerByVictimId.Remove(victim.PlayerId);
                }
            }

            // Allow living unfrozen human Hiders to thaw petrified AI Hider Bots within FreezeTagThawRadiusMeters
            IReadOnlyList<PropHuntBotController.BotHiderAgent> allBots = PropHuntBotController.ServerHiderAgents;
            for (int b = 0; b < allBots.Count; b++)
            {
                PropHuntBotController.BotHiderAgent frozenBot = allBots[b];
                if (frozenBot == null || !frozenBot.Alive || !frozenBot.IsPetrified)
                {
                    continue;
                }

                bool humanNear = false;
                for (int j = 0; j < participants.Count; j++)
                {
                    MatchParticipant candidate = participants[j];
                    if (!candidate.Alive || candidate.Role != PlayerRole.Hider || candidate.IsFrozen)
                    {
                        continue;
                    }

                    if (TryGetParticipantZdoAndPosition(candidate, out _, out Vector3 candPos) &&
                        (candPos - frozenBot.Position).sqrMagnitude <= thawRadiusSq)
                    {
                        humanNear = true;
                        break;
                    }
                }

                if (humanNear)
                {
                    frozenBot.FreezeThawProgress += dt;
                    if (frozenBot.FreezeThawProgress >= thawDurationSec)
                    {
                        PropHuntBotController.TryThawHiderBotServer(frozenBot.BotId);
                    }
                }
                else
                {
                    frozenBot.FreezeThawProgress = Mathf.Max(0f, frozenBot.FreezeThawProgress - dt * 0.5f);
                }
            }

            if (FreezeActiveProgressTargets.Count > 0)
            {
                ScratchProgressCleanupIds.Clear();
                foreach (long pid in FreezeActiveProgressTargets)
                {
                    if (!ScratchFreezeRescuePeers.Contains(pid))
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

            ScratchFreezeRescuePeers.Clear();
        }

        private static bool UnfreezeHumanByBot(MatchParticipant victim)
        {
            if (victim == null || !victim.Alive || victim.Role != PlayerRole.Hider || !victim.IsFrozen)
            {
                return false;
            }

            victim.IsFrozen = false;
            return true;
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

        private static void BroadcastBotSyncServer()
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            _scratchBotSyncPkg.Clear();
            _scratchBotSyncPkg.Write(ModeEventBotSync);
            PropHuntBotController.WriteBotSyncPackage(_scratchBotSyncPkg);
            BroadcastRpc(_rpcModeEvent, _scratchBotSyncPkg, HandleModeEventClient);
        }

        private static void BroadcastHiderBotSyncServer()
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            _scratchHiderBotSyncPkg.Clear();
            _scratchHiderBotSyncPkg.Write(ModeEventHiderBotSync);
            PropHuntBotController.WriteHiderBotSyncPackage(_scratchHiderBotSyncPkg);
            BroadcastRpc(_rpcModeEvent, _scratchHiderBotSyncPkg, HandleModeEventClient);
        }

        private static void BroadcastStormSyncServer(bool active, Vector3 center, float radius)
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            _scratchStormSyncPkg.Clear();
            _scratchStormSyncPkg.Write(ModeEventStormSync);
            _scratchStormSyncPkg.Write(active);
            _scratchStormSyncPkg.Write(center.x);
            _scratchStormSyncPkg.Write(center.y);
            _scratchStormSyncPkg.Write(center.z);
            _scratchStormSyncPkg.Write(radius);
            BroadcastRpc(_rpcModeEvent, _scratchStormSyncPkg, HandleModeEventClient);
        }

        private static void SendModeEventAnkleBiterTrip(MatchParticipant targetSeeker, Vector3 knockDir, float stunSeconds)
        {
            if (_rpcModeEvent == null || targetSeeker == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventAnkleBiterTrip);
            pkg.Write(knockDir);
            pkg.Write(stunSeconds);

            if (targetSeeker.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(targetSeeker.PeerUid, pkg);
            }
        }

        private static void SendModeEventDecoyState(MatchParticipant targetHider, bool hasActiveDecoy, byte reason)
        {
            if (_rpcModeEvent == null || targetHider == null || targetHider.IsDisconnected)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventDecoyState);
            pkg.Write(hasActiveDecoy);
            pkg.Write(reason);

            if (targetHider.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(targetHider.PeerUid, pkg);
            }
        }

        private static void SendModeEventDecoyBoobyTrap(MatchParticipant targetSeeker, float slowDurationSec)
        {
            if (_rpcModeEvent == null || targetSeeker == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventDecoyBoobyTrap);
            pkg.Write(slowDurationSec);

            if (targetSeeker.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(targetSeeker.PeerUid, pkg);
            }
        }

        private static void SendModeEventEchoWarning(MatchParticipant targetHider, float distanceMeters)
        {
            if (_rpcModeEvent == null || targetHider == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventEchoWarning);
            pkg.Write(distanceMeters);

            if (targetHider.PeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(targetHider.PeerUid, pkg);
            }
        }

        private static void SendModeEventBotHit(long targetPeerUid, long targetPlayerId, Vector3 botPos, float damage)
        {
            if (_rpcModeEvent == null)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(ModeEventBotHit);
            pkg.Write(targetPlayerId);
            pkg.Write(botPos);
            pkg.Write(damage);

            if (targetPeerUid == 0L)
            {
                if (!GUIManager.IsHeadless())
                {
                    pkg.SetPos(0);
                    HandleModeEventClient(pkg);
                }
            }
            else
            {
                _rpcModeEvent.SendPackage(targetPeerUid, pkg);
            }
        }

        private static void UpdateAliveCountsFromServerParticipants()
        {
            PropHuntState.HidersAlive = SessionEngine.HidersAlive + PropHuntBotController.AliveHiderBotCount;
            PropHuntState.SeekersCount = SessionEngine.SeekersAlive + PropHuntBotController.ActiveBotCount;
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
            BroadcastServerBalanceToAll();
            BroadcastArenaListToAll();
        }

        public static void BroadcastServerBalanceToAll()
        {
            if (_rpcBalanceSync == null || ZNet.instance == null || !ZNet.instance.IsServer())
            {
                return;
            }

            byte[] compressed = PropHuntBalanceConfig.ToCompressedBytes();
            if (compressed == null || compressed.Length == 0)
            {
                return;
            }

            var pkg = new ZPackage();
            pkg.Write(compressed);
            BroadcastRpc(_rpcBalanceSync, pkg, HandleBalanceSyncClient);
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
                pkg.Write(Mathf.RoundToInt(p.SurvivalScore));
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

            if (_rpcBalanceSync != null)
            {
                byte[] balanceBytes = PropHuntBalanceConfig.ToCompressedBytes();
                if (balanceBytes != null && balanceBytes.Length > 0)
                {
                    var balPkg = new ZPackage();
                    balPkg.Write(balanceBytes);
                    _rpcBalanceSync.SendPackage(peerUid, balPkg);
                }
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

            if (_rpcModeEvent != null && PropHuntBotController.HasActiveBots)
            {
                var botPkg = new ZPackage();
                botPkg.Write(ModeEventBotSync);
                PropHuntBotController.WriteBotSyncPackage(botPkg);
                _rpcModeEvent.SendPackage(peerUid, botPkg);
            }

            if (_rpcModeEvent != null && PropHuntBotController.HasAliveHiderBots)
            {
                var hiderBotPkg = new ZPackage();
                hiderBotPkg.Write(ModeEventHiderBotSync);
                PropHuntBotController.WriteHiderBotSyncPackage(hiderBotPkg);
                _rpcModeEvent.SendPackage(peerUid, hiderBotPkg);
            }

            if (_rpcModeEvent != null && PropHuntState.IsStormRingActive)
            {
                var stormPkg = new ZPackage();
                stormPkg.Write(ModeEventStormSync);
                stormPkg.Write(true);
                stormPkg.Write(PropHuntState.StormRingCenter.x);
                stormPkg.Write(PropHuntState.StormRingCenter.y);
                stormPkg.Write(PropHuntState.StormRingCenter.z);
                stormPkg.Write(PropHuntState.StormRingRadius);
                _rpcModeEvent.SendPackage(peerUid, stormPkg);
            }

            if (_rpcModeEvent != null && _arenaGadgetsActive)
            {
                _rpcModeEvent.SendPackage(peerUid, BuildArenaGadgetsPackage(true, _portalAPos, _portalBPos, ActiveFermenterPositions));
            }

            if (_rpcModeEvent != null &&
                PropHuntState.CurrentMode == MatchMode.GuessWho &&
                GuessWhoNpcController.IsServerRoundActive)
            {
                var gwPkg = new ZPackage();
                gwPkg.Write(ModeEventGuessWhoNpcSync);
                GuessWhoNpcController.WriteNpcSyncPackageServer(gwPkg);
                _rpcModeEvent.SendPackage(peerUid, gwPkg);

                _rpcModeEvent.SendPackage(peerUid, BuildGuessWhoHiderVariantsPackageServer());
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
            bool appendedAny = false;
            for (int i = 0; i < participants.Count; i++)
            {
                MatchParticipant p = participants[i];
                if (p.IsDisconnected)
                {
                    continue;
                }

                if (appendedAny)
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
                appendedAny = true;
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
                float now = Time.realtimeSinceStartup;
                if (LastAdminCommandTimeByPeer.TryGetValue(senderPeerUid, out float lastCmdTime) &&
                    now - lastCmdTime < AdminCommandPeerCooldownSec)
                {
                    return;
                }

                LastAdminCommandTimeByPeer[senderPeerUid] = now;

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
                    if (PropHuntState.IsOtherPartyModActive(out string otherMod))
                    {
                        string activeModName = string.IsNullOrWhiteSpace(otherMod) ? "another party mod" : otherMod;
                        SendCommandReply(peer, isServerLocal, $"[PropHunt] Cannot start while {activeModName} is active! Stop {activeModName} first.");
                        break;
                    }

                    string arenaArg = parts.Length >= 2 ? string.Join(" ", parts, 1, parts.Length - 1) : null;
                    bool ok = StartMatch(arenaArg);
                    SendCommandReply(peer, isServerLocal, ok ? "[PropHunt] Starting match..." : "[PropHunt] Could not start match (already in progress or unavailable).");
                    break;
                }

                case "here":
                {
                    if (PropHuntState.IsOtherPartyModActive(out string otherMod))
                    {
                        string activeModName = string.IsNullOrWhiteSpace(otherMod) ? "another party mod" : otherMod;
                        SendCommandReply(peer, isServerLocal, $"[PropHunt] Cannot start while {activeModName} is active! Stop {activeModName} first.");
                        break;
                    }

                    if (parts.Length >= 2)
                    {
                        if (!PropHuntConfig.TryApplyRuntimeSetting("openworldradius", parts[1], out string radiusFeedback))
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] " + radiusFeedback);
                            break;
                        }

                        SyncServerConfigToAll();
                    }

                    Vector3? anchor = ResolveAdminCommandAnchorPosition(peer, isServerLocal);
                    SkyArenaManager.SetPendingOpenWorldHereAnchor(anchor);
                    bool ok = StartMatch(GroundedArenaLocator.OpenWorldHereName);
                    SendCommandReply(
                        peer,
                        isServerLocal,
                        ok
                            ? $"[PropHunt] Starting Open-World Prop Hunt right here (radius={PropHuntConfig.EffectiveOpenWorldRadius:0}m)!"
                            : "[PropHunt] Could not start Open-World match (already in progress or unavailable).");
                    break;
                }

                case "config":
                {
                    if (parts.Length >= 3 && string.Equals(parts[1], "set", StringComparison.OrdinalIgnoreCase))
                    {
                        string cfgKey = parts[2].Trim().ToLowerInvariant();
                        string cfgVal = parts.Length >= 4
                            ? string.Join(" ", parts, 3, parts.Length - 3).Trim()
                            : "toggle";

                        if (PropHuntConfig.TryApplyRuntimeSetting(cfgKey, cfgVal, out string cfgFeedback))
                        {
                            if (cfgKey == "maxspeed" || cfgKey == "maxhiderspeed" || cfgKey == "maxhiderspeedmultiplier")
                            {
                                PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(PropHuntConfig.EffectiveMaxHiderSpeedMultiplier);
                            }

                            PropWhitelist.Initialize();
                            SyncServerConfigToAll();
                            if (cfgKey == "autochain")
                            {
                                BroadcastMatchState();
                            }
                        }

                        SendCommandReply(peer, isServerLocal, "[PropHunt] " + cfgFeedback);
                    }
                    else
                    {
                        SendCommandReply(
                            peer,
                            isServerLocal,
                            "[PropHunt] Usage: /ph config set <ArenaPlacementMode|OpenWorldRadius|...> <value>");
                    }
                    break;
                }

                case "bots":
                {
                    string botArg = parts.Length >= 2 ? parts[1] : string.Empty;
                    string botReply = HandleBotCountCommand(botArg);
                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + botReply);
                    break;
                }

                case "hiderbots":
                {
                    string hiderBotArg = parts.Length >= 2 ? parts[1] : string.Empty;
                    string hiderBotReply = HandleHiderBotCountCommand(hiderBotArg);
                    SendCommandReply(peer, isServerLocal, "[PropHunt] " + hiderBotReply);
                    break;
                }

                case "spectate":
                {
                    HandleJoinSpectatorServer(senderPeerUid, isServerLocal);
                    SendCommandReply(peer, isServerLocal, PropHuntState.IsInMatch
                        ? "[PropHunt] Joining active round as Spectator..."
                        : "[PropHunt] No active round to spectate.");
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
                            $"[PropHunt] Current mode: {PropHuntConfig.EffectiveSelectedMatchMode.ToDisplayName()}. Usage: /ph mode <standard|infected|proproulette|doppelganger|tagswap|freezetag|hunterrevenge|stormroyale|wisphunt|guesswho>");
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
                    bool cfgOk = PropHuntConfig.ReloadFromDisk(out string reloadFeedback);
                    bool balOk = PropHuntBalanceConfig.ReloadFromDisk(out string balFeedback);
                    if (cfgOk || balOk)
                    {
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                        BroadcastServerBalanceToAll();
                        if (PropHuntState.IsInMatch)
                        {
                            BroadcastMatchState();
                        }
                    }

                    SendCommandReply(peer, isServerLocal, $"[PropHunt] {reloadFeedback} | {balFeedback}");
                    break;
                }

                case "profile":
                {
                    string action = parts.Length >= 2 ? parts[1].Trim().ToLowerInvariant() : "list";
                    string profileName = parts.Length >= 3
                        ? string.Join("_", parts, 2, parts.Length - 2).Trim()
                        : string.Empty;

                    if (action == "list")
                    {
                        List<string> profiles = PropHuntProfileManager.ListProfiles();
                        string msg = profiles.Count == 0
                            ? "[PropHunt] No saved profiles."
                            : "[PropHunt] Saved profiles: " + string.Join(", ", profiles);
                        SendCommandReply(peer, isServerLocal, msg);
                    }
                    else if (action == "save")
                    {
                        if (string.IsNullOrWhiteSpace(profileName))
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] Usage: /ph profile save <name>");
                            break;
                        }

                        Dictionary<string, string> exportedRules = PropHuntConfig.ExportRuleKeyValues();
                        bool savedOk = PropHuntProfileManager.SaveProfile(
                            profileName,
                            exportedRules,
                            PropHuntBalanceConfig.Current,
                            out string saveFeedback);
                        if (savedOk)
                        {
                            SyncServerConfigToAll();
                        }

                        SendCommandReply(peer, isServerLocal, "[PropHunt] " + saveFeedback);
                    }
                    else if (action == "load")
                    {
                        if (string.IsNullOrWhiteSpace(profileName))
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] Usage: /ph profile load <name>");
                            break;
                        }

                        if (!PropHuntProfileManager.TryLoadProfile(
                                profileName,
                                out Dictionary<string, string> loadedRules,
                                out PropHuntBalanceData loadedBalance,
                                out string loadFeedback))
                        {
                            SendCommandReply(peer, isServerLocal, "[PropHunt] " + loadFeedback);
                            break;
                        }

                        PropHuntConfig.ApplyRuleKeyValues(loadedRules);
                        PropHuntBalanceConfig.ApplyData(loadedBalance, saveToDisk: true, out _);
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                        BroadcastServerBalanceToAll();
                        if (PropHuntState.IsInMatch)
                        {
                            BroadcastMatchState();
                        }

                        SendCommandReply(peer, isServerLocal, "[PropHunt] " + loadFeedback);
                    }
                    else if (action == "reset")
                    {
                        PropHuntBalanceConfig.ResetToDefaults(saveToDisk: true, out _);
                        PropHuntConfig.TryApplyRulePreset("classic", out _);
                        PropWhitelist.Initialize();
                        SyncServerConfigToAll();
                        BroadcastServerBalanceToAll();
                        if (PropHuntState.IsInMatch)
                        {
                            BroadcastMatchState();
                        }

                        SendCommandReply(peer, isServerLocal, "[PropHunt] Reset rules and balance config to defaults.");
                    }
                    else
                    {
                        SendCommandReply(peer, isServerLocal, "[PropHunt] Usage: /ph profile <save <name>|load <name>|list|reset>");
                    }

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
                        if (key == "maxspeed" || key == "maxhiderspeed" || key == "maxhiderspeedmultiplier")
                        {
                            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(PropHuntConfig.EffectiveMaxHiderSpeedMultiplier);
                        }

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

        private static bool IsFromAuthoritativeServer(long sender)
        {
            return ZNet.instance != null &&
                   (ZNet.instance.IsServer() ||
                    (ZRoutedRpc.instance != null && sender == ZRoutedRpc.instance.GetServerPeerID()));
        }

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
                    HandleDecoyHitServer(sender, zdoId, hitPos);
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
                else if (opCode == ClientJoinSpectatorOpCode)
                {
                    HandleJoinSpectatorServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientPossessPropOpCode)
                {
                    ZDOID targetZdoId = pkg.ReadZDOID();
                    HandlePossessPropServer(sender, isServerLocal: false, targetZdoId);
                }
                else if (opCode == ClientEchoPulseOpCode)
                {
                    HandleEchoPulseServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientHitHiderBotOpCode)
                {
                    int botId = pkg.ReadInt();
                    float damage = pkg.ReadSingle();
                    bool isUtility = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
                    bool applyFreezeSlow = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
                    HandleHitHiderBotServer(sender, isServerLocal: false, botId, damage, isUtility, applyFreezeSlow);
                }
                else if (opCode == ClientAnkleBiterOpCode)
                {
                    Vector3 origin = pkg.ReadVector3();
                    Vector3 forward = pkg.ReadVector3();
                    HandleAnkleBiterServer(sender, isServerLocal: false, origin, forward);
                }
                else if (opCode == ClientHuginBaitOpCode)
                {
                    HandleHuginBaitServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientForsakenSurgeOpCode)
                {
                    HandleForsakenSurgeServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientPortalWarpOpCode)
                {
                    HandlePortalWarpServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientMeadSipOpCode)
                {
                    Vector3 fermPos = pkg.GetPos() < pkg.Size() ? pkg.ReadVector3() : Vector3.zero;
                    HandleMeadSipServer(sender, isServerLocal: false, fermPos);
                }
                else if (opCode == ClientGuessWhoBodySwapOpCode)
                {
                    HandleGuessWhoBodySwapServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientGuessWhoTaskCompleteOpCode)
                {
                    HandleGuessWhoTaskCompleteServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientGuessWhoNpcHitOpCode)
                {
                    byte npcId = pkg.GetPos() < pkg.Size() ? pkg.ReadByte() : (byte)0;
                    HandleGuessWhoNpcHitServer(sender, isServerLocal: false, npcId);
                }
                else if (opCode == ClientMirageSwapOpCode)
                {
                    HandleMirageSwapServer(sender, isServerLocal: false);
                }
                else if (opCode == ClientWardBellRingOpCode)
                {
                    HandleWardBellRingServer(sender, isServerLocal: false);
                }
            }

            yield break;
        }

        private static IEnumerator OnMatchStateClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

            HandleMatchStateClient(pkg);
            yield break;
        }

        private static IEnumerator OnRoundEndServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnRoundEndClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

            TauntAudioManager.HandleTauntClient(pkg);
            yield break;
        }

        private static IEnumerator OnArenaWarpServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnArenaWarpClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

            HandleScoreboardClient(pkg);
            yield break;
        }

        private static IEnumerator OnConfigSyncServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnConfigSyncClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

            HandleConfigSyncClient(pkg);
            yield break;
        }

        private static IEnumerator OnBalanceSyncServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnBalanceSyncClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

            HandleBalanceSyncClient(pkg);
            yield break;
        }

        private static void HandleBalanceSyncClient(ZPackage pkg)
        {
            if (pkg == null || pkg.Size() == 0)
            {
                return;
            }

            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                return;
            }

            byte[] compressed = pkg.ReadByteArray();
            if (compressed != null && compressed.Length > 0)
            {
                PropHuntBalanceConfig.ApplyCompressedBytes(compressed);
            }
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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (opCode == ModeEventBotSync)
            {
                PropHuntBotController.ApplyClientBotSync(pkg);
                return;
            }

            if (opCode == ModeEventHiderBotSync)
            {
                PropHuntBotController.ApplyClientHiderBotSync(pkg);
                return;
            }

            if (opCode == ModeEventStormSync)
            {
                bool active = pkg.ReadBool();
                float cx = pkg.ReadSingle();
                float cy = pkg.ReadSingle();
                float cz = pkg.ReadSingle();
                float radius = pkg.ReadSingle();
                Vector3 center = new Vector3(cx, cy, cz);

                PropHuntState.IsStormRingActive = active;
                PropHuntState.StormRingCenter = center;
                PropHuntState.StormRingRadius = radius;
                if (active)
                {
                    if (radius > 0.5f && PropHuntState.IsOpenWorldMatch)
                    {
                        PropHuntState.ActiveArenaRadius = Mathf.Max(PropHuntState.ActiveArenaRadius, radius);
                    }

                    if (!_hasClientStormRadius || _clientStormRadiusSmoothed <= 0.5f)
                    {
                        _clientStormRadiusSmoothed = radius;
                        _hasClientStormRadius = true;
                    }

                    SkyArenaManager.UpdateOdinStormRingVisual(true, center, _clientStormRadiusSmoothed);
                }
                else
                {
                    _hasClientStormRadius = false;
                    _clientStormRadiusSmoothed = 0f;
                    SkyArenaManager.ClearOdinStormRingVisual();
                }

                return;
            }

            if (opCode == ModeEventRavenSync)
            {
                bool isHugin = pkg.ReadBool();
                Vector3 pos = pkg.ReadVector3();
                float duration = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : RavenVisitDurationSec;
                SkyArenaManager.SpawnOdinRavenVisitVisual(isHugin, pos, duration);
                if (!isHugin)
                {
                    PropHuntTacticalRadar.RecordMuninAlertPing(pos, duration);
                }

                return;
            }

            if (opCode == ModeEventArenaGadgetsSync)
            {
                bool active = pkg.ReadBool();
                Vector3 portalA = pkg.ReadVector3();
                Vector3 portalB = pkg.ReadVector3();
                int fermCount = pkg.ReadInt();
                ActiveFermenterPositions.Clear();
                for (int i = 0; i < fermCount; i++)
                {
                    ActiveFermenterPositions.Add(pkg.ReadVector3());
                }

                _arenaGadgetsActive = active;
                _portalAPos = portalA;
                _portalBPos = portalB;
                if (active)
                {
                    SkyArenaManager.SyncArenaGadgetVisuals(true, _portalAPos, _portalBPos, ActiveFermenterPositions);
                    PropHuntTacticalRadar.SetPortalsAndFermenters(_portalAPos, _portalBPos, ActiveFermenterPositions);
                    if (PropHuntConfig.EffectiveWardBellEnabled && PropHuntState.IsRoundActive)
                    {
                        SkyArenaManager.SyncWardBellVisual(true, SkyArenaManager.ArenaOrigin);
                        PropHuntTacticalRadar.SetWardBellPosition(true, SkyArenaManager.ArenaOrigin);
                    }
                }
                else
                {
                    SkyArenaManager.ClearArenaGadgetVisuals();
                    PropHuntTacticalRadar.SetPortalsAndFermenters(Vector3.zero, Vector3.zero, null);
                    if (PropHuntConfig.EffectiveWardBellEnabled && PropHuntState.IsRoundActive)
                    {
                        SkyArenaManager.SyncWardBellVisual(true, SkyArenaManager.ArenaOrigin);
                        PropHuntTacticalRadar.SetWardBellPosition(true, SkyArenaManager.ArenaOrigin);
                    }
                }

                return;
            }

            if (opCode == ModeEventPortalWarp)
            {
                Vector3 portalA = pkg.ReadVector3();
                Vector3 portalB = pkg.ReadVector3();
                SkyArenaManager.PlayPortalWarpEffect(portalA);
                SkyArenaManager.PlayPortalWarpEffect(portalB);
                return;
            }

            if (opCode == ModeEventMeadSip)
            {
                long targetPlayerId = pkg.ReadLong();
                Vector3 fermPos = pkg.ReadVector3();
                bool isLightfoot = pkg.ReadBool();
                float duration = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : MeadBuffDurationSeconds;
                float cooldown = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : MeadCooldownSeconds;

                PlayGuardedLocalSfx(fermPos, "sfx_potion_health_medium", 3.5f);

                Player meadLocal = Player.m_localPlayer;
                if (meadLocal != null && meadLocal.GetPlayerID() == targetPlayerId)
                {
                    _localMeadCooldownRemaining = Mathf.Max(1f, cooldown);
                    PropHuntState.LocalMeadBuffRemaining = Mathf.Max(1f, duration);
                    PropHuntState.LocalMeadIsLightfoot = isLightfoot;
                    PropHuntState.LocalMeadBuffLabel = isLightfoot
                        ? "Lightfoot Mead (+Jump)"
                        : "Ratatosk Mead (+Speed)";
                    meadLocal.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Tapped {PropHuntState.LocalMeadBuffLabel} ({duration:0}s)!",
                        0,
                        null,
                        false);
                }

                return;
            }

            if (opCode == ModeEventGuessWhoNpcSync)
            {
                GuessWhoNpcController.ApplyNpcSyncClient(pkg);
                return;
            }

            if (opCode == ModeEventGuessWhoHiderTasks)
            {
                GuessWhoNpcController.ApplyHiderTasksClient(pkg);
                Player taskLocal = Player.m_localPlayer;
                if (taskLocal != null &&
                    PropHuntState.IsRoundActive &&
                    PropHuntState.CurrentMode == MatchMode.GuessWho &&
                    PropHuntState.GetRole(taskLocal) == PlayerRole.Hider &&
                    PropHuntState.IsAlive(taskLocal))
                {
                    byte variant = (byte)PropHuntState.LocalGuessWhoVariantId;
                    PropHuntState.SetGuessWhoVariant(taskLocal, variant);
                    DisguiseVisualController.ApplyGuessWhoVariantVisual(taskLocal, variant);
                }

                return;
            }

            if (opCode == ModeEventGuessWhoHiderVariants)
            {
                int count = Mathf.Clamp(pkg.ReadInt(), 0, 64);
                var map = new Dictionary<long, byte>(count);
                for (int i = 0; i < count; i++)
                {
                    if (pkg.GetPos() + 9 > pkg.Size())
                    {
                        break;
                    }

                    long pid = pkg.ReadLong();
                    byte vid = pkg.ReadByte();
                    if (pid != 0L)
                    {
                        map[pid] = vid;
                    }
                }

                PropHuntState.SetSyncedGuessWhoVariants(map);

                if (!GUIManager.IsHeadless())
                {
                    List<Player> allPlayers = Player.GetAllPlayers();
                    if (allPlayers != null)
                    {
                        for (int i = 0; i < allPlayers.Count; i++)
                        {
                            if (allPlayers[i] != null)
                            {
                                DisguiseVisualController.SyncDisguiseVisuals(allPlayers[i]);
                            }
                        }
                    }
                }

                return;
            }

            if (opCode == ModeEventWardBellRing)
            {
                Vector3 bellPos = pkg.ReadVector3();
                float cooldownSec = pkg.ReadSingle();
                int count = Mathf.Clamp(pkg.ReadInt(), 0, 16);

                PropHuntState.LocalWardBellCooldownRemaining = Mathf.Max(0f, cooldownSec);
                SkyArenaManager.PlayWardBellGongEffect(bellPos);
                PropHuntTacticalRadar.RecordWardBellPulse(bellPos, 3.5f);

                for (int i = 0; i < count; i++)
                {
                    if (pkg.GetPos() >= pkg.Size())
                    {
                        break;
                    }

                    Vector3 shiverPos = pkg.ReadVector3();
                    SkyArenaManager.PlayWardBellShiverEffect(shiverPos);
                }

                return;
            }

            if (opCode == ModeEventMirageSwap)
            {
                long targetPlayerId = pkg.ReadLong();
                Vector3 newPlayerPos = pkg.ReadVector3();
                float newPlayerYaw = pkg.ReadSingle();
                Vector3 oldPlayerPos = pkg.ReadVector3();
                float cooldownSec = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 18.0f;
                string propPrefabName = pkg.GetPos() < pkg.Size() ? pkg.ReadString() : string.Empty;

                Player mirageLocal = Player.m_localPlayer;
                Player swappedPlayer = null;
                List<Player> allMiragePlayers = Player.GetAllPlayers();
                if (allMiragePlayers != null)
                {
                    for (int i = 0; i < allMiragePlayers.Count; i++)
                    {
                        Player cand = allMiragePlayers[i];
                        if (cand != null && cand.GetPlayerID() == targetPlayerId)
                        {
                            swappedPlayer = cand;
                            break;
                        }
                    }
                }

                if (swappedPlayer == null && mirageLocal != null && mirageLocal.GetPlayerID() == targetPlayerId)
                {
                    swappedPlayer = mirageLocal;
                }

                if (string.IsNullOrEmpty(propPrefabName) && swappedPlayer != null)
                {
                    int localDisguiseHash = PropHuntState.GetDisguiseHash(swappedPlayer);
                    if (localDisguiseHash != 0 &&
                        PropWhitelist.TryGetEntry(localDisguiseHash, out PropWhitelistEntry propEntry) &&
                        propEntry != null &&
                        !string.IsNullOrEmpty(propEntry.PrefabName))
                    {
                        propPrefabName = propEntry.PrefabName;
                    }
                }

                SkyArenaManager.PlayMirageSwapEffect(
                    oldPlayerPos,
                    newPlayerPos,
                    string.IsNullOrEmpty(propPrefabName) ? null : propPrefabName);

                if (mirageLocal != null &&
                    mirageLocal.GetPlayerID() == targetPlayerId &&
                    PropHuntState.IsActiveHunt &&
                    PropHuntState.GetRole(mirageLocal) == PlayerRole.Hider &&
                    PropHuntState.IsAlive(mirageLocal))
                {
                    PropHuntState.LocalMirageSwapCooldownRemaining = Mathf.Max(0f, cooldownSec);
                    PropOrbitCameraPatches.ForceUnlockPositionForPull(mirageLocal);
                    CharacterSnapshotService.WarpPlayerImmediate(
                        mirageLocal,
                        newPlayerPos + Vector3.up * 0.12f,
                        Quaternion.Euler(0f, newPlayerYaw, 0f));
                    PropHuntState.SetLockedYaw(mirageLocal, newPlayerYaw);
                    mirageLocal.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Loki's Mirage Swap! ({cooldownSec:0}s cooldown)",
                        0,
                        null,
                        false);
                }

                if (swappedPlayer != null)
                {
                    DisguiseVisualController.TriggerMirageArrivalPop(swappedPlayer);
                }

                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null)
            {
                return;
            }

            switch (opCode)
            {
                case ModeEventGuessWhoBodySwapGrant:
                {
                    Vector3 newPos = pkg.ReadVector3();
                    byte newVariantId = pkg.ReadByte();
                    float cooldownSec = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 4.0f;

                    if (!PropHuntState.IsRoundActive ||
                        PropHuntState.CurrentMode != MatchMode.GuessWho ||
                        PropHuntState.GetRole(local) != PlayerRole.Hider ||
                        !PropHuntState.IsAlive(local))
                    {
                        return;
                    }

                    PropHuntState.LocalGuessWhoVariantId = newVariantId;
                    PropHuntState.SetGuessWhoVariant(local, newVariantId);
                    PropHuntState.LocalGuessWhoSwapCooldownRemaining = Mathf.Max(0f, cooldownSec);
                    PropOrbitCameraPatches.ForceUnlockPositionForPull(local);
                    CharacterSnapshotService.WarpPlayerImmediate(local, newPos + Vector3.up * 0.1f, local.transform.rotation);
                    DisguiseVisualController.ApplyGuessWhoVariantVisual(local, newVariantId);
                    DisguiseVisualController.PlayLocalGuessWhoSwapShimmer(newPos);
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Body-Swapped into villager! ({cooldownSec:0.#}s cooldown)",
                        0,
                        null,
                        false);
                    break;
                }

                case ModeEventGuessWhoTaskReward:
                {
                    int completed = pkg.ReadInt();
                    int total = pkg.ReadInt();
                    float bonusScore = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 30f;

                    PropHuntState.LocalGuessWhoTasksCompleted = completed;
                    PropHuntState.LocalGuessWhoTasksTotal = total;
                    PropHuntState.LocalSmokeCharges = Mathf.Min(MaxSmokeChargeCap, PropHuntState.LocalSmokeCharges + 1);
                    AddLocalForsakenCharge(25f);
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Task Complete ({completed}/{total})! (+{bonusScore:0} pts, +1 Smoke Puff)",
                        0,
                        null,
                        false);
                    break;
                }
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
                    SpectatorDeathPatches.ResetBotSpectateTarget();
                    SeekerLoadoutService.StripTemporaryKitItems(local);
                    ForcedPvpPatches.ResetFrostSlow();
                    ForcedPvpPatches.ResetEchoAndTrapTimers();

                    PropHuntState.SetRole(local, PlayerRole.Hider);
                    PropHuntState.SetAlive(local, true);
                    PropHuntState.SetPlayerPetrified(local, false);
                    PropHuntState.SetDisguiseHash(local, 0);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.SetHoverText(local, string.Empty);

                    PropHuntState.LocalForsakenCharge = 0f;
                    PropHuntState.LocalForsakenActiveRemaining = 0f;
                    PropHuntState.LocalMeadBuffRemaining = 0f;
                    PropHuntState.LocalMeadBuffLabel = string.Empty;
                    PropHuntState.LocalMeadIsLightfoot = false;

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

                    // Delay fallback disguise until after warp floor-ready settle so CanFitPropBounds never races warp hold.
                    CancelTagSwapDisguiseRoutine();
                    if (Plugin.Instance != null)
                    {
                        _tagSwapDisguiseRoutine = Plugin.Instance.StartCoroutine(DelayedTagSwapFallbackDisguiseRoutine(local));
                    }
                    else
                    {
                        PropSampler.TryApplyFallbackDisguise(local);
                    }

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

                case ModeEventBotHit:
                {
                    long targetPlayerId = pkg.ReadLong();
                    Vector3 botPos = pkg.ReadVector3();
                    float damage = pkg.ReadSingle();
                    if (local.GetPlayerID() != targetPlayerId ||
                        !PropHuntState.IsActiveHunt ||
                        PropHuntState.GetRole(local) != PlayerRole.Hider ||
                        !PropHuntState.IsAlive(local) ||
                        PropHuntState.IsPlayerPetrified(local))
                    {
                        return;
                    }

                    Vector3 dir = local.transform.position - botPos;
                    dir.y = 0f;
                    dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

                    var hit = new HitData();
                    hit.m_damage.m_blunt = Mathf.Max(1f, damage);
                    hit.m_point = local.transform.position + Vector3.up * 0.6f;
                    hit.m_dir = dir;
                    hit.m_pushForce = 3f;
                    local.Damage(hit);
                    break;
                }

                case ModeEventDecoyBoobyTrap:
                {
                    float slowDuration = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 1.2f;
                    if (PropHuntState.IsActiveHunt && PropHuntState.LocalRole == PlayerRole.Seeker)
                    {
                        ForcedPvpPatches.ApplyLocalDecoyBoobyTrapSlow(slowDuration);
                        local.Message(MessageHud.MessageType.TopLeft, "BOOBY-TRAP DECOY! Movement slowed!", 0, null, false);
                    }
                    break;
                }

                case ModeEventEchoWarning:
                {
                    float distMeters = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 10f;
                    if (PropHuntState.IsActiveHunt &&
                        PropHuntState.GetRole(local) == PlayerRole.Hider &&
                        PropHuntState.IsAlive(local) &&
                        !PropHuntState.IsPlayerPetrified(local))
                    {
                        PropHuntHud.ShowCenterNotification($"SEEKER ECHO DETECTED ({distMeters:0}m)!");
                        local.Message(MessageHud.MessageType.TopLeft, $"A Seeker echoed nearby ({distMeters:0}m away)!", 0, null, false);
                    }
                    break;
                }

                case ModeEventAnkleBiterTrip:
                {
                    Vector3 knockDir = pkg.ReadVector3();
                    float stunSeconds = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : PropHuntConfig.EffectiveAnkleBiterStunSeconds;
                    if (PropHuntState.IsActiveHunt && PropHuntState.LocalRole == PlayerRole.Seeker)
                    {
                        ForcedPvpPatches.ApplyLocalAnkleBiterTrip(knockDir, stunSeconds);
                        PropHuntHud.ShowCenterNotification("ANKLE-BIT! TRIPPED BY A SMALL PROP!");
                    }
                    break;
                }

                case ModeEventForsakenSurgeGranted:
                {
                    float duration = pkg.GetPos() < pkg.Size()
                        ? pkg.ReadSingle()
                        : PropHuntConfig.EffectiveForsakenSurgeDurationSeconds;
                    PlayerRole localRole = PropHuntState.GetRole(local);
                    PropHuntState.LocalForsakenCharge = 0f;
                    PropHuntState.LocalForsakenActiveRemaining = Mathf.Max(1f, duration);

                    if (localRole == PlayerRole.Seeker)
                    {
                        PlayGuardedLocalSfxWithFallback(local.transform.position, "sfx_power_bonemass", "sfx_GP_Activation", 4f);
                        PropHuntHud.ShowCenterNotification($"BONEMASS'S RESOLVE! ({duration:0.#}s)");
                    }
                    else
                    {
                        PlayGuardedLocalSfxWithFallback(local.transform.position, "sfx_power_eikthyr", "sfx_GP_Activation", 4f);
                        PropHuntHud.ShowCenterNotification($"EIKTHYR'S BOLT! ({duration:0.#}s)");
                    }

                    HiderAbilityController.PlayLocalForsakenSurgeVfx(localRole);
                    break;
                }

                case ModeEventMuninSurvivalReward:
                {
                    PropHuntState.LocalSmokeCharges = Mathf.Min(MaxSmokeChargeCap, PropHuntState.LocalSmokeCharges + 1);
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Survived Munin's Gaze! (+40 pts, +1 Smoke Puff — {PropHuntState.LocalSmokeCharges} ready)",
                        0,
                        null,
                        false);
                    break;
                }

                case ModeEventForsakenChargeBonus:
                {
                    float delta = pkg.GetPos() < pkg.Size() ? pkg.ReadSingle() : 0f;
                    if (delta > 0f)
                    {
                        AddLocalForsakenCharge(delta);
                    }
                    break;
                }

                case ModeEventDecoyState:
                {
                    bool hasActiveDecoy = pkg.ReadBool();
                    byte reason = pkg.GetPos() < pkg.Size() ? pkg.ReadByte() : DecoyStateReasonSync;
                    PropHuntHud.SetLocalDecoyCloneActive(hasActiveDecoy);
                    if (!hasActiveDecoy)
                    {
                        if (reason == DecoyStateReasonNoDecoyForMirage)
                        {
                            ShowNoActiveDecoyMirageToast();
                        }
                        else if (reason == DecoyStateReasonDestroyed &&
                                 PropHuntState.IsActiveHunt &&
                                 PropHuntState.GetRole(local) == PlayerRole.Hider)
                        {
                            local.Message(
                                MessageHud.MessageType.TopLeft,
                                "Your Decoy Clone was destroyed by a Seeker!",
                                0,
                                null,
                                false);
                        }
                    }
                    break;
                }
            }
        }

        private static IEnumerator DelayedTagSwapFallbackDisguiseRoutine(Player targetPlayer)
        {
            yield return null;
            float waited = 0f;
            while (CharacterSnapshotService.IsWarpHoldActive && waited < 1.5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return new WaitForFixedUpdate();
            _tagSwapDisguiseRoutine = null;

            if (targetPlayer == null ||
                targetPlayer != Player.m_localPlayer ||
                !PropHuntState.IsActiveHunt ||
                PropHuntState.CurrentMode != MatchMode.TagSwap ||
                PropHuntState.GetRole(targetPlayer) != PlayerRole.Hider ||
                !PropHuntState.IsAlive(targetPlayer))
            {
                yield break;
            }

            if (PropHuntState.GetDisguiseHash(targetPlayer) == 0)
            {
                PropSampler.TryApplyFallbackDisguise(targetPlayer);
            }
        }

        private static IEnumerator OnKillFeedServer(long sender, ZPackage pkg)
        {
            yield break;
        }

        private static IEnumerator OnKillFeedClient(long sender, ZPackage pkg)
        {
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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
            if (!IsFromAuthoritativeServer(sender))
            {
                yield break;
            }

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

            bool prevOpenWorld = PropHuntState.IsOpenWorldMatch;
            bool prevIndoorHall = SkyArenaManager.IsIndoorHallArenaName(PropHuntState.ActiveArenaName);
            bool nextOpenWorld = nextPhase != PropHuntPhase.Lobby &&
                                 nextPhase != PropHuntPhase.Reset &&
                                 (SkyArenaManager.IsOpenWorldArenaName(activeArenaName) ||
                                  (ZNet.instance != null && ZNet.instance.IsServer() && prevOpenWorld));
            bool nextIndoorHall = nextPhase != PropHuntPhase.Lobby &&
                                  nextPhase != PropHuntPhase.Reset &&
                                  SkyArenaManager.IsIndoorHallArenaName(activeArenaName);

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
            PropHuntState.IsOpenWorldMatch = nextOpenWorld;
            if (nextOpenWorld)
            {
                PropHuntState.ActiveArenaRadius = Mathf.Max(PropHuntState.ActiveArenaRadius, PropHuntConfig.EffectiveOpenWorldRadius);
                SkyArenaManager.SyncOpenWorldRunicBoundaryVisual(true, arenaOrigin, PropHuntState.ActiveArenaRadius);
                SkyArenaManager.ClearGreatHallCustomDecorVisual();
            }
            else
            {
                if (prevOpenWorld)
                {
                    SkyArenaManager.ClearOpenWorldRunicBoundaryVisual();
                }

                if (nextPhase != PropHuntPhase.Lobby &&
                    nextPhase != PropHuntPhase.Reset &&
                    arenaOrigin.sqrMagnitude > 1f)
                {
                    SkyArenaManager.SyncGreatHallCustomDecorVisual(true, arenaOrigin, activeArenaName);
                }
                else
                {
                    SkyArenaManager.ClearGreatHallCustomDecorVisual();
                }
            }
            if (prevOpenWorld != nextOpenWorld || prevIndoorHall != nextIndoorHall || previousPhase != nextPhase)
            {
                PropWhitelist.Initialize();
            }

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
            bool isUnassignedLateJoiner = localAssignedRole == PlayerRole.None &&
                                          !CharacterSnapshotService.HasActiveSnapshot &&
                                          !PropHuntState.IsLocalSpectatingLateJoin;

            if (nextPhase != PropHuntPhase.Lobby && nextPhase != PropHuntPhase.Reset)
            {
                PropHuntState.SetCrossModActiveFlag(true);
            }

            if (local != null)
            {
                // Late-joining player who requested to spectate an in-progress round
                if (localAssignedRole == PlayerRole.Spectator &&
                    !PropHuntState.IsLocalSpectatingLateJoin &&
                    PropHuntState.GetRole(local) == PlayerRole.None &&
                    (nextPhase == PropHuntPhase.PreHide || nextPhase == PropHuntPhase.ActiveHunt || nextPhase == PropHuntPhase.RoundEnd))
                {
                    if (!CharacterSnapshotService.HasActiveSnapshot)
                    {
                        CharacterSnapshotService.CaptureLocalSnapshot(local);
                    }

                    PropHuntState.IsLocalSpectatingLateJoin = true;
                    PropHuntState.SetRole(local, PlayerRole.Spectator);
                    PropHuntState.SetAlive(local, false);
                    PropHuntState.SetDisguiseHash(local, 0);
                    PropHuntState.SetPositionLocked(local, false);
                    PropHuntState.SetPlayerPetrified(local, false);
                    ForcedPvpPatches.EnsureLocalPvp(false);
                    PropHuntHud.ShowCenterNotification("SPECTATING ACTIVE ROUND");
                }

                if (nextPhase == PropHuntPhase.PreHide && previousPhase != PropHuntPhase.PreHide)
                {
                    if (isUnassignedLateJoiner)
                    {
                        if (!_notifiedLateJoinThisRound)
                        {
                            _notifiedLateJoinThisRound = true;
                            string menuKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.MenuKey, KeyCode.F4);
                            local.Message(
                                MessageHud.MessageType.TopLeft,
                                $"[PropHunt] Round in progress — press [{menuKeyLabel}] or type /ph spectate to watch!",
                                0,
                                null,
                                false);
                        }
                    }
                    else
                    {
                        if (!CharacterSnapshotService.HasActiveSnapshot)
                        {
                            CharacterSnapshotService.CaptureLocalSnapshot(local);
                        }

                        CharacterSnapshotService.ClearMatchWeatherDebuffs(local);

                        DisguiseVisualController.ClearDisguise(local);
                        PropColliderController.RestoreOriginalCollider(local);
                        PropOrbitCameraPatches.ResetOrbit();
                        SpectatorDeathPatches.ExitSpectatorMode(local);
                        TauntAudioManager.ResetTimers();
                        HiderAbilityController.ResetLocalRoundCharges();
                        ForcedPvpPatches.ResetEchoAndTrapTimers();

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
                            string disguiseKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G);
                            string lockKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.LockPositionKey, KeyCode.F);
                            string tauntKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.TauntKey, KeyCode.T);
                            string msg = nextMode == MatchMode.PracticeHider
                                ? $"HIDER PRACTICE! Press [{disguiseKeyLabel}] on props to disguise, [{lockKeyLabel}] to lock, [{tauntKeyLabel}] to taunt!"
                                : $"You are a HIDER! Aim at a prop and press [{disguiseKeyLabel}] to disguise!";
                            PropHuntHud.ShowCenterNotification(msg);
                        }
                        else
                        {
                            SeekerLoadoutService.StripTemporaryKitItems(local);
                            local.m_stamina = local.GetMaxStamina();
                        }

                        StealthLeakPatches.PurgeHiderEnemyHuds();
                    }
                }
                else if (nextPhase == PropHuntPhase.ActiveHunt && previousPhase != PropHuntPhase.ActiveHunt)
                {
                    if (isUnassignedLateJoiner)
                    {
                        if (!_notifiedLateJoinThisRound)
                        {
                            _notifiedLateJoinThisRound = true;
                            string menuKeyLabel = PropHuntConfig.FormatConfigKey(PropHuntConfig.MenuKey, KeyCode.F4);
                            local.Message(
                                MessageHud.MessageType.TopLeft,
                                $"[PropHunt] Round in progress — press [{menuKeyLabel}] or type /ph spectate to watch!",
                                0,
                                null,
                                false);
                        }
                    }
                    else
                    {
                        CharacterSnapshotService.ClearMatchWeatherDebuffs(local);
                        ForcedPvpPatches.EnsureLocalPvp(nextMode.IsCompetitive());
                        StealthLeakPatches.PurgeHiderEnemyHuds();

                        if (PropHuntConfig.EffectiveWardBellEnabled && !GUIManager.IsHeadless())
                        {
                            SkyArenaManager.SyncWardBellVisual(true, SkyArenaManager.ArenaOrigin);
                            PropHuntTacticalRadar.SetWardBellPosition(true, SkyArenaManager.ArenaOrigin);
                        }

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
                                        : nextMode == MatchMode.HunterRevenge
                                            ? "HUNTER REVENGE! Watch your ankles — Small props can tackle & stun you!"
                                            : nextMode == MatchMode.StormRoyale
                                                ? "ODIN'S STORM ROYALE! Hunt props as the storm ring closes in!"
                                                : nextMode == MatchMode.WispHunt
                                                    ? "WISPLIGHT HUNT! Your Wisplight pierces the Mistlands shroud!"
                                                    : nextMode == MatchMode.GuessWho
                                                        ? "GUESS WHO! Spot the impostor Hiders in the villager crowd — hitting innocents hurts 1.5x!"
                                                        : "HUNT STARTED! Find and eliminate the disguised props!";
                            PropHuntHud.ShowCenterNotification(msg);
                        }
                        else if (currentRole == PlayerRole.Hider)
                        {
                            if (nextMode != MatchMode.GuessWho &&
                                PropHuntState.IsAlive(local) &&
                                PropHuntState.GetDisguiseHash(local) == 0)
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
                                            : nextMode == MatchMode.HunterRevenge
                                                ? "HUNTER REVENGE! Disguise as a Small prop to Ankle-Biter Tackle Seekers!"
                                                : nextMode == MatchMode.StormRoyale
                                                    ? "ODIN'S STORM ROYALE! Stay inside the shrinking lightning ring!"
                                                    : nextMode == MatchMode.WispHunt
                                                        ? "WISPLIGHT HUNT! Hide in the shroud — watch out for approaching Wisplights!"
                                                        : nextMode == MatchMode.GuessWho
                                                            ? $"GUESS WHO! Blend into the crowd — [{PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G)}] Body-Swap with NPCs, [{PropHuntHud.GetUseKeyLabel()}] complete glowing tasks!"
                                                            : "Seekers released! Stay hidden!";
                            PropHuntHud.ShowCenterNotification(msg);
                        }
                    }
                }
                else if (nextPhase == PropHuntPhase.Lobby && previousPhase != PropHuntPhase.Lobby)
                {
                    PerformClientMatchCleanup(local);
                }
            }
            else if (nextPhase == PropHuntPhase.Lobby && previousPhase != PropHuntPhase.Lobby)
            {
                CancelTagSwapDisguiseRoutine();
                _lastParsedRoleCsv = null;
                _lastParsedLocalId = 0L;
                _localMapVoteIndex = -1;
                _notifiedLateJoinThisRound = false;
                PropHuntState.IsLocalSpectatingLateJoin = false;
                PropHuntState.SetCrossModActiveFlag(false);
                PropHuntBotController.ClearClientBots();
                GuessWhoNpcController.ClearClientVisuals();
                SkyArenaManager.ClearOdinStormRingVisual();
                SkyArenaManager.ClearWisplightShroudVisual();
                SkyArenaManager.ClearOdinRavenVisuals();
                SkyArenaManager.ClearArenaGadgetVisuals();
                SkyArenaManager.ClearGreatHallCustomDecorVisual();
                _wisplightVisualActive = false;
                _arenaGadgetsActive = false;
                ActiveFermenterPositions.Clear();
                _hasClientStormRadius = false;
                _clientStormRadiusSmoothed = 0f;
                ResetLocalTwistTimers();
                PropHuntState.IsStormRingActive = false;
                PropHuntState.StormRingRadius = 0f;
                SkyArenaManager.ResetDaylightOverride();
                ForcedPvpPatches.ResetEchoAndTrapTimers();
                HiderAbilityController.ResetAll();
                PropHuntMenuPanel.ResetState();
                PropWhitelist.Initialize();
                PropHuntState.ResetAllState();
            }
        }

        private static void PerformClientMatchCleanup(Player local)
        {
            CancelTagSwapDisguiseRoutine();
            _lastHandledClientPhase = PropHuntPhase.Lobby;
            _lastParsedRoleCsv = null;
            _lastParsedLocalId = 0L;
            _localMapVoteIndex = -1;
            _notifiedLateJoinThisRound = false;

            bool hadLocalParticipation = CharacterSnapshotService.HasActiveSnapshot ||
                                         PropHuntState.IsLocalSpectatingLateJoin ||
                                         (local != null && PropHuntState.GetRole(local) != PlayerRole.None);

            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();
            SpectatorDeathPatches.ExitAllSpectators();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();
            HoverSpoofPatches.ClearAllSpoofProxies();
            PropHuntBotController.ClearClientBots();
            GuessWhoNpcController.ClearClientVisuals();
            SkyArenaManager.ClearOdinStormRingVisual();
            SkyArenaManager.ClearWisplightShroudVisual();
            SkyArenaManager.ClearOdinRavenVisuals();
            SkyArenaManager.ClearArenaGadgetVisuals();
            SkyArenaManager.ClearGreatHallCustomDecorVisual();
            PropHuntTacticalRadar.ClearRoundMarkers();
            _wisplightVisualActive = false;
            _arenaGadgetsActive = false;
            ActiveFermenterPositions.Clear();
            _hasClientStormRadius = false;
            _clientStormRadiusSmoothed = 0f;
            ResetLocalTwistTimers();
            PropHuntState.IsStormRingActive = false;
            PropHuntState.StormRingRadius = 0f;
            TauntAudioManager.ResetTimers();
            HiderAbilityController.ResetAll();
            PropSampler.ResetCooldown();
            SkyArenaManager.ResetDaylightOverride();
            ForcedPvpPatches.ResetFrostSlow();
            ForcedPvpPatches.ResetEchoAndTrapTimers();

            if (hadLocalParticipation)
            {
                SeekerLoadoutService.StripTemporaryKitItems(local);

                if (local != null && CharacterSnapshotService.HasActiveSnapshot)
                {
                    CharacterSnapshotService.RestoreLocalSnapshot(local);
                }
                else
                {
                    ForcedPvpPatches.EnsureLocalPvp(false);
                }

                ForcedPvpPatches.ResetPvpLock();
            }

            PropHuntState.IsLocalSpectatingLateJoin = false;
            PropHuntState.SetCrossModActiveFlag(false);
            PropHuntHud.ResetHudState();
            PropHuntMenuPanel.ResetState();
            PropWhitelist.Initialize();
            PropHuntState.ResetAllState();

            if (hadLocalParticipation && Game.instance != null)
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

            // Reveal all disguised Hiders and clear client bot proxies at round end
            DisguiseVisualController.ClearAllDisguises();
            PropColliderController.RestoreAllColliders();
            PropHuntBotController.ClearClientBots();
            GuessWhoNpcController.ClearClientVisuals();
            SkyArenaManager.ClearOdinStormRingVisual();
            SkyArenaManager.ClearWisplightShroudVisual();
            SkyArenaManager.ClearOdinRavenVisuals();
            SkyArenaManager.ClearArenaGadgetVisuals();
            PropHuntTacticalRadar.ClearRoundMarkers();
            _wisplightVisualActive = false;
            _arenaGadgetsActive = false;
            ActiveFermenterPositions.Clear();
            _hasClientStormRadius = false;
            _clientStormRadiusSmoothed = 0f;
            ResetLocalTwistTimers();
            PropHuntState.IsStormRingActive = false;
            PropHuntState.StormRingRadius = 0f;
            CancelTagSwapDisguiseRoutine();

            Player local = Player.m_localPlayer;
            bool isLocalParticipating = CharacterSnapshotService.HasActiveSnapshot ||
                                        PropHuntState.IsLocalSpectatingLateJoin ||
                                        (local != null && PropHuntState.GetRole(local) != PlayerRole.None);

            if (local != null && isLocalParticipating)
            {
                PropHuntState.SetDisguiseHash(local, 0);
                PropHuntState.SetPositionLocked(local, false);
                PropHuntState.SetPlayerPetrified(local, false);
            }

            PropHuntState.FreezeRescueProgress01 = 0f;
            PropHuntState.PropRouletteNextMorphSec = 0f;
            ForcedPvpPatches.ResetFrostSlow();
            ForcedPvpPatches.ResetEchoAndTrapTimers();
            PropOrbitCameraPatches.ResetOrbit();
            PropOrbitCameraPatches.ReleaseAllBodyLocks();

            if (isLocalParticipating)
            {
                ForcedPvpPatches.EnsureLocalPvp(false);
            }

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
                int survivalScore = pkg.GetPos() < pkg.Size() ? pkg.ReadInt() : 0;

                PlayerRole role = ParsePlayerRole(roleInt);

                entries.Add(new PropHuntHud.ScoreboardEntry
                {
                    PlayerName = name,
                    Role = role,
                    Wins = wins,
                    Eliminations = elims,
                    Alive = alive,
                    SurvivalScore = survivalScore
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
                case MatchMode.HunterRevenge:
                case MatchMode.StormRoyale:
                case MatchMode.WispHunt:
                case MatchMode.GuessWho:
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

        private static Vector3? ResolveAdminCommandAnchorPosition(ZNetPeer peer, bool isServerLocal)
        {
            if (isServerLocal)
            {
                if (!GUIManager.IsHeadless() && Player.m_localPlayer != null && !Player.m_localPlayer.IsDead())
                {
                    return Player.m_localPlayer.transform.position;
                }

                return null;
            }

            if (peer != null && !peer.m_characterID.IsNone() && ZDOMan.instance != null)
            {
                ZDO charZdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (charZdo != null && charZdo.IsValid())
                {
                    return charZdo.GetPosition();
                }
            }

            return null;
        }

        [HarmonyPatch(typeof(Chat), nameof(Chat.SendText), new[] { typeof(Talker.Type), typeof(string) })]
        [HarmonyPriority(Priority.High)]
        private static class OpenWorldAndConfigChatCommandPatch
        {
            private static bool Prefix(Chat __instance, string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                {
                    return true;
                }

                string trimmed = text.Trim();
                if (!trimmed.StartsWith("/ph ", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string remainder = trimmed.Substring(4).Trim();
                if (string.IsNullOrEmpty(remainder))
                {
                    return true;
                }

                bool isHere = remainder.Equals("here", StringComparison.OrdinalIgnoreCase) ||
                              remainder.StartsWith("here ", StringComparison.OrdinalIgnoreCase);
                bool isConfig = remainder.Equals("config", StringComparison.OrdinalIgnoreCase) ||
                                remainder.StartsWith("config ", StringComparison.OrdinalIgnoreCase);
                if (!isHere && !isConfig)
                {
                    return true;
                }

                if (ZNet.instance == null)
                {
                    __instance?.AddString("[PropHunt] Must be in a loaded world to run this command.");
                    return false;
                }

                RequestAdminCommand(remainder);
                if (!ZNet.instance.IsServer())
                {
                    __instance?.AddString($"[PropHunt] Sent /ph {remainder} to server.");
                }

                return false;
            }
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
