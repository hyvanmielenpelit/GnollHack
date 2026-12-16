using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Which build an Android exit report belongs to, the report delay buckets and the grouping key */
    public class GHExitReportTests
    {
        private const string Commit = "68e42502a113058420b85a1dea1bbf4023a417b0";
        private const string Release53 = "GnollHack.Maui.Android@3.53.453+" + Commit;
        private const string Release55 = "GnollHack.Maui.Android@3.55.455+" + Commit;
        private const string Release57 = "GnollHack.Maui.Android@3.57.457+" + Commit;

        private static string History(params string[] entries)
        {
            return string.Join(";", entries);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void ParseHistory_Empty(string text)
        {
            Assert.Empty(GHExitReport.ParseHistory(text));
        }

        [Fact]
        public void ParseHistory_TwoEntriesInOrder()
        {
            List<GHInstalledRelease> entries = GHExitReport.ParseHistory(History("1000|453|" + Release53, "2000|455|" + Release55));
            Assert.Equal(2, entries.Count);
            Assert.Equal(1000L, entries[0].InstalledUnixMs);
            Assert.Equal("453", entries[0].Distribution);
            Assert.Equal(Release53, entries[0].Release);
            Assert.Equal(2000L, entries[1].InstalledUnixMs);
            Assert.Equal(Release55, entries[1].Release);
        }

        [Fact]
        public void ParseHistory_SkipsMalformedEntries()
        {
            string text = History("1000|453|" + Release53, "no-separators", "x|455|" + Release55, "-5|455|" + Release55,
                "3000|457|", "4000|457", "5000|457|" + Release57);
            List<GHInstalledRelease> entries = GHExitReport.ParseHistory(text);
            Assert.Equal(2, entries.Count);
            Assert.Equal(Release53, entries[0].Release);
            Assert.Equal(Release57, entries[1].Release);
        }

        [Fact]
        public void ParseHistory_EmptyDistribution()
        {
            List<GHInstalledRelease> entries = GHExitReport.ParseHistory("1000||" + Release53);
            Assert.Single(entries);
            Assert.Equal("", entries[0].Distribution);
            Assert.Equal(Release53, entries[0].Release);
        }

        [Fact]
        public void FormatHistory_RoundTrips()
        {
            string text = History("1000|453|" + Release53, "2000||" + Release55);
            Assert.Equal(text, GHExitReport.FormatHistory(GHExitReport.ParseHistory(text)));
        }

        [Fact]
        public void RecordRelease_IntoEmptyHistory()
        {
            Assert.Equal("1000|453|" + Release53, GHExitReport.RecordRelease(null, 1000, Release53, "453"));
        }

        [Fact]
        public void RecordRelease_SameReleaseReturnsTheSameString()
        {
            string history = "1000|453|" + Release53;
            Assert.Same(history, GHExitReport.RecordRelease(history, 1000, Release53, "453"));
            Assert.Same(history, GHExitReport.RecordRelease(history, 9000, Release53, "453"));
        }

        [Fact]
        public void RecordRelease_DifferentReleaseAppends()
        {
            Assert.Equal(History("1000|453|" + Release53, "2000|455|" + Release55),
                GHExitReport.RecordRelease("1000|453|" + Release53, 2000, Release55, "455"));
        }

        [Fact]
        public void RecordRelease_DropsTheOldestBeyondTheLimit()
        {
            string history = null;
            for (int i = 1; i <= GHExitReport.MaxHistoryEntries + 1; i++)
                history = GHExitReport.RecordRelease(history, i * 1000, "GnollHack.Maui.Android@3.0." + i, i.ToString());
            List<GHInstalledRelease> entries = GHExitReport.ParseHistory(history);
            Assert.Equal(GHExitReport.MaxHistoryEntries, entries.Count);
            Assert.Equal("GnollHack.Maui.Android@3.0.2", entries[0].Release);
            Assert.Equal("GnollHack.Maui.Android@3.0.9", entries[entries.Count - 1].Release);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void RecordRelease_NoReleaseLeavesTheHistory(string release)
        {
            string history = "1000|453|" + Release53;
            Assert.Same(history, GHExitReport.RecordRelease(history, 2000, release, "455"));
        }

        [Fact]
        public void RecordRelease_NullDistributionIsStoredEmpty()
        {
            Assert.Equal("1000||" + Release53, GHExitReport.RecordRelease("", 1000, Release53, null));
        }

        [Fact]
        public void ResolveBuild_AtOrAfterTheInstallIsTheCurrentBuild()
        {
            string history = History("1000|453|" + Release53, "5000|457|" + Release57);
            GHExitReportBuild build = GHExitReport.ResolveBuild(history, 6000, 5000, Release57);
            Assert.Null(build.Release);
            Assert.Null(build.Distribution);
            Assert.Equal("3.57.457", build.Tag);

            build = GHExitReport.ResolveBuild(history, 5000, 5000, Release57);
            Assert.Null(build.Release);
            Assert.Equal("3.57.457", build.Tag);
        }

        [Fact]
        public void ResolveBuild_BeforeTheInstallTakesTheHistoryEntry()
        {
            string history = History("1000|453|" + Release53, "3000|455|" + Release55, "5000|457|" + Release57);
            GHExitReportBuild build = GHExitReport.ResolveBuild(history, 2000, 5000, Release57);
            Assert.Equal(Release53, build.Release);
            Assert.Equal("453", build.Distribution);
            Assert.Equal("3.53.453", build.Tag);

            build = GHExitReport.ResolveBuild(history, 4999, 5000, Release57);
            Assert.Equal(Release55, build.Release);
            Assert.Equal("3.55.455", build.Tag);
        }

        [Fact]
        public void ResolveBuild_ExitAtAnEntryTimeTakesThatEntry()
        {
            string history = History("1000|453|" + Release53, "3000|455|" + Release55);
            GHExitReportBuild build = GHExitReport.ResolveBuild(history, 3000, 5000, Release57);
            Assert.Equal(Release55, build.Release);
        }

        [Fact]
        public void ResolveBuild_TieTakesTheLaterEntry()
        {
            string history = History("3000|453|" + Release53, "3000|455|" + Release55);
            GHExitReportBuild build = GHExitReport.ResolveBuild(history, 4000, 5000, Release57);
            Assert.Equal(Release55, build.Release);
        }

        [Fact]
        public void ResolveBuild_ReinstallOfTheSameBuildKeepsTheReporterRelease()
        {
            string history = "1000|457|" + Release57;
            GHExitReportBuild build = GHExitReport.ResolveBuild(history, 2000, 5000, Release57);
            Assert.Null(build.Release);
            Assert.Null(build.Distribution);
            Assert.Equal("3.57.457", build.Tag);
        }

        [Fact]
        public void ResolveBuild_EmptyDistributionIsNull()
        {
            GHExitReportBuild build = GHExitReport.ResolveBuild("1000||" + Release53, 2000, 5000, Release57);
            Assert.Equal(Release53, build.Release);
            Assert.Null(build.Distribution);
        }

        [Fact]
        public void ResolveBuild_OlderThanTheHistory()
        {
            GHExitReportBuild build = GHExitReport.ResolveBuild("5000|457|" + Release57, 2000, 5000, Release57);
            Assert.Null(build.Release);
            Assert.Equal(GHExitReport.OlderBuildTag, build.Tag);
        }

        [Fact]
        public void ResolveBuild_NoInstallTime()
        {
            GHExitReportBuild build = GHExitReport.ResolveBuild("1000|453|" + Release53, 2000, 0, Release57);
            Assert.Equal(Release53, build.Release);
            Assert.Equal("3.53.453", build.Tag);

            build = GHExitReport.ResolveBuild("", 2000, 0, Release57);
            Assert.Null(build.Release);
            Assert.Equal(GHExitReport.UnknownBuildTag, build.Tag);
        }

        [Fact]
        public void ResolveBuild_NullCurrentRelease()
        {
            GHExitReportBuild build = GHExitReport.ResolveBuild(null, 6000, 5000, null);
            Assert.Null(build.Release);
            Assert.Equal(GHExitReport.UnknownBuildTag, build.Tag);
        }

        [Theory]
        [InlineData(Release53, "3.53.453")]
        [InlineData("GnollHack.Maui.Android@3.53.453", "3.53.453")]
        [InlineData("3.53.453+" + Commit, "3.53.453")]
        [InlineData("3.53.453", "3.53.453")]
        [InlineData(null, "unknown")]
        [InlineData("", "unknown")]
        [InlineData("GnollHack.Maui.Android@+" + Commit, "unknown")]
        public void VersionOf_ReadsTheVersion(string release, string expected)
        {
            Assert.Equal(expected, GHExitReport.VersionOf(release));
        }

        [Theory]
        [InlineData(-1L, "unknown")]
        [InlineData(0L, "under 1 min")]
        [InlineData(59999L, "under 1 min")]
        [InlineData(60000L, "1-59 min")]
        [InlineData(3599999L, "1-59 min")]
        [InlineData(3600000L, "1-23 h")]
        [InlineData(86399999L, "1-23 h")]
        [InlineData(86400000L, "1-6 d")]
        [InlineData(604799999L, "1-6 d")]
        [InlineData(604800000L, "7 d or more")]
        public void ReportDelayBucket_Boundaries(long delay, string expected)
        {
            Assert.Equal(expected, GHExitReport.ReportDelayBucket(delay));
        }

        [Theory]
        [InlineData("[UNKNOWN] o-kill(40)", "[UNKNOWN] o-kill")]
        [InlineData("[KILL UID] smart manager", "[KILL UID] smart")]
        [InlineData("[TOO MANY CACHED]", "[TOO MANY CACHED]")]
        [InlineData("OptimizationClean", "OptimizationClean")]
        [InlineData("MemoryLimiter: 3 GB", "MemoryLimiter")]
        [InlineData("stop com.example due to x", "stop")]
        [InlineData("[broken", "[broken")]
        [InlineData("  [UNKNOWN]   o-kill:x  ", "[UNKNOWN] o-kill")]
        [InlineData(null, null)]
        [InlineData("", null)]
        [InlineData("   ", null)]
        public void DescriptionKey_Cases(string description, string expected)
        {
            Assert.Equal(expected, GHExitReport.DescriptionKey(description, 64));
        }

        [Fact]
        public void DescriptionKey_CutToMaxLength()
        {
            /* The bracket does not close within 9 characters, so the first-word rule applies */
            Assert.Equal("[KILL", GHExitReport.DescriptionKey("[KILL UID] smart manager", 9));
            Assert.Equal("[KILL UID] sm", GHExitReport.DescriptionKey("[KILL UID] smart manager", 13));
            Assert.Equal("Optim", GHExitReport.DescriptionKey("OptimizationClean", 5));
        }
    }
}
