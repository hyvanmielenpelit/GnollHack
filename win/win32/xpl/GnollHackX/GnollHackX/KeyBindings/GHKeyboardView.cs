using System;
using System.Collections.Generic;
using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#endif
#if GNH_MAUI && !SKIASHARP_3119
using PathSink = SkiaSharp.SKPathBuilder;
#else
using PathSink = SkiaSharp.SKPath;
#endif

namespace GnollHackX
{
    /* Paints the Key Bindings screen's drawn keyboard from a GHKeyboardViewLayout and the keycap states: the beveled
       chassis with a recessed well per key cluster, beveled caps with an opaque lower edge (a latched or held modifier
       pushed in), a category band and tint on each cap with an action, flat darker caps for the free keys, corner
       characters, action names on one or two lines, direction arrows and the state marks (lock on the hovered or
       selected key, hatch, changed dot, pending clock, "as A" badge), the highlight of the selected action's keys,
       the selected key as a solid cap with inverted text and the hover. Keeps its paints, fonts, cap and well paths
       and bevel shaders between paints. UI thread only. */
    public sealed class GHKeyboardView : IDisposable
    {
        private const float CapRadius = 5f;
        private const float ChassisRadius = 8f;
        private const float BlockRadius = 5f;
        private const float ArrowStrokeWidth = 1.5f;
        /* A cap's lower edge is min(MaxCapEdge, CapEdgeGapFactor x gap) high, so it never closes the gap */
        private const float MaxCapEdge = 2.5f;
        private const float CapEdgeGapFactor = 0.6f;
        /* The chassis bevel: a second line this far inside the outline, in the chassis color this far toward white */
        private const float ChassisBevelInset = 1.5f;
        private const float ChassisBevelLighten = 0.25f;
        /* The handle length of a cubic quarter circle, per radius */
        private const float CurveKappa = 0.5523f;

        private static readonly SKColor ChassisLight = new SKColor(0x30, 0x25, 0x1C);
        private static readonly SKColor WellLight = new SKColor(0x3B, 0x2E, 0x24);
        private static readonly SKColor ChassisOutlineLight = new SKColor(0x1C, 0x14, 0x0E);
        /* A well's inner lines: darker along its top and left edges, lighter along its bottom and right edges */
        private static readonly SKColor WellShadeLight = new SKColor(0x1C, 0x14, 0x0E);
        private static readonly SKColor WellRimLight = new SKColor(0x5E, 0x50, 0x44);
        private static readonly SKColor CapLight = new SKColor(0xF2, 0xEA, 0xD8);
        private static readonly SKColor CapFreeLight = new SKColor(0xBD, 0xB3, 0xA1);
        private static readonly SKColor FreeOutlineLight = new SKColor(0x8E, 0x86, 0x79);
        private static readonly SKColor CapModifierLight = new SKColor(0xD8, 0xCD, 0xB6);
        private static readonly SKColor CapDimLight = new SKColor(0xE2, 0xD8, 0xC3);
        private static readonly SKColor CapPressedLight = new SKColor(0xC9, 0xBB, 0x9E);
        private static readonly SKColor EdgeLight = new SKColor(0x8A, 0x7A, 0x64);
        private static readonly SKColor TextLight = new SKColor(0x2B, 0x21, 0x18);
        private static readonly SKColor SecondaryTextLight = new SKColor(0x6B, 0x5D, 0x4D);
        private static readonly SKColor AccentLight = new SKColor(0xB0, 0x70, 0x00);
        private static readonly SKColor ChangedLight = new SKColor(0xC0, 0x80, 0x00);
        /* The selected key: a solid fill, the text and marks on it, and its lower edge */
        private static readonly SKColor SelectedFillLight = new SKColor(0x8C, 0x62, 0x00);
        private static readonly SKColor SelectedTextLight = new SKColor(0xFF, 0xFF, 0xFF);
        private static readonly SKColor SelectedEdgeLight = new SKColor(0x5C, 0x40, 0x00);

