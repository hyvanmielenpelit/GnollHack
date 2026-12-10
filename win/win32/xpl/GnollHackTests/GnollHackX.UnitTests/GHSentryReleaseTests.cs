using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* The Sentry release and environment names, which Sentry's filters and saved views depend on */
    public class GHSentryReleaseTests
    {
        private const string Commit = "68e42502a113058420b85a1dea1bbf4023a417b0";

        [Fact]
        public void Format_AllParts()
        {
            Assert.Equal("GnollHack.Maui.Android@3.48.448+" + Commit,
                GHSentryRelease.Format(GHSentryRelease.MauiAndroid, "3.48", "448", "3.48+" + Commit));
        }

        [Fact]
        public void Format_NoCommit()
        {
            Assert.Equal("GnollHack.Avalonia.Linux@3.48.448",
                GHSentryRelease.Format(GHSentryRelease.AvaloniaLinux, "3.48", "448", "3.48"));
        }

        [Fact]
        public void Format_SuffixThatIsNotACommit()
        {
            Assert.Equal("GnollHack.Avalonia.macOS@3.48.448",
                GHSentryRelease.Format(GHSentryRelease.AvaloniaMacOS, "3.48", "448", "3.48+local"));
        }

        [Fact]
        public void Format_NullInformationalVersion()
        {
            Assert.Equal("GnollHack.Maui.iOS@3.48.448",
                GHSentryRelease.Format(GHSentryRelease.MauiIOS, "3.48", "448", null));
        }

        [Fact]
        public void Format_MissingBuild()
        {
            Assert.Null(GHSentryRelease.Format(GHSentryRelease.MauiWindows, "3.48", null, "3.48+68e4250"));
        }

        [Fact]
        public void Format_NonNumericDisplayVersion()
        {
            Assert.Null(GHSentryRelease.Format(GHSentryRelease.MauiWindows, "3.48-beta", "448", null));
        }

        [Fact]
        public void Format_NoPackage()
        {
            Assert.Null(GHSentryRelease.Format(null, "3.48", "448", null));
        }

        [Fact]
        public void PackageNames()
        {
            string[] expected =
            {
                "GnollHack.Maui.Android",
                "GnollHack.Maui.iOS",
                "GnollHack.Maui.Windows",
                "GnollHack.Avalonia.Linux",
                "GnollHack.Avalonia.macOS",
                "GnollHack.Avalonia.Windows",
            };
            string[] actual =
            {
                GHSentryRelease.MauiAndroid,
                GHSentryRelease.MauiIOS,
                GHSentryRelease.MauiWindows,
                GHSentryRelease.AvaloniaLinux,
                GHSentryRelease.AvaloniaMacOS,
                GHSentryRelease.AvaloniaWindows,
            };
            Assert.Equal(expected, actual);
            Assert.Equal(actual.Length, actual.Distinct().Count());
        }

        [Fact]
        public void FormatEnvironment_Production()
        {
            Assert.Equal("production-avalonia-linux",
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.AvaloniaLinuxFlavor));
        }

        [Fact]
        public void FormatEnvironment_SteamDeck()
        {
            Assert.Equal("production-avalonia-steamdeck",
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.SelectLinuxFlavor(true)));
        }

        [Fact]
        public void SelectLinuxFlavor_OtherLinux()
        {
            Assert.Equal(GHSentryRelease.AvaloniaLinuxFlavor, GHSentryRelease.SelectLinuxFlavor(false));
        }

        [Fact]
        public void FormatEnvironment_Debug()
        {
            Assert.Equal("debug", GHSentryRelease.FormatEnvironment(true, GHSentryRelease.AvaloniaLinuxFlavor));
        }

        [Fact]
        public void FormatEnvironment_UnknownFlavor()
        {
            Assert.Equal("production", GHSentryRelease.FormatEnvironment(false, null));
        }

        [Fact]
        public void EnvironmentNames()
        {
            string[] expected =
            {
                "production-maui-android",
                "production-maui-ios",
                "production-maui-windows",
                "production-avalonia-linux",
                "production-avalonia-steamdeck",
                "production-avalonia-macos",
                "production-avalonia-windows",
            };
            string[] actual =
            {
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.MauiAndroidFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.MauiIOSFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.MauiWindowsFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.AvaloniaLinuxFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.AvaloniaSteamDeckFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.AvaloniaMacOSFlavor),
                GHSentryRelease.FormatEnvironment(false, GHSentryRelease.AvaloniaWindowsFlavor),
            };
            Assert.Equal(expected, actual);
            Assert.Equal(actual.Length, actual.Distinct().Count());
        }
    }
}
