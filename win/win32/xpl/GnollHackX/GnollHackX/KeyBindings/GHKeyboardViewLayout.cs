using System;
using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* One keycap of the drawn keyboard in DIPs: its rectangle (an ISO Enter is an L whose lower part starts at
       NotchRight below NotchTop), the category band along its top, the corner text and the body label with the font
       sizes and baselines that make them fit */
    public sealed class GHKeyCapLayout
    {
        public GHPhysicalKey Key { get; internal set; }
        public GHKeyboardBlock Block { get; internal set; }
        public int Row { get; internal set; }
        public bool IsIsoEnter { get; internal set; }

        public float Left { get; internal set; }
        public float Top { get; internal set; }
        public float Right { get; internal set; }
        public float Bottom { get; internal set; }

        /* For an ISO Enter: the lower part spans NotchRight..Right from NotchTop down */
        public float NotchRight { get; internal set; }
        public float NotchTop { get; internal set; }

        public float BandBottom { get; internal set; }

        public string Corner { get; internal set; }
        public float CornerSize { get; internal set; }
        public float CornerLeft { get; internal set; }
        public float CornerTop { get; internal set; }
        public float CornerRight { get; internal set; }
        public float CornerBottom { get; internal set; }
        public float CornerBaseline { get; internal set; }

        /* An arrow key whose name does not fit: Corner is empty and the corner shows an arrow pointing CornerArrowDir,
           CornerSize high */
        public bool HasCornerArrow { get; internal set; }
        public GHMoveDir CornerArrowDir { get; internal set; }

        /* The body label's first line, and its second line when it wraps; both empty when there is no label or no
           room for one */
        public string Label { get; internal set; }
        public string LabelSecondLine { get; internal set; }
        public int LabelLineCount { get; internal set; }
        public float LabelSize { get; internal set; }
        public float LabelLeft { get; internal set; }
        public float LabelTop { get; internal set; }
        public float LabelRight { get; internal set; }
        public float LabelBottom { get; internal set; }
        public float LabelBaseline { get; internal set; }
        public float LabelSecondBaseline { get; internal set; }

        public float Width { get { return Right - Left; } }
        public float Height { get { return Bottom - Top; } }
        public float CenterX { get { return (Left + Right) / 2f; } }

        /* The vertical center of the cap's first row, where an ISO Enter's label sits */
        public float UpperBottom { get { return IsIsoEnter ? NotchTop : Bottom; } }

        public bool Contains(float x, float y)
        {
            if (x < Left || x >= Right || y < Top || y >= Bottom)
                return false;
            if (IsIsoEnter && y >= NotchTop && x < NotchRight)
                return false;
            return true;
        }
    }

    /* The area of one block of keys (function row, main block, navigation block, keypad) on the chassis, in DIPs */
    public sealed class GHKeyboardBlockArea
    {
        public GHKeyboardBlock Block { get; internal set; }
        public float Left { get; internal set; }
        public float Top { get; internal set; }
        public float Right { get; internal set; }
        public float Bottom { get; internal set; }
    }

    /* A recessed well on the chassis around one cluster of touching keys of a block, in DIPs: the union of the keys'
       grid cells grown by half a gap. Each contour is a closed outline of corner points x0, y0, x1, y1, ..., clockwise
       on the screen, with only horizontal and vertical edges; the arrow keys' well is an inverted T. */
    public sealed class GHKeyboardWell
    {
        private readonly List<GHPhysicalKey> _keys = new List<GHPhysicalKey>();
        private readonly List<float[]> _contours = new List<float[]>();

        public GHKeyboardBlock Block { get; internal set; }
        public float Left { get; internal set; }
        public float Top { get; internal set; }
        public float Right { get; internal set; }
        public float Bottom { get; internal set; }

        public IReadOnlyList<GHPhysicalKey> Keys { get { return _keys; } }
        public IReadOnlyList<float[]> Contours { get { return _contours; } }

        /* One contour with four corners */
        public bool IsRectangle { get { return _contours.Count == 1 && _contours[0].Length == 8; } }

        internal void AddKey(GHPhysicalKey key)
        {
            _keys.Add(key);
        }

        internal void AddContour(float[] corners)
        {
            _contours.Add(corners);
        }
    }

    /* The drawn keyboard's geometry in DIPs, apart from the painting: the chassis behind the keys, the key unit that
       fits the area, each cap's rectangle and the texts with their font sizes. The keyboard is aligned to the top left.
       A label is set at the largest size from the key's size down to MinLabelSize at which it fits on one line or
       wraps onto two; a single word may shrink to MinWordLabelSize; then the last line is ellipsized. A corner text
       that does not fit at MinCornerSize takes its key's shorter form or arrow, or shrinks to MinCornerShrinkSize. */
    public sealed class GHKeyboardViewLayout
    {
        public const float MinLabelSize = 11f;
        public const float MinWordLabelSize = 10f;
        public const float MaxLabelSize = 13f;
        public const float MinCornerSize = 11f;
        public const float MinCornerShrinkSize = 9f;
        public const float MaxCornerSize = 13f;
        public const float BandHeight = 4f;
        /* The chassis margin around the key grid */
        public const float ChassisInset = 6f;
        public const string Ellipsis = "\u2026";

        /* Line metrics as fractions of the font size: from a line's top to its baseline, from the baseline down, and
           from one baseline to the next of a two-line label */
        public const float TextAscentFactor = 0.76f;
        public const float TextDescentFactor = 0.21f;
        public const float LineSpacingFactor = 1.05f;

        private const float SizeStep = 0.5f;
        private const float SizeFactor = 0.26f;
        private const float GapFactor = 0.07f;
        private const float BandTextGap = 0.5f;
        /* Lato Bold is about this much wider than Lato Regular, for corners measured with the label measure */
        private const float CornerWidthFactor = 1.06f;
        /* Keys of a block this close in key units share a well: one gap at the nominal gap, so that the grouping depends
           only on the geometry */
        private const float WellTouchDistance = GapFactor + 0.001f;
        /* Half the nominal gap in key units: how far a well template grows its key cells */
        private const float NominalWellGrow = GapFactor / 2f;
        /* A power of two, so that scaling the well template cells up and the outline back down is exact */
        private const float WellTemplateScale = 64f;

        /* Outline edge directions, clockwise on the screen with y downward; a right turn adds one */
        private const int DirRight = 0;
        private const int DirDown = 1;
        private const int DirLeft = 2;
        private const int DirUp = 3;

        private readonly List<GHKeyCapLayout> _caps = new List<GHKeyCapLayout>();
        private readonly Dictionary<GHPhysicalKey, GHKeyCapLayout> _byKey = new Dictionary<GHPhysicalKey, GHKeyCapLayout>();
        private readonly List<GHKeyboardBlockArea> _blocks = new List<GHKeyboardBlockArea>();
        private readonly List<GHKeyboardWell> _wells = new List<GHKeyboardWell>();

        public float Width { get; private set; }
        public float Height { get; private set; }

        /* DIPs per key unit */
        public float Unit { get; private set; }
        public float Gap { get; private set; }
        /* The key grid's origin: ChassisInset inside the chassis */
        public float OffsetX { get; private set; }
        public float OffsetY { get; private set; }
        public GHKeyboardGeometry Geometry { get; private set; }

        /* The chassis rectangle; its top left corner is at 0, 0 */
        public float ChassisLeft { get; private set; }
        public float ChassisTop { get; private set; }
        public float ChassisRight { get; private set; }
        public float ChassisBottom { get; private set; }

        public IReadOnlyList<GHKeyCapLayout> Caps { get { return _caps; } }
        public IReadOnlyList<GHKeyboardBlockArea> Blocks { get { return _blocks; } }
        /* One well per cluster of touching keys, in the order of each cluster's first key in the geometry */
        public IReadOnlyList<GHKeyboardWell> Wells { get { return _wells; } }

        private GHKeyboardViewLayout()
        {
        }

        public bool TryGetCap(GHPhysicalKey key, out GHKeyCapLayout cap)
        {
            return _byKey.TryGetValue(key, out cap);
        }

        public bool Contains(GHPhysicalKey key)
        {
            return _byKey.ContainsKey(key);
        }

        /* The key under a point, None on a gap or outside */
        public GHPhysicalKey HitTest(float x, float y)
        {
            int i;
            for (i = 0; i < _caps.Count; i++)
            {
                if (_caps[i].Contains(x, y))
                    return _caps[i].Key;
            }
            return GHPhysicalKey.None;
        }

        /* The height the keyboard with its chassis takes at a width when the height does not limit it; 0 when the
           width has no room for it */
        public static float PreferredHeight(float width, GHKeyboardGeometry geometry)
        {
            if (geometry == null || geometry.Width <= 0f || geometry.Height <= 0f)
                return 0f;
            float inner = width - 2f * ChassisInset;
            if (inner <= 0f)
                return 0f;
            return inner * geometry.Height / geometry.Width + 2f * ChassisInset;
        }

        /* DIPs per key unit of the layout Build gives for an area: the largest unit at which the key grid fits inside
           the chassis inset on both axes; 0 when the area has no room for it */
        public static float FittedUnit(GHKeyboardGeometry geometry, float width, float height)
        {
            if (geometry == null || geometry.Width <= 0f || geometry.Height <= 0f)
                return 0f;
            float innerWidth = width - 2f * ChassisInset;
            float innerHeight = height - 2f * ChassisInset;
            if (innerWidth <= 0f || innerHeight <= 0f)
                return 0f;
            return Math.Min(innerWidth / geometry.Width, innerHeight / geometry.Height);
        }

        /* A key that is equal for geometries of the same form factor, size and Mac order, which Create makes alike */
        public static int GeometryKey(GHKeyboardGeometry geometry)
        {
            if (geometry == null)
                return -1;
            return ((int)geometry.FormFactor << 8) | ((int)geometry.Size << 1) | (geometry.IsMac ? 1 : 0);
        }

        /* The height of a label block of one or two lines at a font size */
        public static float LabelBlockHeight(float size, int lines)
        {
            if (lines <= 0)
                return 0f;
            return size * (TextAscentFactor + TextDescentFactor + (lines - 1) * LineSpacingFactor);
        }

        /* measure(text, fontSize) gives the width of a text in DIPs; label and corner give the texts of a key (null
           or empty for none; DefaultCornerText when corner is null) */
        public static GHKeyboardViewLayout Build(float width, float height, GHKeyboardGeometry geometry, Func<string, float, float> measure)
        {
            return Build(width, height, geometry, measure, null, null, null);
        }

        /* Measures the corner text, drawn in bold, with measure widened by the usual bold-to-regular ratio */
        public static GHKeyboardViewLayout Build(float width, float height, GHKeyboardGeometry geometry, Func<string, float, float> measure,
            Func<GHPhysicalKey, string> label, Func<GHPhysicalKey, string> corner)
        {
            return Build(width, height, geometry, measure, label, corner, null);
        }

        /* measureCorner measures the corner text in its own font; null to use measure widened for bold */
        public static GHKeyboardViewLayout Build(float width, float height, GHKeyboardGeometry geometry, Func<string, float, float> measure,
            Func<GHPhysicalKey, string> label, Func<GHPhysicalKey, string> corner, Func<string, float, float> measureCorner)
        {
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));
            if (measure == null)
                throw new ArgumentNullException(nameof(measure));
            Func<string, float, float> cornerMeasure = measureCorner ?? ((t, s) => measure(t, s) * CornerWidthFactor);

            GHKeyboardViewLayout layout = new GHKeyboardViewLayout();
            layout.Geometry = geometry;
            layout.Width = Math.Max(0f, width);
            layout.Height = Math.Max(0f, height);
            float unit = FittedUnit(geometry, width, height);
            if (!(unit > 0f))
                return layout;

            float gap = Math.Max(1f, unit * GapFactor);
            layout.Unit = unit;
            layout.Gap = gap;
            layout.OffsetX = ChassisInset;
            layout.OffsetY = ChassisInset;
            layout.ChassisLeft = 0f;
            layout.ChassisTop = 0f;
            layout.ChassisRight = layout.OffsetX + geometry.Width * unit + ChassisInset;
            layout.ChassisBottom = geometry.Height * unit + 2f * ChassisInset;

            float sidePad = Math.Max(1.5f, unit * 0.05f);
            float bottomPad = Math.Max(1f, unit * 0.02f);
            float cornerSize = Clamp(unit * SizeFactor, MinCornerSize, MaxCornerSize);
            float labelSize = Clamp(unit * SizeFactor, MinLabelSize, MaxLabelSize);
            float half = gap / 2f;

            foreach (GHKeyboardKeyGeometry g in geometry.Keys)
            {
                GHKeyCapLayout cap = new GHKeyCapLayout();
                cap.Key = g.Key;
                cap.Block = g.Block;
                cap.Row = g.Row;
                cap.IsIsoEnter = g.Shape == GHKeyboardKeyShape.IsoEnter;
                cap.Left = layout.OffsetX + g.X * unit + half;
                cap.Top = layout.OffsetY + g.Y * unit + half;
                cap.Right = layout.OffsetX + g.Right * unit - half;
                cap.Bottom = layout.OffsetY + g.Bottom * unit - half;
                if (cap.IsIsoEnter)
                {
                    cap.NotchRight = layout.OffsetX + (g.X + GHKeyboardKeyGeometry.IsoEnterLowerInset) * unit + half;
                    cap.NotchTop = layout.OffsetY + (g.Y + 1f) * unit - half;
                }
                else
                {
                    cap.NotchRight = cap.Left;
                    cap.NotchTop = cap.Bottom;
                }
                cap.BandBottom = cap.Top + Math.Min(BandHeight, (cap.UpperBottom - cap.Top) / 4f);

                float innerLeft = cap.Left + sidePad;
                float innerRight = cap.Right - sidePad;
                float textWidth = innerRight - innerLeft;
                float upperBottom = cap.UpperBottom - bottomPad;

                /* Corner text: one line under the band */
                string cornerText = corner != null ? corner(g.Key) : DefaultCornerText(g.Key, geometry.IsMac);
                cap.CornerLeft = innerLeft;
                cap.CornerRight = innerRight;
                cap.CornerTop = Math.Min(upperBottom, cap.BandBottom + BandTextGap);
                float cs = FitCorner(cap, cornerMeasure, cornerText, cornerSize, textWidth);
                cap.CornerSize = cs;
                cap.CornerBottom = Math.Min(upperBottom, cap.CornerTop + LabelBlockHeight(cs, 1));
                cap.CornerBaseline = cap.CornerTop + cs * TextAscentFactor;

                /* Body label: what is left of the first row below the corner text */
                string labelText = label != null ? label(g.Key) : null;
                cap.LabelLeft = innerLeft;
                cap.LabelRight = innerRight;
                cap.LabelTop = cap.CornerBottom;
                cap.LabelBottom = Math.Max(cap.CornerBottom, upperBottom);
                cap.Label = "";
                cap.LabelSecondLine = "";
                cap.LabelSize = labelSize;
                if (!string.IsNullOrEmpty(labelText) && textWidth > 0f)
                    FitLabel(cap, measure, labelText, labelSize, textWidth);
                PlaceLabelBaselines(cap);

                layout._caps.Add(cap);
                layout._byKey[g.Key] = cap;
            }

            layout.AddBlockAreas(half);
            layout.AddWells(half);
            return layout;
        }

        /* One well per cluster of keys of a block whose grid cells are within WellTouchDistance of each other; its
           outline is the union of the cells grown by grow, an ISO Enter's cell being its L. The clusters and outlines
           come from the geometry's well templates in key units, scaled to the unit and moved out by what grow adds to
           the nominal half gap. */
        private void AddWells(float grow)
        {
            List<WellTemplate> templates = WellTemplatesOf(Geometry);
            float extra = Math.Max(0f, grow - NominalWellGrow * Unit);
            foreach (WellTemplate t in templates)
            {
                GHKeyboardWell well = new GHKeyboardWell();
                well.Block = t.Block;
                foreach (GHPhysicalKey key in t.Keys)
                    well.AddKey(key);
                well.Left = OffsetX + t.Left * Unit - extra;
                well.Top = OffsetY + t.Top * Unit - extra;
                well.Right = OffsetX + t.Right * Unit + extra;
                well.Bottom = OffsetY + t.Bottom * Unit + extra;
                foreach (float[] contour in t.Contours)
                    well.AddContour(ScaleContour(contour, extra));
                _wells.Add(well);
            }
        }

        /* A key-unit contour in DIPs, each corner moved extra DIPs outward along both of its edges' normals, which is
           the outline of the cells grown by that much more */
        private float[] ScaleContour(float[] c, float extra)
        {
            int n = c.Length / 2;
            float[] result = new float[c.Length];
            int i;
            for (i = 0; i < n; i++)
            {
                int p = (i + n - 1) % n;
                int q = (i + 1) % n;
                float inX = Sign(c[2 * i] - c[2 * p]);
                float inY = Sign(c[2 * i + 1] - c[2 * p + 1]);
                float outX = Sign(c[2 * q] - c[2 * i]);
                float outY = Sign(c[2 * q + 1] - c[2 * i + 1]);
                /* Clockwise on the screen, an edge's outward normal is its direction turned left: (dy, -dx) */
                result[2 * i] = OffsetX + c[2 * i] * Unit + (inY + outY) * extra;
                result[2 * i + 1] = OffsetY + c[2 * i + 1] * Unit - (inX + outX) * extra;
            }
            return result;
        }

        private static float Sign(float v)
        {
            return v > 0f ? 1f : v < 0f ? -1f : 0f;
        }

        /* A geometry's wells in key units with the key cells grown by NominalWellGrow: the cluster's block and keys, its
           bounds and its outline contours. Shared and never changed once made. */
        private sealed class WellTemplate
        {
            public GHKeyboardBlock Block;
            public readonly List<GHPhysicalKey> Keys = new List<GHPhysicalKey>();
            public float Left;
            public float Top;
            public float Right;
            public float Bottom;
            public List<float[]> Contours;
        }

        /* The well templates by GeometryKey, made once per kind of geometry; Build may run on any thread */
        private static readonly object _wellTemplatesLock = new object();
        private static readonly Dictionary<int, List<WellTemplate>> _wellTemplates = new Dictionary<int, List<WellTemplate>>();

        private static List<WellTemplate> WellTemplatesOf(GHKeyboardGeometry geometry)
        {
            int key = GeometryKey(geometry);
            lock (_wellTemplatesLock)
            {
                List<WellTemplate> templates;
                if (!_wellTemplates.TryGetValue(key, out templates))
                {
                    templates = CreateWellTemplates(geometry);
                    _wellTemplates[key] = templates;
                }
                return templates;
            }
        }

        private static List<WellTemplate> CreateWellTemplates(GHKeyboardGeometry geometry)
        {
            IReadOnlyList<GHKeyboardKeyGeometry> keys = geometry.Keys;
            int n = keys.Count;
            int[] parent = new int[n];
            int i, j;
            for (i = 0; i < n; i++)
                parent[i] = i;
            for (i = 0; i < n; i++)
            {
                for (j = i + 1; j < n; j++)
                {
                    if (keys[i].Block == keys[j].Block && CellsTouch(keys[i], keys[j]))
                    {
                        int a = FindRoot(parent, i);
                        int b = FindRoot(parent, j);
                        if (a != b)
                            parent[b] = a;
                    }
                }
            }

            List<int> roots = new List<int>();
            List<List<int>> groups = new List<List<int>>();
            for (i = 0; i < n; i++)
            {
                int root = FindRoot(parent, i);
                int index = roots.IndexOf(root);
                if (index < 0)
                {
                    roots.Add(root);
                    groups.Add(new List<int>());
                    index = groups.Count - 1;
                }
                groups[index].Add(i);
            }

            List<WellTemplate> result = new List<WellTemplate>();
            float grow = NominalWellGrow;
            foreach (List<int> group in groups)
            {
                WellTemplate well = new WellTemplate();
                List<float[]> cells = new List<float[]>();
                foreach (int k in group)
                {
                    GHKeyboardKeyGeometry g = keys[k];
                    well.Keys.Add(g.Key);
                    well.Block = g.Block;
                    float l = g.X - grow;
                    float t = g.Y - grow;
                    float r = g.Right + grow;
                    float btm = g.Bottom + grow;
                    if (g.Shape == GHKeyboardKeyShape.IsoEnter)
                    {
                        float split = g.Y + 1f;
                        cells.Add(new float[] { l, t, r, split + grow });
                        cells.Add(new float[] { g.X + GHKeyboardKeyGeometry.IsoEnterLowerInset - grow, split, r, btm });
                    }
                    else
                    {
                        cells.Add(new float[] { l, t, r, btm });
                    }
                }
                well.Left = float.MaxValue;
                well.Top = float.MaxValue;
                well.Right = float.MinValue;
                well.Bottom = float.MinValue;
                foreach (float[] c in cells)
                {
                    well.Left = Math.Min(well.Left, c[0]);
                    well.Top = Math.Min(well.Top, c[1]);
                    well.Right = Math.Max(well.Right, c[2]);
                    well.Bottom = Math.Max(well.Bottom, c[3]);
                }
                /* OutlineOf merges coordinates closer than 0.01, so the cells are outlined at WellTemplateScale times key
                   units, where that is well below any real step between key edges */
                foreach (float[] c in cells)
                {
                    for (j = 0; j < c.Length; j++)
                        c[j] *= WellTemplateScale;
                }
                well.Contours = OutlineOf(cells);
                foreach (float[] contour in well.Contours)
                {
                    for (j = 0; j < contour.Length; j++)
                        contour[j] /= WellTemplateScale;
                }
                result.Add(well);
            }
            return result;
        }

        /* Whether two keys' grid cells are within WellTouchDistance of each other on both axes */
        private static bool CellsTouch(GHKeyboardKeyGeometry a, GHKeyboardKeyGeometry b)
        {
            float dx = Math.Max(0f, Math.Max(a.X, b.X) - Math.Min(a.Right, b.Right));
            float dy = Math.Max(0f, Math.Max(a.Y, b.Y) - Math.Min(a.Bottom, b.Bottom));
            return dx <= WellTouchDistance && dy <= WellTouchDistance;
        }

        private static int FindRoot(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        /* The outline of a union of rectangles { left, top, right, bottom } as closed contours of corner points,
           clockwise on the screen. The rectangles' edges cut the plane into a grid; every side of a covered grid cell
           that faces an uncovered one is an outline edge, directed with the inside on its right, and the edges are
           chained into loops with the points between collinear edges dropped. */
        public static List<float[]> OutlineOf(IList<float[]> rects)
        {
            List<float[]> result = new List<float[]>();
            List<float> xs = new List<float>();
            List<float> ys = new List<float>();
            foreach (float[] r in rects)
            {
                if (r[2] <= r[0] || r[3] <= r[1])
                    continue;
                xs.Add(r[0]);
                xs.Add(r[2]);
                ys.Add(r[1]);
                ys.Add(r[3]);
            }
            SortDistinct(xs);
            SortDistinct(ys);
            int nx = xs.Count;
            int ny = ys.Count;
            if (nx < 2 || ny < 2)
                return result;

            bool[,] covered = new bool[nx - 1, ny - 1];
            int i, j;
            for (i = 0; i < nx - 1; i++)
            {
                float cx = (xs[i] + xs[i + 1]) / 2f;
                for (j = 0; j < ny - 1; j++)
                {
                    float cy = (ys[j] + ys[j + 1]) / 2f;
                    foreach (float[] r in rects)
                    {
                        if (cx > r[0] && cx < r[2] && cy > r[1] && cy < r[3])
                        {
                            covered[i, j] = true;
                            break;
                        }
                    }
                }
            }

            /* Each edge is { from vertex, to vertex, direction }; a vertex is iy * nx + ix */
            List<int[]> edges = new List<int[]>();
            Dictionary<int, List<int>> outgoing = new Dictionary<int, List<int>>();
            for (i = 0; i < nx - 1; i++)
            {
                for (j = 0; j < ny - 1; j++)
                {
                    if (!covered[i, j])
                        continue;
                    if (j == 0 || !covered[i, j - 1])
                        AddEdge(edges, outgoing, j * nx + i, j * nx + i + 1, DirRight);
                    if (i == nx - 2 || !covered[i + 1, j])
                        AddEdge(edges, outgoing, j * nx + i + 1, (j + 1) * nx + i + 1, DirDown);
                    if (j == ny - 2 || !covered[i, j + 1])
                        AddEdge(edges, outgoing, (j + 1) * nx + i + 1, (j + 1) * nx + i, DirLeft);
                    if (i == 0 || !covered[i - 1, j])
                        AddEdge(edges, outgoing, (j + 1) * nx + i, j * nx + i, DirUp);
                }
            }

            bool[] used = new bool[edges.Count];
            int e;
            for (e = 0; e < edges.Count; e++)
            {
                if (used[e])
                    continue;
                int start = edges[e][0];
                int firstDir = edges[e][2];
                List<int> corners = new List<int>();
                int current = e;
                while (true)
                {
                    used[current] = true;
                    int v = edges[current][1];
                    int d = edges[current][2];
                    if (v == start)
                    {
                        if (d != firstDir)
                            corners.Add(v);
                        break;
                    }
                    int next = NextEdge(v, d, edges, outgoing, used);
                    if (next < 0)
                        break;
                    if (edges[next][2] != d)
                        corners.Add(v);
                    current = next;
                }
                if (corners.Count < 4)
                    continue;
                float[] contour = new float[corners.Count * 2];
                int c;
                for (c = 0; c < corners.Count; c++)
                {
                    contour[2 * c] = xs[corners[c] % nx];
                    contour[2 * c + 1] = ys[corners[c] / nx];
                }
                result.Add(contour);
            }
            return result;
        }

        private static void AddEdge(List<int[]> edges, Dictionary<int, List<int>> outgoing, int from, int to, int dir)
        {
            List<int> list;
            if (!outgoing.TryGetValue(from, out list))
            {
                list = new List<int>();
                outgoing[from] = list;
            }
            list.Add(edges.Count);
            edges.Add(new int[] { from, to, dir });
        }

        /* The unused edge leaving a vertex, turning right before going straight before turning left, so that cells
           touching only at a corner get separate loops */
        private static int NextEdge(int vertex, int dir, List<int[]> edges, Dictionary<int, List<int>> outgoing, bool[] used)
        {
            List<int> list;
            if (!outgoing.TryGetValue(vertex, out list))
                return -1;
            int[] preferred = { (dir + 1) % 4, dir, (dir + 3) % 4 };
            foreach (int want in preferred)
            {
                foreach (int index in list)
                {
                    if (!used[index] && edges[index][2] == want)
                        return index;
                }
            }
            return -1;
        }

        /* Sorts the values and drops those within 0.01 of the one before */
        private static void SortDistinct(List<float> values)
        {
            values.Sort();
            int i;
            for (i = values.Count - 1; i > 0; i--)
            {
                if (values[i] - values[i - 1] < 0.01f)
                    values.RemoveAt(i);
            }
        }

        /* One area per block present: the union of its keys' grid cells grown by half a gap */
        private void AddBlockAreas(float grow)
        {
            GHKeyboardBlock[] order = { GHKeyboardBlock.Function, GHKeyboardBlock.Main, GHKeyboardBlock.Navigation, GHKeyboardBlock.Keypad };
            int b;
            for (b = 0; b < order.Length; b++)
            {
                GHKeyboardBlockArea area = null;
                foreach (GHKeyboardKeyGeometry g in Geometry.Keys)
                {
                    if (g.Block != order[b])
                        continue;
                    float l = OffsetX + g.X * Unit - grow;
                    float t = OffsetY + g.Y * Unit - grow;
                    float r = OffsetX + g.Right * Unit + grow;
                    float btm = OffsetY + g.Bottom * Unit + grow;
                    if (area == null)
                    {
                        area = new GHKeyboardBlockArea();
                        area.Block = order[b];
                        area.Left = l;
                        area.Top = t;
                        area.Right = r;
                        area.Bottom = btm;
                    }
                    else
                    {
                        area.Left = Math.Min(area.Left, l);
                        area.Top = Math.Min(area.Top, t);
                        area.Right = Math.Max(area.Right, r);
                        area.Bottom = Math.Max(area.Bottom, btm);
                    }
                }
                if (area != null)
                    _blocks.Add(area);
            }
        }

        /* Sets the corner text and returns its size: the text at the largest size from start down to MinCornerSize at
           which it fits; else the key's shorter form, or an arrow for an arrow key; else the text shrunk down to
           MinCornerShrinkSize, ellipsized only when even that does not fit */
        private static float FitCorner(GHKeyCapLayout cap, Func<string, float, float> measure, string text, float start, float maxWidth)
        {
            cap.HasCornerArrow = false;
            cap.CornerArrowDir = GHMoveDir.N;
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
            {
                cap.Corner = "";
                return start;
            }
            float size = FitSize(measure, text, start, MinCornerSize, maxWidth);
            if (measure(text, size) <= maxWidth)
            {
                cap.Corner = text;
                return size;
            }

            string shorter = ShortCornerText(cap.Key);
            if (shorter != null)
            {
                float s = FitSize(measure, shorter, start, MinCornerSize, maxWidth);
                if (measure(shorter, s) <= maxWidth)
                {
                    cap.Corner = shorter;
                    return s;
                }
            }

            GHMoveDir dir;
            if (TryGetArrowDirection(cap.Key, out dir))
            {
                cap.Corner = "";
                cap.HasCornerArrow = true;
                cap.CornerArrowDir = dir;
                return start;
            }

            size = FitSize(measure, text, MinCornerSize, MinCornerShrinkSize, maxWidth);
            cap.Corner = Ellipsize(measure, text, size, maxWidth);
            return size;
        }

        /* A shorter corner text for a key whose usual one may not fit; null for none */
        public static string ShortCornerText(GHPhysicalKey key)
        {
            switch (key)
            {
            case GHPhysicalKey.Enter:
            case GHPhysicalKey.NumpadEnter: return "Ent";
            case GHPhysicalKey.Backspace: return "Bk";
            case GHPhysicalKey.PrintScreen: return "PrSc";
            case GHPhysicalKey.ScrollLock: return "ScLk";
            case GHPhysicalKey.Pause: return "Brk";
            case GHPhysicalKey.CapsLock: return "Cap";
            case GHPhysicalKey.ContextMenu: return "Mnu";
            default: return null;
            }
        }

        /* The direction an arrow key's corner arrow points */
        public static bool TryGetArrowDirection(GHPhysicalKey key, out GHMoveDir dir)
        {
            switch (key)
            {
            case GHPhysicalKey.ArrowUp: dir = GHMoveDir.N; return true;
            case GHPhysicalKey.ArrowDown: dir = GHMoveDir.S; return true;
            case GHPhysicalKey.ArrowLeft: dir = GHMoveDir.W; return true;
            case GHPhysicalKey.ArrowRight: dir = GHMoveDir.E; return true;
            default: dir = GHMoveDir.N; return false;
            }
        }

        /* The largest size from start down to MinLabelSize at which the text fits on one line or wraps onto two lines
           in the label area; then a single word shrinks to MinWordLabelSize; then the last line that has room is
           ellipsized */
        private static void FitLabel(GHKeyCapLayout cap, Func<string, float, float> measure, string text, float start, float maxWidth)
        {
            float available = cap.LabelBottom - cap.LabelTop;
            string first;
            string rest;
            float size = start;
            while (true)
            {
                if (LabelBlockHeight(size, 1) <= available && measure(text, size) <= maxWidth)
                {
                    SetLabel(cap, size, text, "");
                    return;
                }
                if (LabelBlockHeight(size, 2) <= available && TryWrap(measure, text, size, maxWidth, out first, out rest)
                    && measure(rest, size) <= maxWidth)
                {
                    SetLabel(cap, size, first, rest);
                    return;
                }
                if (size <= MinLabelSize)
                    break;
                size = Math.Max(MinLabelSize, size - SizeStep);
            }

            /* A single word shrinks on one line down to MinWordLabelSize, and is then ellipsized */
            if (text.IndexOf(' ') < 0)
            {
                size = FitSize(measure, text, MinLabelSize, MinWordLabelSize, maxWidth);
                if (LabelBlockHeight(size, 1) <= available)
                    SetLabel(cap, size, Ellipsize(measure, text, size, maxWidth), "");
                return;
            }

            size = MinLabelSize;
            if (LabelBlockHeight(size, 2) <= available && TryWrap(measure, text, size, maxWidth, out first, out rest))
            {
                string second = Ellipsize(measure, rest, size, maxWidth);
                if (second.Length > 0)
                    SetLabel(cap, size, first, second);
                else
                    SetLabel(cap, size, Ellipsize(measure, text, size, maxWidth), "");
            }
            else if (LabelBlockHeight(size, 1) <= available)
            {
                SetLabel(cap, size, Ellipsize(measure, text, size, maxWidth), "");
            }
        }

        private static void SetLabel(GHKeyCapLayout cap, float size, string first, string second)
        {
            cap.LabelSize = size;
            cap.Label = first ?? "";
            cap.LabelSecondLine = second ?? "";
        }

        /* The label block centered vertically in the label area */
        private static void PlaceLabelBaselines(GHKeyCapLayout cap)
        {
            int lines = string.IsNullOrEmpty(cap.Label) ? 0 : string.IsNullOrEmpty(cap.LabelSecondLine) ? 1 : 2;
            cap.LabelLineCount = lines;
            float blockHeight = LabelBlockHeight(cap.LabelSize, Math.Max(1, lines));
            float top = cap.LabelTop + Math.Max(0f, (cap.LabelBottom - cap.LabelTop - blockHeight) / 2f);
            cap.LabelBaseline = top + cap.LabelSize * TextAscentFactor;
            cap.LabelSecondBaseline = cap.LabelBaseline + cap.LabelSize * LineSpacingFactor;
        }

        /* Splits the text at the last space or after the last hyphen that leaves a first line fitting maxWidth; false
           when no break gives one */
        public static bool TryWrap(Func<string, float, float> measure, string text, float size, float maxWidth, out string first, out string rest)
        {
            first = null;
            rest = null;
            if (string.IsNullOrEmpty(text))
                return false;
            int i;
            for (i = text.Length - 1; i > 0; i--)
            {
                string head;
                string tail;
                if (text[i] == ' ')
                {
                    head = text.Substring(0, i).TrimEnd();
                    tail = text.Substring(i + 1).TrimStart();
                }
                else if (text[i - 1] == '-')
                {
                    head = text.Substring(0, i);
                    tail = text.Substring(i);
                }
                else
                {
                    continue;
                }
                if (head.Length == 0 || tail.Length == 0)
                    continue;
                if (measure(head, size) <= maxWidth)
                {
                    first = head;
                    rest = tail;
                    return true;
                }
            }
            return false;
        }

        /* The largest size from start down to min, in steps, at which the text fits; min when none does */
        private static float FitSize(Func<string, float, float> measure, string text, float start, float min, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return start;
            float size = start;
            while (size > min && measure(text, size) > maxWidth)
                size = Math.Max(min, size - SizeStep);
            return size;
        }

        /* The text, or its longest prefix with an ellipsis that fits; empty when not even the ellipsis fits */
        public static string Ellipsize(Func<string, float, float> measure, string text, float size, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            if (maxWidth <= 0f)
                return "";
            if (measure(text, size) <= maxWidth)
                return text;
            int n;
            for (n = text.Length - 1; n > 0; n--)
            {
                if (char.IsLowSurrogate(text[n]))
                    continue;
                string candidate = text.Substring(0, n).TrimEnd() + Ellipsis;
                if (measure(candidate, size) <= maxWidth)
                    return candidate;
            }
            return measure(Ellipsis, size) <= maxWidth ? Ellipsis : "";
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : v > max ? max : v;
        }

        /* What a key is called on its cap when the layout gives no character: the US character for the alphanumeric
           block, else a short name such as "Esc" or "PgUp"; a keypad key its symbol alone, such as "7" or "/"; "Option"
           and "Cmd" on a Mac */
        public static string DefaultCornerText(GHPhysicalKey key, bool mac)
        {
            if (key >= GHPhysicalKey.F1 && key <= GHPhysicalKey.F24)
                return "F" + (1 + (key - GHPhysicalKey.F1)).ToString(CultureInfo.InvariantCulture);
            if (key >= GHPhysicalKey.Numpad0 && key <= GHPhysicalKey.Numpad9)
                return (key - GHPhysicalKey.Numpad0).ToString(CultureInfo.InvariantCulture);
            switch (key)
            {
            case GHPhysicalKey.Escape: return "Esc";
            case GHPhysicalKey.Tab: return "Tab";
            case GHPhysicalKey.CapsLock: return "Caps";
            case GHPhysicalKey.ShiftLeft:
            case GHPhysicalKey.ShiftRight: return "Shift";
            case GHPhysicalKey.ControlLeft:
            case GHPhysicalKey.ControlRight: return "Ctrl";
            case GHPhysicalKey.AltLeft: return mac ? "Option" : "Alt";
            case GHPhysicalKey.AltRight: return mac ? "Option" : "AltGr";
            case GHPhysicalKey.MetaLeft:
            case GHPhysicalKey.MetaRight: return mac ? "Cmd" : "Win";
            case GHPhysicalKey.ContextMenu: return "Menu";
            case GHPhysicalKey.Space: return "Space";
            case GHPhysicalKey.Enter: return "Enter";
            case GHPhysicalKey.Backspace: return "Bksp";
            case GHPhysicalKey.PrintScreen: return "PrtSc";
            case GHPhysicalKey.ScrollLock: return "ScrLk";
            case GHPhysicalKey.Pause: return "Pause";
            case GHPhysicalKey.Insert: return "Ins";
            case GHPhysicalKey.Delete: return "Del";
            case GHPhysicalKey.Home: return "Home";
            case GHPhysicalKey.End: return "End";
            case GHPhysicalKey.PageUp: return "PgUp";
            case GHPhysicalKey.PageDown: return "PgDn";
            case GHPhysicalKey.ArrowUp: return "Up";
            case GHPhysicalKey.ArrowDown: return "Down";
            case GHPhysicalKey.ArrowLeft: return "Left";
            case GHPhysicalKey.ArrowRight: return "Right";
            case GHPhysicalKey.NumLock: return "Num";
            case GHPhysicalKey.NumpadDecimal: return ".";
            case GHPhysicalKey.NumpadDivide: return "/";
            case GHPhysicalKey.NumpadMultiply: return "*";
            case GHPhysicalKey.NumpadSubtract: return "-";
            case GHPhysicalKey.NumpadAdd: return "+";
            case GHPhysicalKey.NumpadEnter: return "Enter";
            case GHPhysicalKey.NumpadEqual: return "=";
            case GHPhysicalKey.Lang1: return "Lang1";
            case GHPhysicalKey.Lang2: return "Lang2";
            case GHPhysicalKey.KanaMode: return "Kana";
            case GHPhysicalKey.Convert: return "Conv";
            case GHPhysicalKey.NonConvert: return "NConv";
            default:
                break;
            }
            char c = GHPhysicalKeys.UsCharacter(key, false);
            return c != '\0' ? c.ToString() : key.ToString();
        }
    }

    /* The modifier layer the drawn keyboard shows; AltGr is the layout's third level */
    public enum GHKeyboardLayer
    {
        None = 0,
        Shift,
        Ctrl,
        CtrlShift,
        Alt,
        AltShift,
        AltGr,
    }

    [Flags]
    public enum GHKeyCapFlags
    {
        None = 0,
        Modifier = 1,           /* Shift, Ctrl, Alt, Windows/Command and the lock keys */
        Free = 2,               /* no action in this context */
        SchemeKey = 4,
        CountDigit = 8,
        Reserved = 16,
        Unavailable = 32,
        Positional = 64,        /* a non-ASCII letter acting as the US letter of its key */
        Changed = 128,
        Pending = 256,
        DefaultBehavior = 512,  /* the game page's built-in handling of the key */
        Overridden = 1024,      /* the key's movement entry is overridden in this context */
        Internal = 2048,
    }

    /* What one keycap shows on a layer in a context */
    public sealed class GHKeyCapState
    {
        public GHPhysicalKey Key { get; internal set; }
        public GHKeyIdentity Identity { get; internal set; }
        public GHKeyBindingDisplay Display { get; internal set; }
        public string Corner { get; internal set; }
        public string Label { get; internal set; }
        public bool HasCategory { get; internal set; }
        public GHKeyBindingCategory Category { get; internal set; }
        public GHKeyCapFlags Flags { get; internal set; }

        /* A movement action other than up and down: drawn as an arrow, two for far, three for run */
        public bool IsMove { get; internal set; }
        public GHMoveDir MoveDir { get; internal set; }
        public GHMoveMode MoveMode { get; internal set; }

        /* "as A" for a positional default; null otherwise */
        public string Badge { get; internal set; }

        /* Why the key cannot be bound here, for the details bar; null when it can */
        public string LockReason { get; internal set; }

        public bool Has(GHKeyCapFlags flag)
        {
            return (Flags & flag) != 0;
        }
    }

    /* The keycap states of the drawn keyboard: each physical key's identity on a layer, from the selected layout, and
       what the display resolver says it does in a context */
    public static class GHKeyboardViewStates
    {
        public static GHKeyModifiers ModifiersOf(GHKeyboardLayer layer)
        {
            switch (layer)
            {
            case GHKeyboardLayer.Shift: return GHKeyModifiers.Shift;
            case GHKeyboardLayer.Ctrl: return GHKeyModifiers.Ctrl;
            case GHKeyboardLayer.CtrlShift: return GHKeyModifiers.Ctrl | GHKeyModifiers.Shift;
            case GHKeyboardLayer.Alt: return GHKeyModifiers.Alt;
            case GHKeyboardLayer.AltShift: return GHKeyModifiers.Alt | GHKeyModifiers.Shift;
            case GHKeyboardLayer.AltGr: return GHKeyModifiers.Ctrl | GHKeyModifiers.Alt;
            default: return GHKeyModifiers.None;
            }
        }

        /* The layer of the held modifiers; None when none is held */
        public static GHKeyboardLayer LayerOf(bool shift, bool ctrl, bool alt)
        {
            if (ctrl && alt)
                return GHKeyboardLayer.AltGr;
            if (ctrl)
                return shift ? GHKeyboardLayer.CtrlShift : GHKeyboardLayer.Ctrl;
            if (alt)
                return shift ? GHKeyboardLayer.AltShift : GHKeyboardLayer.Alt;
            return shift ? GHKeyboardLayer.Shift : GHKeyboardLayer.None;
        }

        /* "Shift", "Ctrl+Shift", "Option" and so on */
        public static string LayerDisplayName(GHKeyboardLayer layer, bool mac)
        {
            string alt = mac ? "Option" : "Alt";
            switch (layer)
            {
            case GHKeyboardLayer.Shift: return "Shift";
            case GHKeyboardLayer.Ctrl: return "Ctrl";
            case GHKeyboardLayer.CtrlShift: return "Ctrl+Shift";
            case GHKeyboardLayer.Alt: return alt;
            case GHKeyboardLayer.AltShift: return alt + "+Shift";
            case GHKeyboardLayer.AltGr: return "AltGr";
            default: return "None";
            }
        }

        /* The identity a physical key has on a layer with the layout; empty for a modifier key and for a key that
           types nothing there. corner is what the cap shows in its corner; reason says why a key has no identity. */
        public static GHKeyIdentity IdentityFor(GHPhysicalKey key, GHKeyboardLayer layer, GHKeyboardLayout layout, bool mac,
            out string corner, out string reason)
        {
            reason = null;
            corner = GHKeyboardViewLayout.DefaultCornerText(key, mac);
            GHKeyModifiers mods = ModifiersOf(layer);
            bool shift = (mods & GHKeyModifiers.Shift) != 0;
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return default(GHKeyIdentity);

            GHNamedKey named = GHKeyIdentity.NamedKeyOf(key);
            if (named != GHNamedKey.None)
                return GHKeyIdentity.FromNamed(named, mods, key);

            if (!GHPhysicalKeys.IsAlphanumericBlock(key) || key == GHPhysicalKey.Space)
                return GHKeyIdentity.From(key, null, shift, (mods & GHKeyModifiers.Ctrl) != 0, (mods & GHKeyModifiers.Alt) != 0);

            bool altGr = layer == GHKeyboardLayer.AltGr;
            bool ctrlOrAlt = (mods & (GHKeyModifiers.Ctrl | GHKeyModifiers.Alt)) != 0;
            GHKeyboardLevel level = GHKeyboardLayout.LevelOf(shift, altGr);
            GHKeyboardLayout l = layout ?? GHKeyboardLayout.EnglishUs;
            string text = l.GetText(key, level);
            if (l.IsDeadKey(key, level) && !(ctrlOrAlt && l.LetterUnderModifiers(key) != '\0'))
            {
                corner = text ?? "";
                reason = "A dead key: it types an accent with the next key";
                return default(GHKeyIdentity);
            }
            if (string.IsNullOrEmpty(text))
            {
                if (altGr)
                {
                    corner = "";
                    reason = "The layout types nothing with AltGr on this key";
                    return default(GHKeyIdentity);
                }
                char us = GHPhysicalKeys.UsCharacter(key, shift);
                text = us != '\0' ? us.ToString() : null;
                if (text == null)
                {
                    corner = "";
                    reason = "The layout types nothing on this key";
                    return default(GHKeyIdentity);
                }
            }
            corner = text;
            if (altGr)
                return GHKeyIdentity.From(key, text, shift, false, false);
            if (ctrlOrAlt)
                return l.KeyUnderModifiers(key, shift, (mods & GHKeyModifiers.Ctrl) != 0, (mods & GHKeyModifiers.Alt) != 0);
            return GHKeyIdentity.From(key, text, shift, false, false);
        }

        /* The state of one key on a layer in a context */
        public static GHKeyCapState Build(GHPhysicalKey key, GHKeyboardLayer layer, GHKeyContextKind context, GHKeyboardLayout layout,
            GHKeyBindingResolver resolver, bool mac)
        {
            GHKeyCapState state = new GHKeyCapState();
            state.Key = key;
            state.Label = "";
            string corner;
            string reason;
            GHKeyIdentity id = IdentityFor(key, layer, layout, mac, out corner, out reason);
            state.Identity = id;
            state.Corner = corner ?? "";

            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
            {
                state.Flags = GHKeyCapFlags.Modifier;
                return state;
            }
            if (id.IsEmpty || resolver == null)
            {
                state.Flags = GHKeyCapFlags.Unavailable;
                state.LockReason = reason ?? "This key can't be used here";
                return state;
            }

            GHKeyBindingDisplay d = resolver.Resolve(id, context);
            state.Display = d;
            GHKeyCapFlags flags = GHKeyCapFlags.None;
            if ((d.Flags & GHKeyBindingFlags.Reserved) != 0)
            {
                state.Flags = GHKeyCapFlags.Reserved;
                state.LockReason = d.ReservedOwner;
                return state;
            }
            if ((d.Flags & GHKeyBindingFlags.Unavailable) != 0)
            {
                state.Flags = GHKeyCapFlags.Unavailable;
                state.LockReason = d.UnavailableReason;
                return state;
            }
            if ((d.Flags & GHKeyBindingFlags.SchemeKey) != 0)
            {
                flags |= GHKeyCapFlags.SchemeKey;
                state.LockReason = "The Movement keys setting uses this key";
            }
            if ((d.Flags & GHKeyBindingFlags.CountDigit) != 0)
            {
                flags |= GHKeyCapFlags.CountDigit;
                state.LockReason = "In Vi-keys this key types a count";
                state.Label = "Count";
            }
            if ((d.Flags & GHKeyBindingFlags.ChangedFromDefault) != 0)
                flags |= GHKeyCapFlags.Changed;
            if ((d.Flags & GHKeyBindingFlags.OverriddenInContext) != 0)
                flags |= GHKeyCapFlags.Overridden;
            if ((d.Flags & GHKeyBindingFlags.Internal) != 0)
                flags |= GHKeyCapFlags.Internal;
            if (d.IsPending)
                flags |= GHKeyCapFlags.Pending;
            if (d.Source == GHKeyBindingSource.DefaultBehavior)
                flags |= GHKeyCapFlags.DefaultBehavior;
            if (d.Source == GHKeyBindingSource.Positional && d.PositionalLetter > 0)
            {
                flags |= GHKeyCapFlags.Positional;
                state.Badge = "as " + char.ToUpperInvariant((char)d.PositionalLetter);
            }

            if (d.HasAction)
            {
                state.HasCategory = true;
                state.Category = GHKeyBindingCommandText.ActionCategory(d.Action, resolver.Catalog);
                if (d.Action.Kind == GHKeyTargetKind.Move && d.Action.Dir != GHMoveDir.Up && d.Action.Dir != GHMoveDir.Down)
                {
                    state.IsMove = true;
                    state.MoveDir = d.Action.Dir;
                    state.MoveMode = d.Action.Mode;
                }
                else if ((flags & GHKeyCapFlags.CountDigit) == 0)
                {
                    state.Label = GHKeyBindingCommandText.ActionShortName(d.Action, mac);
                }
            }
            else if ((flags & GHKeyCapFlags.CountDigit) == 0)
            {
                flags |= GHKeyCapFlags.Free;
            }
            state.Flags = flags;
            return state;
        }

        /* Every key of a geometry */
        public static Dictionary<GHPhysicalKey, GHKeyCapState> BuildAll(GHKeyboardGeometry geometry, GHKeyboardLayer layer, GHKeyContextKind context,
            GHKeyboardLayout layout, GHKeyBindingResolver resolver, bool mac)
        {
            Dictionary<GHPhysicalKey, GHKeyCapState> result = new Dictionary<GHPhysicalKey, GHKeyCapState>();
            if (geometry == null)
                return result;
            foreach (GHKeyboardKeyGeometry g in geometry.Keys)
                result[g.Key] = Build(g.Key, layer, context, layout, resolver, mac);
            return result;
        }
    }
}
