using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* Logging: the GnollHack log, the low-level and screen logs, the debug profiling stopwatch and the file
       descriptor diagnostics. The logging settings are in GHApp.cs */
    public static partial class GHApp
    {
        public static bool IsDebugLowLevelLoggingOn { get { return DebugLogMessages && LowLevelLogging; } }

        public static bool IsDebugScreenLoggingOn { get { return (DebugLogMessages && ScreenLogging) || ForceDebugScreenLogging; } }

#if MAP_PROFILING
        public readonly static object ProfilingStopwatchLock = new object();
        private static Stopwatch _profilingStopwatch = new Stopwatch();
        public static Stopwatch ProfilingStopwatch { get { return _profilingStopwatch; } }
#endif

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndStop(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndStart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
                ProfilingStopwatch.Start();
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteRestart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + "Restart");
                ProfilingStopwatch.Restart();
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndRestart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
                ProfilingStopwatch.Restart();
            }
#endif
        }

        [Conditional("DEBUG")]
        public static void DebugCheckCurrentFileDescriptor(string str)
        {
#if DEBUG
            if (GnollHackService == null)
                return;

            int fd = GnollHackService.CheckCurrentFileDescriptor();
            Debug.WriteLine("GHApp Debug: File Descriptor is " + fd + ", " + str);
#endif
        }

        public static async Task ListFileDescriptors(Page page)
        {
            /* Send Diagnostic Data via C */
            GnollHackService?.ReportFileDescriptors();
            if (IsAndroid)
            {
#if !GNH_MAUI || ANDROID
                string output = ReadFileDescriptorsFromStdOut();
                await AppUtils.DisplayMessageBox(page, "File Descriptors", "GnollHack will now attempt to send critical diagnostic data." + (output != "" ? "The information is as follows:\n\n" + output : ""), "OK");
#else
                await AppUtils.DisplayMessageBox(page, "Unsupported Function", "ListFileDescriptors is unsupported.", "OK");
#endif
            }
        }

        private static string ReadFileDescriptorsFromStdOut()
        {
            string output = "";
#if ANDROID
            /* Print file descriptors via C# */
            int id = Process.GetCurrentProcess().Id;
            var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "lsof",
                    Arguments = "-a -p " + id.ToString(),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            proc.Start();
            while (!proc.StandardOutput.EndOfStream)
            {
                output += proc.StandardOutput.ReadLine() + "\n";
            }
#endif
            return output;
        }

        public static void MaybeWriteGHLog(string loggedtext, bool addBreadcrumb = false, string category = null, bool forceMessage = false)
        {
            if (string.IsNullOrWhiteSpace(loggedtext))
                return;

            if (addBreadcrumb)
                AddSentryBreadcrumb(loggedtext, category);

            if (forceMessage || DebugLogMessages)
                WriteGHLog(loggedtext);
            else
                Debug.WriteLine(loggedtext);
        }
        public static void MaybeWriteLowLevelGHLog(string loggedtext, bool addBreadcrumb = false, string category = null)
        {
            if (string.IsNullOrWhiteSpace(loggedtext))
                return;

            if (addBreadcrumb)
                AddSentryBreadcrumb(loggedtext, category);

            if (IsDebugLowLevelLoggingOn)
                WriteGHLog(loggedtext);
            else
                Debug.WriteLine(loggedtext);
        }

        /* Read by every canvas that shows a debug panel, and consumed by none of them:
           a dequeue would hand each message to whichever paint handler ran first and
           hide it from the others. */
        private static readonly object _screenLogLock = new object();
        private static readonly List<GHScreenLogEntry> _screenLogMessages = new List<GHScreenLogEntry>(GHConstants.MaxSavedScreenLogs);
        private static long _screenLogSequence = 0;

        public static void MaybeWriteScreenLog(string loggedText)
        {
            if (IsDebugScreenLoggingOn)
            {
                AppendScreenLog(loggedText);
            }
        }

        public static void MaybeWriteScreenLog(bool screenLogging, string loggedText)
        {
            if (screenLogging)
            {
                AppendScreenLog(loggedText);
            }
        }

        private static void AppendScreenLog(string loggedText)
        {
            lock (_screenLogLock)
            {
                if (_screenLogMessages.Count >= GHConstants.MaxSavedScreenLogs)
                    _screenLogMessages.RemoveAt(0);
                _screenLogMessages.Add(new GHScreenLogEntry { Time = DateTime.Now, Text = loggedText });
                _screenLogSequence++;
            }
        }

        /// <summary>
        /// Fills destination with the most recent maxLines entries and returns the
        /// sequence number they were taken at. Nothing is removed, so every canvas
        /// sees the whole log.
        /// </summary>
        public static long CopyRecentScreenLog(List<GHScreenLogEntry> destination, int maxLines)
        {
            if (destination == null)
                return 0;

            destination.Clear();
            lock (_screenLogLock)
            {
                int start = Math.Max(0, _screenLogMessages.Count - maxLines);
                for (int i = start; i < _screenLogMessages.Count; i++)
                    destination.Add(_screenLogMessages[i]);
                return _screenLogSequence;
            }
        }

        private static readonly object _ghlogLock = new object();
        public static void WriteGHLog(string loggedText)
        {
            try
            {
                Debug.WriteLine(loggedText);
                MaybeWriteScreenLog(loggedText);

                string logdir = Path.Combine(GHPath, GHConstants.AppLogDirectory);
                string logfullpath = Path.Combine(logdir, GHConstants.AppLogFileName);
                if (!Directory.Exists(logdir))
                {
                    AppUtils.CheckCreateDirectory(logdir);
                }
                lock (_ghlogLock)
                {
                    if (Directory.Exists(logdir))
                    {
                        if (File.Exists(logfullpath))
                        {
                            FileInfo fi = new FileInfo(logfullpath);
                            if (fi.Length > GHConstants.MaxGHLogSize)
                            {
                                string[] lines = File.ReadAllLines(logfullpath);
                                File.Delete(logfullpath);
                                List<string> halflines = new List<string>(lines.Length / 2 + 1);
                                for (int i = lines.Length / 2; i < lines.Length; i++)
                                {
                                    halflines.Add(lines[i]);
                                }
                                File.AppendAllLines(logfullpath, halflines);
                            }
                        }
                        var now = DateTime.Now;
                        File.AppendAllText(logfullpath, now.ToString("yyyy-MM-dd HH:mm:ss zzz") + ": "
                            + loggedText
                            + " [" + AppUtils.GetPortVersionString() + "]"
                            + Environment.NewLine);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static void InitFileDescriptors()
        {
#if DEBUG
            int limitbefore = GnollHackService.GetFileDescriptorLimit(false);
#endif
            if (!GnollHackService.IncreaseFileDescriptorLimitToAtLeast(GHConstants.MinimumFileDescriptorLimit))
                Debug.WriteLine("Failed to set file descriptor limits.");
            else
            {
#if DEBUG
                int limitafter = GnollHackService.GetFileDescriptorLimit(false);
                int hardlimit = GnollHackService.GetFileDescriptorLimit(true);
                Debug.WriteLine("File descriptor limit changed from " + limitbefore + " to " + limitafter + " (hard limit: " + hardlimit + ").");
#endif
            }
        }
    }

    /// <summary>
    /// One screen log message and the wall clock at the moment it was
    /// emitted, rather than when a canvas drained it. Shares its clock with
    /// the app log, so the two agree to the second.
    /// </summary>
    public struct GHScreenLogEntry
    {
        public DateTime Time;
        public string Text;
    }
}
