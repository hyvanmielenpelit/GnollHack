using System;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHScreenCornerGeometry and GHScreenCorners: the clearance along each edge and on the diagonal, including
       content pushed below a cutout, the visibility test on both sides of every clearance, the shift rule's device
       values, model building and equality, and the corner info provider. */
    public class GHScreenCornerGeometryTests
    {
        private static readonly GHCornerCircle R45 = new GHCornerCircle(45f, 45f, 45f);
        private static readonly GHCornerCircle Asymmetric = new GHCornerCircle(45f, 20f, 45f);

        private static void AssertNear(double expected, double actual, double tolerance)
        {
            Assert.True(Math.Abs(expected - actual) <= tolerance, "Expected " + expected + " but got " + actual);
        }

        private static GHDisplayCornerInfo AllCorners(GHCornerCircle c)
        {
            GHDisplayCornerInfo info = new GHDisplayCornerInfo();
            info.TopLeft = c;
            info.TopRight = c;
            info.BottomRight = c;
            info.BottomLeft = c;
            return info;
        }

        [Theory]
        [InlineData(5.0, 24.38)]
        [InlineData(25.0, 4.69)]
        [InlineData(2.0, 31.73)]
        [InlineData(20.0, 7.58)]
        [InlineData(0.0, 45.0)]
        [InlineData(45.0, 0.0)]
        [InlineData(60.0, 0.0)]
        public void ClearanceAlongX_Radius45(double d, double expected)
        {
            AssertNear(expected, GHScreenCornerGeometry.ClearanceAlongX(R45, (float)d), 0.01);
        }

        [Fact]
        public void DiagonalClearance_Radius45()
        {
            AssertNear(13.18, GHScreenCornerGeometry.DiagonalClearance(R45), 0.01);
        }

        [Theory]
        [InlineData(0.1, 0.564)]
        [InlineData(0.5, 0.134)]
        public void ClearanceAlongX_UnitCircle(double d, double expected)
        {
            AssertNear(expected, GHScreenCornerGeometry.ClearanceAlongX(new GHCornerCircle(1f, 1f, 1f), (float)d), 0.001);
        }

        [Fact]
        public void SquareCorner_NeedsNothing()
        {
            GHCornerCircle square = new GHCornerCircle(0f, 0f, 0f);
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(square, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongY(square, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.DiagonalClearance(square));
            Assert.False(GHScreenCornerGeometry.IsHidden(square, 0f, 0f));
        }

        [Fact]
        public void ContentBelowCutout_NeedsNothing()
        {
            GHCornerCircle c = new GHCornerCircle(43.8f, 43.8f - 57.9f, 43.8f);
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(c, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongY(c, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.DiagonalClearance(c));
            Assert.False(GHScreenCornerGeometry.IsHidden(c, 0f, 0f));
        }

        [Fact]
        public void ContentBesideCutout_NeedsNoDiagonalClearance()
        {
            GHCornerCircle c = new GHCornerCircle(-10f, 45f, 45f);
            Assert.Equal(0f, GHScreenCornerGeometry.DiagonalClearance(c));
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(c, 0f));
        }

        [Fact]
        public void PartlyInsetCorner_ClearanceAtEdge()
        {
            AssertNear(1.83, GHScreenCornerGeometry.ClearanceAlongX(new GHCornerCircle(47f, 13f, 47f), 0f), 0.01);
        }

        [Fact]
        public void DiagonalClearance_AsymmetricRootLiesOnArc()
        {
            float t = GHScreenCornerGeometry.DiagonalClearance(Asymmetric);
            Assert.True(t > 0f);
            double dx = Asymmetric.A - t;
            double dy = Asymmetric.B - t;
            AssertNear(Asymmetric.R, Math.Sqrt(dx * dx + dy * dy), 0.01);
            Assert.False(GHScreenCornerGeometry.IsHidden(Asymmetric, t + 0.05f, t + 0.05f));
            Assert.True(GHScreenCornerGeometry.IsHidden(Asymmetric, t - 1f, t - 1f));
        }

        [Fact]
        public void DiagonalClearance_StopsAtQuadrantEdge()
        {
            /* The diagonal leaves the arc's quadrant at t = A before it reaches the arc */
            GHCornerCircle c = new GHCornerCircle(5f, 60f, 45f);
            float t = GHScreenCornerGeometry.DiagonalClearance(c);
            AssertNear(5.0, t, 0.001);
            Assert.False(GHScreenCornerGeometry.IsHidden(c, t, t));
            Assert.True(GHScreenCornerGeometry.IsHidden(c, t - 1f, t - 1f));
        }

        [Theory]
        [InlineData(45.0, 45.0, 45.0, 0.0)]
        [InlineData(45.0, 45.0, 45.0, 2.0)]
        [InlineData(45.0, 45.0, 45.0, 5.0)]
        [InlineData(45.0, 45.0, 45.0, 20.0)]
        [InlineData(45.0, 45.0, 45.0, 25.0)]
        [InlineData(45.0, 45.0, 45.0, 40.0)]
        [InlineData(45.0, 20.0, 45.0, 0.0)]
        [InlineData(45.0, 20.0, 45.0, 5.0)]
        [InlineData(45.0, 20.0, 45.0, 15.0)]
        [InlineData(47.0, 13.0, 47.0, 0.0)]
        public void IsHidden_OnBothSidesOfClearance(double a, double b, double r, double d)
        {
            GHCornerCircle c = new GHCornerCircle((float)a, (float)b, (float)r);
            float x = GHScreenCornerGeometry.ClearanceAlongX(c, (float)d);
            Assert.True(x > 0.05f);
            Assert.True(GHScreenCornerGeometry.IsHidden(c, x - 0.05f, (float)d));
            Assert.False(GHScreenCornerGeometry.IsHidden(c, x + 0.05f, (float)d));

            float y = GHScreenCornerGeometry.ClearanceAlongY(c, (float)d);
            if (y > 0.05f)
            {
                Assert.True(GHScreenCornerGeometry.IsHidden(c, (float)d, y - 0.05f));
                Assert.False(GHScreenCornerGeometry.IsHidden(c, (float)d, y + 0.05f));
            }
            else
            {
                Assert.False(GHScreenCornerGeometry.IsHidden(c, (float)d, y + 0.05f));
            }
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(5.0)]
        [InlineData(15.0)]
        [InlineData(30.0)]
        public void ClearanceAlongY_IsClearanceAlongXWithAxesSwapped(double d)
        {
            Assert.Equal(GHScreenCornerGeometry.ClearanceAlongX(R45, (float)d), GHScreenCornerGeometry.ClearanceAlongY(R45, (float)d));
            GHCornerCircle swapped = new GHCornerCircle(Asymmetric.B, Asymmetric.A, Asymmetric.R);
            Assert.Equal(GHScreenCornerGeometry.ClearanceAlongX(swapped, (float)d), GHScreenCornerGeometry.ClearanceAlongY(Asymmetric, (float)d));
        }

        [Fact]
        public void ShiftAlongX_Pixel10aStatusBarRow()
        {
            GHCornerCircle c = new GHCornerCircle(43.8f, 43.8f, 43.8f);
            AssertNear(21.5, GHScreenCornerGeometry.ShiftAlongX(c, 1.9f + 0.25f * 17f, 1.9f), 0.1);
        }

        [Fact]
        public void ShiftAlongX_Pixel6aStatusBarRow()
        {
            GHCornerCircle c = new GHCornerCircle(17.9f, 17.9f, 17.9f);
            AssertNear(4.5, GHScreenCornerGeometry.ShiftAlongX(c, 1.9f + 0.25f * 17f, 1.9f), 0.1);
        }

        [Fact]
        public void ShiftAlongX_ZeroWithoutClearance()
        {
            Assert.Equal(0f, GHScreenCornerGeometry.ShiftAlongX(R45, 50f, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.ShiftAlongX(new GHCornerCircle(43.8f, 43.8f - 57.9f, 43.8f), 0f, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.ShiftAlongX(R45, 25f, 30f));
        }

        [Fact]
        public void BuildModel_DisabledIsEmpty()
        {
            GHScreenCornerModel model = GHScreenCorners.BuildModel(AllCorners(R45), false);
            Assert.Same(GHScreenCornerModel.Empty, model);
            Assert.True(model.IsEmpty);
        }

        [Fact]
        public void BuildModel_NoCornersIsEmpty()
        {
            GHScreenCornerModel model = GHScreenCorners.BuildModel(new GHDisplayCornerInfo(), true);
            Assert.Same(GHScreenCornerModel.Empty, model);
            Assert.True(model.IsEmpty);
            Assert.True(GHScreenCornerModel.Empty.IsEmpty);
        }

        [Fact]
        public void BuildModel_EnabledKeepsTheCircles()
        {
            GHDisplayCornerInfo info = new GHDisplayCornerInfo();
            info.TopLeft = new GHCornerCircle(40f, 30f, 44f);
            info.TopRight = new GHCornerCircle(44f, 44f, 44f);
            info.BottomRight = new GHCornerCircle(41f, 42f, 43f);
            info.BottomLeft = new GHCornerCircle(0f, 0f, 0f);
            GHScreenCornerModel model = GHScreenCorners.BuildModel(info, true);
            Assert.False(model.IsEmpty);
            Assert.Equal(44f, model.MaxRadius);
            Assert.Equal(info.TopLeft, model.Get(ScreenCornerPosition.TopLeft));
            Assert.Equal(info.TopRight, model.Get(ScreenCornerPosition.TopRight));
            Assert.Equal(info.BottomRight, model.Get(ScreenCornerPosition.BottomRight));
            Assert.Equal(info.BottomLeft, model.Get(ScreenCornerPosition.BottomLeft));
        }

        [Fact]
        public void Model_ValueEquality()
        {
            GHScreenCornerModel first = GHScreenCorners.BuildModel(AllCorners(R45), true);
            GHScreenCornerModel second = GHScreenCorners.BuildModel(AllCorners(R45), true);
            GHScreenCornerModel other = GHScreenCorners.BuildModel(AllCorners(Asymmetric), true);
            Assert.NotSame(first, second);
            Assert.True(first.Equals(second));
            Assert.True(first.Equals((object)second));
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
            Assert.False(first.Equals(other));
            Assert.False(first.Equals(GHScreenCornerModel.Empty));
            Assert.False(first.Equals((GHScreenCornerModel)null));
            Assert.True(GHScreenCornerModel.Empty.Equals(new GHScreenCornerModel(new GHDisplayCornerInfo())));
        }

        [Fact]
        public void EmptyModel_ShiftsNothing()
        {
            foreach (ScreenCornerPosition position in Enum.GetValues(typeof(ScreenCornerPosition)))
            {
                Assert.Equal(0f, GHScreenCornerModel.Empty.ShiftAlongX(position, 0f, 0f));
                Assert.Equal(0f, GHScreenCornerModel.Empty.DiagonalShift(position));
            }
        }

        [Fact]
        public void DiagonalShift_AddsSafetyMargin()
        {
            GHDisplayCornerInfo info = new GHDisplayCornerInfo();
            info.TopRight = R45;
            info.BottomLeft = new GHCornerCircle(43.8f, 43.8f - 57.9f, 43.8f);
            GHScreenCornerModel model = GHScreenCorners.BuildModel(info, true);
            AssertNear(GHScreenCornerGeometry.DiagonalClearance(R45) + GHScreenCornerGeometry.CornerSafetyMarginDp,
                model.DiagonalShift(ScreenCornerPosition.TopRight), 0.0001);
            Assert.Equal(0f, model.DiagonalShift(ScreenCornerPosition.TopLeft));
            Assert.Equal(0f, model.DiagonalShift(ScreenCornerPosition.BottomLeft));
        }

        [Fact]
        public void TryGetDisplayCornerInfo_WithoutProviderReturnsFalse()
        {
            DisplayCornerInfoProvider saved = GHScreenCorners.CornerInfoProvider;
            try
            {
                GHScreenCorners.CornerInfoProvider = null;
                GHDisplayCornerInfo info;
                Assert.False(GHScreenCorners.TryGetDisplayCornerInfo(new object(), out info));
                Assert.False(info.HasCorners);
                Assert.False(GHScreenCorners.LastDetected.HasCorners);
            }
            finally
            {
                GHScreenCorners.CornerInfoProvider = saved;
            }
        }

        [Fact]
        public void TryGetDisplayCornerInfo_UsesProvider()
        {
            DisplayCornerInfoProvider saved = GHScreenCorners.CornerInfoProvider;
            try
            {
                GHCornerCircle reported = new GHCornerCircle(30f, 12f, 30f);
                GHScreenCorners.CornerInfoProvider = (object page, out GHDisplayCornerInfo provided) =>
                {
                    provided = new GHDisplayCornerInfo();
                    provided.TopRight = reported;
                    return true;
                };
                GHDisplayCornerInfo info;
                Assert.True(GHScreenCorners.TryGetDisplayCornerInfo(new object(), out info));
                Assert.Equal(reported, info.TopRight);
                Assert.Equal(30f, info.MaxRadius);
                Assert.Equal(reported, GHScreenCorners.LastDetected.TopRight);
                Assert.Equal(30f, GHScreenCorners.LastDetected.MaxRadius);
            }
            finally
            {
                GHScreenCorners.CornerInfoProvider = saved;
            }
        }

        [Fact]
        public void TryGetDisplayCornerInfo_ThrowingProviderReturnsFalse()
        {
            DisplayCornerInfoProvider saved = GHScreenCorners.CornerInfoProvider;
            try
            {
                GHScreenCorners.CornerInfoProvider = (object page, out GHDisplayCornerInfo provided) =>
                {
                    throw new InvalidOperationException("test");
                };
                GHDisplayCornerInfo info;
                Assert.False(GHScreenCorners.TryGetDisplayCornerInfo(new object(), out info));
                Assert.False(info.HasCorners);
                Assert.False(GHScreenCorners.LastDetected.HasCorners);
            }
            finally
            {
                GHScreenCorners.CornerInfoProvider = saved;
            }
        }

        private static void AssertCircle(GHCornerCircle c, double a, double b, double r)
        {
            AssertNear(a, c.A, 0.0001);
            AssertNear(b, c.B, 0.0001);
            AssertNear(r, c.R, 0.0001);
        }

        [Fact]
        public void ToContentCornerCircle_EachPosition()
        {
            /* Content 10..410 x 20..820 px at density 2; each circle of 64 px sits 32 dp in from its content corner */
            AssertCircle(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.TopLeft, 74f, 84f, 64f, 10f, 20f, 410f, 820f, 2f), 32, 32, 32);
            AssertCircle(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.TopRight, 346f, 84f, 64f, 10f, 20f, 410f, 820f, 2f), 32, 32, 32);
            AssertCircle(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.BottomRight, 346f, 756f, 64f, 10f, 20f, 410f, 820f, 2f), 32, 32, 32);
            AssertCircle(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.BottomLeft, 74f, 756f, 64f, 10f, 20f, 410f, 820f, 2f), 32, 32, 32);
        }

        [Fact]
        public void ToContentCornerCircle_NoRadiusIsSquare()
        {
            Assert.True(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.TopLeft, 74f, 84f, 0f, 10f, 20f, 410f, 820f, 2f).IsSquare);
            Assert.True(GHScreenCornerGeometry.ToContentCornerCircle(ScreenCornerPosition.TopLeft, 74f, 84f, 64f, 10f, 20f, 410f, 820f, 0f).IsSquare);
        }

        [Fact]
        public void CornersAtDisplayRect_FullScreenContent()
        {
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 400f, 800f, 64f, 0f, 0f, 400f, 800f, 2f);
            AssertCircle(info.TopLeft, 32, 32, 32);
            AssertCircle(info.TopRight, 32, 32, 32);
            AssertCircle(info.BottomRight, 32, 32, 32);
            AssertCircle(info.BottomLeft, 32, 32, 32);
            Assert.False(info.IsEstimated);
            AssertNear(32, info.MaxRadius, 0.0001);
        }

        [Fact]
        public void CornersAtDisplayRect_LetterboxedBelowCutout()
        {
            /* Content starts 40 dp (80 px) below the display's top: the top circles' centers lie above it */
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 400f, 800f, 64f, 0f, 80f, 400f, 800f, 2f);
            Assert.True(info.TopLeft.B < 0f);
            Assert.True(info.TopRight.B < 0f);
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(info.TopLeft, 0f));
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(info.TopRight, 0f));
            AssertCircle(info.BottomRight, 32, 32, 32);
            AssertCircle(info.BottomLeft, 32, 32, 32);
        }

        [Fact]
        public void CornersAtDisplayRect_LetterboxedLikeGalaxyA52s()
        {
            /* A letterbox of 31.3 dp, just under the 32 dp radius, leaves only a sliver at the top edge itself */
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 400f, 800f, 64f, 0f, 62.6f, 400f, 800f, 2f);
            Assert.True(GHScreenCornerGeometry.ClearanceAlongX(info.TopLeft, 0f) < 0.01f);
            Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(info.TopLeft, 1.9f));
            AssertCircle(info.BottomLeft, 32, 32, 32);
        }

        [Fact]
        public void CornersAtDisplayRect_SplitScreenTopHalf()
        {
            /* Content in the display's top half: the bottom circles lie far below it */
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 400f, 800f, 64f, 0f, 0f, 400f, 400f, 2f);
            AssertCircle(info.TopLeft, 32, 32, 32);
            AssertCircle(info.TopRight, 32, 32, 32);
            Assert.True(info.BottomLeft.B < 0f);
            Assert.True(info.BottomRight.B < 0f);
            float d;
            for (d = 0f; d <= 40f; d += 5f)
            {
                Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(info.BottomLeft, d));
                Assert.Equal(0f, GHScreenCornerGeometry.ClearanceAlongX(info.BottomRight, d));
            }
            Assert.Equal(0f, GHScreenCornerGeometry.DiagonalClearance(info.BottomLeft));
        }

        [Theory]
        [InlineData("iPad8,1", 18)]
        [InlineData("iPad8,12", 18)]
        [InlineData("iPad13,2", 18)]
        [InlineData("iPad13,11", 18)]
        [InlineData("iPad13,17", 18)]   /* Air 5th generation */
        [InlineData("iPad13,18", 25)]   /* iPad 10th generation, next to it */
        [InlineData("iPad14,2", 21.5)]
        [InlineData("iPad14,3", 18)]
        [InlineData("iPad14,11", 18)]
        [InlineData("iPad15,6", 18)]
        [InlineData("iPad15,7", 25)]    /* iPad A16 */
        [InlineData("iPad16,2", 21.5)]
        [InlineData("iPad16,6", 30)]
        [InlineData("iPad16,8", 18)]
        [InlineData("iPad17,4", 30)]
        [InlineData("iPad19,2", 47)]
        [InlineData("iPad99,1", 32)]    /* Not in the table */
        [InlineData("iPad17,5", 32)]
        [InlineData("iPad", 32)]
        [InlineData("iPad13,", 32)]
        [InlineData("arm64", 32)]       /* The simulator */
        [InlineData("", 32)]
        [InlineData(null, 32)]
        public void GetIPadCornerRadius_ByModel(string model, float expected)
        {
            Assert.Equal(expected, GHScreenCorners.GetIPadCornerRadius(model));
        }

        [Theory]
        [InlineData(18, 8.3)]
        [InlineData(21.5, 10.9)]
        [InlineData(25, 13.6)]
        [InlineData(30, 17.5)]
        [InlineData(47, 31.4)]
        public void IPadFirstRowShift_FollowsTheRadius(float radius, double expectedShift)
        {
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 820f, 1180f, radius, 0f, 0f, 820f, 1160f, 1f);
            AssertNear(expectedShift, GHScreenCornerGeometry.ShiftAlongX(info.TopLeft, 2.5f, 2.5f), 0.1);
            AssertNear(expectedShift, GHScreenCornerGeometry.ShiftAlongX(info.TopRight, 2.5f, 2.5f), 0.1);
        }

        [Fact]
        public void GetIPadDisplayZoomFactor_IsOneWithoutDisplayZoom()
        {
            Assert.Equal(1f, GHScreenCorners.GetIPadDisplayZoomFactor(1180, 2360));
            Assert.Equal(1f, GHScreenCorners.GetIPadDisplayZoomFactor(0, 2360));
            Assert.Equal(1f, GHScreenCorners.GetIPadDisplayZoomFactor(1180, 0));
            AssertNear(1.2, GHScreenCorners.GetIPadDisplayZoomFactor(1416, 2360), 0.0001);
        }

        [Fact]
        public void CornersAtDisplayRect_IPadStatusBarHidden()
        {
            /* An 834 x 1194 pt iPad window whose safe area is only the 20 pt home indicator: the first row moves, the second does not */
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 834f, 1194f, 32f, 0f, 0f, 834f, 1174f, 1f);
            AssertCircle(info.TopLeft, 32, 32, 32);
            AssertCircle(info.BottomLeft, 32, 12, 32);
            AssertNear(19.1, GHScreenCornerGeometry.ShiftAlongX(info.TopLeft, 2.5f, 2.5f), 0.1);
            Assert.Equal(0f, GHScreenCornerGeometry.ShiftAlongX(info.TopLeft, 27.6f, 2.5f));
        }

        [Fact]
        public void CornersAtDisplayRect_IPadStatusBarShown()
        {
            /* The same window with a 24 pt status bar above the content: nothing at the top moves */
            GHDisplayCornerInfo info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, 834f, 1194f, 32f, 0f, 24f, 834f, 1174f, 1f);
            AssertCircle(info.TopLeft, 32, 8, 32);
            Assert.Equal(0f, GHScreenCornerGeometry.ShiftAlongX(info.TopLeft, 2.5f, 2.5f));
        }
    }
}
