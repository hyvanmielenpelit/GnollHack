using System;
using System.Collections.Generic;
using Xunit;
using RowLayout = GnollHackX.GHKeyBindingsRowLayout;

namespace GnollHackX.UnitTests
{
    /* Covers the arrangement of the Key Bindings page's action rows with a fake measure of whole DIPs: across a sweep
       of row widths every part lies inside the row, the chips keep their order without overlapping and "+N" counts the
       rest, the chips share the name's line exactly where they fit, and the heights follow the lines; the reported
       cases give their positions, a name of two lines and one cut with an ellipsis, no keys, one very long key, an
       unknown width, and the taps inside, between and beside the chips. */
    public class GHKeyBindingsRowLayoutTests
    {
        /* Half the font size per character, one more in bold: Lato 14 is 7 and 8, Lato 12 is 6, the mark is 9 */
        private static double Measure(string text, double size, bool bold)
        {
            return string.IsNullOrEmpty(text) ? 0 : text.Length * (size / 2 + (bold ? 1 : 0));
        }

        private static GHKeyBindingsRowLayoutInput Input(string name, bool changed, string[] keys, double rowWidth,
            bool touch)
        {
            GHKeyBindingsRowLayoutInput input = new GHKeyBindingsRowLayoutInput();
            input.Name = name;
            input.IsChanged = changed;
            input.Keys = keys;
            input.RowWidth = rowWidth;
            input.Touch = touch;
            input.Measure = Measure;
            return input;
        }

        private static RowLayout Arrange(string name, bool changed, string[] keys, double rowWidth, bool touch)
        {
            return RowLayout.Arrange(Input(name, changed, keys, rowWidth, touch));
        }

        private static readonly string[] Names =
        {
            "Move north", "Move far north-east", "Search", "Zap a wand", "Open a container on the floor",
            "Describe what is on this square",
        };

        private static readonly string[][] KeyLists =
        {
            new string[] { "8", "Up", "Num 8", "Ctrl+Num 8", "Ctrl+Up" },
            new string[] { "Alt+9", "U", "u" },
            new string[] { "Shift+Num 1", "Shift+Down-Left", "a", "b", "c", "d", "e", "f" },
            new string[] { "s" },
            new string[] { "Alt+o", "Ctrl+o" },
            new string[0],
            new string[] { ":", "(internal)" },
            new string[] { "Alt+m", "F3", "Ctrl+F3", "Ctrl+Shift+F3" },
        };

        private static void AssertChip(GHKeyBindingsRowChip chip, string text, int keyIndex, double x, double y,
            double width)
        {
            Assert.Equal(text, chip.Text);
            Assert.Equal(keyIndex, chip.KeyIndex);
            Assert.Equal(keyIndex < 0, chip.Muted);
            Assert.Equal(x, chip.X, 6);
            Assert.Equal(y, chip.Y, 6);
            Assert.Equal(width, chip.Width, 6);
            Assert.Equal(RowLayout.ChipHeight, chip.Height, 6);
        }

        [Fact]
        public void EveryRowFitsAndKeepsItsOrder()
        {
            double w;
            for (w = 220; w <= 600; w += 10)
            {
                foreach (string name in Names)
                {
                    foreach (string[] keys in KeyLists)
                    {
                        foreach (bool changed in new bool[] { false, true })
                        {
                            foreach (bool touch in new bool[] { false, true })
                            {
                                string at = w + " \"" + name + "\" " + keys.Length + " keys"
                                    + (changed ? " changed" : "") + (touch ? " touch" : " desktop");
                                CheckRow(Arrange(name, changed, keys, w, touch), name, changed, keys, w, touch, at);
                            }
                        }
                    }
                }
            }
        }

