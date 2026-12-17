using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using SkiaSharp.Views.Maui.Controls.Hosting;
using System.Runtime.Intrinsics.Arm;
using GnollHackX;
using SkiaSharp;

#if ANDROID
using AndroidX.Activity;
using Android.App;
using AndroidX.Fragment.App;
using Microsoft.Maui.Platform;
using Android.OS;
using Android.Views;
using Android.Content;
using static Android.Provider.CalendarContract;
using Microsoft.Maui.Controls.PlatformConfiguration;
using AndroidX.Core.App;
using Android.Content.PM;

#endif

#if IOS
using GnollHackM.Platforms.iOS;
using UIKit;
#endif

#if WINDOWS
using GnollHackM.Platforms.Windows;
using Microsoft.Maui.Platform;
using Microsoft.UI.Windowing;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using System.Text;
using System.Reflection.Emit;
using System.Reflection.Metadata;
#endif

#if SENTRY && !GNH_AVALONIA
using Sentry.Maui;
#endif

#if GNH_AVALONIA
using Avalonia.Controls.Maui.LifecycleEvents;
using SkiaSharp.Views.Maui.Controls;
#endif

namespace GnollHackM;

public static class MauiProgram
{
    // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
    public static MauiApp CreateMauiApp()
	{
#if GNH_AVALONIA
        /* GHApp's static initializers read DeviceDisplay, DeviceInfo and AppInfo */
        GHAvaloniaEssentials.InstallEarly();
#if LINUX
        GHCefEngine.Decide();
#endif
        GHAvaloniaHandlerMappings.Register();
        GHAvaloniaWebView.Register();
        GHAvaloniaSteamKeyboard.Register();
        GHAvaloniaGamepadScroll.Register();
#endif
        GHApp.TryReadSecrets();
#if !ANDROID && !IOS
        GHApp.PreferencesLoadFailure = GHFilePreferences.LastLoadFailure;
#endif
#if WINDOWS
        GHApp.PreferencesInstallFailure = GHWinUIEssentials.InstallFailure;
#endif
#if GNH_AVALONIA && (LINUX || MACOS || WINDOWS_AVALONIA) && SENTRY
        GHAvaloniaSentry.Init();
#endif
#if SENTRY && WINDOWS
        // WORKAROUND(WA-SENTRY-0007): Sentry.Maui invokes the UseSentry options callback twice
        /* Once, here: Sentry.Maui invokes the UseSentry options callback twice */
        WindowsSentryNative.Init();
#endif
        GHApp.Edge2Edge = Microsoft.Maui.Storage.Preferences.Get("Edge2Edge", false);

        var builder = MauiApp.CreateBuilder();
        GHStartupTimeline.Current.Mark(GHStartupMilestone.MauiBuilder);
#if WINDOWS
        GHWinUIEssentials.Register(builder);
#endif
		builder
			.UseMauiApp<App>()
            .UseSkiaSharp()
#if GNH_AVALONIA
            .UseAvaloniaApp()
            .UseAvaloniaEssentials()
            .UseAvaloniaSkiaSharp()
#endif
            .ConfigureMauiHandlers((handlers) => {
                handlers.AddHandler(typeof(CustomLabel), typeof(AutoSizeSKCanvasViewHandler));
#if GNH_AVALONIA
                handlers.AddHandler<SKTouchGLView, GHAvaloniaGLViewHandler>();
                handlers.AddHandler<SKCanvasView, GHAvaloniaCanvasViewHandler>();
#if LINUX
                if (GHCefEngine.IsSelected)
                    handlers.AddHandler<Microsoft.Maui.Controls.WebView>(services => GHCefEngine.CreateWebViewHandler());
#endif
#endif
#if ANDROID
                handlers.AddHandler(typeof(Button), typeof(NoFocusButtonHandler));
                // WORKAROUND(WA-MAUI-0014): Fill-aligned ScrollView measures at the full constraint on Android
                handlers.AddHandler(typeof(ConsistentScrollView), typeof(ConsistentScrollViewHandler));
                handlers.AddHandler<MapSurfaceGLView, AndroidSKGLViewSurfaceHandler>();
#endif
#if IOS
                handlers.AddHandler(typeof(Shell), typeof(CustomShellRenderer));
                // WORKAROUND(WA-MAUI-0002): Button title crossfades when its text changes on iOS
                handlers.AddHandler<Button, NotAnimatedButtonHandler>();
                handlers.AddHandler<MetalGLView, GnollHackM.Platforms.iOS.iOSSKGLViewMetalHandler>();
                // WORKAROUND(WA-MAUI-0007): Focused input is not kept visible when the page shrinks above the keyboard
                handlers.AddHandler<ScrollView, FocusKeepingScrollViewHandler>();
#endif
#if WINDOWS
                // WORKAROUND(WA-MAUI-0037): Border is five native elements and a composition clip on Windows
                handlers.AddHandler<CustomBorder, CustomBorderHandler>();
                handlers.AddHandler<SKTouchGLView, WindowsSKGLViewHandler>();
                handlers.AddHandler<SKTouchCanvasView, WindowsSKCanvasViewHandler>();
                // WORKAROUND(WA-SKIASHARP-0013): SKXamlCanvas takes the display scale only in its Loaded event
                handlers.AddHandler<SkiaSharp.Views.Maui.Controls.SKCanvasView, WindowsPlainSKCanvasViewHandler>();
#endif
            })

#if SENTRY && !WINDOWS && !GNH_AVALONIA
            .MarkStartupMilestoneOnInitialize(GHStartupMilestone.SentryInit)
            .UseSentry(options => {
                // The DSN is the only required setting.
                options.Dsn = GHApp.CurrentUserSecrets?.DefaultSentryDNS ?? "";
                /* Sentry .NET passes both on to sentry-java and sentry-cocoa, so native events match */
                string release = GHSentryRelease.Get();
                if (release != null)
                    options.Release = release;
                options.Environment = GHSentryRelease.GetEnvironment();

#if DEBUG
                // Debug messages go to stdout through Console.WriteLine, so this stays
                // out of shipped builds.
                options.Debug = true;

                // Set TracesSampleRate to 1.0 to capture 100% of transactions for performance monitoring.
                // We recommend adjusting this value in production.
                options.TracesSampleRate = 1.0;
#endif

                // Other Sentry options can be set here.
                options.CaptureFailedRequests = false;
#if ANDROID || IOS
                /* Sentry's Android and iOS integrations sync the scope to their native SDKs themselves. The scope
                    is the only channel by which the crash-context snapshot from UpdateSentryCrashContextScope
                    reaches a native signal-handler crash. */
#if ANDROID
                /* On Android 12+, the next launch after a native crash sends the system tombstone,
                    merged with the NDK event, adding all thread stacks and the system's crash record. */
                options.Native.TombstoneEnabled = true;
#endif

                options.SetBeforeSend(@event =>
                {
                    if (@event == null)
                        return null;

                    var exception = @event.Exception;

#if ANDROID
                    // WORKAROUND(WA-MAUI-0016): Framework teardown raises ObjectDisposedException on Android
                    ObjectDisposedException frameworkDisposal = FrameworkObjectDisposedFilter.FindFrameworkTeardownDisposal(exception);
                    if (frameworkDisposal != null)
                    {
                        SentrySdk.CaptureMessage(FrameworkObjectDisposedFilter.Describe(frameworkDisposal),
                            scope => scope.SetExtra("ObjectDisposedException", frameworkDisposal.ToString()), SentryLevel.Warning);
                        return null;
                    }
#endif
#if IOS
                    // WORKAROUND(WA-MAUI-0019): Re-entrant window activation throws "already (de)activated"
                    /* Capture MAUI's "already activated"/"already deactivated"
                     * InvalidOperationException as a warning rather than an error.
                     * If this fires, MAUI's window state machine threw and skipped
                     * our ios.SceneOnActivated / ios.SceneOnResignActivation handler. */
                    if (exception is InvalidOperationException invOp && invOp.Message != null &&
                        (invOp.Message.Contains("already activated") ||
                         invOp.Message.Contains("already deactivated")))
                    {
                        SentrySdk.CaptureMessage($"Handled InvalidOperationException: {invOp.Message}", SentryLevel.Warning);
                        return null;
                    }
                    if (@event.SentryExceptions != null)
                    {
                        foreach (var ex in @event.SentryExceptions)
                        {
                            if (ex != null && ex.Type == nameof(InvalidOperationException) &&
                                ex.Value != null &&
                                (ex.Value.Contains("already activated") ||
                                 ex.Value.Contains("already deactivated")))
                            {
                                SentrySdk.CaptureMessage($"Handled InvalidOperationException: {ex.Value}", SentryLevel.Warning);
                                return null;
                            }
                        }
                    }
#endif

                    GHSentryEventFallback.Apply(@event);
                    return @event;
                });
#endif
            })
            .MarkStartupMilestoneOnInitialize(GHStartupMilestone.SentryDone)
#endif
#if SENTRY && WINDOWS
            // Add this section anywhere on the builder:
            .UseSentry(options =>
            {
                // The DSN is the only required setting.
                options.Dsn = WindowsSentryNative.Dsn ?? "";
                options.Release = WindowsSentryNative.Release;
                options.Environment = WindowsSentryNative.Environment;
                options.DefaultTags["ansi_code_page"] = GHWindowsCodePage.AnsiCodePage.ToString(System.Globalization.CultureInfo.InvariantCulture);
                options.DefaultTags["system_code_page"] = GHWindowsCodePage.SystemAnsiCodePage.ToString(System.Globalization.CultureInfo.InvariantCulture);
                // WORKAROUND(WA-SENTRY-0013): Sentry .NET 7 makes the native scope-sync and crashed-last-run options internal
                if (WindowsSentryNative.NativeInitialized)
                    GHSentryOptionsInternals.TrySetNativeHooks(options, new GHSentryNativeScopeObserver(), () => WindowsSentryNative.CrashedLastRun);

#if DEBUG
                // Debug messages go to stdout through Console.WriteLine, so this stays
                // out of shipped builds.
                options.Debug = true;

                // Set TracesSampleRate to 1.0 to capture 100% of transactions for performance monitoring.
                // We recommend adjusting this value in production.
                options.TracesSampleRate = 1.0;
#endif

                // Other Sentry options can be set here.
                options.CaptureFailedRequests = false;

                options.SetBeforeSend(@event =>
                {
                    if (@event == null)
                        return null;

                    var exception = @event.Exception;

                    // WORKAROUND(WA-MAUI-0019): Re-entrant window activation throws "already (de)activated"
                    if (exception is InvalidOperationException ioe && ioe.Message != null &&
                        (ioe.Message.Contains("already deactivated") 
                        || ioe.Message.Contains("already activated")))
                    {
                        CaptureHandledActivationException(ioe.Message);
                        return null;
                    }
                    if (@event.SentryExceptions != null)
                    {
                        foreach (var ex in @event.SentryExceptions)
                        {
                            if (ex != null && ex.Type == nameof(InvalidOperationException) &&
                                ex.Value != null &&
                                (ex.Value.Contains("already deactivated") ||
                                    ex.Value.Contains("already activated")))
                            {
                                CaptureHandledActivationException(ex.Value);
                                return null;
                            }
                        }
                    }

                    GHSentryEventFallback.Apply(@event);
                    ProcessMemoryWindows.AddToEvent(@event);
                    NativeLibraryPreflightWindows.AddToEvent(@event);

                    return @event;
                });
            })
#endif

#if WINDOWS
            .ConfigureLifecycleEvents(events =>
            {
                // Make sure to add "using Microsoft.Maui.LifecycleEvents;" in the top of the file 
                events.AddWindows(windowsLifecycleBuilder =>
                {
                    //windowsLifecycleBuilder.OnPlatformMessage((window, e) => 
                    //{
                    //    switch(e.MessageId)
                    //    {
                    //        case 0x0112: /* WM_SYSCOMMAND */
                    //            {
                    //                switch (e.WParam)
                    //                {
                    //                    case 0xF100:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("MenuKey Pressed!");
                    //                        return;
                    //                    case 0xF020:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("Minimizing!");
                    //                        break;
                    //                    case 0xF120:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("Restoring!");
                    //                        GHApp.DoKeyboardFocus();
                    //                        break;
                    //                }

                    //            }
                    //            break;
                    //        case 0x0005: /* WM_SIZE */
                    //            {
                    //                switch (e.WParam)
                    //                {
                    //                    case 0:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("SIZE_RESTORED!");
                    //                        GHApp.DoKeyboardFocus();
                    //                        break;
                    //                    case 1:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("SIZE_MINIMIZED!");
                    //                        break;
                    //                    case 2:
                    //                        //GHApp.MaybeWriteLowLevelGHLog("SIZE_MAXIMIZED!");
                    //                        GHApp.DoKeyboardFocus();
                    //                        break;
                    //                }
                    //            }
                    //            break;
                    //    }
                    //});
                    windowsLifecycleBuilder.OnWindowCreated(window =>
                    {
                        GHApp.WindowsXamlWindow = window;
                        window.Closed += (s, e) =>
                        {
                            EnvironmentStateWindows.Stop();
                            /* The low-level keyboard hook runs on this thread, so it is released
                               before process exit stops the message loop */
                            KeyboardHook.Stop();
                            // WORKAROUND(WA-SENTRY-0014): Sentry .NET never ends a desktop session on exit
                            GHApp.EndSentrySession();
                            if (GHApp.WindowsApp != null)
                            {
                                GHApp.AddSentryBreadcrumb("Closed: WindowsApp.Exit, Windowed Mode: " + GHApp.WindowedMode, GHConstants.SentryGnollHackGeneralCategoryName);
                                GHApp.WindowsApp.Exit();
                                GHApp.WindowsApp = null;
                                Environment.Exit(0);
                            }
                            else
                            {
                                GHApp.AddSentryBreadcrumb("Closed: Environment.Exit, Windowed Mode: " + GHApp.WindowedMode, GHConstants.SentryGnollHackGeneralCategoryName);
                                Environment.Exit(0);
                            }
                        };
                        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
                        EnvironmentStateWindows.Start(window);
                        MainScreenPauseWindows.Start();
#if ENABLE_RAW_RENDERING
                        // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
                        GHApp.StartRawRenderingLivenessCheck();
#endif
#if SENTRY
                        ProcessMemoryWindows.SetMainWindowHandle(handle);
#endif
                        var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(handle);
                        //var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);
                        KeyboardHook.Start();

                        var appWindow = window.AppWindow;
                        appWindow.Closing += (s, e) =>
                        {
                            try
                            {
                                var curGamePage = GHApp.CurrentGamePage;
                                bool winFocus = GHApp.WindowFocused;
                                if (curGamePage != null && winFocus)
                                {
                                    GHApp.AddSentryBreadcrumb("AppWindow.Closing: Executing GenericButton_Clicked, Windowed Mode: " + GHApp.WindowedMode, GHConstants.SentryGnollHackGeneralCategoryName);
                                    e.Cancel = true;
                                    MainThread.InvokeOnMainThreadAsync(async () =>
                                    {
                                        try
                                        {
                                            Page topPage = GHApp.PageFromTopOfModalNavigationStack();
                                            if (topPage is NamePage)
                                            {
                                                await ((NamePage)topPage).DoPressCancel();
                                            }
                                            else
                                            {
                                                await GHApp.PopAllModalPagesAboveGamePageAsync();
                                                curGamePage?.CloseMoreCommands();
                                                curGamePage?.PressCharForSaving();
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            Debug.WriteLine(ex.Message);
                                        }
                                    });
                                }
                                else
                                {
                                    GHApp.AddSentryBreadcrumb("AppWindow.Closing: Closing window, Windowed Mode: " + GHApp.WindowedMode, GHConstants.SentryGnollHackGeneralCategoryName);
                                    SavesOnAppExit.SaveModalPages();
                                    var curMainPage = GHApp.CurrentMainPage;
                                    if (curMainPage != null && winFocus)
                                    {
                                        e.Cancel = true;
                                        GHApp.SaveWindowPosition();
                                        MainThread.InvokeOnMainThreadAsync(async () =>
                                        {
                                            try
                                            {
                                                await curMainPage.CheckPendingOrPressOk();
                                            }
                                            catch (Exception ex)
                                            {
                                                Debug.WriteLine(ex.Message);
                                            }
                                        });
                                    }
                                    else
                                    {
                                        GHGame curGame = GHApp.CurrentGHGame;
                                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.StopAllGameSounds));
                                        GHApp.FmodService?.StopAllUISounds();
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex.Message);
                            }
                        };

                        bool fullScreen = !Preferences.Get("WindowedMode", false);
                        if (fullScreen)
                        {
                            window.AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
                            //window.ExtendsContentIntoTitleBar = false;
                            //switch (appWindow.Presenter)
                            //{
                            //    case Microsoft.UI.Windowing.OverlappedPresenter overlappedPresenter:
                            //        overlappedPresenter.SetBorderAndTitleBar(false, false);
                            //        overlappedPresenter.Maximize();
                            //        break;
                            //}
                        }
                        else
                        {
                            bool onSomeMonitor = false;
                            int sizeX = Preferences.Get("WindowedSizeX", 0);
                            int sizeY = Preferences.Get("WindowedSizeY", 0);
                            int sizeWidth = Preferences.Get("WindowedSizeWidth", 0);
                            int sizeHeight = Preferences.Get("WindowedSizeHeight", 0);
                            float sizeDisplayDensity = Preferences.Get("WindowedSizeDisplayDensity", 1.0f);
                            var monitors = GHMonitor.All;
                            if (monitors?.Count >= 1)
                            {
                                SKRect r1 = new SKRect(sizeX, sizeY, sizeX + sizeWidth, sizeY + sizeHeight);
                                foreach (var monitor in monitors)
                                {
                                    SKRect r2 = new SKRect(monitor.WorkingArea.X, monitor.WorkingArea.Y, monitor.WorkingArea.X + monitor.WorkingArea.Width, monitor.WorkingArea.Y + monitor.WorkingArea.Height);
                                    if (r1.IntersectsWith(r2))
                                    {
                                        onSomeMonitor = true;
                                        break;
                                    }
                                }
                            }

                            Microsoft.UI.Windowing.DisplayArea displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(id, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);
                            if (sizeWidth > 0 && sizeHeight > 0 && onSomeMonitor)
                            {
                                float scale = GHApp.DisplayDensity / (sizeDisplayDensity <= 0 ? 1.0f : sizeDisplayDensity);
                                appWindow.MoveAndResize(new Windows.Graphics.RectInt32(sizeX, sizeY, (int)(sizeWidth * scale), (int)(sizeHeight * scale)));
                            }
                            else if (displayArea != null && displayArea.WorkArea.Width > 0 && displayArea.WorkArea.Height > 0)
                            {
                                var CenteredPosition = appWindow.Position;
                                CenteredPosition.X = ((displayArea.WorkArea.Width - appWindow.Size.Width) / 2);
                                CenteredPosition.Y = ((displayArea.WorkArea.Height - appWindow.Size.Height) / 2);
                                appWindow.Move(CenteredPosition);
                            }

                            bool sizeMaximized = Preferences.Get("WindowedSizeIsMaximized", false);
                            if(sizeMaximized)
                            {
                                switch (appWindow.Presenter)
                                {
                                    case Microsoft.UI.Windowing.OverlappedPresenter overlappedPresenter:
                                        overlappedPresenter.Maximize();
                                        break;
                                }
                            }

                            appWindow.Destroying += (sender, args) =>
                            {
                                GHApp.AddSentryBreadcrumb("AppWindow.Destroying: Windowed Mode: " + GHApp.WindowedMode, GHConstants.SentryGnollHackGeneralCategoryName);
                                KeyboardHook.Stop();
                                if (sender != null && GHApp.WindowedMode)
                                {
                                    bool isMaximized = false;
                                    var presenter = sender.Presenter as OverlappedPresenter;
                                    if (presenter != null)
                                    {
                                        if (presenter.State == OverlappedPresenterState.Maximized)
                                        {
                                            isMaximized = true;
                                        }
                                        GHApp.AddSentryBreadcrumb("AppWindow.Destroying: OverlappedPresenterState: " + presenter.State.ToString(), GHConstants.SentryGnollHackGeneralCategoryName);
                                    }
                                    try
                                    {
                                        Preferences.Set("WindowedSizeDisplayDensity", GHApp.DisplayDensity);
                                        Preferences.Set("WindowedSizeIsMaximized", isMaximized);
                                        if (!isMaximized)
                                        {
                                            Preferences.Set("WindowedSizeX", sender.Position.X);
                                            Preferences.Set("WindowedSizeY", sender.Position.Y);
                                            Preferences.Set("WindowedSizeWidth", sender.Size.Width);
                                            Preferences.Set("WindowedSizeHeight", sender.Size.Height);
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        GHApp.MaybeWriteLowLevelGHLog(ex.Message);
                                    }
                                }
                            };
                        }
                    });
                    windowsLifecycleBuilder.OnActivated( (window, args) =>
                    {
                        if (args == null)
                            return;

                        // For WinUI, use WindowActivationState
                        if (args.WindowActivationState == WindowActivationState.CodeActivated ||
                            args.WindowActivationState == WindowActivationState.PointerActivated)
                        {
                            // Focused
                            GHApp.WindowFocused = true;
                            GHApp.UnfocusedMuteMode = false;
                            KeyboardHook.SyncModifierState();
                            GHApp.MaybeWriteLowLevelGHLog("OnActivated: Window is focused. WindowActivationState: " + args.WindowActivationState.ToString() + ", Foreground: " + WindowFocusHelper.DescribeForeground(window) + ", Windowed Mode: " + GHApp.WindowedMode, true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                        else
                        {
                            // Not focused
                            GHApp.WindowFocused = false;
                            GHApp.UnfocusedMuteMode = true;
                            GHApp.MaybeWriteLowLevelGHLog("OnActivated: Window is not focused. WindowActivationState: " + args.WindowActivationState.ToString() + ", Foreground: " + WindowFocusHelper.DescribeForeground(window) + ", Windowed Mode: " + GHApp.WindowedMode, true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    });
                    windowsLifecycleBuilder.OnVisibilityChanged((window, args) =>
                    {
                        if (args != null)
                            EnvironmentStateWindows.OnVisibilityChanged(args.Visible);
                    });
                });
            })
#endif
#if GNH_AVALONIA
            .ConfigureLifecycleEvents(events =>
            {
                /* Raised before the window is shown and before it becomes MainWindow */
                events.AddWindows(avaloniaLifecycleBuilder =>
                    avaloniaLifecycleBuilder.OnWindowCreated(GHAvaloniaWindowHooks.OnWindowCreated));
            })
#endif
            .ConfigureLifecycleEvents(static lifecycleBuilder =>
            {
#if ANDROID
                lifecycleBuilder.AddAndroid(androidLifecycleBuilder =>
                {
                    androidLifecycleBuilder.OnCreate((activity, savedInstance) =>
                    {
                        if (activity is AndroidX.Activity.ComponentActivity componentActivity)
                        {
                            // WORKAROUND(WA-MAUI-0013): Modal pages on Android lose immersive mode and key handling
                            componentActivity.GetFragmentManager()?.RegisterFragmentLifecycleCallbacks(new MyFragmentLifecycleCallbacks((fragmentManager, fragment) =>
                            {
                                // Modals in MAUI in NET9 use DialogFragment
                                if (fragment is AndroidX.Fragment.App.DialogFragment dialogFragment)
                                {
                                    if(dialogFragment.IsAdded)
                                    {
                                        var window = dialogFragment.Dialog?.Window;
                                        if (window != null)
                                            ApplyDialogWindowSystemBars(window);
                                        var dialog = dialogFragment.Dialog;
                                        if (dialog != null)
                                        {
                                            /* Runs on every start and stop while the fragment is added; the removal keeps exactly one subscription */
                                            dialog.KeyPress -= AndroidDialogKeyPress;
                                            dialog.KeyPress += AndroidDialogKeyPress;
                                            /* Gamepad keys, joystick motion and touches of the dialog's window */
                                            if (dialog.Window != null)
                                                GHAndroidWindowCallback.Install(dialog.Window);
                                        }
                                    }
                                    else if (dialogFragment.IsRemoving)
                                    {
                                        if (dialogFragment.Dialog != null)
                                            dialogFragment.Dialog.KeyPress -= AndroidDialogKeyPress;
                                    }
                                }
                            }, (fragmentManager, fragment) =>
                            {
                                if (fragment is AndroidX.Fragment.App.DialogFragment dialogFragment && dialogFragment.Dialog?.Window is Android.Views.Window window)
                                    ApplyDialogWindowSystemBars(window);
                            }), false);
                        }
                    });
                    //androidLifecycleBuilder.OnPause((activity) =>
                    //{
                    //    _ = Task.Run(async () => await GHApp.SaveGameOnSleepAsync());
                    //});
                    //androidLifecycleBuilder.OnStop((activity) =>
                    //{
                    //    var intent = new Intent(Android.App.Application.Context, typeof(SaveGameService));
                    //    Android.App.Application.Context.StartService(intent);
                    //});
                    androidLifecycleBuilder.OnPause((activity) =>
                    {
                        try
                        {
                            GHApp.MaybeWriteGHLog("androidLifecycleBuilder: Paused 0", true, GHConstants.SentryGnollHackGeneralCategoryName);
                            GHGame game = GHApp.CurrentGHGame;
                            if (game != null && !game.PlayingReplay && (game.ActiveGamePage?.IsGameOn ?? false))
                            {
                                GHApp.MaybeWriteGHLog("androidLifecycleBuilder: Paused 1", true, GHConstants.SentryGnollHackGeneralCategoryName);
                                if (SaveGameService.IsSaving)
                                {
                                    GHApp.MaybeWriteGHLog("androidLifecycleBuilder: Was saving already", true, GHConstants.SentryGnollHackGeneralCategoryName);
                                }
                                else if (activity.IsFinishing || !activity.HasWindowFocus)
                                {
                                    GHApp.MaybeWriteGHLog("androidLifecycleBuilder: Paused 2", true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    var intent = new Intent(Android.App.Application.Context, typeof(SaveGameService));
                                    /* Captured here because OnPause always precedes the onStop that raises OnSleep, while OnStartCommand may run after it */
                                    intent.PutExtra(SaveGameService.ExtraSleepFmodSuspendBaseline, GHApp.SleepFmodSuspendCount);
                                    AndroidX.Core.Content.ContextCompat.StartForegroundService(Android.App.Application.Context, intent);
                                    /* After the start, which can throw; OnStartCommand runs later on this thread */
                                    GHApp.NoteBackgroundSaveServiceRequested();
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            GHApp.MaybeWriteGHLog(ex.Message);
                        }
                    });
                });
#endif
#if IOS
            lifecycleBuilder.AddiOS(ios =>
            {
                ios.SceneOnResignActivation((scene) =>
                {
                    GHApp.MaybeWriteGHLog("OnResignActivation: Start", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    GHGame game = GHApp.CurrentGHGame;
                    if (game != null && !game.PlayingReplay && (game.ActiveGamePage?.IsGameOn ?? false))
                    {
                        /* Capture the generation and clear CancelSaveGame on the main
                         * thread, before Task.Run, so they cannot race with a later
                         * didBecomeActive setting CancelSaveGame = true. */
                        int resignGeneration = GHApp.AppActivationGeneration;
                        GHApp.CancelSaveGame = false;

                        GHApp.MaybeWriteGHLog("OnResignActivation: Starting Background Task", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        IntPtr localTaskId = UIApplication.BackgroundTaskInvalid;
                        localTaskId = UIApplication.SharedApplication.BeginBackgroundTask("SaveGameTask", () =>
                        {
                            GHApp.MaybeWriteGHLog("OnResignActivation: Background Task Timeout", true, GHConstants.SentryGnollHackGeneralCategoryName);
                            GHApp.EndBackgroundTask(localTaskId);
                        });

                        Task.Run(async () =>
                        {
                            try
                            {
                                GHApp.MaybeWriteGHLog("OnResignActivation: Saving game", true, GHConstants.SentryGnollHackGeneralCategoryName);
                                await GHApp.SaveGameOnSleepAsync(resignGeneration);
                            }
                            catch (Exception ex)
                            {
                                GHApp.MaybeWriteGHLog("OnResignActivation: Save exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                            }
                            finally
                            {
                                GHApp.MaybeWriteGHLog("OnResignActivation: Save finished", true, GHConstants.SentryGnollHackGeneralCategoryName);
                                GHApp.EndBackgroundTask(localTaskId);
                            }
                        });
                    }
                });
                ios.SceneOnActivated((scene) =>
                {
                    GHApp.MaybeWriteGHLog("OnActivated: Start", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    GHApp.EnsureGameThreadResumed();
                    GHApp.CheckResumeSavedGame();
                });
            });
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("archristy.ttf", "ARChristy");
                fonts.AddFont("DejaVuSansMono.ttf", "DejaVuSansMono");
                fonts.AddFont("DejaVuSansMono-Bold.ttf", "DejaVuSansMonoBold");
                fonts.AddFont("DejaVuSansMono-BoldOblique.ttf", "DejaVuSansMonoBoldOblique");
                fonts.AddFont("DejaVuSansMono-Oblique.ttf", "DejaVuSansMonoOblique");
                fonts.AddFont("diablo_h.ttf", "Diablo");
                fonts.AddFont("endr.ttf", "Endor");
                fonts.AddFont("Immortal-Regular.ttf", "Immortal");
                fonts.AddFont("Lato-Regular.ttf", "LatoRegular");
                fonts.AddFont("Lato-Bold.ttf", "LatoBold");
                fonts.AddFont("shxi.ttf", "Xizor");
                fonts.AddFont("uwch.ttf", "Underwood");
            });
#if DEBUG
		builder.Logging.AddDebug();
#endif
#if GNH_AVALONIA
        /* UseAvaloniaEssentials and UseAvaloniaApp replaced Preferences and AppInfo */
        GHAvaloniaEssentials.InstallAfterBuilder();
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.Replace(builder.Services,
            Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Singleton<IFontRegistrar>(new GHAvaloniaFontRegistrar()));
#endif
#if WINDOWS
        /* Before Build: mappers snapshot their chained keys on first use */
        RenderSurfaceDiagnostics.Register();
#endif
#if IOS
        // WORKAROUND(WA-MAUI-0005): Done accessory leaves an empty band above the keyboard on iOS 27
        KeyboardDoneOverlay.Register();
#endif
        MauiApp app = builder.Build();
        GHStartupTimeline.Current.Mark(GHStartupMilestone.MauiAppBuilt);
#if SENTRY && WINDOWS
        ProcessMemoryWindows.Start();
        if (WindowsSentryNative.NativeInitialized)
        {
            WindowsSentryNative.SubscribeClose();
            GHSentryNative.StartOutboxUpload(WindowsSentryNative.Dsn);
            if (GHSentryOptionsInternals.Failure != null)
                SentrySdk.CaptureMessage("Sentry options internals unavailable: " + GHSentryOptionsInternals.Failure, SentryLevel.Warning);
        }
#endif
        return app;
	}

#if SENTRY && !WINDOWS && !GNH_AVALONIA
    /* Registers an initialize service that marks the milestone. MauiAppBuilder.Build runs the services in
       registration order, so the mark falls between its neighbors in the chain. */
    private static MauiAppBuilder MarkStartupMilestoneOnInitialize(this MauiAppBuilder builder,
        GHStartupMilestone milestone)
    {
        builder.Services.AddSingleton<IMauiInitializeService>(new StartupMilestoneService(milestone));
        return builder;
    }

    private sealed class StartupMilestoneService : IMauiInitializeService
    {
        private readonly GHStartupMilestone _milestone;

        public StartupMilestoneService(GHStartupMilestone milestone)
        {
            _milestone = milestone;
        }

        public void Initialize(IServiceProvider services)
        {
            GHStartupTimeline.Current.Mark(_milestone);
        }
    }
#endif

#if SENTRY && WINDOWS
    private static void CaptureHandledActivationException(string message)
    {
        SentrySdk.CaptureMessage($"Handled InvalidOperationException: {message}", scope =>
        {
            try
            {
                scope.SetExtra("Window Focused", GHApp.WindowFocused);
                scope.SetExtra("Platform App Active", GHApp.PlatformAppActive);
                scope.SetExtra("MAUI Window IsActivated", Microsoft.Maui.Controls.Application.Current?.Windows?.Count > 0 ? Microsoft.Maui.Controls.Application.Current.Windows[0].IsActivated.ToString() : "no window");
                scope.SetExtra("Foreground", WindowFocusHelper.DescribeForeground(GHApp.WindowsXamlWindow));
            }
            catch (Exception ex)
            {
                scope.SetExtra("Activation State Error", ex.Message);
            }
        }, SentryLevel.Warning);
    }
#endif

#if ANDROID
    // WORKAROUND(WA-MAUI-0013): Modal pages on Android lose the activity's immersive mode and key handling
    /* Before Dialog.show the window's insets controller is a pending one; Android 12 and later replay it before the window is added */
    private static void ApplyDialogWindowSystemBars(Android.Views.Window window)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
#pragma warning disable CA1416 // Supported on: 'android' 30.0 and later
            window!.SetDecorFitsSystemWindows(false);
            window!.InsetsController?.Hide(WindowInsets.Type.SystemBars());
            if (window!.InsetsController != null)
                window!.InsetsController.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
#pragma warning restore CA1416 // Supported on: 'android' 30.0 and later
        }
        else
        {
#pragma warning disable CS0618 // Type or member is obsolete
            SystemUiFlags systemUiVisibility = (SystemUiFlags)window!.DecorView.SystemUiVisibility;
            systemUiVisibility |= SystemUiFlags.HideNavigation;
            systemUiVisibility |= SystemUiFlags.Immersive;
            window!.DecorView.SystemUiVisibility = (StatusBarVisibility)systemUiVisibility;
#pragma warning restore CS0618 // Type or member is obsolete
        }

        if (GHApp.Edge2Edge)
        {
            MainActivity.ApplyEdgeToEdgeCutoutMode(window!);
            // WORKAROUND(WA-MAUI-0012): Insets padded despite SafeAreaEdges None
            AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(window!.DecorView, new BypassInsetsListener());
            window!.DecorView.RequestApplyInsets();
        }
    }

    // WORKAROUND(WA-MAUI-0013): Modal pages on Android lose the activity's immersive mode and key handling
    public static void AndroidDialogKeyPress(object sender, DialogKeyEventArgs e)
    {
        e.Handled = false;
        if (e.Event.Action == KeyEventActions.Down)
            e.Handled = PlatformService.HandleOnKeyDown(e.KeyCode, e.Event);
        else if (e.Event.Action == KeyEventActions.Up)
            e.Handled = PlatformService.HandleOnKeyUp(e.KeyCode, e.Event);
    }
#endif
}

#if ANDROID
// WORKAROUND(WA-MAUI-0013): Modal pages on Android lose the activity's immersive mode and key handling
public class MyFragmentLifecycleCallbacks(Action<AndroidX.Fragment.App.FragmentManager, AndroidX.Fragment.App.Fragment> fragmentCallback,
    Action<AndroidX.Fragment.App.FragmentManager, AndroidX.Fragment.App.Fragment> viewCreatedCallback = null) : AndroidX.Fragment.App.FragmentManager.FragmentLifecycleCallbacks
{
    public override void OnFragmentViewCreated(AndroidX.Fragment.App.FragmentManager fm, AndroidX.Fragment.App.Fragment f, Android.Views.View v, Android.OS.Bundle savedInstanceState)
    {
        viewCreatedCallback?.Invoke(fm, f);
        base.OnFragmentViewCreated(fm, f, v, savedInstanceState);
    }
    public override void OnFragmentStarted(AndroidX.Fragment.App.FragmentManager fm, AndroidX.Fragment.App.Fragment f)
    {
        fragmentCallback?.Invoke(fm, f);
        base.OnFragmentStarted(fm, f);
    }
    public override void OnFragmentStopped(AndroidX.Fragment.App.FragmentManager fm, AndroidX.Fragment.App.Fragment f)
    {
        fragmentCallback?.Invoke(fm, f);
        base.OnFragmentStopped(fm, f);
    }
}

// WORKAROUND(WA-MAUI-0012): WindowInsets padding is applied despite SafeAreaEdges None on Android 15
public class BypassInsetsListener : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
{
    public AndroidX.Core.View.WindowInsetsCompat OnApplyWindowInsets(Android.Views.View v, AndroidX.Core.View.WindowInsetsCompat insets)
    {
        v.SetPadding(0, 0, 0, 0);
        return AndroidX.Core.View.WindowInsetsCompat.Consumed ?? insets;
    }
}
#endif

#if WINDOWS
public class KeyboardHook
{
    private const int WH_KEYBOARD_LL = 13;

    private const int WM_KEYDOWN = 0x0100; // Key messages
    private const int WM_KEYUP = 0x0101; // Key messages
    private const int WM_SYSKEYDOWN = 0x0104; // ALT + Key messages
    private const int WM_SYSKEYUP = 0x0105; // ALT + Key messages    
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;

    private static LowLevelKeyboardProc _proc = HookCallback;
    private static IntPtr _hookID = IntPtr.Zero;

    public static void Start()
    {
        if (_hookID != IntPtr.Zero)
            return;
        _hookID = SetHook(_proc);
    }

    public static void Stop()
    {
        IntPtr hookId = Interlocked.Exchange(ref _hookID, IntPtr.Zero);
        if (hookId != IntPtr.Zero)
            UnhookWindowsHookEx(hookId);
    }

    private static IntPtr SetHook(LowLevelKeyboardProc proc)
    {
        using (Process curProcess = Process.GetCurrentProcess())
        using (ProcessModule curModule = curProcess.MainModule)
        {
            return SetWindowsHookEx(WH_KEYBOARD_LL, proc,
                GetModuleHandle(curModule.ModuleName), 0);
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private static bool _foregroundMismatchLogged = false;

    // WORKAROUND(WA-MAUI-0019): Re-entrant window activation throws "already activated" or "already deactivated"
    /* WindowFocused follows MAUI lifecycle events, which a re-entrant activation can skip; the foreground check does not depend on them */
    private static bool ShouldHandleKeys()
    {
        if (!GHApp.WindowFocused || !GHApp.IsKeyboardHookEnabled)
            return false;
        if (WindowFocusHelper.IsOwnProcessForeground())
        {
            _foregroundMismatchLogged = false;
            return true;
        }
        if (!_foregroundMismatchLogged)
        {
            _foregroundMismatchLogged = true;
            GHApp.MaybeWriteGHLog("KeyboardHook: WindowFocused is set but another process owns the foreground window; keys pass through", true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
        return false;
    }

    /* An exception escaping a low-level hook into user32 ends the process; the key then goes to the next hook */
    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            return HookCallbackUnguarded(nCode, wParam, lParam);
        }
        catch (Exception ex)
        {
            GHApp.ReportCaughtException(ex);
            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }
    }

    private static IntPtr HookCallbackUnguarded(int nCode, IntPtr wParam, IntPtr lParam)
    {
        //if (!GHApp.WindowFocused || !GHApp.IsKeyboardHookEnabled)
        //    return CallNextHookEx(_hookID, nCode, wParam, lParam);

        //No game on to send key strokes to
        //if (GHApp.CurrentGHGame == null)
        //    return CallNextHookEx(_hookID, nCode, wParam, lParam);

        GHApp.MaybeWriteLowLevelGHLog("HookCallback: " + nCode + ", " + wParam + ", " + lParam);
        if (nCode >= 0)
        {
            /* A key ends the controller's input, but not a modifier or a VK_GAMEPAD_* key; the hook must return quickly */
            if (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN)
            {
                int noteVkCode = Marshal.ReadInt32(lParam);
                bool isModifier = noteVkCode == 0x10 || noteVkCode == 0x11 || noteVkCode == 0x12 || (noteVkCode >= 0xA0 && noteVkCode <= 0xA5)
                    || noteVkCode == 0x5B || noteVkCode == 0x5C;
                bool isGamepadKey = noteVkCode >= 0xC3 && noteVkCode <= 0xDA;
                if (!isModifier && !isGamepadKey && ShouldHandleKeys())
                    GHWinUIGamepad.NoteKeyDown();
            }

            int vkCode = Marshal.ReadInt32(lParam);
            int scanCode = Marshal.ReadInt32(lParam, 4);
            int flags = Marshal.ReadInt32(lParam, 8);
            GHPhysicalKey physical = PhysicalKeyOf(vkCode, scanCode, flags);
            bool keypadShift = IsKeypadShift(vkCode, scanCode, flags);

            if (wParam == (IntPtr)WM_KEYUP)
            {
                GHApp.MaybeWriteLowLevelGHLog("HookCallback: WM_KEYUP");
                if (keypadShift)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Keypad Shift Up");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsShiftVk(vkCode))
                {
                    GHApp.ShiftDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Shift Up");
                }
                else if (IsCtrlVk(vkCode))
                {
                    GHApp.CtrlDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Control Up");
                }
                else if (IsAltVk(vkCode))
                {
                    GHApp.AltDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Alt Up");
                }
                else if (IsWindowsVk(vkCode))
                {
                    GHApp.WindowsKeyDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Windows Key Up");
                    if (!ShouldHandleKeys())
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    NotifyPhysicalKey(physical, false, vkCode, scanCode);
                    if (GHApp.DisableWindowsKey)
                        return 1;
                    else
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                //else if (vkCode == 0x73)
                //{
                //    GHApp.MaybeWriteLowLevelGHLog("HookCallback: F4 Up");
                //}

                if (ShouldHandleKeys() && NotifyPhysicalKey(physical, false, vkCode, scanCode))
                    return 1;
            }
            else if (wParam == (IntPtr)WM_KEYDOWN)
            {
                GHApp.MaybeWriteLowLevelGHLog("HookCallback: WM_KEYDOWN");
                if (keypadShift)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Keypad Shift Down");
                }
                else if (IsShiftVk(vkCode))
                {
                    GHApp.ShiftDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Shift Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                }
                else if (IsCtrlVk(vkCode))
                {
                    GHApp.CtrlDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Control Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                }
                else if (IsAltVk(vkCode))
                {
                    GHApp.AltDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Alt Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                }
                //else if (vkCode == 0x73)
                //{
                //    GHApp.MaybeWriteLowLevelGHLog("HookCallback: F4 Down");
                //}
                else if (IsWindowsVk(vkCode))
                {
                    GHApp.WindowsKeyDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Windows Key Down");
                    if (!ShouldHandleKeys())
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    NotifyPhysicalKey(physical, true, vkCode, scanCode);
                    if (GHApp.DisableWindowsKey)
                        return 1;
                    else
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else
                {
                    if (!ShouldHandleKeys())
                    {
                        GHApp.MaybeWriteLowLevelGHLog("HookCallback: !ShouldHandleKeys()");
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    }

                    if (!GHApp.DisableWindowsKey && GHApp.WindowsKeyDown)
                    {
                        GHApp.MaybeWriteLowLevelGHLog("HookCallback: !GHApp.DisableWindowsKey && GHApp.WindowsKeyDown");
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    }

                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Send Keypress: " + vkCode);
                    _isDeadKeyDown = null;
                    bool handled = NotifyPhysicalKey(physical, true, vkCode, scanCode) || RouteKeyDown(vkCode, scanCode, flags, physical);
                    return FinishKeyDown(handled, nCode, wParam, lParam);
                }
            }
            else if (wParam == (IntPtr)WM_SYSKEYUP)
            {
                GHApp.MaybeWriteLowLevelGHLog("HookCallback: WM_SYSKEYUP");
                GHApp.WindowsKeyDown = false;
                if (keypadShift)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Keypad Shift Up");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsShiftVk(vkCode))
                {
                    GHApp.ShiftDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Shift Up");
                    NotifyModifierKey(physical, false, vkCode, scanCode);
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsCtrlVk(vkCode))
                {
                    GHApp.CtrlDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Control Up");
                    NotifyModifierKey(physical, false, vkCode, scanCode);
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsAltVk(vkCode))
                {
                    /* Continues as other keys, so that releasing Alt alone does not activate the window menu */
                    GHApp.AltDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Alt Up");
                    NotifyModifierKey(physical, false, vkCode, scanCode);
                }
                else if (IsWindowsVk(vkCode))
                {
                    GHApp.WindowsKeyDown = false;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Sys Windows Key Up");
                    if (!ShouldHandleKeys())
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    NotifyPhysicalKey(physical, false, vkCode, scanCode);
                    if (GHApp.DisableWindowsKey)
                        return 1;
                    else
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                //else if (vkCode == 0x73)
                //{
                //    GHApp.MaybeWriteLowLevelGHLog("HookCallback: F4 Syskey Up");
                //}

                if (!ShouldHandleKeys())
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                else if (!IsAltVk(vkCode) && NotifyPhysicalKey(physical, false, vkCode, scanCode))
                    return 1;
                else if (vkCode == 0x09)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Tab Up");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (GHApp.CtrlDown)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Up with Ctrl (AltGr)");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (!GHApp.DisableWindowsKey && GHApp.WindowsKeyDown)
                {
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else
                    return 1;
            }
            else if (wParam == (IntPtr)WM_SYSKEYDOWN)
            {
                GHApp.MaybeWriteLowLevelGHLog("HookCallback: WM_SYSKEYDOWN, vkCode=" + vkCode);
                if (keypadShift)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Keypad Shift Down");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsShiftVk(vkCode))
                {
                    GHApp.ShiftDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Shift Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsCtrlVk(vkCode))
                {
                    GHApp.CtrlDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Control Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsAltVk(vkCode))
                {
                    GHApp.AltDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Syskey Alt Down");
                    NotifyModifierKey(physical, true, vkCode, scanCode);
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (IsWindowsVk(vkCode))
                {
                    GHApp.WindowsKeyDown = true;
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Sys Windows Key Down");
                    if (!ShouldHandleKeys())
                        return CallNextHookEx(_hookID, nCode, wParam, lParam);
                    NotifyPhysicalKey(physical, true, vkCode, scanCode);
                    if (GHApp.DisableWindowsKey)
                        return 1;
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (!ShouldHandleKeys())
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                else if (vkCode == 0x09)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: Tab Syskey Down");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (vkCode == 0x73)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: F4 Syskey Down");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }
                else if (!GHApp.DisableWindowsKey && GHApp.WindowsKeyDown)
                {
                    GHApp.MaybeWriteLowLevelGHLog("HookCallback: SyskeyDown, but WindowsKey is down");
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                _isDeadKeyDown = null;
                bool handled = NotifyPhysicalKey(physical, true, vkCode, scanCode);
                if (!handled)
                {
                    /* F10 alone arrives as a system key, and so may AltGr, which is Ctrl and Alt, such as $ on a Finnish
                       keyboard */
                    handled = GHApp.CtrlDown || (!GHApp.AltDown && (flags & LLKHF_ALTDOWN) == 0)
                        ? RouteKeyDown(vkCode, scanCode, flags, physical)
                        : RouteAltKeyDown(vkCode, scanCode, flags, physical);
                }
                return FinishKeyDown(handled, nCode, wParam, lParam);
            }
        }
        return CallNextHookEx(_hookID, nCode, wParam, lParam);
    }

    private const int LLKHF_EXTENDED = 0x01;
    private const int LLKHF_INJECTED = 0x10;
    private const int LLKHF_ALTDOWN = 0x20;
    private const int VK_PACKET = 0xE7;

    private static bool IsShiftVk(int vkCode)
    {
        return vkCode == VK_SHIFT || vkCode == 0xA0 || vkCode == 0xA1;
    }

    private static bool IsCtrlVk(int vkCode)
    {
        return vkCode == VK_CONTROL || vkCode == 0xA2 || vkCode == 0xA3;
    }

    private static bool IsAltVk(int vkCode)
    {
        return vkCode == 0x12 || vkCode == 0xA4 || vkCode == 0xA5;
    }

    private static bool IsWindowsVk(int vkCode)
    {
        return vkCode == 0x5B || vkCode == 0x5C;
    }

    /* The key's position from its scan code and extended flag; none for a character injected as VK_PACKET, whose
       scan code is the character */
    private static GHPhysicalKey PhysicalKeyOf(int vkCode, int scanCode, int flags)
    {
        if (vkCode == VK_PACKET)
            return GHPhysicalKey.None;
        return GHPhysicalKeys.FromWindowsScanCode(scanCode, (flags & LLKHF_EXTENDED) != 0);
    }

    /* Sets CtrlDown, AltDown and ShiftDown from the keyboard, as the hook misses the releases of keys the system
       takes, such as after Ctrl+Alt+Delete or Win+L */
    public static void SyncModifierState()
    {
        GHApp.ShiftDown = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
        GHApp.CtrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
        GHApp.AltDown = (GetAsyncKeyState(0x12) & 0x8000) != 0;
    }

    /* SCANCODE_SIMULATED of kbd.h */
    private const int SimulatedScanCode = 0x200;

    /* The Shift that Windows releases and presses around a keypad key typed with Shift while Num Lock is on, which has
       a simulated scan code, or the extended left Shift of some keyboards; it is not a press or release of Shift */
    private static bool IsKeypadShift(int vkCode, int scanCode, int flags)
    {
        return IsShiftVk(vkCode) && ((scanCode & SimulatedScanCode) != 0 || (scanCode == 0x2A && (flags & LLKHF_EXTENDED) != 0));
    }

    /* Shows a key press or release to a page that listens to physical keys, with the text the press types;
       returns whether the page consumed it */
    private static bool NotifyPhysicalKey(GHPhysicalKey physical, bool isDown, int vkCode, int scanCode)
    {
        if (physical == GHPhysicalKey.None || !GHApp.IsPhysicalKeyListenerOnTop)
            return false;
        if (isDown)
            GHApp.CapsLockOn = (GetKeyState(0x14) & 1) != 0;
        /* After a dead key the text is not the key's own */
        string text = isDown && !_deadKeyPending ? CharacterOf((uint)vkCode, (uint)scanCode, GHApp.ShiftDown, GHApp.CtrlDown, GHApp.AltDown, true) : null;
        return GHApp.SendPhysicalKey(physical, isDown, text);
    }

    /* Modifier keys are shown to a listening page but never consumed */
    private static void NotifyModifierKey(GHPhysicalKey physical, bool isDown, int vkCode, int scanCode)
    {
        if (ShouldHandleKeys())
            NotifyPhysicalKey(physical, isDown, vkCode, scanCode);
    }

    /* The special key pages get for a key that has a name, by its virtual key: function keys, navigation, the
       keypad and Escape, Enter, Space and Tab; None for character keys and Print Screen. A keypad key with Num Lock
       off is the navigation key it types; its identity still names the keypad key. */
    private static GHSpecialKey NamedSpecialKeyOf(int vkCode, int flags)
    {
        if (vkCode >= 0x60 && vkCode <= 0x69)
            return GHSpecialKey.NumberPad0 + (vkCode - 0x60);
        if (vkCode == 0x0C) /* VK_CLEAR: keypad 5 with Num Lock off */
            return GHSpecialKey.NumberPad5;
        if (vkCode >= 0x70 && vkCode <= 0x7B)
            return GHSpecialKey.F1 + (vkCode - 0x70);
        if (vkCode >= 0x7C && vkCode <= 0x87)
            return GHSpecialKey.F13 + (vkCode - 0x7C);

        switch (vkCode)
        {
            case 0x20:
                return GHSpecialKey.Space;
            case 0x21:
                return GHSpecialKey.PageUp;
            case 0x22:
                return GHSpecialKey.PageDown;
            case 0x23:
                return GHSpecialKey.End;
            case 0x24:
                return GHSpecialKey.Home;
            case 0x25:
                return GHSpecialKey.Left;
            case 0x26:
                return GHSpecialKey.Up;
            case 0x27:
                return GHSpecialKey.Right;
            case 0x28:
                return GHSpecialKey.Down;
            case 0x1B:
                return GHSpecialKey.Escape;
            case 0x0D:
                return (flags & LLKHF_EXTENDED) != 0 ? GHSpecialKey.NumberPadEnter : GHSpecialKey.Enter;
            case 0x09:
                return GHSpecialKey.Tab;
            case 0x6B:
                return GHSpecialKey.Add;
            case 0x6D:
                return GHSpecialKey.Subtract;
            case 0x6E:
                return GHSpecialKey.Decimal;
            case 0x2D:
                return GHSpecialKey.Insert;
            case 0x2E:
                return GHSpecialKey.Delete;
            case 0x13:
                return GHSpecialKey.Pause;
            case 0x91:
                return GHSpecialKey.ScrollLock;
            case 0x5D:
                return GHSpecialKey.ContextMenu;
            default:
                return GHSpecialKey.None;
        }
    }

    /* The identity of a key with a name: the keypad or other named key at its position, whatever Num Lock says,
       else the key the virtual key names. An injected key is taken by its virtual key. */
    private static GHKeyIdentity NamedKeyIdentity(GHSpecialKey spkey, GHPhysicalKey physical, int flags, bool shift, bool ctrl, bool alt)
    {
        if ((flags & LLKHF_INJECTED) == 0 && GHKeyIdentity.NamedKeyOf(physical) != GHNamedKey.None)
            return GHKeyIdentity.From(physical, null, shift, ctrl, alt);
        return GHApp.KeyIdentityOfSpecialKey(spkey, ctrl, alt, shift, (flags & LLKHF_INJECTED) == 0 ? physical : GHPhysicalKey.None);
    }

    private static bool IsPassThroughSpecialKey(GHSpecialKey spkey)
    {
        return spkey == GHSpecialKey.Space || spkey == GHSpecialKey.Escape || spkey == GHSpecialKey.Enter || spkey == GHSpecialKey.Tab;
    }

    /* The special key of a character key sent with Alt or Ctrl: A-Z, main-row digits, + , - . and the key left of
       1; the keypad's * and /; None otherwise */
    private static GHSpecialKey CharacterSpecialKeyOf(int vkCode, int scanCode)
    {
        if (vkCode >= 0x41 && vkCode <= 0x5A)
            return GHSpecialKey.A + (vkCode - 0x41);
        if (vkCode >= 0x30 && vkCode <= 0x39)
            return GHSpecialKey.Number0 + (vkCode - 0x30);
        switch (vkCode)
        {
            case 0xBB:
                return GHSpecialKey.Plus;
            case 0xBC:
                return GHSpecialKey.Comma;
            case 0xBD:
                return GHSpecialKey.Minus;
            case 0xBE:
                return GHSpecialKey.Period;
            case 0x6A:
                return GHSpecialKey.Multiply;
            case 0x6F:
                return GHSpecialKey.Divide;
            default:
                return scanCode == 0x29 ? GHSpecialKey.Backquote : GHSpecialKey.None;
        }
    }

    /* A key press without Alt; also AltGr where it arrives as WM_KEYDOWN. Returns whether a page handled it. */
    private static bool RouteKeyDown(int vkCode, int scanCode, int flags, GHPhysicalKey physical)
    {
        bool shift = GHApp.ShiftDown;
        bool ctrl = GHApp.CtrlDown;
        bool alt = GHApp.AltDown;

        GHSpecialKey spkey = NamedSpecialKeyOf(vkCode, flags);
        if (spkey != GHSpecialKey.None)
            return GHApp.SendSpecialKeyPress(spkey, ctrl, alt, shift, NamedKeyIdentity(spkey, physical, flags, shift, ctrl, alt));

        // Translate virtual key to actual character
        string character = TextOfKeyDown(vkCode, scanCode);
        if (!string.IsNullOrEmpty(character) && character.Length > 0)
        {
            int key = character[0];
            GHKeyIdentity charIdentity = ctrl && !alt ? KeyUnderModifiers(vkCode, scanCode, physical, shift, true, false)
                : default(GHKeyIdentity);
            if (charIdentity.IsEmpty)
                charIdentity = GHKeyIdentity.From(physical, character, shift, ctrl, alt);
            else if (key >= 0x1B && key < 0x20 && charIdentity.ClassicByte != key)
                key = charIdentity.CodePoint; /* Windows gives these codes to the keys of [ \ ] on every layout */
            /* An AltGr character goes to the pages without Ctrl and Alt, as its identity does */
            bool altGr = GHKeyIdentity.IsAltGr(charIdentity, ctrl, alt);
            bool handled = GHApp.SendKeyPress(key, ctrl && !altGr, alt && !altGr, charIdentity);
            GHApp.MaybeWriteLowLevelGHLog("HookCallback: Send Keypress Default: '" + character + "', Handled: " + handled);
            return handled;
        }

        if (ctrl)
        {
            /* Ctrl with a key that types nothing, such as a digit or most symbols: the character the key types
               without Ctrl; with Alt too, no text, so that the identity keeps Ctrl and Alt */
            GHKeyIdentity identity = alt ? GHKeyIdentity.From(physical, null, shift, true, true)
                : KeyUnderModifiers(vkCode, scanCode, physical, shift, true, false);
            if (identity.IsEmpty)
                return false;
            GHSpecialKey charKey = CharacterSpecialKeyOf(vkCode, scanCode);
            if (charKey != GHSpecialKey.None)
                return GHApp.SendSpecialKeyPress(charKey, true, alt, shift, identity);
            if (identity.CodePoint > 0)
                return GHApp.SendKeyPress(identity.CodePoint, true, alt, identity);
        }
        return false;
    }

    /* A key press with Alt and without Ctrl. Character keys are named as the Key Bindings screen names them. Returns
       whether a page handled it. */
    private static bool RouteAltKeyDown(int vkCode, int scanCode, int flags, GHPhysicalKey physical)
    {
        bool isShiftDown = GHApp.ShiftDown;
        GHKeyIdentity charIdentity = KeyUnderModifiers(vkCode, scanCode, physical, isShiftDown, false, true);
        if (charIdentity.IsEmpty)
            _isDeadKeyDown = true;

        /* Scan code 0x29 is the key left of 1 on every PC layout; unhandled, it continues as before */
        if (scanCode == 0x29 && GHApp.SendSpecialKeyPress(GHSpecialKey.Backquote, false, true, isShiftDown, charIdentity))
            return true;

        GHSpecialKey spkey = NamedSpecialKeyOf(vkCode, flags);
        if (spkey != GHSpecialKey.None && !IsPassThroughSpecialKey(spkey))
            return GHApp.SendSpecialKeyPress(spkey, false, true, isShiftDown, NamedKeyIdentity(spkey, physical, flags, isShiftDown, false, true));

        spkey = CharacterSpecialKeyOf(vkCode, scanCode);
        if (spkey != GHSpecialKey.None && spkey != GHSpecialKey.Backquote)
            return GHApp.SendSpecialKeyPress(spkey, false, true, isShiftDown, charIdentity);

        if (charIdentity.CodePoint > 0)
        {
            bool handled = GHApp.SendKeyPress(charIdentity.CodePoint, false, true, charIdentity);
            GHApp.MaybeWriteLowLevelGHLog("HookCallback: Send Keypress SysKeyDown Fallback: " + charIdentity + ", Handled: " + handled);
            return handled;
        }
        return false;
    }

    /* Whether the window has got a dead key that the keyboard keeps for the next character. Hook thread only. */
    private static bool _deadKeyPending = false;

    /* Whether the key press being routed is a dead key; null while it is not known to type anything */
    private static bool? _isDeadKeyDown = null;

    /* The text of a key press under the hook's modifiers and Caps Lock, composed with a dead key before it. When the two
       do not combine, Windows gives the accent and the character, and the text is the character alone. The window may
       have got the dead key later than the hook, so the accent is also known by not being a letter. */
    private static string TextOfKeyDown(int vkCode, int scanCode)
    {
        bool isDead;
        string text = CharacterOf((uint)vkCode, (uint)scanCode, GHApp.ShiftDown, GHApp.CtrlDown, GHApp.AltDown, true, out isDead);
        if (text.Length > 1 && !char.IsSurrogate(text[0]) && (_deadKeyPending || !char.IsLetterOrDigit(text[0])))
            text = text.Substring(text.Length - 1);
        if (isDead || text.Length > 0)
            _isDeadKeyDown = isDead;
        return text;
    }

    /* The hook's result for a routed key press. A key a page took does not reach the window, so a dead key before it is
       dropped here; the keyboard would compose it with every later key. A key passed on takes the dead key with it. */
    private static IntPtr FinishKeyDown(bool handled, int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (handled)
        {
            DropDeadKey();
            return 1;
        }
        if (_isDeadKeyDown.HasValue)
            _deadKeyPending = _isDeadKeyDown.Value;
        return CallNextHookEx(_hookID, nCode, wParam, lParam);
    }

    /* Clears the keyboard's dead key, if any: a space takes it. Runs for every key a page took, since the window may hold
       a dead key the hook did not see as one. */
    private static void DropDeadKey()
    {
        _deadKeyPending = false;
        byte[] keyboardState = new byte[256];
        StringBuilder sb = new StringBuilder(10);
        IntPtr keyboardLayout = GetKeyboardLayout(0);
        int i;
        for (i = 0; i < 4 && ToUnicodeEx(0x20, 0x39, keyboardState, sb, sb.Capacity, 0, keyboardLayout) < 0; i++)
            sb.Clear();
    }

    /* The identity of a character key with Ctrl or Alt, by the live layout, as the Key Bindings screen names it; by what
       the key types when there is no layout or no physical key */
    private static GHKeyIdentity KeyUnderModifiers(int vkCode, int scanCode, GHPhysicalKey physical, bool shift, bool ctrl, bool alt)
    {
        DropDeadKey(); /* the layout reader would compose it too */
        GHKeyboardLayout layout = GHPhysicalKeys.IsAlphanumericBlock(physical) ? GHKeyboardLayout.Reader?.ReadCurrentLayout() : null;
        if (layout != null)
            return layout.KeyUnderModifiers(physical, shift, ctrl, alt);
        return GHKeyIdentity.From(physical, CharacterOf((uint)vkCode, (uint)scanCode, shift, false, false, false), shift, ctrl, alt);
    }

    private static string CharacterOf(uint vkCode, uint scanCode, bool shift, bool ctrl, bool alt, bool capsLock)
    {
        bool isDead;
        return CharacterOf(vkCode, scanCode, shift, ctrl, alt, capsLock, out isDead);
    }

    /* The text a key types under the given modifiers and layout, with the current Caps Lock when capsLock is set;
       empty for a dead key or a key that types nothing. Leaves the keyboard's dead-key state unchanged. */
    private static string CharacterOf(uint vkCode, uint scanCode, bool shift, bool ctrl, bool alt, bool capsLock, out bool isDead)
    {
        byte[] keyboardState = new byte[256];
        if (shift)
            keyboardState[VK_SHIFT] = 0x80;
        if (ctrl)
            keyboardState[VK_CONTROL] = 0x80;
        if (alt)
            keyboardState[0x12] = 0x80;
        if (capsLock && (GetKeyState(0x14) & 1) != 0)
            keyboardState[0x14] = 0x01; /* Caps Lock toggled */

        StringBuilder sb = new StringBuilder(10);
        IntPtr keyboardLayout = GetKeyboardLayout(0);
        int result = ToUnicodeEx(vkCode, scanCode, keyboardState, sb, sb.Capacity, 0x4, keyboardLayout);
        isDead = result < 0;
        return result > 0 ? sb.ToString(0, Math.Min(result, sb.Length)) : "";
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode,
        byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff,
        int cchBuff, uint wFlags, IntPtr dwhkl);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);

}
#endif

#if ANDROID
/* The manifest entry for this service, including its type, is generated from this attribute */
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeDataSync)]
public class SaveGameService : Service
{
    public const string ExtraSleepFmodSuspendBaseline = "SleepFmodSuspendBaseline";

    public override IBinder OnBind(Intent intent)
    {
        return null;
    }

    public override void OnCreate()
    {
        base.OnCreate();
    }


    private static int _isSaving = 0;
    public static bool IsSaving { get { return Interlocked.CompareExchange(ref _isSaving, 0, 0) != 0; } set { Interlocked.Exchange(ref _isSaving, value ? 1 : 0); } }

    public override StartCommandResult OnStartCommand(Intent intent, StartCommandFlags flags, int startId)
    {
        try
        {
            // Create a foreground service notification (required on Android 8+)
            var notification = new Notification.Builder(this, GHConstants.SAVE_GAME_NOTIFICATION_CHANNEL_ID)
                .SetContentTitle("Saving Game")
                .SetContentText("Please wait while your progress is saved.")
                .SetSmallIcon(Android.Resource.Drawable.IcMenuSave)
                .SetOngoing(true)
                .Build();

            StartForeground(1, notification);

            // Should come after StartForeground if takes time
            GHApp.MaybeWriteGHLog("SaveGameService: OnStartCommand, StartId=" + startId, true, GHConstants.SentryGnollHackGeneralCategoryName);

            if (Interlocked.CompareExchange(ref _isSaving, 1, 0) == 1) /* Sets IsSaving to true if it was false; if it was already true, stops this foreground service; effectively should never go here, since if IsSaving is true, a new foreground service should not be started */
            {
                StopForeground(StopForegroundFlags.Remove);
                StopSelf(startId);
                GHApp.MaybeWriteGHLog("SaveGameService: Was saving already, StartId=" + startId, true, GHConstants.SentryGnollHackGeneralCategoryName);
                return StartCommandResult.NotSticky;
            }

            //IsSaving = true;

            /* Capture the activation generation and clear CancelSaveGame here, on the main
             * thread, before Task.Run: if the app is reactivated before the queued save
             * body starts running, SaveGameOnSleepAsync skips the save instead of parking
             * the game thread with nobody left to unpark it. */
            int resignGeneration = GHApp.AppActivationGeneration;
            GHApp.CancelSaveGame = false;
            int sleepFmodSuspendBaseline = intent != null
                ? intent.GetIntExtra(ExtraSleepFmodSuspendBaseline, GHApp.SleepFmodSuspendCount)
                : GHApp.SleepFmodSuspendCount;
            GHApp.NoteBackgroundSaveServiceStarted();

            // Do your save operation
            Task.Run(async () =>
            {
                try
                {
                    GHApp.MaybeWriteGHLog("SaveGameService: Saving game, StartId=" + startId, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    await GHApp.SaveGameOnSleepAsync(resignGeneration);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("SaveGameService: StartId=" + startId + ", Exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                finally
                {
                    /* IsSaving stays set until the wait ends, so a re-pause cannot start a second service whose foreground state StopForeground below would remove */
                    try
                    {
                        string fmodSuspendResult = await GHApp.WaitForSleepFmodSuspendAsync(sleepFmodSuspendBaseline, resignGeneration, GHConstants.SaveServiceFmodSuspendWaitTimeoutMs);
                        GHApp.MaybeWriteGHLog("SaveGameService: " + fmodSuspendResult + ", StartId=" + startId, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    }
                    catch (Exception ex)
                    {
                        GHApp.MaybeWriteGHLog("SaveGameService: FMOD suspend wait failed, StartId=" + startId + ", Exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    }
                    IsSaving = false;
                    StopForeground(StopForegroundFlags.Remove);
                    StopSelf(startId);
                    GHApp.MaybeWriteGHLog("SaveGameService: Saving finished, StartId=" + startId, true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
            });
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog(ex.Message);
        }

        return StartCommandResult.NotSticky;
    }
}
#endif
