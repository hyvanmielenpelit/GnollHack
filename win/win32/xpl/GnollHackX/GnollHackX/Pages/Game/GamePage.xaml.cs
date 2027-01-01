using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;
using GnollHackX.Controls;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class GamePage : CustomModalPage, IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IMessagePopupPage
    {
        private MainPage _mainPage;
        private readonly IGnollHackService _gnollHackService;

        public GamePage(MainPage mainPage)
        {
            InitializeComponent();
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);
            SizeChanged += GamePage_SizeChanged;
#if IOS
            /* Showing or hiding the system's status bar resizes the page's content but not the page itself */
            RootGrid.SizeChanged += (s, e) => PostScreenCornerRefresh();
#endif
            PropertyChanged += GamePage_PropertyChanged;
            GetLineEntryText.Focused += GetLineEntryText_Focused;
            MenuCountEntry.Focused += MenuCountEntry_Focused;

            _mainPage = mainPage;
            _gnollHackService = GHApp.GnollHackService;

            for (int i = 0; i < GHConstants.NUM_BUFF_BIT_ULONGS; i++)
                _local_u_buff_bits[i] = 0;

            //lock (_mapDataLock)
            //{
            for (int i = 0; i < GHConstants.MapCols; i++)
                {
                    for (int j = 0; j < GHConstants.MapRows; j++)
                    {
                        _mapData[i, j] = new MapData();
                        _mapData[i, j].Glyph = GHApp.UnexploredGlyph;
                        _mapData[i, j].BkGlyph = GHApp.NoGlyph;
                        _mapData[i, j].NeedsUpdate = true;

                        _objectData[i, j] = new ObjectData();
                    }
                }
            //}
            SetLayerDrawOrder();

            MapRefreshRate = GHApp.GetMapRefreshFPSPreference();
            CursorStyle = (TTYCursorStyle)Preferences.Get("CursorStyle", 1);
            GraphicsStyle = (GHGraphicsStyle)Preferences.Get("GraphicsStyle", 1);
            ShowFPS = Preferences.Get("ShowFPS", false);
            ShowBattery = Preferences.Get("ShowBattery", false);
            WarnLowDiskSpace = Preferences.Get("WarnLowDiskSpace", true);
            ShowZoom = Preferences.Get("ShowZoom", false);
            ShowRecording = Preferences.Get("ShowRecording", true);
            UseMainMipMap = Preferences.Get("UseMainMipMap", GHApp.IsUseMainMipMapDefault);
            UseMainGLCanvas = Preferences.Get("UseMainGLCanvas", GHApp.IsUseMainGPUDefault);
            UseAuxiliaryGLCanvas = Preferences.Get("UseAuxiliaryGLCanvas", GHApp.IsUseAuxGPUDefault);
            bool simpleCmdLayout = Preferences.Get("UseSimpleCmdLayout", GHConstants.DefaultSimpleCmdLayout);
            UseSimpleCmdLayout = simpleCmdLayout;
            ShowAltZoomButton = Preferences.Get("ShowAltZoomButton", !simpleCmdLayout);
            ShowTravelModeButton = Preferences.Get("ShowTravelModeButton", !simpleCmdLayout);
            ShowAutoDigButton = Preferences.Get("ShowAutoDigButton", false);
            ShowIgnoreStoppingButton = Preferences.Get("ShowIgnoreStoppingButton", false);
            ShowMemory = Preferences.Get("ShowMemory", false);
            MapGrid = Preferences.Get("MapGrid", false);
            GridOpacity = Preferences.Get("GridOpacity", 0);
            HitPointBars = Preferences.Get("HitPointBars", false);
            DamageFlash = Preferences.Get("ShowDamageFlash", GHHealthEffects.DefaultDamageFlash);
            CriticalHealthGlow = Preferences.Get("CriticalHealthGlow", GHHealthEffects.DefaultCriticalHealthGlow);
            CriticalStatusGlow = Preferences.Get("CriticalStatusGlow", GHHealthEffects.DefaultCriticalStatusGlow);
            ShowOrbEffects = Preferences.Get("ShowOrbEffects", GHHealthEffects.DefaultOrbEffects);
            ClassicStatusBar = Preferences.Get("ClassicStatusBar", GHConstants.IsDefaultStatusBarClassic);
            DesktopStatusBar = Preferences.Get("DesktopStatusBar", GHApp.IsDesktop);
            ShowScore = Preferences.Get("ShowScore", GHApp.IsDesktop);
            ShowXP = Preferences.Get("ShowXP", GHApp.IsDesktop);
            RightAligned2ndRow = Preferences.Get("RightAligned2ndRow", false);
            MenuFadeEffects = !GHApp.IsWindows && Preferences.Get("MenuFadeEffects", GHConstants.AreMenuFadeEffectsDefault);
            MenuHighFilterQuality = Preferences.Get("MenuHighFilterQuality", GHApp.IsMenuHighFilterQualityDefault);
            MenuHighlightedKeys = Preferences.Get("MenuHighlightedKeys", GHApp.IsMenuHighlightedKeysDefault);
            ShowOrbs = Preferences.Get("ShowOrbs", true);
            ShowMaxHealthInOrb = Preferences.Get("ShowMaxHealthInOrb", false);
            ShowMaxManaInOrb = Preferences.Get("ShowMaxManaInOrb", false);
            DebugDashboardCollapsed = Preferences.Get("DebugDashboardCollapsed", false);
            DebugDashboardLogCollapsed = Preferences.Get("DebugDashboardLogCollapsed", false);
            MenuDashboardCollapsed = Preferences.Get("MenuDashboardCollapsed", false);
            MenuDashboardLogCollapsed = Preferences.Get("MenuDashboardLogCollapsed", false);
            ShowPets = Preferences.Get("ShowPets", true);
            PlayerMark = Preferences.Get("PlayerMark", false);
            MonsterTargeting = Preferences.Get("MonsterTargeting", false);
            NumDisplayedMessages = Preferences.Get("NumDisplayedMessages", GHConstants.DefaultMessageRows);
            NumDisplayedPetRows = Preferences.Get("NumDisplayedPetRows", GHConstants.DefaultPetRows);
            WalkArrows = Preferences.Get("WalkArrows", true);
            LighterDarkening = Preferences.Get("LighterDarkening", GHConstants.DefaultLighterDarkening);
            ColoredXRayVision = Preferences.Get("ColoredXRayVision", GHConstants.DefaultColoredXRayVision);
            DrawWallEnds = Preferences.Get("DrawWallEnds", GHConstants.DefaultDrawWallEnds);
            BreatheAnimations = Preferences.Get("BreatheAnimations", GHConstants.DefaultBreatheAnimations);
            ItemTwinkles = Preferences.Get("ShowItemTwinkles", GHConstants.DefaultItemTwinkles);
            AnimationSpeed = GHApp.GetAnimationSpeedPreference();
            AlternativeLayerDrawing = Preferences.Get("AlternativeLayerDrawing", GHConstants.DefaultAlternativeLayerDrawing);
            Interlocked.Exchange(ref _longerMessageHistory, GHApp.SavedLongerMessageHistory ? 1 : 0); /* Cannot send response command yet, hence using private variable */

            float deffontsize = GetDefaultMapFontSize();
            DefaultMapFontSize = deffontsize;
            float defaltfontsize = deffontsize * GHConstants.MapFontRelativeAlternateSize;
            MapFontSize = ClampLoadedFontSize(Preferences.Get("MapFontSize", deffontsize), deffontsize, GHConstants.MinimumMapFontSize, GHConstants.MaximumMapFontSize);
            MapFontAlternateSize = ClampLoadedFontSize(Preferences.Get("MapFontAlternateSize", defaltfontsize), defaltfontsize, GHConstants.MinimumMapFontSize, GHConstants.MaximumMapFontSize);
            MapFontMiniRelativeSize = ClampLoadedFontSize(Preferences.Get("MapFontMiniRelativeSize", 1.0f), 1.0f, GHConstants.MinimumMapMiniRelativeFontSize, GHConstants.MaximumMapMiniRelativeFontSize);
            lock (_mapOffsetLock)
            {
                _mapMiniOffsetX = Preferences.Get("MapMiniOffsetX", 0.0f);
                _mapMiniOffsetY = Preferences.Get("MapMiniOffsetY", 0.0f);
            }
            MapNoClipMode = Preferences.Get("DefaultMapNoClipMode", GHConstants.DefaultMapNoClipMode);

            for (int i = 0; i < 6; i++)
            {
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0)
                    SetSimpleLayoutCommandButton(i, listselidx);
            }

            for (int i = 0; i < 13; i++)
            {
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0)
                    SetFullLayoutCommandButton(i, listselidx);
            }

            ToggleTravelModeButton_Clicked(null, null);
            ZoomMiniMode = true;
            ZoomAlternateMode = true;
            ToggleZoomMiniButton_Clicked(null, null);
            ToggleZoomAlternateButton_Clicked(null, null);
            MapNoClipMode = !MapNoClipMode;
            ToggleAutoCenterModeButton_Clicked(null, null);
            LoadingDetailsLabel.Text = " "; /* Just make sure it shows up */
            StartAtBlack();
            //GHApp.DoKeyboardFocus();

            /* Do this last just in case */
            DesktopButtons = Preferences.Get("DesktopButtons", GHApp.IsDesktop);
