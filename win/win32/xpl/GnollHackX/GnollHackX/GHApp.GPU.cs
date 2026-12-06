using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#if WINDOWS
using GnollHackM.Platforms.Windows;
using System.Management;
#elif WINDOWS_AVALONIA
using System.Management;
#endif
#else
using Xamarin.Essentials;
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* GPU: the GPU cache sizes and limits, the GPU backend and its availability, the GPU warning, and the GPU
       listing. The GPU settings and their defaults are in GHApp.cs */
    public static partial class GHApp
    {
        /* The stored preferences are never overwritten, so a level that another backend allows survives clamping */
        private static void SetInitialGPUCacheLevels()
        {
            PrimaryGPUCacheLimit = ClampGPUCacheLevel(Preferences.Get("PrimaryGPUCacheLimit", -2L), _cacheSizeList, false);
            SecondaryGPUCacheLimit = ClampGPUCacheLevel(Preferences.Get("SecondaryGPUCacheLimit", -2L), _cacheSizeList2, true);
        }

        /* Caps a GPU cache level at the largest size in the list; Default and Recommended pass through */
        public static long ClampGPUCacheLevel(long level, List<CacheSizeItem> list, bool isSecondary)
        {
            /* Check if higher than maximum allowed */
            if (level > 0)
            {
                if (list.Count > 2 && list[list.Count - 1].Size > 0)
                {
                    if (list[list.Count - 1].Size < level)
                        level = list[list.Count - 1].Size;
                }
                else
                {
                    level = isSecondary ? -2L : list[list.Count - 1].Size;
                }
            }
            return level;
        }

        private static long GetDefaultPrimaryGPUCacheSize(List<CacheSizeItem> list, ulong memory)
        {
            long TotalMemInBytes = (long)memory;
            long max = Math.Min(1280L * 1024 * 1024, Math.Max(256L * 1024 * 1024, (TotalMemInBytes - 3072L * 1024 * 1024)));
            long min = Math.Max(768L * 1024 * 1024, (TotalMemInBytes - 3072L * 1024 * 1024) / 8);
            long def = Math.Min(max, min);
            if (list.Count > 2 && list[list.Count - 1].Size >= 256L * 1024 * 1024 && def >= list[list.Count - 1].Size)
                return list[list.Count - 1].Size;

            for (int i = 3; i < list.Count; i++)
            {
                CacheSizeItem item = list[i];
                if (item.Size > def)
                    return list[i - 1].Size;
            }
            return list.Count > 2 ? list[list.Count - 1].Size : -3L;
        }

        private static long GetDefaultSecondaryGPUCacheSize(List<CacheSizeItem> list, ulong memory)
        {
            long TotalMemInBytes = (long)memory;
            long def = Math.Min(768L * 1024 * 1024, Math.Max(256L * 1024 * 1024, (TotalMemInBytes - 3072L * 1024 * 1024) / 8));
            if (list.Count > 2 && list[list.Count - 1].Size >= 256L * 1024 * 1024 && def > list[list.Count - 1].Size)
                return list[list.Count - 1].Size;
            for (int i = 2; i < list.Count; i++)
            {
                CacheSizeItem item = list[i];
                if (item.Size >= def)
                    return item.Size;
            }
            return list.Count > 2 ? list[list.Count - 1].Size : -3L;
        }

        /* Every selectable GPU cache level; ComputeGPUCacheLimits copies the ones a backend allows */
        private static readonly CacheSizeItem[] _allGPUCacheSizes = new CacheSizeItem[]
            {
                new CacheSizeItem("Default", -3L ),
                new CacheSizeItem("Recommended", -2L ),
                new CacheSizeItem("8 MB", 8L * 1024 * 1024 ),
                new CacheSizeItem("16 MB", 16L * 1024 * 1024 ),
                new CacheSizeItem("32 MB", 32L * 1024 * 1024 ),
                new CacheSizeItem("64 MB", 64L * 1024 * 1024 ),
                new CacheSizeItem("128 MB", 128L * 1024 * 1024 ),
                new CacheSizeItem("256 MB", 256L * 1024 * 1024 ),
                new CacheSizeItem("384 MB", 384L * 1024 * 1024 ),
                new CacheSizeItem("512 MB", 512L * 1024 * 1024 ),
                new CacheSizeItem("640 MB", 640L * 1024 * 1024 ),
                new CacheSizeItem("768 MB", 768L * 1024 * 1024 ),
                new CacheSizeItem("896 MB", 896L * 1024 * 1024 ),
                new CacheSizeItem("1024 MB", 1024L * 1024 * 1024 ),
                new CacheSizeItem("1280 MB", 1280L * 1024 * 1024 ),
                new CacheSizeItem("1536 MB", 1536L * 1024 * 1024 ),
                new CacheSizeItem("1792 MB", 1792L * 1024 * 1024 ),
                new CacheSizeItem("2048 MB", 2048L * 1024 * 1024 ),
                new CacheSizeItem("2304 MB", 2304L * 1024 * 1024 ),
                new CacheSizeItem("2560 MB", 2560L * 1024 * 1024 ),
                new CacheSizeItem("3072 MB", 3072L * 1024 * 1024 ),
                new CacheSizeItem("3584 MB", 3584L * 1024 * 1024 ),
                new CacheSizeItem("4096 MB", 4096L * 1024 * 1024 ),
                new CacheSizeItem("5120 MB", 5120L * 1024 * 1024 ),
                new CacheSizeItem("6144 MB", 6144L * 1024 * 1024 ),
                new CacheSizeItem("7168 MB", 7168L * 1024 * 1024 ),
                new CacheSizeItem("8192 MB", 8192L * 1024 * 1024 ),
            };

        /* Main thread only; replaced as a whole by ApplyGPUCacheLimits */
        private static List<CacheSizeItem> _cacheSizeList = new List<CacheSizeItem>();
        private static List<CacheSizeItem> _cacheSizeList2 = new List<CacheSizeItem>();

        public static long RecommendedPrimaryGPUCacheSize { get; private set; }
        public static long RecommendedSecondaryGPUCacheSize { get; private set; }

        /* The GPU cache levels offered on a backend, and the recommended ones. Changes no state. */
        public static GPUCacheLimits ComputeGPUCacheLimits(bool metal)
        {
            ulong memory = TotalMemory;
            long TotalMemInBytes = (long)memory;
            // WORKAROUND(WA-SKIASHARP-0005): Skia uploads whole tile sheets under half the Metal cache limit
            /* See GHConstants.MaxMetalGPUCacheSize */
            long maxLimit = metal ? GHConstants.MaxMetalGPUCacheSize : long.MaxValue;

            List<CacheSizeItem> primaryList = new List<CacheSizeItem>();
            List<CacheSizeItem> secondaryList = new List<CacheSizeItem>();
            /* Copies, since GetGPUCacheSizeList rewrites the descriptions */
            for (int i = 0; i < _allGPUCacheSizes.Length; i++)
            {
                CacheSizeItem item = _allGPUCacheSizes[i];
                if (i >= 2 && (item.Size >= TotalMemInBytes || item.Size > maxLimit))
                    continue;
                primaryList.Add(new CacheSizeItem(item.Description, item.Size));
                secondaryList.Add(new CacheSizeItem(item.Description, item.Size));
            }

            GPUCacheLimits limits = new GPUCacheLimits();
            limits.IsMetal = metal;
            limits.PrimaryList = primaryList;
            limits.SecondaryList = secondaryList;
            limits.RecommendedPrimary = GetDefaultPrimaryGPUCacheSize(primaryList, memory);
            limits.RecommendedSecondary = GetDefaultSecondaryGPUCacheSize(secondaryList, memory);
            /* Low-RAM Android devices: see GHConstants.LowMemoryPolicyThresholdBytes */
            if (!metal && LowMemoryPolicyActive)
            {
                if (limits.RecommendedPrimary > GHConstants.LowMemoryPrimaryGPUCacheCap)
                    limits.RecommendedPrimary = GHConstants.LowMemoryPrimaryGPUCacheCap;
                if (limits.RecommendedSecondary > GHConstants.LowMemorySecondaryGPUCacheCap)
                    limits.RecommendedSecondary = GHConstants.LowMemorySecondaryGPUCacheCap;
            }
            return limits;
        }

        /* Main thread only. Takes effect for GPU canvases created afterwards, and re-clamps the cache levels. */
        public static void ApplyGPUCacheLimits(bool metal)
        {
            GPUCacheLimits limits = ComputeGPUCacheLimits(metal);
            if (metal)
                MaybeWriteGHLog("GPU cache limits (Metal): max " + (GHConstants.MaxMetalGPUCacheSize / (1024 * 1024))
                    + " MB, recommended primary " + (limits.RecommendedPrimary / (1024 * 1024))
                    + " MB, secondary " + (limits.RecommendedSecondary / (1024 * 1024)) + " MB",
                    true, GHConstants.SentryGnollHackGeneralCategoryName);

            _cacheSizeList = limits.PrimaryList;
            _cacheSizeList2 = limits.SecondaryList;
            RecommendedPrimaryGPUCacheSize = limits.RecommendedPrimary;
            RecommendedSecondaryGPUCacheSize = limits.RecommendedSecondary;
            SetInitialGPUCacheLevels();
        }

        public static List<CacheSizeItem> GetGPUCacheSizeList(bool isSecondary)
        {
            return GetGPUCacheSizeList(isSecondary ? _cacheSizeList2 : _cacheSizeList, isSecondary ? RecommendedSecondaryGPUCacheSize : RecommendedPrimaryGPUCacheSize);
        }

        public static List<CacheSizeItem> GetGPUCacheSizeList(GPUCacheLimits limits, bool isSecondary)
        {
            return GetGPUCacheSizeList(isSecondary ? limits.SecondaryList : limits.PrimaryList, isSecondary ? limits.RecommendedSecondary : limits.RecommendedPrimary);
        }

        private static List<CacheSizeItem> GetGPUCacheSizeList(List<CacheSizeItem> list, long recommended)
        {
            if (DefaultGPUCacheSize > 0 && list.Count > 0 && list[0].Description == "Default")
            {
                CacheSizeItem item = list[0];
                item.Description = "Default (" + (DefaultGPUCacheSize / (1024 * 1024)) + " MB)";
            }
            if (recommended > 0 && list.Count > 0 && list[1].Description == "Recommended")
            {
                CacheSizeItem item = list[1];
                item.Description = "Recommended (" + (recommended / (1024 * 1024)) + " MB)";
            }
            return list;
        }

        private static int _isMetalAvailable = 0;
        /* MAUI iOS with a Metal device; set once in Initialize */
        public static bool IsMetalAvailable { get { return Interlocked.CompareExchange(ref _isMetalAvailable, 0, 0) != 0; } }
        private static int _isOpenGLESAvailable = 1;
        /* False only on MAUI iOS when no OpenGL ES context can be created, as on Apple's virtual iPhones; set once in Initialize */
        public static bool IsOpenGLESAvailable { get { return Interlocked.CompareExchange(ref _isOpenGLESAvailable, 0, 0) != 0; } }
        /* The GPU canvases draw with Metal whatever the setting says, because OpenGL ES is unavailable */
        public static bool IsMetalRenderingForced { get { return IsMetalAvailable && !IsOpenGLESAvailable; } }
        public static bool IsUseMetalDefault { get { return IsMetalAvailable && (GHConstants.DefaultUseMetalRendering || !IsOpenGLESAvailable); } }
        /* macOS Avalonia: the Metal Rendering setting chooses Avalonia.Native's rendering backend when the process starts;
           a change applies after a restart */
        public static readonly bool IsMetalRenderingStartupSetting =
#if GNH_AVALONIA && MACOS
            true;
#else
            false;
#endif

#if GNH_MAUI && IOS
        /* SkiaSharp's iOS SKGLView needs an OpenGL ES 2 context */
        private static bool ProbeOpenGLES()
        {
            try
            {
#pragma warning disable CA1422 // EAGLContext is obsolete in favor of Metal
                using (var context = new OpenGLES.EAGLContext(OpenGLES.EAGLRenderingAPI.OpenGLES2))
                {
                    return context.Handle != ObjCRuntime.NativeHandle.Zero;
                }
#pragma warning restore CA1422
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                return false;
            }
        }
#endif

        private static string _gPUBackend = null;
        public static string GPUBackend { get { return Interlocked.CompareExchange(ref _gPUBackend, null, null); } set { Interlocked.Exchange(ref _gPUBackend, value); } }
        private static long _defaultGPUCacheSize = -1; /* Null */
        public static long DefaultGPUCacheSize { get { return Interlocked.CompareExchange(ref _defaultGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _defaultGPUCacheSize, value); } }

        private static long _currentGPUCacheSize = -1; /* Null */
        public static long CurrentGPUCacheSize { get { return Interlocked.CompareExchange(ref _currentGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _currentGPUCacheSize, value); } }

        private static readonly object _gPUBackendLock = new object();
        private static CacheUsageInfo _currentGPUCacheUsage = new CacheUsageInfo(-1, -1); /* Null */
        public static CacheUsageInfo CurrentGPUCacheUsage { get { lock (_gPUBackendLock) { return _currentGPUCacheUsage; } } set { lock (_gPUBackendLock) { _currentGPUCacheUsage = value; _currentGPUCacheUsageUtcTicks = DateTime.UtcNow.Ticks; } } }
        /* UTC ticks when CurrentGPUCacheUsage was last set; 0 before that */
        private static long _currentGPUCacheUsageUtcTicks = 0L;
        public static long CurrentGPUCacheUsageUtcTicks { get { lock (_gPUBackendLock) { return _currentGPUCacheUsageUtcTicks; } } }

        private static int _gpuMaxTextureSize = -1;
        private static int _gpuMaxTextureSizeIsMetal = 0;
        /* Largest texture side of the last GPU canvas context that reported one; -1 before any */
        public static int GPUMaxTextureSize { get { return Interlocked.CompareExchange(ref _gpuMaxTextureSize, 0, 0); } }
        public static bool GPUMaxTextureSizeIsMetal { get { return Interlocked.CompareExchange(ref _gpuMaxTextureSizeIsMetal, 0, 0) != 0; } }

        /* Called on a paint thread; only stores */
        public static void RecordGPUMaxTextureSize(int size, bool isMetal)
        {
            if (size <= 0)
                return;
            Interlocked.Exchange(ref _gpuMaxTextureSizeIsMetal, isMetal ? 1 : 0);
            Interlocked.Exchange(ref _gpuMaxTextureSize, size);
        }

        public static string GetGPUCacheLevelText(long level)
        {
            if (level == -3)
                return "default";
            if (level == -2)
                return "recommended";
            if (level > 0)
                return (level / (1024 * 1024)) + " MB";
            return "unknown";
        }

        /* The view the map is drawn on, named as GamePage.MainCanvasViewType names it; with no game page,
           "Canvas", "Metal" or "GL" for the view a new game page would use */
        public static string GetMapSurfaceForDiagnostics()
        {
            var page = CurrentGamePage;
            if (page != null)
                return page.MainCanvasViewType;
            if (!IsGPUAvailable || !UseGPU)
                return "Canvas";
            return UseMetal ? "Metal" : "GL";
        }

        /* The limit ApplyResourceCacheLimit gives the map canvas's GPU context, computed from the settings,
           so it is known before the context exists */
        public static string GetMapGPUCacheLimitText(string mapSurface)
        {
#if GNH_AVALONIA
            /* Every Avalonia GL view shares Avalonia's GRContext, whose limit GnollHack does not set */
            return "n/a";
#else
            if (mapSurface == "Canvas")
                return "n/a";
            long level = PrimaryGPUCacheLimit;
            long limit = -1;
            if (level > 0)
                limit = level;
            else if (level == -2)
                limit = RecommendedPrimaryGPUCacheSize;
            else if (level == -3)
                limit = DefaultGPUCacheSize;
            /* With no size to set, the context keeps the limit Skia gave it */
            if (limit <= 0)
                return "skia default";
            if (mapSurface == "Metal" && limit > GHConstants.MaxMetalGPUCacheSize)
                limit = GHConstants.MaxMetalGPUCacheSize;
            return (limit / (1024 * 1024)) + " MB";
#endif
        }

        /* The map backend's maximum texture side, once a GPU context of that backend has reported it in this process */
        public static string GetMapGPUMaxTextureText(string mapSurface)
        {
            if (mapSurface == "Canvas")
                return "n/a";
            bool metal = mapSurface == "Metal";
            int size = GPUMaxTextureSize;
            if (size <= 0 || GPUMaxTextureSizeIsMetal != metal)
                return "unknown";
            return (metal ? "Metal " : "GL ") + size;
        }

        private static readonly object _gpuDiagnosticTagsLock = new object();
        private static string _publishedGpuCacheLevel = null;
        private static string _publishedGpuCacheLimit = null;
        private static string _publishedGpuMaxTexture = null;

        /* Any thread but a paint thread; sets the GPU tags whose values changed since the last call */
        public static void PublishGPUDiagnosticTags()
        {
            string mapSurface = GetMapSurfaceForDiagnostics();
            string level = GetGPUCacheLevelText(PrimaryGPUCacheLimit);
            string limit = GetMapGPUCacheLimitText(mapSurface);
            string maxTexture = GetMapGPUMaxTextureText(mapSurface);
            lock (_gpuDiagnosticTagsLock)
            {
                if (level != _publishedGpuCacheLevel)
                {
                    SetSentryTag(GHConstants.SentryTagGpuCacheLevel, level);
                    _publishedGpuCacheLevel = level;
                }
                if (limit != _publishedGpuCacheLimit)
                {
                    SetSentryTag(GHConstants.SentryTagGpuCacheLimit, limit);
                    _publishedGpuCacheLimit = limit;
                }
                if (maxTexture != _publishedGpuMaxTexture)
                {
                    SetSentryTag(GHConstants.SentryTagGpuMaxTexture, maxTexture);
                    _publishedGpuMaxTexture = maxTexture;
                }
            }
        }

        public static bool HasInformedAboutGPU
        {
            get
            {
                try
                {
                    return Preferences.Get("HasInformedAboutGPU", false);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    return false;
                }
            }
            set
            {
                try
                {
                    Preferences.Set("HasInformedAboutGPU", value);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

#if WINDOWS || WINDOWS_AVALONIA
        /* The UserGpuPreferences value names for which GnollHack has written Windows' High performance setting, or
           tried to, joined with '|'. Unpackaged builds installed in different folders share this store. */
        public static string GpuPreferenceWrittenNames
        {
            get
            {
                try
                {
                    return Preferences.Get("GpuPreferenceWrittenNames", "");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    return "";
                }
            }
            set
            {
                try
                {
                    Preferences.Set("GpuPreferenceWrittenNames", value ?? "");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        /* Set once at startup, on the UI thread, by GHWindowsGpuPreferenceSetup on WinUI 3: the setting was written,
           it was written but this process still sees another adapter first, or the write failed */
        public static bool GpuPreferenceWrittenThisSession { get; set; }
        public static bool GpuPreferenceRestartNeeded { get; set; }
        public static bool GpuPreferenceWriteFailedThisSession { get; set; }
#endif

        public static bool InformAboutGPU
        {
            get
            {
#if WINDOWS || WINDOWS_AVALONIA
                /* After a failed write of the Windows setting the alert is the fallback, even when shown before */
                if (!UseGPU || (HasInformedAboutGPU && !GpuPreferenceWriteFailedThisSession) || DeviceGPUs.Count <= 1)
                    return false;
                /* From the adapter that renders when it is known and not a software one; otherwise the registry rule
                   of GHWindowsGpuChoice.ShouldInformAboutGpu decides */
                bool? renderIsIntegrated = null;
                bool discretePresent = false;
                try
                {
                    GHRenderAdapter render = null;
#if WINDOWS_AVALONIA
                    /* Windows Avalonia: the adapter the selection callback chose, else the default adapter, Avalonia's
                       own choice */
                    List<GHRenderAdapter> all = new List<GHRenderAdapter>();
                    if (GHWindowsGpuSelection.TryGetRenderAdapter(out render, all))
                        discretePresent = GHDxgiAdapters.HasDiscreteAdapter(all);
                    else if (!GHDxgiAdapters.TryGetDefaultAdapter(DeviceGPUs.ToArray(), out render, out discretePresent))
                        render = null;
#else
                    /* WinUI 3: the adapter GHAngleAdapterSelection chose, else the default adapter, which SkiaSharp's
                       ANGLE renders on when none was chosen */
                    List<GHRenderAdapter> all = new List<GHRenderAdapter>();
                    if (GHAngleAdapterSelection.TryGetRenderAdapter(out render, all))
                        discretePresent = GHDxgiAdapters.HasDiscreteAdapter(all);
                    else if (!GHDxgiAdapters.TryGetDefaultAdapter(DeviceGPUs.ToArray(), out render, out discretePresent))
                        render = null;
#endif
                    if (render != null && !render.IsSoftware)
                        renderIsIntegrated = render.IsIntegrated;
                }
                catch (Exception ex)
                {
                    renderIsIntegrated = null;
                    discretePresent = false;
                    Debug.WriteLine(ex);
                }
                return GHWindowsGpuChoice.ShouldInformAboutGpu(renderIsIntegrated, discretePresent, IsPackaged, GetActiveGPU());
#else
                return false;
#endif
            }
        }

        public static bool IsGPUAvailable
        {
            get
            {
                return IsOpenGLESAvailable || IsMetalAvailable;
                //#if WINDOWS
                //                return IsPackaged;
                //#else
                //                return true;
                //#endif
            }
        }

        private static bool HasUnstableGPU()
        {
            if (IsiOS)
                return false;

            string manufacturer = DeviceInfo.Manufacturer;
            string model = DeviceInfo.Model;
            bool isGoogleMali = false;
            bool isSamsungMali = false;
            bool isVivo = false;
            bool isAlldocube = false;
            bool isDoogee = false;
            if (!string.IsNullOrWhiteSpace(manufacturer) && !string.IsNullOrWhiteSpace(model))
            {
                string manufacturer_lc = manufacturer.ToLower();
                if (manufacturer_lc == "google")
                {
                    if (model.Length >= 7 && model.Substring(0, 6).ToLower() == "pixel ")
                    {
                        int pixelver;
                        string endstr = model.Substring(6);
                        int cnt = 0;
                        foreach (char c in endstr)
                        {
                            if (c < '0' || c > '9')
                                break;
                            cnt++;
                        }
                        isGoogleMali = cnt > 0 && int.TryParse(endstr.Substring(0, cnt), out pixelver) && pixelver >= 6;
                    }
                    else if (model.Length >= 7 && model.Substring(0, 7).ToLower() == "bluejay")
                        isGoogleMali = true;
                    else if (model.Length >= 6 && model.Substring(0, 6).ToLower() == "oriole")
                        isGoogleMali = true;
                    else if (model.Length >= 4 && model.Substring(0, 4).ToLower() == "lynx")
                        isGoogleMali = true;
                    else if (model.Length >= 5 && model.Substring(0, 5).ToLower() == "husky")
                        isGoogleMali = true;
                    else if (model.Length >= 5 && model.Substring(0, 5).ToLower() == "raven")
                        isGoogleMali = true;
                }
                else if (manufacturer_lc == "samsung")
                {
                    if (model.Length >= 5 && model.Substring(0, 5).ToLower() == "a03su")
                        isSamsungMali = true;
                }
                else if (manufacturer_lc == "vivo")
                    isVivo = true;
                else if (manufacturer_lc == "alldocube")
                    isAlldocube = true;
                else if (manufacturer_lc == "doogee")
                    isDoogee = true;
            }
            return isGoogleMali || isSamsungMali || isVivo || isAlldocube || isDoogee ? true : false;
        }

        public static readonly List<DeviceGPU> DeviceGPUs = new List<DeviceGPU>();
        public static void ListGPUs()
        {
#if (WINDOWS || WINDOWS_AVALONIA) && GNH_MAUI
#if WINDOWS_AVALONIA
            if (!OperatingSystem.IsWindows())
                return;
#endif
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");
                var mos = searcher.Get();
                foreach (ManagementObject mo in mos)
                {
                    string minRefreshRate = mo.Properties["MinRefreshRate"]?.Value?.ToString();
                    string maxRefreshRate = mo.Properties["MaxRefreshRate"]?.Value?.ToString();
                    int minRefreshInt = -1;
                    if (string.IsNullOrWhiteSpace(minRefreshRate))
                        minRefreshInt = -2;
                    else if (!int.TryParse(minRefreshRate, out minRefreshInt))
                        minRefreshInt = -3;
                    int maxRefreshInt = -1;
                    if (string.IsNullOrWhiteSpace(maxRefreshRate))
                        maxRefreshInt = -2;
                    else if (!int.TryParse(maxRefreshRate, out maxRefreshInt))
                        maxRefreshInt = -3;
                    string description = mo.Properties["Description"]?.Value?.ToString();
                    string adapterDACType = mo.Properties["AdapterDACType"]?.Value?.ToString();
                    bool isCurrent = !string.IsNullOrWhiteSpace(minRefreshRate);
                    bool isIntegratedGraphics = adapterDACType == "Internal";
                    DeviceGPUs.Add(new DeviceGPU(description ?? "", isCurrent, isIntegratedGraphics, minRefreshInt, maxRefreshInt));
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#endif
        }

#if WINDOWS || WINDOWS_AVALONIA
        /* The value name of this app under HKCU\Software\Microsoft\DirectX\UserGpuPreferences: the executable path
           when unpackaged, the AppUserModelId (or "<FamilyName>!App" before build 19041) when packaged. Throws on
           failure. */
        public static string GetGpuPreferenceValueName()
        {
            string ghFilePath = Process.GetCurrentProcess()?.MainModule?.FileName;
            if (ghFilePath == null)
                ghFilePath = "";
#if WINDOWS10_0_19041_0_OR_GREATER
            OperatingSystem osVer = System.Environment.OSVersion;
            int build = osVer?.Version?.Build ?? 0;
#pragma warning disable CA1416
            return !IsPackaged ? ghFilePath : build >= 19041 ? Windows.ApplicationModel.AppInfo.Current.AppUserModelId : Windows.ApplicationModel.Package.Current.Id.FamilyName + "!App";
#pragma warning restore CA1416
#elif WINDOWS_AVALONIA
            /* Unpackaged: the preference is keyed by the executable path */
            return ghFilePath;
#else
            return !IsPackaged ? ghFilePath : Windows.ApplicationModel.Package.Current.Id.FamilyName + "!App";
#endif
        }

        public static string GetActiveGPU()
        {
            string res = "";
#if WINDOWS_AVALONIA
            if (!OperatingSystem.IsWindows())
                return res;
#endif
            try
            {
                var t2 = GetGpuPreferenceValueName();
                var gpuPref = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
                if (gpuPref != null)
                {
                    var gnollHackGpuPref = gpuPref.GetValue(t2)?.ToString();
                    if (!string.IsNullOrEmpty(gnollHackGpuPref))
                    {
                        string[] gnollHackGpuPrefSplitLarge = gnollHackGpuPref.Split(';', StringSplitOptions.RemoveEmptyEntries);
                        foreach(string ghSplitStr in gnollHackGpuPrefSplitLarge)
                        {
                            var gnollHackGpuPrefSplit = ghSplitStr.Split('=', StringSplitOptions.RemoveEmptyEntries);
                            if(gnollHackGpuPrefSplit.Length == 2 && gnollHackGpuPrefSplit[0] == "GpuPreference")
                            {
                                int gnollHackGpuPrefInt = 0;
                                bool ok = int.TryParse(gnollHackGpuPrefSplit[1], out gnollHackGpuPrefInt);
                                if (ok)
                                {
                                    if (gnollHackGpuPrefInt == 0)
                                    {
                                        res = "Auto";
                                    }
                                    else if (gnollHackGpuPrefInt == 1)
                                    {
                                        res = "Integrated";
                                    }
                                    else if (gnollHackGpuPrefInt == 2)
                                    {
                                        res = "Dedicated";
                                    }
                                    else
                                    {
                                        res = "Unknown";
                                    }
                                }
                                else
                                {
                                    res = "Not parsed";
                                }
                                break;
                            }
                        }
                    }
                    else
                    {
                        res = "Not set";
                    }
                }
                else
                {
                    res = "Not found";
                }
            }
            catch (Exception ex) 
            {
                res = "Exception";
                MaybeWriteGHLog(ex.Message);
            }
            return res;
        }
#endif
    }

    public struct CacheUsageInfo
    {
        public int MaxResources;
        public long MaxResourceBytes;

        public CacheUsageInfo(int maxResources, long maxResourceBytes)
        {
            MaxResources = maxResources;
            MaxResourceBytes = maxResourceBytes;
        }
    }

    public class CacheSizeItem
    {
        public string Description;
        public long Size;

        public CacheSizeItem(string Description, long Size)
        {
            this.Description = Description;
            this.Size = Size;
        }

        public override string ToString()
        {
            return Description != null ? Description : "";
        }
    };

    /* The GPU cache levels offered on one backend; see GHApp.ComputeGPUCacheLimits */
    public class GPUCacheLimits
    {
        public bool IsMetal;
        public List<CacheSizeItem> PrimaryList;
        public List<CacheSizeItem> SecondaryList;
        public long RecommendedPrimary;
        public long RecommendedSecondary;
    }

    public class DeviceGPU
    {
        public string Description { get; set; } = "";
        public bool IsCurrent { get; set; } = false;
        public bool IsIntegratedGraphics { get; set; } = false;
        public int MinRefreshRate { get; set; } = -1;
        public int MaxRefreshRate { get; set; } = -1;

        public DeviceGPU() 
        {

        }
        public DeviceGPU(string description, bool isCurrent, bool isIntegratedGraphics, int minRefreshRate, int maxRefreshRate)
        {
            Description = description;
            IsCurrent = isCurrent;
            IsIntegratedGraphics = isIntegratedGraphics;
            MinRefreshRate = minRefreshRate;
            MaxRefreshRate = maxRefreshRate;
        }
    }
}