        private static readonly SKColor ChassisDark = new SKColor(0x62, 0x62, 0x6B);
        private static readonly SKColor WellDark = new SKColor(0x1E, 0x1E, 0x22);
        private static readonly SKColor ChassisOutlineDark = new SKColor(0xA0, 0xA0, 0xAA);
        private static readonly SKColor WellShadeDark = new SKColor(0x0E, 0x0E, 0x11);
        private static readonly SKColor WellRimDark = new SKColor(0x7C, 0x7C, 0x86);
        private static readonly SKColor CapDark = new SKColor(0x3A, 0x3A, 0x40);
        private static readonly SKColor CapFreeDark = new SKColor(0x29, 0x29, 0x2E);
        private static readonly SKColor FreeOutlineDark = new SKColor(0x42, 0x42, 0x49);
        private static readonly SKColor CapModifierDark = new SKColor(0x4A, 0x4A, 0x52);
        private static readonly SKColor CapDimDark = new SKColor(0x2C, 0x2C, 0x31);
        private static readonly SKColor CapPressedDark = new SKColor(0x5C, 0x5C, 0x68);
        private static readonly SKColor EdgeDark = new SKColor(0x5E, 0x5E, 0x68);
        private static readonly SKColor TextDark = new SKColor(0xED, 0xED, 0xED);
        private static readonly SKColor SecondaryTextDark = new SKColor(0xA8, 0xA8, 0xB0);
        private static readonly SKColor AccentDark = new SKColor(0xFF, 0xD0, 0x40);
        private static readonly SKColor ChangedDark = new SKColor(0xFF, 0xD0, 0x40);
        private static readonly SKColor ArrowDark = new SKColor(0x9C, 0xCF, 0xFF);
        private static readonly SKColor SelectedFillDark = new SKColor(0xC9, 0xCC, 0xD1);
        private static readonly SKColor SelectedTextDark = new SKColor(0x11, 0x11, 0x11);
        private static readonly SKColor SelectedEdgeDark = new SKColor(0x8A, 0x8D, 0x93);

        /* The bevel drawn over a cap's fill: lighter at the top, slightly darker at the bottom edge */
        private static readonly SKColor[] BevelColorsLight =
        {
            new SKColor(0xFF, 0xFF, 0xFF, 0x50), new SKColor(0xFF, 0xFF, 0xFF, 0x00), new SKColor(0x00, 0x00, 0x00, 0x1E),
        };
        private static readonly SKColor[] BevelColorsDark =
        {
            new SKColor(0xFF, 0xFF, 0xFF, 0x1A), new SKColor(0xFF, 0xFF, 0xFF, 0x00), new SKColor(0x00, 0x00, 0x00, 0x33),
        };
        private static readonly float[] BevelPositions = { 0f, 0.5f, 1f };

        private readonly SKPaint _fill = new SKPaint();
        private readonly SKPaint _stroke = new SKPaint();
        private readonly SKPaint _bevel = new SKPaint();
        private readonly GHSkiaFontPaint _text = new GHSkiaFontPaint();
        private bool _disposed;

        /* Built for a geometry at a unit, which fix every cap's and well's place whatever the labels and the area's other
           dimension: one path per cap in layout order, one path per well, and one bevel shader per cap top and bottom,
           shared by the caps of a row and listed per cap in layout order */
        private GHKeyboardGeometry _cacheGeometry;
        private int _cacheUnitKey = -1;
        private bool _cacheDarkMode;
        private readonly List<SKPath> _capPaths = new List<SKPath>();
        private readonly List<SKPath> _wellPaths = new List<SKPath>();
        private readonly Dictionary<long, SKShader> _bevels = new Dictionary<long, SKShader>();
        private readonly List<SKShader> _capBevels = new List<SKShader>();

        public GHKeyboardView()
        {
            _fill.IsAntialias = true;
            _fill.Style = SKPaintStyle.Fill;
            _stroke.IsAntialias = true;
            _stroke.Style = SKPaintStyle.Stroke;
            _bevel.IsAntialias = true;
            _bevel.Style = SKPaintStyle.Fill;
            _text.IsAntialias = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _bevel.Shader = null;
            ClearPaths();
            ClearBevels();
            _cacheGeometry = null;
            _fill.Dispose();
            _stroke.Dispose();
            _bevel.Dispose();
            _text.Dispose();
        }

        /* The category colors: Okabe-Ito plus four, readable on both themes */
        public static SKColor CategoryColor(GHKeyBindingCategory category)
        {
            switch (category)
            {
            case GHKeyBindingCategory.Movement: return new SKColor(0x00, 0x72, 0xB2);
            case GHKeyBindingCategory.Combat: return new SKColor(0xD5, 0x5E, 0x00);
            case GHKeyBindingCategory.Items: return new SKColor(0xE6, 0x9F, 0x00);
            case GHKeyBindingCategory.Magic: return new SKColor(0xCC, 0x79, 0xA7);
            case GHKeyBindingCategory.Interaction: return new SKColor(0x00, 0x9E, 0x73);
            case GHKeyBindingCategory.Info: return new SKColor(0x56, 0xB4, 0xE9);
            case GHKeyBindingCategory.Game: return new SKColor(0xA6, 0x76, 0x1D);
            case GHKeyBindingCategory.Interface: return new SKColor(0x8C, 0x8C, 0x8C);
            case GHKeyBindingCategory.Macros: return new SKColor(0x66, 0xA6, 0x1E);
            case GHKeyBindingCategory.Debug: return new SKColor(0x7B, 0x4F, 0xA0);
            default: return new SKColor(0x6E, 0x6E, 0x6E);
            }
        }

