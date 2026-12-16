#if GNH_AVALONIA && MACOS
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia.Input;
using GnollHackX;

namespace GnollHackM
{
    /* The character a key types with no modifiers in the current keyboard layout, through the Text Input Sources and
       UCKeyTranslate, as Avalonia.Native computes key symbols. Avalonia reports only the Option-modified symbol, and a
       key from it, so this tells which letter an Option combination is pressed on. ReadCurrentLayout reads the whole
       layout, with Option as the AltGr level. Main thread. */
    internal static class GHMacKeyboardLayout
    {
        private const string HIToolboxLibrary = "/System/Library/Frameworks/Carbon.framework/Frameworks/HIToolbox.framework/HIToolbox";
        private const string CoreServicesLibrary = "/System/Library/Frameworks/CoreServices.framework/CoreServices";
        private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const ushort kUCKeyActionDown = 0;
        private const uint kUCKeyTranslateNoDeadKeysMask = 1;
        private const ushort kVK_Space = 0x31;
        /* UCKeyTranslate modifier states: the Carbon modifier bits shifted right by 8 */
        private const uint ShiftModifierState = 0x02;
        private const uint OptionModifierState = 0x08;
        /* KBGetLayoutType results, four-character codes */
        private const uint kKeyboardJIS = 0x4A495320;
        private const uint kKeyboardISO = 0x49534F20;
        private const uint kKeyboardANSI = 0x414E5349;
        private const string KeyLayoutPrefix = "com.apple.keylayout.";

        [StructLayout(LayoutKind.Sequential)]
        private struct CFRange
        {
            public nint Location;
            public nint Length;

            public CFRange(nint location, nint length)
            {
                Location = location;
                Length = length;
            }
        }

        [DllImport(HIToolboxLibrary)]
        private static extern IntPtr TISCopyCurrentKeyboardLayoutInputSource();

        [DllImport(HIToolboxLibrary)]
        private static extern IntPtr TISGetInputSourceProperty(IntPtr inputSource, IntPtr propertyKey);

        [DllImport(HIToolboxLibrary)]
        private static extern byte LMGetKbdType();

        [DllImport(HIToolboxLibrary)]
        private static extern uint KBGetLayoutType(short iKeyboardType);

        [DllImport(CoreServicesLibrary, CharSet = CharSet.Unicode)]
        private static extern int UCKeyTranslate(IntPtr keyLayoutPtr, ushort virtualKeyCode, ushort keyAction, uint modifierKeyState,
            uint keyboardType, uint keyTranslateOptions, ref uint deadKeyState, nuint maxStringLength, out nuint actualStringLength,
            [Out] char[] unicodeString);

        [DllImport(CoreFoundationLibrary)]
        private static extern IntPtr CFDataGetBytePtr(IntPtr data);

        [DllImport(CoreFoundationLibrary)]
        private static extern void CFRelease(IntPtr value);

        [DllImport(CoreFoundationLibrary)]
        private static extern nint CFStringGetLength(IntPtr theString);

        [DllImport(CoreFoundationLibrary, CharSet = CharSet.Unicode)]
        private static extern void CFStringGetCharacters(IntPtr theString, CFRange range, [Out] char[] buffer);

        [DllImport(CoreFoundationLibrary)]
        private static extern nint CFArrayGetCount(IntPtr theArray);

        [DllImport(CoreFoundationLibrary)]
        private static extern IntPtr CFArrayGetValueAtIndex(IntPtr theArray, nint idx);

        private static IntPtr _layoutDataKey = IntPtr.Zero;
        private static IntPtr _sourceIdKey = IntPtr.Zero;
        private static IntPtr _languagesKey = IntPtr.Zero;
        private static bool _failed = false;

