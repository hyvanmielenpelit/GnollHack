using GnollHackX;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHReplayCollectionModes: the mode each variable value names, and each mode's name. */
    public class GHReplayCollectionModeTests
    {
        [Theory]
        [InlineData(null, GHReplayCollectionMode.Engine)]
        [InlineData("", GHReplayCollectionMode.Engine)]
        [InlineData("engine", GHReplayCollectionMode.Engine)]
        [InlineData("keep", GHReplayCollectionMode.Engine)]
        [InlineData("all", GHReplayCollectionMode.All)]
        [InlineData(" ALL ", GHReplayCollectionMode.All)]
        [InlineData("none", GHReplayCollectionMode.None)]
        [InlineData("None", GHReplayCollectionMode.None)]
        public void Parse_NamesTheMode(string value, GHReplayCollectionMode expected)
        {
            Assert.Equal(expected, GHReplayCollectionModes.Parse(value));
        }

        [Theory]
        [InlineData(GHReplayCollectionMode.Engine, "engine")]
        [InlineData(GHReplayCollectionMode.All, "all")]
        [InlineData(GHReplayCollectionMode.None, "none")]
        public void NameOf_RoundTripsThroughParse(GHReplayCollectionMode mode, string name)
        {
            Assert.Equal(name, GHReplayCollectionModes.NameOf(mode));
            Assert.Equal(mode, GHReplayCollectionModes.Parse(name));
        }
    }
}
