using System;
using System.Collections.Generic;
using ValheimPropHunt.Combat;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class SeekerWeaponCatalogTests
    {
        private static int HitsToKill(float targetHp, float damagePerHit)
        {
            return (int)Math.Ceiling(targetHp / damagePerHit);
        }

        [Fact]
        public void AllLoadouts_ContainsExactlyFourDistinctArchetypes()
        {
            IReadOnlyList<SeekerWeaponStats> all = SeekerWeaponCatalog.AllLoadouts;
            Assert.Equal(4, all.Count);

            var classes = new HashSet<SeekerLoadoutClass>();
            var prefabs = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < all.Count; i++)
            {
                Assert.True(classes.Add(all[i].LoadoutClass));
                Assert.True(prefabs.Add(all[i].PrimaryPrefab));
                Assert.True(names.Add(all[i].DisplayName));
            }

            Assert.Contains("KnifeChitin", prefabs);
            Assert.Contains("SwordIron", prefabs);
            Assert.Contains("MaceIron", prefabs);
            Assert.Contains("AtgeirIron", prefabs);
        }

        [Theory]
        [InlineData(SeekerLoadoutClass.ScoutBlade, "Scout Blade", "KnifeChitin", 25f, 35f, 3f, 4f, 1.04f, 2.25f, false)]
        [InlineData(SeekerLoadoutClass.WardenSword, "Warden Sword", "SwordIron", 35f, 45f, 5f, 7f, 1.00f, 2.25f, false)]
        [InlineData(SeekerLoadoutClass.BreakerMace, "Breaker Mace", "MaceIron", 50f, 60f, 8f, 10f, 0.96f, 2.25f, false)]
        [InlineData(SeekerLoadoutClass.SweeperPolearm, "Sweeper Polearm", "AtgeirIron", 30f, 30f, 7f, 10f, 0.98f, 2.80f, true)]
        public void GetStats_ReturnsExactArchetypeNumbers(
            SeekerLoadoutClass cls,
            string expectedName,
            string expectedPrefab,
            float expectedPrimaryDmg,
            float expectedSecondaryDmg,
            float expectedWhiff,
            float expectedSecondaryWhiff,
            float expectedSpeed,
            float expectedMinRange,
            bool expectedAreaSpin)
        {
            SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(cls);

            Assert.Equal(cls, stats.LoadoutClass);
            Assert.Equal(expectedName, stats.DisplayName);
            Assert.Equal(expectedPrefab, stats.PrimaryPrefab);
            Assert.Equal(expectedPrimaryDmg, stats.PrimaryDamage);
            Assert.Equal(expectedSecondaryDmg, stats.SecondaryDamage);
            Assert.Equal(expectedWhiff, stats.BaseWhiffPenaltyHp);
            Assert.Equal(expectedSecondaryWhiff, stats.SecondaryWhiffPenaltyHp);
            Assert.Equal(expectedSpeed, stats.SpeedMultiplier);
            Assert.Equal(expectedMinRange, stats.MinMeleeRange);
            Assert.Equal(expectedAreaSpin, stats.AllowSecondaryAreaSpin);
        }

        [Theory]
        [InlineData(SeekerLoadoutClass.ScoutBlade, 3, 4, 6, 2, 3, 5)]
        [InlineData(SeekerLoadoutClass.WardenSword, 2, 3, 5, 2, 3, 4)]
        [InlineData(SeekerLoadoutClass.BreakerMace, 2, 2, 3, 1, 2, 3)]
        [InlineData(SeekerLoadoutClass.SweeperPolearm, 2, 4, 5, 2, 4, 5)]
        public void Archetypes_MatchExactHitsToKillBreakpointsAgainst60_100_150HpProps(
            SeekerLoadoutClass cls,
            int primarySmallHits,
            int primaryMediumHits,
            int primaryLargeHits,
            int secondarySmallHits,
            int secondaryMediumHits,
            int secondaryLargeHits)
        {
            SeekerWeaponStats stats = SeekerWeaponCatalog.GetStats(cls);

            Assert.Equal(primarySmallHits, HitsToKill(60f, stats.PrimaryDamage));
            Assert.Equal(primaryMediumHits, HitsToKill(100f, stats.PrimaryDamage));
            Assert.Equal(primaryLargeHits, HitsToKill(150f, stats.PrimaryDamage));

            Assert.Equal(secondarySmallHits, HitsToKill(60f, stats.SecondaryDamage));
            Assert.Equal(secondaryMediumHits, HitsToKill(100f, stats.SecondaryDamage));
            Assert.Equal(secondaryLargeHits, HitsToKill(150f, stats.SecondaryDamage));
        }

        [Fact]
        public void ScaleDamage_ScalesProportionallyAndClampsSafely()
        {
            Assert.Equal(25f, SeekerWeaponCatalog.ScaleDamage(25f, 35f), 3);
            Assert.Equal(35f, SeekerWeaponCatalog.ScaleDamage(35f, 35f), 3);
            Assert.Equal(50f, SeekerWeaponCatalog.ScaleDamage(50f, 35f), 3);

            Assert.Equal(50f, SeekerWeaponCatalog.ScaleDamage(25f, 70f), 3);
            Assert.Equal(100f, SeekerWeaponCatalog.ScaleDamage(50f, 70f), 3);
            Assert.Equal(17.5f, SeekerWeaponCatalog.ScaleDamage(35f, 17.5f), 3);

            Assert.Equal(1f, SeekerWeaponCatalog.ScaleDamage(35f, 0f), 3);
            Assert.Equal(1f, SeekerWeaponCatalog.ScaleDamage(35f, -10f), 3);
            Assert.Equal(1f, SeekerWeaponCatalog.ScaleDamage(25f, 0.01f), 3);
            Assert.Equal(1f, SeekerWeaponCatalog.ScaleDamage(float.NaN, 35f), 3);
            Assert.Equal(1f, SeekerWeaponCatalog.ScaleDamage(35f, float.PositiveInfinity), 3);
        }

        [Fact]
        public void ScaleWhiffPenalty_ScalesProportionallyAndSupportsZeroDisable()
        {
            Assert.Equal(3f, SeekerWeaponCatalog.ScaleWhiffPenalty(3f, 5f), 3);
            Assert.Equal(5f, SeekerWeaponCatalog.ScaleWhiffPenalty(5f, 5f), 3);
            Assert.Equal(8f, SeekerWeaponCatalog.ScaleWhiffPenalty(8f, 5f), 3);
            Assert.Equal(10f, SeekerWeaponCatalog.ScaleWhiffPenalty(10f, 5f), 3);

            Assert.Equal(6f, SeekerWeaponCatalog.ScaleWhiffPenalty(3f, 10f), 3);
            Assert.Equal(16f, SeekerWeaponCatalog.ScaleWhiffPenalty(8f, 10f), 3);
            Assert.Equal(4f, SeekerWeaponCatalog.ScaleWhiffPenalty(8f, 2.5f), 3);

            Assert.Equal(0f, SeekerWeaponCatalog.ScaleWhiffPenalty(8f, 0f), 3);
            Assert.Equal(0f, SeekerWeaponCatalog.ScaleWhiffPenalty(8f, -5f), 3);
            Assert.Equal(0f, SeekerWeaponCatalog.ScaleWhiffPenalty(0f, 5f), 3);
            Assert.Equal(0f, SeekerWeaponCatalog.ScaleWhiffPenalty(float.NaN, 5f), 3);
            Assert.Equal(0f, SeekerWeaponCatalog.ScaleWhiffPenalty(5f, float.PositiveInfinity), 3);
        }

        [Theory]
        [InlineData(1, SeekerLoadoutClass.WardenSword)]     // Swords
        [InlineData(2, SeekerLoadoutClass.ScoutBlade)]      // Knives
        [InlineData(3, SeekerLoadoutClass.BreakerMace)]     // Clubs
        [InlineData(4, SeekerLoadoutClass.SweeperPolearm)]  // Polearms
        [InlineData(7, SeekerLoadoutClass.WardenSword)]     // Axes
        [InlineData(11, SeekerLoadoutClass.ScoutBlade)]     // Unarmed
        [InlineData(0, SeekerLoadoutClass.WardenSword)]     // None -> default
        [InlineData(5, SeekerLoadoutClass.WardenSword)]     // Spears -> default
        [InlineData(999, SeekerLoadoutClass.WardenSword)]   // All -> default
        [InlineData(-1, SeekerLoadoutClass.WardenSword)]    // Invalid -> default
        public void MapVanillaSkillCodeToClass_MapsExactValheim10SkillIntegers(
            int skillCode,
            SeekerLoadoutClass expected)
        {
            Assert.Equal(expected, SeekerWeaponCatalog.MapVanillaSkillCodeToClass(skillCode));
        }

        [Fact]
        public void Utilities_ReturnExactPrefabsAmmoDisplayNamesAndCooldowns()
        {
            Assert.Equal("BowHuntsman", SeekerWeaponCatalog.GetUtilityPrefab(SeekerUtilityType.FrostTagBow));
            Assert.Equal("ArrowFrost", SeekerWeaponCatalog.GetUtilityAmmoPrefab(SeekerUtilityType.FrostTagBow));
            Assert.Equal("Frost Tag Bow", SeekerWeaponCatalog.GetUtilityDisplayName(SeekerUtilityType.FrostTagBow));
            Assert.Equal(12f, SeekerWeaponCatalog.GetUtilityCooldownSeconds(SeekerUtilityType.FrostTagBow));

            Assert.Equal("SpearChitin", SeekerWeaponCatalog.GetUtilityPrefab(SeekerUtilityType.HarpoonTether));
            Assert.Equal(string.Empty, SeekerWeaponCatalog.GetUtilityAmmoPrefab(SeekerUtilityType.HarpoonTether));
            Assert.Equal("Harpoon Tether", SeekerWeaponCatalog.GetUtilityDisplayName(SeekerUtilityType.HarpoonTether));
            Assert.Equal(15f, SeekerWeaponCatalog.GetUtilityCooldownSeconds(SeekerUtilityType.HarpoonTether));

            Assert.True(SeekerWeaponCatalog.IsUtilityPrefabName("BowHuntsman"));
            Assert.True(SeekerWeaponCatalog.IsUtilityPrefabName("SpearChitin(Clone)"));
            Assert.False(SeekerWeaponCatalog.IsUtilityPrefabName("SwordIron"));
        }

        [Theory]
        [InlineData(ArenaWeatherPreset.ClearNoon, false)]
        [InlineData(ArenaWeatherPreset.GoldenSunset, false)]
        [InlineData(ArenaWeatherPreset.MidnightTorchlight, true)]
        [InlineData(ArenaWeatherPreset.MistyFog, true)]
        [InlineData(ArenaWeatherPreset.Thunderstorm, true)]
        [InlineData(ArenaWeatherPreset.Blizzard, true)]
        public void NeedsDarkWeatherLight_MatchesBrightAndDarkWeatherPresets(
            ArenaWeatherPreset weather,
            bool expectedNeedsLight)
        {
            Assert.Equal(expectedNeedsLight, SeekerWeaponCatalog.NeedsDarkWeatherLight(weather));
        }
    }
}