        /* Built-in layout ids of the macOS keyboard layouts, by the input source id after "com.apple.keylayout." */
        private static readonly Dictionary<string, string> _builtInIdsBySourceName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "US", "us" }, { "ABC", "us" }, { "British", "gb" }, { "British-PC", "gb" }, { "USInternational-PC", "us-intl" },
            { "ABC-Extended", "us-intl" }, { "Finnish", "fi" }, { "FinnishExtended", "fi" }, { "FinnishSami-PC", "fi" },
            { "Swedish", "fi" }, { "Swedish-Pro", "fi" }, { "Norwegian", "no" }, { "NorwegianExtended", "no" },
            { "Danish", "dk" }, { "German", "de" }, { "SwissGerman", "ch" }, { "French", "fr" }, { "French-PC", "fr" },
            { "French-numerical", "fr" }, { "Belgian", "be" }, { "Dutch", "nl" }, { "Spanish", "es" }, { "Spanish-ISO", "es" },
            { "Italian", "it" }, { "Italian-Pro", "it" }, { "Portuguese", "pt" }, { "Brazilian", "br" },
            { "Brazilian-ABNT2", "br" }, { "Brazilian-Pro", "br" }, { "Polish", "pl" }, { "PolishPro", "pl" },
            { "Czech", "cz" }, { "Turkish-QWERTY", "tr" }, { "Turkish-QWERTY-PC", "tr" }, { "Dvorak", "us-dvorak" },
            { "Colemak", "us-colemak" }, { "Russian", "ru" }, { "RussianWin", "ru" }, { "Russian-Phonetic", "ru" },
            { "Ukrainian", "ua" }, { "Ukrainian-PC", "ua" }, { "Bulgarian", "bg" }, { "Bulgarian-Phonetic", "bg" },
            { "Greek", "gr" }, { "GreekPolytonic", "gr" }, { "Hebrew", "il" }, { "Hebrew-PC", "il" }, { "Arabic", "ara" },
            { "Arabic-PC", "ara" }, { "Thai", "th" }, { "Thai-PattaChote", "th" },
        };

        /* '\0' when the key is not on the main block or the layout cannot be read */
        public static char GetBaseCharacter(PhysicalKey physicalKey)
        {
            int scanCode = GetScanCode(physicalKey);
            if (scanCode < 0 || _failed)
                return '\0';

            IntPtr source = IntPtr.Zero;
            try
            {
                if (_layoutDataKey == IntPtr.Zero)
                {
                    IntPtr library = NativeLibrary.Load(HIToolboxLibrary);
                    _layoutDataKey = Marshal.ReadIntPtr(NativeLibrary.GetExport(library, "kTISPropertyUnicodeKeyLayoutData"));
                }

                source = TISCopyCurrentKeyboardLayoutInputSource();
                if (source == IntPtr.Zero)
                    return '\0';
                IntPtr data = TISGetInputSourceProperty(source, _layoutDataKey);
                if (data == IntPtr.Zero)
                    return '\0';
                IntPtr layout = CFDataGetBytePtr(data);
                if (layout == IntPtr.Zero)
                    return '\0';

                char[] buffer = new char[4];
                uint deadKeyState = 0;
                nuint length;
                if (UCKeyTranslate(layout, (ushort)scanCode, kUCKeyActionDown, 0, LMGetKbdType(), kUCKeyTranslateNoDeadKeysMask,
                    ref deadKeyState, (nuint)buffer.Length, out length, buffer) != 0 || deadKeyState != 0 || length != 1)
                    return '\0';
                return buffer[0];
            }
            catch (Exception ex)
            {
                /* A missing symbol fails the same way every time: stop asking */
                _failed = true;
                Console.Error.WriteLine("GHMacKeyboardLayout: " + ex.Message);
                return '\0';
            }
            finally
            {
                if (source != IntPtr.Zero)
                    CFRelease(source);
            }
        }

        /* The layout of the current keyboard input source: base, Shift, Option and Option+Shift, with dead keys. Named
           after the built-in layout for the input source id, else after the id. Null when the layout cannot be read. */
        public static GHKeyboardLayout ReadCurrentLayout()
        {
            if (_failed)
                return null;

            IntPtr source = IntPtr.Zero;
            try
            {
                if (!LoadPropertyKeys())
                    return null;
                source = TISCopyCurrentKeyboardLayoutInputSource();
                if (source == IntPtr.Zero)
                    return null;
                IntPtr data = TISGetInputSourceProperty(source, _layoutDataKey);
                if (data == IntPtr.Zero)
                    return null;
                IntPtr keyLayout = CFDataGetBytePtr(data);
                if (keyLayout == IntPtr.Zero)
                    return null;

                string sourceId = GetCFString(TISGetInputSourceProperty(source, _sourceIdKey)) ?? "";
                string sourceName = sourceId.StartsWith(KeyLayoutPrefix, StringComparison.Ordinal)
                    ? sourceId.Substring(KeyLayoutPrefix.Length) : sourceId;
                string builtInId;
                GHKeyboardLayout builtIn = _builtInIdsBySourceName.TryGetValue(sourceName, out builtInId)
                    ? GHKeyboardLayout.GetBuiltIn(builtInId) : null;

                byte keyboardType = LMGetKbdType();
                GHKeyboardLayout layout = new GHKeyboardLayout(
                    builtIn != null ? builtIn.Id : "mac-" + sourceName,
                    builtIn != null ? builtIn.DisplayName : (sourceName.Length > 0 ? sourceName : "macOS"),
                    builtIn != null ? builtIn.FormFactor : GHKeyboardFormFactor.Ansi,
                    builtIn != null ? builtIn.IsLatin : true);

                uint[] modifierStates = new uint[] { 0, ShiftModifierState, OptionModifierState, OptionModifierState | ShiftModifierState };
                char[] buffer = new char[8];
                foreach (GHPhysicalKey key in GHKeyboardLayout.CharacterKeys)
                {
                    int keyCode = GetMacKeyCode(key);
                    if (keyCode < 0)
                        continue;
                    for (int level = 0; level < GHKeyboardLayout.LevelCount; level++)
                    {
                        bool isDead;
                        string text = TranslateKey(keyLayout, (ushort)keyCode, modifierStates[level], keyboardType, buffer, out isDead);
                        if (text != null)
                            layout.SetLevel(key, (GHKeyboardLevel)level, text, isDead);
                    }
                }

                GHKeyboardFormFactor formFactor = layout.FormFactor;
                uint physicalType = GetPhysicalLayoutType(keyboardType);
                if (physicalType == kKeyboardISO)
                    formFactor = GHKeyboardFormFactor.Iso;
                else if (physicalType == kKeyboardJIS)
                    formFactor = GHKeyboardFormFactor.Jis;
                else if (physicalType == kKeyboardANSI)
                    formFactor = GHKeyboardFormFactor.Ansi;
                else if (builtIn == null)
                    formFactor = layout.GuessFormFactor();
                return layout.Clone(null, null, formFactor, builtIn != null ? builtIn.IsLatin : layout.HasLatinLetters());
            }
            catch (Exception ex)
            {
                /* A missing symbol fails the same way every time: stop asking */
                _failed = true;
                Console.Error.WriteLine("GHMacKeyboardLayout: " + ex.Message);
                return null;
            }
            finally
            {
                if (source != IntPtr.Zero)
                    CFRelease(source);
            }
        }

        /* The first language of the current keyboard input source, such as "fi"; null when it cannot be read */
        public static string CurrentLanguage
        {
            get
            {
                if (_failed)
                    return null;
                IntPtr source = IntPtr.Zero;
                try
                {
                    if (!LoadPropertyKeys())
                        return null;
                    source = TISCopyCurrentKeyboardLayoutInputSource();
                    if (source == IntPtr.Zero)
                        return null;
                    IntPtr languages = TISGetInputSourceProperty(source, _languagesKey);
                    if (languages == IntPtr.Zero || CFArrayGetCount(languages) <= 0)
                        return null;
                    return GetCFString(CFArrayGetValueAtIndex(languages, 0));
                }
                catch (Exception ex)
                {
                    _failed = true;
                    Console.Error.WriteLine("GHMacKeyboardLayout: " + ex.Message);
                    return null;
                }
                finally
                {
                    if (source != IntPtr.Zero)
                        CFRelease(source);
                }
            }
        }

        /* 0 when HIToolbox cannot tell; the layout is still usable without it */
        private static uint GetPhysicalLayoutType(byte keyboardType)
        {
            try
            {
                return KBGetLayoutType(keyboardType);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GHMacKeyboardLayout: " + ex.Message);
                return 0;
            }
        }

        private static bool LoadPropertyKeys()
        {
            if (_layoutDataKey != IntPtr.Zero && _sourceIdKey != IntPtr.Zero && _languagesKey != IntPtr.Zero)
                return true;
            IntPtr library = NativeLibrary.Load(HIToolboxLibrary);
            _layoutDataKey = Marshal.ReadIntPtr(NativeLibrary.GetExport(library, "kTISPropertyUnicodeKeyLayoutData"));
            _sourceIdKey = Marshal.ReadIntPtr(NativeLibrary.GetExport(library, "kTISPropertyInputSourceID"));
            _languagesKey = Marshal.ReadIntPtr(NativeLibrary.GetExport(library, "kTISPropertyInputSourceLanguages"));
            return _layoutDataKey != IntPtr.Zero && _sourceIdKey != IntPtr.Zero && _languagesKey != IntPtr.Zero;
        }

        /* Null when the key types nothing or a control character. A dead key's text is what it types before a space. */
        private static string TranslateKey(IntPtr keyLayout, ushort keyCode, uint modifierState, byte keyboardType, char[] buffer,
            out bool isDead)
        {
            isDead = false;
            uint deadKeyState = 0;
            nuint length;
            if (UCKeyTranslate(keyLayout, keyCode, kUCKeyActionDown, modifierState, keyboardType, 0, ref deadKeyState,
                (nuint)buffer.Length, out length, buffer) != 0)
                return null;
            if (length == 0 && deadKeyState != 0)
            {
                isDead = true;
                if (UCKeyTranslate(keyLayout, kVK_Space, kUCKeyActionDown, 0, keyboardType, 0, ref deadKeyState,
                    (nuint)buffer.Length, out length, buffer) != 0)
                    return null;
            }
            if (length == 0 || length > (nuint)buffer.Length)
                return null;
            string text = new string(buffer, 0, (int)length);
            if (isDead)
                text = text.Trim();
            if (text.Length == 0)
                return null;
            foreach (char c in text)
            {
                if (c < 0x20 || c == 0x7F)
                    return null;
            }
            return text;
        }

        private static string GetCFString(IntPtr value)
        {
            if (value == IntPtr.Zero)
                return null;
            nint length = CFStringGetLength(value);
            if (length <= 0)
                return null;
            char[] characters = new char[(int)length];
            CFStringGetCharacters(value, new CFRange(0, length), characters);
            return new string(characters);
        }

        /* macOS virtual key codes (Events.h) of the keys GHKeyboardLayout.CharacterKeys lists; -1 for others */
        private static int GetMacKeyCode(GHPhysicalKey key)
        {
            switch (key)
            {
            case GHPhysicalKey.KeyA: return 0x00;
            case GHPhysicalKey.KeyS: return 0x01;
            case GHPhysicalKey.KeyD: return 0x02;
            case GHPhysicalKey.KeyF: return 0x03;
            case GHPhysicalKey.KeyH: return 0x04;
            case GHPhysicalKey.KeyG: return 0x05;
            case GHPhysicalKey.KeyZ: return 0x06;
            case GHPhysicalKey.KeyX: return 0x07;
            case GHPhysicalKey.KeyC: return 0x08;
            case GHPhysicalKey.KeyV: return 0x09;
            case GHPhysicalKey.IntlBackslash: return 0x0A;
            case GHPhysicalKey.KeyB: return 0x0B;
            case GHPhysicalKey.KeyQ: return 0x0C;
            case GHPhysicalKey.KeyW: return 0x0D;
            case GHPhysicalKey.KeyE: return 0x0E;
            case GHPhysicalKey.KeyR: return 0x0F;
            case GHPhysicalKey.KeyY: return 0x10;
            case GHPhysicalKey.KeyT: return 0x11;
            case GHPhysicalKey.Digit1: return 0x12;
            case GHPhysicalKey.Digit2: return 0x13;
            case GHPhysicalKey.Digit3: return 0x14;
            case GHPhysicalKey.Digit4: return 0x15;
            case GHPhysicalKey.Digit6: return 0x16;
            case GHPhysicalKey.Digit5: return 0x17;
            case GHPhysicalKey.Equal: return 0x18;
            case GHPhysicalKey.Digit9: return 0x19;
            case GHPhysicalKey.Digit7: return 0x1A;
            case GHPhysicalKey.Minus: return 0x1B;
            case GHPhysicalKey.Digit8: return 0x1C;
            case GHPhysicalKey.Digit0: return 0x1D;
            case GHPhysicalKey.BracketRight: return 0x1E;
            case GHPhysicalKey.KeyO: return 0x1F;
            case GHPhysicalKey.KeyU: return 0x20;
            case GHPhysicalKey.BracketLeft: return 0x21;
            case GHPhysicalKey.KeyI: return 0x22;
            case GHPhysicalKey.KeyP: return 0x23;
            case GHPhysicalKey.KeyL: return 0x25;
            case GHPhysicalKey.KeyJ: return 0x26;
            case GHPhysicalKey.Quote: return 0x27;
            case GHPhysicalKey.KeyK: return 0x28;
            case GHPhysicalKey.Semicolon: return 0x29;
            case GHPhysicalKey.Backslash: return 0x2A;
            case GHPhysicalKey.Comma: return 0x2B;
            case GHPhysicalKey.Slash: return 0x2C;
            case GHPhysicalKey.KeyN: return 0x2D;
            case GHPhysicalKey.KeyM: return 0x2E;
            case GHPhysicalKey.Period: return 0x2F;
            case GHPhysicalKey.Backquote: return 0x32;
            case GHPhysicalKey.IntlYen: return 0x5D;
            case GHPhysicalKey.IntlRo: return 0x5E;
            default: return -1;
            }
        }

        /* macOS virtual key codes of the main block (Events.h), as Avalonia.Native's KeyTransform.mm maps them */
        private static int GetScanCode(PhysicalKey key)
        {
            switch (key)
            {
            case PhysicalKey.A: return 0x00;
            case PhysicalKey.S: return 0x01;
            case PhysicalKey.D: return 0x02;
            case PhysicalKey.F: return 0x03;
            case PhysicalKey.H: return 0x04;
            case PhysicalKey.G: return 0x05;
            case PhysicalKey.Z: return 0x06;
            case PhysicalKey.X: return 0x07;
            case PhysicalKey.C: return 0x08;
            case PhysicalKey.V: return 0x09;
            case PhysicalKey.IntlBackslash: return 0x0A;
            case PhysicalKey.B: return 0x0B;
            case PhysicalKey.Q: return 0x0C;
            case PhysicalKey.W: return 0x0D;
            case PhysicalKey.E: return 0x0E;
            case PhysicalKey.R: return 0x0F;
            case PhysicalKey.Y: return 0x10;
            case PhysicalKey.T: return 0x11;
            case PhysicalKey.Digit1: return 0x12;
            case PhysicalKey.Digit2: return 0x13;
            case PhysicalKey.Digit3: return 0x14;
            case PhysicalKey.Digit4: return 0x15;
            case PhysicalKey.Digit6: return 0x16;
            case PhysicalKey.Digit5: return 0x17;
            case PhysicalKey.Equal: return 0x18;
            case PhysicalKey.Digit9: return 0x19;
            case PhysicalKey.Digit7: return 0x1A;
            case PhysicalKey.Minus: return 0x1B;
            case PhysicalKey.Digit8: return 0x1C;
            case PhysicalKey.Digit0: return 0x1D;
            case PhysicalKey.BracketRight: return 0x1E;
            case PhysicalKey.O: return 0x1F;
            case PhysicalKey.U: return 0x20;
            case PhysicalKey.BracketLeft: return 0x21;
            case PhysicalKey.I: return 0x22;
            case PhysicalKey.P: return 0x23;
            case PhysicalKey.L: return 0x25;
            case PhysicalKey.J: return 0x26;
            case PhysicalKey.Quote: return 0x27;
            case PhysicalKey.K: return 0x28;
            case PhysicalKey.Semicolon: return 0x29;
            case PhysicalKey.Backslash: return 0x2A;
            case PhysicalKey.Comma: return 0x2B;
            case PhysicalKey.Slash: return 0x2C;
            case PhysicalKey.N: return 0x2D;
            case PhysicalKey.M: return 0x2E;
            case PhysicalKey.Period: return 0x2F;
            case PhysicalKey.Backquote: return 0x32;
            default: return -1;
            }
        }
    }

    /* The macOS reader for GHKeyboardLayout.Reader. Main thread. */
    internal sealed class GHMacKeyboardLayoutReader : IGHKeyboardLayoutReader
    {
        public GHKeyboardLayout ReadCurrentLayout()
        {
            return GHMacKeyboardLayout.ReadCurrentLayout();
        }

        public string CurrentLanguage { get { return GHMacKeyboardLayout.CurrentLanguage; } }
    }
}
#endif
