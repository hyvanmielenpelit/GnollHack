using System;
using Android.Hardware.Display;
using Android.OS;
using Android.Util;
using Android.Views;
using GnollHackX;

namespace GnollHackM;

/* Reports changes of the default display's size, density, rotation and refresh rate. Main thread only.
   Its Java objects are created once, so that a display change leaves nothing for the garbage collector. */
// WORKAROUND(WA-MAUI-0041): MainDisplayInfoChanged re-reads the display at every tilt sensor event on Android
public sealed class AndroidDisplayListener : Java.Lang.Object, DisplayManager.IDisplayListener
{
    /* Lets the configuration and the window insets settle before the display is read */
    private const int SettleMilliseconds = 500;

    private readonly Action<float, float> _onChanged; /* density, refresh rate */
    private readonly DisplayManager _displayManager;
    private readonly Display _display;
    private readonly DisplayMetrics _metrics = new DisplayMetrics();
    private readonly Handler _mainHandler = new Handler(Looper.MainLooper);
    private readonly Java.Lang.Runnable _checkRunnable;

    private int _width;
    private int _height;
    private float _density;
    private float _refreshRate;
    private SurfaceOrientation _rotation;

    private AndroidDisplayListener(DisplayManager displayManager, Display display, Action<float, float> onChanged)
    {
        _displayManager = displayManager;
        _display = display;
        _onChanged = onChanged;
        _checkRunnable = new Java.Lang.Runnable(CheckDisplay);
        ReadDisplay();
    }

    /* Null when Android reports no default display */
    public static AndroidDisplayListener Start(Action<float, float> onChanged)
    {
        DisplayManager displayManager = Android.App.Application.Context.GetSystemService(
            Android.Content.Context.DisplayService) as DisplayManager;
        Display display = displayManager?.GetDisplay(Display.DefaultDisplay);
        if (display == null)
            return null;
        AndroidDisplayListener listener = new AndroidDisplayListener(displayManager, display, onChanged);
        displayManager.RegisterDisplayListener(listener, listener._mainHandler);
        return listener;
    }

    public void Stop()
    {
        _displayManager.UnregisterDisplayListener(this);
        _mainHandler.RemoveCallbacks(_checkRunnable);
    }

    public void OnDisplayAdded(int displayId)
    {
    }

    public void OnDisplayRemoved(int displayId)
    {
    }

    public void OnDisplayChanged(int displayId)
    {
        if (displayId != Display.DefaultDisplay)
            return;
        _mainHandler.RemoveCallbacks(_checkRunnable);
        _mainHandler.PostDelayed(_checkRunnable, SettleMilliseconds);
    }

    private void CheckDisplay()
    {
        try
        {
            if (ReadDisplay())
                _onChanged(_density, _refreshRate);
        }
        catch (Exception ex)
        {
            GHApp.ReportCaughtException(ex);
        }
    }

    /* True when a value differs from the previous read */
    private bool ReadDisplay()
    {
        int width = _width;
        int height = _height;
        float density = _density;
        float refreshRate = _refreshRate;
        SurfaceOrientation rotation = _rotation;
#pragma warning disable CA1422, CS0618 // The replacement needs an activity
        _display.GetRealMetrics(_metrics);
#pragma warning restore CA1422, CS0618
        _width = _metrics.WidthPixels;
        _height = _metrics.HeightPixels;
        _density = _metrics.Density;
        _refreshRate = _display.RefreshRate;
        _rotation = _display.Rotation;
        return width != _width || height != _height || density != _density || refreshRate != _refreshRate
            || rotation != _rotation;
    }
}
