using System;
using Xunit;
using Palette = GnollHackX.GHKeyBindingsPalette;

namespace GnollHackX.UnitTests
{
    /* Covers GHContrast's WCAG arithmetic and the Key Bindings page's light-mode palette on the lifted old-paper
       background: the lift table's shape, text and outline contrast at the darkest pixels of the page's edges, text
       and outlines on the plates over the darkest corner and the light middle, the dimmed text of a disabled button,
       and white on the accent. */
    public class GHKeyBindingsPaletteTests
    {
        /* 5th-percentile luminance pixels of background-oldpaper.png, as stretched over the page, before the lift */
        /* Top left: the title and the preset line */
        private static readonly int[] TitleCornerDarkest = { 127, 83, 58 };
        /* Top right: Undo and Redo */
        private static readonly int[] UndoRedoDarkest = { 145, 93, 68 };
        /* The Context and Modifier row */
        private static readonly int[] SelectorRowDarkest = { 171, 127, 98 };
        /* The average color of the page's light middle */
        private const uint PageMiddle = 0xFFD4B288;
        private const uint Black = 0xFF000000;
        private const uint White = 0xFFFFFFFF;

        private static uint Lift(int[] rgb)
        {
            byte[] red = Palette.CreateParchmentLiftTable(0);
            byte[] green = Palette.CreateParchmentLiftTable(1);
            byte[] blue = Palette.CreateParchmentLiftTable(2);
            return 0xFF000000 | ((uint)red[rgb[0]] << 16) | ((uint)green[rgb[1]] << 8) | blue[rgb[2]];
        }

        private static double Contrast(uint foreground, uint background)
        {
            return GHContrast.ContrastRatio(GHContrast.RelativeLuminance(foreground),
                GHContrast.RelativeLuminance(background));
        }

        [Fact]
        public void ContrastArithmeticMatchesWcag()
        {
            Assert.Equal(1.0, GHContrast.RelativeLuminance(White), 6);
            Assert.Equal(0.0, GHContrast.RelativeLuminance(Black), 6);
            Assert.Equal(21.0, Contrast(Black, White), 6);
            uint gray = GHContrast.Over(0x80000000, 0xFFFFFF);
            int channel;
            for (channel = 0; channel < 3; channel++)
            {
                int value = (int)((gray >> (8 * channel)) & 0xFF);
                Assert.InRange(value, 127, 128);
            }
            Assert.Equal(0xFFu, gray >> 24);
        }

        [Fact]
        public void LiftTablesRiseMonotonicallyAndKeepValuesAtOrAboveTheTarget()
        {
            int[] targets =
            {
                Palette.ParchmentLiftTargetRed, Palette.ParchmentLiftTargetGreen, Palette.ParchmentLiftTargetBlue
            };
            int channel;
            for (channel = 0; channel < 3; channel++)
            {
                byte[] table = Palette.CreateParchmentLiftTable(channel);
                Assert.Equal(256, table.Length);
                int v;
                for (v = 1; v < 256; v++)
                    Assert.True(table[v] >= table[v - 1], "channel " + channel + " falls at " + v);
                for (v = 0; v < targets[channel]; v++)
                    Assert.True(table[v] >= v, "channel " + channel + " darkens " + v);
                for (v = targets[channel]; v < 256; v++)
                    Assert.Equal(v, (int)table[v]);
            }
        }

        [Fact]
        public void IdentityTableKeepsEveryValue()
        {
            byte[] table = GHContrast.CreateIdentityTable();
            Assert.Equal(256, table.Length);
            int v;
            for (v = 0; v < 256; v++)
                Assert.Equal(v, (int)table[v]);
        }

        [Fact]
        public void LiftMapsTheTitleCornerToLightTan()
        {
            uint lifted = Lift(TitleCornerDarkest);
            Assert.InRange((int)((lifted >> 16) & 0xFF), 170, 172);
            Assert.InRange((int)((lifted >> 8) & 0xFF), 145, 147);
            Assert.InRange((int)(lifted & 0xFF), 121, 123);
        }

        public static TheoryData<string> EdgeRegions()
        {
            return new TheoryData<string> { "TitleCorner", "UndoRedo", "SelectorRow" };
        }

        private static int[] Region(string name)
        {
            switch (name)
            {
                case "TitleCorner":
                    return TitleCornerDarkest;
                case "UndoRedo":
                    return UndoRedoDarkest;
                default:
                    return SelectorRowDarkest;
            }
        }

        [Theory]
        [MemberData(nameof(EdgeRegions))]
        public void TextAndOutlinesOnTheLiftedPageMeetWcagAtTheDarkestPixels(string region)
        {
            uint background = Lift(Region(region));
            Assert.True(Contrast(Black, background) >= 7.0, region + ": black " + Contrast(Black, background));
            Assert.True(Contrast(Palette.PageSecondaryText, background) >= 4.5,
                region + ": page secondary " + Contrast(Palette.PageSecondaryText, background));
            Assert.True(Contrast(Palette.Outline, background) >= 3.0,
                region + ": outline " + Contrast(Palette.Outline, background));
        }

        public static TheoryData<string> Plates()
        {
            return new TheoryData<string> { "ControlPlate", "ControlPlateHover", "ControlPlatePressed", "NoteFill" };
        }

        private static uint Plate(string name)
        {
            switch (name)
            {
                case "ControlPlate":
                    return Palette.ControlPlate;
                case "ControlPlateHover":
                    return Palette.ControlPlateHover;
                case "ControlPlatePressed":
                    return Palette.ControlPlatePressed;
                default:
                    return Palette.NoteFill;
            }
        }

        [Theory]
        [MemberData(nameof(Plates))]
        public void TextAndOutlinesOnPlatesAreStrongOverTheCornerAndTheMiddle(string plate)
        {
            foreach (uint background in new uint[] { Lift(TitleCornerDarkest), PageMiddle })
            {
                uint fill = GHContrast.Over(Plate(plate), background);
                Assert.True(Contrast(Black, fill) >= 12.0, plate + ": black " + Contrast(Black, fill));
                Assert.True(Contrast(Palette.Outline, fill) >= 5.0,
                    plate + ": outline " + Contrast(Palette.Outline, fill));
            }
        }

        [Fact]
        public void DisabledTextIsReadableButDimOnThePlate()
        {
            foreach (uint background in new uint[] { Lift(TitleCornerDarkest), PageMiddle })
            {
                double ratio = Contrast(Palette.DisabledText, GHContrast.Over(Palette.ControlPlate, background));
                Assert.InRange(ratio, 3.0, 4.0);
            }
        }

        [Fact]
        public void WhiteOnTheAccentMeetsWcag()
        {
            Assert.True(Contrast(White, Palette.Accent) >= 4.5);
        }
    }
}
