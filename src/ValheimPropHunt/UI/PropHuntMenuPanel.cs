using System;
using System.Collections.Generic;
using System.Text;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimPropHunt.Arena;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;

namespace ValheimPropHunt.UI
{
    public static class PropHuntMenuPanel
    {
        private const int MaxVoteSlots = 4;
        private const int KitCount = 4;

        private static readonly SeekerLoadoutClass[] AllLoadoutClasses =
        {
            SeekerLoadoutClass.ScoutBlade,
            SeekerLoadoutClass.WardenSword,
            SeekerLoadoutClass.BreakerMace,
            SeekerLoadoutClass.SweeperPolearm
        };

        private static readonly MatchMode[] CompetitiveModeCycle =
        {
            MatchMode.Standard,
            MatchMode.Infected,
            MatchMode.PropRoulette,
            MatchMode.Doppelganger,
            MatchMode.TagSwap,
            MatchMode.FreezeTag,
            MatchMode.HunterRevenge,
            MatchMode.StormRoyale,
            MatchMode.WispHunt
        };

        private static readonly RulePreset[] RulePresetCycle =
        {
            RulePreset.Classic,
            RulePreset.PartyChaos,
            RulePreset.Hardcore,
            RulePreset.NightHunt,
            RulePreset.TinyTerror
        };

        private static readonly ArenaWeatherPreset[] WeatherCycle =
        {
            ArenaWeatherPreset.ClearNoon,
            ArenaWeatherPreset.GoldenSunset,
            ArenaWeatherPreset.MidnightTorchlight,
            ArenaWeatherPreset.MistyFog,
            ArenaWeatherPreset.Thunderstorm,
            ArenaWeatherPreset.Blizzard
        };

        private static readonly PropTierFilter[] TierFilterCycle =
        {
            PropTierFilter.All,
            PropTierFilter.SmallOnly,
            PropTierFilter.MediumOnly,
            PropTierFilter.LargeOnly,
            PropTierFilter.SmallAndMedium,
            PropTierFilter.MediumAndLarge
        };

        private static readonly int[] DisguiseSwapPresets = { -1, 0, 1, 2, 3, 5 };
        private static readonly int[] SeekerCountPresets = { 0, 1, 2, 3, 4 };
        private static readonly int[] BotSeekerCountPresets = { 0, 1, 2, 3, 4 };
        private static readonly int[] BotHiderCountPresets = { 0, 1, 2, 3, 4, 5, 6 };
        private static readonly int[] HuntTimerPresets = { 120, 180, 240, 300, 360 };
        private static readonly int[] AutoTauntPresets = { 0, 30, 45, 60, 90 };
        private static readonly int[] WhiffPenaltyPresets = { 0, 3, 5, 8, 10 };
        private static readonly int[] RouletteSecPresets = { 15, 20, 30, 45, 60 };
        private static readonly int[] MimicCountPresets = { 6, 10, 15, 20, 25, 30 };
        private static readonly int[] ChargeCountPresets = { 0, 1, 2, 3, 4, 5 };
        private static readonly int[] EchoCooldownPresets = { 0, 15, 20, 25, 30, 45, 60 };

        private static readonly Color HeaderGoldColor = new Color(1.0f, 0.85f, 0.45f, 1f);
        private static readonly Color SectionGoldColor = new Color(0.98f, 0.82f, 0.42f, 1f);
        private static readonly Color SubtitleColor = new Color(0.88f, 0.86f, 0.78f, 1f);
        private static readonly Color FooterColor = new Color(0.76f, 0.74f, 0.68f, 0.92f);
        private static readonly Color DefaultButtonTextColor = Color.white;
        private static readonly Color SelectedGoldTextColor = new Color(1.0f, 0.88f, 0.35f, 1f);
        private static readonly Color DisabledButtonTextColor = new Color(0.58f, 0.58f, 0.58f, 0.78f);
        private static readonly Color ActiveRuleTextColor = new Color(1.0f, 0.84f, 0.38f, 1f);
        private static readonly Color EnabledToggleTextColor = new Color(0.62f, 0.95f, 0.56f, 1f);
        private static readonly Color AdminNoteColor = new Color(0.95f, 0.76f, 0.48f, 0.95f);

        public static event Action<int> OnLocalMapVoteSelected;
        public static event Action<string> OnLocalHostCommandRequested;
        public static event Action<SeekerLoadoutClass> OnLocalLoadoutSelected;
        public static event Action<SeekerUtilityType> OnLocalUtilitySelected;

        private static bool _initialized;
        private static bool _isOpen;
        private static bool _isBlockingInput;
        private static int _activeTab;
        private static PropHuntPhase _lastObservedPhase = PropHuntPhase.Lobby;

        private struct LabelRef
        {
            public Text UiText;
            public TMP_Text TmpText;

            public bool IsValid => UiText != null || TmpText != null;

            public void SetText(string value)
            {
                if (UiText != null)
                {
                    UiText.text = value;
                }
                else if (TmpText != null)
                {
                    TmpText.text = value;
                }
            }

            public void SetColor(Color color)
            {
                if (UiText != null)
                {
                    UiText.color = color;
                }
                else if (TmpText != null)
                {
                    TmpText.color = color;
                }
            }
        }

        private static GameObject _panelObj;
        private static GameObject _tab0Obj;
        private static GameObject _tab1Obj;
        private static GameObject _tab2Obj;

        private static LabelRef _statusSubtitleText;
        private static LabelRef _tab0ButtonText;
        private static LabelRef _tab1ButtonText;
        private static LabelRef _tab2ButtonText;
        private static LabelRef _tab0SetupHeaderText;
        private static LabelRef _tab1RulesHeaderText;

        // Tab 0 — Client Loadout & Utility (always interactive)
        private static readonly Button[] KitButtons = new Button[KitCount];
        private static readonly LabelRef[] KitButtonTexts = new LabelRef[KitCount];
        private static Button _utilityButton;
        private static LabelRef _utilityButtonText;

        // Tab 0 — Map Vote (always interactive when vote active)
        private static readonly Button[] VoteButtons = new Button[MaxVoteSlots];
        private static readonly LabelRef[] VoteButtonTexts = new LabelRef[MaxVoteSlots];

        // Tab 0 — Admin Match Setup & Actions + Late-Join Spectate
        private static LabelRef _lobbyModeText;
        private static LabelRef _lobbyPresetText;
        private static LabelRef _lobbyArenaText;
        private static LabelRef _lobbyBotsText;
        private static LabelRef _lobbyHiderBotsText;
        private static LabelRef _lobbyDescriptionText;
        private static Button _spectateButton;
        private static LabelRef _spectateButtonText;
        private static readonly List<Button> AdminButtons = new List<Button>(32);
        private static readonly List<LabelRef> AdminActionStaticLabels = new List<LabelRef>(10);

        // Tab 1 — Admin Rules & Mutators
        private static LabelRef _weatherRuleText;
        private static LabelRef _tierFilterRuleText;
        private static LabelRef _maxSwapsRuleText;
        private static LabelRef _seekersRuleText;
        private static LabelRef _loadoutModeRuleText;
        private static LabelRef _hiderJumpRuleText;
        private static LabelRef _hiderSprintRuleText;
        private static LabelRef _huntTimerRuleText;
        private static LabelRef _autoTauntRuleText;
        private static LabelRef _whiffPenaltyRuleText;
        private static LabelRef _autoChainRuleText;
        private static LabelRef _rouletteSecRuleText;
        private static LabelRef _mimicsRuleText;
        private static LabelRef _decoyChargesRuleText;
        private static LabelRef _smokeChargesRuleText;
        private static LabelRef _possessPropRuleText;
        private static LabelRef _boobyTrapRuleText;
        private static LabelRef _echoCdRuleText;
        private static LabelRef _ankleBiterRuleText;
        private static LabelRef _stormRingRuleText;
        private static LabelRef _odinRavensRuleText;
        private static LabelRef _forsakenSurgesRuleText;
        private static LabelRef _portalsMeadRuleText;

        // Tab 2 — Guide & Live Controls
        private static LabelRef _guideControlsBodyText;

        private static readonly List<string> VoteOptions = new List<string>(MaxVoteSlots);
        private static readonly List<int> VoteCounts = new List<int>(MaxVoteSlots);
        private static int _localSelectedVoteIndex = -1;
        private static int _voteStateVersion;

        // Reusable StringBuilders (zero GC per frame when clean)
        private static readonly StringBuilder InlineBannerSb = new StringBuilder(192);
        private static readonly StringBuilder MenuSb = new StringBuilder(384);
        private static readonly StringBuilder GuideSb = new StringBuilder(640);
        private static int _cachedInlineBannerVersion = -1;
        private static KeyCode _cachedInlineBannerMenuKey = KeyCode.None;
        private static string _cachedInlineBannerLine = string.Empty;

        // Cached MenuKey string
        private static KeyCode _cachedMenuKey = KeyCode.None;
        private static string _cachedMenuKeyLabel;

        // Dirty-check state for panel labels (zero GC per frame when open)
        private static int _lastRenderedVoteVersion = -1;
        private static int _lastRenderedActiveTab = -1;
        private static bool _hasRenderedAdminState;
        private static bool _lastRenderedIsAdmin;

        private static bool _hasRenderedLoadout;
        private static SeekerLoadoutClass _lastRenderedLoadout = (SeekerLoadoutClass)(-1);
        private static SeekerUtilityType _lastRenderedUtility = (SeekerUtilityType)(-1);
        private static int _lastRenderedBaseMeleeDmg = -1;
        private static int _lastRenderedBaseWhiff = -1;

        private static bool _hasRenderedLobbySetup;
        private static MatchMode _lastRenderedSelectedMode = (MatchMode)(-1);
        private static string _lastRenderedActivePreset;
        private static string _lastRenderedLobbyArena;
        private static int _lastRenderedBotCount = -1;
        private static int _lastRenderedHiderBotCount = -1;
        private static bool _hasRenderedSpectate;
        private static bool _lastRenderedShowSpectate;

        private static bool _hasRenderedRules;
        private static ArenaWeatherPreset _lastRenderedWeather = (ArenaWeatherPreset)(-1);
        private static PropTierFilter _lastRenderedTierFilter = (PropTierFilter)(-1);
        private static int _lastRenderedMaxSwaps = int.MinValue;
        private static int _lastRenderedSeekersOverride = -1;
        private static SeekerLoadoutMode _lastRenderedLoadoutMode = (SeekerLoadoutMode)(-1);
        private static bool _lastRenderedHiderJump;
        private static bool _lastRenderedHiderSprint;
        private static int _lastRenderedHuntSec = -1;
        private static int _lastRenderedAutoTauntSec = -1;
        private static int _lastRenderedWhiffHp = -1;
        private static bool _lastRenderedAutoChain;
        private static int _lastRenderedRouletteSec = -1;
        private static int _lastRenderedMimicCount = -1;
        private static int _lastRenderedDecoyCharges = -1;
        private static int _lastRenderedSmokeCharges = -1;
        private static bool _lastRenderedPossessProp;
        private static bool _lastRenderedBoobyTrap;
        private static int _lastRenderedEchoCdSec = -1;
        private static bool _lastRenderedAnkleBiter;
        private static bool _lastRenderedStormRing;
        private static bool _lastRenderedOdinRavens;
        private static bool _lastRenderedForsakenSurges;
        private static bool _lastRenderedPortalsMead;

        private static bool _hasRenderedGuide;
        private static KeyCode _lastGuideMenuKey = KeyCode.None;
        private static KeyCode _lastGuideScoreboardKey = KeyCode.None;
        private static KeyCode _lastGuideDisguiseKey = KeyCode.None;
        private static KeyCode _lastGuideRotLeftKey = KeyCode.None;
        private static KeyCode _lastGuideRotRightKey = KeyCode.None;
        private static KeyCode _lastGuideLockKey = KeyCode.None;
        private static KeyCode _lastGuideTauntKey = KeyCode.None;
        private static KeyCode _lastGuideDecoyKey = KeyCode.None;
        private static KeyCode _lastGuideSmokeKey = KeyCode.None;
        private static KeyCode _lastGuideReconKey = KeyCode.None;
        private static KeyCode _lastGuideTackleKey = KeyCode.None;
        private static KeyCode _lastGuideForsakenKey = KeyCode.None;

        private static PropHuntPhase _lastRenderedPhase = (PropHuntPhase)(-1);
        private static string _lastRenderedArena;
        private static int _lastRenderedHiders = -1;
        private static int _lastRenderedSeekers = -1;
        private static KeyCode _lastRenderedSubtitleMenuKey = KeyCode.None;

        public static bool IsMenuOpen => _isOpen && _panelObj != null && _panelObj.activeSelf;

