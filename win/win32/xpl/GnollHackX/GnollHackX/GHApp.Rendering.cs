using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using GnollHackX.Performance;
#if GNH_MAUI
using GnollHackM;
#if WINDOWS
using GnollHackM.Platforms.Windows;
#elif ANDROID
using Android.Views;
#elif IOS
using CoreAnimation;
using Foundation;
#endif
#else
using Xamarin.Forms;
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Rendering: the render subscription and its liveness check, the platform render loop, the frame
       callback and the runtime effects. The rendering settings are in GHApp.cs */
    public static partial class GHApp
    {
#if WINDOWS
        /* 0 = not subscribed, 1 = managed CompositionTarget.Rendering event, 2 = raw ABI subscription */
        private static int _windowsRenderSubscription = 0;

        private static void SubscribeManagedRendering()
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += CompositionTarget_Rendering;
            _windowsRenderSubscription = 1;
        }

#if ENABLE_RAW_RENDERING
        private static int _rawRenderingLivenessChecks = 0;
        private static int _rawRenderingSilentActiveChecks = 0;
        private static int _rawRenderingLivenessCheckStarted = 0;
        private static readonly Action _rawRenderingCallback = RawRenderingCallback;

        private static void RawRenderingCallback()
        {
            CompositionTarget_Rendering(null, null);
        }

        // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
        /* Called once the MAUI window exists: before that, MainThread cannot reach the UI thread from the thread pool */
        public static void StartRawRenderingLivenessCheck()
        {
            if (_windowsRenderSubscription != 2 || Interlocked.Exchange(ref _rawRenderingLivenessCheckStarted, 1) != 0)
                return;
            ScheduleRawRenderingLivenessCheck();
        }

        // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
        private static void ScheduleRawRenderingLivenessCheck()
        {
            Task.Delay(GHConstants.RawRenderingLivenessCheckMs).ContinueWith(t =>
            {
                try
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        try
                        {
                            if (_windowsRenderSubscription != 2 || RenderingSubscriptionWindows.CallbackCount > 0)
                                return;
                            if (PlatformAppActive)
                            {
                                if (++_rawRenderingSilentActiveChecks >= 2)
                                {
                                    RenderingSubscriptionWindows.Unsubscribe();
                                    SubscribeManagedRendering();
                                    MaybeWriteGHLog("Render loop: raw Rendering subscription delivered no frames; using the managed subscription",
                                                    true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    return;
                                }
                            }
                            else
                            {
                                _rawRenderingSilentActiveChecks = 0;
                            }
                            if (++_rawRenderingLivenessChecks < 12)
                                ScheduleRawRenderingLivenessCheck();
                        }
                        catch (Exception ex)
                        {
                            MaybeWriteGHLog("Render loop: raw Rendering liveness check failed: " + ex.Message,
                                            true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    });
                }
                catch (Exception ex)
                {
                    /* The UI dispatcher queue has shut down */
                    Debug.WriteLine(ex.Message);
                }
            });
        }
#endif

        private static bool TryGetRenderingTimeTicks(object e, out long ticks)
        {
            Microsoft.UI.Xaml.Media.RenderingEventArgs renderingArgs = e as Microsoft.UI.Xaml.Media.RenderingEventArgs;
            if (renderingArgs != null)
            {
                ticks = renderingArgs.RenderingTime.Ticks;
                return true;
            }
#if ENABLE_RAW_RENDERING
            return RenderingSubscriptionWindows.TryGetCurrentRenderingTimeTicks(out ticks);
#else
            ticks = 0;
            return false;
#endif
        }
#endif

        public static string RenderSubscriptionName
        {
            get
            {
#if WINDOWS
                switch (_windowsRenderSubscription)
                {
                case 1:
                    return "managed";
                case 2:
                    return "raw";
                default:
                    return "none";
                }
#else
                return "platform";
#endif
            }
        }

#if ANDROID
        //private static ValueAnimator _platformAnimator = null;
        private static ChoreographerFrameTicker _platformTicker = null;
        private static int _platformClockAnchorCounter = 0;
        /* Choreographer frame times; UI thread only */
        private static readonly GHVsyncPeriodEstimator _choreographerRefreshEstimator = new GHVsyncPeriodEstimator();
        /* Display.RefreshRate at startup, before any measurement */
        private static float _reportedAndroidRefreshRate = 0.0f;
        /* 1 once the estimator has published; any thread */
        private static int _choreographerRefreshMeasured = 0;
        /* UI thread only */
        private static bool _measuredRefreshRateCompared = false;
        /* Callbacks with a game page since the estimate last changed; UI thread only */
        private static int _stableRefreshCallbacks = 0;
        private static readonly GHUiStallDetector _uiStallDetector = new GHUiStallDetector();
        private static bool _uiStallArmed = false;  /* Set once the main menu has been reached; UI thread */
