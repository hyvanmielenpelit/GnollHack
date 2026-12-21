using System;

namespace GnollHackX
{
    /* Screen Scale arithmetic for pages whose sizes follow the setting. A scaled size is always its 100% value times
       the scale, so a new scale never compounds on an earlier one. A cap only takes back enlargement that does not
       fit: it never goes below 100%, nor below a requested scale under 100%. */
    public static class GHScreenScaleMath
    {
        /* Screen Scale values below 100% leave these pages at 100%: their native switches keep their size */
        public const double MinimumPageScale = 1.0;
        public const double MaximumPageScale = 2.0;

        /* A capped scale is rounded down to this step, so that resizing a window re-lays the page out only now and then */
        public const double CapStep = 0.05;

        private const double SameScaleTolerance = 0.001;

        /* MainPage at 100%, in DIP, from MainPage.xaml. The upper buttons: 50 DIP buttons 4 DIP apart in a 130 DIP grid
           at the top right, whose margins do not scale: 10 on the left, the screen corner's margin on the top and right,
           5 at the bottom. */
        public const double MainMenuUpperWidth = 130.0;
        public const double MainMenuUpperButtonHeight = 50.0;
        public const double MainMenuUpperButtonSpacing = 4.0;
        public const double MainMenuUpperMarginLeft = 10.0;
        public const double MainMenuUpperMarginBottom = 5.0;

        /* The start group: 300 DIP wide; the mode description 50 + 4, three mode rows of 40 (32 except on Windows) with
           margins 10, 10 and 15, Play Game 70, and four 6 DIP gaps, rounded up. Its LayoutBounds Y, 0.90, puts its top
           at that fraction of the height it leaves free. */
        public const double MainMenuStartWidth = 300.0;
        public const double MainMenuStartHeight = 305.0;
        public const double MainMenuStartAnchorY = 0.90;

        /* LogoGrid at (60, 35): the 100 DIP icon over "GnollHack" at 27 and the platform line at 18. Its width is the
           widest line, measured at about 118 DIP and rounded up; its height the three rows and two 6 DIP gaps. */
        public const double MainMenuLogoX = 60.0;
        public const double MainMenuLogoY = 35.0;
        public const double MainMenuLogoWidth = 125.0;
        public const double MainMenuLogoHeight = 170.0;

        /* MessagePopupView at 100%, in DIP, from MessagePopupView.xaml. What scales above and below the message: the 5 DIP
           margins, the 6 DIP padding, two 9 DIP gaps, the 50 DIP buttons and a title of two lines at 20, rounded up.
           The message has room for three lines at 16 and at most the scroll area's own maximum, which does not scale. */
        public const double MessagePopupChromeHeight = 150.0;
        public const double MessagePopupMinTextHeight = 66.0;
        public const double MessagePopupMaxTextHeight = 400.0;

        /* The scale a page uses for the Screen Scale setting's value; 0 or less is the default, 100% */
        public static double PageScale(double customScreenScale)
        {
            if (double.IsNaN(customScreenScale) || customScreenScale <= 0.0)
                return 1.0;
            return Math.Max(MinimumPageScale, Math.Min(MaximumPageScale, customScreenScale));
        }

        /* A length at scale; unset (negative), infinite and NaN lengths are returned unchanged */
        public static double ScaleLength(double original, double scale)
        {
            if (double.IsNaN(original) || double.IsInfinity(original) || original < 0.0)
                return original;
            return original * scale;
        }

        /* A font size at scale; an unset size (0 or less) counts as unsetSize, the platform's default */
        public static double ScaleFontSize(double original, double scale, double unsetSize)
        {
            double size = original > 0.0 && !double.IsInfinity(original) ? original : unsetSize;
            if (double.IsNaN(size) || size <= 0.0)
                return original;
            return size * scale;
        }

        /* The largest scale at which fixedExtent + scaledExtent * scale fits in available; unlimited when nothing scales
           or the available extent is unknown */
        public static double LargestFittingScale(double available, double fixedExtent, double scaledExtent)
        {
            if (scaledExtent <= 0.0 || double.IsNaN(available) || double.IsInfinity(available))
                return double.PositiveInfinity;
            return Math.Max(0.0, (available - fixedExtent) / scaledExtent);
        }

