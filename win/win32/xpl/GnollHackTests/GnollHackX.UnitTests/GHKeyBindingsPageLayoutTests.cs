using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;
using PageLayout = GnollHackX.GHKeyBindingsPageLayout;

namespace GnollHackX.UnitTests
{
    /* Covers the Key Bindings page's layout calculator with a fixed-width fake measure: across a sweep of content sizes
       the rows fit the height unless the column scrolls, the unit and the keyboard height agree, the selectors, the
       bar's buttons and the legend lines fit the column; the side list does not depend on the selected keyboard size
       and switches once when the width is dragged; the content width decides CompactOnly; the levers act in order
       when the height is short; a short, wide area keeps the side list, and lowering the height shows it at most once;
       a wide area gets the full selectors and bar. Each test runs with the selection bar of one-line text and with the
       bar with glyphs. */
    public class GHKeyBindingsPageLayoutTests
    {
        private readonly ITestOutputHelper _output;

        public GHKeyBindingsPageLayoutTests(ITestOutputHelper output)
        {
            _output = output;
        }

        /* 0.55 x the font size per character, 0.6 in bold */
        private static double Measure(string text, double size, bool bold)
        {
            return string.IsNullOrEmpty(text) ? 0 : text.Length * size * (bold ? 0.6 : 0.55);
        }

        private static readonly string[] ContextTexts =
        {
            "While playing", "Choosing a location", "Choosing a direction",
        };
        private static readonly string[] ContextShortTexts = { "Playing", "Location", "Direction" };
        private static readonly string[] LayerTexts = { "None", "Shift", "Ctrl", "Ctrl+Shift", "Alt", "Alt+Shift" };
        private static readonly string[] LegendTexts =
        {
            "Movement", "Combat", "Items", "Magic", "Information", "Interface", "Free", "Changed", "Reserved",
        };
        private static readonly string[] SidePanelButtons = { "Add", "Replace", "Remove", "Default" };
        private static readonly string[] OneColumnButtons = { "Add", "Replace", "Remove", "Default", "Show" };
        private const string HintText = "Hold a modifier to see its keys";
        private const double CaptionWidth = 72;
        private const double ControlHeight = 36;
        private const double SearchBoxHeight = 36;
        private const double MinTextWidth = 380;

        /* The selection bar's height with the buttons beside the text and under it, its second line and its glyph
           width: the bar with an optional second text line, and the one-line bar with glyphs */
        public static IEnumerable<object[]> BarSets()
        {
            yield return new object[] { 94.0, 138.0, 18.0, 0.0 };
            yield return new object[] { 58.0, 94.0, 0.0, 22.0 };
        }

        private static GHKeyBindingsPageLayoutInput Input(double width, double height, GHKeyboardSize size,
            bool? sidePanel, double oneRow, double twoRow, double secondLine, double glyph)
        {
            GHKeyBindingsPageLayoutInput input = new GHKeyBindingsPageLayoutInput();
            input.ContentWidth = width;
            input.ContentHeight = height;
            input.ControlHeight = ControlHeight;
            input.SearchBoxHeight = SearchBoxHeight;
            input.SelectedSize = size;
            input.SidePanelShowing = sidePanel;
            input.ContextTexts = ContextTexts;
            input.ContextShortTexts = ContextShortTexts;
            input.LayerTexts = LayerTexts;
            input.CaptionWidth = CaptionWidth;
            input.HintText = HintText;
            input.LegendTexts = LegendTexts;
            input.InspectorButtonTextsSidePanel = SidePanelButtons;
            input.InspectorButtonTextsOneColumn = OneColumnButtons;
            input.InspectorOneRowHeight = oneRow;
            input.InspectorTwoRowHeight = twoRow;
            input.InspectorSecondLineHeight = secondLine;
            input.InspectorMinTextWidth = MinTextWidth;
            input.InspectorGlyphWidth = glyph;
            input.Measure = Measure;
            return input;
        }