        public static void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            GUIManager.OnCustomGUIAvailable += BuildGui;

            if (GUIManager.CustomGUIFront != null && GUIManager.Instance != null)
            {
                BuildGui();
            }
        }

        public static void Dispose()
        {
            CloseMenu();
            SetInputBlocked(false);

            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            GUIManager.OnCustomGUIAvailable -= BuildGui;
            DestroyGui();
        }

        public static void ResetState()
        {
            CloseMenu();
            SetInputBlocked(false);

            VoteOptions.Clear();
            VoteCounts.Clear();
            _localSelectedVoteIndex = -1;
            _voteStateVersion++;
            _lastObservedPhase = PropHuntPhase.Lobby;

            _cachedInlineBannerVersion = -1;
            _cachedInlineBannerLine = string.Empty;

            ResetDirtyCaches();
        }

        public static void ToggleMenu()
        {
            if (_isOpen)
            {
                CloseMenu();
            }
            else
            {
                OpenMenu();
            }
        }

        public static void CloseMenu()
        {
            _isOpen = false;
            if (_panelObj != null && _panelObj.activeSelf)
            {
                _panelObj.SetActive(false);
            }

            SetInputBlocked(false);
        }

        public static void UpdateMenu()
        {
            if (!_initialized)
            {
                return;
            }

            if (_panelObj == null && GUIManager.CustomGUIFront != null && GUIManager.Instance != null)
            {
                BuildGui();
            }

            if (ZNet.instance == null || Player.m_localPlayer == null)
            {
                if (_isOpen || _isBlockingInput)
                {
                    CloseMenu();
                }

                _lastObservedPhase = PropHuntPhase.Lobby;
                return;
            }

            // Defensive guard: never allow input block to stay stuck if panel was hidden externally.
            if (_isBlockingInput && (!_isOpen || _panelObj == null || !_panelObj.activeSelf))
            {
                SetInputBlocked(false);
            }

            PropHuntPhase currentPhase = PropHuntState.CurrentPhase;
            if (currentPhase != _lastObservedPhase)
            {
                _lastObservedPhase = currentPhase;
                if (_isOpen && currentPhase != PropHuntPhase.RoundEnd && PropHuntState.IsLocalParticipant)
                {
                    CloseMenu();
                }
            }

            KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
            bool textBlocked = IsTextInputBlocking();

            if (_isOpen)
            {
                if (!textBlocked && (Input.GetKeyDown(KeyCode.Escape) || (menuKey != KeyCode.None && Input.GetKeyDown(menuKey))))
                {
                    CloseMenu();
                    return;
                }

                // Wire [1]/[2]/[3] tab hotkeys and prevent [1]-[4] bleed-through to kit swaps or map votes while menu is open.
                if (!textBlocked)
                {
                    if (IsSlotKeyDown(1))
                    {
                        SetActiveTab(0);
                    }
                    else if (IsSlotKeyDown(2))
                    {
                        SetActiveTab(1);
                    }
                    else if (IsSlotKeyDown(3))
                    {
                        SetActiveTab(2);
                    }
                }

                if (_panelObj != null && _panelObj.activeSelf)
                {
                    RefreshDynamicLabels(force: false);
                }

                return;
            }
            else
            {
                if (!textBlocked && menuKey != KeyCode.None && Input.GetKeyDown(menuKey))
                {
                    OpenMenu();
                    return;
                }
            }

            // Seeker Pre-Hide blindfold hotkeys [1]..[4] (Alpha + Keypad) to hot-swap weapon kit immediately.
            if (currentPhase == PropHuntPhase.PreHide &&
                !textBlocked &&
                PropHuntState.GetRole(Player.m_localPlayer) == PlayerRole.Seeker)
            {
                if (IsSlotKeyDown(1))
                {
                    SelectLoadout(SeekerLoadoutClass.ScoutBlade);
                }
                else if (IsSlotKeyDown(2))
                {
                    SelectLoadout(SeekerLoadoutClass.WardenSword);
                }
                else if (IsSlotKeyDown(3))
                {
                    SelectLoadout(SeekerLoadoutClass.BreakerMace);
                }
                else if (IsSlotKeyDown(4))
                {
                    SelectLoadout(SeekerLoadoutClass.SweeperPolearm);
                }
            }

            // Quick map vote hotkeys [1]..[4] (Alpha + Keypad) during RoundEnd work when the F4 menu is closed.
            if (currentPhase == PropHuntPhase.RoundEnd &&
                VoteOptions.Count > 0 &&
                !textBlocked)
            {
                if (IsSlotKeyDown(1) && VoteOptions.Count >= 1)
                {
                    SelectMapVote(0);
                }
                else if (IsSlotKeyDown(2) && VoteOptions.Count >= 2)
                {
                    SelectMapVote(1);
                }
                else if (IsSlotKeyDown(3) && VoteOptions.Count >= 3)
                {
                    SelectMapVote(2);
                }
                else if (IsSlotKeyDown(4) && VoteOptions.Count >= 4)
                {
                    SelectMapVote(3);
                }
            }
        }

