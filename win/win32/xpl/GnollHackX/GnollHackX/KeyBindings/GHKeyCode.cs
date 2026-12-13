using System;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* What a keymap.gnh entry does */
    public enum GHKeyTargetKind
    {
        None = 0,
        Name,       /* a command or a special key, by name; which one it is is decided when it is used */
        Move,       /* move.<d>, move.<d>.far, move.<d>.run, move.up, move.down */
        Key,        /* key:<classic key text>: one engine byte */
        Gui,        /* gui.<action>: an interface action */
        Nothing,    /* the key does nothing on the game path */
    }

    public enum GHMoveMode
    {
        Step = 0,
        Far,
        Run,
    }

    /* Directions in the order of the engine's dirchars */
    public enum GHMoveDir
    {
        W = 0,
        NW,
        N,
        NE,
        E,
        SE,
        S,
        SW,
        Up,
        Down,
    }

    /* The target of a keymap.gnh entry. Name holds the command or special key name for Kind.Name and the full
       gui.<action> name for Kind.Gui; Byte holds the engine byte for Kind.Key. */
    public struct GHKeyTarget : IEquatable<GHKeyTarget>
    {
        public GHKeyTargetKind Kind { get; }
        public string Name { get; }
        public GHMoveDir Dir { get; }
        public GHMoveMode Mode { get; }
        public int Byte { get; }
        public GHGuiAction Gui { get; }

        private GHKeyTarget(GHKeyTargetKind kind, string name, GHMoveDir dir, GHMoveMode mode, int b, GHGuiAction gui)
        {
            Kind = kind;
            Name = name;
            Dir = dir;
            Mode = mode;
            Byte = b;
            Gui = gui;
        }

        public static GHKeyTarget FromName(string name)
        {
            return new GHKeyTarget(GHKeyTargetKind.Name, name, GHMoveDir.W, GHMoveMode.Step, 0, GHGuiAction.None);
        }

        /* move.up and move.down have only the step mode */
        public static GHKeyTarget FromMove(GHMoveDir dir, GHMoveMode mode)
        {
            if (dir == GHMoveDir.Up || dir == GHMoveDir.Down)
                mode = GHMoveMode.Step;
            return new GHKeyTarget(GHKeyTargetKind.Move, null, dir, mode, 0, GHGuiAction.None);
        }

        public static GHKeyTarget FromKey(int b)
        {
            return new GHKeyTarget(GHKeyTargetKind.Key, null, GHMoveDir.W, GHMoveMode.Step, b & 0xFF, GHGuiAction.None);
        }

        public static GHKeyTarget FromGui(GHGuiAction action)
        {
            return new GHKeyTarget(GHKeyTargetKind.Gui, GHGuiKeyBindings.ToName(action), GHMoveDir.W, GHMoveMode.Step, 0, action);
        }

        public static GHKeyTarget NothingTarget
        {
            get { return new GHKeyTarget(GHKeyTargetKind.Nothing, null, GHMoveDir.W, GHMoveMode.Step, 0, GHGuiAction.None); }
        }

        public bool Equals(GHKeyTarget other)
        {
            if (Kind != other.Kind)
                return false;
            switch (Kind)
            {
            case GHKeyTargetKind.Name:
                return string.Equals(Name, other.Name, StringComparison.Ordinal);
            case GHKeyTargetKind.Move:
                return Dir == other.Dir && Mode == other.Mode;
            case GHKeyTargetKind.Key:
                return Byte == other.Byte;
            case GHKeyTargetKind.Gui:
                return Gui == other.Gui;
            default:
                return true;
            }
        }

        public override bool Equals(object obj)
        {
            return obj is GHKeyTarget && Equals((GHKeyTarget)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (int)Kind * 397;
                switch (Kind)
                {
                case GHKeyTargetKind.Name:
                    return h ^ (Name != null ? StringComparer.Ordinal.GetHashCode(Name) : 0);
                case GHKeyTargetKind.Move:
                    return h ^ ((int)Dir * 31) ^ (int)Mode;
                case GHKeyTargetKind.Key:
                    return h ^ Byte;
                case GHKeyTargetKind.Gui:
                    return h ^ (int)Gui;
                default:
                    return h;
                }
            }
        }

        public static bool operator ==(GHKeyTarget a, GHKeyTarget b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(GHKeyTarget a, GHKeyTarget b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return GHKeyCode.TargetToText(this);
        }
    }

    /* Engine key bytes and the texts of keybindings.gnh (BINDINGS=) and keymap.gnh (KEYMAP=) */
    public static class GHKeyCode
    {
        public const string KeyTargetPrefix = "key:";
        public const string MoveTargetPrefix = "move.";
        public const string NothingTargetName = "nothing";

        /* The engine's C() for a byte with bit 0x40 (letters of either case and @ [ \ ] ^ _ ` { | } ~); -1 for any
           other byte, whose C() is a byte no key produces */
        public static int Ctrl(int c)
        {
            if (c < 0 || c > 255 || (c & 0x40) == 0)
                return -1;
            return c & 0x1F;
        }

        /* The engine's C() macro for any byte: (0x40 & c) ? 0x1f & c : 0x80 | (0x1f & c) */
        public static int EngineCtrl(int c)
        {
            c &= 0xFF;
            return (c & 0x40) != 0 ? (c & 0x1F) : (0x80 | (c & 0x1F));
        }

        /* The engine's M(), (c) - 128 as a char: 0x80 | c for ASCII; -1 outside 0-255 */
        public static int Meta(int c)
        {
            if (c < 0 || c > 255)
                return -1;
            return (c - 128) & 0xFF;
        }

        /* lowc() of the engine: upper-case ASCII letters to lower case, every other byte as it is */
        public static int Lowc(int c)
        {
            return c >= 'A' && c <= 'Z' ? (c | 0x20) : c;
        }

        /* unmeta() of the engine */
        public static int Unmeta(int c)
        {
            return c & 0x7F;
        }

        /* unctrl() of the engine, on a byte 0-255 */
        public static int Unctrl(int c)
        {
            c &= 0xFF;
            if ((c & 0xE0) == 0)
                return 0x60 | c;
            if ((c & 0x80) != 0 && (c & 0x40) == 0)
                return 0x20 | (c & 0x7F);
            return c;
        }

        /* Reads a key as the engine's txt2key() does: trimmed of spaces and tabs; one character as itself;
           <enter>, <space>, <esc>; m/M with an optional '-' and one character as M(); c/C/^ with an optional
           '-' and one character as C(); three decimal digits (more are ignored) modulo 256. The byte 0 is
           txt2key()'s failure value and is never returned. */
        public static bool TryParseClassic(string text, out int key)
        {
            key = 0;
            if (text == null)
                return false;

            string t = TrimSpacesAndTabs(text);
            if (t.Length == 0)
                return false;
            int i;
            for (i = 0; i < t.Length; i++)
            {
                if (t[i] > 0x7F)
                    return false; /* a multibyte UTF-8 sequence in the engine */
            }

            int result;
            if (t.Length == 1)
            {
                result = t[0];
            }
            else if (t == "<enter>")
            {
                result = '\n';
            }
            else if (t == "<space>")
            {
                result = ' ';
            }
            else if (t == "<esc>")
            {
                result = 27;
            }
            else
            {
                char first = t[0];
                if (first == 'm' || first == 'M' || first == 'c' || first == 'C' || first == '^')
                {
                    int p = 1;
                    if (t[p] == '-' && p + 1 < t.Length)
                        p++;
                    if (p + 1 < t.Length)
                        return false;
                    result = (first == 'm' || first == 'M') ? Meta(t[p]) : EngineCtrl(t[p]);
                }
                else if (first >= '0' && first <= '9')
                {
                    if (t.Length < 3)
                        return false;
                    int value = 0;
                    for (i = 0; i < 3; i++)
                    {
                        if (t[i] < '0' || t[i] > '9')
                            return false;
                        value = (10 * value + (t[i] - '0')) & 0xFF;
                    }
                    result = value;
                }
                else
                {
                    return false;
                }
            }

            if (result == 0)
                return false;
            key = result;
            return true;
        }

        /* The canonical BINDINGS form of a byte: printable ASCII as itself except ',' (044), ':' (058) and space
           (032); ^x for 0x01-0x1F; M-x for Alt with printable ASCII except M-, (172), M-: (186) and M-space
           (160); three decimal digits otherwise. Empty for 0 and values outside 1-255. */
        public static string ClassicToText(int key)
        {
            if (key < 1 || key > 255)
                return "";
            if (key == ',' || key == ':' || key == ' ')
                return ThreeDigits(key);
            if (key >= 0x21 && key <= 0x7E)
                return ((char)key).ToString();
            if (key < 0x20)
            {
                char c = key <= 26 ? (char)('a' + key - 1) : (char)(key | 0x40);
                return "^" + c;
            }
            if (key >= 0x80)
            {
                int x = key & 0x7F;
                if (x >= 0x21 && x <= 0x7E && x != ',' && x != ':')
                    return "M-" + (char)x;
            }
            return ThreeDigits(key);
        }

        /* Reads the keymap.gnh key syntax: a classic character (w, W, ?); ^x; any of C-, M- (alias A-) and S-
           in any order, case-insensitively, before a character, a named key in angle brackets (<f5>, <kp7>,
           <pageup>) or U+ with 4-6 hex digits. Shift on a character is folded in, except Ctrl+Shift+letter. */
        public static bool TryParseKey(string text, out GHKeyIdentity id)
        {
            id = default(GHKeyIdentity);
            if (text == null)
                return false;
            string s = text.Trim();
            if (s.Length == 0)
                return false;

            bool ctrl = false;
            bool alt = false;
            bool shift = false;

            if (s.Length == 2 && s[0] == '^')
            {
                ctrl = true;
                s = s.Substring(1);
            }
            else
            {
                while (s.Length > 2 && s[1] == '-')
                {
                    char m = char.ToUpperInvariant(s[0]);
                    if (m == 'C')
                        ctrl = true;
                    else if (m == 'M' || m == 'A')
                        alt = true;
                    else if (m == 'S')
                        shift = true;
                    else
                        break;
                    s = s.Substring(2);
                }
            }

            if (s.Length > 2 && s[0] == '<' && s[s.Length - 1] == '>')
            {
                GHNamedKey named;
                if (!TryParseNamedKeyName(s.Substring(1, s.Length - 2), out named))
                    return false;
                GHKeyModifiers mods = GHKeyModifiers.None;
                if (shift)
                    mods |= GHKeyModifiers.Shift;
                if (ctrl)
                    mods |= GHKeyModifiers.Ctrl;
                if (alt)
                    mods |= GHKeyModifiers.Alt;
                id = GHKeyIdentity.FromNamed(named, mods, GHPhysicalKey.None);
                return true;
            }

            int cp;
            if (s.Length >= 6 && (s[0] == 'U' || s[0] == 'u') && s[1] == '+')
            {
                string hex = s.Substring(2);
                if (hex.Length > 6)
                    return false;
                if (!int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out cp))
                    return false;
            }
            else
            {
                cp = SingleCodePoint(s);
                if (cp <= 0)
                    return false;
            }
            if (cp <= 0 || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
                return false;

            if (shift)
            {
                bool letter = (cp >= 'a' && cp <= 'z') || (cp >= 'A' && cp <= 'Z');
                if (!letter)
                    return false;
                if (!ctrl)
                    cp &= ~0x20;
            }

            id = GHKeyIdentity.FromCharacter(cp, ctrl, alt, shift, GHPhysicalKey.None);
            return !id.IsEmpty;
        }

        /* The canonical keymap.gnh text of a key: C-, M-, S- in that order, then <name>, a character, or U+XXXX
           for ',', ':', space, control and other invisible characters; empty for an empty identity */
        public static string KeyToText(GHKeyIdentity id)
        {
            if (id.NamedKey == GHNamedKey.None && id.CodePoint <= 0)
                return "";

            StringBuilder sb = new StringBuilder();
            if ((id.Modifiers & GHKeyModifiers.Ctrl) != 0)
                sb.Append("C-");
            if ((id.Modifiers & GHKeyModifiers.Alt) != 0)
                sb.Append("M-");
            if ((id.Modifiers & GHKeyModifiers.Shift) != 0)
                sb.Append("S-");

            if (id.NamedKey != GHNamedKey.None)
            {
                sb.Append('<');
                sb.Append(NamedKeyName(id.NamedKey));
                sb.Append('>');
            }
            else
            {
                sb.Append(CharacterText(id.CodePoint));
            }
            return sb.ToString();
        }

        /* The name of a named key inside angle brackets: f1, kp7, kp., pageup, ...; null for None */
        public static string NamedKeyName(GHNamedKey key)
        {
            if (key >= GHNamedKey.F1 && key <= GHNamedKey.F24)
                return "f" + (1 + (key - GHNamedKey.F1)).ToString(CultureInfo.InvariantCulture);
            if (key >= GHNamedKey.Kp0 && key <= GHNamedKey.Kp9)
                return "kp" + (key - GHNamedKey.Kp0).ToString(CultureInfo.InvariantCulture);

            switch (key)
            {
            case GHNamedKey.Insert: return "insert";
            case GHNamedKey.Delete: return "delete";
            case GHNamedKey.Home: return "home";
            case GHNamedKey.End: return "end";
            case GHNamedKey.PageUp: return "pageup";
            case GHNamedKey.PageDown: return "pagedown";
            case GHNamedKey.Up: return "up";
            case GHNamedKey.Down: return "down";
            case GHNamedKey.Left: return "left";
            case GHNamedKey.Right: return "right";
            case GHNamedKey.KpDecimal: return "kp.";
            case GHNamedKey.KpDivide: return "kp/";
            case GHNamedKey.KpMultiply: return "kp*";
            case GHNamedKey.KpSubtract: return "kp-";
            case GHNamedKey.KpAdd: return "kp+";
            case GHNamedKey.KpEnter: return "kpenter";
            case GHNamedKey.Pause: return "pause";
            case GHNamedKey.ScrollLock: return "scrolllock";
            case GHNamedKey.PrintScreen: return "printscreen";
            case GHNamedKey.Menu: return "menu";
            case GHNamedKey.UpLeft: return "upleft";
            case GHNamedKey.UpRight: return "upright";
            case GHNamedKey.DownLeft: return "downleft";
            case GHNamedKey.DownRight: return "downright";
            default:
                return null;
            }
        }

        /* Reads a named key's name without the angle brackets, case-insensitively */
        public static bool TryParseNamedKeyName(string name, out GHNamedKey key)
        {
            key = GHNamedKey.None;
            if (string.IsNullOrEmpty(name))
                return false;
            string n = name.Trim();
            GHNamedKey k;
            for (k = GHNamedKey.F1; k <= GHNamedKey.DownRight; k++)
            {
                if (string.Equals(n, NamedKeyName(k), StringComparison.OrdinalIgnoreCase))
                {
                    key = k;
                    return true;
                }
            }
            return false;
        }

        /* w nw n ne e se s sw up down */
        public static string MoveDirName(GHMoveDir dir)
        {
            switch (dir)
            {
            case GHMoveDir.W: return "w";
            case GHMoveDir.NW: return "nw";
            case GHMoveDir.N: return "n";
            case GHMoveDir.NE: return "ne";
            case GHMoveDir.E: return "e";
            case GHMoveDir.SE: return "se";
            case GHMoveDir.S: return "s";
            case GHMoveDir.SW: return "sw";
            case GHMoveDir.Up: return "up";
            case GHMoveDir.Down: return "down";
            default:
                return null;
            }
        }

        /* Reads a target: nothing; key:<classic key text>; gui.<action>; move.<d>, move.<d>.far, move.<d>.run for
           d in w nw n ne e se s sw, move.up, move.down; otherwise a bare command or special key name */
        public static bool TryParseTarget(string text, out GHKeyTarget t)
        {
            t = default(GHKeyTarget);
            if (text == null)
                return false;
            string s = text.Trim();
            if (s.Length == 0)
                return false;

            if (s == NothingTargetName)
            {
                t = GHKeyTarget.NothingTarget;
                return true;
            }

            if (s.StartsWith(KeyTargetPrefix, StringComparison.Ordinal))
            {
                int b;
                if (!TryParseClassic(s.Substring(KeyTargetPrefix.Length), out b))
                    return false;
                t = GHKeyTarget.FromKey(b);
                return true;
            }

            if (s.StartsWith(GHGuiKeyBindings.Prefix, StringComparison.OrdinalIgnoreCase))
            {
                GHGuiAction action;
                if (!GHGuiKeyBindings.TryParse(s, out action))
                    return false;
                t = GHKeyTarget.FromGui(action);
                return true;
            }

            if (s.StartsWith(MoveTargetPrefix, StringComparison.Ordinal))
            {
                string[] parts = s.Substring(MoveTargetPrefix.Length).Split('.');
                if (parts.Length < 1 || parts.Length > 2)
                    return false;
                GHMoveDir dir;
                if (!TryParseMoveDir(parts[0], out dir))
                    return false;
                GHMoveMode mode = GHMoveMode.Step;
                if (parts.Length == 2)
                {
                    if (dir == GHMoveDir.Up || dir == GHMoveDir.Down)
                        return false;
                    if (parts[1] == "far")
                        mode = GHMoveMode.Far;
                    else if (parts[1] == "run")
                        mode = GHMoveMode.Run;
                    else
                        return false;
                }
                t = GHKeyTarget.FromMove(dir, mode);
                return true;
            }

            if (!IsValidName(s))
                return false;
            t = GHKeyTarget.FromName(s);
            return true;
        }

        /* The canonical text of a target; empty for Kind.None */
        public static string TargetToText(GHKeyTarget t)
        {
            switch (t.Kind)
            {
            case GHKeyTargetKind.Name:
                return t.Name ?? "";
            case GHKeyTargetKind.Move:
                {
                    string text = MoveTargetPrefix + MoveDirName(t.Dir);
                    if (t.Dir != GHMoveDir.Up && t.Dir != GHMoveDir.Down)
                    {
                        if (t.Mode == GHMoveMode.Far)
                            text += ".far";
                        else if (t.Mode == GHMoveMode.Run)
                            text += ".run";
                    }
                    return text;
                }
            case GHKeyTargetKind.Key:
                return KeyTargetPrefix + ClassicToText(t.Byte);
            case GHKeyTargetKind.Gui:
                return GHGuiKeyBindings.ToName(t.Gui) ?? "";
            case GHKeyTargetKind.Nothing:
                return NothingTargetName;
            default:
                return "";
            }
        }

        /* The context a command or special key name applies in: getpos.* in a location prompt, getdir.* in a
           direction prompt, anything else while playing */
        public static GHKeyContextKind ContextOfName(string name)
        {
            if (name == null)
                return GHKeyContextKind.Play;
            if (name.StartsWith("getpos.", StringComparison.Ordinal))
                return GHKeyContextKind.Location;
            if (name.StartsWith("getdir.", StringComparison.Ordinal))
                return GHKeyContextKind.Direction;
            return GHKeyContextKind.Play;
        }

        private static bool TryParseMoveDir(string text, out GHMoveDir dir)
        {
            GHMoveDir d;
            for (d = GHMoveDir.W; d <= GHMoveDir.Down; d++)
            {
                if (text == MoveDirName(d))
                {
                    dir = d;
                    return true;
                }
            }
            dir = GHMoveDir.W;
            return false;
        }

        private static bool IsValidName(string s)
        {
            int i;
            for (i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == ':' || c == ',' || c == '=')
                    return false;
            }
            return true;
        }

        private static string ThreeDigits(int key)
        {
            return key.ToString("D3", CultureInfo.InvariantCulture);
        }

        private static string TrimSpacesAndTabs(string text)
        {
            int start = 0;
            int end = text.Length;
            while (start < end && (text[start] == ' ' || text[start] == '\t'))
                start++;
            while (end > start && (text[end - 1] == ' ' || text[end - 1] == '\t'))
                end--;
            return text.Substring(start, end - start);
        }

        /* The code point of a string that holds exactly one; 0 otherwise */
        private static int SingleCodePoint(string s)
        {
            if (s.Length == 1)
                return char.IsSurrogate(s[0]) ? 0 : s[0];
            if (s.Length == 2 && char.IsHighSurrogate(s[0]) && char.IsLowSurrogate(s[1]))
                return char.ConvertToUtf32(s[0], s[1]);
            return 0;
        }

        private static string CharacterText(int cp)
        {
            if (NeedsCodeForm(cp))
                return "U+" + cp.ToString("X4", CultureInfo.InvariantCulture);
            return char.ConvertFromUtf32(cp);
        }

        private static bool NeedsCodeForm(int cp)
        {
            if (cp == ',' || cp == ':' || cp <= 0x20 || cp == 0x7F)
                return true;
            if (cp >= 0x80 && cp < 0xA0)
                return true;
            if (cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
                return true;

            string s = char.ConvertFromUtf32(cp);
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(s, 0);
            switch (cat)
            {
            case UnicodeCategory.Control:
            case UnicodeCategory.Format:
            case UnicodeCategory.Surrogate:
            case UnicodeCategory.PrivateUse:
            case UnicodeCategory.OtherNotAssigned:
            case UnicodeCategory.NonSpacingMark:
            case UnicodeCategory.SpacingCombiningMark:
            case UnicodeCategory.EnclosingMark:
            case UnicodeCategory.SpaceSeparator:
            case UnicodeCategory.LineSeparator:
            case UnicodeCategory.ParagraphSeparator:
                return true;
            default:
                return false;
            }
        }
    }
}