#if WINDOWS
            Loaded += async (s, e) => 
            {
                try
                {
                    UpdateMoreNextPrevButtonVisibility(true, true);
                    await Task.Delay(50);
                    CommandCanvas.InvalidateSurface();
                    await Task.Delay(50);
                    MenuCanvas.InvalidateSurface();
                    await Task.Delay(50);
                    TextCanvas.InvalidateSurface();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
#endif

            GHApp.CurrentGamePage = this;
        }

        private int _isGameOn = 0;
        private int _gameEnded = 0;
        private int _gameEnteredMoveloop = 0;
        private int _fastForwardRequested = 0;
        public bool IsGameOn { get { return Interlocked.CompareExchange(ref _isGameOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _isGameOn, value ? 1 : 0); } }
        public bool GameEnded { get { return Interlocked.CompareExchange(ref _gameEnded, 0, 0) != 0; } set { Interlocked.Exchange(ref _gameEnded, value ? 1 : 0); } }
        public bool GameEnteredMoveloop { get { return Interlocked.CompareExchange(ref _gameEnteredMoveloop, 0, 0) != 0; } set { Interlocked.Exchange(ref _gameEnteredMoveloop, value ? 1 : 0); } }
        public bool FastForwardRequested { get { return Interlocked.CompareExchange(ref _fastForwardRequested, 0, 0) != 0; } set { Interlocked.Exchange(ref _fastForwardRequested, value ? 1 : 0); } }

        private int _isMainCanvasOn = 0;
        private int _isMainCanvasDrawing = 0;
        /* Set while the menu, text or command canvas paints, which can be off the UI thread */
        private int _isMenuCanvasDrawing = 0;
        private int _isTextCanvasDrawing = 0;
        private int _isCommandCanvasDrawing = 0;
        public bool IsMainCanvasOn
        { 
            get
            {
                return Interlocked.CompareExchange(ref _isMainCanvasOn, 0, 0) != 0;
            } 
            set 
            {
                Interlocked.Exchange(ref _isMainCanvasOn, value ? 1 : 0);
                Interlocked.Exchange(ref _updateTimerTickCount, 0L);
            } 
        }
        public bool IsMainCanvasDrawing { get { return Interlocked.CompareExchange(ref _isMainCanvasDrawing, 0, 0) != 0; } set { Interlocked.Exchange(ref _isMainCanvasDrawing, value ? 1 : 0); } }
        public bool IsMainCanvasDrawingAndSetTrue 
        { 
            get 
            { 
                return Interlocked.Exchange(ref _isMainCanvasDrawing, 1) != 0;
            }
        }

        private int _refreshMsgHistoryRowCounts = 1;
        private bool RefreshMsgHistoryRowCounts { get { return Interlocked.CompareExchange(ref _refreshMsgHistoryRowCounts, 0, 0) != 0; } set { Interlocked.Exchange(ref _refreshMsgHistoryRowCounts, value ? 1 : 0); } }
        
        /* Set on the main thread, consumed once by the paint thread. Holds the
           dashboard's draw counters to the same cadence as its profiler snapshot;
           publishing per frame would rebuild every row string per frame. */
        private int _publishDashboardStats = 1;
        private int _publishMenuDashboardStats = 1;
        
        public List<string> ExtendedCommands { get; set; }

        private bool _isFirstAppearance = true;

        private MapData[,] _mapData = new MapData[GHConstants.MapCols, GHConstants.MapRows];

        private readonly object _uLock = new object();
        private int _ux = 0;
        private int _uy = 0;

        private int _isSizeAllocatedProcessed = 0;
        public bool IsSizeAllocatedProcessed { get { return Interlocked.CompareExchange(ref _isSizeAllocatedProcessed, 0, 0) != 0; } set { Interlocked.Exchange(ref _isSizeAllocatedProcessed, value ? 1 : 0); } }

        private int _forceAscii = 0;
        public bool ForceAscii { get { return Interlocked.CompareExchange(ref _forceAscii, 0, 0) != 0; } set { Interlocked.Exchange(ref _forceAscii, value ? 1 : 0); } }

        private int _forceAllMessages = 0;
        public bool ForceAllMessages
        {
            get 
            {
                return Interlocked.CompareExchange(ref _forceAllMessages, 0, 0) != 0;
            }
            set
            {
                Interlocked.Exchange(ref _forceAllMessages, value ? 1 : 0);
                MessageFilterFrame.IsVisible = LongerMessageHistory && value;
                if (!MessageFilterFrame.IsVisible)
                    MessageFilterEntry.Unfocus();
                MessageFilterEntry.IsEnabled = MessageFilterFrame.IsVisible;
                if (MessageFilterEntry.Text != "")
                {
                    MessageFilterEntry.Text = "";
                    UpdateMessageFilter();
                }
                else
                    RefreshMsgHistoryRowCounts = true;
            }
        }        

        public bool HasAllMessagesTransparentBackground { get; set; } = true;

        private int _showExtendedStatusBar = 0;
        public bool ShowExtendedStatusBar { get { return Interlocked.CompareExchange(ref _showExtendedStatusBar, 0, 0) != 0; } set { Interlocked.Exchange(ref _showExtendedStatusBar, value ? 1 : 0); } }

        private int _coloredXRayVision = 0;
        public bool ColoredXRayVision { get { return Interlocked.CompareExchange(ref _coloredXRayVision, 0, 0) != 0; } set { Interlocked.Exchange(ref _coloredXRayVision, value ? 1 : 0); } }

        private int _lighterDarkening = 0;
        private int _lighterDarkeningUpdated = 0;
        public bool LighterDarkening
        {
            get { return Interlocked.CompareExchange(ref _lighterDarkening, 0, 0) != 0; }
            set
            {
                if (Interlocked.Exchange(ref _lighterDarkening, value ? 1 : 0) != (value ? 1 : 0)) // Original value was different
                    Interlocked.Exchange(ref _lighterDarkeningUpdated, 1);
            }
        }

        private int _forceClearTextCaches = 0;
        public bool ForceClearTextCaches { get { return Interlocked.CompareExchange(ref _forceClearTextCaches, 0, 0) != 0; } set { Interlocked.Exchange(ref _forceClearTextCaches, value ? 1 : 0); } }

        /* The memory pressure level part of _forceClearCaches */
        private const int ClearCacheLevelMask = 0x0ff;
        /* Or-ed into _forceClearCaches when the request arrives while the app is suspended */
        private const int ClearCachesRequestedWhileSuspended = 0x100;
        private int _forceClearCaches = 0;

        public void RequestClearCaches(int gcLevel)
        {
            int request = gcLevel | (GHApp.IsSuspended ? ClearCachesRequestedWhileSuspended : 0);
            Interlocked.Exchange(ref _forceClearCaches, request);
            MainCanvasView.RequestResourcePurge();
            MenuCanvas.RequestResourcePurge();
            TextCanvas.RequestResourcePurge();
            CommandCanvas.RequestResourcePurge();
        }

        private int _drawWallEnds = 0;
        public bool DrawWallEnds { get { return Interlocked.CompareExchange(ref _drawWallEnds, 0, 0) != 0; } set { Interlocked.Exchange(ref _drawWallEnds, value ? 1 : 0); } }

        private int _breatheAnimations = 0;
        public bool BreatheAnimations { get { return Interlocked.CompareExchange(ref _breatheAnimations, 0, 0) != 0; } set { Interlocked.Exchange(ref _breatheAnimations, value ? 1 : 0); } }

        private int _itemTwinkles = GHConstants.DefaultItemTwinkles ? 1 : 0;
        public bool ItemTwinkles { get { return Interlocked.CompareExchange(ref _itemTwinkles, 0, 0) != 0; } set { Interlocked.Exchange(ref _itemTwinkles, value ? 1 : 0); } }

        private int _animationSpeed = (int)GHMapFps.DefaultAnimationSpeed;
        /* The Animation Speed setting; GetAnimationSpeed tells the speed in effect */
        public GHAnimationSpeed AnimationSpeed { get { return (GHAnimationSpeed)Interlocked.CompareExchange(ref _animationSpeed, 0, 0); } set { Interlocked.Exchange(ref _animationSpeed, (int)value); } }

        int _longerMessageHistory = 0;
        public bool LongerMessageHistory
        {
            get
            {
                return Interlocked.CompareExchange(ref _longerMessageHistory, 0, 0) != 0;
            }
            set
            {
                Interlocked.Exchange(ref _longerMessageHistory, value ? 1 : 0);
                MessageFilterFrame.IsVisible = value && ForceAllMessages;
                if (!MessageFilterFrame.IsVisible)
                    MessageFilterEntry.Unfocus();
                MessageFilterEntry.IsEnabled = MessageFilterFrame.IsVisible;
                if (MessageFilterEntry.Text != "")
                {
                    MessageFilterEntry.Text = "";
                    UpdateMessageFilter();
                }
                else
                    RefreshMsgHistoryRowCounts = true;

                GHGame curGame = GHApp.CurrentGHGame;
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.UseLongerMessageHistory, value));
            }
        }

        int _hideMessageHistory = 0;
        public bool HideMessageHistory
        {
            get
            {
                return Interlocked.CompareExchange(ref _hideMessageHistory, 0, 0) != 0;
            }
            set
            {
                Interlocked.Exchange(ref _hideMessageHistory, value ? 1 : 0);
                RefreshMsgHistoryRowCounts = true;

                GHGame curGame = GHApp.CurrentGHGame;
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.UseHideMessageHistory, value));
            }
        }

        private int _alternativeLayerDrawing = 0;
        public bool AlternativeLayerDrawing { get { return Interlocked.CompareExchange(ref _alternativeLayerDrawing, 0, 0) != 0; } set { Interlocked.Exchange(ref _alternativeLayerDrawing, value ? 1 : 0); } }

        private int _refreshScreen = 1;
        public bool RefreshScreen { get { return Interlocked.CompareExchange(ref _refreshScreen, 0, 0) != 0; } set { Interlocked.Exchange(ref _refreshScreen, value ? 1 : 0); } }

        private int _cursorType;
        public game_cursor_types CursorType { get { return (game_cursor_types)Interlocked.CompareExchange(ref _cursorType, 0, 0); } set { Interlocked.Exchange(ref _cursorType, (int)value); } }

        public bool IsGetPosCursor()
        {
            var ctype = CursorType;
            return ctype > game_cursor_types.CURSOR_STYLE_GENERIC_CURSOR && ctype < game_cursor_types.CURSOR_STYLE_INVISIBLE;
        }

        private ObjectData[,] _objectData = new ObjectData[GHConstants.MapCols, GHConstants.MapRows];

        public SimpleImageButton StandardMeasurementButton { get { return ESCButton; } } // UseSimpleCmdLayout ? SimpleESCButton : ESCButton
        public MeasurableGrid StandardMeasurementCmdLayout { get { return StoneButtonGrid; } } // UseSimpleCmdLayout ? SimpleUpperCmdLayout : UpperCmdLayout;
        public LabeledImageButton StandardReferenceButton { get { return UseSimpleCmdLayout ? lSimpleInventoryButton : lInventoryButton; } } // { get { return DesktopButtons ? lRowAbilitiesButton : lAbilitiesButton; } }
        public MeasurableStackLayout UsedButtonRowStack { get { return UseSimpleCmdLayout ? SimpleButtonRowStack : ButtonRowStack; } }

        private int _shownMessageRows = GHConstants.DefaultMessageRows;
        private int _shownPetRows = GHConstants.DefaultPetRows;
        private int _gridOpacity = 0;
        //private readonly object _styleLock = new object();
        private int _cursorStyle;
        private int _graphicsStyle;
        private int _mapRefreshRate = -1;

        public int NumDisplayedMessages { get { return Interlocked.CompareExchange(ref _shownMessageRows, 0, 0); } set { Interlocked.Exchange(ref _shownMessageRows, value); } }
        public int ActualDisplayedMessages { get { return ForceAllMessages ? (LongerMessageHistory ? GHConstants.MaxLongerMessageHistoryLength : GHConstants.AllMessageRows) : NumDisplayedMessages; } }
        public int NumDisplayedPetRows { get { return Interlocked.CompareExchange(ref _shownPetRows, 0, 0); } set { Interlocked.Exchange(ref _shownPetRows, value); } }
        public int GridOpacity { get { return Interlocked.CompareExchange(ref _gridOpacity, 0, 0); } set { Interlocked.Exchange(ref _gridOpacity, value); } }

        public TTYCursorStyle CursorStyle { get { return (TTYCursorStyle)Interlocked.CompareExchange(ref _cursorStyle, 0, 0); } set { Interlocked.Exchange(ref _cursorStyle, (int)value); } }
        public GHGraphicsStyle GraphicsStyle
        {
            get { return (GHGraphicsStyle)Interlocked.CompareExchange(ref _graphicsStyle, 0, 0); }
            set
            {
                Interlocked.Exchange(ref _graphicsStyle, (int)value);
                GHGame game = GHApp.CurrentGHGame;
                if (game != null)
                    game.UseAscii = (value == GHGraphicsStyle.ASCII);
            }
        }
        /* The Map FPS setting: frames per second, or -1 for the default; UIUtils.GetMainCanvasAnimationFrequency resolves it */
        public int MapRefreshRate
        {
            get
            {
                //lock (_styleLock) { return _mapRefreshRate; }
                return Interlocked.CompareExchange(ref _mapRefreshRate, 0, 0);
            }
            set
            {
                if (Interlocked.Exchange(ref _mapRefreshRate, value) == value)
                    return;
                //lock (_styleLock)
                //{
                //    if (_mapRefreshRate == value)
                //        return;

                //    _mapRefreshRate = value;
                //}
                StopMainCanvasAnimation();
                if (!LoadingGrid.ThreadSafeIsVisible)
                    StartMainCanvasAnimation();
            }
        }

        private int _useMainMipMap = 0;
        public bool UseMainMipMap
        {
            get 
            {
                return Interlocked.CompareExchange(ref _useMainMipMap, 0, 0) != 0;
            }
            set 
            { 
                Interlocked.Exchange(ref _useMainMipMap, value ? 1 : 0);
            }
        }

        public bool UseMainGLCanvas
        {
            get { return MainCanvasView.UseGL; }
            set
            {
                MainCanvasView.UseGL = value;
                GHApp.SetSentryTag(GHConstants.SentryTagMapSurface, MainCanvasViewType);
            }
        }

        /* The view the map is drawn on: "SurfaceView" or "TextureView" on Android, "Metal" or "GL" on iOS, "GL" elsewhere, or "Canvas" when it does not use GL */
        public string MainCanvasViewType
        {
            get
            {
                if (!MainCanvasView.UseGL || !MainCanvasView.HasGL)
                    return "Canvas";
                if (MainCanvasView.IsSurfaceView)
                    return "SurfaceView";
                if (MainCanvasView.IsMetal)
                    return "Metal";
                return GHApp.IsAndroid ? "TextureView" : "GL";
            }
        }

        // WORKAROUND(WA-WINUI-0008): Swap-chain canvases cannot be transparent or faded
        /* The SurfaceView layer and the Windows swap chain ignore the canvas's opacity */
        private bool FadeWithFadeFrame
        {
            get
            {
#if WINDOWS
                return true;
#else
                return MainCanvasView.IsSurfaceView;
#endif
            }
        }

        /* UI thread only. Null when the main canvas does not use GL; otherwise whether it
           has a live GRContext (ResourceCacheLimit is -1 without one). */
        public bool? MainCanvasGpuContextLive
        {
            get
            {
                if (!UseMainGLCanvas)
                    return null;
                return MainCanvasView.ResourceCacheLimit >= 0;
            }
        }

        public bool UseAuxiliaryGLCanvas
        {
            get { return CommandCanvas.UseGL; }
            set
            {
                // WORKAROUND(WA-WINUI-0008): Swap-chain canvases cannot be transparent or faded
                /* SKGLView is non-transparent on Windows */
                CommandCanvas.UseGL = value;
#if !WINDOWS
                MenuCanvas.UseGL = value;
                TextCanvas.UseGL = value;
#endif
            }
        }

        private int _useSimpleCmdLayout = GHConstants.DefaultSimpleCmdLayout ? 1 : 0;
        public bool UseSimpleCmdLayout
        {
            get 
            {
                return Interlocked.CompareExchange(ref _useSimpleCmdLayout, 0, 0) != 0;
            }
            set
            {
                Interlocked.Exchange(ref _useSimpleCmdLayout, value ? 1 : 0);
                ButtonRowStack.IsVisible = !value;
                SimpleButtonRowStack.IsVisible = value;
            }
        }

        private int _showAltZoomButton;
        public bool ShowAltZoomButton { get { return Interlocked.CompareExchange(ref _showAltZoomButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showAltZoomButton, value ? 1 : 0); } }
        private int _showTravelModeButton;
        public bool ShowTravelModeButton { get { return Interlocked.CompareExchange(ref _showTravelModeButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showTravelModeButton, value ? 1 : 0); } }
        private int _showAutoDigButton;
        public bool ShowAutoDigButton { get { return Interlocked.CompareExchange(ref _showAutoDigButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showAutoDigButton, value ? 1 : 0); } }

        private int _showIgnoreButton;
        public bool ShowIgnoreStoppingButton { get { return Interlocked.CompareExchange(ref _showIgnoreButton, 0, 0) != 0; } set { Interlocked.Exchange(ref _showIgnoreButton, value ? 1 : 0); } }

        private int _showBattery;
        public bool ShowBattery { get { return Interlocked.CompareExchange(ref _showBattery, 0, 0) != 0; } set { Interlocked.Exchange(ref _showBattery, value ? 1 : 0); } }
        private int _warnLowDiskSpace;
        public bool WarnLowDiskSpace { get { return Interlocked.CompareExchange(ref _warnLowDiskSpace, 0, 0) != 0; } set { Interlocked.Exchange(ref _warnLowDiskSpace, value ? 1 : 0); } }

        private int _showFPS;
        public bool ShowFPS { get { return Interlocked.CompareExchange(ref _showFPS, 0, 0) != 0; } set { Interlocked.Exchange(ref _showFPS, value ? 1 : 0); } }

        private int _showMemory;
        public bool ShowMemory { get { return Interlocked.CompareExchange(ref _showMemory, 0, 0) != 0; } set { Interlocked.Exchange(ref _showMemory, value ? 1 : 0); } }

        private int _showZoom;
        public bool ShowZoom { get { return Interlocked.CompareExchange(ref _showZoom, 0, 0) != 0; } set { Interlocked.Exchange(ref _showZoom, value ? 1 : 0); } }

        private int _showRecording = 1;
        public bool ShowRecording { get { return Interlocked.CompareExchange(ref _showRecording, 0, 0) != 0; } set { Interlocked.Exchange(ref _showRecording, value ? 1 : 0); } }

        private double _fps;
        private double FPS { get { return Interlocked.CompareExchange(ref _fps, 0.0, 0.0); } set { Interlocked.Exchange(ref _fps, value); } }

        private long _previousMainFPSCounterValue = 0L;
        private long _previousCommandFPSCounterValue = 0L;

        private Stopwatch _stopWatch = new Stopwatch();
        private Stopwatch _mapUpdateStopWatch = new Stopwatch();

        private int _mapGrid = 0;
        public bool MapGrid { get { return Interlocked.CompareExchange(ref _mapGrid, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapGrid, value ? 1 : 0); } }

        private int _hitPointBars = 0;
        public bool HitPointBars { get { return Interlocked.CompareExchange(ref _hitPointBars, 0, 0) != 0; } set { Interlocked.Exchange(ref _hitPointBars, value ? 1 : 0); } }

        private int _damageFlashOn = GHHealthEffects.DefaultDamageFlash ? 1 : 0;
        public bool DamageFlash { get { return Interlocked.CompareExchange(ref _damageFlashOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _damageFlashOn, value ? 1 : 0); } }

        private int _criticalHealthGlow = GHHealthEffects.DefaultCriticalHealthGlow ? 1 : 0;
        public bool CriticalHealthGlow { get { return Interlocked.CompareExchange(ref _criticalHealthGlow, 0, 0) != 0; } set { Interlocked.Exchange(ref _criticalHealthGlow, value ? 1 : 0); } }

        private int _criticalStatusGlow = GHHealthEffects.DefaultCriticalStatusGlow ? 1 : 0;
        public bool CriticalStatusGlow { get { return Interlocked.CompareExchange(ref _criticalStatusGlow, 0, 0) != 0; } set { Interlocked.Exchange(ref _criticalStatusGlow, value ? 1 : 0); } }

        private int _showOrbEffects = GHHealthEffects.DefaultOrbEffects ? 1 : 0;
        public bool ShowOrbEffects { get { return Interlocked.CompareExchange(ref _showOrbEffects, 0, 0) != 0; } set { Interlocked.Exchange(ref _showOrbEffects, value ? 1 : 0); } }

        private int _showOrbs = 1;
        public bool ShowOrbs { get { return Interlocked.CompareExchange(ref _showOrbs, 0, 0) != 0; } set { Interlocked.Exchange(ref _showOrbs, value ? 1 : 0); } }
        private int _showMaxHealthInOrb = 0;
        public bool ShowMaxHealthInOrb { get { return Interlocked.CompareExchange(ref _showMaxHealthInOrb, 0, 0) != 0; } set { Interlocked.Exchange(ref _showMaxHealthInOrb, value ? 1 : 0); } }
        private int _showMaxManaInOrb = 0;
        public bool ShowMaxManaInOrb { get { return Interlocked.CompareExchange(ref _showMaxManaInOrb, 0, 0) != 0; } set { Interlocked.Exchange(ref _showMaxManaInOrb, value ? 1 : 0); } }
        /* Written on the UI thread from the touch handler, read on the paint thread */
        private int _debugDashboardCollapsed = 0;
        public bool DebugDashboardCollapsed { get { return Interlocked.CompareExchange(ref _debugDashboardCollapsed, 0, 0) != 0; } set { Interlocked.Exchange(ref _debugDashboardCollapsed, value ? 1 : 0); } }
        private int _debugDashboardLogCollapsed = 0;
        public bool DebugDashboardLogCollapsed { get { return Interlocked.CompareExchange(ref _debugDashboardLogCollapsed, 0, 0) != 0; } set { Interlocked.Exchange(ref _debugDashboardLogCollapsed, value ? 1 : 0); } }
        private int _menuDashboardCollapsed = 0;
        public bool MenuDashboardCollapsed { get { return Interlocked.CompareExchange(ref _menuDashboardCollapsed, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuDashboardCollapsed, value ? 1 : 0); } }
        private int _menuDashboardLogCollapsed = 0;
        public bool MenuDashboardLogCollapsed { get { return Interlocked.CompareExchange(ref _menuDashboardLogCollapsed, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuDashboardLogCollapsed, value ? 1 : 0); } }

        private int _playerMark = 0;
        public bool PlayerMark { get { return Interlocked.CompareExchange(ref _playerMark, 0, 0) != 0; } set { Interlocked.Exchange(ref _playerMark, value ? 1 : 0); } }

        private int _monsterTargeting = 0;
        public bool MonsterTargeting { get { return Interlocked.CompareExchange(ref _monsterTargeting, 0, 0) != 0; } set { Interlocked.Exchange(ref _monsterTargeting, value ? 1 : 0); } }

        private int _walkArrows = 0;
        public bool WalkArrows { get { return Interlocked.CompareExchange(ref _walkArrows, 0, 0) != 0; } set { Interlocked.Exchange(ref _walkArrows, value ? 1 : 0); } }

        private int _classicStatusBar = 0;
        public bool ClassicStatusBar
        {
            get { return Interlocked.CompareExchange(ref _classicStatusBar, 0, 0) != 0; }
            set
            {
                int prev = Interlocked.Exchange(ref _classicStatusBar, value ? 1 : 0);
                if (value && prev == 0)
                {
                    GHApp.CurrentGHGame?.SyncStatusWindow();
                }
            }
        }


        private int _desktopStatusBar = 0;
        private int _desktopButtons = 0;
        private int _showScore = 0;
        private int _showXP = 0;
        private int _rightAligned2ndRow = 0;
        private int _menuFadeEffects = 0;
        private int _menuHighFilterQuality = 0;
        private int _menuHighlightedKeys = 0;
        public bool DesktopStatusBar { get { return Interlocked.CompareExchange(ref _desktopStatusBar, 0, 0) != 0; } set { Interlocked.Exchange(ref _desktopStatusBar, value ? 1 : 0); } }
        public bool DesktopButtons
        {
            get 
            {
                return Interlocked.CompareExchange(ref _desktopButtons, 0, 0) != 0;
            }
            set
            {
                int usedValue = value ? 1 : 0;
                bool changed = Interlocked.Exchange(ref _desktopButtons, usedValue) != usedValue;
                if (changed)
                {
                    UpdateAbilityButtonVisibility(value);
                    UpdateButtonAndUISizes();
                }
            }
        }
        public bool MenuFadeEffects { get { return Interlocked.CompareExchange(ref _menuFadeEffects, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuFadeEffects, value ? 1 : 0); } }
        public bool MenuHighFilterQuality { get { return Interlocked.CompareExchange(ref _menuHighFilterQuality, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHighFilterQuality, value ? 1 : 0); } }
        public bool MenuHighlightedKeys { get { return Interlocked.CompareExchange(ref _menuHighlightedKeys, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHighlightedKeys, value ? 1 : 0); } }
        public bool ShowScore { get { return Interlocked.CompareExchange(ref _showScore, 0, 0) != 0; } set { Interlocked.Exchange(ref _showScore, value ? 1 : 0); } }
        public bool ShowXP { get { return Interlocked.CompareExchange(ref _showXP, 0, 0) != 0; } set { Interlocked.Exchange(ref _showXP, value ? 1 : 0); } }
        public bool RightAligned2ndRow { get { return Interlocked.CompareExchange(ref _rightAligned2ndRow, 0, 0) != 0; } set { Interlocked.Exchange(ref _rightAligned2ndRow, value ? 1 : 0); } }

        private int _showPets = 0;
        public bool ShowPets { get { return Interlocked.CompareExchange(ref _showPets, 0, 0) != 0; } set { Interlocked.Exchange(ref _showPets, value ? 1 : 0); } }

        private int _cursorIsOn = 0;
        public bool CursorIsOn 
        { 
            get { return Interlocked.CompareExchange(ref _cursorIsOn, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _cursorIsOn, value ? 1 : 0); }
        }

        private int _showDirections = 0;
        private bool ShowDirections { get { return Interlocked.CompareExchange(ref _showDirections, 0, 0) != 0; } set { Interlocked.Exchange(ref _showDirections, value ? 1 : 0); } }

        private int _showNumberPad = 0;
        private bool ShowNumberPad { get { return Interlocked.CompareExchange(ref _showNumberPad, 0, 0) != 0; } set { Interlocked.Exchange(ref _showNumberPad, value ? 1 : 0); } }

        private int _enableWizardMode = 0;
        public bool EnableWizardMode { get { return Interlocked.CompareExchange(ref _enableWizardMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _enableWizardMode, value ? 1 : 0); } }

        private int _enableCasualMode = 0;
        public bool EnableCasualMode { get { return Interlocked.CompareExchange(ref _enableCasualMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _enableCasualMode, value ? 1 : 0); } }

        private int _enableModernMode = 0;
        public bool EnableModernMode { get { return Interlocked.CompareExchange(ref _enableModernMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _enableModernMode, value ? 1 : 0); } }

        public void SetPrimaryCanvasResourceCacheLimit(long cacheLimit)
        {
            Debug.WriteLine("Primary: ResourceCacheSize was " + MainCanvasView.ResourceCacheLimit);
            MainCanvasView.ResourceCacheLimit = cacheLimit;
            Debug.WriteLine("Primary: ResourceCacheSize requested " + cacheLimit);
        }

        public void SetSecondaryCanvasResourceCacheLimit(long cacheLimit)
        {
            Debug.WriteLine("Secondary: ResourceCacheSize was " + MenuCanvas.ResourceCacheLimit);
            MenuCanvas.ResourceCacheLimit = cacheLimit;
            TextCanvas.ResourceCacheLimit = cacheLimit;
            CommandCanvas.ResourceCacheLimit = cacheLimit;
            Debug.WriteLine("Secondary: ResourceCacheSize requested " + cacheLimit);
        }

        public CacheUsageInfo GetPrimaryCanvasResourceCacheUsage()
        {
            return MainCanvasView.ResourceCacheUsage;
        }

        protected override bool OnBackButtonPressed()
        {
            return true;  
        }

        private void GamePage_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Width))
            {
                ThreadSafeWidth = Width;
            }
            else if (e.PropertyName == nameof(Height))
            {
                ThreadSafeHeight = Height;
            }
        }

        private void GamePage_SizeChanged(object sender, EventArgs e)
        {
            GHApp.MaybeWriteScreenLog("GamePage_SizeChanged");
            ThreadSafeWidth = Width;
            ThreadSafeHeight = Height;
        }

        private int _isResizing;
        private int _resizeVersion;
        private CancellationTokenSource _resizeCts;
        private long _resizeStartTicks;
        public bool IsResizing => Volatile.Read(ref _isResizing) != 0
            && (DateTime.UtcNow.Ticks - Volatile.Read(ref _resizeStartTicks)) < GHConstants.MaxResizingDurationTicks;

        // WORKAROUND(WA-SKIASHARP-0008): SKGLView reports EGL errors while it is being resized
        void DoResizeCanvasUpdatePause()
        {
            /* This is needed especially on Windows while SKGLView is being resized */
            int myVersion = Interlocked.Increment(ref _resizeVersion);

            /* Anomaly check: was the previous flag still set although its deadline had
             * already expired? That means the clearing task never ran, which used to
             * freeze every canvas permanently. It is now harmless (IsResizing is
             * deadline-bounded), but it is worth a breadcrumb so we learn whether it
             * really happens. Routine set/clear traces below go to the log file only:
             * a Windows drag-resize fires this method many times per second and would
             * otherwise flood the Sentry breadcrumb buffer we need for diagnosis. */
            if (Volatile.Read(ref _isResizing) != 0
                && (DateTime.UtcNow.Ticks - Volatile.Read(ref _resizeStartTicks)) >= GHConstants.MaxResizingDurationTicks)
            {
                GHApp.MaybeWriteGHLog("_isResizing was still set past its deadline; the clearing task did not run",
                                      true, GHConstants.SentryGnollHackGeneralCategoryName);
            }

            /* Now the old thread does not modify _isResizing anymore, so safe to switch it on */
            Volatile.Write(ref _resizeStartTicks, DateTime.UtcNow.Ticks);
            Interlocked.Exchange(ref _isResizing, 1);
            GHApp.MaybeWriteScreenLog("_isResizing = 1: " + myVersion);
            var newCts = new CancellationTokenSource();
            var oldCts = Interlocked.Exchange(ref _resizeCts, newCts);

            try
            {
                oldCts?.Cancel();
                oldCts?.Dispose();
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteScreenLog("_isResizing exception oldCts: " + myVersion + ", " + ex.Message);
            }

            try
            {
                var token = newCts.Token;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(150, token);

                        // Only the latest version is allowed to end resizing
                        if (myVersion == Volatile.Read(ref _resizeVersion))
                        {
                            GHApp.MaybeWriteScreenLog("_isResizing = 0: " + myVersion);
                            Interlocked.Exchange(ref _isResizing, 0);
                        }
                    }
                    catch (TaskCanceledException)
                    {
                        GHApp.MaybeWriteScreenLog("_isResizing cancelled: " + myVersion);
                    }
                });
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteScreenLog("_isResizing exception newCts: " + myVersion + ", " + ex.Message);
                Interlocked.Exchange(ref _isResizing, 0);
                newCts.Dispose();
            }
        }

        private void UpdateAbilityButtonVisibility(bool isDesktop)
        {
            lAbilitiesButton.IsVisible = !isDesktop;
            lWornItemsButton.IsVisible = !isDesktop;
            lRowAbilitiesButton.IsVisible = isDesktop;
            lRowWornItemsButton.IsVisible = isDesktop;
            if (isDesktop)
            {
                lRowAbilitiesButton.SetButtonFocus();
            }
            else
            {
                lAbilitiesButton.SetButtonFocus();
            }
        }

        private void NextLabelHandler_PointerExited(object sender, EventArgs e)
        {
            //MoreNextButton.IsVisible = false;
        }

        private async void NextLabelHandler_PointerEntered(object sender, EventArgs e)
        {
            try
            {
                if (!MoreNextButton.IsVisible)
                {
                    MoreNextButton.Opacity = 0;
                    MoreNextButton.IsVisible = true;
#if GNH_MAUI
                    await MoreNextButton.FadeToAsync(1.0);
#else
                    await MoreNextButton.FadeTo(1.0);
#endif
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void PreviousLabelHandler_PointerExited(object sender, EventArgs e)
        {
            //MorePreviousButton.IsVisible = false;
        }

        private async void PreviousLabelHandler_PointerEntered(object sender, EventArgs e)
        {
            try
            {
                if (!MorePreviousButton.IsVisible)
                {
                    MorePreviousButton.Opacity = 0;
                    MorePreviousButton.IsVisible = true;
#if GNH_MAUI
                    await MorePreviousButton.FadeToAsync(1.0);
#else
                    await MorePreviousButton.FadeTo(1.0);
#endif
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        public void SetCharacterClickAction(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetCharacterClickAction, newValue));
        }
        public void SetMetricSystem(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetMetricSystem, newValue));
        }

        public void SetGetPositionArrows(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetGetPositionArrows, newValue));
        }
        public void SetGetPositionLookArrows(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetGetPositionLookArrows, newValue));
        }
        public void SetDiceAsRanges(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetDiceAsRanges, newValue));
        }
        public void SetDamageFormula(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetDamageFormula, newValue));
        }
        public void SetWornShowsEquipment(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetWornShowsEquipment, newValue));
        }
        public void SetNoPetsPreference(bool newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetNoPetsPreference, newValue));
        }
        public void SetAutoDig(bool newValue)
        {
            if (MapAutoDig != newValue)
                ToggleAutoDigButton_BtnClicked(this, EventArgs.Empty); //Need to inform the game, too
        }
        public void SetIgnoreStopping(bool newValue)
        {
            if (MapIgnoreMode != newValue)
                ToggleIgnoreModeButton_BtnClicked(this, EventArgs.Empty); //Need to inform the game, too
        }


        public void SetRightMouseCommand(int newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetRightMouseCommand, newValue));
        }

        public void SetMiddleMouseCommand(int newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetMiddleMouseCommand, newValue));
        }

        public void SetEngraveQuickText(string newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetEngraveQuickText, newValue));
        }

        public void SetEngraveQuickStyle(int newValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetEngraveQuickStyle, newValue));
        }

        public bool PlatformRenderLoopToggled = false;

        private double GetAnimationCounterFrameSpeed(int mapRefreshSetting, bool isMainCanvas)
        {
            int fps = UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting);
            if (!isMainCanvas) /* The auxiliary canvases have their own frame rate */
            {
                //int auxRefreshRate = UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                //int mainFps = UIUtils.GetMainCanvasAnimationFrequency(refreshRateStyle);
                //if (mainFps > 0)
                //    framespeed *= (double)mainFps / (double)auxRefreshRate;
                fps = UIUtils.GetAuxiliaryCanvasAnimationFrequency(mapRefreshSetting);
            }

            /* At normal speed, tile animations take about 30 steps per second, e.g. a step on every other frame at 60 fps,
               every third at 90 fps and every fourth at 120 fps; every frame up to 48 fps, for 45 steps at 45 fps, and two
               steps a frame at 20 fps to get 40 */
            return GHMapFps.GetTileAnimationFrameSpeed(fps, GetAnimationSpeed(mapRefreshSetting));
        }

        /* Main counter runs at the defined Map FPS rate, e.g. 60 fps, 120 fps or 20 fps. It may, however, run at a different speed if the animation system cannot adhere to the full speed. This case is not considered currently. */
        /* General animation counter runs at about 30 fps based on the factor from GetAnimationCounterFrameSpeed applied on the main counter. This counter is intended for tile animations (also found in the legacy Windows version), which are designed to run at this rate so that there are not overly many frames to take memory / to be drawn by the artist. */ 
        /* However, this rate is too low for GUI animations, which need to be run at 60 FPS. Note also that if the main counter runs at a speed different from the intended full speed, then the animation counter runs equally differently as well. */
        
        /* Main counter and general animation counters are incremented on animation system call to UpdateMainCanvas(). Main counter practically measures the calls by the animation system to InvalidateSurface. */
        /* GUI animations such as found item animations (item bounces), death animations (the tile rotates), fading animations etc. are designed to run at 60 fps (specication have arrays just for this rate). These animations are not found in the legacy Windows version, and they require continuous refresh and redraw of the screen, which the legacy Windows version does not do. */
        /* One cannot use here the general animation counter, since it advances too slowly, so you need to use the main counter and adjust it for the GUI animation's target 60 FPS speed */

        /* Side note: */
        /* There is also _mainFPSCounterValue, which is updated on every call to PaintSurface, and it measures the calls to PaintSurface, which may be different from calls to UpdateMainCanvas / InvalidateSurface. */
        /* _mainFPSCounterValue, however, does not necessarily measure how often the map bitmap on the screen is updated, as this depends on further factors than just running through the drawing instructions in PaintSurface. */
        /* One could potentially use StopWatch to determine the necessary counter increments, but this could lead to unnecessarily dropped frames, so we have decided that it is better to advance animations potentially at an uneven speed rather than drop some frames. */

        private double GetMainCounterIncrementMultiplierForGUIAnimations(int mapRefreshSetting)
        {
            return GHMapFps.GetGuiAnimationMultiplier(UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting)) * GetAnimationSpeed(mapRefreshSetting);
        }

        /* How fast animations play: 2 is twice the normal speed, and 1 also where the map frame rate does not offer the
           Animation Speed setting. Replays have their own speed. */
        public double GetAnimationSpeed(int mapRefreshSetting)
        {
            if (PlayingReplay)
                return 1.0;
            double factor = GHMapFps.GetAnimationSpeedFactor(AnimationSpeed, UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting));
            return factor > 0.0 ? factor : 1.0;
        }

        /* Main counter steps per second of animation time: the map frame rate, half of it at double animation speed. The
           main counter itself always counts drawn frames. */
        public float GetAnimationFrequency(int mapRefreshSetting)
        {
            return (float)(UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting) / GetAnimationSpeed(mapRefreshSetting));
        }

        private int _subCounter = 0;
        public long GetAnimationCounterIncrement(int refreshRateStyle, bool isMainCanvas)
        {
            long counter_increment = 1;
            int subCounterMax = 0;
            double framespeed = GetAnimationCounterFrameSpeed(refreshRateStyle, isMainCanvas);
            if (PlayingReplay)
            {
                double rpspeed = GHApp.ReplaySpeed;
                framespeed = framespeed * rpspeed;
            }
            if(framespeed >= 1)
            {
                counter_increment = (long)Math.Round(framespeed);
                subCounterMax = 0;
            }
            else if(framespeed > 0)
            {
                double inverse = 1.0 / framespeed;
                counter_increment = 1L;
                subCounterMax = Math.Max(1, (int)Math.Round(inverse) - 1);
            }
            if(subCounterMax > 0)
            {
                if (_subCounter != subCounterMax)
                    counter_increment = 0; /* otherwise 1 */
                _subCounter++;
                _subCounter = _subCounter % (subCounterMax + 1);
            }
            return counter_increment;
        }

        public void IncrementCounters(int refreshRateStyle, bool isMainCanvas)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            int i;
            long counter_increment = GetAnimationCounterIncrement(refreshRateStyle, isMainCanvas);
            curGame.IncrementCounters(counter_increment);
            long maincountervalue = curGame.MainCounterValue;
            lock (_mapOffsetLock)
            {
                if (_targetClipOn && (maincountervalue < _targetClipStartCounterValue
                    || (double)(maincountervalue - _targetClipStartCounterValue) > _targetClipPanTime))
                {
                    _targetClipOn = false;
                    _mapOffsetX = 0;
                    _mapOffsetY = 0;
                }

                if (_targetClipOn && _targetClipPanTime > 0)
                {
                    float panProgress = (float)((double)(maincountervalue - _targetClipStartCounterValue) / _targetClipPanTime);
                    _mapOffsetX = _originMapOffsetWithNewClipX * Math.Max(0.0f, 1.0f - panProgress);
                    _mapOffsetY = _originMapOffsetWithNewClipY * Math.Max(0.0f, 1.0f - panProgress);
                }
            }

            lock (_floatingTextLock)
            {
                for (i = _floatingTexts.Count - 1; i >= 0 && i < _floatingTexts.Count; i--)
                {
                    if (_floatingTexts[i].IsFinished(maincountervalue))
                        _floatingTexts.RemoveAt(i);
                }
            }

            lock (_conditionTextLock)
            {
                for (i = _conditionTexts.Count - 1; i >= 0 && i < _conditionTexts.Count; i--)
                {
                    if (_conditionTexts[i].IsFinished(maincountervalue))
                        _conditionTexts.RemoveAt(i);
                }
            }

            lock (_guiEffectLock)
            {
                for (i = _guiEffects.Count - 1; i >= 0 && i < _guiEffects.Count; i--)
                {
                    if (_guiEffects[i].IsFinished(maincountervalue))
                        _guiEffects.RemoveAt(i);
                }
            }

            lock (_screenTextLock)
            {
                if (_screenText != null && _screenText.IsFinished(maincountervalue))
                    _screenText = null;
            }
        }

        private /*async*/ void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            RefreshScreen = true;

            if (PlatformRenderLoopToggled)
            {
                PlatformRenderLoopToggled = false;
                if (GHApp.UsePlatformRenderLoop)
                    StopMainCanvasAnimation(true);
                else
                    StartMainCanvasAnimation(true);
            }

            if (!PlayingReplay)
            {
                GameMenuButton.IsEnabled = true;
                //SimpleGameMenuButton.IsEnabled = true;
                lMoreButton.IsEnabled = true;
            }

            if (_isFirstAppearance)
            {
                _isFirstAppearance = false;
            }
        }

        public bool MainPageBackgroundNeedsUpdate { get; set; }

        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
            {
                MessagePopup.ClosePopup();
            }
            else if (MoreCommandsGrid.IsVisible)
            {
                MoreCommandsGrid.IsVisible = false;
                MoreCommandsFilterEntry.Text = "";
                MoreCommandsFilterEntry.Unfocus();
                MoreCommandsFilterEntry.IsEnabled = false;
                //MainGrid.IsVisible = true;
                IsMainCanvasOn = true;
                UpdateMoreNextPrevButtonVisibility(true, true);
                StopCommandCanvasAnimation();
                RefreshScreen = true;
                StartMainCanvasAnimation();
            }
            else if (GetLineGrid.IsVisible)
            {
                /* At a wish Back is the red X, confirmation included */
                if (GetLineCloseButton.IsVisible)
                    await ConfirmGetLineCloseAsync();
                else
                    GetLineCancelButton_Clicked(sender, e);
            }
            else if (PopupGrid.IsVisible)
            {
                PopupOkButton_Clicked(sender, e);
            }
            else if (YnGrid.IsVisible)
            {
                LabeledImageButton btn;
                if (FourthButton.IsVisible)
                    btn = FourthButton;
                else if (ThirdButton.IsVisible)
                    btn = ThirdButton;
                else if (SecondButton.IsVisible)
                    btn = SecondButton;
                else if (FirstButton.IsVisible)
                    btn = FirstButton;
                else
                    btn = ZeroButton;
                YnButton_Clicked(btn, e);
            }
            else if (TextGrid.IsVisible)
            {
                GenericButton_Clicked(sender, e, GHConstants.CancelChar);
                TextGrid.IsVisible = false;
                //MainGrid.IsVisible = true;
                IsMainCanvasOn = true;
                StopTextCanvasAnimation();
                RefreshScreen = true;
                StartMainCanvasAnimation();
            }
            else if (MenuGrid.IsVisible)
            {
                GHGame curGame = GHApp.CurrentGHGame;
                GHWindow origWindow;
                if (MenuCanvas.PublishedWindow.PublishedFrom == null)
                    curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, (GHWindow)null, new List<GHMenuItem>(), true));
                else if (MenuCanvas.PublishedWindow.PublishedFrom.TryGetTarget(out origWindow))
                    curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, origWindow, new List<GHMenuItem>(), true));
                else
                    curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, null, new List<GHMenuItem>(), true));
                MenuGrid.IsVisible = false;
                //MainGrid.IsVisible = true;
                IsMainCanvasOn = true;
                StopMenuCanvasAnimation();
                RefreshScreen = true;
                StartMainCanvasAnimation();
            }
            else
            {
                var menu = new GameMenuPage(this);
                SendRequestForTallyRealTime();
                await GHApp.PushModalPageAsync(menu);
            }

            return false;
        }
        public async Task ShowGameMenu()
        {
            var menu = new GameMenuPage(this);
            SendRequestForTallyRealTime();
            await GHApp.PushModalPageAsync(menu);
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            PropertyChanged -= GamePage_PropertyChanged;
            SizeChanged -= GamePage_SizeChanged;

            GHApp.BackButtonPressed -= BackButtonPressed;
            RefreshScreen = false;
            ResetGamepadRoutingState(true);

            /* Page lifecycle event; runs on the UI thread */
            if (!_performanceSuiteMode)
            {
                try
                {
                    Preferences.Set("MapFontSize", Math.Max(GHConstants.MinimumMapFontSize, MapFontSize));
                    Preferences.Set("MapFontAlternateSize", Math.Max(GHConstants.MinimumMapFontSize, MapFontAlternateSize));
                    Preferences.Set("MapFontMiniRelativeSize", Math.Min(GHConstants.MaximumMapMiniRelativeFontSize, Math.Max(GHConstants.MinimumMapMiniRelativeFontSize, MapFontMiniRelativeSize)));
                    lock (_mapOffsetLock)
                    {
                        Preferences.Set("MapMiniOffsetX", _mapMiniOffsetX);
                        Preferences.Set("MapMiniOffsetY", _mapMiniOffsetY);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        public double CurrentPageWidth { get { return _currentPageWidth; } }
        public double CurrentPageHeight { get { return _currentPageHeight; } }

        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;

        //private readonly object _isLandScapeLock = new object();
        private int _isLandScape = 0;
        public bool IsLandscape { get { return Interlocked.CompareExchange(ref _isLandScape, 0, 0) != 0; } set { Interlocked.Exchange(ref _isLandScape, value ? 1 : 0); } }

        protected override void OnSizeAllocated(double width, double height)
        {
            bool needUpdate = width != _currentPageWidth || height != _currentPageHeight;
            bool keepMenuScroll = width == _currentPageWidth;
            if (needUpdate)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;
                IsLandscape = width > height;

                GHApp.MaybeWriteScreenLog("OnSizeAllocated");
                DoResizeCanvasUpdatePause();
            }

            base.OnSizeAllocated(width, height);

            if (needUpdate)
            {
                if (TipView.IsVisible)
                    TipView.InvalidateSurface();

                UpdateButtonAndUISizes(keepMenuScroll);
                IsSizeAllocatedProcessed = true;
                PostScreenCornerRefresh();
            }
        }

        /* The corners the HUD avoids, and for the Debug outline the corners detected whether or not the HUD avoids them.
           Immutable; written on the UI thread, read once per frame by the paint thread */
        private GHScreenCornerModel _screenCornerModel = GHScreenCornerModel.Empty;
        private GHScreenCornerModel _detectedCornerModel = GHScreenCornerModel.Empty;

        /* Unnarrowed size of StandardReferenceButton in dp, 0 when the bar is not narrowed; the paint thread then reads
           the button itself */
        private double _referenceButtonWidth = 0;
        private double _referenceButtonHeight = 0;
        public double ReferenceButtonWidth { get { return Interlocked.CompareExchange(ref _referenceButtonWidth, 0.0, 0.0); } private set { Interlocked.Exchange(ref _referenceButtonWidth, value); } }
        public double ReferenceButtonHeight { get { return Interlocked.CompareExchange(ref _referenceButtonHeight, 0.0, 0.0); } private set { Interlocked.Exchange(ref _referenceButtonHeight, value); } }

        /* Measures the bottom bar's labels; UI thread only */
        private readonly GHSkiaFontPaint _cornerLabelMeasurePaint = new GHSkiaFontPaint();

        /* Rebuilds the corner models and lays the page out again if the HUD's corners changed; UI thread */
        public void RefreshScreenCorners()
        {
            if (UpdateScreenCornerModels())
                UpdateButtonAndUISizes(true);
        }

        /* Rebuilds both corner models from the platform's report; true when the HUD's model changed. UI thread */
        private bool UpdateScreenCornerModels()
        {
            GHDisplayCornerInfo info;
            GHScreenCorners.TryGetDisplayCornerInfo(this, out info);
            GHScreenCornerModel model = GHScreenCorners.BuildModel(info, GHApp.AvoidRoundedCorners);
            GHScreenCornerModel detected = GHScreenCorners.BuildModel(info, true);
            if (!detected.Equals(Volatile.Read(ref _detectedCornerModel)))
                Volatile.Write(ref _detectedCornerModel, detected);
            if (model.Equals(Volatile.Read(ref _screenCornerModel)))
                return false;
            Volatile.Write(ref _screenCornerModel, model);
            return true;
        }

        /* Android can deliver the window insets after the size, so the corners are read again once the layout pass ends */
        private void PostScreenCornerRefresh()
        {
            Action refresh = () =>
            {
                try
                {
                    RefreshScreenCorners();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            };
#if GNH_MAUI
            if (Dispatcher != null)
                Dispatcher.Dispatch(refresh);
#else
            Device.BeginInvokeOnMainThread(refresh);
#endif
        }

        /* The modern status bar's first row's shifts in canvas pixels, from the geometry PaintMainGamePage draws it with */
        private static void GetStatusBarFirstRowCornerShiftPx(GHScreenCornerModel model, float inverseCanvasScale, float customScale, double canvasViewWidth, double canvasViewHeight,
            out float leftPx, out float rightPx)
        {
            leftPx = 0f;
            rightPx = 0f;
            if (model == null || model.IsEmpty || inverseCanvasScale <= 0f)
                return;
            float statusbarheight = UIUtils.CalculateStatusBarSkiaHeight(inverseCanvasScale, customScale, canvasViewWidth, canvasViewHeight);
            float rowheight = (statusbarheight - GHConstants.StatusBarVerticalMargin * 2 - GHConstants.StatusBarRowMargin) / 2;
            GetStatusBarRowCornerShiftPx(model, inverseCanvasScale, GHConstants.StatusBarVerticalMargin, rowheight, (float)canvasViewHeight * inverseCanvasScale,
                out leftPx, out rightPx);
        }

        /* Left and right padding in dp that keeps the bottom bar's outermost labels clear of the bottom corners. Each pass
           sizes the buttons with the previous pass's padding, since narrower buttons move their labels outward and down */
        private void GetButtonRowCornerPadding(GHScreenCornerModel model, double width, double height, bool usingDesktopButtons, bool usingSimpleCmdLayout,
            bool showShortcuts, int stoneButtonRows, float inverseCanvasScale, float customScale, out double paddingLeft, out double paddingRight)
        {
            paddingLeft = 0;
            paddingRight = 0;
            if (model == null || model.IsEmpty)
                return;

            int pass;
            for (pass = 0; pass < 2; pass++)
            {
                double left, right;
                GetButtonRowCornerShifts(model, width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, stoneButtonRows,
                    inverseCanvasScale, customScale, paddingLeft + paddingRight, out left, out right);
                paddingLeft = Math.Max(paddingLeft, left);
                paddingRight = Math.Max(paddingRight, right);
                if (paddingLeft + paddingRight <= 0)
                    break;
            }
        }

        /* Shifts in dp that the bottom bar's outermost labels need when the bar's buttons are sized for a row narrowed by
           rowWidthReduction and centered in it */
        private void GetButtonRowCornerShifts(GHScreenCornerModel model, double width, double height, bool usingDesktopButtons, bool usingSimpleCmdLayout,
            bool showShortcuts, int stoneButtonRows, float inverseCanvasScale, float customScale, double rowWidthReduction, out double left, out double right)
        {
            left = 0;
            right = 0;
            LabeledImageButton refButton = usingSimpleCmdLayout ? lSimpleInventoryButton : lInventoryButton;
            double imgWidth, imgHeight, fontSize, gridWidth, gridHeight;
            LabeledImageButton.CalculateGridSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, stoneButtonRows, inverseCanvasScale, customScale,
                refButton.LandscapeButtonsInRow, refButton.PortraitButtonsInRow, refButton.LargerFont, rowWidthReduction,
                out imgWidth, out imgHeight, out fontSize, out gridWidth, out gridHeight);
            double availableWidth = width - rowWidthReduction;

            if (usingDesktopButtons)
            {
                /* At the grid's ends, 2 dp above its bottom */
                AddButtonRowLabelShift(model, lRowAbilitiesButton, true, 0, 2, gridWidth, fontSize, showShortcuts, ref left);
                AddButtonRowLabelShift(model, lRowWornItemsButton, false, 0, 2, gridWidth, fontSize, showShortcuts, ref right);
            }
            else if (usingSimpleCmdLayout)
            {
                int n = SimpleCmdGrid.Children.Count;
                if (n > 0)
                {
                    double gap = Math.Max(0, (availableWidth - (n * gridWidth + (n - 1) * 6)) / 2);
                    AddButtonRowLabelShift(model, SimpleCmdGrid.Children[0] as LabeledImageButton, true, gap, 0, gridWidth, fontSize, showShortcuts, ref left);
                    AddButtonRowLabelShift(model, SimpleCmdGrid.Children[n - 1] as LabeledImageButton, false, gap, 0, gridWidth, fontSize, showShortcuts, ref right);
                }
            }
            else
            {
                int nUpper = UpperCmdGrid.Children.Count;
                int nLower = LowerCmdGrid.Children.Count;
                if (nUpper > 0 && nLower > 0)
                {
                    bool useTwoRows = UIUtils.UseTwoButtonRows(width, height, gridWidth, usingDesktopButtons, usingSimpleCmdLayout, rowWidthReduction);
                    if (useTwoRows)
                    {
                        /* The lower row at the bottom, the upper row one button and 6 dp above it */
                        double lowerGap = Math.Max(0, (availableWidth - (nLower * gridWidth + (nLower - 1) * 6)) / 2);
                        double upperGap = Math.Max(0, (availableWidth - (nUpper * gridWidth + (nUpper - 1) * 6)) / 2);
                        AddButtonRowLabelShift(model, LowerCmdGrid.Children[0] as LabeledImageButton, true, lowerGap, 0, gridWidth, fontSize, showShortcuts, ref left);
                        AddButtonRowLabelShift(model, LowerCmdGrid.Children[nLower - 1] as LabeledImageButton, false, lowerGap, 0, gridWidth, fontSize, showShortcuts, ref right);
                        AddButtonRowLabelShift(model, UpperCmdGrid.Children[0] as LabeledImageButton, true, upperGap, gridHeight + 6, gridWidth, fontSize, showShortcuts, ref left);
                        AddButtonRowLabelShift(model, UpperCmdGrid.Children[nUpper - 1] as LabeledImageButton, false, upperGap, gridHeight + 6, gridWidth, fontSize, showShortcuts, ref right);
                    }
                    else
                    {
                        /* The upper row's buttons on the left, the lower row's on the right */
                        int n = nUpper + nLower;
                        double gap = Math.Max(0, (availableWidth - (n * gridWidth + (n - 1) * 6)) / 2);
                        AddButtonRowLabelShift(model, UpperCmdGrid.Children[0] as LabeledImageButton, true, gap, 0, gridWidth, fontSize, showShortcuts, ref left);
                        AddButtonRowLabelShift(model, LowerCmdGrid.Children[nLower - 1] as LabeledImageButton, false, gap, 0, gridWidth, fontSize, showShortcuts, ref right);
                    }
                }
            }
        }

        /* Raises shift to what a bar button's label needs at a bottom corner. sideGap is the button's distance from the
           bar's side and bottomOffset its distance from the bar's bottom, both in dp */
        private void AddButtonRowLabelShift(GHScreenCornerModel model, LabeledImageButton button, bool isLeft, double sideGap, double bottomOffset,
            double buttonWidth, double fontSize, bool showShortcuts, ref double shift)
        {
            if (button == null || fontSize <= 0)
                return;
            _cornerLabelMeasurePaint.Typeface = GHApp.LatoRegular;
            _cornerLabelMeasurePaint.TextSize = (float)fontSize;
            string text = button.LblText;
            double labelWidth = string.IsNullOrEmpty(text) ? 0 : _cornerLabelMeasurePaint.MeasureText(text);
            double lineHeight = _cornerLabelMeasurePaint.FontSpacing;
            double descent = Math.Max(0, _cornerLabelMeasurePaint.FontMetrics.Descent);
            /* The label's line ends at the button's bottom, above the shortcut row when shortcuts are shown; its letters
               end at the baseline, one descent above the line's bottom */
            double labelBaseline = bottomOffset + (showShortcuts ? lineHeight : 0) + descent;
            double existingInset = sideGap + Math.Max(0, (buttonWidth - labelWidth) / 2);
            double labelShift = model.ShiftAlongX(isLeft ? ScreenCornerPosition.BottomLeft : ScreenCornerPosition.BottomRight, (float)labelBaseline, (float)existingInset);
            if (labelShift > shift)
                shift = labelShift;
        }

        public void UpdateButtonAndUISizes()
        {
            UpdateButtonAndUISizes(false);
        }

        /* The width of LoadingStack, the loading screen's box in GamePage.xaml, at 100% */
        private const double LoadingStackWidth = 360.0;

        private void UpdateButtonAndUISizes(bool keepMenuScroll)
        {
            double width = _currentPageWidth;
            double height = _currentPageHeight;
            if (width == 0 || height == 0)
                return;

            UpdateScreenCornerModels();
            GHScreenCornerModel cornerModel = Volatile.Read(ref _screenCornerModel);

            bool usingDesktopButtons = DesktopButtons;
            bool usingSimpleCmdLayout = UseSimpleCmdLayout;
            bool showShortcuts = GHApp.ShowKeyboardShortcuts;
            float inverseCanvasScale = GHApp.DisplayDensity;
            float customScale = GHApp.CustomScreenScale;
            ButtonGridStats buttonStats = OrderStoneButtons(width, height);

            /* The loading box at the Screen Scale, capped so that it fits the width with 10 DIP on each side */
            double loadingScale = GHScreenScaleMath.CapScale(customScale, GHScreenScaleMath.LargestFittingScale(width, 20.0, LoadingStackWidth));
            LoadingStack.WidthRequest = LoadingStackWidth * loadingScale;
            LoadingStack.HeightRequest = 150 * loadingScale;
            LoadingStack.Spacing = 6 * loadingScale;
            LoadingLabel.FontSize = 36 * loadingScale;
            LoadingDetailsLabel.FontSize = 14 * loadingScale;
            LoadingProgressBar.Margin = new Thickness(0, 10 * loadingScale);

            GameMenuButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ESCButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleAutoCenterModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            LookModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleTravelModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleIgnoreModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleAutoDigButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleZoomMiniButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleZoomAlternateButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);

#if GNH_MAUI
            YnWidthGrid.MaximumWidthRequest = 600 * customScale;
            PopupWidthGrid.MaximumWidthRequest = 600 * customScale;
            GetLineWidthGrid.MaximumWidthRequest = 440 * customScale;
            GetLineFrame.Padding = new Thickness(12 * customScale);
            MenuCountWidthGrid.MaximumWidthRequest = 360 * customScale;
            MenuCountFrame.Padding = new Thickness(12 * customScale);
#else
            YnWidthGrid.WidthRequest = 600 * customScale;
            PopupWidthGrid.WidthRequest = 600 * customScale;
            GetLineWidthGrid.WidthRequest = 440 * customScale;
            MenuCountWidthGrid.WidthRequest = 360 * customScale;
#endif
            YnTitleLabel.FontSize = 22 * customScale;
            YnQuestionLabel.FontSize = 19 * customScale;
            YnImage.WidthRequest = 32 * customScale;
            YnImage.HeightRequest = 48 * customScale;
            ZeroButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            FirstButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            SecondButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            ThirdButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            FourthButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);

            PopupTitleLabel.FontSize = 20 * customScale;
            PopupLabel.FontSize = 16 * customScale;
            PopupImage.WidthRequest = 32 * customScale;
            PopupImage.HeightRequest = 48 * customScale;
            PopupOkButton.FontSize = 19 * customScale;
            PopupOkButton.WidthRequest = 170 * customScale;
            PopupOkButton.HeightRequest = 60 * customScale;

            MessagePopup.UpdateScreenScale(width, height, customScale);

            GetLineCaption.FontSize = 20 * customScale;
            GetLineEntryText.FontSize = 20 * customScale;
            UpdateGetLineEntryWidth();
            GetLineQuestionMarkButton.FontSize = 18 * customScale;
            GetLineQuestionMarkButton.WidthRequest = 50 * customScale;
            GetLineQuestionMarkButton.HeightRequest = 50 * customScale;
            GetLineKeyboardButton.FontSize = 16 * customScale;
            GetLineKeyboardButton.WidthRequest = 50 * customScale;
            GetLineKeyboardButton.HeightRequest = 50 * customScale;
            GetLineAutoComplete.FontSize = 18 * customScale;
            GetLineErrorLabel.FontSize = 16 * customScale;
            GetLineButtonGrid.WidthRequest = 360 * customScale;
            GetLineButtonRowDefinition.Height = 65 * customScale;
            GetLineOkButton.FontSize = 19 * customScale;
            GetLineOkButton.WidthRequest = 135 * customScale;
            GetLineOkButton.HeightRequest = 60 * customScale;
            GetLineCancelButton.FontSize = 19 * customScale;
            GetLineCancelButton.WidthRequest = 135 * customScale;
            GetLineCancelButton.HeightRequest = 60 * customScale;

            MenuCountCaption.FontSize = 20 * customScale;
            CountPicker.FontSize = 15 * customScale;
            CountPicker.WidthRequest = 180 * customScale;
            MenuCountEntry.FontSize = 15 * customScale;
            MenuCountEntry.WidthRequest = 180 * customScale;
            MenuCountButtonGrid.WidthRequest = 360 * customScale;
            MenuCountButtonRowDefinition.Height = 65 * customScale;
            MenuCountOkButton.FontSize = 19 * customScale;
            MenuCountOkButton.WidthRequest = 135 * customScale;
            MenuCountOkButton.HeightRequest = 60 * customScale;
            MenuCountCancelButton.FontSize = 19 * customScale;
            MenuCountCancelButton.WidthRequest = 135 * customScale;
            MenuCountCancelButton.HeightRequest = 60 * customScale;

            /* The bottom bar's own buttons share the row narrowed by its corner padding */
            double barPaddingLeft, barPaddingRight;
            GetButtonRowCornerPadding(cornerModel, width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows,
                inverseCanvasScale, customScale, out barPaddingLeft, out barPaddingRight);
            double rowWidthReduction = barPaddingLeft + barPaddingRight;

            foreach (View v in UpperCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale, rowWidthReduction);
            }
            foreach (View v in LowerCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale, rowWidthReduction);
            }
            foreach (View v in SimpleCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale, rowWidthReduction);
            }

            LabeledImageButton firstchild = (LabeledImageButton)UpperCmdGrid.Children[0];
            UpperCmdGrid.HeightRequest = firstchild.GridHeight;
            LowerCmdGrid.HeightRequest = firstchild.GridHeight;

            LabeledImageButton simplefirstchild = (LabeledImageButton)SimpleCmdGrid.Children[0];
            SimpleCmdGrid.HeightRequest = simplefirstchild.GridHeight;

            lAbilitiesButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            lWornItemsButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            lRowAbilitiesButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale, rowWidthReduction);
            lRowWornItemsButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale, rowWidthReduction);
            ButtonRowGrid.Padding = new Thickness(barPaddingLeft, 0, barPaddingRight, 0);

            /* The HUD drawn on the canvas keeps the reference button's size from before the bar was narrowed */
            if (rowWidthReduction > 0)
            {
                LabeledImageButton refButton = StandardReferenceButton;
                double refImgWidth, refImgHeight, refFontSize, refGridWidth, refGridHeight;
                LabeledImageButton.CalculateGridSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale,
                    refButton.LandscapeButtonsInRow, refButton.PortraitButtonsInRow, refButton.LargerFont, 0,
                    out refImgWidth, out refImgHeight, out refFontSize, out refGridWidth, out refGridHeight);
                ReferenceButtonWidth = refGridWidth;
                ReferenceButtonHeight = refGridHeight;
            }
            else
            {
                ReferenceButtonWidth = 0;
                ReferenceButtonHeight = 0;
            }

            //double statusbarheight = GetStatusBarHeight(); /* Requires lInventoryButton size having set to determine scaling */
            double statusbarheight = GetStatusBarHeightEx2(inverseCanvasScale, customScale, width, height); // GetStatusBarHeightEx(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            lAbilitiesButton.HeightRequest = statusbarheight;
            lWornItemsButton.HeightRequest = statusbarheight;

            /* The tap targets over the status bar follow its first row; the stone buttons clear the top-right corner */
            float statusRowLeftPx, statusRowRightPx;
            GetStatusBarFirstRowCornerShiftPx(cornerModel, inverseCanvasScale, customScale, width, height, out statusRowLeftPx, out statusRowRightPx);
            double statusRowLeft = inverseCanvasScale > 0 ? statusRowLeftPx / inverseCanvasScale : 0;
            double statusRowRight = inverseCanvasScale > 0 ? statusRowRightPx / inverseCanvasScale : 0;
            lAbilitiesButton.Margin = new Thickness(statusRowLeft, 2, 0, 2);
            lWornItemsButton.Margin = new Thickness(0, 2, statusRowRight, 2);
            double stoneButtonsRight = cornerModel.ShiftAlongX(ScreenCornerPosition.TopRight, (float)statusbarheight, 0f);
            StoneButtonGrid.Margin = new Thickness(0, statusbarheight, stoneButtonsRight, 0);
            //UpperCmdLayout.Margin = new Thickness(0, statusbarheight, 0, 0);
            //SimpleUpperCmdLayout.Margin = new Thickness(0, statusbarheight, 0, 0);

            MenuHeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(MenuBackground.BorderStyle, width, height);
            MenuCloseGrid.Margin = UIUtils.GetFooterMarginWithBorder(MenuBackground.BorderStyle, width, height);
            Thickness smallthick = UIUtils.GetSmallBorderThickness(width, height, 1.5);
            TextCanvas.Margin = smallthick;
            TextWindowGlyphImage.Margin = smallthick;
            Thickness subthick = smallthick;
            subthick.Top = MenuSubtitleLabel.Margin.Top;
            subthick.Bottom = MenuSubtitleLabel.Margin.Bottom;
            MenuSubtitleLabel.Margin = subthick;
            Thickness glyphthick = smallthick;
            glyphthick.Top = MenuWindowGlyphImage.Margin.Top;
            glyphthick.Bottom = MenuWindowGlyphImage.Margin.Bottom;
            MenuWindowGlyphImage.Margin = glyphthick;
            double buttonSize = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, width, height);
            MenuFlipButton.WidthRequest = buttonSize;
            //MenuFlipButton.HeightRequest = buttonSize;
            MenuStashAllButton.WidthRequest = buttonSize;
            MenuSelectAllButton.WidthRequest = buttonSize;

            lock (_statusOffsetLock)
            {
                _statusOffsetY = 0;
            }
            lock (_messageScrollLock)
            {
                _messageScrollOffset = 0;
                InterlockedMessageScrollOffset = _messageScrollOffset;
            }
            lock (_menuScrollLock)
            {
                if (keepMenuScroll)
                {
                    /* Item rows are laid out by width; an offset past the new bottom limit springs back in UpdateMenuCanvas */
                    _menuScrollSpeed = 0;
                    _menuScrollSpeedOn = true;
                    _menuScrollSpeedReleaseStamp = DateTime.Now;
                }
                else
                {
                    _menuScrollOffset = 0;
                    InterlockedMenuScrollOffset = _menuScrollOffset;
                }
                _menuEquipmentScrollOffset = 0;
                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
            }
            lock (_menuPositionLock)
            {
                Array.Clear(_savedMenuScrollOffset, 0, _savedMenuScrollOffset.Length);
                Array.Clear(_savedMenuEquipmentScrollOffset, 0, _savedMenuEquipmentScrollOffset.Length);
                ClearSavedMenuGamepadFocus();
            }
            lock (_textScrollLock)
            {
                _textScrollOffset = 0;
                InterlockedTextScrollOffset = _textScrollOffset;
            }

            bool useTwoRows = UIUtils.UseTwoButtonRows(width, height, lInventoryButton.GridWidth, usingDesktopButtons, usingSimpleCmdLayout, rowWidthReduction);
            if (!useTwoRows)
            {
                /* One row */
                ButtonRowStack.Orientation = StackOrientation.Horizontal;
                SimpleButtonRowStack.Orientation = StackOrientation.Horizontal;
            }
            else
            {
                /* Two rows */
                ButtonRowStack.Orientation = StackOrientation.Vertical;
                SimpleButtonRowStack.Orientation = StackOrientation.Vertical;
            }

            RefreshMenuRowCounts = true;
            RefreshMsgHistoryRowCounts = true;
        }

        public struct ButtonGridStats
        {
            public int Columns;
            public int Rows;
            public int Buttons;

            public ButtonGridStats(int columns, int rows, int buttons)
            {
                Columns = columns;
                Rows = rows;
                Buttons = buttons;
            }
        }

        private ButtonGridStats CalculateStoneButtonGridSize(double width, double height)
        {
            bool isLandscape = width > height;
            bool isWideLandscape = width > GHConstants.WideLandscapeThreshold * height;
            int visibleButtons = 5;
            if (ShowAltZoomButton)
                visibleButtons++;
            if (ShowTravelModeButton)
                visibleButtons++;
            if (ShowAutoDigButton)
                visibleButtons++;
            if (ShowIgnoreStoppingButton)
                visibleButtons++;
            int noOfColumns = isWideLandscape ? (visibleButtons + 1) / 2 : visibleButtons <= 6 ? 2 : 3;
            int noOfRows = isWideLandscape ? 2 : isLandscape ? 3 : Math.Min(5, visibleButtons - 1);
            return new ButtonGridStats(noOfColumns, noOfRows, visibleButtons);
        }

        /* Per stone grid row, columns from its leftmost button to the right edge; 0 if empty */
        private int[] _stoneButtonRowSpans = new int[0];

        /* Canvas x of the leftmost stone button in the rows overlapping the band; grid values in dp, 6 dp grid spacing */
        private static float GetStoneButtonsLeftLimit(float bandTop, float bandBottom, float canvaswidth, float scale,
            double gridX, double gridY, double gridWidth, double buttonWidth, double buttonHeight, int[] rowSpans)
        {
            if (gridWidth <= 0)
                return canvaswidth;
            if (rowSpans == null || rowSpans.Length == 0)
                return (float)gridX * scale;

            float gridRight = (float)(gridX + gridWidth) * scale;
            float limit = canvaswidth;
            int r;
            for (r = 0; r < rowSpans.Length; r++)
            {
                int n = rowSpans[r];
                if (n <= 0)
                    continue;
                float rowTop = (float)(gridY + r * (buttonHeight + 6.0)) * scale;
                float rowBottom = rowTop + (float)buttonHeight * scale;
                if (rowBottom <= bandTop || rowTop >= bandBottom)
                    continue;
                float rowLeft = gridRight - (float)(n * buttonWidth + (n - 1) * 6.0) * scale;
                if (rowLeft < limit)
                    limit = rowLeft;
            }
            return limit;
        }

        private ButtonGridStats OrderStoneButtons(double width, double height)
        {
            if (width == 0 || height == 0)
                return new ButtonGridStats(1, 1, 0);
            bool isLandscape = width > height;
            bool isWideLandscape = width > GHConstants.WideLandscapeThreshold * height;
            int visibleButtons = 5;
            GameMenuButton.IsVisible = true;
            ESCButton.IsVisible = true;
            ToggleAutoCenterModeButton.IsVisible = true;
            ToggleZoomMiniButton.IsVisible = true;
            LookModeButton.IsVisible = true;

            bool isAltZoomVisible = false;
            bool isTravelModeVisible = false;
            if (ShowAltZoomButton)
            {
                isAltZoomVisible = true;
                ToggleZoomAlternateButton.IsVisible = true;
                visibleButtons++;
            }
            else
            {
                ToggleZoomAlternateButton.IsVisible = false;
            }
            if (ShowTravelModeButton)
            {
                isTravelModeVisible = true;
                ToggleTravelModeButton.IsVisible = true;
                visibleButtons++;
            }
            else
            {
                ToggleTravelModeButton.IsVisible = false;
            }

            bool isAutoDigVisible = false;
            bool isIgnoreVisible = false;
            if (ShowAutoDigButton)
            {
                isAutoDigVisible = true;
                ToggleAutoDigButton.IsVisible = true;
                visibleButtons++;
            }
            else
            {
                ToggleAutoDigButton.IsVisible = false;
            }

            if (ShowIgnoreStoppingButton)
            {
                isIgnoreVisible = true;
                ToggleIgnoreModeButton.IsVisible = true;
                visibleButtons++;
            }
            else
            {
                ToggleIgnoreModeButton.IsVisible = false;
            }


            int noOfColumns = isWideLandscape ? (visibleButtons + 1) / 2 : visibleButtons <= 6 ? 2 : 3;
            int noOfRows = isWideLandscape ? 2 : isLandscape ? 3 : Math.Min(5, visibleButtons - 1);

            bool[,] populated = new bool[noOfColumns, noOfRows];

            StoneButtonGrid.RowDefinitions.Clear();
            StoneButtonGrid.ColumnDefinitions.Clear();
            for (int i = 0; i < noOfRows; i++)
            {
                StoneButtonGrid.RowDefinitions.Add(new RowDefinition());
            }
            for (int i = 0; i < noOfColumns; i++)
            {
                StoneButtonGrid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            List<SimpleImageButton> dynamicallyPlacedList = new List<SimpleImageButton>();
            /* Game menu is always top left */
            Grid.SetColumn(GameMenuButton, 0);
            Grid.SetRow(GameMenuButton, 0);
            populated[0, 0] = true;

            /* ESC button is always right of game menu */
            Grid.SetColumn(ESCButton, 1);
            Grid.SetRow(ESCButton, 0);
            populated[1, 0] = true;

            int autoCenterX = -1, autoCenterY = -1;
            int mapMiniX = -1, mapMiniY = -1;
            int lookX = -1, lookY = -1;
            bool dynamicLookPlacement = false;

            {
                bool autoCenterPlaced = false;
                /* Minimap is place all the way to the right, and topmost row if there are only two rows, otherwise second topmost row */
                if (noOfColumns > 2)
                {
                    if (noOfRows > 2) /* We have space for alt zoom or look mode below */
                    {
                        mapMiniX = noOfColumns - 1;
                        mapMiniY = 1;

                        /* In this case, autocenter goes above minimap */
                        autoCenterPlaced = true;
                        autoCenterX = noOfColumns - 1;
                        autoCenterY = 0;
                        Grid.SetColumn(ToggleAutoCenterModeButton, autoCenterX);
                        Grid.SetRow(ToggleAutoCenterModeButton, autoCenterY);
                        populated[autoCenterX, autoCenterY] = true;
                    }
                    else
                    {
                        mapMiniX = noOfColumns - 1;
                        mapMiniY = 0;
                    }
                }
                else
                {
                    if (noOfRows > 3) /* We have space for alt zoom or look mode below */
                    {
                        mapMiniX = 1;
                        mapMiniY = 2;

                        /* In this case, autocenter goes above minimap */
                        autoCenterPlaced = true;
                        autoCenterX = 1;
                        autoCenterY = 1;
                        Grid.SetColumn(ToggleAutoCenterModeButton, autoCenterX);
                        Grid.SetRow(ToggleAutoCenterModeButton, autoCenterY);
                        populated[autoCenterX, autoCenterY] = true;
                    }
                    else
                    {
                        mapMiniX = 1;
                        mapMiniY = 1;
                    }
                }
                Grid.SetColumn(ToggleZoomMiniButton, mapMiniX);
                Grid.SetRow(ToggleZoomMiniButton, mapMiniY);
                populated[mapMiniX, mapMiniY] = true;

                bool lookPlaced = false;
                if (mapMiniY == 0) /* Try to fill first the first row, as mapMiniX is as right as possible */
                {
                    if (!autoCenterPlaced && mapMiniX >= 1 && !populated[mapMiniX - 1, mapMiniY])
                    {
                        autoCenterPlaced = true;
                        autoCenterX = mapMiniX - 1;
                        autoCenterY = mapMiniY;
                        Grid.SetColumn(ToggleAutoCenterModeButton, autoCenterX);
                        Grid.SetRow(ToggleAutoCenterModeButton, autoCenterY);
                        populated[autoCenterX, autoCenterY] = true;
                    }
                }

                /* Alternate map zoom button is either right, below or left of the minimap button, unless there is no button above this location */
                int altZoomX = -1, altZoomY = -1;
                bool dynamicAltZoomPlacement = false;
                if (isAltZoomVisible)
                {
                    if (mapMiniY == 0 && mapMiniX < noOfColumns - 1) // Right of the minimap button
                    {
                        altZoomX = mapMiniX + 1;
                        altZoomY = mapMiniY;
                    }
                    else if (mapMiniX == noOfColumns - 1 && (mapMiniY < noOfRows - 1 || mapMiniY == 0))  /* Below miniMap */
                    {
                        altZoomX = mapMiniX;
                        altZoomY = mapMiniY + 1;
                    }
                    else if (mapMiniX >= 1 && !populated[mapMiniX - 1, mapMiniY])  /* Left of the miniMap */
                    {
                        altZoomX = mapMiniX - 1;
                        altZoomY = mapMiniY;
                    }
                    else
                    {
                        dynamicAltZoomPlacement = true;
                        dynamicallyPlacedList.Add(ToggleZoomAlternateButton);
                    }
                    if (!dynamicAltZoomPlacement && altZoomX >= 0 && altZoomY >= 0)
                    {
                        Grid.SetColumn(ToggleZoomAlternateButton, altZoomX);
                        Grid.SetRow(ToggleZoomAlternateButton, altZoomY);
                        populated[altZoomX, altZoomY] = true;
                    }
                }

                if (!lookPlaced)
                {
                    /* Look is allocated dynamically */
                    dynamicallyPlacedList.Add(LookModeButton);
                    dynamicLookPlacement = true;
                }
                if (!autoCenterPlaced)
                {
                    /* AutoCenter is allocated dynamically */
                    dynamicallyPlacedList.Add(ToggleAutoCenterModeButton);
                }
            }

            int travelX = -1, travelY = -1;
            bool dynamicTravelPlacement = false;
            if (isTravelModeVisible)
            {
                if (!dynamicLookPlacement && lookX >= 0 && lookY >= 0)
                {
                    if (lookY == 0 && lookX < noOfColumns - 1 && !populated[lookX + 1, lookY]) // Right of the look button
                    {
                        travelX = lookX + 1;
                        travelY = lookY;
                    }
                    else if (lookX == noOfColumns -1 && lookY < noOfRows - 1 && !populated[lookX, lookY + 1]) // Below the look button
                    {
                        travelX = lookX;
                        travelY = lookY + 1;
                    }
                    else if (lookX - 1 >= 0 && !populated[lookX - 1, lookY])
                    {
                        travelX = lookX - 1;
                        travelY = lookY;
                    }
                    else
                    {
                        dynamicallyPlacedList.Add(ToggleTravelModeButton);
                        dynamicTravelPlacement = true;
                    }
                    if (!dynamicTravelPlacement)
                    {
                        Grid.SetColumn(ToggleTravelModeButton, travelX);
                        Grid.SetRow(ToggleTravelModeButton, travelY);
                        populated[travelX, travelY] = true;
                    }
                }
                else
                {
                    dynamicallyPlacedList.Add(ToggleTravelModeButton);
                    dynamicTravelPlacement = true;
                }
            }
            if (isIgnoreVisible)
                dynamicallyPlacedList.Add(ToggleIgnoreModeButton);
            if (isAutoDigVisible)
                dynamicallyPlacedList.Add(ToggleAutoDigButton);

            if (dynamicallyPlacedList.Count > 0)
            {
                int i = 0;
                bool allPlaced = false;

                {
                    for (int x = noOfColumns - 1; x >= 0; x--)
                    {
                        for (int y = 0; y < noOfRows; y++)
                        {
                            if (!populated[x, y])
                            {
                                Grid.SetColumn(dynamicallyPlacedList[i], x);
                                Grid.SetRow(dynamicallyPlacedList[i], y);
                                populated[x, y] = true;
                                i++;
                                if (i >= dynamicallyPlacedList.Count)
                                {
                                    allPlaced = true;
                                    break;
                                }
                            }
                        }
                        if (allPlaced)
                            break;
                    }
                }
            }

            int[] rowSpans = new int[noOfRows];
            for (int y = 0; y < noOfRows; y++)
            {
                int x;
                for (x = 0; x < noOfColumns; x++)
                {
                    if (populated[x, y])
                        break;
                }
                rowSpans[y] = noOfColumns - x;
            }
            Volatile.Write(ref _stoneButtonRowSpans, rowSpans);

            return new ButtonGridStats(noOfColumns, noOfRows, visibleButtons);
        }

        public double GetStatusBarHeightEx2(float inverseCanvasScale, float customScale, double canvasViewWidth, double canvasViewHeight)
        {
            if (inverseCanvasScale == 0.0f)
                inverseCanvasScale = 1.0f;
            float statusbarheight = UIUtils.CalculateStatusBarSkiaHeight(inverseCanvasScale, customScale, canvasViewWidth, canvasViewHeight);
            return (double)statusbarheight / (double)inverseCanvasScale;
        }

        private bool _showUI = true;
        private void ToggleShowUI()
        {
            /* Reached from UI-thread input handling */
            _showUI = !_showUI;
            UIGrid.IsVisible = _showUI;
            if (!DesktopButtons)
            {
                lWornItemsButton.IsVisible = _showUI;
                lAbilitiesButton.IsVisible = _showUI;
            }
        }

        public void PressCharForSaving()
        {
            if (GameEnded)
            {
                GHGame curGame = GHApp.CurrentGHGame;
                if (curGame != null)
                    curGame.FastForwardGameOver = true;
            }            
            
            if (MenuGrid.IsVisible)
            {
                PressMenuCancelButton();
            }
            else if (TextGrid.IsVisible)
            {
                TextCanvasPressed();
            }
            else if (GetLineGrid.IsVisible)
            {
                /* At a wish this button is "Suggest": it would open the suggestion menu instead of letting the game save */
                if (GetLineCancelButton.IsEnabled && GetLineCancelButton.Text != GetLineSuggestText)
                    GetLineCancelButton_Clicked(null, null);
            }
            else if (YnGrid.IsVisible)
            {
                if (!string.IsNullOrWhiteSpace(YnQuestionLabel.Text))
                {
                    bool alsoPressSave = false;
                    int charForSaving = 0;
                    if (YnQuestionLabel.Text == "Really save?")
                        charForSaving = 'y';
                    else if (YnQuestionLabel.Text == "Continue playing after saving?")
                        charForSaving = 'n';
                    else if (YnQuestionLabel.Text == "Overwrite the old file?")
                        charForSaving = 'y';
                    else if (YnQuestionLabel.Text == "Do you want to keep the save file?")
                    {
                        charForSaving = 'y';
                        alsoPressSave = true;
                    }
                    else if (YnQuestionLabel.Text == "Do you want your possessions identified?")
                        charForSaving = 'q';
                    else if (YnQuestionLabel.Text.StartsWith("Do you want to see"))
                        charForSaving = 'q';
                    else if (YnQuestionLabel.Text.StartsWith("Shall I pick a character"))
                        charForSaving = 'q';
                    else if (!GameEnteredMoveloop)
                        charForSaving = GHConstants.CancelChar;
                    else
                        charForSaving = _ynDefaultResponse;

                    if (charForSaving != 0)
                    {
                        YnButton_Pressed(this, EventArgs.Empty, charForSaving);
                        if (alsoPressSave)
                            GenericButton_Clicked(this, EventArgs.Empty, GHApp.MapCommand(GHUtils.Meta('s')));
                    }
                }
            }
            else if (!GameEnded && GameEnteredMoveloop)
            {
                GenericButton_Clicked(this, EventArgs.Empty, GHApp.MapCommand(GHUtils.Meta('s')));
            }
        }

        public void GenericButton_Clicked(object sender, EventArgs e, int resp)
        {
            if (!((resp >= '0' && resp <= '9') || (resp <= -1 && resp >= -19)))
                ShowNumberPad = false;

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
        }

        private void ESCButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            AppUtils.PlayButtonClickedSound();
            TouchDictionary.Clear();
            GenericButton_Clicked(sender, e, GHConstants.CancelChar);
        }

        public void ToggleAutoCenterMode()
        {
            ToggleAutoCenterModeButton_Clicked(ToggleAutoCenterModeButton, EventArgs.Empty);
        }

        private void ToggleAutoCenterModeButton_Clicked(object sender, EventArgs e)
        {
            if (_performanceSuiteMode && sender == ToggleAutoCenterModeButton)
                return;
            AppUtils.PlayMenuSelectSound();
            MapNoClipMode = !MapNoClipMode;
            if (MapNoClipMode)
            {
                ToggleAutoCenterModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autocenter-off.png";
                //SimpleToggleAutoCenterModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autocenter-off.png";
            }
            else
            {
                ToggleAutoCenterModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autocenter-on.png";
                //SimpleToggleAutoCenterModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autocenter-on.png";
                int ux, uy;
                lock (_uLock)
                {
                    ux = _ux;
                    uy = _uy;
                }
                if (sender != null && GHUtils.isok(ux, uy))
                {
                    SetTargetClip(ux, uy, false, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                }
            }
        }

        private void ToggleTravelModeButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayMenuSelectSound();
            MapTravelMode = !MapTravelMode;
            if (MapTravelMode)
            {
                ToggleTravelModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-travel-on.png";
            }
            else
            {
                ToggleTravelModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-travel-off.png";
            }
        }

        private void LookModeButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayMenuSelectSound();
            MapLookMode = !MapLookMode;
            if (MapLookMode)
            {
                LookModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-look-on.png";
                //SimpleLookModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-look-on.png";
            }
            else
            {
                LookModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-look-off.png";
                //SimpleLookModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-look-off.png";
            }
        }

        private void ToggleZoomMiniButton_Clicked(object sender, EventArgs e)
        {
            if (_performanceSuiteMode && sender == ToggleZoomMiniButton)
                return;
            AppUtils.PlayMenuSelectSound();
            ZoomMiniMode = !ZoomMiniMode;
            if (ZoomMiniMode)
            {
                ToggleZoomMiniButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-minimap-on.png";
                //SimpleToggleZoomMiniButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-minimap-on.png";
            }
            else
            {
                ToggleZoomMiniButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-minimap-off.png";
                //SimpleToggleZoomMiniButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-minimap-off.png";
                int ux, uy;
                lock (_uLock)
                {
                    ux = _ux;
                    uy = _uy;
                }
                if (sender != null && GHUtils.isok(ux, uy) && !MapNoClipMode)
                {
                    SetTargetClip(ux, uy, true, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                }
            }
        }

        private void ToggleZoomAlternateButton_Clicked(object sender, EventArgs e)
        {
            if (_performanceSuiteMode && sender == ToggleZoomAlternateButton)
                return;
            AppUtils.PlayMenuSelectSound();
            bool newZoomAlternateMode = !ZoomAlternateMode;
            if (newZoomAlternateMode)
            {
                ToggleZoomAlternateButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-altmap-on.png";
                lock (_mapOffsetLock)
                {
                    ZoomAlternateMode = true;
                    float fontSize = MapFontSize;
                    float alternateFontSize = MapFontAlternateSize;
                    if (fontSize > 0)
                    {
                        _mapOffsetX = _mapOffsetX * alternateFontSize / fontSize;
                        _mapOffsetY = _mapOffsetY * alternateFontSize / fontSize;
                    }
                }
            }
            else
            {
                ToggleZoomAlternateButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-altmap-off.png";
                lock (_mapOffsetLock)
                {
                    ZoomAlternateMode = false;
                    float fontSize = MapFontSize;
                    float alternateFontSize = MapFontAlternateSize;
                    if (alternateFontSize > 0)
                    {
                        _mapOffsetX = _mapOffsetX * fontSize / alternateFontSize;
                        _mapOffsetY = _mapOffsetY * fontSize / alternateFontSize;
                    }
                }

                int ux, uy;
                lock (_uLock)
                {
                    ux = _ux;
                    uy = _uy;
                }
                if (sender != null && GHUtils.isok(ux, uy) && !MapNoClipMode)
                {
                    SetTargetClip(ux, uy, true, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                }
            }

        }

        private async void GameMenuButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await OpenGameMenuAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GameMenuButton.IsEnabled = true;
            }
        }

        private async Task OpenGameMenuAsync()
        {
            GameMenuButton.IsEnabled = false;
            //SimpleGameMenuButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            StopMainCanvasAnimation();
            TouchDictionary.Clear();

            await ShowGameMenu();

            if (!MainCanvasView.AnimationIsRunning("GeneralAnimationCounter"))
                StartMainCanvasAnimation();

            GameMenuButton.IsEnabled = true;
            //SimpleGameMenuButton.IsEnabled = true;
        }

        private void OpenGameMenu()
        {
            DismissRadialMenu(GHRadialCloseReason.Superseded);
            try
            {
                MainThread.BeginInvokeOnMainThread(async () => 
                {
                    try
                    {
                        await OpenGameMenuAsync();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void GHButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GHApp.DebugWriteRestart("GHButton_Clicked");
            LabeledImageButton lib = sender as LabeledImageButton;
            if (lib == null)
                return;
            if (!ExecuteCommandButtonCommand((int)lib.GHCommand))
                GenericButton_Clicked(sender, e, (int)lib.MappedGHCommand);
        }

        /* The keys of a command button's special command: -102 Search 20 and -103 Rest; null for any other command */
        private static int[] GetCommandButtonKeySequence(int cmd)
        {
            switch (cmd)
            {
                case -102:
                    return CountedCommandKeys(20, 's');
                case -103:
                    return CountedCommandKeys(200, '.');
                default:
                    return null;
            }
        }

        private static int[] CountedCommandKeys(int count, int command)
        {
            int[] codes = GHMovementScheme.CountCodes(count, RunningMovementScheme);
            int[] keys = new int[codes.Length + 1];
            codes.CopyTo(keys, 0);
            keys[codes.Length] = GHApp.MapCommand(command);
            return keys;
        }

        /* The running game's movement scheme; null when it is not known */
        private static GHMovementScheme RunningMovementScheme
        {
            get { return GHApp.KeyBindingsEngineState?.Scheme; }
        }

        /* Whether Count sends the count key before the number pad opens; with vi-keys the game reads the digits alone */
        private static bool CountUsesKey
        {
            get
            {
                GHMovementScheme scheme = RunningMovementScheme;
                return scheme == null || scheme.UsesCountKey;
            }
        }

        /* Runs a command button's special command (-102 to -105); false for any other command, which the caller sends */
        private bool ExecuteCommandButtonCommand(int cmd)
        {
            int[] keys = GetCommandButtonKeySequence(cmd);
            if (keys != null)
            {
                int i;
                for (i = 0; i < keys.Length; i++)
                    GenericButton_Clicked(this, EventArgs.Empty, keys[i]);
                return true;
            }
            switch (cmd)
            {
                case -104:
                    OpenGameMenu();
                    return true;
                case -105:
                    if (CountUsesKey)
                        GenericButton_Clicked(this, EventArgs.Empty, -100 - (int)nh_keyfunc.NHKF_COUNT2);
                    DoShowNumberPad();
                    return true;
                default:
                    return false;
            }
        }

        private void ToggleMessageNumberButton_Clicked(object sender, EventArgs e)
        {
            if (_performanceSuiteMode)
                return;
            lock(_messageScrollLock)
            {
                _messageScrollOffset = 0.0f;
                _messageScrollSpeed = 0;
                _messageScrollSpeedOn = false;
                _messageScrollSpeedRecords.Clear();
                InterlockedMessageScrollOffset = _messageScrollOffset;
            }
            if (MessageFilterFrame.IsVisible && MessageFilterEntry.IsVisible)
            {
                MessageFilterEntry.Unfocus();
                ESCButton.Focus();
                //if (UpperCmdGrid.IsVisible)
                //    ESCButton.Focus();
                //else
                //    SimpleESCButton.Focus();
            }
            bool prevForceAllMessages = ForceAllMessages;
            ForceAllMessages = !prevForceAllMessages;
        }

        /* Shows or hides the Extended Status Bar, scrolled to the top, as tapping the status bar does */
        private void ToggleExtendedStatusBar()
        {
            ShowExtendedStatusBar = !ShowExtendedStatusBar;
            lock (_statusOffsetLock)
            {
                _statusOffsetY = 0.0f;
            }
        }

        public void SetSimpleLayoutCommandButton(int btnCol, int btnSelectionIndex)
        {
            LabeledImageButton[] _simpleButtions = new LabeledImageButton[6] 
            { lSimpleInventoryButton, lSimpleSearchButton, lSimpleSwapWeaponButton, lSimpleKickButton, lSimpleCastButton, lSimpleRepeatButton };
            if (btnCol < 0 || btnCol >= _simpleButtions.Length) 
                return;
            LabeledImageButton targetButton = _simpleButtions[btnCol];
            if (btnSelectionIndex < 0 || btnSelectionIndex >= GHApp.SelectableShortcutButtons.Count)
                return;
            SelectableShortcutButton sourceButton = GHApp.SelectableShortcutButtons[btnSelectionIndex];
            targetButton.LblText = sourceButton.Label;
            targetButton.BtnCommand = sourceButton.RawCommand;
            targetButton.BtnLetter = sourceButton.Letter;
            targetButton.BtnCtrl = sourceButton.Ctrl;
            targetButton.BtnMeta = sourceButton.Meta;
            targetButton.ImgSourcePath = sourceButton.ImageSourcePath;
            targetButton.ShortcutText = GHUtils.ConstructShortcutText(targetButton);
        }

        public void SetFullLayoutCommandButton(int btnCol, int btnSelectionIndex)
        {
            LabeledImageButton[] _simpleButtions = new LabeledImageButton[13]
            { lInventoryButton, lSearchButton, lWaitButton, lDropManyButton, lChatButton, lKickButton, lRepeatButton,
                lSwapWeaponButton,lFireButton, lThrowButton, lCastButton, lZapButton, lApplyButton  };
            if (btnCol < 0 || btnCol >= _simpleButtions.Length)
                return;
            LabeledImageButton targetButton = _simpleButtions[btnCol];
            if (btnSelectionIndex < 0 || btnSelectionIndex >= GHApp.SelectableShortcutButtons.Count)
                return;
            SelectableShortcutButton sourceButton = GHApp.SelectableShortcutButtons[btnSelectionIndex];
            targetButton.LblText = sourceButton.Label;
            targetButton.BtnCommand = sourceButton.RawCommand;
            targetButton.BtnLetter = sourceButton.Letter;
            targetButton.BtnCtrl = sourceButton.Ctrl;
            targetButton.BtnMeta = sourceButton.Meta;
            targetButton.ImgSourcePath = sourceButton.ImageSourcePath;
            targetButton.ShortcutText = GHUtils.ConstructShortcutText(targetButton);
        }

        public void SendRequestForTallyRealTime()
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.TallyRealTime));
        }

        public void Suspend()
        {
            ClearCanvasTouchState();
            StopMainCanvasAnimation();
            StopCommandCanvasAnimation();
            StopMenuCanvasAnimation();
            MenuWindowGlyphImage.StopAnimation();
            StopTextCanvasAnimation();
            TextWindowGlyphImage.StopAnimation();
        }

        public void Resume()
        {
            ClearCanvasTouchState();
            if (MenuGrid.IsVisible)
            {
                if (!MenuCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                    StartMenuCanvasAnimation();
                MenuWindowGlyphImage.CheckStartAnimation();
            }
            else if (TextGrid.IsVisible)
            {
                if (!TextCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                    StartTextCanvasAnimation();
                TextWindowGlyphImage.CheckStartAnimation();
            }
            else if (MoreCommandsGrid.IsVisible && !CommandCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                StartCommandCanvasAnimation();
            else if (!LoadingGrid.IsVisible && IsMainCanvasOn /* && MainGrid.IsVisible */ && !MainCanvasView.AnimationIsRunning("GeneralAnimationCounter"))
                StartMainCanvasAnimation();
        }

        // WORKAROUND(WA-WINUI-0004): Mouse capture loss raises no PointerCaptureLost or PointerCanceled
        /// <summary>
        /// Clears all canvas touch dictionaries, touch-moved flags and pending presses.
        /// Called on resign-active, suspend, and resume to prevent phantom
        /// touches from an interrupted swipe-to-switch gesture.
        /// </summary>
        public void ClearCanvasTouchState()
        {
            ResetMainCanvasTouchState();
            ResetMenuCanvasTouchState();
            ResetTextCanvasTouchState();
            ResetCommandCanvasTouchState();
        }

        void UpdateMessageFilter()
        {
            GHMsgHistorySpan msgHistoryPtr = null;
            msgHistoryPtr = Interlocked.CompareExchange(ref _msgHistory, null, null);
            //lock (_msgHistoryLock)
            //{
            //    msgHistoryPtr = _msgHistory;
            //}

            if (msgHistoryPtr != null)
            {
                int cnt = msgHistoryPtr.Length;
                if (LongerMessageHistory)
                {
                    for (int i = 0; i < cnt; i++)
                    {
                        GHMsgHistoryItem msg = msgHistoryPtr[i];
                        if (msg != null)
                            msg.Filter = MessageFilterEntry.Text;
                    }
                }
                else
                {
                    for (int i = 0; i < cnt; i++)
                    {
                        GHMsgHistoryItem msg = msgHistoryPtr[i];
                        if (msg != null)
                            msg.Filter = null;
                    }
                }
            }
            RefreshMsgHistoryRowCounts = true;
        }

        private void MessageFilterEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateMessageFilter();
        }

        /* A menu, text window, prompt or popup covers the map; UI thread only */
        public bool IsOverlayOpen
        {
            get
            {
                return MenuGrid.IsVisible || TextGrid.IsVisible || GetLineGrid.IsVisible || YnGrid.IsVisible
                    || PopupGrid.IsVisible || MoreCommandsGrid.IsVisible;
            }
        }


        private readonly object _propertyLock = new object();

        private void ToggleAutoDigButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            AppUtils.PlayMenuSelectSound();
            bool newMode = !MapAutoDig;
            ToggleMapAutoDigOnMainThread(newMode);
            GHApp.MirroredAutoDig = newMode; /* Settings shows this and writes it back */
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetAutoDig, newMode));
        }

        public void ToggleMapAutoDigOnMainThread(bool newMode)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    MapAutoDig = newMode;
                    if (newMode)
                    {
                        ToggleAutoDigButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autodig-on.png";
                    }
                    else
                    {
                        ToggleAutoDigButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-autodig-off.png";
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private void ToggleIgnoreModeButton_BtnClicked(object sender, EventArgs e)
        {
            AppUtils.PlayMenuSelectSound();
            bool newMode = !MapIgnoreMode;
            ToggleMapIgnoreModeOnMainThread(newMode);
            GHApp.MirroredIgnoreStopping = newMode; /* Settings shows this and writes it back */
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetIgnoreStopping, newMode));
        }

        public void ToggleMapIgnoreModeOnMainThread(bool newMode)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    MapIgnoreMode = newMode;
                    if (newMode)
                    {
                        ToggleIgnoreModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-ignore-on.png";
                    }
                    else
                    {
                        ToggleIgnoreModeButton.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.stone-ignore-off.png";
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private double _threadSafeWidth = 0;
        private double _threadSafeHeight = 0;
        public double ThreadSafeWidth { get { return Interlocked.CompareExchange(ref _threadSafeWidth, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeWidth, value); } }
        public double ThreadSafeHeight { get { return Interlocked.CompareExchange(ref _threadSafeHeight, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeHeight, value); } }
    }
}
