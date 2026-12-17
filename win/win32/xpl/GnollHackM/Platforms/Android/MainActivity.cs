using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Runtime;
using Android.Views;
using GnollHackX;

namespace GnollHackM;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public class MainActivity : MauiAppCompatActivity
{
    public static Activity CurrentMainActivity = null;
    public static bool DefaultShowNavigationBar = false;
    public static AssetManager StaticAssets;

    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        CurrentMainActivity = this;
        Platform.Init(this, savedInstanceState);
        IsHardKeyboardConnected = Resources?.Configuration?.HardKeyboardHidden == HardKeyboardHidden.No ? true : false;
        AndroidStartupInput.TagInputDevices(IsHardKeyboardConnected);
        AppUtils.InitializeGC();

        bool edge2edge = GHApp.Edge2Edge; // Microsoft.Maui.Storage.Preferences.Get("Edge2Edge", false);
        if (edge2edge && Window != null)
        {
            ApplyEdgeToEdgeCutoutMode(Window);
            // WORKAROUND(WA-MAUI-0012): WindowInsets padding is applied despite SafeAreaEdges None on Android 15
            // ANDROID 15 / .NET MAUI BUG WORKAROUND:
            // MAUI forcefully applies WindowInsets padding to the root view on Android 15+, ignoring SafeAreaEdges="None".
            // We intercept the insets at the DecorView level to force 0 padding.
            AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(Window.DecorView, new BypassInsetsListener());
            Window.DecorView.RequestApplyInsets();
        }
        else
        {
            // Reapply legacy fullscreen flag if edge-to-edge is not requested,
            // restoring the original behavior where the notch area is letterboxed.
            Window?.AddFlags(WindowManagerFlags.Fullscreen);
        }

        if (DefaultShowNavigationBar) 
            ShowOsNavigationBar();
        else
            HideOsNavigationBar();

