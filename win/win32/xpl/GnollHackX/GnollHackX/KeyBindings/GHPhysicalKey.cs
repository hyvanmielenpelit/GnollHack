using System;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* A key by its position on the keyboard, named as the W3C UI Events KeyboardEvent.code values;
       the same position on every layout */
    public enum GHPhysicalKey
    {
        None = 0,

        KeyA,
        KeyB,
        KeyC,
        KeyD,
        KeyE,
        KeyF,
        KeyG,
        KeyH,
        KeyI,
        KeyJ,
        KeyK,
        KeyL,
        KeyM,
        KeyN,
        KeyO,
        KeyP,
        KeyQ,
        KeyR,
        KeyS,
        KeyT,
        KeyU,
        KeyV,
        KeyW,
        KeyX,
        KeyY,
        KeyZ,

        Digit0,
        Digit1,
        Digit2,
        Digit3,
        Digit4,
        Digit5,
        Digit6,
        Digit7,
        Digit8,
        Digit9,

        Backquote,
        Minus,
        Equal,
        BracketLeft,
        BracketRight,
        Backslash,
        Semicolon,
        Quote,
        Comma,
        Period,
        Slash,
        IntlBackslash,
        IntlRo,
        IntlYen,

        Space,
        Tab,
        Enter,
        Backspace,
        Escape,
        CapsLock,
        ShiftLeft,
        ShiftRight,
        ControlLeft,
        ControlRight,
        AltLeft,
        AltRight,
        MetaLeft,
        MetaRight,
        ContextMenu,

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

        PrintScreen,
        ScrollLock,
        Pause,

        Insert,
        Delete,
        Home,
        End,
        PageUp,
        PageDown,
        ArrowUp,
        ArrowDown,
        ArrowLeft,
        ArrowRight,

        NumLock,
        Numpad0,
        Numpad1,
        Numpad2,
        Numpad3,
        Numpad4,
        Numpad5,
        Numpad6,
        Numpad7,
        Numpad8,
        Numpad9,
        NumpadDecimal,
        NumpadDivide,
        NumpadMultiply,
        NumpadSubtract,
        NumpadAdd,
        NumpadEnter,
        NumpadEqual,

        Lang1,
        Lang2,
        KanaMode,
        Convert,
        NonConvert,
    }

    /* Conversions between GHPhysicalKey and the platforms' own key numbers. Pure tables: no platform type */
    public static class GHPhysicalKeys
    {
        /* Windows set 1 scan code; extended is LLKHF_EXTENDED (the E0 prefix). A scan code above 0xFF
           of the form 0xE0xx is read as extended. */
        public static GHPhysicalKey FromWindowsScanCode(int scan, bool extended)
        {
            if ((scan & 0xFF00) == 0xE000)
            {
                extended = true;
                scan &= 0xFF;
            }
            else if (scan < 0 || scan > 0xFF)
            {
                return GHPhysicalKey.None;
            }

            if (extended)
            {
                switch (scan)
                {
                case 0x1C: return GHPhysicalKey.NumpadEnter;
                case 0x1D: return GHPhysicalKey.ControlRight;
                case 0x35: return GHPhysicalKey.NumpadDivide;
                case 0x37: return GHPhysicalKey.PrintScreen;
                case 0x38: return GHPhysicalKey.AltRight;
                case 0x45: return GHPhysicalKey.NumLock;
                case 0x46: return GHPhysicalKey.Pause;
                case 0x47: return GHPhysicalKey.Home;
                case 0x48: return GHPhysicalKey.ArrowUp;
                case 0x49: return GHPhysicalKey.PageUp;
                case 0x4B: return GHPhysicalKey.ArrowLeft;
                case 0x4D: return GHPhysicalKey.ArrowRight;
                case 0x4F: return GHPhysicalKey.End;
                case 0x50: return GHPhysicalKey.ArrowDown;
                case 0x51: return GHPhysicalKey.PageDown;
                case 0x52: return GHPhysicalKey.Insert;
                case 0x53: return GHPhysicalKey.Delete;
                case 0x5B: return GHPhysicalKey.MetaLeft;
                case 0x5C: return GHPhysicalKey.MetaRight;
                case 0x5D: return GHPhysicalKey.ContextMenu;
                default:
                    break; /* keys whose extended flag carries no meaning, such as right Shift */
                }
            }

            switch (scan)
            {
            case 0x01: return GHPhysicalKey.Escape;
            case 0x02: return GHPhysicalKey.Digit1;
            case 0x03: return GHPhysicalKey.Digit2;
            case 0x04: return GHPhysicalKey.Digit3;
            case 0x05: return GHPhysicalKey.Digit4;
            case 0x06: return GHPhysicalKey.Digit5;
            case 0x07: return GHPhysicalKey.Digit6;
            case 0x08: return GHPhysicalKey.Digit7;
            case 0x09: return GHPhysicalKey.Digit8;
            case 0x0A: return GHPhysicalKey.Digit9;
            case 0x0B: return GHPhysicalKey.Digit0;
            case 0x0C: return GHPhysicalKey.Minus;
            case 0x0D: return GHPhysicalKey.Equal;
            case 0x0E: return GHPhysicalKey.Backspace;
            case 0x0F: return GHPhysicalKey.Tab;
            case 0x10: return GHPhysicalKey.KeyQ;
            case 0x11: return GHPhysicalKey.KeyW;
            case 0x12: return GHPhysicalKey.KeyE;
            case 0x13: return GHPhysicalKey.KeyR;
            case 0x14: return GHPhysicalKey.KeyT;
            case 0x15: return GHPhysicalKey.KeyY;
            case 0x16: return GHPhysicalKey.KeyU;
            case 0x17: return GHPhysicalKey.KeyI;
            case 0x18: return GHPhysicalKey.KeyO;
            case 0x19: return GHPhysicalKey.KeyP;
            case 0x1A: return GHPhysicalKey.BracketLeft;
            case 0x1B: return GHPhysicalKey.BracketRight;
            case 0x1C: return GHPhysicalKey.Enter;
            case 0x1D: return GHPhysicalKey.ControlLeft;
            case 0x1E: return GHPhysicalKey.KeyA;
            case 0x1F: return GHPhysicalKey.KeyS;
            case 0x20: return GHPhysicalKey.KeyD;
            case 0x21: return GHPhysicalKey.KeyF;
            case 0x22: return GHPhysicalKey.KeyG;
            case 0x23: return GHPhysicalKey.KeyH;
            case 0x24: return GHPhysicalKey.KeyJ;
            case 0x25: return GHPhysicalKey.KeyK;
            case 0x26: return GHPhysicalKey.KeyL;
            case 0x27: return GHPhysicalKey.Semicolon;
            case 0x28: return GHPhysicalKey.Quote;
            case 0x29: return GHPhysicalKey.Backquote;
            case 0x2A: return GHPhysicalKey.ShiftLeft;
            case 0x2B: return GHPhysicalKey.Backslash;
            case 0x2C: return GHPhysicalKey.KeyZ;
            case 0x2D: return GHPhysicalKey.KeyX;
            case 0x2E: return GHPhysicalKey.KeyC;
            case 0x2F: return GHPhysicalKey.KeyV;
            case 0x30: return GHPhysicalKey.KeyB;
            case 0x31: return GHPhysicalKey.KeyN;
            case 0x32: return GHPhysicalKey.KeyM;
            case 0x33: return GHPhysicalKey.Comma;
            case 0x34: return GHPhysicalKey.Period;
            case 0x35: return GHPhysicalKey.Slash;
            case 0x36: return GHPhysicalKey.ShiftRight;
            case 0x37: return GHPhysicalKey.NumpadMultiply;
            case 0x38: return GHPhysicalKey.AltLeft;
            case 0x39: return GHPhysicalKey.Space;
            case 0x3A: return GHPhysicalKey.CapsLock;
            case 0x3B: return GHPhysicalKey.F1;
            case 0x3C: return GHPhysicalKey.F2;
            case 0x3D: return GHPhysicalKey.F3;
            case 0x3E: return GHPhysicalKey.F4;
            case 0x3F: return GHPhysicalKey.F5;
            case 0x40: return GHPhysicalKey.F6;
            case 0x41: return GHPhysicalKey.F7;
            case 0x42: return GHPhysicalKey.F8;
            case 0x43: return GHPhysicalKey.F9;
            case 0x44: return GHPhysicalKey.F10;
            case 0x45: return GHPhysicalKey.Pause;
            case 0x46: return GHPhysicalKey.ScrollLock;
            case 0x47: return GHPhysicalKey.Numpad7;
            case 0x48: return GHPhysicalKey.Numpad8;
            case 0x49: return GHPhysicalKey.Numpad9;
            case 0x4A: return GHPhysicalKey.NumpadSubtract;
            case 0x4B: return GHPhysicalKey.Numpad4;
            case 0x4C: return GHPhysicalKey.Numpad5;
            case 0x4D: return GHPhysicalKey.Numpad6;
            case 0x4E: return GHPhysicalKey.NumpadAdd;
            case 0x4F: return GHPhysicalKey.Numpad1;
            case 0x50: return GHPhysicalKey.Numpad2;
            case 0x51: return GHPhysicalKey.Numpad3;
            case 0x52: return GHPhysicalKey.Numpad0;
            case 0x53: return GHPhysicalKey.NumpadDecimal;
            case 0x54: return GHPhysicalKey.PrintScreen; /* Alt+Print Screen (SysRq) */
            case 0x56: return GHPhysicalKey.IntlBackslash;
            case 0x57: return GHPhysicalKey.F11;
            case 0x58: return GHPhysicalKey.F12;
            case 0x59: return GHPhysicalKey.NumpadEqual;
            case 0x64: return GHPhysicalKey.F13;
            case 0x65: return GHPhysicalKey.F14;
            case 0x66: return GHPhysicalKey.F15;
            case 0x67: return GHPhysicalKey.F16;
            case 0x68: return GHPhysicalKey.F17;
            case 0x69: return GHPhysicalKey.F18;
            case 0x6A: return GHPhysicalKey.F19;
            case 0x6B: return GHPhysicalKey.F20;
            case 0x6C: return GHPhysicalKey.F21;
            case 0x6D: return GHPhysicalKey.F22;
            case 0x6E: return GHPhysicalKey.F23;
            case 0x70: return GHPhysicalKey.KanaMode;
            case 0x71: return GHPhysicalKey.Lang2;
            case 0x72: return GHPhysicalKey.Lang1;
            case 0x73: return GHPhysicalKey.IntlRo;
            case 0x76: return GHPhysicalKey.F24;
            case 0x79: return GHPhysicalKey.Convert;
            case 0x7B: return GHPhysicalKey.NonConvert;
            case 0x7D: return GHPhysicalKey.IntlYen;
            case 0xF1: return GHPhysicalKey.Lang2; /* Hanja on some Korean keyboards */
            case 0xF2: return GHPhysicalKey.Lang1; /* Han/Yeong on some Korean keyboards */
            default:
                return GHPhysicalKey.None;
            }
        }

        /* The Windows scan code of a key, with the extended flag; 0 when the key has none */
        public static int ToWindowsScanCode(GHPhysicalKey key, out bool extended)
        {
            extended = false;
            switch (key)
            {
            case GHPhysicalKey.NumpadEnter: extended = true; return 0x1C;
            case GHPhysicalKey.ControlRight: extended = true; return 0x1D;
            case GHPhysicalKey.NumpadDivide: extended = true; return 0x35;
            case GHPhysicalKey.PrintScreen: extended = true; return 0x37;
            case GHPhysicalKey.AltRight: extended = true; return 0x38;
            case GHPhysicalKey.NumLock: extended = true; return 0x45;
            case GHPhysicalKey.Home: extended = true; return 0x47;
            case GHPhysicalKey.ArrowUp: extended = true; return 0x48;
            case GHPhysicalKey.PageUp: extended = true; return 0x49;
            case GHPhysicalKey.ArrowLeft: extended = true; return 0x4B;
            case GHPhysicalKey.ArrowRight: extended = true; return 0x4D;
            case GHPhysicalKey.End: extended = true; return 0x4F;
            case GHPhysicalKey.ArrowDown: extended = true; return 0x50;
            case GHPhysicalKey.PageDown: extended = true; return 0x51;
            case GHPhysicalKey.Insert: extended = true; return 0x52;
            case GHPhysicalKey.Delete: extended = true; return 0x53;
            case GHPhysicalKey.MetaLeft: extended = true; return 0x5B;
            case GHPhysicalKey.MetaRight: extended = true; return 0x5C;
            case GHPhysicalKey.ContextMenu: extended = true; return 0x5D;
            case GHPhysicalKey.Pause: return 0x45;
            default:
                break;
            }

            int scan;
            for (scan = 0x01; scan <= 0x7D; scan++)
            {
                if (FromWindowsScanCode(scan, false) == key && key != GHPhysicalKey.None)
                    return scan;
            }
            return 0;
        }

        /* The Windows scan code of a key as 0xE0xx when it is extended; 0 when the key has none */
        public static int ToWindowsScanCode(GHPhysicalKey key)
        {
            bool extended;
            int scan = ToWindowsScanCode(key, out extended);
            if (scan == 0)
                return 0;
            return extended ? (0xE000 | scan) : scan;
        }

        /* Avalonia's PhysicalKey enum name ("A", "Digit1", "NumPad0", "NumPadAdd", "ArrowUp"); the W3C
           names ("KeyA", "Numpad0") are accepted too, case-insensitively */
        public static GHPhysicalKey FromAvaloniaName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return GHPhysicalKey.None;

            name = name.Trim();
            if (name.Length == 0)
                return GHPhysicalKey.None;

            if (name.Length == 1)
            {
                char c = char.ToUpperInvariant(name[0]);
                if (c >= 'A' && c <= 'Z')
                    return GHPhysicalKey.KeyA + (c - 'A');
                return GHPhysicalKey.None;
            }

            switch (name.ToUpperInvariant())
            {
            case "HELP":
                return GHPhysicalKey.Insert; /* the Help key of Apple keyboards sits where Insert is */
            case "NUMPADCLEAR":
                return GHPhysicalKey.NumLock; /* Clear of Apple keypads sits where Num Lock is */
            case "NONE":
                return GHPhysicalKey.None;
            default:
                break;
            }

            if (!char.IsLetter(name[0]))
                return GHPhysicalKey.None;
            int i;
            for (i = 0; i < name.Length; i++)
            {
                if (!char.IsLetterOrDigit(name[i]))
                    return GHPhysicalKey.None;
            }

            GHPhysicalKey key;
            if (Enum.TryParse(name, true, out key) && Enum.IsDefined(typeof(GHPhysicalKey), key))
                return key;
            return GHPhysicalKey.None;
        }

        /* The KEY_* codes of linux/input-event-codes.h; Android reports them as KeyEvent.ScanCode */
        public static GHPhysicalKey FromLinuxKeyCode(int code)
        {
            switch (code)
            {
            case 1: return GHPhysicalKey.Escape;
            case 2: return GHPhysicalKey.Digit1;
            case 3: return GHPhysicalKey.Digit2;
            case 4: return GHPhysicalKey.Digit3;
            case 5: return GHPhysicalKey.Digit4;
            case 6: return GHPhysicalKey.Digit5;
            case 7: return GHPhysicalKey.Digit6;
            case 8: return GHPhysicalKey.Digit7;
            case 9: return GHPhysicalKey.Digit8;
            case 10: return GHPhysicalKey.Digit9;
            case 11: return GHPhysicalKey.Digit0;
            case 12: return GHPhysicalKey.Minus;
            case 13: return GHPhysicalKey.Equal;
            case 14: return GHPhysicalKey.Backspace;
            case 15: return GHPhysicalKey.Tab;
            case 16: return GHPhysicalKey.KeyQ;
            case 17: return GHPhysicalKey.KeyW;
            case 18: return GHPhysicalKey.KeyE;
            case 19: return GHPhysicalKey.KeyR;
            case 20: return GHPhysicalKey.KeyT;
            case 21: return GHPhysicalKey.KeyY;
            case 22: return GHPhysicalKey.KeyU;
            case 23: return GHPhysicalKey.KeyI;
            case 24: return GHPhysicalKey.KeyO;
            case 25: return GHPhysicalKey.KeyP;
            case 26: return GHPhysicalKey.BracketLeft;
            case 27: return GHPhysicalKey.BracketRight;
            case 28: return GHPhysicalKey.Enter;
            case 29: return GHPhysicalKey.ControlLeft;
            case 30: return GHPhysicalKey.KeyA;
            case 31: return GHPhysicalKey.KeyS;
            case 32: return GHPhysicalKey.KeyD;
            case 33: return GHPhysicalKey.KeyF;
            case 34: return GHPhysicalKey.KeyG;
            case 35: return GHPhysicalKey.KeyH;
            case 36: return GHPhysicalKey.KeyJ;
            case 37: return GHPhysicalKey.KeyK;
            case 38: return GHPhysicalKey.KeyL;
            case 39: return GHPhysicalKey.Semicolon;
            case 40: return GHPhysicalKey.Quote;
            case 41: return GHPhysicalKey.Backquote;
            case 42: return GHPhysicalKey.ShiftLeft;
            case 43: return GHPhysicalKey.Backslash;
            case 44: return GHPhysicalKey.KeyZ;
            case 45: return GHPhysicalKey.KeyX;
            case 46: return GHPhysicalKey.KeyC;
            case 47: return GHPhysicalKey.KeyV;
            case 48: return GHPhysicalKey.KeyB;
            case 49: return GHPhysicalKey.KeyN;
            case 50: return GHPhysicalKey.KeyM;
            case 51: return GHPhysicalKey.Comma;
            case 52: return GHPhysicalKey.Period;
            case 53: return GHPhysicalKey.Slash;
            case 54: return GHPhysicalKey.ShiftRight;
            case 55: return GHPhysicalKey.NumpadMultiply;
            case 56: return GHPhysicalKey.AltLeft;
            case 57: return GHPhysicalKey.Space;
            case 58: return GHPhysicalKey.CapsLock;
            case 59: return GHPhysicalKey.F1;
            case 60: return GHPhysicalKey.F2;
            case 61: return GHPhysicalKey.F3;
            case 62: return GHPhysicalKey.F4;
            case 63: return GHPhysicalKey.F5;
            case 64: return GHPhysicalKey.F6;
            case 65: return GHPhysicalKey.F7;
            case 66: return GHPhysicalKey.F8;
            case 67: return GHPhysicalKey.F9;
            case 68: return GHPhysicalKey.F10;
            case 69: return GHPhysicalKey.NumLock;
            case 70: return GHPhysicalKey.ScrollLock;
            case 71: return GHPhysicalKey.Numpad7;
            case 72: return GHPhysicalKey.Numpad8;
            case 73: return GHPhysicalKey.Numpad9;
            case 74: return GHPhysicalKey.NumpadSubtract;
            case 75: return GHPhysicalKey.Numpad4;
            case 76: return GHPhysicalKey.Numpad5;
            case 77: return GHPhysicalKey.Numpad6;
            case 78: return GHPhysicalKey.NumpadAdd;
            case 79: return GHPhysicalKey.Numpad1;
            case 80: return GHPhysicalKey.Numpad2;
            case 81: return GHPhysicalKey.Numpad3;
            case 82: return GHPhysicalKey.Numpad0;
            case 83: return GHPhysicalKey.NumpadDecimal;
            case 86: return GHPhysicalKey.IntlBackslash; /* KEY_102ND */
            case 87: return GHPhysicalKey.F11;
            case 88: return GHPhysicalKey.F12;
            case 89: return GHPhysicalKey.IntlRo;
            case 92: return GHPhysicalKey.Convert;
            case 93: return GHPhysicalKey.KanaMode;
            case 94: return GHPhysicalKey.NonConvert;
            case 96: return GHPhysicalKey.NumpadEnter;
            case 97: return GHPhysicalKey.ControlRight;
            case 98: return GHPhysicalKey.NumpadDivide;
            case 99: return GHPhysicalKey.PrintScreen; /* KEY_SYSRQ */
            case 100: return GHPhysicalKey.AltRight;
            case 102: return GHPhysicalKey.Home;
            case 103: return GHPhysicalKey.ArrowUp;
            case 104: return GHPhysicalKey.PageUp;
            case 105: return GHPhysicalKey.ArrowLeft;
            case 106: return GHPhysicalKey.ArrowRight;
            case 107: return GHPhysicalKey.End;
            case 108: return GHPhysicalKey.ArrowDown;
            case 109: return GHPhysicalKey.PageDown;
            case 110: return GHPhysicalKey.Insert;
            case 111: return GHPhysicalKey.Delete;
            case 117: return GHPhysicalKey.NumpadEqual;
            case 119: return GHPhysicalKey.Pause;
            case 122: return GHPhysicalKey.Lang1; /* KEY_HANGEUL */
            case 123: return GHPhysicalKey.Lang2; /* KEY_HANJA */
            case 124: return GHPhysicalKey.IntlYen;
            case 125: return GHPhysicalKey.MetaLeft;
            case 126: return GHPhysicalKey.MetaRight;
            case 127: return GHPhysicalKey.ContextMenu; /* KEY_COMPOSE */
            case 139: return GHPhysicalKey.ContextMenu; /* KEY_MENU */
            case 183: return GHPhysicalKey.F13;
            case 184: return GHPhysicalKey.F14;
            case 185: return GHPhysicalKey.F15;
            case 186: return GHPhysicalKey.F16;
            case 187: return GHPhysicalKey.F17;
            case 188: return GHPhysicalKey.F18;
            case 189: return GHPhysicalKey.F19;
            case 190: return GHPhysicalKey.F20;
            case 191: return GHPhysicalKey.F21;
            case 192: return GHPhysicalKey.F22;
            case 193: return GHPhysicalKey.F23;
            case 194: return GHPhysicalKey.F24;
            default:
                return GHPhysicalKey.None;
            }
        }

        /* android.view.KeyEvent KEYCODE_* values. Android's generic layout gives the ISO key beside left
           Shift the backslash key code, so IntlBackslash has none; read ScanCode first when it is not 0. */
        public static GHPhysicalKey FromAndroidKeyCode(int keyCode)
        {
            if (keyCode >= 7 && keyCode <= 16)
                return GHPhysicalKey.Digit0 + (keyCode - 7);
            if (keyCode >= 29 && keyCode <= 54)
                return GHPhysicalKey.KeyA + (keyCode - 29);
            if (keyCode >= 131 && keyCode <= 142)
                return GHPhysicalKey.F1 + (keyCode - 131);
            if (keyCode >= 144 && keyCode <= 153)
                return GHPhysicalKey.Numpad0 + (keyCode - 144);

            switch (keyCode)
            {
            case 19: return GHPhysicalKey.ArrowUp;
            case 20: return GHPhysicalKey.ArrowDown;
            case 21: return GHPhysicalKey.ArrowLeft;
            case 22: return GHPhysicalKey.ArrowRight;
            case 55: return GHPhysicalKey.Comma;
            case 56: return GHPhysicalKey.Period;
            case 57: return GHPhysicalKey.AltLeft;
            case 58: return GHPhysicalKey.AltRight;
            case 59: return GHPhysicalKey.ShiftLeft;
            case 60: return GHPhysicalKey.ShiftRight;
            case 61: return GHPhysicalKey.Tab;
            case 62: return GHPhysicalKey.Space;
            case 66: return GHPhysicalKey.Enter;
            case 67: return GHPhysicalKey.Backspace; /* KEYCODE_DEL */
            case 68: return GHPhysicalKey.Backquote; /* KEYCODE_GRAVE */
            case 69: return GHPhysicalKey.Minus;
            case 70: return GHPhysicalKey.Equal;
            case 71: return GHPhysicalKey.BracketLeft;
            case 72: return GHPhysicalKey.BracketRight;
            case 73: return GHPhysicalKey.Backslash;
            case 74: return GHPhysicalKey.Semicolon;
            case 75: return GHPhysicalKey.Quote; /* KEYCODE_APOSTROPHE */
            case 76: return GHPhysicalKey.Slash;
            case 82: return GHPhysicalKey.ContextMenu; /* KEYCODE_MENU */
            case 92: return GHPhysicalKey.PageUp;
            case 93: return GHPhysicalKey.PageDown;
            case 111: return GHPhysicalKey.Escape;
            case 112: return GHPhysicalKey.Delete; /* KEYCODE_FORWARD_DEL */
            case 113: return GHPhysicalKey.ControlLeft;
            case 114: return GHPhysicalKey.ControlRight;
            case 115: return GHPhysicalKey.CapsLock;
            case 116: return GHPhysicalKey.ScrollLock;
            case 117: return GHPhysicalKey.MetaLeft;
            case 118: return GHPhysicalKey.MetaRight;
            case 120: return GHPhysicalKey.PrintScreen; /* KEYCODE_SYSRQ */
            case 121: return GHPhysicalKey.Pause; /* KEYCODE_BREAK */
            case 122: return GHPhysicalKey.Home; /* KEYCODE_MOVE_HOME */
            case 123: return GHPhysicalKey.End; /* KEYCODE_MOVE_END */
            case 124: return GHPhysicalKey.Insert;
            case 143: return GHPhysicalKey.NumLock;
            case 154: return GHPhysicalKey.NumpadDivide;
            case 155: return GHPhysicalKey.NumpadMultiply;
            case 156: return GHPhysicalKey.NumpadSubtract;
            case 157: return GHPhysicalKey.NumpadAdd;
            case 158: return GHPhysicalKey.NumpadDecimal; /* KEYCODE_NUMPAD_DOT */
            case 160: return GHPhysicalKey.NumpadEnter;
            case 161: return GHPhysicalKey.NumpadEqual;
            case 212: return GHPhysicalKey.Lang2; /* KEYCODE_EISU */
            case 213: return GHPhysicalKey.NonConvert; /* KEYCODE_MUHENKAN */
            case 214: return GHPhysicalKey.Convert; /* KEYCODE_HENKAN */
            case 215: return GHPhysicalKey.KanaMode; /* KEYCODE_KATAKANA_HIRAGANA */
            case 216: return GHPhysicalKey.IntlYen;
            case 217: return GHPhysicalKey.IntlRo;
            case 218: return GHPhysicalKey.Lang1; /* KEYCODE_KANA */
            default:
                return GHPhysicalKey.None;
            }
        }

        /* USB HID usages of the keyboard page (0x07), as UIKey.KeyCode reports them on iOS */
        public static GHPhysicalKey FromHidUsage(int usage)
        {
            if (usage >= 0x04 && usage <= 0x1D)
                return GHPhysicalKey.KeyA + (usage - 0x04);
            if (usage >= 0x1E && usage <= 0x26)
                return GHPhysicalKey.Digit1 + (usage - 0x1E);
            if (usage >= 0x3A && usage <= 0x45)
                return GHPhysicalKey.F1 + (usage - 0x3A);
            if (usage >= 0x59 && usage <= 0x61)
                return GHPhysicalKey.Numpad1 + (usage - 0x59);
            if (usage >= 0x68 && usage <= 0x73)
                return GHPhysicalKey.F13 + (usage - 0x68);

            switch (usage)
            {
            case 0x27: return GHPhysicalKey.Digit0;
            case 0x28: return GHPhysicalKey.Enter;
            case 0x29: return GHPhysicalKey.Escape;
            case 0x2A: return GHPhysicalKey.Backspace;
            case 0x2B: return GHPhysicalKey.Tab;
            case 0x2C: return GHPhysicalKey.Space;
            case 0x2D: return GHPhysicalKey.Minus;
            case 0x2E: return GHPhysicalKey.Equal;
            case 0x2F: return GHPhysicalKey.BracketLeft;
            case 0x30: return GHPhysicalKey.BracketRight;
            case 0x31: return GHPhysicalKey.Backslash;
            case 0x32: return GHPhysicalKey.Backslash; /* Non-US # and ~, at the backslash position of ISO boards */
            case 0x33: return GHPhysicalKey.Semicolon;
            case 0x34: return GHPhysicalKey.Quote;
            case 0x35: return GHPhysicalKey.Backquote;
            case 0x36: return GHPhysicalKey.Comma;
            case 0x37: return GHPhysicalKey.Period;
            case 0x38: return GHPhysicalKey.Slash;
            case 0x39: return GHPhysicalKey.CapsLock;
            case 0x46: return GHPhysicalKey.PrintScreen;
            case 0x47: return GHPhysicalKey.ScrollLock;
            case 0x48: return GHPhysicalKey.Pause;
            case 0x49: return GHPhysicalKey.Insert;
            case 0x4A: return GHPhysicalKey.Home;
            case 0x4B: return GHPhysicalKey.PageUp;
            case 0x4C: return GHPhysicalKey.Delete;
            case 0x4D: return GHPhysicalKey.End;
            case 0x4E: return GHPhysicalKey.PageDown;
            case 0x4F: return GHPhysicalKey.ArrowRight;
            case 0x50: return GHPhysicalKey.ArrowLeft;
            case 0x51: return GHPhysicalKey.ArrowDown;
            case 0x52: return GHPhysicalKey.ArrowUp;
            case 0x53: return GHPhysicalKey.NumLock;
            case 0x54: return GHPhysicalKey.NumpadDivide;
            case 0x55: return GHPhysicalKey.NumpadMultiply;
            case 0x56: return GHPhysicalKey.NumpadSubtract;
            case 0x57: return GHPhysicalKey.NumpadAdd;
            case 0x58: return GHPhysicalKey.NumpadEnter;
            case 0x62: return GHPhysicalKey.Numpad0;
            case 0x63: return GHPhysicalKey.NumpadDecimal;
            case 0x64: return GHPhysicalKey.IntlBackslash;
            case 0x65: return GHPhysicalKey.ContextMenu;
            case 0x67: return GHPhysicalKey.NumpadEqual;
            case 0x75: return GHPhysicalKey.Insert; /* Help, where Apple keyboards have Insert */
            case 0x87: return GHPhysicalKey.IntlRo;
            case 0x88: return GHPhysicalKey.KanaMode;
            case 0x89: return GHPhysicalKey.IntlYen;
            case 0x8A: return GHPhysicalKey.Convert;
            case 0x8B: return GHPhysicalKey.NonConvert;
            case 0x90: return GHPhysicalKey.Lang1;
            case 0x91: return GHPhysicalKey.Lang2;
            case 0xE0: return GHPhysicalKey.ControlLeft;
            case 0xE1: return GHPhysicalKey.ShiftLeft;
            case 0xE2: return GHPhysicalKey.AltLeft;
            case 0xE3: return GHPhysicalKey.MetaLeft;
            case 0xE4: return GHPhysicalKey.ControlRight;
            case 0xE5: return GHPhysicalKey.ShiftRight;
            case 0xE6: return GHPhysicalKey.AltRight;
            case 0xE7: return GHPhysicalKey.MetaRight;
            default:
                return GHPhysicalKey.None;
            }
        }

        /* 'a'-'z' for KeyA-KeyZ, else '\0' */
        public static char UsLetter(GHPhysicalKey key)
        {
            if (key >= GHPhysicalKey.KeyA && key <= GHPhysicalKey.KeyZ)
                return (char)('a' + (key - GHPhysicalKey.KeyA));
            return '\0';
        }

        /* The character the key types on the US layout, for the alphanumeric block; '\0' otherwise */
        public static char UsCharacter(GHPhysicalKey key, bool shift)
        {
            if (key >= GHPhysicalKey.KeyA && key <= GHPhysicalKey.KeyZ)
                return (char)((shift ? 'A' : 'a') + (key - GHPhysicalKey.KeyA));

            switch (key)
            {
            case GHPhysicalKey.Digit1: return shift ? '!' : '1';
            case GHPhysicalKey.Digit2: return shift ? '@' : '2';
            case GHPhysicalKey.Digit3: return shift ? '#' : '3';
            case GHPhysicalKey.Digit4: return shift ? '$' : '4';
            case GHPhysicalKey.Digit5: return shift ? '%' : '5';
            case GHPhysicalKey.Digit6: return shift ? '^' : '6';
            case GHPhysicalKey.Digit7: return shift ? '&' : '7';
            case GHPhysicalKey.Digit8: return shift ? '*' : '8';
            case GHPhysicalKey.Digit9: return shift ? '(' : '9';
            case GHPhysicalKey.Digit0: return shift ? ')' : '0';
            case GHPhysicalKey.Backquote: return shift ? '~' : '`';
            case GHPhysicalKey.Minus: return shift ? '_' : '-';
            case GHPhysicalKey.Equal: return shift ? '+' : '=';
            case GHPhysicalKey.BracketLeft: return shift ? '{' : '[';
            case GHPhysicalKey.BracketRight: return shift ? '}' : ']';
            case GHPhysicalKey.Backslash: return shift ? '|' : '\\';
            case GHPhysicalKey.IntlBackslash: return shift ? '|' : '\\'; /* as the US layout of Windows types it */
            case GHPhysicalKey.Semicolon: return shift ? ':' : ';';
            case GHPhysicalKey.Quote: return shift ? '"' : '\'';
            case GHPhysicalKey.Comma: return shift ? '<' : ',';
            case GHPhysicalKey.Period: return shift ? '>' : '.';
            case GHPhysicalKey.Slash: return shift ? '?' : '/';
            case GHPhysicalKey.Space: return ' ';
            default:
                return '\0';
            }
        }

        public static bool IsModifier(GHPhysicalKey key)
        {
            switch (key)
            {
            case GHPhysicalKey.ShiftLeft:
            case GHPhysicalKey.ShiftRight:
            case GHPhysicalKey.ControlLeft:
            case GHPhysicalKey.ControlRight:
            case GHPhysicalKey.AltLeft:
            case GHPhysicalKey.AltRight:
            case GHPhysicalKey.MetaLeft:
            case GHPhysicalKey.MetaRight:
                return true;
            default:
                return false;
            }
        }

        /* Caps Lock and Num Lock change a state and type nothing */
        public static bool IsLock(GHPhysicalKey key)
        {
            return key == GHPhysicalKey.CapsLock || key == GHPhysicalKey.NumLock;
        }

        /* The keys of the numeric keypad except Num Lock */
        public static bool IsKeypad(GHPhysicalKey key)
        {
            return key >= GHPhysicalKey.Numpad0 && key <= GHPhysicalKey.NumpadEqual;
        }

        /* The special key a keypad key types with Num Lock off: the digits and Decimal as the navigation keys printed
           on them, keypad 5 as itself; None for a keypad key Num Lock does not change and for any other key */
        public static GHSpecialKey KeypadAsNavigation(GHPhysicalKey key)
        {
            switch (key)
            {
            case GHPhysicalKey.Numpad0: return GHSpecialKey.Insert;
            case GHPhysicalKey.Numpad1: return GHSpecialKey.End;
            case GHPhysicalKey.Numpad2: return GHSpecialKey.Down;
            case GHPhysicalKey.Numpad3: return GHSpecialKey.PageDown;
            case GHPhysicalKey.Numpad4: return GHSpecialKey.Left;
            case GHPhysicalKey.Numpad5: return GHSpecialKey.NumberPad5;
            case GHPhysicalKey.Numpad6: return GHSpecialKey.Right;
            case GHPhysicalKey.Numpad7: return GHSpecialKey.Home;
            case GHPhysicalKey.Numpad8: return GHSpecialKey.Up;
            case GHPhysicalKey.Numpad9: return GHSpecialKey.PageUp;
            case GHPhysicalKey.NumpadDecimal: return GHSpecialKey.Delete;
            default:
                return GHSpecialKey.None;
            }
        }

        /* Letters, digits, punctuation, the international keys and Space */
        public static bool IsAlphanumericBlock(GHPhysicalKey key)
        {
            return key >= GHPhysicalKey.KeyA && key <= GHPhysicalKey.Space;
        }
    }
}
