using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    /* The tip view: the tips about the game screen shown at a game's start or on request, painted over the page
       with the buttons they point at, those buttons' screen rectangles, and the touches that advance them. */
    public partial class GamePage
    {
        public void ShowGUITips(bool is_game_start)
        {
            _blockingTipView = is_game_start;
            ShownTip = is_game_start ? 0 : 1;
            DismissRadialMenu(GHRadialCloseReason.Superseded);
            BumpGamepadDialogSerial();
            TipView.IsVisible = true;
            TipView.InvalidateSurface();
        }

        private readonly GHSkiaFontPaint _tipTextPaint = new GHSkiaFontPaint();

        //private readonly object _tipLock = new object();
        private int _shownTip = -1;
        public int ShownTip { get { return Interlocked.CompareExchange(ref _shownTip, 0, 0); } set { Interlocked.Exchange(ref _shownTip, value); } } // { get { int val; lock (_tipLock) { val = _shownTip; } return val; } set { lock (_tipLock) { _shownTip = value; } } }
        private bool _blockingTipView = true;
        private SKRect _tipPaintLocalHealthRect;
        private SKRect _tipPaintLocalManaRect;

        private void TipView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;

            canvas.Clear(SKColors.Transparent);

            /* _tipTextPaint is disposed after the canvases shut down, and on Windows the handler stays connected */
            if (CanvasViewsShutDown)
                return;

            {
                GHSkiaFontPaint textPaint = _tipTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                float canvaswidth = e.Info.Width; // MainCanvasView.CanvasSize.Width;
                float canvasheight = e.Info.Height; // MainCanvasView.CanvasSize.Height;
                bool landscape = (canvaswidth > canvasheight);
                float maincanvaswidth = 0;
                float maincanvasheight = 0;
                lock (_savedCanvasLock)
                {
                    maincanvaswidth = _savedCanvasWidth;
                    maincanvasheight = _savedCanvasHeight;
                }

                bool lockTaken = false;
                try
                {
                    Monitor.TryEnter(_uiRectLock, ref lockTaken);
                    if (lockTaken)
                    {
                        _tipPaintLocalHealthRect = _uiHealthRect;
                        _tipPaintLocalManaRect = _uiManaRect;
                    }
                }
                finally
                {
                    if (lockTaken)
                        Monitor.Exit(_uiRectLock);
                }
                lockTaken = false;

                float xscale = maincanvaswidth <= 0 || canvaswidth <= 0 ? 1.0f : canvaswidth / maincanvaswidth;
                float yscale = maincanvasheight <= 0 || canvasheight <= 0 ? 1.0f : canvasheight / maincanvasheight;

                float tx = 0, ty = 0;
                SKRect bounds = new SKRect();
                textPaint.Color = SKColors.White;

                string str = "TestText";
                textPaint.Typeface = GHApp.LatoRegular;
                textPaint.TextSize = 36;
                textPaint.MeasureText(str, ref bounds);
                float fontsize = Math.Min(48, 36 * 0.18f / Math.Max(0.01f, (bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)))));

                str = "This is an explanation.";
                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = 36;
                textPaint.MeasureText(str, ref bounds);
                float centerfontsize = Math.Min(72, 36 * 0.62f / Math.Max(0.01f, (bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)))));

                float scale_canvas = 1.0f;
                float target_scale_canvas = 1.0f;
                float mult_canvas = 1.0f;
                float prev_bottom = 0;
                float sbheight = yscale * UIUtils.CalculateStatusBarSkiaHeight(MainCanvasView.ThreadSafeWidth, MainCanvasView.ThreadSafeHeight); // GetStatusBarSkiaHeightEx(MainCanvasView.Width, MainCanvasView.Height, DesktopButtons, UseSimpleCmdLayout);
                SKRect statusBarCenterRect = new SKRect(canvaswidth / 2 - sbheight / 2, 0, canvaswidth / 2 + sbheight / 2, sbheight);
                string decsep = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
                if (string.IsNullOrWhiteSpace(decsep))
                    decsep = ".";

                switch (ShownTip)
                {
                    case 0:
                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.ARChristyTypeface;
                        str = "Welcome to GnollHack";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = canvasheight / 2 - bounds.Height / 2;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Gold;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

                        prev_bottom = ty + textPaint.FontMetrics.Descent;

                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.UnderwoodTypeface;
                        str = "Let's review the user interface";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = prev_bottom - textPaint.FontMetrics.Ascent * 1.2f;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.White;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                    case 1:
                        PaintTipButton(canvas, textPaint, GameMenuButton, "This opens the main menu.", "Main Menu" + (GHApp.ShowKeyboardShortcuts ? " (" + GHConstants.GameMenuKeyboardShortcut.ToString() + ")" : ""), 1.5f, centerfontsize, fontsize, false, -0.15f, 0, canvaswidth, canvasheight);
                        break;
                    case 2:
                        PaintTipButton(canvas, textPaint, ESCButton, "This cancels any command.", "Escape Button" + (GHApp.ShowKeyboardShortcuts ? " (ESC)" : ""), 1.5f, centerfontsize, fontsize, false, -1.5f, 0, canvaswidth, canvasheight);
                        break;
                    case 3:
                        PaintTipButton(canvas, textPaint, ToggleAutoCenterModeButton, "This toggles auto-center on player.", "Map Auto-Center", 1.5f, centerfontsize, fontsize, false, -1.5f, 0, canvaswidth, canvasheight);
                        break;
                    case 4:
                        PaintTipButton(canvas, textPaint, ToggleZoomMiniButton, GHApp.ShowKeyboardShortcuts ? "Toggle via decimal and 0 on number pad." : "This zoom shows the entire level.", "Minimap" +(GHApp.ShowKeyboardShortcuts ? " (NumPad " + decsep + ")" : ""), 1.5f, centerfontsize, fontsize, false, landscape ? -0.15f : -0.5f, landscape ? 0 : 1.5f, canvaswidth, canvasheight);
                        break;
                    case 5:
                        PaintTipButton(canvas, textPaint, ToggleZoomAlternateButton, "This is the secondary zoom.", "Alternative Zoom", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, 0, canvaswidth, canvasheight);
                        break;
                    case 6:
                        PaintTipButton(canvas, textPaint, LookModeButton, "This allows you to inspect the map.", "Look Mode", 1.5f, centerfontsize, fontsize, false, -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 7:
                        PaintTipButton(canvas, textPaint, ToggleTravelModeButton, "Use this to set how you move around.", "Travel Mode", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 8:
                        PaintTipButton(canvas, textPaint, ToggleIgnoreModeButton, "This toggles stopping at items.", "Ignore Stopping", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 9:
                        PaintTipButton(canvas, textPaint, ToggleAutoDigButton, "This toggles auto-dig on and off.", "Auto-Dig", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 10:
                        PaintTipButtonByRect(canvas, textPaint, statusBarCenterRect, "You can " + AppUtils.GetClickTapWord(false, false) + " the status bar.", "Open status screen", 1.0f, centerfontsize, fontsize, false, -0.15f, 1.0f, canvaswidth, canvasheight, 1.0f, 1.0f);
                        break;
                    case 11:
                        PaintTipButton(canvas, textPaint, DesktopButtons ? lRowAbilitiesButton : lAbilitiesButton, DesktopButtons ? "Some commands are specially located." : "Some commands do not have buttons.", "Character status" + 
                            (GHApp.ShowKeyboardShortcuts ? " (" + GHUtils.ConstructShortcutText(DesktopButtons ? lRowAbilitiesButton : lAbilitiesButton) + ")" : ""), 
                            1.0f, centerfontsize, fontsize, true, 0.15f, DesktopButtons ? -1.0f : 1.0f, canvaswidth, canvasheight);
                        break;
                    case 12:
                        PaintTipButton(canvas, textPaint, DesktopButtons ? lRowWornItemsButton : lWornItemsButton, AppUtils.GetClickTapWord(true, false) + " here to access worn items.", "Worn Equipment" +
                            (GHApp.ShowKeyboardShortcuts ? " (" + GHUtils.ConstructShortcutText(DesktopButtons ? lRowWornItemsButton : lWornItemsButton) + ")" : ""),
                            1.0f, centerfontsize, fontsize, false, landscape ? -2.0f : -0.5f, DesktopButtons ? -2.0f : 2.0f, canvaswidth, canvasheight);
                        break;
                    case 13:
                        PaintTipButton(canvas, textPaint, ToggleMessageNumberButton, "", AppUtils.GetClickTapWord(true, false) + " here to see more messages", 1.0f, centerfontsize, fontsize, true, 0.5f, -1.0f, canvaswidth, canvasheight);
                        break;
                    case 14:
                        PaintTipButtonByRect(canvas, textPaint, _tipPaintLocalHealthRect, AppUtils.GetClickTapWord(true, true) + " shows your maximum health.", "Health Orb", 1.1f, centerfontsize, fontsize, true, 0.15f, 0.0f, canvaswidth, canvasheight, xscale, yscale);
                        break;
                    case 15:
                        PaintTipButtonByRect(canvas, textPaint, _tipPaintLocalManaRect, AppUtils.GetClickTapWord(true, true) + " reveals your maximum mana.", "Mana Orb", 1.1f, centerfontsize, fontsize, true, 0.15f, 0.0f, canvaswidth, canvasheight, xscale, yscale);
                        break;
                    case 16:
                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.ARChristyTypeface;
                        str = "You are all set";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = canvasheight / 2 - bounds.Height / 2;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Gold;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

                        prev_bottom = ty + textPaint.FontMetrics.Descent;

                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.UnderwoodTypeface;
                        str = AppUtils.GetClickTapWord(true, false) + " to start playing";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = prev_bottom - textPaint.FontMetrics.Ascent * 1.2f;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.White;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                    default:
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                }
            }
            canvas.Flush();
        }

        private SKRect _tipTouchLocalHealthRect;
        private SKRect _tipTouchLocalManaRect;

        private void TipView_Touch(object sender, SKTouchEventArgs e)
        {
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _tipTouchLocalHealthRect = _uiHealthRect;
                    _tipTouchLocalManaRect = _uiManaRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }
            lockTaken = false;

            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    e.Handled = true;
                    break;
                case SKTouchAction.Pressed:
                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    e.Handled = true;
                    break;
                case SKTouchAction.Released:
                    ShownTip++;
                    if (ShownTip == 5 && !ShowAltZoomButton)
                        ShownTip++;
                    if (ShownTip == 7 && !ShowTravelModeButton)
                        ShownTip++;
                    if (ShownTip == 8 && !ShowIgnoreStoppingButton)
                        ShownTip++;
                    if (ShownTip == 9 && !ShowAutoDigButton)
                        ShownTip++;
                    if (ShownTip == 14 && _tipTouchLocalHealthRect.Width == 0)
                        ShownTip++;
                    if (ShownTip == 15 && _tipTouchLocalManaRect.Width == 0)
                        ShownTip++;
                    TipView.InvalidateSurface();
                    if (ShownTip >= 17 - (_blockingTipView ? 0 : 1))
                    {
                        TipView.IsVisible = false;
                        ShownTip = -1;
                        GHApp.GUITipsShown = true;
                        try
                        {
                            Preferences.Set("GUITipsShown", true);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                        if (_blockingTipView)
                        {
                            GHGame curGame = GHApp.CurrentGHGame;
                            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowGUITips));
                        }
                    }
                    e.Handled = true;
                    break;
                case SKTouchAction.Cancelled:
                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    e.Handled = true;
                    break;
                case SKTouchAction.WheelChanged:
                    e.Handled = true;
                    break;
                default:
                    break;
            }
        }