        /* The largest scale at which fitWidth, at 100%, fits a page pageWidth wide less sideMargins; unlimited when the
           page has no fit width */
        public static double FitWidthLimit(double pageWidth, double sideMargins, double fitWidth)
        {
            return LargestFittingScale(pageWidth - sideMargins, 0.0, fitWidth);
        }

        /* requested, or when it exceeds limit, limit rounded down to CapStep, but not below min(requested, 1) */
        public static double CapScale(double requested, double limit)
        {
            if (double.IsNaN(limit) || requested <= limit)
                return requested;
            double floor = Math.Min(requested, 1.0);
            double stepped = Math.Floor(limit / CapStep + SameScaleTolerance) * CapStep;
            return Math.Max(floor, stepped);
        }

        public static bool IsSameScale(double a, double b)
        {
            return Math.Abs(a - b) < SameScaleTolerance;
        }

        /* The height of MainPage's upper button stack at 100% with visibleButtons buttons shown */
        public static double MainMenuUpperHeight(int visibleButtons)
        {
            if (visibleButtons <= 0)
                return 0.0;
            return visibleButtons * MainMenuUpperButtonHeight + (visibleButtons - 1) * MainMenuUpperButtonSpacing;
        }

        /* The largest scale at which MainPage's corner logo, upper buttons and start group fit width x height without
           overlapping: side by side, with the start group centered between the logo and the upper buttons, or stacked,
           with the start group below both. cornerMargin is the upper grid's top and right margin. Unlimited while the
           page has no size. */
        public static double MainMenuLimit(double width, double height, int visibleUpperButtons, double cornerMargin)
        {
            if (width <= 0.0 || height <= 0.0)
                return double.PositiveInfinity;
            double upperHeight = MainMenuUpperHeight(visibleUpperButtons);
            double upperFixedX = MainMenuUpperMarginLeft + cornerMargin;
            double upperFixedY = cornerMargin + MainMenuUpperMarginBottom;
            /* The start group's top is MainMenuStartAnchorY * (height - MainMenuStartHeight * scale) */
            double anchoredHeight = MainMenuStartAnchorY * height;
            double anchoredStart = MainMenuStartAnchorY * MainMenuStartHeight;

            double sideBySide = Min4(
                LargestFittingScale(width, 2.0 * upperFixedX, 2.0 * MainMenuUpperWidth + MainMenuStartWidth),
                LargestFittingScale(width, 2.0 * MainMenuLogoX, 2.0 * MainMenuLogoWidth + MainMenuStartWidth),
                LargestFittingScale(height, upperFixedY, upperHeight),
                LargestFittingScale(height, 0.0, MainMenuStartHeight));
            double stacked = Min4(
                LargestFittingScale(width, 0.0, MainMenuStartWidth),
                LargestFittingScale(anchoredHeight, upperFixedY, upperHeight + anchoredStart),
                LargestFittingScale(width, MainMenuLogoX + upperFixedX, MainMenuLogoWidth + MainMenuUpperWidth),
                LargestFittingScale(anchoredHeight, MainMenuLogoY, MainMenuLogoHeight + anchoredStart));
            return Math.Max(sideBySide, stacked);
        }

        /* The largest scale at which MessagePopupView, fitWidth wide at 100%, fits width x height with its title, its
           buttons and three lines of the message. frameWidth and frameHeight are its frame's padding and stroke, which
           do not scale. */
        public static double MessagePopupLimit(double width, double height, double fitWidth, double frameWidth, double frameHeight)
        {
            return Math.Min(LargestFittingScale(width, frameWidth, fitWidth),
                LargestFittingScale(height, frameHeight, MessagePopupChromeHeight + MessagePopupMinTextHeight));
        }

        /* The height of MessagePopupView's scroll area at scale: what height leaves free, up to its maximum, but at least
           three lines */
        public static double MessagePopupTextHeight(double height, double frameHeight, double scale)
        {
            double free = height - frameHeight - MessagePopupChromeHeight * scale;
            return Math.Max(MessagePopupMinTextHeight * scale, Math.Min(MessagePopupMaxTextHeight, free));
        }

        private static double Min4(double a, double b, double c, double d)
        {
            return Math.Min(Math.Min(a, b), Math.Min(c, d));
        }
    }
}
