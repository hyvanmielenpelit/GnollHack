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
    /* The command canvas (More Commands): painting, paging, touch and mouse input and closing it. */
    public partial class GamePage
    {
        public void UpdateCommandCanvas(int refreshRateStyle)
        {
            if (MoreCommandsGrid.ThreadSafeIsVisible && !IsResizing)
            {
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
                float offx = MoreCmdOffsetX;
                if (offx != 0 && (CommandTouchDictionary.Count == 0 || _commandChangedPage))
                {
                    //float canvaswidth = CommandCanvas.ThreadSafeCanvasSize.Width;
                    float canvaswidth;
                    lock (_savedCommandCanvasLock)
                    {
                        canvaswidth = _savedCommandCanvasWidth;
                    }
                    float canvasheight;
                    lock (_savedCommandCanvasLock)
                    {
                        canvasheight = _savedCommandCanvasHeight;
                    }
                    float delta = -1 * Math.Sign(offx) * canvaswidth * _moreCmdOffsetAutoSpeed * timePassed;
                    if (offx > 0 && offx + delta < 0)
                        MoreCmdOffsetX = 0;
                    else if (offx < 0 && offx + delta > 0)
                        MoreCmdOffsetX = 0;
                    else
                        MoreCmdOffsetX = offx + delta;
                }
                /* Callers run on the UI thread: the platform render loop and the animation counter */
                CommandCanvas.InvalidateSurface();
            }
        }

        private void StartCommandCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => CommandCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(CommandCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime,
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* MoreCommandsGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopCommandCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (CommandCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                CommandCanvas.AbortAnimation("GeneralAnimationCounter");
            //if (_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }

        private readonly SKPaint _cmdPaint = new SKPaint();

        private readonly GHSkiaFontPaint _cmdTextPaint = new GHSkiaFontPaint();

        public void CloseMoreCommands()
        {
            if (MoreCommandsGrid.IsVisible)
                CommandCanvas_Pressed(this, EventArgs.Empty);
        }

        private void MoreButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;

            //lMoreButton.IsEnabled = false;
            ShowMoreCanvas(sender, e);
        }

        private void ShowMoreCanvas(object sender, EventArgs e)
        {
            DismissRadialMenu(GHRadialCloseReason.Superseded);
            UpdateMoreNextPrevButtonVisibility(true, true);
            MoreCommandsGrid.IsVisible = true;
            MoreCommandsFilterEntry.Text = "";
            MoreCommandsFilterEntry.IsVisible = GHApp.IsDesktop;
            MoreCommandsFilterEntry.IsEnabled = GHApp.IsDesktop;
            //MainGrid.IsVisible = false;
            RefreshScreen = false;
            IsMainCanvasOn = false;
            StopMainCanvasAnimation();
            StartCommandCanvasAnimation();
        }

        //private readonly object _moreCmdLock = new object();
        private int _moreCmdPage = 1;
        private float _moreCmdOffsetX = 0.0f;
        private float _moreCmdOffsetY = 0.0f;
        public int MoreCmdPage { get { return Interlocked.CompareExchange(ref _moreCmdPage, 0, 0); } set { Interlocked.Exchange(ref _moreCmdPage, value); } }
        public float MoreCmdOffsetX { get { return Interlocked.CompareExchange(ref _moreCmdOffsetX, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _moreCmdOffsetX, value); } }
        public float MoreCmdOffsetY { get { return Interlocked.CompareExchange(ref _moreCmdOffsetY, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _moreCmdOffsetY, value); } }
        private readonly float _moreCmdOffsetAutoSpeed = 5.0f; /* Screen widths per second */

        private ConcurrentDictionary<long, TouchEntry> CommandTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedCommandSender = null;
        private SKTouchEventArgs _savedCommandEventArgs = null;
        private DateTime _savedCommandTimeStamp;
        private bool _commandTouchMoved = false;
        private bool _commandChangedPage = false;

        private readonly object _cmdBtnMatrixRectLock = new object();
        private SKRect _cmdBtnMatrixRect = new SKRect();
        public SKRect CmdBtnMatrixRect { get { SKRect val; lock (_cmdBtnMatrixRectLock) { val = _cmdBtnMatrixRect; } return val; } set { lock (_cmdBtnMatrixRectLock) { _cmdBtnMatrixRect = value; } } }

        //private readonly object _commandFPSCounterLock = new object();
        private long _commandFPSCounterValue = 0;
        private long CommandFPSCounterValue { get { return Interlocked.CompareExchange(ref _commandFPSCounterValue, 0L, 0L); } set { Interlocked.Exchange(ref _commandFPSCounterValue, value); } }

        public int CurrentMoreButtonPageMaxNumber { get { return UseSimpleCmdLayout ? GHConstants.MoreButtonPages - 1 : GHConstants.MoreButtonPages; } }

        private bool _commandCanvasThreadChecked = false;
        //private double _commandFps = 0.0;

        private readonly object _savedCommandCanvasLock = new object();
        private float _savedCommandCanvasWidth = 0;
        private float _savedCommandCanvasHeight = 0;

        private void CommandCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isCommandCanvasDrawing))
                return;
            try
            {
                PaintCommandCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isCommandCanvasDrawing, 0);
            }
        }

        private void PaintCommandCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isCommandOnMainThread = MainThread.IsMainThread;
            if (!_commandCanvasThreadChecked && !isCommandOnMainThread)
            {
                _commandCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("CommandCanvas_PaintSurface not on main thread!");
            }

            if (!MoreCommandsGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // CommandCanvas.CanvasSize.Width;
            float canvasheight = e.Info.Height; // CommandCanvas.CanvasSize.Height;
            float scale = canvaswidth / Math.Max(1f, (float)CommandCanvas.ThreadSafeWidth);
            bool isLandscape = canvaswidth > canvasheight;
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedCommandCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedCommandCanvasWidth = canvaswidth;
                    _savedCommandCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedCommandCanvasLock);
            }
            lockTaken = false;

            canvas.Clear(SKColors.Black);
            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            int allNumber = GHApp.MoreButtonCount;
            int wizNumber = GHApp.WizButtonCount;
            int buttonNumber = EnableWizardMode ? allNumber : allNumber - wizNumber;
            SKColor nonFilteredColor = SKColors.White.WithAlpha(32);
            CmdBtnMatrixRect = new SKRect();
            string filter = ThreadSafeMoreCommandsFilterEntryText;
            bool useFilter;

            if (string.IsNullOrWhiteSpace(filter))
                useFilter = false;
            else
                useFilter = true;

            bool wizModeOn = EnableWizardMode;
            bool useKeyboardShortcuts = GHApp.ShowKeyboardShortcuts;
            bool useSingleCommandPage = GHApp.UseSingleMoreCommandsPage;
            float aspectRatio = canvaswidth / canvasheight;
            if (aspectRatio == 0f)
                aspectRatio = 1f;
            int buttonRows = useSingleCommandPage ? Math.Max(GHConstants.MoreButtonsPerColumn, (int)Math.Ceiling(Math.Sqrt((float)(buttonNumber) * (isLandscape ? aspectRatio : 1f / aspectRatio)))) : GHConstants.MoreButtonsPerColumn;
            int buttonsOnLastRow = buttonNumber % buttonRows;
            if (useSingleCommandPage && (buttonsOnLastRow == 1 || buttonsOnLastRow == 2) && (buttonNumber % (buttonRows + 1)) > 2)
                buttonRows++;
            int buttonColumns = useSingleCommandPage ? Math.Max(GHConstants.MoreButtonsPerRow, (buttonNumber - 1) / buttonRows + 1) : GHConstants.MoreButtonsPerRow;

            {
                GHSkiaFontPaint textPaint = _cmdTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                float cmdOffsetX = useSingleCommandPage ? 0 : MoreCmdOffsetX;
                int curpage = useSingleCommandPage ? 0 : MoreCmdPage;
                int pagemin = useSingleCommandPage ? 0 : cmdOffsetX > 0 ? Math.Max(EnableWizardMode ? 0 : 1, curpage - 1) : curpage;
                int pagemax = useSingleCommandPage ? 0 : cmdOffsetX < 0 ? Math.Min(CurrentMoreButtonPageMaxNumber - 1, curpage + 1) : curpage;

                float smalldotheight = Math.Min(canvaswidth, canvasheight) / 120 * scale;
                float largedotheight = smalldotheight * 2;
                float dotmargin = smalldotheight;

                textPaint.Style = SKPaintStyle.Fill;
                if (!useSingleCommandPage)
                {
                    for (int i = (EnableWizardMode ? 0 : 1); i < CurrentMoreButtonPageMaxNumber; i++)
                    {
                        int numdots = CurrentMoreButtonPageMaxNumber - (EnableWizardMode ? 0 : 1);
                        int dotidx = (EnableWizardMode ? i : i - 1);
                        float dotspacing = dotmargin + largedotheight;
                        float dotoffsetx = ((float)dotidx - ((float)(numdots - 1) / 2)) * dotspacing;
                        SKPoint dotpoint = new SKPoint(canvaswidth / 2 + dotoffsetx, canvasheight - dotmargin - largedotheight / 2);
                        float dotradius = (i == curpage ? largedotheight : smalldotheight) / 2;
                        textPaint.Color = i == curpage ? SKColors.LightGreen : SKColors.White;

                        canvas.DrawCircle(dotpoint, dotradius, textPaint.Paint);
                    }
                }
                textPaint.Color = SKColors.White;

                float btnMatrixEnd = canvasheight - dotmargin * 2 - largedotheight;
                float titlesize = Math.Min(48f * scale, 19f * 3.0f * Math.Min(canvaswidth, canvasheight) / 1080f);

                lock (GHApp._moreBtnLock)
                {
                    bool stopLoop = false;
                    for (int page = pagemin; page <= pagemax; page++)
                    {
                        float btnOffsetX = cmdOffsetX + canvaswidth * (page - curpage);

                        textPaint.Color = SKColors.White;
                        textPaint.Typeface = GHApp.ImmortalTypeface;
                        textPaint.TextSize = titlesize;
                        //textPaint.TextAlign = SKTextAlign.Center;

                        string titlestr = useSingleCommandPage ? GHConstants.SingleCommandPageTitle : GHApp._moreButtonPageTitle[page];
                        float titletopmargin = 5f * scale;
                        float titley = titletopmargin + textPaint.FontSpacing - textPaint.FontMetrics.Descent;
                        textPaint.DrawTextOnCanvas(canvas, titlestr, new SKPoint(canvaswidth / 2 + btnOffsetX, titley), SKTextAlign.Center);

                        float btnMatrixStart = titletopmargin * 2 + textPaint.FontSpacing;

                        float btnMatrixAreaWidth = canvaswidth;
                        float btnMatrixAreaHeight = btnMatrixEnd - btnMatrixStart;

                        if (page == curpage)
                            CmdBtnMatrixRect = new SKRect(0, btnMatrixStart, btnMatrixAreaWidth, btnMatrixEnd);

                        int usedButtonsPerRow = isLandscape ? buttonRows : buttonColumns;
                        int usedButtonsPerColumn = isLandscape ? buttonColumns : buttonRows;
                        float btnAreaWidth = btnMatrixAreaWidth / usedButtonsPerRow;
                        float btnAreaHeight = btnMatrixAreaHeight / usedButtonsPerColumn;

                        float btnImgRawWidth = Math.Min(256, Math.Min(btnAreaWidth * 0.925f, 128 * scale));
                        float textSize = 12.0f * 3.0f * btnImgRawWidth / 256.0f;

                        textPaint.Color = SKColors.White;
                        textPaint.Typeface = GHApp.LatoRegular;
                        textPaint.TextSize = textSize;
                        //textPaint.TextAlign = SKTextAlign.Center;

                        float btnImgRawHeight = Math.Min(256, Math.Min(btnAreaHeight * 0.925f - textPaint.FontSpacing * (useKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1f), 128 * scale));

                        float btnImgWidth = Math.Min(btnImgRawWidth, btnImgRawHeight);
                        float btnImgHeight = btnImgWidth;

                        {
                            SKPaint paint = _cmdPaint;
                            ResetPaint(paint);
                            int listIdx = -1;
                            for (int i = 0; i < buttonColumns; i++)
                            {
                                int pos_j = 0;
                                for (int j = 0; j < buttonRows; j++)
                                {
                                    GHCommandButtonItem usedButtonItem = null;
                                    SKImage usedBitmap = null;
                                    bool usedWiz = false;
                                    if (useSingleCommandPage)
                                    {
                                        do
                                        {
                                            listIdx++;
                                            if (listIdx >= GHApp._moreBtnList.Count)
                                            {
                                                stopLoop = true;
                                                break;
                                            }
                                            GHCommandButtonRect usedButtonRect = GHApp._moreBtnList[listIdx];
                                            usedButtonItem = usedButtonRect.CommandButtonItem;
                                            usedBitmap = usedButtonRect.Bitmap;
                                            usedWiz = usedButtonRect.IsWizardModeCommand;
                                        } while (usedWiz && !wizModeOn);
                                        if (stopLoop)
                                            break;
                                        if (usedButtonItem.GHCommand == -101 && listIdx == GHApp._moreBtnList.Count - 1)
                                        {
                                            /* Move to bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 1;
                                        }
                                        else if (usedButtonItem.GHCommand == (int)'#' && listIdx == GHApp._moreBtnList.Count - 2 && buttonRows - 2 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 2;
                                        }
                                        else if (usedButtonItem.GHCommand == -102 && listIdx == GHApp._moreBtnList.Count - 3 && buttonRows - 3 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 3;
                                        }
                                        else if (usedButtonItem.GHCommand == -103 && listIdx == GHApp._moreBtnList.Count - 4 && buttonRows - 4 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 4;
                                        }
                                    }
                                    else
                                    {
                                        usedButtonItem = GHApp._moreBtnMatrix[page, i, j];
                                        usedBitmap = GHApp._moreBtnBitmaps[page, i, j];
                                        usedWiz = page == 0;
                                    }

                                    if (usedButtonItem != null && usedBitmap != null)
                                    {
                                        bool notInFilter = useFilter && !usedButtonItem.Text.StartsWith(filter, StringComparison.InvariantCultureIgnoreCase);
                                        SKRect targetrect = new SKRect();
                                        int x = isLandscape ? pos_j : i;
                                        int y = isLandscape ? i : pos_j;
                                        targetrect.Left = btnOffsetX + x * btnAreaWidth + Math.Max(0, (btnAreaWidth - btnImgWidth) / 2);
                                        targetrect.Top = btnMatrixStart + y * btnAreaHeight + Math.Max(0, (btnAreaHeight - btnImgHeight - textPaint.FontSpacing * (useKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1f)) / 2);
                                        targetrect.Right = targetrect.Left + btnImgWidth;
                                        targetrect.Bottom = targetrect.Top + btnImgHeight;
                                        float text_x = (targetrect.Left + targetrect.Right) / 2;
                                        float text_y = targetrect.Bottom - textPaint.FontMetrics.Ascent;
                                        if (_isCommandHovering && targetrect.Contains(_commandHoverLocation))
                                            paint.ColorFilter = UIUtils.HighlightColorFilter;
                                        else
                                            paint.ColorFilter = null;
                                        if (useFilter)
                                        {
                                            textPaint.Color = paint.Color = notInFilter ? nonFilteredColor : SKColors.White;
                                        }
                                        canvas.DrawImage(usedBitmap, targetrect
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , paint);
                                        textPaint.DrawTextOnCanvas(canvas, usedButtonItem.Text, text_x, text_y, SKTextAlign.Center);
                                        if (useKeyboardShortcuts && usedButtonItem.MappedGHCommand > 0 && !string.IsNullOrEmpty(usedButtonItem.ShortcutText))
                                        {
                                            float kbsc_text_x = text_x = (targetrect.Left + targetrect.Right) / 2;
                                            float kbsc_text_y = targetrect.Bottom + textPaint.FontSpacing - textPaint.FontMetrics.Ascent * GHConstants.KeyboardShortcutRelativeFontSize;
                                            textPaint.Color = SKColors.Gray;
                                            textPaint.TextSize = textSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                            textPaint.DrawTextOnCanvas(canvas, usedButtonItem.ShortcutText, kbsc_text_x, kbsc_text_y, SKTextAlign.Center);
                                            textPaint.TextSize = textSize;
                                            textPaint.Color = SKColors.White;
                                        }
                                        if (useSingleCommandPage)
                                        {
                                            GHApp._moreBtnList[listIdx] = new GHCommandButtonRect(new SKRect(targetrect.Left, targetrect.Top, targetrect.Right, targetrect.Bottom + textPaint.FontMetrics.Descent), usedButtonItem, usedBitmap, usedWiz);
                                        }
                                    }
                                    pos_j++;
                                }
                                if (stopLoop)
                                    break;
                            }
                        }
                        if (stopLoop)
                            break;
                    }

                    lockTaken = false;
                    if (useSingleCommandPage)
                    {
                        try
                        {
                            Monitor.TryEnter(_cmdRectLock, ref lockTaken);
                            if (lockTaken)
                            {
                                _localMoreBtnList.Clear();
                                _localMoreBtnList.AddRange(GHApp._moreBtnList);
                            }
                        }
                        finally
                        {
                            if (lockTaken)
                                Monitor.Exit(_cmdRectLock);
                        }
                        lockTaken = false;
                    }
                }

                if (ShowFPS)
                {
                    float textscale = UIUtils.CalculateTextScale();
                    float landscapeMultiplier = UIUtils.CalculateStatusBarFontSizeMultiplier(MainCanvasView.ThreadSafeWidth, MainCanvasView.ThreadSafeHeight);
                    float statusBarTextScale = landscapeMultiplier * textscale;
                    textPaint.TextSize = GHConstants.StatusBarBaseFontSize * statusBarTextScale;
                    float target_scale = textPaint.FontSpacing / Math.Max(1,GHApp._statusWizardBitmap.Height); // All are 64px high
                    if (target_scale == 0f)
                        target_scale = 1f;
                    float target_width = target_scale * GHApp._fpsBitmap.Width;
                    float target_height = target_scale * GHApp._fpsBitmap.Height;
                    float curx = canvaswidth - target_width - 24 * target_scale;
                    float cury = 16 * target_scale;
                    SKRect statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                    canvas.DrawImage(GHApp._fpsBitmap, statusDest
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    );

                    string drawtext;
                    //lockTaken = false;
                    ////lock (_fpslock)
                    //try
                    //{
                    //    Monitor.TryEnter(_fpslock, ref lockTaken);
                    //    if (lockTaken)
                    //    {
                    //        _commandFps = _fps;
                    //    }
                    //}
                    //finally
                    //{
                    //    if (lockTaken)
                    //        Monitor.Exit(_fpslock);
                    //}
                    //lockTaken = false;

                    drawtext = string.Format("{0:0.0}", FPS);

                    const int topMargin = 4, bottomMargin = 16;
                    textPaint.Color = SKColors.White;
                    textPaint.TextSize = GHConstants.StatusBarDifFontSize * statusBarTextScale;
                    //textPaint.TextAlign = SKTextAlign.Center;
                    float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                    float fsize = textPaint.FontSpacing;
                    float vpadding = (vsize - fsize) / 2;
                    SKPoint drawpoint = new SKPoint(curx + target_width / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                    textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);
                    //textPaint.TextAlign = SKTextAlign.Left;
                    textPaint.TextSize = GHConstants.StatusBarBaseFontSize * statusBarTextScale;
                }
            }
            if (Interlocked.Increment(ref _commandFPSCounterValue) == long.MaxValue)
                Interlocked.Exchange(ref _commandFPSCounterValue, 0L);
            //lock (_commandFPSCounterLock)
            //{
            //    _commandFPSCounterValue++;
            //    if (_commandFPSCounterValue < 0)
            //        _commandFPSCounterValue = 0;
            //}

            canvas.Flush();
        }

        private readonly object _cmdRectLock = new object();
        public List<GHCommandButtonRect> _localMoreBtnList = new List<GHCommandButtonRect>(GHConstants.DefaultMoreButtonListSize);

        private void CommandCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            SKRect btnRect = CmdBtnMatrixRect;
            float btnMatrixStart = btnRect.Top;
            float btnMatrixEnd = btnRect.Bottom;
            float btnMatrixWidth = btnRect.Width;
            float btnMatrixHeight = btnRect.Height;
            //SKSize canvassize = CommandCanvas.ThreadSafeCanvasSize;
            //float canvaswidth = canvassize.Width;
            //float canvasheight = canvassize.Height;
            float canvaswidth;
            float canvasheight;
            lock (_savedCommandCanvasLock)
            {
                canvaswidth = _savedCommandCanvasWidth;
                canvasheight = _savedCommandCanvasHeight;
            }

            float scale = canvaswidth / Math.Max(1f, (float)CommandCanvas.ThreadSafeWidth);
            bool isLandscape = canvaswidth > canvasheight;

            lock (_cmdRectLock)
            {
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedCommandSender = null;
                        _savedCommandEventArgs = null;
                        _savedCommandTimeStamp = DateTime.Now;

                        if (CommandTouchDictionary.ContainsKey(e.Id))
                            CommandTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            CommandTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        if (CommandTouchDictionary.Count > 1)
                            _commandTouchMoved = true;
                        else
                        {
                            _savedCommandSender = sender;
                            _savedCommandEventArgs = e;
                            _commandChangedPage = false;
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = CommandTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res && !_commandChangedPage)
                            {
                                SKPoint anchor = entry.Location;
                                SKPoint origanchor = entry.OriginalLocation;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (diffX == float.NaN || diffY == float.NaN)
                                    break;
                                //float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));
                                float xdist = (float)Math.Abs(diffX);
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                int cmdPage = MoreCmdPage;
                                float cmdOffset = MoreCmdOffsetX;

                                if (CommandTouchDictionary.Count == 1)
                                {
                                    if (xdist > 25 || elapsedms > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        /* Just one finger */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            int minpage = EnableWizardMode ? 0 : 1;
                                            int maxpage = CurrentMoreButtonPageMaxNumber - 1;
                                            cmdOffset += diffX;
                                            if(cmdPage == minpage && cmdOffset > 0)
                                                MoreCmdOffsetX = cmdOffset = 0;
                                            else if (cmdPage == maxpage && cmdOffset < 0)
                                                MoreCmdOffsetX = cmdOffset = 0;
                                            else
                                                MoreCmdOffsetX = cmdOffset;


                                            CommandTouchDictionary[e.Id].Location = e.Location;
                                            _commandTouchMoved = true;
                                            _savedCommandTimeStamp = DateTime.Now;
                                        }
                                    }
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedCommandSender = null;
                            _savedCommandEventArgs = null;
                            _savedCommandTimeStamp = DateTime.Now;
                            _commandChangedPage = false;

                            TouchEntry entry;
                            bool res = CommandTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                float swipelengththreshold = 30;

                                SKPoint origanchor = entry.OriginalLocation;

                                float origdiffX = e.Location.X - origanchor.X;
                                float origdiffY = e.Location.Y - origanchor.Y;
                                int cmdPage = MoreCmdPage;
                                float cmdOffset = MoreCmdOffsetX;

                                if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_commandTouchMoved)
                                {
                                    /* Normal click */
                                    /* Select command here*/
                                    GHCommandButtonItem cbi = null;
                                    int cbi_cmd = 0;
                                    if (GHApp.UseSingleMoreCommandsPage)
                                    {
                                        for(int i= 0; i < _localMoreBtnList.Count; i++)
                                        {
                                            GHCommandButtonRect rect = _localMoreBtnList[i];
                                            if (rect.CommandButtonItem != null && rect.Rect.Contains(e.Location))
                                            {
                                                cbi = rect.CommandButtonItem;
                                                cbi_cmd = cbi.MappedGHCommand;
                                                break;
                                            }
                                        }
                                    }
                                    else
                                    {
                                        int used_btnHeight = GHConstants.MoreButtonsPerColumn;
                                        int usedButtonsPerRow = isLandscape ? used_btnHeight : GHConstants.MoreButtonsPerRow;
                                        int usedButtonsPerColumn = isLandscape ? GHConstants.MoreButtonsPerRow : used_btnHeight;
                                        float btnAreaWidth = Math.Max(0.01f, btnMatrixWidth / usedButtonsPerRow);
                                        float btnAreaHeight = Math.Max(0.01f, btnMatrixHeight / usedButtonsPerColumn);
                                        int btnX = (int)((e.Location.X - MoreCmdOffsetX) / btnAreaWidth);
                                        int btnY = (int)((e.Location.Y - btnMatrixStart) / btnAreaHeight);

                                        if (e.Location.Y >= btnMatrixStart && e.Location.Y <= btnMatrixEnd
                                            && e.Location.X - MoreCmdOffsetX >= 0 && e.Location.X - MoreCmdOffsetX <= canvaswidth
                                            && btnX >= 0 && btnX < usedButtonsPerRow && btnY >= 0 && btnY < usedButtonsPerColumn)
                                        {
                                            int i, j;
                                            if (isLandscape)
                                            {
                                                i = btnY;
                                                j = btnX;
                                            }
                                            else
                                            {
                                                i = btnX;
                                                j = btnY;
                                            }

                                            int page = MoreCmdPage;
                                            cbi = GHApp._moreBtnMatrix[page, i, j];
                                            if (cbi != null)
                                                cbi_cmd = cbi.MappedGHCommand;
                                        }
                                    }

                                    if (cbi != null)
                                    {
                                        if (cbi_cmd >= 0)
                                            GenericButton_Clicked(CommandCanvas, e, cbi_cmd);
                                        else
                                            ExecuteCommandButtonCommand(cbi_cmd);

                                        /* Hide the canvas */
                                        CommandCanvas_Pressed(sender, e);
                                    }
                                }
                                else if (elapsedms <= GHConstants.SwipeTimeThreshold && Math.Abs(origdiffX) > swipelengththreshold)
                                {
                                    /* It is a swipe */
                                    if (origdiffX > swipelengththreshold)
                                    {
                                        if (cmdPage > (EnableWizardMode ? 0 : 1))
                                        {
                                            MoreCmdPage = cmdPage - 1;
                                            MoreCmdOffsetX = cmdOffset - btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                    else if (origdiffX < -swipelengththreshold)
                                    {
                                        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                                        {
                                            MoreCmdPage = cmdPage + 1;
                                            MoreCmdOffsetX = cmdOffset + btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                }
                                else
                                {
                                    if (cmdOffset > btnMatrixWidth / 2)
                                    {
                                        if (cmdPage > (EnableWizardMode ? 0 : 1))
                                        {
                                            MoreCmdPage = cmdPage - 1;
                                            MoreCmdOffsetX = cmdOffset - btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                    else if (cmdOffset < -btnMatrixWidth / 2)
                                    {
                                        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                                        {
                                            MoreCmdPage = cmdPage + 1;
                                            MoreCmdOffsetX = cmdOffset + btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                }

                                if (CommandTouchDictionary.ContainsKey(e.Id))
                                {
                                    TouchEntry removedEntry;
                                    CommandTouchDictionary.TryRemove(e.Id, out removedEntry);
                                }
                                else
                                    CommandTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                                if (CommandTouchDictionary.Count == 0)
                                    _commandTouchMoved = false;
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        /* A cancel is reported for one pointer only; it ends the whole gesture */
                        ResetCommandCanvasTouchState();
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

        private void CommandCanvas_Pressed(object sender, EventArgs e)
        {
            MoreCommandsGrid.IsVisible = false;
            MoreCommandsFilterEntry.Unfocus();
            MoreCommandsFilterEntry.IsVisible = false;
            MoreCommandsFilterEntry.IsEnabled = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            UpdateMoreNextPrevButtonVisibility(true, true);
            StopCommandCanvasAnimation();
            AppUtils.CollectGarbagePlatformDependent();
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }

        private void CommandCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (e.MouseWheelDelta > 0)
            {
                MorePreviousButton_BtnClicked(sender, EventArgs.Empty);
            }
            else if (e.MouseWheelDelta < 0)
            {
                MoreNextButton_BtnClicked(sender, EventArgs.Empty);
            }
        }

        private readonly object _commandHighlightLock = new object();
        private bool _isCommandHovering = false;
        private SKPoint _commandHoverLocation = new SKPoint();

        private void CommandCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            lock(_commandHighlightLock)
            {
                _commandHoverLocation = e.Location;
                switch (e.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _isCommandHovering = true;
                        break;
                    case SKTouchAction.Exited:
                    case SKTouchAction.Cancelled:
                        _isCommandHovering = false;
                        break;
                }
            }
        }

        private void ResetCommandCanvasTouchState()
        {
            CommandTouchDictionary.Clear();
            _commandTouchMoved = false;
            _savedCommandSender = null;
            _savedCommandEventArgs = null;
        }

        private void MorePreviousButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            int cmdPage = MoreCmdPage;
            if (cmdPage > (EnableWizardMode ? 0 : 1))
            {
                MoreCmdPage = cmdPage - 1;
            }
            UpdateMoreNextPrevButtonVisibility(false, true);
        }

        private void MoreNextButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            int cmdPage = MoreCmdPage;
            if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
            {
                MoreCmdPage = cmdPage + 1;
            }
            UpdateMoreNextPrevButtonVisibility(true, false);
        }

        private void UpdateMoreNextPrevButtonVisibility(bool resetPrevButton, bool resetNextButton)
        {
            if(GHApp.IsDesktop) /* Assuming mouse pointer usage */
            {
                int cmdPage = MoreCmdPage;
                bool singlePage = GHApp.UseSingleMoreCommandsPage;
                MorePreviousGrid.IsVisible = !singlePage && cmdPage > (EnableWizardMode ? 0 : 1);
                MoreNextGrid.IsVisible = !singlePage && cmdPage < CurrentMoreButtonPageMaxNumber - 1;
            }
            else
            {
                MorePreviousGrid.IsVisible = false;
                MoreNextGrid.IsVisible = false;
            }

            if (resetPrevButton || !MorePreviousGrid.IsVisible)
                MorePreviousButton.IsVisible = false;
            if(resetNextButton || !MoreNextGrid.IsVisible)
                MoreNextButton.IsVisible = false;
        }

        private string _threadSafeMoreCommandsFilterEntryText = null;
        public string ThreadSafeMoreCommandsFilterEntryText { get { return Interlocked.CompareExchange(ref _threadSafeMoreCommandsFilterEntryText, null, null); } private set { Interlocked.Exchange(ref _threadSafeMoreCommandsFilterEntryText, value); } }
        private void MoreCommandsFilterEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            ThreadSafeMoreCommandsFilterEntryText = e.NewTextValue;
        }
    }
}
