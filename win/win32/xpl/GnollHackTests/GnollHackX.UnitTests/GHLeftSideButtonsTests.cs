using System;
using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHLeftSideButtons: the capacity with its floor of two and cap of five, priority selection, and the
       message and maximum here window tops; and GHLeftSideCorner: its rows, places and limits. */
    public class GHLeftSideButtonsTests
    {
        private const int All = GHLeftSideButtons.Skills | GHLeftSideButtons.Polearm | GHLeftSideButtons.WieldLast
            | GHLeftSideButtons.Monster | GHLeftSideButtons.Effects;

        [Theory]
        [InlineData(0f)]
        [InlineData(1f)]
        [InlineData(2f)]
        [InlineData(-3f)]
        public void GetCapacity_RoomForTwoOrFewer_ReturnsTwo(float buttons)
        {
            Assert.Equal(2, GHLeftSideButtons.GetCapacity(100f, 100f + buttons * 40f, 40f));
        }

        [Theory]
        [InlineData(3f, 3)]
        [InlineData(3.99f, 3)]
        [InlineData(4f, 4)]
        [InlineData(5f, 5)]
        [InlineData(9f, 5)]
        public void GetCapacity_CountsWholeButtons_UpToFive(float buttons, int expected)
        {
            Assert.Equal(expected, GHLeftSideButtons.GetCapacity(100f, 100f + buttons * 40f, 40f));
        }

        [Fact]
        public void GetCapacity_ExactFits_AreNotLostToRounding()
        {
            int k;
            float stride;
            for (k = 3; k <= 5; k++)
            {
                for (stride = 10.3f; stride < 200f; stride += 7.77f)
                {
                    Assert.Equal(k, GHLeftSideButtons.GetCapacity(123.456f, 123.456f + k * stride, stride));
                }
            }
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-1f)]
        [InlineData(float.NaN)]
        public void GetCapacity_InvalidStride_ReturnsTwo(float stride)
        {
            Assert.Equal(2, GHLeftSideButtons.GetCapacity(100f, 500f, stride));
        }

        [Fact]
        public void Select_AllAvailable_FillsByPriority()
        {
            int two = GHLeftSideButtons.WieldLast | GHLeftSideButtons.Effects;
            int three = two | GHLeftSideButtons.Monster;
            int four = three | GHLeftSideButtons.Polearm;
            Assert.Equal(two, GHLeftSideButtons.Select(All, 2));
            Assert.Equal(three, GHLeftSideButtons.Select(All, 3));
            Assert.Equal(four, GHLeftSideButtons.Select(All, 4));
            Assert.Equal(All, GHLeftSideButtons.Select(All, 5));
        }

        [Theory]
        [InlineData(GHLeftSideButtons.Polearm | GHLeftSideButtons.Skills | GHLeftSideButtons.Monster,
            GHLeftSideButtons.Monster | GHLeftSideButtons.Polearm)]
        [InlineData(GHLeftSideButtons.Polearm | GHLeftSideButtons.WieldLast | GHLeftSideButtons.Effects,
            GHLeftSideButtons.WieldLast | GHLeftSideButtons.Effects)]
        [InlineData(GHLeftSideButtons.Polearm | GHLeftSideButtons.Skills,
            GHLeftSideButtons.Polearm | GHLeftSideButtons.Skills)]
        public void Select_CapacityTwo_KeepsHighestPriority(int available, int expected)
        {
            Assert.Equal(expected, GHLeftSideButtons.Select(available, 2));
        }

        [Fact]
        public void Select_NothingAvailable_ShowsNothing()
        {
            Assert.Equal(0, GHLeftSideButtons.Select(0, 5));
        }

        [Fact]
        public void Select_CapacityAboveAvailable_ShowsAllAvailable()
        {
            int available = GHLeftSideButtons.Monster | GHLeftSideButtons.Effects;
            Assert.Equal(available, GHLeftSideButtons.Select(available, 5));
        }

        [Fact]
        public void GetMessageWindowTop_SubtractsRowsAndReserved()
        {
            Assert.Equal(780f, GHLeftSideButtons.GetMessageWindowTop(1000f, 20f, 5, 120f));
        }

        [Fact]
        public void GetMaximumHereWindowTop_SubtractsRowsAndExtra()
        {
            Assert.Equal(290f, GHLeftSideButtons.GetMaximumHereWindowTop(500f, 20f, 9, 30f));
        }

        /* Buttons of 80 with labels of 20 and gaps of 10, so rows and context buttons are 110 apart and columns 90; the
           rightmost column is 900 to 980 of a screen 1000 wide */
        private static GHLeftSideCorner Corner(float contextBottom, float areaLeft = 85f)
        {
            return GHLeftSideCorner.Create(50f, areaLeft, 1000f, 900f, 80f, 20f, 10f, contextBottom, 110f);
        }

        [Fact]
        public void Corner_Default_IsUnused()
        {
            GHLeftSideCorner corner = new GHLeftSideCorner();
            Assert.False(corner.IsUsed);
            Assert.Equal(0, corner.Columns);
            Assert.Equal(0, corner.Places);
        }

        [Theory]
        [InlineData(600f, 2, 2)] /* 270 to 600 holds exactly three context buttons */
        [InlineData(900f, 2, 2)]
        [InlineData(589f, 1, 4)]
        [InlineData(100f, 1, 4)]
        public void Corner_TwoRowsOnlyWithThreeContextRowsBelow(float contextBottom, int rows, int columns)
        {
            GHLeftSideCorner corner = Corner(contextBottom);
            Assert.True(corner.IsUsed);
            Assert.Equal(rows, corner.Rows);
            Assert.Equal(columns, corner.Columns);
            Assert.Equal(50f + rows * 110f, corner.Bottom);
            Assert.Equal(900f - (columns - 1) * 90f, corner.Left);
        }

        [Theory]
        [InlineData(0f, 4)]
        [InlineData(260f, 4)] /* half of 740 is 370, exactly the four columns */
        [InlineData(262f, 3)]
        [InlineData(440f, 3)]
        [InlineData(442f, 2)]
        [InlineData(900f, 2)] /* never fewer than two */
        public void Corner_OneRow_TakesAtMostHalfTheWidth(float areaLeft, int places)
        {
            GHLeftSideCorner corner = Corner(100f, areaLeft);
            Assert.Equal(1, corner.Rows);
            Assert.Equal(places, corner.Columns);
            Assert.Equal(places, corner.Places);
        }

        [Fact]
        public void Corner_TwoRows_KeepFourPlacesWhateverTheWidth()
        {
            Assert.Equal(4, Corner(900f, 900f).Places);
        }

        [Theory]
        [InlineData(900f, 0, 900f, 50f)]
        [InlineData(900f, 1, 900f, 160f)]
        [InlineData(900f, 2, 810f, 50f)]
        [InlineData(900f, 3, 810f, 160f)]
        [InlineData(100f, 0, 900f, 50f)]
        [InlineData(100f, 1, 810f, 50f)]
        [InlineData(100f, 3, 630f, 50f)]
        public void Corner_FillsDownThenRightToLeft(float contextBottom, int index, float expectedLeft, float expectedTop)
        {
            float left, top;
            Corner(contextBottom).GetPlace(index, out left, out top);
            Assert.Equal(expectedLeft, left);
            Assert.Equal(expectedTop, top);
        }

        [Fact]
        public void Corner_TextLimit_IsTheBlockOnlyWhereTheTextCrossesIt()
        {
            GHLeftSideCorner corner = Corner(100f);
            Assert.Equal(corner.Left, corner.GetTextLimit(100f, 140f));
            Assert.Equal(810f, corner.GetTextLimit(155f, 200f)); /* in the gap below the row */
        }
    }
}
