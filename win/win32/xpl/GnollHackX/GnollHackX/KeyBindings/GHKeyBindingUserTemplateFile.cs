using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* The layers the Key Bindings screen edits, as a custom template holds them: the engine layer, the frontend layer,
       the player's macros it uses and the Default Vi-Keys setting. The options file is not part of it. */
    public sealed class GHKeyBindingSnapshot
    {
        private readonly GHKeyMapEntry[] _frontend;
        private readonly GHMacro[] _macros;

        public bool ViKeys { get; }

        /* A copy of the engine layer it was made from, never shared with the editor */
        public GHEngineBindings Engine { get; }

        public IReadOnlyList<GHKeyMapEntry> Frontend
        {
            get { return _frontend; }
        }

        /* The player's own macros that Frontend names, by name; never a built-in one */
        public IReadOnlyList<GHMacro> Macros
        {
            get { return _macros; }
        }

        public GHKeyBindingSnapshot(bool viKeys, GHEngineBindings engine, IEnumerable<GHKeyMapEntry> frontend)
            : this(viKeys, engine, frontend, null)
        {
        }

        /* Of macros, those the frontend entries name are kept */
        public GHKeyBindingSnapshot(bool viKeys, GHEngineBindings engine, IEnumerable<GHKeyMapEntry> frontend,
            IEnumerable<GHMacro> macros)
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

            HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
            foreach (GHKeyMapEntry e in _frontend)
            {
                if (e.Target.Kind == GHKeyTargetKind.Name && GHMacro.IsMacroName(e.Target.Name))
                    named.Add(e.Target.Name);
            }
            List<GHMacro> used = new List<GHMacro>();
            foreach (GHMacro macro in new GHMacroSet(macros).UserMacros)
            {
                if (named.Contains(macro.TargetName))
                    used.Add(macro);
            }
            _macros = used.ToArray();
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
       NAME, SAVED (UTC) and VIKEYS lines, then the BINDINGS lines of keybindings.gnh, the KEYMAP lines of keymap.gnh and
       the MACRO lines of macros.gnh for the player's own macros that the KEYMAP lines name. Needs no file system. */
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
        public const string DefaultNameBase = "My preset";

        /* Shared copies: their extension, the largest file an import reads, the name of an imported template whose
           own name is empty, and the longest file name before the extension */
        public const string ExportFileExtension = ".gnhkeys";
        public const int MaxImportBytes = 256 * 1024;
        public const string DefaultImportName = "Imported preset";
        public const int MaxExportFileNameLength = 60;

        public const string EmptyNameText = "Type a name for the preset.";
        public const string NameTooLongText = "Use at most 40 characters.";

        /* The file's text; the name is written as NormalizeName gives it, which must not be empty */
        public static string Format(string name, DateTime savedUtc, GHKeyBindingSnapshot snapshot, string newline)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string normalized = NormalizeName(name);
            if (normalized.Length == 0)
                throw new ArgumentException("The preset name is empty.", nameof(name));
            string nl = newline ?? Environment.NewLine;
            DateTime utc = savedUtc.Kind == DateTimeKind.Local ? savedUtc.ToUniversalTime() : savedUtc;

            StringBuilder sb = new StringBuilder();
            sb.Append(HeaderComment).Append(nl);
            sb.Append(VersionPrefix).Append(CurrentVersion.ToString(CultureInfo.InvariantCulture)).Append(nl);
            sb.Append(NamePrefix).Append(normalized).Append(nl);
            sb.Append(SavedPrefix).Append(utc.ToString(SavedFormat, CultureInfo.InvariantCulture)).Append(nl);
            sb.Append(ViKeysPrefix).Append(snapshot.ViKeys ? "1" : "0").Append(nl);
            string engine = GHKeyBindingFile.FormatKeyBindingsText(snapshot.Engine, "\n");
            string keymap = GHKeyBindingFile.FormatKeymapText(snapshot.Frontend, "\n");
            AppendLines(sb, engine, GHKeyBindingFile.BindingsPrefix, nl);
            AppendLines(sb, keymap, GHKeyBindingFile.KeymapPrefix, nl);
            foreach (GHMacro macro in snapshot.Macros)
                sb.Append(macro.ToLine()).Append(nl);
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

        /* Reads a template file's text. False when it cannot be read: no NAME, one that NormalizeName empties, a
           VERSION other than CurrentVersion, or an exception; name and snapshot are then null. The name is
           normalized. savedUtc is null when SAVED is missing or not in SavedFormat. Unknown lines are ignored; the
           parsers' messages are added to diagnostics. */
        public static bool TryParse(string text, GHKeyBindingCatalog catalog, out string name, out DateTime? savedUtc,
            out GHKeyBindingSnapshot snapshot, List<string> diagnostics)
        {
            int skippedBindings;
            return TryParse(text, catalog, out name, out savedUtc, out snapshot, diagnostics, out skippedBindings);
        }

        /* TryParse with the number of bindings the parsers left out: the diagnostics ParseKeyBindingsText and
           ParseKeymapText add for BINDINGS= and KEYMAP= lines, one per dropped item or line. A bad VIKEYS value and a
           MACRO= line that cannot be read, whose key stays, add a diagnostic but are not counted; skippedBindings is 0
           when the text cannot be read. */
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
                    messages.Add("the preset has no text");
                    return false;
                }

                string readName = null;
                DateTime? readSaved = null;
                bool viKeys = false;
                StringBuilder bindings = new StringBuilder();
                StringBuilder keymap = new StringBuilder();
                StringBuilder macros = new StringBuilder();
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
                            messages.Add("unsupported preset version: " + value);
                            return false;
                        }
                    }
                    else if (line.StartsWith(NamePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        readName = NormalizeName(line.Substring(NamePrefix.Length));
                    }
                    else if (line.StartsWith(SavedPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        DateTime saved;
                        if (DateTime.TryParseExact(line.Substring(SavedPrefix.Length).Trim(), SavedFormat,
                            CultureInfo.InvariantCulture,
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
                    else if (line.StartsWith(GHKeyBindingFile.MacroPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        macros.Append(line).Append('\n');
                    }
                }

                if (string.IsNullOrEmpty(readName))
                {
                    messages.Add("the preset has no name");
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

                GHMacrosFileReadResult macroSet = GHKeyBindingFile.ParseMacrosText(macros.ToString());
                messages.AddRange(macroSet.Diagnostics);

                name = readName;
                savedUtc = readSaved;
                snapshot = new GHKeyBindingSnapshot(viKeys, engine.Bindings, frontend.Entries, macroSet.Macros.UserMacros);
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

        /* Null when the name can be given to a template, else the message to show. trimmed is CleanName of the name;
           it has 1 to MaxNameLength characters, and no other custom template (exceptId is the template being renamed)
           and no system template has it by NamesEqual. */
        public static string ValidateName(string name, IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames, string exceptId, out string trimmed)
        {
            trimmed = CleanName(name);
            if (trimmed.Length == 0)
                return EmptyNameText;
            if (trimmed.Length > MaxNameLength)
                return NameTooLongText;
            if (existing != null)
            {
                foreach (GHKeyBindingUserTemplate t in existing)
                {
                    if (t == null || t.Name == null || string.Equals(t.Id, exceptId, StringComparison.Ordinal))
                        continue;
                    if (NamesEqual(t.Name, trimmed))
                        return "A preset named \"" + t.Name + "\" already exists.";
                }
            }
            if (builtInNames != null)
            {
                foreach (string builtIn in builtInNames)
                {
                    if (builtIn != null && NamesEqual(builtIn, trimmed))
                        return "\"" + builtIn + "\" is the name of a built-in preset.";
                }
            }
            return null;
        }

        /* The name as it is stored and shown. Removed: control characters, line and paragraph separators, unpaired
           surrogates, format characters other than the joiners U+200C and U+200D, and the invisible U+034F, U+115F,
           U+1160, U+3164 and U+FFA0. Then white space and joiners are trimmed from both ends. "" when nothing but
           white space and comparison-ignorable code points (see NamesEqual) remains. */
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            StringBuilder sb = new StringBuilder(name.Length);
            bool visible = false;
            int i = 0;
            while (i < name.Length)
            {
                int cp;
                int length = CodePointAt(name, i, out cp);
                if (cp >= 0 && !IsRemovedFromName(cp, CharUnicodeInfo.GetUnicodeCategory(name, i)))
                {
                    sb.Append(name, i, length);
                    if (!IsComparisonIgnorable(cp) && !char.IsWhiteSpace(name, i))
                        visible = true;
                }
                i += length;
            }
            if (!visible)
                return "";
            int start = 0;
            int end = sb.Length;
            while (start < end && (char.IsWhiteSpace(sb[start]) || IsJoiner(sb[start])))
                start++;
            while (end > start && (char.IsWhiteSpace(sb[end - 1]) || IsJoiner(sb[end - 1])))
                end--;
            return sb.ToString(start, end - start);
        }

        /* CleanName cut to MaxNameLength characters without splitting a surrogate pair, and cleaned again: the name
           every template file holds */
        public static string NormalizeName(string name)
        {
            return CleanName(Cut(CleanName(name), MaxNameLength));
        }

        /* Whether two names are the same name: CleanName of each without the joiners U+200C and U+200D and the
           variation selectors, compared ignoring case */
        public static bool NamesEqual(string a, string b)
        {
            return string.Equals(ComparisonKey(a), ComparisonKey(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string ComparisonKey(string name)
        {
            string clean = CleanName(name);
            StringBuilder sb = new StringBuilder(clean.Length);
            int i = 0;
            while (i < clean.Length)
            {
                int cp;
                int length = CodePointAt(clean, i, out cp);
                if (!IsComparisonIgnorable(cp))
                    sb.Append(clean, i, length);
                i += length;
            }
            return sb.ToString();
        }

        /* The text with its name set; every other line keeps the content and line end it was read with. The first
           NAME line, read as TryParse reads lines, becomes NAME=<name> and later ones are removed. With none, a NAME
           line is inserted after the first VERSION line or, without one, after the leading empty and comment lines;
           it ends with "\r\n" when the text has one, else "\n". name must be non-empty and NormalizeName(name). */
        public static string ReplaceName(string text, string name)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            if (string.IsNullOrEmpty(name) || !string.Equals(name, NormalizeName(name), StringComparison.Ordinal))
                throw new ArgumentException("The preset name is empty or not normalized.", nameof(name));

            List<string> contents = new List<string>();
            List<string> ends = new List<string>();
            int pos = 0;
            while (pos < text.Length)
            {
                int lf = text.IndexOf('\n', pos);
                if (lf < 0)
                {
                    contents.Add(text.Substring(pos));
                    ends.Add("");
                    break;
                }
                bool cr = lf > pos && text[lf - 1] == '\r';
                contents.Add(text.Substring(pos, (cr ? lf - 1 : lf) - pos));
                ends.Add(cr ? "\r\n" : "\n");
                pos = lf + 1;
            }

            string nameLine = NamePrefix + name;
            bool replaced = false;
            int i = 0;
            while (i < contents.Count)
            {
                if (!HasPrefix(contents[i], NamePrefix))
                {
                    i++;
                }
                else if (!replaced)
                {
                    contents[i] = nameLine;
                    replaced = true;
                    i++;
                }
                else
                {
                    contents.RemoveAt(i);
                    ends.RemoveAt(i);
                }
            }

            if (!replaced)
            {
                string nl = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
                int at = -1;
                for (i = 0; i < contents.Count; i++)
                {
                    if (HasPrefix(contents[i], VersionPrefix))
                    {
                        at = i + 1;
                        break;
                    }
                }
                if (at < 0)
                {
                    at = 0;
                    while (at < contents.Count)
                    {
                        string line = contents[at].Trim();
                        if (line.Length > 0 && line[0] != '#')
                            break;
                        at++;
                    }
                }
                if (at > 0 && ends[at - 1].Length == 0)
                    ends[at - 1] = nl;
                contents.Insert(at, nameLine);
                ends.Insert(at, nl);
            }

            StringBuilder sb = new StringBuilder(text.Length + nameLine.Length + 2);
            for (i = 0; i < contents.Count; i++)
                sb.Append(contents[i]).Append(ends[i]);
            return sb.ToString();
        }

        private static bool HasPrefix(string line, string prefix)
        {
            return line.Trim().StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /* The first valid name of "My preset", "My preset 2", "My preset 3"... */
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

        /* The first valid name of "<source> copy", "<source> copy 2", "<source> copy 3"...; source is CleanName of
           sourceName, DefaultNameBase when that is empty. Where a candidate would be longer than MaxNameLength, the
           source part is cut without splitting a surrogate pair and its trailing white space is trimmed; the suffix is
           kept whole. */
        public static string FirstFreeCopyName(string sourceName, IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames)
        {
            List<GHKeyBindingUserTemplate> templates = existing != null
                ? new List<GHKeyBindingUserTemplate>(existing) : null;
            List<string> builtIns = builtInNames != null ? new List<string>(builtInNames) : null;
            string source = CleanName(sourceName);
            if (source.Length == 0)
                source = DefaultNameBase;
            string first = null;
            int n;
            for (n = 1; n < int.MaxValue; n++)
            {
                string suffix = n == 1 ? " copy" : " copy " + n.ToString(CultureInfo.InvariantCulture);
                string head = Cut(source, MaxNameLength - suffix.Length);
                while (head.Length > 0 && (char.IsWhiteSpace(head[head.Length - 1]) || IsJoiner(head[head.Length - 1])))
                    head = head.Substring(0, head.Length - 1);
                string candidate = head + suffix;
                string trimmed;
                if (ValidateName(candidate, templates, builtIns, null, out trimmed) == null)
                    return trimmed;
                if (first == null)
                    first = CleanName(candidate);
            }
            return first;
        }

        private const string ForbiddenFileNameCharacters = "\\/:*?\"<>|";

        private static readonly string[] WindowsDeviceNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
            "COM0", "LPT0", "CONIN$", "CONOUT$",
            "COM\u00B9", "COM\u00B2", "COM\u00B3", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3",
        };

        /* A file name for the shared copy: the name with \ / : * ? " < > |, control characters, line and paragraph
           separators and unpaired surrogates replaced by '_', and the characters CleanName removes otherwise dropped;
           leading and trailing spaces and dots trimmed, cut to MaxExportFileNameLength characters without splitting a
           surrogate pair, "preset" when nothing is left. A leading '_' goes before a Windows device name: CON, PRN,
           AUX, NUL, CONIN$, CONOUT$, COM and LPT with 0-9 or a superscript 1-3, in any case, alone or before a '.'.
           Then ExportFileExtension. */
        public static string ExportFileName(string name)
        {
            string text = name ?? "";
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                int cp;
                int length = CodePointAt(text, i, out cp);
                if (cp < 0)
                {
                    sb.Append('_');
                }
                else
                {
                    UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(text, i);
                    if (category == UnicodeCategory.Control || category == UnicodeCategory.LineSeparator
                        || category == UnicodeCategory.ParagraphSeparator
                        || (length == 1 && ForbiddenFileNameCharacters.IndexOf(text[i]) >= 0))
                        sb.Append('_');
                    else if (!IsRemovedFromName(cp, category))
                        sb.Append(text, i, length);
                }
                i += length;
            }
            string baseName = Cut(sb.ToString().Trim(' ', '.'), MaxExportFileNameLength);
            if (baseName.Length == 0)
                baseName = "preset";
            if (IsWindowsDeviceName(baseName))
                baseName = Cut("_" + baseName, MaxExportFileNameLength).TrimEnd(' ', '.');
            return baseName + ExportFileExtension;
        }

        /* Whether Windows reads the file name as a device: its part before the first '.', trailing spaces removed, is
           a device name */
        private static bool IsWindowsDeviceName(string fileName)
        {
            int dot = fileName.IndexOf('.');
            string stem = (dot >= 0 ? fileName.Substring(0, dot) : fileName).TrimEnd(' ');
            foreach (string device in WindowsDeviceNames)
            {
                if (string.Equals(stem, device, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /* The name an imported template gets: NormalizeName of the name, DefaultImportName when empty. When a system
           template or an existing one has it (NamesEqual), a trailing " (n)" is removed; when that name is taken
           too, " (2)", " (3)", ... are added, with the base cut so that the whole fits MaxNameLength. */
        public static string ImportName(string name, IEnumerable<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames)
        {
            string baseName = NormalizeName(name);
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

            return FreeName(baseName, taken, DefaultImportName);
        }

        /* A name that is not taken (NamesEqual): baseName, which must be normalized, else it without a trailing " (n)",
           else that with " (2)", " (3)", ..., cut so that the whole fits MaxNameLength. emptyName replaces a base that
           is empty without its number. */
        internal static string FreeName(string baseName, List<string> taken, string emptyName)
        {
            if (!IsTaken(taken, baseName))
                return baseName;
            baseName = CleanName(RemoveNumberSuffix(baseName));
            if (baseName.Length == 0)
                baseName = emptyName;
            if (!IsTaken(taken, baseName))
                return baseName;
            int n;
            for (n = 2; n < int.MaxValue; n++)
            {
                string suffix = " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                string candidate = CleanName(Cut(baseName, MaxNameLength - suffix.Length)) + suffix;
                if (!IsTaken(taken, candidate))
                    return candidate;
            }
            return baseName;
        }

        private static bool IsTaken(List<string> taken, string candidate)
        {
            foreach (string s in taken)
            {
                if (NamesEqual(s, candidate))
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

        /* The length of the code point at index, 2 for a surrogate pair and 1 otherwise; cp is -1 for an unpaired
           surrogate */
        internal static int CodePointAt(string text, int index, out int cp)
        {
            char c = text[index];
            if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                cp = char.ConvertToUtf32(c, text[index + 1]);
                return 2;
            }
            cp = char.IsSurrogate(c) ? -1 : c;
            return 1;
        }

        /* Whether CleanName removes the code point: control characters, line and paragraph separators, format
           characters other than the joiners, and the invisible U+034F, U+115F, U+1160, U+3164 and U+FFA0 */
        internal static bool IsRemovedFromName(int cp, UnicodeCategory category)
        {
            switch (category)
            {
            case UnicodeCategory.Control:
            case UnicodeCategory.LineSeparator:
            case UnicodeCategory.ParagraphSeparator:
                return true;
            case UnicodeCategory.Format:
                return cp != 0x200C && cp != 0x200D;
            default:
                return cp == 0x034F || cp == 0x115F || cp == 0x1160 || cp == 0x3164 || cp == 0xFFA0;
            }
        }

        /* The joiners U+200C and U+200D and the variation selectors: kept in a name, ignored when names are
           compared */
        private static bool IsComparisonIgnorable(int cp)
        {
            return cp == 0x200C || cp == 0x200D || (cp >= 0xFE00 && cp <= 0xFE0F) || (cp >= 0xE0100 && cp <= 0xE01EF);
        }

        private static bool IsJoiner(char c)
        {
            return c == '\u200C' || c == '\u200D';
        }
    }

    /* The message the Presets popup shows after an import: at most four lines, built from counts so that many files
       cannot make it longer. Names are quoted, with control characters shown as spaces and format characters
       other than the joiners left out. */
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
                lines.Add("Imported " + Count(imported) + " presets: " + NameList(importedNames, 3) + ".");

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
                lines.Add("Some bindings were left out of " + Count(skipped.Count) + " presets" + CannotUseText);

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
                lines.Add(Quote(notTemplateFileNames[0]) + " is not a GnollHack key binding preset.");
            }
            else if (notTemplateCount > 1)
            {
                lines.Add(Count(notTemplateCount) + " files are not GnollHack key binding presets: "
                    + NameList(notTemplateFileNames, 2) + ".");
            }

            if (limitRefused > 0)
                lines.Add(Count(limitRefused) + (limitRefused == 1 ? " file was" : " files were")
                    + " not imported: you can have at most " + Count(GHKeyBindingUserTemplateStore.MaxTemplates)
                    + " presets of your own.");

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

        /* The name in quotation marks: a control character becomes a space; an unpaired surrogate and a format
           character other than the joiners U+200C and U+200D are dropped */
        private static string Quote(string name)
        {
            string text = name ?? "";
            StringBuilder sb = new StringBuilder("\"");
            int i = 0;
            while (i < text.Length)
            {
                int cp;
                int length = GHKeyBindingUserTemplateFile.CodePointAt(text, i, out cp);
                if (cp >= 0)
                {
                    UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(text, i);
                    if (category == UnicodeCategory.Control)
                        sb.Append(' ');
                    else if (category != UnicodeCategory.Format || cp == 0x200C || cp == 0x200D)
                        sb.Append(text, i, length);
                }
                i += length;
            }
            return sb.Append('"').ToString();
        }
    }
}
