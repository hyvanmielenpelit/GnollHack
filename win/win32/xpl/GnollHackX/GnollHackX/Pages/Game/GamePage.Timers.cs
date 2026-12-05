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
    /* Timers: the polling timer, whose ticks run PollRequestQueue to dispatch the engine's requests (with
       EnqueueTask and ContentEventOf), and the update timer, with their tick handlers and StopTimers.
       StartGameFinalTasks creates and starts them. */
    public partial class GamePage
    {
#if GNH_MAUI
        private IDispatcherTimer _pollingTimer = null;
        private IDispatcherTimer _updateTimer = null;
#endif

        public void StopTimers()
        {
#if GNH_MAUI
            if (_updateTimer?.IsRunning ?? false)
               _updateTimer?.Stop();
            if (_pollingTimer?.IsRunning ?? false)
                _pollingTimer?.Stop();
            StopMenuHideTimers();
            StopTextHideTimers();
#endif
        }

        //private bool StartingPositionsSet { get; set; }
        public void DoPolling()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        List<Task> tasks = null;
                        try
                        {
                            tasks = PollRequestQueue();
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                        if (tasks != null)
                        {
                            /* Note that this await is for exception handling only. The tasks start immediately execution upon calling async Task method */
                            try
                            {
                                _ = ObservePollTaskExceptions(tasks);
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        /* The poll tasks are already running when PollRequestQueue returns; awaiting them
           here only observes their faults */
        private static async Task ObservePollTaskExceptions(List<Task> tasks)
        {
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        //private bool _mainCounterDiffZeroObserved = false;
        //private bool _renderingCounterDiffZeroObserved = false;

        //private readonly object _updateTimerTickCountLock = new object();
        private long _updateTimerTickCount = 0L;
        public long UpdateTimerTickCount { get { return Interlocked.CompareExchange(ref _updateTimerTickCount, 0, 0); } }

        private void DoUpdateTimer()
        {
            /* Only caller is the update timer tick, which runs on the UI thread */
            long incrementedValue = Interlocked.Increment(ref _updateTimerTickCount);
            if (incrementedValue == long.MaxValue)
                Interlocked.Exchange(ref _updateTimerTickCount, 0);

            if (incrementedValue % 10 == 0)
            {
                GHApp.LogMemory();
                /* Before the flag: the paint thread consumes it to publish the draw
                   counters, and that publication is what versions both halves */
                if (GHApp.IsDebugScreenLoggingOn)
                    FrameTimeProfiler.PublishDashboardSnapshot();
                Interlocked.Exchange(ref _publishDashboardStats, 1);
                Interlocked.Exchange(ref _publishMenuDashboardStats, 1);
                /* Pool reads; heavy diagnostics spots also refresh both */
                if (WarnLowDiskSpace)
                    GHApp.UpdateFreeDiskSpace();
                if (ShowMemory)
                    GHApp.UpdateUsedMemory();
            }

            CursorIsOn = !CursorIsOn;

            if (ShowFPS)
            {
                if (!_stopWatch.IsRunning)
                {
                    _stopWatch.Restart();
                }
                else
                {
                    _stopWatch.Stop();
                    TimeSpan ts = _stopWatch.Elapsed;
                    //lock (_fpslock)
                    {
                        long counterDiff = 0;
                        if (MoreCommandsGrid.IsVisible)
                        {
                            //lock (_commandFPSCounterLock)
                            {
                                long countervalue = CommandFPSCounterValue;
                                counterDiff = countervalue - _previousCommandFPSCounterValue;
                                _previousCommandFPSCounterValue = countervalue;
                            }
                        }
                        else
                        {
                            //lock (_mainFPSCounterLock)
                            {
                                long countervalue = MainFPSCounterValue;
                                counterDiff = countervalue - _previousMainFPSCounterValue;
                                _previousMainFPSCounterValue = countervalue;
                            }
#if false
                            long mainFPSCounter;
                            lock (_mainFPSCounterLock)
                            {
                                mainFPSCounter = _mainFPSCounterValue;
                                counterDiff = _mainFPSCounterValue - _previousMainFPSCounterValue;
                                _previousMainFPSCounterValue = _mainFPSCounterValue;
                            }
                            if (GHApp.IsWindows)
                            {
                                long renderingCounter = GHApp.RenderingCounter;
                                long renderingCounterDiff = renderingCounter - _previousRenderingCounterValue;
                                _previousRenderingCounterValue = renderingCounter;
                                if (((renderingCounterDiff == 0 &&  !_renderingCounterDiffZeroObserved) || (counterDiff == 0 && mainFPSCounter > 0 && !_mainCounterDiffZeroObserved)) && UpdateTimerTickCount > 10 && IsGameOn && IsMainCanvasOn && !LoadingGrid.IsVisible && !MoreCommandsGrid.IsVisible && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                                {
                                    if (counterDiff == 0 && !_mainCounterDiffZeroObserved)
                                    {
                                        _mainCounterDiffZeroObserved = true;
                                        GHApp.MaybeWriteGHLog("MainCanvas counterDiff is 0");
                                    }
                                    if (renderingCounterDiff == 0 && !_renderingCounterDiffZeroObserved)
                                    {
                                        _renderingCounterDiffZeroObserved = true;
                                        GHApp.MaybeWriteGHLog("Rendering counterDiff is 0");
                                    }
                                    if ((_mainCounterDiffZeroObserved || _renderingCounterDiffZeroObserved) && !PleaseWaitLabel.IsVisible)
                                    {
                                        PleaseWaitLabel.IsVisible = true;
                                        StopMainCanvasAnimation();
                                        MainCanvasView.IsVisible = false;
                                        RefreshScreen = true;
                                        MainCanvasView.IsVisible = true;
                                        StartMainCanvasAnimation();
                                    }
                                }
                                else if ((renderingCounterDiff > 0 && _renderingCounterDiffZeroObserved) || (counterDiff > 0 && _mainCounterDiffZeroObserved))
                                {
                                    if (counterDiff > 0)
                                    {
                                        _mainCounterDiffZeroObserved = false;
                                        GHApp.MaybeWriteGHLog("MainCanvas counter is back on");
                                    }
                                    if (renderingCounterDiff > 0)
                                    {
                                        _renderingCounterDiffZeroObserved = false;
                                        GHApp.MaybeWriteGHLog("Rendering counter is back on");
                                    }
                                    if (!_mainCounterDiffZeroObserved && !_renderingCounterDiffZeroObserved && PleaseWaitLabel.IsVisible)
                                        PleaseWaitLabel.IsVisible = false;
                                }
                            }
#endif
                            //lock (AnimationTimerLock)
                            //{
                            //    currentCounterValue = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                            //}
                        }
                        //lock (_fpslock)
                        {
                            double calcFps = ts.TotalMilliseconds == 0.0 ? 0.0 : counterDiff / (ts.TotalMilliseconds / 1000.0);
                            if (calcFps < 0.0f || calcFps > 500.0f) /* Just in case if it is off somehow */
                            {
                                calcFps = 0.0;
                                counterDiff = 0;
                            }
                            FPS = calcFps;
                        }
                    }
                    _stopWatch.Restart();
                }
            }
            else
            {
                if (_stopWatch.IsRunning)
                    _stopWatch.Stop();
            }
            if (PlayingReplay)
            {
                string realTime = GHApp.ReplayRealTime;
                if (string.IsNullOrEmpty(realTime))
                    ReplayRealTimeLabel.Text = "";
                else if (realTime != ReplayRealTimeLabel.Text)
                {
                    ReplayRealTimeLabel.Text = realTime;
                    /* An all-zero game time carries no information and is shown dimmed */
                    ReplayRealTimeLabel.Opacity = HasNonZeroDigit(realTime) ? 1.0 : 0.5;
                }

                UpdateReplayHeaderLabel();
            }
        }

        private void EnqueueTask(ref List<Task> tasks, Task task)
        {
            if (tasks == null)
                tasks = new List<Task>();
            tasks.Add(task);
        }

        /* The frame timeline's category for the content a request brings */
        private static GHContentEvent ContentEventOf(GHRequestType requestType)
        {
            switch (requestType)
            {
                case GHRequestType.DisplayFloatingText:
                    return GHContentEvent.FloatingText;
                case GHRequestType.DisplayScreenText:
                case GHRequestType.DisplayPopupText:
                case GHRequestType.HidePopupText:
                    return GHContentEvent.ScreenText;
                case GHRequestType.DisplayConditionText:
                    return GHContentEvent.ConditionText;
                case GHRequestType.DisplayGUIEffect:
                    return GHContentEvent.GuiEffect;
                case GHRequestType.DisplayScreenFilter:
                case GHRequestType.FadeToBlack:
                case GHRequestType.FadeFromBlack:
                case GHRequestType.SetToBlack:
                    return GHContentEvent.ScreenFilter;
                case GHRequestType.PrintHistory:
                case GHRequestType.PrintHistoryItem:
                case GHRequestType.PrintTopLine:
                    return GHContentEvent.Message;
                case GHRequestType.ClipAround:
                case GHRequestType.ZoomNormal:
                case GHRequestType.ZoomIn:
                case GHRequestType.ZoomOut:
                case GHRequestType.ZoomMini:
                case GHRequestType.ZoomHalf:
                case GHRequestType.ZoomToScale:
                case GHRequestType.ToggleZoomMini:
                    return GHContentEvent.ViewChange;
                case GHRequestType.ShowMenuPage:
                case GHRequestType.HideMenuPage:
                case GHRequestType.DisplayWindowView:
                case GHRequestType.DestroyWindowView:
                case GHRequestType.HideTextWindow:
                case GHRequestType.UpdateGHWindow:
                case GHRequestType.UpdateGHWindowVisibility:
                    return GHContentEvent.Window;
                default:
                    return GHContentEvent.OtherRequest;
            }
        }

        private List<Task> PollRequestQueue()
        {
            List<Task> tasks = null;
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                GHRequest req;
                bool timelineOn = GHFrameTimeline.IsEnabled;
                long requestWorkStart = 0;
                GHContentEvent requestEvents = GHContentEvent.None;
                while (curGame.RequestQueue.TryDequeue(out req))
                {
                    if (timelineOn)
                    {
                        if (requestWorkStart == 0)
                            requestWorkStart = Stopwatch.GetTimestamp();
                        requestEvents |= ContentEventOf(req.RequestType);
                    }
                    try
                    {
                        if (IsRadialMenuOpen && ClosesRadialMenu(req.RequestType))
                            DismissRadialMenu(GHRadialCloseReason.Superseded);
                        switch (req.RequestType)
                        {
                            case GHRequestType.PrintHistory:
                                PrintHistory(req.MessageHistory);
                                break;
                            case GHRequestType.PrintHistoryItem:
                                //PrintHistoryItem(req.MessageHistoryItem);
                                break;
                            case GHRequestType.PrintTopLine:
                                PrintTopLine(req.RequestString, req.RequestStringAttributes);
                                break;
                            case GHRequestType.ShowYnResponses:
                                ShowYnResponses(req.RequestInt, req.RequestAttr, req.RequestNhColor, req.RequestGlyph, req.TitleString, req.RequestString, req.Responses, req.ResponseDescriptions, req.IntroLineString, req.RequestFlags, req.RequestDefaultResponse);
                                break;
                            case GHRequestType.HideYnResponses:
                                HideYnResponses();
                                break;
                            case GHRequestType.ShowDirections:
                                _directionPromptVerb = req.RequestString;
                                _directionPromptObject = req.RequestString2;
                                DoShowDirections();
                                OpenGamepadDirectionRadialForPrompt();
                                break;
                            case GHRequestType.HideDirections:
                                DoHideDirections();
                                if (IsGamepadDirectionRadial(_radialState.Definition))
                                    DismissRadialMenu(GHRadialCloseReason.Superseded);
                                break;
                            case GHRequestType.GetChar:
                                GetChar();
                                break;
                            case GHRequestType.AskName:
                                EnqueueTask(ref tasks, AskName(req.RequestString, req.RequestString2, req.RequestString3));
                                break;
                            case GHRequestType.HideAskNamePage:
                                EnqueueTask(ref tasks, HideAskNamePage());
                                break;
                            case GHRequestType.GetLine:
                                GetLine(req.RequestString, req.PlaceHolderString, req.DefValueString, req.IntroLineString, req.InitialTextString, req.RequestInt, req.RequestAttr, req.RequestNhColor);
                                break;
                            case GHRequestType.HideGetLine:
                                HideGetLine();
                                break;
                            case GHRequestType.EnterGetLineText:
                                EnterGetLineText(req.RequestString);
                                break;
                            case GHRequestType.ReturnToMainMenu:
                                //IsGameOn = false;
                                MainGrid.IsEnabled = false;
                                //ClearMap();
                                StopCanvasAnimations();
                                StopTimers();
                                //CurrentGame = null;
                                //GHApp.CurrentGHGame = null;
                                GHApp.GameStarted = false;
                                GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameEnd);
                                if (PlayingReplay)
                                    DeviceDisplay.KeepScreenOn = false;
                                EnqueueTask(ref tasks, ReturnToMainMenu());
                                break;
                            case GHRequestType.RestartGame:
                                EnqueueTask(ref tasks, RestartGame());
                                break;
                            case GHRequestType.RestartReplay:
                                EnqueueTask(ref tasks, RestartReplay());
                                break;
                            case GHRequestType.RestartGameAfterPageDestruction:
                                EnqueueTask(ref tasks, RestartGameAfterPageDestruction());
                                break;
                            case GHRequestType.ShowMenuPage:
                                EnqueueTask(ref tasks, ShowMenuCanvas(req.RequestMenuInfo != null ? req.RequestMenuInfo : new GHMenuInfo(ghmenu_styles.GHMENU_STYLE_GENERAL), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideMenuPage:
                                EnqueueTask(ref tasks, DelayedMenuHide());
                                break;
                            case GHRequestType.ShowOutRipPage:
                                EnqueueTask(ref tasks, ShowOutRipPage(req.RequestOutRipInfo != null ? req.RequestOutRipInfo : new GHOutRipInfo("", 0, "", ""), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideOutRipPage:
                                EnqueueTask(ref tasks, HideOutRipPage());
                                break;
                            case GHRequestType.DestroyWindowView:
                                DestroyWindowView(req.RequestInt);
                                break;
                            case GHRequestType.DisplayWindowView:
                                EnqueueTask(ref tasks, DisplayWindowView(req.RequestInt));
                                break;
                            case GHRequestType.HideTextWindow:
                                EnqueueTask(ref tasks, DelayedTextHide());
                                break;
                            case GHRequestType.HideLoadingScreen:
                                HideLoadingScreen();
                                break;
                            case GHRequestType.ClearContextMenu:
                                //ClearContextMenu();
                                break;
                            case GHRequestType.AddContextMenu:
                                //AddContextMenu(req.ContextMenuData);
                                break;
                            case GHRequestType.DisplayFloatingText:
                                DisplayFloatingText(req.FloatingTextData);
                                break;
                            case GHRequestType.DisplayScreenText:
                                DisplayScreenText(req.ScreenTextData);
                                break;
                            case GHRequestType.DisplayPopupText:
                                DisplayPopupText(req.ScreenTextData);
                                break;
                            case GHRequestType.HidePopupText:
                                HidePopupGrid();
                                break;
                            case GHRequestType.DisplayGUIEffect:
                                DisplayGUIEffect(req.GUIEffectData);
                                break;
                            case GHRequestType.ShowSkillButton:
                                //lSkillButton.IsVisible = true;
                                break;
                            case GHRequestType.HideSkillButton:
                                //lSkillButton.IsVisible = false;
                                break;
                            case GHRequestType.FadeToBlack:
                                EnqueueTask(ref tasks, FadeToBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.FadeFromBlack:
                                EnqueueTask(ref tasks, FadeFromBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.SetToBlack:
                                SetToBlack();
                                break;
                            case GHRequestType.ShowGUITips:
                                ShowGUITips(true);
                                break;
                            case GHRequestType.CrashReport:
                                EnqueueTask(ref tasks, ReportCrashDetected());
                                break;
                            case GHRequestType.Panic:
                                EnqueueTask(ref tasks, ReportPanic(req.RequestString));
                                break;
                            case GHRequestType.Message:
                                EnqueueTask(ref tasks, ShowMessage(req.TitleString, req.RequestString));
                                break;
                            case GHRequestType.YnConfirmation:
                                EnqueueTask(ref tasks, YnConfirmation(req.TitleString, req.RequestString, req.RequestString2, req.DefValueString));
                                break;
                            case GHRequestType.DisplayConditionText:
                                DisplayConditionText(req.ConditionTextData);
                                break;
                            case GHRequestType.DisplayScreenFilter:
                                DisplayScreenFilter(req.ScreenFilterData);
                                break;
                            case GHRequestType.SaveAndDisableTravelMode:
                                _savedMapTravelMode = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelMode:
                                if (MapTravelMode != _savedMapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveAndDisableTravelModeOnLevel:
                                _savedMapTravelModeOnLevel = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelModeOnLevel:
                                if (MapTravelMode != _savedMapTravelModeOnLevel)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.PostDiagnosticData:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostGameStatus:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostXlogEntry:
                                _mainPage.EnqueuePost(new GHPost(1, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostBonesFile:
                                _mainPage.EnqueuePost(new GHPost(2, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostReplayFile:
                                _mainPage.EnqueuePost(new GHPost(3, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.DebugLog:
                                WriteDebugLog(req.RequestString, req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.CloseAllDialogs:
                                CloseAllDialogs();
                                break;
                            case GHRequestType.UseLongerMessageHistory:
                                LongerMessageHistory = req.RequestBool;
                                GHApp.SavedLongerMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.UseHideMessageHistory:
                                HideMessageHistory = req.RequestBool;
                                GHApp.SavedHideMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.InformRecordingWentOff:
                                GHApp.RecordGame = false;
                                try
                                {
                                    Preferences.Set("RecordGame", false);
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine(ex);
                                }
                                EnqueueTask(ref tasks, InformRecordingWentOff());
                                break;
                            case GHRequestType.ToggleMenuPositionSaving:
                                ToggleMenuPositionSaving(req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.ClipAround:
                                SetTargetClip(req.RequestInt, req.RequestInt2, req.RequestBool, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                                break;
                            case GHRequestType.GameEnded:
                                GameEnded = true;
                                break;
                            case GHRequestType.ZoomNormal:
                                SetZoomNormal();
                                break;
                            case GHRequestType.ZoomIn:
                                ZoomIn();
                                break;
                            case GHRequestType.ZoomOut:
                                ZoomOut();
                                break;
                            case GHRequestType.ZoomMini:
                                SetZoomMini();
                                break;
                            case GHRequestType.ZoomHalf:
                                SetZoomHalf();
                                break;
                            case GHRequestType.ZoomToScale:
                                break;
                            case GHRequestType.SaveZoom:
                                break;
                            case GHRequestType.RestoreZoom:
                                break;
                            case GHRequestType.ToggleZoomMini:
                                ToggleZoomMiniButton_Clicked(this, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveFileTrackingSave:
                                EnqueueTask(ref tasks, DoSaveFileTrackingSave(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.SaveFileTrackingLoad:
                                EnqueueTask(ref tasks, DoSaveFileTrackingLoad(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.ClearPetData:
                                //ClearPetData();
                                break;
                            case GHRequestType.AddPetData:
                                //AddPetData(req.MonstInfoData);
                                break;
                            case GHRequestType.UpdateGHWindow:
                                UpdateGHWindow(req.RequestInt, req.RequestingGHWindow);
                                break;
                            case GHRequestType.UpdateGHWindowVisibility:
                                UpdateGHWindowVisibility(req.RequestInt, req.RequestBool);
                                break;
                            case GHRequestType.KeyboardFocus:
                                GHApp.DoKeyboardFocus();
                                break;
                            case GHRequestType.UpdateShortcutLabels:
                                DoUpdateButtonShortcutLabels();
                                break;
                            case GHRequestType.GameEnteredMoveloop:
                                GameEnteredMoveloop = true;
                                break;
                            case GHRequestType.ProcessPendingAchievements:
                                GHApp.ProcessPendingAchievements();
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        /* Probably we should have a better handling of failed requests, but this is difficult so in order not to get requests that fail continuously, degrading performance */
                        Debug.WriteLine(ex);
                    }
                }
                if (requestWorkStart != 0)
                    GHFrameTimeline.AddRequestWork(requestEvents, Stopwatch.GetTimestamp() - requestWorkStart);
            }
            return tasks;
        }
    }
}
