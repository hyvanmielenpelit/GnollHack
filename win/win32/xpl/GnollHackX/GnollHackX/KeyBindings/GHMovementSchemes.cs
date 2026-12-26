using System;
using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* A movement scheme as the engine's reset_commands() sets it up: the flags, Cmd.dirchars (W NW N NE E SE S SW
       > <) and the first eight of Cmd.alphadirchars, and which bytes rhack(), parse() and getpos() take as
       movement. Bytes are 0-255; lowc() applies to 'A'-'Z' only, as on the engine's signed chars. Immutable. */
    public sealed class GHMovementScheme
    {
        private const string ViDirchars = "hykulnjb><";
        private const string ViSwapYzDirchars = "hzkulnjb><";
        private const string NumPadDirchars = "47896321><";
        private const string PhoneDirchars = "41236987><";
        private const string GnhDirchars = "4y8u6j2h><";

        private readonly int[] _dirchars;
        private readonly int[] _alphadirchars;

        public bool NumPad { get; }
        public int NumPadMode { get; }
        public bool GnhLayout { get; }
        public bool PcHackCompat { get; }
        public bool PhoneLayout { get; }
        public bool SwapYz { get; }

        private GHMovementScheme(bool numPad, int numPadMode, bool gnhLayout, bool pcHackCompat, bool phoneLayout, bool swapYz,
            int[] dirchars, int[] alphadirchars)
        {
            NumPad = numPad;
            NumPadMode = numPadMode;
            GnhLayout = gnhLayout;
            PcHackCompat = pcHackCompat;
            PhoneLayout = phoneLayout;
            SwapYz = swapYz;
            _dirchars = dirchars;
            _alphadirchars = alphadirchars;
        }

        /* A copy of Cmd.dirchars, ten bytes */
        public int[] Dirchars
        {
            get { return (int[])_dirchars.Clone(); }
        }

        /* A copy of the first eight of Cmd.alphadirchars */
        public int[] Alphadirchars
        {
            get { return (int[])_alphadirchars.Clone(); }
        }

        public int GetDirchar(int index)
        {
            return index >= 0 && index < _dirchars.Length ? _dirchars[index] : 0;
        }

        public int GetAlphadirchar(int index)
        {
            return index >= 0 && index < _alphadirchars.Length ? _alphadirchars[index] : 0;
        }

        /* dirchars[9], the up key '<' */
        public int UpKey
        {
            get { return _dirchars[9]; }
        }

        /* dirchars[8], the down key '>' */
        public int DownKey
        {
            get { return _dirchars[8]; }
        }

        /* The scheme reset_commands() sets up from a fresh start for iflags.num_pad and iflags.num_pad_mode */
        public static GHMovementScheme FromOptions(bool numPad, int numPadMode)
        {
            bool swapYz = (numPadMode & 1) != 0 ? !numPad : false;
            bool gnhLayout = (numPadMode & 4) != 0 ? !numPad : false;
            bool pcHack = (numPadMode & 1) != 0 ? numPad : false;
            bool phone = (numPadMode & 2) != 0 ? numPad : false;

            string dirchars = !numPad
                ? (gnhLayout ? GnhDirchars : (!swapYz ? ViDirchars : ViSwapYzDirchars))
                : (!phone ? NumPadDirchars : PhoneDirchars);
            string alphadirchars = !numPad ? dirchars : ViDirchars;

            return new GHMovementScheme(numPad, numPadMode, gnhLayout, pcHack, phone, swapYz,
                ToBytes(dirchars, 10), ToBytes(alphadirchars, 8));
        }

        /* The scheme of an options-file number_pad value, -2 to 4, as parseoptions() maps it; null for other
           values */
        public static GHMovementScheme FromNumberPadOption(int value)
        {
            switch (value)
            {
            case -2: return FromOptions(false, 4);
            case -1: return FromOptions(false, 1);
            case 0: return FromOptions(false, 0);
            case 1: return FromOptions(true, 0);
            case 2: return FromOptions(true, 1);
            case 3: return FromOptions(true, 2);
            case 4: return FromOptions(true, 3);
            default:
                return null;
            }
        }

        /* The scheme of the engine's key input state: byte 1 the scheme bits (1 num_pad, 2 gnh_layout,
           4 pcHack_compat, 8 phone_layout, 16 swap_yz), bytes 2-11 dirchars, 12-19 alphadirchars; null when
           the state is missing or short */
        public static GHMovementScheme FromInputState(byte[] state24)
        {
            if (state24 == null || state24.Length < 20)
                return null;

            int flags = state24[1];
            bool numPad = (flags & 1) != 0;
            bool gnhLayout = (flags & 2) != 0;
            bool pcHack = (flags & 4) != 0;
            bool phone = (flags & 8) != 0;
            bool swapYz = (flags & 16) != 0;
            int mode = numPad
                ? ((pcHack ? 1 : 0) | (phone ? 2 : 0))
                : ((swapYz ? 1 : 0) | (gnhLayout ? 4 : 0));

            if (state24[2] == 0)
                return FromOptions(numPad, mode); /* the engine has not set dirchars up yet */

            int[] dirchars = new int[10];
            int[] alphadirchars = new int[8];
            int i;
            for (i = 0; i < 10; i++)
                dirchars[i] = state24[2 + i];
            for (i = 0; i < 8; i++)
                alphadirchars[i] = state24[12 + i];
            return new GHMovementScheme(numPad, mode, gnhLayout, pcHack, phone, swapYz, dirchars, alphadirchars);
        }

        /* Whether a count starts with the count key. With vi-keys parse() reads digits as a count at once and takes the
           count key for a command it does not know. */
        public bool UsesCountKey
        {
            get { return NumPad || GnhLayout; }
        }

        /* The codes that give the next command a count: the count key when the scheme uses it, then the decimal digits as
           -10 - digit. Without a scheme the count key is included. */
        public static int[] CountCodes(int count, GHMovementScheme scheme)
        {
            List<int> codes = new List<int>();
            if (scheme == null || scheme.UsesCountKey)
                codes.Add(-100 - GHKeyBindingCatalog.NhkfCount2);
            foreach (char c in count.ToString(CultureInfo.InvariantCulture))
                codes.Add(-10 - (c - '0'));
            return codes.ToArray();
        }

        /* The index of b in dirchars[0..7], as movecmd() finds it; -1 when it is not a direction ('<' and '>' are
           not) */
        public int DirectionIndex(int b)
        {
            if (b <= 0 || b > 255)
                return -1;
            int i;
            for (i = 0; i < 8; i++)
            {
                if (_dirchars[i] == b)
                    return i;
            }
            return -1;
        }

        /* Whether rhack() takes the byte as movement before the command table: a direction, the scheme's far
           key (lowc(), or unmeta() with num_pad, or both in the GnollHack layout), its run key (unctrl()), and
           with pcHack_compat '5', M('5') and M('0'), which parse() turns into prefixes */
        public bool IsOwnedInPlay(int b)
        {
            if (b <= 0 || b > 255)
                return false;

            if (DirectionIndex(b) >= 0)
                return true;

            if (GnhLayout)
            {
                int um = GHKeyCode.Unmeta(b);
                if ((!IsDigit(b) && DirectionIndex(GHKeyCode.Lowc(b)) >= 0) || (IsDigit(um) && DirectionIndex(um) >= 0))
                    return true;
            }
            else if (DirectionIndex(NumPad ? GHKeyCode.Unmeta(b) : GHKeyCode.Lowc(b)) >= 0)
            {
                return true;
            }

            int uc = GHKeyCode.Unctrl(b);
            if (GnhLayout ? (IsDigit(uc) && DirectionIndex(uc) >= 0) : DirectionIndex(uc) >= 0)
                return true;

            if (PcHackCompat && (b == '5' || b == GHKeyCode.Meta('5') || b == GHKeyCode.Meta('0')))
                return true;

            return false;
        }

        /* Whether parse() reads the byte as a count digit before the command: digits when neither num_pad nor the
           GnollHack layout is on */
        public bool IsCountDigit(int b)
        {
            return !NumPad && !GnhLayout && IsDigit(b);
        }

        /* Whether getpos() takes the byte as cursor movement: a direction, lowc() of it in alphadirchars, or with
           num_pad a Meta digit direction */
        public bool IsOwnedInLocation(int b)
        {
            if (b <= 0 || b > 255)
                return false;
            if (DirectionIndex(b) >= 0)
                return true;
            int low = GHKeyCode.Lowc(b);
            int i;
            for (i = 0; i < 8; i++)
            {
                if (_alphadirchars[i] == low)
                    return true;
            }
            if (NumPad && DirectionIndex(b & 0x7F) >= 0)
                return true;
            return false;
        }

        /* Whether a command can run from the byte while playing: not owned by the scheme, not a count digit, not
           the byte of a play special key, and not 13 or 255, for which rhack() runs nothing */
        public bool IsUsableInPlay(int b, ICollection<int> playSpecialKeyBytes)
        {
            if (b <= 0 || b >= 255 || b == 13)
                return false;
            if (IsOwnedInPlay(b) || IsCountDigit(b))
                return false;
            if (playSpecialKeyBytes != null && playSpecialKeyBytes.Contains(b))
                return false;
            return true;
        }

        /* The key that moves far while playing: M(dirchars[i]) with num_pad; in the GnollHack layout M() of a digit
           and the upper case of a letter; otherwise the upper case. 0 for up and down. */
        public int FarKey(GHMoveDir d)
        {
            int i = (int)d;
            if (i < 0 || i > 7)
                return 0;
            int c = _dirchars[i];
            if (NumPad)
                return GHKeyCode.Meta(c);
            if (GnhLayout && IsDigit(c))
                return GHKeyCode.Meta(c);
            return ToUpper(c);
        }

        /* The key that moves the cursor eight squares in a location prompt: the upper case of alphadirchars[i]
           when it is a letter; 0 when there is none (a digit of the GnollHack layout, up and down) */
        public int LocationFarKey(GHMoveDir d)
        {
            int i = (int)d;
            if (i < 0 || i > 7)
                return 0;
            int a = _alphadirchars[i];
            if (a >= 'a' && a <= 'z')
                return a & ~0x20;
            if (a >= 'A' && a <= 'Z')
                return a;
            return 0;
        }

        /* The arrow keys' code for a direction, which convert_gnhch() maps to the scheme's direction key: W -4,
           NW -7, N -8, NE -9, E -6, SE -3, S -2, SW -1; 0 for up and down, which use dirchars[9] ('<') and [8] ('>') */
        public static int StepCode(GHMoveDir d)
        {
            switch (d)
            {
            case GHMoveDir.W: return -4;
            case GHMoveDir.NW: return -7;
            case GHMoveDir.N: return -8;
            case GHMoveDir.NE: return -9;
            case GHMoveDir.E: return -6;
            case GHMoveDir.SE: return -3;
            case GHMoveDir.S: return -2;
            case GHMoveDir.SW: return -1;
            default:
                return 0;
            }
        }

        /* The direction of a step code -1..-9 except -5; false for other codes */
        public static bool TryGetDirectionOfStepCode(int code, out GHMoveDir d)
        {
            switch (code)
            {
            case -4: d = GHMoveDir.W; return true;
            case -7: d = GHMoveDir.NW; return true;
            case -8: d = GHMoveDir.N; return true;
            case -9: d = GHMoveDir.NE; return true;
            case -6: d = GHMoveDir.E; return true;
            case -3: d = GHMoveDir.SE; return true;
            case -2: d = GHMoveDir.S; return true;
            case -1: d = GHMoveDir.SW; return true;
            default:
                d = GHMoveDir.W;
                return false;
            }
        }

        private static bool IsDigit(int c)
        {
            return c >= '0' && c <= '9';
        }

        private static int ToUpper(int c)
        {
            return c >= 'a' && c <= 'z' ? (c & ~0x20) : c;
        }

        private static int[] ToBytes(string s, int count)
        {
            int[] result = new int[count];
            int i;
            for (i = 0; i < count && i < s.Length; i++)
                result[i] = s[i];
            return result;
        }
    }

    /* The GUI's two movement schemes and the usable-byte rule */
    public static class GHMovementSchemes
    {
        /* Default Vi-Keys on: number_pad off, mode 0 */
        public static readonly GHMovementScheme ViKeys = GHMovementScheme.FromOptions(false, 0);

        /* Default Vi-Keys off: number_pad on, mode 1 (MSDOS compatible) */
        public static readonly GHMovementScheme NumberPad = GHMovementScheme.FromOptions(true, 1);

        /* Of the bytes a command is bound to, the one the engine runs as that command while playing: bytes the
           scheme owns, count digits and play special key bytes are skipped; the first printable one (33-126) is
           preferred, else the first. Space comes last, since the engine ignores it while rest_on_space is off. 0 when
           none is left. */
        public static int ChooseUsableByte(IList<int> boundBytes, GHMovementScheme scheme, ICollection<int> playSpecialKeyBytes)
        {
            if (boundBytes == null || scheme == null)
                return 0;

            int first = 0;
            bool space = false;
            int i;
            for (i = 0; i < boundBytes.Count; i++)
            {
                int b = boundBytes[i];
                if (!scheme.IsUsableInPlay(b, playSpecialKeyBytes))
                    continue;
                if (b == ' ')
                {
                    space = true;
                    continue;
                }
                if (b > 32 && b <= 126)
                    return b;
                if (first == 0)
                    first = b;
            }
            return first != 0 ? first : space ? ' ' : 0;
        }
    }
}
