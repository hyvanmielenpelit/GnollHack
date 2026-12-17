using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* Where the layer hint goes: not shown, at the right of the last selector row, or on a line of its own under the
       selectors */
    public enum GHKeyBindingsHintPlacement
    {
        Hidden = 0,
        Beside,
        OwnLine,
    }

    /* What the Key Bindings page's layout is computed from: the content area's size, the control heights, the texts
       of the selectors, the hint, the legend and the selection bar, and a text measure. Lists may be null for none. */
    public sealed class GHKeyBindingsPageLayoutInput
    {
        public double ContentWidth { get; set; }
        public double ContentHeight { get; set; }
        public double ControlHeight { get; set; }
        public double SearchBoxHeight { get; set; }

        public GHKeyboardSize SelectedSize { get; set; }
        /* Whether the Actions list is at the side now; null before the first result */
        public bool? SidePanelShowing { get; set; }

        public IList<string> ContextTexts { get; set; }
        public IList<string> ContextShortTexts { get; set; }
        /* Only the Modifier segments that are shown */
        public IList<string> LayerTexts { get; set; }
        /* The width of one selector caption, CONTEXT or MODIFIER */
        public double CaptionWidth { get; set; }
        public string HintText { get; set; }
        public IList<string> LegendTexts { get; set; }

        /* The selection bar: its buttons with the side list and in the one-column form, its card height with the
           buttons beside the text and under it, an optional second text line (0 for none), the text's minimum width
           beside the buttons, and the glyph width per button (0 for none) */
        public IList<string> InspectorButtonTextsSidePanel { get; set; }
        public IList<string> InspectorButtonTextsOneColumn { get; set; }
        public double InspectorOneRowHeight { get; set; }
        public double InspectorTwoRowHeight { get; set; }
        public double InspectorSecondLineHeight { get; set; }
        public double InspectorMinTextWidth { get; set; }
        public double InspectorGlyphWidth { get; set; }

        /* The width of a text in DIPs at a font size, bold or regular */
        public Func<string, double, bool, double> Measure { get; set; }
    }

    /* The layout of the Key Bindings page's content area: the Actions list at the side or a one-column form with a
       search box whose list drops down, the keyboard size and unit, the selectors, the legend lines and the selection
       bar. Compute decides it from the content area's size and the current form; Fit computes one form with one
       keyboard size. */
    public sealed class GHKeyBindingsPageLayout
    {
        /* The Actions panel and the gap between it and the keyboard column */
        public const double SidePanelWidth = 400;
        public const double SidePanelGap = 16;

        /* The side list shows when, for each keyboard size, the keyboard beside it is at least ComfortableUnit DIP per
           key or SidePanelUnitShare of its one-column unit; the Keep values hold a side list that is already showing.
           The column beside the list may scroll only where the one-column form scrolls too and the selectors beside the
           list are on one row. */
        public const double ComfortableUnit = 40;
        public const double KeepComfortableUnit = 38;
        public const double SidePanelUnitShare = 0.8;
        public const double KeepSidePanelUnitShare = 0.7;
        public const bool DecideFromAllSizes = true;

        /* Below LegibleUnit the legend gives way, below MinimumUnit the column scrolls, and the Full keyboard at the
           whole content width must reach FullSizeMinimumUnit or only Compact is offered */
        public const double LegibleUnit = 30;
        public const double MinimumUnit = 22;
        public const double FullSizeMinimumUnit = 30;
        /* Narrower than this, a keyboard column counts as scrolling */
        public const double MinimumColumnWidth = 200;

        /* Gaps between the column's rows, normal and tight, and between two selector rows */
        public const double DefaultRowGap = 12;
        public const double TightRowGap = 8;
        public const double SelectorRowGap = 8;

        /* Text padding and font size of the segmented controls and the bar's buttons, tried in order; one selector row
           uses only the first OneRowRungCount, captions only the first ComfortableRungCount */
        public static readonly double[,] SegmentRungs =
        {
            { 16, 14 }, { 12, 14 }, { 10, 14 }, { 8, 13 }, { 6, 12 }, { 5, 11 },
        };
        public const int OneRowRungCount = 3;
        public const int ComfortableRungCount = 4;

        /* A segmented control's outline and each divider between its segments */
        public const double SegmentOutline = 2;
        public const double SegmentDivider = 1;
        /* A caption is followed by CaptionGap; two groups on one row are SelectorGroupGap apart; the hint is HintGap
           from the control it follows */
        public const double CaptionGap = 12;
        public const double SelectorGroupGap = 24;
        public const double HintGap = 16;
        public const double HintFontSize = 12;
        public const double HintLineHeight = 20;

        /* The selection bar: a button's outline, the spacing between buttons (tight from the rung of index
           TightButtonSpacingRung on), the card's horizontal inset and the gap between its text and its buttons */
        public const double ButtonOutline = 2;
        public const double ButtonSpacing = 8;
        public const double TightButtonSpacing = 6;
        public const int TightButtonSpacingRung = 3;
        public const double InspectorCardInset = 32;
        public const double InspectorTextButtonGap = 16;

        /* A legend entry is a swatch, a gap and its text; entries on a line are LegendEntryGap apart */
        public const double LegendSwatchWidth = 12;
        public const double LegendSwatchGap = 6;
        public const double LegendEntryGap = 16;
        public const double LegendFontSize = 12;
        public const double LegendLineHeight = 18;
        public const double LegendLineGap = 4;

        /* The one-column search box's maximum width; the dropdown's top margin and maximum height */
        public const double SearchMaxWidth = 480;
        public const double DropdownTopMargin = 4;
        public const double DropdownMaxHeight = 520;

        /* The Actions list is at the side; false is the one-column form */
        public bool SidePanel { get; internal set; }
        /* The content area is too narrow for the Full keyboard: Compact is shown and the Size picker hidden */
        public bool CompactOnly { get; internal set; }
        public GHKeyboardSize EffectiveSize { get; internal set; }
        public double ColumnWidth { get; internal set; }

        /* The Context and Modifier controls: one row or two, captions, text padding and font size, short Context texts */
        public int SelectorRows { get; internal set; }
        public bool ShowCaptions { get; internal set; }
        public double SegmentPadding { get; internal set; }
        public double SegmentFontSize { get; internal set; }
        public bool ShortContext { get; internal set; }
        public GHKeyBindingsHintPlacement HintPlacement { get; internal set; }

        /* The gap between the column's rows; whether the legend shows; its entry indexes per line */
        public double RowGap { get; internal set; }
        public bool ShowLegend { get; internal set; }
        public int[][] LegendLines { get; internal set; }

        /* The selection bar: buttons beside or under the text, glyphs, the buttons' padding, font size and spacing,
           the second text line, and the card's height */
        public bool InspectorOneRow { get; internal set; }
        public bool InspectorGlyphs { get; internal set; }
        public double InspectorButtonPadding { get; internal set; }
        public double InspectorButtonFontSize { get; internal set; }
        public double InspectorButtonSpacing { get; internal set; }
        public bool InspectorTwoLines { get; internal set; }
        public double InspectorHeight { get; internal set; }

        /* DIPs per key, and the keyboard canvas height that gives it */
        public double Unit { get; internal set; }
        public double KeyboardHeight { get; internal set; }
        /* The column does not fit the content height and scrolls */
        public bool Scroll { get; internal set; }

        /* The one-column search box's width and the open dropdown's height; 0 with the side list */
        public double SearchWidth { get; internal set; }
        public double DropdownHeight { get; internal set; }

        /* The selectors are the compact one-row form with the short Context texts */
        private bool _compactSelectors;
        /* The height the column's rows and gaps take */
        private double _usedHeight;

        private GHKeyBindingsPageLayout()
        {
        }

        /* Whether the Full keyboard at the whole content width would be under FullSizeMinimumUnit */
        public static bool IsCompactOnly(double contentWidth)
        {
            GHKeyboardGeometry full = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full);
            return (contentWidth - 2.0 * GHKeyboardViewLayout.ChassisInset) / full.Width < FullSizeMinimumUnit;
        }

        public static GHKeyBindingsPageLayout Compute(GHKeyBindingsPageLayoutInput input)
        {
            return Compute(input, DecideFromAllSizes);
        }

        /* The layout for the input: the form, then Fit of that form with the effective keyboard size, then the height
           left over to the hint's own line and the bar's second line. decideFromAllSizes checks the side list against
           every keyboard size, otherwise against the selected one only. */
        public static GHKeyBindingsPageLayout Compute(GHKeyBindingsPageLayoutInput input, bool decideFromAllSizes)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            bool compactOnly = IsCompactOnly(input.ContentWidth);
            GHKeyboardSize effective = compactOnly ? GHKeyboardSize.Compact : input.SelectedSize;
            bool side = false;
            if (!compactOnly)
            {
                bool keep = input.SidePanelShowing == true;
                double comfortable = keep ? KeepComfortableUnit : ComfortableUnit;
                double share = keep ? KeepSidePanelUnitShare : SidePanelUnitShare;
                GHKeyboardSize[] sizes = decideFromAllSizes
                    ? new GHKeyboardSize[] { GHKeyboardSize.Full, GHKeyboardSize.Tenkeyless, GHKeyboardSize.Compact }
                    : new GHKeyboardSize[] { input.SelectedSize };
                side = true;
                foreach (GHKeyboardSize size in sizes)
                {
                    GHKeyBindingsPageLayout beside = Fit(input, true, size);
                    GHKeyBindingsPageLayout alone = Fit(input, false, size);
                    bool scrollAllowed = alone.Scroll && beside.SelectorRows == 1;
                    if ((beside.Scroll && !scrollAllowed)
                        || beside.Unit < Math.Min(comfortable, share * alone.Unit))
                    {
                        side = false;
                        break;
                    }
                }
            }

            GHKeyBindingsPageLayout result = Fit(input, side, effective);
            result.CompactOnly = compactOnly;
            if (!result.Scroll)
            {
                double left = input.ContentHeight - result._usedHeight;
                double hintLine = SelectorRowGap + HintLineHeight;
                if (result.HintPlacement == GHKeyBindingsHintPlacement.Hidden && !result._compactSelectors
                    && !string.IsNullOrEmpty(input.HintText) && left >= hintLine)
                {
                    result.HintPlacement = GHKeyBindingsHintPlacement.OwnLine;
                    left -= hintLine;
                    result._usedHeight += hintLine;
                }
                if (input.InspectorSecondLineHeight > 0 && left >= input.InspectorSecondLineHeight)
                {
                    result.InspectorTwoLines = true;
                    result.InspectorHeight += input.InspectorSecondLineHeight;
                    result._usedHeight += input.InspectorSecondLineHeight;
                }
            }
            return result;
        }

        /* The keyboard column of one form with one keyboard size. The keyboard's unit is the smaller of what the
           column's width gives and what the height leaves after the other rows; when the height limits it, tight gaps,
           then the compact selectors, then hiding the legend raise it, and below MinimumUnit the column scrolls with
           its normal gaps and its legend, and beside the side list with the compact selectors. */
        public static GHKeyBindingsPageLayout Fit(GHKeyBindingsPageLayoutInput input, bool sidePanel,
            GHKeyboardSize size)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (input.Measure == null)
                throw new ArgumentException("The input has no Measure", nameof(input));

            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, size);
            double insets = 2.0 * GHKeyboardViewLayout.ChassisInset;
            double column = Math.Max(0, input.ContentWidth - (sidePanel ? SidePanelWidth + SidePanelGap : 0));
            double widthUnit = Math.Max(0, (column - insets) / geometry.Width);
            double search = sidePanel ? 0 : input.SearchBoxHeight;

            SelectorFit ordinary = FitSelectors(input, column, false);
            SelectorFit compact = FitSelectors(input, column, true);
            BarFit bar = FitBar(input, column, sidePanel);
            int[][] legendLines = FitLegend(input, column);
            bool hasLegend = legendLines.Length > 0;
            double legendHeight = hasLegend
                ? legendLines.Length * LegendLineHeight + (legendLines.Length - 1) * LegendLineGap
                : -1;

            double rowGap = DefaultRowGap;
            SelectorFit selectors = ordinary;
            bool showLegend = hasLegend;
            double unit = Math.Min(widthUnit,
                HeightUnit(input, geometry, search, selectors.Height, legendHeight, bar.Height, rowGap));
            bool scroll = column < MinimumColumnWidth;
            if (!scroll)
            {
                if (unit < ComfortableUnit && unit < widthUnit)
                {
                    rowGap = TightRowGap;
                    unit = Math.Min(widthUnit,
                        HeightUnit(input, geometry, search, selectors.Height, legendHeight, bar.Height, rowGap));
                    if (unit < ComfortableUnit && unit < widthUnit && compact.Height < ordinary.Height)
                    {
                        selectors = compact;
                        unit = Math.Min(widthUnit,
                            HeightUnit(input, geometry, search, selectors.Height, legendHeight, bar.Height, rowGap));
                    }
                }
                if (unit < LegibleUnit && unit < widthUnit && showLegend)
                {
                    showLegend = false;
                    unit = Math.Min(widthUnit,
                        HeightUnit(input, geometry, search, selectors.Height, -1, bar.Height, rowGap));
                }
                if (unit < MinimumUnit && unit < widthUnit)
                    scroll = true;
            }
            if (scroll)
            {
                rowGap = DefaultRowGap;
                selectors = sidePanel ? compact : ordinary;
                showLegend = hasLegend;
                double top = search > 0 ? search + rowGap : 0;
                double heightUnit = (input.ContentHeight - top - selectors.Height - rowGap - insets) / geometry.Height;
                unit = Math.Min(widthUnit, Math.Max(MinimumUnit, heightUnit));
            }

            GHKeyBindingsPageLayout layout = new GHKeyBindingsPageLayout();
            layout.SidePanel = sidePanel;
            layout.CompactOnly = false;
            layout.EffectiveSize = size;
            layout.ColumnWidth = column;

            layout.SelectorRows = selectors.Rows;
            layout.ShowCaptions = selectors.Captions;
            layout.SegmentPadding = RungPadding(selectors.Rung);
            layout.SegmentFontSize = RungFontSize(selectors.Rung);
            layout.ShortContext = selectors.ShortContext;
            layout.HintPlacement = selectors.Hint;
            layout._compactSelectors = selectors.Compact;

            layout.RowGap = rowGap;
            layout.ShowLegend = showLegend;
            layout.LegendLines = legendLines;

            layout.InspectorOneRow = bar.OneRow;
            layout.InspectorGlyphs = bar.Glyphs;
            layout.InspectorButtonPadding = RungPadding(bar.Rung);
            layout.InspectorButtonFontSize = RungFontSize(bar.Rung);
            layout.InspectorButtonSpacing = ButtonSpacingAt(bar.Rung);
            layout.InspectorTwoLines = false;
            layout.InspectorHeight = bar.Height;

            layout.Unit = unit;
            layout.KeyboardHeight = unit * geometry.Height + insets;
            layout.Scroll = scroll;
            layout._usedHeight = UsedHeight(search, selectors.Height, layout.KeyboardHeight,
                showLegend ? legendHeight : -1, bar.Height, rowGap);

            if (sidePanel)
            {
                layout.SearchWidth = 0;
                layout.DropdownHeight = 0;
            }
            else
            {
                layout.SearchWidth = Math.Min(input.ContentWidth, SearchMaxWidth);
                layout.DropdownHeight = Math.Max(0, Math.Min(DropdownMaxHeight,
                    input.ContentHeight - search - rowGap - DropdownTopMargin));
            }
            return layout;
        }

        /* The unit the height leaves for the keyboard; legend is -1 when the legend row is absent */
        private static double HeightUnit(GHKeyBindingsPageLayoutInput input, GHKeyboardGeometry geometry, double search,
            double selectors, double legend, double bar, double rowGap)
        {
            double others = UsedHeight(search, selectors, 0, legend, bar, rowGap);
            return (input.ContentHeight - others - 2.0 * GHKeyboardViewLayout.ChassisInset) / geometry.Height;
        }

        /* The rows' heights and the gaps between them: the search box when not 0, the selectors, the keyboard, the
           legend when not -1, and the bar */
        private static double UsedHeight(double search, double selectors, double keyboard, double legend, double bar,
            double rowGap)
        {
            int rows = 3;
            double sum = selectors + keyboard + bar;
            if (search > 0)
            {
                rows++;
                sum += search;
            }
            if (legend >= 0)
            {
                rows++;
                sum += legend;
            }
            return sum + (rows - 1) * rowGap;
        }

        /* The text padding and font size of a rung, by its index in SegmentRungs */
        public static double RungPadding(int rung)
        {
            return SegmentRungs[rung, 0];
        }

        public static double RungFontSize(int rung)
        {
            return SegmentRungs[rung, 1];
        }

        private static int RungCount
        {
            get { return SegmentRungs.GetLength(0); }
        }

        private static double ButtonSpacingAt(int rung)
        {
            return rung >= TightButtonSpacingRung ? TightButtonSpacing : ButtonSpacing;
        }

        private static double MeasureText(GHKeyBindingsPageLayoutInput input, string text, double fontSize, bool bold)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            return input.Measure(text, fontSize, bold);
        }

        /* A segmented control's width at a rung: each segment's bold text and twice the padding, a divider between
           segments and the outline; 0 for no segments */
        private static double SegmentedWidth(GHKeyBindingsPageLayoutInput input, IList<string> texts, int rung)
        {
            if (texts == null || texts.Count == 0)
                return 0;
            double padding = RungPadding(rung);
            double fontSize = RungFontSize(rung);
            double width = SegmentOutline + (texts.Count - 1) * SegmentDivider;
            foreach (string text in texts)
                width += MeasureText(input, text, fontSize, true) + 2 * padding;
            return width;
        }

        /* A row of buttons at a rung: each one's bold text, twice the padding, its outline and its glyph, and the
           spacing between them */
        private static double ButtonRowWidth(GHKeyBindingsPageLayoutInput input, IList<string> texts, int rung,
            double glyph)
        {
            if (texts == null || texts.Count == 0)
                return 0;
            double padding = RungPadding(rung);
            double fontSize = RungFontSize(rung);
            double width = (texts.Count - 1) * ButtonSpacingAt(rung);
            foreach (string text in texts)
                width += MeasureText(input, text, fontSize, true) + 2 * padding + ButtonOutline + glyph;
            return width;
        }

        private sealed class SelectorFit
        {
            public int Rows;
            public bool Captions;
            public int Rung;
            public bool ShortContext;
            public bool Compact;
            public GHKeyBindingsHintPlacement Hint;
            public double Height;
        }

        private static SelectorFit MakeSelectors(GHKeyBindingsPageLayoutInput input, int rows, bool captions, int rung,
            bool shortContext, bool compact, GHKeyBindingsHintPlacement hint)
        {
            SelectorFit fit = new SelectorFit();
            fit.Rows = rows;
            fit.Captions = captions;
            fit.Rung = rung;
            fit.ShortContext = shortContext;
            fit.Compact = compact;
            fit.Hint = hint;
            fit.Height = rows * input.ControlHeight + (rows - 1) * SelectorRowGap;
            return fit;
        }

        /* The Context and Modifier controls at a column width, first match wins: one row with captions and the full
           Context texts; when compact is asked, one row with the short Context texts; two rows, with captions and then
           without, Context taking its short texts where the full ones do not fit; else two rows at the last rung that
           overflow */
        private static SelectorFit FitSelectors(GHKeyBindingsPageLayoutInput input, double column, bool compact)
        {
            IList<string> full = input.ContextTexts;
            IList<string> shortTexts = input.ContextShortTexts != null && input.ContextShortTexts.Count > 0
                ? input.ContextShortTexts : full;
            double caption = input.CaptionWidth + CaptionGap;
            double hint = MeasureText(input, input.HintText, HintFontSize, false);
            bool hasHint = !string.IsNullOrEmpty(input.HintText);
            int r;

            for (r = 0; r < OneRowRungCount; r++)
            {
                double width = 2 * caption + SegmentedWidth(input, full, r) + SelectorGroupGap
                    + SegmentedWidth(input, input.LayerTexts, r);
                if (width <= column)
                {
                    bool beside = hasHint && width + HintGap + hint <= column;
                    return MakeSelectors(input, 1, true, r, false, false,
                        beside ? GHKeyBindingsHintPlacement.Beside : GHKeyBindingsHintPlacement.Hidden);
                }
            }

            if (compact)
            {
                int pass;
                for (pass = 0; pass < 2; pass++)
                {
                    bool captions = pass == 0;
                    for (r = 0; r < OneRowRungCount; r++)
                    {
                        double width = (captions ? 2 * caption : 0) + SegmentedWidth(input, shortTexts, r)
                            + SelectorGroupGap + SegmentedWidth(input, input.LayerTexts, r);
                        if (width <= column)
                            return MakeSelectors(input, 1, captions, r, true, true, GHKeyBindingsHintPlacement.Hidden);
                    }
                }
            }

            int twoRowPass;
            for (twoRowPass = 0; twoRowPass < 2; twoRowPass++)
            {
                bool captions = twoRowPass == 0;
                int rungs = captions ? ComfortableRungCount : RungCount;
                double captionWidth = captions ? caption : 0;
                for (r = 0; r < rungs; r++)
                {
                    double layer = captionWidth + SegmentedWidth(input, input.LayerTexts, r);
                    if (layer > column)
                        continue;
                    bool useShort = false;
                    if (captionWidth + SegmentedWidth(input, full, r) > column)
                    {
                        if (captionWidth + SegmentedWidth(input, shortTexts, r) > column)
                            continue;
                        useShort = true;
                    }
                    bool beside = hasHint && layer + HintGap + hint <= column;
                    return MakeSelectors(input, 2, captions, r, useShort, false,
                        beside ? GHKeyBindingsHintPlacement.Beside : GHKeyBindingsHintPlacement.Hidden);
                }
            }

            return MakeSelectors(input, 2, false, RungCount - 1, true, false, GHKeyBindingsHintPlacement.Hidden);
        }

        private sealed class BarFit
        {
            public bool OneRow;
            public bool Glyphs;
            public int Rung;
            public double Height;
        }

        private static BarFit MakeBar(GHKeyBindingsPageLayoutInput input, bool oneRow, bool glyphs, int rung)
        {
            BarFit fit = new BarFit();
            fit.OneRow = oneRow;
            fit.Glyphs = glyphs;
            fit.Rung = rung;
            fit.Height = oneRow ? input.InspectorOneRowHeight : input.InspectorTwoRowHeight;
            return fit;
        }

        /* The selection bar at a column width, first match wins: one row with glyphs at the first rung; one row without
           glyphs at the one-row rungs; the buttons under the text at the first rung at which they fit the card, or the
           last rung */
        private static BarFit FitBar(GHKeyBindingsPageLayoutInput input, double column, bool sidePanel)
        {
            IList<string> texts = sidePanel ? input.InspectorButtonTextsSidePanel : input.InspectorButtonTextsOneColumn;
            double inner = column - InspectorCardInset;
            double besideText = inner - InspectorTextButtonGap - input.InspectorMinTextWidth;
            int r;

            if (input.InspectorGlyphWidth > 0
                && ButtonRowWidth(input, texts, 0, input.InspectorGlyphWidth) <= besideText)
                return MakeBar(input, true, true, 0);
            for (r = 0; r < OneRowRungCount; r++)
            {
                if (ButtonRowWidth(input, texts, r, 0) <= besideText)
                    return MakeBar(input, true, false, r);
            }
            for (r = 0; r < RungCount; r++)
            {
                if (ButtonRowWidth(input, texts, r, 0) <= inner)
                    return MakeBar(input, false, false, r);
            }
            return MakeBar(input, false, false, RungCount - 1);
        }

        /* The legend's entries in greedy lines at a column width; an entry wider than the column takes a line alone */
        private static int[][] FitLegend(GHKeyBindingsPageLayoutInput input, double column)
        {
            List<int[]> lines = new List<int[]>();
            IList<string> texts = input.LegendTexts;
            if (texts == null)
                return lines.ToArray();
            List<int> line = new List<int>();
            double lineWidth = 0;
            int i;
            for (i = 0; i < texts.Count; i++)
            {
                double width = LegendSwatchWidth + LegendSwatchGap
                    + MeasureText(input, texts[i], LegendFontSize, false);
                if (line.Count > 0 && lineWidth + LegendEntryGap + width > column)
                {
                    lines.Add(line.ToArray());
                    line.Clear();
                }
                lineWidth = line.Count == 0 ? width : lineWidth + LegendEntryGap + width;
                line.Add(i);
            }
            if (line.Count > 0)
                lines.Add(line.ToArray());
            return lines.ToArray();
        }
    }
}
