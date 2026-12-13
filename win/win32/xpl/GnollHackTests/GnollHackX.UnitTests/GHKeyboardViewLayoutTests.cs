using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers the drawn keyboard's geometry: labels fit their caps at the largest and smallest page sizes, and hit tests
       find a cap at its center and nothing on a gap */
    public class GHKeyboardViewLayoutTests
    {
        /* A generous width per character, wider than the app's proportional fonts */
        private static float Measure(string text, float size)
        {
            return string.IsNullOrEmpty(text) ? 0f : text.Length * size * 0.62f;
        }

        private static readonly string[] Labels =
        {
            "Kick", "Search", "Move far north-west", "Run south-east", "Extended command", "Quiver", "Game menu",
            "Zoom in a little", "Count", "Reserved", "Wield", "?",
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
            foreach (GHKeyCapLayout cap in layout.Caps)
            {
                Assert.True(cap.Left >= 0f && cap.Right <= width + 0.01f, cap.Key + " is outside the width");
                Assert.True(cap.Top >= 0f && cap.Bottom <= height + 0.01f, cap.Key + " is outside the height");

                Assert.True(cap.CornerLeft >= cap.Left && cap.CornerRight <= cap.Right, cap.Key + " corner");
                Assert.True(cap.CornerTop >= cap.Top && cap.CornerBottom <= cap.UpperBottom, cap.Key + " corner");
                Assert.True(Measure(cap.Corner, cap.CornerSize) <= cap.CornerRight - cap.CornerLeft + 0.01f, cap.Key + " corner text");

                if (string.IsNullOrEmpty(cap.Label))
                    continue;
                labeled++;
                Assert.True(cap.LabelSize >= GHKeyboardViewLayout.MinLabelSize, cap.Key + " label below the floor");
                Assert.True(cap.LabelLeft >= cap.Left && cap.LabelRight <= cap.Right, cap.Key + " label rectangle");
                Assert.True(cap.LabelTop >= cap.Top && cap.LabelBottom <= cap.UpperBottom, cap.Key + " label rectangle");
                Assert.True(cap.LabelBottom - cap.LabelTop >= cap.LabelSize, cap.Key + " label height");
                Assert.True(Measure(cap.Label, cap.LabelSize) <= cap.LabelRight - cap.LabelLeft + 0.01f, cap.Key + " label width");
            }
            Assert.True(labeled > geometry.Keys.Count / 2, "most keys have room for a label");
        }

        [Fact]
        public void LongLabelIsEllipsizedAtTheFloor()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Ansi, GHKeyboardSize.Compact);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(640f, 360f, geometry, Measure,
                k => "Move far north-west of here", null);

            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyQ, out cap));
            Assert.EndsWith(GHKeyboardViewLayout.Ellipsis, cap.Label);
            Assert.Equal(GHKeyboardViewLayout.MinLabelSize, cap.LabelSize);
        }

        [Fact]
        public void ShortLabelIsKeptWhole()
        {
            GHKeyboardGeometry geometry = GHKeyboardGeometry.Create(GHKeyboardFormFactor.Iso, GHKeyboardSize.Full);
            GHKeyboardViewLayout layout = GHKeyboardViewLayout.Build(1024f, 640f, geometry, Measure, k => "Kick", null);

            GHKeyCapLayout cap;
            Assert.True(layout.TryGetCap(GHPhysicalKey.KeyK, out cap));
            Assert.Equal("Kick", cap.Label);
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
            Assert.Equal(GHPhysicalKey.None, layout.HitTest(1f, 1f));
        }
    }
}
