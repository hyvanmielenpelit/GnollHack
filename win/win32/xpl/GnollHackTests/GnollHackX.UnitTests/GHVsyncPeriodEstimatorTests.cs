using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHVsyncPeriodEstimator: the minimum count, skipped vsyncs, a mixed and a uniformly halved cadence,
       repeated frame times and a long gap, switches between 60 and 120 Hz with no value in between, 90 Hz, a
       panel faster than nominal that GHMapFps.SnapRefreshRate brings back, and Reset. */
    public class GHVsyncPeriodEstimatorTests
    {
        private const long P60 = 16666667;
        private const long P120 = 8333333;
        private const long P90 = 11111111;

        private long _time = 1000000000L;

        private GHVsyncPeriodEstimator Start()
        {
            GHVsyncPeriodEstimator estimator = new GHVsyncPeriodEstimator();
            estimator.AddFrame(_time);
            return estimator;
        }

        /* Adds count frames deltaNanos apart and returns every value published meanwhile */
        private List<float> Feed(GHVsyncPeriodEstimator estimator, long deltaNanos, int count)
        {
            List<float> published = new List<float>();
            int i;
            for (i = 0; i < count; i++)
            {
                _time += deltaNanos;
                if (estimator.AddFrame(_time))
                    published.Add(estimator.Published);
            }
            return published;
        }

        [Fact]
        public void FewerThanMinimumCount_PublishesNothing_ThenPublishesAtIt()
        {
            GHVsyncPeriodEstimator estimator = Start();

            Assert.Empty(Feed(estimator, P120, GHVsyncPeriodEstimator.MinimumCount - 1));
            Assert.Equal(0.0f, estimator.Published);

            Feed(estimator, P120, 1);
            Assert.InRange(estimator.Published, 119.9f, 120.1f);
        }

        [Theory]
        [InlineData(5)]
        [InlineData(7)]
        public void MixedCadence_PublishesPanelRate(int doubledPerTen)
        {
            GHVsyncPeriodEstimator estimator = Start();
            int i;
            for (i = 0; i < 2 * GHVsyncPeriodEstimator.WindowSize; i++)
                Feed(estimator, i % 10 < doubledPerTen ? 2 * P120 : P120, 1);

            Assert.InRange(estimator.Published, 119.9f, 120.1f);
        }

        [Fact]
        public void EveryOtherVsync_PublishesCallbackRate()
        {
            GHVsyncPeriodEstimator estimator = Start();

            Feed(estimator, 2 * P120, GHVsyncPeriodEstimator.WindowSize);

            Assert.InRange(estimator.Published, 59.9f, 60.1f);
        }

        [Fact]
        public void SkippedVsyncsRepeatsAndLongGap_PublishPanelRate()
        {
            GHVsyncPeriodEstimator estimator = Start();
            int i;
            for (i = 0; i < GHVsyncPeriodEstimator.WindowSize; i++)
            {
                Feed(estimator, i == 20 ? 54 * P120 : (i % 3 == 2 ? 2 * P120 : P120), 1);
                if (i % 5 == 4)
                    Assert.False(estimator.AddFrame(_time));
            }

            Assert.InRange(estimator.Published, 119.9f, 120.1f);
        }

        [Fact]
        public void PanelSwitch60To120_PublishesOnTheEighthDelta_WithNothingInBetween()
        {
            GHVsyncPeriodEstimator estimator = Start();
            Feed(estimator, P60, GHVsyncPeriodEstimator.WindowSize);

            Assert.Empty(Feed(estimator, P120, 7));
            List<float> published = Feed(estimator, P120, 1);

            Assert.Single(published);
            Assert.InRange(published[0], 119.9f, 120.1f);
        }

        [Fact]
        public void PanelSwitch120To60_PublishesOnTheTwentyFifthDelta_WithNothingInBetween()
        {
            GHVsyncPeriodEstimator estimator = Start();
            Feed(estimator, P120, GHVsyncPeriodEstimator.WindowSize);

            Assert.Empty(Feed(estimator, P60, 24));
            List<float> published = Feed(estimator, P60, 1);

            Assert.Single(published);
            Assert.InRange(published[0], 59.9f, 60.1f);
        }

        [Fact]
        public void Steady90Hz_Publishes90()
        {
            GHVsyncPeriodEstimator estimator = Start();

            Feed(estimator, P90, GHVsyncPeriodEstimator.WindowSize);

            Assert.InRange(estimator.Published, 89.9f, 90.1f);
        }

        [Fact]
        public void FastPanelWithWobble_RoundsAboveNominal_AndSnapsBack()
        {
            GHVsyncPeriodEstimator estimator = Start();
            int i;
            for (i = 0; i < 2 * GHVsyncPeriodEstimator.WindowSize; i++)
                Feed(estimator, i % 2 == 0 ? 8290000L : 8310000L, 1);

            int rounded = (int)Math.Round(estimator.Published);
            Assert.Equal(121, rounded);
            Assert.Equal(120, GHMapFps.SnapRefreshRate(rounded));
        }

        [Fact]
        public void Reset_ClearsPublishedValueAndLastFrame()
        {
            GHVsyncPeriodEstimator estimator = Start();
            Feed(estimator, P120, GHVsyncPeriodEstimator.WindowSize);

            estimator.Reset();

            Assert.Equal(0.0f, estimator.Published);
            Assert.False(estimator.AddFrame(_time - P120));
            Assert.Empty(Feed(estimator, P120, GHVsyncPeriodEstimator.MinimumCount - 1));
        }
    }
}
