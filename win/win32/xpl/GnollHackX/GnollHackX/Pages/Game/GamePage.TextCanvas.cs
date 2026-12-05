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
    /* The text canvas: showing a text window, painting, scrolling, touch and mouse input and hiding it. */
    public partial class GamePage
    {
        public void UpdateTextCanvas(int refreshRateStyle)
        {
            if (TextGrid.ThreadSafeIsVisible && !IsResizing)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedTextCanvasLock)
                {
                    canvasheight = _savedTextCanvasHeight;
                }
                if (canvasheight == 0f)
                    canvasheight = 1f;

                float timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                //float timePassed = 0;
                //if (!_mapUpdateStopWatch.IsRunning)
                //{
                //    timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency();
                //    _mapUpdateStopWatch.Restart();
                //}
                //else
                //{
                //    _mapUpdateStopWatch.Stop();
                //    timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                //    _mapUpdateStopWatch.Restart();
                //}
                lock (_textScrollLock)
                {
                    if (_textScrollSpeedOn)
                    {
                        float speed = _textScrollSpeed; /* pixels per second */
                        float bottomScrollLimit = bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
                        int sgn = Math.Sign(_textScrollSpeed);
                        float delta = speed * timePassed; /* pixels */
                        _textScrollOffset += delta;
                        if (_textScrollOffset < 0 && _textScrollOffset - delta > 0)
                        {
                            _textScrollOffset = 0;
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                        }
                        else if (_textScrollOffset > bottomScrollLimit && _textScrollOffset - delta < bottomScrollLimit)
                        {
                            _textScrollOffset = bottomScrollLimit;
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                        }
                        else if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                        {
                            float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                            float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                            float deceleration_per_second = deceleration1 + deceleration2;
                            float distance_from_edge = _textScrollOffset > 0 ? _textScrollOffset : _textScrollOffset - bottomScrollLimit;
                            float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                            float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                            float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                            float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                            float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                            float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                            float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                            float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                            float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                                * (
                                Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                                + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                                + target_speed_at_edge
                                )
                                * canvasheight;
                            if (_textScrollOffset > 0 ? _textScrollSpeed <= 0 : _textScrollSpeed >= 0)
                            {
                                float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                _textScrollSpeed += (-1.0f * deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                                if (target_factor < 1.0f)
                                {
                                    _textScrollSpeed = _textScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                }
                            }
                            else
                                _textScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                        }
                        else
                        {
                            //if (_textScrollSpeedReleaseStamp != null)
                            {
                                long millisecs_elapsed = (DateTime.Now.Ticks - _textScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                {
                                    float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                    float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                    float deceleration_per_second = deceleration1 + deceleration2;
                                    _textScrollSpeed += -1.0f * (float)sgn * ((deceleration_per_second * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle)) / 1000);
                                    if (sgn == 0 || (sgn > 0 && _textScrollSpeed < 0) || (sgn < 0 && _textScrollSpeed > 0))
                                        _textScrollSpeed = 0;
                                }
                            }
                        }
                        InterlockedTextScrollOffset = _textScrollOffset;
                    }
                }

                /* Callers run on the UI thread: the platform render loop and the animation counter */
                TextCanvas.InvalidateSurface();
            }
        }

        private void StartTextCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => TextCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(TextCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime, 
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* TextGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopTextCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (TextCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                TextCanvas.AbortAnimation("GeneralAnimationCounter");
            //if (_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }

        private async Task ShowWindowCanvas(GHPublishedWindow window)
        {
            BumpGamepadDialogSerial();
            List<GHPublishedWindowRow> strs = window.PutStrs;
            /* Cancel delayed text hide */
#if GNH_MAUI
            StopTextHideTimers();
#endif
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideCancelled = true;
            }

            /* Cancel delayed touch hide */
            bool dohidemenu = false;
            //lock(_menuHideCancelledLock)
            {
                if (MenuHideOn)
                {
#if GNH_MAUI
                    StopMenuHideTimers();
#endif
                    MenuHideCancelled = true;
                    dohidemenu = true;
                }
            }

            /* On iOS, hide TextStack to start fade in */
            if (GHApp.IsiOS)
            {
                TextStack.IsVisible = false;
            }

            RefreshScreen = false;

            lock (_textScrollLock)
            {
                _textScrollOffset = 0;
                _textScrollSpeed = 0;
                _textScrollSpeedOn = false;
                _textScrollSpeedRecords.Clear();
                InterlockedTextScrollOffset = _textScrollOffset;
            }

            TextCanvas.RevertBlackAndWhite = !GHApp.DarkMode;

            TextWindowGlyphImage.Source = null;

            _textGlyphImageSource.ReferenceGamePage = this;
            _textGlyphImageSource.AutoSize = true;
            _textGlyphImageSource.ObjData = window.ObjData;
            _textGlyphImageSource.Glyph = window.Glyph;
            _textGlyphImageSource.UseUpperSide = window.UseUpperSide;

            float customScale = GHApp.CustomScreenScale;
            TextWindowGlyphImage.WidthRequest = 75 * customScale;
            TextWindowGlyphImage.HeightRequest = 75 * customScale;
            TextWindowGlyphImage.ActiveGlyphImageSource = TextGlyphImage;
            TextWindowGlyphImage.IsVisible = IsTextGlyphVisible;

            //lock (TextCanvas.TextItemLock)
            {
                List<GHPublishedWindowRow> items = null;
                if (window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_PAGER_GENERAL || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_PAGER_SPEAKER 
                    || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_HAS_INDENTED_TEXT || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_DISPLAY_FILE_WITH_INDENTED_TEXT)
                {
                    items = new List<GHPublishedWindowRow>();
                    UIUtils.ProcessAdjustedItems(items, strs);
                }
                else
                    items = strs;

                TextTouchDictionary.Clear();
                TextCanvas.PublishedWindow = window;

                TextCanvas.PutStrItems = items;
            }

            if (PlayingReplay)
            {
                TextStack.IsEnabled = false;
                TextCanvas.IsEnabled = false;
                TextCanvas.EnableTouchEvents = false;
            }

            if (GHApp.IsiOS)
            {
                /* On iOS, fade in the text window. NOTE: this was originally a work-around for bad layout performance on iOS */
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(1.0 / 20);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { DoiOSShowTextStack(dohidemenu); };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / 20), () =>
                {
                    DoiOSShowTextStack(dohidemenu);
                    return false;
                });
#endif
            }
            else
            {
                //MainGrid.IsVisible = false;
                /* Before the fade, so that a hide during the fade is not overridden */
                IsMainCanvasOn = false;
                if (MenuFadeEffects && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                {
                    TextGrid.Opacity = 0;
                    TextGrid.IsVisible = true;
#if GNH_MAUI
                    await TextGrid.FadeToAsync(1.0);
#else
                    await TextGrid.FadeTo(1.0);
#endif
                }
                else
                    TextGrid.IsVisible = true;
                if (dohidemenu)
                {
                    MenuGrid.IsVisible = false;
                }
            }

            StopMainCanvasAnimation();
            StartTextCanvasAnimation();
        }

        private void DoiOSShowTextStack(bool dohidemenu)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        TextStack.CancelAnimations();
                        TextStack.Opacity = 0.0;
                        TextStack.IsVisible = true;

                        TextGrid.IsVisible = true;
                        IsMainCanvasOn = false;
                        if (dohidemenu)
                        {
                            MenuGrid.IsVisible = false;
                        }
