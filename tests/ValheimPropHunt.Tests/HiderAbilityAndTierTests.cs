using System.Linq;
using ValheimPropHunt.Config;
using ValheimPropHunt.Core;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class HiderAbilityAndTierTests
    {
        [Fact]
        public void PropCatalog_DefaultTierMaxHp_Matches60_100_150()
        {
            Assert.Equal(60f, PropCatalog.GetDefaultTierMaxHp(PropSizeTier.Small), 3);
            Assert.Equal(100f, PropCatalog.GetDefaultTierMaxHp(PropSizeTier.Medium), 3);
            Assert.Equal(150f, PropCatalog.GetDefaultTierMaxHp(PropSizeTier.Large), 3);
        }

        [Fact]
        public void PropCatalog_DefaultProps_Retains45EntriesWithTierHpAndMinSmallRadius()
        {
            Assert.Equal(45, PropCatalog.DefaultProps.Count);

            var smallProps = PropCatalog.DefaultProps.Where(p => p.Tier == PropSizeTier.Small).ToList();
            var mediumProps = PropCatalog.DefaultProps.Where(p => p.Tier == PropSizeTier.Medium).ToList();
            var largeProps = PropCatalog.DefaultProps.Where(p => p.Tier == PropSizeTier.Large).ToList();

            Assert.Equal(15, smallProps.Count);
            Assert.Equal(15, mediumProps.Count);
            Assert.Equal(15, largeProps.Count);

            Assert.All(smallProps, p =>
            {
                Assert.Equal(60f, p.DefaultMaxHp, 3);
                Assert.True(
                    p.RadiusHint >= 0.30f,
                    $"Small prop '{p.PrefabName}' has RadiusHint {p.RadiusHint:0.00}, expected >= 0.30 for stair climbing.");
            });

            Assert.All(mediumProps, p => Assert.Equal(100f, p.DefaultMaxHp, 3));
            Assert.All(largeProps, p => Assert.Equal(150f, p.DefaultMaxHp, 3));
        }

        [Fact]
        public void PropCatalog_TierSpeedAndSurvivalMultipliers_MatchContract()
        {
            Assert.Equal(1.05f, PropCatalog.GetTierSpeedMultiplier(PropSizeTier.Small), 3);
            Assert.Equal(1.00f, PropCatalog.GetTierSpeedMultiplier(PropSizeTier.Medium), 3);
            Assert.Equal(0.96f, PropCatalog.GetTierSpeedMultiplier(PropSizeTier.Large), 3);

            Assert.Equal(1.50f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Small), 3);
            Assert.Equal(1.00f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Medium), 3);
            Assert.Equal(1.25f, PropCatalog.GetTierSurvivalPointsMultiplier(PropSizeTier.Large), 3);
        }

        [Fact]
        public void ComputeProportionalSwappedHp_PreHideAndZeroMaxHp_RestoresFullNextMaxHp()
        {
            Assert.Equal(150f, PropCatalog.ComputeProportionalSwappedHp(15f, 60f, 150f, isPreHide: true), 3);
            Assert.Equal(60f, PropCatalog.ComputeProportionalSwappedHp(5f, 150f, 60f, isPreHide: true), 3);
            Assert.Equal(100f, PropCatalog.ComputeProportionalSwappedHp(0f, 0f, 100f, isPreHide: false), 3);
            Assert.Equal(100f, PropCatalog.ComputeProportionalSwappedHp(0.25f, 0.5f, 100f, isPreHide: false), 3);
        }

        [Fact]
        public void ComputeProportionalSwappedHp_ActiveHunt_PreventsSwapHealFarmingAndClampsSafely()
        {
            // Small (30/60 = 50%) -> Large (150) => 75 HP (50%), not 150 HP
            float swappedUp = PropCatalog.ComputeProportionalSwappedHp(30f, 60f, 150f, isPreHide: false);
            Assert.Equal(75f, swappedUp, 3);

            // Round-trip back Large (75/150 = 50%) -> Small (60) => 30 HP (no HP gained)
            float swappedBack = PropCatalog.ComputeProportionalSwappedHp(swappedUp, 150f, 60f, isPreHide: false);
            Assert.Equal(30f, swappedBack, 3);

            // Very low HP (1/150) swapping to Small (60) clamps to >= 1 HP instead of killing the Hider
            float lowHpSwap = PropCatalog.ComputeProportionalSwappedHp(1f, 150f, 60f, isPreHide: false);
            Assert.Equal(1f, lowHpSwap, 3);

            // Zero or negative current HP during ActiveHunt still clamps safely to 1 HP
            Assert.Equal(1f, PropCatalog.ComputeProportionalSwappedHp(0f, 100f, 60f, isPreHide: false), 3);
            Assert.Equal(1f, PropCatalog.ComputeProportionalSwappedHp(-10f, 100f, 60f, isPreHide: false), 3);

            // Over-max current HP clamps to nextMaxHp
            Assert.Equal(60f, PropCatalog.ComputeProportionalSwappedHp(200f, 100f, 60f, isPreHide: false), 3);

            // NaN / Infinity safety
            Assert.Equal(1f, PropCatalog.ComputeProportionalSwappedHp(float.NaN, 100f, 60f, isPreHide: false), 3);
            Assert.Equal(1f, PropCatalog.ComputeProportionalSwappedHp(float.PositiveInfinity, 100f, 60f, isPreHide: false), 3);
        }

        [Fact]
        public void PropCatalog_VerifiedVfxPrefabs_ContainsRequiredPrefabs()
        {
            Assert.Equal(2, PropCatalog.VerifiedVfxPrefabs.Count);
            Assert.Contains("vfx_odin_despawn", PropCatalog.VerifiedVfxPrefabs);
            Assert.Contains("vfx_SawDust", PropCatalog.VerifiedVfxPrefabs);
        }

        [Fact]
        public void ClutchAbilityType_HasExpectedNumericValues()
        {
            Assert.Equal(1, (int)ClutchAbilityType.DecoyDrop);
            Assert.Equal(2, (int)ClutchAbilityType.SmokePuff);
        }
    }
}
