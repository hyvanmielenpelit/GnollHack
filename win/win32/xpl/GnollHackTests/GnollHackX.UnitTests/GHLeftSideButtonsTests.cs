using System;
using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHLeftSideButtons: the capacity with its floor of two and cap of five, priority selection, and the
       message and maximum here window tops. */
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
    }
}