#if !GNH_MAUI
                        TextStack.ForceLayout();
#endif
#if GNH_MAUI
                        await TextStack.FadeToAsync(1.0, 256);
#else
                        await TextStack.FadeTo(1.0, 256);
#endif
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private readonly GHSkiaFontPaint _textCanvasTextPaint = new GHSkiaFontPaint();

        private int SpanIndexOf(ReadOnlySpan<char> textSpan, char c, int startIndex)
        {
            for (int i = startIndex, len = textSpan.Length; i < len; i++)
                if (textSpan[i] == c)
                    return i;

            return -1;
        }

        private void DrawSplittableText(SKCanvas canvas, ReadOnlySpan<char> textSpan, byte[] attrs, byte[] colors, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding)
        {
            int idx, startIdx = 0, len = textSpan.Length;
            do
            {
                idx = SpanIndexOf(textSpan, ' ', startIdx);
                DrawTextSpan(canvas, idx < 0 ? textSpan.Slice(startIdx) : textSpan.Slice(startIdx, idx + 1 - startIdx), 
                    attrs != null ? (idx < 0 ? attrs.AsSpan(startIdx) : attrs.AsSpan(startIdx, idx + 1 - startIdx)) : ReadOnlySpan<byte>.Empty, 
                    colors != null ? (idx < 0 ? colors.AsSpan(startIdx) : colors.AsSpan(startIdx, idx + 1 - startIdx)) : ReadOnlySpan<byte>.Empty, 
                    rowwidths, ref x, ref y, ref isfirstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, usespecialsymbols, 
                    usetextoutline, revertblackandwhite, centertext, totalrowwidth, curmenuoffset, glyphystart, glyphyend, glyphpadding, false, 0.0f);
                startIdx = idx < 0 || idx == len - 1 ? -1 : idx + 1;
            } 
            while (startIdx >= 0);
        }

        private bool IsTextWindowAtBottomScrollLimit()
        {
            //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
            lock (_textScrollLock)
            {
                return Math.Abs(_textScrollOffset - bottomScrollLimit) < canvasheight * 0.005f; //_textScrollOffset == bottomScrollLimit
            }
        }

