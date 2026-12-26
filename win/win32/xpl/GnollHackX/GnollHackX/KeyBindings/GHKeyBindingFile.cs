using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GnollHackX.Performance;

namespace GnollHackX
{
    /* One BINDINGS item of the options file that the Key Bindings screen shows: a command, a special key or nothing */
    public sealed class GHOptionsFileBinding
    {
        public int LineNumber { get; }          /* the first physical line of the statement, 1-based */
        public int LastLineNumber { get; }      /* the last physical line, for continued statements */
        public int Sequence { get; }            /* the order the engine applies it in, among all options-file events */
        public string KeyText { get; }
        public int Key { get; }
        public string Target { get; }
        public GHBindingTargetKind Kind { get; }

        public GHOptionsFileBinding(int lineNumber, int lastLineNumber, int sequence, string keyText, int key, string target, GHBindingTargetKind kind)
        {
            LineNumber = lineNumber;
            LastLineNumber = lastLineNumber;
            Sequence = sequence;
            KeyText = keyText;
            Key = key;
            Target = target;
            Kind = kind;
        }

        public override string ToString()
        {
            return KeyText + ":" + Target;
        }
    }

    /* An options-file binding the screen leaves as it is: inside a CHOOSE section, a menu command, an unknown name
       or a key the engine cannot read */
    public sealed class GHOptionsFileKeptItem
    {
        public int LineNumber { get; }
        public string Text { get; }
        public string Reason { get; }

        public GHOptionsFileKeptItem(int lineNumber, string text, string reason)
        {
            LineNumber = lineNumber;
            Text = text;
            Reason = reason;
        }
    }

    /* A number_pad option of the options file, as a value -2 to 4 */
    public sealed class GHOptionsFileNumberPad
    {
        public int LineNumber { get; }
        public int Sequence { get; }
        public int Value { get; }

        public GHOptionsFileNumberPad(int lineNumber, int sequence, int value)
        {
            LineNumber = lineNumber;
            Sequence = sequence;
            Value = value;
        }
    }

    /* What defaults.gnh does to key bindings, in the order the engine applies it */
    public sealed class GHOptionsFileBindings
    {
        public static readonly GHOptionsFileBindings Empty = new GHOptionsFileBindings(new List<GHOptionsFileBinding>(),
            new List<GHOptionsFileKeptItem>(), new List<GHOptionsFileNumberPad>());

        private readonly GHOptionsFileBinding[] _items;
        private readonly GHOptionsFileKeptItem[] _kept;
        private readonly GHOptionsFileNumberPad[] _numberPad;

        public GHOptionsFileBindings(List<GHOptionsFileBinding> items, List<GHOptionsFileKeptItem> kept,
            List<GHOptionsFileNumberPad> numberPad)
        {
            _items = items.ToArray();
            _kept = kept.ToArray();
            _numberPad = numberPad.ToArray();
        }

        /* The bindings the screen shows, in engine order (comma lists last-first) */
        public IReadOnlyList<GHOptionsFileBinding> Items
        {
            get { return _items; }
        }

        /* The bindings that are kept as they are */
        public IReadOnlyList<GHOptionsFileKeptItem> Kept
        {
            get { return _kept; }
        }

        /* Every number_pad option outside CHOOSE sections, in engine order */
        public IReadOnlyList<GHOptionsFileNumberPad> NumberPadSettings
        {
            get { return _numberPad; }
        }

        public bool HasNumberPad
        {
            get { return _numberPad.Length > 0; }
        }

        /* The number_pad value the file leaves in effect; meaningful when HasNumberPad */
        public int NumberPad
        {
            get { return _numberPad.Length > 0 ? _numberPad[_numberPad.Length - 1].Value : 0; }
        }

        public int NumberPadLine
        {
            get { return _numberPad.Length > 0 ? _numberPad[_numberPad.Length - 1].LineNumber : 0; }
        }

        /* Applies the file's bindings and number_pad options to a table, interleaved in engine order */
        public void ApplyTo(GHEngineKeyTable table)
        {
            int i = 0;
            int j = 0;
            while (i < _items.Length || j < _numberPad.Length)
            {
                if (j >= _numberPad.Length || (i < _items.Length && _items[i].Sequence < _numberPad[j].Sequence))
                {
                    GHOptionsFileBinding item = _items[i++];
                    table.Bind(item.Key, item.Target, GHBindingOrigin.OptionsFile(item.LineNumber));
                }
                else
                {
                    GHMovementScheme scheme = GHMovementScheme.FromNumberPadOption(_numberPad[j++].Value);
                    table.ApplyScheme(scheme);
                }
            }
        }
    }

    /* The engine layer, keybindings.gnh: command bindings by byte ("nothing" unbinds), special keys by name, and which
       command bindings are internal keys */
    public sealed class GHEngineBindings
    {
        private readonly SortedDictionary<int, string> _commands = new SortedDictionary<int, string>();
        private readonly SortedDictionary<string, int> _specialKeys = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<int> _internal = new HashSet<int>();

        public GHEngineBindings()
        {
        }

