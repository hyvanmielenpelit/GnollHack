using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Runtime;
using Android.Views;
using GnollHackX;
using Microsoft.Maui.Platform;

namespace GnollHackM;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public class MainActivity : MauiAppCompatActivity
{
    public static Activity CurrentMainActivity = null;
    public static bool DefaultShowNavigationBar = false;
    public static AssetManager StaticAssets;

    private const int MaxRepeatedResumeReports = 5;
    private static int _repeatedResumeReports = 0;

    /* Used on the UI thread only */
    private int _resumeCount = 0;
    private int _pauseCount = 0;
    private int _pausesAtLastResume = 0;
    private long _lastResumeElapsed = -1;
    private long _lastActivityStartElapsed = -1;
    private string _lastActivityStart = null;
    private int _topResumedState = -1; /* -1 not reported, 0 not top resumed, 1 top resumed */
    private long _topResumedLostElapsed = -1;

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
#if DEBUG
        ScheduleLifecycleTests();
#endif
    }

#if DEBUG
    private const string RepeatedResumeTestExtraName = "gnh_repeat_resume_s";
    private const string ActivityStartTestExtraName = "gnh_activity_start_s";

    /* Developer diagnostics, from integer launch intent extras that give a delay in seconds:
       gnh_repeat_resume_s resumes the activity once more without a pause, and
       gnh_activity_start_s starts this activity again on top of itself, which Android answers with a new intent */
    private void ScheduleLifecycleTests()
    {
        try
        {
            Intent intent = Intent;
            if (intent == null)
                return;
            int resumeDelaySeconds = intent.GetIntExtra(RepeatedResumeTestExtraName, 0);
            int startDelaySeconds = intent.GetIntExtra(ActivityStartTestExtraName, 0);
            intent.RemoveExtra(RepeatedResumeTestExtraName);
            intent.RemoveExtra(ActivityStartTestExtraName);
            Handler handler = new Handler(Looper.MainLooper);
            if (startDelaySeconds > 0)
            {
                handler.PostDelayed(() =>
                {
                    try
                    {
                        GHApp.MaybeWriteGHLog("MainActivity: activity start test", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        StartActivity(new Intent(this, typeof(MainActivity)).AddFlags(ActivityFlags.SingleTop));
                    }
                    catch (Exception ex)
                    {
                        GHApp.MaybeWriteGHLog("MainActivity: activity start test: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    }
                }, startDelaySeconds * 1000L);
            }
            if (resumeDelaySeconds > 0)
            {
                /* No catch here: an exception from the resume must end the process, as it does in the field */
                handler.PostDelayed(() =>
                {
                    GHApp.MaybeWriteGHLog("MainActivity: repeated resume test", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    new Instrumentation().CallActivityOnResume(this);
                }, resumeDelaySeconds * 1000L);
            }
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("MainActivity: lifecycle tests: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
    }
#endif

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
        _resumeCount++;
        WriteLifecycleBreadcrumb("OnResume");
        CompleteMissedPause();
        _pausesAtLastResume = _pauseCount;
        _lastResumeElapsed = SystemClock.ElapsedRealtime();
        base.OnResume();
        GHAndroidGamepad.SetActive(true);
    }

    protected override void OnPause()
    {
        _pauseCount++;
        WriteLifecycleBreadcrumb("OnPause");
        base.OnPause();
        GHAndroidGamepad.SetActive(false);
    }

    /* Both StartActivity overloads and StartActivityForResult of this activity come here */
    public override void StartActivityForResult(Intent intent, int requestCode, Bundle options)
    {
        NoteActivityStart(intent, requestCode);
        base.StartActivityForResult(intent, requestCode, options);
    }

    public override void OnTopResumedActivityChanged(bool isTopResumedActivity)
    {
        _topResumedState = isTopResumedActivity ? 1 : 0;
        if (!isTopResumedActivity)
            _topResumedLostElapsed = SystemClock.ElapsedRealtime();
        GHApp.MaybeWriteGHLog("MainActivity.OnTopResumedActivityChanged: " + isTopResumedActivity, true, GHConstants.SentryGnollHackGeneralCategoryName);
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            base.OnTopResumedActivityChanged(isTopResumedActivity);
    }

    public override void OnMultiWindowModeChanged(bool isInMultiWindowMode, Configuration newConfig)
    {
        GHApp.MaybeWriteGHLog("MainActivity.OnMultiWindowModeChanged: " + isInMultiWindowMode, true, GHConstants.SentryGnollHackGeneralCategoryName);
        base.OnMultiWindowModeChanged(isInMultiWindowMode, newConfig);
    }

    protected override void OnNewIntent(Intent intent)
    {
        GHApp.MaybeWriteGHLog("MainActivity.OnNewIntent: " + DescribeIntent(intent), true, GHConstants.SentryGnollHackGeneralCategoryName);
        base.OnNewIntent(intent);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent data)
    {
        GHApp.MaybeWriteGHLog("MainActivity.OnActivityResult: request " + requestCode + ", result " + resultCode, true, GHConstants.SentryGnollHackGeneralCategoryName);
        base.OnActivityResult(requestCode, resultCode, data);
    }

    private void WriteLifecycleBreadcrumb(string method)
    {
        GHApp.MaybeWriteGHLog("MainActivity." + method + ": resumes " + _resumeCount + ", pauses " + _pauseCount
            + ", activity " + Java.Lang.JavaSystem.IdentityHashCode(this).ToString("x"), true, GHConstants.SentryGnollHackGeneralCategoryName);
    }

    private const string IntentActionPrefix = "android.intent.action.";
    private static readonly string[] LoggedIntentActions = { "MAIN", "VIEW", "SEND", "SEND_MULTIPLE", "SENDTO", "GET_CONTENT", "OPEN_DOCUMENT", "OPEN_DOCUMENT_TREE", "CREATE_DOCUMENT", "PICK", "CHOOSER", "EDIT" };
    private static readonly string[] LoggedIntentSchemes = { "http", "https", "content", "file", "market", "mailto" };

    /* A known action, a known URI scheme and the target component or package. Never the URI or the extras,
       and no text that the player or another app chose. */
    private static string DescribeIntent(Intent intent)
    {
        try
        {
            if (intent == null)
                return "no intent";
            string action = intent.Action;
            if (action == null)
                action = "none";
            else if (action.StartsWith(IntentActionPrefix, StringComparison.Ordinal) && Array.IndexOf(LoggedIntentActions, action.Substring(IntentActionPrefix.Length)) >= 0)
                action = action.Substring(IntentActionPrefix.Length);
            else
                action = "other";
            string scheme = intent.Scheme;
            if (scheme == null)
                scheme = "none";
            else if (Array.IndexOf(LoggedIntentSchemes, scheme.ToLowerInvariant()) < 0)
                scheme = "other";
            else
                scheme = scheme.ToLowerInvariant();
            return action + ", scheme " + scheme + ", target " + (intent.Component?.FlattenToShortString() ?? intent.Package ?? "unresolved");
        }
        catch (Exception ex)
        {
            return "failed: " + ex.GetType().Name;
        }
    }

    private void NoteActivityStart(Intent intent, int requestCode)
    {
        try
        {
            _lastActivityStart = DescribeIntent(intent) + ", request " + requestCode;
            _lastActivityStartElapsed = SystemClock.ElapsedRealtime();
            GHApp.MaybeWriteGHLog("MainActivity.StartActivity: " + _lastActivityStart, true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("NoteActivityStart: " + ex.Message);
        }
    }

    // WORKAROUND(WA-MAUI-0043): A resume without a pause throws "Window was already activated" on Android
    /* MAUI's window throws when it is activated twice, so a pause it did not see is completed first */
    private void CompleteMissedPause()
    {
        try
        {
            if (this.GetWindow() is not Microsoft.Maui.Controls.Window window || !window.IsActivated)
                return;
            ReportRepeatedResume();
            ((IWindow)window).Deactivated();
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("CompleteMissedPause: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
    }

    private void ReportRepeatedResume()
    {
        try
        {
            long now = SystemClock.ElapsedRealtime();
            int pausesSinceResume = _pauseCount - _pausesAtLastResume;
            string sinceResume = _lastResumeElapsed >= 0 ? (now - _lastResumeElapsed).ToString() : "n/a";
            string sinceStart = _lastActivityStartElapsed >= 0 ? (now - _lastActivityStartElapsed).ToString() : "none";
            GHApp.MaybeWriteGHLog("Repeated Android resume: " + pausesSinceResume + " pauses since the last resume, " + sinceResume
                + " ms ago; last activity start " + sinceStart + " ms ago", true, GHConstants.SentryGnollHackGeneralCategoryName);
#if SENTRY
            if (Interlocked.Increment(ref _repeatedResumeReports) > MaxRepeatedResumeReports)
                return;
            KeyValuePair<string, object>[] extras =
            {
                new KeyValuePair<string, object>("Java Stack", Android.Util.Log.GetStackTraceString(new Java.Lang.Throwable())),
                new KeyValuePair<string, object>("Pauses Since Last Resume", pausesSinceResume),
                new KeyValuePair<string, object>("Resumes", _resumeCount),
                new KeyValuePair<string, object>("Pauses", _pauseCount),
                new KeyValuePair<string, object>("Milliseconds Since Last Resume", sinceResume),
                new KeyValuePair<string, object>("Last Activity Start", _lastActivityStart ?? "none"),
                new KeyValuePair<string, object>("Milliseconds Since Last Activity Start", sinceStart),
                new KeyValuePair<string, object>("Task", DescribeTask()),
                new KeyValuePair<string, object>("AndroidX Lifecycle State", DescribeLifecycleState()),
                new KeyValuePair<string, object>("Top Resumed", _topResumedState < 0 ? "not reported" : _topResumedState == 1 ? "yes" : "no"),
                new KeyValuePair<string, object>("Milliseconds Since Top Resumed Lost", _topResumedLostElapsed >= 0 ? (now - _topResumedLostElapsed).ToString() : "none"),
                new KeyValuePair<string, object>("Multi Window", IsInMultiWindowMode),
                new KeyValuePair<string, object>("Window Focus", HasWindowFocus),
                new KeyValuePair<string, object>("Vendor Build", Build.Display + " | " + Build.VERSION.Incremental),
                new KeyValuePair<string, object>("Activity", Java.Lang.JavaSystem.IdentityHashCode(this).ToString("x")),
            };
#if DEBUG
            foreach (KeyValuePair<string, object> extra in extras)
                GHApp.MaybeWriteGHLog("Repeated Android resume extra: " + extra.Key + " = " + extra.Value);
#endif
            SentrySdk.CaptureMessage("Repeated Android resume: window still active", scope =>
            {
                scope.SetFingerprint(new[] { "android-repeated-resume" });
                foreach (KeyValuePair<string, object> extra in extras)
                    scope.SetExtra(extra.Key, extra.Value);
            }, SentryLevel.Warning);
#endif
        }
        catch (Exception ex)
        {
            GHApp.MaybeWriteGHLog("ReportRepeatedResume: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
    }

    /* The activities Android has in this app's tasks: the top one tells whether another app's activity is above this one */
    private string DescribeTask()
    {
        try
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(29))
                return "n/a";
            ActivityManager manager = GetSystemService(ActivityService) as ActivityManager;
            IList<ActivityManager.AppTask> tasks = manager?.AppTasks;
            if (tasks == null || tasks.Count == 0)
                return "no tasks";
            string result = "tasks " + tasks.Count;
            int i;
            for (i = 0; i < tasks.Count; i++)
            {
                Android.App.TaskInfo info = tasks[i]?.TaskInfo;
                if (info == null)
                    continue;
                result += "; top " + (info.TopActivity?.FlattenToShortString() ?? "none") + ", activities " + info.NumActivities
                    + ", base " + (info.BaseActivity?.FlattenToShortString() ?? "none");
            }
            return result;
        }
        catch (Exception ex)
        {
            return "failed: " + ex.GetType().Name;
        }
    }

    /* AndroidX leaves RESUMED in Android's pre-pause step, before OnPause */
    private string DescribeLifecycleState()
    {
        try
        {
            return Lifecycle?.CurrentState?.ToString() ?? "n/a";
        }
        catch (Exception ex)
        {
            return "failed: " + ex.GetType().Name;
        }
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
