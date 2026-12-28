using System;
using BepInEx.Configuration;
using UnityEngine;

namespace ValheimPropHunt.Config
{
    public static class PropHuntConfig
    {
        private const byte SyncProtocolVersion = 3;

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
        public static ConfigEntry<float> SeekerBaseHp { get; private set; }
        public static ConfigEntry<float> SeekerBaseStamina { get; private set; }
        public static ConfigEntry<float> HiderBaseStamina { get; private set; }
        public static ConfigEntry<float> SeekerSpeedMultiplier { get; private set; }
        public static ConfigEntry<float> SmallPropHp { get; private set; }
        public static ConfigEntry<float> MediumPropHp { get; private set; }
        public static ConfigEntry<float> LargePropHp { get; private set; }
        public static ConfigEntry<float> ArenaCenterX { get; private set; }
        public static ConfigEntry<float> ArenaCenterZ { get; private set; }
        public static ConfigEntry<float> ArenaAltitudeY { get; private set; }

        public static ConfigEntry<bool> PenalizeAirSwings { get; private set; }
        public static ConfigEntry<bool> InfectedMode { get; private set; }
        public static ConfigEntry<bool> ForceAutoTaunt { get; private set; }

        public static ConfigEntry<KeyCode> DisguiseKey { get; private set; }
        public static ConfigEntry<KeyCode> RotateLeftKey { get; private set; }
        public static ConfigEntry<KeyCode> RotateRightKey { get; private set; }
        public static ConfigEntry<KeyCode> LockPositionKey { get; private set; }
        public static ConfigEntry<KeyCode> TauntKey { get; private set; }
        public static ConfigEntry<KeyCode> ScoreboardKey { get; private set; }

        public static ConfigEntry<string> CustomWhitelistAdditions { get; private set; }
        public static ConfigEntry<string> CustomWhitelistExclusions { get; private set; }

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

        public static float EffectiveSeekerBaseHp =>
            _hasSyncedOverrides ? _syncSeekerBaseHp : (SeekerBaseHp?.Value ?? 150f);

        public static float EffectiveSeekerBaseStamina =>
            _hasSyncedOverrides ? _syncSeekerBaseStamina : (SeekerBaseStamina?.Value ?? 150f);

        public static float EffectiveHiderBaseStamina =>
            _hasSyncedOverrides ? _syncHiderBaseStamina : (HiderBaseStamina?.Value ?? 140f);

        public static float EffectiveSeekerSpeedMultiplier =>
            _hasSyncedOverrides ? _syncSeekerSpeedMultiplier : (SeekerSpeedMultiplier?.Value ?? 1.07f);

        public static float EffectiveSmallPropHp =>
            _hasSyncedOverrides ? _syncSmallPropHp : (SmallPropHp?.Value ?? 50f);

        public static float EffectiveMediumPropHp =>
            _hasSyncedOverrides ? _syncMediumPropHp : (MediumPropHp?.Value ?? 85f);

        public static float EffectiveLargePropHp =>
            _hasSyncedOverrides ? _syncLargePropHp : (LargePropHp?.Value ?? 120f);

        public static string EffectiveCustomWhitelistAdditions =>
            _hasSyncedOverrides ? _syncCustomWhitelistAdditions : (CustomWhitelistAdditions?.Value ?? string.Empty);

        public static string EffectiveCustomWhitelistExclusions =>
            _hasSyncedOverrides ? _syncCustomWhitelistExclusions : (CustomWhitelistExclusions?.Value ?? string.Empty);

