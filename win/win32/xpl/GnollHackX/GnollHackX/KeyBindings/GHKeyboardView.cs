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
    /* Paints the Key Bindings screen's drawn keyboard from a GHKeyboardViewLayout and the keycap states: caps, category
       bands, corner characters, action names, direction arrows and the state marks (lock, hatch, count, changed dot,
       pending clock, "as A" badge), the highlight of the selected action's keys, the focus ring and the hover. Keeps its
       paints and fonts between paints. UI thread only. */
    public sealed class GHKeyboardView : IDisposable
    {
        private readonly SKPaint _fill = new SKPaint();
        private readonly SKPaint _stroke = new SKPaint();
        private readonly GHSkiaFontPaint _text = new GHSkiaFontPaint();
        private SKPath _path = new SKPath();
        private bool _disposed;

        public GHKeyboardView()
        {
            _fill.IsAntialias = true;
            _fill.Style = SKPaintStyle.Fill;
            _stroke.IsAntialias = true;
            _stroke.Style = SKPaintStyle.Stroke;
            _text.IsAntialias = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _fill.Dispose();
            _stroke.Dispose();
            _text.Dispose();
            _path.Dispose();
        }

        /* The category colors: Okabe-Ito plus three, readable on both themes */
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

        /* The width of a text in DIPs at a font size in DIPs, in the font the labels use */
        public float MeasureText(string text, float size)
        {
            if (string.IsNullOrEmpty(text) || _disposed)
                return 0f;
            _text.Typeface = RegularTypeface;
            _text.TextSize = size;
            return _text.MeasureText(text);
        }

        /* scale is canvas pixels per DIP; the layout is in DIPs */
        public void Paint(SKCanvas canvas, float scale, GHKeyboardViewLayout layout, IDictionary<GHPhysicalKey, GHKeyCapState> states,
            ICollection<GHPhysicalKey> highlighted, ICollection<GHPhysicalKey> pressedModifiers, GHPhysicalKey focus, GHPhysicalKey hover,
            bool darkMode)
        {
            canvas.Clear(SKColors.Transparent);
            if (_disposed || layout == null || layout.Caps.Count == 0)
                return;

            canvas.Save();
            canvas.Scale(scale, scale);
            float radius = Math.Max(2f, layout.Unit * 0.1f);
            foreach (GHKeyCapLayout cap in layout.Caps)
            {
                GHKeyCapState state = null;
                if (states != null)
                    states.TryGetValue(cap.Key, out state);
                bool isHighlighted = highlighted != null && highlighted.Contains(cap.Key);
                bool isPressed = pressedModifiers != null && pressedModifiers.Contains(cap.Key);
                PaintCap(canvas, layout, cap, state, radius, isHighlighted, isPressed, cap.Key == focus, cap.Key == hover, darkMode);
            }
            canvas.Restore();
        }

        private void BuildCapPath(GHKeyCapLayout cap, float radius)
        {
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder sink = new SKPathBuilder())
            {
                AddCapShape(sink, cap, radius);
                SKPath previous = _path;
                _path = sink.Snapshot();
                previous.Dispose();
            }
#else
            _path.Reset();
            AddCapShape(_path, cap, radius);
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

        private void PaintCap(SKCanvas canvas, GHKeyboardViewLayout layout, GHKeyCapLayout cap, GHKeyCapState state, float radius,
            bool highlighted, bool pressed, bool focused, bool hovered, bool darkMode)
        {
            bool modifier = state != null && state.Has(GHKeyCapFlags.Modifier);
            bool reserved = state != null && state.Has(GHKeyCapFlags.Reserved);
            bool unavailable = state == null || state.Has(GHKeyCapFlags.Unavailable);
            bool free = state != null && state.Has(GHKeyCapFlags.Free);
            bool locked = state != null && (state.Has(GHKeyCapFlags.SchemeKey) || state.Has(GHKeyCapFlags.CountDigit));
            bool dim = unavailable || free || reserved;

            SKColor capColor = darkMode ? new SKColor(0x2C, 0x2C, 0x30) : new SKColor(0xF3, 0xEF, 0xE4);
            if (modifier)
                capColor = darkMode ? new SKColor(0x3A, 0x3A, 0x40) : new SKColor(0xDD, 0xD8, 0xCB);
            else if (dim)
                capColor = darkMode ? new SKColor(0x22, 0x22, 0x25) : new SKColor(0xE6, 0xE2, 0xD8);
            if (pressed)
                capColor = darkMode ? new SKColor(0x55, 0x55, 0x60) : new SKColor(0xC8, 0xC2, 0xB0);
            SKColor edgeColor = darkMode ? new SKColor(0x58, 0x58, 0x60) : new SKColor(0x9A, 0x94, 0x86);
            SKColor textColor = darkMode ? new SKColor(0xF0, 0xF0, 0xF0) : new SKColor(0x1A, 0x1A, 0x1A);
            SKColor dimTextColor = darkMode ? new SKColor(0x8A, 0x8A, 0x90) : new SKColor(0x80, 0x7A, 0x70);

            BuildCapPath(cap, radius);
            _fill.Color = capColor;
            canvas.DrawPath(_path, _fill);

            if (hovered)
            {
                _fill.Color = darkMode ? new SKColor(0xFF, 0xFF, 0xFF, 0x22) : new SKColor(0x00, 0x00, 0x00, 0x14);
                canvas.DrawPath(_path, _fill);
            }

            /* Reserved and unavailable keys: a hatch */
            if (reserved || unavailable)
            {
                canvas.Save();
                canvas.ClipPath(_path, SKClipOperation.Intersect, true);
                _stroke.Color = darkMode ? new SKColor(0xFF, 0xFF, 0xFF, 0x1C) : new SKColor(0x00, 0x00, 0x00, 0x18);
                _stroke.StrokeWidth = 1f;
                float step = Math.Max(4f, layout.Unit * 0.14f);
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
                canvas.ClipPath(_path, SKClipOperation.Intersect, true);
                _fill.Color = CategoryColor(state.Category);
                canvas.DrawRect(new SKRect(cap.Left, cap.Top, cap.Right, cap.BandBottom), _fill);
                canvas.Restore();
            }

            _stroke.Color = edgeColor;
            _stroke.StrokeWidth = 1f;
            canvas.DrawPath(_path, _stroke);

            /* Corner: what the key types on this layer */
            if (!string.IsNullOrEmpty(cap.Corner))
            {
                _text.Typeface = RegularTypeface;
                _text.TextSize = cap.CornerSize;
                _text.Color = dim ? dimTextColor : textColor;
                float baseline = cap.CornerTop - _text.FontMetrics.Ascent;
                _text.DrawTextOnCanvas(canvas, cap.Corner, cap.CornerLeft, baseline, SKTextAlign.Left);
            }

            float markSize = Math.Max(6f, Math.Min(10f, layout.Unit * 0.2f));
            float markRight = cap.Right - Math.Max(2f, layout.Unit * 0.06f);
            float markTop = cap.BandBottom + 1.5f;

            /* Lock for scheme keys, count digits and reserved keys */
            if (locked || reserved)
            {
                DrawLock(canvas, markRight - markSize, markTop, markSize, dim ? dimTextColor : textColor);
                markRight -= markSize + 2f;
            }
            if (state != null && state.Has(GHKeyCapFlags.Changed))
            {
                _fill.Color = darkMode ? new SKColor(0xFF, 0xD0, 0x40) : new SKColor(0xC0, 0x80, 0x00);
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
                _text.Color = dimTextColor;
                float baseline = cap.CornerTop - _text.FontMetrics.Ascent;
                if (markRight - _text.MeasureText(state.Badge) > cap.CornerLeft + cap.CornerSize)
                    _text.DrawTextOnCanvas(canvas, state.Badge, markRight, baseline, SKTextAlign.Right);
            }

            /* Body: a direction arrow or the action's short name */
            if (state != null && state.IsMove)
            {
                SKColor arrowColor = darkMode ? new SKColor(0x9C, 0xCF, 0xFF) : CategoryColor(GHKeyBindingCategory.Movement);
                DrawArrows(canvas, cap, state.MoveDir, state.MoveMode, arrowColor);
            }
            else if (!string.IsNullOrEmpty(cap.Label))
            {
                _text.Typeface = RegularTypeface;
                _text.TextSize = cap.LabelSize;
                _text.Color = locked ? dimTextColor : textColor;
                SKFontMetrics m = _text.FontMetrics;
                float mid = (cap.LabelTop + cap.LabelBottom) / 2f;
                float baseline = mid - (m.Ascent + m.Descent) / 2f;
                _text.DrawTextOnCanvas(canvas, cap.Label, (cap.LabelLeft + cap.LabelRight) / 2f, baseline, SKTextAlign.Center);
            }

            if (highlighted)
            {
                _stroke.Color = darkMode ? new SKColor(0xFF, 0xD0, 0x40) : new SKColor(0xB0, 0x70, 0x00);
                _stroke.StrokeWidth = 2.5f;
                canvas.DrawPath(_path, _stroke);
            }
            if (focused)
            {
                _stroke.Color = darkMode ? new SKColor(0x40, 0xC0, 0xFF) : new SKColor(0x00, 0x60, 0xC0);
                _stroke.StrokeWidth = 2f;
                if (cap.IsIsoEnter)
                {
                    canvas.DrawPath(_path, _stroke);
                }
                else
                {
                    SKRect r = new SKRect(cap.Left - 2.5f, cap.Top - 2.5f, cap.Right + 2.5f, cap.Bottom + 2.5f);
                    canvas.DrawRoundRect(r, radius + 2f, radius + 2f, _stroke);
                }
            }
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

        /* One arrow for a step, two for far, three for run, pointing in the direction, centered in the label area */
        private void DrawArrows(SKCanvas canvas, GHKeyCapLayout cap, GHMoveDir dir, GHMoveMode mode, SKColor color)
        {
            float dx, dy;
            DirectionVector(dir, out dx, out dy);
            float cx = (cap.LabelLeft + cap.LabelRight) / 2f;
            float cy = (cap.LabelTop + cap.LabelBottom) / 2f;
            float extent = Math.Min(cap.LabelRight - cap.LabelLeft, cap.LabelBottom - cap.LabelTop) * 0.45f;
            if (extent <= 1f)
                return;
            int heads = mode == GHMoveMode.Run ? 3 : mode == GHMoveMode.Far ? 2 : 1;
            _stroke.Color = color;
            _stroke.StrokeWidth = Math.Max(1.5f, extent * 0.16f);
            _stroke.StrokeCap = SKStrokeCap.Round;
            float x0 = cx - dx * extent;
            float y0 = cy - dy * extent;
            float x1 = cx + dx * extent;
            float y1 = cy + dy * extent;
            canvas.DrawLine(x0, y0, x1, y1, _stroke);
            float head = extent * 0.55f;
            float spacing = extent * 0.45f;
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