        public GHEngineBindings Clone()
        {
            GHEngineBindings copy = new GHEngineBindings();
            foreach (KeyValuePair<int, string> kv in _commands)
                copy._commands[kv.Key] = kv.Value;
            foreach (KeyValuePair<string, int> kv in _specialKeys)
                copy._specialKeys[kv.Key] = kv.Value;
            foreach (int b in _internal)
                copy._internal.Add(b);
            return copy;
        }

        /* Byte to command name or "nothing", ascending by byte */
        public IEnumerable<KeyValuePair<int, string>> Commands
        {
            get { return _commands; }
        }

        /* Special key name to byte */
        public IEnumerable<KeyValuePair<string, int>> SpecialKeys
        {
            get { return _specialKeys; }
        }

        public int CommandCount
        {
            get { return _commands.Count; }
        }

        public int SpecialKeyCount
        {
            get { return _specialKeys.Count; }
        }

        public bool IsEmpty
        {
            get { return _commands.Count == 0 && _specialKeys.Count == 0; }
        }

        public bool TryGetCommand(int b, out string target)
        {
            return _commands.TryGetValue(b, out target);
        }

        public void SetCommand(int b, string target, bool isInternal)
        {
            if (b <= 0 || b > 255 || string.IsNullOrEmpty(target))
                return;
            _commands[b] = target;
            if (isInternal)
                _internal.Add(b);
            else
                _internal.Remove(b);
        }

        public bool RemoveCommand(int b)
        {
            _internal.Remove(b);
            return _commands.Remove(b);
        }

        public bool TryGetSpecialKey(string name, out int b)
        {
            return _specialKeys.TryGetValue(name ?? "", out b);
        }

        public void SetSpecialKey(string name, int b)
        {
            if (string.IsNullOrEmpty(name) || b <= 0 || b > 255)
                return;
            _specialKeys[name] = b;
        }

        public bool RemoveSpecialKey(string name)
        {
            return name != null && _specialKeys.Remove(name);
        }

        public bool IsInternal(int b)
        {
            return _internal.Contains(b);
        }

        /* The internal key bytes, ascending */
        public List<int> InternalKeys
        {
            get
            {
                List<int> result = new List<int>(_internal);
                result.Sort();
                return result;
            }
        }

        /* The internal key of a command; 0 when it has none */
        public int InternalKeyOf(string command)
        {
            foreach (int b in _internal)
            {
                string t;
                if (_commands.TryGetValue(b, out t) && string.Equals(t, command, StringComparison.Ordinal))
                    return b;
            }
            return 0;
        }

        public void Clear()
        {
            _commands.Clear();
            _specialKeys.Clear();
            _internal.Clear();
        }

        public bool ContentEquals(GHEngineBindings other)
        {
            if (other == null || other._commands.Count != _commands.Count || other._specialKeys.Count != _specialKeys.Count
                || other._internal.Count != _internal.Count)
                return false;
            foreach (KeyValuePair<int, string> kv in _commands)
            {
                string t;
                if (!other._commands.TryGetValue(kv.Key, out t) || !string.Equals(t, kv.Value, StringComparison.Ordinal))
                    return false;
            }
            foreach (KeyValuePair<string, int> kv in _specialKeys)
            {
                int b;
                if (!other._specialKeys.TryGetValue(kv.Key, out b) || b != kv.Value)
                    return false;
            }
            foreach (int b in _internal)
            {
                if (!other._internal.Contains(b))
                    return false;
            }
            return true;
        }

        /* Applies the bindings to a table in the order keybindings.gnh lists them: commands by byte, then special keys */
        public void ApplyTo(GHEngineKeyTable table)
        {
            foreach (KeyValuePair<int, string> kv in _commands)
                table.BindKey(kv.Key, kv.Value, GHBindingOrigin.ThisScreen);
            foreach (KeyValuePair<int, string> kv in SortedSpecialKeys())
                table.BindSpecialKey(kv.Key, kv.Value, GHBindingOrigin.ThisScreen);
        }

