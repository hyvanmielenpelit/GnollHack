using System;
using System.Globalization;

namespace GnollHackX
{
    /* Keys that type no character, identified by name; keypad digits are named keys whatever Num Lock says */
    public enum GHNamedKey
    {
        None = 0,
        F1,
        F2,
        F3,
        F4,
        F5,
        F6,
        F7,
        F8,
        F9,
        F10,
        F11,
        F12,
        F13,
        F14,
        F15,
        F16,
        F17,
        F18,
        F19,
        F20,
        F21,
        F22,
        F23,
        F24,
        Insert,
        Delete,
        Home,
        End,
        PageUp,
        PageDown,
        Up,
        Down,
        Left,
        Right,
        Kp0,
        Kp1,
        Kp2,
        Kp3,
        Kp4,
        Kp5,
        Kp6,
        Kp7,
        Kp8,
        Kp9,
        KpDecimal,
        KpDivide,
        KpMultiply,
        KpSubtract,
        KpAdd,
        KpEnter,
        Pause,
        ScrollLock,
        PrintScreen,
        Menu,
        UpLeft,     /* diagonal direction keys some Android keyboards and D-pads have */
        UpRight,
        DownLeft,
        DownRight,
    }

    [Flags]
    public enum GHKeyModifiers
    {
        None = 0,
        Shift = 1,
        Ctrl = 2,
        Alt = 4,
    }

    /* What a key press is, for binding purposes.
       - A named key (NamedKey) with any of Shift, Ctrl and Alt; CodePoint is 0.
       - A character key: CodePoint is the character with Shift folded in. Modifiers holds Ctrl and Alt,
         and Shift only for Ctrl+Shift+letter, where CodePoint is the lower-case letter.
       - Escape, main Enter, Tab, Backspace, Space and the modifier and lock keys are pass-through keys,
         neither classic nor extended: the caller handles them as before.
       PhysicalKey and ShiftHeld describe the press and are not part of equality. */
    public struct GHKeyIdentity : IEquatable<GHKeyIdentity>
    {
        public GHNamedKey NamedKey { get; }
        public int CodePoint { get; }
        public GHKeyModifiers Modifiers { get; }
        public GHPhysicalKey PhysicalKey { get; }
        public bool ShiftHeld { get; }

        private GHKeyIdentity(GHNamedKey namedKey, int codePoint, GHKeyModifiers modifiers, GHPhysicalKey physicalKey, bool shiftHeld)
        {
            NamedKey = namedKey;
            CodePoint = codePoint;
            Modifiers = modifiers;
            PhysicalKey = physicalKey;
            ShiftHeld = shiftHeld;
        }

        public bool IsEmpty
        {
            get { return NamedKey == GHNamedKey.None && CodePoint == 0 && !IsPassThrough; }
        }

        public bool IsPassThrough
        {
            get
            {
                if (NamedKey != GHNamedKey.None)
                    return false;
                if (CodePoint == 0)
                    return GHPhysicalKeys.IsModifier(PhysicalKey) || GHPhysicalKeys.IsLock(PhysicalKey);
                if ((Modifiers & GHKeyModifiers.Shift) != 0)
                    return false;
                switch (CodePoint)
                {
                case 8:
                case 9:
                case 13:
                case 27:
                case 32:
                    return true;
                case '[':
                    return Modifiers == GHKeyModifiers.Ctrl; /* Ctrl+[ is Escape */
                default:
                    return false;
                }
            }
        }

        /* The engine byte 0-255 the key has: printable ASCII as itself, Ctrl with a letter or \ ] ^ _ as C(),
           Alt with printable ASCII as M(); for a pass-through character key its own byte; -1 otherwise. Ctrl+M has
           none: its byte 13 is Enter's, for which rhack() runs no command. */
        public int ClassicByte
        {
            get
            {
                if (NamedKey != GHNamedKey.None || CodePoint <= 0)
                    return -1;
                if (IsPassThrough)
                {
                    if (Modifiers == GHKeyModifiers.None)
                        return CodePoint;
                    if (Modifiers == GHKeyModifiers.Ctrl && CodePoint == '[')
                        return GHKeyCode.Ctrl('[');
                    return -1;
                }

                int cp = CodePoint;
                switch (Modifiers)
                {
                case GHKeyModifiers.None:
                    return cp <= 0x7F ? cp : -1;
                case GHKeyModifiers.Ctrl:
                    if ((cp >= 'a' && cp <= 'z' && cp != 'm') || (cp >= '\\' && cp <= '_'))
                        return GHKeyCode.Ctrl(cp);
                    return -1;
                case GHKeyModifiers.Alt:
                    if (cp >= 0x21 && cp <= 0x7E)
                        return GHKeyCode.Meta(cp);
                    return -1;
                default:
                    return -1;
                }
            }
        }

