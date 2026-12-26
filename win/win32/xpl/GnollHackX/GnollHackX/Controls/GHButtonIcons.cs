using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;

namespace GnollHackM
#else
using Xamarin.Forms;
using SkiaSharp.Views.Forms;

namespace GnollHackX.Controls
#endif
{
    public enum GHButtonIcon
    {
        None = 0,
        Import,
        Save,
        Rename,
        Share,
        Delete,
        Apply,
        Check,
        Add,
        Duplicate,
        Revert,
        Subtract,
        Up,
        Down
    }

    /* Line icons drawn on a 24-unit grid with round caps and joins, scaled to the requested size */
    public static class GHButtonIcons
    {
        public const double DesktopIconSize = 20;  /* DIP, in a 36 DIP button */
        public const double TouchIconSize = 24;    /* DIP, in a 44 DIP button */
        public const float StrokeUnits = 2f;       /* line width on the 24-unit grid */

        private const float GridUnits = 24f;

        /* PNG bytes by icon, ARGB color and pixel size */
        private static readonly Dictionary<long, byte[]> _cache = new Dictionary<long, byte[]>();

        /* Draws icon in color, filling a square of sizePixels at the canvas origin */
        public static void Draw(SKCanvas canvas, GHButtonIcon icon, float sizePixels, SKColor color)
        {
            if (canvas == null || icon == GHButtonIcon.None || sizePixels <= 0)
                return;

            int saveCount = canvas.Save();
            try
            {
                /* Segments overlap at their round ends, so a translucent color is drawn opaque into a layer that is
                   composited at the color's alpha */
                if (color.Alpha < 255)
                {
                    using (SKPaint layer = new SKPaint())
                    {
                        layer.Color = new SKColor(0, 0, 0, color.Alpha);
                        canvas.SaveLayer(layer);
                    }
                }
                canvas.Scale(sizePixels / GridUnits);
                using (SKPaint stroke = new SKPaint())
                using (SKPaint fill = new SKPaint())
                {
                    stroke.IsAntialias = true;
                    stroke.Style = SKPaintStyle.Stroke;
                    stroke.StrokeWidth = StrokeUnits;
                    stroke.StrokeCap = SKStrokeCap.Round;
                    stroke.Color = color.WithAlpha(255);

                    fill.IsAntialias = true;
                    fill.Style = SKPaintStyle.Fill;
                    fill.Color = color.WithAlpha(255);

                    switch (icon)
                    {
                    case GHButtonIcon.Import:
                        DrawImport(canvas, stroke);
                        break;
                    case GHButtonIcon.Save:
                        DrawSave(canvas, stroke);
                        break;
                    case GHButtonIcon.Rename:
                        DrawRename(canvas, stroke);
                        break;
                    case GHButtonIcon.Share:
                        if (GHApp.IsiOS || GHApp.IsMacOS)
                            DrawShareApple(canvas, stroke);
                        else
                            DrawShareNodes(canvas, stroke, fill);
                        break;
                    case GHButtonIcon.Delete:
                        DrawDelete(canvas, stroke);
                        break;
                    case GHButtonIcon.Apply:
                        DrawApply(canvas, stroke);
                        break;
                    case GHButtonIcon.Check:
                        DrawPolyline(canvas, stroke, 5, 12.5f, 10, 17.5f, 19, 7);
                        break;
                    case GHButtonIcon.Add:
                        canvas.DrawLine(12, 5, 12, 19, stroke);
                        canvas.DrawLine(5, 12, 19, 12, stroke);
                        break;
                    case GHButtonIcon.Duplicate:
                        DrawDuplicate(canvas, stroke);
                        break;
                    case GHButtonIcon.Revert:
                        DrawRevert(canvas, stroke);
                        break;
                    case GHButtonIcon.Subtract:
                        canvas.DrawLine(5, 12, 19, 12, stroke);
                        break;
                    case GHButtonIcon.Up:
                        canvas.DrawLine(12, 5, 12, 19, stroke);
                        DrawPolyline(canvas, stroke, 6, 11, 12, 5, 18, 11);
                        break;
                    case GHButtonIcon.Down:
                        canvas.DrawLine(12, 5, 12, 19, stroke);
                        DrawPolyline(canvas, stroke, 6, 13, 12, 19, 18, 13);
                        break;
                    default:
                        break;
                    }
                }
            }
            finally
            {
                canvas.RestoreToCount(saveCount);
            }
        }

        /* A PNG of the icon, drawn at sizeDip * max(2, GHApp.DisplayDensity) pixels, cached by icon, color and pixel
           size; UI thread */
        public static ImageSource ImageSourceFor(GHButtonIcon icon, Color color, double sizeDip)
        {
            if (icon == GHButtonIcon.None)
                return null;

            try
            {
                int pixelSize = (int)Math.Ceiling(sizeDip * Math.Max(2.0, GHApp.DisplayDensity));
                if (pixelSize < 1)
                    pixelSize = 1;
                if (pixelSize > 0xFFFF)
                    pixelSize = 0xFFFF;

                SKColor skColor = ConvertColor(color);
                uint argb = (uint)skColor;
                long key = ((long)((int)icon & 0xFF) << 48) | ((long)pixelSize << 32) | (long)argb;

                byte[] bytes;
                if (!_cache.TryGetValue(key, out bytes))
                {
                    using (SKBitmap bitmap = new SKBitmap(pixelSize, pixelSize, SKImageInfo.PlatformColorType, SKAlphaType.Premul))
                    {
                        using (SKCanvas canvas = new SKCanvas(bitmap))
                        {
                            canvas.Clear(SKColors.Transparent);
                            Draw(canvas, icon, pixelSize, skColor);
                        }
                        using (SKImage image = SKImage.FromBitmap(bitmap))
                        using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                        {
                            bytes = data.ToArray();
                        }
                    }
                    _cache[key] = bytes;
                }

                byte[] pngBytes = bytes;
                return ImageSource.FromStream(() => new MemoryStream(pngBytes));
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                return null;
            }
        }

        private static SKColor ConvertColor(Color color)
        {
#if GNH_MAUI
            return color == null ? SKColors.Transparent : color.ToSKColor();
#else
            return color.ToSKColor();
#endif
        }

        /* Strokes a connected line through the given x, y pairs; the round caps of the segments make round joins */
        private static void DrawPolyline(SKCanvas canvas, SKPaint paint, params float[] points)
        {
            if (points == null || points.Length < 4)
                return;

            int i;
            for (i = 2; i + 1 < points.Length; i += 2)
                canvas.DrawLine(points[i - 2], points[i - 1], points[i], points[i + 1], paint);
        }

        /* An open tray with an arrow pointing down into it */
        private static void DrawImport(SKCanvas canvas, SKPaint stroke)
        {
            DrawPolyline(canvas, stroke, 4, 15, 4, 20, 20, 20, 20, 15);
            canvas.DrawLine(12, 4, 12, 14, stroke);
            DrawPolyline(canvas, stroke, 8, 10, 12, 14, 16, 10);
        }

        /* A floppy disk with a cut top-right corner, a shutter at the top and a label at the bottom */
        private static void DrawSave(SKCanvas canvas, SKPaint stroke)
        {
            DrawPolyline(canvas, stroke, 6, 4, 16, 4, 20, 8, 20, 18, 18, 20, 6, 20, 4, 18, 4, 6, 6, 4);
            DrawPolyline(canvas, stroke, 8, 4, 8, 9, 15, 9, 15, 4);
            DrawPolyline(canvas, stroke, 7, 20, 7, 13, 17, 13, 17, 20);
        }

        /* A pencil at 45 degrees with its tip on a baseline */
        private static void DrawRename(SKCanvas canvas, SKPaint stroke)
        {
            DrawPolyline(canvas, stroke, 5, 19, 6.5f, 14.5f, 15.5f, 5.5f, 18.5f, 8.5f, 9.5f, 17.5f, 5, 19);
            canvas.DrawLine(13.5f, 7.5f, 16.5f, 10.5f, stroke);
            canvas.DrawLine(4, 21, 20, 21, stroke);
        }

        /* The Apple share symbol: an open-topped box with an arrow pointing up out of it */
        private static void DrawShareApple(SKCanvas canvas, SKPaint stroke)
        {
            DrawPolyline(canvas, stroke, 9, 10, 5, 10, 5, 20, 19, 20, 19, 10, 15, 10);
            canvas.DrawLine(12, 3, 12, 14, stroke);
            DrawPolyline(canvas, stroke, 8.5f, 6.5f, 12, 3, 15.5f, 6.5f);
        }

        /* The common share symbol: three dots, the left one joined to the other two */
        private static void DrawShareNodes(SKCanvas canvas, SKPaint stroke, SKPaint fill)
        {
            canvas.DrawLine(6, 12, 18, 5, stroke);
            canvas.DrawLine(6, 12, 18, 19, stroke);
            canvas.DrawCircle(18, 5, 2.5f, fill);
            canvas.DrawCircle(6, 12, 2.5f, fill);
            canvas.DrawCircle(18, 19, 2.5f, fill);
        }

        /* A check mark in a circle */
        private static void DrawApply(SKCanvas canvas, SKPaint stroke)
        {
            canvas.DrawCircle(12, 12, 9, stroke);
            DrawPolyline(canvas, stroke, 7.5f, 12.5f, 10.5f, 15.5f, 16.5f, 9);
        }

        /* A trash can with a lid, a handle and two lines on its tapered body */
        private static void DrawDelete(SKCanvas canvas, SKPaint stroke)
        {
            canvas.DrawLine(4, 6, 20, 6, stroke);
            DrawPolyline(canvas, stroke, 9, 6, 9, 3, 15, 3, 15, 6);
            DrawPolyline(canvas, stroke, 6, 6, 7, 21, 17, 21, 18, 6);
            canvas.DrawLine(10, 10, 10, 17, stroke);
            canvas.DrawLine(14, 10, 14, 17, stroke);
        }

        /* Two rounded squares, the front one down and to the right; the back one stops short of the front one */
        private static void DrawDuplicate(SKCanvas canvas, SKPaint stroke)
        {
            canvas.DrawLine(7, 14, 6, 14, stroke);
            canvas.DrawArc(new SKRect(4, 10, 8, 14), 90, 90, false, stroke);
            canvas.DrawLine(4, 12, 4, 6, stroke);
            canvas.DrawArc(new SKRect(4, 4, 8, 8), 180, 90, false, stroke);
            canvas.DrawLine(6, 4, 12, 4, stroke);
            canvas.DrawArc(new SKRect(10, 4, 14, 8), 270, 90, false, stroke);
            canvas.DrawLine(14, 6, 14, 7, stroke);
            canvas.DrawRoundRect(new SKRect(10, 10, 20, 20), 2, 2, stroke);
        }

        /* A circle open at the top left, drawn anticlockwise from its left side, with an arrowhead at its top
           pointing left */
        private static void DrawRevert(SKCanvas canvas, SKPaint stroke)
        {
            canvas.DrawArc(new SKRect(5, 6, 19, 20), 180, -270, false, stroke);
            canvas.DrawLine(12, 6, 14.5f, 3.5f, stroke);
            canvas.DrawLine(12, 6, 14.5f, 8.5f, stroke);
        }
    }
}
