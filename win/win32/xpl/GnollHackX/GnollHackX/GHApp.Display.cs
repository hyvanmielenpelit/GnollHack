using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using GnollHackX.Pages.Game;
#endif
#if WINDOWS
using Windows.Graphics;
#endif

namespace GnollHackX
{
    /* The display: screen resolutions, the window position, fullscreen, density, refresh rate and screen scale.
       The display helper classes follow the GHApp part */
    public static partial class GHApp
    {
        private static void InitializeScreenResolutions()
        {
#if WINDOWS || WINDOWS_AVALONIA
            CurrentScreenResolution = DisplaySettingsHelper.GetCurrentResolution();

            ScreenResolutionItems.Clear();
            ScreenResolutionItems.Add(new ScreenResolutionItem("Default", 0, 0, 0, 2));

            List<ScreenResolutionItem> supportedResolutions = DisplaySettingsHelper.GetSupportedScreenResolutions();
            if (supportedResolutions != null)
            {
                SupportedResolutions.AddRange(supportedResolutions);
                /* Add recommended */
                UpdateRecommendedScreenResolution(UseGPU);
                if (RecommendedScreenResolution != null)
                    ScreenResolutionItems.Add(RecommendedScreenResolution);

                /* Add supported resolutions */
                supportedResolutions.Sort((i1, i2) =>
                {
                    if (i1 == null && i2 == null)
                        return 0;
                    if (i1 == null)
                        return 1;
                    if (i2 == null)
                        return -1;
                    if (i1.Width == 0 && i2.Width > 0)
                        return 1;
                    if (i1.Width > 0 && i2.Width == 0)
                        return -1;

                    if (i1.ListPriority != i2.ListPriority)
                        return -1 * ((int)i1.ListPriority - (int)i2.ListPriority);
                    if (i1.Width != i2.Width)
                        return -1 * ((int)i1.Width - (int)i2.Width);
                    if (i1.Height != i2.Height)
                        return -1 * ((int)i1.Height - (int)i2.Height);
                    if (i1.RefreshRate != i2.RefreshRate)
                        return -1 * ((int)i1.RefreshRate - (int)i2.RefreshRate);
                    if (i1.DisplayName != null && i2.DisplayName != null)
                        return -1 * i1.DisplayName.CompareTo(i2.DisplayName);
                    return 0;
                });
                ScreenResolutionItems.AddRange(supportedResolutions);
            }
#endif
        }

#if WINDOWS || WINDOWS_AVALONIA
        private static ScreenResolutionItem _currentScreenResolution = null;
        public static ScreenResolutionItem CurrentScreenResolution 
        {
            get { return Interlocked.CompareExchange(ref _currentScreenResolution, null, null); }
            set { Interlocked.Exchange(ref _currentScreenResolution, value); }
        }
#endif
        public static void UpdateRecommendedScreenResolution(bool usingGPU)
        {
#if WINDOWS || WINDOWS_AVALONIA
            uint widestWidth = 0, secondWidestWidth = 0, thirdWidestWidth = 0;
            SupportedResolutions.Sort((i1, i2) =>
            {
                if (i1.Width != i2.Width)
                    return 1 * ((int)i1.Width - (int)i2.Width);
                if (i1.Height != i2.Height)
                    return 1 * ((int)i1.Height - (int)i2.Height);
                if (i1.RefreshRate != i2.RefreshRate)
                    return -1 * ((int)i1.RefreshRate - (int)i2.RefreshRate);
                if (i1.DisplayName != null && i2.DisplayName != null)
                    return 1 * i1.DisplayName.CompareTo(i2.DisplayName);
                return 0;
            });
            foreach (ScreenResolutionItem item in SupportedResolutions)
            {
                if (item.Width > GHConstants.TargetDesktopScreenWidth)
                    continue;
                if (item.Width > widestWidth)
                {
                    thirdWidestWidth = secondWidestWidth;
                    secondWidestWidth = widestWidth;
                    widestWidth = item.Width;
                }
            }
            ScreenResolutionItem oldRecommended = RecommendedScreenResolution;
            if (usingGPU || SupportedResolutions.Count == 0)
            {
                RecommendedScreenResolution = new ScreenResolutionItem("Recommended (Default)", 0, 0, 0, 1);
            }
            else
            {
                ScreenResolutionItem origResolution = DisplaySettingsHelper.GetCurrentResolution();
                double aspectRatio = origResolution.Height != 0 ? (double)origResolution.Width / (double)origResolution.Height : 0;
                double roundedAspectRatio = Math.Round(aspectRatio, 5);
                List<ScreenResolutionItem> resolutionsOfRightWidth = new List<ScreenResolutionItem>();
                foreach (ScreenResolutionItem item in SupportedResolutions)
                {
                    if (item.Width == widestWidth || ((item.Width == secondWidestWidth || item.Width == thirdWidestWidth) && item.Width >= 3 * widestWidth / 4))
                        resolutionsOfRightWidth.Add(item);
                }

                if (resolutionsOfRightWidth.Count > 0)
                {
                    //List<ScreenResolutionItem> resolutionsOfRightAspect = new List<ScreenResolutionItem>();
                    //foreach (ScreenResolutionItem item in resolutionsOfRightWidth)
                    //{
                    //    double itemAspectRatio = item.Height != 0 ? (double)item.Width / (double)item.Height : 0;
                    //    double roundedItemAspectRatio = Math.Round(itemAspectRatio, 5);
                    //    if (roundedItemAspectRatio == roundedAspectRatio)
                    //        resolutionsOfRightAspect.Add(item);
                    //}
                    //if (resolutionsOfRightAspect.Count == 0)
                    //{
                    //    double bestAspectRatio = resolutionsOfRightWidth[0].Height != 0 ? (double)resolutionsOfRightWidth[0].Width / (double)resolutionsOfRightWidth[0].Height : 0;
                    //    double roundedBestAspectRatio = Math.Round(bestAspectRatio, 5);
                    //    foreach (ScreenResolutionItem item in resolutionsOfRightWidth)
                    //    {
                    //        double itemAspectRatio = item.Height != 0 ? (double)item.Width / (double)item.Height : 0;
                    //        double roundedItemAspectRatio = Math.Round(itemAspectRatio, 5);
                    //        if (roundedItemAspectRatio == bestAspectRatio)
                    //            resolutionsOfRightAspect.Add(item);
                    //        else
                    //            break;
                    //    }
                    //}
                    resolutionsOfRightWidth.Sort((i1, i2) =>
                    {
                        double item1AspectRatio = i1.Height != 0 ? (double)i1.Width / (double)i1.Height : 0;
                        double roundedItem1AspectRatio = Math.Round(item1AspectRatio, 5);
                        double item2AspectRatio = i2.Height != 0 ? (double)i2.Width / (double)i2.Height : 0;
                        double roundedItem2AspectRatio = Math.Round(item2AspectRatio, 5);
                        long d1 = (long)(Math.Round(Math.Abs(roundedItem1AspectRatio - roundedAspectRatio), 5) * 10000);
                        long d2 = (long)(Math.Round(Math.Abs(roundedItem2AspectRatio - roundedAspectRatio), 5) * 10000);
                        if (d1 != d2)
                            return Convert.ToInt32(d1 - d2);
                        if (i1.Width != i2.Width)
                            return -1 * ((int)i1.Width - (int)i2.Width);
                        if (i1.RefreshRate != i2.RefreshRate)
                            return -1 * ((int)i1.RefreshRate - (int)i2.RefreshRate);
                        return 0;
                    });

                    uint width = resolutionsOfRightWidth[0].Width;
                    uint height = resolutionsOfRightWidth[0].Height;
                    uint frequency = resolutionsOfRightWidth[0].RefreshRate;
                    if (width == origResolution.Width && height == origResolution.Height)
                        RecommendedScreenResolution = new ScreenResolutionItem("Recommended (Default)", 0, 0, 0, 1);
                    else
                        RecommendedScreenResolution = new ScreenResolutionItem("Recommended (" + width + "x" + height + " @ " + frequency + " Hz)", width, height, frequency, 1);

                    //if (resolutionsOfRightAspect.Count > 0)
                    //{
                    //    resolutionsOfRightAspect.Sort((i1, i2) =>
                    //    {
                    //        return -1 * ((int)i1.RefreshRate - (int)i2.RefreshRate);
                    //    });
                    //}
                }
            }
            if (oldRecommended != null && RecommendedScreenResolution != null && oldRecommended != RecommendedScreenResolution)
            {
                int idx = ScreenResolutionItems.IndexOf(oldRecommended);
                if (idx >= 0)
                    ScreenResolutionItems[idx] = RecommendedScreenResolution;
            }
#endif
        }

