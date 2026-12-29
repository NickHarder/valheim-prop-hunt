using System;
using System.Collections.Generic;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class ConfigPresetsAndModesEnumTests
    {
        [Theory]
        [InlineData(MatchMode.Standard, false, true, "Standard")]
        [InlineData(MatchMode.PracticeHider, true, false, "Hider Practice")]
        [InlineData(MatchMode.PracticeSeeker, true, false, "Seeker Practice")]
        [InlineData(MatchMode.Infected, false, true, "Infected")]
        [InlineData(MatchMode.PropRoulette, false, true, "Prop Roulette")]
        [InlineData(MatchMode.Doppelganger, false, true, "Doppelganger")]
        [InlineData(MatchMode.TagSwap, false, true, "Tag Swap")]
        [InlineData(MatchMode.FreezeTag, false, true, "Freeze Tag")]
        [InlineData(MatchMode.HunterRevenge, false, true, "Hunter Revenge")]
        [InlineData(MatchMode.StormRoyale, false, true, "Odin's Storm")]
        [InlineData(MatchMode.WispHunt, false, true, "Wisplight Hunt")]
        [InlineData(MatchMode.GuessWho, false, true, "Guess Who")]
        public void MatchModeExtensions_VerifyPracticeCompetitiveAndDisplayName(
            MatchMode mode,
            bool expectedPractice,
            bool expectedCompetitive,
            string expectedDisplayName)
        {
            Assert.Equal(expectedPractice, mode.IsPractice());
            Assert.Equal(expectedCompetitive, mode.IsCompetitive());
            Assert.Equal(expectedDisplayName, mode.ToDisplayName());
        }

        [Fact]
        public void MatchMode_HasAll12ExpectedValues()
        {
            MatchMode[] values = (MatchMode[])Enum.GetValues(typeof(MatchMode));
            Assert.Equal(12, values.Length);
            Assert.Equal(0, (int)MatchMode.Standard);
            Assert.Equal(10, (int)MatchMode.WispHunt);
            Assert.Equal(11, (int)MatchMode.GuessWho);
            Assert.True(MatchMode.GuessWho.IsCompetitive());
            Assert.Equal("Guess Who", MatchMode.GuessWho.ToDisplayName());

            foreach (MatchMode mode in values)
            {
                Assert.NotEqual(mode.IsPractice(), mode.IsCompetitive());
                Assert.False(string.IsNullOrWhiteSpace(mode.ToDisplayName()));
            }
        }

        [Theory]
        [InlineData(RulePreset.Classic)]
        [InlineData(RulePreset.PartyChaos)]
        [InlineData(RulePreset.Hardcore)]
        [InlineData(RulePreset.NightHunt)]
        [InlineData(RulePreset.TinyTerror)]
        public void RulePresets_AllFivePresetsHaveValidBoundedValues(RulePreset preset)
        {
            RulePresetValues values = PropCatalog.GetRulePresetValues(preset);

            Assert.Equal(preset, values.Preset);
            Assert.False(string.IsNullOrWhiteSpace(values.DisplayName));
            Assert.InRange(values.PreHideSeconds, 5f, 180f);
            Assert.InRange(values.ActiveHuntSeconds, 30f, 900f);
            Assert.InRange(values.AutoTauntReminderSeconds, 0f, 300f);
            Assert.InRange(values.WrongHitPenaltyHp, 0f, 50f);
            Assert.InRange(values.DisguiseCooldownSeconds, 0f, 30f);
            Assert.InRange(values.TauntHealHp, 0f, 50f);
            Assert.InRange(values.SeekerSpeedMultiplier, 1.00f, 1.25f);
            Assert.InRange(values.SmallPropHp, 10f, 300f);
            Assert.InRange(values.MediumPropHp, 20f, 400f);
            Assert.InRange(values.LargePropHp, 30f, 500f);
            Assert.InRange(values.DecoyChargesPerRound, 0, 5);
            Assert.InRange(values.SmokeChargesPerRound, 0, 5);
            Assert.InRange(values.MaxHuntDisguiseSwaps, -1, 10);
            Assert.True(Enum.IsDefined(typeof(ArenaWeatherPreset), values.WeatherPreset));
            Assert.True(Enum.IsDefined(typeof(PropTierFilter), values.TierFilter));
        }

        [Fact]
        public void RulePresets_HaveExpectedDistinctGameplayIdentities()
        {
            RulePresetValues classic = PropCatalog.GetRulePresetValues(RulePreset.Classic);
            RulePresetValues party = PropCatalog.GetRulePresetValues(RulePreset.PartyChaos);
            RulePresetValues hardcore = PropCatalog.GetRulePresetValues(RulePreset.Hardcore);
            RulePresetValues night = PropCatalog.GetRulePresetValues(RulePreset.NightHunt);
            RulePresetValues tiny = PropCatalog.GetRulePresetValues(RulePreset.TinyTerror);

            Assert.Equal(ArenaWeatherPreset.ClearNoon, classic.WeatherPreset);
            Assert.Equal(PropTierFilter.All, classic.TierFilter);
            Assert.Equal(-1, classic.MaxHuntDisguiseSwaps);
            Assert.True(classic.AllowHiderJump);
            Assert.True(classic.AllowHiderSprint);

            Assert.True(party.DecoyChargesPerRound >= 2);
            Assert.True(party.SmokeChargesPerRound >= 2);
            Assert.True(party.WrongHitPenaltyHp < classic.WrongHitPenaltyHp);

            Assert.True(hardcore.PenalizeAirSwings);
            Assert.True(hardcore.WrongHitPenaltyHp > classic.WrongHitPenaltyHp);
            Assert.False(hardcore.AllowHiderJump);
            Assert.Equal(0, hardcore.DecoyChargesPerRound);
            Assert.Equal(0, hardcore.SmokeChargesPerRound);
            Assert.True(hardcore.MaxHuntDisguiseSwaps >= 0);

            Assert.Equal(ArenaWeatherPreset.MidnightTorchlight, night.WeatherPreset);

            Assert.Equal(PropTierFilter.SmallOnly, tiny.TierFilter);
        }

        [Fact]
        public void PropCatalog_VerifiedWeaponAndUtilityPrefabs_Has9UniqueExpectedPrefabs()
        {
            IReadOnlyList<string> prefabs = PropCatalog.VerifiedWeaponAndUtilityPrefabs;
            Assert.Equal(9, prefabs.Count);

            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < prefabs.Count; i++)
            {
                Assert.False(string.IsNullOrWhiteSpace(prefabs[i]));
                Assert.True(unique.Add(prefabs[i]), $"Duplicate weapon/utility prefab '{prefabs[i]}'.");
            }

            Assert.Contains("KnifeChitin", prefabs);
            Assert.Contains("SwordIron", prefabs);
            Assert.Contains("MaceIron", prefabs);
            Assert.Contains("AtgeirIron", prefabs);
            Assert.Contains("BowHuntsman", prefabs);
            Assert.Contains("ArrowFrost", prefabs);
            Assert.Contains("SpearChitin", prefabs);
            Assert.Contains("Torch", prefabs);
            Assert.Contains("Lantern", prefabs);
        }

        [Fact]
        public void NewEnums_HaveExpectedOrdinals()
        {
            Assert.Equal(0, (int)SeekerLoadoutClass.ScoutBlade);
            Assert.Equal(1, (int)SeekerLoadoutClass.WardenSword);
            Assert.Equal(2, (int)SeekerLoadoutClass.BreakerMace);
            Assert.Equal(3, (int)SeekerLoadoutClass.SweeperPolearm);

            Assert.Equal(0, (int)SeekerUtilityType.FrostTagBow);
            Assert.Equal(1, (int)SeekerUtilityType.HarpoonTether);

            Assert.Equal(0, (int)SeekerLoadoutMode.MatchKitSelector);
            Assert.Equal(1, (int)SeekerLoadoutMode.SurvivalGearNormalized);

            Assert.Equal(0, (int)ArenaWeatherPreset.ClearNoon);
            Assert.Equal(5, (int)ArenaWeatherPreset.Blizzard);

            Assert.Equal(0, (int)PropTierFilter.All);
            Assert.Equal(5, (int)PropTierFilter.MediumAndLarge);

            Assert.Equal(0, (int)RulePreset.Custom);
            Assert.Equal(5, (int)RulePreset.TinyTerror);
        }
    }
}
