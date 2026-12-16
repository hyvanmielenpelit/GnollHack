#if WINDOWS
#nullable enable

using System;
using System.Reflection;
using GnollHackX;
using Microsoft.UI.Xaml;
using SkiaSharp.Views.Windows;

namespace GnollHackM
{
    // WORKAROUND(WA-SKIASHARP-0013): SKXamlCanvas takes the display scale only in its Loaded event
    /* SKXamlCanvas that takes the window's scale from XamlRoot whenever it gets a size, before its queued paint runs, and
       paints nothing while its scale still differs from the window's */
    public class GHSKXamlCanvas : SKXamlCanvas
    {
        private static readonly MethodInfo? DpiSetter =
            typeof(SKXamlCanvas).GetProperty("Dpi", BindingFlags.Instance | BindingFlags.Public)?.GetSetMethod(true);
        private static readonly MethodInfo? UpdateBrushScaleMethod =
            typeof(SKXamlCanvas).GetMethod("UpdateBrushScale", BindingFlags.Instance | BindingFlags.NonPublic, null,
                Type.EmptyTypes, null);
        private static bool _unavailabilityLogged = false;

        public static bool CanSyncScale
        {
            get { return DpiSetter != null && UpdateBrushScaleMethod != null; }
        }

        private bool _paintSkipped;

        public GHSKXamlCanvas()
        {
            if (!CanSyncScale && !_unavailabilityLogged)
            {
                _unavailabilityLogged = true;
                GHApp.MaybeWriteGHLog("GHSKXamlCanvas: SKXamlCanvas.Dpi setter or UpdateBrushScale not found; canvases skip paints until Loaded");
            }
            SizeChanged += GHSKXamlCanvas_SizeChanged;
            Loaded += GHSKXamlCanvas_Loaded;
        }

        private void GHSKXamlCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SyncScale();
        }

        /* True when Dpi equals the window's scale on return */
        private bool SyncScale()
        {
            XamlRoot? root = XamlRoot;
            if (root == null)
                return false;
            double scale = root.RasterizationScale;
            if (!(scale > 0) || scale == Dpi)
                return scale == Dpi;
            if (!CanSyncScale)
                return false;
            try
            {
                DpiSetter!.Invoke(this, new object[] { scale });
                UpdateBrushScaleMethod!.Invoke(this, null);
            }
            catch (Exception)
            {
                return false;
            }
            return scale == Dpi;
        }

        protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
        {
            XamlRoot? root = XamlRoot;
            if (root == null || Dpi != root.RasterizationScale)
            {
                e.Surface.Canvas.Clear();
                if (root != null && SyncScale())
                    Invalidate();
                else
                    _paintSkipped = true;
                return;
            }
            base.OnPaintSurface(e);
        }

        private void GHSKXamlCanvas_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_paintSkipped)
                return;
            _paintSkipped = false;
            Invalidate();
        }
    }
}
#endif
