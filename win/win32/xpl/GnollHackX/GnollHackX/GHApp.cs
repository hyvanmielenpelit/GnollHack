using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#if WINDOWS
using GnollHackM.Platforms.Windows;
using System.Management;
using Windows.Graphics;
using System.Reflection.Metadata;
using Windows.System;
#elif ANDROID
using Android.Animation;
using Android.Views;
using Android.Content;
#elif IOS
using CoreAnimation;
using Foundation;
using System;
#elif WINDOWS_AVALONIA
using System.Management;
#endif
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using GnollHackX.Pages.Game;
using GnollHackX.Controls;
using GnollHackX.Pages.MainScreen;
#endif
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO.Compression;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Net;
using System.Net.Mail;
using System.Linq;
using System.Security.Cryptography;
using System.Timers;
using System.Collections;
using static System.Net.Mime.MediaTypeNames;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure;
using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using GnollHackX.Performance;

namespace GnollHackX
{
    public delegate Task<bool> BackButtonHandler(object sender, EventArgs e);
    public struct KeyMap
    {
        public int MappedCommand;
        public IntPtr FunctionPointer;
    }

    /// <summary>
    /// One screen log message and the wall clock at the moment it was
    /// emitted, rather than when a canvas drained it. Shares its clock with
    /// the app log, so the two agree to the second.
    /// </summary>
    public struct GHScreenLogEntry
    {
        public DateTime Time;
        public string Text;
    }

    public class GHBonesDeletion
    {
        public string BonesFileName { get; set; }

        public GHBonesDeletion()
        {
        }

        public GHBonesDeletion(string bonesFileName)
        {
            BonesFileName = bonesFileName;
        }
    }

    public class OverseerEnvironmentData
    {
        public Dictionary<string, bool> BoolData { get; set; } = new Dictionary<string, bool>();
        public Dictionary<string, int> IntData { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, long> LongData { get; set; } = new Dictionary<string, long>();
        public Dictionary<string, double> DoubleData { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, string> StringData { get; set; } = new Dictionary<string, string>();
    }

    public static class GHApp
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
        private static Assembly _assembly = null;

        public static OverseerEnvironmentData GetEnvironmentData()
        {
            var data = new OverseerEnvironmentData();

            string manufacturer = DeviceInfo.Manufacturer;
            if (manufacturer?.Length > 0)
                manufacturer = manufacturer.Substring(0, 1).ToUpper() + manufacturer.Substring(1);

            ulong TotalMemInMB = GHApp.TotalMemory / (1024 * 1024);
            long UsedMemInBytes = GHApp.GetUsedMemoryInBytes();
            long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
            ulong FreeDiskSpaceInBytes = GHApp.PlatformService.GetDeviceFreeDiskSpaceInBytes();
            ulong FreeDiskSpaceInGB = ((FreeDiskSpaceInBytes / 1024) / 1024) / 1024;
            ulong TotalDiskSpaceInBytes = GHApp.PlatformService.GetDeviceTotalDiskSpaceInBytes();
            ulong TotalDiskSpaceInGB = ((TotalDiskSpaceInBytes / 1024) / 1024) / 1024;
            long UsedManagedMemInBytes = GHApp.GetUsedManagedMemoryInBytes();
            long UsedManagedMemInMB = UsedManagedMemInBytes == -1 ? -1 : UsedManagedMemInBytes / (1024 * 1024);
            
            int fmodMemCur = -1, fmodMemMax = -1;
            if (GHApp.FmodService != null)
                GHApp.FmodService.GetStats(out fmodMemCur, out fmodMemMax);
            long UsedSoundMemInMB = fmodMemCur == -1 ? -1 : fmodMemCur / (1024 * 1024);
            
            ulong UsedBitmapMemInBytes = GHApp.UsedBitmapBytes;
            long UsedBitmapMemInMB = (long)UsedBitmapMemInBytes / (1024 * 1024);

            long TotalPlayTime = GHApp.RealPlayTime;
            long CurrentPlayTime = GHApp.AggregateSessionPlayTime;

            data.StringData["Platform"] = DeviceInfo.Platform.ToString();
            data.StringData["OSVersion"] = DeviceInfo.VersionString;
            data.StringData["DeviceModel"] = manufacturer + " " + DeviceInfo.Model;
            data.StringData["GHVersion"] = GHApp.GHVersionString;
            data.StringData["GHVersionId"] = GHApp.GHVersionId;
            data.StringData["GHConfiguration"] = GHApp.GHDebug ? "Debug" : "Release";
            data.StringData["PortVersion"] = GHApp.GetPortVersionString();
            data.StringData["PortBuild"] = GHApp.GetPortBuildString();
            data.StringData["PortConfiguration"] = GHApp.IsDebug ? "Debug" : "Release";
            data.StringData["PackagingModel"] = GHApp.IsPackaged ? "Packaged" : "Unpackaged";
            data.StringData["Culture"] = System.Globalization.CultureInfo.CurrentCulture?.EnglishName ?? "";
            data.StringData["FMODVersion"] = GHApp.FMODVersionString;
            data.StringData["SkiaVersion"] = GHApp.SkiaVersionString;
            data.StringData["FrameworkVersion"] = GHApp.FrameworkVersionString;
            data.StringData["UIFrameworkVersion"] = (GHApp.IsMaui ? ".NET MAUI " : "XF ") + GHApp.UIFrameworkVersionString;
#if GNH_AVALONIA
            data.StringData["AvaloniaVersion"] = GHApp.AvaloniaVersionString ?? "";
            data.StringData["AvaloniaMauiVersion"] = GHApp.AvaloniaMauiVersionString ?? "";
#endif
            data.StringData["Compiler"] = GHApp.IsLLVM ? "LLVM" : GHApp.IsCoreCLR ? "Crossgen2" : GHApp.IsiOS ? "Clang" : GHApp.IsWindows ? "Standard" : "Mono AOT";
            data.StringData["RuntimeVersion"] = GHApp.RuntimeVersionString;
            data.StringData["GPUBackend"] = GHApp.GPUBackend ?? "";
            data.StringData["Timestamp"] = DateTime.UtcNow.ToString("O");

            data.LongData["TotalMemoryMB"] = (long)TotalMemInMB;
            data.LongData["UsedMemoryMB"] = UsedMemInMB;
            data.LongData["FreeDiskSpaceGB"] = (long)FreeDiskSpaceInGB;
            data.LongData["TotalDiskSpaceGB"] = (long)TotalDiskSpaceInGB;
            data.LongData["UsedManagedMemoryMB"] = UsedManagedMemInMB;
            data.LongData["UsedSoundMemoryMB"] = UsedSoundMemInMB;
            data.LongData["UsedBitmapMemoryMB"] = UsedBitmapMemInMB;
            data.LongData["TotalPlayTimeSeconds"] = TotalPlayTime;
            data.LongData["CurrentPlayTimeSeconds"] = CurrentPlayTime;
            
            long cacheSize = GHApp.CurrentGPUCacheSize;
            data.LongData["GPUCacheSizeMB"] = cacheSize >= 0 ? (cacheSize / 1024 / 1024) : -1;
            
            CacheUsageInfo cacheUsage = GHApp.CurrentGPUCacheUsage;
            data.LongData["GPUCacheUsageMB"] = cacheUsage.MaxResourceBytes >= 0 ? (cacheUsage.MaxResourceBytes / 1024 / 1024) : -1;
            data.IntData["GPUCacheUsageResources"] = cacheUsage.MaxResources >= 0 ? cacheUsage.MaxResources : -1;

            var curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                data.LongData["GameDurationSeconds"] = curGame.GamePlayTime;
                data.LongData["SessionPlayTimeSeconds"] = curGame.SessionPlayTime;
                data.IntData["PendingResponses"] = curGame.ResponseQueue?.Count ?? 0;
            }

            data.BoolData["IsBeta"] = GHApp.IsBeta;
            data.BoolData["IsPlaytest"] = GHApp.IsPlaytest;
            data.BoolData["DeveloperMode"] = GHApp.DeveloperMode;
            data.BoolData["LowLevelLogging"] = GHApp.LowLevelLogging;
            data.BoolData["ScreenLogging"] = GHApp.ScreenLogging;
            data.BoolData["FrameTimeProfiler"] = GHApp.IsFrameTimeProfilerOn;
            data.BoolData["DebugLogMessages"] = GHApp.DebugLogMessages;
            data.BoolData["KeyboardConnected"] = GHApp.IsKeyboardConnected;
            data.BoolData["enableClientTools"] = GHApp.OverseerEnableClientTools;
            data.BoolData["enableGameActions"] = GHApp.OverseerEnableGameActions;

            return data;
        }

        public static void Initialize()
        {
            GHStartupTimeline.Current.MilestoneReached += OnStartupMilestoneReached;
            GHStartupTimeline.Current.Mark(GHStartupMilestone.AppInit);
            GHDiagnosticsScheduler.Configure(
                () => IsInGameForDiagnostics,
                () => CurrentGHGame?.PlayingReplay ?? false,
                spot => { RefreshFreeDiskSpace(); RefreshUsedMemory(); },
                spot => TryShowPendingResourceWarning(true),
                message => Debug.WriteLine(message));
            _assembly = typeof(App).GetTypeInfo().Assembly;
            _nowAtInit = DateTime.Now;

            VersionTracking.Track();
            GetDependencyServices();
            PlatformService.InitializePlatform();
            GHPath = GnollHackService.GetGnollHackPath();
            ProcessEnvironment();
            ProcessCommandLineArguments();
            SetProcessPriority();

            TotalMemory = PlatformService.GetDeviceMemoryInBytes();
            LowMemoryPolicyActive = ComputeLowMemoryPolicy();
            if (LowMemoryPolicyActive)
                MaybeWriteGHLog("Low-memory policy active, total memory " + (TotalMemory / (1024UL * 1024UL)) + " MB", true, GHConstants.SentryGnollHackGeneralCategoryName);
            PlatformScreenScale = PlatformService.GetPlatformScreenScale();

            InitBaseTypefaces();
            InitBaseCachedBitmaps();
            InitBaseButtonBitmaps();
            GHStartupTimeline.Current.Mark(GHStartupMilestone.BaseAssets);
            InitializeSentryScopeDiagnostics();
#if GNH_MAUI && ANDROID
            TagTranslatedProcess();
#endif

            DoMigrations();

            SetMirroredOptionsToDefaults();
            DarkMode = Preferences.Get("DarkMode", false);
            WindowedMode = Preferences.Get("WindowedMode", false) && !IsFullScreenForced;
            //Edge2Edge = Preferences.Get("Edge2Edge", false); /* In CreateMauiApp */
            HideAndroidNavigationBar = Preferences.Get("HideAndroidNavigationBar", GHConstants.DefaultHideNavigation);
            HideiOSStatusBar = Preferences.Get("HideiOSStatusBar", GHConstants.DefaultHideStatusBar);
            DeveloperMode = Preferences.Get("DeveloperMode", GHConstants.DefaultDeveloperMode);
            DebugLogMessages = DeveloperMode && Preferences.Get("DebugLogMessages", GHConstants.DefaultLogMessages);
            LowLevelLogging = DeveloperMode && Preferences.Get("LowLevelLogging", false);
            ScreenLogging = DeveloperMode && Preferences.Get("ScreenLogging", false);
            IsFrameTimeProfilerOn = DeveloperMode && Preferences.Get("FrameTimeProfiler", false);
            FrameTimeProfiler.IsEnabled = IsFrameTimeProfilerOn;
            IsFrameMarkerOn = DeveloperMode && Preferences.Get("FrameMarker", false);
            DebugPostChannel = DeveloperMode && Preferences.Get("DebugPostChannel", GHConstants.DefaultDebugPostChannel);
            TournamentMode = Preferences.Get("TournamentMode", false);
            FullVersionMode = true; // Preferences.Get("FullVersion", true);
            ClassicMode = Preferences.Get("ClassicMode", false);
            CasualMode = Preferences.Get("CasualMode", false);
            LoadBanks = Preferences.Get("LoadSoundBanks", true);
            GameSaveStatus = Preferences.Get("GameSaveResult", 0);
            bool wentToSleepWithGameOn = Preferences.Get("WentToSleepWithGameOn", false);
            bool wentToSleepBeforeGameStart = Preferences.Get("WentToSleepBeforeGameStart", false);
            InformAboutGameTermination = wentToSleepWithGameOn && !wentToSleepBeforeGameStart;
            PreviousSessionEndedSuspended = Preferences.Get("AppSuspended", false);
            Preferences.Set("AppSuspended", false);
            CrashInfoWarnings = Preferences.Get("CrashInfoWarnings", GHConstants.DefaultCrashInfoWarnings);
            Preferences.Set("WentToSleepWithGameOn", false);
            Preferences.Set("WentToSleepBeforeGameStart", false);
            InformAboutSaveFailedOnBackground = Preferences.Get("SaveFailedOnBackground", false);
            Preferences.Set("SaveFailedOnBackground", false);
            Preferences.Set("GameSaveResult", 0);
            InformAboutCrashReport = !wentToSleepWithGameOn;
            if (wentToSleepWithGameOn && wentToSleepBeforeGameStart)
                AddSentryBreadcrumb("Previous session was terminated in the background before its game started", GHConstants.SentryGnollHackGeneralCategoryName);

            CheckSaveGameBreakingVersionWarning();

            PostingGameStatus = Preferences.Get("PostingGameStatus", GHConstants.DefaultPosting);
#if !SENTRY
            PostingDiagnosticData = Preferences.Get("PostingDiagnosticData", GHConstants.DefaultPosting);
#endif
            PostingXlogEntries = Preferences.Get("PostingXlogEntries", GHConstants.DefaultPosting);
            PostingReplays = Preferences.Get("PostingReplays", GHConstants.DefaultPosting);
            PostingBonesFiles = Preferences.Get("PostingBonesFiles", GHConstants.DefaultPosting);
            BonesUserListIsBlack = Preferences.Get("BonesUserListIsBlack", false);
            CustomGameStatusLink = Preferences.Get("CustomGameStatusLink", "");
            CustomXlogAccountLink = Preferences.Get("CustomXlogAccountLink", "");
            CustomXlogPostLink = Preferences.Get("CustomXlogPostLink", "");
            /* Credentials and the cloud storage key come from the platform secure store,
               not from Preferences. This must run before the SaveFileTracking default
               below, which depends on the user name and password being loaded. */
            GHStartupTimeline.Current.Mark(GHStartupMilestone.Credentials);
            MigrateAndLoadSecureCredentials();
            GHStartupTimeline.Current.Mark(GHStartupMilestone.CredentialsDone);
            UseHTMLDumpLogs = Preferences.Get("UseHTMLDumpLogs", GHConstants.DefaultHTMLDumpLogs);
            UseSingleDumpLog = Preferences.Get("UseSingleDumpLog", GHConstants.DefaultUseSingleDumpLog);
            ReadStreamingBankToMemory = Preferences.Get("ReadStreamingBankToMemory", DefaultStreamingBankToMemory);
            CopyStreamingBankToDisk = Preferences.Get("CopyStreamingBankToDisk", GHConstants.DefaultCopyStreamingBankToDisk);
            ForcePostBones = IsDebug && Preferences.Get("ForcePostBones", false);
            AppSwitchSaveStyle = Preferences.Get("AppSwitchSaveStyle", IsDesktop ? 1 : 0);
            XlogReleaseAccount = Preferences.Get("XlogReleaseAccount", false);
            AllowBones = Preferences.Get("AllowBones", true);
            //AllowPet = Preferences.Get("AllowPet", true);  //Use MirroredPetsNotGifted instead
            BonesAllowedUsers = Preferences.Get("BonesAllowedUsers", "");
            OverseerSendGameContext = Preferences.Get("OverseerSendGameContext", true);
            OverseerEnableClientTools = Preferences.Get(GHConstants.OverseerEnableClientToolsKey, GHConstants.OverseerEnableClientToolsDefault);
            OverseerEnableGameActions = Preferences.Get(GHConstants.OverseerEnableGameActionsKey, GHConstants.OverseerEnableGameActionsDefault);
            OverseerTermsAcceptedVersion = Preferences.Get(GHConstants.OverseerTermsAcceptedVersionKey, "") ?? "";
            Preferences.Remove(GHConstants.OverseerConsentAcceptedKey);
#if DEBUG
            OverseerUseLocalAddress = Preferences.Get("OverseerUseLocalAddress", false);
            LocalOverseerAddress =  Preferences.Get("LocalOverseerAddress", null);
            /* LocalOverseerUserName and LocalOverseerPassword are loaded from the secure
               store in MigrateAndLoadSecureCredentials. */
#endif
            EmptyWishIsNothing = Preferences.Get("EmptyWishIsNothing", true);
            RecommendedSettingsChecked = Preferences.Get("RecommendedSettingsChecked", false);
            RecordGame = Preferences.Get("RecordGame", false);
            AutoUploadReplays = Preferences.Get("AutoUploadReplays", false);
            UseGZipForReplays = Preferences.Get("UseGZipForReplays", GHConstants.GZipIsDefaultReplayCompression);
            OkOnDoubleClick = Preferences.Get("OkOnDoubleClick", IsDesktop);
            HoverInGetPosition = Preferences.Get("HoverInGetPosition", IsDesktop);
            GetPositionArrows = Preferences.Get("GetPositionArrows", false);
            LastUsedPlayerName = Preferences.Get("LastUsedPlayerName", "");
            LastUsedTournamentPlayerName = Preferences.Get("LastUsedTournamentPlayerName", "");
            GUITipsShown = Preferences.Get("GUITipsShown", false);
            RealPlayTime = Preferences.Get("RealPlayTime", 0L);
            DrawWallEnds = Preferences.Get("DrawWallEnds", GHConstants.DefaultDrawWallEnds);
            CustomScreenScale = Preferences.Get("CustomScreenScale", 0.0f); /* Note that preferences have a default of zero but the property return 1.0f */
            SaveFileTracking = Preferences.Get("SaveFileTracking", IsSaveFileTrackingNeeded && !string.IsNullOrEmpty(XlogUserName) && !string.IsNullOrEmpty(XlogPassword));

            bool usePlatformLoop = IsPlatformRenderLoopAvailable && Preferences.Get("UsePlatformRenderLoop", GHConstants.IsPlatformRenderLoopDefault);
            UsePlatformRenderLoop = usePlatformLoop;
            if (!usePlatformLoop)
                PlatformService?.OverrideAnimatorDuration();

#if GNH_MAUI && IOS
            try
            {
                Interlocked.Exchange(ref _isMetalAvailable, Metal.MTLDevice.SystemDefault != null ? 1 : 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                Interlocked.Exchange(ref _isMetalAvailable, 0);
            }
            Interlocked.Exchange(ref _isOpenGLESAvailable, ProbeOpenGLES() ? 1 : 0);
            if (!IsOpenGLESAvailable)
                MaybeWriteGHLog("OpenGL ES is unavailable; " + (IsMetalAvailable ? "the GPU canvases use Metal" : "the canvases draw without the GPU"),
                    true, GHConstants.SentryGnollHackGeneralCategoryName);
            SetSentryTag(GHConstants.SentryTagOpenGLES, IsOpenGLESAvailable ? "available" : "unavailable");
#endif
            UseMetal = Preferences.Get("UseMetal", IsUseMetalDefault);
            ApplyGPUCacheLimits(UseMetal);

            UseMipMap = Preferences.Get("UseMainMipMap", IsUseMainMipMapDefault);
            UseGPU = Preferences.Get("UseMainGLCanvas", IsUseMainGPUDefault);
            UseSurfaceView = Preferences.Get("UseSurfaceView", IsUseSurfaceViewDefault);
            UseAuxGPU = Preferences.Get("UseAuxiliaryGLCanvas", IsUseAuxGPUDefault);
            DisableAuxGPU = Preferences.Get("DisableAuxiliaryGLCanvas", IsDisableAuxGPUDefault);
            FixRects = Preferences.Get("FixRects", IsFixRectsDefault);
            FixFiltering = Preferences.Get("FixFiltering", IsFixFilteringDefault);
            RuntimeEffects = Preferences.Get("RuntimeEffects", GHConstants.DefaultRuntimeEffects);
            UseTileBatching = Preferences.Get("UseTileBatching", GHConstants.DefaultTileBatching);
            UseTextBlobCaching = Preferences.Get("UseTextBlobCaching", GHConstants.DefaultTextBlobCaching);
            DisableWindowsKey = Preferences.Get("DisableWindowsKey", false);
            AllowOptionKeys = Preferences.Get("AllowOptionKeys", false);
            DefaultVIKeys = Preferences.Get("DefaultVIKeys", false);
            /* Once per Steam Deck: earlier builds defaulted to showing shortcuts, and the Settings page saved that value */
            if (IsSteamDeck && !Preferences.Get("SteamDeckShortcutsDefaultApplied", false))
            {
                Preferences.Set("ShowKeyboardShortcuts", IsShowKeyboardShortcutsDefault);
                Preferences.Set("SteamDeckShortcutsDefaultApplied", true);
            }
            ShowKeyboardShortcuts = Preferences.Get("ShowKeyboardShortcuts", IsShowKeyboardShortcutsDefault);
            /* Once per Steam Deck: the Layout section's stone buttons start off, since the controller covers them;
               the Settings page saves whatever the player chooses afterwards */
            if (IsSteamDeck && !Preferences.Get("SteamDeckStoneButtonsDefaultApplied", false))
            {
                Preferences.Set("ShowAltZoomButton", false);
                Preferences.Set("ShowTravelModeButton", false);
                Preferences.Set("ShowAutoDigButton", false);
                Preferences.Set("ShowIgnoreStoppingButton", false);
                Preferences.Set("SteamDeckStoneButtonsDefaultApplied", true);
            }
            LoadGamepadSettings();
            UseSingleMoreCommandsPage = Preferences.Get("UseSingleMoreCommandsPage", IsDesktop);
            ShowSkillContextButton = Preferences.Get("ShowSkillContextButton", true);
            ShowPolearmContextButton = Preferences.Get("ShowPolearmContextButton", GHConstants.DefaultShowPolearmContextButton);
            EquipmentFlipAnimation = Preferences.Get("EquipmentFlipAnimation", true);
            ShowEquipmentIcons = Preferences.Get("ShowEquipmentIcons", true);

            ulong freeDiskSpaceInBytes = PlatformService?.GetDeviceFreeDiskSpaceInBytes() ?? 0;
            FreeDiskSpaceInBytes = freeDiskSpaceInBytes;
            if (freeDiskSpaceInBytes < GHConstants.LowFreeDiskSpaceThresholdInBytes)
            {
                if (RecordGame)
                {
                    RecordGame = false;
                    Preferences.Set("RecordGame", false);
                    InformAboutRecordingSetOff = true;
                }

                if (freeDiskSpaceInBytes < GHConstants.VeryLowFreeDiskSpaceThresholdInBytes)
                {
                    InformAboutFreeDiskSpace = true;
                }
            }

            BackButtonPressed += EmptyBackButtonPressed;
            DeviceDisplay.MainDisplayInfoChanged += DeviceDisplay_MainDisplayInfoChanged;

            InitializeScreenResolutions();
            CustomScreenResolutionWidth = (uint)Preferences.Get("CustomScreenResolutionWidth", 0);
            CustomScreenResolutionHeight = (uint)Preferences.Get("CustomScreenResolutionHeight", 0);
            CustomScreenResolutionRefreshRate = (uint)Preferences.Get("CustomScreenResolutionRefreshRate", 0);
            CustomScreenResolutionPriority = (uint)Preferences.Get("CustomScreenResolutionPriority", 1);
            SaveScreenResolution();
            ChangeToCustomScreenResolution();
            InitializePlatformRenderLoop();
            InitializeMemoryWarnings();
            GHStartupTimeline.Current.Mark(GHStartupMilestone.AppReady);
        }

        private static void DoMigrations()
        {
#if false //GNH_MAUI && ANDROID
            /* Switch off GPU for menus one time on MAUI Android if it is currently on */
            if(IsAndroid && !Preferences.Get("GNH420Build57AndroidAuxGPUCheckCompleted", false))
            {
                if (Preferences.ContainsKey("DisableAuxiliaryGLCanvas")) /* Revert to default, which is now on by default for Android */
                    Preferences.Remove("DisableAuxiliaryGLCanvas");
                Preferences.Set("GNH420Build57AndroidAuxGPUCheckCompleted", true);
            }
#endif
#if false
            /* Switch off Text Blob caching on Android and Windows as too slow */
            if (!IsiOS && !Preferences.Get("GNH430Build18AndroidTextCaching", false))
            {
                if (Preferences.ContainsKey("UseTextBlobCaching")) /* Revert to default, off on all platforms */
                    Preferences.Remove("UseTextBlobCaching");
                Preferences.Set("GNH430Build18AndroidTextCaching", true);
            }
#endif
#if false
            /* Clear AI files from the wrong directory (snapshot) */
            if (!Preferences.Get("GNH430Build19AiSnapshotFix", false))
            {
                ClearAiFilesFromSnapshot();
                Preferences.Set("GNH430Build19AiSnapshotFix", true);
            }
#endif
#if ANDROID
            /* Tile batching and text caching return to their Android defaults once */
            if (!Preferences.Get("GNH430AndroidBatchingCachingDefaults", false))
            {
                if (Preferences.ContainsKey("UseTileBatching"))
                    Preferences.Remove("UseTileBatching");
                if (Preferences.ContainsKey("UseTextBlobCaching"))
                    Preferences.Remove("UseTextBlobCaching");
                Preferences.Set("GNH430AndroidBatchingCachingDefaults", true);
            }
#endif
        }

        /* Map FPS: enum index in MapRefreshRate to frames per second in MapRefreshFPS, the retired default level to -1.
           Called from the main page's start-up tasks rather than DoMigrations, since the retired default depended on the
           refresh rate, which is known only once the main page is up (and on Avalonia after the first frames). */
        public static void MigrateMapRefreshRatePreference()
        {
            if (Preferences.ContainsKey("MapRefreshFPS") || !Preferences.ContainsKey("MapRefreshRate"))
                return;
#if GNH_AVALONIA
            bool isAvalonia = true;
#else
            bool isAvalonia = false;
#endif
            int legacyIndex = Preferences.Get("MapRefreshRate", -1);
            int rate = RoundedReconciledRefreshRate;
            int fps = GHMapFps.MigrateLegacyIndex(legacyIndex, rate, UsePlatformRenderLoop, isAvalonia);
            Preferences.Set("MapRefreshFPS", fps);
            MaybeWriteGHLog("Map FPS setting migrated: index " + legacyIndex + " at " + rate + " Hz -> " + fps);
        }

        /* The Map FPS setting: frames per second, or -1 for the default. Whether the refresh rate
           offers it is decided per frame by UIUtils.GetMainCanvasAnimationFrequency. */
        public static int GetMapRefreshFPSPreference()
        {
            int value = Preferences.Get("MapRefreshFPS", -1);
            return value > 0 ? value : -1;
        }

        private static void CheckSaveGameBreakingVersionWarning()
        {
            /* Version warnings */
            if (IsSaveGameBreakingChangeNotificationPeriodNow)
            {
                ulong currentGnollHackVersionNumber = GnollHackService?.GetVersionNumber() ?? _saveGameBreakingChangeVersionNumber;
                if (_saveGameBreakingChangeVersionNumber > currentGnollHackVersionNumber)
                {
                    InformAboutSaveGameBreakingVersion = !Preferences.Get("Version" + _saveGameBreakingChangeVersionShortText + "WarningShown", false);
                }
            }
        }

        public static void ClearAllFilesInMainDirectory()
        {
            string filesdir = GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                file.Delete();
            }
        }

        public readonly static string[] TxtFilesList = { "xcredits", "license", "logfile", "perm", "record", "symbols", "sysconf", "xlogfile", "defaults.gnh" };
        public readonly static string[] BinFilesList = { "nhdat" };

        public static void ClearCoreFiles()
        {
            string filesdir = GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                bool found = false;
                foreach (string txtfile in TxtFilesList)
                {
                    if (file.Name == txtfile)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    foreach (string binfile in BinFilesList)
                    {
                        if (file.Name == binfile)
                        {
                            found = true;
                            break;
                        }
                    }
                }
                if (found)
                {
                    if (file.Name != "logfile" && file.Name != "xlogfile" && file.Name != "record" && file.Name != "defaults.gnh")
                        file.Delete();
                }
            }
        }

        /* Why the preferences file could not be read at startup, or null. Set by the platform before
           MainPage starts; holds no file path. */
        public static string PreferencesLoadFailure { get; set; }

        /* Why GnollHack's own preferences could not be installed, or null. Set by the platform before
           MainPage starts. */
        public static string PreferencesInstallFailure { get; set; }

        public static void ReportPreferencesStartupProblems()
        {
            string installFailure = PreferencesInstallFailure;
            if (!string.IsNullOrEmpty(installFailure))
            {
                PreferencesInstallFailure = null;
                MaybeWriteGHLog("Preferences workaround not installed; MAUI's preferences are in use: " + installFailure,
                    true, GHConstants.SentryGnollHackGeneralCategoryName, true);
#if SENTRY
                SentrySdk.CaptureMessage("Preferences workaround not installed",
                    scope => scope.SetExtra("Failure", installFailure), SentryLevel.Warning);
#endif
            }

            string loadFailure = PreferencesLoadFailure;
            if (!string.IsNullOrEmpty(loadFailure))
            {
                PreferencesLoadFailure = null;
                MaybeWriteGHLog("Preferences file was unreadable at startup and the preferences were reset: " + loadFailure,
                    true, GHConstants.SentryGnollHackGeneralCategoryName, true);
#if SENTRY
                SentrySdk.CaptureMessage("Preferences file unreadable at startup",
                    scope => scope.SetExtra("Failure", loadFailure), SentryLevel.Warning);
#endif
            }
        }

        public static void ClearTopScores()
        {
            string filesdir = GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name == "logfile" || file.Name == "xlogfile")
                    file.Delete();
            }
        }

        public static void ClearSavedGames()
        {
            string filesdir = GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SaveDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    file.Delete();
                }
            }
        }

        public static void ClearDumplogs()
        {
            string filesdir = GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.DumplogDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearSnapshots()
        {
            string filesdir = GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearAiFiles()
        {
            string filesdir = GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.AiDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        private static void ClearAiFilesFromSnapshot()
        {
            string filesdir = GHPath;
            /* AI files that a sysconf pointing at the snapshot directory leaves there; the rest of that directory belongs to SnapshotPage */
            string snapshotdirpath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(snapshotdirpath))
            {
                DirectoryInfo disnap = new DirectoryInfo(snapshotdirpath);
                foreach (FileInfo file in disnap.GetFiles())
                {
                    if (!file.Name.EndsWith(AiSnapshotHtmlSuffix, StringComparison.OrdinalIgnoreCase)
                        && !file.Name.EndsWith(AiSnapshotNativeTextSuffix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        private const string AiSnapshotHtmlSuffix = ".ai.html";
        private const string AiSnapshotNativeTextSuffix = ".ai.txt"; /* AIFILE in sysconf */

        /// <summary>
        /// Generates an AI snapshot and returns its text with LF line endings.
        /// The game thread produces the snapshot on its next poll, so this can be awaited from any thread.
        /// </summary>
        /// <returns>The untruncated snapshot text and the full path of its file, or null if there is no
        /// running game, the game thread does not answer within GHConstants.AiSnapshotTimeoutMs, or the
        /// native side refuses or fails.</returns>
        public static async Task<AiSnapshotResult> GenerateAiSnapshotTextAsync()
        {
            GHGame curGame = CurrentGHGame;
            if (curGame == null)
                return null;

            /* Earlier snapshot files are left for the startup wipe, since a share target may still be reading one */
            Task<string> request = curGame.RequestAiSnapshotPathAsync();
            Task finished = await Task.WhenAny(request, Task.Delay(GHConstants.AiSnapshotTimeoutMs));
            if (finished != request)
            {
                curGame.WithdrawAiSnapshotRequest(request);
                return null;
            }

            string textpath = await request;
            if (string.IsNullOrEmpty(textpath))
                return null;

            /* The native side returns the sysconf path, which is relative to the GnollHack directory */
            if (!Path.IsPathRooted(textpath))
                textpath = Path.Combine(GHPath, textpath);
            /* sysconf writes the path with forward slashes, which the Windows share API rejects */
            textpath = Path.GetFullPath(textpath);
            if (!File.Exists(textpath))
                return null;

            /* The C runtime writes CRLF on Windows; TruncateSnapshotForLlm() splits on LF */
            string text = File.ReadAllText(textpath).Replace("\r\n", "\n").Replace('\r', '\n');
            return new AiSnapshotResult(text.Trim(), textpath);
        }

        public static void ClearBones()
        {
            string filesdir = GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name.Length > 4 && file.Name.Substring(0, 4) == "bon-")
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }


        private static DateTime _nowAtInit;

        private static bool _saveGameBreakingChangeNotificationOn = false;
        private static DateTime _saveGameBreakingChangePublishDate = new DateTime(2026, 07, 01);
        private static DateTime _saveGameBreakingChangeLatestImminentDate = new DateTime(2026, 09, 30);
        private static DateTime _saveGameBreakingChangeExpiryDate = new DateTime(2027, 06, 30);
        private static ulong _saveGameBreakingChangeVersionNumber = 0x04030000UL;
        private static string _saveGameBreakingChangeVersionShortText = "430";
        private static string _saveGameBreakingChangeVersionLongText = "4.3.0";
        private static string _saveGameBreakingChangeVersionDescription = "";

        public static bool IsSaveGameBreakingChangeUpcoming => _saveGameBreakingChangeNotificationOn ? _nowAtInit >= _saveGameBreakingChangePublishDate && _nowAtInit <= _saveGameBreakingChangeLatestImminentDate : false;

        public static bool IsSaveGameBreakingChangeNotificationPeriodNow => _saveGameBreakingChangeNotificationOn ? _nowAtInit >= _saveGameBreakingChangePublishDate && _nowAtInit <= _saveGameBreakingChangeExpiryDate : false;

        public static bool IsSaveGameBreakingNotificationOn => _saveGameBreakingChangeNotificationOn;
        public static string UpcomingSaveGameBreakingVersionShortText => _saveGameBreakingChangeVersionShortText;
        public static string UpcomingSaveGameBreakingVersionText => _saveGameBreakingChangeVersionLongText;
        public static string UpcomingSaveGameBreakingDescriptionText => _saveGameBreakingChangeVersionDescription;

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

        private static long _usedBitmapBytes = 0L;
        public static ulong UsedBitmapBytes { get { return (ulong)Interlocked.CompareExchange(ref _usedBitmapBytes, 0L, 0L); } set { Interlocked.Exchange(ref _usedBitmapBytes, (long)value); } }
        public static void AddUsedBitmapBytes(long amount)
        {
            Interlocked.Add(ref _usedBitmapBytes, amount);
        }

        /* The decoded tile sheets' share of UsedBitmapBytes */
        private static long _tileSheetBytes = 0L;
        public static long TileSheetBytes { get { return Interlocked.Read(ref _tileSheetBytes); } }

        public static bool AreTileSheetsLoaded
        {
            get { return _tileMap[0] != null && _tileMap[1] != null && _tileMap[2] != null; }
        }

        /* Main thread only, after every canvas that draws the sheets has stopped painting */
        public static void ReleaseTileSheets()
        {
            SKImage[] images = new SKImage[3];
            int i;
            for (i = 0; i < images.Length; i++)
            {
                images[i] = _tileMap[i];
                _tileMap[i] = null;
            }

            long released = 0L;
            for (i = 0; i < images.Length; i++)
            {
                SKImage image = images[i];
                if (image == null)
                    continue;
                long bytes = image.Info.BytesSize64;
                AddUsedBitmapBytes(-bytes);
                Interlocked.Add(ref _tileSheetBytes, -bytes);
                released += bytes;
                try
                {
                    image.Dispose();
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("ReleaseTileSheets: " + ex.Message);
                }
            }
            AddSentryBreadcrumb("Tile sheets released: " + (released / (1024L * 1024L)) + " MB", GHConstants.SentryGnollHackGeneralCategoryName);
        }

        /* True on Android devices with less than GHConstants.LowMemoryPolicyThresholdBytes of memory, or in Debug
           builds when the override file is in GHPath */
        public static bool LowMemoryPolicyActive { get; private set; }

        private static bool ComputeLowMemoryPolicy()
        {
            if (!IsAndroid)
                return false;
            if (TotalMemory > 0 && TotalMemory < GHConstants.LowMemoryPolicyThresholdBytes)
                return true;
            if (IsDebug)
            {
                try
                {
                    return File.Exists(Path.Combine(GHPath, GHConstants.LowMemoryPolicyOverrideFileName));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("ComputeLowMemoryPolicy: " + ex.Message);
                }
            }
            return false;
        }

        private static long _freeDiskSpaceInBytes = 0L;
        public static ulong FreeDiskSpaceInBytes { get { return (ulong)Interlocked.CompareExchange(ref _freeDiskSpaceInBytes, 0L, 0L); } set { Interlocked.Exchange(ref _freeDiskSpaceInBytes, (long)value); } }
        /* Refreshes on the thread pool; no platform's provider needs the UI thread */
        public static void UpdateFreeDiskSpace()
        {
            try
            {
                Task.Run(() => RefreshFreeDiskSpace());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static void RefreshFreeDiskSpace()
        {
            try
            {
                FreeDiskSpaceInBytes = PlatformService?.GetDeviceFreeDiskSpaceInBytes() ?? 0;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static long _memUsage = 0;
        public static long MemoryUsageInBytes { get { return Interlocked.CompareExchange(ref _memUsage, 0L, 0L); } set { Interlocked.Exchange(ref _memUsage, value); } }

        /* Refreshes on the thread pool; no platform's provider needs the UI thread */
        public static void UpdateUsedMemory()
        {
            try
            {
                Task.Run(() => RefreshUsedMemory());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private static void RefreshUsedMemory()
        {
            try
            {
                MemoryUsageInBytes = GetUsedMemoryInBytes();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        /* True while a game or replay runs in the foreground. Diagnostic timers then only mark their jobs due,
           and the jobs run at the GHDiagnosticsScheduler spots. */
        public static bool IsInGameForDiagnostics
        {
            get { return GameStarted && !IsSuspended; }
        }

        private static KeyMap[] _tempKeyMapArray = new KeyMap[256];
        private static KeyMap[] _keyMapArray = new KeyMap[256];
        private static KeyMap[] KeyMapArray { get { return Interlocked.CompareExchange(ref _keyMapArray, null, null); } set { Interlocked.Exchange(ref _keyMapArray, value); } }

        public static int MapCommand(int c)
        {
            if (c <= 0 || c >= 256)
                return c;

            KeyMap[] arr = KeyMapArray;
            if (arr[c].MappedCommand == 0)
                return c;
            else
                return arr[c].MappedCommand;
        }

        private static int _closingApp = 0;
        public static bool CheckCloseAndSetTrue { get { return Interlocked.Exchange(ref _closingApp, 1) != 0; } }
        public static bool IsAppClosing { get { return Interlocked.CompareExchange(ref _closingApp, 0, 0) != 0; } }


        private static int _isCriticalClearCachesAndMemoryOk = 1;
        public static bool IsCriticalClearCachesAndMemoryOk { get { return Interlocked.CompareExchange(ref _isCriticalClearCachesAndMemoryOk, 0, 0) != 0; } set { Interlocked.Exchange(ref _isCriticalClearCachesAndMemoryOk, value ? 1 : 0); } }
        private static int _isCompleteClearCachesAndMemoryOk = 1;
        public static bool IsCompleteClearCachesAndMemoryOk { get { return Interlocked.CompareExchange(ref _isCompleteClearCachesAndMemoryOk, 0, 0) != 0; } set { Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, value ? 1 : 0); } }

        /* Memory warnings received at any level since startup */
        public static int MemoryPressureEventCount;

        /* Levels are coded (int)MemoryPressureLevel + 1; 0 means none received */
        private static int _lastMemoryPressureLevel = 0;
        private static long _lastMemoryPressureUtcTicks = 0L;
        private static int _highestMemoryPressureLevel = 0;
        public static int LastMemoryPressureLevel { get { return Interlocked.CompareExchange(ref _lastMemoryPressureLevel, 0, 0); } }
        public static long LastMemoryPressureUtcTicks { get { return Interlocked.Read(ref _lastMemoryPressureUtcTicks); } }
        /* Background excluded, since it arrives only after the app has left the foreground */
        public static int HighestMemoryPressureLevel { get { return Interlocked.CompareExchange(ref _highestMemoryPressureLevel, 0, 0); } }
        public static event Action<MemoryPressureLevel> MemoryPressureReceived;

        /* Off the UI thread, once per process, from MainPage's first appearance */
        public static LowMemoryExitNoticeKind CheckPreviousLowMemoryExit()
        {
            try
            {
                if (!CrashInfoWarnings)
                    return LowMemoryExitNoticeKind.None;
                GHPreviousProcessExit exit = PlatformService?.GetPreviousProcessExit();
                if (exit == null)
                    return LowMemoryExitNoticeKind.None;
                if (IsDebug && File.Exists(Path.Combine(GHPath, GHConstants.LowMemoryExitNoticeOverrideFileName)))
                    exit.Reason = GHLowMemoryExitNotice.ReasonLowMemory;
                long lastShown = Preferences.Get("LowMemoryExitNoticeTimestamp", 0L);
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                bool firstLaunchOfThisBuild = VersionTracking.IsFirstLaunchForCurrentBuild;
                LowMemoryExitNoticeKind kind = GHLowMemoryExitNotice.Classify(exit, PreviousSessionEndedSuspended,
                    firstLaunchOfThisBuild, lastShown, now);
                /* On a build's first launch the exit is marked seen as well, so that it cannot come back on a
                   later launch whose own previous process died without an exit record, such as on power loss */
                if (kind != LowMemoryExitNoticeKind.None || (firstLaunchOfThisBuild && exit.TimestampUnixMs > lastShown))
                    Preferences.Set("LowMemoryExitNoticeTimestamp", exit.TimestampUnixMs);
                if (kind != LowMemoryExitNoticeKind.None)
                    AddSentryBreadcrumb("Previous session ended for lack of memory: " + kind, GHConstants.SentryGnollHackGeneralCategoryName);
                return kind;
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("CheckPreviousLowMemoryExit: " + ex.Message);
                return LowMemoryExitNoticeKind.None;
            }
        }

        private static void HandleMemoryWarning(MemoryPressureLevel level)
        {
            Interlocked.Increment(ref MemoryPressureEventCount);
            int codedLevel = (int)level + 1;
            Interlocked.Exchange(ref _lastMemoryPressureLevel, codedLevel);
            Interlocked.Exchange(ref _lastMemoryPressureUtcTicks, DateTime.UtcNow.Ticks);
            if (level != MemoryPressureLevel.Background)
            {
                int highest = Interlocked.CompareExchange(ref _highestMemoryPressureLevel, 0, 0);
                while (codedLevel > highest)
                {
                    int previous = Interlocked.CompareExchange(ref _highestMemoryPressureLevel, codedLevel, highest);
                    if (previous == highest)
                        break;
                    highest = previous;
                }
            }

            /* Raised before the collection below starts, so that a listener's work is not queued behind it */
            Action<MemoryPressureLevel> handler = MemoryPressureReceived;
            if (handler != null)
            {
                try
                {
                    handler(level);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("MemoryPressureReceived: " + ex.Message);
                }
            }

            switch (level)
            {
                case MemoryPressureLevel.Low:
                case MemoryPressureLevel.Medium:
                    break;
                case MemoryPressureLevel.Critical:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCriticalClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
                case MemoryPressureLevel.Background:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        /* Written before the collection starts, so that it survives a freeze or a kill during it */
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CollectGarbageForMemoryPressure(true); /* Due to backgrounding must be done first */
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
                case MemoryPressureLevel.Complete:
                    if (!IsAppClosing && Interlocked.Exchange(ref _isCompleteClearCachesAndMemoryOk, 0) == 1)
                    {
                        ulong TotalMemInMB = TotalMemory / (1024 * 1024);
                        long UsedMemInBytes = GetUsedMemoryInBytes();
                        long UsedMemInMB = UsedMemInBytes == -1 ? -1 : UsedMemInBytes / (1024 * 1024);
                        /* Written before the collection starts, so that it survives a freeze or a kill during it */
                        AddSentryBreadcrumb("MemoryWarning at " + level.ToString() + " (" + UsedMemInMB + " / " + TotalMemInMB + " MB)", GHConstants.SentryGnollHackGeneralCategoryName);
                        CollectGarbageForMemoryPressure(true); /* Do this already here too, as we may not be able to wait until after clearing caches */
                        CurrentGamePage?.RequestClearCaches((int)level);
                    }
                    break;
            }
        }

        private static int _mainPageConstructorRunNumber = 0;
        public static int MainPageConstructorRunNumber { get { return Interlocked.CompareExchange(ref _mainPageConstructorRunNumber, 0, 0); } set { Interlocked.Exchange(ref _mainPageConstructorRunNumber, value); } }
        public static void IncrementMainConstructorRunNumber()
        {
            Interlocked.Increment(ref _mainPageConstructorRunNumber);
        }

        private static int _gameStarted = 0;
        public static bool GameStarted
        {
            get { return Interlocked.CompareExchange(ref _gameStarted, 0, 0) != 0; }
            set
            {
                Interlocked.Exchange(ref _gameStarted, value ? 1 : 0);
                Interlocked.Exchange(ref _gameStartedUtcTicks, value ? DateTime.UtcNow.Ticks : 0L);
                Interlocked.Exchange(ref _gameLoadedUtcTicks, 0L);
            }
        }
        /* UTC ticks when GameStarted was last set true; 0 while no game is running */
        private static long _gameStartedUtcTicks = 0L;
        public static long GameStartedUtcTicks { get { return Interlocked.Read(ref _gameStartedUtcTicks); } }

        /* UTC ticks when the running game finished loading; 0 while loading or with no game */
        private static long _gameLoadedUtcTicks = 0L;
        public static long GameLoadedUtcTicks { get { return Interlocked.Read(ref _gameLoadedUtcTicks); } }
        public static void MarkGameLoaded()
        {
            Interlocked.Exchange(ref _gameLoadedUtcTicks, DateTime.UtcNow.Ticks);
        }

        private static int _mainScreenMusicStarted = 0;
        public static bool MainScreenMusicStarted { get { return Interlocked.CompareExchange(ref _mainScreenMusicStarted, 0, 0) != 0; } set { Interlocked.Exchange(ref _mainScreenMusicStarted, value ? 1 : 0); } }

        public static void PlayMainScreenMusic()
        {
            try
            {
                int res = FmodService != null ? FmodService.PlayUIMusic(GHConstants.IntroGHSound, GHConstants.IntroEventPath, GHConstants.IntroBankId, GHConstants.IntroMusicVolume, 1.0f) : 1;
                if (res == 0) /* RESULT.OK; FMOD refuses the call while the mixer is suspended */
                    MainScreenMusicStarted = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Playing main screen music failed: " + ex.Message);
            }
        }

        private static int _doAppExitOnReturn = 0;
        public static bool DoAppExitOnReturn { get { return Interlocked.CompareExchange(ref _doAppExitOnReturn, 0, 0) != 0; } set { Interlocked.Exchange(ref _doAppExitOnReturn, value ? 1 : 0); } }

        private static int _handlingKeyPress = 0;
        public static bool PushingModalPage { get { return Interlocked.CompareExchange(ref _handlingKeyPress, 0, 0) != 0; } set { Interlocked.Exchange(ref _handlingKeyPress, value ? 1 : 0); } }


#if WINDOWS
        /* 0 = not subscribed, 1 = managed CompositionTarget.Rendering event, 2 = raw ABI subscription */
        private static int _windowsRenderSubscription = 0;

        private static void SubscribeManagedRendering()
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += CompositionTarget_Rendering;
            _windowsRenderSubscription = 1;
        }

#if ENABLE_RAW_RENDERING
        private static int _rawRenderingLivenessChecks = 0;
        private static int _rawRenderingSilentActiveChecks = 0;
        private static int _rawRenderingLivenessCheckStarted = 0;
        private static readonly Action _rawRenderingCallback = RawRenderingCallback;

        private static void RawRenderingCallback()
        {
            CompositionTarget_Rendering(null, null);
        }

        // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
        /* Called once the MAUI window exists: before that, MainThread cannot reach the UI thread from the thread pool */
        public static void StartRawRenderingLivenessCheck()
        {
            if (_windowsRenderSubscription != 2 || Interlocked.Exchange(ref _rawRenderingLivenessCheckStarted, 1) != 0)
                return;
            ScheduleRawRenderingLivenessCheck();
        }

        // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
        private static void ScheduleRawRenderingLivenessCheck()
        {
            Task.Delay(GHConstants.RawRenderingLivenessCheckMs).ContinueWith(t =>
            {
                try
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        try
                        {
                            if (_windowsRenderSubscription != 2 || RenderingSubscriptionWindows.CallbackCount > 0)
                                return;
                            if (PlatformAppActive)
                            {
                                if (++_rawRenderingSilentActiveChecks >= 2)
                                {
                                    RenderingSubscriptionWindows.Unsubscribe();
                                    SubscribeManagedRendering();
                                    MaybeWriteGHLog("Render loop: raw Rendering subscription delivered no frames; using the managed subscription",
                                                    true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    return;
                                }
                            }
                            else
                            {
                                _rawRenderingSilentActiveChecks = 0;
                            }
                            if (++_rawRenderingLivenessChecks < 12)
                                ScheduleRawRenderingLivenessCheck();
                        }
                        catch (Exception ex)
                        {
                            MaybeWriteGHLog("Render loop: raw Rendering liveness check failed: " + ex.Message,
                                            true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    });
                }
                catch (Exception ex)
                {
                    /* The UI dispatcher queue has shut down */
                    Debug.WriteLine(ex.Message);
                }
            });
        }
#endif

        private static bool TryGetRenderingTimeTicks(object e, out long ticks)
        {
            Microsoft.UI.Xaml.Media.RenderingEventArgs renderingArgs = e as Microsoft.UI.Xaml.Media.RenderingEventArgs;
            if (renderingArgs != null)
            {
                ticks = renderingArgs.RenderingTime.Ticks;
                return true;
            }
#if ENABLE_RAW_RENDERING
            return RenderingSubscriptionWindows.TryGetCurrentRenderingTimeTicks(out ticks);
#else
            ticks = 0;
            return false;
#endif
        }
#endif

        public static string RenderSubscriptionName
        {
            get
            {
#if WINDOWS
                switch (_windowsRenderSubscription)
                {
                case 1:
                    return "managed";
                case 2:
                    return "raw";
                default:
                    return "none";
                }
#else
                return "platform";
#endif
            }
        }

#if ANDROID
        //private static ValueAnimator _platformAnimator = null;
        private static ChoreographerFrameTicker _platformTicker = null;
        private static int _platformClockAnchorCounter = 0;
#elif IOS
        private static DisplayLinkTicker _platformTicker = null;
        private static int _refreshRateSampled = 0;
#endif

        private static void InitializePlatformRenderLoop()
        {
            GHCadenceMonitor.ChangeLog = MaybeWriteScreenLog;
            /* The UI-thread probe and the window command poller run exactly while the frame
               timeline records */
            GHPresentFeedback.ActiveChanged = active =>
            {
                GHPerformanceRunRecord.OnTimelineActivated(active);
                if (active)
                {
                    GHUiThreadProbe.Reset();
#if GNH_MAUI
                    GHUiThreadProbe.Start(Microsoft.Maui.Controls.Application.Current?.Dispatcher);
#else
                    GHUiThreadProbe.Start();
#endif
                    GHUiThreadProbe.BeginWindow();
                }
                else
                {
                    GHUiThreadProbe.EndWindow();
                    GHUiThreadProbe.Stop();
                }
            };
#if WINDOWS
            GHPresentFeedback.Register(new PresentFeedbackWindows());
#if ENABLE_RAW_RENDERING
            // WORKAROUND(WA-WINUI-0002): CompositionTarget.Rendering allocates event-args wrappers every frame
            if (RenderingSubscriptionWindows.TrySubscribe(_rawRenderingCallback))
            {
                _windowsRenderSubscription = 2;
            }
            else
            {
                SubscribeManagedRendering();
            }
#else
            SubscribeManagedRendering();
#endif
            MaybeWriteGHLog("Render loop: " + RenderSubscriptionName + " Rendering subscription",
                            true, GHConstants.SentryGnollHackGeneralCategoryName);
#elif ANDROID
            GHPresentFeedback.Register(new PresentFeedbackAndroid());
            _platformTicker = new ChoreographerFrameTicker();
            _platformTicker.Start(frameTimeNanos =>
            {
                if (GHFrameTimeline.IsEnabled)
                {
                    /* frameTimeNanos is System.nanoTime; re-anchored about once a second */
                    if ((_platformClockAnchorCounter++ & 63) == 0 || !GHFrameTimeline.HasClockAnchor)
                    {
                        long before = Stopwatch.GetTimestamp();
                        long nanos = Java.Lang.JavaSystem.NanoTime();
                        long after = Stopwatch.GetTimestamp();
                        GHFrameTimeline.UpdatePlatformClockAnchor(nanos, before + (after - before) / 2);
                    }
                    GHFrameTimeline.SetPendingPlatformFrame(GHFrameTimeline.PlatformNanosToTicks(frameTimeNanos), 0, 0);
                }
                CompositionTarget_Rendering(null, EventArgs.Empty);
            });

            /* Cache the actual display refresh rate (MAUI may report an incorrect value) */
            PlatformRefreshRate = DisplayInfoAndroid.GetRefreshRateHz();
#elif IOS
            GHPresentFeedback.Register(new PresentFeedbackiOS());
            _platformTicker = new DisplayLinkTicker();

            _platformTicker.Start(deltaTime =>
            {
                /* CADisplayLink.Duration is only valid after the first callback */
                if (Interlocked.CompareExchange(ref _refreshRateSampled, 1, 0) == 0)
                {
                    try
                    {
                        PlatformRefreshRate = (float)_platformTicker.GetRefreshRateHz();
                    }
                    catch (Exception ex)
                    {
                        PlatformRefreshRate = 60f; // Fallback to 60Hz
                        Debug.WriteLine(ex.Message);
                    }
                }
                CompositionTarget_Rendering(null, EventArgs.Empty);
            });
#elif GNH_AVALONIA
            /* The frame loop itself starts when the Avalonia window opens (GHAvaloniaWindowHooks) */
            Interlocked.Exchange(ref _avaloniaLoopActive, 1);
#endif
        }

#if GNH_AVALONIA
        private static int _avaloniaLoopActive = 0;
        private static float _lastAvaloniaRefreshRate = 0f;

        /* Called by GHAvaloniaFrameLoop on the UI thread once per Avalonia animation frame */
        public static void OnPlatformFrame(float refreshRate)
        {
            if (Interlocked.CompareExchange(ref _avaloniaLoopActive, 0, 0) == 0)
                return;
            if (refreshRate > 0 && Math.Abs(refreshRate - _lastAvaloniaRefreshRate) >= 0.5f)
            {
                _lastAvaloniaRefreshRate = refreshRate;
                PlatformRefreshRate = refreshRate;
            }
            /* Avalonia reports no presentation time, so the vsync time is left unknown */
            if (GHFrameTimeline.IsEnabled)
                GHFrameTimeline.SetPendingPlatformFrame(0, 0, 0);
            CompositionTarget_Rendering(null, EventArgs.Empty);
        }
#endif

        public static long GetUsedManagedMemoryInBytes()
        {
            try
            {
                return GC.GetTotalMemory(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return -1;
            }
        }

        public static long GetUsedMemoryInBytes()
        {
            try
            {
#if IOS
                ulong mem = _platformService?.GetUsedMemoryInBytes() ?? 0;
                if (mem > 0)
                    return (long)mem;
                return -1;
#else
                var process = Process.GetCurrentProcess();
                return process?.WorkingSet64 ?? -1;
#endif
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return -1;
            }
        }

        public static void LogMemory(string tag = "")
        {
            if (LowLevelLogging)
            {
                try
                {
                    var managed = GC.GetTotalMemory(false);
                    var total = GetUsedMemoryInBytes();
                    MaybeWriteLowLevelGHLog(tag);
                    MaybeWriteLowLevelGHLog((total >= 0 ? $"Total: {total / (1024 * 1024)} MB, " : "") +
                                      $"Managed: {managed / (1024 * 1024)} MB");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static void SetWindowFocus()
        {
#if WINDOWS
            if (Microsoft.Maui.Controls.Application.Current?.Windows?.Count > 0)
            {
                WindowFocused = WindowFocusHelper.IsAppWindowFocused(Microsoft.Maui.Controls.Application.Current?.Windows[0]);
            }
#endif
        }

        private static int _usePlatformAnimationLoop = 0;
        public static bool UsePlatformRenderLoop { get { return IsPlatformRenderLoopAvailable && Interlocked.CompareExchange(ref _usePlatformAnimationLoop, 0, 0) != 0; } set { Interlocked.Exchange(ref _usePlatformAnimationLoop, value ? 1 : 0); } }
        public static bool IsPlatformRenderLoopAvailable
        {
            get
            {
#if GNH_MAUI && (WINDOWS || ANDROID || IOS || GNH_AVALONIA)
                return true;
#else
                return false;
#endif
            }
        }

        private static readonly Stopwatch _renderingStopWatch = new Stopwatch();
        private static long _renderingCounter = 0;
        private static long _lostResumeDetectedTicks = 0; /* Debounce for lost-resume watchdog */
        private static long _lastPaintCounter = 0;        /* Paint stall detection */
        private static long _paintStallDetectedTicks = 0;  /* When we first noticed the stall */
        private static bool _paintStallWarningEmitted = false;
        private static void CompositionTarget_Rendering(object sender, object e)
        {
#if WINDOWS
            GHWinUIGamepad.OnFrame(Stopwatch.GetTimestamp());
#elif ANDROID
            GHAndroidGamepad.OnFrame(Stopwatch.GetTimestamp());
#elif IOS
            GHiOSGamepad.OnFrame(Stopwatch.GetTimestamp());
#endif
            long counter = Interlocked.Increment(ref _renderingCounter);
            if (counter == long.MaxValue)
            {
                Interlocked.Exchange(ref _renderingCounter, 0L);
                counter = 0;
            }

            FrameTimeProfiler.BeginFrame(counter);
            GHPresentFeedback.Sync();
#if WINDOWS
            /* RenderingTime has its own epoch; only its cadence is used. The vsync comes from DWM,
               whose query is not part of the callback's lateness. */
            long timelineCallbackStart = 0;
            if (GHFrameTimeline.IsEnabled)
            {
                long callbackStart = Stopwatch.GetTimestamp();
                long renderingTimeTicks;
                if (TryGetRenderingTimeTicks(e, out renderingTimeTicks))
                {
                    timelineCallbackStart = callbackStart;
                    PresentFeedbackWindows.CaptureFrame(GHFrameTimeline.TimeSpanTicksToTicks(renderingTimeTicks));
                }
            }
            long timelineFrameId = GHFrameTimeline.BeginTick(timelineCallbackStart);
#else
            long timelineFrameId = GHFrameTimeline.BeginTick();
#endif
            GHPresentFeedback.TickBegin(timelineFrameId);
            GHPacingDecision pacing = GHPacingDecision.NotSet;
            bool auxiliaryCanvas = false;
            GHGame ghGame = CurrentGHGame;
            try
            {
                /* --- Resume watchdog (runs only while parked or suspended) --- */
                bool parked = ghGame?.IsWaitingForResume ?? false;
                if (parked || IsSuspended)
                {
                    RefreshPlatformAppActive(); /* Only polled in these rare states, so no per-frame cost */
                    if (IsSuspended && PlatformAppActive)
                    {
                        /* Frames are arriving and the platform says we are active, yet we
                         * still think we are asleep: the resume event was lost.
                         * Debounced by LostResumeDetectTimeoutMs. */
                        long nowTicks = DateTime.UtcNow.Ticks;
                        long prev = Interlocked.CompareExchange(ref _lostResumeDetectedTicks, nowTicks, 0);
                        if (prev != 0 && (nowTicks - prev) / TimeSpan.TicksPerMillisecond
                                         > GHConstants.LostResumeDetectTimeoutMs)
                        {
                            Interlocked.Exchange(ref _lostResumeDetectedTicks, 0);
                            MaybeWriteGHLog("CompositionTarget_Rendering: Lost resume detected; forcing HandleResume",
                                            true, GHConstants.SentryGnollHackGeneralCategoryName);
                            /* This runs inside a platform display-link callback, so an
                             * escaping exception would take down the app rather than
                             * merely leave it frozen. */
                            try
                            {
                                HandleResume(false);
                            }
                            catch (Exception ex)
                            {
                                MaybeWriteGHLog("CompositionTarget_Rendering: Forced HandleResume failed: " + ex.Message,
                                                true, GHConstants.SentryGnollHackGeneralCategoryName);
                            }
                        }
                    }
                    else
                    {
                        Interlocked.Exchange(ref _lostResumeDetectedTicks, 0);
                    }
                    /* Note: the park itself is never broken from here. Unparking is
                     * event-driven (OnFocus / iOS OnActivated) and, as a last resort,
                     * time-based inside the park loop itself, which requires the app to
                     * be verifiably foreground-active for ParkAutoResumeTimeoutMs. Doing
                     * it here would unpark while the app is merely inactive (a
                     * notification banner or the app-switcher preview still renders
                     * frames), which would restore - and thereby consume - the save file
                     * right before the app is backgrounded. */
                }

                if (!UsePlatformRenderLoop || IsSuspended)
                {
                    pacing = IsSuspended ? GHPacingDecision.Suspended : GHPacingDecision.PlatformLoopOff;
                    return;
                }
#if WINDOWS && GNH_MAUI
                // WORKAROUND(WA-WINUI-0007): WriteableBitmap updates pile up shared surfaces while the display is off
                if (GHConstants.PauseGameRenderingWhenUnseen && EnvironmentStateWindows.IsDisplayOff)
                {
                    pacing = GHPacingDecision.Suspended;
                    return;
                }
#endif

                GamePage curGamePage = CurrentGamePage;
                if (curGamePage == null)
                {
                    pacing = GHPacingDecision.NoGamePage;
                    return;
                }
                if (ghGame == null)
                {
                    pacing = GHPacingDecision.NoGame;
                    return;
                }

#if WINDOWS
                ScreenResolutionItem curRes = CurrentScreenResolution;
                if (curRes == null)
                {
                    pacing = GHPacingDecision.NoResolution;
                    return;
                }
                int screenRefreshRate = (int)curRes.RefreshRate;
#else
                int screenRefreshRate = RoundedReconciledRefreshRate;
#endif
                int mapRefreshSetting = curGamePage.MapRefreshRate;
                CanvasTypes canvasType = curGamePage.GetActiveCanvas();
                FrameTimeProfiler.TrackCanvasType(canvasType == CanvasTypes.MainCanvas);
                int refreshRate;
                switch (canvasType)
                {
                    case CanvasTypes.MainCanvas:
                        refreshRate = UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting, screenRefreshRate);
                        break;
                    case CanvasTypes.MenuCanvas:
                    case CanvasTypes.CommandCanvas:
                    case CanvasTypes.TextCanvas:
                        refreshRate = UIUtils.GetAuxiliaryCanvasAnimationFrequency(mapRefreshSetting, screenRefreshRate);
                        break;
                    default:
                        refreshRate = 60;
                        break;
                }
                auxiliaryCanvas = canvasType != CanvasTypes.MainCanvas;
                GHFrameTimeline.StampTarget(refreshRate, screenRefreshRate);

                /* --- Paint stall diagnostic (no recovery action) ---
                 * Only meaningful while the map canvas is the active canvas and frames are
                 * actually expected: the main canvas paint handler deliberately returns
                 * early while a menu, text window, the command page or the loading screen
                 * is up, which would otherwise look like a stall. */
                if (canvasType == CanvasTypes.MainCanvas && curGamePage.IsMainCanvasPaintExpected)
                {
                    long curPaintCount = curGamePage.MainFPSCounterValue;
                    if (curPaintCount != Interlocked.Exchange(ref _lastPaintCounter, curPaintCount))
                    {
                        _paintStallWarningEmitted = false;
                        Interlocked.Exchange(ref _paintStallDetectedTicks, 0);
                    }
                    else if (!parked)
                    {
                        long now = DateTime.UtcNow.Ticks;
                        long prev = Interlocked.CompareExchange(ref _paintStallDetectedTicks, now, 0);
                        if (prev != 0 && !_paintStallWarningEmitted
                            && (now - prev) / TimeSpan.TicksPerMillisecond > GHConstants.PaintStallWarningMs)
                        {
                            _paintStallWarningEmitted = true;
                            MaybeWriteGHLog("CompositionTarget_Rendering: Paint stall detected"
                                + " (IsSuspended=" + IsSuspended
                                + ", IsResizing=" + curGamePage.IsResizing
                                + ", RefreshScreen=" + curGamePage.RefreshScreen
                                + ", PlatformAppActive=" + PlatformAppActive + ")",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                }
                else
                {
                    _paintStallWarningEmitted = false;
                    Interlocked.Exchange(ref _paintStallDetectedTicks, 0);
                    Interlocked.Exchange(ref _lastPaintCounter, curGamePage.MainFPSCounterValue);
                }

                if (!_renderingStopWatch.IsRunning)
                {
                    _renderingStopWatch.Restart();
                }
                else
                {
                    _renderingStopWatch.Stop();
                    long ticks = _renderingStopWatch.ElapsedTicks;
                    _renderingStopWatch.Restart();
                    long ticksPerSecond = Stopwatch.Frequency;
                    long framesPerSecond = refreshRate; /* Always greater than zero */
                    long ticksPerFrame = ticksPerSecond / framesPerSecond;
                    if (ticks > ticksPerFrame)
                    {
                        pacing = screenRefreshRate > refreshRate ? GHPacingDecision.RenderedCatchUp : GHPacingDecision.Rendered;
                        curGamePage.RenderCanvasByCanvasType(canvasType);
                        return;
                    }
                }

                if (screenRefreshRate <= refreshRate)
                {
                    pacing = GHPacingDecision.Rendered;
                    curGamePage.RenderCanvasByCanvasType(canvasType);
                }
                else
                {
                    int divisor = screenRefreshRate / refreshRate;
                    if (divisor <= 0)
                        divisor = 1;
                    if (divisor == 1 || counter % divisor == 0)
                    {
                        int mod = screenRefreshRate % refreshRate;
                        if (mod > 0)
                        {
                            int num = screenRefreshRate / mod;
                            if ((counter / divisor) % num == 0)
                            {
                                pacing = GHPacingDecision.SkippedModulo;
#if GNH_AVALONIA
                                // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
                                if (curGamePage.PresentCanvasByCanvasType(canvasType) && canvasType == CanvasTypes.MainCanvas)
                                    GHFrameTimeline.StampRepresented();
#endif
                                return;
                            }
                        }
                        pacing = GHPacingDecision.Rendered;
                        curGamePage.RenderCanvasByCanvasType(canvasType);
                    }
                    else
                    {
                        pacing = GHPacingDecision.SkippedDivisor;
#if GNH_AVALONIA
                        // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
                        if (curGamePage.PresentCanvasByCanvasType(canvasType) && canvasType == CanvasTypes.MainCanvas)
                            GHFrameTimeline.StampRepresented();
#endif
                    }
                }
            }
            finally
            {
                FrameTimeProfiler.EndFrame();
                GHPacingDecision finalPacing = auxiliaryCanvas ? GHPacingDecision.AuxiliaryCanvas : pacing;
                GHFrameTimeline.EndTick(finalPacing);
                GHPresentFeedback.TickEnd(timelineFrameId, finalPacing);
            }
        }

        public static void StopRenderingStopwatch()
        {
            if (_renderingStopWatch.IsRunning)
                _renderingStopWatch.Stop();
        }

        public static void StopPlatformRenderLoop()
        {
#if WINDOWS
#if ENABLE_RAW_RENDERING
            if (_windowsRenderSubscription == 2)
                RenderingSubscriptionWindows.Unsubscribe();
#endif
            if (_windowsRenderSubscription == 1)
                Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= CompositionTarget_Rendering;
            _windowsRenderSubscription = 0;
#elif ANDROID
            //if (_platformAnimator != null)
            //{
            //    _platformAnimator.Pause();
            //    _platformAnimator.Update -= CompositionTarget_Rendering;
            //    _platformAnimator = null;
            //}
            if (_platformTicker != null)
            {
                _platformTicker.Stop();
                _platformTicker = null;
            }
#elif IOS
            if (_platformTicker != null)
            {
                _platformTicker.Stop();
                _platformTicker = null;
            }
#elif GNH_AVALONIA
            Interlocked.Exchange(ref _avaloniaLoopActive, 0);
            GnollHackM.GHAvaloniaFrameLoop.Stop();
#endif
        }

        public static void UnsubscribeFromEvents()
        {
            AddSentryBreadcrumb("UnsubscribeFromEvents", GHConstants.SentryGnollHackGeneralCategoryName);
            Connectivity.ConnectivityChanged -= Connectivity_ConnectivityChanged;
            Battery.BatteryInfoChanged -= Battery_BatteryInfoChanged;
            DeviceDisplay.MainDisplayInfoChanged -= DeviceDisplay_MainDisplayInfoChanged;
        }

        public static void BeforeExitApp()
        {
            AddSentryBreadcrumb("BeforeExitApp", GHConstants.SentryGnollHackGeneralCategoryName);
            RevertScreenResolution();
            UIUtils.CleanUp();
        }

        public static async Task FinishApp()
        {
            bool didAwait = false;
#if GNH_MAUI
            AddSentryBreadcrumb("FinishApp", GHConstants.SentryGnollHackGeneralCategoryName);
#if ANDROID
            var activity = Platform.CurrentActivity;
            if (activity != null)
            {
                activity.FinishAffinity();
                activity.Finish();
                await Task.Delay(250);
                didAwait = true;
            }
#endif
#endif
            if (!didAwait)
                await Task.Delay(40);
        }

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

        private static void DeviceDisplay_MainDisplayInfoChanged(object sender, DisplayInfoChangedEventArgs e)
        {
            if (e == null)
                return;
            DisplayDensity = (float)e.DisplayInfo.Density;
            float rate = e.DisplayInfo.RefreshRate;
            /* A platform reporting no rate falls back to 60 Hz */
            DisplayRefreshRate = rate > 0 ? rate : 60.0f;
#if IOS
            /* The display cadence may have changed (e.g., ProMotion switch);
             * re-sample from CADisplayLink on the next frame */
            Interlocked.Exchange(ref _refreshRateSampled, 0);
#elif ANDROID
            /* Re-query the actual display rate directly */
            PlatformRefreshRate = DisplayInfoAndroid.GetRefreshRateHz();
#elif GNH_AVALONIA
            /* GHAvaloniaDeviceDisplay and GHAvaloniaFrameLoop already push the measured values */
#endif
        }

        public static INavigation Navigation
        {
            get
            {
                return App.Current?.
#if GNH_MAUI
                    Windows[0]?.
#else
                    MainPage?.
#endif
                    Navigation;
            }
        }

        public static async Task PopModalPageAsync()
        {
            try
            {
                var page = await Navigation.PopModalAsync();
                DisconnectIViewHandlers(page);
                if (page is GamePage gp)
                {
                    await gp.CleanupAsync();
                }
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
        }

        public static async Task PushModalPageAsync(Page page)
        {
            try
            {
                PushingModalPage = true;
                await Task.Yield();
                await Navigation.PushModalAsync(page);
                _platformService?.EnsureWindowFocus();
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                PushingModalPage = false;
            }
        }

        /* False when the page could not be presented; the page is then off the modal stack and its handlers are disconnected */
        public static async Task<bool> TryPushModalPageAsync(Page page)
        {
            bool pushed = false;
            try
            {
                PushingModalPage = true;
                await Task.Yield();
                await Navigation.PushModalAsync(page);
                pushed = true;
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                PushingModalPage = false;
            }

            if (pushed)
            {
                try
                {
                    _platformService?.EnsureWindowFocus();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
                return true;
            }

            await RemoveFailedModalPageAsync(page);
            return false;
        }

        /* MAUI keeps a page whose presentation threw on its modal stack */
        private static async Task RemoveFailedModalPageAsync(Page page)
        {
            try
            {
                INavigation navigation = Navigation;
                IReadOnlyList<Page> modalStack = navigation?.ModalStack;
                if (modalStack != null && modalStack.Count > 0 && modalStack[modalStack.Count - 1] == page)
                    await navigation.PopModalAsync(false);
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            DisconnectIViewHandlers(page);
            if (page is GamePage gp)
                await gp.CleanupAsync();
        }

        public static async Task PushModalPageAsync(Page page, bool animated)
        {
            try
            {
                await Task.Yield();
                await Navigation.PushModalAsync(page, animated);
                _platformService?.EnsureWindowFocus();
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
        }

        public static bool IsKeyboardConnected
        {
            get
            {
                return PlatformService == null ? false : PlatformService.GetKeyboardConnected();
            }
        }

        public static bool PressOkOnEntryCompleted
        {
            get
            {
                return !IsKeyboardConnected; /* Keyboard handling does not fire */
            }
        }

        public static bool AutoFocusOnEntry
        {
            get
            {
                return IsKeyboardConnected; /* Does not bring up the soft keyboard, so can focus immediately */
            }
        }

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

        private static void ProcessCommandLineArguments()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args != null && args.Length > 0)
            {
                int cnt = args.Length;
                for (int i = 0; i < cnt; i++)
                {
                    if (args[i] != null && args[i].ToLower() == "-store")
                    {
                        if (i + 1 < cnt)
                        {
                            if (args[i + 1] != null && args[i + 1].ToLower() == "steam")
                            {
                                IsSteam = true;
                                i++;
                            }
                            else if (args[i + 1] != null && args[i + 1].ToLower() == "steam-playtest")
                            {
                                IsSteam = true;
                                IsPlaytest = true;
                                i++;
                            }
                        }
                    }
                }
            }
        }

        public static void InitializeGC()
        {
            try
            {
//#if WINDOWS
//                System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
//#endif
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("InitializeGC: " + ex.Message);
            }
#if GNH_MAUI
            /* GC.GetConfigurationVariables requires .NET 8 or newer, so this is MAUI only;
               the legacy Xamarin.Forms build targets netstandard2.0. */
            try
            {
                /* Log the effective (post-clamp) GC configuration, so that a mis-encoded
                   nursery setting is visible on device rather than merely intended.
                   DOTNET_* environment values are parsed as hexadecimal, the System.GC.*
                   runtimeconfig knobs as decimal. Configurations with a NULL public key,
                   gen0size among them, are not reported here; see gcconfig.h. */
                foreach (KeyValuePair<string, object> cfg in GC.GetConfigurationVariables())
                {
                    if (cfg.Key.StartsWith("GCGen0") || cfg.Key == "GCHeapHardLimit"
                        || cfg.Key == "GCSegmentSize")
                    {
                        MaybeWriteGHLog("GC config: " + cfg.Key + " = " + cfg.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("InitializeGC: " + ex.Message);
            }
#endif
        }

        public static void InitializeBattery()
        {
            try
            {
                Battery.BatteryInfoChanged += Battery_BatteryInfoChanged;
                lock (_batteryLock)
                {
                    _batteryChargeLevel = Battery.ChargeLevel;
                    _batteryChargeLevelTimeStamp = DateTime.Now;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static string GetPortVersionString()
        {
            string str;
#if GNH_MAUI
            Version ver = AppInfo.Current.Version;
            str = (ver?.Major.ToString() ?? "?") + "." + (ver?.Minor.ToString() ?? "?");
#else
            str = VersionTracking.CurrentVersion;
#endif
            return str != null ? str : "?";
        }

        public static string GetPortBuildString()
        {
            string str;
#if GNH_MAUI
#if WINDOWS
            str = AppInfo.Current.Version.Build.ToString();
#else
            str = AppInfo.Current.BuildString;
#endif
#else
            str = VersionTracking.CurrentBuild;
#endif
            return str != null ? str : "?";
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

        public static void SetMirroredOptionsToDefaults()
        {
            MirroredCharacterClickAction = Preferences.Get("CharacterClickAction", GHConstants.DefaultCharacterClickAction);
            MirroredMetricSystem = Preferences.Get("MetricSystem", GHConstants.DefaultMetricSystem);
            MirroredRightMouseCommand = Preferences.Get("RightMouseCommand", GHConstants.DefaultRightMouseCommand);
            MirroredMiddleMouseCommand = Preferences.Get("MiddleMouseCommand", GHConstants.DefaultMiddleMouseCommand);
            MirroredDiceAsRanges = Preferences.Get("DiceAsRanges", GHConstants.DefaultDiceAsRanges);
            MirroredDamageFormula = Preferences.Get("DamageFormula", GHConstants.DefaultDamageFormula);
            MirroredWornShowsEquipment = Preferences.Get("WornShowsEquipment", GHConstants.DefaultWornShowsEquipment);
            MirroredAutoDig = Preferences.Get("AutoDig", GHConstants.DefaultAutoDig);
            MirroredIgnoreStopping = Preferences.Get("IgnoreStopping", GHConstants.DefaultIgnoreStopping);
            MirroredPetsNotGifted = !Preferences.Get("AllowPet", true);

            MirroredEngraveQuickText = Preferences.Get("EngraveQuickText", "");
            MirroredEngraveQuickStyle = Preferences.Get("EngraveQuickStyle", 0);
        }

        public static void MaybeFixRects(ref SKRect source, ref SKRect dest, float targetscale, bool usingGL, bool fixRects, bool fixFiltering)
        {
            /* Requires only high quality filter to be on; can happen on GL and non-GL */
            if (fixFiltering && source.Height > 1.02f)
            {
                /* Note that many horizontal artifacts in menus may be caused by Improved Menu Images and its high quality filtering that expands beyond the source bitmap */
                source.Top += 0.51f;
                source.Bottom -= 0.51f;
                source.Left += 0.51f;
                source.Right -= 0.51f;
            }

            if ((usingGL || IsWindows) && fixRects)
            {
                //if (targetscale <= 0)
                //    targetscale = 1.0f;

                if (!fixFiltering && source.Width > 0.02f)
                {
                    source.Left += 0.01f;
                    source.Right -= 0.01f;
                }
                if (!fixFiltering && source.Height > 0.02f)
                {
                    source.Top += 0.01f;
                    source.Bottom -= 0.01f;
                }

                dest.Right += 1.0f;
                dest.Bottom += 1.0f;
            }
        }

        public static void LoadCustomCursor()
        {
#if WINDOWS
            try
            {
                string target_dir = Path.Combine(GHApp.GHPath, "windows_resources");
                CheckCreateDirectory(target_dir);

                bool useCursor64 = DisplayDensity >= 2.0f;
                string source_cursor_name = useCursor64 ? "custom-cursor-64.cur" : "custom-cursor-32.cur";
                string target_cursor_name = "used-cursor.cur";
                string target_cur_path = Path.Combine(target_dir, target_cursor_name);
                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    using (FileStream fileStream = File.OpenWrite(target_cur_path))
                    {
                        stream.CopyTo(fileStream);
                    }
                }

                var cursor = CursorUtilities.LoadCursor(target_cur_path);
                WindowsCursor = cursor;

                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                /* Info Cursor */
                source_cursor_name = useCursor64 ? "info-cursor-64.cur" : "info-cursor-32.cur";
                target_cursor_name = "used-info-cursor.cur";
                target_cur_path = Path.Combine(target_dir, target_cursor_name);
                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    using (FileStream fileStream = File.OpenWrite(target_cur_path))
                    {
                        stream.CopyTo(fileStream);
                    }
                }

                cursor = CursorUtilities.LoadCursor(target_cur_path);
                WindowsInfoCursor = cursor;

                if (File.Exists(target_cur_path))
                    File.Delete(target_cur_path);

                if (Directory.Exists(target_dir))
                    Directory.Delete(target_dir);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#elif GNH_AVALONIA
            try
            {
                bool useCursor64 = DisplayDensity >= 2.0f;
                string source_cursor_name = useCursor64 ? "custom-cursor-64.cur" : "custom-cursor-32.cur";
                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    AvaloniaCursor = GnollHackM.GHAvaloniaCursors.FromCurStream(stream);
                }

                /* Info Cursor */
                source_cursor_name = useCursor64 ? "info-cursor-64.cur" : "info-cursor-32.cur";
                using (Stream stream = _assembly.GetManifestResourceStream(GHApp.AppResourceName + ".Assets.Cursor." + source_cursor_name))
                {
                    AvaloniaInfoCursor = GnollHackM.GHAvaloniaCursors.FromCurStream(stream);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#endif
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

        public static bool ScreenResolutionChanged { get; set; }
        public static bool RecommendedSettingsChecked { get; set; }

        private static int _recordGame = 0;
        public static bool RecordGame { get { return Interlocked.CompareExchange(ref _recordGame, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _recordGame, value ? 1 : 0); } }
        private static int _autoUploadReplays = 0;
        public static bool AutoUploadReplays { get { return Interlocked.CompareExchange(ref _autoUploadReplays, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _autoUploadReplays, value ? 1 : 0); } }

        private static readonly object _networkAccessLock = new object();
#if GNH_MAUI
        private static Microsoft.Maui.Networking.NetworkAccess _networkAccessState = Microsoft.Maui.Networking.NetworkAccess.None;
        public static bool HasInternetAccess { get { lock (_networkAccessLock) { return _networkAccessState == Microsoft.Maui.Networking.NetworkAccess.Internet; } } }
#else
        private static NetworkAccess _networkAccessState = NetworkAccess.None;
        public static bool HasInternetAccess { get { lock (_networkAccessLock) { return _networkAccessState == NetworkAccess.Internet; } } }
#endif

        public static void InitializeConnectivity()
        {
            try
            {
                Connectivity.ConnectivityChanged += Connectivity_ConnectivityChanged;
                lock (_networkAccessLock)
                {
                    _networkAccessState = Connectivity.NetworkAccess;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        private static void Connectivity_ConnectivityChanged(object sender, ConnectivityChangedEventArgs e)
        {
            try
            {
                lock (_networkAccessLock)
                {
                    _networkAccessState = e.NetworkAccess;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static ulong TotalMemory { get; private set; }
        public static bool DefaultStreamingBankToMemory
        {
            get
            {
                return GHConstants.DefaultReadStreamingBankToMemory ||
                    IsDebug && IsAndroid && TotalMemory >= GHConstants.AndroidBanksToMemoryThreshold;
            }
        }

        public static readonly bool IsDebug =
#if DEBUG
            true;
#else
            false;
#endif

        public static readonly bool IsLLVM =
#if LLVM
            true;
#else
            false;
#endif

        public static readonly bool IsCoreCLR =
#if CORECLR
            true;
#else
            false;
#endif

        private static int _useMipMap = 0;
        private static int _useGPU = 0;
        private static int _useAuxGPU = 0;
        private static int _disableAuxGPU = 0;
        public static bool UseMipMap { get { return Interlocked.CompareExchange(ref _useMipMap, 0, 0) != 0; } set { Interlocked.Exchange(ref _useMipMap, value ? 1 : 0); } }
        public static bool UseGPU { get { return Interlocked.CompareExchange(ref _useGPU, 0, 0) != 0; } set { Interlocked.Exchange(ref _useGPU, value ? 1 : 0); } }
        public static bool UseAuxGPU { get { return Interlocked.CompareExchange(ref _useAuxGPU, 0, 0) != 0; } set { Interlocked.Exchange(ref _useAuxGPU, value ? 1 : 0); } }
        public static bool DisableAuxGPU { get { return Interlocked.CompareExchange(ref _disableAuxGPU, 0, 0) != 0; } set { Interlocked.Exchange(ref _disableAuxGPU, value ? 1 : 0); } }

        private static int _fixRects = 0;
        public static bool FixRects { get { return Interlocked.CompareExchange(ref _fixRects, 0, 0) != 0; } set { Interlocked.Exchange(ref _fixRects, value ? 1 : 0); } }

        private static int _fixFiltering = 0;
        public static bool FixFiltering { get { return Interlocked.CompareExchange(ref _fixFiltering, 0, 0) != 0; } set { Interlocked.Exchange(ref _fixFiltering, value ? 1 : 0); } }

        private static int _useTileBatching = GHConstants.DefaultTileBatching ? 1 : 0;
        /* DrawAtlas needs a whole 8192-wide tile sheet as one GPU texture, which iOS does
           not supply; the per-tile DrawImage path uploads only the subrect it needs */
        public static bool IsTileBatchingAvailable { get { return !IsiOS; } }
        /* Read once per frame by the map paint loop; see GamePage.PaintMapTile */
        public static bool UseTileBatching { get { return IsTileBatchingAvailable && Interlocked.CompareExchange(ref _useTileBatching, 0, 0) != 0; } set { Interlocked.Exchange(ref _useTileBatching, value ? 1 : 0); } }

        private static int _useSurfaceView = 0;
        /* MAUI Android only: the map's GL view is an SKGLSurfaceView instead of an SKGLTextureView */
        public static bool IsSurfaceViewAvailable
        {
            get
            {
#if GNH_MAUI
                return IsAndroid;
#else
                return false;
#endif
            }
        }
        /* Read when a GamePage is constructed; see SwitchableMapCanvasView.CreateGLView */
        public static bool UseSurfaceView { get { return IsSurfaceViewAvailable && Interlocked.CompareExchange(ref _useSurfaceView, 0, 0) != 0; } set { Interlocked.Exchange(ref _useSurfaceView, value ? 1 : 0); } }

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
        private static int _useMetal = 0;
        /* The GPU canvases draw with Metal instead of OpenGL ES. Read when a GamePage is constructed; see SwitchableCanvasView.CreateGLView */
        public static bool UseMetal { get { return IsMetalAvailable && (!IsOpenGLESAvailable || Interlocked.CompareExchange(ref _useMetal, 0, 0) != 0); } set { Interlocked.Exchange(ref _useMetal, value ? 1 : 0); } }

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

        private static int _useTextBlobCaching = 0;
        /* Read once per frame by each paint handler and applied via GHSkiaFontPaint.SyncBlobCache */
        public static bool UseTextBlobCaching { get { return Interlocked.CompareExchange(ref _useTextBlobCaching, 0, 0) != 0; } set { Interlocked.Exchange(ref _useTextBlobCaching, value ? 1 : 0); } }

        private static int _runtimeEffects = GHConstants.DefaultRuntimeEffects ? 1 : 0;
        public static bool RuntimeEffects { get { return GHConstants.EnableExperimentalFeatures && Interlocked.CompareExchange(ref _runtimeEffects, 0, 0) != 0; } set { Interlocked.Exchange(ref _runtimeEffects, value ? 1 : 0); } }

        private static int _drawWallEnds = GHConstants.DefaultDrawWallEnds ? 1 : 0;
        public static bool DrawWallEnds { get { return Interlocked.CompareExchange(ref _drawWallEnds, 0, 0) != 0; } set { Interlocked.Exchange(ref _drawWallEnds, value ? 1 : 0); } }

        public static bool BatterySavingMode { get; set; }

        private static string _gPUBackend = null;
        public static string GPUBackend { get { return Interlocked.CompareExchange(ref _gPUBackend, null, null); } set { Interlocked.Exchange(ref _gPUBackend, value); } }
        private static long _defaultGPUCacheSize = -1; /* Null */
        public static long DefaultGPUCacheSize { get { return Interlocked.CompareExchange(ref _defaultGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _defaultGPUCacheSize, value); } }
        private static long _primaryGPUCacheSize = -2; /* Recommended */
        public static long PrimaryGPUCacheLimit { get { return Interlocked.CompareExchange(ref _primaryGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _primaryGPUCacheSize, value); } }
        private static long _secondaryGPUCacheSize = -2; /* Recommended */
        public static long SecondaryGPUCacheLimit { get { return Interlocked.CompareExchange(ref _secondaryGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _secondaryGPUCacheSize, value); } }
        private static long _currentGPUCacheSize = -1; /* Null */
        public static long CurrentGPUCacheSize { get { return Interlocked.CompareExchange(ref _currentGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _currentGPUCacheSize, value); } }

        private static readonly object _gPUBackendLock = new object();
        private static CacheUsageInfo _currentGPUCacheUsage = new CacheUsageInfo(-1, -1); /* Null */
        public static CacheUsageInfo CurrentGPUCacheUsage { get { lock (_gPUBackendLock) { return _currentGPUCacheUsage; } } set { lock (_gPUBackendLock) { _currentGPUCacheUsage = value; _currentGPUCacheUsageUtcTicks = DateTime.UtcNow.Ticks; } } }
        /* UTC ticks when CurrentGPUCacheUsage was last set; 0 before that */
        private static long _currentGPUCacheUsageUtcTicks = 0L;
        public static long CurrentGPUCacheUsageUtcTicks { get { lock (_gPUBackendLock) { return _currentGPUCacheUsageUtcTicks; } } }

        private static double _batteryChargeLevel = -1;
        private static double _previousBatteryChargeLevel = -1;
        private static double _previousBatteryCheckPointChargeLevel = 2; /* Dummy initial value of 200% */
        private static DateTime _batteryChargeLevelTimeStamp;
        private static DateTime _previousBatteryChargeLevelTimeStamp;
        private static readonly object _batteryLock = new object();

        private static void Battery_BatteryInfoChanged(object sender, BatteryInfoChangedEventArgs e)
        {
            try
            {
                double chargediff;
                double prevcheckpointcharge;
                lock (_batteryLock)
                {
                    prevcheckpointcharge = _previousBatteryCheckPointChargeLevel;
                    _previousBatteryChargeLevel = _batteryChargeLevel;
                    _previousBatteryChargeLevelTimeStamp = _batteryChargeLevelTimeStamp;
                    _batteryChargeLevel = e.ChargeLevel;
                    _batteryChargeLevelTimeStamp = DateTime.Now;
                    chargediff = _batteryChargeLevel - _previousBatteryChargeLevel;
                }

                if (chargediff < 0 && CurrentGHGame != null && e.ChargeLevel >= 0.04 && e.ChargeLevel <= 0.06 && e.ChargeLevel - prevcheckpointcharge < -0.0075)
                {
                    lock (_batteryLock)
                    {
                        _previousBatteryCheckPointChargeLevel = e.ChargeLevel;
                    }
                    CurrentGHGame?.SaveCheckPoint();
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static double BatteryChargeLevel { get { lock (_batteryLock) { return _batteryChargeLevel * 100.0; } } }
        public static double BatteryConsumption
        {
            get
            {
                lock (_batteryLock)
                {
                    if (_batteryChargeLevel < 0 || _previousBatteryChargeLevel < 0)
                        return 0;
                    TimeSpan ts = _batteryChargeLevelTimeStamp - _previousBatteryChargeLevelTimeStamp;
                    double ms = ts.TotalMilliseconds;
                    if (ms > 0)
                    {
                        return (_previousBatteryChargeLevel - _batteryChargeLevel) * 100.0 * 1000.0 * 60.0 * 60.0 / ms;
                    }
                    else
                        return 0;
                }
            }
        }

#if GNH_MAUI
        public const string AppResourceName = "GnollHackM";
#else
        public const string AppResourceName = "GnollHackX";
#endif
        private static MainPage _currentMainPage = null;
        public static MainPage CurrentMainPage
        {
            get { return Interlocked.CompareExchange(ref _currentMainPage, null, null); }
            set { Interlocked.Exchange(ref _currentMainPage, value); }
        }

        private static GamePage _currentGamePage = null;
        public static GamePage CurrentGamePage
        {
            get { return Interlocked.CompareExchange(ref _currentGamePage, null, null); }
            set { Interlocked.Exchange(ref _currentGamePage, value); }
        }

        private static GHGame _currentGHGame = null;
        public static GHGame CurrentGHGame
        {
            get { return Interlocked.CompareExchange(ref _currentGHGame, null, null); }
            set { Interlocked.Exchange(ref _currentGHGame, value); }
        }
        private static Thread _gnhThread = null;
        public static Thread GnhThread
        {
            get { return Interlocked.CompareExchange(ref _gnhThread, null, null); }
            set { Interlocked.Exchange(ref _gnhThread, value); }
        }

        private static int _gamePageDestroyedWithGameOn = 0;
        /* Android destroyed the activity during a game: a parked game thread stays parked until the main page restarts it in a new game page */
        public static bool GamePageDestroyedWithGameOn
        {
            get { return Interlocked.CompareExchange(ref _gamePageDestroyedWithGameOn, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _gamePageDestroyedWithGameOn, value ? 1 : 0); }
        }

        private static int _gameEngineRestartPending = 0;
        /* A restart has dropped the previous game and not yet started the next engine thread */
        public static bool GameEngineRestartPending
        {
            get { return Interlocked.CompareExchange(ref _gameEngineRestartPending, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _gameEngineRestartPending, value ? 1 : 0); }
        }

        public static bool IsGameEngineThreadActive
        {
            get
            {
                Thread t = GnhThread;
                return GameEngineRestartPending || (t != null && t.IsAlive);
            }
        }

        public static int GameSaveStatus = 0;
        public static bool InformAboutGameTermination = false;
        /* Whether the previous process was in the background when it ended */
        public static bool PreviousSessionEndedSuspended { get; private set; }
        /* Whether the startup notice about the previous session's low-memory exit is shown */
        public static bool CrashInfoWarnings { get; set; }
        public static bool InformAboutCrashReport = false;
        public static bool InformAboutSaveFailedOnBackground = false;
        public static bool InformAboutIncompatibleSavedGames = false;
        public static bool InformAboutRecordingSetOff = false;
        public static bool InformAboutFreeDiskSpace = false;
        public static bool InformAboutSaveGameBreakingVersion = false;

        public static bool SavedLongerMessageHistory { get; set; }
        public static bool SavedHideMessageHistory { get; set; }
        public static ulong FoundManuals { get; set; }

        public static void PopulateManuals(Dictionary<int, StoredManual> manuals)
        {
            PopulateHints(manuals, GHConstants.ManualFilePrefix);
        }

        public static void PopulateHints(Dictionary<int, StoredManual> manuals, string hintPrefix)
        {
            if (manuals == null)
                return;
            manuals.Clear();
            if (string.IsNullOrEmpty(hintPrefix))
                return;

            string datadir = Path.Combine(GHApp.GHPath, GHConstants.UserDataDirectory);
            if (Directory.Exists(datadir))
            {
                string[] files = Directory.GetFiles(datadir);
                foreach (string file in files)
                {
                    bool fileexists = File.Exists(file);
                    FileInfo fileinfo = new FileInfo(file);
                    if (fileinfo.Name.Length > hintPrefix.Length &&
                        fileinfo.Name.Substring(0, hintPrefix.Length) == hintPrefix &&
                        fileexists)
                    {
                        StoredManual sm = null;
                        try
                        {
                            using (FileStream fs = File.OpenRead(file))
                            {
                                using (StreamReader sr = new StreamReader(fs))
                                {
                                    string json = sr.ReadToEnd();
                                    sm = JsonConvert.DeserializeObject<StoredManual>(json);
                                }
                            }
                        }
                        catch
                        {

                        }
                        if (sm != null)
                            manuals.Add(sm.Id, sm);
                    }
                }
            }
        }

        public static void CalculateFoundManuals()
        {
            Dictionary<int, StoredManual> manuals = new Dictionary<int, StoredManual>();
            PopulateManuals(manuals);
            ulong manualBits = 0UL;
            List<StoredManual> manuallist = manuals.Values.ToList();
            if (manuallist.Count > 0)
            {
                foreach (StoredManual sm in manuallist)
                {
                    ulong bit = 1UL << sm.Id;
                    manualBits |= bit;
                }
            }
            FoundManuals = manualBits;
        }

        public static bool InformAboutSlowSounds
        {
            get
            {
                return IsAndroid && IsDebug && LoadBanks && !ReadStreamingBankToMemory;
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

        public static bool IsGPUDefault
        {
            get
            {
#if GNH_MAUI
                return true; //IsPackaged;
#else
                return !HasUnstableGPU();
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

        public static bool IsFixRectsDefault
        {
            get
            {
#if GNH_MAUI
#if WINDOWS || GNH_AVALONIA
                return true; //Windows and Avalonia need this currently
#else
                return false;
#endif
#else
                return false;
#endif
            }
        }

        public static bool IsFixFilteringDefault
        {
            get
            {
#if GNH_MAUI
#if IOS || WINDOWS
                return true;
#else
                return false;
#endif
#else
                return false;
#endif
            }
        }

        public static bool IsShowKeyboardShortcutsDefault
        {
            get
            {
                return IsDesktop && !IsSteamDeck;
            }
        }

        public static bool IsUseMainMipMapDefault
        {
            get
            {
                return false;
                //return TotalMemory >= GHConstants.UseMipMapThresholdInBytes;
            }
        }

        public static bool IsDisableAuxGPUDefault
        {
            get
            {
                return IsWindows || (IsAndroid && TotalMemory < GHConstants.DisableAuxGPUbyDefaultThresholdInBytes);
            }
        }

        public static bool IsUseMainGPUDefault
        {
            get
            {
                return IsGPUDefault && IsGPUAvailable;
            }
        }

        public static bool IsUseSurfaceViewDefault
        {
            get
            {
#if GNH_MAUI
                return IsSurfaceViewAvailable && OperatingSystem.IsAndroidVersionAtLeast(GHConstants.MinSurfaceViewAndroidApiLevel);
#else
                return false;
#endif
            }
        }

        public static bool IsUseAuxGPUDefault
        {
            get
            {
                return IsGPUDefault && IsGPUAvailable && !IsDisableAuxGPUDefault;
            }
        }

        public static bool IsMenuHighFilterQualityDefault
        {
            get
            {
                return IsDesktop || IsUseAuxGPUDefault;
            }
        }

        public static bool IsMenuHighlightedKeysDefault
        {
            get
            {
                return IsDesktop;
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

        public static void InitFileDescriptors()
        {
#if DEBUG
            int limitbefore = GnollHackService.GetFileDescriptorLimit(false);
#endif
            if (!GnollHackService.IncreaseFileDescriptorLimitToAtLeast(GHConstants.MinimumFileDescriptorLimit))
                Debug.WriteLine("Failed to set file descriptor limits.");
            else
            {
#if DEBUG
                int limitafter = GnollHackService.GetFileDescriptorLimit(false);
                int hardlimit = GnollHackService.GetFileDescriptorLimit(true);
                Debug.WriteLine("File descriptor limit changed from " + limitbefore + " to " + limitafter + " (hard limit: " + hardlimit + ").");
#endif
            }
        }

        private static Secrets _currentSettings = null;
        public static Secrets CurrentSettings
        {
            get
            { return _currentSettings; }
            set
            { _currentSettings = value; }
        }
        public static void ReadSettings()
        {
            Assembly assembly = typeof(App).GetTypeInfo().Assembly;
            string json = "";
            using (Stream stream = assembly.GetManifestResourceStream(GHApp.AppResourceName + GHConstants.GHSettingsResourcePath))
            {
                if (stream != null)
                {
                    using (StreamReader sr = new StreamReader(stream))
                    {
                        json = sr.ReadToEnd();
                    }
                }
                else
                {
                    return;
                }
            }

            CurrentSettings = JsonConvert.DeserializeObject<Secrets>(json);
        }

        private static UserSecrets _currentUserSecrets = null;
        public static UserSecrets CurrentUserSecrets
        {
            get
            { return _currentUserSecrets; }
            set
            { _currentUserSecrets = value; }
        }
        public static void ReadUserSecrets()
        {
            Assembly assembly = typeof(App).GetTypeInfo().Assembly;
            string json = "";
            using (Stream stream = assembly.GetManifestResourceStream(AppResourceName + GHConstants.GHSecretsResourcePath))
            {
                if (stream != null)
                {
                    using (StreamReader sr = new StreamReader(stream))
                    {
                        json = sr.ReadToEnd();
                    }
                }
                else
                {
                    return;
                }
            }

            CurrentUserSecrets = JsonConvert.DeserializeObject<UserSecrets>(json);
        }

        public static void TryReadSecrets()
        {
            try
            {
                ReadUserSecrets();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GnollHack failed to read user secrets file: " + ex.Message); //MaybeWriteGHLog
            }
        }

        private static long _aggregateSessionPlayTime = 0L;
        public static long AggregateSessionPlayTime { get { return Interlocked.CompareExchange(ref _aggregateSessionPlayTime, 0, 0); } set { Interlocked.Exchange(ref _aggregateSessionPlayTime, value); } }
        public static void AddAggragateSessionPlayTime(long addition)
        {
            if (addition < 0) /* Something's wrong */
                return;

            if (Interlocked.Add(ref _aggregateSessionPlayTime, addition) < 0)
                Interlocked.Exchange(ref _aggregateSessionPlayTime, 0);
        }

        public static void SetBackgroundSaveFailed(bool failed)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    InformAboutSaveFailedOnBackground = failed;
                    try
                    {
                        Preferences.Set("SaveFailedOnBackground", failed);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private static int _cancelSaveGame = 0;
        private static int _savingGame = 0;
        private static int _backgroundSaveInProgress = 0;
        private static int _appSwitchSaveStyle = 0;
        private static int _gameSaved = 0;
        private static int _appActivationGeneration = 0;
        private static int _sleepFmodSuspendCount = 0;
        /* Deliberately starts as "not active": the park auto-resume safety net can consume
         * a save file, so it must not act before the platform state has actually been
         * observed. Set to active by OnFocus and, on iOS, by RefreshPlatformAppActive. */
        private static int _platformAppActive = 0;

        public static bool CancelSaveGame { get { return Interlocked.CompareExchange(ref _cancelSaveGame, 0, 0) != 0; } set { Interlocked.Exchange(ref _cancelSaveGame, value ? 1 : 0); } }
        public static bool SavingGame { get { return Interlocked.CompareExchange(ref _savingGame, 0, 0) != 0; } set { Interlocked.Exchange(ref _savingGame, value ? 1 : 0); } }
        /* True while an OnSleep-initiated save is outstanding; the GUI_CMD_WAIT_FOR_RESUME handler reports a failure to the player only then */
        public static bool BackgroundSaveInProgress { get { return Interlocked.CompareExchange(ref _backgroundSaveInProgress, 0, 0) != 0; } set { Interlocked.Exchange(ref _backgroundSaveInProgress, value ? 1 : 0); } }
        public static int AppSwitchSaveStyle { get { return TournamentMode ? 0 : Interlocked.CompareExchange(ref _appSwitchSaveStyle, 0, 0); } set { Interlocked.Exchange(ref _appSwitchSaveStyle, value); } }
        public static bool GameSaved { get { return Interlocked.CompareExchange(ref _gameSaved, 0, 0) != 0; } set { Interlocked.Exchange(ref _gameSaved, value ? 1 : 0); } }
        public static int AppActivationGeneration { get { return Interlocked.CompareExchange(ref _appActivationGeneration, 0, 0); } }
        /* Number of OnSleep calls whose FMOD suspend step has returned */
        public static int SleepFmodSuspendCount { get { return Interlocked.CompareExchange(ref _sleepFmodSuspendCount, 0, 0); } }
        public static bool PlatformAppActive { get { return Interlocked.CompareExchange(ref _platformAppActive, 0, 0) != 0; } set { Interlocked.Exchange(ref _platformAppActive, value ? 1 : 0); } }



        private static readonly object _gameSaveResultLock = new object();
        public static int GameSaveResult
        {
            get
            {
                lock (_gameSaveResultLock)
                {
                    try
                    {
                        return Preferences.Get("GameSaveResult", 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                        return 0;
                    }
                }
            }
            set
            {
                lock (_gameSaveResultLock)
                {
                    try
                    {
                        Preferences.Set("GameSaveResult", value);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void CollectGarbageAtStart()
        {
            AddSentryBreadcrumb("CollectGarbageAtStart", GHConstants.SentryGnollHackGeneralCategoryName);

            FrameTimeProfiler.MarkGcBefore();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
        }

        public static void CollectGarbage()
        {
            AddSentryBreadcrumb("CollectGarbage", GHConstants.SentryGnollHackGeneralCategoryName);

            FrameTimeProfiler.MarkGcBefore();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
        }

        public static void CollectNursery()
        {
            FrameTimeProfiler.MarkGcBefore();
            GC.Collect(0);
            FrameTimeProfiler.MarkGcAfter();
        }

        /* Which forced collections an Android replay runs, from GNOLLHACK_REPLAY_COLLECTIONS when the app starts */
        public static readonly GHReplayCollectionMode ReplayCollectionMode = GHReplayCollectionModes.Parse(
            System.Environment.GetEnvironmentVariable(GHReplayCollectionModes.EnvironmentVariable));

        /* True when an Android replay leaves out the collections the engine requests */
        public static bool SkipsEngineReplayCollections
        {
            get { return IsAndroid && ReplayCollectionMode == GHReplayCollectionMode.None; }
        }

        public static void CollectGarbagePlatformDependent()
        {
            /* During an Android replay the hide is automatic and the map keeps animating, and every
               collection also runs a Java collection through the GC bridge, so none is forced there
               unless ReplayCollectionMode is All */
            if (IsAndroid && ReplayCollectionMode != GHReplayCollectionMode.All
                && (CurrentGHGame?.PlayingReplay ?? false))
                return;

            /* Full collections seem to be necessary on Windows to reduce stuttering after closing grids; Android full collections are too long; and iOS really does not either, so just collecting the nursery is fine there */
            //if (IsWindows)
            //    CollectGarbage();
            //else
                CollectNursery();
        }
        public static void CollectGarbageNonBlocking()
        {
            FrameTimeProfiler.MarkGcBefore();
            GC.Collect();
            FrameTimeProfiler.MarkGcAfter();
        }

        private static int _memoryPressureCollectionRunning = 0;

        /* Runs a collection requested by a memory warning on the thread pool, so that the UI thread neither
           runs it nor waits for finalizers. While the app is suspended, a full request is reduced to one
           collection without the finalizer wait. One runs at a time; a request made while one runs, or found
           while a save is under way, is dropped. */
        public static void CollectGarbageForMemoryPressure(bool full)
        {
            if (Interlocked.Exchange(ref _memoryPressureCollectionRunning, 1) != 0)
            {
                MaybeWriteGHLog("Memory pressure collection skipped: another is running", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    if (SavingGame)
                    {
                        MaybeWriteGHLog("Memory pressure collection skipped: saving", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        return;
                    }
                    bool suspended = IsSuspended;
                    bool runFull = full && !suspended;
                    long start = Stopwatch.GetTimestamp();
                    if (runFull)
                        CollectGarbage();
                    else
                        CollectGarbageNonBlocking();
                    long elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000L / Stopwatch.Frequency;
                    MaybeWriteGHLog("Memory pressure collection (" + (runFull ? "full" : "single") + (suspended ? ", suspended" : "") + ") took " + elapsedMs + " ms", true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _memoryPressureCollectionRunning, 0);
                }
            });
        }

        public static bool IsAutoSaveUponSwitchingAppsOn
        {
            get { return true; }
        }

        public static bool OperatingSystemKillsAppsOnBackground
        {
            get { return !IsDesktop; }
        }

        public static void DoKeyboardFocus()
        {
            if (CurrentMainPage != null)
                CurrentMainPage.DoKeyboardFocus();
        }

        private static int _resourceWarningPending = 0;

        /* Any thread; the notice stays pending until a page can show it */
        public static void ShowResourceWarningNotice()
        {
            Interlocked.Exchange(ref _resourceWarningPending, 1);
            TryShowPendingResourceWarning();
        }

        /* Any thread. Shows a pending notice on the main page, or on the game page outside a game or at a heavy
           diagnostics spot, while that page is on top. */
        public static void TryShowPendingResourceWarning(bool atGoodSpot = false)
        {
            if (Interlocked.CompareExchange(ref _resourceWarningPending, 0, 0) == 0)
                return;
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        if (Interlocked.CompareExchange(ref _resourceWarningPending, 0, 0) == 0)
                            return;
                        Page topPage = PageFromTopOfModalNavigationStack();
                        GamePage gamePage = CurrentGamePage;
                        MainPage mainPage = CurrentMainPage;
                        bool shown = false;
                        if (gamePage != null)
                        {
                            if (ReferenceEquals(topPage, gamePage) && (atGoodSpot || !IsInGameForDiagnostics))
                                shown = gamePage.ShowResourceWarningPopup();
                        }
                        else if (topPage == null && mainPage != null)
                        {
                            shown = mainPage.ShowResourceWarningPopup();
                        }
                        if (shown)
                            Interlocked.Exchange(ref _resourceWarningPending, 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public static void OnFocus()
        {
            ChangeToCustomScreenResolution();
            Interlocked.Increment(ref _appActivationGeneration);
            PlatformAppActive = true;
            if (IsSuspended) /* Window.Resumed was not delivered */
            {
                MaybeWriteGHLog("OnFocus: Still suspended on activation; resuming now",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
                HandleResume(false);
            }
            EnsureGameThreadResumed();
        }

        public static void OnUnfocus()
        {
            RevertScreenResolution();
            PlatformAppActive = false;
            CurrentGamePage?.ClearCanvasTouchState();
        }

        public static void OnStart()
        {
            HandleResume(true);
        }

        public static void OnSleep()
        {
            MaybeWriteGHLog("GHApp.OnSleep: Start", true, GHConstants.SentryGnollHackGeneralCategoryName);
            SetSentryTag(GHConstants.SentryTagAppLifecycle, "sleeping");
            IsSuspended = true;
            try
            {
                Preferences.Set("AppSuspended", true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            GHFrameTimeline.NoteLifecycleBreak();
            if (!UsePlatformRenderLoop)
                PlatformService?.RevertAnimatorDuration(false);

            CurrentMainPage?.Suspend();
            CurrentGamePage?.Suspend();
            MaybeWriteGHLog("GHApp.OnSleep: Pages suspended", true, GHConstants.SentryGnollHackGeneralCategoryName);

            SleepMuteMode = true;
            MaybeWriteGHLog("GHApp.OnSleep: Sleep mute applied", true, GHConstants.SentryGnollHackGeneralCategoryName);

            FmodService?.Suspend();
            Interlocked.Increment(ref _sleepFmodSuspendCount);
            MaybeWriteGHLog("GHApp.OnSleep: FmodService.Suspend returned", true, GHConstants.SentryGnollHackGeneralCategoryName);

#if !GNH_MAUI || (!ANDROID && !IOS)
            SaveGameOnSleep();
#else
            /* Android and iOS are handled in MauiProgram */
            /* On MAUI on Android and iOS, moved saving game to SaveGameOnSleepAsync which is called in earlier events using a background task that should live long enough */
#endif
            //CollectGarbageNonBlocking();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.Background);
            MaybeWriteGHLog("GHApp.OnSleep: Finished", true, GHConstants.SentryGnollHackGeneralCategoryName);
        }

        public static void SaveGameOnSleep()
        {
            if (IsAutoSaveUponSwitchingAppsOn)
            {
                AddSentryBreadcrumb("SaveGameOnSleep: IsAutoSaveUponSwitchingAppsOn", GHConstants.SentryGnollHackGeneralCategoryName);
                
                CancelSaveGame = false;
                GHGame game = CurrentGHGame;
                /* GameStarted is cleared when the game returns to the main menu, while IsGameOn and the game stay set until the game page has been popped */
                if (game != null && !game.PlayingReplay && GameStarted && (game.ActiveGamePage?.IsGameOn ?? false))
                {
                    AddSentryBreadcrumb("SaveGameOnSleep: IsGameOn", GHConstants.SentryGnollHackGeneralCategoryName);
                    //Detect background app killing OS, mark that exit has been through going to sleep, and save the game
                    try
                    {
                        Preferences.Set("WentToSleepWithGameOn", true);
                        Preferences.Set("WentToSleepBeforeGameStart", !(game.ActiveGamePage?.GameEnteredMoveloop ?? false));
                        Preferences.Set("GameSaveResult", 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                    if (BatteryChargeLevel > 3) /* Save only if there is enough battery left to prevent save file corruption when the phone powers off */
                    {
                        GamePage gamePage = game.ActiveGamePage;
                        if (gamePage != null && gamePage.GameEnded && OperatingSystemKillsAppsOnBackground)
                            gamePage.FastForwardRequested = true;
                        MaybeWriteGHLog("SaveGameOnSleep: SaveGameAndWaitForResume", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        BackgroundSaveInProgress = true;
                        game.SaveGameAndWaitForResume();
                    }
                }
            }
        }

        /* Completes when an OnSleep after sleepBaseline has returned from FmodService.Suspend, when the app
           is active again, or when timeoutMs has passed; the result says which, for the log */
        public static async Task<string> WaitForSleepFmodSuspendAsync(int sleepBaseline, int resignGeneration, int timeoutMs)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (true)
            {
                if (SleepFmodSuspendCount != sleepBaseline)
                    return "FMOD suspend returned after " + stopwatch.ElapsedMilliseconds + " ms";
                if (AppActivationGeneration != resignGeneration || PlatformAppActive)
                    return "app active again after " + stopwatch.ElapsedMilliseconds + " ms";
                if (stopwatch.ElapsedMilliseconds >= timeoutMs)
                    return "FMOD suspend wait timed out after " + stopwatch.ElapsedMilliseconds + " ms, OnSleep started: " + IsSuspended;
                await Task.Delay(GHConstants.PollingInterval);
            }
        }

        public static async Task SaveGameOnSleepAsync(int resignGeneration)
        {
            if (IsAutoSaveUponSwitchingAppsOn)
            {
                /* CancelSaveGame = false is now set by the caller on the main thread,
                 * before Task.Run, so it cannot race with didBecomeActive. */
                if (AppActivationGeneration != resignGeneration)
                {
                    MaybeWriteGHLog("SaveGameOnSleepAsync: App reactivated before the save started; skipping save",
                                    true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }
                GHGame game = CurrentGHGame;
                /* GameStarted is cleared when the game returns to the main menu, while IsGameOn and the game stay set until the game page has been popped */
                if (game != null && !game.PlayingReplay && GameStarted && (game.ActiveGamePage?.IsGameOn ?? false))
                {
                    //Detect background app killing OS, mark that exit has been through going to sleep, and save the game
                    try
                    {
                        Preferences.Set("WentToSleepWithGameOn", true);
                        Preferences.Set("WentToSleepBeforeGameStart", !(game.ActiveGamePage?.GameEnteredMoveloop ?? false));
                        Preferences.Set("GameSaveResult", 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                    if (BatteryChargeLevel > 3) /* Save only if there is enough battery left to prevent save file corruption when the phone powers off */
                    {
                        GamePage gamePage = game.ActiveGamePage;
                        if (gamePage != null && gamePage.GameEnded && OperatingSystemKillsAppsOnBackground)
                            game.ActiveGamePage.FastForwardRequested = true;
                        BackgroundSaveInProgress = true;
                        await game.SaveGameAndWaitForFinishedConfirmation();
                    }
                }
            }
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


        /* --- Resume safety nets ------------------------------------------- */

        /// <summary>
        /// If the game thread is parked in GUI_CMD_WAIT_FOR_RESUME, unpark it.
        /// Safe to call repeatedly — a second request is consumed by the park
        /// loop's exit check. No-op when no game is running or the thread is
        /// not parked.
        /// </summary>
        public static void EnsureGameThreadResumed()
        {
            GHGame game = CurrentGHGame;
            if (game != null && game.TryRequestResumeFromPark())
            {
                MaybeWriteGHLog("EnsureGameThreadResumed: Game thread was parked; unparking now",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
        }

        public static void OnWindowDestroying()
        {
            if (!IsAndroid)
                return;
            GHGame game = CurrentGHGame;
            if (game != null && !game.PlayingReplay && GameStarted && (game.ActiveGamePage?.IsGameOn ?? false))
            {
                GamePageDestroyedWithGameOn = true;
                MaybeWriteGHLog("OnWindowDestroying: Game page destroyed during a game; a parked game stays parked for the main page",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
        }

        /* True when no engine thread is active, at once or within timeoutMs */
        public static async Task<bool> WaitForGameEngineThreadToEndAsync(int timeoutMs)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (IsGameEngineThreadActive)
            {
                if (stopwatch.ElapsedMilliseconds >= timeoutMs)
                    return false;
                await Task.Delay(GHConstants.PollingInterval);
            }
            if (stopwatch.ElapsedMilliseconds >= GHConstants.GameStartEngineWaitLogThresholdMs)
                MaybeWriteGHLog("WaitForGameEngineThreadToEndAsync: Previous engine thread ended after " + stopwatch.ElapsedMilliseconds + " ms",
                                true, GHConstants.SentryGnollHackGeneralCategoryName);
            return true;
        }

        public static void ReportRefusedGameStart(string source)
        {
            Thread t = GnhThread;
            MaybeWriteGHLog("Game start refused (" + source + "): restart pending " + GameEngineRestartPending
                            + ", thread alive " + (t != null && t.IsAlive)
                            + ", current game " + (CurrentGHGame != null)
                            + ", page destroyed with game on " + GamePageDestroyedWithGameOn,
                            true, GHConstants.SentryGnollHackGeneralCategoryName);
#if SENTRY
            SentrySdk.CaptureMessage("Game start refused: game engine thread still active", SentryLevel.Warning);
#endif
        }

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

        public static bool PopAllModalRequested = false; /* Always used from MainThread */
        public static async Task PopAllModalPagesAsync(bool animated)
        {
            try
            {
                bool popagain = false;
                do
                {
                    /* A page that closed itself while this loop awaited may have emptied the stack already */
                    if ((Navigation?.ModalStack?.Count ?? 0) == 0)
                        break;
                    var page = await Navigation.PopModalAsync(animated);
                    popagain = !(page is GamePage || page == null);
                    DisconnectIViewHandlers(page);
                    if (page is GamePage gp)
                    {
                        await gp.CleanupAsync();
                    }
                } while (popagain);
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                CurrentGamePage = null;
            }
        }

        public static async Task PopAllModalPagesAboveGamePageAsync()
        {
            try
            {
                Page topPage;
                while ((topPage = PageFromTopOfModalNavigationStack()) != null && !(topPage is GamePage))
                {
                    if (topPage is ICloseablePage)
                    {
                        (topPage as ICloseablePage)?.ClosePage();
                    }
                    else
                    {
                        await PopModalPageAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static void OnResume()
        {
            HandleResume(false);
        }

        private static void HandleResume(bool isRestart)
        {
            MaybeWriteGHLog("GHApp.HandleResume: Start (isRestart=" + isRestart + ")" + ForegroundStateSuffix(), true, GHConstants.SentryGnollHackGeneralCategoryName);
            SetSentryTag(GHConstants.SentryTagAppLifecycle, "active");
            IsSuspended = false;
            try
            {
                Preferences.Set("AppSuspended", false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            GHFrameTimeline.NoteLifecycleBreak();
            /* Save style 2 produces no GUI_CMD_WAIT_FOR_RESUME callback, so the flag would otherwise stay raised into the next save */
            BackgroundSaveInProgress = false;
            FmodService?.Resume();
            MaybeWriteGHLog("GHApp.HandleResume: FmodService.Resume returned", true, GHConstants.SentryGnollHackGeneralCategoryName);
            if (!UsePlatformRenderLoop)
                PlatformService?.OverrideAnimatorDuration();

            IsCriticalClearCachesAndMemoryOk = true;
            IsCompleteClearCachesAndMemoryOk = true;

            CtrlDown = false;
            AltDown = false;
            ShiftDown = false;

            if (PopAllModalRequested)
            {
                PopAllModalRequested = false;
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(0.25);
                timer.IsRepeating = false;
                timer.Tick += async (s, e) =>
                {
                    try
                    {
                        await PopAllModalPagesAsync(true); /* It is now ok to animate */
                    }
                    catch (Exception ex)
                    {
                        ReportCaughtException(ex);
                    }
                };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(0.25), () =>
                {
                    try
                    {
                        MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            try
                            {
                                await PopAllModalPagesAsync(false);
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex);
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                    return false;
                });
#endif

            }

#if WINDOWS
            if (WindowsXamlWindow?.DispatcherQueue?.TryEnqueue(CompleteWindowsResume) != true)
                CompleteWindowsResume();
#else
            RefreshBatteryConnectivityAndXlog();
#endif

            CurrentMainPage?.Resume();
            CurrentGamePage?.Resume();

            SleepMuteMode = false;

#if !GNH_MAUI || !IOS
            if (!isRestart)
                CheckResumeSavedGame();
#else
            /* iOS is handled in MauiProgram */
#endif
            MaybeWriteGHLog("GHApp.HandleResume: Finished" + ForegroundStateSuffix(), true, GHConstants.SentryGnollHackGeneralCategoryName);
        }

        private static void RefreshBatteryConnectivityAndXlog()
        {
            /* Check current battery level, internet connection, and xlog user name when returning to app */
            try
            {
                Battery_BatteryInfoChanged(null, new BatteryInfoChangedEventArgs(Battery.ChargeLevel, Battery.State, Battery.PowerSource));
                Connectivity_ConnectivityChanged(null, new ConnectivityChangedEventArgs(Connectivity.NetworkAccess, Connectivity.ConnectionProfiles));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            TryVerifyXlogUserName();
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

        public static void CheckResumeSavedGame()
        {
            if (IsAutoSaveUponSwitchingAppsOn)
            {
                CancelSaveGame = true;
                if (GamePageDestroyedWithGameOn)
                    return;
                GHGame game = CurrentGHGame;
                /* GameStarted is cleared when the game returns to the main menu, while IsGameOn and the game stay set until the game page has been popped */
                if (game != null && !game.PlayingReplay && GameStarted && (game.ActiveGamePage?.IsGameOn ?? false))
                {
                    /* Unconditional bypass: if the game thread is already parked, unpark it
                     * regardless of the WentToSleepWithGameOn preference state. This closes
                     * the resign/activate ordering race where the save task starts after
                     * didBecomeActive has already returned. */
                    if (game.IsWaitingForResume)
                    {
                        if (game.TryRequestResumeFromPark())
                        {
                            MaybeWriteGHLog("CheckResumeSavedGame: Game thread is parked; unparking unconditionally",
                                            true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }

                        try
                        {
                            Preferences.Set("WentToSleepWithGameOn", false);
                            Preferences.Set("GameSaveResult", 0);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                        return;
                    }

                    //Detect background app killing OS, check if last exit is through going to sleep & game has been saved, and load previously saved game
                    bool wenttosleep = false;
                    try
                    {
                        wenttosleep = Preferences.Get("WentToSleepWithGameOn", false);
                        Preferences.Set("WentToSleepWithGameOn", false);
                        Preferences.Set("GameSaveResult", 0);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                    if (wenttosleep && (GameSaved || SavingGame))
                    {
                        MaybeWriteGHLog("HandleResume: StopWaitAndResumeSavedGame", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        game.StopWaitAndResumeSavedGame();
                    }
                }
            }
        }

        public static bool WasGameSaved
        {
            get
            {
                GHGame curGame = GHApp.CurrentGHGame;
                bool wenttosleep = false;
                try
                {
                    wenttosleep = Preferences.Get("WentToSleepWithGameOn", false);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
                bool wasSaved = IsAutoSaveUponSwitchingAppsOn
                    && curGame != null && !curGame.PlayingReplay
                    && wenttosleep && (GameSaved || SavingGame);
                return wasSaved;
            }
        }

        public static void CheckCloseGnhThread()
        {
            try
            {
                GHGame game = CurrentGHGame;
                Thread t = GnhThread;
                if (game != null && t != null && t.IsAlive)
                {
                    game.RequestForceExitThread();
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static void AddSentryBreadcrumb(string message, string category)
        {
#if SENTRY
            if (!string.IsNullOrWhiteSpace(message))
            {
                try
                {
                    SentrySdk.AddBreadcrumb(message, category);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
#endif
        }

#if SENTRY
        private const int SentrySessionFlushTimeoutMilliseconds = 1000;
#endif

        /* Ends the release-health session as exited; for an exit that runs AppDomain.ProcessExit, whose Sentry
           handler then sends it */
        public static void EndSentrySession()
        {
#if SENTRY
            try
            {
                SentrySdk.EndSession();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* Ends the session and waits for it to be sent, for an exit that kills the process at once */
        public static Task EndSentrySessionAndFlushAsync()
        {
#if SENTRY
            try
            {
                SentrySdk.EndSession();
                return SentrySdk.FlushAsync(TimeSpan.FromMilliseconds(SentrySessionFlushTimeoutMilliseconds));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
            return Task.CompletedTask;
        }

        public static void SetSentryTag(string key, string value)
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope => scope.SetTag(key, value));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        private static readonly GHCaughtExceptionPolicy _caughtExceptionPolicy = new GHCaughtExceptionPolicy();

        /* For the top-level catch of an async void method or lambda. Logs and leaves a breadcrumb; sends the
           first exception of each type from each source to Sentry as a handled warning, except cancellations.
           Never throws. */
        public static void ReportCaughtException(Exception ex, [CallerMemberName] string memberName = "", [CallerFilePath] string callerFilePath = "")
        {
            if (ex == null)
                return;
            try
            {
                string source = GHCaughtExceptionPolicy.FormatSource(callerFilePath, memberName);
                MaybeWriteGHLog(source + ": " + ex.GetType().Name + ": " + ex.Message, true, GHConstants.SentryGnollHackCaughtExceptionCategoryName);
                if (GHCaughtExceptionPolicy.IsCancellation(ex))
                    return;
                if (!_caughtExceptionPolicy.TryClaimReport(source, ex))
                    return;
#if SENTRY
                SentrySdk.CaptureException(ex, scope =>
                {
                    scope.Level = SentryLevel.Warning;
                    scope.SetTag(GHConstants.SentryTagCaughtIn, source);
                });
#endif
            }
            catch (Exception reportEx)
            {
                Debug.WriteLine(reportEx.Message);
            }
        }

#if SENTRY
        private static long _sentryCrashContextSequence = 0;

        private static string TruncateForSentryScope(string text)
        {
            if (text == null || text.Length <= GHConstants.MaxSentryScopeExtraLength)
                return text;
            /* Keep the leading characters: allocate_buffer_with_debug_buffers emits
               entry 1 (the newest) first, so truncating the tail drops the oldest. */
            return text.Substring(0, GHConstants.MaxSentryScopeExtraLength) + " [truncated]";
        }
#endif

        /* Called on the game thread from GUI_CMD_DEBUGLOG / DEBUGLOG_CRASH_CONTEXT.
           Writes the snapshot to the Sentry scope, which the SDK mirrors into the
           native crash reporter, so that a hard native crash carries it. Event-level
           extras set by impossible() and panic() take precedence over these, so those
           events keep their fresher values. */
        public static void UpdateSentryCrashContextScope(string crashContextString)
        {
#if SENTRY
            if (string.IsNullOrEmpty(crashContextString))
                return;

            try
            {
                string[] strs = crashContextString.Split('|');
                string debugBuffers = strs.Length > 1 ? TruncateForSentryScope(strs[1]) : null;
                string gameState = strs.Length > 2 ? TruncateForSentryScope(strs[2]) : null;
                long seq = Interlocked.Increment(ref _sentryCrashContextSequence);
                string stamp = "#" + seq + " at " + DateTime.UtcNow.ToString("o");

                SentrySdk.ConfigureScope(scope =>
                {
                    if (debugBuffers != null)
                        scope.SetExtra(GHConstants.SentryExtraDebugBuffers, debugBuffers);
                    if (gameState != null)
                        scope.SetExtra(GHConstants.SentryExtraGameState, gameState);
                    scope.SetExtra(GHConstants.SentryExtraCrashContextStamp, stamp);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        // WORKAROUND(WA-SENTRY-0008): The Android and iOS scope observers ignore a null extra
        /* Replaces, never removes: the SDK's native scope observer logs and returns
           early on a null value, so setting null would leave the previous, now stale,
           snapshot in the native scope. Always write a sentinel string instead. */
        public static void ClearSentryCrashContextScope()
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope =>
                {
                    scope.SetExtra(GHConstants.SentryExtraDebugBuffers, GHConstants.SentryNoGameRunningText);
                    scope.SetExtra(GHConstants.SentryExtraGameState, GHConstants.SentryNoGameRunningText);
                    scope.SetExtra(GHConstants.SentryExtraCrashContextStamp, GHConstants.SentryNoGameRunningText);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* Marks the scope at startup so that a later native crash report tells us
           whether scope sync reached the native layer at all. If this is present but
           the crash context snapshot is not, sync works and no snapshot was taken; if
           neither is present, sync itself is broken on this build. */
        public static void InitializeSentryScopeDiagnostics()
        {
#if SENTRY
            try
            {
                SentrySdk.ConfigureScope(scope =>
                {
                    scope.SetExtra(GHConstants.SentryExtraScopeSyncCheck,
                                   "set at " + DateTime.UtcNow.ToString("o"));
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        /* The milestones every platform passes through after this handler is subscribed, latest first.
           AppCreate, Runtime, NativeLoaded, Activity, FirstDraw and Focused are Android-only, MauiAppBuilt
           comes before the subscription, and MainActivity marks Activity after MainPage, so they do not
           set the phase. */
        private static readonly GHStartupMilestone[] _startupPhaseOrder =
        {
            GHStartupMilestone.MainMenu, GHStartupMilestone.StartUpTasks, GHStartupMilestone.MainPage,
            GHStartupMilestone.AppReady, GHStartupMilestone.CredentialsDone, GHStartupMilestone.Credentials,
            GHStartupMilestone.BaseAssets, GHStartupMilestone.AppInit
        };

        /* The scope is persisted, so an ANR or crash during startup names the furthest phase it reached */
        private static void OnStartupMilestoneReached(GHStartupMilestone milestone)
        {
#if SENTRY
            try
            {
                GHStartupTimeline timeline = GHStartupTimeline.Current;
                string phase = null;
                foreach (GHStartupMilestone candidate in _startupPhaseOrder)
                {
                    if (timeline.HasReached(candidate))
                    {
                        phase = candidate == GHStartupMilestone.MainMenu ? "done" : GHStartupTimeline.Name(candidate);
                        break;
                    }
                }
                string timings = timeline.FormatTimings();
                SentrySdk.ConfigureScope(scope =>
                {
                    if (phase != null)
                        scope.SetTag(GHConstants.SentryTagAppStartup, phase);
                    scope.SetExtra(GHConstants.SentryExtraStartupTiming, timings);
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

#if GNH_MAUI && ANDROID
        /* An x86 device running the arm64 build through binary translation, as automated test farms do */
        private static void TagTranslatedProcess()
        {
            try
            {
                IList<string> abis = Android.OS.Build.SupportedAbis;
                string primaryAbi = abis != null && abis.Count > 0 ? abis[0] : null;
                System.Runtime.InteropServices.Architecture processArchitecture = RuntimeInformation.ProcessArchitecture;
                bool translated = primaryAbi != null && primaryAbi.StartsWith("x86", StringComparison.Ordinal)
                    && (processArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                        || processArchitecture == System.Runtime.InteropServices.Architecture.Arm);
                SetSentryTag(GHConstants.SentryTagDeviceTranslated, translated ? "yes" : "no");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }
#endif


        public static void ReadCommands(int customKeyBindingsRead)
        {
            IGnollHackService gnollHackService = GnollHackService;
            if (gnollHackService != null)
            {
                if (customKeyBindingsRead == 0)
                {
                    /* Set function pointers, initialize mapped command */
                    for (int i = 1; i < 256; i++)
                    {
                        IntPtr ptr = gnollHackService.GetCommandFunctionPointer(i);
                        _tempKeyMapArray[i].FunctionPointer = ptr;
                        _tempKeyMapArray[i].MappedCommand = 0;
                    }
                }
                else
                {
                    for (int i = 1; i < 256; i++)
                    {
                        bool wasFound = false;
                        IntPtr origPtr = _tempKeyMapArray[i].FunctionPointer; /* We need to look for this original one */
                        if (origPtr != IntPtr.Zero)
                        {
                            /* Find the corresponding function pointer, and set mapped command to i */
                            for (int j = 1; j < 256; j++)
                            {
                                IntPtr curPtr = gnollHackService.GetCommandFunctionPointer(j);
                                if (curPtr != IntPtr.Zero && curPtr == origPtr
                                    && (_tempKeyMapArray[i].MappedCommand == 0
                                        || i == j
                                        || ((j >= 32 && j < 128) && !(_tempKeyMapArray[i].MappedCommand >= 32 && _tempKeyMapArray[i].MappedCommand < 128))
                                        ))
                                {
                                    _tempKeyMapArray[i].MappedCommand = j;
                                    wasFound = true;
                                    //break;
                                }
                            }
                        }
                        /* This is a new command not present earlier, so we map it to where it is, if that key is free */
                        /* Since these are not used by the GUI in buttons (GUI uses only the ones present in the original bindings so that the commands in fact work), this does not do much anything */
                        if (!wasFound && origPtr == IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    /* These are old commands that are not found in new bindings; we map them where they are if there is no other mapped command overriding them */
                    /* This obviously does not cause the old command to executed but at least does something when the key is pressed */
                    for (int i = 1; i < 256; i++)
                    {
                        if (_tempKeyMapArray[i].MappedCommand == 0 && _tempKeyMapArray[i].FunctionPointer != IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    _tempKeyMapArray = Interlocked.Exchange(ref _keyMapArray, _tempKeyMapArray);
                }
            }
        }

        private static int _ctrlDown = 0;
        private static int _altDown = 0;
        private static int _shiftDown = 0;
        private static int _windowsKeyDown = 0;
        private static int _disableWindowsKey = 0;
        private static int _allowOptionKeys = 0;
        private static int _defaultVIKeys = 0;
        private static int _showKeyboardShortcuts = 0;
        private static int _gamepadEnabled = 1;
        private static int _gamepadHideCommandBar = 1;
        private static int _gamepadAimAndConfirm = 0;
        private static int _spellFavoritesAutoAdd = 1;
        private static int _spellFavoritesInitialAdd = 1;
        private static int _gamepadGripL4Command = 0;
        private static int _gamepadGripL5Command = 0;
        private static int _gamepadGripR4Command = 0;
        private static int _gamepadGripR5Command = 0;
        private static int _useSingleMoreCommandsPage = 0;
        private static int _showSkillContextButton = 0;
        private static int _showPolearmContextButton = 0;
        private static int _equipmentFlipAnimation = 0;
        private static int _showEquipmentIcons = 0;
        private static int _isSuspended = 0;

        public static bool CtrlDown { get { return Interlocked.CompareExchange(ref _ctrlDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _ctrlDown, value ? 1 : 0); } }
        public static bool AltDown { get { return Interlocked.CompareExchange(ref _altDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _altDown, value ? 1 : 0); } }
        public static bool ShiftDown { get { return Interlocked.CompareExchange(ref _shiftDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _shiftDown, value ? 1 : 0); } }
        public static bool WindowsKeyDown { get { return Interlocked.CompareExchange(ref _windowsKeyDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _windowsKeyDown, value ? 1 : 0); } }
        public static bool DisableWindowsKey { get { return Interlocked.CompareExchange(ref _disableWindowsKey, 0, 0) != 0; } set { Interlocked.Exchange(ref _disableWindowsKey, value ? 1 : 0); } }
        /* macOS: Option types the characters the keyboard layout puts on it, instead of being the Alt modifier */
        public static bool AllowOptionKeys { get { return Interlocked.CompareExchange(ref _allowOptionKeys, 0, 0) != 0; } set { Interlocked.Exchange(ref _allowOptionKeys, value ? 1 : 0); } }
        public static bool DefaultVIKeys { get { return Interlocked.CompareExchange(ref _defaultVIKeys, 0, 0) != 0; } set { Interlocked.Exchange(ref _defaultVIKeys, value ? 1 : 0); } }
        public static bool ShowKeyboardShortcuts { get { return Interlocked.CompareExchange(ref _showKeyboardShortcuts, 0, 0) != 0; } set { Interlocked.Exchange(ref _showKeyboardShortcuts, value ? 1 : 0); } }
        /* The Use Controller setting; also applied to GHGamepadService */
        public static bool GamepadEnabled { get { return Interlocked.CompareExchange(ref _gamepadEnabled, 0, 0) != 0; } set { Interlocked.Exchange(ref _gamepadEnabled, value ? 1 : 0); GHGamepadService.SetEnabled(value); } }
        /* The Hide Command Bar setting */
        public static bool GamepadHideCommandBar { get { return Interlocked.CompareExchange(ref _gamepadHideCommandBar, 0, 0) != 0; } set { Interlocked.Exchange(ref _gamepadHideCommandBar, value ? 1 : 0); } }
        private static float _gamepadHintScale = 1.0f;
        /* The Hint Size setting: 1 to 2, applied to the controller hints */
        public static float GamepadHintScale
        {
            get { return Interlocked.CompareExchange(ref _gamepadHintScale, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _gamepadHintScale, value >= 1.0f && value <= 2.0f ? value : 1.0f); }
        }
        /* The Aim and Confirm setting: the left stick aims and A moves */
        public static bool GamepadAimAndConfirm { get { return Interlocked.CompareExchange(ref _gamepadAimAndConfirm, 0, 0) != 0; } set { Interlocked.Exchange(ref _gamepadAimAndConfirm, value ? 1 : 0); } }
        /* The New Spells to Favorites setting: a spell learned during play goes to the first empty Hotbar slot */
        public static bool SpellFavoritesAutoAdd { get { return Interlocked.CompareExchange(ref _spellFavoritesAutoAdd, 0, 0) != 0; } set { Interlocked.Exchange(ref _spellFavoritesAutoAdd, value ? 1 : 0); } }
        /* The Initial Spells to Favorites setting: a new character's starting spells go to the first empty Hotbar slots */
        public static bool SpellFavoritesInitialAdd { get { return Interlocked.CompareExchange(ref _spellFavoritesInitialAdd, 0, 0) != 0; } set { Interlocked.Exchange(ref _spellFavoritesInitialAdd, value ? 1 : 0); } }
        /* A controller can be used: see GHGamepadService.IsAvailable; independent of the setting */
        public static bool IsGamepadAvailable { get { return GHGamepadService.IsAvailable; } }

        public static readonly GHGamepadButton[] GamepadGrips = { GHGamepadButton.L4, GHGamepadButton.L5, GHGamepadButton.R4, GHGamepadButton.R5 };

        /* Use Controller, Hide Command Bar, Hint Size, Aim and Confirm, Initial Spells to Favorites, New Spells to Favorites,
           the grips, the trigger commands and the Quick radial slots from the preferences, each missing one at its
           default */
        public static void LoadGamepadSettings()
        {
            GamepadEnabled = Preferences.Get("GamepadEnabled", true);
            GamepadHideCommandBar = Preferences.Get("GamepadHideCommandBar", true);
            GamepadHintScale = Preferences.Get("GamepadHintScale", 1.0f);
            GamepadAimAndConfirm = Preferences.Get("GamepadAimAndConfirm", false);
            SpellFavoritesAutoAdd = Preferences.Get("GamepadSpellHotbarAutoAdd", true);
            SpellFavoritesInitialAdd = Preferences.Get("SpellFavoritesInitialAdd", true);
            MigrateGamepadDefaultCommands();
            foreach (GHGamepadButton grip in GamepadGrips)
                SetGamepadGripCommand(grip, Preferences.Get(GamepadGripPreferenceKey(grip), DefaultGamepadGripCommand(grip)));
            foreach (GHGamepadButton trigger in GamepadTriggers)
            {
                int slot;
                for (slot = 0; slot < GamepadTriggerSlotCount; slot++)
                    SetGamepadTriggerSlotCommand(trigger, slot, Preferences.Get(GamepadTriggerSlotPreferenceKey(trigger, slot), DefaultGamepadTriggerSlotCommand(trigger, slot)));
                MigrateGamepadTriggerPreference(trigger);
                if (trigger == GHGamepadButton.RT)
                    MigrateGamepadRightTriggerByRole();
                SetGamepadTriggerCommand(trigger, Preferences.Get(GamepadTriggerPreferenceKey(trigger), DefaultGamepadTriggerCommand(trigger)));
                SetGamepadTriggerSecondaryCommand(trigger, Preferences.Get(GamepadTriggerSecondaryPreferenceKey(trigger), DefaultGamepadTriggerSecondaryCommand(trigger)));
            }
        }

        /* Once: a grip or Quick radial slot still saved at its old default takes the current one; other choices stay */
        private static void MigrateGamepadDefaultCommands()
        {
            const string migratedKey = "GamepadDefaultCommandsMigrated";
            if (Preferences.ContainsKey(migratedKey))
                return;
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L4), 'a');
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L5), 'Z');
            foreach (GHGamepadButton trigger in GamepadTriggers)
            {
                int slot;
                for (slot = 0; slot < GamepadTriggerSlotCount; slot++)
                    RemoveGamepadPreferenceIfEqual(GamepadTriggerSlotPreferenceKey(trigger, slot), OldDefaultGamepadTriggerSlotCommand(trigger, slot));
            }
            Preferences.Set(migratedKey, true);
        }

        private static void RemoveGamepadPreferenceIfEqual(string key, int value)
        {
            if (Preferences.ContainsKey(key) && Preferences.Get(key, 0) == value)
                Preferences.Remove(key);
        }

        /* Earlier builds stored the quick-action slot a trigger ran; that slot's command becomes the trigger's own */
        private static void MigrateGamepadTriggerPreference(GHGamepadButton trigger)
        {
            string oldKey = "GamepadTrigger" + trigger.ToString() + "Assigned";
            if (!Preferences.ContainsKey(oldKey))
                return;
            int slot = Preferences.Get(oldKey, -1);
            string key = GamepadTriggerPreferenceKey(trigger);
            if (IsGamepadTriggerSlot(trigger, slot) && !Preferences.ContainsKey(key))
            {
                Preferences.Set(key, Preferences.Get(GamepadTriggerSlotPreferenceKey(trigger, slot), OldDefaultGamepadTriggerSlotCommand(trigger, slot)));
            }
            Preferences.Remove(oldKey);
        }

        /* Once: R2 still saved as Fire, its earlier default, takes By Role */
        private static void MigrateGamepadRightTriggerByRole()
        {
            const string migratedKey = "GamepadTriggerRTByRoleMigrated";
            if (Preferences.ContainsKey(migratedKey))
                return;
            RemoveGamepadPreferenceIfEqual(GamepadTriggerPreferenceKey(GHGamepadButton.RT), 'f');
            Preferences.Set(migratedKey, true);
        }

        /* The slot's default in those builds; R2 differed only in slot 1, which was Fire */
        private static int OldDefaultGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (trigger == GHGamepadButton.LT)
                return _oldDefaultGamepadLTSlots[slot];
            return slot == 0 ? 'f' : DefaultGamepadTriggerSlotCommand(trigger, slot);
        }

        public static string GamepadGripPreferenceKey(GHGamepadButton grip)
        {
            return "GamepadGrip" + grip.ToString() + "Command";
        }

        /* L4 Pick-axe, L5 Polearm, R4 Quick Cast, R5 Quick Zap, as SelectableShortcutButton.GHCommand values */
        public static int DefaultGamepadGripCommand(GHGamepadButton grip)
        {
            switch (grip)
            {
                case GHGamepadButton.L4:
                    return GHUtils.Meta('X');
                case GHGamepadButton.L5:
                    return GHUtils.Meta('P');
                case GHGamepadButton.R4:
                    return GHUtils.Meta(26);
                case GHGamepadButton.R5:
                    return GHUtils.Meta(27);
                default:
                    return 0;
            }
        }

        /* The GHCommand bound to a grip; 0 is None */
        public static int GetGamepadGripCommand(GHGamepadButton grip)
        {
            switch (grip)
            {
                case GHGamepadButton.L4:
                    return Interlocked.CompareExchange(ref _gamepadGripL4Command, 0, 0);
                case GHGamepadButton.L5:
                    return Interlocked.CompareExchange(ref _gamepadGripL5Command, 0, 0);
                case GHGamepadButton.R4:
                    return Interlocked.CompareExchange(ref _gamepadGripR4Command, 0, 0);
                case GHGamepadButton.R5:
                    return Interlocked.CompareExchange(ref _gamepadGripR5Command, 0, 0);
                default:
                    return 0;
            }
        }

        /* A command not in GamepadGripCommandItems falls back to the grip's default */
        public static void SetGamepadGripCommand(GHGamepadButton grip, int command)
        {
            int index = GamepadGripCommandIndexInList(command, DefaultGamepadGripCommand(grip));
            int value = GamepadGripCommandItems[index].GHCommand;
            switch (grip)
            {
                case GHGamepadButton.L4:
                    Interlocked.Exchange(ref _gamepadGripL4Command, value);
                    break;
                case GHGamepadButton.L5:
                    Interlocked.Exchange(ref _gamepadGripL5Command, value);
                    break;
                case GHGamepadButton.R4:
                    Interlocked.Exchange(ref _gamepadGripR4Command, value);
                    break;
                case GHGamepadButton.R5:
                    Interlocked.Exchange(ref _gamepadGripR5Command, value);
                    break;
                default:
                    break;
            }
        }

        /* L2 and R2 each run a SelectableShortcutButton.GHCommand (0 is None, GamepadByRoleCommand is By Role) when
           pressed alone, and open a Quick radial of GamepadTriggerSlotCount slots of such commands */
        public const int GamepadTriggerSlotCount = 8;
        public static readonly GHGamepadButton[] GamepadTriggers = { GHGamepadButton.LT, GHGamepadButton.RT };

        /* L2's Quick radial: Apply, Drop Items, Drop Types, Pray, Yell, Engrave, Pick-axe, Polearm */
        private static readonly int[] _defaultGamepadLTSlots = { 'a', '%', 'D', GHUtils.Meta('p'), GHUtils.Meta('y'), 'E', GHUtils.Meta('X'), GHUtils.Meta('P') };
        /* L2's slots in the builds where a trigger ran one of them: Kick, Drop Items, Pray, Yell, Engrave, Two-Weapon, Pick-axe, Polearm */
        private static readonly int[] _oldDefaultGamepadLTSlots = { GHUtils.Ctrl('d'), '%', GHUtils.Meta('p'), GHUtils.Meta('y'), 'E', GHUtils.Ctrl('x'), GHUtils.Meta('X'), GHUtils.Meta('P') };
        /* R2's Quick radial: Two-Weapon, Swap, Chat, Throw, Cast, Quick Cast, Zap, Quick Zap */
        private static readonly int[] _defaultGamepadRTSlots = { GHUtils.Ctrl('x'), 'x', 'C', 't', 'Z', GHUtils.Meta(26), 'z', GHUtils.Meta(27) };
        private static readonly int[] _gamepadTriggerSlotCommands = new int[2 * GamepadTriggerSlotCount];
        private static readonly int[] _gamepadTriggerCommands = new int[2];
        /* The command a trigger runs with its own side's modifier held: L1 + R2, R1 + L2 */
        private static readonly int[] _gamepadTriggerSecondaryCommands = new int[2];

        /* 0 L2, 1 R2, -1 other buttons */
        private static int GamepadTriggerIndex(GHGamepadButton trigger)
        {
            return trigger == GHGamepadButton.LT ? 0 : trigger == GHGamepadButton.RT ? 1 : -1;
        }

        private static bool IsGamepadTriggerSlot(GHGamepadButton trigger, int slot)
        {
            return GamepadTriggerIndex(trigger) >= 0 && slot >= 0 && slot < GamepadTriggerSlotCount;
        }

        /* slot is 0-based; the key numbers slots from 1 */
        public static string GamepadTriggerSlotPreferenceKey(GHGamepadButton trigger, int slot)
        {
            return "GamepadTrigger" + trigger.ToString() + "Slot" + (slot + 1).ToString() + "Command";
        }

        public static string GamepadTriggerPreferenceKey(GHGamepadButton trigger)
        {
            return "GamepadTrigger" + trigger.ToString() + "Command";
        }

        public static string GamepadTriggerSecondaryPreferenceKey(GHGamepadButton trigger)
        {
            return "GamepadTrigger" + trigger.ToString() + "SecondaryCommand";
        }

        public static int DefaultGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return 0;
            return trigger == GHGamepadButton.LT ? _defaultGamepadLTSlots[slot] : _defaultGamepadRTSlots[slot];
        }

        /* R2 By Role, L2 Kick */
        public static int DefaultGamepadTriggerCommand(GHGamepadButton trigger)
        {
            switch (trigger)
            {
                case GHGamepadButton.LT:
                    return GHUtils.Ctrl('d');
                case GHGamepadButton.RT:
                    return GamepadByRoleCommand;
                default:
                    return 0;
            }
        }

        /* L1 + R2 Cast, R1 + L2 Throw */
        public static int DefaultGamepadTriggerSecondaryCommand(GHGamepadButton trigger)
        {
            switch (trigger)
            {
                case GHGamepadButton.LT:
                    return 't'; // GHUtils.Meta('X');
                case GHGamepadButton.RT:
                    return 'Z'; // GamepadByRoleCommand;
                default:
                    return 0;
            }
        }

        /* The GHCommand in a trigger slot; 0 is None */
        public static int GetGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return 0;
            return Interlocked.CompareExchange(ref _gamepadTriggerSlotCommands[GamepadTriggerIndex(trigger) * GamepadTriggerSlotCount + slot], 0, 0);
        }

        /* A command not in GamepadGripCommandItems falls back to the slot's default */
        public static void SetGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot, int command)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return;
            int index = GamepadGripCommandIndexInList(command, DefaultGamepadTriggerSlotCommand(trigger, slot));
            Interlocked.Exchange(ref _gamepadTriggerSlotCommands[GamepadTriggerIndex(trigger) * GamepadTriggerSlotCount + slot],
                GamepadGripCommandItems[index].GHCommand);
        }

        /* The command a trigger runs when pressed alone, as stored: 0 is None, GamepadByRoleCommand is By Role */
        public static int GetGamepadTriggerCommand(GHGamepadButton trigger)
        {
            int t = GamepadTriggerIndex(trigger);
            return t < 0 ? 0 : Interlocked.CompareExchange(ref _gamepadTriggerCommands[t], 0, 0);
        }

        /* A command not in GamepadTriggerCommandItems falls back to the trigger's default */
        public static void SetGamepadTriggerCommand(GHGamepadButton trigger, int command)
        {
            int t = GamepadTriggerIndex(trigger);
            if (t < 0)
                return;
            int index = GamepadTriggerCommandIndexInList(command, DefaultGamepadTriggerCommand(trigger));
            Interlocked.Exchange(ref _gamepadTriggerCommands[t], GamepadTriggerCommandItems[index].GHCommand);
        }

        /* The command a trigger runs with its own side's modifier held, as stored: 0 is None, GamepadByRoleCommand is
           By Role */
        public static int GetGamepadTriggerSecondaryCommand(GHGamepadButton trigger)
        {
            int t = GamepadTriggerIndex(trigger);
            return t < 0 ? 0 : Interlocked.CompareExchange(ref _gamepadTriggerSecondaryCommands[t], 0, 0);
        }

        /* A command not in GamepadTriggerCommandItems falls back to the trigger's secondary default */
        public static void SetGamepadTriggerSecondaryCommand(GHGamepadButton trigger, int command)
        {
            int t = GamepadTriggerIndex(trigger);
            if (t < 0)
                return;
            int index = GamepadTriggerCommandIndexInList(command, DefaultGamepadTriggerSecondaryCommand(trigger));
            Interlocked.Exchange(ref _gamepadTriggerSecondaryCommands[t], GamepadTriggerCommandItems[index].GHCommand);
        }

        /* A trigger's command with By Role replaced by the current game's: Cast Quick (Cast while no quick spell is set),
           Polearm, else Fire */
        public static int ResolveGamepadCommand(int command)
        {
            if (command != GamepadByRoleCommand)
                return command;
            GHGame game = CurrentGHGame;
            if (game == null)
                return 'f';
            switch (game.RoleRightClickCommand)
            {
                case (int)NhGetPosMods.ClickCast:
                    return game.HasQuickCastSpell ? GHUtils.Meta(26) : 'Z';
                case (int)NhGetPosMods.ClickPole:
                    return GHUtils.Meta('P');
                default:
                    return 'f';
            }
        }

        /* A secondary trigger command with By Role replaced by the current game's: Cast for the roles whose By Role is
           Cast Quick, else Throw */
        public static int ResolveGamepadSecondaryCommand(int command)
        {
            if (command != GamepadByRoleCommand)
                return command;
            GHGame game = CurrentGHGame;
            if (game != null && game.RoleRightClickCommand == (int)NhGetPosMods.ClickCast)
                return 'Z';
            return 't';
        }

        /* The picker item for a command, for its name, label and icon; None when the command is 0 or unknown */
        public static SelectableShortcutButton GetGamepadCommandItem(int command)
        {
            return GamepadGripCommandItems[GamepadGripCommandIndexInList(command, 0)];
        }
        public static bool UseSingleMoreCommandsPage { get { return Interlocked.CompareExchange(ref _useSingleMoreCommandsPage, 0, 0) != 0; } set { Interlocked.Exchange(ref _useSingleMoreCommandsPage, value ? 1 : 0); } }
        public static bool ShowSkillContextButton { get { return Interlocked.CompareExchange(ref _showSkillContextButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showSkillContextButton, value ? 1 : 0); } }
        public static bool ShowPolearmContextButton { get { return Interlocked.CompareExchange(ref _showPolearmContextButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showPolearmContextButton, value ? 1 : 0); } }
        public static bool EquipmentFlipAnimation { get { return Interlocked.CompareExchange(ref _equipmentFlipAnimation, 0, 0) != 0; } set { Interlocked.Exchange(ref _equipmentFlipAnimation, value ? 1 : 0); } }
        public static bool ShowEquipmentIcons { get { return Interlocked.CompareExchange(ref _showEquipmentIcons, 0, 0) != 0; } set { Interlocked.Exchange(ref _showEquipmentIcons, value ? 1 : 0); } }
        public static bool IsSuspended { get { return Interlocked.CompareExchange(ref _isSuspended, 0, 0) != 0; } set { Interlocked.Exchange(ref _isSuspended, value ? 1 : 0); } }

        public static bool DownloadOnDemandPackage
        {
            get
            {
#if DEBUG
                return false;
#else
                return false;
#endif
            }
        }

        private static int _windowedMode = 0;
        public static bool WindowedMode
        {
            get { return Interlocked.CompareExchange(ref _windowedMode, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _windowedMode, value ? 1 : 0); }
        }

        private static int _edge2Edge = 0;
        public static bool Edge2Edge
        {
            get { return Interlocked.CompareExchange(ref _edge2Edge, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _edge2Edge, value ? 1 : 0); }
        }

        private static int _darkMode = 0;
        public static bool DarkMode
        {
            get { return Interlocked.CompareExchange(ref _darkMode, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _darkMode, value ? 1 : 0); }
        }

        private static void UpdateTheme(bool isDarkTheme)
        {
#if GNH_MAUI
            Microsoft.Maui.Controls.Application.Current.UserAppTheme = isDarkTheme ? AppTheme.Dark : AppTheme.Light;
#endif
#if WINDOWS
            UIUtils.SetPageTheme(CurrentMainPage, isDarkTheme);
            if (CurrentMainPage != null && CurrentMainPage.Navigation.ModalStack.Count > 0)
            {
                foreach (Page page in CurrentMainPage.Navigation.ModalStack)
                {
                    UIUtils.SetPageTheme(page, isDarkTheme);
                }
            }
#endif
        }

        public static bool IsMuted { get { lock (_muteLock) { return _gameMuteMode || _silentMode || _sleepMuteMode || _unfocusedMuteMode; } } }
        private static readonly object _muteLock = new object();
        private static readonly object _muteApplyLock = new object();

        private static int _muteStateDirty = 0;
        /* True when a mute change could not be pushed to FMOD (FMOD not initialized,
           mixer suspended, or banks not loaded) and is still waiting to be applied. */
        public static bool MuteStateDirty
        {
            get { return Interlocked.CompareExchange(ref _muteStateDirty, 0, 0) != 0; }
            private set { Interlocked.Exchange(ref _muteStateDirty, value ? 1 : 0); }
        }

        /* Pushes the current mute state to FMOD unconditionally. This is level triggered
           on purpose: ChannelGroup::setMute is idempotent, whereas an edge triggered
           version silently loses any change made while FMOD is unavailable, leaving the
           app audibly unmuted while IsMuted reports true.

           Lock ordering is _muteApplyLock -> _muteLock and never the reverse; the mute
           setters below release _muteLock before calling this. */
        public static void ApplyCurrentMuteState(IFmodService fmod = null)
        {
            if (fmod == null)
                fmod = _fmodService;
            lock (_muteApplyLock)
            {
                bool muted = IsMuted;
                bool applied = fmod != null && fmod.ToggleMuteSounds(muted);
                MuteStateDirty = !applied;
            }
        }

        /* Called from places where FMOD may just have become available again. */
        public static void RetryMuteStateIfDirty()
        {
            if (MuteStateDirty)
                ApplyCurrentMuteState();
        }

        private static bool _gameMuteMode = false;
        public static bool GameMuteMode /* Muteness due to game state */
        {
            get
            {
                lock (_muteLock)
                {
                    return _gameMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _gameMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _silentMode = false;
        public static bool SilentMode /* Manual mute by user  */
        {
            get
            {
                lock (_muteLock)
                {
                    return _silentMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _silentMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _sleepMuteMode = false;
        public static bool SleepMuteMode /* Muteness because switched apps */
        {
            get
            {
                lock (_muteLock)
                {
                    return _sleepMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _sleepMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _unfocusedMuteMode = false;
        public static bool UnfocusedMuteMode /* Muteness due to window being unfocused  */
        {
            get
            {
                lock (_muteLock)
                {
                    return _unfocusedMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _unfocusedMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        //private static void MuteSounds()
        //{
        //    try
        //    {
        //        FmodService?.ToggleMuteSounds(true);
        //    }
        //    catch (Exception ex)
        //    {
        //        Debug.WriteLine(ex.Message);
        //    }
        //}

        //private static void UnmuteSounds()
        //{
        //    FmodService?.ToggleMuteSounds(false);
        //    //if (FmodService != null)
        //    //{
        //    //    try
        //    //    {
        //    //        float generalVolume = Preferences.Get("GeneralVolume", GHConstants.DefaultGeneralVolume);
        //    //        float musicVolume = Preferences.Get("MusicVolume", GHConstants.DefaultMusicVolume);
        //    //        float ambientVolume = Preferences.Get("AmbientVolume", GHConstants.DefaultAmbientVolume);
        //    //        float dialogueVolume = Preferences.Get("DialogueVolume", GHConstants.DefaultDialogueVolume);
        //    //        float effectsVolume = Preferences.Get("EffectsVolume", GHConstants.DefaultEffectsVolume);
        //    //        float UIVolume = Preferences.Get("UIVolume", GHConstants.DefaultUIVolume);
        //    //        FmodService.AdjustVolumes(generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, UIVolume);
        //    //    }
        //    //    catch (Exception ex)
        //    //    {
        //    //        Debug.WriteLine(ex.Message);
        //    //    }
        //    //}
        //}

        public static void GetDependencyServices()
        {
#if GNH_MAUI
            _mainGnollHackService = new GnollHackService();
#else
            _mainGnollHackService = DependencyService.Get<IGnollHackService>();
#endif
#if GNH_MAUI && (WINDOWS || WINDOWS_AVALONIA)
            try
            {
                _mainGnollHackService.LoadLibrary();
                _mainGnollHackService.Test();
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException)
            {
                NativeLibraryPreflightWindows.HandleNativeLoadFailure(ex);
                throw;
            }
#elif GNH_AVALONIA && LINUX
            try
            {
                _mainGnollHackService.LoadLibrary();
                _mainGnollHackService.Test();
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException)
            {
                NativeLibraryPreflightLinux.HandleNativeLoadFailure(ex);
                throw;
            }
#else
            _mainGnollHackService.LoadLibrary();
            _mainGnollHackService.Test();
#endif
#if GNH_MAUI
            _fmodService = new FmodService();
            _platformService = new PlatformService();
#else
            _fmodService = DependencyService.Get<IFmodService>();
            _platformService = DependencyService.Get<IPlatformService>();
#endif
        }

        public static void ResetAcquiredFiles()
        {
            string ghdir = _mainGnollHackService.GetGnollHackPath();
            bool resetfiles = Preferences.Get("ResetExternalFiles", true);
            if (resetfiles)
            {
                foreach (SecretsFile sf in CurrentSettings.files)
                {
                    if (resetfiles)
                    {
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory);
                        string sfile = Path.Combine(sdir, sf.name);
                        if (File.Exists(sfile))
                        {
                            FileInfo file = new FileInfo(sfile);
                            file.Delete();
                        }
                        try
                        {
                            if (Preferences.ContainsKey("Verify_" + sf.id + "_Version"))
                                Preferences.Remove("Verify_" + sf.id + "_Version");
                            if (Preferences.ContainsKey("Verify_" + sf.id + "_LastWriteTime"))
                                Preferences.Remove("Verify_" + sf.id + "_LastWriteTime");
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                    }
                }
                Preferences.Set("ResetExternalFiles", false);
            }
        }

        private static bool _hideNavBar;
        public static bool HideAndroidNavigationBar
        {
            get { return _hideNavBar; }
            set
            {
                _hideNavBar = value;
                if (_hideNavBar)
                {
#if GNH_MAUI
                    if (PlatformService != null)
                        PlatformService.HideOsNavigationBar();
#else
                    MessagingCenter.Send<Object>(new object(), "HideOsNavigationBar");
#endif
                }
                else
                {
#if GNH_MAUI
                    if (PlatformService != null)
                        PlatformService.ShowOsNavigationBar();
#else
                    MessagingCenter.Send<Object>(new object(), "ShowOsNavigationBar");
#endif
                }
            }
        }

        private static bool _hideStatusBar;
        public static bool HideiOSStatusBar
        {
            get { return _hideStatusBar; }
            set
            {
                _hideStatusBar = value;
                PlatformService.SetStatusBarHidden(value);
            }
        }
        public static bool DeveloperMode { get; set; }
        public static bool OverseerSendGameContext { get; set; } = true;
        public static bool OverseerEnableClientTools { get; set; } = true;
        public static bool OverseerEnableGameActions { get; set; }
        public static string OverseerTermsAcceptedVersion { get; set; } = "";
#if DEBUG
        public static bool OverseerUseLocalAddress { get; set; }
        public static string LocalOverseerAddress { get; set; }
        public static string LocalOverseerUserName { get; set; }
        public static string LocalOverseerPassword { get; set; }
#endif

        private static int _debugLogMessages = GHConstants.DefaultLogMessages ? 1 : 0;
        private static int _lowLevelLogging = 0;
        private static int _screenLogging = 0;
        private static int _isFrameTimeProfilerOn = 0;
        public static bool DebugLogMessages { get { return Interlocked.CompareExchange(ref _debugLogMessages, 0, 0) != 0; } set { Interlocked.Exchange(ref _debugLogMessages, value ? 1 : 0); } }
        public static bool LowLevelLogging { get { return Interlocked.CompareExchange(ref _lowLevelLogging, 0, 0) != 0; } set { Interlocked.Exchange(ref _lowLevelLogging, value ? 1 : 0); } }
        public static bool ScreenLogging { get { return Interlocked.CompareExchange(ref _screenLogging, 0, 0) != 0; } set { Interlocked.Exchange(ref _screenLogging, value ? 1 : 0); } }
        /* The Frame Time Profiler setting on Settings Page; FrameTimeProfiler.IsEnabled is the runtime state,
           which performance tests turn on temporarily */
        public static bool IsFrameTimeProfilerOn { get { return Interlocked.CompareExchange(ref _isFrameTimeProfilerOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _isFrameTimeProfilerOn, value ? 1 : 0); } }
        private static int _isFrameMarkerOn = 0;
        /* The Frame Marker setting on Settings Page; the marker is drawn only while the frame timeline also records */
        public static bool IsFrameMarkerOn { get { return Interlocked.CompareExchange(ref _isFrameMarkerOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _isFrameMarkerOn, value ? 1 : 0); } }
        private static int _forceDebugScreenLogging = 0;
        /* Runtime only, never saved: the debug dashboard and screen log are on while set */
        public static bool ForceDebugScreenLogging { get { return Interlocked.CompareExchange(ref _forceDebugScreenLogging, 0, 0) != 0; } set { Interlocked.Exchange(ref _forceDebugScreenLogging, value ? 1 : 0); } }
        public static bool IsDebugLowLevelLoggingOn { get { return DebugLogMessages && LowLevelLogging; } }
        public static bool IsDebugScreenLoggingOn { get { return (DebugLogMessages && ScreenLogging) || ForceDebugScreenLogging; } }

        private static int _debugPostChannel = GHConstants.DefaultDebugPostChannel ? 1 : 0;
        public static bool DebugPostChannel /* This is the setting value on Settings Page */
        {
            get { return Interlocked.CompareExchange(ref _debugPostChannel, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _debugPostChannel, value ? 1 : 0); }
        }

        public static bool UseDebugPostChannel  /* This should be used to check which channel to use */
        {
            get
            {
                if (IsDebug)
                    return true;

                if (TournamentMode)
                    return false;

                return DebugPostChannel;
            }
        }

        private static int _tournamentMode = 0;
        public static bool TournamentMode { get { return Interlocked.CompareExchange(ref _tournamentMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _tournamentMode, value ? 1 : 0); } }

        public static bool FullVersionMode { get; set; }
        public static bool ClassicMode { get; set; }
        public static bool CasualMode { get; set; }
        public static bool UseHTMLDumpLogs { get; set; }
        public static bool UseSingleDumpLog { get; set; }
        public static bool ReadStreamingBankToMemory { get; set; }
        public static bool CopyStreamingBankToDisk { get; set; }
        public static bool ForceCopyAllBanksToDisk { get; set; }

        public static string GHVersionId { get; set; }
        public static string GHVersionString { get; set; }
        public static ulong GHVersionNumber { get; set; }
        public static ulong GHVersionCompatibility { get; set; }
        public static string GHVersionCompatibilityString { get { return VersionNumberToString(GHVersionCompatibility); } }
        public static ulong GHReplayCompatibility { get { return GHConstants.ReplayVersionCompatibility; } }
        public static string GHReplayCompatibilityString { get { return VersionNumberToString(GHReplayCompatibility); } }
        public static ulong GHPreviousVersionNumber { get; set; }
        public static bool GHDebug { get; set; }
        public static string SkiaVersionString { get; set; }
        public static string SkiaSharpVersionString { get; set; }
        public static string FMODVersionString { get; set; }
        public static string FrameworkVersionString { get; set; }
        public static string UIFrameworkVersionString { get; set; }
        public static string UIFrameworkFullVersionString { get; set; }
        public static string AvaloniaVersionString { get; set; }
        public static string AvaloniaMauiVersionString { get; set; }
        public static string RuntimeVersionString { get; set; }

        public static string GHPath { get; private set; } = ".";

        private static int _loadBanks = 1;
        /* LoadBanks is one of the conditions TryEnterFmodMonitor() checks, so switching it on can make
           a previously refused mute change applicable; retry any pending one. */
        public static bool LoadBanks { get { return Interlocked.CompareExchange(ref _loadBanks, 0, 0) != 0; } set { Interlocked.Exchange(ref _loadBanks, value ? 1 : 0); if (value) RetryMuteStateIfDirty(); } }

        public static event BackButtonHandler BackButtonPressed;

        private static IGnollHackService _mainGnollHackService = null;
        public static IGnollHackService GnollHackService { get { return _mainGnollHackService; } }
        private static IFmodService _fmodService = null;
        public static IFmodService FmodService { get { return _fmodService; } }
        private static IPlatformService _platformService = null;
        public static IPlatformService PlatformService { get { return _platformService; } }

        public static readonly bool IsBeta =
#if BETA
            true;
#else
            false;
#endif

#if GNH_MAUI
        public static float _displayRefreshRate = Math.Max(60.0f, DeviceDisplay.Current.MainDisplayInfo.RefreshRate);
        public static float _platformRefreshRate = 0.0f;
        public static float _reconciledRefreshRate = _displayRefreshRate;
        public static int _roundedReconciledRefreshRate = (int)Math.Round(_reconciledRefreshRate);
        public static float _displayDensity = DeviceDisplay.Current.MainDisplayInfo.Density <= 0.0 ? 1.0f : (float)DeviceDisplay.Current.MainDisplayInfo.Density;
        public static readonly bool IsAndroid = (DeviceInfo.Platform == DevicePlatform.Android);
        public static readonly bool IsiOS = (DeviceInfo.Platform == DevicePlatform.iOS);
        public static readonly bool IsWindows = (DeviceInfo.Platform == DevicePlatform.WinUI);
        public static readonly bool IsMacCatalyst = (DeviceInfo.Platform == DevicePlatform.MacCatalyst);
        public static readonly bool IsDesktop =
#if WINDOWS || GNH_AVALONIA
            true;
#else
            false;
#endif
        public static readonly bool IsLinux =
#if LINUX
            true;
#else
            false;
#endif
        public static readonly bool IsMacOS =
#if GNH_AVALONIA && MACOS
            true;
#else
            false;
#endif
        public static readonly bool IsWindowsAvalonia =
#if GNH_AVALONIA && WINDOWS_AVALONIA
            true;
#else
            false;
#endif
        public static readonly bool IsMaui = true;
        public static readonly string RuntimePlatform = DeviceInfo.Platform.ToString();
#if GNH_AVALONIA
        public static readonly string PlatformDisplayName = IsLinux ? "Linux Avalonia" : OperatingSystem.IsMacOS() ? "macOS Avalonia" : "Windows Avalonia";
#endif
        public static readonly bool IsPackaged = (Microsoft.Maui.ApplicationModel.AppInfo.Current?.PackagingModel ?? AppPackagingModel.Unpackaged) == AppPackagingModel.Packaged;
#else
        public static float _displayRefreshRate = Math.Max(60.0f, DeviceDisplay.MainDisplayInfo.RefreshRate);
        public static float _platformRefreshRate = 0.0f;
        public static float _reconciledRefreshRate = _displayRefreshRate;
        public static int _roundedReconciledRefreshRate = (int)Math.Round(_reconciledRefreshRate);
        public static float _displayDensity = DeviceDisplay.MainDisplayInfo.Density <= 0.0 ? 1.0f : (float)DeviceDisplay.MainDisplayInfo.Density;
        public static readonly bool IsAndroid = (Device.RuntimePlatform == Device.Android);
        public static readonly bool IsiOS = (Device.RuntimePlatform == Device.iOS);
        public static readonly bool IsWindows = false;
        public static readonly bool IsMacCatalyst = false;
        public static readonly bool IsMaui = false;
        public static readonly bool IsDesktop = false;
        public static readonly bool IsLinux = false;
        public static readonly bool IsMacOS = false;
        public static readonly bool IsWindowsAvalonia = false;
        public static readonly string RuntimePlatform = Device.RuntimePlatform;
        public static readonly bool IsPackaged = true;
#endif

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

        private static float _customScreenScale = 1.0f;
        public static float CustomScreenScale
        {
            get { return Interlocked.CompareExchange(ref _customScreenScale, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _customScreenScale, value <= 0.0f ? 1.0f : value); }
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

        private const string _tapWord = "tap";
        private const string _TapWord = "Tap";
        private const string _clickWord = "click";
        private const string _ClickWord = "Click";
        public static string GetClickTapWord(bool isCapitalized, bool isIng)
        {
            if (IsDesktop)
                return (isCapitalized ? _ClickWord : _clickWord) + (isIng ? "ing" : "");
            else
                return (isCapitalized ? _TapWord : _tapWord) + (isIng ? "ping" : "");
        }

        public static async Task<bool> OnBackButtonPressed()
        {
            var handler = BackButtonPressed;
            if (handler != null)
            {
                var result = await handler.Invoke(App.Current, EventArgs.Empty);
                return result;
            }
            return true;
        }

        public static async Task<bool> EmptyBackButtonPressed(object sender, EventArgs e)
        {
            return await Task.FromResult(false);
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

        public static string VersionNumberToString(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver + "." + minorver + "." + patchver + (editver > 0 ? (" (Build " + editver + ")") : "");
            return verstr;
        }

        public static string VersionNumberToFileNameSuffix(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver.ToString() + minorver.ToString() + patchver.ToString() + "-" + editver;
            return verstr;
        }

        // WORKAROUND(WA-MAUI-0022): First use of a custom font sometimes fails on Windows
        /* Force lazy loading for MAUI fonts, which seems to sometimes fail on Windows */
        public static async Task InitBaseFontsViaGrid(Grid grid)
        {
            string[] fonts = new string[]
            {
                "Diablo",
                "Immortal",
                "Underwood",
                "LatoRegular",
                "DejaVuSansMono",
                "DejaVuSansMonoBold"
            };

            foreach (var font in fonts)
            {
                var lbl = new Label
                {
                    Text = "G",
                    FontFamily = font,
                    Opacity = 0
                };

#if GNH_MAUI
                TaskCompletionSource tcs = new TaskCompletionSource();
                lbl.HandlerChanged += (s, e) =>
                {
                    Debug.WriteLine("Handler changed " + (lbl.Handler is not null ? "on" : "off") + " for " + font);
                    if (lbl.Handler is not null)
                        tcs.TrySetResult();
                };
#endif
                grid.Children.Add(lbl);

                await Task.Yield();
#if GNH_MAUI
                await tcs.Task.WaitAsync(TimeSpan.FromMilliseconds(84));
#else
                await Task.Delay(42);
#endif
                await Task.Yield();

                grid.Children.Remove(lbl);

                await Task.Yield();
            }
        }

        public static SKTypeface DiabloTypeface;
        public static SKTypeface ImmortalTypeface;
        public static SKTypeface EndorTypeface;
        public static SKTypeface XizorTypeface;
        public static SKTypeface UnderwoodTypeface;
        public static SKTypeface DejaVuSansMonoTypeface;
        public static SKTypeface DejaVuSansMonoBoldTypeface;
        public static SKTypeface LatoRegular;
        public static SKTypeface LatoBold;
        public static SKTypeface ARChristyTypeface;

        private static Dictionary<string, SKTypeface> TypefaceDictionary = new Dictionary<string, SKTypeface>();
        public static SKTypeface GetTypefaceByName(string fontname)
        {
            SKTypeface res = null;
            if (TypefaceDictionary.TryGetValue(fontname, out res))
            {
                if (res != null)
                    return res;
                else
                    return LatoRegular;
            }
            else
                return LatoRegular;
        }

        private static SKTypeface LoadEmbeddedAssetTypeface(string typefaceAlias, string typefaceFileName)
        {
            string resourcePath = AppResourceName + ".Assets." + typefaceFileName;
            SKTypeface res = null;
            try
            {
                using (Stream stream = _assembly.GetManifestResourceStream(resourcePath))
                {
                    res = SKTypeface.FromStream(stream);
                    TypefaceDictionary.Add(typefaceAlias, res);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadEmbeddedAssetTypeface (" + resourcePath + "): " + ex.Message);
            }
            return res;
        }

        public static void InitBaseTypefaces()
        {
            DiabloTypeface = LoadEmbeddedAssetTypeface("Diablo", "diablo_h.ttf");
            UnderwoodTypeface = LoadEmbeddedAssetTypeface("Underwood", "uwch.ttf");
            ImmortalTypeface = LoadEmbeddedAssetTypeface("Immortal", "Immortal-Regular.ttf");
            ARChristyTypeface = LoadEmbeddedAssetTypeface("ARChristy", "archristy.ttf");
        }

        public static void InitAdditionalTypefaces()
        {
            EndorTypeface = LoadEmbeddedAssetTypeface("Endor", "endr.ttf");
            XizorTypeface = LoadEmbeddedAssetTypeface("Xizor", "shxi.ttf");
            DejaVuSansMonoTypeface = LoadEmbeddedAssetTypeface("DejaVuSansMono", "DejaVuSansMono.ttf");
            DejaVuSansMonoBoldTypeface = LoadEmbeddedAssetTypeface("DejaVuSansMonoBold", "DejaVuSansMono-Bold.ttf");
            LatoRegular = LoadEmbeddedAssetTypeface("LatoRegular", "Lato-Regular.ttf");
            LatoBold = LoadEmbeddedAssetTypeface("LatoBold", "Lato-Bold.ttf");
        }

        public static SKImage MenuBackgroundBitmap;
        public static SKImage OldPaperBackgroundBitmap;
        public static SKImage DarkMarbleBackgroundBitmap;
        public static SKImage LoadingScreenBackgroundBitmap;
        public static SKImage InventorySlotLightBitmap;
        public static SKImage InventorySlotDarkBitmap;
        public static SKImage[] InventoryIconBitmaps;
        public static SKImage ButtonNormalBitmap;
        public static SKImage ButtonSelectedBitmap;
        public static SKImage ButtonDisabledBitmap;

        public static SKImage SimpleFrameTopLeftCornerBitmap;
        public static SKImage SimpleFrameSmallTopLeftCornerBitmap;
        public static SKImage SimpleFrameTopHorizontalBitmap;
        public static SKImage SimpleFrameLeftVerticalBitmap;
        public static SKImage SimpleFrameTransformBitmap;
        public static SKImage SimpleFrameStashAllBitmap;

        public static SKImage SimpleFrame2TopLeftCornerBitmap;
        public static SKImage SimpleFrame2SmallTopLeftCornerBitmap;
        public static SKImage SimpleFrame2TopHorizontalBitmap;
        public static SKImage SimpleFrame2LeftVerticalBitmap;
        public static SKImage SimpleFrame2TransformBitmap;
        public static SKImage SimpleFrame2StashAllBitmap;

        public static SKImage DarkModeSimpleFrameTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrameSmallTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrameTopHorizontalBitmap;
        public static SKImage DarkModeSimpleFrameLeftVerticalBitmap;
        public static SKImage DarkModeSimpleFrameTransformBitmap;
        public static SKImage DarkModeSimpleFrameStashAllBitmap;

        public static SKImage DarkModeSimpleFrame2TopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrame2SmallTopLeftCornerBitmap;
        public static SKImage DarkModeSimpleFrame2TopHorizontalBitmap;
        public static SKImage DarkModeSimpleFrame2LeftVerticalBitmap;
        public static SKImage DarkModeSimpleFrame2TransformBitmap;
        public static SKImage DarkModeSimpleFrame2StashAllBitmap;

        public static SKImage ScrollBitmap;
        public static SKImage YouBitmap;

        private static SKImage LoadEmbeddedResourceBitmap(string resourcePath)
        {
            SKImage res = null;
            try
            {
                using (Stream stream = _assembly.GetManifestResourceStream(resourcePath))
                {
                    SKBitmap bmp = SKBitmap.Decode(stream);
                    bmp.SetImmutable();
                    res = SKImage.FromBitmap(bmp);
                    if (res != null)
                        AddUsedBitmapBytes(res.Info.BytesSize64);
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadEmbeddedResourceBitmap (" + resourcePath + "): " + ex.Message);
            }
            return res;
        }

        private async static Task<SKImage> LoadTilesetFromPlatformAssetsAsync(string tilesetName)
        {
            SKImage res = null;
            try
            {
                using (Stream stream = await GHApp.PlatformService.GetPlatformAssetsStreamAsync(GHConstants.AssetsTilesetDirectory, tilesetName))
                {
                    /* A decoded tile sheet is tens of megabytes; decoding it on the UI thread causes ANRs */
                    res = await Task.Run(() =>
                    {
                        /* The image shares the immutable bitmap's pixels, so they outlive the wrapper */
                        using (SKBitmap bmp = SKBitmap.Decode(stream))
                        {
                            bmp.SetImmutable();
                            return SKImage.FromBitmap(bmp);
                        }
                    });
                    if (res != null)
                    {
                        AddUsedBitmapBytes(res.Info.BytesSize64);
                        Interlocked.Add(ref _tileSheetBytes, res.Info.BytesSize64);
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("LoadTilesetFromPlatformAssetsAsync (" + tilesetName + "): " + ex.Message);
            }
            return res;
        }

        public static SKImage LoadEmbeddedAssetsBitmap(string bitmapName)
        {
            return LoadEmbeddedResourceBitmap(AppResourceName + ".Assets." + bitmapName);
        }

        public async static Task<SKImage> LoadTilesetAsync(string bitmapName)
        {
            return await LoadTilesetFromPlatformAssetsAsync(bitmapName);
        }

        //public static SKImage LoadTileset(string bitmapName)
        //{
        //    return LoadTilesetFromPlatformAssets(bitmapName);
        //}

        public static void InitBaseButtonBitmaps()
        {
            ButtonNormalBitmap = LoadEmbeddedAssetsBitmap("button_normal.png");
            ButtonSelectedBitmap = LoadEmbeddedAssetsBitmap("button_selected.png");
            ButtonDisabledBitmap = LoadEmbeddedAssetsBitmap("button_disabled.png");
        }

        public static SKImage LoadEmbeddedUIBitmap(string bitmapName)
        {
            return LoadEmbeddedResourceBitmap(AppResourceName + ".Assets.UI." + bitmapName);
        }

        public static void InitGameBitmaps()
        {
            MenuBackgroundBitmap = LoadEmbeddedUIBitmap("menubackground.png");
            OldPaperBackgroundBitmap = LoadEmbeddedUIBitmap("background-oldpaper.png");
            DarkMarbleBackgroundBitmap = LoadEmbeddedUIBitmap("background-darkmarble.png");
            LoadingScreenBackgroundBitmap = LoadEmbeddedUIBitmap("background-loading-screen.png");

            InventorySlotLightBitmap = LoadEmbeddedUIBitmap("inventory-slot-light.png");
            InventorySlotDarkBitmap = LoadEmbeddedUIBitmap("inventory-slot-dark.png");

            InventoryIconBitmaps = new SKImage[(int)InventorySlotPictureIndices.NumPictureIndices];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.General] = LoadEmbeddedUIBitmap("inventory-icon-weapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.WeaponRight] = LoadEmbeddedUIBitmap("inventory-icon-weapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.WeaponLeft] = LoadEmbeddedUIBitmap("inventory-icon-weapon-left.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Shield] = LoadEmbeddedUIBitmap("inventory-icon-shield.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.SwapWeaponRight] = LoadEmbeddedUIBitmap("inventory-icon-swapweapon-right.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.SwapWeaponLeft] = LoadEmbeddedUIBitmap("inventory-icon-swapweapon-left.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Quiver] = LoadEmbeddedUIBitmap("inventory-icon-quiver.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Suit] = LoadEmbeddedUIBitmap("inventory-icon-suit.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Cloak] = LoadEmbeddedUIBitmap("inventory-icon-cloak.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Robe] = LoadEmbeddedUIBitmap("inventory-icon-robe.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Shirt] = LoadEmbeddedUIBitmap("inventory-icon-shirt.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Helmet] = LoadEmbeddedUIBitmap("inventory-icon-helmet.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Gloves] = LoadEmbeddedUIBitmap("inventory-icon-gloves.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Boots] = LoadEmbeddedUIBitmap("inventory-icon-boots.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Bracers] = LoadEmbeddedUIBitmap("inventory-icon-bracers.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Blindfold] = LoadEmbeddedUIBitmap("inventory-icon-blindfold.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Amulet] = LoadEmbeddedUIBitmap("inventory-icon-amulet.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.RingLeft] = LoadEmbeddedUIBitmap("inventory-icon-leftring.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.RingRight] = LoadEmbeddedUIBitmap("inventory-icon-rightring.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1] = LoadEmbeddedUIBitmap("inventory-icon-miscellaneous.png");
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous2] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous3] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous4] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];
            InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous5] = InventoryIconBitmaps[(int)InventorySlotPictureIndices.Miscellaneous1];

            SimpleFrameTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-topleft.png");
            SimpleFrameSmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-topleft-small.png");
            SimpleFrameTopHorizontalBitmap = LoadEmbeddedUIBitmap("frame-horizontal.png");
            SimpleFrameLeftVerticalBitmap = LoadEmbeddedUIBitmap("frame-vertical.png");
            SimpleFrameTransformBitmap = LoadEmbeddedUIBitmap("frame-transform.png");
            SimpleFrameStashAllBitmap = LoadEmbeddedUIBitmap("frame-stashall.png");

            SimpleFrame2TopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-topleft.png");
            SimpleFrame2SmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-topleft-small.png");
            SimpleFrame2TopHorizontalBitmap = LoadEmbeddedUIBitmap("frame2-horizontal.png");
            SimpleFrame2LeftVerticalBitmap = LoadEmbeddedUIBitmap("frame2-vertical.png");
            SimpleFrame2TransformBitmap = LoadEmbeddedUIBitmap("frame2-transform.png");
            SimpleFrame2StashAllBitmap = LoadEmbeddedUIBitmap("frame2-stashall.png");

            DarkModeSimpleFrameTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-darkmode-topleft.png");
            DarkModeSimpleFrameSmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame-darkmode-topleft-small.png");
            DarkModeSimpleFrameTopHorizontalBitmap = LoadEmbeddedUIBitmap("frame-darkmode-horizontal.png");
            DarkModeSimpleFrameLeftVerticalBitmap = LoadEmbeddedUIBitmap("frame-darkmode-vertical.png");
            DarkModeSimpleFrameTransformBitmap = LoadEmbeddedUIBitmap("frame-darkmode-transform.png");
            DarkModeSimpleFrameStashAllBitmap = LoadEmbeddedUIBitmap("frame-darkmode-stashall.png");

            DarkModeSimpleFrame2TopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-topleft.png");
            DarkModeSimpleFrame2SmallTopLeftCornerBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-topleft-small.png");
            DarkModeSimpleFrame2TopHorizontalBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-horizontal.png");
            DarkModeSimpleFrame2LeftVerticalBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-vertical.png");
            DarkModeSimpleFrame2TransformBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-transform.png");
            DarkModeSimpleFrame2StashAllBitmap = LoadEmbeddedUIBitmap("frame2-darkmode-stashall.png");

            ScrollBitmap = LoadEmbeddedUIBitmap("scroll.png");
            YouBitmap = LoadEmbeddedUIBitmap("you.png");
        }

        private static SKImage _successBitmap;
        private static SKImage _manaBitmap;
        private static SKImage _cooldownBitmap;
        private static SKImage _castsBitmap;
        private static SKImage _addsBitmap;
        private static SKImage _foodBitmap;
        private static SKImage _goldBitmap;
        private static SKImage _recommendedBitmap;

        private static SKImage _spellAbjurationBitmap;
        private static SKImage _spellArcaneBitmap;
        private static SKImage _spellCelestialBitmap;
        private static SKImage _spellClericalBitmap;
        private static SKImage _spellConjurationBitmap;
        private static SKImage _spellDivinationBitmap;
        private static SKImage _spellEnchantmentBitmap;
        private static SKImage _spellHealingBitmap;
        private static SKImage _spellMovementBitmap;
        private static SKImage _spellNatureBitmap;
        private static SKImage _spellNecromancyBitmap;
        private static SKImage _spellTransmutationBitmap;

        public static void InitSymbolBitmaps()
        {
            _successBitmap = LoadEmbeddedUIBitmap("symbol-success.png");
            _manaBitmap = LoadEmbeddedUIBitmap("symbol-mana.png");
            _cooldownBitmap = LoadEmbeddedUIBitmap("symbol-cooldown.png");
            _castsBitmap = LoadEmbeddedUIBitmap("symbol-casts.png");
            _addsBitmap = LoadEmbeddedUIBitmap("symbol-adds.png");
            _foodBitmap = LoadEmbeddedUIBitmap("symbol-food.png");
            _goldBitmap = LoadEmbeddedUIBitmap("symbol-gold.png");
            _recommendedBitmap = LoadEmbeddedUIBitmap("symbol-recommended.png");

            _spellAbjurationBitmap = LoadEmbeddedUIBitmap("symbol-spell-abjuration.png");
            _spellArcaneBitmap = LoadEmbeddedUIBitmap("symbol-spell-arcane.png");
            _spellCelestialBitmap = LoadEmbeddedUIBitmap("symbol-spell-celestial.png");
            _spellClericalBitmap = LoadEmbeddedUIBitmap("symbol-spell-clerical.png");
            _spellConjurationBitmap = LoadEmbeddedUIBitmap("symbol-spell-conjuration.png");
            _spellDivinationBitmap = LoadEmbeddedUIBitmap("symbol-spell-divination.png");

            _spellEnchantmentBitmap = LoadEmbeddedUIBitmap("symbol-spell-enchantment.png");
            _spellHealingBitmap = LoadEmbeddedUIBitmap("symbol-spell-healing.png");
            _spellMovementBitmap = LoadEmbeddedUIBitmap("symbol-spell-movement.png");
            _spellNatureBitmap = LoadEmbeddedUIBitmap("symbol-spell-nature.png");
            _spellNecromancyBitmap = LoadEmbeddedUIBitmap("symbol-spell-necromancy.png");
            _spellTransmutationBitmap = LoadEmbeddedUIBitmap("symbol-spell-transmutation.png");
        }

        public static SKImage _logoBitmap;
        public static SKImage _skillBitmap;
        public static SKImage _polearmBitmap;
        public static SKImage _prevWepBitmap;
        public static SKImage _prevUnwieldBitmap;
        public static SKImage _monsterBitmap;
        public static SKImage _effectsBitmap;
        public static SKImage[] _arrowBitmap = new SKImage[9];
        public static SKImage _orbBorderBitmap;
        public static SKImage _orbFillBitmap;
        public static SKImage _orbFillBitmapRed;
        public static SKImage _orbFillBitmapBlue;
        public static SKImage _orbGlassBitmap;

        public static SKImage _batteryFrameBitmap;
        public static SKImage _batteryRedFrameBitmap;
        public static SKImage _diskBitmap;
        public static SKImage _diskYellowBitmap;
        public static SKImage _diskRedBitmap;
        public static SKImage _fpsBitmap;
        public static SKImage _memoryBitmap;
        public static SKImage _zoomBitmap;

        public static SKImage _statusWizardBitmap;
        public static SKImage _statusCasualBitmap;
        public static SKImage _statusCasualClassicBitmap;
        public static SKImage _statusModernBitmap;

        public static SKImage _statusDifficultyBitmap;
        public static SKImage _statusDifficultyVeryEasyBitmap;
        public static SKImage _statusDifficultyEasyBitmap;
        public static SKImage _statusDifficultyAverageBitmap;
        public static SKImage _statusDifficultyHardBitmap;
        public static SKImage _statusDifficultyExpertBitmap;
        public static SKImage _statusDifficultyMasterBitmap;
        public static SKImage _statusDifficultyGrandMasterBitmap;

        public static SKImage _statusXPLevelBitmap;
        public static SKImage _statusHDBitmap;
        public static SKImage _statusACBitmap;
        public static SKImage _statusMCBitmap;
        public static SKImage _statusMoveBitmap;
        public static SKImage _statusWeaponStyleBitmap;
        public static SKImage _statusQuiveredWeaponStyleBitmap;
        public static SKImage _statusEmptyHandedBitmap;

        public static SKImage _statusStrBitmap;
        public static SKImage _statusDexBitmap;
        public static SKImage _statusConBitmap;
        public static SKImage _statusIntBitmap;
        public static SKImage _statusWisBitmap;
        public static SKImage _statusChaBitmap;

        public static SKImage _statusAlignmentLawfulBitmap;
        public static SKImage _statusAlignmentNeutralBitmap;
        public static SKImage _statusAlignmentChaoticBitmap;
        public static SKImage _statusAlignmentUnknownBitmap;

        public static SKImage _statusScoreBitmap;
        public static SKImage _statusXPPointsBitmap;
        public static SKImage _statusGoldBitmap;
        public static SKImage _inventoryBitmap;
        public static SKImage _statusTurnsBitmap;
        public static SKImage _statusDungeonLevelBitmap;
        public static SKImage _statusSeparatorBitmap;
        public static SKImage _statusQuickWandBitmap;
        public static SKImage _statusQuickSpellBitmap;

        public static SKImage _searchBitmap;
        public static SKImage _waitBitmap;
        public static SKImage _damageBitmap;


        public static bool StartGameDataSet = false;
        public static readonly object Glyph2TileLock = new object();
        public static int[] Glyph2Tile;
        public static byte[] GlyphTileFlags;
        public static short[] Tile2Animation;
        public static short[] Tile2Enlargement;
        public static short[] Tile2Autodraw;
        public static int[] AnimationOffsets;
        public static int[] EnlargementOffsets;
        public static int[] ReplacementOffsets;
        public static int Glyph2TileSize;
        public static SKImage[] _tileMap = new SKImage[GHConstants.MaxTileSheets];
        public static int UsedTileSheets;
        public static int TotalTiles;
        public static int UnexploredGlyph;
        public static int NoGlyph;
        public static int AnimationOff;
        public static int EnlargementOff;
        public static int ReplacementOff;
        public static int GeneralTileOff;
        public static int HitTileOff;
        public static int UITileOff;
        public static int SpellTileOff;
        public static int SkillTileOff;
        public static int CommandTileOff;
        public static int BuffTileOff;
        public static int CursorOff;

        public static int NumberOfGlyphs
        {
            get
            {
                lock (Glyph2TileLock)
                {
                    if (Glyph2Tile == null)
                        return 0;
                    return Glyph2Tile.Length;
                }
            }
        }

        //public static int[] _tilesPerRow = new int[GHConstants.MaxTileSheets];
        //public static int[] TilesPerRow { get { return _tilesPerRow; } }
        public static int[] DummyTilesPerRow = new int[GHConstants.MaxTileSheets];

        public static List<AnimationDefinition> _animationDefs = null;
        public static List<EnlargementDefinition> _enlargementDefs = null;
        public static List<ReplacementDefinition> _replacementDefs = null;
        public static List<AutoDrawDefinition> _autodraws = null;

        public static List<AnimationDefinition> Animations { get { return _animationDefs; } }
        public static List<EnlargementDefinition> Enlargements { get { return _enlargementDefs; } }
        public static List<ReplacementDefinition> Replacements { get { return _replacementDefs; } }
        public static List<AutoDrawDefinition> Autodraws { get { return _autodraws; } }

        public static readonly object _moreBtnLock = new object();
        public static GHCommandButtonItem[,,] _moreBtnMatrix = new GHCommandButtonItem[GHConstants.MoreButtonPages, GHConstants.MoreButtonsPerRow, GHConstants.MoreButtonsPerColumn];
        public static SKImage[,,] _moreBtnBitmaps = new SKImage[GHConstants.MoreButtonPages, GHConstants.MoreButtonsPerRow, GHConstants.MoreButtonsPerColumn];
        public static readonly string[] _moreButtonPageTitle = new string[GHConstants.MoreButtonPages] { "Wizard Mode Commands", "Common Commands", "Additional Commands", "Context and More Commands" };
        private static int _moreBtnCount = 0;
        public static int MoreButtonCount { get { return Interlocked.CompareExchange(ref _moreBtnCount, 0, 0); } set { Interlocked.Exchange(ref _moreBtnCount, value); } }
        private static int _wizBtnCount = 0;
        public static int WizButtonCount { get { return Interlocked.CompareExchange(ref _wizBtnCount, 0, 0); } set { Interlocked.Exchange(ref _wizBtnCount, value); } }
        public static List<GHCommandButtonRect> _moreBtnList = new List<GHCommandButtonRect>(GHConstants.DefaultMoreButtonListSize);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetIdx(int ntile)
        {
            return ntile < GHConstants.NumberOfTilesPerSheet ? 0 : Math.Min(UsedTileSheets - 1, Math.Max(0, ntile >> GHConstants.PowerOf2ForNumberOfTilesPerSheet));
            //return ntile >> GHConstants.PowerOf2ForNumberOfTilesPerSheet;
            //return ntile < GHConstants.NumberOfTilesPerSheet ? 0 : (Math.Min(UsedTileSheets - 1, Math.Max(0, (ntile / GHConstants.NumberOfTilesPerSheet))));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetX(int ntile, int tileSheetIdx)
        {
            return (((ntile < GHConstants.NumberOfTilesPerSheet ? ntile : ntile % GHConstants.NumberOfTilesPerSheet) % GHConstants.MaxTileSheetWidthInTiles /* _tilesPerRow[tileSheetIdx] */) * GHConstants.TileWidth);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TileSheetY(int ntile, int tileSheetIdx)
        {
            return (((ntile < GHConstants.NumberOfTilesPerSheet ? ntile : ntile % GHConstants.NumberOfTilesPerSheet) / GHConstants.MaxTileSheetWidthInTiles /* _tilesPerRow[tileSheetIdx] */) * GHConstants.TileHeight);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void TileSheetXY(int ntile, out int x, out int y)
        {
            //int tileNumberWithinSheet = ntile < GHConstants.NumberOfTilesPerSheet ? ntile : (ntile & (GHConstants.NumberOfTilesPerSheet - 1)); // ntile % GHConstants.NumberOfTilesPerSheet;
            //int tilesPerRowInSheet = GHConstants.MaxTileSheetWidthInTiles; // _tilesPerRow[tileSheetIdx];
            //int row = tileNumberWithinSheet >> GHConstants.PowerOf2ForMaxTileSheetWidthInTiles; // tileNumberWithinSheet / tilesPerRowInSheet;
            int tileNumberWithinSheet = (ntile & (GHConstants.NumberOfTilesPerSheet - 1)); // ntile % GHConstants.NumberOfTilesPerSheet;
            x = (tileNumberWithinSheet & (GHConstants.MaxTileSheetWidthInTiles - 1)) * GHConstants.TileWidth;
            y = (tileNumberWithinSheet >> GHConstants.PowerOf2ForMaxTileSheetWidthInTiles) * GHConstants.TileHeight;
            //x = (tileNumberWithinSheet - row * GHConstants.MaxTileSheetWidthInTiles) * GHConstants.TileWidth;
            //x = (tileNumberWithinSheet % tilesPerRowInSheet) * GHConstants.TileWidth;
        }

        public static List<SelectableShortcutButton> GetSimpleShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetSimpleBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetSimpleBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetFullBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static void InitializeMoreCommandButtons(bool useSimple)
        {
            lock (_moreBtnLock)
            {
                for (int i = 0; i < GHConstants.MoreButtonPages; i++)
                    for (int j = 0; j < GHConstants.MoreButtonsPerRow; j++)
                        for (int k = 0; k < GHConstants.MoreButtonsPerColumn; k++)
                            _moreBtnMatrix[i, j, k] = null;
                if (useSimple)
                {
                    _moreBtnMatrix[0, 0, 0] = new GHCommandButtonItem("Wish", AppResourceName + ".Assets.UI.wish.png", GHUtils.Ctrl((int)'w'));
                    _moreBtnMatrix[0, 1, 0] = new GHCommandButtonItem("Reveal", AppResourceName + ".Assets.UI.reveal.png", GHUtils.Ctrl((int)'f'));
                    _moreBtnMatrix[0, 2, 0] = new GHCommandButtonItem("Genesis", AppResourceName + ".Assets.UI.genesis.png", GHUtils.Meta((int)'m'));
                    _moreBtnMatrix[0, 3, 0] = new GHCommandButtonItem("Levelport", AppResourceName + ".Assets.UI.levelport.png", GHUtils.Ctrl((int)'v'));

                    _moreBtnMatrix[0, 0, 1] = new GHCommandButtonItem("Identify", AppResourceName + ".Assets.UI.identify.png", GHUtils.Ctrl((int)'i'));
                    _moreBtnMatrix[0, 1, 1] = new GHCommandButtonItem("Teleport", AppResourceName + ".Assets.UI.teleport.png", GHUtils.Ctrl((int)'t'));
                    _moreBtnMatrix[0, 2, 1] = new GHCommandButtonItem("Level Change", AppResourceName + ".Assets.UI.levelchange.png", GHUtils.Meta(0));
                    _moreBtnMatrix[0, 3, 1] = new GHCommandButtonItem("Polymorph Self", AppResourceName + ".Assets.UI.polymorph.png", GHUtils.Meta(1));

                    _moreBtnMatrix[0, 2, 5] = new GHCommandButtonItem("Extended", AppResourceName + ".Assets.UI.extended.png", (int)'#');
                    _moreBtnMatrix[0, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    _moreBtnMatrix[1, 0, 0] = new GHCommandButtonItem("You", AppResourceName + ".Assets.UI.you.png", (int)'}');
                    _moreBtnMatrix[1, 1, 0] = new GHCommandButtonItem("Skills", AppResourceName + ".Assets.UI.skill.png", (int)'S');
                    _moreBtnMatrix[1, 2, 0] = new GHCommandButtonItem("Engrave", AppResourceName + ".Assets.UI.engrave.png", (int)'E');
                    _moreBtnMatrix[1, 3, 0] = new GHCommandButtonItem("2-Weapon", AppResourceName + ".Assets.UI.twoweap.png", GHUtils.Ctrl((int)'x'));

                    _moreBtnMatrix[1, 0, 1] = new GHCommandButtonItem("Wield", AppResourceName + ".Assets.UI.wield.png", (int)'w');
                    _moreBtnMatrix[1, 1, 1] = new GHCommandButtonItem("Unwield", AppResourceName + ".Assets.UI.unwield.png", GHUtils.Meta(5));
                    _moreBtnMatrix[1, 2, 1] = new GHCommandButtonItem("Drop Items", AppResourceName + ".Assets.UI.dropmany.png", (int)'%');
                    _moreBtnMatrix[1, 3, 1] = new GHCommandButtonItem("Drop Types", AppResourceName + ".Assets.UI.droptypes.png", (int)'D');

                    _moreBtnMatrix[1, 0, 2] = new GHCommandButtonItem("Wait", AppResourceName + ".Assets.UI.wait.png", (int)'.');
                    _moreBtnMatrix[1, 1, 2] = new GHCommandButtonItem("Throw", AppResourceName + ".Assets.UI.throw.png", (int)'t');
                    _moreBtnMatrix[1, 2, 2] = new GHCommandButtonItem("Zap", AppResourceName + ".Assets.UI.zap.png", (int)'z');
                    _moreBtnMatrix[1, 3, 2] = new GHCommandButtonItem("Fire", AppResourceName + ".Assets.UI.fire.png", (int)'f');

                    _moreBtnMatrix[1, 0, 3] = new GHCommandButtonItem("Eat", AppResourceName + ".Assets.UI.eat.png", (int)'e');
                    _moreBtnMatrix[1, 1, 3] = new GHCommandButtonItem("Drink", AppResourceName + ".Assets.UI.quaff.png", (int)'q');
                    _moreBtnMatrix[1, 2, 3] = new GHCommandButtonItem("Read", AppResourceName + ".Assets.UI.read.png", (int)'r');
                    _moreBtnMatrix[1, 3, 3] = new GHCommandButtonItem("Apply", AppResourceName + ".Assets.UI.apply.png", (int)'a');

                    //_moreBtnMatrix[1, 0, 4] = new GHCommandButtonItem("View Spell", AppResourceName + ".Assets.UI.viewspell.png", GHUtils.Meta((int)'z'));
                    _moreBtnMatrix[1, 0, 4] = new GHCommandButtonItem("Mix", AppResourceName + ".Assets.UI.mix.png", (int)'X');
                    _moreBtnMatrix[1, 1, 4] = new GHCommandButtonItem("Pray", AppResourceName + ".Assets.UI.pray.png", GHUtils.Meta((int)'p'));
                    _moreBtnMatrix[1, 2, 4] = new GHCommandButtonItem("Yell", AppResourceName + ".Assets.UI.yell.png", GHUtils.Meta((int)'y'));
                    _moreBtnMatrix[1, 3, 4] = new GHCommandButtonItem("Chat", AppResourceName + ".Assets.UI.chat.png", (int)'C');

                    _moreBtnMatrix[1, 0, 5] = new GHCommandButtonItem("Count", AppResourceName + ".Assets.UI.count.png", -105);
                    _moreBtnMatrix[1, 1, 5] = new GHCommandButtonItem("Search 20", AppResourceName + ".Assets.UI.search20.png", -102);
                    _moreBtnMatrix[1, 2, 5] = new GHCommandButtonItem("Rest", AppResourceName + ".Assets.UI.rest.png", -103);
                    _moreBtnMatrix[1, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    _moreBtnMatrix[2, 0, 0] = new GHCommandButtonItem("Wear Many", AppResourceName + ".Assets.UI.wearmany.png", GHUtils.Meta((int)'w'));
                    _moreBtnMatrix[2, 1, 0] = new GHCommandButtonItem("Take Off Many", AppResourceName + ".Assets.UI.takeoffmany.png", GHUtils.Meta((int)'t'));
                    _moreBtnMatrix[2, 2, 0] = new GHCommandButtonItem("Travel", AppResourceName + ".Assets.UI.travel.png", (int)'_');
                    _moreBtnMatrix[2, 3, 0] = new GHCommandButtonItem("Autostash", AppResourceName + ".Assets.UI.autostash.png", GHUtils.Meta(15));

                    _moreBtnMatrix[2, 0, 1] = new GHCommandButtonItem("Pick-axe", AppResourceName + ".Assets.UI.pickaxe.png", GHUtils.Meta((int)'X'));
                    _moreBtnMatrix[2, 1, 1] = new GHCommandButtonItem("Engrave Quick", AppResourceName + ".Assets.UI.engravequick.png", GHUtils.Meta('E'));
                    _moreBtnMatrix[2, 2, 1] = new GHCommandButtonItem("Cast Quick", AppResourceName + ".Assets.UI.quickcast.png", GHUtils.Meta(26));
                    _moreBtnMatrix[2, 3, 1] = new GHCommandButtonItem("Zap Quick", AppResourceName + ".Assets.UI.zapquick.png", GHUtils.Meta(27));

                    //_moreBtnMatrix[2, 0, 2] = new GHCommandButtonItem("Ride", AppResourceName + ".Assets.UI.ride.png", GHUtils.Meta((int)'R'));
                    _moreBtnMatrix[2, 0, 2] = new GHCommandButtonItem("Examine", AppResourceName + ".Assets.UI.examine.png", GHUtils.Meta((int)'x'));
                    _moreBtnMatrix[2, 1, 2] = new GHCommandButtonItem("Untrap", AppResourceName + ".Assets.UI.untrap.png", GHUtils.Meta((int)'u'));
                    _moreBtnMatrix[2, 2, 2] = new GHCommandButtonItem("Dig", AppResourceName + ".Assets.UI.dig.png", GHUtils.Ctrl((int)'g'));
                    _moreBtnMatrix[2, 3, 2] = new GHCommandButtonItem("Handedness", AppResourceName + ".Assets.UI.handedness.png", GHUtils.Meta((int)'h'));

                    //_moreBtnMatrix[2, 0, 3] = new GHCommandButtonItem("Light", AppResourceName + ".Assets.UI.light.png", GHUtils.Meta((int)'I'));
                    _moreBtnMatrix[2, 0, 3] = new GHCommandButtonItem("Fight", AppResourceName + ".Assets.UI.fight.png", (int)'F');
                    _moreBtnMatrix[2, 1, 3] = new GHCommandButtonItem("Loot", AppResourceName + ".Assets.UI.loot.png", GHUtils.Meta((int)'l'));
                    _moreBtnMatrix[2, 2, 3] = new GHCommandButtonItem("Open", AppResourceName + ".Assets.UI.open.png", (int)'o');
                    _moreBtnMatrix[2, 3, 3] = new GHCommandButtonItem("Close", AppResourceName + ".Assets.UI.close.png", (int)'c');

                    _moreBtnMatrix[2, 0, 4] = new GHCommandButtonItem("Teleport", AppResourceName + ".Assets.UI.teleport.png", GHUtils.Ctrl((int)'t'));
                    _moreBtnMatrix[2, 1, 4] = new GHCommandButtonItem("Monster", AppResourceName + ".Assets.UI.monster.png", GHUtils.Meta('M'));
                    _moreBtnMatrix[2, 2, 4] = new GHCommandButtonItem("Invoke", AppResourceName + ".Assets.UI.invoke.png", GHUtils.Meta('i'));
                    _moreBtnMatrix[2, 3, 4] = new GHCommandButtonItem("Jump", AppResourceName + ".Assets.UI.jump.png", GHUtils.Meta((int)'j'));

                    _moreBtnMatrix[2, 0, 5] = new GHCommandButtonItem("Name", AppResourceName + ".Assets.UI.name.png", GHUtils.Meta((int)'N'));
                    _moreBtnMatrix[2, 1, 5] = new GHCommandButtonItem("Look Here", AppResourceName + ".Assets.UI.lookhere.png", (int)':');
                    _moreBtnMatrix[2, 2, 5] = new GHCommandButtonItem("Extended", AppResourceName + ".Assets.UI.extended.png", (int)'#');
                    _moreBtnMatrix[2, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    List<SelectableShortcutButton> buttonsToAllocate = GetSimpleShortcutButtonsToAllocate();
                    List<SelectableShortcutButton> buttonsOnBar = GetSimpleBarButtons();
                    foreach (SelectableShortcutButton button in buttonsToAllocate)
                    {
                        bool foundloc = false;
                        for (int p = 1; p <= 2; p++)
                        {
                            for (int i = 0; i < GHConstants.MoreButtonsPerRow; i++)
                            {
                                for (int j = 0; j < GHConstants.MoreButtonsPerColumn; j++)
                                {
                                    for (int bidx = 0; bidx < buttonsOnBar.Count; bidx++)
                                    {
                                        if (_moreBtnMatrix[p, i, j] != null && _moreBtnMatrix[p, i, j].GHCommand == buttonsOnBar[bidx].GHCommand)
                                        {
                                            foundloc = true;
                                            _moreBtnMatrix[p, i, j] = new GHCommandButtonItem(button.Label, button.ImageSourcePath, button.GHCommand);
                                            //_moreBtnMatrix[p, i, j].Text = button.Label;
                                            //_moreBtnMatrix[p, i, j].ImageSourcePath = button.ImageSourcePath;
                                            //_moreBtnMatrix[p, i, j].Command = button.GetCommand();
                                            break;
                                        }
                                    }
                                    if (foundloc)
                                        break;
                                }
                                if (foundloc)
                                    break;
                            }
                            if (foundloc)
                                break;
                        }
                        if (!foundloc)
                            break; /* No spaces found */
                    }
                }
                else
                {
                    _moreBtnMatrix[0, 0, 0] = new GHCommandButtonItem("Wish", AppResourceName + ".Assets.UI.wish.png", GHUtils.Ctrl((int)'w'));
                    _moreBtnMatrix[0, 1, 0] = new GHCommandButtonItem("Reveal", AppResourceName + ".Assets.UI.reveal.png", GHUtils.Ctrl((int)'f'));
                    _moreBtnMatrix[0, 2, 0] = new GHCommandButtonItem("Genesis", AppResourceName + ".Assets.UI.genesis.png", GHUtils.Meta((int)'m'));
                    _moreBtnMatrix[0, 3, 0] = new GHCommandButtonItem("Levelport", AppResourceName + ".Assets.UI.levelport.png", GHUtils.Ctrl((int)'v'));

                    _moreBtnMatrix[0, 0, 1] = new GHCommandButtonItem("Identify", AppResourceName + ".Assets.UI.identify.png", GHUtils.Ctrl((int)'i'));
                    _moreBtnMatrix[0, 1, 1] = new GHCommandButtonItem("Teleport", AppResourceName + ".Assets.UI.teleport.png", GHUtils.Ctrl((int)'t'));
                    _moreBtnMatrix[0, 2, 1] = new GHCommandButtonItem("Level Change", AppResourceName + ".Assets.UI.levelchange.png", GHUtils.Meta(0));
                    _moreBtnMatrix[0, 3, 1] = new GHCommandButtonItem("Polymorph Self", AppResourceName + ".Assets.UI.polymorph.png", GHUtils.Meta(1));

                    _moreBtnMatrix[0, 2, 5] = new GHCommandButtonItem("Extended", AppResourceName + ".Assets.UI.extended.png", (int)'#');
                    _moreBtnMatrix[0, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    _moreBtnMatrix[1, 0, 0] = new GHCommandButtonItem("You", AppResourceName + ".Assets.UI.you.png", (int)'}');
                    _moreBtnMatrix[1, 1, 0] = new GHCommandButtonItem("Skills", AppResourceName + ".Assets.UI.skill.png", (int)'S');
                    _moreBtnMatrix[1, 2, 0] = new GHCommandButtonItem("Overview", AppResourceName + ".Assets.UI.overview.png", GHUtils.Ctrl((int)'o'));
                    _moreBtnMatrix[1, 3, 0] = new GHCommandButtonItem("Goals", AppResourceName + ".Assets.UI.conduct.png", GHUtils.Meta(3));

                    _moreBtnMatrix[1, 0, 1] = new GHCommandButtonItem("View Spell", AppResourceName + ".Assets.UI.viewspell.png", GHUtils.Meta((int)'z'));
                    _moreBtnMatrix[1, 1, 1] = new GHCommandButtonItem("Mix", AppResourceName + ".Assets.UI.mix.png", (int)'X');
                    _moreBtnMatrix[1, 2, 1] = new GHCommandButtonItem("Travel", AppResourceName + ".Assets.UI.travel.png", (int)'_');
                    _moreBtnMatrix[1, 3, 1] = new GHCommandButtonItem("2-Weapon", AppResourceName + ".Assets.UI.twoweap.png", GHUtils.Ctrl((int)'x'));

                    _moreBtnMatrix[1, 0, 2] = new GHCommandButtonItem("Examine", AppResourceName + ".Assets.UI.examine.png", GHUtils.Meta((int)'x'));
                    _moreBtnMatrix[1, 1, 2] = new GHCommandButtonItem("Engrave", AppResourceName + ".Assets.UI.engrave.png", (int)'E');
                    _moreBtnMatrix[1, 2, 2] = new GHCommandButtonItem("Ride", AppResourceName + ".Assets.UI.ride.png", GHUtils.Meta((int)'R'));
                    _moreBtnMatrix[1, 3, 2] = new GHCommandButtonItem("Wield", AppResourceName + ".Assets.UI.wield.png", (int)'w');

                    _moreBtnMatrix[1, 0, 3] = new GHCommandButtonItem("Eat", AppResourceName + ".Assets.UI.eat.png", (int)'e');
                    _moreBtnMatrix[1, 1, 3] = new GHCommandButtonItem("Drink", AppResourceName + ".Assets.UI.quaff.png", (int)'q');
                    _moreBtnMatrix[1, 2, 3] = new GHCommandButtonItem("Read", AppResourceName + ".Assets.UI.read.png", (int)'r');
                    _moreBtnMatrix[1, 3, 3] = new GHCommandButtonItem("Drop Types", AppResourceName + ".Assets.UI.droptypes.png", (int)'D');

                    _moreBtnMatrix[1, 0, 4] = new GHCommandButtonItem("Untrap", AppResourceName + ".Assets.UI.untrap.png", GHUtils.Meta((int)'u'));
                    _moreBtnMatrix[1, 1, 4] = new GHCommandButtonItem("Handedness", AppResourceName + ".Assets.UI.handedness.png", GHUtils.Meta((int)'h'));
                    _moreBtnMatrix[1, 2, 4] = new GHCommandButtonItem("Yell", AppResourceName + ".Assets.UI.yell.png", GHUtils.Meta((int)'y'));
                    _moreBtnMatrix[1, 3, 4] = new GHCommandButtonItem("Pray", AppResourceName + ".Assets.UI.pray.png", GHUtils.Meta((int)'p'));

                    _moreBtnMatrix[1, 0, 5] = new GHCommandButtonItem("Count", AppResourceName + ".Assets.UI.count.png", -105);
                    _moreBtnMatrix[1, 1, 5] = new GHCommandButtonItem("Search 20", AppResourceName + ".Assets.UI.search20.png", -102);
                    _moreBtnMatrix[1, 2, 5] = new GHCommandButtonItem("Rest", AppResourceName + ".Assets.UI.rest.png", -103);
                    _moreBtnMatrix[1, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    _moreBtnMatrix[2, 0, 0] = new GHCommandButtonItem("Attributes", AppResourceName + ".Assets.UI.attributes.png", GHUtils.Meta(2));
                    _moreBtnMatrix[2, 1, 0] = new GHCommandButtonItem("Discoveries", AppResourceName + ".Assets.UI.discoveries.png", (int)'\\');
                    _moreBtnMatrix[2, 2, 0] = new GHCommandButtonItem("Killed", AppResourceName + ".Assets.UI.killed.png", GHUtils.Meta((int)'k'));
                    _moreBtnMatrix[2, 3, 0] = new GHCommandButtonItem("Genocided", AppResourceName + ".Assets.UI.genocided.png", GHUtils.Meta((int)'g'));

                    _moreBtnMatrix[2, 0, 1] = new GHCommandButtonItem("Wear", AppResourceName + ".Assets.UI.wear.png", (int)'W');
                    _moreBtnMatrix[2, 1, 1] = new GHCommandButtonItem("Put On", AppResourceName + ".Assets.UI.puton.png", (int)'P');
                    _moreBtnMatrix[2, 2, 1] = new GHCommandButtonItem("Wear Many", AppResourceName + ".Assets.UI.wearmany.png", GHUtils.Meta((int)'w'));
                    _moreBtnMatrix[2, 3, 1] = new GHCommandButtonItem("Quiver", AppResourceName + ".Assets.UI.quiver.png", (int)'Q');

                    _moreBtnMatrix[2, 0, 2] = new GHCommandButtonItem("Take Off", AppResourceName + ".Assets.UI.takeoff.png", (int)'T');
                    _moreBtnMatrix[2, 1, 2] = new GHCommandButtonItem("Remove", AppResourceName + ".Assets.UI.remove.png", (int)'R');
                    _moreBtnMatrix[2, 2, 2] = new GHCommandButtonItem("Take Off Many", AppResourceName + ".Assets.UI.takeoffmany.png", GHUtils.Meta((int)'t'));
                    _moreBtnMatrix[2, 3, 2] = new GHCommandButtonItem("Unwield", AppResourceName + ".Assets.UI.unwield.png", GHUtils.Meta(5));

                    _moreBtnMatrix[2, 0, 3] = new GHCommandButtonItem("Light", AppResourceName + ".Assets.UI.light.png", GHUtils.Meta((int)'I'));
                    _moreBtnMatrix[2, 1, 3] = new GHCommandButtonItem("Loot", AppResourceName + ".Assets.UI.loot.png", GHUtils.Meta((int)'l'));
                    _moreBtnMatrix[2, 2, 3] = new GHCommandButtonItem("Dig", AppResourceName + ".Assets.UI.dig.png", GHUtils.Ctrl((int)'g'));
                    _moreBtnMatrix[2, 3, 3] = new GHCommandButtonItem("Jump", AppResourceName + ".Assets.UI.jump.png", GHUtils.Meta((int)'j'));

                    _moreBtnMatrix[2, 0, 4] = new GHCommandButtonItem("Tip", AppResourceName + ".Assets.UI.tip.png", GHUtils.Meta((int)'T'));
                    _moreBtnMatrix[2, 1, 4] = new GHCommandButtonItem("Invoke", AppResourceName + ".Assets.UI.invoke.png", GHUtils.Meta((int)'i'));
                    _moreBtnMatrix[2, 2, 4] = new GHCommandButtonItem("Rub", AppResourceName + ".Assets.UI.rub.png", GHUtils.Meta((int)'r'));
                    _moreBtnMatrix[2, 3, 4] = new GHCommandButtonItem("Fight", AppResourceName + ".Assets.UI.fight.png", (int)'F');

                    _moreBtnMatrix[2, 0, 5] = new GHCommandButtonItem("Name", AppResourceName + ".Assets.UI.name.png", GHUtils.Meta((int)'N'));
                    _moreBtnMatrix[2, 1, 5] = new GHCommandButtonItem("What Is", AppResourceName + ".Assets.UI.whatis.png", (int)'/');
                    _moreBtnMatrix[2, 2, 5] = new GHCommandButtonItem("Look Far", AppResourceName + ".Assets.UI.lookfar.png", (int)'\'');
                    _moreBtnMatrix[2, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);

                    _moreBtnMatrix[3, 0, 0] = new GHCommandButtonItem("Look Here", AppResourceName + ".Assets.UI.lookhere.png", (int)':');
                    _moreBtnMatrix[3, 1, 0] = new GHCommandButtonItem("Sit", AppResourceName + ".Assets.UI.sit.png", GHUtils.Ctrl((int)'s'));
                    _moreBtnMatrix[3, 2, 0] = new GHCommandButtonItem("Pay", AppResourceName + ".Assets.UI.pay.png", (int)'p');
                    _moreBtnMatrix[3, 3, 0] = new GHCommandButtonItem("Autostash", AppResourceName + ".Assets.UI.autostash.png", GHUtils.Meta(15));

                    _moreBtnMatrix[3, 0, 1] = new GHCommandButtonItem("Wipe", AppResourceName + ".Assets.UI.wipe.png", GHUtils.Meta((int)'e'));
                    _moreBtnMatrix[3, 1, 1] = new GHCommandButtonItem("Dip", AppResourceName + ".Assets.UI.dip.png", GHUtils.Meta((int)'d'));
                    _moreBtnMatrix[3, 2, 1] = new GHCommandButtonItem("Offer", AppResourceName + ".Assets.UI.offer.png", GHUtils.Meta((int)'o'));
                    _moreBtnMatrix[3, 3, 1] = new GHCommandButtonItem("Autopickup", AppResourceName + ".Assets.UI.autopickup.png", (int)'@');

                    _moreBtnMatrix[3, 0, 2] = new GHCommandButtonItem("Go Down", AppResourceName + ".Assets.UI.stairs-down.png", (int)'>');
                    _moreBtnMatrix[3, 1, 2] = new GHCommandButtonItem("Go Up", AppResourceName + ".Assets.UI.stairs-up.png", (int)'<');
                    _moreBtnMatrix[3, 2, 2] = new GHCommandButtonItem("Open", AppResourceName + ".Assets.UI.open.png", (int)'o');
                    _moreBtnMatrix[3, 3, 2] = new GHCommandButtonItem("Close", AppResourceName + ".Assets.UI.close.png", (int)'c');

                    _moreBtnMatrix[3, 0, 3] = new GHCommandButtonItem("Break", AppResourceName + ".Assets.UI.break.png", GHUtils.Meta((int)'B'));
                    _moreBtnMatrix[3, 1, 3] = new GHCommandButtonItem("Force Lock", AppResourceName + ".Assets.UI.forcelock.png", GHUtils.Meta((int)'f'));
                    _moreBtnMatrix[3, 2, 3] = new GHCommandButtonItem("Teleport", AppResourceName + ".Assets.UI.teleport.png", GHUtils.Ctrl((int)'t'));
                    _moreBtnMatrix[3, 3, 3] = new GHCommandButtonItem("Monster", AppResourceName + ".Assets.UI.monster.png", GHUtils.Meta((int)'M'));

                    _moreBtnMatrix[3, 0, 4] = new GHCommandButtonItem("Engrave Quick", AppResourceName + ".Assets.UI.engravequick.png", GHUtils.Meta((int)'E'));
                    _moreBtnMatrix[3, 1, 4] = new GHCommandButtonItem("Quick Spell", AppResourceName + ".Assets.UI.quickset.png", GHUtils.Meta(4));
                    _moreBtnMatrix[3, 2, 4] = new GHCommandButtonItem("Cast Quick", AppResourceName + ".Assets.UI.quickcast.png", GHUtils.Meta(26));
                    _moreBtnMatrix[3, 3, 4] = new GHCommandButtonItem("Zap Quick", AppResourceName + ".Assets.UI.zapquick.png", GHUtils.Meta(27));

                    //_moreBtnMatrix[3, 0, 5] = new GHCommandButtonItem("Help", AppResourceName + ".Assets.UI.help.png", (int)'?');
                    //_moreBtnMatrix[3, 1, 5] = new GHCommandButtonItem("Commands", AppResourceName + ".Assets.UI.commands.png", GHUtils.Meta((int)'c'));
                    //_moreBtnMatrix[3, 1, 5] = new GHCommandButtonItem("Spells", AppResourceName + ".Assets.UI.spells.png", (int)'+');
                    _moreBtnMatrix[3, 0, 5] = new GHCommandButtonItem("Polearm", AppResourceName + ".Assets.UI.polearm.png", GHUtils.Meta((int)'P'));
                    _moreBtnMatrix[3, 1, 5] = new GHCommandButtonItem("Pick-axe", AppResourceName + ".Assets.UI.pickaxe.png", GHUtils.Meta((int)'X'));
                    _moreBtnMatrix[3, 2, 5] = new GHCommandButtonItem("Extended", AppResourceName + ".Assets.UI.extended.png", (int)'#');
                    _moreBtnMatrix[3, 3, 5] = new GHCommandButtonItem("Back to Game", AppResourceName + ".Assets.UI.more.png", -101);
                    
                    List<SelectableShortcutButton> buttonsToAllocate = GetFullShortcutButtonsToAllocate();
                    List<SelectableShortcutButton> buttonsOnBar = GetFullBarButtons();
                    foreach (SelectableShortcutButton button in buttonsToAllocate)
                    {
                        bool foundloc = false;
                        for (int p = 1; p <= 3; p++)
                        {
                            for (int i = 0; i < GHConstants.MoreButtonsPerRow; i++)
                            {
                                for (int j = 0; j < GHConstants.MoreButtonsPerColumn; j++)
                                {
                                    for (int bidx = 0; bidx < buttonsOnBar.Count; bidx++)
                                    {
                                        if (_moreBtnMatrix[p, i, j] != null && _moreBtnMatrix[p, i, j].GHCommand == buttonsOnBar[bidx].GHCommand)
                                        {
                                            foundloc = true;
                                            _moreBtnMatrix[p, i, j] = new GHCommandButtonItem(button.Label, button.ImageSourcePath, button.GHCommand);
                                            //_moreBtnMatrix[p, i, j].Text = button.Label;
                                            //_moreBtnMatrix[p, i, j].ImageSourcePath = button.ImageSourcePath;
                                            //_moreBtnMatrix[p, i, j].Command = button.GetCommand();
                                            break;
                                        }
                                    }
                                    if (foundloc)
                                        break;
                                }
                                if (foundloc)
                                    break;
                            }
                            if (foundloc)
                                break;
                        }
                        if (!foundloc)
                            break; /* No spaces found */
                    }
                }

                int buttonCount = 0;
                int wizModeCount = 0;
                _moreBtnList.Clear();
                GHCommandButtonItem lastReturnBtn = null;
                SKImage lastReturnBitmap = null;
                GHCommandButtonItem lastExtendedBtn = null;
                SKImage lastExtendedBitmap = null;
                GHCommandButtonItem lastSearchBtn = null;
                SKImage lastSearchBitmap = null;
                GHCommandButtonItem lastRestBtn = null;
                SKImage lastRestBitmap = null;
                for (int k = 0; k < GHConstants.MoreButtonPages; k++)
                {
                    for (int i = 0; i < GHConstants.MoreButtonsPerRow; i++)
                    {
                        for (int j = 0; j < GHConstants.MoreButtonsPerColumn; j++)
                        {
                            if (_moreBtnMatrix[k, i, j] != null && !string.IsNullOrEmpty(_moreBtnMatrix[k, i, j].ImageSourcePath))
                            {
                                try
                                {
                                    _moreBtnBitmaps[k, i, j] = GetCachedImageSourceBitmap("resource://" + _moreBtnMatrix[k, i, j].ImageSourcePath, true);
                                    if (_moreBtnMatrix[k, i, j].GHCommand == -101)
                                    {
                                        lastReturnBtn = _moreBtnMatrix[k, i, j];
                                        lastReturnBitmap = _moreBtnBitmaps[k, i, j];
                                    }
                                    else if (_moreBtnMatrix[k, i, j].GHCommand == (int)'#')
                                    {
                                        lastExtendedBtn = _moreBtnMatrix[k, i, j];
                                        lastExtendedBitmap = _moreBtnBitmaps[k, i, j];
                                    }
                                    else if (_moreBtnMatrix[k, i, j].GHCommand == -102)
                                    {
                                        lastSearchBtn = _moreBtnMatrix[k, i, j];
                                        lastSearchBitmap = _moreBtnBitmaps[k, i, j];
                                    }
                                    else if (_moreBtnMatrix[k, i, j].GHCommand == -103)
                                    {
                                        lastRestBtn = _moreBtnMatrix[k, i, j];
                                        lastRestBitmap = _moreBtnBitmaps[k, i, j];
                                    }
                                    else
                                    {
                                        buttonCount++;
                                        if (k == 0)
                                            wizModeCount++;
                                        _moreBtnList.Add(new GHCommandButtonRect(_moreBtnMatrix[k, i, j], _moreBtnBitmaps[k, i, j], k == 0));
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine(ex.Message);
                                }
                            }
                        }
                    }
                }
                _moreBtnList.Sort((a, b) =>
                {
                    if (a.CommandButtonItem == null || a.CommandButtonItem.Text == null)
                        return -1;
                    if (b.CommandButtonItem == null || b.CommandButtonItem.Text == null)
                        return 1;
                    return a.CommandButtonItem.Text.CompareTo(b.CommandButtonItem.Text);
                });
                /* Remove duplicates */
                for (int i = _moreBtnList.Count - 1; i >= 1; i--)
                {
                    var btn1 = _moreBtnList[i].CommandButtonItem;
                    var btn2 = _moreBtnList[i - 1].CommandButtonItem;
                    if (btn1 != null && btn2 != null && btn1.GHCommand != 0 && btn1.GHCommand == btn2.GHCommand)
                    {
                        bool isWizBtn = _moreBtnList[i].IsWizardModeCommand;
                        _moreBtnList.RemoveAt(i);
                        buttonCount--;
                        if (isWizBtn)
                            wizModeCount--;
                    }
                }
                if (lastRestBtn != null && lastRestBitmap != null)
                {
                    buttonCount++;
                    _moreBtnList.Add((new GHCommandButtonRect(lastRestBtn, lastRestBitmap, false)));
                }
                if (lastSearchBtn != null && lastSearchBitmap != null)
                {
                    buttonCount++;
                    _moreBtnList.Add((new GHCommandButtonRect(lastSearchBtn, lastSearchBitmap, false)));
                }
                if (lastExtendedBtn != null && lastExtendedBitmap != null)
                {
                    buttonCount++;
                    _moreBtnList.Add((new GHCommandButtonRect(lastExtendedBtn, lastExtendedBitmap, false)));
                }
                if (lastReturnBtn != null && lastReturnBitmap != null)
                {
                    buttonCount++;
                    _moreBtnList.Add((new GHCommandButtonRect(lastReturnBtn, lastReturnBitmap, false)));
                }
                MoreButtonCount = buttonCount;
                WizButtonCount = wizModeCount;
            }
        }

        public static void InitializeArrowButtons()
        {
            _arrowBitmap[0] = LoadEmbeddedUIBitmap("arrow_left.png");
            _arrowBitmap[1] = LoadEmbeddedUIBitmap("arrow_up.png");
            _arrowBitmap[2] = LoadEmbeddedUIBitmap("arrow_right.png");
            _arrowBitmap[3] = LoadEmbeddedUIBitmap("arrow_down.png");
            _arrowBitmap[4] = LoadEmbeddedUIBitmap("arrow_upleft.png");
            _arrowBitmap[5] = LoadEmbeddedUIBitmap("no.png");
            _arrowBitmap[6] = LoadEmbeddedUIBitmap("arrow_upright.png");
            _arrowBitmap[7] = LoadEmbeddedUIBitmap("arrow_downright.png");
            _arrowBitmap[8] = LoadEmbeddedUIBitmap("arrow_downleft.png");
        }

        public static void InitializeUIBitmaps()
        {
            _orbBorderBitmap = LoadEmbeddedUIBitmap("orb_border.png");
            _orbFillBitmap = LoadEmbeddedUIBitmap("orb_fill.png");

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White.WithAlpha(204);

                var redbitmap = new SKBitmap(_orbFillBitmap.Width, _orbFillBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            -1.0f, 0,     0,    0, 255f,
                            0,     1.0f,  0,    0, 0,
                            0,     0,     1.0f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_orbFillBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _orbFillBitmapRed = SKImage.FromBitmap(redbitmap);

                var bluebitmap = new SKBitmap(_orbFillBitmap.Width, _orbFillBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var bluecanvas = new SKCanvas(bluebitmap))
                {
                    bluecanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,      0,    0,   0,
                            0,     1.0f,   0,    0,   0,
                            0,     0,     -1.0f, 0,   255f,
                            0,     0,     0,     1,   0
                        });

                    bluecanvas.DrawImage(_orbFillBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                bluebitmap.SetImmutable();
                _orbFillBitmapBlue = SKImage.FromBitmap(bluebitmap);
            }

            _orbGlassBitmap = LoadEmbeddedUIBitmap("orb_glass.png");
            _batteryFrameBitmap = LoadEmbeddedUIBitmap("battery-frame.png");
            _diskBitmap = LoadEmbeddedUIBitmap("disk.png");
            _fpsBitmap = LoadEmbeddedUIBitmap("fps.png");
            _memoryBitmap = LoadEmbeddedUIBitmap("memory.png");
            _zoomBitmap = LoadEmbeddedUIBitmap("zoom.png");

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var redbitmap = new SKBitmap(_batteryFrameBitmap.Width, _batteryFrameBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     0.0f,  0,    0, 0,
                            0,     0,     0.0f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_batteryFrameBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _batteryRedFrameBitmap = SKImage.FromBitmap(redbitmap);
            }

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var redbitmap = new SKBitmap(_diskBitmap.Width, _diskBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var redcanvas = new SKCanvas(redbitmap))
                {
                    redcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     0.25f,  0,    0, 0,
                            0,     0,     0.25f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    redcanvas.DrawImage(_diskBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                redbitmap.SetImmutable();
                _diskRedBitmap = SKImage.FromBitmap(redbitmap);
            }

            using (SKPaint bmpPaint = new SKPaint())
            {
                bmpPaint.Color = SKColors.White;
                var yellowbitmap = new SKBitmap(_diskBitmap.Width, _diskBitmap.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
                using (var yellowcanvas = new SKCanvas(yellowbitmap))
                {
                    yellowcanvas.Clear(SKColors.Transparent);
                    bmpPaint.ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
                        {
                            1.0f,  0,     0,    0, 0,
                            0,     1.0f,  0,    0, 0,
                            0,     0,     0.25f, 0, 0,
                            0,     0,     0,    1, 0
                        });
                    yellowcanvas.DrawImage(_diskBitmap, 0, 0
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    , bmpPaint);
                }
                yellowbitmap.SetImmutable();
                _diskYellowBitmap = SKImage.FromBitmap(yellowbitmap);
            }

            _statusWizardBitmap = LoadEmbeddedUIBitmap("status-wizard-mode.png");
            _statusCasualBitmap = LoadEmbeddedUIBitmap("status-casual-mode.png");
            _statusCasualBitmap = LoadEmbeddedUIBitmap("status-casual-mode.png");
            _statusCasualClassicBitmap = LoadEmbeddedUIBitmap("status-casual-classic-mode.png");
            _statusModernBitmap = LoadEmbeddedUIBitmap("status-modern-mode.png");

            _statusDifficultyBitmap = LoadEmbeddedUIBitmap("status-difficulty.png");
            _statusDifficultyVeryEasyBitmap = LoadEmbeddedUIBitmap("status-difficulty-very-easy.png");
            _statusDifficultyEasyBitmap = LoadEmbeddedUIBitmap("status-difficulty-easy.png");
            _statusDifficultyAverageBitmap = LoadEmbeddedUIBitmap("status-difficulty-average.png");
            _statusDifficultyHardBitmap = LoadEmbeddedUIBitmap("status-difficulty-hard.png");
            _statusDifficultyExpertBitmap = LoadEmbeddedUIBitmap("status-difficulty-expert.png");
            _statusDifficultyMasterBitmap = LoadEmbeddedUIBitmap("status-difficulty-master.png");
            _statusDifficultyGrandMasterBitmap = LoadEmbeddedUIBitmap("status-difficulty-grand-master.png");

            _statusXPLevelBitmap = LoadEmbeddedUIBitmap("status-xp-level.png");
            _statusHDBitmap = LoadEmbeddedUIBitmap("status-hd.png");
            _statusACBitmap = LoadEmbeddedUIBitmap("status-ac.png");
            _statusMCBitmap = LoadEmbeddedUIBitmap("status-mc.png");
            _statusMoveBitmap = LoadEmbeddedUIBitmap("status-move.png");
            _statusWeaponStyleBitmap = LoadEmbeddedUIBitmap("status-weapon-style.png");
            _statusQuiveredWeaponStyleBitmap = LoadEmbeddedUIBitmap("status-quivered-weapon-style.png");
            _statusEmptyHandedBitmap = LoadEmbeddedUIBitmap("status-empty-handed.png");

            _statusStrBitmap = LoadEmbeddedUIBitmap("status-stats-str.png");
            _statusDexBitmap = LoadEmbeddedUIBitmap("status-stats-dex.png");
            _statusConBitmap = LoadEmbeddedUIBitmap("status-stats-con.png");
            _statusIntBitmap = LoadEmbeddedUIBitmap("status-stats-int.png");
            _statusWisBitmap = LoadEmbeddedUIBitmap("status-stats-wis.png");
            _statusChaBitmap = LoadEmbeddedUIBitmap("status-stats-cha.png");

            _statusAlignmentLawfulBitmap = LoadEmbeddedUIBitmap("status-align-lawful.png");
            _statusAlignmentNeutralBitmap = LoadEmbeddedUIBitmap("status-align-neutral.png");
            _statusAlignmentChaoticBitmap = LoadEmbeddedUIBitmap("status-align-chaotic.png");
            _statusAlignmentUnknownBitmap = LoadEmbeddedUIBitmap("status-align-unknown.png");

            _statusXPPointsBitmap = LoadEmbeddedUIBitmap("status-xp-points.png");
            _statusScoreBitmap = LoadEmbeddedUIBitmap("status-score.png");
            _statusGoldBitmap = LoadEmbeddedUIBitmap("status-gold.png");
            _inventoryBitmap = LoadEmbeddedUIBitmap("inventory.png");
            _statusTurnsBitmap = LoadEmbeddedUIBitmap("status-turns.png");
            _statusDungeonLevelBitmap = LoadEmbeddedUIBitmap("status-dungeon-level.png");
            _statusQuickWandBitmap = LoadEmbeddedUIBitmap("status-quick-wand.png");
            _statusQuickSpellBitmap = LoadEmbeddedUIBitmap("status-quick-spell.png");
            _statusSeparatorBitmap = LoadEmbeddedUIBitmap("status-separator.png");

            _searchBitmap = LoadEmbeddedUIBitmap("search.png");
            _waitBitmap = LoadEmbeddedUIBitmap("wait.png");
            _damageBitmap = LoadEmbeddedUIBitmap("symbol-damage.png");
            _statusSeparatorBitmap = LoadEmbeddedUIBitmap("status-separator.png");
        }

        public static readonly List<SelectableShortcutButton> SelectableShortcutButtons = new List<SelectableShortcutButton>()
        {
            new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png"),
            new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png"),
            new SelectableShortcutButton("Cast Quick Spell", "Cast Quick", (char)26, false, true, 0, AppResourceName + ".Assets.UI.quickcast.png"),
            new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png"),
            new SelectableShortcutButton("Drink Potion", "Drink", 'q', false, false, 0, AppResourceName + ".Assets.UI.quaff.png"),
            new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png"),
            new SelectableShortcutButton("Drop Item Types", "Drop Types", 'D', false, false, 0, AppResourceName + ".Assets.UI.droptypes.png"),
            new SelectableShortcutButton("Eat", "Eat", 'e', false, false, 0, AppResourceName + ".Assets.UI.eat.png"),
            new SelectableShortcutButton("Engrave", "Engrave", 'E', false, false, 0, AppResourceName + ".Assets.UI.engrave.png"),
            new SelectableShortcutButton("Engrave Quick", "Engrave!", 'E', false, true, 0, AppResourceName + ".Assets.UI.engravequick.png"),
            new SelectableShortcutButton("Examine Item", "Examine", 'x', false, true, 0, AppResourceName + ".Assets.UI.examine.png"),
            new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png"),
            new SelectableShortcutButton("Force Fight", "Fight", 'F', false, false, 0, AppResourceName + ".Assets.UI.fight.png"),
            new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png"),
            new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png"),
            new SelectableShortcutButton("Loot", "Loot", 'l', false, true, 0, AppResourceName + ".Assets.UI.loot.png"),
            new SelectableShortcutButton("Monster Ability", "Monster", 'M', false, true, 0, AppResourceName + ".Assets.UI.monster.png"),
            new SelectableShortcutButton("Pick-axe", "Pick-axe", 'X', false, true, 0, AppResourceName + ".Assets.UI.pickaxe.png"),
            new SelectableShortcutButton("Polearm", "Polearm", 'P', false, true, 0, AppResourceName + ".Assets.UI.polearm.png"),
            new SelectableShortcutButton("Pray", "Pray", 'p', false, true, 0, AppResourceName + ".Assets.UI.pray.png"),
            new SelectableShortcutButton("Read", "Read", 'r', false, false, 0, AppResourceName + ".Assets.UI.read.png"),
            new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png"),
            new SelectableShortcutButton("Rest", "Rest", '\0', false, false, -103, AppResourceName + ".Assets.UI.rest.png"),
            new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png"),
            new SelectableShortcutButton("Search 20 Times", "Search 20", '\0', false, false, -102, AppResourceName + ".Assets.UI.search20.png"),
            new SelectableShortcutButton("Set Quick Spell", "Quick Spell", (char)4, false, true, 0, AppResourceName + ".Assets.UI.quickset.png"),
            new SelectableShortcutButton("Spell Effects", "Effects", 'Z', false, true, 0, AppResourceName + ".Assets.UI.effects.png"),
            new SelectableShortcutButton("Swap Handedness", "Handedness", 'h', false, true, 0, AppResourceName + ".Assets.UI.handedness.png"),
            new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png"),
            new SelectableShortcutButton("Teleport", "Teleport", 't', true, false, 0, AppResourceName + ".Assets.UI.teleport.png"),
            new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png"),
            new SelectableShortcutButton("Travel", "Travel", '_', false, false, 0, AppResourceName + ".Assets.UI.travel.png"),
            new SelectableShortcutButton("Two-Weapon Fighting", "2-Weapon", 'x', true, false, 0, AppResourceName + ".Assets.UI.twoweap.png"),
            new SelectableShortcutButton("Untrap", "Untrap", 'u', false, true, 0, AppResourceName + ".Assets.UI.untrap.png"),
            new SelectableShortcutButton("Unwield Weapon", "Unwield", '\0', false, false, GHUtils.Meta(5), AppResourceName + ".Assets.UI.unwield.png"),
            new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png"),
            new SelectableShortcutButton("Wield Weapon", "Wield", 'w', false, false, 0, AppResourceName + ".Assets.UI.wield.png"),
            new SelectableShortcutButton("Yell for Companions", "Yell", 'y', false, true, 0, AppResourceName + ".Assets.UI.yell.png"),
            new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png"),
            new SelectableShortcutButton("Zap Quick Wand", "Zap Quick", (char)27, false, true, 0, AppResourceName + ".Assets.UI.zapquick.png"),
        };

        /* What a command does, in a radial's hub: keyed by the unmapped GHCommand of the shortcut buttons and the More
           list; wizard-mode commands, Back to Game and Count have none */
        private static readonly Dictionary<int, string> _commandDescriptions = new Dictionary<int, string>()
        {
            { '#', "Type the name of any command" },
            { '%', "Choose several items and drop them" },
            { '.', "Wait for one turn, doing nothing" },
            { '<', "Climb up the stairs or ladder here" },
            { '>', "Go down the stairs or ladder here" },
            { '?', "Read help on the game and its commands" },
            { '@', "Turn automatic pickup on or off" },
            { '\'', "Point at a map symbol and see what it is" },
            { '/', "Point at something and see what it is" },
            { ':', "See what is on the floor here" },
            { '\\', "List the item types you have identified" },
            { '_', "Travel to a place you choose on the map" },
            { '}', "Describe your character" },
            { '+', "List your spells and their details" },
            { 'C', "Talk to or interact with someone nearby" },
            { 'D', "Drop all items of the types you choose" },
            { 'E', "Write in the dust or engrave on the floor" },
            { 'F', "Attack in a direction, even if nothing is seen" },
            { 'P', "Put on a ring, an amulet or another accessory" },
            { 'Q', "Choose the ammunition that Fire uses" },
            { 'R', "Remove a ring, an amulet or another accessory" },
            { 'S', "View your skills and advance them" },
            { 'T', "Take off one piece of armor" },
            { 'W', "Wear a piece of armor" },
            { 'X', "Prepare a spell from material components" },
            { 'Z', "Choose a spell from your spell list and cast it" },
            { 'a', "Use a tool or another item" },
            { 'c', "Close a door" },
            { 'e', "Eat something" },
            { 'f', "Shoot or throw what is in your quiver" },
            { 'i', "Show your inventory" },
            { 'o', "Open a door" },
            { 'p', "Pay your shopping bill" },
            { 'q', "Drink a potion or from a fountain" },
            { 'r', "Read a scroll or a spellbook" },
            { 's', "Search around you for traps and secret doors" },
            { 't', "Choose an item and throw it" },
            { 'w', "Wield a weapon or another item" },
            { 'x', "Swap your wielded and alternate weapons" },
            { 'z', "Choose a wand and zap it" },
            { -102, "Search around you 20 times" },
            { -103, "Rest until healed or something happens" },
            { GHUtils.Ctrl('a'), "Do your previous command again" },
            { GHUtils.Ctrl('d'), "Kick something in a direction" },
            { GHUtils.Ctrl('g'), "Dig down through the floor" },
            { GHUtils.Ctrl('o'), "Show a summary of the explored dungeon" },
            { GHUtils.Ctrl('s'), "Sit down" },
            { GHUtils.Ctrl('t'), "Teleport, if you can" },
            { GHUtils.Ctrl('x'), "Fight with a weapon in each hand, or stop" },
            { GHUtils.Meta(2), "Show your attributes" },
            { GHUtils.Meta(3), "List the challenges you have kept" },
            { GHUtils.Meta(4), "Choose the spell that Cast Quick casts" },
            { GHUtils.Meta(5), "Stop wielding your weapon" },
            { GHUtils.Meta(15), "Choose item types to stash automatically" },
            { GHUtils.Meta(27), "Zap your quick wand without choosing it" },
            { GHUtils.Meta('B'), "Break something" },
            { GHUtils.Meta('E'), "Engrave your preset text on the floor" },
            { GHUtils.Meta('I'), "Light or snuff out something" },
            { GHUtils.Meta('M'), "Use a monster ability of your current form" },
            { GHUtils.Meta('N'), "Name a monster or an item" },
            { GHUtils.Meta('P'), "Strike from a distance with a polearm or lance" },
            { GHUtils.Meta('R'), "Mount or dismount a saddled steed" },
            { GHUtils.Meta('T'), "Empty a container onto the floor" },
            { GHUtils.Meta('X'), "Dig with a pick-axe or another digging tool" },
            { GHUtils.Meta('Z'), "Pause, resume or end spell effects" },
            { GHUtils.Meta('c'), "List additional actions" },
            { GHUtils.Meta('d'), "Dip an item into something" },
            { GHUtils.Meta('e'), "Wipe off your face" },
            { GHUtils.Meta('f'), "Force open the lock of a box" },
            { GHUtils.Meta('g'), "List the monsters that are genocided" },
            { GHUtils.Meta('h'), "Swap which hand holds your weapon" },
            { GHUtils.Meta('i'), "Invoke an item's special powers" },
            { GHUtils.Meta('j'), "Jump to another place" },
            { GHUtils.Meta('k'), "List the monsters you have killed" },
            { GHUtils.Meta('l'), "Loot a box on the floor" },
            { GHUtils.Meta('o'), "Offer a sacrifice to the gods" },
            { GHUtils.Meta('p'), "Pray to the gods for help" },
            { GHUtils.Meta('r'), "Rub a lamp or a stone" },
            { GHUtils.Meta('t'), "Take off several pieces of armor" },
            { GHUtils.Meta('u'), "Disarm a trap or free something from one" },
            { GHUtils.Meta('w'), "Wear several pieces of armor" },
            { GHUtils.Meta('x'), "Examine an item closely" },
            { GHUtils.Meta('y'), "Call your companions to you" },
            { GHUtils.Meta('z'), "View your spells" },
        };

        /* A command's description, or null; Cast Quick names the game's quick spell */
        public static string GetCommandDescription(int ghCommand, GHGame game)
        {
            if (ghCommand == GHUtils.Meta(26))
            {
                string name = game?.QuickCastSpellName;
                return name != null ? "Cast your quick spell, " + name + ", without opening the spell list"
                    : "Cast your quick spell; set one with Quick Spell";
            }
            string description;
            return _commandDescriptions.TryGetValue(ghCommand, out description) ? description : null;
        }

        private static readonly SelectableShortcutButton _defInventory = new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png");
        private static readonly SelectableShortcutButton _defSearch = new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png");
        private static readonly SelectableShortcutButton _defSwap = new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png");
        private static readonly SelectableShortcutButton _defKick = new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png");
        private static readonly SelectableShortcutButton _defCast = new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png");
        private static readonly SelectableShortcutButton _defRepeat = new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png");

        private static readonly SelectableShortcutButton _defApply = new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png");
        private static readonly SelectableShortcutButton _defChat = new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png");
        private static readonly SelectableShortcutButton _defDrop = new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png");
        private static readonly SelectableShortcutButton _defFire = new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png");
        private static readonly SelectableShortcutButton _defThrow = new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png");
        private static readonly SelectableShortcutButton _defWait = new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png");
        private static readonly SelectableShortcutButton _defZap = new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png");

        public static SelectableShortcutButton DefaultShortcutButton(int row, int column, bool issimple)
        {
            if (issimple)
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defSwap;
                    case 3:
                        return _defKick;
                    case 4:
                        return _defCast;
                    case 5:
                        return _defRepeat;
                }
            }
            else
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defWait;
                    case 3:
                        return _defDrop;
                    case 4:
                        return _defChat;
                    case 5:
                        return _defKick;
                    case 6:
                        return _defRepeat;
                    case 7:
                        return _defSwap;
                    case 8:
                        return _defFire;
                    case 9:
                        return _defThrow;
                    case 10:
                        return _defCast;
                    case 11:
                        return _defZap;
                    case 12:
                        return _defApply;
                }
            }
        }

        public static int SelectableShortcutButtonIndexInList(int cmd, int defcmd)
        {
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == cmd)
                    return i;
            }
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == defcmd)
                    return i;
            }
            return -1;
        }

        /* The grip picker's items: None (GHCommand 0), then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadGripCommandItems = CreateGamepadGripCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadGripCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(SelectableShortcutButtons.Count + 1);
            items.Add(new SelectableShortcutButton("None", "None", '\0', false, false, 0, null));
            items.AddRange(SelectableShortcutButtons);
            return items;
        }

        /* The index of cmd in GamepadGripCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadGripCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }

        /* By Role in a trigger picker; ResolveGamepadCommand replaces it before anything runs */
        public const int GamepadByRoleCommand = -106;

        /* The trigger pickers' items: None, By Role, then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadTriggerCommandItems = CreateGamepadTriggerCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadTriggerCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(GamepadGripCommandItems);
            items.Insert(1, new SelectableShortcutButton("By Role", "By Role", '\0', false, false, GamepadByRoleCommand, AppResourceName + ".Assets.UI.you.png"));
            return items;
        }

        /* The index of cmd in GamepadTriggerCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadTriggerCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }

        public static readonly List<MouseCommandItem> MouseCommandItems = new List<MouseCommandItem>()
        {
            new MouseCommandItem("Default", (int)NhGetPosMods.Default),
            new MouseCommandItem("Off", (int)NhGetPosMods.ClickOff),
            new MouseCommandItem("Look", (int)NhGetPosMods.ClickLook),
            new MouseCommandItem("Move", (int)NhGetPosMods.ClickMove),
            new MouseCommandItem("Cast", (int)NhGetPosMods.ClickCast),
            new MouseCommandItem("Fire", (int)NhGetPosMods.ClickFire),
            new MouseCommandItem("Zap", (int)NhGetPosMods.ClickZap),
            new MouseCommandItem("Polearm", (int)NhGetPosMods.ClickPole),
        };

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
            new ScreenScaleItem("275%", 2.75f),
            new ScreenScaleItem("300%", 3.0f),
            new ScreenScaleItem("350%", 3.5f),
            new ScreenScaleItem("400%", 4.0f),
            new ScreenScaleItem("450%", 4.5f),
            new ScreenScaleItem("500%", 5.0f),
        };

        public static readonly List<ScreenScaleItem> GamepadHintScaleItems = new List<ScreenScaleItem>()
        {
            new ScreenScaleItem("100%", 1.0f),
            new ScreenScaleItem("125%", 1.25f),
            new ScreenScaleItem("150%", 1.5f),
            new ScreenScaleItem("175%", 1.75f),
            new ScreenScaleItem("200%", 2.0f),
        };

        public static ScreenResolutionItem RecommendedScreenResolution = null;
        public static readonly List<ScreenResolutionItem> SupportedResolutions = new List<ScreenResolutionItem>();
        public static readonly List<ScreenResolutionItem> ScreenResolutionItems = new List<ScreenResolutionItem>();

#if MAP_PROFILING
        public readonly static object ProfilingStopwatchLock = new object();
        private static Stopwatch _profilingStopwatch = new Stopwatch();
        public static Stopwatch ProfilingStopwatch { get { return _profilingStopwatch; } }
#endif

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndStop(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndStart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
                ProfilingStopwatch.Start();
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteRestart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + "Restart");
                ProfilingStopwatch.Restart();
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        public static void DebugWriteProfilingStopwatchTimeAndRestart(string label)
        {
#if MAP_PROFILING
            lock (ProfilingStopwatchLock)
            {
                ProfilingStopwatch.Stop();
                TimeSpan elapsed = ProfilingStopwatch.Elapsed;
                Debug.WriteLine("ProfilingStopwatch: " + label + ": " + elapsed.TotalMilliseconds + " msec");
                ProfilingStopwatch.Restart();
            }
#endif
        }

        [Conditional("DEBUG")]
        public static void DebugCheckCurrentFileDescriptor(string str)
        {
#if DEBUG
            if (GnollHackService == null)
                return;

            int fd = GnollHackService.CheckCurrentFileDescriptor();
            Debug.WriteLine("GHApp Debug: File Descriptor is " + fd + ", " + str);
#endif
        }

        public static async Task ListFileDescriptors(Page page)
        {
            /* Send Diagnostic Data via C */
            GnollHackService?.ReportFileDescriptors();
            if (IsAndroid)
            {
#if !GNH_MAUI || ANDROID
                string output = ReadFileDescriptorsFromStdOut();
                await DisplayMessageBox(page, "File Descriptors", "GnollHack will now attempt to send critical diagnostic data." + (output != "" ? "The information is as follows:\n\n" + output : ""), "OK");
#else
                await DisplayMessageBox(page, "Unsupported Function", "ListFileDescriptors is unsupported.", "OK");
#endif
            }
        }

        private static string ReadFileDescriptorsFromStdOut()
        {
            string output = "";
#if ANDROID
            /* Print file descriptors via C# */
            int id = Process.GetCurrentProcess().Id;
            var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "lsof",
                    Arguments = "-a -p " + id.ToString(),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            proc.Start();
            while (!proc.StandardOutput.EndOfStream)
            {
                output += proc.StandardOutput.ReadLine() + "\n";
            }
#endif
            return output;
        }


        public static void PlayButtonClickedSound()
        {
            var curGame = CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayButtonClickSound));
            else
                PlayButtonClickedSoundCore();
        }

        public static void PlayButtonClickedSoundCore()
        {
            if (_fmodService != null)
            {
                try
                {
                    _fmodService.PlayUISound(GHConstants.ButtonClickGHSound, GHConstants.ButtonClickEventPath, GHConstants.ButtonClickBankId, GHConstants.ButtonClickVolume, 1.0f);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }

            }
        }

        private static Stream GetStreamFromFile(string filename)
        {
            var assembly = typeof(App).GetTypeInfo().Assembly;
            var stream = assembly.GetManifestResourceStream(AppResourceName + "." + filename);

            return stream;
        }

        public static void PlayMenuSelectSound()
        {
            var curGame = CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayMenuSelectSound));
            else
                PlayMenuSelectSoundCore();
        }

        public static void PlayMenuSelectSoundCore()
        {
            if (_fmodService != null)
            {
                _fmodService.PlayUISound(GHConstants.MenuSelectGHSound, GHConstants.MenuSelectEventPath, GHConstants.MenuSelectBankId, GHConstants.MenuSelectVolume, 1.0f);
            }
        }

        /* The radial menu's highlight tick: Button Down at a reduced volume */
        public static void PlayRadialHighlightSound()
        {
            var curGame = CurrentGHGame;
            if (curGame != null)
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.PlayRadialTickSound));
            else
                PlayRadialHighlightSoundCore();
        }

        public static void PlayRadialHighlightSoundCore()
        {
            if (_fmodService != null)
            {
                try
                {
                    _fmodService.PlayUISound(GHConstants.ButtonClickGHSound, GHConstants.ButtonClickEventPath, GHConstants.ButtonClickBankId, GHConstants.RadialMenuHighlightVolume, 1.0f);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static string CreateGameZipArchive()
        {
            string ghdir = GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "crash_report-" + GHApp.VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                foreach (var fPath in files)
                {
                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                }
                string[] ghsubdirlist = { GHConstants.SaveDirectory, GHConstants.DumplogDirectory, GHConstants.SnapshotDirectory, GHConstants.AiDirectory, GHConstants.UserDataDirectory,
                    GHConstants.ForumPostQueueDirectory, GHConstants.XlogPostQueueDirectory, GHConstants.BonesPostQueueDirectory, GHConstants.ReplayPostQueueDirectory,
                    GHConstants.AppLogDirectory, GHConstants.GeneralTaskQueueDirectory };
                //These may be too large: GHConstants.ReplayDirectory, GHConstants.ReplayDownloadFromCloudDirectory
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    if (Directory.Exists(subdirpath))
                    {
                        string[] subfiles = Directory.GetFiles(subdirpath);
                        if (subfiles != null)
                        {
                            foreach (var fPath in subfiles)
                            {
                                if (fPath != null)
                                    archive.CreateEntryFromFile(fPath, Path.Combine(ghsubdir, Path.GetFileName(fPath)));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static string CreateDumplogZipArchive()
        {
            string ghdir = GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "dumplogs-" + VersionNumberToFileNameSuffix(GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.DumplogDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateSavedGamesZipArchive()
        {
            string ghdir = GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "savedgames-" + VersionNumberToFileNameSuffix(GHVersionNumber) + GHConstants.SavedGameSharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.SaveDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateReplayZipArchive()
        {
            string ghdir = GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, GHConstants.ReplayAllSharedZipFileNamePrefix + VersionNumberToFileNameSuffix(GHVersionNumber) + GHConstants.ReplaySharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.ReplayDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        if (!string.IsNullOrWhiteSpace(fPath))
                        {
                            FileInfo fi = new FileInfo(fPath);
                            if (!string.IsNullOrWhiteSpace(fi.Name))
                            {
                                if (!fi.Name.StartsWith(GHConstants.ReplaySharedZipFileNamePrefix))
                                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static void CheckCreateDirectory(string targetpath)
        {
            if (!Directory.Exists(targetpath))
                Directory.CreateDirectory(targetpath);

            try
            {
                GnollHackService?.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            //DirectoryInfo dinfo = new DirectoryInfo(targetpath);
            bool writesuccessful = false;
            string testfilepath = Path.Combine(targetpath, "test.txt");
            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);

                File.WriteAllText(testfilepath, "Hello World!");

                writesuccessful = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            if (!writesuccessful)
            {
                try
                {
                    if (Directory.Exists(targetpath))
                    {
                        foreach (string subfilename in Directory.GetFiles(targetpath))
                        {
                            string subfilepath = Path.Combine(targetpath, subfilename);
                            File.Delete(subfilepath);
                        }
                        Directory.Delete(targetpath);
                    }
                    if (!Directory.Exists(targetpath))
                        Directory.CreateDirectory(targetpath);

                    GnollHackService.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }

            }
        }

        public static void CheckForIncompatibleSavedGames()
        {
            try
            {
                string savepath = Path.Combine(GHPath, GHConstants.SaveDirectory);
                string[] savefiles = Directory.GetFiles(savepath);
                if (savefiles != null && savefiles.Length > 0)
                    InformAboutIncompatibleSavedGames = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        //private static readonly ImmutableDictionary<string, SKImage> _specialSymbolMap = new Dictionary<string, SKImage>
        //{
        //    { "&success;", _successBitmap },
        //    { "&mana;", _manaBitmap },
        //    { "&cool;", _cooldownBitmap },

        //    { "&casts;", _castsBitmap },
        //    { "&adds;", _addsBitmap },
        //    { "&food;", _foodBitmap },
        //    { "&gold;", _goldBitmap },

        //    { "&spabj;", _spellAbjurationBitmap },
        //    { "&sparc;", _spellArcaneBitmap },
        //    { "&spcel;", _spellCelestialBitmap },
        //    { "&spcle;", _spellClericalBitmap },
        //    { "&spcon;", _spellConjurationBitmap },
        //    { "&spdiv;", _spellDivinationBitmap },
        //    { "&spenc;", _spellEnchantmentBitmap },
        //    { "&sphea;", _spellHealingBitmap },
        //    { "&spmov;", _spellMovementBitmap },
        //    { "&spnat;", _spellNatureBitmap },
        //    { "&spnec;", _spellNecromancyBitmap },
        //    { "&sptra;", _spellTransmutationBitmap },

        //    { "&damage;", _damageBitmap },

        //    { "&AC;", _statusACBitmap },
        //    { "&MC;", _statusMCBitmap },

        //    { "&rec;", _recommendedBitmap }
        //}.ToImmutableDictionary();

        public static SKImage GetSpecialSymbol(string str, out SKRect source_rect)
        {
            source_rect = new SKRect();
            if (str == null || str.Length < 4 || str[0] != '&') //!str.StartsWith('&'))
                return null;

            SKImage bitmap = null;
            string trimmedStr = str.Trim();
            int strLength = trimmedStr.Length;
            //if (!_specialSymbolMap.TryGetValue(trimmedStr, out bitmap))
            //{
            //    bitmap = null;
            //}
            switch (strLength)
            {
                case 9:
                    if (trimmedStr == "&success;")
                    {
                        bitmap = _successBitmap;
                    }
                    break;
                case 8:
                    if (trimmedStr == "&damage;")
                    {
                        bitmap = _damageBitmap;
                    }
                    break;
                case 7:
                    if (trimmedStr == "&casts;")
                    {
                        bitmap = _castsBitmap;
                    }
                    else if (trimmedStr == "&spabj;")
                    {
                        bitmap = _spellAbjurationBitmap;
                    }
                    else if (trimmedStr == "&sparc;")
                    {
                        bitmap = _spellArcaneBitmap;
                    }
                    else if (trimmedStr == "&spcel;")
                    {
                        bitmap = _spellCelestialBitmap;
                    }
                    else if (trimmedStr == "&spcle;")
                    {
                        bitmap = _spellClericalBitmap;
                    }
                    else if (trimmedStr == "&spcon;")
                    {
                        bitmap = _spellConjurationBitmap;
                    }
                    else if (trimmedStr == "&spdiv;")
                    {
                        bitmap = _spellDivinationBitmap;
                    }
                    else if (trimmedStr == "&spenc;")
                    {
                        bitmap = _spellEnchantmentBitmap;
                    }
                    else if (trimmedStr == "&sphea;")
                    {
                        bitmap = _spellHealingBitmap;
                    }
                    else if (trimmedStr == "&spmov;")
                    {
                        bitmap = _spellMovementBitmap;
                    }
                    else if (trimmedStr == "&spnat;")
                    {
                        bitmap = _spellNatureBitmap;
                    }
                    else if (trimmedStr == "&spnec;")
                    {
                        bitmap = _spellNecromancyBitmap;
                    }
                    else if (trimmedStr == "&sptra;")
                    {
                        bitmap = _spellTransmutationBitmap;
                    }
                    break;
                case 6:
                    if (trimmedStr == "&mana;")
                    {
                        bitmap = _manaBitmap;
                    }
                    else if (trimmedStr == "&cool;")
                    {
                        bitmap = _cooldownBitmap;
                    }
                    else if (trimmedStr == "&adds;")
                    {
                        bitmap = _addsBitmap;
                    }
                    else if (trimmedStr == "&food;")
                    {
                        bitmap = _foodBitmap;
                    }
                    else if (trimmedStr == "&gold;")
                    {
                        bitmap = _goldBitmap;
                    }
                    break;
                case 5:
                    if (trimmedStr == "&rec;")
                    {
                        bitmap = _recommendedBitmap;
                    }
                    break;
                case 4:
                    if (trimmedStr == "&AC;")
                    {
                        bitmap = _statusACBitmap;
                    }
                    else if (trimmedStr == "&MC;")
                    {
                        bitmap = _statusMCBitmap;
                    }
                    break;
                default:
                    break;
            }

            if (bitmap != null)
            {
                source_rect.Right = bitmap.Width;
                source_rect.Bottom = bitmap.Height;
            }
            return bitmap;
        }

        public static SKImage GetSpecialSymbol(ReadOnlySpan<char> span, out SKRect source_rect)
        {
            source_rect = new SKRect();
            if (span.IsEmpty || span.Length < 4 || span[0] != '&')
                return null;

            SKImage bitmap = null;
            ReadOnlySpan<char> trimmedSpan = span.Trim();
            int spanLength = trimmedSpan.Length;
            switch (spanLength)
            {
                case 9:
                    if (trimmedSpan.SequenceEqual("&success;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _successBitmap;
                    }
                    break;
                case 8:
                    if (trimmedSpan.SequenceEqual("&damage;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _damageBitmap;
                    }
                    break;
                case 7:
                    if (trimmedSpan.SequenceEqual("&casts;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _castsBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spabj;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellAbjurationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sparc;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellArcaneBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcel;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellCelestialBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcle;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellClericalBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spcon;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellConjurationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spdiv;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellDivinationBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spenc;"
#if !GNH_MAUI
                .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellEnchantmentBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sphea;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellHealingBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spmov;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellMovementBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spnat;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellNatureBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&spnec;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellNecromancyBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&sptra;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _spellTransmutationBitmap;
                    }
                    break;
                case 6:
                    if (trimmedSpan.SequenceEqual("&mana;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _manaBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&cool;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _cooldownBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&adds;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _addsBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&food;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _foodBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&gold;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _goldBitmap;
                    }
                    break;
                case 5:
                    if (trimmedSpan.SequenceEqual("&rec;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _recommendedBitmap;
                    }
                    break;
                case 4:
                    if (trimmedSpan.SequenceEqual("&AC;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _statusACBitmap;
                    }
                    else if (trimmedSpan.SequenceEqual("&MC;"
#if !GNH_MAUI
                        .AsSpan()
#endif
                        ))
                    {
                        bitmap = _statusMCBitmap;
                    }
                    break;
                default:
                    break;
            }

            if (bitmap != null)
            {
                source_rect.Right = bitmap.Width;
                source_rect.Bottom = bitmap.Height;
            }
            return bitmap;
        }

        static readonly ConcurrentDictionary<string, SKImage> _cachedBitmaps = new ConcurrentDictionary<string, SKImage>();

        public static void InitBaseCachedBitmaps()
        {
            try
            {
                _cachedBitmaps.Clear();
                string[] cachedBitmaps = new string[]
                {
                AppResourceName + ".Assets.UI.missing_icon.png",
                AppResourceName + ".Assets.FMOD-Logo-192-White.png",
                AppResourceName + ".Assets.gnollhack-logo-test-2.png",
                AppResourceName + ".Assets.gnollhack-icon-v2-512.png",
                AppResourceName + ".Assets.button_normal.png",
                AppResourceName + ".Assets.button_disabled.png",
                AppResourceName + ".Assets.button_selected.png",
                };
                foreach (string imagePath in cachedBitmaps)
                {
                    using (Stream stream = _assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage res = SKImage.FromBitmap(newBitmap);
                            _cachedBitmaps.TryAdd("resource://" + imagePath, res);
                            if (res != null)
                                AddUsedBitmapBytes(res.Info.BytesSize64);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static void InitAdditionalCachedBitmaps()
        {
            try
            {
                string[] cachedBitmaps = new string[]
                {
                AppResourceName + ".Assets.UI.yes.png",
                AppResourceName + ".Assets.UI.yestoall.png",
                AppResourceName + ".Assets.UI.no.png",
                AppResourceName + ".Assets.UI.cancel.png",
                AppResourceName + ".Assets.UI.inventory.png",
                AppResourceName + ".Assets.UI.leftring.png",
                AppResourceName + ".Assets.UI.rightring.png",
                AppResourceName + ".Assets.UI.load.png",
                AppResourceName + ".Assets.UI.name.png",
                AppResourceName + ".Assets.UI.dropmany.png",
                AppResourceName + ".Assets.UI.page-previous.png",
                AppResourceName + ".Assets.UI.page-next.png",
                AppResourceName + ".Assets.UI.stone-look-off.png",
                AppResourceName + ".Assets.UI.stone-look-on.png",
                AppResourceName + ".Assets.UI.stone-autocenter-off.png",
                AppResourceName + ".Assets.UI.stone-autocenter-on.png",
                AppResourceName + ".Assets.UI.stone-minimap-off.png",
                AppResourceName + ".Assets.UI.stone-minimap-on.png",
                AppResourceName + ".Assets.UI.stone-travel-off.png",
                AppResourceName + ".Assets.UI.stone-travel-on.png",
                AppResourceName + ".Assets.UI.stone-altmap-off.png",
                AppResourceName + ".Assets.UI.stone-altmap-on.png",
                AppResourceName + ".Assets.UI.stairs-down.png",
                AppResourceName + ".Assets.UI.stairs-up.png",
                AppResourceName + ".Assets.UI.chat.png",
                AppResourceName + ".Assets.UI.pickup.png",
                AppResourceName + ".Assets.UI.eat.png",
                AppResourceName + ".Assets.UI.pray.png",
                AppResourceName + ".Assets.UI.offer.png",
                AppResourceName + ".Assets.UI.loot.png",
                AppResourceName + ".Assets.UI.lastitem.png",
                AppResourceName + ".Assets.UI.conduct.png",
                AppResourceName + ".Assets.UI.manual.png",
                AppResourceName + ".Assets.UI.delphi.png",
                AppResourceName + ".Assets.UI.oracle.png",
                AppResourceName + ".Assets.UI.chronicle.png",
                AppResourceName + ".Assets.UI.music.png",
                AppResourceName + ".Assets.UI.you.png",
                AppResourceName + ".Assets.tombstone.png",
                AppResourceName + ".Assets.UI.achievement-page.png",
                AppResourceName + ".Assets.UI.achievement-category.png",
                AppResourceName + ".Assets.UI.achievement-gained.png",
                AppResourceName + ".Assets.UI.achievement-locked.png",
                };
                foreach (string imagePath in cachedBitmaps)
                {
                    using (Stream stream = _assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage res = SKImage.FromBitmap(newBitmap);
                            _cachedBitmaps.TryAdd("resource://" + imagePath, res);
                            if (res != null)
                                AddUsedBitmapBytes(res.Info.BytesSize64);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static SKImage GetCachedImageSourceBitmap(string sourcePath, bool addToCache)
        {
            if (sourcePath == null || sourcePath == "")
                return null;

            try
            {
                SKImage bitmap;
                if (!_cachedBitmaps.TryGetValue(sourcePath, out bitmap))
                {
                    string imagePath = sourcePath.Length > 11 && sourcePath.Substring(0, 11) == "resource://" ? sourcePath.Substring(11) : sourcePath;
                    Assembly assembly = typeof(App).GetTypeInfo().Assembly;
                    using (Stream stream = assembly.GetManifestResourceStream(imagePath))
                    {
                        SKBitmap newBitmap = SKBitmap.Decode(stream);
                        if (newBitmap != null)
                        {
                            newBitmap.SetImmutable();
                            SKImage newImage = SKImage.FromBitmap(newBitmap);
                            if (addToCache)
                                _cachedBitmaps.TryAdd(sourcePath, newImage);
                            if (newImage != null)
                                AddUsedBitmapBytes(newImage.Info.BytesSize64);

                            return newImage;
                        }
                    }
                }
                else
                    return bitmap;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            return null;
        }


        private static int _postingGameStatus = 0;
        public static bool PostingGameStatus { get { return Interlocked.CompareExchange(ref _postingGameStatus, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _postingGameStatus, value ? 1 : 0); } }

#if SENTRY
        public static readonly bool HasSentry = true;
#else
        public static readonly bool HasSentry = false;
        private static int  _postingDiagnosticData = 0;
        public static bool PostingDiagnosticData { get { return Interlocked.CompareExchange(ref _postingDiagnosticData, 0, 0) != 0; } set { Interlocked.Exchange(ref _postingDiagnosticData, value ? 1 : 0); } }
#endif
        private static int _postingXlogEntries = 0;
        public static bool PostingXlogEntries { get { return Interlocked.CompareExchange(ref _postingXlogEntries, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _postingXlogEntries, value ? 1 : 0); } }

        private static int _postingReplays = 0;
        public static bool PostingReplays { get { return Interlocked.CompareExchange(ref _postingReplays, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _postingReplays, value ? 1 : 0); } }

        private static int _postingBonesFiles = 0;
        public static bool PostingBonesFiles { get { return Interlocked.CompareExchange(ref _postingBonesFiles, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _postingBonesFiles, value ? 1 : 0); } }

        private static int _bonesUserListIsBlack = 0;
        public static bool BonesUserListIsBlack { get { return Interlocked.CompareExchange(ref _bonesUserListIsBlack, 0, 0) != 0; } set { Interlocked.Exchange(ref _bonesUserListIsBlack, value ? 1 : 0); } }

        private static int _allowBones = 0;
        private static int _allowPet = 0;
        public static bool AllowBones { get { return Interlocked.CompareExchange(ref _allowBones, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _allowBones, value ? 1 : 0); } }
        public static bool AllowPet { get { return Interlocked.CompareExchange(ref _allowPet, 0, 0) != 0; } set { Interlocked.Exchange(ref _allowPet, value ? 1 : 0); } }
        public static bool MirroredPetsNotGifted { get { return Interlocked.CompareExchange(ref _allowPet, 0, 0) == 0; } set { Interlocked.Exchange(ref _allowPet, value ? 0 : 1); } }

        private static int _emptyWishIsNothing = 0;
        private static int _okOnDoubleClick = 0;
        private static int _hoverInGetPosition = 0;
        private static int _getPositionArrows = 0;
        private static int _characterClickAction = 0;
        private static int _diceAsRanges = 0;
        private static int _damageFormula = 0;
        private static int _wornShowsEquipment = 0;
        private static int _autoDig = 0;
        private static int _ignoreStopping = 0;
        private static int _metricSystem = 0;

        private static int _rightMouseCommand;
        private static int _middleMouseCommand;
        private static string _engraveQuickText;
        private static int _engraveQuickStyle;

        public static bool EmptyWishIsNothing { get { return Interlocked.CompareExchange(ref _emptyWishIsNothing, 0, 0) != 0; } set { Interlocked.Exchange(ref _emptyWishIsNothing, value ? 1 : 0); } }
        public static bool OkOnDoubleClick { get { return Interlocked.CompareExchange(ref _okOnDoubleClick, 0, 0) != 0; } set { Interlocked.Exchange(ref _okOnDoubleClick, value ? 1 : 0); } }
        /* Area targeting: a hovering mouse moves the getpos() cursor; when off, a first click or tap aims and a second one on the cursor's square picks */
        public static bool HoverInGetPosition { get { return Interlocked.CompareExchange(ref _hoverInGetPosition, 0, 0) != 0; } set { Interlocked.Exchange(ref _hoverInGetPosition, value ? 1 : 0); } }
        public static bool GetPositionArrows { get { return Interlocked.CompareExchange(ref _getPositionArrows, 0, 0) != 0; } set { Interlocked.Exchange(ref _getPositionArrows, value ? 1 : 0); } }
        public static bool MirroredCharacterClickAction { get { return Interlocked.CompareExchange(ref _characterClickAction, 0, 0) != 0; } set { Interlocked.Exchange(ref _characterClickAction, value ? 1 : 0); } }
        public static bool MirroredDiceAsRanges { get { return Interlocked.CompareExchange(ref _diceAsRanges, 0, 0) != 0; } set { Interlocked.Exchange(ref _diceAsRanges, value ? 1 : 0); } }
        public static bool MirroredDamageFormula { get { return Interlocked.CompareExchange(ref _damageFormula, 0, 0) != 0; } set { Interlocked.Exchange(ref _damageFormula, value ? 1 : 0); } }
        public static bool MirroredWornShowsEquipment { get { return Interlocked.CompareExchange(ref _wornShowsEquipment, 0, 0) != 0; } set { Interlocked.Exchange(ref _wornShowsEquipment, value ? 1 : 0); } }
        public static bool MirroredAutoDig { get { return Interlocked.CompareExchange(ref _autoDig, 0, 0) != 0; } set { Interlocked.Exchange(ref _autoDig, value ? 1 : 0); } }
        public static bool MirroredIgnoreStopping { get { return Interlocked.CompareExchange(ref _ignoreStopping, 0, 0) != 0; } set { Interlocked.Exchange(ref _ignoreStopping, value ? 1 : 0); } }
        public static int MirroredRightMouseCommand { get { return Interlocked.CompareExchange(ref _rightMouseCommand, 0, 0); } set { Interlocked.Exchange(ref _rightMouseCommand, value); } }
        public static int MirroredMiddleMouseCommand { get { return Interlocked.CompareExchange(ref _middleMouseCommand, 0, 0); } set { Interlocked.Exchange(ref _middleMouseCommand, value); } }
        public static string MirroredEngraveQuickText { get { return Interlocked.CompareExchange(ref _engraveQuickText, null, null); } set { Interlocked.Exchange(ref _engraveQuickText, value); } }
        public static int MirroredEngraveQuickStyle { get { return Interlocked.CompareExchange(ref _engraveQuickStyle, 0, 0); } set { Interlocked.Exchange(ref _engraveQuickStyle, value); } }
        public static bool MirroredMetricSystem { get { return Interlocked.CompareExchange(ref _metricSystem, 0, 0) != 0; } set { Interlocked.Exchange(ref _metricSystem, value ? 1 : 0); } }

        public static string CustomGameStatusLink { get; set; }
        public static string CustomXlogAccountLink { get; set; }
        public static string CustomXlogPostLink { get; set; }
        public static string CustomCloudStorageConnectionString { get; set; }

        public static string GameStatusPostAddress
        {
            get
            {
                if (CustomGameStatusLink != null && CustomGameStatusLink != "" && !TournamentMode)
                {
                    return CustomGameStatusLink;
                }
                else
                {
                    return ForumPostRelayAddress ?? "";
                }
            }
        }
        public static string DiagnosticDataPostAddress
        {
            get
            {
                return ForumPostRelayAddress ?? "";
            }
        }

        /* The game API server's Discord relay; null when the xlog post address does not end with /xlogfile */
        public static string ForumPostRelayAddress
        {
            get { return GHCloudRules.TryDeriveEndpoint(XlogPostAddress, GHConstants.ForumPostRelayPath); }
        }

        private static bool HasUsableCustomCloudStorage
        {
            get { return !string.IsNullOrWhiteSpace(CustomCloudStorageConnectionString) && !TournamentMode; }
        }

        public static bool IsCloudStorageAvailable(GHCloudArea area)
        {
            if (HasUsableCustomCloudStorage)
                return true;
            if (GHCloudRules.TryDeriveEndpoint(XlogPostAddress, GHConstants.CloudReplayListPath) == null)
                return false;
            return area != GHCloudArea.SaveTransfer || HasXlogCredentials;
        }

        /* A custom connection string outside tournament mode, otherwise the game API server; may throw on a malformed custom string */
        public static IGHCloudContainer GetCloudContainer(GHCloudArea area)
        {
            if (HasUsableCustomCloudStorage)
            {
                string containerName = area == GHCloudArea.SaveTransfer ? GetAzureBlobStorageSaveTransferContainerName() : GetAzureBlobStorageReplayContainerName();
                return new ConnectionStringCloudContainer(area, CustomCloudStorageConnectionString, containerName, XlogUserName);
            }
            return new ServerGrantCloudContainer(area, area == GHCloudArea.SaveTransfer ? GHVersionCompatibility : GHReplayCompatibility);
        }

        public static bool CanUploadReplays
        {
            get { return GHCloudRules.CanUploadReplays(CustomCloudStorageConnectionString, TournamentMode, XlogUserName, XlogPassword); }
        }

        public static bool AutoUploadReplaysEffective
        {
            get { return AutoUploadReplays && CanUploadReplays; }
        }

        public static void ClearCloudGrantCache()
        {
            ServerGrantCloudContainer.ClearCache();
        }

        public static Task<T> WithCloudGrantRetryAsync<T>(IGHCloudContainer container, string path, GHCloudAccess access,
            BlobClient granted, Func<BlobClient, Task<T>> operation, CancellationToken token)
        {
            return GHCloudStorage.WithGrantRetryAsync(container, path, access, granted, operation, token);
        }

        public static Task WithCloudGrantRetryAsync(IGHCloudContainer container, string path, GHCloudAccess access,
            BlobClient granted, Func<BlobClient, Task> operation, CancellationToken token)
        {
            return GHCloudStorage.WithGrantRetryAsync(container, path, access, granted, operation, token);
        }

        public static string OverseerAddress
        {
            get
            {
                string address = GHConstants.GnollHackOverseerPage;
#if DEBUG
                if (OverseerUseLocalAddress && !string.IsNullOrEmpty(LocalOverseerAddress))
                {
                    string localAddr = GHApp.LocalOverseerAddress;
                    if (!string.IsNullOrWhiteSpace(localAddr))
                        return localAddr.TrimEnd('/');
                }
                if (XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogPostAddress
        {
            get
            {
                string address;
                if (!string.IsNullOrWhiteSpace(CustomXlogPostLink) && !TournamentMode)
                {
                    address = CustomXlogPostLink;
                }
                else
                {
                    address = CurrentUserSecrets?.DefaultXlogPostAddress;
                }
                if (address == null)
                    return "";
#if DEBUG
                if(XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogAccountAddress
        {
            get
            {
                string address;
                if (CustomXlogAccountLink != null && CustomXlogAccountLink != "" && !TournamentMode)
                {
                    address = CustomXlogAccountLink;
                }
                else
                {
                    address = CurrentUserSecrets?.DefaultXlogAccountLink;
                }
#if DEBUG
                if (XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogTopScoreAddress
        {
            get
            {
                string address = XlogPostAddress;
                string shortened_address;
                if (address.Length > 8)
                    shortened_address = address.Substring(0, address.Length - 8);
                else
                    shortened_address = "";

                string final_address = shortened_address + GHConstants.XlogTopScorePage;
                return final_address;
            }
        }

        public static string BonesPostAddress
        {
            get
            {
                string address = XlogPostAddress;
                string shortened_address;
                if (address.Length > 8)
                    shortened_address = address.Substring(0, address.Length - 8);
                else
                    shortened_address = "";

                string final_address = shortened_address + GHConstants.BonesPostPage;
                return final_address;
            }
        }

        private static int _forcePostBones = 0;
        public static bool ForcePostBones { get { return Interlocked.CompareExchange(ref _forcePostBones, 0, 0) != 0; } set { Interlocked.Exchange(ref _forcePostBones, value ? 1 : 0); } }

        private static string _bonesAllowedUsers = "";
        public static string BonesAllowedUsers
        {
            get { return Interlocked.CompareExchange(ref _bonesAllowedUsers, null, null); }
            set { Interlocked.Exchange(ref _bonesAllowedUsers, value); }
        }

        private static int _saveFileTracking = 0;
        public static bool SaveFileTracking
        {
            get { return TournamentMode || Interlocked.CompareExchange(ref _saveFileTracking, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _saveFileTracking, value ? 1 : 0); }
        }

        public static bool IsSaveFileTrackingNeeded { get { return IsDesktop || IsMobileRunningOnDesktop; } }

        private static string _xlogUserName = "";
        private static string _xlogPassword = "";

        public static string XlogUserName { get { return Interlocked.CompareExchange(ref _xlogUserName, null, null); } set { Interlocked.Exchange(ref _xlogUserName, value); } }
        public static string XlogPassword { get { return Interlocked.CompareExchange(ref _xlogPassword, null, null); } set { Interlocked.Exchange(ref _xlogPassword, value); } }
        /* The tracking and xlog endpoints require both fields; the server rejects a
           blank or whitespace-only value with 400 before checking anything else. */
        public static bool HasXlogCredentials { get { return !string.IsNullOrWhiteSpace(XlogUserName) && !string.IsNullOrWhiteSpace(XlogPassword); } }
        public static string XlogAntiForgeryToken
        {
            get
            {
                return CurrentUserSecrets?.DefaultXlogAntiForgeryToken;
            }
        }

        private static int _xlogReleaseAccount = 0;
        public static bool XlogReleaseAccount { get { return Interlocked.CompareExchange(ref _xlogReleaseAccount, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogReleaseAccount, value ? 1 : 0); } }

        private static string _verifiedUserName;
        public static string VerifiedUserName { get { return Interlocked.CompareExchange(ref _verifiedUserName, null, null); } set { Interlocked.Exchange(ref _verifiedUserName, value); } }
        private static string _verifiedPassword;
        public static string VerifiedPassword { get { return Interlocked.CompareExchange(ref _verifiedPassword, null, null); } set { Interlocked.Exchange(ref _verifiedPassword, value); } }
        private static int _xlogUserNameVerified = 0;
        public static bool XlogUserNameVerified { get { return Interlocked.CompareExchange(ref _xlogUserNameVerified, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogUserNameVerified, value ? 1 : 0); } }

        private static int _xlogCredentialsIncorrect = 0;
        public static bool XlogCredentialsIncorrect { get { return Interlocked.CompareExchange(ref _xlogCredentialsIncorrect, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogCredentialsIncorrect, value ? 1 : 0); } }

        public static void SetXlogUserNameVerified(bool isverified, string username, string password)
        {
            //lock(_xlogCreditialLock)
            {
                XlogUserNameVerified = isverified;
                VerifiedUserName = username;
                VerifiedPassword = password;
            }
        }

        /// <summary>
        /// Moves any credentials left in plaintext Preferences by an older build into the
        /// platform secure store, then loads all of them into memory.
        /// </summary>
        /// <remarks>
        /// The plaintext preference is removed only after its secure write has succeeded,
        /// and the migration-done flag is set only when every attempted write succeeded, so
        /// a partial failure retries on the next launch instead of logging the player out.
        /// Called from <see cref="Initialize"/> before the SaveFileTracking default, which
        /// depends on the user name and password being loaded.
        /// </remarks>
        private static void MigrateAndLoadSecureCredentials()
        {
            /* Old plaintext Preferences key -> secure store key. The two LocalOverseer
               entries are only ever written by DEBUG builds, but a device that once ran one
               may still have them, so they are migrated unconditionally -- a release build
               cleans them up too. */
            string[,] migrations = new string[,]
            {
                { "XlogUserName", GHConstants.SecureXlogUserNameKey },
                { "XlogPassword", GHConstants.SecureXlogPasswordKey },
                { "CustomCloudStorageConnectionString", GHConstants.SecureCloudStorageConnectionStringKey },
                { "LocalOverseerUserName", GHConstants.SecureLocalOverseerUserNameKey },
                { "LocalOverseerPassword", GHConstants.SecureLocalOverseerPasswordKey },
            };

            if (!Preferences.Get(GHConstants.CredentialMigrationDoneKey, false))
            {
                int migrated = 0, failed = 0, cleared = 0;
                int i;
                for (i = 0; i < migrations.GetLength(0); i++)
                {
                    string oldKey = migrations[i, 0];
                    string secureKey = migrations[i, 1];
                    try
                    {
                        if (!Preferences.ContainsKey(oldKey))
                            continue;

                        string plainValue = Preferences.Get(oldKey, "");
                        if (string.IsNullOrEmpty(plainValue))
                        {
                            /* Nothing worth keeping; just get rid of the entry. */
                            Preferences.Remove(oldKey);
                            cleared++;
                        }
                        else if (!GHSecureStore.HasTimedOut && GHSecureStore.Set(secureKey, plainValue))
                        {
                            Preferences.Remove(oldKey);
                            migrated++;
                        }
                        else
                        {
                            /* Leave the plaintext in place so the player is not logged out;
                               the migration is retried on the next launch. */
                            failed++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        MaybeWriteGHLog("MigrateAndLoadSecureCredentials: migrating " + oldKey + " failed: " + ex.Message);
                    }
                }

                if (failed == 0)
                    Preferences.Set(GHConstants.CredentialMigrationDoneKey, true);

                if (migrated > 0 || cleared > 0 || failed > 0)
                    MaybeWriteGHLog("Credential migration to the secure store: " + migrated + " moved, " + cleared + " empty entries removed, " + failed + " failed.");
            }

            XlogUserName = ReadSecureCredentialAtStartup(GHConstants.SecureXlogUserNameKey) ?? "";
            XlogPassword = ReadSecureCredentialAtStartup(GHConstants.SecureXlogPasswordKey) ?? "";
            CustomCloudStorageConnectionString = ReadSecureCredentialAtStartup(GHConstants.SecureCloudStorageConnectionStringKey) ?? "";
#if DEBUG
            LocalOverseerUserName = ReadSecureCredentialAtStartup(GHConstants.SecureLocalOverseerUserNameKey);
            LocalOverseerPassword = ReadSecureCredentialAtStartup(GHConstants.SecureLocalOverseerPasswordKey);
#endif

            if (!GHSecureStore.IsAvailable)
                MaybeWriteGHLog("The platform secure store is unavailable; credentials will not be saved between sessions. Last error: " + (GHSecureStore.LastError ?? "unknown"));
        }

        /* Secure-store keys whose stored value could not be read at startup; their in-memory values are blank */
        private static readonly HashSet<string> _secureCredentialsNotLoaded = new HashSet<string>();

        public static bool IsSecureCredentialNotLoaded(string key)
        {
            lock (_secureCredentialsNotLoaded)
            {
                return _secureCredentialsNotLoaded.Contains(key);
            }
        }

        /* Each read blocks the main thread for up to SecureStoreTimeoutMs, so none is made after a timeout */
        private static string ReadSecureCredentialAtStartup(string key)
        {
            string value;
            if (GHSecureStore.HasTimedOut || !GHSecureStore.TryGet(key, out value))
            {
                lock (_secureCredentialsNotLoaded)
                {
                    _secureCredentialsNotLoaded.Add(key);
                }
                return null;
            }
            return value;
        }

        public static bool AreCredentialsVerified(string username, string password)
        {
            if (!XlogUserNameVerified)
                return false;
            string verifiedUserName = VerifiedUserName;
            string verifiedPassword = VerifiedPassword;
            return verifiedUserName != null && verifiedPassword != null && username == verifiedUserName && password == verifiedPassword;
        }

        public static void TryVerifyXlogUserName()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await TryVerifyXlogUserNameAsync();
                    }
                    catch (Exception ex)
                    {
                        ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public static async Task TryVerifyXlogUserNameAsync(bool force = false)
        {
            if (!force && !PostingXlogEntries && !PostingReplays && !PostingBonesFiles && !AutoUploadReplays)
            {
                //SetXlogUserNameVerified(false, null, null);
                return;
            }
            if (XlogUserNameVerified)
                return;

            string username = XlogUserName;
            string password = XlogPassword;
            if (!string.IsNullOrEmpty(username))
            {
                string verifiedUserName = VerifiedUserName;
                string verifiedPassword = VerifiedPassword;
                if (verifiedUserName != null && verifiedPassword != null && username == verifiedUserName && password == verifiedPassword)
                {
                    XlogUserNameVerified = true;
                }
                else
                {
                    if (!HasInternetAccess)
                        return;
                    SendResult res = await SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                    if (res.IsSuccess)
                        Debug.WriteLine("XLog user name successfully verified.");
                    else
                        Debug.WriteLine("XLog user name verification failed.");
                }
            }
        }

        public static bool IsValidHttpsURL(string uriString)
        {
            try
            {
                bool wellformed = Uri.IsWellFormedUriString(uriString, UriKind.Absolute);
                if (wellformed)
                {
                    Uri uri = new Uri(uriString);
                    if (uri.Scheme == Uri.UriSchemeHttps)
                        return true;
                    else
                        return false;
                }
                else
                    return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsReadToMemoryBank(SecretsFile sf)
        {
            return sf.streaming_asset != 0 && sf.on_demand == 0 && IsAndroid && ReadStreamingBankToMemory;
        }

        public static bool IsSecretsFileSavedToDisk(SecretsFile sf)
        {
            if (sf == null) return false;
            if (ForceCopyAllBanksToDisk) return true;
            if (IsiOS) return false;
            if (IsWindows) return false;
#if GNH_AVALONIA
            /* FMOD loads the banks from the application directory */
            return false;
#else
            if (IsAndroid)
            {
                if (IsReadToMemoryBank(sf)) return false;
                if (IsSecretsFileAndroidOnDemand(sf)) return false;
                return sf.streaming_asset != 0 && CopyStreamingBankToDisk;
            }
            return true;
#endif
        }

        public static bool IsSecretsFileAndroidOnDemand(SecretsFile sf)
        {
            if (sf == null) return false;
            if (IsiOS) return false;
#if DEBUG
            return false;
#else
            return (IsAndroid && (sf.on_demand & 1) != 0) || (IsiOS && (sf.on_demand & 2) != 0);
#endif
        }

        public static int CountSecretsFilesSavedToDirectory(Secrets secrets, SecretsDirectory sd)
        {
            if (secrets == null) return 0;
            if (sd == null) return 0;
            int cnt = 0;
            foreach (SecretsFile sf in CurrentSettings.files)
            {
                if (sf.target_directory == sd.name && IsSecretsFileSavedToDisk(sf)) cnt++;
            }
            return cnt;
        }

        public static async Task SetSoundBanksUpForLoading()
        {
            FmodService.ClearLoadableSoundBanks();
            await AddLoadableSoundBanks();
            DeleteBanksFromDisk();
        }

        public static async Task AddLoadableSoundBanks()
        {
            foreach (SecretsFile sf in CurrentSettings.files)
            {
                if (sf.type == "sound_bank")
                {
                    if (IsSecretsFileAndroidOnDemand(sf)) //In asset pack directory
                    {
                        string rfile = Path.Combine(sf.source_directory, sf.name);
                        string afile = PlatformService.GetAbsoluteOnDemandAssetPath(GHConstants.OnDemandPackName, rfile);
                        await FmodService.AddLoadableSoundBank(afile, sf.subtype_id, false, false);
                    }
                    else if (IsSecretsFileSavedToDisk(sf)) //In gnollhack directory's bank subdirectory
                    {
                        string ghdir = GnollHackService.GetGnollHackPath();
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory); ;
                        string sfile = Path.Combine(sdir, sf.name);
                        await FmodService.AddLoadableSoundBank(sfile, sf.subtype_id, false, false);
                    }
                    else //In assets directory
                    {
                        /* Assetpacks in .NET MAUI Android Release configuration work as in Xamarin */
                        //#if GNH_MAUI && !(ANDROID && !DEBUG)
                        //                        string sdir = Path.Combine(PlatformService.GetAssetsPath(), "Platforms", GHApp.IsAndroid ? "Android" : GHApp.IsiOS ? "iOS" : "Unknown", sf.source_directory);
                        //                        string rfile = Path.Combine("Platforms", GHApp.IsAndroid ? "Android" : GHApp.IsiOS ? "iOS" : "Unknown", sf.source_directory, sf.name);
                        //#else
                        string sdir = Path.Combine(PlatformService.GetAssetsPath(), sf.source_directory);
                        string rfile = Path.Combine(sf.source_directory, sf.name);
                        //#endif
                        string sfile = Path.Combine(sdir, sf.name);

                        if (IsReadToMemoryBank(sf))  //Read to memory first and use from there
                            await FmodService.AddLoadableSoundBank(rfile, sf.subtype_id, true, true);
                        else
                            await FmodService.AddLoadableSoundBank(sfile, sf.subtype_id, true, false);
                    }
                }
            }
        }

        public static void DeleteBanksFromDisk()
        {
            string ghdir = GHPath;

            foreach (SecretsFile sf in CurrentSettings.files)
            {
                if (!IsSecretsFileSavedToDisk(sf))
                {
                    try
                    {
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory); ;
                        string sfile = Path.Combine(sdir, sf.name);
                        if (File.Exists(sfile))
                            File.Delete(sfile);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }
            foreach (SecretsDirectory sd in CurrentSettings.directories)
            {
                if (string.IsNullOrWhiteSpace(sd.name))
                    continue;

                if (CountSecretsFilesSavedToDirectory(CurrentSettings, sd) > 0)
                    continue;

                string sdir = Path.Combine(ghdir, sd.name);

                if (Directory.Exists(sdir))
                {
                    try
                    {
                        Directory.Delete(sdir);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }
            //foreach (string dir in target_directories)
            //{
            //    try
            //    {
            //        if (Directory.Exists(dir))
            //        {
            //            Directory.Delete(dir, true);
            //        }
            //    }
            //    catch (Exception ex)
            //    {
            //        Debug.WriteLine(ex.Message);
            //    }
            //}
        }

        public static async Task<bool> ShareFile(Page page, string filename, string title)
        {
            if (!File.Exists(filename))
            {
                await DisplayMessageBox(page, "File Sharing Failure", "GnollHack cannot find file \'" + filename + "\'", "OK");
                return false;
            }

            string sharePath = filename;
            bool triedAndFailedCopying = false;
//#if IOS
//            /* iOS share sheet (NSItemProvider) may crash with a SIGABRT if the
//             * file is deep inside the app's Library sandbox directory.  Copying
//             * it to the cache directory first avoids the assertion failure in
//             * _NSIPCloneURLToTemporaryFolder. */
//            try
//            {
//                string cacheDir = FileSystem.CacheDirectory;
//                string tempFilename = Path.Combine(cacheDir, Path.GetFileName(filename));
//                File.Copy(filename, tempFilename, true);
//                sharePath = tempFilename;
//            }
//            catch (Exception ex)
//            {
//                Debug.WriteLine($"Failed to copy file to cache directory for sharing: {ex.Message}");
//                triedAndFailedCopying = true;
//                sharePath = filename;
//            }
//#endif

            try
            {
                await Share.RequestAsync(new ShareFileRequest
                {
                    Title = title,
                    File = new ShareFile(sharePath)
                });
            }
            catch (Exception ex)
            {
                string suffixText = triedAndFailedCopying ? " after failing to copy the file to cache directory" : "";
                await DisplayMessageBox(page, "File Sharing Failure", "GnollHack could not share file \'" + sharePath + "\'" + suffixText + ": " + ex.Message, "OK");
                return false;
            }
            return true;
        }

        /* A stream on a file FilePicker returned */
        public static Task<Stream> OpenPickedFileAsync(FileResult file)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0022): FileResult.OpenReadAsync throws on portable Essentials
            return Task.FromResult<Stream>(File.OpenRead(file.FullPath));
#else
            return file.OpenReadAsync();
#endif
        }

        public static async Task<PermissionStatus> CheckAndRequestWritePermission(Page page)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageWrite>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file write permission to create a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageWrite>())
            {
                await DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file write permission to create a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageWrite>();

            return status;
#endif
        }
        public static async Task<PermissionStatus> CheckAndRequestReadPermission(Page page)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0013): ACM Essentials leaves most Essentials APIs unimplemented
            /* Desktop storage needs no runtime permission, and the portable Permissions API throws */
            return PermissionStatus.Granted;
#else
            var status = await Permissions.CheckStatusAsync<Permissions.StorageRead>();

            if (status == PermissionStatus.Granted)
                return status;

            if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
            {
                // Prompt the user to turn on in settings
                // On iOS once a permission has been denied it may not be requested again from the application
                await DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file read permission to work with a zip file. Please turn it on in Settings.", "OK");
                return status;
            }

            if (Permissions.ShouldShowRationale<Permissions.StorageRead>())
            {
                await DisplayMessageBox(page, "Permission Needed", "GnollHack needs the file read permission to work with a zip file.", "OK");
            }

            status = await Permissions.RequestAsync<Permissions.StorageRead>();

            return status;
#endif
        }

        public static async Task<bool> CreateCrashReport(Page page)
        {
            await CheckAndRequestWritePermission(page);
            await CheckAndRequestReadPermission(page);
            string archive_file = "";
            try
            {
                archive_file = await Task.Run(() => GHApp.CreateGameZipArchive());
            }
            catch (Exception ex)
            {
                await DisplayMessageBox(page, "Archive Creation Failure", "GnollHack failed to create a crash report archive: " + ex.Message, "OK");
                return false;
            }
            try
            {
                if (archive_file != "")
                    return await ShareFile(page, archive_file, "GnollHack Crash Report");
                else
                    return false;
            }
            catch (Exception ex)
            {
                await DisplayMessageBox(page, "Share File Failure", "GnollHack failed to share a crash report archive: " + ex.Message, "OK");
                return false;
            }
        }

        public static async Task<SendResult> SendXLogEntry(string xlogentry_string, int status_type, int status_datatype, List<GHPostAttachment> xlogattachments, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = XlogPostAddress;
                Debug.WriteLine("XlogPostAddress: " + postaddress);
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                        string username = XlogUserName;
                        string password = XlogPassword;
                        StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                        cdhv1.Name = "UserName";
                        content1.Headers.ContentDisposition = cdhv1;
                        multicontent.Add(content1);
                        Debug.WriteLine("UserName: " + username);

                        StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                        cdhv3.Name = "Password";
                        content3.Headers.ContentDisposition = cdhv3;
                        multicontent.Add(content3);
                        Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                        StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                        cdhv4.Name = "AntiForgeryToken";
                        content4.Headers.ContentDisposition = cdhv4;
                        multicontent.Add(content4);
                        Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                        string adjusted_entry_string = "";
                        if (!string.IsNullOrWhiteSpace(xlogentry_string))
                        {
                            adjusted_entry_string = xlogentry_string
                                    + "\tplatform=" + DeviceInfo.Platform.ToString()?.ToLower()
                                    + "\tplatformversion=" + DeviceInfo.VersionString?.ToLower()
                                    + "\tport=" + GHConstants.PortName?.ToLower()
                                    + "\tportversion=" + GetPortVersionString()?.ToLower()
                                    + "\tportbuild=" + GetPortBuildString()?.ToLower()
                                    + "\tportseclvl=" + GetPortSecurityLevel()
                                    + "\tstore=" + GetStoreString()
                                    + Environment.NewLine;
                        }

                        StringContent content2 = new StringContent(adjusted_entry_string, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                        cdhv2.Name = "XLogEntry";
                        content2.Headers.ContentDisposition = cdhv2;
                        multicontent.Add(content2);
                        Debug.WriteLine("XLogEntry: " + adjusted_entry_string);

                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();

                        if (xlogattachments != null)
                        {
                            foreach (GHPostAttachment attachment in xlogattachments)
                            {
                                string fullFilePath = attachment.FullPath;
                                bool fileexists = File.Exists(fullFilePath);
                                if (fileexists)
                                {
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    FileStream stream = new FileStream(fullFilePath, FileMode.Open);
                                    StreamContent content5 = new StreamContent(stream);
                                    filestreams.Add(stream);
                                    contents.Add(content5);
                                    ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                                    cdhv5.Name = attachment.ContentType == "text/plain" ? "PlainTextDumpLog" : attachment.ContentType == "text/html" ? "HtmlDumpLog" : "GameData";
                                    cdhv5.FileName = filename;
                                    content5.Headers.ContentDisposition = cdhv5;
                                    multicontent.Add(content5);
                                    Debug.WriteLine("XLog entry, file added: " + cdhv5.Name + ", " + fullFilePath);
                                }
                            }
                        }
                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(string.IsNullOrEmpty(xlogentry_string) ? 15000 : xlogattachments == null || xlogattachments.Count == 0 ? 10000 : 120000);
                            string responseContent = "";
                            //string htmlrequest = await multicontent.ReadAsStringAsync();
                            //Debug.WriteLine(htmlrequest);

                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                {
                                    responseContent = await response.Content.ReadAsStringAsync();
                                    Debug.WriteLine("XLog entry response content:");
                                    Debug.WriteLine(responseContent);
                                    try
                                    {
                                        LogPostResponseInfo resInfo = JsonConvert.DeserializeObject<LogPostResponseInfo>(responseContent);
                                        res.PostResponseInfo = resInfo;
                                    }
                                    catch (Exception ex)
                                    {
                                        Debug.WriteLine(ex.Message);
                                    }
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine("Exception occurred while sending XLog entry: " + ex.Message);
                                res.IsSuccess = false;
                                res.IsException = true;
                                res.Message = ex.Message;
                            }

                            XlogCredentialsIncorrect = false;
                            if (res.IsSuccess)
                            {
                                SetXlogUserNameVerified(true, username, password);
                                MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication successful" : "XLog entry successfully sent") + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + ")");
                            }
                            else
                            {
                                Debug.WriteLine("Sending " + (string.IsNullOrEmpty(xlogentry_string) ? "server authentication" : "XLog entry") + " failed. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                    SetXlogUserNameVerified(false, null, null);
                                if (res.StatusCode == HttpStatusCode.Forbidden)
                                    XlogCredentialsIncorrect = true;
                            }

                            if (!res.IsSuccess && !is_from_queue && !string.IsNullOrWhiteSpace(xlogentry_string))
                            {
                                MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication failed." : "Sending XLog entry failed.") + " Writing the send request to disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveXLogEntryToDisk(status_type, status_datatype, xlogentry_string, xlogattachments);
                            }
                        }
                        content1.Dispose();
                        content2.Dispose();
                        content3.Dispose();
                        content4.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                        multicontent.Dispose();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.IsSuccess = false;
                res.IsException = true;
                res.Message = e.Message;
            }
            if (xlogattachments != null)
            {
                if (res.IsSuccess)
                {
                    foreach (var attachment in xlogattachments)
                    {
                        if (attachment.IsTemporary)
                        {
                            try
                            {
                                File.Delete(attachment.FullPath);
                            }
                            catch (Exception e)
                            {
                                Debug.WriteLine(e.Message);
                            }
                        }
                    }
                }
                xlogattachments.Clear();
            }
            return res;
        }

        public const string SilentMessageValue = "";
        public static async Task<SendResult> SendSaveFileTrackingSaveRequest(Page displayPage, long timeStamp, string fileName, long fileLength, string sha256hash, string specialConflictMessage = null, string specialConflictTitle = null)
        {
            SendResult res;
            bool tryAgain;
            do
            {
                tryAgain = false;
                res = new SendResult();
                try
                {
                    string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/create");
                    Debug.WriteLine("Save File Tracking address: " + postaddress);
                    if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                    {
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            string username = XlogUserName;
                            string password = XlogPassword;
                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            StringContent content2 = new StringContent(timeStamp.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "TimeStamp";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("TimeStamp: " + timeStamp);

                            StringContent content5 = new StringContent(fileLength.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "FileLength";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("FileLength: " + fileLength);

                            StringContent content6 = new StringContent(sha256hash, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "Sha256";
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Sha256: " + sha256hash);

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                string responseContent = "";

                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        responseContent = await response.Content.ReadAsStringAsync();
                                        Debug.WriteLine("Save file tracking on save, entry response content:");
                                        Debug.WriteLine(responseContent);
                                        res.Message = responseContent;
                                        res.IsSuccess = response.IsSuccessStatusCode;
                                        res.HasHttpStatusCode = true;
                                        res.StatusCode = response.StatusCode;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending save file tracking information to the server after saving the game: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                    res.IsSuccess = false;
                                    res.IsException = true;
                                    res.Message = ex.Message;
                                }

                                XlogCredentialsIncorrect = false;
                                if (res.IsSuccess)
                                {
                                    SetXlogUserNameVerified(true, username, password);
                                    MaybeWriteGHLog("Save file tracking on save successfully sent");
                                    bool writeAgain = false;
                                    do
                                    {
                                        try
                                        {
                                            File.WriteAllText(fileName + GHConstants.SaveFileTrackingSuffix, res.Message);
                                        }
                                        catch (Exception ex)
                                        {
                                            Debug.WriteLine(ex.Message);
                                            writeAgain = await DisplayMessageBox(displayPage, "Tracking File Write Exception", "Could not write the tracking file \'" + fileName + GHConstants.SaveFileTrackingSuffix + "\'. Please check that you have enough disk space available. Exception: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                            res.IsSuccess = false;
                                            res.IsException = true;
                                            res.Message = ex.Message;
                                        }
                                    } while (writeAgain);
                                }
                                else
                                {
                                    if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.NotFound)
                                        tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Server Unavailable", "Save file tracking server is not available for recording save file information.\n\nTry again?", "Yes", "No");
                                    else
                                    {
                                        if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                            SetXlogUserNameVerified(false, null, null);
                                        if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Forbidden)
                                            XlogCredentialsIncorrect = true;

                                        if (!XlogCredentialsIncorrect && XlogUserNameVerified)
                                        {
                                            if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Conflict)
                                            {
                                                if (specialConflictMessage != null)
                                                {
                                                    if (specialConflictMessage != SilentMessageValue) /* Not silent */
                                                        await DisplayMessageBox(displayPage, specialConflictTitle ?? "Save File Recorded Before", specialConflictMessage, "OK");
                                                }
                                                else
                                                {
                                                    await DisplayMessageBox(displayPage, "Save File Recorded Before", "Information of this save file has already been recorded on the server before and cannot be recorded more than once. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                }
                                            }
                                            else
                                                tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Error", "Sending save file tracking information to the server failed. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                        }
                                        else if (XlogCredentialsIncorrect)
                                            await DisplayMessageBox(displayPage, "Save File Tracking Credentials Error", "Sending save file tracking information to the server failed, likely due to incorrect credentials. Please check your user name and password. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                        else
                                            await DisplayMessageBox(displayPage, "Save File Tracking Error", "Sending save file tracking information to the server failed. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                    }
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content6.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                    await DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending save file tracking information to the server after saving the game: " + ex.Message, "OK");
                    res.IsSuccess = false;
                    res.IsException = true;
                    res.Message = ex.Message;
                }
            } while (tryAgain);
            return res;
        }

        public static async Task<SendResult> SendSaveFileTrackingLoadRequest(Page displayPage, long timeStamp, string fileName, long fileLength, string sha256hash, string specialConflictMessage = null, string specialConflictTitle = null)
        {
            SendResult res;
            bool tryAgain;
            do
            {
                tryAgain = false;
                res = new SendResult();
                try
                {
                    string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/use");
                    Debug.WriteLine("Save File Tracking address: " + postaddress);
                    if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                    {
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            string encryptedId = "";
                            encryptedId = File.ReadAllText(fileName + GHConstants.SaveFileTrackingSuffix);
                            StringContent content0 = new StringContent(encryptedId, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv0 = new ContentDispositionHeaderValue("form-data");
                            cdhv0.Name = "EncryptedId";
                            content0.Headers.ContentDisposition = cdhv0;
                            multicontent.Add(content0);
                            Debug.WriteLine("EncryptedId: " + encryptedId);

                            string username = XlogUserName;
                            string password = XlogPassword;
                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            StringContent content2 = new StringContent(timeStamp.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "TimeStamp";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("TimeStamp: " + timeStamp);

                            StringContent content5 = new StringContent(fileLength.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "FileLength";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("FileLength: " + fileLength);

                            StringContent content6 = new StringContent(sha256hash, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "Sha256";
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Sha256: " + sha256hash);

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                string responseContent = "";

                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        responseContent = await response.Content.ReadAsStringAsync();
                                        Debug.WriteLine("Save file tracking on save, entry response content:");
                                        Debug.WriteLine(responseContent);
                                        res.Message = responseContent;
                                        res.IsSuccess = response.IsSuccessStatusCode;
                                        res.HasHttpStatusCode = true;
                                        res.StatusCode = response.StatusCode;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending a save file tracking request upon loading a saved game: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                    res.IsSuccess = false;
                                    res.IsException = true;
                                    res.Message = ex.Message;
                                }

                                XlogCredentialsIncorrect = false;
                                if (res.IsSuccess)
                                {
                                    SetXlogUserNameVerified(true, username, password);
                                    MaybeWriteGHLog("Save file tracking on load successful");
                                }
                                else
                                {
                                    if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.NotFound)
                                        tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Server Unavailable", "Save file tracking server is not available for verifying the save file.\n\nTry again?", "Yes", "No");
                                    else if (res.HasHttpStatusCode && GHSaveFileTrackingResults.IsRejection(res.StatusCode))
                                    {
                                        bool isSilent = specialConflictMessage == SilentMessageValue;
                                        SendResult check = new SendResult();
                                        if (GHSaveFileTrackingResults.NeedsCredentialCheck(res.StatusCode))
                                        {
                                            MaybeWriteGHLog("Save file tracking on load answered " + (int)res.StatusCode + " (" + res.Message + "); checking the credentials");
                                            /* Sets the credential flags from its own result */
                                            check = await SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                                        }

                                        SaveFileTrackingRejection outcome = GHSaveFileTrackingResults.Decide(res.StatusCode, check.IsSuccess, check.HasHttpStatusCode, check.StatusCode, isSilent);
                                        MaybeWriteGHLog("Save file tracking on load: " + outcome + ": " + res.Message);
                                        switch (outcome)
                                        {
                                            case SaveFileTrackingRejection.SaveFileNotAccepted:
                                                await DisplayMessageBox(displayPage, "Save File Not Accepted",
                                                    "The server did not accept this save file. Your user name and password are correct, but the save file does not match what the server recorded when the game was saved. This happens when the save file was changed or replaced after saving, or when the game was saved while you were signed in with another GnollHack account."
                                                    + "\n\nTo keep this save file tracked, answer No to the next question. You will return to the main menu. If you saved the game with another account, switch to that account in Settings, then load the game again."
                                                    + "\n\nStatus Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                break;
                                            case SaveFileTrackingRejection.SaveFileNotAcceptedSilently:
                                                break;
                                            case SaveFileTrackingRejection.CredentialsRefused:
                                                await DisplayMessageBox(displayPage, "Credentials Error", "Sending a save file tracking verification request to the server upon loading a saved game failed, likely due to incorrect credentials provided to the server. Please check your user name and password. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                break;
                                            case SaveFileTrackingRejection.CheckFailed:
                                            default:
                                                tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                                break;
                                        }
                                    }
                                    else
                                    {
                                        if (!XlogCredentialsIncorrect && XlogUserNameVerified)
                                        {
                                            if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Conflict)
                                            {
                                                if (specialConflictMessage != null)
                                                {
                                                    if (specialConflictMessage != "") /* Not silent */
                                                        await DisplayMessageBox(displayPage, "Save File Loaded Before", specialConflictMessage, "OK");
                                                }
                                                else
                                                {
                                                    await DisplayMessageBox(displayPage, "Save File Loaded Before", "This save file has already been loaded before and cannot be loaded more than once. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                }
                                            }
                                            else
                                                tryAgain = await DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                        }
                                        else
                                            await DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                    }
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content6.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                    await DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending a save file tracking verification request upon loading a saved game: " + ex.Message, "OK");
                    res.IsSuccess = false;
                    res.IsException = true;
                    res.Message = ex.Message;
                }
            } while (tryAgain);
            return res;
        }

        /* Sends api/savefiletracking/use with no message box and no retry; leaves the credential flags as they are */
        public static async Task<SendResult> SendSaveFileTrackingUseSilentlyAsync(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/use");
                if (postaddress == null || postaddress.Length <= 8 || postaddress.Substring(0, 8) != "https://" || !Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    res.Message = "Save file tracking address is not available.";
                    return res;
                }

                string encryptedId = File.ReadAllText(fileName + GHConstants.SaveFileTrackingSuffix);
                using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                using (MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary"))
                {
                    AddSaveFileTrackingFormField(multicontent, "EncryptedId", encryptedId);
                    AddSaveFileTrackingFormField(multicontent, "UserName", XlogUserName);
                    AddSaveFileTrackingFormField(multicontent, "Password", XlogPassword);
                    AddSaveFileTrackingFormField(multicontent, "AntiForgeryToken", XlogAntiForgeryToken);
                    AddSaveFileTrackingFormField(multicontent, "TimeStamp", timeStamp.ToString());
                    AddSaveFileTrackingFormField(multicontent, "FileLength", fileLength.ToString());
                    AddSaveFileTrackingFormField(multicontent, "Sha256", sha256hash);

                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent))
                    {
                        res.Message = await response.Content.ReadAsStringAsync();
                        res.IsSuccess = response.IsSuccessStatusCode;
                        res.HasHttpStatusCode = true;
                        res.StatusCode = response.StatusCode;
                    }
                }
            }
            catch (Exception ex)
            {
                res.IsSuccess = false;
                res.IsException = true;
                res.Message = ex.Message;
            }
            return res;
        }

        private static void AddSaveFileTrackingFormField(MultipartFormDataContent multicontent, string name, string value)
        {
            StringContent content = new StringContent(value ?? "", Encoding.UTF8, "text/plain");
            ContentDispositionHeaderValue cdhv = new ContentDispositionHeaderValue("form-data");
            cdhv.Name = name;
            content.Headers.ContentDisposition = cdhv;
            multicontent.Add(content);
        }

        public static int GetPortSecurityLevel()
        {
            if (IsiOS || IsAndroid)
            {
                return 10;
            }
            else
            {
                return 0;
            }
        }

        public static string GetStoreString()
        {
            if (IsAndroid)
                return "google";
            else if (IsiOS)
                return "apple";
            else if (IsWindows)
            {
                if (IsPackaged)
                {
                    if (IsNoStore)
                        return "packaged";
                    else
                        return "microsoft";
                }
                else
                {
                    if (IsSteam)
                    {
                        if (IsPlaytest)
                            return "steam-playtest";
                        else
                            return "steam";
                    }
                    else if (IsNoStore)
                        return "unpackaged";
                    else
                        return "none";
                }
            }
            else if (IsLinux)
            {
                if (IsPlaytest)
                    return "steam-playtest";
                else if (IsSteam)
                    return "steam";
                else if (IsAppImage)
                    return "packaged";
                else
                    return "unpackaged";
            }
            else if (IsMacOS)
            {
                if (IsPlaytest)
                    return "steam-playtest";
                else if (IsSteam)
                    return "steam";
                else if (IsMacAppBundle)
                    return "packaged";
                else
                    return "unpackaged";
            }
            return "unknown";
        }

        public static void SaveXLogEntryToDisk(int status_type, int status_datatype, string xlogentry_string, List<GHPostAttachment> xlogattachments)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.XlogPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.XlogPostFileNamePrefix + id + GHConstants.XlogPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(1, true, status_type, status_datatype, xlogentry_string, xlogattachments != null ? xlogattachments : new List<GHPostAttachment>(), false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                        MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication request" : "XLog entry send request") + " written to the queue on disk: " + targetfilepath);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the " + (string.IsNullOrEmpty(xlogentry_string) ? "server authentication request" : "XLog entry send request") + " to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static async Task<SendResult> SendForumPost(bool is_game_status, string message, int status_type, int status_datatype, List<GHPostAttachment> forumpostattachments, bool forcesend, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = is_game_status ? GHApp.GameStatusPostAddress : GHApp.DiagnosticDataPostAddress;
                string relayaddress = ForumPostRelayAddress;
                bool viaRelay = relayaddress != null && postaddress == relayaddress;
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        HttpContent content = null;
                        StringContent content1 = null;
                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();
                        bool hasAttachments = forumpostattachments != null && forumpostattachments.Count > 0;
                        if (hasAttachments || viaRelay)
                        {
                            string json;
                            if (hasAttachments)
                            {
                                DiscordWebHookPostWithAttachment post = new DiscordWebHookPostWithAttachment(message);
                                foreach (GHPostAttachment attachment in forumpostattachments)
                                {
                                    string fullFilePath = attachment.FullPath;
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    if (File.Exists(fullFilePath))
                                        post.AddAttachment(attachment.Description, filename);
                                }
                                json = JsonConvert.SerializeObject(post);
                            }
                            else
                            {
                                json = JsonConvert.SerializeObject(new DiscordWebHookPost(message));
                            }
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");
                            if (viaRelay)
                            {
                                /* The relay takes no credentials */
                                AddSaveFileTrackingFormField(multicontent, "Kind", is_game_status ? "game" : "diagnostic");
                                AddSaveFileTrackingFormField(multicontent, "AntiForgeryToken", XlogAntiForgeryToken);
                            }
                            content1 = new StringContent(json, Encoding.UTF8, "application/json");
                            ContentDispositionHeaderValue cdhv = new ContentDispositionHeaderValue("form-data");
                            cdhv.Name = "payload_json";
                            content1.Headers.ContentDisposition = cdhv;
                            multicontent.Add(content1);
                            int aidx = 0;
                            foreach (GHPostAttachment attachment in hasAttachments ? forumpostattachments : new List<GHPostAttachment>())
                            {
                                string fullFilePath = attachment.FullPath;
                                bool fileexists = File.Exists(fullFilePath);
                                if (fileexists)
                                {
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    var stream = new FileStream(fullFilePath, FileMode.Open);
                                    StreamContent content2 = new StreamContent(stream);
                                    filestreams.Add(stream);
                                    contents.Add(content2);
                                    ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                                    cdhv2.Name = "files[" + aidx + "]";
                                    cdhv2.FileName = filename;
                                    content2.Headers.ContentDisposition = cdhv2;
                                    content2.Headers.ContentType = new MediaTypeHeaderValue(attachment.ContentType);
                                    multicontent.Add(content2);
                                    aidx++;
                                }
                            }
                            content = multicontent;
                        }
                        else
                        {
                            DiscordWebHookPost post = new DiscordWebHookPost(message);
                            string json = JsonConvert.SerializeObject(post);
                            content = new StringContent(json, Encoding.UTF8, "application/json");
                        }

                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(is_game_status || forumpostattachments == null || forumpostattachments.Count == 0 ? 10000 : 120000);
                            string responseContent = "";

                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, content, cts.Token))
                                {
                                    responseContent = await response.Content.ReadAsStringAsync();
                                    Debug.WriteLine(responseContent);
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex.Message);
                                res.IsSuccess = false;
                                res.Message = ex.Message;
                            }

                            if (res.IsSuccess)
                            {
                                MaybeWriteGHLog("Forum post successfully sent" + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + ")");
                            }

                            if (!res.IsSuccess && !is_from_queue)
                            {
                                MaybeWriteGHLog("Forum post send request redirected to the queue on disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveForumPostToDisk(is_game_status, status_type, status_datatype, message, forumpostattachments, forcesend);
                            }
                        }
                        if (content1 != null)
                            content1.Dispose();
                        if (content != null)
                            content.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                    }
                }
                else if (is_from_queue)
                {
                    /* Without an address the post could never be sent, so the queue entry is dropped */
                    MaybeWriteGHLog("Forum post dropped from the post queue: no post address is available.");
                    res.IsSuccess = true;
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.Message = e.Message;
            }

            if (forumpostattachments != null)
            {
                if (res.IsSuccess)
                {
                    foreach (var attachment in forumpostattachments)
                    {
                        if (attachment.IsTemporary)
                        {
                            try
                            {
                                File.Delete(attachment.FullPath);
                            }
                            catch (Exception e)
                            {
                                Debug.WriteLine(e.Message);
                            }
                        }
                    }
                }
                forumpostattachments.Clear();
            }

            return res;
        }

        public static void SaveForumPostToDisk(bool is_game_status, int status_type, int status_datatype, string message, List<GHPostAttachment> forumpostattachments, bool forcesend)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.ForumPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                GHApp.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.ForumPostFileNamePrefix + id + GHConstants.ForumPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(0, is_game_status, status_type, status_datatype, message, forumpostattachments != null ? forumpostattachments : new List<GHPostAttachment>(), forcesend);
                        string json = JsonConvert.SerializeObject(fp);
                        sw.Write(json);
                        MaybeWriteGHLog("Forum post send request written to the queue on disk: " + targetfilepath);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the forum post send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }
        public static void SaveBonesDeletionToDisk(string bones_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.GeneralTaskQueueDirectory);
            if (!Directory.Exists(targetpath))
                CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.BonesDeleteFileNamePrefix + id + GHConstants.BonesDeleteFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHBonesDeletion bd = new GHBonesDeletion(bones_filename);
                        string json = JsonConvert.SerializeObject(bd);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Bones file deletion request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the bones file deletion request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static async Task<SendResult> SendBonesFile(string bones_filename, int status_type, int status_datatype, bool is_from_queue)
        {
            SendResult res = new SendResult();
            bool didReceiveBonesFile = false;
            bool didWriteBonesFileSuccessfully = false;
            string receivedBonesServerFilePath = null;
            try
            {
                string username = XlogUserName;
                string password = XlogPassword;
                string postaddress = BonesPostAddress;
                Debug.WriteLine("BonesPostAddress: " + postaddress);
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                        StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                        cdhv1.Name = "UserName";
                        content1.Headers.ContentDisposition = cdhv1;
                        multicontent.Add(content1);
                        Debug.WriteLine("UserName: " + username);

                        StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                        cdhv3.Name = "Password";
                        content3.Headers.ContentDisposition = cdhv3;
                        multicontent.Add(content3);
                        Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                        StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                        cdhv4.Name = "AntiForgeryToken";
                        content4.Headers.ContentDisposition = cdhv4;
                        multicontent.Add(content4);
                        Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                        string convertedUsers = (BonesUserListIsBlack ? "!" : "") + BonesAllowedUsers.Trim();
                        StringContent content7 = new StringContent(convertedUsers, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv7 = new ContentDispositionHeaderValue("form-data");
                        cdhv7.Name = "AllowedUsers";
                        content7.Headers.ContentDisposition = cdhv7;
                        multicontent.Add(content7);
                        Debug.WriteLine("AllowedUsers: " + convertedUsers);

                        StringContent content2 = new StringContent("SendBonesFile", Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                        cdhv2.Name = "Command";
                        content2.Headers.ContentDisposition = cdhv2;
                        multicontent.Add(content2);
                        Debug.WriteLine("Command: SendBonesFile");

                        StringContent content5 = new StringContent(status_type.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                        cdhv5.Name = "Data";
                        content5.Headers.ContentDisposition = cdhv5;
                        multicontent.Add(content5);
                        Debug.WriteLine("Data: " + status_type.ToString());

                        StringContent contentE1 = new StringContent(DeviceInfo.Platform.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve1 = new ContentDispositionHeaderValue("form-data");
                        cdhve1.Name = "Platform";
                        contentE1.Headers.ContentDisposition = cdhve1;
                        multicontent.Add(contentE1);
                        Debug.WriteLine("Platform: " + DeviceInfo.Platform.ToString());

                        StringContent contentE2 = new StringContent(DeviceInfo.VersionString, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve2 = new ContentDispositionHeaderValue("form-data");
                        cdhve2.Name = "PlatformVersion";
                        contentE2.Headers.ContentDisposition = cdhve2;
                        multicontent.Add(contentE2);
                        Debug.WriteLine("PlatformVersion: " + DeviceInfo.VersionString);

                        StringContent contentE3 = new StringContent(GHConstants.PortName, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve3 = new ContentDispositionHeaderValue("form-data");
                        cdhve3.Name = "Port";
                        contentE3.Headers.ContentDisposition = cdhve3;
                        multicontent.Add(contentE3);
                        Debug.WriteLine("Port: " + GHConstants.PortName);

                        StringContent contentE4 = new StringContent(GetPortVersionString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve4 = new ContentDispositionHeaderValue("form-data");
                        cdhve4.Name = "PortVersion";
                        contentE4.Headers.ContentDisposition = cdhve4;
                        multicontent.Add(contentE4);
                        Debug.WriteLine("PortVersion: " + GetPortVersionString());

                        StringContent contentE5 = new StringContent(GetPortBuildString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve5 = new ContentDispositionHeaderValue("form-data");
                        cdhve5.Name = "PortBuild";
                        contentE5.Headers.ContentDisposition = cdhve5;
                        multicontent.Add(contentE5);
                        Debug.WriteLine("PortBuild: " + GetPortBuildString());

                        StringContent contentE6 = new StringContent(GHApp.GHVersionNumber.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve6 = new ContentDispositionHeaderValue("form-data");
                        cdhve6.Name = "VersionNumber";
                        contentE6.Headers.ContentDisposition = cdhve6;
                        multicontent.Add(contentE6);
                        Debug.WriteLine("VersionNumber: " + GHApp.GHVersionNumber.ToString());

                        StringContent contentE7 = new StringContent(GHApp.GHVersionCompatibility.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve7 = new ContentDispositionHeaderValue("form-data");
                        cdhve7.Name = "VersionCompatibilityNumber";
                        contentE7.Headers.ContentDisposition = cdhve7;
                        multicontent.Add(contentE7);
                        Debug.WriteLine("VersionCompatibilityNumber: " + GHApp.GHVersionCompatibility.ToString());

                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();

                        string full_filepath = Path.Combine(GHPath, bones_filename);
                        bool fileexists = File.Exists(full_filepath);
                        if (fileexists)
                        {
                            FileInfo fileinfo = new FileInfo(full_filepath);
                            string filename = fileinfo.Name;
                            FileStream stream = new FileStream(full_filepath, FileMode.Open);
                            StreamContent content6 = new StreamContent(stream);
                            filestreams.Add(stream);
                            contents.Add(content6);
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "BonesFile";
                            cdhv6.FileName = filename;
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Bones file added: " + cdhv6.Name + ", " + bones_filename);
                        }
                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(string.IsNullOrEmpty(bones_filename) ? 10000 : 120000);
                            byte[] bytearray = null;
                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                {
                                    if (response.Content.Headers.ContentType.MediaType == "application/octet-stream")
                                        bytearray = await response.Content.ReadAsByteArrayAsync();
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                    if (res.IsSuccess)
                                    {
                                        MaybeWriteGHLog("Bones file successfully sent" + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + "): " + full_filepath);
                                        if (res.StatusCode == HttpStatusCode.OK)
                                        {
                                            // Delete sent file first on OK status code
                                            try
                                            {
                                                File.Delete(full_filepath);
                                                MaybeWriteGHLog("Deleted the sent bones file: " + full_filepath);
                                            }
                                            catch (Exception ex)
                                            {
                                                MaybeWriteGHLog("Deleting the sent bones file from client failed: " + ex.Message);
                                                SaveBonesDeletionToDisk(bones_filename);
                                            }
                                        }
                                        else
                                        {
                                            Debug.WriteLine("Not deleting the sent bones file because status code was " + (int)res.StatusCode + " (" + res.StatusCode.ToString() + ")");
                                        }

                                        //We may or may not have received another bones file in return
                                        if (bytearray != null && bytearray.Length > 0)
                                        {
                                            MaybeWriteGHLog("Bones file received from the server. Writing the bones file to disk.");
                                            didReceiveBonesFile = true;
                                            Debug.WriteLine("Response Headers: " + response.Headers.ToString());
                                            if (response.Headers.TryGetValues("X-GH-OriginalFileName", out IEnumerable<string> origFileNames))
                                            {
                                                if (origFileNames != null)
                                                {
                                                    List<string> list = origFileNames.ToList();
                                                    if (list.Count > 0)
                                                    {
                                                        string filename = list[0];
                                                        if (!string.IsNullOrWhiteSpace(filename))
                                                        {
                                                            string savepath = GHBonesFiles.GetSavePathInside(GHPath, filename);
                                                            if (savepath == null)
                                                                MaybeWriteGHLog("Received bones file name is not a valid bones file name: " + GHBonesFiles.FormatForLog(filename) + ". Ignoring the received bones file.");
                                                            else if (!File.Exists(savepath))
                                                            {
                                                                Debug.WriteLine("Starting writing bones byte array into file: " + savepath);
                                                                try
                                                                {
                                                                    await GHBonesFiles.WriteNewFileAsync(savepath, bytearray);
                                                                    didWriteBonesFileSuccessfully = true;

                                                                    if (response.Headers.TryGetValues("X-GH-BonesFilePath", out IEnumerable<string> bonesfilepathienum))
                                                                    {
                                                                        var bonesfilepathlist = bonesfilepathienum.ToList();
                                                                        if (bonesfilepathlist.Count > 0)
                                                                            receivedBonesServerFilePath = bonesfilepathlist[0];
                                                                    }
                                                                }
                                                                catch (Exception ex)
                                                                {
                                                                    MaybeWriteGHLog("Writing the received bones file " + savepath + " to disk failed: " + ex.Message);
                                                                }
                                                            }
                                                            else
                                                                MaybeWriteGHLog("Bones file already exists: " + savepath + ". Ignoring the received bones file.");
                                                        }
                                                        else
                                                            MaybeWriteGHLog("Bones file name is null or empty.");
                                                    }
                                                    else
                                                        MaybeWriteGHLog("Bones original file name list is empty in the server response.");
                                                }
                                                else
                                                    MaybeWriteGHLog("Bones original file name list is null in the server response.");
                                            }
                                            else
                                                MaybeWriteGHLog("Bones original file name header could not be found in the server response.");
                                        }
                                        else
                                        {
                                            MaybeWriteGHLog("No bones file received from the server: Bones byte array was null or empty.");
                                            string str = "";
                                            try
                                            {
                                                str = await response.Content.ReadAsStringAsync();
                                            }
                                            catch (Exception ex)
                                            {
                                                MaybeWriteGHLog("Reading bones response content failed: " + ex.Message);
                                            }
                                            MaybeWriteGHLog("Bones response content: " + str);
                                        }
                                    }
                                    else
                                    {
                                        MaybeWriteGHLog("Sending the bones file " + full_filepath + " failed. No bones file received in exchange. (" + (int)res.StatusCode + ", Message: " + res.Message + ")");
                                        string str = "";
                                        try
                                        {
                                            str = await response.Content.ReadAsStringAsync();
                                        }
                                        catch (Exception ex)
                                        {
                                            MaybeWriteGHLog("Reading bones response content failed: " + ex.Message);
                                        }
                                        Debug.WriteLine("Bones response content: " + str);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine("Exception occurred while sending bones file: " + ex.Message);
                                res.IsSuccess = false;
                                res.Message = ex.Message;
                            }

                            XlogCredentialsIncorrect = false;
                            if (res.IsSuccess)
                            {
                                SetXlogUserNameVerified(true, username, password);
                                MaybeWriteGHLog("Bones file exchange successfully completed. (" + (int)res.StatusCode + ")");
                            }
                            else
                            {
                                Debug.WriteLine("Sending bones file failed. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                    SetXlogUserNameVerified(false, null, null);
                                if (res.StatusCode == HttpStatusCode.Forbidden)
                                    XlogCredentialsIncorrect = true;
                            }

                            if (!res.IsSuccess && !is_from_queue && !string.IsNullOrWhiteSpace(bones_filename))
                            {
                                MaybeWriteGHLog("Bones file send request redirected to the queue on disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveBonesPostToDisk(status_type, status_datatype, bones_filename);
                            }
                        }
                        content1.Dispose();
                        content2.Dispose();
                        content3.Dispose();
                        content4.Dispose();
                        content5.Dispose();
                        content7.Dispose();
                        contentE1.Dispose();
                        contentE2.Dispose();
                        contentE3.Dispose();
                        contentE4.Dispose();
                        contentE5.Dispose();
                        contentE6.Dispose();
                        contentE7.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                        multicontent.Dispose();
                    }
                }
                if (didReceiveBonesFile)
                {
                    if (didWriteBonesFileSuccessfully && receivedBonesServerFilePath != null)
                    {
                        // Confirm with server that the file was successfully written to disk
                        Debug.WriteLine("Starting confirming received bones file");
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            string convertedUsers = (BonesUserListIsBlack ? "!" : "") + BonesAllowedUsers;
                            StringContent content7 = new StringContent(convertedUsers, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv7 = new ContentDispositionHeaderValue("form-data");
                            cdhv7.Name = "AllowedUsers";
                            content7.Headers.ContentDisposition = cdhv7;
                            multicontent.Add(content7);
                            Debug.WriteLine("AllowedUsers: " + convertedUsers);

                            StringContent content2 = new StringContent("ConfirmReceipt", Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "Command";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("Command: ConfirmReceipt");

                            StringContent content5 = new StringContent(receivedBonesServerFilePath, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "Data";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("Data: " + receivedBonesServerFilePath);

                            StringContent contentE1 = new StringContent(DeviceInfo.Platform.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve1 = new ContentDispositionHeaderValue("form-data");
                            cdhve1.Name = "Platform";
                            contentE1.Headers.ContentDisposition = cdhve1;
                            multicontent.Add(contentE1);
                            Debug.WriteLine("Platform: " + DeviceInfo.Platform.ToString());

                            StringContent contentE2 = new StringContent(DeviceInfo.VersionString, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve2 = new ContentDispositionHeaderValue("form-data");
                            cdhve2.Name = "PlatformVersion";
                            contentE2.Headers.ContentDisposition = cdhve2;
                            multicontent.Add(contentE2);
                            Debug.WriteLine("PlatformVersion: " + DeviceInfo.VersionString);

                            StringContent contentE3 = new StringContent(GHConstants.PortName, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve3 = new ContentDispositionHeaderValue("form-data");
                            cdhve3.Name = "Port";
                            contentE3.Headers.ContentDisposition = cdhve3;
                            multicontent.Add(contentE3);
                            Debug.WriteLine("Port: " + GHConstants.PortName);

                            StringContent contentE4 = new StringContent(GetPortVersionString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve4 = new ContentDispositionHeaderValue("form-data");
                            cdhve4.Name = "PortVersion";
                            contentE4.Headers.ContentDisposition = cdhve4;
                            multicontent.Add(contentE4);
                            Debug.WriteLine("PortVersion: " + GetPortVersionString());

                            StringContent contentE5 = new StringContent(GetPortBuildString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve5 = new ContentDispositionHeaderValue("form-data");
                            cdhve5.Name = "PortBuild";
                            contentE5.Headers.ContentDisposition = cdhve5;
                            multicontent.Add(contentE5);
                            Debug.WriteLine("PortBuild: " + GetPortBuildString());

                            StringContent contentE6 = new StringContent(GHApp.GHVersionNumber.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve6 = new ContentDispositionHeaderValue("form-data");
                            cdhve6.Name = "VersionNumber";
                            contentE6.Headers.ContentDisposition = cdhve6;
                            multicontent.Add(contentE6);
                            Debug.WriteLine("VersionNumber: " + GHApp.GHVersionNumber.ToString());

                            StringContent contentE7 = new StringContent(GHApp.GHVersionCompatibility.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve7 = new ContentDispositionHeaderValue("form-data");
                            cdhve7.Name = "VersionCompatibilityNumber";
                            contentE7.Headers.ContentDisposition = cdhve7;
                            multicontent.Add(contentE7);
                            Debug.WriteLine("VersionCompatibilityNumber: " + GHApp.GHVersionCompatibility.ToString());

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        if (response.IsSuccessStatusCode)
                                        {
                                            MaybeWriteGHLog("Bones receipt confirmation of server bones file " + receivedBonesServerFilePath + " sent successfully (" + (int)response.StatusCode + ").");
                                        }
                                        else
                                        {
                                            Debug.WriteLine("Sending bones receipt confirmation failed. Status code: " + (int)response.StatusCode + " (" + response.StatusCode.ToString() + ")");
                                            string str = "";
                                            try
                                            {
                                                str = await response.Content.ReadAsStringAsync();
                                            }
                                            catch (Exception ex)
                                            {
                                                Debug.WriteLine("Reading the response content for the bones receipt confirmation failed: " + ex.Message);
                                            }
                                            Debug.WriteLine("Bones receipt confirmation response content: " + str);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine("Exception occurred while confirming received bones file (" + receivedBonesServerFilePath + "): " + ex.Message);
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content7.Dispose();
                            contentE1.Dispose();
                            contentE2.Dispose();
                            contentE3.Dispose();
                            contentE4.Dispose();
                            contentE5.Dispose();
                            contentE6.Dispose();
                            contentE7.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.Message = e.Message;
            }
            return res;
        }

        public static void SaveBonesPostToDisk(int status_type, int status_datatype, string bones_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.BonesPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.BonesPostFileNamePrefix + id + GHConstants.BonesPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(2, true, status_type, status_datatype, bones_filename, null, false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Bones file send request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the bones file send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static string GetAzureBlobStorageReplayContainerName()
        {
            ulong verCompat = GHReplayCompatibility;
            if (verCompat == 0)
                return GHConstants.AzureBlobStorageReplayContainerNamePrefix;
            return GHConstants.AzureBlobStorageReplayContainerNamePrefix + "-" + verCompat.ToString();
        }

        public static string GetAzureBlobStorageSaveTransferContainerName()
        {
            ulong verCompat = GHVersionCompatibility;
            if (verCompat == 0)
                return GHConstants.AzureBlobStorageSaveTransferContainerNamePrefix;
            return GHConstants.AzureBlobStorageSaveTransferContainerNamePrefix + "-" + verCompat.ToString();
        }

        private static CancellationTokenSource _uploadCts = null;
        public static async Task<SendResult> SendReplayFile(string replay_filename, int status_type, int status_datatype, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                if (!CanUploadReplays)
                {
                    /* Nothing can ever receive it, so the queue entry is dropped */
                    MaybeWriteGHLog("SendReplayFile: No GnollHack account or custom cloud storage; not uploading " + replay_filename);
                    res.IsSuccess = true;
                    return res;
                }

                string full_filepath = replay_filename;
                bool fileexists = File.Exists(full_filepath);
                if (fileexists)
                {
                    IGHCloudContainer container = GetCloudContainer(GHCloudArea.Replay);
                    string fileName = Path.GetFileName(full_filepath);
                    if (_uploadCts == null)
                        _uploadCts = new CancellationTokenSource();

                    try
                    {
                        MaybeWriteGHLog("SendReplayFile: UploadFromFileAsync: " + full_filepath);
                        await UploadFromFileAsync(container, null, fileName, full_filepath, _uploadCts.Token);
                        res.IsSuccess = true;
                    }
                    catch (GHCloudRefusedException ex)
                    {
                        res.HasHttpStatusCode = true;
                        res.StatusCode = (HttpStatusCode)ex.Status;
                        res.Message = ex.Message;
                        MaybeWriteGHLog("SendReplayFile: The server refused the upload (" + ex.Status + "): " + ex.Message);
                    }
                    catch (RequestFailedException ex)
                    {
                        res.HasHttpStatusCode = true;
                        res.StatusCode = (HttpStatusCode)ex.Status;
                        MaybeWriteGHLog("SendReplayFile: Storage request failed (" + ex.Status + ", " + ex.ErrorCode + ")");
                    }
                    catch (Exception ex)
                    {
                        MaybeWriteGHLog(ex.Message);
                    }

                    if (_uploadCts != null)
                    {
                        _uploadCts.Dispose();
                        _uploadCts = null;
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
            return res;
        }

        public static void SaveReplayPostToDisk(int status_type, int status_datatype, string replay_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.ReplayPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.ReplayPostFileNamePrefix + id + GHConstants.ReplayPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(3, true, status_type, status_datatype, replay_filename, null, false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Replay file send request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the replay file send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static string AddForumPostInfo(string message)
        {
            if (message == null)
                message = "";

            bool isCustomXlogServerLink = !string.IsNullOrWhiteSpace(CustomXlogPostLink) && !TournamentMode;
            string username = XlogUserName;
            if (PostingXlogEntries && !string.IsNullOrWhiteSpace(username) && XlogUserNameVerified)
                message = message + (isCustomXlogServerLink ? " {" : " [") + username + (isCustomXlogServerLink ? "}" : "]");

            string portver = GetPortVersionString();
            DevicePlatform platform = DeviceInfo.Platform;
            string platstr = platform.ToString();
            if (platstr == null)
                platstr = "";
            string platid;
            if (platstr.Length > 0)
                platid = platstr.Substring(0, 1).ToLower();
            else
                platid = "";

            if (IsWindows)
            {
                if (IsPackaged)
                {
                    if (IsNoStore)
                        platid += "p";
                    else
                        platid += "m";
                }
                else if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsNoStore)
                    platid += "u";
                else
                    platid += "n";
            }
            else if (IsLinux)
            {
                if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsAppImage)
                    platid += "p";
                else
                    platid += "u";
            }
            else if (IsMacOS)
            {
                if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsMacAppBundle)
                    platid += "p";
                else
                    platid += "u";
            }

            message = message + " [" + portver + platid + "]";
            return message;
        }

        public static string AddDiagnosticInfo(string info_str, int status_type)
        {
            if (info_str == null)
                info_str = "";

            string ver = GHApp.GHVersionString + " / " + GetPortVersionString() + " / " + GetPortBuildString();
            string manufacturer = DeviceInfo.Manufacturer;
            if (manufacturer.Length > 0)
                manufacturer = manufacturer.Substring(0, 1).ToUpper() + manufacturer.Substring(1);
            string device_model = manufacturer + " " + DeviceInfo.Model;
            string platform_with_version = DeviceInfo.Platform + " " + DeviceInfo.VersionString;
            if (IsPlaytest)
                platform_with_version += " Playtest";
            else if (IsSteam)
                platform_with_version += " Steam";

            ulong totalMemInBytes = TotalMemory;
            ulong totalMemInMB = (totalMemInBytes / 1024) / 1024;
            ulong freeDiskSpaceInBytes = PlatformService?.GetDeviceFreeDiskSpaceInBytes() ?? 0;
            ulong freeDiskSpaceInGB = ((freeDiskSpaceInBytes / 1024) / 1024) / 1024;
            ulong totalDiskSpaceInBytes = PlatformService?.GetDeviceTotalDiskSpaceInBytes() ?? 0;
            ulong totalDiskSpaceInGB = ((totalDiskSpaceInBytes / 1024) / 1024) / 1024;

            string totmem = totalMemInMB + " MB";
            string diskspace = freeDiskSpaceInGB + " GB" + " / " + totalDiskSpaceInGB + " GB";

            string player_name = TournamentMode ? LastUsedTournamentPlayerName : LastUsedPlayerName;
            if (string.IsNullOrEmpty(player_name))
                player_name = "Unknown player";
            string info = ver + ", " + platform_with_version + ", " + device_model + ", " + totmem + ", " + diskspace;

            switch (status_type)
            {
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_PANIC:
                    info_str = player_name + " - Panic: " + info_str + " [" + info + "]";
                    break;
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_IMPOSSIBLE:
                    info_str = player_name + " - Impossible: " + info_str + " [" + info + "]";
                    break;
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_CRITICAL:
                    info_str = player_name + " - Critical:\n" + info_str + "\n[" + info + "]";
                    break;
                default:
                    info_str = player_name + " - Diagnostics: " + info_str + " [" + info + "]";
                    break;
            }
            return info_str;
        }

        public static void MaybeWriteGHLog(string loggedtext, bool addBreadcrumb = false, string category = null, bool forceMessage = false)
        {
            if (string.IsNullOrWhiteSpace(loggedtext))
                return;

            if (addBreadcrumb)
                AddSentryBreadcrumb(loggedtext, category);

            if (forceMessage || DebugLogMessages)
                WriteGHLog(loggedtext);
            else
                Debug.WriteLine(loggedtext);
        }
        public static void MaybeWriteLowLevelGHLog(string loggedtext, bool addBreadcrumb = false, string category = null)
        {
            if (string.IsNullOrWhiteSpace(loggedtext))
                return;

            if (addBreadcrumb)
                AddSentryBreadcrumb(loggedtext, category);

            if (IsDebugLowLevelLoggingOn)
                WriteGHLog(loggedtext);
            else
                Debug.WriteLine(loggedtext);
        }

        /* Read by every canvas that shows a debug panel, and consumed by none of them:
           a dequeue would hand each message to whichever paint handler ran first and
           hide it from the others. */
        private static readonly object _screenLogLock = new object();
        private static readonly List<GHScreenLogEntry> _screenLogMessages = new List<GHScreenLogEntry>(GHConstants.MaxSavedScreenLogs);
        private static long _screenLogSequence = 0;

        public static void MaybeWriteScreenLog(string loggedText)
        {
            if (IsDebugScreenLoggingOn)
            {
                AppendScreenLog(loggedText);
            }
        }

        public static void MaybeWriteScreenLog(bool screenLogging, string loggedText)
        {
            if (screenLogging)
            {
                AppendScreenLog(loggedText);
            }
        }

        private static void AppendScreenLog(string loggedText)
        {
            lock (_screenLogLock)
            {
                if (_screenLogMessages.Count >= GHConstants.MaxSavedScreenLogs)
                    _screenLogMessages.RemoveAt(0);
                _screenLogMessages.Add(new GHScreenLogEntry { Time = DateTime.Now, Text = loggedText });
                _screenLogSequence++;
            }
        }

        /// <summary>
        /// Fills destination with the most recent maxLines entries and returns the
        /// sequence number they were taken at. Nothing is removed, so every canvas
        /// sees the whole log.
        /// </summary>
        public static long CopyRecentScreenLog(List<GHScreenLogEntry> destination, int maxLines)
        {
            if (destination == null)
                return 0;

            destination.Clear();
            lock (_screenLogLock)
            {
                int start = Math.Max(0, _screenLogMessages.Count - maxLines);
                for (int i = start; i < _screenLogMessages.Count; i++)
                    destination.Add(_screenLogMessages[i]);
                return _screenLogSequence;
            }
        }

        private static readonly object _ghlogLock = new object();
        public static void WriteGHLog(string loggedText)
        {
            try
            {
                Debug.WriteLine(loggedText);
                MaybeWriteScreenLog(loggedText);

                string logdir = Path.Combine(GHPath, GHConstants.AppLogDirectory);
                string logfullpath = Path.Combine(logdir, GHConstants.AppLogFileName);
                if (!Directory.Exists(logdir))
                {
                    CheckCreateDirectory(logdir);
                }
                lock (_ghlogLock)
                {
                    if (Directory.Exists(logdir))
                    {
                        if (File.Exists(logfullpath))
                        {
                            FileInfo fi = new FileInfo(logfullpath);
                            if (fi.Length > GHConstants.MaxGHLogSize)
                            {
                                string[] lines = File.ReadAllLines(logfullpath);
                                File.Delete(logfullpath);
                                List<string> halflines = new List<string>(lines.Length / 2 + 1);
                                for (int i = lines.Length / 2; i < lines.Length; i++)
                                {
                                    halflines.Add(lines[i]);
                                }
                                File.AppendAllLines(logfullpath, halflines);
                            }
                        }
                        var now = DateTime.Now;
                        File.AppendAllText(logfullpath, now.ToString("yyyy-MM-dd HH:mm:ss zzz") + ": "
                            + loggedText
                            + " [" + GetPortVersionString() + "]"
                            + Environment.NewLine);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        static Dictionary<ulong, ulong> _soundSourceIdDictionary = new Dictionary<ulong, ulong>();
        public static bool IsTimeStampedFunctionCall(byte cmd)
        {
            switch (cmd)
            {
                case (byte)RecordedFunctionID.GetEvent:
                case (byte)RecordedFunctionID.GetChar:
                case (byte)RecordedFunctionID.GetLine:
                case (byte)RecordedFunctionID.YnFunction:
                case (byte)RecordedFunctionID.SelectMenu:
                case (byte)RecordedFunctionID.DisplayWindow:
                case (byte)RecordedFunctionID.DisplayPopupText:
                case (byte)RecordedFunctionID.InitializeWindows:
                case (byte)RecordedFunctionID.ExitHack:
                    return true;
                default:
                    return false;
            }
        }

        public static void DeleteReplay(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                return;

            File.Delete(filePath);

            /* Delete also continuation files */
            FileInfo fi = new FileInfo(filePath);
            string dir = fi.DirectoryName;
            string fileName = fi.Name;
            if (fileName != null && fileName.StartsWith(GHConstants.ReplayFileNamePrefix))
            {
                bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                bool isZip = isGZip || isNormalZip;
                string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                if (subLen > 0 && Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir);
                    if (files != null)
                    {
                        foreach (string file in files)
                        {
                            if (file != null)
                            {
                                string contStart = GHConstants.ReplayContinuationFileNamePrefix + fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                FileInfo contFI = new FileInfo(file);
                                if (contFI != null && contFI.Name != null)
                                {
                                    /* Continuation files of the same kind go with the main file: zipped ones with a zipped file, unzipped ones with an unzipped file */
                                    bool sameKind = isZip ? file.EndsWith(usedZipSuffix) : file.EndsWith(GHConstants.ReplayFileNameSuffix);
                                    if (contFI.Name.StartsWith(contStart) && sameKind && File.Exists(file))
                                    {
                                        File.Delete(file);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public static string GetReplayFileName(ulong versionCode, long timeStampInBinary, int contNumber, string playerName, int firstTurn, bool newFormat)
        {
            return (contNumber > 0 ? GHConstants.ReplayContinuationFileNamePrefix : GHConstants.ReplayFileNamePrefix)
                + (playerName != null ? playerName + "-" : "")
                + (firstTurn >= 0 ? "T" + firstTurn + "-" : "")
                + (newFormat ? VersionNumberToFileNameSuffix(versionCode) : versionCode.ToString())
                + GHConstants.ReplayFileNameMiddleDivisor + (newFormat ? ((ulong)timeStampInBinary).ToString() : timeStampInBinary.ToString())
                + (contNumber > 0 ? (GHConstants.ReplayFileContinuationNumberDivisor + contNumber.ToString()) : "")
                + GHConstants.ReplayFileNameSuffix;
        }

        public static bool ValidateReplayFile(string replayFileName, out string out_str)
        {
            if (string.IsNullOrWhiteSpace(replayFileName))
            {
                out_str = "File name is null or whitespace.";
                return false;
            }

            if (!File.Exists(replayFileName))
            {
                out_str = "File " + replayFileName + " does not exist.";
                return false;
            }

            bool res = false;
            bool isGZip = replayFileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
            bool isNormalZip = replayFileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);

            try
            {
                using (FileStream fs = File.OpenRead(replayFileName))
                {
                    Stream dataStream = fs;
                    ZipArchive ziparch = null;

                    try
                    {
                        if (isGZip)
                        {
                            dataStream = new GZipStream(fs, CompressionMode.Decompress);
                        }
                        else if (isNormalZip)
                        {
                            ziparch = new ZipArchive(fs, ZipArchiveMode.Read);
                            if (ziparch.Entries.Count > 0)
                            {
                                dataStream = ziparch.Entries[0].Open();
                            }
                            else
                            {
                                throw new Exception("Zip archive is empty.");
                            }
                        }

                        using (BinaryReader br = new BinaryReader(dataStream, Encoding.UTF8, true))
                        {
                            /* Header */
                            ulong verno = br.ReadUInt64();
                            ulong replaycompat = br.ReadUInt64();

                            bool isValid = GHReplayFiles.IsReplayVersionCompatible(GHVersionNumber, GHReplayCompatibility, verno, replaycompat);
                            res = isValid;
                            out_str = isValid ? "Replay is valid." : "Replay " + replayFileName + " has invalid version: " + verno + ", replay compatibility: " + replaycompat + " vs the app's " + GHVersionNumber + ", replay compatibility: " + GHReplayCompatibility;
                        }
                    }
                    finally
                    {
                        if (isGZip && dataStream != null && dataStream != fs)
                            dataStream.Dispose();
                        if (ziparch != null)
                            ziparch.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                out_str = ex.Message;
            }

            return res;
        }

        /* The recording state a game hands to the game that restarts it in place, so that the
           restarted session continues the same replay */
        public sealed class ReplayRestartHandover
        {
            public long TimeStampBinary;
            public int Continuation;
            public string PlayerName;
            public int FirstTurn;
        }

        private static readonly object _replayRestartHandoverLock = new object();
        private static ReplayRestartHandover _replayRestartHandover = null;

        public static void OfferReplayRestartHandover(ReplayRestartHandover handover)
        {
            lock (_replayRestartHandoverLock)
            {
                _replayRestartHandover = handover;
            }
        }

        /* Returns the pending hand-off, or null, and clears it */
        public static ReplayRestartHandover TakeReplayRestartHandover()
        {
            lock (_replayRestartHandoverLock)
            {
                ReplayRestartHandover handover = _replayRestartHandover;
                _replayRestartHandover = null;
                return handover;
            }
        }

        public static void ClearReplayRestartHandover()
        {
            lock (_replayRestartHandoverLock)
            {
                _replayRestartHandover = null;
            }
        }

        private static readonly object _replayLock = new object();
        private static bool _stopReplay = false;
        private static readonly ManualResetEventSlim _replayStoppedEvent = new ManualResetEventSlim(false);
        private static bool _pauseReplay = false;
        private static bool _replayRestarted = false;
        private static double _replaySpeed = 1.0;
        private static int _replayGotoTurn = -1;
        private static int _originalReplayTurn = -1;
        private static int _replayTurn = -1;
        private static int _startSearchReplayTurn = -1;
        private static string _replayRealTime = null;
        private static string _replaySearchRegexString = null;
        private static Regex _replayRegex = null;

        public static bool StopReplay { get { lock (_replayLock) { return _stopReplay; } } set { lock (_replayLock) { _stopReplay = value; if (value) _replayStoppedEvent.Set(); else _replayStoppedEvent.Reset(); } } }
        public static bool PauseReplay { get { lock (_replayLock) { return _pauseReplay; } } set { lock (_replayLock) { _pauseReplay = value; } } }
        public static double ReplaySpeed { get { lock (_replayLock) { return _replaySpeed == 0.0 ? 1.0 : _replaySpeed; } } set { lock (_replayLock) { _replaySpeed = value; } } }
        public static int GoToTurn { get { lock (_replayLock) { return _replayGotoTurn; } } set { lock (_replayLock) { _replayGotoTurn = value; if (value == -1) _originalReplayTurn = -1; else _originalReplayTurn = _replayTurn; } } }
        public static int OriginalReplayTurn { get { lock (_replayLock) { return _originalReplayTurn; } } }
        public static int ReplayTurn { get { lock (_replayLock) { return _replayTurn; } } set { lock (_replayLock) { _replayTurn = value; } } }
        public static string ReplayRealTime { get { lock (_replayLock) { return _replayRealTime; } } set { lock (_replayLock) { _replayRealTime = value; } } }
        public static string ReplaySearchRegexString { get { lock (_replayLock) { return _replaySearchRegexString; } } set { lock (_replayLock) { _replaySearchRegexString = value; if (value == null) { _startSearchReplayTurn = -1; _replayRegex = null; } else { _startSearchReplayTurn = _replayTurn; _replayRegex = new Regex(_replaySearchRegexString); } } } }
        public static int StartSearchReplayTurn { get { lock (_replayLock) { return _startSearchReplayTurn; } } }
        public static bool ReplayRestarted { get { lock (_replayLock) { return _replayRestarted; } } set { lock (_replayLock) { _replayRestarted = value; } } }

        public static bool IsReplaySearching { get { lock (_replayLock) { return _replayGotoTurn >= 0 || _replaySearchRegexString != null; } } }

        /* Waits for a replay delay of the given length; returns at once when the replay is stopped */
        public static void WaitReplayDelay(int milliseconds)
        {
            if (milliseconds > 0)
                _replayStoppedEvent.Wait(milliseconds);
        }

        public static bool ReplayShouldCallFunction
        {
            get
            {
                lock (_replayLock)
                {
                    //!IsReplaySearching || (GoToTurn >= 0 && ReplayTurn >= GoToTurn - 1)
                    return !(_replayGotoTurn >= 0 || _replaySearchRegexString != null) || (_replayGotoTurn >= 0 && _replayTurn >= _replayGotoTurn - 1);
                }
            }
        }

        /* Menus, prompts and popups show, wait and hide; a search skips the wait, so the hide
           could overtake the show and leave them on screen. They are not shown while searching */
        public static bool ReplayShouldShowPrompt { get { return !IsReplaySearching; } }

        /* Replayed input records (the recorded player being prompted for a command) since
           the app started; monotonic */
        private static long _replayInputRecordCount = 0;
        public static long ReplayInputRecordCount { get { return Interlocked.Read(ref _replayInputRecordCount); } }

        public static void ResetReplay()
        {
            lock (_replayLock)
            {
                _stopReplay = false;
                _pauseReplay = false;
                _replaySpeed = 1.0;
                _replayGotoTurn = -1;
                _originalReplayTurn = -1;
                _replayTurn = -1;
                _replayRealTime = null;
                _replaySearchRegexString = null;
                _startSearchReplayTurn = -1;
                _replayRestarted = false;
            }
        }

        private static int _useGZipForReplays = GHConstants.GZipIsDefaultReplayCompression ? 1 : 0;

        public static bool UseGZipForReplays { get { return Interlocked.CompareExchange(ref _useGZipForReplays, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _useGZipForReplays, value ? 1 : 0); } }

        /* Called from GHGame thread! */
        /* The replay of the session that restarted a session ending at exitTimeBinary on lastTurn,
           among the files in directory, or null */
        private static string FindNextReplaySessionFile(string directory, string playerName, ulong versionNumber, string compressionSuffix, long exitTimeBinary, int lastTurn)
        {
            try
            {
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return null;
                return GHReplayFiles.FindNextSessionFile(Directory.GetFiles(directory), playerName,
                    VersionNumberToFileNameSuffix(versionNumber), compressionSuffix, exitTimeBinary, lastTurn);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("FindNextReplaySessionFile: " + ex.Message);
                return null;
            }
        }

        public static PlayReplayResult PlayReplay(GHGame game, string replayFileName)
        {
            if (game == null)
                return PlayReplayResult.GameIsNull;
            if (string.IsNullOrWhiteSpace(replayFileName))
                return PlayReplayResult.FilePathIsNullOrEmpty;

            string knownPlayerName = null;
            int knownFirstTurn = -1;
            bool exitHackCalled = false;
            bool isGZip = replayFileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
            bool isNormalZip = replayFileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
            bool isZip = isGZip || isNormalZip;
            string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
            bool contnextfile = false;
            string rawFileName = replayFileName;
            bool restartReplay = false;
            bool glyphTablePreloadChecked = false;
            int[] preloadedGlyph2Tile = null;
            byte[] preloadedGlyphTileFlags = null;
            string replayPath = Path.GetDirectoryName(replayFileName);
            if (string.IsNullOrEmpty(replayPath))
                replayPath = Path.Combine(GHPath, GHConstants.ReplayDirectory);

            do
            {
                if (restartReplay)
                {
                    restartReplay = false;
                    rawFileName = replayFileName;
                    ReplayTurn = 0;
                    GoToTurn = GoToTurn; /* Reset original replay turn */
                    ReplayRestarted = true;
                    game?.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.CloseAllDialogs));
                    game?.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.RestartReplay));
                    return PlayReplayResult.Restarting;
                }

                if (string.IsNullOrWhiteSpace(rawFileName))
                    break;

                if (!File.Exists(rawFileName))
                {
                    if (!exitHackCalled)
                        game.ClientCallback_ExitHack(0);
                    return PlayReplayResult.FileDoesNotExist;
                }

                string usedReplayFileName = rawFileName;
                string origRawFileName = rawFileName;

                if (isZip && rawFileName.Length > usedZipSuffix.Length)
                {
                    string unZippedFileName = rawFileName.Substring(0, rawFileName.Length - usedZipSuffix.Length);
                    try
                    {
                        if (File.Exists(unZippedFileName))
                            File.Delete(unZippedFileName);

                        if (isGZip)
                        {
                            using (FileStream compressedFileStream = File.Open(rawFileName, FileMode.Open))
                            {
                                using (FileStream outputFileStream = File.Create(unZippedFileName))
                                {
                                    using (var decompressor = new GZipStream(compressedFileStream, CompressionMode.Decompress))
                                    {
                                        decompressor.CopyTo(outputFileStream);
                                    }
                                }
                            }
                        }
                        else
                        {
                            using (ZipArchive ziparch = ZipFile.OpenRead(rawFileName))
                            {
                                string dir = Path.GetDirectoryName(rawFileName);
                                ziparch.ExtractToDirectory(string.IsNullOrWhiteSpace(dir) ? "." : dir);
                            }
                        }

                        if (File.Exists(unZippedFileName))
                        {
                            usedReplayFileName = unZippedFileName;
                        }
                    }
                    catch (Exception ex)
                    {
                        MaybeWriteGHLog(ex.Message);
                        if (!exitHackCalled)
                            game.ClientCallback_ExitHack(0);
                        if (File.Exists(unZippedFileName))
                            File.Delete(unZippedFileName);
                        return PlayReplayResult.Error;
                    }
                }

                contnextfile = false;
                byte prevcmd_byte = 0;
                byte currcmd_byte = 0;
                try
                {
                    _soundSourceIdDictionary.Clear();
                    using (FileStream fs = File.OpenRead(usedReplayFileName))
                    {
                        if (fs != null)
                        {
                            using (BinaryReader br = new BinaryReader(fs))
                            {
                                /* Header */
                                ulong verno = br.ReadUInt64();
                                ulong replaycompat = br.ReadUInt64();

                                bool isValid = GHReplayFiles.IsReplayVersionCompatible(GHVersionNumber, GHReplayCompatibility, verno, replaycompat);

                                if (isValid)
                                {
                                    /* Read the rest of the header */
                                    ulong date = br.ReadUInt64();
                                    string plname = br.ReadString();
                                    bool wizmode = br.ReadBoolean();
                                    bool modernmode = br.ReadBoolean();
                                    bool casualmode = br.ReadBoolean();
                                    int replayType = br.ReadInt32();
                                    int platformType = br.ReadInt32();
                                    ulong versionFlags = br.ReadUInt64();
                                    ulong flags2 = br.ReadUInt64();

                                    GamePage gamePage = game.ActiveGamePage;
                                    if (gamePage != null)
                                    {
                                        gamePage.EnableWizardMode = wizmode;
                                        gamePage.EnableModernMode = modernmode;
                                        gamePage.EnableCasualMode = casualmode;
                                    }

                                    /* A file that does not start with its glyph table, such as a session restarted after a save,
                                       takes the first table found later in it, which belongs to the same game */
                                    if (!glyphTablePreloadChecked)
                                    {
                                        glyphTablePreloadChecked = true;
                                        long recordStart = fs.Position;
                                        if (!GHReplayFiles.IsGlyphTableRecordAt(fs, recordStart))
                                            GHReplayFiles.TryFindGlyphTableRecord(fs, recordStart, out preloadedGlyph2Tile, out preloadedGlyphTileFlags);
                                        fs.Position = recordStart;
                                    }

                                    byte cmd_byte = 0;
                                    int cmd;
                                    bool breakwhile;
                                    ulong time;
                                    do
                                    {
                                        breakwhile = false;
                                        time = 0UL;
                                        prevcmd_byte = cmd_byte;
                                        cmd_byte = br.ReadByte();
                                        currcmd_byte = cmd_byte;
                                        cmd = (int)cmd_byte;
                                        if (IsTimeStampedFunctionCall(cmd_byte))
                                            time = br.ReadUInt64(); /* Time is only for input functions */

                                        do
                                        {
                                            if (StopReplay)
                                            {
                                                /* Quitting silences the game at once, from the replay thread that plays its sounds */
                                                FmodService?.ReleaseAllGameSoundInstances();
                                                cmd = (int)RecordedFunctionID.EndOfFile;
                                                break;
                                            }
                                            else if (PauseReplay && !IsReplaySearching)
                                                Thread.Sleep(GHConstants.PollingInterval);
                                        }
                                        while (PauseReplay && !IsReplaySearching);

                                        switch (cmd)
                                        {
                                            case (int)RecordedFunctionID.EndOfFile:
                                                breakwhile = true;
                                                break;
                                            case (int)RecordedFunctionID.ContinueToNextFile:
                                                {
                                                    ulong nextfile_versionnumber = br.ReadUInt64();
                                                    long nextfile_timestamp = br.ReadInt64();
                                                    string nextfile_config_string = br.ReadInt32() == 0 ? null : br.ReadString(); /* unused */
                                                    int nextfile_replay_continuation = br.ReadInt32();
                                                    rawFileName = Path.Combine(replayPath, GetReplayFileName(nextfile_versionnumber, nextfile_timestamp, nextfile_replay_continuation, knownPlayerName, knownFirstTurn, true));
                                                    if (isZip)
                                                        rawFileName += usedZipSuffix;
                                                    for (int i = 0; i < 8; i++) /* Support for various other name formats */
                                                    {
                                                        if (File.Exists(rawFileName))
                                                            break;
                                                        rawFileName = Path.Combine(replayPath, GetReplayFileName(nextfile_versionnumber, nextfile_timestamp, nextfile_replay_continuation, (i & 1) != 0 ? null : knownPlayerName, (i & 2) != 0 ? -1 : knownFirstTurn, (i & 4) == 0));
                                                        if (isZip)
                                                            rawFileName += usedZipSuffix;
                                                    }
                                                    contnextfile = true;
                                                    breakwhile = true;
                                                }
                                                break;
                                            case (int)RecordedFunctionID.InitializeWindows:
                                                {
                                                    int gl2ti_sz = br.ReadInt32();
                                                    int[] gl2ti = new int[gl2ti_sz];
                                                    for (int j = 0; j < gl2ti_sz; j++)
                                                        gl2ti[j] = br.ReadInt32();

                                                    int gltifl_sz = br.ReadInt32();
                                                    byte[] gltifl = new byte[gltifl_sz];
                                                    for (int j = 0; j < gltifl_sz; j++)
                                                        gltifl[j] = br.ReadByte();

                                                    if (gl2ti.Length == 0 && preloadedGlyph2Tile != null && preloadedGlyphTileFlags != null)
                                                    {
                                                        gl2ti = preloadedGlyph2Tile;
                                                        gltifl = preloadedGlyphTileFlags;
                                                        preloadedGlyph2Tile = null;
                                                        preloadedGlyphTileFlags = null;
                                                    }

                                                    int ti2an_sz = br.ReadInt32();
                                                    short[] ti2an = new short[ti2an_sz];
                                                    for (int j = 0; j < ti2an_sz; j++)
                                                        ti2an[j] = br.ReadInt16();

                                                    int ti2en_sz = br.ReadInt32();
                                                    short[] ti2en = new short[ti2en_sz];
                                                    for (int j = 0; j < ti2en_sz; j++)
                                                        ti2en[j] = br.ReadInt16();

                                                    int ti2ad_sz = br.ReadInt32();
                                                    short[] ti2ad = new short[ti2ad_sz];
                                                    for (int j = 0; j < ti2ad_sz; j++)
                                                        ti2ad[j] = br.ReadInt16();

                                                    int anoff_sz = br.ReadInt32();
                                                    int[] anoff = new int[anoff_sz];
                                                    for (int j = 0; j < anoff_sz; j++)
                                                        anoff[j] = br.ReadInt32();

                                                    int enoff_sz = br.ReadInt32();
                                                    int[] enoff = new int[enoff_sz];
                                                    for (int j = 0; j < enoff_sz; j++)
                                                        enoff[j] = br.ReadInt32();

                                                    int reoff_sz = br.ReadInt32();
                                                    int[] reoff = new int[reoff_sz];
                                                    for (int j = 0; j < reoff_sz; j++)
                                                        reoff[j] = br.ReadInt32();

                                                    int nosheets = br.ReadInt32();
                                                    int notiles = br.ReadInt32();

                                                    int tilesperrow_sz = br.ReadInt32();
                                                    int[] tilesperrow = new int[tilesperrow_sz];
                                                    for (int j = 0; j < tilesperrow_sz; j++)
                                                        tilesperrow[j] = br.ReadInt32();

                                                    int animoff = 0;
                                                    int enloff = 0;
                                                    int reploff = 0;
                                                    int general_tile_off = 0;
                                                    int hit_tile_off = 0;
                                                    int ui_tile_off = 0;
                                                    int spell_tile_off = 0;
                                                    int skill_tile_off = 0;
                                                    int command_tile_off = 0;
                                                    int buff_tile_off = 0;
                                                    int cursor_off = 0;

                                                    if ((versionFlags & (ulong)ReplayVersionFlags.HasOffsetData) != 0)
                                                    {
                                                        animoff = br.ReadInt32();
                                                        enloff = br.ReadInt32();
                                                        reploff = br.ReadInt32();
                                                        general_tile_off = br.ReadInt32();
                                                        hit_tile_off = br.ReadInt32();
                                                        ui_tile_off = br.ReadInt32();
                                                        spell_tile_off = br.ReadInt32();
                                                        skill_tile_off = br.ReadInt32();
                                                        command_tile_off = br.ReadInt32();
                                                        buff_tile_off = br.ReadInt32();
                                                        cursor_off = br.ReadInt32();
                                                    }
                                                    lock (Glyph2TileLock)
                                                    {
                                                        if (gl2ti.Length > 0)
                                                            Glyph2Tile = gl2ti;
                                                        if (gltifl.Length > 0)
                                                            GlyphTileFlags = gltifl;
                                                        Tile2Animation = ti2an;
                                                        Tile2Enlargement = ti2en;
                                                        Tile2Autodraw = ti2ad;
                                                        AnimationOffsets = anoff;
                                                        EnlargementOffsets = enoff;
                                                        ReplacementOffsets = reoff;
                                                        UsedTileSheets = nosheets;
                                                        TotalTiles = notiles;
                                                        //for (int j = 0; j < tilesperrow_sz; j++)
                                                        //    TilesPerRow[j] = tilesperrow[j];
                                                        if ((versionFlags & (ulong)ReplayVersionFlags.HasOffsetData) != 0)
                                                        {
                                                            AnimationOff = animoff;
                                                            EnlargementOff = enloff;
                                                            ReplacementOff = reploff;
                                                            GeneralTileOff = general_tile_off;
                                                            HitTileOff = hit_tile_off;
                                                            UITileOff = ui_tile_off;
                                                            SpellTileOff = spell_tile_off;
                                                            SkillTileOff = skill_tile_off;
                                                            CommandTileOff = command_tile_off;
                                                            BuffTileOff = buff_tile_off;
                                                            CursorOff = cursor_off;
                                                        }
                                                        AdjustReplayTiles(verno, false);
                                                        gl2ti = Glyph2Tile;
                                                        gltifl = GlyphTileFlags;
                                                        ti2an = Tile2Animation;
                                                    }
                                                    unsafe
                                                    {
                                                        /* No glyph table yet when the file carries none before its first glyph */
                                                        if (gl2ti != null && gltifl != null)
                                                        {
                                                            fixed (int* p1 = gl2ti)
                                                            {
                                                                IntPtr ptr_gl2ti = (IntPtr)p1;
                                                                fixed (byte* p2 = gltifl)
                                                                {
                                                                    IntPtr ptr_gltifl = (IntPtr)p2;
                                                                    GnollHackService.SetGlyphArrays(ptr_gl2ti, gl2ti.Length, ptr_gltifl, gltifl.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                                }
                                                            }
                                                        }
                                                        if (ti2an != null)
                                                        {
                                                            fixed (short* p3 = ti2an)
                                                            {
                                                                IntPtr ptr_ti2an = (IntPtr)p3;
                                                                GnollHackService.SetTile2AnimationArray(ptr_ti2an, ti2an.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                            }
                                                        }
                                                    }
                                                    game.ClientCallback_InitWindows();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.CreateWindow:
                                                {
                                                    int wintype = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    byte dataflags = br.ReadByte();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr objdata_ptr = (IntPtr)objdata_byte_ptr;

                                                            int otypdata_size = br.ReadInt32();
                                                            byte[] otypdata_bytes = br.ReadBytes(otypdata_size);
                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;
                                                                game.ClientCallback_CreateGHWindow(wintype, style, glyph, dataflags, objdata_ptr, otypdata_ptr);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DestroyWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    game.ClientCallback_DestroyGHWindow(winHandle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClearWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    game.ClientCallback_ClearGHWindow(winHandle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    byte blocking = br.ReadByte();
                                                    game.ClientCallback_DisplayGHWindow(winHandle, blocking);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ExitWindows:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_ExitWindows(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayerSelection:
                                                {
                                                    game.ClientCallback_PlayerSelection();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.Curs:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    game.ClientCallback_Curs(winHandle, x, y);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PrintGlyph:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    int bkglyph = br.ReadInt32();
                                                    int symbol = br.ReadInt32();
                                                    int ocolor = br.ReadInt32();
                                                    ulong special = br.ReadUInt64();
                                                    int layers_size = br.ReadInt32();
                                                    byte[] layers_bytes = br.ReadBytes(layers_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* layers_byte_ptr = layers_bytes)
                                                        {
                                                            IntPtr layers_ptr = (IntPtr)layers_byte_ptr;
                                                            game.ClientCallback_PrintGlyph(winHandle, x, y, glyph, bkglyph, symbol, ocolor, special, layers_ptr);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AskName:
                                                {
                                                    string modeName = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string modeDescription = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string chName = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.Replay_AskName(modeName, modeDescription, chName);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetEvent:
                                                {
                                                    /* No function call in replay */
                                                    //game.ClientCallback_get_nh_event();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayGetEventDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetChar:
                                                {
                                                    int res = br.ReadInt32();
                                                    Interlocked.Increment(ref _replayInputRecordCount);
                                                    /* No function call in replay */
                                                    //game.ClientCallback_nhgetch();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PosKey:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int mod = br.ReadInt32();
                                                    int res = br.ReadInt32();
                                                    Interlocked.Increment(ref _replayInputRecordCount);
                                                    /* No function call in replay */
                                                    //game.ClientCallback_nh_poskey();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.YnFunction:
                                                {
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string question = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string responses = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string def = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string descriptions = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string introline = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    ulong ynflags = br.ReadUInt64();
                                                    int res = br.ReadInt32();
                                                    CheckReplaySearchMatch(question);
                                                    if (ReplayShouldShowPrompt)
                                                        game.ClientCallback_YnFunction(style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClipAround:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    byte force = br.ReadByte();
                                                    game.ClientCallback_Cliparound(x, y, force);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.RawPrint:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_RawPrint(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.RawPrintBold:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_RawPrintBold(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutStrEx:
                                                {
                                                    int win_id = br.ReadInt32();
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attributes = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int append = br.ReadInt32();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_PutStrEx(win_id, str, attributes, color, append);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutStrEx2:
                                                {
                                                    int win_id = br.ReadInt32();
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    //int len = str.Length + 1;
                                                    int attr_len = br.ReadInt32();
                                                    byte[] attributes_bytes = attr_len == 0 ? null : br.ReadBytes(attr_len);
                                                    int color_len = br.ReadInt32();
                                                    byte[] colors_bytes = color_len == 0 ? null : br.ReadBytes(color_len);
                                                    int attributes = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int append = br.ReadInt32();
                                                    CheckReplaySearchMatch(str);
                                                    unsafe
                                                    {
                                                        fixed (byte* attributes_byte_ptr = attributes_bytes)
                                                        {
                                                            IntPtr attributes_ptr = (IntPtr)attributes_byte_ptr;
                                                            fixed (byte* colors_byte_ptr = colors_bytes)
                                                            {
                                                                IntPtr colors_ptr = (IntPtr)colors_byte_ptr;
                                                                game.ClientCallback_PutStrEx2(win_id, str, attributes_ptr, colors_ptr, attributes, color, append);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutput:
                                                {
                                                    //game.ClientCallback_DelayOutput();
                                                    double speed = ReplaySpeed;
                                                    //if (speed == 0.0)
                                                    //    speed = 1.0;
                                                    int used_ms = (int)((double)GHConstants.DelayOutputDurationInMilliseconds / speed);
                                                    if (used_ms > 0)
                                                        game.ClientCallback_DelayOutputMilliseconds(used_ms);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutputMilliseconds:
                                                {
                                                    int ms = br.ReadInt32();
                                                    double speed = ReplaySpeed;
                                                    //if (speed == 0.0) 
                                                    //    speed = 1.0;
                                                    int used_ms = (int)((double)ms / speed);
                                                    if (used_ms > 0)
                                                        game.ClientCallback_DelayOutputMilliseconds(used_ms);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutputIntervals:
                                                {
                                                    int i = br.ReadInt32();
                                                    game.ClientCallback_DelayOutputIntervals(i);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PreferenceUpdate:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_PreferenceUpdate(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusInit:
                                                {
                                                    int reassessment = br.ReadInt32();
                                                    game.ClientCallback_StatusInit(reassessment);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusFinish:
                                                {
                                                    game.ClientCallback_StatusFinish();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusEnable:
                                                {
                                                    int fieldidx = br.ReadInt32();
                                                    string nm = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string fmt = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    byte enable = br.ReadByte();
                                                    game.ClientCallback_StatusEnable(fieldidx, nm, fmt, enable);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusUpdate:
                                                {
                                                    int fieldidx = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    long condbits = br.ReadInt64();
                                                    int cng = br.ReadInt32();
                                                    int percent = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int condlen = br.ReadInt32();
                                                    short[] condcolors = new short[condlen];
                                                    for (int i = 0; i < condlen; i++)
                                                        condcolors[i] = br.ReadInt16();

                                                    if (fieldidx == (int)NhStatusFields.BL_TIME && !string.IsNullOrWhiteSpace(text) && int.TryParse(text.Trim(), out int curTurn))
                                                    {
                                                        ReplayTurn = curTurn;
                                                        if (knownFirstTurn == -1)
                                                            knownFirstTurn = curTurn;
                                                    }
                                                    else if (fieldidx == (int)NhStatusFields.BL_REALTIME && !string.IsNullOrWhiteSpace(text))
                                                    {
                                                        ReplayRealTime = text;
                                                    }
                                                    if (GoToTurn >= 0)
                                                    {
                                                        if (ReplayTurn >= GoToTurn && GoToTurn >= OriginalReplayTurn) /* Was searching for a túrn in the future */
                                                            GoToTurn = -1;
                                                        else if (GoToTurn < OriginalReplayTurn)
                                                        {
                                                            restartReplay = true;
                                                            breakwhile = true;
                                                        }
                                                    }
                                                    if (ReplaySearchRegexString != null && ReplayRestarted && ReplayTurn >= StartSearchReplayTurn)
                                                    {
                                                        string txt = ReplaySearchRegexString;
                                                        ReplaySearchRegexString = null;
                                                        ReplayRestarted = false;
                                                        game.ClientCallback_DisplayScreenText("No Match", "", txt, 0, (int)MenuItemAttributes.None, (int)NhColor.CLR_RED, 0);
                                                    }

                                                    unsafe
                                                    {
                                                        fixed (short* p = condcolors)
                                                        {
                                                            IntPtr condcolorptr = (IntPtr)p;
                                                            game.ClientCallback_StatusUpdate(fieldidx, text, condbits, cng, percent, color, condcolorptr);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetMsgHistory:
                                                {
                                                    //game.GetMsgHistory();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutMsgHistory:
                                                {
                                                    string msg = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    //int len = msg.Length + 1;
                                                    int attr_len = br.ReadInt32();
                                                    byte[] attributes_bytes = attr_len == 0 ? null : br.ReadBytes(attr_len);
                                                    int color_len = br.ReadInt32();
                                                    byte[] colors_bytes = color_len == 0 ? null : br.ReadBytes(color_len);
                                                    byte is_restoring = br.ReadByte();
                                                    unsafe
                                                    {
                                                        fixed (byte* attributes_byte_ptr = attributes_bytes)
                                                        {
                                                            IntPtr attributes_ptr = attributes_bytes == null ? IntPtr.Zero : (IntPtr)attributes_byte_ptr;
                                                            fixed (byte* colors_byte_ptr = colors_bytes)
                                                            {
                                                                IntPtr colors_ptr = colors_bytes == null ? IntPtr.Zero : (IntPtr)colors_byte_ptr;
                                                                game.ClientCallback_PutMsgHistory(msg, attributes_ptr, colors_ptr, is_restoring);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StartMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    ulong mflags = br.ReadUInt64();
                                                    game.ClientCallback_StartMenu(winid, style, glyph, mflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddExtendedMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    long identifier = br.ReadInt64();
                                                    char accel = br.ReadChar();
                                                    char groupaccel = br.ReadChar();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    byte presel = br.ReadByte();
                                                    int maxcount = br.ReadInt32();
                                                    ulong oid = br.ReadUInt64();
                                                    ulong mid = br.ReadUInt64();
                                                    char headingaccel = br.ReadChar();
                                                    char special_mark = br.ReadChar();
                                                    ulong menuflags = br.ReadUInt64();
                                                    byte dataflags = br.ReadByte();
                                                    int style = br.ReadInt32();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr otmpdata_ptr = (IntPtr)objdata_byte_ptr;

                                                            int otypdata_size = br.ReadInt32();
                                                            byte[] otypdata_bytes = br.ReadBytes(otypdata_size);
                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;

                                                                int attrs_size = br.ReadInt32();
                                                                byte[] attrs_bytes = attrs_size > 0 ? br.ReadBytes(attrs_size) : null;
                                                                fixed (byte* attrs_byte_ptr = attrs_bytes)
                                                                {
                                                                    IntPtr attrs_ptr = attrs_bytes == null ? IntPtr.Zero : (IntPtr)attrs_byte_ptr;

                                                                    int colors_size = br.ReadInt32();
                                                                    byte[] colors_bytes = colors_size > 0 ? br.ReadBytes(colors_size) : null;
                                                                    fixed (byte* colors_byte_ptr = colors_bytes)
                                                                    {
                                                                        IntPtr colors_ptr = colors_bytes == null ? IntPtr.Zero : (IntPtr)colors_byte_ptr;
                                                                        game.ClientCallback_AddExtendedMenu(winid, glyph, identifier, accel, groupaccel, attr, color, text, presel,
                                                                            maxcount, oid, mid, headingaccel, special_mark, menuflags, dataflags, style, otmpdata_ptr, otypdata_ptr, attrs_ptr, colors_ptr);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.EndMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    string prompt = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string subtitle = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_EndMenu(winid, prompt, subtitle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SelectMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int how = br.ReadInt32();
                                                    int arrsize = br.ReadInt32();
                                                    for (int i = 0; i < arrsize; i++)
                                                        br.ReadInt64();
                                                    int listsize = br.ReadInt32();
                                                    int count = br.ReadInt32();
                                                    if (ReplayShouldShowPrompt)
                                                        game.Replay_SelectMenu(winid, how, count);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.FreeMemory:
                                                {
                                                    //game.ClientCallback_FreeMemory();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ReportPlayerName:
                                                {
                                                    string name = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    knownPlayerName = name;
                                                    //game.ClientCallback_ReportPlayerName(name);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ReportPlayTime:
                                                {
                                                    long timePassed = br.ReadInt64();
                                                    long currentPlayTime = br.ReadInt64();
                                                    //game.ClientCallback_ReportPlayTime(timePassed, currentPlayTime);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendObjectData:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);

                                                    int cmdtype = br.ReadInt32();
                                                    int where = br.ReadInt32();

                                                    int otypdata_size = br.ReadInt32();
                                                    byte[] otypdata_bytes = br.ReadBytes(otypdata_size);

                                                    ulong oflags = br.ReadUInt64();

                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr otmp_ptr = (IntPtr)objdata_byte_ptr;

                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;
                                                                game.ClientCallback_SendObjectData(x, y, otmp_ptr, cmdtype, where, otypdata_ptr, oflags);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendMonsterData:
                                                {
                                                    int cmdtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();

                                                    int mondata_size = br.ReadInt32();
                                                    byte[] mondata_bytes = br.ReadBytes(mondata_size);

                                                    ulong oflags = br.ReadUInt64();

                                                    unsafe
                                                    {
                                                        fixed (byte* monster_data_byte_ptr = mondata_bytes)
                                                        {
                                                            IntPtr monster_data_ptr = (IntPtr)monster_data_byte_ptr;
                                                            game.ClientCallback_SendMonsterData(cmdtype, x, y, monster_data_ptr, oflags);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendEngravingData:
                                                {
                                                    int cmdtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    string engraving_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int etype = br.ReadInt32();
                                                    ulong eflags = br.ReadUInt64();
                                                    ulong gflags = br.ReadUInt64();

                                                    game.ClientCallback_SendEngravingData(cmdtype, x, y, engraving_text, etype, eflags, gflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetLine:
                                                {
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    string query = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string placeholder = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string linesuffix = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string introline = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string line = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(query);
                                                    CheckReplaySearchMatch(line);
                                                    if (ReplayShouldShowPrompt)
                                                        game.Replay_GetLine(style, attr, color, query, placeholder, linesuffix, introline, IntPtr.Zero, line);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClearContextMenu:
                                                {
                                                    game.ClientCallback_ClearContextMenu();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddContextMenu:
                                                {
                                                    int cmd_def_char = br.ReadInt32();
                                                    int cmd_cur_char = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    string cmd_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string target_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    game.ClientCallback_AddContextMenu(cmd_def_char, cmd_cur_char, style, glyph, cmd_text, target_text, attr, color);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UpdateStatusButton:
                                                {
                                                    int btncmd = br.ReadInt32();
                                                    int btn = br.ReadInt32();
                                                    int val = br.ReadInt32();
                                                    ulong bflags = br.ReadUInt64();
                                                    game.ClientCallback_UpdateStatusButton(btncmd, btn, val, bflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ToggleAnimationTimer:
                                                {
                                                    int timetype = br.ReadInt32();
                                                    int timerid = br.ReadInt32();
                                                    int state = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int layer = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    game.ClientCallback_ToggleAnimationTimer(timetype, timerid, state, x, y, layer, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayFloatingText:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayFloatingText(x, y, text, style, attr, color, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayScreenText:
                                                {
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string supertext = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string subtext = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayScreenText(text, supertext, subtext, style, attr, color, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayPopupText:
                                                {
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldShowPrompt)
                                                        game.ClientCallback_DisplayPopupText(text, title, style, attr, color, glyph, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayGUIEffect:
                                                {
                                                    int style = br.ReadInt32();
                                                    int subtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int x2 = br.ReadInt32();
                                                    int y2 = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayGUIEffect(style, subtype, x, y, x2, y2, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UpdateCursor:
                                                {
                                                    int style = br.ReadInt32();
                                                    int cursor_flags = br.ReadInt32();
                                                    int show_on_u = br.ReadInt32();
                                                    game.ClientCallback_UpdateCursor(style, cursor_flags, show_on_u);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayImmediateSound:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    int parameterNameArraySize = br.ReadInt32();
                                                    string[] parameterNames = new string[parameterNameArraySize];
                                                    for (int j = 0; j < parameterNameArraySize; j++)
                                                        parameterNames[j] = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int parameterValueArraySize = br.ReadInt32();
                                                    float[] parameterValues = new float[parameterValueArraySize];
                                                    for (int j = 0; j < parameterValueArraySize; j++)
                                                        parameterValues[j] = br.ReadSingle();
                                                    int arraysize = br.ReadInt32();
                                                    int sound_type = br.ReadInt32();
                                                    int play_group = br.ReadInt32();
                                                    uint dialogue_mid = br.ReadUInt32();
                                                    uint play_flags = br.ReadUInt32();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_PlayImmediateSound(ghsound, eventPath, bankid, eventVolume, soundVolume, parameterNames, parameterValues,
                                                        arraysize, sound_type, play_group, dialogue_mid, play_flags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayMusic:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayMusic(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayLevelAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayLevelAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayEnvironmentAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayEnvironmentAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayOccupationAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayOccupationAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayEffectAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayEffectAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SetEffectAmbientVolume:
                                                {
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_SetEffectAmbientVolume(soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddAmbientSound:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    int origRes = br.ReadInt32();
                                                    ulong soundSourceId;
                                                    int res = game.ClientCallback_AddAmbientSound(ghsound, eventPath, bankid, eventVolume, soundVolume, out soundSourceId);
                                                    _soundSourceIdDictionary.Add(origSoundSourceId, soundSourceId);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DeleteAmbientSound:
                                                {
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    int res = br.ReadInt32();
                                                    if (_soundSourceIdDictionary.TryGetValue(origSoundSourceId, out ulong soundSourceId))
                                                    {
                                                        res = game.ClientCallback_DeleteAmbientSound(soundSourceId);
                                                        _soundSourceIdDictionary.Remove(origSoundSourceId);
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SetAmbientSoundVolume:
                                                {
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    double soundVolume = br.ReadDouble();
                                                    int res = br.ReadInt32();
                                                    if (_soundSourceIdDictionary.TryGetValue(origSoundSourceId, out ulong soundSourceId))
                                                    {
                                                        res = game.ClientCallback_SetAmbientSoundVolume(soundSourceId, soundVolume);
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StopAllSounds:
                                                {
                                                    uint stop_flags = br.ReadUInt32();
                                                    uint dialogue_mid = br.ReadUInt32();
                                                    int res = br.ReadInt32();
                                                    res = game.ClientCallback_StopAllSounds(stop_flags, dialogue_mid);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.IssueGuiCommand:
                                                {
                                                    int cmd_id = br.ReadInt32();
                                                    switch (cmd_id)
                                                    {
                                                        case (int)gui_command_types.GUI_CMD_LOAD_GLYPHS:
                                                            int gl2ti_sz = br.ReadInt32();
                                                            int[] gl2ti = new int[gl2ti_sz];
                                                            for (int j = 0; j < gl2ti_sz; j++)
                                                                gl2ti[j] = br.ReadInt32();

                                                            int gltifl_sz = br.ReadInt32();
                                                            byte[] gltifl = new byte[gltifl_sz];
                                                            for (int j = 0; j < gltifl_sz; j++)
                                                                gltifl[j] = br.ReadByte();
                                                            lock (Glyph2TileLock)
                                                            {
                                                                Glyph2Tile = gl2ti;
                                                                GlyphTileFlags = gltifl;
                                                                AdjustReplayTiles(verno, true);
                                                                gl2ti = Glyph2Tile;
                                                                gltifl = GlyphTileFlags;
                                                            }
                                                            unsafe
                                                            {
                                                                fixed (int* p1 = gl2ti)
                                                                {
                                                                    IntPtr ptr_gl2ti = (IntPtr)p1;
                                                                    fixed (byte* p2 = gltifl)
                                                                    {
                                                                        IntPtr ptr_gltifl = (IntPtr)p2;
                                                                        GnollHackService.SetGlyphArrays(ptr_gl2ti, gl2ti.Length, ptr_gltifl, gltifl.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                                    }
                                                                }
                                                            }
                                                            break;
                                                        default:
                                                            int cmd_param = br.ReadInt32();
                                                            int cmd_param2 = br.ReadInt32();
                                                            string cmd_str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                            game.ClientCallback_IssueGuiCommand(cmd_id, cmd_param, cmd_param2, cmd_str);
                                                            break;
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.OutRip:
                                                {
                                                    int winid = br.ReadInt32();
                                                    string player_name = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int points = br.ReadInt32();
                                                    string killer = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string timestr = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_OutRip(winid, player_name, points, killer, timestr);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UIHasInput:
                                                {
                                                    int queueCount = br.ReadInt32();
                                                    //int res = game.ClientCallback_UIHasInput();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.OpenSpecialView:
                                                {
                                                    int viewtype = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    //long time_stamp = br.ReadInt64();
                                                    game.ClientCallback_OpenSpecialView(viewtype, text, title, attr, color, 0);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ExitHack:
                                                {
                                                    int status = br.ReadInt32();
                                                    /* A session that ended in a restart after a save continues in the replay the restarted
                                                       session recorded, when that file is beside this one */
                                                    if (status == (int)exit_hack_types.EXITHACK_RESTART_EXISTING || status == (int)exit_hack_types.EXITHACK_RECOVER_NEW)
                                                    {
                                                        string nextSessionFile = FindNextReplaySessionFile(replayPath, knownPlayerName, verno, isZip ? usedZipSuffix : "", (long)time, ReplayTurn);
                                                        MaybeWriteGHLog("Replay restart at turn " + ReplayTurn + " (status " + status + ", player " + (knownPlayerName ?? "unknown") + "): "
                                                            + (nextSessionFile != null ? "continues in " + Path.GetFileName(nextSessionFile) : "no next session found in " + replayPath));
                                                        if (nextSessionFile != null)
                                                        {
                                                            rawFileName = nextSessionFile;
                                                            knownFirstTurn = -1; /* The next session's continuation files carry its own first turn */
                                                            contnextfile = true;
                                                            breakwhile = true;
                                                            break;
                                                        }
                                                    }
                                                    if (ReplaySearchRegexString != null)
                                                    {
                                                        restartReplay = true;
                                                        breakwhile = true;
                                                        break;
                                                    }
                                                    game.ClientCallback_ExitHack(0); //status  We do not restart the game upon ExitHack even if the player so does, so status is unused
                                                    exitHackCalled = true;
                                                }
                                                break;
                                            default:
                                                if (cmd <= 0 || cmd > (int)RecordedFunctionID.NumberOfFunctionCalls + 32)
                                                    breakwhile = true; /* error; quitting; otherwise, likely a new function call added in a newer game version */
                                                break;
                                        }
                                    } while (!breakwhile);
                                }
                                else
                                {
                                    if (!exitHackCalled)
                                        game.ClientCallback_ExitHack(2);
                                    MaybeWriteGHLog("Replay " + usedReplayFileName + " has invalid version: " + verno + ", replay compatibility: " + replaycompat + " vs the app's " + GHVersionNumber + ", replay compatibility: " + GHReplayCompatibility);
                                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                                    {
                                        File.Delete(usedReplayFileName);
                                    }
                                    return PlayReplayResult.InvalidVersion;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (!exitHackCalled)
                        game.ClientCallback_ExitHack(0);
                    MaybeWriteGHLog(currcmd_byte + ", " + prevcmd_byte + ": " + ex.Message);
                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                    {
                        File.Delete(usedReplayFileName);
                    }
                    return PlayReplayResult.Error;
                }
                try
                {
                    _soundSourceIdDictionary.Clear();
                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                    {
                        File.Delete(usedReplayFileName);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog(ex.Message);
                }
                if (!contnextfile && ReplaySearchRegexString != null && !exitHackCalled)
                {
                    restartReplay = true;
                }
            }
            while (contnextfile || restartReplay);

            if (!exitHackCalled)
                game.ClientCallback_ExitHack(0);
            return PlayReplayResult.Success;
        }

        private static void CheckReplaySearchMatch(string str)
        {
            if (string.IsNullOrEmpty(str))
                return;

            lock (_replayLock)
            {
                if (_replayRegex != null)
                {
                    try
                    {
                        if (_replayRegex.IsMatch(str))
                        {
                            _replayRegex = null;
                            _replaySearchRegexString = null;
                            _startSearchReplayTurn = -1;
                            _replayRestarted = false;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                        _replayRegex = null;
                        _replaySearchRegexString = null;
                    }
                }
            }
        }

        struct TileOffset
        {
            public readonly int Position;
            public readonly int Amount;
            public TileOffset(int position, int amount)
            {
                Position = position;
                Amount = amount;
            }
        }

        struct TilesetAdjustment
        {
            public readonly ulong Version;
            public readonly List<TileOffset> Offsets;
            public TilesetAdjustment(ulong version, List<TileOffset> offsets)
            {
                Version = version;
                Offsets = offsets != null ? offsets : new List<TileOffset>();
            }
        }

        private static List<TilesetAdjustment> _tilesetAdjustments = new List<TilesetAdjustment>()
        {
            new TilesetAdjustment(
                0x04020035UL,
                new List<TileOffset>
                {
                    new TileOffset(1081, 3),
                    new TileOffset(1336, 1),
                }),
        };

        private static void AdjustReplayTiles(ulong replayVersion, bool g2tOnly)
        {
            try
            {
                foreach (TilesetAdjustment adjustment in _tilesetAdjustments)
                {
                    if (replayVersion < adjustment.Version)
                    {
                        foreach (TileOffset offset in adjustment.Offsets)
                        {
                            for (int i = 0; i < Glyph2Tile.Length; i++)
                                if (Glyph2Tile[i] >= offset.Position)
                                    Glyph2Tile[i] += offset.Amount;
                            /* GlyphTileFlags should work as is */
                            if (!g2tOnly)
                            {
                                short[] NewTile2Animation = new short[Tile2Animation.Length + offset.Amount];
                                short[] NewTile2Enlargement = new short[Tile2Enlargement.Length + offset.Amount];
                                short[] NewTile2Autodraw = new short[Tile2Autodraw.Length + offset.Amount];
                                Array.Copy(Tile2Animation, NewTile2Animation, Tile2Animation.Length);
                                Array.Copy(Tile2Enlargement, NewTile2Enlargement, Tile2Enlargement.Length);
                                Array.Copy(Tile2Autodraw, NewTile2Autodraw, Tile2Autodraw.Length);
                                for (int i = NewTile2Animation.Length - 1; i >= offset.Position + offset.Amount; i--)
                                {
                                    NewTile2Animation[i] = NewTile2Animation[i - offset.Amount];
                                    NewTile2Enlargement[i] = NewTile2Enlargement[i - offset.Amount];
                                    NewTile2Autodraw[i] = NewTile2Autodraw[i - offset.Amount];
                                }
                                for (int i = offset.Position + offset.Amount - 1; i >= offset.Position; i--)
                                {
                                    NewTile2Animation[i] = 0;
                                    NewTile2Enlargement[i] = 0;
                                    NewTile2Autodraw[i] = 0;
                                }
                                Tile2Animation = NewTile2Animation;
                                Tile2Enlargement = NewTile2Enlargement;
                                Tile2Autodraw = NewTile2Autodraw;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }

        }



        //public static async Task ListBlobPrefixes(BlobContainerClient container,
        //                                       string prefix,
        //                                       int? segmentSize)
        //{
        //    Debug.WriteLine("Listing All Blob Prefixes under " + (prefix != null ? prefix : "root"));
        //    try
        //    {
        //        // Call the listing operation and return pages of the specified size.
        //        var resultSegment = container.GetBlobsByHierarchyAsync(prefix: prefix, delimiter: GHConstants.AzureBlobStorageDelimiter)
        //            .AsPages(default, segmentSize);

        //        var enumer = resultSegment.GetAsyncEnumerator();

        //        try
        //        {
        //            // Enumerate the blobs returned for each page.
        //            while (await enumer.MoveNextAsync())
        //            {
        //                Page<BlobHierarchyItem> blobPage = enumer.Current;
        //                // A hierarchical listing may return both virtual directories and blobs.
        //                foreach (BlobHierarchyItem blobhierarchyItem in blobPage.Values)
        //                {
        //                    if (blobhierarchyItem.IsPrefix)
        //                    {
        //                        // Write out the prefix of the virtual directory.
        //                        Debug.WriteLine("Virtual directory prefix: " + blobhierarchyItem.Prefix);
        //                    }
        //                }
        //            }
        //        }
        //        catch (Exception e)
        //        {
        //            Debug.WriteLine(e.Message);
        //        }
        //        finally
        //        {
        //            if (enumer != null)
        //                await enumer.DisposeAsync();
        //        }
        //    }
        //    catch (Exception e)
        //    {
        //        Debug.WriteLine(e.Message);
        //    }
        //}

        //public static async Task ListBlobsFlatListing(BlobContainerClient blobContainerClient, string prefix, int? segmentSize)
        //{
        //    try
        //    {
        //        // Call the listing operation and return pages of the specified size.
        //        var blobs = blobContainerClient.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix);
        //        var resultSegment = blobs.AsPages(default, segmentSize);

        //        // Enumerate the blobs returned for each page.
        //        var enumer = resultSegment.GetAsyncEnumerator();
        //        try
        //        {
        //            while (await enumer.MoveNextAsync())
        //            {
        //                foreach (BlobItem blobItem in enumer.Current.Values)
        //                {
        //                    Debug.WriteLine(blobItem.Name);
        //                }
        //            }
        //        }
        //        catch (Exception e)
        //        {
        //            Debug.WriteLine(e.Message);
        //        }
        //        finally
        //        {
        //            if (enumer != null)
        //                await enumer.DisposeAsync();
        //        }
        //    }
        //    catch (Exception e)
        //    {
        //        Debug.WriteLine(e.Message);
        //    }
        //}

        /* Uploads a replay file under the player's folder, replacing a blob of the same name; granted may be null */
        public static async Task UploadFromFileAsync(IGHCloudContainer container, BlobClient granted, string fileName, string localFilePath, CancellationToken cancellationToken)
        {
            MaybeWriteGHLog("UploadFromFileAsync: UploadAsync: " + fileName + ", " + localFilePath);
            await WithCloudGrantRetryAsync(container, fileName, GHCloudAccess.Write, granted,
                c => c.UploadAsync(localFilePath, true, cancellationToken), cancellationToken);
        }

        /* Downloads a replay blob by its full name into the cloud download directory; granted may be null */
        public static async Task DownloadFileAsync(IGHCloudContainer container, BlobClient granted, string prefix, string blobName, long fileLength, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(blobName))
                return;

            string baseDir = Path.Combine(GHApp.GHPath, GHConstants.ReplayDownloadFromCloudDirectory);
            if (!Directory.Exists(baseDir))
                GHApp.CheckCreateDirectory(baseDir);
            string targetDir = baseDir;
            if (!string.IsNullOrWhiteSpace(prefix) && prefix.Length > 0)
            {
                string modPrefix = prefix[prefix.Length - 1] == GHConstants.AzureBlobStorageDelimiter[0] ? prefix.Substring(0, prefix.Length - 1) : prefix;
                targetDir = Path.Combine(targetDir, modPrefix);
                if (!Directory.Exists(targetDir))
                    GHApp.CheckCreateDirectory(targetDir);
            }
            string targetFile;
            if (string.IsNullOrWhiteSpace(prefix) || blobName.Length <= prefix.Length)
                targetFile = blobName;
            else
                targetFile = blobName.Substring(prefix.Length);
            string targetPath = Path.Combine(targetDir, targetFile);
            if (File.Exists(targetPath))
            {
                FileInfo fi = new FileInfo(targetPath);
                if (fi.Length != fileLength || fileLength <= 0)
                    File.Delete(targetPath);
                else /* Skip files with the right length */
                    return;
            }
            MaybeWriteGHLog("DownloadFileAsync: DownloadToAsync: " + targetPath);
            await WithCloudGrantRetryAsync(container, blobName, GHCloudAccess.Read, granted,
                c => c.DownloadToAsync(targetPath, cancellationToken), cancellationToken);
        }

        private static int _isSystemBrowserOpen = 0;
        public static bool IsSystemBrowserOpen { get { return Interlocked.CompareExchange(ref _isSystemBrowserOpen, 0, 0) != 0; } set { Interlocked.Exchange(ref _isSystemBrowserOpen, value ? 1 : 0); } }

        /* Whether a WebView can show web pages; on Linux it needs WebKitGTK */
        public static bool IsWebViewAvailable
        {
            get
            {
#if GNH_AVALONIA
                return GnollHackM.GHAvaloniaWebView.IsAvailable;
#else
                return true;
#endif
            }
        }

        public static async Task OpenBrowser(ContentPage page, string title, Uri uri, ForceBrowserOptions forceBrowser = ForceBrowserOptions.None)
        {
            if (!HasInternetAccess)
            {
                await DisplayMessageBox(page, "No Internet Connection", "An internet connection is required to open " + title + ".", "OK");
                return;
            }

            try
            {
                if (forceBrowser == ForceBrowserOptions.WebViewBrowser || (IsDesktop && IsWebViewAvailable && forceBrowser == ForceBrowserOptions.None))
                {
                    var wikiPage = new WikiPage(title, uri.ToString());
                    await Navigation.PushModalAsync(wikiPage);
                }
                else /* forceBrowser == ForceBrowserOptions.SystemBrowser || (!IsDesktop || !IsWebViewAvailable || forceBrowser != ForceBrowserOptions.None) */
                {
                    IsSystemBrowserOpen = true;
                    await Browser.OpenAsync(uri, BrowserLaunchMode.SystemPreferred);
                    IsSystemBrowserOpen = false;
                }
            }
            catch (Exception ex)
            {
                await DisplayMessageBox(page, "Cannot Open Web Page", "GnollHack cannot open the webpage at " + uri.OriginalString + ". Error: " + ex.Message, "OK");
            }
        }

        /// <summary>
        /// Asks the Overseer server which Terms of Service version it requires.
        /// Known is false when the server could not be asked or gave no usable answer;
        /// Version is null when the server enforces no Terms.
        /// </summary>
        public static async Task<(bool Known, string Version)> GetOverseerTermsVersionAsync()
        {
            string url = OverseerAddress + GHConstants.OverseerTermsVersionPath;
            try
            {
#if DEBUG
                using (var httpClient = UIUtils.CreateHttpClientForUrl(url, TimeSpan.FromSeconds(5)))
#else
                using (var httpClient = new HttpClient() { Timeout = TimeSpan.FromSeconds(5) })
#endif
                {
                    using (var response = await httpClient.GetAsync(url))
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                            return (false, null);

                        string json = await response.Content.ReadAsStringAsync();
                        var result = Newtonsoft.Json.Linq.JObject.Parse(json);
                        Newtonsoft.Json.Linq.JToken token;
                        if (!result.TryGetValue("version", out token))
                            return (false, null);

                        string version = (string)token;
                        if (string.IsNullOrWhiteSpace(version))
                            version = null;
                        return (true, version);
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("GetOverseerTermsVersionAsync failed: " + ex.Message);
                return (false, null);
            }
        }

        /* The server's answer, kept for the rest of the app run; a failed check is retried at the next opening */
        private static bool _overseerTermsVersionChecked = false;
        private static string _overseerTermsRequiredVersion = null;

        /// <summary>
        /// Makes sure the player has agreed to the Gnoll Overseer Terms and AI data sharing before
        /// anything is sent to Overseer, asking with <see cref="QueryOverseerTermsConsent"/> when needed.
        /// Returns false if the player cancels.
        /// </summary>
        public static async Task<bool> EnsureOverseerTermsAcceptedAsync(ContentPage contentPage, MessagePopupView messagePopup)
        {
            bool known;
            string version;
            if (_overseerTermsVersionChecked)
            {
                known = true;
                version = _overseerTermsRequiredVersion;
            }
            else
            {
                messagePopup.ShowNonBlockingPopup("Gnoll Overseer Terms", "Checking the Terms of Service... Please wait.");
                try
                {
                    (known, version) = await GetOverseerTermsVersionAsync();
                }
                finally
                {
                    messagePopup.HideNonBlockingPopup();
                }
                if (known)
                {
                    _overseerTermsRequiredVersion = version;
                    _overseerTermsVersionChecked = true;
                }
            }

            string accepted = OverseerTermsAcceptedVersion ?? "";
            if (known && version == null)
                return true; /* The server enforces no Terms */
            if (known && version == accepted)
                return true;
            if (!known && accepted != "")
                return true; /* The server asks inside Overseer if it needs a newer version */

            bool agreed = await QueryOverseerTermsConsent(contentPage, messagePopup);
            if (!agreed)
                return false;

            /* An unknown version never equals a server version, so the popup returns once the server names one */
            string acceptedVersion = known ? version : GHConstants.OverseerTermsUnknownVersion;
            OverseerTermsAcceptedVersion = acceptedVersion;
            Preferences.Set(GHConstants.OverseerTermsAcceptedVersionKey, acceptedVersion);
            return true;
        }

        private static MessagePopupView.PopupLink CreateLink(ContentPage contentPage, string text, string browserTitle, string url)
        {
            var linkSpan = new Span
            {
                Text = text,
                TextColor = GHColors.LightBlue,
                TextDecorations = TextDecorations.Underline,
                FontFamily = "Underwood"
            };

            Func<Task> open = () => OpenBrowser(contentPage, browserTitle, new Uri(url));
            var tapGestureRecognizer = new TapGestureRecognizer();
            tapGestureRecognizer.Tapped += async (s, e) =>
            {
                try
                {
                    await open();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
            };
            linkSpan.GestureRecognizers.Add(tapGestureRecognizer);
            return new MessagePopupView.PopupLink { Span = linkSpan, Open = open };
        }

        /* AI Data Processing Consent (Apple Guideline 5.1.2) */
        public static async Task<bool> QueryOverseerTermsConsent(ContentPage contentPage, MessagePopupView messagePopup)
        {
            var formattedConsentMessage = new FormattedString();
            formattedConsentMessage.Spans.Add(new Span
            {
                Text = "Gnoll Overseer is an AI assistant. When you use it, your chat messages, game data "
                + "and device information are sent to our server and processed by a third-party AI service "
                + "(OpenAI, Anthropic or Google). AI replies can be wrong."
                + Environment.NewLine + Environment.NewLine
                + "Your data is used only to generate responses. It is not used for advertising or sold."
                + Environment.NewLine + Environment.NewLine
                + "Please read the ",
                FontFamily = "Underwood"
            });

            MessagePopupView.PopupLink termsLink = CreateLink(contentPage, "Terms of Service", "Terms of Service", GHConstants.OverseerTermsOfServicePage);
            formattedConsentMessage.Spans.Add(termsLink.Span);
            formattedConsentMessage.Spans.Add(new Span { Text = " and the ", FontFamily = "Underwood" });
            MessagePopupView.PopupLink privacyLink = CreateLink(contentPage, "Privacy Policy", "Privacy Policy", GHConstants.OverseerPrivacyPolicyPage);
            formattedConsentMessage.Spans.Add(privacyLink.Span);

            formattedConsentMessage.Spans.Add(new Span
            {
                Text = "."
                + Environment.NewLine + Environment.NewLine
                + "By tapping I Agree, you confirm that you are at least 13 years old, and if you are under 18, "
                + "that your parent or guardian agrees to the Terms. You agree to the Gnoll Overseer Terms of Service.",
                FontFamily = "Underwood"
            });

            bool accepted = await messagePopup.ShowMessagePopupAsync(
                "Gnoll Overseer Terms and AI Data",
                formattedConsentMessage,
                new List<MessagePopupView.PopupLink> { termsLink, privacyLink },
                "I Agree",
                "Cancel");

            return accepted;
        }

        public static async Task ShowLegalLinksAsync(ContentPage contentPage, MessagePopupView messagePopup)
        {
            var formattedLegalMessage = new FormattedString();
            formattedLegalMessage.Spans.Add(new Span
            {
                Text = "Tap a document to read it." + Environment.NewLine + Environment.NewLine,
                FontFamily = "Underwood"
            });

            MessagePopupView.PopupLink overseerTermsLink = CreateLink(contentPage, "Gnoll Overseer Terms of Service", "Terms of Service", GHConstants.OverseerTermsOfServicePage);
            MessagePopupView.PopupLink overseerPrivacyLink = CreateLink(contentPage, "Gnoll Overseer Privacy Policy", "Privacy Policy", GHConstants.OverseerPrivacyPolicyPage);
            MessagePopupView.PopupLink appPrivacyLink = CreateLink(contentPage, "GnollHack App Privacy Policy", "Privacy Policy", GHConstants.GnollHackAppPrivacyPolicyPage);
            /* A half-height blank line between the links keeps them apart as tap targets */
            formattedLegalMessage.Spans.Add(overseerTermsLink.Span);
            formattedLegalMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine, FontFamily = "Underwood", FontSize = 8 });
            formattedLegalMessage.Spans.Add(overseerPrivacyLink.Span);
            formattedLegalMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine, FontFamily = "Underwood", FontSize = 8 });
            formattedLegalMessage.Spans.Add(appPrivacyLink.Span);

            await messagePopup.ShowMessagePopupAsync(
                "Legal",
                formattedLegalMessage,
                new List<MessagePopupView.PopupLink> { overseerTermsLink, overseerPrivacyLink, appPrivacyLink },
                "Close",
                focusFirstLink: true);
        }

        public static bool IsPageOnTopOfModalNavigationStack(Page page)
        {
            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage == null)
                return false;
            return topPage == page;
        }

        /* The page that takes input: the top modal page, else the game page, else the main page; null before the main
           page exists */
        public static Page GetInputTargetPage()
        {
            Page top = PageFromTopOfModalNavigationStack();
            if (top == null)
                top = CurrentGamePage;
            if (top == null)
                top = CurrentMainPage;
            return top;
        }

        public static Page PageFromTopOfModalNavigationStack()
        {
            Page topPage = null;
            try
            {
                //var stack = Navigation?.ModalStack;
                //topPage = (stack?.Count ?? 0) <= 0 ? null : stack[stack.Count - 1];
                topPage = Navigation?.ModalStack?.LastOrDefault(); /* Same using Linq */
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            return topPage;
        }

        public static string ParseSkiaSharpVersionString(string fullverid)
        {
            if (fullverid == null)
                return "Null";

            string res;

            int pluspos = fullverid.IndexOf("+");
            if (pluspos >= 0)
            {
                res = fullverid.Substring(0, pluspos);
#if !WINDOWS
                int previewpos = fullverid.IndexOf("preview", StringComparison.InvariantCultureIgnoreCase);
                if (previewpos >= 0)
                {
                    int lastdashpos = fullverid.LastIndexOf("-");
                    int lastdotpos = fullverid.LastIndexOf(".");
                    if (lastdotpos > lastdashpos && lastdashpos > 0 && lastdashpos < fullverid.Length - 1)
                    {
                        int previewLen = lastdotpos - lastdashpos;
                        if (previewLen > 1) //More than just the dash
                            res += fullverid.Substring(lastdashpos, previewLen);
                    }
                }
#endif
            }
            else
            {
                int dashpos = fullverid.IndexOf("-");
                if (dashpos >= 0)
                    res = fullverid.Substring(0, dashpos);
                else
                    res = fullverid;
            }
            return res;
        }

        private static string _lastUsedPlayerName = "";
        private static string _lastUsedTournamentPlayerName = "";
        private static int _gUITipsShown = 0;
        private static long _realPlayTime = 0L;

        public static string LastUsedPlayerName { get { return Interlocked.CompareExchange(ref _lastUsedPlayerName, null, null); } set { Interlocked.Exchange(ref _lastUsedPlayerName, value); } }
        public static string LastUsedTournamentPlayerName { get { return Interlocked.CompareExchange(ref _lastUsedTournamentPlayerName, null, null); } set { Interlocked.Exchange(ref _lastUsedTournamentPlayerName, value); } }
        public static bool GUITipsShown { get { return Interlocked.CompareExchange(ref _gUITipsShown, 0, 0) != 0; } set { Interlocked.Exchange(ref _gUITipsShown, value ? 1 : 0); } }
        public static long RealPlayTime { get { return Interlocked.CompareExchange(ref _realPlayTime, 0L, 0L); } set { Interlocked.Exchange(ref _realPlayTime, value); } }

        public static void SaveLastUsedTournamentPlayerName(string used_player_name)
        {
            LastUsedTournamentPlayerName = used_player_name;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    Preferences.Set("LastUsedTournamentPlayerName", used_player_name);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            });
        }

        public static void SaveLastUsedPlayerName(string used_player_name)
        {
            LastUsedPlayerName = used_player_name;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    Preferences.Set("LastUsedPlayerName", used_player_name);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            });
        }

        public static void SaveRealPlayTime(long totaltime)
        {
            RealPlayTime = totaltime;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    Preferences.Set("RealPlayTime", totaltime);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            });
        }

        private static readonly object _discoveredMusicLock = new object();
        private static List<DiscoveredMusic> _discoveredMusicList = new List<DiscoveredMusic>();
        private static long _discoveredMusicBits = 0L;
        private static bool _discoveredMusicFound = false;
        private static int _discoveredMusicSaveIndex = -1;
        public static long DiscoveredMusicBits { get { lock (_discoveredMusicLock) { return _discoveredMusicBits; } } set { lock (_discoveredMusicLock) { _discoveredMusicBits = value; } } }
        public static bool DiscoveredMusicFound { get { lock (_discoveredMusicLock) { return _discoveredMusicFound; } } }

        private static int _ghSoundCache = -1; /* PlayMusic generally calls with the same music every turn until the music changes, so it makes sense to check first if the ghsound is the same as previous one */
        public static void AddDiscoveredMusic(int ghsound)
        {
            if (ghsound == _ghSoundCache)
                return;
            _ghSoundCache = ghsound;

            lock (_discoveredMusicLock)
            {

                foreach (DiscoveredMusic discoveredMusic in _discoveredMusicList)
                {
                    if (discoveredMusic.ghsound == ghsound)
                        return;
                }
                _discoveredMusicList.Add(new DiscoveredMusic(ghsound));
                _discoveredMusicFound = true;
            }
        }

        public static void AddPreDiscoveredMusic()
        {
            lock (_discoveredMusicLock)
            {
                long bits = _discoveredMusicBits;
                for (int i = 0; i < GHSoundTrack.GnollHackSoundTracks.Count && i < 64; i++)
                {
                    long bit = 1L << i;
                    if ((bits & bit) != 0)
                    {
                        GHSoundTrack track = GHSoundTrack.GnollHackSoundTracks[i];
                        if (track.GHSoundList.Count > 0)
                        {
                            for (int k = 0; k < track.GHSoundList.Count; k++)
                            {
                                AddDiscoveredMusic(track.GHSoundList[k]);
                            }
                        }
                    }
                }
            }
        }

        public static void ProcessDiscoveredMusic()
        {
            bool changed = false;
            long bits = 0L;
            lock (_discoveredMusicLock)
            {
                if (!_discoveredMusicFound)
                    return;

                bits = _discoveredMusicBits;
                for (int j = _discoveredMusicSaveIndex + 1; j < _discoveredMusicList.Count; j++)
                {
                    DiscoveredMusic discoveredMusic = _discoveredMusicList[j];
                    for (int i = 0; i < GHSoundTrack.GnollHackSoundTracks.Count && i < 64; i++)
                    {
                        long bit = 1L << i;
                        if ((bits & bit) == 0)
                        {
                            /* Note: Several soundtracks can be present in the same ghsound */
                            GHSoundTrack track = GHSoundTrack.GnollHackSoundTracks[i];
                            if (track.GHSoundList.Contains(discoveredMusic.ghsound))
                            {
                                bits |= bit;
                                changed = true;
                            }
                        }
                    }
                }
                if (changed)
                {
                    _discoveredMusicBits = bits;
                }
                _discoveredMusicFound = false;
                _discoveredMusicSaveIndex = _discoveredMusicList.Count - 1;
            }
            if (changed)
            {
                SetDiscoveredTracks(bits, true, false);
            }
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

        /* The DiscoveredMusicBits preference and its user-data copy only ever gain bits, so they are reconciled to
           their union. Returns the union of the copies that exist. setPreference: the preference must be set to it.
           setUserData: the user data must be set to it. saveUserData: that change must also be written to disk;
           false when the user data had no value, which is set in memory only. */
        private static long MergeDiscoveredMusic(bool preferenceExists, long preferenceBits, bool userDataExists,
            long userDataBits, out bool setPreference, out bool setUserData, out bool saveUserData)
        {
            long merged = (preferenceExists ? preferenceBits : 0L) | (userDataExists ? userDataBits : 0L);
            setPreference = userDataExists && (!preferenceExists || merged != preferenceBits);
            setUserData = preferenceExists && (!userDataExists || merged != userDataBits);
            saveUserData = setUserData && userDataExists;
            return merged;
        }

        public static void CheckUserData()
        {
            try
            {
                bool preferenceExists = Preferences.ContainsKey("DiscoveredMusicBits");
                long preferenceBits = preferenceExists ? Preferences.Get("DiscoveredMusicBits", 0L) : 0L;
                bool userDataExists = UserDataContainsDiscoveredTracks();
                long userDataBits = GetDiscoveredTracks();
                bool setPreference, setUserData, saveUserData;
                long mergedBits = MergeDiscoveredMusic(preferenceExists, preferenceBits,
                    userDataExists, userDataBits, out setPreference, out setUserData, out saveUserData);
                if (setUserData)
                    AddUserData("DiscoveredMusicBits", mergedBits, !saveUserData, out long changedBits);
                if (setPreference)
                    Preferences.Set("DiscoveredMusicBits", mergedBits);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static bool UserDataContainsDiscoveredTracks()
        {
            return _userData != null && _userData.LongDictionary.ContainsKey("DiscoveredMusicBits");
        }

        public static long GetDiscoveredTracks()
        {
            return GetUserData("DiscoveredMusicBits", 0L);
        }

        public static long GetUserData(string key, long defVal)
        {
            if (string.IsNullOrEmpty(key))
                return defVal;
            if (_userData == null)
                return defVal;
            if (_userData.LongDictionary.TryGetValue(key, out long res))
                return res;
            return defVal;
        }

        public static void SetDiscoveredTracks(long val, bool preferencesToo, bool initial)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (preferencesToo)
                        Preferences.Set("DiscoveredMusicBits", val);
                    AddUserData("DiscoveredMusicBits", val, initial, out long changedBits);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            });
        }

        public static void AddGainedAchievements()
        {
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                long val = GetUserData(GHConstants.AchievementLongPrefix + i, 0L);
                _achievements[i] = val;
            }
        }

        public static void CalculateAchievementsInCategory(int categoryId, out int gainedCount, out int visibleCount)
        {
            int achievementLongIdx;
            int achievementBitIdx;
            long achievementBit;
            var achievementList = AchievementDefinitions;
            gainedCount = visibleCount = 0;
            for (int i = 0; i < achievementList.Length; i++)
            {
                Achievement achievement = achievementList[i];
                if (achievement == null)
                    continue;
                if (categoryId >= 0 && achievement.CategoryId != categoryId)
                    continue;
                achievementLongIdx = i / 64;
                achievementBitIdx = i % 64;
                achievementBit = 1L << achievementBitIdx;
                if (!IsAchievementVisible(i))
                    continue;
                visibleCount++;
                if ((_achievements[achievementLongIdx] & achievementBit) != 0L)
                    gainedCount++;
            }
        }

        public static void InitAchievements()
        {
            /* Most important ones, starting and main quests */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR] =
                new Achievement("The Amulet of Yendor", "Find and obtain the possession of the fabled Amulet of Yendor",
                (int)gui_achievement_categories.Playthrough, -1);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE] =
                new Achievement("Bottom of the Dungeon", "Reach the bottom of the Dungeons of Doom",
                (int)gui_achievement_categories.Exploration, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_OPTIONAL_QUEST] =
                new Achievement("Optional Quest", "Complete the optional quest with any character",
                (int)gui_achievement_categories.Playthrough, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_THE_QUEST] =
                new Achievement("The Quest", "Complete the Quest branch",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BELL_OF_OPENING] =
                new Achievement("The Bell of Opening", "Find and obtain the possession of the Bell of Opening",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_CANDELABRUM_OF_INVOCATION] =
                new Achievement("The Candelabrum of Invocation", "Find and obtain the possession of the Candelarbrum of Invocation",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BOOK_OF_THE_DEAD] =
                new Achievement("The Book of the Dead", "Find and obtain the possession of the Book of the Dead",
                (int)gui_achievement_categories.Playthrough, 0, false);


            /* Gameplay */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PLAYED_GAME_IN_CLASSIC_MODE] =
                new Achievement("Play in Classic Mode", "Start a game in classic mode",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_IDENTIFIED_AN_ITEM] =
                new Achievement("Identify an Item", "Use any of the identification means in the game",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_USED_WAND_OF_PROBING] =
                new Achievement("Probing", "Use a wand or spell of probing to probe something",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_MADE_A_WISH] =
                new Achievement("Make a Wish", "Wish for an object using any means in the game",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CONSULTED_ORACLE] =
                new Achievement("Consult the Oracle", "Locate the Oracle and buy a consultation",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENGRAVED_ELBERETH] =
                new Achievement("Engrave Elbereth", "Engrave the name of Elbereth on the ground to protect you",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SOLVED_CASTLE_TUNE] =
                new Achievement("Castle Tune", "Solve the castle tune to control the drawbridge",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_GENOCIDED_MONSTERS] =
                new Achievement("Genocide", "Genocide a type of monsters using any means available in the game",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_BROKE_CHEST_LOCK_BY_KICKING] =
                new Achievement("Kick Chest Lock", "Break the lock on a locked chest or box by kicking",
                (int)gui_achievement_categories.Gameplay, 0);
            //AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_KICKED_IN_LOCKED_DOOR] =
            //    new Achievement("Kick In Locked Door", "Break a locked door by kicking",
            //    (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_SECRET_DOOR_OR_PASSAGE] =
                new Achievement("Secret Door or Passage", "Find a secret door or passage by searching or other means",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_POLYMORPHED_FORM] =
                new Achievement("Polymorph Self", "Polymorphed one's own form",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DISARMED_TRAP] =
                new Achievement("Disarm Trap", "Disarm any trap in the game",
                (int)gui_achievement_categories.Gameplay, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_IDENTIFIED_BLESSEDNESS_ON_ALTAR] =
                new Achievement("Blessedness on Altar", "Determine an object's blessed or cursed status by dropping it on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PRAYED] =
                new Achievement("Praying", "Pray successfully to your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SACRIFICED] =
                new Achievement("Sacrifice", "Sacrifice a suitable corpse to your god on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_WAS_GIFTED_ARTIFACT] =
                new Achievement("Gift of God", "Receive an item gifted by your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_WAS_CROWNED] =
                new Achievement("Crowning", "Become crowned by your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CREATED_HOLY_WATER_ON_ALTAR] =
                new Achievement("Create Holy Water", "Create holy water by praying on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CONVERTED_ALTAR] =
                new Achievement("Convert an Altar", "Convert an altar to your alignment by sacrificing a corpse on it",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DETERMINED_CURSED_STATUS_WITH_PET] =
                new Achievement("Cursed Item Eschewed", "Observe a pet reluctantly step over a cursed item on the floor",
                (int)gui_achievement_categories.Gameplay, 0, false);

            /* Experience levels */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5] =
                new Achievement("Experience Level 5", "Reach experience level 5 with any character", "Experience Level 05",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10] =
                new Achievement("Experience Level 10", "Reach experience level 10 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15] =
                new Achievement("Experience Level 15", "Reach experience level 15 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20] =
                new Achievement("Experience Level 20", "Reach experience level 20 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25] =
                new Achievement("Experience Level 25", "Reach experience level 25 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_30] =
                new Achievement("Experience Level 30", "Reach experience level 30 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_35] =
                new Achievement("Experience Level 35", "Reach experience level 35 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_30);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_40] =
                new Achievement("Experience Level 40", "Reach experience level 40 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_35);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_45] =
                new Achievement("Experience Level 45", "Reach experience level 45 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_40);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_50] =
                new Achievement("Experience Level 50", "Reach experience level 50 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_45);

            /* Combat */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_WIZARD_OF_YENDOR] =
                new Achievement("Defeat the Wizard", "Defeat the Wizard of Yendor",
                (int)gui_achievement_categories.Combat, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MEDUSA] =
                new Achievement("Defeat Medusa", "Defeat Medusa, a legendary monster with a petrifying gaze",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_QUEST_NEMESIS] =
                new Achievement("Defeat Quest Nemesis", "Defeat a quest nemesis",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_VLAD_THE_IMPALER] =
                new Achievement("Defeat Vlad the Impaler", "Defeat Vlad the Impaler, Lord of the Vampires",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_HIGH_PRIEST_OF_MOLOCH] =
                new Achievement("Defeat High Priest of Moloch", "Defeat the High Priest of Moloch at the Sanctum",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_SANCTUM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YACC] =
                new Achievement("Defeat Yacc", "Defeat Yacc, the Demon Lord of Bovines",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MODRON_PRIMUS] =
                new Achievement("Defeat Modron Primus", "Defeat the Modron Primus, Ruler of the Modrons",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_PROTONUS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEMOGORGON] =
                new Achievement("Defeat Demogorgon", "Defeat Demogorgon, the Prince of Demons",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ASMODEUS] =
                new Achievement("Defeat Asmodeus", "Defeat Asmodeus, Arch-Devil and Ruler of Nine Hells",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DISPATER] =
                new Achievement("Defeat Dispater", "Defeat Dispater, Arch-Devil and ruler of Dis",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAALZEBUB] =
                new Achievement("Defeat Baalzebub", "Defeat Baalzebub, Arch-Devil and Lord of Lies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORCUS] =
                new Achievement("Defeat Orcus", "Defeat Orcus, the Demon Prince of the Undead",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YEENAGHU] =
                new Achievement("Defeat Yeenaghu", "Defeat Yeenaghu, the Demon Lord of Gnolls",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_JUBILEX] =
                new Achievement("Defeat Jubilex", "Defeat Jubilex, the Faceless Lord, Demon Lord of Slimes",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GERYON] =
                new Achievement("Defeat Geryon", "Defeat Geryon, the Arch-Devil",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAPHOMET] =
                new Achievement("Defeat Baphomet", "Defeat Baphomet, the Demon Prince of Minotaurs",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_DEMON_PRINCES] =
                new Achievement("Defeat Lords of Gehennom", "Defeat all arch-devils, demon lords, and demon princes",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TARRASQUE] =
                new Achievement("Defeat Tarrasque", "Defeat the Tarrasque, the great reptilian punisher",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEATH] =
                new Achievement("Defeat Death", "Defeat Death, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_PESTILENCE] =
                new Achievement("Defeat Pestilence", "Defeat Pestilence, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_FAMINE] =
                new Achievement("Defeat Famine", "Defeat Famine, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_RIDERS] =
                new Achievement("Defeat All Horsemen", "Defeat Death, Famine, and Pestilence",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_CERBERUS] =
                new Achievement("Defeat Cerberus", "Defeat Cerberus, the three-headed hell hound",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_AMONKET] =
                new Achievement("Defeat Amonket", "Defeat Amonket, the ruler of the Greater Mummies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_CROESUS] =
                new Achievement("Defeat Croesus", "Defeat Croesus, the ruler of Fort Ludious",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GARGANTUAN_MIMIC] =
                new Achievement("Defeat Gargantuan Mimic", "Defeat the Gargantuan Mimic, the largest and meanest mimic in the Dungeons of Doom",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_XAN] =
                new Achievement("Defeat Xan", "Defeat a xan, a troublesome insect",
                (int)gui_achievement_categories.Combat, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORC_AND_A_PIE] =
                new Achievement("Orc and a Pie", "Defeat the orc guarding a pie",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORC_CAPTAIN_AND_A_PIE] =
                new Achievement("Orc Captain and Many Pies", "Defeat the orc captain guarding a box full of pies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_LICH] =
                new Achievement("Defeat Lich", "Defeat any type of lich, a high-level undead wizard",
                (int)gui_achievement_categories.Combat, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MASTER_LICH] =
                new Achievement("Defeat Master Lich", "Defeat a lich of at least master level",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_LICH);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ARCH_LICH] =
                new Achievement("Defeat Arch-Lich", "Defeat an arch-lich, the most powerful type of lich",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MASTER_LICH);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TENTACLED_ONE] =
                new Achievement("Defeat Tentacled One", "Defeat any type of a tentacled one, a brain-eating horror",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ELDER_TENTACLED_ONE] =
                new Achievement("Defeat Elder Tentacled One", "Defeat an elder tentacled one, a powerful brain-eating horror",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TENTACLED_ONE);


            /* Exploration */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5] =
                new Achievement("Dungeon Level 5", "Reach dungeon level 5 with any character", "Dungeon Level 05",
                (int)gui_achievement_categories.Exploration, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10] =
                new Achievement("Dungeon Level 10", "Reach dungeon level 10 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15] =
                new Achievement("Dungeon Level 15", "Reach dungeon level 15 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_20] =
                new Achievement("Dungeon Level 20", "Reach dungeon level 20 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MEDUSA_ISLAND] =
                new Achievement("Medusa Level", "Reach the Medusa's Island in the Dungeons of Doom",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES] =
                new Achievement("Gnomish Mines", "Find and enter the Gnomish Mines",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MINE_TOWN] =
                new Achievement("Visit Mine Town", "Find and visit Mine Town",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MINES_END] =
                new Achievement("Reach Mines' End", "Descend to the bottom of the Gnomish Mines",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_GLADSTONE] =
                new Achievement("Find Gladstone", "Find and obtain the possession of the Gladstone",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN] =
                new Achievement("Sokoban", "Find Sokoban, a tower with a boulder puzzle",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_TOP_OF_SOKOBAN] =
                new Achievement("Reach the Top of Sokoban", "Reach the top level of Sokoban",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SOLVED_SOKOBAN] =
                new Achievement("Solve Sokoban", "Solve the Sokoban puzzles",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_LARGE_CIRCULAR_DUNGEON] =
                new Achievement("Large Circular Dungeon", "Find the Large Circular Dungeon",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_QUANTUM_CORE] =
                new Achievement("Reach Quantum Core", "Find and enter the Quantum Core",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_LARGE_CIRCULAR_DUNGEON);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_FORT_LUDIOUS] =
                new Achievement("Fort Ludious", "Find Fort Ludious",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_HELLISH_PASTURES] =
                new Achievement("Hellish Pastures", "Locate and enter the Hellish Pastures, a special branch of Gehennom",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_PLANE_OF_THE_MODRON] =
                new Achievement("Plane of the Modron", "Locate and enter the Plane of Modron",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_PROTONUS] =
                new Achievement("Protonus", "Enter the final level to the Plane of the Modron",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_PRIME_CODEX] =
                new Achievement("The Prime Codex", "Find and obtain the possession of the Prime Codex",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM] =
                new Achievement("Gehennom", "Reach Gehennom",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_BOTTOM_OF_GEHENNOM] =
                new Achievement("Invocation Level", "Reach the bottom of Gehennom",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_VALLEY_OF_THE_DEAD] =
                new Achievement("Valley of the Dead", "Reach the Valley of the Dead",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_WIZARD_TOWER] =
                new Achievement("Wizard's Tower", "Reach the Tower of the Wizard of Yendor",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_VLAD_TOWER] =
                new Achievement("Vlad's Tower", "Reach the Tower of the Vlad the Impaler",
                (int)gui_achievement_categories.Exploration, 0, false);


            /* Playthrough */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST] =
                new Achievement("Enter the Quest", "Locate and enter the Quest branch",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_FINAL_QUEST_LEVEL] =
                new Achievement("Lair of Quest Nemesis", "Enter the final quest level to face the quest nemesis",
                (int)gui_achievement_categories.Playthrough, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_VIBRATING_SQUARE] =
                new Achievement("Vibrating Square", "Find the vibrating square at the bottom of Gehennom",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_BOTTOM_OF_GEHENNOM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PERFORMED_THE_RITUAL] =
                new Achievement("Invocation Ritual", "Perform the Invocation Ritual",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_VIBRATING_SQUARE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_SANCTUM] =
                new Achievement("Sanctum of Moloch", "Enter the Sanctum of Moloch",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_PERFORMED_THE_RITUAL);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_ELEMENTAL_PLANES] =
                new Achievement("Elemental Planes", "Reach the end game",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_ASTRAL_PLANE] =
                new Achievement("Astral Plane", "Reach the final level of the end game",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR);

            /* Ascension */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED] =
                new Achievement("Ascended", "Win the game by ascending a character to demigodhood",
                (int)gui_achievement_categories.Ascension, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE] =
                new Achievement("Ascended in Classic Mode", "Ascended a character in classic mode",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended at Expert", "Ascended a character at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended at Master", "Ascended a character at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended at Grand Master", "Ascended a character at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_ONE_MILLION_POINTS] =
                new Achievement("Ascended with Million Points", "Ascended a character with at least a million points", "Ascended with 001 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIVE_MILLION_POINTS] =
                new Achievement("Ascended with 5 Million Points", "Ascended a character with at least 5 million points", "Ascended with 005 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_ONE_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_TEN_MILLION_POINTS] =
                new Achievement("Ascended with 10 Million Points", "Ascended a character with at least 10 million points", "Ascended with 010 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIVE_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIFTY_MILLION_POINTS] =
                new Achievement("Ascended with 50 Million Points", "Ascended a character with at least 50 million points", "Ascended with 050 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_TEN_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_HUNDRED_MILLION_POINTS] =
                new Achievement("Ascended with 100 Million Points", "Ascended a character with at least 100 million points", "Ascended with 100 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIFTY_MILLION_POINTS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Expert", "Ascended an archaeologist at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Expert", "Ascended a barbarian at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Expert", "Ascended a caveman/woman at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Healer at Expert", "Ascended a healer at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Knight at Expert", "Ascended a knight at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Monk at Expert", "Ascended a monk at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Priest at Expert", "Ascended a priest at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Ranger at Expert", "Ascended a ranger at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Rogue at Expert", "Ascended a rogue at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Samurai at Expert", "Ascended a samurai at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Expert", "Ascended a valkyrie at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Tourist at Expert", "Ascended a tourist at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Wizard at Expert", "Ascended a wizard at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended All Roles at Expert", "Ascended all roles at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -11, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Expert", "Ascended a character within 40,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Expert", "Ascended a character within 35,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Expert", "Ascended a character within 30,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Expert", "Ascended a character within 25,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Expert", "Ascended a character within 20,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Expert", "Ascended a character within 15,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_20000_TURNS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Master", "Ascended an archaeologist at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Master", "Ascended a barbarian at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Master", "Ascended a caveman/woman at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Healer at Master", "Ascended a healer at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Knight at Master", "Ascended a knight at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Monk at Master", "Ascended a monk at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Priest at Master", "Ascended a priest at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Ranger at Master", "Ascended a ranger at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Rogue at Master", "Ascended a rogue at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Samurai at Master", "Ascended a samurai at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Master", "Ascended a valkyrie at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Tourist at Master", "Ascended a tourist at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Wizard at Master", "Ascended a wizard at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended All Roles at Master", "Ascended all roles at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -12, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Master", "Ascended a character within 40,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Master", "Ascended a character within 35,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Master", "Ascended a character within 30,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Master", "Ascended a character within 25,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Master", "Ascended a character within 20,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Master", "Ascended a character within 15,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_20000_TURNS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Grand Master", "Ascended an archaeologist at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Grand Master", "Ascended a barbarian at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Grand Master", "Ascended a caveman/woman at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Healer at Grand Master", "Ascended a healer at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Knight at Grand Master", "Ascended a knight at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Monk at Grand Master", "Ascended a monk at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Priest at Grand Master", "Ascended a priest at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Ranger at Grand Master", "Ascended a ranger at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Rogue at Grand Master", "Ascended a rogue at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Samurai at Grand Master", "Ascended a samurai at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Grand Master", "Ascended a valkyrie at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Tourist at Grand Master", "Ascended a tourist at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Wizard at Grand Master", "Ascended a wizard at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended All Roles at Grand Master", "Ascended all roles at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -13, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Grand Master", "Ascended a character within 40,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Grand Master", "Ascended a character within 35,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Grand Master", "Ascended a character within 30,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Grand Master", "Ascended a character within 25,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Grand Master", "Ascended a character within 20,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Grand Master", "Ascended a character within 15,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_20000_TURNS);

        }


        private static GHUserData _userData = null;
        private static int _userDataNeedsSavingToDisk = 0;
        public static bool UserDataNeedsSavingToDisk { get { return Interlocked.CompareExchange(ref _userDataNeedsSavingToDisk, 0, 0) != 0; } set { Interlocked.Exchange(ref _userDataNeedsSavingToDisk, value ? 1 : 0); } }
        public static void ReadUserData()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            if (File.Exists(filePath))
            {
                bool readSuccessful = false;
                try
                {
                    using (FileStream fs = File.OpenRead(filePath))
                    {
                        using (StreamReader sr = new StreamReader(fs))
                        {
                            string json = sr.ReadToEnd();
                            _userData = JsonConvert.DeserializeObject<GHUserData>(json);
                            readSuccessful = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
                if (!readSuccessful)
                {
                    try
                    {
                        File.Delete(filePath);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }

            if (_userData == null)
                _userData = new GHUserData();
        }

        public static void DeleteUserData()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            if (_userData != null)
                _userData.Clear();
        }

        public static bool AddUserData(string key, long val, bool initial, out long changedVal, bool addBit = false)
        {
            bool addSuccessful = false;
            if (_userData == null)
                _userData = new GHUserData();
            changedVal = 0;
            if (_userData != null)
            {
                /* Add first */
                if (key != null)
                {
                    if (_userData.LongDictionary.ContainsKey(key))
                    {
                        try
                        {
                            if (addBit)
                            {
                                long oldVal = _userData.LongDictionary[key];
                                long newVal = oldVal | val;
                                if (newVal != oldVal)
                                {
                                    _userData.LongDictionary[key] = newVal;
                                    changedVal = newVal & ~oldVal;
                                    addSuccessful = true;
                                }
                            }
                            else
                            {
                                if (_userData.LongDictionary[key] != val)
                                {
                                    _userData.LongDictionary[key] = val;
                                    changedVal = val;
                                    addSuccessful = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                    }
                    else
                    {
#if GNH_MAUI
                        addSuccessful = _userData.LongDictionary.TryAdd(key, val);
                        if (addSuccessful)
                            changedVal = val;
#else
                        try
                        {
                            _userData.LongDictionary.Add(key, val);
                            addSuccessful = true;
                            changedVal = val;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
#endif
                    }
                }

                /* Then queue for writing to disk (and only if the value did change) */
                if (addSuccessful && !initial)
                {
                    UserDataNeedsSavingToDisk = true;
                }
            }
            return addSuccessful;
        }

        public static bool AddUserData(string key, bool val, bool initial = false)
        {
            bool addSuccessful = false;
            if (_userData == null)
                _userData = new GHUserData();
            if (_userData != null)
            {
                /* Add first */
                if (key != null)
                {
                    if (_userData.BoolDictionary.ContainsKey(key))
                    {
                        try
                        {
                            if (_userData.BoolDictionary[key] != val)
                            {
                                _userData.BoolDictionary[key] = val;
                                addSuccessful = true;
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                    }
                    else
                    {
#if GNH_MAUI
                        addSuccessful = _userData.BoolDictionary.TryAdd(key, val);
#else
                        try
                        {
                            _userData.BoolDictionary.Add(key, val);
                            addSuccessful = true;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
#endif
                    }
                }

                /* Then queue for writing to disk (and only if the value did change) */
                if (addSuccessful && !initial)
                {
                    UserDataNeedsSavingToDisk = true;
                }
            }
            return addSuccessful;
        }

        public static void CheckWriteUserDataToDisk()
        {
            if (UserDataNeedsSavingToDisk)
            {
                try
                {
                    WriteUserDataToDisk();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static void WriteUserDataToDisk()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            try
            {
                if (File.Exists(filePath))
                    File.Delete(filePath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            try
            {
                if (!Directory.Exists(dirPath))
                    CheckCreateDirectory(dirPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            if (_userData == null)
                return;
            try
            {
                using (FileStream fs = File.OpenWrite(filePath))
                {
                    using (StreamWriter sr = new StreamWriter(fs))
                    {
                        string json = JsonConvert.SerializeObject(_userData);
                        sr.Write(json);
                    }
                }
                UserDataNeedsSavingToDisk = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static readonly AchievementCategory[] AchievementCategories =
        {
            new AchievementCategory("Gameplay"),
            new AchievementCategory("Combat"),
            new AchievementCategory("Exploration"),
            new AchievementCategory("Playthrough"),
            new AchievementCategory("Ascension"),
        };

        public static readonly AchievementTier[] AchievementTiers =
        {
            new AchievementTier("Novice", 0),
            new AchievementTier("Explorer", 
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5 },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5 },
                }),
            new AchievementTier("Dungeoneer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10 },
                }),
            new AchievementTier("Venturer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15 },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST },
                }),
            new AchievementTier("Adventurer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BELL_OF_OPENING },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_THE_QUEST },
                }),
            new AchievementTier("Grand Adventurer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM, },
                }),
            new AchievementTier("Hero",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_CANDELABRUM_OF_INVOCATION, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_VLAD_THE_IMPALER, },
                }),
            new AchievementTier("Grand Hero",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BOOK_OF_THE_DEAD, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_WIZARD_OF_YENDOR, },
                }),
            new AchievementTier("Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR, },
                }),
            new AchievementTier("Ascended Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED, },
                }),
            new AchievementTier("Ascended Grand Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE, },
                }),
            new AchievementTier("Ascended Grand Hero of Yendor", "Expert Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY),
            new AchievementTier("Ascended Grand Hero of Yendor", "Master Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY),
            new AchievementTier("Ascended Grand Hero of Yendor", "Grand Master Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY),
        };

        public static readonly AchievementBundle[] AchievementBundles =
        {
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_EXPERT_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_EXPERT_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_MASTER_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_MASTER_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_GRAND_MASTER_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_GRAND_MASTER_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_RIDERS,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEATH,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_FAMINE,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_PESTILENCE,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_DEMON_PRINCES,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEMOGORGON,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ASMODEUS,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DISPATER,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAALZEBUB,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORCUS,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YEENAGHU,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_JUBILEX,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GERYON,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAPHOMET,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YACC,
                }),
        };

        public static readonly Achievement[] AchievementDefinitions = new Achievement[(int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS];

        /* Access only from the main thread */
        private static long[] _achievements = new long[GHConstants.NumGuiAchievementLongs];
        /* Access from any thread */
        public static readonly ConcurrentQueue<int> AchievementQueue = new ConcurrentQueue<int>();

        public static bool IsAchievementGained(int achievementId)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;

            int achievementLongIdx = achievementId / 64;
            int achievementBitIdx = achievementId % 64;
            long achievementBit = 1L << achievementBitIdx;
            return (_achievements[achievementLongIdx] & achievementBit) != 0L;
        }

        public static bool IsAchievementGainedWithNewBits(int achievementId, long[] newBitArray)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;

            int achievementLongIdx = achievementId / 64;
            int achievementBitIdx = achievementId % 64;
            long achievementBit = 1L << achievementBitIdx;
            return ((_achievements[achievementLongIdx] | newBitArray[achievementLongIdx]) & achievementBit) != 0L;
        }

        public static bool IsAchievementVisible(int achievementId)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;
            Achievement achivement = AchievementDefinitions[achievementId];
            if (achivement == null)
                return false;
            if (achivement.IsVisible)
                return true;
            if (IsAchievementGained(achievementId))
                return true;
            if (achivement.MadeVisibleById > 0)
                return IsAchievementGained(achivement.MadeVisibleById);
            return false;
        }

        public static List<int> GetAchievementsGained()
        {
            List<int> achievementsGained = new List<int>();
            if (_userData == null)
                return achievementsGained;
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                if (_userData.LongDictionary.TryGetValue(GHConstants.GainedAchievementLongPrefix + i, out long bits))
                {
                    if (bits != 0)
                    {
                        for (int j = 0; j < 64; j++)
                        {
                            long bit = 1L << j;
                            if ((bits & bit) != 0)
                            {
                                achievementsGained.Add(i * 64 + j);
                            }
                        }
                    }
                }
            }
            return achievementsGained;
        }

        public static List<int> GetAchievementsUnlocked(List<int> achievementsGained)
        {
            List<int> achievementsUnlocked = new List<int>();
            if (achievementsGained != null && achievementsGained.Count > 0)
            {
                foreach (int achievementId in achievementsGained)
                {
                    for (int i = 0; i < (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS; i++)
                    {
                        Achievement achievement = AchievementDefinitions[i];
                        if (achievement == null || achievement.IsVisible || achievement.MadeVisibleById != achievementId)
                            continue;
                        if (!achievementsUnlocked.Contains(i) && !achievementsGained.Contains(i))
                            achievementsUnlocked.Add(i);
                    }
                }
            }
            return achievementsUnlocked;
        }

        public static void ClearAchievementsFromMemory()
        {
            Array.Clear(_achievements, 0, _achievements.Length);
        }

        public static void ClearAchievementsGained()
        {
            if (_userData == null)
                return;

            bool didSomething = false;
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                if (_userData.LongDictionary.ContainsKey(GHConstants.GainedAchievementLongPrefix + i))
                {
                    _userData.LongDictionary.Remove(GHConstants.GainedAchievementLongPrefix + i);
                    didSomething = true;
                }
            }
            if (didSomething)
            {
                WriteUserDataToDisk();
                UserDataNeedsSavingToDisk = false;
            }
        }

        public static bool IsNewAchievementTierGained()
        {
            if (_userData == null)
                return false;
            if (_userData.BoolDictionary.ContainsKey(GHConstants.GainedAchievementTierKey))
                return true;
            else return false;
        }

        public static void ClearAchievementTierGained()
        {
            if (_userData == null)
                return;

            bool didSomething = false;
            if (_userData.BoolDictionary.ContainsKey(GHConstants.GainedAchievementTierKey))
            {
                _userData.BoolDictionary.Remove(GHConstants.GainedAchievementTierKey);
                didSomething = true;
            }
            if (didSomething)
            {
                WriteUserDataToDisk();
                UserDataNeedsSavingToDisk = false;
            }
        }

        public static void AddPendingAchievement(int achievementId)
        {
            AchievementQueue.Enqueue(achievementId);
        }

        public static void ProcessPendingAchievements()
        {
            if (AchievementQueue.IsEmpty)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                long[] resultBits = new long[GHConstants.NumGuiAchievementLongs];
                Array.Clear(resultBits, 0, resultBits.Length);
                bool didDoSomething = false;
                while (AchievementQueue.TryDequeue(out int achievementId))
                {
                    didDoSomething = true;
                    int achievementLongIdx = achievementId / 64;
                    int achievementBitIdx = achievementId % 64;
                    long achievementBit = 1L << achievementBitIdx;
                    resultBits[achievementLongIdx] |= achievementBit;
                }
                if (!didDoSomething)
                    return;

                /* Check bundles and mark their achievements gained */
                foreach (var bundle in AchievementBundles)
                {
                    if (IsAchievementGained(bundle.AchievementId))
                        continue;
                    bool areAllComponentAchievementsGained = true;
                    foreach(int componentAchievementId in bundle.BundleAchievements)
                    {
                        if (!IsAchievementGainedWithNewBits(componentAchievementId, resultBits))
                        {
                            areAllComponentAchievementsGained = false;
                            break;
                        }
                    }
                    if (areAllComponentAchievementsGained)
                    {
                        int achievementLongIdx = bundle.AchievementId / 64;
                        int achievementBitIdx = bundle.AchievementId % 64;
                        long achievementBit = 1L << achievementBitIdx;
                        resultBits[achievementLongIdx] |= achievementBit;
                    }
                }

                /* Record old tier */
                AchievementTier oldTier = GetAchievementTier();

                for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
                {
                    if (resultBits[i] == 0)
                        continue;

                    /* Write achievements to memory */
                    _achievements[i] |= resultBits[i];

                    /* Write achievements to user data, which will be marked to be written to disk later */
                    try
                    {
                        if (AddUserData(GHConstants.AchievementLongPrefix + i, resultBits[i], false, out long changedBits, true))
                            AddUserData(GHConstants.GainedAchievementLongPrefix + i, changedBits, false, out long changedGainedBits, true);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }

                /* Check new tier */
                AchievementTier newTier = GetAchievementTier();
                if (oldTier != newTier)
                    AddUserData(GHConstants.GainedAchievementTierKey, true);
            });
        }

        public static bool IsTierAchieved(AchievementTier tier)
        {
            if (tier == null)
                return false;
            if (tier.UnlockAchievements.Count == 0)
                return true;

            foreach(List<int> unlockOrList in tier.UnlockAchievements)
            {
                bool areAllAchived = true;
                foreach(int unlockAchievement in unlockOrList)
                {
                    if (!IsAchievementGained(unlockAchievement))
                    {
                        areAllAchived = false;
                        break;
                    }
                }
                if (areAllAchived)
                    return true;
            }
            return false;
        }

        public static AchievementTier GetAchievementTier()
        {
            int numTiers = AchievementTiers.Length;
            for (int i = numTiers - 1; i >= 1; i--)
            {
                if (IsTierAchieved(AchievementTiers[i]))
                    return AchievementTiers[i];
            }

            return AchievementTiers[0];
        }


        //public static void AddAchievement(int achievementId)
        //{
        //    MainThread.BeginInvokeOnMainThread(() =>
        //    {
        //        int achievementLongIdx = achievementId / 64;
        //        int achievementBitIdx = achievementId % 64;
        //        long achievementBit = 1L << achievementBitIdx;
        //        string key = GHConstants.AchievementLongPrefix + achievementLongIdx;
        //        string gainedkey = GHConstants.GainedAchievementLongPrefix + achievementLongIdx;

        //        /* Write achievements to memory */
        //        _achievements[achievementLongIdx] |= achievementBit;

        //        /* Write achievements to user data, which will be marked to be written to disk later */
        //        try
        //        {
        //            if (AddUserData(key, achievementBit, false, true))
        //                AddUserData(gainedkey, achievementBit, false, true);
        //        }
        //        catch (Exception ex)
        //        {
        //            Debug.WriteLine(ex.Message);
        //        }
        //    });
        //}


        //private static long _lockCount = 0;
        //private static long _lock5tickCount = 0;
        //private static long _lock10tickCount = 0;
        //private static long _lock50tickCount = 0;
        //private static long _lock100tickCount = 0;
        //private static long _lock500tickCount = 0;
        //private static TimeSpan _lockTotalElapsed = new TimeSpan(0);

        //public static void AddLockBlockData(TimeSpan elapsed)
        //{
        //    _lockCount++;
        //    _lockTotalElapsed += elapsed;
        //    if (elapsed.Ticks >= 500)
        //        _lock500tickCount++;
        //    else if (elapsed.Ticks >= 100)
        //        _lock100tickCount++;
        //    else if (elapsed.Ticks >= 50)
        //        _lock50tickCount++;
        //    else if (elapsed.Ticks >= 10)
        //        _lock10tickCount++;
        //    else if (elapsed.Ticks >= 5)
        //        _lock5tickCount++;
        //}

        //public static void ReportLockDataResults()
        //{
        //    if (_lockCount == 0)
        //        MaybeWriteGHLog("LockData: #:" + _lockCount);
        //    else
        //        MaybeWriteGHLog("LockData: #:" + _lockCount + ", Avg.Ticks:" + _lockTotalElapsed.Ticks / _lockCount 
        //            + ", 500+:"+ _lock500tickCount
        //            + ", 100+:" + _lock100tickCount
        //            + ", 50+:" + _lock50tickCount
        //            + ", 10+:" + _lock10tickCount
        //            + ", 5+:" + _lock5tickCount
        //            );
        //}


        public static bool SendKeyPress(int key, bool isCtrl, bool isMeta)
        {
            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage is IMessagePopupPage popupPage && popupPage.IsPopupOpen)
                return popupPage.SendKeyToPopup(key, isCtrl, isMeta);
            else if (GHFileDialogHost.IsOpen)
                return true;
            else if (topPage == null)
                return CurrentMainPage?.HandleKeyPress(key, isCtrl, isMeta) ?? false;
            else if (topPage is IKeyPressHandlingPage keyPressPage)
                return keyPressPage.HandleKeyPress(key, isCtrl, isMeta);
            else
                return false;
        }
        public static bool SendSpecialKeyPress(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift)
        {
            /* Special unblocked keypresses on desktop */
            if (IsDesktop)
            {
                if (spkey == GHSpecialKey.Tab && isMeta) /* Windows switch apps */
                    return false;
                if (spkey == GHSpecialKey.F4) /* Windows close window */
                    return false;
                if (IsSteam)
                {
                    if (spkey == GHSpecialKey.F12) /* Keys reserved for Steam use */
                        return false;
                    if (spkey == GHSpecialKey.Tab && (isShift || isCtrl)) /* Keys reserved for Steam overlay navigation */
                    {
                        /* Close overlays that would render on top of the Steam overlay */
                        //MainThread.BeginInvokeOnMainThread(() =>
                        //{
                        //    CurrentGamePage?.HideOverlaysForSteam();
                        //});
                        return false;
                    }
                }
            }

            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage is IMessagePopupPage popupPage && popupPage.IsPopupOpen)
                return popupPage.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
            else if (GHFileDialogHost.IsOpen)
            {
                if (spkey == GHSpecialKey.Escape)
                    GHFileDialogHost.SendBack();
                return true;
            }
            else if (topPage == null)
                return CurrentMainPage?.HandleSpecialKeyPress(spkey, isCtrl, isMeta, isShift) ?? false;
            else if (topPage is ISpecialKeyPressHandlingPage keyPressPage)
                return keyPressPage.HandleSpecialKeyPress(spkey, isCtrl, isMeta, isShift);
            else if (spkey == GHSpecialKey.Escape && topPage is ICloseablePage closeablePage)
            {
                closeablePage.ClosePage();
                return true;
            }

            return false;
        }

#if GNH_MAUI && ENABLE_RUNTIME_EFFECTS
        private static string _skslLightning = @"
            uniform float time;      // 0 → 1 animation progress
            uniform float tileSize;  // tile size in pixels

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0, 0.0));
                float c = hash(i + float2(0.0, 1.0));
                float d = hash(i + float2(1.0, 1.0));

                float2 u = f * f * (3.0 - 2.0 * f);

                return mix(a, b, u.x) +
                       (c - a) * u.y * (1.0 - u.x) +
                       (d - b) * u.x * u.y;
            }

            half4 main(float2 fragCoord)
            {
                // fragCoord is now local to the effect rect
                // convert to tile-scaled coordinates
                float2 dir = fragCoord / tileSize;

                float dist = length(dir);

                float progress = time;

                // expanding radius (in tiles)
                float radius = progress * 1.5;

                // lightning shock ring
                float ring = smoothstep(radius, radius - 0.15, dist);

                // lightning filament distortion
                float angle = atan(dir.y, dir.x);
                float flicker = noise(float2(angle * 6.0, time * 10.0));
                float spikes = step(0.7, flicker);

                float lightning = ring * spikes;

                // central flash
                float core = smoothstep(0.4, 0.0, dist) * (1.0 - progress);

                float intensity = lightning + core;

                // fade out
                intensity *= (1.0 - progress);

                float3 color = mix(
                    float3(0.2, 0.6, 1.0),
                    float3(1.0, 1.0, 1.0),
                    intensity
                );

                return half4(color * intensity, intensity);
            }
            ";

        private static string _skslFlameHit = @"
            uniform float tileSize;
            uniform float time;

            float hash(float2 p)
            {
                return fract(sin(dot(p, float2(127.1,311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;

                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p); p *= 2.0; a *= 0.5;
                v += a * noise(p);

                return v;
            }

            half4 main(float2 fragCoord)
            {
                // fragCoord is now local to the effect center
                float2 p = fragCoord / tileSize;

                float dist = length(p);

                float t = time * 2.5;

                // flame turbulence
                float n = fbm(p * 4.0 + float2(0.0, -t * 3.0));

                // compact radial falloff
                float falloff = smoothstep(0.7, 0.0, dist);
                float intensity = 1.0;
                float flame = n * falloff * intensity;

                float r = flame * 3.0;
                float g = flame * 1.6;
                float b = flame * 0.4;

                float alpha = flame;

                return half4(r, g, b, alpha);
            }
            ";

        private static string _skslFreezeHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local effect coordinates: (0,0) = impact center
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding frost ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Angular ice shards
                float angle = atan(p.y, p.x);
                float shards = abs(sin(angle * 12.0 + noise(p * 3.0 + time * 5.0) * 2.0));
                shards = pow(shards, 6.0);
                shards *= ring;

                // Central frost core
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);

                // Frost texture
                float frostNoise = noise(p * 5.0 + time * 3.0) * 0.4;
                frostNoise *= smoothstep(0.8, 0.0, dist) * (1.0 - progress);

                float intensity = 1.0;
                float frost = (shards + core) * intensity + frostNoise;

                // Fade out over time
                frost *= (1.0 - progress);

                // Icy color palette
                float3 color = mix(
                    float3(0.6, 0.85, 1.0),   // ice blue
                    float3(1.0, 1.0, 1.0),    // frost white
                    frost
                );

                return half4(color * frost, frost);
            }
            ";

        private static string _skslMagicHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local tile-space coordinates
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding energy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Arcane swirling sparks
                float angle = atan(p.y, p.x);
                float swirl = sin(angle * 6.0 + time * 10.0);
                swirl = abs(swirl);
                swirl = pow(swirl, 4.0);
                swirl *= ring;

                // Flickering small sparks
                float sparkNoise = noise(p * 6.0 + time * 8.0);
                float sparks = step(0.82, sparkNoise) * (1.0 - progress);
                sparks *= smoothstep(0.9, 0.0, dist);

                // Core pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);
                float intensity = 1.0;
                float energy = (swirl + sparks + core) * intensity;
                energy *= (1.0 - progress);

                // Arcane color palette
                float3 color = mix(
                    float3(0.4, 0.2, 1.0),  // deep arcane
                    float3(0.8, 0.6, 1.0),  // magical glow
                    energy
                );

                return half4(color * energy, energy);
            }
            ";

        private static string _skslStunHit = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local tile-space coordinates
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding energy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Arcane swirling sparks
                float angle = atan(p.y, p.x);
                float swirl = sin(angle * 6.0 + time * 10.0);
                swirl = abs(swirl);
                swirl = pow(swirl, 4.0);
                swirl *= ring;

                // Flickering small sparks
                float sparkNoise = noise(p * 6.0 + time * 8.0);
                float sparks = step(0.82, sparkNoise) * (1.0 - progress);
                sparks *= smoothstep(0.9, 0.0, dist);

                // Core pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);
                float intensity = 1.0;
                float energy = (swirl + sparks + core) * intensity;
                energy *= (1.0 - progress);

                // Arcane color palette
                float3 color = mix(
                    float3(0.4, 0.2, 1.0),  // deep arcane
                    float3(0.8, 0.6, 1.0),  // magical glow
                    energy
                );

                return half4(color * energy, energy);
            }
            ";

        private static string _skslDeathMagic = @"
            uniform float tileSize;
            uniform float time;        // 0 → 1 animation progress

            float hash(float2 p) {
                return fract(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p) {
                float2 i = floor(p);
                float2 f = fract(p);

                float a = hash(i);
                float b = hash(i + float2(1.0,0.0));
                float c = hash(i + float2(0.0,1.0));
                float d = hash(i + float2(1.0,1.0));

                float2 u = f*f*(3.0-2.0*f);

                return mix(a,b,u.x) +
                       (c-a)*u.y*(1.0-u.x) +
                       (d-b)*u.x*u.y;
            }

            half4 main(float2 fragCoord)
            {
                // Local coordinates (0,0) = impact center
                float2 p = fragCoord / tileSize;
                float dist = length(p);
                float progress = time;

                // Expanding shadowy ring
                float radius = progress * 1.3;
                float ring = smoothstep(radius, radius - 0.15, dist);

                // Wispy necrotic tendrils
                float angle = atan(p.y, p.x);
                float tendril = sin(angle * 10.0 + time * 8.0);
                tendril = abs(tendril);
                tendril = pow(tendril, 5.0);
                tendril *= ring;

                // Core necrotic pulse
                float core = smoothstep(0.35, 0.0, dist) * (1.0 - progress);

                // Fading wisps noise
                float wisps = noise(p * 6.0 + time * 4.0) * 0.4;
                wisps *= smoothstep(0.8, 0.0, dist) * (1.0 - progress);

                float intensity = 1.0;
                float deathEnergy = (tendril + core + wisps) * intensity;
                deathEnergy *= (1.0 - progress);

                // Dark death color palette (green-purple-black)
                float3 color = mix(
                    float3(0.3, 0.0, 0.4),   // deep purple
                    float3(0.6, 1.0, 0.4),   // sickly green
                    deathEnergy
                );

                return half4(color * deathEnergy, deathEnergy);
            }
            ";

        public static SKRuntimeEffect LightningEffect = null;
        public static SKRuntimeEffect FlameHitEffect = null;
        public static SKRuntimeEffect FreezeHitEffect = null;
        public static SKRuntimeEffect MagicHitEffect = null;
        public static SKRuntimeEffect StunHitEffect = null;
        public static SKRuntimeEffect DeathMagicEffect = null;

        private static int _runtimeEffectsInited = 0;
        public static bool RuntimeEffectsInited { get { return Interlocked.CompareExchange(ref _runtimeEffectsInited, 0, 0) != 0; } set { Interlocked.Exchange(ref _runtimeEffectsInited, value ? 1 : 0); } }

        public static void InitRuntimeEffects()
        {
            if (GHConstants.EnableExperimentalFeatures && Interlocked.Exchange(ref _runtimeEffectsInited, 1) == 0)
            {
                try
                {
                    string error;
                    LightningEffect = SKRuntimeEffect.CreateShader(_skslLightning, out error);
                    FlameHitEffect = SKRuntimeEffect.CreateShader(_skslFlameHit, out error);
                    FreezeHitEffect = SKRuntimeEffect.CreateShader(_skslFreezeHit, out error);
                    MagicHitEffect = SKRuntimeEffect.CreateShader(_skslMagicHit, out error);
                    StunHitEffect = SKRuntimeEffect.CreateShader(_skslStunHit, out error);
                    DeathMagicEffect = SKRuntimeEffect.CreateShader(_skslDeathMagic, out error);
                }
                catch (Exception ex)
                {
                    RuntimeEffectsInited = false; /* Change back to false in the case of error */
                    Debug.WriteLine(ex);
                }
            }
        }
#endif

        private static int _isKeyboardHookEnabled = 1;
        public static bool IsKeyboardHookEnabled { get { return Interlocked.CompareExchange(ref _isKeyboardHookEnabled, 0, 0) != 0; } set { Interlocked.Exchange(ref _isKeyboardHookEnabled, value ? 1 : 0); } }

        public static async Task DisplayMessageBox(Page page, string title, string message, string cancel)
        {
            if (page == null)
                return;

            if (page is IMessagePopupPage popupPage)
            {
                await popupPage.ShowMessagePopupAsync(title, message, cancel);
            }
            else if (page is MainPage mainPage)
            {
                mainPage.DisplayMessageBoxAlert(title, message, cancel);
            }
            else
            {
                IsKeyboardHookEnabled = false;
#if GNH_MAUI
                await page.DisplayAlertAsync(title, message, cancel);
#else
                await page.DisplayAlert(title, message, cancel);
#endif
                IsKeyboardHookEnabled = true;
            }
        }

        public static async Task<bool> DisplayMessageBox(Page page, string title, string message, string accept, string cancel)
        {
            bool res;
            if (page is IMessagePopupPage popupPage)
            {
                res = await popupPage.ShowMessagePopupAsync(title, message, accept, cancel);
            }
            else
            {
                IsKeyboardHookEnabled = false;
#if GNH_MAUI
                res = await page.DisplayAlertAsync(title, message, accept, cancel);
#else
                res = await page.DisplayAlert(title, message, accept, cancel);
#endif
                IsKeyboardHookEnabled = true;
            }
            return res;
        }


#if WINDOWS || WINDOWS_AVALONIA
        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        };

        [DllImport("kernel32.dll")]
        static extern bool SetProcessInformation(
            IntPtr hProcess,
            PROCESS_INFORMATION_CLASS ProcessInformationClass,
            ref PROCESS_POWER_THROTTLING_STATE ProcessInformation,
            uint ProcessInformationSize);

        enum PROCESS_INFORMATION_CLASS
        {
            ProcessPowerThrottling = 0x9
        }

        [DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint uPeriod);
#endif
        private static void SetProcessPriority()
        {
#if WINDOWS || WINDOWS_AVALONIA
#if WINDOWS_AVALONIA
            if (!OperatingSystem.IsWindows())
                return;
#endif
            const int PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
            const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

            try
            {
                Process process = Process.GetCurrentProcess();
                if (process != null)
                {
                    process.PriorityClass = ProcessPriorityClass.High;

                    var state = new PROCESS_POWER_THROTTLING_STATE
                    {
                        Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                        ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                        StateMask = 0
                    };

                    SetProcessInformation(process.Handle,
                        PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
                        ref state,
                        (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            // WORKAROUND(WA-WINUI-0001): Rendering capped at 32 FPS by the Sleep(16) frame-pacing fallback
            /* When DCompositionWaitForCompositorClock fails, WinUI paces CompositionTarget.Rendering
               with Sleep(16), which takes about 31 ms at the default 15.6 ms timer resolution */
            try
            {
                timeBeginPeriod(1);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }


#if GNH_MAUI
        /* Note: var page = await GHApp.Navigation.PopModalAsync(); GHApp.DisconnectIViewHandlers(page); is preferred to await GHApp.Navigation.PopModalAsync(); GHApp.DisconnectIViewHandlers(this); since this ensures that the program does not crash if the wrong page is accidentally popped  */
        public static void DisconnectIViewHandlers(IView view)
        {
#if !WINDOWS
            try
            {
                view?.DisconnectHandlers();
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
#endif
        }
#else
        public static void DisconnectIViewHandlers(Page view)
        {
            // Nothing
        }
#endif

#if ANDROID
        class TrimCallbacks : Java.Lang.Object, IComponentCallbacks2
        {
            public void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
            {
            }

            public void OnLowMemory()
            {
                HandleMemoryWarning(MemoryPressureLevel.Complete);
            }

            public void OnTrimMemory(TrimMemory level)
            {
                var mapped = level switch
                {
                    >= TrimMemory.Complete => MemoryPressureLevel.Complete,
                    >= TrimMemory.Background => MemoryPressureLevel.Background,
                    >= TrimMemory.UiHidden => MemoryPressureLevel.Low,
                    >= TrimMemory.RunningCritical => MemoryPressureLevel.Critical,
                    >= TrimMemory.RunningLow => MemoryPressureLevel.Medium,
                    >= TrimMemory.RunningModerate => MemoryPressureLevel.Low,
                    _ => MemoryPressureLevel.Low
                };

                HandleMemoryWarning(mapped);
            }
        }

        static TrimCallbacks _memoryWarningCallbacks = null;
#elif IOS
        static NSObject _memoryObserver = null;
#endif

        static void InitializeMemoryWarnings()
        {
            try
            {
#if ANDROID
                var app = Android.App.Application.Context as Android.App.Application;
                _memoryWarningCallbacks = new TrimCallbacks();
                app?.RegisterComponentCallbacks(_memoryWarningCallbacks);
#elif IOS
                _memoryObserver = NSNotificationCenter.DefaultCenter.AddObserver(
                    UIKit.UIApplication.DidReceiveMemoryWarningNotification,
                    _ => HandleMemoryWarning(MemoryPressureLevel.Complete));
#elif WINDOWS
                //Does not seem to be supported
                //MemoryManager.AppMemoryUsageIncreased += OnMemoryUsageIncreased;
#endif

                MaybeWriteGHLog("InitializeMemoryWarnings successful");
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("InitializeMemoryWarnings failed: " + ex.Message);
            }
        }

        public static void ShutDownMemoryWarnings()
        {
            try
            {
#if ANDROID
                if (_memoryWarningCallbacks != null)
                {
                    var app = Android.App.Application.Context as Android.App.Application;
                    app?.UnregisterComponentCallbacks(_memoryWarningCallbacks);
                    _memoryWarningCallbacks = null;
                }
#elif IOS
                if (_memoryObserver != null)
                {
                    NSNotificationCenter.DefaultCenter.RemoveObserver(_memoryObserver);
                    _memoryObserver.Dispose();
                    _memoryObserver = null;
                }
#elif WINDOWS
                //Does not seem to be supported
                //MemoryManager.AppMemoryUsageLimitChanging -= OnMemoryUsageIncreased;
#endif

                MaybeWriteGHLog("ShutDownMemoryWarnings successful");
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("ShutDownMemoryWarnings failed: " + ex.Message);
            }
        }

#if WINDOWS
        private static void OnMemoryUsageIncreased(object sender, object e)
        {
            var level = MemoryManager.AppMemoryUsageLevel switch
            {
                AppMemoryUsageLevel.Low => MemoryPressureLevel.Low,
                AppMemoryUsageLevel.Medium => MemoryPressureLevel.Medium,
                AppMemoryUsageLevel.High => MemoryPressureLevel.Critical,
                AppMemoryUsageLevel.OverLimit => MemoryPressureLevel.Complete,
                _ => MemoryPressureLevel.Low
            };

            HandleMemoryWarning(level);
        }
#endif
    }

    public enum MemoryPressureLevel
    {
        /// <summary>
        /// Mild pressure – free caches if convenient.
        /// </summary>
        Low,

        /// <summary>
        /// Significant pressure – release non-essential resources.
        /// </summary>
        Medium,

        /// <summary>
        /// Critical – release everything possible immediately
        /// </summary>
        Critical,

        /// <summary>
        /// Background
        /// </summary>
        Background,

        /// <summary>
        /// Imminent termination likely.
        /// </summary>
        Complete
    }

    public class LogPostResponseInfo
    {
        public long DatabaseRowId { get; set; }
        public long TopScoreDisplayIndex { get; set; }
        public long TopScoreIndex { get; set; }
        public string TopScorePageUrl { get; set; }
    }

    public struct SendResult
    {
        public bool IsSuccess;
        public bool IsException;
        public bool HasHttpStatusCode;
        public HttpStatusCode StatusCode;
        public string Message;
        public LogPostResponseInfo PostResponseInfo;
    }

    public class DiscoveredMusic
    {
        public int ghsound;

        public DiscoveredMusic(int ghsound)
        {
            this.ghsound = ghsound;
        }
    }

    /// <summary>
    /// An AI snapshot produced by GHApp.GenerateAiSnapshotTextAsync().
    /// </summary>
    public class AiSnapshotResult
    {
        /// <summary>The snapshot text with LF line endings, untruncated.</summary>
        public string Text { get; private set; }
        /// <summary>Full path of the snapshot text file.</summary>
        public string FilePath { get; private set; }

        public AiSnapshotResult(string text, string filePath)
        {
            Text = text;
            FilePath = filePath;
        }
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

    class SecretsFileSizeComparer : IComparer<SecretsFile>
    {
        public SecretsFileSizeComparer()
        {

        }

        public int Compare(SecretsFile x, SecretsFile y)
        {
            if(GHApp.IsDesktop)
                return (int)(y.length_desktop - x.length_desktop);
            else
                return (int)(y.length_mobile - x.length_mobile);
        }
    }

    public class MouseCommandItem
    {
        public string DisplayName = "";
        public int Value = 0;
        public MouseCommandItem()
        {
        }
        public MouseCommandItem(string displayName, int value)
        {
            DisplayName = displayName;
            Value = value;
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class MapRefreshRateItem
    {
        public string DisplayName = "";
        public readonly bool IsDefault = false;
        public int Value = -1; /* frames per second; -1 for the Default item */
        public MapRefreshRateItem(string displayName, bool isDefault, int value)
        {
            DisplayName = displayName;
            IsDefault = isDefault;
            Value = value;
        }

        public override string ToString()
        {
            return DisplayName;
        }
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
    public class ChoreographerFrameTicker : Java.Lang.Object, Choreographer.IFrameCallback
    {
        private Action<long> _onFrame = null;
        private bool _running;

        public void Start(Action<long> onFrame)
        {
            if (_running)
                return;

            _running = true;
            _onFrame = onFrame;
            Choreographer.Instance?.PostFrameCallback(this);
        }

        public void Stop()
        {
            _running = false;
            Choreographer.Instance?.RemoveFrameCallback(this);
        }

        public void DoFrame(long frameTimeNanos)
        {
            if (!_running)
                return;

            _onFrame?.Invoke(frameTimeNanos);

            // Queue next frame
            Choreographer.Instance?.PostFrameCallback(this);
        }
    }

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

#if IOS
    public class DisplayLinkTicker
    {
        private CADisplayLink _displayLink = null;
        private Action<double> _onFrame = null;
        private double _lastTimestamp;
        private int _clockAnchorCounter = 0;

        public void Start(Action<double> onFrame)
        {
            _onFrame = onFrame;
            _lastTimestamp = 0;

            _displayLink = CADisplayLink.Create(() =>
            {
                if (_lastTimestamp == 0)
                {
                    _lastTimestamp = _displayLink.Timestamp;
                }

                var deltaTime = _displayLink.Timestamp - _lastTimestamp;
                _lastTimestamp = _displayLink.Timestamp;

                if (GHFrameTimeline.IsEnabled)
                {
                    /* Display link times are CACurrentMediaTime seconds; re-anchored about once a second */
                    if ((_clockAnchorCounter++ & 63) == 0 || !GHFrameTimeline.HasClockAnchor)
                    {
                        long before = Stopwatch.GetTimestamp();
                        double mediaTime = CAAnimation.CurrentMediaTime();
                        long after = Stopwatch.GetTimestamp();
                        GHFrameTimeline.UpdatePlatformClockAnchor((long)Math.Round(mediaTime * 1e9), before + (after - before) / 2);
                    }
                    GHFrameTimeline.SetPendingPlatformFrame(
                        GHFrameTimeline.PlatformNanosToTicks((long)Math.Round(_displayLink.Timestamp * 1e9)),
                        GHFrameTimeline.PlatformNanosToTicks((long)Math.Round(_displayLink.TargetTimestamp * 1e9)),
                        0);
                }

                _onFrame?.Invoke(deltaTime); // delta in seconds
            });

            _displayLink?.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Default);
        }

        public void Stop()
        {
            _displayLink?.Invalidate();
            _displayLink?.Dispose();
            _displayLink = null;
        }

        public double GetRefreshRateHz()
        {
            double duration = _displayLink?.Duration ?? 0.0;
            return duration <= 0.0 ? 60.0 : 1.0 / duration;
        }
    }
#endif
}
