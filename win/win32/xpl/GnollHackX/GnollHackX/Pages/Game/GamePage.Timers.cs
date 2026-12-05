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
    /* Timers: the polling timer, whose ticks run the engine's request queue, and the update timer, with their
       tick handlers and StopTimers. StartGameFinalTasks creates and starts them. */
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
    }
}