        private SKTypeface RegularTypeface
        {
            get { return GHApp.LatoRegular ?? SKTypeface.Default; }
        }

        private SKTypeface BoldTypeface
        {
            get { return GHApp.LatoBold ?? GHApp.LatoRegular ?? SKTypeface.Default; }
        }

        /* The width of a text in DIPs at a font size in DIPs, in the font of the action labels */
        public float MeasureText(string text, float size)
        {
            if (string.IsNullOrEmpty(text) || _disposed)
                return 0f;
            _text.Typeface = RegularTypeface;
            _text.TextSize = size;
            return _text.MeasureText(text);
        }

        /* The width of a text in DIPs at a font size in DIPs, in the font of the corner legends */
        public float MeasureCornerText(string text, float size)
        {
            if (string.IsNullOrEmpty(text) || _disposed)
                return 0f;
            _text.Typeface = BoldTypeface;
            _text.TextSize = size;
            return _text.MeasureText(text);
        }

        /* scale is canvas pixels per DIP; the layout is in DIPs. focus is the selected key. */
        public void Paint(SKCanvas canvas, float scale, GHKeyboardViewLayout layout, IDictionary<GHPhysicalKey, GHKeyCapState> states,
            ICollection<GHPhysicalKey> highlighted, ICollection<GHPhysicalKey> pressedModifiers, GHPhysicalKey focus, GHPhysicalKey hover,
            bool darkMode)
        {
            canvas.Clear(SKColors.Transparent);
            if (_disposed || layout == null || layout.Caps.Count == 0)
                return;

            EnsureCache(layout, darkMode);
            int saved = canvas.Save();
            try
            {
                canvas.Scale(scale, scale);
                PaintChassis(canvas, layout, darkMode);
                float edge = Math.Min(MaxCapEdge, CapEdgeGapFactor * layout.Gap);
                IReadOnlyList<GHKeyCapLayout> caps = layout.Caps;
                int i;
                for (i = 0; i < caps.Count && i < _capPaths.Count && i < _capBevels.Count; i++)
                {
                    GHKeyCapLayout cap = caps[i];
                    GHKeyCapState state = null;
                    if (states != null)
                        states.TryGetValue(cap.Key, out state);
                    bool isHighlighted = highlighted != null && highlighted.Contains(cap.Key);
                    bool isPressed = pressedModifiers != null && pressedModifiers.Contains(cap.Key);
                    PaintCap(canvas, layout, cap, _capPaths[i], _capBevels[i], state, isHighlighted, isPressed, cap.Key == focus,
                        cap.Key == hover, edge, darkMode);
                }
            }
            finally
            {
                canvas.RestoreToCount(saved);
            }
        }

        /* The unit rounded to 0.01 DIP, the step below which the paths are kept */
        private static int UnitKey(float unit)
        {
            return (int)Math.Round(unit * 100f);
        }

        /* The paths are rebuilt when the kind of geometry or the unit to 0.01 DIP changes, not for a new layout of the
           same geometry and unit, which only has other texts or another size along the axis that does not limit it; the
           bevels also when the theme changes */
        private void EnsureCache(GHKeyboardViewLayout layout, bool darkMode)
        {
            int unitKey = UnitKey(layout.Unit);
            if (_cacheGeometry == null
                || GHKeyboardViewLayout.GeometryKey(layout.Geometry) != GHKeyboardViewLayout.GeometryKey(_cacheGeometry)
                || unitKey != _cacheUnitKey || _capPaths.Count != layout.Caps.Count || _wellPaths.Count != layout.Wells.Count)
            {
                ClearPaths();
                ClearBevels();
                IReadOnlyList<GHKeyCapLayout> caps = layout.Caps;
                int i;
                for (i = 0; i < caps.Count; i++)
                    _capPaths.Add(CreateCapPath(caps[i], CapRadius));
                IReadOnlyList<GHKeyboardWell> wells = layout.Wells;
                for (i = 0; i < wells.Count; i++)
                    _wellPaths.Add(CreateWellPath(wells[i], BlockRadius));
                _cacheGeometry = layout.Geometry;
                _cacheUnitKey = unitKey;
                _cacheDarkMode = darkMode;
                CreateBevels(layout, darkMode);
            }
            else if (darkMode != _cacheDarkMode)
            {
                ClearBevels();
                _cacheDarkMode = darkMode;
                CreateBevels(layout, darkMode);
            }
        }

