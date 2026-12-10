#if SENTRY
using System;
using System.Diagnostics;
using System.Reflection;

namespace GnollHackM
{
    /* The Sentry release and environment of this build, shared by Sentry .NET and, on desktop, sentry-native.
       Release: <package>@<display version>.<build>+<commit>. Environment: production-<framework>-<platform>,
       where a Steam Deck is the platform steamdeck rather than linux, or debug with a debugger attached.
       SENTRY_RELEASE and SENTRY_ENVIRONMENT override them, as in Sentry's own convention. */
    internal static class GHSentryRelease
    {
        public const string MauiAndroid = "GnollHack.Maui.Android";
        public const string MauiIOS = "GnollHack.Maui.iOS";
        public const string MauiWindows = "GnollHack.Maui.Windows";
        public const string AvaloniaLinux = "GnollHack.Avalonia.Linux";
        public const string AvaloniaMacOS = "GnollHack.Avalonia.macOS";
        public const string AvaloniaWindows = "GnollHack.Avalonia.Windows";

        public const string MauiAndroidFlavor = "maui-android";
        public const string MauiIOSFlavor = "maui-ios";
        public const string MauiWindowsFlavor = "maui-windows";
        public const string AvaloniaLinuxFlavor = "avalonia-linux";
        public const string AvaloniaSteamDeckFlavor = "avalonia-steamdeck";
        public const string AvaloniaMacOSFlavor = "avalonia-macos";
        public const string AvaloniaWindowsFlavor = "avalonia-windows";

        private const string DisplayVersionKey = "GHApplicationDisplayVersion";
        private const string BuildNumberKey = "GHApplicationVersion";

        public static string GetEnvironment()
        {
            string environment = Environment.GetEnvironmentVariable("SENTRY_ENVIRONMENT");
            if (!string.IsNullOrWhiteSpace(environment))
                return environment;
            return FormatEnvironment(Debugger.IsAttached, Flavor);
        }

        /* debug with a debugger attached, else production-<flavor>, or production for an unknown flavor */
        internal static string FormatEnvironment(bool debuggerAttached, string flavor)
        {
            if (debuggerAttached)
                return "debug";
            return string.IsNullOrEmpty(flavor) ? "production" : "production-" + flavor;
        }

        /* A Steam Deck has its own environment; every other Linux machine shares avalonia-linux */
        internal static string SelectLinuxFlavor(bool isSteamDeck)
        {
            return isSteamDeck ? AvaloniaSteamDeckFlavor : AvaloniaLinuxFlavor;
        }

        private static string Flavor
        {
            get
            {
#if ANDROID
                return MauiAndroidFlavor;
#elif IOS
                return MauiIOSFlavor;
#elif WINDOWS
                return MauiWindowsFlavor;
#elif GNH_AVALONIA && LINUX
                return SelectLinuxFlavor(GnollHackX.GHApp.IsSteamDeck);
#elif GNH_AVALONIA && MACOS
                return AvaloniaMacOSFlavor;
#elif GNH_AVALONIA && WINDOWS_AVALONIA
                return AvaloniaWindowsFlavor;
#else
                return null;
#endif
            }
        }

        /* Null when this flavor has no package or the version metadata is missing, which leaves Sentry's default */
        public static string Get()
        {
            try
            {
                string release = Environment.GetEnvironmentVariable("SENTRY_RELEASE");
                if (!string.IsNullOrWhiteSpace(release))
                    return release;

                Assembly assembly = typeof(GHSentryRelease).Assembly;
                string displayVersion = null;
                string buildNumber = null;
                foreach (AssemblyMetadataAttribute metadata in
                    assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
                {
                    if (metadata.Key == DisplayVersionKey)
                        displayVersion = metadata.Value;
                    else if (metadata.Key == BuildNumberKey)
                        buildNumber = metadata.Value;
                }
                string informationalVersion =
                    assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                return Format(Package, displayVersion, buildNumber, informationalVersion);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Package
        {
            get
            {
#if ANDROID
                return MauiAndroid;
#elif IOS
                return MauiIOS;
#elif WINDOWS
                return MauiWindows;
#elif GNH_AVALONIA && LINUX
                return AvaloniaLinux;
#elif GNH_AVALONIA && MACOS
                return AvaloniaMacOS;
#elif GNH_AVALONIA && WINDOWS_AVALONIA
                return AvaloniaWindows;
#else
                return null;
#endif
            }
        }

        /* <package>@<display>.<build>, with +<commit> when the informational version ends in a commit hash */
        internal static string Format(string package, string displayVersion, string buildNumber,
            string informationalVersion)
        {
            if (string.IsNullOrEmpty(package) || !IsDottedNumber(displayVersion) || !IsDigits(buildNumber))
                return null;
            string release = package + "@" + displayVersion + "." + buildNumber;
            string commit = GetCommit(informationalVersion);
            return commit == null ? release : release + "+" + commit;
        }

        /* The SDK appends +<commit> to the informational version; 7 to 40 hexadecimal digits */
        private static string GetCommit(string informationalVersion)
        {
            if (string.IsNullOrEmpty(informationalVersion))
                return null;
            int plus = informationalVersion.IndexOf('+');
            if (plus < 0)
                return null;
            string commit = informationalVersion.Substring(plus + 1);
            if (commit.Length < 7 || commit.Length > 40)
                return null;
            foreach (char c in commit)
            {
                if (!Uri.IsHexDigit(c))
                    return null;
            }
            return commit;
        }

        private static bool IsDigits(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            foreach (char c in value)
            {
                if (c < '0' || c > '9')
                    return false;
            }
            return true;
        }

        private static bool IsDottedNumber(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            foreach (string part in value.Split('.'))
            {
                if (!IsDigits(part))
                    return false;
            }
            return true;
        }
    }
}
#endif
