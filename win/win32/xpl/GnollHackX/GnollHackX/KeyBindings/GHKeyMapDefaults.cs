using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* What a key does when keymap.gnh does not map it: the codes the game page has always sent for it, in every
       context, or an interface action. DisplayTarget is what the Key Bindings screen shows for it. */
    public sealed class GHKeyMapDefault
    {
        private readonly int[] _codes;

        public GHGuiAction Gui { get; }
        public GHKeyTarget DisplayTarget { get; }

        /* The code a keypad digit sends in the context None (its digit character); 0 when the default sends its
           codes there too */
        public int NoneContextCode { get; }

        public GHKeyMapDefault(int[] codes, GHGuiAction gui, GHKeyTarget displayTarget, int noneContextCode)
        {
            _codes = codes != null ? (int[])codes.Clone() : new int[0];
            Gui = gui;
            DisplayTarget = displayTarget;
            NoneContextCode = noneContextCode;
        }

        /* A copy of the codes; empty for an interface action */
        public int[] Codes
        {
            get { return (int[])_codes.Clone(); }
        }

        public int CodeCount
        {
            get { return _codes.Length; }
        }

        /* NoneContextCode in the context None, 0 in any other */
        public int NoneContextCodeIn(GHKeyContextKind context)
        {
            return context == GHKeyContextKind.None ? NoneContextCode : 0;
        }

        /* Writes the codes the default sends in a context into dest and returns how many: NoneContextCode in the
           context None when it is set, else Codes; 0 for an interface action */
        public int CopyCodes(GHKeyContextKind context, int[] dest)
        {
            if (dest == null)
                return 0;
            if (context == GHKeyContextKind.None && NoneContextCode != 0)
            {
                if (dest.Length < 1)
                    return 0;
                dest[0] = NoneContextCode;
                return 1;
            }
            if (dest.Length < _codes.Length)
                return 0;
            int i;
            for (i = 0; i < _codes.Length; i++)
                dest[i] = _codes[i];
            return _codes.Length;
        }
    }

    /* The game page's built-in key behavior as data. Arrows send the arrow codes -1..-9 (Ctrl and Alt turn them
       diagonal), Shift with an arrow or a keypad direction digit runs, sending the run prefix before it while playing,
       keypad digits are direction keys (5 and 0 send their characters), other keypad keys their characters, F10 opens the
       game menu, and Ctrl or Alt with keypad 0 or main-row 0,
       keypad '.', '+' and '-' reset the zoom, toggle the minimap and zoom (Alt by the fine step), and
       Ctrl+Shift+letter sends the Ctrl+letter byte. Home, End,
       Page Up and Page Down have none. */
    public static class GHKeyMapDefaults
    {
        /* nh_keyfunc.NHKF_RUN */
        public const int NhkfRun = 4;

        /* -100 - NHKF_RUN, which convert_gnhch() maps to the run prefix key */
        public const int RunPrefixCode = -100 - NhkfRun;

        private static readonly Dictionary<GHKeyIdentity, GHKeyMapDefault> _defaults = BuildDefaults();

        public static bool TryGetDefault(GHKeyIdentity id, out GHKeyMapDefault d)
        {
            if (id.IsEmpty || id.IsPassThrough)
            {
                d = null;
                return false;
            }
            return _defaults.TryGetValue(id, out d);
        }

        /* Every key that has a default */
        public static List<GHKeyIdentity> GetDefaultKeys()
        {
            return new List<GHKeyIdentity>(_defaults.Keys);
        }

        private static Dictionary<GHKeyIdentity, GHKeyMapDefault> BuildDefaults()
        {
            Dictionary<GHKeyIdentity, GHKeyMapDefault> result = new Dictionary<GHKeyIdentity, GHKeyMapDefault>();
            int m;
            for (m = 0; m < 8; m++)
            {
                GHKeyModifiers mods = (GHKeyModifiers)m;
                GHNamedKey k;
                for (k = GHNamedKey.F1; k <= GHNamedKey.DownRight; k++)
                {
                    GHKeyMapDefault d = MakeNamedDefault(k, mods);
                    if (d != null)
                        result[GHKeyIdentity.FromNamed(k, mods, GHPhysicalKey.None)] = d;
                }
            }

            /* Ctrl or Alt with main-row 0 */
            GHKeyMapDefault zoomReset = GuiDefault(GHGuiAction.ZoomReset);
            result[GHKeyIdentity.FromCharacter('0', true, false, false, GHPhysicalKey.None)] = zoomReset;
            result[GHKeyIdentity.FromCharacter('0', false, true, false, GHPhysicalKey.None)] = zoomReset;
            result[GHKeyIdentity.FromCharacter('0', true, true, false, GHPhysicalKey.None)] = zoomReset;

            /* Ctrl+Shift+letter sends C() of the letter, as Ctrl+letter does; the engine reads no Ctrl+M */
            int c;
            for (c = 'a'; c <= 'z'; c++)
            {
                if (c == 'm')
                    continue;
                result[GHKeyIdentity.FromCharacter(c, true, false, true, GHPhysicalKey.None)] = CharacterDefault(GHKeyCode.Ctrl(c), 0);
            }
            return result;
        }

        private static GHKeyMapDefault MakeNamedDefault(GHNamedKey key, GHKeyModifiers mods)
        {
            bool shift = (mods & GHKeyModifiers.Shift) != 0;
            bool ctrl = (mods & GHKeyModifiers.Ctrl) != 0;
            bool alt = (mods & GHKeyModifiers.Alt) != 0;

            switch (key)
            {
            case GHNamedKey.Left:
                return MoveDefault(ctrl == alt ? -4 : ctrl ? -7 : -1, shift, 0);
            case GHNamedKey.Right:
                return MoveDefault(ctrl == alt ? -6 : ctrl ? -9 : -3, shift, 0);
            case GHNamedKey.Up:
                return MoveDefault(ctrl == alt ? -8 : ctrl ? -7 : -9, shift, 0);
            case GHNamedKey.Down:
                return MoveDefault(ctrl == alt ? -2 : ctrl ? -1 : -3, shift, 0);
            case GHNamedKey.UpLeft:
                return MoveDefault(-7, shift, 0);
            case GHNamedKey.UpRight:
                return MoveDefault(-9, shift, 0);
            case GHNamedKey.DownLeft:
                return MoveDefault(-1, shift, 0);
            case GHNamedKey.DownRight:
                return MoveDefault(-3, shift, 0);
            case GHNamedKey.Kp1:
            case GHNamedKey.Kp2:
            case GHNamedKey.Kp3:
            case GHNamedKey.Kp4:
            case GHNamedKey.Kp6:
            case GHNamedKey.Kp7:
            case GHNamedKey.Kp8:
            case GHNamedKey.Kp9:
                return MoveDefault(-1 - (key - GHNamedKey.Kp1), shift, '1' + (key - GHNamedKey.Kp1));
            case GHNamedKey.Kp5:
                return CharacterDefault('5', '5');
            case GHNamedKey.Kp0:
                if (ctrl || alt)
                    return GuiDefault(GHGuiAction.ZoomReset);
                return CharacterDefault('0', '0');
            case GHNamedKey.KpDecimal:
                if (ctrl || alt)
                    return GuiDefault(GHGuiAction.Minimap);
                return CharacterDefault('.', 0);
            case GHNamedKey.KpAdd:
                if (ctrl || alt)
                    return GuiDefault(alt ? GHGuiAction.ZoomInFine : GHGuiAction.ZoomIn);
                return CharacterDefault('+', 0);
            case GHNamedKey.KpSubtract:
                if (ctrl || alt)
                    return GuiDefault(alt ? GHGuiAction.ZoomOutFine : GHGuiAction.ZoomOut);
                return CharacterDefault('-', 0);
            case GHNamedKey.KpMultiply:
                if (ctrl || alt)
                    return null;
                return CharacterDefault('*', 0);
            case GHNamedKey.KpDivide:
                if (ctrl || alt)
                    return null;
                return CharacterDefault('/', 0);
            case GHNamedKey.F10:
                return GuiDefault(GHGuiAction.GameMenu);
            default:
                return null;
            }
        }

        private static GHKeyMapDefault MoveDefault(int stepCode, bool shift, int noneContextCode)
        {
            GHMoveDir dir;
            GHMovementScheme.TryGetDirectionOfStepCode(stepCode, out dir);
            if (shift)
                return new GHKeyMapDefault(new int[] { RunPrefixCode, stepCode }, GHGuiAction.None,
                    GHKeyTarget.FromMove(dir, GHMoveMode.Run), noneContextCode);
            return new GHKeyMapDefault(new int[] { stepCode }, GHGuiAction.None,
                GHKeyTarget.FromMove(dir, GHMoveMode.Step), noneContextCode);
        }

        private static GHKeyMapDefault CharacterDefault(int c, int noneContextCode)
        {
            return new GHKeyMapDefault(new int[] { c }, GHGuiAction.None, GHKeyTarget.FromKey(c), noneContextCode);
        }

        private static GHKeyMapDefault GuiDefault(GHGuiAction action)
        {
            return new GHKeyMapDefault(new int[0], action, GHKeyTarget.FromGui(action), 0);
        }
    }
}
