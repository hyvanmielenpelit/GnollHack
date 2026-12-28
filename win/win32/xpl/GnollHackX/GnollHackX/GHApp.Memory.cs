using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#if WINDOWS
using Windows.System;
#elif ANDROID
using Android.Content;
#elif IOS
using Foundation;
#endif
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Memory: total and used memory, the low-memory policy, the check for a previous low-memory exit, and the
       platform memory warnings with the cache clearing and collections they start */
    public static partial class GHApp
    {
        /* True on Android devices with less than GHConstants.LowMemoryPolicyThresholdBytes of memory, or in Debug
           builds when the override file is in GHPath */
        public static bool LowMemoryPolicyActive { get; private set; }

        private static bool ComputeLowMemoryPolicy()
        {
            if (!IsAndroid)
                return false;
            if (TotalMemory > 0 && TotalMemory < GHConstants.LowMemoryPolicyThresholdBytes)
                return true;
            if (IsDebug)
            {
                try
                {
                    return File.Exists(Path.Combine(GHPath, GHConstants.LowMemoryPolicyOverrideFileName));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("ComputeLowMemoryPolicy: " + ex.Message);
                }
            }
            return false;
        }

        private static long _memUsage = 0;
        public static long MemoryUsageInBytes { get { return Interlocked.CompareExchange(ref _memUsage, 0L, 0L); } set { Interlocked.Exchange(ref _memUsage, value); } }

        /* Refreshes on the thread pool; no platform's provider needs the UI thread */
        public static void UpdateUsedMemory()
        {
            try
            {
                Task.Run(() => RefreshUsedMemory());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static void RefreshUsedMemory()
        {
            try
            {
                MemoryUsageInBytes = GetUsedMemoryInBytes();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static int _isCriticalClearCachesAndMemoryOk = 1;
        public static bool IsCriticalClearCachesAndMemoryOk { get { return Interlocked.CompareExchange(ref _isCriticalClearCachesAndMemoryOk, 0, 0) != 0; } set { Interlocked.Exchange(ref _isCriticalClearCachesAndMemoryOk, value ? 1 : 0); } }
        private static int _isCompleteClearCachesAndMemoryOk = 1;
        public static bool IsCompleteClearCachesAndMemoryOk { get { return Interlocked.CompareExchange(ref _isCompleteClearCachesAndMemoryOk, 0, 0) != 0; } set { Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, value ? 1 : 0); } }

        /* Memory warnings received at any level since startup */
        public static int MemoryPressureEventCount;

        /* Levels are coded (int)MemoryPressureLevel + 1; 0 means none received */
        private static int _lastMemoryPressureLevel = 0;
        private static long _lastMemoryPressureUtcTicks = 0L;
        private static int _highestMemoryPressureLevel = 0;
        public static int LastMemoryPressureLevel { get { return Interlocked.CompareExchange(ref _lastMemoryPressureLevel, 0, 0); } }
        public static long LastMemoryPressureUtcTicks { get { return Interlocked.Read(ref _lastMemoryPressureUtcTicks); } }
        /* Background excluded, since it arrives only after the app has left the foreground */
        public static int HighestMemoryPressureLevel { get { return Interlocked.CompareExchange(ref _highestMemoryPressureLevel, 0, 0); } }
        public static event Action<MemoryPressureLevel> MemoryPressureReceived;

        /* Off the UI thread, once per process, from MainPage's first appearance */
        public static LowMemoryExitNoticeKind CheckPreviousLowMemoryExit()
        {
            try
            {
                if (!CrashInfoWarnings)
                    return LowMemoryExitNoticeKind.None;
                GHPreviousProcessExit exit = PlatformService?.GetPreviousProcessExit();
                if (exit == null)
                    return LowMemoryExitNoticeKind.None;
                if (IsDebug && File.Exists(Path.Combine(GHPath, GHConstants.LowMemoryExitNoticeOverrideFileName)))
                    exit.Reason = GHLowMemoryExitNotice.ReasonLowMemory;
                long lastShown = Preferences.Get("LowMemoryExitNoticeTimestamp", 0L);
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                bool firstLaunchOfThisBuild = VersionTracking.IsFirstLaunchForCurrentBuild;
                LowMemoryExitNoticeKind kind = GHLowMemoryExitNotice.Classify(exit, PreviousSessionEndedSuspended,
                    firstLaunchOfThisBuild, lastShown, now);
                /* On a build's first launch the exit is marked seen as well, so that it cannot come back on a
                   later launch whose own previous process died without an exit record, such as on power loss */
                if (kind != LowMemoryExitNoticeKind.None || (firstLaunchOfThisBuild && exit.TimestampUnixMs > lastShown))
                    Preferences.Set("LowMemoryExitNoticeTimestamp", exit.TimestampUnixMs);
                if (kind != LowMemoryExitNoticeKind.None)
                    AddSentryBreadcrumb("Previous session ended for lack of memory: " + kind, GHConstants.SentryGnollHackGeneralCategoryName);
                return kind;
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("CheckPreviousLowMemoryExit: " + ex.Message);
                return LowMemoryExitNoticeKind.None;
            }
        }

        private static void HandleMemoryWarning(MemoryPressureLevel level)
        {
            Interlocked.Increment(ref MemoryPressureEventCount);
            int codedLevel = (int)level + 1;
            Interlocked.Exchange(ref _lastMemoryPressureLevel, codedLevel);
            Interlocked.Exchange(ref _lastMemoryPressureUtcTicks, DateTime.UtcNow.Ticks);
            if (level != MemoryPressureLevel.Background)
            {
                int highest = Interlocked.CompareExchange(ref _highestMemoryPressureLevel, 0, 0);
                while (codedLevel > highest)
                {
                    int previous = Interlocked.CompareExchange(ref _highestMemoryPressureLevel, codedLevel, highest);
                    if (previous == highest)
                        break;
                    highest = previous;
                }
            }

            /* Raised before the collection below starts, so that a listener's work is not queued behind it */
            Action<MemoryPressureLevel> handler = MemoryPressureReceived;
            if (handler != null)
            {
                try
                {
                    handler(level);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("MemoryPressureReceived: " + ex.Message);
                }
            }

            switch (level)
            {
                case MemoryPressureLevel.Low:
                case MemoryPressureLevel.Medium:
                    break;
                case MemoryPressureLevel.Critical:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCriticalClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
                case MemoryPressureLevel.Background:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        /* Written before the collection starts, so that it survives a freeze or a kill during it */
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CollectGarbageForMemoryPressure(true); /* Due to backgrounding must be done first */
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
                case MemoryPressureLevel.Complete:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        /* Written before the collection starts, so that it survives a freeze or a kill during it */
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CollectGarbageForMemoryPressure(true); /* Do this already here too, as we may not be able to wait until after clearing caches */
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
            }
        }

        public static long GetUsedManagedMemoryInBytes()
        {
            try
            {
                return GC.GetTotalMemory(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return -1;
            }
        }

        public static long GetUsedMemoryInBytes()
        {
            try
            {
#if IOS
                ulong mem = _platformService?.GetUsedMemoryInBytes() ?? 0;
                if (mem > 0)
                    return (long)mem;
                return -1;
#else
                var process = Process.GetCurrentProcess();
                return process?.WorkingSet64 ?? -1;
#endif
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return -1;
            }
        }

#if GNH_MAUI && IOS
        [System.Runtime.InteropServices.DllImport("/usr/lib/libSystem.dylib")]
        private static extern UIntPtr os_proc_available_memory();
#endif

        /* Bytes the process can still allocate before iOS terminates it; -1 on other platforms or when unknown */
        public static long GetProcessAvailableMemoryInBytes()
        {
#if GNH_MAUI && IOS
            try
            {
                ulong available = os_proc_available_memory().ToUInt64();
                return available > 0 ? (long)available : -1;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
            return -1;
        }

        private static string FormatMegabytesOrNotAvailable(long bytes)
        {
            return bytes >= 0 ? (bytes / (1024L * 1024L)) + " MB" : "n/a";
        }

        /* Main thread, when the loading screen is told to hide and before the map canvas starts drawing */
        public static void ReportGameStartMemory()
        {
            try
            {
                string mapSurface = GetMapSurfaceForDiagnostics();
                MaybeWriteGHLog("Game start memory: used " + FormatMegabytesOrNotAvailable(GetUsedMemoryInBytes())
                    + ", available " + FormatMegabytesOrNotAvailable(GetProcessAvailableMemoryInBytes())
                    + ", tile sheets " + FormatMegabytesOrNotAvailable(TileSheetBytes)
                    + ", map " + mapSurface
                    + ", GPU cache " + GetGPUCacheLevelText(PrimaryGPUCacheLimit)
                    + " (limit " + GetMapGPUCacheLimitText(mapSurface) + "), max texture " + GetMapGPUMaxTextureText(mapSurface),
                    true, GHConstants.SentryGnollHackGeneralCategoryName);
                PublishGPUDiagnosticTags();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            ReportAddressSpace("game start");
        }

        /* Any thread but a paint thread. MAUI iOS only: elsewhere the address space does not run out. */
        public static void ReportAddressSpace(string moment)
        {
#if GNH_MAUI && IOS
            try
            {
                long start = Stopwatch.GetTimestamp();
                GHAddressSpaceInfo info;
                if (!GnollHackM.PlatformService.TryGetAddressSpaceInfo(out info))
                {
                    MaybeWriteGHLog("Address space (" + moment + "): not available", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }
                long elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000L / Stopwatch.Frequency;
                MaybeWriteGHLog(info.ToLogText(moment, elapsedMs), true, GHConstants.SentryGnollHackGeneralCategoryName);
                SetSentryTag(GHConstants.SentryTagAddressSpaceLimit, info.GetLimitText());
                SetSentryTag(GHConstants.SentryTagAddressSpaceLargestGap, info.GetLargestFreeBucket());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        public static void LogMemory(string tag = "")
        {
            if (LowLevelLogging)
            {
                try
                {
                    var managed = GC.GetTotalMemory(false);
                    var total = GetUsedMemoryInBytes();
                    MaybeWriteLowLevelGHLog(tag);
                    MaybeWriteLowLevelGHLog((total >= 0 ? $"Total: {total / (1024 * 1024)} MB, " : "") +
                                      $"Managed: {managed / (1024 * 1024)} MB");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static ulong TotalMemory { get; private set; }

        private static int _memoryPressureCollectionRunning = 0;

        /* Runs a collection requested by a memory warning on the thread pool, so that the UI thread neither
           runs it nor waits for finalizers. While the app is suspended, a full request is reduced to one
           collection without the finalizer wait. On Android a request is dropped unless the app is
           suspended: the collection's GC-bridge round would hold the UI thread (KI-RUNTIME-0002). One runs
           at a time; a request made while one runs, or found while a save is under way, is dropped. Logs
           only on the thread pool: the map paint calls this. */
        public static void CollectGarbageForMemoryPressure(bool full)
        {
            if (Interlocked.Exchange(ref _memoryPressureCollectionRunning, 1) != 0)
            {
                Task.Run(() => MaybeWriteGHLog("Memory pressure collection skipped: another is running", true, GHConstants.SentryGnollHackGeneralCategoryName));
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    if (SavingGame)
                    {
                        MaybeWriteGHLog("Memory pressure collection skipped: saving", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        return;
                    }
                    bool suspended = IsSuspended;
                    if (IsAndroid && !suspended)
                    {
                        MaybeWriteGHLog("Memory pressure collection skipped: foreground on Android", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        return;
                    }
                    bool runFull = full && !suspended;
                    long start = Stopwatch.GetTimestamp();
                    if (runFull)
                        AppUtils.CollectGarbage();
                    else
                        AppUtils.CollectGarbageNonBlocking();
                    long elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000L / Stopwatch.Frequency;
                    MaybeWriteGHLog("Memory pressure collection (" + (runFull ? "full" : "single") + (suspended ? ", suspended" : "") + ") took " + elapsedMs + " ms", true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _memoryPressureCollectionRunning, 0);
                }
            });
        }

#if ANDROID
        class TrimCallbacks : Java.Lang.Object, IComponentCallbacks2
        {
            public void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
            {
            }

            public void OnLowMemory()
            {
                HandleMemoryWarning(MemoryPressureLevel.Complete);
            }

            public void OnTrimMemory(TrimMemory level)
            {
                var mapped = level switch
                {
                    >= TrimMemory.Complete => MemoryPressureLevel.Complete,
                    >= TrimMemory.Background => MemoryPressureLevel.Background,
                    >= TrimMemory.UiHidden => MemoryPressureLevel.Low,
                    >= TrimMemory.RunningCritical => MemoryPressureLevel.Critical,
                    >= TrimMemory.RunningLow => MemoryPressureLevel.Medium,
                    >= TrimMemory.RunningModerate => MemoryPressureLevel.Low,
                    _ => MemoryPressureLevel.Low
                };

                HandleMemoryWarning(mapped);
            }
        }

        static TrimCallbacks _memoryWarningCallbacks = null;
#elif IOS
        static NSObject _memoryObserver = null;
#endif

        static void InitializeMemoryWarnings()
        {
            try
            {
#if ANDROID
                var app = Android.App.Application.Context as Android.App.Application;
                _memoryWarningCallbacks = new TrimCallbacks();
                app?.RegisterComponentCallbacks(_memoryWarningCallbacks);
#elif IOS
                _memoryObserver = NSNotificationCenter.DefaultCenter.AddObserver(
                    UIKit.UIApplication.DidReceiveMemoryWarningNotification,
                    _ => HandleMemoryWarning(MemoryPressureLevel.Complete));
#elif WINDOWS
                //Does not seem to be supported
                //MemoryManager.AppMemoryUsageIncreased += OnMemoryUsageIncreased;
#endif

                MaybeWriteGHLog("InitializeMemoryWarnings successful");
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("InitializeMemoryWarnings failed: " + ex.Message);
            }
        }

        public static void ShutDownMemoryWarnings()
        {
            try
            {
#if ANDROID
                if (_memoryWarningCallbacks != null)
                {
                    var app = Android.App.Application.Context as Android.App.Application;
                    app?.UnregisterComponentCallbacks(_memoryWarningCallbacks);
                    _memoryWarningCallbacks = null;
                }
#elif IOS
                if (_memoryObserver != null)
                {
                    NSNotificationCenter.DefaultCenter.RemoveObserver(_memoryObserver);
                    _memoryObserver.Dispose();
                    _memoryObserver = null;
                }
#elif WINDOWS
                //Does not seem to be supported
                //MemoryManager.AppMemoryUsageLimitChanging -= OnMemoryUsageIncreased;
#endif

                MaybeWriteGHLog("ShutDownMemoryWarnings successful");
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("ShutDownMemoryWarnings failed: " + ex.Message);
            }
        }

#if WINDOWS
        private static void OnMemoryUsageIncreased(object sender, object e)
        {
            var level = MemoryManager.AppMemoryUsageLevel switch
            {
                AppMemoryUsageLevel.Low => MemoryPressureLevel.Low,
                AppMemoryUsageLevel.Medium => MemoryPressureLevel.Medium,
                AppMemoryUsageLevel.High => MemoryPressureLevel.Critical,
                AppMemoryUsageLevel.OverLimit => MemoryPressureLevel.Complete,
                _ => MemoryPressureLevel.Low
            };

            HandleMemoryWarning(level);
        }
#endif

        private static long _freeDiskSpaceInBytes = 0L;
        public static ulong FreeDiskSpaceInBytes { get { return (ulong)Interlocked.CompareExchange(ref _freeDiskSpaceInBytes, 0L, 0L); } set { Interlocked.Exchange(ref _freeDiskSpaceInBytes, (long)value); } }
        /* Refreshes on the thread pool; no platform's provider needs the UI thread */
        public static void UpdateFreeDiskSpace()
        {
            try
            {
                Task.Run(() => RefreshFreeDiskSpace());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static void RefreshFreeDiskSpace()
        {
            try
            {
                FreeDiskSpaceInBytes = PlatformService?.GetDeviceFreeDiskSpaceInBytes() ?? 0;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static int _resourceWarningPending = 0;

        /* Any thread; the notice stays pending until a page can show it */
        public static void ShowResourceWarningNotice()
        {
            Interlocked.Exchange(ref _resourceWarningPending, 1);
            TryShowPendingResourceWarning();
        }

        /* Any thread. Shows a pending notice on the main page, or on the game page outside a game or at a heavy
           diagnostics spot, while that page is on top. */
        public static void TryShowPendingResourceWarning(bool atGoodSpot = false)
        {
            if (Interlocked.CompareExchange(ref _resourceWarningPending, 0, 0) == 0)
                return;
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        if (Interlocked.CompareExchange(ref _resourceWarningPending, 0, 0) == 0)
                            return;
                        Page topPage = PageFromTopOfModalNavigationStack();
                        GamePage gamePage = CurrentGamePage;
                        MainPage mainPage = CurrentMainPage;
                        bool shown = false;
                        if (gamePage != null)
                        {
                            if (ReferenceEquals(topPage, gamePage) && (atGoodSpot || !IsInGameForDiagnostics))
                                shown = gamePage.ShowResourceWarningPopup();
                        }
                        else if (topPage == null && mainPage != null)
                        {
                            shown = mainPage.ShowResourceWarningPopup();
                        }
                        if (shown)
                            Interlocked.Exchange(ref _resourceWarningPending, 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }
    }

    public enum MemoryPressureLevel
    {
        /// <summary>
        /// Mild pressure – free caches if convenient.
        /// </summary>
        Low,

        /// <summary>
        /// Significant pressure – release non-essential resources.
        /// </summary>
        Medium,

        /// <summary>
        /// Critical – release everything possible immediately
        /// </summary>
        Critical,

        /// <summary>
        /// Background
        /// </summary>
        Background,

        /// <summary>
        /// Imminent termination likely.
        /// </summary>
        Complete
    }
}
