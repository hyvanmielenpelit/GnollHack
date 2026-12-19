using System;

namespace GnollHackX
{
    /* The Key Bindings page's light-mode colors on the old-paper background, as 0xAARRGGBB, and the lift of the
       parchment's dark tones. GHKeyBindingsPaletteTests checks their contrasts at the darkest pixels of the page's
       edges. */
    public static class GHKeyBindingsPalette
    {
        /* The cream the lift pulls the parchment's dark tones toward, and how far */
        public const int ParchmentLiftTargetRed = 240;
        public const int ParchmentLiftTargetGreen = 222;
        public const int ParchmentLiftTargetBlue = 190;
        public const double ParchmentLiftStrength = 0.55;

        /* Resting fill of buttons, unselected segments and pickers, at 88% */
        public const uint ControlPlate = 0xE0F6EEDF;
        /* Hover fill, at 92% */
        public const uint ControlPlateHover = 0xEBEBDDC4;
        /* Pressed fill, at 95% */
        public const uint ControlPlatePressed = 0xF2DDCBAA;
        /* Text of a disabled button: about 3:1 on the plate */
        public const uint DisabledText = 0xFF8A7B6E;
        /* Captions and hints directly on the page */
        public const uint PageSecondaryText = 0xFF2B1F14;
        /* Information bars, at 92% */
        public const uint NoteFill = 0xEBF3E2B0;
        /* Outlines of controls and information bars */
        public const uint Outline = 0xFF5A4630;
        /* Selected segments and accent buttons */
        public const uint Accent = 0xFF8C6200;

        /* The lift's table for channel 0 (red), 1 (green) or 2 (blue) */
        public static byte[] CreateParchmentLiftTable(int channel)
        {
            int target = channel == 0 ? ParchmentLiftTargetRed
                : channel == 1 ? ParchmentLiftTargetGreen : ParchmentLiftTargetBlue;
            return GHContrast.CreateLiftTable(target, ParchmentLiftStrength);
        }
    }
}
