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
            name = null;
            savedUtc = null;
            snapshot = null;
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
                if (engine.Diagnostics != null)
                    messages.AddRange(engine.Diagnostics);
                if (frontend.Diagnostics != null)
                    messages.AddRange(frontend.Diagnostics);

                name = readName;
                savedUtc = readSaved;
                snapshot = new GHKeyBindingSnapshot(viKeys, engine.Bindings, frontend.Entries);
                return true;
            }
            catch (Exception ex)
            {
                messages.Add(ex.Message);
                name = null;
                savedUtc = null;
                snapshot = null;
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
}