#if GNH_MAUI
        public SKRect GetViewScreenRect(Microsoft.Maui.Controls.VisualElement view)
#else
        public SKRect GetViewScreenRect(Xamarin.Forms.VisualElement view)
#endif
        {
            //float canvaswidth = MainCanvasView.CanvasSize.Width;
            //float canvasheight = MainCanvasView.CanvasSize.Height;
            float scale = GHApp.DisplayDensity;

            double screenCoordinateX = view.X;
            double screenCoordinateY = view.Y;
            // Get the view's parent (if it has one...)
            if (view.Parent.GetType() != typeof(App))
            {
#if GNH_MAUI
                Microsoft.Maui.Controls.VisualElement parent = (Microsoft.Maui.Controls.VisualElement)view.Parent;
#else
                Xamarin.Forms.VisualElement parent = (Xamarin.Forms.VisualElement)view.Parent;
#endif
                // Loop through all parents
                while (parent != null)
                {
                    screenCoordinateX += parent.X;
                    screenCoordinateY += parent.Y;

                    // If the parent of this parent isn't the app itself, get the parent's parent.
#if GNH_MAUI
                    if (parent.Parent == null || parent.Parent.GetType() == typeof(Microsoft.Maui.Controls.Window))
                        parent = null;
                    else
                        parent = (Microsoft.Maui.Controls.VisualElement)parent.Parent;
#else
                    if (parent.Parent.GetType() == typeof(App))
                        parent = null;
                    else
                        parent = (Xamarin.Forms.VisualElement)parent.Parent;
#endif
                }
            }
            float relX = (float)(screenCoordinateX * scale); // / MainCanvasView.Width) * canvaswidth;
            float relY = (float)(screenCoordinateY * scale); // / MainCanvasView.Height) * canvasheight;
            float relWidth = (float)(StandardMeasurementButton.ThreadSafeWidth * scale); // / MainCanvasView.Width) * canvaswidth;
            float relHeight = (float)(StandardMeasurementButton.ThreadSafeHeight * scale); // / MainCanvasView.Height) * canvasheight;

            SKRect res = new SKRect(relX, relY, relX + relWidth, relY + relHeight);
            return res;
        }

        public SKRect GetThreadSafeViewScreenRect(IThreadSafeView view)
        {
            //float canvaswidth = MainCanvasView.CanvasSize.Width;
            //float canvasheight = MainCanvasView.CanvasSize.Height;
            float scale = GHApp.DisplayDensity;

            double screenCoordinateX = view.ThreadSafeX;
            double screenCoordinateY = view.ThreadSafeY;
            // Get the view's parent (if it has one...)
            var viewThreadSafeParent = view.ThreadSafeParent;
            if (viewThreadSafeParent != null && viewThreadSafeParent.TryGetTarget(out IThreadSafeView parent))
            {
                if (!(parent is App))
                {
                    // Loop through all parents
                    while (parent != null)
                    {
                        screenCoordinateX += parent.ThreadSafeX;
                        screenCoordinateY += parent.ThreadSafeY;

                        // If the parent of this parent isn't the app itself, get the parent's parent.
                        var parentThreadSafeParent = parent.ThreadSafeParent;
                        if (parentThreadSafeParent == null || !parentThreadSafeParent.TryGetTarget(out parent))
                            parent = null;
                        else if (parent is App)
                            parent = null;
#if GNH_MAUI
                        else if (parent is Microsoft.Maui.Controls.Window)
                            parent = null;
#endif
                    }
                }
            }

            float relX = (float)(screenCoordinateX * scale); // / MainCanvasView.Width) * canvaswidth;
            float relY = (float)(screenCoordinateY * scale); // / MainCanvasView.Height) * canvasheight;
            float relWidth = (float)(StandardMeasurementButton.ThreadSafeWidth * scale); // / MainCanvasView.Width) * canvaswidth;
            float relHeight = (float)(StandardMeasurementButton.ThreadSafeHeight * scale); // / MainCanvasView.Height) * canvasheight;

            SKRect res = new SKRect(relX, relY, relX + relWidth, relY + relHeight);
            return res;
        }

        public void PaintTipButton(SKCanvas canvas, GHSkiaFontPaint textPaint, IThreadSafeView view,
//#if GNH_MAUI
//            Microsoft.Maui.Controls.VisualElement view,
//#else
//            Xamarin.Forms.VisualElement view, 
//#endif
            string centertext, string boxtext, float radius_mult, float centertextfontsize, float boxfontsize, bool linefromright, float lineoffsetx, float lineoffsety, float canvaswidth, float canvasheight)
        {
            SKRect viewrect = GetThreadSafeViewScreenRect(view);
            SKRect tiprect = GetThreadSafeViewScreenRect(TipView);
            SKRect adjustedrect = new SKRect(viewrect.Left - tiprect.Left, viewrect.Top - tiprect.Top, viewrect.Right - tiprect.Left, viewrect.Bottom - tiprect.Top);
            PaintTipButtonByRect(canvas, textPaint, adjustedrect, centertext, boxtext, radius_mult, centertextfontsize, boxfontsize, linefromright, lineoffsetx, lineoffsety, canvaswidth, canvasheight, 1.0f, 1.0f);
        }

        public void PaintTipButtonByRect(SKCanvas canvas, GHSkiaFontPaint textPaint, SKRect viewrect, string centertext, string boxtext, float radius_mult, float centertextfontsize, float boxfontsize, bool linefromright, float lineoffsetx, float lineoffsety, float canvaswidth, float canvasheight, float xscale, float yscale)
        {
            float tx = 0, ty = 0;
            SKRect bounds = new SKRect();
            float padding = 0.0f;
            float relX = 0;
            float relY = 0;
            float relWidth = 0;
            float relHeight = 0;
            SKRect rect = new SKRect();
            string str;
            float usedoffsetx = 0;
            float usedoffsety = 0;
            float usedboxwidth = 0;
            float usedboxheight = 0;
            float usedboxpadding = 0;
            float usedlinestartoffset = 0;

            textPaint.TextSize = centertextfontsize;
            textPaint.Typeface = GHApp.UnderwoodTypeface;
            str = centertext;
            textPaint.MeasureText(str, ref bounds);
            tx = canvaswidth / 2 - bounds.Width / 2;
            ty = canvasheight / 2 - bounds.Height / 2;
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = SKColors.Black;
            textPaint.MaskFilter = _blur;
            textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = SKColors.White;
            textPaint.MaskFilter = null;
            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

            relX = viewrect.Left * xscale;
            relY = viewrect.Top * yscale;
            relWidth = viewrect.Width * xscale;
            relHeight = viewrect.Height * yscale;

            textPaint.Typeface = GHApp.LatoRegular;
            textPaint.TextSize = boxfontsize;
            str = boxtext;
            textPaint.MeasureText(str, ref bounds);

            usedoffsetx = relWidth * lineoffsetx;
            usedoffsety = relHeight * lineoffsety;
            usedboxpadding = bounds.Height * 0.75f;
            usedboxwidth = bounds.Width + usedboxpadding * 2;
            usedboxheight = bounds.Height + usedboxpadding * 2;
            usedlinestartoffset = linefromright  ? relWidth / 2 * radius_mult  : - relWidth / 2 * radius_mult;

            tx = relX + relWidth / 2;
            ty = relY + relHeight / 2;
            textPaint.Color = SKColors.Red;
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = relWidth / 15;
            canvas.DrawCircle(tx, ty, relWidth / 2 * radius_mult, textPaint.Paint);
            textPaint.StrokeWidth = relWidth / 15;
            canvas.DrawLine(tx + usedlinestartoffset + usedoffsetx, ty + usedoffsety, tx + usedlinestartoffset, ty, textPaint.Paint);
            textPaint.Color = SKColors.DarkRed;
            textPaint.Style = SKPaintStyle.Fill;
            rect = new SKRect(tx + usedoffsetx + usedlinestartoffset - (linefromright ? 0 : usedboxwidth),
                ty + usedoffsety - usedboxheight / 2,
                tx + usedoffsetx + usedlinestartoffset + (linefromright ? usedboxwidth : 0),
                ty + usedoffsety + usedboxheight / 2);
            canvas.DrawRect(rect, textPaint.Paint);
            textPaint.Color = SKColors.Red;
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = relWidth / 25;
            canvas.DrawRect(rect, textPaint.Paint);

            padding = (rect.Width - bounds.Width) / 2;
            textPaint.Color = SKColors.White;
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.DrawTextOnCanvas(canvas, str, rect.Left + padding, ty + usedoffsety + (textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent) / 2 - textPaint.FontMetrics.Ascent);
        }
    }
}
