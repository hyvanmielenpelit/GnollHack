#if SENTRY
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using GnollHackX;

namespace GnollHackM;

// WORKAROUND(WA-SENTRY-0010): Sentry's Android ANR events omit the ApplicationExitInfo description
/* Reports the ANR exits and the other foreground process deaths that Android recorded since the last
   report, each as a Sentry message. The ANR messages carry the exit description and trace header that
   Sentry's own ANR event lacks, and a summary of the trace's native frames. */
public static class AndroidExitInfoReporter
{
    private const string LastReportedTimestampKey = "AndroidExitInfoLastReportedAnrTimestamp";
    private const string LastReportedExitTimestampKey = "AndroidExitInfoLastReportedExitTimestamp";
    /* When this device first ran a build that marks CloseApplication exits */
    private const string CloseMarkerSinceTimestampKey = "AndroidExitInfoCloseMarkerSinceTimestamp";
    /* Set as the process state summary just before CloseApplication kills the process */
    private const string CloseApplicationStateSummary = "gnh-close-application";
    /* When CloseApplication last ran; matches its exit when Android refused the marker */
    private const string CloseRequestedTimestampKey = "AndroidExitInfoCloseRequestedTimestamp";
    private const long CloseRequestedMatchMilliseconds = 10L * 1000L;
    /* The releases this installation has run, with their install times; see GHExitReport */
    private const string ReleaseHistoryKey = "AndroidExitInfoReleaseHistory";

    /* ApplicationExitInfo.REASON_* values; a reason not named here is reported by number */
    private const int ReasonExitSelf = 1;
    private const int ReasonSignaled = 2;
    private const int ReasonLowMemory = 3;
    private const int ReasonCrash = 4;
    private const int ReasonCrashNative = 5;
    private const int ReasonAnr = 6;
    private const int ReasonInitializationFailure = 7;
    private const int ReasonPermissionChange = 8;
    private const int ReasonExcessiveResourceUsage = 9;
    private const int ReasonUserRequested = 10;
    private const int ReasonUserStopped = 11;
    private const int ReasonDependencyDied = 12;
    private const int ReasonOther = 13;
    private const int ReasonFreezer = 14;
    private const int ReasonPackageStateChange = 15;
    private const int ReasonPackageUpdated = 16;
    private const int SignalKill = 9;
    private const long FirstRunLookbackMilliseconds = 7L * 24L * 60L * 60L * 1000L;
    private const int MaxExitInfosRead = 16;
    private const int MaxReportsPerLaunch = 5;
    /* The header before the thread dump can run to dozens of lines; reading stops at the dump line */
    private const int MaxTraceHeaderLines = 1000;
    /* Thread dump lines parsed after the header; GHAnrTraceSummary keeps only capped summaries */
    private const int MaxTraceLines = 50000;
    private const int MaxExtraLength = 1000;
    private const int MaxTraceExtraLength = 8000;
    private const int MaxDescriptionKeyLength = 64;
    /* "<mode>|<unix ms>", written by AndroidAnrCalibration just before it blocks the UI thread */
    private const string AnrCalibrationKey = "AndroidExitInfoAnrCalibration";
    private const long AnrCalibrationMatchMilliseconds = 120L * 1000L;
    private const long AnrCalibrationMaxAgeMilliseconds = 24L * 60L * 60L * 1000L;

    private static int _started = 0;
    private static readonly object _anrCalibrationLock = new object();

    /* Serializes the snapshot writes with the close marker, so that no snapshot replaces the marker */
    private static readonly object _stateSummaryLock = new object();
    private static bool _closeMarked = false;
    private static bool _stateSummaryFailed = false;
    private static ActivityManager _stateSummaryActivityManager = null;

    /* What one reporting run needs to tell which build an exit record belongs to */
    private sealed class BuildSource
    {
        public string History;
        public long InstalledTimestamp;
        public string CurrentRelease;
        public long Now;
    }

    public static void StartReporting(Context context)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            return;
        if (context == null)
            return;

