using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
#if GNH_MAUI
#else
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Essentials;
#endif
using System.Runtime.InteropServices;
using GnollHackX;
using GnollHackX.Performance;

using Foundation;
using UIKit;
using StoreKit;
using GameController;
using System.IO;
using System.Threading.Tasks;

#if GNH_MAUI
namespace GnollHackM
#else
[assembly: Dependency(typeof(GnollHackX.iOS.PlatformService))]
namespace GnollHackX.iOS
#endif
{
    public class PlatformService : IPlatformService
    {
        public string GetVersionString()
        {
            NSObject ver = NSBundle.MainBundle.InfoDictionary["CFBundleShortVersionString"];
            return ver.ToString();
        }

        public bool IsRunningOnDesktop()
        {
            try
            {
                return NSProcessInfo.ProcessInfo?.IsiOSApplicationOnMac ?? false;
            }
            catch 
            { 
                return false;
            }
        }

        private const int TASK_VM_INFO = 22;

        [StructLayout(LayoutKind.Sequential)]
        private struct task_vm_info_data_t
        {
            public ulong virtual_size;
            public int region_count;
            public int page_size;

            public ulong resident_size;
            public ulong resident_size_peak;

            public ulong device;
            public ulong device_peak;

            public ulong internal_bytes;
            public ulong internal_peak;

            public ulong external_bytes;
            public ulong external_peak;

            public ulong reusable;
            public ulong reusable_peak;

            public ulong purgeable_volatile_pmap;
            public ulong purgeable_volatile_resident;
            public ulong purgeable_volatile_virtual;

            public ulong compressed;
            public ulong compressed_peak;
            public ulong compressed_lifetime;

            public ulong phys_footprint;

            /* TASK_VM_INFO_REV2 */
            public ulong min_address;
            public ulong max_address;
        }

        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern int mach_task_self();

        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern int task_info(
            int task,
            int flavor,
            ref task_vm_info_data_t info,
            ref uint count);

        public static ulong GetMemory()
        {
            var info = new task_vm_info_data_t();
            uint count = (uint)(Marshal.SizeOf<task_vm_info_data_t>() / sizeof(int));

            int result = task_info(
                mach_task_self(),
                TASK_VM_INFO,
                ref info,
                ref count);

            if (result != 0)
                return 0;

            return info.phys_footprint;
        }

        private const int KERN_SUCCESS = 0;
        private const int KERN_INVALID_ADDRESS = 1;
        private const int VM_REGION_BASIC_INFO_64 = 9;
        /* sizeof(struct vm_region_basic_info_64) / sizeof(int): 36 bytes under <mach/vm_region.h>'s pack(4) */
        private const int VM_REGION_BASIC_INFO_COUNT_64 = 9;
        private const int MaxAddressSpaceRegions = 20000;

        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern int vm_region_64(int task, ref UIntPtr address, out UIntPtr size, int flavor, [Out] int[] info, ref uint count, out int objectName);

        /* Walks the process's mapped regions; one kernel call per region, a few thousand in a game */
        public static bool TryGetAddressSpaceInfo(out GHAddressSpaceInfo result)
        {
            result = new GHAddressSpaceInfo();
            task_vm_info_data_t vmInfo = new task_vm_info_data_t();
            uint vmInfoCount = (uint)(Marshal.SizeOf<task_vm_info_data_t>() / sizeof(int));
            int task = mach_task_self();
            if (task_info(task, TASK_VM_INFO, ref vmInfo, ref vmInfoCount) != KERN_SUCCESS || vmInfo.max_address <= vmInfo.min_address)
                return false;

            GHAddressSpaceWalk walk = new GHAddressSpaceWalk(vmInfo.min_address, vmInfo.max_address);
            int[] regionInfo = new int[VM_REGION_BASIC_INFO_COUNT_64];
            bool isComplete = false;
            while (walk.RegionCount < MaxAddressSpaceRegions)
            {
                UIntPtr address = (UIntPtr)walk.NextAddress;
                UIntPtr size;
                int objectName;
                uint count = VM_REGION_BASIC_INFO_COUNT_64;
                int status = vm_region_64(task, ref address, out size, VM_REGION_BASIC_INFO_64, regionInfo, ref count, out objectName);
                /* KERN_INVALID_ADDRESS: nothing is mapped at or after the address */
                if (status != KERN_SUCCESS && status != KERN_INVALID_ADDRESS)
                    break;
                if (status == KERN_INVALID_ADDRESS || !walk.AddRegion(address.ToUInt64(), size.ToUInt64())
                    || walk.NextAddress >= vmInfo.max_address)
                {
                    isComplete = true;
                    break;
                }
            }
            result = walk.Finish(isComplete);
            return true;
        }

        public ulong GetUsedMemoryInBytes()
        {
            try
            {
                return GetMemory();
            }
            catch
            { 
                return 0; 
            }
        }

        public ulong GetDeviceMemoryInBytes()
        {
            try
            {
                NSProcessInfo info = NSProcessInfo.ProcessInfo;
                ulong memory = info.PhysicalMemory;
                return memory;
            }
            catch
            {
                return 0;
            }
        }

        /* No per-process exit records on this platform */
        public GHPreviousProcessExit GetPreviousProcessExit()
        {
            return null;
        }

        public ulong GetDeviceFreeDiskSpaceInBytes()
        {
            try
            {
                ulong freesize = NSFileManager.DefaultManager.GetFileSystemAttributes(Environment.GetFolderPath(Environment.SpecialFolder.Personal)).FreeSize;
                return freesize;
            }
            catch
            {
                return 0;
            }
        }

        public ulong GetDeviceTotalDiskSpaceInBytes()
        {
            try
            {
                ulong totalsize = NSFileManager.DefaultManager.GetFileSystemAttributes(Environment.GetFolderPath(Environment.SpecialFolder.Personal)).Size;
                return totalsize;
            }
            catch
            {
                return 0;
            }
        }

        public float GetPlatformScreenScale()
        {
            try
            {
                //var nativeScale = UIKit.UIScreen.MainScreen.NativeScale;
                //var scale = UIKit.UIScreen.MainScreen.Scale;

                //if (nativeScale == scale || nativeScale == 0 || scale == 0)
                //    return 1.0f;

                //float platformScale = (float)(scale / nativeScale);
                //return platformScale;
                return 1.0f;
            }
            catch
            {
                return 1.0f;
            }
        }

        public void CloseApplication()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                GHApp.AddSentryBreadcrumb("CloseApplication", GHConstants.SentryGnollHackGeneralCategoryName);
                RevertAnimatorDuration(true);
#if GNH_MAUI
                Environment.Exit(0);
#else
                /* Do nothing; fall back to Xamarin.Forms termination after this call */
#endif
            });
        }

        public Task<Stream> GetPlatformAssetsStreamAsync(string directory, string fileName)
        {
            return Task.Run(() => GetPlatformAssetsStream(directory, fileName));
        }

        private Stream GetPlatformAssetsStream(string directory, string fileName)
        {
            string extension = Path.GetExtension(fileName);
            if (extension != null && extension.Length > 0)
                extension = extension.Substring(1); /* Remove . from the start */
            string fname = Path.GetFileNameWithoutExtension(fileName);
            string fullFilePath = NSBundle.MainBundle.PathForResource(fname, extension, directory);
            return File.OpenRead(fullFilePath);
        }

        public void SetStatusBarHidden(bool ishidden)
        {
#if GNH_MAUI
            GnollHackM.Platforms.iOS.StatusBarVisibility.SetHidden(ishidden);
#else
            UIApplication.SharedApplication.StatusBarHidden = ishidden;
#endif
        }

        public bool GetStatusBarHidden()
        {
#if GNH_MAUI
            return GnollHackM.Platforms.iOS.StatusBarVisibility.IsHidden();
#else
            return UIApplication.SharedApplication.StatusBarHidden;
#endif
        }

        public float GetAnimatorDurationScaleSetting()
        {
            return 1.0f;
        }
        public float GetCurrentAnimatorDurationScale()
        {
            return 1.0f;
        }

        public float GetTransitionAnimationScaleSetting()
        {
            return 1.0f;
        }

        public float GetWindowAnimationScaleSetting()
        {
            return 1.0f;
        }

        public bool IsRemoveAnimationsOn()
        {
            var scale1 = GetAnimatorDurationScaleSetting();
            var scale2 = GetTransitionAnimationScaleSetting();
            var scale3 = GetWindowAnimationScaleSetting();

            return scale1 == 0 && scale2 == 0 && scale3 == 0;
        }
        public void OverrideAnimatorDuration()
        {

        }
        public void RevertAnimatorDuration(bool isfinal)
        {

        }

        public async Task RequestAppReview(ContentPage page)
        {
            try
            {
                bool IsiOS10_3 = UIDevice.CurrentDevice.CheckSystemVersion(10, 3);
                bool IsiOS14_0 = UIDevice.CurrentDevice.CheckSystemVersion(14, 0);
                if (IsiOS10_3)
                {
                    if (IsiOS14_0)
                    {
                        UIWindow window = GetKeyWindow();
                        if (window != null)
                        {
                            UIWindowScene windowscene = window.WindowScene;
                            if (windowscene != null)
                            {
                                SKStoreReviewController.RequestReview(window.WindowScene);
                            }
                        }
                    }
                    else
                    {
                        SKStoreReviewController.RequestReview();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                //await page.DisplayAlertAsync("App Review Exception", "Exception occurred in App Review: " + ex.Message, "OK");
            }
            await System.Threading.Tasks.Task.Delay(50);
        }

        /* Key window of the connected window scene; UIApplicationDelegate.Window is null under the scene life cycle */
        private static UIWindow GetKeyWindow()
        {
            if (UIDevice.CurrentDevice.CheckSystemVersion(13, 0))
            {
                foreach (UIScene scene in UIApplication.SharedApplication.ConnectedScenes)
                {
                    if (scene is UIWindowScene windowScene)
                    {
                        foreach (UIWindow w in windowScene.Windows)
                        {
                            if (w.IsKeyWindow)
                                return w;
                        }
                    }
                }
            }
            return UIApplication.SharedApplication.KeyWindow;
        }

        public string GetBaseUrl()
        {
            return NSBundle.MainBundle.BundlePath;
        }
        public string GetAssetsPath()
        {
            return NSBundle.MainBundle.BundlePath;
        }

        public string GetCanonicalPath(string fileName)
        {
            try
            {
                NSFileManager fm = new NSFileManager();
                string destination = fm.GetSymbolicLinkDestination(fileName, out var error);
                return destination;
            }
            catch (Exception)
            {
                return fileName;
            }
        }

        public string GetAbsoluteOnDemandAssetPath(string assetPack)
        {
            return null;
        }

        public string GetAbsoluteOnDemandAssetPath(string assetPack, string relativeAssetPath)
        {
            return null;
        }

        public int FetchOnDemandPack(string pack)
        {
            return -2; /* No need to load */
        }

        public event EventHandler<AssetPackStatusEventArgs> OnDemandPackStatusNotification;

        private void OnDemandPackStatusNotified(object sender, AssetPackStatusEventArgs e)
        {
            OnDemandPackStatusNotification?.Invoke(this, e);
        }

        public void InitializePlatform()
        {
#if GNH_MAUI
            GHKeyboardLayout.Reader = new GHiOSKeyboardLayout();
#endif
        }

        // WORKAROUND(WA-IOS-0003): Mac iPad app window loses key status after modal navigation
        public void EnsureWindowFocus()
        {
            /* On Mac ("Designed for iPad"), the window can lose active status
             * after modal page navigation, causing buttons to not respond
             * to clicks. MakeKeyAndVisible handles UIKit-level window key
             * status; NSApplication.activateIgnoringOtherApps handles the
             * macOS-level app activation (making the app frontmost).
             * No-op on actual iOS devices. */
            try
            {
                if (NSProcessInfo.ProcessInfo?.IsiOSApplicationOnMac == true)
                {
                    UIApplication.SharedApplication?.KeyWindow?.MakeKeyAndVisible();

                    /* Activate at the macOS level via NSApplication ObjC runtime */
                    IntPtr nsAppClass = ObjCRuntime.Class.GetHandle("NSApplication");
                    if (nsAppClass != IntPtr.Zero)
                    {
                        IntPtr sharedApp = intptr_objc_msgSend(
                            nsAppClass, ObjCRuntime.Selector.GetHandle("sharedApplication"));
                        if (sharedApp != IntPtr.Zero)
                        {
                            void_objc_msgSend_bool(
                                sharedApp, ObjCRuntime.Selector.GetHandle("activateIgnoringOtherApps:"), true);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr intptr_objc_msgSend(IntPtr receiver, IntPtr selector);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern void void_objc_msgSend_bool(IntPtr receiver, IntPtr selector, bool arg1);

        public void HideKeyboard()
        {
            UIApplication.SharedApplication.KeyWindow.EndEditing(true);
        }

        public void SetAdjustResize(bool adjustResize)
        {

        }

        public void HideOsNavigationBar()
        {

        }
        public void ShowOsNavigationBar()
        {

        }

        public void CollectGarbage()
        {

        }

        public bool GetKeyboardConnected()
        {
            return GCKeyboard.CoalescedKeyboard != null;
        }

        /* NSProcessInfo thermal state (Fair maps to Light, Serious to Moderate) and
           low power mode; charging from UIDevice battery state. iOS exposes no
           battery temperature or headroom. */
        public GHThermalReading GetThermalReading()
        {
            GHThermalReading r = GHThermalProbe.Unknown;
            string thermalDetail = "thermalstate=n/a";
            string batteryDetail = "battery=n/a";
            try
            {
                NSProcessInfo info = NSProcessInfo.ProcessInfo;
                if (info != null)
                {
                    try
                    {
                        NSProcessInfoThermalState state = info.ThermalState;
                        switch (state)
                        {
                            case NSProcessInfoThermalState.Nominal:
                                r.Status = GHThermalStatus.Nominal;
                                break;
                            case NSProcessInfoThermalState.Fair:
                                r.Status = GHThermalStatus.Light;
                                break;
                            case NSProcessInfoThermalState.Serious:
                                r.Status = GHThermalStatus.Moderate;
                                break;
                            case NSProcessInfoThermalState.Critical:
                                r.Status = GHThermalStatus.Critical;
                                break;
                            default:
                                r.Status = GHThermalStatus.Unknown;
                                break;
                        }
                        thermalDetail = "thermalstate=" + ((int)state).ToString();
                    }
                    catch
                    {
                        r.Status = GHThermalStatus.Unknown;
                    }

                    try
                    {
                        r.IsLowPower = info.LowPowerModeEnabled;
                    }
                    catch
                    {
                        r.IsLowPower = false;
                    }
                }

                try
                {
                    UIDevice device = UIDevice.CurrentDevice;
                    if (device != null)
                    {
                        if (!device.BatteryMonitoringEnabled)
                            device.BatteryMonitoringEnabled = true;
                        UIDeviceBatteryState batteryState = device.BatteryState;
                        r.IsCharging = batteryState == UIDeviceBatteryState.Charging || batteryState == UIDeviceBatteryState.Full;
                        r.PowerStateKnown = batteryState != UIDeviceBatteryState.Unknown;
                        batteryDetail = "battery=" + ((int)batteryState).ToString();
                    }
                }
                catch
                {
                    r.IsCharging = false;
                }

                r.Detail = thermalDetail + " " + batteryDetail + " lowpower=" + (r.IsLowPower ? "on" : "off");
            }
            catch
            {
                r.Detail = null;
            }
            r.TimestampTicks = DateTime.UtcNow.Ticks;
            return r;
        }

        public bool SetSustainedPerformanceMode(bool enabled)
        {
            return false;
        }

        /* Background load: own CPU over the wall time since the previous call (NaN on
           the first call), the process's memory headroom from os_proc_available_memory
           (iOS 13+; AvailableMemoryPct stays NaN, since this is not system memory), and
           the memory warning count. Own CPU comes from Process.TotalProcessorTime, or
           from getrusage where that throws; the source is fixed on the first call. */
        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern UIntPtr os_proc_available_memory();

        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern int getrusage(int who, long[] usage);

        [DllImport("/usr/lib/libSystem.dylib")]
        private static extern int sysctlbyname([MarshalAs(UnmanagedType.LPStr)] string name, byte[] oldp, ref UIntPtr oldlenp, IntPtr newp, UIntPtr newlen);

        private const int RUSAGE_SELF = 0;
        private const int OwnCpuSourceUnknown = 0;
        private const int OwnCpuSourceProcess = 1;
        private const int OwnCpuSourceRusage = 2;
        private const int OwnCpuSourceNone = 3;

        private readonly object _loadSampleLock = new object();
        private readonly long[] _rusageBuffer = new long[18];   /* struct rusage, 144 bytes */
        private System.Diagnostics.Process _loadProcess = null;
        private int _ownCpuSource = OwnCpuSourceUnknown;
        private bool _availableMemoryUnsupported = false;
        private long _loadLastCpuTicks = -1;
        private long _loadLastTimestamp = 0;

        private bool TryReadProcessCpuTicks(out long cpuTicks)
        {
            cpuTicks = 0;
            try
            {
                if (_loadProcess == null)
                    _loadProcess = System.Diagnostics.Process.GetCurrentProcess();
                _loadProcess.Refresh();
#pragma warning disable CA1416 // Not supported on iOS in some runtimes; guarded
                cpuTicks = _loadProcess.TotalProcessorTime.Ticks;
#pragma warning restore CA1416
                return true;
            }
            catch
            {
                return false;
            }
        }

        /* User + system time from getrusage; timeval is { long tv_sec; int tv_usec; } */
        private bool TryReadRusageCpuTicks(out long cpuTicks)
        {
            cpuTicks = 0;
            try
            {
                if (getrusage(RUSAGE_SELF, _rusageBuffer) != 0)
                    return false;
                long userUsec = _rusageBuffer[0] * 1000000L + (int)(_rusageBuffer[1] & 0xFFFFFFFFL);
                long systemUsec = _rusageBuffer[2] * 1000000L + (int)(_rusageBuffer[3] & 0xFFFFFFFFL);
                cpuTicks = (userUsec + systemUsec) * 10L;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private bool TryReadOwnCpuTicks(out long cpuTicks)
        {
            cpuTicks = 0;
            if (_ownCpuSource == OwnCpuSourceUnknown)
            {
                if (TryReadProcessCpuTicks(out cpuTicks))
                    _ownCpuSource = OwnCpuSourceProcess;
                else if (TryReadRusageCpuTicks(out cpuTicks))
                    _ownCpuSource = OwnCpuSourceRusage;
                else
                    _ownCpuSource = OwnCpuSourceNone;
                return _ownCpuSource != OwnCpuSourceNone;
            }
            if (_ownCpuSource == OwnCpuSourceProcess)
                return TryReadProcessCpuTicks(out cpuTicks);
            if (_ownCpuSource == OwnCpuSourceRusage)
                return TryReadRusageCpuTicks(out cpuTicks);
            return false;
        }

        public bool TryGetSystemLoadSample(ref GHSystemLoadSample sample)
        {
            lock (_loadSampleLock)
            {
                try
                {
                    bool any = false;
                    long nowTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    long cpuTicks;
                    if (TryReadOwnCpuTicks(out cpuTicks))
                    {
                        if (_loadLastCpuTicks >= 0 && nowTimestamp > _loadLastTimestamp)
                        {
                            double wallTicks = (nowTimestamp - _loadLastTimestamp) * (double)TimeSpan.TicksPerSecond / System.Diagnostics.Stopwatch.Frequency;
                            double capacity = wallTicks * Math.Max(1, Environment.ProcessorCount);
                            if (capacity > 0)
                                sample.OwnCpuPct = (float)Math.Min(100.0, Math.Max(0.0, (cpuTicks - _loadLastCpuTicks) * 100.0 / capacity));
                        }
                        _loadLastCpuTicks = cpuTicks;
                        _loadLastTimestamp = nowTimestamp;
                        any = true;
                    }

                    if (!_availableMemoryUnsupported)
                    {
                        try
                        {
                            ulong available = os_proc_available_memory().ToUInt64();
                            if (available > 0)
                            {
                                sample.AvailableMemoryMB = (long)(available / (1024UL * 1024UL));
                                any = true;
                            }
                        }
                        catch
                        {
                            _availableMemoryUnsupported = true;
                        }
                    }

                    sample.MemoryPressureEvents = System.Threading.Interlocked.CompareExchange(ref GHApp.MemoryPressureEventCount, 0, 0);
                    sample.TimestampTicks = DateTime.UtcNow.Ticks;
                    return any;
                }
                catch
                {
                    return false;
                }
            }
        }

        public bool TryCollectProcessInterval(bool begin, List<GHProcessLoad> rows, out float otherGpuPct)
        {
            otherGpuPct = float.NaN;
            return false;
        }

        /* The assumed corners of an iPad with a rounded display, as seen from the content of a page that fills the window.
           False on every other device: an iPhone's safe area keeps content clear of the corners unless Edge to Edge is on,
           and an iPad with square corners has no home indicator and so no bottom inset. */
        public bool GetDisplayCornerInfo(object page, out GHDisplayCornerInfo info)
        {
            info = new GHDisplayCornerInfo();
#if GNH_MAUI
            try
            {
                /* A page under a full-screen modal page, or one not shown yet, has no window of its own */
                UIView view = (page as Microsoft.Maui.Controls.Page)?.Handler?.PlatformView as UIView;
                UIWindow window = view?.Window ?? GetKeyWindow();
                if (window == null)
                    return false;
                UIEdgeInsets safeArea = window.SafeAreaInsets;
                UIScreen screen = window.WindowScene?.Screen;
                CoreGraphics.CGSize points = screen?.Bounds.Size ?? CoreGraphics.CGSize.Empty;
                CoreGraphics.CGSize pixels = screen?.NativeBounds.Size ?? CoreGraphics.CGSize.Empty;
                string model = Microsoft.Maui.Devices.DeviceInfo.Model;
                float zoom = GHScreenCorners.GetIPadDisplayZoomFactor(Math.Max(points.Width, points.Height), Math.Max(pixels.Width, pixels.Height));

                float radius = 0f;
#if DEBUG
                radius = GHScreenCorners.DebugSimulatedRadiusDp;
#endif
                bool isEstimated = radius <= 0f;
                if (isEstimated)
                {
                    if (UIDevice.CurrentDevice.UserInterfaceIdiom != UIUserInterfaceIdiom.Pad || IsRunningOnDesktop() || safeArea.Bottom <= 0)
                        return false;
                    // WORKAROUND(WA-IOS-0006): iPadOS does not report the display's corner radius
                    radius = GHScreenCorners.GetIPadCornerRadius(model) * zoom;
                }

                /* With Edge to Edge on, the pages cancel the safe area and their content fills the window */
                UIEdgeInsets insets = GHApp.Edge2Edge ? UIEdgeInsets.Zero : safeArea;
                float width = (float)window.Bounds.Width;
                float height = (float)window.Bounds.Height;
                info = GHScreenCornerGeometry.CornersAtDisplayRect(0f, 0f, width, height, radius, (float)insets.Left, (float)insets.Top,
                    width - (float)insets.Right, height - (float)insets.Bottom, 1f);
                info.IsEstimated = isEstimated;

                string logLine = FormattableString.Invariant($"Display corners: window={width}x{height}, safeArea={(double)safeArea.Top},{(double)safeArea.Left},{(double)safeArea.Bottom},{(double)safeArea.Right}, ")
                    + FormattableString.Invariant($"model={model}, screen={(double)points.Width}x{(double)points.Height} pt, {(double)pixels.Width}x{(double)pixels.Height} px, zoom={zoom}, ")
                    + FormattableString.Invariant($"edge2edge={GHApp.Edge2Edge}, estimated={isEstimated}, radius={radius}");
                if (logLine != _lastCornerLog)
                {
                    _lastCornerLog = logLine;
                    GHApp.MaybeWriteGHLog(logLine);
                }
                return true;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GetDisplayCornerInfo: " + ex.Message);
                info = new GHDisplayCornerInfo();
                return false;
            }
#else
            return false;
#endif
        }

#if GNH_MAUI
        /* The last corners logged, so unchanged corners are not logged on every layout pass; UI thread only */
        private static string _lastCornerLog = null;
#endif

        private static string ReadSysctlString(string name)
        {
            try
            {
                UIntPtr length = UIntPtr.Zero;
                if (sysctlbyname(name, null, ref length, IntPtr.Zero, UIntPtr.Zero) != 0)
                    return null;
                ulong size = length.ToUInt64();
                if (size == 0 || size > 4096)
                    return null;
                byte[] buffer = new byte[size];
                if (sysctlbyname(name, buffer, ref length, IntPtr.Zero, UIntPtr.Zero) != 0)
                    return null;
                int count = (int)Math.Min(length.ToUInt64(), (ulong)buffer.Length);
                while (count > 0 && buffer[count - 1] == 0)
                    count--;
                return System.Text.Encoding.UTF8.GetString(buffer, 0, count);
            }
            catch
            {
                return null;
            }
        }

        private static void PutFingerprint(Dictionary<string, string> fingerprint, string key, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                fingerprint[key] = value.Trim();
        }

        public void AddEnvironmentFingerprint(Dictionary<string, string> fingerprint, bool refresh)
        {
            if (fingerprint == null)
                return;
            PutFingerprint(fingerprint, "os.build", ReadSysctlString("kern.osversion"));
            PutFingerprint(fingerprint, "hardware.logicalProcessors", GHEnvironmentFingerprint.FormatValue(Environment.ProcessorCount));
            try
            {
                ulong totalMem = GetDeviceMemoryInBytes();
                if (totalMem > 0)
                    PutFingerprint(fingerprint, "hardware.memoryGB", (totalMem / (1024.0 * 1024.0 * 1024.0)).ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
            catch
            {
            }
        }
    }
}