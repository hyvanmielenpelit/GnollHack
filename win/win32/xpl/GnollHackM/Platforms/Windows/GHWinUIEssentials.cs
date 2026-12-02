using System;
using System.IO;
using System.Runtime.CompilerServices;
using GnollHackX;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Storage;

namespace GnollHackM
{
    /* Registers wrappers of Essentials' FilePicker and Share, so that a controller gets the in-app file dialog. MAUI hands
       registered implementations to the static facades when the app is built; the factories run then, and wrap the
       platform defaults the facades still hold. On an unpackaged build, also installs GnollHack's own Preferences, and
       registers them in DI so that DI consumers and MAUI's facade bridge use the same instance. */
    public static class GHWinUIEssentials
    {
        /* The installed preferences on an unpackaged build, or null */
        public static GHFilePreferences InstalledPreferences { get; private set; } = null;

        /* The exception type name if InstallPreferences failed, or null */
        public static string InstallFailure { get; private set; } = null;

        public static void Register(MauiAppBuilder builder)
        {
            builder.Services.AddSingleton<IFilePicker>(services => new GHWinUIFilePicker(FilePicker.Default));
            builder.Services.AddSingleton<IShare>(services => new GHWinUIShare(Share.Default));
            if (InstalledPreferences != null)
                builder.Services.AddSingleton<IPreferences>(InstalledPreferences);
        }

        // WORKAROUND(WA-MAUI-0034): Unpackaged Windows preferences are rewritten in place and silently reset when unreadable
        /* Runs before anything reads Preferences. MAUI's own file, at MAUI's own path, so settings carry over in
           both directions. */
        public static void InstallPreferences()
        {
            try
            {
                if (AppInfo.Current.PackagingModel != AppPackagingModel.Unpackaged)
                    return;
                string path = Path.GetFullPath(Path.Combine(FileSystem.AppDataDirectory, "..", "Settings", "preferences.dat"));
                GHFilePreferences preferences = new GHFilePreferences(path, true);
                SetPreferences(null, preferences);
                InstalledPreferences = preferences;
            }
            catch (Exception ex)
            {
                InstallFailure = ex.GetType().Name;
                System.Diagnostics.Debug.WriteLine("GHWinUIEssentials: installing preferences failed: " + ex.Message);
            }
        }

        [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "SetDefault")]
        private static extern void SetPreferences(
            [UnsafeAccessorType("Microsoft.Maui.Storage.Preferences, Microsoft.Maui.Essentials")] object facade,
            IPreferences implementation);
    }
}