        private static void CheckRow(RowLayout layout, string name, bool changed, string[] keys, double w, bool touch,
            string at)
        {
            double available = w - 2 * RowLayout.SidePadding;
            Assert.Equal(w, layout.Width, 6);
            IReadOnlyList<GHKeyBindingsRowChip> chips = layout.Chips;
            Assert.True(chips.Count >= 1, at + ": no chip");

            /* The keys in order, then "+N" for the rest; "No key" alone */
            if (keys.Length == 0)
            {
                Assert.Single(chips);
                Assert.Equal(RowLayout.NoKeyText, chips[0].Text);
                Assert.Equal(-1, chips[0].KeyIndex);
            }
            else
            {
                Assert.True(layout.ShownKeys >= 1 && layout.ShownKeys <= RowLayout.MaxChips, at + ": shown keys");
                Assert.Equal(keys.Length, layout.ShownKeys + layout.HiddenKeys);
                int i;
                for (i = 0; i < layout.ShownKeys; i++)
                {
                    Assert.Equal(keys[i], chips[i].Text);
                    Assert.Equal(i, chips[i].KeyIndex);
                }
                if (layout.HiddenKeys > 0)
                {
                    Assert.Equal(layout.ShownKeys + 1, chips.Count);
                    Assert.Equal("+" + layout.HiddenKeys, chips[layout.ShownKeys].Text);
                    Assert.Equal(-1, chips[layout.ShownKeys].KeyIndex);
                }
                else
                {
                    Assert.Equal(layout.ShownKeys, chips.Count);
                }
            }

            /* Inside the row, apart, and on one line */
            double line = 0;
            int c;
            for (c = 0; c < chips.Count; c++)
            {
                GHKeyBindingsRowChip chip = chips[c];
                Assert.True(chip.X >= RowLayout.SidePadding - 1e-6, at + ": chip " + c + " at " + chip.X);
                Assert.True(chip.X + chip.Width <= w - RowLayout.SidePadding + 1e-6, at + ": chip " + c + " ends at "
                    + (chip.X + chip.Width));
                Assert.True(chip.Y >= 0 && chip.Y + chip.Height <= layout.Height + 1e-6, at + ": chip " + c + " top "
                    + chip.Y);
                Assert.Equal(chips[0].Y, chip.Y, 6);
                if (c > 0)
                    Assert.True(chips[c - 1].X + chips[c - 1].Width + RowLayout.ChipSpacing <= chip.X + 1e-6,
                        at + ": chips " + (c - 1) + " and " + c + " overlap");
                line += chip.Width;
            }
            line = Math.Ceiling(line + (chips.Count - 1) * RowLayout.ChipSpacing);

            /* The name's lines inside the row */
            double mark = changed ? Measure(RowLayout.ChangedMark, RowLayout.DotFontSize, false) : 0;
            double nameWidth = Measure(name, RowLayout.NameFontSize, changed) + mark;
            int lines = layout.NameLines.Count;
            Assert.True(lines == 1 || lines == 2, at + ": " + lines + " name lines");
            int n;
            for (n = 0; n < lines; n++)
            {
                double lineWidth = Measure(layout.NameLines[n], RowLayout.NameFontSize, changed)
                    + (n == lines - 1 ? mark : 0);
                Assert.True(lineWidth <= available + 1e-6, at + ": name line " + n + " is " + lineWidth);
            }
            Assert.Equal(lines == 2, nameWidth > available);
            Assert.True(layout.NameTop >= 0
                && layout.NameTop + lines * RowLayout.NameLineHeight <= layout.Height + 1e-6, at + ": name top");

            /* One line exactly where the name, the gap and the chips fit */
            Assert.Equal(nameWidth + RowLayout.NameChipsGap + line <= available, layout.ChipsBesideName);
            double height;
            if (layout.ChipsBesideName)
            {
                Assert.Equal(1, lines);
                height = 32;
            }
            else
            {
                Assert.True(chips[0].Y >= layout.NameTop + lines * RowLayout.NameLineHeight - 1e-6,
                    at + ": the chips overlap the name");
                height = lines * 18 + 36;
            }
            if (touch)
                height = Math.Max(44, height);
            Assert.Equal(height, layout.Height, 6);
        }

        [Fact]
        public void OneLineExactlyWhereNameGapAndChipsFit()
        {
            /* "Search" 42, the gap 12, the chip "s" 20: 74 besides the side padding of 24 */
            RowLayout fits = Arrange("Search", false, new string[] { "s" }, 98, false);
            Assert.True(fits.ChipsBesideName);
            Assert.Equal(32.0, fits.Height, 6);
            Assert.Equal(7.0, fits.NameTop, 6);
            Assert.Single(fits.Chips);
            AssertChip(fits.Chips[0], "s", 0, 66, 6, 20);

            RowLayout under = Arrange("Search", false, new string[] { "s" }, 97, false);
            Assert.False(under.ChipsBesideName);
            Assert.Single(under.NameLines);
            Assert.Equal(54.0, under.Height, 6);
            Assert.Equal(6.0, under.NameTop, 6);
            AssertChip(under.Chips[0], "s", 0, 65, 28, 20);

            /* Changed: "Search" in bold 48 and the mark 9 */
            Assert.True(Arrange("Search", true, new string[] { "s" }, 113, false).ChipsBesideName);
            Assert.False(Arrange("Search", true, new string[] { "s" }, 112, false).ChipsBesideName);
        }

