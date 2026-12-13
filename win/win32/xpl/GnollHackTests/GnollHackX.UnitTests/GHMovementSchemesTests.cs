using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHMovementScheme against reset_commands(), rhack(), parse() and getpos(), and the usable-byte rule */
    public class GHMovementSchemesTests
    {
        private static int C(int c)
        {
            return (0x40 & c) != 0 ? (0x1f & c) : (0x80 | (0x1f & c));
        }

        private static int M(int c)
        {
            return 0x80 | c;
        }

        private static string DircharsOf(GHMovementScheme s)
        {
            char[] chars = new char[10];
            int i;
            for (i = 0; i < 10; i++)
                chars[i] = (char)s.GetDirchar(i);
            return new string(chars);
        }

        private static string AlphadircharsOf(GHMovementScheme s)
        {
            char[] chars = new char[8];
            int i;
            for (i = 0; i < 8; i++)
                chars[i] = (char)s.GetAlphadirchar(i);
            return new string(chars);
        }

        private static byte[] StateOf(GHMovementScheme s)
        {
            byte[] state = new byte[24];
            int flags = 0;
            if (s.NumPad)
                flags |= 1;
            if (s.GnhLayout)
                flags |= 2;
            if (s.PcHackCompat)
                flags |= 4;
            if (s.PhoneLayout)
                flags |= 8;
            if (s.SwapYz)
                flags |= 16;
            state[1] = (byte)flags;
            int i;
            for (i = 0; i < 10; i++)
                state[2 + i] = (byte)s.GetDirchar(i);
            for (i = 0; i < 8; i++)
                state[12 + i] = (byte)s.GetAlphadirchar(i);
            return state;
        }

        [Theory]
        [InlineData(0, false, "hykulnjb><", "hykulnjb", false, false, false, false)]
        [InlineData(1, true, "47896321><", "hykulnjb", false, false, false, false)]
        [InlineData(2, true, "47896321><", "hykulnjb", false, true, false, false)]
        [InlineData(3, true, "41236987><", "hykulnjb", false, false, true, false)]
        [InlineData(4, true, "41236987><", "hykulnjb", false, true, true, false)]
        [InlineData(-1, false, "hzkulnjb><", "hzkulnjb", false, false, false, true)]
        [InlineData(-2, false, "4y8u6j2h><", "4y8u6j2h", true, false, false, false)]
        public void EveryNumberPadValue(int value, bool numPad, string dirchars, string alphadirchars,
            bool gnh, bool pcHack, bool phone, bool swapYz)
        {
            GHMovementScheme s = GHMovementScheme.FromNumberPadOption(value);
            Assert.NotNull(s);
            Assert.Equal(numPad, s.NumPad);
            Assert.Equal(dirchars, DircharsOf(s));
            Assert.Equal(alphadirchars, AlphadircharsOf(s));
            Assert.Equal(gnh, s.GnhLayout);
            Assert.Equal(pcHack, s.PcHackCompat);
            Assert.Equal(phone, s.PhoneLayout);
            Assert.Equal(swapYz, s.SwapYz);

            GHMovementScheme fromState = GHMovementScheme.FromInputState(StateOf(s));
            Assert.Equal(dirchars, DircharsOf(fromState));
            Assert.Equal(alphadirchars, AlphadircharsOf(fromState));
            Assert.Equal(s.NumPad, fromState.NumPad);
            Assert.Equal(s.NumPadMode, fromState.NumPadMode);
        }

        [Fact]
        public void OutOfRangeNumberPadValuesHaveNoScheme()
        {
            Assert.Null(GHMovementScheme.FromNumberPadOption(5));
            Assert.Null(GHMovementScheme.FromNumberPadOption(-3));
            Assert.Null(GHMovementScheme.FromInputState(null));
            Assert.Null(GHMovementScheme.FromInputState(new byte[10]));
        }

        [Fact]
        public void TheGuiSchemes()
        {
            Assert.Equal("hykulnjb><", DircharsOf(GHMovementSchemes.ViKeys));
            Assert.False(GHMovementSchemes.ViKeys.NumPad);
            Assert.Equal("47896321><", DircharsOf(GHMovementSchemes.NumberPad));
            Assert.True(GHMovementSchemes.NumberPad.NumPad);
            Assert.True(GHMovementSchemes.NumberPad.PcHackCompat);
        }

        [Fact]
        public void NumberPadOwnership()
        {
            GHMovementScheme s = GHMovementSchemes.NumberPad;
            Assert.True(s.IsOwnedInPlay('1'));
            Assert.True(s.IsOwnedInPlay(M('1')));     /* Alt+1 moves far */
            Assert.False(s.IsOwnedInPlay(M('h')));    /* Alt+H is handedness */
            Assert.True(s.IsOwnedInPlay('5'));
            Assert.True(s.IsOwnedInPlay(M('5')));
            Assert.True(s.IsOwnedInPlay(M('0')));
            Assert.True(s.IsOwnedInPlay(C('1')));     /* 0x91 runs */
            Assert.False(s.IsOwnedInPlay('h'));
            Assert.False(s.IsOwnedInPlay('Y'));
            Assert.False(s.IsOwnedInPlay('<'));
            Assert.False(s.IsOwnedInPlay('>'));
            Assert.False(s.IsOwnedInPlay(C('n')));
            Assert.False(s.IsCountDigit('1'));

            GHMovementScheme plainNumPad = GHMovementScheme.FromNumberPadOption(1);
            Assert.False(plainNumPad.IsOwnedInPlay('5'));
            Assert.False(plainNumPad.IsOwnedInPlay(M('0')));
        }

        [Fact]
        public void ViKeysOwnership()
        {
            GHMovementScheme s = GHMovementSchemes.ViKeys;
            Assert.True(s.IsOwnedInPlay('y'));
            Assert.True(s.IsOwnedInPlay('B'));
            Assert.True(s.IsOwnedInPlay(C('b')));
            Assert.True(s.IsOwnedInPlay(C('n')));
            Assert.False(s.IsOwnedInPlay('1'));
            Assert.False(s.IsOwnedInPlay(M('1')));
            Assert.False(s.IsOwnedInPlay(M('y')));
            Assert.False(s.IsOwnedInPlay('<'));
            Assert.False(s.IsOwnedInPlay('5'));
            Assert.True(s.IsCountDigit('0'));
            Assert.True(s.IsCountDigit('9'));
            Assert.False(s.IsCountDigit('a'));
        }

        [Fact]
        public void GnollHackLayoutOwnership()
        {
            GHMovementScheme s = GHMovementScheme.FromNumberPadOption(-2);
            Assert.True(s.IsOwnedInPlay('4'));
            Assert.True(s.IsOwnedInPlay('y'));
            Assert.True(s.IsOwnedInPlay('Y'));
            Assert.True(s.IsOwnedInPlay(M('8')));
            Assert.True(s.IsOwnedInPlay(C('4')));
            Assert.False(s.IsOwnedInPlay(C('y')));    /* the run test takes digits only */
            Assert.False(s.IsOwnedInPlay('1'));
            Assert.False(s.IsOwnedInPlay('K'));
            Assert.False(s.IsCountDigit('1'));
        }

        [Fact]
        public void LocationOwnership()
        {
            GHMovementScheme numPad = GHMovementSchemes.NumberPad;
            GHMovementScheme vi = GHMovementSchemes.ViKeys;
            Assert.True(numPad.IsOwnedInLocation('n'));
            Assert.True(numPad.IsOwnedInLocation('N'));
            Assert.True(vi.IsOwnedInLocation('n'));
            Assert.True(vi.IsOwnedInLocation('N'));
            Assert.True(numPad.IsOwnedInLocation('3'));
            Assert.True(numPad.IsOwnedInLocation(M('3')));
            Assert.False(vi.IsOwnedInLocation(M('3')));
            Assert.False(numPad.IsOwnedInLocation('<'));
            Assert.False(numPad.IsOwnedInLocation('m'));
        }

        [Fact]
        public void FarKeys()
        {
            GHMovementScheme numPad = GHMovementSchemes.NumberPad;
            GHMovementScheme vi = GHMovementSchemes.ViKeys;
            GHMovementScheme gnh = GHMovementScheme.FromNumberPadOption(-2);
            GHMovementScheme swap = GHMovementScheme.FromNumberPadOption(-1);

            Assert.Equal(M('8'), numPad.FarKey(GHMoveDir.N));
            Assert.Equal('K', vi.FarKey(GHMoveDir.N));
            Assert.Equal(M('8'), gnh.FarKey(GHMoveDir.N));
            Assert.Equal('Y', gnh.FarKey(GHMoveDir.NW));
            Assert.Equal('Z', swap.FarKey(GHMoveDir.NW));
            Assert.Equal(0, vi.FarKey(GHMoveDir.Up));

            Assert.Equal('K', numPad.LocationFarKey(GHMoveDir.N));
            Assert.Equal('K', vi.LocationFarKey(GHMoveDir.N));
            Assert.Equal(0, gnh.LocationFarKey(GHMoveDir.N));
            Assert.Equal('Y', gnh.LocationFarKey(GHMoveDir.NW));
            Assert.Equal(0, numPad.LocationFarKey(GHMoveDir.Down));

            /* every far key is owned by its scheme */
            GHMoveDir d;
            for (d = GHMoveDir.W; d <= GHMoveDir.SW; d++)
            {
                Assert.True(numPad.IsOwnedInPlay(numPad.FarKey(d)));
                Assert.True(vi.IsOwnedInPlay(vi.FarKey(d)));
                Assert.True(gnh.IsOwnedInPlay(gnh.FarKey(d)));
                Assert.True(swap.IsOwnedInPlay(swap.FarKey(d)));
            }
        }

        [Fact]
        public void StepCodes()
        {
            Assert.Equal(-4, GHMovementScheme.StepCode(GHMoveDir.W));
            Assert.Equal(-7, GHMovementScheme.StepCode(GHMoveDir.NW));
            Assert.Equal(-8, GHMovementScheme.StepCode(GHMoveDir.N));
            Assert.Equal(-9, GHMovementScheme.StepCode(GHMoveDir.NE));
            Assert.Equal(-6, GHMovementScheme.StepCode(GHMoveDir.E));
            Assert.Equal(-3, GHMovementScheme.StepCode(GHMoveDir.SE));
            Assert.Equal(-2, GHMovementScheme.StepCode(GHMoveDir.S));
            Assert.Equal(-1, GHMovementScheme.StepCode(GHMoveDir.SW));
            Assert.Equal(0, GHMovementScheme.StepCode(GHMoveDir.Up));
            Assert.Equal(0, GHMovementScheme.StepCode(GHMoveDir.Down));
        }

        [Fact]
        public void ChooseUsableByte()
        {
            HashSet<int> specials = new HashSet<int> { 'G', 'g', 'F', 'm', 'M', 'n', M('n'), 0xA7, '0', '5', '-' };
            GHMovementScheme numPad = GHMovementSchemes.NumberPad;
            GHMovementScheme vi = GHMovementSchemes.ViKeys;

            int[] handedness = { M('1'), M('h') };
            Assert.Equal(M('h'), GHMovementSchemes.ChooseUsableByte(handedness, numPad, specials));
            Assert.Equal(M('1'), GHMovementSchemes.ChooseUsableByte(handedness, vi, specials));

            int[] bars = { M('3'), M('b') };
            Assert.Equal(M('b'), GHMovementSchemes.ChooseUsableByte(bars, numPad, specials));

            int[] annotate = { C('n') };
            Assert.Equal(0, GHMovementSchemes.ChooseUsableByte(annotate, vi, specials));
            Assert.Equal(C('n'), GHMovementSchemes.ChooseUsableByte(annotate, numPad, specials));

            /* a printable byte is preferred */
            int[] twoBytes = { M('x'), 'x' };
            Assert.Equal('x', GHMovementSchemes.ChooseUsableByte(twoBytes, vi, specials));

            /* count digits and special key bytes are skipped */
            int[] digit = { '1', 'G' };
            Assert.Equal(0, GHMovementSchemes.ChooseUsableByte(digit, vi, specials));

            Assert.Equal(0, GHMovementSchemes.ChooseUsableByte(new int[0], vi, specials));
            Assert.Equal('x', GHMovementSchemes.ChooseUsableByte(new int[] { 'x' }, vi, null));
        }
    }
}