        /* A byte the keyboard produces and the engine understands directly */
        public bool IsClassic
        {
            get { return !IsPassThrough && ClassicByte >= 0; }
        }

        /* A named key, or a character key with no classic form */
        public bool IsExtended
        {
            get
            {
                if (NamedKey != GHNamedKey.None)
                    return true;
                return CodePoint > 0 && !IsPassThrough && ClassicByte < 0;
            }
        }

        /* For a non-ASCII character on a physical KeyA-KeyZ, the US letter of that key, upper case when Shift is held or
           the character is a capital, as with Caps Lock on; else 0. Symbols and punctuation, which layouts put on AltGr,
           have none, except those that the Arabic layout types with Shift. */
        public int PositionalLetter
        {
            get
            {
                if (NamedKey != GHNamedKey.None || CodePoint <= 0x7F)
                    return 0;
                char letter = GHPhysicalKeys.UsLetter(PhysicalKey);
                if (letter == '\0' || !ActsAsLetter(CodePoint))
                    return 0;
                bool upper = ShiftHeld || (CodePoint <= 0xFFFF && char.IsUpper((char)CodePoint));
                return upper ? char.ToUpperInvariant(letter) : letter;
            }
        }

        /* The classic byte of PositionalLetter under the key's Ctrl and Alt: the letter, C() or M() of it;
           -1 when there is no positional letter or the combination has no classic byte */
        public int PositionalClassicByte
        {
            get
            {
                int letter = PositionalLetter;
                if (letter == 0)
                    return -1;
                switch (Modifiers)
                {
                case GHKeyModifiers.None:
                    return letter;
                case GHKeyModifiers.Ctrl:
                    return ShiftHeld ? -1 : GHKeyCode.Ctrl(letter);
                case GHKeyModifiers.Alt:
                    return GHKeyCode.Meta(letter);
                default:
                    return -1;
                }
            }
        }

        /* The identity of a press from its physical key (None when unknown), the text it typed under the
           current layout and modifiers, and the modifier state. Ctrl with Alt and printable text is AltGr: the
           identity is that character without Ctrl and Alt, since a real Ctrl+Alt combination types no printable
           text. Ctrl+Alt with no text stays Ctrl+Alt with the key's US character. */
        public static GHKeyIdentity From(GHPhysicalKey code, string text, bool shift, bool ctrl, bool alt)
        {
            GHKeyModifiers mods = MakeModifiers(shift, ctrl, alt);
            GHNamedKey named = NamedKeyOf(code);
            if (named != GHNamedKey.None)
                return FromNamed(named, mods, code);

            switch (code)
            {
            case GHPhysicalKey.Escape:
                return PassThrough(27, ctrl, alt, shift, code);
            case GHPhysicalKey.Enter:
                return PassThrough(13, ctrl, alt, shift, code);
            case GHPhysicalKey.Tab:
                return PassThrough(9, ctrl, alt, shift, code);
            case GHPhysicalKey.Backspace:
                return PassThrough(8, ctrl, alt, shift, code);
            case GHPhysicalKey.Space:
                return PassThrough(32, ctrl, alt, shift, code);
            default:
                break;
            }

            if (GHPhysicalKeys.IsModifier(code) || GHPhysicalKeys.IsLock(code))
                return new GHKeyIdentity(GHNamedKey.None, 0, GHKeyModifiers.None, code, shift);

            int cp = FirstCodePoint(text);
            bool printableText = cp >= 0x20 && cp != 0x7F;
            if (cp == 0 && GHPhysicalKeys.IsAlphanumericBlock(code))
                cp = GHPhysicalKeys.UsCharacter(code, shift);
            if (cp == 0)
                return new GHKeyIdentity(GHNamedKey.None, 0, GHKeyModifiers.None, code, shift);

            if (ctrl && cp < 0x20)
                cp = CharacterOfControl(cp, code, shift);
            if (ctrl && alt && printableText)
            {
                ctrl = false;
                alt = false;
            }
            return FromCharacter(cp, ctrl, alt, shift, code);
        }

