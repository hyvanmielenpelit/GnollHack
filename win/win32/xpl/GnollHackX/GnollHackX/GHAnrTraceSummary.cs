using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GnollHackX
{
    /* Summary of the thread dump in an Android ANR trace (ApplicationExitInfo.getTraceInputStream), read from
       the line after "----- pid ..." up to "----- end ...": the main thread's native frames, its wait
       signature, and the other threads that have native frames inside an APK */
    public sealed class GHAnrTraceSummary
    {
        public const int MaxMainFrames = 32;
        public const int MaxApkThreads = 48;
        public const int MaxSignatureLength = 200; /* Sentry's tag value limit */

        private static readonly Regex _threadHeaderRegex = new Regex("^\"(?<name>[^\"]*)\"", RegexOptions.CultureInvariant);
        private static readonly Regex _threadStateRegex = new Regex(@"\btid=\d+ (?<state>\S+)", RegexOptions.CultureInvariant);
        private static readonly Regex _nativeFrameRegex = new Regex(@"^\s+(?:native: )?#(?<idx>\d+) pc (?<pc>[0-9a-fA-F]+)\s+(?<rest>\S.*)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex _installDirRegex = new Regex("/data/app/~~[^/]+/[^/]+/", RegexOptions.CultureInvariant);
        private static readonly Regex _trailingOffsetRegex = new Regex(@"\+\d+$", RegexOptions.CultureInvariant);
        private static readonly Regex _dumpLineTimeRegex = new Regex(
            @"^----- pid \d+ at (\d{4})-(\d{2})-(\d{2}) (\d{2}):(\d{2}):(\d{2})"
            + @"(?:\.(\d{1,9}))?([+-])(\d{2})(\d{2}) -----",
            RegexOptions.CultureInvariant);

        private const string MetricsBlockHeader = "*** ART internal metrics ***";
        private const string ProcessAgeKey = "timestamp_since_start_ms:";

        public int ThreadCount { get; private set; }
        public string MainSignature { get; private set; }     /* "no-main" when no thread is named main */
        public string MainNativeFrames { get; private set; }  /* compact frames, one per line; "" when none */
        public string ApkThreads { get; private set; }        /* one line per non-main thread with an APK frame; "" when none */
        public int SameWaitThreadCount { get; private set; }  /* non-main threads whose signature equals the main thread's */
        /* ART's timestamp_since_start_ms; -1 when the dump has none */
        public long ProcessAgeAtDumpMilliseconds { get; private set; }

        private sealed class Frame
        {
            public string Path;
            public string Label;
            public string Function;
            public bool IsLibc;
            public bool IsApk;
            public string Compact;
        }

        private sealed class ThreadInfo
        {
            public string Name;
            public string State;
            public readonly List<Frame> Frames = new List<Frame>();
            public string Signature;
        }

        private GHAnrTraceSummary()
        {
            MainSignature = "no-main";
            MainNativeFrames = "";
            ApkThreads = "";
            ProcessAgeAtDumpMilliseconds = -1;
        }

        public static GHAnrTraceSummary Parse(TextReader reader, int maxLines)
        {
            List<ThreadInfo> threads = new List<ThreadInfo>();
            ThreadInfo current = null;
            bool inMetrics = false;
            long processAge = -1;
            if (reader != null)
            {
                try
                {
                    int lineCount;
                    for (lineCount = 0; lineCount < maxLines; lineCount++)
                    {
                        string line = reader.ReadLine();
                        if (line == null)
                            break;
                        if (line.StartsWith("----- end ", StringComparison.Ordinal))
                            break;
                        if (line.Length > 0 && line[0] == '"')
                        {
                            Match header = _threadHeaderRegex.Match(line);
                            if (header.Success)
                            {
                                inMetrics = false;
                                current = new ThreadInfo();
                                current.Name = header.Groups["name"].Value;
                                current.State = ThreadState(line);
                                threads.Add(current);
                            }
                            continue;
                        }
                        if (line.StartsWith(MetricsBlockHeader, StringComparison.Ordinal))
                        {
                            inMetrics = true;
                            current = null;
                            continue;
                        }
                        if (inMetrics && processAge < 0)
                            processAge = ParseProcessAge(line);
                        if (current == null)
                            continue;
                        Match frame = _nativeFrameRegex.Match(line);
                        if (frame.Success)
                            current.Frames.Add(ParseFrame(line, frame.Groups["rest"].Value));
                    }
                }
                catch (IOException)
                {
                    /* A truncated trace is summarized as far as it was read */
                }
            }
            GHAnrTraceSummary summary = Build(threads);
            summary.ProcessAgeAtDumpMilliseconds = processAge;
            return summary;
        }

        /* From a line of the ART metrics block, which Android 13 writes after the threads; -1 for any other line */
        private static long ParseProcessAge(string line)
        {
            int index = line.IndexOf(ProcessAgeKey, StringComparison.Ordinal);
            if (index < 0)
                return -1;
            long value;
            return long.TryParse(line.Substring(index + ProcessAgeKey.Length).Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out value) ? value : -1;
        }

        public static string ProcessAgeBucket(long milliseconds)
        {
            if (milliseconds < 0)
                return "unknown";
            if (milliseconds < 10000)
                return "under 10 s";
            if (milliseconds < 30000)
                return "10-29 s";
            if (milliseconds < 120000)
                return "30-119 s";
            if (milliseconds < 600000)
                return "2-9 min";
            return "10 min+";
        }

        /* "----- pid 19471 at 2026-12-13 18:18:59.478929869-0600 -----" as Unix milliseconds; false, with -1,
           for a line that does not match, has no UTC offset, or holds an impossible date */
        public static bool TryParseDumpLineTime(string dumpLine, out long unixMilliseconds)
        {
            unixMilliseconds = -1;
            if (dumpLine == null)
                return false;
            Match match = _dumpLineTimeRegex.Match(dumpLine);
            if (!match.Success)
                return false;
            try
            {
                int year = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                int month = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                int day = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                int hour = int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture);
                int minute = int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture);
                int second = int.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture);
                int millisecond = 0;
                if (match.Groups[7].Success)
                {
                    string fraction = match.Groups[7].Value;
                    fraction = fraction.Length >= 3 ? fraction.Substring(0, 3) : fraction.PadRight(3, '0');
                    millisecond = int.Parse(fraction, CultureInfo.InvariantCulture);
                }
                int offsetMinutes = int.Parse(match.Groups[9].Value, CultureInfo.InvariantCulture) * 60
                    + int.Parse(match.Groups[10].Value, CultureInfo.InvariantCulture);
                if (match.Groups[8].Value == "-")
                    offsetMinutes = -offsetMinutes;
                DateTimeOffset time = new DateTimeOffset(year, month, day, hour, minute, second, millisecond,
                    TimeSpan.FromMinutes(offsetMinutes));
                unixMilliseconds = time.ToUnixTimeMilliseconds();
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /* How the process ended after the ANR, from the start of ApplicationExitInfo's description: the player
           closed it from the ANR dialog, or Android killed it in the background */
        public static string EndedBy(string description)
        {
            if (string.IsNullOrWhiteSpace(description))
                return "unknown";
            string trimmed = description.TrimStart();
            if (trimmed.StartsWith("user request after error", StringComparison.OrdinalIgnoreCase))
                return "user-closed";
            if (trimmed.StartsWith("bg anr", StringComparison.OrdinalIgnoreCase))
                return "background";
            return "other";
        }

        public static string SameWaitBucket(int count)
        {
            if (count <= 0)
                return "0";
            if (count <= 2)
                return "1-2";
            if (count <= 9)
                return "3-9";
            return "10+";
        }

        private static string ThreadState(string header)
        {
            Match state = _threadStateRegex.Match(header);
            if (state.Success)
                return state.Groups["state"].Value;
            if (header.IndexOf("(not attached)", StringComparison.Ordinal) >= 0)
                return "not-attached";
            return "unknown";
        }

        private static Frame ParseFrame(string line, string rest)
        {
            Frame frame = new Frame();
            int pathEnd = 0;
            while (pathEnd < rest.Length && !char.IsWhiteSpace(rest[pathEnd]))
                pathEnd++;
            frame.Path = rest.Substring(0, pathEnd);

            int bang = frame.Path.IndexOf('!');
            string filePath = bang >= 0 ? frame.Path.Substring(0, bang) : frame.Path;
            string fileName = FileName(filePath);
            frame.IsLibc = fileName == "libc.so";
            frame.IsApk = filePath.EndsWith(".apk", StringComparison.Ordinal);
            if (bang >= 0)
                frame.Label = frame.Path.Substring(bang + 1);
            else if (frame.IsApk)
                frame.Label = "apk";
            else
                frame.Label = fileName;

            frame.Function = ParseFunction(rest.Substring(pathEnd));

            string compact = line.Trim();
            if (compact.StartsWith("native: ", StringComparison.Ordinal))
                compact = compact.Substring(8);
            frame.Compact = _installDirRegex.Replace(compact, "<app>/");
            return frame;
        }

        private static string FileName(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        /* The function from the first top-level parenthesized group that is not an offset, a BuildId,
           "???" or "deleted"; "" when there is none */
        private static string ParseFunction(string tail)
        {
            int i = 0;
            while (i < tail.Length)
            {
                if (tail[i] != '(')
                {
                    i++;
                    continue;
                }
                int depth = 0;
                int j;
                for (j = i; j < tail.Length; j++)
                {
                    if (tail[j] == '(')
                    {
                        depth++;
                    }
                    else if (tail[j] == ')')
                    {
                        depth--;
                        if (depth == 0)
                            break;
                    }
                }
                if (j >= tail.Length)
                    return "";
                string content = tail.Substring(i + 1, j - i - 1);
                if (!content.StartsWith("offset ", StringComparison.Ordinal)
                    && !content.StartsWith("BuildId:", StringComparison.Ordinal)
                    && content != "???"
                    && content != "deleted")
                    return FunctionName(content);
                i = j + 1;
            }
            return "";
        }

        private static string FunctionName(string content)
        {
            string withoutOffset = _trailingOffsetRegex.Replace(content, "");
            int paren = withoutOffset.IndexOf('(');
            string name = paren >= 0 ? withoutOffset.Substring(0, paren).Trim() : withoutOffset.Trim();
            return name.Length > 0 ? name : withoutOffset.Trim();
        }

        /* "none"; or the outermost function of the leading libc run ("running" without one), then
           " < " and the first frame after the run as label[:function], and " x" and the frames after the run */
        private static string Signature(List<Frame> frames)
        {
            if (frames.Count == 0)
                return "none";
            int run = 0;
            while (run < frames.Count && frames[run].IsLibc)
                run++;
            string top = run == 0 ? "running" : (frames[run - 1].Function.Length > 0 ? frames[run - 1].Function : "libc");
            if (run == frames.Count)
                return Cut(top);
            Frame first = frames[run];
            string label = first.Function.Length > 0 ? first.Label + ":" + first.Function : first.Label;
            return Cut(top + " < " + label + " x" + (frames.Count - run).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static string Cut(string text)
        {
            return text.Length <= MaxSignatureLength ? text : text.Substring(0, MaxSignatureLength);
        }

        private static bool IsWaitSignature(string signature)
        {
            return signature != "none" && signature != "no-main" && !signature.StartsWith("running", StringComparison.Ordinal);
        }

        private static GHAnrTraceSummary Build(List<ThreadInfo> threads)
        {
            GHAnrTraceSummary summary = new GHAnrTraceSummary();
            summary.ThreadCount = threads.Count;
            ThreadInfo main = null;
            foreach (ThreadInfo thread in threads)
            {
                thread.Signature = Signature(thread.Frames);
                if (main == null && thread.Name == "main")
                    main = thread;
            }

            if (main != null)
            {
                summary.MainSignature = main.Signature;
                StringBuilder frames = new StringBuilder();
                int i;
                for (i = 0; i < main.Frames.Count && i < MaxMainFrames; i++)
                {
                    if (i > 0)
                        frames.Append('\n');
                    frames.Append(main.Frames[i].Compact);
                }
                summary.MainNativeFrames = frames.ToString();
            }

            bool countSameWait = IsWaitSignature(summary.MainSignature);
            int sameWait = 0;
            int apkLines = 0;
            int apkOmitted = 0;
            StringBuilder apk = new StringBuilder();
            foreach (ThreadInfo thread in threads)
            {
                if (thread == main)
                    continue;
                if (countSameWait && thread.Signature == summary.MainSignature)
                    sameWait++;
                Frame firstApk = null;
                Frame firstNonLibc = null;
                foreach (Frame frame in thread.Frames)
                {
                    if (firstNonLibc == null && !frame.IsLibc)
                        firstNonLibc = frame;
                    if (firstApk == null && frame.IsApk)
                        firstApk = frame;
                }
                if (firstApk == null)
                    continue;
                if (apkLines >= MaxApkThreads)
                {
                    apkOmitted++;
                    continue;
                }
                if (apkLines > 0)
                    apk.Append('\n');
                apk.Append(thread.Name).Append(" [").Append(thread.State).Append("] ").Append(thread.Signature)
                    .Append(" | ").Append((firstNonLibc ?? firstApk).Compact);
                apkLines++;
            }
            if (apkOmitted > 0)
                apk.Append("\n... and ").Append(apkOmitted.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(" more");
            summary.ApkThreads = apk.ToString();
            summary.SameWaitThreadCount = sameWait;
            return summary;
        }
    }
}
