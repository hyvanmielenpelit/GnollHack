using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* App-level helpers with no better home: directories and the files in them, archives, version strings, garbage
       collection, and UI sounds and music. Game engine helpers are in GHUtils, and drawing and UI helpers in UIUtils. */
    public static class AppUtils
    {
        public static string VersionNumberToString(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver + "." + minorver + "." + patchver + (editver > 0 ? (" (Build " + editver + ")") : "");
            return verstr;
        }

        public static string VersionNumberToFileNameSuffix(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver.ToString() + minorver.ToString() + patchver.ToString() + "-" + editver;
            return verstr;
        }

        public static string ParseSkiaSharpVersionString(string fullverid)
        {
            if (fullverid == null)
                return "Null";

            string res;

            int pluspos = fullverid.IndexOf("+");
            if (pluspos >= 0)
            {
                res = fullverid.Substring(0, pluspos);
#if !WINDOWS
                int previewpos = fullverid.IndexOf("preview", StringComparison.InvariantCultureIgnoreCase);
                if (previewpos >= 0)
                {
                    int lastdashpos = fullverid.LastIndexOf("-");
                    int lastdotpos = fullverid.LastIndexOf(".");
                    if (lastdotpos > lastdashpos && lastdashpos > 0 && lastdashpos < fullverid.Length - 1)
                    {
                        int previewLen = lastdotpos - lastdashpos;
                        if (previewLen > 1) //More than just the dash
                            res += fullverid.Substring(lastdashpos, previewLen);
                    }
                }
#endif
            }
            else
            {
                int dashpos = fullverid.IndexOf("-");
                if (dashpos >= 0)
                    res = fullverid.Substring(0, dashpos);
                else
                    res = fullverid;
            }
            return res;
        }

        public static bool IsValidHttpsURL(string uriString)
        {
            try
            {
                bool wellformed = Uri.IsWellFormedUriString(uriString, UriKind.Absolute);
                if (wellformed)
                {
                    Uri uri = new Uri(uriString);
                    if (uri.Scheme == Uri.UriSchemeHttps)
                        return true;
                    else
                        return false;
                }
                else
                    return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void CheckCreateDirectory(string targetpath)
        {
            if (!Directory.Exists(targetpath))
                Directory.CreateDirectory(targetpath);

            try
            {
                GHApp.GnollHackService?.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            //DirectoryInfo dinfo = new DirectoryInfo(targetpath);
            bool writesuccessful = false;
            string testfilepath = Path.Combine(targetpath, "test.txt");
            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);

                File.WriteAllText(testfilepath, "Hello World!");

                writesuccessful = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            if (!writesuccessful)
            {
                try
                {
                    if (Directory.Exists(targetpath))
                    {
                        foreach (string subfilename in Directory.GetFiles(targetpath))
                        {
                            string subfilepath = Path.Combine(targetpath, subfilename);
                            File.Delete(subfilepath);
                        }
                        Directory.Delete(targetpath);
                    }
                    if (!Directory.Exists(targetpath))
                        Directory.CreateDirectory(targetpath);

                    GHApp.GnollHackService?.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static string CreateGameZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "crash_report-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                foreach (var fPath in files)
                {
                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                }
                string[] ghsubdirlist = { GHConstants.SaveDirectory, GHConstants.DumplogDirectory, GHConstants.SnapshotDirectory, GHConstants.AiDirectory, GHConstants.UserDataDirectory,
                    GHConstants.ForumPostQueueDirectory, GHConstants.XlogPostQueueDirectory, GHConstants.BonesPostQueueDirectory, GHConstants.ReplayPostQueueDirectory,
                    GHConstants.AppLogDirectory, GHConstants.GeneralTaskQueueDirectory };
                //These may be too large: GHConstants.ReplayDirectory, GHConstants.ReplayDownloadFromCloudDirectory
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    if (Directory.Exists(subdirpath))
                    {
                        string[] subfiles = Directory.GetFiles(subdirpath);
                        if (subfiles != null)
                        {
                            foreach (var fPath in subfiles)
                            {
                                if (fPath != null)
                                    archive.CreateEntryFromFile(fPath, Path.Combine(ghsubdir, Path.GetFileName(fPath)));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static string CreateDumplogZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "dumplogs-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.DumplogDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateSavedGamesZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "savedgames-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.SavedGameSharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.SaveDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateReplayZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, GHConstants.ReplayAllSharedZipFileNamePrefix + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.ReplaySharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.ReplayDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        if (!string.IsNullOrWhiteSpace(fPath))
                        {
                            FileInfo fi = new FileInfo(fPath);
                            if (!string.IsNullOrWhiteSpace(fi.Name))
                            {
                                if (!fi.Name.StartsWith(GHConstants.ReplaySharedZipFileNamePrefix))
                                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static void ClearAllFilesInMainDirectory()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                file.Delete();
            }
        }

        public static void ClearCoreFiles()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                bool found = false;
                foreach (string txtfile in GHApp.TxtFilesList)
                {
                    if (file.Name == txtfile)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    foreach (string binfile in GHApp.BinFilesList)
                    {
                        if (file.Name == binfile)
                        {
                            found = true;
                            break;
                        }
                    }
                }
                if (found)
                {
                    if (file.Name != "logfile" && file.Name != "xlogfile" && file.Name != "record" && file.Name != "defaults.gnh")
                        file.Delete();
                }
            }
        }

        public static void ClearTopScores()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name == "logfile" || file.Name == "xlogfile")
                    file.Delete();
            }
        }

        public static void ClearSavedGames()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SaveDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    file.Delete();
                }
            }
        }

        public static void ClearDumplogs()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.DumplogDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearSnapshots()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearAiFiles()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.AiDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearAiFilesFromSnapshot()
        {
            string filesdir = GHApp.GHPath;
            /* AI files that a sysconf pointing at the snapshot directory leaves there; the rest of that directory belongs to SnapshotPage */
            string snapshotdirpath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(snapshotdirpath))
            {
                DirectoryInfo disnap = new DirectoryInfo(snapshotdirpath);
                foreach (FileInfo file in disnap.GetFiles())
                {
                    if (!file.Name.EndsWith(AiSnapshotHtmlSuffix, StringComparison.OrdinalIgnoreCase)
                        && !file.Name.EndsWith(AiSnapshotNativeTextSuffix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        private const string AiSnapshotHtmlSuffix = ".ai.html";
        private const string AiSnapshotNativeTextSuffix = ".ai.txt"; /* AIFILE in sysconf */

        public static void ClearBones()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name.Length > 4 && file.Name.Substring(0, 4) == "bon-")
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ResetAcquiredFiles()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            bool resetfiles = Preferences.Get("ResetExternalFiles", true);
            if (resetfiles)
            {
                foreach (SecretsFile sf in GHApp.CurrentSettings.files)
                {
                    if (resetfiles)
                    {
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory);
                        string sfile = Path.Combine(sdir, sf.name);
                        if (File.Exists(sfile))
                        {
                            FileInfo file = new FileInfo(sfile);
                            file.Delete();
                        }
                        try
                        {
                            if (Preferences.ContainsKey("Verify_" + sf.id + "_Version"))
                                Preferences.Remove("Verify_" + sf.id + "_Version");
                            if (Preferences.ContainsKey("Verify_" + sf.id + "_LastWriteTime"))
                                Preferences.Remove("Verify_" + sf.id + "_LastWriteTime");
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                    }
                }
                Preferences.Set("ResetExternalFiles", false);
            }
        }

        public static void InitializeGC()
        {
            try
            {
//#if WINDOWS
//                System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
//#endif
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("InitializeGC: " + ex.Message);
            }
#if GNH_MAUI
            /* GC.GetConfigurationVariables requires .NET 8 or newer, so this is MAUI only;
               the legacy Xamarin.Forms build targets netstandard2.0. */
            try
            {
                /* Log the effective (post-clamp) GC configuration, so that a mis-encoded
                   nursery setting is visible on device rather than merely intended.
                   DOTNET_* environment values are parsed as hexadecimal, the System.GC.*
                   runtimeconfig knobs as decimal. Configurations with a NULL public key,
                   gen0size among them, are not reported here; see gcconfig.h. */
                foreach (KeyValuePair<string, object> cfg in GC.GetConfigurationVariables())
                {
                    if (cfg.Key.StartsWith("GCGen0") || cfg.Key == "GCHeapHardLimit"
                        || cfg.Key == "GCSegmentSize")
                    {
                        GHApp.MaybeWriteGHLog("GC config: " + cfg.Key + " = " + cfg.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("InitializeGC: " + ex.Message);
            }
#endif
        }

        public static void CollectGarbageAtStart()
        {
            GHApp.AddSentryBreadcrumb("CollectGarbageAtStart", GHConstants.SentryGnollHackGeneralCategoryName);

            FrameTimeProfiler.MarkGcBefore();
            long start = Stopwatch.GetTimestamp();
            GC.Collect();
            long afterCollect = Stopwatch.GetTimestamp();
            GC.WaitForPendingFinalizers();
            long afterFinalizers = Stopwatch.GetTimestamp();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
            NoteForcedCollection("CollectGarbageAtStart", null);
            MaybeReportLongForcedCollection("CollectGarbageAtStart", start, afterCollect, afterFinalizers);
        }

        public static void CollectGarbage([CallerMemberName] string caller = null)
        {
            GHApp.AddSentryBreadcrumb("CollectGarbage", GHConstants.SentryGnollHackGeneralCategoryName);

            FrameTimeProfiler.MarkGcBefore();
            long start = Stopwatch.GetTimestamp();
            GC.Collect();
            long afterCollect = Stopwatch.GetTimestamp();
            GC.WaitForPendingFinalizers();
            long afterFinalizers = Stopwatch.GetTimestamp();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
            NoteForcedCollection("CollectGarbage", caller);
            MaybeReportLongForcedCollection("CollectGarbage", start, afterCollect, afterFinalizers);
        }

        /* The bridge round of the first collection is included: the second collection waits for it */
        private static void MaybeReportLongForcedCollection(string name, long startTimestamp, long afterCollectTimestamp, long afterFinalizersTimestamp)
        {
            long endTimestamp = Stopwatch.GetTimestamp();
            long elapsedMs = (endTimestamp - startTimestamp) * 1000L / Stopwatch.Frequency;
            if (elapsedMs >= GHConstants.LongForcedCollectionMilliseconds)
            {
                long collectMs = (afterCollectTimestamp - startTimestamp) * 1000L / Stopwatch.Frequency;
                long finalizersMs = (afterFinalizersTimestamp - afterCollectTimestamp) * 1000L / Stopwatch.Frequency;
                long secondCollectMs = (endTimestamp - afterFinalizersTimestamp) * 1000L / Stopwatch.Frequency;
                GHApp.AddSentryBreadcrumb(name + " took " + elapsedMs + " ms (collect " + collectMs + ", finalizers "
                    + finalizersMs + ", collect " + secondCollectMs + ")", GHConstants.SentryGnollHackGeneralCategoryName);
            }
        }

        /* The last forced collection: what ran, its caller, and when it returned */
        private sealed class ForcedCollectionNote
        {
            public readonly string Site;
            public readonly long Timestamp;

            public ForcedCollectionNote(string site, long timestamp)
            {
                Site = site;
                Timestamp = timestamp;
            }
        }

        private static ForcedCollectionNote _lastForcedCollection = null;

        private static void NoteForcedCollection(string kind, string caller)
        {
            Volatile.Write(ref _lastForcedCollection, new ForcedCollectionNote(
                string.IsNullOrEmpty(caller) ? kind : kind + " from " + caller, Stopwatch.GetTimestamp()));
        }

        /* False when no collection has been forced in this process */
        public static bool TryGetLastForcedCollection(out string site, out long millisecondsAgo)
        {
            ForcedCollectionNote note = Volatile.Read(ref _lastForcedCollection);
            if (note == null)
            {
                site = null;
                millisecondsAgo = -1L;
                return false;
            }
            site = note.Site;
            millisecondsAgo = (Stopwatch.GetTimestamp() - note.Timestamp) * 1000L / Stopwatch.Frequency;
            return true;
        }

        public static void CollectNursery([CallerMemberName] string caller = null)
        {
            FrameTimeProfiler.MarkGcBefore();
            GC.Collect(0);
            FrameTimeProfiler.MarkGcAfter();
            NoteForcedCollection("CollectNursery", caller);
        }

        public static void CollectGarbageNonBlocking([CallerMemberName] string caller = null)
        {
            FrameTimeProfiler.MarkGcBefore();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
            NoteForcedCollection("CollectGarbageNonBlocking", caller);
        }

        public static void CollectGarbagePlatformDependent([CallerMemberName] string caller = null)
        {
            /* Not on Android: every collection there runs a GC-bridge round that holds each Java-to-.NET entry,
               the UI thread's included, until it ends (KI-RUNTIME-0002). A replay keeps them with
               ReplayCollectionMode All, for performance comparisons. */
            if (GHApp.IsAndroid && !(GHApp.ReplayCollectionMode == GHReplayCollectionMode.All
                && (GHApp.CurrentGHGame?.PlayingReplay ?? false)))
                return;

            /* Full collections seem to be necessary on Windows to reduce stuttering after closing grids; Android full collections are too long; and iOS really does not either, so just collecting the nursery is fine there */
            //if (IsWindows)
            //    CollectGarbage();
            //else
                CollectNursery(caller);
        }

        private const string _tapWord = "tap";
        private const string _TapWord = "Tap";
        private const string _clickWord = "click";
        private const string _ClickWord = "Click";
        public static string GetClickTapWord(bool isCapitalized, bool isIng)
        {
            if (GHApp.IsDesktop)
                return (isCapitalized ? _ClickWord : _clickWord) + (isIng ? "ing" : "");
            else
                return (isCapitalized ? _TapWord : _tapWord) + (isIng ? "ping" : "");
        }

        public static void PlayMainScreenMusic()
        {
            try
            {
                int res = GHApp.FmodService != null ? GHApp.FmodService.PlayUIMusic(GHConstants.IntroGHSound, GHConstants.IntroEventPath, GHConstants.IntroBankId, GHConstants.IntroMusicVolume, 1.0f) : 1;
                if (res == 0) /* RESULT.OK; FMOD refuses the call while the mixer is suspended */
                    GHApp.MainScreenMusicStarted = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Playing main screen music failed: " + ex.Message);
            }
        }

        public static void PlayButtonClickedSound()
        {
            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayButtonClickSound));
            else
                PlayButtonClickedSoundCore();
        }

        public static void PlayButtonClickedSoundCore()
        {
            if (GHApp.FmodService != null)
            {
                try
                {
                    GHApp.FmodService.PlayUISound(GHConstants.ButtonClickGHSound, GHConstants.ButtonClickEventPath, GHConstants.ButtonClickBankId, GHConstants.ButtonClickVolume, 1.0f);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }

            }
        }

        private static Stream GetStreamFromFile(string filename)
        {
            var assembly = typeof(App).GetTypeInfo().Assembly;
            var stream = assembly.GetManifestResourceStream(GHApp.AppResourceName + "." + filename);

            return stream;
        }

        public static void PlayMenuSelectSound()
        {
            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayMenuSelectSound));
            else
                PlayMenuSelectSoundCore();
        }

        public static void PlayMenuSelectSoundCore()
        {
            if (GHApp.FmodService != null)
            {
                GHApp.FmodService.PlayUISound(GHConstants.MenuSelectGHSound, GHConstants.MenuSelectEventPath, GHConstants.MenuSelectBankId, GHConstants.MenuSelectVolume, 1.0f);
            }
        }

        /* The radial menu's highlight tick: Button Down at a reduced volume */
        public static void PlayRadialHighlightSound()
        {
            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayRadialTickSound));
            else
                PlayRadialHighlightSoundCore();
        }

        public static void PlayRadialHighlightSoundCore()
        {
            if (GHApp.FmodService != null)
            {
                try
                {
                    GHApp.FmodService.PlayUISound(GHConstants.ButtonClickGHSound, GHConstants.ButtonClickEventPath, GHConstants.ButtonClickBankId, GHConstants.RadialMenuHighlightVolume, 1.0f);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static void SetWindowFocus()
        {
#if WINDOWS
            if (Microsoft.Maui.Controls.Application.Current?.Windows?.Count > 0)
            {
                GHApp.WindowFocused = WindowFocusHelper.IsAppWindowFocused(Microsoft.Maui.Controls.Application.Current?.Windows[0]);
            }
#endif
        }

        public static string GetPortVersionString()
        {
            string str;
#if GNH_MAUI
            Version ver = AppInfo.Current.Version;
            str = (ver?.Major.ToString() ?? "?") + "." + (ver?.Minor.ToString() ?? "?");
#else
            str = VersionTracking.CurrentVersion;
#endif
            return str != null ? str : "?";
        }

        public static string GetPortBuildString()
        {
            string str;
#if GNH_MAUI
#if WINDOWS
            str = AppInfo.Current.Version.Build.ToString();
#else
            str = AppInfo.Current.BuildString;
#endif
#else
            str = VersionTracking.CurrentBuild;
#endif
            return str != null ? str : "?";
        }

        public static async Task<bool> CreateCrashReport(Page page)
        {
            await AppUtils.CheckAndRequestWritePermission(page);
            await AppUtils.CheckAndRequestReadPermission(page);
            string archive_file = "";
            try
            {
                archive_file = await Task.Run(() => AppUtils.CreateGameZipArchive());
            }
            catch (Exception ex)
            {
                await AppUtils.DisplayMessageBox(page, "Archive Creation Failure", "GnollHack failed to create a crash report archive: " + ex.Message, "OK");
                return false;
            }
            try
            {
                if (archive_file != "")
                    return await AppUtils.ShareFile(page, archive_file, "GnollHack Crash Report");
                else
                    return false;
            }
            catch (Exception ex)
            {
                await AppUtils.DisplayMessageBox(page, "Share File Failure", "GnollHack failed to share a crash report archive: " + ex.Message, "OK");
                return false;
            }
        }

        public static async Task DisplayMessageBox(Page page, string title, string message, string cancel)
        {
            if (page == null)
                return;

            if (page is IMessagePopupPage popupPage)
            {
                await popupPage.ShowMessagePopupAsync(title, message, cancel);
            }
            else if (page is MainPage mainPage)
            {
                mainPage.DisplayMessageBoxAlert(title, message, cancel);
            }
            else
            {
                GHApp.IsKeyboardHookEnabled = false;
#if GNH_MAUI
                await page.DisplayAlertAsync(title, message, cancel);
#else
                await page.DisplayAlert(title, message, cancel);
#endif
                GHApp.IsKeyboardHookEnabled = true;
            }
        }

        public static async Task<bool> DisplayMessageBox(Page page, string title, string message, string accept, string cancel)
        {
            bool res;
            if (page is IMessagePopupPage popupPage)
            {
                res = await popupPage.ShowMessagePopupAsync(title, message, accept, cancel);
            }
            else
            {
                GHApp.IsKeyboardHookEnabled = false;
#if GNH_MAUI
                res = await page.DisplayAlertAsync(title, message, accept, cancel);
#else
                res = await page.DisplayAlert(title, message, accept, cancel);
#endif
                GHApp.IsKeyboardHookEnabled = true;
            }
            return res;
        }

#if GNH_MAUI
        /* Note: var page = await GHApp.Navigation.PopModalAsync(); AppUtils.DisconnectIViewHandlers(page); is preferred to await GHApp.Navigation.PopModalAsync(); AppUtils.DisconnectIViewHandlers(this); since this ensures that the program does not crash if the wrong page is accidentally popped  */
        public static void DisconnectIViewHandlers(IView view)
        {
#if !WINDOWS
            try
            {
                view?.DisconnectHandlers();
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog(ex.Message);
            }
#endif
        }
#else
        public static void DisconnectIViewHandlers(Page view)
        {
            // Nothing
        }
#endif

        public static async Task<bool> ShareFile(Page page, string filename, string title)
        {
            if (!File.Exists(filename))
            {
                await AppUtils.DisplayMessageBox(page, "File Sharing Failure", "GnollHack cannot find file \'" + filename + "\'", "OK");
                return false;
            }

            string sharePath = filename;
            bool triedAndFailedCopying = false;
//#if IOS
//            /* iOS share sheet (NSItemProvider) may crash with a SIGABRT if the
//             * file is deep inside the app's Library sandbox directory.  Copying
//             * it to the cache directory first avoids the assertion failure in
//             * _NSIPCloneURLToTemporaryFolder. */
//            try
//            {
//                string cacheDir = FileSystem.CacheDirectory;
//                string tempFilename = Path.Combine(cacheDir, Path.GetFileName(filename));
//                File.Copy(filename, tempFilename, true);
//                sharePath = tempFilename;
//            }
//            catch (Exception ex)
//            {
//                Debug.WriteLine($"Failed to copy file to cache directory for sharing: {ex.Message}");
//                triedAndFailedCopying = true;
//                sharePath = filename;
//            }
//#endif

            try
            {
                await Share.RequestAsync(new ShareFileRequest
                {
                    Title = title,
                    File = new ShareFile(sharePath)
                });
            }
            catch (Exception ex)
            {
                string suffixText = triedAndFailedCopying ? " after failing to copy the file to cache directory" : "";
                await AppUtils.DisplayMessageBox(page, "File Sharing Failure", "GnollHack could not share file \'" + sharePath + "\'" + suffixText + ": " + ex.Message, "OK");
                return false;
            }
            return true;
        }

        /* A stream on a file FilePicker returned */
        public static Task<Stream> OpenPickedFileAsync(FileResult file)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0022): FileResult.OpenReadAsync throws on portable Essentials
            return Task.FromResult<Stream>(File.OpenRead(file.FullPath));
#else
            return file.OpenReadAsync();
#endif
        }

        public static async Task<PermissionStatus> CheckAndRequestWritePermission(Page page)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageWrite>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await AppUtils.DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file write permission to create a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageWrite>())
            {
                await AppUtils.DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file write permission to create a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageWrite>();

            return status;
#endif
        }
        public static async Task<PermissionStatus> CheckAndRequestReadPermission(Page page)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageRead>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await AppUtils.DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file read permission to work with a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageRead>())
            {
                await AppUtils.DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file read permission to work with a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageRead>();

            return status;
#endif
        }
    }
}
