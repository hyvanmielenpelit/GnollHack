using System;
using System.Diagnostics;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* Platform: code and properties specific to one platform or device: the platform window and cursor
       handles, how the app was distributed, the iOS background task and app state, the Windows resume,
       device detection (Samsung, One UI, Steam Deck), and the platform service shortcuts. The platform
       flags (IsAndroid, IsDesktop and the others) are in GHApp.cs */
    public static partial class GHApp
    {
#if WINDOWS
        public static MauiWinUIApplication WindowsApp = null;
        public static Microsoft.UI.Xaml.Window WindowsXamlWindow = null;
        public static Microsoft.UI.Input.InputCursor WindowsCursor = null;
        public static Microsoft.UI.Input.InputCursor WindowsInfoCursor = null;

        private static int _windowFocused = 0;
        public static bool WindowFocused { get { return Interlocked.CompareExchange(ref _windowFocused, 0, 0) != 0; } set { Interlocked.Exchange(ref _windowFocused, value ? 1 : 0); } }
#endif
#if GNH_AVALONIA
        public static Avalonia.Input.Cursor AvaloniaCursor = null;
        public static Avalonia.Input.Cursor AvaloniaInfoCursor = null;
#endif

        public static bool IsSteam { get; set; }
        public static bool IsPlaytest { get; set; }
        public static bool IsNoStore { get; set; }
        /* Linux: started from an AppImage, whose runtime sets APPIMAGE to the image file's path */
        public static bool IsAppImage { get; set; }
        /* macOS: started from inside an .app bundle */
        public static bool IsMacAppBundle { get; set; }

        private static void ProcessEnvironment()
        {
            IsPlaytest = false;
            IsSteam = false;
            IsNoStore = false;
            IsAppImage = false;
            IsMacAppBundle = false;
            if (IsLinux)
            {
                try
                {
                    IsAppImage = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE"));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
            else if (IsMacOS)
            {
                try
                {
                    string baseDirectory = AppDomain.CurrentDomain.BaseDirectory ?? "";
                    IsMacAppBundle = baseDirectory.IndexOf(".app/Contents/MacOS/", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
#if WINDOWS
            try
            {
                string packstr = AppInfo.PackageName;
                if (!string.IsNullOrEmpty(packstr))
                {
                    if (packstr.EndsWith(".Steam") || packstr.Contains(".Steam."))
                    {
                        IsSteam = true;
                    }
                    if (packstr.EndsWith(".Playtest"))
                    {
                        IsPlaytest = true;
                        IsSteam = true;
                    }
                    if (packstr.EndsWith(".NoStore"))
                    {
                        IsNoStore = true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

#if IOS
        //private static IntPtr _backgroundTaskId = UIKit.UIApplication.BackgroundTaskInvalid;
        //public static IntPtr BackgroundTaskId { get { return Interlocked.CompareExchange(ref _backgroundTaskId, 0, 0); } set { Interlocked.Exchange(ref _backgroundTaskId, value); } }
        public static void EndBackgroundTask(IntPtr localTaskId)
        {
            if (localTaskId != UIKit.UIApplication.BackgroundTaskInvalid)
            {
                UIKit.UIApplication.SharedApplication.EndBackgroundTask(localTaskId);
                //BackgroundTaskId = UIKit.UIApplication.BackgroundTaskInvalid;
            }
        }
#endif

        /// <summary>
        /// Polls the platform for the real foreground-active state.
        /// On iOS this queries UIApplication.SharedApplication.ApplicationState, which is
        /// authoritative and independent of MAUI lifecycle event delivery (main thread
        /// only — the caller is the display-link render loop). On other platforms the
        /// value is maintained by OnFocus / OnUnfocus instead, and is deliberately left
        /// untouched here: "not suspended" is too loose, because a paused-but-not-stopped
        /// app (Android between OnPause and OnStop, split screen, a dialog on top) has
        /// IsSuspended == false while it is not active.
        /// Only called while parked or suspended, so there is no per-frame cost.
        /// </summary>
        public static void RefreshPlatformAppActive()
        {
#if IOS
            try
            {
                PlatformAppActive = UIKit.UIApplication.SharedApplication.ApplicationState
                                    == UIKit.UIApplicationState.Active;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
#endif
        }

#if WINDOWS
        // WORKAROUND(WA-MAUI-0019): Re-entrant window activation throws "already activated" or "already deactivated"
        /* Runs from the dispatcher after MAUI's activation sequence, because these calls dispatch window
           messages and a re-entrant activation inside Window.Resumed throws in MAUI's state machine */
        private static void CompleteWindowsResume()
        {
            RefreshBatteryConnectivityAndXlog();

            if (PlatformAppActive && WindowsXamlWindow?.AppWindow?.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                if (WindowedMode)
                {
                    if (presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
                        presenter.Restore();
                }
                else
                    presenter.Maximize();
            }
            MaybeWriteGHLog("GHApp.CompleteWindowsResume: Finished" + ForegroundStateSuffix(), true, GHConstants.SentryGnollHackGeneralCategoryName);
        }
#endif

        private static string ForegroundStateSuffix()
        {
#if WINDOWS
            return ", Foreground: " + WindowFocusHelper.DescribeForeground(WindowsXamlWindow);
#else
            return "";
#endif
        }

        public static bool IsSamsung
        {
            get
            {
                string manufacturer = DeviceInfo.Manufacturer;
                return (manufacturer != null && manufacturer.ToLower() == "samsung");
            }
        }

        private static int _isSteamDeck = -1; /* -1 until checked */

        /* A Valve Steam Deck: DMI model Jupiter (LCD) or Galileo (OLED) */
        public static bool IsSteamDeck
        {
            get
            {
                if (_isSteamDeck < 0)
                {
                    bool res = false;
                    try
                    {
                        string model = DeviceInfo.Model;
                        res = string.Equals(DeviceInfo.Manufacturer, "Valve", StringComparison.OrdinalIgnoreCase)
                            && (string.Equals(model, "Jupiter", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(model, "Galileo", StringComparison.OrdinalIgnoreCase));
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                    _isSteamDeck = res ? 1 : 0;
                }
                return _isSteamDeck == 1;
            }
        }

        public static int OneUIVersionIdentifier
        {
            get
            {
#if ANDROID
                try
                {
                    var verClass = Java.Lang.Class.FromType(typeof(Android.OS.Build.VERSION));
                    if (verClass != null)
                    {
                        var semPlatformIntField = verClass.GetDeclaredField("SEM_PLATFORM_INT");
                        if (semPlatformIntField != null)
                            return semPlatformIntField.GetInt(null) - 90000;
                    }
                }
                catch (Exception)
                {
                    return -1;
                }
#endif
                return -1;
            }
        }

        public static string OneUIVersionString
        {
            get
            {
#if ANDROID
                try
                {
                    int version = OneUIVersionIdentifier;
                    if (version < 0)
                    {
                        return "";
                    }
                    return (version / 10000) + "." + ((version % 10000) / 100);
                }
                catch (Exception)
                {
                    return "";
                }
#else
                return "";
#endif
            }
        }
        public static bool OneUIUsesReduceAnimations
        {
            get
            {
                int verId = OneUIVersionIdentifier;
                return verId >= 60000;
            }
        }

        public static string OneUIAnimationSettingName
        {
            get
            {
                return OneUIUsesReduceAnimations ? "Reduce Animations" : "Remove Animations";
            }
        }


        public static bool IsMobileRunningOnDesktop
        {
            get
            {
                if (_platformService == null)
                    return true;
                else
                    return _platformService.IsRunningOnDesktop();
            }
        }

        public static GHPlatform PlatformId
        {
            get
            {
                if (IsAndroid)
                    return GHPlatform.Android;
                else if (IsiOS)
                    return GHPlatform.iOS;
                else
                    return GHPlatform.Unknown;
            }
        }

        public static void SetPlatformResizeAdjustment(bool adjustResize)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    PlatformService?.SetAdjustResize(adjustResize);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            });
        }
    }
}
