using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHTextHistory: newest first, a reused value moves to the top with its latest casing, values are trimmed,
       empty and control-character values are refused, the oldest entries drop past the capacity, removal ignores case,
       and the stored form round-trips and tolerates bad input. */
    public class GHTextHistoryTests
    {
        [Fact]
        public void Add_PutsNewestFirst()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("one");
            history.Add("two");
            history.Add("three");
            Assert.Equal(new[] { "three", "two", "one" }, history.Items);
        }

        [Fact]
        public void Add_ExistingValueMovesToTop()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("one");
            history.Add("two");
            Assert.True(history.Add("one"));
            Assert.Equal(new[] { "one", "two" }, history.Items);
        }

        [Fact]
        public void Add_SameValueFirstChangesNothing()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("one");
            Assert.False(history.Add("one"));
            Assert.Equal(1, history.Count);
        }

        [Fact]
        public void Add_IgnoresCaseAndKeepsLatestCasing()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("Elbereth");
            history.Add("other");
            Assert.True(history.Add("elbereth"));
            Assert.Equal(new[] { "elbereth", "other" }, history.Items);
        }

        [Fact]
        public void Add_Trims()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("  word  ");
            Assert.Equal(new[] { "word" }, history.Items);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("a\nb")]
        [InlineData("a\tb")]
        [InlineData("a\u007Fb")]
        public void Add_RefusesEmptyAndControlCharacters(string value)
        {
            GHTextHistory history = new GHTextHistory(5);
            Assert.False(history.Add(value));
            Assert.Equal(0, history.Count);
        }

        [Fact]
        public void Add_DropsOldestPastCapacity()
        {
            GHTextHistory history = new GHTextHistory(3);
            history.Add("1");
            history.Add("2");
            history.Add("3");
            history.Add("4");
            Assert.Equal(new[] { "4", "3", "2" }, history.Items);
        }

        [Fact]
        public void Remove_IgnoresCase()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("Elbereth");
            history.Add("other");
            Assert.True(history.Remove("ELBERETH"));
            Assert.False(history.Remove("missing"));
            Assert.Equal(new[] { "other" }, history.Items);
        }

        [Fact]
        public void Clear_EmptiesTheList()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("one");
            history.Clear();
            Assert.Equal(0, history.Count);
        }

        [Fact]
        public void SerializeAndParse_RoundTrip()
        {
            GHTextHistory history = new GHTextHistory(5);
            history.Add("one");
            history.Add("two words");
            history.Add("Three!");
            GHTextHistory parsed = GHTextHistory.Parse(history.Serialize(), 5);
            Assert.Equal(history.Items, parsed.Items);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("\n\n")]
        public void Parse_EmptyInputGivesEmptyHistory(string serialized)
        {
            Assert.Equal(0, GHTextHistory.Parse(serialized, 5).Count);
        }

        [Fact]
        public void Parse_AppliesAddRules()
        {
            GHTextHistory parsed = GHTextHistory.Parse("new\r\n\nOLD\n  old  \nolder\noldest", 3);
            Assert.Equal(new[] { "new", "OLD", "older" }, parsed.Items);
        }
    }
}
