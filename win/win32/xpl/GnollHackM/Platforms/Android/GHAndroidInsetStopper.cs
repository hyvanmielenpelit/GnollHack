using System;
using AView = Android.Views.View;
using AndroidX.Core.View;
using Microsoft.Maui.Controls;

namespace GnollHackM;

/* Keeps window insets from being passed below a page's content root. MAUI sets its inset listener on every layout,
   and each call of it from Java leaves one .NET object behind. Android 11 and later only: older versions also keep
   the insets from the later siblings of a view that consumes them. One stateless instance serves every page.
   Main thread only. */
// WORKAROUND(WA-MAUI-0044): Window inset passes leave one object per layout on Android
public sealed class GHAndroidInsetStopper : Java.Lang.Object, IOnApplyWindowInsetsListener, AView.IOnAttachStateChangeListener
{
    private static GHAndroidInsetStopper _instance;
    private static WindowInsetsCompat _consumed;

    private GHAndroidInsetStopper()
    {
    }

    /* Safe to call again for the same page */
    public static void Install(ContentPage page)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30))
            return;
        AView view = page?.Content?.Handler?.PlatformView as AView;
        if (view == null)
            return;
        if (_instance == null)
        {
            WindowInsetsCompat consumed = WindowInsetsCompat.Consumed;
            if (consumed == null)
                return;
            _consumed = consumed;
            _instance = new GHAndroidInsetStopper();
        }
        view.RemoveOnAttachStateChangeListener(_instance);
        view.AddOnAttachStateChangeListener(_instance);
        if (view.IsAttachedToWindow)
            _instance.OnViewAttachedToWindow(view);
    }

    /* Android calls this after the view's own OnAttachedToWindow, where MAUI sets its listener on the view */
    public void OnViewAttachedToWindow(AView attachedView)
    {
        if (attachedView == null)
            return;
        /* Safe-area padding from an earlier pass would otherwise stay on the view */
        if (attachedView.PaddingLeft != 0 || attachedView.PaddingTop != 0 || attachedView.PaddingRight != 0 || attachedView.PaddingBottom != 0)
            attachedView.SetPadding(0, 0, 0, 0);
        ViewCompat.SetOnApplyWindowInsetsListener(attachedView, this);
    }

    public void OnViewDetachedFromWindow(AView detachedView)
    {
    }

    public WindowInsetsCompat OnApplyWindowInsets(AView v, WindowInsetsCompat insets)
    {
        /* The argument is a new Java object at every call; releasing it here leaves nothing for the collector */
        if (insets != null && !ReferenceEquals(insets, _consumed))
            insets.Dispose();
        return _consumed;
    }
}
