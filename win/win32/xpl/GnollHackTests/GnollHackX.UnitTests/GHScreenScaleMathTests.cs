using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHScreenScaleMath: the page scale range, scaling from the 100% value, font sizes left unset, the fit cap and
       its steps, and the main menu's fit limit in its side-by-side and stacked layouts. */
    public class GHScreenScaleMathTests
    {
        private const double Tolerance = 0.001;

        private static void AssertNear(double expected, double actual, double tolerance)
        {
            Assert.True(Math.Abs(expected - actual) <= tolerance, "Expected " + expected + " but got " + actual);
        }

        [Fact]
        public void PageScale_DefaultIsHundredPercent()
        {
            Assert.Equal(1.0, GHScreenScaleMath.PageScale(0.0));
            Assert.Equal(1.0, GHScreenScaleMath.PageScale(-1.0));
            Assert.Equal(1.0, GHScreenScaleMath.PageScale(double.NaN));
        }

        [Fact]
        public void PageScale_ClampsToPageRange()
        {
            AssertNear(1.0, GHScreenScaleMath.PageScale(0.3), Tolerance);
            AssertNear(1.0, GHScreenScaleMath.PageScale(0.75), Tolerance);
            AssertNear(2.0, GHScreenScaleMath.PageScale(5.0), Tolerance);
            AssertNear(1.25, GHScreenScaleMath.PageScale(1.25), Tolerance);
        }

        [Fact]
        public void ScaleLength_LeavesUnsetLengths()
        {
            Assert.Equal(-1.0, GHScreenScaleMath.ScaleLength(-1.0, 2.0));
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.ScaleLength(double.PositiveInfinity, 2.0));
            Assert.True(double.IsNaN(GHScreenScaleMath.ScaleLength(double.NaN, 2.0)));
        }

        [Fact]
        public void ScaleLength_MultipliesFromTheOriginal()
        {
            AssertNear(75.0, GHScreenScaleMath.ScaleLength(50.0, 1.5), Tolerance);
            AssertNear(100.0, GHScreenScaleMath.ScaleLength(50.0, 2.0), Tolerance);
            AssertNear(62.5, GHScreenScaleMath.ScaleLength(50.0, 1.25), Tolerance);
            Assert.Equal(0.0, GHScreenScaleMath.ScaleLength(0.0, 2.0));
        }

        [Fact]
        public void ScaleFontSize_UsesTheDefaultForAnUnsetSize()
        {
            AssertNear(21.0, GHScreenScaleMath.ScaleFontSize(0.0, 1.5, 14.0), Tolerance);
            AssertNear(14.0, GHScreenScaleMath.ScaleFontSize(0.0, 1.0, 14.0), Tolerance);
            AssertNear(38.0, GHScreenScaleMath.ScaleFontSize(19.0, 2.0, 14.0), Tolerance);
            Assert.Equal(0.0, GHScreenScaleMath.ScaleFontSize(0.0, 2.0, 0.0));
        }

        [Fact]
        public void LargestFittingScale_Basics()
        {
            AssertNear(1240.0 / 560.0, GHScreenScaleMath.LargestFittingScale(1280.0, 40.0, 560.0), Tolerance);
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.LargestFittingScale(1280.0, 40.0, 0.0));
            Assert.Equal(0.0, GHScreenScaleMath.LargestFittingScale(30.0, 40.0, 560.0));
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.LargestFittingScale(double.PositiveInfinity, 40.0, 560.0));
        }

        [Fact]
        public void FitWidthLimit_FitsBetweenTheBorders()
        {
            AssertNear(3.6875, GHScreenScaleMath.FitWidthLimit(1280.0, 100.0, 320.0), Tolerance);
            AssertNear(1.125, GHScreenScaleMath.FitWidthLimit(400.0, 40.0, 320.0), Tolerance);
            AssertNear(0.8125, GHScreenScaleMath.FitWidthLimit(300.0, 40.0, 320.0), Tolerance);
        }

        [Fact]
        public void FitWidthLimit_NoFitWidthIsUnlimited()
        {
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.FitWidthLimit(1280.0, 100.0, 0.0));
        }

        /* The popup's fit width and its frame's padding and stroke, as MessagePopupView passes them on MAUI */
        private const double PopupFitWidth = 332.0;
        private const double PopupFrame = 26.0;

        private static double PopupLimit(double width, double height)
        {
            return GHScreenScaleMath.MessagePopupLimit(width, height, PopupFitWidth, PopupFrame, PopupFrame);
        }

        [Fact]
        public void MessagePopupLimit_FitsBothDirections()
        {
            AssertNear(774.0 / 216.0, PopupLimit(1280.0, 800.0), Tolerance);
            AssertNear(334.0 / 216.0, PopupLimit(800.0, 360.0), Tolerance);
            AssertNear(374.0 / 332.0, PopupLimit(400.0, 850.0), Tolerance);
        }

        [Fact]
        public void MessagePopupTextHeight_KeepsItsMaximumWhereItFits()
        {
            AssertNear(400.0, GHScreenScaleMath.MessagePopupTextHeight(800.0, PopupFrame, 1.0), Tolerance);
            AssertNear(400.0, GHScreenScaleMath.MessagePopupTextHeight(800.0, PopupFrame, 2.0), Tolerance);
        }

        [Fact]
        public void MessagePopupTextHeight_TakesWhatAShortPageLeaves()
        {
            AssertNear(184.0, GHScreenScaleMath.MessagePopupTextHeight(360.0, PopupFrame, 1.0), Tolerance);
            AssertNear(109.0, GHScreenScaleMath.MessagePopupTextHeight(360.0, PopupFrame, 1.5), Tolerance);
            AssertNear(66.0, GHScreenScaleMath.MessagePopupTextHeight(200.0, PopupFrame, 1.0), Tolerance);
        }

        /* Whenever the scale was not kept at its floor, the popup is no taller than the page */
        [Fact]
        public void MessagePopup_FitsThePageAtTheCappedScale()
        {
            for (double height = 250.0; height <= 1500.0; height += 10.0)
            {
                double scale = GHScreenScaleMath.CapScale(2.5, PopupLimit(4000.0, height));
                double total = PopupFrame + GHScreenScaleMath.MessagePopupChromeHeight * scale
                    + GHScreenScaleMath.MessagePopupTextHeight(height, PopupFrame, scale);
                Assert.True(total <= height + Tolerance, "At height " + height + " the popup is " + total + " high");
            }
        }

        [Fact]
        public void CapScale_KeepsAFittingScale()
        {
            AssertNear(2.0, GHScreenScaleMath.CapScale(2.0, 2.214), Tolerance);
            AssertNear(1.25, GHScreenScaleMath.CapScale(1.25, double.PositiveInfinity), Tolerance);
        }

        [Fact]
        public void CapScale_RoundsDownToTheStep()
        {
            AssertNear(1.75, GHScreenScaleMath.CapScale(2.0, 1.77), Tolerance);
            AssertNear(1.25, GHScreenScaleMath.CapScale(2.0, 1.25), Tolerance);
        }

        [Fact]
        public void CapScale_NeverShrinksBelowTheRequestOrHundredPercent()
        {
            AssertNear(1.0, GHScreenScaleMath.CapScale(2.0, 0.6), Tolerance);
            AssertNear(0.75, GHScreenScaleMath.CapScale(0.75, 0.5), Tolerance);
            AssertNear(1.5, GHScreenScaleMath.CapScale(1.5, double.NaN), Tolerance);
        }

        [Fact]
        public void MainMenuUpperHeight_CountsVisibleButtons()
        {
            AssertNear(320.0, GHScreenScaleMath.MainMenuUpperHeight(6), Tolerance);
            AssertNear(212.0, GHScreenScaleMath.MainMenuUpperHeight(4), Tolerance);
            AssertNear(50.0, GHScreenScaleMath.MainMenuUpperHeight(1), Tolerance);
            Assert.Equal(0.0, GHScreenScaleMath.MainMenuUpperHeight(0));
        }

        [Fact]
        public void MainMenuLimit_SteamDeckAllowsTheMaximum()
        {
            Assert.True(GHScreenScaleMath.MainMenuLimit(1280.0, 800.0, 6, 10.0) >= GHScreenScaleMath.MaximumPageScale);
            Assert.True(GHScreenScaleMath.MainMenuLimit(1280.0, 800.0, 4, 10.0) >= GHScreenScaleMath.MaximumPageScale);
        }

        [Fact]
        public void MainMenuLimit_LandscapePhone()
        {
            AssertNear(385.0 / 320.0, GHScreenScaleMath.MainMenuLimit(900.0, 400.0, 6, 10.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_FewerUpperButtonsAllowMore()
        {
            AssertNear(360.0 / 305.0, GHScreenScaleMath.MainMenuLimit(800.0, 360.0, 4, 10.0), Tolerance);
            AssertNear(345.0 / 320.0, GHScreenScaleMath.MainMenuLimit(800.0, 360.0, 6, 10.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_CornerMarginReducesTheLimit()
        {
            AssertNear(365.0 / 320.0, GHScreenScaleMath.MainMenuLimit(900.0, 400.0, 6, 30.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_SmallDesktopLimitedByTheLogo()
        {
            AssertNear(904.0 / 550.0, GHScreenScaleMath.MainMenuLimit(1024.0, 768.0, 6, 10.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_StackedRespectsTheStartAnchor()
        {
            AssertNear(849.0 / 594.5, GHScreenScaleMath.MainMenuLimit(600.0, 960.0, 6, 10.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_PortraitPhoneStacks()
        {
            AssertNear(320.0 / 255.0, GHScreenScaleMath.MainMenuLimit(400.0, 850.0, 6, 10.0), Tolerance);
        }

        [Fact]
        public void MainMenuLimit_UnknownSizeIsUnlimited()
        {
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.MainMenuLimit(0.0, 800.0, 6, 10.0));
            Assert.Equal(double.PositiveInfinity, GHScreenScaleMath.MainMenuLimit(1280.0, 0.0, 6, 10.0));
        }

        [Fact]
        public void IsSameScale_Tolerance()
        {
            Assert.True(GHScreenScaleMath.IsSameScale(1.0, 1.0005));
            Assert.False(GHScreenScaleMath.IsSameScale(1.0, 1.01));
        }
    }
}
