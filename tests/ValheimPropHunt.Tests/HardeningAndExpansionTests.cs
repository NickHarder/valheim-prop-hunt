#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using ValheimPropHunt.Match;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class HardeningAndExpansionTests
    {
        private static List<MatchParticipant> MakePlayers(int count)
        {
            var list = new List<MatchParticipant>(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(new MatchParticipant
                {
                    PeerUid = i == 0 ? 0L : 2000L + i,
                    PlayerId = 500L + i,
                    PlayerName = $"Raider{i + 1}",
                    Alive = true
                });
            }

            return list;
        }

        // -----------------------------------------------------------------
        // PropCatalog Token Parsers
        // -----------------------------------------------------------------

        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("   \t  ", "")]
        [InlineData("Prop Roulette", "proproulette")]
        [InlineData("Midnight_Torchlight", "midnighttorchlight")]
        [InlineData("party-chaos!", "partychaos")]
        [InlineData("Small_And_Medium 2", "smallandmedium2")]
        public void PropCatalog_NormalizeToken_StripsWhitespacePunctuationAndLowercases(string? raw, string expected)
        {
            Assert.Equal(expected, PropCatalog.NormalizeToken(raw!));
        }

        [Theory]
        [InlineData("standard", MatchMode.Standard)]
        [InlineData("Classic", MatchMode.Standard)]
        [InlineData("0", MatchMode.Standard)]
        [InlineData("infected", MatchMode.Infected)]
        [InlineData("infection", MatchMode.Infected)]
        [InlineData("3", MatchMode.Infected)]
        [InlineData("proproulette", MatchMode.PropRoulette)]
        [InlineData("Prop Roulette", MatchMode.PropRoulette)]
        [InlineData("roulette", MatchMode.PropRoulette)]
        [InlineData("4", MatchMode.PropRoulette)]
        [InlineData("doppelganger", MatchMode.Doppelganger)]
        [InlineData("mimic", MatchMode.Doppelganger)]
        [InlineData("mimics", MatchMode.Doppelganger)]
        [InlineData("5", MatchMode.Doppelganger)]
        [InlineData("tagswap", MatchMode.TagSwap)]
        [InlineData("Tag-Swap", MatchMode.TagSwap)]
        [InlineData("swap", MatchMode.TagSwap)]
        [InlineData("tag", MatchMode.TagSwap)]
        [InlineData("6", MatchMode.TagSwap)]
        [InlineData("freezetag", MatchMode.FreezeTag)]
        [InlineData("Freeze_Tag", MatchMode.FreezeTag)]
        [InlineData("freeze", MatchMode.FreezeTag)]
        [InlineData("7", MatchMode.FreezeTag)]
        [InlineData("hunterrevenge", MatchMode.HunterRevenge)]
        [InlineData("Hunter Revenge", MatchMode.HunterRevenge)]
        [InlineData("revenge", MatchMode.HunterRevenge)]
        [InlineData("stormroyale", MatchMode.StormRoyale)]
        [InlineData("Odin's Storm", MatchMode.StormRoyale)]
        [InlineData("odinstorm", MatchMode.StormRoyale)]
        [InlineData("storm", MatchMode.StormRoyale)]
        [InlineData("WispHunt", MatchMode.WispHunt)]
        [InlineData("Wisplight Hunt", MatchMode.WispHunt)]
        [InlineData("wisplight", MatchMode.WispHunt)]
        [InlineData("shroud", MatchMode.WispHunt)]
        [InlineData("10", MatchMode.WispHunt)]
        public void PropCatalog_TryParseCompetitiveMode_ParsesValidTokensAndNumbers(string raw, MatchMode expected)
        {
            Assert.True(PropCatalog.TryParseCompetitiveMode(raw, out MatchMode parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("1")]
        [InlineData("2")]
        [InlineData("-1")]
        [InlineData("99")]
        [InlineData("practicehider")]
        [InlineData("practiceseeker")]
        [InlineData("battle_royale")]
        public void PropCatalog_TryParseCompetitiveMode_RejectsPracticeAndInvalidInputs(string? raw)
        {
            Assert.False(PropCatalog.TryParseCompetitiveMode(raw!, out _));
        }

        [Theory]
        [InlineData("clearnoon", ArenaWeatherPreset.ClearNoon)]
        [InlineData("clear", ArenaWeatherPreset.ClearNoon)]
        [InlineData("noon", ArenaWeatherPreset.ClearNoon)]
        [InlineData("day", ArenaWeatherPreset.ClearNoon)]
        [InlineData("0", ArenaWeatherPreset.ClearNoon)]
        [InlineData("Golden Sunset", ArenaWeatherPreset.GoldenSunset)]
        [InlineData("sunset", ArenaWeatherPreset.GoldenSunset)]
        [InlineData("dusk", ArenaWeatherPreset.GoldenSunset)]
        [InlineData("1", ArenaWeatherPreset.GoldenSunset)]
        [InlineData("Midnight_Torchlight", ArenaWeatherPreset.MidnightTorchlight)]
        [InlineData("midnight", ArenaWeatherPreset.MidnightTorchlight)]
        [InlineData("night", ArenaWeatherPreset.MidnightTorchlight)]
        [InlineData("torchlight", ArenaWeatherPreset.MidnightTorchlight)]
        [InlineData("2", ArenaWeatherPreset.MidnightTorchlight)]
        [InlineData("Misty-Fog", ArenaWeatherPreset.MistyFog)]
        [InlineData("misty", ArenaWeatherPreset.MistyFog)]
        [InlineData("fog", ArenaWeatherPreset.MistyFog)]
        [InlineData("3", ArenaWeatherPreset.MistyFog)]
        [InlineData("thunderstorm", ArenaWeatherPreset.Thunderstorm)]
        [InlineData("thunder", ArenaWeatherPreset.Thunderstorm)]
        [InlineData("storm", ArenaWeatherPreset.Thunderstorm)]
        [InlineData("4", ArenaWeatherPreset.Thunderstorm)]
        [InlineData("blizzard", ArenaWeatherPreset.Blizzard)]
        [InlineData("snow", ArenaWeatherPreset.Blizzard)]
        [InlineData("snowstorm", ArenaWeatherPreset.Blizzard)]
        [InlineData("5", ArenaWeatherPreset.Blizzard)]
        public void PropCatalog_TryParseWeatherPreset_ParsesAllPresetsAndAliases(string raw, ArenaWeatherPreset expected)
        {
            Assert.True(PropCatalog.TryParseWeatherPreset(raw, out ArenaWeatherPreset parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("-1")]
        [InlineData("6")]
        [InlineData("ashlands_volcano")]
        public void PropCatalog_TryParseWeatherPreset_RejectsInvalidInputs(string? raw)
        {
            Assert.False(PropCatalog.TryParseWeatherPreset(raw!, out _));
        }

        [Theory]
        [InlineData("all", PropTierFilter.All)]
        [InlineData("0", PropTierFilter.All)]
        [InlineData("smallonly", PropTierFilter.SmallOnly)]
        [InlineData("small", PropTierFilter.SmallOnly)]
        [InlineData("1", PropTierFilter.SmallOnly)]
        [InlineData("mediumonly", PropTierFilter.MediumOnly)]
        [InlineData("medium", PropTierFilter.MediumOnly)]
        [InlineData("2", PropTierFilter.MediumOnly)]
        [InlineData("largeonly", PropTierFilter.LargeOnly)]
        [InlineData("large", PropTierFilter.LargeOnly)]
        [InlineData("3", PropTierFilter.LargeOnly)]
        [InlineData("Small_And_Medium", PropTierFilter.SmallAndMedium)]
        [InlineData("smallmedium", PropTierFilter.SmallAndMedium)]
        [InlineData("4", PropTierFilter.SmallAndMedium)]
        [InlineData("Medium-And-Large", PropTierFilter.MediumAndLarge)]
        [InlineData("mediumlarge", PropTierFilter.MediumAndLarge)]
        [InlineData("5", PropTierFilter.MediumAndLarge)]
        public void PropCatalog_TryParseTierFilter_ParsesAllFiltersAndAliases(string raw, PropTierFilter expected)
        {
            Assert.True(PropCatalog.TryParseTierFilter(raw, out PropTierFilter parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("-1")]
        [InlineData("6")]
        [InlineData("tiny")]
        public void PropCatalog_TryParseTierFilter_RejectsInvalidInputs(string? raw)
        {
            Assert.False(PropCatalog.TryParseTierFilter(raw!, out _));
        }

        [Theory]
        [InlineData("matchkitselector", SeekerLoadoutMode.MatchKitSelector)]
        [InlineData("matchkits", SeekerLoadoutMode.MatchKitSelector)]
        [InlineData("kits", SeekerLoadoutMode.MatchKitSelector)]
        [InlineData("kit", SeekerLoadoutMode.MatchKitSelector)]
        [InlineData("0", SeekerLoadoutMode.MatchKitSelector)]
        [InlineData("Survival_Gear_Normalized", SeekerLoadoutMode.SurvivalGearNormalized)]
        [InlineData("survivalgear", SeekerLoadoutMode.SurvivalGearNormalized)]
        [InlineData("survival", SeekerLoadoutMode.SurvivalGearNormalized)]
        [InlineData("gear", SeekerLoadoutMode.SurvivalGearNormalized)]
        [InlineData("1", SeekerLoadoutMode.SurvivalGearNormalized)]
        public void PropCatalog_TryParseLoadoutMode_ParsesAllModesAndAliases(string raw, SeekerLoadoutMode expected)
        {
            Assert.True(PropCatalog.TryParseLoadoutMode(raw, out SeekerLoadoutMode parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("-1")]
        [InlineData("2")]
        [InlineData("fists_only")]
        public void PropCatalog_TryParseLoadoutMode_RejectsInvalidInputs(string? raw)
        {
            Assert.False(PropCatalog.TryParseLoadoutMode(raw!, out _));
        }

        [Theory]
        [InlineData("classic", RulePreset.Classic)]
        [InlineData("default", RulePreset.Classic)]
        [InlineData("Party Chaos", RulePreset.PartyChaos)]
        [InlineData("party", RulePreset.PartyChaos)]
        [InlineData("chaos", RulePreset.PartyChaos)]
        [InlineData("hardcore", RulePreset.Hardcore)]
        [InlineData("HC", RulePreset.Hardcore)]
        [InlineData("Night-Hunt", RulePreset.NightHunt)]
        [InlineData("night", RulePreset.NightHunt)]
        [InlineData("Tiny_Terror", RulePreset.TinyTerror)]
        [InlineData("tiny", RulePreset.TinyTerror)]
        public void PropCatalog_TryParseRulePreset_ParsesAllNamedPresetsAndAliases(string raw, RulePreset expected)
        {
            Assert.True(PropCatalog.TryParseRulePreset(raw, out RulePreset parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("custom")]
        [InlineData("unknown")]
        public void PropCatalog_TryParseRulePreset_RejectsInvalidInputs(string? raw)
        {
            Assert.False(PropCatalog.TryParseRulePreset(raw!, out _));
        }

        [Theory]
        [InlineData("true", false, true)]
        [InlineData("ON", false, true)]
        [InlineData("yes", false, true)]
        [InlineData("1", false, true)]
        [InlineData("false", true, false)]
        [InlineData("OFF", true, false)]
        [InlineData("no", true, false)]
        [InlineData("0", true, false)]
        [InlineData("toggle", false, true)]
        [InlineData("TOGGLE", true, false)]
        [InlineData("", false, true)]
        [InlineData("", true, false)]
        [InlineData(null, false, true)]
        [InlineData(null, true, false)]
        public void PropCatalog_TryParseBoolValue_HandlesLiteralsAndToggle(string? raw, bool current, bool expected)
        {
            Assert.True(PropCatalog.TryParseBoolValue(raw!, current, out bool parsed));
            Assert.Equal(expected, parsed);
        }

        [Theory]
        [InlineData("maybe", false)]
        [InlineData("maybe", true)]
        [InlineData("2", false)]
        [InlineData("enable", true)]
        public void PropCatalog_TryParseBoolValue_RejectsUnknownTokensWithoutMutatingDefault(string raw, bool current)
        {
            Assert.False(PropCatalog.TryParseBoolValue(raw, current, out bool parsed));
            Assert.Equal(current, parsed);
        }

        // -----------------------------------------------------------------
        // Mode & Preset Descriptions + Updated Preset Fields
        // -----------------------------------------------------------------

        [Fact]
        public void PropCatalog_GetModeDescription_ReturnsNonEmptyDistinctDescriptionsForAllModes()
        {
            MatchMode[] allModes = (MatchMode[])Enum.GetValues(typeof(MatchMode));
            var seenCompetitive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (MatchMode mode in allModes)
            {
                string desc = PropCatalog.GetModeDescription(mode);
                Assert.False(string.IsNullOrWhiteSpace(desc), $"Mode '{mode}' returned empty description.");
                if (mode.IsCompetitive())
                {
                    Assert.True(seenCompetitive.Add(desc.Trim()), $"Duplicate competitive mode description for '{mode}': '{desc}'.");
                }
            }
        }

        [Fact]
        public void PropCatalog_GetModeDescription_ReturnsNonEmptyDistinctDescriptionsForV130Modes()
        {
            string revengeDesc = PropCatalog.GetModeDescription(MatchMode.HunterRevenge);
            string stormDesc = PropCatalog.GetModeDescription(MatchMode.StormRoyale);
            string standardDesc = PropCatalog.GetModeDescription(MatchMode.Standard);

            Assert.False(string.IsNullOrWhiteSpace(revengeDesc));
            Assert.False(string.IsNullOrWhiteSpace(stormDesc));
            Assert.NotEqual(revengeDesc.Trim(), stormDesc.Trim(), StringComparer.OrdinalIgnoreCase);
            Assert.NotEqual(revengeDesc.Trim(), standardDesc.Trim(), StringComparer.OrdinalIgnoreCase);
            Assert.NotEqual(stormDesc.Trim(), standardDesc.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void PropCatalog_GetModeDescription_ReturnsNonEmptyDistinctDescriptionForWispHunt()
        {
            string wispDesc = PropCatalog.GetModeDescription(MatchMode.WispHunt);
            string standardDesc = PropCatalog.GetModeDescription(MatchMode.Standard);
            string stormDesc = PropCatalog.GetModeDescription(MatchMode.StormRoyale);

            Assert.False(string.IsNullOrWhiteSpace(wispDesc));
            Assert.NotEqual(wispDesc.Trim(), standardDesc.Trim(), StringComparer.OrdinalIgnoreCase);
            Assert.NotEqual(wispDesc.Trim(), stormDesc.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void PropCatalog_ComputeOdinStormRadius_InterpolatesLinearlyAndClampsEdgesSafely()
        {
            const float stormStartSeconds = 60f;
            const float initialRadius = 24f;
            const float minRadius = 6f;

            // Before storm start -> returns full initialRadius
            Assert.Equal(initialRadius, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, 120f), 3);
            Assert.Equal(initialRadius, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, stormStartSeconds), 3);

            // Midpoint and quarter points -> linear interpolation between initialRadius and minRadius
            Assert.Equal(15f, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, 30f), 3);
            Assert.Equal(19.5f, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, 45f), 3);
            Assert.Equal(10.5f, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, 15f), 3);

            // At 0s -> returns minRadius
            Assert.Equal(minRadius, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, 0f), 3);

            // Clamps edge inputs safely
            Assert.Equal(minRadius, PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, stormStartSeconds, -15f), 3);

            float zeroStart = PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, 0f, 10f);
            Assert.False(float.IsNaN(zeroStart) || float.IsInfinity(zeroStart));
            Assert.InRange(zeroStart, minRadius, initialRadius);

            float negativeStart = PropCatalog.ComputeOdinStormRadius(initialRadius, minRadius, -5f, 10f);
            Assert.False(float.IsNaN(negativeStart) || float.IsInfinity(negativeStart));
            Assert.InRange(negativeStart, minRadius, initialRadius);

            float invertedRadii = PropCatalog.ComputeOdinStormRadius(8f, 20f, stormStartSeconds, 30f);
            Assert.False(float.IsNaN(invertedRadii) || float.IsInfinity(invertedRadii));
            Assert.True(invertedRadii >= 0f);
        }

        [Fact]
        public void PropCatalog_GetPresetDescription_ReturnsNonEmptyDistinctDescriptionsForAllPresets()
        {
            RulePreset[] allPresets = (RulePreset[])Enum.GetValues(typeof(RulePreset));
            var seenNamed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (RulePreset preset in allPresets)
            {
                string desc = PropCatalog.GetPresetDescription(preset);
                Assert.False(string.IsNullOrWhiteSpace(desc), $"Preset '{preset}' returned empty description.");
                if (preset != RulePreset.Custom)
                {
                    Assert.True(seenNamed.Add(desc.Trim()), $"Duplicate rule preset description for '{preset}': '{desc}'.");
                }
            }
        }

        [Theory]
        [InlineData(RulePreset.Classic)]
        [InlineData(RulePreset.PartyChaos)]
        [InlineData(RulePreset.Hardcore)]
        [InlineData(RulePreset.NightHunt)]
        [InlineData(RulePreset.TinyTerror)]
        public void PropCatalog_RulePresets_ExposeBoundedPossessBoobyTrapAndSeekerEchoFields(RulePreset preset)
        {
            RulePresetValues values = PropCatalog.GetRulePresetValues(preset);

            // Verify new v1.2.0 preset fields are accessible and bounded
            _ = values.PossessPropMode;
            _ = values.BoobyTrapDecoys;
            Assert.False(float.IsNaN(values.SeekerEchoCooldownSeconds), $"Preset '{preset}' has NaN SeekerEchoCooldownSeconds.");
            Assert.False(float.IsInfinity(values.SeekerEchoCooldownSeconds), $"Preset '{preset}' has Infinity SeekerEchoCooldownSeconds.");
            Assert.InRange(values.SeekerEchoCooldownSeconds, 0f, 180f);

            if (preset == RulePreset.Hardcore)
            {
                Assert.False(values.BoobyTrapDecoys, "Hardcore preset disables decoys and must not enable BoobyTrapDecoys.");
            }
        }

        [Theory]
        [InlineData(RulePreset.Classic, false, false)]
        [InlineData(RulePreset.PartyChaos, true, false)]
        [InlineData(RulePreset.Hardcore, false, false)]
        [InlineData(RulePreset.NightHunt, false, false)]
        [InlineData(RulePreset.TinyTerror, true, false)]
        public void PropCatalog_RulePresets_ExposeExpectedAnkleBiterAndOdinStormRingDefaults(
            RulePreset preset,
            bool expectedAnkleBiter,
            bool expectedOdinStormRing)
        {
            RulePresetValues values = PropCatalog.GetRulePresetValues(preset);

            Assert.Equal(expectedAnkleBiter, values.AnkleBiterEnabled);
            Assert.Equal(expectedOdinStormRing, values.OdinStormRingEnabled);
        }

        [Theory]
        [InlineData(RulePreset.Classic, false, false, false)]
        [InlineData(RulePreset.PartyChaos, true, true, true)]
        [InlineData(RulePreset.Hardcore, false, false, false)]
        [InlineData(RulePreset.NightHunt, true, false, false)]
        [InlineData(RulePreset.TinyTerror, false, false, false)]
        public void PropCatalog_RulePresets_ExposeExpectedV140OdinRavensForsakenSurgesAndPortalsDefaults(
            RulePreset preset,
            bool expectedOdinRavens,
            bool expectedForsakenSurges,
            bool expectedArenaPortalsAndMead)
        {
            RulePresetValues values = PropCatalog.GetRulePresetValues(preset);

            Assert.Equal(expectedOdinRavens, values.OdinRavensEnabled);
            Assert.Equal(expectedForsakenSurges, values.ForsakenSurgesEnabled);
            Assert.Equal(expectedArenaPortalsAndMead, values.ArenaPortalsAndMeadEnabled);
        }

        // -----------------------------------------------------------------
        // PropCatalog RadiusHint Invariants (Stair Climb >= 0.30, Clamp <= 0.55)
        // -----------------------------------------------------------------

        [Fact]
        public void PropCatalog_AllDefaultProps_RadiusHintWithinStairClimbAndColliderClampBounds()
        {
            Assert.Equal(45, PropCatalog.DefaultProps.Count);

            foreach (PropSeedDefinition prop in PropCatalog.DefaultProps)
            {
                Assert.True(
                    prop.RadiusHint >= 0.30f,
                    $"Prop '{prop.PrefabName}' ({prop.Tier}) has RadiusHint={prop.RadiusHint:F2} < 0.30f (breaks stair climbing).");
                Assert.True(
                    prop.RadiusHint <= 0.55f,
                    $"Prop '{prop.PrefabName}' ({prop.Tier}) has RadiusHint={prop.RadiusHint:F2} > 0.55f (exceeds collider clamp).");
                Assert.True(
                    prop.HeightHint >= 0.45f && prop.HeightHint <= 2.50f,
                    $"Prop '{prop.PrefabName}' has out-of-range HeightHint={prop.HeightHint:F2}.");

                Assert.True(PropCatalog.ByPrefabName.TryGetValue(prop.PrefabName, out PropSeedDefinition indexed));
                Assert.Equal(prop.RadiusHint, indexed.RadiusHint, 4);
                Assert.Equal(prop.HeightHint, indexed.HeightHint, 4);
                Assert.Equal(prop.Tier, indexed.Tier);
                Assert.Equal(prop.DefaultMaxHp, indexed.DefaultMaxHp, 3);
            }
        }

        // -----------------------------------------------------------------
        // MatchSessionEngine: SurvivalScore + Tiny Daredevil Award
        // -----------------------------------------------------------------

        [Fact]
        public void MatchSessionEngine_SurvivalScoreAndTinyDaredevilAward_TracksByTierMultiplierAndSelectsWinner()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(5), MatchMode.Standard, new Random(2026));

            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            MatchParticipant seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            Assert.Equal(4, hiders.Count);

            MatchParticipant smallHider = hiders[0];
            MatchParticipant medHider = hiders[1];
            MatchParticipant largeHider = hiders[2];
            MatchParticipant eliminatedHider = hiders[3];

            // Accumulate SurvivalScore using canonical tier multipliers (Small 1.50, Medium 1.00, Large 1.25)
            engine.RecordSurvivalTick(smallHider.PlayerId, PropSizeTier.Small, 120f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Small));
            engine.RecordSurvivalTick(medHider.PlayerId, PropSizeTier.Medium, 60f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Medium));
            engine.RecordSurvivalTick(largeHider.PlayerId, PropSizeTier.Large, 80f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Large));

            // Seeker and invalid/non-positive ticks must be ignored
            engine.RecordSurvivalTick(seeker.PlayerId, PropSizeTier.Small, 100f, 1.50f);
            engine.RecordSurvivalTick(0L, PropSizeTier.Small, 50f, 1.50f);
            engine.RecordSurvivalTick(medHider.PlayerId, PropSizeTier.Small, -10f, 1.50f);
            engine.RecordSurvivalTick(medHider.PlayerId, PropSizeTier.Small, float.NaN, 1.50f);
            engine.RecordSurvivalTick(medHider.PlayerId, PropSizeTier.Small, 10f, 0f);

            // Eliminated Hider must not accumulate further survival score
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: eliminatedHider.PeerUid,
                isServerLocal: eliminatedHider.PeerUid == 0L,
                victimPlayerId: eliminatedHider.PlayerId,
                victimName: eliminatedHider.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true));
            engine.RecordSurvivalTick(eliminatedHider.PlayerId, PropSizeTier.Small, 200f, 1.50f);

            Assert.Equal(180f, smallHider.SurvivalScore, 3);
            Assert.Equal(60f, medHider.SurvivalScore, 3);
            Assert.Equal(100f, largeHider.SurvivalScore, 3);
            Assert.Equal(0f, seeker.SurvivalScore, 3);
            Assert.Equal(0f, eliminatedHider.SurvivalScore, 3);

            List<string> awards = engine.BuildPartyAwards();
            string? tinyDaredevil = awards.FirstOrDefault(a =>
                a.Contains("Tiny Daredevil", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(tinyDaredevil);
            Assert.Contains(smallHider.PlayerName, tinyDaredevil!);
            Assert.DoesNotContain(medHider.PlayerName, tinyDaredevil!);
            Assert.DoesNotContain(largeHider.PlayerName, tinyDaredevil!);

            // Next round resets SurvivalScore and clears Tiny Daredevil
            engine.AssignRoles(MakePlayers(5), MatchMode.Standard, new Random(2027));
            Assert.All(engine.Participants, p => Assert.Equal(0f, p.SurvivalScore, 3));
            Assert.DoesNotContain(
                engine.BuildPartyAwards(),
                a => a.Contains("Tiny Daredevil", StringComparison.OrdinalIgnoreCase));
        }

        // -----------------------------------------------------------------
        // MatchSessionEngine: Lifetime Stats Keyed by PlayerId (No Name Collision)
        // -----------------------------------------------------------------

        [Fact]
        public void MatchSessionEngine_LifetimeStats_KeyedByPlayerIdWithoutDisplayNameCollision()
        {
            var engine = new MatchSessionEngine();

            static List<MatchParticipant> MakeTwinBjorns() => new List<MatchParticipant>
            {
                new MatchParticipant { PeerUid = 0L, PlayerId = 7001L, PlayerName = "Bjorn", Alive = true },
                new MatchParticipant { PeerUid = 3002L, PlayerId = 7002L, PlayerName = "Bjorn", Alive = true }
            };

            // Round 1: Seeker Bjorn eliminates Hider Bjorn and wins
            engine.AssignRoles(MakeTwinBjorns(), MatchMode.Standard, new Random(42));
            MatchParticipant r1Seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            MatchParticipant r1Hider = engine.Participants.Single(p => p.Role == PlayerRole.Hider);
            long winnerBjornId = r1Seeker.PlayerId;
            long loserBjornId = r1Hider.PlayerId;
            Assert.NotEqual(winnerBjornId, loserBjornId);

            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: r1Hider.PeerUid,
                isServerLocal: r1Hider.PeerUid == 0L,
                victimPlayerId: r1Hider.PlayerId,
                victimName: r1Hider.PlayerName,
                killerPlayerId: r1Seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true));
            engine.AwardRoundWins(WinningTeam.Seekers, MatchMode.Standard);

            Assert.Equal(1, r1Seeker.Wins);
            Assert.Equal(1, r1Seeker.Eliminations);
            Assert.Equal(0, r1Hider.Wins);
            Assert.Equal(0, r1Hider.Eliminations);

            // Round 2: Fresh participant inputs with 0 wins/elims — lifetime stats must restore strictly by PlayerId
            engine.AssignRoles(MakeTwinBjorns(), MatchMode.Standard, new Random(43));
            MatchParticipant r2WinnerBjorn = engine.Participants.Single(p => p.PlayerId == winnerBjornId);
            MatchParticipant r2LoserBjorn = engine.Participants.Single(p => p.PlayerId == loserBjornId);

            Assert.Equal(1, r2WinnerBjorn.Wins);
            Assert.Equal(1, r2WinnerBjorn.Eliminations);
            Assert.Equal(0, r2LoserBjorn.Wins);
            Assert.Equal(0, r2LoserBjorn.Eliminations);

            // In Round 2, 2-player rotation guarantees winnerBjornId is now Hider and loserBjornId is Seeker.
            // Award Hiders win so winnerBjornId reaches 2 wins while loserBjornId stays at 0 wins / 0 elims.
            Assert.Equal(PlayerRole.Hider, r2WinnerBjorn.Role);
            Assert.Equal(PlayerRole.Seeker, r2LoserBjorn.Role);
            engine.AwardRoundWins(WinningTeam.Hiders, MatchMode.Standard);

            // Round 3: Verify persisted stats remain strictly isolated per PlayerId
            engine.AssignRoles(MakeTwinBjorns(), MatchMode.Standard, new Random(44));
            MatchParticipant r3WinnerBjorn = engine.Participants.Single(p => p.PlayerId == winnerBjornId);
            MatchParticipant r3LoserBjorn = engine.Participants.Single(p => p.PlayerId == loserBjornId);

            Assert.Equal(2, r3WinnerBjorn.Wins);
            Assert.Equal(1, r3WinnerBjorn.Eliminations);
            Assert.Equal(0, r3LoserBjorn.Wins);
            Assert.Equal(0, r3LoserBjorn.Eliminations);

            // ResetSession clears lifetime stats for both PlayerIds
            engine.ResetSession();
            engine.AssignRoles(MakeTwinBjorns(), MatchMode.Standard, new Random(45));
            Assert.All(engine.Participants, p =>
            {
                Assert.Equal(0, p.Wins);
                Assert.Equal(0, p.Eliminations);
            });
        }

        // -----------------------------------------------------------------
        // MatchSessionEngine: TagSwap Cumulative DisguiseHoldSeconds
        // -----------------------------------------------------------------

        [Fact]
        public void MatchSessionEngine_TagSwap_TracksCumulativeDisguiseHoldSecondsAcrossSwapsAndResets()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(4), MatchMode.TagSwap, new Random(314));

            MatchParticipant initialSeeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            var initialHiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            MatchParticipant hiderA = initialHiders[0];
            MatchParticipant hiderB = initialHiders[1];

            // Initial Hiders accumulate DisguiseHoldSeconds; Seeker and invalid ticks are ignored
            engine.RecordTagSwapHoldTick(hiderA.PlayerId, 12.5f);
            engine.RecordTagSwapHoldTick(hiderB.PlayerId, 7.0f);
            engine.RecordTagSwapHoldTick(initialSeeker.PlayerId, 15.0f);
            engine.RecordTagSwapHoldTick(0L, 10.0f);
            engine.RecordTagSwapHoldTick(hiderA.PlayerId, -3.0f);
            engine.RecordTagSwapHoldTick(hiderA.PlayerId, float.NaN);
            engine.RecordTagSwapHoldTick(hiderA.PlayerId, float.PositiveInfinity);

            Assert.Equal(12.5f, hiderA.DisguiseHoldSeconds, 3);
            Assert.Equal(7.0f, hiderB.DisguiseHoldSeconds, 3);
            Assert.Equal(0f, initialSeeker.DisguiseHoldSeconds, 3);

            // TagSwap: initialSeeker tags hiderA -> hiderA becomes Seeker, initialSeeker becomes Hider
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: hiderA.PeerUid,
                isServerLocal: hiderA.PeerUid == 0L,
                victimPlayerId: hiderA.PlayerId,
                victimName: hiderA.PlayerName,
                killerPlayerId: initialSeeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true,
                mode: MatchMode.TagSwap));

            Assert.Equal(PlayerRole.Seeker, hiderA.Role);
            Assert.Equal(PlayerRole.Hider, initialSeeker.Role);

            // Post-swap ticks: initialSeeker (now Hider) and hiderB accumulate; hiderA (now Seeker) freezes at 12.5f
            engine.RecordTagSwapHoldTick(initialSeeker.PlayerId, 18.0f);
            engine.RecordTagSwapHoldTick(hiderB.PlayerId, 10.5f);
            engine.RecordTagSwapHoldTick(hiderA.PlayerId, 9.0f);

            Assert.Equal(12.5f, hiderA.DisguiseHoldSeconds, 3);
            Assert.Equal(17.5f, hiderB.DisguiseHoldSeconds, 3);
            Assert.Equal(18.0f, initialSeeker.DisguiseHoldSeconds, 3);

            // Next round resets DisguiseHoldSeconds to 0 for everyone
            engine.AssignRoles(MakePlayers(4), MatchMode.TagSwap, new Random(315));
            Assert.All(engine.Participants, p => Assert.Equal(0f, p.DisguiseHoldSeconds, 3));
        }

        // -----------------------------------------------------------------
        // MatchSessionEngine: Ankle-Biter Tackle (+10f SurvivalScore, Counter, Ankle Breaker Award)
        // -----------------------------------------------------------------

        [Fact]
        public void MatchSessionEngine_RecordAnkleBiterTackle_AwardsScoreCounterAndAnkleBreakerPartyAward()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(5), MatchMode.Standard, new Random(2028));

            var hiders = engine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList();
            MatchParticipant seeker = engine.Participants.Single(p => p.Role == PlayerRole.Seeker);
            Assert.Equal(4, hiders.Count);

            MatchParticipant topTackler = hiders[0];
            MatchParticipant secondTackler = hiders[1];
            MatchParticipant eliminatedHider = hiders[2];

            // Record valid ankle-biter tackles for alive Hiders
            engine.RecordAnkleBiterTackle(topTackler.PlayerId);
            engine.RecordAnkleBiterTackle(topTackler.PlayerId);
            engine.RecordAnkleBiterTackle(secondTackler.PlayerId);

            // Seeker and invalid/unknown IDs must be ignored
            engine.RecordAnkleBiterTackle(seeker.PlayerId);
            engine.RecordAnkleBiterTackle(0L);
            engine.RecordAnkleBiterTackle(999999L);

            // Eliminated Hider must not accumulate ankle-biter tackles or score
            Assert.True(engine.TryEliminateParticipant(
                senderPeerUid: eliminatedHider.PeerUid,
                isServerLocal: eliminatedHider.PeerUid == 0L,
                victimPlayerId: eliminatedHider.PlayerId,
                victimName: eliminatedHider.PlayerName,
                killerPlayerId: seeker.PlayerId,
                infectedMode: false,
                isActiveHunt: true));
            engine.RecordAnkleBiterTackle(eliminatedHider.PlayerId);

            Assert.Equal(2, topTackler.AnkleBiterTackles);
            Assert.Equal(20f, topTackler.SurvivalScore, 3);
            Assert.Equal(1, secondTackler.AnkleBiterTackles);
            Assert.Equal(10f, secondTackler.SurvivalScore, 3);
            Assert.Equal(0, seeker.AnkleBiterTackles);
            Assert.Equal(0f, seeker.SurvivalScore, 3);
            Assert.Equal(0, eliminatedHider.AnkleBiterTackles);
            Assert.Equal(0f, eliminatedHider.SurvivalScore, 3);

            List<string> awards = engine.BuildPartyAwards();
            string? ankleBreaker = awards.FirstOrDefault(a =>
                a.Contains("Ankle Breaker", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(ankleBreaker);
            Assert.Contains(topTackler.PlayerName, ankleBreaker!);
            Assert.DoesNotContain(secondTackler.PlayerName, ankleBreaker!);
            Assert.DoesNotContain(seeker.PlayerName, ankleBreaker!);

            // Next round resets AnkleBiterTackles and clears Ankle Breaker award
            engine.AssignRoles(MakePlayers(5), MatchMode.Standard, new Random(2029));
            Assert.All(engine.Participants, p =>
            {
                Assert.Equal(0, p.AnkleBiterTackles);
                Assert.Equal(0f, p.SurvivalScore, 3);
            });
            Assert.DoesNotContain(
                engine.BuildPartyAwards(),
                a => a.Contains("Ankle Breaker", StringComparison.OrdinalIgnoreCase));
        }

        // -----------------------------------------------------------------
        // MatchSessionEngine: v1.4.0 Disconnect/Reconnect, PreHide Abort,
        // Disguise Name Sanitization, and TagSwap Range Hardening
        // -----------------------------------------------------------------

        [Fact]
        public void MatchSessionEngine_MarkDisconnectedAndReconnect_RebindsPeerUidAndClearsFlag()
        {
            var engine = new MatchSessionEngine();
            engine.AssignRoles(MakePlayers(3), MatchMode.Standard, new Random(1401));

            MatchParticipant remote = engine.Participants.First(p => p.PeerUid != 0L);
            long originalPeerUid = remote.PeerUid;
            long reconnectedPeerUid = originalPeerUid + 50000L;
            int participantCount = engine.Participants.Count;

            Assert.False(remote.IsDisconnected);
            Assert.True(engine.MarkDisconnected(originalPeerUid));
            Assert.True(remote.IsDisconnected);
            Assert.False(remote.Alive);
            Assert.Equal(PlayerRole.Spectator, remote.Role);

            // Reconnecting with the same PlayerId and a new PeerUid re-binds PeerUid and clears IsDisconnected
            engine.AddLateSpectator(reconnectedPeerUid, remote.PlayerId, remote.PlayerName);

            Assert.Equal(participantCount, engine.Participants.Count);
            Assert.Equal(reconnectedPeerUid, remote.PeerUid);
            Assert.False(remote.IsDisconnected);
            Assert.Equal(PlayerRole.Spectator, remote.Role);
        }

        [Fact]
        public void MatchSessionEngine_ShouldAbortPreHideForDisconnects_DetectsEmptyTeamWithoutBots()
        {
            // Case 1: All Seekers disconnect during PreHide with 0 bots
            var seekerDropEngine = new MatchSessionEngine();
            seekerDropEngine.AssignRoles(MakePlayers(3), MatchMode.Standard, new Random(1402));
            Assert.False(seekerDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 0, 0));

            foreach (MatchParticipant seeker in seekerDropEngine.Participants.Where(p => p.Role == PlayerRole.Seeker).ToList())
            {
                seekerDropEngine.MarkDisconnected(seeker.PeerUid);
            }

            Assert.True(seekerDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 0, 0));
            Assert.False(seekerDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 1, 0));

            // Case 2: All Hiders disconnect during PreHide with 0 bots
            var hiderDropEngine = new MatchSessionEngine();
            hiderDropEngine.AssignRoles(MakePlayers(3), MatchMode.Standard, new Random(1403));
            Assert.False(hiderDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 0, 0));

            foreach (MatchParticipant hider in hiderDropEngine.Participants.Where(p => p.Role == PlayerRole.Hider).ToList())
            {
                hiderDropEngine.MarkDisconnected(hider.PeerUid);
            }

            Assert.True(hiderDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 0, 0));
            Assert.False(hiderDropEngine.ShouldAbortPreHideForDisconnects(PropHuntPhase.PreHide, MatchMode.Standard, 0, 1));
        }

        [Fact]
        public void MatchSessionEngine_SanitizeDisguiseName_ClampsLengthAndStripsMarkupAndNewlines()
        {
            Assert.Equal(string.Empty, MatchSessionEngine.SanitizeDisguiseName(null!));
            Assert.Equal(string.Empty, MatchSessionEngine.SanitizeDisguiseName(string.Empty));
            Assert.Equal("piece_chair", MatchSessionEngine.SanitizeDisguiseName("piece_chair"));

            string dirty = "<color=red>Oak\r\nTable</color>";
            string cleaned = MatchSessionEngine.SanitizeDisguiseName(dirty);
            Assert.DoesNotContain("<", cleaned);
            Assert.DoesNotContain(">", cleaned);
            Assert.DoesNotContain("\r", cleaned);
            Assert.DoesNotContain("\n", cleaned);

            string overlong = new string('A', 80);
            string clamped = MatchSessionEngine.SanitizeDisguiseName(overlong);
            Assert.Equal(48, clamped.Length);
        }

        [Theory]
        [InlineData(0f, true)]
        [InlineData(4.5f, true)]
        [InlineData(9.5f, true)]
        [InlineData(-1f, false)]
        [InlineData(12f, false)]
        [InlineData(float.NaN, false)]
        [InlineData(float.PositiveInfinity, false)]
        public void MatchSessionEngine_IsTagSwapRangeValid_AcceptsZeroToNinePointFiveAndRejectsOutOfRange(
            float distanceMeters,
            bool expectedValid)
        {
            Assert.Equal(expectedValid, MatchSessionEngine.IsTagSwapRangeValid(distanceMeters));
        }
    }
}
