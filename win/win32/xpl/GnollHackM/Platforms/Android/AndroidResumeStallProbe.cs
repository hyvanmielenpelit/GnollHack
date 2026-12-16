#if SENTRY
using System.Globalization;
using Android.OS;
using GnollHackX;

namespace GnollHackM;

/* Reports a UI thread that stops answering in the first seconds after the activity returns from a stop, as
   three "Resume stall" breadcrumbs and the resume.stall tag. A heartbeat message runs on the main looper every
   GHResumeStall.HeartbeatMilliseconds until GHResumeStall.WindowMilliseconds have passed since the restart;
   the first one that is GHResumeStall.ThresholdMilliseconds late ends the probe with a report. The UI thread's
   counters are read once in Begin and again only when a stall is found. The cgroup file is read on a pool
   thread, because that read waits for the kernel's cgroup lock while Android moves the app between groups.
   Begin, NoteStopped and the heartbeat run on the UI thread. */
public static class AndroidResumeStallProbe
{
    private static readonly GHResumeStallTracker _tracker = new GHResumeStallTracker();
    private static Handler _handler = null;
    private static HeartbeatRunnable _runnable = null;
    private static GHResumeStallSample _before = null;
    private static CgroupReading _beforeCgroup = null;
    private static long _ticksPerSecond = -1;
    private static int _uiThreadId = 0;
    private static long _stoppedUtcTicks = 0L;
    private static long _backgroundSeconds = -1;
    private static long _snapshotMicroseconds = -1;
    private static int _warmed = 0;

    /* Filled by a pool task; a read that has not returned leaves it empty */
    private sealed class CgroupReading
    {
        private readonly object _lock = new object();
        private string _groups = null;
        private long _milliseconds = -1;

        public void Set(string groups, long milliseconds)
        {
            lock (_lock)
            {
                _groups = groups;
                _milliseconds = milliseconds;
            }
        }

        public void Get(out string groups, out long milliseconds)
        {
            lock (_lock)
            {
                groups = _groups;
                milliseconds = _milliseconds;
            }
        }
    }

    /* From Activity.OnStop */
    public static void NoteStopped()
    {
        _stoppedUtcTicks = DateTime.UtcNow.Ticks;
        if (Interlocked.Exchange(ref _warmed, 1) == 0)
            Task.Run(Warm);
        if (_tracker.IsActive)
        {
            _tracker.Cancel();
            if (_handler != null && _runnable != null)
                _handler.RemoveCallbacks(_runnable);
            GHApp.SetSentryTag(GHConstants.SentryTagResumeStall, GHResumeStall.TagInterrupted);
        }
    }