#if GNH_MAUI
        private readonly List<IDispatcherTimer> _textHideTimers = new List<IDispatcherTimer>();
        private void StopTextHideTimers()
        {
            List<IDispatcherTimer> tempList = new List<IDispatcherTimer>(_textHideTimers);
            foreach (IDispatcherTimer t in tempList)
            {
                t.Stop();
            }
            _textHideTimers.Clear();
        }
#endif

        //private readonly object _delayedTextHideLock = new object();
        private int _delayedTextHideOn = 0;
        private int _delayedTextHideCancelled = 0;
        private bool DelayedTextHideOn { get { return Interlocked.CompareExchange(ref _delayedTextHideOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedTextHideOn, value ? 1 : 0); } }
        private bool DelayedTextHideCancelled { get { return Interlocked.CompareExchange(ref _delayedTextHideCancelled, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedTextHideCancelled, value ? 1 : 0); } }
        private async Task DelayedTextHide()
        {
#if GNH_MAUI
            StopTextHideTimers();
#endif
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideOn = true;
                DelayedTextHideCancelled = false;
            }
            if (GHApp.IsiOS)
            {
                TextStack.CancelAnimations();
#if GNH_MAUI
                await TextStack.FadeToAsync(0.0, 64);
#else
                await TextStack.FadeTo(0.0, 64);
#endif
            }
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoTimedTextHide(); };
            _textHideTimers.Add(timer);
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoTimedTextHide();
                return false;
            });
