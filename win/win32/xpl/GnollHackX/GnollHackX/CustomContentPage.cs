using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;

#if GNH_MAUI
#if WINDOWS
using System.Reflection;
using Microsoft.Maui.Platform;
#endif
using GnollHackX;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;

namespace GnollHackX
#endif
{
    public partial class CustomContentPage : ContentPage
    {
        public CustomContentPage() : base()
        {
            UpdateEdge2Edge();
            UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            /* Content has not been set yet, as InitializeComponent has not run */
        }

        protected override void OnParentSet()
        {
            base.OnParentSet();
            if (Content != null)
            {
                UIUtils.SetViewCursorOnHandler(Content, GameCursorType.Normal);
                UpdateEdge2Edge();
            }
        }

#if GNH_MAUI
        protected override void OnHandlerChanged()
        {
            base.OnHandlerChanged();
            InstallAndroidInsetStopper();
        }
#endif

        /* False for a page whose content needs the window insets itself, such as a web view */
        protected virtual bool StopsAndroidInsetsAtContent { get { return true; } }

        private void InstallAndroidInsetStopper()
        {
#if GNH_MAUI
#if ANDROID
            // WORKAROUND(WA-MAUI-0044): Window inset passes leave one object per layout on Android
            if (Handler != null && StopsAndroidInsetsAtContent)
                GHAndroidInsetStopper.Install(this);
#endif
#endif
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            InstallAndroidInsetStopper();
#if GNH_MAUI
#if IOS
            // WORKAROUND(WA-MAUI-0008): SafeAreaEdges.None does not make iOS pages edge-to-edge
            /* Re-apply on every appearance: the Handler is guaranteed to exist
               by this point, and safe area insets may have changed (rotation). */
            ApplyiOSEdge2Edge(GHApp.Edge2Edge);
#endif
#endif
            UpdateScreenScale();
        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
#if GNH_MAUI
#if IOS
            // WORKAROUND(WA-MAUI-0008): SafeAreaEdges.None does not make iOS pages edge-to-edge
            /* After rotation the system safe area insets change,
               so re-apply the negative override to stay edge-to-edge. */
            ApplyiOSEdge2Edge(GHApp.Edge2Edge);
#endif
#endif
            UpdateScreenScale(width, height);
        }

        public void UpdateEdge2Edge()
        {
            SetEdge2Edge(GHApp.Edge2Edge);
        }

        public void SetEdge2Edge(bool newEdge2Edge)
        {
#if GNH_MAUI
            // WORKAROUND(WA-MAUI-0008): SafeAreaEdges.None does not make iOS pages edge-to-edge
            /* Keep the MAUI property as belt-and-suspenders in case a future
               MAUI update fixes SafeAreaEdges propagation on iOS. */
            SafeAreaEdges = newEdge2Edge ? SafeAreaEdges.None : SafeAreaEdges.All;
#if IOS
            ApplyiOSEdge2Edge(newEdge2Edge);
#endif
#else
            On<iOS>().SetUseSafeArea(!newEdge2Edge);
#endif
        }

#if GNH_MAUI
#if IOS
        // WORKAROUND(WA-MAUI-0008): SafeAreaEdges.None does not make iOS pages edge-to-edge
        /// <summary>
        /// Applies or removes negative AdditionalSafeAreaInsets on the
        /// UIViewController hierarchy, forcing content to extend
        /// behind the notch and home indicator.
        /// Works for both main pages (under RootViewController) and
        /// modal pages (presented with their own VC hierarchy).
        /// </summary>
        private void ApplyiOSEdge2Edge(bool edge2Edge)
        {
            UIKit.UIWindow window = null;
            foreach (var scene in UIKit.UIApplication.SharedApplication.ConnectedScenes)
            {
                if (scene is UIKit.UIWindowScene windowScene)
                {
                    foreach (var w in windowScene.Windows)
                    {
                        if (w.IsKeyWindow)
                        {
                            window = w;
                            break;
                        }
                    }
                    if (window != null)
                        break;
                }
            }
            if (window == null)
                return;

            var safeArea = window.SafeAreaInsets;
            var insets = edge2Edge
                ? new UIKit.UIEdgeInsets(-safeArea.Top, -safeArea.Left, -safeArea.Bottom, -safeArea.Right)
                : UIKit.UIEdgeInsets.Zero;

            /* Apply to the window's RootViewController and its children
               (covers the main non-modal page hierarchy). */
            var rootVC = window.RootViewController;
            if (rootVC != null)
            {
                ApplyInsetsToVCTree(rootVC, insets);

                /* Also walk any modally-presented VC chain from the root.
                   Each modal presentation creates a new VC that is separate
                   from the root's child hierarchy. */
                var presented = rootVC.PresentedViewController;
                while (presented != null)
                {
                    ApplyInsetsToVCTree(presented, insets);
                    presented = presented.PresentedViewController;
                }
            }

            /* Additionally, apply to this page's own VC via its Handler,
               in case it wasn't reached by the tree walk above. */
            if (this.Handler is Microsoft.Maui.IPlatformViewHandler pvh
                && pvh.ViewController != null)
            {
                var pageVC = pvh.ViewController;
                pageVC.AdditionalSafeAreaInsets = insets;
                /* Walk up the page VC's parent chain within its modal context */
                var parent = pageVC.ParentViewController;
                while (parent != null)
                {
                    parent.AdditionalSafeAreaInsets = insets;
                    parent = parent.ParentViewController;
                }
            }
        }

        /// <summary>
        /// Applies AdditionalSafeAreaInsets to a VC and all its direct children.
        /// </summary>
        private static void ApplyInsetsToVCTree(UIKit.UIViewController vc, UIKit.UIEdgeInsets insets)
        {
            vc.AdditionalSafeAreaInsets = insets;
            if (vc.ChildViewControllers != null)
            {
                foreach (var child in vc.ChildViewControllers)
                    child.AdditionalSafeAreaInsets = insets;
            }
        }
#endif
#endif

        public void UpdateDarkMode()
        {
            SetDarkMode(GHApp.DarkMode);
        }

        public void SetDarkMode(bool newDarkMode)
        {
            UIUtils.SetPageThemeAndTransitions(this, newDarkMode);
        }

        private GHPageScaler _screenScaler;

        /* The Screen Scale the page shows; 1 for a page that does not follow the setting */
        public double AppliedScreenScale
        {
            get { return _screenScaler != null ? _screenScaler.AppliedScale : 1.0; }
        }

        /* Makes the page follow the Screen Scale setting, taking the sizes of Content's views as they are now as its
           100% layout. Called once, at the end of the constructor, after the constructor's own size settings; configure
           names the views the page sizes itself. */
        protected void EnableScreenScaling(Action<GHPageScaler> configure)
        {
            if (_screenScaler != null || Content == null)
                return;
            GHPageScaler scaler = new GHPageScaler();
            configure?.Invoke(scaler);
            scaler.Record(Content);
            _screenScaler = scaler;
            UpdateScreenScale();
        }

        /* Applies the Screen Scale setting, capped by GetScreenScaleLimit once the page has a size */
        public void UpdateScreenScale()
        {
            UpdateScreenScale(Width, Height);
        }

        private void UpdateScreenScale(double width, double height)
        {
            GHPageScaler scaler = _screenScaler;
            if (scaler == null)
                return;
            double requested = GHScreenScaleMath.PageScale(GHApp.CustomScreenScale);
            double limit = width > 0 && height > 0 ? GetScreenScaleLimit(width, height) : double.PositiveInfinity;
            double scale = GHScreenScaleMath.CapScale(requested, limit);
            if (scaler.Apply(scale))
                OnScreenScaleApplied(scale);
        }

        /* The largest scale at which the page's layout fits width x height. By default the scaler's fit width stays
           between the background's side borders; a page that scrolls vertically needs no height limit. */
        protected virtual double GetScreenScaleLimit(double width, double height)
        {
            GHPageScaler scaler = _screenScaler;
            if (scaler == null)
                return double.PositiveInfinity;
            double sideMargins = 0.0;
            BackgroundView background = scaler.Background;
            if (background != null)
            {
                var margin = UIUtils.GetMiddleElementMarginWithBorder(background.BorderStyle, width, height);
                sideMargins = margin.Left + margin.Right;
            }
            return GHScreenScaleMath.FitWidthLimit(width, sideMargins, scaler.FitWidth);
        }

        /* Called after the scale changed, for the sizes the page sets itself */
        protected virtual void OnScreenScaleApplied(double scale)
        {
        }
    }
}
