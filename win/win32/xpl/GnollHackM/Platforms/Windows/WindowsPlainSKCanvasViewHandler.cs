#if WINDOWS
#nullable enable

using SkiaSharp.Views.Maui.Handlers;
using SkiaSharp.Views.Windows;

namespace GnollHackM
{
    // WORKAROUND(WA-SKIASHARP-0013): SKXamlCanvas takes the display scale only in its Loaded event
    /* SkiaSharp's SKCanvasViewHandler for plain SKCanvasView, creating a GHSKXamlCanvas */
    public class WindowsPlainSKCanvasViewHandler : SKCanvasViewHandler
    {
        protected override SKXamlCanvas CreatePlatformView()
        {
            return new GHSKXamlCanvas();
        }
    }
}
#endif