        private static double SegmentedWidth(IList<string> texts, double padding, double fontSize)
        {
            double width = PageLayout.SegmentOutline + (texts.Count - 1) * PageLayout.SegmentDivider;
            foreach (string text in texts)
                width += Measure(text, fontSize, true) + 2 * padding;
            return width;
        }

        private static double ButtonRowWidth(IList<string> texts, double padding, double fontSize, double spacing,
            double glyph)
        {
            double width = (texts.Count - 1) * spacing;
            foreach (string text in texts)
                width += Measure(text, fontSize, true) + 2 * padding + PageLayout.ButtonOutline + glyph;
            return width;
        }

        private static double LegendEntryWidth(int index)
        {
            return PageLayout.LegendSwatchWidth + PageLayout.LegendSwatchGap
                + Measure(LegendTexts[index], PageLayout.LegendFontSize, false);
        }

        private static bool IsLastRung(double padding, double fontSize)
        {
            int last = PageLayout.SegmentRungs.GetLength(0) - 1;
            return padding == PageLayout.SegmentRungs[last, 0] && fontSize == PageLayout.SegmentRungs[last, 1];
        }

        private static void CheckInvariants(GHKeyBindingsPageLayoutInput input, PageLayout layout, string at)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, layout.EffectiveSize);
            double insets = 2.0 * GHKeyboardViewLayout.ChassisInset;
            double column = layout.ColumnWidth;
            double widthUnit = (column - insets) / geometry.Width;

            /* The unit and the keyboard height */
            Assert.True(layout.Unit >= PageLayout.MinimumUnit - 1e-6 || Math.Abs(layout.Unit - widthUnit) < 1e-6,
                at + ": unit " + layout.Unit + " is below the minimum and not the width's unit " + widthUnit);
            Assert.True(Math.Abs(layout.KeyboardHeight - (layout.Unit * geometry.Height + insets)) < 0.01,
                at + ": keyboard height");
            float fitted = GHKeyboardViewLayout.FittedUnit(geometry, (float)column, (float)layout.KeyboardHeight);
            Assert.True(Math.Abs(fitted - layout.Unit) < 0.01,
                at + ": FittedUnit " + fitted + " against " + layout.Unit);

            /* The bar's height */
            double bar = (layout.InspectorOneRow ? input.InspectorOneRowHeight : input.InspectorTwoRowHeight)
                + (layout.InspectorTwoLines ? input.InspectorSecondLineHeight : 0);
            Assert.True(Math.Abs(layout.InspectorHeight - bar) < 1e-6, at + ": bar height");
            if (layout.InspectorTwoLines)
                Assert.True(input.InspectorSecondLineHeight > 0, at + ": a second line the input does not give");

            /* The rows fit the height unless the column scrolls */
            if (!layout.Scroll)
            {
                double sum = 0;
                int rows = 0;
                if (!layout.SidePanel)
                {
                    sum += input.SearchBoxHeight;
                    rows++;
                }
                double selectors = layout.SelectorRows * input.ControlHeight
                    + (layout.SelectorRows - 1) * PageLayout.SelectorRowGap;
                if (layout.HintPlacement == GHKeyBindingsHintPlacement.OwnLine)
                    selectors += PageLayout.SelectorRowGap + PageLayout.HintLineHeight;
                sum += selectors + layout.KeyboardHeight + layout.InspectorHeight;
                rows += 3;
                if (layout.ShowLegend)
                {
                    int lines = layout.LegendLines.Length;
                    sum += lines * PageLayout.LegendLineHeight + (lines - 1) * PageLayout.LegendLineGap;
                    rows++;
                }
                sum += (rows - 1) * layout.RowGap;
                Assert.True(sum <= input.ContentHeight + 0.01, at + ": the rows take " + sum);
            }

