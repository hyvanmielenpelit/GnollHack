using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* A release this installation has run, and when that build was installed */
    public sealed class GHInstalledRelease
    {
        public long InstalledUnixMs;
        public string Distribution;
        public string Release;
    }

    /* The build an Android exit record belongs to */
    public sealed class GHExitReportBuild
    {
        public string Release;        /* null: the reporting process's own release applies */
        public string Distribution;
        public string Tag;            /* a version such as "3.53.453", OlderBuildTag or UnknownBuildTag */
    }

    /* Which build an Android exit record belongs to, how late it is reported, and its grouping key. The release
       history is text, oldest first: "<installed unix ms>|<distribution>|<release>" entries separated by ";". */
    public static class GHExitReport
    {
        public const int MaxHistoryEntries = 8;
        public const string OlderBuildTag = "older";
        public const string UnknownBuildTag = "unknown";

        private const char EntrySeparator = ';';
        private const char PartSeparator = '|';

        /* Malformed entries are skipped */
        public static List<GHInstalledRelease> ParseHistory(string text)
        {
            List<GHInstalledRelease> entries = new List<GHInstalledRelease>();
            if (string.IsNullOrEmpty(text))
                return entries;
            string[] items = text.Split(EntrySeparator);
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i];
                int first = item.IndexOf(PartSeparator);
                if (first < 0)
                    continue;
                int second = item.IndexOf(PartSeparator, first + 1);
                if (second < 0)
                    continue;
                long installed;
                if (!long.TryParse(item.Substring(0, first), NumberStyles.None, CultureInfo.InvariantCulture,
                    out installed))
                    continue;
                string release = item.Substring(second + 1);
                if (release.Length == 0)
                    continue;
                GHInstalledRelease entry = new GHInstalledRelease();
                entry.InstalledUnixMs = installed;
                entry.Distribution = item.Substring(first + 1, second - first - 1);
                entry.Release = release;
                entries.Add(entry);
            }
            return entries;
        }

        public static string FormatHistory(List<GHInstalledRelease> entries)
        {
            StringBuilder sb = new StringBuilder();
            if (entries == null)
                return "";
            for (int i = 0; i < entries.Count; i++)
            {
                GHInstalledRelease entry = entries[i];
                if (entry == null)
                    continue;
                if (sb.Length > 0)
                    sb.Append(EntrySeparator);
                sb.Append(entry.InstalledUnixMs.ToString(CultureInfo.InvariantCulture)).Append(PartSeparator)
                  .Append(entry.Distribution ?? "").Append(PartSeparator).Append(entry.Release ?? "");
            }
            return sb.ToString();
        }

        /* The same string when there is nothing to add: no release, or the newest entry has it already */
        public static string RecordRelease(string history, long installedUnixMs, string release, string distribution)
        {
            if (string.IsNullOrEmpty(release))
                return history;
            List<GHInstalledRelease> entries = ParseHistory(history);
            if (entries.Count > 0
                && string.Equals(entries[entries.Count - 1].Release, release, StringComparison.Ordinal))
                return history;
            GHInstalledRelease entry = new GHInstalledRelease();
            entry.InstalledUnixMs = installedUnixMs;
            entry.Distribution = distribution ?? "";
            entry.Release = release;
            entries.Add(entry);
            while (entries.Count > MaxHistoryEntries)
                entries.RemoveAt(0);
            return FormatHistory(entries);
        }

        /* An update kills the old process, so an exit at or after the installed build's update time ran that build;
           an earlier one ran the newest build of the history installed at or before it */
        public static GHExitReportBuild ResolveBuild(string history, long exitUnixMs, long installedUnixMs,
            string currentRelease)
        {
            GHExitReportBuild build = new GHExitReportBuild();
            if (installedUnixMs > 0 && exitUnixMs >= installedUnixMs)
            {
                build.Tag = VersionOf(currentRelease);
                return build;
            }

            GHInstalledRelease match = null;
            List<GHInstalledRelease> entries = ParseHistory(history);
            for (int i = 0; i < entries.Count; i++)
            {
                GHInstalledRelease entry = entries[i];
                if (entry.InstalledUnixMs <= exitUnixMs
                    && (match == null || entry.InstalledUnixMs >= match.InstalledUnixMs))
                    match = entry;
            }
            if (match != null)
            {
                build.Tag = VersionOf(match.Release);
                if (!string.Equals(match.Release, currentRelease, StringComparison.Ordinal))
                {
                    build.Release = match.Release;
                    build.Distribution = string.IsNullOrEmpty(match.Distribution) ? null : match.Distribution;
                }
                return build;
            }

            build.Tag = installedUnixMs > 0 ? OlderBuildTag : UnknownBuildTag;
            return build;
        }

        /* "GnollHack.Maui.Android@3.53.453+<commit>" gives "3.53.453" */
        public static string VersionOf(string release)
        {
            if (string.IsNullOrEmpty(release))
                return UnknownBuildTag;
            int at = release.IndexOf('@');
            int start = at >= 0 ? at + 1 : 0;
            int plus = release.IndexOf('+', start);
            int end = plus >= 0 ? plus : release.Length;
            string version = release.Substring(start, end - start);
            return version.Length == 0 ? UnknownBuildTag : version;
        }

        public static string ReportDelayBucket(long delayMilliseconds)
        {
            if (delayMilliseconds < 0)
                return "unknown";
            if (delayMilliseconds < 60000L)
                return "under 1 min";
            if (delayMilliseconds < 3600000L)
                return "1-59 min";
            if (delayMilliseconds < 86400000L)
                return "1-23 h";
            if (delayMilliseconds < 604800000L)
                return "1-6 d";
            return "7 d or more";
        }

        /* The key that groups exit reports: for a description that starts with AOSP's "[<subreason>]", the bracket
           and the first word after it ("[UNKNOWN] o-kill"); otherwise the text up to its first colon or white space
           ("OptimizationClean"). Null for an empty description. */
        public static string DescriptionKey(string description, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(description) || maxLength <= 0)
                return null;
            string trimmed = description.Trim();
            string key = null;
            if (trimmed[0] == '[')
            {
                int close = trimmed.IndexOf(']');
                if (close > 0 && close < maxLength)
                {
                    key = trimmed.Substring(0, close + 1);
                    string rest = trimmed.Substring(close + 1).TrimStart();
                    int end = 0;
                    while (end < rest.Length)
                    {
                        char c = rest[end];
                        if (c == ':' || c == '(' || char.IsWhiteSpace(c))
                            break;
                        end++;
                    }
                    if (end > 0)
                        key = key + " " + rest.Substring(0, end);
                }
            }
            if (key == null)
            {
                int end = 0;
                while (end < trimmed.Length && end < maxLength)
                {
                    char c = trimmed[end];
                    if (c == ':' || char.IsWhiteSpace(c))
                        break;
                    end++;
                }
                key = trimmed.Substring(0, end);
            }
            if (key.Length > maxLength)
                key = key.Substring(0, maxLength);
            return key.Length > 0 ? key : null;
        }
    }
}