        public static void SaveScreenResolution()
        {
#if WINDOWS || WINDOWS_AVALONIA
            DisplaySettingsHelper.SaveOriginalResolution();
#endif
        }

        public static uint CustomScreenResolutionWidth = 0;
        public static uint CustomScreenResolutionHeight = 0;
        public static uint CustomScreenResolutionRefreshRate = 0;
        public static uint CustomScreenResolutionPriority = 1;

        public static void ChangeToCustomScreenResolution()
        {
            if (CustomScreenResolutionPriority == 1 && RecommendedScreenResolution != null)
                ChangeScreenResolution(RecommendedScreenResolution.Width, RecommendedScreenResolution.Height, RecommendedScreenResolution.RefreshRate);
            else if (CustomScreenResolutionPriority == 0)
                ChangeScreenResolution(CustomScreenResolutionWidth, CustomScreenResolutionHeight, CustomScreenResolutionRefreshRate);
        }

        public static void ChangeScreenResolution(uint requestedWidth, uint requestedHeight, uint requestedRefreshRate)
        {
#if WINDOWS || WINDOWS_AVALONIA
            try
            {
                bool fullScreen = !WindowedMode;
                if (fullScreen)
                {
                    if (requestedWidth > 0 && requestedHeight > 0)
                    {
                        bool found = false;
                        foreach (ScreenResolutionItem ri in ScreenResolutionItems)
                        {
                            if (ri.Width == requestedWidth && ri.Height == requestedHeight && ri.RefreshRate == requestedRefreshRate)
                            {
                                found = true;
                                break;
                            }
                        }
                        if (found)
                        {
                            DisplaySettingsHelper.ChangeResolution(requestedWidth, requestedHeight, requestedRefreshRate);
                            ScreenResolutionChanged = true;
                        }
                        else
                        {
                            MaybeWriteGHLog("Could not find the requested custom screen resolution of " + requestedWidth + "x" + requestedHeight + " @ " + requestedRefreshRate + " Hz in the list of acceptable resolutions.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("Resolution change failed: " + ex.Message);
            }
#endif
        }

        public static void RevertScreenResolution()
        {
#if WINDOWS || WINDOWS_AVALONIA
            if (ScreenResolutionChanged)
            {
                try
                {
                    DisplaySettingsHelper.RestoreResolution();
                    ScreenResolutionChanged = false;
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Resolution restore failed: " + ex.Message);
                }
            }
#endif
        }

#if ANDROID
        private static AndroidDisplayListener _androidDisplayListener = null;
#else
        private static void DeviceDisplay_MainDisplayInfoChanged(object sender, DisplayInfoChangedEventArgs e)
        {
            if (e == null)
                return;
            HandleDisplayChanged((float)e.DisplayInfo.Density, e.DisplayInfo.RefreshRate);
        }
#endif

        private static void SubscribeToDisplayChanges()
        {
#if ANDROID
            // WORKAROUND(WA-MAUI-0041): MainDisplayInfoChanged re-reads the display at every tilt sensor event on Android
            _androidDisplayListener?.Stop();
            _androidDisplayListener = AndroidDisplayListener.Start(HandleDisplayChanged);
#else
            DeviceDisplay.MainDisplayInfoChanged += DeviceDisplay_MainDisplayInfoChanged;
#endif
        }

        private static void UnsubscribeFromDisplayChanges()
        {
#if ANDROID
            _androidDisplayListener?.Stop();
            _androidDisplayListener = null;
#else
            DeviceDisplay.MainDisplayInfoChanged -= DeviceDisplay_MainDisplayInfoChanged;
#endif
        }

        private static void HandleDisplayChanged(float density, float rate)
        {
            DisplayDensity = density;
            /* A platform reporting no rate falls back to 60 Hz */
            DisplayRefreshRate = rate > 0 ? rate : 60.0f;
#if IOS
            /* The display cadence may have changed (e.g., ProMotion switch);
             * re-sample from CADisplayLink on the next frame */
            Interlocked.Exchange(ref _refreshRateSampled, 0);
#elif ANDROID
            /* Re-query the actual display rate directly */
            /* Once measured, the Choreographer cadence follows rate changes itself */
            if (Interlocked.CompareExchange(ref _choreographerRefreshMeasured, 0, 0) == 0)
                PlatformRefreshRate = DisplayInfoAndroid.GetRefreshRateHz();
#elif GNH_AVALONIA
            /* GHAvaloniaDeviceDisplay and GHAvaloniaFrameLoop already push the measured values */
#endif
            /* A 180-degree rotation moves the rounded corners without changing the page's size */
            GamePage gamePage = CurrentGamePage;
            if (gamePage != null)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        gamePage.RefreshScreenCorners();
                    }
                    catch (Exception ex)
                    {
                        ReportCaughtException(ex);
                    }
                });
            }
        }