        /* One bevel shader per cap, from the layout the paths were built from */
        private void CreateBevels(GHKeyboardViewLayout layout, bool darkMode)
        {
            IReadOnlyList<GHKeyCapLayout> caps = layout.Caps;
            int i;
            for (i = 0; i < caps.Count; i++)
                _capBevels.Add(BevelShader(caps[i].Top, caps[i].Bottom, darkMode));
        }

        private void ClearPaths()
        {
            int i;
            for (i = 0; i < _capPaths.Count; i++)
                _capPaths[i].Dispose();
            _capPaths.Clear();
            for (i = 0; i < _wellPaths.Count; i++)
                _wellPaths[i].Dispose();
            _wellPaths.Clear();
        }

        private void ClearBevels()
        {
            _bevel.Shader = null;
            _capBevels.Clear();
            foreach (KeyValuePair<long, SKShader> kv in _bevels)
                kv.Value.Dispose();
            _bevels.Clear();
        }

        /* The bevel shader of caps spanning top..bottom; caps of one row share it */
        private SKShader BevelShader(float top, float bottom, bool darkMode)
        {
            long key = ((long)(int)Math.Round(top * 8f) << 32) | (uint)(int)Math.Round(bottom * 8f);
            SKShader shader;
            if (_bevels.TryGetValue(key, out shader))
                return shader;
            shader = SKShader.CreateLinearGradient(new SKPoint(0f, top), new SKPoint(0f, bottom),
                darkMode ? BevelColorsDark : BevelColorsLight, BevelPositions, SKShaderTileMode.Clamp);
            _bevels[key] = shader;
            return shader;
        }

        private static SKPath CreateCapPath(GHKeyCapLayout cap, float radius)
        {
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder sink = new SKPathBuilder())
            {
                AddCapShape(sink, cap, radius);
                return sink.Snapshot();
            }
#else
            SKPath path = new SKPath();
            AddCapShape(path, cap, radius);
            return path;
#endif
        }

        private static void AddCapShape(PathSink sink, GHKeyCapLayout cap, float radius)
        {
            if (!cap.IsIsoEnter)
            {
                sink.AddRoundRect(new SKRect(cap.Left, cap.Top, cap.Right, cap.Bottom), radius, radius, SKPathDirection.Clockwise);
                return;
            }
            sink.MoveTo(cap.Left, cap.Top);
            sink.LineTo(cap.Right, cap.Top);
            sink.LineTo(cap.Right, cap.Bottom);
            sink.LineTo(cap.NotchRight, cap.Bottom);
            sink.LineTo(cap.NotchRight, cap.NotchTop);
            sink.LineTo(cap.Left, cap.NotchTop);
            sink.Close();
        }