        [Fact]
        public void TouchRowsAreAtLeast44High()
        {
            RowLayout one = Arrange("Search", false, new string[] { "s" }, 98, true);
            Assert.True(one.ChipsBesideName);
            Assert.Equal(44.0, one.Height, 6);
            Assert.Equal(13.0, one.NameTop, 6);
            AssertChip(one.Chips[0], "s", 0, 66, 12, 20);

            RowLayout two = Arrange("Search", false, new string[] { "s" }, 97, true);
            Assert.False(two.ChipsBesideName);
            Assert.Equal(54.0, two.Height, 6);
            Assert.Equal(6.0, two.NameTop, 6);
            AssertChip(two.Chips[0], "s", 0, 65, 28, 20);
        }

        private static readonly string[] FiveKeys = { "8", "Up", "Num 8", "Ctrl+Num 8", "Ctrl+Up" };

        [Fact]
        public void PlusCountsTheRest()
        {
            /* 600 wide: four keys and "+1", 214 in all, beside "Move north" */
            RowLayout wide = Arrange("Move north", false, FiveKeys, 600, false);
            Assert.True(wide.ChipsBesideName);
            Assert.Equal(32.0, wide.Height, 6);
            Assert.Equal(4, wide.ShownKeys);
            Assert.Equal(1, wide.HiddenKeys);
            Assert.Equal(5, wide.Chips.Count);
            AssertChip(wide.Chips[0], "8", 0, 374, 6, 20);
            AssertChip(wide.Chips[1], "Up", 1, 400, 6, 26);
            AssertChip(wide.Chips[2], "Num 8", 2, 432, 6, 44);
            AssertChip(wide.Chips[3], "Ctrl+Num 8", 3, 482, 6, 74);
            AssertChip(wide.Chips[4], "+1", -1, 562, 6, 26);

            /* 220 wide: four keys would take 214 of 196; three keys and "+2" take 134, under the name */
            RowLayout narrow = Arrange("Move north", false, FiveKeys, 220, false);
            Assert.False(narrow.ChipsBesideName);
            Assert.Equal(54.0, narrow.Height, 6);
            Assert.Equal(3, narrow.ShownKeys);
            Assert.Equal(2, narrow.HiddenKeys);
            Assert.Equal(4, narrow.Chips.Count);
            AssertChip(narrow.Chips[0], "8", 0, 74, 28, 20);
            AssertChip(narrow.Chips[1], "Up", 1, 100, 28, 26);
            AssertChip(narrow.Chips[2], "Num 8", 2, 132, 28, 44);
            AssertChip(narrow.Chips[3], "+2", -1, 182, 28, 26);
        }

        [Fact]
        public void LongNameTakesTwoLines()
        {
            /* 217 of 196: the first line ends after "this", 168 */
            RowLayout layout = Arrange("Describe what is on this square", false, new string[] { ":" }, 220, false);
            Assert.False(layout.ChipsBesideName);
            Assert.Equal(2, layout.NameLines.Count);
            Assert.Equal("Describe what is on this", layout.NameLines[0]);
            Assert.Equal("square", layout.NameLines[1]);
            Assert.Equal(72.0, layout.Height, 6);
            Assert.Equal(6.0, layout.NameTop, 6);
            AssertChip(layout.Chips[0], ":", 0, 188, 46, 20);
        }

        [Fact]
        public void SecondLineIsCutWithAnEllipsis()
        {
            /* Ten words of five letters: four on the first line, 161; the second line takes 27 characters and the
               ellipsis, 196 */
            string name = "abcde abcde abcde abcde abcde abcde abcde abcde abcde abcde";
            RowLayout layout = Arrange(name, false, new string[] { "a" }, 220, false);
            Assert.Equal(2, layout.NameLines.Count);
            Assert.Equal("abcde abcde abcde abcde", layout.NameLines[0]);
            Assert.Equal("abcde abcde abcde abcde abc" + RowLayout.Ellipsis, layout.NameLines[1]);
            Assert.Equal(72.0, layout.Height, 6);
        }

