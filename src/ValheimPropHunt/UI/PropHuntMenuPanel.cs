using System;
using System.Collections.Generic;
using System.Globalization;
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
        private const float VenueReadinessProbeIntervalSec = 2.0f;
        private const string DefaultCustomProfileName = "PartyCustom";

        private static readonly string[] DefaultProfileSlots =
        {
            "PartyCustom",
            "Tournament",
            "ChaosNight",
            "StealthPro"
        };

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
            MatchMode.WispHunt,
            MatchMode.GuessWho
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

        private static readonly string[] PlacementModeCycle =
        {
            "Grounded",
            "OpenWorld",
            "SkyPlatform"
        };

        private static readonly int[] DisguiseSwapPresets = { -1, 0, 1, 2, 3, 5, 10 };
        private static readonly int[] SeekerCountPresets = { 0, 1, 2, 3, 4, 5, 6 };
        private static readonly int[] BotSeekerCountPresets = { 0, 1, 2, 3, 4 };
        private static readonly int[] BotHiderCountPresets = { 0, 1, 2, 3, 4, 5, 6 };
        private static readonly int[] PreHideSecPresets = { 10, 15, 20, 25, 30, 35, 45, 60, 90 };
        private static readonly int[] HuntTimerPresets = { 120, 180, 240, 300, 360, 480 };
        private static readonly int[] SmallHpPresets = { 30, 40, 50, 60, 75, 90, 100 };
        private static readonly int[] MediumHpPresets = { 60, 80, 100, 120, 140, 160 };
        private static readonly int[] LargeHpPresets = { 100, 125, 150, 175, 200, 250 };
        private static readonly int[] SeekerDmgPresets = { 20, 25, 30, 35, 45, 60, 75 };
        private static readonly float[] MaxHiderSpeedPresets = { 1.05f, 1.20f, 1.35f, 1.55f, 1.75f, 2.00f, 2.25f, 2.50f };
        private static readonly int[] AutoTauntPresets = { 0, 30, 45, 60, 90, 120 };
        private static readonly int[] WhiffPenaltyPresets = { 0, 3, 5, 8, 10, 15 };
        private static readonly int[] RouletteSecPresets = { 15, 20, 30, 45, 60 };
        private static readonly int[] MimicCountPresets = { 6, 10, 15, 20, 25, 30 };
        private static readonly int[] GuessWhoNpcPresets = { 24, 26, 28, 30, 32, 34, 36 };
        private static readonly int[] ChargeCountPresets = { 0, 1, 2, 3, 4, 5 };
        private static readonly int[] EchoCooldownPresets = { 0, 15, 20, 25, 30, 45, 60 };

        // High-Contrast Obsidian-Oak palette (#0D0906 @ 0.985f, #16100B wells, #A67C37 bronze, #FFE082 gold)
        private static readonly Color WoodPanelBgColor = new Color(13f / 255f, 9f / 255f, 6f / 255f, 0.985f);
        private static readonly Color CardDarkOakBgColor = new Color(22f / 255f, 16f / 255f, 11f / 255f, 0.98f);
        private static readonly Color HammeredGoldColor = new Color(1.0f, 224f / 255f, 130f / 255f, 1.0f);
        private static readonly Color HammeredGoldBorderColor = new Color(166f / 255f, 124f / 255f, 55f / 255f, 0.96f);
        private static readonly Color HighlightGoldColor = new Color(1.0f, 224f / 255f, 130f / 255f, 1.0f);
        private static readonly Color WarmParchmentColor = new Color(1.0f, 253f / 255f, 247f / 255f, 1.0f);
        private static readonly Color CrispSubtextColor = new Color(234f / 255f, 219f / 255f, 192f / 255f, 1.0f);

        private static readonly Color ButtonOakNormalColor = new Color(34f / 255f, 24f / 255f, 17f / 255f, 0.98f);
        private static readonly Color ButtonOakHighlightColor = new Color(56f / 255f, 38f / 255f, 22f / 255f, 1.0f);
        private static readonly Color ButtonOakPressedColor = new Color(76f / 255f, 52f / 255f, 29f / 255f, 1.0f);
        private static readonly Color ButtonOakDisabledColor = new Color(20f / 255f, 17f / 255f, 14f / 255f, 0.92f);

        // Saturated CTA button accents (with bold #FFFFFF text)
        private static readonly Color AccentGoldNormalColor = new Color(201f / 255f, 131f / 255f, 26f / 255f, 1.0f);
        private static readonly Color AccentGoldHighlightColor = new Color(224f / 255f, 152f / 255f, 38f / 255f, 1.0f);
        private static readonly Color AccentGoldPressedColor = new Color(172f / 255f, 108f / 255f, 18f / 255f, 1.0f);

        private static readonly Color AccentGreenNormalColor = new Color(27f / 255f, 115f / 255f, 62f / 255f, 1.0f);
        private static readonly Color AccentGreenHighlightColor = new Color(36f / 255f, 142f / 255f, 78f / 255f, 1.0f);
        private static readonly Color AccentGreenPressedColor = new Color(20f / 255f, 92f / 255f, 48f / 255f, 1.0f);

        private static readonly Color AccentRedNormalColor = new Color(150f / 255f, 36f / 255f, 36f / 255f, 1.0f);
        private static readonly Color AccentRedHighlightColor = new Color(180f / 255f, 48f / 255f, 48f / 255f, 1.0f);
        private static readonly Color AccentRedPressedColor = new Color(122f / 255f, 26f / 255f, 26f / 255f, 1.0f);

        private static readonly Color HeaderGoldColor = HighlightGoldColor;
        private static readonly Color SectionGoldColor = HighlightGoldColor;
        private static readonly Color SubtitleColor = CrispSubtextColor;
        private static readonly Color FooterColor = new Color(234f / 255f, 219f / 255f, 192f / 255f, 0.92f);
        private static readonly Color DefaultButtonTextColor = WarmParchmentColor;
        private static readonly Color SelectedGoldTextColor = HighlightGoldColor;
        private static readonly Color DisabledButtonTextColor = new Color(0.54f, 0.49f, 0.43f, 0.85f);
        private static readonly Color ActiveRuleTextColor = HighlightGoldColor;
        private static readonly Color EnabledToggleTextColor = new Color(0.56f, 0.96f, 0.58f, 1f);
        private static readonly Color AdminNoteColor = new Color(1.0f, 0.82f, 0.46f, 0.98f);
        private static readonly Color StepperBgColor = CardDarkOakBgColor;
        private static readonly Color ScrollBgColor = CardDarkOakBgColor;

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

        private struct StepperControl
        {
            public Button MinusButton;
            public Button PlusButton;
            public LabelRef ValueLabel;
            public LabelRef MinusLabel;
            public LabelRef PlusLabel;
        }

        private static GameObject _panelObj;
        private static GameObject _tab0Obj;
        private static GameObject _tab1Obj;
        private static GameObject _tab2Obj;
        private static ScrollRect _tab1ScrollRect;

        private static LabelRef _statusSubtitleText;
        private static LabelRef _tab0ButtonText;
        private static LabelRef _tab1ButtonText;
        private static LabelRef _tab2ButtonText;
        private static LabelRef _tab0SetupHeaderText;
        private static LabelRef _tab1RulesHeaderText;

        // Tab 0 — Client Loadout & Utility (always interactive)
        private static readonly Button[] KitButtons = new Button[KitCount];
        private static readonly LabelRef[] KitButtonTexts = new LabelRef[KitCount];
        private static readonly Image[] KitIconImages = new Image[KitCount];
        private static Button _utilityButton;
        private static LabelRef _utilityButtonText;
        private static Image _utilityIconImage;

        // Tab 0 — Map Vote (always interactive when vote active)
        private static readonly Button[] VoteButtons = new Button[MaxVoteSlots];
        private static readonly LabelRef[] VoteButtonTexts = new LabelRef[MaxVoteSlots];

        // Tab 0 — Admin Match Setup & Actions + Late-Join Spectate
        private static StepperControl _lobbyModeStepper;
        private static Image _lobbyModeBadgeImage;
        private static StepperControl _lobbyPresetStepper;
        private static StepperControl _lobbyArenaStepper;
        private static StepperControl _lobbyBotsStepper;
        private static StepperControl _lobbyHiderBotsStepper;
        private static LabelRef _lobbyPlacementButtonText;
        private static LabelRef _lobbyDescriptionText;
        private static LabelRef _lobbyVenueReadinessText;
        private static Button _spectateButton;
        private static LabelRef _spectateButtonText;
        private static readonly List<Button> AdminButtons = new List<Button>(32);
        private static readonly List<LabelRef> AdminActionStaticLabels = new List<LabelRef>(16);

        // Tab 1 — Profile Bar & Admin Rules / Live Balance Studio
        private static StepperControl _profileStepper;
        private static readonly List<string> DiscoveredProfiles = new List<string>(16);
        private static IReadOnlyList<string> _lastObservedServerProfilesRef;
        private static int _selectedProfileIndex;
        private static int _profileListVersion;

        // Tab 1 — Numeric & Enum Steppers (non-wrapping [-]/[+])
        private static StepperControl _weatherStepper;
        private static StepperControl _tierFilterStepper;
        private static StepperControl _seekersStepper;
        private static StepperControl _maxSwapsStepper;
        private static StepperControl _preHideSecStepper;
        private static StepperControl _huntTimerStepper;
        private static StepperControl _smallHpStepper;
        private static StepperControl _mediumHpStepper;
        private static StepperControl _largeHpStepper;
        private static StepperControl _seekerDmgStepper;
        private static StepperControl _whiffPenaltyStepper;
        private static StepperControl _maxHiderSpeedStepper;
        private static StepperControl _autoTauntStepper;
        private static StepperControl _echoCdStepper;
        private static StepperControl _decoyChargesStepper;
        private static StepperControl _smokeChargesStepper;
        private static StepperControl _rouletteSecStepper;
        private static StepperControl _mimicsStepper;
        private static StepperControl _guessWhoNpcsStepper;

        // Tab 1 — Boolean / 2-State Toggles
        private static LabelRef _loadoutModeRuleText;
        private static LabelRef _hiderJumpRuleText;
        private static LabelRef _hiderSprintRuleText;
        private static LabelRef _autoChainRuleText;
        private static LabelRef _possessPropRuleText;
        private static LabelRef _boobyTrapRuleText;
        private static LabelRef _ankleBiterRuleText;
        private static LabelRef _stormRingRuleText;
        private static LabelRef _wisplightRuleText;
        private static LabelRef _odinRavensRuleText;
        private static LabelRef _forsakenSurgesRuleText;
        private static LabelRef _portalsMeadRuleText;
        private static LabelRef _weatherFootprintsRuleText;
        private static LabelRef _mirageDecoySwapRuleText;
        private static LabelRef _beehiveBoobyDecoysRuleText;
        private static LabelRef _wardBellRuleText;
        private static LabelRef _tacticalRadarRuleText;
        private static LabelRef _musicStingersRuleText;

        // Tab 2 — Guide & Live Controls
        private static LabelRef _guideModesBodyText;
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
        private static string _lastRenderedPlacementMode;
        private static int _lastRenderedBotCount = -1;
        private static int _lastRenderedHiderBotCount = -1;
        private static float _nextVenueReadinessProbeTime = float.NegativeInfinity;
        private static string _cachedProbeBiome = "Unknown";
        private static float _cachedProbeElevationY = float.NaN;
        private static bool _cachedProbeWardClear = true;
        private static string _cachedProbeVillageName = string.Empty;
        private static float _cachedProbeVillageDistMeters = -1f;
        private static string _lastRenderedVenueReadinessLine;
        private static bool _lastRenderedVenueWardClear = true;
        private static bool _hasRenderedSpectate;
        private static bool _lastRenderedShowSpectate;

        private static bool _hasRenderedRules;
        private static int _lastRenderedProfileVersion = -1;
        private static int _lastRenderedProfileIndex = -1;
        private static ArenaWeatherPreset _lastRenderedWeather = (ArenaWeatherPreset)(-1);
        private static PropTierFilter _lastRenderedTierFilter = (PropTierFilter)(-1);
        private static int _lastRenderedMaxSwaps = int.MinValue;
        private static int _lastRenderedSeekersOverride = -1;
        private static SeekerLoadoutMode _lastRenderedLoadoutMode = (SeekerLoadoutMode)(-1);
        private static bool _lastRenderedHiderJump;
        private static bool _lastRenderedHiderSprint;
        private static int _lastRenderedPreHideSec = -1;
        private static int _lastRenderedHuntSec = -1;
        private static int _lastRenderedSmallHp = -1;
        private static int _lastRenderedMediumHp = -1;
        private static int _lastRenderedLargeHp = -1;
        private static int _lastRenderedSeekerDmg = -1;
        private static int _lastRenderedMaxHiderSpeedHundredths = -1;
        private static int _lastRenderedAutoTauntSec = -1;
        private static int _lastRenderedWhiffHp = -1;
        private static bool _lastRenderedAutoChain;
        private static int _lastRenderedRouletteSec = -1;
        private static int _lastRenderedMimicCount = -1;
        private static int _lastRenderedGuessWhoNpcs = -1;
        private static int _lastRenderedDecoyCharges = -1;
        private static int _lastRenderedSmokeCharges = -1;
        private static bool _lastRenderedPossessProp;
        private static bool _lastRenderedBoobyTrap;
        private static int _lastRenderedEchoCdSec = -1;
        private static bool _lastRenderedAnkleBiter;
        private static bool _lastRenderedStormRing;
        private static bool _lastRenderedWisplightOverlay;
        private static bool _lastRenderedOdinRavens;
        private static bool _lastRenderedForsakenSurges;
        private static bool _lastRenderedPortalsMead;
        private static bool _lastRenderedWeatherFootprints;
        private static bool _lastRenderedMirageDecoySwap;
        private static KeyCode _lastRenderedMirageDecoyKey = KeyCode.None;
        private static bool _lastRenderedBeehiveBoobyDecoys;
        private static bool _lastRenderedWardBell;
        private static bool _lastRenderedTacticalRadar;
        private static bool _lastRenderedMusicStingers;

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
            if (_initialized || GUIManager.IsHeadless())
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

            DiscoveredProfiles.Clear();
            _lastObservedServerProfilesRef = null;
            _selectedProfileIndex = 0;
            _profileListVersion++;

            _cachedInlineBannerVersion = -1;
            _cachedInlineBannerLine = string.Empty;
            _nextVenueReadinessProbeTime = float.NegativeInfinity;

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
                if (Menu.IsVisible())
                {
                    CloseMenu();
                    return;
                }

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

            RefreshDiscoveredProfiles();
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
            if (clamped == 1)
            {
                RefreshDiscoveredProfiles();
            }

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
            if (GUIManager.IsHeadless())
            {
                return;
            }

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
                672f,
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

            // UI Skin B: Weathered Valheim Dark Oak main panel with Hammered Gold border
            Image panelBgImg = _panelObj.GetComponent<Image>();
            if (panelBgImg != null)
            {
                panelBgImg.sprite = null;
                panelBgImg.type = Image.Type.Simple;
                panelBgImg.color = WoodPanelBgColor;
                ApplyHammeredGoldOutline(_panelObj, HammeredGoldColor, new Vector2(2f, -2f));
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

            Button closeBtn = CreateMenuButton(
                "CloseButton",
                "X",
                _panelObj.transform,
                new Vector2(326f, 294f),
                36f,
                26f,
                15,
                CloseMenu);
            StyleAccentButton(closeBtn, AccentRedNormalColor, AccentRedHighlightColor, AccentRedPressedColor, HammeredGoldColor);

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

            // Hammered-gold decorative divider rule below header subtitle
            CreateGoldDivider("HeaderDividerRule", _panelObj.transform, new Vector2(0f, 255f), 680f);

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
                new Vector2(0f, -312f),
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
            rt.sizeDelta = new Vector2(740f, 672f);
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
                KitIconImages[i] = AttachLeadingButtonIcon(
                    btn != null ? btn.gameObject : null,
                    $"SeekerKitIcon_{i + 1}",
                    PropHuntIconAtlas.GetKitSprite(capturedClass),
                    iconSize: 28f,
                    leftPad: 6f,
                    shiftTextRightPx: 32f);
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
            _utilityIconImage = AttachLeadingButtonIcon(
                _utilityButton != null ? _utilityButton.gameObject : null,
                "SeekerUtilityIcon",
                PropHuntIconAtlas.GetUtilitySprite(PropHuntState.LocalSeekerUtility),
                iconSize: 24f,
                leftPad: 10f,
                shiftTextRightPx: 0f);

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

            // Section 3 — Grounded & Open-World Venues & Quick Actions (admin-gated)
            _tab0SetupHeaderText = CreateMenuLabel(
                "LobbySetupSectionHeader",
                "GROUNDED & OPEN-WORLD VENUES — MATCH SETUP",
                root,
                new Vector2(0f, -42f),
                680f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            _lobbyModeStepper = CreateStepperControl(
                "LobbyMode",
                "Mode: Standard",
                root,
                new Vector2(-230f, -72f),
                220f,
                28f,
                font,
                11,
                () => OnStepMatchModeClicked(-1),
                () => OnStepMatchModeClicked(1),
                buttonWidth: 26f);
            _lobbyModeBadgeImage = AttachStepperBadgeIcon(
                _lobbyModeStepper,
                "LobbyModeBadgeIcon",
                PropHuntIconAtlas.GetModeSprite(PropHuntConfig.EffectiveSelectedMatchMode),
                iconSize: 22f);

            _lobbyPresetStepper = CreateStepperControl(
                "LobbyPreset",
                "Preset: Classic",
                root,
                new Vector2(0f, -72f),
                220f,
                28f,
                font,
                11,
                () => OnStepRulePresetClicked(-1),
                () => OnStepRulePresetClicked(1),
                buttonWidth: 26f);

            _lobbyArenaStepper = CreateStepperControl(
                "LobbyArena",
                "Venue: Auto-Rotation",
                root,
                new Vector2(230f, -72f),
                220f,
                28f,
                font,
                11,
                () => OnStepLobbyArenaClicked(-1),
                () => OnStepLobbyArenaClicked(1),
                buttonWidth: 26f);

            _lobbyBotsStepper = CreateStepperControl(
                "LobbyBots",
                "Seeker Bots: 0",
                root,
                new Vector2(-230f, -104f),
                220f,
                28f,
                font,
                11,
                () => OnStepBotSeekersClicked(-1),
                () => OnStepBotSeekersClicked(1),
                buttonWidth: 26f);

            _lobbyHiderBotsStepper = CreateStepperControl(
                "LobbyHiderBots",
                "Hider Bots: 0",
                root,
                new Vector2(0f, -104f),
                220f,
                28f,
                font,
                11,
                () => OnStepBotHidersClicked(-1),
                () => OnStepBotHidersClicked(1),
                buttonWidth: 26f);

            Button placementBtn = CreateAdminButton(
                "LobbyPlacementModeButton",
                "Placement: Grounded",
                root,
                new Vector2(230f, -104f),
                220f,
                28f,
                11,
                OnCyclePlacementModeClicked,
                trackStaticLabel: false);
            _lobbyPlacementButtonText = ExtractLabelRef(placementBtn != null ? placementBtn.gameObject : null);

            _lobbyDescriptionText = CreateMenuLabel(
                "LobbyModePresetDescription",
                string.Empty,
                root,
                new Vector2(0f, -131f),
                680f,
                20f,
                font,
                11,
                SubtitleColor,
                TextAnchor.MiddleCenter,
                bestFit: true,
                minFontSize: 9);

            Button startMatchBtn = CreateAdminButton(
                "ActionStartMatchButton",
                "Start Match",
                root,
                new Vector2(-230f, -158f),
                220f,
                28f,
                13,
                OnStartMatchClicked,
                trackStaticLabel: true);
            StyleAccentButton(startMatchBtn, AccentGoldNormalColor, AccentGoldHighlightColor, AccentGoldPressedColor, HammeredGoldColor);

            Button practiceHiderBtn = CreateAdminButton(
                "ActionPracticeHiderButton",
                "Practice Hider",
                root,
                new Vector2(0f, -158f),
                220f,
                28f,
                13,
                OnPracticeHiderClicked,
                trackStaticLabel: true);
            StyleAccentButton(practiceHiderBtn, AccentGreenNormalColor, AccentGreenHighlightColor, AccentGreenPressedColor, HammeredGoldBorderColor);

            Button practiceSeekerBtn = CreateAdminButton(
                "ActionPracticeSeekerButton",
                "Practice Seeker",
                root,
                new Vector2(230f, -158f),
                220f,
                28f,
                13,
                OnPracticeSeekerClicked,
                trackStaticLabel: true);
            StyleAccentButton(practiceSeekerBtn, AccentGreenNormalColor, AccentGreenHighlightColor, AccentGreenPressedColor, HammeredGoldBorderColor);

            // Live 2.0s-cached biome, ward-clearance & nearest real Valheim village readiness strip
            var readinessBgGo = new GameObject("LobbyLiveVenueReadinessBadge", typeof(RectTransform), typeof(Image));
            readinessBgGo.transform.SetParent(root, false);
            RectTransform readinessRt = readinessBgGo.GetComponent<RectTransform>();
            readinessRt.anchorMin = new Vector2(0.5f, 0.5f);
            readinessRt.anchorMax = new Vector2(0.5f, 0.5f);
            readinessRt.pivot = new Vector2(0.5f, 0.5f);
            readinessRt.anchoredPosition = new Vector2(0f, -185f);
            readinessRt.sizeDelta = new Vector2(680f, 20f);
            Image readinessImg = readinessBgGo.GetComponent<Image>();
            readinessImg.color = StepperBgColor;
            readinessImg.raycastTarget = false;
            ApplyHammeredGoldOutline(readinessBgGo, HammeredGoldBorderColor, new Vector2(1.2f, -1.2f));

            _lobbyVenueReadinessText = CreateMenuLabel(
                "LobbyLiveVenueReadinessText",
                string.Empty,
                readinessBgGo.transform,
                Vector2.zero,
                668f,
                18f,
                font,
                11,
                EnabledToggleTextColor,
                TextAnchor.MiddleCenter,
                bestFit: true,
                minFontSize: 8);

            Button playRightHereBtn = CreateAdminButton(
                "ActionPlayRightHereButton",
                "Play Right Here (Open World)",
                root,
                new Vector2(-173f, -212f),
                334f,
                28f,
                13,
                OnPlayRightHereClicked,
                trackStaticLabel: true);
            StyleAccentButton(playRightHereBtn, AccentGoldNormalColor, AccentGoldHighlightColor, AccentGoldPressedColor, HammeredGoldColor);

            Button playRealVillageBtn = CreateAdminButton(
                "ActionPlayRealVillageButton",
                "Real Valheim Village",
                root,
                new Vector2(173f, -212f),
                334f,
                28f,
                13,
                OnPlayRealVillageClicked,
                trackStaticLabel: true);
            StyleAccentButton(playRealVillageBtn, AccentGoldNormalColor, AccentGoldHighlightColor, AccentGoldPressedColor, HammeredGoldColor);

            CreateAdminButton(
                "ActionCaptureBaseButton",
                "Capture Base (28m)",
                root,
                new Vector2(-173f, -244f),
                334f,
                26f,
                12,
                OnCaptureBaseClicked,
                trackStaticLabel: true);

            Button stopMatchBtn = CreateAdminButton(
                "ActionStopMatchButton",
                "Stop Match",
                root,
                new Vector2(173f, -244f),
                334f,
                26f,
                12,
                () => RequestHostCommand("stop", closeAfter: true),
                trackStaticLabel: true);
            StyleAccentButton(stopMatchBtn, AccentRedNormalColor, AccentRedHighlightColor, AccentRedPressedColor, HammeredGoldBorderColor);

            _spectateButton = CreateMenuButton(
                "ActionSpectateActiveRoundButton",
                "Spectate Active Round  (Join as Observer)",
                root,
                new Vector2(0f, -275f),
                680f,
                28f,
                13,
                OnSpectateActiveRoundClicked);
            StyleAccentButton(_spectateButton, AccentGreenNormalColor, AccentGreenHighlightColor, AccentGreenPressedColor, HammeredGoldColor);
            _spectateButtonText = ExtractLabelRef(_spectateButton != null ? _spectateButton.gameObject : null);
            if (_spectateButtonText.IsValid)
            {
                _spectateButtonText.SetColor(Color.white);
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
                "LIVE BALANCE STUDIO  (Use [-] / [+] steppers & toggles — Scroll for all rules)",
                root,
                new Vector2(0f, 206f),
                680f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft);

            // Pinned Profile Save / Load / Reset / Reload Bar (y = +176)
            _profileStepper = CreateStepperControl(
                "ProfileSelect",
                "Profile: PartyCustom",
                root,
                new Vector2(-218f, 176f),
                244f,
                28f,
                font,
                11,
                () => OnStepProfileClicked(-1),
                () => OnStepProfileClicked(1),
                buttonWidth: 26f);

            Button loadProfileBtn = CreateAdminButton(
                "ProfileLoadButton",
                "Load",
                root,
                new Vector2(-47f, 176f),
                86f,
                28f,
                12,
                OnLoadProfileClicked,
                trackStaticLabel: true);
            StyleAccentButton(loadProfileBtn, AccentGreenNormalColor, AccentGreenHighlightColor, AccentGreenPressedColor, HammeredGoldBorderColor);

            Button saveProfileBtn = CreateAdminButton(
                "ProfileSaveButton",
                "Save Slot",
                root,
                new Vector2(63f, 176f),
                122f,
                28f,
                12,
                OnSaveProfileClicked,
                trackStaticLabel: true);
            StyleAccentButton(saveProfileBtn, AccentGoldNormalColor, AccentGoldHighlightColor, AccentGoldPressedColor, HammeredGoldColor);

            Button resetProfileBtn = CreateAdminButton(
                "ProfileResetButton",
                "Reset",
                root,
                new Vector2(171f, 176f),
                82f,
                28f,
                12,
                OnResetProfileClicked,
                trackStaticLabel: true);
            StyleAccentButton(resetProfileBtn, AccentRedNormalColor, AccentRedHighlightColor, AccentRedPressedColor, HammeredGoldBorderColor);

            CreateAdminButton(
                "RuleReloadCfgButton",
                "Reload .cfg",
                root,
                new Vector2(278f, 176f),
                120f,
                28f,
                12,
                OnReloadCfgClicked,
                trackStaticLabel: true);

            // Scrollable Live Balance Studio viewport (zero Object.Instantiate)
            var scrollGo = new GameObject(
                "RulesScrollView",
                typeof(RectTransform),
                typeof(ScrollRect),
                typeof(RectMask2D),
                typeof(Image));
            scrollGo.transform.SetParent(root, false);

            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.5f, 0.5f);
            scrollRt.anchorMax = new Vector2(0.5f, 0.5f);
            scrollRt.pivot = new Vector2(0.5f, 0.5f);
            scrollRt.anchoredPosition = new Vector2(0f, -60f);
            scrollRt.sizeDelta = new Vector2(692f, 428f);

            Image scrollBg = scrollGo.GetComponent<Image>();
            scrollBg.color = ScrollBgColor;
            scrollBg.raycastTarget = true;
            ApplyHammeredGoldOutline(scrollGo, HammeredGoldBorderColor, new Vector2(1.4f, -1.4f));

            ScrollRect scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 32f;
            scrollRect.viewport = scrollRt;
            _tab1ScrollRect = scrollRect;

            var contentGo = new GameObject("RulesScrollContent", typeof(RectTransform));
            contentGo.transform.SetParent(scrollGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.5f, 1f);
            contentRt.anchorMax = new Vector2(0.5f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            scrollRect.content = contentRt;

            Transform content = contentGo.transform;
            Vector2 topAnchor = new Vector2(0.5f, 1f);
            float y = 14f;

            // Section 1 — Match & Timers
            CreateMenuLabel(
                "StudioMatchSectionHeader",
                "MATCH & TIMERS",
                content,
                new Vector2(0f, -y),
                664f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft,
                anchor: topAnchor);
            y += 24f;

            _weatherStepper = CreateStepperControl(
                "RuleWeather",
                "Weather: ClearNoon",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepWeatherClicked(-1),
                () => OnStepWeatherClicked(1),
                anchor: topAnchor);

            _tierFilterStepper = CreateStepperControl(
                "RuleTierFilter",
                "Prop Tiers: All",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepTierFilterClicked(-1),
                () => OnStepTierFilterClicked(1),
                anchor: topAnchor);
            y += 34f;

            _seekersStepper = CreateStepperControl(
                "RuleSeekers",
                "Seekers: Auto",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepSeekersOverrideClicked(-1),
                () => OnStepSeekersOverrideClicked(1),
                anchor: topAnchor);

            _maxSwapsStepper = CreateStepperControl(
                "RuleMaxSwaps",
                "Disguise Swaps: Unlimited",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepDisguiseSwapsClicked(-1),
                () => OnStepDisguiseSwapsClicked(1),
                anchor: topAnchor);
            y += 34f;

            _preHideSecStepper = CreateStepperControl(
                "RulePreHideSec",
                "Pre-Hide Sec: 35s",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepPreHideSecClicked(-1),
                () => OnStepPreHideSecClicked(1),
                anchor: topAnchor);

            _huntTimerStepper = CreateStepperControl(
                "RuleHuntTimer",
                "Hunt Timer: 240s",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepHuntTimerClicked(-1),
                () => OnStepHuntTimerClicked(1),
                anchor: topAnchor);
            y += 40f;

            // Section 2 — Combat, HP & Speed
            CreateMenuLabel(
                "StudioCombatSectionHeader",
                "COMBAT, PROP HP & SPEED",
                content,
                new Vector2(0f, -y),
                664f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft,
                anchor: topAnchor);
            y += 24f;

            _smallHpStepper = CreateStepperControl(
                "RuleSmallHp",
                "Small Prop HP: 60",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepSmallHpClicked(-1),
                () => OnStepSmallHpClicked(1),
                anchor: topAnchor);

            _mediumHpStepper = CreateStepperControl(
                "RuleMediumHp",
                "Medium Prop HP: 100",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepMediumHpClicked(-1),
                () => OnStepMediumHpClicked(1),
                anchor: topAnchor);
            y += 34f;

            _largeHpStepper = CreateStepperControl(
                "RuleLargeHp",
                "Large Prop HP: 150",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepLargeHpClicked(-1),
                () => OnStepLargeHpClicked(1),
                anchor: topAnchor);

            _seekerDmgStepper = CreateStepperControl(
                "RuleSeekerDmg",
                "Seeker Melee Dmg: 35",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepSeekerDmgClicked(-1),
                () => OnStepSeekerDmgClicked(1),
                anchor: topAnchor);
            y += 34f;

            _whiffPenaltyStepper = CreateStepperControl(
                "RuleWhiffPenalty",
                "Whiff Penalty: 5 HP",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepWhiffPenaltyClicked(-1),
                () => OnStepWhiffPenaltyClicked(1),
                anchor: topAnchor);

            _maxHiderSpeedStepper = CreateStepperControl(
                "RuleMaxHiderSpeed",
                "Max Hider Speed: 1.55x",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepMaxHiderSpeedClicked(-1),
                () => OnStepMaxHiderSpeedClicked(1),
                anchor: topAnchor);
            y += 40f;

            // Section 3 — Abilities & Mode Tuning
            CreateMenuLabel(
                "StudioAbilitiesSectionHeader",
                "ABILITIES & MODE TUNING",
                content,
                new Vector2(0f, -y),
                664f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft,
                anchor: topAnchor);
            y += 24f;

            _autoTauntStepper = CreateStepperControl(
                "RuleAutoTaunt",
                "Auto-Taunt: 60s",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepAutoTauntClicked(-1),
                () => OnStepAutoTauntClicked(1),
                anchor: topAnchor);

            _echoCdStepper = CreateStepperControl(
                "RuleEchoPulseCd",
                "Echo Pulse CD: 20s",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepEchoCooldownClicked(-1),
                () => OnStepEchoCooldownClicked(1),
                anchor: topAnchor);
            y += 34f;

            _decoyChargesStepper = CreateStepperControl(
                "RuleDecoyCharges",
                "Decoy Charges: 1",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepDecoyChargesClicked(-1),
                () => OnStepDecoyChargesClicked(1),
                anchor: topAnchor);

            _smokeChargesStepper = CreateStepperControl(
                "RuleSmokeCharges",
                "Smoke Charges: 1",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepSmokeChargesClicked(-1),
                () => OnStepSmokeChargesClicked(1),
                anchor: topAnchor);
            y += 34f;

            _rouletteSecStepper = CreateStepperControl(
                "RuleRouletteSec",
                "Roulette Sec: 30s",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepRouletteSecClicked(-1),
                () => OnStepRouletteSecClicked(1),
                anchor: topAnchor);

            _mimicsStepper = CreateStepperControl(
                "RuleMimics",
                "Doppelganger Mimics: 15",
                content,
                new Vector2(168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepMimicCountClicked(-1),
                () => OnStepMimicCountClicked(1),
                anchor: topAnchor);
            y += 34f;

            _guessWhoNpcsStepper = CreateStepperControl(
                "RuleGuessWhoNpcs",
                "Guess Who NPCs: 30",
                content,
                new Vector2(-168f, -y),
                328f,
                28f,
                font,
                12,
                () => OnStepGuessWhoNpcsClicked(-1),
                () => OnStepGuessWhoNpcsClicked(1),
                anchor: topAnchor);
            y += 40f;

            // Section 4 — Rules & Valheim Mutators (Click to toggle)
            CreateMenuLabel(
                "StudioMutatorsSectionHeader",
                "RULES & VALHEIM MUTATORS  (Click to toggle)",
                content,
                new Vector2(0f, -y),
                664f,
                18f,
                font,
                12,
                SectionGoldColor,
                TextAnchor.MiddleLeft,
                anchor: topAnchor);
            y += 24f;

            Button loadoutModeBtn = CreateAdminButton(
                "RuleLoadoutModeButton",
                "Seeker Kits: Match Kits",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                OnToggleLoadoutModeClicked,
                trackStaticLabel: false,
                anchor: topAnchor);
            _loadoutModeRuleText = ExtractLabelRef(loadoutModeBtn != null ? loadoutModeBtn.gameObject : null);

            Button hiderJumpBtn = CreateAdminButton(
                "RuleHiderJumpButton",
                "Hider Jump: ON",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set hiderjump toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _hiderJumpRuleText = ExtractLabelRef(hiderJumpBtn != null ? hiderJumpBtn.gameObject : null);

            Button hiderSprintBtn = CreateAdminButton(
                "RuleHiderSprintButton",
                "Hider Sprint: ON",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set hidersprint toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _hiderSprintRuleText = ExtractLabelRef(hiderSprintBtn != null ? hiderSprintBtn.gameObject : null);
            y += 34f;

            Button autoChainBtn = CreateAdminButton(
                "RuleAutoChainButton",
                "Auto-Chain: OFF",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set autochain toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _autoChainRuleText = ExtractLabelRef(autoChainBtn != null ? autoChainBtn.gameObject : null);

            Button possessPropBtn = CreateAdminButton(
                "RulePossessPropButton",
                "Possess Prop: OFF",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set possessprop toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _possessPropRuleText = ExtractLabelRef(possessPropBtn != null ? possessPropBtn.gameObject : null);

            Button boobyTrapBtn = CreateAdminButton(
                "RuleBoobyTrapButton",
                "Booby-Trap Decoys: OFF",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set boobytrap toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _boobyTrapRuleText = ExtractLabelRef(boobyTrapBtn != null ? boobyTrapBtn.gameObject : null);
            y += 34f;

            Button ankleBiterBtn = CreateAdminButton(
                "RuleAnkleBiterButton",
                "Ankle-Biter: OFF",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set anklebiter toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _ankleBiterRuleText = ExtractLabelRef(ankleBiterBtn != null ? ankleBiterBtn.gameObject : null);

            Button stormRingBtn = CreateAdminButton(
                "RuleOdinStormRingButton",
                "Odin Storm Ring: OFF",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set stormring toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _stormRingRuleText = ExtractLabelRef(stormRingBtn != null ? stormRingBtn.gameObject : null);

            Button wisplightBtn = CreateAdminButton(
                "RuleWisplightOverlayButton",
                "Wisplight Shroud: OFF",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set wisphunt toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _wisplightRuleText = ExtractLabelRef(wisplightBtn != null ? wisplightBtn.gameObject : null);
            y += 34f;

            Button odinRavensBtn = CreateAdminButton(
                "RuleOdinRavensButton",
                "Odin Ravens: OFF",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set odinravens toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _odinRavensRuleText = ExtractLabelRef(odinRavensBtn != null ? odinRavensBtn.gameObject : null);

            Button forsakenSurgesBtn = CreateAdminButton(
                "RuleForsakenSurgesButton",
                "Forsaken Surges: OFF",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set forsakensurge toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _forsakenSurgesRuleText = ExtractLabelRef(forsakenSurgesBtn != null ? forsakenSurgesBtn.gameObject : null);

            Button portalsMeadBtn = CreateAdminButton(
                "RulePortalsMeadButton",
                "Portals & Mead: OFF",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set portalsmead toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _portalsMeadRuleText = ExtractLabelRef(portalsMeadBtn != null ? portalsMeadBtn.gameObject : null);
            y += 34f;

            Button weatherFootprintsBtn = CreateAdminButton(
                "RuleWeatherFootprintsButton",
                "Weather Footprints: ON",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set weatherfootprints toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _weatherFootprintsRuleText = ExtractLabelRef(weatherFootprintsBtn != null ? weatherFootprintsBtn.gameObject : null);

            Button mirageSwapBtn = CreateAdminButton(
                "RuleMirageDecoySwapButton",
                $"Mirage Swap [Alt+{PropHuntConfig.FormatConfigKey(PropHuntConfig.DecoyDropKey, KeyCode.X)}]: ON",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set mirageswap toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _mirageDecoySwapRuleText = ExtractLabelRef(mirageSwapBtn != null ? mirageSwapBtn.gameObject : null);

            Button beehiveDecoysBtn = CreateAdminButton(
                "RuleBeehiveBoobyDecoysButton",
                "Beehive Decoys: ON",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set beehivedecoys toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _beehiveBoobyDecoysRuleText = ExtractLabelRef(beehiveDecoysBtn != null ? beehiveDecoysBtn.gameObject : null);
            y += 34f;

            Button wardBellBtn = CreateAdminButton(
                "RuleWardBellButton",
                "Dvergr Ward Bell: ON",
                content,
                new Vector2(-222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set wardbell toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _wardBellRuleText = ExtractLabelRef(wardBellBtn != null ? wardBellBtn.gameObject : null);

            Button tacticalRadarBtn = CreateAdminButton(
                "RuleTacticalRadarButton",
                "Tactical Radar: ON",
                content,
                new Vector2(0f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set tacticalradar toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _tacticalRadarRuleText = ExtractLabelRef(tacticalRadarBtn != null ? tacticalRadarBtn.gameObject : null);

            Button musicStingersBtn = CreateAdminButton(
                "RuleMusicStingersButton",
                "Music & Audio: ON",
                content,
                new Vector2(222f, -y),
                216f,
                28f,
                12,
                () => RequestHostCommand("set musicstingers toggle", closeAfter: false),
                trackStaticLabel: false,
                anchor: topAnchor);
            _musicStingersRuleText = ExtractLabelRef(musicStingersBtn != null ? musicStingersBtn.gameObject : null);
            y += 34f;

            contentRt.sizeDelta = new Vector2(680f, y + 10f);
            scrollRect.verticalNormalizedPosition = 1f;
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

            _guideModesBodyText = CreateMenuLabel(
                "GuideModesBody",
                BuildGuideModesBodyText(
                    PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G),
                    PropHuntHud.GetUseKeyLabel()),
                root,
                new Vector2(0f, 114f),
                680f,
                148f,
                font,
                12,
                SubtitleColor,
                TextAnchor.UpperLeft,
                bestFit: true,
                minFontSize: 9);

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
            bool trackStaticLabel,
            Vector2? anchor = null)
        {
            Button btn = CreateMenuButton(name, label, parent, position, width, height, fontSize, onClick, anchor);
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

        private static StepperControl CreateStepperControl(
            string namePrefix,
            string initialLabel,
            Transform parent,
            Vector2 centerPosition,
            float totalWidth,
            float height,
            Font font,
            int fontSize,
            Action onMinus,
            Action onPlus,
            Vector2? anchor = null,
            float buttonWidth = 30f)
        {
            Vector2 resolvedAnchor = anchor ?? new Vector2(0.5f, 0.5f);
            float gap = 3f;
            float valueWidth = Mathf.Max(60f, totalWidth - (buttonWidth * 2f) - (gap * 2f));
            float sideOffset = (valueWidth * 0.5f) + gap + (buttonWidth * 0.5f);

            Button minusBtn = CreateMenuButton(
                namePrefix + "_MinusButton",
                "-",
                parent,
                new Vector2(centerPosition.x - sideOffset, centerPosition.y),
                buttonWidth,
                height,
                14,
                onMinus,
                resolvedAnchor);

            var bgGo = new GameObject(namePrefix + "_ValueBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = resolvedAnchor;
            bgRt.anchorMax = resolvedAnchor;
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.anchoredPosition = centerPosition;
            bgRt.sizeDelta = new Vector2(valueWidth, height);

            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = StepperBgColor;
            bgImg.raycastTarget = false;
            ApplyHammeredGoldOutline(bgGo, HammeredGoldBorderColor, new Vector2(1.2f, -1.2f));

            LabelRef valueLabel = CreateMenuLabel(
                namePrefix + "_ValueLabel",
                initialLabel,
                bgGo.transform,
                Vector2.zero,
                valueWidth - 8f,
                height - 2f,
                font,
                fontSize,
                DefaultButtonTextColor,
                TextAnchor.MiddleCenter,
                bestFit: true,
                minFontSize: 8);

            Button plusBtn = CreateMenuButton(
                namePrefix + "_PlusButton",
                "+",
                parent,
                new Vector2(centerPosition.x + sideOffset, centerPosition.y),
                buttonWidth,
                height,
                14,
                onPlus,
                resolvedAnchor);

            return new StepperControl
            {
                MinusButton = minusBtn,
                PlusButton = plusBtn,
                ValueLabel = valueLabel,
                MinusLabel = ExtractLabelRef(minusBtn != null ? minusBtn.gameObject : null),
                PlusLabel = ExtractLabelRef(plusBtn != null ? plusBtn.gameObject : null)
            };
        }

        private static void UpdateStepperVisual(
            StepperControl stepper,
            string label,
            bool isAdmin,
            bool canStepDown,
            bool canStepUp,
            Color activeColor)
        {
            if (stepper.ValueLabel.IsValid)
            {
                stepper.ValueLabel.SetText(label);
                stepper.ValueLabel.SetColor(isAdmin ? activeColor : DisabledButtonTextColor);
            }

            bool minusEnabled = isAdmin && canStepDown;
            bool plusEnabled = isAdmin && canStepUp;

            if (stepper.MinusButton != null)
            {
                stepper.MinusButton.interactable = minusEnabled;
            }

            if (stepper.PlusButton != null)
            {
                stepper.PlusButton.interactable = plusEnabled;
            }

            if (stepper.MinusLabel.IsValid)
            {
                stepper.MinusLabel.SetColor(minusEnabled ? DefaultButtonTextColor : DisabledButtonTextColor);
            }

            if (stepper.PlusLabel.IsValid)
            {
                stepper.PlusLabel.SetColor(plusEnabled ? DefaultButtonTextColor : DisabledButtonTextColor);
            }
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
            _tab1ScrollRect = null;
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
                KitIconImages[i] = null;
            }

            _utilityButton = null;
            _utilityButtonText = default;
            _utilityIconImage = null;

            for (int i = 0; i < MaxVoteSlots; i++)
            {
                VoteButtons[i] = null;
                VoteButtonTexts[i] = default;
            }

            AdminButtons.Clear();
            AdminActionStaticLabels.Clear();

            _lobbyModeStepper = default;
            _lobbyModeBadgeImage = null;
            _lobbyPresetStepper = default;
            _lobbyArenaStepper = default;
            _lobbyBotsStepper = default;
            _lobbyHiderBotsStepper = default;
            _lobbyPlacementButtonText = default;
            _lobbyDescriptionText = default;
            _lobbyVenueReadinessText = default;
            _nextVenueReadinessProbeTime = float.NegativeInfinity;
            _spectateButton = null;
            _spectateButtonText = default;

            _profileStepper = default;
            _weatherStepper = default;
            _tierFilterStepper = default;
            _seekersStepper = default;
            _maxSwapsStepper = default;
            _preHideSecStepper = default;
            _huntTimerStepper = default;
            _smallHpStepper = default;
            _mediumHpStepper = default;
            _largeHpStepper = default;
            _seekerDmgStepper = default;
            _whiffPenaltyStepper = default;
            _maxHiderSpeedStepper = default;
            _autoTauntStepper = default;
            _echoCdStepper = default;
            _decoyChargesStepper = default;
            _smokeChargesStepper = default;
            _rouletteSecStepper = default;
            _mimicsStepper = default;
            _guessWhoNpcsStepper = default;

            _loadoutModeRuleText = default;
            _hiderJumpRuleText = default;
            _hiderSprintRuleText = default;
            _autoChainRuleText = default;
            _possessPropRuleText = default;
            _boobyTrapRuleText = default;
            _ankleBiterRuleText = default;
            _stormRingRuleText = default;
            _wisplightRuleText = default;
            _odinRavensRuleText = default;
            _forsakenSurgesRuleText = default;
            _portalsMeadRuleText = default;
            _weatherFootprintsRuleText = default;
            _mirageDecoySwapRuleText = default;
            _beehiveBoobyDecoysRuleText = default;
            _wardBellRuleText = default;
            _tacticalRadarRuleText = default;
            _musicStingersRuleText = default;
            _guideModesBodyText = default;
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

        private static void OnPlayRightHereClicked()
        {
            RequestHostCommand("here", closeAfter: true);
        }

        private static void OnPlayRealVillageClicked()
        {
            RequestHostCommand($"start {GroundedArenaLocator.OpenWorldRealVillageName}", closeAfter: true);
        }

        private static void OnCyclePlacementModeClicked()
        {
            string current = PropHuntConfig.EffectiveArenaPlacementMode;
            int idx = 0;
            for (int i = 0; i < PlacementModeCycle.Length; i++)
            {
                if (string.Equals(PlacementModeCycle[i], current, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }

            string next = PlacementModeCycle[(idx + 1) % PlacementModeCycle.Length];
            RequestHostCommand($"set placement {next}", closeAfter: false);
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                _lastRenderedPlacementMode = null;
                RefreshLobbySetupButtons(IsLocalPlayerAdmin());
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

        private static void OnStepBotSeekersClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveBotSeekerCount;
            if (TryStepIntPreset(BotSeekerCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set bots {next}", closeAfter: false);
            }
        }

        private static void OnStepBotHidersClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveBotHiderCount;
            if (TryStepIntPreset(BotHiderCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set hiderbots {next}", closeAfter: false);
            }
        }

        private static void OnStepMatchModeClicked(int delta)
        {
            MatchMode current = PropHuntConfig.EffectiveSelectedMatchMode;
            if (TryStepEnumPreset(CompetitiveModeCycle, current, delta, out MatchMode next))
            {
                RequestHostCommand($"mode {GetModeCommandToken(next)}", closeAfter: false);
            }
        }

        private static void OnStepRulePresetClicked(int delta)
        {
            RulePreset currentPreset = PropHuntConfig.ActiveRulePreset;
            RulePreset next;
            if (currentPreset == RulePreset.Custom)
            {
                if (delta <= 0)
                {
                    return;
                }

                next = RulePresetCycle[0];
            }
            else if (!TryStepEnumPreset(RulePresetCycle, currentPreset, delta, out next))
            {
                return;
            }

            RequestHostCommand($"preset {GetPresetCommandToken(next)}", closeAfter: false);
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLobbySetupButtons(IsLocalPlayerAdmin());
            }
        }

        private static void OnStepLobbyArenaClicked(int delta)
        {
            IReadOnlyList<string> arenas = GetAvailableLobbyArenas();
            if (arenas == null || arenas.Count == 0)
            {
                PropHuntState.LobbySelectedArena = string.Empty;
            }
            else
            {
                int currentIndex = GetLobbyArenaIndex(arenas, PropHuntState.LobbySelectedArena);
                int targetIndex = currentIndex + (delta > 0 ? 1 : -1);
                if (targetIndex < -1 || targetIndex >= arenas.Count)
                {
                    return;
                }

                PropHuntState.LobbySelectedArena = targetIndex < 0 ? string.Empty : (arenas[targetIndex] ?? string.Empty);
            }

            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshLobbySetupButtons(IsLocalPlayerAdmin());
            }
        }

        private static IReadOnlyList<string> GetAvailableLobbyArenas()
        {
            IReadOnlyList<string> arenas = PropHuntState.ServerAvailableArenas;
            if ((arenas == null || arenas.Count == 0) && (ZNet.instance == null || ZNet.instance.IsServer()))
            {
                arenas = SkyArenaManager.GetAvailableArenas();
            }

            return arenas;
        }

        private static int GetLobbyArenaIndex(IReadOnlyList<string> arenas, string selectedArena)
        {
            if (arenas == null || arenas.Count == 0 || string.IsNullOrEmpty(selectedArena))
            {
                return -1;
            }

            for (int i = 0; i < arenas.Count; i++)
            {
                if (string.Equals(arenas[i], selectedArena, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void RefreshDiscoveredProfiles(string preferredSelection = null)
        {
            string prevSelected = !string.IsNullOrEmpty(preferredSelection)
                ? preferredSelection
                : GetSelectedProfileName();

            DiscoveredProfiles.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            bool isServerOrListenHost = ZNet.instance == null || ZNet.instance.IsServer();
            IReadOnlyList<string> serverProfiles = PropHuntState.ServerAvailableProfiles;
            _lastObservedServerProfilesRef = serverProfiles;

            if (serverProfiles != null && serverProfiles.Count > 0)
            {
                for (int i = 0; i < serverProfiles.Count; i++)
                {
                    string name = serverProfiles[i]?.Trim();
                    if (!string.IsNullOrEmpty(name) && seen.Add(name))
                    {
                        DiscoveredProfiles.Add(name);
                    }
                }
            }
            else if (isServerOrListenHost)
            {
                try
                {
                    IReadOnlyList<string> localFound = PropHuntProfileManager.ListProfiles();
                    if (localFound != null)
                    {
                        for (int i = 0; i < localFound.Count; i++)
                        {
                            string name = localFound[i]?.Trim();
                            if (!string.IsNullOrEmpty(name) && seen.Add(name))
                            {
                                DiscoveredProfiles.Add(name);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Jotunn.Logger.LogDebug($"[PropHuntMenuPanel] Could not list local profiles: {ex.Message}");
                }
            }

            // Always include canonical saveable slots so remote admins can save/load named server profiles cleanly.
            for (int i = 0; i < DefaultProfileSlots.Length; i++)
            {
                string slot = DefaultProfileSlots[i];
                if (seen.Add(slot))
                {
                    DiscoveredProfiles.Add(slot);
                }
            }

            if (DiscoveredProfiles.Count == 0)
            {
                DiscoveredProfiles.Add(DefaultCustomProfileName);
            }

            int matchIdx = 0;
            if (!string.IsNullOrEmpty(prevSelected))
            {
                for (int i = 0; i < DiscoveredProfiles.Count; i++)
                {
                    if (string.Equals(DiscoveredProfiles[i], prevSelected, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIdx = i;
                        break;
                    }
                }
            }

            _selectedProfileIndex = Mathf.Clamp(matchIdx, 0, DiscoveredProfiles.Count - 1);
            _profileListVersion++;
        }

        private static string GetSelectedProfileName()
        {
            if (DiscoveredProfiles.Count == 0)
            {
                return DefaultCustomProfileName;
            }

            int idx = Mathf.Clamp(_selectedProfileIndex, 0, DiscoveredProfiles.Count - 1);
            return DiscoveredProfiles[idx];
        }

        private static void OnStepProfileClicked(int delta)
        {
            if (DiscoveredProfiles.Count <= 1)
            {
                RefreshDiscoveredProfiles();
            }

            int target = _selectedProfileIndex + (delta > 0 ? 1 : -1);
            if (target < 0 || target >= DiscoveredProfiles.Count)
            {
                return;
            }

            _selectedProfileIndex = target;
            if (_isOpen && _panelObj != null && _panelObj.activeSelf)
            {
                RefreshTab1RuleButtons(IsLocalPlayerAdmin());
            }
        }

        private static void OnLoadProfileClicked()
        {
            string selected = GetSelectedProfileName();
            if (string.IsNullOrWhiteSpace(selected))
            {
                return;
            }

            RequestHostCommand($"profile load {selected}", closeAfter: false);
            RefreshDiscoveredProfiles(selected);
        }

        private static void OnSaveProfileClicked()
        {
            string targetSlot = GetSelectedProfileName();
            if (string.IsNullOrWhiteSpace(targetSlot))
            {
                targetSlot = DefaultCustomProfileName;
            }

            RequestHostCommand($"profile save {targetSlot}", closeAfter: false);
            RefreshDiscoveredProfiles(targetSlot);
        }

        private static void OnResetProfileClicked()
        {
            RequestHostCommand("profile reset", closeAfter: false);
            RefreshDiscoveredProfiles();
        }

        private static void OnReloadCfgClicked()
        {
            RequestHostCommand("reload", closeAfter: false);
            RefreshDiscoveredProfiles();
        }

        private static void OnStepWeatherClicked(int delta)
        {
            ArenaWeatherPreset current = PropHuntConfig.EffectiveWeatherPreset;
            if (TryStepEnumPreset(WeatherCycle, current, delta, out ArenaWeatherPreset next))
            {
                RequestHostCommand($"set weather {GetWeatherName(next)}", closeAfter: false);
            }
        }

        private static void OnStepTierFilterClicked(int delta)
        {
            PropTierFilter current = PropHuntConfig.EffectivePropTierFilter;
            if (TryStepEnumPreset(TierFilterCycle, current, delta, out PropTierFilter next))
            {
                RequestHostCommand($"set tierfilter {GetTierFilterName(next)}", closeAfter: false);
            }
        }

        private static void OnStepDisguiseSwapsClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            if (TryStepIntPreset(DisguiseSwapPresets, current, delta, out int next))
            {
                RequestHostCommand($"set maxswaps {next}", closeAfter: false);
            }
        }

        private static void OnStepSeekersOverrideClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveSeekerCountOverride;
            if (TryStepIntPreset(SeekerCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set seekers {next}", closeAfter: false);
            }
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

        private static void OnStepPreHideSecClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectivePreHideSeconds);
            if (TryStepIntPreset(PreHideSecPresets, current, delta, out int next))
            {
                RequestHostCommand($"set prehidesec {next}", closeAfter: false);
            }
        }

        private static void OnStepHuntTimerClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveActiveHuntSeconds);
            if (TryStepIntPreset(HuntTimerPresets, current, delta, out int next))
            {
                RequestHostCommand($"set huntsec {next}", closeAfter: false);
            }
        }

        private static void OnStepSmallHpClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveSmallPropHp);
            if (TryStepIntPreset(SmallHpPresets, current, delta, out int next))
            {
                RequestHostCommand($"set smallhp {next}", closeAfter: false);
            }
        }

        private static void OnStepMediumHpClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveMediumPropHp);
            if (TryStepIntPreset(MediumHpPresets, current, delta, out int next))
            {
                RequestHostCommand($"set mediumhp {next}", closeAfter: false);
            }
        }

        private static void OnStepLargeHpClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveLargePropHp);
            if (TryStepIntPreset(LargeHpPresets, current, delta, out int next))
            {
                RequestHostCommand($"set largehp {next}", closeAfter: false);
            }
        }

        private static void OnStepSeekerDmgClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerMeleeDamage);
            if (TryStepIntPreset(SeekerDmgPresets, current, delta, out int next))
            {
                RequestHostCommand($"set seekerdmg {next}", closeAfter: false);
            }
        }

        private static void OnStepMaxHiderSpeedClicked(int delta)
        {
            float current = PropHuntConfig.EffectiveMaxHiderSpeedMultiplier;
            if (TryStepFloatPreset(MaxHiderSpeedPresets, current, delta, out float next))
            {
                RequestHostCommand($"set maxhiderspeed {next.ToString("0.00", CultureInfo.InvariantCulture)}", closeAfter: false);
            }
        }

        private static void OnStepAutoTauntClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveAutoTauntReminderSeconds);
            if (TryStepIntPreset(AutoTauntPresets, current, delta, out int next))
            {
                RequestHostCommand($"set autotaunt {next}", closeAfter: false);
            }
        }

        private static void OnStepWhiffPenaltyClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveWrongHitPenaltyHp);
            if (TryStepIntPreset(WhiffPenaltyPresets, current, delta, out int next))
            {
                RequestHostCommand($"set whiff {next}", closeAfter: false);
            }
        }

        private static void OnStepRouletteSecClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectivePropRouletteIntervalSeconds);
            if (TryStepIntPreset(RouletteSecPresets, current, delta, out int next))
            {
                RequestHostCommand($"set roulettesec {next}", closeAfter: false);
            }
        }

        private static void OnStepMimicCountClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveDoppelgangerMimicCount;
            if (TryStepIntPreset(MimicCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set mimics {next}", closeAfter: false);
            }
        }

        private static void OnStepGuessWhoNpcsClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveGuessWhoNpcCount;
            if (TryStepIntPreset(GuessWhoNpcPresets, current, delta, out int next))
            {
                RequestHostCommand($"set guesswhonpcs {next}", closeAfter: false);
            }
        }

        private static void OnStepDecoyChargesClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveDecoyChargesPerRound;
            if (TryStepIntPreset(ChargeCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set decoycharges {next}", closeAfter: false);
            }
        }

        private static void OnStepSmokeChargesClicked(int delta)
        {
            int current = PropHuntConfig.EffectiveSmokeChargesPerRound;
            if (TryStepIntPreset(ChargeCountPresets, current, delta, out int next))
            {
                RequestHostCommand($"set smokecharges {next}", closeAfter: false);
            }
        }

        private static void OnStepEchoCooldownClicked(int delta)
        {
            int current = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerEchoCooldownSeconds);
            if (TryStepIntPreset(EchoCooldownPresets, current, delta, out int next))
            {
                RequestHostCommand($"set echocd {next}", closeAfter: false);
            }
        }

        private static bool TryStepIntPreset(int[] presets, int currentValue, int delta, out int nextValue)
        {
            nextValue = currentValue;
            if (presets == null || presets.Length == 0 || delta == 0)
            {
                return false;
            }

            if (delta > 0)
            {
                for (int i = 0; i < presets.Length; i++)
                {
                    if (presets[i] > currentValue)
                    {
                        nextValue = presets[i];
                        return true;
                    }
                }

                return false;
            }

            for (int i = presets.Length - 1; i >= 0; i--)
            {
                if (presets[i] < currentValue)
                {
                    nextValue = presets[i];
                    return true;
                }
            }

            return false;
        }

        private static bool TryStepFloatPreset(float[] presets, float currentValue, int delta, out float nextValue)
        {
            nextValue = currentValue;
            if (presets == null || presets.Length == 0 || delta == 0)
            {
                return false;
            }

            const float eps = 0.005f;
            if (delta > 0)
            {
                for (int i = 0; i < presets.Length; i++)
                {
                    if (presets[i] > currentValue + eps)
                    {
                        nextValue = presets[i];
                        return true;
                    }
                }

                return false;
            }

            for (int i = presets.Length - 1; i >= 0; i--)
            {
                if (presets[i] < currentValue - eps)
                {
                    nextValue = presets[i];
                    return true;
                }
            }

            return false;
        }

        private static bool TryStepEnumPreset<T>(T[] values, T current, int delta, out T nextValue)
        {
            nextValue = current;
            if (values == null || values.Length == 0 || delta == 0)
            {
                return false;
            }

            int idx = FindEnumIndex(values, current);
            if (idx < 0)
            {
                idx = 0;
            }

            int target = idx + (delta > 0 ? 1 : -1);
            if (target < 0 || target >= values.Length)
            {
                return false;
            }

            nextValue = values[target];
            return true;
        }

        private static int FindEnumIndex<T>(T[] values, T current)
        {
            if (values == null)
            {
                return -1;
            }

            var comparer = EqualityComparer<T>.Default;
            for (int i = 0; i < values.Length; i++)
            {
                if (comparer.Equals(values[i], current))
                {
                    return i;
                }
            }

            return -1;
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
                RefreshLiveVenueReadinessBadge();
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
                    ? "GROUNDED & OPEN-WORLD VENUES — MATCH SETUP"
                    : "GROUNDED & OPEN-WORLD VENUES — MATCH SETUP  (Admin-Controlled)");
                _tab0SetupHeaderText.SetColor(isAdmin ? SectionGoldColor : AdminNoteColor);
            }

            if (_tab1RulesHeaderText.IsValid)
            {
                _tab1RulesHeaderText.SetText(isAdmin
                    ? "LIVE BALANCE STUDIO  (Use [-] / [+] steppers & toggles — Scroll for all rules)"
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

                    if (KitIconImages[i] != null)
                    {
                        Sprite kitSprite = PropHuntIconAtlas.GetKitSprite(cls);
                        KitIconImages[i].sprite = kitSprite;
                        KitIconImages[i].enabled = kitSprite != null;
                        KitIconImages[i].color = selected
                            ? Color.white
                            : new Color(0.84f, 0.84f, 0.84f, 0.90f);
                    }
                }
            }

            if (!_hasRenderedLoadout || _lastRenderedUtility != activeUtility)
            {
                _lastRenderedUtility = activeUtility;
                if (_utilityButton != null)
                {
                    _utilityButton.interactable = true;
                }

                if (_utilityIconImage != null)
                {
                    Sprite utilSprite = PropHuntIconAtlas.GetUtilitySprite(activeUtility);
                    _utilityIconImage.sprite = utilSprite;
                    _utilityIconImage.enabled = utilSprite != null;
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
            RulePreset activePresetEnum = PropHuntConfig.ActiveRulePreset;
            string activePreset = activePresetEnum.ToString();
            string lobbyArena = PropHuntState.LobbySelectedArena ?? string.Empty;
            int botCount = PropHuntConfig.EffectiveBotSeekerCount;
            int hiderBotCount = PropHuntConfig.EffectiveBotHiderCount;

            bool modeChanged = !_hasRenderedLobbySetup || _lastRenderedSelectedMode != selectedMode;
            bool presetChanged = !_hasRenderedLobbySetup || !string.Equals(_lastRenderedActivePreset, activePreset, StringComparison.Ordinal);

            if (modeChanged)
            {
                _lastRenderedSelectedMode = selectedMode;
                int modeIdx = FindEnumIndex(CompetitiveModeCycle, selectedMode);
                MenuSb.Clear();
                MenuSb.Append("Mode: ");
                MenuSb.Append(selectedMode.ToDisplayName());
                UpdateStepperVisual(
                    _lobbyModeStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: modeIdx > 0,
                    canStepUp: modeIdx >= 0 && modeIdx < CompetitiveModeCycle.Length - 1,
                    activeColor: selectedMode != MatchMode.Standard ? ActiveRuleTextColor : DefaultButtonTextColor);

                if (_lobbyModeBadgeImage != null)
                {
                    Sprite modeSprite = PropHuntIconAtlas.GetModeSprite(selectedMode);
                    _lobbyModeBadgeImage.sprite = modeSprite;
                    _lobbyModeBadgeImage.enabled = modeSprite != null;
                }
            }

            if (presetChanged)
            {
                _lastRenderedActivePreset = activePreset;
                int presetIdx = activePresetEnum == RulePreset.Custom ? -1 : FindEnumIndex(RulePresetCycle, activePresetEnum);
                MenuSb.Clear();
                MenuSb.Append("Preset: ");
                MenuSb.Append(activePreset);
                bool isDefaultClassic = string.Equals(activePreset, "Classic", StringComparison.OrdinalIgnoreCase);
                UpdateStepperVisual(
                    _lobbyPresetStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: presetIdx > 0,
                    canStepUp: presetIdx < RulePresetCycle.Length - 1,
                    activeColor: !isDefaultClassic ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (modeChanged || presetChanged)
            {
                if (_lobbyDescriptionText.IsValid)
                {
                    string modeDesc = PropCatalog.GetModeDescription(
                        selectedMode,
                        PropHuntConfig.FormatConfigKey(PropHuntConfig.DisguiseKey, KeyCode.G)) ?? string.Empty;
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
                IReadOnlyList<string> arenas = GetAvailableLobbyArenas();
                int arenaCount = arenas != null ? arenas.Count : 0;
                int arenaIdx = GetLobbyArenaIndex(arenas, lobbyArena);
                MenuSb.Clear();
                MenuSb.Append("Venue: ");
                MenuSb.Append(lobbyArena.Length > 0 ? lobbyArena : "Auto-Rotation");
                UpdateStepperVisual(
                    _lobbyArenaStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: arenaCount > 0 && arenaIdx >= 0,
                    canStepUp: arenaCount > 0 && arenaIdx < arenaCount - 1,
                    activeColor: lobbyArena.Length > 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedLobbySetup || _lastRenderedBotCount != botCount)
            {
                _lastRenderedBotCount = botCount;
                MenuSb.Clear();
                MenuSb.Append("Seeker Bots: ");
                MenuSb.Append(botCount);
                UpdateStepperVisual(
                    _lobbyBotsStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: botCount > BotSeekerCountPresets[0],
                    canStepUp: botCount < BotSeekerCountPresets[BotSeekerCountPresets.Length - 1],
                    activeColor: botCount > 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedLobbySetup || _lastRenderedHiderBotCount != hiderBotCount)
            {
                _lastRenderedHiderBotCount = hiderBotCount;
                MenuSb.Clear();
                MenuSb.Append("Hider Bots: ");
                MenuSb.Append(hiderBotCount);
                UpdateStepperVisual(
                    _lobbyHiderBotsStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: hiderBotCount > BotHiderCountPresets[0],
                    canStepUp: hiderBotCount < BotHiderCountPresets[BotHiderCountPresets.Length - 1],
                    activeColor: hiderBotCount > 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            string placementMode = PropHuntConfig.EffectiveArenaPlacementMode;
            if (!_hasRenderedLobbySetup || !string.Equals(_lastRenderedPlacementMode, placementMode, StringComparison.Ordinal))
            {
                _lastRenderedPlacementMode = placementMode;
                if (_lobbyPlacementButtonText.IsValid)
                {
                    MenuSb.Clear();
                    MenuSb.Append("Placement: ");
                    MenuSb.Append(placementMode);
                    _lobbyPlacementButtonText.SetText(MenuSb.ToString());
                    _lobbyPlacementButtonText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (string.Equals(placementMode, "Grounded", StringComparison.OrdinalIgnoreCase)
                            ? EnabledToggleTextColor
                            : ActiveRuleTextColor));
                }
            }

            _hasRenderedLobbySetup = true;
        }

        private static void RefreshLiveVenueReadinessBadge()
        {
            if (!_lobbyVenueReadinessText.IsValid)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextVenueReadinessProbeTime)
            {
                _nextVenueReadinessProbeTime = now + VenueReadinessProbeIntervalSec;
                SampleLiveVenueReadiness();
            }

            string placementMode = PropHuntConfig.EffectiveArenaPlacementMode;
            string line = GroundedArenaLocator.FormatLiveVenueReadinessLine(
                _cachedProbeBiome,
                _cachedProbeElevationY,
                _cachedProbeWardClear,
                _cachedProbeVillageName,
                _cachedProbeVillageDistMeters,
                placementMode);

            if (!string.Equals(_lastRenderedVenueReadinessLine, line, StringComparison.Ordinal) ||
                _lastRenderedVenueWardClear != _cachedProbeWardClear)
            {
                _lastRenderedVenueReadinessLine = line;
                _lastRenderedVenueWardClear = _cachedProbeWardClear;
                _lobbyVenueReadinessText.SetText(line);
                _lobbyVenueReadinessText.SetColor(_cachedProbeWardClear ? EnabledToggleTextColor : AdminNoteColor);
            }
        }

        private static void SampleLiveVenueReadiness()
        {
            Player local = Player.m_localPlayer;
            if (local == null)
            {
                _cachedProbeBiome = "Unknown";
                _cachedProbeElevationY = float.NaN;
                _cachedProbeWardClear = true;
                _cachedProbeVillageName = string.Empty;
                _cachedProbeVillageDistMeters = -1f;
                return;
            }

            Vector3 pos = local.transform.position;
            Heightmap.Biome biome = WorldGenerator.instance != null
                ? WorldGenerator.instance.GetBiome(pos.x, pos.z)
                : local.GetCurrentBiome();
            _cachedProbeBiome = biome.ToString();

            if (pos.y < PropHuntState.SkyArenaMinAltitudeY &&
                GroundedArenaLocator.TrySampleGroundHeight(pos, out float sampledY))
            {
                _cachedProbeElevationY = sampledY;
            }
            else
            {
                _cachedProbeElevationY = pos.y;
            }

            _cachedProbeWardClear = GroundedArenaLocator.IsWardClearNear(
                pos,
                GroundedArenaLocator.PrivateAreaExclusionRadius);

            if (GroundedArenaLocator.TryLocateRealValheimVillage(
                    pos,
                    out Vector3 villageCenter,
                    out string villageName,
                    logResult: false))
            {
                float dx = villageCenter.x - pos.x;
                float dz = villageCenter.z - pos.z;
                _cachedProbeVillageName = villageName ?? string.Empty;
                _cachedProbeVillageDistMeters = Mathf.Sqrt(dx * dx + dz * dz);
            }
            else
            {
                _cachedProbeVillageName = string.Empty;
                _cachedProbeVillageDistMeters = -1f;
            }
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
            if (!ReferenceEquals(_lastObservedServerProfilesRef, PropHuntState.ServerAvailableProfiles))
            {
                RefreshDiscoveredProfiles();
            }

            if (!_hasRenderedRules ||
                _lastRenderedProfileVersion != _profileListVersion ||
                _lastRenderedProfileIndex != _selectedProfileIndex)
            {
                _lastRenderedProfileVersion = _profileListVersion;
                _lastRenderedProfileIndex = _selectedProfileIndex;
                string selectedProfile = GetSelectedProfileName();
                MenuSb.Clear();
                MenuSb.Append("Profile: ");
                MenuSb.Append(selectedProfile);
                UpdateStepperVisual(
                    _profileStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: _selectedProfileIndex > 0,
                    canStepUp: _selectedProfileIndex < DiscoveredProfiles.Count - 1,
                    activeColor: ActiveRuleTextColor);
            }

            ArenaWeatherPreset weather = PropHuntConfig.EffectiveWeatherPreset;
            PropTierFilter tierFilter = PropHuntConfig.EffectivePropTierFilter;
            int maxSwaps = PropHuntConfig.EffectiveMaxHuntDisguiseSwaps;
            int seekersOverride = PropHuntConfig.EffectiveSeekerCountOverride;
            SeekerLoadoutMode loadoutMode = PropHuntConfig.EffectiveLoadoutMode;
            bool hiderJump = PropHuntConfig.EffectiveAllowHiderJump;
            bool hiderSprint = PropHuntConfig.EffectiveAllowHiderSprint;
            int preHideSec = Mathf.RoundToInt(PropHuntConfig.EffectivePreHideSeconds);
            int huntSec = Mathf.RoundToInt(PropHuntConfig.EffectiveActiveHuntSeconds);
            int smallHp = Mathf.RoundToInt(PropHuntConfig.EffectiveSmallPropHp);
            int mediumHp = Mathf.RoundToInt(PropHuntConfig.EffectiveMediumPropHp);
            int largeHp = Mathf.RoundToInt(PropHuntConfig.EffectiveLargePropHp);
            int seekerDmg = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerMeleeDamage);
            float maxHiderSpeed = PropHuntConfig.EffectiveMaxHiderSpeedMultiplier;
            int maxHiderSpeedHundredths = Mathf.RoundToInt(maxHiderSpeed * 100f);
            int autoTauntSec = Mathf.RoundToInt(PropHuntConfig.EffectiveAutoTauntReminderSeconds);
            int whiffHp = Mathf.RoundToInt(PropHuntConfig.EffectiveWrongHitPenaltyHp);
            bool autoChain = PropHuntConfig.EffectiveAutoChainRounds;
            int rouletteSec = Mathf.RoundToInt(PropHuntConfig.EffectivePropRouletteIntervalSeconds);
            int mimicCount = PropHuntConfig.EffectiveDoppelgangerMimicCount;
            int guessWhoNpcs = PropHuntConfig.EffectiveGuessWhoNpcCount;
            int decoyCharges = PropHuntConfig.EffectiveDecoyChargesPerRound;
            int smokeCharges = PropHuntConfig.EffectiveSmokeChargesPerRound;
            bool possessProp = PropHuntConfig.EffectivePossessPropMode;
            bool boobyTrap = PropHuntConfig.EffectiveBoobyTrapDecoys;
            int echoCdSec = Mathf.RoundToInt(PropHuntConfig.EffectiveSeekerEchoCooldownSeconds);
            bool ankleBiter = PropHuntConfig.EffectiveAnkleBiterEnabled;
            bool stormRing = PropHuntConfig.EffectiveOdinStormRingEnabled;
            bool wisplightOverlay = PropHuntConfig.EffectiveWisplightHuntEnabled;
            bool odinRavens = PropHuntConfig.EffectiveOdinRavensEnabled;
            bool forsakenSurges = PropHuntConfig.EffectiveForsakenSurgesEnabled;
            bool portalsMead = PropHuntConfig.EffectiveArenaPortalsAndMeadEnabled;
            bool weatherFootprints = PropHuntConfig.EffectiveWeatherFootprintsEnabled;
            bool mirageDecoySwap = PropHuntConfig.EffectiveMirageDecoySwapEnabled;
            bool beehiveBoobyDecoys = PropHuntConfig.EffectiveBeehiveBoobyDecoysEnabled;
            bool wardBell = PropHuntConfig.EffectiveWardBellEnabled;
            bool tacticalRadar = PropHuntConfig.EffectiveTacticalRadarEnabled;
            bool musicStingers = PropHuntConfig.EffectiveMusicStingersEnabled;

            if (!_hasRenderedRules || _lastRenderedWeather != weather)
            {
                _lastRenderedWeather = weather;
                int idx = FindEnumIndex(WeatherCycle, weather);
                MenuSb.Clear();
                MenuSb.Append("Weather: ");
                MenuSb.Append(GetWeatherName(weather));
                UpdateStepperVisual(
                    _weatherStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: idx > 0,
                    canStepUp: idx >= 0 && idx < WeatherCycle.Length - 1,
                    activeColor: weather != ArenaWeatherPreset.ClearNoon ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedTierFilter != tierFilter)
            {
                _lastRenderedTierFilter = tierFilter;
                int idx = FindEnumIndex(TierFilterCycle, tierFilter);
                MenuSb.Clear();
                MenuSb.Append("Prop Tiers: ");
                MenuSb.Append(GetTierFilterName(tierFilter));
                UpdateStepperVisual(
                    _tierFilterStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: idx > 0,
                    canStepUp: idx >= 0 && idx < TierFilterCycle.Length - 1,
                    activeColor: tierFilter != PropTierFilter.All ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedSeekersOverride != seekersOverride)
            {
                _lastRenderedSeekersOverride = seekersOverride;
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

                UpdateStepperVisual(
                    _seekersStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: seekersOverride > SeekerCountPresets[0],
                    canStepUp: seekersOverride < SeekerCountPresets[SeekerCountPresets.Length - 1],
                    activeColor: seekersOverride > 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedMaxSwaps != maxSwaps)
            {
                _lastRenderedMaxSwaps = maxSwaps;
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

                UpdateStepperVisual(
                    _maxSwapsStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: maxSwaps > DisguiseSwapPresets[0],
                    canStepUp: maxSwaps < DisguiseSwapPresets[DisguiseSwapPresets.Length - 1],
                    activeColor: maxSwaps >= 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedPreHideSec != preHideSec)
            {
                _lastRenderedPreHideSec = preHideSec;
                MenuSb.Clear();
                MenuSb.Append("Pre-Hide Sec: ");
                MenuSb.Append(preHideSec);
                MenuSb.Append('s');
                UpdateStepperVisual(
                    _preHideSecStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: preHideSec > PreHideSecPresets[0],
                    canStepUp: preHideSec < PreHideSecPresets[PreHideSecPresets.Length - 1],
                    activeColor: preHideSec != 35 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedHuntSec != huntSec)
            {
                _lastRenderedHuntSec = huntSec;
                MenuSb.Clear();
                MenuSb.Append("Hunt Timer: ");
                MenuSb.Append(huntSec);
                MenuSb.Append('s');
                UpdateStepperVisual(
                    _huntTimerStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: huntSec > HuntTimerPresets[0],
                    canStepUp: huntSec < HuntTimerPresets[HuntTimerPresets.Length - 1],
                    activeColor: huntSec != 240 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedSmallHp != smallHp)
            {
                _lastRenderedSmallHp = smallHp;
                MenuSb.Clear();
                MenuSb.Append("Small Prop HP: ");
                MenuSb.Append(smallHp);
                UpdateStepperVisual(
                    _smallHpStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: smallHp > SmallHpPresets[0],
                    canStepUp: smallHp < SmallHpPresets[SmallHpPresets.Length - 1],
                    activeColor: smallHp != 60 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedMediumHp != mediumHp)
            {
                _lastRenderedMediumHp = mediumHp;
                MenuSb.Clear();
                MenuSb.Append("Medium Prop HP: ");
                MenuSb.Append(mediumHp);
                UpdateStepperVisual(
                    _mediumHpStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: mediumHp > MediumHpPresets[0],
                    canStepUp: mediumHp < MediumHpPresets[MediumHpPresets.Length - 1],
                    activeColor: mediumHp != 100 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedLargeHp != largeHp)
            {
                _lastRenderedLargeHp = largeHp;
                MenuSb.Clear();
                MenuSb.Append("Large Prop HP: ");
                MenuSb.Append(largeHp);
                UpdateStepperVisual(
                    _largeHpStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: largeHp > LargeHpPresets[0],
                    canStepUp: largeHp < LargeHpPresets[LargeHpPresets.Length - 1],
                    activeColor: largeHp != 150 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedSeekerDmg != seekerDmg)
            {
                _lastRenderedSeekerDmg = seekerDmg;
                MenuSb.Clear();
                MenuSb.Append("Seeker Melee Dmg: ");
                MenuSb.Append(seekerDmg);
                UpdateStepperVisual(
                    _seekerDmgStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: seekerDmg > SeekerDmgPresets[0],
                    canStepUp: seekerDmg < SeekerDmgPresets[SeekerDmgPresets.Length - 1],
                    activeColor: seekerDmg != 35 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedWhiffHp != whiffHp)
            {
                _lastRenderedWhiffHp = whiffHp;
                MenuSb.Clear();
                MenuSb.Append("Whiff Penalty: ");
                MenuSb.Append(whiffHp);
                MenuSb.Append(" HP");
                UpdateStepperVisual(
                    _whiffPenaltyStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: whiffHp > WhiffPenaltyPresets[0],
                    canStepUp: whiffHp < WhiffPenaltyPresets[WhiffPenaltyPresets.Length - 1],
                    activeColor: whiffHp != 5 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedMaxHiderSpeedHundredths != maxHiderSpeedHundredths)
            {
                _lastRenderedMaxHiderSpeedHundredths = maxHiderSpeedHundredths;
                int safeHundredths = Math.Max(0, maxHiderSpeedHundredths);
                MenuSb.Clear();
                MenuSb.Append("Max Hider Speed: ");
                MenuSb.Append(safeHundredths / 100);
                MenuSb.Append('.');
                int frac = safeHundredths % 100;
                if (frac < 10)
                {
                    MenuSb.Append('0');
                }
                MenuSb.Append(frac);
                MenuSb.Append('x');
                UpdateStepperVisual(
                    _maxHiderSpeedStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: maxHiderSpeed > MaxHiderSpeedPresets[0] + 0.005f,
                    canStepUp: maxHiderSpeed < MaxHiderSpeedPresets[MaxHiderSpeedPresets.Length - 1] - 0.005f,
                    activeColor: safeHundredths != 155 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedAutoTauntSec != autoTauntSec)
            {
                _lastRenderedAutoTauntSec = autoTauntSec;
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

                UpdateStepperVisual(
                    _autoTauntStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: autoTauntSec > AutoTauntPresets[0],
                    canStepUp: autoTauntSec < AutoTauntPresets[AutoTauntPresets.Length - 1],
                    activeColor: autoTauntSec != 60 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedEchoCdSec != echoCdSec)
            {
                _lastRenderedEchoCdSec = echoCdSec;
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

                UpdateStepperVisual(
                    _echoCdStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: echoCdSec > EchoCooldownPresets[0],
                    canStepUp: echoCdSec < EchoCooldownPresets[EchoCooldownPresets.Length - 1],
                    activeColor: echoCdSec <= 0 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedDecoyCharges != decoyCharges)
            {
                _lastRenderedDecoyCharges = decoyCharges;
                MenuSb.Clear();
                MenuSb.Append("Decoy Charges: ");
                MenuSb.Append(decoyCharges);
                UpdateStepperVisual(
                    _decoyChargesStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: decoyCharges > ChargeCountPresets[0],
                    canStepUp: decoyCharges < ChargeCountPresets[ChargeCountPresets.Length - 1],
                    activeColor: decoyCharges != 1 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedSmokeCharges != smokeCharges)
            {
                _lastRenderedSmokeCharges = smokeCharges;
                MenuSb.Clear();
                MenuSb.Append("Smoke Charges: ");
                MenuSb.Append(smokeCharges);
                UpdateStepperVisual(
                    _smokeChargesStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: smokeCharges > ChargeCountPresets[0],
                    canStepUp: smokeCharges < ChargeCountPresets[ChargeCountPresets.Length - 1],
                    activeColor: smokeCharges != 1 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedRouletteSec != rouletteSec)
            {
                _lastRenderedRouletteSec = rouletteSec;
                MenuSb.Clear();
                MenuSb.Append("Roulette Sec: ");
                MenuSb.Append(rouletteSec);
                MenuSb.Append('s');
                UpdateStepperVisual(
                    _rouletteSecStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: rouletteSec > RouletteSecPresets[0],
                    canStepUp: rouletteSec < RouletteSecPresets[RouletteSecPresets.Length - 1],
                    activeColor: rouletteSec != 30 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedMimicCount != mimicCount)
            {
                _lastRenderedMimicCount = mimicCount;
                MenuSb.Clear();
                MenuSb.Append("Doppelganger Mimics: ");
                MenuSb.Append(mimicCount);
                UpdateStepperVisual(
                    _mimicsStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: mimicCount > MimicCountPresets[0],
                    canStepUp: mimicCount < MimicCountPresets[MimicCountPresets.Length - 1],
                    activeColor: mimicCount != 15 ? ActiveRuleTextColor : DefaultButtonTextColor);
            }

            if (!_hasRenderedRules || _lastRenderedGuessWhoNpcs != guessWhoNpcs)
            {
                _lastRenderedGuessWhoNpcs = guessWhoNpcs;
                MenuSb.Clear();
                MenuSb.Append("Guess Who NPCs: ");
                MenuSb.Append(guessWhoNpcs);
                UpdateStepperVisual(
                    _guessWhoNpcsStepper,
                    MenuSb.ToString(),
                    isAdmin,
                    canStepDown: guessWhoNpcs > GuessWhoNpcPresets[0],
                    canStepUp: guessWhoNpcs < GuessWhoNpcPresets[GuessWhoNpcPresets.Length - 1],
                    activeColor: guessWhoNpcs != 30 ? ActiveRuleTextColor : DefaultButtonTextColor);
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

            if (!_hasRenderedRules || _lastRenderedWisplightOverlay != wisplightOverlay)
            {
                _lastRenderedWisplightOverlay = wisplightOverlay;
                if (_wisplightRuleText.IsValid)
                {
                    _wisplightRuleText.SetText(wisplightOverlay ? "Wisplight Shroud: ON" : "Wisplight Shroud: OFF");
                    _wisplightRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (wisplightOverlay ? EnabledToggleTextColor : DefaultButtonTextColor));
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

            if (!_hasRenderedRules || _lastRenderedWeatherFootprints != weatherFootprints)
            {
                _lastRenderedWeatherFootprints = weatherFootprints;
                if (_weatherFootprintsRuleText.IsValid)
                {
                    _weatherFootprintsRuleText.SetText(weatherFootprints ? "Weather Footprints: ON" : "Weather Footprints: OFF");
                    _weatherFootprintsRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (weatherFootprints ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            KeyCode mirageDecoyKey = PropHuntConfig.DecoyDropKey != null ? PropHuntConfig.DecoyDropKey.Value : KeyCode.X;
            if (!_hasRenderedRules || _lastRenderedMirageDecoySwap != mirageDecoySwap || _lastRenderedMirageDecoyKey != mirageDecoyKey)
            {
                _lastRenderedMirageDecoySwap = mirageDecoySwap;
                _lastRenderedMirageDecoyKey = mirageDecoyKey;
                if (_mirageDecoySwapRuleText.IsValid)
                {
                    string decoyKeyLabel = PropHuntConfig.FormatKeyCode(mirageDecoyKey);
                    _mirageDecoySwapRuleText.SetText(mirageDecoySwap
                        ? $"Mirage Swap [Alt+{decoyKeyLabel}]: ON"
                        : $"Mirage Swap [Alt+{decoyKeyLabel}]: OFF");
                    _mirageDecoySwapRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (mirageDecoySwap ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedBeehiveBoobyDecoys != beehiveBoobyDecoys)
            {
                _lastRenderedBeehiveBoobyDecoys = beehiveBoobyDecoys;
                if (_beehiveBoobyDecoysRuleText.IsValid)
                {
                    _beehiveBoobyDecoysRuleText.SetText(beehiveBoobyDecoys ? "Beehive Decoys: ON" : "Beehive Decoys: OFF");
                    _beehiveBoobyDecoysRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (beehiveBoobyDecoys ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedWardBell != wardBell)
            {
                _lastRenderedWardBell = wardBell;
                if (_wardBellRuleText.IsValid)
                {
                    _wardBellRuleText.SetText(wardBell ? "Dvergr Ward Bell: ON" : "Dvergr Ward Bell: OFF");
                    _wardBellRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (wardBell ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedTacticalRadar != tacticalRadar)
            {
                _lastRenderedTacticalRadar = tacticalRadar;
                if (_tacticalRadarRuleText.IsValid)
                {
                    _tacticalRadarRuleText.SetText(tacticalRadar ? "Tactical Radar: ON" : "Tactical Radar: OFF");
                    _tacticalRadarRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (tacticalRadar ? EnabledToggleTextColor : DefaultButtonTextColor));
                }
            }

            if (!_hasRenderedRules || _lastRenderedMusicStingers != musicStingers)
            {
                _lastRenderedMusicStingers = musicStingers;
                if (_musicStingersRuleText.IsValid)
                {
                    _musicStingersRuleText.SetText(musicStingers ? "Music & Audio: ON" : "Music & Audio: OFF");
                    _musicStingersRuleText.SetColor(!isAdmin
                        ? DisabledButtonTextColor
                        : (musicStingers ? EnabledToggleTextColor : DefaultButtonTextColor));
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

            string menuKeyStr = PropHuntConfig.FormatKeyCode(menuKey);
            string scoreboardKeyStr = PropHuntConfig.FormatKeyCode(scoreboardKey);
            string disguiseKeyStr = PropHuntConfig.FormatKeyCode(disguiseKey);
            string rotLeftKeyStr = PropHuntConfig.FormatKeyCode(rotLeftKey);
            string rotRightKeyStr = PropHuntConfig.FormatKeyCode(rotRightKey);
            string lockKeyStr = PropHuntConfig.FormatKeyCode(lockKey);
            string tauntKeyStr = PropHuntConfig.FormatKeyCode(tauntKey);
            string decoyKeyStr = PropHuntConfig.FormatKeyCode(decoyKey);
            string smokeKeyStr = PropHuntConfig.FormatKeyCode(smokeKey);
            string reconKeyStr = PropHuntConfig.FormatKeyCode(reconKey);
            string tackleKeyStr = PropHuntConfig.FormatKeyCode(tackleKey);
            string forsakenKeyStr = PropHuntConfig.FormatKeyCode(forsakenKey);
            string useKeyStr = PropHuntHud.GetUseKeyLabel();

            if (_guideModesBodyText.IsValid)
            {
                _guideModesBodyText.SetText(BuildGuideModesBodyText(disguiseKeyStr, useKeyStr));
            }

            GuideSb.Clear();
            GuideSb.Append('[');
            GuideSb.Append(menuKeyStr);
            GuideSb.Append("] Toggle Menu  |  [");
            GuideSb.Append(scoreboardKeyStr);
            GuideSb.AppendLine("] Hold Scoreboard  |  [1]-[3] Menu Tabs  |  [1]-[4] Pre-Hide Kits & Map Vote");

            GuideSb.Append("Hiders:  [");
            GuideSb.Append(disguiseKeyStr);
            GuideSb.Append("] Copy/Possess Prop  |  [");
            GuideSb.Append(rotLeftKeyStr);
            GuideSb.Append('/');
            GuideSb.Append(rotRightKeyStr);
            GuideSb.Append("] Rotate  |  [");
            GuideSb.Append(lockKeyStr);
            GuideSb.AppendLine("] Lock Position (Free Orbit Camera)");

            GuideSb.Append("Guess Who:  [");
            GuideSb.Append(disguiseKeyStr);
            GuideSb.Append("] Body-Swap NPC  |  [");
            GuideSb.Append(useKeyStr);
            GuideSb.AppendLine("] Rune-Touch Tasks  |  Seekers: 1.5x Innocent NPC Whiff");

            GuideSb.Append("Abilities:  [");
            GuideSb.Append(tauntKeyStr);
            GuideSb.Append("] Taunt  |  [");
            GuideSb.Append(decoyKeyStr);
            GuideSb.Append("] Decoy ([Alt+");
            GuideSb.Append(decoyKeyStr);
            GuideSb.Append("] Mirage Swap)  |  [");
            GuideSb.Append(smokeKeyStr);
            GuideSb.Append("] Smoke  |  [");
            GuideSb.Append(tackleKeyStr);
            GuideSb.Append("] Tackle  |  [");
            GuideSb.Append(forsakenKeyStr);
            GuideSb.AppendLine("] Forsaken Surge");

            GuideSb.Append("Seekers:  [1] Melee ([MMB] Special)  |  [2] Utility Gadget  |  [3] Lantern  |  [");
            GuideSb.Append(reconKeyStr);
            GuideSb.Append("] Echo Pulse  |  [");
            GuideSb.Append(useKeyStr);
            GuideSb.AppendLine("] Dvergr Ward Bell");

            GuideSb.AppendLine("Profiles & Studio:  /ph profile save|load|list|reset  |  [2] Live Balance Studio ([-]/[+])");

            GuideSb.Append("Spectators:  [LMB / RMB] Cycle Players  |  [WASD + Space / Ctrl] Free-Fly Camera");

            _guideControlsBodyText.SetText(GuideSb.ToString());
        }

        private static string BuildGuideModesBodyText(string disguiseKeyLabel, string useKeyLabel)
        {
            return
                "• Standard / Infected / Prop Roulette / Doppelganger: Classic hunt, respawn-as-Seeker, timed auto-morphs, or decoy-recharging mimic chaos.\n" +
                "• Tag Swap / Freeze Tag: Swap roles on tag before 0:00, or petrify Hiders while teammates stand near for 2s to rescue.\n" +
                "• Hunter Revenge / Odin's Storm / Wisplight Hunt: Small-prop Ankle-Biter tackles, shrinking lightning ring, or Mistlands shroud + Wisplight lanterns!\n" +
                $"• Guess Who: Blend into wandering Viking NPCs! Press [{disguiseKeyLabel}] to Body-Swap with an NPC, complete [{useKeyLabel}] Rune-Touch Tasks; Seekers suffer 1.5x Innocent NPC Whiff penalty!\n" +
                "• Grounded & Open-World Venues: Launch Grounded compounds on real terrain, Play Right Here in the open world, Real Valheim Villages, or SkyPlatform via [1]!";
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
            _lastRenderedPlacementMode = null;
            _lastRenderedBotCount = -1;
            _lastRenderedHiderBotCount = -1;
            _lastRenderedVenueReadinessLine = null;
            _hasRenderedSpectate = false;
            _lastRenderedShowSpectate = false;

            _hasRenderedRules = false;
            _lastRenderedProfileVersion = -1;
            _lastRenderedProfileIndex = -1;
            _lastRenderedWeather = (ArenaWeatherPreset)(-1);
            _lastRenderedTierFilter = (PropTierFilter)(-1);
            _lastRenderedMaxSwaps = int.MinValue;
            _lastRenderedSeekersOverride = -1;
            _lastRenderedLoadoutMode = (SeekerLoadoutMode)(-1);
            _lastRenderedPreHideSec = -1;
            _lastRenderedHuntSec = -1;
            _lastRenderedSmallHp = -1;
            _lastRenderedMediumHp = -1;
            _lastRenderedLargeHp = -1;
            _lastRenderedSeekerDmg = -1;
            _lastRenderedMaxHiderSpeedHundredths = -1;
            _lastRenderedAutoTauntSec = -1;
            _lastRenderedWhiffHp = -1;
            _lastRenderedRouletteSec = -1;
            _lastRenderedMimicCount = -1;
            _lastRenderedGuessWhoNpcs = -1;
            _lastRenderedDecoyCharges = -1;
            _lastRenderedSmokeCharges = -1;
            _lastRenderedEchoCdSec = -1;
            _lastRenderedAnkleBiter = false;
            _lastRenderedStormRing = false;
            _lastRenderedWisplightOverlay = false;
            _lastRenderedOdinRavens = false;
            _lastRenderedForsakenSurges = false;
            _lastRenderedPortalsMead = false;
            _lastRenderedWeatherFootprints = false;
            _lastRenderedMirageDecoySwap = false;
            _lastRenderedMirageDecoyKey = KeyCode.None;
            _lastRenderedBeehiveBoobyDecoys = false;
            _lastRenderedWardBell = false;
            _lastRenderedTacticalRadar = false;
            _lastRenderedMusicStingers = false;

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
            int minFontSize = 10,
            Vector2? anchor = null)
        {
            Vector2 resolvedAnchor = anchor ?? new Vector2(0.5f, 0.5f);
            Vector2 centerPivot = new Vector2(0.5f, 0.5f);
            GameObject go = GUIManager.Instance.CreateText(
                text,
                parent,
                resolvedAnchor,
                resolvedAnchor,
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
                rt.anchorMin = resolvedAnchor;
                rt.anchorMax = resolvedAnchor;
                rt.pivot = centerPivot;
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
            Action onClick,
            Vector2? anchor = null)
        {
            Vector2 resolvedAnchor = anchor ?? new Vector2(0.5f, 0.5f);
            Vector2 centerPivot = new Vector2(0.5f, 0.5f);
            GameObject go = GUIManager.Instance.CreateButton(
                label,
                parent,
                resolvedAnchor,
                resolvedAnchor,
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
                rt.anchorMin = resolvedAnchor;
                rt.anchorMax = resolvedAnchor;
                rt.pivot = centerPivot;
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
                labelRef.UiText.color = DefaultButtonTextColor;
            }
            else if (labelRef.TmpText != null)
            {
                labelRef.TmpText.fontSize = fontSize;
                labelRef.TmpText.enableAutoSizing = true;
                labelRef.TmpText.fontSizeMin = 9f;
                labelRef.TmpText.fontSizeMax = fontSize;
                labelRef.TmpText.alignment = TextAlignmentOptions.Center;
                labelRef.TmpText.richText = false;
                labelRef.TmpText.color = DefaultButtonTextColor;
            }

            Button btn = go.GetComponent<Button>();
            StyleWeatheredOakButton(go, btn);
            if (btn != null && onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            return btn;
        }

        private static void StyleWeatheredOakButton(GameObject buttonObj, Button btn)
        {
            if (buttonObj == null)
            {
                return;
            }

            Image bgImg = buttonObj.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.sprite = null;
                bgImg.type = Image.Type.Simple;
                bgImg.color = Color.white;
            }

            ApplyHammeredGoldOutline(buttonObj, HammeredGoldBorderColor, new Vector2(1.4f, -1.4f));

            if (btn != null)
            {
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock colors = btn.colors;
                colors.normalColor = ButtonOakNormalColor;
                colors.highlightedColor = ButtonOakHighlightColor;
                colors.pressedColor = ButtonOakPressedColor;
                colors.selectedColor = ButtonOakHighlightColor;
                colors.disabledColor = ButtonOakDisabledColor;
                colors.colorMultiplier = 1f;
                colors.fadeDuration = 0.08f;
                btn.colors = colors;
            }
        }

        private static void StyleAccentButton(
            Button btn,
            Color normalColor,
            Color highlightColor,
            Color pressedColor,
            Color borderColor)
        {
            if (btn == null)
            {
                return;
            }

            GameObject go = btn.gameObject;
            ApplyHammeredGoldOutline(go, borderColor, new Vector2(1.5f, -1.5f));

            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = btn.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = highlightColor;
            colors.pressedColor = pressedColor;
            colors.selectedColor = highlightColor;
            colors.disabledColor = ButtonOakDisabledColor;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            LabelRef lbl = ExtractLabelRef(go);
            if (lbl.UiText != null)
            {
                lbl.UiText.color = Color.white;
                lbl.UiText.fontStyle = FontStyle.Bold;
            }
            else if (lbl.TmpText != null)
            {
                lbl.TmpText.color = Color.white;
                lbl.TmpText.fontStyle = FontStyles.Bold;
            }
        }

        private static Outline ApplyHammeredGoldOutline(GameObject go, Color color, Vector2 distance)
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

        private static void CreateGoldDivider(string name, Transform parent, Vector2 position, float width)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(width, 1.5f);

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.784f, 0.608f, 0.235f, 0.65f);
            img.raycastTarget = false;
        }

        private static Image AttachLeadingButtonIcon(
            GameObject buttonObj,
            string iconName,
            Sprite sprite,
            float iconSize,
            float leftPad,
            float shiftTextRightPx)
        {
            if (buttonObj == null)
            {
                return null;
            }

            var iconGo = new GameObject(iconName, typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(buttonObj.transform, false);
            RectTransform rt = iconGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(leftPad, 0f);
            rt.sizeDelta = new Vector2(iconSize, iconSize);

            Image img = iconGo.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = sprite;
            img.enabled = sprite != null;

            if (shiftTextRightPx > 0.5f)
            {
                LabelRef lbl = ExtractLabelRef(buttonObj);
                RectTransform textRt = lbl.UiText != null
                    ? lbl.UiText.rectTransform
                    : (lbl.TmpText != null ? lbl.TmpText.rectTransform : null);
                if (textRt != null)
                {
                    textRt.offsetMin = new Vector2(textRt.offsetMin.x + shiftTextRightPx, textRt.offsetMin.y);
                }
            }

            return img;
        }

        private static Image AttachStepperBadgeIcon(
            StepperControl stepper,
            string iconName,
            Sprite sprite,
            float iconSize)
        {
            RectTransform labelRt = stepper.ValueLabel.UiText != null
                ? stepper.ValueLabel.UiText.rectTransform
                : (stepper.ValueLabel.TmpText != null ? stepper.ValueLabel.TmpText.rectTransform : null);
            if (labelRt == null || labelRt.parent == null)
            {
                return null;
            }

            var iconGo = new GameObject(iconName, typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(labelRt.parent, false);
            RectTransform rt = iconGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(3f, 0f);
            rt.sizeDelta = new Vector2(iconSize, iconSize);

            Image img = iconGo.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = sprite;
            img.enabled = sprite != null;

            labelRt.anchoredPosition = new Vector2(labelRt.anchoredPosition.x + (iconSize * 0.5f) + 2f, labelRt.anchoredPosition.y);
            labelRt.sizeDelta = new Vector2(Mathf.Max(40f, labelRt.sizeDelta.x - iconSize - 2f), labelRt.sizeDelta.y);
            return img;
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
                   Minimap.IsOpen() ||
                   (Chat.instance != null && Chat.instance.HasFocus());
        }

        private static string GetCachedMenuKeyLabel(KeyCode current)
        {
            if (_cachedMenuKeyLabel == null || _cachedMenuKey != current)
            {
                _cachedMenuKey = current;
                _cachedMenuKeyLabel = PropHuntHud.FormatKeyCode(current);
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
                case MatchMode.GuessWho:
                    return "guesswho";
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
