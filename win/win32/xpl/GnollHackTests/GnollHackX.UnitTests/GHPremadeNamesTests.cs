using System.Collections.Generic;
using System.Text.RegularExpressions;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHPremadeNames: the list and its order, formatting with and without a number, parsing in any case with the
       number rules, wrapping name steps and clamped number steps, the name page's rule for every result, and the hint
       strip's entries. */
    public class GHPremadeNamesTests
    {
        private static readonly Regex NameRule = new Regex(@"^[A-Za-z0-9_]{1,31}$");

        [Fact]
        public void List_IsTheEightNamesInOrder()
        {
            string[] expected = { "Adventurer", "Wanderer", "Explorer", "Seeker", "Wayfarer", "Delver", "Stranger", "Pilgrim" };
            Assert.Equal(expected.Length, GHPremadeNames.Count);
            int i;
            for (i = 0; i < expected.Length; i++)
                Assert.Equal(expected[i], GHPremadeNames.GetBaseName(i));
        }

        [Fact]
        public void Format_AddsTheNumberAndClampsIt()
        {
            Assert.Equal("Explorer", GHPremadeNames.Format(2, 0));
            Assert.Equal("Explorer3", GHPremadeNames.Format(2, 3));
            Assert.Equal("Explorer99", GHPremadeNames.Format(2, 150));
            Assert.Equal("Explorer", GHPremadeNames.Format(2, -4));
            Assert.Equal("Pilgrim", GHPremadeNames.Format(-1, 0));
        }

        [Theory]
        [InlineData("Explorer3", 2, 3)]
        [InlineData(" explorer ", 2, 0)]
        [InlineData("PILGRIM99", 7, 99)]
        [InlineData("Adventurer", 0, 0)]
        [InlineData("Delver1", 5, 1)]
        public void TryParse_AcceptsPremadeNames(string text, int index, int number)
        {
            int i, n;
            Assert.True(GHPremadeNames.TryParse(text, out i, out n));
            Assert.Equal(index, i);
            Assert.Equal(number, n);
        }

        [Theory]
        [InlineData("Explorer0")]
        [InlineData("Explorer03")]
        [InlineData("Explorer100")]
        [InlineData("Explorer3a")]
        [InlineData("Explore")]
        [InlineData("Bob")]
        [InlineData("")]
        [InlineData(null)]
        public void TryParse_RejectsOtherText(string text)
        {
            int i, n;
            Assert.False(GHPremadeNames.TryParse(text, out i, out n));
        }

        [Fact]
        public void StepIndex_Wraps()
        {
            Assert.Equal(0, GHPremadeNames.StepIndex(7, 1));
            Assert.Equal(7, GHPremadeNames.StepIndex(0, -1));
            Assert.Equal(3, GHPremadeNames.StepIndex(2, 1));
            Assert.Equal(2, GHPremadeNames.StepIndex(2, 0));
        }

        [Fact]
        public void StepNumber_StaysWithinNoneAndMax()
        {
            Assert.Equal(0, GHPremadeNames.StepNumber(0, -1));
            Assert.Equal(1, GHPremadeNames.StepNumber(0, 1));
            Assert.Equal(99, GHPremadeNames.StepNumber(99, 1));
            Assert.Equal(0, GHPremadeNames.StepNumber(1, -1));
            Assert.Equal(42, GHPremadeNames.StepNumber(42, 0));
        }

        [Fact]
        public void EveryResult_MeetsTheNameRuleAndParsesBack()
        {
            int i, n;
            for (i = 0; i < GHPremadeNames.Count; i++)
            {
                for (n = 0; n <= GHPremadeNames.MaxNumber; n++)
                {
                    string name = GHPremadeNames.Format(i, n);
                    Assert.Matches(NameRule, name);
                    int pi, pn;
                    Assert.True(GHPremadeNames.TryParse(name, out pi, out pn));
                    Assert.Equal(i, pi);
                    Assert.Equal(n, pn);
                }
            }
        }

        [Fact]
        public void AddHints_NamesTheThreeControls()
        {
            List<GHGamepadHint> hints = new List<GHGamepadHint>();
            GHPremadeNames.AddHints(hints);
            Assert.Equal(3, hints.Count);

            Assert.Equal(GHGamepadButton.Y, hints[0].Button);
            Assert.False(hints[0].HasButton2);
            Assert.Equal("Name", hints[0].Label);

            Assert.Equal(GHGamepadButton.LT, hints[1].Button);
            Assert.True(hints[1].HasButton2);
            Assert.Equal(GHGamepadButton.RT, hints[1].Button2);
            Assert.Equal("Other Name", hints[1].Label);

            Assert.Equal(GHGamepadButton.LB, hints[2].Button);
            Assert.True(hints[2].HasButton2);
            Assert.Equal(GHGamepadButton.RB, hints[2].Button2);
            Assert.Equal("Number", hints[2].Label);

            foreach (GHGamepadHint hint in hints)
                Assert.False(hint.Hold);
        }
    }
}
