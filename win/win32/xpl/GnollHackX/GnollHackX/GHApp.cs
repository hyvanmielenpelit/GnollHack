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

    public static partial class GHApp
    {
        /* The game's core data files: GnollHackService copies them into GHPath, and AppUtils.ClearCoreFiles deletes them */
        public readonly static string[] TxtFilesList = { "xcredits", "license", "logfile", "perm", "record", "symbols", "sysconf", "xlogfile", "defaults.gnh" };
        public readonly static string[] BinFilesList = { "nhdat" };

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
                AppUtils.ClearAiFilesFromSnapshot();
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

        /* True while a game or replay runs in the foreground. Diagnostic timers then only mark their jobs due,
           and the jobs run at the GHDiagnosticsScheduler spots. */
        public static bool IsInGameForDiagnostics
        {
            get { return GameStarted && !IsSuspended; }
        }

        private static int _closingApp = 0;
        public static bool CheckCloseAndSetTrue { get { return Interlocked.Exchange(ref _closingApp, 1) != 0; } }
        public static bool IsAppClosing { get { return Interlocked.CompareExchange(ref _closingApp, 0, 0) != 0; } }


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

        private static int _doAppExitOnReturn = 0;
        public static bool DoAppExitOnReturn { get { return Interlocked.CompareExchange(ref _doAppExitOnReturn, 0, 0) != 0; } set { Interlocked.Exchange(ref _doAppExitOnReturn, value ? 1 : 0); } }

        private static int _pushingModalPage = 0;
        public static bool PushingModalPage { get { return Interlocked.CompareExchange(ref _pushingModalPage, 0, 0) != 0; } set { Interlocked.Exchange(ref _pushingModalPage, value ? 1 : 0); } }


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

        public static bool RecommendedSettingsChecked { get; set; }

        private static int _recordGame = 0;
        public static bool RecordGame { get { return Interlocked.CompareExchange(ref _recordGame, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _recordGame, value ? 1 : 0); } }
        private static int _autoUploadReplays = 0;
        public static bool AutoUploadReplays { get { return Interlocked.CompareExchange(ref _autoUploadReplays, 0, 0) != 0 || TournamentMode; } set { Interlocked.Exchange(ref _autoUploadReplays, value ? 1 : 0); } }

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

        private static int _useMetal = 0;
        /* The GPU canvases draw with Metal instead of OpenGL ES. Read when a GamePage is constructed; see SwitchableCanvasView.CreateGLView */
        public static bool UseMetal { get { return IsMetalAvailable && (!IsOpenGLESAvailable || Interlocked.CompareExchange(ref _useMetal, 0, 0) != 0); } set { Interlocked.Exchange(ref _useMetal, value ? 1 : 0); } }

        private static int _useTextBlobCaching = 0;
        /* Read once per frame by each paint handler and applied via GHSkiaFontPaint.SyncBlobCache */
        public static bool UseTextBlobCaching { get { return Interlocked.CompareExchange(ref _useTextBlobCaching, 0, 0) != 0; } set { Interlocked.Exchange(ref _useTextBlobCaching, value ? 1 : 0); } }

        private static int _runtimeEffects = GHConstants.DefaultRuntimeEffects ? 1 : 0;
        public static bool RuntimeEffects { get { return GHConstants.EnableExperimentalFeatures && Interlocked.CompareExchange(ref _runtimeEffects, 0, 0) != 0; } set { Interlocked.Exchange(ref _runtimeEffects, value ? 1 : 0); } }

        private static int _drawWallEnds = GHConstants.DefaultDrawWallEnds ? 1 : 0;
        public static bool DrawWallEnds { get { return Interlocked.CompareExchange(ref _drawWallEnds, 0, 0) != 0; } set { Interlocked.Exchange(ref _drawWallEnds, value ? 1 : 0); } }

        public static bool BatterySavingMode { get; set; }

        private static long _primaryGPUCacheSize = -2; /* Recommended */
        public static long PrimaryGPUCacheLimit { get { return Interlocked.CompareExchange(ref _primaryGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _primaryGPUCacheSize, value); } }
        private static long _secondaryGPUCacheSize = -2; /* Recommended */
        public static long SecondaryGPUCacheLimit { get { return Interlocked.CompareExchange(ref _secondaryGPUCacheSize, 0L, 0L); } set { Interlocked.Exchange(ref _secondaryGPUCacheSize, value); } }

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

        /* Which forced collections an Android replay runs, from GNOLLHACK_REPLAY_COLLECTIONS when the app starts */
        public static readonly GHReplayCollectionMode ReplayCollectionMode = GHReplayCollectionModes.Parse(
            System.Environment.GetEnvironmentVariable(GHReplayCollectionModes.EnvironmentVariable));

        /* True when an Android replay leaves out the collections the engine requests */
        public static bool SkipsEngineReplayCollections
        {
            get { return IsAndroid && ReplayCollectionMode == GHReplayCollectionMode.None; }
        }

        public static bool IsAutoSaveUponSwitchingAppsOn
        {
            get { return true; }
        }

        public static bool OperatingSystemKillsAppsOnBackground
        {
            get { return !IsDesktop; }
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
            //AppUtils.CollectGarbageNonBlocking();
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


        private static int _disableWindowsKey = 0;
        private static int _allowOptionKeys = 0;
        private static int _defaultVIKeys = 0;
        private static int _showKeyboardShortcuts = 0;
        private static int _gamepadEnabled = 1;
        private static int _gamepadHideCommandBar = 1;
        private static int _gamepadAimAndConfirm = 0;
        private static int _spellFavoritesAutoAdd = 1;
        private static int _spellFavoritesInitialAdd = 1;
        private static int _useSingleMoreCommandsPage = 0;
        private static int _showSkillContextButton = 0;
        private static int _showPolearmContextButton = 0;
        private static int _equipmentFlipAnimation = 0;
        private static int _showEquipmentIcons = 0;
        private static int _isSuspended = 0;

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
        public static string GHVersionCompatibilityString { get { return AppUtils.VersionNumberToString(GHVersionCompatibility); } }
        public static ulong GHReplayCompatibility { get { return GHConstants.ReplayVersionCompatibility; } }
        public static string GHReplayCompatibilityString { get { return AppUtils.VersionNumberToString(GHReplayCompatibility); } }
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
                archive_file = await Task.Run(() => AppUtils.CreateGameZipArchive());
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
                + (newFormat ? AppUtils.VersionNumberToFileNameSuffix(versionCode) : versionCode.ToString())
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
                    AppUtils.VersionNumberToFileNameSuffix(versionNumber), compressionSuffix, exitTimeBinary, lastTurn);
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

    }
}
