using System;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* The process state snapshot that Android returns with the process's exit record; at most 128 ASCII bytes */
    public sealed class GHExitStateSummary
    {
        public const string Prefix = "gs1";
        public const int MaxBytes = 128;

        /* Indexed by (int)MemoryPressureLevel */
        private static readonly string[] _memoryWarningLevelNames = { "Low", "Medium", "Critical", "Background", "Complete" };

        /* l field: foreground states */
        public const int ForegroundActive = 0;     /* resumed (MAUI Activated, raised from onResume) */
        public const int ForegroundInactive = 1;   /* paused, or started but not yet resumed */
        public const int ForegroundStopped = 2;    /* OnSleep ran */
        private static readonly string[] _foregroundStateNames = { "active", "inactive", "stopped" };

        /* l field: background-save states */
        public const int SaveNone = 0;                 /* none since the app was last active */
        public const int SaveRequested = 1;            /* queued for the game thread */
        public const int SaveWriting = 2;              /* handed to the engine */
        public const int SaveSaved = 3;                /* engine results: saved, checkpoint, failed */
        public const int SaveCheckpoint = 4;
        public const int SaveFailed = 5;
        public const int SaveUnconfirmed = 6;          /* the wait for the engine's confirmation ran out */
        public const int SaveSkipped = 7;              /* battery too low to save */
        public const int SaveCheckpointRequested = 8;  /* save style 2, which sends no confirmation */
        public const int SaveNotSaved = 9;             /* confirmed with no engine result: cancelled or declined */
        public const int SaveServiceRequested = 10;    /* the pause asked for the save service, whose start has not run */
        public const int SaveServiceStarted = 11;      /* the service's start ran; its task has not queued the save */
        private static readonly string[] _backgroundSaveNames =
        {
            "none", "requested", "writing", "saved", "checkpoint", "failed",
            "unconfirmed", "skipped", "checkpoint-requested", "not-saved",
            "service-requested", "service-started"
        };

        /* d is written only this long after the game loaded */
        public const long LoadAgeWrittenSeconds = 300;

        public long UnixSeconds = -1;              /* u: when the snapshot was written */
        public int GameState = -1;                 /* g: 0 none, 1 game, 2 replay, 3 game loading, 4 replay loading */
        public long SecondsInGame = -1;            /* t */
        public long SecondsSinceLoaded = -1;       /* d: seconds since the game finished loading */
        public long ProcessAgeSeconds = -1;        /* a: process age, then the last startup milestone (GHStartupMilestone), */
        public int StartupMilestone = -1;          /*    seconds since it, and the reached-milestone mask; the age only */
                                                   /*    once startup is done */
        public long StartupMilestoneAgeSeconds = -1;
        public int StartupMilestoneMask = -1;
        public int StartupMilestoneMaxCode = -1;    /* a, fifth part: the writer's MaxMilestone; -1 from older builds */
        public int MemoryWarningLevel = -1;        /* w: last warning; 0 none, else (int)MemoryPressureLevel + 1 */
        public long MemoryWarningAgeSeconds = -1;
        public int HighestMemoryWarningLevel = -1; /* highest since launch, Background excluded; same coding */
        public int ForegroundState = -1;           /* l: foreground state, seconds since it began, background-save */
        public long ForegroundStateAgeSeconds = -1; /*    state, seconds since it began, and how long this process's */
        public int BackgroundSaveState = -1;       /*    last background save took, in tenths of a second; written */
        public long BackgroundSaveAgeSeconds = -1; /*    after w when not active, after x when active */
        public long LastBackgroundSaveTenths = -1;
        public long RssMB = -1;                    /* r */
        public long SwapMB = -1;                   /* s */
        public long PssMB = -1;                    /* p: last full sample */
        public long GraphicsMB = -1;
        public long NativeHeapMB = -1;
        public long PssSampleAgeSeconds = -1;
        public long GpuCacheUsedMB = -1;           /* c */
        public long GpuCacheLimitMB = -1;
        public long GpuCacheSampleAgeSeconds = -1;
        public long BitmapMB = -1;                 /* b: all bitmaps, then the tile sheets */
        public long TileSheetMB = -1;
        public long GcNetLongestMs = -1;           /* x: longest .NET GC pause, longest Java GC and the */
        public long GcJavaLongestMs = -1;          /*    number of Java GCs in GHGcPauseTracker.WindowSeconds; */
        public long GcJavaCount = -1;              /*    the longest values are lower bounds */
        public long SoundMB = -1;                  /* f */
        public long ManagedHeapMB = -1;            /* h */

        public string Format()
        {
            StringBuilder sb = new StringBuilder(MaxBytes);
            bool full = false;
            sb.Append(Prefix);
            AppendField(sb, ref full, "u", UnixSeconds);
            AppendField(sb, ref full, "g", GameState);
            AppendField(sb, ref full, "t", SecondsInGame);
            AppendField(sb, ref full, "d", SecondsSinceLoaded);
            if (IsStartupDone)
                AppendField(sb, ref full, "a", ProcessAgeSeconds);
            else
                AppendField(sb, ref full, "a", ProcessAgeSeconds, StartupMilestone, StartupMilestoneAgeSeconds, StartupMilestoneMask,
                    StartupMilestoneMaxCode);
            AppendField(sb, ref full, "w", MemoryWarningLevel, MemoryWarningAgeSeconds, HighestMemoryWarningLevel);
            if (ForegroundState != ForegroundActive)
                AppendLifecycle(sb, ref full);
            AppendField(sb, ref full, "r", RssMB);
            AppendField(sb, ref full, "s", SwapMB);
            AppendField(sb, ref full, "p", PssMB, GraphicsMB, NativeHeapMB, PssSampleAgeSeconds);
            AppendField(sb, ref full, "c", GpuCacheUsedMB, GpuCacheLimitMB, GpuCacheSampleAgeSeconds);
            AppendField(sb, ref full, "b", BitmapMB, TileSheetMB);
            AppendField(sb, ref full, "x", GcNetLongestMs, GcJavaLongestMs, GcJavaCount);
            if (ForegroundState == ForegroundActive)
                AppendLifecycle(sb, ref full);
            AppendField(sb, ref full, "h", ManagedHeapMB);
            AppendField(sb, ref full, "f", SoundMB);
            return sb.ToString();
        }

        private void AppendLifecycle(StringBuilder sb, ref bool full)
        {
            AppendField(sb, ref full, "l", ForegroundState, ForegroundStateAgeSeconds, BackgroundSaveState, BackgroundSaveAgeSeconds,
                LastBackgroundSaveTenths);
        }

        /* d matters near the load; later it is t minus the load time */
        public static long LoadAgeToWrite(long secondsSinceLoaded)
        {
            return secondsSinceLoaded >= 0 && secondsSinceLoaded <= LoadAgeWrittenSeconds ? secondsSinceLoaded : -1;
        }

        /* Fields are appended in order of diagnostic value, so the first one that does not fit ends the text */
        private static void AppendField(StringBuilder sb, ref bool full, string key, params long[] values)
        {
            if (full)
                return;
            bool any = false;
            int i;
            for (i = 0; i < values.Length; i++)
            {
                if (values[i] != -1)
                {
                    any = true;
                    break;
                }
            }
            if (!any)
                return;

            /* Trailing unknown parts are left out; TryParse reads a missing part as -1 */
            int count = values.Length;
            while (count > 1 && values[count - 1] == -1)
                count--;

            StringBuilder field = new StringBuilder();
            field.Append(' ').Append(key).Append('=');
            for (i = 0; i < count; i++)
            {
                if (i > 0)
                    field.Append('/');
                field.Append(values[i].ToString(CultureInfo.InvariantCulture));
            }
            if (sb.Length + field.Length <= MaxBytes)
                sb.Append(field.ToString());
            else
                full = true;
        }

        public static bool TryParse(string text, out GHExitStateSummary summary)
        {
            summary = null;
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Prefix + " ", StringComparison.Ordinal))
                return false;

            GHExitStateSummary res = new GHExitStateSummary();
            string[] tokens = text.Substring(Prefix.Length + 1).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                int eq = token.IndexOf('=');
                if (eq <= 0)
                    continue;
                string key = token.Substring(0, eq);
                string[] parts = token.Substring(eq + 1).Split('/');
                switch (key)
                {
                    case "u":
                        res.UnixSeconds = ParsePart(parts, 0);
                        break;
                    case "g":
                        res.GameState = ParseIntPart(parts, 0);
                        break;
                    case "t":
                        res.SecondsInGame = ParsePart(parts, 0);
                        break;
                    case "d":
                        res.SecondsSinceLoaded = ParsePart(parts, 0);
                        break;
                    case "a":
                        res.ProcessAgeSeconds = ParsePart(parts, 0);
                        /* One part is written only once startup is done; otherwise four parts, or five with
                           the writer's highest milestone code */
                        if (parts.Length == 1 && res.ProcessAgeSeconds != -1)
                        {
                            res.StartupMilestone = (int)GHStartupMilestone.MainMenu;
                            res.StartupMilestoneAgeSeconds = -1;
                            res.StartupMilestoneMask = 1 << (int)GHStartupMilestone.MainMenu;
                        }
                        else
                        {
                            res.StartupMilestone = ParseIntPart(parts, 1);
                            res.StartupMilestoneAgeSeconds = ParsePart(parts, 2);
                            res.StartupMilestoneMask = ParseIntPart(parts, 3);
                            res.StartupMilestoneMaxCode = ParseIntPart(parts, 4);
                        }
                        break;
                    case "w":
                        res.MemoryWarningLevel = ParseIntPart(parts, 0);
                        res.MemoryWarningAgeSeconds = ParsePart(parts, 1);
                        res.HighestMemoryWarningLevel = ParseIntPart(parts, 2);
                        break;
                    case "l":
                        res.ForegroundState = ParseIntPart(parts, 0);
                        res.ForegroundStateAgeSeconds = ParsePart(parts, 1);
                        res.BackgroundSaveState = ParseIntPart(parts, 2);
                        res.BackgroundSaveAgeSeconds = ParsePart(parts, 3);
                        res.LastBackgroundSaveTenths = ParsePart(parts, 4);
                        break;
                    case "r":
                        res.RssMB = ParsePart(parts, 0);
                        break;
                    case "s":
                        res.SwapMB = ParsePart(parts, 0);
                        break;
                    case "p":
                        res.PssMB = ParsePart(parts, 0);
                        res.GraphicsMB = ParsePart(parts, 1);
                        res.NativeHeapMB = ParsePart(parts, 2);
                        res.PssSampleAgeSeconds = ParsePart(parts, 3);
                        break;
                    case "c":
                        res.GpuCacheUsedMB = ParsePart(parts, 0);
                        res.GpuCacheLimitMB = ParsePart(parts, 1);
                        res.GpuCacheSampleAgeSeconds = ParsePart(parts, 2);
                        break;
                    case "b":
                        res.BitmapMB = ParsePart(parts, 0);
                        res.TileSheetMB = ParsePart(parts, 1);
                        break;
                    case "x":
                        res.GcNetLongestMs = ParsePart(parts, 0);
                        res.GcJavaLongestMs = ParsePart(parts, 1);
                        res.GcJavaCount = ParsePart(parts, 2);
                        break;
                    case "f":
                        res.SoundMB = ParsePart(parts, 0);
                        break;
                    case "h":
                        res.ManagedHeapMB = ParsePart(parts, 0);
                        break;
                    default:
                        break;
                }
            }
            summary = res;
            return true;
        }

        private static long ParsePart(string[] parts, int index)
        {
            long value;
            if (parts == null || index >= parts.Length)
                return -1;
            if (!long.TryParse(parts[index], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                return -1;
            return value;
        }

        private static int ParseIntPart(string[] parts, int index)
        {
            long value = ParsePart(parts, index);
            return value < int.MinValue || value > int.MaxValue ? -1 : (int)value;
        }

        public static string GameStateName(int gameState)
        {
            switch (gameState)
            {
                case 0: return "none";
                case 1: return "game";
                case 2: return "replay";
                case 3: return "game-loading";
                case 4: return "replay-loading";
                default: return "unknown";
            }
        }

        /* "none" for 0, "unknown" for anything not a level */
        public static string MemoryWarningName(int level)
        {
            if (level == 0)
                return "none";
            if (level >= 1 && level <= _memoryWarningLevelNames.Length)
                return _memoryWarningLevelNames[level - 1];
            return "unknown";
        }

        public static string ForegroundStateName(int state)
        {
            return state >= 0 && state < _foregroundStateNames.Length ? _foregroundStateNames[state] : "unknown";
        }

        public static string BackgroundSaveName(int state)
        {
            return state >= 0 && state < _backgroundSaveNames.Length ? _backgroundSaveNames[state] : "unknown";
        }

        public static bool IsSaveUnderWay(int state)
        {
            return state == SaveRequested || state == SaveWriting;
        }

        /* Asked for by the pause and not yet ended */
        public static bool IsSavePending(int state)
        {
            return state == SaveServiceRequested || state == SaveServiceStarted || IsSaveUnderWay(state);
        }

        public string Describe(long exitUnixSeconds)
        {
            StringBuilder sb = new StringBuilder();
            if (GameState != -1)
            {
                sb.Append(GameStateName(GameState));
                if (SecondsInGame >= 0)
                    sb.Append(", ").Append(SecondsInGame.ToString(CultureInfo.InvariantCulture)).Append(" s in");
                if (SecondsSinceLoaded != -1)
                    sb.Append(", loaded ").Append(Age(SecondsSinceLoaded)).Append(" s before snapshot");
            }
            if (ProcessAgeSeconds != -1)
            {
                AppendSeparator(sb);
                sb.Append("process ").Append(Age(ProcessAgeSeconds)).Append(" s");
                if (StartupMilestoneMask >= 0)
                {
                    sb.Append("; ");
                    if (IsStartupDone)
                    {
                        sb.Append("startup done");
                    }
                    else
                    {
                        sb.Append("startup at ").Append(GHStartupTimeline.Name((GHStartupMilestone)StartupMilestone));
                        if (StartupMilestoneAgeSeconds != -1)
                            sb.Append(' ').Append(Age(StartupMilestoneAgeSeconds)).Append(" s before snapshot");
                        string notReached = NotReachedMilestones();
                        if (notReached.Length > 0)
                            sb.Append(", not reached: ").Append(notReached);
                    }
                }
            }
            if (MemoryWarningLevel == 0)
            {
                AppendSeparator(sb);
                sb.Append("no memory warning");
            }
            else if (MemoryWarningLevel > 0)
            {
                AppendSeparator(sb);
                sb.Append("warning ").Append(MemoryWarningName(MemoryWarningLevel));
                if (MemoryWarningAgeSeconds != -1)
                    sb.Append(' ').Append(Age(MemoryWarningAgeSeconds)).Append(" s before snapshot");
                if (HighestMemoryWarningLevel > 0)
                    sb.Append(", highest ").Append(MemoryWarningName(HighestMemoryWarningLevel));
            }
            if (ForegroundState != -1)
            {
                AppendSeparator(sb);
                sb.Append("lifecycle ").Append(ForegroundStateName(ForegroundState));
                if (ForegroundStateAgeSeconds != -1)
                    sb.Append(' ').Append(Age(ForegroundStateAgeSeconds)).Append(" s before snapshot");
                if (BackgroundSaveState != -1)
                {
                    sb.Append(", save ").Append(BackgroundSaveName(BackgroundSaveState));
                    if (BackgroundSaveAgeSeconds != -1)
                    {
                        sb.Append(' ').Append(Age(BackgroundSaveAgeSeconds)).Append(" s before snapshot");
                        /* How long the save had run when the process died */
                        if (IsSavePending(BackgroundSaveState) && exitUnixSeconds > 0 && UnixSeconds != -1)
                            sb.Append(" (").Append(Age(BackgroundSaveAgeSeconds + Math.Max(0L, exitUnixSeconds - UnixSeconds))).Append(" s at exit)");
                    }
                }
                if (LastBackgroundSaveTenths >= 0)
                {
                    sb.Append(", last save took ").Append((LastBackgroundSaveTenths / 10).ToString(CultureInfo.InvariantCulture))
                        .Append('.').Append((LastBackgroundSaveTenths % 10).ToString(CultureInfo.InvariantCulture)).Append(" s");
                }
            }
            if (RssMB != -1 || SwapMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("rss ").Append(Mb(RssMB)).Append(" MB, swap ").Append(Mb(SwapMB)).Append(" MB");
            }
            if (PssMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("pss ").Append(Mb(PssMB)).Append(" MB (graphics ").Append(Mb(GraphicsMB))
                    .Append(", native ").Append(Mb(NativeHeapMB)).Append(')');
                if (PssSampleAgeSeconds != -1)
                    sb.Append(' ').Append(Age(PssSampleAgeSeconds)).Append(" s before snapshot");
            }
            if (GpuCacheUsedMB != -1 || GpuCacheLimitMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("GPU cache ").Append(Mb(GpuCacheUsedMB)).Append(" / ").Append(Mb(GpuCacheLimitMB)).Append(" MB");
                if (GpuCacheSampleAgeSeconds != -1)
                    sb.Append(" sampled ").Append(Age(GpuCacheSampleAgeSeconds)).Append(" s before snapshot");
            }
            if (BitmapMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("bitmaps ").Append(Mb(BitmapMB)).Append(" MB");
                if (TileSheetMB != -1)
                    sb.Append(" (tile sheets ").Append(Mb(TileSheetMB)).Append(')');
            }
            if (GcNetLongestMs != -1 || GcJavaLongestMs != -1 || GcJavaCount != -1)
            {
                AppendSeparator(sb);
                sb.Append("GC in last ").Append((GHGcPauseTracker.WindowSeconds / 60).ToString(CultureInfo.InvariantCulture)).Append(" min: ");
                if (GcNetLongestMs == -1 && GcJavaLongestMs == -1 && GcJavaCount == 0)
                    sb.Append("none seen");
                else
                    sb.Append("longest .NET pause ").Append(Mb(GcNetLongestMs)).Append(" ms, longest Java GC ").Append(Mb(GcJavaLongestMs))
                        .Append(" ms, ").Append(Mb(GcJavaCount)).Append(" Java GCs");
            }
            if (SoundMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("sound ").Append(Mb(SoundMB)).Append(" MB");
            }
            if (ManagedHeapMB != -1)
            {
                AppendSeparator(sb);
                sb.Append("managed heap ").Append(Mb(ManagedHeapMB)).Append(" MB");
            }
            if (exitUnixSeconds > 0 && UnixSeconds != -1)
            {
                AppendSeparator(sb);
                sb.Append("snapshot ").Append(Age(exitUnixSeconds - UnixSeconds)).Append(" s before exit");
            }
            return sb.ToString();
        }

        private bool IsStartupDone
        {
            get { return StartupMilestoneMask >= 0 && (StartupMilestoneMask & (1 << (int)GHStartupMilestone.MainMenu)) != 0; }
        }

        /* The milestones a snapshot can lack: codes 2-10 in code order, as older builds listed them, and the
           newer codes beside their neighbors in time, the CreateMauiApp ones (MauiBuilder, SentryInit,
           SentryDone) before MauiAppBuilt. Runtime, NativeLoaded and AppCreate are left out:
           AndroidMemorySampler writes no snapshot before they are reached. */
        private static readonly GHStartupMilestone[] _notReachedOrder =
        {
            GHStartupMilestone.MauiBuilder, GHStartupMilestone.SentryInit, GHStartupMilestone.SentryDone,
            GHStartupMilestone.MauiAppBuilt, GHStartupMilestone.AppInit, GHStartupMilestone.BaseAssets,
            GHStartupMilestone.Credentials, GHStartupMilestone.CredentialsDone, GHStartupMilestone.AppReady,
            GHStartupMilestone.Activity, GHStartupMilestone.FirstDraw, GHStartupMilestone.Focused,
            GHStartupMilestone.MainPage, GHStartupMilestone.StartUpTasks, GHStartupMilestone.MainMenu
        };

        /* From the mask alone, in the usual order, limited to the codes the writing build knew */
        private string NotReachedMilestones()
        {
            int maxCode = StartupMilestoneMaxCode >= 0 ? StartupMilestoneMaxCode : GHStartupTimeline.LegacyMaxMilestone;
            StringBuilder sb = new StringBuilder();
            foreach (GHStartupMilestone milestone in _notReachedOrder)
            {
                int code = (int)milestone;
                if (code > maxCode || (StartupMilestoneMask & (1 << code)) != 0)
                    continue;
                if (sb.Length > 0)
                    sb.Append(", ");
                sb.Append(GHStartupTimeline.Name(milestone));
            }
            return sb.ToString();
        }

        /* "done" once the main menu was reached, else the last milestone's name; null without the startup field */
        public string StartupTagValue()
        {
            if (StartupMilestoneMask < 0)
                return null;
            if (IsStartupDone)
                return "done";
            return GHStartupTimeline.Name((GHStartupMilestone)StartupMilestone);
        }

        private static void AppendSeparator(StringBuilder sb)
        {
            if (sb.Length > 0)
                sb.Append("; ");
        }

        private static string Age(long seconds)
        {
            return (seconds < 0 ? 0 : seconds).ToString(CultureInfo.InvariantCulture);
        }

        private static string Mb(long value)
        {
            return value < 0 ? "?" : value.ToString(CultureInfo.InvariantCulture);
        }

        /* Every field except UnixSeconds */
        public bool ContentEquals(GHExitStateSummary other)
        {
            if (other == null)
                return false;
            return GameState == other.GameState
                && SecondsInGame == other.SecondsInGame
                && SecondsSinceLoaded == other.SecondsSinceLoaded
                && ProcessAgeSeconds == other.ProcessAgeSeconds
                && StartupMilestone == other.StartupMilestone
                && StartupMilestoneAgeSeconds == other.StartupMilestoneAgeSeconds
                && StartupMilestoneMask == other.StartupMilestoneMask
                && StartupMilestoneMaxCode == other.StartupMilestoneMaxCode
                && MemoryWarningLevel == other.MemoryWarningLevel
                && MemoryWarningAgeSeconds == other.MemoryWarningAgeSeconds
                && HighestMemoryWarningLevel == other.HighestMemoryWarningLevel
                && ForegroundState == other.ForegroundState
                && ForegroundStateAgeSeconds == other.ForegroundStateAgeSeconds
                && BackgroundSaveState == other.BackgroundSaveState
                && BackgroundSaveAgeSeconds == other.BackgroundSaveAgeSeconds
                && LastBackgroundSaveTenths == other.LastBackgroundSaveTenths
                && RssMB == other.RssMB
                && SwapMB == other.SwapMB
                && PssMB == other.PssMB
                && GraphicsMB == other.GraphicsMB
                && NativeHeapMB == other.NativeHeapMB
                && PssSampleAgeSeconds == other.PssSampleAgeSeconds
                && GpuCacheUsedMB == other.GpuCacheUsedMB
                && GpuCacheLimitMB == other.GpuCacheLimitMB
                && GpuCacheSampleAgeSeconds == other.GpuCacheSampleAgeSeconds
                && BitmapMB == other.BitmapMB
                && TileSheetMB == other.TileSheetMB
                && GcNetLongestMs == other.GcNetLongestMs
                && GcJavaLongestMs == other.GcJavaLongestMs
                && GcJavaCount == other.GcJavaCount
                && SoundMB == other.SoundMB
                && ManagedHeapMB == other.ManagedHeapMB;
        }

        /* On the larger known value; for the exit.gc_longest and anr.gc_longest tags */
        public static string GcLongestBucket(long netLongestMs, long javaLongestMs)
        {
            long longest = Math.Max(netLongestMs, javaLongestMs);
            if (longest < 0)
                return "unknown";
            if (longest < 100)
                return "under 100 ms";
            if (longest < 1000)
                return "100-999 ms";
            if (longest < 5000)
                return "1-4.9 s";
            return "5 s or more";
        }

        /* Approximate rated RAM from ActivityManager.MemoryInfo.TotalMem, which is below the rated size;
           thresholds are in GiB with inclusive lower bounds */
        public static string MemoryBucket(ulong totalMemoryBytes)
        {
            if (totalMemoryBytes == 0)
                return "unknown";
            double gib = totalMemoryBytes / (1024.0 * 1024.0 * 1024.0);
            if (gib < 2.0)
                return "2 GB or less";
            if (gib < 3.0)
                return "3 GB";
            if (gib < 4.0)
                return "4 GB";
            if (gib < 6.0)
                return "6 GB";
            if (gib < 8.0)
                return "8 GB";
            if (gib < 11.5)
                return "12 GB";
            return "16 GB+";
        }
    }

    /* The app's foreground state and its background saves, for the l field of the exit snapshot.
       Thread-safe; each Note method returns true when it changed anything. */
    public sealed class GHLifecycleTracker
    {
        private readonly object _lock = new object();
        private int _foregroundState = -1;
        private long _foregroundUtcTicks = 0L;
        private int _saveState = -1;
        private long _saveUtcTicks = 0L;
        private long _saveStartUtcTicks = 0L;      /* when the save in progress was requested; 0 when none */
        private long _lastSaveTenths = -1;

        public bool NoteFocused(long nowUtcTicks)
        {
            lock (_lock)
            {
                bool changed = SetForeground(GHExitStateSummary.ForegroundActive, nowUtcTicks);
                if (!GHExitStateSummary.IsSaveUnderWay(_saveState) && _saveState != GHExitStateSummary.SaveNone)
                {
                    SetSave(GHExitStateSummary.SaveNone, nowUtcTicks);
                    changed = true;
                }
                return changed;
            }
        }

        public bool NoteUnfocused(long nowUtcTicks)
        {
            lock (_lock)
            {
                /* An unfocus after a stop, as on desktop, does not undo the stop */
                if (_foregroundState != -1 && _foregroundState != GHExitStateSummary.ForegroundActive)
                    return false;
                return SetForeground(GHExitStateSummary.ForegroundInactive, nowUtcTicks);
            }
        }

        public bool NoteStopped(long nowUtcTicks)
        {
            lock (_lock)
            {
                return SetForeground(GHExitStateSummary.ForegroundStopped, nowUtcTicks);
            }
        }

        /* Started again after a stop; on Android a focus follows */
        public bool NoteStarted(long nowUtcTicks)
        {
            lock (_lock)
            {
                if (_foregroundState != -1 && _foregroundState != GHExitStateSummary.ForegroundStopped)
                    return false;
                return SetForeground(GHExitStateSummary.ForegroundInactive, nowUtcTicks);
            }
        }

        public bool NoteSaveRequested(long nowUtcTicks)
        {
            lock (_lock)
            {
                SetSave(GHExitStateSummary.SaveRequested, nowUtcTicks);
                _saveStartUtcTicks = nowUtcTicks;
                return true;
            }
        }

        /* A save already under way keeps its state */
        public bool NoteSaveServiceRequested(long nowUtcTicks)
        {
            lock (_lock)
            {
                if (GHExitStateSummary.IsSaveUnderWay(_saveState))
                    return false;
                SetSave(GHExitStateSummary.SaveServiceRequested, nowUtcTicks);
                return true;
            }
        }

        public bool NoteSaveServiceStarted(long nowUtcTicks)
        {
            lock (_lock)
            {
                if (_saveState != GHExitStateSummary.SaveServiceRequested)
                    return false;
                SetSave(GHExitStateSummary.SaveServiceStarted, nowUtcTicks);
                return true;
            }
        }

        /* The save service ran without queuing a save: no game was on */
        public bool NoteSaveNotStarted(long nowUtcTicks)
        {
            lock (_lock)
            {
                if (_saveState != GHExitStateSummary.SaveServiceRequested
                    && _saveState != GHExitStateSummary.SaveServiceStarted)
                    return false;
                SetSave(GHExitStateSummary.SaveNone, nowUtcTicks);
                return true;
            }
        }

        public bool IsBackgroundSavePending
        {
            get
            {
                lock (_lock)
                {
                    return GHExitStateSummary.IsSavePending(_saveState);
                }
            }
        }

        public bool NoteSaveWriting(long nowUtcTicks)
        {
            lock (_lock)
            {
                if (_saveState != GHExitStateSummary.SaveRequested)
                    return false;
                SetSave(GHExitStateSummary.SaveWriting, nowUtcTicks);
                return true;
            }
        }

        public bool NoteSaveSkipped(long nowUtcTicks)
        {
            lock (_lock)
            {
                SetSave(GHExitStateSummary.SaveSkipped, nowUtcTicks);
                _saveStartUtcTicks = 0L;
                return true;
            }
        }

        /* The engine's result: saved, checkpoint or failed */
        public bool NoteSaveResult(int saveState, long nowUtcTicks)
        {
            if (saveState != GHExitStateSummary.SaveSaved && saveState != GHExitStateSummary.SaveCheckpoint
                && saveState != GHExitStateSummary.SaveFailed)
                return false;
            lock (_lock)
            {
                /* The start survives an earlier unconfirmed or not-saved ending, so a late result keeps its duration */
                if (_saveStartUtcTicks != 0L)
                {
                    _lastSaveTenths = Math.Max(0L, (nowUtcTicks - _saveStartUtcTicks) / (TimeSpan.TicksPerMillisecond * 100));
                    _saveStartUtcTicks = 0L;
                }
                /* A result that arrives after the app came back belongs to a finished background episode */
                SetSave(_foregroundState == GHExitStateSummary.ForegroundActive ? GHExitStateSummary.SaveNone : saveState, nowUtcTicks);
                return true;
            }
        }

        /* After the wait for the engine's confirmation; never overwrites a result the engine reported first */
        public bool NoteSaveWaitEnded(bool noConfirmationExpected, bool confirmed, long nowUtcTicks)
        {
            lock (_lock)
            {
                if (!GHExitStateSummary.IsSaveUnderWay(_saveState))
                    return false;
                int state;
                if (_foregroundState == GHExitStateSummary.ForegroundActive)
                    state = GHExitStateSummary.SaveNone;
                else if (noConfirmationExpected)
                    state = GHExitStateSummary.SaveCheckpointRequested;
                else if (!confirmed)
                    state = GHExitStateSummary.SaveUnconfirmed;
                else
                    state = GHExitStateSummary.SaveNotSaved;
                SetSave(state, nowUtcTicks);
                return true;
            }
        }

        /* The save parts are left out while active with no save pending, and only the state is written for none */
        public void Fill(GHExitStateSummary summary, long nowUtcTicks)
        {
            if (summary == null)
                return;
            lock (_lock)
            {
                if (_foregroundState == -1)
                    return;
                summary.ForegroundState = _foregroundState;
                summary.ForegroundStateAgeSeconds = AgeSeconds(_foregroundUtcTicks, nowUtcTicks);
                if (_saveState == -1)
                    return;
                bool pending = GHExitStateSummary.IsSavePending(_saveState);
                if (_foregroundState == GHExitStateSummary.ForegroundActive && !pending)
                    return;
                summary.BackgroundSaveState = _saveState;
                if (_saveState == GHExitStateSummary.SaveNone)
                    return;
                summary.BackgroundSaveAgeSeconds = AgeSeconds(_saveUtcTicks, nowUtcTicks);
                summary.LastBackgroundSaveTenths = _lastSaveTenths;
            }
        }

        /* Called under the lock; the time changes only with the state, so repeated events keep the age */
        private bool SetForeground(int state, long nowUtcTicks)
        {
            if (_foregroundState == state)
                return false;
            _foregroundState = state;
            _foregroundUtcTicks = nowUtcTicks;
            return true;
        }

        /* Called under the lock */
        private void SetSave(int state, long nowUtcTicks)
        {
            _saveState = state;
            _saveUtcTicks = nowUtcTicks;
        }

        private static long AgeSeconds(long sinceUtcTicks, long nowUtcTicks)
        {
            return Math.Max(0L, (nowUtcTicks - sinceUtcTicks) / TimeSpan.TicksPerSecond);
        }
    }
}
