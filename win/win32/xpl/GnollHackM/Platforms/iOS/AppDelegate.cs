using Foundation;
using UIKit;
using GnollHackX;
using ObjCRuntime;

namespace GnollHackM;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
	public AppDelegate() : base()
	{
        AppUtils.InitializeGC();
    }
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /* Remove the system Quit menu item so that Cmd+Q is handled by our
     * UIKeyCommand in GHUIApplication instead of immediately killing the app.
     * This is critical on Mac ("Designed for iPad") where Cmd+Q would
     * otherwise terminate without saving the game. */
    public override void BuildMenu(IUIMenuBuilder builder)
    {
        base.BuildMenu(builder);
        if (builder.System == UIMenuSystem.MainSystem)
        {
            builder.RemoveMenu(UIMenuIdentifier.Quit.GetConstant());
        }
    }
}