        [Fact]
        public void NameThatFillsTheLineStaysWhole()
        {
            /* 85 for the name: 80 in bold fits, with the mark 89 does not */
            foreach (string name in new string[] { "Abcdefghij", "Abcde fghi" })
            {
                RowLayout layout = Arrange(name, true, new string[0], 109, false);
                Assert.Equal(2, layout.NameLines.Count);
                Assert.Equal(name, layout.NameLines[0]);
                Assert.Equal("", layout.NameLines[1]);
                Assert.Equal(72.0, layout.Height, 6);
            }
        }

        [Fact]
        public void WordWiderThanTheLineIsCutByCharacters()
        {
            /* 85 for the name: twelve characters take 84, the other eight 56 */
            RowLayout layout = Arrange("Abcdefghijklmnopqrst", false, new string[0], 109, false);
            Assert.Equal(2, layout.NameLines.Count);
            Assert.Equal("Abcdefghijkl", layout.NameLines[0]);
            Assert.Equal("mnopqrst", layout.NameLines[1]);
            Assert.Equal(72.0, layout.Height, 6);
        }

        [Fact]
        public void NoKeysShowsNoKey()
        {
            RowLayout layout = Arrange("Zap a wand", false, new string[0], 360, false);
            Assert.True(layout.ChipsBesideName);
            Assert.Equal(0, layout.ShownKeys);
            Assert.Equal(0, layout.HiddenKeys);
            Assert.Single(layout.Chips);
            AssertChip(layout.Chips[0], RowLayout.NoKeyText, -1, 298, 6, 50);
            Assert.Equal(-1, layout.ChipAt(320, 16));

            RowLayout none = Arrange("Zap a wand", false, null, 360, false);
            Assert.Single(none.Chips);
            Assert.Equal(RowLayout.NoKeyText, none.Chips[0].Text);
        }

        [Fact]
        public void VeryLongKeyStartsAtThePadding()
        {
            /* A chip of 254 in a row of 220: under the name, from the side padding, cut by the row's edge */
            RowLayout layout = Arrange("Zap a wand", false, new string[] { new string('k', 40) }, 220, false);
            Assert.False(layout.ChipsBesideName);
            Assert.Equal(54.0, layout.Height, 6);
            Assert.Single(layout.Chips);
            AssertChip(layout.Chips[0], new string('k', 40), 0, 12, 28, 254);
        }

        [Fact]
        public void UnknownWidthKeepsOneLine()
        {
            RowLayout layout = Arrange("Search", false, new string[] { "s" }, 0, false);
            Assert.True(layout.ChipsBesideName);
            Assert.Equal(98.0, layout.Width, 6);
            Assert.Equal(32.0, layout.Height, 6);
            AssertChip(layout.Chips[0], "s", 0, 66, 6, 20);

            RowLayout longName = Arrange("Describe what is on this square", false, FiveKeys, -1, false);
            Assert.True(longName.ChipsBesideName);
            Assert.Single(longName.NameLines);
            Assert.Equal(4, longName.ShownKeys);
        }

        [Fact]
        public void ChipAtFindsKeysWithinTheMargin()
        {
            /* The chips of PlusCountsTheRest at 600: 374-394, 400-426, 432-476, 482-556 and "+1" 562-588, all 6-26 */
            RowLayout layout = Arrange("Move north", false, FiveKeys, 600, false);
            Assert.Equal(0, layout.ChipAt(380, 16));
            Assert.Equal(2, layout.ChipAt(450, 10));

            /* Beside the first chip */
            Assert.Equal(0, layout.ChipAt(371, 16));
            Assert.Equal(-1, layout.ChipAt(370.5, 16));
            Assert.Equal(0, layout.ChipAt(380, 3));
            Assert.Equal(-1, layout.ChipAt(380, 2.5));
            Assert.Equal(0, layout.ChipAt(380, 28.9));
            Assert.Equal(-1, layout.ChipAt(380, 29));

            /* Between the first two chips, which take three DIPs each of the six between them */
            Assert.Equal(0, layout.ChipAt(396.5, 16));
            Assert.Equal(1, layout.ChipAt(397.5, 16));

            /* "+1", the gap before it beyond the margin, and the name */
            Assert.Equal(3, layout.ChipAt(558, 16));
            Assert.Equal(-1, layout.ChipAt(560, 16));
            Assert.Equal(-1, layout.ChipAt(570, 16));
            Assert.Equal(-1, layout.ChipAt(30, 16));
        }
    }
}
