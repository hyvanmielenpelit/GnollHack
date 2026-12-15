#if LINUX
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GnollHackX;

namespace GnollHackM
{
    /* Reads the live XKB keymap of the X server, the one Avalonia's key events come from, in its active group. The
       layout takes the id and name of the built-in layout with the same Base and Shift levels, else "xkb-<table id>"
       and the name "Detected keyboard". Each read opens its own display connection, so it sees a layout change made
       since the last read. Any thread. */
    internal sealed unsafe class GHX11KeyboardLayout : IGHKeyboardLayoutReader
    {
        private const string LibX11 = "libX11.so.6";
        private const string LibXkbCommon = "libxkbcommon.so.0";
        private const uint XkbUseCoreKbd = 0x0100;
        private const int XkbStateRecSize = 32;
        private const int MaxEvdevCode = 247;
        private const int X11KeycodeOffset = 8;
        private const string DetectedName = "Detected keyboard";

        [DllImport(LibX11)]
        private static extern IntPtr XOpenDisplay(IntPtr name);

        [DllImport(LibX11)]
        private static extern int XCloseDisplay(IntPtr display);

        [DllImport(LibX11)]
        private static extern int XkbGetState(IntPtr display, uint deviceSpec, byte* state);

        [DllImport(LibX11)]
        private static extern UIntPtr XkbKeycodeToKeysym(IntPtr display, byte keycode, int group, int level);

        /* Null: the X server does not name the input language, so the UI culture is the fallback */
        public string CurrentLanguage { get { return null; } }

        public GHKeyboardLayout ReadCurrentLayout()
        {
            IntPtr display = IntPtr.Zero;
            IntPtr xkbCommon = IntPtr.Zero;
            try
            {
                display = XOpenDisplay(IntPtr.Zero);
                if (display == IntPtr.Zero)
                    return null;

                delegate* unmanaged<uint, uint> keysymToUtf32 = null;
                IntPtr export;
                if (NativeLibrary.TryLoad(LibXkbCommon, out xkbCommon)
                    && NativeLibrary.TryGetExport(xkbCommon, "xkb_keysym_to_utf32", out export))
                    keysymToUtf32 = (delegate* unmanaged<uint, uint>)export;

                GHKeyboardLayout live = ReadKeymap(display, ReadGroup(display), keysymToUtf32);
                if (live == null)
                    return null;

                GHKeyboardLayout builtIn = GHKeyboardLayout.FindMatchingBuiltIn(live);
                GHKeyboardLayout layout = builtIn != null
                    ? live.Clone(builtIn.Id, builtIn.DisplayName, builtIn.FormFactor, builtIn.IsLatin)
                    : live.Clone("xkb-" + live.TableId(), DetectedName, live.GuessFormFactor(),
                        live.HasLatinLetters());
                layout.MakeReadOnly();
                return layout;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GHX11KeyboardLayout: " + ex.Message);
                return null;
            }
            finally
            {
                if (xkbCommon != IntPtr.Zero)
                    NativeLibrary.Free(xkbCommon);
                if (display != IntPtr.Zero)
                    XCloseDisplay(display);
            }
        }

        /* XkbStateRec starts with the effective group as an unsigned char */
        private static int ReadGroup(IntPtr display)
        {
            byte* state = stackalloc byte[XkbStateRecSize];
            if (XkbGetState(display, XkbUseCoreKbd, state) != 0)
                return 0;
            return state[0];
        }

        /* Null when no character key types anything */
        private static GHKeyboardLayout ReadKeymap(IntPtr display, int group,
            delegate* unmanaged<uint, uint> keysymToUtf32)
        {
            HashSet<GHPhysicalKey> remaining = new HashSet<GHPhysicalKey>(GHKeyboardLayout.CharacterKeys);
            GHKeyboardLayout layout = new GHKeyboardLayout("xkb", DetectedName, GHKeyboardFormFactor.Ansi, true);
            bool any = false;
            int code, level;
            for (code = 1; code <= MaxEvdevCode; code++)
            {
                GHPhysicalKey key = GHPhysicalKeys.FromLinuxKeyCode(code);
                if (!remaining.Remove(key))
                    continue;
                for (level = 0; level < GHKeyboardLayout.LevelCount; level++)
                {
                    ulong keysym = (ulong)XkbKeycodeToKeysym(display, (byte)(code + X11KeycodeOffset), group, level);
                    if (keysym == 0)
                        continue;
                    bool isDead;
                    string text = TextOf(keysym, keysymToUtf32, out isDead);
                    if (text == null)
                        continue;
                    layout.SetLevel(key, (GHKeyboardLevel)level, text, isDead);
                    any = true;
                }
            }
            return any ? layout : null;
        }

        private static string TextOf(ulong keysym, delegate* unmanaged<uint, uint> keysymToUtf32, out bool isDead)
        {
            isDead = false;
            if (keysym > uint.MaxValue)
                return null;
            bool isDeadKeysym = keysym >= 0xFE50 && keysym <= 0xFE93;
            if (keysymToUtf32 == null || isDeadKeysym)
                return GHKeyboardLayout.TextOfXKeysym((long)keysym, out isDead);
            uint codePoint = keysymToUtf32((uint)keysym);
            if (codePoint < 0x20 || (codePoint >= 0x7F && codePoint <= 0x9F) || codePoint > 0x10FFFF
                || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
                return null;
            return char.ConvertFromUtf32((int)codePoint);
        }
    }
}
#endif