        public static void UpdateMapVoteState(IReadOnlyList<string> options, IReadOnlyList<int> counts, int localSelectedIndex)
        {
            VoteOptions.Clear();
            VoteCounts.Clear();

            if (options != null && options.Count > 0)
            {
                int count = Math.Min(options.Count, MaxVoteSlots);
                for (int i = 0; i < count; i++)
                {
                    VoteOptions.Add(options[i] ?? string.Empty);
                    int voteCount = (counts != null && i < counts.Count) ? Math.Max(0, counts[i]) : 0;
                    VoteCounts.Add(voteCount);
                }
            }

            _localSelectedVoteIndex = (localSelectedIndex >= 0 && localSelectedIndex < VoteOptions.Count)
                ? localSelectedIndex
                : -1;
            _voteStateVersion++;

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshVoteButtons();
            }
        }

        public static string BuildInlineMapVoteBannerLine()
        {
            int count = VoteOptions.Count;
            if (count == 0)
            {
                return string.Empty;
            }

            KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
            if (_cachedInlineBannerVersion == _voteStateVersion && _cachedInlineBannerMenuKey == menuKey)
            {
                return _cachedInlineBannerLine;
            }

            string menuKeyStr = GetCachedMenuKeyLabel(menuKey);
            InlineBannerSb.Clear();
            InlineBannerSb.Append("Vote Next Map [");
            if (count == 1)
            {
                InlineBannerSb.Append('1');
            }
            else
            {
                InlineBannerSb.Append("1-");
                InlineBannerSb.Append(count);
            }

            InlineBannerSb.Append("] or [");
            InlineBannerSb.Append(menuKeyStr);
            InlineBannerSb.Append("]:  ");

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    InlineBannerSb.Append("   ");
                }

                if (_localSelectedVoteIndex == i)
                {
                    InlineBannerSb.Append('*');
                }

                InlineBannerSb.Append('[');
                InlineBannerSb.Append(i + 1);
                InlineBannerSb.Append("] ");
                InlineBannerSb.Append(VoteOptions[i]);
                InlineBannerSb.Append(" (");
                InlineBannerSb.Append(i < VoteCounts.Count ? VoteCounts[i] : 0);
                InlineBannerSb.Append(')');
            }

            _cachedInlineBannerVersion = _voteStateVersion;
            _cachedInlineBannerMenuKey = menuKey;
            _cachedInlineBannerLine = InlineBannerSb.ToString();
            return _cachedInlineBannerLine;
        }

        private static bool IsLocalPlayerAdmin()
        {
            return ZNet.instance == null ||
                   ZNet.instance.IsServer() ||
                   (SynchronizationManager.Instance != null && SynchronizationManager.Instance.PlayerIsAdmin);
        }

        private static void OpenMenu()
        {
            if (_panelObj == null && GUIManager.CustomGUIFront != null && GUIManager.Instance != null)
            {
                BuildGui();
            }

            if (_panelObj == null)
            {
                return;
            }

            _lastObservedPhase = PropHuntState.CurrentPhase;
            _isOpen = true;
            if (!_panelObj.activeSelf)
            {
                _panelObj.SetActive(true);
            }

            SetInputBlocked(true);
            RefreshDynamicLabels(force: true);
        }

        private static void SetInputBlocked(bool blocked)
        {
            if (_isBlockingInput == blocked)
            {
                return;
            }

            _isBlockingInput = blocked;
            GUIManager.BlockInput(blocked);
        }

        private static void SetActiveTab(int tabIndex)
        {
            int clamped = Mathf.Clamp(tabIndex, 0, 2);
            _activeTab = clamped;
            ApplyActiveTabVisibility(force: true);
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshDynamicLabels(force: false);
            }
        }

        private static bool IsSlotKeyDown(int slot)
        {
            switch (slot)
            {
                case 1:
                    return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                case 2:
                    return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
                case 3:
                    return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
                case 4:
                    return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
                default:
                    return false;
            }
        }

        private static void SelectLoadout(SeekerLoadoutClass loadoutClass)
        {
            Action<SeekerLoadoutClass> handler = OnLocalLoadoutSelected;
            if (handler != null)
            {
                handler.Invoke(loadoutClass);
            }
            else
            {
                PropHuntState.LocalSeekerLoadout = loadoutClass;
            }

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLoadoutAndUtilityButtons();
            }
        }

        private static void OnToggleUtilityClicked()
        {
            SeekerUtilityType next = PropHuntState.LocalSeekerUtility == SeekerUtilityType.FrostTagBow
                ? SeekerUtilityType.HarpoonTether
                : SeekerUtilityType.FrostTagBow;

            Action<SeekerUtilityType> handler = OnLocalUtilitySelected;
            if (handler != null)
            {
                handler.Invoke(next);
            }
            else
            {
                PropHuntState.LocalSeekerUtility = next;
            }

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLoadoutAndUtilityButtons();
            }
        }

        private static void SelectMapVote(int index)
        {
            if (index < 0 || index >= VoteOptions.Count)
            {
                return;
            }

            _localSelectedVoteIndex = index;
            _voteStateVersion++;

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshVoteButtons();
            }

            OnLocalMapVoteSelected?.Invoke(index);
        }

        private static void RequestHostCommand(string command, bool closeAfter)
        {
            if (string.IsNullOrEmpty(command))
            {
                return;
            }

            OnLocalHostCommandRequested?.Invoke(command);

            if (closeAfter)
            {
                CloseMenu();
            }
        }

        private static void BuildGui()
        {
            CloseMenu();
            DestroyGui();

            if (GUIManager.CustomGUIFront == null || GUIManager.Instance == null)
            {
                return;
            }

            Font font = GUIManager.Instance.AveriaSerifBold;
            Vector2 center = new Vector2(0.5f, 0.5f);

            _panelObj = GUIManager.Instance.CreateWoodpanel(
                GUIManager.CustomGUIFront.transform,
                center,
                center,
                Vector2.zero,
                740f,
                650f,
                false);

            if (_panelObj == null)
            {
                return;
            }

            _panelObj.name = "PropHuntLobbyMenuPanel";
            RectTransform panelRt = _panelObj.GetComponent<RectTransform>();
            if (panelRt != null)
            {
                panelRt.pivot = center;
                panelRt.anchoredPosition = Vector2.zero;
            }

            // Header
            CreateMenuLabel(
                "HeaderTitle",
                "VALHEIM PROP HUNT — LOBBY & RULES",
                _panelObj.transform,
                new Vector2(-22f, 294f),
                620f,
                26f,
                font,
                18,
                HeaderGoldColor,
                TextAnchor.MiddleCenter);

            CreateMenuButton(
                "CloseButton",
                "X",
                _panelObj.transform,
                new Vector2(326f, 294f),
                36f,
                26f,
                15,
                CloseMenu);

            _statusSubtitleText = CreateMenuLabel(
                "StatusSubtitle",
                string.Empty,
                _panelObj.transform,
                new Vector2(0f, 268f),
                680f,
                20f,
                font,
                12,
                SubtitleColor,
                TextAnchor.MiddleCenter);

            // 3-Tab Switcher (always interactive)
            Button tab0Btn = CreateMenuButton(
                "TabPlayLoadoutButton",
                "[1] Play & Loadout",
                _panelObj.transform,
                new Vector2(-230f, 236f),
                220f,
                30f,
                13,
                () => SetActiveTab(0));
            _tab0ButtonText = ExtractLabelRef(tab0Btn != null ? tab0Btn.gameObject : null);

            Button tab1Btn = CreateMenuButton(
                "TabRulesMutatorsButton",
                "[2] Rules & Mutators",
                _panelObj.transform,
                new Vector2(0f, 236f),
                220f,
                30f,
                13,
                () => SetActiveTab(1));
            _tab1ButtonText = ExtractLabelRef(tab1Btn != null ? tab1Btn.gameObject : null);

            Button tab2Btn = CreateMenuButton(
                "TabGuideControlsButton",
                "[3] Guide & Controls",
                _panelObj.transform,
                new Vector2(230f, 236f),
                220f,
                30f,
                13,
                () => SetActiveTab(2));
            _tab2ButtonText = ExtractLabelRef(tab2Btn != null ? tab2Btn.gameObject : null);

            // Tab containers created via new GameObject (zero Object.Instantiate)
            _tab0Obj = CreateTabContainer("Tab0PlayLoadout", _panelObj.transform);
            _tab1Obj = CreateTabContainer("Tab1RulesMutators", _panelObj.transform);
            _tab2Obj = CreateTabContainer("Tab2GuideControls", _panelObj.transform);

            BuildTab0Gui(font);
            BuildTab1Gui(font);
            BuildTab2Gui(font);

            CreateMenuLabel(
                "FooterHint",
                "Host/admin rules are validated by server authority and synced to all players.",
                _panelObj.transform,
                new Vector2(0f, -296f),
                680f,
                20f,
                font,
                11,
                FooterColor,
                TextAnchor.MiddleCenter);

            ResetDirtyCaches();
            ApplyActiveTabVisibility(force: true);
            _isOpen = false;
            _panelObj.SetActive(false);
        }

        private static GameObject CreateTabContainer(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(740f, 650f);
            return go;
        }

        private static void BuildTab0Gui(Font font)
        {
            Transform root = _tab0Obj.transform;

            // Section 1 — Seeker Weapon Kit & Utility (always enabled for all players)
            CreateMenuLabel(
                "KitSectionHeader",
                "SEEKER WEAPON KIT & UTILITY  (Client Preference — [1]-[4] during Pre-Hide)",
                root,
                new Vector2(0f, 202f),
                680f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Vector2[] kitPositions =
            {
                new Vector2(-173f, 168f),
                new Vector2(173f, 168f),
                new Vector2(-173f, 126f),
                new Vector2(173f, 126f)
            };

            for (int i = 0; i < KitCount; i++)
            {
                SeekerLoadoutClass capturedClass = AllLoadoutClasses[i];
                Button btn = CreateMenuButton(
                    $"SeekerKitButton_{i + 1}",
                    string.Empty,
                    root,
                    kitPositions[i],
                    334f,
                    36f,
                    12,
                    () => SelectLoadout(capturedClass));
                KitButtons[i] = btn;
                KitButtonTexts[i] = ExtractLabelRef(btn != null ? btn.gameObject : null);
            }

            _utilityButton = CreateMenuButton(
                "SeekerUtilityButton",
                "Utility [2]: Frost Tag Bow (12s)",
                root,
                new Vector2(0f, 84f),
                680f,
                30f,
                13,
                OnToggleUtilityClicked);
            _utilityButtonText = ExtractLabelRef(_utilityButton != null ? _utilityButton.gameObject : null);

            // Section 2 — End-of-Round Map Vote (always interactive when vote active)
            CreateMenuLabel(
                "MapVoteSectionHeader",
                "NEXT MAP VOTE  (Hotkeys [1]-[4] during Round End)",
                root,
                new Vector2(0f, 52f),
                680f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Vector2[] votePositions =
            {
                new Vector2(-173f, 24f),
                new Vector2(173f, 24f),
                new Vector2(-173f, -10f),
                new Vector2(173f, -10f)
            };

            for (int i = 0; i < MaxVoteSlots; i++)
            {
                int capturedIndex = i;
                Button btn = CreateMenuButton(
                    $"MapVoteButton_{i + 1}",
                    $"[{i + 1}] —",
                    root,
                    votePositions[i],
                    334f,
                    28f,
                    12,
                    () => SelectMapVote(capturedIndex));

                VoteButtons[i] = btn;
                VoteButtonTexts[i] = ExtractLabelRef(btn != null ? btn.gameObject : null);
            }

            // Section 3 — Lobby Match Setup & Quick Actions (admin-gated)
            _tab0SetupHeaderText = CreateMenuLabel(
                "LobbySetupSectionHeader",
                "LOBBY MATCH SETUP & QUICK ACTIONS",
                root,
                new Vector2(0f, -42f),
                680f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Button modeBtn = CreateAdminButton(
                "LobbyModeButton",
                "Mode: Standard",
                root,
                new Vector2(-230f, -72f),
                220f,
                28f,
                12,
                OnCycleMatchModeClicked,
                trackStaticLabel: false);
            _lobbyModeText = ExtractLabelRef(modeBtn != null ? modeBtn.gameObject : null);

            Button presetBtn = CreateAdminButton(
                "LobbyPresetButton",
                "Preset: Classic",
                root,
                new Vector2(0f, -72f),
                220f,
                28f,
                12,
                OnCycleRulePresetClicked,
                trackStaticLabel: false);
            _lobbyPresetText = ExtractLabelRef(presetBtn != null ? presetBtn.gameObject : null);

            Button arenaBtn = CreateAdminButton(
                "LobbyArenaButton",
                "Arena: Auto-Rotation",
                root,
                new Vector2(230f, -72f),
                220f,
                28f,
                12,
                OnCycleLobbyArenaClicked,
                trackStaticLabel: false);
            _lobbyArenaText = ExtractLabelRef(arenaBtn != null ? arenaBtn.gameObject : null);

            Button botsBtn = CreateAdminButton(
                "LobbyBotsButton",
                "Bots (Seekers): 0",
                root,
                new Vector2(-173f, -104f),
                334f,
                28f,
                12,
                OnCycleBotSeekersClicked,
                trackStaticLabel: false);
            _lobbyBotsText = ExtractLabelRef(botsBtn != null ? botsBtn.gameObject : null);

            Button hiderBotsBtn = CreateAdminButton(
                "LobbyHiderBotsButton",
                "Hider Bots: 0",
                root,
                new Vector2(173f, -104f),
                334f,
                28f,
                12,
                OnCycleBotHidersClicked,
                trackStaticLabel: false);
            _lobbyHiderBotsText = ExtractLabelRef(hiderBotsBtn != null ? hiderBotsBtn.gameObject : null);

            _lobbyDescriptionText = CreateMenuLabel(
                "LobbyModePresetDescription",
                string.Empty,
                root,
                new Vector2(0f, -133f),
                680f,
                24f,
                font,
                11,
                SubtitleColor,
                TextAnchor.MiddleCenter,
                bestFit: true,
                minFontSize: 9);

            CreateAdminButton(
                "ActionStartMatchButton",
                "Start Match",
                root,
                new Vector2(-230f, -166f),
                220f,
                32f,
                14,
                OnStartMatchClicked,
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionPracticeHiderButton",
                "Practice Hider",
                root,
                new Vector2(0f, -166f),
                220f,
                32f,
                14,
                OnPracticeHiderClicked,
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionPracticeSeekerButton",
                "Practice Seeker",
                root,
                new Vector2(230f, -166f),
                220f,
                32f,
                14,
                OnPracticeSeekerClicked,
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionCaptureBaseButton",
                "Capture Base (28m)",
                root,
                new Vector2(-173f, -204f),
                334f,
                32f,
                13,
                OnCaptureBaseClicked,
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionStopMatchButton",
                "Stop Match",
                root,
                new Vector2(173f, -204f),
                334f,
                32f,
                13,
                () => RequestHostCommand("stop", closeAfter: true),
                trackStaticLabel: true);

            _spectateButton = CreateMenuButton(
                "ActionSpectateActiveRoundButton",
                "Spectate Active Round  (Join as Observer)",
                root,
                new Vector2(0f, -246f),
                680f,
                34f,
                14,
                OnSpectateActiveRoundClicked);
            _spectateButtonText = ExtractLabelRef(_spectateButton != null ? _spectateButton.gameObject : null);
            if (_spectateButtonText.IsValid)
            {
                _spectateButtonText.SetColor(SelectedGoldTextColor);
            }
            if (_spectateButton != null)
            {
                _spectateButton.gameObject.SetActive(false);
            }
        }

        private static void BuildTab1Gui(Font font)
        {
            Transform root = _tab1Obj.transform;

            _tab1RulesHeaderText = CreateMenuLabel(
                "RulesTabSectionHeader",
                "SERVER RULES & MUTATORS  (Click to cycle & sync)",
                root,
                new Vector2(0f, 202f),
                680f,
                20f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            // Row 1
            Button weatherBtn = CreateAdminButton(
                "RuleWeatherButton",
                "Weather: ClearNoon",
                root,
                new Vector2(-230f, 160f),
                220f,
                34f,
                12,
                OnCycleWeatherClicked,
                trackStaticLabel: false);
            _weatherRuleText = ExtractLabelRef(weatherBtn != null ? weatherBtn.gameObject : null);

            Button tierFilterBtn = CreateAdminButton(
                "RuleTierFilterButton",
                "Prop Tiers: All",
                root,
                new Vector2(0f, 160f),
                220f,
                34f,
                12,
                OnCycleTierFilterClicked,
                trackStaticLabel: false);
            _tierFilterRuleText = ExtractLabelRef(tierFilterBtn != null ? tierFilterBtn.gameObject : null);

            Button maxSwapsBtn = CreateAdminButton(
                "RuleMaxSwapsButton",
                "Disguise Swaps: Unlimited",
                root,
                new Vector2(230f, 160f),
                220f,
                34f,
                12,
                OnCycleDisguiseSwapsClicked,
                trackStaticLabel: false);
            _maxSwapsRuleText = ExtractLabelRef(maxSwapsBtn != null ? maxSwapsBtn.gameObject : null);

            // Row 2
            Button seekersBtn = CreateAdminButton(
                "RuleSeekersButton",
                "Seekers: Auto",
                root,
                new Vector2(-230f, 116f),
                220f,
                34f,
                12,
                OnCycleSeekersOverrideClicked,
                trackStaticLabel: false);
            _seekersRuleText = ExtractLabelRef(seekersBtn != null ? seekersBtn.gameObject : null);

            Button loadoutModeBtn = CreateAdminButton(
                "RuleLoadoutModeButton",
                "Seeker Kits: Match Kits",
                root,
                new Vector2(0f, 116f),
                220f,
                34f,
                12,
                OnToggleLoadoutModeClicked,
                trackStaticLabel: false);
            _loadoutModeRuleText = ExtractLabelRef(loadoutModeBtn != null ? loadoutModeBtn.gameObject : null);

            Button huntBtn = CreateAdminButton(
                "RuleHuntTimerButton",
                "Hunt Timer: 240s",
                root,
                new Vector2(230f, 116f),
                220f,
                34f,
                12,
                OnCycleHuntTimerClicked,
                trackStaticLabel: false);
            _huntTimerRuleText = ExtractLabelRef(huntBtn != null ? huntBtn.gameObject : null);

            // Row 3
            Button hiderJumpBtn = CreateAdminButton(
                "RuleHiderJumpButton",
                "Hider Jump: ON",
                root,
                new Vector2(-230f, 72f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set hiderjump toggle", closeAfter: false),
                trackStaticLabel: false);
            _hiderJumpRuleText = ExtractLabelRef(hiderJumpBtn != null ? hiderJumpBtn.gameObject : null);

            Button hiderSprintBtn = CreateAdminButton(
                "RuleHiderSprintButton",
                "Hider Sprint: ON",
                root,
                new Vector2(0f, 72f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set hidersprint toggle", closeAfter: false),
                trackStaticLabel: false);
            _hiderSprintRuleText = ExtractLabelRef(hiderSprintBtn != null ? hiderSprintBtn.gameObject : null);

            Button autoTauntBtn = CreateAdminButton(
                "RuleAutoTauntButton",
                "Auto-Taunt: 60s",
                root,
                new Vector2(230f, 72f),
                220f,
                34f,
                12,
                OnCycleAutoTauntClicked,
                trackStaticLabel: false);
            _autoTauntRuleText = ExtractLabelRef(autoTauntBtn != null ? autoTauntBtn.gameObject : null);

            // Row 4
            Button whiffBtn = CreateAdminButton(
                "RuleWhiffPenaltyButton",
                "Whiff Penalty: 5 HP",
                root,
                new Vector2(-230f, 28f),
                220f,
                34f,
                12,
                OnCycleWhiffPenaltyClicked,
                trackStaticLabel: false);
            _whiffPenaltyRuleText = ExtractLabelRef(whiffBtn != null ? whiffBtn.gameObject : null);

            Button autoChainBtn = CreateAdminButton(
                "RuleAutoChainButton",
                "Auto-Chain: OFF",
                root,
                new Vector2(0f, 28f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set autochain toggle", closeAfter: false),
                trackStaticLabel: false);
            _autoChainRuleText = ExtractLabelRef(autoChainBtn != null ? autoChainBtn.gameObject : null);

            Button rouletteSecBtn = CreateAdminButton(
                "RuleRouletteSecButton",
                "Roulette Sec: 30s",
                root,
                new Vector2(230f, 28f),
                220f,
                34f,
                12,
                OnCycleRouletteSecClicked,
                trackStaticLabel: false);
            _rouletteSecRuleText = ExtractLabelRef(rouletteSecBtn != null ? rouletteSecBtn.gameObject : null);

            // Row 5
            Button mimicsBtn = CreateAdminButton(
                "RuleMimicsButton",
                "Doppelganger Mimics: 15",
                root,
                new Vector2(-230f, -16f),
                220f,
                34f,
                12,
                OnCycleMimicCountClicked,
                trackStaticLabel: false);
            _mimicsRuleText = ExtractLabelRef(mimicsBtn != null ? mimicsBtn.gameObject : null);

            Button decoyChargesBtn = CreateAdminButton(
                "RuleDecoyChargesButton",
                "Decoy Charges: 1",
                root,
                new Vector2(0f, -16f),
                220f,
                34f,
                12,
                OnCycleDecoyChargesClicked,
                trackStaticLabel: false);
            _decoyChargesRuleText = ExtractLabelRef(decoyChargesBtn != null ? decoyChargesBtn.gameObject : null);

            Button smokeChargesBtn = CreateAdminButton(
                "RuleSmokeChargesButton",
                "Smoke Charges: 1",
                root,
                new Vector2(230f, -16f),
                220f,
                34f,
                12,
                OnCycleSmokeChargesClicked,
                trackStaticLabel: false);
            _smokeChargesRuleText = ExtractLabelRef(smokeChargesBtn != null ? smokeChargesBtn.gameObject : null);

            // Row 6
            Button possessPropBtn = CreateAdminButton(
                "RulePossessPropButton",
                "Possess Prop: OFF",
                root,
                new Vector2(-230f, -60f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set possessprop toggle", closeAfter: false),
                trackStaticLabel: false);
            _possessPropRuleText = ExtractLabelRef(possessPropBtn != null ? possessPropBtn.gameObject : null);

            Button boobyTrapBtn = CreateAdminButton(
                "RuleBoobyTrapButton",
                "Booby-Trap Decoys: OFF",
                root,
                new Vector2(0f, -60f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set boobytrap toggle", closeAfter: false),
                trackStaticLabel: false);
            _boobyTrapRuleText = ExtractLabelRef(boobyTrapBtn != null ? boobyTrapBtn.gameObject : null);

            Button echoCdBtn = CreateAdminButton(
                "RuleEchoPulseCdButton",
                "Echo Pulse CD: 25s",
                root,
                new Vector2(230f, -60f),
                220f,
                34f,
                12,
                OnCycleEchoCooldownClicked,
                trackStaticLabel: false);
            _echoCdRuleText = ExtractLabelRef(echoCdBtn != null ? echoCdBtn.gameObject : null);

            // Row 7
            Button ankleBiterBtn = CreateAdminButton(
                "RuleAnkleBiterButton",
                "Ankle-Biter: OFF",
                root,
                new Vector2(-230f, -104f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set anklebiter toggle", closeAfter: false),
                trackStaticLabel: false);
            _ankleBiterRuleText = ExtractLabelRef(ankleBiterBtn != null ? ankleBiterBtn.gameObject : null);

            Button stormRingBtn = CreateAdminButton(
                "RuleOdinStormRingButton",
                "Odin Storm Ring: OFF",
                root,
                new Vector2(0f, -104f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set stormring toggle", closeAfter: false),
                trackStaticLabel: false);
            _stormRingRuleText = ExtractLabelRef(stormRingBtn != null ? stormRingBtn.gameObject : null);

            CreateAdminButton(
                "RuleReloadCfgButton",
                "Reload .cfg from Disk",
                root,
                new Vector2(230f, -104f),
                220f,
                34f,
                12,
                () => RequestHostCommand("reload", closeAfter: false),
                trackStaticLabel: true);

            // Row 8 — v1.4 Valheim Twists
            Button odinRavensBtn = CreateAdminButton(
                "RuleOdinRavensButton",
                "Odin Ravens: OFF",
                root,
                new Vector2(-230f, -148f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set odinravens toggle", closeAfter: false),
                trackStaticLabel: false);
            _odinRavensRuleText = ExtractLabelRef(odinRavensBtn != null ? odinRavensBtn.gameObject : null);

            Button forsakenSurgesBtn = CreateAdminButton(
                "RuleForsakenSurgesButton",
                "Forsaken Surges: OFF",
                root,
                new Vector2(0f, -148f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set forsakensurge toggle", closeAfter: false),
                trackStaticLabel: false);
            _forsakenSurgesRuleText = ExtractLabelRef(forsakenSurgesBtn != null ? forsakenSurgesBtn.gameObject : null);

            Button portalsMeadBtn = CreateAdminButton(
                "RulePortalsMeadButton",
                "Portals & Mead: OFF",
                root,
                new Vector2(230f, -148f),
                220f,
                34f,
                12,
                () => RequestHostCommand("set portalsmead toggle", closeAfter: false),
                trackStaticLabel: false);
            _portalsMeadRuleText = ExtractLabelRef(portalsMeadBtn != null ? portalsMeadBtn.gameObject : null);

            CreateMenuLabel(
                "RulesTabInfoNote",
                "Live rule changes sync immediately to all connected players.\nClient keybinds and Seeker Weapon Kits remain customizable per player.",
                root,
                new Vector2(0f, -210f),
                680f,
                40f,
                font,
                12,
                FooterColor,
                TextAnchor.MiddleCenter);
        }

        private static void BuildTab2Gui(Font font)
        {
            Transform root = _tab2Obj.transform;

            CreateMenuLabel(
                "GuideModesHeader",
                "COMPETITIVE MODES & SOLO PRACTICE",
                root,
                new Vector2(0f, 200f),
                680f,
                18f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            CreateMenuLabel(
                "GuideModesBody",
                "• Standard / Infected / Prop Roulette / Doppelganger: Classic hunt, respawn-as-Seeker, timed auto-morphs, or decoy-recharging mimic chaos.\n" +
                "• Tag Swap / Freeze Tag: Swap roles on tag before 0:00, or petrify Hiders while teammates stand near for 2s to rescue.\n" +
                "• Hunter Revenge / Odin's Storm / Wisplight Hunt: Small-prop Ankle-Biter tackles, shrinking lightning ring, or Mistlands shroud + Wisplight lanterns!\n" +
                "• Odin's Ravens, Forsaken Surges & Bifrost Portals/Mead: Toggleable Valheim twists in [2] Rules & Mutators.\n" +
                "• Hider Bots & Seeker Bots: Spawn AI Hider Bots (1-6) that hide, taunt, and smoke-flee for solo/co-op hunts, or AI Seeker Bots (1-4)!",
                root,
                new Vector2(0f, 116f),
                680f,
                142f,
                font,
                12,
                SubtitleColor,
                TextAnchor.UpperLeft,
                bestFit: true,
                minFontSize: 10);

            CreateMenuLabel(
                "GuideTipsHeader",
                "HIDER & SEEKER STRATEGY TIPS",
                root,
                new Vector2(0f, 28f),
                680f,
                18f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            CreateMenuLabel(
                "GuideTipsBody",
                "• Hiders: Match local decor, lock position to peek with free orbit camera, taunt for +HP & speed burst, and save Decoy/Smoke to break line of sight.\n" +
                "• Seekers: Watch for odd alignment or duplicate props. Wrong swings cost HP; hitting Hiders heals HP. Combine [MMB] Special, Utility [2], and Echo Pulse!",
                root,
                new Vector2(0f, -20f),
                680f,
                72f,
                font,
                12,
                SubtitleColor,
                TextAnchor.UpperLeft,
                bestFit: true,
                minFontSize: 10);

            CreateMenuLabel(
                "GuideControlsHeader",
                "LIVE CONFIGURED CONTROLS & HOTKEYS",
                root,
                new Vector2(0f, -72f),
                680f,
                18f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            _guideControlsBodyText = CreateMenuLabel(
                "GuideControlsBody",
                string.Empty,
                root,
                new Vector2(0f, -172f),
                680f,
                172f,
                font,
                12,
                DefaultButtonTextColor,
                TextAnchor.UpperLeft,
                bestFit: true,
                minFontSize: 10);
        }

        private static Button CreateAdminButton(
            string name,
            string label,
            Transform parent,
            Vector2 position,
            float width,
            float height,
            int fontSize,
            Action onClick,
            bool trackStaticLabel)
        {
            Button btn = CreateMenuButton(name, label, parent, position, width, height, fontSize, onClick);
            if (btn != null)
            {
                AdminButtons.Add(btn);
                if (trackStaticLabel)
                {
                    LabelRef lbl = ExtractLabelRef(btn.gameObject);
                    if (lbl.IsValid)
                    {
                        AdminActionStaticLabels.Add(lbl);
                    }
                }
            }

            return btn;
        }

        private static void DestroyGui()
        {
            SetInputBlocked(false);
            _isOpen = false;

            if (_panelObj != null)
            {
                UnityEngine.Object.Destroy(_panelObj);
                _panelObj = null;
            }

            _tab0Obj = null;
            _tab1Obj = null;
            _tab2Obj = null;
            _statusSubtitleText = default;
            _tab0ButtonText = default;
            _tab1ButtonText = default;
            _tab2ButtonText = default;
            _tab0SetupHeaderText = default;
            _tab1RulesHeaderText = default;

            for (int i = 0; i < KitCount; i++)
            {
                KitButtons[i] = null;
                KitButtonTexts[i] = default;
            }

            _utilityButton = null;
            _utilityButtonText = default;

            for (int i = 0; i < MaxVoteSlots; i++)
            {
                VoteButtons[i] = null;
                VoteButtonTexts[i] = default;
            }

            AdminButtons.Clear();
            AdminActionStaticLabels.Clear();

            _lobbyModeText = default;
            _lobbyPresetText = default;
            _lobbyArenaText = default;
            _lobbyBotsText = default;
            _lobbyHiderBotsText = default;
            _lobbyDescriptionText = default;
            _spectateButton = null;
            _spectateButtonText = default;

            _weatherRuleText = default;
            _tierFilterRuleText = default;
            _maxSwapsRuleText = default;
            _seekersRuleText = default;
            _loadoutModeRuleText = default;
            _hiderJumpRuleText = default;
            _hiderSprintRuleText = default;
            _huntTimerRuleText = default;
            _autoTauntRuleText = default;
            _whiffPenaltyRuleText = default;
            _autoChainRuleText = default;
            _rouletteSecRuleText = default;
            _mimicsRuleText = default;
            _decoyChargesRuleText = default;
            _smokeChargesRuleText = default;
            _possessPropRuleText = default;
            _boobyTrapRuleText = default;
            _echoCdRuleText = default;
            _ankleBiterRuleText = default;
            _stormRingRuleText = default;
            _odinRavensRuleText = default;
            _forsakenSurgesRuleText = default;
            _portalsMeadRuleText = default;
            _guideControlsBodyText = default;

            ResetDirtyCaches();
        }

        private static void OnStartMatchClicked()
        {
            string selectedArena = PropHuntState.LobbySelectedArena;
            if (string.IsNullOrWhiteSpace(selectedArena))
            {
                RequestHostCommand("start", closeAfter: true);
            }
            else
            {
                RequestHostCommand($"start {selectedArena.Trim()}", closeAfter: true);
            }
        }

        private static void OnPracticeHiderClicked()
        {
            string selectedArena = PropHuntState.LobbySelectedArena;
            if (string.IsNullOrWhiteSpace(selectedArena))
            {
                RequestHostCommand("practice hider", closeAfter: true);
            }
            else
            {
                RequestHostCommand($"practice hider {selectedArena.Trim()}", closeAfter: true);
            }
        }

        private static void OnPracticeSeekerClicked()
        {
            string selectedArena = PropHuntState.LobbySelectedArena;
            if (string.IsNullOrWhiteSpace(selectedArena))
            {
                RequestHostCommand("practice seeker", closeAfter: true);
            }
            else
            {
                RequestHostCommand($"practice seeker {selectedArena.Trim()}", closeAfter: true);
            }
        }

        private static void OnCaptureBaseClicked()
        {
            string arenaName = "CapturedBase_" + DateTime.Now.ToString("HHmmss");
            RequestHostCommand($"capture 28 {arenaName} --save-only", closeAfter: true);

            Player local = Player.m_localPlayer;
            if (local != null)
            {
                KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
                string keyLabel = GetCachedMenuKeyLabel(menuKey);
                local.Message(
                    MessageHud.MessageType.TopLeft,
                    $"Captured '{arenaName}' (save-only) — pick it in the [{keyLabel}] Arena selector when ready!",
                    0,
                    null,
                    false);
            }
        }

        private static void OnSpectateActiveRoundClicked()
        {
            CloseMenu();
            MatchStateMachine.RequestJoinSpectatorClient();
        }

        private static void OnCycleBotSeekersClicked()
        {
            int current = PropHuntConfig.EffectiveBotSeekerCount;
            int next = GetNextPreset(BotSeekerCountPresets, current);
            RequestHostCommand($"set bots {next}", closeAfter: false);
        }

        private static void OnCycleBotHidersClicked()
        {
            int current = PropHuntConfig.EffectiveBotHiderCount;
            int next = GetNextPreset(BotHiderCountPresets, current);
            RequestHostCommand($"set hiderbots {next}", closeAfter: false);
        }

        private static void OnCycleMatchModeClicked()
        {
            MatchMode current = PropHuntConfig.EffectiveSelectedMatchMode;
            MatchMode next = CompetitiveModeCycle[0];
            for (int i = 0; i < CompetitiveModeCycle.Length; i++)
            {
                if (CompetitiveModeCycle[i] == current)
                {
                    next = CompetitiveModeCycle[(i + 1) % CompetitiveModeCycle.Length];
                    break;
                }
            }

            RequestHostCommand($"mode {GetModeCommandToken(next)}", closeAfter: false);
        }

        private static void OnCycleRulePresetClicked()
        {
            RulePreset currentPreset = PropHuntConfig.ActiveRulePreset;
            RulePreset next = RulePresetCycle[0];
            if (currentPreset != RulePreset.Custom)
            {
                for (int i = 0; i < RulePresetCycle.Length; i++)
                {
                    if (RulePresetCycle[i] == currentPreset)
                    {
                        next = RulePresetCycle[(i + 1) % RulePresetCycle.Length];
                        break;
                    }
                }
            }

            RequestHostCommand($"preset {GetPresetCommandToken(next)}", closeAfter: false);
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLobbySetupButtons(IsLocalPlayerAdmin());
            }
        }

        private static void OnCycleLobbyArenaClicked()
        {
            IReadOnlyList<string> arenas = PropHuntState.ServerAvailableArenas;
            if ((arenas == null || arenas.Count == 0) && (ZNet.instance == null || ZNet.instance.IsServer()))
            {
                arenas = SkyArenaManager.GetAvailableArenas();
            }

            if (arenas == null || arenas.Count == 0)
            {
                PropHuntState.LobbySelectedArena = string.Empty;
            }
            else
            {
                string current = PropHuntState.LobbySelectedArena ?? string.Empty;
                if (string.IsNullOrEmpty(current))
                {
                    PropHuntState.LobbySelectedArena = arenas[0] ?? string.Empty;
                }
                else
                {
                    int foundIndex = -1;
                    for (int i = 0; i < arenas.Count; i++)
                    {
                        if (string.Equals(arenas[i], current, StringComparison.OrdinalIgnoreCase))
                        {
                            foundIndex = i;
                            break;
                        }
                    }

                    if (foundIndex < 0 || foundIndex + 1 >= arenas.Count)
                    {
                        PropHuntState.LobbySelectedArena = string.Empty;
                    }
                    else
                    {
                        PropHuntState.LobbySelectedArena = arenas[foundIndex + 1] ?? string.Empty;
                    }
                }
            }

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLobbySetupButtons(IsLocalPlayerAdmin());
            }
        }

        private static void OnCycleWeatherClicked()
        {
            ArenaWeatherPreset current = PropHuntConfig.EffectiveWeatherPreset;
            ArenaWeatherPreset next = WeatherCycle[0];
            for (int i = 0; i < WeatherCycle.Length; i++)
            {
                if (WeatherCycle[i] == current)
                {
                    next = WeatherCycle[(i + 1) % WeatherCycle.Length];
                    break;
                }
            }

            RequestHostCommand($"set weather {GetWeatherName(next)}", closeAfter: false);
        }

        private static void OnCycleTierFilterClicked()
        {
            PropTierFilter current = PropHuntConfig.EffectivePropTierFilter;
            PropTierFilter next = TierFilterCycle[0];
            for (int i = 0; i < TierFilterCycle.Length; i++)
            {
                if (TierFilterCycle[i] == current)
                {
                    next = TierFilterCycle[(i + 1) % TierFilterCycle.Length];
                    break;
                }
            }

            RequestHostCommand($"set tierfilter {GetTierFilterName(next)}", closeAfter: false);
        }

        private static void OnCycleDisguiseSwapsClicked()
        {
            int current = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            int next = GetNextPreset(DisguiseSwapPresets, current);
            RequestHostCommand($"set maxswaps {next}", closeAfter: false);
        }

        private static void OnCycleSeekersOverrideClicked()
        {
            int current = PropHuntConfig.EffectiveSeekerCountOverride;
            int next = GetNextPreset(SeekerCountPresets, current);
            RequestHostCommand($"set seekers {next}", closeAfter: false);
        }

        private static void OnToggleLoadoutModeClicked()
        {
            SeekerLoadoutMode next = PropHuntConfig.EffectiveLoadoutMode == SeekerLoadoutMode.MatchKitSelector
                ? SeekerLoadoutMode.SurvivalGearNormalized
                : SeekerLoadoutMode.MatchKitSelector;
            string token = next == SeekerLoadoutMode.MatchKitSelector
                ? "MatchKitSelector"
                : "SurvivalGearNormalized";
            RequestHostCommand($"set loadoutmode {token}", closeAfter: false);
        }

        private static void OnCycleHuntTimerClicked()
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveActiveHuntSeconds);
            int next = GetNextPreset(HuntTimerPresets, current);
            RequestHostCommand($"set huntsec {next}", closeAfter: false);
        }

        private static void OnCycleAutoTauntClicked()
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveAutoTauntReminderSeconds);
            int next = GetNextPreset(AutoTauntPresets, current);
            RequestHostCommand($"set autotaunt {next}", closeAfter: false);
        }

        private static void OnCycleWhiffPenaltyClicked()
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveWrongHitPenaltyHp);
            int next = GetNextPreset(WhiffPenaltyPresets, current);
            RequestHostCommand($"set whiff {next}", closeAfter: false);
        }

        private static void OnCycleRouletteSecClicked()
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectivePropRouletteIntervalSeconds);
            int next = GetNextPreset(RouletteSecPresets, current);
            RequestHostCommand($"set roulettesec {next}", closeAfter: false);
        }

        private static void OnCycleMimicCountClicked()
        {
            int current = PropHuntConfig.EffectiveDoppelgangerMimicCount;
            int next = GetNextPreset(MimicCountPresets, current);
            RequestHostCommand($"set mimics {next}", closeAfter: false);
        }

        private static void OnCycleDecoyChargesClicked()
        {
            int current = PropHuntConfig.EffectiveDecoyChargesPerRound;
            int next = GetNextPreset(ChargeCountPresets, current);
            RequestHostCommand($"set decoycharges {next}", closeAfter: false);
        }

        private static void OnCycleSmokeChargesClicked()
        {
            int current = PropHuntConfig.EffectiveSmokeChargesPerRound;
            int next = GetNextPreset(ChargeCountPresets, current);
            RequestHostCommand($"set smokecharges {next}", closeAfter: false);
        }

        private static void OnCycleEchoCooldownClicked()
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerEchoCooldownSeconds);
            int next = GetNextPreset(EchoCooldownPresets, current);
            RequestHostCommand($"set echocd {next}", closeAfter: false);
        }

        private static int GetNextPreset(int[] presets, int currentValue)
        {
            for (int i = 0; i < presets.Length; i++)
            {
                if (presets[i] > currentValue)
                {
                    return presets[i];
                }
            }

            return presets[0];
        }

        private static void RefreshDynamicLabels(bool force)
        {
            if (force)
            {
                ResetDirtyCaches();
            }

            bool isAdmin = IsLocalPlayerAdmin();
            ApplyActiveTabVisibility(force);
            RefreshAdminGating(isAdmin);
            RefreshStatusSubtitle();

            if (_activeTab == 0)
            {
                RefreshLoadoutAndUtilityButtons();
                RefreshVoteButtons();
                RefreshLobbySetupButtons(isAdmin);
                RefreshSpectateButton();
            }
            else if (_activeTab == 1)
            {
                RefreshTab1RuleButtons(isAdmin);
            }
            else
            {
                RefreshTab2GuideControls();
            }
        }

        private static void ApplyActiveTabVisibility(bool force)
        {
            if (!force && _lastRenderedActiveTab == _activeTab)
            {
                return;
            }

            _lastRenderedActiveTab = _activeTab;
            bool tab0 = _activeTab == 0;
            bool tab1 = _activeTab == 1;
            bool tab2 = _activeTab == 2;

            if (_tab0Obj != null && _tab0Obj.activeSelf != tab0)
            {
                _tab0Obj.SetActive(tab0);
            }

            if (_tab1Obj != null && _tab1Obj.activeSelf != tab1)
            {
                _tab1Obj.SetActive(tab1);
            }

            if (_tab2Obj != null && _tab2Obj.activeSelf != tab2)
            {
                _tab2Obj.SetActive(tab2);
            }

            if (_tab0ButtonText.IsValid)
            {
                _tab0ButtonText.SetText(tab0 ? "* [1] Play & Loadout" : "[1] Play & Loadout");
                _tab0ButtonText.SetColor(tab0 ? SelectedGoldTextColor : DefaultButtonTextColor);
            }

            if (_tab1ButtonText.IsValid)
            {
                _tab1ButtonText.SetText(tab1 ? "* [2] Rules & Mutators" : "[2] Rules & Mutators");
                _tab1ButtonText.SetColor(tab1 ? SelectedGoldTextColor : DefaultButtonTextColor);
            }

            if (_tab2ButtonText.IsValid)
            {
                _tab2ButtonText.SetText(tab2 ? "* [3] Guide & Controls" : "[3] Guide & Controls");
                _tab2ButtonText.SetColor(tab2 ? SelectedGoldTextColor : DefaultButtonTextColor);
            }
        }

        private static void RefreshAdminGating(bool isAdmin)
        {
            if (_hasRenderedAdminState && _lastRenderedIsAdmin == isAdmin)
            {
                return;
            }

            _hasRenderedAdminState = true;
            _lastRenderedIsAdmin = isAdmin;

            for (int i = 0; i < AdminButtons.Count; i++)
            {
                Button btn = AdminButtons[i];
                if (btn != null)
                {
                    btn.interactable = isAdmin;
                }
            }

            Color staticColor = isAdmin ? DefaultButtonTextColor : DisabledButtonTextColor;
            for (int i = 0; i < AdminActionStaticLabels.Count; i++)
            {
                AdminActionStaticLabels[i].SetColor(staticColor);
            }

            if (_tab0SetupHeaderText.IsValid)
            {
                _tab0SetupHeaderText.SetText(isAdmin
                    ? "LOBBY MATCH SETUP & QUICK ACTIONS"
                    : "LOBBY MATCH SETUP & QUICK ACTIONS  (Admin-Controlled)");
                _tab0SetupHeaderText.SetColor(isAdmin ? SectionGoldColor : AdminNoteColor);
            }

            if (_tab1RulesHeaderText.IsValid)
            {
                _tab1RulesHeaderText.SetText(isAdmin
                    ? "SERVER RULES & MUTATORS  (Click to cycle & sync)"
                    : "Server Rules (Admin-Controlled)");
                _tab1RulesHeaderText.SetColor(isAdmin ? SectionGoldColor : AdminNoteColor);
            }

            // Force dynamic admin labels to re-tint on admin state change.
            _hasRenderedLobbySetup = false;
            _hasRenderedRules = false;
        }

        private static void RefreshStatusSubtitle()
        {
            if (!_statusSubtitleText.IsValid)
            {
                return;
            }

            PropHuntPhase phase = PropHuntState.CurrentPhase;
            string arena = PropHuntState.ActiveArenaName ?? string.Empty;
            int hiders = PropHuntState.HidersAlive;
            int seekers = PropHuntState.SeekersCount;
            KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;

            if (_lastRenderedPhase == phase &&
                _lastRenderedHiders == hiders &&
                _lastRenderedSeekers == seekers &&
                _lastRenderedSubtitleMenuKey == menuKey &&
                string.Equals(_lastRenderedArena, arena, StringComparison.Ordinal))
            {
                return;
            }

            _lastRenderedPhase = phase;
            _lastRenderedArena = arena;
            _lastRenderedHiders = hiders;
            _lastRenderedSeekers = seekers;
            _lastRenderedSubtitleMenuKey = menuKey;

            string keyStr = GetCachedMenuKeyLabel(menuKey);
            MenuSb.Clear();
            if (phase == PropHuntPhase.Lobby)
            {
                MenuSb.Append("Lobby  |  Press [");
                MenuSb.Append(keyStr);
                MenuSb.Append("] or [Esc] to close");
            }
            else
            {
                if (arena.Length > 0)
                {
                    MenuSb.Append("Arena: ");
                    MenuSb.Append(arena);
                    MenuSb.Append("  |  ");
                }

                MenuSb.Append(GetPhaseDisplay(phase));
                MenuSb.Append("  |  Hiders: ");
                MenuSb.Append(hiders);
                MenuSb.Append("  Seekers: ");
                MenuSb.Append(seekers);
                MenuSb.Append("  |  [");
                MenuSb.Append(keyStr);
                MenuSb.Append("]/[Esc] Close");
            }

            _statusSubtitleText.SetText(MenuSb.ToString());
        }

        private static void RefreshLoadoutAndUtilityButtons()
        {
            SeekerLoadoutClass activeLoadout = PropHuntState.LocalSeekerLoadout;
            SeekerUtilityType activeUtility = PropHuntState.LocalSeekerUtility;
            float baseMeleeDmg = PropHuntConfig.EffectiveSeekerMeleeDamage;
            float baseWhiffHp = PropHuntConfig.EffectiveWrongHitPenaltyHp;
            int roundedMelee = Mathf.RoundToInt(baseMeleeDmg * 10f);
            int roundedWhiff = Mathf.RoundToInt(baseWhiffHp * 10f);

            bool kitsDirty = !_hasRenderedLoadout ||
                             _lastRenderedLoadout != activeLoadout ||
                             _lastRenderedBaseMeleeDmg != roundedMelee ||
                             _lastRenderedBaseWhiff != roundedWhiff;

            if (kitsDirty)
            {
                _lastRenderedLoadout = activeLoadout;
                _lastRenderedBaseMeleeDmg = roundedMelee;
                _lastRenderedBaseWhiff = roundedWhiff;

                for (int i = 0; i < KitCount; i++)
                {
                    Button btn = KitButtons[i];
                    LabelRef txt = KitButtonTexts[i];
                    if (btn != null)
                    {
                        btn.interactable = true;
                    }

                    if (!txt.IsValid)
                    {
                        continue;
                    }

                    SeekerLoadoutClass cls = AllLoadoutClasses[i];
                    SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(cls);
                    int primaryDmg = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleDamage(stats.PrimaryDamage, baseMeleeDmg));
                    int secondaryDmg = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleDamage(stats.SecondaryDamage, baseMeleeDmg));
                    int primaryWhiff = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleWhiffPenalty(stats.BaseWhiffPenaltyHp, baseWhiffHp));
                    int secondaryWhiff = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleWhiffPenalty(stats.SecondaryWhiffPenaltyHp, baseWhiffHp));
                    bool selected = cls == activeLoadout;

                    MenuSb.Clear();
                    if (selected)
                    {
                        MenuSb.Append("* ");
                    }

                    MenuSb.Append(stats.DisplayName);
                    MenuSb.Append(" (");
                    MenuSb.Append(primaryDmg);
                    MenuSb.Append('/');
                    MenuSb.Append(secondaryDmg);
                    MenuSb.Append(" MMB dmg)\nWhiff: -");
                    MenuSb.Append(primaryWhiff);
                    MenuSb.Append("/-");
                    MenuSb.Append(secondaryWhiff);
                    MenuSb.Append(" HP");
                    if (stats.AllowSecondaryAreaSpin)
                    {
                        MenuSb.Append(" (360° Spin)");
                    }

                    txt.SetText(MenuSb.ToString());
                    txt.SetColor(selected ? SelectedGoldTextColor : DefaultButtonTextColor);
                }
            }

            if (!_hasRenderedLoadout || _lastRenderedUtility != activeUtility)
            {
                _lastRenderedUtility = activeUtility;
                if (_utilityButton != null)
                {
                    _utilityButton.interactable = true;
                }

                if (_utilityButtonText.IsValid)
                {
                    string utilName = SeekerWeaponCatalog.GetUtilityDisplayName(activeUtility);
                    int cdSec = Mathf.RoundToInt(SeekerWeaponCatalog.GetUtilityCooldownSeconds(activeUtility));
                    MenuSb.Clear();
                    MenuSb.Append("Utility [2]: ");
                    MenuSb.Append(utilName);
                    MenuSb.Append(" (");
                    MenuSb.Append(cdSec);
                    MenuSb.Append("s)");
                    _utilityButtonText.SetText(MenuSb.ToString());
                    _utilityButtonText.SetColor(SelectedGoldTextColor);
                }
            }

            _hasRenderedLoadout = true;
        }

        private static void RefreshVoteButtons()
        {
            if (_lastRenderedVoteVersion == _voteStateVersion)
            {
                return;
            }

            _lastRenderedVoteVersion = _voteStateVersion;
            bool hasVote = VoteOptions.Count > 0;

            for (int i = 0; i < MaxVoteSlots; i++)
            {
                Button btn = VoteButtons[i];
                LabelRef txt = VoteButtonTexts[i];
                if (btn == null || !txt.IsValid)
                {
                    continue;
                }

                if (hasVote && i < VoteOptions.Count)
                {
                    bool selected = _localSelectedVoteIndex == i;
                    int votes = i < VoteCounts.Count ? VoteCounts[i] : 0;
                    btn.interactable = true;
                    txt.SetColor(selected ? SelectedGoldTextColor : DefaultButtonTextColor);
                    MenuSb.Clear();
                    if (selected)
                    {
                        MenuSb.Append("* ");
                    }

                    MenuSb.Append('[');
                    MenuSb.Append(i + 1);
                    MenuSb.Append("] ");
                    MenuSb.Append(VoteOptions[i]);
                    MenuSb.Append(" (");
                    MenuSb.Append(votes);
                    MenuSb.Append(')');
                    txt.SetText(MenuSb.ToString());
                }
                else
                {
                    btn.interactable = false;
                    txt.SetColor(DisabledButtonTextColor);
                    if (!hasVote && i == 0)
                    {
                        txt.SetText("[1] Vote opens at Round End");
                    }
                    else if (!hasVote && i == MaxVoteSlots - 1)
                    {
                        txt.SetText("[4] Random");
                    }
                    else
                    {
                        MenuSb.Clear();
                        MenuSb.Append('[');
                        MenuSb.Append(i + 1);
                        MenuSb.Append("] —");
                        txt.SetText(MenuSb.ToString());
                    }
                }
            }
        }

        private static void RefreshLobbySetupButtons(bool isAdmin)
        {
            MatchMode selectedMode = PropHuntConfig.EffectiveSelectedMatchMode;
            string activePreset = PropHuntConfig.ActiveRulePreset.ToString();
            string lobbyArena = PropHuntState.LobbySelectedArena ?? string.Empty;
            int botCount = PropHuntConfig.EffectiveBotSeekerCount;
            int hiderBotCount = PropHuntConfig.EffectiveBotHiderCount;

            bool modeChanged = !_hasRenderedLobbySetup || _lastRenderedSelectedMode != selectedMode;
            bool presetChanged = !_hasRenderedLobbySetup || !string.Equals(_lastRenderedActivePreset, activePreset, StringComparison.Ordinal);

            if (modeChanged)
            {
                _lastRenderedSelectedMode = selectedMode;
                if (_lobbyModeText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Mode: ");
                    MenuSb.Append(selectedMode.ToDisplayName());
                    _lobbyModeText.SetText(MenuSb.ToString());
                    _lobbyModeText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (selectedMode != MatchMode.Standard ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (presetChanged)
            {
                _lastRenderedActivePreset = activePreset;
                if (_lobbyPresetText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Preset: ");
                    MenuSb.Append(activePreset);
                    _lobbyPresetText.SetText(MenuSb.ToString());
                    bool isDefaultClassic = string.Equals(activePreset, "Classic", StringComparison.OrdinalIgnoreCase);
                    _lobbyPresetText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (!isDefaultClassic ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (modeChanged || presetChanged)
            {
                if (_lobbyDescriptionText.IsValid)
                {
                    string modeDesc = PropCatalog.GetModeDescription(selectedMode) ?? string.Empty;
                    string presetDesc = TryParseNamedPreset(activePreset, out RulePreset namedPreset)
                        ? (PropCatalog.GetPresetDescription(namedPreset) ?? string.Empty)
                        : "Custom rule mix modified from preset defaults.";

                    MenuSb.Clear();
                    MenuSb.Append(modeDesc);
                    if (presetDesc.Length > 0)
                    {
                        if (MenuSb.Length > 0)
                        {
                            MenuSb.Append("  |  ");
                        }
                        MenuSb.Append(presetDesc);
                    }

                    _lobbyDescriptionText.SetText(MenuSb.ToString());
                }
            }

            if (!_hasRenderedLobbySetup || !string.Equals(_lastRenderedLobbyArena, lobbyArena, StringComparison.Ordinal))
            {
                _lastRenderedLobbyArena = lobbyArena;
                if (_lobbyArenaText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Arena: ");
                    MenuSb.Append(lobbyArena.Length > 0 ? lobbyArena : "Auto-Rotation");
                    _lobbyArenaText.SetText(MenuSb.ToString());
                    _lobbyArenaText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (lobbyArena.Length > 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedLobbySetup || _lastRenderedBotCount != botCount)
            {
                _lastRenderedBotCount = botCount;
                if (_lobbyBotsText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Bots (Seekers): ");
                    MenuSb.Append(botCount);
                    _lobbyBotsText.SetText(MenuSb.ToString());
                    _lobbyBotsText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (botCount > 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedLobbySetup || _lastRenderedHiderBotCount != hiderBotCount)
            {
                _lastRenderedHiderBotCount = hiderBotCount;
                if (_lobbyHiderBotsText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Hider Bots: ");
                    MenuSb.Append(hiderBotCount);
                    _lobbyHiderBotsText.SetText(MenuSb.ToString());
                    _lobbyHiderBotsText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (hiderBotCount > 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            _hasRenderedLobbySetup = true;
        }

        private static void RefreshSpectateButton()
        {
            if (_spectateButton == null)
            {
                return;
            }

            bool showSpectate = PropHuntState.IsInMatch &&
                                !PropHuntState.IsLocalParticipant &&
                                !PropHuntState.IsLocalSpectatingLateJoin;

            if (_hasRenderedSpectate && _lastRenderedShowSpectate == showSpectate)
            {
                return;
            }

            _hasRenderedSpectate = true;
            _lastRenderedShowSpectate = showSpectate;
            if (_spectateButton.gameObject.activeSelf != showSpectate)
            {
                _spectateButton.gameObject.SetActive(showSpectate);
            }

            _spectateButton.interactable = showSpectate;
        }

        private static void RefreshTab1RuleButtons(bool isAdmin)
        {
            ArenaWeatherPreset weather = PropHuntConfig.EffectiveWeatherPreset;
            PropTierFilter tierFilter = PropHuntConfig.EffectivePropTierFilter;
            int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            int seekersOverride = PropHuntConfig.EffectiveSeekerCountOverride;
            SeekerLoadoutMode loadoutMode = PropHuntConfig.EffectiveLoadoutMode;
            bool hiderJump = PropHuntConfig.EffectiveAllowHiderJump;
            bool hiderSprint = PropHuntConfig.EffectiveAllowHiderSprint;
            int huntSec = Mathf.RoundToInt(PropHuntConfig.EffectiveActiveHuntSeconds);
            int autoTauntSec = Mathf.RoundToInt(PropHuntConfig.EffectiveAutoTauntReminderSeconds);
            int whiffHp = Mathf.RoundToInt(PropHuntConfig.EffectiveWrongHitPenaltyHp);
            bool autoChain = PropHuntConfig.EffectiveAutoChainRounds;
            int rouletteSec = Mathf.RoundToInt(PropHuntConfig.EffectivePropRouletteIntervalSeconds);
            int mimicCount = PropHuntConfig.EffectiveDoppelgangerMimicCount;
            int decoyCharges = PropHuntConfig.EffectiveDecoyChargesPerRound;
            int smokeCharges = PropHuntConfig.EffectiveSmokeChargesPerRound;
            bool possessProp = PropHuntConfig.EffectivePossessPropMode;
            bool boobyTrap = PropHuntConfig.EffectiveBoobyTrapDecoys;
            int echoCdSec = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerEchoCooldownSeconds);
            bool ankleBiter = PropHuntConfig.EffectiveAnkleBiterEnabled;
            bool stormRing = PropHuntConfig.EffectiveOdinStormRingEnabled;
            bool odinRavens = PropHuntConfig.EffectiveOdinRavensEnabled;
            bool forsakenSurges = PropHuntConfig.EffectiveForsakenSurgesEnabled;
            bool portalsMead = PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled;

            if (!_hasRenderedRules || _lastRenderedWeather != weather)
            {
                _lastRenderedWeather = weather;
                if (_weatherRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Weather: ");
                    MenuSb.Append(GetWeatherName(weather));
                    _weatherRuleText.SetText(MenuSb.ToString());
                    _weatherRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (weather != ArenaWeatherPreset.ClearNoon ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedTierFilter != tierFilter)
            {
                _lastRenderedTierFilter = tierFilter;
                if (_tierFilterRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Prop Tiers: ");
                    MenuSb.Append(GetTierFilterName(tierFilter));
                    _tierFilterRuleText.SetText(MenuSb.ToString());
                    _tierFilterRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (tierFilter != PropTierFilter.All ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedMaxSwaps != maxSwaps)
            {
                _lastRenderedMaxSwaps = maxSwaps;
                if (_maxSwapsRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Disguise Swaps: ");
                    if (maxSwaps < 0)
                    {
                        MenuSb.Append("Unlimited");
                    }
                    else if (maxSwaps == 0)
                    {
                        MenuSb.Append("Locked");
                    }
                    else
                    {
                        MenuSb.Append(maxSwaps);
                    }

                    _maxSwapsRuleText.SetText(MenuSb.ToString());
                    _maxSwapsRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (maxSwaps >= 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedSeekersOverride != seekersOverride)
            {
                _lastRenderedSeekersOverride = seekersOverride;
                if (_seekersRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Seekers: ");
                    if (seekersOverride <= 0)
                    {
                        MenuSb.Append("Auto");
                    }
                    else
                    {
                        MenuSb.Append(seekersOverride);
                    }

                    _seekersRuleText.SetText(MenuSb.ToString());
                    _seekersRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (seekersOverride > 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedLoadoutMode != loadoutMode)
            {
                _lastRenderedLoadoutMode = loadoutMode;
                if (_loadoutModeRuleText.IsValid)
                {
                    bool isMatchKits = loadoutMode == SeekerLoadoutMode.MatchKitSelector;
                    _loadoutModeRuleText.SetText(isMatchKits
                        ? "Seeker Kits: Match Kits"
                        : "Seeker Kits: Survival Gear");
                    _loadoutModeRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (isMatchKits ? EnabledToggleTextColor : ActiveRuleTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedHiderJump != hiderJump)
            {
                _lastRenderedHiderJump = hiderJump;
                if (_hiderJumpRuleText.IsValid)
                {
                    _hiderJumpRuleText.SetText(hiderJump ? "Hider Jump: ON" : "Hider Jump: OFF");
                    _hiderJumpRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (hiderJump ? EnabledToggleTextColor : ActiveRuleTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedHiderSprint != hiderSprint)
            {
                _lastRenderedHiderSprint = hiderSprint;
                if (_hiderSprintRuleText.IsValid)
                {
                    _hiderSprintRuleText.SetText(hiderSprint ? "Hider Sprint: ON" : "Hider Sprint: OFF");
                    _hiderSprintRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (hiderSprint ? EnabledToggleTextColor : ActiveRuleTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedHuntSec != huntSec)
            {
                _lastRenderedHuntSec = huntSec;
                if (_huntTimerRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Hunt Timer: ");
                    MenuSb.Append(huntSec);
                    MenuSb.Append('s');
                    _huntTimerRuleText.SetText(MenuSb.ToString());
                    _huntTimerRuleText.SetColor(isAdmin ? DefaultButtonTextColor : DisabledButtonTextColor);
                }
            }

            if (!_hasRenderedRules || _lastRenderedAutoTauntSec != autoTauntSec)
            {
                _lastRenderedAutoTauntSec = autoTauntSec;
                if (_autoTauntRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Auto-Taunt: ");
                    if (autoTauntSec <= 0)
                    {
                        MenuSb.Append("Off");
                    }
                    else
                    {
                        MenuSb.Append(autoTauntSec);
                        MenuSb.Append('s');
                    }

                    _autoTauntRuleText.SetText(MenuSb.ToString());
                    _autoTauntRuleText.SetColor(isAdmin ? DefaultButtonTextColor : DisabledButtonTextColor);
                }
            }

            if (!_hasRenderedRules || _lastRenderedWhiffHp != whiffHp)
            {
                _lastRenderedWhiffHp = whiffHp;
                if (_whiffPenaltyRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Whiff Penalty: ");
                    MenuSb.Append(whiffHp);
                    MenuSb.Append(" HP");
                    _whiffPenaltyRuleText.SetText(MenuSb.ToString());
                    _whiffPenaltyRuleText.SetColor(isAdmin ? DefaultButtonTextColor : DisabledButtonTextColor);
                }
            }

            if (!_hasRenderedRules || _lastRenderedAutoChain != autoChain)
            {
                _lastRenderedAutoChain = autoChain;
                if (_autoChainRuleText.IsValid)
                {
                    _autoChainRuleText.SetText(autoChain ? "Auto-Chain: ON" : "Auto-Chain: OFF");
                    _autoChainRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (autoChain ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedRouletteSec != rouletteSec)
            {
                _lastRenderedRouletteSec = rouletteSec;
                if (_rouletteSecRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Roulette Sec: ");
                    MenuSb.Append(rouletteSec);
                    MenuSb.Append('s');
                    _rouletteSecRuleText.SetText(MenuSb.ToString());
                    _rouletteSecRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (rouletteSec != 30 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedMimicCount != mimicCount)
            {
                _lastRenderedMimicCount = mimicCount;
                if (_mimicsRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Doppelganger Mimics: ");
                    MenuSb.Append(mimicCount);
                    _mimicsRuleText.SetText(MenuSb.ToString());
                    _mimicsRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (mimicCount != 15 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedDecoyCharges != decoyCharges)
            {
                _lastRenderedDecoyCharges = decoyCharges;
                if (_decoyChargesRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Decoy Charges: ");
                    MenuSb.Append(decoyCharges);
                    _decoyChargesRuleText.SetText(MenuSb.ToString());
                    _decoyChargesRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (decoyCharges != 1 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedSmokeCharges != smokeCharges)
            {
                _lastRenderedSmokeCharges = smokeCharges;
                if (_smokeChargesRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Smoke Charges: ");
                    MenuSb.Append(smokeCharges);
                    _smokeChargesRuleText.SetText(MenuSb.ToString());
                    _smokeChargesRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (smokeCharges != 1 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedPossessProp != possessProp)
            {
                _lastRenderedPossessProp = possessProp;
                if (_possessPropRuleText.IsValid)
                {
                    _possessPropRuleText.SetText(possessProp ? "Possess Prop: ON" : "Possess Prop: OFF");
                    _possessPropRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (possessProp ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedBoobyTrap != boobyTrap)
            {
                _lastRenderedBoobyTrap = boobyTrap;
                if (_boobyTrapRuleText.IsValid)
                {
                    _boobyTrapRuleText.SetText(boobyTrap ? "Booby-Trap Decoys: ON" : "Booby-Trap Decoys: OFF");
                    _boobyTrapRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (boobyTrap ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedEchoCdSec != echoCdSec)
            {
                _lastRenderedEchoCdSec = echoCdSec;
                if (_echoCdRuleText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Echo Pulse CD: ");
                    if (echoCdSec <= 0)
                    {
                        MenuSb.Append("Off");
                    }
                    else
                    {
                        MenuSb.Append(echoCdSec);
                        MenuSb.Append('s');
                    }

                    _echoCdRuleText.SetText(MenuSb.ToString());
                    _echoCdRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (echoCdSec <= 0 ? ActiveRuleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedAnkleBiter != ankleBiter)
            {
                _lastRenderedAnkleBiter = ankleBiter;
                if (_ankleBiterRuleText.IsValid)
                {
                    _ankleBiterRuleText.SetText(ankleBiter ? "Ankle-Biter: ON" : "Ankle-Biter: OFF");
                    _ankleBiterRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (ankleBiter ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedStormRing != stormRing)
            {
                _lastRenderedStormRing = stormRing;
                if (_stormRingRuleText.IsValid)
                {
                    _stormRingRuleText.SetText(stormRing ? "Odin Storm Ring: ON" : "Odin Storm Ring: OFF");
                    _stormRingRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (stormRing ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedOdinRavens != odinRavens)
            {
                _lastRenderedOdinRavens = odinRavens;
                if (_odinRavensRuleText.IsValid)
                {
                    _odinRavensRuleText.SetText(odinRavens ? "Odin Ravens: ON" : "Odin Ravens: OFF");
                    _odinRavensRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (odinRavens ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedForsakenSurges != forsakenSurges)
            {
                _lastRenderedForsakenSurges = forsakenSurges;
                if (_forsakenSurgesRuleText.IsValid)
                {
                    _forsakenSurgesRuleText.SetText(forsakenSurges ? "Forsaken Surges: ON" : "Forsaken Surges: OFF");
                    _forsakenSurgesRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (forsakenSurges ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedPortalsMead != portalsMead)
            {
                _lastRenderedPortalsMead = portalsMead;
                if (_portalsMeadRuleText.IsValid)
                {
                    _portalsMeadRuleText.SetText(portalsMead ? "Portals & Mead: ON" : "Portals & Mead: OFF");
                    _portalsMeadRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (portalsMead ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            _hasRenderedRules = true;
        }

        private static void RefreshTab2GuideControls()
        {
            if (!_guideControlsBodyText.IsValid)
            {
                return;
            }

            KeyCode menuKey = PropHuntConfig.MenuKey != null ? PropHuntConfig.MenuKey.Value : KeyCode.F4;
            KeyCode scoreboardKey = PropHuntConfig.ScoreboardKey != null ? PropHuntConfig.ScoreboardKey.Value : KeyCode.F3;
            KeyCode disguiseKey = PropHuntConfig.DisguiseKey != null ? PropHuntConfig.DisguiseKey.Value : KeyCode.G;
            KeyCode rotLeftKey = PropHuntConfig.RotateLeftKey != null ? PropHuntConfig.RotateLeftKey.Value : KeyCode.Q;
            KeyCode rotRightKey = PropHuntConfig.RotateRightKey != null ? PropHuntConfig.RotateRightKey.Value : KeyCode.E;
            KeyCode lockKey = PropHuntConfig.LockPositionKey != null ? PropHuntConfig.LockPositionKey.Value : KeyCode.F;
            KeyCode tauntKey = PropHuntConfig.TauntKey != null ? PropHuntConfig.TauntKey.Value : KeyCode.T;
            KeyCode decoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
            KeyCode smokeKey = PropHuntConfig.SmokePuffKey != null ? PropHuntConfig.SmokePuffKey.Value : KeyCode.C;
            KeyCode reconKey = PropHuntConfig.ReconKey != null ? PropHuntConfig.ReconKey.Value : KeyCode.R;
            KeyCode tackleKey = PropHuntConfig.TackleKey != null ? PropHuntConfig.TackleKey.Value : KeyCode.K;
            KeyCode forsakenKey = PropHuntConfig.ForsakenSurgeKey != null ? PropHuntConfig.ForsakenSurgeKey.Value : KeyCode.U;

            if (_hasRenderedGuide &&
                _lastGuideMenuKey == menuKey &&
                _lastGuideScoreboardKey == scoreboardKey &&
                _lastGuideDisguiseKey == disguiseKey &&
                _lastGuideRotLeftKey == rotLeftKey &&
                _lastGuideRotRightKey == rotRightKey &&
                _lastGuideLockKey == lockKey &&
                _lastGuideTauntKey == tauntKey &&
                _lastGuideDecoyKey == decoyKey &&
                _lastGuideSmokeKey == smokeKey &&
                _lastGuideReconKey == reconKey &&
                _lastGuideTackleKey == tackleKey &&
                _lastGuideForsakenKey == forsakenKey)
            {
                return;
            }

            _hasRenderedGuide = true;
            _lastGuideMenuKey = menuKey;
            _lastGuideScoreboardKey = scoreboardKey;
            _lastGuideDisguiseKey = disguiseKey;
            _lastGuideRotLeftKey = rotLeftKey;
            _lastGuideRotRightKey = rotRightKey;
            _lastGuideLockKey = lockKey;
            _lastGuideTauntKey = tauntKey;
            _lastGuideDecoyKey = decoyKey;
            _lastGuideSmokeKey = smokeKey;
            _lastGuideReconKey = reconKey;
            _lastGuideTackleKey = tackleKey;
            _lastGuideForsakenKey = forsakenKey;

            GuideSb.Clear();
            GuideSb.Append('[');
            GuideSb.Append(menuKey);
            GuideSb.Append("] Toggle Menu  |  [");
            GuideSb.Append(scoreboardKey);
            GuideSb.AppendLine("] Hold Scoreboard  |  [1]-[3] Menu Tabs  |  [1]-[4] Pre-Hide Kits & Map Vote");

            GuideSb.Append("Hiders:  [");
            GuideSb.Append(disguiseKey);
            GuideSb.Append("] Copy/Possess Prop  |  [");
            GuideSb.Append(rotLeftKey);
            GuideSb.Append('/');
            GuideSb.Append(rotRightKey);
            GuideSb.Append("] Rotate  |  [");
            GuideSb.Append(lockKey);
            GuideSb.AppendLine("] Lock Position (Free Orbit Camera)");

            GuideSb.Append("Hider Abilities:  [");
            GuideSb.Append(tauntKey);
            GuideSb.Append("] Taunt (2x Hugin Bait)  |  [");
            GuideSb.Append(decoyKey);
            GuideSb.Append("] Decoy  |  [");
            GuideSb.Append(smokeKey);
            GuideSb.Append("] Smoke  |  [");
            GuideSb.Append(tackleKey);
            GuideSb.Append("] Tackle  |  [");
            GuideSb.Append(forsakenKey);
            GuideSb.AppendLine("] Forsaken Surge");

            GuideSb.Append("Seekers:  [1] Melee ([MMB] Special)  |  [2] Utility Gadget  |  [3] Lantern  |  [");
            GuideSb.Append(reconKey);
            GuideSb.AppendLine("] Echo Pulse Recon");

            GuideSb.Append("Spectators:  [LMB / RMB] Cycle Players  |  [WASD + Space / Ctrl] Free-Fly Camera");

            _guideControlsBodyText.SetText(GuideSb.ToString());
        }

        private static void ResetDirtyCaches()
        {
            _lastRenderedVoteVersion = -1;
            _lastRenderedActiveTab = -1;
            _hasRenderedAdminState = false;
            _hasRenderedLoadout = false;
            _lastRenderedLoadout = (SeekerLoadoutClass)(-1);
            _lastRenderedUtility = (SeekerUtilityType)(-1);
            _lastRenderedBaseMeleeDmg = -1;
            _lastRenderedBaseWhiff = -1;

            _hasRenderedLobbySetup = false;
            _lastRenderedSelectedMode = (MatchMode)(-1);
            _lastRenderedActivePreset = null;
            _lastRenderedLobbyArena = null;
            _lastRenderedBotCount = -1;
            _lastRenderedHiderBotCount = -1;
            _hasRenderedSpectate = false;
            _lastRenderedShowSpectate = false;

            _hasRenderedRules = false;
            _lastRenderedWeather = (ArenaWeatherPreset)(-1);
            _lastRenderedTierFilter = (PropTierFilter)(-1);
            _lastRenderedMaxSwaps = int.MinValue;
            _lastRenderedSeekersOverride = -1;
            _lastRenderedLoadoutMode = (SeekerLoadoutMode)(-1);
            _lastRenderedHuntSec = -1;
            _lastRenderedAutoTauntSec = -1;
            _lastRenderedWhiffHp = -1;
            _lastRenderedRouletteSec = -1;
            _lastRenderedMimicCount = -1;
            _lastRenderedDecoyCharges = -1;
            _lastRenderedSmokeCharges = -1;
            _lastRenderedEchoCdSec = -1;
            _lastRenderedAnkleBiter = false;
            _lastRenderedStormRing = false;
            _lastRenderedOdinRavens = false;
            _lastRenderedForsakenSurges = false;
            _lastRenderedPortalsMead = false;

            _hasRenderedGuide = false;
            _lastGuideMenuKey = KeyCode.None;
            _lastGuideScoreboardKey = KeyCode.None;
            _lastGuideDisguiseKey = KeyCode.None;
            _lastGuideRotLeftKey = KeyCode.None;
            _lastGuideRotRightKey = KeyCode.None;
            _lastGuideLockKey = KeyCode.None;
            _lastGuideTauntKey = KeyCode.None;
            _lastGuideDecoyKey = KeyCode.None;
            _lastGuideSmokeKey = KeyCode.None;
            _lastGuideReconKey = KeyCode.None;
            _lastGuideTackleKey = KeyCode.None;
            _lastGuideForsakenKey = KeyCode.None;

            _lastRenderedPhase = (PropHuntPhase)(-1);
            _lastRenderedArena = null;
            _lastRenderedHiders = -1;
            _lastRenderedSeekers = -1;
            _lastRenderedSubtitleMenuKey = KeyCode.None;
        }

        private static LabelRef CreateMenuLabel(
            string name,
            string text,
            Transform parent,
            Vector2 position,
            float width,
            float height,
            Font font,
            int fontSize,
            Color color,
            TextAnchor alignment,
            bool bestFit = false,
            int minFontSize = 10)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            GameObject go = GUIManager.Instance.CreateText(
                text,
                parent,
                center,
                center,
                position,
                font,
                fontSize,
                color,
                true,
                Color.black,
                width,
                height,
                false);

            if (go == null)
            {
                return default;
            }

            go.name = name;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.pivot = center;
                rt.anchoredPosition = position;
                rt.sizeDelta = new Vector2(width, height);
            }

            LabelRef labelRef = ExtractLabelRef(go);
            if (labelRef.UiText != null)
            {
                labelRef.UiText.alignment = alignment;
                labelRef.UiText.supportRichText = false;
                labelRef.UiText.raycastTarget = false;
                if (bestFit)
                {
                    labelRef.UiText.horizontalOverflow = HorizontalWrapMode.Wrap;
                    labelRef.UiText.verticalOverflow = VerticalWrapMode.Truncate;
                    labelRef.UiText.resizeTextForBestFit = true;
                    labelRef.UiText.resizeTextMinSize = minFontSize;
                    labelRef.UiText.resizeTextMaxSize = fontSize;
                }
            }
            else if (labelRef.TmpText != null)
            {
                labelRef.TmpText.alignment = alignment == TextAnchor.UpperLeft
                    ? TextAlignmentOptions.TopLeft
                    : (alignment == TextAnchor.MiddleLeft
                        ? TextAlignmentOptions.MidlineLeft
                        : TextAlignmentOptions.Center);
                labelRef.TmpText.richText = false;
                labelRef.TmpText.raycastTarget = false;
                if (bestFit)
                {
                    labelRef.TmpText.textWrappingMode = TextWrappingModes.Normal;
                    labelRef.TmpText.enableAutoSizing = true;
                    labelRef.TmpText.fontSizeMin = minFontSize;
                    labelRef.TmpText.fontSizeMax = fontSize;
                }
            }

            return labelRef;
        }

        private static Button CreateMenuButton(
            string name,
            string label,
            Transform parent,
            Vector2 position,
            float width,
            float height,
            int fontSize,
            Action onClick)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            GameObject go = GUIManager.Instance.CreateButton(
                label,
                parent,
                center,
                center,
                position,
                width,
                height);

            if (go == null)
            {
                return null;
            }

            go.name = name;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.pivot = center;
                rt.anchoredPosition = position;
                rt.sizeDelta = new Vector2(width, height);
            }

            LabelRef labelRef = ExtractLabelRef(go);
            if (labelRef.UiText != null)
            {
                labelRef.UiText.fontSize = fontSize;
                labelRef.UiText.resizeTextForBestFit = true;
                labelRef.UiText.resizeTextMinSize = 9;
                labelRef.UiText.resizeTextMaxSize = fontSize;
                labelRef.UiText.alignment = TextAnchor.MiddleCenter;
                labelRef.UiText.supportRichText = false;
            }
            else if (labelRef.TmpText != null)
            {
                labelRef.TmpText.fontSize = fontSize;
                labelRef.TmpText.enableAutoSizing = true;
                labelRef.TmpText.fontSizeMin = 9f;
                labelRef.TmpText.fontSizeMax = fontSize;
                labelRef.TmpText.alignment = TextAlignmentOptions.Center;
                labelRef.TmpText.richText = false;
            }

            Button btn = go.GetComponent<Button>();
            if (btn != null && onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            return btn;
        }

        private static LabelRef ExtractLabelRef(GameObject go)
        {
            if (go == null)
            {
                return default;
            }

            return new LabelRef
            {
                UiText = go.GetComponentInChildren<Text>(true),
                TmpText = go.GetComponentInChildren<TMP_Text>(true)
            };
        }

        private static bool IsTextInputBlocking()
        {
            return global::Console.IsVisible() ||
                   TextInput.IsVisible() ||
                   Menu.IsVisible() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static string GetCachedMenuKeyLabel(KeyCode current)
        {
            if (_cachedMenuKeyLabel == null || _cachedMenuKey != current)
            {
                _cachedMenuKey = current;
                _cachedMenuKeyLabel = current.ToString();
            }

            return _cachedMenuKeyLabel;
        }

        private static string GetPhaseDisplay(PropHuntPhase phase)
        {
            switch (phase)
            {
                case PropHuntPhase.PreHide:
                    return "Pre-Hide";
                case PropHuntPhase.ActiveHunt:
                    return "Active Hunt";
                case PropHuntPhase.RoundEnd:
                    return "Round End";
                case PropHuntPhase.Reset:
                    return "Resetting";
                default:
                    return "Lobby";
            }
        }

        private static string GetModeCommandToken(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.Infected:
                    return "infected";
                case MatchMode.PropRoulette:
                    return "proproulette";
                case MatchMode.Doppelganger:
                    return "doppelganger";
                case MatchMode.TagSwap:
                    return "tagswap";
                case MatchMode.FreezeTag:
                    return "freezetag";
                case MatchMode.HunterRevenge:
                    return "hunterrevenge";
                case MatchMode.StormRoyale:
                    return "stormroyale";
                case MatchMode.WispHunt:
                    return "wisphunt";
                default:
                    return "standard";
            }
        }

        private static bool TryParseNamedPreset(string presetName, out RulePreset preset)
        {
            preset = RulePreset.Classic;
            if (string.IsNullOrWhiteSpace(presetName))
            {
                return false;
            }

            string normalized = presetName.Replace(" ", string.Empty).Trim();
            if (string.Equals(normalized, "Classic", StringComparison.OrdinalIgnoreCase))
            {
                preset = RulePreset.Classic;
                return true;
            }

            if (string.Equals(normalized, "PartyChaos", StringComparison.OrdinalIgnoreCase))
            {
                preset = RulePreset.PartyChaos;
                return true;
            }

            if (string.Equals(normalized, "Hardcore", StringComparison.OrdinalIgnoreCase))
            {
                preset = RulePreset.Hardcore;
                return true;
            }

            if (string.Equals(normalized, "NightHunt", StringComparison.OrdinalIgnoreCase))
            {
                preset = RulePreset.NightHunt;
                return true;
            }

            if (string.Equals(normalized, "TinyTerror", StringComparison.OrdinalIgnoreCase))
            {
                preset = RulePreset.TinyTerror;
                return true;
            }

            return false;
        }

        private static string GetPresetCommandToken(RulePreset preset)
        {
            switch (preset)
            {
                case RulePreset.PartyChaos:
                    return "partychaos";
                case RulePreset.Hardcore:
                    return "hardcore";
                case RulePreset.NightHunt:
                    return "nighthunt";
                case RulePreset.TinyTerror:
                    return "tinyterror";
                default:
                    return "classic";
            }
        }

        private static string GetWeatherName(ArenaWeatherPreset weather)
        {
            switch (weather)
            {
                case ArenaWeatherPreset.GoldenSunset:
                    return "GoldenSunset";
                case ArenaWeatherPreset.MidnightTorchlight:
                    return "MidnightTorchlight";
                case ArenaWeatherPreset.MistyFog:
                    return "MistyFog";
                case ArenaWeatherPreset.Thunderstorm:
                    return "Thunderstorm";
                case ArenaWeatherPreset.Blizzard:
                    return "Blizzard";
                default:
                    return "ClearNoon";
            }
        }

        private static string GetTierFilterName(PropTierFilter filter)
        {
            switch (filter)
            {
                case PropTierFilter.SmallOnly:
                    return "SmallOnly";
                case PropTierFilter.MediumOnly:
                    return "MediumOnly";
                case PropTierFilter.LargeOnly:
                    return "LargeOnly";
                case PropTierFilter.SmallAndMedium:
                    return "SmallAndMedium";
                case PropTierFilter.MediumAndLarge:
                    return "MediumAndLarge";
                default:
                    return "All";
            }
        }
    }
}
