using System;

namespace GnollHackX
{
    /* WCAG 2 contrast arithmetic on 0xAARRGGBB colors, and the color tables that lift a background's dark tones */
    public static class GHContrast
    {
        /* An sRGB channel of 0 to 255 in linear light */
        public static double ChannelToLinear(int value)
        {
            double c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        /* WCAG relative luminance, 0 for black to 1 for white; alpha is ignored */
        public static double RelativeLuminance(uint argb)
        {
            int r = (int)((argb >> 16) & 0xFF);
            int g = (int)((argb >> 8) & 0xFF);
            int b = (int)(argb & 0xFF);
            return 0.2126 * ChannelToLinear(r) + 0.7152 * ChannelToLinear(g) + 0.0722 * ChannelToLinear(b);
        }

        /* From 1 for equal luminances to 21 for black on white */
        public static double ContrastRatio(double luminance1, double luminance2)
        {
            double lighter = Math.Max(luminance1, luminance2);
            double darker = Math.Min(luminance1, luminance2);
            return (lighter + 0.05) / (darker + 0.05);
        }

        /* The foreground blended by its alpha over an opaque background, per channel in sRGB as Skia composites it;
           the result is opaque */
        public static uint Over(uint foregroundArgb, uint backgroundRgb)
        {
            double alpha = ((foregroundArgb >> 24) & 0xFF) / 255.0;
            uint result = 0xFF000000;
            int shift;
            for (shift = 0; shift <= 16; shift += 8)
            {
                double f = (foregroundArgb >> shift) & 0xFF;
                double b = (backgroundRgb >> shift) & 0xFF;
                uint channel = (uint)Math.Round(f * alpha + b * (1.0 - alpha), MidpointRounding.AwayFromZero);
                result |= Math.Min(255u, channel) << shift;
            }
            return result;
        }

        /* A 256-entry channel table that leaves every value unchanged */
        public static byte[] CreateIdentityTable()
        {
            byte[] table = new byte[256];
            int v;
            for (v = 0; v < 256; v++)
                table[v] = (byte)v;
            return table;
        }

        /* A 256-entry channel table: the darker a value, the further it moves toward target, by strength times the
           square root of its distance from white; values at or above target are unchanged */
        public static byte[] CreateLiftTable(int target, double strength)
        {
            byte[] table = new byte[256];
            int v;
            for (v = 0; v < 256; v++)
            {
                if (v >= target)
                {
                    table[v] = (byte)v;
                    continue;
                }
                double lifted = v + (target - v) * strength * Math.Sqrt(1.0 - v / 255.0);
                int rounded = (int)Math.Round(lifted, MidpointRounding.AwayFromZero);
                table[v] = (byte)Math.Max(0, Math.Min(255, rounded));
            }
            return table;
        }
    }
}