#endif
        }

        private void DoTimedTextHide()
        {
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideOn = false;
                if (Interlocked.CompareExchange(ref _delayedTextHideCancelled, 0, 1) == 1)
                {
                    //_delayedTextHideCancelled = false;
                    return;
                }
            }

            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            CompleteTextHide(true);
        }

        /* Hides the text window and returns to the map; UI thread */
        private void CompleteTextHide(bool collectGarbage)
        {
            TextGrid.IsVisible = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            TextWindowGlyphImage.StopAnimation();
            lock (_textScrollLock)
            {
                _textScrollOffset = 0;
                _textScrollSpeed = 0;
                _textScrollSpeedOn = false;
                InterlockedTextScrollOffset = _textScrollOffset;
            }
            StopTextCanvasAnimation();
            if (collectGarbage)
                AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.TextClose);
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }


        private GlyphImageSource _textGlyphImageSource = new GlyphImageSource();

        public GlyphImageSource TextGlyphImage
        {
            get
            {
                return _textGlyphImageSource;
            }
        }

        public bool IsTextGlyphVisible
        {
            get
            {
                return (Math.Abs(_textGlyphImageSource.Glyph) > 0 && _textGlyphImageSource.Glyph != GHApp.NoGlyph);
            }
        }

        //private readonly object _totalTextHeightLock = new object();
        private float _totalTextHeight = 0;
        private float TotalTextHeight 
        { 
            get 
            {
                //lock (_totalTextHeightLock)
                //{
                //    return _totalTextHeight;
                //}
                return Interlocked.CompareExchange(ref _totalTextHeight, 0.0f, 0.0f);
            } 
            set 
            {
                //lock (_totalTextHeightLock)
                //{ 
                //    _totalTextHeight = value; 
                //} 
                Interlocked.Exchange(ref _totalTextHeight, value);
            } 
        }

        private float _interlockedTextScrollOffset = 0;
        private float InterlockedTextScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedTextScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedTextScrollOffset, value); } }
        private readonly object _textScrollLock = new object();
        private float _textScrollOffset = 0;
        private float _textScrollSpeed = 0; /* pixels per second */
        private bool _textScrollSpeedRecordOn = false;
        private DateTime _textScrollSpeedStamp;
        List<TouchSpeedRecord> _textScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _textScrollSpeedOn = false;
        private DateTime _textScrollSpeedReleaseStamp;

        private ConcurrentDictionary<long, TouchEntry> TextTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedTextSender = null;
        private SKTouchEventArgs _savedTextEventArgs = null;
        private DateTime _savedTextTimeStamp;
        private bool _textTouchMoved = false;
        private bool _textCanvasThreadChecked = false;

        private readonly object _savedTextCanvasLock = new object();
        private float _savedTextCanvasWidth = 0;
        private float _savedTextCanvasHeight = 0;
        private void TextCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isTextCanvasDrawing))
                return;
            try
            {
                PaintTextCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isTextCanvasDrawing, 0);
            }
        }

        private void PaintTextCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isTextOnMainThread = MainThread.IsMainThread;
            if (!_textCanvasThreadChecked && !isTextOnMainThread)
            {
                _textCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("TextCanvas_PaintSurface not on main thread!");
            }

            if (!TextGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // TextCanvas.CanvasSize.Width;
            float canvasheight = e.Info.Height; // TextCanvas.CanvasSize.Height;
            float x = 0, y = 0;
            ReadOnlySpan<char> str;
            float canvasUIwidth = (float)TextCanvas.ThreadSafeWidth;
            float scale = canvaswidth / Math.Max(1.0f, canvasUIwidth);
            float customScale = GHApp.CustomScreenScale;
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedTextCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedTextCanvasWidth = canvaswidth;
                    _savedTextCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedTextCanvasLock);
            }
            lockTaken = false;

            canvas.Clear();
            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            //lock (TextCanvas.MenuItemLock)
            {
                var textItems = TextCanvas.PutStrItems;
                if (textItems == null || textItems.Count == 0)
                    return;
            }

            {
                GHSkiaFontPaint textPaint = _textCanvasTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                if (TextCanvas.PublishedWindow != null && TextCanvas.PublishedWindow.Ascension)
                {
                    long counter;
                    //lock (AnimationTimerLock)
                    {
                        counter = curGame.GeneralAnimationCounter; // Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                    }
                    UIUtils.DrawRandomSparkles(canvas, textPaint.Paint, canvaswidth, canvasheight, scale, counter);
                }

                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = 30 * scale;
                textPaint.Style = SKPaintStyle.Fill;
                float minrowheight = textPaint.FontSpacing;
                float leftinnerpadding = 5;
                float curmenuoffset = InterlockedTextScrollOffset;
                //lock (_textScrollLock)
                //{
                //    curmenuoffset = _textScrollOffset;
                //}
                y += curmenuoffset;
                double canvasmaxwidth = TextCanvas.PublishedWindow != null ? TextCanvas.PublishedWindow.TextWindowMaximumWidth : GHConstants.DefaultTextWindowMaxWidth;
                double menuwidth = Math.Max(1.0, Math.Min(canvasUIwidth, canvasmaxwidth) * customScale);
                float menuwidthoncanvas = (float)(menuwidth * scale);
                float leftmenupadding = Math.Max(0, (canvaswidth - menuwidthoncanvas) / 2);
                float rightmenupadding = leftmenupadding;
                float paddingAdjustment = 0;
                float topPadding = 0;
                bool wrapglyph = TextCanvas.PublishedWindow != null ? TextCanvas.PublishedWindow.WrapGlyph : false;
                bool glyphVisible = TextWindowGlyphImage.ThreadSafeIsVisible;
                double glyphX = TextWindowGlyphImage.ThreadSafeX;
                double glyphY = TextWindowGlyphImage.ThreadSafeY;
                //double glyphWidth = TextWindowGlyphImage.ThreadSafeWidth;
                double glyphHeight = TextWindowGlyphImage.ThreadSafeHeight;
                float glyphpadding = 0;
                float glyphystart = scale * (float)Math.Max(0.0, glyphY - TextCanvas.ThreadSafeY);
                float glyphyend = scale * (float)Math.Max(0.0, glyphY + glyphHeight - TextCanvas.ThreadSafeY);
                float glyphvisiblepadding = scale * (float)Math.Max(0.0, TextCanvas.ThreadSafeX + TextCanvas.ThreadSafeWidth - glyphX);

                //lock (TextCanvas.TextItemLock)
                {
                    int j = 0;
                    y += topPadding;
                    var textItems = TextCanvas.PutStrItems;
                    foreach (GHPublishedWindowRow putstritem in textItems)
                    {
                        int pos = 0;
                        x = leftmenupadding + leftinnerpadding;
                        x += (float)putstritem.LeftPaddingWidth * scale * customScale;
                        textPaint.Typeface = GHApp.GetTypefaceByName(putstritem.TextWindowFontFamily);
                        textPaint.TextSize = (float)putstritem.TextWindowFontSize * scale * customScale;
                        /* Heading margin, except on the first row */
                        if(putstritem.InstructionList.Count > 0 && j > 0)
                        {
                            if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.HalfSize) != 0)
                            {
                                textPaint.TextSize /= 2;
                            }
                            if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Heading) != 0)
                            {
                                if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Sub) != 0)
                                    y += textPaint.FontSpacing / 3.0f;
                                else
                                    y += textPaint.FontSpacing / 2.0f;
                            }
                            else if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Title) != 0)
                            {
                                if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Sub) != 0)
                                    y += 0.0f;
                                else
                                    y += textPaint.FontSpacing / 2.0f;
                            }
                        }
                        float fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                        y += fontspacingpadding;
                        y -= textPaint.FontMetrics.Ascent;
                        bool firstprintonrow = true;
                        float start_x = x;
                        float indent_start_x = start_x;
                        //string indentstr = putstritem.GetIndentationString();
                        //if(indentstr != "")
                        //{
                        //    indent_start_x += textPaint.MeasureText(indentstr);
                        //}
                        ReadOnlySpan<char> indentSpan;
                        putstritem.GetIndentationSpan(out indentSpan);
                        if (!indentSpan.IsEmpty)
                            indent_start_x += textPaint.MeasureText(indentSpan);

                        if (glyphVisible && (wrapglyph || (putstritem.InstructionList.Count > 0 && (putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Title) != 0)))
                            glyphpadding = glyphvisiblepadding;
                        else
                            glyphpadding = 0;

                        foreach (GHPutStrInstructions instr in putstritem.InstructionList)
                        {
                            if (putstritem.Text == null)
                                str = ReadOnlySpan<char>.Empty;
                            else if (pos + instr.PrintLength <= putstritem.Text.Length)
                                str = putstritem.Text.AsSpan(pos, instr.PrintLength);
                            else if (putstritem.Text.Length - pos > 0)
                                str = putstritem.Text.AsSpan(pos, putstritem.Text.Length - pos);
                            else
                                str = ReadOnlySpan<char>.Empty;

                            pos += str.Length;

                            textPaint.Color = UIUtils.NHColor2SKColorCore(
                                instr.Color < (int)NhColor.CLR_MAX ? instr.Color : TextCanvas.RevertBlackAndWhite ? (int)NhColor.CLR_BLACK : (int)NhColor.CLR_WHITE, 
                                instr.Attributes,
                                TextCanvas.RevertBlackAndWhite, false);

                            //string[] split = str.Split(' ');
                            DrawSplittableText(canvas, str, null, null, null, ref x, ref y, ref firstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, TextCanvas.PublishedWindow.UseSpecialSymbols, TextCanvas.UseTextOutline, TextCanvas.RevertBlackAndWhite, false, 0, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                        }
                        j++;
                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                    }
                    TotalTextHeight = y - curmenuoffset;
                }
            }
            canvas.Flush();
        }

        private void TextCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;
            //lock (TextCanvas.TextItemLock)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedTextSender = null;
                        _savedTextEventArgs = null;
                        _savedTextTimeStamp = DateTime.Now;

                        if (TextTouchDictionary.ContainsKey(e.Id))
                            TextTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            TextTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        lock (_textScrollLock)
                        {
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                            _textScrollSpeedRecordOn = false;
                            _textScrollSpeedRecords.Clear();
                        }

                        if (TextTouchDictionary.Count > 1)
                            _textTouchMoved = true;
                        else
                        {
                            _savedTextSender = sender;
                            _savedTextEventArgs = e;
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = TextTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                SKPoint anchor = entry.Location;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                    break;
                                float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                                if (TextTouchDictionary.Count == 1)
                                {
                                    if ((dist > 25 ||
                                        (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond > GHConstants.MoveOrPressTimeThreshold
                                           ))
                                    {
                                        /* Just one finger => Move the map */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            //lock (_textScrollLock)
                                            //{
                                            //    _textScrollOffset += diffY;
                                            //    if (_textScrollOffset > 0)
                                            //        _textScrollOffset = 0;
                                            //    else if (_textScrollOffset < bottomScrollLimit)
                                            //        _textScrollOffset = bottomScrollLimit;
                                            //}

                                            DateTime now = DateTime.Now;
                                            /* Do not scroll within button press time threshold, unless large move */
                                            long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                            if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                            {
                                                lock (_textScrollLock)
                                                {
                                                    float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                                    float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                                    float adj_factor = 1.0f;
                                                    if (_textScrollOffset > 0)
                                                        adj_factor = _textScrollOffset >= stretchLimit ? 0 : (1 - ((_textScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                                    else if (_textScrollOffset < bottomScrollLimit)
                                                        adj_factor = _textScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_textScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));

                                                    float adj_diffY = diffY * adj_factor;
                                                    _textScrollOffset += adj_diffY;

                                                    if (_textScrollOffset > stretchLimit)
                                                        _textScrollOffset = stretchLimit;
                                                    else if (_textScrollOffset < bottomScrollLimit - stretchLimit)
                                                        _textScrollOffset = bottomScrollLimit - stretchLimit;
                                                    else
                                                    {
                                                        /* Calculate duration since last touch move */
                                                        float duration = 0;
                                                        if (!_textScrollSpeedRecordOn)
                                                        {
                                                            duration = (float)millisecs_elapsed / 1000f;
                                                            _textScrollSpeedRecordOn = true;
                                                        }
                                                        else
                                                        {
                                                            duration = ((float)(now.Ticks - _textScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                        }
                                                        _textScrollSpeedStamp = now;

                                                        /* Discard speed records to the opposite direction */
                                                        if (_textScrollSpeedRecords.Count > 0)
                                                        {
                                                            int prevsgn = Math.Sign(_textScrollSpeedRecords[0].Distance);
                                                            if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                                _textScrollSpeedRecords.Clear();
                                                        }

                                                        /* Add a new speed record */
                                                        _textScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                        /* Discard too old records */
                                                        while (_textScrollSpeedRecords.Count > 0)
                                                        {
                                                            long lastrecord_ms = (now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                                _textScrollSpeedRecords.RemoveAt(_textScrollSpeedRecords.Count - 1);
                                                            else
                                                                break;
                                                        }

                                                        /* Sum up the distances and durations of current records to get an average */
                                                        float totaldistance = 0;
                                                        float totalsecs = 0;
                                                        foreach (TouchSpeedRecord r in _textScrollSpeedRecords)
                                                        {
                                                            totaldistance += r.Distance;
                                                            totalsecs += r.Duration;
                                                        }
                                                        _textScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                        _textScrollSpeedOn = false;
                                                    }
                                                    InterlockedTextScrollOffset = _textScrollOffset;
                                                }
                                                TextTouchDictionary[e.Id].Location = e.Location;
                                                _textTouchMoved = true;
                                                _savedTextTimeStamp = DateTime.Now;
                                            }
                                        }
                                    }
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedTextSender = null;
                            _savedTextEventArgs = null;
                            _savedTextTimeStamp = DateTime.Now;

                            TouchEntry entry;
                            bool res = TextTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;

                                if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_textTouchMoved)
                                {
                                    /* Normal click -- Hide the canvas */
                                    TextCanvasPressed();
                                }
                                if (TextTouchDictionary.ContainsKey(e.Id))
                                {
                                    TouchEntry removedEntry;
                                    TextTouchDictionary.TryRemove(e.Id, out removedEntry);
                                }
                                else
                                    TextTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                                //if (TextTouchDictionary.Count == 0)
                                //    _textTouchMoved = false;

                                if (TextTouchDictionary.Count == 0)
                                {
                                    lock (_textScrollLock)
                                    {
                                        long lastrecord_ms = 0;
                                        if (_textScrollSpeedRecords.Count > 0)
                                        {
                                            lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        }

                                        if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                                        {
                                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                                || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                                _textScrollSpeed = 0;

                                            _textScrollSpeedOn = true;
                                            _textScrollSpeedReleaseStamp = DateTime.Now;
                                        }
                                        else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                        {
                                            _textScrollSpeedOn = false;
                                            _textScrollSpeed = 0;
                                        }
                                        else if (Math.Abs(_textScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                        {
                                            _textScrollSpeedOn = true;
                                            _textScrollSpeedReleaseStamp = DateTime.Now;
                                        }
                                        else
                                        {
                                            _textScrollSpeedOn = false;
                                            _textScrollSpeed = 0;
                                        }
                                        _textScrollSpeedRecordOn = false;
                                        _textScrollSpeedRecords.Clear();
                                    }
                                    _textTouchMoved = false;
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        /* A cancel is reported for one pointer only; it ends the whole gesture */
                        ResetTextCanvasTouchState();

                        lock (_textScrollLock)
                        {
                            if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                            {
                                long lastrecord_ms = 0;
                                if (_textScrollSpeedRecords.Count > 0)
                                {
                                    lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                }

                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                    || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                    _textScrollSpeed = 0;

                                _textScrollSpeedOn = true;
                                _textScrollSpeedReleaseStamp = DateTime.Now;
                            }
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Exited:
                        break;
                    case SKTouchAction.WheelChanged:
                        break;
                    default:
                        break;
                }
            }
        }

        private void TextCanvasPressed()
        {
            GenericButton_Clicked(null, null, GHConstants.CancelChar);
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await DelayedTextHide();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void TextCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            ScrollTextWindow(e.MouseWheelDelta);
        }

        private void ScrollTextWindow(int delta)
        {
            if (delta != 0)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedTextCanvasLock)
                {
                    canvasheight = _savedTextCanvasHeight;
                }
                ScrollTextWindowByPixels((canvasheight * delta) / (10 * 120));
            }
        }

        /* Scrolls the text window by dy canvas pixels, positive towards the top, and stops any fling */
        private void ScrollTextWindowByPixels(float dy)
        {
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
            float scrollAmount = dy;
            lock (_textScrollLock)
            {
                _textScrollOffset += scrollAmount;
                if (_textScrollOffset < bottomScrollLimit)
                    _textScrollOffset = bottomScrollLimit;
                if (_textScrollOffset > 0)
                    _textScrollOffset = 0;

                _textScrollSpeedOn = false;
                _textScrollSpeed = 0;
                _textScrollSpeedRecordOn = false;
                _textScrollSpeedRecords.Clear();
                InterlockedTextScrollOffset = _textScrollOffset;
            }
        }

        private void ResetTextCanvasTouchState()
        {
            TextTouchDictionary.Clear();
            _textTouchMoved = false;
            _savedTextSender = null;
            _savedTextEventArgs = null;
        }
    }
}
