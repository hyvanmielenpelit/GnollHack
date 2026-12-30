using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

#if GNH_MAUI
namespace GnollHackM
#else
using Xamarin.Forms;

namespace GnollHackX
#endif
{
    public static class GHConstants
    {
        /* Oldest GnollHack engine version whose replays this version can play, in the format of
           VERSION_COMPATIBILITY in include/patchlevel.h: 0xMMmmPPee, EDITLEVEL in hex. Replays
           record the window procedure callbacks, so raise this to the current engine version
           when a recorded callback, its arguments, RecordedFunctionID or the replay reader change
           so that older replays no longer play correctly. VERSION_COMPATIBILITY covers saved
           games, bones and level files, and is raised independently. */
        public const ulong ReplayVersionCompatibility = 0x04030001UL;

        public const string GeneralTaskQueueDirectory = "task";
        public const string BonesDeleteFileNamePrefix = "bonesdelete_";
        public const string BonesDeleteFileNameSuffix = ".json";

        public const int MinimumFileDescriptorLimit = 16384;
        public const int CancelChar = 27;
        public const int InputBufferLength = 32;
        public const int BUFSZ = 256;
        public const int UTF8BUFSZ = 256 * 4;
        public const int PL_PSIZ = 63; /* PL_PSIZ in include/global.h; includes the terminating zero */
        public const int MaxEngraveQuickTextLength = 95; /* PL_ESIZ */
        public const int MaxEngraveQuickTextHistoryCount = 20;
        public const int MaxXlogUserNameLength = 31;
        public const int MaxSpellHotbarSlots = 24; /* MAX_SPELL_HOTBAR_SLOTS in include/spell.h */

        /* Secure store keys. Credentials live in GHSecureStore -- the platform key store --
           and never in Preferences, which is plaintext on every platform. The secure_
           prefix matters: the Windows SecureStorage implementation is itself backed by
           Preferences, so reusing the old plaintext key names could collide with the very
           entries being retired. */
        public const string SecureXlogUserNameKey = "secure_XlogUserName";
        public const string SecureXlogPasswordKey = "secure_XlogPassword";
        public const string SecureCloudStorageConnectionStringKey = "secure_CustomCloudStorageConnectionString";
        public const string SecureLocalOverseerUserNameKey = "secure_LocalOverseerUserName";
        public const string SecureLocalOverseerPasswordKey = "secure_LocalOverseerPassword";
        public const int SecureStoreTimeoutMs = 5000;
        public const string CredentialMigrationDoneKey = "CredentialMigrationV1Done";

        public const int MaxGHWindows = 32;
        public const int MapCols = 80;
        public const int MapRows = 21;        
        public const int DelayOutputDurationInMilliseconds = 50;
        public const int RunStepIntervalShift = 32; /* LMFLAGS_RUN_STEP_INTERVAL_SHIFT in include/layer.h */
        public const int ExitWindowsWithStringDelay = 1100;
        public const int FadeToBlackDelay = 325;
        public const int FadeToBlackDuration = 200;
        public const int FadeFromBlackDuration = 200;
        public const int MaxMessageHistoryLength = 256;
        public const int MaxLongerMessageHistoryLength = 16384;
        public const int MaxOverseerLogLengthNonDebug = 65536 * 2;
        public const float WindowBaseFontSize = 16f;
        public const float WindowMessageFontSize = 12f;
        public const float WindowMenuFontSize = 16f;
        public const float WindowStatusBarFontSize = 12f;
        public const float WindowMessageFontSizeMaxMultiplier = 1.40f;
        public const float StatusBarBaseFontSize = 13.5f;
        public const float StatusBarFontSizeMaxMultiplier = 1.55f;
        public const float StatusBarHorizontalMargin = 5.0f;
        public const float StatusBarVerticalMargin = 5.0f;
        public const float StatusBarRowMargin = 5.0f;
        public const float StatusBarShieldFontSize = StatusBarBaseFontSize * 32f / 42f;
        public const float StatusBarDifFontSize = StatusBarBaseFontSize * 24f / 42f;
        public const float DebugDashboardBaseFontSize = 11.0f;
        public const float DebugDashboardPadding = 6.0f;
        public const float DebugDashboardCornerRadius = 6.0f;
        public const float DebugDashboardLeftMargin = 8.0f;
        public const float DebugDashboardTopMargin = 5.0f;
        public const float DebugDashboardChevronSize = 7.0f;
        /* Chevron hit rects are inflated to this many text rows square, so the drawn
           triangle can stay small while the target remains reachable with a thumb */
        public const float DebugDashboardMinTouchRows = 2.0f;
        public const int DebugDashboardLogLines = 10;
        public const byte DebugDashboardBackgroundAlpha = 160;
        public const byte DebugDashboardBorderAlpha = 60;
        public const float DebugDashboardDroppedFrameWarnPct = 1.0f;
        public const float DebugDashboardDroppedFrameAlarmPct = 5.0f;
        public const float DebugDashboardLockFailWarnPct = 1.0f;
        public const float DebugDashboardP99WarnMs = 25.0f;
        public const float DebugDashboardP99AlarmMs = 50.0f;
        public const float StatusScreenWidthThresholdMultiplierPortrait = 0.675f;
        public const float StatusScreenWidthThresholdMultiplierLandscape = 0.55f;
        public const float SkillButtonBaseFontSize = 9.5f;
        public const float ContextButtonBottomStartMargin = 30.0f;
        public const double ContextButtonSpacing = 10.0;
        public const float ContextButtonBaseFontSize = 8.5f;
        public const float MapUIButtonDeadZoneMargin = 15.0f; /* dp around each canvas button group where a missed touch does nothing */
        public const float MessageHistoryButtonSize = 80.0f; /* dp, side of the invisible message history button in the map's bottom-left corner */
        public const float ConditionTextMinimumFitScale = 0.7f; /* below this, a fitted "... interrupted" condition text wraps onto two lines */
        public const float MoveDistanceThreshold = 25.0f;
        public const long MoveOrPressTimeThreshold = 200L; /* Milliseconds */
        public const long DoubleClickTimeThreshold = 500L; /* Milliseconds */
        public const long SwipeTimeThreshold = 300L; /* Milliseconds */
        public const long FreeScrollingTime = 200L; /* Milliseconds */
        public const long ScrollRecordThreshold = 200L; /* Milliseconds */
        public const float ScrollConstantDeceleration = 0.5f; /* pixels in % of screen height per second squared */
        public const float ScrollSpeedDeceleration = 2.0f; /* % of speed per second */
        public const float ScrollConstantDecelerationOverEdgeMultiplier = 10f; /* multiplier for ScrollSpeedDeceleration when over edge */
        public const float ScrollSpeedDecelerationOverEdgeMultiplier = 25f; /* % multiplier for ScrollSpeedDeceleration when over edge */
        public const float ScrollOverEdgeDeceleration = 64f; /* constant multiplying distance in pixels from edge */
        public const float ScrollDistanceAnchorFactor = 0.10f; /* % of screen height */
        public const float ScrollCloseAnchorFactor = 0.025f; /* % of screen height */
        public const float ScrollTargetSpeedAtDistanceAnchor = 0.25f; /* % of screen height per second */
        public const float ScrollTargetSpeedAtCloseAnchor = 0.15f; /* % of screen height per second */
        public const float ScrollTargetSpeedAtEdge = 0.05f; /* % of screen height per second */
        public const float ScrollDistanceEdgeConstant = 0.05f; /* pixels in % of screen height added to distance in pixels from edge to determine acceleration */
        public const float ScrollSpeedThreshold = 0.1f; /* pixels in % of screen height per second */
        public const float ScrollStretchLimit = 0.10f; /* pixels in % of screen height */
        public const float ScrollConstantStretch = 0.075f; /* pixels in % of screen height */
        public const double MoveByHoldingDownThreshold = 0.20; /* Seconds */
        public const double LongMenuTapThreshold = 0.75; /* Seconds */
        public const double KeyboardFocusDelay = 0.25; /* Seconds */        
        public const int TileWidth = 64;
        public const int TileHeight = 96;
        public const int StatusMarkWidth = 16;
        public const int StatusMarkHeight = 16;
        public const int MaxTileSheets = 4;
        public const int DefaultTileBatchCapacity = MapCols * MapRows * 2;
        public const int NumberOfTilesPerSheet = 8192; // 16224;
        public const int PowerOf2ForNumberOfTilesPerSheet = 13;
        public const int MaxTileSheetWidthInTiles = 128;
        public const int PowerOf2ForMaxTileSheetWidthInTiles = 7;
        public const int MaxSoundParameters = 10;
        public const int MaxFramesPerAnimation = 32;
        public const int NumPositionsInEnlargement = 5;
        public const int MaxTilesPerReplacement = 32;
        public const int MaxLeashed = 2;
        public const int MaxPlayedSpecialEffects = 12;
        public const int MaxPlayedZapAnimations = 16;
        public const int MaxNormalImmediateSoundInstances = 36;
        public const int MaxLongImmediateSoundInstances = 48;
        public const int MaxUISoundInstances = 8;
        public const int MaxChannels = 512;
        public const int FmodSuspendFlushPasses = 2;
        // WORKAROUND(WA-FMOD-0001): mixerSuspend can crash on a freed semaphore on Android
        /* FMOD 2.03.14 on Android can crash inside System::mixerSuspend (qa.fmod.com/t/24471);
           Android backgrounding pauses the master channel group instead while this is true. */
        public static readonly bool FmodAndroidPauseInsteadOfMixerSuspend = true;
        public const int MaxBitmapCacheSize = 64;
        public const int MaxColorFilterCacheSize = 128;
        /* Text blob cache bounds. The defaults apply to any GHSkiaFontPaint that does not
           ask for its own; GamePage overrides them for the map and menu paints. A tripped
           bound evicts stale entries first, and flushes everything only when the current
           frame's own text exceeds it. The entry count bounds wrapper and
           dictionary overhead, the character count bounds native glyph data, and the
           per-string length keeps one long string from consuming the character budget. */
        public const int MaxTextBlobCacheSize = 512;
        public const int MaxMapTextBlobCacheSize = 2048; /* Mostly due to various numbers, e.g., turns */
        public const int MaxMenuTextBlobCacheSize = 1024;
        public const int MaxTextBlobFontBuckets = 64;
        public const int MaxCachedTextLength = 128;
        public const int MaxMapCachedTextLength = 512;
        public const int MaxCachedTotalChars = 65536;
        public const int TextBlobCacheAgingFrames = 300; /* Unused this many paints, an entry is evictable */
        public const int TextBlobCacheSweepLowWaterPercent = 75;
        /* The dashboard's own budget, kept small and separate: its value strings are
           mostly single-use, and a blob cache flush discards every bucket, so sharing
           the map's cache would have the panel evicting map glyphs. */
        public const int MaxSavedScreenLogs = 30;
        public const int MenuDashboardLogLines = 6;
        public const int MaxMenuDashboardTextBlobCacheSize = 128;
        public const int MaxMenuDashboardCachedTextLength = 64;
        public const int MaxMenuDashboardCachedTotalChars = 4096;
        public const int MaxDashboardTextBlobCacheSize = 128;
        public const int MaxDashboardCachedTextLength = 64;
        public const int MaxDashboardCachedTotalChars = 4096;
        public const int MaxMenuCachedTotalChars = 131072;
        public const int PIT_BOTTOM_BORDER = 2;
        public const int SPECIAL_HEIGHT_IN_PIT = -32;
        public const int SPECIAL_HEIGHT_LEVITATION = 16;
        public const float OBJECT_PIT_SCALING_FACTOR = 0.75f;
        public const int NUM_BUFF_BIT_ULONGS = 8;
        public const int BUFFS_PER_TILE = 24;
        public const int MAX_PROPS = 194;
        public const int LAST_PROP = (MAX_PROPS - 1);
        public const int MaxObjectsDrawn = 12;
        public const int OBJECT_PILE_START_HEIGHT = 2;
        public const int OBJECT_PILE_HEIGHT_DIFFERENCE = 2;
        public const int MAX_UI_TILE_COMPONENTS = 32;
        public const int MAX_UI_TILE_16_x_16_COMPONENTS = 24;
        public const int MAX_UI_TILE_8_x_24_COMPONENTS = 32;
        public const float MinimumMapMiniRelativeFontSize = 0.5f;
        public const float MaximumMapMiniRelativeFontSize = 2.0f;
        public const float MinimumMapFontSize = 4.0f;
        public const float MaximumMapFontSize = 500.0f;
        public const float MapFontDefaultSize = 72.0f;
        public const float TileSizeAdjustmentModifier = 0.9f;        
        public const float MapFontRelativeAlternateSize = 7.0f / 16.0f;
        public const float MinimumPinchDistance = 10.0f;       /* Canvas pixels */
        public const float MaximumPinchRatioPerEvent = 2.0f;
        public const int DefaultMessageRows = 5;
        public const int AllMessageRows = 250;
        public const int DefaultPetRows = 2;
        public const int IntroGHSound = 1;
        public const string IntroEventPath = "event:/Music/Main Screen/Splash";
        public const int IntroBankId = 0;
        public const float IntroMusicVolume = 0.5f;
        public const int MusicGHSound = 2;
        public const string MusicEventPath = "event:/Music/Start/Player Selection";
        public const int OverseerGHSound = 2045;
        public const string OverseerEventPath = "event:/Music/Main Screen/Overseer";
        public const float OverseerVolume = 0.3f;
        public const float BackgroundMusicVolume = 0.08f;
        public const int ButtonClickGHSound = 28;
        public const string ButtonClickEventPath = "event:/UI/Button Down";
        public const int ButtonClickBankId = 0;
        public const float ButtonClickVolume = 0.15f;
        public const int MenuSelectGHSound = 29;
        public const string MenuSelectEventPath = "event:/UI/Menu Select";
        public const int MenuSelectBankId = 0;
        public const float MenuSelectVolume = 0.15f;
#if DEBUG
        public const bool DefaultDeveloperMode = true;
        public const bool DefaultLogMessages = true;
        public const bool DefaultDebugPostChannel = true;
        public const bool DefaultPosting = true;
#else
        public const bool DefaultDeveloperMode = false;
        public const bool DefaultLogMessages = false;
        public const bool DefaultDebugPostChannel = false;
        public const bool DefaultPosting = false;
#endif
        public const int NUM_ZAP_SOURCE_BASE_DIRS = 8;
        public const int NUM_ZAP_SOURCE_DIRS = (GHConstants.NUM_ZAP_SOURCE_BASE_DIRS * 2);
        public const int NUM_CHAIN_SOURCE_DIRS = 4;
        public const int NUM_WORM_SOURCE_DIRS = 4;
        public const float ArrowButtonSize = 0.25f;
        public const float NumberButtonSize = 0.3f;
        public const float MoveArrowButtonSize = 0.35f;
        public const int MoreButtonPages = 4;
        public const int MoreButtonsPerRow = 4;
        public const int MoreButtonsPerColumn = 6;
        public const float BackgroundBorderDivisor = 8.0f;
        public const float BackgroundTopBorderExtraDivisor = 4.0f;
        public const bool DownloadFromWebInDebugMode = true;
        public const bool IsDefaultStatusBarClassic = false;
        public const bool AreMenuFadeEffectsDefault = true;
        public const string GnollHackGitHubPage = "https://github.com/hyvanmielenpelit/GnollHack";
        public const string GnollHackWebPage = "https://gnollhack.com";
        public const string GnollHackWikiPage = "https://wiki.gnollhack.com";
        public const string GnollHackOverseerPage = "https://overseer.gnollhack.com";
        public const string GnollHackAccountPage = "https://account.gnollhack.com";
        public const string OverseerEnableClientToolsKey = "OverseerEnableClientTools";
        public const bool OverseerEnableClientToolsDefault = true;
        public const string OverseerEnableGameActionsKey = "OverseerEnableGameActions";
        public const bool OverseerEnableGameActionsDefault = false;
        /* Overseer AI consent (Apple Guideline 5.1.2) */
        public const string OverseerConsentAcceptedKey = "OverseerConsentAccepted"; /* Obsolete; removed at startup */
        public const string OverseerTermsAcceptedVersionKey = "OverseerTermsAcceptedVersion";
        public const string OverseerTermsUnknownVersion = "unknown"; /* Stored when the player agreed but the server could not name a version */
        public const string OverseerTermsOfServicePage = "https://wiki.gnollhack.com/Gnoll%20Overseer%20Terms%20of%20Service.md";
        public const string OverseerTermsVersionPath = "/api/legal/terms/overseer-terms/version";
        public const string OverseerPrivacyPolicyPage = "https://wiki.gnollhack.com/Gnoll%20Overseer%20Privacy%20Policy.md";
        public const string GnollHackAppPrivacyPolicyPage = "https://wiki.gnollhack.com/GnollHack%20App%20Privacy%20Policy.md";
        /* Shown when the Overseer web server answers but the Overseer application is not being served */
        public const string OverseerMaintenanceMessage = "Gnoll Overseer is currently unavailable. The service is most likely undergoing maintenance. Please try again later.";
        public const string GnollHackSponsorPage = "https://hyvanmielenpelit.fi/tule-mukaan/pienkannatusjaseneksi/in-english";
        public const string GnollHackGeneralDowngradePage = GnollHackWikiPage + "/Download";
        public const string GnollHackAndroidDowngradePage = GnollHackWikiPage + "/Android-Releases";
        public const string GnollHackiOSDowngradePage = GnollHackWikiPage + "/iOS-Releases";
        public const string GnollHackiGitHubApiPage = "https://api.github.com/repos/hyvanmielenpelit/GnollHack";
        public const string GnollHackGitHubStarPage = GnollHackWikiPage + "/Give-Us-a-Star-on-GitHub";
        public const string GHSettingsResourcePath = ".Assets.ghsettings.json";
        public const string GHSecretsResourcePath = ".Assets.ghsecrets.sjson";
        public const int MaxRefreshRate = 120;
        public const int PollingFrequency = 60;
        public const int PollingInterval = 15;
        public const int FmodDrainTimeoutMs = 2000;
        /* Longest Suspend waits for its flushCommands passes; a healthy flush has taken up to 0.9 s */
        public const int FmodSuspendFlushTimeoutMs = 2000;
        /* Flush wait when the drain before it timed out; still above the healthy flush time */
        public const int FmodSuspendFlushAfterDrainTimeoutMs = 1000;
        public const int SaveServiceFmodSuspendWaitTimeoutMs = FmodDrainTimeoutMs + FmodSuspendFlushTimeoutMs + 1000;
        public const int FmodBankEnterTimeoutMs = 3000;
        public const int AiSnapshotTimeoutMs = 5000;
        public const int SavePollingTimeoutCount = 1500;
        public const double DefaultTextWindowMaxWidth = 600.0;
        public const double WindowHideIntervals = 5.0;
        public const uint MainCanvasAnimationTime = 2500000;
        public const uint AuxiliaryCanvasAnimationTime = 3600000;
        public const float MenuDefaultRowHeight = 30.0f;
        public const float DefaultGeneralVolume = 1.0f;
        public const float DefaultMusicVolume = 0.5f;
        public const float DefaultAmbientVolume = 0.5f;
        public const float DefaultDialogueVolume = 0.5f;
        public const float DefaultEffectsVolume = 0.5f;
        public const float DefaultUIVolume = 0.5f;
        public const bool DefaultMapNoClipMode = false;
        public const bool DefaultMapAlternateNoClipMode = false;
        public const bool DefaultZoomChangeCenterMode = false;
        public const bool DefaultHideNavigation = true;
        public const bool DefaultHideStatusBar = true;
#if DEBUG
        public const long StoreReviewRequestNumberOfGames = 0L;
        public const long StoreReviewRequestTotalPlayTime = 0L;
#else
        public const long StoreReviewRequestNumberOfGames = 4L;
        public const long StoreReviewRequestTotalPlayTime = 60L * 60L * 2L;
#endif
        public const bool EventAskForStarGazers = false;
#if DEBUG
        public const long StarGazerRequestNumberOfGames = 0L;
        public const long StarGazerRequestTotalPlayTime = 0L;
#else
        public const long StarGazerRequestNumberOfGames = 6L;
        public const long StarGazerRequestTotalPlayTime = 60L * 60L * 3L;
#endif

        public const bool DefaultHTMLDumpLogs = true;
        public const bool DefaultUseSingleDumpLog = true;
        public const int DefaultRightMouseCommand = (int)NhGetPosMods.DefClickRole;
        public const int DefaultMiddleMouseCommand = (int)NhGetPosMods.DefClickRole;
        //public const int RightMouseBitIndex = 22;
        //public const int MiddleMouseBitIndex = 27;
        public const string InstallTimePackName = "installtimepack";
        public const string OnDemandPackName = "ondemandpack";
        public const string UserDataDirectory = "usrdata";
        public const string UserDataFileName = "userdata.json";
        public const string KeyBindingTemplatesDirectory = "keytemplates"; /* Custom key binding templates, one file each */
        public const string AppLogDirectory = "log";
        public const string AppLogFileName = "ghlog.txt";
        public const string SaveDirectory = "save";
        public const string DumplogDirectory = "dumplog";
        public const string SnapshotDirectory = "snapshot";
        public const string AiDirectory = "ai";
        public const string ReplayDirectory = "replay";
        public const string ReplayDownloadFromCloudDirectory = "replay-cloud";
        public const string ArchiveDirectory = "archive"; /* Directory for sharable archives and files; cleaned and deleted at program start */
        public const string PerformanceDirectory = "performance"; /* Directory for performance run records; persistent, not cleaned at program start */
        public const string UploadDirectory = "upload"; /* Directory for uploadable files; files are never cleaned automatically, only upon successful upload */
        public const string TempDirectory = "temp";  /* Created and deleted on the go */
        public const string ZipDirectory = "zip";
        public const string UnzipTempSubDirectory = "temp";
        public const string UnzipZipSubDirectory = "zip";
        public const string GenericZipFileNameSuffix = ".zip";
        public const string SavedGameSharedZipFileNameSuffix = ".zip";
        public const string ManualFilePrefix = "manual_id_";
        public const string OracleMajorConsultationFilePrefix = "major_consultation_id_";
        public const string AchievementLongPrefix = "achievement_bits_";
        public const string GainedAchievementLongPrefix = "gained_achievement_bits_";
        public const string GainedAchievementTierKey = "gained_achievement_tier";
        public const bool DefaultReadStreamingBankToMemory = false;
        public const ulong AndroidBanksToMemoryThreshold = 3500000000UL;
        public const bool DefaultCopyStreamingBankToDisk = false;
        public const bool DefaultDrawWallEnds = true;
        public const bool DefaultBreatheAnimations = true;
        public const bool DefaultItemTwinkles = true;
        //public const bool DefaultShowPickNStashContextCommand = true;
        //public const bool DefaultShowPrevWepContextCommand = true;
        public const bool DefaultLighterDarkening = true;
        public const bool DefaultColoredXRayVision = true;
        public const bool DefaultAlternativeLayerDrawing = false;
        public const float CriticalBatteryChargeLevel = 0.15f;
        public const string ForumPostQueueDirectory = "forumpost";
        public const string ForumPostFileNamePrefix = "queued_forum_post_";
        public const string ForumPostFileNameSuffix = ".txt";
        public const string XlogPostQueueDirectory = "xlogpost";
        public const string XlogPostFileNamePrefix = "queued_xlog_post_";
        public const string XlogPostFileNameSuffix = ".txt";
        public const string XlogTopScorePage = "TopScores";
        public const string BonesPostQueueDirectory = "bonespost";
        public const string BonesPostFileNamePrefix = "queued_bones_post_";
        public const string BonesPostFileNameSuffix = ".txt";
        public const string BonesPostPage = "bones";
        public const double BonesPostBaseChance = 2.0 / 3.0;
        public const string ReplayPostQueueDirectory = "replaypost";
        public const string ReplayPostFileNamePrefix = "queued_replay_post_";
        public const string ReplayPostFileNameSuffix = ".txt";
        public const string SaveFileTrackingSuffix = ".ghsft";
        public const double MainScreenGeneralCounterIntervalInSeconds = 2.0;
        public const long MaxGHLogSize = 4194304L;
        public const int LineBuilderInitialCapacity = 256;
        public const ulong LowFreeDiskSpaceThresholdInBytes = 1536 * 1024 * 1024UL;
        public const ulong VeryLowFreeDiskSpaceThresholdInBytes = 1024 * 1024 * 1024UL;
        public const ulong CritiallyLowFreeDiskSpaceThresholdInBytes = 128 * 1024 * 1024UL;
        public const ulong DisableAuxGPUbyDefaultThresholdInBytes = 4096 * 1024 * 1024UL;
        public const ulong UseMipMapThresholdInBytes = 5120 * 1024 * 1024UL;
        public const long MaxSingleReplayFileSizeInBytes = 12 * 1024 * 1024L;
        public const string ReplayFileNamePrefix = "replay-";
        public const string ReplayContinuationFileNamePrefix = "rpcont-";
        public const string ReplayFileNameMiddleDivisor = "-";
        public const string ReplayFileContinuationNumberDivisor = "_";
        public const string ReplayFileNameSuffix = ".gnhrec";
        public const string ReplayZipFileNameSuffix = ".zip";
        public const string ReplayGZipFileNameSuffix = ".gz";
        public const string ReplaySharedZipFileNamePrefix = "shared-replay-";
        public const string ReplaySharedZipFileNameSuffix = ".zip";
        public const string ReplayAllSharedZipFileNamePrefix = "shared-replays-";
        public const string AzureBlobStorageReplayContainerNamePrefix = "replays";
        public const string TransferTempDirectory = "transfer_temp";
        public const string TransferUploadDirectory = "transfer_upload";
        public const string TransferDownloadDirectory = "transfer_download";
        public const string AzureBlobStorageSaveTransferContainerNamePrefix = "savetransfers";
        /* Transfer log session-directory retention policy */
        public const int TransferLogRetentionDays = 30;         /* Normal max age for kept session dirs */
        public const int TransferLogShortRetentionDays = 7;     /* Max age under moderate disk pressure */
        public const int TransferLogMaxKeepCount = 5;           /* Max sessions kept under disk pressure */
        /* Disk-space thresholds that tighten the retention policy (bytes) */
        public const long TransferDiskPressureCriticalBytes = 1L * 1024 * 1024 * 1024;   /* <= 1 GB: delete all */
        public const long TransferDiskPressureHighBytes = 2L * 1024 * 1024 * 1024;       /* <= 2 GB: keep 1 */
        public const long TransferDiskPressureMediumBytes = 5L * 1024 * 1024 * 1024;     /* <= 5 GB: keep 5, 7-day limit */
        public const long TransferDiskPressureLowBytes = 10L * 1024 * 1024 * 1024;       /* <= 10 GB: keep 5, 30-day limit */

        public const string AzureBlobStorageDelimiter = "/";
        public const string AzureBlobStorageGeneralDirectoryName = "_Anonymous";
        /* Game API server paths; each replaces the trailing /xlogfile of the xlog post address */
        public const string CloudSaveTransferListPath = "/api/cloud/savetransfer/list";
        public const string CloudSaveTransferAccessPath = "/api/cloud/savetransfer/access";
        public const string CloudReplayListPath = "/api/cloud/replay/list";
        public const string CloudReplayAccessPath = "/api/cloud/replay/access";
        public const string ForumPostRelayPath = "/api/forumpost";
        public const bool GZipIsDefaultReplayCompression = true;
        public const int ReplayStandardDelay = 128; /* Milliseconds */
        public const int ReplayGetEventDelay = 16; /* Milliseconds */
        public const int ReplayOutripDelay = 1024; /* Milliseconds */
        public const int ReplayAskNameDelay1 = 512; /* Milliseconds */
        public const int ReplayAskNameDelay2 = 1536; /* Milliseconds */
        public const int ReplayPopupDelay = 512; /* Milliseconds */
        public const int ReplayYnDelay = 512; /* Milliseconds */
        public const int ReplayMenuDelay = 512; /* Milliseconds */
        public const int ReplayGetLineDelay1 = 512; /* Milliseconds */
        public const int ReplayGetLineDelay2 = 1024; /* Milliseconds */
        public const int ReplayDisplayWindowDelay = 512; /* Milliseconds */
        //public const GHlong GPUResourceCacheSize = 800000000L;
        public const string AssetsTilesetDirectory = "tileset";
        public const string AssetsBanksDirectory = "banks";
        public const double StartUpTimeOut = 8.0;
        public const int CloseAppStartUpWaitMilliseconds = 5000;
        /* StartGnollHack results; RunGnollHackErrorDataDirectory is RUNGNOLLHACK_ERROR_DATA_DIRECTORY in gnhapi.h */
        public const int RunGnollHackErrorDataDirectory = -1;
        public const int RunGnollHackErrorPathNotRepresentable = -2;

#if GNH_MAUI
        public const string PortName = "GnollHackM";
        public const UnmanagedType GHStringMarshallingType = UnmanagedType.LPUTF8Str;
        public const float HoveringColorMultiplier = 0.24f;
        public const float NonHoveringColorMultiplier = 0.88f;
#else
        public const string PortName = "GnollHackX";
        public const UnmanagedType GHStringMarshallingType = UnmanagedType.LPStr;
        public const float HoveringColorMultiplier = 0.24f;
        public const double NonHoveringColorMultiplier = 0.88;
#endif
#if WINDOWS
        public const bool DefaultSimpleCmdLayout = false;
        public const int FadeFromBlackDurationAtStart = 700;
#if DEBUG
        public const double FadeFromBlackAtStartExtraDelaySecs = 0.75;
#else
        public const double FadeFromBlackAtStartExtraDelaySecs = 0.50;
#endif
#else
        public const bool DefaultSimpleCmdLayout = true;
        public const int FadeFromBlackDurationAtStart = 700;
#if DEBUG
        public const double FadeFromBlackAtStartExtraDelaySecs = 0.75;
#else
        public const double FadeFromBlackAtStartExtraDelaySecs = 0.40;
#endif
#endif
        public const bool DefaultRuntimeEffects = false;
        public const bool DefaultTileBatching =
#if WINDOWS || GNH_AVALONIA || ANDROID
            true;
#else
            false;
#endif
        /* On by default on Windows, WinUI 3, Windows Avalonia and Android; iOS has less memory to spare. */
        public const bool DefaultTextBlobCaching =
#if WINDOWS || WINDOWS_AVALONIA || ANDROID
            true;
#else
            false;
#endif
        /* Direct GL Draw is on by default from this Android API level up */
        public const int MinSurfaceViewAndroidApiLevel = 31;
        /* Default for the iOS Metal Rendering setting; OpenGL ES otherwise */
        public const bool DefaultUseMetalRendering = false;
        /* Default for the macOS Metal Rendering setting, read when the game starts */
        public const bool DefaultUseMetalRenderingMac = true;
        public const bool DefaultCharacterClickAction = false;
        public const int DefaultHereWindowSize = 8;    /* HERE_WIN_SIZ_DFLT in options.c */
        public const int MinHereWindowSize = 2;
        public const int MaxHereWindowSize = 20;
        public const bool DefaultDiceAsRanges = true;
        public const bool DefaultDamageFormula = false;
        public const bool DefaultWornShowsEquipment = true;
        public const bool DefaultAutoDig = true;
        public const bool DefaultIgnoreStopping = false; /* Since travel is also used for normal movement in the modern version */
        public const bool DefaultMetricSystem = false;
        public const long MapDataLockTimeOutTicks = 100L;
        public const long EffectLockTimeOutTicks = 50L;
        public const long MessageLockTimeOutTicks = 50L;
        public const uint TargetDesktopScreenWidth = 1920;
        public const double WideLandscapeThreshold = 1.96; /* Does not yet capture 16:9 display + window title bar above + Windows system bar below  */
#if GNH_MAUI && (WINDOWS || ANDROID || IOS || GNH_AVALONIA)
        public const bool IsPlatformRenderLoopDefault = true;
#else
        public const bool IsPlatformRenderLoopDefault = false;
#endif
#if ENABLE_RAW_RENDERING
        public const int RawRenderingLivenessCheckMs = 5000;
#endif
        public const bool AllowRestartGameUponActivityDestruction = true;
        public const string SentryGnollHackGeneralCategoryName = "GnollHack Information";
        public const string SentryGnollHackLibraryCategoryName = "GnollHack Library";
        public const string SentryGnollHackCallbackCategoryName = "GnollHack Callback";
        public const string SentryGnollHackButtonClickCategoryName = "Button Clicked";
        public const string SentryGnollHackCaughtExceptionCategoryName = "Caught Exception";
        public const int ExitStateSnapshotIntervalSeconds = 15;
        public const int GpuCacheUsageSampleIntervalSeconds = 15;
        public const int AndroidMemorySampleFirstDelaySeconds = 60;
        public const int AndroidMemorySampleIntervalSeconds = 300;
        public const int AndroidMemorySampleMinimumSpacingSeconds = 60;
        /* Android devices below this TotalMemory (a rated 4 GB or less) get capped GPU caches and release the tile sheets between games */
        public const ulong LowMemoryPolicyThresholdBytes = 5UL * 1024UL * 1024UL * 1024UL;
        public const long LowMemoryPrimaryGPUCacheCap = 256L * 1024 * 1024;
        public const long LowMemorySecondaryGPUCacheCap = 128L * 1024 * 1024;
        public const string LowMemoryPolicyOverrideFileName = "force_low_memory_policy";
        /* Debug builds: with this file in GHPath, the previous exit counts as a low-memory exit */
        public const string LowMemoryExitNoticeOverrideFileName = "force_low_memory_exit_notice";
        public const bool DefaultCrashInfoWarnings = true;
        /* Sentry extra data keys. The same keys are used both for the per-event extras
           attached to impossible() and panic() events and for the periodic scope
           snapshot posted from rhack(). Event-level extras win over scope-level ones
           (Scope.Apply only fills in keys the event does not already have), so those
           events keep their fresher values while hard native crashes fall back to the
           scope snapshot. */
        public const string SentryExtraDebugBuffers = "Debug Buffers";
        public const string SentryExtraGameState = "Game State";
        public const string SentryExtraCrashContextStamp = "Crash Context Snapshot";
        public const string SentryExtraScopeSyncCheck = "Scope Sync Check";
        public const string SentryTagFmodMixer = "fmod.mixer";
        public const string SentryTagAppLifecycle = "app.lifecycle";
        public const string SentryTagMapSurface = "map.surface";
        public const string SentryTagOpenGLES = "gpu.opengles";
        public const string SentryTagFmodOutput = "fmod.output";
        public const string SentryTagFmodVersion = "fmod.version";
        public const string SentryTagProcessPrivate = "process.private";
        public const string SentryTagProcessCommitShare = "process.commit_share";
        public const string SentryTagSystemCommitLoad = "system.commit_load";
        public const string SentryTagGpuBudgetLoad = "gpu.budget_load";
        public const string SentryTagGpuCacheLevel = "gpu.cache_level";
        public const string SentryTagGpuCacheLimit = "gpu.cache_limit";
        public const string SentryTagGpuMaxTexture = "gpu.max_texture";
        public const string SentryTagAddressSpaceLimit = "address_space.limit";
        public const string SentryTagAddressSpaceLargestGap = "address_space.largest_gap";
        public const string SentryTagProcessHandles = "process.handles";
        public const string SentryTagSystemCommitGrowth = "system.commit_growth";
        public const string SentryTagProcessSectionCommitShare = "process.section_commit_share";
        public const string SentryTagWindowState = "window.state";
        public const string SentryTagDisplayState = "display.state";
        public const string SentryTagWindowVisible = "window.visible";
        public const string SentryTagSessionLocked = "session.locked";
        public const string SentryTagLinuxPackage = "linux.package";
        public const string SentryTagLinuxContainer = "linux.container";
        public const string SentryTagLinuxSession = "linux.session";
        public const string SentryTagLinuxGlibc = "linux.glibc";
        public const string SentryTagMacPackage = "macos.package";
        public const string SentryTagWindowsPackage = "windows.package";
        public const string SentryTagCaughtIn = "caught.in";
        public const string SentryExtraStartupTiming = "Startup Timing";
        public const string SentryTagAppStartup = "app.startup";
        public const string SentryTagDeviceTranslated = "device.translated";
        public const string SentryTagInputKeyboard = "input.keyboard";
        public const string SentryTagInputGamepads = "input.gamepads";
        public const string SentryTagStartupInput = "startup.input";
        public const string SentryExtraStartupInput = "Startup Input";
        public const string SentryTagUiStall = "ui.stall";
        public const string SentryTagResumeStall = "resume.stall";
        public const string SentryContextProcessMemory = "Process Memory";
        /* Handles above the startup baseline that trigger one handle growth warning per process */
        public const int HandleGrowthWarningThreshold = 5000;
        /* Committed pagefile-backed section bytes above the first watchdog census that trigger the same warning */
        public const long SectionCommitGrowthWarningBytes = 2L * 1024L * 1024L * 1024L;
        /* A forced full collection at least this long writes a breadcrumb with its duration */
        public const long LongForcedCollectionMilliseconds = 1000;
        // WORKAROUND(WA-WINUI-0007): WriteableBitmap updates pile up shared surfaces while the display is off
        /* Stops the main screen carousel while the display is off or the session is locked; static readonly
           rather than const, so that either value compiles without unreachable-code warnings */
        public static readonly bool PauseMainScreenWhenUnseen = true;
        // WORKAROUND(WA-WINUI-0007): WriteableBitmap updates pile up shared surfaces while the display is off
        /* Stops game page rendering while the display is off */
        public static readonly bool PauseGameRenderingWhenUnseen = true;
        /* Worst case for the debug buffers is NUM_DEBUGBUFS (40) entries of DEBUGBUFSIZ
           (BUFSZ * 2 = 512) characters plus separators, about 20.7 kB. Real snapshots
           are far smaller. */
        public const int MaxSentryScopeExtraLength = 20000;
        public const string SentryNoGameRunningText = "(no game running)";
        public const string SAVE_GAME_NOTIFICATION_CHANNEL_ID = "save_game_channel";
        public const string SingleCommandPageTitle = "Commands";
        public const int DefaultMoreButtonListSize = MoreButtonPages * MoreButtonsPerRow * MoreButtonsPerColumn + 1;
        public const int DefaultDrawCommandListSize = 512;
        public const float KeyboardShortcutRelativeFontSize = 0.9f;
        public const float TextRowMultiplierWithKeyboardShortcuts = 1.0f + KeyboardShortcutRelativeFontSize;
        public const GHSpecialKey GameMenuKeyboardShortcut = GHSpecialKey.F10;
        public const GHSpecialKey CancelKeyboardShortcut = GHSpecialKey.Escape;
        public const bool DefaultShowPolearmContextButton = true;
        public const ulong DiskSpaceSuperCriticalThresholdInBytes = 512UL * 1024UL * 1024UL;
        public const ulong DiskSpaceCriticalThresholdInBytes = 1024UL * 1024UL * 1024UL;
        public const ulong DiskSpaceLowThresholdInBytes = 5 * 1024UL * 1024UL * 1024UL;
        public const bool EnableExperimentalFeatures = false;
        public const int NumGuiAchievementLongs = ((int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS - 1) / 64 + 1;
        // WORKAROUND(WA-SKIASHARP-0005): Skia uploads whole tile sheets under half the Metal cache limit
        /* Skia uploads a raster tile sheet to the GPU whole, instead of the per-sprite subsets drawn,
           when its decoded bytes are below half the context's GPU cache limit and it fits the maximum
           texture size, which every sheet does on Metal. A whole 186-192 MB sheet slows the game and
           gets it terminated for memory, so each Metal GPU cache stays below twice the smallest
           sheet's bytes (8192x5952, 372 MB). */
        public const long MaxMetalGPUCacheSize = 256L * 1024L * 1024L;

        /* iOS resume-freeze safety nets */
        public const int ParkAutoResumeTimeoutMs = 1500;    /* App verifiably active this long while parked → auto-resume */
        public const int GameStartEngineWaitTimeoutMs = 2000; /* Longest wait for a previous engine thread before a game start is refused */
        public const int AvaloniaModalPushSlideWaitMs = 500; /* Longer than the 400 ms slide-in of an Avalonia modal page */
        public const int GameStartEngineWaitLogThresholdMs = 100; /* A shorter wait for a previous engine thread is not logged */
        public const int LostResumeDetectTimeoutMs = 400;   /* Frames still arriving while IsSuspended → force HandleResume */
        public const long MaxResizingDurationTicks = TimeSpan.TicksPerSecond; /* _isResizing safety cap (1 s) */
        public const int PaintStallWarningMs = 3000;        /* Diagnostic only: warn if paint stalls this long */

        /* Gamepad routing on the game map (GamePage.Gamepad.cs). Stick magnitudes are 0..1 after the radial deadzone. */
        public const float GamepadStickActivateMagnitude = 0.55f;   /* a stick direction engages at this magnitude */
        public const float GamepadStickReleaseMagnitude = 0.30f;    /* and lets go below this; also re-arms a disarmed stick */
        public const float GamepadStickSettleBypassMagnitude = 0.90f; /* a push this far skips the settle time */
        public const double GamepadCardinalSectorDegrees = 40.0;    /* diagonal sectors get the rest, 50 degrees each */
        public const double GamepadSectorHysteresisDegrees = 8.0;   /* the current sector holds this far past its edges */
        public const int GamepadWalkSettleMs = 40;                  /* a new direction must hold this long before the first step */
        public const int GamepadWalkFirstRepeatDelayMs = 220;
        public const int GamepadWalkRepeatIntervalMs = 90;
        public const int GamepadCursorFirstRepeatDelayMs = 200;     /* getpos cursor */
        public const int GamepadCursorRepeatIntervalMs = 60;
        public const float GamepadCursorJumpMagnitude = 0.95f;      /* a full push held this long moves the cursor 8 tiles at a time */
        public const int GamepadCursorJumpHoldMs = 600;
        public const int GamepadCursorJumpIntervalMs = 150;
        public const float GamepadPanBaseTilesPerSecond = 2.0f;     /* panning speed = base + extra * magnitude^2 */
        public const float GamepadPanExtraTilesPerSecond = 22.0f;
        public const float GamepadStatusScrollPixelsPerSecond = 900.0f; /* Extended Status Bar at full push */
        public const float GamepadMessageScrollUnitsPerSecond = 1200.0f; /* ScrollMessages units at full push; 1200 is one canvas height */
        public const int GamepadMessageScrollStep = 120;            /* D-pad Up and Down while all messages are shown */
        public const int GamepadPendingCommandMs = 350;             /* a refused discrete button waits this long for the game */
        public const int GamepadFireTapMaxMs = 200;                 /* Facing style: L1 fires only when released sooner than this */
        public const int GamepadInterruptMinBusyMs = 150;           /* B interrupts only a busy period at least this long */
        public const int GamepadDirectionRadialWindowMs = 1000;     /* a trigger's press opens the direction radial for a prompt within this time */
        public const double GamepadDisconnectSeconds = 2.0; /* without a controller, controller mode ends after this */
        public const int GamepadPointerMoveHoldMs = 100;            /* a pointer move ends controller mode after this, unless a press follows it */
        public const int GamepadLookStartTimeoutMs = 1000;          /* L1 + right stick's look key waits this long for the look prompt */
        public const int GamepadLookWalkExitHoldMs = 200;           /* a left-stick push that ends that look walks only when held this long */
        public const double GamepadDiagonalLockAxisDeadDegrees = 15.0; /* Facing style: R1's diagonal lock ignores a push this close to an axis */
        public const int GamepadDiagonalLockFadeMs = 100;           /* the diagonal lock's arrows fade in over this time */
        public const int GamepadTurnGridDelayMs = 100;              /* Facing style: the grid of a held X starts to fade in this long after X goes down */
        public const int GamepadTurnGridFadeInMs = 400;             /* that grid fades in over this time, slowly at first */
        public const int GamepadTurnGridFadeOutMs = 150;            /* and fades out over this time from the opacity it had */
        public const float GamepadZoomPressRatio = 1.10f;           /* one D-pad press with R1 */
        public const int GamepadZoomHoldDelayMs = 250;              /* a held direction starts zooming after this */
        public const double GamepadZoomDoublingSeconds = 1.0;       /* a held direction doubles or halves the zoom in this time */
        public const float RadialMenuHighlightVolume = 0.06f;       /* the radial menu's highlight tick, a quiet Button Down */
    }

}
