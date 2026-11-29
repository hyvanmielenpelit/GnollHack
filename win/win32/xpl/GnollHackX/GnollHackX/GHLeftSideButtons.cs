using System;

#if GNH_MAUI
namespace GnollHackM
#else
namespace GnollHackX
#endif
{
    /* Which left-side buttons the game page shows: as many as fit above the here and message windows at the sizes the
       settings allow, whatever they show now, never fewer than two, chosen in priority order. The game page draws them
       in its own order, which is independent */
    public static class GHLeftSideButtons
    {
        public const int Skills = 1 << 0;
        public const int Polearm = 1 << 1;
        public const int WieldLast = 1 << 2;
        public const int Monster = 1 << 3;
        public const int Effects = 1 << 4;

        public const int MinimumShown = 2;

        private static readonly int[] _priority = { WieldLast, Effects, Monster, Polearm, Skills };

        /* Buttons whose bottoms, firstTop + n * stride, stay at or above limitBottom; at least MinimumShown */
        public static int GetCapacity(float firstTop, float limitBottom, float stride)
        {
            if (!(stride > 0f) || float.IsNaN(firstTop) || float.IsNaN(limitBottom))
                return MinimumShown;
            float fits = (limitBottom - firstTop) / stride + 0.001f;
            if (!(fits > MinimumShown))
                return MinimumShown;
            return fits >= _priority.Length ? _priority.Length : (int)fits;
        }

        /* The available buttons kept by priority, up to capacity, as a mask of the constants above */
        public static int Select(int available, int capacity)
        {
            int shown = 0;
            int count = 0;
            int i;
            for (i = 0; i < _priority.Length && count < capacity; i++)
            {
                if ((available & _priority[i]) != 0)
                {
                    shown |= _priority[i];
                    count++;
                }
            }
            return shown;
        }

        /* Top of the auto-placed message window showing messageRows rows above bottomReserved; mirrors its placement in
           the game page */
        public static float GetMessageWindowTop(float canvasHeight, float rowHeight, int messageRows, float bottomReserved)
        {
            return canvasHeight - rowHeight * messageRows - bottomReserved;
        }

        /* Top of an auto-placed here window holding maximumRows rows; mirrors its placement in the game page */
        public static float GetMaximumHereWindowTop(float messageWindowTop, float rowHeight, int maximumRows, float verticalExtra)
        {
            return messageWindowTop - rowHeight * maximumRows - verticalExtra;
        }
    }
}