        public static void Bind(ConfigFile config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            // Timers
            PreHideSeconds = config.Bind(
                "Timers",
                "PreHideSeconds",
                35f,
                new ConfigDescription(
                    "Duration (seconds) of the pre-round hiding phase while Seekers are blindfolded.",
                    new AcceptableValueRange<float>(5f, 180f)));

            ActiveHuntSeconds = config.Bind(
                "Timers",
                "ActiveHuntSeconds",
                240f,
                new ConfigDescription(
                    "Duration (seconds) of the active hunt phase.",
                    new AcceptableValueRange<float>(30f, 900f)));

            RoundEndSeconds = config.Bind(
                "Timers",
                "RoundEndSeconds",
                12f,
                new ConfigDescription(
                    "Duration (seconds) to display round results before resetting.",
                    new AcceptableValueRange<float>(3f, 60f)));

            DisguiseCooldownSeconds = config.Bind(
                "Timers",
                "DisguiseCooldownSeconds",
                2f,
                new ConfigDescription(
                    "Cooldown (seconds) between changing prop disguises during a round.",
                    new AcceptableValueRange<float>(0f, 30f)));

            TauntCooldownSeconds = config.Bind(
                "Timers",
                "TauntCooldownSeconds",
                10f,
                new ConfigDescription(
                    "Cooldown (seconds) between manual 3D spatial prop taunts.",
                    new AcceptableValueRange<float>(1f, 60f)));

            AutoTauntReminderSeconds = config.Bind(
                "Timers",
                "AutoTauntReminderSeconds",
                60f,
                new ConfigDescription(
                    "Seconds without a manual taunt before prompting or triggering a periodic taunt reminder (0 disables).",
                    new AcceptableValueRange<float>(0f, 300f)));

            FinalClimaxPulseSeconds = config.Bind(
                "Timers",
                "FinalClimaxPulseSeconds",
                30f,
                new ConfigDescription(
                    "Remaining hunt seconds at which Hiders emit a one-time climax sound pulse (0 disables).",
                    new AcceptableValueRange<float>(0f, 120f)));

            // Combat & Rules
            WrongHitPenaltyHp = config.Bind(
                "Combat",
                "WrongHitPenaltyHp",
                5f,
                new ConfigDescription(
                    "HP lost by a Seeker per swing that strikes non-Hider props without hitting a Hider.",
                    new AcceptableValueRange<float>(0f, 50f)));

            SeekerMeleeDamage = config.Bind(
                "Combat",
                "SeekerMeleeDamage",
                35f,
                new ConfigDescription(
                    "Normalized melee damage dealt by Seekers to Hiders per hit.",
                    new AcceptableValueRange<float>(10f, 150f)));

            SeekerHitHealHp = config.Bind(
                "Combat",
                "SeekerHitHealHp",
                10f,
                new ConfigDescription(
                    "HP restored to a Seeker when landing a melee hit on a Hider.",
                    new AcceptableValueRange<float>(0f, 100f)));

            SeekerKillHealHp = config.Bind(
                "Combat",
                "SeekerKillHealHp",
                25f,
                new ConfigDescription(
                    "Bonus HP restored to a Seeker when eliminating a Hider.",
                    new AcceptableValueRange<float>(0f, 150f)));

            TauntHealHp = config.Bind(
                "Combat",
                "TauntHealHp",
                8f,
                new ConfigDescription(
                    "HP restored to a Hider when manually triggering a spatial taunt during Active Hunt.",
                    new AcceptableValueRange<float>(0f, 50f)));

            PenalizeAirSwings = config.Bind(
                "Combat",
                "PenalizeAirSwings",
                false,
                "If true, pure air swings also deduct WrongHitPenaltyHp.");

            InfectedMode = config.Bind(
                "Rules",
                "InfectedMode",
                false,
                "If true, eliminated Hiders respawn as Seekers instead of becoming Spectators.");

            ForceAutoTaunt = config.Bind(
                "Rules",
                "ForceAutoTaunt",
                true,
                "If true, periodic auto-taunt emits a spatial sound automatically instead of only displaying a reminder.");

            // Stats & Health Tiers
            SeekerBaseHp = config.Bind(
                "Stats",
                "SeekerBaseHp",
                150f,
                new ConfigDescription(
                    "Normalized max HP for Seekers during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 500f)));

            SeekerBaseStamina = config.Bind(
                "Stats",
                "SeekerBaseStamina",
                150f,
                new ConfigDescription(
                    "Normalized max stamina for Seekers during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 400f)));

            HiderBaseStamina = config.Bind(
                "Stats",
                "HiderBaseStamina",
                140f,
                new ConfigDescription(
                    "Normalized max stamina for Hiders during a Prop Hunt match.",
                    new AcceptableValueRange<float>(50f, 400f)));

            SeekerSpeedMultiplier = config.Bind(
                "Stats",
                "SeekerSpeedMultiplier",
                1.07f,
                new ConfigDescription(
                    "Movement speed multiplier applied to Seekers during Active Hunt.",
                    new AcceptableValueRange<float>(1.00f, 1.25f)));

            SmallPropHp = config.Bind(
                "Stats",
                "SmallPropHp",
                50f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Small props.",
                    new AcceptableValueRange<float>(10f, 300f)));

            MediumPropHp = config.Bind(
                "Stats",
                "MediumPropHp",
                85f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Medium props.",
                    new AcceptableValueRange<float>(20f, 400f)));

            LargePropHp = config.Bind(
                "Stats",
                "LargePropHp",
                120f,
                new ConfigDescription(
                    "Max HP assigned to Hiders disguised as Large props.",
                    new AcceptableValueRange<float>(30f, 500f)));

            // Sky Arena
            ArenaCenterX = config.Bind(
                "Arena",
                "ArenaCenterX",
                0f,
                "World X coordinate for sky arena instantiation.");

            ArenaCenterZ = config.Bind(
                "Arena",
                "ArenaCenterZ",
                0f,
                "World Z coordinate for sky arena instantiation.");

            ArenaAltitudeY = config.Bind(
                "Arena",
                "ArenaAltitudeY",
                5600f,
                new ConfigDescription(
                    "World Y altitude for sky arenas (must stay safely above Y=5000m vanilla dungeons).",
                    new AcceptableValueRange<float>(5500f, 6500f)));

            // Keybinds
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

            ScoreboardKey = config.Bind(
                "Controls",
                "ScoreboardKey",
                KeyCode.F3,
                "Key held to view the Prop Hunt match scoreboard.");

            // Custom Whitelist Overrides
            CustomWhitelistAdditions = config.Bind(
                "Whitelist",
                "CustomWhitelistAdditions",
                string.Empty,
                "Comma-separated prefab names (or prefab:tier like piece_barrel:Small) added to the prop whitelist.");

            CustomWhitelistExclusions = config.Bind(
                "Whitelist",
                "CustomWhitelistExclusions",
                string.Empty,
                "Comma-separated prefab names excluded from the default prop whitelist.");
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
            pkg.Write(SmallPropHp?.Value ?? 50f);
            pkg.Write(MediumPropHp?.Value ?? 85f);
            pkg.Write(LargePropHp?.Value ?? 120f);
            pkg.Write(SeekerMeleeDamage?.Value ?? 35f);
            pkg.Write(SeekerHitHealHp?.Value ?? 10f);
            pkg.Write(SeekerKillHealHp?.Value ?? 25f);
            pkg.Write(TauntHealHp?.Value ?? 8f);
            pkg.Write(ForceAutoTaunt?.Value ?? true);
            pkg.Write(FinalClimaxPulseSeconds?.Value ?? 30f);
            pkg.Write(CustomWhitelistAdditions?.Value ?? string.Empty);
            pkg.Write(CustomWhitelistExclusions?.Value ?? string.Empty);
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
            _hasSyncedOverrides = true;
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
        }
    }
}
