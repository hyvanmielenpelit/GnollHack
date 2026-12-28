#if GNH_MAUI && (WINDOWS || WINDOWS_AVALONIA)
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using GnollHackX;
using Microsoft.Win32;

namespace GnollHackM
{
    /* Reads the keyboard layout active in the foreground window's thread, with the calls of
       Generate-GHKeyboardLayouts.ps1: MapVirtualKeyEx for each scan code and ToUnicodeEx for the base, Shift, AltGr
       (Ctrl+Alt) and AltGr+Shift levels. ToUnicodeEx gets flag 0x4, so a pending dead key of the user is kept. The
       layout takes the id and name of the built-in layout with the same KLID, else "win-<KLID>" and the name Windows
       gives it. Any thread. */
    internal sealed class GHWindowsKeyboardLayout : IGHKeyboardLayoutReader
    {
        private const uint MAPVK_VSC_TO_VK_EX = 3;
        private const uint ToUnicodeNoStateChange = 0x4;
        private const int VK_SHIFT = 0x10;
        private const uint VK_SPACE = 0x20;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_LSHIFT = 0xA0;
        private const int VK_LCONTROL = 0xA2;
        private const int VK_RMENU = 0xA5;
        private const int KL_NAMELENGTH = 9;
        private const int LOCALE_NAME_MAX_LENGTH = 85;
        private const string KeyboardLayoutsKey = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetKeyboardLayoutNameW([Out] char[] pwszKLID);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyExW(uint uCode, uint uMapType, IntPtr dwhkl);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out] char[] pwszBuff, int cchBuff,
            uint wFlags, IntPtr dwhkl);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int LCIDToLocaleName(uint Locale, [Out] char[] lpName, int cchName, uint dwFlags);

        private readonly object _cacheLock = new object();
        private IntPtr _cachedHkl = IntPtr.Zero;
        private GHKeyboardLayout _cachedLayout = null;

        public string CurrentLanguage
        {
            get
            {
                IntPtr hkl = GetActiveLayout(out _);
                if (hkl == IntPtr.Zero)
                    return null;
                char[] buffer = new char[LOCALE_NAME_MAX_LENGTH];
                int length = LCIDToLocaleName((uint)(hkl.ToInt64() & 0xFFFF), buffer, buffer.Length, 0);
                return length > 1 ? new string(buffer, 0, length - 1) : null;
            }
        }

        /* Read-only; the same instance until the active layout changes */
        public GHKeyboardLayout ReadCurrentLayout()
        {
            bool isCurrentThread;
            IntPtr hkl = GetActiveLayout(out isCurrentThread);
            if (hkl == IntPtr.Zero)
                return null;
            lock (_cacheLock)
            {
                if (hkl == _cachedHkl && _cachedLayout != null)
                    return _cachedLayout;
            }

            string klid = GetKlid(hkl, isCurrentThread);
            GHKeyboardLayout layout = ReadLayout(hkl, klid);
            layout.MakeReadOnly();
            lock (_cacheLock)
            {
                _cachedHkl = hkl;
                _cachedLayout = layout;
            }
            return layout;
        }

        /* The layout of the foreground window's thread, else of this thread */
        private static IntPtr GetActiveLayout(out bool isCurrentThread)
        {
            uint currentThreadId = GetCurrentThreadId();
            uint threadId = 0;
            IntPtr window = GetForegroundWindow();
            if (window != IntPtr.Zero)
                threadId = GetWindowThreadProcessId(window, out _);
            if (threadId == 0)
                threadId = currentThreadId;
            isCurrentThread = threadId == currentThreadId;
            return GetKeyboardLayout(threadId);
        }

        private static GHKeyboardLayout ReadLayout(IntPtr hkl, string klid)
        {
            GHKeyboardLayout builtIn = GHKeyboardLayout.FindByWindowsKlid(klid);
            GHKeyboardLayout layout = new GHKeyboardLayout(
                builtIn != null ? builtIn.Id : "win-" + klid,
                builtIn != null ? builtIn.DisplayName : GetLayoutText(klid) ?? "Windows " + klid,
                builtIn != null ? builtIn.FormFactor : GHKeyboardFormFactor.Ansi,
                builtIn != null ? builtIn.IsLatin : true);

            byte[] state = new byte[256];
            char[] buffer = new char[8];
            /* A space takes a dead key that this thread's keyboard still holds; it would be composed into every text */
            for (int i = 0; i < 4 && ToUnicodeEx(VK_SPACE, 0x39, state, buffer, buffer.Length, 0, hkl) < 0; i++)
                Array.Clear(buffer, 0, buffer.Length);
            foreach (GHPhysicalKey key in GHKeyboardLayout.CharacterKeys)
            {
                int scanCode = GHPhysicalKeys.ToWindowsScanCode(key);
                if (scanCode <= 0 || scanCode > 0xFF)
                    continue;
                uint vk = MapVirtualKeyExW((uint)scanCode, MAPVK_VSC_TO_VK_EX, hkl);
                if (vk == 0)
                    continue;
                for (int level = 0; level < GHKeyboardLayout.LevelCount; level++)
                {
                    SetModifierState(state, level);
                    int length = ToUnicodeEx(vk, (uint)scanCode, state, buffer, buffer.Length, ToUnicodeNoStateChange, hkl);
                    bool isDead = length < 0;
                    if (length == 0)
                        continue;
                    string text = new string(buffer, 0, isDead ? 1 : Math.Min(length, buffer.Length));
                    if (HasControlCharacter(text))
                        continue;
                    layout.SetLevel(key, (GHKeyboardLevel)level, text, isDead);
                }
            }

            if (builtIn == null)
                layout = layout.Clone(null, null, layout.GuessFormFactor(), layout.HasLatinLetters());
            return layout;
        }

        private static void SetModifierState(byte[] state, int level)
        {
            byte shift = (level & 1) != 0 ? (byte)0x80 : (byte)0;
            byte altGr = (level & 2) != 0 ? (byte)0x80 : (byte)0;
            state[VK_SHIFT] = shift;
            state[VK_LSHIFT] = shift;
            state[VK_CONTROL] = altGr;
            state[VK_LCONTROL] = altGr;
            state[VK_MENU] = altGr;
            state[VK_RMENU] = altGr;
        }

        private static bool HasControlCharacter(string text)
        {
            foreach (char c in text)
            {
                if (c < 0x20 || c == 0x7F)
                    return true;
            }
            return false;
        }

        /* The KLID, such as "0000040B": from GetKeyboardLayoutName for this thread's own layout, else from the HKL, whose
           high word is the layout's language for a plain layout, 0xFnnn for a layout variant with Layout Id nnn, and
           0xEnnn for an input method */
        private static string GetKlid(IntPtr hkl, bool isCurrentThread)
        {
            if (isCurrentThread)
            {
                char[] name = new char[KL_NAMELENGTH];
                if (GetKeyboardLayoutNameW(name))
                {
                    int end = Array.IndexOf(name, '\0');
                    string klid = new string(name, 0, end < 0 ? name.Length : end);
                    if (klid.Length == 8)
                        return klid.ToUpperInvariant();
                }
            }

            long value = hkl.ToInt64();
            int languageId = (int)(value & 0xFFFF);
            int device = (int)((value >> 16) & 0xFFFF);
            if ((device & 0xF000) == 0xF000)
            {
                string klid = FindKlidByLayoutId(device & 0x0FFF);
                if (klid != null)
                    return klid;
            }
            else if ((device & 0xF000) != 0xE000)
            {
                return device.ToString("X8", CultureInfo.InvariantCulture);
            }
            return languageId.ToString("X8", CultureInfo.InvariantCulture);
        }

        private static string FindKlidByLayoutId(int layoutId)
        {
            if (!OperatingSystem.IsWindows())
                return null;
            try
            {
                using (RegistryKey layouts = Registry.LocalMachine.OpenSubKey(KeyboardLayoutsKey, writable: false))
                {
                    if (layouts == null)
                        return null;
                    foreach (string klid in layouts.GetSubKeyNames())
                    {
                        using (RegistryKey layout = layouts.OpenSubKey(klid, writable: false))
                        {
                            string id = layout?.GetValue("Layout Id") as string;
                            int parsed;
                            if (id != null && int.TryParse(id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed)
                                && parsed == layoutId)
                                return klid.ToUpperInvariant();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GHWindowsKeyboardLayout: " + ex.Message);
            }
            return null;
        }

        private static string GetLayoutText(string klid)
        {
            if (!OperatingSystem.IsWindows())
                return null;
            try
            {
                using (RegistryKey layout = Registry.LocalMachine.OpenSubKey(KeyboardLayoutsKey + "\\" + klid, writable: false))
                {
                    string text = layout?.GetValue("Layout Text") as string;
                    return string.IsNullOrEmpty(text) ? null : text;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("GHWindowsKeyboardLayout: " + ex.Message);
                return null;
            }
        }
    }
}
#endif
