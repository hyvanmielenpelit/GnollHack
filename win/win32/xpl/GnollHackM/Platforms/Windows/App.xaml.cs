using Microsoft.UI.Xaml;
using GnollHackX;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace GnollHackM.WinUI;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : MauiWinUIApplication
{
	/// <summary>
	/// Initializes the singleton application object.  This is the first line of authored code
	/// executed, and as such is the logical equivalent of main() or WinMain().
	/// </summary>
	public App()
	{
        // WORKAROUND(WA-MAUI-0034): Unpackaged Windows preferences are rewritten in place and silently reset when unreadable
        GnollHackM.GHWinUIEssentials.InstallPreferences();
        this.InitializeComponent();
		this.RequestedTheme = ApplicationTheme.Dark;
		GHApp.WindowsApp = this;
        AppUtils.InitializeGC();
        // WORKAROUND(WA-MAUI-0019): Re-entrant window activation throws "already activated" or "already deactivated"
        Microsoft.UI.Xaml.Application.Current.UnhandledException += (s, e) =>
        {
            GHApp.MaybeWriteGHLog(e.Exception.Message);
            GnollHackM.NativeLibraryPreflightWindows.HandleBlockedAssemblyLoad(e.Exception);

            if (e.Exception is InvalidOperationException ioe && ioe.Message != null &&
                ((ioe.Message.Contains("already deactivated")) 
                || (ioe.Message.Contains("already activated")))
                )
            {
                e.Handled = true;
            }
        };
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

#if DEBUG
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        base.OnLaunched(args);
        /* A synthetic Smart App Control block for testing the blocked-file message, raised where GNOLLHACK-K0's was */
        if (System.Environment.GetEnvironmentVariable("GNOLLHACK_TEST_BLOCKED_LOAD") == "1")
            throw new System.IO.FileLoadException("Simulated application control block", System.IO.Path.Combine(System.AppContext.BaseDirectory, "SkiaSharp.Views.Windows.dll"))
            {
                HResult = unchecked((int)0x800711C7)
            };
    }
#endif
}

