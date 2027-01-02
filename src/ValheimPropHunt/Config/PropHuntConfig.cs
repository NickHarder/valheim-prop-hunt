using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Config
{
    public static class PropHuntConfig
    {
        public const byte ConfigSyncProtocolVersion = 10;
        private const byte SyncProtocolVersion = ConfigSyncProtocolVersion;
        private const double DiskReloadDebounceSeconds = 0.5;
        private const double SelfWriteIgnoreMilliseconds = 750.0;

        public static ConfigEntry<float> PreHideSeconds { get; private set; }
        public static ConfigEntry<float> ActiveHuntSeconds { get; private set; }
        public static ConfigEntry<float> RoundEndSeconds { get; private set; }
        public static ConfigEntry<float> WrongHitPenaltyHp { get; private set; }
        public static ConfigEntry<float> SeekerMeleeDamage { get; private set; }
        public static ConfigEntry<float> SeekerHitHealHp { get; private set; }
        public static ConfigEntry<float> SeekerKillHealHp { get; private set; }
        public static ConfigEntry<float> TauntHealHp { get; private set; }
        public static ConfigEntry<float> DisguiseCooldownSeconds { get; private set; }
        public static ConfigEntry<float> TauntCooldownSeconds { get; private set; }
        public static ConfigEntry<float> AutoTauntReminderSeconds { get; private set; }
        public static ConfigEntry<float> FinalClimaxPulseSeconds { get; private set; }
        public static ConfigEntry<float> OverdriveTauntIntervalSeconds { get; private set; }
        public static ConfigEntry<float> PropRouletteIntervalSeconds { get; private set; }
        public static ConfigEntry<float> SeekerBaseHp { get; private set; }
        public static ConfigEntry<float> SeekerBaseStamina { get; private set; }
        public static ConfigEntry<float> HiderBaseStamina { get; private set; }
        public static ConfigEntry<float> SeekerSpeedMultiplier { get; private set; }
        public static ConfigEntry<float> OverdriveSeekerSpeedBonus { get; private set; }
        public static ConfigEntry<float> SmallPropHp { get; private set; }
        public static ConfigEntry<float> MediumPropHp { get; private set; }
        public static ConfigEntry<float> LargePropHp { get; private set; }
        public static ConfigEntry<int> DecoyChargesPerRound { get; private set; }
        public static ConfigEntry<int> SmokeChargesPerRound { get; private set; }
        public static ConfigEntry<float> ArenaCenterX { get; private set; }
        public static ConfigEntry<float> ArenaCenterZ { get; private set; }
        public static ConfigEntry<float> ArenaAltitudeY { get; private set; }
        public static ConfigEntry<string> ArenaPlacementMode { get; private set; }
        public static ConfigEntry<float> OpenWorldRadius { get; private set; }

        public static ConfigEntry<bool> PenalizeAirSwings { get; private set; }
        public static ConfigEntry<bool> InfectedMode { get; private set; }
        public static ConfigEntry<bool> ForceAutoTaunt { get; private set; }
        public static ConfigEntry<bool> AutoChainRounds { get; private set; }
        public static ConfigEntry<int> SelectedMatchMode { get; private set; }
        public static ConfigEntry<int> WeatherPreset { get; private set; }
        public static ConfigEntry<int> SeekerCountOverride { get; private set; }
        public static ConfigEntry<int> TierFilter { get; private set; }
        public static ConfigEntry<int> MaxHuntDisguiseSwaps { get; private set; }
        public static ConfigEntry<bool> AllowHiderJump { get; private set; }
        public static ConfigEntry<bool> AllowHiderSprint { get; private set; }
        public static ConfigEntry<int> LoadoutMode { get; private set; }
        public static ConfigEntry<int> DoppelgangerMimicCount { get; private set; }
        public static ConfigEntry<bool> PossessPropMode { get; private set; }
        public static ConfigEntry<bool> BoobyTrapDecoys { get; private set; }
        public static ConfigEntry<float> SeekerEchoCooldownSeconds { get; private set; }
        public static ConfigEntry<int> BotSeekerCount { get; private set; }
        public static ConfigEntry<bool> AnkleBiterEnabled { get; private set; }
        public static ConfigEntry<float> AnkleBiterCooldownSeconds { get; private set; }
        public static ConfigEntry<float> AnkleBiterStunSeconds { get; private set; }
        public static ConfigEntry<int> BotHiderCount { get; private set; }
        public static ConfigEntry<bool> OdinStormRingEnabled { get; private set; }
        public static ConfigEntry<float> OdinStormStartSeconds { get; private set; }
        public static ConfigEntry<float> OdinStormMinRadiusMeters { get; private set; }
        public static ConfigEntry<float> OdinStormDps { get; private set; }
        public static ConfigEntry<bool> OdinRavensEnabled { get; private set; }
        public static ConfigEntry<float> MuninCampThresholdSeconds { get; private set; }
        public static ConfigEntry<bool> ForsakenSurgesEnabled { get; private set; }
        public static ConfigEntry<float> ForsakenSurgeDurationSeconds { get; private set; }
        public static ConfigEntry<bool> WisplightHuntEnabled { get; private set; }
        public static ConfigEntry<bool> ArenaPortalsAndMeadEnabled { get; private set; }
        public static ConfigEntry<float> MaxHiderSpeedMultiplier { get; private set; }
        public static ConfigEntry<int> GuessWhoNpcCount { get; private set; }
        public static ConfigEntry<bool> WeatherFootprintsEnabled { get; private set; }
        public static ConfigEntry<bool> MirageDecoySwapEnabled { get; private set; }
        public static ConfigEntry<bool> BeehiveBoobyDecoysEnabled { get; private set; }
        public static ConfigEntry<bool> WardBellEnabled { get; private set; }
        public static ConfigEntry<bool> TacticalRadarEnabled { get; private set; }
        public static ConfigEntry<bool> MusicStingersEnabled { get; private set; }

        public static ConfigEntry<KeyCode> DisguiseKey { get; private set; }
        public static ConfigEntry<KeyCode> RotateLeftKey { get; private set; }
        public static ConfigEntry<KeyCode> RotateRightKey { get; private set; }
        public static ConfigEntry<KeyCode> LockPositionKey { get; private set; }
        public static ConfigEntry<KeyCode> TauntKey { get; private set; }
        public static ConfigEntry<KeyCode> DecoyDropKey { get; private set; }
        public static ConfigEntry<KeyCode> SmokePuffKey { get; private set; }
        public static ConfigEntry<KeyCode> TackleKey { get; private set; }
        public static ConfigEntry<KeyCode> ForsakenSurgeKey { get; private set; }
        public static ConfigEntry<KeyCode> ReconKey { get; private set; }
        public static ConfigEntry<KeyCode> ScoreboardKey { get; private set; }
        public static ConfigEntry<KeyCode> MenuKey { get; private set; }

        public static ConfigEntry<string> CustomWhitelistAdditions { get; private set; }
        public static ConfigEntry<string> CustomWhitelistExclusions { get; private set; }

        public static RulePreset ActiveRulePreset { get; private set; } = RulePreset.Classic;
        private static RulePreset _localRulePreset = RulePreset.Classic;

        private static Dictionary<string, string> _partyHubConfigSnapshot;
        private static RulePreset _partyHubRulePresetSnapshot = RulePreset.Classic;
        private static bool _hasPartyHubConfigSnapshot;

        public static bool HasPartyHubConfigSnapshot => _hasPartyHubConfigSnapshot;

        public static event Action OnServerConfigMutated;

        private static ConfigFile _boundConfig;
        private static bool _suppressSettingChangedEvent;

        private static readonly object WatcherLock = new object();
        private static FileSystemWatcher _fileWatcher;
        private static volatile bool _pendingDiskReload;
        private static long _lastDiskEventTicksUtc;
        private static long _ignoreDiskEventsUntilTicksUtc;

        private static bool _hasSyncedOverrides;
        private static float _syncPreHideSeconds;
        private static float _syncActiveHuntSeconds;
        private static float _syncRoundEndSeconds;
        private static float _syncWrongHitPenaltyHp;
        private static bool _syncPenalizeAirSwings;
        private static bool _syncInfectedMode;
        private static float _syncDisguiseCooldownSeconds;
        private static float _syncTauntCooldownSeconds;
        private static float _syncAutoTauntReminderSeconds;
        private static float _syncSeekerBaseHp;
        private static float _syncSeekerBaseStamina;
        private static float _syncHiderBaseStamina;
        private static float _syncSeekerSpeedMultiplier;
        private static float _syncSmallPropHp;
        private static float _syncMediumPropHp;
        private static float _syncLargePropHp;
        private static float _syncSeekerMeleeDamage;
        private static float _syncSeekerHitHealHp;
        private static float _syncSeekerKillHealHp;
        private static float _syncTauntHealHp;
        private static bool _syncForceAutoTaunt;
        private static float _syncFinalClimaxPulseSeconds;
        private static string _syncCustomWhitelistAdditions = string.Empty;
        private static string _syncCustomWhitelistExclusions = string.Empty;
        private static float _syncOverdriveTauntIntervalSeconds;
        private static float _syncOverdriveSeekerSpeedBonus;
        private static int _syncDecoyChargesPerRound;
        private static int _syncSmokeChargesPerRound;
        private static bool _syncAutoChainRounds;
        private static int _syncSelectedMatchMode;
        private static int _syncWeatherPreset;
        private static int _syncSeekerCountOverride;
        private static int _syncTierFilter;
        private static int _syncMaxHuntDisguiseSwaps;
        private static bool _syncAllowHiderJump = true;
        private static bool _syncAllowHiderSprint = true;
        private static int _syncLoadoutMode;
        private static float _syncPropRouletteIntervalSeconds;
        private static int _syncDoppelgangerMimicCount;
        private static bool _syncPossessPropMode;
        private static bool _syncBoobyTrapDecoys = true;
        private static float _syncSeekerEchoCooldownSeconds = 20f;
        private static int _syncBotSeekerCount;
        private static bool _syncAnkleBiterEnabled;
        private static float _syncAnkleBiterCooldownSeconds = 14f;
        private static float _syncAnkleBiterStunSeconds = 1.5f;
        private static int _syncBotHiderCount;
        private static bool _syncOdinStormRingEnabled;
        private static float _syncOdinStormStartSeconds = 90f;
        private static float _syncOdinStormMinRadiusMeters = 7.5f;
        private static float _syncOdinStormDps = 6f;
        private static bool _syncOdinRavensEnabled;
        private static float _syncMuninCampThresholdSeconds = 40f;
        private static bool _syncForsakenSurgesEnabled;
        private static float _syncForsakenSurgeDurationSeconds = 8f;
        private static bool _syncWisplightHuntEnabled;
        private static bool _syncArenaPortalsAndMeadEnabled;
        private static float _syncMaxHiderSpeedMultiplier = 1.55f;
        private static int _syncGuessWhoNpcCount = 30;
        private static bool _syncWeatherFootprintsEnabled = true;
        private static bool _syncMirageDecoySwapEnabled = true;
        private static bool _syncBeehiveBoobyDecoysEnabled = true;
        private static bool _syncWardBellEnabled = true;
        private static bool _syncTacticalRadarEnabled = true;
        private static bool _syncMusicStingersEnabled = true;

        public static float EffectivePreHideSeconds =>
            _hasSyncedOverrides ? _syncPreHideSeconds : (PreHideSeconds?.Value ?? 35f);

        public static float EffectiveActiveHuntSeconds =>
            _hasSyncedOverrides ? _syncActiveHuntSeconds : (ActiveHuntSeconds?.Value ?? 240f);

        public static float EffectiveRoundEndSeconds =>
            _hasSyncedOverrides ? _syncRoundEndSeconds : (RoundEndSeconds?.Value ?? 12f);

        public static float EffectiveWrongHitPenaltyHp =>
            _hasSyncedOverrides ? _syncWrongHitPenaltyHp : (WrongHitPenaltyHp?.Value ?? 5f);

        public static float EffectiveSeekerMeleeDamage =>
            _hasSyncedOverrides ? _syncSeekerMeleeDamage : (SeekerMeleeDamage?.Value ?? 35f);

        public static float EffectiveSeekerHitHealHp =>
            _hasSyncedOverrides ? _syncSeekerHitHealHp : (SeekerHitHealHp?.Value ?? 10f);

        public static float EffectiveSeekerKillHealHp =>
            _hasSyncedOverrides ? _syncSeekerKillHealHp : (SeekerKillHealHp?.Value ?? 25f);

        public static float EffectiveTauntHealHp =>
            _hasSyncedOverrides ? _syncTauntHealHp : (TauntHealHp?.Value ?? 8f);

        public static bool EffectivePenalizeAirSwings =>
            _hasSyncedOverrides ? _syncPenalizeAirSwings : (PenalizeAirSwings?.Value ?? false);

        public static bool EffectiveInfectedMode =>
            _hasSyncedOverrides ? _syncInfectedMode : (InfectedMode?.Value ?? false);

        public static bool EffectiveForceAutoTaunt =>
            _hasSyncedOverrides ? _syncForceAutoTaunt : (ForceAutoTaunt?.Value ?? true);

        public static float EffectiveDisguiseCooldownSeconds =>
            _hasSyncedOverrides ? _syncDisguiseCooldownSeconds : (DisguiseCooldownSeconds?.Value ?? 2f);

        public static float EffectiveTauntCooldownSeconds =>
            _hasSyncedOverrides ? _syncTauntCooldownSeconds : (TauntCooldownSeconds?.Value ?? 10f);

        public static float EffectiveAutoTauntReminderSeconds =>
            _hasSyncedOverrides ? _syncAutoTauntReminderSeconds : (AutoTauntReminderSeconds?.Value ?? 60f);

        public static float EffectiveFinalClimaxPulseSeconds =>
            _hasSyncedOverrides ? _syncFinalClimaxPulseSeconds : (FinalClimaxPulseSeconds?.Value ?? 30f);

        public static float EffectiveOverdriveTauntIntervalSeconds =>
            _hasSyncedOverrides ? _syncOverdriveTauntIntervalSeconds : (OverdriveTauntIntervalSeconds?.Value ?? 10f);

        public static float EffectiveSeekerBaseHp =>
            _hasSyncedOverrides ? _syncSeekerBaseHp : (SeekerBaseHp?.Value ?? 150f);

        public static float EffectiveSeekerBaseStamina =>
            _hasSyncedOverrides ? _syncSeekerBaseStamina : (SeekerBaseStamina?.Value ?? 150f);

        public static float EffectiveHiderBaseStamina =>
            _hasSyncedOverrides ? _syncHiderBaseStamina : (HiderBaseStamina?.Value ?? 140f);

        public static float EffectiveSeekerSpeedMultiplier =>
            _hasSyncedOverrides ? _syncSeekerSpeedMultiplier : (SeekerSpeedMultiplier?.Value ?? 1.07f);

        public static float EffectiveOverdriveSeekerSpeedBonus =>
            _hasSyncedOverrides ? _syncOverdriveSeekerSpeedBonus : (OverdriveSeekerSpeedBonus?.Value ?? 1.08f);

        public static float EffectiveSmallPropHp =>
            _hasSyncedOverrides ? _syncSmallPropHp : (SmallPropHp?.Value ?? 60f);

        public static float EffectiveMediumPropHp =>
            _hasSyncedOverrides ? _syncMediumPropHp : (MediumPropHp?.Value ?? 100f);

        public static float EffectiveLargePropHp =>
            _hasSyncedOverrides ? _syncLargePropHp : (LargePropHp?.Value ?? 150f);

        public static int EffectiveDecoyChargesPerRound =>
            _hasSyncedOverrides ? _syncDecoyChargesPerRound : (DecoyChargesPerRound?.Value ?? 1);

        public static int EffectiveSmokeChargesPerRound =>
            _hasSyncedOverrides ? _syncSmokeChargesPerRound : (SmokeChargesPerRound?.Value ?? 1);

        public static string EffectiveCustomWhitelistAdditions =>
            _hasSyncedOverrides ? _syncCustomWhitelistAdditions : (CustomWhitelistAdditions?.Value ?? string.Empty);

        public static string EffectiveCustomWhitelistExclusions =>
            _hasSyncedOverrides ? _syncCustomWhitelistExclusions : (CustomWhitelistExclusions?.Value ?? string.Empty);

        public static bool EffectiveAutoChainRounds =>
            _hasSyncedOverrides ? _syncAutoChainRounds : (AutoChainRounds?.Value ?? false);

        public static MatchMode EffectiveSelectedMatchMode
        {
            get
            {
                int raw = _hasSyncedOverrides
                    ? _syncSelectedMatchMode
                    : (SelectedMatchMode?.Value ?? (int)MatchMode.Standard);

                MatchMode mode = Enum.IsDefined(typeof(MatchMode), raw)
                    ? (MatchMode)raw
                    : MatchMode.Standard;

                if (mode.IsPractice())
                {
                    mode = MatchMode.Standard;
                }

                if (mode == MatchMode.Standard && EffectiveInfectedMode)
                {
                    return MatchMode.Infected;
                }

                return mode;
            }
        }

        public static ArenaWeatherPreset EffectiveWeatherPreset
        {
            get
            {
                int raw = _hasSyncedOverrides
                    ? _syncWeatherPreset
                    : (WeatherPreset?.Value ?? (int)ArenaWeatherPreset.ClearNoon);

                return Enum.IsDefined(typeof(ArenaWeatherPreset), raw)
                    ? (ArenaWeatherPreset)raw
                    : ArenaWeatherPreset.ClearNoon;
            }
        }

        public static int EffectiveSeekerCountOverride =>
            Mathf.Clamp(_hasSyncedOverrides ? _syncSeekerCountOverride : (SeekerCountOverride?.Value ?? 0), 0, 6);

        public static PropTierFilter EffectivePropTierFilter
        {
            get
            {
                int raw = _hasSyncedOverrides
                    ? _syncTierFilter
                    : (TierFilter?.Value ?? (int)PropTierFilter.All);

                return Enum.IsDefined(typeof(PropTierFilter), raw)
                    ? (PropTierFilter)raw
                    : PropTierFilter.All;
            }
        }

        public static int EffectiveMaxHuntDisguiseSwaps =>
            Mathf.Clamp(_hasSyncedOverrides ? _syncMaxHuntDisguiseSwaps : (MaxHuntDisguiseSwaps?.Value ?? -1), -1, 10);

        public static bool EffectiveAllowHiderJump =>
            _hasSyncedOverrides ? _syncAllowHiderJump : (AllowHiderJump?.Value ?? true);

        public static bool EffectiveAllowHiderSprint =>
            _hasSyncedOverrides ? _syncAllowHiderSprint : (AllowHiderSprint?.Value ?? true);

        public static SeekerLoadoutMode EffectiveLoadoutMode
        {
            get
            {
                int raw = _hasSyncedOverrides
                    ? _syncLoadoutMode
                    : (LoadoutMode?.Value ?? (int)SeekerLoadoutMode.MatchKitSelector);

                return Enum.IsDefined(typeof(SeekerLoadoutMode), raw)
                    ? (SeekerLoadoutMode)raw
                    : SeekerLoadoutMode.MatchKitSelector;
            }
        }

        public static float EffectivePropRouletteIntervalSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncPropRouletteIntervalSeconds : (PropRouletteIntervalSeconds?.Value ?? 30f),
                10f,
                120f);

        public static int EffectiveDoppelgangerMimicCount =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncDoppelgangerMimicCount : (DoppelgangerMimicCount?.Value ?? 15),
                3,
                35);

        public static bool EffectivePossessPropMode =>
            _hasSyncedOverrides ? _syncPossessPropMode : (PossessPropMode?.Value ?? false);

        public static bool EffectiveBoobyTrapDecoys =>
            _hasSyncedOverrides ? _syncBoobyTrapDecoys : (BoobyTrapDecoys?.Value ?? true);

        public static float EffectiveSeekerEchoCooldownSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncSeekerEchoCooldownSeconds : (SeekerEchoCooldownSeconds?.Value ?? 20f),
                0f,
                120f);

        public static int EffectiveBotSeekerCount =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncBotSeekerCount : (BotSeekerCount?.Value ?? 0),
                0,
                4);

        public static bool EffectiveAnkleBiterEnabled =>
            _hasSyncedOverrides ? _syncAnkleBiterEnabled : (AnkleBiterEnabled?.Value ?? false);

        public static float EffectiveAnkleBiterCooldownSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncAnkleBiterCooldownSeconds : (AnkleBiterCooldownSeconds?.Value ?? 14f),
                4f,
                60f);

        public static float EffectiveAnkleBiterStunSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncAnkleBiterStunSeconds : (AnkleBiterStunSeconds?.Value ?? 1.5f),
                0.5f,
                4f);

        public static int EffectiveBotHiderCount =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncBotHiderCount : (BotHiderCount?.Value ?? 0),
                0,
                6);

        public static bool EffectiveOdinStormRingEnabled =>
            _hasSyncedOverrides ? _syncOdinStormRingEnabled : (OdinStormRingEnabled?.Value ?? false);

        public static float EffectiveOdinStormStartSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncOdinStormStartSeconds : (OdinStormStartSeconds?.Value ?? 90f),
                20f,
                300f);

        public static float EffectiveOdinStormMinRadiusMeters =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncOdinStormMinRadiusMeters : (OdinStormMinRadiusMeters?.Value ?? 7.5f),
                4f,
                20f);

        public static float EffectiveOdinStormDps =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncOdinStormDps : (OdinStormDps?.Value ?? 6f),
                1f,
                30f);

        public static bool EffectiveOdinRavensEnabled =>
            _hasSyncedOverrides ? _syncOdinRavensEnabled : (OdinRavensEnabled?.Value ?? false);

        public static float EffectiveMuninCampThresholdSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncMuninCampThresholdSeconds : (MuninCampThresholdSeconds?.Value ?? 40f),
                15f,
                120f);

        public static bool EffectiveForsakenSurgesEnabled =>
            _hasSyncedOverrides ? _syncForsakenSurgesEnabled : (ForsakenSurgesEnabled?.Value ?? false);

        public static float EffectiveForsakenSurgeDurationSeconds =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncForsakenSurgeDurationSeconds : (ForsakenSurgeDurationSeconds?.Value ?? 8f),
                4f,
                15f);

        public static bool EffectiveWisplightHuntEnabled =>
            _hasSyncedOverrides ? _syncWisplightHuntEnabled : (WisplightHuntEnabled?.Value ?? false);

        public static bool EffectiveArenaPortalsAndMeadEnabled =>
            _hasSyncedOverrides ? _syncArenaPortalsAndMeadEnabled : (ArenaPortalsAndMeadEnabled?.Value ?? false);

        public static float EffectiveMaxHiderSpeedMultiplier =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncMaxHiderSpeedMultiplier : (MaxHiderSpeedMultiplier?.Value ?? 1.55f),
                1.05f,
                2.50f);

        public static int EffectiveGuessWhoNpcCount =>
            Mathf.Clamp(
                _hasSyncedOverrides ? _syncGuessWhoNpcCount : (GuessWhoNpcCount?.Value ?? 30),
                24,
                36);

        public static bool EffectiveWeatherFootprintsEnabled =>
            _hasSyncedOverrides ? _syncWeatherFootprintsEnabled : (WeatherFootprintsEnabled?.Value ?? true);

        public static bool EffectiveMirageDecoySwapEnabled =>
            _hasSyncedOverrides ? _syncMirageDecoySwapEnabled : (MirageDecoySwapEnabled?.Value ?? true);

        public static bool EffectiveBeehiveBoobyDecoysEnabled =>
            _hasSyncedOverrides ? _syncBeehiveBoobyDecoysEnabled : (BeehiveBoobyDecoysEnabled?.Value ?? true);

        public static bool EffectiveWardBellEnabled =>
            _hasSyncedOverrides ? _syncWardBellEnabled : (WardBellEnabled?.Value ?? true);

        public static bool EffectiveTacticalRadarEnabled =>
            _hasSyncedOverrides ? _syncTacticalRadarEnabled : (TacticalRadarEnabled?.Value ?? true);

        public static bool EffectiveMusicStingersEnabled =>
            _hasSyncedOverrides ? _syncMusicStingersEnabled : (MusicStingersEnabled?.Value ?? true);

        public static bool EffectiveWisplightActive =>
            EffectiveSelectedMatchMode == MatchMode.WispHunt || EffectiveWisplightHuntEnabled;

        public static string EffectiveArenaPlacementMode =>
            NormalizePlacementMode(ArenaPlacementMode?.Value);

        public static bool IsGroundedPlacementMode =>
            string.Equals(EffectiveArenaPlacementMode, "Grounded", StringComparison.OrdinalIgnoreCase);

        public static bool IsOpenWorldPlacementMode =>
            string.Equals(EffectiveArenaPlacementMode, "OpenWorld", StringComparison.OrdinalIgnoreCase);

        public static bool IsSkyPlatformPlacementMode =>
            string.Equals(EffectiveArenaPlacementMode, "SkyPlatform", StringComparison.OrdinalIgnoreCase);

        public static float EffectiveOpenWorldRadius =>
            Mathf.Clamp(OpenWorldRadius?.Value ?? 42f, 25f, 65f);

        public static string NormalizePlacementMode(string raw)
        {
            return TryParsePlacementMode(raw, out string canonical) ? canonical : "Grounded";
        }

        public static bool TryParsePlacementMode(string raw, out string canonical)
        {
            canonical = "Grounded";
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            switch (PropCatalog.NormalizeToken(raw))
            {
                case "grounded":
                case "ground":
                case "terrain":
                case "biome":
                    canonical = "Grounded";
                    return true;
                case "openworld":
                case "open":
                case "natural":
                case "world":
                    canonical = "OpenWorld";
                    return true;
                case "skyplatform":
                case "sky":
                case "platform":
                    canonical = "SkyPlatform";
                    return true;
                default:
                    return false;
            }
        }

        private static ConfigurationManagerAttributes AdminOnlyTag() =>
            new ConfigurationManagerAttributes { IsAdminOnly = true };

        public static void Bind(ConfigFile config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (_boundConfig != null)
            {
                _boundConfig.SettingChanged -= HandleConfigSettingChanged;
            }

            _boundConfig = config;

            // Timers (Server-Authoritative)
            PreHideSeconds = config.Bind(
                "Timers",
                "PreHideSeconds",
                35f,
                new ConfigDescription(
                    "Duration (seconds) of the pre-round hiding phase while Seekers are blindfolded.",
                    new AcceptableValueRange<float>(5f, 180f),
                    AdminOnlyTag()));

            ActiveHuntSeconds = config.Bind(
                "Timers",
                "ActiveHuntSeconds",
                240f,
                new ConfigDescription(
                    "Duration (seconds) of the active hunt phase.",
                    new AcceptableValueRange<float>(30f, 900f),
                    AdminOnlyTag()));

            RoundEndSeconds = config.Bind(
                "Timers",
                "RoundEndSeconds",
                12f,
                new ConfigDescription(
                    "Duration (seconds) to display round results before resetting.",
                    new AcceptableValueRange<float>(3f, 60f),
                    AdminOnlyTag()));

            DisguiseCooldownSeconds = config.Bind(
                "Timers",
                "DisguiseCooldownSeconds",
                2f,
                new ConfigDescription(
                    "Cooldown (seconds) between changing prop disguises during a round.",
                    new AcceptableValueRange<float>(0f, 30f),
                    AdminOnlyTag()));

            TauntCooldownSeconds = config.Bind(
                "Timers",
                "TauntCooldownSeconds",
                10f,
                new ConfigDescription(
                    "Cooldown (seconds) between manual 3D spatial prop taunts.",
                    new AcceptableValueRange<float>(1f, 60f),
                    AdminOnlyTag()));

            AutoTauntReminderSeconds = config.Bind(
                "Timers",
                "AutoTauntReminderSeconds",
                60f,
                new ConfigDescription(
                    "Seconds without a manual taunt before prompting or triggering a periodic taunt reminder (0 disables).",
                    new AcceptableValueRange<float>(0f, 300f),
                    AdminOnlyTag()));

            FinalClimaxPulseSeconds = config.Bind(
                "Timers",
                "FinalClimaxPulseSeconds",
                30f,
                new ConfigDescription(
                    "Remaining hunt seconds at which Hunt Overdrive activates and Hiders emit climax sound pulses (0 disables).",
                    new AcceptableValueRange<float>(0f, 120f),
                    AdminOnlyTag()));

            OverdriveTauntIntervalSeconds = config.Bind(
                "Timers",
                "OverdriveTauntIntervalSeconds",
                10f,
                new ConfigDescription(
                    "Forced auto-taunt interval (seconds) for Hiders during the Hunt Overdrive climax window.",
                    new AcceptableValueRange<float>(4f, 30f),
                    AdminOnlyTag()));

            PropRouletteIntervalSeconds = config.Bind(
                "Timers",
                "PropRouletteIntervalSeconds",
                30f,
                new ConfigDescription(
                    "Interval (seconds) between automatic random prop morphs in Prop Roulette mode.",
                    new AcceptableValueRange<float>(10f, 120f),
                    AdminOnlyTag()));

            // Combat & Rules (Server-Authoritative)
            WrongHitPenaltyHp = config.Bind(
                "Combat",
                "WrongHitPenaltyHp",
                5f,
                new ConfigDescription(
                    "HP lost by a Seeker per swing that strikes non-Hider props without hitting a Hider.",
                    new AcceptableValueRange<float>(0f, 50f),
                    AdminOnlyTag()));

            SeekerMeleeDamage = config.Bind(
                "Combat",
                "SeekerMeleeDamage",
                35f,
                new ConfigDescription(
                    "Normalized melee damage dealt by Seekers to Hiders per hit.",
                    new AcceptableValueRange<float>(10f, 150f),
                    AdminOnlyTag()));

            SeekerHitHealHp = config.Bind(
                "Combat",
                "SeekerHitHealHp",
                10f,
                new ConfigDescription(
                    "HP restored to a Seeker when landing a melee hit on a Hider.",
                    new AcceptableValueRange<float>(0f, 100f),
                    AdminOnlyTag()));

            SeekerKillHealHp = config.Bind(
                "Combat",
                "SeekerKillHealHp",
                25f,
                new ConfigDescription(
                    "Bonus HP restored to a Seeker when eliminating a Hider.",
                    new AcceptableValueRange<float>(0f, 150f),
                    AdminOnlyTag()));

            TauntHealHp = config.Bind(
                "Combat",
                "TauntHealHp",
                8f,
                new ConfigDescription(
                    "HP restored to a Hider when manually triggering a spatial taunt during Active Hunt.",
                    new AcceptableValueRange<float>(0f, 50f),
                    AdminOnlyTag()));

            PenalizeAirSwings = config.Bind(
                "Combat",
                "PenalizeAirSwings",
                false,
                new ConfigDescription(
                    "If true, pure air swings also deduct WrongHitPenaltyHp.",
                    null,
                    AdminOnlyTag()));

            InfectedMode = config.Bind(
                "Rules",
                "InfectedMode",
                false,
                new ConfigDescription(
                    "If true, eliminated Hiders respawn as Seekers instead of becoming Spectators.",
                    null,
                    AdminOnlyTag()));

            ForceAutoTaunt = config.Bind(
                "Rules",
                "ForceAutoTaunt",
                true,
                new ConfigDescription(
                    "If true, periodic auto-taunt emits a spatial sound automatically instead of only displaying a reminder.",
                    null,
                    AdminOnlyTag()));

            AutoChainRounds = config.Bind(
                "Rules",
                "AutoChainRounds",
                false,
                new ConfigDescription(
                    "If true, automatically start the next Prop Hunt round after Round End.",
                    null,
                    AdminOnlyTag()));

            SelectedMatchMode = config.Bind(
                "Rules",
                "SelectedMatchMode",
                (int)MatchMode.Standard,
                new ConfigDescription(
                    "Competitive game mode (0=Standard, 3=Infected, 4=PropRoulette, 5=Doppelganger, 6=TagSwap, 7=FreezeTag, 8=HunterRevenge, 9=StormRoyale, 10=WispHunt, 11=GuessWho).",
                    new AcceptableValueRange<int>(0, 11),
                    AdminOnlyTag()));

            WeatherPreset = config.Bind(
                "Rules",
                "WeatherPreset",
                (int)ArenaWeatherPreset.ClearNoon,
                new ConfigDescription(
                    "Sky arena weather & lighting preset (0=ClearNoon, 1=GoldenSunset, 2=MidnightTorchlight, 3=MistyFog, 4=Thunderstorm, 5=Blizzard).",
                    new AcceptableValueRange<int>(0, 5),
                    AdminOnlyTag()));

            SeekerCountOverride = config.Bind(
                "Rules",
                "SeekerCountOverride",
                0,
                new ConfigDescription(
                    "Explicit starting Seeker count (0 = automatic scaling by player count & mode).",
                    new AcceptableValueRange<int>(0, 6),
                    AdminOnlyTag()));

            TierFilter = config.Bind(
                "Rules",
                "TierFilter",
                (int)PropTierFilter.All,
                new ConfigDescription(
                    "Allowed prop size tiers (0=All, 1=SmallOnly, 2=MediumOnly, 3=LargeOnly, 4=SmallAndMedium, 5=MediumAndLarge).",
                    new AcceptableValueRange<int>(0, 5),
                    AdminOnlyTag()));

            MaxHuntDisguiseSwaps = config.Bind(
                "Rules",
                "MaxHuntDisguiseSwaps",
                -1,
                new ConfigDescription(
                    "Maximum manual disguise swaps allowed per Hider during Active Hunt (-1 = unlimited, 0 = locked after PreHide).",
                    new AcceptableValueRange<int>(-1, 10),
                    AdminOnlyTag()));

            AllowHiderJump = config.Bind(
                "Rules",
                "AllowHiderJump",
                true,
                new ConfigDescription(
                    "If false, disguised Hiders cannot jump.",
                    null,
                    AdminOnlyTag()));

            AllowHiderSprint = config.Bind(
                "Rules",
                "AllowHiderSprint",
                true,
                new ConfigDescription(
                    "If false, disguised Hiders cannot sprint.",
                    null,
                    AdminOnlyTag()));

            LoadoutMode = config.Bind(
                "Rules",
                "LoadoutMode",
                (int)SeekerLoadoutMode.MatchKitSelector,
                new ConfigDescription(
                    "Seeker loadout system (0=MatchKitSelector temporary kits, 1=SurvivalGearNormalized).",
                    new AcceptableValueRange<int>(0, 1),
                    AdminOnlyTag()));

            DoppelgangerMimicCount = config.Bind(
                "Rules",
                "DoppelgangerMimicCount",
                15,
                new ConfigDescription(
                    "Number of extra arena mimic props spawned in Doppelganger mode.",
                    new AcceptableValueRange<int>(3, 35),
                    AdminOnlyTag()));

            PossessPropMode = config.Bind(
                "Rules",
                "PossessPropMode",
                false,
                new ConfigDescription(
                    "If true, Hiders take over and remove the sampled arena prop instead of cloning it.",
                    null,
                    AdminOnlyTag()));

            BotSeekerCount = config.Bind(
                "Rules",
                "BotSeekerCount",
                0,
                new ConfigDescription(
                    "Number of AI Bot Seekers spawned to patrol and hunt alongside player Seekers.",
                    new AcceptableValueRange<int>(0, 4),
                    AdminOnlyTag()));

            BotHiderCount = config.Bind(
                "Rules",
                "BotHiderCount",
                0,
                new ConfigDescription(
                    "Number of AI Bot Hiders spawned to disguise and hide alongside player Hiders.",
                    new AcceptableValueRange<int>(0, 6),
                    AdminOnlyTag()));

            OdinStormRingEnabled = config.Bind(
                "Rules",
                "OdinStormRingEnabled",
                false,
                new ConfigDescription(
                    "If true, Odin's Storm Ring shrinks inward during the late hunt across all modes (always active in StormRoyale).",
                    null,
                    AdminOnlyTag()));

            OdinStormStartSeconds = config.Bind(
                "Rules",
                "OdinStormStartSeconds",
                90f,
                new ConfigDescription(
                    "Remaining hunt seconds at which Odin's Storm Ring begins shrinking inward.",
                    new AcceptableValueRange<float>(20f, 300f),
                    AdminOnlyTag()));

            OdinStormMinRadiusMeters = config.Bind(
                "Rules",
                "OdinStormMinRadiusMeters",
                7.5f,
                new ConfigDescription(
                    "Minimum final safe radius (meters) of Odin's Storm Ring when the hunt timer reaches zero.",
                    new AcceptableValueRange<float>(4f, 20f),
                    AdminOnlyTag()));

            OdinStormDps = config.Bind(
                "Rules",
                "OdinStormDps",
                6f,
                new ConfigDescription(
                    "Damage per second dealt to Hiders caught outside Odin's Storm Ring.",
                    new AcceptableValueRange<float>(1f, 30f),
                    AdminOnlyTag()));

            // Stats & Health Tiers (Server-Authoritative)
            SeekerBaseHp = config.Bind(
                "Stats",
                "SeekerBaseHp",
                150f,
                new ConfigDescription(
                    "Normalized max HP for Seekers during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 500f),
                    AdminOnlyTag()));

            SeekerBaseStamina = config.Bind(
                "Stats",
                "SeekerBaseStamina",
                150f,
                new ConfigDescription(
                    "Normalized max stamina for Seekers during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 400f),
                    AdminOnlyTag()));

            HiderBaseStamina = config.Bind(
                "Stats",
                "HiderBaseStamina",
                140f,
                new ConfigDescription(
                    "Normalized max stamina for Hiders during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 400f),
                    AdminOnlyTag()));

            SeekerSpeedMultiplier = config.Bind(
                "Stats",
                "SeekerSpeedMultiplier",
                1.07f,
                new ConfigDescription(
                    "Movement speed multiplier applied to Seekers during Active Hunt.",
                    new AcceptableValueRange<float>(1.00f, 1.25f),
                    AdminOnlyTag()));

            OverdriveSeekerSpeedBonus = config.Bind(
                "Stats",
                "OverdriveSeekerSpeedBonus",
                1.08f,
                new ConfigDescription(
                    "Additional movement speed multiplier applied to Seekers during Hunt Overdrive.",
                    new AcceptableValueRange<float>(1.00f, 1.25f),
                    AdminOnlyTag()));

            SmallPropHp = config.Bind(
                "Stats",
                "SmallPropHp",
                60f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Small props.",
                    new AcceptableValueRange<float>(10f, 300f),
                    AdminOnlyTag()));

            MediumPropHp = config.Bind(
                "Stats",
                "MediumPropHp",
                100f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Medium props.",
                    new AcceptableValueRange<float>(20f, 400f),
                    AdminOnlyTag()));

            LargePropHp = config.Bind(
                "Stats",
                "LargePropHp",
                150f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Large props.",
                    new AcceptableValueRange<float>(30f, 500f),
                    AdminOnlyTag()));

            DecoyChargesPerRound = config.Bind(
                "Abilities",
                "DecoyChargesPerRound",
                1,
                new ConfigDescription(
                    "Number of Decoy Prop Drop charges granted to each Hider per round.",
                    new AcceptableValueRange<int>(0, 5),
                    AdminOnlyTag()));

            SmokeChargesPerRound = config.Bind(
                "Abilities",
                "SmokeChargesPerRound",
                1,
                new ConfigDescription(
                    "Number of Smoke Puff escape charges granted to each Hider per round.",
                    new AcceptableValueRange<int>(0, 5),
                    AdminOnlyTag()));

            BoobyTrapDecoys = config.Bind(
                "Abilities",
                "BoobyTrapDecoys",
                true,
                new ConfigDescription(
                    "If true, Seekers who strike a Hider's clone decoy trigger a blinding/staggering booby-trap penalty.",
                    null,
                    AdminOnlyTag()));

            SeekerEchoCooldownSeconds = config.Bind(
                "Abilities",
                "SeekerEchoCooldownSeconds",
                20f,
                new ConfigDescription(
                    "Cooldown (seconds) for Seeker Echo Pulse / Recon ability (0 disables).",
                    new AcceptableValueRange<float>(0f, 120f),
                    AdminOnlyTag()));

            AnkleBiterEnabled = config.Bind(
                "Abilities",
                "AnkleBiterEnabled",
                false,
                new ConfigDescription(
                    "If true, Small-prop Hiders can perform an Ankle-Biter Tackle to stun nearby Seekers (always active in HunterRevenge).",
                    null,
                    AdminOnlyTag()));

            AnkleBiterCooldownSeconds = config.Bind(
                "Abilities",
                "AnkleBiterCooldownSeconds",
                14f,
                new ConfigDescription(
                    "Cooldown (seconds) between Small-prop Ankle-Biter Tackle attempts.",
                    new AcceptableValueRange<float>(4f, 60f),
                    AdminOnlyTag()));

            AnkleBiterStunSeconds = config.Bind(
                "Abilities",
                "AnkleBiterStunSeconds",
                1.5f,
                new ConfigDescription(
                    "Stun duration (seconds) inflicted on a Seeker struck by an Ankle-Biter Tackle.",
                    new AcceptableValueRange<float>(0.5f, 4f),
                    AdminOnlyTag()));

            OdinRavensEnabled = config.Bind(
                "Abilities",
                "OdinRavensEnabled",
                false,
                new ConfigDescription(
                    "If true, Hugin & Munin swoop over the arena to warn of camping Hiders and grant Seekers atmospheric hints.",
                    null,
                    AdminOnlyTag()));

            MuninCampThresholdSeconds = config.Bind(
                "Abilities",
                "MuninCampThresholdSeconds",
                40f,
                new ConfigDescription(
                    "Seconds a Hider can remain stationary before Munin swoops overhead to betray their area.",
                    new AcceptableValueRange<float>(15f, 120f),
                    AdminOnlyTag()));

            ForsakenSurgesEnabled = config.Bind(
                "Abilities",
                "ForsakenSurgesEnabled",
                false,
                new ConfigDescription(
                    "If true, Hiders and Seekers build Forsaken Charge during the hunt to unleash Eikthyr's Bolt or Bonemass's Resolve.",
                    null,
                    AdminOnlyTag()));

            ForsakenSurgeDurationSeconds = config.Bind(
                "Abilities",
                "ForsakenSurgeDurationSeconds",
                8f,
                new ConfigDescription(
                    "Active duration (seconds) of a triggered Forsaken Surge ability.",
                    new AcceptableValueRange<float>(4f, 15f),
                    AdminOnlyTag()));

            // Gameplay Mutators (Server-Authoritative)
            WisplightHuntEnabled = config.Bind(
                "Gameplay",
                "WisplightHuntEnabled",
                false,
                new ConfigDescription(
                    "If true, enables Mistlands shroud fog and Seeker Dvergr Wisplights across all competitive modes (always active in WispHunt).",
                    null,
                    AdminOnlyTag()));

            ArenaPortalsAndMeadEnabled = config.Bind(
                "Gameplay",
                "ArenaPortalsAndMeadEnabled",
                false,
                new ConfigDescription(
                    "If true, spawns paired Arena Portals and consumable Mead pickups around the sky arena.",
                    null,
                    AdminOnlyTag()));

            MaxHiderSpeedMultiplier = config.Bind(
                "Gameplay",
                "MaxHiderSpeedMultiplier",
                1.55f,
                new ConfigDescription(
                    "Upper speed multiplier cap applied to Hiders when stacking multiple speed bursts (taunt, smoke, Forsaken, Mead).",
                    new AcceptableValueRange<float>(1.05f, 2.50f),
                    AdminOnlyTag()));

            GuessWhoNpcCount = config.Bind(
                "Gameplay",
                "GuessWhoNpcCount",
                30,
                new ConfigDescription(
                    "Number of wandering Dvergr & Viking villager crowd NPCs spawned in Guess Who mode.",
                    new AcceptableValueRange<int>(24, 36),
                    AdminOnlyTag()));

            WeatherFootprintsEnabled = config.Bind(
                "Gameplay",
                "WeatherFootprintsEnabled",
                true,
                new ConfigDescription(
                    "If true, moving Hiders leave short-lived frost/mud footprints during wet or snowy weather (suppressed near lit hearths or as fire props).",
                    null,
                    AdminOnlyTag()));

            MirageDecoySwapEnabled = config.Bind(
                "Gameplay",
                "MirageDecoySwapEnabled",
                true,
                new ConfigDescription(
                    "If true, Hiders can press Alt+X to swap positions atomically with their active decoy clone.",
                    null,
                    AdminOnlyTag()));

            BeehiveBoobyDecoysEnabled = config.Bind(
                "Gameplay",
                "BeehiveBoobyDecoysEnabled",
                true,
                new ConfigDescription(
                    "If true, striking a Beehive prop or armed Beehive Booby-Decoy unleashes a short distracting bee swarm on the Seeker.",
                    null,
                    AdminOnlyTag()));

            WardBellEnabled = config.Bind(
                "Gameplay",
                "WardBellEnabled",
                true,
                new ConfigDescription(
                    "If true, spawns a central Dvergr Ward Recon Bell that Seekers can ring to shiver nearby Hiders while granting affected Hiders bonus Forsaken charge.",
                    null,
                    AdminOnlyTag()));

            TacticalRadarEnabled = config.Bind(
                "Gameplay",
                "TacticalRadarEnabled",
                true,
                new ConfigDescription(
                    "If true, replaces the small Valheim minimap with a live role-filtered 128x128 tactical radar during active matches.",
                    null,
                    AdminOnlyTag()));

            MusicStingersEnabled = config.Bind(
                "Gameplay",
                "MusicStingersEnabled",
                true,
                new ConfigDescription(
                    "If true, enables dynamic Valheim MusicMan tension stingers and indoor sky-arena wind dampening during matches.",
                    null,
                    AdminOnlyTag()));

            // Sky Arena (Server-Authoritative)
            ArenaCenterX = config.Bind(
                "Arena",
                "ArenaCenterX",
                4096f,
                new ConfigDescription(
                    "World X coordinate for sky arena instantiation.",
                    null,
                    AdminOnlyTag()));

            ArenaCenterZ = config.Bind(
                "Arena",
                "ArenaCenterZ",
                4096f,
                new ConfigDescription(
                    "World Z coordinate for sky arena instantiation.",
                    null,
                    AdminOnlyTag()));

            ArenaAltitudeY = config.Bind(
                "Arena",
                "ArenaAltitudeY",
                5600f,
                new ConfigDescription(
                    "World Y altitude for sky arenas (must stay safely above Y=5000m vanilla dungeons).",
                    new AcceptableValueRange<float>(5500f, 6500f),
                    AdminOnlyTag()));

            ArenaPlacementMode = config.Bind(
                "Arena",
                "ArenaPlacementMode",
                "Grounded",
                new ConfigDescription(
                    "Arena placement mode: Grounded (built-in arenas on real Valheim terrain), OpenWorld (natural Valheim terrain with Viking camp props), or SkyPlatform (legacy sky altitude).",
                    new AcceptableValueList<string>("Grounded", "OpenWorld", "SkyPlatform"),
                    AdminOnlyTag()));

            OpenWorldRadius = config.Bind(
                "Arena",
                "OpenWorldRadius",
                42f,
                new ConfigDescription(
                    "Playable Storm Ring radius (meters) for OpenWorld and /ph here matches.",
                    new AcceptableValueRange<float>(25f, 65f),
                    AdminOnlyTag()));

            // Keybinds (Client-Local — NOT AdminOnly)
            DisguiseKey = config.Bind(
                "Controls",
                "DisguiseKey",
                KeyCode.G,
                "Key pressed by Hiders to sample and disguise as the targeted prop.");

            RotateLeftKey = config.Bind(
                "Controls",
                "RotateLeftKey",
                KeyCode.Q,
                "Key to rotate the locked prop disguise counter-clockwise.");

            RotateRightKey = config.Bind(
                "Controls",
                "RotateRightKey",
                KeyCode.E,
                "Key to rotate the locked prop disguise clockwise.");

            LockPositionKey = config.Bind(
                "Controls",
                "LockPositionKey",
                KeyCode.F,
                "Key to freeze/unfreeze the disguised prop's world position.");

            TauntKey = config.Bind(
                "Controls",
                "TauntKey",
                KeyCode.T,
                "Key pressed by Hiders to play a 3D spatial taunt.");

            DecoyDropKey = config.Bind(
                "Controls",
                "DecoyDropKey",
                KeyCode.X,
                "Key pressed by disguised Hiders to drop a fake prop decoy clone.");

            SmokePuffKey = config.Bind(
                "Controls",
                "SmokePuffKey",
                KeyCode.C,
                "Key pressed by Hiders to trigger a Smoke Puff escape burst.");

            TackleKey = config.Bind(
                "Controls",
                "TackleKey",
                KeyCode.K,
                "Hider key to perform a Small-prop Ankle-Biter Tackle during Hunter Revenge or Overdrive.");

            ForsakenSurgeKey = config.Bind(
                "Controls",
                "ForsakenSurgeKey",
                KeyCode.U,
                "Key pressed at 100% Forsaken Charge to unleash Eikthyr's Bolt (Hiders) or Bonemass's Resolve (Seekers).");

            ReconKey = config.Bind(
                "Controls",
                "ReconKey",
                KeyCode.R,
                "Key pressed by Seekers to trigger the Echo Pulse recon scan (or Hiders for recon toggle).");

            ScoreboardKey = config.Bind(
                "Controls",
                "ScoreboardKey",
                KeyCode.F3,
                "Key held to view the Prop Hunt match scoreboard.");

            MenuKey = config.Bind(
                "Controls",
                "MenuKey",
                KeyCode.F4,
                "Key pressed to toggle the Prop Hunt lobby/match menu.");

            // Custom Whitelist Overrides (Server-Authoritative)
            CustomWhitelistAdditions = config.Bind(
                "Whitelist",
                "CustomWhitelistAdditions",
                string.Empty,
                new ConfigDescription(
                    "Comma-separated prefab names (or prefab:tier like piece_barrel:Small) added to the prop whitelist.",
                    null,
                    AdminOnlyTag()));

            CustomWhitelistExclusions = config.Bind(
                "Whitelist",
                "CustomWhitelistExclusions",
                string.Empty,
                new ConfigDescription(
                    "Comma-separated prefab names excluded from the default prop whitelist.",
                    null,
                    AdminOnlyTag()));

            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);

            config.SettingChanged += HandleConfigSettingChanged;
        }

        public static void EnableFileWatcher(ConfigFile config)
        {
            DisposeFileWatcher();
            if (config == null || string.IsNullOrWhiteSpace(config.ConfigFilePath))
            {
                return;
            }

            _boundConfig = config;
            string configPath = config.ConfigFilePath;
            string directory = Path.GetDirectoryName(configPath);
            string fileName = Path.GetFileName(configPath);
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(fileName) || !Directory.Exists(directory))
            {
                return;
            }

            try
            {
                lock (WatcherLock)
                {
                    var watcher = new FileSystemWatcher(directory, fileName)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
                        IncludeSubdirectories = false
                    };
                    watcher.Changed += OnConfigFileChanged;
                    watcher.Created += OnConfigFileChanged;
                    watcher.Renamed += OnConfigFileRenamed;
                    watcher.EnableRaisingEvents = true;
                    _fileWatcher = watcher;
                }
            }
            catch (Exception ex)
            {
                Jotunn.Logger.LogWarning($"[PropHuntConfig] Could not enable config FileSystemWatcher: {ex.Message}");
            }
        }

        public static void DisposeFileWatcher()
        {
            lock (WatcherLock)
            {
                if (_fileWatcher != null)
                {
                    try
                    {
                        _fileWatcher.EnableRaisingEvents = false;
                        _fileWatcher.Changed -= OnConfigFileChanged;
                        _fileWatcher.Created -= OnConfigFileChanged;
                        _fileWatcher.Renamed -= OnConfigFileRenamed;
                        _fileWatcher.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Jotunn.Logger.LogWarning($"[PropHuntConfig] Error disposing config FileSystemWatcher: {ex.Message}");
                    }

                    _fileWatcher = null;
                }

                _pendingDiskReload = false;
                _lastDiskEventTicksUtc = 0L;
            }
        }

        public static void PollPendingDiskReload()
        {
            if (!_pendingDiskReload)
            {
                return;
            }

            long nowTicks = DateTime.UtcNow.Ticks;
            lock (WatcherLock)
            {
                if (!_pendingDiskReload)
                {
                    return;
                }

                long debounceTicks = TimeSpan.FromSeconds(DiskReloadDebounceSeconds).Ticks;
                if ((nowTicks - _lastDiskEventTicksUtc) < debounceTicks)
                {
                    return;
                }

                _pendingDiskReload = false;
            }

            if (ZNet.instance != null && !ZNet.instance.IsServer())
            {
                return;
            }

            if (ReloadFromDisk(out string feedback))
            {
                Jotunn.Logger.LogInfo($"[PropHuntConfig] Hot-reloaded config from disk: {feedback}");
            }
        }

        public static bool ReloadFromDisk(out string feedback)
        {
            if (_boundConfig == null)
            {
                feedback = "Config is not bound yet.";
                return false;
            }

            _suppressSettingChangedEvent = true;
            MarkSelfDiskWrite();
            try
            {
                _boundConfig.Reload();
            }
            catch (Exception ex)
            {
                feedback = $"Failed to reload config from disk: {ex.Message}";
                Jotunn.Logger.LogWarning($"[PropHuntConfig] {feedback}");
                return false;
            }
            finally
            {
                _suppressSettingChangedEvent = false;
            }

            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);

            if (ZNet.instance == null || ZNet.instance.IsServer())
            {
                OnServerConfigMutated?.Invoke();
            }

            string fileName = !string.IsNullOrWhiteSpace(_boundConfig.ConfigFilePath)
                ? Path.GetFileName(_boundConfig.ConfigFilePath)
                : "ValheimPropHunt.cfg";
            feedback = $"Reloaded {fileName} from disk.";
            return true;
        }

        public static bool ApplyRulePreset(RulePreset preset)
        {
            return ApplyRulePreset(preset, out _);
        }

        public static bool ApplyRulePreset(RulePreset preset, out string feedback)
        {
            if (PreHideSeconds == null)
            {
                feedback = "Config is not bound yet.";
                return false;
            }

            if (preset == RulePreset.Custom)
            {
                _localRulePreset = RulePreset.Custom;
                ActiveRulePreset = RulePreset.Custom;
                if (ZNet.instance == null || ZNet.instance.IsServer())
                {
                    OnServerConfigMutated?.Invoke();
                }

                feedback = "ActiveRulePreset set to Custom.";
                return true;
            }

            RulePresetValues values = PropCatalog.GetRulePresetValues(preset);

            bool prevSaveOnSet = _boundConfig != null && _boundConfig.SaveOnConfigSet;
            _suppressSettingChangedEvent = true;
            MarkSelfDiskWrite();
            try
            {
                if (_boundConfig != null)
                {
                    _boundConfig.SaveOnConfigSet = false;
                }

                PreHideSeconds.Value = values.PreHideSeconds;
                ActiveHuntSeconds.Value = values.ActiveHuntSeconds;
                AutoTauntReminderSeconds.Value = values.AutoTauntReminderSeconds;
                ForceAutoTaunt.Value = values.ForceAutoTaunt;
                WrongHitPenaltyHp.Value = values.WrongHitPenaltyHp;
                PenalizeAirSwings.Value = values.PenalizeAirSwings;
                DisguiseCooldownSeconds.Value = values.DisguiseCooldownSeconds;
                TauntHealHp.Value = values.TauntHealHp;
                SeekerSpeedMultiplier.Value = values.SeekerSpeedMultiplier;
                SmallPropHp.Value = values.SmallPropHp;
                MediumPropHp.Value = values.MediumPropHp;
                LargePropHp.Value = values.LargePropHp;
                DecoyChargesPerRound.Value = values.DecoyChargesPerRound;
                SmokeChargesPerRound.Value = values.SmokeChargesPerRound;
                MaxHuntDisguiseSwaps.Value = values.MaxHuntDisguiseSwaps;
                WeatherPreset.Value = (int)values.WeatherPreset;
                TierFilter.Value = (int)values.TierFilter;
                AllowHiderJump.Value = values.AllowHiderJump;
                AllowHiderSprint.Value = values.AllowHiderSprint;
                if (PossessPropMode != null)
                {
                    PossessPropMode.Value = values.PossessPropMode;
                }

                if (BoobyTrapDecoys != null)
                {
                    BoobyTrapDecoys.Value = values.BoobyTrapDecoys;
                }

                if (SeekerEchoCooldownSeconds != null)
                {
                    SeekerEchoCooldownSeconds.Value = values.SeekerEchoCooldownSeconds;
                }

                if (AnkleBiterEnabled != null)
                {
                    AnkleBiterEnabled.Value = values.AnkleBiterEnabled;
                }

                if (OdinStormRingEnabled != null)
                {
                    OdinStormRingEnabled.Value = values.OdinStormRingEnabled;
                }

                if (OdinRavensEnabled != null)
                {
                    OdinRavensEnabled.Value = values.OdinRavensEnabled;
                }

                if (ForsakenSurgesEnabled != null)
                {
                    ForsakenSurgesEnabled.Value = values.ForsakenSurgesEnabled;
                }

                if (ArenaPortalsAndMeadEnabled != null)
                {
                    ArenaPortalsAndMeadEnabled.Value = values.ArenaPortalsAndMeadEnabled;
                }

                bool hardcore = preset == RulePreset.Hardcore;
                if (WeatherFootprintsEnabled != null)
                {
                    WeatherFootprintsEnabled.Value = true;
                }

                if (MirageDecoySwapEnabled != null)
                {
                    MirageDecoySwapEnabled.Value = !hardcore;
                }

                if (BeehiveBoobyDecoysEnabled != null)
                {
                    BeehiveBoobyDecoysEnabled.Value = !hardcore;
                }

                if (WardBellEnabled != null)
                {
                    WardBellEnabled.Value = true;
                }

                if (TacticalRadarEnabled != null)
                {
                    TacticalRadarEnabled.Value = true;
                }

                if (MusicStingersEnabled != null)
                {
                    MusicStingersEnabled.Value = true;
                }
            }
            finally
            {
                if (_boundConfig != null)
                {
                    _boundConfig.SaveOnConfigSet = prevSaveOnSet;
                    MarkSelfDiskWrite();
                    _boundConfig.Save();
                }

                _suppressSettingChangedEvent = false;
            }

            _localRulePreset = preset;
            ActiveRulePreset = preset;
            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);

            if (ZNet.instance == null || ZNet.instance.IsServer())
            {
                OnServerConfigMutated?.Invoke();
            }

            feedback = $"Applied preset '{values.DisplayName}' (Weather={values.WeatherPreset}, Tiers={values.TierFilter}, Hunt={values.ActiveHuntSeconds:0}s, Whiff={values.WrongHitPenaltyHp:0.#} HP).";
            return true;
        }

        public static bool TryApplyRulePreset(string presetArg, out string feedback)
        {
            if (!PropCatalog.TryParseRulePreset(presetArg, out RulePreset preset))
            {
                feedback = $"Unknown preset '{presetArg}'. Supported: classic, partychaos, hardcore, nighthunt, tinyterror.";
                return false;
            }

            return ApplyRulePreset(preset, out feedback);
        }

        public static bool TryApplyRuntimeSetting(string key, string rawValue, out string feedback)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                feedback = "Usage: setting <mode|weather|seekers|tierfilter|maxswaps|hiderjump|hidersprint|loadoutmode|roulettesec|mimics|autochain|infected|huntsec|prehidesec|roundendsec|autotaunt|forceautotaunt|whiff|airwhiff|smallhp|mediumhp|largehp|seekerdmg|seekerhp|hitheal|killheal|seekerstam|hiderstam|seekerspeed|decoycharges|smokecharges|disguisecd|tauntcd|tauntheal|climaxsec|overdrivetaunt|overdrivespeed|possess|boobydecoys|echocd|bots|hiderbots|anklebiter|anklebitercd|anklebiterstun|stormring|stormstart|stormradius|stormdps|odinravens|muninsec|forsakensurge|surgesec|wisphunt|portalsmead|maxhiderspeed|guesswhonpcs|arenax|arenaz|arenay> [value]";
                return false;
            }

            string normKey = key.Trim().ToLowerInvariant();
            string normVal = rawValue?.Trim() ?? string.Empty;

            switch (normKey)
            {
                case "mode":
                    return TryApplyMatchModeSetting(normVal, out feedback);

                case "weather":
                    return TryApplyWeatherSetting(normVal, out feedback);

                case "seekers":
                    return TryApplySeekerCountSetting(normVal, out feedback);

                case "tierfilter":
                    return TryApplyTierFilterSetting(normVal, out feedback);

                case "maxswaps":
                    return TryApplyMaxSwapsSetting(normVal, out feedback);

                case "hiderjump":
                    return TryApplyBoolSetting(AllowHiderJump, "AllowHiderJump", normVal, out feedback);

                case "hidersprint":
                    return TryApplyBoolSetting(AllowHiderSprint, "AllowHiderSprint", normVal, out feedback);

                case "loadoutmode":
                    return TryApplyLoadoutModeSetting(normVal, out feedback);

                case "roulettesec":
                    return TryApplyFloatSetting(PropRouletteIntervalSeconds, "PropRouletteIntervalSeconds", normVal, 10f, 120f, "s", out feedback);

                case "mimics":
                    return TryApplyIntSetting(DoppelgangerMimicCount, "DoppelgangerMimicCount", normVal, 3, 35, string.Empty, out feedback);

                case "autochain":
                    if (TryApplyBoolSetting(AutoChainRounds, "AutoChainRounds", normVal, out feedback))
                    {
                        PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
                        return true;
                    }
                    return false;

                case "infected":
                    return TryApplyInfectedSetting(normVal, out feedback);

                case "forceautotaunt":
                    return TryApplyBoolSetting(ForceAutoTaunt, "ForceAutoTaunt", normVal, out feedback);

                case "airwhiff":
                    return TryApplyBoolSetting(PenalizeAirSwings, "PenalizeAirSwings", normVal, out feedback);

                case "huntsec":
                    return TryApplyFloatSetting(ActiveHuntSeconds, "ActiveHuntSeconds", normVal, 30f, 900f, "s", out feedback);

                case "prehidesec":
                    return TryApplyFloatSetting(PreHideSeconds, "PreHideSeconds", normVal, 5f, 180f, "s", out feedback);

                case "roundendsec":
                    return TryApplyFloatSetting(RoundEndSeconds, "RoundEndSeconds", normVal, 3f, 60f, "s", out feedback);

                case "autotaunt":
                    return TryApplyFloatSetting(AutoTauntReminderSeconds, "AutoTauntReminderSeconds", normVal, 0f, 300f, "s", out feedback);

                case "whiff":
                    return TryApplyFloatSetting(WrongHitPenaltyHp, "WrongHitPenaltyHp", normVal, 0f, 50f, " HP", out feedback);

                case "smallhp":
                    return TryApplyFloatSetting(SmallPropHp, "SmallPropHp", normVal, 10f, 300f, " HP", out feedback);

                case "mediumhp":
                    return TryApplyFloatSetting(MediumPropHp, "MediumPropHp", normVal, 20f, 400f, " HP", out feedback);

                case "largehp":
                    return TryApplyFloatSetting(LargePropHp, "LargePropHp", normVal, 30f, 500f, " HP", out feedback);

                case "seekerdmg":
                    return TryApplyFloatSetting(SeekerMeleeDamage, "SeekerMeleeDamage", normVal, 10f, 150f, " dmg", out feedback);

                case "seekerhp":
                    return TryApplyFloatSetting(SeekerBaseHp, "SeekerBaseHp", normVal, 50f, 500f, " HP", out feedback);

                case "hitheal":
                    return TryApplyFloatSetting(SeekerHitHealHp, "SeekerHitHealHp", normVal, 0f, 100f, " HP", out feedback);

                case "killheal":
                    return TryApplyFloatSetting(SeekerKillHealHp, "SeekerKillHealHp", normVal, 0f, 150f, " HP", out feedback);

                case "seekerstam":
                    return TryApplyFloatSetting(SeekerBaseStamina, "SeekerBaseStamina", normVal, 50f, 400f, " stam", out feedback);

                case "hiderstam":
                    return TryApplyFloatSetting(HiderBaseStamina, "HiderBaseStamina", normVal, 50f, 400f, " stam", out feedback);

                case "seekerspeed":
                    return TryApplyFloatSetting(SeekerSpeedMultiplier, "SeekerSpeedMultiplier", normVal, 1.00f, 1.25f, "x", out feedback);

                case "decoycharges":
                    return TryApplyIntSetting(DecoyChargesPerRound, "DecoyChargesPerRound", normVal, 0, 5, string.Empty, out feedback);

                case "smokecharges":
                    return TryApplyIntSetting(SmokeChargesPerRound, "SmokeChargesPerRound", normVal, 0, 5, string.Empty, out feedback);

                case "disguisecd":
                    return TryApplyFloatSetting(DisguiseCooldownSeconds, "DisguiseCooldownSeconds", normVal, 0f, 30f, "s", out feedback);

                case "tauntcd":
                    return TryApplyFloatSetting(TauntCooldownSeconds, "TauntCooldownSeconds", normVal, 1f, 60f, "s", out feedback);

                case "tauntheal":
                    return TryApplyFloatSetting(TauntHealHp, "TauntHealHp", normVal, 0f, 50f, " HP", out feedback);

                case "climaxsec":
                    return TryApplyFloatSetting(FinalClimaxPulseSeconds, "FinalClimaxPulseSeconds", normVal, 0f, 120f, "s", out feedback);

                case "overdrivetaunt":
                    return TryApplyFloatSetting(OverdriveTauntIntervalSeconds, "OverdriveTauntIntervalSeconds", normVal, 4f, 30f, "s", out feedback);

                case "overdrivespeed":
                    return TryApplyFloatSetting(OverdriveSeekerSpeedBonus, "OverdriveSeekerSpeedBonus", normVal, 1.00f, 1.25f, "x", out feedback);

                case "possess":
                case "possessprop":
                    return TryApplyBoolSetting(PossessPropMode, "PossessPropMode", normVal, out feedback);

                case "boobydecoys":
                case "boobytrap":
                    return TryApplyBoolSetting(BoobyTrapDecoys, "BoobyTrapDecoys", normVal, out feedback);

                case "echocd":
                    return TryApplyFloatSetting(SeekerEchoCooldownSeconds, "SeekerEchoCooldownSeconds", normVal, 0f, 120f, "s", out feedback);

                case "bots":
                    return TryApplyIntSetting(BotSeekerCount, "BotSeekerCount", normVal, 0, 4, string.Empty, out feedback);

                case "hiderbots":
                    return TryApplyIntSetting(BotHiderCount, "BotHiderCount", normVal, 0, 6, string.Empty, out feedback);

                case "anklebiter":
                    return TryApplyBoolSetting(AnkleBiterEnabled, "AnkleBiterEnabled", normVal, out feedback);

                case "anklebitercd":
                    return TryApplyFloatSetting(AnkleBiterCooldownSeconds, "AnkleBiterCooldownSeconds", normVal, 4f, 60f, "s", out feedback);

                case "anklebiterstun":
                    return TryApplyFloatSetting(AnkleBiterStunSeconds, "AnkleBiterStunSeconds", normVal, 0.5f, 4f, "s", out feedback);

                case "stormring":
                    return TryApplyBoolSetting(OdinStormRingEnabled, "OdinStormRingEnabled", normVal, out feedback);

                case "stormstart":
                    return TryApplyFloatSetting(OdinStormStartSeconds, "OdinStormStartSeconds", normVal, 20f, 300f, "s", out feedback);

                case "stormradius":
                    return TryApplyFloatSetting(OdinStormMinRadiusMeters, "OdinStormMinRadiusMeters", normVal, 4f, 20f, "m", out feedback);

                case "stormdps":
                    return TryApplyFloatSetting(OdinStormDps, "OdinStormDps", normVal, 1f, 30f, " DPS", out feedback);

                case "odinravens":
                    return TryApplyBoolSetting(OdinRavensEnabled, "OdinRavensEnabled", normVal, out feedback);

                case "muninsec":
                    return TryApplyFloatSetting(MuninCampThresholdSeconds, "MuninCampThresholdSeconds", normVal, 15f, 120f, "s", out feedback);

                case "forsakensurge":
                    return TryApplyBoolSetting(ForsakenSurgesEnabled, "ForsakenSurgesEnabled", normVal, out feedback);

                case "surgesec":
                    return TryApplyFloatSetting(ForsakenSurgeDurationSeconds, "ForsakenSurgeDurationSeconds", normVal, 4f, 15f, "s", out feedback);

                case "wisphunt":
                    return TryApplyBoolSetting(WisplightHuntEnabled, "WisplightHuntEnabled", normVal, out feedback);

                case "portalsmead":
                    return TryApplyBoolSetting(ArenaPortalsAndMeadEnabled, "ArenaPortalsAndMeadEnabled", normVal, out feedback);

                case "maxspeed":
                case "maxhiderspeed":
                case "maxhiderspeedmultiplier":
                    if (TryApplyFloatSetting(MaxHiderSpeedMultiplier, "MaxHiderSpeedMultiplier", normVal, 1.05f, 2.50f, "x", out feedback))
                    {
                        PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);
                        return true;
                    }
                    return false;

                case "guesswhonpcs":
                case "guesswhonpccount":
                    return TryApplyIntSetting(GuessWhoNpcCount, "GuessWhoNpcCount", normVal, 24, 36, string.Empty, out feedback);

                case "weatherfootprints":
                case "footprints":
                    return TryApplyBoolSetting(WeatherFootprintsEnabled, "WeatherFootprintsEnabled", normVal, out feedback);

                case "mirageswap":
                case "miragedecoyswap":
                    return TryApplyBoolSetting(MirageDecoySwapEnabled, "MirageDecoySwapEnabled", normVal, out feedback);

                case "beehivedecoys":
                case "beehiveboobydecoys":
                    return TryApplyBoolSetting(BeehiveBoobyDecoysEnabled, "BeehiveBoobyDecoysEnabled", normVal, out feedback);

                case "wardbell":
                case "reconbell":
                    return TryApplyBoolSetting(WardBellEnabled, "WardBellEnabled", normVal, out feedback);

                case "tacticalradar":
                case "radar":
                    return TryApplyBoolSetting(TacticalRadarEnabled, "TacticalRadarEnabled", normVal, out feedback);

                case "musicstingers":
                case "music":
                    return TryApplyBoolSetting(MusicStingersEnabled, "MusicStingersEnabled", normVal, out feedback);

                case "arenax":
                    return TryApplyFloatSetting(ArenaCenterX, "ArenaCenterX", normVal, -9500f, 9500f, "m", out feedback, marksCustom: false);

                case "arenaz":
                    return TryApplyFloatSetting(ArenaCenterZ, "ArenaCenterZ", normVal, -9500f, 9500f, "m", out feedback, marksCustom: false);

                case "arenay":
                    return TryApplyFloatSetting(ArenaAltitudeY, "ArenaAltitudeY", normVal, 5500f, 6500f, "m", out feedback, marksCustom: false);

                case "arenaplacementmode":
                case "placementmode":
                case "placement":
                    return TryApplyPlacementModeSetting(normVal, out feedback);

                case "openworldradius":
                case "owradius":
                    return TryApplyFloatSetting(OpenWorldRadius, "OpenWorldRadius", normVal, 25f, 65f, "m", out feedback, marksCustom: false);

                default:
                    feedback = $"Unknown setting '{key}'. Supported: mode, weather, seekers, tierfilter, maxswaps, hiderjump, hidersprint, loadoutmode, roulettesec, mimics, autochain, infected, huntsec, prehidesec, roundendsec, autotaunt, forceautotaunt, whiff, airwhiff, smallhp, mediumhp, largehp, seekerdmg, seekerhp, hitheal, killheal, seekerstam, hiderstam, seekerspeed, decoycharges, smokecharges, disguisecd, tauntcd, tauntheal, climaxsec, overdrivetaunt, overdrivespeed, possess, boobydecoys, echocd, bots, hiderbots, anklebiter, anklebitercd, anklebiterstun, stormring, stormstart, stormradius, stormdps, odinravens, muninsec, forsakensurge, surgesec, wisphunt, portalsmead, maxspeed, maxhiderspeed, guesswhonpcs, weatherfootprints, mirageswap, beehivedecoys, wardbell, tacticalradar, musicstingers, arenax, arenaz, arenay, arenaplacementmode, openworldradius.";
                    return false;
            }
        }

        private static bool IsKeybindEntry(ConfigEntryBase entry)
        {
            if (entry == null)
            {
                return true;
            }

            if (string.Equals(entry.Definition?.Section, "Controls", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return entry.SettingType == typeof(KeyCode);
        }

        public static Dictionary<string, string> ExportRuleKeyValues()
        {
            var exported = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (_boundConfig == null)
            {
                return exported;
            }

            foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in _boundConfig)
            {
                ConfigEntryBase entry = pair.Value;
                if (entry == null || IsKeybindEntry(entry))
                {
                    continue;
                }

                string key = entry.Definition?.Key;
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                object val = entry.BoxedValue;
                string formatted;
                if (val is bool b)
                {
                    formatted = b ? "true" : "false";
                }
                else if (val is int i)
                {
                    formatted = i.ToString(CultureInfo.InvariantCulture);
                }
                else if (val is float f)
                {
                    formatted = (float.IsNaN(f) || float.IsInfinity(f) ? 0f : f)
                        .ToString("0.######", CultureInfo.InvariantCulture);
                }
                else if (val is string s)
                {
                    formatted = s ?? string.Empty;
                }
                else
                {
                    formatted = Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
                }

                exported[key] = formatted;
            }

            return exported;
        }

        public static void CapturePartyHubConfigSnapshot()
        {
            if (_hasPartyHubConfigSnapshot || _boundConfig == null)
            {
                return;
            }

            _partyHubConfigSnapshot = ExportRuleKeyValues();
            _partyHubRulePresetSnapshot = _localRulePreset;
            _hasPartyHubConfigSnapshot = true;
        }

        public static bool RestorePartyHubConfigSnapshot()
        {
            if (!_hasPartyHubConfigSnapshot)
            {
                return false;
            }

            Dictionary<string, string> snapshot = _partyHubConfigSnapshot;
            RulePreset prevPreset = _partyHubRulePresetSnapshot;
            _partyHubConfigSnapshot = null;
            _hasPartyHubConfigSnapshot = false;

            if (snapshot == null || snapshot.Count == 0 || _boundConfig == null)
            {
                return false;
            }

            int restored = ApplyRuleKeyValuesInternal(snapshot, prevPreset);
            return restored > 0;
        }

        public static int ApplyRuleKeyValues(IDictionary<string, string> values)
        {
            return ApplyRuleKeyValuesInternal(values, restoredPreset: null);
        }

        private static int ApplyRuleKeyValuesInternal(IDictionary<string, string> values, RulePreset? restoredPreset)
        {
            if (values == null || values.Count == 0 || _boundConfig == null)
            {
                return 0;
            }

            var entriesByKey = new Dictionary<string, ConfigEntryBase>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in _boundConfig)
            {
                ConfigEntryBase entry = pair.Value;
                if (entry == null || IsKeybindEntry(entry))
                {
                    continue;
                }

                string entryKey = entry.Definition?.Key;
                if (!string.IsNullOrWhiteSpace(entryKey))
                {
                    entriesByKey[entryKey] = entry;
                }
            }

            int applied = 0;
            bool prevSaveOnSet = _boundConfig.SaveOnConfigSet;
            _suppressSettingChangedEvent = true;
            MarkSelfDiskWrite();
            try
            {
                _boundConfig.SaveOnConfigSet = false;
                foreach (KeyValuePair<string, string> kv in values)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key))
                    {
                        continue;
                    }

                    string trimmedKey = kv.Key.Trim();
                    if (!entriesByKey.TryGetValue(trimmedKey, out ConfigEntryBase entry) || IsKeybindEntry(entry))
                    {
                        continue;
                    }

                    string raw = kv.Value ?? string.Empty;
                    string trimmedVal = raw.Trim();
                    Type settingType = entry.SettingType;

                    if (settingType == typeof(bool))
                    {
                        if (!string.IsNullOrEmpty(trimmedVal) &&
                            PropCatalog.TryParseBoolValue(trimmedVal, entry.BoxedValue is bool cur && cur, out bool parsedBool))
                        {
                            entry.BoxedValue = parsedBool;
                            applied++;
                        }
                    }
                    else if (settingType == typeof(int))
                    {
                        if (int.TryParse(trimmedVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedInt))
                        {
                            entry.BoxedValue = parsedInt;
                            applied++;
                        }
                    }
                    else if (settingType == typeof(float))
                    {
                        if (float.TryParse(trimmedVal, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedFloat) &&
                            !float.IsNaN(parsedFloat) &&
                            !float.IsInfinity(parsedFloat))
                        {
                            entry.BoxedValue = parsedFloat;
                            applied++;
                        }
                    }
                    else if (settingType == typeof(string))
                    {
                        entry.BoxedValue = raw;
                        applied++;
                    }
                }
            }
            finally
            {
                _boundConfig.SaveOnConfigSet = prevSaveOnSet;
                if (applied > 0)
                {
                    MarkSelfDiskWrite();
                    try
                    {
                        _boundConfig.Save();
                    }
                    catch
                    {
                        // Ignore filesystem failures in read-only or headless contexts.
                    }
                }

                _suppressSettingChangedEvent = false;
            }

            if (applied > 0)
            {
                if (restoredPreset.HasValue)
                {
                    _localRulePreset = restoredPreset.Value;
                    ActiveRulePreset = restoredPreset.Value;
                }
                else
                {
                    MarkCustomRulePreset();
                }

                PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
                PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
                PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);

                if (ZNet.instance == null || ZNet.instance.IsServer())
                {
                    OnServerConfigMutated?.Invoke();
                }
            }

            return applied;
        }

        private static void MarkCustomRulePreset()
        {
            _localRulePreset = RulePreset.Custom;
            ActiveRulePreset = RulePreset.Custom;
        }

        private static bool TryApplyMatchModeSetting(string rawValue, out string feedback)
        {
            if (SelectedMatchMode == null || InfectedMode == null)
            {
                feedback = "SelectedMatchMode config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseCompetitiveMode(rawValue, out MatchMode parsed))
            {
                feedback = $"Invalid mode '{rawValue}'. Supported: standard, infected, proproulette, doppelganger, tagswap, freezetag, hunterrevenge, stormroyale, wisphunt, guesswho.";
                return false;
            }

            _suppressSettingChangedEvent = true;
            MarkSelfDiskWrite();
            try
            {
                SelectedMatchMode.Value = (int)parsed;
                InfectedMode.Value = parsed == MatchMode.Infected;
            }
            finally
            {
                _suppressSettingChangedEvent = false;
            }

            MarkCustomRulePreset();

            if (ZNet.instance == null || ZNet.instance.IsServer())
            {
                OnServerConfigMutated?.Invoke();
            }

            feedback = $"MatchMode = {parsed.ToDisplayName()}";
            return true;
        }

        private static bool TryApplyInfectedSetting(string rawValue, out string feedback)
        {
            if (InfectedMode == null || SelectedMatchMode == null)
            {
                feedback = "InfectedMode config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseBoolValue(rawValue, InfectedMode.Value, out bool nextValue))
            {
                feedback = $"Invalid boolean value '{rawValue}' for InfectedMode. Use on/off, true/false, 1/0, or toggle.";
                return false;
            }

            _suppressSettingChangedEvent = true;
            MarkSelfDiskWrite();
            try
            {
                InfectedMode.Value = nextValue;
                if (nextValue && SelectedMatchMode.Value == (int)MatchMode.Standard)
                {
                    SelectedMatchMode.Value = (int)MatchMode.Infected;
                }
                else if (!nextValue && SelectedMatchMode.Value == (int)MatchMode.Infected)
                {
                    SelectedMatchMode.Value = (int)MatchMode.Standard;
                }
            }
            finally
            {
                _suppressSettingChangedEvent = false;
            }

            MarkCustomRulePreset();

            if (ZNet.instance == null || ZNet.instance.IsServer())
            {
                OnServerConfigMutated?.Invoke();
            }

            feedback = $"InfectedMode = {(nextValue ? "ON" : "OFF")}";
            return true;
        }

        private static bool TryApplyWeatherSetting(string rawValue, out string feedback)
        {
            if (WeatherPreset == null)
            {
                feedback = "WeatherPreset config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseWeatherPreset(rawValue, out ArenaWeatherPreset parsed))
            {
                feedback = $"Invalid weather '{rawValue}'. Supported: clearnoon, goldensunset, midnighttorchlight, mistyfog, thunderstorm, blizzard.";
                return false;
            }

            MarkCustomRulePreset();
            MarkSelfDiskWrite();
            WeatherPreset.Value = (int)parsed;
            feedback = $"WeatherPreset = {parsed}";
            return true;
        }

        private static bool TryApplySeekerCountSetting(string rawValue, out string feedback)
        {
            if (SeekerCountOverride == null)
            {
                feedback = "SeekerCountOverride config is not bound yet.";
                return false;
            }

            if (string.Equals(rawValue, "auto", StringComparison.OrdinalIgnoreCase))
            {
                MarkCustomRulePreset();
                MarkSelfDiskWrite();
                SeekerCountOverride.Value = 0;
                feedback = "SeekerCountOverride = Auto (0)";
                return true;
            }

            if (TryApplyIntSetting(SeekerCountOverride, "SeekerCountOverride", rawValue, 0, 6, string.Empty, out feedback))
            {
                if (SeekerCountOverride.Value == 0)
                {
                    feedback = "SeekerCountOverride = Auto (0)";
                }
                return true;
            }

            return false;
        }

        private static bool TryApplyTierFilterSetting(string rawValue, out string feedback)
        {
            if (TierFilter == null)
            {
                feedback = "TierFilter config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseTierFilter(rawValue, out PropTierFilter parsed))
            {
                feedback = $"Invalid tierfilter '{rawValue}'. Supported: all, smallonly, mediumonly, largeonly, smallandmedium, mediumandlarge.";
                return false;
            }

            MarkCustomRulePreset();
            MarkSelfDiskWrite();
            TierFilter.Value = (int)parsed;
            feedback = $"TierFilter = {parsed}";
            return true;
        }

        private static bool TryApplyMaxSwapsSetting(string rawValue, out string feedback)
        {
            if (MaxHuntDisguiseSwaps == null)
            {
                feedback = "MaxHuntDisguiseSwaps config is not bound yet.";
                return false;
            }

            if (string.Equals(rawValue, "unlimited", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "inf", StringComparison.OrdinalIgnoreCase))
            {
                MarkCustomRulePreset();
                MarkSelfDiskWrite();
                MaxHuntDisguiseSwaps.Value = -1;
                feedback = "MaxHuntDisguiseSwaps = Unlimited (-1)";
                return true;
            }

            if (string.Equals(rawValue, "locked", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawValue, "none", StringComparison.OrdinalIgnoreCase))
            {
                MarkCustomRulePreset();
                MarkSelfDiskWrite();
                MaxHuntDisguiseSwaps.Value = 0;
                feedback = "MaxHuntDisguiseSwaps = Locked (0)";
                return true;
            }

            if (TryApplyIntSetting(MaxHuntDisguiseSwaps, "MaxHuntDisguiseSwaps", rawValue, -1, 10, string.Empty, out feedback))
            {
                if (MaxHuntDisguiseSwaps.Value < 0)
                {
                    feedback = "MaxHuntDisguiseSwaps = Unlimited (-1)";
                }
                else if (MaxHuntDisguiseSwaps.Value == 0)
                {
                    feedback = "MaxHuntDisguiseSwaps = Locked (0)";
                }
                return true;
            }

            return false;
        }

        private static bool TryApplyLoadoutModeSetting(string rawValue, out string feedback)
        {
            if (LoadoutMode == null)
            {
                feedback = "LoadoutMode config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseLoadoutMode(rawValue, out SeekerLoadoutMode parsed))
            {
                feedback = $"Invalid loadoutmode '{rawValue}'. Supported: matchkitselector (kits), survivalgearnormalized (survival).";
                return false;
            }

            MarkCustomRulePreset();
            MarkSelfDiskWrite();
            LoadoutMode.Value = (int)parsed;
            feedback = $"LoadoutMode = {parsed}";
            return true;
        }

        private static bool TryApplyPlacementModeSetting(string rawValue, out string feedback)
        {
            if (ArenaPlacementMode == null)
            {
                feedback = "ArenaPlacementMode config is not bound yet.";
                return false;
            }

            if (!TryParsePlacementMode(rawValue, out string canonical))
            {
                feedback = $"Invalid ArenaPlacementMode '{rawValue}'. Supported: Grounded, OpenWorld, SkyPlatform.";
                return false;
            }

            MarkSelfDiskWrite();
            ArenaPlacementMode.Value = canonical;
            feedback = $"ArenaPlacementMode = {canonical}";
            return true;
        }

        private static bool TryApplyBoolSetting(
            ConfigEntry<bool> entry,
            string label,
            string rawValue,
            out string feedback,
            bool marksCustom = true)
        {
            if (entry == null)
            {
                feedback = $"{label} config is not bound yet.";
                return false;
            }

            if (!PropCatalog.TryParseBoolValue(rawValue, entry.Value, out bool nextValue))
            {
                feedback = $"Invalid boolean value '{rawValue}' for {label}. Use on/off, true/false, 1/0, or toggle.";
                return false;
            }

            if (marksCustom)
            {
                MarkCustomRulePreset();
            }

            MarkSelfDiskWrite();
            entry.Value = nextValue;
            feedback = $"{label} = {(nextValue ? "ON" : "OFF")}";
            return true;
        }

        private static bool TryApplyFloatSetting(
            ConfigEntry<float> entry,
            string label,
            string rawValue,
            float min,
            float max,
            string unitSuffix,
            out string feedback,
            bool marksCustom = true)
        {
            if (entry == null)
            {
                feedback = $"{label} config is not bound yet.";
                return false;
            }

            if (string.IsNullOrEmpty(rawValue) ||
                (!float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) &&
                 !float.TryParse(rawValue, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed)) ||
                float.IsNaN(parsed) ||
                float.IsInfinity(parsed))
            {
                feedback = $"Invalid number '{rawValue}' for {label} (expected {min:0.#}..{max:0.#}).";
                return false;
            }

            if (parsed < min || parsed > max)
            {
                feedback = $"{label} must be between {min:0.#} and {max:0.#}{unitSuffix}.";
                return false;
            }

            if (marksCustom)
            {
                MarkCustomRulePreset();
            }

            MarkSelfDiskWrite();
            entry.Value = parsed;
            feedback = $"{label} = {parsed:0.##}{unitSuffix}";
            return true;
        }

        private static bool TryApplyIntSetting(
            ConfigEntry<int> entry,
            string label,
            string rawValue,
            int min,
            int max,
            string unitSuffix,
            out string feedback,
            bool marksCustom = true)
        {
            if (entry == null)
            {
                feedback = $"{label} config is not bound yet.";
                return false;
            }

            if (string.IsNullOrEmpty(rawValue) ||
                !int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                feedback = $"Invalid integer '{rawValue}' for {label} (expected {min}..{max}).";
                return false;
            }

            if (parsed < min || parsed > max)
            {
                feedback = $"{label} must be between {min} and {max}{unitSuffix}.";
                return false;
            }

            if (marksCustom)
            {
                MarkCustomRulePreset();
            }

            MarkSelfDiskWrite();
            entry.Value = parsed;
            feedback = $"{label} = {parsed}{unitSuffix}";
            return true;
        }

        private static void HandleConfigSettingChanged(object sender, SettingChangedEventArgs args)
        {
            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);

            if (_suppressSettingChangedEvent)
            {
                return;
            }

            string section = args?.ChangedSetting?.Definition?.Section;
            if (string.Equals(section, "Controls", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (ZNet.instance != null && !ZNet.instance.IsServer())
            {
                return;
            }

            if (!string.Equals(section, "Arena", StringComparison.OrdinalIgnoreCase))
            {
                MarkCustomRulePreset();
            }

            OnServerConfigMutated?.Invoke();
        }

        private static void MarkSelfDiskWrite()
        {
            lock (WatcherLock)
            {
                _ignoreDiskEventsUntilTicksUtc = DateTime.UtcNow.AddMilliseconds(SelfWriteIgnoreMilliseconds).Ticks;
            }
        }

        private static void OnConfigFileChanged(object sender, FileSystemEventArgs e)
        {
            ScheduleDiskReload();
        }

        private static void OnConfigFileRenamed(object sender, RenamedEventArgs e)
        {
            ScheduleDiskReload();
        }

        private static void ScheduleDiskReload()
        {
            long nowTicks = DateTime.UtcNow.Ticks;
            lock (WatcherLock)
            {
                if (nowTicks < _ignoreDiskEventsUntilTicksUtc)
                {
                    return;
                }

                _lastDiskEventTicksUtc = nowTicks;
                _pendingDiskReload = true;
            }
        }

        public static void WriteSyncedConfig(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            pkg.Write(SyncProtocolVersion);
            pkg.Write(PreHideSeconds?.Value ?? 35f);
            pkg.Write(ActiveHuntSeconds?.Value ?? 240f);
            pkg.Write(RoundEndSeconds?.Value ?? 12f);
            pkg.Write(WrongHitPenaltyHp?.Value ?? 5f);
            pkg.Write(PenalizeAirSwings?.Value ?? false);
            pkg.Write(InfectedMode?.Value ?? false);
            pkg.Write(DisguiseCooldownSeconds?.Value ?? 2f);
            pkg.Write(TauntCooldownSeconds?.Value ?? 10f);
            pkg.Write(AutoTauntReminderSeconds?.Value ?? 60f);
            pkg.Write(SeekerBaseHp?.Value ?? 150f);
            pkg.Write(SeekerBaseStamina?.Value ?? 150f);
            pkg.Write(HiderBaseStamina?.Value ?? 140f);
            pkg.Write(SeekerSpeedMultiplier?.Value ?? 1.07f);
            pkg.Write(SmallPropHp?.Value ?? 60f);
            pkg.Write(MediumPropHp?.Value ?? 100f);
            pkg.Write(LargePropHp?.Value ?? 150f);
            pkg.Write(SeekerMeleeDamage?.Value ?? 35f);
            pkg.Write(SeekerHitHealHp?.Value ?? 10f);
            pkg.Write(SeekerKillHealHp?.Value ?? 25f);
            pkg.Write(TauntHealHp?.Value ?? 8f);
            pkg.Write(ForceAutoTaunt?.Value ?? true);
            pkg.Write(FinalClimaxPulseSeconds?.Value ?? 30f);
            pkg.Write(CustomWhitelistAdditions?.Value ?? string.Empty);
            pkg.Write(CustomWhitelistExclusions?.Value ?? string.Empty);
            pkg.Write(OverdriveTauntIntervalSeconds?.Value ?? 10f);
            pkg.Write(OverdriveSeekerSpeedBonus?.Value ?? 1.08f);
            pkg.Write(DecoyChargesPerRound?.Value ?? 1);
            pkg.Write(SmokeChargesPerRound?.Value ?? 1);
            pkg.Write(AutoChainRounds?.Value ?? false);
            pkg.Write(SelectedMatchMode?.Value ?? (int)MatchMode.Standard);
            pkg.Write(WeatherPreset?.Value ?? (int)ArenaWeatherPreset.ClearNoon);
            pkg.Write(SeekerCountOverride?.Value ?? 0);
            pkg.Write(TierFilter?.Value ?? (int)PropTierFilter.All);
            pkg.Write(MaxHuntDisguiseSwaps?.Value ?? -1);
            pkg.Write(AllowHiderJump?.Value ?? true);
            pkg.Write(AllowHiderSprint?.Value ?? true);
            pkg.Write(LoadoutMode?.Value ?? (int)SeekerLoadoutMode.MatchKitSelector);
            pkg.Write(PropRouletteIntervalSeconds?.Value ?? 30f);
            pkg.Write(DoppelgangerMimicCount?.Value ?? 15);
            pkg.Write(PossessPropMode?.Value ?? false);
            pkg.Write(BoobyTrapDecoys?.Value ?? true);
            pkg.Write(SeekerEchoCooldownSeconds?.Value ?? 20f);
            pkg.Write(BotSeekerCount?.Value ?? 0);
            pkg.Write(AnkleBiterEnabled?.Value ?? false);
            pkg.Write(AnkleBiterCooldownSeconds?.Value ?? 14f);
            pkg.Write(AnkleBiterStunSeconds?.Value ?? 1.5f);
            pkg.Write(BotHiderCount?.Value ?? 0);
            pkg.Write(OdinStormRingEnabled?.Value ?? false);
            pkg.Write(OdinStormStartSeconds?.Value ?? 90f);
            pkg.Write(OdinStormMinRadiusMeters?.Value ?? 7.5f);
            pkg.Write(OdinStormDps?.Value ?? 6f);
            pkg.Write((int)ActiveRulePreset);
            pkg.Write(OdinRavensEnabled?.Value ?? false);
            pkg.Write(MuninCampThresholdSeconds?.Value ?? 40f);
            pkg.Write(ForsakenSurgesEnabled?.Value ?? false);
            pkg.Write(ForsakenSurgeDurationSeconds?.Value ?? 8f);
            pkg.Write(WisplightHuntEnabled?.Value ?? false);
            pkg.Write(ArenaPortalsAndMeadEnabled?.Value ?? false);
            pkg.Write(EffectiveMaxHiderSpeedMultiplier);
            pkg.Write(EffectiveGuessWhoNpcCount);
            pkg.Write(WeatherFootprintsEnabled?.Value ?? true);
            pkg.Write(MirageDecoySwapEnabled?.Value ?? true);
            pkg.Write(BeehiveBoobyDecoysEnabled?.Value ?? true);
            pkg.Write(WardBellEnabled?.Value ?? true);
            pkg.Write(TacticalRadarEnabled?.Value ?? true);
            pkg.Write(MusicStingersEnabled?.Value ?? true);
            pkg.Write(BuildServerProfileNamesCsv());
        }

        private static string BuildServerProfileNamesCsv()
        {
            try
            {
                List<string> profiles = PropHuntProfileManager.ListProfiles();
                if (profiles == null || profiles.Count == 0)
                {
                    PropHuntState.SetServerAvailableProfiles(string.Empty);
                    return string.Empty;
                }

                var sanitized = new List<string>(Math.Min(profiles.Count, 64));
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < profiles.Count && sanitized.Count < 64; i++)
                {
                    string clean = PropHuntProfileManager.SanitizeProfileName(profiles[i]);
                    if (!string.IsNullOrEmpty(clean) && seen.Add(clean))
                    {
                        sanitized.Add(clean);
                    }
                }

                string csv = sanitized.Count > 0 ? string.Join(",", sanitized) : string.Empty;
                PropHuntState.SetServerAvailableProfiles(csv);
                return csv;
            }
            catch
            {
                return PropHuntState.GetServerAvailableProfilesCsv();
            }
        }

        public static void ApplySyncedConfig(ZPackage pkg)
        {
            if (pkg == null)
            {
                return;
            }

            byte version = pkg.ReadByte();
            if (version != SyncProtocolVersion)
            {
                Jotunn.Logger.LogWarning(
                    $"[PropHuntConfig] Sync protocol mismatch: server sent v{version}, client expects v{SyncProtocolVersion}. Please update ValheimPropHunt to match the server.");
                Player local = Player.m_localPlayer;
                if (local != null)
                {
                    local.Message(
                        MessageHud.MessageType.TopLeft,
                        $"Prop Hunt config sync mismatch (server v{version}, local v{SyncProtocolVersion})!",
                        0,
                        null,
                        false);
                }
                return;
            }

            _syncPreHideSeconds = pkg.ReadSingle();
            _syncActiveHuntSeconds = pkg.ReadSingle();
            _syncRoundEndSeconds = pkg.ReadSingle();
            _syncWrongHitPenaltyHp = pkg.ReadSingle();
            _syncPenalizeAirSwings = pkg.ReadBool();
            _syncInfectedMode = pkg.ReadBool();
            _syncDisguiseCooldownSeconds = pkg.ReadSingle();
            _syncTauntCooldownSeconds = pkg.ReadSingle();
            _syncAutoTauntReminderSeconds = pkg.ReadSingle();
            _syncSeekerBaseHp = pkg.ReadSingle();
            _syncSeekerBaseStamina = pkg.ReadSingle();
            _syncHiderBaseStamina = pkg.ReadSingle();
            _syncSeekerSpeedMultiplier = pkg.ReadSingle();
            _syncSmallPropHp = pkg.ReadSingle();
            _syncMediumPropHp = pkg.ReadSingle();
            _syncLargePropHp = pkg.ReadSingle();
            _syncSeekerMeleeDamage = pkg.ReadSingle();
            _syncSeekerHitHealHp = pkg.ReadSingle();
            _syncSeekerKillHealHp = pkg.ReadSingle();
            _syncTauntHealHp = pkg.ReadSingle();
            _syncForceAutoTaunt = pkg.ReadBool();
            _syncFinalClimaxPulseSeconds = pkg.ReadSingle();
            _syncCustomWhitelistAdditions = pkg.ReadString() ?? string.Empty;
            _syncCustomWhitelistExclusions = pkg.ReadString() ?? string.Empty;
            _syncOverdriveTauntIntervalSeconds = pkg.ReadSingle();
            _syncOverdriveSeekerSpeedBonus = pkg.ReadSingle();
            _syncDecoyChargesPerRound = pkg.ReadInt();
            _syncSmokeChargesPerRound = pkg.ReadInt();
            _syncAutoChainRounds = pkg.ReadBool();
            _syncSelectedMatchMode = pkg.ReadInt();
            _syncWeatherPreset = pkg.ReadInt();
            _syncSeekerCountOverride = pkg.ReadInt();
            _syncTierFilter = pkg.ReadInt();
            _syncMaxHuntDisguiseSwaps = pkg.ReadInt();
            _syncAllowHiderJump = pkg.ReadBool();
            _syncAllowHiderSprint = pkg.ReadBool();
            _syncLoadoutMode = pkg.ReadInt();
            _syncPropRouletteIntervalSeconds = pkg.ReadSingle();
            _syncDoppelgangerMimicCount = pkg.ReadInt();
            _syncPossessPropMode = pkg.ReadBool();
            _syncBoobyTrapDecoys = pkg.ReadBool();
            _syncSeekerEchoCooldownSeconds = pkg.ReadSingle();
            _syncBotSeekerCount = pkg.ReadInt();
            _syncAnkleBiterEnabled = pkg.ReadBool();
            _syncAnkleBiterCooldownSeconds = pkg.ReadSingle();
            _syncAnkleBiterStunSeconds = pkg.ReadSingle();
            _syncBotHiderCount = pkg.ReadInt();
            _syncOdinStormRingEnabled = pkg.ReadBool();
            _syncOdinStormStartSeconds = pkg.ReadSingle();
            _syncOdinStormMinRadiusMeters = pkg.ReadSingle();
            _syncOdinStormDps = pkg.ReadSingle();
            int rawPreset = pkg.ReadInt();
            _syncOdinRavensEnabled = pkg.ReadBool();
            _syncMuninCampThresholdSeconds = pkg.ReadSingle();
            _syncForsakenSurgesEnabled = pkg.ReadBool();
            _syncForsakenSurgeDurationSeconds = pkg.ReadSingle();
            _syncWisplightHuntEnabled = pkg.ReadBool();
            _syncArenaPortalsAndMeadEnabled = pkg.ReadBool();
            float maxHiderSpeed = pkg.ReadSingle();
            int guessWhoNpcs = pkg.ReadInt();
            _syncWeatherFootprintsEnabled = pkg.ReadBool();
            _syncMirageDecoySwapEnabled = pkg.ReadBool();
            _syncBeehiveBoobyDecoysEnabled = pkg.ReadBool();
            _syncWardBellEnabled = pkg.ReadBool();
            _syncTacticalRadarEnabled = pkg.ReadBool();
            _syncMusicStingersEnabled = pkg.ReadBool();
            string serverProfilesCsv = pkg.ReadString() ?? string.Empty;
            _syncMaxHiderSpeedMultiplier = Mathf.Clamp(
                float.IsNaN(maxHiderSpeed) || float.IsInfinity(maxHiderSpeed) ? 1.55f : maxHiderSpeed,
                1.05f,
                2.50f);
            _syncGuessWhoNpcCount = Mathf.Clamp(guessWhoNpcs, 24, 36);
            ActiveRulePreset = Enum.IsDefined(typeof(RulePreset), rawPreset)
                ? (RulePreset)rawPreset
                : RulePreset.Custom;
            _hasSyncedOverrides = true;
            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntState.SetServerAvailableProfiles(serverProfilesCsv);
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(_syncMaxHiderSpeedMultiplier);
        }

        public static void ClearSyncedOverrides()
        {
            _hasSyncedOverrides = false;
            _syncPreHideSeconds = 0f;
            _syncActiveHuntSeconds = 0f;
            _syncRoundEndSeconds = 0f;
            _syncWrongHitPenaltyHp = 0f;
            _syncPenalizeAirSwings = false;
            _syncInfectedMode = false;
            _syncDisguiseCooldownSeconds = 0f;
            _syncTauntCooldownSeconds = 0f;
            _syncAutoTauntReminderSeconds = 0f;
            _syncSeekerBaseHp = 0f;
            _syncSeekerBaseStamina = 0f;
            _syncHiderBaseStamina = 0f;
            _syncSeekerSpeedMultiplier = 0f;
            _syncSmallPropHp = 0f;
            _syncMediumPropHp = 0f;
            _syncLargePropHp = 0f;
            _syncSeekerMeleeDamage = 0f;
            _syncSeekerHitHealHp = 0f;
            _syncSeekerKillHealHp = 0f;
            _syncTauntHealHp = 0f;
            _syncForceAutoTaunt = false;
            _syncFinalClimaxPulseSeconds = 0f;
            _syncCustomWhitelistAdditions = string.Empty;
            _syncCustomWhitelistExclusions = string.Empty;
            _syncOverdriveTauntIntervalSeconds = 0f;
            _syncOverdriveSeekerSpeedBonus = 0f;
            _syncDecoyChargesPerRound = 0;
            _syncSmokeChargesPerRound = 0;
            _syncAutoChainRounds = false;
            _syncSelectedMatchMode = 0;
            _syncWeatherPreset = 0;
            _syncSeekerCountOverride = 0;
            _syncTierFilter = 0;
            _syncMaxHuntDisguiseSwaps = -1;
            _syncAllowHiderJump = true;
            _syncAllowHiderSprint = true;
            _syncLoadoutMode = 0;
            _syncPropRouletteIntervalSeconds = 0f;
            _syncDoppelgangerMimicCount = 0;
            _syncPossessPropMode = false;
            _syncBoobyTrapDecoys = true;
            _syncSeekerEchoCooldownSeconds = 20f;
            _syncBotSeekerCount = 0;
            _syncAnkleBiterEnabled = false;
            _syncAnkleBiterCooldownSeconds = 14f;
            _syncAnkleBiterStunSeconds = 1.5f;
            _syncBotHiderCount = 0;
            _syncOdinStormRingEnabled = false;
            _syncOdinStormStartSeconds = 90f;
            _syncOdinStormMinRadiusMeters = 7.5f;
            _syncOdinStormDps = 6f;
            _syncOdinRavensEnabled = false;
            _syncMuninCampThresholdSeconds = 40f;
            _syncForsakenSurgesEnabled = false;
            _syncForsakenSurgeDurationSeconds = 8f;
            _syncWisplightHuntEnabled = false;
            _syncArenaPortalsAndMeadEnabled = false;
            _syncMaxHiderSpeedMultiplier = 1.55f;
            _syncGuessWhoNpcCount = 30;
            _syncWeatherFootprintsEnabled = true;
            _syncMirageDecoySwapEnabled = true;
            _syncBeehiveBoobyDecoysEnabled = true;
            _syncWardBellEnabled = true;
            _syncTacticalRadarEnabled = true;
            _syncMusicStingersEnabled = true;
            ActiveRulePreset = _localRulePreset;
            PropHuntState.OverdriveWindowSec = EffectiveFinalClimaxPulseSeconds;
            PropHuntState.AutoChainRounds = EffectiveAutoChainRounds;
            PropHuntBalanceConfig.SetMaxHiderSpeedMultiplierInMemory(EffectiveMaxHiderSpeedMultiplier);
        }

        public static string FormatKeyCode(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.None: return "None";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Quote: return "'";
                case KeyCode.BackQuote: return "`";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
                case KeyCode.Slash: return "/";
                case KeyCode.Backslash: return "\\";
                case KeyCode.Minus: return "-";
                case KeyCode.Equals: return "=";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.Alpha0: return "0";
                case KeyCode.Alpha1: return "1";
                case KeyCode.Alpha2: return "2";
                case KeyCode.Alpha3: return "3";
                case KeyCode.Alpha4: return "4";
                case KeyCode.Alpha5: return "5";
                case KeyCode.Alpha6: return "6";
                case KeyCode.Alpha7: return "7";
                case KeyCode.Alpha8: return "8";
                case KeyCode.Alpha9: return "9";
                case KeyCode.Keypad0: return "Num0";
                case KeyCode.Keypad1: return "Num1";
                case KeyCode.Keypad2: return "Num2";
                case KeyCode.Keypad3: return "Num3";
                case KeyCode.Keypad4: return "Num4";
                case KeyCode.Keypad5: return "Num5";
                case KeyCode.Keypad6: return "Num6";
                case KeyCode.Keypad7: return "Num7";
                case KeyCode.Keypad8: return "Num8";
                case KeyCode.Keypad9: return "Num9";
                case KeyCode.LeftControl: return "LCtrl";
                case KeyCode.RightControl: return "RCtrl";
                case KeyCode.LeftShift: return "LShift";
                case KeyCode.RightShift: return "RShift";
                case KeyCode.LeftAlt: return "LAlt";
                case KeyCode.RightAlt: return "RAlt";
                case KeyCode.LeftCommand: return "LCmd";
                case KeyCode.RightCommand: return "RCmd";
                case KeyCode.Return: return "Enter";
                case KeyCode.Escape: return "Esc";
                case KeyCode.Backspace: return "Bksp";
                case KeyCode.Delete: return "Del";
                case KeyCode.Space: return "Space";
                case KeyCode.Tab: return "Tab";
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
                case KeyCode.Mouse0: return "LMB";
                case KeyCode.Mouse1: return "RMB";
                case KeyCode.Mouse2: return "MMB";
                case KeyCode.Mouse3: return "MB4";
                case KeyCode.Mouse4: return "MB5";
                default: return key.ToString();
            }
        }

        public static string FormatConfigKey(ConfigEntry<KeyCode> entry, KeyCode fallback)
        {
            return FormatKeyCode(entry != null ? entry.Value : fallback);
        }
    }
}
