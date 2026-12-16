using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHKeyIdentity: classic, extended and pass-through keys, Shift folding, AltGr, the positional letter
       of non-Latin layouts, and the classic byte round trip */
    public class GHKeyIdentityTests
    {
        private static int C(int c)
        {
            return (0x40 & c) != 0 ? (0x1f & c) : (0x80 | (0x1f & c));
        }

        private static int M(int c)
        {
            return 0x80 | c;
        }

        [Fact]
        public void FinnishADiaeresisIsAnExtendedCharacterWithNoPositionalLetter()
        {
            GHKeyIdentity id = GHKeyIdentity.From(GHPhysicalKey.Quote, "ä", false, false, false);
            Assert.Equal(0xE4, id.CodePoint);
            Assert.Equal(GHKeyModifiers.None, id.Modifiers);
            Assert.True(id.IsExtended);
            Assert.False(id.IsClassic);
            Assert.Equal(-1, id.ClassicByte);
            Assert.Equal(0, id.PositionalLetter);

            GHKeyIdentity shifted = GHKeyIdentity.From(GHPhysicalKey.Quote, "Ä", true, false, false);
            Assert.Equal(0xC4, shifted.CodePoint);
            Assert.Equal(GHKeyModifiers.None, shifted.Modifiers);
            Assert.NotEqual(id, shifted);
        }

        [Fact]
        public void RussianEfIsPositionallyA()
        {
            GHKeyIdentity plain = GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, false);
            Assert.Equal(0x444, plain.CodePoint);
            Assert.True(plain.IsExtended);
            Assert.Equal('a', plain.PositionalLetter);
            Assert.Equal('a', plain.PositionalClassicByte);

            GHKeyIdentity shifted = GHKeyIdentity.From(GHPhysicalKey.KeyA, "Ф", true, false, false);
            Assert.Equal(0x424, shifted.CodePoint);
            Assert.Equal(GHKeyModifiers.None, shifted.Modifiers);
            Assert.Equal('A', shifted.PositionalLetter);
            Assert.Equal('A', shifted.PositionalClassicByte);

            GHKeyIdentity ctrl = GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, true, false);
            Assert.Equal(GHKeyModifiers.Ctrl, ctrl.Modifiers);
            Assert.True(ctrl.IsExtended);
            Assert.Equal(C('a'), ctrl.PositionalClassicByte);

            /* a layout-aware platform reports Ctrl+A as the control character */
            GHKeyIdentity ctrlControl = GHKeyIdentity.From(GHPhysicalKey.KeyA, "\u0001", false, true, false);
            Assert.True(ctrlControl.IsClassic);
            Assert.Equal(C('a'), ctrlControl.ClassicByte);

            GHKeyIdentity alt = GHKeyIdentity.From(GHPhysicalKey.KeyA, "ф", false, false, true);
            Assert.Equal(GHKeyModifiers.Alt, alt.Modifiers);
            Assert.True(alt.IsExtended);
            Assert.Equal(M('a'), alt.PositionalClassicByte);

            GHKeyIdentity altShift = GHKeyIdentity.From(GHPhysicalKey.KeyA, "Ф", true, false, true);
            Assert.Equal(M('A'), altShift.PositionalClassicByte);

            /* without a physical key nothing is positional */
            GHKeyIdentity noKey = GHKeyIdentity.From(GHPhysicalKey.None, "ф", false, false, false);
            Assert.Equal(0, noKey.PositionalLetter);
            Assert.Equal(-1, noKey.PositionalClassicByte);
            Assert.Equal(plain, noKey);
        }

        [Fact]
        public void CtrlWithADigitIsExtended()
        {
            GHKeyIdentity fromText = GHKeyIdentity.From(GHPhysicalKey.Digit1, "1", false, true, false);
            GHKeyIdentity noText = GHKeyIdentity.From(GHPhysicalKey.Digit1, "", false, true, false);
            GHKeyIdentity nulText = GHKeyIdentity.From(GHPhysicalKey.Digit2, "\0", false, true, false);
            Assert.Equal('1', fromText.CodePoint);
            Assert.Equal(GHKeyModifiers.Ctrl, fromText.Modifiers);
            Assert.True(fromText.IsExtended);
            Assert.Equal(-1, fromText.ClassicByte);
            Assert.Equal(fromText, noText);
            Assert.Equal('2', nulText.CodePoint);
            Assert.True(nulText.IsExtended);
        }

        [Fact]
        public void CtrlShiftLetterIsExtendedAndCtrlLetterIsClassic()
        {
            GHKeyIdentity a = GHKeyIdentity.From(GHPhysicalKey.KeyA, "\u0001", true, true, false);
            GHKeyIdentity b = GHKeyIdentity.From(GHPhysicalKey.KeyA, "A", true, true, false);
            Assert.Equal('a', a.CodePoint);
            Assert.Equal(GHKeyModifiers.Ctrl | GHKeyModifiers.Shift, a.Modifiers);
            Assert.True(a.IsExtended);
            Assert.Equal(a, b);

            GHKeyIdentity ctrlW = GHKeyIdentity.From(GHPhysicalKey.KeyW, "\u0017", false, true, false);
            Assert.True(ctrlW.IsClassic);
            Assert.Equal(C('w'), ctrlW.ClassicByte);
            Assert.Equal(GHKeyIdentity.From(GHPhysicalKey.KeyW, "w", false, true, false), ctrlW);

            GHKeyIdentity ctrlBackslash = GHKeyIdentity.From(GHPhysicalKey.Backslash, "\u001C", false, true, false);
            Assert.Equal(C('\\'), ctrlBackslash.ClassicByte);
        }

        [Fact]
        public void FunctionKeysAndShift()
        {
            GHKeyIdentity f5 = GHKeyIdentity.From(GHPhysicalKey.F5, null, false, false, false);
            GHKeyIdentity shiftF5 = GHKeyIdentity.From(GHPhysicalKey.F5, null, true, false, false);
            Assert.Equal(GHNamedKey.F5, f5.NamedKey);
            Assert.True(f5.IsExtended);
            Assert.Equal(-1, f5.ClassicByte);
            Assert.Equal(GHKeyModifiers.Shift, shiftF5.Modifiers);
            Assert.NotEqual(f5, shiftF5);
            Assert.Equal(GHKeyIdentity.FromNamed(GHNamedKey.F5, GHKeyModifiers.Shift, GHPhysicalKey.None), shiftF5);
        }

        [Fact]
        public void KeypadDigitsAreNamedWhateverNumLockSays()
        {
            GHKeyIdentity numLockOn = GHKeyIdentity.From(GHPhysicalKey.Numpad7, "7", false, false, false);
            GHKeyIdentity numLockOff = GHKeyIdentity.From(GHPhysicalKey.Numpad7, null, false, false, false);
            Assert.Equal(GHNamedKey.Kp7, numLockOn.NamedKey);
            Assert.Equal(numLockOn, numLockOff);
            Assert.Equal(GHNamedKey.KpEnter, GHKeyIdentity.From(GHPhysicalKey.NumpadEnter, "\r", false, false, false).NamedKey);
        }

        [Fact]
        public void AltGrIsTheCharacterItTypes()
        {
            GHKeyIdentity altGr2 = GHKeyIdentity.From(GHPhysicalKey.Digit2, "@", false, true, true);
            Assert.Equal('@', altGr2.CodePoint);
            Assert.Equal(GHKeyModifiers.None, altGr2.Modifiers);
            Assert.True(altGr2.IsClassic);
            Assert.Equal('@', altGr2.ClassicByte);

            /* AltGr+E on a German layout */
            GHKeyIdentity euro = GHKeyIdentity.From(GHPhysicalKey.KeyE, "€", false, true, true);
            Assert.Equal(0x20AC, euro.CodePoint);
            Assert.Equal(GHKeyModifiers.None, euro.Modifiers);

            /* Ctrl+Alt with no text stays Ctrl+Alt */
            GHKeyIdentity ctrlAlt1 = GHKeyIdentity.From(GHPhysicalKey.Digit1, "", false, true, true);
            Assert.Equal(GHKeyModifiers.Ctrl | GHKeyModifiers.Alt, ctrlAlt1.Modifiers);
            Assert.True(ctrlAlt1.IsExtended);

            /* without a physical key a symbol with Ctrl+Alt is AltGr */
            GHKeyIdentity noKey = GHKeyIdentity.From(GHPhysicalKey.None, "@", false, true, true);
            Assert.Equal('@', noKey.ClassicByte);
        }

        [Fact]
        public void AltWithPrintableAsciiIsMeta()
        {
            Assert.Equal(M('w'), GHKeyIdentity.From(GHPhysicalKey.KeyW, "w", false, false, true).ClassicByte);
            Assert.Equal(M('W'), GHKeyIdentity.From(GHPhysicalKey.KeyW, "W", true, false, true).ClassicByte);
            GHKeyIdentity altShift1 = GHKeyIdentity.From(GHPhysicalKey.Digit1, "!", true, false, true);
            Assert.Equal(M('!'), altShift1.ClassicByte);
            Assert.Equal(GHKeyModifiers.Alt, altShift1.Modifiers);
            Assert.True(altShift1.IsClassic);
            Assert.Equal(M('1'), GHKeyIdentity.From(GHPhysicalKey.Digit1, "1", false, false, true).ClassicByte);
        }

        [Fact]
        public void PlainCharactersFoldShift()
        {
            GHKeyIdentity w = GHKeyIdentity.From(GHPhysicalKey.KeyW, "W", true, false, false);
            Assert.Equal('W', w.ClassicByte);
            Assert.Equal(GHKeyModifiers.None, w.Modifiers);
            Assert.True(w.ShiftHeld);
            Assert.Equal(GHKeyIdentity.FromClassicByte('W'), w);
            Assert.Equal('?', GHKeyIdentity.From(GHPhysicalKey.Slash, "?", true, false, false).ClassicByte);
        }

        [Fact]
        public void PassThroughKeys()
        {
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.Escape, "\u001B", false, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.Enter, "\r", false, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.Tab, "\t", false, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.Backspace, "\b", false, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.Space, " ", false, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.ShiftLeft, null, true, false, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.BracketLeft, "\u001B", false, true, false).IsPassThrough);
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.None, "\r", false, false, false).IsPassThrough);

            GHKeyIdentity esc = GHKeyIdentity.From(GHPhysicalKey.Escape, null, false, false, false);
            Assert.False(esc.IsClassic);
            Assert.False(esc.IsExtended);
            Assert.False(esc.IsEmpty);
            Assert.Equal(27, esc.ClassicByte);
        }

        [Fact]
        public void EqualityIgnoresThePhysicalKeyAndShiftHeld()
        {
            GHKeyIdentity a = GHKeyIdentity.From(GHPhysicalKey.KeyW, "w", false, false, false);
            GHKeyIdentity b = GHKeyIdentity.FromCharacter('w', false, false, false, GHPhysicalKey.None);
            Assert.Equal(a, b);
            Assert.True(a == b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.Equal(GHPhysicalKey.KeyW, a.PhysicalKey);
        }

        [Fact]
        public void ClassicByteRoundTrip()
        {
            int b;
            for (b = 1; b <= 255; b++)
            {
                GHKeyIdentity id = GHKeyIdentity.FromClassicByte(b);
                bool producible = b != 13 && (b < 0x80 || ((b & 0x7F) >= 0x21 && (b & 0x7F) <= 0x7E)); /* 13 is Enter's */
                if (!producible)
                {
                    Assert.True(id.IsEmpty, "no key for byte " + b);
                    continue;
                }
                Assert.True(id.ClassicByte == b, "classic byte round trip of " + b);
            }
            Assert.True(GHKeyIdentity.FromClassicByte(0).IsEmpty);
            Assert.True(GHKeyIdentity.FromClassicByte(256).IsEmpty);
        }

        [Fact]
        public void CtrlAltWithNoTextKeepsCtrlAndAlt()
        {
            GHKeyIdentity id = GHKeyIdentity.From(GHPhysicalKey.KeyD, "", false, true, true);
            Assert.Equal(GHKeyModifiers.Ctrl | GHKeyModifiers.Alt, id.Modifiers);
            Assert.Equal((int)'d', id.CodePoint);
            Assert.False(GHKeyIdentity.IsAltGr(id, true, true));
        }

        [Fact]
        public void IsAltGrOnlyForACharacterTypedWithCtrlAndAlt()
        {
            /* AltGr+4 on a Finnish layout types $ */
            GHKeyIdentity dollar = GHKeyIdentity.From(GHPhysicalKey.Digit4, "$", false, true, true);
            Assert.True(GHKeyIdentity.IsAltGr(dollar, true, true));
            Assert.False(GHKeyIdentity.IsAltGr(dollar, true, false));
            Assert.False(GHKeyIdentity.IsAltGr(dollar, false, true));

            GHKeyIdentity empty = GHKeyIdentity.From(GHPhysicalKey.KeyD, "", false, true, true);
            Assert.False(GHKeyIdentity.IsAltGr(empty, true, true));

            GHKeyIdentity control = GHKeyIdentity.From(GHPhysicalKey.KeyD, "\x04", false, true, true);
            Assert.Equal(GHKeyModifiers.Ctrl | GHKeyModifiers.Alt, control.Modifiers);
            Assert.False(GHKeyIdentity.IsAltGr(control, true, true));

            GHKeyIdentity named = GHKeyIdentity.From(GHPhysicalKey.F5, null, false, true, true);
            Assert.False(GHKeyIdentity.IsAltGr(named, true, true));
        }

        [Fact]
        public void LockAndLanguageKeysTypeNothing()
        {
            Assert.True(GHKeyIdentity.From(GHPhysicalKey.CapsLock, null, false, false, false).IsPassThrough);
            GHKeyIdentity lang = GHKeyIdentity.From(GHPhysicalKey.Lang1, null, false, false, false);
            Assert.True(lang.IsEmpty);
            Assert.False(lang.IsExtended);
        }
    }
}
