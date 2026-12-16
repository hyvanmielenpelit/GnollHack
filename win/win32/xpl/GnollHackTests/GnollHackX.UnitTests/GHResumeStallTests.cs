using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHResumeStall and GHResumeStallTracker: the proc file parsers, the heartbeat gap rule, the tag
       buckets and the breadcrumb texts. */
    public class GHResumeStallTests
    {
        private const string StatusText =
            "Name:\tnment.gnollhack\nVmHWM:\t 1163044 kB\nVmRSS:\t  711660 kB\nRssAnon:\t  155708 kB\nRssFile:\t  546488 kB\nRssShmem:\t    9464 kB\nVmSwap:\t 1065980 kB\n";

        private const string MeminfoText =
            "MemTotal:        5723472 kB\nMemFree:          151234 kB\nMemAvailable:    2011788 kB\nSwapTotal:       3145724 kB\nSwapFree:         635260 kB\n";

        private static GHResumeStallSample Sample(long runNs, long waitNs, long userTicks, long systemTicks, long majorFaults, long processMajorFaults,
            long rssKB, long rssFileKB, long swapKB)
        {
            GHResumeStallSample sample = new GHResumeStallSample();
            sample.RunNs = runNs;
            sample.WaitNs = waitNs;
            sample.UserTicks = userTicks;
            sample.SystemTicks = systemTicks;
            sample.MajorFaults = majorFaults;
            sample.ProcessMajorFaults = processMajorFaults;
            sample.RssKB = rssKB;
            sample.RssFileKB = rssFileKB;
            sample.SwapKB = swapKB;
            return sample;
        }

        [Fact]
        public void Schedstat_ParsesRunAndWait()
        {
            long run, wait;
            Assert.True(GHResumeStall.TryParseSchedstat("143852057387 9622852773 316133\n", out run, out wait));
            Assert.Equal(143852057387L, run);
            Assert.Equal(9622852773L, wait);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("12345")]
        [InlineData("abc def 3")]
        [InlineData("-5 10 3")]
        public void Schedstat_RejectsMalformedText(string text)
        {
            long run, wait;
            Assert.False(GHResumeStall.TryParseSchedstat(text, out run, out wait));
            Assert.Equal(-1L, run);
            Assert.Equal(-1L, wait);
        }

        [Fact]
        public void Stat_ReadsMajorFaultsAndTicks()
        {
            long major, user, system;
            string text = "28597 (cat) R 28589 28589 28589 0 -1 4194304 535 0 7 0 12 34 0 0 20 0 1 0 449070386 11137753088 910\n";
            Assert.True(GHResumeStall.TryParseStat(text, out major, out user, out system));
            Assert.Equal(7L, major);
            Assert.Equal(12L, user);
            Assert.Equal(34L, system);
        }

        [Fact]
        public void Stat_CountsFieldsFromTheLastParenthesis()
        {
            long major, user, system;
            string text = "31612 (a b) c (d) S 1 2 3 0 -1 4194304 100 0 38211 0 8474 5910 0 0 20 0 91 0 1 2 3\n";
            Assert.True(GHResumeStall.TryParseStat(text, out major, out user, out system));
            Assert.Equal(38211L, major);
            Assert.Equal(8474L, user);
            Assert.Equal(5910L, system);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("123 no parenthesis")]
        [InlineData("123 (short) R 1 2 3")]
        [InlineData("123 (x) R 1 2 3 0 -1 4194304 100 0 bad 0 1 2 0 0")]
        public void Stat_RejectsMalformedText(string text)
        {
            long major, user, system;
            Assert.False(GHResumeStall.TryParseStat(text, out major, out user, out system));
            Assert.Equal(-1L, major);
            Assert.Equal(-1L, user);
            Assert.Equal(-1L, system);
        }

        [Fact]
        public void ParseKB_FindsKeysAtLineStarts()
        {
            Assert.Equal(711660L, GHResumeStall.ParseKB(StatusText, "VmRSS:"));
            Assert.Equal(546488L, GHResumeStall.ParseKB(StatusText, "RssFile:"));
            Assert.Equal(1065980L, GHResumeStall.ParseKB(StatusText, "VmSwap:"));
            Assert.Equal(2011788L, GHResumeStall.ParseKB(MeminfoText, "MemAvailable:"));
            Assert.Equal(635260L, GHResumeStall.ParseKB(MeminfoText, "SwapFree:"));
        }

        [Fact]
        public void ParseKB_ReturnsMinusOneWhenAbsentOrMalformed()
        {
            Assert.Equal(-1L, GHResumeStall.ParseKB(StatusText, "VmPin:"));
            Assert.Equal(-1L, GHResumeStall.ParseKB(null, "VmRSS:"));
            Assert.Equal(-1L, GHResumeStall.ParseKB(StatusText, null));
            Assert.Equal(-1L, GHResumeStall.ParseKB("VmRSS:\t kB\n", "VmRSS:"));
            /* A key inside a line is not a match */
            Assert.Equal(-1L, GHResumeStall.ParseKB("Name:\tVmRSS: 5 kB\n", "VmRSS:"));
        }

        [Fact]
        public void ParseCgroup_ReadsTheNamedController()
        {
            string app = "3:cpuset:/top-app\n2:cpu:/foreground\n1:blkio:/\n0::/uid_10234/pid_31612\n";
            Assert.Equal("foreground", GHResumeStall.ParseCgroup(app, "cpu"));
            Assert.Equal("top-app", GHResumeStall.ParseCgroup(app, "cpuset"));
            Assert.Equal("root", GHResumeStall.ParseCgroup(app, "blkio"));
            Assert.Equal("top-app", GHResumeStall.ParseCgroup("4:cpu,cpuacct:/top-app\n", "cpu"));
            Assert.Equal("top-app", GHResumeStall.ParseCgroup("4:cpu,cpuacct:/top-app\n", "cpuacct"));
        }

        [Fact]
        public void ParseCgroup_ReturnsNullWithoutALine()
        {
            Assert.Null(GHResumeStall.ParseCgroup("3:cpuset:/top-app\n4:cpuacct:/x\n", "cpu"));
            Assert.Null(GHResumeStall.ParseCgroup("0::/uid_10234/pid_31612\n", "cpu"));
            Assert.Null(GHResumeStall.ParseCgroup(null, "cpu"));
            Assert.Null(GHResumeStall.ParseCgroup("3:cpuset:/top-app\n", null));
        }

        [Fact]
        public void DescribeCgroup_JoinsOnlyWhenTheGroupsDiffer()
        {
            Assert.Null(GHResumeStall.DescribeCgroup(null));
            Assert.Null(GHResumeStall.DescribeCgroup("0::/uid_10234/pid_31612\n"));
            Assert.Equal("top-app", GHResumeStall.DescribeCgroup("3:cpuset:/top-app\n2:cpu:/top-app\n"));
            Assert.Equal("top-app/background", GHResumeStall.DescribeCgroup("3:cpuset:/background\n2:cpu:/top-app\n"));
            Assert.Equal("foreground", GHResumeStall.DescribeCgroup("2:cpu:/foreground\n"));
            Assert.Equal("background", GHResumeStall.DescribeCgroup("3:cpuset:/background\n"));
            Assert.Equal("root", GHResumeStall.DescribeCgroup("3:cpuset:/\n2:cpu:/\n1:blkio:/\n0::/system/uid_0/pid_1324\n"));
        }

        [Theory]
        [InlineData(0L, "none")]
        [InlineData(999L, "none")]
        [InlineData(1000L, "1-3 s")]
        [InlineData(2999L, "1-3 s")]
        [InlineData(3000L, "3-10 s")]
        [InlineData(9999L, "3-10 s")]
        [InlineData(10000L, "10 s+")]
        public void Bucket_NamesTheGap(long gapMs, string expected)
        {
            Assert.Equal(expected, GHResumeStall.Bucket(gapMs));
        }

        [Fact]
        public void Tracker_FinishesAfterTheWindowWithoutAStall()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(1000, 50);
            Assert.True(tracker.IsActive);
            for (long now = 1250; now < 4000; now += 250)
                Assert.Equal(GHResumeStallVerdict.Continue, tracker.OnHeartbeat(now, 50));
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(4000, 50));
            Assert.False(tracker.IsActive);
            Assert.Equal(0L, tracker.GapMs);
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(9000, 50));
        }

        [Fact]
        public void Tracker_ReportsTheFirstLateHeartbeat()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(1000, 100);
            Assert.Equal(GHResumeStallVerdict.Continue, tracker.OnHeartbeat(1250, 110));
            Assert.Equal(GHResumeStallVerdict.Stall, tracker.OnHeartbeat(9350, 2500));
            Assert.False(tracker.IsActive);
            Assert.Equal(8100L, tracker.GapMs);
            Assert.Equal(250L, tracker.GapStartMs);
            Assert.Equal(2390L, tracker.GapCpuMs);
            Assert.Equal(8350L, tracker.SinceBeginMs);
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(9600, 2500));
        }

        [Fact]
        public void Tracker_CountsTheFirstIntervalFromBegin()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(500, 0);
            Assert.Equal(GHResumeStallVerdict.Stall, tracker.OnHeartbeat(4763, 20));
            Assert.Equal(4263L, tracker.GapMs);
            Assert.Equal(0L, tracker.GapStartMs);
            Assert.Equal(20L, tracker.GapCpuMs);
        }

        [Fact]
        public void Tracker_ThresholdIsOnLateness()
        {
            GHResumeStallTracker late = new GHResumeStallTracker();
            late.Begin(0, 0);
            Assert.Equal(GHResumeStallVerdict.Continue, late.OnHeartbeat(1249, 0));

            GHResumeStallTracker stalled = new GHResumeStallTracker();
            stalled.Begin(0, 0);
            Assert.Equal(GHResumeStallVerdict.Stall, stalled.OnHeartbeat(1250, 0));
            Assert.Equal(1250L, stalled.GapMs);
        }

        [Fact]
        public void Tracker_LateHeartbeatsBelowTheThresholdStillEndTheWindow()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(0, 0);
            Assert.Equal(GHResumeStallVerdict.Continue, tracker.OnHeartbeat(1200, 0));
            Assert.Equal(GHResumeStallVerdict.Continue, tracker.OnHeartbeat(2400, 0));
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(3600, 0));
        }

        [Fact]
        public void Tracker_CancelAndBeginAgain()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            Assert.False(tracker.IsActive);
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(100, 0));
            tracker.Begin(0, 0);
            tracker.Cancel();
            Assert.False(tracker.IsActive);
            Assert.Equal(GHResumeStallVerdict.Finished, tracker.OnHeartbeat(5000, 0));
            Assert.Equal(0L, tracker.GapMs);

            tracker.Begin(10000, 0);
            Assert.Equal(GHResumeStallVerdict.Stall, tracker.OnHeartbeat(12000, 0));
            tracker.Begin(20000, 0);
            Assert.True(tracker.IsActive);
            Assert.Equal(0L, tracker.GapMs);
            Assert.Equal(-1L, tracker.GapCpuMs);
        }

        [Fact]
        public void Tracker_UnknownCpuTimeStaysUnknown()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(0, -1);
            Assert.Equal(GHResumeStallVerdict.Stall, tracker.OnHeartbeat(5000, 40));
            Assert.Equal(-1L, tracker.GapCpuMs);
        }

        private static GHResumeStallTracker StalledTracker()
        {
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(1000, 100);
            tracker.OnHeartbeat(1250, 110);
            tracker.OnHeartbeat(9350, 2500);
            return tracker;
        }

        [Fact]
        public void FormatTiming_SplitsTheTimeSinceRestart()
        {
            GHResumeStallSample before = Sample(1000000000L, 500000000L, 100, 50, 10, 20, 144384, 12288, 1229824);
            GHResumeStallSample after = Sample(3400000000L, 3600000000L, 130, 260, 38221, 151042, 729088, 559104, 1091584);
            string text = GHResumeStall.FormatTiming(StalledTracker(), before, after, 100);
            Assert.Equal("Resume stall: no heartbeat for 8100 ms from +250 ms; ran 2400, waited 3100, blocked 2850 ms; user 300, system 2100 ms; CPU in gap 2390 ms; split is over 8350 ms since restart", text);
            /* The gap and the three-way split survive a cut at 110 characters */
            Assert.Contains("blocked 2850 ms", text.Substring(0, 110));
        }

        [Fact]
        public void FormatTiming_ShowsUnknownsAsQuestionMarks()
        {
            string text = GHResumeStall.FormatTiming(StalledTracker(), null, new GHResumeStallSample(), 100);
            Assert.Equal("Resume stall: no heartbeat for 8100 ms from +250 ms; ran ?, waited ?, blocked ? ms; user ?, system ? ms; CPU in gap 2390 ms; split is over 8350 ms since restart", text);
            Assert.Equal("", GHResumeStall.FormatTiming(null, null, null, 100));
        }

        [Fact]
        public void FormatMemory_ShowsFaultsAndBeforeAfter()
        {
            GHResumeStallSample before = Sample(0, 0, 0, 0, 10, 20, 144384, 12288, 1229824);
            GHResumeStallSample after = Sample(0, 0, 0, 0, 38221, 151042, 729088, 559104, 1091584);
            string text = GHResumeStall.FormatMemory(before, after);
            Assert.Equal("Resume stall memory: major faults 38211 (process 151022); RSS 141>712 MB, file 12>546, swap 1201>1066", text);
            Assert.True(text.Length <= 110);
            Assert.Equal("Resume stall memory: major faults ? (process ?); RSS ?>? MB, file ?>?, swap ?>?", GHResumeStall.FormatMemory(null, null));
        }

        [Fact]
        public void FormatContext_LeadsWithTheCgroup()
        {
            GHResumeStallSample after = new GHResumeStallSample();
            after.SystemAvailableKB = 421888;
            after.SystemSwapFreeKB = 698368;
            string text = GHResumeStall.FormatContext("background", 380, "top-app", 2, 1789, "game", after, 420);
            Assert.Equal("Resume stall context: cgroup background>top-app (read in 380 ms, 2 ms); 1789 s in background; game; system available 412 MB, swap free 682 MB; snapshot 420 us", text);
            Assert.Contains("1789 s in background", text.Substring(0, 110));
            Assert.Equal("Resume stall context: cgroup ?>? (read in ? ms, ? ms); ? s in background; system available ? MB, swap free ? MB; snapshot ? us",
                GHResumeStall.FormatContext(null, -1, null, -1, -1, null, null, -1));
        }

        [Fact]
        public void Counters_ThatWentBackwardsReadAsZero()
        {
            GHResumeStallSample before = Sample(5000000000L, 100, 50, 50, 100, 100, 1024, 1024, 1024);
            GHResumeStallSample after = Sample(4000000000L, 100, 40, 40, 90, 90, 1024, 1024, 1024);
            Assert.Contains("ran 0, waited 0", GHResumeStall.FormatTiming(StalledTracker(), before, after, 100));
            Assert.Contains("major faults 0 (process 0)", GHResumeStall.FormatMemory(before, after));
        }
    }
}
