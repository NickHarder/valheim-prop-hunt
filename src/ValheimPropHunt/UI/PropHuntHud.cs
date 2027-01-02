using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Audio;
using ValheimPropHunt.Camera;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Disguise;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.UI
{
    public static class PropHuntHud
    {
        private static readonly Color DefaultTopBarColor = new Color(1.0f, 0.886f, 0.580f, 1.0f);
        private static readonly Color WarmParchmentColor = new Color(0.949f, 0.894f, 0.776f, 1.0f);
        private static readonly Color WeatheredDarkOakBgColor = new Color(0.133f, 0.090f, 0.059f, 0.88f);
        private static readonly Color HammeredGoldBorderColor = new Color(0.784f, 0.608f, 0.235f, 0.90f);
        private static readonly Color HammeredGoldActiveBorderColor = new Color(1.0f, 0.851f, 0.490f, 0.98f);
        private static readonly Color HammeredGoldCooldownBorderColor = new Color(0.50f, 0.39f, 0.16f, 0.55f);
        private static readonly Color TopBarOutlineColor = new Color(0.06f, 0.04f, 0.02f, 0.92f);
        private static readonly Color TopBarShadowColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color PreHideCountdownColor = new Color(1.0f, 0.72f, 0.25f, 1f);
        private static readonly Color ActiveHuntCountdownColor = new Color(1.0f, 0.42f, 0.28f, 1f);
        private static readonly Color DefaultBlindfoldColor = Color.white;
        private static readonly Color PetrifiedHintColor = new Color(0.45f, 0.92f, 1.0f, 1f);
        private static readonly Color RescueHintColor = new Color(0.48f, 1.0f, 0.58f, 1f);
        private static readonly Color LateJoinBannerColor = new Color(0.96f, 0.88f, 0.66f, 0.96f);
        private static readonly Color StatusPillGoldColor = new Color(1.0f, 0.886f, 0.580f, 1f);
        private static readonly Color StatusPillCyanColor = new Color(0.55f, 0.94f, 1.0f, 1f);
        private static readonly Color StatusPillAmberColor = new Color(1.0f, 0.74f, 0.28f, 1f);
        private static readonly Color BeehiveVignetteBaseColor = new Color(0.98f, 0.68f, 0.14f, 0.30f);
        private static readonly Color BeehiveBannerColor = new Color(1.0f, 0.82f, 0.26f, 0.96f);
        private static readonly Color AbilityReadyIconColor = Color.white;
        private static readonly Color AbilityCooldownIconColor = new Color(0.62f, 0.56f, 0.48f, 0.46f);
        private static readonly Color AbilityActiveIconColor = new Color(1.0f, 0.886f, 0.580f, 1f);
        private static readonly Color AbilityPillBgNormal = new Color(0.133f, 0.090f, 0.059f, 0.88f);
        private static readonly Color AbilityPillBgActive = new Color(0.24f, 0.17f, 0.08f, 0.94f);
        private static readonly Color AbilityPillBgCooldown = new Color(0.09f, 0.06f, 0.04f, 0.72f);
        private static readonly Color AbilityCooldownTextColor = new Color(0.72f, 0.66f, 0.56f, 0.82f);
        private static readonly Color AbilityCooldownKeyColor = new Color(0.78f, 0.70f, 0.52f, 0.78f);
        private static readonly Color TopBarCharredOakBgColor = new Color(0.094f, 0.063f, 0.041f, 0.82f);
        private static readonly Color TopBarWarmBronzeBorderColor = new Color(0.710f, 0.525f, 0.235f, 0.84f);
        private static readonly Color RadarLegendBgColor = new Color(0.086f, 0.058f, 0.039f, 0.94f);
        private static readonly Color RadarLegendBronzeBorderColor = new Color(0.725f, 0.545f, 0.245f, 0.90f);
        private static readonly Color RadarLegendTextColor = new Color(0.976f, 0.945f, 0.863f, 1.0f);
        private static readonly Color RoleCueHiderColor = new Color(0.62f, 0.96f, 0.72f, 1f);
        private static readonly Color RoleCueSeekerColor = new Color(1.0f, 0.76f, 0.42f, 1f);

        private const int MaxAbilityPillSlots = 8;
        private const int RadarLegendCount = 7;
        public const float RadarLegendVerticalGapPx = 6f;
        private const float RadarLegendHeightPx = 48f;
        private const float RadarLegendDefaultTopOffsetY = -234f;
        private const float RadarLegendDefaultRightOffsetX = -12f;
        private const float RadarLegendDefaultWidthPx = 224f;
        private const float RadarLegendExtraWidthPx = 24f;
        private const float RadarLegendMinExpandedWidthPx = 216f;
        private const float RadarLegendMaxExpandedWidthPx = 256f;
        private const float DisguisePillBottomOffsetY = 128f;
        private const float DisguisePillHeightPx = 26f;
        internal const float LowerDockPromptBottomOffsetY = 132f;
        private const float RoleCueDisplayDurationSec = 14.0f;
        private const float AbilityPillWidth = 104f;
        private const float AbilityPillHeight = 46f;
        private const float AbilityPillSpacing = 8f;

        private struct AbilityPillSlot
        {
            public GameObject Root;
            public Image Background;
            public Outline BorderOutline;
            public Image Icon;
            public Text KeyText;
            public Text StatusText;
            public string LastIconKey;
            public int LastStateCode; // 0=normal, 1=cooldown, 2=active
            public string LastKeyLabel;
            public string LastActionLabel;
            public string LastStatusLabel;
        }

        private static bool _initialized;
        private static bool _isHudHidden;
        private static bool _decoyEventHooked;
        private static bool _localDecoyCloneActive;
        private static HotkeyBar _cachedHotkeyBar;
        private static bool _hotkeyBarHidden;
        private static bool _originalHotkeyBarActive = true;
        private static GameObject _rootObj;
        private static GameObject _blindfoldObj;
        private static Text _blindfoldText;
        private static GameObject _topBarObj;
        private static Image _topBarModeBadgeImage;
        private static MatchMode _lastTopBarBadgeMode = (MatchMode)(-1);
        private static Text _topBarText;
        private static GameObject _statusPillObj;
        private static Text _statusPillText;
        private static GameObject _roleCueBannerObj;
        private static Text _roleCueBannerText;
        private static GameObject _worldPromptObj;
        private static RectTransform _worldPromptRect;
        private static Text _worldPromptText;
        private static string _lastWorldPromptText = string.Empty;
        private static int _lastWorldPromptKind;
        private static int _lastWorldPromptArgA;
        private static int _lastWorldPromptArgB;
        private static string _lastWorldPromptKeyLabel = string.Empty;
        private static readonly StringBuilder WorldPromptSb = new StringBuilder(96);
        private static GameObject _abilityStripObj;
        private static RectTransform _abilityStripRect;
        private static int _lastAbilityStripSlotCount = -1;
        private static readonly AbilityPillSlot[] AbilityPills = new AbilityPillSlot[MaxAbilityPillSlots];
        private static GameObject _disguiseStatePillObj;
        private static RectTransform _disguiseStatePillRect;
        private static Image _disguiseStatePillBg;
        private static Outline _disguiseStatePillOutline;
        private static Text _disguiseStatePillText;
        private static int _lastDisguisePillHash;
        private static bool _lastDisguisePillLocked;
        private static readonly StringBuilder DisguisePillSb = new StringBuilder(64);
        private static GameObject _radarLegendObj;
        private static readonly Image[] RadarLegendIcons = new Image[RadarLegendCount];
        private static float _lastRadarLegendTopOffsetY = float.NaN;
        private static float _lastRadarLegendLeftOffsetX = float.NaN;
        private static float _lastRadarLegendRightOffsetX = float.NaN;
        private static readonly StringBuilder AbilityPillSb = new StringBuilder(24);
        private static GameObject _beehiveVignetteObj;
        private static readonly Image[] BeehiveEdgeImages = new Image[4];
        private static Text _beehiveBannerText;
        private static GameObject _lateJoinBannerObj;
        private static Text _lateJoinBannerText;
        private static GameObject _controlsHintObj;
        private static Text _controlsHintText;
        private static GameObject _roundBannerObj;
        private static Text _roundBannerText;
        private static GameObject _scoreboardObj;
        private static Text _scoreboardText;

        private static readonly List<ScoreboardEntry> ScoreboardEntries = new List<ScoreboardEntry>();
        private static readonly StringBuilder BlindfoldSb = new StringBuilder(256);
        private static readonly StringBuilder TopBarSb = new StringBuilder(256);
        private static readonly StringBuilder StatusPillSb = new StringBuilder(192);
        private static readonly StringBuilder LateJoinSb = new StringBuilder(96);
        private static readonly StringBuilder ControlsHintSb = new StringBuilder(320);
        private static readonly StringBuilder RoundBannerSb = new StringBuilder(384);
        private static readonly StringBuilder ScoreboardSb = new StringBuilder(640);
        private static bool _scoreboardDirty = true;
        private static int _lastScoreboardRound = -1;

        // Session onboarding toast tracking (shown once per session 3s after spawn in Lobby)
        private static bool _onboardingToastShown;
        private static float _lobbyPlayerSpawnTime = -1f;
        private static Player _lastObservedLocalPlayer;

        // Cached keybind strings (zero Enum/KeyCode.ToString() per frame)
        private static KeyCode _cachedDisguiseKey = KeyCode.None;
        private static string _cachedDisguiseKeyLabel;
        private static KeyCode _cachedRotLeftKey = KeyCode.None;
        private static string _cachedRotLeftKeyLabel;
        private static KeyCode _cachedRotRightKey = KeyCode.None;
        private static string _cachedRotRightKeyLabel;
        private static KeyCode _cachedLockKey = KeyCode.None;
        private static string _cachedLockKeyLabel;
        private static KeyCode _cachedTauntKey = KeyCode.None;
        private static string _cachedTauntKeyLabel;
        private static KeyCode _cachedDecoyKey = KeyCode.None;
        private static string _cachedDecoyKeyLabel;
        private static KeyCode _cachedSmokeKey = KeyCode.None;
        private static string _cachedSmokeKeyLabel;
        private static KeyCode _cachedReconKey = KeyCode.None;
        private static string _cachedReconKeyLabel;
        private static KeyCode _cachedTackleKey = KeyCode.None;
        private static string _cachedTackleKeyLabel;
        private static KeyCode _cachedMenuKey = KeyCode.None;
        private static string _cachedMenuKeyLabel;
        private static KeyCode _cachedScoreboardKey = KeyCode.None;
        private static string _cachedScoreboardKeyLabel;
        private static KeyCode _cachedForsakenKey = KeyCode.None;
        private static string _cachedForsakenKeyLabel;
        private static KeyCode _lastLateJoinMenuKey = KeyCode.None;

        // Dirty-state caches for HUD status pill (Forsaken Surge / Mead Buff / Wisplight Shroud / Portal CD / Guess Who)
        private static PropHuntPhase _lastPillPhase = (PropHuntPhase)(-1);
        private static bool _lastPillWisp;
        private static PlayerRole _lastPillRole = (PlayerRole)(-1);
        private static int _lastPillForsakenMode = -1; // 0=none, 1=charging, 2=ready, 3=active
        private static int _lastPillForsakenValue = -1;
        private static KeyCode _lastPillForsakenKey = KeyCode.None;
        private static int _lastPillMeadTenths = -1;
        private static bool _lastPillMeadIsLightfoot;
        private static int _lastPillPortalSec = -1;
        private static bool _lastPillGuessWho;
        private static int _lastPillGwCompleted = -1;
        private static int _lastPillGwTotal = -1;
        private static int _lastPillGwSwapTenths = -1;
        private static KeyCode _lastPillGwKey = KeyCode.None;
        private static bool _lastPillMirageActive;
        private static int _lastPillMirageTenths = -1;
        private static KeyCode _lastPillMirageKey = KeyCode.None;
        private static bool _lastPillHearthDry;

        // Dirty-state caches for HUD texts
        private static int _lastBlindfoldSec = -1;
        private static MatchMode _lastBlindfoldMode = (MatchMode)(-1);
        private static SeekerLoadoutClass _lastBlindfoldLoadout = (SeekerLoadoutClass)(-1);
        private static int _lastBlindfoldPrimaryDmg = -1;
        private static int _lastBlindfoldWhiffHp = -1;

        private static PropHuntPhase _lastRoleCuePhase = (PropHuntPhase)(-1);
        private static PlayerRole _lastRoleCueRole = (PlayerRole)(-1);
        private static MatchMode _lastRoleCueMode = (MatchMode)(-1);
        private static float _roleCueVisibleUntil;

        private static PropHuntPhase _lastTopBarPhase = (PropHuntPhase)(-1);
        private static int _lastTopBarSec = -1;
        private static PlayerRole _lastTopBarRole = (PlayerRole)(-1);
        private static MatchMode _lastTopBarMode = (MatchMode)(-1);
        private static string _lastTopBarArena;
        private static string _lastFormattedArenaRaw;
        private static string _lastFormattedArenaDisplay;
        private static int _lastTopBarCountA = -1;
        private static int _lastTopBarCountB = -1;
        private static int _lastTopBarCountC = -1;
        private static bool _lastTopBarOverdrive;
        private static int _lastTopBarRouletteWarnSec = -1;
        private static bool _lastTopBarStormActive;
        private static bool _lastTopBarStormOutside;
        private static int _lastTopBarStormRadiusMeters = -1;
        private static int _lastTopBarStormDps = -1;

        private static int _lastHintKind;
        private static PropHuntPhase _lastHintPhase = (PropHuntPhase)(-1);
        private static MatchMode _lastHintMode = (MatchMode)(-1);
        private static bool _lastHintLocked;
        private static bool _lastHintPetrified;
        private static int _lastHintRescuePct = -1;
        private static int _lastHintMorphSec = -1;
        private static int _lastHintSwapsRemaining = int.MinValue;
        private static bool _lastHintHasSwapLimit;
        private static int _lastHintTauntSec = -1;
        private static int _lastHintDecoyCharges = -1;
        private static int _lastHintSmokeCharges = -1;
        private static bool _lastHintAnkleBiter;
        private static int _lastHintAnkleBiterSec = -1;
        private static KeyCode _lastHintTackleKey = KeyCode.None;
        private static SeekerLoadoutClass _lastHintSeekerLoadout = (SeekerLoadoutClass)(-1);
        private static SeekerUtilityType _lastHintSeekerUtility = (SeekerUtilityType)(-1);
        private static int _lastHintUtilityCdSec = -1;
        private static bool _lastHintEchoEnabled;
        private static int _lastHintEchoCdSec = -1;
        private static KeyCode _lastHintReconKey = KeyCode.None;
        private static int _lastHintSeekerDmg = -1;
        private static int _lastHintSeekerWhiff = -1;
        private static int _lastHintSeekerHitHeal = -1;
        private static int _lastHintSeekerKillHeal = -1;
        private static KeyCode _lastHintDisguiseKey = KeyCode.None;
        private static KeyCode _lastHintRotLeftKey = KeyCode.None;
        private static KeyCode _lastHintRotRightKey = KeyCode.None;
        private static KeyCode _lastHintLockKey = KeyCode.None;
        private static KeyCode _lastHintTauntKey = KeyCode.None;
        private static KeyCode _lastHintDecoyKey = KeyCode.None;
        private static KeyCode _lastHintSmokeKey = KeyCode.None;
        private static KeyCode _lastHintMenuKey = KeyCode.None;
        private static KeyCode _lastHintScoreboardKey = KeyCode.None;
        private static string _lastHintSpectateLabel;

        private static WinningTeam _lastBannerWinner = (WinningTeam)(-1);
        private static string _lastBannerSummary;
        private static string _lastBannerVoteLine;
        private static int _lastBannerSec = -1;

        // Countdown audio/visual tracking
        private static PropHuntPhase _lastCountdownPhase = PropHuntPhase.Lobby;
        private static int _lastCountdownWholeSec = -1;
        private static bool _overdriveNotifiedThisRound;
        private static float _nextStormOutsideAlertTime;

        public struct ScoreboardEntry
        {
            public string PlayerName;
            public PlayerRole Role;
            public int Wins;
            public int Eliminations;
            public bool Alive;
            public int SurvivalScore;
        }

        public static void Initialize()
        {
            if (_initialized || GUIManager.IsHeadless())
            {
                return;
            }

            _initialized = true;
            GUIManager.OnCustomGUIAvailable += BuildGui;
            if (!_decoyEventHooked)
            {
                _decoyEventHooked = true;
                HiderAbilityController.OnLocalClutchAbilityRequested += HandleLocalClutchAbilityRequested;
            }

            if (GUIManager.CustomGUIFront != null)
            {
                BuildGui();
            }

            PropHuntMenuPanel.Initialize();
        }

        public static void Dispose()
        {
            PropHuntMenuPanel.Dispose();
            RestoreVanillaHotkeyBar();
            _cachedHotkeyBar = null;
            _onboardingToastShown = false;
            _lobbyPlayerSpawnTime = -1f;
            _lastObservedLocalPlayer = null;
            _localDecoyCloneActive = false;

            if (_decoyEventHooked)
            {
                _decoyEventHooked = false;
                HiderAbilityController.OnLocalClutchAbilityRequested -= HandleLocalClutchAbilityRequested;
            }

            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            GUIManager.OnCustomGUIAvailable -= BuildGui;
            DestroyGui();
            PropHuntIconAtlas.Dispose();
        }

        public static bool IsLocalDecoyCloneActive => _localDecoyCloneActive;

        public static void SetLocalDecoyCloneActive(bool active)
        {
            _localDecoyCloneActive = active;
        }

        private static void HandleLocalClutchAbilityRequested(
            ClutchAbilityType type,
            int prefabHash,
            Vector3 worldPos,
            float yaw,
            float scaleHint)
        {
            if (type == ClutchAbilityType.DecoyDrop)
            {
                _localDecoyCloneActive = true;
            }
        }

        public static void ResetHudState()
        {
            PropHuntMenuPanel.ResetState();
            ScoreboardEntries.Clear();
            _scoreboardDirty = true;
            _lastScoreboardRound = -1;
            _localDecoyCloneActive = false;
            ResetDirtyTextCaches();
            ResetCountdownTrackers();
            HideAllPanels();
            _isHudHidden = true;
        }

        public static void UpdateScoreboardEntries(List<ScoreboardEntry> entries)
        {
            ScoreboardEntries.Clear();
            if (entries != null)
            {
                ScoreboardEntries.AddRange(entries);
            }

            _scoreboardDirty = true;
        }

        public static void ShowCenterNotification(string message)
        {
            if (Menu.IsVisible())
            {
                return;
            }

            Player local = Player.m_localPlayer;
            if (local != null && !string.IsNullOrEmpty(message))
            {
                local.Message(MessageHud.MessageType.Center, message, 0, null, true);
            }
        }

        public static void UpdateHud()
        {
            if (!_initialized)
            {
                return;
            }

            PropHuntMenuPanel.UpdateMenu();
            UpdateLobbyOnboardingToast();

            if (_rootObj == null && GUIManager.CustomGUIFront != null)
            {
                BuildGui();
            }

            if (_rootObj == null)
            {
                return;
            }

            if (!PropHuntState.IsInMatch)
            {
                if (!_isHudHidden)
                {
                    HideAllPanels();
                    ResetCountdownTrackers();
                    _isHudHidden = true;
                }
                return;
            }

            if ((ZNet.instance == null || !ZNet.instance.IsServer()) && PropHuntState.PhaseRemainingSec > 0f)
            {
                PropHuntState.PhaseRemainingSec = Mathf.Max(0f, PropHuntState.PhaseRemainingSec - Time.deltaTime);
            }

            // Suppress transient HUD banners/overlays whenever Valheim's Escape pause menu is visible.
            if (Menu.IsVisible())
            {
                if (!_isHudHidden)
                {
                    HideAllPanels();
                    _isHudHidden = true;
                }
                return;
            }

            _isHudHidden = false;

            bool isLocalParticipantOrSpectating =
                PropHuntState.IsLocalParticipant || PropHuntState.IsLocalSpectatingLateJoin;
            if (!isLocalParticipantOrSpectating)
            {
                RestoreVanillaHotkeyBar();
                SetActiveSafe(_blindfoldObj, false);
                SetActiveSafe(_topBarObj, false);
                SetActiveSafe(_statusPillObj, false);
                SetActiveSafe(_roleCueBannerObj, false);
                SetActiveSafe(_abilityStripObj, false);
                SetActiveSafe(_disguiseStatePillObj, false);
                SetActiveSafe(_radarLegendObj, false);
                SetActiveSafe(_beehiveVignetteObj, false);
                SetActiveSafe(_controlsHintObj, false);
                SetActiveSafe(_roundBannerObj, false);
                SetActiveSafe(_scoreboardObj, false);
                ResetCountdownTrackers();

                SetActiveSafe(_lateJoinBannerObj, true);
                if (_lateJoinBannerText != null)
                {
                    KeyCode lateJoinMenuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
                    if (_lastLateJoinMenuKey != lateJoinMenuKey || string.IsNullOrEmpty(_lateJoinBannerText.text))
                    {
                        _lastLateJoinMenuKey = lateJoinMenuKey;
                        string keyLabel = GetCachedKeyLabel(ref _cachedMenuKey, ref _cachedMenuKeyLabel, lateJoinMenuKey);
                        LateJoinSb.Clear();
                        LateJoinSb.Append("Prop Hunt match in progress — Press [");
                        LateJoinSb.Append(keyLabel);
                        LateJoinSb.Append("] to Spectate");
                        _lateJoinBannerText.text = LateJoinSb.ToString();
                    }
                }
                return;
            }

            SetActiveSafe(_lateJoinBannerObj, false);

            PropHuntPhase phase = PropHuntState.CurrentPhase;
            MatchMode mode = PropHuntState.CurrentMode;
            if (phase != PropHuntPhase.PreHide && phase != PropHuntPhase.ActiveHunt)
            {
                _localDecoyCloneActive = false;
            }

            Player local = Player.m_localPlayer;
            PlayerRole localRole = local != null ? PropHuntState.GetRole(local) : PlayerRole.None;
            if (localRole != PlayerRole.Hider || (local != null && !PropHuntState.IsAlive(local)))
            {
                _localDecoyCloneActive = false;
            }
            int wholeSec = Mathf.Max(0, Mathf.CeilToInt(PropHuntState.PhaseRemainingSec));

            UpdateBeehiveVignette(phase);

            if (PropHuntState.IsInMatch && PropHuntState.IsLocalParticipant)
            {
                UpdateCountdownCues(phase, wholeSec, local);
            }

            // 1. Seeker Blindfold Overlay during PreHide
            bool showBlindfold = phase == PropHuntPhase.PreHide && localRole == PlayerRole.Seeker;
            SetActiveSafe(_blindfoldObj, showBlindfold);
            if (showBlindfold && _blindfoldText != null)
            {
                Color targetBlindfoldColor = (wholeSec >= 1 && wholeSec <= 5) ? PreHideCountdownColor : DefaultBlindfoldColor;
                if (_blindfoldText.color != targetBlindfoldColor)
                {
                    _blindfoldText.color = targetBlindfoldColor;
                }

                SeekerLoadoutClass activeKit = PropHuntState.LocalSeekerLoadout;
                SeekerWeaponStats kitStats = SeekerWeaponCatalog.GetStats(activeKit);
                int primaryDmg = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleDamage(kitStats.PrimaryDamage, PropHuntConfig.EffectiveSeekerMeleeDamage));
                int whiffHp = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleWhiffPenalty(kitStats.BaseWhiffPenaltyHp, PropHuntConfig.EffectiveWrongHitPenaltyHp));

                if (_lastBlindfoldSec != wholeSec ||
                    _lastBlindfoldMode != mode ||
                    _lastBlindfoldLoadout != activeKit ||
                    _lastBlindfoldPrimaryDmg != primaryDmg ||
                    _lastBlindfoldWhiffHp != whiffHp)
                {
                    _lastBlindfoldSec = wholeSec;
                    _lastBlindfoldMode = mode;
                    _lastBlindfoldLoadout = activeKit;
                    _lastBlindfoldPrimaryDmg = primaryDmg;
                    _lastBlindfoldWhiffHp = whiffHp;

                    BlindfoldSb.Clear();
                    BlindfoldSb.Append("SEEKERS BLINDFOLDED\nSEEKERS RELEASE IN ");
                    AppendFormattedTime(BlindfoldSb, wholeSec);
                    BlindfoldSb.Append("\n\n");
                    BlindfoldSb.Append(FormatRoleObjectiveCueForHud(mode, isSeeker: true));
                    BlindfoldSb.Append("\n\nPress [1-4] to swap Weapon Kit: ");
                    BlindfoldSb.Append(kitStats.DisplayName);
                    BlindfoldSb.Append(" (");
                    BlindfoldSb.Append(primaryDmg);
                    BlindfoldSb.Append(" dmg / -");
                    BlindfoldSb.Append(whiffHp);
                    BlindfoldSb.Append(" HP)");
                    _blindfoldText.text = BlindfoldSb.ToString();
                }
            }

            // 2. Top-Center Phase / Timer / Alive Bar
            bool showTopBar = phase != PropHuntPhase.Lobby;
            SetActiveSafe(_topBarObj, showTopBar);
            if (showTopBar && _topBarModeBadgeImage != null && _lastTopBarBadgeMode != mode)
            {
                _lastTopBarBadgeMode = mode;
                Sprite modeSprite = PropHuntIconAtlas.GetModeSprite(mode);
                _topBarModeBadgeImage.sprite = modeSprite;
                // Keep floating badge hidden in transparent UI Skin B header so no orphaned icon floats top-left.
                _topBarModeBadgeImage.enabled = false;
            }

            if (showTopBar && _topBarText != null)
            {
                bool isOverdrive = PropHuntState.IsHuntOverdrive;
                int rouletteWarnSec = (mode == MatchMode.PropRoulette &&
                                       PropHuntState.PropRouletteNextMorphSec > 0f &&
                                       PropHuntState.PropRouletteNextMorphSec <= 5f)
                    ? Mathf.Max(1, Mathf.CeilToInt(PropHuntState.PropRouletteNextMorphSec))
                    : 0;

                bool stormActive = PropHuntState.IsStormRingActive && phase == PropHuntPhase.ActiveHunt;
                bool stormOutside = false;
                int stormRadiusMeters = 0;
                int stormDps = Mathf.Max(1, Mathf.RoundToInt(PropHuntConfig.EffectiveOdinStormDps));
                if (stormActive)
                {
                    float stormRadius = Mathf.Max(0f, PropHuntState.StormRingRadius);
                    stormRadiusMeters = Mathf.Max(0, Mathf.RoundToInt(stormRadius));
                    if (local != null)
                    {
                        Vector3 stormDelta = local.transform.position - PropHuntState.StormRingCenter;
                        stormDelta.y = 0f;
                        stormOutside = stormDelta.magnitude > stormRadius;
                    }

                    if (stormOutside &&
                        local != null &&
                        localRole == PlayerRole.Hider &&
                        PropHuntState.IsAlive(local) &&
                        !PropHuntState.IsPlayerPetrified(local))
                    {
                        if (Time.unscaledTime >= _nextStormOutsideAlertTime)
                        {
                            _nextStormOutsideAlertTime = Time.unscaledTime + 3.5f;
                            ShowCenterNotification($"OUTSIDE STORM RING (-{stormDps} HP/s) — MOVE TO CENTER!");
                        }
                    }
                    else
                    {
                        _nextStormOutsideAlertTime = 0f;
                    }
                }
                else
                {
                    _nextStormOutsideAlertTime = 0f;
                }

                Color targetTopBarColor;
                if (stormOutside || isOverdrive || (phase == PropHuntPhase.ActiveHunt && wholeSec >= 1 && wholeSec <= 10))
                {
                    targetTopBarColor = ActiveHuntCountdownColor;
                }
                else if ((phase == PropHuntPhase.PreHide && wholeSec >= 1 && wholeSec <= 5) || rouletteWarnSec > 0)
                {
                    targetTopBarColor = PreHideCountdownColor;
                }
                else
                {
                    targetTopBarColor = DefaultTopBarColor;
                }

                if (_topBarText.color != targetTopBarColor)
                {
                    _topBarText.color = targetTopBarColor;
                }

                string arenaName = PropHuntState.ActiveArenaName ?? string.Empty;
                int countA = mode == MatchMode.PracticeSeeker ? PropHuntState.DecoysRemaining : PropHuntState.HidersAlive;
                int countB = mode == MatchMode.PracticeSeeker ? PropHuntState.DecoysTotal : PropHuntState.SeekersCount;
                int countC = PropHuntState.SeekersCount;

                if (_lastTopBarPhase != phase ||
                    _lastTopBarSec != wholeSec ||
                    _lastTopBarRole != localRole ||
                    _lastTopBarMode != mode ||
                    _lastTopBarCountA != countA ||
                    _lastTopBarCountB != countB ||
                    _lastTopBarCountC != countC ||
                    _lastTopBarOverdrive != isOverdrive ||
                    _lastTopBarRouletteWarnSec != rouletteWarnSec ||
                    _lastTopBarStormActive != stormActive ||
                    _lastTopBarStormOutside != stormOutside ||
                    _lastTopBarStormRadiusMeters != stormRadiusMeters ||
                    _lastTopBarStormDps != stormDps ||
                    !string.Equals(_lastTopBarArena, arenaName, StringComparison.Ordinal))
                {
                    _lastTopBarPhase = phase;
                    _lastTopBarSec = wholeSec;
                    _lastTopBarRole = localRole;
                    _lastTopBarMode = mode;
                    _lastTopBarArena = arenaName;
                    _lastTopBarCountA = countA;
                    _lastTopBarCountB = countB;
                    _lastTopBarCountC = countC;
                    _lastTopBarOverdrive = isOverdrive;
                    _lastTopBarRouletteWarnSec = rouletteWarnSec;
                    _lastTopBarStormActive = stormActive;
                    _lastTopBarStormOutside = stormOutside;
                    _lastTopBarStormRadiusMeters = stormRadiusMeters;
                    _lastTopBarStormDps = stormDps;

                    TopBarSb.Clear();
                    if (isOverdrive)
                    {
                        TopBarSb.Append("OVERDRIVE  ·  ");
                    }

                    if (rouletteWarnSec > 0)
                    {
                        TopBarSb.Append("MORPH IN ");
                        TopBarSb.Append(rouletteWarnSec);
                        TopBarSb.Append("s  ·  ");
                    }

                    if (arenaName.Length > 0)
                    {
                        if (mode != MatchMode.Standard)
                        {
                            TopBarSb.Append(mode.ToDisplayName().ToUpperInvariant());
                            TopBarSb.Append("  ·  ");
                        }

                        TopBarSb.Append(FormatArenaDisplayName(arenaName));
                    }
                    else if (mode != MatchMode.Standard)
                    {
                        TopBarSb.Append(mode.ToDisplayName().ToUpperInvariant());
                        TopBarSb.Append(" PROP HUNT");
                    }
                    else
                    {
                        TopBarSb.Append("OPEN-WORLD PROP HUNT");
                    }

                    TopBarSb.Append(" — ");
                    AppendFormattedTime(TopBarSb, wholeSec);

                    TopBarSb.Append("\n<size=13><color=#EFE2C4>");
                    if (stormActive)
                    {
                        if (stormOutside)
                        {
                            TopBarSb.Append("OUTSIDE STORM (-");
                            TopBarSb.Append(stormDps);
                            TopBarSb.Append(" HP/s) — MOVE TO CENTER   ·   ");
                        }
                        else
                        {
                            TopBarSb.Append("Odin Storm Safe (");
                            TopBarSb.Append(stormRadiusMeters);
                            TopBarSb.Append("m)   ·   ");
                        }
                    }

                    TopBarSb.Append(GetPhaseLabel(phase));
                    TopBarSb.Append("   ·   ");

                    if (mode == MatchMode.PracticeSeeker)
                    {
                        TopBarSb.Append("Decoys ");
                        TopBarSb.Append(countA);
                        TopBarSb.Append('/');
                        TopBarSb.Append(countB);
                        TopBarSb.Append("   ·   Seekers ");
                        TopBarSb.Append(countC);
                    }
                    else
                    {
                        TopBarSb.Append("Hiders ");
                        TopBarSb.Append(countA);
                        TopBarSb.Append("   ·   Seekers ");
                        TopBarSb.Append(countB);
                    }

                    TopBarSb.Append("   ·   You: ");
                    TopBarSb.Append(localRole == PlayerRole.None ? "Observer" : PropHuntState.RoleToString(localRole));
                    TopBarSb.Append("</color></size>");
                    _topBarText.text = TopBarSb.ToString();
                }
            }

            // 2b. Compact Twist Status Pill (Forsaken Surge, Mead Buff, Wisplight Shroud, Portal CD)
            UpdateTwistStatusPill(phase, mode, local, localRole);

            // 2c. Concise 1-Line Newcomer Role & Objective Cue Banner on round start / role swap
            UpdateRoleObjectiveCueBanner(phase, mode, local, localRole, showBlindfold);

            // 2d. Diegetic World-to-Screen Proximity Prompts (Rune Beacons, Body-Swap Villager, Ward Bell, Portals, Fermenters)
            UpdateWorldProximityPrompt(phase, mode, local, localRole, showBlindfold);

            // 3. Bottom Controls Hint (hidden during active gameplay for Hider/Seeker; only shown for Spectator)
            KeyCode scoreboardKey = PropHuntConfig.ScoreboardKey != null ? PropHuntConfig.ScoreboardKey.Value : KeyCode.F3;
            KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
            int hintKind = 0;
            if (PropHuntState.IsRoundActive && localRole == PlayerRole.Hider && local != null && PropHuntState.IsAlive(local))
            {
                hintKind = 1;
            }
            else if (PropHuntState.IsActiveHunt && localRole == PlayerRole.Seeker && local != null && PropHuntState.IsAlive(local))
            {
                hintKind = 2;
            }
            else if (localRole == PlayerRole.Spectator)
            {
                hintKind = 3;
            }

            bool isActiveGameplay = phase == PropHuntPhase.PreHide || phase == PropHuntPhase.ActiveHunt;
            bool showControlsHint = hintKind == 3 || (hintKind != 0 && !isActiveGameplay);
            SetActiveSafe(_controlsHintObj, showControlsHint);
            if (showControlsHint && _controlsHintText != null)
            {
                if (hintKind == 1)
                {
                    bool isPetrified = PropHuntState.IsPlayerPetrified(local);
                    float rescueProg = PropHuntState.FreezeRescueProgress01;
                    int rescuePct = rescueProg > 0.01f ? Mathf.Clamp(Mathf.RoundToInt(rescueProg * 100f), 1, 100) : 0;

                    Color targetHintColor = isPetrified
                        ? PetrifiedHintColor
                        : (rescuePct > 0 ? RescueHintColor : Color.white);
                    if (_controlsHintText.color != targetHintColor)
                    {
                        _controlsHintText.color = targetHintColor;
                    }

                    KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
                    KeyCode rotLeftKey = PropHuntConfig.RotateLeftKey != null ? PropHuntConfig.RotateLeftKey.Value : KeyCode.Q;
                    KeyCode rotRightKey = PropHuntConfig.RotateRightKey != null ? PropHuntConfig.RotateRightKey.Value : KeyCode.E;
                    KeyCode lockKey = PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F;
                    KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
                    KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
                    KeyCode smokeKey = PropHuntConfig.SmokePuffKey != null ? PropHuntConfig.SmokePuffKey.Value : KeyCode.C;
                    KeyCode tackleKey = PropHuntConfig.TackleKey != null ? PropHuntConfig.TackleKey.Value : KeyCode.K;

                    float cd = TauntAudioManager.CooldownRemaining;
                    int tauntSec = cd > 0.05f ? Mathf.CeilToInt(cd) : 0;
                    int decoyCharges = Math.Max(0, PropHuntState.LocalDecoyCharges);
                    int smokeCharges = Math.Max(0, PropHuntState.LocalSmokeCharges);
                    bool isLocked = PropHuntState.IsPositionLocked(local);

                    int localDisguiseHash = PropHuntState.GetDisguiseHash(local);
                    bool isSmallProp = localDisguiseHash != 0 &&
                                       PropWhitelist.TryGetEntry(localDisguiseHash, out PropWhitelistEntry localPropEntry) &&
                                       localPropEntry.Tier == PropSizeTier.Small;
                    bool showAnkleBiter = phase == PropHuntPhase.ActiveHunt &&
                                          isSmallProp &&
                                          HiderAbilityController.IsAnkleBiterActiveNow();
                    float ankleCd = showAnkleBiter ? HiderAbilityController.GetAnkleBiterCooldownRemaining() : 0f;
                    int ankleCdSec = ankleCd > 0.05f ? Mathf.CeilToInt(ankleCd) : 0;

                    int morphSec = (mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt)
                        ? Mathf.Max(0, Mathf.CeilToInt(PropHuntState.PropRouletteNextMorphSec))
                        : -1;
                    int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
                    bool hasSwapLimit = phase == PropHuntPhase.ActiveHunt && maxSwaps >= 0;
                    int swapsRemaining = hasSwapLimit ? Math.Max(0, maxSwaps - PropHuntState.LocalDisguiseSwapsUsed) : -1;

                    if (_lastHintKind != 1 ||
                        _lastHintPhase != phase ||
                        _lastHintMode != mode ||
                        _lastHintPetrified != isPetrified ||
                        _lastHintRescuePct != rescuePct ||
                        _lastHintMorphSec != morphSec ||
                        _lastHintHasSwapLimit != hasSwapLimit ||
                        _lastHintSwapsRemaining != swapsRemaining ||
                        _lastHintLocked != isLocked ||
                        _lastHintTauntSec != tauntSec ||
                        _lastHintDecoyCharges != decoyCharges ||
                        _lastHintSmokeCharges != smokeCharges ||
                        _lastHintAnkleBiter != showAnkleBiter ||
                        _lastHintAnkleBiterSec != ankleCdSec ||
                        _lastHintTackleKey != tackleKey ||
                        _lastHintDisguiseKey != disguiseKey ||
                        _lastHintRotLeftKey != rotLeftKey ||
                        _lastHintRotRightKey != rotRightKey ||
                        _lastHintLockKey != lockKey ||
                        _lastHintTauntKey != tauntKey ||
                        _lastHintDecoyKey != decoyKey ||
                        _lastHintSmokeKey != smokeKey ||
                        _lastHintMenuKey != menuKey)
                    {
                        _lastHintKind = 1;
                        _lastHintPhase = phase;
                        _lastHintMode = mode;
                        _lastHintPetrified = isPetrified;
                        _lastHintRescuePct = rescuePct;
                        _lastHintMorphSec = morphSec;
                        _lastHintHasSwapLimit = hasSwapLimit;
                        _lastHintSwapsRemaining = swapsRemaining;
                        _lastHintLocked = isLocked;
                        _lastHintTauntSec = tauntSec;
                        _lastHintDecoyCharges = decoyCharges;
                        _lastHintSmokeCharges = smokeCharges;
                        _lastHintAnkleBiter = showAnkleBiter;
                        _lastHintAnkleBiterSec = ankleCdSec;
                        _lastHintTackleKey = tackleKey;
                        _lastHintDisguiseKey = disguiseKey;
                        _lastHintRotLeftKey = rotLeftKey;
                        _lastHintRotRightKey = rotRightKey;
                        _lastHintLockKey = lockKey;
                        _lastHintTauntKey = tauntKey;
                        _lastHintDecoyKey = decoyKey;
                        _lastHintSmokeKey = smokeKey;
                        _lastHintMenuKey = menuKey;

                        if (isPetrified)
                        {
                            _controlsHintText.text =
                                "PETRIFIED! Stay put — an alive Hider standing near you for 2s will rescue you!";
                        }
                        else if (rescuePct > 0)
                        {
                            ControlsHintSb.Clear();
                            ControlsHintSb.Append("RESCUING TEAMMATE: ");
                            ControlsHintSb.Append(rescuePct);
                            ControlsHintSb.Append('%');
                            _controlsHintText.text = ControlsHintSb.ToString();
                        }
                        else
                        {
                            string disguiseStr = GetCachedKeyLabel(ref _cachedDisguiseKey, ref _cachedDisguiseKeyLabel, disguiseKey);
                            string rotLeftStr = GetCachedKeyLabel(ref _cachedRotLeftKey, ref _cachedRotLeftKeyLabel, rotLeftKey);
                            string rotRightStr = GetCachedKeyLabel(ref _cachedRotRightKey, ref _cachedRotRightKeyLabel, rotRightKey);
                            string lockStr = GetCachedKeyLabel(ref _cachedLockKey, ref _cachedLockKeyLabel, lockKey);
                            string tauntStr = GetCachedKeyLabel(ref _cachedTauntKey, ref _cachedTauntKeyLabel, tauntKey);
                            string decoyStr = GetCachedKeyLabel(ref _cachedDecoyKey, ref _cachedDecoyKeyLabel, decoyKey);
                            string smokeStr = GetCachedKeyLabel(ref _cachedSmokeKey, ref _cachedSmokeKeyLabel, smokeKey);
                            string menuStr = GetCachedKeyLabel(ref _cachedMenuKey, ref _cachedMenuKeyLabel, menuKey);

                            ControlsHintSb.Clear();
                            if (mode == MatchMode.GuessWho)
                            {
                                ControlsHintSb.Append('[');
                                ControlsHintSb.Append(disguiseStr);
                                ControlsHintSb.Append("] Body-Swap  [");
                                ControlsHintSb.Append(GetUseKeyLabel());
                                ControlsHintSb.Append("] Rune Task");
                            }
                            else if (mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt)
                            {
                                ControlsHintSb.Append("Morph in ");
                                ControlsHintSb.Append(morphSec);
                                ControlsHintSb.Append('s');
                            }
                            else
                            {
                                ControlsHintSb.Append('[');
                                ControlsHintSb.Append(disguiseStr);
                                ControlsHintSb.Append("] Copy");
                                if (hasSwapLimit)
                                {
                                    ControlsHintSb.Append(" (Swaps: ");
                                    ControlsHintSb.Append(swapsRemaining);
                                    ControlsHintSb.Append(')');
                                }
                            }

                            ControlsHintSb.Append("  [");
                            ControlsHintSb.Append(rotLeftStr);
                            ControlsHintSb.Append('/');
                            ControlsHintSb.Append(rotRightStr);
                            ControlsHintSb.Append("] Rotate  [");
                            ControlsHintSb.Append(lockStr);
                            ControlsHintSb.Append("] Freeze (");
                            ControlsHintSb.Append(isLocked ? "LOCKED" : "Free");
                            ControlsHintSb.Append(")  [");
                            ControlsHintSb.Append(tauntStr);
                            ControlsHintSb.Append("] Taunt (");
                            if (tauntSec > 0)
                            {
                                ControlsHintSb.Append(tauntSec);
                                ControlsHintSb.Append('s');
                            }
                            else
                            {
                                ControlsHintSb.Append("Ready");
                            }

                            ControlsHintSb.Append(")  [");
                            ControlsHintSb.Append(decoyStr);
                            ControlsHintSb.Append("] Decoy (");
                            ControlsHintSb.Append(decoyCharges);
                            ControlsHintSb.Append(")  [");
                            ControlsHintSb.Append(smokeStr);
                            ControlsHintSb.Append("] Smoke (");
                            ControlsHintSb.Append(smokeCharges);
                            ControlsHintSb.Append(')');

                            if (showAnkleBiter)
                            {
                                string tackleStr = GetCachedKeyLabel(ref _cachedTackleKey, ref _cachedTackleKeyLabel, tackleKey);
                                ControlsHintSb.Append("  [");
                                ControlsHintSb.Append(tackleStr);
                                ControlsHintSb.Append("] Ankle-Biter (");
                                if (ankleCdSec > 0)
                                {
                                    ControlsHintSb.Append(ankleCdSec);
                                    ControlsHintSb.Append('s');
                                }
                                else
                                {
                                    ControlsHintSb.Append("Ready");
                                }

                                ControlsHintSb.Append(')');
                            }

                            ControlsHintSb.Append("  [");
                            ControlsHintSb.Append(menuStr);
                            ControlsHintSb.Append("] Menu");

                            if (mode == MatchMode.PracticeHider)
                            {
                                ControlsHintSb.Append("  |  /ph practice seeker | /ph stop");
                            }

                            _controlsHintText.text = ControlsHintSb.ToString();
                        }
                    }
                }
                else if (hintKind == 2)
                {
                    if (_controlsHintText.color != Color.white)
                    {
                        _controlsHintText.color = Color.white;
                    }

                    SeekerLoadoutClass loadout = PropHuntState.LocalSeekerLoadout;
                    SeekerUtilityType utility = PropHuntState.LocalSeekerUtility;
                    SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(loadout);
                    int scaledDmg = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleDamage(stats.PrimaryDamage, PropHuntConfig.EffectiveSeekerMeleeDamage));
                    int scaledWhiff = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleWhiffPenalty(stats.BaseWhiffPenaltyHp, PropHuntConfig.EffectiveWrongHitPenaltyHp));
                    int hitHeal = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerHitHealHp);
                    int killHeal = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerKillHealHp);
                    float utilRem = PropHuntState.LocalUtilityCooldownUntil - Time.unscaledTime;
                    int utilCdSec = utilRem > 0.05f ? Mathf.CeilToInt(utilRem) : 0;
                    bool echoEnabled = PropHuntConfig.EffectiveSeekerEchoCooldownSeconds > 0f;
                    KeyCode reconKey = PropHuntConfig.ReconKey != null ? PropHuntConfig.ReconKey.Value : KeyCode.R;
                    float echoRem = echoEnabled ? ForcedPvpPatches.GetSeekerEchoCooldownRemaining() : 0f;
                    int echoCdSec = echoRem > 0.05f ? Mathf.CeilToInt(echoRem) : 0;

                    if (_lastHintKind != 2 ||
                        _lastHintMode != mode ||
                        _lastHintSeekerLoadout != loadout ||
                        _lastHintSeekerUtility != utility ||
                        _lastHintUtilityCdSec != utilCdSec ||
                        _lastHintEchoEnabled != echoEnabled ||
                        _lastHintEchoCdSec != echoCdSec ||
                        _lastHintReconKey != reconKey ||
                        _lastHintSeekerDmg != scaledDmg ||
                        _lastHintSeekerWhiff != scaledWhiff ||
                        _lastHintSeekerHitHeal != hitHeal ||
                        _lastHintSeekerKillHeal != killHeal ||
                        _lastHintScoreboardKey != scoreboardKey ||
                        _lastHintMenuKey != menuKey)
                    {
                        _lastHintKind = 2;
                        _lastHintMode = mode;
                        _lastHintSeekerLoadout = loadout;
                        _lastHintSeekerUtility = utility;
                        _lastHintUtilityCdSec = utilCdSec;
                        _lastHintEchoEnabled = echoEnabled;
                        _lastHintEchoCdSec = echoCdSec;
                        _lastHintReconKey = reconKey;
                        _lastHintSeekerDmg = scaledDmg;
                        _lastHintSeekerWhiff = scaledWhiff;
                        _lastHintSeekerHitHeal = hitHeal;
                        _lastHintSeekerKillHeal = killHeal;
                        _lastHintScoreboardKey = scoreboardKey;
                        _lastHintMenuKey = menuKey;

                        string menuStr = GetCachedKeyLabel(ref _cachedMenuKey, ref _cachedMenuKeyLabel, menuKey);
                        string utilName = SeekerWeaponCatalog.GetUtilityDisplayName(utility);

                        ControlsHintSb.Clear();
                        ControlsHintSb.Append("[1] Melee ([MMB] Special)  |  [2] ");
                        ControlsHintSb.Append(utilName);
                        ControlsHintSb.Append(" (");
                        if (utilCdSec > 0)
                        {
                            ControlsHintSb.Append(utilCdSec);
                            ControlsHintSb.Append('s');
                        }
                        else
                        {
                            ControlsHintSb.Append("Ready");
                        }

                        ControlsHintSb.Append(")  |  [3] Lantern");

                        if (echoEnabled)
                        {
                            string reconStr = GetCachedKeyLabel(ref _cachedReconKey, ref _cachedReconKeyLabel, reconKey);
                            ControlsHintSb.Append("  |  [");
                            ControlsHintSb.Append(reconStr);
                            ControlsHintSb.Append("] Echo Pulse (");
                            if (echoCdSec > 0)
                            {
                                ControlsHintSb.Append(echoCdSec);
                                ControlsHintSb.Append('s');
                            }
                            else
                            {
                                ControlsHintSb.Append("Ready");
                            }

                            ControlsHintSb.Append(')');
                        }

                        ControlsHintSb.Append('\n');
                        ControlsHintSb.Append(stats.DisplayName);
                        ControlsHintSb.Append(" (");
                        ControlsHintSb.Append(scaledDmg);
                        ControlsHintSb.Append(" dmg, -");
                        ControlsHintSb.Append(scaledWhiff);
                        ControlsHintSb.Append(" HP");
                        if (mode != MatchMode.PracticeSeeker)
                        {
                            ControlsHintSb.Append(", +");
                            ControlsHintSb.Append(hitHeal);
                            ControlsHintSb.Append("/+");
                            ControlsHintSb.Append(killHeal);
                            ControlsHintSb.Append(" HP");
                        }

                        ControlsHintSb.Append(')');

                        if (mode == MatchMode.PracticeSeeker)
                        {
                            ControlsHintSb.Append("  |  Decoys taunt 12s  |  [");
                            ControlsHintSb.Append(menuStr);
                            ControlsHintSb.Append("] Menu  |  /ph stop");
                        }
                        else
                        {
                            string scoreboardStr = GetCachedKeyLabel(ref _cachedScoreboardKey, ref _cachedScoreboardKeyLabel, scoreboardKey);
                            ControlsHintSb.Append("  |  [");
                            ControlsHintSb.Append(scoreboardStr);
                            ControlsHintSb.Append("] Scoreboard  |  [");
                            ControlsHintSb.Append(menuStr);
                            ControlsHintSb.Append("] Menu");
                        }

                        _controlsHintText.text = ControlsHintSb.ToString();
                    }
                }
                else
                {
                    if (_controlsHintText.color != WarmParchmentColor)
                    {
                        _controlsHintText.color = WarmParchmentColor;
                    }

                    string spectateLabel = PropOrbitCameraPatches.CurrentSpectateTargetLabel ?? "Free-Fly";
                    if (_lastHintKind != 3 ||
                        _lastHintMenuKey != menuKey ||
                        !string.Equals(_lastHintSpectateLabel, spectateLabel, StringComparison.Ordinal))
                    {
                        _lastHintKind = 3;
                        _lastHintMenuKey = menuKey;
                        _lastHintSpectateLabel = spectateLabel;
                        string menuStr = GetCachedKeyLabel(ref _cachedMenuKey, ref _cachedMenuKeyLabel, menuKey);
                        ControlsHintSb.Clear();
                        ControlsHintSb.Append("[LMB/RMB] Cycle Players   [WASD+Space/Ctrl] Free-Fly   Viewing: ");
                        ControlsHintSb.Append(spectateLabel);
                        ControlsHintSb.Append("   |   [");
                        ControlsHintSb.Append(menuStr);
                        ControlsHintSb.Append("] Menu");
                        _controlsHintText.text = ControlsHintSb.ToString();
                    }
                }
            }

            // 3b. Visual uGUI Ability Pill Strip, Hider "Disguised As" Pill, Vanilla HotkeyBar Suppression & Tactical Radar Legend Strip
            UpdateAbilityPillStrip(hintKind, phase, mode, local);
            UpdateDisguiseStatePill(phase, mode, local, localRole);
            UpdateVanillaHotkeyBarVisibility(phase, mode, local, localRole);
            bool showRadarLegend = PropHuntState.IsRoundActive &&
                                   PropHuntConfig.EffectiveTacticalRadarEnabled &&
                                   PropHuntTacticalRadar.IsRadarActive;
            SetActiveSafe(_radarLegendObj, showRadarLegend);
            if (showRadarLegend)
            {
                SyncRadarLegendBelowMinimap();
            }

            // 4. End-of-Round Banner
            bool showRoundBanner = phase == PropHuntPhase.RoundEnd;
            SetActiveSafe(_roundBannerObj, showRoundBanner);
            if (showRoundBanner && _roundBannerText != null)
            {
                WinningTeam winner = PropHuntState.LastWinningTeam;
                string summary = PropHuntState.LastRoundSummary ?? string.Empty;
                string voteLine = PropHuntMenuPanel.BuildInlineMapVoteBannerLine();

                if (_lastBannerWinner != winner ||
                    _lastBannerSec != wholeSec ||
                    !string.Equals(_lastBannerSummary, summary, StringComparison.Ordinal) ||
                    !string.Equals(_lastBannerVoteLine, voteLine, StringComparison.Ordinal))
                {
                    _lastBannerWinner = winner;
                    _lastBannerSummary = summary;
                    _lastBannerVoteLine = voteLine;
                    _lastBannerSec = wholeSec;

                    string winnerTitle;
                    switch (winner)
                    {
                        case WinningTeam.Hiders:
                            winnerTitle = "HIDERS WIN!";
                            break;
                        case WinningTeam.Seekers:
                            winnerTitle = "SEEKERS WIN!";
                            break;
                        default:
                            winnerTitle = "ROUND OVER";
                            break;
                    }

                    RoundBannerSb.Clear();
                    RoundBannerSb.Append(winnerTitle);
                    AppendFormattedRoundSummary(RoundBannerSb, summary);
                    if (!string.IsNullOrEmpty(voteLine))
                    {
                        RoundBannerSb.Append("\n\n");
                        RoundBannerSb.Append(voteLine);
                    }

                    RoundBannerSb.Append("\nResetting in ");
                    RoundBannerSb.Append(wholeSec);
                    RoundBannerSb.Append('s');
                    _roundBannerText.text = RoundBannerSb.ToString();
                }
            }

            // 5. Scoreboard Overlay
            bool showScoreboard =
                PropHuntState.IsLocalParticipant &&
                !IsTextInputBlocking() &&
                Input.GetKey(scoreboardKey) &&
                ScoreboardEntries.Count > 0;

            if (showScoreboard && scoreboardKey == KeyCode.Tab && InventoryGui.IsVisible() && InventoryGui.instance != null)
            {
                InventoryGui.instance.Hide();
            }

            SetActiveSafe(_scoreboardObj, showScoreboard);
            if (showScoreboard && _scoreboardText != null)
            {
                int roundNum = Math.Max(1, PropHuntState.RoundNumber);
                if (_scoreboardDirty || _lastScoreboardRound != roundNum)
                {
                    _scoreboardText.text = BuildScoreboardString(roundNum);
                    _scoreboardDirty = false;
                    _lastScoreboardRound = roundNum;
                }
            }
        }

        private static void UpdateLobbyOnboardingToast()
        {
            if (ZNet.instance == null)
            {
                _onboardingToastShown = false;
                _lobbyPlayerSpawnTime = -1f;
                _lastObservedLocalPlayer = null;
                return;
            }

            if (_onboardingToastShown)
            {
                return;
            }

            if (BepInEx.Bootstrap.Chainloader.PluginInfos != null &&
                BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.nharder.valheimpartyhub"))
            {
                _onboardingToastShown = true;
                return;
            }

            Player local = Player.m_localPlayer;
            if (local == null || local.IsDead() || PropHuntState.CurrentPhase != PropHuntPhase.Lobby)
            {
                _lobbyPlayerSpawnTime = -1f;
                _lastObservedLocalPlayer = null;
                return;
            }

            if (_lastObservedLocalPlayer != local || _lobbyPlayerSpawnTime < 0f)
            {
                _lastObservedLocalPlayer = local;
                _lobbyPlayerSpawnTime = Time.unscaledTime;
                return;
            }

            if (Time.unscaledTime - _lobbyPlayerSpawnTime >= 3.0f)
            {
                _onboardingToastShown = true;
                KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
                string menuKeyLabel = GetCachedKeyLabel(ref _cachedMenuKey, ref _cachedMenuKeyLabel, menuKey);
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Valheim Prop Hunt v1.7 ready! Press [{menuKeyLabel}] for Quick Start, Bots, Loadouts & Rules",
                    0,
                    null,
                    false);
            }
        }

        private static void UpdateCountdownCues(PropHuntPhase phase, int wholeSec, Player local)
        {
            if (!PropHuntState.IsInMatch || !PropHuntState.IsLocalParticipant)
            {
                return;
            }

            if (phase != _lastCountdownPhase)
            {
                if (_lastCountdownPhase == PropHuntPhase.PreHide && phase == PropHuntPhase.ActiveHunt && local != null)
                {
                    TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 3, 1.0f);
                }
                else if (phase == PropHuntPhase.RoundEnd && _lastCountdownPhase != PropHuntPhase.Lobby && local != null)
                {
                    PlayRoundEndVictorySting(local.transform.position);
                }

                _lastCountdownPhase = phase;
                _lastCountdownWholeSec = -1;
                _overdriveNotifiedThisRound = false;
            }

            if (phase == PropHuntPhase.ActiveHunt && PropHuntState.IsHuntOverdrive && !_overdriveNotifiedThisRound)
            {
                _overdriveNotifiedThisRound = true;
                int climaxSec = Math.Max(1, Mathf.RoundToInt(PropHuntConfig.EffectiveFinalClimaxPulseSeconds));
                ShowCenterNotification($"FINAL {climaxSec}s — HUNT OVERDRIVE!");
            }

            if (wholeSec == _lastCountdownWholeSec || (_lastCountdownWholeSec >= 0 && wholeSec > _lastCountdownWholeSec))
            {
                return;
            }

            _lastCountdownWholeSec = wholeSec;

            if (local == null)
            {
                return;
            }

            if (phase == PropHuntPhase.PreHide && wholeSec >= 1 && wholeSec <= 5)
            {
                float pitch = 0.85f + (5 - wholeSec) * 0.08f;
                TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 5, pitch);
            }
            else if (phase == PropHuntPhase.ActiveHunt && wholeSec >= 1 && wholeSec <= 10)
            {
                if (wholeSec == 10)
                {
                    ShowCenterNotification("10 SECONDS REMAINING!");
                }

                float pitch = 0.85f + (10 - wholeSec) * 0.045f;
                TauntAudioManager.PlaySpatialTauntAt(local.transform.position, 5, pitch);
            }
        }

        private static void PlayRoundEndVictorySting(Vector3 position)
        {
            ZNetScene scene = ZNetScene.instance;
            if (scene == null)
            {
                return;
            }

            GameObject prefab = scene.GetPrefab("sfx_horn_blow");
            if (prefab == null || prefab.GetComponent<ZNetView>() != null)
            {
                prefab = scene.GetPrefab("sfx_levelup");
            }

            if (prefab == null || prefab.GetComponent<ZNetView>() != null)
            {
                return;
            }

            try
            {
                GameObject instance = null;
                ZNetView.m_forceDisableInit = true;
                try
                {
                    instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
                }
                finally
                {
                    ZNetView.m_forceDisableInit = false;
                }

                if (instance != null)
                {
                    UnityEngine.Object.Destroy(instance, 5f);
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogDebug($"[PropHuntHud] Could not play round-end sting: {ex.Message}");
            }
        }

        private static void AppendFormattedRoundSummary(StringBuilder sb, string summary)
        {
            if (string.IsNullOrWhiteSpace(summary))
            {
                return;
            }

            string[] segments = summary.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < segments.Length; i++)
            {
                string trimmed = segments[i].Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                sb.Append('\n');
                sb.Append(trimmed);
            }
        }

        private static void UpdateTwistStatusPill(PropHuntPhase phase, MatchMode mode, Player local, PlayerRole localRole)
        {
            if (_statusPillObj == null || _statusPillText == null)
            {
                return;
            }

            bool isActiveHunt = phase == PropHuntPhase.ActiveHunt;
            bool isRoundActive = phase == PropHuntPhase.PreHide || isActiveHunt;
            bool isAliveCombatant = local != null &&
                                    (localRole == PlayerRole.Hider || localRole == PlayerRole.Seeker) &&
                                    PropHuntState.IsAlive(local);

            bool showWisp = isActiveHunt && (PropHuntConfig.EffectiveWisplightActive || mode == MatchMode.WispHunt);

            int forsakenMode = 0;
            int forsakenVal = 0;
            KeyCode forsakenKey = PropHuntConfig.ForsakenSurgeKey != null ? PropHuntConfig.ForsakenSurgeKey.Value : KeyCode.U;
            if (isActiveHunt && isAliveCombatant && PropHuntConfig.EffectiveForsakenSurgesEnabled)
            {
                if (PropHuntState.LocalForsakenActiveRemaining > 0.05f)
                {
                    forsakenMode = 3;
                    forsakenVal = Mathf.Max(1, Mathf.RoundToInt(PropHuntState.LocalForsakenActiveRemaining * 10f));
                }
                else if (PropHuntState.LocalForsakenCharge >= PropHuntState.ForsakenReadyThreshold)
                {
                    forsakenMode = 2;
                    forsakenVal = 100;
                }
                else
                {
                    forsakenMode = 1;
                    forsakenVal = Mathf.Clamp(Mathf.RoundToInt(PropHuntState.LocalForsakenCharge), 0, 99);
                }
            }

            int meadTenths = (isActiveHunt && isAliveCombatant && PropHuntState.LocalMeadBuffRemaining > 0.05f)
                ? Mathf.Max(1, Mathf.RoundToInt(PropHuntState.LocalMeadBuffRemaining * 10f))
                : 0;
            bool meadIsLightfoot = PropHuntState.LocalMeadIsLightfoot;

            int portalSec = (isActiveHunt && isAliveCombatant && PropHuntState.LocalPortalCooldownRemaining > 0.5f)
                ? Mathf.CeilToInt(PropHuntState.LocalPortalCooldownRemaining)
                : 0;

            bool showGuessWho = isRoundActive &&
                                isAliveCombatant &&
                                mode == MatchMode.GuessWho &&
                                localRole == PlayerRole.Hider;
            int gwTotal = 0;
            int gwCompleted = 0;
            int gwSwapTenths = 0;
            KeyCode gwKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
            if (showGuessWho)
            {
                gwTotal = PropHuntState.LocalGuessWhoTasksTotal > 0 ? PropHuntState.LocalGuessWhoTasksTotal : 3;
                gwCompleted = Mathf.Clamp(PropHuntState.LocalGuessWhoTasksCompleted, 0, gwTotal);
                gwSwapTenths = PropHuntState.LocalGuessWhoSwapCooldownRemaining > 0.05f
                    ? Mathf.Max(1, Mathf.RoundToInt(PropHuntState.LocalGuessWhoSwapCooldownRemaining * 10f))
                    : 0;
            }

            bool hasActiveDecoyClone = _localDecoyCloneActive;
            bool showMirageSwap = isActiveHunt &&
                                  isAliveCombatant &&
                                  localRole == PlayerRole.Hider &&
                                  PropHuntConfig.EffectiveMirageDecoySwapEnabled &&
                                  hasActiveDecoyClone;
            int mirageTenths = (showMirageSwap && PropHuntState.LocalMirageSwapCooldownRemaining > 0.05f)
                ? Mathf.Max(1, Mathf.RoundToInt(PropHuntState.LocalMirageSwapCooldownRemaining * 10f))
                : 0;
            KeyCode mirageKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;

            bool showHearthDry = isActiveHunt &&
                                 isAliveCombatant &&
                                 localRole == PlayerRole.Hider &&
                                 PropHuntConfig.EffectiveWeatherFootprintsEnabled &&
                                 PropHuntState.LocalHearthDryActive &&
                                 IsStormOrWetWeatherActive();

            bool roleCuePriorityActive =
                PropHuntState.IsLocalParticipant &&
                isAliveCombatant &&
                !showGuessWho &&
                (phase == PropHuntPhase.PreHide ||
                 (_lastRoleCuePhase == phase && _lastRoleCueRole == localRole && _lastRoleCueMode == mode && Time.unscaledTime < _roleCueVisibleUntil) ||
                 (_lastRoleCuePhase != phase || _lastRoleCueRole != localRole || _lastRoleCueMode != mode));
            if (forsakenMode == 1 && roleCuePriorityActive)
            {
                forsakenMode = 0;
                forsakenVal = 0;
            }

            bool anyVisible = showWisp ||
                              forsakenMode != 0 ||
                              meadTenths > 0 ||
                              portalSec > 0 ||
                              showGuessWho ||
                              showMirageSwap ||
                              showHearthDry;
            SetActiveSafe(_statusPillObj, anyVisible);
            if (!anyVisible)
            {
                return;
            }

            Color targetColor;
            if (forsakenMode == 2 || forsakenMode == 3 || (showGuessWho && gwCompleted >= gwTotal))
            {
                targetColor = StatusPillGoldColor;
            }
            else if (showHearthDry)
            {
                targetColor = StatusPillAmberColor;
            }
            else
            {
                targetColor = StatusPillCyanColor;
            }
            if (_statusPillText.color != targetColor)
            {
                _statusPillText.color = targetColor;
            }

            if (_lastPillPhase == phase &&
                _lastPillWisp == showWisp &&
                _lastPillRole == localRole &&
                _lastPillForsakenMode == forsakenMode &&
                _lastPillForsakenValue == forsakenVal &&
                _lastPillForsakenKey == forsakenKey &&
                _lastPillMeadTenths == meadTenths &&
                _lastPillMeadIsLightfoot == meadIsLightfoot &&
                _lastPillPortalSec == portalSec &&
                _lastPillGuessWho == showGuessWho &&
                _lastPillGwCompleted == gwCompleted &&
                _lastPillGwTotal == gwTotal &&
                _lastPillGwSwapTenths == gwSwapTenths &&
                _lastPillGwKey == gwKey &&
                _lastPillMirageActive == showMirageSwap &&
                _lastPillMirageTenths == mirageTenths &&
                _lastPillMirageKey == mirageKey &&
                _lastPillHearthDry == showHearthDry)
            {
                return;
            }

            _lastPillPhase = phase;
            _lastPillWisp = showWisp;
            _lastPillRole = localRole;
            _lastPillForsakenMode = forsakenMode;
            _lastPillForsakenValue = forsakenVal;
            _lastPillForsakenKey = forsakenKey;
            _lastPillMeadTenths = meadTenths;
            _lastPillMeadIsLightfoot = meadIsLightfoot;
            _lastPillPortalSec = portalSec;
            _lastPillGuessWho = showGuessWho;
            _lastPillGwCompleted = gwCompleted;
            _lastPillGwTotal = gwTotal;
            _lastPillGwSwapTenths = gwSwapTenths;
            _lastPillGwKey = gwKey;
            _lastPillMirageActive = showMirageSwap;
            _lastPillMirageTenths = mirageTenths;
            _lastPillMirageKey = mirageKey;
            _lastPillHearthDry = showHearthDry;

            StatusPillSb.Clear();
            bool hasSegment = false;

            if (showHearthDry)
            {
                StatusPillSb.Append("HEARTH WARM (Dry)");
                hasSegment = true;
            }

            if (showMirageSwap)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                string mirageKeyStr = GetCachedKeyLabel(ref _cachedDecoyKey, ref _cachedDecoyKeyLabel, mirageKey);
                StatusPillSb.Append("[Alt+");
                StatusPillSb.Append(mirageKeyStr);
                StatusPillSb.Append("] Mirage Swap ");
                if (mirageTenths > 0)
                {
                    AppendTenthsSeconds(StatusPillSb, mirageTenths);
                }
                else
                {
                    StatusPillSb.Append("READY");
                }

                hasSegment = true;
            }

            if (showGuessWho)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                StatusPillSb.Append("Tasks: ");
                StatusPillSb.Append(gwCompleted);
                StatusPillSb.Append('/');
                StatusPillSb.Append(gwTotal);
                StatusPillSb.Append(" | ");
                if (gwSwapTenths > 0)
                {
                    StatusPillSb.Append("Swap CD: ");
                    AppendTenthsSeconds(StatusPillSb, gwSwapTenths);
                }
                else
                {
                    string gwKeyStr = GetCachedKeyLabel(ref _cachedDisguiseKey, ref _cachedDisguiseKeyLabel, gwKey);
                    StatusPillSb.Append('[');
                    StatusPillSb.Append(gwKeyStr);
                    StatusPillSb.Append("] Body-Swap READY");
                }

                if (phase == PropHuntPhase.PreHide)
                {
                    StatusPillSb.Append("  —  Blend into the villager crowd");
                }

                hasSegment = true;
            }

            if (forsakenMode != 0)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                string surgeName = localRole == PlayerRole.Seeker ? "BONEMASS" : "EIKTHYR";
                if (forsakenMode == 3)
                {
                    StatusPillSb.Append(surgeName);
                    StatusPillSb.Append(' ');
                    AppendTenthsSeconds(StatusPillSb, forsakenVal);
                }
                else if (forsakenMode == 2)
                {
                    string keyStr = GetCachedKeyLabel(ref _cachedForsakenKey, ref _cachedForsakenKeyLabel, forsakenKey);
                    StatusPillSb.Append('[');
                    StatusPillSb.Append(keyStr);
                    StatusPillSb.Append("] ");
                    StatusPillSb.Append(surgeName);
                    StatusPillSb.Append(" READY!");
                }
                else
                {
                    StatusPillSb.Append("Forsaken: ");
                    StatusPillSb.Append(forsakenVal);
                    StatusPillSb.Append('%');
                }

                hasSegment = true;
            }

            if (meadTenths > 0)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                StatusPillSb.Append(meadIsLightfoot ? "Lightfoot Mead " : "Ratatosk Mead ");
                AppendTenthsSeconds(StatusPillSb, meadTenths);
                hasSegment = true;
            }

            if (showWisp)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                StatusPillSb.Append("Wisplight Shroud");
                hasSegment = true;
            }

            if (portalSec > 0)
            {
                if (hasSegment)
                {
                    StatusPillSb.Append("   |   ");
                }

                StatusPillSb.Append("Portal CD: ");
                StatusPillSb.Append(portalSec);
                StatusPillSb.Append('s');
            }

            _statusPillText.text = StatusPillSb.ToString();
        }

        private static void UpdateRoleObjectiveCueBanner(
            PropHuntPhase phase,
            MatchMode mode,
            Player local,
            PlayerRole localRole,
            bool showBlindfold)
        {
            if (_roleCueBannerObj == null || _roleCueBannerText == null)
            {
                return;
            }

            bool isActiveRole =
                PropHuntState.IsLocalParticipant &&
                (phase == PropHuntPhase.PreHide || phase == PropHuntPhase.ActiveHunt) &&
                (localRole == PlayerRole.Hider || localRole == PlayerRole.Seeker) &&
                local != null &&
                PropHuntState.IsAlive(local);

            if (!isActiveRole)
            {
                _lastRoleCuePhase = (PropHuntPhase)(-1);
                _lastRoleCueRole = (PlayerRole)(-1);
                _lastRoleCueMode = (MatchMode)(-1);
                _roleCueVisibleUntil = 0f;
                SetActiveSafe(_roleCueBannerObj, false);
                return;
            }

            if (_lastRoleCuePhase != phase || _lastRoleCueRole != localRole || _lastRoleCueMode != mode)
            {
                _lastRoleCuePhase = phase;
                _lastRoleCueRole = localRole;
                _lastRoleCueMode = mode;
                _roleCueVisibleUntil = Time.unscaledTime + RoleCueDisplayDurationSec;

                bool isSeeker = localRole == PlayerRole.Seeker;
                _roleCueBannerText.text = FormatRoleObjectiveCueForHud(mode, isSeeker);
                _roleCueBannerText.color = isSeeker ? RoleCueSeekerColor : RoleCueHiderColor;
            }

            bool beehiveActive = _beehiveVignetteObj != null && _beehiveVignetteObj.activeSelf;
            bool statusPillVisible = _statusPillObj != null && _statusPillObj.activeSelf;
            // Strictly mutually exclusive with _statusPillObj in the single -56..-80px slot so Guess Who
            // and all other modes NEVER render duplicate stacked top banners beneath _topBarObj.
            bool inPriorityWindow = phase == PropHuntPhase.PreHide || Time.unscaledTime < _roleCueVisibleUntil;
            bool visible = !showBlindfold &&
                           !beehiveActive &&
                           !statusPillVisible &&
                           inPriorityWindow;

            SetActiveSafe(_roleCueBannerObj, visible);
        }

        internal static string GetUseKeyLabel()
        {
            if (Localization.instance != null)
            {
                string localized = Localization.instance.Localize("$KEY_Use");
                if (!string.IsNullOrWhiteSpace(localized) &&
                    localized.IndexOf("$KEY_Use", StringComparison.Ordinal) < 0)
                {
                    return localized;
                }
            }

            return "E";
        }

        internal static string FormatRoleObjectiveCueForHud(MatchMode mode, bool isSeeker)
        {
            string disguiseKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G);
            string rotLeftKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.RotateLeftKey, KeyCode.Q);
            string rotRightKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.RotateRightKey, KeyCode.E);
            string lockKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.LockPositionKey, KeyCode.F);
            string tauntKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.TauntKey, KeyCode.T);
            string smokeKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.SmokePuffKey, KeyCode.C);
            string tackleKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.TackleKey, KeyCode.K);
            string reconKey = PropHuntConfig.FormatConfigKey(PropHuntConfig.ReconKey, KeyCode.R);
            string useKey = GetUseKeyLabel();

            string cue = PropCatalog.FormatRoleObjectiveCue(
                mode,
                isSeeker,
                disguiseKey,
                rotLeftKey,
                rotRightKey,
                lockKey,
                tauntKey,
                smokeKey,
                tackleKey,
                reconKey,
                useKey);
            if (!isSeeker && !string.IsNullOrEmpty(cue))
            {
                string disguisePress = string.Equals(disguiseKey, "G", StringComparison.Ordinal)
                    ? "press [G] to disguise"
                    : $"press [{disguiseKey}] to disguise";
                // Eliminate duplicate [E] keybind copy when [Q]/[E] rotates props (keep primary disguise key).
                cue = cue.Replace($"press [{useKey}]/[{disguiseKey}] to disguise", disguisePress)
                         .Replace($"with [{useKey}]/[{disguiseKey}]", $"with [{disguiseKey}]")
                         .Replace($"[{useKey}]/[{disguiseKey}] disguise", $"[{disguiseKey}] disguise");

                // Strip redundant "HIDER PRACTICE — " prefix from Line 3 when Line 1 already displays HIDER PRACTICE.
                if (cue.StartsWith("HIDER PRACTICE — ", StringComparison.Ordinal))
                {
                    cue = cue.Substring("HIDER PRACTICE — ".Length);
                }
            }

            return cue;
        }

        private static readonly Dictionary<string, string> PropEnglishDisplayNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Norwegian/Swedish & Valheim internal nature/village names
                ["stubbe"] = "Tree Stump",
                ["trastubbe"] = "Tree Stump",
                ["trästubbe"] = "Tree Stump",
                ["stub"] = "Tree Stump",
                ["beech_stub"] = "Tree Stump",
                ["birch_stub"] = "Tree Stump",
                ["oak_stub"] = "Tree Stump",
                ["pine_stub"] = "Tree Stump",
                ["fir_stub"] = "Tree Stump",
                ["swamptree1_stub"] = "Tree Stump",
                ["kista"] = "Wood Chest",
                ["tunna"] = "Mead Barrel",
                ["tunnor"] = "Mead Barrels",
                ["stol"] = "Chair",
                ["bord"] = "Table",
                ["vagn"] = "Cart",
                ["buske"] = "Shrub",
                ["bush01"] = "Shrub",
                ["bush01_heath"] = "Shrub",
                ["bush02_en"] = "Juniper Shrub",
                ["sten"] = "Stone",
                ["stenar"] = "Stone Pile",
                ["fackla"] = "Torch",
                ["ved"] = "Wood Stack",
                ["korg"] = "Basket",
                ["kruka"] = "Clay Pot",
                ["sack"] = "Grain Sack",
                ["säck"] = "Grain Sack",
                ["lada"] = "Wooden Crate",
                ["låda"] = "Wooden Crate",
                ["crate"] = "Wooden Crate",
                ["bikupa"] = "Beehive",
                ["bank"] = "Bench",
                ["bänk"] = "Bench",
                ["sang"] = "Bed",
                ["säng"] = "Bed",
                ["eldstad"] = "Hearth",

                // Common Valheim internal prefab IDs (both with & without piece_ prefix)
                ["piece_beehive"] = "Beehive",
                ["beehive"] = "Beehive",
                ["piece_chest_wood"] = "Wood Chest",
                ["chest_wood"] = "Wood Chest",
                ["piece_chest"] = "Reinforced Chest",
                ["chest"] = "Reinforced Chest",
                ["piece_chest_private"] = "Personal Chest",
                ["chest_private"] = "Personal Chest",
                ["piece_chest_barrel"] = "Mead Barrel",
                ["chest_barrel"] = "Mead Barrel",
                ["barrel"] = "Mead Barrel",
                ["barrel_01"] = "Mead Barrel",
                ["piece_workbench"] = "Workbench",
                ["workbench"] = "Workbench",
                ["piece_workbench_ext1"] = "Chopping Block",
                ["workbench_ext1"] = "Chopping Block",
                ["piece_workbench_ext2"] = "Tanning Rack",
                ["workbench_ext2"] = "Tanning Rack",
                ["piece_workbench_ext3"] = "Adze",
                ["workbench_ext3"] = "Adze",
                ["forge"] = "Forge",
                ["forge_ext1"] = "Forge Cooler",
                ["forge_ext2"] = "Anvils",
                ["forge_ext3"] = "Smith's Anvil",
                ["forge_ext4"] = "Forge Toolrack",
                ["piece_chair"] = "Stool",
                ["chair"] = "Stool",
                ["piece_chair02"] = "Oak Chair",
                ["chair02"] = "Oak Chair",
                ["piece_chair03"] = "Darkwood Chair",
                ["chair03"] = "Darkwood Chair",
                ["piece_table"] = "Table",
                ["table"] = "Table",
                ["piece_table_round"] = "Round Table",
                ["table_round"] = "Round Table",
                ["piece_table_oak"] = "Long Heavy Table",
                ["table_oak"] = "Long Heavy Table",
                ["piece_bench01"] = "Wooden Bench",
                ["bench01"] = "Wooden Bench",
                ["piece_logbench01"] = "Sitting Log",
                ["logbench01"] = "Sitting Log",
                ["piece_groundtorch_wood"] = "Standing Torch",
                ["groundtorch_wood"] = "Standing Torch",
                ["piece_brazierfloor01"] = "Standing Brazier",
                ["brazierfloor01"] = "Standing Brazier",
                ["piece_brazierceiling01"] = "Hanging Brazier",
                ["brazierceiling01"] = "Hanging Brazier",
                ["guard_stone"] = "Ward",
                ["piece_stonecutter"] = "Stonecutter",
                ["stonecutter"] = "Stonecutter",
                ["fermenter"] = "Fermenter",
                ["wood_stack"] = "Wood Stack",
                ["stone_pile"] = "Stone Pile",
                ["piece_spinningwheel"] = "Spinning Wheel",
                ["spinningwheel"] = "Spinning Wheel",
                ["piece_artisanstation"] = "Artisan Table",
                ["artisanstation"] = "Artisan Table",
                ["piece_oven"] = "Stone Oven",
                ["oven"] = "Stone Oven",
                ["piece_bathtub"] = "Hot Tub",
                ["bathtub"] = "Hot Tub",
                ["piece_cartographytable"] = "Cartography Table",
                ["cartographytable"] = "Cartography Table",
                ["bed"] = "Bed",
                ["piece_bed02"] = "Dragon Bed",
                ["bed02"] = "Dragon Bed",
                ["hearth"] = "Hearth",
                ["bonfire"] = "Bonfire",
                ["cart"] = "Cart",
                ["smelter"] = "Smelter",
                ["charcoal_kiln"] = "Charcoal Kiln",
                ["rock_3"] = "Rock",
                ["rock_4"] = "Boulder",
                ["rock_7"] = "Boulder",
                ["rock4_coast"] = "Boulder",
                ["rock4_forest"] = "Boulder",
                ["rock3_frac"] = "Boulder",
                ["raspberrybush"] = "Raspberry Bush",
                ["blueberrybush"] = "Blueberry Bush",
                ["cloudberrybush"] = "Cloudberry Bush",
                ["beech_sapling"] = "Beech Sapling",
                ["firtree_small"] = "Small Fir Tree",
                ["firtree_small_dead"] = "Small Fir Tree",
                ["firtree_oldlog"] = "Fallen Fir Log",
                ["firtree_log"] = "Fallen Fir Log",
                ["firtree_log_half"] = "Fallen Fir Log",
                ["pinetree_log"] = "Fallen Pine Log",
                ["pinetree_log_half"] = "Fallen Pine Log",
                ["beech_log"] = "Fallen Beech Log",
                ["beech_log_half"] = "Fallen Beech Log",
                ["birch_log"] = "Fallen Birch Log",
                ["birch_log_half"] = "Fallen Birch Log",
                ["oak_log"] = "Fallen Oak Log",
                ["oak_log_half"] = "Fallen Oak Log",
                ["pickable_branch"] = "Wood Branch",
                ["pickable_stone"] = "Stone",
                ["pickable_mushroom"] = "Mushroom",
                ["pickable_mushroom_yellow"] = "Yellow Mushroom",
                ["pickable_dandelion"] = "Dandelion",
                ["pickable_thistle"] = "Thistle"
            };

        internal static string MapPropDisplayNameToEnglish(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "Prop";
            }

            string trimmed = rawName.Trim();
            if (trimmed.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - "(Clone)".Length).Trim();
            }

            if (trimmed.StartsWith("$", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1).Trim();
            }

            if (trimmed.Length == 0)
            {
                return "Prop";
            }

            if (PropEnglishDisplayNames.TryGetValue(trimmed, out string exact))
            {
                return exact;
            }

            if (trimmed.StartsWith("piece_", StringComparison.OrdinalIgnoreCase))
            {
                string withoutPiece = trimmed.Substring("piece_".Length);
                if (PropEnglishDisplayNames.TryGetValue(withoutPiece, out string mappedPiece))
                {
                    return mappedPiece;
                }
            }

            if (trimmed.StartsWith("prop_", StringComparison.OrdinalIgnoreCase))
            {
                string withoutProp = trimmed.Substring("prop_".Length);
                if (PropEnglishDisplayNames.TryGetValue(withoutProp, out string mappedProp))
                {
                    return mappedProp;
                }
            }

            string lower = trimmed.ToLowerInvariant();
            if (lower.Contains("stubbe") || lower.EndsWith("_stub", StringComparison.Ordinal))
            {
                return "Tree Stump";
            }

            if (lower.Contains("barrel"))
            {
                return "Mead Barrel";
            }

            if (lower.Contains("beehive"))
            {
                return "Beehive";
            }

            if (lower.EndsWith("_oldlog", StringComparison.Ordinal) ||
                lower.EndsWith("_log", StringComparison.Ordinal) ||
                lower.EndsWith("_log_half", StringComparison.Ordinal))
            {
                return "Fallen Log";
            }

            if (lower.StartsWith("rock_", StringComparison.Ordinal) || lower.StartsWith("rock4_", StringComparison.Ordinal))
            {
                return "Boulder";
            }

            return trimmed;
        }

        internal static string FormatDisguisePillLabel(string propDisplayName, bool isLocked)
        {
            string cleanName = MapPropDisplayNameToEnglish(propDisplayName);
            DisguisePillSb.Clear();
            DisguisePillSb.Append("Disguised: ");
            DisguisePillSb.Append(cleanName);
            if (isLocked)
            {
                DisguisePillSb.Append(" (Locked)");
            }

            return DisguisePillSb.ToString();
        }

        internal static string FormatPropFallbackDisplayName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return "Prop";
            }

            string trimmed = prefabName.Trim();
            string mapped = MapPropDisplayNameToEnglish(trimmed);
            if (!string.Equals(mapped, trimmed, StringComparison.Ordinal))
            {
                return mapped;
            }

            string cleaned = trimmed;
            if (cleaned.StartsWith("piece_", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring("piece_".Length);
            }
            else if (cleaned.StartsWith("pickable_", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring("pickable_".Length);
            }

            var sb = new StringBuilder(cleaned.Length + 4);
            bool capitalizeNext = true;
            for (int i = 0; i < cleaned.Length; i++)
            {
                char ch = cleaned[i];
                if (ch == '_' || ch == '-' || ch == ' ')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }

                    capitalizeNext = true;
                    continue;
                }

                if (char.IsDigit(ch))
                {
                    // Skip trailing numeric prefab suffixes like 01/02/03 while keeping meaningful digits if isolated.
                    continue;
                }

                if (i > 0 && char.IsUpper(ch) && char.IsLower(cleaned[i - 1]) && sb.Length > 0 && sb[sb.Length - 1] != ' ')
                {
                    sb.Append(' ');
                    capitalizeNext = true;
                }

                sb.Append(capitalizeNext ? char.ToUpperInvariant(ch) : char.ToLowerInvariant(ch));
                capitalizeNext = false;
            }

            string result = sb.ToString().Trim();
            return result.Length > 0 ? MapPropDisplayNameToEnglish(result) : mapped;
        }

        private static string ResolveDisguiseDisplayName(int disguiseHash)
        {
            string fallbackPrefab = null;
            if (PropWhitelist.TryGetEntry(disguiseHash, out PropWhitelistEntry entry) &&
                !string.IsNullOrWhiteSpace(entry.PrefabName))
            {
                fallbackPrefab = entry.PrefabName;
            }

            if (ZNetScene.instance != null)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(disguiseHash);
                if (prefab != null)
                {
                    if (string.IsNullOrWhiteSpace(fallbackPrefab))
                    {
                        fallbackPrefab = prefab.name;
                    }

                    Hoverable hoverable = prefab.GetComponent<Hoverable>() ?? prefab.GetComponentInChildren<Hoverable>(true);
                    if (hoverable != null)
                    {
                        string hoverName = PropSampler.SanitizeHoverName(hoverable.GetHoverName());
                        if (!string.IsNullOrEmpty(hoverName))
                        {
                            return MapPropDisplayNameToEnglish(hoverName);
                        }
                    }

                    Piece piece = prefab.GetComponent<Piece>();
                    if (piece != null && !string.IsNullOrWhiteSpace(piece.m_name))
                    {
                        string pieceName = PropSampler.SanitizeHoverName(piece.m_name);
                        if (!string.IsNullOrEmpty(pieceName))
                        {
                            return MapPropDisplayNameToEnglish(pieceName);
                        }
                    }
                }
            }

            return FormatPropFallbackDisplayName(fallbackPrefab);
        }

        private static void UpdateDisguiseStatePill(PropHuntPhase phase, MatchMode mode, Player local, PlayerRole localRole)
        {
            if (_disguiseStatePillObj == null || _disguiseStatePillText == null)
            {
                return;
            }

            bool eligible =
                (phase == PropHuntPhase.PreHide || phase == PropHuntPhase.ActiveHunt) &&
                mode != MatchMode.GuessWho &&
                local != null &&
                localRole == PlayerRole.Hider &&
                PropHuntState.IsAlive(local) &&
                !PropHuntState.IsPlayerPetrified(local);

            int disguiseHash = eligible ? PropHuntState.GetDisguiseHash(local) : 0;
            bool show = eligible && disguiseHash != 0;
            SetActiveSafe(_disguiseStatePillObj, show);
            if (!show)
            {
                _lastDisguisePillHash = 0;
                _lastDisguisePillLocked = false;
                return;
            }

            bool isLocked = PropHuntState.IsPositionLocked(local);
            if (_lastDisguisePillHash == disguiseHash &&
                _lastDisguisePillLocked == isLocked &&
                !string.IsNullOrEmpty(_disguiseStatePillText.text))
            {
                return;
            }

            _lastDisguisePillHash = disguiseHash;
            _lastDisguisePillLocked = isLocked;

            string displayName = ResolveDisguiseDisplayName(disguiseHash);
            string label = FormatDisguisePillLabel(displayName, isLocked);
            _disguiseStatePillText.text = label;
            _disguiseStatePillText.color = isLocked ? DefaultTopBarColor : WarmParchmentColor;

            if (_disguiseStatePillBg != null)
            {
                _disguiseStatePillBg.color = isLocked ? AbilityPillBgActive : WeatheredDarkOakBgColor;
            }

            if (_disguiseStatePillOutline != null)
            {
                _disguiseStatePillOutline.effectColor = isLocked ? HammeredGoldActiveBorderColor : HammeredGoldBorderColor;
            }

            if (_disguiseStatePillRect != null)
            {
                float pillWidth = Mathf.Clamp(28f + label.Length * 7.6f, 186f, 340f);
                _disguiseStatePillRect.sizeDelta = new Vector2(pillWidth, DisguisePillHeightPx);
            }
        }

        private static bool IsStormOrWetWeatherActive()
        {
            ArenaWeatherPreset preset = PropHuntConfig.EffectiveWeatherPreset;
            if (preset == ArenaWeatherPreset.Thunderstorm ||
                preset == ArenaWeatherPreset.Blizzard ||
                preset == ArenaWeatherPreset.MistyFog)
            {
                return true;
            }

            EnvMan env = EnvMan.instance;
            EnvSetup currentEnv = env != null ? env.GetCurrentEnvironment() : null;
            string envName = currentEnv != null ? currentEnv.m_name : null;
            if (string.IsNullOrEmpty(envName))
            {
                return false;
            }

            return envName.IndexOf("rain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   envName.IndexOf("storm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   envName.IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   envName.IndexOf("blizzard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   envName.IndexOf("mist", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void UpdateBeehiveVignette(PropHuntPhase phase)
        {
            if (_beehiveVignetteObj == null)
            {
                return;
            }

            float remaining = PropHuntState.LocalBeehiveDistractionRemaining;
            bool show = phase == PropHuntPhase.ActiveHunt && remaining > 0.01f;
            SetActiveSafe(_beehiveVignetteObj, show);
            if (!show)
            {
                return;
            }

            float fade = Mathf.Clamp01(remaining / 0.6f);
            float buzz = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 28f);
            float alpha = BeehiveVignetteBaseColor.a * fade * buzz;
            Color edgeColor = new Color(BeehiveVignetteBaseColor.r, BeehiveVignetteBaseColor.g, BeehiveVignetteBaseColor.b, alpha);

            for (int i = 0; i < BeehiveEdgeImages.Length; i++)
            {
                if (BeehiveEdgeImages[i] != null)
                {
                    BeehiveEdgeImages[i].color = edgeColor;
                }
            }

            if (_beehiveBannerText != null)
            {
                _beehiveBannerText.color = new Color(
                    BeehiveBannerColor.r,
                    BeehiveBannerColor.g,
                    BeehiveBannerColor.b,
                    BeehiveBannerColor.a * fade);
            }
        }

        private static void AppendTenthsSeconds(StringBuilder sb, int tenths)
        {
            int safe = Math.Max(0, tenths);
            sb.Append(safe / 10);
            sb.Append('.');
            sb.Append(safe % 10);
            sb.Append('s');
        }

        internal static bool ShouldHideVanillaHotkeyBar(
            PropHuntPhase phase,
            MatchMode mode,
            PlayerRole localRole,
            bool localAlive,
            int disguiseHash)
        {
            bool isRoundActive = phase == PropHuntPhase.PreHide || phase == PropHuntPhase.ActiveHunt;
            return isRoundActive &&
                   mode != MatchMode.GuessWho &&
                   localRole == PlayerRole.Hider &&
                   localAlive &&
                   disguiseHash != 0;
        }

        private static HotkeyBar ResolveVanillaHotkeyBar()
        {
            if (GUIManager.IsHeadless())
            {
                return null;
            }

            if (_cachedHotkeyBar != null)
            {
                return _cachedHotkeyBar;
            }

            Hud hud = Hud.instance;
            if (hud == null)
            {
                return null;
            }

            if (hud.m_rootObject != null)
            {
                _cachedHotkeyBar = hud.m_rootObject.GetComponentInChildren<HotkeyBar>(true);
            }

            if (_cachedHotkeyBar == null)
            {
                _cachedHotkeyBar = hud.GetComponentInChildren<HotkeyBar>(true);
            }

            return _cachedHotkeyBar;
        }

        private static void UpdateVanillaHotkeyBarVisibility(PropHuntPhase phase, MatchMode mode, Player local, PlayerRole localRole)
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            bool localAlive = local != null && PropHuntState.IsAlive(local);
            int disguiseHash = local != null ? PropHuntState.GetDisguiseHash(local) : 0;
            bool shouldHide = ShouldHideVanillaHotkeyBar(phase, mode, localRole, localAlive, disguiseHash);

            if (shouldHide)
            {
                HotkeyBar bar = ResolveVanillaHotkeyBar();
                if (bar == null)
                {
                    return;
                }

                GameObject barGo = bar.gameObject;
                if (!_hotkeyBarHidden)
                {
                    _originalHotkeyBarActive = barGo.activeSelf;
                    _hotkeyBarHidden = true;
                }

                if (barGo.activeSelf)
                {
                    barGo.SetActive(false);
                }
            }
            else
            {
                RestoreVanillaHotkeyBar();
            }
        }

        private static void RestoreVanillaHotkeyBar()
        {
            if (!_hotkeyBarHidden)
            {
                return;
            }

            _hotkeyBarHidden = false;
            if (!GUIManager.IsHeadless())
            {
                HotkeyBar bar = ResolveVanillaHotkeyBar();
                if (bar != null && bar.gameObject != null)
                {
                    bar.gameObject.SetActive(_originalHotkeyBarActive);
                }
            }

            _originalHotkeyBarActive = true;
        }

        private static void HideAllPanels()
        {
            RestoreVanillaHotkeyBar();
            SetActiveSafe(_blindfoldObj, false);
            SetActiveSafe(_topBarObj, false);
            SetActiveSafe(_statusPillObj, false);
            SetActiveSafe(_roleCueBannerObj, false);
            SetActiveSafe(_worldPromptObj, false);
            SetActiveSafe(_abilityStripObj, false);
            SetActiveSafe(_disguiseStatePillObj, false);
            SetActiveSafe(_radarLegendObj, false);
            SetActiveSafe(_beehiveVignetteObj, false);
            SetActiveSafe(_lateJoinBannerObj, false);
            SetActiveSafe(_controlsHintObj, false);
            SetActiveSafe(_roundBannerObj, false);
            SetActiveSafe(_scoreboardObj, false);

            if (_topBarText != null)
            {
                _topBarText.color = DefaultTopBarColor;
            }

            if (_blindfoldText != null)
            {
                _blindfoldText.color = DefaultBlindfoldColor;
            }

            if (_controlsHintText != null)
            {
                _controlsHintText.color = Color.white;
            }
        }

        private static void ResetDirtyTextCaches()
        {
            _lastBlindfoldSec = -1;
            _lastBlindfoldMode = (MatchMode)(-1);
            _lastBlindfoldLoadout = (SeekerLoadoutClass)(-1);
            _lastBlindfoldPrimaryDmg = -1;
            _lastBlindfoldWhiffHp = -1;

            _lastRoleCuePhase = (PropHuntPhase)(-1);
            _lastRoleCueRole = (PlayerRole)(-1);
            _lastRoleCueMode = (MatchMode)(-1);
            _roleCueVisibleUntil = 0f;
            _lastWorldPromptKind = 0;
            _lastWorldPromptArgA = 0;
            _lastWorldPromptArgB = 0;
            _lastWorldPromptKeyLabel = string.Empty;
            _lastWorldPromptText = string.Empty;

            _lastTopBarPhase = (PropHuntPhase)(-1);
            _lastTopBarSec = -1;
            _lastTopBarRole = (PlayerRole)(-1);
            _lastTopBarMode = (MatchMode)(-1);
            _lastTopBarBadgeMode = (MatchMode)(-1);
            _lastTopBarArena = null;

            for (int i = 0; i < MaxAbilityPillSlots; i++)
            {
                AbilityPills[i].LastIconKey = null;
                AbilityPills[i].LastStateCode = -1;
                AbilityPills[i].LastKeyLabel = null;
                AbilityPills[i].LastActionLabel = null;
                AbilityPills[i].LastStatusLabel = null;
            }
            _lastAbilityStripSlotCount = -1;
            _lastDisguisePillHash = 0;
            _lastDisguisePillLocked = false;
            _lastTopBarCountA = -1;
            _lastTopBarCountB = -1;
            _lastTopBarCountC = -1;
            _lastTopBarOverdrive = false;
            _lastTopBarRouletteWarnSec = -1;
            _lastTopBarStormActive = false;
            _lastTopBarStormOutside = false;
            _lastTopBarStormRadiusMeters = -1;
            _lastTopBarStormDps = -1;

            _lastHintKind = 0;
            _lastHintPhase = (PropHuntPhase)(-1);
            _lastHintMode = (MatchMode)(-1);
            _lastHintLocked = false;
            _lastHintPetrified = false;
            _lastHintRescuePct = -1;
            _lastHintMorphSec = -1;
            _lastHintSwapsRemaining = int.MinValue;
            _lastHintHasSwapLimit = false;
            _lastHintTauntSec = -1;
            _lastHintDecoyCharges = -1;
            _lastHintSmokeCharges = -1;
            _lastHintAnkleBiter = false;
            _lastHintAnkleBiterSec = -1;
            _lastHintTackleKey = KeyCode.None;
            _lastHintSeekerLoadout = (SeekerLoadoutClass)(-1);
            _lastHintSeekerUtility = (SeekerUtilityType)(-1);
            _lastHintUtilityCdSec = -1;
            _lastHintEchoEnabled = false;
            _lastHintEchoCdSec = -1;
            _lastHintReconKey = KeyCode.None;
            _lastHintSeekerDmg = -1;
            _lastHintSeekerWhiff = -1;
            _lastHintSeekerHitHeal = -1;
            _lastHintSeekerKillHeal = -1;
            _lastHintMenuKey = KeyCode.None;
            _lastHintScoreboardKey = KeyCode.None;
            _lastHintSpectateLabel = null;
            _lastLateJoinMenuKey = KeyCode.None;

            _lastBannerWinner = (WinningTeam)(-1);
            _lastBannerSummary = null;
            _lastBannerVoteLine = null;
            _lastBannerSec = -1;

            _lastPillPhase = (PropHuntPhase)(-1);
            _lastPillWisp = false;
            _lastPillRole = (PlayerRole)(-1);
            _lastPillForsakenMode = -1;
            _lastPillForsakenValue = -1;
            _lastPillForsakenKey = KeyCode.None;
            _lastPillMeadTenths = -1;
            _lastPillMeadIsLightfoot = false;
            _lastPillPortalSec = -1;
            _lastPillGuessWho = false;
            _lastPillGwCompleted = -1;
            _lastPillGwTotal = -1;
            _lastPillGwSwapTenths = -1;
            _lastPillGwKey = KeyCode.None;
            _lastPillMirageActive = false;
            _lastPillMirageTenths = -1;
            _lastPillMirageKey = KeyCode.None;
            _lastPillHearthDry = false;
        }

        private static void ResetCountdownTrackers()
        {
            _lastCountdownPhase = PropHuntPhase.Lobby;
            _lastCountdownWholeSec = -1;
            _overdriveNotifiedThisRound = false;
            _nextStormOutsideAlertTime = 0f;
            _lastRoleCuePhase = (PropHuntPhase)(-1);
            _lastRoleCueRole = (PlayerRole)(-1);
            _lastRoleCueMode = (MatchMode)(-1);
            _roleCueVisibleUntil = 0f;
            _lastWorldPromptKind = 0;
            _lastWorldPromptArgA = 0;
            _lastWorldPromptArgB = 0;
            _lastWorldPromptKeyLabel = string.Empty;
            _lastWorldPromptText = string.Empty;
        }

        private static bool IsTextInputBlocking()
        {
            return PropHuntMenuPanel.IsMenuOpen ||
                   global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   Menu.IsVisible() ||
                   Minimap.IsOpen() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static void BuildGui()
        {
            if (GUIManager.IsHeadless())
            {
                return;
            }

            DestroyGui();

            if (GUIManager.CustomGUIFront == null || GUIManager.Instance == null)
            {
                return;
            }

            Font font = GUIManager.Instance.AveriaSerifBold;

            _rootObj = new GameObject("PropHuntHudRoot", typeof(RectTransform));
            _rootObj.hideFlags = HideFlags.HideAndDontSave;
            _rootObj.transform.SetParent(GUIManager.CustomGUIFront.transform, false);
            StretchFull(_rootObj.GetComponent<RectTransform>());

            // Blindfold overlay (full screen)
            _blindfoldObj = CreatePanel(
                "PropHuntBlindfold",
                _rootObj.transform,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Color(0.02f, 0.02f, 0.04f, 1.0f));
            _blindfoldText = CreateTextElement(
                "BlindfoldText",
                _blindfoldObj.transform,
                font,
                32,
                DefaultBlindfoldColor,
                TextAnchor.MiddleCenter,
                new Vector2(0.10f, 0.20f),
                new Vector2(0.90f, 0.80f),
                Vector2.zero,
                Vector2.zero);
            _blindfoldText.resizeTextForBestFit = true;
            _blindfoldText.resizeTextMinSize = 18;
            _blindfoldText.resizeTextMaxSize = 32;

            // Top-center match bar (translucent dark charred-oak & thin warm-bronze header panel matching Flood/Deathrun, top HUD height <= 80px)
            _topBarObj = CreatePanel(
                "PropHuntTopBar",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-420f, -52f),
                new Vector2(420f, -6f),
                TopBarCharredOakBgColor);
            AddHammeredGoldOutline(_topBarObj, TopBarWarmBronzeBorderColor, new Vector2(1.2f, -1.2f));

            var modeBadgeGo = new GameObject("TopBarModeBadgeIcon", typeof(RectTransform), typeof(Image));
            modeBadgeGo.hideFlags = HideFlags.HideAndDontSave;
            modeBadgeGo.transform.SetParent(_topBarObj.transform, false);
            RectTransform badgeRt = modeBadgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(8f, 8f);
            badgeRt.sizeDelta = new Vector2(28f, 28f);
            _topBarModeBadgeImage = modeBadgeGo.GetComponent<Image>();
            _topBarModeBadgeImage.preserveAspect = true;
            _topBarModeBadgeImage.raycastTarget = false;
            _topBarModeBadgeImage.sprite = PropHuntIconAtlas.GetModeSprite(MatchMode.Standard);
            // Keep floating badge hidden inside framed charred-oak header so centered Lines 1-2 stay symmetrical.
            _topBarModeBadgeImage.enabled = false;
            modeBadgeGo.SetActive(false);

            _topBarText = CreateTextElement(
                "TopBarText",
                _topBarObj.transform,
                font,
                19,
                DefaultTopBarColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(16f, 2f),
                new Vector2(-16f, -2f));
            _topBarText.supportRichText = true;
            _topBarText.resizeTextForBestFit = false;
            _topBarText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _topBarText.verticalOverflow = VerticalWrapMode.Overflow;

            Outline topBarOutline = _topBarText.GetComponent<Outline>();
            if (topBarOutline != null)
            {
                topBarOutline.effectColor = TopBarOutlineColor;
                topBarOutline.effectDistance = new Vector2(1.2f, -1.2f);
            }

            Shadow topBarShadow = _topBarText.gameObject.AddComponent<Shadow>();
            topBarShadow.effectColor = TopBarShadowColor;
            topBarShadow.effectDistance = new Vector2(2f, -2f);

            // Compact single-line top-center objective/status pill (Y = -56..-80px; total top HUD height <= 80px)
            _statusPillObj = CreatePanel(
                "PropHuntStatusPill",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-440f, -80f),
                new Vector2(440f, -56f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_statusPillObj, new Color(0.784f, 0.608f, 0.235f, 0.72f), new Vector2(1.2f, -1.2f));
            _statusPillText = CreateTextElement(
                "StatusPillText",
                _statusPillObj.transform,
                font,
                14,
                StatusPillCyanColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(10f, 1f),
                new Vector2(-10f, -1f));
            _statusPillText.resizeTextForBestFit = true;
            _statusPillText.resizeTextMinSize = 11;
            _statusPillText.resizeTextMaxSize = 14;

            // Concise top-center round-start newcomer role & objective cue banner (mutually exclusive
            // with _statusPillObj in the exact same -56..-80px slot so total top HUD height stays <= 80px)
            _roleCueBannerObj = CreatePanel(
                "PropHuntRoleObjectiveCueBanner",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-440f, -80f),
                new Vector2(440f, -56f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_roleCueBannerObj, new Color(0.784f, 0.608f, 0.235f, 0.76f), new Vector2(1.2f, -1.2f));
            _roleCueBannerText = CreateTextElement(
                "RoleObjectiveCueText",
                _roleCueBannerObj.transform,
                font,
                14,
                RoleCueHiderColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(12f, 1f),
                new Vector2(-12f, -1f));
            _roleCueBannerText.resizeTextForBestFit = true;
            _roleCueBannerText.resizeTextMinSize = 11;
            _roleCueBannerText.resizeTextMaxSize = 14;

            // Amber buzzing screen-edge vignette overlay for Beehive Booby-Decoy distraction
            _beehiveVignetteObj = new GameObject("PropHuntBeehiveVignette", typeof(RectTransform));
            _beehiveVignetteObj.hideFlags = HideFlags.HideAndDontSave;
            _beehiveVignetteObj.transform.SetParent(_rootObj.transform, false);
            StretchFull(_beehiveVignetteObj.GetComponent<RectTransform>());

            GameObject topEdge = CreatePanel(
                "BeehiveEdgeTop",
                _beehiveVignetteObj.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, -54f),
                Vector2.zero,
                BeehiveVignetteBaseColor);
            GameObject bottomEdge = CreatePanel(
                "BeehiveEdgeBottom",
                _beehiveVignetteObj.transform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                Vector2.zero,
                new Vector2(0f, 54f),
                BeehiveVignetteBaseColor);
            GameObject leftEdge = CreatePanel(
                "BeehiveEdgeLeft",
                _beehiveVignetteObj.transform,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(0f, 54f),
                new Vector2(54f, -54f),
                BeehiveVignetteBaseColor);
            GameObject rightEdge = CreatePanel(
                "BeehiveEdgeRight",
                _beehiveVignetteObj.transform,
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(-54f, 54f),
                new Vector2(0f, -54f),
                BeehiveVignetteBaseColor);

            BeehiveEdgeImages[0] = topEdge.GetComponent<Image>();
            BeehiveEdgeImages[1] = bottomEdge.GetComponent<Image>();
            BeehiveEdgeImages[2] = leftEdge.GetComponent<Image>();
            BeehiveEdgeImages[3] = rightEdge.GetComponent<Image>();

            _beehiveBannerText = CreateTextElement(
                "BeehiveBuzzBannerText",
                _beehiveVignetteObj.transform,
                font,
                22,
                BeehiveBannerColor,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-280f, -138f),
                new Vector2(280f, -106f));
            _beehiveBannerText.text = "THE BEES ARE NOT HAPPY!";

            // Subtle top-center pill for non-participating players when a match is in progress
            _lateJoinBannerObj = CreatePanel(
                "PropHuntLateJoinBanner",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-270f, -44f),
                new Vector2(270f, -14f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_lateJoinBannerObj, HammeredGoldBorderColor, new Vector2(1.2f, -1.2f));
            _lateJoinBannerText = CreateTextElement(
                "LateJoinBannerText",
                _lateJoinBannerObj.transform,
                font,
                14,
                LateJoinBannerColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(12f, 2f),
                new Vector2(-12f, -2f));
            _lateJoinBannerText.resizeTextForBestFit = true;
            _lateJoinBannerText.resizeTextMinSize = 11;
            _lateJoinBannerText.resizeTextMaxSize = 14;

            // Compact bottom-center Spectator controls hint (hidden during active Hider/Seeker gameplay)
            _controlsHintObj = CreatePanel(
                "PropHuntControlsHint",
                _rootObj.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-420f, 18f),
                new Vector2(420f, 52f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_controlsHintObj, HammeredGoldBorderColor, new Vector2(1.2f, -1.2f));
            _controlsHintText = CreateTextElement(
                "ControlsHintText",
                _controlsHintObj.transform,
                font,
                14,
                WarmParchmentColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(12f, 3f),
                new Vector2(-12f, -3f));
            _controlsHintText.resizeTextForBestFit = true;
            _controlsHintText.resizeTextMinSize = 10;
            _controlsHintText.resizeTextMaxSize = 14;

            // Visual uGUI Ability Pill Strip & Hider "Disguised As" Pill anchored cleanly at bottom-center
            BuildAbilityPillStrip(font);
            BuildDisguiseStatePill(font);
            BuildWorldProximityPrompt(font);

            // Compact Radar Legend Strip anchored directly under the top-right tactical minimap
            BuildRadarLegendStrip(font);

            // End-of-round banner
            _roundBannerObj = CreatePanel(
                "PropHuntRoundBanner",
                _rootObj.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-480f, -90f),
                new Vector2(480f, 270f),
                new Color(0.129f, 0.086f, 0.055f, 0.94f));
            AddHammeredGoldOutline(_roundBannerObj, HammeredGoldBorderColor, new Vector2(1.8f, -1.8f));
            _roundBannerText = CreateTextElement(
                "RoundBannerText",
                _roundBannerObj.transform,
                font,
                22,
                DefaultTopBarColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 14f),
                new Vector2(-20f, -14f));
            _roundBannerText.resizeTextForBestFit = true;
            _roundBannerText.resizeTextMinSize = 14;
            _roundBannerText.resizeTextMaxSize = 26;
            _roundBannerText.verticalOverflow = VerticalWrapMode.Truncate;

            // Scoreboard overlay
            _scoreboardObj = CreatePanel(
                "PropHuntScoreboard",
                _rootObj.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-370f, -235f),
                new Vector2(370f, 215f),
                new Color(0.129f, 0.086f, 0.055f, 0.94f));
            AddHammeredGoldOutline(_scoreboardObj, HammeredGoldBorderColor, new Vector2(1.8f, -1.8f));
            _scoreboardText = CreateTextElement(
                "ScoreboardText",
                _scoreboardObj.transform,
                font,
                18,
                WarmParchmentColor,
                TextAnchor.UpperLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 16f),
                new Vector2(-20f, -16f));
            _scoreboardText.resizeTextForBestFit = true;
            _scoreboardText.resizeTextMinSize = 12;
            _scoreboardText.resizeTextMaxSize = 18;

            ResetDirtyTextCaches();
            _scoreboardDirty = true;
            _lastScoreboardRound = -1;
            HideAllPanels();
            _isHudHidden = true;
        }

        private static void DestroyGui()
        {
            RestoreVanillaHotkeyBar();
            _cachedHotkeyBar = null;

            if (_rootObj != null)
            {
                UnityEngine.Object.Destroy(_rootObj);
                _rootObj = null;
            }

            _blindfoldObj = null;
            _blindfoldText = null;
            _topBarObj = null;
            _topBarModeBadgeImage = null;
            _lastTopBarBadgeMode = (MatchMode)(-1);
            _topBarText = null;
            _statusPillObj = null;
            _statusPillText = null;
            _roleCueBannerObj = null;
            _roleCueBannerText = null;
            _worldPromptObj = null;
            _worldPromptRect = null;
            _worldPromptText = null;
            _lastWorldPromptText = string.Empty;
            _lastWorldPromptKind = 0;
            _lastWorldPromptArgA = 0;
            _lastWorldPromptArgB = 0;
            _lastWorldPromptKeyLabel = string.Empty;
            _abilityStripObj = null;
            _abilityStripRect = null;
            _lastAbilityStripSlotCount = -1;
            for (int i = 0; i < MaxAbilityPillSlots; i++)
            {
                AbilityPills[i] = default;
            }
            _disguiseStatePillObj = null;
            _disguiseStatePillRect = null;
            _disguiseStatePillBg = null;
            _disguiseStatePillOutline = null;
            _disguiseStatePillText = null;
            _lastDisguisePillHash = 0;
            _lastDisguisePillLocked = false;
            _radarLegendObj = null;
            _lastRadarLegendTopOffsetY = float.NaN;
            _lastRadarLegendLeftOffsetX = float.NaN;
            _lastRadarLegendRightOffsetX = float.NaN;
            for (int i = 0; i < RadarLegendCount; i++)
            {
                RadarLegendIcons[i] = null;
            }
            _beehiveVignetteObj = null;
            for (int i = 0; i < BeehiveEdgeImages.Length; i++)
            {
                BeehiveEdgeImages[i] = null;
            }
            _beehiveBannerText = null;
            _lateJoinBannerObj = null;
            _lateJoinBannerText = null;
            _controlsHintObj = null;
            _controlsHintText = null;
            _roundBannerObj = null;
            _roundBannerText = null;
            _scoreboardObj = null;
            _scoreboardText = null;
            _isHudHidden = false;
        }

        private static void BuildAbilityPillStrip(Font font)
        {
            _abilityStripObj = new GameObject("PropHuntAbilityPillStrip", typeof(RectTransform));
            _abilityStripObj.hideFlags = HideFlags.HideAndDontSave;
            _abilityStripObj.transform.SetParent(_rootObj.transform, false);
            _abilityStripRect = _abilityStripObj.GetComponent<RectTransform>();
            _abilityStripRect.anchorMin = new Vector2(0.5f, 0f);
            _abilityStripRect.anchorMax = new Vector2(0.5f, 0f);
            _abilityStripRect.pivot = new Vector2(0.5f, 0f);
            _abilityStripRect.anchoredPosition = new Vector2(0f, 76f);
            float maxWidth = MaxAbilityPillSlots * AbilityPillWidth + (MaxAbilityPillSlots - 1) * AbilityPillSpacing;
            _abilityStripRect.sizeDelta = new Vector2(maxWidth, AbilityPillHeight);

            for (int i = 0; i < MaxAbilityPillSlots; i++)
            {
                float x = i * (AbilityPillWidth + AbilityPillSpacing);
                GameObject pillGo = CreatePanel(
                    $"AbilityPill_{i}",
                    _abilityStripObj.transform,
                    new Vector2(0f, 0f),
                    new Vector2(0f, 0f),
                    new Vector2(x, 0f),
                    new Vector2(x + AbilityPillWidth, AbilityPillHeight),
                    AbilityPillBgNormal);

                Image pillBg = pillGo.GetComponent<Image>();
                Outline pillOutline = pillBg.gameObject.AddComponent<Outline>();
                pillOutline.effectColor = HammeredGoldBorderColor;
                pillOutline.effectDistance = new Vector2(1.5f, -1.5f);

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.hideFlags = HideFlags.HideAndDontSave;
                iconGo.transform.SetParent(pillGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(6f, 0f);
                iconRt.sizeDelta = new Vector2(26f, 26f);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                Text keyText = CreateTextElement(
                    "KeyLabel",
                    pillGo.transform,
                    font,
                    12,
                    DefaultTopBarColor,
                    TextAnchor.UpperLeft,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(36f, 21f),
                    new Vector2(-4f, -3f));
                keyText.resizeTextForBestFit = true;
                keyText.resizeTextMinSize = 8;
                keyText.resizeTextMaxSize = 12;

                Text statusText = CreateTextElement(
                    "StatusLabel",
                    pillGo.transform,
                    font,
                    11,
                    WarmParchmentColor,
                    TextAnchor.LowerLeft,
                    Vector2.zero,
                    Vector2.one,
                    new Vector2(36f, 3f),
                    new Vector2(-4f, -21f));
                statusText.resizeTextForBestFit = true;
                statusText.resizeTextMinSize = 8;
                statusText.resizeTextMaxSize = 11;

                AbilityPills[i] = new AbilityPillSlot
                {
                    Root = pillGo,
                    Background = pillBg,
                    BorderOutline = pillOutline,
                    Icon = iconImg,
                    KeyText = keyText,
                    StatusText = statusText,
                    LastIconKey = null,
                    LastStateCode = -1,
                    LastKeyLabel = null,
                    LastActionLabel = null,
                    LastStatusLabel = null
                };
                pillGo.SetActive(false);
            }
        }

        private static void BuildDisguiseStatePill(Font font)
        {
            _disguiseStatePillObj = CreatePanel(
                "PropHuntDisguiseStatePill",
                _rootObj.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                Vector2.zero,
                WeatheredDarkOakBgColor);

            _disguiseStatePillRect = _disguiseStatePillObj.GetComponent<RectTransform>();
            _disguiseStatePillRect.pivot = new Vector2(0.5f, 0f);
            _disguiseStatePillRect.anchoredPosition = new Vector2(0f, DisguisePillBottomOffsetY);
            _disguiseStatePillRect.sizeDelta = new Vector2(220f, DisguisePillHeightPx);

            _disguiseStatePillBg = _disguiseStatePillObj.GetComponent<Image>();
            _disguiseStatePillOutline = AddHammeredGoldOutline(_disguiseStatePillObj, HammeredGoldBorderColor, new Vector2(1.3f, -1.3f));

            _disguiseStatePillText = CreateTextElement(
                "DisguiseStateText",
                _disguiseStatePillObj.transform,
                font,
                13,
                WarmParchmentColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(10f, 1f),
                new Vector2(-10f, -1f));
            _disguiseStatePillText.resizeTextForBestFit = true;
            _disguiseStatePillText.resizeTextMinSize = 10;
            _disguiseStatePillText.resizeTextMaxSize = 13;

            _disguiseStatePillObj.SetActive(false);
        }

        private static void BuildWorldProximityPrompt(Font font)
        {
            _worldPromptObj = CreatePanel(
                "PropHuntWorldProximityPrompt",
                _rootObj.transform,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                Vector2.zero,
                WeatheredDarkOakBgColor);

            _worldPromptRect = _worldPromptObj.GetComponent<RectTransform>();
            _worldPromptRect.pivot = new Vector2(0.5f, 0.5f);
            _worldPromptRect.sizeDelta = new Vector2(290f, 30f);
            AddHammeredGoldOutline(_worldPromptObj, HammeredGoldActiveBorderColor, new Vector2(1.3f, -1.3f));

            _worldPromptText = CreateTextElement(
                "WorldProximityPromptText",
                _worldPromptObj.transform,
                font,
                14,
                DefaultTopBarColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(10f, 2f),
                new Vector2(-10f, -2f));
            _worldPromptText.resizeTextForBestFit = true;
            _worldPromptText.resizeTextMinSize = 11;
            _worldPromptText.resizeTextMaxSize = 14;

            _worldPromptObj.SetActive(false);
        }

        private static void UpdateWorldProximityPrompt(
            PropHuntPhase phase,
            MatchMode mode,
            Player local,
            PlayerRole localRole,
            bool showBlindfold)
        {
            if (_worldPromptObj == null || _worldPromptRect == null || _worldPromptText == null)
            {
                return;
            }

            bool isRound = phase == PropHuntPhase.PreHide || phase == PropHuntPhase.ActiveHunt;
            if (!isRound || showBlindfold || local == null || local.IsDead() || !PropHuntState.IsAlive(local))
            {
                SetActiveSafe(_worldPromptObj, false);
                return;
            }

            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                SetActiveSafe(_worldPromptObj, false);
                return;
            }

            int promptKind = 0;
            int promptArgA = 0;
            int promptArgB = 0;
            string promptKeyLabel = string.Empty;
            bool dockLowerCenter = false;
            Vector3 targetWorldPos = Vector3.zero;
            Color textColor = DefaultTopBarColor;

            Vector3 localPos = local.transform.position;

            // 1. Guess Who Rune Beacon within 3.0m (local Hider ONLY)
            if (mode == MatchMode.GuessWho &&
                localRole == PlayerRole.Hider &&
                phase == PropHuntPhase.ActiveHunt &&
                GuessWhoNpcController.TryGetLocalProximityTaskBeacon(out Vector3 beaconPos))
            {
                int total = PropHuntState.LocalGuessWhoTasksTotal > 0 ? PropHuntState.LocalGuessWhoTasksTotal : 3;
                int done = Mathf.Clamp(PropHuntState.LocalGuessWhoTasksCompleted, 0, total);
                promptKind = 1;
                promptArgA = done;
                promptArgB = total;
                promptKeyLabel = GetUseKeyLabel();
                targetWorldPos = beaconPos + Vector3.up * 1.95f;
                textColor = DefaultTopBarColor;
            }
            // 2. Guess Who closest Body-Swap villager within 5.0m (local Hider ONLY)
            // Dock cleanly above the lower ability bar so it NEVER overlaps Great Hall hearth flames in center frame.
            else if (mode == MatchMode.GuessWho &&
                     localRole == PlayerRole.Hider &&
                     PropHuntState.LocalGuessWhoSwapCooldownRemaining <= 0.05f &&
                     GuessWhoNpcController.TryGetLocalClosestSwapVillager(out Vector3 villagerPos, out _))
            {
                KeyCode swapKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
                promptKind = 2;
                promptArgA = (int)swapKey;
                promptKeyLabel = GetCachedKeyLabel(ref _cachedDisguiseKey, ref _cachedDisguiseKeyLabel, swapKey);
                targetWorldPos = villagerPos + Vector3.up * 2.15f;
                textColor = DefaultTopBarColor;
                dockLowerCenter = true;
            }
            // 3. Dvergr Ward Bell within 3.8m (local Seeker in ActiveHunt)
            else if (phase == PropHuntPhase.ActiveHunt &&
                     localRole == PlayerRole.Seeker &&
                     PropHuntConfig.EffectiveWardBellEnabled &&
                     SkyArenaManager.TryGetClientWardBellPosition(out Vector3 bellPos))
            {
                Vector3 delta = bellPos - localPos;
                delta.y *= 0.5f;
                if (delta.sqrMagnitude <= 3.8f * 3.8f)
                {
                    float cd = PropHuntState.LocalWardBellCooldownRemaining;
                    if (cd > 0.1f)
                    {
                        promptKind = 3;
                        promptArgA = Mathf.CeilToInt(cd);
                        textColor = StatusPillAmberColor;
                    }
                    else
                    {
                        promptKind = 4;
                        promptKeyLabel = GetUseKeyLabel();
                        textColor = DefaultTopBarColor;
                    }

                    targetWorldPos = bellPos + Vector3.up * 1.95f;
                }
            }

            // 4. Diegetic proximity labels for Bifrost Portals & Mead Fermenters (<= 4.5m)
            if (promptKind == 0 &&
                phase == PropHuntPhase.ActiveHunt &&
                PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled &&
                (localRole == PlayerRole.Hider || localRole == PlayerRole.Seeker))
            {
                const float gadgetDistSq = 4.5f * 4.5f;
                if (SkyArenaManager.TryGetClientPortalPositions(out bool hasA, out Vector3 portalA, out bool hasB, out Vector3 portalB))
                {
                    Vector3 nearPortal = Vector3.zero;
                    bool foundPortal = false;
                    if (hasA && (portalA - localPos).sqrMagnitude <= gadgetDistSq)
                    {
                        nearPortal = portalA;
                        foundPortal = true;
                    }
                    else if (hasB && (portalB - localPos).sqrMagnitude <= gadgetDistSq)
                    {
                        nearPortal = portalB;
                        foundPortal = true;
                    }

                    if (foundPortal)
                    {
                        float cd = PropHuntState.LocalPortalCooldownRemaining;
                        if (cd > 0.5f)
                        {
                            promptKind = 5;
                            promptArgA = Mathf.CeilToInt(cd);
                        }
                        else
                        {
                            promptKind = 6;
                        }

                        targetWorldPos = nearPortal + Vector3.up * 2.35f;
                        textColor = StatusPillCyanColor;
                    }
                }

                if (promptKind == 0)
                {
                    IReadOnlyList<Vector3> fermenters = SkyArenaManager.GetClientFermenterPositions();
                    for (int i = 0; i < fermenters.Count; i++)
                    {
                        if ((fermenters[i] - localPos).sqrMagnitude <= gadgetDistSq)
                        {
                            promptKind = 7;
                            targetWorldPos = fermenters[i] + Vector3.up * 1.90f;
                            textColor = StatusPillAmberColor;
                            break;
                        }
                    }
                }
            }

            if (promptKind == 0)
            {
                SetActiveSafe(_worldPromptObj, false);
                return;
            }

            if (dockLowerCenter)
            {
                // Anchor in canvas space cleanly above the bottom ability pill strip (top at Y=122)
                // so [G] Body-Swap Villager sits in the lower dock well clear of Great Hall hearth flames
                // at every resolution and CanvasScaler factor.
                Vector2 lowerDockAnchor = new Vector2(0.5f, 0f);
                if (_worldPromptRect.anchorMin != lowerDockAnchor || _worldPromptRect.anchorMax != lowerDockAnchor)
                {
                    _worldPromptRect.anchorMin = lowerDockAnchor;
                    _worldPromptRect.anchorMax = lowerDockAnchor;
                    _worldPromptRect.pivot = lowerDockAnchor;
                }

                Vector2 dockPos = new Vector2(0f, LowerDockPromptBottomOffsetY);
                if (_worldPromptRect.anchoredPosition != dockPos)
                {
                    _worldPromptRect.anchoredPosition = dockPos;
                }
            }
            else
            {
                Vector3 screenPt = cam.WorldToScreenPoint(targetWorldPos);
                if (screenPt.z <= 0.1f)
                {
                    SetActiveSafe(_worldPromptObj, false);
                    return;
                }

                if (_worldPromptRect.anchorMin != Vector2.zero || _worldPromptRect.anchorMax != Vector2.zero)
                {
                    _worldPromptRect.anchorMin = Vector2.zero;
                    _worldPromptRect.anchorMax = Vector2.zero;
                    _worldPromptRect.pivot = new Vector2(0.5f, 0.5f);
                }

                float marginX = 160f;
                float marginY = 42f;
                float clampedX = Mathf.Clamp(screenPt.x, marginX, Mathf.Max(marginX, Screen.width - marginX));
                float clampedY = Mathf.Clamp(screenPt.y, marginY, Mathf.Max(marginY, Screen.height - marginY));
                _worldPromptRect.position = new Vector3(clampedX, clampedY, 0f);
            }

            // Dirty-check discrete prompt state BEFORE calling WorldPromptSb.ToString() (zero GC on unchanged frames)
            if (promptKind != _lastWorldPromptKind ||
                promptArgA != _lastWorldPromptArgA ||
                promptArgB != _lastWorldPromptArgB ||
                !string.Equals(promptKeyLabel, _lastWorldPromptKeyLabel, StringComparison.Ordinal))
            {
                _lastWorldPromptKind = promptKind;
                _lastWorldPromptArgA = promptArgA;
                _lastWorldPromptArgB = promptArgB;
                _lastWorldPromptKeyLabel = promptKeyLabel;

                WorldPromptSb.Clear();
                switch (promptKind)
                {
                    case 1:
                        WorldPromptSb.Append('[');
                        WorldPromptSb.Append(promptKeyLabel);
                        WorldPromptSb.Append("] Touch Rune (Tasks ");
                        WorldPromptSb.Append(promptArgA);
                        WorldPromptSb.Append('/');
                        WorldPromptSb.Append(promptArgB);
                        WorldPromptSb.Append(')');
                        break;
                    case 2:
                        WorldPromptSb.Append('[');
                        WorldPromptSb.Append(promptKeyLabel);
                        WorldPromptSb.Append("] Body-Swap Villager");
                        break;
                    case 3:
                        WorldPromptSb.Append("Ward Bell Recharging (");
                        WorldPromptSb.Append(promptArgA);
                        WorldPromptSb.Append("s)");
                        break;
                    case 4:
                        WorldPromptSb.Append('[');
                        WorldPromptSb.Append(promptKeyLabel);
                        WorldPromptSb.Append("] Ring Ward Bell");
                        break;
                    case 5:
                        WorldPromptSb.Append("Bifrost Portal (CD ");
                        WorldPromptSb.Append(promptArgA);
                        WorldPromptSb.Append("s)");
                        break;
                    case 6:
                        WorldPromptSb.Append("Bifrost Portal — Step in to Warp");
                        break;
                    case 7:
                        WorldPromptSb.Append("Mead Fermenter — Step close for Boost");
                        break;
                }

                string promptStr = WorldPromptSb.ToString();
                if (!string.Equals(promptStr, _lastWorldPromptText, StringComparison.Ordinal))
                {
                    _lastWorldPromptText = promptStr;
                    _worldPromptText.text = promptStr;
                }
            }

            if (_worldPromptText.color != textColor)
            {
                _worldPromptText.color = textColor;
            }

            SetActiveSafe(_worldPromptObj, true);
        }

        private static void BuildRadarLegendStrip(Font font)
        {
            float defaultLeftX = RadarLegendDefaultRightOffsetX - RadarLegendDefaultWidthPx;
            _radarLegendObj = CreatePanel(
                "PropHuntRadarLegend",
                _rootObj.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(defaultLeftX, RadarLegendDefaultTopOffsetY - RadarLegendHeightPx),
                new Vector2(RadarLegendDefaultRightOffsetX, RadarLegendDefaultTopOffsetY),
                RadarLegendBgColor);
            AddHammeredGoldOutline(_radarLegendObj, RadarLegendBronzeBorderColor, new Vector2(1.2f, -1.2f));

            PropHuntRadarLegendIcon[] legendIcons =
            {
                PropHuntRadarLegendIcon.PlayerHider,
                PropHuntRadarLegendIcon.Seeker,
                PropHuntRadarLegendIcon.StormRing,
                PropHuntRadarLegendIcon.BifrostPortal,
                PropHuntRadarLegendIcon.MeadFermenter,
                PropHuntRadarLegendIcon.WardBell,
                PropHuntRadarLegendIcon.ReconMunin
            };

            string[] legendLabels =
            {
                "Ally",
                "Seeker",
                "Storm",
                "Portal",
                "Mead",
                "Bell",
                "Ping"
            };

            // Generously spaced 2-row (4+3) normalized cell spans with explicit inter-pair breathing gaps
            // so Ally / Seeker / Storm / Portal and Mead / Bell / Ping stay crisp and uncramped.
            float[] cellMinX = { 0.030f, 0.240f, 0.510f, 0.750f, 0.080f, 0.380f, 0.670f };
            float[] cellMaxX = { 0.215f, 0.485f, 0.725f, 0.975f, 0.340f, 0.630f, 0.930f };

            for (int i = 0; i < RadarLegendCount; i++)
            {
                int row = i < 4 ? 0 : 1;
                float minX = cellMinX[i];
                float maxX = cellMaxX[i];
                float rowMinY = row == 0 ? 0.51f : 0.05f;
                float rowMaxY = row == 0 ? 0.95f : 0.49f;
                float rowMidY = (rowMinY + rowMaxY) * 0.5f;

                var iconGo = new GameObject($"RadarLegendIcon_{i}", typeof(RectTransform), typeof(Image));
                iconGo.hideFlags = HideFlags.HideAndDontSave;
                iconGo.transform.SetParent(_radarLegendObj.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(minX, rowMidY);
                iconRt.anchorMax = new Vector2(minX, rowMidY);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(1f, 0f);
                iconRt.sizeDelta = new Vector2(11f, 11f);

                Image img = iconGo.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.sprite = PropHuntIconAtlas.GetRadarLegendSprite(legendIcons[i]);
                img.enabled = img.sprite != null;
                RadarLegendIcons[i] = img;

                Text lbl = CreateTextElement(
                    $"RadarLegendText_{i}",
                    _radarLegendObj.transform,
                    font,
                    10,
                    RadarLegendTextColor,
                    TextAnchor.MiddleLeft,
                    new Vector2(minX, rowMinY),
                    new Vector2(maxX, rowMaxY),
                    new Vector2(14f, 0f),
                    new Vector2(-1f, 0f));
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 9;
                lbl.resizeTextMaxSize = 10;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.text = legendLabels[i];
            }

            _radarLegendObj.SetActive(false);
        }

        private static void SyncRadarLegendBelowMinimap()
        {
            if (_radarLegendObj == null || _rootObj == null)
            {
                return;
            }

            float targetTopOffsetY = RadarLegendDefaultTopOffsetY;
            float targetRightOffsetX = RadarLegendDefaultRightOffsetX;
            float targetLeftOffsetX = RadarLegendDefaultRightOffsetX - RadarLegendDefaultWidthPx;

            RectTransform rootRt = _rootObj.GetComponent<RectTransform>();
            if (PropHuntTacticalRadar.TryComputeSmallMinimapHudBounds(
                rootRt,
                out float mapLeftFromRight,
                out float mapRightFromRight,
                out float distBelowTop))
            {
                targetTopOffsetY = Mathf.Min(RadarLegendDefaultTopOffsetY, -(distBelowTop + RadarLegendVerticalGapPx));
                float radarWidth = mapRightFromRight - mapLeftFromRight;
                float expandedWidth = Mathf.Clamp(
                    radarWidth + RadarLegendExtraWidthPx,
                    RadarLegendMinExpandedWidthPx,
                    RadarLegendMaxExpandedWidthPx);
                targetRightOffsetX = mapRightFromRight;
                targetLeftOffsetX = targetRightOffsetX - expandedWidth;
            }

            if (float.IsNaN(_lastRadarLegendTopOffsetY) ||
                Mathf.Abs(_lastRadarLegendTopOffsetY - targetTopOffsetY) > 0.5f ||
                float.IsNaN(_lastRadarLegendLeftOffsetX) ||
                Mathf.Abs(_lastRadarLegendLeftOffsetX - targetLeftOffsetX) > 0.5f ||
                float.IsNaN(_lastRadarLegendRightOffsetX) ||
                Mathf.Abs(_lastRadarLegendRightOffsetX - targetRightOffsetX) > 0.5f)
            {
                _lastRadarLegendTopOffsetY = targetTopOffsetY;
                _lastRadarLegendLeftOffsetX = targetLeftOffsetX;
                _lastRadarLegendRightOffsetX = targetRightOffsetX;

                RectTransform legendRt = _radarLegendObj.GetComponent<RectTransform>();
                if (legendRt != null)
                {
                    legendRt.offsetMax = new Vector2(targetRightOffsetX, targetTopOffsetY);
                    legendRt.offsetMin = new Vector2(targetLeftOffsetX, targetTopOffsetY - RadarLegendHeightPx);
                }
            }
        }

        private static void UpdateAbilityPillStrip(int hintKind, PropHuntPhase phase, MatchMode mode, Player local)
        {
            if (_abilityStripObj == null)
            {
                return;
            }

            if ((hintKind != 1 && hintKind != 2) || local == null)
            {
                SetActiveSafe(_abilityStripObj, false);
                return;
            }

            int slot = 0;

            if (hintKind == 1)
            {
                bool isPetrified = PropHuntState.IsPlayerPetrified(local);
                if (isPetrified)
                {
                    SetActiveSafe(_abilityStripObj, false);
                    return;
                }

                // [G] Morph (or Body-Swap in GuessWho / Auto Morph in PropRoulette)
                KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
                string disguiseKeyStr = GetCachedKeyLabel(ref _cachedDisguiseKey, ref _cachedDisguiseKeyLabel, disguiseKey);
                if (mode == MatchMode.GuessWho)
                {
                    int gwCdSec = PropHuntState.LocalGuessWhoSwapCooldownRemaining > 0.05f
                        ? Mathf.CeilToInt(PropHuntState.LocalGuessWhoSwapCooldownRemaining)
                        : 0;
                    bool hasSwapTarget = GuessWhoNpcController.TryGetLocalClosestSwapVillager(out _, out _);
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityDisguise,
                        disguiseKeyStr,
                        "Swap",
                        gwCdSec > 0 ? FormatSecondsShort(gwCdSec) : (hasSwapTarget ? "Ready" : "Find NPC"),
                        gwCdSec > 0 ? 1 : (hasSwapTarget ? 2 : 0));

                    // [E] Rune Task pill in Guess Who (replaces disabled [F] Lock & [X] Decoy)
                    int gwTotal = PropHuntState.LocalGuessWhoTasksTotal > 0 ? PropHuntState.LocalGuessWhoTasksTotal : 3;
                    int gwDone = Mathf.Clamp(PropHuntState.LocalGuessWhoTasksCompleted, 0, gwTotal);
                    bool nearBeacon = GuessWhoNpcController.TryGetLocalProximityTaskBeacon(out _);
                    AbilityPillSb.Clear();
                    AbilityPillSb.Append(gwDone);
                    AbilityPillSb.Append('/');
                    AbilityPillSb.Append(gwTotal);
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityEchoRecon,
                        GetUseKeyLabel(),
                        "Rune",
                        nearBeacon ? "TOUCH!" : AbilityPillSb.ToString(),
                        nearBeacon ? 2 : 0);
                }
                else if (mode == MatchMode.PropRoulette && phase == PropHuntPhase.ActiveHunt)
                {
                    int morphSec = Mathf.Max(0, Mathf.CeilToInt(PropHuntState.PropRouletteNextMorphSec));
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityDisguise,
                        "Auto",
                        "Morph",
                        FormatSecondsShort(morphSec),
                        1);
                }
                else
                {
                    int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
                    bool hasLimit = phase == PropHuntPhase.ActiveHunt && maxSwaps >= 0;
                    int rem = hasLimit ? Math.Max(0, maxSwaps - PropHuntState.LocalDisguiseSwapsUsed) : -1;
                    bool exhausted = hasLimit && rem <= 0;
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityDisguise,
                        disguiseKeyStr,
                        "Morph",
                        hasLimit ? FormatChargesShort(rem) : "Ready",
                        exhausted ? 1 : 0);
                }

                // [F] Lock & [Q]/[E] Turn (normal prop modes only — omitted in Guess Who!)
                if (mode != MatchMode.GuessWho)
                {
                    KeyCode lockKey = PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F;
                    string lockKeyStr = GetCachedKeyLabel(ref _cachedLockKey, ref _cachedLockKeyLabel, lockKey);
                    bool isLocked = PropHuntState.IsPositionLocked(local);
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityFreezeLock,
                        lockKeyStr,
                        "Lock",
                        isLocked ? "LOCKED" : "Free",
                        isLocked ? 2 : 0);

                    if (PropHuntState.IsDisguised(local) && slot < MaxAbilityPillSlots)
                    {
                        KeyCode rotL = PropHuntConfig.RotateLeftKey != null ? PropHuntConfig.RotateLeftKey.Value : KeyCode.Q;
                        KeyCode rotR = PropHuntConfig.RotateRightKey != null ? PropHuntConfig.RotateRightKey.Value : KeyCode.E;
                        string rotLStr = GetCachedKeyLabel(ref _cachedRotLeftKey, ref _cachedRotLeftKeyLabel, rotL);
                        string rotRStr = GetCachedKeyLabel(ref _cachedRotRightKey, ref _cachedRotRightKeyLabel, rotR);
                        SetAbilityPill(
                            slot++,
                            PropHuntIconAtlas.KeyAbilityDisguise,
                            rotLStr + "/" + rotRStr,
                            "Turn",
                            "Rotate",
                            0);
                    }
                }

                // [T] Taunt (or Emote in GuessWho)
                KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
                string tauntKeyStr = GetCachedKeyLabel(ref _cachedTauntKey, ref _cachedTauntKeyLabel, tauntKey);
                float tauntCd = TauntAudioManager.CooldownRemaining;
                int tauntSec = tauntCd > 0.05f ? Mathf.CeilToInt(tauntCd) : 0;
                SetAbilityPill(
                    slot++,
                    PropHuntIconAtlas.KeyAbilityTaunt,
                    tauntKeyStr,
                    mode == MatchMode.GuessWho ? "Emote" : "Taunt",
                    tauntSec > 0 ? FormatSecondsShort(tauntSec) : "Ready",
                    tauntSec > 0 ? 1 : 0);

                // [X] Decoy & [Alt+X] Mirage Swap (omitted in Guess Who where decoys are disabled!)
                if (mode != MatchMode.GuessWho)
                {
                    KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
                    string decoyKeyStr = GetCachedKeyLabel(ref _cachedDecoyKey, ref _cachedDecoyKeyLabel, decoyKey);
                    int decoyCharges = Math.Max(0, PropHuntState.LocalDecoyCharges);
                    bool decoyReady = phase == PropHuntPhase.ActiveHunt && decoyCharges > 0;
                    if (slot < MaxAbilityPillSlots)
                    {
                        SetAbilityPill(
                            slot++,
                            PropHuntIconAtlas.KeyAbilityDecoyClone,
                            decoyKeyStr,
                            "Decoy",
                            FormatChargesShort(decoyCharges),
                            decoyReady ? 0 : 1);
                    }

                    // [Alt+X] Mirage Swap (shown when enabled & active decoy exists)
                    if (phase == PropHuntPhase.ActiveHunt &&
                        PropHuntConfig.EffectiveMirageDecoySwapEnabled &&
                        _localDecoyCloneActive &&
                        slot < MaxAbilityPillSlots)
                    {
                        int mirageSec = PropHuntState.LocalMirageSwapCooldownRemaining > 0.05f
                            ? Mathf.CeilToInt(PropHuntState.LocalMirageSwapCooldownRemaining)
                            : 0;
                        SetAbilityPill(
                            slot++,
                            PropHuntIconAtlas.KeyAbilityMirageSwap,
                            "Alt+" + decoyKeyStr,
                            "Mirage",
                            mirageSec > 0 ? FormatSecondsShort(mirageSec) : "Ready",
                            mirageSec > 0 ? 1 : 2);
                    }
                }

                // [C] Smoke
                KeyCode smokeKey = PropHuntConfig.SmokePuffKey != null ? PropHuntConfig.SmokePuffKey.Value : KeyCode.C;
                string smokeKeyStr = GetCachedKeyLabel(ref _cachedSmokeKey, ref _cachedSmokeKeyLabel, smokeKey);
                int smokeCharges = Math.Max(0, PropHuntState.LocalSmokeCharges);
                bool smokeReady = phase == PropHuntPhase.ActiveHunt && smokeCharges > 0;
                if (slot < MaxAbilityPillSlots)
                {
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilitySmokePuff,
                        smokeKeyStr,
                        "Smoke",
                        FormatChargesShort(smokeCharges),
                        smokeReady ? 0 : 1);
                }

                // [K] Ankle-Biter Tackle (Small prop in ActiveHunt when enabled)
                int localDisguiseHash = PropHuntState.GetDisguiseHash(local);
                bool isSmallProp = localDisguiseHash != 0 &&
                                   PropWhitelist.TryGetEntry(localDisguiseHash, out PropWhitelistEntry localPropEntry) &&
                                   localPropEntry.Tier == PropSizeTier.Small;
                if (phase == PropHuntPhase.ActiveHunt &&
                    isSmallProp &&
                    HiderAbilityController.IsAnkleBiterActiveNow() &&
                    slot < MaxAbilityPillSlots)
                {
                    KeyCode tackleKey = PropHuntConfig.TackleKey != null ? PropHuntConfig.TackleKey.Value : KeyCode.K;
                    string tackleKeyStr = GetCachedKeyLabel(ref _cachedTackleKey, ref _cachedTackleKeyLabel, tackleKey);
                    float ankleCd = HiderAbilityController.GetAnkleBiterCooldownRemaining();
                    int ankleSec = ankleCd > 0.05f ? Mathf.CeilToInt(ankleCd) : 0;
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityAnkleBiter,
                        tackleKeyStr,
                        "Tackle",
                        ankleSec > 0 ? FormatSecondsShort(ankleSec) : "Ready",
                        ankleSec > 0 ? 1 : 0);
                }

                // [U] Forsaken Surge
                if (phase == PropHuntPhase.ActiveHunt &&
                    PropHuntConfig.EffectiveForsakenSurgesEnabled &&
                    slot < MaxAbilityPillSlots)
                {
                    AppendForsakenAbilityPill(ref slot);
                }
            }
            else if (hintKind == 2)
            {
                // Seeker active melee kit
                SeekerLoadoutClass loadout = PropHuntState.LocalSeekerLoadout;
                SetAbilityPill(
                    slot++,
                    PropHuntIconAtlas.GetKitKey(loadout),
                    "1",
                    "Melee",
                    "Ready",
                    0);

                // Seeker tactical utility
                SeekerUtilityType utility = PropHuntState.LocalSeekerUtility;
                float utilRem = PropHuntState.LocalUtilityCooldownUntil - Time.unscaledTime;
                int utilSec = utilRem > 0.05f ? Mathf.CeilToInt(utilRem) : 0;
                SetAbilityPill(
                    slot++,
                    PropHuntIconAtlas.GetUtilityKey(utility),
                    "2",
                    "Utility",
                    utilSec > 0 ? FormatSecondsShort(utilSec) : "Ready",
                    utilSec > 0 ? 1 : 0);

                // [R] Echo Recon
                if (PropHuntConfig.EffectiveSeekerEchoCooldownSeconds > 0f && slot < MaxAbilityPillSlots)
                {
                    KeyCode reconKey = PropHuntConfig.ReconKey != null ? PropHuntConfig.ReconKey.Value : KeyCode.R;
                    string reconKeyStr = GetCachedKeyLabel(ref _cachedReconKey, ref _cachedReconKeyLabel, reconKey);
                    float echoRem = ForcedPvpPatches.GetSeekerEchoCooldownRemaining();
                    int echoSec = echoRem > 0.05f ? Mathf.CeilToInt(echoRem) : 0;
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityEchoRecon,
                        reconKeyStr,
                        "Echo",
                        echoSec > 0 ? FormatSecondsShort(echoSec) : "Ready",
                        echoSec > 0 ? 1 : 0);
                }

                // [U] Forsaken Surge
                if (PropHuntConfig.EffectiveForsakenSurgesEnabled && slot < MaxAbilityPillSlots)
                {
                    AppendForsakenAbilityPill(ref slot);
                }
            }

            if (slot > 0 && _abilityStripRect != null && _lastAbilityStripSlotCount != slot)
            {
                _lastAbilityStripSlotCount = slot;
                float totalWidth = slot * AbilityPillWidth + Math.Max(0, slot - 1) * AbilityPillSpacing;
                _abilityStripRect.sizeDelta = new Vector2(totalWidth, AbilityPillHeight);
            }

            SetActiveSafe(_abilityStripObj, slot > 0);
            for (int i = slot; i < MaxAbilityPillSlots; i++)
            {
                SetActiveSafe(AbilityPills[i].Root, false);
            }
        }

        private static void AppendForsakenAbilityPill(ref int slot)
        {
            KeyCode forsakenKey = PropHuntConfig.ForsakenSurgeKey != null ? PropHuntConfig.ForsakenSurgeKey.Value : KeyCode.U;
            string keyStr = GetCachedKeyLabel(ref _cachedForsakenKey, ref _cachedForsakenKeyLabel, forsakenKey);
            if (PropHuntState.LocalForsakenActiveRemaining > 0.05f)
            {
                int sec = Mathf.CeilToInt(PropHuntState.LocalForsakenActiveRemaining);
                SetAbilityPill(slot++, PropHuntIconAtlas.KeyAbilityForsakenSurge, keyStr, "Surge", FormatSecondsShort(sec), 2);
            }
            else if (PropHuntState.LocalForsakenCharge >= PropHuntState.ForsakenReadyThreshold)
            {
                SetAbilityPill(slot++, PropHuntIconAtlas.KeyAbilityForsakenSurge, keyStr, "Surge", "READY", 2);
            }
            else
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(PropHuntState.LocalForsakenCharge), 0, 99);
                SetAbilityPill(slot++, PropHuntIconAtlas.KeyAbilityForsakenSurge, keyStr, "Surge", FormatPercentShort(pct), 1);
            }
        }

        private static void SetAbilityPill(int index, string iconKey, string keyLabel, string actionLabel, string statusLabel, int stateCode)
        {
            if (index < 0 || index >= MaxAbilityPillSlots)
            {
                return;
            }

            ref AbilityPillSlot pill = ref AbilityPills[index];
            if (pill.Root == null)
            {
                return;
            }

            SetActiveSafe(pill.Root, true);

            if (!string.Equals(pill.LastIconKey, iconKey, StringComparison.Ordinal))
            {
                pill.LastIconKey = iconKey;
                if (pill.Icon != null)
                {
                    Sprite sp = PropHuntIconAtlas.GetSprite(iconKey);
                    pill.Icon.sprite = sp;
                    pill.Icon.enabled = sp != null;
                }
            }

            if (pill.LastStateCode != stateCode)
            {
                pill.LastStateCode = stateCode;
                if (pill.Icon != null)
                {
                    pill.Icon.color = stateCode == 2
                        ? AbilityActiveIconColor
                        : (stateCode == 1 ? AbilityCooldownIconColor : AbilityReadyIconColor);
                }

                if (pill.Background != null)
                {
                    pill.Background.color = stateCode == 2
                        ? AbilityPillBgActive
                        : (stateCode == 1 ? AbilityPillBgCooldown : AbilityPillBgNormal);
                }

                if (pill.BorderOutline != null)
                {
                    pill.BorderOutline.effectColor = stateCode == 2
                        ? HammeredGoldActiveBorderColor
                        : (stateCode == 1 ? HammeredGoldCooldownBorderColor : HammeredGoldBorderColor);
                }

                if (pill.KeyText != null)
                {
                    pill.KeyText.color = stateCode == 1 ? AbilityCooldownKeyColor : DefaultTopBarColor;
                }

                if (pill.StatusText != null)
                {
                    pill.StatusText.color = stateCode == 2
                        ? DefaultTopBarColor
                        : (stateCode == 1 ? AbilityCooldownTextColor : WarmParchmentColor);
                }
            }

            if (!string.Equals(pill.LastKeyLabel, keyLabel, StringComparison.Ordinal) ||
                !string.Equals(pill.LastActionLabel, actionLabel, StringComparison.Ordinal))
            {
                pill.LastKeyLabel = keyLabel;
                pill.LastActionLabel = actionLabel;
                if (pill.KeyText != null)
                {
                    AbilityPillSb.Clear();
                    AbilityPillSb.Append('[');
                    AbilityPillSb.Append(keyLabel ?? string.Empty);
                    AbilityPillSb.Append(']');
                    if (!string.IsNullOrEmpty(actionLabel))
                    {
                        AbilityPillSb.Append(' ');
                        AbilityPillSb.Append(actionLabel);
                    }

                    pill.KeyText.text = AbilityPillSb.ToString();
                }
            }

            if (!string.Equals(pill.LastStatusLabel, statusLabel, StringComparison.Ordinal))
            {
                pill.LastStatusLabel = statusLabel;
                if (pill.StatusText != null)
                {
                    pill.StatusText.text = statusLabel ?? string.Empty;
                }
            }
        }

        private static string FormatSecondsShort(int seconds)
        {
            AbilityPillSb.Clear();
            AbilityPillSb.Append(Math.Max(0, seconds));
            AbilityPillSb.Append('s');
            return AbilityPillSb.ToString();
        }

        private static string FormatChargesShort(int charges)
        {
            AbilityPillSb.Clear();
            AbilityPillSb.Append('x');
            AbilityPillSb.Append(Math.Max(0, charges));
            return AbilityPillSb.ToString();
        }

        private static string FormatPercentShort(int pct)
        {
            AbilityPillSb.Clear();
            AbilityPillSb.Append(Math.Max(0, pct));
            AbilityPillSb.Append('%');
            return AbilityPillSb.ToString();
        }

        private static GameObject CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color backgroundColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.GetComponent<Image>();
            img.color = backgroundColor;
            img.raycastTarget = false;
            return go;
        }

        private static Outline AddHammeredGoldOutline(GameObject go, Color color, Vector2 distance)
        {
            if (go == null)
            {
                return null;
            }

            Outline outline = go.GetComponent<Outline>();
            if (outline == null)
            {
                outline = go.AddComponent<Outline>();
            }

            outline.effectColor = color;
            outline.effectDistance = distance;
            return outline;
        }

        private static Text CreateTextElement(
            string name,
            Transform parent,
            Font font,
            int fontSize,
            Color color,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Text text = go.GetComponent<Text>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.supportRichText = false;
            text.raycastTarget = false;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            return text;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }

        private static void AppendFormattedTime(StringBuilder sb, int totalSeconds)
        {
            int total = Math.Max(0, totalSeconds);
            int mins = total / 60;
            int secs = total % 60;
            if (mins < 10)
            {
                sb.Append('0');
            }

            sb.Append(mins);
            sb.Append(':');
            if (secs < 10)
            {
                sb.Append('0');
            }

            sb.Append(secs);
        }

        private static string FormatArenaDisplayName(string rawArenaName)
        {
            if (string.IsNullOrWhiteSpace(rawArenaName))
            {
                return string.Empty;
            }

            if (string.Equals(_lastFormattedArenaRaw, rawArenaName, StringComparison.Ordinal) &&
                _lastFormattedArenaDisplay != null)
            {
                return _lastFormattedArenaDisplay;
            }

            string trimmed = rawArenaName.Trim();
            var sb = new StringBuilder(trimmed.Length + 6);
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (ch == '_' || ch == '-')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }

                    continue;
                }

                if (ch == ' ')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }

                    continue;
                }

                if (i > 0 && char.IsUpper(ch))
                {
                    char prev = trimmed[i - 1];
                    bool prevIsLowerOrDigit = char.IsLower(prev) || char.IsDigit(prev);
                    bool acronymBoundary = char.IsUpper(prev) && i + 1 < trimmed.Length && char.IsLower(trimmed[i + 1]);
                    if ((prevIsLowerOrDigit || acronymBoundary) && sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    {
                        sb.Append(' ');
                    }
                }

                sb.Append(char.ToUpperInvariant(ch));
            }

            _lastFormattedArenaRaw = rawArenaName;
            _lastFormattedArenaDisplay = sb.ToString();
            return _lastFormattedArenaDisplay;
        }

        internal static string FormatKeyCode(KeyCode key)
        {
            return PropHuntConfig.FormatKeyCode(key);
        }

        private static string GetCachedKeyLabel(ref KeyCode cachedKey, ref string cachedLabel, KeyCode current)
        {
            if (cachedLabel == null || cachedKey != current)
            {
                cachedKey = current;
                cachedLabel = FormatKeyCode(current);
            }

            return cachedLabel;
        }

        private static string GetPhaseLabel(PropHuntPhase phase)
        {
            switch (phase)
            {
                case PropHuntPhase.PreHide:
                    return "PRE-HIDE";
                case PropHuntPhase.ActiveHunt:
                    return "ACTIVE HUNT";
                case PropHuntPhase.RoundEnd:
                    return "ROUND END";
                case PropHuntPhase.Reset:
                    return "RESETTING";
                default:
                    return "LOBBY";
            }
        }

        private static string BuildScoreboardString(int roundNum)
        {
            ScoreboardSb.Clear();
            ScoreboardSb.Append("VALHEIM PROP HUNT  —  ROUND ");
            ScoreboardSb.Append(roundNum);
            ScoreboardSb.AppendLine();
            ScoreboardSb.AppendLine("----------------------------------------------------------------");
            ScoreboardSb.AppendLine("Player                 Role        Wins  Elims    Pts  Status");
            ScoreboardSb.AppendLine("----------------------------------------------------------------");

            for (int i = 0; i < ScoreboardEntries.Count; i++)
            {
                ScoreboardEntry e = ScoreboardEntries[i];
                AppendPaddedLeft(ScoreboardSb, e.PlayerName ?? "Viking", 22);
                ScoreboardSb.Append(' ');
                AppendPaddedLeft(ScoreboardSb, PropHuntState.RoleToString(e.Role), 11);
                ScoreboardSb.Append(' ');
                AppendPaddedIntRight(ScoreboardSb, e.Wins, 4);
                ScoreboardSb.Append("  ");
                AppendPaddedIntRight(ScoreboardSb, e.Eliminations, 5);
                ScoreboardSb.Append("  ");
                AppendPaddedIntRight(ScoreboardSb, e.SurvivalScore, 5);
                ScoreboardSb.Append("  ");
                ScoreboardSb.Append(e.Alive ? "Alive" : "Out");
                ScoreboardSb.AppendLine();
            }

            return ScoreboardSb.ToString();
        }

        private static void AppendPaddedLeft(StringBuilder sb, string value, int width)
        {
            string text = value ?? string.Empty;
            int copyLen = text.Length < width ? text.Length : width;
            if (copyLen > 0)
            {
                sb.Append(text, 0, copyLen);
            }

            int pad = width - copyLen;
            if (pad > 0)
            {
                sb.Append(' ', pad);
            }
        }

        private static void AppendPaddedIntRight(StringBuilder sb, int value, int width)
        {
            int digits = CountIntDigits(value);
            int pad = width - digits;
            if (pad > 0)
            {
                sb.Append(' ', pad);
            }

            sb.Append(value);
        }

        private static int CountIntDigits(int value)
        {
            if (value == 0)
            {
                return 1;
            }

            int digits = value < 0 ? 1 : 0;
            uint mag = value < 0 ? (uint)(-(long)value) : (uint)value;
            while (mag > 0u)
            {
                mag /= 10u;
                digits++;
            }

            return digits;
        }

        private static bool ShouldSuppressVanillaKeyHints()
        {
            return PropHuntState.IsInMatch &&
                   (PropHuntState.IsLocalParticipant || PropHuntState.IsLocalSpectatingLateJoin) &&
                   !Menu.IsVisible();
        }

        [HarmonyPatch(typeof(KeyHints), "UpdateHints")]
        private static class KeyHintsUpdateHintsPatch
        {
            private static bool Prefix(KeyHints __instance)
            {
                if (!ShouldSuppressVanillaKeyHints())
                {
                    return true;
                }

                if (__instance != null)
                {
                    __instance.DisableAll();
                }

                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), new[] { typeof(Container), typeof(int) })]
        private static class InventoryGuiShowPatch
        {
            private static bool Prefix(Container container)
            {
                if (PropHuntState.IsLocalParticipant &&
                    container == null &&
                    !IsTextInputBlocking() &&
                    (PropHuntConfig.ScoreboardKey?.Value ?? KeyCode.F3) == KeyCode.Tab &&
                    Input.GetKey(KeyCode.Tab))
                {
                    return false;
                }

                return true;
            }
        }
    }
}
