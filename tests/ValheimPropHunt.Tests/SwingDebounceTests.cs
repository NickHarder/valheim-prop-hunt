using ValheimPropHunt.Combat;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class SwingDebounceTests
    {
        [Fact]
        public void SingleWhiff_AppliesPenaltyOncePerSwingId()
        {
            var tracker = new SwingDebounceTracker();
            tracker.BeginSwing(1);
            tracker.RecordWrongPropHit(1);

            float firstResolve = tracker.ResolveSwingPenalty(1, 5f);
            float secondResolve = tracker.ResolveSwingPenalty(1, 5f);

            Assert.Equal(5f, firstResolve);
            Assert.Equal(0f, secondResolve);
        }

        [Fact]
        public void MultiPropCleave_DebouncesPenaltyToSingleFiveHp()
        {
            var tracker = new SwingDebounceTracker();
            tracker.BeginSwing(42);
            tracker.RecordWrongPropHit(42);
            tracker.RecordWrongPropHit(42);
            tracker.RecordWrongPropHit(42);
            tracker.RecordWrongPropHit(42);

            float penalty = tracker.ResolveSwingPenalty(42, 5f);

            Assert.Equal(5f, penalty);
        }

        [Fact]
        public void CleaveHittingPropThenRealHider_WaivesPenaltyToZero()
        {
            var tracker = new SwingDebounceTracker();
            tracker.BeginSwing(7);
            tracker.RecordWrongPropHit(7);
            tracker.RecordWrongPropHit(7);
            tracker.RecordValidHiderHit(7);

            float penalty = tracker.ResolveSwingPenalty(7, 5f);

            Assert.Equal(0f, penalty);
        }

        [Fact]
        public void CleaveHittingRealHiderThenProp_WaivesPenaltyToZero()
        {
            var tracker = new SwingDebounceTracker();
            tracker.BeginSwing(8);
            tracker.RecordValidHiderHit(8);
            tracker.RecordWrongPropHit(8);

            float penalty = tracker.ResolveSwingPenalty(8, 5f);

            Assert.Equal(0f, penalty);
        }

        [Fact]
        public void AirSwing_ZeroByDefault_AndPenalizedWhenEnabled()
        {
            var tracker = new SwingDebounceTracker();

            tracker.BeginSwing(10);
            float defaultPenalty = tracker.ResolveSwingPenalty(10, 5f, penalizeAirSwings: false);
            Assert.Equal(0f, defaultPenalty);

            tracker.BeginSwing(11);
            float enabledPenalty = tracker.ResolveSwingPenalty(11, 5f, penalizeAirSwings: true);
            float duplicateResolve = tracker.ResolveSwingPenalty(11, 5f, penalizeAirSwings: true);
            Assert.Equal(5f, enabledPenalty);
            Assert.Equal(0f, duplicateResolve);
        }

        [Fact]
        public void IndependentSwingIds_DoNotBleedIntoEachOther()
        {
            var tracker = new SwingDebounceTracker();

            tracker.BeginSwing(100);
            tracker.BeginSwing(101);
            tracker.BeginSwing(102);

            tracker.RecordValidHiderHit(100);
            tracker.RecordWrongPropHit(101);
            // 102 is an air swing

            Assert.Equal(0f, tracker.ResolveSwingPenalty(100, 5f));
            Assert.Equal(5f, tracker.ResolveSwingPenalty(101, 5f));
            Assert.Equal(0f, tracker.ResolveSwingPenalty(102, 5f));
        }

        [Fact]
        public void UnknownOrZeroPenalty_ReturnsZero()
        {
            var tracker = new SwingDebounceTracker();

            tracker.RecordWrongPropHit(999);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(999, 5f));

            tracker.BeginSwing(1);
            tracker.RecordWrongPropHit(1);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(1, -3f));
        }

        [Fact]
        public void BeginSwing_Exceeding256ActiveSwings_EvictsOldestSwings()
        {
            var tracker = new SwingDebounceTracker();

            for (int i = 1; i <= 300; i++)
            {
                tracker.BeginSwing(i);
                tracker.RecordWrongPropHit(i);
            }

            Assert.Equal(256, tracker.ActiveSwingCount);

            for (int evicted = 1; evicted <= 44; evicted++)
            {
                Assert.Equal(0f, tracker.ResolveSwingPenalty(evicted, 5f));
            }

            Assert.Equal(5f, tracker.ResolveSwingPenalty(45, 5f));
            Assert.Equal(5f, tracker.ResolveSwingPenalty(300, 5f));
        }

        [Fact]
        public void ResolveSwingPenalty_NegativeOrNaNPenalty_ReturnsZero()
        {
            var tracker = new SwingDebounceTracker();

            tracker.BeginSwing(1);
            tracker.RecordWrongPropHit(1);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(1, float.NaN));

            tracker.BeginSwing(2);
            tracker.RecordWrongPropHit(2);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(2, float.NegativeInfinity));

            tracker.BeginSwing(3);
            tracker.RecordWrongPropHit(3);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(3, float.PositiveInfinity));

            tracker.BeginSwing(4);
            tracker.RecordWrongPropHit(4);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(4, -0.001f));
        }

        [Fact]
        public void BeginSwing_DuplicateActiveId_ResetsPriorHits()
        {
            var tracker = new SwingDebounceTracker();

            tracker.BeginSwing(5);
            tracker.RecordWrongPropHit(5);
            tracker.BeginSwing(5);

            Assert.Equal(1, tracker.ActiveSwingCount);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(5, 5f));
        }

        [Fact]
        public void BeginSwing_ReusedIdAfterResolve_EvictsTrueOldestBeforeReusedId()
        {
            var tracker = new SwingDebounceTracker();

            tracker.BeginSwing(1);
            tracker.BeginSwing(2);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(1, 5f));

            // Re-begin ID 1 after ID 2; active order is now [2, 1]
            tracker.BeginSwing(1);
            tracker.RecordWrongPropHit(1);
            tracker.RecordWrongPropHit(2);

            for (int i = 3; i <= 256; i++)
            {
                tracker.BeginSwing(i);
            }

            Assert.Equal(256, tracker.ActiveSwingCount);

            // Adding 257 must evict 2 (oldest active), not 1 (reused newer)
            tracker.BeginSwing(257);

            Assert.Equal(256, tracker.ActiveSwingCount);
            Assert.Equal(0f, tracker.ResolveSwingPenalty(2, 5f));
            Assert.Equal(5f, tracker.ResolveSwingPenalty(1, 5f));
        }
    }
}