        /* The special keys as (byte, name), by byte and then name */
        public List<KeyValuePair<int, string>> SortedSpecialKeys()
        {
            List<KeyValuePair<int, string>> list = new List<KeyValuePair<int, string>>();
            foreach (KeyValuePair<string, int> kv in _specialKeys)
                list.Add(new KeyValuePair<int, string>(kv.Value, kv.Key));
            list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value));
            return list;
        }
    }

    public sealed class GHKeyBindingsFileReadResult
    {
        public GHEngineBindings Bindings { get; }
        public List<string> Diagnostics { get; }

        /* Lines were dropped or internal keys moved: the file should be written again */
        public bool NeedsRewrite { get; }

        /* Commands whose internal key had become a default key and was dropped; the editor gives them a new one */
        public List<string> MovedInternalCommands { get; }

        public GHKeyBindingsFileReadResult(GHEngineBindings bindings, List<string> diagnostics, bool needsRewrite, List<string> moved)
        {
            Bindings = bindings;
            Diagnostics = diagnostics;
            NeedsRewrite = needsRewrite;
            MovedInternalCommands = moved;
        }
    }

    public sealed class GHKeymapFileReadResult
    {
        public List<GHKeyMapEntry> Entries { get; }
        public List<string> Diagnostics { get; }
        public bool NeedsRewrite { get; }

        public GHKeymapFileReadResult(List<GHKeyMapEntry> entries, List<string> diagnostics, bool needsRewrite)
        {
            Entries = entries;
            Diagnostics = diagnostics;
            NeedsRewrite = needsRewrite;
        }
    }

    public sealed class GHMacrosFileReadResult
    {
        /* The built-in macros and those of the file; never null */
        public GHMacroSet Macros { get; }
        public List<string> Diagnostics { get; }
        public bool NeedsRewrite { get; }

        public GHMacrosFileReadResult(GHMacroSet macros, List<string> diagnostics, bool needsRewrite)
        {
            Macros = macros ?? GHMacroSet.BuiltInOnly;
            Diagnostics = diagnostics;
            NeedsRewrite = needsRewrite;
        }
    }

    /* The four files read together: every result is set when Succeeded; otherwise FailedFileName names the file
       whose read failed, and the files after it were not read */
    public sealed class GHKeyBindingFilesReadResult
    {
        public GHOptionsFileBindings OptionsFile = GHOptionsFileBindings.Empty;
        public GHKeyBindingsFileReadResult KeyBindings;
        public GHKeymapFileReadResult Keymap;
        public GHMacrosFileReadResult Macros;
        public string FailedFileName;
        public string FailureMessage;

        public bool Succeeded { get { return FailedFileName == null; } }
    }

    /* The files of the key bindings: the BINDINGS of defaults.gnh (read as the engine reads them), keybindings.gnh (the
       engine layer), keymap.gnh (the frontend layer) and macros.gnh (the player's own macros). The text functions need no
       file system. */
    public static class GHKeyBindingFile
    {
        public const string OptionsFileName = "defaults.gnh";
        public const string KeyBindingsFileName = "keybindings.gnh";
        public const string KeymapFileName = "keymap.gnh";
        public const string MacrosFileName = "macros.gnh";
        public const string BackupSuffix = ".bak";
        public const string HeaderComment = "# Written by the Key Bindings screen. Edit with care; the screen rewrites this file.";
        public const string BindingsPrefix = "BINDINGS=";
        public const string KeymapPrefix = "KEYMAP=";
        public const string MacroPrefix = "MACRO=";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        /* A statement of a config file: the text after continuation lines are joined and comments dropped */
        private sealed class ConfigStatement
        {
            public string Text;
            public int FirstLine;
            public int LastLine;
            public bool InSection;
        }

        public const int ReadRetries = 2;
        public const int ReadRetryDelayMs = 100;

        /* Reads the options file, keybindings.gnh and keymap.gnh in that order; a missing file reads as empty. A read
           that fails with an I/O or access error is tried again ReadRetries times, ReadRetryDelayMs apart, so it blocks
           the calling thread; the first read that still fails stops the reading and is named in the result. */
        public static GHKeyBindingFilesReadResult ReadAll(string optionsPath, string keyBindingsPath, string keymapPath,
            GHKeyBindingCatalog catalog)
        {
            return ReadAll(optionsPath, keyBindingsPath, keymapPath, null, catalog, null);
        }

        /* The same with macros.gnh, which is read last */
        public static GHKeyBindingFilesReadResult ReadAll(string optionsPath, string keyBindingsPath, string keymapPath,
            string macrosPath, GHKeyBindingCatalog catalog)
        {
            return ReadAll(optionsPath, keyBindingsPath, keymapPath, macrosPath, catalog, null);
        }

        /* waitBeforeRetry runs before each retry with the 1-based retry number; null sleeps ReadRetryDelayMs */
        internal static GHKeyBindingFilesReadResult ReadAll(string optionsPath, string keyBindingsPath,
            string keymapPath, GHKeyBindingCatalog catalog, Action<int> waitBeforeRetry)
        {
            return ReadAll(optionsPath, keyBindingsPath, keymapPath, null, catalog, waitBeforeRetry);
        }

        internal static GHKeyBindingFilesReadResult ReadAll(string optionsPath, string keyBindingsPath,
            string keymapPath, string macrosPath, GHKeyBindingCatalog catalog, Action<int> waitBeforeRetry)
        {
            GHKeyBindingFilesReadResult result = new GHKeyBindingFilesReadResult();
            string error;
            GHOptionsFileBindings optionsFile = null;
            if (!TryWithRetries(() => optionsFile = ReadOptionsFileBindings(optionsPath, catalog), waitBeforeRetry,
                out error))
            {
                result.FailedFileName = OptionsFileName;
                result.FailureMessage = error;
                return result;
            }
            result.OptionsFile = optionsFile;
            GHKeyBindingsFileReadResult keyBindings = null;
            if (!TryWithRetries(() => keyBindings = ReadKeyBindingsFile(keyBindingsPath, catalog), waitBeforeRetry,
                out error))
            {
                result.FailedFileName = KeyBindingsFileName;
                result.FailureMessage = error;
                return result;
            }
            result.KeyBindings = keyBindings;
            GHKeymapFileReadResult keymap = null;
            if (!TryWithRetries(() => keymap = ReadKeymapFile(keymapPath), waitBeforeRetry, out error))
            {
                result.FailedFileName = KeymapFileName;
                result.FailureMessage = error;
                return result;
            }
            result.Keymap = keymap;
            GHMacrosFileReadResult macros = null;
            if (!TryWithRetries(() => macros = ReadMacrosFile(macrosPath), waitBeforeRetry, out error))
            {
                result.FailedFileName = MacrosFileName;
                result.FailureMessage = error;
                return result;
            }
            result.Macros = macros;
            return result;
        }

        private static bool TryWithRetries(Action action, Action<int> waitBeforeRetry, out string error)
        {
            int attempt = 0;
            while (true)
            {
                try
                {
                    action();
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    if (attempt >= ReadRetries || !(ex is IOException || ex is UnauthorizedAccessException))
                    {
                        error = ex.Message;
                        return false;
                    }
                }
                attempt++;
                if (waitBeforeRetry != null)
                    waitBeforeRetry(attempt);
                else
                    System.Threading.Thread.Sleep(ReadRetryDelayMs);
            }
        }

        /* ---------- defaults.gnh ---------- */

        public static GHOptionsFileBindings ReadOptionsFileBindings(string path, GHKeyBindingCatalog catalog)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return GHOptionsFileBindings.Empty;
            return ParseOptionsFileBindings(File.ReadAllText(path, Utf8NoBom), catalog);
        }

        /* Reads the BINDINGS and number_pad options of an options file as parse_conf_file() and parse_config_line() do */
        public static GHOptionsFileBindings ParseOptionsFileBindings(string text, GHKeyBindingCatalog catalog)
        {
            List<GHOptionsFileBinding> items = new List<GHOptionsFileBinding>();
            List<GHOptionsFileKeptItem> kept = new List<GHOptionsFileKeptItem>();
            List<GHOptionsFileNumberPad> numberPad = new List<GHOptionsFileNumberPad>();
            int sequence = 0;

            foreach (ConfigStatement st in ReadStatements(text))
            {
                string name;
                string value;
                if (!SplitStatement(st.Text, out name, out value))
                    continue;

                if (MatchVarName(name, "BINDINGS", 4))
                {
                    string munged = MungSpaces(st.Text);
                    string mname;
                    string mvalue;
                    SplitStatement(munged, out mname, out mvalue);
                    if (mvalue.Length > 0 && mvalue[0] == ' ')
                        mvalue = mvalue.Substring(1);

                    if (st.InSection)
                    {
                        kept.Add(new GHOptionsFileKeptItem(st.FirstLine, mvalue, "inside a CHOOSE section"));
                        continue;
                    }

                    string[] parts = mvalue.Split(',');
                    int p;
                    for (p = parts.Length - 1; p >= 0; p--)
                    {
                        string item = parts[p];
                        int colon = item.IndexOf(':');
                        if (colon < 0)
                        {
                            kept.Add(new GHOptionsFileKeptItem(st.FirstLine, item.Trim(), "not a key binding"));
                            continue;
                        }
                        string keyText = item.Substring(0, colon);
                        string target = item.Substring(colon + 1).Trim(' ', '\t');
                        int key;
                        if (!GHKeyCode.TryParseClassic(keyText, out key))
                        {
                            kept.Add(new GHOptionsFileKeptItem(st.FirstLine, item.Trim(), "the key cannot be read"));
                            continue;
                        }
                        GHBindingTargetKind kind = catalog != null ? catalog.ClassifyTarget(target) : GHBindingTargetKind.Unknown;
                        if (kind == GHBindingTargetKind.Unknown)
                        {
                            string reason = target.StartsWith("menu_", StringComparison.Ordinal) ? "a menu command" : "not a command or a special key";
                            kept.Add(new GHOptionsFileKeptItem(st.FirstLine, item.Trim(), reason));
                            continue;
                        }
                        items.Add(new GHOptionsFileBinding(st.FirstLine, st.LastLine, sequence++, keyText.Trim(' ', '\t'), key, target, kind));
                    }
                }
                else if (MatchVarName(name, "OPTIONS", 4) && !st.InSection)
                {
                    string[] opts = value.Split(',');
                    int p;
                    for (p = opts.Length - 1; p >= 0; p--)
                    {
                        int np;
                        if (TryParseNumberPadOption(opts[p], out np))
                            numberPad.Add(new GHOptionsFileNumberPad(st.FirstLine, sequence++, np));
                    }
                }
            }
            return new GHOptionsFileBindings(items, kept, numberPad);
        }

        /* One option of an OPTIONS statement as parseoptions() reads number_pad: "number_pad" (1), "number_pad:N" for
           N -2 to 4, and "!number_pad" or "nonumber_pad" (0). False for other options and for values the engine
           rejects. */
        public static bool TryParseNumberPadOption(string option, out int value)
        {
            value = 0;
            if (option == null)
                return false;
            string opts = option.Trim();
            bool negated = false;
            while (opts.Length > 0 && (opts[0] == '!' || opts.StartsWith("no", StringComparison.OrdinalIgnoreCase)))
            {
                opts = opts[0] == '!' ? opts.Substring(1) : opts.Substring(2);
                negated = !negated;
            }

            int sep = IndexOfSeparator(opts);
            string optName = sep >= 0 ? opts.Substring(0, sep).TrimEnd() : opts;
            if (optName.Length < 10 || optName.Length > 10 || !string.Equals(optName, "number_pad", StringComparison.OrdinalIgnoreCase))
                return false;

            string op = sep >= 0 && sep + 1 < opts.Length ? opts.Substring(sep + 1) : null;
            if (op == null)
            {
                value = negated ? 0 : 1;
                return true;
            }
            if (negated)
                return false;

            int mode;
            if (!TryAtoi(op, out mode))
                mode = 0;
            if (mode < -2 || mode > 4 || (mode == 0 && op[0] != '0'))
                return false;
            value = mode;
            return true;
        }

        /* The engine's atoi(): leading white space, an optional sign and digits; false when no digit follows */
        private static bool TryAtoi(string s, out int value)
        {
            value = 0;
            int i = 0;
            while (i < s.Length && char.IsWhiteSpace(s[i]))
                i++;
            bool neg = false;
            if (i < s.Length && (s[i] == '-' || s[i] == '+'))
            {
                neg = s[i] == '-';
                i++;
            }
            int start = i;
            long v = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9' && v < 100000)
            {
                v = v * 10 + (s[i] - '0');
                i++;
            }
            if (i == start)
                return false;
            value = (int)(neg ? -v : v);
            return true;
        }

        /* parse_conf_file(): physical lines joined by a trailing '\', comments and blank lines dropped, [section]
           headers followed; CHOOSE statements are consumed. A statement after a section header is InSection. */
        private static List<ConfigStatement> ReadStatements(string text)
        {
            List<ConfigStatement> result = new List<ConfigStatement>();
            if (string.IsNullOrEmpty(text))
                return result;

            string[] lines = text.Split('\n');
            StringBuilder buf = new StringBuilder();
            int first = 0;
            int last = 0;
            bool inSection = false;
            int n;
            for (n = 0; n < lines.Length; n++)
            {
                if (n == lines.Length - 1 && lines[n].Length == 0)
                    break; /* the empty remainder after a final newline */

                string line = lines[n];
                if (line.Length > 0 && line[line.Length - 1] == '\r')
                    line = line.Substring(0, line.Length - 1);

                bool morelines = line.Length > 0 && line[line.Length - 1] == '\\';
                if (morelines)
                    line = line.Substring(0, line.Length - 1);
                line = line.TrimEnd(' ', '\t', '\r');
                string rest = line.TrimStart(' ', '\t', '\r');

                bool ignoreline = rest.Length == 0 || rest[0] == '#';
                bool oldline = buf.Length > 0;
                if (!ignoreline)
                {
                    if (buf.Length > 0)
                        buf.Append(' ');
                    else
                        first = n + 1;
                    buf.Append(rest);
                    last = n + 1;
                }
                if (morelines || (ignoreline && !oldline))
                    continue;

                string statement = buf.ToString();
                buf.Length = 0;

                if (IsConfigSection(statement))
                {
                    string section = statement.Substring(1, statement.LastIndexOf(']') - 1);
                    inSection = section.Length > 0;
                    continue;
                }

                string name;
                string value;
                if (SplitStatement(statement, out name, out value) && MatchVarName(name, "CHOOSE", 6))
                    continue;

                ConfigStatement st = new ConfigStatement();
                st.Text = statement;
                st.FirstLine = first;
                st.LastLine = last;
                st.InSection = inSection;
                result.Add(st);
            }
            return result;
        }

        private static bool IsConfigSection(string s)
        {
            int a = s.LastIndexOf(']');
            return a > 0 && s[0] == '[' && a == s.Length - 1;
        }

        /* find_optparam(): the name before the first '=' or ':' and the value after it */
        private static bool SplitStatement(string statement, out string name, out string value)
        {
            int sep = IndexOfSeparator(statement);
            if (sep < 0)
            {
                name = statement;
                value = "";
                return false;
            }
            name = statement.Substring(0, sep);
            value = statement.Substring(sep + 1);
            return true;
        }

        private static int IndexOfSeparator(string s)
        {
            int eq = s.IndexOf('=');
            int colon = s.IndexOf(':');
            if (eq < 0 || (colon >= 0 && colon < eq))
                return colon;
            return eq;
        }

        /* match_optname() with a value allowed: the name, without trailing white space, is a case-insensitive prefix
           of the variable at least minLength long */
        private static bool MatchVarName(string name, string variable, int minLength)
        {
            string n = name.TrimEnd(' ', '\t');
            return n.Length >= minLength && n.Length <= variable.Length
                && string.Compare(n, 0, variable, 0, n.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }

        /* mungspaces(): tabs to spaces, runs of spaces to one, no leading or trailing space */
        private static string MungSpaces(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            bool wasSpace = false;
            foreach (char ch in s)
            {
                char c = ch == '\t' ? ' ' : ch;
                if (c == ' ')
                {
                    if (wasSpace)
                        continue;
                    wasSpace = true;
                }
                else
                {
                    wasSpace = false;
                }
                sb.Append(c);
            }
            string r = sb.ToString();
            if (r.Length > 1)
                r = r.Trim(' ');
            return r;
        }

        /* ---------- keybindings.gnh ---------- */

        public static GHKeyBindingsFileReadResult ReadKeyBindingsFile(string path, GHKeyBindingCatalog catalog)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return new GHKeyBindingsFileReadResult(new GHEngineBindings(), new List<string>(), false, new List<string>());
            return ParseKeyBindingsText(File.ReadAllText(path, Utf8NoBom), catalog);
        }

        /* Reads keybindings.gnh. Lines that are not BINDINGS, unknown names and menu commands are dropped, and so is any
           binding on a byte of the eight travel and click keys, which rhack() takes before the binding. A command on a
           three-digit internal-key byte is an internal key; one whose byte has become a default key of the catalog is
           dropped and reported in MovedInternalCommands. */
        public static GHKeyBindingsFileReadResult ParseKeyBindingsText(string text, GHKeyBindingCatalog catalog)
        {
            GHEngineBindings bindings = new GHEngineBindings();
            List<string> diagnostics = new List<string>();
            List<string> moved = new List<string>();
            bool rewrite = false;
            ICollection<int> defaults = catalog != null ? catalog.AllDefaultKeyBytes() : new HashSet<int>();
            ICollection<int> clickBytes = catalog != null ? catalog.ClickAndTravelKeyBytes() : new HashSet<int>();

            foreach (ConfigStatement st in ReadStatements(text))
            {
                string name;
                string value;
                if (!SplitStatement(st.Text, out name, out value) || !MatchVarName(name, "BINDINGS", 4))
                {
                    diagnostics.Add(LinePrefix(st.FirstLine) + "only BINDINGS lines are allowed: " + st.Text);
                    rewrite = true;
                    continue;
                }

                string munged = MungSpaces(st.Text);
                string mname;
                string mvalue;
                SplitStatement(munged, out mname, out mvalue);
                if (mvalue.Length > 0 && mvalue[0] == ' ')
                    mvalue = mvalue.Substring(1);

                string[] parts = mvalue.Split(',');
                int p;
                for (p = parts.Length - 1; p >= 0; p--)
                {
                    string item = parts[p];
                    int colon = item.IndexOf(':');
                    int key;
                    if (colon < 0 || !GHKeyCode.TryParseClassic(item.Substring(0, colon), out key))
                    {
                        diagnostics.Add(LinePrefix(st.FirstLine) + "not a key binding: " + item.Trim());
                        rewrite = true;
                        continue;
                    }
                    string keyText = item.Substring(0, colon).Trim(' ', '\t');
                    string target = item.Substring(colon + 1).Trim(' ', '\t');
                    if (clickBytes.Contains(key))
                    {
                        diagnostics.Add(LinePrefix(st.FirstLine) + "the game uses " + keyText + " for map clicks and travel: " + item.Trim());
                        rewrite = true;
                        continue;
                    }
                    GHBindingTargetKind kind = catalog != null ? catalog.ClassifyTarget(target) : GHBindingTargetKind.Unknown;
                    switch (kind)
                    {
                    case GHBindingTargetKind.SpecialKey:
                        bindings.SetSpecialKey(target, key);
                        break;
                    case GHBindingTargetKind.Nothing:
                        bindings.SetCommand(key, target, false);
                        break;
                    case GHBindingTargetKind.Command:
                        {
                            bool isInternal = IsThreeDigits(keyText) && GHInternalKeys.IsCandidate(key);
                            if (isInternal && defaults.Contains(key))
                            {
                                diagnostics.Add(LinePrefix(st.FirstLine) + "the internal key of " + target + " is now a default key; it is moved");
                                moved.Add(target);
                                rewrite = true;
                                break;
                            }
                            bindings.SetCommand(key, target, isInternal);
                            break;
                        }
                    default:
                        diagnostics.Add(LinePrefix(st.FirstLine) + "unknown command: " + target);
                        rewrite = true;
                        break;
                    }
                }
            }
            return new GHKeyBindingsFileReadResult(bindings, diagnostics, rewrite, moved);
        }

        /* The text of keybindings.gnh: the header, then one BINDINGS line per binding, commands (and nothing) by byte,
           then special keys by byte. Internal keys are written as three decimal digits, other keys in their
           canonical form. */
        public static string FormatKeyBindingsText(GHEngineBindings bindings, string newline)
        {
            string nl = newline ?? Environment.NewLine;
            StringBuilder sb = new StringBuilder();
            sb.Append(HeaderComment).Append(nl);
            if (bindings == null)
                return sb.ToString();
            foreach (KeyValuePair<int, string> kv in bindings.Commands)
            {
                string keyText = bindings.IsInternal(kv.Key) ? kv.Key.ToString("D3", CultureInfo.InvariantCulture) : GHKeyCode.ClassicToText(kv.Key);
                sb.Append(BindingsPrefix).Append(keyText).Append(':').Append(kv.Value).Append(nl);
            }
            foreach (KeyValuePair<int, string> kv in bindings.SortedSpecialKeys())
                sb.Append(BindingsPrefix).Append(GHKeyCode.ClassicToText(kv.Key)).Append(':').Append(kv.Value).Append(nl);
            return sb.ToString();
        }

        /* Writes keybindings.gnh atomically; an empty model creates no file but replaces an existing one. With
           backupPath, the previous file is copied there first. Returns whether a file was written. */
        public static bool WriteKeyBindingsFile(string path, GHEngineBindings bindings, string newline, string backupPath = null)
        {
            if ((bindings == null || bindings.IsEmpty) && !File.Exists(path))
                return false;
            GHAtomicFile.WriteAllText(path, FormatKeyBindingsText(bindings, newline), backupPath);
            return true;
        }

        /* ---------- keymap.gnh ---------- */

        public static GHKeymapFileReadResult ReadKeymapFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return new GHKeymapFileReadResult(new List<GHKeyMapEntry>(), new List<string>(), false);
            return ParseKeymapText(File.ReadAllText(path, Utf8NoBom));
        }

        /* Reads keymap.gnh: KEYMAP=<key>:<target> lines; the key ends at the first ':'. Unparsable lines are dropped
           and reported. */
        public static GHKeymapFileReadResult ParseKeymapText(string text)
        {
            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>();
            List<string> diagnostics = new List<string>();
            bool rewrite = false;
            if (string.IsNullOrEmpty(text))
                return new GHKeymapFileReadResult(entries, diagnostics, false);

            string[] lines = text.Split('\n');
            int n;
            for (n = 0; n < lines.Length; n++)
            {
                string line = lines[n].TrimEnd('\r').Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;
                if (!line.StartsWith(KeymapPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    diagnostics.Add(LinePrefix(n + 1) + "not a KEYMAP line: " + line);
                    rewrite = true;
                    continue;
                }
                string body = line.Substring(KeymapPrefix.Length);
                int colon = body.IndexOf(':');
                GHKeyIdentity id;
                GHKeyTarget target;
                if (colon <= 0 || !GHKeyCode.TryParseKey(body.Substring(0, colon), out id) || id.IsPassThrough
                    || !GHKeyCode.TryParseTarget(body.Substring(colon + 1), out target))
                {
                    diagnostics.Add(LinePrefix(n + 1) + "cannot be read: " + line);
                    rewrite = true;
                    continue;
                }
                entries.Add(new GHKeyMapEntry(id, target));
            }
            return new GHKeymapFileReadResult(entries, diagnostics, rewrite);
        }

        /* The order keymap.gnh lists entries in: names while playing, choosing a location and choosing a direction,
           then movement, key:, interface actions and nothing */
        public static int EntryContextOrder(GHKeyMapEntry e)
        {
            switch (e.Target.Kind)
            {
            case GHKeyTargetKind.Name:
                switch (GHKeyCode.ContextOfName(e.Target.Name))
                {
                case GHKeyContextKind.Location: return 1;
                case GHKeyContextKind.Direction: return 2;
                default: return 0;
                }
            case GHKeyTargetKind.Move: return 3;
            case GHKeyTargetKind.Key: return 4;
            case GHKeyTargetKind.Gui: return 5;
            case GHKeyTargetKind.Nothing: return 6;
            default: return 7;
            }
        }

        /* The text of keymap.gnh: the header and one KEYMAP line per entry, by context and then key */
        public static string FormatKeymapText(IEnumerable<GHKeyMapEntry> entries, string newline)
        {
            string nl = newline ?? Environment.NewLine;
            List<GHKeyMapEntry> list = new List<GHKeyMapEntry>();
            if (entries != null)
            {
                foreach (GHKeyMapEntry e in entries)
                {
                    if (e != null && !string.IsNullOrEmpty(GHKeyCode.KeyToText(e.Key)) && !string.IsNullOrEmpty(GHKeyCode.TargetToText(e.Target)))
                        list.Add(e);
                }
            }
            list.Sort(CompareEntries);

            StringBuilder sb = new StringBuilder();
            sb.Append(HeaderComment).Append(nl);
            foreach (GHKeyMapEntry e in list)
                sb.Append(KeymapPrefix).Append(GHKeyCode.KeyToText(e.Key)).Append(':').Append(GHKeyCode.TargetToText(e.Target)).Append(nl);
            return sb.ToString();
        }

        private static int CompareEntries(GHKeyMapEntry a, GHKeyMapEntry b)
        {
            int c = EntryContextOrder(a).CompareTo(EntryContextOrder(b));
            if (c != 0)
                return c;
            c = string.CompareOrdinal(GHKeyCode.KeyToText(a.Key), GHKeyCode.KeyToText(b.Key));
            if (c != 0)
                return c;
            return string.CompareOrdinal(GHKeyCode.TargetToText(a.Target), GHKeyCode.TargetToText(b.Target));
        }

        /* Writes keymap.gnh atomically; an empty model creates no file but replaces an existing one. With backupPath,
           the previous file is copied there first. */
        public static bool WriteKeymapFile(string path, IEnumerable<GHKeyMapEntry> entries, string newline, string backupPath = null)
        {
            bool empty = true;
            if (entries != null)
            {
                using (IEnumerator<GHKeyMapEntry> en = entries.GetEnumerator())
                    empty = !en.MoveNext();
            }
            if (empty && !File.Exists(path))
                return false;
            GHAtomicFile.WriteAllText(path, FormatKeymapText(entries, newline), backupPath);
            return true;
        }

        /* ---------- macros.gnh ---------- */

        public static GHMacrosFileReadResult ReadMacrosFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return new GHMacrosFileReadResult(GHMacroSet.BuiltInOnly, new List<string>(), false);
            return ParseMacrosText(File.ReadAllText(path, Utf8NoBom));
        }

        /* Reads macros.gnh: MACRO=<id>:<steps>:<name> lines (GHMacro.TryParseLine). Unparsable lines and later lines
           with an id already read are dropped and reported. */
        public static GHMacrosFileReadResult ParseMacrosText(string text)
        {
            List<GHMacro> macros = new List<GHMacro>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            List<string> diagnostics = new List<string>();
            bool rewrite = false;
            string[] lines = (text ?? "").Split('\n');
            int n;
            for (n = 0; n < lines.Length; n++)
            {
                string line = lines[n].TrimEnd('\r').Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;
                GHMacro macro;
                string problem = null;
                if (!line.StartsWith(MacroPrefix, StringComparison.OrdinalIgnoreCase))
                    problem = "not a MACRO line: ";
                else if (!GHMacro.TryParseLine(line, out macro))
                    problem = "cannot be read: ";
                else if (!ids.Add(macro.Id))
                    problem = "a second macro with the same id: ";
                else
                    macros.Add(macro);
                if (problem != null)
                {
                    diagnostics.Add(LinePrefix(n + 1) + problem + line);
                    rewrite = true;
                }
            }
            return new GHMacrosFileReadResult(new GHMacroSet(macros), diagnostics, rewrite);
        }

        /* The text of macros.gnh: the header and one MACRO line per macro of the player's own, by name */
        public static string FormatMacrosText(GHMacroSet macros, string newline)
        {
            string nl = newline ?? Environment.NewLine;
            StringBuilder sb = new StringBuilder();
            sb.Append(HeaderComment).Append(nl);
            if (macros != null)
            {
                foreach (GHMacro macro in macros.UserMacros)
                    sb.Append(macro.ToLine()).Append(nl);
            }
            return sb.ToString();
        }

        /* Writes macros.gnh atomically; without macros of the player's own it creates no file but replaces an existing
           one. With backupPath, the previous file is copied there first. */
        public static bool WriteMacrosFile(string path, GHMacroSet macros, string newline, string backupPath = null)
        {
            if ((macros == null || macros.UserMacros.Count == 0) && !File.Exists(path))
                return false;
            GHAtomicFile.WriteAllText(path, FormatMacrosText(macros, newline), backupPath);
            return true;
        }

        /* ---------- Writing the files ---------- */

        /* Writes macros.gnh first, unless macros is null, and then the other two as the overload below does. When one of
           those fails, macros.gnh keeps its new content, since a macro without a key does nothing. */
        public static void WriteFiles(string keyBindingsPath, GHEngineBindings bindings, string keyBindingsBackupPath,
            string keymapPath, IEnumerable<GHKeyMapEntry> entries, string keymapBackupPath,
            string macrosPath, GHMacroSet macros, string macrosBackupPath, string newline)
        {
            if (macros != null)
                WriteMacrosFile(macrosPath, macros, newline, macrosBackupPath);
            WriteFiles(keyBindingsPath, bindings, keyBindingsBackupPath, keymapPath, entries, keymapBackupPath, newline);
        }

        /* Writes keybindings.gnh, unless bindings is null, and keymap.gnh, unless entries is null, as the two writers
           above do. When keymap.gnh cannot be written, keybindings.gnh gets its earlier content back, so that the files
           go on matching each other; the failure is then thrown. */
        public static void WriteFiles(string keyBindingsPath, GHEngineBindings bindings, string keyBindingsBackupPath,
            string keymapPath, IEnumerable<GHKeyMapEntry> entries, string keymapBackupPath, string newline)
        {
            bool existed = false;
            byte[] earlier = null;
            if (bindings != null)
            {
                existed = File.Exists(keyBindingsPath);
                if (existed && entries != null)
                    earlier = File.ReadAllBytes(keyBindingsPath);
                WriteKeyBindingsFile(keyBindingsPath, bindings, newline, keyBindingsBackupPath);
            }
            if (entries == null)
                return;
            try
            {
                WriteKeymapFile(keymapPath, entries, newline, keymapBackupPath);
            }
            catch
            {
                if (bindings != null)
                {
                    if (existed)
                        GHAtomicFile.WriteAllBytes(keyBindingsPath, earlier, null);
                    else if (File.Exists(keyBindingsPath))
                        File.Delete(keyBindingsPath);
                }
                throw;
            }
        }

        /* ---------- Deleting the screen's files ---------- */

        /* Deletes the files that exist and returns the paths of those that could not be deleted, with the reasons added
           to diagnostics. Each is tried as ReadAll tries a read, so a held file blocks the calling thread. */
        public static List<string> DeleteFiles(IEnumerable<string> paths, List<string> diagnostics)
        {
            List<string> failed = new List<string>();
            foreach (string path in paths)
            {
                string error;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)
                    || TryWithRetries(() => File.Delete(path), null, out error))
                    continue;
                failed.Add(path);
                if (diagnostics != null)
                    diagnostics.Add(Path.GetFileName(path) + ": " + error);
            }
            return failed;
        }

        private static bool IsThreeDigits(string s)
        {
            return s != null && s.Length == 3 && char.IsDigit(s[0]) && char.IsDigit(s[1]) && char.IsDigit(s[2])
                && s[0] <= '9' && s[1] <= '9' && s[2] <= '9';
        }

        private static string LinePrefix(int line)
        {
            return "line " + line.ToString(CultureInfo.InvariantCulture) + ": ";
        }
    }
}
