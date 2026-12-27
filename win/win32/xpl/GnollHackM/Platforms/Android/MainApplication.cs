using Android.App;
using Android.Content.Res;
using Android.OS;
using Android.Runtime;
using Android.Views;
using GnollHackX;
using System.Runtime.InteropServices;
using static AndroidX.Navigation.Navigator;

namespace GnollHackM;

[Application]
public class MainApplication : MauiApplication
{
    [DllImport(PlatformConstants.dll)]
    public static extern int LibTest();

    public static AssetManager StaticAssets;

    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : base(handle, ownership)
	{
        try
        {
            GHStartupTimeline.Current.SetProcessAgeNow(SystemClock.ElapsedRealtime() - Android.OS.Process.StartElapsedRealtime);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("MainApplication process age: " + ex.Message);
        }
        GHStartupTimeline.Current.Mark(GHStartupMilestone.Runtime);
        Java.Lang.JavaSystem.LoadLibrary(PlatformConstants.library);
        int res = LibTest();
        System.Diagnostics.Debug.WriteLine(res);
        GHStartupTimeline.Current.Mark(GHStartupMilestone.NativeLoaded);
        MainActivity.StaticAssets = Assets;
        StaticAssets = Assets;
        FmodService.AndroidInit(this);

        // WORKAROUND(WA-MAUI-0016): Framework teardown raises ObjectDisposedException on Android
        /* Runs before Sentry's raiser handler, which does not run for an exception handled here,
           so the warning is sent from this handler */
        AndroidEnvironment.UnhandledExceptionRaiser += (s, e) =>
        {
            ObjectDisposedException frameworkDisposal = FrameworkObjectDisposedFilter.FindFrameworkTeardownDisposal(e.Exception);
            if (frameworkDisposal != null)
            {
#if SENTRY
                try
                {
                    SentrySdk.CaptureMessage(FrameworkObjectDisposedFilter.Describe(frameworkDisposal) + " (UnhandledExceptionRaiser)",
                        scope => scope.SetExtra("ObjectDisposedException", frameworkDisposal.ToString()), SentryLevel.Warning);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex.Message);
                }
#endif
                e.Handled = true;
            }
        };
    }

    /* MauiApplication.OnCreate creates the MAUI app and then the App, so a stall in either is covered by the sampler */
    public override void OnCreate()
    {
        GHStartupTimeline.Current.Mark(GHStartupMilestone.AppCreate);
#if SENTRY
        // WORKAROUND(WA-SENTRY-0012): Sentry reports no Android process deaths other than native crashes and ANRs
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            AndroidMemorySampler.Start();
#endif
        base.OnCreate();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
