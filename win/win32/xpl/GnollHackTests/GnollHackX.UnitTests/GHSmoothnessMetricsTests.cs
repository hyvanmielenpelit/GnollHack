using System;
using System.Collections.Generic;
using System.Diagnostics;
using GnollHackX.Performance;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* One synthetic frame timeline per hypothesis of the smoothness plan, each checked for the
       metric signature and attribution class it must produce. The pacing decisions come from
       the same divisor and modulo rule the render loop uses. */
    [Collection(GHFrameTimelineTests.StaticStateCollection)]
    public class GHSmoothnessMetricsTests
    {
        private static readonly long F = Stopwatch.Frequency;

        private static long Ms(double ms)
        {
            return (long)Math.Round(ms * F / 1000.0);
        }

        /* The render loop's decision for callback number counter (GHApp.CompositionTarget_Rendering) */
        private static GHPacingDecision Decide(long counter, int screenHz, int targetFps)
        {
            if (screenHz <= targetFps)
                return GHPacingDecision.Rendered;
            int divisor = Math.Max(1, screenHz / targetFps);
            if (divisor == 1 || counter % divisor == 0)
            {
                int mod = screenHz % targetFps;
                if (mod > 0)
                {
                    int num = screenHz / mod;
                    if ((counter / divisor) % num == 0)
                        return GHPacingDecision.SkippedModulo;
                }
                return GHPacingDecision.Rendered;
            }
            return GHPacingDecision.SkippedDivisor;
        }

        private sealed class Timeline
        {
            public readonly List<GHFrameRecord> Records = new List<GHFrameRecord>();
            public long MainCounter = 1000;
            public long NextVsync = 1000 * F;
            public long FrameId = 0;

            /* One display callback at the next vsync of a panel with the given period. A
               non-negative swapMs puts the paint inside the callback, which then ends that
               long after the flush, as a Windows GL buffer swap does. */
            public int Tick(long periodTicks, int assumedHz, int targetFps, GHPacingDecision pacing, bool paintOnUi,
                            double paintMs = 3.0, double flushMs = 1.0, double callbackLateMs = 0.2,
                            double swapMs = -1.0)
            {
                GHFrameRecord r = new GHFrameRecord();
                r.FrameId = ++FrameId;
                r.VsyncTicks = NextVsync;
                r.RefreshPeriodTicks = periodTicks;
                r.CallbackStartTicks = NextVsync + Ms(callbackLateMs);
                r.CallbackEndTicks = r.CallbackStartTicks + Ms(0.3);
                r.TargetFps = (short)targetFps;
                r.AssumedRefreshHz = (short)assumedHz;
                r.Pacing = pacing;
                if (pacing == GHPacingDecision.Rendered || pacing == GHPacingDecision.RenderedCatchUp)
                {
                    MainCounter++;
                    r.MainCounter = MainCounter;
                    r.GeneralCounter = MainCounter / 2;
                    r.Invalidate = GHInvalidateOutcome.Invalidated;
                    r.InvalidateTicks = r.CallbackStartTicks + Ms(0.1);
                    r.Paint = GHPaintOutcome.Painted;
                    r.PaintOnUiThread = paintOnUi;
                    r.PaintStartTicks = r.InvalidateTicks + Ms(0.2);
                    r.LockAttemptTicks = r.PaintStartTicks + Ms(0.1);
                    r.LockResultTicks = r.LockAttemptTicks + Ms(0.01);
                    r.LockAcquired = true;
                    r.DrawEndTicks = r.PaintStartTicks + Ms(paintMs);
                    r.FlushEndTicks = r.DrawEndTicks + Ms(flushMs);
                    r.PaintedMainCounter = MainCounter;
                    r.PaintedGeneralCounter = MainCounter / 2;
                    if (swapMs >= 0)
                        r.CallbackEndTicks = r.FlushEndTicks + Ms(swapMs);
                }
                Records.Add(r);
                NextVsync += periodTicks;
                return Records.Count - 1;
            }

            /* Callbacks for seconds of steady pacing on a panel at screenHz */
            public void Run(double seconds, int screenHz, int assumedHz, int targetFps, bool paintOnUi = true)
            {
                RunPeriod(seconds, F / screenHz, assumedHz, targetFps, paintOnUi);
            }

            /* The same on a panel with an exact period, e.g. 59.94 Hz */
            public void RunPeriod(double seconds, long period, int assumedHz, int targetFps, bool paintOnUi = true)
            {
                int count = (int)Math.Round(seconds * F / period);
                for (int i = 0; i < count; i++)
                {
                    long counter = FrameId + 1;
                    Tick(period, assumedHz, targetFps, Decide(counter, assumedHz, targetFps), paintOnUi);
                }
            }

            public GHSmoothnessSummary Analyze(out GHDisplayedFrame[] displayed, out int displayedCount,
                                               GHCompositorFrame[] compositor = null, int m = 0, bool excludeLongStalls = false)
            {
                GHFrameRecord[] arr = Records.ToArray();
                displayed = new GHDisplayedFrame[arr.Length];
                if (!excludeLongStalls)
                    return GHSmoothnessMetrics.Analyze(arr, arr.Length, compositor, m, displayed, out displayedCount);
                return GHSmoothnessMetrics.Analyze(arr, arr.Length, compositor, m, displayed, out displayedCount, true);
            }
        }

        /* Attribution covers hitches and judder alike */
        private static int TotalAttributed(GHSmoothnessSummary s)
        {
            int total = 0;
            for (int i = 0; i < GHSmoothnessMetrics.CauseCount; i++)
                total += s.CauseCount[i];
            return total;
        }

        private static GHHitchCause DominantCause(GHSmoothnessSummary s)
        {
            int best = 0;
            for (int i = 1; i < GHSmoothnessMetrics.CauseCount; i++)
            {
                if (s.CauseCount[i] > s.CauseCount[best])
                    best = i;
            }
            return (GHHitchCause)best;
        }

        [Fact]
        public void Baseline_60On60_IsSmooth()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(60.0, s.DisplayedFps, 0);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0, s.JudderCount);
            Assert.True(s.PacingErrorRmsMs < 0.01, "pacing error " + s.PacingErrorRmsMs);
            Assert.Equal(GHPresentSource.Estimated, s.PresentSource);
            Assert.False(s.AssumedRefreshMismatch);
        }

        [Fact]
        public void Baseline_60On120_HeldTwoRefreshesIsOnTime()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 120, 120, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(60.0, s.DisplayedFps, 0);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0, s.JudderCount);
            Assert.Equal(0, s.OnScreenPacing.JankPct, 6);
        }

        /* H1 induced on a 60 Hz device: map 40 FPS alternates one and two refreshes. The panel
           runs at 59.94 Hz, so the two-refresh hold (33.37 ms) is longer than T + R/2 would
           allow; it is the longest on-time hold and must not be a hitch. */
        [Fact]
        public void H1_40On60_AlternatesAndIsAttributedToPacing()
        {
            Timeline t = new Timeline();
            t.RunPeriod(3.0, Ms(1000.0 / 59.94), 60, 40);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(40.0, s.DisplayedFps, 0);
            /* Every gap is 16.7 or 33.4 ms against a 25 ms target: 8.3 ms off */
            Assert.Equal(1000.0 / 120.0, s.PacingErrorRmsMs, 1);
            Assert.True(s.JudderPct > 95, "judder " + s.JudderPct);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0.0, s.OnScreenPacing.JankPct, 6);
            Assert.Equal(GHHitchCause.PacingPolicy, DominantCause(s));
        }

        /* The same cadence with one rendered tick lost: a three-refresh hold is a hitch */
        [Fact]
        public void H1_40On60_ThreeRefreshHold_IsAHitch()
        {
            Timeline t = new Timeline();
            t.Run(3.0, 60, 60, 40);
            /* A rendered tick right after a modulo skip, well inside the run */
            int lost = -1;
            for (int i = 90; i < t.Records.Count && lost < 0; i++)
            {
                if (t.Records[i].Pacing == GHPacingDecision.Rendered && t.Records[i - 1].Pacing == GHPacingDecision.SkippedModulo)
                    lost = i;
            }
            GHFrameRecord r = t.Records[lost];
            GHFrameRecord blank = new GHFrameRecord();
            blank.FrameId = r.FrameId;
            blank.VsyncTicks = r.VsyncTicks;
            blank.RefreshPeriodTicks = r.RefreshPeriodTicks;
            blank.CallbackStartTicks = r.CallbackStartTicks;
            blank.CallbackEndTicks = r.CallbackEndTicks;
            blank.TargetFps = r.TargetFps;
            blank.AssumedRefreshHz = r.AssumedRefreshHz;
            blank.Pacing = GHPacingDecision.SkippedDivisor;
            t.Records[lost] = blank;

            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(1, s.HitchCount);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(Ms(50.0), d[j].GapTicks, (double)Ms(0.1));
            }
        }

        /* Cadences of panels this hardware lacks: each alternates holds within the pattern */
        [Theory]
        [InlineData(90, 60)]
        [InlineData(120, 80)]
        public void NonDivisorCadence_JuddersWithoutHitches(int screenHz, int targetFps)
        {
            Timeline t = new Timeline();
            t.Run(3.0, screenHz, screenHz, targetFps);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(targetFps, s.DisplayedFps, 0);
            Assert.Equal(0, s.HitchCount);
            Assert.True(s.JudderPct > 60, "judder " + s.JudderPct);
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.PacingPolicy]);
        }

        /* 60 on 165 Hz: the modulo skip holds a frame four refreshes, past the three that
           T = 2.75 R rounds up to, so the pattern itself produces hitches, all its own */
        [Fact]
        public void Cadence_60On165_PatternHitchesAreThePolicys()
        {
            Timeline t = new Timeline();
            t.Run(3.0, 165, 165, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount > 0);
            Assert.True(s.JudderPct > 60, "judder " + s.JudderPct);
            Assert.Equal(GHHitchCause.PacingPolicy, DominantCause(s));
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.PacingPolicy]);
        }

        /* An adaptive panel drops from 120 to 60 Hz. The measured period is a running
           median, as in the app, so it lags the change by several ticks, and the pacing
           logic's assumed rate follows the median. The hitches while both lag are the
           display mode's, not the UI thread's. */
        [Fact]
        public void H2_RefreshDropWithLaggingMedian_IsDisplayMode()
        {
            Timeline t = new Timeline();
            List<long> deltas = new List<long>();
            long lastVsync = 0;
            for (int i = 0; i < 360; i++)
            {
                long period = i < 240 ? F / 120 : F / 60;
                if (lastVsync != 0)
                    deltas.Add(t.NextVsync - lastVsync);
                lastVsync = t.NextVsync;
                long measured = MedianOfLast(deltas, 15);
                int assumed = measured > 0 ? (int)Math.Round((double)F / measured) : 120;
                long counter = t.FrameId + 1;
                int idx = t.Tick(period, assumed, 60, Decide(counter, assumed, 60), true);
                GHFrameRecord r = t.Records[idx];
                r.RefreshPeriodTicks = measured;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount > 0, "hitches " + s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLateGc]);
            Assert.Equal(GHHitchCause.DisplayMode, DominantCause(s));
        }

        private static long MedianOfLast(List<long> values, int window)
        {
            if (values.Count == 0)
                return 0;
            List<long> last = values.GetRange(Math.Max(0, values.Count - window), Math.Min(window, values.Count));
            last.Sort();
            return last[last.Count / 2];
        }

        /* H1 on the Windows PC at 144 Hz with map 60: four 13.9 ms frames, then 27.8 ms */
        [Fact]
        public void H1_60On144_PeriodicLongFrame()
        {
            Timeline t = new Timeline();
            t.Run(3.0, 144, 144, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(60.0, s.DisplayedFps, 0);
            /* One gap in five is a hitch: 27.8 ms > 20.8 + 3.5 = 24.3 ms */
            double hitchShare = (double)s.HitchCount / (n - 1);
            Assert.InRange(hitchShare, 0.17, 0.23);
            Assert.True(s.JudderPct > 95, "judder " + s.JudderPct);
            Assert.Equal(GHHitchCause.PacingPolicy, DominantCause(s));
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.PacingPolicy]);
        }

        /* H2: the panel drops from 120 Hz to 60 Hz while the pacing logic keeps dividing by 120 */
        [Fact]
        public void H2_RefreshDropWithStaleAssumption_IsDisplayMode()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 120, 120, 60);
            t.Run(2.0, 60, 120, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount > 50, "hitches " + s.HitchCount);
            Assert.Equal(GHHitchCause.DisplayMode, DominantCause(s));
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.DisplayMode]);

            /* After the drop the display shows 30 FPS */
            int afterDrop = 0;
            for (int j = 1; j < n; j++)
            {
                if (d[j].GapTicks > Ms(30))
                    afterDrop++;
            }
            Assert.True(afterDrop > 50, "33 ms gaps " + afterDrop);
        }

        /* H3: the GL thread paints every other invalidation; the rest are coalesced */
        [Fact]
        public void H3_CoalescedPaints_ArePaintNotRun()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 180; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false);
                if (i % 2 == 1)
                {
                    GHFrameRecord r = t.Records[idx];
                    r.Paint = GHPaintOutcome.Coalesced;
                    r.PaintStartTicks = 0;
                    r.DrawEndTicks = 0;
                    r.FlushEndTicks = 0;
                    r.PaintedMainCounter = 0;
                    t.Records[idx] = r;
                }
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(90, s.CoalescedCount);
            Assert.Equal(30.0, s.DisplayedFps, 0);
            Assert.True(s.HitchCount > 80);
            Assert.Equal(GHHitchCause.PaintNotRun, DominantCause(s));
        }

        private static void ShiftPaint(Timeline t, int idx, long delay)
        {
            GHFrameRecord r = t.Records[idx];
            r.PaintStartTicks += delay;
            r.LockAttemptTicks += delay;
            r.LockResultTicks += delay;
            r.DrawEndTicks += delay;
            r.FlushEndTicks += delay;
            t.Records[idx] = r;
        }

        /* H4: the paint starts long after its invalidation, as when a dispatcher hop misses the
           frame. Paints on one thread are sequential, so the next frame's paint waits for it. */
        [Fact]
        public void H4_LateDispatch_IsDispatchLate()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
                if (i % 10 == 5)
                {
                    ShiftPaint(t, idx, Ms(20));
                }
                else if (idx > 0 && t.Records[idx - 1].FlushEndTicks > t.Records[idx].PaintStartTicks)
                {
                    ShiftPaint(t, idx, t.Records[idx - 1].FlushEndTicks - t.Records[idx].PaintStartTicks + Ms(0.1));
                }
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount >= 10, "hitches " + s.HitchCount);
            Assert.Equal(GHHitchCause.DispatchLate, DominantCause(s));
        }

        /* H6: a collection stalls the UI thread across a vsync */
        [Fact]
        public void H6_MissedCallbackWithCollection_IsUiThreadLateGc()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int gc = 0;
            for (int i = 0; i < 120; i++)
            {
                bool stall = i % 30 == 15;
                if (stall)
                {
                    /* The callback for this vsync never ran; the next one is late */
                    t.NextVsync += period;
                    gc++;
                }
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, stall ? 12.0 : 0.2);
                GHFrameRecord r = t.Records[idx];
                r.GcCount0 = gc;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount >= 3, "hitches " + s.HitchCount);
            Assert.Equal(GHHitchCause.UiThreadLateGc, DominantCause(s));
        }

        /* With pause data, a collection explains a late callback only if it paused long
           enough to make it late: 1 ms does not, 15 ms does */
        [Theory]
        [InlineData(1.0, GHHitchCause.UiThreadLate)]
        [InlineData(15.0, GHHitchCause.UiThreadLateGc)]
        public void GcPause_DecidesWhetherALateCallbackIsGc(double pauseMs, GHHitchCause expected)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int gc = 0;
            long pause = Ms(100);
            List<int> lateTicks = new List<int>();
            for (int i = 0; i < 120; i++)
            {
                bool stall = i % 30 == 15;
                if (stall)
                {
                    t.NextVsync += period;
                    gc++;
                    pause += Ms(pauseMs);
                }
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, stall ? 12.0 : 0.2);
                GHFrameRecord r = t.Records[idx];
                r.GcCount0 = gc;
                r.GcPauseTicks = pause;
                t.Records[idx] = r;
                if (stall)
                    lateTicks.Add(idx);
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.GcPauseDataAvailable);
            Assert.Equal(4 * pauseMs, s.GcPauseMs, 1);
            int judged = 0;
            for (int j = 1; j < n; j++)
            {
                if (!lateTicks.Contains(d[j].RecordIndex))
                    continue;
                Assert.Equal(expected, d[j].Cause);
                judged++;
            }
            Assert.Equal(lateTicks.Count, judged);
        }

        /* The compositor calls the render loop on every other vblank for two seconds while
           the panel keeps its rate and the UI thread is idle: the hitches are the UI
           framework's cadence, from the first one on, not the display mode or the thread */
        [Fact]
        public void CallbacksAtHalfThePanelRate_AreFrameworkCadence()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            List<long> deltas = new List<long>();
            long lastVsync = 0;
            for (int i = 0; i < 360; i++)
            {
                bool throttled = i >= 120 && i < 180;
                long step = throttled ? 2 * period : period;
                if (lastVsync != 0)
                    deltas.Add(t.NextVsync - lastVsync);
                lastVsync = t.NextVsync;
                int idx = t.Tick(step, 60, 60, GHPacingDecision.Rendered, true);
                GHFrameRecord r = t.Records[idx];
                r.RefreshPeriodTicks = period;
                r.CallbackPeriodTicks = deltas.Count > 0 ? MedianOfLast(deltas, 15) : period;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount > 50, "hitches " + s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.DisplayMode]);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.FrameworkCadence]);
            Assert.Equal(60.0, s.MeasuredRefreshHz, 0);
        }

        /* A floating text arrives with a request batch long enough to delay the next callback:
           the requests are charged, and the event table ties the hitches to floating texts */
        [Fact]
        public void RequestBatchBeforeLateCallback_IsUiThreadRequests_AndCorrelatesWithItsEvent()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                bool text = i % 12 == 6;
                if (text)
                    t.NextVsync += period;
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, text ? 12.0 : 0.2);
                if (text)
                {
                    GHFrameRecord r = t.Records[idx];
                    r.ContentEvents = GHContentEvent.FloatingText;
                    r.RequestTicks = Ms(14);
                    t.Records[idx] = r;
                }
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(10, s.HitchCount);
            Assert.Equal(GHHitchCause.UiThreadRequests, DominantCause(s));
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.UiThreadRequests]);
            Assert.Equal(10, s.EventGapCount[0]);
            Assert.Equal(10, s.EventHitchCount[0]);
            Assert.Equal(0, s.QuietHitchCount);
            Assert.True(s.QuietGapCount > 90, "quiet gaps " + s.QuietGapCount);
        }

        /* Request work on an on-time tick does not explain a later tick that a collection
           made late: requests are charged only on the late tick itself */
        [Fact]
        public void RequestsOnAnEarlierTick_DoNotTakeTheBlameForAGcLateTick()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int gc = 0;
            List<int> lateTicks = new List<int>();
            for (int i = 0; i < 120; i++)
            {
                if (i % 20 == 9)
                {
                    /* Skipped, on time, with 9 ms of requests */
                    int skipped = t.Tick(period, 60, 60, GHPacingDecision.SkippedDivisor, true);
                    GHFrameRecord q = t.Records[skipped];
                    q.RequestTicks = Ms(9);
                    q.GcCount0 = gc;
                    t.Records[skipped] = q;
                    continue;
                }
                bool late = i % 20 == 10;
                if (late)
                {
                    t.NextVsync += period;
                    gc++;
                }
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, late ? 12.0 : 0.2);
                GHFrameRecord r = t.Records[idx];
                r.GcCount0 = gc;
                t.Records[idx] = r;
                if (late)
                    lateTicks.Add(idx);
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadRequests]);
            int checkedFrames = 0;
            for (int j = 1; j < n; j++)
            {
                if (!lateTicks.Contains(d[j].RecordIndex))
                    continue;
                Assert.True(d[j].IsHitch);
                Assert.Equal(GHHitchCause.UiThreadLateGc, d[j].Cause);
                checkedFrames++;
            }
            Assert.Equal(lateTicks.Count, checkedFrames);
        }

        /* A request batch with a collection on every late tick, as in
           RequestBatchBeforeLateCallback_IsUiThreadRequests_AndCorrelatesWithItsEvent. With
           pause data every record carries pause time, and each collection pauses for 1 ms. */
        private static Timeline RequestsWithCollectionTimeline(bool pauseData, List<int> lateTicks)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int gc = 0;
            long pause = pauseData ? Ms(100) : 0;
            for (int i = 0; i < 120; i++)
            {
                bool late = i % 12 == 6;
                if (late)
                {
                    t.NextVsync += period;
                    gc++;
                    if (pauseData)
                        pause += Ms(1);
                }
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, late ? 12.0 : 0.2);
                GHFrameRecord r = t.Records[idx];
                r.GcCount0 = gc;
                r.GcPauseTicks = pause;
                if (late)
                {
                    r.ContentEvents = GHContentEvent.FloatingText;
                    r.RequestTicks = Ms(14);
                    lateTicks.Add(idx);
                }
                t.Records[idx] = r;
            }
            return t;
        }

        /* Without pause data a collection's pause shows up as request time too: the
           collection is charged */
        [Fact]
        public void LateCallback_WithCollectionAndRequests_WithoutPauseData_IsGc()
        {
            List<int> lateTicks = new List<int>();
            Timeline t = RequestsWithCollectionTimeline(false, lateTicks);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.False(s.GcPauseDataAvailable);
            Assert.Equal(10, s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadRequests]);
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.UiThreadLateGc]);
            int checkedFrames = 0;
            for (int j = 1; j < n; j++)
            {
                if (!lateTicks.Contains(d[j].RecordIndex))
                    continue;
                Assert.Equal(GHHitchCause.UiThreadLateGc, d[j].Cause);
                checkedFrames++;
            }
            Assert.Equal(lateTicks.Count, checkedFrames);
        }

        /* With pause data a 1 ms collection does not explain the late callback: the
           requests are charged */
        [Fact]
        public void LateCallback_WithShortCollectionAndRequests_WithPauseData_IsRequests()
        {
            List<int> lateTicks = new List<int>();
            Timeline t = RequestsWithCollectionTimeline(true, lateTicks);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.GcPauseDataAvailable);
            Assert.Equal(10, s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLateGc]);
            Assert.Equal(TotalAttributed(s), s.CauseCount[(int)GHHitchCause.UiThreadRequests]);
            int checkedFrames = 0;
            for (int j = 1; j < n; j++)
            {
                if (!lateTicks.Contains(d[j].RecordIndex))
                    continue;
                Assert.Equal(GHHitchCause.UiThreadRequests, d[j].Cause);
                checkedFrames++;
            }
            Assert.Equal(lateTicks.Count, checkedFrames);
        }

        /* A long map-lock stall in a gap that also holds a modulo skip is the lock's: the
           skip explains a gap only as long as the pattern's own holds */
        [Fact]
        public void LongStallInAModuloGap_IsNotPacingPolicy()
        {
            Timeline t = new Timeline();
            t.Run(3.0, 60, 60, 40, false);
            int stalled = -1;
            for (int i = 90; i < t.Records.Count && stalled < 0; i++)
            {
                if (t.Records[i].Pacing == GHPacingDecision.Rendered && t.Records[i - 1].Pacing == GHPacingDecision.SkippedModulo)
                    stalled = i;
            }
            long stall = Ms(60);
            GHFrameRecord r = t.Records[stalled];
            r.LockResultTicks += stall;
            r.DrawEndTicks += stall;
            r.FlushEndTicks += stall;
            t.Records[stalled] = r;
            /* The GL thread is busy meanwhile, so the invalidations it misses are coalesced */
            for (int i = stalled + 1; i < t.Records.Count && t.Records[i].PaintStartTicks < r.FlushEndTicks; i++)
            {
                GHFrameRecord c = t.Records[i];
                if (c.Paint != GHPaintOutcome.Painted)
                    continue;
                c.Paint = GHPaintOutcome.Coalesced;
                c.PaintStartTicks = 0;
                c.LockAttemptTicks = 0;
                c.LockResultTicks = 0;
                c.DrawEndTicks = 0;
                c.FlushEndTicks = 0;
                c.PaintedMainCounter = 0;
                t.Records[i] = c;
            }
            GHDisplayedFrame[] d;
            int n;
            t.Analyze(out d, out n);

            GHDisplayedFrame hit = default(GHDisplayedFrame);
            for (int j = 0; j < n; j++)
            {
                if (d[j].RecordIndex == stalled)
                    hit = d[j];
            }
            Assert.True(hit.IsHitch);
            Assert.Equal(GHHitchCause.GameLock, hit.Cause);
        }

        /* Floating texts that arrive without slowing anything are not hitches */
        [Fact]
        public void HarmlessEvents_DoNotCorrelate()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
                if (i % 12 == 6)
                {
                    GHFrameRecord r = t.Records[idx];
                    r.ContentEvents = GHContentEvent.FloatingText;
                    r.RequestTicks = Ms(0.5);
                    t.Records[idx] = r;
                }
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.HitchCount);
            Assert.Equal(10, s.EventGapCount[0]);
            Assert.Equal(0, s.EventHitchCount[0]);
            Assert.Equal("FloatingText+Message", GHSmoothnessMetrics.ContentEventNames(GHContentEvent.FloatingText | GHContentEvent.Message));
        }

        /* A long map paint on the UI thread delays the next callback: the paint is charged, not the thread */
        [Fact]
        public void LongUiThreadPaint_IsPaintCpuNotUiThread()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                bool longPaint = i % 20 == 10;
                bool afterLong = i % 20 == 11;
                if (afterLong)
                    t.NextVsync += period;
                t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, longPaint ? 25.0 : 3.0, 1.0, afterLong ? 11.0 : 0.2);
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount >= 5, "hitches " + s.HitchCount);
            Assert.Equal(GHHitchCause.PaintCpu, DominantCause(s));
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
        }

        /* A long UI-thread paint that stays under the draw and flush budgets can still make
           the next callback late at a half-rate target: the paint is charged, not the thread */
        [Fact]
        public void LongUiThreadPaintAtHalfRate_DelaysTheCallback_IsPaintCpu()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            bool delayNext = false;
            for (int i = 0; i < 180; i++)
            {
                long counter = t.FrameId + 1;
                GHPacingDecision pacing = Decide(counter, 60, 30);
                bool longPaint = pacing == GHPacingDecision.Rendered && i % 30 == 11;
                /* 20 ms draw and 6 ms flush: under 3T/4 and T/2 at T = 33.3 ms, but past the
                   next (skipped) tick's vsync by 10 ms, which delays its callback */
                t.Tick(period, 60, 30, pacing, true, longPaint ? 20.0 : 3.0, longPaint ? 6.0 : 1.0,
                       delayNext ? 10.0 : 0.2);
                delayNext = longPaint;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
            int judged = 0;
            for (int j = 1; j < n; j++)
            {
                GHFrameRecord prev = t.Records[d[j - 1].RecordIndex];
                if (prev.DrawEndTicks - prev.PaintStartTicks < Ms(19))
                    continue;
                /* The frame after the long one: its gap holds the late callback */
                Assert.True(d[j].IsJudder || d[j].IsHitch);
                Assert.Equal(GHHitchCause.PaintCpu, d[j].Cause);
                judged++;
            }
            Assert.True(judged >= 5, "judged " + judged);
        }

        /* The first vsync of a 120 Hz grid strictly after ticks */
        private static long NextInlineSwapVsync(long ticks)
        {
            long period = F / 120;
            long origin = 1000 * F;
            return origin + ((ticks - origin) / period + 1) * period;
        }

        /* Windows GL at 120 Hz with a 60 fps target: the paint and an 18 ms SwapBuffers run
           inside the display callback, and the next callback comes at the first vsync after
           it returns */
        private static Timeline InlineSwapTimeline(int ticks)
        {
            Timeline t = new Timeline();
            long period = F / 120;
            for (int i = 0; i < ticks; i++)
            {
                int idx = t.Tick(period, 120, 60, GHPacingDecision.RenderedCatchUp, true, 1.5, 0.5, 0.2, 18.0);
                t.NextVsync = NextInlineSwapVsync(t.Records[idx].CallbackEndTicks);
            }
            return t;
        }

        /* Windows GL: the paint and SwapBuffers run inside the display callback, and the swap
           blocks on the GPU; the late callbacks that follow are the GPU's, not the framework's */
        [Fact]
        public void InlineSwapWait_IsGpuNotFrameworkCadence()
        {
            Timeline t = InlineSwapTimeline(150);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(Math.Abs(GHSmoothnessMetrics.SwapWaitTicks(t.Records[10]) - Ms(18.0)) <= 1);
            Assert.True(s.HitchCount >= 20, "hitches " + s.HitchCount);
            Assert.Equal(GHHitchCause.Gpu, DominantCause(s));
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.FrameworkCadence]);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
        }

        /* 120 Hz, 60 fps target: a painted tick, a skipped tick, a painted tick whose paint crosses the next vsync,
           then a missed callback, so the gap's closing callback is late. The crossing paint draws 1.0 ms and flushes
           0.4 ms; inCallbackSwapMs >= 0 keeps it inside its callback with that swap, otherwise it runs after its
           callback, where no swap is measured. Returns the records; the gap is from index 2 to index 3. */
        private static GHFrameRecord[] SwapGapRecords(double inCallbackSwapMs)
        {
            Timeline t = new Timeline();
            long period = F / 120;
            t.Tick(period, 120, 60, GHPacingDecision.Rendered, true, 1.0, 0.4, 0.2, 3.0);
            t.Tick(period, 120, 60, GHPacingDecision.SkippedDivisor, true);
            long crossedVsync = t.NextVsync + period;
            int crossing;
            if (inCallbackSwapMs >= 0)
            {
                crossing = t.Tick(period, 120, 60, GHPacingDecision.Rendered, true, 1.0, 0.4, 0.2, inCallbackSwapMs);
            }
            else
            {
                crossing = t.Tick(period, 120, 60, GHPacingDecision.Rendered, true, 1.0, 0.4, 0.2);
                GHFrameRecord r = t.Records[crossing];
                r.PaintStartTicks = crossedVsync - Ms(0.8);
                r.LockAttemptTicks = r.PaintStartTicks + Ms(0.1);
                r.LockResultTicks = r.LockAttemptTicks + Ms(0.01);
                r.DrawEndTicks = r.PaintStartTicks + Ms(1.0);
                r.FlushEndTicks = r.DrawEndTicks + Ms(0.4);
                t.Records[crossing] = r;
            }
            t.NextVsync += period;
            t.Tick(period, 120, 60, GHPacingDecision.Rendered, true, 1.0, 0.4, 0.2, 3.0);
            return t.Records.ToArray();
        }

        private static GHHitchCause AttributeSwapGap(GHFrameRecord[] records)
        {
            return GHSmoothnessMetrics.Attribute(records, records.Length, 2, 3, null, 0, new bool[records.Length],
                F / 60, F / 120, Ms(25.0), 0, true);
        }

        /* A paint crossing the missed vsync with an 8 ms swap inside its callback is the GPU's */
        [Fact]
        public void SwapGap_InCallbackSwap_IsGpu()
        {
            GHFrameRecord[] records = SwapGapRecords(8.0);
            Assert.True(Math.Abs(GHSmoothnessMetrics.SwapWaitTicks(records[2]) - Ms(8.0)) <= 1);
            Assert.Equal(GHHitchCause.Gpu, AttributeSwapGap(records));
        }

        /* A 1 ms draw cannot by itself make a frame miss a vsync: with no swap measured, the crossing paint is not
           charged to the CPU */
        [Fact]
        public void SwapGap_UnmeasuredSwap_ShortDrawIsNotPaintCpu()
        {
            GHFrameRecord[] records = SwapGapRecords(-1.0);
            Assert.Equal(0L, GHSmoothnessMetrics.SwapWaitTicks(records[2]));
            Assert.NotEqual(GHHitchCause.PaintCpu, AttributeSwapGap(records));
        }

        /* An inline-painted frame reaches the display no earlier than the vsync after its swap */
        [Fact]
        public void InlineSwapWait_EstimatedDisplayFollowsTheSwap()
        {
            Timeline t = InlineSwapTimeline(150);
            GHDisplayedFrame[] d;
            int n;
            t.Analyze(out d, out n);

            Assert.True(n >= 100, "displayed " + n);
            for (int j = 0; j < n; j++)
            {
                GHFrameRecord r = t.Records[d[j].RecordIndex];
                Assert.True(d[j].DisplayedAtTicks > r.CallbackEndTicks, "frame " + j);
            }
        }

        /* A measured present at the vsync after the swap is on time, not the compositor's */
        [Fact]
        public void InlineSwapWait_MeasuredPresentAfterSwap_IsNotCompositor()
        {
            Timeline t = InlineSwapTimeline(150);
            for (int i = 0; i < t.Records.Count; i++)
            {
                GHFrameRecord r = t.Records[i];
                if (r.Paint != GHPaintOutcome.Painted)
                    continue;
                r.PresentSource = GHPresentSource.Measured;
                r.DisplayedAtTicks = NextInlineSwapVsync(r.CallbackEndTicks);
                t.Records[i] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(n >= 100, "displayed " + n);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.Compositor]);
            for (int j = 0; j < n; j++)
                Assert.Equal(0L, d[j].DisplayDelayTicks);
        }

        /* A frame measured on screen later than the vsync it was ready for is the
           compositor's. It is shown off the grid, so no frame is dropped and the late
           display itself decides. */
        [Fact]
        public void MeasuredLateDisplay_IsCompositor()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
                GHFrameRecord r = t.Records[idx];
                long display = r.VsyncTicks + period;
                if (i % 12 == 6)
                    display += period * 3 / 4;
                r.DisplayedAtTicks = display;
                r.PresentSource = GHPresentSource.Measured;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(GHPresentSource.Measured, s.PresentSource);
            Assert.Equal(0, s.DroppedCount);
            Assert.True(s.HitchCount >= 9, "hitches " + s.HitchCount);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(GHHitchCause.Compositor, d[j].Cause);
            }
        }

        /* Two GL-thread paints ready before the same vsync: only the later one reaches the display */
        [Fact]
        public void TwoPaintsBeforeOneVsync_DropTheEarlier()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 60; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false);
                if (i % 10 == 5)
                {
                    /* This paint finishes after the next vsync, landing on the same vsync as the next frame */
                    GHFrameRecord r = t.Records[idx];
                    long delay = period;
                    r.DrawEndTicks += delay;
                    r.FlushEndTicks += delay;
                    t.Records[idx] = r;
                }
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(6, s.DroppedCount);
            Assert.Equal(54, n);
        }

        /* A menu in the middle of a run is a pause, not a hitch */
        [Fact]
        public void MenuPause_IsExcludedFromHitches()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            t.Run(1.0, 60, 60, 60);
            for (int i = 0; i < 60; i++)
                t.Tick(period, 60, 60, GHPacingDecision.AuxiliaryCanvas, true);
            t.Run(1.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.HitchCount);
            Assert.Equal(1, s.PausedGapCount);
            Assert.Equal(60.0, s.DisplayedFps, 0);
        }

        [Fact]
        public void Summary_CarriesTheMetricsVersion()
        {
            Timeline t = new Timeline();
            t.Run(1.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(4, GHSmoothnessMetrics.MetricsVersion);
            Assert.Equal(GHSmoothnessMetrics.MetricsVersion, s.MetricsVersion);
            Assert.Equal(GHSmoothnessMetrics.MetricsVersion,
                         GHSmoothnessMetrics.Analyze(new GHFrameRecord[0], 0, null, 0, new GHDisplayedFrame[0], out n).MetricsVersion);
        }

        /* 60 on 60: the render loop labels a tick a catch-up whenever jitter stretches its
           interval past the target period, which at this rate renders exactly as a regular
           tick. A long GL-thread draw is the paint's, not the pacing policy's. */
        [Fact]
        public void CatchUpLabelAt60On60_DoesNotAbsorbAPaintCpuHitch()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                bool longPaint = i == 60;
                int idx = t.Tick(period, 60, 60, GHPacingDecision.RenderedCatchUp, false, longPaint ? 20.0 : 3.0);
                /* Paints on the GL thread are sequential, so the next paint waits for the long one */
                if (!longPaint && idx > 0 && t.Records[idx - 1].FlushEndTicks > t.Records[idx].PaintStartTicks)
                    ShiftPaint(t, idx, t.Records[idx - 1].FlushEndTicks - t.Records[idx].PaintStartTicks + Ms(0.1));
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(1, s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.PacingPolicy]);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(GHHitchCause.PaintCpu, d[j].Cause);
            }
        }

        /* 30 on 60: a catch-up render on a tick the divisor pattern would skip is the policy's */
        [Fact]
        public void CatchUpAt30On60_IsStillPacingPolicy()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int catchUp = -1;
            for (int i = 0; i < 120; i++)
            {
                GHPacingDecision pacing = Decide(t.FrameId + 1, 60, 30);
                if (i >= 60 && catchUp < 0 && pacing == GHPacingDecision.SkippedDivisor)
                    pacing = GHPacingDecision.RenderedCatchUp;
                int idx = t.Tick(period, 60, 30, pacing, true);
                if (pacing == GHPacingDecision.RenderedCatchUp)
                    catchUp = idx;
            }
            GHDisplayedFrame[] d;
            int n;
            t.Analyze(out d, out n);

            int judged = 0;
            for (int j = 1; j < n; j++)
            {
                if (d[j].RecordIndex != catchUp)
                    continue;
                Assert.True(d[j].IsJudder || d[j].IsHitch);
                Assert.Equal(GHHitchCause.PacingPolicy, d[j].Cause);
                judged++;
            }
            Assert.Equal(1, judged);
        }

        private static GHCompositorFrame FrameMetricsFrame(long vsync, long syncStart, long completed, int droppedSinceLast)
        {
            GHCompositorFrame f = new GHCompositorFrame();
            f.Source = GHCompositorSource.AndroidFrameMetrics;
            f.IntendedVsyncTicks = vsync;
            f.VsyncTicks = vsync;
            f.SyncStartTicks = syncStart;
            f.CompletedTicks = completed;
            f.DroppedSinceLast = droppedSinceLast;
            return f;
        }

        /* A FrameMetrics report the listener missed is lost data, not a dropped frame: the
           skipped tick's gap stays unexplained, and the loss is counted */
        [Fact]
        public void DroppedReports_AreDataLossNotCompositor()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            int skipped = -1;
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, i == 60 ? GHPacingDecision.SkippedDivisor : GHPacingDecision.Rendered, true);
                if (i == 60)
                    skipped = idx;
            }
            long vsync = t.Records[skipped].VsyncTicks;
            GHCompositorFrame[] comp = new GHCompositorFrame[] { FrameMetricsFrame(vsync, vsync + Ms(2), vsync + Ms(6), 3) };
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp, comp.Length);

            Assert.Equal(3, s.CompositorReportsLost);
            Assert.Equal(1, s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.Compositor]);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(GHHitchCause.Unattributed, d[j].Cause);
            }
        }

        /* GL-thread paints flushed at a fixed phase of every refresh, with a FrameMetrics
           frame per vsync that syncs 2 ms and completes 6 ms after it, except for a 500 ms
           hole in the reports. Paints in the hole do not bind to the first frame after it. */
        [Theory]
        [InlineData(0.1)]
        [InlineData(0.5)]
        [InlineData(0.9)]
        public void GlThreadReady_DoesNotJumpAcrossReportHole(double flushPhase)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            const int ticks = 180, holeStart = 60, holeLength = 30;
            for (int i = 0; i < ticks; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false);
                GHFrameRecord r = t.Records[idx];
                r.FlushEndTicks = r.VsyncTicks + (long)(flushPhase * period);
                r.DrawEndTicks = r.FlushEndTicks - Ms(0.5);
                t.Records[idx] = r;
            }
            List<GHCompositorFrame> comp = new List<GHCompositorFrame>();
            long firstVsync = t.Records[0].VsyncTicks;
            for (int j = 0; j < ticks + 2; j++)
            {
                if (j >= holeStart && j < holeStart + holeLength)
                    continue;
                long vsync = firstVsync + j * period;
                comp.Add(FrameMetricsFrame(vsync, vsync + Ms(2), vsync + Ms(6), j == holeStart + holeLength ? holeLength : 0));
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp.ToArray(), comp.Count);

            Assert.Equal(holeLength, s.CompositorReportsLost);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0, s.DroppedCount);
            Assert.Equal(ticks, n);
            for (int j = 0; j < n; j++)
            {
                long flushEnd = t.Records[d[j].RecordIndex].FlushEndTicks;
                Assert.True(d[j].DisplayedAtTicks - flushEnd <= 2 * period, "frame " + j);
            }
        }

        /* A frame that starts syncing 1.5 refreshes after a GL-thread flush, with no report
           lost before it, carried that flush: its completion is the ready time */
        [Fact]
        public void GlThreadReady_LateFrameWithoutLoss_IsBound()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            const int late = 30;
            for (int i = 0; i < late + 5; i++)
            {
                int idx = t.Tick(period, 60, 60, i <= late ? GHPacingDecision.Rendered : GHPacingDecision.SkippedDivisor, false);
                if (i == late)
                {
                    GHFrameRecord r = t.Records[idx];
                    r.FlushEndTicks = r.VsyncTicks + (long)(0.7 * period);
                    r.DrawEndTicks = r.FlushEndTicks - Ms(0.5);
                    t.Records[idx] = r;
                }
            }
            List<GHCompositorFrame> comp = new List<GHCompositorFrame>();
            for (int j = 0; j <= late; j++)
            {
                long vsync = t.Records[j].VsyncTicks;
                comp.Add(FrameMetricsFrame(vsync, vsync + Ms(2), vsync + Ms(6), 0));
            }
            long flushEnd = t.Records[late].FlushEndTicks;
            long sync = flushEnd + period * 3 / 2;
            comp.Add(FrameMetricsFrame(t.Records[late + 1].VsyncTicks, sync, sync + Ms(4), 0));
            GHDisplayedFrame[] d;
            int n;
            t.Analyze(out d, out n, comp.ToArray(), comp.Count);

            Assert.Equal(late, d[n - 1].RecordIndex);
            /* The first vsync after the completion */
            Assert.Equal(t.Records[late + 3].VsyncTicks, d[n - 1].DisplayedAtTicks);
        }

        /* GL-thread paints at 60 Hz, each flushed 0.4 refreshes after its vsync */
        private static Timeline GlThreadFlushTimeline(int ticks)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < ticks; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false);
                GHFrameRecord r = t.Records[idx];
                r.FlushEndTicks = r.VsyncTicks + (long)(0.4 * period);
                r.DrawEndTicks = r.FlushEndTicks - Ms(0.5);
                t.Records[idx] = r;
            }
            return t;
        }

        /* Reports for the first half of the ticks only, each syncing 0.6 and completing 0.85
           refreshes after its vsync: half the GL-thread paints are carried by a report */
        [Fact]
        public void CompositorCoverage_CountsGlThreadPaintsWithReports()
        {
            Timeline t = GlThreadFlushTimeline(120);
            long period = F / 60;
            List<GHCompositorFrame> comp = new List<GHCompositorFrame>();
            for (int j = 0; j < 60; j++)
            {
                long vsync = t.Records[j].VsyncTicks;
                comp.Add(FrameMetricsFrame(vsync, vsync + (long)(0.6 * period), vsync + (long)(0.85 * period), 0));
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp.ToArray(), comp.Count);

            Assert.InRange(s.CompositorCoverage, 0.45, 0.55);
            Assert.Equal(0.6 * 1000.0 / 60, s.SyncOffsetP50Ms, 0.01);
        }

        /* An Android run whose listener received no reports covers nothing */
        [Fact]
        public void CompositorCoverage_GlThreadPaintsWithoutReports_IsZero()
        {
            Timeline t = GlThreadFlushTimeline(120);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0.0, s.CompositorCoverage);
            Assert.Equal(0.0, s.SyncOffsetP50Ms);
        }

        /* Paints on the UI thread are not a GL-thread report's to carry */
        [Fact]
        public void CompositorCoverage_UiThreadPaints_IsMinusOne()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(-1.0, s.CompositorCoverage);
        }

        /* GL-thread paints at 60 Hz, each callback 0.6 ms after its vsync and each flush 0.4
           refreshes after it, with a FrameMetrics report per vsync that syncs 0.6 and completes
           0.85 refreshes after it. Ticks from firstStale on carry a vsync one refresh older
           than their report's, as some Android runs hand the frame callback. Unless lateTick
           is -1, that tick's callback starts 20 ms after its vsync, its paint and report follow
           the callback, and the next vsync has neither a tick nor a report. */
        private static Timeline StaleVsyncTimeline(int ticks, int firstStale, int lateTick, out GHCompositorFrame[] comp)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            List<GHCompositorFrame> frames = new List<GHCompositorFrame>();
            for (int i = 0; i < ticks; i++)
            {
                bool late = i == lateTick;
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false, 3.0, 1.0, late ? 20.0 : 0.6);
                GHFrameRecord r = t.Records[idx];
                long vsync = r.VsyncTicks;
                if (late)
                {
                    long sync = r.FlushEndTicks + Ms(1.7);
                    frames.Add(FrameMetricsFrame(vsync, sync, sync + Ms(4), 0));
                    t.NextVsync += period;
                }
                else
                {
                    r.FlushEndTicks = vsync + (long)(0.4 * period);
                    r.DrawEndTicks = r.FlushEndTicks - Ms(0.5);
                    frames.Add(FrameMetricsFrame(vsync, vsync + (long)(0.6 * period), vsync + (long)(0.85 * period), 0));
                }
                if (i >= firstStale)
                    r.VsyncTicks = vsync - period;
                t.Records[idx] = r;
            }
            comp = frames.ToArray();
            return t;
        }

        /* Every tick's vsync one refresh stale: corrected, the run reads as one with current
           vsyncs, and the caller's records are left as they were */
        [Fact]
        public void StaleVsync_WholeWindow_IsCorrected()
        {
            GHCompositorFrame[] comp, currentComp;
            Timeline t = StaleVsyncTimeline(120, 0, -1, out comp);
            Timeline current = StaleVsyncTimeline(120, 120, -1, out currentComp);
            GHFrameRecord[] records = t.Records.ToArray();
            GHDisplayedFrame[] d = new GHDisplayedFrame[records.Length];
            GHDisplayedFrame[] cd;
            int n, cn;
            GHSmoothnessSummary s = GHSmoothnessMetrics.Analyze(records, records.Length, comp, comp.Length, d, out n);
            GHSmoothnessSummary cs = current.Analyze(out cd, out cn, currentComp, currentComp.Length);

            Assert.True(s.VsyncCorrectedShare >= 0.99, "share " + s.VsyncCorrectedShare);
            Assert.True(s.CallbackLatenessP99Ms < 2, "lateness " + s.CallbackLatenessP99Ms);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
            Assert.Equal(cs.HitchCount, s.HitchCount);
            Assert.Equal(cn, n);
            Assert.Equal(cs.LatencyP50Ms, s.LatencyP50Ms);
            for (int i = 0; i < records.Length; i++)
                Assert.Equal(t.Records[i].VsyncTicks, records[i].VsyncTicks);
        }

        /* The vsync goes stale halfway through: only the second half is corrected */
        [Fact]
        public void StaleVsync_SecondHalf_IsCorrectedThere()
        {
            GHCompositorFrame[] comp;
            Timeline t = StaleVsyncTimeline(120, 60, -1, out comp);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp, comp.Length);

            Assert.InRange(s.VsyncCorrectedShare, 0.45, 0.55);
            Assert.True(s.CallbackLatenessP99Ms < 2, "lateness " + s.CallbackLatenessP99Ms);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
        }

        [Fact]
        public void CurrentVsync_IsNotCorrected()
        {
            GHCompositorFrame[] comp;
            Timeline t = StaleVsyncTimeline(120, 120, -1, out comp);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp, comp.Length);

            Assert.Equal(0.0, s.VsyncCorrectedShare);
            Assert.True(s.CallbackLatenessP99Ms < 2, "lateness " + s.CallbackLatenessP99Ms);
            Assert.Equal(0, s.HitchCount);
        }

        /* A callback 20 ms after a vsync its report agrees with is late, not stale: the
           hitch it causes stays the UI thread's */
        [Fact]
        public void LateCallback_WithCurrentVsync_IsNotCorrected()
        {
            const int late = 60;
            GHCompositorFrame[] comp;
            Timeline t = StaleVsyncTimeline(120, 120, late, out comp);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp, comp.Length);

            Assert.Equal(0.0, s.VsyncCorrectedShare);
            int hitches = 0;
            for (int j = 1; j < n; j++)
            {
                if (!d[j].IsHitch)
                    continue;
                Assert.Equal(late, d[j].RecordIndex);
                Assert.Equal(GHHitchCause.UiThreadLate, d[j].Cause);
                hitches++;
            }
            Assert.Equal(1, hitches);
        }

        /* Without FrameMetrics reports there is nothing to correct against */
        [Fact]
        public void NoFrameMetrics_ShareIsNotApplicable()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(-1.0, s.VsyncCorrectedShare);
        }

        /* One second at 60 on 60, a 1.5 s stop in the display callbacks, and another second.
           The first tick after the stop can carry a lifecycle break. */
        private static Timeline StallTimeline(bool lifecycleBreak)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            t.Run(1.0, 60, 60, 60);
            t.NextVsync += Ms(1500);
            int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
            if (lifecycleBreak)
            {
                GHFrameRecord r = t.Records[idx];
                r.Flags |= GHFrameFlags.LifecycleBreak;
                t.Records[idx] = r;
            }
            t.Run(1.0, 60, 60, 60);
            return t;
        }

        [Fact]
        public void LongStall_InWindow_IsAHitch()
        {
            Timeline t = StallTimeline(false);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.False(s.LongStallsExcluded);
            Assert.Equal(1, s.LongStallCount);
            Assert.Equal(1500.0 + 1000.0 / 60, s.LongStallMs, 0);
            Assert.Equal(1, s.HitchCount);
            Assert.Equal(0, s.PausedGapCount);
            int stalls = 0;
            for (int j = 1; j < n; j++)
            {
                if (!d[j].IsLongStall)
                    continue;
                Assert.True(d[j].IsHitch);
                Assert.False(d[j].IsPausedGap);
                stalls++;
            }
            Assert.Equal(1, stalls);
        }

        [Fact]
        public void LongStall_Retrospective_IsPaused()
        {
            Timeline t = StallTimeline(false);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, null, 0, true);

            Assert.True(s.LongStallsExcluded);
            Assert.Equal(1, s.LongStallCount);
            Assert.Equal(1500.0 + 1000.0 / 60, s.LongStallMs, 0);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(1, s.PausedGapCount);
            Assert.Equal(60.0, s.DisplayedFps, 0);
            int stalls = 0;
            for (int j = 1; j < n; j++)
            {
                if (!d[j].IsLongStall)
                    continue;
                Assert.True(d[j].IsPausedGap);
                Assert.False(d[j].IsHitch);
                stalls++;
            }
            Assert.Equal(1, stalls);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LifecycleBreak_IsPausedInBothModes(bool excludeLongStalls)
        {
            Timeline t = StallTimeline(true);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, null, 0, excludeLongStalls);

            Assert.Equal(0, s.HitchCount);
            Assert.Equal(1, s.PausedGapCount);
            Assert.Equal(0, s.LongStallCount);
            for (int j = 0; j < n; j++)
                Assert.False(d[j].IsLongStall);
        }

        [Fact]
        public void ForcedGcCount_CountsTheFlaggedTicks()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            int[] flagged = { 10, 50, 90 };
            foreach (int idx in flagged)
            {
                GHFrameRecord r = t.Records[idx];
                r.Flags |= GHFrameFlags.ForcedCollection;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(3, s.ForcedGcCount);
        }

        [Fact]
        public void ForcedGcCount_NoFlaggedTicks_IsZero()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.ForcedGcCount);
        }

        /* The first tick's flag is a collection before the window, which GcCount leaves out too */
        [Fact]
        public void ForcedGcCount_FirstTickFlag_IsNotCounted()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            GHFrameRecord r = t.Records[0];
            r.Flags |= GHFrameFlags.ForcedCollection;
            t.Records[0] = r;
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.ForcedGcCount);
        }

        [Fact]
        public void OrphanAndRepresentedCounts_CountTheFlaggedTicks()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 30);
            int skipped = 0;
            for (int i = 0; i < t.Records.Count; i++)
            {
                GHFrameRecord r = t.Records[i];
                if (r.Pacing == GHPacingDecision.SkippedDivisor && skipped < 5)
                {
                    r.Flags |= GHFrameFlags.Represented;
                    skipped++;
                }
                if (i == 10 || i == 21 || i == 40)
                    r.Flags |= GHFrameFlags.OrphanPaint;
                t.Records[i] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(5, skipped);
            Assert.Equal(3, s.OrphanPaintCount);
            Assert.Equal(5, s.RepresentedCount);
        }

        [Fact]
        public void OrphanAndRepresentedCounts_NoFlaggedTicks_AreZero()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 30);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.OrphanPaintCount);
            Assert.Equal(0, s.RepresentedCount);
        }

        /* An Avalonia-like run on a 90 Hz panel with no vsync times. The callbacks follow a sleep
           timer, alternately on the refresh and 4 ms after it; each tick's paint starts 0.5 ms
           after the next refresh, at the render thread's swap-paced tick, and flushes 3.3 ms
           later. flagged marks the paints DeferredPaint; on every tick i with i % 4 == 1 the
           paint draws the next tick's main counter when ahead is true. */
        private static Timeline DeferredPaintTimeline(int ticks, bool flagged, bool ahead)
        {
            Timeline t = new Timeline();
            long period = F / 90;
            long start = 1000 * F;
            for (int i = 0; i < ticks; i++)
            {
                GHFrameRecord r = new GHFrameRecord();
                r.FrameId = ++t.FrameId;
                r.RefreshPeriodTicks = period;
                r.CallbackStartTicks = start + i * period + (i % 2 == 1 ? Ms(4.0) : 0);
                r.CallbackEndTicks = r.CallbackStartTicks + Ms(0.02);
                r.TargetFps = 90;
                r.AssumedRefreshHz = 90;
                r.Pacing = GHPacingDecision.Rendered;
                r.MainCounter = 1000 + i;
                r.GeneralCounter = r.MainCounter / 3;
                r.Invalidate = GHInvalidateOutcome.Invalidated;
                r.InvalidateTicks = r.CallbackStartTicks + Ms(0.01);
                r.Paint = GHPaintOutcome.Painted;
                r.PaintOnUiThread = false;
                r.PaintStartTicks = start + (i + 1) * period + Ms(0.5);
                r.LockAttemptTicks = r.PaintStartTicks + Ms(0.01);
                r.LockResultTicks = r.LockAttemptTicks;
                r.LockAcquired = true;
                r.DrawEndTicks = r.PaintStartTicks + Ms(2.8);
                r.FlushEndTicks = r.DrawEndTicks + Ms(0.5);
                r.PaintedMainCounter = ahead && i % 4 == 1 ? r.MainCounter + 1 : r.MainCounter;
                r.PaintedGeneralCounter = r.PaintedMainCounter / 3;
                if (flagged)
                    r.Flags |= GHFrameFlags.DeferredPaint;
                t.Records.Add(r);
            }
            return t;
        }

        /* The paint starts are even, so a deferred-paint run shows no hitch or judder and charges
           nothing to DispatchLate, although every paint starts about a refresh after its invalidation */
        [Fact]
        public void DeferredPaint_EvenPaintStarts_AreSmooth()
        {
            Timeline t = DeferredPaintTimeline(270, true, false);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(270, s.DisplayedCount);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0, s.JudderCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.DispatchLate]);
        }

        /* The same records without the flag keep the callback grid, on which the timer jitter
           alternates the estimated display times */
        [Fact]
        public void DeferredPaint_WithoutTheFlag_KeepsTheCallbackGrid()
        {
            Timeline t = DeferredPaintTimeline(270, false, false);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.JudderCount > 0);
            Assert.Equal(GHHitchCause.DispatchLate, DominantCause(s));
        }

        /* A deferred paint two refreshes after its invalidation is late dispatch */
        [Fact]
        public void DeferredPaint_TwoRefreshesLate_IsDispatchLate()
        {
            Timeline t = DeferredPaintTimeline(270, true, false);
            long period = F / 90;
            int late = 100;
            GHFrameRecord r = t.Records[late];
            long delay = period + Ms(3.0);
            r.PaintStartTicks += delay;
            r.LockAttemptTicks += delay;
            r.LockResultTicks += delay;
            r.DrawEndTicks += delay;
            r.FlushEndTicks += delay;
            t.Records[late] = r;
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.True(s.HitchCount >= 1);
            Assert.True(s.CauseHitchCount[(int)GHHitchCause.DispatchLate] >= 1);
        }

        /* Paints that drew a later tick's counter make the content steps uneven: judder charged
           to ContentAhead, with no hitch */
        [Fact]
        public void DeferredPaint_DrawingALaterTick_IsContentAhead()
        {
            Timeline t = DeferredPaintTimeline(270, true, true);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(0, s.HitchCount);
            Assert.True(s.JudderCount > 0);
            Assert.Equal(s.JudderCount, s.CauseCount[(int)GHHitchCause.ContentAhead]);
        }

        /* Adds collections to the cumulative counts of record idx and every later one */
        private static void AddCollections(Timeline t, int idx, int gen0, int gen1, int gen2)
        {
            for (int i = idx; i < t.Records.Count; i++)
            {
                GHFrameRecord r = t.Records[i];
                r.GcCount0 += gen0;
                r.GcCount1 += gen1;
                r.GcCount2 += gen2;
                t.Records[i] = r;
            }
        }

        /* CoreCLR: every collection moves gen0, a full one gen1 and gen2 as well */
        [Fact]
        public void GcCount_CoreClrPattern_CountsGen0()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            AddCollections(t, 10, 1, 0, 0);
            AddCollections(t, 40, 1, 0, 0);
            AddCollections(t, 70, 1, 1, 1);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(3, s.GcCount);
        }

        /* Mono: a full collection moves gen1 and gen2 but not gen0 */
        [Fact]
        public void GcCount_MonoPattern_CountsFullCollections()
        {
            Timeline t = new Timeline();
            t.Run(2.0, 60, 60, 60);
            AddCollections(t, 10, 1, 0, 0);
            AddCollections(t, 40, 1, 0, 0);
            AddCollections(t, 70, 1, 0, 0);
            AddCollections(t, 100, 0, 1, 1);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(4, s.GcCount);
        }

        /* Four missed callbacks at ticks 15, 45, 75 and 105, with a forced collection flagged
           flagOffset ticks after the first and the third. Returns the summary and checks every
           gap's mark against the callback intervals of the flagged ticks. */
        private static GHSmoothnessSummary StallsWithForcedCollections(int flagOffset, out int tagged, out int untagged,
                                                                        out double taggedMs)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 120; i++)
            {
                bool stall = i % 30 == 15;
                if (stall)
                    t.NextVsync += period;
                t.Tick(period, 60, 60, GHPacingDecision.Rendered, true, 3.0, 1.0, stall ? 12.0 : 0.2);
            }
            foreach (int idx in new int[] { 15 + flagOffset, 75 + flagOffset })
            {
                GHFrameRecord r = t.Records[idx];
                r.Flags |= GHFrameFlags.ForcedCollection;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            tagged = 0;
            untagged = 0;
            taggedMs = 0;
            for (int j = 1; j < n; j++)
            {
                bool overlaps = false;
                for (int i = 1; i < t.Records.Count; i++)
                {
                    if ((t.Records[i].Flags & GHFrameFlags.ForcedCollection) == 0)
                        continue;
                    overlaps |= t.Records[i - 1].CallbackStartTicks < d[j].DisplayedAtTicks
                        && t.Records[i].CallbackStartTicks > d[j - 1].DisplayedAtTicks;
                }
                Assert.Equal(overlaps && !d[j].IsPausedGap, d[j].OverlapsForcedGc);
                if (!d[j].IsHitch)
                    continue;
                if (d[j].OverlapsForcedGc)
                {
                    tagged++;
                    taggedMs += (d[j].GapTicks - d[j].TargetPeriodTicks) * 1000.0 / F;
                }
                else
                {
                    untagged++;
                }
            }
            return s;
        }

        /* The collections ran just before the late callbacks: only those two hitches are
           marked, and the summary counts exactly them */
        [Fact]
        public void OverlapsForcedGc_FlagInTheGap_MarksThoseHitches()
        {
            int tagged, untagged;
            double taggedMs;
            GHSmoothnessSummary s = StallsWithForcedCollections(0, out tagged, out untagged, out taggedMs);

            Assert.Equal(2, tagged);
            Assert.Equal(2, untagged);
            Assert.Equal(2, s.ForcedGcHitchCount);
            Assert.Equal(taggedMs, s.ForcedGcHitchMs, 6);
        }

        /* The collections ran after the late callbacks, so the flag lands on the tick after
           the frame that ended each hitch: the interval still overlaps that hitch's gap */
        [Fact]
        public void OverlapsForcedGc_FlagOnTheNextTick_StillMarksTheHitch()
        {
            int tagged, untagged;
            double taggedMs;
            GHSmoothnessSummary s = StallsWithForcedCollections(1, out tagged, out untagged, out taggedMs);

            Assert.Equal(2, tagged);
            Assert.Equal(2, untagged);
            Assert.Equal(2, s.ForcedGcHitchCount);
            Assert.Equal(taggedMs, s.ForcedGcHitchMs, 6);
        }

        /* A forced collection as the map returns from a menu falls in the paused gap: it
           counts as a forced collection but marks no hitch */
        [Fact]
        public void OverlapsForcedGc_InPausedGap_MarksNothing()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            t.Run(1.0, 60, 60, 60);
            for (int i = 0; i < 60; i++)
                t.Tick(period, 60, 60, GHPacingDecision.AuxiliaryCanvas, true);
            int first = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
            GHFrameRecord r = t.Records[first];
            r.Flags |= GHFrameFlags.ForcedCollection;
            t.Records[first] = r;
            t.Run(1.0, 60, 60, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(1, s.ForcedGcCount);
            Assert.Equal(1, s.PausedGapCount);
            Assert.Equal(0, s.ForcedGcHitchCount);
            Assert.Equal(0.0, s.ForcedGcHitchMs);
            for (int j = 0; j < n; j++)
                Assert.False(d[j].OverlapsForcedGc);
        }

        /* The GL thread stalls 1.5 s on the map lock while the display callbacks keep their
           rate: a hitch in both modes, never a long stall */
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GlThreadStall_WithRegularCallbacks_IsAHitch(bool excludeLongStalls)
        {
            Timeline t = new Timeline();
            t.Run(3.0, 60, 60, 60, false);
            int stalled = 60;
            long stall = Ms(1500);
            GHFrameRecord r = t.Records[stalled];
            r.LockResultTicks += stall;
            r.DrawEndTicks += stall;
            r.FlushEndTicks += stall;
            t.Records[stalled] = r;
            /* The GL thread is busy meanwhile, so the invalidations it misses are coalesced */
            for (int i = stalled + 1; i < t.Records.Count && t.Records[i].PaintStartTicks < r.FlushEndTicks; i++)
            {
                GHFrameRecord c = t.Records[i];
                c.Paint = GHPaintOutcome.Coalesced;
                c.PaintStartTicks = 0;
                c.LockAttemptTicks = 0;
                c.LockResultTicks = 0;
                c.DrawEndTicks = 0;
                c.FlushEndTicks = 0;
                c.PaintedMainCounter = 0;
                t.Records[i] = c;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, null, 0, excludeLongStalls);

            Assert.Equal(0, s.LongStallCount);
            Assert.Equal(0, s.PausedGapCount);
            Assert.Equal(1, s.HitchCount);
            for (int j = 1; j < n; j++)
            {
                if (!d[j].IsHitch)
                    continue;
                Assert.Equal(stalled, d[j].RecordIndex);
                Assert.Equal(GHHitchCause.GameLock, d[j].Cause);
            }
        }

        /* 60 on 75 Hz holds frames one and two refreshes; two is on time, not a repeat */
        [Fact]
        public void RepeatedRefreshes_60On75_AreNone()
        {
            Timeline t = new Timeline();
            t.Run(3.0, 75, 75, 60);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(60.0, s.DisplayedFps, 0);
            Assert.Equal(0, s.HitchCount);
            Assert.Equal(0.0, s.RepeatedRefreshesPerSec, 6);
        }

        /* Attribution covers hitches and judder; the hitch counts leave the judder out */
        [Fact]
        public void CauseHitchCount_CountsHitchesOnly()
        {
            Timeline judder = new Timeline();
            judder.RunPeriod(3.0, Ms(1000.0 / 59.94), 60, 40);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = judder.Analyze(out d, out n);

            Assert.True(s.CauseCount[(int)GHHitchCause.PacingPolicy] > 0);
            Assert.Equal(0, s.HitchCount);
            for (int i = 0; i < GHSmoothnessMetrics.CauseCount; i++)
                Assert.Equal(0, s.CauseHitchCount[i]);

            Timeline hitches = new Timeline();
            hitches.Run(3.0, 144, 144, 60);
            s = hitches.Analyze(out d, out n);
            int hitchTotal = 0;
            for (int i = 0; i < GHSmoothnessMetrics.CauseCount; i++)
                hitchTotal += s.CauseHitchCount[i];
            Assert.True(s.HitchCount > 0);
            Assert.Equal(s.HitchCount, hitchTotal);
            Assert.True(hitchTotal < TotalAttributed(s));
        }

        /* A menu shown at another rate does not decide the target of the map */
        [Fact]
        public void TargetFps_IgnoresPauseTicks()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            for (int i = 0; i < 60; i++)
                t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
            for (int i = 0; i < 120; i++)
                t.Tick(period, 60, 30, GHPacingDecision.AuxiliaryCanvas, true);
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n);

            Assert.Equal(60.0, s.TargetFps, 6);
        }

        /* Windows DWM: the vsync time is the latest vblank at the callback, so a callback at
           0.7 R after it is a phase, not lateness. With no missed vblank, a long GL-thread
           flush is the GPU's. The vblank is flagged on the records or, in an old recording,
           inferred from the DWM compositor frames. */
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LatestVblankPhase_IsNotUiThreadLate(bool flagged)
        {
            Timeline t = new Timeline();
            long period = F / 60;
            double phaseMs = 0.7 * 1000.0 / 60;
            List<GHCompositorFrame> dwm = new List<GHCompositorFrame>();
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, false, 3.0, i == 60 ? 12.0 : 1.0, phaseMs);
                GHFrameRecord r = t.Records[idx];
                if (flagged)
                {
                    r.Flags |= GHFrameFlags.VsyncIsLatestVblank;
                    t.Records[idx] = r;
                }
                GHCompositorFrame f = new GHCompositorFrame();
                f.Source = GHCompositorSource.WindowsDwm;
                f.IntendedVsyncTicks = r.VsyncTicks;
                f.VsyncTicks = r.VsyncTicks;
                f.RefreshPeriodTicks = period;
                dwm.Add(f);
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = flagged ? t.Analyze(out d, out n) : t.Analyze(out d, out n, dwm.ToArray(), dwm.Count);

            Assert.Equal(1, s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.UiThreadLate]);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(GHHitchCause.Gpu, d[j].Cause);
            }
        }

        /* A frame measured late on screen whose compositor GPU work overran a refresh is the
           GPU's, not the compositor's */
        [Fact]
        public void CompositorGpuOverrun_IsGpuBeforeCompositor()
        {
            Timeline t = new Timeline();
            long period = F / 60;
            List<GHCompositorFrame> comp = new List<GHCompositorFrame>();
            for (int i = 0; i < 120; i++)
            {
                int idx = t.Tick(period, 60, 60, GHPacingDecision.Rendered, true);
                GHFrameRecord r = t.Records[idx];
                long display = r.VsyncTicks + period;
                if (i % 12 == 6)
                {
                    display += period * 3 / 4;
                    GHCompositorFrame f = FrameMetricsFrame(r.VsyncTicks, 0, 0, 0);
                    f.GpuDurationTicks = period * 5 / 4;
                    comp.Add(f);
                }
                r.DisplayedAtTicks = display;
                r.PresentSource = GHPresentSource.Measured;
                t.Records[idx] = r;
            }
            GHDisplayedFrame[] d;
            int n;
            GHSmoothnessSummary s = t.Analyze(out d, out n, comp.ToArray(), comp.Count);

            Assert.True(s.HitchCount >= 9, "hitches " + s.HitchCount);
            Assert.Equal(0, s.CauseCount[(int)GHHitchCause.Compositor]);
            for (int j = 1; j < n; j++)
            {
                if (d[j].IsHitch)
                    Assert.Equal(GHHitchCause.Gpu, d[j].Cause);
            }
        }

        [Fact]
        public void CadenceMonitor_ReportsARateDrop()
        {
            GHCadenceMonitor.Reset();
            List<string> changes = new List<string>();
            GHCadenceMonitor.ChangeLog = delegate (string text) { changes.Add(text); };
            try
            {
                long t = 1000 * F;
                long counter = 1;
                long period60 = F / 60;
                /* 5 s at 60 FPS, then 5 s at 30 FPS */
                for (int i = 0; i < 300; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(4), 60, counter++);
                    t += period60;
                }
                for (int i = 0; i < 150; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(4), 60, counter++);
                    t += 2 * period60;
                }
                Assert.Single(changes);
                Assert.StartsWith("CADENCE 60->30", changes[0]);
                Assert.Equal(30.0, GHCadenceMonitor.DisplayedFps, 0);
            }
            finally
            {
                GHCadenceMonitor.ChangeLog = null;
                GHCadenceMonitor.Reset();
            }
        }

        /* Callbacks at half the panel's rate for two seconds: CALLBACKS reports the drop and
           the return, and REFRESH stays silent because the panel did not change */
        [Fact]
        public void CadenceMonitor_CallbackDropIsCallbacksNotRefresh()
        {
            GHCadenceMonitor.Reset();
            List<string> changes = new List<string>();
            GHCadenceMonitor.ChangeLog = delegate (string text) { changes.Add(text); };
            try
            {
                long t = 1000 * F;
                long counter = 1;
                long period = F / 144;
                for (int i = 0; i < 720; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period, period, t + Ms(2), 144, counter++);
                    t += period;
                }
                for (int i = 0; i < 144; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period, 2 * period, t + Ms(2), 144, counter++);
                    t += 2 * period;
                }
                for (int i = 0; i < 720; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period, period, t + Ms(2), 144, counter++);
                    t += period;
                }
                Assert.DoesNotContain(changes, c => c.StartsWith("REFRESH"));
                List<string> callbacks = changes.FindAll(c => c.StartsWith("CALLBACKS"));
                Assert.Equal(2, callbacks.Count);
                Assert.StartsWith("CALLBACKS 6.9->13.9 ms", callbacks[0]);
                Assert.StartsWith("CALLBACKS 13.9->6.9 ms", callbacks[1]);
            }
            finally
            {
                GHCadenceMonitor.ChangeLog = null;
                GHCadenceMonitor.Reset();
            }
        }

        /* A panel change the callbacks follow, as on a platform without a separate panel
           period: REFRESH reports it and CALLBACKS stays silent */
        [Fact]
        public void CadenceMonitor_PanelChangeIsRefreshNotCallbacks()
        {
            GHCadenceMonitor.Reset();
            List<string> changes = new List<string>();
            GHCadenceMonitor.ChangeLog = delegate (string text) { changes.Add(text); };
            try
            {
                long t = 1000 * F;
                long counter = 1;
                long p120 = F / 120, p60 = F / 60;
                for (int i = 0; i < 600; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, p120, p120, t + Ms(2), 60, counter++);
                    t += p120;
                }
                for (int i = 0; i < 300; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, p60, p60, t + Ms(2), 60, counter++);
                    t += p60;
                }
                Assert.Single(changes, c => c.StartsWith("REFRESH 8.3->16.7"));
                Assert.DoesNotContain(changes, c => c.StartsWith("CALLBACKS"));
            }
            finally
            {
                GHCadenceMonitor.ChangeLog = null;
                GHCadenceMonitor.Reset();
            }
        }

        /* Three paints land on one vsync, then two refreshes later one paint, then one
           refresh later three again. Only the last paint of a vsync is shown, as in Analyze:
           the two-refresh gap advances one step (+R) and the one-refresh gap three (-2R), an
           RMS of R * sqrt(2.5), 26 ms. Judging each vsync by its first paint would give
           R / sqrt(2), 12 ms. A 250 ms bucket holds an uneven count of the two gaps, so the
           reading lands near, not on, 26 ms. */
        [Fact]
        public void CadenceMonitor_SeveralPaintsOnOneVsync_JudgesTheLastOne()
        {
            GHCadenceMonitor.Reset();
            try
            {
                long t = 1000 * F;
                long counter = 1;
                long period60 = F / 60;
                for (int i = 0; i < 40; i++)
                {
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(2), 60, counter++);
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(3), 60, counter++);
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(4), 60, counter++);
                    t += 2 * period60;
                    GHCadenceMonitor.OnPaintCompleted(t, period60, period60, t + Ms(2), 60, counter++);
                    t += period60;
                }
                Assert.InRange(GHCadenceMonitor.PacingErrorRmsMs, 24.0, 29.0);
            }
            finally
            {
                GHCadenceMonitor.Reset();
            }
        }
    }
}
