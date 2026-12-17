using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using GnollHackX;
using GnollHackX.Performance;
using Android;
using Java.IO;
using System.IO;
using Xamarin.Google.Android.Play.Core.Review;
using Xamarin.Google.Android.Play.Core.Review.Model;
using Xamarin.Google.Android.Play.Core.Tasks;
using Xamarin.Google.Android.Play.Core.Review.Testing;

#if !GNH_MAUI
using Xamarin.Forms;
using Xamarin.Google.Android.Play.Core.AssetPacks;
using System.Runtime.Remoting.Contexts;
using Xamarin.Essentials;
#endif
using System.Threading.Tasks;
using System.Threading;
using Android.Util;
using AndroidX.Core.App;
using Android.Content.PM;
using Android.Views.InputMethods;
using Android.Provider;
using System.Linq.Expressions;
using Android.Content.Res;

#if GNH_MAUI
namespace GnollHackM
#else
[assembly: Dependency(typeof(GnollHackX.Droid.PlatformService))]
namespace GnollHackX.Droid
#endif
{
    public class PlatformService : IPlatformService
    {
        public string GetVersionString()
        {
            var context = Android.App.Application.Context;
            if (Build.VERSION.SdkInt >= Android.OS.BuildVersionCodes.Tiramisu)
            {
#pragma warning disable CA1416 // Supported on: 'android' 33.0 and later
                return context.PackageManager.GetPackageInfo(context.PackageName, PackageManager.PackageInfoFlags.Of(0L)).VersionName;
#pragma warning restore CA1416 // Supported on: 'android' 33.0 and later
            }
            else
            {
#pragma warning disable CS0618 // Type or member is obsolete
                return context.PackageManager.GetPackageInfo(context.PackageName, 0).VersionName;
#pragma warning restore CS0618 // Type or member is obsolete            }
            }
        }
        public ulong GetUsedMemoryInBytes()
        {
            try
            {
                //var activityManager = (ActivityManager)Platform.CurrentActivity.GetSystemService(Context.ActivityService);
                //var pid = Android.OS.Process.MyPid();
                //var memoryInfo = activityManager.GetProcessMemoryInfo(new int[] { pid })[0];
                //int totalPss = memoryInfo.TotalPss; // in KB
                //return (ulong)totalPss * 1024UL;
                var process = System.Diagnostics.Process.GetCurrentProcess();
                return (ulong)(process?.PrivateMemorySize64 ?? 0);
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
                var activityManager = Android.App.Application.Context.GetSystemService(Activity.ActivityService) as ActivityManager;
                var memoryInfo = new ActivityManager.MemoryInfo();
                activityManager.GetMemoryInfo(memoryInfo);

                long totalRam = memoryInfo.TotalMem;

                return (ulong)totalRam;
            }
            catch
            {
                return 0;
            }
        }

        public GHPreviousProcessExit GetPreviousProcessExit()
        {
#if GNH_MAUI
            if (!OperatingSystem.IsAndroidVersionAtLeast(30))
                return null;
            try
            {
                Context context = Android.App.Application.Context;
                ActivityManager activityManager = context.GetSystemService(Context.ActivityService) as ActivityManager;
                IList<ApplicationExitInfo> exitInfos = activityManager?.GetHistoricalProcessExitReasons(context.PackageName, 0, 1);
                if (exitInfos == null || exitInfos.Count == 0 || exitInfos[0] == null)
                    return null;
                ApplicationExitInfo exitInfo = exitInfos[0];
                byte[] summary = exitInfo.GetProcessStateSummary();
                GHPreviousProcessExit res = new GHPreviousProcessExit();
                res.Reason = exitInfo.Reason;
                res.Importance = exitInfo.Importance;
                res.TimestampUnixMs = exitInfo.Timestamp;
                res.StateSummary = summary != null && summary.Length > 0 ? Encoding.ASCII.GetString(summary) : null;
                return res;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GetPreviousProcessExit: " + ex.Message);
                return null;
            }
#else
            return null;
#endif
        }

        public bool IsRunningOnDesktop()
        {
            try
            {
                string str = DeviceInfo.Model?.ToLower();
                return str == "hpe device";
            }
            catch
            {
                return false;
            }
        }

        public ulong GetDeviceFreeDiskSpaceInBytes()
        {
            try
            {
                //Using StatFS
                var path = new StatFs(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData));
                long blockSize = path.BlockSizeLong;
                long avalaibleBlocks = path.AvailableBlocksLong;
                long freeSpace = blockSize * avalaibleBlocks;
                return (ulong)freeSpace;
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
                //Using StatFS
                var path = new StatFs(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData));
                long freeSpace = path.TotalBytes;
                return (ulong)freeSpace;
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
                // WORKAROUND(WA-MAUI-0017): Finishing the activity leaves MAUI in an unstable state on Android
                /* FinishAffinity seems to leave MAUI in an unstable state, so need to hard quit */
#if SENTRY
                // WORKAROUND(WA-SENTRY-0012): Sentry reports no Android process deaths other than native crashes and ANRs
                AndroidExitInfoReporter.MarkCloseApplication();
#endif
                try
                {
                    Process.KillProcess(Process.MyPid());
                }
                catch (Exception) 
                {
                    //GHApp.MaybeWriteGHLog(ex.Message);
                }
                /* Try also this way if KillProcess didn't work */
                Java.Lang.JavaSystem.Exit(0);

                /* KillProcess and JavaSystem.Exit both failed if we end up here */
                Microsoft.Maui.Controls.Application.Current.Quit();
#else
                MainActivity.CurrentMainActivity.FinishAffinity();
                MainActivity.CurrentMainActivity.Finish();
#endif
            });
        }

        public Task<Stream> GetPlatformAssetsStreamAsync(string directory, string fileName)
        {
            return System.Threading.Tasks.Task.Run(() => GetPlatformAssetsStream(directory, fileName));
        }

        private Stream GetPlatformAssetsStream(string directory, string fileName)
        {
            AssetManager assets = MainActivity.StaticAssets;
            string relativePath = string.IsNullOrEmpty(directory) ? fileName : Path.Combine(directory, fileName);
            return assets.Open(relativePath);
        }

        public void SetStatusBarHidden(bool ishidden)
        {

        }

        public bool GetStatusBarHidden()
        {
            return true;
        }

        public float GetAnimatorDurationScaleSetting()
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            var scaleName = Android.Provider.Settings.Global.AnimatorDurationScale;
            float scale = Android.Provider.Settings.Global.GetFloat(resolver, scaleName, 1.0f);
            return scale;
        }

        public float GetTransitionAnimationScaleSetting()
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            var scaleName = Android.Provider.Settings.Global.TransitionAnimationScale;
            float scale = Android.Provider.Settings.Global.GetFloat(resolver, scaleName, 1.0f);
            return scale;
        }

        public float GetWindowAnimationScaleSetting()
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            var scaleName = Android.Provider.Settings.Global.WindowAnimationScale;
            float scale = Android.Provider.Settings.Global.GetFloat(resolver, scaleName, 1.0f);
            return scale;
        }

        public bool IsRemoveAnimationsOn()
        {
            float scale1 = GetAnimatorDurationScaleSetting();
            float scale2 = GetTransitionAnimationScaleSetting();
            float scale3 = GetWindowAnimationScaleSetting();

            return scale1 == 0f && scale2 == 0f && scale3 == 0f;
        }

        public float GetCurrentAnimatorDurationScale()
        {
            float scale = -1.0f;
            try
            {
                var classForName = JNIEnv.FindClass("android/animation/ValueAnimator");
                var methodId = JNIEnv.GetStaticMethodID(classForName, "getDurationScale", "()F");

                scale = JNIEnv.CallStaticFloatMethod(classForName, methodId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
            return scale;
        }

        private bool _originalSet = false;
        private float _originalAnimationDurationScale = 1.0f;
        public void OverrideAnimatorDuration()
        {
            float scale = GetAnimatorDurationScaleSetting();

            if (scale == 1.0f)
                return;

            if (!_originalSet)
            {
                _originalAnimationDurationScale = scale;
                _originalSet = true;
            }

            try
            {
                var classForName = JNIEnv.FindClass("android/animation/ValueAnimator");
                var methodId = JNIEnv.GetStaticMethodID(classForName, "setDurationScale", "(F)V");

                JNIEnv.CallStaticVoidMethod(classForName, methodId, new JValue(1f));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }
        public void RevertAnimatorDuration(bool isfinal)
        {
            if (_originalSet && _originalAnimationDurationScale != 1.0f)
            {
                try
                {
                    var classForName = JNIEnv.FindClass("android/animation/ValueAnimator");
                    var methodId = JNIEnv.GetStaticMethodID(classForName, "setDurationScale", "(F)V");

                    float usedValue = !isfinal && _originalAnimationDurationScale == 0.0f ? 0.1f : _originalAnimationDurationScale; //Make sure that the value is not set to zero upon sleep just in case, since that seems to create problems
                    JNIEnv.CallStaticVoidMethod(classForName, methodId, new JValue(usedValue));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex.Message);
                }

                _originalSet = false;
                _originalAnimationDurationScale = 1.0f;
            }
        }

        IReviewManager _manager;
        TaskCompletionSource<bool> _tcs;
        TaskCompletionSource<bool> _tcs2 = null;
        public readonly object LogLock = new object();
        public List<string> Log = new List<string>();
        public TaskCompletionSource<bool> Tcs2 { get { return _tcs2; } set { _tcs2 = value; } }

        public async System.Threading.Tasks.Task RequestAppReview(ContentPage page)
        {
            lock(LogLock)
            {
                Log.Clear();
                Log.Add("Starting App Review");
            }

            Xamarin.Google.Android.Play.Core.Tasks.Task request = null;
            _manager = null;
            try
            {
                _tcs?.TrySetCanceled();
                _tcs = new TaskCompletionSource<bool>();
                _manager = ReviewManagerFactory.Create(MainActivity.CurrentMainActivity);
                if (_manager != null)
                {
                    request = _manager.RequestReviewFlow();
                    if (request != null)
                    {
                        var listener = new StoreReviewTaskCompleteListener(_manager, _tcs, this, false);
                        request.AddOnCompleteListener(listener);
                        lock (LogLock)
                        {
                            Log.Add("Awaiting");
                        }
                        await _tcs.Task;
                        if (_tcs2 != null)
                            await _tcs2.Task;
                    }
                }
            }
            catch(Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
            finally
            {
                if(_manager != null)
                    _manager.Dispose();
                if(request != null)
                    request.Dispose();
            }
            lock (LogLock)
            {
                Log.Add("Done");
            }

            string logs = "";
            lock (LogLock)
            {
                foreach (var log in Log)
                {
                    if (logs != "")
                        logs += ". ";
                    logs += log;
                }
                Log.Clear();
            }
            GHApp.MaybeWriteGHLog("App Review Log: " + logs);
        }

        public string GetBaseUrl()
        {
            return "file:///android_asset/";
        }
        public string GetAssetsPath()
        {

            return "file:///android_asset/";
        }

        public string GetCanonicalPath(string fileName)
        {
            try
            {
                Java.IO.File file = new Java.IO.File(fileName);
                return file.CanonicalPath;
            }
            catch (Exception) 
            {
                return fileName;
            }
        }

        public string GetAbsoluteOnDemandAssetPath(string assetPack)
        {
#if GNH_MAUI
            return null;
#else
            if (MainActivity.CurrentMainActivity == null || MainActivity.CurrentMainActivity.AssetPackManager == null)
                return null;

            var assetPackPath = MainActivity.CurrentMainActivity.AssetPackManager.GetPackLocation(assetPack);
            return assetPackPath?.AssetsPath() ?? null;
#endif
        }

        public string GetAbsoluteOnDemandAssetPath(string assetPack, string relativeAssetPath)
        {
#if GNH_MAUI
            return null;
#else
            if (MainActivity.CurrentMainActivity == null || MainActivity.CurrentMainActivity.AssetPackManager == null)
                return null;

            string assetsFolderPath = GetAbsoluteOnDemandAssetPath(assetPack);
            if (assetsFolderPath == null)
            {
                // asset pack is not ready
                return null;
            }

            string assetPath = Path.Combine(assetsFolderPath, relativeAssetPath);
            return assetPath;
#endif
        }

        public int FetchOnDemandPack(string pack)
        {
#if GNH_MAUI
            return 0;
#else
            if (MainActivity.CurrentMainActivity == null || MainActivity.CurrentMainActivity.AssetPackManager == null)
                return 2; /* No asset pack manager */

            var location = MainActivity.CurrentMainActivity.AssetPackManager.GetPackLocation(pack);
            if (location == null)
            {
                // TODO Figure out how to use the GetPackStates.
                try
                {
                    var states = MainActivity.CurrentMainActivity.AssetPackManager.GetPackStates(new string[] { pack });
                    // TODO add OnComplete Listeners to the Task returned by Fetch.
                    MainActivity.CurrentMainActivity.AssetPackManager.Fetch(new string[] { pack });
                    return 0;  /* Success */
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex.Message);
                    return 1;  /* Exception occurred */
                }
            }
            else
                return -1; /* Already loaded */
#endif
        }

        public event EventHandler<AssetPackStatusEventArgs> OnDemandPackStatusNotification;

        private void InitOnDemandPackStatusNotificationEventHandler()
        {
#if GNH_MAUI
#else
            MainActivity.CurrentMainActivity.OnDemandPackStatus += OnDemandPackStatusNotified;
#endif
        }

        private void OnDemandPackStatusNotified(object sender, AssetPackStatusEventArgs e)
        {
            OnDemandPackStatusNotification?.Invoke(this, e);
        }

        public void InitializePlatform()
        {
            InitOnDemandPackStatusNotificationEventHandler();
#if GNH_MAUI
            GHKeyboardLayout.Reader = new GHAndroidKeyboardLayout();
#endif
        }

        public void EnsureWindowFocus()
        {
        }

        public void HideKeyboard()
        {
            var context = Android.App.Application.Context;
            var inputMethodManager = context.GetSystemService(Android.Content.Context.InputMethodService) as InputMethodManager;
            if (inputMethodManager != null)
            {
                var activity = MainActivity.CurrentMainActivity;
                if(activity != null)
                {
                    var token = activity.CurrentFocus?.WindowToken;
                    inputMethodManager.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
                    activity.Window.DecorView.ClearFocus();
                }
            }
        }

        public void SetAdjustResize(bool adjustResize)
        {
            var activity = MainActivity.CurrentMainActivity;
            if (activity != null && activity.Window != null)
            {
                if (adjustResize)
                {
                    activity.Window.SetSoftInputMode(SoftInput.AdjustResize);
                }
                else
                {
                    activity.Window.SetSoftInputMode(SoftInput.AdjustUnspecified);
                }
            }
        }

        public void HideOsNavigationBar()
        {
#if GNH_MAUI
            Activity activity = MainActivity.CurrentMainActivity;
            if (activity == null)
                MainActivity.DefaultShowNavigationBar = false;
            else
                MainActivity.HideOsNavigationBar();
#endif
        }

        public void ShowOsNavigationBar()
        {
#if GNH_MAUI
            Activity activity = MainActivity.CurrentMainActivity;
            if (activity == null)
                MainActivity.DefaultShowNavigationBar = true;
            else
                MainActivity.ShowOsNavigationBar();
#endif
        }

        public void CollectGarbage()
        {
            var rt = Java.Lang.Runtime.GetRuntime();
            if (rt != null)
                rt.Gc();
        }

        public bool GetKeyboardConnected()
        {
            return MainActivity.IsHardKeyboardConnected;
        }

        /* Only reached behind the API 29 gate in GetThermalReading */
#pragma warning disable CA1416 // Supported on: 'android' 29.0 and later
        private static GHThermalStatus MapThermalStatus(ThermalStatus status)
        {
            switch (status)
            {
                case ThermalStatus.None:
                    return GHThermalStatus.Nominal;
                case ThermalStatus.Light:
                    return GHThermalStatus.Light;
                case ThermalStatus.Moderate:
                    return GHThermalStatus.Moderate;
                case ThermalStatus.Severe:
                    return GHThermalStatus.Severe;
                case ThermalStatus.Critical:
                case ThermalStatus.Emergency:
                case ThermalStatus.Shutdown:
                    return GHThermalStatus.Critical;
                default:
                    return GHThermalStatus.Unknown;
            }
        }
#pragma warning restore CA1416

        /* Thermal status and headroom from PowerManager (API 29 and 30 respectively),
           battery temperature and plug state from the sticky ACTION_BATTERY_CHANGED
           broadcast, power save mode from PowerManager. Each part fails independently
           to its Unknown/NaN value. */
        public GHThermalReading GetThermalReading()
        {
            GHThermalReading r = GHThermalProbe.Unknown;
            string thermalDetail = "thermalstatus=n/a";
            string headroomDetail = "headroom=n/a";
            string batteryDetail = "battery=n/a";
            try
            {
                var context = Android.App.Application.Context;
                var powerManager = context.GetSystemService(Android.Content.Context.PowerService) as PowerManager;
                if (powerManager != null)
                {
                    try
                    {
                        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
                        {
#pragma warning disable CA1416 // Supported on: 'android' 29.0 and later
                            ThermalStatus status = powerManager.CurrentThermalStatus;
#pragma warning restore CA1416
                            r.Status = MapThermalStatus(status);
                            thermalDetail = "thermalstatus=" + ((int)status).ToString();
                        }
                    }
                    catch
                    {
                        r.Status = GHThermalStatus.Unknown;
                    }

                    try
                    {
                        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
                        {
#pragma warning disable CA1416 // Supported on: 'android' 30.0 and later
                            r.HeadroomFraction = powerManager.GetThermalHeadroom(0);
#pragma warning restore CA1416
                            if (!float.IsNaN(r.HeadroomFraction))
                                headroomDetail = "headroom=" + r.HeadroomFraction.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                        }
                    }
                    catch
                    {
                        r.HeadroomFraction = float.NaN;
                    }

                    try
                    {
                        r.IsLowPower = powerManager.IsPowerSaveMode;
                    }
                    catch
                    {
                        r.IsLowPower = false;
                    }
                }

                try
                {
                    Intent batteryIntent = context.RegisterReceiver(null, new IntentFilter(Intent.ActionBatteryChanged));
                    if (batteryIntent != null)
                    {
                        int tenths = batteryIntent.GetIntExtra(BatteryManager.ExtraTemperature, -1);
                        r.BatteryTempC = tenths < 0 ? float.NaN : tenths / 10.0f;
                        int plugged = batteryIntent.GetIntExtra(BatteryManager.ExtraPlugged, 0);
                        r.IsCharging = plugged != 0;
                        r.PowerStateKnown = true;
                        batteryDetail = "battery=" + (float.IsNaN(r.BatteryTempC) ? "n/a" : r.BatteryTempC.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "C")
                            + " plugged=" + plugged.ToString();
                    }
                }
                catch
                {
                    r.BatteryTempC = float.NaN;
                    r.IsCharging = false;
                }

                r.Detail = thermalDetail + " " + headroomDetail + " " + batteryDetail + " powersave=" + (r.IsLowPower ? "on" : "off");
            }
            catch
            {
                r.Detail = null;
            }
            r.TimestampTicks = DateTime.UtcNow.Ticks;
            return r;
        }

        /* Window.setSustainedPerformanceMode (API 24) on the current activity, when the
           device supports it */
        public bool SetSustainedPerformanceMode(bool enabled)
        {
            try
            {
                if (Build.VERSION.SdkInt < BuildVersionCodes.N)
                    return false;
                var context = Android.App.Application.Context;
                var powerManager = context.GetSystemService(Android.Content.Context.PowerService) as PowerManager;
                if (powerManager == null)
                    return false;
#pragma warning disable CA1416 // Supported on: 'android' 24.0 and later
                if (!powerManager.IsSustainedPerformanceModeSupported)
                    return false;
                Activity activity = MainActivity.CurrentMainActivity;
                if (activity == null || activity.Window == null)
                    return false;
                activity.Window.SetSustainedPerformanceMode(enabled);
#pragma warning restore CA1416
                return true;
            }
            catch
            {
                return false;
            }
        }

        /* Background load: available memory and the low-memory flag from
           ActivityManager.MemoryInfo, own CPU from the process's elapsed CPU time over the
           wall time since the previous call (NaN on the first call), and the memory
           warning count. System CPU, disk and hard faults are not readable by an app. */
        private readonly object _loadSampleLock = new object();
        private ActivityManager _loadActivityManager = null;
        private ActivityManager.MemoryInfo _loadMemoryInfo = null;
        private long _loadLastCpuMs = -1;
        private long _loadLastTimestamp = 0;

        public bool TryGetSystemLoadSample(ref GHSystemLoadSample sample)
        {
            lock (_loadSampleLock)
            {
                try
                {
                    bool any = false;
                    long nowTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    try
                    {
                        if (_loadActivityManager == null)
                            _loadActivityManager = Android.App.Application.Context.GetSystemService(Android.Content.Context.ActivityService) as ActivityManager;
                        if (_loadMemoryInfo == null)
                            _loadMemoryInfo = new ActivityManager.MemoryInfo();
                        if (_loadActivityManager != null)
                        {
                            _loadActivityManager.GetMemoryInfo(_loadMemoryInfo);
                            long availMem = _loadMemoryInfo.AvailMem;
                            long totalMem = _loadMemoryInfo.TotalMem;
                            if (availMem >= 0)
                                sample.AvailableMemoryMB = availMem / (1024L * 1024L);
                            if (totalMem > 0 && availMem >= 0)
                                sample.AvailableMemoryPct = (float)(availMem * 100.0 / totalMem);
                            sample.LowMemory = _loadMemoryInfo.LowMemory;
                            any = true;
                        }
                    }
                    catch
                    {
                    }

                    try
                    {
                        long cpuMs = Android.OS.Process.ElapsedCpuTime;
                        if (_loadLastCpuMs >= 0 && nowTimestamp > _loadLastTimestamp)
                        {
                            double wallMs = (nowTimestamp - _loadLastTimestamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                            double capacity = wallMs * Math.Max(1, System.Environment.ProcessorCount);
                            if (capacity > 0)
                                sample.OwnCpuPct = (float)Math.Min(100.0, Math.Max(0.0, (cpuMs - _loadLastCpuMs) * 100.0 / capacity));
                        }
                        _loadLastCpuMs = cpuMs;
                        _loadLastTimestamp = nowTimestamp;
                        any = true;
                    }
                    catch
                    {
                    }

                    sample.MemoryPressureEvents = Interlocked.CompareExchange(ref GHApp.MemoryPressureEventCount, 0, 0);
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

        private static void PutFingerprint(Dictionary<string, string> fingerprint, string key, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                fingerprint[key] = value.Trim();
        }

        public void AddEnvironmentFingerprint(Dictionary<string, string> fingerprint, bool refresh)
        {
            if (fingerprint == null)
                return;
            try
            {
                PutFingerprint(fingerprint, "os.build", Build.VERSION.Incremental);
            }
            catch
            {
            }
            try
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
                {
#pragma warning disable CA1416 // Supported on: 'android' 23.0 and later
                    PutFingerprint(fingerprint, "os.securityPatch", Build.VERSION.SecurityPatch);
#pragma warning restore CA1416
                }
            }
            catch
            {
            }
            try
            {
                PutFingerprint(fingerprint, "os.fingerprint", Build.Fingerprint);
            }
            catch
            {
            }
            try
            {
                string soc = null;
                if (Build.VERSION.SdkInt >= BuildVersionCodes.S)
                {
#pragma warning disable CA1416 // Supported on: 'android' 31.0 and later
                    soc = Build.SocModel;
#pragma warning restore CA1416
                }
                if (string.IsNullOrWhiteSpace(soc) || string.Equals(soc, "unknown", StringComparison.OrdinalIgnoreCase))
                    soc = Build.Hardware;
                PutFingerprint(fingerprint, "hardware.soc", soc);
            }
            catch
            {
            }
            PutFingerprint(fingerprint, "hardware.logicalProcessors", GHEnvironmentFingerprint.FormatValue(System.Environment.ProcessorCount));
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

        /* The rounded corners of the page's window, measured from the corners of the page view's content rectangle. MAUI
           lays the page's content out inside padding on that view, which holds the cutout's safe-area inset. */
        public bool GetDisplayCornerInfo(object page, out GHDisplayCornerInfo info)
        {
            info = new GHDisplayCornerInfo();
#if GNH_MAUI
            if (!OperatingSystem.IsAndroidVersionAtLeast(30))
                return false;
            try
            {
                Android.Views.View view = (page as Microsoft.Maui.Controls.Page)?.Handler?.PlatformView as Android.Views.View;
                if (view == null)
                    return false;
                Android.Views.WindowInsets insets = view.RootWindowInsets;
                if (insets == null)
                    return false;

                int[] loc = new int[2];
                view.GetLocationInWindow(loc);
                float left = loc[0] + view.PaddingLeft;
                float top = loc[1] + view.PaddingTop;
                float right = loc[0] + view.Width - view.PaddingRight;
                float bottom = loc[1] + view.Height - view.PaddingBottom;
                float density = view.Resources?.DisplayMetrics?.Density ?? 1f;
                if (density <= 0f)
                    density = 1f;

#if DEBUG
                float simulatedRadiusDp = GHScreenCorners.DebugSimulatedRadiusDp;
                if (simulatedRadiusDp > 0f)
                {
                    /* A circle at each display corner, its center the radius away from both of the corner's edges */
                    info = GetEstimatedCornerInfo(view, simulatedRadiusDp * density, left, top, right, bottom, density);
                    info.IsEstimated = false;
                    return info.HasCorners;
                }
#endif

                if (OperatingSystem.IsAndroidVersionAtLeast(31))
                {
                    info.TopLeft = GetReportedCornerCircle(insets, Android.Views.RoundedCornerPosition.TopLeft, ScreenCornerPosition.TopLeft, left, top, right, bottom, density);
                    info.TopRight = GetReportedCornerCircle(insets, Android.Views.RoundedCornerPosition.TopRight, ScreenCornerPosition.TopRight, left, top, right, bottom, density);
                    info.BottomRight = GetReportedCornerCircle(insets, Android.Views.RoundedCornerPosition.BottomRight, ScreenCornerPosition.BottomRight, left, top, right, bottom, density);
                    info.BottomLeft = GetReportedCornerCircle(insets, Android.Views.RoundedCornerPosition.BottomLeft, ScreenCornerPosition.BottomLeft, left, top, right, bottom, density);
                }
                if (!info.HasCorners)
                {
                    // WORKAROUND(WA-ANDROID-0002): Samsung devices report no rounded corners
                    info = GetEstimatedCornerInfo(view, GHScreenCorners.EstimatedCornerRadiusDp * density, left, top, right, bottom, density);
                }
                return info.HasCorners;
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
        /* The window's reported corner at the given position, or a square corner when none is reported */
        [System.Runtime.Versioning.SupportedOSPlatform("android31.0")]
        private static GHCornerCircle GetReportedCornerCircle(Android.Views.WindowInsets insets, Android.Views.RoundedCornerPosition rcPosition,
            ScreenCornerPosition position, float left, float top, float right, float bottom, float density)
        {
            Android.Views.RoundedCorner rc = insets.GetRoundedCorner((int)rcPosition);
            if (rc == null || rc.Radius <= 0)
                return new GHCornerCircle(0f, 0f, 0f);
            Android.Graphics.Point center = rc.Center;
            if (center == null)
                return new GHCornerCircle(0f, 0f, 0f);
            return GHScreenCornerGeometry.ToContentCornerCircle(position, center.X, center.Y, rc.Radius, left, top, right, bottom, density);
        }

        /* The last estimate logged, so an unchanged estimate is not logged on every layout pass; UI thread only */
        private static string _lastEstimatedCornerLog = null;

        // WORKAROUND(WA-ANDROID-0002): Samsung devices report no rounded corners
        /* A circle of radiusPx at each corner of the display, as seen from the content rectangle (window pixels). The
           window metrics and the views can be in different coordinate spaces when the system scales the app, as Samsung
           does for games; the display rectangle is then scaled into the views' space. */
        [System.Runtime.Versioning.SupportedOSPlatform("android30.0")]
        private static GHDisplayCornerInfo GetEstimatedCornerInfo(Android.Views.View view, float radiusPx, float left, float top, float right,
            float bottom, float density)
        {
            GHDisplayCornerInfo info = new GHDisplayCornerInfo();
            Java.Lang.Object service = view.Context?.GetSystemService(Android.Content.Context.WindowService);
            Android.Views.IWindowManager wm = service == null ? null : Android.Runtime.Extensions.JavaCast<Android.Views.IWindowManager>(service);
            Android.Graphics.Rect display = wm?.MaximumWindowMetrics?.Bounds;
            Android.Graphics.Rect task = wm?.CurrentWindowMetrics?.Bounds;
            Android.Views.View root = view.RootView ?? view;
            if (display == null || task == null || display.Width() <= 0 || display.Height() <= 0 || task.Width() <= 0 || task.Height() <= 0
                || root.Width <= 0 || root.Height <= 0)
                return info;

            int[] rootOnScreen = new int[2];
            root.GetLocationOnScreen(rootOnScreen);

            /* A window letterboxed below a cutout is shorter than its task along one axis only, so the larger ratio is 1
               when both spaces agree and the scaling factor when they do not */
            double scale = Math.Max((double)root.Width / task.Width(), (double)root.Height / task.Height());
            scale = Math.Max(0.25, Math.Min(4.0, scale));
            if (Math.Abs(scale - 1.0) <= 0.01)
                scale = 1.0;

            float displayLeft = (float)(display.Left * scale) - rootOnScreen[0];
            float displayTop = (float)(display.Top * scale) - rootOnScreen[1];
            float displayRight = (float)(display.Right * scale) - rootOnScreen[0];
            float displayBottom = (float)(display.Bottom * scale) - rootOnScreen[1];
            info = GHScreenCornerGeometry.CornersAtDisplayRect(displayLeft, displayTop, displayRight, displayBottom, radiusPx,
                left, top, right, bottom, density);
            info.IsEstimated = true;

            string logLine = "Estimated corners: display=" + display.ToShortString() + ", task=" + task.ToShortString()
                + ", root=" + root.Width + "x" + root.Height + ", rootOnScreen=" + rootOnScreen[0] + "," + rootOnScreen[1]
                + ", content=" + left + "," + top + "," + right + "," + bottom
                + ", scale=" + scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + ", radiusPx=" + radiusPx.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            if (logLine != _lastEstimatedCornerLog)
            {
                _lastEstimatedCornerLog = logLine;
                GHApp.MaybeWriteGHLog(logLine);
            }
            return info;
        }
#endif

        /* A hardware key press, on the main thread. The physical key comes from the scan code (a Linux key code), else
           from the key code. Modifier keys set the modifier state; named keys go out as special keys and the rest as
           characters, each with its key identity, after a page that listens for physical keys has had the key. Right Alt
           is AltGr when the key types a character with it. Reserved keys return false. */
        public static bool HandleOnKeyDown([GeneratedEnum] Keycode keyCode, KeyEvent e)
        {
            if (e == null || (e.Flags & KeyEventFlags.Fallback) != 0)
                return false;
            UpdateModifierKey(keyCode, true, e.MetaState);
            if (IsReservedKey(keyCode, e))
                return false;
#if GNH_MAUI
            GHAndroidKeyboardLayout.NoteKeyEvent(e);
#endif

            GHPhysicalKey physicalKey = GetPhysicalKey(keyCode, e);
            bool shift = e.IsShiftPressed;
            bool ctrl = e.IsCtrlPressed;
            bool alt = e.IsAltPressed;
            if (KeyEvent.IsModifierKey(keyCode) || GHPhysicalKeys.IsModifier(physicalKey))
                return physicalKey != GHPhysicalKey.None && GHApp.SendPhysicalKey(physicalKey, true, null);
            GHApp.ShiftDown = shift;
            GHApp.CtrlDown = ctrl;
            GHApp.AltDown = alt;

            int character = CharacterOf(e.GetUnicodeChar(e.MetaState));
            if (physicalKey != GHPhysicalKey.None && GHApp.SendPhysicalKey(physicalKey, true, TextOf(character)))
                return true;
            if (GHPhysicalKeys.IsLock(physicalKey))
                return false;

            GHSpecialKey spkey = SpecialKeyOf(physicalKey);
            GHNamedKey namedKey = GHKeyIdentity.NamedKeyOf(physicalKey);
            if (!e.IsNumLockOn && GHPhysicalKeys.IsKeypad(physicalKey))
            {
                /* With Num Lock off a keypad key types its navigation key; its identity stays the keypad key */
                GHSpecialKey navigationKey = GHPhysicalKeys.KeypadAsNavigation(physicalKey);
                if (navigationKey != GHSpecialKey.None)
                    spkey = navigationKey;
            }
            if (spkey == GHSpecialKey.None)
            {
                spkey = SpecialKeyOfKeyCode(keyCode);
                namedKey = NamedKeyOfSpecialKey(spkey);
            }
            if (spkey != GHSpecialKey.None)
                return GHApp.SendSpecialKeyPress(spkey, ctrl, alt, shift, GHKeyIdentity.FromNamed(namedKey, ModifiersOf(shift, ctrl, alt), physicalKey));

            switch (keyCode)
            {
                case Keycode.Escape:
                    return GHApp.SendSpecialKeyPress(GHSpecialKey.Escape, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, "\u001B", shift, ctrl, alt));
                case Keycode.Tab:
                    return GHApp.SendSpecialKeyPress(GHSpecialKey.Tab, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, "\t", shift, ctrl, alt));
                case Keycode.Enter:
                    return GHApp.SendSpecialKeyPress(GHSpecialKey.Enter, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, "\r", shift, ctrl, alt));
                case Keycode.Space:
                    return GHApp.SendSpecialKeyPress(GHSpecialKey.Space, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, " ", shift, ctrl, alt));
                default:
                    break;
            }

            if (character == (int)'$' || character == (int)'¢')
                return GHApp.SendKeyPress((int)'$', false, false, GHKeyIdentity.FromCharacter('$', false, false, shift, physicalKey));

            MetaKeyStates metaState = e.MetaState;
            bool altGr = alt && !ctrl && character > 0
                && (metaState & MetaKeyStates.AltRightOn) != 0 && (metaState & MetaKeyStates.AltLeftOn) == 0;
            if ((ctrl || alt) && !altGr)
            {
                if (keyCode >= Keycode.A && keyCode <= Keycode.Z)
                {
                    int letter = (int)'a' + (keyCode - Keycode.A);
                    int identityLetter = shift ? char.ToUpperInvariant((char)letter) : letter;
                    /* Ctrl+Alt with a letter that has no AltGr character is Alt with the letter */
                    bool identityCtrl = ctrl && !alt;
                    return GHApp.SendKeyPress(ctrl ? letter : identityLetter, ctrl, alt, GHKeyIdentity.FromCharacter(identityLetter, identityCtrl, alt, shift, physicalKey));
                }

                /* The character of the key under Shift alone, so that Alt+Shift+1 is Alt with ! */
                int baseCharacter = CharacterOf(e.GetUnicodeChar(shift ? (MetaKeyStates.ShiftOn | MetaKeyStates.ShiftLeftOn) : MetaKeyStates.None));
                GHKeyIdentity identity;
                if (baseCharacter >= 0x20)
                    identity = GHKeyIdentity.FromCharacter(baseCharacter, ctrl, alt, shift, physicalKey);
                else if (GHPhysicalKeys.IsAlphanumericBlock(physicalKey))
                    identity = GHKeyIdentity.From(physicalKey, null, shift, ctrl, alt);
                else
                    return false;
                if (identity.CodePoint <= 0)
                    return false;
                return GHApp.SendKeyPress(identity.CodePoint, ctrl, alt, identity);
            }

            if (character <= 0)
                return false;
            return GHApp.SendKeyPress(character, false, false, GHKeyIdentity.From(physicalKey, TextOf(character), shift, false, false));
        }

        /* A hardware key release, on the main thread: clears a released modifier and sends the release to a page that
           listens for physical keys */
        public static bool HandleOnKeyUp([GeneratedEnum] Keycode keyCode, KeyEvent e)
        {
            if (e == null || (e.Flags & KeyEventFlags.Fallback) != 0)
                return false;
            UpdateModifierKey(keyCode, false, e.MetaState);
            if (IsReservedKey(keyCode, e))
                return false;
            GHPhysicalKey physicalKey = GetPhysicalKey(keyCode, e);
            return physicalKey != GHPhysicalKey.None && GHApp.SendPhysicalKey(physicalKey, false, null);
        }

        /* Keys the system keeps: Back, Home, App Switch, assistant, volume, power, brightness and media keys and the
           other system keys except the system navigation keys, the Meta (Search) key and everything typed with it, and
           Alt+Tab */
        private static bool IsReservedKey(Keycode keyCode, KeyEvent e)
        {
            if (e.IsMetaPressed)
                return true;
            switch (keyCode)
            {
                case Keycode.Back:
                case Keycode.Home:
                case Keycode.AppSwitch:
                case Keycode.Search:
                case Keycode.MetaLeft:
                case Keycode.MetaRight:
                case Keycode.Assist:
                case Keycode.VoiceAssist:
                case Keycode.AllApps:
                case Keycode.Notification:
                case Keycode.Power:
                case Keycode.Sleep:
                case Keycode.SoftSleep:
                case Keycode.Wakeup:
                case Keycode.BrightnessUp:
                case Keycode.BrightnessDown:
                case Keycode.VolumeUp:
                case Keycode.VolumeDown:
                case Keycode.VolumeMute:
                case Keycode.Mute:
                case Keycode.MediaPlay:
                case Keycode.MediaPause:
                case Keycode.MediaPlayPause:
                case Keycode.MediaStop:
                case Keycode.MediaNext:
                case Keycode.MediaPrevious:
                case Keycode.MediaRewind:
                case Keycode.MediaFastForward:
                case Keycode.MediaRecord:
                case Keycode.MediaClose:
                case Keycode.MediaEject:
                case Keycode.MediaAudioTrack:
                case Keycode.MediaSkipForward:
                case Keycode.MediaSkipBackward:
                case Keycode.MediaStepForward:
                case Keycode.MediaStepBackward:
                case Keycode.MediaTopMenu:
                case Keycode.Headsethook:
                case Keycode.Camera:
                case Keycode.Focus:
                    return true;
                case Keycode.SystemNavigationUp:
                case Keycode.SystemNavigationDown:
                case Keycode.SystemNavigationLeft:
                case Keycode.SystemNavigationRight:
                    return false;
                case Keycode.Tab:
                    return e.IsAltPressed;
                default:
                    return e.IsSystem;
            }
        }

        /* Shift, Ctrl and Alt follow their own keys; a release leaves the modifier down while the key of the other side
           is held */
        private static void UpdateModifierKey(Keycode keyCode, bool isDown, MetaKeyStates metaState)
        {
            switch (keyCode)
            {
                case Keycode.ShiftLeft:
                    GHApp.ShiftDown = isDown || (metaState & MetaKeyStates.ShiftRightOn) != 0;
                    break;
                case Keycode.ShiftRight:
                    GHApp.ShiftDown = isDown || (metaState & MetaKeyStates.ShiftLeftOn) != 0;
                    break;
                case Keycode.CtrlLeft:
                    GHApp.CtrlDown = isDown || (metaState & MetaKeyStates.CtrlRightOn) != 0;
                    break;
                case Keycode.CtrlRight:
                    GHApp.CtrlDown = isDown || (metaState & MetaKeyStates.CtrlLeftOn) != 0;
                    break;
                case Keycode.AltLeft:
                    GHApp.AltDown = isDown || (metaState & MetaKeyStates.AltRightOn) != 0;
                    break;
                case Keycode.AltRight:
                    GHApp.AltDown = isDown || (metaState & MetaKeyStates.AltLeftOn) != 0;
                    break;
                default:
                    break;
            }
        }

        /* From the scan code, which Android reports as a Linux key code; an injected event has none and goes by its key
           code */
        private static GHPhysicalKey GetPhysicalKey(Keycode keyCode, KeyEvent e)
        {
            GHPhysicalKey key = e.ScanCode != 0 ? GHPhysicalKeys.FromLinuxKeyCode(e.ScanCode) : GHPhysicalKey.None;
            return key != GHPhysicalKey.None ? key : GHPhysicalKeys.FromAndroidKeyCode((int)keyCode);
        }

        /* A dead key types no character */
        private static int CharacterOf(int unicodeChar)
        {
            return (unicodeChar & KeyCharacterMap.CombiningAccent) != 0 ? 0 : unicodeChar;
        }

        private static string TextOf(int character)
        {
            if (character <= 0 || character > 0x10FFFF || (character >= 0xD800 && character <= 0xDFFF))
                return null;
            return char.ConvertFromUtf32(character);
        }

        private static GHKeyModifiers ModifiersOf(bool shift, bool ctrl, bool alt)
        {
            GHKeyModifiers mods = GHKeyModifiers.None;
            if (shift)
                mods |= GHKeyModifiers.Shift;
            if (ctrl)
                mods |= GHKeyModifiers.Ctrl;
            if (alt)
                mods |= GHKeyModifiers.Alt;
            return mods;
        }

        /* The special key of a named physical key that a hardware keyboard delivers: F1-F24, Pause, Scroll Lock, the
           navigation keys, the arrows and the keypad, keypad digits whatever Num Lock says */
        private static GHSpecialKey SpecialKeyOf(GHPhysicalKey key)
        {
            if (key >= GHPhysicalKey.F1 && key <= GHPhysicalKey.F12)
                return GHSpecialKey.F1 + (key - GHPhysicalKey.F1);
            if (key >= GHPhysicalKey.F13 && key <= GHPhysicalKey.F24)
                return GHSpecialKey.F13 + (key - GHPhysicalKey.F13);
            if (key >= GHPhysicalKey.Numpad0 && key <= GHPhysicalKey.Numpad9)
                return GHSpecialKey.NumberPad0 + (key - GHPhysicalKey.Numpad0);
            switch (key)
            {
                case GHPhysicalKey.Pause: return GHSpecialKey.Pause;
                case GHPhysicalKey.ScrollLock: return GHSpecialKey.ScrollLock;
                case GHPhysicalKey.Insert: return GHSpecialKey.Insert;
                case GHPhysicalKey.Delete: return GHSpecialKey.Delete;
                case GHPhysicalKey.Home: return GHSpecialKey.Home;
                case GHPhysicalKey.End: return GHSpecialKey.End;
                case GHPhysicalKey.PageUp: return GHSpecialKey.PageUp;
                case GHPhysicalKey.PageDown: return GHSpecialKey.PageDown;
                case GHPhysicalKey.ArrowUp: return GHSpecialKey.Up;
                case GHPhysicalKey.ArrowDown: return GHSpecialKey.Down;
                case GHPhysicalKey.ArrowLeft: return GHSpecialKey.Left;
                case GHPhysicalKey.ArrowRight: return GHSpecialKey.Right;
                case GHPhysicalKey.NumpadDecimal: return GHSpecialKey.Decimal;
                case GHPhysicalKey.NumpadDivide: return GHSpecialKey.Divide;
                case GHPhysicalKey.NumpadMultiply: return GHSpecialKey.Multiply;
                case GHPhysicalKey.NumpadSubtract: return GHSpecialKey.Subtract;
                case GHPhysicalKey.NumpadAdd: return GHSpecialKey.Add;
                case GHPhysicalKey.NumpadEnter: return GHSpecialKey.NumberPadEnter;
                default: return GHSpecialKey.None;
            }
        }

        /* Direction and navigation key codes with no physical key of their own: D-pads, diagonal keys and the system
           navigation keys */
        private static GHSpecialKey SpecialKeyOfKeyCode(Keycode keyCode)
        {
            switch (keyCode)
            {
                case Keycode.SystemNavigationUp:
                case Keycode.DpadUp:
                    return GHSpecialKey.Up;
                case Keycode.SystemNavigationDown:
                case Keycode.DpadDown:
                    return GHSpecialKey.Down;
                case Keycode.SystemNavigationLeft:
                case Keycode.DpadLeft:
                    return GHSpecialKey.Left;
                case Keycode.SystemNavigationRight:
                case Keycode.DpadRight:
                    return GHSpecialKey.Right;
                case Keycode.DpadUpLeft:
                    return GHSpecialKey.UpLeft;
                case Keycode.DpadUpRight:
                    return GHSpecialKey.UpRight;
                case Keycode.DpadDownLeft:
                    return GHSpecialKey.DownLeft;
                case Keycode.DpadDownRight:
                    return GHSpecialKey.DownRight;
                case Keycode.PageUp:
                    return GHSpecialKey.PageUp;
                case Keycode.PageDown:
                    return GHSpecialKey.PageDown;
                case Keycode.MoveHome:
                    return GHSpecialKey.Home;
                case Keycode.MoveEnd:
                    return GHSpecialKey.End;
                default:
                    return GHSpecialKey.None;
            }
        }

        private static GHNamedKey NamedKeyOfSpecialKey(GHSpecialKey spkey)
        {
            switch (spkey)
            {
                case GHSpecialKey.Up: return GHNamedKey.Up;
                case GHSpecialKey.Down: return GHNamedKey.Down;
                case GHSpecialKey.Left: return GHNamedKey.Left;
                case GHSpecialKey.Right: return GHNamedKey.Right;
                case GHSpecialKey.UpLeft: return GHNamedKey.UpLeft;
                case GHSpecialKey.UpRight: return GHNamedKey.UpRight;
                case GHSpecialKey.DownLeft: return GHNamedKey.DownLeft;
                case GHSpecialKey.DownRight: return GHNamedKey.DownRight;
                case GHSpecialKey.PageUp: return GHNamedKey.PageUp;
                case GHSpecialKey.PageDown: return GHNamedKey.PageDown;
                case GHSpecialKey.Home: return GHNamedKey.Home;
                case GHSpecialKey.End: return GHNamedKey.End;
                default: return GHNamedKey.None;
            }
        }
    }

    public class StoreReviewTaskCompleteListener : Java.Lang.Object, IOnCompleteListener
    {
        IReviewManager _manager;
        TaskCompletionSource<bool> _tcs;
        PlatformService _ps;
        bool _isLaunchReviewFlow = false;

        public StoreReviewTaskCompleteListener(IReviewManager manager, TaskCompletionSource<bool> tcs, PlatformService ps, bool isLaunchReviewFlow)
        {
            _manager = manager;
            _tcs = tcs;
            _ps = ps;
            _isLaunchReviewFlow = isLaunchReviewFlow;
        }

        Xamarin.Google.Android.Play.Core.Tasks.Task launchTask;

        public void OnComplete(Xamarin.Google.Android.Play.Core.Tasks.Task task)
        {
            if (_isLaunchReviewFlow)
            {

                lock (_ps.LogLock)
                {
                    _ps.Log.Add("OnComplete / _isLaunchReviewFlow / isSuccessful: " + task.IsSuccessful.ToString());
                }
                if (!task.IsSuccessful)
                {
                    _ps.Tcs2 = null;
                }
                _tcs?.TrySetResult(task.IsSuccessful);
                launchTask?.Dispose();
            }
            else
            {
                lock (_ps.LogLock)
                {
                    _ps.Log.Add("OnComplete / normal / isSuccessful: " + task.IsSuccessful.ToString());
                }
                if (task.IsSuccessful)
                {
                    //Launch review flow
                    try
                    {
                        if (_ps.Tcs2 != null)
                            _ps.Tcs2.TrySetCanceled();
                        else
                            _ps.Tcs2 = new TaskCompletionSource<bool>();
                        var reviewInfo = (ReviewInfo)task.GetResult(Java.Lang.Class.FromType(typeof(ReviewInfo)));
                        launchTask = _manager.LaunchReviewFlow(MainActivity.CurrentMainActivity, reviewInfo);
                        launchTask.AddOnCompleteListener(new StoreReviewTaskCompleteListener(_manager, _ps.Tcs2, _ps, true));
                        _tcs?.TrySetResult(true);
                        lock (_ps.LogLock)
                        {
                            _ps.Log.Add("OnComplete / normal / Finished");
                        }
                    }
                    catch (Exception ex)
                    {
                        _ps.Tcs2 = null;
                        _tcs?.TrySetResult(false);
                        System.Diagnostics.Debug.WriteLine(ex.Message);
                        lock (_ps.LogLock)
                        {
                            _ps.Log.Add("OnComplete: Exception: " + ex.Message);
                        }
                    }
                }
                else
                {
                    _ps.Tcs2 = null;
                    _tcs?.TrySetResult(false);
                }
            }
        }
    }
}
