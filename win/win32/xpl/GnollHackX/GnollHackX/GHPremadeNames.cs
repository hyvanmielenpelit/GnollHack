using System;
using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* Names the name page offers to a controller player: one of the base names, optionally followed by a number from 1
       to MaxNumber. Role names and "wizard" are left out. Every result matches the page's rule ^[A-Za-z0-9_]{1,31}$. */
    public static class GHPremadeNames
    {
        public const int MaxNumber = 99;

        private static readonly string[] _names =
        {
            "Adventurer", "Wanderer", "Explorer", "Seeker", "Wayfarer", "Delver", "Stranger", "Pilgrim"
        };

        public static int Count { get { return _names.Length; } }

        /* index wraps around the list */
        public static string GetBaseName(int index)
        {
            return _names[Wrap(index)];
        }

        /* number 0 is none; numbers outside 0..MaxNumber are clamped */
        public static string Format(int index, int number)
        {
            int n = ClampNumber(number);
            string name = GetBaseName(index);
            return n == 0 ? name : name + n.ToString(CultureInfo.InvariantCulture);
        }

        /* A base name in any case, followed by nothing or by 1..MaxNumber without a leading zero; surrounding white
           space is ignored */
        public static bool TryParse(string text, out int index, out int number)
        {
            index = 0;
            number = 0;
            if (text == null)
                return false;
            string trimmed = text.Trim();
            int i;
            for (i = 0; i < _names.Length; i++)
            {
                string name = _names[i];
                if (trimmed.Length < name.Length
                    || string.Compare(trimmed, 0, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) != 0)
                    continue;
                string rest = trimmed.Substring(name.Length);
                if (rest.Length == 0)
                {
                    index = i;
                    return true;
                }
                int value;
                if (rest.Length <= 2 && rest[0] >= '1' && rest[0] <= '9'
                    && int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out value)
                    && value <= MaxNumber)
                {
                    index = i;
                    number = value;
                    return true;
                }
            }
            return false;
        }

        /* dir -1 or +1; wraps */
        public static int StepIndex(int index, int dir)
        {
            return Wrap(index + dir);
        }

        /* dir -1 or +1; stays within 0 (none) and MaxNumber */
        public static int StepNumber(int number, int dir)
        {
            return ClampNumber(number + dir);
        }

        /* The name page's hint strip: Y for the name, LT/RT for another name, LB/RB for the number */
        public static void AddHints(List<GHGamepadHint> hints)
        {
            if (hints == null)
                return;
            hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Name", false));
            hints.Add(GHGamepadHint.Pair(GHGamepadButton.LT, GHGamepadButton.RT, "Other Name"));
            hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RB, "Number"));
        }

        private static int Wrap(int index)
        {
            int count = _names.Length;
            int r = index % count;
            return r < 0 ? r + count : r;
        }

        private static int ClampNumber(int number)
        {
            return number < 0 ? 0 : number > MaxNumber ? MaxNumber : number;
        }
    }
}
