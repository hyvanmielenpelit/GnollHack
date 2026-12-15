using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* The layers the Key Bindings screen edits, as a custom template holds them: the engine layer, the frontend layer
       and the Default Vi-Keys setting. The options file is not part of it. */
    public sealed class GHKeyBindingSnapshot
    {
        private readonly GHKeyMapEntry[] _frontend;

        public bool ViKeys { get; }

        /* A copy of the engine layer it was made from, never shared with the editor */
        public GHEngineBindings Engine { get; }

        public IReadOnlyList<GHKeyMapEntry> Frontend
        {
            get { return _frontend; }
        }

        public GHKeyBindingSnapshot(bool viKeys, GHEngineBindings engine, IEnumerable<GHKeyMapEntry> frontend)
        {
            ViKeys = viKeys;
            Engine = engine != null ? engine.Clone() : new GHEngineBindings();
            List<GHKeyMapEntry> list = new List<GHKeyMapEntry>();
            if (frontend != null)
            {
                foreach (GHKeyMapEntry e in frontend)
                {
                    if (e != null)
                        list.Add(e);
                }
            }
            _frontend = list.ToArray();
        }
    }

    /* A custom template: its file's id, its name, its snapshot and when the snapshot was saved. A file that cannot be
       read has no name and no snapshot. */
    public sealed class GHKeyBindingUserTemplate
    {
        public string Id { get; }

        /* Null when unreadable */
        public string Name { get; }

        /* Null when unreadable */
        public GHKeyBindingSnapshot Snapshot { get; }

        public DateTime SavedUtc { get; }

        public bool IsReadable
        {
            get { return Name != null && Snapshot != null; }
        }

        public GHKeyBindingUserTemplate(string id, string name, DateTime savedUtc, GHKeyBindingSnapshot snapshot)
        {
            Id = id;
            Name = name;
            SavedUtc = savedUtc;
            Snapshot = snapshot;
        }
    }

    /* The text of a custom template file and the rules of template names. The file is a header comment, then VERSION,
       NAME, SAVED (UTC) and VIKEYS lines, then the BINDINGS lines of keybindings.gnh and the KEYMAP lines of
       keymap.gnh. Needs no file system. */
    public static class GHKeyBindingUserTemplateFile
    {
        public const int CurrentVersion = 1;
        public const int MaxNameLength = 40;
        public const string HeaderComment =
            "# GnollHack key binding template. Written by the Key Bindings screen; edit with care.";
        public const string VersionPrefix = "VERSION=";
        public const string NamePrefix = "NAME=";
        public const string SavedPrefix = "SAVED=";
        public const string ViKeysPrefix = "VIKEYS=";
        public const string SavedFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
        public const string DefaultNameBase = "My template";

        /* Shared copies: their extension, the largest file an import reads, the name of an imported template whose
           own name is empty, and the longest file name before the extension */
        public const string ExportFileExtension = ".gnhkeys";
        public const int MaxImportBytes = 256 * 1024;
        public const string DefaultImportName = "Imported template";
        public const int MaxExportFileNameLength = 60;

        public const string EmptyNameText = "Type a name for the template.";
        public const string NameTooLongText = "Use at most 40 characters.";
        public const string ControlCharacterText = "The name cannot contain control characters.";

        /* The file's text; name is trimmed and must not be empty or hold control characters */
        public static string Format(string name, DateTime savedUtc, GHKeyBindingSnapshot snapshot, string newline)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string trimmed = (name ?? "").Trim();
            if (trimmed.Length == 0 || HasControlCharacter(trimmed))
                throw new ArgumentException("The template name is empty or holds control characters.", nameof(name));
            string nl = newline ?? Environment.NewLine;
            DateTime utc = savedUtc.Kind == DateTimeKind.Local ? savedUtc.ToUniversalTime() : savedUtc;

            StringBuilder sb = new StringBuilder();
            sb.Append(HeaderComment).Append(nl);
            sb.Append(VersionPrefix).Append(CurrentVersion.ToString(CultureInfo.InvariantCulture)).Append(nl);
            sb.Append(NamePrefix).Append(trimmed).Append(nl);
            sb.Append(SavedPrefix).Append(utc.ToString(SavedFormat, CultureInfo.InvariantCulture)).Append(nl);
            sb.Append(ViKeysPrefix).Append(snapshot.ViKeys ? "1" : "0").Append(nl);
            string engine = GHKeyBindingFile.FormatKeyBindingsText(snapshot.Engine, "\n");
            string keymap = GHKeyBindingFile.FormatKeymapText(snapshot.Frontend, "\n");
            AppendLines(sb, engine, GHKeyBindingFile.BindingsPrefix, nl);
            AppendLines(sb, keymap, GHKeyBindingFile.KeymapPrefix, nl);
            return sb.ToString();
        }

        /* The lines of an inner file's text that start with prefix; its header is left out */
        private static void AppendLines(StringBuilder sb, string text, string prefix, string nl)
        {
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                    sb.Append(line).Append(nl);
            }
        }

        /* Reads a template file's text. False when it cannot be read: no NAME or an empty one, a VERSION other than
           CurrentVersion, or an exception; name and snapshot are then null. savedUtc is null when SAVED is missing or
           unparsable. Unknown lines are ignored; the parsers' messages are added to diagnostics. */
        public static bool TryParse(string text, GHKeyBindingCatalog catalog, out string name, out DateTime? savedUtc,
            out GHKeyBindingSnapshot snapshot, List<string> diagnostics)
        {
            int skippedBindings;
            return TryParse(text, catalog, out name, out savedUtc, out snapshot, diagnostics, out skippedBindings);
        }

        /* TryParse with the number of bindings the parsers left out: the diagnostics ParseKeyBindingsText and
           ParseKeymapText add for BINDINGS= and KEYMAP= lines, one per dropped item or line. A bad VIKEYS value adds a
           diagnostic but is not counted; skippedBindings is 0 when the text cannot be read. */
        public static bool TryParse(string text, GHKeyBindingCatalog catalog, out string name, out DateTime? savedUtc,
            out GHKeyBindingSnapshot snapshot, List<string> diagnostics, out int skippedBindings)
        {
            name = null;
            savedUtc = null;
            snapshot = null;
            skippedBindings = 0;
            List<string> messages = diagnostics ?? new List<string>();
            try
            {
                if (text == null)
                {
                    messages.Add("the template has no text");
                    return false;
                }

                string readName = null;
                DateTime? readSaved = null;
                bool viKeys = false;
                StringBuilder bindings = new StringBuilder();
                StringBuilder keymap = new StringBuilder();
                string[] lines = text.Split('\n');
                int n;
                for (n = 0; n < lines.Length; n++)
                {
                    string line = lines[n].TrimEnd('\r').Trim();
                    if (line.Length == 0 || line[0] == '#')
                        continue;
                    if (line.StartsWith(VersionPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        int version;
                        string value = line.Substring(VersionPrefix.Length).Trim();
                        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out version)
                            || version != CurrentVersion)
                        {
                            messages.Add("unsupported template version: " + value);
                            return false;
                        }
                    }
                    else if (line.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        readName = line.Substring(NamePrefix.Length).Trim();
                    }
                    else if (line.StartsWith(SavedPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        DateTime saved;
                        if (DateTime.TryParse(line.Substring(SavedPrefix.Length).Trim(), CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out saved))
                            readSaved = saved;
                        else
                            readSaved = null;
                    }
                    else if (line.StartsWith(ViKeysPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string value = line.Substring(ViKeysPrefix.Length).Trim();
                        if (value == "1")
                            viKeys = true;
                        else if (value == "0")
                            viKeys = false;
                        else
                            messages.Add("not a VIKEYS value: " + value);
                    }
                    else if (line.StartsWith(GHKeyBindingFile.BindingsPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        bindings.Append(line).Append('\n');
                    }
                    else if (line.StartsWith(GHKeyBindingFile.KeymapPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        keymap.Append(line).Append('\n');
                    }
                }

                if (string.IsNullOrEmpty(readName))
                {
                    messages.Add("the template has no name");
                    return false;
                }

                GHKeyBindingsFileReadResult engine = GHKeyBindingFile.ParseKeyBindingsText(bindings.ToString(),
                    catalog);
                GHKeymapFileReadResult frontend = GHKeyBindingFile.ParseKeymapText(keymap.ToString());
                int skipped = 0;
                if (engine.Diagnostics != null)
                {
                    messages.AddRange(engine.Diagnostics);
                    skipped += engine.Diagnostics.Count;
                }
                if (frontend.Diagnostics != null)
                {
                    messages.AddRange(frontend.Diagnostics);
                    skipped += frontend.Diagnostics.Count;
                }

                name = readName;
                savedUtc = readSaved;
                snapshot = new GHKeyBindingSnapshot(viKeys, engine.Bindings, frontend.Entries);
                skippedBindings = skipped;
                return true;
            }
            catch (Exception ex)
            {
                messages.Add(ex.Message);
                name = null;
                savedUtc = null;
                snapshot = null;
                skippedBindings = 0;
                return false;
            }
        }

        /* Null when the name can be given to a template, else the message to show. The name is trimmed; it has 1 to
           MaxNameLength characters and no control characters, and no other custom template (exceptId is the template
           being renamed) and no system template has it, ignoring case. */
        public static string ValidateName(string name, IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames, string exceptId, out string trimmed)
        {
            trimmed = (name ?? "").Trim();
            if (trimmed.Length == 0)
                return EmptyNameText;
            if (trimmed.Length > MaxNameLength)
                return NameTooLongText;
            if (HasControlCharacter(trimmed))
                return ControlCharacterText;
            if (existing != null)
            {
                foreach (GHKeyBindingUserTemplate t in existing)
                {
                    if (t == null || t.Name == null || string.Equals(t.Id, exceptId, StringComparison.Ordinal))
                        continue;
                    if (string.Equals(t.Name, trimmed, StringComparison.OrdinalIgnoreCase))
                        return "A template named \"" + t.Name + "\" already exists.";
                }
            }
            if (builtInNames != null)
            {
                foreach (string builtIn in builtInNames)
                {
                    if (builtIn != null && string.Equals(builtIn, trimmed, StringComparison.OrdinalIgnoreCase))
                        return "\"" + builtIn + "\" is the name of a system template.";
                }
            }
            return null;
        }

        /* The first valid name of "My template", "My template 2", "My template 3"... */
        public static string FirstFreeName(IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames)
        {
            List<GHKeyBindingUserTemplate> templates = existing != null
                ? new List<GHKeyBindingUserTemplate>(existing) : null;
            List<string> builtIns = builtInNames != null ? new List<string>(builtInNames) : null;
            int n;
            for (n = 1; n < int.MaxValue; n++)
            {
                string candidate = n == 1 ? DefaultNameBase
                    : DefaultNameBase + " " + n.ToString(CultureInfo.InvariantCulture);
                string trimmed;
                if (ValidateName(candidate, templates, builtIns, null, out trimmed) == null)
                    return trimmed;
            }
            return DefaultNameBase;
        }

        private const string ForbiddenFileNameCharacters = "\\/:*?\"<>|";

        private static readonly string[] WindowsDeviceNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /* A file name for the shared copy: the name with \ / : * ? " < > | and control characters replaced by '_',
           leading and trailing spaces and dots trimmed, cut to MaxExportFileNameLength characters without splitting a
           surrogate pair, "template" when nothing is left, and a leading '_' for a Windows device name (CON, PRN, AUX,
           NUL, COM1-COM9, LPT1-LPT9, any case); then ExportFileExtension */
        public static string ExportFileName(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (char.IsControl(c) || ForbiddenFileNameCharacters.IndexOf(c) >= 0)
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            string baseName = Cut(sb.ToString().Trim(' ', '.'), MaxExportFileNameLength);
            if (baseName.Length == 0)
                baseName = "template";
            foreach (string device in WindowsDeviceNames)
            {
                if (string.Equals(baseName, device, StringComparison.OrdinalIgnoreCase))
                {
                    baseName = "_" + baseName;
                    break;
                }
            }
            return baseName + ExportFileExtension;
        }

        /* The name an imported template gets: control characters removed, trimmed, a trailing " (n)" removed, cut to
           MaxNameLength without splitting a surrogate pair, DefaultImportName when empty; then, while it equals a
           system template's name or an existing one (OrdinalIgnoreCase), " (2)", " (3)", ... with the base cut so that
           the whole fits MaxNameLength */
        public static string ImportName(string name, IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (!char.IsControl(c))
                    sb.Append(c);
            }
            string baseName = RemoveNumberSuffix(sb.ToString().Trim());
            baseName = Cut(baseName, MaxNameLength).TrimEnd();
            if (baseName.Length == 0)
                baseName = DefaultImportName;

            List<string> taken = new List<string>();
            if (existing != null)
            {
                foreach (GHKeyBindingUserTemplate t in existing)
                {
                    if (t != null && t.Name != null)
                        taken.Add(t.Name);
                }
            }
            if (builtInNames != null)
            {
                foreach (string builtIn in builtInNames)
                {
                    if (builtIn != null)
                        taken.Add(builtIn);
                }
            }

            if (!IsTaken(taken, baseName))
                return baseName;
            int n;
            for (n = 2; n < int.MaxValue; n++)
            {
                string suffix = " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                string candidate = Cut(baseName, MaxNameLength - suffix.Length).TrimEnd() + suffix;
                if (!IsTaken(taken, candidate))
                    return candidate;
            }
            return baseName;
        }

        private static bool IsTaken(List<string> taken, string candidate)
        {
            foreach (string s in taken)
            {
                if (string.Equals(s, candidate, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /* text without one trailing " (n)", n being one or more digits */
        private static string RemoveNumberSuffix(string text)
        {
            if (text.Length < 4 || text[text.Length - 1] != ')')
                return text;
            int open = text.LastIndexOf('(');
            if (open < 1 || open > text.Length - 3 || text[open - 1] != ' ')
                return text;
            int i;
            for (i = open + 1; i < text.Length - 1; i++)
            {
                if (text[i] < '0' || text[i] > '9')
                    return text;
            }
            return text.Substring(0, open - 1).TrimEnd();
        }

        /* The first maxLength characters of text, one fewer when the last would be half of a surrogate pair */
        private static string Cut(string text, int maxLength)
        {
            if (text.Length <= maxLength)
                return text;
            int length = maxLength;
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
                length--;
            return text.Substring(0, length);
        }

        private static bool HasControlCharacter(string text)
        {
            foreach (char c in text)
            {
                if (char.IsControl(c))
                    return true;
            }
            return false;
        }
    }

    /* The message the Templates popup shows after an import: at most four lines, built from counts so that many files
       cannot make it longer. Names are quoted, with control characters shown as spaces. */
    public static class GHKeyBindingImportSummary
    {
        private const string CannotUseText = " because this version of GnollHack cannot use them.";

        /* The imported templates, the templates that lost bindings and how many, the files that were too large or
           could not be read, the files that are not templates, and the number refused by the template limit. Empty
           when all are empty. */
        public static string Text(IList<string> importedNames, IList<KeyValuePair<string, int>> skippedByTemplate,
            IList<string> failedFileNames, IList<string> notTemplateFileNames, int limitRefused)
        {
            List<string> lines = new List<string>();

            int imported = importedNames != null ? importedNames.Count : 0;
            if (imported == 1)
                lines.Add("Imported " + Quote(importedNames[0]) + ".");
            else if (imported > 1)
                lines.Add("Imported " + Count(imported) + " templates: " + NameList(importedNames, 3) + ".");

            List<KeyValuePair<string, int>> skipped = new List<KeyValuePair<string, int>>();
            if (skippedByTemplate != null)
            {
                foreach (KeyValuePair<string, int> kv in skippedByTemplate)
                {
                    if (kv.Value > 0)
                        skipped.Add(kv);
                }
            }
            if (skipped.Count == 1)
                lines.Add(Count(skipped[0].Value) + " of the bindings in " + Quote(skipped[0].Key) + " were left out"
                    + CannotUseText);
            else if (skipped.Count > 1)
                lines.Add("Some bindings were left out of " + Count(skipped.Count) + " templates" + CannotUseText);

            int failedCount = failedFileNames != null ? failedFileNames.Count : 0;
            int notTemplateCount = notTemplateFileNames != null ? notTemplateFileNames.Count : 0;
            if (failedCount > 0)
            {
                List<string> files = new List<string>(failedFileNames);
                if (notTemplateCount > 0)
                    files.AddRange(notTemplateFileNames);
                if (files.Count == 1)
                    lines.Add(Quote(files[0]) + " could not be imported.");
                else
                    lines.Add(Count(files.Count) + " files could not be imported: " + NameList(files, 2) + ".");
            }
            else if (notTemplateCount == 1)
            {
                lines.Add(Quote(notTemplateFileNames[0]) + " is not a GnollHack key binding template.");
            }
            else if (notTemplateCount > 1)
            {
                lines.Add(Count(notTemplateCount) + " files are not GnollHack key binding templates: "
                    + NameList(notTemplateFileNames, 2) + ".");
            }

            if (limitRefused > 0)
                lines.Add(Count(limitRefused) + (limitRefused == 1 ? " file was" : " files were")
                    + " not imported: you can have at most " + Count(GHKeyBindingUserTemplateStore.MaxTemplates)
                    + " custom templates.");

            return string.Join("\n", lines.ToArray());
        }

        private static string Count(int n)
        {
            return n.ToString(CultureInfo.InvariantCulture);
        }

        /* "A", "B" and "C" when there are at most maxNamed names; else the first maxNamed and "and <n> more" */
        private static string NameList(IList<string> names, int maxNamed)
        {
            StringBuilder sb = new StringBuilder();
            int named = names.Count <= maxNamed ? names.Count : maxNamed;
            int i;
            for (i = 0; i < named; i++)
            {
                if (i > 0)
                    sb.Append(i == named - 1 && names.Count <= maxNamed ? " and " : ", ");
                sb.Append(Quote(names[i]));
            }
            if (names.Count > maxNamed)
                sb.Append(" and ").Append(Count(names.Count - maxNamed)).Append(" more");
            return sb.ToString();
        }

        private static string Quote(string name)
        {
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in name ?? "")
                sb.Append(char.IsControl(c) ? ' ' : c);
            return sb.Append('"').ToString();
        }
    }
}