#elif IOS
        private static DisplayLinkTicker _platformTicker = null;
        private static int _refreshRateSampled = 0;
#endif

        private static void InitializePlatformRenderLoop()
        {
            GHCadenceMonitor.ChangeLog = MaybeWriteScreenLog;
            /* The UI-thread probe and the window command poller run exactly while the frame
               timeline records */
            GHPresentFeedback.ActiveChanged = active =>
            {
                GHPerformanceRunRecord.OnTimelineActivated(active);
                if (active)
                {
                    GHUiThreadProbe.Reset();
#if GNH_MAUI
                    GHUiThreadProbe.Start(Microsoft.Maui.Controls.Application.Current?.Dispatcher);
#else
                    GHUiThreadProbe.Start();
#endif
                    GHUiThreadProbe.BeginWindow();
                }
                else
                {
                    GHUiThreadProbe.EndWindow();
                    GHUiThreadProbe.Stop();
                }
            };
#if WINDOWS
            GHPresentFeedback.Register(new PresentFeedbackWindows());
#if ENABLE_RAW_RENDERING
            // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
            if (RenderingSubscriptionWindows.TrySubscribe(_rawRenderingCallback))
            {
                _windowsRenderSubscription = 2;
            }
            else
            {
                SubscribeManagedRendering();
            }
#else
            SubscribeManagedRendering();
#endif
            MaybeWriteGHLog("Render loop: " + RenderSubscriptionName + " Rendering subscription",
                            true, GHConstants.SentryGnollHackGeneralCategoryName);
#elif ANDROID
            GHPresentFeedback.Register(new PresentFeedbackAndroid());
            _platformTicker = new ChoreographerFrameTicker();
            _choreographerRefreshEstimator.Reset();
            Interlocked.Exchange(ref _choreographerRefreshMeasured, 0);
            _measuredRefreshRateCompared = false;
            _stableRefreshCallbacks = 0;
            _platformTicker.Start(frameTimeNanos =>
            {
                if (IsSuspended)
                {
                    _uiStallDetector.Stop();
                }
                else
                {
                    long stallMs = _uiStallDetector.OnFrame(frameTimeNanos);
                    if (stallMs >= 0)
                        ReportUiStall(stallMs);
                }
                UpdateChoreographerRefreshRate(frameTimeNanos);
                if (GHFrameTimeline.IsEnabled)
                {
                    /* frameTimeNanos is System.nanoTime; re-anchored about once a second */
                    if ((_platformClockAnchorCounter++ & 63) == 0 || !GHFrameTimeline.HasClockAnchor)
                    {
                        long before = Stopwatch.GetTimestamp();
                        long nanos = Java.Lang.JavaSystem.NanoTime();
                        long after = Stopwatch.GetTimestamp();
                        GHFrameTimeline.UpdatePlatformClockAnchor(nanos, before + (after - before) / 2);
                    }
                    GHFrameTimeline.SetPendingPlatformFrame(GHFrameTimeline.PlatformNanosToTicks(frameTimeNanos), 0, 0);
                }
                CompositionTarget_Rendering(null, EventArgs.Empty);
            });

            /* Cache the actual display refresh rate (MAUI may report an incorrect value) */
            _reportedAndroidRefreshRate = DisplayInfoAndroid.GetRefreshRateHz();
            PlatformRefreshRate = _reportedAndroidRefreshRate;
#elif IOS
            GHPresentFeedback.Register(new PresentFeedbackiOS());
            _platformTicker = new DisplayLinkTicker();

            _platformTicker.Start(deltaTime =>
            {
                /* CADisplayLink.Duration is only valid after the first callback */
                if (Interlocked.CompareExchange(ref _refreshRateSampled, 1, 0) == 0)
                {
                    try
                    {
                        PlatformRefreshRate = (float)_platformTicker.GetRefreshRateHz();
                    }
                    catch (Exception ex)
                    {
                        PlatformRefreshRate = 60f; // Fallback to 60Hz
                        Debug.WriteLine(ex.Message);
                    }
                }
                CompositionTarget_Rendering(null, EventArgs.Empty);
            });
#elif GNH_AVALONIA
            /* The frame loop itself starts when the Avalonia window opens (GHAvaloniaWindowHooks) */
            Interlocked.Exchange(ref _avaloniaLoopActive, 1);
#endif
        }