        CreateSaveGameNotificationChannel();

#if SENTRY
        // WORKAROUND(WA-SENTRY-0010): Sentry's Android ANR events omit the ApplicationExitInfo description
        AndroidExitInfoReporter.StartReporting(this);
        AndroidAnrCalibration.MaybeSchedule(Intent);
#endif
        try
        {
            Android.Views.View decorView = Window?.DecorView;
            if (decorView != null)
                decorView.ViewTreeObserver?.AddOnPreDrawListener(new FirstDrawListener(decorView));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("FirstDrawListener: " + ex.Message);
        }
        GHStartupTimeline.Current.Mark(GHStartupMilestone.Activity);
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
            GHStartupTimeline.Current.Mark(GHStartupMilestone.Focused);
    }

    // WORKAROUND(WA-MAUI-0016): Framework teardown raises ObjectDisposedException on Android
    protected override void OnDestroy()
    {
        try
        {
            base.OnDestroy();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            ObjectDisposedException frameworkDisposal = FrameworkObjectDisposedFilter.FindFrameworkTeardownDisposal(ex);
            if (frameworkDisposal != null)
            {
                SentrySdk.CaptureMessage(FrameworkObjectDisposedFilter.Describe(frameworkDisposal) + " (MainActivity.OnDestroy)",
                    scope => scope.SetExtra("ObjectDisposedException", frameworkDisposal.ToString()), SentryLevel.Warning);
            }
            else
            {
                SentrySdk.CaptureException(ex);
            }
        }
    }

    private void CreateSaveGameNotificationChannel()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            try
            {
                var channel = new NotificationChannel(
                    GHConstants.SAVE_GAME_NOTIFICATION_CHANNEL_ID,
                    "Game Save Progress",
                    NotificationImportance.Default)
                {
                    Description = "Used while saving your game data."
                };

                var manager = (NotificationManager)GetSystemService(NotificationService);
                manager.CreateNotificationChannel(channel);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog(ex.Message);
            }
        }
    }

    public override bool OnKeyDown([GeneratedEnum] Keycode keyCode, KeyEvent e)
    {
        bool wasHandled = PlatformService.HandleOnKeyDown(keyCode, e);
        if (!wasHandled)
            return base.OnKeyDown(keyCode, e);
        else
            return true;
    }

    public override bool OnKeyUp([GeneratedEnum] Keycode keyCode, KeyEvent e)
    {
        if (PlatformService.HandleOnKeyUp(keyCode, e))
            return true;
        return base.OnKeyUp(keyCode, e);
    }

    public override bool DispatchKeyEvent(KeyEvent e)
    {
        AndroidStartupInput.NoteKey(e);
        if (GHAndroidGamepad.DispatchKeyEvent(e))
            return true;
        return base.DispatchKeyEvent(e);
    }

    public override bool DispatchGenericMotionEvent(MotionEvent ev)
    {
        AndroidStartupInput.NoteMotion(ev);
        if (GHAndroidGamepad.DispatchGenericMotionEvent(ev))
            return true;
        return base.DispatchGenericMotionEvent(ev);
    }

    public override bool DispatchTouchEvent(MotionEvent ev)
    {
        GHAndroidGamepad.NoteTouch(ev);
        return base.DispatchTouchEvent(ev);
    }

    protected override void OnResume()
    {
        base.OnResume();
        GHAndroidGamepad.SetActive(true);
    }

    protected override void OnPause()
    {
        base.OnPause();
        GHAndroidGamepad.SetActive(false);
    }

    protected override void OnRestart()
    {
#if SENTRY
        AndroidResumeStallProbe.Begin();
#endif
        base.OnRestart();
    }

    protected override void OnStop()
    {
        base.OnStop();
#if SENTRY
        AndroidResumeStallProbe.NoteStopped();
#endif
    }

    private static int _isHardKeyboardConnected = 0;
    public static bool IsHardKeyboardConnected
    {
        get { return Interlocked.CompareExchange(ref _isHardKeyboardConnected, 0, 0) != 0; }
        set { Interlocked.Exchange(ref _isHardKeyboardConnected, value ? 1 : 0); }
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        if (newConfig.HardKeyboardHidden == HardKeyboardHidden.No)
        {
            //A hardware keyboard is being connected
            IsHardKeyboardConnected = true;
        }
        else if (newConfig.HardKeyboardHidden == HardKeyboardHidden.Yes)
        {
            //A hardware keyboard is being disconnected
            IsHardKeyboardConnected = false;
        }
        base.OnConfigurationChanged(newConfig);
    }

    /* Lets an edge-to-edge window extend into the display cutout */
    public static void ApplyEdgeToEdgeCutoutMode(Android.Views.Window window)
    {
        if (window == null || !GHApp.Edge2Edge || !OperatingSystem.IsAndroidVersionAtLeast(30))
            return;
        WindowManagerLayoutParams attributes = window.Attributes;
        if (attributes == null || attributes.LayoutInDisplayCutoutMode == LayoutInDisplayCutoutMode.Always)
            return;
        attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
        window.Attributes = attributes;
    }

    public static void HideOsNavigationBar()
    {
        Activity activity = CurrentMainActivity;
        if (activity == null || activity.Window == null)
            return;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
#pragma warning disable CA1416 // Supported on: 'android' 30.0 and later
            activity.Window.SetDecorFitsSystemWindows(false);
            activity.Window.InsetsController?.Hide(WindowInsets.Type.SystemBars());
            if (activity.Window.InsetsController != null)
                activity.Window.InsetsController.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
#pragma warning restore CA1416 // Supported on: 'android' 30.0 and later
        }
        else
        {
#pragma warning disable CS0618 // Type or member is obsolete
            if (activity.Window.DecorView != null)
            {
                SystemUiFlags systemUiVisibility = (SystemUiFlags)activity.Window.DecorView.SystemUiVisibility;
                systemUiVisibility |= SystemUiFlags.HideNavigation;
                systemUiVisibility |= SystemUiFlags.Immersive;
                activity.Window.DecorView.SystemUiVisibility = (StatusBarVisibility)systemUiVisibility;
            }
#pragma warning restore CS0618 // Type or member is obsolete
        }
    }
    public static void ShowOsNavigationBar()
    {
        Activity activity = CurrentMainActivity;
        if (activity == null || activity.Window == null)
            return;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
#pragma warning disable CA1416 // Supported on: 'android' 30.0 and later
            activity.Window.SetDecorFitsSystemWindows(true);
            activity.Window.InsetsController?.Show(WindowInsets.Type.SystemBars());
#pragma warning restore CA1416 // Supported on: 'android' 30.0 and later
        }
        else
        {
#pragma warning disable CS0618 // Type or member is obsolete
            if (activity.Window.DecorView != null)
            {
                SystemUiFlags systemUiVisibility = (SystemUiFlags)activity.Window.DecorView.SystemUiVisibility;
                systemUiVisibility &= ~SystemUiFlags.HideNavigation;
                systemUiVisibility &= ~SystemUiFlags.Immersive;
                activity.Window.DecorView.SystemUiVisibility = (StatusBarVisibility)systemUiVisibility;
            }
#pragma warning restore CS0618 // Type or member is obsolete
        }
    }

    // WORKAROUND(WA-MAUI-0012): WindowInsets padding is applied despite SafeAreaEdges None on Android 15
    private class BypassInsetsListener : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat OnApplyWindowInsets(Android.Views.View v, AndroidX.Core.View.WindowInsetsCompat insets)
        {
            // Force padding to 0 to completely ignore safe areas and draw under the notch
            v.SetPadding(0, 0, 0, 0);
            
            // Return consumed insets so MAUI's internal handlers don't add padding back
            return AndroidX.Core.View.WindowInsetsCompat.Consumed ?? insets;
        }
    }

    /* Marks the activity window's first draw pass, then removes itself */
    private sealed class FirstDrawListener : Java.Lang.Object, ViewTreeObserver.IOnPreDrawListener
    {
        private readonly Android.Views.View _view;

        public FirstDrawListener(Android.Views.View view)
        {
            _view = view;
        }

        public bool OnPreDraw()
        {
            GHStartupTimeline.Current.Mark(GHStartupMilestone.FirstDraw);
            try
            {
                ViewTreeObserver observer = _view.ViewTreeObserver;
                if (observer != null && observer.IsAlive)
                    observer.RemoveOnPreDrawListener(this);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("FirstDrawListener: " + ex.Message);
            }
            return true;
        }
    }
}
