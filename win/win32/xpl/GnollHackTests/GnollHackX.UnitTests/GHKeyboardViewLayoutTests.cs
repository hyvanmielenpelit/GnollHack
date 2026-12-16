using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the drawn keyboard's geometry: it is aligned to the top left on its chassis, labels fit their caps on one
       or two lines and corner texts are never ellipsized at the largest and smallest page sizes, hit tests find a
       cap at its center and nothing on a gap, the chassis has one well per cluster of touching keys with the outline of
       its grown key cells, and FittedUnit gives the unit Build uses */
    public class GHKeyboardViewLayoutTests
    {
        /* A generous width per character, wider than the app's proportional fonts */
        private static float Measure(string text, float size)
        {
            return string.IsNullOrEmpty(text) ? 0f : text.Length * size * 0.62f;
        }

        private static void Near(float expected, float actual)
        {
            Assert.True(Math.Abs(expected - actual) < 0.01f, "expected " + expected + ", got " + actual);
        }

        private static readonly string[] Labels =
        {
            "Kick", "Search", "Move far north-west", "Run south-east", "Extended command", "Quiver", "Game menu",
            "Zoom in a little", "Count", "Reserved", "Wield", "?", "Take Out", "Loot Out", "Put In",
        };

        private static string LabelOf(GHPhysicalKey key)
        {
            return Labels[(int)key % Labels.Length];
        }

        public static IEnumerable<object[]> Cases()
        {
            yield return new object[] { 1024f, 640f, GHKeyboardFormFactor.Iso, GHKeyboardSize.Full, false };
            yield return new object[] { 1024f, 640f, GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full, true };
            yield return new object[] { 640f, 360f, GHKeyboardFormFactor.Iso, GHKeyboardSize.Compact, false };
            yield return new object[] { 640f, 360f, GHKeyboardFormFactor.Jis, GHKeyboardSize.Compact, true };
            yield return new object[] { 640f, 360f, GHKeyboardFormFactor.Abnt2, GHKeyboardSize.Compact, false };
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void NoLabelOverflowsItsCap(float width, float height, GHKeyboardFormFactor formFactor, GHKeyboardSize size, bool mac)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size, mac);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure, LabelOf, null);

            Assert.Equal(geometry.Keys.Count, layout.Caps.Count);
            int labeled = 0;
            int wrapped = 0;
            foreach (GHKeyCapLayout cap in layout.Caps)
            {
                Assert.True(cap.Left >= 0f && cap.Right <= width + 0.01f, cap.Key + " is outside the width");
                Assert.True(cap.Top >= 0f && cap.Bottom <= height + 0.01f, cap.Key + " is outside the height");
                Assert.True(cap.Left >= layout.ChassisLeft + GHKeyboardViewLayout.ChassisInset - 0.01f
                    && cap.Right <= layout.ChassisRight - GHKeyboardViewLayout.ChassisInset + 0.01f, cap.Key + " is outside the chassis");
                Assert.True(cap.Top >= layout.ChassisTop + GHKeyboardViewLayout.ChassisInset - 0.01f
                    && cap.Bottom <= layout.ChassisBottom - GHKeyboardViewLayout.ChassisInset + 0.01f, cap.Key + " is outside the chassis");

                Assert.True(cap.CornerSize >= GHKeyboardViewLayout.MinCornerShrinkSize && cap.CornerSize <= GHKeyboardViewLayout.MaxCornerSize,
                    cap.Key + " corner size");
                Assert.True(cap.CornerLeft >= cap.Left && cap.CornerRight <= cap.Right, cap.Key + " corner");
                Assert.True(cap.CornerTop >= cap.BandBottom && cap.CornerBottom <= cap.UpperBottom, cap.Key + " corner");
                Assert.True(cap.CornerBottom - cap.CornerTop >= GHKeyboardViewLayout.LabelBlockHeight(cap.CornerSize, 1) - 0.01f,
                    cap.Key + " corner height");
                Assert.True(Measure(cap.Corner, cap.CornerSize) <= cap.CornerRight - cap.CornerLeft + 0.01f, cap.Key + " corner text");

                if (string.IsNullOrEmpty(cap.Label))
                {
                    Assert.Equal(0, cap.LabelLineCount);
                    Assert.True(string.IsNullOrEmpty(cap.LabelSecondLine), cap.Key + " second line without a first");
                    continue;
                }
                labeled++;
                Assert.True(cap.LabelSize >= GHKeyboardViewLayout.MinWordLabelSize && cap.LabelSize <= GHKeyboardViewLayout.MaxLabelSize,
                    cap.Key + " label size");
                Assert.True(cap.LabelLeft >= cap.Left && cap.LabelRight <= cap.Right, cap.Key + " label rectangle");
                Assert.True(cap.LabelTop >= cap.CornerBottom && cap.LabelBottom <= cap.UpperBottom, cap.Key + " label rectangle");
                Assert.True(Measure(cap.Label, cap.LabelSize) <= cap.LabelRight - cap.LabelLeft + 0.01f, cap.Key + " label width");

                int lines = string.IsNullOrEmpty(cap.LabelSecondLine) ? 1 : 2;
                Assert.Equal(lines, cap.LabelLineCount);
                if (lines == 2)
                {
                    wrapped++;
                    Assert.True(Measure(cap.LabelSecondLine, cap.LabelSize) <= cap.LabelRight - cap.LabelLeft + 0.01f,
                        cap.Key + " second line width");
                }
                Assert.True(cap.LabelBottom - cap.LabelTop >= GHKeyboardViewLayout.LabelBlockHeight(cap.LabelSize, lines) - 0.01f,
                    cap.Key + " label height");
                float blockTop = cap.LabelBaseline - cap.LabelSize * GHKeyboardViewLayout.TextAscentFactor;
                float lastBaseline = lines == 2 ? cap.LabelSecondBaseline : cap.LabelBaseline;
                float blockBottom = lastBaseline + cap.LabelSize * GHKeyboardViewLayout.TextDescentFactor;
                Assert.True(blockTop >= cap.LabelTop - 0.01f && blockBottom <= cap.LabelBottom + 0.01f, cap.Key + " label lines");
            }
            Assert.True(labeled > geometry.Keys.Count / 2, "most keys have room for a label");
            Assert.True(wrapped > 0, "some labels wrap onto two lines");
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void KeyboardIsAlignedTopLeft(float width, float height, GHKeyboardFormFactor formFactor, GHKeyboardSize size, bool mac)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size, mac);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure, LabelOf, null);

            Assert.Equal(0f, layout.ChassisTop);
            Assert.Equal(GHKeyboardViewLayout.ChassisInset, layout.OffsetY);
            Assert.Equal(0f, layout.ChassisLeft);
            Assert.Equal(GHKeyboardViewLayout.ChassisInset, layout.OffsetX);
            Assert.True(layout.ChassisLeft >= -0.01f && layout.ChassisRight <= width + 0.01f, "chassis inside the width");
            Assert.True(layout.ChassisBottom <= height + 0.01f, "chassis inside the height");

            GHKeyCapLayout esc;
            Assert.True(layout.TryGetCap(GHPhysicalKey.Escape, out esc));
            Near(GHKeyboardViewLayout.ChassisInset + layout.Gap / 2f, esc.Top);
        }

        [Fact]
        public void TallAreaKeepsTheKeyboardAtTheTop()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 2000f, geometry, Measure);

            Assert.Equal(0f, layout.ChassisTop);
            Assert.Equal(GHKeyboardViewLayout.ChassisInset, layout.OffsetY);
            Near((1024f - 2f * GHKeyboardViewLayout.ChassisInset) / geometry.Width, layout.Unit);
            Assert.True(layout.ChassisBottom < 1000f, "no empty band above the keyboard");
        }

        [Fact]
        public void ShortAreaScalesToTheHeight()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1600f, 300f, geometry, Measure);

            Near((300f - 2f * GHKeyboardViewLayout.ChassisInset) / geometry.Height, layout.Unit);
            Near(300f, layout.ChassisBottom);
            Assert.Equal(0f, layout.ChassisTop);
            Assert.Equal(0f, layout.ChassisLeft);
            Assert.True(layout.ChassisRight < 1600f, "the keyboard is left-aligned in a wide area");
        }

        [Theory]
        [InlineData(1024f, GHKeyboardSize.Full)]
        [InlineData(800f, GHKeyboardSize.Tenkeyless)]
        [InlineData(640f, GHKeyboardSize.Compact)]
        public void PreferredHeightFitsTheWidth(float width, GHKeyboardSize size)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, size);
            float height = GHKeyboardViewLayout.PreferredHeight(width, geometry);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure);

            Near((width - 2f * GHKeyboardViewLayout.ChassisInset) / geometry.Width, layout.Unit);
            Near(height, layout.ChassisBottom);
            Near(0f, layout.ChassisLeft);
            Near(width, layout.ChassisRight);
            Assert.Equal(0f, GHKeyboardViewLayout.PreferredHeight(2f * GHKeyboardViewLayout.ChassisInset, geometry));
        }

        [Fact]
        public void BlocksCoverTheirKeysAndDoNotOverlap()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, geometry, Measure);

            Assert.Equal(4, layout.Blocks.Count);
            foreach (GHKeyCapLayout cap in layout.Caps)
            {
                GHKeyboardBlockArea area = null;
                foreach (GHKeyboardBlockArea b in layout.Blocks)
                {
                    if (b.Block == cap.Block)
                        area = b;
                }
                Assert.NotNull(area);
                Assert.True(cap.Left >= area.Left && cap.Right <= area.Right && cap.Top >= area.Top && cap.Bottom <= area.Bottom,
                    cap.Key + " is outside its block");
                Assert.True(area.Left >= layout.ChassisLeft && area.Right <= layout.ChassisRight
                    && area.Top >= layout.ChassisTop && area.Bottom <= layout.ChassisBottom, area.Block + " is outside the chassis");
            }
            int i, j;
            for (i = 0; i < layout.Blocks.Count; i++)
            {
                for (j = i + 1; j < layout.Blocks.Count; j++)
                {
                    GHKeyboardBlockArea a = layout.Blocks[i];
                    GHKeyboardBlockArea b = layout.Blocks[j];
                    bool apart = a.Right <= b.Left || b.Right <= a.Left || a.Bottom <= b.Top || b.Bottom <= a.Top;
                    Assert.True(apart, a.Block + " overlaps " + b.Block);
                }
            }

            GHKeyboardViewLayout compact = GHKeyboardViewLayout.Build(640f, 360f,
                GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Compact), Measure);
            Assert.Equal(2, compact.Blocks.Count);
        }

        private static GHKeyboardWell WellOf(GHKeyboardViewLayout layout, GHPhysicalKey key)
        {
            foreach (GHKeyboardWell w in layout.Wells)
            {
                foreach (GHPhysicalKey k in w.Keys)
                {
                    if (k == key)
                        return w;
                }
            }
            return null;
        }

        [Theory]
        [InlineData(GHKeyboardFormFactor.Ansi, false)]
        [InlineData(GHKeyboardFormFactor.Iso, false)]
        [InlineData(GHKeyboardFormFactor.Iso, true)]
        public void FullKeyboardHasAWellPerKeyCluster(GHKeyboardFormFactor formFactor, bool mac)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, GHKeyboardSize.Full, mac);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, geometry, Measure);

            /* Esc, F1-F4, F5-F8, F9-F12, the main block, the print-screen row, the six navigation keys, the arrows and
               the keypad */
            Assert.Equal(9, layout.Wells.Count);
            int keys = 0;
            foreach (GHKeyboardWell w in layout.Wells)
            {
                keys += w.Keys.Count;
                Assert.NotEmpty(w.Contours);
                Assert.True(w.Left >= layout.ChassisLeft && w.Right <= layout.ChassisRight
                    && w.Top >= layout.ChassisTop && w.Bottom <= layout.ChassisBottom, w.Keys[0] + "'s well is outside the chassis");
            }
            Assert.Equal(geometry.Keys.Count, keys);

            Assert.Equal(1, WellOf(layout, GHPhysicalKey.Escape).Keys.Count);
            Assert.Equal(4, WellOf(layout, GHPhysicalKey.F5).Keys.Count);
            Assert.Same(WellOf(layout, GHPhysicalKey.KeyA), WellOf(layout, GHPhysicalKey.Enter));
            Assert.Same(WellOf(layout, GHPhysicalKey.KeyA), WellOf(layout, GHPhysicalKey.ControlRight));
            Assert.Equal(3, WellOf(layout, GHPhysicalKey.PrintScreen).Keys.Count);
            Assert.Equal(6, WellOf(layout, GHPhysicalKey.Insert).Keys.Count);
            Assert.True(WellOf(layout, GHPhysicalKey.KeyA).IsRectangle);
            Assert.True(WellOf(layout, GHPhysicalKey.Numpad5).IsRectangle);

            /* The arrows' well is an inverted T: one contour with eight corners */
            GHKeyboardWell arrows = WellOf(layout, GHPhysicalKey.ArrowUp);
            Assert.Equal(4, arrows.Keys.Count);
            Assert.False(arrows.IsRectangle);
            Assert.Equal(1, arrows.Contours.Count);
            Assert.Equal(16, arrows.Contours[0].Length);

            GHKeyCapLayout up;
            GHKeyCapLayout left;
            Assert.True(layout.TryGetCap(GHPhysicalKey.ArrowUp, out up));
            Assert.True(layout.TryGetCap(GHPhysicalKey.ArrowLeft, out left));
            float[] c = arrows.Contours[0];
            bool hasNotchCorner = false;
            int i;
            for (i = 0; i < c.Length; i += 2)
            {
                /* The concave corner left of the up arrow: at the up arrow's cell's left edge, above the left arrow */
                if (c[i] < up.Left && c[i] > left.Left && c[i + 1] < left.Top && c[i + 1] > up.Top)
                    hasNotchCorner = true;
            }
            Assert.True(hasNotchCorner, "the arrows' well has no corner beside the up arrow");
        }

        [Fact]
        public void CompactKeyboardWellsStayInsideTheirBlocks()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Compact);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(640f, 360f, geometry, Measure);

            /* The main block is one well; the function row's four key groups are one each */
            Assert.Equal(5, layout.Wells.Count);
            int mainWells = 0;
            foreach (GHKeyboardWell w in layout.Wells)
            {
                Assert.True(w.IsRectangle, w.Keys[0] + "'s well is not a rectangle");
                foreach (GHPhysicalKey key in w.Keys)
                {
                    GHKeyCapLayout cap;
                    Assert.True(layout.TryGetCap(key, out cap));
                    Assert.Equal(w.Block, cap.Block);
                    Assert.True(cap.Left >= w.Left && cap.Right <= w.Right && cap.Top >= w.Top && cap.Bottom <= w.Bottom,
                        key + " is outside its well");
                }
                if (w.Block == GHKeyboardBlock.Main)
                    mainWells++;
            }
            Assert.Equal(1, mainWells);
        }

        [Fact]
        public void OutlineOfAnLIsOneContourOfSixCorners()
        {
            List<float[]> rects = new List<float[]>
            {
                new float[] { 0f, 0f, 20f, 10f },
                new float[] { 0f, 10f, 10f, 20f },
            };
            List<float[]> outline = GHKeyboardViewLayout.OutlineOf(rects);
            Assert.Single(outline);
            Assert.Equal(12, outline[0].Length);

            List<float[]> apart = GHKeyboardViewLayout.OutlineOf(new List<float[]>
            {
                new float[] { 0f, 0f, 10f, 10f },
                new float[] { 20f, 0f, 30f, 10f },
            });
            Assert.Equal(2, apart.Count);
        }

        [Fact]
        public void LongLabelIsEllipsizedAtTheFloor()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Compact);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(640f, 360f, geometry, Measure,
                k => "Move far north-west of here", null);

            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out cap));
            string last = cap.LabelLineCount == 2 ? cap.LabelSecondLine : cap.Label;
            Assert.EndsWith(GHKeyboardViewLayout.Ellipsis, last);
            Assert.Equal(GHKeyboardViewLayout.MinLabelSize, cap.LabelSize);
        }

        [Fact]
        public void TwoWordLabelWrapsBeforeItIsEllipsized()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Compact);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(640f, 360f, geometry, Measure, k => "Take Out", null);

            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out cap));
            Assert.Equal(2, cap.LabelLineCount);
            Assert.Equal("Take", cap.Label);
            Assert.Equal("Out", cap.LabelSecondLine);
            Assert.True(cap.LabelSecondBaseline > cap.LabelBaseline);
        }

        [Fact]
        public void SingleWordShrinksBeforeItIsEllipsized()
        {
            GHKeyboardGeometry full = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, full, Measure, k => "Search", null);
            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out cap));
            Assert.Equal("Search", cap.Label);
            Assert.Equal(1, cap.LabelLineCount);
            Assert.True(cap.LabelSize < GHKeyboardViewLayout.MinLabelSize && cap.LabelSize >= GHKeyboardViewLayout.MinWordLabelSize);

            GHKeyboardGeometry compact = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Compact);
            layout = GHKeyboardViewLayout.Build(640f, 360f, compact, Measure, k => "Inventory", null);
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out cap));
            Assert.EndsWith(GHKeyboardViewLayout.Ellipsis, cap.Label);
            Assert.Equal(GHKeyboardViewLayout.MinWordLabelSize, cap.LabelSize);
        }

        public static IEnumerable<object[]> CornerCases()
        {
            float[][] sizes = { new float[] { 1024f, 640f }, new float[] { 640f, 360f } };
            foreach (float[] wh in sizes)
            {
                GHKeyboardSize size = wh[0] > 1000f ? GHKeyboardSize.Full : GHKeyboardSize.Compact;
                foreach (bool mac in new bool[] { false, true })
                {
                    yield return new object[] { wh[0], wh[1], GHKeyboardLayout.EnglishUsId, GHKeyboardFormFactor.Ansi, size, mac };
                    yield return new object[] { wh[0], wh[1], "fi", GHKeyboardFormFactor.Iso, size, mac };
                }
            }
        }

        [Theory]
        [MemberData(nameof(CornerCases))]
        public void CornerTextIsNeverEllipsized(float width, float height, string layoutId, GHKeyboardFormFactor formFactor,
            GHKeyboardSize size, bool mac)
        {
            GHKeyboardLayout keyboardLayout = GHKeyboardLayout.GetBuiltIn(layoutId);
            Assert.NotNull(keyboardLayout);
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size, mac);
            foreach (GHKeyboardLayer layer in Enum.GetValues(typeof(GHKeyboardLayer)))
            {
                Dictionary<GHPhysicalKey, string> corners = new Dictionary<GHPhysicalKey, string>();
                foreach (GHKeyboardKeyGeometry g in geometry.Keys)
                {
                    string corner;
                    string reason;
                    GHKeyboardViewStates.IdentityFor(g.Key, layer, keyboardLayout, mac, out corner, out reason);
                    corners[g.Key] = corner ?? "";
                }
                GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure, LabelOf, k => corners[k]);
                foreach (GHKeyCapLayout cap in layout.Caps)
                {
                    string source = corners[cap.Key];
                    Assert.False(cap.Corner.Contains(GHKeyboardViewLayout.Ellipsis), layer + " " + cap.Key + " \"" + source + "\" is ellipsized");
                    if (source.Length > 0)
                        Assert.True(cap.Corner.Length > 0 || cap.HasCornerArrow, layer + " " + cap.Key + " lost its corner");
                }
            }
        }

        [Fact]
        public void KeypadCornersAreTheirSymbols()
        {
            Assert.Equal("7", GHKeyboardViewLayout.DefaultCornerText(GHPhysicalKey.Numpad7, false));
            Assert.Equal("/", GHKeyboardViewLayout.DefaultCornerText(GHPhysicalKey.NumpadDivide, false));
            Assert.Equal("+", GHKeyboardViewLayout.DefaultCornerText(GHPhysicalKey.NumpadAdd, false));
            Assert.Equal("Num", GHKeyboardViewLayout.DefaultCornerText(GHPhysicalKey.NumLock, false));
        }

        [Fact]
        public void NarrowArrowKeysGetAnArrow()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(700f, 400f, geometry, Measure);

            GHKeyCapLayout right;
            Assert.True(layout.TryGetCap(GHPhysicalKey.ArrowRight, out right));
            Assert.True(right.HasCornerArrow);
            Assert.Equal(GHMoveDir.E, right.CornerArrowDir);
            Assert.Equal("", right.Corner);

            GHKeyCapLayout up;
            Assert.True(layout.TryGetCap(GHPhysicalKey.ArrowUp, out up));
            Assert.False(up.HasCornerArrow);
            Assert.Equal("Up", up.Corner);
        }

        [Fact]
        public void WrapBreaksAfterAHyphen()
        {
            string first;
            string rest;
            Assert.True(GHKeyboardViewLayout.TryWrap(Measure, "Pick-axe", 11f, 40f, out first, out rest));
            Assert.Equal("Pick-", first);
            Assert.Equal("axe", rest);
            Assert.False(GHKeyboardViewLayout.TryWrap(Measure, "Inventory", 11f, 40f, out first, out rest));
        }

        [Fact]
        public void ShortLabelIsKeptWhole()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, geometry, Measure, k => "Kick", null);

            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyK, out cap));
            Assert.Equal("Kick", cap.Label);
            Assert.Equal(1, cap.LabelLineCount);
            Assert.Equal("", cap.LabelSecondLine);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void HitTestFindsCapCenterAndMissesGap(float width, float height, GHKeyboardFormFactor formFactor, GHKeyboardSize size, bool mac)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size, mac);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure);

            GHKeyCapLayout a;
            GHKeyCapLayout s;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyA, out a));
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyS, out s));

            float centerY = (a.Top + a.Bottom) / 2f;
            Assert.Equal(GHPhysicalKey.KeyA, layout.HitTest(a.CenterX, centerY));
            Assert.Equal(GHPhysicalKey.KeyS, layout.HitTest(s.CenterX, (s.Top + s.Bottom) / 2f));

            float gapX = (a.Right + s.Left) / 2f;
            Assert.True(s.Left > a.Right, "caps are separated by a gap");
            Assert.Equal(GHPhysicalKey.None, layout.HitTest(gapX, centerY));

            GHKeyCapLayout q;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out q));
            float rowGapY = (q.Bottom + a.Top) / 2f;
            Assert.Equal(GHPhysicalKey.None, layout.HitTest(a.CenterX, rowGapY));

            Assert.Equal(GHPhysicalKey.None, layout.HitTest(-5f, -5f));
        }

        [Fact]
        public void IsoEnterNotchIsNotPartOfTheKey()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, geometry, Measure);

            GHKeyCapLayout enter;
            Assert.True(layout.TryGetCap(GHPhysicalKey.Enter, out enter));
            Assert.True(enter.IsIsoEnter);
            float lowerY = (enter.NotchTop + enter.Bottom) / 2f;
            Assert.Equal(GHPhysicalKey.Enter, layout.HitTest((enter.NotchRight + enter.Right) / 2f, lowerY));
            Assert.NotEqual(GHPhysicalKey.Enter, layout.HitTest((enter.Left + enter.NotchRight) / 2f, lowerY));
        }

        [Fact]
        public void CompactHasNoNavigationOrKeypad()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Compact);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(640f, 360f, geometry, Measure);

            GHKeyCapLayout cap;
            Assert.False(layout.TryGetCap(GHPhysicalKey.Numpad5, out cap));
            Assert.False(layout.TryGetCap(GHPhysicalKey.ArrowUp, out cap));
            Assert.True(layout.TryGetCap(GHPhysicalKey.F5, out cap));
        }

        [Fact]
        public void EmptyAreaGivesNoCaps()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(0f, 0f, geometry, Measure);
            Assert.Empty(layout.Caps);
            Assert.Empty(layout.Blocks);
            Assert.Empty(layout.Wells);
            Assert.Equal(GHPhysicalKey.None, layout.HitTest(1f, 1f));
            Assert.Equal(0f, GHKeyboardViewLayout.FittedUnit(geometry, 0f, 0f));
            Assert.Equal(0f, GHKeyboardViewLayout.FittedUnit(null, 1024f, 640f));
        }

        /* Width, height, size, and whether the width limits the unit */
        public static IEnumerable<object[]> FittedUnitCases()
        {
            yield return new object[] { 1024f, 640f, GHKeyboardSize.Full, true };
            yield return new object[] { 1024f, 900f, GHKeyboardSize.Full, true };
            yield return new object[] { 1600f, 300f, GHKeyboardSize.Full, false };
            yield return new object[] { 1024f, 220f, GHKeyboardSize.Full, false };
            yield return new object[] { 800f, 400f, GHKeyboardSize.Tenkeyless, true };
            yield return new object[] { 640f, 360f, GHKeyboardSize.Compact, true };
            yield return new object[] { 900f, 200f, GHKeyboardSize.Compact, false };
            yield return new object[] { 250f, 120f, GHKeyboardSize.Full, true };
        }

        [Theory]
        [MemberData(nameof(FittedUnitCases))]
        public void FittedUnitIsTheUnitBuildUses(float width, float height, GHKeyboardSize size, bool widthLimited)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, size);
            float unit = GHKeyboardViewLayout.FittedUnit(geometry, width, height);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure, LabelOf, null);

            Assert.Equal(unit, layout.Unit);
            float byWidth = (width - 2f * GHKeyboardViewLayout.ChassisInset) / geometry.Width;
            float byHeight = (height - 2f * GHKeyboardViewLayout.ChassisInset) / geometry.Height;
            Near(widthLimited ? byWidth : byHeight, unit);
            Assert.True(widthLimited ? byWidth <= byHeight : byHeight < byWidth, "the expected axis limits the unit");

            /* A change along the axis that does not limit the unit leaves it as it was */
            float wider = widthLimited ? width : width + 100f;
            float taller = widthLimited ? height + 100f : height;
            Assert.Equal(unit, GHKeyboardViewLayout.FittedUnit(geometry, wider, taller));
        }

        /* The corners of all of a well's contours, to compare outlines whatever their order and start corner */
        private static List<float[]> CornersOf(IEnumerable<float[]> contours)
        {
            List<float[]> points = new List<float[]>();
            foreach (float[] c in contours)
            {
                int i;
                for (i = 0; i + 1 < c.Length; i += 2)
                    points.Add(new float[] { c[i], c[i + 1] });
            }
            return points;
        }

        private static bool HasCornerNear(List<float[]> corners, float[] point)
        {
            foreach (float[] c in corners)
            {
                if (Math.Abs(c[0] - point[0]) < 0.01f && Math.Abs(c[1] - point[1]) < 0.01f)
                    return true;
            }
            return false;
        }

        /* The wells scaled from the per-geometry templates have the outlines of the key cells grown by half a gap in
           DIPs, also where the gap is held at its 1 DIP minimum */
        [Theory]
        [InlineData(1024f, 640f, GHKeyboardFormFactor.Iso, GHKeyboardSize.Full)]
        [InlineData(1600f, 300f, GHKeyboardFormFactor.Ansi, GHKeyboardSize.Full)]
        [InlineData(250f, 120f, GHKeyboardFormFactor.Iso, GHKeyboardSize.Full)]
        [InlineData(640f, 360f, GHKeyboardFormFactor.Jis, GHKeyboardSize.Compact)]
        public void WellsMatchTheGrownKeyCells(float width, float height, GHKeyboardFormFactor formFactor, GHKeyboardSize size)
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(formFactor, size);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(width, height, geometry, Measure);
            Dictionary<GHPhysicalKey, GHKeyboardKeyGeometry> byKey = new Dictionary<GHPhysicalKey, GHKeyboardKeyGeometry>();
            foreach (GHKeyboardKeyGeometry g in geometry.Keys)
                byKey[g.Key] = g;

            float grow = layout.Gap / 2f;
            float unit = layout.Unit;
            float ox = layout.OffsetX;
            float oy = layout.OffsetY;
            Assert.NotEmpty(layout.Wells);
            foreach (GHKeyboardWell well in layout.Wells)
            {
                List<float[]> cells = new List<float[]>();
                foreach (GHPhysicalKey key in well.Keys)
                {
                    GHKeyboardKeyGeometry g = byKey[key];
                    float l = ox + g.X * unit - grow;
                    float t = oy + g.Y * unit - grow;
                    float r = ox + g.Right * unit + grow;
                    float btm = oy + g.Bottom * unit + grow;
                    if (g.Shape == GHKeyboardKeyShape.IsoEnter)
                    {
                        float split = oy + (g.Y + 1f) * unit;
                        cells.Add(new float[] { l, t, r, split + grow });
                        cells.Add(new float[] { ox + (g.X + GHKeyboardKeyGeometry.IsoEnterLowerInset) * unit - grow, split, r, btm });
                    }
                    else
                    {
                        cells.Add(new float[] { l, t, r, btm });
                    }
                }
                float left = float.MaxValue;
                float top = float.MaxValue;
                float right = float.MinValue;
                float bottom = float.MinValue;
                foreach (float[] c in cells)
                {
                    left = Math.Min(left, c[0]);
                    top = Math.Min(top, c[1]);
                    right = Math.Max(right, c[2]);
                    bottom = Math.Max(bottom, c[3]);
                }
                Near(left, well.Left);
                Near(top, well.Top);
                Near(right, well.Right);
                Near(bottom, well.Bottom);

                List<float[]> expected = GHKeyboardViewLayout.OutlineOf(cells);
                Assert.Equal(expected.Count, well.Contours.Count);
                List<float[]> expectedCorners = CornersOf(expected);
                List<float[]> actualCorners = CornersOf(well.Contours);
                Assert.Equal(expectedCorners.Count, actualCorners.Count);
                foreach (float[] corner in expectedCorners)
                    Assert.True(HasCornerNear(actualCorners, corner), well.Keys[0] + "'s well has no corner at " + corner[0] + ", " + corner[1]);
            }
        }
    }
}