    /* From Activity.OnRestart, before the base call */
    public static void Begin()
    {
        try
        {
            if (!GHStartupTimeline.Current.HasReached(GHStartupMilestone.AppReady))
                return;
            if (_handler == null)
            {
                Looper looper = Looper.MainLooper;
                if (looper == null)
                    return;
                _ticksPerSecond = Android.Systems.Os.Sysconf(Android.Systems.OsConstants.ScClkTck);
                _uiThreadId = Android.OS.Process.MyTid();
                _runnable = new HeartbeatRunnable();
                /* Last, so that a failure above is tried again at the next restart */
                _handler = new Handler(looper);
            }
            _handler.RemoveCallbacks(_runnable);
            _backgroundSeconds = _stoppedUtcTicks == 0L ? -1 : Math.Max(0L, (DateTime.UtcNow.Ticks - _stoppedUtcTicks) / TimeSpan.TicksPerSecond);

            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            _before = TakeSample(false);
            _snapshotMicroseconds = (long)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds;

            CgroupReading reading = new CgroupReading();
            _beforeCgroup = reading;
            int threadId = _uiThreadId;
            long snapshotMicroseconds = _snapshotMicroseconds;
            Task.Run(() =>
            {
                ReadCgroup(threadId, reading);
                string groups;
                long milliseconds;
                reading.Get(out groups, out milliseconds);
                /* Reaches the log only with Debug Logging on */
                GHApp.MaybeWriteGHLog("Resume probe: snapshot " + snapshotMicroseconds.ToString(CultureInfo.InvariantCulture) + " us; cgroup "
                    + (groups ?? "?") + " read in " + milliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
            });

            _tracker.Begin(SystemClock.UptimeMillis(), ThreadCpuMs());
            GHApp.SetSentryTag(GHConstants.SentryTagResumeStall, GHResumeStall.TagPending);
            PostHeartbeat();
        }
        catch (Exception ex)
        {
            Fail("Resume probe: " + ex.Message);
        }
    }

    /* Ends the probe, so that the tag does not stay pending */
    private static void Fail(string text)
    {
        _tracker.Cancel();
        GHApp.SetSentryTag(GHConstants.SentryTagResumeStall, GHResumeStall.TagFailed);
        GHApp.MaybeWriteGHLog(text);
    }

    private static void PostHeartbeat()
    {
        Android.OS.Message message = Android.OS.Message.Obtain(_handler, _runnable);
        if (message == null)
            return;
        /* Passes the sync barrier that a pending traversal sets, so only a busy or blocked UI thread delays it */
        message.Asynchronous = true;
        _handler.SendMessageDelayed(message, GHResumeStall.HeartbeatMilliseconds);
    }

    private static void OnHeartbeat()
    {
        try
        {
            GHResumeStallVerdict verdict = _tracker.OnHeartbeat(SystemClock.UptimeMillis(), ThreadCpuMs());
            if (verdict == GHResumeStallVerdict.Continue)
            {
                PostHeartbeat();
                return;
            }
            if (verdict == GHResumeStallVerdict.Finished)
            {
                GHApp.SetSentryTag(GHConstants.SentryTagResumeStall, GHResumeStall.TagNone);
                return;
            }

            GHResumeStallSample after = TakeSample(true);
            GHApp.MaybeWriteGHLog(GHResumeStall.FormatTiming(_tracker, _before, after, _ticksPerSecond), true, GHConstants.SentryGnollHackGeneralCategoryName);
            GHApp.MaybeWriteGHLog(GHResumeStall.FormatMemory(_before, after), true, GHConstants.SentryGnollHackGeneralCategoryName);
            GHApp.SetSentryTag(GHConstants.SentryTagResumeStall, GHResumeStall.Bucket(_tracker.GapMs));

            /* The context line follows from the pool, when the cgroup read returns */
            CgroupReading beforeReading = _beforeCgroup;
            int threadId = _uiThreadId;
            long backgroundSeconds = _backgroundSeconds;
            long snapshotMicroseconds = _snapshotMicroseconds;
            string gameState = GameState();
            Task.Run(() =>
            {
                try
                {
                    CgroupReading afterReading = new CgroupReading();
                    ReadCgroup(threadId, afterReading);
                    string beforeGroups = null, afterGroups;
                    long beforeMs = -1, afterMs;
                    if (beforeReading != null)
                        beforeReading.Get(out beforeGroups, out beforeMs);
                    afterReading.Get(out afterGroups, out afterMs);
                    GHApp.MaybeWriteGHLog(GHResumeStall.FormatContext(beforeGroups, beforeMs, afterGroups, afterMs, backgroundSeconds, gameState, after, snapshotMicroseconds),
                        true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("Resume probe context: " + ex.Message);
                }
            });
        }
        catch (Exception ex)
        {
            Fail("Resume probe heartbeat: " + ex.Message);
        }
    }

    private static string GameState()
    {
        if (!GHApp.GameStarted)
            return "no game";
        return GHApp.CurrentGamePage?.PlayingReplay == true ? "replay" : "game";
    }

    /* On a pool thread, once: pays the first-call costs of the paths Begin and a stall report use. Runs when the
       activity first stops, so it must not read GHApp. */
    private static void Warm()
    {
        try
        {
            GHResumeStallSample sample = TakeSample(true);
            GHResumeStallTracker tracker = new GHResumeStallTracker();
            tracker.Begin(SystemClock.UptimeMillis(), ThreadCpuMs());
            tracker.OnHeartbeat(SystemClock.UptimeMillis() + GHResumeStall.HeartbeatMilliseconds + GHResumeStall.ThresholdMilliseconds, ThreadCpuMs());
            GHResumeStall.FormatTiming(tracker, sample, sample, 100L);
            GHResumeStall.FormatMemory(sample, sample);
            GHResumeStall.FormatContext(null, -1L, null, -1L, 0L, null, sample, 0L);
            GHResumeStall.Bucket(tracker.GapMs);
            GHResumeStall.DescribeCgroup(null);
            Android.Systems.Os.Sysconf(Android.Systems.OsConstants.ScClkTck);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Resume probe warm-up: " + ex.Message);
        }
    }

    private static void ReadCgroup(int threadId, CgroupReading reading)
    {
        try
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            string text = ReadProc("/proc/self/task/" + threadId.ToString(CultureInfo.InvariantCulture) + "/cgroup");
            long milliseconds = (long)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            reading.Set(GHResumeStall.DescribeCgroup(text), milliseconds);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Resume probe cgroup: " + ex.Message);
        }
    }

    /* -1 when the system does not report it */
    private static long ThreadCpuMs()
    {
        long nanoseconds = Android.OS.Debug.ThreadCpuTimeNanos();
        return nanoseconds < 0 ? -1L : nanoseconds / 1000000L;
    }

    /* The thread-self files are the calling thread's: the UI thread in Begin and OnHeartbeat */
    private static GHResumeStallSample TakeSample(bool includeSystem)
    {
        GHResumeStallSample sample = new GHResumeStallSample();
        string text = ReadProc("/proc/thread-self/schedstat");
        if (text != null)
            GHResumeStall.TryParseSchedstat(text, out sample.RunNs, out sample.WaitNs);
        text = ReadProc("/proc/thread-self/stat");
        if (text != null)
            GHResumeStall.TryParseStat(text, out sample.MajorFaults, out sample.UserTicks, out sample.SystemTicks);
        text = ReadProc("/proc/self/stat");
        if (text != null)
        {
            long userTicks, systemTicks;
            GHResumeStall.TryParseStat(text, out sample.ProcessMajorFaults, out userTicks, out systemTicks);
        }
        text = ReadProc("/proc/self/status");
        if (text != null)
        {
            sample.RssKB = GHResumeStall.ParseKB(text, "VmRSS:");
            sample.RssFileKB = GHResumeStall.ParseKB(text, "RssFile:");
            sample.SwapKB = GHResumeStall.ParseKB(text, "VmSwap:");
        }
        if (includeSystem)
        {
            text = ReadProc("/proc/meminfo");
            if (text != null)
            {
                sample.SystemAvailableKB = GHResumeStall.ParseKB(text, "MemAvailable:");
                sample.SystemSwapFreeKB = GHResumeStall.ParseKB(text, "SwapFree:");
            }
        }
        return sample;
    }

    private static string ReadProc(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Resume probe " + path + ": " + ex.Message);
            return null;
        }
    }

    private sealed class HeartbeatRunnable : Java.Lang.Object, Java.Lang.IRunnable
    {
        public void Run()
        {
            OnHeartbeat();
        }
    }
}
#endif
