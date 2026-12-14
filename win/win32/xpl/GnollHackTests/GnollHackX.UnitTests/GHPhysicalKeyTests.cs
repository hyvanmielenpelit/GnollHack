using System;
using System.Collections.Generic;
using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHPhysicalKeys: every key of the alphanumeric block, the function row, the navigation block and the
       keypad maps to the same GHPhysicalKey from its Windows scan code, Avalonia name, Linux key code, Android
       key code and HID usage. The table here is written out independently of the code under test. */
    public class GHPhysicalKeyTests
    {
        private struct Row
        {
            public GHPhysicalKey Key;
            public int Windows;     /* 0xE0xx for an extended scan code */
            public string Avalonia;
            public int Linux;
            public int Android;     /* -1: Android has no key code of its own for the key */
            public int Hid;

            public Row(GHPhysicalKey key, int windows, string avalonia, int linux, int android, int hid)
            {
                Key = key;
                Windows = windows;
                Avalonia = avalonia;
                Linux = linux;
                Android = android;
                Hid = hid;
            }
        }

        private static readonly Row[] Rows =
        {
            new Row(GHPhysicalKey.KeyA, 0x1E, "A", 30, 29, 0x04),
            new Row(GHPhysicalKey.KeyB, 0x30, "B", 48, 30, 0x05),
            new Row(GHPhysicalKey.KeyC, 0x2E, "C", 46, 31, 0x06),
            new Row(GHPhysicalKey.KeyD, 0x20, "D", 32, 32, 0x07),
            new Row(GHPhysicalKey.KeyE, 0x12, "E", 18, 33, 0x08),
            new Row(GHPhysicalKey.KeyF, 0x21, "F", 33, 34, 0x09),
            new Row(GHPhysicalKey.KeyG, 0x22, "G", 34, 35, 0x0A),
            new Row(GHPhysicalKey.KeyH, 0x23, "H", 35, 36, 0x0B),
            new Row(GHPhysicalKey.KeyI, 0x17, "I", 23, 37, 0x0C),
            new Row(GHPhysicalKey.KeyJ, 0x24, "J", 36, 38, 0x0D),
            new Row(GHPhysicalKey.KeyK, 0x25, "K", 37, 39, 0x0E),
            new Row(GHPhysicalKey.KeyL, 0x26, "L", 38, 40, 0x0F),
            new Row(GHPhysicalKey.KeyM, 0x32, "M", 50, 41, 0x10),
            new Row(GHPhysicalKey.KeyN, 0x31, "N", 49, 42, 0x11),
            new Row(GHPhysicalKey.KeyO, 0x18, "O", 24, 43, 0x12),
            new Row(GHPhysicalKey.KeyP, 0x19, "P", 25, 44, 0x13),
            new Row(GHPhysicalKey.KeyQ, 0x10, "Q", 16, 45, 0x14),
            new Row(GHPhysicalKey.KeyR, 0x13, "R", 19, 46, 0x15),
            new Row(GHPhysicalKey.KeyS, 0x1F, "S", 31, 47, 0x16),
            new Row(GHPhysicalKey.KeyT, 0x14, "T", 20, 48, 0x17),
            new Row(GHPhysicalKey.KeyU, 0x16, "U", 22, 49, 0x18),
            new Row(GHPhysicalKey.KeyV, 0x2F, "V", 47, 50, 0x19),
            new Row(GHPhysicalKey.KeyW, 0x11, "W", 17, 51, 0x1A),
            new Row(GHPhysicalKey.KeyX, 0x2D, "X", 45, 52, 0x1B),
            new Row(GHPhysicalKey.KeyY, 0x15, "Y", 21, 53, 0x1C),
            new Row(GHPhysicalKey.KeyZ, 0x2C, "Z", 44, 54, 0x1D),

            new Row(GHPhysicalKey.Digit1, 0x02, "Digit1", 2, 8, 0x1E),
            new Row(GHPhysicalKey.Digit2, 0x03, "Digit2", 3, 9, 0x1F),
            new Row(GHPhysicalKey.Digit3, 0x04, "Digit3", 4, 10, 0x20),
            new Row(GHPhysicalKey.Digit4, 0x05, "Digit4", 5, 11, 0x21),
            new Row(GHPhysicalKey.Digit5, 0x06, "Digit5", 6, 12, 0x22),
            new Row(GHPhysicalKey.Digit6, 0x07, "Digit6", 7, 13, 0x23),
            new Row(GHPhysicalKey.Digit7, 0x08, "Digit7", 8, 14, 0x24),
            new Row(GHPhysicalKey.Digit8, 0x09, "Digit8", 9, 15, 0x25),
            new Row(GHPhysicalKey.Digit9, 0x0A, "Digit9", 10, 16, 0x26),
            new Row(GHPhysicalKey.Digit0, 0x0B, "Digit0", 11, 7, 0x27),

            new Row(GHPhysicalKey.Backquote, 0x29, "Backquote", 41, 68, 0x35),
            new Row(GHPhysicalKey.Minus, 0x0C, "Minus", 12, 69, 0x2D),
            new Row(GHPhysicalKey.Equal, 0x0D, "Equal", 13, 70, 0x2E),
            new Row(GHPhysicalKey.BracketLeft, 0x1A, "BracketLeft", 26, 71, 0x2F),
            new Row(GHPhysicalKey.BracketRight, 0x1B, "BracketRight", 27, 72, 0x30),
            new Row(GHPhysicalKey.Backslash, 0x2B, "Backslash", 43, 73, 0x31),
            new Row(GHPhysicalKey.Semicolon, 0x27, "Semicolon", 39, 74, 0x33),
            new Row(GHPhysicalKey.Quote, 0x28, "Quote", 40, 75, 0x34),
            new Row(GHPhysicalKey.Comma, 0x33, "Comma", 51, 55, 0x36),
            new Row(GHPhysicalKey.Period, 0x34, "Period", 52, 56, 0x37),
            new Row(GHPhysicalKey.Slash, 0x35, "Slash", 53, 76, 0x38),
            new Row(GHPhysicalKey.IntlBackslash, 0x56, "IntlBackslash", 86, -1, 0x64),
            new Row(GHPhysicalKey.IntlRo, 0x73, "IntlRo", 89, 217, 0x87),
            new Row(GHPhysicalKey.IntlYen, 0x7D, "IntlYen", 124, 216, 0x89),

            new Row(GHPhysicalKey.Space, 0x39, "Space", 57, 62, 0x2C),
            new Row(GHPhysicalKey.Tab, 0x0F, "Tab", 15, 61, 0x2B),
            new Row(GHPhysicalKey.Enter, 0x1C, "Enter", 28, 66, 0x28),
            new Row(GHPhysicalKey.Backspace, 0x0E, "Backspace", 14, 67, 0x2A),
            new Row(GHPhysicalKey.Escape, 0x01, "Escape", 1, 111, 0x29),
            new Row(GHPhysicalKey.CapsLock, 0x3A, "CapsLock", 58, 115, 0x39),
            new Row(GHPhysicalKey.ShiftLeft, 0x2A, "ShiftLeft", 42, 59, 0xE1),
            new Row(GHPhysicalKey.ShiftRight, 0x36, "ShiftRight", 54, 60, 0xE5),
            new Row(GHPhysicalKey.ControlLeft, 0x1D, "ControlLeft", 29, 113, 0xE0),
            new Row(GHPhysicalKey.ControlRight, 0xE01D, "ControlRight", 97, 114, 0xE4),
            new Row(GHPhysicalKey.AltLeft, 0x38, "AltLeft", 56, 57, 0xE2),
            new Row(GHPhysicalKey.AltRight, 0xE038, "AltRight", 100, 58, 0xE6),
            new Row(GHPhysicalKey.MetaLeft, 0xE05B, "MetaLeft", 125, 117, 0xE3),
            new Row(GHPhysicalKey.MetaRight, 0xE05C, "MetaRight", 126, 118, 0xE7),
            new Row(GHPhysicalKey.ContextMenu, 0xE05D, "ContextMenu", 127, 82, 0x65),

            new Row(GHPhysicalKey.F1, 0x3B, "F1", 59, 131, 0x3A),
            new Row(GHPhysicalKey.F2, 0x3C, "F2", 60, 132, 0x3B),
            new Row(GHPhysicalKey.F3, 0x3D, "F3", 61, 133, 0x3C),
            new Row(GHPhysicalKey.F4, 0x3E, "F4", 62, 134, 0x3D),
            new Row(GHPhysicalKey.F5, 0x3F, "F5", 63, 135, 0x3E),
            new Row(GHPhysicalKey.F6, 0x40, "F6", 64, 136, 0x3F),
            new Row(GHPhysicalKey.F7, 0x41, "F7", 65, 137, 0x40),
            new Row(GHPhysicalKey.F8, 0x42, "F8", 66, 138, 0x41),
            new Row(GHPhysicalKey.F9, 0x43, "F9", 67, 139, 0x42),
            new Row(GHPhysicalKey.F10, 0x44, "F10", 68, 140, 0x43),
            new Row(GHPhysicalKey.F11, 0x57, "F11", 87, 141, 0x44),
            new Row(GHPhysicalKey.F12, 0x58, "F12", 88, 142, 0x45),

            new Row(GHPhysicalKey.PrintScreen, 0xE037, "PrintScreen", 99, 120, 0x46),
            new Row(GHPhysicalKey.ScrollLock, 0x46, "ScrollLock", 70, 116, 0x47),
            new Row(GHPhysicalKey.Pause, 0x45, "Pause", 119, 121, 0x48),
            new Row(GHPhysicalKey.Insert, 0xE052, "Insert", 110, 124, 0x49),
            new Row(GHPhysicalKey.Delete, 0xE053, "Delete", 111, 112, 0x4C),
            new Row(GHPhysicalKey.Home, 0xE047, "Home", 102, 122, 0x4A),
            new Row(GHPhysicalKey.End, 0xE04F, "End", 107, 123, 0x4D),
            new Row(GHPhysicalKey.PageUp, 0xE049, "PageUp", 104, 92, 0x4B),
            new Row(GHPhysicalKey.PageDown, 0xE051, "PageDown", 109, 93, 0x4E),
            new Row(GHPhysicalKey.ArrowUp, 0xE048, "ArrowUp", 103, 19, 0x52),
            new Row(GHPhysicalKey.ArrowDown, 0xE050, "ArrowDown", 108, 20, 0x51),
            new Row(GHPhysicalKey.ArrowLeft, 0xE04B, "ArrowLeft", 105, 21, 0x50),
            new Row(GHPhysicalKey.ArrowRight, 0xE04D, "ArrowRight", 106, 22, 0x4F),

            new Row(GHPhysicalKey.NumLock, 0xE045, "NumLock", 69, 143, 0x53),
            new Row(GHPhysicalKey.Numpad0, 0x52, "NumPad0", 82, 144, 0x62),
            new Row(GHPhysicalKey.Numpad1, 0x4F, "NumPad1", 79, 145, 0x59),
            new Row(GHPhysicalKey.Numpad2, 0x50, "NumPad2", 80, 146, 0x5A),
            new Row(GHPhysicalKey.Numpad3, 0x51, "NumPad3", 81, 147, 0x5B),
            new Row(GHPhysicalKey.Numpad4, 0x4B, "NumPad4", 75, 148, 0x5C),
            new Row(GHPhysicalKey.Numpad5, 0x4C, "NumPad5", 76, 149, 0x5D),
            new Row(GHPhysicalKey.Numpad6, 0x4D, "NumPad6", 77, 150, 0x5E),
            new Row(GHPhysicalKey.Numpad7, 0x47, "NumPad7", 71, 151, 0x5F),
            new Row(GHPhysicalKey.Numpad8, 0x48, "NumPad8", 72, 152, 0x60),
            new Row(GHPhysicalKey.Numpad9, 0x49, "NumPad9", 73, 153, 0x61),
            new Row(GHPhysicalKey.NumpadDecimal, 0x53, "NumPadDecimal", 83, 158, 0x63),
            new Row(GHPhysicalKey.NumpadDivide, 0xE035, "NumPadDivide", 98, 154, 0x54),
            new Row(GHPhysicalKey.NumpadMultiply, 0x37, "NumPadMultiply", 55, 155, 0x55),
            new Row(GHPhysicalKey.NumpadSubtract, 0x4A, "NumPadSubtract", 74, 156, 0x56),
            new Row(GHPhysicalKey.NumpadAdd, 0x4E, "NumPadAdd", 78, 157, 0x57),
            new Row(GHPhysicalKey.NumpadEnter, 0xE01C, "NumPadEnter", 96, 160, 0x58),
            new Row(GHPhysicalKey.NumpadEqual, 0x59, "NumPadEqual", 117, 161, 0x67),
        };

        [Fact]
        public void EveryPlatformTableAgreesOnEveryKey()
        {
            foreach (Row r in Rows)
            {
                bool extended = (r.Windows & 0xFF00) == 0xE000;
                Assert.True(GHPhysicalKeys.FromWindowsScanCode(r.Windows & 0xFF, extended) == r.Key, "Windows scan code of " + r.Key);
                Assert.True(GHPhysicalKeys.FromWindowsScanCode(r.Windows, false) == r.Key, "Windows 0xE0xx scan code of " + r.Key);
                Assert.True(GHPhysicalKeys.ToWindowsScanCode(r.Key) == r.Windows, "ToWindowsScanCode of " + r.Key);
                Assert.True(GHPhysicalKeys.FromAvaloniaName(r.Avalonia) == r.Key, "Avalonia name of " + r.Key);
                Assert.True(GHPhysicalKeys.FromAvaloniaName(r.Key.ToString()) == r.Key, "W3C name of " + r.Key);
                Assert.True(GHPhysicalKeys.FromLinuxKeyCode(r.Linux) == r.Key, "Linux key code of " + r.Key);
                if (r.Android >= 0)
                    Assert.True(GHPhysicalKeys.FromAndroidKeyCode(r.Android) == r.Key, "Android key code of " + r.Key);
                Assert.True(GHPhysicalKeys.FromHidUsage(r.Hid) == r.Key, "HID usage of " + r.Key);
            }
        }

        [Fact]
        public void IsoKeyBesideLeftShiftIsIntlBackslash()
        {
            Assert.Equal(GHPhysicalKey.IntlBackslash, GHPhysicalKeys.FromLinuxKeyCode(86));
            Assert.Equal(GHPhysicalKey.IntlBackslash, GHPhysicalKeys.FromHidUsage(0x64));
            Assert.Equal(GHPhysicalKey.IntlBackslash, GHPhysicalKeys.FromWindowsScanCode(0x56, false));
            /* Android's generic layout gives it the backslash key code */
            Assert.Equal(GHPhysicalKey.Backslash, GHPhysicalKeys.FromAndroidKeyCode(73));
        }

        [Fact]
        public void KeypadKeysDifferFromNavigationKeysByTheExtendedFlag()
        {
            Assert.Equal(GHPhysicalKey.Numpad7, GHPhysicalKeys.FromWindowsScanCode(0x47, false));
            Assert.Equal(GHPhysicalKey.Home, GHPhysicalKeys.FromWindowsScanCode(0x47, true));
            Assert.Equal(GHPhysicalKey.Enter, GHPhysicalKeys.FromWindowsScanCode(0x1C, false));
            Assert.Equal(GHPhysicalKey.NumpadEnter, GHPhysicalKeys.FromWindowsScanCode(0x1C, true));
            /* the extended flag of right Shift carries no meaning */
            Assert.Equal(GHPhysicalKey.ShiftRight, GHPhysicalKeys.FromWindowsScanCode(0x36, true));
        }

        [Fact]
        public void AvaloniaNamesAreCaseInsensitiveAndAcceptBothKeypadSpellings()
        {
            Assert.Equal(GHPhysicalKey.Numpad5, GHPhysicalKeys.FromAvaloniaName("Numpad5"));
            Assert.Equal(GHPhysicalKey.Numpad5, GHPhysicalKeys.FromAvaloniaName("NumPad5"));
            Assert.Equal(GHPhysicalKey.NumpadAdd, GHPhysicalKeys.FromAvaloniaName("numpadadd"));
            Assert.Equal(GHPhysicalKey.KeyQ, GHPhysicalKeys.FromAvaloniaName("q"));
            Assert.Equal(GHPhysicalKey.KeyQ, GHPhysicalKeys.FromAvaloniaName("KeyQ"));
            Assert.Equal(GHPhysicalKey.F24, GHPhysicalKeys.FromAvaloniaName("F24"));
            Assert.Equal(GHPhysicalKey.None, GHPhysicalKeys.FromAvaloniaName(""));
            Assert.Equal(GHPhysicalKey.None, GHPhysicalKeys.FromAvaloniaName(null));
            Assert.Equal(GHPhysicalKey.None, GHPhysicalKeys.FromAvaloniaName("5"));
            Assert.Equal(GHPhysicalKey.None, GHPhysicalKeys.FromAvaloniaName("KeyA, KeyB"));
            Assert.Equal(GHPhysicalKey.None, GHPhysicalKeys.FromAvaloniaName("MediaPlayPause"));
        }

        [Fact]
        public void FunctionKeysAboveF12()
        {
            Assert.Equal(GHPhysicalKey.F13, GHPhysicalKeys.FromWindowsScanCode(0x64, false));
            Assert.Equal(GHPhysicalKey.F24, GHPhysicalKeys.FromWindowsScanCode(0x76, false));
            Assert.Equal(GHPhysicalKey.F13, GHPhysicalKeys.FromLinuxKeyCode(183));
            Assert.Equal(GHPhysicalKey.F24, GHPhysicalKeys.FromLinuxKeyCode(194));
            Assert.Equal(GHPhysicalKey.F13, GHPhysicalKeys.FromHidUsage(0x68));
            Assert.Equal(GHPhysicalKey.F24, GHPhysicalKeys.FromHidUsage(0x73));
        }

        [Fact]
        public void UsLetterAndUsCharacter()
        {
            Assert.Equal('a', GHPhysicalKeys.UsLetter(GHPhysicalKey.KeyA));
            Assert.Equal('z', GHPhysicalKeys.UsLetter(GHPhysicalKey.KeyZ));
            Assert.Equal('\0', GHPhysicalKeys.UsLetter(GHPhysicalKey.Digit1));
            Assert.Equal('Q', GHPhysicalKeys.UsCharacter(GHPhysicalKey.KeyQ, true));
            Assert.Equal('1', GHPhysicalKeys.UsCharacter(GHPhysicalKey.Digit1, false));
            Assert.Equal('!', GHPhysicalKeys.UsCharacter(GHPhysicalKey.Digit1, true));
            Assert.Equal('@', GHPhysicalKeys.UsCharacter(GHPhysicalKey.Digit2, true));
            Assert.Equal(':', GHPhysicalKeys.UsCharacter(GHPhysicalKey.Semicolon, true));
            Assert.Equal('\0', GHPhysicalKeys.UsCharacter(GHPhysicalKey.F1, false));
            Assert.Equal('\0', GHPhysicalKeys.UsCharacter(GHPhysicalKey.Numpad1, false));
        }

        [Fact]
        public void ModifierAndKeypadClassification()
        {
            Assert.True(GHPhysicalKeys.IsModifier(GHPhysicalKey.ShiftLeft));
            Assert.True(GHPhysicalKeys.IsModifier(GHPhysicalKey.AltRight));
            Assert.False(GHPhysicalKeys.IsModifier(GHPhysicalKey.CapsLock));
            Assert.True(GHPhysicalKeys.IsKeypad(GHPhysicalKey.Numpad0));
            Assert.True(GHPhysicalKeys.IsKeypad(GHPhysicalKey.NumpadEnter));
            Assert.False(GHPhysicalKeys.IsKeypad(GHPhysicalKey.NumLock));
            Assert.False(GHPhysicalKeys.IsKeypad(GHPhysicalKey.Digit0));
        }

        [Fact]
        public void KeypadAsNavigationGivesTheKeysPrintedOnTheKeypad()
        {
            Assert.Equal(GHSpecialKey.Up, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad8));
            Assert.Equal(GHSpecialKey.Down, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad2));
            Assert.Equal(GHSpecialKey.Left, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad4));
            Assert.Equal(GHSpecialKey.Right, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad6));
            Assert.Equal(GHSpecialKey.Home, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad7));
            Assert.Equal(GHSpecialKey.End, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad1));
            Assert.Equal(GHSpecialKey.PageUp, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad9));
            Assert.Equal(GHSpecialKey.PageDown, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad3));
            Assert.Equal(GHSpecialKey.Insert, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad0));
            Assert.Equal(GHSpecialKey.NumberPad5, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Numpad5));
            Assert.Equal(GHSpecialKey.Delete, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.NumpadDecimal));

            Assert.Equal(GHSpecialKey.None, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.NumpadAdd));
            Assert.Equal(GHSpecialKey.None, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.NumpadEnter));
            Assert.Equal(GHSpecialKey.None, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.Digit8));
            Assert.Equal(GHSpecialKey.None, GHPhysicalKeys.KeypadAsNavigation(GHPhysicalKey.ArrowUp));
        }

        [Fact]
        public void EveryKeyWithAScanCodeRoundTrips()
        {
            foreach (GHPhysicalKey key in Enum.GetValues(typeof(GHPhysicalKey)))
            {
                bool extended;
                int scan = GHPhysicalKeys.ToWindowsScanCode(key, out extended);
                if (scan == 0)
                    continue;
                Assert.True(GHPhysicalKeys.FromWindowsScanCode(scan, extended) == key, "scan code round trip of " + key);
            }
        }
    }
}
