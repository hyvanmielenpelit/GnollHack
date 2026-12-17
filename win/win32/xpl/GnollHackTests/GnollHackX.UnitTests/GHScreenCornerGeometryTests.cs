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
            AssertNear(22.5, GHScreenCornerGeometry.ShiftAlongX(c, 1.9f + 0.25f * 17f, 1.9f), 0.1);
        }

        [Fact]
        public void ShiftAlongX_Pixel6aStatusBarRow()
        {
            GHCornerCircle c = new GHCornerCircle(17.9f, 17.9f, 17.9f);
            AssertNear(5.5, GHScreenCornerGeometry.ShiftAlongX(c, 1.9f + 0.25f * 17f, 1.9f), 0.1);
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
    }
}
