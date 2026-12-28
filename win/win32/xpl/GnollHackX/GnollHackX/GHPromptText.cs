using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace GnollHackX
{
    /* What the game's text prompts accept, and what they tell about text they refuse */
    public static class GHPromptText
    {
        /* For prompts whose text the engine checks itself, reporting what is wrong with it */
        public const string PrintableAsciiPattern = @"^[ -~]{0,128}$";

        /* For names, engravings and other words */
        public const string GeneralPattern = @"^[A-Za-z0-9_ $*&.,<>=?!#(:;)+\-']{0,128}$";

        /* For a number with an optional comparison and percent sign, such as <=50% */
        public const string ThresholdPattern = @"^[0-9<>=+\-% ]{0,32}$";

        private const int MaxListedCharacters = 8;

        /* Turns the curly quotes and long dashes of on-screen keyboards into the ASCII the engine reads */
        public static string NormalizePunctuation(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            return text.Replace('\u2018', '\'').Replace('\u2019', '\'').Replace('\u201C', '"').Replace('\u201D', '"')
                .Replace('\u2013', '-').Replace("\u2014", "--");
        }

        /* Why the pattern refuses the text; empty if it does not. The pattern is one character class with a maximum
           length, so each character can be tested alone. */
        public static string GetRejectionReason(Regex regex, string text)
        {
            if (regex == null || string.IsNullOrEmpty(text) || regex.IsMatch(text))
                return "";

            List<string> rejected = new List<string>();
            TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(text);
            while (elements.MoveNext())
            {
                string element = elements.GetTextElement();
                string name = element == " " ? "space" : element;
                if (!regex.IsMatch(element) && !rejected.Contains(name))
                    rejected.Add(name);
            }

            if (rejected.Count == 0)
                return "The text is too long.";
            if (rejected.Count == 1)
                return "This character cannot be used here: " + rejected[0];
            if (rejected.Count > MaxListedCharacters)
                return "These characters cannot be used here: " + string.Join(" ", rejected.GetRange(0, MaxListedCharacters)) + " ...";
            return "These characters cannot be used here: " + string.Join(" ", rejected);
        }
    }
}
