using System;
using System.Collections.Generic;
using ValheimPropHunt.Core;

namespace ValheimPropHunt.Combat
{
    public readonly struct SeekerWeaponStats
    {
        public SeekerLoadoutClass LoadoutClass { get; }
        public string DisplayName { get; }
        public string PrimaryPrefab { get; }
        public float PrimaryDamage { get; }
        public float SecondaryDamage { get; }
        public float BaseWhiffPenaltyHp { get; }
        public float SecondaryWhiffPenaltyHp { get; }
        public float SpeedMultiplier { get; }
        public float MinMeleeRange { get; }
        public bool AllowSecondaryAreaSpin { get; }

        public SeekerWeaponStats(
            SeekerLoadoutClass loadoutClass,
            string displayName,
            string primaryPrefab,
            float primaryDamage,
            float secondaryDamage,
            float baseWhiffPenaltyHp,
            float secondaryWhiffPenaltyHp,
            float speedMultiplier,
            float minMeleeRange,
            bool allowSecondaryAreaSpin)
        {
            LoadoutClass = loadoutClass;
            DisplayName = displayName ?? string.Empty;
            PrimaryPrefab = primaryPrefab ?? string.Empty;
            PrimaryDamage = primaryDamage;
            SecondaryDamage = secondaryDamage;
            BaseWhiffPenaltyHp = baseWhiffPenaltyHp;
            SecondaryWhiffPenaltyHp = secondaryWhiffPenaltyHp;
            SpeedMultiplier = speedMultiplier;
            MinMeleeRange = minMeleeRange;
            AllowSecondaryAreaSpin = allowSecondaryAreaSpin;
        }
    }

    /// <summary>
    /// Pure C# catalog defining the 4 Seeker weapon archetypes, tactical utility gadgets,
    /// proportional damage/whiff scaling, vanilla skill mapping, and dark-weather lighting rules.
    /// </summary>
    public static class SeekerWeaponCatalog
    {
        public const float DefaultBaseMeleeDamage = 35f;
        public const float DefaultBaseWhiffPenaltyHp = 5f;
        public const float UtilityTagDamageHp = 5f;
        public const float UtilitySlowDurationSeconds = 2.5f;

        // Verified Valheim 1.0 Skills.SkillType integer values from assembly_valheim.dll
        private const int SkillSwords = 1;
        private const int SkillKnives = 2;
        private const int SkillClubs = 3;
        private const int SkillPolearms = 4;
        private const int SkillAxes = 7;
        private const int SkillUnarmed = 11;

        private static readonly SeekerWeaponStats ScoutBladeStats = new SeekerWeaponStats(
            SeekerLoadoutClass.ScoutBlade,
            "Scout Blade",
            "KnifeChitin",
            primaryDamage: 25f,
            secondaryDamage: 35f,
            baseWhiffPenaltyHp: 3f,
            secondaryWhiffPenaltyHp: 4f,
            speedMultiplier: 1.04f,
            minMeleeRange: 2.25f,
            allowSecondaryAreaSpin: false);

        private static readonly SeekerWeaponStats WardenSwordStats = new SeekerWeaponStats(
            SeekerLoadoutClass.WardenSword,
            "Warden Sword",
            "SwordIron",
            primaryDamage: 35f,
            secondaryDamage: 45f,
            baseWhiffPenaltyHp: 5f,
            secondaryWhiffPenaltyHp: 7f,
            speedMultiplier: 1.00f,
            minMeleeRange: 2.25f,
            allowSecondaryAreaSpin: false);

        private static readonly SeekerWeaponStats BreakerMaceStats = new SeekerWeaponStats(
            SeekerLoadoutClass.BreakerMace,
            "Breaker Mace",
            "MaceIron",
            primaryDamage: 50f,
            secondaryDamage: 60f,
            baseWhiffPenaltyHp: 8f,
            secondaryWhiffPenaltyHp: 10f,
            speedMultiplier: 0.96f,
            minMeleeRange: 2.25f,
            allowSecondaryAreaSpin: false);

        private static readonly SeekerWeaponStats SweeperPolearmStats = new SeekerWeaponStats(
            SeekerLoadoutClass.SweeperPolearm,
            "Sweeper Polearm",
            "AtgeirIron",
            primaryDamage: 30f,
            secondaryDamage: 30f,
            baseWhiffPenaltyHp: 7f,
            secondaryWhiffPenaltyHp: 10f,
            speedMultiplier: 0.98f,
            minMeleeRange: 2.80f,
            allowSecondaryAreaSpin: true);

        private static readonly IReadOnlyList<SeekerWeaponStats> s_allLoadouts = Array.AsReadOnly(new[]
        {
            ScoutBladeStats,
            WardenSwordStats,
            BreakerMaceStats,
            SweeperPolearmStats
        });

        public static IReadOnlyList<SeekerWeaponStats> AllLoadouts => s_allLoadouts;