            /* The selectors fit the column unless the last rung is in use */
            if (!IsLastRung(layout.SegmentPadding, layout.SegmentFontSize))
            {
                IList<string> context = layout.ShortContext ? ContextShortTexts : ContextTexts;
                double caption = layout.ShowCaptions ? input.CaptionWidth + PageLayout.CaptionGap : 0;
                double contextWidth = caption + SegmentedWidth(context, layout.SegmentPadding, layout.SegmentFontSize);
                double layerWidth = caption + SegmentedWidth(LayerTexts, layout.SegmentPadding, layout.SegmentFontSize);
                double hint = layout.HintPlacement == GHKeyBindingsHintPlacement.Beside
                    ? PageLayout.HintGap + Measure(HintText, PageLayout.HintFontSize, false)
                    : 0;
                if (layout.SelectorRows == 1)
                {
                    double width = contextWidth + PageLayout.SelectorGroupGap + layerWidth + hint;
                    Assert.True(width <= column + 0.01, at + ": one selector row takes " + width + " of " + column);
                }
                else
                {
                    Assert.True(contextWidth <= column + 0.01,
                        at + ": Context takes " + contextWidth + " of " + column);
                    Assert.True(layerWidth + hint <= column + 0.01,
                        at + ": Modifier takes " + (layerWidth + hint) + " of " + column);
                }
            }

            /* The bar's buttons fit the card unless the last rung is in use */
            IList<string> buttons = layout.SidePanel ? SidePanelButtons : OneColumnButtons;
            double inner = column - PageLayout.InspectorCardInset;
            double buttonsWidth = ButtonRowWidth(buttons, layout.InspectorButtonPadding, layout.InspectorButtonFontSize,
                layout.InspectorButtonSpacing, layout.InspectorGlyphs ? input.InspectorGlyphWidth : 0);
            if (layout.InspectorGlyphs)
                Assert.True(input.InspectorGlyphWidth > 0 && layout.InspectorOneRow, at + ": glyphs");
            if (layout.InspectorOneRow)
            {
                double textWidth = inner - PageLayout.InspectorTextButtonGap - buttonsWidth;
                Assert.True(textWidth >= input.InspectorMinTextWidth - 0.01,
                    at + ": the bar's text is too narrow beside " + buttonsWidth);
            }
            else if (!IsLastRung(layout.InspectorButtonPadding, layout.InspectorButtonFontSize))
            {
                Assert.True(buttonsWidth <= inner + 0.01,
                    at + ": the bar's buttons take " + buttonsWidth + " of " + inner);
            }