#if ANDROID
        /* UI thread, after a stall; writes nothing itself. Startup gaps are neither reported nor counted. */
        private static void ReportUiStall(long gapMs)
        {
            if (!_uiStallArmed)
            {
                if (!GHStartupTimeline.Current.HasReached(GHStartupMilestone.MainMenu))
                    return;
                _uiStallArmed = true;
            }
            if (!_uiStallDetector.TryCount(gapMs))
                return;
            string site;
            long collectionMillisecondsAgo;
            if (!AppUtils.TryGetLastForcedCollection(out site, out collectionMillisecondsAgo))
                site = null;
            string state = GameStarted ? "game" : "no game";
            long longestMs = _uiStallDetector.LongestMilliseconds;
            Task.Run(() =>
            {
                try
                {
                    long globals = -1L, weakGlobals = -1L;
                    try
                    {
                        globals = Java.Interop.JniRuntime.CurrentRuntime.GlobalReferenceCount;
                        weakGlobals = Java.Interop.JniRuntime.CurrentRuntime.WeakGlobalReferenceCount;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("UI stall JNI counts: " + ex.Message);
                    }
                    string text = GHUiStallDetector.Format(gapMs, site, collectionMillisecondsAgo, globals, weakGlobals,
                        state);
                    MaybeWriteGHLog(text, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    SetSentryTag(GHConstants.SentryTagUiStall, GHUiStallDetector.Bucket(longestMs));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("UI stall report: " + ex.Message);
                }
            });
        }

        internal static void RestartUiStallDetector()
        {
            _uiStallDetector.Restart(Java.Lang.JavaSystem.NanoTime());
        }

        internal static void StopUiStallDetector()
        {
            _uiStallDetector.Stop();
        }

        /* Publishes the Choreographer cadence, snapped to a standard rate, as PlatformRefreshRate once measured.
           UI thread. */
        private static void UpdateChoreographerRefreshRate(long frameTimeNanos)
        {
            if (IsSuspended)
            {
                _choreographerRefreshEstimator.Reset();
                _stableRefreshCallbacks = 0;
                return;
            }
            if (_choreographerRefreshEstimator.AddFrame(frameTimeNanos))
            {
                /* A panel's true rate is not exactly its nominal one, so the estimate can round one off */
                PlatformRefreshRate = GHMapFps.SnapRefreshRate((int)Math.Round(_choreographerRefreshEstimator.Published));
                Interlocked.Exchange(ref _choreographerRefreshMeasured, 1);
                _stableRefreshCallbacks = 0;
                return;
            }
            if (_measuredRefreshRateCompared || _choreographerRefreshEstimator.Published <= 0.0f || CurrentGamePage == null)
                return;
            if (++_stableRefreshCallbacks < GHVsyncPeriodEstimator.WindowSize)
                return;

            _measuredRefreshRateCompared = true;
            float hz = _choreographerRefreshEstimator.Published;
            float reported = _reportedAndroidRefreshRate;
            if (GHMapFps.SnapRefreshRate((int)Math.Round(hz)) != GHMapFps.SnapRefreshRate((int)Math.Round(reported)))
            {
                string text = "Refresh rate: measured "
                    + hz.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                    + " Hz, display reported "
                    + reported.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " Hz";
                Task.Run(() => MaybeWriteGHLog(text, true, GHConstants.SentryGnollHackGeneralCategoryName));
            }
        }
#endif

#if GNH_AVALONIA
        private static int _avaloniaLoopActive = 0;
        private static float _lastAvaloniaRefreshRate = 0f;

        /* Called by GHAvaloniaFrameLoop on the UI thread once per Avalonia animation frame */
        public static void OnPlatformFrame(float refreshRate)
        {
            if (Interlocked.CompareExchange(ref _avaloniaLoopActive, 0, 0) == 0)
                return;
            if (refreshRate > 0 && Math.Abs(refreshRate - _lastAvaloniaRefreshRate) >= 0.5f)
            {
                _lastAvaloniaRefreshRate = refreshRate;
                PlatformRefreshRate = refreshRate;
            }
            /* Avalonia reports no presentation time, so the vsync time is left unknown */
            if (GHFrameTimeline.IsEnabled)
                GHFrameTimeline.SetPendingPlatformFrame(0, 0, 0);
            CompositionTarget_Rendering(null, EventArgs.Empty);
        }
#endif

        private static readonly Stopwatch _renderingStopWatch = new Stopwatch();
        private static long _renderingCounter = 0;
        private static long _lostResumeDetectedTicks = 0; /* Debounce for lost-resume watchdog */
        private static long _lastPaintCounter = 0;        /* Paint stall detection */
        private static long _paintStallDetectedTicks = 0;  /* When we first noticed the stall */
        private static bool _paintStallWarningEmitted = false;
        private static void CompositionTarget_Rendering(object sender, object e)
        {
#if WINDOWS
            GHWinUIGamepad.OnFrame(Stopwatch.GetTimestamp());
#elif ANDROID
            GHAndroidGamepad.OnFrame(Stopwatch.GetTimestamp());
#elif IOS
            GHiOSGamepad.OnFrame(Stopwatch.GetTimestamp());
#endif
            long counter = Interlocked.Increment(ref _renderingCounter);
            if (counter == long.MaxValue)
            {
                Interlocked.Exchange(ref _renderingCounter, 0L);
                counter = 0;
            }

            FrameTimeProfiler.BeginFrame(counter);
            GHPresentFeedback.Sync();
#if WINDOWS
            /* RenderingTime has its own epoch; only its cadence is used. The vsync comes from DWM,
               whose query is not part of the callback's lateness. */
            long timelineCallbackStart = 0;
            if (GHFrameTimeline.IsEnabled)
            {
                long callbackStart = Stopwatch.GetTimestamp();
                long renderingTimeTicks;
                if (TryGetRenderingTimeTicks(e, out renderingTimeTicks))
                {
                    timelineCallbackStart = callbackStart;
                    PresentFeedbackWindows.CaptureFrame(GHFrameTimeline.TimeSpanTicksToTicks(renderingTimeTicks));
                }
            }
            long timelineFrameId = GHFrameTimeline.BeginTick(timelineCallbackStart);
#else
            long timelineFrameId = GHFrameTimeline.BeginTick();
#endif
            GHPresentFeedback.TickBegin(timelineFrameId);
            GHPacingDecision pacing = GHPacingDecision.NotSet;
            bool auxiliaryCanvas = false;
            GHGame ghGame = CurrentGHGame;
            try
            {
                /* --- Resume watchdog (runs only while parked or suspended) --- */
                bool parked = ghGame?.IsWaitingForResume ?? false;
                if (parked || IsSuspended)
                {
                    RefreshPlatformAppActive(); /* Only polled in these rare states, so no per-frame cost */
                    if (IsSuspended && PlatformAppActive)
                    {
                        /* Frames are arriving and the platform says we are active, yet we
                         * still think we are asleep: the resume event was lost.
                         * Debounced by LostResumeDetectTimeoutMs. */
                        long nowTicks = DateTime.UtcNow.Ticks;
                        long prev = Interlocked.CompareExchange(ref _lostResumeDetectedTicks, nowTicks, 0);
                        if (prev != 0 && (nowTicks - prev) / TimeSpan.TicksPerMillisecond
                                         > GHConstants.LostResumeDetectTimeoutMs)
                        {
                            Interlocked.Exchange(ref _lostResumeDetectedTicks, 0);
                            MaybeWriteGHLog("CompositionTarget_Rendering: Lost resume detected; forcing HandleResume",
                                            true, GHConstants.SentryGnollHackGeneralCategoryName);
                            /* This runs inside a platform display-link callback, so an
                             * escaping exception would take down the app rather than
                             * merely leave it frozen. */
                            try
                            {
                                HandleResume(false);
                            }
                            catch (Exception ex)
                            {
                                MaybeWriteGHLog("CompositionTarget_Rendering: Forced HandleResume failed: " + ex.Message,
                                                true, GHConstants.SentryGnollHackGeneralCategoryName);
                            }
                        }
                    }
                    else
                    {
                        Interlocked.Exchange(ref _lostResumeDetectedTicks, 0);
                    }
                    /* Note: the park itself is never broken from here. Unparking is
                     * event-driven (OnFocus / iOS OnActivated) and, as a last resort,
                     * time-based inside the park loop itself, which requires the app to
                     * be verifiably foreground-active for ParkAutoResumeTimeoutMs. Doing
                     * it here would unpark while the app is merely inactive (a
                     * notification banner or the app-switcher preview still renders
                     * frames), which would restore - and thereby consume - the save file
                     * right before the app is backgrounded. */
                }

                if (!UsePlatformRenderLoop || IsSuspended)
                {
                    pacing = IsSuspended ? GHPacingDecision.Suspended : GHPacingDecision.PlatformLoopOff;
                    return;
                }
#if WINDOWS && GNH_MAUI
                // WORKAROUND(WA-WINUI-0007): WriteableBitmap updates pile up shared surfaces while the display is off
                if (GHConstants.PauseGameRenderingWhenUnseen && EnvironmentStateWindows.IsDisplayOff)
                {
                    pacing = GHPacingDecision.Suspended;
                    return;
                }
#endif

                GamePage curGamePage = CurrentGamePage;
                if (curGamePage == null)
                {
                    pacing = GHPacingDecision.NoGamePage;
                    return;
                }
                if (ghGame == null)
                {
                    pacing = GHPacingDecision.NoGame;
                    return;
                }

#if WINDOWS
                ScreenResolutionItem curRes = CurrentScreenResolution;
                if (curRes == null)
                {
                    pacing = GHPacingDecision.NoResolution;
                    return;
                }
                int screenRefreshRate = (int)curRes.RefreshRate;
#else
                int screenRefreshRate = RoundedReconciledRefreshRate;
#endif
                int mapRefreshSetting = curGamePage.MapRefreshRate;
                CanvasTypes canvasType = curGamePage.GetActiveCanvas();
                FrameTimeProfiler.TrackCanvasType(canvasType == CanvasTypes.MainCanvas);
                int refreshRate;
                switch (canvasType)
                {
                    case CanvasTypes.MainCanvas:
                        refreshRate = UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting, screenRefreshRate);
                        break;
                    case CanvasTypes.MenuCanvas:
                    case CanvasTypes.CommandCanvas:
                    case CanvasTypes.TextCanvas:
                        refreshRate = UIUtils.GetAuxiliaryCanvasAnimationFrequency(mapRefreshSetting, screenRefreshRate);
                        break;
                    default:
                        refreshRate = 60;
                        break;
                }
                auxiliaryCanvas = canvasType != CanvasTypes.MainCanvas;
                GHFrameTimeline.StampTarget(refreshRate, screenRefreshRate);

                /* --- Paint stall diagnostic (no recovery action) ---
                 * Only meaningful while the map canvas is the active canvas and frames are
                 * actually expected: the main canvas paint handler deliberately returns
                 * early while a menu, text window, the command page or the loading screen
                 * is up, which would otherwise look like a stall. */
                if (canvasType == CanvasTypes.MainCanvas && curGamePage.IsMainCanvasPaintExpected)
                {
                    long curPaintCount = curGamePage.MainFPSCounterValue;
                    if (curPaintCount != Interlocked.Exchange(ref _lastPaintCounter, curPaintCount))
                    {
                        _paintStallWarningEmitted = false;
                        Interlocked.Exchange(ref _paintStallDetectedTicks, 0);
                    }
                    else if (!parked)
                    {
                        long now = DateTime.UtcNow.Ticks;
                        long prev = Interlocked.CompareExchange(ref _paintStallDetectedTicks, now, 0);
                        if (prev != 0 && !_paintStallWarningEmitted
                            && (now - prev) / TimeSpan.TicksPerMillisecond > GHConstants.PaintStallWarningMs)
                        {
                            _paintStallWarningEmitted = true;
                            MaybeWriteGHLog("CompositionTarget_Rendering: Paint stall detected"
                                + " (IsSuspended=" + IsSuspended
                                + ", IsResizing=" + curGamePage.IsResizing
                                + ", RefreshScreen=" + curGamePage.RefreshScreen
                                + ", PlatformAppActive=" + PlatformAppActive + ")",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                }
                else
                {
                    _paintStallWarningEmitted = false;
                    Interlocked.Exchange(ref _paintStallDetectedTicks, 0);
                    Interlocked.Exchange(ref _lastPaintCounter, curGamePage.MainFPSCounterValue);
                }

                if (!_renderingStopWatch.IsRunning)
                {
                    _renderingStopWatch.Restart();
                }
                else
                {
                    _renderingStopWatch.Stop();
                    long ticks = _renderingStopWatch.ElapsedTicks;
                    _renderingStopWatch.Restart();
                    long ticksPerSecond = Stopwatch.Frequency;
                    long framesPerSecond = refreshRate; /* Always greater than zero */
                    long ticksPerFrame = ticksPerSecond / framesPerSecond;
                    if (ticks > ticksPerFrame)
                    {
                        pacing = screenRefreshRate > refreshRate ? GHPacingDecision.RenderedCatchUp : GHPacingDecision.Rendered;
                        curGamePage.RenderCanvasByCanvasType(canvasType);
                        return;
                    }
                }

                if (screenRefreshRate <= refreshRate)
                {
                    pacing = GHPacingDecision.Rendered;
                    curGamePage.RenderCanvasByCanvasType(canvasType);
                }
                else
                {
                    int divisor = screenRefreshRate / refreshRate;
                    if (divisor <= 0)
                        divisor = 1;
                    if (divisor == 1 || counter % divisor == 0)
                    {
                        int mod = screenRefreshRate % refreshRate;
                        if (mod > 0)
                        {
                            int num = screenRefreshRate / mod;
                            if ((counter / divisor) % num == 0)
                            {
                                pacing = GHPacingDecision.SkippedModulo;
#if GNH_AVALONIA
                                // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
                                if (curGamePage.PresentCanvasByCanvasType(canvasType) && canvasType == CanvasTypes.MainCanvas)
                                    GHFrameTimeline.StampRepresented();
#endif
                                return;
                            }
                        }
                        pacing = GHPacingDecision.Rendered;
                        curGamePage.RenderCanvasByCanvasType(canvasType);
                    }
                    else
                    {
                        pacing = GHPacingDecision.SkippedDivisor;
#if GNH_AVALONIA
                        // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
                        if (curGamePage.PresentCanvasByCanvasType(canvasType) && canvasType == CanvasTypes.MainCanvas)
                            GHFrameTimeline.StampRepresented();
#endif
                    }
                }
            }
            finally
            {
                FrameTimeProfiler.EndFrame();
                GHPacingDecision finalPacing = auxiliaryCanvas ? GHPacingDecision.AuxiliaryCanvas : pacing;
                GHFrameTimeline.EndTick(finalPacing);
                GHPresentFeedback.TickEnd(timelineFrameId, finalPacing);
            }
        }

        public static void StopRenderingStopwatch()
        {
            if (_renderingStopWatch.IsRunning)
                _renderingStopWatch.Stop();
        }

        public static void StopPlatformRenderLoop()
        {
#if WINDOWS
#if ENABLE_RAW_RENDERING
            if (_windowsRenderSubscription == 2)
                RenderingSubscriptionWindows.Unsubscribe();
#endif
            if (_windowsRenderSubscription == 1)
                Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= CompositionTarget_Rendering;
            _windowsRenderSubscription = 0;
#elif ANDROID
            //if (_platformAnimator != null)
            //{
            //    _platformAnimator.Pause();
            //    _platformAnimator.Update -= CompositionTarget_Rendering;
            //    _platformAnimator = null;
            //}
            if (_platformTicker != null)
            {
                _platformTicker.Stop();
                _platformTicker = null;
            }
#elif IOS
            if (_platformTicker != null)
            {
                _platformTicker.Stop();
                _platformTicker = null;
            }
#elif GNH_AVALONIA
            Interlocked.Exchange(ref _avaloniaLoopActive, 0);
            GnollHackM.GHAvaloniaFrameLoop.Stop();
#endif
        }

#if GNH_MAUI && ENABLE_RUNTIME_EFFECTS
        private static string _skslLightning = @"
            uniform float time;      // 0 → 1 animation progress
            uniform float tileSize;  // tile size in pixels

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0, 0.0));
                float c = hash(i + float2(0.0, 1.0));
                float d = hash(i + float2(1.0, 1.0));

                float2 u = f * f * (3.0 - 2.0 * f);

                return mix(a, b, u.x) +
                       (c - a) * u.y * (1.0 - u.x) +
                       (d - b) * u.x * u.y;
            }

            half4 main(float2 fragCoord)
            {
                // fragCoord is now local to the effect rect
                // convert to tile-scaled coordinates
                float2 dir = fragCoord / tileSize;

                float dist = length(dir);

                float progress = time;

                // expanding radius (in tiles)
                float radius = progress * 1.5;

                // lightning shock ring
                float ring = smoothstep(radius, radius - 0.15, dist);

                // lightning filament distortion
                float angle = atan(dir.y, dir.x);
                float flicker = noise(float2(angle * 6.0, time * 10.0));
                float spikes = step(0.7, flicker);

                float lightning = ring * spikes;

                // central flash
                float core = smoothstep(0.4, 0.0, dist) * (1.0 - progress);

                float intensity = lightning + core;

                // fade out
                intensity *= (1.0 - progress);

                float3 color = mix(
                    float3(0.2, 0.6, 1.0),
                    float3(1.0, 1.0, 1.0),
                    intensity
                );

                return half4(color * intensity, intensity);
            }
            ";

        private static string _skslFlameHit = @"
            uniform float tileSize;
            uniform float time;

            float hash(float2 p)
            {
                return fract(sin(dot(p, float2(127.1,311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;

                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p);

                return v;
            }

            half4 main(float2 fragCoord)
            {
                // fragCoord is now local to the effect center
                float2 p = fragCoord / tileSize;

                float dist = length(p);

                float t = time * 2.5;

                // flame turbulence
                float n = fbm(p * 4.0 + float2(0.0, -t * 3.0));

                // compact radial falloff
                float falloff = smoothstep(0.7, 0.0, dist);
                float intensity = 1.0;
                float flame = n * falloff * intensity;

                float r = flame * 3.0;
                float g = flame * 1.6;
                float b = flame * 0.4;

                float alpha = flame;

                return half4(r, g, b, alpha);
            }
            ";

        private static string _skslFreezeHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local effect coordinates: (0,0) = impact center
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding frost ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Angular ice shards
                float angle = atan(p.y, p.x);
                float shards = abs(sin(angle * 12.0 + noise(p * 3.0 + time * 5.0) * 2.0));
                shards = pow(shards, 6.0);
                shards *= ring;

                // Central frost core
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);

                // Frost texture
                float frostNoise = noise(p * 5.0 + time * 3.0) * 0.4;
                frostNoise *= smoothstep(0.8, 0.0, dist) * (1.0 - progress);

                float intensity = 1.0;
                float frost = (shards + core) * intensity + frostNoise;

                // Fade out over time
                frost *= (1.0 - progress);

                // Icy color palette
                float3 color = mix(
                    float3(0.6, 0.85, 1.0),   // ice blue
                    float3(1.0, 1.0, 1.0),    // frost white
                    frost
                );

                return half4(color * frost, frost);
            }
            ";

        private static string _skslMagicHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local tile-space coordinates
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding energy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Arcane swirling sparks
                float angle = atan(p.y, p.x);
                float swirl = sin(angle * 6.0 + time * 10.0);
                swirl = abs(swirl);
                swirl = pow(swirl, 4.0);
                swirl *= ring;

                // Flickering small sparks
                float sparkNoise = noise(p * 6.0 + time * 8.0);
                float sparks = step(0.82, sparkNoise) * (1.0 - progress);
                sparks *= smoothstep(0.9, 0.0, dist);

                // Core pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);
                float intensity = 1.0;
                float energy = (swirl + sparks + core) * intensity;
                energy *= (1.0 - progress);

                // Arcane color palette
                float3 color = mix(
                    float3(0.4, 0.2, 1.0),  // deep arcane
                    float3(0.8, 0.6, 1.0),  // magical glow
                    energy
                );

                return half4(color * energy, energy);
            }
            ";

        private static string _skslStunHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local tile-space coordinates
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding energy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Arcane swirling sparks
                float angle = atan(p.y, p.x);
                float swirl = sin(angle * 6.0 + time * 10.0);
                swirl = abs(swirl);
                swirl = pow(swirl, 4.0);
                swirl *= ring;

                // Flickering small sparks
                float sparkNoise = noise(p * 6.0 + time * 8.0);
                float sparks = step(0.82, sparkNoise) * (1.0 - progress);
                sparks *= smoothstep(0.9, 0.0, dist);

                // Core pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);
                float intensity = 1.0;
                float energy = (swirl + sparks + core) * intensity;
                energy *= (1.0 - progress);

                // Arcane color palette
                float3 color = mix(
                    float3(0.4, 0.2, 1.0),  // deep arcane
                    float3(0.8, 0.6, 1.0),  // magical glow
                    energy
                );

                return half4(color * energy, energy);
            }
            ";

        private static string _skslDeathMagic = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local coordinates (0,0) = impact center
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding shadowy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Wispy necrotic tendrils
                float angle = atan(p.y, p.x);
                float tendril = sin(angle * 10.0 + time * 8.0);
                tendril = abs(tendril);
                tendril = pow(tendril, 5.0);
                tendril *= ring;

                // Core necrotic pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);

                // Fading wisps noise
                float wisps = noise(p * 6.0 + time * 4.0) * 0.4;
                wisps *= smoothstep(0.8, 0.0, dist) * (1.0 - progress);

                float intensity = 1.0;
                float deathEnergy = (tendril + core + wisps) * intensity;
                deathEnergy *= (1.0 - progress);

                // Dark death color palette (green-purple-black)
                float3 color = mix(
                    float3(0.3, 0.0, 0.4),   // deep purple
                    float3(0.6, 1.0, 0.4),   // sickly green
                    deathEnergy
                );

                return half4(color * deathEnergy, deathEnergy);
            }
            ";

        public static SKRuntimeEffect LightningEffect = null;
        public static SKRuntimeEffect FlameHitEffect = null;
        public static SKRuntimeEffect FreezeHitEffect = null;
        public static SKRuntimeEffect MagicHitEffect = null;
        public static SKRuntimeEffect StunHitEffect = null;
        public static SKRuntimeEffect DeathMagicEffect = null;

        private static int _runtimeEffectsInited = 0;
        public static bool RuntimeEffectsInited { get { return Interlocked.CompareExchange(ref _runtimeEffectsInited, 0, 0) != 0; } set { Interlocked.Exchange(ref _runtimeEffectsInited, value ? 1 : 0); } }

        public static void InitRuntimeEffects()
        {
            if (GHConstants.EnableExperimentalFeatures && Interlocked.Exchange(ref _runtimeEffectsInited, 1) == 0)
            {
                try
                {
                    string error;
                    LightningEffect = SKRuntimeEffect.CreateShader(_skslLightning, out error);
                    FlameHitEffect = SKRuntimeEffect.CreateShader(_skslFlameHit, out error);
                    FreezeHitEffect = SKRuntimeEffect.CreateShader(_skslFreezeHit, out error);
                    MagicHitEffect = SKRuntimeEffect.CreateShader(_skslMagicHit, out error);
                    StunHitEffect = SKRuntimeEffect.CreateShader(_skslStunHit, out error);
                    DeathMagicEffect = SKRuntimeEffect.CreateShader(_skslDeathMagic, out error);
                }
                catch (Exception ex)
                {
                    RuntimeEffectsInited = false; /* Change back to false in the case of error */
                    Debug.WriteLine(ex);
                }
            }
        }
