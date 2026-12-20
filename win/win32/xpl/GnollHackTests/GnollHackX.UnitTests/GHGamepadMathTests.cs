using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHGamepadMath: normalization, the radial deadzone with rescale, the trigger deadzone and
       hysteresis, and the virtual stick directions, with the timing defaults, the focus scroll offset, and the
       time window */
    public class GHGamepadMathTests
    {
        private static readonly GHGamepadTiming Timing = GHGamepadTiming.Default;

        [Fact]
        public void ZoomRatio_DoublesEveryDoublingTime()
        {
            Assert.Equal(2f, GHGamepadMath.GetZoomRatio(1.0, 1.0), 5);
            Assert.Equal(2f, GHGamepadMath.GetZoomRatio(0.5, 1.0) * GHGamepadMath.GetZoomRatio(0.5, 1.0), 4);
            Assert.Equal(4f, GHGamepadMath.GetZoomRatio(1.0, 0.5), 4);
        }

        [Fact]
        public void ZoomRatio_NoTimeOrNoRateIsOne()
        {
            Assert.Equal(1f, GHGamepadMath.GetZoomRatio(0.0, 1.0));
            Assert.Equal(1f, GHGamepadMath.GetZoomRatio(-0.1, 1.0));
            Assert.Equal(1f, GHGamepadMath.GetZoomRatio(1.0, 0.0));
            Assert.Equal(1f, GHGamepadMath.GetZoomRatio(1.0, -1.0));
        }

        [Fact]
        public void Window_NoStartIsNeverWithin()
        {
            Assert.False(GHGamepadMath.IsWithinWindow(0, 0, 100));
            Assert.False(GHGamepadMath.IsWithinWindow(50, 0, 100));
        }

        [Fact]
        public void Window_NoLengthIsNeverWithin()
        {
            Assert.False(GHGamepadMath.IsWithinWindow(1000, 1000, 0));
            Assert.False(GHGamepadMath.IsWithinWindow(1000, 1000, -5));
        }

        [Fact]
        public void Window_StartsAtStartAndEndsBeforeEnd()
        {
            Assert.False(GHGamepadMath.IsWithinWindow(999, 1000, 100));
            Assert.True(GHGamepadMath.IsWithinWindow(1000, 1000, 100));
            Assert.True(GHGamepadMath.IsWithinWindow(1099, 1000, 100));
            Assert.False(GHGamepadMath.IsWithinWindow(1100, 1000, 100));
        }

        [Fact]
        public void Deadzone_InsideIsZero()
        {
            float x, y;
            Assert.Equal(0f, GHGamepadMath.ApplyRadialDeadzone(0.1f, 0.1f, 0.15f, 0.95f, out x, out y));
            Assert.Equal(0f, x);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void Deadzone_ContinuousAtTheInnerEdge()
        {
            float x, y;
            float m = GHGamepadMath.ApplyRadialDeadzone(0.1501f, 0f, 0.15f, 0.95f, out x, out y);
            Assert.True(m > 0f && m < 0.001f, m.ToString());
            Assert.True(x > 0f && x < 0.001f);
        }

        [Fact]
        public void Deadzone_OuterClampAndDirectionPreserved()
        {
            float x, y;
            Assert.Equal(1f, GHGamepadMath.ApplyRadialDeadzone(0f, -1f, 0.15f, 0.95f, out x, out y), 5);
            Assert.Equal(-1f, y, 5);
            Assert.Equal(0f, x, 5);

            float m = GHGamepadMath.ApplyRadialDeadzone(0.3f, 0.4f, 0.15f, 0.95f, out x, out y);
            Assert.Equal((0.5f - 0.15f) / 0.8f, m, 4);
            Assert.Equal(0.75, x / (double)y, 4);
            Assert.Equal(1.0, Math.Sqrt(x * x + y * y) / m, 4);
        }

        [Fact]
        public void NormalizeInt16_IsAsymmetric()
        {
            Assert.Equal(-1f, GHGamepadMath.NormalizeInt16(short.MinValue), 6);
            Assert.Equal(1f, GHGamepadMath.NormalizeInt16(short.MaxValue), 6);
            Assert.Equal(0f, GHGamepadMath.NormalizeInt16(0));
        }

        [Fact]
        public void NormalizeAxis_UsesTheRange()
        {
            Assert.Equal(-1f, GHGamepadMath.NormalizeAxis(-32767, -32767, 32767), 6);
            Assert.Equal(1f, GHGamepadMath.NormalizeAxis(32767, -32767, 32767), 6);
            Assert.Equal(-1f, GHGamepadMath.NormalizeAxis(-40000, -32767, 32767), 6);
            Assert.Equal(0f, GHGamepadMath.NormalizeAxis(127, 0, 254), 6);
            Assert.Equal(0f, GHGamepadMath.NormalizeAxis(5, 3, 3));
        }

        [Fact]
        public void NormalizeTrigger_UsesTheRange()
        {
            Assert.Equal(0f, GHGamepadMath.NormalizeTrigger(0, 0, 255));
            Assert.Equal(1f, GHGamepadMath.NormalizeTrigger(255, 0, 255));
            Assert.Equal(1f, GHGamepadMath.NormalizeTrigger(300, 0, 255));
        }

        [Fact]
        public void TriggerDeadzone_Rescales()
        {
            Assert.Equal(0f, GHGamepadMath.ApplyTriggerDeadzone(0.05f, 0.05f));
            Assert.Equal(1f, GHGamepadMath.ApplyTriggerDeadzone(1f, 0.05f), 6);
            Assert.Equal(0.5f, GHGamepadMath.ApplyTriggerDeadzone(0.525f, 0.05f), 5);
        }

        [Fact]
        public void TriggerHysteresis()
        {
            Assert.False(GHGamepadMath.UpdateTriggerButton(false, 0.54f, Timing));
            Assert.True(GHGamepadMath.UpdateTriggerButton(false, 0.55f, Timing));
            Assert.True(GHGamepadMath.UpdateTriggerButton(true, 0.36f, Timing));
            Assert.False(GHGamepadMath.UpdateTriggerButton(true, 0.34f, Timing));
        }

        [Fact]
        public void Directions_CardinalsWithHysteresis()
        {
            int mask = GHGamepadMath.UpdateDirectionMask(0, 0f, -0.59f, 0.59f, Timing);
            Assert.Equal(0, mask);
            mask = GHGamepadMath.UpdateDirectionMask(0, 0f, -0.6f, 0.6f, Timing);
            Assert.Equal(GHGamepadMath.DirectionUp, mask);
            mask = GHGamepadMath.UpdateDirectionMask(mask, 0f, -0.45f, 0.45f, Timing);
            Assert.Equal(GHGamepadMath.DirectionUp, mask);
            mask = GHGamepadMath.UpdateDirectionMask(mask, 0f, -0.39f, 0.39f, Timing);
            Assert.Equal(0, mask);
            mask = GHGamepadMath.UpdateDirectionMask(0, 1f, 0f, 1f, Timing);
            Assert.Equal(GHGamepadMath.DirectionRight, mask);
            mask = GHGamepadMath.UpdateDirectionMask(0, -1f, 0f, 1f, Timing);
            Assert.Equal(GHGamepadMath.DirectionLeft, mask);
            mask = GHGamepadMath.UpdateDirectionMask(0, 0f, 1f, 1f, Timing);
            Assert.Equal(GHGamepadMath.DirectionDown, mask);
        }

        [Fact]
        public void Directions_DiagonalPressesTwo()
        {
            float c = (float)Math.Sqrt(0.5);
            int mask = GHGamepadMath.UpdateDirectionMask(0, c, -c, 1f, Timing);
            Assert.Equal(GHGamepadMath.DirectionUp | GHGamepadMath.DirectionRight, mask);
        }

        [Fact]
        public void Directions_ShallowAngleOutsideSixtyDegreesPressesOne()
        {
            /* 70 degrees from up: the up component is below half the magnitude */
            double a = 70.0 * Math.PI / 180.0;
            int mask = GHGamepadMath.UpdateDirectionMask(0, (float)Math.Sin(a), -(float)Math.Cos(a), 1f, Timing);
            Assert.Equal(GHGamepadMath.DirectionRight, mask);
        }

        /* A view 100 tall over content 300 tall with rows 10 tall: the bottom limit is -200 and the margin is 5 */
        [Theory]
        [InlineData(-100f, 100f, 300f, 150f, 160f, false, false, -100f)]   /* a middle row inside the view stays put */
        [InlineData(0f, 100f, 300f, 150f, 160f, false, false, -65f)]       /* a middle row below the view: least movement */
        [InlineData(-160f, 100f, 300f, 250f, 260f, false, true, -200f)]    /* the last row reveals the trailing rows */
        [InlineData(0f, 100f, 300f, 100f, 110f, false, true, -95f)]        /* more trailing text than fits: the row stays at the margin */
        [InlineData(-30f, 100f, 300f, 40f, 50f, true, false, 0f)]          /* the first row reveals the leading rows */
        [InlineData(0f, 100f, 300f, 150f, 160f, true, false, -65f)]        /* the first row far below the leading text stays at the margin */
        [InlineData(0f, 100f, 80f, 60f, 70f, false, true, 0f)]             /* content shorter than the view */
        [InlineData(0f, 100f, 300f, 120f, 240f, false, true, -120f)]       /* a row taller than the view aligns its top */
        [InlineData(0f, 100f, 300f, 40f, 50f, true, true, -35f)]           /* a first-and-last row takes the end rule when asked */
        [InlineData(0f, 100f, 300f, 40f, 50f, false, false, 0f)]           /* the same row without the flags, as on menu open */
        [InlineData(0f, 100f, 300f, 200f, 260f, false, true, -185f)]       /* a row taller than half the view: margin capped at 25 */
        public void FocusScrollOffset_KeepsTheRowInViewAndRevealsEnds(float offset, float height, float content,
            float top0, float bottom0, bool isFirst, bool isLast, float expected)
        {
            Assert.Equal(expected, GHGamepadMath.GetFocusScrollOffset(offset, height, content, top0, bottom0, isFirst, isLast), 3);
        }

        /* A second pass from the result changes nothing for rows up to half the view */
        [Theory]
        [InlineData(0f, 100f, 300f, 150f, 160f, false, false)]
        [InlineData(-160f, 100f, 300f, 250f, 260f, false, true)]
        [InlineData(0f, 100f, 300f, 100f, 110f, false, true)]
        [InlineData(-30f, 100f, 300f, 40f, 50f, true, false)]
        [InlineData(0f, 100f, 300f, 150f, 160f, true, false)]
        [InlineData(0f, 100f, 300f, 40f, 50f, true, true)]
        [InlineData(0f, 100f, 300f, 40f, 50f, false, false)]
        public void FocusScrollOffset_IsIdempotent(float offset, float height, float content, float top0, float bottom0,
            bool isFirst, bool isLast)
        {
            float first = GHGamepadMath.GetFocusScrollOffset(offset, height, content, top0, bottom0, isFirst, isLast);
            float second = GHGamepadMath.GetFocusScrollOffset(first, height, content, top0, bottom0, isFirst, isLast);
            Assert.Equal(first, second, 3);
        }

        /* "Strength" 100 wide, one-column scale 0.5 and two-column scale 0.6: touch gets two columns from a usable width
           of 375 */
        [Fact]
        public void StatusScreen_TouchFits_TwoColumnsAtTwoColumnScale()
        {
            bool two;
            Assert.Equal(0.6f, GHGamepadMath.GetStatusScreenTextScale(400f, 100f, 0.5f, 0.6f, false, out two), 4);
            Assert.True(two);
        }

        [Fact]
        public void StatusScreen_TouchTooNarrow_OneColumn()
        {
            bool two;
            Assert.Equal(0.5f, GHGamepadMath.GetStatusScreenTextScale(300f, 100f, 0.5f, 0.6f, false, out two), 4);
            Assert.False(two);
        }

        [Fact]
        public void StatusScreen_ControllerTooNarrow_TwoColumnsShrunk()
        {
            bool two;
            Assert.Equal(300f / 760f, GHGamepadMath.GetStatusScreenTextScale(300f, 100f, 0.5f, 0.6f, true, out two), 4);
            Assert.True(two);
        }

        [Fact]
        public void StatusScreen_ControllerNearThreshold_Capped()
        {
            bool two;
            Assert.Equal(400f / 760f, GHGamepadMath.GetStatusScreenTextScale(400f, 100f, 0.5f, 0.6f, true, out two), 4);
            Assert.True(two);
        }

        [Fact]
        public void StatusScreen_ControllerWide_TwoColumnScale()
        {
            bool two;
            Assert.Equal(0.6f, GHGamepadMath.GetStatusScreenTextScale(1000f, 100f, 0.5f, 0.6f, true, out two), 4);
            Assert.True(two);
        }

        [Fact]
        public void StatusScreen_ControllerTiny_FloorAtTenth()
        {
            bool two;
            Assert.Equal(0.1f, GHGamepadMath.GetStatusScreenTextScale(10f, 100f, 0.5f, 0.6f, true, out two), 4);
            Assert.True(two);
        }

        [Fact]
        public void StatusScreen_ZeroStrengthWidth_TreatedAsOne()
        {
            bool two;
            Assert.Equal(0.6f, GHGamepadMath.GetStatusScreenTextScale(400f, 0f, 0.5f, 0.6f, false, out two), 4);
            Assert.True(two);
        }
    }
}