        public static SeekerWeaponStats GetStats(SeekerLoadoutClass cls)
        {
            switch (cls)
            {
                case SeekerLoadoutClass.ScoutBlade:
                    return ScoutBladeStats;
                case SeekerLoadoutClass.WardenSword:
                    return WardenSwordStats;
                case SeekerLoadoutClass.BreakerMace:
                    return BreakerMaceStats;
                case SeekerLoadoutClass.SweeperPolearm:
                    return SweeperPolearmStats;
                default:
                    return WardenSwordStats;
            }
        }

        public static bool TryGetByPrefabName(string prefabName, out SeekerWeaponStats stats)
        {
            string normalized = NormalizePrefabName(prefabName);
            if (!string.IsNullOrEmpty(normalized))
            {
                for (int i = 0; i < s_allLoadouts.Count; i++)
                {
                    if (string.Equals(s_allLoadouts[i].PrimaryPrefab, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        stats = s_allLoadouts[i];
                        return true;
                    }
                }
            }

            stats = WardenSwordStats;
            return false;
        }

        public static SeekerLoadoutClass MapVanillaSkillCodeToClass(int skillTypeInt)
        {
            switch (skillTypeInt)
            {
                case SkillSwords:
                case SkillAxes:
                    return SeekerLoadoutClass.WardenSword;
                case SkillKnives:
                case SkillUnarmed:
                    return SeekerLoadoutClass.ScoutBlade;
                case SkillClubs:
                    return SeekerLoadoutClass.BreakerMace;
                case SkillPolearms:
                    return SeekerLoadoutClass.SweeperPolearm;
                default:
                    return SeekerLoadoutClass.WardenSword;
            }
        }

        public static float ScaleDamage(float classDamage, float configuredBaseMeleeDamage)
        {
            if (float.IsNaN(classDamage) || float.IsInfinity(classDamage) ||
                float.IsNaN(configuredBaseMeleeDamage) || float.IsInfinity(configuredBaseMeleeDamage) ||
                configuredBaseMeleeDamage <= 0f)
            {
                return 1f;
            }

            return Math.Max(1f, classDamage * (configuredBaseMeleeDamage / DefaultBaseMeleeDamage));
        }

        public static float ScaleWhiffPenalty(float classWhiffHp, float configuredBaseWhiffHp)
        {
            if (float.IsNaN(classWhiffHp) || float.IsInfinity(classWhiffHp) || classWhiffHp <= 0f ||
                float.IsNaN(configuredBaseWhiffHp) || float.IsInfinity(configuredBaseWhiffHp) ||
                configuredBaseWhiffHp <= 0f)
            {
                return 0f;
            }

            return classWhiffHp * (configuredBaseWhiffHp / DefaultBaseWhiffPenaltyHp);
        }

        public static string GetUtilityPrefab(SeekerUtilityType util)
        {
            switch (util)
            {
                case SeekerUtilityType.HarpoonTether:
                    return "SpearChitin";
                case SeekerUtilityType.FrostTagBow:
                default:
                    return "BowHuntsman";
            }
        }

        public static string GetUtilityAmmoPrefab(SeekerUtilityType util)
        {
            switch (util)
            {
                case SeekerUtilityType.HarpoonTether:
                    return string.Empty;
                case SeekerUtilityType.FrostTagBow:
                default:
                    return "ArrowFrost";
            }
        }

        public static string GetUtilityDisplayName(SeekerUtilityType util)
        {
            switch (util)
            {
                case SeekerUtilityType.HarpoonTether:
                    return "Harpoon Tether";
                case SeekerUtilityType.FrostTagBow:
                default:
                    return "Frost Tag Bow";
            }
        }

        public static float GetUtilityCooldownSeconds(SeekerUtilityType util)
        {
            switch (util)
            {
                case SeekerUtilityType.HarpoonTether:
                    return 15f;
                case SeekerUtilityType.FrostTagBow:
                default:
                    return 12f;
            }
        }

        public static bool IsUtilityPrefabName(string prefabName)
        {
            string normalized = NormalizePrefabName(prefabName);
            return string.Equals(normalized, "BowHuntsman", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(normalized, "SpearChitin", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOneHandedLoadout(SeekerLoadoutClass cls)
        {
            return cls != SeekerLoadoutClass.SweeperPolearm;
        }

        public static bool NeedsDarkWeatherLight(ArenaWeatherPreset weather)
        {
            switch (weather)
            {
                case ArenaWeatherPreset.MidnightTorchlight:
                case ArenaWeatherPreset.MistyFog:
                case ArenaWeatherPreset.Thunderstorm:
                case ArenaWeatherPreset.Blizzard:
                    return true;
                case ArenaWeatherPreset.ClearNoon:
                case ArenaWeatherPreset.GoldenSunset:
                default:
                    return false;
            }
        }

        private static string NormalizePrefabName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
            {
                return string.Empty;
            }

            string trimmed = prefabName.Trim();
            const string cloneSuffix = "(Clone)";
            if (trimmed.EndsWith(cloneSuffix, StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - cloneSuffix.Length).Trim();
            }

            return trimmed;
        }
    }
}
