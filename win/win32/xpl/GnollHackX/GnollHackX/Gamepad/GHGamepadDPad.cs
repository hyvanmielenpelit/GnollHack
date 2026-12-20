namespace GnollHackX
{
    /* The D-pad's direction bits and their compass sector, shared by walking, zooming, turning and the direction
       radial. Free of UI types, so that the unit tests compile it. */
    public static class GHGamepadDPad
    {
        public const int UpBit = 1;
        public const int DownBit = 2;
        public const int LeftBit = 4;
        public const int RightBit = 8;

        /* The sector 0-7 (N, NE, ..., NW, clockwise) of a set of bits, by (dy + 1) * 3 + (dx + 1) with +y down;
           -1 for none */
        private static readonly int[] Sectors = { 7, 0, 1, 6, -1, 2, 5, 4, 3 };

        /* The bit of a D-pad button; 0 for every other button */
        public static int GetBit(GHGamepadButton button)
        {
            switch (button)
            {
                case GHGamepadButton.DPadUp:
                    return UpBit;
                case GHGamepadButton.DPadDown:
                    return DownBit;
                case GHGamepadButton.DPadLeft:
                    return LeftBit;
                case GHGamepadButton.DPadRight:
                    return RightBit;
                default:
                    return 0;
            }
        }

        /* The compass sector of a set of bits; opposite directions cancel, and -1 is no direction */
        public static int GetSector(int bits)
        {
            int dx = ((bits & RightBit) != 0 ? 1 : 0) - ((bits & LeftBit) != 0 ? 1 : 0);
            int dy = ((bits & DownBit) != 0 ? 1 : 0) - ((bits & UpBit) != 0 ? 1 : 0);
            return Sectors[(dy + 1) * 3 + dx + 1];
        }
    }

    /* What a button does in the direction radial */
    public enum GHGamepadDirectionRadialAction
    {
        None,                   /* not one of the radial's own buttons; the radial handles it as any radial does */
        Swallow,                /* taken, with no effect */
        Highlight,              /* highlight Sector */
        StepClockwise,          /* on through the directions and the center items */
        StepCounterClockwise,
        SelectSelf,             /* select the center Self */
        SelectUp,               /* select the center Upwards */
        SelectDown,             /* select the center Downwards */
        AnswerSelf              /* self at once */
    }

    /* The direction radial's D-pad, R1, L1 and Y, for the presses and repeats that reach the open radial. The D-pad
       highlights its compass direction, two directions held together their diagonal, and opposite ones nothing; L1
       selects the center Self; with R1 pressed in the radial, D-pad Up and Down select the center Upwards and
       Downwards, and Left and Right step through the directions and the center items, repeating while held; Y answers
       self at once. An R1, L1 or D-pad direction already down when the radial opened never reaches it, so it never
       counts. Reset when the radial opens; NoteReleased for every release, wherever it went. Free of UI types, so that
       the unit tests compile it. */
    public sealed class GHGamepadDirectionRadialPad
    {
        private bool _shoulderHeld;     /* R1 went down in the radial and is still down */
        private int _dpadHeld;          /* D-pad directions that went down in the radial without R1 and are still down */
        private int _sector = -1;

        public bool ShoulderHeld { get { return _shoulderHeld; } }

        /* The sector of the last Highlight; -1 before one */
        public int Sector { get { return _sector; } }

        public void Reset()
        {
            _shoulderHeld = false;
            _dpadHeld = 0;
            _sector = -1;
        }

        public void NoteReleased(GHGamepadButton button)
        {
            if (button == GHGamepadButton.RB)
                _shoulderHeld = false;
            else
                _dpadHeld &= ~GHGamepadDPad.GetBit(button);
        }

        /* Pressed and Repeat; None for every other kind */
        public GHGamepadDirectionRadialAction Handle(GHGamepadButton button, GHGamepadButtonEventKind kind)
        {
            bool pressed = kind == GHGamepadButtonEventKind.Pressed;
            if (!pressed && kind != GHGamepadButtonEventKind.Repeat)
                return GHGamepadDirectionRadialAction.None;
            if (button == GHGamepadButton.RB)
            {
                if (pressed)
                    _shoulderHeld = true;
                return GHGamepadDirectionRadialAction.Swallow;
            }
            if (button == GHGamepadButton.Y)
                return pressed ? GHGamepadDirectionRadialAction.AnswerSelf : GHGamepadDirectionRadialAction.Swallow;
            if (button == GHGamepadButton.LB)
                return pressed ? GHGamepadDirectionRadialAction.SelectSelf : GHGamepadDirectionRadialAction.Swallow;
            int bit = GHGamepadDPad.GetBit(button);
            if (bit == 0)
                return GHGamepadDirectionRadialAction.None;
            if (_shoulderHeld)
            {
                switch (button)
                {
                    case GHGamepadButton.DPadUp:
                        return pressed ? GHGamepadDirectionRadialAction.SelectUp : GHGamepadDirectionRadialAction.Swallow;
                    case GHGamepadButton.DPadDown:
                        return pressed ? GHGamepadDirectionRadialAction.SelectDown : GHGamepadDirectionRadialAction.Swallow;
                    case GHGamepadButton.DPadLeft:
                        return GHGamepadDirectionRadialAction.StepCounterClockwise;
                    default:
                        return GHGamepadDirectionRadialAction.StepClockwise;
                }
            }
            if (!pressed)
                return GHGamepadDirectionRadialAction.Swallow;
            _dpadHeld |= bit;
            int sector = GHGamepadDPad.GetSector(_dpadHeld);
            if (sector < 0)
                return GHGamepadDirectionRadialAction.Swallow;  /* opposite directions: no direction */
            _sector = sector;
            return GHGamepadDirectionRadialAction.Highlight;
        }

        /* The position after steps places in the Facing style's order (GHGamepadFacing.Step): the eight sectors, then
           Self, Up and Down. With nothing selected (-1), East for a clockwise step and West otherwise, as the radials step. */
        public static int GetRotatedPosition(int position, int steps)
        {
            if (position < 0 || position >= GHGamepadFacing.DirectionCount)
                return steps > 0 ? 2 : 6;
            return GHGamepadFacing.Step(position, steps);
        }
    }
}
