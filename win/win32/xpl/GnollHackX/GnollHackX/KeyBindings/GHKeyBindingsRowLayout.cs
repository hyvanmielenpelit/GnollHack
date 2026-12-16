using System;
using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* What an action row of the Key Bindings page's lists is arranged from: its name, whether its keys differ from the
       defaults, its keys' texts, its width, the platform and a text measure */
    public sealed class GHKeyBindingsRowLayoutInput
    {
        public string Name { get; set; }
        /* The keys differ from the defaults: the name is bold and followed by ChangedMark */
        public bool IsChanged { get; set; }
        /* The keys' texts in order; null or empty for none */
        public IList<string> Keys { get; set; }
        /* 0 or less when the row's width is not known */
        public double RowWidth { get; set; }
        /* A touch platform: the row is at least TouchMinimumHeight high */
        public bool Touch { get; set; }

        /* The width of a text in DIPs at a font size, bold or regular; ChangedMark at DotFontSize is in DejaVu Sans
           Mono, every other text in Lato */
        public Func<string, double, bool, double> Measure { get; set; }
    }

    /* A chip of an action row: a key, "No key" or "+N" */
    public sealed class GHKeyBindingsRowChip
    {
        public string Text { get; internal set; }
        /* "No key" and "+N": caption text and a faint outline */
        public bool Muted { get; internal set; }
        /* The index of the chip's key in the input's keys; -1 for "No key" and "+N" */
        public int KeyIndex { get; internal set; }
        /* The chip's rectangle in the row, in DIPs */
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double Width { get; internal set; }
        public double Height { get; internal set; }
    }

    /* Where the parts of an action row go. The keys show as chips in one right-aligned line that never wraps, at most
       MaxChips and a "+N" chip for the rest. The chips share the name's line when the name, the gap and the chips fit
       the row, else they go to a line of their own under the name; when even that line is too narrow, fewer chips
       show and "+N" counts the rest. The name takes one line, or two where it is wider than the row, the second cut
       with an ellipsis where it is still too wide. A row whose width is not known keeps everything on one line. */
    public sealed class GHKeyBindingsRowLayout
    {
        public const int MaxChips = 4;
        /* Between the row's edges and its texts; the selected row's accent bar lies inside the left one */
        public const double SidePadding = 12;
        public const double VerticalPadding = 6;
        /* Between the name's lines and the chips' line under them */
        public const double LineSpacing = 4;
        public const double NameChipsGap = 12;
        public const double ChipSpacing = 6;
        public const double BarWidth = 3;
        public const double NameFontSize = 14;
        public const double DotFontSize = 9;
        public const double ChipFontSize = 12;
        /* A chip's text padding at each side, and its outline */
        public const double ChipHorizontalPadding = 6;
        public const double ChipOutline = 1;
        public const double ChipCornerRadius = 4;
        public const double NameLineHeight = 18;
        public const double ChipHeight = 20;
        public const double TouchMinimumHeight = 44;
        /* A chip takes taps this far around it */
        public const double ChipTapMargin = 3;
        /* The mark after a changed row's name */
        public const string ChangedMark = " ●";
        public const string NoKeyText = "No key";
        public const string Ellipsis = "…";

        private readonly List<string> _nameLines = new List<string>();
        private readonly List<GHKeyBindingsRowChip> _chips = new List<GHKeyBindingsRowChip>();

        /* The width the parts are placed in: the row's, or, where it is not known, the width they need on one line */
        public double Width { get; private set; }
        public double Height { get; private set; }
        /* The chips share the name's line */
        public bool ChipsBesideName { get; private set; }
        /* The name's lines, one or two; the last is followed by ChangedMark in a changed row, and is empty where the
           name fills the first line and only the mark is left */
        public IReadOnlyList<string> NameLines { get { return _nameLines; } }
        /* The top of the name's first line; its lines are NameLineHeight high and start at SidePadding */
        public double NameTop { get; private set; }
        /* The chips from left to right */
        public IReadOnlyList<GHKeyBindingsRowChip> Chips { get { return _chips; } }
        /* The keys shown as chips, and those "+N" counts */
        public int ShownKeys { get; private set; }
        public int HiddenKeys { get; private set; }

        private GHKeyBindingsRowLayout()
        {
        }

        public static GHKeyBindingsRowLayout Arrange(GHKeyBindingsRowLayoutInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (input.Measure == null)
                throw new ArgumentException("The input has no Measure", nameof(input));

            GHKeyBindingsRowLayout layout = new GHKeyBindingsRowLayout();
            string name = input.Name ?? "";
            int count = input.Keys != null ? input.Keys.Count : 0;
            bool widthKnown = input.RowWidth > 0;
            double available = widthKnown ? Math.Max(1, input.RowWidth - 2 * SidePadding) : double.PositiveInfinity;

            int shown = count > MaxChips ? MaxChips : count;
            double chipsWidth = ChipsWidth(input, count, shown);
            while (shown > 1 && chipsWidth > available)
            {
                shown--;
                chipsWidth = ChipsWidth(input, count, shown);
            }
            double markWidth = input.IsChanged ? input.Measure(ChangedMark, DotFontSize, false) : 0;
            double nameWidth = input.Measure(name, NameFontSize, input.IsChanged) + markWidth;
            bool beside = nameWidth + NameChipsGap + chipsWidth <= available;
            layout.ChipsBesideName = beside;
            layout.ShownKeys = shown;
            layout.HiddenKeys = count - shown;
            layout.Width = widthKnown ? input.RowWidth : 2 * SidePadding + nameWidth + NameChipsGap + chipsWidth;

            if (beside || nameWidth <= available)
                layout._nameLines.Add(name);
            else
                WrapName(input, name, markWidth, available, layout._nameLines);

            int lines = layout._nameLines.Count;
            double content = beside ? Math.Max(NameLineHeight, ChipHeight)
                : lines * NameLineHeight + LineSpacing + ChipHeight;
            double height = content + 2 * VerticalPadding;
            if (input.Touch)
                height = Math.Max(TouchMinimumHeight, height);
            layout.Height = height;
            double top = (height - content) / 2;
            double chipsTop;
            if (beside)
            {
                layout.NameTop = top + (content - NameLineHeight) / 2;
                chipsTop = top + (content - ChipHeight) / 2;
            }
            else
            {
                layout.NameTop = top;
                chipsTop = top + lines * NameLineHeight + LineSpacing;
            }

            /* Right-aligned, but never starting left of the side padding */
            double x = Math.Max(SidePadding, layout.Width - SidePadding - chipsWidth);
            int i;
            for (i = 0; i <= MaxChips; i++)
            {
                string text = ChipText(input, count, i, shown);
                if (text == null)
                    continue;
                GHKeyBindingsRowChip chip = new GHKeyBindingsRowChip();
                chip.Text = text;
                chip.Muted = count == 0 || i >= shown;
                chip.KeyIndex = chip.Muted ? -1 : i;
                chip.X = x;
                chip.Y = chipsTop;
                chip.Width = ChipWidth(input, text);
                chip.Height = ChipHeight;
                layout._chips.Add(chip);
                x += chip.Width + ChipSpacing;
            }
            return layout;
        }

        /* The key index of the chip at a point of the row, within ChipTapMargin around it; -1 elsewhere and on "No key"
           and "+N" */
        public int ChipAt(double x, double y)
        {
            int i;
            for (i = 0; i < _chips.Count; i++)
            {
                GHKeyBindingsRowChip chip = _chips[i];
                if (chip.KeyIndex < 0)
                    continue;
                if (x >= chip.X - ChipTapMargin && x < chip.X + chip.Width + ChipTapMargin
                    && y >= chip.Y - ChipTapMargin && y < chip.Y + chip.Height + ChipTapMargin)
                    return chip.KeyIndex;
            }
            return -1;
        }

        /* The text of chip slot i when shown keys are listed: the keys, then "+N" for the rest; "No key" alone */
        private static string ChipText(GHKeyBindingsRowLayoutInput input, int count, int i, int shown)
        {
            if (count == 0)
                return i == 0 ? NoKeyText : null;
            if (i < shown)
                return input.Keys[i] ?? "";
            if (i == shown && count > shown)
                return "+" + (count - shown).ToString(CultureInfo.InvariantCulture);
            return null;
        }

        /* A chip's width: its text, the padding and the outline at both sides */
        private static double ChipWidth(GHKeyBindingsRowLayoutInput input, string text)
        {
            return input.Measure(text, ChipFontSize, false) + 2 * ChipHorizontalPadding + 2 * ChipOutline;
        }

        /* The width of the chips' line with shown keys and the "+N" chip, with the spacing between them, rounded up */
        private static double ChipsWidth(GHKeyBindingsRowLayoutInput input, int count, int shown)
        {
            double width = 0;
            int chips = 0;
            int i;
            for (i = 0; i <= MaxChips; i++)
            {
                string text = ChipText(input, count, i, shown);
                if (text == null)
                    continue;
                width += ChipWidth(input, text);
                chips++;
            }
            if (chips > 1)
                width += (chips - 1) * ChipSpacing;
            return Math.Ceiling(width);
        }

        /* A name wider than the row in two lines: the first ends after the most words that fit, the second takes the
           rest and the mark, cut with an ellipsis where they do not fit. A name that fits without the mark stays whole,
           and the mark has the second line alone. */
        private static void WrapName(GHKeyBindingsRowLayoutInput input, string name, double markWidth, double available,
            List<string> lines)
        {
            bool bold = input.IsChanged;
            if (input.Measure(name, NameFontSize, bold) <= available)
            {
                lines.Add(name);
                lines.Add("");
                return;
            }
            int end = FirstLineEnd(input, name, available);
            lines.Add(name.Substring(0, end).TrimEnd());
            string rest = name.Substring(end).TrimStart();
            if (rest.Length == 0)
                return;
            if (input.Measure(rest, NameFontSize, bold) + markWidth <= available)
            {
                lines.Add(rest);
                return;
            }
            int n;
            for (n = rest.Length - 1; n > 0; n--)
            {
                string cut = rest.Substring(0, n).TrimEnd() + Ellipsis;
                if (input.Measure(cut, NameFontSize, bold) + markWidth <= available)
                {
                    lines.Add(cut);
                    return;
                }
            }
            lines.Add(Ellipsis);
        }

        /* The end of the first line of a name wider than the line: after the most words that fit; where not even the
           first word fits, after the most characters that fit, at least one */
        private static int FirstLineEnd(GHKeyBindingsRowLayoutInput input, string name, double available)
        {
            bool bold = input.IsChanged;
            int best = 0;
            int start = 0;
            while (start <= name.Length)
            {
                int space = name.IndexOf(' ', start);
                int wordEnd = space < 0 ? name.Length : space;
                if (wordEnd > 0)
                {
                    if (input.Measure(name.Substring(0, wordEnd), NameFontSize, bold) > available)
                        break;
                    best = wordEnd;
                }
                if (space < 0)
                    break;
                start = space + 1;
            }
            if (best > 0 || name.Length == 0)
                return best;
            int n;
            for (n = name.Length - 1; n > 1; n--)
            {
                if (input.Measure(name.Substring(0, n), NameFontSize, bold) <= available)
                    return n;
            }
            return 1;
        }
    }
}