        /* Whether a press with Ctrl and Alt held is AltGr: From read its text as a character without Ctrl and Alt */
        public static bool IsAltGr(GHKeyIdentity identity, bool ctrl, bool alt)
        {
            return ctrl && alt && identity.NamedKey == GHNamedKey.None && identity.CodePoint > 0
                && (identity.Modifiers & (GHKeyModifiers.Ctrl | GHKeyModifiers.Alt)) == 0;
        }

        public static GHKeyIdentity FromNamed(GHNamedKey key, GHKeyModifiers mods, GHPhysicalKey code)
        {
            if (key == GHNamedKey.None)
                return new GHKeyIdentity(GHNamedKey.None, 0, GHKeyModifiers.None, code, (mods & GHKeyModifiers.Shift) != 0);
            mods &= GHKeyModifiers.Shift | GHKeyModifiers.Ctrl | GHKeyModifiers.Alt;
            return new GHKeyIdentity(key, 0, mods, code, (mods & GHKeyModifiers.Shift) != 0);
        }

        /* A character key; codePoint already has Shift folded in, and shift tells whether Shift was held.
           A control character is read as Ctrl with its letter, except Backspace, Tab, Enter and Escape when
           Ctrl is not held. */
        public static GHKeyIdentity FromCharacter(int codePoint, bool ctrl, bool alt, bool shift, GHPhysicalKey code)
        {
            int cp = codePoint;
            if (cp <= 0 || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
                return new GHKeyIdentity(GHNamedKey.None, 0, GHKeyModifiers.None, code, shift);

            if (cp < 0x20)
            {
                if (!ctrl && (cp == 8 || cp == 9 || cp == 13 || cp == 27))
                    return PassThrough(cp, false, alt, shift, code);
                cp = cp >= 1 && cp <= 26 ? 'a' + cp - 1 : (cp | 0x40);
                ctrl = true;
            }

            if (cp == 32)
                return PassThrough(32, ctrl, alt, shift, code);

            GHKeyModifiers mods = GHKeyModifiers.None;
            if (ctrl)
                mods |= GHKeyModifiers.Ctrl;
            if (alt)
                mods |= GHKeyModifiers.Alt;

            if (ctrl && IsAsciiLetter(cp))
            {
                cp |= 0x20;
                if (shift)
                    mods |= GHKeyModifiers.Shift;
            }
            return new GHKeyIdentity(GHNamedKey.None, cp, mods, code, shift);
        }

        /* The key that produces an engine byte: a character, Ctrl with a letter or [ \ ] ^ _ (Ctrl+[ as Escape),
           Alt with printable ASCII, or a pass-through key; empty when no key produces it (0, 13, 0x80-0xA0, 0xFF) */
        public static GHKeyIdentity FromClassicByte(int b)
        {
            if (b <= 0 || b > 255 || b == 13)
                return default(GHKeyIdentity);

            if (b < 0x20)
            {
                if (b == 27)
                    return PassThrough(27, false, false, false, GHPhysicalKey.None);
                int c = b <= 26 ? 'a' + b - 1 : (b | 0x40);
                return new GHKeyIdentity(GHNamedKey.None, c, GHKeyModifiers.Ctrl, GHPhysicalKey.None, false);
            }
            if (b == 0x20)
                return PassThrough(32, false, false, false, GHPhysicalKey.None);
            if (b < 0x80)
                return new GHKeyIdentity(GHNamedKey.None, b, GHKeyModifiers.None, GHPhysicalKey.None, false);

            int x = b & 0x7F;
            if (x >= 0x21 && x <= 0x7E)
                return new GHKeyIdentity(GHNamedKey.None, x, GHKeyModifiers.Alt, GHPhysicalKey.None, false);
            return default(GHKeyIdentity);
        }

        /* The named key a physical key is, or None for a key that types a character or nothing */
        public static GHNamedKey NamedKeyOf(GHPhysicalKey code)
        {
            if (code >= GHPhysicalKey.F1 && code <= GHPhysicalKey.F24)
                return GHNamedKey.F1 + (code - GHPhysicalKey.F1);
            if (code >= GHPhysicalKey.Numpad0 && code <= GHPhysicalKey.Numpad9)
                return GHNamedKey.Kp0 + (code - GHPhysicalKey.Numpad0);

            switch (code)
            {
            case GHPhysicalKey.Insert: return GHNamedKey.Insert;
            case GHPhysicalKey.Delete: return GHNamedKey.Delete;
            case GHPhysicalKey.Home: return GHNamedKey.Home;
            case GHPhysicalKey.End: return GHNamedKey.End;
            case GHPhysicalKey.PageUp: return GHNamedKey.PageUp;
            case GHPhysicalKey.PageDown: return GHNamedKey.PageDown;
            case GHPhysicalKey.ArrowUp: return GHNamedKey.Up;
            case GHPhysicalKey.ArrowDown: return GHNamedKey.Down;
            case GHPhysicalKey.ArrowLeft: return GHNamedKey.Left;
            case GHPhysicalKey.ArrowRight: return GHNamedKey.Right;
            case GHPhysicalKey.NumpadDecimal: return GHNamedKey.KpDecimal;
            case GHPhysicalKey.NumpadDivide: return GHNamedKey.KpDivide;
            case GHPhysicalKey.NumpadMultiply: return GHNamedKey.KpMultiply;
            case GHPhysicalKey.NumpadSubtract: return GHNamedKey.KpSubtract;
            case GHPhysicalKey.NumpadAdd: return GHNamedKey.KpAdd;
            case GHPhysicalKey.NumpadEnter: return GHNamedKey.KpEnter;
            case GHPhysicalKey.Pause: return GHNamedKey.Pause;
            case GHPhysicalKey.ScrollLock: return GHNamedKey.ScrollLock;
            case GHPhysicalKey.PrintScreen: return GHNamedKey.PrintScreen;
            case GHPhysicalKey.ContextMenu: return GHNamedKey.Menu;
            default:
                return GHNamedKey.None;
            }
        }

        public bool Equals(GHKeyIdentity other)
        {
            return NamedKey == other.NamedKey && CodePoint == other.CodePoint && Modifiers == other.Modifiers;
        }

        public override bool Equals(object obj)
        {
            return obj is GHKeyIdentity && Equals((GHKeyIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)NamedKey * 397) ^ (CodePoint * 31) ^ (int)Modifiers;
            }
        }