            /* Every legend entry is on exactly one line, and every line of more than one entry fits */
            int[] seen = new int[LegendTexts.Length];
            foreach (int[] line in layout.LegendLines)
            {
                Assert.True(line.Length > 0, at + ": an empty legend line");
                double lineWidth = 0;
                int i;
                for (i = 0; i < line.Length; i++)
                {
                    seen[line[i]]++;
                    lineWidth += (i > 0 ? PageLayout.LegendEntryGap : 0) + LegendEntryWidth(line[i]);
                }
                Assert.True(line.Length == 1 || lineWidth <= column + 0.01,
                    at + ": a legend line takes " + lineWidth + " of " + column);
            }
            foreach (int count in seen)
                Assert.Equal(1, count);
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void SweptSizesFit(double oneRow, double twoRow, double secondLine, double glyph)
        {
            double w;
            double h;
            for (w = 280; w <= 1900; w += 30)
            {
                for (h = 100; h <= 1100; h += 25)
                {
                    GHKeyBindingsPageLayoutInput input = Input(w, h, GHKeyboardSize.Full, null, oneRow, twoRow,
                        secondLine, glyph);
                    PageLayout layout = PageLayout.Compute(input);
                    CheckInvariants(input, layout, w + " x " + h);
                }
            }
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void SidePanelDoesNotDependOnTheSelectedSize(double oneRow, double twoRow, double secondLine,
            double glyph)
        {
            double w;
            double h;
            for (w = 280; w <= 1900; w += 30)
            {
                for (h = 100; h <= 1100; h += 25)
                {
                    bool full = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Full, null, oneRow, twoRow, secondLine, glyph)).SidePanel;
                    bool tenkeyless = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Tenkeyless, null, oneRow, twoRow, secondLine, glyph)).SidePanel;
                    bool compact = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Compact, null, oneRow, twoRow, secondLine, glyph)).SidePanel;
                    Assert.True(full == tenkeyless && full == compact, w + " x " + h);
                }
            }
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void SidePanelDependsOnTheSelectedSizeWhenDecidedFromItAlone(double oneRow, double twoRow,
            double secondLine, double glyph)
        {
            /* Beside the list, Compact gets about 48 DIP per key here and Full about 32 */
            const double width = 1150;
            const double height = 1000;
            GHKeyBindingsPageLayoutInput full = Input(width, height, GHKeyboardSize.Full, null, oneRow, twoRow,
                secondLine, glyph);
            GHKeyBindingsPageLayoutInput compact = Input(width, height, GHKeyboardSize.Compact, null, oneRow, twoRow,
                secondLine, glyph);

            Assert.False(PageLayout.Compute(full, false).SidePanel);
            Assert.True(PageLayout.Compute(compact, false).SidePanel);
            Assert.False(PageLayout.Compute(full, true).SidePanel);
            Assert.False(PageLayout.Compute(compact, true).SidePanel);
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void DraggingTheWidthSwitchesTheSidePanelOnce(double oneRow, double twoRow, double secondLine,
            double glyph)
        {
            double h;
            for (h = 600; h <= 1200; h += 100)
            {
                bool? current = null;
                int on = 0;
                int off = 0;
                double w;
                for (w = 700; w <= 2000; w += 10)
                {
                    PageLayout layout = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Full, current, oneRow, twoRow, secondLine, glyph));
                    if (current == null)
                    {
                        Assert.False(layout.SidePanel, "a side list at " + w + " x " + h);
                    }
                    else if (current.Value != layout.SidePanel)
                    {
                        if (layout.SidePanel)
                            on++;
                        else
                            off++;
                    }
                    current = layout.SidePanel;
                }
                Assert.True(on == 1 && off == 0, "widening at " + h + ": on " + on + ", off " + off);

                on = 0;
                off = 0;
                for (w = 2000; w >= 700; w -= 10)
                {
                    PageLayout layout = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Full, current, oneRow, twoRow, secondLine, glyph));
                    if (current.Value != layout.SidePanel)
                    {
                        if (layout.SidePanel)
                            on++;
                        else
                            off++;
                    }
                    current = layout.SidePanel;
                }
                Assert.True(on == 0 && off == 1, "narrowing at " + h + ": on " + on + ", off " + off);
            }
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void CompactOnlyBelowTheFullKeyboardsMinimum(double oneRow, double twoRow, double secondLine,
            double glyph)
        {
            double[] narrow = { 300, 600, 686 };
            double[] wide = { 687, 700, 1200, 1900 };
            GHKeyboardSize[] sizes = { GHKeyboardSize.Full, GHKeyboardSize.Tenkeyless, GHKeyboardSize.Compact };
            foreach (GHKeyboardSize size in sizes)
            {
                foreach (double w in narrow)
                {
                    PageLayout layout = PageLayout.Compute(
                        Input(w, 800, size, null, oneRow, twoRow, secondLine, glyph));
                    Assert.True(layout.CompactOnly, "CompactOnly at " + w);
                    Assert.False(layout.SidePanel);
                    Assert.Equal(GHKeyboardSize.Compact, layout.EffectiveSize);
                }
                foreach (double w in wide)
                {
                    PageLayout layout = PageLayout.Compute(
                        Input(w, 800, size, null, oneRow, twoRow, secondLine, glyph));
                    Assert.False(layout.CompactOnly, "CompactOnly at " + w);
                    Assert.Equal(size, layout.EffectiveSize);
                }
            }
        }

        /* 0: as is; 1: tight gaps; 2: and the compact selectors; 3: and no legend; 4: scrolling */
        private static int LeverStage(PageLayout layout)
        {
            if (layout.Scroll)
                return 4;
            if (!layout.ShowLegend)
                return 3;
            if (layout.SelectorRows == 1 && layout.ShortContext)
                return 2;
            if (layout.RowGap == PageLayout.TightRowGap)
                return 1;
            return 0;
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void LeversActInOrder(double oneRow, double twoRow, double secondLine, double glyph)
        {
            /* At this width the full selectors take two rows and the short ones fit on one */
            const double width = 900;
            int previous = 0;
            bool[] seen = new bool[5];
            double h;
            for (h = 800; h >= 200; h -= 1)
            {
                GHKeyBindingsPageLayoutInput input = Input(width, h, GHKeyboardSize.Compact, null, oneRow, twoRow,
                    secondLine, glyph);
                PageLayout layout = PageLayout.Fit(input, false, GHKeyboardSize.Compact);
                int stage = LeverStage(layout);
                Assert.True(stage >= previous, "stage " + stage + " after " + previous + " at a height of " + h);
                if (stage >= 1 && stage <= 3)
                    Assert.Equal(PageLayout.TightRowGap, layout.RowGap);
                if (stage == 3)
                    Assert.True(layout.SelectorRows == 1 && layout.ShortContext,
                        "compact selectors without the legend");
                if (stage == 4)
                {
                    Assert.Equal(PageLayout.DefaultRowGap, layout.RowGap);
                    Assert.True(layout.ShowLegend, "the legend while scrolling");
                    Assert.False(layout.SelectorRows == 1 && layout.ShortContext, "compact selectors while scrolling");
                }
                seen[stage] = true;
                previous = stage;
            }
            int s;
            for (s = 0; s < seen.Length; s++)
                Assert.True(seen[s], "stage " + s + " never seen");
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void NarrowTallAreaKeepsItsLegendAndGaps(double oneRow, double twoRow, double secondLine, double glyph)
        {
            PageLayout layout = PageLayout.Compute(
                Input(400, 1100, GHKeyboardSize.Full, null, oneRow, twoRow, secondLine, glyph));
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, layout.EffectiveSize);
            double widthUnit = (layout.ColumnWidth - 2.0 * GHKeyboardViewLayout.ChassisInset) / geometry.Width;

            Assert.False(layout.Scroll);
            Assert.True(layout.Unit < PageLayout.ComfortableUnit, "a small keyboard");
            Assert.True(Math.Abs(layout.Unit - widthUnit) < 1e-6, "the width limits the keyboard");
            Assert.True(layout.ShowLegend, "the legend");
            Assert.Equal(PageLayout.DefaultRowGap, layout.RowGap);
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void WideAreaGetsTheFullSelectorsAndBar(double oneRow, double twoRow, double secondLine, double glyph)
        {
            PageLayout layout = PageLayout.Compute(
                Input(1900, 1100, GHKeyboardSize.Full, null, oneRow, twoRow, secondLine, glyph));

            Assert.Equal(1, layout.SelectorRows);
            Assert.True(layout.ShowCaptions, "captions");
            Assert.False(layout.ShortContext);
            Assert.Equal(GHKeyBindingsHintPlacement.Beside, layout.HintPlacement);
            Assert.True(layout.InspectorOneRow, "the bar on one row");
            Assert.Equal(glyph > 0, layout.InspectorGlyphs);
            Assert.Equal(secondLine > 0, layout.InspectorTwoLines);
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void ShortWideAreaKeepsTheSidePanel(double oneRow, double twoRow, double secondLine, double glyph)
        {
            const double width = 1432;
            const double height = 220;
            bool?[] showing = { null, false, true };
            foreach (bool? side in showing)
            {
                GHKeyBindingsPageLayoutInput input = Input(width, height, GHKeyboardSize.Full, side, oneRow, twoRow,
                    secondLine, glyph);
                PageLayout layout = PageLayout.Compute(input);

                Assert.True(PageLayout.Fit(input, false, GHKeyboardSize.Full).Scroll, "the one-column form scrolls");
                Assert.True(layout.SidePanel, "the side list");
                Assert.True(layout.Scroll, "the column beside it scrolls");
                Assert.Equal(1, layout.SelectorRows);
                Assert.True(ControlHeight + layout.RowGap + layout.KeyboardHeight <= height + 0.01,
                    "the selectors and the whole keyboard fit the height");
            }
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void ShortAreaWithoutRoomForOneSelectorRowHasOneColumn(double oneRow, double twoRow, double secondLine,
            double glyph)
        {
            GHKeyBindingsPageLayoutInput input = Input(950, 220, GHKeyboardSize.Full, null, oneRow, twoRow, secondLine,
                glyph);

            Assert.Equal(2, PageLayout.Fit(input, true, GHKeyboardSize.Full).SelectorRows);
            Assert.False(PageLayout.Compute(input).SidePanel);
        }

        [Theory]
        [MemberData(nameof(BarSets))]
        public void LoweringTheHeightShowsTheSidePanelAtMostOnce(double oneRow, double twoRow, double secondLine,
            double glyph)
        {
            double w;
            for (w = 700; w <= 1900; w += 20)
            {
                bool? current = null;
                int on = 0;
                int off = 0;
                double h;
                for (h = 1100; h >= 100; h -= 4)
                {
                    PageLayout layout = PageLayout.Compute(
                        Input(w, h, GHKeyboardSize.Full, current, oneRow, twoRow, secondLine, glyph));
                    if (layout.SidePanel && current != true)
                        on++;
                    else if (!layout.SidePanel && current == true)
                        off++;
                    current = layout.SidePanel;
                }
                Assert.True(on <= 1, "at a width of " + w + ": on " + on + ", off " + off);
                if (w >= 1200)
                    Assert.True(on == 1 && off == 0, "at a width of " + w + ": on " + on + ", off " + off);
            }
        }

        /* The page's margins, top area and footer, roughly, for the content sizes behind the page sizes printed */
        private const double PageChromeWidth = 48;
        private const double PageChromeHeight = 150;

        [Theory]
        [MemberData(nameof(BarSets))]
        public void PrintsTheLayoutForCommonPageSizes(double oneRow, double twoRow, double secondLine, double glyph)
        {
            double[,] pages =
            {
                { 1920, 1010 }, { 1536, 810 }, { 1440, 860 }, { 1366, 728 }, { 1280, 1000 }, { 1280, 800 },
                { 1280, 680 }, { 1100, 1000 }, { 1024, 768 }, { 900, 900 }, { 800, 600 }, { 439, 843 },
                { 412, 870 }, { 360, 760 }, { 640, 360 },
            };
            GHKeyboardSize[] sizes = { GHKeyboardSize.Full, GHKeyboardSize.Compact };
            _output.WriteLine("Bar " + oneRow + "/" + twoRow + ", second line " + secondLine + ", glyph " + glyph);
            int i;
            for (i = 0; i < pages.GetLength(0); i++)
            {
                double w = pages[i, 0] - PageChromeWidth;
                double h = pages[i, 1] - PageChromeHeight;
                string line = pages[i, 0] + " x " + pages[i, 1] + " (content " + w + " x " + h + "):";
                foreach (GHKeyboardSize size in sizes)
                {
                    PageLayout layout = PageLayout.Compute(Input(w, h, size, null, oneRow, twoRow, secondLine, glyph));
                    line += " " + size + " " + (layout.SidePanel ? "side list" : "one column")
                        + (layout.CompactOnly ? ", compact only" : "") + ", unit " + layout.Unit.ToString("0.0")
                        + (layout.Scroll ? ", scrolls" : "") + ";";
                }
                _output.WriteLine(line);
            }
        }
    }
}
