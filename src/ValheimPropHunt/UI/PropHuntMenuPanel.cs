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
            MatchMode.FreezeTag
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
        private static readonly int[] HuntTimerPresets = { 120, 180, 240, 300, 360 };
        private static readonly int[] AutoTauntPresets = { 0, 30, 45, 60, 90 };
        private static readonly int[] WhiffPenaltyPresets = { 0, 3, 5, 8, 10 };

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
        private static int _selectedPresetIndex;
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

        private static LabelRef _statusSubtitleText;
        private static LabelRef _tab0ButtonText;
        private static LabelRef _tab1ButtonText;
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

        // Tab 0 — Admin Match Setup & Actions
        private static LabelRef _lobbyModeText;
        private static LabelRef _lobbyPresetText;
        private static LabelRef _lobbyArenaText;
        private static readonly List<Button> AdminButtons = new List<Button>(24);
        private static readonly List<LabelRef> AdminActionStaticLabels = new List<LabelRef>(8);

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

        private static readonly List<string> VoteOptions = new List<string>(MaxVoteSlots);
        private static readonly List<int> VoteCounts = new List<int>(MaxVoteSlots);
        private static int _localSelectedVoteIndex = -1;
        private static int _voteStateVersion;

        // Reusable StringBuilders (zero GC per frame when clean)
        private static readonly StringBuilder InlineBannerSb = new StringBuilder(192);
        private static readonly StringBuilder MenuSb = new StringBuilder(192);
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
        private static int _lastRenderedPresetIndex = -1;
        private static string _lastRenderedLobbyArena;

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
                if (_isOpen && currentPhase != PropHuntPhase.RoundEnd)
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
            }
            else
            {
                if (!textBlocked && menuKey != KeyCode.None && Input.GetKeyDown(menuKey))
                {
                    OpenMenu();
                }
            }

            // Seeker Pre-Hide blindfold hotkeys [1]..[4] to hot-swap weapon kit immediately.
            if (currentPhase == PropHuntPhase.PreHide &&
                !textBlocked &&
                PropHuntState.GetRole(Player.m_localPlayer) == PlayerRole.Seeker)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    SelectLoadout(SeekerLoadoutClass.ScoutBlade);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    SelectLoadout(SeekerLoadoutClass.WardenSword);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha3))
                {
                    SelectLoadout(SeekerLoadoutClass.BreakerMace);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha4))
                {
                    SelectLoadout(SeekerLoadoutClass.SweeperPolearm);
                }
            }

            // Quick map vote hotkeys [1]..[4] during RoundEnd work even when the F4 menu is closed.
            if (currentPhase == PropHuntPhase.RoundEnd &&
                VoteOptions.Count > 0 &&
                !textBlocked)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) && VoteOptions.Count >= 1)
                {
                    SelectMapVote(0);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2) && VoteOptions.Count >= 2)
                {
                    SelectMapVote(1);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha3) && VoteOptions.Count >= 3)
                {
                    SelectMapVote(2);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha4) && VoteOptions.Count >= 4)
                {
                    SelectMapVote(3);
                }
            }

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshDynamicLabels(force: false);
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
            int clamped = tabIndex == 1 ? 1 : 0;
            _activeTab = clamped;
            ApplyActiveTabVisibility(force: true);
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshDynamicLabels(force: false);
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
                680f,
                580f,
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
                new Vector2(-22f, 256f),
                540f,
                28f,
                font,
                18,
                HeaderGoldColor,
                TextAnchor.MiddleCenter);

            CreateMenuButton(
                "CloseButton",
                "X",
                _panelObj.transform,
                new Vector2(294f, 256f),
                36f,
                28f,
                15,
                CloseMenu);

            _statusSubtitleText = CreateMenuLabel(
                "StatusSubtitle",
                string.Empty,
                _panelObj.transform,
                new Vector2(0f, 230f),
                620f,
                20f,
                font,
                12,
                SubtitleColor,
                TextAnchor.MiddleCenter);

            // Tab Switcher (always interactive)
            Button tab0Btn = CreateMenuButton(
                "TabPlayLoadoutButton",
                "[1] Play & Loadout",
                _panelObj.transform,
                new Vector2(-158f, 198f),
                304f,
                30f,
                14,
                () => SetActiveTab(0));
            _tab0ButtonText = ExtractLabelRef(tab0Btn != null ? tab0Btn.gameObject : null);

            Button tab1Btn = CreateMenuButton(
                "TabRulesMutatorsButton",
                "[2] Rules & Mutators",
                _panelObj.transform,
                new Vector2(158f, 198f),
                304f,
                30f,
                14,
                () => SetActiveTab(1));
            _tab1ButtonText = ExtractLabelRef(tab1Btn != null ? tab1Btn.gameObject : null);

            // Tab containers created via new GameObject (zero Object.Instantiate)
            _tab0Obj = CreateTabContainer("Tab0PlayLoadout", _panelObj.transform);
            _tab1Obj = CreateTabContainer("Tab1RulesMutators", _panelObj.transform);

            BuildTab0Gui(font);
            BuildTab1Gui(font);

            CreateMenuLabel(
                "FooterHint",
                "Host/admin rules are validated by server authority and synced to all players.",
                _panelObj.transform,
                new Vector2(0f, -258f),
                620f,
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
            rt.sizeDelta = new Vector2(680f, 580f);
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
                new Vector2(0f, 166f),
                616f,
                20f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Vector2[] kitPositions =
            {
                new Vector2(-157f, 134f),
                new Vector2(157f, 134f),
                new Vector2(-157f, 94f),
                new Vector2(157f, 94f)
            };

            for (int i = 0; i < KitCount; i++)
            {
                SeekerLoadoutClass capturedClass = AllLoadoutClasses[i];
                Button btn = CreateMenuButton(
                    $"SeekerKitButton_{i + 1}",
                    string.Empty,
                    root,
                    kitPositions[i],
                    302f,
                    34f,
                    13,
                    () => SelectLoadout(capturedClass));
                KitButtons[i] = btn;
                KitButtonTexts[i] = ExtractLabelRef(btn != null ? btn.gameObject : null);
            }

            _utilityButton = CreateMenuButton(
                "SeekerUtilityButton",
                "Utility: Frost Tag Bow (12s)",
                root,
                new Vector2(0f, 54f),
                616f,
                32f,
                13,
                OnToggleUtilityClicked);
            _utilityButtonText = ExtractLabelRef(_utilityButton != null ? _utilityButton.gameObject : null);

            // Section 2 — End-of-Round Map Vote (always interactive when vote active)
            CreateMenuLabel(
                "MapVoteSectionHeader",
                "NEXT MAP VOTE  (Hotkeys [1]-[4] during Round End)",
                root,
                new Vector2(0f, 20f),
                616f,
                20f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Vector2[] votePositions =
            {
                new Vector2(-157f, -10f),
                new Vector2(157f, -10f),
                new Vector2(-157f, -46f),
                new Vector2(157f, -46f)
            };

            for (int i = 0; i < MaxVoteSlots; i++)
            {
                int capturedIndex = i;
                Button btn = CreateMenuButton(
                    $"MapVoteButton_{i + 1}",
                    $"[{i + 1}] —",
                    root,
                    votePositions[i],
                    302f,
                    32f,
                    13,
                    () => SelectMapVote(capturedIndex));

                VoteButtons[i] = btn;
                VoteButtonTexts[i] = ExtractLabelRef(btn != null ? btn.gameObject : null);
            }

            // Section 3 — Lobby Match Setup & Quick Actions (admin-gated)
            _tab0SetupHeaderText = CreateMenuLabel(
                "LobbySetupSectionHeader",
                "LOBBY MATCH SETUP & QUICK ACTIONS",
                root,
                new Vector2(0f, -82f),
                616f,
                20f,
                font,
                13,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            Button modeBtn = CreateAdminButton(
                "LobbyModeButton",
                "Mode: Standard",
                root,
                new Vector2(-209f, -114f),
                198f,
                32f,
                13,
                OnCycleMatchModeClicked,
                trackStaticLabel: false);
            _lobbyModeText = ExtractLabelRef(modeBtn != null ? modeBtn.gameObject : null);

            Button presetBtn = CreateAdminButton(
                "LobbyPresetButton",
                "Preset: Classic",
                root,
                new Vector2(0f, -114f),
                198f,
                32f,
                13,
                OnCycleRulePresetClicked,
                trackStaticLabel: false);
            _lobbyPresetText = ExtractLabelRef(presetBtn != null ? presetBtn.gameObject : null);

            Button arenaBtn = CreateAdminButton(
                "LobbyArenaButton",
                "Arena: Auto-Rotation",
                root,
                new Vector2(209f, -114f),
                198f,
                32f,
                13,
                OnCycleLobbyArenaClicked,
                trackStaticLabel: false);
            _lobbyArenaText = ExtractLabelRef(arenaBtn != null ? arenaBtn.gameObject : null);

            CreateAdminButton(
                "ActionStartMatchButton",
                "Start Match",
                root,
                new Vector2(-209f, -154f),
                198f,
                34f,
                14,
                OnStartMatchClicked,
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionPracticeHiderButton",
                "Practice Hider",
                root,
                new Vector2(0f, -154f),
                198f,
                34f,
                14,
                () => RequestHostCommand("practice hider", closeAfter: true),
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionPracticeSeekerButton",
                "Practice Seeker",
                root,
                new Vector2(209f, -154f),
                198f,
                34f,
                14,
                () => RequestHostCommand("practice seeker", closeAfter: true),
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionCaptureBaseButton",
                "Capture Base (28m)",
                root,
                new Vector2(-157f, -194f),
                302f,
                34f,
                14,
                () => RequestHostCommand("capture 28 CapturedBase", closeAfter: true),
                trackStaticLabel: true);

            CreateAdminButton(
                "ActionStopMatchButton",
                "Stop Match",
                root,
                new Vector2(157f, -194f),
                302f,
                34f,
                14,
                () => RequestHostCommand("stop", closeAfter: true),
                trackStaticLabel: true);
        }

        private static void BuildTab1Gui(Font font)
        {
            Transform root = _tab1Obj.transform;

            _tab1RulesHeaderText = CreateMenuLabel(
                "RulesTabSectionHeader",
                "SERVER RULES & MUTATORS  (Click to cycle & sync)",
                root,
                new Vector2(0f, 164f),
                616f,
                22f,
                font,
                14,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            // Row 1
            Button weatherBtn = CreateAdminButton(
                "RuleWeatherButton",
                "Weather: ClearNoon",
                root,
                new Vector2(-157f, 122f),
                302f,
                36f,
                13,
                OnCycleWeatherClicked,
                trackStaticLabel: false);
            _weatherRuleText = ExtractLabelRef(weatherBtn != null ? weatherBtn.gameObject : null);

            Button tierFilterBtn = CreateAdminButton(
                "RuleTierFilterButton",
                "Prop Tiers: All",
                root,
                new Vector2(157f, 122f),
                302f,
                36f,
                13,
                OnCycleTierFilterClicked,
                trackStaticLabel: false);
            _tierFilterRuleText = ExtractLabelRef(tierFilterBtn != null ? tierFilterBtn.gameObject : null);

            // Row 2
            Button maxSwapsBtn = CreateAdminButton(
                "RuleMaxSwapsButton",
                "Disguise Swaps: Unlimited",
                root,
                new Vector2(-157f, 76f),
                302f,
                36f,
                13,
                OnCycleDisguiseSwapsClicked,
                trackStaticLabel: false);
            _maxSwapsRuleText = ExtractLabelRef(maxSwapsBtn != null ? maxSwapsBtn.gameObject : null);

            Button seekersBtn = CreateAdminButton(
                "RuleSeekersButton",
                "Seekers: Auto",
                root,
                new Vector2(157f, 76f),
                302f,
                36f,
                13,
                OnCycleSeekersOverrideClicked,
                trackStaticLabel: false);
            _seekersRuleText = ExtractLabelRef(seekersBtn != null ? seekersBtn.gameObject : null);

            // Row 3
            Button loadoutModeBtn = CreateAdminButton(
                "RuleLoadoutModeButton",
                "Seeker Kits: Match Kits",
                root,
                new Vector2(-157f, 30f),
                302f,
                36f,
                13,
                OnToggleLoadoutModeClicked,
                trackStaticLabel: false);
            _loadoutModeRuleText = ExtractLabelRef(loadoutModeBtn != null ? loadoutModeBtn.gameObject : null);

            Button huntBtn = CreateAdminButton(
                "RuleHuntTimerButton",
                "Hunt Timer: 240s",
                root,
                new Vector2(157f, 30f),
                302f,
                36f,
                13,
                OnCycleHuntTimerClicked,
                trackStaticLabel: false);
            _huntTimerRuleText = ExtractLabelRef(huntBtn != null ? huntBtn.gameObject : null);

            // Row 4
            Button hiderJumpBtn = CreateAdminButton(
                "RuleHiderJumpButton",
                "Hider Jump: ON",
                root,
                new Vector2(-157f, -16f),
                302f,
                36f,
                13,
                () => RequestHostCommand("set hiderjump toggle", closeAfter: false),
                trackStaticLabel: false);
            _hiderJumpRuleText = ExtractLabelRef(hiderJumpBtn != null ? hiderJumpBtn.gameObject : null);

            Button hiderSprintBtn = CreateAdminButton(
                "RuleHiderSprintButton",
                "Hider Sprint: ON",
                root,
                new Vector2(157f, -16f),
                302f,
                36f,
                13,
                () => RequestHostCommand("set hidersprint toggle", closeAfter: false),
                trackStaticLabel: false);
            _hiderSprintRuleText = ExtractLabelRef(hiderSprintBtn != null ? hiderSprintBtn.gameObject : null);

            // Row 5
            Button autoTauntBtn = CreateAdminButton(
                "RuleAutoTauntButton",
                "Auto-Taunt: 60s",
                root,
                new Vector2(-157f, -62f),
                302f,
                36f,
                13,
                OnCycleAutoTauntClicked,
                trackStaticLabel: false);
            _autoTauntRuleText = ExtractLabelRef(autoTauntBtn != null ? autoTauntBtn.gameObject : null);

            Button whiffBtn = CreateAdminButton(
                "RuleWhiffPenaltyButton",
                "Whiff Penalty: 5 HP",
                root,
                new Vector2(157f, -62f),
                302f,
                36f,
                13,
                OnCycleWhiffPenaltyClicked,
                trackStaticLabel: false);
            _whiffPenaltyRuleText = ExtractLabelRef(whiffBtn != null ? whiffBtn.gameObject : null);

            // Row 6
            Button autoChainBtn = CreateAdminButton(
                "RuleAutoChainButton",
                "Auto-Chain: OFF",
                root,
                new Vector2(-157f, -108f),
                302f,
                36f,
                13,
                () => RequestHostCommand("set autochain toggle", closeAfter: false),
                trackStaticLabel: false);
            _autoChainRuleText = ExtractLabelRef(autoChainBtn != null ? autoChainBtn.gameObject : null);

            CreateAdminButton(
                "RuleReloadCfgButton",
                "Reload .cfg",
                root,
                new Vector2(157f, -108f),
                302f,
                36f,
                13,
                () => RequestHostCommand("reload", closeAfter: false),
                trackStaticLabel: true);

            CreateMenuLabel(
                "RulesTabInfoNote",
                "Live rule changes sync immediately to all connected players.\nClient keybinds and Seeker Weapon Kits remain customizable per player.",
                root,
                new Vector2(0f, -172f),
                616f,
                42f,
                font,
                12,
                FooterColor,
                TextAnchor.MiddleCenter);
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
            _statusSubtitleText = default;
            _tab0ButtonText = default;
            _tab1ButtonText = default;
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
            _selectedPresetIndex = (_selectedPresetIndex + 1) % RulePresetCycle.Length;
            RulePreset preset = RulePresetCycle[_selectedPresetIndex];
            RequestHostCommand($"preset {GetPresetCommandToken(preset)}", closeAfter: false);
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
            }
            else
            {
                RefreshTab1RuleButtons(isAdmin);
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

            if (_tab0Obj != null && _tab0Obj.activeSelf != tab0)
            {
                _tab0Obj.SetActive(tab0);
            }

            if (_tab1Obj != null && _tab1Obj.activeSelf == tab0)
            {
                _tab1Obj.SetActive(!tab0);
            }

            if (_tab0ButtonText.IsValid)
            {
                _tab0ButtonText.SetText(tab0 ? "* [1] Play & Loadout" : "[1] Play & Loadout");
                _tab0ButtonText.SetColor(tab0 ? SelectedGoldTextColor : DefaultButtonTextColor);
            }

            if (_tab1ButtonText.IsValid)
            {
                _tab1ButtonText.SetText(!tab0 ? "* [2] Rules & Mutators" : "[2] Rules & Mutators");
                _tab1ButtonText.SetColor(!tab0 ? SelectedGoldTextColor : DefaultButtonTextColor);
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
                    int dmg = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleDamage(stats.PrimaryDamage, baseMeleeDmg));
                    int whiff = Mathf.RoundToInt(SeekerWeaponCatalog.ScaleWhiffPenalty(stats.BaseWhiffPenaltyHp, baseWhiffHp));
                    bool selected = cls == activeLoadout;

                    MenuSb.Clear();
                    if (selected)
                    {
                        MenuSb.Append("* ");
                    }

                    MenuSb.Append(stats.DisplayName);
                    MenuSb.Append(" (");
                    MenuSb.Append(dmg);
                    MenuSb.Append(" dmg / -");
                    MenuSb.Append(whiff);
                    MenuSb.Append(" HP)");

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
                    MenuSb.Append("Utility: ");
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
            string lobbyArena = PropHuntState.LobbySelectedArena ?? string.Empty;

            if (!_hasRenderedLobbySetup || _lastRenderedSelectedMode != selectedMode)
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

            if (!_hasRenderedLobbySetup || _lastRenderedPresetIndex != _selectedPresetIndex)
            {
                _lastRenderedPresetIndex = _selectedPresetIndex;
                if (_lobbyPresetText.IsValid)
                {
                    RulePreset preset = RulePresetCycle[_selectedPresetIndex % RulePresetCycle.Length];
                    MenuSb.Clear();
                    MenuSb.Append("Preset: ");
                    MenuSb.Append(GetPresetDisplayName(preset));
                    _lobbyPresetText.SetText(MenuSb.ToString());
                    _lobbyPresetText.SetColor(isAdmin ? DefaultButtonTextColor : DisabledButtonTextColor);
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

            _hasRenderedLobbySetup = true;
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

            _hasRenderedRules = true;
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
            _lastRenderedPresetIndex = -1;
            _lastRenderedLobbyArena = null;

            _hasRenderedRules = false;
            _lastRenderedWeather = (ArenaWeatherPreset)(-1);
            _lastRenderedTierFilter = (PropTierFilter)(-1);
            _lastRenderedMaxSwaps = int.MinValue;
            _lastRenderedSeekersOverride = -1;
            _lastRenderedLoadoutMode = (SeekerLoadoutMode)(-1);
            _lastRenderedHuntSec = -1;
            _lastRenderedAutoTauntSec = -1;
            _lastRenderedWhiffHp = -1;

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
            TextAnchor alignment)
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
            }
            else if (labelRef.TmpText != null)
            {
                labelRef.TmpText.alignment = alignment == TextAnchor.MiddleLeft
                    ? TextAlignmentOptions.MidlineLeft
                    : TextAlignmentOptions.Center;
                labelRef.TmpText.richText = false;
                labelRef.TmpText.raycastTarget = false;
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
                labelRef.UiText.resizeTextMinSize = 10;
                labelRef.UiText.resizeTextMaxSize = fontSize;
                labelRef.UiText.alignment = TextAnchor.MiddleCenter;
                labelRef.UiText.supportRichText = false;
            }
            else if (labelRef.TmpText != null)
            {
                labelRef.TmpText.fontSize = fontSize;
                labelRef.TmpText.enableAutoSizing = true;
                labelRef.TmpText.fontSizeMin = 10f;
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
                default:
                    return "standard";
            }
        }

        private static string GetPresetDisplayName(RulePreset preset)
        {
            switch (preset)
            {
                case RulePreset.PartyChaos:
                    return "PartyChaos";
                case RulePreset.Hardcore:
                    return "Hardcore";
                case RulePreset.NightHunt:
                    return "NightHunt";
                case RulePreset.TinyTerror:
                    return "TinyTerror";
                default:
                    return "Classic";
            }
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
