using System;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* Counters read at one moment for the resume stall probe; -1 where a source could not be read */
    public sealed class GHResumeStallSample
    {
        public long RunNs = -1;             /* UI thread: time on a CPU */
        public long WaitNs = -1;            /* UI thread: time runnable without a CPU */
        public long UserTicks = -1;         /* UI thread: user-mode clock ticks */
        public long SystemTicks = -1;       /* UI thread: kernel-mode clock ticks */
        public long MajorFaults = -1;       /* UI thread */
        public long ProcessMajorFaults = -1;
        public long RssKB = -1;
        public long RssFileKB = -1;
        public long SwapKB = -1;
        public long SystemAvailableKB = -1;
        public long SystemSwapFreeKB = -1;
    }

    public enum GHResumeStallVerdict
    {
        Continue = 0,
        Stall,
        Finished
    }

    /* Finds the first long gap between UI thread heartbeats after a resume. Not thread-safe: UI thread only. */
    public sealed class GHResumeStallTracker
    {
        private long _beginMs = 0L;
        private long _lastMs = 0L;
        private long _lastCpuMs = 0L;

        public bool IsActive { get; private set; }
        public long GapMs { get; private set; }         /* between the two heartbeats around the stall */
        public long GapStartMs { get; private set; }    /* the earlier of them, from Begin */
        public long GapCpuMs { get; private set; }      /* UI thread CPU time within the gap; -1 when unknown */
        public long SinceBeginMs { get; private set; }  /* the later of them, from Begin */

        public void Begin(long nowMs, long threadCpuMs)
        {
            _beginMs = nowMs;
            _lastMs = nowMs;
            _lastCpuMs = threadCpuMs;
            GapMs = 0L;
            GapStartMs = 0L;
            GapCpuMs = -1L;
            SinceBeginMs = 0L;
            IsActive = true;
        }

        public void Cancel()
        {
            IsActive = false;
        }

        public GHResumeStallVerdict OnHeartbeat(long nowMs, long threadCpuMs)
        {
            if (!IsActive)
                return GHResumeStallVerdict.Finished;

            long gap = nowMs - _lastMs;
            if (gap - GHResumeStall.HeartbeatMilliseconds >= GHResumeStall.ThresholdMilliseconds)
            {
                GapMs = gap;
                GapStartMs = _lastMs - _beginMs;
                GapCpuMs = threadCpuMs < 0 || _lastCpuMs < 0 ? -1L : Math.Max(0L, threadCpuMs - _lastCpuMs);
                SinceBeginMs = nowMs - _beginMs;
                IsActive = false;
                return GHResumeStallVerdict.Stall;
            }

            _lastMs = nowMs;
            _lastCpuMs = threadCpuMs;
            if (nowMs - _beginMs >= GHResumeStall.WindowMilliseconds)
            {
                IsActive = false;
                return GHResumeStallVerdict.Finished;
            }
            return GHResumeStallVerdict.Continue;
        }
    }

    /* Parsing of the Linux proc files the resume stall probe reads, and its breadcrumb texts */
    public static class GHResumeStall
    {
        public const long HeartbeatMilliseconds = 250L;
        public const long WindowMilliseconds = 3000L;
        /* A heartbeat this late is a stall; one fifth of Android's input dispatching timeout */
        public const long ThresholdMilliseconds = 1000L;

        public const string TagPending = "pending";
        public const string TagNone = "none";
        public const string TagInterrupted = "interrupted";
        public const string TagFailed = "failed";

        /* "run_ns wait_ns timeslices" */
        public static bool TryParseSchedstat(string text, out long runNs, out long waitNs)
        {
            runNs = -1L;
            waitNs = -1L;
            if (string.IsNullOrEmpty(text))
                return false;
            string[] parts = text.Trim().Split(' ');
            if (parts.Length < 2)
                return false;
            long run, wait;
            if (!TryParseNumber(parts[0], out run) || !TryParseNumber(parts[1], out wait))
                return false;
            runNs = run;
            waitNs = wait;
            return true;
        }

        /* "pid (comm) state ...": the command may hold spaces and parentheses, so fields are counted from the
           last ")". majflt is field 12, utime 14 and stime 15 of the whole line. */
        public static bool TryParseStat(string text, out long majorFaults, out long userTicks, out long systemTicks)
        {
            majorFaults = -1L;
            userTicks = -1L;
            systemTicks = -1L;
            if (string.IsNullOrEmpty(text))
                return false;
            int close = text.LastIndexOf(')');
            if (close < 0 || close + 2 >= text.Length)
                return false;
            /* parts[0] is field 3 */
            string[] parts = text.Substring(close + 2).Trim().Split(' ');
            if (parts.Length < 13)
                return false;
            long major, user, system;
            if (!TryParseNumber(parts[9], out major) || !TryParseNumber(parts[11], out user) || !TryParseNumber(parts[12], out system))
                return false;
            majorFaults = major;
            userTicks = user;
            systemTicks = system;
            return true;
        }

        /* The kB value of a "Key:   1234 kB" line of /proc/self/status or /proc/meminfo; -1 when absent */
        public static long ParseKB(string text, string key)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
                return -1L;
            int start = 0;
            while (start < text.Length)
            {
                int end = text.IndexOf('\n', start);
                if (end < 0)
                    end = text.Length;
                if (end - start > key.Length && string.CompareOrdinal(text, start, key, 0, key.Length) == 0)
                {
                    string rest = text.Substring(start + key.Length, end - start - key.Length).Trim();
                    int space = rest.IndexOf(' ');
                    if (space > 0)
                        rest = rest.Substring(0, space);
                    long value;
                    return TryParseNumber(rest, out value) ? value : -1L;
                }
                start = end + 1;
            }
            return -1L;
        }

        /* The group of one cgroup v1 controller from /proc/<pid>/cgroup lines "id:controllers:/path": the path
           without its leading slash, "root" for the root group, null when the controller has no line */
        public static string ParseCgroup(string text, string controller)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(controller))
                return null;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string[] fields = lines[i].Trim().Split(':');
                if (fields.Length < 3)
                    continue;
                string[] controllers = fields[1].Split(',');
                for (int j = 0; j < controllers.Length; j++)
                {
                    if (string.Equals(controllers[j], controller, StringComparison.Ordinal))
                    {
                        string path = fields[2];
                        if (path.StartsWith("/", StringComparison.Ordinal))
                            path = path.Substring(1);
                        return path.Length == 0 ? "root" : path;
                    }
                }
            }
            return null;
        }

        public static string Bucket(long gapMs)
        {
            if (gapMs < ThresholdMilliseconds)
                return TagNone;
            if (gapMs < 3000L)
                return "1-3 s";
            if (gapMs < 10000L)
                return "3-10 s";
            return "10 s+";
        }

        /* The Sentry MCP cuts a breadcrumb at about 120 characters, so each text leads with what matters most */
        public static string FormatTiming(GHResumeStallTracker tracker, GHResumeStallSample before, GHResumeStallSample after, long ticksPerSecond)
        {
            if (tracker == null)
                return "";
            long runMs = DeltaMs(before == null ? -1L : before.RunNs, after == null ? -1L : after.RunNs, 1000000L);
            long waitMs = DeltaMs(before == null ? -1L : before.WaitNs, after == null ? -1L : after.WaitNs, 1000000L);
            long blockedMs = runMs < 0 || waitMs < 0 ? -1L : Math.Max(0L, tracker.SinceBeginMs - runMs - waitMs);
            StringBuilder sb = new StringBuilder(200);
            sb.Append("Resume stall: no heartbeat for ").Append(Number(tracker.GapMs)).Append(" ms from +")
              .Append(Number(tracker.GapStartMs)).Append(" ms");
            sb.Append("; ran ").Append(Number(runMs)).Append(", waited ").Append(Number(waitMs))
              .Append(", blocked ").Append(Number(blockedMs)).Append(" ms");
            sb.Append("; user ").Append(Number(TicksDeltaMs(before == null ? -1L : before.UserTicks, after == null ? -1L : after.UserTicks, ticksPerSecond)))
              .Append(", system ").Append(Number(TicksDeltaMs(before == null ? -1L : before.SystemTicks, after == null ? -1L : after.SystemTicks, ticksPerSecond)))
              .Append(" ms");
            sb.Append("; CPU in gap ").Append(Number(tracker.GapCpuMs)).Append(" ms");
            sb.Append("; split is over ").Append(Number(tracker.SinceBeginMs)).Append(" ms since restart");
            return sb.ToString();
        }

        public static string FormatMemory(GHResumeStallSample before, GHResumeStallSample after)
        {
            StringBuilder sb = new StringBuilder(160);
            sb.Append("Resume stall memory: major faults ")
              .Append(Number(Delta(before == null ? -1L : before.MajorFaults, after == null ? -1L : after.MajorFaults)))
              .Append(" (process ")
              .Append(Number(Delta(before == null ? -1L : before.ProcessMajorFaults, after == null ? -1L : after.ProcessMajorFaults)))
              .Append(")");
            sb.Append("; RSS ").Append(Mb(before == null ? -1L : before.RssKB)).Append(">").Append(Mb(after == null ? -1L : after.RssKB))
              .Append(" MB, file ").Append(Mb(before == null ? -1L : before.RssFileKB)).Append(">").Append(Mb(after == null ? -1L : after.RssFileKB))
              .Append(", swap ").Append(Mb(before == null ? -1L : before.SwapKB)).Append(">").Append(Mb(after == null ? -1L : after.SwapKB));
            return sb.ToString();
        }

        /* The cgroup texts come from DescribeCgroup, with how long each read of the cgroup file took; a read that
           has not returned yet shows as "?". The system figures are from the end of the stall only. */
        public static string FormatContext(string cgroupBefore, long cgroupBeforeReadMs, string cgroupAfter, long cgroupAfterReadMs,
            long backgroundSeconds, string gameState, GHResumeStallSample after, long snapshotMicroseconds)
        {
            StringBuilder sb = new StringBuilder(200);
            sb.Append("Resume stall context: cgroup ").Append(cgroupBefore ?? "?").Append(">").Append(cgroupAfter ?? "?")
              .Append(" (read in ").Append(Number(cgroupBeforeReadMs)).Append(" ms, ").Append(Number(cgroupAfterReadMs)).Append(" ms)");
            sb.Append("; ").Append(Number(backgroundSeconds)).Append(" s in background");
            if (!string.IsNullOrEmpty(gameState))
                sb.Append("; ").Append(gameState);
            sb.Append("; system available ").Append(Mb(after == null ? -1L : after.SystemAvailableKB))
              .Append(" MB, swap free ").Append(Mb(after == null ? -1L : after.SystemSwapFreeKB)).Append(" MB");
            sb.Append("; snapshot ").Append(Number(snapshotMicroseconds)).Append(" us");
            return sb.ToString();
        }

        /* The cpu and cpuset groups of /proc/<pid>/cgroup text: "top-app", or "foreground/top-app" when they
           differ; null when neither controller has a line */
        public static string DescribeCgroup(string text)
        {
            string cpuGroup = ParseCgroup(text, "cpu");
            string cpusetGroup = ParseCgroup(text, "cpuset");
            if (cpuGroup == null)
                return cpusetGroup;
            if (cpusetGroup == null || string.Equals(cpuGroup, cpusetGroup, StringComparison.Ordinal))
                return cpuGroup;
            return cpuGroup + "/" + cpusetGroup;
        }

        private static long Delta(long before, long after)
        {
            return before < 0 || after < 0 ? -1L : Math.Max(0L, after - before);
        }

        private static long DeltaMs(long before, long after, long unitsPerMs)
        {
            long delta = Delta(before, after);
            return delta < 0 ? -1L : delta / unitsPerMs;
        }

        private static long TicksDeltaMs(long before, long after, long ticksPerSecond)
        {
            long delta = Delta(before, after);
            return delta < 0 || ticksPerSecond <= 0 ? -1L : delta * 1000L / ticksPerSecond;
        }

        private static bool TryParseNumber(string text, out long value)
        {
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static string Number(long value)
        {
            return value < 0 ? "?" : value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Mb(long kB)
        {
            return kB < 0 ? "?" : (kB / 1024L).ToString(CultureInfo.InvariantCulture);
        }
    }
}
