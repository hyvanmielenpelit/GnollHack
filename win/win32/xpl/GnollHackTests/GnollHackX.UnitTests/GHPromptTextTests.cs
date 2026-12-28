using System.Text.RegularExpressions;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHPromptText: what the patterns accept, the reasons for refused text, and the punctuation
       of on-screen keyboards. */
    public class GHPromptTextTests
    {
        private static readonly Regex Printable = new Regex(GHPromptText.PrintableAsciiPattern);
        private static readonly Regex Letters = new Regex(@"^[A-Za-z]{0,10}$");

        [Theory]
        [InlineData("$\")[8=%?+!/(9*7`0_")]
        [InlineData("$\")[8=%?+!(/9*7`0_")]
        [InlineData(")[")]
        [InlineData("")]
        public void PrintableAscii_AcceptsPackOrders(string text)
        {
            Assert.Matches(Printable, text);
            Assert.Equal("", GHPromptText.GetRejectionReason(Printable, text));
        }

        [Fact]
        public void PrintableAscii_AcceptsEveryPrintableCharacterAndNoOther()
        {
            int i;
            for (i = 0; i < 256; i++)
                Assert.Equal(i >= 32 && i < 127, Printable.IsMatch("a" + (char)i + "a"));
        }

        [Theory]
        [InlineData("don't")]
        [InlineData("don\u2019t")]
        [InlineData("Bork's dog")]
        [InlineData("-5")]
        [InlineData("*")]
        [InlineData("?")]
        public void General_AcceptsWordsAndLevels(string text)
        {
            Assert.Matches(GHPromptText.GeneralPattern, GHPromptText.NormalizePunctuation(text));
        }

        [Fact]
        public void General_AcceptsItsListOnly()
        {
            const string punctuation = "_ $*&.,<>=?!#(:;)+-'";
            Regex general = new Regex(GHPromptText.GeneralPattern);
            int i;
            for (i = 0; i < 256; i++)
            {
                char c = (char)i;
                bool isListed = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || punctuation.IndexOf(c) >= 0;
                Assert.Equal(isListed, general.IsMatch("a" + c + "a"));
            }
        }

        [Theory]
        [InlineData("<50%", true)]
        [InlineData(">=50", true)]
        [InlineData("-10", true)]
        [InlineData("+5 ", true)]
        [InlineData("abc", false)]
        [InlineData("50/2", false)]
        public void Threshold_AcceptsNumbersWithComparisonAndPercent(string text, bool isAccepted)
        {
            Assert.Equal(isAccepted, Regex.IsMatch(text, GHPromptText.ThresholdPattern));
        }

        [Theory]
        [InlineData("^You (hear|see) [a-z]+\\.$")]
        [InlineData("\" blessed \"")]
        [InlineData("\")[%/`")]
        [InlineData("10 top/2 around/own")]
        [InlineData("@")]
        public void PrintableAscii_AcceptsPatternsAndSymbols(string text)
        {
            Assert.Matches(Printable, text);
        }

        [Theory]
        [InlineData("\u00E9", "\u00E9")]
        [InlineData("a\u00E9b\u00E9", "\u00E9")]
        [InlineData("x\U0001F600", "\U0001F600")]
        public void Reason_NamesOneCharacterOnce(string text, string character)
        {
            Assert.Equal("This character cannot be used here: " + character, GHPromptText.GetRejectionReason(Printable, text));
        }

        [Fact]
        public void Reason_NamesSpaceInWords()
        {
            Assert.Equal("This character cannot be used here: space", GHPromptText.GetRejectionReason(Letters, "a b"));
        }

        [Fact]
        public void Reason_ListsSeveralCharactersUpToALimit()
        {
            Assert.Equal("These characters cannot be used here: [ %", GHPromptText.GetRejectionReason(Letters, "[a%["));
            Assert.Equal("These characters cannot be used here: 1 2 3 4 5 6 7 8", GHPromptText.GetRejectionReason(Letters, "12345678"));
            Assert.Equal("These characters cannot be used here: 1 2 3 4 5 6 7 8 ...", GHPromptText.GetRejectionReason(Letters, "123456789"));
        }

        [Fact]
        public void Reason_ReportsLengthWhenEveryCharacterIsAllowed()
        {
            Assert.Equal("", GHPromptText.GetRejectionReason(Printable, new string('a', 128)));
            Assert.Equal("The text is too long.", GHPromptText.GetRejectionReason(Printable, new string('a', 129)));
        }

        [Fact]
        public void Reason_IsEmptyWithoutPatternOrText()
        {
            Assert.Equal("", GHPromptText.GetRejectionReason(null, "\u00E9"));
            Assert.Equal("", GHPromptText.GetRejectionReason(Printable, null));
        }

        [Fact]
        public void Normalize_ReplacesTypographicPunctuationOnly()
        {
            Assert.Equal("''\"\"---", GHPromptText.NormalizePunctuation("\u2018\u2019\u201C\u201D\u2013\u2014"));
            Assert.Equal("$\")[8=%?+!/(9*7`0_", GHPromptText.NormalizePunctuation("$\u201D)[8=%?+!/(9*7`0_"));
            Assert.Equal("\u00E9", GHPromptText.NormalizePunctuation("\u00E9"));
            Assert.Null(GHPromptText.NormalizePunctuation(null));
        }
    }
}