        public static void SaveWindowPosition()
        {
#if WINDOWS
            if(WindowsXamlWindow != null && WindowedMode)
            {
                //var handle = WinRT.Interop.WindowNative.GetWindowHandle(WindowsXamlWindow);
                //var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(handle);
                //var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);
                var appWindow = WindowsXamlWindow.AppWindow;
                bool isMaximized = false;
                var presenter = appWindow?.Presenter as Microsoft.UI.Windowing.OverlappedPresenter;
                if (presenter != null)
                {
                    if (presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized)
                    {
                        isMaximized = true;
                    }
                }

                if (appWindow != null)
                {
                    try
                    {
                        Preferences.Set("WindowedSizeDisplayDensity", DisplayDensity);
                        Preferences.Set("WindowedSizeIsMaximized", isMaximized);
                        if (!isMaximized)
                        {
                            Preferences.Set("WindowedSizeX", appWindow.Position.X);
                            Preferences.Set("WindowedSizeY", appWindow.Position.Y);
                            Preferences.Set("WindowedSizeWidth", appWindow.Size.Width);
                            Preferences.Set("WindowedSizeHeight", appWindow.Size.Height);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                }
            }
#endif
        }

        public static bool ScreenResolutionChanged { get; set; }

#if GNH_AVALONIA
        private static int _isFullScreenForced = -1; /* -1 until checked */
#endif

        /* The window opens fullscreen regardless of Windowed Mode: Steam's Gaming Mode sets SteamGamepadUI=1,
           or the app was started with --fullscreen. Avalonia only; WinUI honors neither. */
        public static bool IsFullScreenForced
        {
            get
            {
#if GNH_AVALONIA
                if (_isFullScreenForced < 0)
                {
                    bool res = false;
                    try
                    {
                        if (Environment.GetEnvironmentVariable("SteamGamepadUI") == "1")
                        {
                            res = true;
                        }
                        else
                        {
                            string[] args = Environment.GetCommandLineArgs();
                            if (args != null)
                            {
                                foreach (string arg in args)
                                {
                                    if (string.Equals(arg, "--fullscreen", StringComparison.OrdinalIgnoreCase))
                                    {
                                        res = true;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                    _isFullScreenForced = res ? 1 : 0;
                }
                return _isFullScreenForced == 1;
#else
                return false;
#endif
            }
        }

        public static float DisplayDensity
        {
            get
            {
                float res = Interlocked.CompareExchange(ref _displayDensity, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _displayDensity, value <= 0.0f ? 1.0f : value); }
        }
        public static float DisplayRefreshRate
        {
            //get { return Interlocked.CompareExchange(ref _displayRefreshRate, 0.0f, 0.0f); }
            set
            {
                Interlocked.Exchange(ref _displayRefreshRate, value <= 0.0f ? 1.0f : value);
                ReconcileRefreshRate();
            }
        }
        public static float PlatformRefreshRate
        {
            //get { return Interlocked.CompareExchange(ref _platformRefreshRate, 0.0f, 0.0f); }
            set
            {
                Interlocked.Exchange(ref _platformRefreshRate, value < 0.0f ? 0.0f : value);
                ReconcileRefreshRate();
            }
        }
        public static float ReconciledRefreshRate
        {
            get { return Interlocked.CompareExchange(ref _reconciledRefreshRate, 0.0f, 0.0f); }
        }
        public static int RoundedReconciledRefreshRate
        {
            get { return Interlocked.CompareExchange(ref _roundedReconciledRefreshRate, 0, 0); }
        }
        private static void ReconcileRefreshRate()
        {
            float platform = Interlocked.CompareExchange(ref _platformRefreshRate, 0.0f, 0.0f);
            float display = Interlocked.CompareExchange(ref _displayRefreshRate, 0.0f, 0.0f);
            float reconciled = platform > 0.0f ? platform : display;
            Interlocked.Exchange(ref _reconciledRefreshRate, reconciled);
            Interlocked.Exchange(ref _roundedReconciledRefreshRate, (int)Math.Round(reconciled));
        }

        /* The largest Screen Scale; a larger saved value counts as this */
        public const float MaximumCustomScreenScale = 2.5f;

        private static float _customScreenScale = 1.0f;
        public static float CustomScreenScale
        {
            get { return Interlocked.CompareExchange(ref _customScreenScale, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _customScreenScale, value <= 0.0f ? 1.0f : Math.Min(value, MaximumCustomScreenScale)); }
        }

        private static float _menuTextSizeScale = 1.0f;
        /* The Menu and Text Size setting: 1 to 2, applied on top of CustomScreenScale to menus, text windows and the message window */
        public static float MenuTextSizeScale
        {
            get { return Interlocked.CompareExchange(ref _menuTextSizeScale, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _menuTextSizeScale, value >= 1.0f && value <= 2.0f ? value : 1.0f); }
        }

        private static float _platformScreenScale = 1.0f;
        public static float PlatformScreenScale
        {
            get { return Interlocked.CompareExchange(ref _platformScreenScale, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _platformScreenScale, value <= 0.0f ? 1.0f : value); }
        }

        public static float TotalScreenScale
        {
            get { return DisplayDensity * PlatformScreenScale * CustomScreenScale; }
        }

        public static readonly List<ScreenScaleItem> ScreenScaleItems = new List<ScreenScaleItem>()
        {
            new ScreenScaleItem("Default", 0.0f),
            new ScreenScaleItem("50%", 0.5f),   /* 1f / 2f */
            new ScreenScaleItem("57%", 0.57f),  /* 4f / 7f */
            new ScreenScaleItem("60%", 0.6f),   /* 3f / 5f */
            new ScreenScaleItem("67%", 0.67f),  /* 2f / 3f */
            new ScreenScaleItem("70%", 0.70f),  /* 7f / 10f */
            new ScreenScaleItem("75%", 0.75f),  /* 3f / 4f */
            new ScreenScaleItem("80%", 0.80f),  /* 4f / 5f */
            new ScreenScaleItem("90%", 0.90f),  /* 9f / 10f */
            new ScreenScaleItem("100%", 1.0f),
            new ScreenScaleItem("111%", 1.11f), /* 10f / 9f */
            new ScreenScaleItem("125%", 1.25f), /* 5f / 4f */ 
            new ScreenScaleItem("133%", 1.33f), /* 4f / 3f */
            new ScreenScaleItem("143%", 1.43f), /* 10f / 7f */
            new ScreenScaleItem("150%", 1.50f), /* 3f / 2f */ 
            new ScreenScaleItem("167%", 1.67f), /* 5f / 3f */
            new ScreenScaleItem("175%", 1.75f), /* 7f / 4f */ 
            new ScreenScaleItem("200%", 2.0f),  /* 2f / 1f */
            new ScreenScaleItem("225%", 2.25f),
            new ScreenScaleItem("250%", 2.5f),
        };

        public static readonly List<ScreenScaleItem> MenuTextSizeScaleItems = new List<ScreenScaleItem>()
        {
            new ScreenScaleItem("100%", 1.0f),
            new ScreenScaleItem("110%", 1.1f),
            new ScreenScaleItem("120%", 1.2f),
            new ScreenScaleItem("130%", 1.3f),
            new ScreenScaleItem("140%", 1.4f),
            new ScreenScaleItem("150%", 1.5f),
            new ScreenScaleItem("160%", 1.6f),
            new ScreenScaleItem("170%", 1.7f),
            new ScreenScaleItem("180%", 1.8f),
            new ScreenScaleItem("190%", 1.9f),
            new ScreenScaleItem("200%", 2.0f),
        };

        public static ScreenResolutionItem RecommendedScreenResolution = null;
        public static readonly List<ScreenResolutionItem> SupportedResolutions = new List<ScreenResolutionItem>();
        public static readonly List<ScreenResolutionItem> ScreenResolutionItems = new List<ScreenResolutionItem>();
    }

    public class ScreenScaleItem
    {
        public readonly string DisplayName = "";
        public readonly float Value = 0.0f;
        public ScreenScaleItem(string displayName, float value)
        {
            DisplayName = displayName;
            Value = value;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class ScreenResolutionItem
    {
        public readonly string DisplayName = "";
        public readonly uint Width = 0;
        public readonly uint Height = 0;
        public readonly uint RefreshRate = 0;
        public readonly uint ListPriority = 0;
        public ScreenResolutionItem(string displayName, uint width, uint height, uint refreshRate, uint listPriority)
        {
            DisplayName = displayName;
            Width = width;
            Height = height;
            RefreshRate = refreshRate;  
            ListPriority = listPriority;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

#if WINDOWS
    public sealed class GHMonitor
    {
        private GHMonitor(IntPtr handle)
        {
            Handle = handle;
            var mi = new MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(mi);
            if (!GetMonitorInfo(handle, ref mi))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            DeviceName = mi.szDevice.ToString();
            Bounds = new RectInt32(mi.rcMonitor.left, mi.rcMonitor.top, mi.rcMonitor.right - mi.rcMonitor.left, mi.rcMonitor.bottom - mi.rcMonitor.top);
            WorkingArea = new RectInt32(mi.rcWork.left, mi.rcWork.top, mi.rcWork.right - mi.rcWork.left, mi.rcWork.bottom - mi.rcWork.top);
            IsPrimary = mi.dwFlags.HasFlag(MONITORINFOF.MONITORINFOF_PRIMARY);
        }

        public IntPtr Handle { get; }
        public bool IsPrimary { get; }
        public RectInt32 WorkingArea { get; }
        public RectInt32 Bounds { get; }
        public string DeviceName { get; }

        public static List<GHMonitor> All
        {
            get
            {
                var all = new List<GHMonitor>();
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, h, rc, p) =>
                {
                    all.Add(new GHMonitor(m));
                    return true;
                }, IntPtr.Zero);
                return all;
            }
        }

        public override string ToString() => DeviceName;
        public static IntPtr GetNearestFromWindow(IntPtr hwnd) => MonitorFromWindow(hwnd, MFW.MONITOR_DEFAULTTONEAREST);
        public static IntPtr GetDesktopMonitorHandle() => GetNearestFromWindow(GetDesktopWindow());
        public static IntPtr GetShellMonitorHandle() => GetNearestFromWindow(GetShellWindow());
        public static GHMonitor FromWindow(IntPtr hwnd, MFW flags = MFW.MONITOR_DEFAULTTONULL)
        {
            var h = MonitorFromWindow(hwnd, flags);
            return h != IntPtr.Zero ? new GHMonitor(h) : null;
        }

        [Flags]
        public enum MFW
        {
            MONITOR_DEFAULTTONULL = 0x00000000,
            MONITOR_DEFAULTTOPRIMARY = 0x00000001,
            MONITOR_DEFAULTTONEAREST = 0x00000002,
        }

        [Flags]
        public enum MONITORINFOF
        {
            MONITORINFOF_NONE = 0x00000000,
            MONITORINFOF_PRIMARY = 0x00000001,
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public MONITORINFOF dwFlags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr lParam);

        [DllImport("user32")]
        private static extern IntPtr GetDesktopWindow();

        [DllImport("user32")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, MFW flags);

        [DllImport("user32", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hmonitor, ref MONITORINFOEX info);
    }
#endif

#if ANDROID
    public static class DisplayInfoAndroid
    {
        public static float GetRefreshRateHz()
        {
            try
            {
                var activity = Platform.CurrentActivity ?? Android.App.Application.Context as Android.App.Activity;
                var windowManager = activity?.WindowManager;

#pragma warning disable CA1422 // Suppress platform API warning
                var display = windowManager?.DefaultDisplay;
#pragma warning restore CA1422

                // If available, use display.Mode (API 23+)
                return display?.RefreshRate ?? 60f; // Fallback to 60Hz
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                return 60f; // Fallback to 60Hz
            }
        }
    }
#endif
}