        public static bool operator ==(GHKeyIdentity a, GHKeyIdentity b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(GHKeyIdentity a, GHKeyIdentity b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return GHKeyCode.KeyToText(this);
        }

        private static GHKeyIdentity PassThrough(int codePoint, bool ctrl, bool alt, bool shift, GHPhysicalKey code)
        {
            GHKeyModifiers mods = GHKeyModifiers.None;
            if (ctrl)
                mods |= GHKeyModifiers.Ctrl;
            if (alt)
                mods |= GHKeyModifiers.Alt;
            return new GHKeyIdentity(GHNamedKey.None, codePoint, mods, code, shift);
        }

        private static GHKeyModifiers MakeModifiers(bool shift, bool ctrl, bool alt)
        {
            GHKeyModifiers mods = GHKeyModifiers.None;
            if (shift)
                mods |= GHKeyModifiers.Shift;
            if (ctrl)
                mods |= GHKeyModifiers.Ctrl;
            if (alt)
                mods |= GHKeyModifiers.Alt;
            return mods;
        }

        /* The punctuation and symbols of Arabic (101) on letter keys with Shift */
        private const string ArabicShiftSymbols = "\u2018\u2019\u00F7\u00D7\u061B\u060C";

        /* A letter, a combining mark or a digit of some script, or Arabic punctuation */
        private static bool ActsAsLetter(int cp)
        {
            if (cp > 0xFFFF)
                return true;
            char c = (char)cp;
            if (char.IsLetterOrDigit(c) || ArabicShiftSymbols.IndexOf(c) >= 0)
                return true;
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark
                || category == UnicodeCategory.EnclosingMark;
        }

        private static bool IsAsciiLetter(int c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        private static int FirstCodePoint(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            char c = text[0];
            if (char.IsHighSurrogate(c))
            {
                if (text.Length > 1 && char.IsLowSurrogate(text[1]))
                    return char.ConvertToUtf32(c, text[1]);
                return 0;
            }
            if (char.IsLowSurrogate(c))
                return 0;
            return c;
        }

        /* The character of a control character typed with Ctrl: a letter for 0x01-0x1A, layout-aware; otherwise
           the US character of the physical key when it is in the alphanumeric block, so that Ctrl+2 and Ctrl+6
           stay digits */
        private static int CharacterOfControl(int cp, GHPhysicalKey code, bool shift)
        {
            if (cp >= 1 && cp <= 26)
                return 'a' + cp - 1;
            if (GHPhysicalKeys.IsAlphanumericBlock(code))
            {
                char us = GHPhysicalKeys.UsCharacter(code, shift);
                if (us != '\0')
                    return us;
            }
            return cp == 0 ? '@' : (cp | 0x40);
        }
    }
}
