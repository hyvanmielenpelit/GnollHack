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

    /* Where the left-side buttons go in the top-right corner: a block of two by two places when at least three rows of
       context buttons fit below it, otherwise one row of two to four, as many as fit in half the width beside the orbs, so
       that the pets keep the other half. Its size does not depend on which buttons show, so nothing laid out around it
       moves when they come and go. In pixels; the default value is an unused corner */
    public struct GHLeftSideCorner
    {
        public const int MaximumPlaces = 4;
        public const int MinimumContextRows = 3;

        public bool IsUsed { get; private set; }
        public int Rows { get; private set; }
        public int Columns { get; private set; }
        public int Places { get { return Rows * Columns; } }
        public float Top { get; private set; }

        private float _rightColumnLeft;
        private float _columnStride;
        private float _rowStride;
        private float _spacing;

        public float Left { get { return GetColumnLeft(Columns - 1); } }
        /* Where the context buttons below the block may begin: its last row's bottom and the spacing */
        public float Bottom { get { return Top + Rows * _rowStride; } }

        /* areaLeft and areaRight are the width the block shares with the pets: the orbs' right edge, or the screen's left
           edge without orbs, and the screen's right edge. rightColumnLeft, spacing, contextBottom and contextStride are the
           context buttons': the left edge of their rightmost column, the gap between two, the bottom of the lowest and the
           distance from one to the next */
        public static GHLeftSideCorner Create(float top, float areaLeft, float areaRight, float rightColumnLeft, float buttonSize,
            float labelHeight, float spacing, float contextBottom, float contextStride)
        {
            GHLeftSideCorner corner = new GHLeftSideCorner();
            corner.IsUsed = true;
            corner.Top = top;
            corner._rightColumnLeft = rightColumnLeft;
            corner._columnStride = buttonSize + spacing;
            corner._rowStride = buttonSize + labelHeight + spacing;
            corner._spacing = spacing;
            corner.Rows = 2;
            corner.Columns = 2;
            if (contextBottom + spacing - corner.Bottom < MinimumContextRows * contextStride - 0.01f)
            {
                corner.Rows = 1;
                float blockLeftLimit = areaRight - (areaRight - areaLeft) / 2;
                corner.Columns = MaximumPlaces;
                while (corner.Columns > GHLeftSideButtons.MinimumShown && corner.Left < blockLeftLimit - 0.01f)
                    corner.Columns--;
            }
            return corner;
        }

        private float GetColumnLeft(int column)
        {
            return _rightColumnLeft - column * _columnStride;
        }

        /* The place of the index-th shown button: down each column, and the columns from right to left */
        public void GetPlace(int index, out float left, out float top)
        {
            int rows = Math.Max(1, Rows);
            left = GetColumnLeft(index / rows);
            top = Top + (index % rows) * _rowStride;
        }

        /* The right limit of a text in the band: the block where the band crosses it, else two columns of context buttons */
        public float GetTextLimit(float bandTop, float bandBottom)
        {
            return bandTop < Bottom - _spacing && bandBottom > Top ? Left : GetColumnLeft(1);
        }
    }
}