#endif
    }

    public class MapRefreshRateItem
    {
        public string DisplayName = "";
        public readonly bool IsDefault = false;
        public int Value = -1; /* frames per second; -1 for the Default item */
        public readonly int EffectiveFps; /* frames per second, also for the Default item */
        public MapRefreshRateItem(string displayName, bool isDefault, int value, int effectiveFps)
        {
            DisplayName = displayName;
            IsDefault = isDefault;
            Value = value;
            EffectiveFps = effectiveFps;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class AnimationSpeedItem
    {
        public readonly string DisplayName;
        public readonly GHAnimationSpeed Value;
        public AnimationSpeedItem(string displayName, GHAnimationSpeed value)
        {
            DisplayName = displayName;
            Value = value;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

#if ANDROID
    public class ChoreographerFrameTicker : Java.Lang.Object, Choreographer.IFrameCallback
    {
        private Action<long> _onFrame = null;
        private bool _running;

        public void Start(Action<long> onFrame)
        {
            if (_running)
                return;

            _running = true;
            _onFrame = onFrame;
            Choreographer.Instance?.PostFrameCallback(this);
        }

        public void Stop()
        {
            _running = false;
            Choreographer.Instance?.RemoveFrameCallback(this);
        }

        public void DoFrame(long frameTimeNanos)
        {
            if (!_running)
                return;

            _onFrame?.Invoke(frameTimeNanos);

            // Queue next frame
            Choreographer.Instance?.PostFrameCallback(this);
        }
    }
#endif

#if IOS
    public class DisplayLinkTicker
    {
        private CADisplayLink _displayLink = null;
        private Action<double> _onFrame = null;
        private double _lastTimestamp;
        private int _clockAnchorCounter = 0;

        public void Start(Action<double> onFrame)
        {
            _onFrame = onFrame;
            _lastTimestamp = 0;

            _displayLink = CADisplayLink.Create(() =>
            {
                if (_lastTimestamp == 0)
                {
                    _lastTimestamp = _displayLink.Timestamp;
                }

                var deltaTime = _displayLink.Timestamp - _lastTimestamp;
                _lastTimestamp = _displayLink.Timestamp;

                if (GHFrameTimeline.IsEnabled)
                {
                    /* Display link times are CACurrentMediaTime seconds; re-anchored about once a second */
                    if ((_clockAnchorCounter++ & 63) == 0 || !GHFrameTimeline.HasClockAnchor)
                    {
                        long before = Stopwatch.GetTimestamp();
                        double mediaTime = CAAnimation.CurrentMediaTime();
                        long after = Stopwatch.GetTimestamp();
                        GHFrameTimeline.UpdatePlatformClockAnchor((long)Math.Round(mediaTime * 1e9), before + (after - before) / 2);
                    }
                    GHFrameTimeline.SetPendingPlatformFrame(
                        GHFrameTimeline.PlatformNanosToTicks((long)Math.Round(_displayLink.Timestamp * 1e9)),
                        GHFrameTimeline.PlatformNanosToTicks((long)Math.Round(_displayLink.TargetTimestamp * 1e9)),
                        0);
                }

                _onFrame?.Invoke(deltaTime); // delta in seconds
            });

            _displayLink?.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Default);
        }

        public void Stop()
        {
            _displayLink?.Invalidate();
            _displayLink?.Dispose();
            _displayLink = null;
        }

        public double GetRefreshRateHz()
        {
            double duration = _displayLink?.Duration ?? 0.0;
            return duration <= 0.0 ? 60.0 : 1.0 / duration;
        }
    }
#endif
}
