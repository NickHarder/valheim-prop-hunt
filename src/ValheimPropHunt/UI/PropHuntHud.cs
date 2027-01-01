using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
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
        private static readonly Color RadarLegendTextColor = new Color(0.949f, 0.894f, 0.776f, 0.94f);
        private static readonly Color RoleCueHiderColor = new Color(0.62f, 0.96f, 0.72f, 1f);
        private static readonly Color RoleCueSeekerColor = new Color(1.0f, 0.76f, 0.42f, 1f);

        private const int MaxAbilityPillSlots = 8;
        private const int RadarLegendCount = 7;
        private const float RoleCueDisplayDurationSec = 9.0f;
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
        private static GameObject _abilityStripObj;
        private static RectTransform _abilityStripRect;
        private static int _lastAbilityStripSlotCount = -1;
        private static readonly AbilityPillSlot[] AbilityPills = new AbilityPillSlot[MaxAbilityPillSlots];
        private static GameObject _radarLegendObj;
        private static readonly Image[] RadarLegendIcons = new Image[RadarLegendCount];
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
                SetActiveSafe(_blindfoldObj, false);
                SetActiveSafe(_topBarObj, false);
                SetActiveSafe(_statusPillObj, false);
                SetActiveSafe(_roleCueBannerObj, false);
                SetActiveSafe(_abilityStripObj, false);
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
                    BlindfoldSb.Append(PropCatalog.FormatRoleObjectiveCue(mode, isSeeker: true));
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
                _topBarModeBadgeImage.enabled = modeSprite != null;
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

                        TopBarSb.Append(arenaName.ToUpperInvariant());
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

                    TopBarSb.Append("\n<size=14><color=#EFE2C4>");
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
                                ControlsHintSb.Append("] Body-Swap  [E] Rune Task");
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

            // 3b. Visual uGUI Ability Pill Strip & Tactical Radar Legend Strip
            UpdateAbilityPillStrip(hintKind, phase, mode, local);
            bool showRadarLegend = PropHuntState.IsRoundActive &&
                                   PropHuntConfig.EffectiveTacticalRadarEnabled &&
                                   PropHuntTacticalRadar.IsRadarActive;
            SetActiveSafe(_radarLegendObj, showRadarLegend);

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

            if (_lastPillWisp == showWisp &&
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
                _roleCueBannerText.text = PropCatalog.FormatRoleObjectiveCue(mode, isSeeker);
                _roleCueBannerText.color = isSeeker ? RoleCueSeekerColor : RoleCueHiderColor;
            }

            bool beehiveActive = _beehiveVignetteObj != null && _beehiveVignetteObj.activeSelf;
            bool visible = !showBlindfold && !beehiveActive && Time.unscaledTime < _roleCueVisibleUntil;
            SetActiveSafe(_roleCueBannerObj, visible);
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

        private static void HideAllPanels()
        {
            SetActiveSafe(_blindfoldObj, false);
            SetActiveSafe(_topBarObj, false);
            SetActiveSafe(_statusPillObj, false);
            SetActiveSafe(_roleCueBannerObj, false);
            SetActiveSafe(_abilityStripObj, false);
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

            // Top-center match bar (UI Skin B: fully transparent diegetic header with crisp gold outlined typography)
            _topBarObj = CreatePanel(
                "PropHuntTopBar",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-420f, -66f),
                new Vector2(420f, -10f),
                new Color(0f, 0f, 0f, 0f));

            var modeBadgeGo = new GameObject("TopBarModeBadgeIcon", typeof(RectTransform), typeof(Image));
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
            _topBarModeBadgeImage.enabled = _topBarModeBadgeImage.sprite != null;

            _topBarText = CreateTextElement(
                "TopBarText",
                _topBarObj.transform,
                font,
                22,
                DefaultTopBarColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(42f, 0f),
                new Vector2(-42f, 0f));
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

            // Compact top-center twist status pill (Forsaken Surge / Mead Buff / Wisplight Shroud)
            _statusPillObj = CreatePanel(
                "PropHuntStatusPill",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-440f, -98f),
                new Vector2(440f, -70f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_statusPillObj, new Color(0.784f, 0.608f, 0.235f, 0.72f), new Vector2(1.2f, -1.2f));
            _statusPillText = CreateTextElement(
                "StatusPillText",
                _statusPillObj.transform,
                font,
                15,
                StatusPillCyanColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(10f, 2f),
                new Vector2(-10f, -2f));
            _statusPillText.resizeTextForBestFit = true;
            _statusPillText.resizeTextMinSize = 11;
            _statusPillText.resizeTextMaxSize = 15;

            // Concise top-center round-start newcomer role & objective cue banner (non-overlapping below status pill)
            _roleCueBannerObj = CreatePanel(
                "PropHuntRoleObjectiveCueBanner",
                _rootObj.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(-460f, -132f),
                new Vector2(460f, -102f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_roleCueBannerObj, new Color(0.784f, 0.608f, 0.235f, 0.76f), new Vector2(1.2f, -1.2f));
            _roleCueBannerText = CreateTextElement(
                "RoleObjectiveCueText",
                _roleCueBannerObj.transform,
                font,
                15,
                RoleCueHiderColor,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(12f, 2f),
                new Vector2(-12f, -2f));
            _roleCueBannerText.resizeTextForBestFit = true;
            _roleCueBannerText.resizeTextMinSize = 11;
            _roleCueBannerText.resizeTextMaxSize = 15;

            // Amber buzzing screen-edge vignette overlay for Beehive Booby-Decoy distraction
            _beehiveVignetteObj = new GameObject("PropHuntBeehiveVignette", typeof(RectTransform));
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

            // Visual uGUI Ability Pill Strip anchored cleanly at bottom-center
            BuildAbilityPillStrip(font);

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
            _abilityStripObj = null;
            _abilityStripRect = null;
            _lastAbilityStripSlotCount = -1;
            for (int i = 0; i < MaxAbilityPillSlots; i++)
            {
                AbilityPills[i] = default;
            }
            _radarLegendObj = null;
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

        private static void BuildRadarLegendStrip(Font font)
        {
            _radarLegendObj = CreatePanel(
                "PropHuntRadarLegend",
                _rootObj.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-248f, -264f),
                new Vector2(-12f, -218f),
                WeatheredDarkOakBgColor);
            AddHammeredGoldOutline(_radarLegendObj, new Color(0.784f, 0.608f, 0.235f, 0.72f), new Vector2(1.2f, -1.2f));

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

            for (int i = 0; i < RadarLegendCount; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = i < 4 ? i : (i - 4);
                float cellW = row == 0 ? 57f : 74f;
                float x = 5f + col * cellW;
                float y = row == 0 ? -12f : -33f;

                var iconGo = new GameObject($"RadarLegendIcon_{i}", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(_radarLegendObj.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 1f);
                iconRt.anchorMax = new Vector2(0f, 1f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(x, y);
                iconRt.sizeDelta = new Vector2(16f, 16f);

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
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(x + 18f, y - 9f),
                    new Vector2(x + cellW - 2f, y + 9f));
                lbl.text = legendLabels[i];
            }

            _radarLegendObj.SetActive(false);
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
                    SetAbilityPill(
                        slot++,
                        PropHuntIconAtlas.KeyAbilityDisguise,
                        disguiseKeyStr,
                        "Swap",
                        gwCdSec > 0 ? FormatSecondsShort(gwCdSec) : "Ready",
                        gwCdSec > 0 ? 1 : 0);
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

                // [F] Lock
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

                // [T] Taunt
                KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
                string tauntKeyStr = GetCachedKeyLabel(ref _cachedTauntKey, ref _cachedTauntKeyLabel, tauntKey);
                float tauntCd = TauntAudioManager.CooldownRemaining;
                int tauntSec = tauntCd > 0.05f ? Mathf.CeilToInt(tauntCd) : 0;
                SetAbilityPill(
                    slot++,
                    PropHuntIconAtlas.KeyAbilityTaunt,
                    tauntKeyStr,
                    "Taunt",
                    tauntSec > 0 ? FormatSecondsShort(tauntSec) : "Ready",
                    tauntSec > 0 ? 1 : 0);

                // [X] Decoy
                KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
                string decoyKeyStr = GetCachedKeyLabel(ref _cachedDecoyKey, ref _cachedDecoyKeyLabel, decoyKey);
                int decoyCharges = Math.Max(0, PropHuntState.LocalDecoyCharges);
                bool decoyReady = phase == PropHuntPhase.ActiveHunt && decoyCharges > 0;
                SetAbilityPill(
                    slot++,
                    PropHuntIconAtlas.KeyAbilityDecoyClone,
                    decoyKeyStr,
                    "Decoy",
                    FormatChargesShort(decoyCharges),
                    decoyReady ? 0 : 1);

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

        private static string GetCachedKeyLabel(ref KeyCode cachedKey, ref string cachedLabel, KeyCode current)
        {
            if (cachedLabel == null || cachedKey != current)
            {
                cachedKey = current;
                cachedLabel = current.ToString();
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
