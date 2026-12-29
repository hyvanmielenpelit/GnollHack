using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GnollHackX
{
    /* One extcmdlist entry of the engine's key binding catalog */
    public sealed class GHCatalogCommand
    {
        public string Name { get; }
        public ulong Flags { get; }
        public int DefaultKey { get; }      /* 0 for none */
        public string Description { get; }
        public int Index { get; }           /* position in extcmdlist */

        public GHCatalogCommand(string name, ulong flags, int defaultKey, string description, int index)
        {
            Name = name;
            Flags = flags;
            DefaultKey = defaultKey;
            Description = description ?? "";
            Index = index;
        }

        public bool IsWizardMode
        {
            get { return (Flags & GHKeyBindingCatalog.WizModeCmd) != 0; }
        }

        public bool IsNotAvailable
        {
            get { return (Flags & GHKeyBindingCatalog.CmdNotAvailable) != 0; }
        }

        /* Runs only in casual, explore or wizard mode */
        public bool IsCasualMode
        {
            get { return (Flags & GHKeyBindingCatalog.CasualModeCmd) != 0; }
        }

        public override string ToString()
        {
            return Name;
        }
    }

    /* One extra default binding of commands_init(); the command may be missing from the build */
    public sealed class GHCatalogExtraBinding
    {
        public int Key { get; }
        public string CommandName { get; }
        public int Index { get; }

        public GHCatalogExtraBinding(int key, string commandName, int index)
        {
            Key = key;
            CommandName = commandName;
            Index = index;
        }
    }

    /* One spkeys_binds entry; unnamed entries are the travel and click keys the GUI sends */
    public sealed class GHCatalogSpecialKey
    {
        public string Name { get; }         /* "" for an unnamed entry */
        public int Nhkf { get; }
        public int DefaultKey { get; }
        public GHKeyContextKind Context { get; }
        public int Index { get; }

        public GHCatalogSpecialKey(string name, int nhkf, int defaultKey, int index)
        {
            Name = name ?? "";
            Nhkf = nhkf;
            DefaultKey = defaultKey;
            Context = GHKeyCode.ContextOfName(Name);
            Index = index;
        }

        public bool IsNamed
        {
            get { return Name.Length > 0; }
        }

        public override string ToString()
        {
            return IsNamed ? Name : "#" + Nhkf.ToString(CultureInfo.InvariantCulture);
        }
    }

    /* Where an engine binding comes from */
    public struct GHBindingOrigin : IEquatable<GHBindingOrigin>
    {
        public GHKeyBindingSource Source { get; }
        public int Line { get; }            /* the options-file line; 0 otherwise */

        public GHBindingOrigin(GHKeyBindingSource source, int line)
        {
            Source = source;
            Line = line;
        }

        public static GHBindingOrigin Default
        {
            get { return new GHBindingOrigin(GHKeyBindingSource.Default, 0); }
        }

        public static GHBindingOrigin ThisScreen
        {
            get { return new GHBindingOrigin(GHKeyBindingSource.ThisScreen, 0); }
        }

        public static GHBindingOrigin OptionsFile(int line)
        {
            return new GHBindingOrigin(GHKeyBindingSource.OptionsFile, line);
        }

        public bool Equals(GHBindingOrigin other)
        {
            return Source == other.Source && Line == other.Line;
        }

        public override bool Equals(object obj)
        {
            return obj is GHBindingOrigin && Equals((GHBindingOrigin)obj);
        }

        public override int GetHashCode()
        {
            return ((int)Source * 397) ^ Line;
        }
    }

    /* What a BINDINGS item binds */
    public enum GHBindingTargetKind
    {
        Unknown = 0,    /* neither a command nor a special key: a menu command or an error */
        Command,
        SpecialKey,
        Nothing,
    }

    /* The engine's key binding catalog (LibGetKeyBindingCatalog, format version 1): the commands of extcmdlist in table
       order, the extra defaults of commands_init() and every spkeys_binds entry. Immutable. */
    public sealed class GHKeyBindingCatalog
    {
        public const int FormatVersion = 1;

        /* extcmdlist flags (include/func_tab.h) */
        public const ulong IfBuried = 0x0001;
        public const ulong Autocomplete = 0x0002;
        public const ulong WizModeCmd = 0x0004;
        public const ulong GeneralCmd = 0x0008;
        public const ulong CmdNotAvailable = 0x0010;
        public const ulong CasualModeCmd = 0x0400;

        /* nh_keyfunc values (include/flag.h) the engine tests by number */
        public const int NhkfEsc = 0;
        public const int NhkfDoAgain = 1;
        public const int NhkfDoAgain2 = 2;
        public const int NhkfReqMenu = 3;
        public const int NhkfRun = 4;
        public const int NhkfRun2 = 5;
        public const int NhkfRush = 6;
        public const int NhkfFight = 7;
        public const int NhkfFight2 = 8;
        public const int NhkfNoPickup = 9;
        public const int NhkfRunNoPickup = 10;
        public const int NhkfDoInv = 11;
        public const int NhkfDoSeeWorn = 12;
        public const int NhkfClickPole = 20;
        public const int NhkfRedraw = 21;
        public const int NhkfRedraw2 = 22;
        public const int NhkfCount = 26;
        public const int NhkfCount2 = 27;

        private readonly GHCatalogCommand[] _commands;
        private readonly GHCatalogExtraBinding[] _extraBindings;
        private readonly GHCatalogSpecialKey[] _specialKeys;
        private readonly Dictionary<string, GHCatalogCommand> _commandsByName = new Dictionary<string, GHCatalogCommand>(StringComparer.Ordinal);
        private readonly Dictionary<string, GHCatalogSpecialKey> _specialKeysByName = new Dictionary<string, GHCatalogSpecialKey>(StringComparer.Ordinal);
        private readonly int _spkeyCount;

        private GHKeyBindingCatalog(List<GHCatalogCommand> commands, List<GHCatalogExtraBinding> extra, List<GHCatalogSpecialKey> specials)
        {
            _commands = commands.ToArray();
            _extraBindings = extra.ToArray();
            _specialKeys = specials.ToArray();
            foreach (GHCatalogCommand c in _commands)
            {
                if (!_commandsByName.ContainsKey(c.Name))
                    _commandsByName[c.Name] = c;
            }
            int max = -1;
            foreach (GHCatalogSpecialKey s in _specialKeys)
            {
                if (s.IsNamed && !_specialKeysByName.ContainsKey(s.Name))
                    _specialKeysByName[s.Name] = s;
                if (s.Nhkf > max)
                    max = s.Nhkf;
            }
            _spkeyCount = max + 1;
        }

        public IReadOnlyList<GHCatalogCommand> Commands
        {
            get { return _commands; }
        }

        public IReadOnlyList<GHCatalogExtraBinding> ExtraBindings
        {
            get { return _extraBindings; }
        }

        /* Every spkeys_binds entry in table order, unnamed ones included */
        public IReadOnlyList<GHCatalogSpecialKey> SpecialKeys
        {
            get { return _specialKeys; }
        }

        /* The size of the engine's Cmd.spkeys[] as far as the catalog knows it */
        public int SpecialKeyCount
        {
            get { return _spkeyCount; }
        }

        /* Reads a catalog; throws FormatException for a missing or different version or a malformed record */
        public static GHKeyBindingCatalog Parse(string text)
        {
            GHKeyBindingCatalog catalog;
            string error;
            if (!TryParse(text, out catalog, out error))
                throw new FormatException(error);
            return catalog;
        }

        public static GHKeyBindingCatalog Load(string path)
        {
            return Parse(File.ReadAllText(path, new UTF8Encoding(false)));
        }

        public static bool TryParse(string text, out GHKeyBindingCatalog catalog, out string error)
        {
            catalog = null;
            error = null;
            if (string.IsNullOrEmpty(text))
            {
                error = "The key binding catalog is empty.";
                return false;
            }

            List<GHCatalogCommand> commands = new List<GHCatalogCommand>();
            List<GHCatalogExtraBinding> extra = new List<GHCatalogExtraBinding>();
            List<GHCatalogSpecialKey> specials = new List<GHCatalogSpecialKey>();
            bool versionSeen = false;
            string[] lines = text.Split('\n');
            int lineNo;
            for (lineNo = 0; lineNo < lines.Length; lineNo++)
            {
                string line = lines[lineNo].TrimEnd('\r');
                if (line.Length == 0 || line[0] == '\0')
                    continue;
                string[] f = line.Split('\t');
                if (!versionSeen)
                {
                    int version;
                    if (f[0] != "V" || f.Length < 2 || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out version))
                    {
                        error = "The key binding catalog does not start with its version.";
                        return false;
                    }
                    if (version != FormatVersion)
                    {
                        error = "The key binding catalog has version " + version.ToString(CultureInfo.InvariantCulture)
                            + "; version " + FormatVersion.ToString(CultureInfo.InvariantCulture) + " is supported.";
                        return false;
                    }
                    versionSeen = true;
                    continue;
                }

                switch (f[0])
                {
                case "C":
                    {
                        ulong flags;
                        int key;
                        if (f.Length < 4 || f[1].Length == 0
                            || !ulong.TryParse(f[2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out flags)
                            || !TryParseKey(f[3], out key))
                        {
                            error = "Malformed command record on line " + (lineNo + 1).ToString(CultureInfo.InvariantCulture) + ".";
                            return false;
                        }
                        commands.Add(new GHCatalogCommand(f[1], flags, key, f.Length > 4 ? f[4] : "", commands.Count));
                        break;
                    }
                case "E":
                    {
                        int key;
                        if (f.Length < 3 || f[2].Length == 0 || !TryParseKey(f[1], out key))
                        {
                            error = "Malformed extra binding record on line " + (lineNo + 1).ToString(CultureInfo.InvariantCulture) + ".";
                            return false;
                        }
                        extra.Add(new GHCatalogExtraBinding(key, f[2], extra.Count));
                        break;
                    }
                case "S":
                    {
                        int nhkf, key;
                        if (f.Length < 4 || !int.TryParse(f[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out nhkf)
                            || nhkf < 0 || !TryParseKey(f[3], out key))
                        {
                            error = "Malformed special key record on line " + (lineNo + 1).ToString(CultureInfo.InvariantCulture) + ".";
                            return false;
                        }
                        specials.Add(new GHCatalogSpecialKey(f[1], nhkf, key, specials.Count));
                        break;
                    }
                default:
                    break; /* a record type this reader does not know */
                }
            }

            if (!versionSeen)
            {
                error = "The key binding catalog has no version.";
                return false;
            }
            catalog = new GHKeyBindingCatalog(commands, extra, specials);
            return true;
        }

        private static bool TryParseKey(string text, out int key)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out key))
                return false;
            if (key < 0)
                key &= 0xFF;
            return key >= 0 && key <= 255;
        }

        /* Null when no command has the name */
        public GHCatalogCommand GetCommand(string name)
        {
            GHCatalogCommand c;
            return name != null && _commandsByName.TryGetValue(name, out c) ? c : null;
        }

        /* Null when no named special key has the name */
        public GHCatalogSpecialKey GetSpecialKey(string name)
        {
            GHCatalogSpecialKey s;
            return name != null && _specialKeysByName.TryGetValue(name, out s) ? s : null;
        }

        /* The first special key with the NHKF value; null when none */
        public GHCatalogSpecialKey GetSpecialKeyByNhkf(int nhkf)
        {
            foreach (GHCatalogSpecialKey s in _specialKeys)
            {
                if (s.Nhkf == nhkf)
                    return s;
            }
            return null;
        }

        /* The NHKF value of a named special key; -1 when the name is not one */
        public int GetSpecialKeyNhkf(string name)
        {
            GHCatalogSpecialKey s = GetSpecialKey(name);
            return s != null ? s.Nhkf : -1;
        }

        public bool IsSpecialKey(string name)
        {
            return GetSpecialKey(name) != null;
        }

        public bool IsCommand(string name)
        {
            return GetCommand(name) != null;
        }

        /* What a BINDINGS target names, decided as parsebindings() does: a special key first, then "nothing" and the
           commands; anything else (menu commands, unknown names) is Unknown */
        public GHBindingTargetKind ClassifyTarget(string target)
        {
            if (string.IsNullOrEmpty(target))
                return GHBindingTargetKind.Unknown;
            if (IsSpecialKey(target))
                return GHBindingTargetKind.SpecialKey;
            if (target == GHKeyCode.NothingTargetName)
                return GHBindingTargetKind.Nothing;
            if (IsCommand(target))
                return GHBindingTargetKind.Command;
            return GHBindingTargetKind.Unknown;
        }

        /* Every default key of the catalog: each command's key, each extra default and each special key, named or not */
        public ICollection<int> AllDefaultKeyBytes()
        {
            HashSet<int> result = new HashSet<int>();
            foreach (GHCatalogCommand c in _commands)
            {
                if (c.DefaultKey > 0)
                    result.Add(c.DefaultKey);
            }
            foreach (GHCatalogExtraBinding e in _extraBindings)
            {
                if (e.Key > 0)
                    result.Add(e.Key);
            }
            foreach (GHCatalogSpecialKey s in _specialKeys)
            {
                if (s.DefaultKey > 0)
                    result.Add(s.DefaultKey);
            }
            return result;
        }

        /* The default Cmd.spkeys[] of reset_commands(TRUE), indexed by NHKF */
        public int[] DefaultSpecialKeys()
        {
            int[] spkeys = new int[_spkeyCount];
            foreach (GHCatalogSpecialKey s in _specialKeys)
                spkeys[s.Nhkf] = s.DefaultKey;
            return spkeys;
        }

        /* Whether rhack() or parse() takes the special key's byte before the command table in the scheme:
           Escape, the repeat keys, reqmenu and the prefixes and travel and click keys of ch2spkeys(NHKF_RUN,
           NHKF_CLICKPOLE); run.numpad, fight.numpad, doinv and doseeworn only with number_pad; the count keys
           only with number_pad or the GnollHack layout. Redraw keys and prompt keys are not taken while playing. */
        public static bool IsActiveInPlay(int nhkf, GHMovementScheme scheme)
        {
            bool numPad = scheme != null && scheme.NumPad;
            if (nhkf >= NhkfEsc && nhkf <= NhkfReqMenu)
                return true;
            if (nhkf >= NhkfRun && nhkf <= NhkfClickPole)
            {
                if (nhkf == NhkfRun2 || nhkf == NhkfFight2 || nhkf == NhkfDoInv || nhkf == NhkfDoSeeWorn)
                    return numPad;
                return true;
            }
            if (nhkf == NhkfCount || nhkf == NhkfCount2)
                return scheme != null && scheme.UsesCountKey;
            return false;
        }

        /* The current byte of the special key that a command button's default code stands for, from specialKeys, the
           running game's Cmd.spkeys[] by NHKF; 0 when the code is an ordinary command's or the byte is not known */
        public static int ButtonSpecialKeyByte(int command, int[] specialKeys)
        {
            int nhkf;
            switch (command)
            {
            case 0x01: /* Ctrl+A */
                nhkf = NhkfDoAgain;
                break;
            case 'F':
                nhkf = NhkfFight;
                break;
            default:
                return 0;
            }
            if (specialKeys == null || nhkf >= specialKeys.Length)
                return 0;
            int b = specialKeys[nhkf];
            return b > 0 && b <= 255 ? b : 0;
        }

        /* The keys after which rhack() reads a second key: run, rush, fight and the no-pickup keys (with number_pad
           also run.numpad and fight.numpad, as IsActiveInPlay says) */
        public static bool IsPrefix(int nhkf)
        {
            return nhkf == NhkfRun || nhkf == NhkfRun2 || nhkf == NhkfRush || nhkf == NhkfFight || nhkf == NhkfFight2
                || nhkf == NhkfNoPickup || nhkf == NhkfRunNoPickup;
        }

        /* ch2spkeys(b, NHKF_RUN, NHKF_CLICKPOLE): the first special key of that range whose byte is b; -1 for none.
           rhack() acts on that key alone, and when the scheme turns it off the byte goes to the command table. */
        public static int FirstChainKey(int[] spkeys, int b)
        {
            if (spkeys == null || b <= 0 || b > 255)
                return -1;
            int i;
            for (i = NhkfRun; i <= NhkfClickPole && i < spkeys.Length; i++)
            {
                if (spkeys[i] == b)
                    return i;
            }
            return -1;
        }

        /* rhack() reads reqmenu only after a prefix, on the byte of that prefix: true when reqmenu's byte is one rhack()
           takes as an active prefix in the scheme */
        public static bool IsReqMenuEffective(int[] spkeys, GHMovementScheme scheme)
        {
            if (spkeys == null || NhkfReqMenu >= spkeys.Length)
                return false;
            int k = FirstChainKey(spkeys, spkeys[NhkfReqMenu]);
            return k >= 0 && IsPrefix(k) && IsActiveInPlay(k, scheme);
        }

        /* Whether rhack() or parse() acts on the special key while playing: IsActiveInPlay, reqmenu only when
           IsReqMenuEffective, and of the keys of ch2spkeys() only the first on its byte */
        public static bool IsEffectiveInPlay(int nhkf, int[] spkeys, GHMovementScheme scheme)
        {
            if (spkeys == null || nhkf < 0 || nhkf >= spkeys.Length)
                return false;
            int b = spkeys[nhkf];
            if (b <= 0 || b > 255 || !IsActiveInPlay(nhkf, scheme))
                return false;
            if (nhkf == NhkfReqMenu)
                return IsReqMenuEffective(spkeys, scheme);
            if (nhkf >= NhkfRun && nhkf <= NhkfClickPole)
                return FirstChainKey(spkeys, b) == nhkf;
            return true;
        }

        /* One of the eight unnamed travel and click keys the GUI sends while playing; no BINDINGS line can move them */
        public static bool IsClickOrTravelKey(GHCatalogSpecialKey s)
        {
            return s != null && !s.IsNamed && s.Nhkf >= NhkfRun && s.Nhkf <= NhkfClickPole;
        }

        /* The bytes of the eight unnamed travel and click keys */
        public ICollection<int> ClickAndTravelKeyBytes()
        {
            HashSet<int> result = new HashSet<int>();
            foreach (GHCatalogSpecialKey s in _specialKeys)
            {
                if (IsClickOrTravelKey(s) && s.DefaultKey > 0)
                    result.Add(s.DefaultKey);
            }
            return result;
        }

        /* The bytes of the special keys a command cannot run from while playing, for an effective spkeys table
           indexed by NHKF and a scheme */
        public ICollection<int> PlaySpecialKeyBytes(int[] spkeys, GHMovementScheme scheme)
        {
            HashSet<int> result = new HashSet<int>();
            if (spkeys == null)
                return result;
            foreach (GHCatalogSpecialKey s in _specialKeys)
            {
                if (s.Context != GHKeyContextKind.Play || !IsEffectiveInPlay(s.Nhkf, spkeys, scheme))
                    continue;
                result.Add(spkeys[s.Nhkf]);
            }
            return result;
        }

        /* Cmd.commands[] and Cmd.spkeys[] after reset_commands(TRUE): each command's key in table order, then the
           extra defaults in order, and the special keys; no scheme applied yet (the Vi-keys direction keys are
           still bound) */
        public GHEngineKeyTable CreateBaseTable()
        {
            GHEngineKeyTable table = new GHEngineKeyTable(this);
            foreach (GHCatalogCommand c in _commands)
            {
                if (c.DefaultKey > 0)
                    table.SetCommandRaw(c.DefaultKey, c.Name, GHBindingOrigin.Default);
            }
            foreach (GHCatalogExtraBinding e in _extraBindings)
                table.BindKey(e.Key, e.CommandName, GHBindingOrigin.Default);
            foreach (GHCatalogSpecialKey s in _specialKeys)
                table.BindSpecialKeyRaw(s.Nhkf, s.DefaultKey, GHBindingOrigin.Default);
            return table;
        }

        /* The engine's default table for a scheme, as a game start sets it up before the options file:
           reset_commands(TRUE), then reset_commands(FALSE) with the scheme (its swaps and the unbinding of its eight
           direction keys) */
        public GHEngineKeyTable CreateDefaultTable(GHMovementScheme scheme)
        {
            GHEngineKeyTable table = CreateBaseTable();
            table.ApplyScheme(scheme ?? GHMovementSchemes.NumberPad);
            return table;
        }
    }

    /* A simulation of the engine's Cmd.commands[256] and Cmd.spkeys[] with reset_commands() semantics, and the
       origin of every binding. Mutable; Clone gives an independent copy. */
    public sealed class GHEngineKeyTable
    {
        /* reset_commands()'s ylist: y, Y, C('y'), M('y'), M('Y'), M(C('y')); each is swapped with the byte after it */
        private static readonly int[] YList = { 'y', 'Y', 0x19, 0xF9, 0xD9, 0x99 };

        private readonly GHKeyBindingCatalog _catalog;
        private readonly string[] _commands = new string[256];
        private readonly GHBindingOrigin[] _origins = new GHBindingOrigin[256];
        private readonly int[] _spkeys;
        private readonly GHBindingOrigin[] _spkeyOrigins;
        private readonly string[] _backDirCmd = new string[8];
        private readonly GHBindingOrigin[] _backDirOrigins = new GHBindingOrigin[8];
        private bool _backed;
        private bool _swapYz;
        private bool _pcHack;
        private bool _phone;
        private GHMovementScheme _scheme;

        internal GHEngineKeyTable(GHKeyBindingCatalog catalog)
        {
            _catalog = catalog;
            _spkeys = new int[Math.Max(catalog.SpecialKeyCount, 1)];
            _spkeyOrigins = new GHBindingOrigin[_spkeys.Length];
            int i;
            for (i = 0; i < 256; i++)
                _origins[i] = GHBindingOrigin.Default;
            for (i = 0; i < _spkeyOrigins.Length; i++)
                _spkeyOrigins[i] = GHBindingOrigin.Default;
            _scheme = GHMovementScheme.FromOptions(false, 0);
        }

        private GHEngineKeyTable(GHEngineKeyTable other)
        {
            _catalog = other._catalog;
            Array.Copy(other._commands, _commands, 256);
            Array.Copy(other._origins, _origins, 256);
            _spkeys = (int[])other._spkeys.Clone();
            _spkeyOrigins = (GHBindingOrigin[])other._spkeyOrigins.Clone();
            Array.Copy(other._backDirCmd, _backDirCmd, 8);
            Array.Copy(other._backDirOrigins, _backDirOrigins, 8);
            _backed = other._backed;
            _swapYz = other._swapYz;
            _pcHack = other._pcHack;
            _phone = other._phone;
            _scheme = other._scheme;
        }

        public GHKeyBindingCatalog Catalog
        {
            get { return _catalog; }
        }

        /* The scheme reset_commands() last set up */
        public GHMovementScheme Scheme
        {
            get { return _scheme; }
        }

        public GHEngineKeyTable Clone()
        {
            return new GHEngineKeyTable(this);
        }

        /* The command bound to a byte; null for none */
        public string GetCommand(int b)
        {
            return b > 0 && b <= 255 ? _commands[b] : null;
        }

        public GHBindingOrigin GetOrigin(int b)
        {
            return b > 0 && b <= 255 ? _origins[b] : GHBindingOrigin.Default;
        }

        /* The byte of a special key by NHKF; 0 for none or an unknown NHKF */
        public int GetSpecialKey(int nhkf)
        {
            return nhkf >= 0 && nhkf < _spkeys.Length ? _spkeys[nhkf] : 0;
        }

        /* The byte of a named special key; 0 when the name is not one */
        public int GetSpecialKey(string name)
        {
            return GetSpecialKey(_catalog.GetSpecialKeyNhkf(name));
        }

        public GHBindingOrigin GetSpecialKeyOrigin(int nhkf)
        {
            return nhkf >= 0 && nhkf < _spkeyOrigins.Length ? _spkeyOrigins[nhkf] : GHBindingOrigin.Default;
        }

        /* A copy of Cmd.spkeys[], indexed by NHKF */
        public int[] GetSpecialKeys()
        {
            return (int[])_spkeys.Clone();
        }

        /* bind_key(): a command name or "nothing"; false (and no change) for an unknown name or a byte outside 1-255 */
        public bool BindKey(int key, string command, GHBindingOrigin origin)
        {
            if (key <= 0 || key > 255 || command == null)
                return false;
            if (command == GHKeyCode.NothingTargetName)
            {
                SetCommandRaw(key, null, origin);
                return true;
            }
            if (!_catalog.IsCommand(command))
                return false;
            SetCommandRaw(key, command, origin);
            return true;
        }

        /* bind_specialkey(): false for a name that is not a named special key */
        public bool BindSpecialKey(int key, string name, GHBindingOrigin origin)
        {
            GHCatalogSpecialKey s = _catalog.GetSpecialKey(name);
            if (s == null || key <= 0 || key > 255)
                return false;
            BindSpecialKeyRaw(s.Nhkf, key, origin);
            return true;
        }

        /* One BINDINGS item as parsebindings() applies it: a special key, else a command or nothing; menu commands
           and unknown names change nothing */
        public GHBindingTargetKind Bind(int key, string target, GHBindingOrigin origin)
        {
            GHBindingTargetKind kind = _catalog.ClassifyTarget(target);
            switch (kind)
            {
            case GHBindingTargetKind.SpecialKey:
                return BindSpecialKey(key, target, origin) ? kind : GHBindingTargetKind.Unknown;
            case GHBindingTargetKind.Command:
            case GHBindingTargetKind.Nothing:
                return BindKey(key, target, origin) ? kind : GHBindingTargetKind.Unknown;
            default:
                return GHBindingTargetKind.Unknown;
            }
        }

        internal void SetCommandRaw(int key, string command, GHBindingOrigin origin)
        {
            _commands[key] = command;
            _origins[key] = origin;
        }

        internal void BindSpecialKeyRaw(int nhkf, int key, GHBindingOrigin origin)
        {
            if (nhkf < 0 || nhkf >= _spkeys.Length)
                return;
            _spkeys[nhkf] = key;
            _spkeyOrigins[nhkf] = origin;
        }

        /* reset_commands(FALSE) for a scheme: the direction keys unbound last time get their commands back, the y/z,
           pcHack and phone swaps are toggled relative to the current state, and the scheme's eight direction keys
           are unbound */
        public void ApplyScheme(GHMovementScheme target)
        {
            if (target == null)
                return;
            int i;
            if (_backed)
            {
                for (i = 0; i < 8; i++)
                {
                    int d = _scheme.GetDirchar(i);
                    if (d > 0 && d <= 255)
                    {
                        _commands[d] = _backDirCmd[i];
                        _origins[d] = _backDirOrigins[i];
                    }
                }
            }

            if (target.SwapYz != _swapYz)
            {
                _swapYz = target.SwapYz;
                for (i = 0; i < YList.Length; i++)
                    Swap(YList[i], YList[i] + 1);
            }

            if (target.PcHackCompat != _pcHack)
            {
                _pcHack = target.PcHackCompat;
                Swap('5', 0xB5);
                if (_pcHack)
                    SetCommandRaw(0xB0, _commands['I'], _origins['I']);
                else
                    SetCommandRaw(0xB0, null, GHBindingOrigin.Default);
            }

            if (target.PhoneLayout != _phone)
            {
                _phone = target.PhoneLayout;
                for (i = 0; i < 3; i++)
                {
                    Swap('1' + i, '7' + i);
                    Swap(0xB1 + i, 0xB7 + i);
                }
            }

            _scheme = target;
            for (i = 0; i < 8; i++)
            {
                int d = target.GetDirchar(i);
                if (d <= 0 || d > 255)
                    continue;
                _backDirCmd[i] = _commands[d];
                _backDirOrigins[i] = _origins[d];
                SetCommandRaw(d, null, GHBindingOrigin.Default);
            }
            _backed = true;
        }

        private void Swap(int a, int b)
        {
            string c = _commands[a];
            GHBindingOrigin o = _origins[a];
            _commands[a] = _commands[b];
            _origins[a] = _origins[b];
            _commands[b] = c;
            _origins[b] = o;
        }

        /* The bytes bound to a command, ascending */
        public List<int> BytesOf(string command)
        {
            List<int> result = new List<int>();
            if (command == null)
                return result;
            int b;
            for (b = 1; b <= 255; b++)
            {
                if (string.Equals(_commands[b], command, StringComparison.Ordinal))
                    result.Add(b);
            }
            return result;
        }

        /* The bytes of the special keys a command cannot run from while playing, in the current scheme */
        public ICollection<int> PlaySpecialKeyBytes()
        {
            return _catalog.PlaySpecialKeyBytes(_spkeys, _scheme);
        }

        /* The byte the command runs from while playing (GHMovementSchemes.ChooseUsableByte); 0 when none.
           Bytes in exclude are left out. */
        public int UsableByte(string command, ICollection<int> exclude = null)
        {
            List<int> bytes = BytesOf(command);
            if (exclude != null && exclude.Count > 0)
                bytes.RemoveAll(x => exclude.Contains(x));
            return GHMovementSchemes.ChooseUsableByte(bytes, _scheme, PlaySpecialKeyBytes());
        }

        /* The named special keys of a context whose byte is b; in Play only those rhack() and parse() act on in the
           current scheme (GHKeyBindingCatalog.IsEffectiveInPlay) */
        public List<GHCatalogSpecialKey> SpecialKeysOn(int b, GHKeyContextKind context)
        {
            List<GHCatalogSpecialKey> result = new List<GHCatalogSpecialKey>();
            if (b <= 0 || b > 255)
                return result;
            foreach (GHCatalogSpecialKey s in _catalog.SpecialKeys)
            {
                if (!s.IsNamed || s.Context != context || s.Nhkf >= _spkeys.Length || _spkeys[s.Nhkf] != b)
                    continue;
                if (context == GHKeyContextKind.Play && !GHKeyBindingCatalog.IsEffectiveInPlay(s.Nhkf, _spkeys, _scheme))
                    continue;
                result.Add(s);
            }
            return result;
        }

        /* The named special keys of a context whose byte is b, whether the scheme turns them on or not */
        public List<GHCatalogSpecialKey> AllSpecialKeysOn(int b, GHKeyContextKind context)
        {
            List<GHCatalogSpecialKey> result = new List<GHCatalogSpecialKey>();
            if (b <= 0 || b > 255)
                return result;
            foreach (GHCatalogSpecialKey s in _catalog.SpecialKeys)
            {
                if (s.IsNamed && s.Context == context && s.Nhkf < _spkeys.Length && _spkeys[s.Nhkf] == b)
                    result.Add(s);
            }
            return result;
        }

        /* Whether rhack() takes b as one of the eight unnamed travel and click keys: the first key of ch2spkeys() on b */
        public bool IsClickOrTravelByte(int b)
        {
            int k = GHKeyBindingCatalog.FirstChainKey(_spkeys, b);
            return k >= 0 && GHKeyBindingCatalog.IsClickOrTravelKey(_catalog.GetSpecialKeyByNhkf(k));
        }

        /* Whether rhack() takes b as an active prefix, so that reqmenu works on it */
        public bool IsPrefixByte(int b)
        {
            int k = GHKeyBindingCatalog.FirstChainKey(_spkeys, b);
            return k >= 0 && GHKeyBindingCatalog.IsPrefix(k) && GHKeyBindingCatalog.IsActiveInPlay(k, _scheme);
        }

        /* Whether reqmenu works in the current scheme: its byte is also an active prefix's */
        public bool IsReqMenuEffective()
        {
            return GHKeyBindingCatalog.IsReqMenuEffective(_spkeys, _scheme);
        }

        /* Whether any special key, named or not, has the byte */
        public bool IsSpecialKeyByte(int b)
        {
            int i;
            for (i = 0; i < _spkeys.Length; i++)
            {
                if (_spkeys[i] == b)
                    return true;
            }
            return false;
        }
    }
}