        Context appContext = context.ApplicationContext ?? context;
        Task.Run(() =>
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
                ReportNewExitInfos(appContext);
        });
    }

    /* Called on the UI thread just before CloseApplication ends the process, so that exit is not reported */
    public static void MarkCloseApplication()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30))
            return;
        lock (_stateSummaryLock)
        {
            _closeMarked = true;
            try
            {
                Preferences.Set(CloseRequestedTimestampKey, Java.Lang.JavaSystem.CurrentTimeMillis());
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("AndroidExitInfoReporter close time: " + ex.Message);
            }
            try
            {
                ActivityManager activityManager = Android.App.Application.Context.GetSystemService(Context.ActivityService) as ActivityManager;
                activityManager?.SetProcessStateSummary(Encoding.ASCII.GetBytes(CloseApplicationStateSummary));
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("AndroidExitInfoReporter mark: " + ex.Message);
            }
        }
    }

    /* Called on the UI thread just before AndroidAnrCalibration blocks it; the next launch tags the ANR */
    public static void MarkAnrCalibration(string mode)
    {
        lock (_anrCalibrationLock)
        {
            try
            {
                Preferences.Set(AnrCalibrationKey, mode + "|" + Java.Lang.JavaSystem.CurrentTimeMillis().ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("AndroidExitInfoReporter calibration mark: " + ex.Message);
            }
        }
    }

    /* Android may throttle the call and throw on excessive use, so the first failure ends the writes
       for this process and leaves the close marker its own call */
    [SupportedOSPlatform("android30.0")]
    public static void WriteStateSummary(string summary)
    {
        if (summary == null)
            return;
        lock (_stateSummaryLock)
        {
            if (_closeMarked || _stateSummaryFailed)
                return;
            try
            {
                if (_stateSummaryActivityManager == null)
                    _stateSummaryActivityManager = Android.App.Application.Context.GetSystemService(Context.ActivityService) as ActivityManager;
                _stateSummaryActivityManager?.SetProcessStateSummary(Encoding.ASCII.GetBytes(summary));
            }
            catch (Exception ex)
            {
                _stateSummaryFailed = true;
                /* The sampler writes before GHApp.Initialize has run */
                if (GHStartupTimeline.Current.HasReached(GHStartupMilestone.AppReady))
                    GHApp.MaybeWriteGHLog("AndroidExitInfoReporter snapshot: " + ex.Message);
                else
                    System.Diagnostics.Debug.WriteLine("AndroidExitInfoReporter snapshot: " + ex.Message);
            }
        }
    }

    /* Exits recorded before this time come from builds that did not mark CloseApplication exits */
    private static long GetCloseMarkerSince()
    {
        long since = Preferences.Get(CloseMarkerSinceTimestampKey, 0L);
        if (since <= 0)
        {
            since = Java.Lang.JavaSystem.CurrentTimeMillis();
            Preferences.Set(CloseMarkerSinceTimestampKey, since);
        }
        return since;
    }

    [SupportedOSPlatform("android30.0")]
    private static void ReportNewExitInfos(Context context)
    {
        try
        {
            long closeMarkerSince = GetCloseMarkerSince();
            /* Before the Sentry check, so that the release history is kept with Sentry off */
            BuildSource source = ReadBuildSource(context);
            if (!SentrySdk.IsEnabled)
                return;

            ActivityManager activityManager = context.GetSystemService(Context.ActivityService) as ActivityManager;
            if (activityManager == null)
                return;

            IList<ApplicationExitInfo> exitInfos = activityManager.GetHistoricalProcessExitReasons(context.PackageName, 0, MaxExitInfosRead);
            if (exitInfos == null || exitInfos.Count == 0)
                return;

            try
            {
                ReportNewAnrs(exitInfos, source);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("AndroidExitInfoReporter: " + ex.Message);
            }

            try
            {
                ReportNewProcessDeaths(exitInfos, closeMarkerSince, source);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("AndroidExitInfoReporter deaths: " + ex.Message);
            }
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("AndroidExitInfoReporter: " + ex.Message);
        }
    }

    /* Records the running release in the history first; never throws */
    [SupportedOSPlatform("android30.0")]
    private static BuildSource ReadBuildSource(Context context)
    {
        BuildSource source = new BuildSource();
        try
        {
            source.Now = Java.Lang.JavaSystem.CurrentTimeMillis();
            source.InstalledTimestamp = ReadLastUpdateTime(context);
            source.CurrentRelease = GHSentryRelease.Get();
            string stored = Preferences.Get(ReleaseHistoryKey, (string)null);
            source.History = GHExitReport.RecordRelease(stored,
                source.InstalledTimestamp > 0 ? source.InstalledTimestamp : source.Now,
                source.CurrentRelease, AppInfo.Current.BuildString);
            if (!ReferenceEquals(source.History, stored))
                Preferences.Set(ReleaseHistoryKey, source.History);
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("AndroidExitInfoReporter build source: " + ex.Message);
        }
        return source;
    }

    /* When the installed package was installed or last updated, in Unix milliseconds; 0 when unknown */
    private static long ReadLastUpdateTime(Context context)
    {
        try
        {
            PackageManager packageManager = context?.PackageManager;
            string packageName = context?.PackageName;
            if (packageManager == null || string.IsNullOrEmpty(packageName))
                return 0L;
            PackageInfo info;
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                info = packageManager.GetPackageInfo(packageName, PackageManager.PackageInfoFlags.Of(0L));
            }
            else
            {
#pragma warning disable CS0618 // Type or member is obsolete
                info = packageManager.GetPackageInfo(packageName, 0);
#pragma warning restore CS0618 // Type or member is obsolete
            }
            return info != null ? info.LastUpdateTime : 0L;
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("AndroidExitInfoReporter update time: " + ex.Message);
            return 0L;
        }
    }

    /* The event that reports one exit record, under the release of the build that died when that is known */
    private static SentryEvent CreateExitEvent(string message, GHExitReportBuild build)
    {
        SentryEvent sentryEvent = new SentryEvent();
        sentryEvent.Message = message;
        sentryEvent.Level = SentryLevel.Warning;
        if (build != null && build.Release != null)
        {
            sentryEvent.Release = build.Release;
            if (build.Distribution != null)
                sentryEvent.Distribution = build.Distribution;
        }
        return sentryEvent;
    }

    private static void AttachBuild(Scope scope, string tagPrefix, GHExitReportBuild build, BuildSource source,
        long exitTimestamp)
    {
        scope.SetTag(tagPrefix + ".build",
            build != null && build.Tag != null ? build.Tag : GHExitReport.UnknownBuildTag);
        scope.SetTag(tagPrefix + ".reporter", GHExitReport.VersionOf(source?.CurrentRelease));
        long delay = source != null && source.Now > 0 ? source.Now - exitTimestamp : -1L;
        scope.SetTag(tagPrefix + ".report_delay", GHExitReport.ReportDelayBucket(delay));
    }

    private static GHExitReportBuild ResolveBuild(BuildSource source, long exitTimestamp)
    {
        if (source == null)
            return GHExitReport.ResolveBuild(null, exitTimestamp, 0L, null);
        return GHExitReport.ResolveBuild(source.History, exitTimestamp, source.InstalledTimestamp,
            source.CurrentRelease);
    }

    [SupportedOSPlatform("android30.0")]
    private static void ReportNewAnrs(IList<ApplicationExitInfo> exitInfos, BuildSource source)
    {
        long lastReported = Preferences.Get(LastReportedTimestampKey, 0L);
        long cutoff = lastReported > 0 ? lastReported : Java.Lang.JavaSystem.CurrentTimeMillis() - FirstRunLookbackMilliseconds;
        string calibrationValue;
        string calibrationMode;
        long calibrationTime;
        ReadAnrCalibration(out calibrationValue, out calibrationMode, out calibrationTime);
        List<ApplicationExitInfo> anrs = new List<ApplicationExitInfo>();
        foreach (ApplicationExitInfo exitInfo in exitInfos)
        {
            if (exitInfo != null && exitInfo.Reason == (int)ApplicationExitInfoReason.Anr && exitInfo.Timestamp > cutoff)
                anrs.Add(exitInfo);
        }
        if (anrs.Count == 0)
        {
            FinishAnrCalibration(calibrationValue, calibrationTime, false);
            return;
        }

        /* Oldest first; only the newest MaxReportsPerLaunch are sent */
        anrs.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        bool calibrationMatched = false;
        int i;
        for (i = Math.Max(0, anrs.Count - MaxReportsPerLaunch); i < anrs.Count; i++)
        {
            string calibration = null;
            if (calibrationMode != null && anrs[i].Timestamp >= calibrationTime
                && anrs[i].Timestamp - calibrationTime <= AnrCalibrationMatchMilliseconds)
            {
                calibration = calibrationMode;
                calibrationMatched = true;
            }
            ReportAnr(anrs[i], calibration, source);
        }
        Preferences.Set(LastReportedTimestampKey, anrs[anrs.Count - 1].Timestamp);
        FinishAnrCalibration(calibrationValue, calibrationTime, calibrationMatched);
    }

    /* A malformed marker is removed and reads as none */
    private static void ReadAnrCalibration(out string value, out string mode, out long markedAt)
    {
        value = null;
        mode = null;
        markedAt = 0;
        lock (_anrCalibrationLock)
        {
            string stored = Preferences.Get(AnrCalibrationKey, (string)null);
            if (string.IsNullOrEmpty(stored))
                return;
            int separator = stored.LastIndexOf('|');
            long parsed;
            if (separator <= 0
                || !long.TryParse(stored.Substring(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                Preferences.Remove(AnrCalibrationKey);
                return;
            }
            value = stored;
            mode = stored.Substring(0, separator);
            markedAt = parsed;
        }
    }

    /* Removes the marker once it has matched or grown stale, unless a newer calibration replaced it */
    private static void FinishAnrCalibration(string value, long markedAt, bool matched)
    {
        if (value == null)
            return;
        if (!matched && Java.Lang.JavaSystem.CurrentTimeMillis() - markedAt <= AnrCalibrationMaxAgeMilliseconds)
            return;
        lock (_anrCalibrationLock)
        {
            if (Preferences.Get(AnrCalibrationKey, (string)null) == value)
                Preferences.Remove(AnrCalibrationKey);
        }
    }

    // WORKAROUND(WA-SENTRY-0012): Sentry reports no Android process deaths other than native crashes and ANRs
    /* Reports each process death in the foreground or visible state that Android recorded since the
       last report, other than native crashes and ANRs, which Sentry reports itself, user and package
       actions, clean exits, CloseApplication, and SIGKILLs recorded before CloseApplication exits were
       marked */
    [SupportedOSPlatform("android30.0")]
    private static void ReportNewProcessDeaths(IList<ApplicationExitInfo> exitInfos, long closeMarkerSince,
        BuildSource source)
    {
        long lastReported = Preferences.Get(LastReportedExitTimestampKey, 0L);
        long cutoff = lastReported > 0 ? lastReported : Java.Lang.JavaSystem.CurrentTimeMillis() - FirstRunLookbackMilliseconds;
        List<ApplicationExitInfo> deaths = new List<ApplicationExitInfo>();
        foreach (ApplicationExitInfo exitInfo in exitInfos)
        {
            if (exitInfo != null && exitInfo.Timestamp > cutoff && IsReportedProcessDeath(exitInfo, closeMarkerSince))
                deaths.Add(exitInfo);
        }
        if (deaths.Count == 0)
            return;

        /* Oldest first; only the newest MaxReportsPerLaunch are sent */
        deaths.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        int i;
        for (i = Math.Max(0, deaths.Count - MaxReportsPerLaunch); i < deaths.Count; i++)
        {
            ReportProcessDeath(deaths[i], source);
        }
        Preferences.Set(LastReportedExitTimestampKey, deaths[deaths.Count - 1].Timestamp);
    }

    [SupportedOSPlatform("android30.0")]
    private static bool IsReportedProcessDeath(ApplicationExitInfo exitInfo, long closeMarkerSince)
    {
        switch (exitInfo.Reason)
        {
            /* Sentry's TombstoneIntegration reports native crashes with their stacks */
            case ReasonCrashNative:
            case ReasonAnr:
            case ReasonUserRequested:
            case ReasonUserStopped:
            case ReasonPermissionChange:
            case ReasonPackageStateChange:
            case ReasonPackageUpdated:
                return false;
            case ReasonExitSelf:
                if (exitInfo.Status == 0)
                    return false;
                break;
            default:
                break;
        }
        /* Before the marker, an exit through CloseApplication cannot be told from any other SIGKILL */
        if (exitInfo.Reason == ReasonSignaled && exitInfo.Status == SignalKill && exitInfo.Timestamp < closeMarkerSince)
            return false;
        if (exitInfo.Importance > (int)Importance.Visible)
            return false;
        byte[] summary = exitInfo.GetProcessStateSummary();
        if (summary != null && Encoding.ASCII.GetString(summary) == CloseApplicationStateSummary)
            return false;
        /* A close whose marker Android refused */
        if (exitInfo.Reason == ReasonSignaled && exitInfo.Status == SignalKill)
        {
            long closeRequested = Preferences.Get(CloseRequestedTimestampKey, 0L);
            if (closeRequested > 0 && exitInfo.Timestamp >= closeRequested
                && exitInfo.Timestamp - closeRequested <= CloseRequestedMatchMilliseconds)
                return false;
        }
        return true;
    }

    /* Parses the snapshot that AndroidMemorySampler left in the process state summary */
    [SupportedOSPlatform("android30.0")]
    private static void AttachStateSummary(Scope scope, ApplicationExitInfo exitInfo, string tagPrefix, string extraName)
    {
        byte[] bytes = exitInfo.GetProcessStateSummary();
        string text = bytes != null && bytes.Length > 0 ? Encoding.ASCII.GetString(bytes) : null;
        GHExitStateSummary summary;
        if (GHExitStateSummary.TryParse(text, out summary))
        {
            scope.SetTag(tagPrefix + ".in_game", GHExitStateSummary.GameStateName(summary.GameState));
            scope.SetTag(tagPrefix + ".memory_warning", GHExitStateSummary.MemoryWarningName(summary.MemoryWarningLevel));
            scope.SetTag(tagPrefix + ".snapshot", "yes");
            scope.SetTag(tagPrefix + ".gc_longest", GHExitStateSummary.GcLongestBucket(summary.GcNetLongestMs, summary.GcJavaLongestMs));
            if (summary.ForegroundState != -1)
                scope.SetTag(tagPrefix + ".lifecycle", GHExitStateSummary.ForegroundStateName(summary.ForegroundState));
            if (summary.BackgroundSaveState != -1)
                scope.SetTag(tagPrefix + ".save", GHExitStateSummary.BackgroundSaveName(summary.BackgroundSaveState));
            string startup = summary.StartupTagValue();
            if (startup != null)
                scope.SetTag(tagPrefix + ".startup", startup);
            scope.SetExtra(extraName, Shorten(summary.Describe(exitInfo.Timestamp / 1000)));
        }
        else
        {
            scope.SetTag(tagPrefix + ".snapshot", "no");
        }
        scope.SetTag("device.memory", GHExitStateSummary.MemoryBucket(GHApp.TotalMemory));
        scope.SetTag("low_memory_policy", GHApp.LowMemoryPolicyActive ? "yes" : "no");
    }

    [SupportedOSPlatform("android30.0")]
    private static void ReportProcessDeath(ApplicationExitInfo exitInfo, BuildSource source)
    {
        string reason = ReasonName(exitInfo.Reason);
        string status = exitInfo.Status.ToString(CultureInfo.InvariantCulture);
        string importance = exitInfo.Importance.ToString(CultureInfo.InvariantCulture);
        string exitTime = DateTimeOffset.FromUnixTimeMilliseconds(exitInfo.Timestamp).UtcDateTime
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        string descriptionKey = DescriptionKey(exitInfo.Description);
        /* A signal's number separates kills (9) from faults (6, 11), and the description key (AOSP's subreason
           bracket and the killer's first word, or the first word) separates the vendor and Sentry reasons behind
           REASON_OTHER, so each gets its own issue */
        string issueKey;
        if (exitInfo.Reason == ReasonSignaled)
            issueKey = reason + " " + status;
        else if (exitInfo.Reason == ReasonOther && descriptionKey != null)
            issueKey = reason + " " + descriptionKey;
        else
            issueKey = reason;
        string lowMemoryKillReportSupported = ActivityManager.IsLowMemoryKillReportSupported ? "yes" : "no";
        byte[] stateSummaryBytes = exitInfo.GetProcessStateSummary();
        string stateSummary = stateSummaryBytes != null && stateSummaryBytes.Length > 0 ? Encoding.ASCII.GetString(stateSummaryBytes) : null;
        GHExitReportBuild build = ResolveBuild(source, exitInfo.Timestamp);

        SentrySdk.CaptureEvent(CreateExitEvent("Android process exit info: " + issueKey, build), scope =>
        {
            scope.Fingerprint = new[] { "android-process-exit-info", issueKey };
            scope.SetTag("exit.reason", reason);
            scope.SetTag("exit.status", status);
            scope.SetTag("exit.importance", importance);
            scope.SetTag("exit.time", exitTime);
            scope.SetTag("exit.description", descriptionKey ?? "(none)");
            /* No null extras: see WA-SENTRY-0008 */
            scope.SetExtra("Exit Description", Shorten(exitInfo.Description));
            scope.SetExtra("Exit Status", status);
            scope.SetExtra("Exit Importance", importance);
            scope.SetExtra("Exit Time", exitTime);
            scope.SetExtra("Exit Pss KB", exitInfo.Pss.ToString(CultureInfo.InvariantCulture));
            scope.SetExtra("Exit Rss KB", exitInfo.Rss.ToString(CultureInfo.InvariantCulture));
            scope.SetExtra("Exit Process Name", Shorten(exitInfo.ProcessName));
            scope.SetTag("exit.lmk_report_supported", lowMemoryKillReportSupported);
            scope.SetExtra("Exit State Summary", Shorten(stateSummary));
            AttachStateSummary(scope, exitInfo, "exit", "Exit Snapshot");
            AttachBuild(scope, "exit", build, source, exitInfo.Timestamp);
        });
    }

    /* "[UNKNOWN] o-kill" for AOSP's subreason bracket and the killer's first word, otherwise the description up
       to its first colon or white space, such as "OptimizationClean" or Sentry's "MemoryLimiter"; null when the
       description is empty */
    private static string DescriptionKey(string description)
    {
        return GHExitReport.DescriptionKey(description, MaxDescriptionKeyLength);
    }

    private static string ReasonName(int reason)
    {
        switch (reason)
        {
            case ReasonExitSelf: return "exit-self";
            case ReasonSignaled: return "signaled";
            case ReasonLowMemory: return "low-memory";
            case ReasonCrash: return "crash";
            case ReasonCrashNative: return "crash-native";
            case ReasonInitializationFailure: return "initialization-failure";
            case ReasonExcessiveResourceUsage: return "excessive-resource-usage";
            case ReasonDependencyDied: return "dependency-died";
            case ReasonOther: return "other";
            case ReasonFreezer: return "freezer";
            default: return "reason-" + reason.ToString(CultureInfo.InvariantCulture);
        }
    }

    [SupportedOSPlatform("android30.0")]
    /* calibration is the AndroidAnrCalibration mode that caused this ANR, or null */
    private static void ReportAnr(ApplicationExitInfo exitInfo, string calibration, BuildSource source)
    {
        string description = exitInfo.Description;
        string subject;
        string dumpLine;
        GHAnrTraceSummary trace = ReadTrace(exitInfo, out subject, out dumpLine);

        string anrType = ClassifyAnr(!string.IsNullOrEmpty(description) ? description : subject);
        bool isForeground = exitInfo.Importance == (int)Importance.Foreground;
        string exitTime = DateTimeOffset.FromUnixTimeMilliseconds(exitInfo.Timestamp).UtcDateTime
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        long processAgeAtDump = trace != null ? trace.ProcessAgeAtDumpMilliseconds : -1;
        long dumpUnixMilliseconds;
        long dumpToExit = GHAnrTraceSummary.TryParseDumpLineTime(dumpLine, out dumpUnixMilliseconds)
            ? exitInfo.Timestamp - dumpUnixMilliseconds : -1;
        GHExitReportBuild build = ResolveBuild(source, exitInfo.Timestamp);

        SentrySdk.CaptureEvent(CreateExitEvent("Android ANR exit info: " + anrType, build), scope =>
        {
            /* Calibration ANRs form their own issues */
            scope.Fingerprint = calibration != null
                ? new[] { "android-anr-exit-info", anrType, "calibration", calibration }
                : new[] { "android-anr-exit-info", anrType };
            if (calibration != null)
                scope.SetTag("anr.calibration", calibration);
            scope.SetTag("anr.type", anrType);
            scope.SetTag("anr.foreground", isForeground ? "yes" : "no");
            scope.SetTag("anr.exit_time", exitTime);
            scope.SetTag("anr.process_age", GHAnrTraceSummary.ProcessAgeBucket(processAgeAtDump));
            scope.SetTag("anr.ended_by", GHAnrTraceSummary.EndedBy(description));
            /* No null extras: see WA-SENTRY-0008 */
            scope.SetExtra("ANR Description", Shorten(description));
            scope.SetExtra("ANR Trace Subject", Shorten(subject));
            scope.SetExtra("ANR Trace Dump Line", Shorten(dumpLine));
            scope.SetExtra("ANR Exit Time", exitTime);
            scope.SetExtra("ANR Process Age At Dump", FormatSeconds(processAgeAtDump));
            scope.SetExtra("ANR Dump To Exit", FormatSeconds(dumpToExit));
            scope.SetExtra("ANR Importance", exitInfo.Importance.ToString(CultureInfo.InvariantCulture));
            scope.SetExtra("ANR Pss KB", exitInfo.Pss.ToString(CultureInfo.InvariantCulture));
            scope.SetExtra("ANR Rss KB", exitInfo.Rss.ToString(CultureInfo.InvariantCulture));
            scope.SetExtra("ANR Process Name", Shorten(exitInfo.ProcessName));
            if (trace != null)
            {
                scope.SetTag("anr.main_native", trace.MainSignature);
                scope.SetTag("anr.same_wait", GHAnrTraceSummary.SameWaitBucket(trace.SameWaitThreadCount));
                scope.SetExtra("ANR Main Native Frames", ShortenTrace(trace.MainNativeFrames));
                scope.SetExtra("ANR APK Threads", ShortenTrace(trace.ApkThreads));
                scope.SetExtra("ANR Thread Count", trace.ThreadCount.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                scope.SetTag("anr.main_native", "no-trace");
            }
            AttachStateSummary(scope, exitInfo, "anr", "ANR Snapshot");
            AttachBuild(scope, "anr", build, source, exitInfo.Timestamp);
        });
    }

    /* Reads the header's Subject: and dump lines, then summarizes the thread dump after the dump line;
       null when the trace or its dump line is missing */
    [SupportedOSPlatform("android30.0")]
    private static GHAnrTraceSummary ReadTrace(ApplicationExitInfo exitInfo, out string subject, out string dumpLine)
    {
        subject = null;
        dumpLine = null;
        try
        {
            using (Stream stream = exitInfo.TraceInputStream)
            {
                if (stream == null)
                    return null;
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    int lineCount;
                    for (lineCount = 0; lineCount < MaxTraceHeaderLines; lineCount++)
                    {
                        string line = reader.ReadLine();
                        if (line == null)
                            break;
                        if (subject == null && line.StartsWith("Subject:", StringComparison.Ordinal))
                        {
                            subject = line.Substring(8).Trim();
                        }
                        else if (line.StartsWith("----- pid ", StringComparison.Ordinal))
                        {
                            dumpLine = line;
                            return GHAnrTraceSummary.Parse(reader, MaxTraceLines);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("AndroidExitInfoReporter trace: " + ex.Message);
        }
        return null;
    }

    private static string ClassifyAnr(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "unknown";
        if (text.IndexOf("Input dispatching timed out", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (text.IndexOf("does not have a focused window", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("no focused window", StringComparison.OrdinalIgnoreCase) >= 0)
                return "input-no-focused-window";
            return "input";
        }
        if (text.IndexOf("startForegroundService", StringComparison.Ordinal) >= 0)
            return "foreground-service-start";
        if (text.IndexOf("executing service", StringComparison.OrdinalIgnoreCase) >= 0)
            return "service";
        if (text.IndexOf("Broadcast of Intent", StringComparison.OrdinalIgnoreCase) >= 0)
            return "broadcast";
        if (text.IndexOf("ContentProvider", StringComparison.OrdinalIgnoreCase) >= 0)
            return "content-provider";
        return "other";
    }

    /* "17.2 s"; "(unknown)" for a negative value */
    private static string FormatSeconds(long milliseconds)
    {
        if (milliseconds < 0)
            return "(unknown)";
        return (milliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s";
    }

    private static string Shorten(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "(none)";
        return text.Length <= MaxExtraLength ? text : text.Substring(0, MaxExtraLength) + " [truncated]";
    }

    private static string ShortenTrace(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "(none)";
        return text.Length <= MaxTraceExtraLength ? text : text.Substring(0, MaxTraceExtraLength) + " [truncated]";
    }
}
#endif