        private static SKPath CreateWellPath(GHKeyboardWell well, float radius)
        {
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder sink = new SKPathBuilder())
            {
                AddWellShape(sink, well, radius);
                return sink.Snapshot();
            }
#else
            SKPath path = new SKPath();
            AddWellShape(path, well, radius);
            return path;
#endif
        }

        /* Each of the well's contours with its corners rounded to radius, or to half the shorter edge beside a corner */
        private static void AddWellShape(PathSink sink, GHKeyboardWell well, float radius)
        {
            IReadOnlyList<float[]> contours = well.Contours;
            int ci;
            for (ci = 0; ci < contours.Count; ci++)
            {
                float[] c = contours[ci];
                int n = c.Length / 2;
                if (n < 3)
                    continue;
                sink.MoveTo((c[0] + c[2]) / 2f, (c[1] + c[3]) / 2f);
                int step;
                for (step = 1; step <= n; step++)
                {
                    int i = step % n;
                    int p = (i + n - 1) % n;
                    int q = (i + 1) % n;
                    float x = c[2 * i];
                    float y = c[2 * i + 1];
                    float inX = x - c[2 * p];
                    float inY = y - c[2 * p + 1];
                    float outX = c[2 * q] - x;
                    float outY = c[2 * q + 1] - y;
                    float inLength = (float)Math.Sqrt(inX * inX + inY * inY);
                    float outLength = (float)Math.Sqrt(outX * outX + outY * outY);
                    if (inLength <= 0f || outLength <= 0f)
                    {
                        sink.LineTo(x, y);
                        continue;
                    }
                    float r = Math.Min(radius, Math.Min(inLength, outLength) / 2f);
                    inX /= inLength;
                    inY /= inLength;
                    outX /= outLength;
                    outY /= outLength;
                    float ax = x - inX * r;
                    float ay = y - inY * r;
                    float bx = x + outX * r;
                    float by = y + outY * r;
                    sink.LineTo(ax, ay);
                    float handle = r * CurveKappa;
                    sink.CubicTo(ax + inX * handle, ay + inY * handle, bx - outX * handle, by - outY * handle, bx, by);
                }
                sink.Close();
            }
        }

        /* The panel behind the keys: a plate, dark brown on the light theme and silver-gray on the dark one, with a
           lighter bevel line inside its outline, and a recessed well around each cluster of keys, darker along its top
           and left inner edges and lighter along its bottom and right */
        private void PaintChassis(SKCanvas canvas, GHKeyboardViewLayout layout, bool darkMode)
        {
            SKRect chassis = new SKRect(layout.ChassisLeft, layout.ChassisTop, layout.ChassisRight, layout.ChassisBottom);
            if (chassis.Width <= 0f || chassis.Height <= 0f)
                return;
            SKColor chassisColor = darkMode ? ChassisDark : ChassisLight;
            _fill.Color = chassisColor;
            canvas.DrawRoundRect(chassis, ChassisRadius, ChassisRadius, _fill);

            float bevel = 0.5f + ChassisBevelInset;
            if (chassis.Width > 2f * bevel && chassis.Height > 2f * bevel)
            {
                _stroke.Color = Lighten(chassisColor, ChassisBevelLighten);
                _stroke.StrokeWidth = 1f;
                SKRect inner = new SKRect(chassis.Left + bevel, chassis.Top + bevel, chassis.Right - bevel, chassis.Bottom - bevel);
                float innerRadius = Math.Max(0f, ChassisRadius - bevel);
                canvas.DrawRoundRect(inner, innerRadius, innerRadius, _stroke);
            }

            SKColor well = darkMode ? WellDark : WellLight;
            SKColor shade = darkMode ? WellShadeDark : WellShadeLight;
            SKColor rim = darkMode ? WellRimDark : WellRimLight;
            int i;
            for (i = 0; i < _wellPaths.Count; i++)
            {
                SKPath path = _wellPaths[i];
                _fill.Color = well;
                canvas.DrawPath(path, _fill);
                /* The outline moved half a DIP down and right, clipped to the well, leaves a 1 DIP line on its top and
                   left inner edges; moved up and left, on its bottom and right */
                canvas.Save();
                canvas.ClipPath(path, SKClipOperation.Intersect, true);
                _stroke.StrokeWidth = 1f;
                _stroke.Color = shade;
                canvas.Translate(0.5f, 0.5f);
                canvas.DrawPath(path, _stroke);
                _stroke.Color = rim;
                canvas.Translate(-1f, -1f);
                canvas.DrawPath(path, _stroke);
                canvas.Restore();
            }

            _stroke.Color = darkMode ? ChassisOutlineDark : ChassisOutlineLight;
            _stroke.StrokeWidth = 1f;
            SKRect outline = new SKRect(chassis.Left + 0.5f, chassis.Top + 0.5f, chassis.Right - 0.5f, chassis.Bottom - 0.5f);
            canvas.DrawRoundRect(outline, ChassisRadius - 0.5f, ChassisRadius - 0.5f, _stroke);
        }

        /* A cap with an action: its face is its cap color this far toward its category color, its lower edge and its
           outline the edge color this far toward it. On the light theme the movement arrows are the movement color this
           far toward the text color, to keep their contrast on the tinted face. */
        private const float CapTintLight = 0.22f;
        private const float CapTintDark = 0.30f;
        private const float EdgeTint = 0.5f;
        private const float OutlineTint = 0.35f;
        private const float ArrowDarkenLight = 0.3f;
        /* The secondary text color on a tinted face is this far toward the text color */
        private const float SecondaryOnTint = 0.4f;

        /* A color moved toward another by amount (0..1) */
        private static SKColor Blend(SKColor c, SKColor toward, float amount)
        {
            return new SKColor(
                (byte)(c.Red + (toward.Red - c.Red) * amount),
                (byte)(c.Green + (toward.Green - c.Green) * amount),
                (byte)(c.Blue + (toward.Blue - c.Blue) * amount),
                c.Alpha);
        }

        /* A color moved toward white by amount (0..1) */
        private static SKColor Lighten(SKColor c, float amount)
        {
            return new SKColor(
                (byte)(c.Red + (255 - c.Red) * amount),
                (byte)(c.Green + (255 - c.Green) * amount),
                (byte)(c.Blue + (255 - c.Blue) * amount),
                c.Alpha);
        }

        /* edge is the height of the cap's lower edge; bevel is the cap's bevel shader. The selected (focused) key is a
           solid cap in the selected fill with its texts and marks in the selected text color, and has no hover
           lightening, bevel or highlight tint. */
        private void PaintCap(SKCanvas canvas, GHKeyboardViewLayout layout, GHKeyCapLayout cap, SKPath path, SKShader bevel,
            GHKeyCapState state, bool highlighted, bool pressed, bool focused, bool hovered, float edge, bool darkMode)
        {
            bool modifier = state != null && state.Has(GHKeyCapFlags.Modifier);
            bool reserved = state != null && state.Has(GHKeyCapFlags.Reserved);
            bool unavailable = state == null || state.Has(GHKeyCapFlags.Unavailable);
            bool free = state != null && state.Has(GHKeyCapFlags.Free);
            bool locked = state != null && (state.Has(GHKeyCapFlags.SchemeKey) || state.Has(GHKeyCapFlags.CountDigit));
            bool blocked = reserved || unavailable;
            /* A free key is a flat, darker cap with no lower edge and no bevel */
            bool recessed = free && !modifier && !blocked && !focused;
            bool tinted = highlighted && !focused;
            /* The category tint, which a highlighted or selected key does not have */
            bool hasCategory = state != null && state.HasCategory && !tinted && !focused;
            SKColor category = hasCategory ? CategoryColor(state.Category) : SKColors.Empty;

            SKColor capColor = darkMode ? CapDark : CapLight;
            if (modifier)
                capColor = darkMode ? CapModifierDark : CapModifierLight;
            else if (blocked)
                capColor = darkMode ? CapDimDark : CapDimLight;
            else if (free)
                capColor = darkMode ? CapFreeDark : CapFreeLight;
            if (pressed)
                capColor = darkMode ? CapPressedDark : CapPressedLight;
            if (hasCategory)
                capColor = Blend(capColor, category, darkMode ? CapTintDark : CapTintLight);
            if (hovered && !focused)
                capColor = Lighten(capColor, darkMode ? 0.12f : 0.35f);
            SKColor textColor = darkMode ? TextDark : TextLight;
            SKColor secondaryColor = darkMode ? SecondaryTextDark : SecondaryTextLight;
            SKColor accent = darkMode ? AccentDark : AccentLight;
            SKColor edgeColor = darkMode ? EdgeDark : EdgeLight;
            SKColor outlineColor = edgeColor;
            if (hasCategory)
            {
                outlineColor = Blend(edgeColor, category, OutlineTint);
                edgeColor = Blend(edgeColor, category, EdgeTint);
                secondaryColor = Blend(secondaryColor, textColor, SecondaryOnTint);
            }
            else if (recessed)
            {
                outlineColor = darkMode ? FreeOutlineDark : FreeOutlineLight;
            }
            SKColor selectedFill = darkMode ? SelectedFillDark : SelectedFillLight;
            if (focused)
            {
                capColor = selectedFill;
                textColor = darkMode ? SelectedTextDark : SelectedTextLight;
                secondaryColor = textColor;
                edgeColor = darkMode ? SelectedEdgeDark : SelectedEdgeLight;
                outlineColor = edgeColor;
            }

            /* An opaque lower edge: the cap's shape edge DIPs lower, under the face. A pressed modifier has none, and its
               face and everything on it is drawn that much lower. */
            canvas.Save();
            if (pressed)
            {
                canvas.Translate(0f, edge);
            }
            else if (edge > 0f && !recessed)
            {
                canvas.Translate(0f, edge);
                _fill.Color = edgeColor;
                canvas.DrawPath(path, _fill);
                canvas.Translate(0f, -edge);
            }

            _fill.Color = capColor;
            canvas.DrawPath(path, _fill);
            if (!focused && !recessed && bevel != null)
            {
                _bevel.Shader = bevel;
                canvas.DrawPath(path, _bevel);
                _bevel.Shader = null;
            }

            if (tinted)
            {
                _fill.Color = accent.WithAlpha(0x38);
                canvas.DrawPath(path, _fill);
            }

            /* Reserved and unavailable keys: a light hatch */
            if (blocked)
            {
                canvas.Save();
                canvas.ClipPath(path, SKClipOperation.Intersect, true);
                _stroke.Color = textColor.WithAlpha(focused ? (byte)0x40 : (byte)0x26);
                _stroke.StrokeWidth = 1f;
                float step = Math.Max(5f, layout.Unit * 0.16f);
                float h = cap.Bottom - cap.Top;
                float x;
                for (x = cap.Left - h; x < cap.Right; x += step)
                    canvas.DrawLine(x, cap.Bottom, x + h, cap.Top, _stroke);
                canvas.Restore();
            }

            /* The category band */
            if (state != null && state.HasCategory)
            {
                canvas.Save();
                canvas.ClipPath(path, SKClipOperation.Intersect, true);
                _fill.Color = CategoryColor(state.Category);
                canvas.DrawRect(new SKRect(cap.Left, cap.Top, cap.Right, cap.BandBottom), _fill);
                canvas.Restore();
            }

            _stroke.Color = tinted ? accent : outlineColor;
            _stroke.StrokeWidth = tinted ? 1.5f : 1f;
            canvas.DrawPath(path, _stroke);

            /* Corner: what the key types on this layer */
            if (!string.IsNullOrEmpty(cap.Corner))
            {
                _text.Typeface = BoldTypeface;
                _text.TextSize = cap.CornerSize;
                _text.Color = blocked ? secondaryColor : textColor;
                _text.DrawTextOnCanvas(canvas, cap.Corner, cap.CornerLeft, cap.CornerBaseline, SKTextAlign.Left);
            }
            else if (cap.HasCornerArrow)
            {
                DrawCornerArrow(canvas, cap, blocked ? secondaryColor : textColor);
            }

            float markSize = Math.Max(6f, Math.Min(10f, layout.Unit * 0.2f));
            float markRight = cap.Right - Math.Max(2f, layout.Unit * 0.05f);
            float markTop = cap.BandBottom + 1.5f;

            /* Lock for scheme keys, count digits and reserved keys, on the hovered or selected key only */
            if ((locked || reserved) && (hovered || focused))
            {
                DrawLock(canvas, markRight - markSize, markTop, markSize, textColor);
                markRight -= markSize + 2f;
            }
            if (state != null && state.Has(GHKeyCapFlags.Changed))
            {
                _fill.Color = focused ? textColor : darkMode ? ChangedDark : ChangedLight;
                float r = markSize * 0.3f;
                canvas.DrawCircle(markRight - r, markTop + markSize / 2f, r, _fill);
                markRight -= 2f * r + 2f;
            }
            if (state != null && state.Has(GHKeyCapFlags.Pending))
            {
                DrawClock(canvas, markRight - markSize, markTop, markSize, textColor);
                markRight -= markSize + 2f;
            }
            if (state != null && !string.IsNullOrEmpty(state.Badge))
            {
                _text.Typeface = BoldTypeface;
                _text.TextSize = Math.Max(7f, cap.CornerSize * 0.8f);
                _text.Color = secondaryColor;
                if (markRight - _text.MeasureText(state.Badge) > cap.CornerLeft + cap.CornerSize)
                    _text.DrawTextOnCanvas(canvas, state.Badge, markRight, cap.CornerBaseline, SKTextAlign.Right);
            }

            /* Body: a direction arrow or the action's short name on one or two lines */
            if (state != null && state.IsMove)
            {
                SKColor arrowColor = focused ? textColor : darkMode ? ArrowDark
                    : Blend(CategoryColor(GHKeyBindingCategory.Movement), TextLight, ArrowDarkenLight);
                DrawArrows(canvas, cap, state.MoveDir, state.MoveMode, arrowColor);
            }
            else if (!string.IsNullOrEmpty(cap.Label))
            {
                _text.Typeface = RegularTypeface;
                _text.TextSize = cap.LabelSize;
                _text.Color = locked ? secondaryColor : textColor;
                float cx = (cap.LabelLeft + cap.LabelRight) / 2f;
                _text.DrawTextOnCanvas(canvas, cap.Label, cx, cap.LabelBaseline, SKTextAlign.Center);
                if (!string.IsNullOrEmpty(cap.LabelSecondLine))
                    _text.DrawTextOnCanvas(canvas, cap.LabelSecondLine, cx, cap.LabelSecondBaseline, SKTextAlign.Center);
            }

            /* The selected key: a 2 DIP ring in its fill color just outside its edge */
            if (focused)
            {
                _stroke.Color = selectedFill;
                _stroke.StrokeWidth = 2f;
                if (cap.IsIsoEnter)
                {
                    canvas.DrawPath(path, _stroke);
                }
                else
                {
                    SKRect r = new SKRect(cap.Left - 1f, cap.Top - 1f, cap.Right + 1f, cap.Bottom + 1f);
                    canvas.DrawRoundRect(r, CapRadius + 1f, CapRadius + 1f, _stroke);
                }
            }
            canvas.Restore();
        }

        private void DrawLock(SKCanvas canvas, float x, float y, float size, SKColor color)
        {
            float bodyTop = y + size * 0.45f;
            _fill.Color = color;
            canvas.DrawRect(new SKRect(x, bodyTop, x + size, y + size), _fill);
            _stroke.Color = color;
            _stroke.StrokeWidth = Math.Max(1f, size * 0.14f);
            SKRect arc = new SKRect(x + size * 0.2f, y, x + size * 0.8f, bodyTop + size * 0.3f);
            canvas.DrawArc(arc, 180f, 180f, false, _stroke);
        }

        private void DrawClock(SKCanvas canvas, float x, float y, float size, SKColor color)
        {
            float r = size / 2f;
            float cx = x + r;
            float cy = y + r;
            _stroke.Color = color;
            _stroke.StrokeWidth = Math.Max(1f, size * 0.12f);
            canvas.DrawCircle(cx, cy, r - _stroke.StrokeWidth / 2f, _stroke);
            canvas.DrawLine(cx, cy, cx, cy - r * 0.6f, _stroke);
            canvas.DrawLine(cx, cy, cx + r * 0.45f, cy, _stroke);
        }

        /* One arrow for a step, two for far, three for run, pointing in the direction, sized to the label size and
           centered in the label area, in 1.5 DIP strokes */
        private void DrawArrows(SKCanvas canvas, GHKeyCapLayout cap, GHMoveDir dir, GHMoveMode mode, SKColor color)
        {
            float dx, dy;
            DirectionVector(dir, out dx, out dy);
            float cx = (cap.LabelLeft + cap.LabelRight) / 2f;
            float cy = (cap.LabelTop + cap.LabelBottom) / 2f;
            float room = Math.Min(cap.LabelRight - cap.LabelLeft, cap.LabelBottom - cap.LabelTop) * 0.45f;
            float extent = Math.Min(cap.LabelSize * 0.75f, room);
            if (extent <= 1f)
                return;
            int heads = mode == GHMoveMode.Run ? 3 : mode == GHMoveMode.Far ? 2 : 1;
            _stroke.Color = color;
            _stroke.StrokeWidth = ArrowStrokeWidth;
            _stroke.StrokeCap = SKStrokeCap.Round;
            float x0 = cx - dx * extent;
            float y0 = cy - dy * extent;
            float x1 = cx + dx * extent;
            float y1 = cy + dy * extent;
            canvas.DrawLine(x0, y0, x1, y1, _stroke);
            float head = Math.Min(cap.LabelSize * 0.4f, extent * 0.6f);
            float spacing = Math.Min(cap.LabelSize * 0.32f, extent * 0.45f);
            int i;
            for (i = 0; i < heads; i++)
            {
                float tx = x1 - dx * spacing * i;
                float ty = y1 - dy * spacing * i;
                /* The two barbs at +-135 degrees from the direction */
                float bx1 = tx + (-dx - dy) * head * 0.7071f;
                float by1 = ty + (-dy + dx) * head * 0.7071f;
                float bx2 = tx + (-dx + dy) * head * 0.7071f;
                float by2 = ty + (-dy - dx) * head * 0.7071f;
                canvas.DrawLine(tx, ty, bx1, by1, _stroke);
                canvas.DrawLine(tx, ty, bx2, by2, _stroke);
            }
            _stroke.StrokeCap = SKStrokeCap.Butt;
        }

        /* An arrow key's corner when its name does not fit: one arrow as tall as the corner text, at its left */
        private void DrawCornerArrow(SKCanvas canvas, GHKeyCapLayout cap, SKColor color)
        {
            float dx, dy;
            DirectionVector(cap.CornerArrowDir, out dx, out dy);
            float half = Math.Min(cap.CornerSize, cap.CornerRight - cap.CornerLeft) * 0.4f;
            if (half <= 1f)
                return;
            float cx = cap.CornerLeft + half;
            float cy = (cap.CornerTop + cap.CornerBottom) / 2f;
            _stroke.Color = color;
            _stroke.StrokeWidth = ArrowStrokeWidth;
            _stroke.StrokeCap = SKStrokeCap.Round;
            float tx = cx + dx * half;
            float ty = cy + dy * half;
            canvas.DrawLine(cx - dx * half, cy - dy * half, tx, ty, _stroke);
            float head = half * 0.7f;
            canvas.DrawLine(tx, ty, tx + (-dx - dy) * head * 0.7071f, ty + (-dy + dx) * head * 0.7071f, _stroke);
            canvas.DrawLine(tx, ty, tx + (-dx + dy) * head * 0.7071f, ty + (-dy - dx) * head * 0.7071f, _stroke);
            _stroke.StrokeCap = SKStrokeCap.Butt;
        }

        /* A unit vector on the screen, y downward */
        private static void DirectionVector(GHMoveDir dir, out float dx, out float dy)
        {
            const float d = 0.7071f;
            switch (dir)
            {
            case GHMoveDir.W: dx = -1f; dy = 0f; break;
            case GHMoveDir.NW: dx = -d; dy = -d; break;
            case GHMoveDir.N: dx = 0f; dy = -1f; break;
            case GHMoveDir.NE: dx = d; dy = -d; break;
            case GHMoveDir.E: dx = 1f; dy = 0f; break;
            case GHMoveDir.SE: dx = d; dy = d; break;
            case GHMoveDir.S: dx = 0f; dy = 1f; break;
            case GHMoveDir.SW: dx = -d; dy = d; break;
            default: dx = 0f; dy = 0f; break;
            }
        }
    }
}
