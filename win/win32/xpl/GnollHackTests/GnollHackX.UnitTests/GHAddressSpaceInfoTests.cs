using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHAddressSpaceWalk and GHAddressSpaceInfo: gap arithmetic, the walk's end, buckets and the log text */
    public class GHAddressSpaceInfoTests
    {
        private const ulong Mb = 1024UL * 1024UL;
        private const ulong Min = 0x100000000UL;
        private const ulong Max = 0x358000000UL;

        [Fact]
        public void EmptySpace_IsOneGap()
        {
            GHAddressSpaceInfo info = new GHAddressSpaceWalk(Min, Max).Finish(true);
            Assert.Equal(Max - Min, info.FreeBytes);
            Assert.Equal(Max - Min, info.LargestFreeBytes);
            Assert.Equal(0, info.RegionCount);
        }

        [Fact]
        public void SharedRegionOnly_LeavesTheTwoUsableParts()
        {
            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(Min, Max);
            Assert.True(walk.AddRegion(0x180000000UL, 0x180000000UL));
            GHAddressSpaceInfo info = walk.Finish(true);
            Assert.Equal(3456UL * Mb, info.FreeBytes);
            Assert.Equal(2048UL * Mb, info.LargestFreeBytes);
        }

        [Fact]
        public void AdjacentRegions_LeaveNoGapBetweenThem()
        {
            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(Min, Min + 100UL * Mb);
            Assert.True(walk.AddRegion(Min, 10UL * Mb));
            Assert.True(walk.AddRegion(Min + 10UL * Mb, 20UL * Mb));
            Assert.Equal(Min + 30UL * Mb, walk.NextAddress);
            GHAddressSpaceInfo info = walk.Finish(true);
            Assert.Equal(70UL * Mb, info.FreeBytes);
            Assert.Equal(2, info.RegionCount);
        }

        [Fact]
        public void RegionToTheEnd_LeavesNoGapAfterIt()
        {
            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(Min, Max);
            Assert.True(walk.AddRegion(Min, Max - Min + 5UL * Mb));
            GHAddressSpaceInfo info = walk.Finish(true);
            Assert.Equal(0UL, info.FreeBytes);
        }

        [Fact]
        public void RegionPastTheEndOrBehindTheWalk_IsRefused()
        {
            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(Min, Max);
            Assert.False(walk.AddRegion(Max, Mb));
            Assert.True(walk.AddRegion(Min, 10UL * Mb));
            Assert.False(walk.AddRegion(Min, 10UL * Mb));
            Assert.False(walk.AddRegion(Min + 10UL * Mb, 0UL));
            Assert.Equal(1, walk.RegionCount);
        }

        [Fact]
        public void IncompleteWalk_DoesNotCountTheRest()
        {
            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(Min, Max);
            Assert.True(walk.AddRegion(Min + 5UL * Mb, Mb));
            GHAddressSpaceInfo info = walk.Finish(false);
            Assert.Equal(5UL * Mb, info.FreeBytes);
            Assert.Equal("unknown", info.GetLargestFreeBucket());
            Assert.EndsWith(", incomplete", info.ToLogText("game start", 1L));
        }

        [Theory]
        [InlineData(63UL, "<64 MB")]
        [InlineData(64UL, "64-256 MB")]
        [InlineData(256UL, "256-512 MB")]
        [InlineData(512UL, "512-1024 MB")]
        [InlineData(1024UL, "1024 MB+")]
        public void LargestGap_IsBucketed(ulong megabytes, string expected)
        {
            GHAddressSpaceInfo info = new GHAddressSpaceWalk(Min, Min + megabytes * Mb).Finish(true);
            Assert.Equal(expected, info.GetLargestFreeBucket());
        }

        [Fact]
        public void LogText_FitsBeforeTheMcpCut()
        {
            GHAddressSpaceInfo info = new GHAddressSpaceWalk(Min, Max).Finish(true);
            info.RegionCount = 19999;
            string text = info.ToLogText("before tile sheets", 999L);
            Assert.Equal("Address space (before tile sheets): free 9600 MB, largest gap 9600 MB, limit 0x358000000, 19999 regions, 999 ms", text);
            Assert.True(text.Length <= 117);
        }
    }
}
