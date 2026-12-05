using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class GamePage : CustomModalPage, IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IMessagePopupPage
    {
        private struct MenuClickResult
        {
            public bool OkClicked;
            public int MenuItemClickIndex;
            public long ItemIdentifier; /* 0 when the click cannot select the row */
            public MenuClickResult(bool okClicked, int menuItemClickIndex, long itemIdentifier)
            {
                OkClicked = okClicked;
                MenuItemClickIndex = menuItemClickIndex;
                ItemIdentifier = itemIdentifier;
            }
        };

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

        private readonly IGnollHackService _gnollHackService;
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

        private int _forceClearCaches = 0;
        public int ForceClearCaches
        {
            get { return Interlocked.CompareExchange(ref _forceClearCaches, 0, 0); }
            set { Interlocked.Exchange(ref _forceClearCaches, value); }
        }

        public void RequestClearCaches(int gcLevel)
        {
            ForceClearCaches = gcLevel;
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

        private MainPage _mainPage;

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
            UIUtils.SetViewCursorOnHandler(ToggleMessageNumberButton, GameCursorType.Info);
            SizeChanged += GamePage_SizeChanged;
            PropertyChanged += GamePage_PropertyChanged;
            GetLineEntryText.Focused += GetLineEntryText_Focused;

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

        private int _isCleanedUp = 0;
        private const int CleanupPaintWaitIntervalMs = 16;
        private const int CleanupPaintWaitMaxMs = 1000;

        /* For callers that have already stopped all canvas paints */
        public void Cleanup()
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 1, 0) != 0) return;

            DisposePaintResources();
        }

        /* Waits for map, menu, text and command paints in progress before disposing the resources they draw with */
        public async Task CleanupAsync()
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 1, 0) != 0) return;

            ShutDownCanvasViews();

            /* Each flag is kept once taken, so any later paint of that canvas returns at once */
            bool mapTaken = false, menuTaken = false, textTaken = false, commandTaken = false;
            int waitedMs = 0;
            while (true)
            {
                if (!mapTaken)
                    mapTaken = Interlocked.CompareExchange(ref _isMainCanvasDrawing, 1, 0) == 0;
                if (!menuTaken)
                    menuTaken = Interlocked.CompareExchange(ref _isMenuCanvasDrawing, 1, 0) == 0;
                if (!textTaken)
                    textTaken = Interlocked.CompareExchange(ref _isTextCanvasDrawing, 1, 0) == 0;
                if (!commandTaken)
                    commandTaken = Interlocked.CompareExchange(ref _isCommandCanvasDrawing, 1, 0) == 0;
                if (mapTaken && menuTaken && textTaken && commandTaken)
                    break;
                if (waitedMs >= CleanupPaintWaitMaxMs)
                {
                    GHApp.MaybeWriteGHLog("GamePage.CleanupAsync: Paint still in progress ("
                        + (mapTaken ? "" : "map ") + (menuTaken ? "" : "menu ") + (textTaken ? "" : "text ")
                        + (commandTaken ? "" : "command") + "), resources left undisposed");
                    return;
                }
                await Task.Delay(CleanupPaintWaitIntervalMs);
                waitedMs += CleanupPaintWaitIntervalMs;
            }

            DisposePaintResources();
            if (GHApp.LowMemoryPolicyActive && !GHApp.GameStarted)
                GHApp.ReleaseTileSheets();
        }

        /* Never waits: false if the page is cleaned up or the canvas is already painting */
        private bool TryBeginAuxiliaryPaint(ref int paintFlag)
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0)
                return false;
            if (Interlocked.CompareExchange(ref paintFlag, 1, 0) != 0)
                return false;
            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0)
            {
                /* Cleanup started in between and is waiting for this flag */
                Interlocked.Exchange(ref paintFlag, 0);
                return false;
            }
            return true;
        }

        private void DisposePaintResources()
        {
            /* Each section has its own try/catch so a failure in one
             * does not prevent the remaining resources from being released. */

            try
            {
                /* Dispose of all cached bitmaps */
                /* UI thread; waits at most for one jar draw on a paint thread */
                lock (_saveAutoDrawLock)
                {
                    _paintBitmap?.Dispose();
                    ClearAutoDrawCache();
                }
                _tempBitmap?.Dispose();
                foreach (SKImage bmp in _savedRects.Values)
                    bmp?.Dispose();
                _savedRects.Clear();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup bitmap error: " + ex.Message);
            }

            try
            {
                ClearColorFilterCaches();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup color filter error: " + ex.Message);
            }

            try
            {
                /* Dispose of cached paint instances */
                _mapPaint?.Dispose();
                _mapUiPaint?.Dispose();
                _mapOrbPaint?.Dispose();
                _radialOrbPaint?.Dispose();
                _radialOrbLayerPaint?.Dispose();
                _radialOrbTextPaint?.Dispose();
                _cmdPaint?.Dispose();
                _mapTextPaint?.Dispose();
                _menuTextPaint?.Dispose();
                _textCanvasTextPaint?.Dispose();
                _cmdTextPaint?.Dispose();
                _tipTextPaint?.Dispose();
                _dashboardTextPaint?.Dispose();
                _debugDashboard?.Dispose();
                _menuDashboardTextPaint?.Dispose();
                _menuDebugDashboard?.Dispose();
                _menuGamepadFocusGlowPaint?.Dispose();
                _menuGamepadFocusFillPaint?.Dispose();
                _menuGamepadFocusImagePaint?.Dispose();
                _itemTwinklePaint?.Dispose();
                _itemTwinklePaint = null;
                for (int i = 0; i < _itemPixmaps.Length; i++)
                {
                    _itemPixmaps[i]?.Dispose();
                    _itemPixmaps[i] = null;
                    _itemPixmapSources[i] = null;
                    _itemPixmapUsable[i] = false;
                }
                _itemTileOpacity.Clear();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup paint error: " + ex.Message);
            }

            try
            {
                /* Dispose of cached mask filters */
                _blur?.Dispose();
                _lookBlur?.Dispose();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup filter error: " + ex.Message);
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

        public void StartExistingGame()
        {
            //CurrentGame = GHApp.CurrentGHGame;
            StartGameInitialTasks();
            //bool initAux = MaybeInitAuxCanvases();
            //MaybeFinalizeInitAuxCanvases(initAux);
            StartGameFinalTasks();
            HideLoadingScreen();
        }

        public async Task StartNewGame()
        {
            await StartGame(null, -1);
        }

        public async Task StartResetGame()
        {
            await StartGame(null, -1, true);
        }

        public async Task StartReplay(string replayFileName, int fromTurn)
        {
            await StartGame(replayFileName, fromTurn);
        }

        private string _replayFileName = null;
        public string ReplayFileName { get { return Interlocked.CompareExchange(ref _replayFileName, null, null); } set { Interlocked.Exchange(ref _replayFileName, value); } }
        public bool PlayingReplay { get { return ReplayFileName != null; } }

#if GNH_MAUI
        private IDispatcherTimer _pollingTimer = null;
        private IDispatcherTimer _updateTimer = null;
#endif
        /* Completed when StartGame has finished; written and read on the main thread only */
        private TaskCompletionSource<bool> _startGameCompleted = null;

        public async Task StartGame(string replayFileName, int fromTurn, bool useRestart = false)
        {
            TaskCompletionSource<bool> startGameCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _startGameCompleted = startGameCompleted;
            try
            {
                ReplayFileName = replayFileName;
                LoadingDetailsLabel.Text = "Starting loading...";
                LoadingProgressBar.Progress = 0.0;

                StartGameInitialTasks();
                bool initAuxCanvases = await MaybeInitAuxCanvases();

                LoadingDetailsLabel.Text = "Initializing GnollHack...";
                await _gnollHackService.InitializeGnollHack();

                var tasks = new List<Task>();

                LoadingDetailsLabel.Text = "Loading Music Bank...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.1, 400, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Music);
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                if (!GHApp.StartGameDataSet)
                {
                    LoadingDetailsLabel.Text = "Loading Master Sound Banks...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.30, 400, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp.FmodService.LoadBanks(sound_bank_loading_type.Game);
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    await LoadTileSheetsAsync(tasks);

                    LoadingDetailsLabel.Text = "Loading GnollHack icon...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.600, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._logoBitmap = GHApp.LoadEmbeddedAssetsBitmap("gnollhack-icon-v2-512.png");
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading embedded bitmaps...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.65, 100, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._skillBitmap = GHApp.LoadEmbeddedUIBitmap("skill.png");
                        GHApp._polearmBitmap = GHApp.LoadEmbeddedUIBitmap("polearm.png");
                        GHApp._prevWepBitmap = GHApp.LoadEmbeddedUIBitmap("wield.png");
                        GHApp._prevUnwieldBitmap = GHApp.LoadEmbeddedUIBitmap("unwield.png");
                        GHApp._monsterBitmap = GHApp.LoadEmbeddedUIBitmap("monster.png");
                        GHApp._effectsBitmap = GHApp.LoadEmbeddedUIBitmap("effects.png");

                        GHApp.InitializeArrowButtons();
                        GHApp.InitializeUIBitmaps();
                        GHApp.InitializeMoreCommandButtons(UseSimpleCmdLayout);

                        GHApp.UnexploredGlyph = _gnollHackService.GetUnexploredGlyph();
                        GHApp.NoGlyph = _gnollHackService.GetNoGlyph();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading tile offset data...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.675, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        int animoff, enloff, reoff, general_tile_off, hit_tile_off, ui_tile_off, spell_tile_off, skill_tile_off, command_tile_off, buff_tile_off, cursor_off;
                        _gnollHackService.GetOffs(out animoff, out enloff, out reoff, out general_tile_off, out hit_tile_off, out ui_tile_off, out spell_tile_off, out skill_tile_off, out command_tile_off, out buff_tile_off,
                            out cursor_off);
                        GHApp.AnimationOff = animoff;
                        GHApp.EnlargementOff = enloff;
                        GHApp.ReplacementOff = reoff;
                        GHApp.GeneralTileOff = general_tile_off;
                        GHApp.HitTileOff = hit_tile_off;
                        GHApp.UITileOff = ui_tile_off;
                        GHApp.SpellTileOff = spell_tile_off;
                        GHApp.SkillTileOff = skill_tile_off;
                        GHApp.CommandTileOff = command_tile_off;
                        GHApp.BuffTileOff = buff_tile_off;
                        GHApp.CursorOff = cursor_off;
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading animations...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.700, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._animationDefs = _gnollHackService.GetAnimationArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading enlargements...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.725, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._enlargementDefs = _gnollHackService.GetEnlargementArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading replacements...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.75, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._replacementDefs = _gnollHackService.GetReplacementArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading autodraws...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.775, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._autodraws = _gnollHackService.GetAutoDrawArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    GHApp.StartGameDataSet = true;
                }
                else if (!GHApp.AreTileSheetsLoaded)
                {
                    await LoadTileSheetsAsync(tasks);
                }

                LoadingDetailsLabel.Text = "Loading extended commands...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.90, 100, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    ExtendedCommands = _gnollHackService.GetExtendedCommands();
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                LoadingDetailsLabel.Text = "Loading manuals...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.95, 50, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    GHApp.CalculateFoundManuals();
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                LoadingDetailsLabel.Text = "Cleaning up memory...";
                AppUtils.CollectGarbage();
                await LoadingProgressBar.ProgressTo(0.98, 40, Easing.Linear);

                if (PlayingReplay)
                {
                    //MainGrid.IsEnabled = false;
                    lWornItemsButton.IsEnabled = false;
                    lAbilitiesButton.IsEnabled = false;
                    //lRowWornItemsButton.IsEnabled = false;
                    //lRowAbilitiesButton.IsEnabled = false;
                    //ContextLayout.IsEnabled = false;

                    GameMenuButton.IsEnabled = false;
                    ESCButton.IsEnabled = false;
                    LookModeButton.IsEnabled = false;
                    ToggleTravelModeButton.IsEnabled = false;
                    ToggleAutoDigButton.IsEnabled = false;
                    ToggleIgnoreModeButton.IsEnabled = false;
                    //ButtonRowStack.IsEnabled = false;

                    GameMenuButton.Opacity = 0.5;
                    ESCButton.Opacity = 0.5;
                    LookModeButton.Opacity = 0.5;
                    ToggleTravelModeButton.Opacity = 0.5;

                    //SimpleGameMenuButton.IsEnabled = false;
                    //SimpleESCButton.IsEnabled = false;
                    //SimpleLookModeButton.IsEnabled = false;
                    //SimpleButtonRowStack.IsEnabled = false;

                    //SimpleGameMenuButton.Opacity = 0.5;
                    //SimpleESCButton.Opacity = 0.5;
                    //SimpleLookModeButton.Opacity = 0.5;

                    //MenuGrid.IsEnabled = false;
                    //TextGrid.IsEnabled = false;
                    //GetLineGrid.IsEnabled = false;
                    //YnGrid.IsEnabled = false;
                    //PopupGrid.IsEnabled = false;
                    //MoreCommandsGrid.IsEnabled = false;
                    //TipView.IsEnabled = false;
                    MenuCanvas.IsEnabled = false;
                    TextCanvas.IsEnabled = false;
                    CommandCanvas.IsEnabled = false;
                    TipView.IsEnabled = false;
                    GetLineEntryText.IsReadOnly = true;
                    ReplayRealTimeLabel.Text = "";
                    ReplayHeaderLabel.Text = "";
                    GHApp.ResetReplay();
                    GHApp.GoToTurn = fromTurn;
                    UpdateReplaySpeedButtons();
                    UpdateReplayPauseButton();
                    ReplayGrid.IsVisible = true;
                    DeviceDisplay.KeepScreenOn = true;
                }

                MaybeFinalizeInitAuxCanvases(initAuxCanvases);

                GHApp.FmodService?.StopAllUISounds();
                Thread t;
                if (PlayingReplay)
                    t = new Thread(new ThreadStart(GNHThreadProcForReplay));
                else if (useRestart)
                    t = new Thread(new ThreadStart(GNHThreadProcForRestart));
                else
                    t = new Thread(new ThreadStart(GNHThreadProc));
                GHApp.GnhThread = t;
                t.Start();

                LoadingDetailsLabel.Text = "Finishing up...";
                await LoadingProgressBar.ProgressTo(0.99, 40, Easing.Linear);

                StartGameFinalTasks();

                await LoadingProgressBar.ProgressTo(1.0, 20, Easing.Linear);
                LoadingDetailsLabel.Text = "Done loading.";
                SetupKeyListening();
                GHApp.DebugCheckCurrentFileDescriptor("StartGameFinished");
                GHApp.MaybeWriteGHLog("StartGame finished successfully.", true, "Start Information");
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("StartGame: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                await AppUtils.DisplayMessageBox(this, "Error", "Error occurred when setting up the game: " + ex.Message, "OK");
            }
            finally
            {
                startGameCompleted.TrySetResult(true);
            }
        }

        private void StartGameInitialTasks()
        {
            GHApp.GameStarted = true;
            MainCanvasView.Focus();

            MainCanvasView._gamePage = this;
            CommandCanvas._gamePage = this;
            MenuCanvas._gamePage = this;
            TextCanvas._gamePage = this;

            MainCanvasView._parentGrid = MainGrid;
            CommandCanvas._parentGrid = MoreCommandsGrid;
            MenuCanvas._parentGrid = MenuGrid;
            TextCanvas._parentGrid = TextGrid;
        }

        private async Task<bool> MaybeInitAuxCanvases()
        {
            bool initAuxCanvases = GHApp.IsAndroid && GHApp.UseGPU && !GHApp.DisableAuxGPU;
            if (initAuxCanvases)
            {
                MenuGrid.IsVisible = true;
                TextGrid.IsVisible = true;
                MoreCommandsGrid.IsVisible = true;
                LoadingDetailsLabel.Text = "Initializing canvases...";
                await Task.Delay(50);
                MenuCanvas.InvalidateSurface();
                await Task.Delay(50);
                TextCanvas.InvalidateSurface();
                await Task.Delay(50);
                CommandCanvas.InvalidateSurface();
            }
            return initAuxCanvases;
        }

        private void MaybeFinalizeInitAuxCanvases(bool initAuxCanvases)
        {
            if (initAuxCanvases)
            {
                MenuGrid.IsVisible = false;
                TextGrid.IsVisible = false;
                MoreCommandsGrid.IsVisible = false;
            }
        }

        private void StartGameFinalTasks()
        {
            _stopWatch.Start();

            IsGameOn = true;
            IsMainCanvasOn = true;
            MainGrid.IsVisible = true;
            MainCanvasView.InvalidateSurface();

            /* Polling timer */
#if GNH_MAUI
                _pollingTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                _pollingTimer.Interval = TimeSpan.FromSeconds(1.0 / GHConstants.PollingFrequency);
                _pollingTimer.IsRepeating = true;
                _pollingTimer.Tick += (s, e) => { DoPolling(); if (!IsGameOn) _pollingTimer?.Stop(); };
                _pollingTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(1.0 / GHConstants.PollingFrequency), () =>
            {
                DoPolling();
                return IsGameOn;
            });
#endif
            /* Cursor and FPS update timer */
#if GNH_MAUI
                _updateTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                _updateTimer.Interval = TimeSpan.FromSeconds(0.5);
                _updateTimer.IsRepeating = true;
                _updateTimer.Tick += (s, e) => { DoUpdateTimer(); if (!IsGameOn) _updateTimer?.Stop(); };
                _updateTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(0.5), () =>
            {
                DoUpdateTimer();
                return IsGameOn;
            });
#endif
            GHApp.MarkGameLoaded();
        }

        private async Task LoadTileSheetsAsync(List<Task> tasks)
        {
            Task<SKImage> tileSetTask;
            LoadingDetailsLabel.Text = "Loading Tile Sheet 1/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.45, 400, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[0] = tileSetTask.Result;
            tasks.Clear();

            LoadingDetailsLabel.Text = "Loading Tile Sheet 2/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.55, 200, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits-2.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[1] = tileSetTask.Result;
            tasks.Clear();

            LoadingDetailsLabel.Text = "Loading Tile Sheet 3/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.575, 200, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits-3.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[2] = tileSetTask.Result;
            tasks.Clear();
        }

        public void StopTimers()
        {
#if GNH_MAUI
            if (_updateTimer?.IsRunning ?? false)
               _updateTimer?.Stop();
            if (_pollingTimer?.IsRunning ?? false)
                _pollingTimer?.Stop();
            StopMenuHideTimers();
            StopTextHideTimers();
#endif
        }

        //private bool StartingPositionsSet { get; set; }
        public void DoPolling()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try
                    {
                        List<Task> tasks = null;
                        try
                        {
                            tasks = PollRequestQueue();
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                        if (tasks != null)
                        {
                            /* Note that this await is for exception handling only. The tasks start immediately execution upon calling async Task method */
                            try
                            {
                                _ = ObservePollTaskExceptions(tasks);
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex);
                            }
                        }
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

        /* The poll tasks are already running when PollRequestQueue returns; awaiting them
           here only observes their faults */
        private static async Task ObservePollTaskExceptions(List<Task> tasks)
        {
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        //private bool _mainCounterDiffZeroObserved = false;
        //private bool _renderingCounterDiffZeroObserved = false;

        //private readonly object _updateTimerTickCountLock = new object();
        private long _updateTimerTickCount = 0L;
        public long UpdateTimerTickCount { get { return Interlocked.CompareExchange(ref _updateTimerTickCount, 0, 0); } }

        private void DoUpdateTimer()
        {
            /* Only caller is the update timer tick, which runs on the UI thread */
            long incrementedValue = Interlocked.Increment(ref _updateTimerTickCount);
            if (incrementedValue == long.MaxValue)
                Interlocked.Exchange(ref _updateTimerTickCount, 0);

            if (incrementedValue % 10 == 0)
            {
                GHApp.LogMemory();
                /* Before the flag: the paint thread consumes it to publish the draw
                   counters, and that publication is what versions both halves */
                if (GHApp.IsDebugScreenLoggingOn)
                    FrameTimeProfiler.PublishDashboardSnapshot();
                Interlocked.Exchange(ref _publishDashboardStats, 1);
                Interlocked.Exchange(ref _publishMenuDashboardStats, 1);
                /* Pool reads; heavy diagnostics spots also refresh both */
                if (WarnLowDiskSpace)
                    GHApp.UpdateFreeDiskSpace();
                if (ShowMemory)
                    GHApp.UpdateUsedMemory();
            }

            CursorIsOn = !CursorIsOn;

            if (ShowFPS)
            {
                if (!_stopWatch.IsRunning)
                {
                    _stopWatch.Restart();
                }
                else
                {
                    _stopWatch.Stop();
                    TimeSpan ts = _stopWatch.Elapsed;
                    //lock (_fpslock)
                    {
                        long counterDiff = 0;
                        if (MoreCommandsGrid.IsVisible)
                        {
                            //lock (_commandFPSCounterLock)
                            {
                                long countervalue = CommandFPSCounterValue;
                                counterDiff = countervalue - _previousCommandFPSCounterValue;
                                _previousCommandFPSCounterValue = countervalue;
                            }
                        }
                        else
                        {
                            //lock (_mainFPSCounterLock)
                            {
                                long countervalue = MainFPSCounterValue;
                                counterDiff = countervalue - _previousMainFPSCounterValue;
                                _previousMainFPSCounterValue = countervalue;
                            }
#if false
                            long mainFPSCounter;
                            lock (_mainFPSCounterLock)
                            {
                                mainFPSCounter = _mainFPSCounterValue;
                                counterDiff = _mainFPSCounterValue - _previousMainFPSCounterValue;
                                _previousMainFPSCounterValue = _mainFPSCounterValue;
                            }
                            if (GHApp.IsWindows)
                            {
                                long renderingCounter = GHApp.RenderingCounter;
                                long renderingCounterDiff = renderingCounter - _previousRenderingCounterValue;
                                _previousRenderingCounterValue = renderingCounter;
                                if (((renderingCounterDiff == 0 &&  !_renderingCounterDiffZeroObserved) || (counterDiff == 0 && mainFPSCounter > 0 && !_mainCounterDiffZeroObserved)) && UpdateTimerTickCount > 10 && IsGameOn && IsMainCanvasOn && !LoadingGrid.IsVisible && !MoreCommandsGrid.IsVisible && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                                {
                                    if (counterDiff == 0 && !_mainCounterDiffZeroObserved)
                                    {
                                        _mainCounterDiffZeroObserved = true;
                                        GHApp.MaybeWriteGHLog("MainCanvas counterDiff is 0");
                                    }
                                    if (renderingCounterDiff == 0 && !_renderingCounterDiffZeroObserved)
                                    {
                                        _renderingCounterDiffZeroObserved = true;
                                        GHApp.MaybeWriteGHLog("Rendering counterDiff is 0");
                                    }
                                    if ((_mainCounterDiffZeroObserved || _renderingCounterDiffZeroObserved) && !PleaseWaitLabel.IsVisible)
                                    {
                                        PleaseWaitLabel.IsVisible = true;
                                        StopMainCanvasAnimation();
                                        MainCanvasView.IsVisible = false;
                                        RefreshScreen = true;
                                        MainCanvasView.IsVisible = true;
                                        StartMainCanvasAnimation();
                                    }
                                }
                                else if ((renderingCounterDiff > 0 && _renderingCounterDiffZeroObserved) || (counterDiff > 0 && _mainCounterDiffZeroObserved))
                                {
                                    if (counterDiff > 0)
                                    {
                                        _mainCounterDiffZeroObserved = false;
                                        GHApp.MaybeWriteGHLog("MainCanvas counter is back on");
                                    }
                                    if (renderingCounterDiff > 0)
                                    {
                                        _renderingCounterDiffZeroObserved = false;
                                        GHApp.MaybeWriteGHLog("Rendering counter is back on");
                                    }
                                    if (!_mainCounterDiffZeroObserved && !_renderingCounterDiffZeroObserved && PleaseWaitLabel.IsVisible)
                                        PleaseWaitLabel.IsVisible = false;
                                }
                            }
#endif
                            //lock (AnimationTimerLock)
                            //{
                            //    currentCounterValue = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                            //}
                        }
                        //lock (_fpslock)
                        {
                            double calcFps = ts.TotalMilliseconds == 0.0 ? 0.0 : counterDiff / (ts.TotalMilliseconds / 1000.0);
                            if (calcFps < 0.0f || calcFps > 500.0f) /* Just in case if it is off somehow */
                            {
                                calcFps = 0.0;
                                counterDiff = 0;
                            }
                            FPS = calcFps;
                        }
                    }
                    _stopWatch.Restart();
                }
            }
            else
            {
                if (_stopWatch.IsRunning)
                    _stopWatch.Stop();
            }
            if (PlayingReplay)
            {
                string realTime = GHApp.ReplayRealTime;
                if (string.IsNullOrEmpty(realTime))
                    ReplayRealTimeLabel.Text = "";
                else if (realTime != ReplayRealTimeLabel.Text)
                {
                    ReplayRealTimeLabel.Text = realTime;
                    /* An all-zero game time carries no information and is shown dimmed */
                    ReplayRealTimeLabel.Opacity = HasNonZeroDigit(realTime) ? 1.0 : 0.5;
                }

                UpdateReplayHeaderLabel();
            }
        }

        public async Task RestartGameAfterPageDestruction()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                GHApp.FmodService?.StopAllGameSounds((uint)StopSoundFlags.All, 0);
                GHApp.FmodService?.ResetGameState();
                //GHApp.GnollHackService?.SetExitHack((int)exit_hack_types.EXITHACK_RECOVER_NEW);
                GHApp.CurrentGHGame = null;
                await GHApp.PushModalPageAsync(this);
                await StartResetGame();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        public async Task RestartGame()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                Thread gnhThread = GHApp.GnhThread;
                if (gnhThread != null)
                {
                    /* Game thread may have outstanding things to do, but wait for up to 1 second to let them finish */
                    for (int i = 0; i < 20 && gnhThread.IsAlive; i++)
                    {
                        await Task.Delay(50);
                    }
                }
                //CurrentGame = null;
                GHApp.CurrentGHGame = null;
                GHApp.GnhThread = null;

                /* Collect garbage at this point */
                AppUtils.CollectGarbage();
                await Task.Delay(50);

                Thread t = new Thread(new ThreadStart(GNHThreadProcForRestart));
                GHApp.GnhThread = t;
                t.Start();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        public async Task RestartReplay()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                /* Replay thread should have finished by now since it does not have any outstanding things to do, but wait for 50 millisecs just in case if this is not the case */

                if (GHApp.GnhThread?.IsAlive ?? false)
                    await Task.Delay(50);

                //CurrentGame = null;
                GHApp.CurrentGHGame = null;
                GHApp.GnhThread = null;

                /* Collect garbage at this point */
                AppUtils.CollectGarbage();
                await Task.Delay(50);

                Thread t = new Thread(new ThreadStart(GNHThreadProcForReplay));
                GHApp.GnhThread = t;
                t.Start();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        public void UpdateCommandCanvas(int refreshRateStyle)
        {
            if (MoreCommandsGrid.ThreadSafeIsVisible && !IsResizing)
            {
                float timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                //float timePassed = 0;
                //if (!_mapUpdateStopWatch.IsRunning)
                //{
                //    timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency();
                //    _mapUpdateStopWatch.Restart();
                //}
                //else
                //{
                //    _mapUpdateStopWatch.Stop();
                //    timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                //    _mapUpdateStopWatch.Restart();
                //}
                float offx = MoreCmdOffsetX;
                if (offx != 0 && (CommandTouchDictionary.Count == 0 || _commandChangedPage))
                {
                    //float canvaswidth = CommandCanvas.ThreadSafeCanvasSize.Width;
                    float canvaswidth;
                    lock (_savedCommandCanvasLock)
                    {
                        canvaswidth = _savedCommandCanvasWidth;
                    }
                    float canvasheight;
                    lock (_savedCommandCanvasLock)
                    {
                        canvasheight = _savedCommandCanvasHeight;
                    }
                    float delta = -1 * Math.Sign(offx) * canvaswidth * _moreCmdOffsetAutoSpeed * timePassed;
                    if (offx > 0 && offx + delta < 0)
                        MoreCmdOffsetX = 0;
                    else if (offx < 0 && offx + delta > 0)
                        MoreCmdOffsetX = 0;
                    else
                        MoreCmdOffsetX = offx + delta;
                }
                /* Callers run on the UI thread: the platform render loop and the animation counter */
                CommandCanvas.InvalidateSurface();
            }
        }

        //private int _menuUpdateGCCounter = 0;
        public void UpdateMenuCanvas(int refreshRateStyle)
        {
            if (MenuRefresh && !IsResizing)
            {
                if (MenuGrid.ThreadSafeIsVisible)
                {
                    //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
                    float canvasheight;
                    lock (_savedMenuCanvasLock)
                    {
                        canvasheight = _savedMenuCanvasHeight;
                    }
                    float timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                    //float timePassed = 0;
                    //if (!_mapUpdateStopWatch.IsRunning)
                    //{
                    //    timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency();
                    //    _mapUpdateStopWatch.Restart();
                    //}
                    //else
                    //{
                    //    _mapUpdateStopWatch.Stop();
                    //    timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                    //    _mapUpdateStopWatch.Restart();
                    //}
                    //bool doGC = false;
                    lock (_menuScrollLock)
                    {
                        if (_menuScrollSpeedOn)
                        {
                            bool isEquipment = MenuEquipmentSideShown;
                            float speed = _menuScrollSpeed; /* pixels per second */
                            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
                            int sgn = Math.Sign(_menuScrollSpeed);
                            float delta = speed * timePassed;
                            if (isEquipment)
                                _menuEquipmentScrollOffset += delta;
                            else
                                _menuScrollOffset += delta;
                            float scrollOffset = isEquipment ? _menuEquipmentScrollOffset : _menuScrollOffset;
                            if (scrollOffset < 0 && scrollOffset - delta > 0)
                            {
                                if (isEquipment)
                                    _menuEquipmentScrollOffset = 0;
                                else
                                    _menuScrollOffset = 0;
                                _menuScrollSpeed = 0;
                                _menuScrollSpeedOn = false;
                            }
                            else if (scrollOffset > bottomScrollLimit && scrollOffset - delta < bottomScrollLimit)
                            {
                                if (isEquipment)
                                    _menuEquipmentScrollOffset = bottomScrollLimit;
                                else
                                    _menuScrollOffset = bottomScrollLimit;
                                _menuScrollSpeed = 0;
                                _menuScrollSpeedOn = false;
                            }
                            else if (scrollOffset > 0 || scrollOffset < bottomScrollLimit)
                            {
                                float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                                float deceleration2 = Math.Abs(_menuScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                                float deceleration_per_second = deceleration1 + deceleration2;
                                float distance_from_edge = scrollOffset > 0 ? scrollOffset : scrollOffset - bottomScrollLimit;
                                float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                                float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                                float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                                float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                                float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                                float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                                float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                                float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                                float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                                    * (
                                    Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                                    + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                                    + target_speed_at_edge
                                    )
                                    * canvasheight;
                                if (scrollOffset > 0 ? _menuScrollSpeed <= 0 : _menuScrollSpeed >= 0)
                                {
                                    float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                    _menuScrollSpeed += (-1.0f * deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                                    if (target_factor < 1.0f)
                                    {
                                        _menuScrollSpeed = _menuScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                    }
                                }
                                else
                                    _menuScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                            }
                            else
                            {
                                //if(_menuScrollSpeedReleaseStamp != null)
                                {
                                    long millisecs_elapsed = (DateTime.Now.Ticks - _menuScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                    {
                                        float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                        float deceleration2 = Math.Abs(_menuScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                        float deceleration_per_second = deceleration1 + deceleration2;
                                        _menuScrollSpeed += -1.0f * (float)sgn * ((deceleration_per_second * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle)) / 1000);
                                        if (sgn == 0 || (sgn > 0 && _menuScrollSpeed < 0) || (sgn < 0 && _menuScrollSpeed > 0))
                                            _menuScrollSpeed = 0;
                                    }
                                }
                            }
                            if (isEquipment)
                                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                            else
                                InterlockedMenuScrollOffset = _menuScrollOffset;
                        }
                        //if (!_menuScrollSpeedOn && GHApp.IsAndroid)
                        //{
                        //    if (_menuUpdateGCCounter >= 20)
                        //        doGC = true;
                        //    else
                        //        _menuUpdateGCCounter++;
                        //}
                    }

                    /* Gamepad focus waits for painted row bounds before it scrolls into view */
                    if (IsMenuGamepadFocusPending)
                        ProcessPendingMenuGamepadFocus();

                    /* Callers run on the UI thread: the platform render loop and the animation counter */
                    MenuCanvas.InvalidateSurface();
                    //if(doGC)
                    //{
                    //    _menuUpdateGCCounter = 0;
                    //    GHApp.PlatformService?.CollectGarbage();
                    //    GC.Collect();
                    //}
                }
            }
        }

        public void UpdateTextCanvas(int refreshRateStyle)
        {
            if (TextGrid.ThreadSafeIsVisible && !IsResizing)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedTextCanvasLock)
                {
                    canvasheight = _savedTextCanvasHeight;
                }
                if (canvasheight == 0f)
                    canvasheight = 1f;

                float timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                //float timePassed = 0;
                //if (!_mapUpdateStopWatch.IsRunning)
                //{
                //    timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency();
                //    _mapUpdateStopWatch.Restart();
                //}
                //else
                //{
                //    _mapUpdateStopWatch.Stop();
                //    timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                //    _mapUpdateStopWatch.Restart();
                //}
                lock (_textScrollLock)
                {
                    if (_textScrollSpeedOn)
                    {
                        float speed = _textScrollSpeed; /* pixels per second */
                        float bottomScrollLimit = bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
                        int sgn = Math.Sign(_textScrollSpeed);
                        float delta = speed * timePassed; /* pixels */
                        _textScrollOffset += delta;
                        if (_textScrollOffset < 0 && _textScrollOffset - delta > 0)
                        {
                            _textScrollOffset = 0;
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                        }
                        else if (_textScrollOffset > bottomScrollLimit && _textScrollOffset - delta < bottomScrollLimit)
                        {
                            _textScrollOffset = bottomScrollLimit;
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                        }
                        else if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                        {
                            float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                            float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                            float deceleration_per_second = deceleration1 + deceleration2;
                            float distance_from_edge = _textScrollOffset > 0 ? _textScrollOffset : _textScrollOffset - bottomScrollLimit;
                            float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                            float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                            float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                            float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                            float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                            float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                            float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                            float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                            float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                                * (
                                Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                                + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                                + target_speed_at_edge
                                )
                                * canvasheight;
                            if (_textScrollOffset > 0 ? _textScrollSpeed <= 0 : _textScrollSpeed >= 0)
                            {
                                float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                _textScrollSpeed += (-1.0f * deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                                if (target_factor < 1.0f)
                                {
                                    _textScrollSpeed = _textScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                }
                            }
                            else
                                _textScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                        }
                        else
                        {
                            //if (_textScrollSpeedReleaseStamp != null)
                            {
                                long millisecs_elapsed = (DateTime.Now.Ticks - _textScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                {
                                    float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                    float deceleration2 = Math.Abs(_textScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                    float deceleration_per_second = deceleration1 + deceleration2;
                                    _textScrollSpeed += -1.0f * (float)sgn * ((deceleration_per_second * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle)) / 1000);
                                    if (sgn == 0 || (sgn > 0 && _textScrollSpeed < 0) || (sgn < 0 && _textScrollSpeed > 0))
                                        _textScrollSpeed = 0;
                                }
                            }
                        }
                        InterlockedTextScrollOffset = _textScrollOffset;
                    }
                }

                /* Callers run on the UI thread: the platform render loop and the animation counter */
                TextCanvas.InvalidateSurface();
            }
        }

        public bool PlatformRenderLoopToggled = false;

        private void StartCommandCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => CommandCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(CommandCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime,
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* MoreCommandsGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopCommandCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (CommandCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                CommandCanvas.AbortAnimation("GeneralAnimationCounter");
            //if (_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }

        private void StartMenuCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => MenuCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(MenuCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime, 
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* MenuGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopMenuCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (MenuCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                MenuCanvas.AbortAnimation("GeneralAnimationCounter");
            //if(_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }

        private void StartTextCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => TextCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(TextCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime, 
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* TextGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopTextCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (TextCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                TextCanvas.AbortAnimation("GeneralAnimationCounter");
            //if (_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }

        private double GetAnimationCounterFrameSpeed(int mapRefreshSetting, bool isMainCanvas)
        {
            int fps = UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting);
            if (!isMainCanvas) /* Auxiliary canvas runs at least at 60 FPS, otherwise the same as the main canvas */
            {
                //int auxRefreshRate = UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                //int mainFps = UIUtils.GetMainCanvasAnimationFrequency(refreshRateStyle);
                //if (mainFps > 0)
                //    framespeed *= (double)mainFps / (double)auxRefreshRate;
                fps = Math.Max(60, fps);
            }

            /* Tile animations step on every frame up to 40 fps, every other frame up to 80 fps, every third up to 120 fps,
               and so on, e.g. 30 steps per second at 60 and 90 fps; at 20 fps they advance two steps a frame to get 40 */
            return GHMapFps.GetTileAnimationFrameSpeed(fps);
        }

        /* Main counter runs at the defined Map FPS rate, e.g. 60 fps, 120 fps or 20 fps. It may, however, run at a different speed if the animation system cannot adhere to the full speed. This case is not considered currently. */
        /* General animation counter runs at 30fps or 40 fps based on the factor from GetAnimationCounterFrameSpeed applied on the main counter. This counter is intended for tile animations (also found in the legacy Windows version), which are designed to run at this rate so that there are not overly many frames to take memory / to be drawn by the artist. */ 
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
            return GHMapFps.GetGuiAnimationMultiplier(UIUtils.GetMainCanvasAnimationFrequency(mapRefreshSetting));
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

            lock (_screenFilterLock)
            {
                for (i = _screenFilters.Count - 1; i >= 0 && i < _screenFilters.Count; i--)
                {
                    if (_screenFilters[i].IsFinished(maincountervalue))
                        _screenFilters.RemoveAt(i);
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

        public void HideLoadingScreen()
        {
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameStart);
            DelayedLoadingScreenHide();
            DelayedFadeFromBlackAtStart();
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            StartMainCanvasAnimation();
        }

        public void DelayedLoadingScreenHide()
        {
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoHideLoadingScreen(); };
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoHideLoadingScreen();
                return false;
            });
#endif
        }

        private int _delayedFadeFromBlackAtStartOn = 0;
        public bool DelayedFadeFromBlackAtStartOn { get { return Interlocked.CompareExchange(ref _delayedFadeFromBlackAtStartOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedFadeFromBlackAtStartOn, value ? 1 : 0); } }
        public void DelayedFadeFromBlackAtStart()
        {
            DelayedFadeFromBlackAtStartOn = true;
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs() + GHConstants.FadeFromBlackAtStartExtraDelaySecs);
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoFadeFromBlackAtStart(); };
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs() + GHConstants.FadeFromBlackAtStartExtraDelaySecs), () =>
            {
                DoFadeFromBlackAtStart();
                return false;
            });
#endif
        }

        private void DoHideLoadingScreen()
        {
            /* Callers are a dispatcher timer tick and the UI thread */
            LoadingGrid.IsVisible = false;
        }
        private void DoFadeFromBlackAtStart()
        {
            AppUtils.CollectGarbageAtStart();
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    { 
                        if (Interlocked.CompareExchange(ref _delayedMenuShow, 0, 1) == 1) // If was originally 1, set to 0
                        {
                            //_delayedMenuShow = false;
                            await DoShowMenuCanvas(DelayedMenuShowDoTextHide);
                        }
                        await FadeFromBlackAtStart(GHConstants.FadeFromBlackDurationAtStart);
                        DelayedFadeFromBlackAtStartOn = false;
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


#if GNH_MAUI
        private Color _titleGoldColor = new Color((float)0xD4 / 255, (float)0xA0 / 255, (float)0x17 / 255);
        private Color _popupTransparentBlackColor = new Color(0, 0, 0, (float)0x66 / 255);
        private Color _popupDarkerTransparentBlackColor = new Color(0, 0, 0, (float)0xAA / 255);
#else
        private Color _titleGoldColor = new Color((double)0xD4 / 255, (double)0xA0 / 255, (double)0x17 / 255);
        private Color _popupTransparentBlackColor = new Color(0, 0, 0, (double)0x66 / 255);
        private Color _popupDarkerTransparentBlackColor = new Color(0, 0, 0, (double)0xAA / 255);
#endif
        private GlyphImageSource _popupImageSource = new GlyphImageSource();
        public void DisplayPopupText(DisplayScreenTextData data)
        {
            PopupTitleLabel.Text = data.subtext;
            if ((data.tflags & (ulong)popup_text_flags.POPUP_FLAGS_ADD_QUOTES) != 0)
                PopupLabel.Text = "\"" + data.text + "\"";
            else
                PopupLabel.Text = data.text;

            if (data.style == (int)popup_text_types.POPUP_TEXT_DIALOGUE ||
                data.style == (int)popup_text_types.POPUP_TEXT_ADVICE ||
                data.style == (int)popup_text_types.POPUP_TEXT_MESSAGE ||
                data.style == (int)popup_text_types.POPUP_TEXT_NO_MONSTERS_IN_LIST)
            {
                PopupTitleLabel.TextColor = _titleGoldColor;
                if ((data.tflags & (ulong)popup_text_flags.POPUP_FLAGS_COLOR_TEXT) != 0)
                    PopupLabel.TextColor = UIUtils.NHColor2XColor(data.color, data.attr, false, false);
                else
                    PopupLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, false);
                PopupGrid.BackgroundColor = GHColors.Transparent;
                PopupFrame.BackgroundColor = _popupDarkerTransparentBlackColor;
                if (data.glyph != 0 && data.glyph != GHApp.NoGlyph)
                    PopupTitleLayout.HorizontalOptions = LayoutOptions.Start;
                else
                    PopupTitleLayout.HorizontalOptions = LayoutOptions.Center;
            }
            else if (data.style == (int)popup_text_types.POPUP_TEXT_REVIVAL)
            {
                PopupTitleLabel.TextColor = _titleGoldColor;
                if ((data.tflags & (ulong)popup_text_flags.POPUP_FLAGS_COLOR_TEXT) != 0)
                    PopupLabel.TextColor = UIUtils.NHColor2XColor(data.color, data.attr, false, false);
                else
                    PopupLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, false);
                PopupGrid.BackgroundColor = _popupTransparentBlackColor;
                PopupFrame.BackgroundColor = _popupTransparentBlackColor;
                PopupTitleLayout.HorizontalOptions = LayoutOptions.Center;
            }
            else
            {
                if ((data.tflags & (ulong)popup_text_flags.POPUP_FLAGS_COLOR_TEXT) != 0)
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
                    PopupLabel.TextColor = UIUtils.NHColor2XColor(data.color, data.attr, false, false);
                }
                else
                {
                    PopupTitleLabel.TextColor = UIUtils.NHColor2XColor(data.color, data.attr, false, true);
                    PopupLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, false);
                }
                PopupGrid.BackgroundColor = _popupTransparentBlackColor;
                PopupFrame.BackgroundColor = _popupTransparentBlackColor;
                PopupTitleLayout.HorizontalOptions = LayoutOptions.Center;
            }

            PopupImage.Source = null;
            if (data.glyph != 0 && data.glyph != GHApp.NoGlyph)
            {
                _popupImageSource.ReferenceGamePage = this;
                _popupImageSource.UseUpperSide = (data.tflags & (ulong)popup_text_flags.POPUP_FLAGS_UPPER_SIDE) != 0;
                _popupImageSource.Glyph = data.glyph;
                _popupImageSource.AutoSize = true;
                PopupImage.ActiveGlyphImageSource = _popupImageSource;
                PopupImage.IsVisible = true;
            }
            else
            {
                PopupImage.IsVisible = false;
            }
            BumpGamepadDialogSerial();
            PopupGrid.IsVisible = true;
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

        /* Called on the engine thread when the engine never started. Waits for StartGame, which may still be
           starting the timers, then shows why and returns to the main menu. */
        private void HandleEngineStartFailure(GHGame game, int startResult)
        {
            bool pathNotRepresentable = startResult == GHConstants.RunGnollHackErrorPathNotRepresentable;
            string kind = pathNotRepresentable ? "path-not-representable" : "data-directory";
            string dataPath = _gnollHackService.GetGnollHackPath();
            GHApp.MaybeWriteGHLog("Engine start failed: " + kind, true, GHConstants.SentryGnollHackGeneralCategoryName);
#if SENTRY
            string codePage = "n/a";
            string systemCodePage = "n/a";
            string pathIsAscii = "n/a";
#if WINDOWS || WINDOWS_AVALONIA
            codePage = GHWindowsCodePage.AnsiCodePage.ToString(CultureInfo.InvariantCulture);
            systemCodePage = GHWindowsCodePage.SystemAnsiCodePage.ToString(CultureInfo.InvariantCulture);
            pathIsAscii = GHWindowsCodePage.IsAscii(dataPath) ? "true" : "false";
#endif
            /* The path itself is never sent: it contains the user name */
            SentrySdk.CaptureMessage("Engine start failed: " + kind, scope =>
            {
                scope.SetTag("engine_start_failure", kind);
                scope.SetTag("ansi_code_page", codePage);
                scope.SetTag("system_code_page", systemCodePage);
                scope.SetTag("data_path_ascii", pathIsAscii);
            }, SentryLevel.Error);
#endif
            string message;
            if (pathNotRepresentable)
            {
                string utf8Setting = "open Region in Control Panel, go to the Administrative tab, press \"Change system " +
                    "locale...\", tick \"Beta: Use Unicode UTF-8 for worldwide language support\", and restart the computer.";
                bool olderThan1903 = System.Environment.OSVersion.Version.Build < 18362;
                message = "GnollHack cannot start the game, because the path of its data folder contains characters " +
                    "that Windows cannot pass to the game engine with the current system locale.\n\n" +
                    (olderThan1903
                        ? "Update Windows to version 1903 or later, or " + utf8Setting
                        : "To fix this, " + utf8Setting) +
                    "\n\nData folder: " + dataPath;
            }
            else
            {
                message = "GnollHack could not open its data folder, so the game cannot start. Restart GnollHack and " +
                    "try again.\n\nData folder: " + dataPath;
            }
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    Task startGameTask = _startGameCompleted != null ? _startGameCompleted.Task : null;
                    if (startGameTask != null)
                        await startGameTask;
                    try
                    {
                        await AppUtils.DisplayMessageBox(this, "Cannot Start Game", message, "OK");
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                    game.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.ReturnToMainMenu));
                    DoPolling();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
        }

        protected void GNHThreadProc()
        {
            try
            {
                GHApp.GamePageDestroyedWithGameOn = false;
                GHApp.ClearReplayRestartHandover();
                GHGame curGame = new GHGame(RunGnollHackFlags.None);
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                int startResult = _gnollHackService.StartGnollHack(curGame);
                if (startResult < 0)
                    HandleEngineStartFailure(curGame, startResult);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProc crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        IsGameOn = false;
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Game engine thread crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        protected void GNHThreadProcForRestart()
        {
            try
            {
                GHApp.GamePageDestroyedWithGameOn = false;
                GHGame curGame = new GHGame(RunGnollHackFlags.ForceLastPlayerName);
                curGame.AdoptReplayRestartHandover(GHApp.TakeReplayRestartHandover());
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                int startResult = _gnollHackService.StartGnollHack(curGame);
                if (startResult < 0)
                    HandleEngineStartFailure(curGame, startResult);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProcForRestart crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        IsGameOn = false;
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Game engine thread crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        protected void GNHThreadProcForReplay()
        {
            try
            {
                GHApp.ClearReplayRestartHandover();
                GHGame curGame = new GHGame(RunGnollHackFlags.PlayingReplay);
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                GHApp.PlayReplay(curGame, ReplayFileName);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProcForReplay crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Replay engine crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        private void EnqueueTask(ref List<Task> tasks, Task task)
        {
            if (tasks == null)
                tasks = new List<Task>();
            tasks.Add(task);
        }

        /* The frame timeline's category for the content a request brings */
        private static GHContentEvent ContentEventOf(GHRequestType requestType)
        {
            switch (requestType)
            {
                case GHRequestType.DisplayFloatingText:
                    return GHContentEvent.FloatingText;
                case GHRequestType.DisplayScreenText:
                case GHRequestType.DisplayPopupText:
                case GHRequestType.HidePopupText:
                    return GHContentEvent.ScreenText;
                case GHRequestType.DisplayConditionText:
                    return GHContentEvent.ConditionText;
                case GHRequestType.DisplayGUIEffect:
                    return GHContentEvent.GuiEffect;
                case GHRequestType.DisplayScreenFilter:
                case GHRequestType.FadeToBlack:
                case GHRequestType.FadeFromBlack:
                case GHRequestType.SetToBlack:
                    return GHContentEvent.ScreenFilter;
                case GHRequestType.PrintHistory:
                case GHRequestType.PrintHistoryItem:
                case GHRequestType.PrintTopLine:
                    return GHContentEvent.Message;
                case GHRequestType.ClipAround:
                case GHRequestType.ZoomNormal:
                case GHRequestType.ZoomIn:
                case GHRequestType.ZoomOut:
                case GHRequestType.ZoomMini:
                case GHRequestType.ZoomHalf:
                case GHRequestType.ZoomToScale:
                case GHRequestType.ToggleZoomMini:
                    return GHContentEvent.ViewChange;
                case GHRequestType.ShowMenuPage:
                case GHRequestType.HideMenuPage:
                case GHRequestType.DisplayWindowView:
                case GHRequestType.DestroyWindowView:
                case GHRequestType.HideTextWindow:
                case GHRequestType.UpdateGHWindow:
                case GHRequestType.UpdateGHWindowVisibility:
                    return GHContentEvent.Window;
                default:
                    return GHContentEvent.OtherRequest;
            }
        }

        private List<Task> PollRequestQueue()
        {
            List<Task> tasks = null;
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                GHRequest req;
                bool timelineOn = GHFrameTimeline.IsEnabled;
                long requestWorkStart = 0;
                GHContentEvent requestEvents = GHContentEvent.None;
                while (curGame.RequestQueue.TryDequeue(out req))
                {
                    if (timelineOn)
                    {
                        if (requestWorkStart == 0)
                            requestWorkStart = Stopwatch.GetTimestamp();
                        requestEvents |= ContentEventOf(req.RequestType);
                    }
                    try
                    {
                        if (IsRadialMenuOpen && ClosesRadialMenu(req.RequestType))
                            DismissRadialMenu(GHRadialCloseReason.Superseded);
                        switch (req.RequestType)
                        {
                            case GHRequestType.PrintHistory:
                                PrintHistory(req.MessageHistory);
                                break;
                            case GHRequestType.PrintHistoryItem:
                                //PrintHistoryItem(req.MessageHistoryItem);
                                break;
                            case GHRequestType.PrintTopLine:
                                PrintTopLine(req.RequestString, req.RequestStringAttributes);
                                break;
                            case GHRequestType.ShowYnResponses:
                                ShowYnResponses(req.RequestInt, req.RequestAttr, req.RequestNhColor, req.RequestGlyph, req.TitleString, req.RequestString, req.Responses, req.ResponseDescriptions, req.IntroLineString, req.RequestFlags, req.RequestDefaultResponse);
                                break;
                            case GHRequestType.HideYnResponses:
                                HideYnResponses();
                                break;
                            case GHRequestType.ShowDirections:
                                _directionPromptVerb = req.RequestString;
                                _directionPromptObject = req.RequestString2;
                                DoShowDirections();
                                OpenGamepadDirectionRadialForPrompt();
                                break;
                            case GHRequestType.HideDirections:
                                DoHideDirections();
                                if (IsGamepadDirectionRadial(_radialState.Definition))
                                    DismissRadialMenu(GHRadialCloseReason.Superseded);
                                break;
                            case GHRequestType.GetChar:
                                GetChar();
                                break;
                            case GHRequestType.AskName:
                                EnqueueTask(ref tasks, AskName(req.RequestString, req.RequestString2, req.RequestString3));
                                break;
                            case GHRequestType.HideAskNamePage:
                                EnqueueTask(ref tasks, HideAskNamePage());
                                break;
                            case GHRequestType.GetLine:
                                GetLine(req.RequestString, req.PlaceHolderString, req.DefValueString, req.IntroLineString, req.InitialTextString, req.RequestInt, req.RequestAttr, req.RequestNhColor);
                                break;
                            case GHRequestType.HideGetLine:
                                HideGetLine();
                                break;
                            case GHRequestType.EnterGetLineText:
                                EnterGetLineText(req.RequestString);
                                break;
                            case GHRequestType.ReturnToMainMenu:
                                //IsGameOn = false;
                                MainGrid.IsEnabled = false;
                                //ClearMap();
                                StopCanvasAnimations();
                                StopTimers();
                                //CurrentGame = null;
                                //GHApp.CurrentGHGame = null;
                                GHApp.GameStarted = false;
                                GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameEnd);
                                if (PlayingReplay)
                                    DeviceDisplay.KeepScreenOn = false;
                                EnqueueTask(ref tasks, ReturnToMainMenu());
                                break;
                            case GHRequestType.RestartGame:
                                EnqueueTask(ref tasks, RestartGame());
                                break;
                            case GHRequestType.RestartReplay:
                                EnqueueTask(ref tasks, RestartReplay());
                                break;
                            case GHRequestType.RestartGameAfterPageDestruction:
                                EnqueueTask(ref tasks, RestartGameAfterPageDestruction());
                                break;
                            case GHRequestType.ShowMenuPage:
                                EnqueueTask(ref tasks, ShowMenuCanvas(req.RequestMenuInfo != null ? req.RequestMenuInfo : new GHMenuInfo(ghmenu_styles.GHMENU_STYLE_GENERAL), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideMenuPage:
                                EnqueueTask(ref tasks, DelayedMenuHide());
                                break;
                            case GHRequestType.ShowOutRipPage:
                                EnqueueTask(ref tasks, ShowOutRipPage(req.RequestOutRipInfo != null ? req.RequestOutRipInfo : new GHOutRipInfo("", 0, "", ""), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideOutRipPage:
                                EnqueueTask(ref tasks, HideOutRipPage());
                                break;
                            case GHRequestType.DestroyWindowView:
                                DestroyWindowView(req.RequestInt);
                                break;
                            case GHRequestType.DisplayWindowView:
                                EnqueueTask(ref tasks, DisplayWindowView(req.RequestInt));
                                break;
                            case GHRequestType.HideTextWindow:
                                EnqueueTask(ref tasks, DelayedTextHide());
                                break;
                            case GHRequestType.HideLoadingScreen:
                                HideLoadingScreen();
                                break;
                            case GHRequestType.ClearContextMenu:
                                //ClearContextMenu();
                                break;
                            case GHRequestType.AddContextMenu:
                                //AddContextMenu(req.ContextMenuData);
                                break;
                            case GHRequestType.DisplayFloatingText:
                                DisplayFloatingText(req.FloatingTextData);
                                break;
                            case GHRequestType.DisplayScreenText:
                                DisplayScreenText(req.ScreenTextData);
                                break;
                            case GHRequestType.DisplayPopupText:
                                DisplayPopupText(req.ScreenTextData);
                                break;
                            case GHRequestType.HidePopupText:
                                HidePopupGrid();
                                break;
                            case GHRequestType.DisplayGUIEffect:
                                DisplayGUIEffect(req.GUIEffectData);
                                break;
                            case GHRequestType.ShowSkillButton:
                                //lSkillButton.IsVisible = true;
                                break;
                            case GHRequestType.HideSkillButton:
                                //lSkillButton.IsVisible = false;
                                break;
                            case GHRequestType.FadeToBlack:
                                EnqueueTask(ref tasks, FadeToBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.FadeFromBlack:
                                EnqueueTask(ref tasks, FadeFromBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.SetToBlack:
                                SetToBlack();
                                break;
                            case GHRequestType.ShowGUITips:
                                ShowGUITips(true);
                                break;
                            case GHRequestType.CrashReport:
                                EnqueueTask(ref tasks, ReportCrashDetected());
                                break;
                            case GHRequestType.Panic:
                                EnqueueTask(ref tasks, ReportPanic(req.RequestString));
                                break;
                            case GHRequestType.Message:
                                EnqueueTask(ref tasks, ShowMessage(req.TitleString, req.RequestString));
                                break;
                            case GHRequestType.YnConfirmation:
                                EnqueueTask(ref tasks, YnConfirmation(req.TitleString, req.RequestString, req.RequestString2, req.DefValueString));
                                break;
                            case GHRequestType.DisplayConditionText:
                                DisplayConditionText(req.ConditionTextData);
                                break;
                            case GHRequestType.DisplayScreenFilter:
                                DisplayScreenFilter(req.ScreenFilterData);
                                break;
                            case GHRequestType.SaveAndDisableTravelMode:
                                _savedMapTravelMode = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelMode:
                                if (MapTravelMode != _savedMapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveAndDisableTravelModeOnLevel:
                                _savedMapTravelModeOnLevel = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelModeOnLevel:
                                if (MapTravelMode != _savedMapTravelModeOnLevel)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.PostDiagnosticData:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostGameStatus:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostXlogEntry:
                                _mainPage.EnqueuePost(new GHPost(1, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostBonesFile:
                                _mainPage.EnqueuePost(new GHPost(2, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostReplayFile:
                                _mainPage.EnqueuePost(new GHPost(3, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.DebugLog:
                                WriteDebugLog(req.RequestString, req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.CloseAllDialogs:
                                CloseAllDialogs();
                                break;
                            case GHRequestType.UseLongerMessageHistory:
                                LongerMessageHistory = req.RequestBool;
                                GHApp.SavedLongerMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.UseHideMessageHistory:
                                HideMessageHistory = req.RequestBool;
                                GHApp.SavedHideMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.InformRecordingWentOff:
                                GHApp.RecordGame = false;
                                try
                                {
                                    Preferences.Set("RecordGame", false);
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine(ex);
                                }
                                EnqueueTask(ref tasks, InformRecordingWentOff());
                                break;
                            case GHRequestType.ToggleMenuPositionSaving:
                                ToggleMenuPositionSaving(req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.ClipAround:
                                SetTargetClip(req.RequestInt, req.RequestInt2, req.RequestBool, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                                break;
                            case GHRequestType.GameEnded:
                                GameEnded = true;
                                break;
                            case GHRequestType.ZoomNormal:
                                SetZoomNormal();
                                break;
                            case GHRequestType.ZoomIn:
                                ZoomIn();
                                break;
                            case GHRequestType.ZoomOut:
                                ZoomOut();
                                break;
                            case GHRequestType.ZoomMini:
                                SetZoomMini();
                                break;
                            case GHRequestType.ZoomHalf:
                                SetZoomHalf();
                                break;
                            case GHRequestType.ZoomToScale:
                                break;
                            case GHRequestType.SaveZoom:
                                break;
                            case GHRequestType.RestoreZoom:
                                break;
                            case GHRequestType.ToggleZoomMini:
                                ToggleZoomMiniButton_Clicked(this, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveFileTrackingSave:
                                EnqueueTask(ref tasks, DoSaveFileTrackingSave(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.SaveFileTrackingLoad:
                                EnqueueTask(ref tasks, DoSaveFileTrackingLoad(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.ClearPetData:
                                //ClearPetData();
                                break;
                            case GHRequestType.AddPetData:
                                //AddPetData(req.MonstInfoData);
                                break;
                            case GHRequestType.UpdateGHWindow:
                                UpdateGHWindow(req.RequestInt, req.RequestingGHWindow);
                                break;
                            case GHRequestType.UpdateGHWindowVisibility:
                                UpdateGHWindowVisibility(req.RequestInt, req.RequestBool);
                                break;
                            case GHRequestType.KeyboardFocus:
                                GHApp.DoKeyboardFocus();
                                break;
                            case GHRequestType.UpdateShortcutLabels:
                                DoUpdateButtonShortcutLabels();
                                break;
                            case GHRequestType.GameEnteredMoveloop:
                                GameEnteredMoveloop = true;
                                break;
                            case GHRequestType.ProcessPendingAchievements:
                                GHApp.ProcessPendingAchievements();
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        /* Probably we should have a better handling of failed requests, but this is difficult so in order not to get requests that fail continuously, degrading performance */
                        Debug.WriteLine(ex);
                    }
                }
                if (requestWorkStart != 0)
                    GHFrameTimeline.AddRequestWork(requestEvents, Stopwatch.GetTimestamp() - requestWorkStart);
            }
            return tasks;
        }

        private readonly object _localWindowLock = new object();
        private GHPublishedWindow[] _localGHWindows = new GHPublishedWindow[GHConstants.MaxGHWindows];
        private int _localMapWindowId = 0;
        private int _localMessageWindowId = 0;
        private int _localStatusWindowId = 0;
        public void UpdateGHWindow(int winid, GHPublishedWindow ghWindow)
        {
            if (ghWindow == null)
                return;
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            lock (_localWindowLock)
            {
                GHPublishedWindow oldWin = _localGHWindows[winid];
                if (ghWindow.AutoPlacement && oldWin != null)
                {
                    ghWindow.Left = oldWin.Left;
                    ghWindow.Top = oldWin.Top;
                }
                _localGHWindows[winid] = ghWindow;
                switch(ghWindow.WindowType)
                {
                    case GHWinType.Map:
                        _localMapWindowId = winid;
                        break;
                    case GHWinType.Message:
                        _localMessageWindowId = winid;
                        break;
                    case GHWinType.Status:
                        _localStatusWindowId = winid;
                        break;
                    default:
                        break;
                }
            }
        }
        private void UpdateGHWindowVisibility(int winid, bool isVisible)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            lock (_localWindowLock)
            {
                if (_localGHWindows[winid] != null)
                    _localGHWindows[winid].Visible = isVisible;
            }
        }
        public void GetWindowIds(out int mapWindowId, out int messageWindowId, out int statusWindowId)
        {
            lock (_localWindowLock)
            {
                mapWindowId = _localMapWindowId;
                messageWindowId = _localMessageWindowId;
                statusWindowId = _localStatusWindowId;
            }
        }

        public async Task DoSaveFileTrackingSave(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (string.IsNullOrEmpty(fileName))
            {
                await AppUtils.DisplayMessageBox(this, "No File Name for Save File Tracking", "The file name for save file tracking is null or empty. Aborting tracking after saving.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, 10));
                return;
            }

            if (!await CheckSaveFileTrackingCredentials(GHRequestType.SaveFileTrackingSave))
                return;

            while (!GHApp.HasInternetAccess)
            {
                bool retry = await AppUtils.DisplayMessageBox(this, "No Internet for Save File Tracking",
                    "Save file tracking needs an internet connection to register this save on the server. Switch the internet on and select Retry."
                    + "\n\nIf you skip, this save is not registered, and when you load it you will be asked to mark it unsuccessfully tracked.",
                    "Retry", "Skip");
                if (!retry)
                {
                    GHApp.MaybeWriteGHLog("Save file tracking skipped on save: no internet connection");
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, 13));
                    return;
                }
            }

            SendResult res = await GHApp.SendSaveFileTrackingSaveRequest(this, timeStamp, fileName, fileLength, sha256hash);
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, res.IsSuccess ? 0 : res.IsException ? 1000 : (int)res.StatusCode));
        }

        public async Task DoSaveFileTrackingLoad(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (string.IsNullOrEmpty(fileName))
            {
                await AppUtils.DisplayMessageBox(this, "No File Name for Save File Tracking", "The file name for save file tracking is null or empty. Aborting tracking after loading.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 10));
                return;
            }
            if (!File.Exists(fileName + GHConstants.SaveFileTrackingSuffix))
            {
                await AppUtils.DisplayMessageBox(this, "No Tracking File for Save File", "The tracking file for the save file \'" + fileName + "' does not exist. Aborting tracking after loading.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 11));
                return;
            }

            if (!await CheckSaveFileTrackingCredentials(GHRequestType.SaveFileTrackingLoad))
                return;

            while (!GHApp.HasInternetAccess)
            {
                bool retry = await AppUtils.DisplayMessageBox(this, "No Internet for Save File Tracking",
                    "Save file tracking needs an internet connection to verify this save on the server. Switch the internet on and select Retry."
                    + "\n\nIf you cancel, you will be asked whether to mark this save unsuccessfully tracked or return to the main menu.",
                    "Retry", "Cancel");
                if (!retry)
                {
                    GHApp.MaybeWriteGHLog("Save file tracking cancelled on load: no internet connection");
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 13));
                    return;
                }
            }

            SendResult res = await GHApp.SendSaveFileTrackingLoadRequest(this, timeStamp, fileName, fileLength, sha256hash);
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, res.IsSuccess ? 0 : res.IsException ? 1000 : (int)res.StatusCode));
        }

        /* Response code 12: tracking skipped because the account credentials are blank.
           13: tracking skipped because there is no internet connection.
           10 and 11 are the file-name and tracking-file checks above. */
        private async Task<bool> CheckSaveFileTrackingCredentials(GHRequestType requestType)
        {
            if (GHApp.HasXlogCredentials)
                return true;

            bool hasNoUserName = string.IsNullOrWhiteSpace(GHApp.XlogUserName);
            bool hasNoPassword = string.IsNullOrWhiteSpace(GHApp.XlogPassword);
            string missing = hasNoUserName && hasNoPassword ? "user name and password are" : hasNoUserName ? "user name is" : "password is";
            await AppUtils.DisplayMessageBox(this, "Save File Tracking Credentials Missing", "Your GnollHack account " + missing + " missing but save file tracking is on. Please go to Settings and either switch save file tracking off or add user name and password under Server Posting section.", "OK");
            GHApp.MaybeWriteGHLog("Save file tracking skipped: account credentials are not set (" + requestType + ")");
            GHGame curGame = GHApp.CurrentGHGame;
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, requestType, 12));
            return false;
        }


        private readonly object _menuPositionLock = new object();
        private bool[] _menuPositionSavingOn = new bool[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private float[] _savedMenuScrollOffset = new float[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private float[] _savedMenuEquipmentScrollOffset = new float[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private bool[] _savedEquipmentSideOn = new bool[(int)ghmenu_styles.MAX_GHMENU_STYLES];

        private void ToggleMenuPositionSaving(int menuStyle, int toggleValue)
        {
            lock (_menuPositionLock)
            {
                _menuPositionSavingOn[menuStyle] = toggleValue != 0;
                _savedMenuScrollOffset[menuStyle] = 0.0f;
                _savedMenuEquipmentScrollOffset[menuStyle] = 0.0f;
                _savedEquipmentSideOn[menuStyle] = false;
                _savedMenuFocusIndex[menuStyle] = -1;
            }
        }

        private async Task InformRecordingWentOff()
        {
            await AppUtils.DisplayMessageBox(this, "Recording Switched Off", "Game recording has been switched off due to critically low disk space.", "OK");
        }

        private void CloseAllDialogs()
        {
            StopMenuCanvasAnimation();
            StopTextCanvasAnimation();

            TextGrid.IsVisible = false;
            MenuGrid.IsVisible = false;
            MenuWindowGlyphImage.StopAnimation();
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
            if (GetLineGrid.IsVisible)
                GHScreenKeyboard.Hide();
            GetLineGrid.IsVisible = false;
            PopupGrid.IsVisible = false;
            TextWindowGlyphImage.StopAnimation();
            YnGrid.IsVisible = false;
            DoHideDirections();

            if (!LoadingGrid.IsVisible && ( !IsMainCanvasOn || /* !MainGrid.IsVisible || */ (!MainCanvasView.AnimationIsRunning("GeneralAnimationCounter") && !GHApp.UsePlatformRenderLoop)))
            {
                //MainGrid.IsVisible = true;
                IsMainCanvasOn = true;
                RefreshScreen = true;
                StartMainCanvasAnimation();
            }
        }

        private void WriteDebugLog(string log_str, int log_type, int log_param)
        {
            if (!string.IsNullOrWhiteSpace(log_str))
            {
                switch (log_type)
                {
                    default:
                    case (int)debug_log_types.DEBUGLOG_GENERAL: /* Both release and debug modes */
                        GHApp.MaybeWriteGHLog(log_str);
                        break;
                    case (int)debug_log_types.DEBUGLOG_DEBUG_ONLY: /* Debug mode only */
#if DEBUG
                        GHApp.MaybeWriteGHLog(log_str);
#endif
                        break;
                    case (int)debug_log_types.DEBUGLOG_FILE_DESCRIPTOR:
                        break;
                }
            }
        }

        private void DestroyWindowView(int winid)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            GHPublishedWindow win = null;
            lock (_localWindowLock)
            {
                win = _localGHWindows[winid];
            }
            if (win != null)
            {
                _localGHWindows[winid] = null;
                win.Visible = false;
                switch (win.WindowType)
                {
                    case GHWinType.Map:
                        _localMapWindowId = 0;
                        break;
                    case GHWinType.Message:
                        _localMessageWindowId = 0;
                        break;
                    case GHWinType.Status:
                        _localStatusWindowId = 0;
                        break;
                    default:
                        break;
                }
            }
        }

        private async Task DisplayWindowView(int winid)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            GHPublishedWindow window = null;
            lock (_localWindowLock)
            {
                window = _localGHWindows[winid];
            }
            if(window != null)
                await ShowWindowCanvas(window);
        }

        private async Task ShowWindowCanvas(GHPublishedWindow window)
        {
            BumpGamepadDialogSerial();
            List<GHPublishedWindowRow> strs = window.PutStrs;
            /* Cancel delayed text hide */
#if GNH_MAUI
            StopTextHideTimers();
#endif
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideCancelled = true;
            }

            /* Cancel delayed touch hide */
            bool dohidemenu = false;
            //lock(_menuHideCancelledLock)
            {
                if (MenuHideOn)
                {
#if GNH_MAUI
                    StopMenuHideTimers();
#endif
                    MenuHideCancelled = true;
                    dohidemenu = true;
                }
            }

            /* On iOS, hide TextStack to start fade in */
            if (GHApp.IsiOS)
            {
                TextStack.IsVisible = false;
            }

            RefreshScreen = false;

            lock (_textScrollLock)
            {
                _textScrollOffset = 0;
                _textScrollSpeed = 0;
                _textScrollSpeedOn = false;
                _textScrollSpeedRecords.Clear();
                InterlockedTextScrollOffset = _textScrollOffset;
            }

            TextCanvas.RevertBlackAndWhite = !GHApp.DarkMode;

            TextWindowGlyphImage.Source = null;

            _textGlyphImageSource.ReferenceGamePage = this;
            _textGlyphImageSource.AutoSize = true;
            _textGlyphImageSource.ObjData = window.ObjData;
            _textGlyphImageSource.Glyph = window.Glyph;
            _textGlyphImageSource.UseUpperSide = window.UseUpperSide;

            float customScale = GHApp.CustomScreenScale;
            TextWindowGlyphImage.WidthRequest = 75 * customScale;
            TextWindowGlyphImage.HeightRequest = 75 * customScale;
            TextWindowGlyphImage.ActiveGlyphImageSource = TextGlyphImage;
            TextWindowGlyphImage.IsVisible = IsTextGlyphVisible;

            //lock (TextCanvas.TextItemLock)
            {
                List<GHPublishedWindowRow> items = null;
                if (window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_PAGER_GENERAL || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_PAGER_SPEAKER 
                    || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_HAS_INDENTED_TEXT || window.WindowStyle == ghwindow_styles.GHWINDOW_STYLE_DISPLAY_FILE_WITH_INDENTED_TEXT)
                {
                    items = new List<GHPublishedWindowRow>();
                    UIUtils.ProcessAdjustedItems(items, strs);
                }
                else
                    items = strs;

                TextTouchDictionary.Clear();
                TextCanvas.PublishedWindow = window;

                TextCanvas.PutStrItems = items;
            }

            if (PlayingReplay)
            {
                TextStack.IsEnabled = false;
                TextCanvas.IsEnabled = false;
                TextCanvas.EnableTouchEvents = false;
            }

            if (GHApp.IsiOS)
            {
                /* On iOS, fade in the text window. NOTE: this was originally a work-around for bad layout performance on iOS */
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(1.0 / 20);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { DoiOSShowTextStack(dohidemenu); };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / 20), () =>
                {
                    DoiOSShowTextStack(dohidemenu);
                    return false;
                });
#endif
            }
            else
            {
                //MainGrid.IsVisible = false;
                /* Before the fade, so that a hide during the fade is not overridden */
                IsMainCanvasOn = false;
                if (MenuFadeEffects && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                {
                    TextGrid.Opacity = 0;
                    TextGrid.IsVisible = true;
#if GNH_MAUI
                    await TextGrid.FadeToAsync(1.0);
#else
                    await TextGrid.FadeTo(1.0);
#endif
                }
                else
                    TextGrid.IsVisible = true;
                if (dohidemenu)
                {
                    MenuGrid.IsVisible = false;
                }
            }

            StopMainCanvasAnimation();
            StartTextCanvasAnimation();
        }

        private void DoiOSShowTextStack(bool dohidemenu)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        TextStack.CancelAnimations();
                        TextStack.Opacity = 0.0;
                        TextStack.IsVisible = true;

                        TextGrid.IsVisible = true;
                        IsMainCanvasOn = false;
                        if (dohidemenu)
                        {
                            MenuGrid.IsVisible = false;
                        }
#if !GNH_MAUI
                        TextStack.ForceLayout();
#endif
#if GNH_MAUI
                        await TextStack.FadeToAsync(1.0, 256);
#else
                        await TextStack.FadeTo(1.0, 256);
#endif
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

        private GlyphImageSource _menuGlyphImageSource = new GlyphImageSource();

        public GlyphImageSource MenuGlyphImage
        {
            get
            {
                return _menuGlyphImageSource;
            }
        }

        public bool IsMenuGlyphVisible
        {
            get
            {
                return (Math.Abs(_menuGlyphImageSource.Glyph) > 0 && _menuGlyphImageSource.Glyph != GHApp.NoGlyph);
            }
        }


        private void PrintTopLine(string str, uint attributes)
        {

        }

        private GlyphImageSource _ynImageSource = new GlyphImageSource();
        private string _ynResponses = null;
        private int _ynDefaultResponse = 0; /* the default answer character of the shown y/n question, 0 = none */
        private void ShowYnResponses(int style, int attr, int color, int glyph, string title, string question, string responses, string descriptions, string introline, ulong ynflags, int defaultResponse)
        {
            _ynDefaultResponse = defaultResponse;
            string[] descr_list = null;
            if (descriptions != null)
            {
                descr_list = descriptions.Split('\n');
            }

            /* Title Label */
            if (title == null)
            {
                YnTitleLabel.IsVisible = false;
                YnTitleLabel.Text = "";
                YnTitleLabel.TextColor = GHColors.White;
            }
            else
            {
                YnTitleLabel.Text = title;
                YnTitleLabel.IsVisible = true;
                YnQuestionLabel.TextColor = GHColors.White;
                switch (style)
                {
                    case (int)yn_function_styles.YN_STYLE_MONSTER_QUESTION:
                        YnTitleLabel.TextColor = _titleGoldColor;
                        break;
                    default:
                        YnTitleLabel.TextColor = UIUtils.NHColor2XColor(color, attr, false, true);
                        break;
                }
            }

            /* Title Glyph */
            YnImage.Source = null;
            if (glyph != 0 && glyph != GHApp.NoGlyph)
            {
                YnTitleLayout.HorizontalOptions = LayoutOptions.Start;
                _ynImageSource.ReferenceGamePage = this;
                _ynImageSource.UseUpperSide = (ynflags & 1) != 0;
                _ynImageSource.Glyph = glyph;
                _ynImageSource.AutoSize = true;
                YnImage.ActiveGlyphImageSource = _ynImageSource;
                YnImage.IsVisible = true;
            }
            else
            {
                YnTitleLayout.HorizontalOptions = LayoutOptions.Center;
                YnImage.IsVisible = false;
            }

            if (!YnImage.IsVisible && !YnTitleLabel.IsVisible)
                YnTitleLayout.IsVisible = false;
            else
                YnTitleLayout.IsVisible = true;

            string txt;
            /* Question */
            if(!string.IsNullOrWhiteSpace(introline))
                txt = introline + " ";
            else
                txt = "";

            if (!string.IsNullOrWhiteSpace(question))
                txt += question;

            YnQuestionLabel.Text = txt;

            /* Buttons */
            LabeledImageButton[] btnList = { ZeroButton, FirstButton, SecondButton, ThirdButton, FourthButton };
            if (responses == null || responses.Length == 0)
                return;
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    if (i < responses.Length)
                    {
                        btnList[i].BtnLetter = responses[i];
                        if (descriptions != null && descr_list != null && descr_list.Length > i)
                            btnList[i].LblText = descr_list[i];
                        else
                            btnList[i].LblText = btnList[i].BtnLetter.ToString();
                        btnList[i].IsVisible = true;
                    }
                    else
                    {
                        btnList[i].BtnLetter = '?';
                        btnList[i].LblText = "?";
                        btnList[i].IsVisible = false;
                    }
                    btnList[i].ImgSourcePath = GetYnImgSourcePath(btnList[i].BtnLetter, btnList[i].LblText);
                    //if (PlayingReplay)
                    //    btnList[i].IsEnabled = false;
                }
            }
            _ynResponses = responses;

            float inverseCanvasScale = GHApp.DisplayDensity;
            float customScale = GHApp.CustomScreenScale;
            bool usingDesktopButtons = DesktopButtons;
            bool usingSimpleCmdLayout = UseSimpleCmdLayout;
            bool showShortcuts = GHApp.ShowKeyboardShortcuts;
            int stoneButtonRows = StoneButtonGrid.RowDefinitions?.Count ?? 0;
            for (int i = 0; i < 5; i++)
                btnList[i].SetSideSize(_currentPageWidth, _currentPageHeight, usingDesktopButtons, usingSimpleCmdLayout, false, stoneButtonRows, inverseCanvasScale, customScale);

            YnButtonStack.HeightRequest = btnList[0].GridHeight;
            switch(style)
            {
                case (int)yn_function_styles.YN_STYLE_END:
                    YnGrid.BackgroundColor = GHColors.VeryTransparentBlack;
                    YnFrame.BackgroundColor = GHColors.LessTransparentBlack;
                    break;
                default:
                    YnGrid.BackgroundColor = GHColors.SemiTransparentBlack;
                    YnFrame.BackgroundColor = GHColors.SemiTransparentBlack;
                    break;
            }
            InitYnGamepadFocus();
            YnGrid.IsVisible = true;
        }

        private string GetYnImgSourcePath(char ch, string desc)
        {
            string res = "resource://" + GHApp.AppResourceName + ".Assets.UI.missing_icon.png";
            switch (ch)
            {
                case 'm':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.name.png";
                    break;
                case 's':
                case 'i':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.inventory.png";
                    break;
                case 'd':
                    if (desc != null && desc.Length >= 4 && desc.Substring(0, 4) == "Drop")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.dropmany.png";
                    else if (desc == "Disarm")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yes.png";
                    break;
                case 'y':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yes.png";
                    break;
                case 'n':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.no.png";
                    break;
                case 'q':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.cancel.png";
                    break;
                case 'a':
                    if (desc == "Auto")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.autostash.png";
                    else
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yestoall.png";
                    break;
                case 'r':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.rightring.png";
                    break;
                case 'l':
                    if (desc == "Load")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.load.png";
                    else
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.leftring.png";
                    break;
                default:
                    break;
            }
            return res;
        }

        private void HideYnResponses()
        {
            YnGrid.IsVisible = false;
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.YnAnswer);
        }
        private void DoShowDirections()
        {
            ShowDirections = true;
            ShowNumberPad = false;
        }
        private void DoHideDirections()
        {
            ShowDirections = false;
            ShowNumberPad = false;
            _directionPromptVerb = null;
            _directionPromptObject = null;
        }
        public void DoShowNumberPad()
        {
            if (!ShowDirections)
                ShowNumberPad = true;
        }

        public void ShowGUITips(bool is_game_start)
        {
            _blockingTipView = is_game_start;
            ShownTip = is_game_start ? 0 : 1;
            DismissRadialMenu(GHRadialCloseReason.Superseded);
            BumpGamepadDialogSerial();
            TipView.IsVisible = true;
            TipView.InvalidateSurface();
        }
        //private readonly object _msgHistoryLock = new object();
        private GHMsgHistorySpan _msgHistory = null;
        private void PrintHistory(GHMsgHistorySpan msgHistory)
        {
            //lock(_msgHistoryLock)
            //{
            //    _msgHistory = msgHistory;
            //}
            Interlocked.Exchange(ref _msgHistory, msgHistory);
            RefreshMsgHistoryRowCounts = true;
        }

        //private void PrintHistoryItem(GHMsgHistoryItem msgHistoryItem)
        //{
        //    lock (_msgHistoryLock)
        //    {
        //        if (_msgHistory == null)
        //            _msgHistory = new List<GHMsgHistoryItem>(GHConstants.MaxMessageHistoryLength + 1);
        //        _msgHistory.Add(msgHistoryItem);
        //    }
        //    RefreshMsgHistoryRowCounts = true;
        //}

        private async Task AskName(string modeName, string modeDescription, string replayEnteredPlayerName)
        {
            var namePage = new NamePage(this, modeName, modeDescription, replayEnteredPlayerName);
            await GHApp.PushModalPageAsync(namePage);
        }

        private int _getLineStyle = 0;
        private Regex _getLineRegex = null;
        private string _getLineInitialText = null;
        /* The starting caret or selection is applied again after the entry's first focus on this prompt */
        private bool _getLineInitialSelectionPending = false;
        private void GetLine(string query, string placeholder, string linesuffix, string introline, string initialText, int style, int attr, int color)
        {
#if GNH_MAUI
            GetLineFrame.Stroke = SolidColorBrush.Black;
#else
            GetLineFrame.BorderColor = GHColors.Black;
#endif
            GetLineOkButton.IsEnabled = true;
            GetLineCancelButton.IsEnabled = true;
            GetLineQuestionMarkButton.IsEnabled = true;
            GetLineMenuButton.IsEnabled = true;

            Color clr = UIUtils.NHColor2XColor(color, attr, false, false); /* Non-title / white coloring works better here */
            string PlaceHolderText = null;
            if (!string.IsNullOrWhiteSpace(placeholder) && placeholder.Length > 0)
            {
                PlaceHolderText = char.ToUpper(placeholder[0]) + placeholder.Substring(1);
            }

            if (!string.IsNullOrWhiteSpace(introline))
                GetLineCaption.Text = introline + " ";
            else
                GetLineCaption.Text = "";

            if (!string.IsNullOrEmpty(query))
                GetLineCaption.Text += query;

            if (!string.IsNullOrWhiteSpace(linesuffix) && linesuffix != " -")
                GetLineCaption.Text += " " + linesuffix;

            GetLineCaption.TextColor = clr;

            GetLineEntryText.Text = "";
            GetLineEntryText.MaxLength = GHConstants.BUFSZ - 1;
            _getLineInitialText = initialText;
            _getLineInitialSelectionPending = !string.IsNullOrEmpty(initialText);
            if (_getLineInitialSelectionPending)
                GetLineEntryText.Text = initialText;
            GetLineQuestionMarkButton.IsVisible = false;
            GetLineMenuButton.IsVisible = false;
            GetLineEntryText.IsEnabled = true;
            GetLineEntryText.IsVisible = true;
            GetLineEntryText.Keyboard = Keyboard.Default;
            GetLineEntryText.WidthRequest = 320;
            GetLineAutoComplete.Text = "";
            GetLineAutoComplete.IsVisible = false;

            _getLineStyle = style;
            if (_getLineInitialSelectionPending)
                SetGetLineInitialSelection();
            _getLineRegex = null;
            GetLineCancelButton.Text = "Cancel";

            switch (style)
            {
                case (int)getline_types.GETLINE_EXTENDED_COMMAND:
                    GetLineEntryText.WidthRequest = 230;
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineAutoComplete.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the command";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_]{0,64}$");
                    break;
                case (int)getline_types.GETLINE_LEVELPORT:
                    GetLineEntryText.Placeholder = "Type the level here";
                    GetLineEntryText.Keyboard = Keyboard.Numeric;
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_? ]{0,32}$");
                    /* '*' could be possible as well, but not implemented at the moment */
                    break;
                case (int)getline_types.GETLINE_WIZ_LEVELPORT:
                    GetLineEntryText.WidthRequest = 230;
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the level";
                    GetLineEntryText.Keyboard = Keyboard.Numeric;
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_? ]{0,32}$");
                    break;
                case (int)getline_types.GETLINE_LEVEL_CHANGE:
                case (int)getline_types.GETLINE_NUMBERS_ONLY:
                    GetLineEntryText.WidthRequest = 240;
                    GetLineEntryText.Keyboard = Keyboard.Numeric;
                    if (style == (int)getline_types.GETLINE_LEVEL_CHANGE)
                        GetLineEntryText.Placeholder = "Type the level here";
                    else
                        GetLineEntryText.Placeholder = "Type the number here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_? ]{0,32}$");
                    break;
                case (int)getline_types.GETLINE_WISHING:
                    GetLineEntryText.Placeholder = "Type your wish here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \(\:\)\+\-\'\’]{0,128}$");
                    GetLineCancelButton.Text = "Random";
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_GENESIS:
                case (int)getline_types.GETLINE_POLYMORPH:
                case (int)getline_types.GETLINE_GENOCIDE:
                case (int)getline_types.GETLINE_MONSTER:
                    GetLineEntryText.Placeholder = "Type the monster here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \-]{0,64}$");
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_MONSTER_CLASS:
                    GetLineEntryText.WidthRequest = 230;
                    GetLineEntryText.MaxLength = 1;
                    GetLineQuestionMarkButton.IsVisible = true;
                    GetLineEntryText.Placeholder = "Type the monster class";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \'\&\#\:\;]{0,64}$");
                    GetLineMenuButton.IsVisible = true;
                    break;
                case (int)getline_types.GETLINE_TUNE:
                    GetLineEntryText.WidthRequest = 240;
                    GetLineEntryText.Placeholder = "Type the tune here";
                    _getLineRegex = new Regex(@"^[A-Za-z]{0,10}$");
                    break;
                case (int)getline_types.GETLINE_QUESTION:
                    GetLineEntryText.Placeholder = "Type the answer here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-\']{0,128}$");
                    break;
                case (int)getline_types.GETLINE_MENU_SEARCH:
                    GetLineEntryText.Placeholder = "Type the search here";
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \`\|\~\^\""\'\%\/\\\[\]\{\}\$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-]{0,128}$");
                    break;
                default:
                    if (PlaceHolderText != null)
                        GetLineEntryText.Placeholder = PlaceHolderText;
                    else
                        GetLineEntryText.Placeholder = "Type the text here";
                    //_getLineRegex = new Regex(@"^[A-Za-z0-9_ åäöÅÄÖ\$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-]{0,128}$");
                    _getLineRegex = new Regex(@"^[A-Za-z0-9_ \$\*\&\.\,\<\>\=\?\!\#\(\:\;\)\+\-]{0,128}$");
                    break;
            }

            //if(PlayingReplay)
            //{
            //    GetLineOkButton.IsEnabled = false;
            //    GetLineCancelButton.IsEnabled = false;
            //    GetLineQuestionMarkButton.IsEnabled = false;
            //    GetLineMenuButton.IsEnabled = false;
            //    //GetLineEntryText.IsEnabled = false;
            //}

            BumpGamepadDialogSerial();
            GetLineGrid.IsVisible = true;
            _getLinePromptSerial++;

            if(!PlayingReplay)
            {
                /* With the controller in use, the on-screen keyboard opens once the entry has been focused */
                bool openScreenKeyboard = GHScreenKeyboard.IsAvailable;
                if(GHApp.AutoFocusOnEntry || openScreenKeyboard)
                {
#if GNH_MAUI
                    int promptSerial = _getLinePromptSerial;
                    var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                    timer.Interval = TimeSpan.FromSeconds(GHConstants.KeyboardFocusDelay);
                    timer.IsRepeating = false;
                    timer.Tick += (s, e) => { FocusToGetLineEntry(promptSerial, openScreenKeyboard); };
                    timer.Start();
#else
                    GetLineEntryText.Focus();
                    if (openScreenKeyboard)
                        ShowGetLineScreenKeyboard();
#endif
                }
            }
        }

        /* Counts getline prompts, so that a focus timer acts only on the prompt that started it */
        private int _getLinePromptSerial = 0;

        private void FocusToGetLineEntry(int promptSerial, bool openScreenKeyboard)
        {
            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            bool isCurrentPrompt = promptSerial == _getLinePromptSerial && GetLineGrid.IsVisible;
            if (GHApp.AutoFocusOnEntry || isCurrentPrompt)
                GetLineEntryText.Focus();
            if (openScreenKeyboard && isCurrentPrompt)
                ShowGetLineScreenKeyboard();
        }

        /* Puts the caret after the starting text, or selects all of it for GETLINE_GENERAL_PREFILLED_SELECTED */
        private void SetGetLineInitialSelection()
        {
            string text = GetLineEntryText.Text;
            int length = text == null ? 0 : text.Length;
            // WORKAROUND(WA-AVALONIA-0028): ACM's entry does not report caret moves back to the Entry
            GetLineEntryText.SelectionLength = 0;
            GetLineEntryText.CursorPosition = 0;
            if (_getLineStyle == (int)getline_types.GETLINE_GENERAL_PREFILLED_SELECTED)
                GetLineEntryText.SelectionLength = length;
            else
                GetLineEntryText.CursorPosition = length;
        }

        private void GetLineEntryText_Focused(object sender, FocusEventArgs e)
        {
            if (!_getLineInitialSelectionPending)
                return;
            _getLineInitialSelectionPending = false;
            int promptSerial = _getLinePromptSerial;
            /* Runs after the platform has placed the caret for the tap that focused the entry */
            Action apply = () =>
            {
                if (promptSerial == _getLinePromptSerial && GetLineGrid.IsVisible)
                    SetGetLineInitialSelection();
            };
#if GNH_MAUI
            if (Dispatcher == null || !Dispatcher.Dispatch(apply))
                apply();
#else
            Device.BeginInvokeOnMainThread(apply);
#endif
        }

        /* Focuses the entry and opens the on-screen keyboard for it; false when the keyboard is not available */
        private bool ShowGetLineScreenKeyboard()
        {
            if (PlayingReplay || !GetLineGrid.IsVisible || !GetLineEntryText.IsEnabled || !GHScreenKeyboard.IsAvailable)
                return false;
            if (!GetLineEntryText.IsFocused)
                GetLineEntryText.Focus();
            return GHScreenKeyboard.Show(GetLineEntryText, GHScreenKeyboardMode.SingleLine);
        }

        private void HideGetLine()
        {
            GHScreenKeyboard.Hide();
            GetLineGrid.IsVisible = false;
            GetLineEntryText.Text = "";
            GetLineCaption.Text = "";
            GetLineEntryText.IsEnabled = false;
            GetLineEntryText.Unfocus();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.GetLineAnswer);
        }

        private void EnterGetLineText(string enteredLine)
        {
            if(enteredLine != null)
            {
                GetLineEntryText.Text = enteredLine;
            }
        }

        private void GetLineOkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = GetLineEntryText.Text;
            if (string.IsNullOrEmpty(GetLineEntryText.Text))
            {
                res = "";
            }
            else if (string.IsNullOrWhiteSpace(GetLineEntryText.Text))
            {
                res = " ";
            }
            else
            {
                res.Trim();
            }

            if(_getLineRegex != null && !_getLineRegex.IsMatch(res))
            {
#if GNH_MAUI
                GetLineFrame.Stroke = SolidColorBrush.Red;
#else
                GetLineFrame.BorderColor = GHColors.Red;
#endif
                GetLineEntryText.Focus();
                GetLineOkButton.IsEnabled = true;
                GetLineCancelButton.IsEnabled = true;
                GetLineQuestionMarkButton.IsEnabled = true;
                return;
            }
#if GNH_MAUI
            GetLineFrame.Stroke = SolidColorBrush.Black;
#else
            GetLineFrame.BorderColor = GHColors.Black;
#endif

            /* Style-dependent behavior */
            switch (_getLineStyle)
            {
                case (int)getline_types.GETLINE_EXTENDED_COMMAND:
                    res = res.ToLower();
                    break;
                case (int)getline_types.GETLINE_WISHING:
                    if (GHApp.EmptyWishIsNothing && (res == "" || res == " "))
                        res = "nothing";
                    else
                        res = res.Replace("’", "'");
                    break;
                case (int)getline_types.GETLINE_GENERAL_PREFILLED:
                case (int)getline_types.GETLINE_GENERAL_PREFILLED_SELECTED:
                    /* A cleared pre-filled answer removes the old text */
                    if (res == "" && !string.IsNullOrEmpty(_getLineInitialText))
                        res = " ";
                    break;
                default:
                    break;
            }

            GHApp.AddSentryBreadcrumb("GetLineOkButton (" + GetLineCaption.Text + "): " + res, GHConstants.SentryGnollHackButtonClickCategoryName);
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, res));
            HideGetLine();
        }

        private void GetLineQuestionMarkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            string res = "?";
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, res));
            HideGetLine();
        }

        private void GetLineCancelButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GetLineOkButton.IsEnabled = false;
            GetLineCancelButton.IsEnabled = false;
            GetLineQuestionMarkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetLine, '\x1B'.ToString()));

            HideGetLine();
        }

        private void GetChar()
        {
            // Set focus to GameViewPage
        }

        public bool MainPageBackgroundNeedsUpdate { get; set; }

        private async Task ReturnToMainMenu()
        {
            GHApp.AddSentryBreadcrumb("ReturnToMainMenu", GHConstants.SentryGnollHackGeneralCategoryName);
            try
            {
                /* These need to be returned to their non-game default values */
                GHApp.TournamentMode = Preferences.Get("TournamentMode", false);
                GHApp.SetMirroredOptionsToDefaults();
                /* These need to be set also here in the case game over was fast forwarded */
                Preferences.Set("WentToSleepWithGameOn", false);
                Preferences.Set("GameSaveResult", 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }

            StopKeyListening();
            if (MainPageBackgroundNeedsUpdate)
            {
                _mainPage.UpdateMainScreenBackgroundStyle();
                MainPageBackgroundNeedsUpdate = false;
            }
            _mainPage.UpdateLayout();
            _mainPage.ActivateLocalGameButton();
            GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Music);
            if (GHApp.GameMuteMode)
                GHApp.GameMuteMode = false;
            //GHApp.CurrentGamePage = null;
            //GHApp.ReportLockDataResults();
            /* MainPage shows again only when no other modal page lies below this one; under another
               page the main screen music plays, and the carousel starts when that page closes */
            var modalStack = GHApp.Navigation?.ModalStack;
            if (modalStack == null || modalStack.Count == 0 || modalStack[0] == this)
                _mainPage.PlayMainScreenVideoAndMusic(); /* Just to be doubly sure */
            else
                AppUtils.PlayMainScreenMusic();
            bool fastForward = FastForwardRequested;
            if (fastForward && GHApp.IsAndroid) /* FragmentManager cannot deal with closing pages when going to sleep; needs to be done with a delay after returning */
            {
                GHApp.PopAllModalRequested = true;
            }
            else
            {
                await GHApp.PopAllModalPagesAsync(!fastForward);
            }
            /* After a completed pop, CleanupAsync has already shut the canvases down */
            ShutDownCanvasViews();
            GHApp.CurrentGHGame = null;
            IsGameOn = false;
            if (GHApp.DoAppExitOnReturn)
                _mainPage.ForceCloseApp();
            else
            {
                _mainPage.DisplaySaveFailedOnBackgroundInfo();
                _mainPage.DisplayAchievementsGained();
            }
            await _mainPage.StartGeneralTimerAsync(); /* Just to be doubly sure */
        }

        //private readonly object _menuDrawOnlyLock = new object();
        private int _menuDrawOnlyClear = 1;
        private int _menuRefresh = 0;
        private int _delayedMenuShow = 0;
        private int _delayedMenuShowDoTextHide = 0;
        public bool MenuDrawOnlyClear { get { return Interlocked.CompareExchange(ref _menuDrawOnlyClear, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuDrawOnlyClear, value ? 1 : 0); } }
        public bool MenuRefresh { get { return Interlocked.CompareExchange(ref _menuRefresh, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuRefresh, value ? 1 : 0); } }
        public bool DelayedMenuShow { get { return Interlocked.CompareExchange(ref _delayedMenuShow, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedMenuShow, value ? 1 : 0); } }
        public bool DelayedMenuShowDoTextHide { get { return Interlocked.CompareExchange(ref _delayedMenuShowDoTextHide, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedMenuShowDoTextHide, value ? 1 : 0); } }

        /* allowRadial false shows the list even where a gamepad radial would answer the menu */
        private async Task ShowMenuCanvas(GHMenuInfo menuinfo, GHPublishedWindow ghwindow, bool allowRadial = true)
        {
            /* The Cast menu and its spell command menu go to the gamepad Spells radial, which answers them without the canvas */
            if (allowRadial && TryShowMenuAsGamepadSpellRadial(menuinfo, ghwindow))
                return;

            MenuShowsHotbarSlots = GHGamepadService.IsEnabled && GHGamepadService.IsActive;

            /* Cancel delayed menu hide */
#if GNH_MAUI
            StopMenuHideTimers();
#endif
            //lock (_menuHideCancelledLock)
            {
                if(MenuHideOn)
                {
                    MenuHideCancelled = true;
#if GNH_MAUI
                    /* The stopped timer never runs DoTimedMenuHide, which clears MenuHideOn */
                    MenuHideOn = false;
#endif
                }
            }

            MenuCancelButton.IsEnabled = true;
            /* Enabling OKButton is done below */

            /* On iOS, hide MenuStack to start fade in */
            if (GHApp.IsiOS)
            {
                MenuStack.IsVisible = false;
            }

            /* Cancel delayed text hide */
            bool dohidetext = false;
            //lock(_delayedTextHideLock)
            {
                if(DelayedTextHideOn)
                {
                    DelayedTextHideCancelled = true;
                    dohidetext = true;
                }
            }
            RefreshScreen = false;

            EquipmentSlotActive = null;
            EquipmentDrawFirstTime = true;
            MenuEquipmentSideShown = menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT;
            MenuDrawOnlyClear = true;
            MenuRefresh = false;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuDrawOnlyClear = true;
            //    _menuRefresh = false;
            //}

            if (menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY || menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT || menuinfo.Style == ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY)
            {
                GHGame curGame = GHApp.CurrentGHGame;
                if (curGame != null)
                {
                    lock (curGame.StatusFieldLock)
                    {
                        MenuIsTwoWeap = curGame.StatusFields[(int)NhStatusFields.BL_2WEP].IsEnabled && !string.IsNullOrWhiteSpace(curGame.StatusFields[(int)NhStatusFields.BL_2WEP].Text);
                    }
                }
                else
                    MenuIsTwoWeap = false;
            }
            else
            {
                MenuIsTwoWeap = false;
            }

            GHApp.DebugWriteProfilingStopwatchTimeAndStart("ShowMenuCanvas Start");
            float customScale = GHApp.CustomScreenScale;
            MenuTouchDictionary.Clear();
            lock(_menuScrollLock)
            {
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
            }

            /* Set headers */
            if (menuinfo.Header == null)
            {
                MenuHeaderLabel.IsVisible = true;
                MenuHeaderLabel.Text = " ";
                MenuHeaderLabel.OutlineWidth = 0;
            }
            else
            {
                MenuHeaderLabel.IsVisible = true;
                MenuHeaderLabel.Text = menuinfo.Header;
                MenuHeaderLabel.OutlineWidth = UIUtils.MenuHeaderOutlineWidth(menuinfo.Style);
            }
            MenuHeaderLabel.FontFamily = UIUtils.MenuHeaderFontFamily(menuinfo.Style);
            MenuHeaderLabel.FontSize = UIUtils.MenuHeaderFontSize(menuinfo.Style) * customScale;
            MenuHeaderLabel.TextColor = UIUtils.MenuHeaderTextColor(menuinfo.Style);
            MenuHeaderLabel.OutlineColor = UIUtils.MenuHeaderOutlineColor(menuinfo.Style);

            if (menuinfo.Subtitle == null)
            {
                MenuSubtitleLabel.IsVisible = false;
                MenuSubtitleLabel.Text = "";
                MenuSubtitleLabel.OutlineWidth = 0;
                MenuSubtitleLabel.Margin = new Thickness();
            }
            else
            {
                MenuSubtitleLabel.Text = menuinfo.Subtitle;
                MenuSubtitleLabel.FontFamily = UIUtils.MenuSubtitleFontFamily(menuinfo.Style);
                MenuSubtitleLabel.FontSize = UIUtils.MenuSubtitleFontSize(menuinfo.Style) * customScale;
                MenuSubtitleLabel.UseSpecialSymbols = UIUtils.MenuSubtitleUsesSpecialSymbols(menuinfo.Style);
                MenuSubtitleLabel.WordWrapSeparator = UIUtils.MenuSubtitleWordWrapSeparator(menuinfo.Style);
                MenuSubtitleLabel.DisplayWrapSeparator = UIUtils.MenuSubtitleDisplayWrapSeparator(menuinfo.Style);
                MenuSubtitleLabel.TextColor = UIUtils.MenuSubtitleTextColor(menuinfo.Style);
                MenuSubtitleLabel.OutlineColor = UIUtils.MenuSubtitleOutlineColor(menuinfo.Style);
                MenuSubtitleLabel.OutlineWidth = UIUtils.MenuSubtitleOutlineWidth(menuinfo.Style);
                MenuSubtitleLabel.Margin = UIUtils.MenuSubtitleMargin(menuinfo.Style, CurrentPageWidth, CurrentPageHeight);
                MenuSubtitleLabel.IsVisible = true;
            }

            /* Update canvas */
            MenuCanvas.PublishedWindow = ghwindow;
            MenuCanvas.MenuStyle = menuinfo.Style;
            MenuCanvas.SelectionHow = menuinfo.SelectionHow;
            MenuCanvas.SelectionIndex = -1;
            if (menuinfo.SelectionHow == SelectionMode.Single)
            {
                bool selectedFound = false;
                int idx = -1;
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                {
                    idx++;
                    if (mi.Selected)
                    {
                        mi.Selected = false; /* Clear out, with single selection we are using SelectionIndex */
                        MenuCanvas.SelectionIndex = idx;
                        selectedFound = true;
                        break;
                    }
                }
                MenuOKButton.IsEnabled = selectedFound;
            }
            else
            {
                MenuOKButton.IsEnabled = true;
            }

            MenuFlipButton.IsEnabled = false;
            MenuFlipButton.IsVisible = false;
            MenuStashAllButton.IsEnabled = false;
            MenuStashAllButton.IsVisible = false;
            switch (menuinfo.Style)
            {
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    MenuBackground.BackgroundStyle = BackgroundStyles.FitToScreen;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.LoadingScreen;
                    MenuBackground.BorderStyle = BorderStyles.None;
                    MenuCanvas.RevertBlackAndWhite = false;
                    MenuCanvas.UseTextOutline = true;
                    MenuCanvas.HideMenuLetters = true;
                    MenuCanvas.MenuButtonStyle = true;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleAlternative;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = true;
                    MenuCanvas.MenuButtonStyle = true;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = true;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = menuinfo.SelectionHow == SelectionMode.Single;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuBackground.BorderStyle = MenuCanvas.ClickOKOnSelection ? BorderStyles.SimpleAlternative : BorderStyles.Simple;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleAlternative;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = true;
                    MenuCanvas.AllowHighlight = false;
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleTransformTopLeft;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = false;
                    MenuFlipButton.HorizontalOptions = LayoutOptions.Start;
                    double buttonSize = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, CurrentPageWidth, CurrentPageHeight);
                    MenuFlipButton.WidthRequest = buttonSize;
                    //MenuFlipButton.HeightRequest = buttonSize;
                    MenuFlipButton.IsEnabled = true;
                    MenuFlipButton.IsVisible = true;
                    break;
                default:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = false;
                    break;
            }

            /* Pick up and Take out menus: per-row stash marks and the Stash all corner */
            MenuShowsStashToggles = (menuinfo.StartFlags & (ulong)GHMenuStartFlags.StashToggles) != 0 && menuinfo.SelectionHow == SelectionMode.Multiple;
            MenuStashMarkDefault = MenuShowsStashToggles && (menuinfo.StartFlags & (ulong)GHMenuStartFlags.StashByDefault) != 0;
            if (MenuShowsStashToggles)
            {
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                    mi.IsStashMarked = MenuStashMarkDefault;
                MenuBackground.BorderStyle = BorderStyles.SimpleStashTopRight;
                MenuStashAllButton.WidthRequest = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, CurrentPageWidth, CurrentPageHeight);
                MenuStashAllButton.IsEnabled = true;
                MenuStashAllButton.IsVisible = true;
            }

            if (MenuCanvas.ClickOKOnSelection && !MenuCanvas.MenuButtonStyle)
            {
                MenuOKButton.Text = "Auto";
                MenuOKButton.Opacity = 0.5;
            }
            else
            {
                MenuOKButton.Text = "OK";
                MenuOKButton.Opacity = 1.0;
            }

            /* Reset glyph */
            MenuWindowGlyphImage.Source = null;

            _menuGlyphImageSource.ReferenceGamePage = this;
            _menuGlyphImageSource.AutoSize = true;
            _menuGlyphImageSource.ObjData = ghwindow.ObjData;
            _menuGlyphImageSource.Glyph = ghwindow.Glyph;
            _menuGlyphImageSource.UseUpperSide = ghwindow.UseUpperSide;

            MenuWindowGlyphImage.WidthRequest = 75 * customScale;
            MenuWindowGlyphImage.HeightRequest = 75 * customScale;
            MenuWindowGlyphImage.ActiveGlyphImageSource = MenuGlyphImage;
            MenuWindowGlyphImage.VerticalOptions = MenuCanvas.MenuGlyphAtBottom ? LayoutOptions.End : LayoutOptions.Start;
            MenuWindowGlyphImage.IsVisible = IsMenuGlyphVisible;

            MenuHeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(MenuBackground.BorderStyle, _currentPageWidth, _currentPageHeight);
            MenuCloseGrid.Margin = UIUtils.GetFooterMarginWithBorder(MenuBackground.BorderStyle, _currentPageWidth, _currentPageHeight);
            MenuOKButton.WidthRequest = 135 * customScale;
            MenuOKButton.HeightRequest = 60 * customScale;
            MenuOKButton.FontSize = 20 * customScale;
            MenuCancelButton.WidthRequest = 135 * customScale;
            MenuCancelButton.HeightRequest = 60 * customScale;
            MenuCancelButton.FontSize = 20 * customScale;

            ObservableCollection<GHMenuItem> newmis = new ObservableCollection<GHMenuItem>();
            if (menuinfo != null)
            {
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                {
                    newmis.Add(mi);
                }
            }

            //MainCanvasView.MenuItems = newmis;
            MenuCanvas.MenuItems = newmis;
            //lock (MenuCanvas.MenuItemLock)
            //{
            //    MenuCanvas.MenuItems = newmis;
            //}
            int maxItems = newmis.Count;
            MenuDrawBounds = new DrawBoundInfos(maxItems + 1);
            MenuUIDrawBounds = new DrawBoundInfos(maxItems + 1);

            RefreshMenuRowCounts = true;
            _unselectOnTap = false;
            _unstashAllOnTap = false;

            MenuDrawOnlyClear = false;
            MenuRefresh = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuDrawOnlyClear = false;
            //    _menuRefresh = true;
            //}

            lock (_menuPositionLock)
            {
                if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                {
                    lock(_menuScrollLock)
                    {
                        _menuScrollOffset = _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle];
                        _menuEquipmentScrollOffset = 0; // _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle];
                        MenuEquipmentSideShown = _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle];
                        InterlockedMenuScrollOffset = _menuScrollOffset;
                        InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                    }
                }
            }

            InitMenuGamepadFocus();

            //if (PlayingReplay)
            //{
            //    MenuOKButton.IsEnabled = false;
            //    MenuCancelButton.IsEnabled = false;
            //    MenuHeaderLabel.IsEnabled = false;
            //    MenuStack.IsEnabled = false;
            //    MenuCanvas.IsEnabled = false;
            //    MenuCanvas.EnableTouchEvents = false;
            //}

            DelayedMenuShow = DelayedFadeFromBlackAtStartOn;
            DelayedMenuShowDoTextHide = dohidetext;

            if (!DelayedMenuShow)
                await DoShowMenuCanvas(dohidetext);

            StopMainCanvasAnimation();
            StartMenuCanvasAnimation();
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("ShowMenuCanvas End");
        }

        private async Task DoShowMenuCanvas(bool dohidetext)
        {
            if (GHApp.IsiOS)
            {
                /* On iOS, fade in the menu. NOTE: this was originally a work-around for bad layout performance on iOS */
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(1.0 / 20);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { DoiOSShowMenuCanvas(dohidetext); };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / 20), () =>
                {
                    DoiOSShowMenuCanvas(dohidetext);
                    return false;
                });
#endif
            }
            else
            {
                //MainGrid.IsVisible = false;
                /* Before the fade, so that a hide during the fade is not overridden */
                IsMainCanvasOn = false;
                if(MenuFadeEffects && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                {
                    MenuGrid.Opacity = 0;
                    MenuGrid.IsVisible = true;
#if GNH_MAUI
                    await MenuGrid.FadeToAsync(1.0);
#else
                    await MenuGrid.FadeTo(1.0);
#endif
                }
                else
                    MenuGrid.IsVisible = true;

                if (dohidetext)
                {
                    TextGrid.IsVisible = false;
                }
            }
        }

        private void DoiOSShowMenuCanvas(bool dohidetext)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(
#if !DEBUG
                    async
#endif
                    () =>
                {
                    try
                    {
                        MenuStack.CancelAnimations();
                        MenuStack.Opacity = 0.0;
                        MenuStack.IsVisible = true;

                        MenuGrid.IsVisible = true;
                        IsMainCanvasOn = false;
                        if (dohidetext)
                        {
                            TextGrid.IsVisible = false;
                        }
#if !GNH_MAUI
                        MenuStack.ForceLayout();
#endif
#if DEBUG
                        MenuStack.Opacity = 1.0;
#else
#if GNH_MAUI
                        await MenuStack.FadeToAsync(1.0, 256);
#else
                        await MenuStack.FadeTo(1.0, 256);
#endif
#endif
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

        private async Task ShowOutRipPage(GHOutRipInfo outripinfo, GHPublishedWindow ghwindow)
        {
            var outRipPage = new OutRipPage(this, ghwindow, outripinfo);
            await GHApp.PushModalPageAsync(outRipPage);
        }
        private async Task HideOutRipPage()
        {
            if (!FastForwardRequested) /* If FastForwardRequested, then this will be handled by GHApp.PopAllModalPages async */
            {
                await GHApp.PopModalPageAsync();
            }
        }
        private async Task HideAskNamePage()
        {
            await GHApp.PopModalPageAsync();
        }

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

        private readonly SKPaint _cmdPaint = new SKPaint();

        private readonly GHSkiaFontPaint _menuTextPaint = new GHSkiaFontPaint(GHConstants.MaxMenuTextBlobCacheSize, GHConstants.MaxCachedTextLength, GHConstants.MaxMenuCachedTotalChars);

        private readonly GHSkiaFontPaint _menuDashboardTextPaint = new GHSkiaFontPaint(GHConstants.MaxMenuDashboardTextBlobCacheSize, GHConstants.MaxMenuDashboardCachedTextLength, GHConstants.MaxMenuDashboardCachedTotalChars);
        private readonly GHDebugDashboard _menuDebugDashboard = new GHDebugDashboard(GHDashboardSurface.Menu);
        private readonly GHSkiaFontPaint _textCanvasTextPaint = new GHSkiaFontPaint();
        private readonly GHSkiaFontPaint _cmdTextPaint = new GHSkiaFontPaint();
        private readonly GHSkiaFontPaint _tipTextPaint = new GHSkiaFontPaint();

        private string _skillsKeyboardShortcut = GHUtils.ConstructShortcutText('S');
        private string _polearmKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('P'));
        private string _prevWepKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('<'));
        public string SkillsKeyboardShortcut { get { return Interlocked.CompareExchange(ref _skillsKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _skillsKeyboardShortcut, value); } }
        public string PolearmKeyboardShortcut { get { return Interlocked.CompareExchange(ref _polearmKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _polearmKeyboardShortcut, value); } }
        public string PrevWepKeyboardShortcut { get { return Interlocked.CompareExchange(ref _prevWepKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _prevWepKeyboardShortcut, value); } }
        private string _monsterKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('M'));
        private string _effectsKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('Z'));
        public string MonsterKeyboardShortcut { get { return Interlocked.CompareExchange(ref _monsterKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _monsterKeyboardShortcut, value); } }
        public string EffectsKeyboardShortcut { get { return Interlocked.CompareExchange(ref _effectsKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _effectsKeyboardShortcut, value); } }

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

                UpdateButtonAndUISizes();
                IsSizeAllocatedProcessed = true;
            }
        }

        public void UpdateButtonAndUISizes()
        {
            double width = _currentPageWidth;
            double height = _currentPageHeight;
            if (width == 0 || height == 0)
                return;

            bool usingDesktopButtons = DesktopButtons;
            bool usingSimpleCmdLayout = UseSimpleCmdLayout;
            bool showShortcuts = GHApp.ShowKeyboardShortcuts;
            float inverseCanvasScale = GHApp.DisplayDensity;
            float customScale = GHApp.CustomScreenScale;
            ButtonGridStats buttonStats = OrderStoneButtons(width, height);

            GameMenuButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ESCButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleAutoCenterModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            LookModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleTravelModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleIgnoreModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleAutoDigButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleZoomMiniButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);
            ToggleZoomAlternateButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, buttonStats.Rows, inverseCanvasScale, customScale);

            //SimpleGameMenuButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            //SimpleESCButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            //SimpleToggleAutoCenterModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            //SimpleLookModeButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            //SimpleToggleZoomMiniButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);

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

            GetLineCaption.FontSize = 20 * customScale;
            GetLineEntryText.FontSize = 20 * customScale;
            GetLineEntryText.WidthRequest = 320 * customScale;
            GetLineQuestionMarkButton.FontSize = 18 * customScale;
            GetLineQuestionMarkButton.WidthRequest = 50 * customScale;
            GetLineQuestionMarkButton.HeightRequest = 50 * customScale;
            GetLineAutoComplete.FontSize = 18 * customScale;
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

            foreach (View v in UpperCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale);
            }
            foreach (View v in LowerCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale);
            }
            foreach (View v in SimpleCmdGrid.Children)
            {
                LabeledImageButton lib = (LabeledImageButton)v;
                lib.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale);
            }

            LabeledImageButton firstchild = (LabeledImageButton)UpperCmdGrid.Children[0];
            UpperCmdGrid.HeightRequest = firstchild.GridHeight;
            LowerCmdGrid.HeightRequest = firstchild.GridHeight;

            LabeledImageButton simplefirstchild = (LabeledImageButton)SimpleCmdGrid.Children[0];
            SimpleCmdGrid.HeightRequest = simplefirstchild.GridHeight;

            lAbilitiesButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            lWornItemsButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, false, buttonStats.Rows, inverseCanvasScale, customScale);
            lRowAbilitiesButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale);
            lRowWornItemsButton.SetSideSize(width, height, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, buttonStats.Rows, inverseCanvasScale, customScale);
            //double statusbarheight = GetStatusBarHeight(); /* Requires lInventoryButton size having set to determine scaling */
            double statusbarheight = GetStatusBarHeightEx2(inverseCanvasScale, customScale, width, height); // GetStatusBarHeightEx(width, height, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
            lAbilitiesButton.HeightRequest = statusbarheight;
            lWornItemsButton.HeightRequest = statusbarheight;
            StoneButtonGrid.Margin = new Thickness(0, statusbarheight, 0, 0);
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
                _menuScrollOffset = 0;
                InterlockedMenuScrollOffset = _menuScrollOffset;
                _menuEquipmentScrollOffset = 0;
                InterlockedMenuScrollOffset = _menuEquipmentScrollOffset;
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

            bool useTwoRows = UIUtils.UseTwoButtonRows(width, height, lInventoryButton.GridWidth, usingDesktopButtons, usingSimpleCmdLayout);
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

            //if (width > height)
            //{
            //    /* Landscape */
            //    ModeLayout.Orientation = StackOrientation.Vertical;
            //    ModeSubLayout1.Orientation = StackOrientation.Horizontal;
            //    ModeSubLayout2.Orientation = StackOrientation.Horizontal;
            //    GameMenuLayout.Orientation = StackOrientation.Horizontal;

            //    SimpleModeLayout.Orientation = StackOrientation.Vertical;
            //    SimpleModeSubLayout1.Orientation = StackOrientation.Horizontal;
            //    SimpleModeSubLayout2.Orientation = StackOrientation.Horizontal;
            //    SimpleGameMenuLayout.Orientation = StackOrientation.Horizontal;
            //}
            //else
            //{
            //    /* Portrait */
            //    ModeLayout.Orientation = StackOrientation.Vertical;
            //    ModeSubLayout1.Orientation = StackOrientation.Vertical;
            //    ModeSubLayout2.Orientation = StackOrientation.Vertical;
            //    GameMenuLayout.Orientation = StackOrientation.Horizontal;

            //    SimpleModeLayout.Orientation = StackOrientation.Vertical;
            //    SimpleModeSubLayout1.Orientation = StackOrientation.Vertical;
            //    SimpleModeSubLayout2.Orientation = StackOrientation.Vertical;
            //    SimpleGameMenuLayout.Orientation = StackOrientation.Horizontal;
            //}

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
            //if (!UseSimpleCmdLayout)
            //{
            //    isAltZoomVisible = isTravelModeVisible = true;
            //    ToggleZoomAlternateButton.IsVisible = true;
            //    ToggleTravelModeButton.IsVisible = true;
            //    visibleButtons += 2;
            //}
            //else
            //{
            //    ToggleZoomAlternateButton.IsVisible = false;
            //    ToggleTravelModeButton.IsVisible = false;
            //}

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

#if false // Code for placing autocenter button first
            if (GHConstants.StoneButtonOrderPlaceAutoCenterFirst)
            {
                /* Auto center button is always either right or below of ESC button */
                if (noOfColumns > 2)
                {
                    autoCenterX = 2;
                    autoCenterY = 0;
                }
                else
                {
                    autoCenterX = 1;
                    autoCenterY = 1;
                }
                Grid.SetColumn(ToggleAutoCenterModeButton, autoCenterX);
                Grid.SetRow(ToggleAutoCenterModeButton, autoCenterY);
                populated[autoCenterX, autoCenterY] = true;

                /* Minimap button is either right, below or left of the Auto center button */
                if (autoCenterY == 0 && autoCenterX < noOfColumns - 1) // Right
                {
                    mapMiniX = autoCenterX + 1;
                    mapMiniY = autoCenterY;
                }
                else if (autoCenterY == 0 || (autoCenterX == 0 && autoCenterY < noOfRows - 1) || autoCenterY < noOfRows - 2) // Below
                {
                    mapMiniX = autoCenterX;
                    mapMiniY = autoCenterY + 1;
                }
                else  // Left
                {
                    mapMiniX = autoCenterX - 1;
                    mapMiniY = autoCenterY;
                }
                Grid.SetColumn(ToggleZoomMiniButton, mapMiniX);
                Grid.SetRow(ToggleZoomMiniButton, mapMiniY);
                populated[mapMiniX, mapMiniY] = true;

                /* Alternate map zoom button is either right, below or left of the minimap button, unless there is no button above this location */
                if (isAltZoomVisible)
                {
                    int altZoomX, altZoomY;
                    if (mapMiniY == 0 && mapMiniX < noOfColumns - 1) // Right of the minimap button
                    {
                        altZoomX = mapMiniX + 1;
                        altZoomY = mapMiniY;
                        if (mapMiniX < noOfColumns - 2)
                        {
                            lookX = mapMiniX + 2;
                            lookY = mapMiniY;
                        }
                        else
                        {
                            lookX = mapMiniX + 1;
                            lookY = mapMiniY + 1;
                        }
                    }
                    else if (mapMiniX == noOfColumns - 1 && (mapMiniY < noOfRows - 2 || mapMiniY == 0)) // Below the minimap button, there's also space for look button below
                    {
                        altZoomX = mapMiniX;
                        altZoomY = mapMiniY + 1;  /* Below miniMap */
                        if (mapMiniY < noOfRows - 2) /* Below altZoom */
                        {
                            lookX = mapMiniX;
                            lookY = mapMiniY + 2;
                        }
                        else if (altZoomX - 1 >= 0 && !populated[altZoomX - 1, altZoomY]) /* Left of altZoom if not populated */
                        {
                            lookX = altZoomX - 1;
                            lookY = altZoomY;
                        }
                        else // Fail safe
                        {
                            dynamicallyPlacedList.Add(LookModeButton);
                            dynamicLookPlacement = true;
                        }
                    }
                    else
                    {
                        altZoomX = mapMiniX - 1;
                        altZoomY = mapMiniY;
                        if (altZoomX - 1 >= 0 && altZoomY - 1 >= 0 && !populated[altZoomX - 1, altZoomY - 1])  // Top-left of the altZoom button
                        {
                            lookX = altZoomX - 1;
                            lookY = altZoomY - 1;
                        }
                        else if (altZoomX - 1 >= 0 && !populated[altZoomX - 1, altZoomY])  // Left of the altZoom button
                        {
                            lookX = altZoomX - 1;
                            lookY = altZoomY;
                        }
                        else // Fail safe
                        {
                            dynamicallyPlacedList.Add(LookModeButton);
                            dynamicLookPlacement = true;
                        }
                    }
                    Grid.SetColumn(ToggleZoomAlternateButton, altZoomX);
                    Grid.SetRow(ToggleZoomAlternateButton, altZoomY);
                    populated[altZoomX, altZoomY] = true;
                    if (!dynamicLookPlacement)
                    {
                        Grid.SetColumn(LookModeButton, lookX);
                        Grid.SetRow(LookModeButton, lookY);
                        populated[lookX, lookY] = true;
                    }
                }
                else
                {
                    if (mapMiniY == 0 && mapMiniX < noOfColumns - 1) // Right of the minimap button
                    {
                        lookX = mapMiniX + 1;
                        lookY = mapMiniY;
                    }
                    else if (mapMiniY < noOfRows - 1) // Below the minimap button
                    {
                        if (mapMiniX == noOfColumns - 1)
                        {
                            lookX = mapMiniX;
                            lookY = mapMiniY + 1;
                        }
                        else if (autoCenterY + 1 < noOfRows && !populated[autoCenterX, autoCenterY + 1])
                        {
                            lookX = autoCenterX;
                            lookY = autoCenterY + 1;
                        }
                        else // Fail safe
                        {
                            dynamicallyPlacedList.Add(LookModeButton);
                            dynamicLookPlacement = true;
                        }
                    }
                    else if (mapMiniX - 1 >= 0)
                    {
                        lookX = mapMiniX - 1;
                        lookY = mapMiniY;
                    }
                    else // Fail safe
                    {
                        dynamicallyPlacedList.Add(LookModeButton);
                        dynamicLookPlacement = true;
                    }
                    if (!dynamicLookPlacement)
                    {
                        Grid.SetColumn(LookModeButton, lookX);
                        Grid.SetRow(LookModeButton, lookY);
                        populated[lookX, lookY] = true;
                    }
                }
            }
            else
#endif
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
                    //if (autoCenterPlaced && mapMiniX >= 2 && !populated[mapMiniX - 2, mapMiniY])
                    //{
                    //    lookPlaced = true;
                    //    dynamicLookPlacement = true; /* Prevent travel mode being placed relative to LookModeButton */
                    //    lookX = mapMiniX - 2;
                    //    lookY = mapMiniY;
                    //    Grid.SetColumn(LookModeButton, lookX);
                    //    Grid.SetRow(LookModeButton, lookY);
                    //    populated[lookX, lookY] = true;
                    //}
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
#if false
                if (isLandscape)
                {
                    for (int y = 0; y < noOfRows; y++)
                    {
                        for (int x = noOfColumns - 1; x >= 0; x--)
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
                else
#endif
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

        //public float GetStatusBarSkiaHeight()
        //{
        //    float statusbarheight;
        //    using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
        //    {
        //        textPaint.Typeface = GHApp.LatoRegular;
        //        textPaint.TextSize = _statusbar_basefontsize * GetTextScale();
        //        float rowheight = textPaint.FontSpacing;
        //        statusbarheight = rowheight * 2 + _statusbar_vmargin * 2 + _statusbar_rowmargin;
        //    }
        //    return statusbarheight;
        //}

        //public float GetStatusBarSkiaHeightEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout)
        //{
        //    float textScale = GetTextScaleEx(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout);
        //    return GetStatusBarSkiaHeightEx(textScale);
        //}

        //public float GetStatusBarSkiaHeightEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, float inverseCanvasScale, float customScale)
        //{
        //    float textScale = GetTextScaleEx(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
        //    return GetStatusBarSkiaHeightEx(textScale);
        //}

        //public float GetStatusBarSkiaHeightEx2(float inverseCanvasScale, float customScale)
        //{
        //    float textScale = UIUtils.CalculateTextScale(inverseCanvasScale, customScale);
        //    return GetStatusBarSkiaHeightEx(textScale);
        //}

        //public float GetStatusBarSkiaHeightEx2()
        //{
        //    float textScale = UIUtils.CalculateTextScale(GHApp.DisplayDensity, GHApp.CustomScreenScale);
        //    return GetStatusBarSkiaHeightEx(textScale);
        //}

        //public float GetStatusBarSkiaHeightEx(float textScale)
        //{
        //    float statusbarheight;
        //    using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
        //    {
        //        textPaint.Typeface = GHApp.LatoRegular;
        //        textPaint.TextSize = GHConstants.StatusBarBaseFontSize * textScale;
        //        float rowheight = textPaint.FontSpacing;
        //        statusbarheight = rowheight * 2 + GHConstants.StatusBarRowMargin * 2 + GHConstants.StatusBarVerticalMargin;
        //    }
        //    return statusbarheight;
        //}

        //public double GetCanvasScale()
        //{
        //    return 1.0 / GHApp.DisplayDensity;
        //    //if (MainCanvasView.CanvasSize.Width <= 0 || MainCanvasView.CanvasSize.Height <= 0)
        //    //    return 1.0;
        //    //return Math.Sqrt(MainCanvasView.Width / (double)MainCanvasView.CanvasSize.Width * MainCanvasView.Height / (double)MainCanvasView.CanvasSize.Height);
        //}

        //public float GetInverseCanvasScale()
        //{
        //    return GHApp.DisplayDensity;
        //    //return (float)(1.0 / GetCanvasScale());
        //}

        //public double GetStatusBarHeight()
        //{
        //    double sb_xheight;
        //    float statusbarheight = GetStatusBarSkiaHeight();
        //    double scale = GetCanvasScale();
        //    sb_xheight = scale * (double)statusbarheight;
        //    return sb_xheight;
        //}

        //public double GetStatusBarHeightEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout)
        //{
        //    return GetStatusBarHeightEx(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, GHApp.DisplayDensity, GHApp.CustomScreenScale);
        //}

        //public double GetStatusBarHeightEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, float inverseCanvasScale, float customScale)
        //{
        //    if(inverseCanvasScale == 0.0f) 
        //        inverseCanvasScale = 1.0f;
        //    float statusbarheight = GetStatusBarSkiaHeightEx(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale);
        //    return (double)statusbarheight / (double)inverseCanvasScale;
        //}

        //public double GetStatusBarHeightEx2()
        //{
        //    return GetStatusBarHeightEx2(GHApp.DisplayDensity, GHApp.CustomScreenScale);
        //}

        public double GetStatusBarHeightEx2(float inverseCanvasScale, float customScale, double canvasViewWidth, double canvasViewHeight)
        {
            if (inverseCanvasScale == 0.0f)
                inverseCanvasScale = 1.0f;
            float statusbarheight = UIUtils.CalculateStatusBarSkiaHeight(inverseCanvasScale, customScale, canvasViewWidth, canvasViewHeight);
            return (double)statusbarheight / (double)inverseCanvasScale;
        }

        private SKRect _uiMenuDashboardPanelToggleRect;
        private SKRect _uiMenuDashboardLogToggleRect;

        private SKRect _uiLocalMenuDashboardPanelToggleRect;
        private SKRect _uiLocalMenuDashboardLogToggleRect;
        private bool _touchWithinMenuDashboardToggle = false;
        private bool _touchWithinMenuDashboardLogToggle = false;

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

        public void StartAtBlack()
        {
            FadeFrameAtStart.Opacity = 1.0;
            FadeFrameAtStart.IsVisible = true;
        }

        public async Task FadeFromBlackAtStart(uint milliseconds)
        {
            FadeFrameAtStart.Opacity = 1.0;
#if GNH_MAUI
            await FadeFrameAtStart.FadeToAsync(0.0, milliseconds);
#else
            await FadeFrameAtStart.FadeTo(0.0, milliseconds);
#endif
            FadeFrameAtStart.IsVisible = false;
        }

        public void SetToBlack()
        {
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 1.0;
                FadeFrame.IsVisible = true;
            }
            else
            {
                MainCanvasView.Opacity = 0.0;
            }
        }

        public async Task FadeToBlack(uint milliseconds)
        {
            MainGrid.IsEnabled = false;
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 0.0;
                FadeFrame.IsVisible = true;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await FadeFrame.FadeToAsync(1.0, milliseconds);
#else
                await FadeFrame.FadeTo(1.0, milliseconds);
#endif
            }
            else
            {
                MainCanvasView.Opacity = 1.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await MainCanvasView.FadeToAsync(0.0, milliseconds);
#else
                await MainCanvasView.FadeTo(0.0, milliseconds);
#endif
                MainCanvasView.Opacity = 0.0; /* Just in case */
            }
        }

        public async Task FadeFromBlack(uint milliseconds)
        {
            MainGrid.IsEnabled = true;
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 1.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await FadeFrame.FadeToAsync(0.0, milliseconds);
#else
                await FadeFrame.FadeTo(0.0, milliseconds);
#endif
                FadeFrame.IsVisible = false;
            }
            else
            {
                MainCanvasView.Opacity = 0.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await MainCanvasView.FadeToAsync(1.0, milliseconds);
#else
                await MainCanvasView.FadeTo(1.0, milliseconds);
#endif
                MainCanvasView.Opacity = 1.0; /* Just in case */
            }
        }

        public void CloseMoreCommands()
        {
            if (MoreCommandsGrid.IsVisible)
                CommandCanvas_Pressed(this, EventArgs.Empty);
        }

        /// <summary>
        /// Hides overlays that could render on top of external UI (e.g. Steam overlay).
        /// Called when the window loses focus.
        /// </summary>
        //public void HideOverlaysForSteam()
        //{
        //    CloseMoreCommands();
        //    DismissTipView();
        //}

        //private void DismissTipView()
        //{
        //    if (TipView.IsVisible)
        //    {
        //        /* Skip to the end of the tip sequence and fire a release event to dismiss it cleanly */
        //        ShownTip = 100;
        //        TipView_Touch(this, new SKTouchEventArgs(0L, SKTouchAction.Released, new SKPoint(0, 0), true));
        //    }
        //}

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
                /* At a wish this button is "Random": it would spend the wish on a random item, with no confirmation */
                if (GetLineCancelButton.IsEnabled && GetLineCancelButton.Text != "Random")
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
                            GenericButton_Clicked(this, EventArgs.Empty, GHUtils.Meta('s'));
                    }
                }
            }
            else if (!GameEnded && GameEnteredMoveloop)
            {
                GenericButton_Clicked(this, EventArgs.Empty, GHUtils.Meta('s'));
            }
        }

        public void GenericButton_Clicked(object sender, EventArgs e, int resp)
        {
            if (!((resp >= '0' && resp <= '9') || (resp <= -1 && resp >= -19)))
                ShowNumberPad = false;

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
        }

        private void MoreButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;

            //lMoreButton.IsEnabled = false;
            ShowMoreCanvas(sender, e);
        }

        private void ShowMoreCanvas(object sender, EventArgs e)
        {
            DismissRadialMenu(GHRadialCloseReason.Superseded);
            UpdateMoreNextPrevButtonVisibility(true, true);
            MoreCommandsGrid.IsVisible = true;
            MoreCommandsFilterEntry.Text = "";
            MoreCommandsFilterEntry.IsVisible = GHApp.IsDesktop;
            MoreCommandsFilterEntry.IsEnabled = GHApp.IsDesktop;
            //MainGrid.IsVisible = false;
            RefreshScreen = false;
            IsMainCanvasOn = false;
            StopMainCanvasAnimation();
            StartCommandCanvasAnimation();
        }

        private void YnButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            LabeledImageButton ghb = sender as LabeledImageButton;
            if (ghb != null)
                YnButton_Pressed(sender, e, ghb.GHCommand);
        }

        private void YnButton_Pressed(object sender, EventArgs e, int resp)
        {
            /* This is slightly slower and flickers less with two consecutive yn questions than a direct call to HideYnResponses() */
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                curGame.RequestQueue.Enqueue(new GHRequest(curGame, GHRequestType.HideYnResponses));
                GenericButton_Clicked(sender, e, resp);
            }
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

        private void FlipMenuCanvas()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await FlipMenuCanvasAsync();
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

        private void PopupOkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            GenericButton_Clicked(sender, e, GHConstants.CancelChar);
        }

        private void HidePopupGrid()
        {
            PopupGrid.IsVisible = false;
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
                    return new int[] { -100 - (int)nh_keyfunc.NHKF_COUNT2, -12, -10, GHApp.MapCommand('s') };
                case -103:
                    return new int[] { -100 - (int)nh_keyfunc.NHKF_COUNT2, -12, -10, -10, GHApp.MapCommand('.') };
                default:
                    return null;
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
                    GenericButton_Clicked(this, EventArgs.Empty, -100 - (int)nh_keyfunc.NHKF_COUNT2);
                    DoShowNumberPad();
                    return true;
                default:
                    return false;
            }
        }


        private readonly SKColor _suffixTextColor = new SKColor(220, 220, 220);
        private readonly SKColor _suffixTextColorReverted = new SKColor(35, 35, 35);
        private readonly SKColor _keyIdentifierTextColor = new SKColor(192, 192, 192);
        private readonly SKColor _keyIdentifierTextColorReverted = new SKColor(64, 64, 64);

        private readonly SKColor _inventorySlotBackgroundColor = new SKColor(0xFF, 0x88, 0x00, 0x11);
        private readonly SKColor _menuHighlightSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0x88);
        private readonly SKColor _menuHighlightAutoClickedColor = new SKColor(0xFF, 0xBB, 0x00, 0x99);
        private readonly SKColor _menuHighlightHoverOverSelectableColor = new SKColor(0xFF, 0x88, 0x00, 0x44);
        private readonly SKColor _menuHighlightHoverOverAutoClickableColor = new SKColor(0xFF, 0xBB, 0x00, 0x55);
        private readonly SKColor _menuHighlightHoverOverSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0xAA);
        private readonly SKColor _menuHighlightHoverOverAutoClickedColor = new SKColor(0xFF, 0xBB, 0x00, 0xAA);
        private readonly SKColor _menuHighlightWornColor = new SKColor(0xFF, 0xCC, 0x88, 0x20);

        private readonly SKColor _inventorySlotBackgroundDarkColor = new SKColor(0x66, 0x66, 0x66, 0x44);
        private readonly SKColor _menuHighlightSelectedDarkColor = new SKColor(0x88, 0x88, 0xAA, 0x77);
        private readonly SKColor _menuHighlightHoverOverSelectedDarkColor = new SKColor(0xBB, 0xBB, 0xEE, 0x88);

        /* Gamepad focus selector: a row gets a rounded gradient fill and a glow around it, a button a brightened bitmap
           and a glow; the row glow uses its own scratch paint so the text paint keeps its style */
        private readonly SKColor _menuGamepadFocusFillStartColor = new SKColor(0xFF, 0xC0, 0x30, 0xA0);
        private readonly SKColor _menuGamepadFocusFillEndColor = new SKColor(0xFF, 0xA0, 0x00, 0x50);
        private readonly SKColor _menuGamepadFocusOverSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0xAA);
        private readonly SKColor _menuGamepadFocusGlowDarkColor = new SKColor(0xFF, 0xB0, 0x20, 0xFF);
        private readonly SKColor _menuGamepadFocusGlowLightColor = new SKColor(0xB3, 0x6B, 0x00, 0xC0);
        private readonly SKPaint _menuGamepadFocusGlowPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        private readonly SKPaint _menuGamepadFocusFillPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true, Color = SKColors.White };
        private readonly SKPaint _menuGamepadFocusImagePaint = new SKPaint { ColorFilter = GHGamepadFocusGlow.FocusedImageColorFilter };

        //private readonly object _totalMenuHeightLock = new object();
        private float _totalMenuHeight = 0;
        private float _totalEquipmentMenuHeight = 0;
        private float TotalMenuHeight 
        { 
            get 
            {
                return Interlocked.CompareExchange(ref _totalMenuHeight, 0.0f, 0.0f);
            }
            set 
            { 
                Interlocked.Exchange(ref _totalMenuHeight, value);
            } 
        }
        private float TotalEquipmentMenuHeight
        {
            get
            {
                return Interlocked.CompareExchange(ref _totalEquipmentMenuHeight, 0.0f, 0.0f);
            }
            set
            {
                Interlocked.Exchange(ref _totalEquipmentMenuHeight, value);
            }
        }

        private int _refreshMenuRowCounts = 1;
        //private readonly object _refreshMenuRowCountLock = new object();
        private bool RefreshMenuRowCounts { get { return Interlocked.CompareExchange(ref _refreshMenuRowCounts, 0, 0) != 0; } set { Interlocked.Exchange(ref _refreshMenuRowCounts, value ? 1 : 0); } }
        private bool _menuCanvasThreadChecked = false;

        private readonly object _savedMenuCanvasLock = new object();
        private float _savedMenuCanvasWidth = 0;
        private float _savedMenuCanvasHeight = 0;


        SKColor _darkEquipmentSlotTitleColor = new SKColor(192, 192, 192);
        EquipmentSlot[] _equipmentSlots = new EquipmentSlot[] 
        {
            new EquipmentSlot("Right Hand", (int)InventorySlotPictureIndices.WeaponRight, 0, 0, obj_worn_flags.W_WEP, obj_class_types.WEAPON_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Hand", (int)InventorySlotPictureIndices.WeaponLeft, (int)InventorySlotPictureIndices.Shield, 1, obj_worn_flags.W_WEP2, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SHIELD),
            new EquipmentSlot("Right Swap", (int)InventorySlotPictureIndices.SwapWeaponRight, 0, 0, obj_worn_flags.W_SWAPWEP, obj_class_types.ILLOBJ_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Swap", (int)InventorySlotPictureIndices.SwapWeaponLeft, 0, 0, obj_worn_flags.W_SWAPWEP2, obj_class_types.ILLOBJ_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Quiver", (int)InventorySlotPictureIndices.Quiver, 0, 0, obj_worn_flags.W_QUIVER, obj_class_types.WEAPON_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Amulet",(int)InventorySlotPictureIndices.Amulet, 0, 0, obj_worn_flags.W_AMUL, obj_class_types.AMULET_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Suit", (int)InventorySlotPictureIndices.Suit, 0, 0, obj_worn_flags.W_ARM, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SUIT),
            new EquipmentSlot("Cloak", (int)InventorySlotPictureIndices.Cloak, 0, 0, obj_worn_flags.W_ARMC, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_CLOAK),
            new EquipmentSlot("Robe", (int)InventorySlotPictureIndices.Robe, 0, 0, obj_worn_flags.W_ARMO, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_ROBE),
            new EquipmentSlot("Shirt", (int)InventorySlotPictureIndices.Shirt, 0, 0, obj_worn_flags.W_ARMU, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SHIRT),
            new EquipmentSlot("Helmet", (int)InventorySlotPictureIndices.Helmet, 0, 0, obj_worn_flags.W_ARMH, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_HELM),
            new EquipmentSlot("Gloves", (int)InventorySlotPictureIndices.Gloves, 0, 0, obj_worn_flags.W_ARMG, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_GLOVES),
            new EquipmentSlot("Boots", (int)InventorySlotPictureIndices.Boots, 0, 0, obj_worn_flags.W_ARMF, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_BOOTS),
            new EquipmentSlot("Bracers", (int)InventorySlotPictureIndices.Bracers, 0, 0, obj_worn_flags.W_ARMB, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_BRACERS),
            new EquipmentSlot("Right Ring", (int)InventorySlotPictureIndices.RingRight, 0, 0, obj_worn_flags.W_RINGR, obj_class_types.RING_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Ring", (int)InventorySlotPictureIndices.RingLeft, 0, 0, obj_worn_flags.W_RINGL, obj_class_types.RING_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Blindfold", (int)InventorySlotPictureIndices.Blindfold, 0, 0, obj_worn_flags.W_BLINDFOLD, obj_class_types.TOOL_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous1, 0, 0, obj_worn_flags.W_MISC, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous2, 0, 0, obj_worn_flags.W_MISC2, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous3, 0, 0, obj_worn_flags.W_MISC3, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous4, 0, 0, obj_worn_flags.W_MISC4, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous5, 0, 0, obj_worn_flags.W_MISC5, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
        };

        EquipmentSlot _equipmentSlotActive = null;
        EquipmentSlot EquipmentSlotActive { get { return Interlocked.CompareExchange(ref _equipmentSlotActive, null, null); } set { Interlocked.Exchange(ref _equipmentSlotActive, value); } }
        SKRect[] _equipmentDrawBounds = new SKRect[32];
        SKRect[] _equipmentPaintDrawBounds = new SKRect[32];
        SKRect[] _equipmentTouchDrawBounds = new SKRect[32];
        private readonly object _equipmentRectLock = new object();
        private readonly object _swapButtonRectLock = new object();
        SKRect _swapButtonRect = new SKRect();
        private string _swapButtonImagePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.swap.png";
        private long _allWornBits = 0;

        private int _equipmentDrawFirstTime = 1;
        bool EquipmentDrawFirstTime { get { return Interlocked.CompareExchange(ref _equipmentDrawFirstTime, 0, 0) != 0; } set { Interlocked.Exchange(ref _equipmentDrawFirstTime, value ? 1 : 0); } }

        List<GHMenuItem> _wornMenuItems = new List<GHMenuItem>(32);
        int[] _equipmentMatchingItems = new int[32];
        //int _selectedEquipmentIndex = -1;
        //int SelectedEquipmentIndex { get { return Interlocked.CompareExchange(ref _selectedEquipmentIndex, 0, 0); } set { Interlocked.Exchange(ref _selectedEquipmentIndex, value); } }
        struct DrawBoundInfo
        {
            public SKRect DrawBounds;
            public SKRect EquipmentDrawBounds;
            public SKRect StashDrawBounds;
        }

        class DrawBoundInfos
        {
            public DrawBoundInfo[] DrawBoundList = null;
            public int FirstDrawnMenuItemIdx = -1;
            public int LastDrawnMenuItemIdx = -1;
            public float ScrollOffset = 0;  /* the scroll offset included in the bounds' Top and Bottom */
            public DrawBoundInfos(int boundsSize)
            {
                DrawBoundList = new DrawBoundInfo[boundsSize];
            }
            public void CopyTo(DrawBoundInfos destination, int index)
            {
                if (destination == null)
                    return;
                if (DrawBoundList != null)
                {
                    if (destination.DrawBoundList == null)
                        destination.DrawBoundList = new DrawBoundInfo[DrawBoundList.Length];
                    DrawBoundList.CopyTo(destination.DrawBoundList, index);
                }
                destination.FirstDrawnMenuItemIdx = FirstDrawnMenuItemIdx;
                destination.LastDrawnMenuItemIdx = LastDrawnMenuItemIdx;
                destination.ScrollOffset = ScrollOffset;
            }
        }

        private DrawBoundInfos _menuDrawBounds = null;
        private DrawBoundInfos _menuUIDrawBounds = null;

        private readonly object _menuUIDrawBoundsLock = new object();
        private DrawBoundInfos MenuDrawBounds { get { return Interlocked.CompareExchange(ref _menuDrawBounds, null, null); } set { Interlocked.Exchange(ref _menuDrawBounds, value); } }
        private DrawBoundInfos MenuUIDrawBounds { get { return Interlocked.CompareExchange(ref _menuUIDrawBounds, null, null); } set { Interlocked.Exchange(ref _menuUIDrawBounds, value); } }

        private int _menuIsTwoWeap = 0;
        private bool MenuIsTwoWeap { get { return Interlocked.CompareExchange(ref _menuIsTwoWeap, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuIsTwoWeap, value ? 1 : 0); } }

        public string GetInventorySlotName(long wornBits)
        {
            if (wornBits == 0)
                return "";
            foreach(var slot in _equipmentSlots)
            {
                if (wornBits == (long)slot.WornFlag)
                    return slot.SlotName;
            }
            return "";
        }
        public int GetInventorySlotPictureIndex(long wornBits, bool isShield)
        {
            if (wornBits == 0)
                return -1;
            foreach (var slot in _equipmentSlots)
            {
                if (wornBits == (long)slot.WornFlag)
                {
                    if (slot.AltPictureStyle == 0)
                        return slot.PictureIndex;
                    else if (slot.AltPictureStyle == 1 && isShield)
                        return slot.AltPictureIndex;
                    else
                        return slot.PictureIndex;
                }
            }
            return -1;
        }

        private void ClearDrawBounds(int maxItems)
        {
            if (maxItems > 0)
            {
                MenuDrawBounds = new DrawBoundInfos(maxItems + 1);
                MenuUIDrawBounds = new DrawBoundInfos(maxItems + 1);
            }
        }
        //private void ClearNormalDrawBounds()
        //{
        //    if (MenuCanvas.MenuItems == null)
        //        return;
        //    for (int i = 0; i < MenuCanvas.MenuItems.Count; i++)
        //        MenuCanvas.MenuItems[i].DrawBounds = new SKRect();
        //}
        //private void ClearEquipmentDrawBounds()
        //{
        //    if (MenuCanvas.MenuItems == null)
        //        return;
        //    for (int i = 0; i < MenuCanvas.MenuItems.Count; i++)
        //        MenuCanvas.MenuItems[i].EquipmentDrawBounds = new SKRect();
        //}

        /* To be used only from PaintSurfance thread */
        private readonly List<GHScreenLogEntry> _localMenuScreenDebugLogs = new List<GHScreenLogEntry>();

        private void MenuCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isMenuCanvasDrawing))
                return;
            try
            {
                PaintMenuCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isMenuCanvasDrawing, 0);
            }
        }

        private void PaintMenuCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isMenuOnMainThread = MainThread.IsMainThread;
            if (!_menuCanvasThreadChecked && !isMenuOnMainThread)
            {
                _menuCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("MenuCanvas_PaintSurface not on main thread!");
            }

            if (!MenuGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // referenceCanvasView.CanvasSize.Width;
            float canvasheight = e.Info.Height; // referenceCanvasView.CanvasSize.Height;
            bool isLandscape = canvaswidth > canvasheight;

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedMenuCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedMenuCanvasWidth = canvaswidth;
                    _savedMenuCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedMenuCanvasLock);
            }
            lockTaken = false;

            SKRect menuDashboardPanelToggleRect = new SKRect();
            SKRect menuDashboardLogToggleRect = new SKRect();

            canvas.Clear();
            if (MenuDrawOnlyClear)
                return;
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}

            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;

            var localMenuDrawBounds = MenuDrawBounds;
            if (localMenuDrawBounds == null)
                return;

            GHApp.CopyRecentScreenLog(_localMenuScreenDebugLogs, GHConstants.MenuDashboardLogLines);

            ghmenu_styles menuStyle = MenuCanvas.MenuStyle;
            int selectionIndex = MenuCanvas.SelectionIndex;
            SelectionMode selectionHow = MenuCanvas.SelectionHow;
            float scale = GHApp.DisplayDensity; // (float)Math.Sqrt((double)(canvaswidth * canvasheight / (float)(referenceCanvasView.Width * referenceCanvasView.Height)));
            float customScale = GHApp.CustomScreenScale;
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            bool isHighFilterQuality = MenuHighFilterQuality;
            bool isHighlightedKeys = MenuHighlightedKeys;
            bool usingGL = MenuCanvas.UseGL;
            bool fixRects = GHApp.FixRects;
            bool fixFiltering = isHighFilterQuality && GHApp.FixFiltering; /* Applies only when high quality filtering is on; it is to remove the coloring from outside the tile due to linear filtering */
            bool revertBW = MenuCanvas.RevertBlackAndWhite;
            bool isInventory = (menuStyle >= ghmenu_styles.GHMENU_STYLE_INVENTORY && menuStyle <= ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY) || menuStyle == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT;
            float x = 0, y = 0;
            string str;
            SKRect textBounds = new SKRect();
            SKPoint menuHoverPoint = new SKPoint();
            bool isMenuHovering = false;
            /* While the gamepad is the active input, its focus replaces the mouse hover */
            bool gamepadFocusVisible = GHGamepadService.IsActive;
            int gamepadFocusIndex = MenuGamepadFocusIndex;
#if WINDOWS || GNH_AVALONIA
            if (!gamepadFocusVisible)
            {
                lock (_menuHoverLock)
                {
                    menuHoverPoint = _menuHoverPoint;
                    isMenuHovering = _menuIsHovering;
                }
            }
#endif

            {
                GHSkiaFontPaint textPaint = _menuTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                _menuDashboardTextPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = GHConstants.MenuDefaultRowHeight * scale * customScale;
                float picturewidth = 64.0f * textPaint.FontSpacing / 48.0f;
                float picturepadding = 9 * scale * customScale;
                float leftinnerpadding = 5;
                double menumarginx = MenuCanvas.MenuButtonStyle ? 30.0 : 15.0;
                double menuwidth = Math.Max(1.0, Math.Min(MenuCanvas.ThreadSafeWidth - menumarginx * 2, UIUtils.MenuViewWidthRequest(menuStyle) * customScale));
                float menuwidthoncanvas = (float)(menuwidth * scale);
                float scaledmenumarginx = (float)menumarginx * scale;
                float leftmenupadding = Math.Max(0, (canvaswidth - menuwidthoncanvas) / 2);
                float rightmenupadding = leftmenupadding;
                bool isDarkMode = GHApp.DarkMode;
                bool isEquipmentSideShown = MenuEquipmentSideShown;
                bool areEquipmentIconsShown = GHApp.ShowEquipmentIcons;
                GHMenuItem selectedEquipmentItem = null;
                float innerleftpadding = 0;
                float curmenuoffset = isEquipmentSideShown ? InterlockedEquipmentMenuScrollOffset : InterlockedMenuScrollOffset;
                EquipmentSlot equipmentSlotActive = EquipmentSlotActive;
                bool menuIsTwoWeap = MenuIsTwoWeap;
                bool equipmentDrawFirstTime = EquipmentDrawFirstTime;

                if (isEquipmentSideShown)
                {
                    y = curmenuoffset;
                    int numRows = isLandscape ? 4 : 6;
                    int numColumns = (_equipmentSlots.Length - 1) / numRows + 1;
                    float framewidth = picturewidth + picturewidth / 2;
                    float framepadding = (framewidth - picturewidth) / 2;
                    float frameborderpadding = (framewidth * 19) / 177;
                    float minrowheight = textPaint.FontSpacing;
                    float pictureverticalpadding = (picturewidth - minrowheight) / 2;
                    float framexmargin = framewidth / 5;
                    float frameymargin = framewidth / 10;
                    float totalgridwith = numColumns * framewidth + (numColumns - 1) * framexmargin;
                    innerleftpadding = Math.Max(0, (menuwidthoncanvas - totalgridwith) / 2);
                    bool showSwapButton = (equipmentSlotActive != null && (equipmentSlotActive.WornFlag == obj_worn_flags.W_SWAPWEP || equipmentSlotActive.WornFlag == obj_worn_flags.W_SWAPWEP2));

                    if (equipmentDrawFirstTime)
                    {
                        _wornMenuItems.Clear();
                        _allWornBits = 0;
                        for (int j = 0; j < _equipmentSlots.Length; j++)
                            _equipmentMatchingItems[j] = 0;
                        for (int i = 0; i < menuItems?.Count; i++)
                        {
                            var menuItem = menuItems[i];
                            if (menuItem != null)
                            {
                                long wornBits = menuItem.ObjWornBits;
                                if (wornBits != 0L)
                                {
                                    _allWornBits |= wornBits;
                                    _wornMenuItems.Add(menuItem);
                                }
                                for (int j = 0; j < _equipmentSlots.Length; j++)
                                    if (menuItem.EquipmentSlotMatch(_equipmentSlots[j], menuIsTwoWeap))
                                        _equipmentMatchingItems[j]++;
                            }
                        }
                        EquipmentDrawFirstTime = false;
                    }
                    int count = 0;
                    float baseTextSize = 10 * scale * customScale;
                    textPaint.TextSize = baseTextSize;
                    x += leftmenupadding + innerleftpadding;
                    float start_x = x;
                    SKImage slotBitmap = isDarkMode ? GHApp.InventorySlotDarkBitmap : GHApp.InventorySlotLightBitmap;
                    textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                    float gridHeight = 0;
                    bool gridHeightFirst = true;
                    bool isBimanual = false;
                    bool isSwapBimanual = false;
                    GHMenuItem foundBimanualItem = null;
                    GHMenuItem foundBimanualSwapItem = null;
                    int equipIdx = -1;

                    foreach (var slot in _equipmentSlots)
                    {
                        equipIdx++;
                        GHMenuItem foundItem = null;
                        int foundItemIndex = -1;
                        if ((_allWornBits & (long)slot.WornFlag) != 0)
                        {
                            for (int i = 0; i < _wornMenuItems.Count; i++)
                            {
                                var menuItem = _wornMenuItems[i];
                                if (menuItem != null)
                                {
                                    long wornBits = menuItem.ObjWornBits;
                                    if (wornBits == (long)slot.WornFlag)
                                    {
                                        foundItem = menuItem;
                                        foundItemIndex = MenuCanvas.MenuItems?.IndexOf(foundItem) ?? -1;
                                        if (slot.WornFlag == obj_worn_flags.W_WEP && foundItem.IsObjBimanual)
                                        {
                                            isBimanual = true;
                                            foundBimanualItem = foundItem;
                                        }
                                        else if (slot.WornFlag == obj_worn_flags.W_SWAPWEP && foundItem.IsObjBimanual)
                                        {
                                            isSwapBimanual = true;
                                            foundBimanualSwapItem = foundItem;
                                        }
                                        break;
                                    }
                                }
                            }
                        }

                        float textpadding = - textPaint.FontMetrics.Ascent;
                        x += framewidth / 2;
                        y += textpadding;
                        if (!string.IsNullOrEmpty(slot.SlotName))
                            textPaint.DrawTextOnCanvas(canvas, slot.SlotName, x, y, SKTextAlign.Center);

                        x = start_x;
                        y += textPaint.FontMetrics.Descent;
                        float highLightPadding = (framewidth * 4) / 177;
                        SKRect picRect = new SKRect(x, y, x + framewidth, y + framewidth);
                        SKRect highlightRect = new SKRect(x + highLightPadding, y + highLightPadding, x + framewidth - highLightPadding, y + framewidth - highLightPadding);
                        _equipmentPaintDrawBounds[equipIdx] = picRect;
                        bool isHover = isMenuHovering && picRect.Contains(menuHoverPoint);
                        bool selMatches = selectionIndex >= 0 && foundItemIndex >= 0 && selectionIndex == foundItemIndex;
                        bool isItemSelected = (foundItem != null && (selMatches || foundItem.Selected));
                        bool isHighlighted = (equipmentSlotActive != null && slot.WornFlag == equipmentSlotActive.WornFlag);
                        bool isNotActiveBimanual = (slot.WornFlag == obj_worn_flags.W_WEP2 && isBimanual);
                        bool isNotActiveSwapBimanual = (slot.WornFlag == obj_worn_flags.W_SWAPWEP2 && isSwapBimanual);
                        bool isNotActive = isNotActiveBimanual || isNotActiveSwapBimanual;
                        float extraOpacity = 1.0f;
                        if (foundItem != null && selMatches)
                        {
                            selectedEquipmentItem = foundItem;
                        }
                        SKColor oldColor = textPaint.Color;
                        textPaint.Color = isHighlighted ? (isDarkMode ? (isHover ? _menuHighlightHoverOverSelectedDarkColor : _menuHighlightSelectedDarkColor) : (isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor)) : (isDarkMode ? _inventorySlotBackgroundDarkColor : _inventorySlotBackgroundColor);
                        textPaint.Style = SKPaintStyle.Fill;
                        if (!isNotActive)
                            canvas.DrawRect(highlightRect, textPaint.Paint);
                        textPaint.Color = oldColor;

                        if (isNotActive)
                            textPaint.Color = UIUtils.GHSemiTransparentBlack;
                        else if (isHover)
                            textPaint.Paint.ColorFilter = UIUtils.HighlightColorFilter;
                        else if (isHighlighted)
                            textPaint.Paint.ColorFilter = UIUtils.MapHighlightColorFilter;
                        canvas.DrawImage(slotBitmap, picRect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , textPaint.Paint);
                        textPaint.Paint.ColorFilter = null;
                        textPaint.Color = oldColor;
                        if (foundItem != null && foundItemIndex >= 0)
                        {
                            localMenuDrawBounds.DrawBoundList[foundItemIndex].EquipmentDrawBounds = picRect;
                        }

                        x += framepadding;
                        y += framepadding;

                        bool origItemFound = foundItem != null;

                        if (isNotActive && foundItem == null)
                        {
                            if (isNotActiveBimanual && foundBimanualItem != null)
                            {
                                foundItem = foundBimanualItem;
                                extraOpacity = 0.5f;
                            }
                            else if (isNotActiveSwapBimanual && foundBimanualSwapItem != null)
                            {
                                foundItem = foundBimanualSwapItem;
                                extraOpacity = 0.5f;
                            }
                        }

                        if (foundItem != null)
                        {
                            y += pictureverticalpadding;
                            /* Icon */
                            float glyph_start_y = y;
                            if (!(glyph_start_y + minrowheight <= 0 || glyph_start_y >= canvasheight))
                            {
                                canvas.Save();
                                try
                                {
                                    foundItem.GlyphImageSource.AutoSize = true;
                                    foundItem.GlyphImageSource.DoAutoSize();
                                    if (foundItem.GlyphImageSource.Height > 0)
                                    {
                                        float glyphxcenterpadding = (picturewidth - minrowheight * foundItem.GlyphImageSource.Width / foundItem.GlyphImageSource.Height) / 2;
                                        canvas.Translate(x + glyphxcenterpadding, glyph_start_y);
                                        canvas.Scale(minrowheight / Math.Max(1, foundItem.GlyphImageSource.Height));
                                        foundItem.GlyphImageSource.DrawOnCanvas(canvas, usingGL, isHover, isHighFilterQuality, fixRects, fixFiltering, extraOpacity);
                                    }
                                }
                                finally
                                {
                                    canvas.Restore();
                                }
                                if (foundItem.MaxCount > 1)
                                {
                                    textPaint.TextSize = baseTextSize * 1.1f;
                                    textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                                    textPaint.DrawTextOnCanvas(canvas, foundItem.MaxCount.ToString(), 
                                        //x + picturewidth, y + minrowheight + pictureverticalpadding - textPaint.FontMetrics.Descent,
                                        //x + picturewidth, y - pictureverticalpadding + framepadding / 8 - textPaint.FontMetrics.Ascent,
                                        x, y - pictureverticalpadding - textPaint.FontMetrics.Ascent,
                                        SKTextAlign.Left);
                                    textPaint.Color = oldColor;
                                    textPaint.TextSize = baseTextSize;
                                }
                            }
                        }
                        else
                        {
                            int slotPicIndex = slot.AltPictureStyle == 0 ? slot.PictureIndex : slot.AltPictureStyle == 1 && !menuIsTwoWeap ? slot.AltPictureIndex : slot.PictureIndex;
                            SKRect wornRect = new SKRect(x, y, x + picturewidth, y + picturewidth);
                            SKImage bitmap = GHApp.InventoryIconBitmaps[slotPicIndex];
                            textPaint.Paint.ColorFilter = isNotActive ? (isDarkMode ? UIUtils.InventoryDarkInactiveColorFilter : UIUtils.InventoryLightInactiveColorFilter) : (isDarkMode ? UIUtils.InventoryDarkUnwornColorFilter : UIUtils.InventoryLightUnwornColorFilter);
                            if (bitmap != null)
                                canvas.DrawImage(bitmap, wornRect
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , textPaint.Paint);
                            textPaint.Paint.ColorFilter = null;

                            y += pictureverticalpadding;
                        }

                        int numOtherItems = _equipmentMatchingItems[equipIdx] - (origItemFound ? 1 : 0);
                        if (numOtherItems > 0)
                        {
                            textPaint.TextSize = baseTextSize * 1.1f;
                            textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                            textPaint.DrawTextOnCanvas(canvas, numOtherItems.ToString(),
                                //x + picturewidth / 2, y + picturewidth / 2 - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent,
                                x + picturewidth - framepadding / 8, y - pictureverticalpadding + picturewidth - framepadding / 8,
                                SKTextAlign.Right);
                            textPaint.Color = oldColor;
                            textPaint.TextSize = baseTextSize;
                        }

                        x = start_x;
                        y += minrowheight + pictureverticalpadding + framepadding;
                        //y += textPaint.FontMetrics.Descent + frameborderpadding;
                        y += frameymargin;
                        count++;
                        if ((count % numRows) == 0)
                        {
                            if (y > gridHeight || gridHeightFirst)
                            {
                                gridHeight = y;
                                gridHeightFirst = false;
                            }
                            x += framewidth + framexmargin;
                            start_x = x;
                            y = curmenuoffset;
                        }
                    }

                    SKRect swapButtonRect;
                    if (showSwapButton)
                    {
                        y += textPaint.FontMetrics.Descent + framepadding;
                        swapButtonRect = new SKRect(x, y, x + framewidth, y + framewidth);
                        bool isSwapHover = isMenuHovering && swapButtonRect.Contains(menuHoverPoint);
                        if (isSwapHover)
                            textPaint.Paint.ColorFilter = UIUtils.HighlightColorFilter;
                        canvas.DrawImage(GHApp.GetCachedImageSourceBitmap(_swapButtonImagePath, true), swapButtonRect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , textPaint.Paint);
                        textPaint.Paint.ColorFilter = null;
                    }
                    else 
                        swapButtonRect = new SKRect();

                    lockTaken = false;
                    try
                    {
                        Monitor.TryEnter(_swapButtonRectLock, ref lockTaken);
                        if (lockTaken)
                        {
                            _swapButtonRect = swapButtonRect;
                        }
                    }
                    finally
                    {
                        if (lockTaken)
                            Monitor.Exit(_swapButtonRectLock);
                    }
                    lockTaken = false;

                    x = leftmenupadding + innerleftpadding;
                    y = gridHeight;
                    TotalEquipmentMenuHeight = y - curmenuoffset;

                    lockTaken = false;
                    try
                    {
                        Monitor.TryEnter(_equipmentRectLock, ref lockTaken);
                        if (lockTaken)
                        {
                            _equipmentPaintDrawBounds.CopyTo(_equipmentDrawBounds, 0);
                        }
                    }
                    finally
                    {
                        if (lockTaken)
                            Monitor.Exit(_equipmentRectLock);
                    }
                    lockTaken = false;
                }

                if (!isEquipmentSideShown || selectedEquipmentItem != null || equipmentSlotActive != null)
                {
                    if (!isEquipmentSideShown)
                        y = curmenuoffset;
                    float accel_fixed_width = 10;
                    bool first = true, firstDrawn = true;
                    float bottomPadding = 0;
                    float topPadding = 0;
                    float maintext_x_start = 0;
                    float fontspacingpadding = 0;
                    bool wrapglyph = MenuCanvas.PublishedWindow != null && isEquipmentSideShown ? MenuCanvas.PublishedWindow.WrapGlyph : false;
                    float glyphpadding = 0;
                    float glyphystart = isEquipmentSideShown ? 0 : scale * (float)Math.Max(0.0, MenuWindowGlyphImage.ThreadSafeY - MenuCanvas.ThreadSafeY);
                    float glyphyend = isEquipmentSideShown ? 0 : scale * (float)Math.Max(0.0, MenuWindowGlyphImage.ThreadSafeY + MenuWindowGlyphImage.ThreadSafeHeight - MenuCanvas.ThreadSafeY);
                    //lock (MenuCanvas.MenuItemLock)
                    {
                        bool has_pictures = false;
                        bool has_identifiers = false;
                        localMenuDrawBounds.FirstDrawnMenuItemIdx = -1;
                        localMenuDrawBounds.LastDrawnMenuItemIdx = -1;
                        localMenuDrawBounds.ScrollOffset = curmenuoffset;
                        foreach (GHMenuItem mi in menuItems)
                        {
                            if (mi.IsTapSelectable || mi.SpecialMark != '\0')
                                has_identifiers = true;

                            if (mi.IsGlyphVisible)
                                has_pictures = true;

                            if (has_identifiers && has_pictures)
                                break;
                        }

                        bool showHotbarSlots = MenuShowsHotbarSlots;
                        bool showStashToggles = MenuShowsStashToggles;
                        //lock (_refreshMenuRowCountLock)
                        {
                            int idx = -1;
                            float firstMinRowHeight = -1;
                            foreach (GHMenuItem mi in menuItems)
                            {
                                idx++;
                                if (isEquipmentSideShown && (equipmentSlotActive != null ? !mi.EquipmentSlotMatch(equipmentSlotActive, menuIsTwoWeap) : selectedEquipmentItem != mi))
                                {
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds = new SKRect();
                                    continue;
                                }

                                bool IsMiButton = mi.IsButton;
                                float extra_vertical_padding = IsMiButton ? 12f : 0f;

                                /* Padding */
                                bottomPadding = (mi.BottomPadding + extra_vertical_padding) * scale * customScale;
                                topPadding = (mi.TopPadding + extra_vertical_padding) * scale * customScale;

                                /* Text Size and Minimum Row Height */
                                if ((mi.NHAttribute & (int)MenuItemAttributes.HalfSize) != 0)
                                    textPaint.TextSize = (mi.MinimumTouchableTextSize / 2) * scale * customScale;
                                else
                                    textPaint.TextSize = mi.MinimumTouchableTextSize * scale * customScale;
                                float minrowheight = mi.MinimumRowHeight(textPaint.FontSpacing, bottomPadding, topPadding, canvaswidth, canvasheight);
                                /* A hotbar slot circle or a container's item count circle sits at the row's right end; the text wraps short of it */
                                float rowrightpadding = rightmenupadding + ((showHotbarSlots && mi.HotbarSlot > 0) || mi.IsContentsKnown ? minrowheight * 1.1f : 0f);
                                /* The stash icon takes the worn icon's place at the row's right end; the count circle moves left of it */
                                bool rowShowsStashIcon = showStashToggles && mi.IsTapSelectable;
                                float stashSlotWidth = rowShowsStashIcon ? minrowheight * 1.1f : 0f;
                                float paddingAdjustment = 0;
                                if (firstMinRowHeight == -1)
                                    firstMinRowHeight = minrowheight;
                                if ((isInventory || showStashToggles) && !isEquipmentSideShown && firstMinRowHeight > 0 && leftmenupadding > firstMinRowHeight / 2 + scaledmenumarginx)
                                    paddingAdjustment += -firstMinRowHeight / 2;
                                if (!isEquipmentSideShown || !isLandscape)
                                    x = leftmenupadding + paddingAdjustment;
                                else
                                    x = leftmenupadding + innerleftpadding;
                                /* Where the icon column right of the text does not fit, the text wraps short of the stash icon */
                                if (rowShowsStashIcon
                                    && !(x + (canvaswidth - leftmenupadding - rightmenupadding - (isEquipmentSideShown && isLandscape ? innerleftpadding * 2 : 0)) + minrowheight < canvaswidth - scaledmenumarginx))
                                    rowrightpadding += stashSlotWidth;

                                //mi.DrawBounds.Left = x;
                                localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Left = x;

                                float mainfontsize = (float)mi.FontSize * scale * customScale;
                                float relsuffixsize = (float)mi.RelativeSuffixFontSize;
                                float suffixfontsize = relsuffixsize * mainfontsize;
                                string mainFontFamily = mi.FontFamily;
                                SKTypeface mainFont = GHApp.GetTypefaceByName(mainFontFamily);
                                textPaint.Typeface = mainFont;
                                textPaint.TextSize = mainfontsize;
                                //textPaint.TextAlign = SKTextAlign.Left;

                                if (MenuWindowGlyphImage.ThreadSafeIsVisible && wrapglyph)
                                    glyphpadding = scale * (float)Math.Max(0.0, MenuCanvas.ThreadSafeX + MenuCanvas.ThreadSafeWidth - MenuWindowGlyphImage.ThreadSafeX);
                                else
                                    glyphpadding = 0;

                                float drawbtop = y;
                                float drawbbottom = 0;
                                float drawbright = 0;
                                //mi.DrawBounds.Top = drawbtop;
                                localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Top = drawbtop;
                                //if (mi.DrawBounds.Top >= canvasheight)
                                //    break;

                                if (first)
                                {
                                    accel_fixed_width = textPaint.MeasureText("A"); // textPaint.FontMetrics.AverageCharacterWidth; // + 3 * textPaint.MeasureText(" ");
                                    maintext_x_start = leftmenupadding + paddingAdjustment + leftinnerpadding + (has_identifiers && !MenuCanvas.HideMenuLetters ? accel_fixed_width : 0) + (has_pictures ? picturepadding + picturewidth + picturepadding : !MenuCanvas.HideMenuLetters ? accel_fixed_width : 0 /*textPaint.FontMetrics.AverageCharacterWidth*/);
                                    first = false;
                                }

                                int maintextrows = 1;
                                int suffixtextrows = 0;
                                int suffix2textrows = 0;

                                string[] maintextsplit = mi.MainTextSplit;
                                string[] suffixtextsplit = mi.SuffixTextSplit;
                                string[] suffix2textsplit = mi.Suffix2TextSplit;
                                List<byte[]> mainattrssplit = mi.MainSplitAttrs;
                                List<byte[]> suffixattrssplit = mi.SuffixSplitAttrs;
                                List<byte[]> suffix2attrssplit = mi.Suffix2SplitAttrs;
                                List<byte[]> maincolorssplit = mi.MainSplitColors;
                                List<byte[]> suffixcolorssplit = mi.SuffixSplitColors;
                                List<byte[]> suffix2colorssplit = mi.Suffix2SplitColors;

                                List<float> mainrowwidths = null, suffixrowwidths = null, suffix2rowwidths = null;

                                if (RefreshMenuRowCounts || !mi.TextRowCountsSet)
                                {
                                    maintextrows = CountTextSplitRows(maintextsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out mainrowwidths);
                                    mi.MainTextRows = maintextrows;
                                    mi.MainTextRowWidths = mainrowwidths;

                                    textPaint.TextSize = suffixfontsize;
                                    suffixtextrows = CountTextSplitRows(suffixtextsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out suffixrowwidths);
                                    mi.SuffixTextRows = suffixtextrows;
                                    mi.SuffixTextRowWidths = suffixrowwidths;

                                    suffix2textrows = CountTextSplitRows(suffix2textsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out suffix2rowwidths);
                                    mi.Suffix2TextRows = suffix2textrows;
                                    mi.Suffix2TextRowWidths = suffix2rowwidths;

                                    mi.TextRowCountsSet = true;
                                }
                                else
                                {
                                    maintextrows = mi.MainTextRows;
                                    suffixtextrows = mi.SuffixTextRows;
                                    suffix2textrows = mi.Suffix2TextRows;
                                    mainrowwidths = mi.MainTextRowWidths;
                                    suffixrowwidths = mi.SuffixTextRowWidths;
                                    suffix2rowwidths = mi.Suffix2TextRowWidths;
                                }
                                textPaint.TextSize = mainfontsize;

                                fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                                float generallinepadding = Math.Max(0.0f, (minrowheight - (textPaint.FontSpacing) * ((float)maintextrows + suffixtextrows * (mi.IsSuffixTextVisible ? relsuffixsize : 0.0f) + (mi.IsSuffix2TextVisible ? relsuffixsize : 0.0f))) / 2);

                                bool isselected = selectionHow == SelectionMode.Multiple ? mi.Selected :
                                    selectionHow == SelectionMode.Single ? idx == selectionIndex : false;

                                float totalRowHeight = topPadding + bottomPadding + ((float)maintextrows + suffixtextrows * (mi.IsSuffixTextVisible ? relsuffixsize : 0.0f) + (mi.IsSuffix2TextVisible ? relsuffixsize : 0.0f)) * (textPaint.FontSpacing) + 2 * generallinepadding;
                                float totalRowWidth = canvaswidth - leftmenupadding - rightmenupadding - (isEquipmentSideShown && isLandscape ? innerleftpadding * 2 : 0);
                                float totalRowExtraSpacing = IsMiButton ? 12.0f * scale * customScale : 0f;

                                drawbright = localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Left + totalRowWidth;
                                drawbbottom = localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Top + totalRowHeight;

                                if (y + totalRowHeight <= 0 || y >= canvasheight)
                                {
                                    /* Just add the total row height */
                                    y += totalRowHeight;
                                    //mi.DrawBounds.Right = mi.DrawBounds.Left + totalRowWidth;
                                    //mi.DrawBounds.Bottom = mi.DrawBounds.Top + totalRowHeight;
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Right = drawbright;
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Bottom = drawbbottom;
                                    y += totalRowExtraSpacing;
                                }
                                else
                                {
                                    if (firstDrawn)
                                    {
                                        localMenuDrawBounds.FirstDrawnMenuItemIdx = idx;
                                        firstDrawn = false;
                                    }

                                    /* Selection rectangle */
                                    bool isSelectable = selectionHow != SelectionMode.None && mi.IsTapSelectable;
                                    bool iconsFitRight = x + totalRowWidth + minrowheight < canvaswidth - scaledmenumarginx;
                                    SKRect selectionrect = new SKRect(x, y, x + totalRowWidth + ((isInventory || showStashToggles) && iconsFitRight ? minrowheight : 0), y + totalRowHeight);
                                    bool isFocused = gamepadFocusVisible && idx == gamepadFocusIndex && !isEquipmentSideShown;
#if WINDOWS || GNH_AVALONIA
                                    bool isHover = false;
                                    if (!gamepadFocusVisible)
                                    {
                                        lock (_menuHoverLock)
                                        {
                                            isHover = _menuIsHovering && selectionrect.Contains(_menuHoverPoint);
                                        }
                                    }
#else
                                    bool isHover = IsMiButton; /* On mobile, all buttons are normal / hover color automatically */
#endif
                                    float focusScale = scale * customScale;
                                    float focusRadius = 6f * focusScale;
                                    SKRect focusRect = selectionrect;
                                    focusRect.Inflate(-focusScale, -focusScale);
                                    if (IsMiButton)
                                    {
                                        /* A focused button gets the hover look, brightened, with a glow behind it */
                                        isHover |= isFocused;
                                        SKImage buttonImage = isselected || mi.Highlighted ? GHApp.ButtonSelectedBitmap : isHover ? GHApp.ButtonNormalBitmap : GHApp.ButtonDisabledBitmap;
                                        if (isFocused)
                                            GHGamepadFocusGlow.DrawImageGlow(canvas, buttonImage, selectionrect, focusScale);
                                        SKPaint buttonPaint = isFocused && buttonImage != GHApp.ButtonSelectedBitmap ? _menuGamepadFocusImagePaint : null;
                                        canvas.DrawImage(buttonImage, selectionrect
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , buttonPaint);
                                    }
                                    else // if (!isEquipmentSideShown)
                                    {
                                        if (isselected)
                                        {
                                            textPaint.Color = isFocused ? _menuGamepadFocusOverSelectedColor : isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                        else if (mi.Highlighted)
                                        {
                                            textPaint.Color = isHover ? _menuHighlightHoverOverAutoClickedColor : _menuHighlightAutoClickedColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                        else if (isFocused)
                                        {
                                            using (SKShader focusShader = SKShader.CreateLinearGradient(new SKPoint(focusRect.Left, focusRect.Top), new SKPoint(focusRect.Right, focusRect.Top),
                                                new SKColor[] { _menuGamepadFocusFillStartColor, _menuGamepadFocusFillEndColor }, null, SKShaderTileMode.Clamp))
                                            {
                                                _menuGamepadFocusFillPaint.Shader = focusShader;
                                                canvas.DrawRoundRect(focusRect, focusRadius, focusRadius, _menuGamepadFocusFillPaint);
                                                _menuGamepadFocusFillPaint.Shader = null;
                                            }
                                        }
                                        else if (isHover && isSelectable)
                                        {
                                            textPaint.Color = mi.IsAutoClickOk || MenuCanvas.ClickOKOnSelection ? _menuHighlightHoverOverAutoClickableColor : _menuHighlightHoverOverSelectableColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                    }
                                    //else if (isHover)
                                    //{
                                    //    textPaint.Color = _menuHighlightHoverOverAutoClickableColor; //(isDarkMode ? (isHover ? _menuHighlightHoverOverSelectedDarkColor : _menuHighlightSelectedDarkColor) : (isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor));
                                    //    textPaint.Style = SKPaintStyle.Fill;
                                    //    canvas.DrawRect(selectionrect, textPaint.Paint);
                                    //}

                                    if (isFocused && !IsMiButton)
                                    {
                                        /* The glow around the row marks the focus over any selection or highlight fill */
                                        GHGamepadFocusGlow.DrawRowGlow(canvas, focusRect, focusRadius, focusScale,
                                            revertBW ? _menuGamepadFocusGlowLightColor : _menuGamepadFocusGlowDarkColor,
                                            _menuGamepadFocusGlowPaint);
                                    }

                                    float singlelinepadding = Math.Max(0.0f, ((float)(maintextrows - 1) * (textPaint.FontSpacing)) / 2);
                                    y += topPadding;
                                    y += generallinepadding;
                                    y += fontspacingpadding;
                                    y -= textPaint.FontMetrics.Ascent;
                                    x += leftinnerpadding;

                                    if (has_identifiers && !MenuCanvas.HideMenuLetters)
                                    {
                                        if (!mi.IsTapSelectable && mi.SpecialMark != '\0')
                                            str = mi.FormattedSpecialMark;
                                        else
                                            str = mi.FormattedAccelerator;
                                        textPaint.Color = isHighlightedKeys ? (revertBW ? _keyIdentifierTextColorReverted : _keyIdentifierTextColor) : SKColors.Gray;
                                        float identifier_y =
                                            mi.IsSuffixTextVisible || mi.IsSuffix2TextVisible ? (selectionrect.Top + selectionrect.Bottom) / 2 - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent
                                            : y + singlelinepadding;
                                        if (!(y + singlelinepadding + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + singlelinepadding + textPaint.FontMetrics.Ascent >= canvasheight))
                                            textPaint.DrawTextOnCanvas(canvas, str, x, identifier_y);
                                        x += accel_fixed_width;
                                    }

                                    if (has_pictures)
                                    {
                                        x += picturepadding;

                                        /* Icon */
                                        float glyph_start_y = drawbtop + Math.Max(0, (totalRowHeight - minrowheight) / 2);
                                        if (mi.IsGlyphVisible && !(glyph_start_y + minrowheight <= 0 || glyph_start_y >= canvasheight))
                                        {
                                            canvas.Save();
                                            try
                                            {
                                                mi.GlyphImageSource.AutoSize = true;
                                                mi.GlyphImageSource.DoAutoSize();
                                                if (mi.GlyphImageSource.Height > 0)
                                                {
                                                    float glyphxcenterpadding = (picturewidth - minrowheight * mi.GlyphImageSource.Width / mi.GlyphImageSource.Height) / 2;
                                                    canvas.Translate(x + glyphxcenterpadding, glyph_start_y);
                                                    canvas.Scale(minrowheight / Math.Max(1, mi.GlyphImageSource.Height));
                                                    mi.GlyphImageSource.DrawOnCanvas(canvas, usingGL, false, isHighFilterQuality, fixRects, fixFiltering);
                                                }
                                            }
                                            finally
                                            {
                                                canvas.Restore();
                                            }
                                        }
                                        x += picturewidth + picturepadding;
                                    }
                                    else if (!MenuCanvas.HideMenuLetters)
                                    {
                                        x += accel_fixed_width; // textPaint.FontMetrics.AverageCharacterWidth;
                                    }

                                    /* Worn icon */
                                    bool hasWornIcon = mi.IsObjWorn;
                                    if (hasWornIcon && areEquipmentIconsShown && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        long wornBits = mi.ObjWornBits;
                                        bool isShield = mi.IsObjShield;
                                        int slotPicIndex = GetInventorySlotPictureIndex(wornBits, isShield);
                                        if (slotPicIndex >= 0)
                                        {
                                            float wornmargin = minrowheight * 0.025f + minrowheight / 10;
                                            SKRect wornRect = new SKRect(selectionrect.Right - minrowheight - wornmargin, selectionrect.Top + (selectionrect.Height - minrowheight) / 2, selectionrect.Right - wornmargin, selectionrect.Bottom - (selectionrect.Height - minrowheight) / 2);
                                            SKImage bitmap = GHApp.InventoryIconBitmaps[slotPicIndex];
                                            textPaint.Paint.ColorFilter = isDarkMode ? UIUtils.InventoryDarkWornColorFilter : UIUtils.InventoryLightWornColorFilter;
                                            canvas.DrawImage(bitmap, wornRect
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            , textPaint.Paint);
                                            textPaint.Paint.ColorFilter = null;
                                        }
                                    }

                                    /* Main text */
                                    SKColor maincolor = UIUtils.NHColor2SKColorCore(mi.NHColor, mi.NHAttribute, revertBW && !IsMiButton, IsMiButton && isselected);
                                    textPaint.Color = !IsMiButton || isHover ? maincolor : UIUtils.NonHoveringSKColorAdjustment(maincolor);

                                    //int split_idx_on_row = -1;
                                    bool firstprintonrow = true;
                                    float start_x = x;
                                    float indent_start_x = start_x;
                                    string trimmed_maintext = mi.TrimmedMainText;
                                    //string indentstr = GHUtils.GetIndentationString(trimmed_maintext, mi.NHAttribute);
                                    //if (indentstr != "")
                                    //{
                                    //    indent_start_x += textPaint.MeasureText(indentstr);
                                    //}
                                    ReadOnlySpan<char> indentSpan;
                                    GHUtils.GetIndentationSpan(trimmed_maintext, mi.NHAttribute, out indentSpan);
                                    if (!indentSpan.IsEmpty)
                                        indent_start_x += textPaint.MeasureText(indentSpan);

                                    string altFontFamily;
                                    if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                        textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                    DrawTextSplit(canvas, maintextsplit, mainattrssplit, maincolorssplit, mainrowwidths, ref x, ref y, ref firstprintonrow, indent_start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                    textPaint.Typeface = mainFont;
                                    /* Rewind and next line */
                                    x = start_x;
                                    y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                    firstprintonrow = true;

                                    /* Suffix text */
                                    if (mi.IsSuffixTextVisible)
                                    {
                                        SKColor suffixcolor = mi.UseColorForSuffixes ? maincolor : revertBW && !IsMiButton ? _suffixTextColorReverted : _suffixTextColor;
                                        textPaint.Color = !IsMiButton || isHover ? suffixcolor : UIUtils.NonHoveringSKColorAdjustment(suffixcolor);
                                        textPaint.TextSize = suffixfontsize;
                                        y += fontspacingpadding;
                                        y -= textPaint.FontMetrics.Ascent;
                                        if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                            textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                        DrawTextSplit(canvas, suffixtextsplit, suffixattrssplit, suffixcolorssplit, suffixrowwidths, ref x, ref y, ref firstprintonrow, start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                        textPaint.Typeface = mainFont;
                                        /* Rewind and next line */
                                        x = start_x;
                                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                        firstprintonrow = true;
                                    }

                                    /* Suffix 2 text */
                                    if (mi.IsSuffix2TextVisible)
                                    {
                                        SKColor suffix2color = mi.UseColorForSuffixes ? maincolor : revertBW && !IsMiButton ? _suffixTextColorReverted : _suffixTextColor;
                                        textPaint.Color = !IsMiButton || isHover ? suffix2color : UIUtils.NonHoveringSKColorAdjustment(suffix2color);
                                        textPaint.TextSize = suffixfontsize;
                                        fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                                        y += fontspacingpadding;
                                        y -= textPaint.FontMetrics.Ascent;
                                        if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                            textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                        DrawTextSplit(canvas, suffix2textsplit, suffix2attrssplit, suffix2colorssplit, suffix2rowwidths, ref x, ref y, ref firstprintonrow, start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                        textPaint.Typeface = mainFont;
                                        /* Rewind and next line */
                                        x = start_x;
                                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                        firstprintonrow = true;
                                    }

                                    y += generallinepadding;

                                    y += bottomPadding;
                                    drawbright = canvaswidth - (rightmenupadding + paddingAdjustment);
                                    drawbbottom = y;
                                    //mi.DrawBounds.Bottom = y;
                                    //mi.DrawBounds.Right = canvaswidth - (rightmenupadding + paddingAdjustment); //This should cover the worn icon, too
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Right = drawbright; //This should cover the worn icon, too
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Bottom = drawbbottom;
                                    localMenuDrawBounds.LastDrawnMenuItemIdx = idx;
                                    //if (isEquipmentSideShown)
                                    //{
                                    //    //SelectedEquipmentDrawBounds = mi.DrawBounds;
                                    //    localMenuDrawBounds[localMenuDrawBounds.Length - 1].DrawBounds = localMenuDrawBounds[idx].DrawBounds;
                                    //}

                                    /* Stash icon, in the worn icon's rectangle and over it if both are shown */
                                    localMenuDrawBounds.DrawBoundList[idx].StashDrawBounds = new SKRect();
                                    if (rowShowsStashIcon && GHApp._inventoryBitmap != null && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float iconmargin = minrowheight * 0.025f + minrowheight / 10;
                                        SKRect iconrect = new SKRect(selectionrect.Right - minrowheight - iconmargin, selectionrect.Top + (selectionrect.Height - minrowheight) / 2,
                                            selectionrect.Right - iconmargin, selectionrect.Bottom - (selectionrect.Height - minrowheight) / 2);
                                        bool stashlit = mi.Selected && mi.IsStashMarked;
                                        _menuStashIconPaint.ColorFilter = stashlit ? null : UIUtils.GrayedColorFilter;
                                        _menuStashIconPaint.Color = stashlit ? SKColors.White : SKColors.White.WithAlpha(140);
                                        canvas.DrawImage(GHApp._inventoryBitmap, iconrect,
#if GNH_MAUI
                                            new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                            _menuStashIconPaint);
                                        localMenuDrawBounds.DrawBoundList[idx].StashDrawBounds = iconrect;
                                    }

                                    /* Count circle */
                                    if (mi.Count > 0 && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2); // mi.DrawBounds.Height * 0.90f
                                        float circlex = drawbright - circleradius - minrowheight / 10 - stashSlotWidth;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = SKColors.Red;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        //textPaint.TextAlign = SKTextAlign.Center;
                                        textPaint.Color = SKColors.White;
                                        str = mi.Count.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Num items circle */
                                    else if (mi.UseNumItems && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, (drawbbottom - drawbtop) * 0.90f / 2);
                                        float circlex = drawbright - circleradius - 5;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = revertBW ? _numItemsBackgroundColor : _numItemsBackgroundColorDarkMode;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Style = SKPaintStyle.Fill;
                                        //textPaint.TextAlign = SKTextAlign.Center;
                                        textPaint.Color = revertBW ? SKColors.Black : SKColors.White;
                                        str = mi.NumItems.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Container item count circle */
                                    else if (mi.IsContentsKnown && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2);
                                        float circlex = drawbright - circleradius - minrowheight / 10 - stashSlotWidth;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = isDarkMode ? UIUtils.InventoryDarkWornColor : _numItemsBackgroundColor;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Color = isDarkMode ? SKColors.White : SKColors.Black;
                                        str = mi.ContentsNumItems.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Hotbar slot circle */
                                    else if (showHotbarSlots && mi.HotbarSlot > 0 && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2);
                                        float circlex = drawbright - circleradius - minrowheight / 10;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = _hotbarSlotBackgroundColor;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Color = revertBW ? SKColors.Black : SKColors.White;
                                        str = GHSpellHotbar.GetSlotCode(mi.HotbarSlot);
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = 0.7f * (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }

                                    /* Space between buttons / rows */
                                    y += totalRowExtraSpacing;
                                }
                            }
                            if (IsLandscape ? canvaswidth > canvasheight : canvaswidth <= canvasheight)
                                RefreshMenuRowCounts = false;
                        }
                        TotalMenuHeight = y - curmenuoffset;
                        if (isEquipmentSideShown)
                            TotalEquipmentMenuHeight = y - curmenuoffset;
                    }
                }

                if (screenLogging)
                {
                    if (Interlocked.CompareExchange(ref _publishMenuDashboardStats, 0, 1) != 0)
                    {
                        GHDebugDashboard.PublishMenuStats(
                            menuItems?.Count ?? 0, TotalMenuHeight,
                            _menuTextPaint, _menuDashboardTextPaint);
                    }

                    bool menuPanelCollapsed = MenuDashboardCollapsed;
                    _menuDebugDashboard.SetCollapsed(menuPanelCollapsed, MenuDashboardLogCollapsed);
                    _menuDebugDashboard.TryRefresh(!menuPanelCollapsed,
                        _localMenuScreenDebugLogs, GHConstants.MenuDashboardLogLines);
                    _menuDebugDashboard.Draw(canvas, _menuDashboardTextPaint,
                        5f, 5f, canvaswidth - 5f, canvasheight - 5f, scale * customScale);

                    menuDashboardPanelToggleRect = _menuDebugDashboard.PanelToggleRect;
                    menuDashboardLogToggleRect = _menuDebugDashboard.LogToggleRect;
                }
            }
            canvas.Flush();

            lockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiMenuDashboardPanelToggleRect = menuDashboardPanelToggleRect;
                    _uiMenuDashboardLogToggleRect = menuDashboardLogToggleRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }

            lockTaken = false;
            try
            {
                Monitor.TryEnter(_menuUIDrawBoundsLock, ref lockTaken);
                if (lockTaken)
                {
                    var localUIDrawBounds = MenuUIDrawBounds;
                    if (localUIDrawBounds != null && localUIDrawBounds.DrawBoundList != null && localUIDrawBounds.DrawBoundList.Length == localMenuDrawBounds.DrawBoundList.Length)
                    {
                        localMenuDrawBounds.CopyTo(localUIDrawBounds, 0);
                    }
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_menuUIDrawBoundsLock);
            }
            lockTaken = false;
        }
        /* Light-mode background of the num-items and container item count circles; over the parchment it looks like SaddleBrown at alpha 40 */
        private readonly SKColor _numItemsBackgroundColor = new SKColor(191, 149, 102, 100); // new SKColor(183, 136, 89, 80), new SKColor(204, 169, 123, 160)
        private readonly SKColor _numItemsBackgroundColorDarkMode = new SKColor(2, 2, 2);
        private readonly SKColor _hotbarSlotBackgroundColor = new SKColor(0xD4, 0xA0, 0x17, 0x80); /* the Spells radial's gold, half transparent */
        /* Hotbar slot circles show only when the menu is opened from the controller, decided as each menu is shown so
           that the rows' cached text wrap matches */
        private int _menuShowsHotbarSlots = 0;
        private bool MenuShowsHotbarSlots { get { return Interlocked.CompareExchange(ref _menuShowsHotbarSlots, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuShowsHotbarSlots, value ? 1 : 0); } }
        /* The menu shows per-row stash icons and the Stash all corner (GHMenuStartFlags.StashToggles) */
        private int _menuShowsStashToggles = 0;
        private bool MenuShowsStashToggles { get { return Interlocked.CompareExchange(ref _menuShowsStashToggles, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuShowsStashToggles, value ? 1 : 0); } }
        /* The stash mark a row takes when its selection changes other than by its icon or Stash all (GHMenuStartFlags.StashByDefault) */
        private int _menuStashMarkDefault = 0;
        private bool MenuStashMarkDefault { get { return Interlocked.CompareExchange(ref _menuStashMarkDefault, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuStashMarkDefault, value ? 1 : 0); } }
        /* Used only from the menu canvas paint */
        private readonly SKPaint _menuStashIconPaint = new SKPaint();

        private int CountTextSplitRows(string[] textsplit, float x_start, float canvaswidth, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, out List<float> rowWidths)
        {
            if (textsplit == null)
            {
                rowWidths = new List<float>(1);
                return 0;
            }

            rowWidths = new List<float>();
            int rows = 1;
            float calc_x_start = x_start;
            int rowidx = -1;
            float spacelength = textPaint.MeasureText(" ");
            float curendpos = calc_x_start;

            for (int s_idx = 0, s_cnt = textsplit.Length; s_idx < s_cnt; s_idx++)
            {
                string s = textsplit[s_idx];
                bool nowrap = false;
                if (string.IsNullOrWhiteSpace(s))
                    nowrap = true;
                rowidx++;
                SKImage symbolbitmap = null;
                float printlength = 0;
                float marginlength = 0;
                SKRect source_rect = new SKRect();
                if (usespecialsymbols && (symbolbitmap = GHApp.GetSpecialSymbol(s, out source_rect)) != null)
                {
                    float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                    float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                    float bmpmargin = bmpheight / 8;
                    printlength = bmpwidth;
                    marginlength = bmpmargin;
                }
                else
                {
                    printlength = textPaint.MeasureText(s);
                    marginlength = spacelength;
                }
                float endposition = calc_x_start + printlength;
                bool pastend = endposition > canvaswidth - rightmenupadding + paddingAdjustment;
                if (pastend && rowidx > 0 & !nowrap)
                {
                    rowWidths.Add(curendpos - x_start);
                    rows++;
                    curendpos = x_start + printlength;
                    rowidx = 0;
                }
                else
                {
                    curendpos = endposition;
                }
                calc_x_start = curendpos + marginlength;
            }
            rowWidths.Add(curendpos - x_start);
            return rows;
        }



        //public SKImage GetGameSpecialSymbol(string str, out SKRect source_rect)
        //{
        //    return GetGameSpecialSymbolFromSpan(str != null ? str.AsSpan() : ReadOnlySpan<char>.Empty, out source_rect);
        //}

        public SKImage GetGameSpecialSymbol(ReadOnlySpan<char> str, out SKRect source_rect)
        {
            source_rect = new SKRect();
            if (str.IsEmpty || !str.StartsWith("&"
#if !GNH_MAUI
                .AsSpan()
#endif
                ))
                return null;
            else if (str.StartsWith("&status-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 8)
            {
                int status_mark = 0;
                GHSubstring substr = new GHSubstring(str, 8).Substring(0, str.Length - 8 - 1);
                if (int.TryParse(substr.Value, out status_mark))
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    int mglyph = (int)game_ui_tile_types.STATUS_MARKS + status_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                    int mtile = GHApp.Glyph2Tile[mglyph];
                    int sheet_idx = GHApp.TileSheetIdx(mtile);
                    //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                    //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                    int tile_x, tile_y;
                    GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                    int within_tile_x = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                    int within_tile_y = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                    int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                    int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                    source_rect.Left = c_x;
                    source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                    source_rect.Top = c_y;
                    source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                    return TileMap[sheet_idx];
                }
                return null;
            }
            else if (str.StartsWith("&cond-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 6)
            {
                int condition_mark = 0;
                GHSubstring substr = new GHSubstring(str, 6).Substring(0, str.Length - 6 - 1);
                if (int.TryParse(substr.Value, out condition_mark))
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    int mglyph = (int)game_ui_tile_types.CONDITION_MARKS + condition_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                    int mtile = GHApp.Glyph2Tile[mglyph];
                    int sheet_idx = GHApp.TileSheetIdx(mtile);
                    //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                    //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                    int tile_x, tile_y;
                    GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                    int within_tile_x = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                    int within_tile_y = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                    int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                    int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                    source_rect.Left = c_x;
                    source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                    source_rect.Top = c_y;
                    source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                    return TileMap[sheet_idx];
                }
                return null;
            }
            else if (str.StartsWith("&buff-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 6)
            {
                int propidx = 0;
                GHSubstring substr = new GHSubstring(str, 6).Substring(0, str.Length - 6 - 1);
                if (int.TryParse(substr.Value, out propidx))
                {
                    if (propidx <= GHConstants.LAST_PROP)
                    {
                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                        int mglyph = (propidx - 1) / GHConstants.BUFFS_PER_TILE + GHApp.BuffTileOff;
                        int mtile = GHApp.Glyph2Tile[mglyph];
                        int sheet_idx = GHApp.TileSheetIdx(mtile);
                        //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                        //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                        int tile_x, tile_y;
                        GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                        int buff_mark = (propidx - 1) % GHConstants.BUFFS_PER_TILE;
                        int within_tile_x = buff_mark % tiles_per_row;
                        int within_tile_y = buff_mark / tiles_per_row;
                        int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                        int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                        source_rect.Left = c_x;
                        source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                        source_rect.Top = c_y;
                        source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                        return TileMap[sheet_idx];
                    }
                }
                return null;
            }
            else
            {
                SKImage bitmap = GHApp.GetSpecialSymbol(str, out source_rect);
                return bitmap;
            }
        }

        private void DrawTextSpan(SKCanvas canvas, ReadOnlySpan<char> textSpan, ReadOnlySpan<byte> attrs, ReadOnlySpan<byte> colors, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding, bool addSpace, float spaceLength)
        {
            if (textSpan.IsEmpty)
                return;

#if !GNH_MAUI
            SKColor oldColor = textPaint.Paint.Color;
            SKFilterQuality oldFilterQuality = textPaint.Paint.FilterQuality;
#endif
            int rowidx = 0;
            SKColor orig_color = textPaint.Color;
            GHSubstring printedsubline = new GHSubstring("");

            bool nowrap = false;
            if (textSpan.Length == 0 || textSpan[0] == ' ')
                nowrap = true;

            float centering_padding = 0.0f;
            if (centertext && rowwidths != null && rowidx < rowwidths.Count)
            {
                centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
            }

            if (isfirstprintonrow)
                x += centering_padding;

            float endposition = x;
            float usedglyphpadding = 0.0f;
            if (y - curmenuoffset + textPaint.FontMetrics.Ascent <= glyphyend
                && y - curmenuoffset + textPaint.FontMetrics.Descent >= glyphystart)
                usedglyphpadding = glyphpadding;

            SKImage symbolbitmap = null;
            SKRect source_rect = new SKRect();
            if (usespecialsymbols && (symbolbitmap = GetGameSpecialSymbol(textSpan, out source_rect)) != null)
            {
                textPaint.Color = orig_color;
                float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                float bmpwidth = bmpheight * (float)symbolbitmap.Width / (float)Math.Max(1, symbolbitmap.Height);
                float bmpmargin = bmpheight / 8;
                endposition = x + bmpwidth + bmpmargin;
                bool pastend = x + bmpwidth > canvaswidth - usedglyphpadding - rightmenupadding + paddingAdjustment;
                if (pastend && !isfirstprintonrow && !nowrap)
                {
                    x = indent_start_x;
                    y += textPaint.FontSpacing;
                    isfirstprintonrow = true;
                    endposition = x + bmpwidth + bmpmargin;
                }
                if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
                {
                    float bmpx = x;
                    float bmpy = y + textPaint.FontMetrics.Ascent;
                    SKRect bmptargetrect = new SKRect(bmpx, bmpy, bmpx + bmpwidth, bmpy + bmpheight);
#if !GNH_MAUI
                    textPaint.Paint.Color = SKColors.White;
                    textPaint.Paint.FilterQuality = SKFilterQuality.High;
#endif
                    canvas.DrawImage(symbolbitmap, source_rect, bmptargetrect,
#if GNH_MAUI
                            new SKSamplingOptions(SKFilterMode.Linear));
#else
                        textPaint.Paint);
                    textPaint.Paint.FilterQuality = oldFilterQuality;
                    textPaint.Paint.Color = oldColor;
#endif
                }
                isfirstprintonrow = false;
            }
            else
            {
                int char_idx = 0;
                bool do_once_empty_string = textSpan.Length == 0;
                while (char_idx < textSpan.Length || do_once_empty_string)
                {
                    do_once_empty_string = false;
                    int charidx_len = 0;
                    int new_nhcolor = !colors.IsEmpty && colors.Length > 0 && char_idx < colors.Length ? colors[char_idx] : (int)NhColor.NO_COLOR;
                    int new_nhattr = !attrs.IsEmpty && attrs.Length > 0 && char_idx < attrs.Length ? attrs[char_idx] : 0;
                    int char_idx2 = char_idx;
                    int new_nhcolor2 = new_nhcolor;
                    int new_nhattr2 = new_nhattr;

                    while (char_idx2 < textSpan.Length && new_nhcolor == new_nhcolor2 && new_nhattr == new_nhattr2)
                    {
                        char_idx2++;
                        new_nhcolor2 = !colors.IsEmpty && colors.Length > 0 && char_idx2 < colors.Length ? colors[char_idx2] : (int)NhColor.NO_COLOR;
                        new_nhattr2 = !attrs.IsEmpty && attrs.Length > 0 && char_idx2 < attrs.Length ? attrs[char_idx2] : 0;
                        charidx_len = char_idx2 - char_idx;
                    }

                    SKColor new_skcolor = UIUtils.NHColor2SKColorCore(new_nhcolor, new_nhattr, revertblackandwhite, false);
                    printedsubline.SetValue(textSpan, char_idx, charidx_len);
                    if (new_nhcolor != (int)NhColor.NO_COLOR)
                        textPaint.Color = new_skcolor;

                    float printlength = textPaint.MeasureText(printedsubline.Value);
                    endposition = x + printlength;
                    bool pastend = x + printlength > canvaswidth - usedglyphpadding - rightmenupadding + paddingAdjustment;
                    if (pastend && !isfirstprintonrow && !nowrap)
                    {
                        rowidx++;
                        isfirstprintonrow = true;

                        x = indent_start_x;

                        if (centertext && rowwidths != null && rowidx < rowwidths.Count)
                            centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
                        x += centering_padding;

                        y += textPaint.FontSpacing;
                        endposition = x + printlength;
                    }

                    if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
                    {
                        if (usetextoutline)
                        {
                            SKColor oldcolor = textPaint.Color;
                            textPaint.Color = revertblackandwhite ? SKColors.White : SKColors.Black;
                            textPaint.StrokeWidth = textPaint.TextSize / 10;
                            textPaint.Style = SKPaintStyle.Stroke;
                            textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
                            textPaint.Color = oldcolor;
                            textPaint.Style = SKPaintStyle.Fill;
                            textPaint.StrokeWidth = 0;
                        }
                        textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
                    }

                    if (new_nhcolor != (int)NhColor.NO_COLOR)
                        textPaint.Color = orig_color;

                    isfirstprintonrow = false;
                    char_idx += charidx_len;
                    x += printlength;
                }

                if (addSpace)
                    endposition += spaceLength;
            }

            x = endposition;
        }

        private int SpanIndexOf(ReadOnlySpan<char> textSpan, char c, int startIndex)
        {
            for (int i = startIndex, len = textSpan.Length; i < len; i++)
                if (textSpan[i] == c)
                    return i;

            return -1;
        }

        private void DrawSplittableText(SKCanvas canvas, ReadOnlySpan<char> textSpan, byte[] attrs, byte[] colors, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding)
        {
            int idx, startIdx = 0, len = textSpan.Length;
            do
            {
                idx = SpanIndexOf(textSpan, ' ', startIdx);
                DrawTextSpan(canvas, idx < 0 ? textSpan.Slice(startIdx) : textSpan.Slice(startIdx, idx + 1 - startIdx), 
                    attrs != null ? (idx < 0 ? attrs.AsSpan(startIdx) : attrs.AsSpan(startIdx, idx + 1 - startIdx)) : ReadOnlySpan<byte>.Empty, 
                    colors != null ? (idx < 0 ? colors.AsSpan(startIdx) : colors.AsSpan(startIdx, idx + 1 - startIdx)) : ReadOnlySpan<byte>.Empty, 
                    rowwidths, ref x, ref y, ref isfirstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, usespecialsymbols, 
                    usetextoutline, revertblackandwhite, centertext, totalrowwidth, curmenuoffset, glyphystart, glyphyend, glyphpadding, false, 0.0f);
                startIdx = idx < 0 || idx == len - 1 ? -1 : idx + 1;
            } 
            while (startIdx >= 0);
        }

        private void DrawTextSplit(SKCanvas canvas, string[] textsplit, List<byte[]> attrs_list, List<byte[]> colors_list, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding)
        {
            if (textsplit == null)
                return;

//#if !GNH_MAUI
//            SKColor oldColor = textPaint.Paint.Color;
//            SKFilterQuality oldFilterQuality = textPaint.Paint.FilterQuality;
//#endif
            float spacelength = textPaint.MeasureText(" ");
            //int idx = 0;
            //int rowidx = 0;
            //SKColor orig_color = textPaint.Color;
            //GHSubstring printedsubline = new GHSubstring("");
            for (int idx = 0, cnt = textsplit.Length; idx < cnt; idx++)
            {
                string split_str = textsplit[idx];
                byte[] attrs = attrs_list != null && idx < attrs_list.Count ? attrs_list[idx] : null;
                byte[] colors = colors_list != null && idx < colors_list.Count ? colors_list[idx] : null;

                DrawTextSpan(canvas, split_str
#if !GNH_MAUI
                    .AsSpan()
#endif
                    , attrs, colors, rowwidths, ref x, ref y, ref isfirstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, usespecialsymbols, usetextoutline, revertblackandwhite, centertext, totalrowwidth, curmenuoffset, glyphystart, glyphyend, glyphpadding, idx < textsplit.Length - 1, spacelength);

//                bool nowrap = false;
//                if (string.IsNullOrWhiteSpace(split_str))
//                    nowrap = true;

//                float centering_padding = 0.0f;
//                if(centertext && rowwidths != null && rowidx < rowwidths.Count)
//                {
//                    centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
//                }

//                if(isfirstprintonrow)
//                    x += centering_padding;

//                float endposition = x;
//                float usedglyphpadding = 0.0f;
//                if (y - curmenuoffset + textPaint.FontMetrics.Ascent <= glyphyend
//                    && y - curmenuoffset + textPaint.FontMetrics.Descent >= glyphystart)
//                    usedglyphpadding = glyphpadding;

//                SKImage symbolbitmap = null;
//                SKRect source_rect = new SKRect();
//                if(usespecialsymbols && (symbolbitmap = GetGameSpecialSymbol(split_str, out source_rect)) != null)
//                {
//                    textPaint.Color = orig_color;
//                    float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
//                    float bmpwidth = bmpheight * (float)symbolbitmap.Width / (float)Math.Max(1, symbolbitmap.Height);
//                    float bmpmargin = bmpheight / 8;
//                    endposition = x + bmpwidth + bmpmargin;
//                    bool pastend = x + bmpwidth > canvaswidth - usedglyphpadding - rightmenupadding;
//                    if (pastend && !isfirstprintonrow && !nowrap)
//                    {
//                        x = indent_start_x;
//                        y += textPaint.FontSpacing;
//                        isfirstprintonrow = true;
//                        endposition = x + bmpwidth + bmpmargin;
//                    }
//                    if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
//                    {
//                        float bmpx = x;
//                        float bmpy = y + textPaint.FontMetrics.Ascent;
//                        SKRect bmptargetrect = new SKRect(bmpx, bmpy, bmpx + bmpwidth, bmpy + bmpheight);
//#if !GNH_MAUI
//                        textPaint.Paint.Color = SKColors.White;
//                        textPaint.Paint.FilterQuality = SKFilterQuality.High;
//#endif
//                        canvas.DrawImage(symbolbitmap, source_rect, bmptargetrect,
//#if GNH_MAUI
//                            new SKSamplingOptions(SKFilterMode.Linear));
//#else
//                            textPaint.Paint);
//                        textPaint.Paint.FilterQuality = oldFilterQuality;
//                        textPaint.Paint.Color = oldColor;
//#endif
//                    }
//                    isfirstprintonrow = false;
//                }
//                else
//                {
//                    int char_idx = 0;
//                    bool do_once_empty_string =  split_str.Length == 0;
//                    while (char_idx < split_str.Length || do_once_empty_string)
//                    {
//                        do_once_empty_string = false;
//                        int charidx_len = 0;
//                        int new_nhcolor = colors != null && colors.Length > 0 && char_idx < colors.Length ? colors[char_idx] : (int)NhColor.NO_COLOR;
//                        int new_nhattr = attrs != null && attrs.Length > 0 && char_idx < attrs.Length ? attrs[char_idx] : 0;
//                        int char_idx2 = char_idx;
//                        int new_nhcolor2 = new_nhcolor;
//                        int new_nhattr2 = new_nhattr;

//                        while (char_idx2 < split_str.Length && new_nhcolor == new_nhcolor2 && new_nhattr == new_nhattr2)
//                        {
//                            char_idx2++;
//                            new_nhcolor2 = colors != null && colors.Length > 0 && char_idx2 < colors.Length ? colors[char_idx2] : (int)NhColor.NO_COLOR;
//                            new_nhattr2 = attrs != null && attrs.Length > 0 && char_idx2 < attrs.Length ? attrs[char_idx2] : 0;
//                            charidx_len = char_idx2 - char_idx;
//                        }

//                        SKColor new_skcolor = UIUtils.NHColor2SKColorCore(new_nhcolor, new_nhattr, revertblackandwhite, false);
//                        printedsubline.SetValue(split_str, char_idx, charidx_len);
//                        if (new_nhcolor != (int)NhColor.NO_COLOR)
//                            textPaint.Color = new_skcolor;

//                        float printlength = textPaint.MeasureText(printedsubline.Value);
//                        endposition = x + printlength;
//                        bool pastend = x + printlength > canvaswidth - usedglyphpadding - rightmenupadding;
//                        if (pastend && !isfirstprintonrow && !nowrap)
//                        {
//                            rowidx++;
//                            isfirstprintonrow = true;

//                            x = indent_start_x;

//                            if (centertext && rowwidths != null && rowidx < rowwidths.Count)
//                                centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
//                            x += centering_padding;

//                            y += textPaint.FontSpacing;
//                            endposition = x + printlength;
//                        }

//                        if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
//                        {
//                            if (usetextoutline)
//                            {
//                                SKColor oldcolor = textPaint.Color;
//                                textPaint.Color = revertblackandwhite ? SKColors.White : SKColors.Black;
//                                textPaint.StrokeWidth = textPaint.TextSize / 10;
//                                textPaint.Style = SKPaintStyle.Stroke;
//                                textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
//                                textPaint.Color = oldcolor;
//                                textPaint.Style = SKPaintStyle.Fill;
//                                textPaint.StrokeWidth = 0;
//                            }
//                            textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
//                        }

//                        if (new_nhcolor != (int)NhColor.NO_COLOR)
//                            textPaint.Color = orig_color;

//                        isfirstprintonrow = false;
//                        char_idx += charidx_len;
//                        x += printlength;
//                    }
//                    if (idx < textsplit.Length - 1)
//                        endposition += spacelength;
//                }

//                x = endposition;
                //idx++;
            }
        }

        private float _interlockedMenuScrollOffset = 0;
        private float InterlockedMenuScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedMenuScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMenuScrollOffset, value); } }
        private readonly object _menuScrollLock = new object();
        private float _menuScrollOffset = 0;
        private float _menuScrollSpeed = 0; /* pixels per second */
        private bool _menuScrollSpeedRecordOn = false;
        private DateTime _menuScrollSpeedStamp;
        List<TouchSpeedRecord> _menuScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _menuScrollSpeedOn = false;
        private DateTime _menuScrollSpeedReleaseStamp;

        private ConcurrentDictionary<long, TouchEntry> MenuTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedMenuSender = null;
        private SKTouchEventArgs _savedMenuEventArgs = null;
        private DateTime _savedMenuTimeStamp;
        private bool _menuTouchMoved = false;
        private bool _menuPreviousReleaseClick = false;
        private int _menuPreviousReleaseClickIndex = -1;
        private DateTime _savedPreviousMenuReleaseTimeStamp;
        private void MenuCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            if (MenuDrawOnlyClear)
                return;
            if (MenuEquipmentSideShown)
            {
                try
                {
                    HandleEquipmentTouch(sender, e);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
                return;
            }
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}
            //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalMenuHeight);
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;

            bool rectLockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref rectLockTaken);
                if (rectLockTaken)
                {
                    _uiLocalMenuDashboardPanelToggleRect = _uiMenuDashboardPanelToggleRect;
                    _uiLocalMenuDashboardLogToggleRect = _uiMenuDashboardLogToggleRect;
                }
            }
            finally
            {
                if (rectLockTaken)
                    Monitor.Exit(_uiRectLock);
            }

            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    break;
                case SKTouchAction.Pressed:
                    _savedMenuSender = null;
                    _savedMenuEventArgs = null;
                    _savedMenuTimeStamp = DateTime.Now;
                    _touchWithinMenuDashboardToggle = false;
                    _touchWithinMenuDashboardLogToggle = false;

                    /* The panel overlays the menu list, so its toggles are tested
                       before the highlight; an undrawn toggle has an empty rect */
                    if (_uiLocalMenuDashboardPanelToggleRect.Contains(e.Location))
                    {
                        _touchWithinMenuDashboardToggle = true;
                        e.Handled = true;
                        break;
                    }
                    if (_uiLocalMenuDashboardLogToggleRect.Contains(e.Location))
                    {
                        _touchWithinMenuDashboardLogToggle = true;
                        e.Handled = true;
                        break;
                    }

                    if (MenuTouchDictionary.ContainsKey(e.Id))
                        MenuTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                    else
                        MenuTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                    lock(_menuScrollLock)
                    {
                        _menuScrollSpeed = 0;
                        _menuScrollSpeedOn = false;
                        _menuScrollSpeedRecordOn = false;
                        _menuScrollSpeedRecords.Clear();
                    }

                    if (MenuTouchDictionary.Count > 1)
                    {
                        GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": Err, Count=" + MenuTouchDictionary.Count);
                        _menuTouchMoved = true;
                        _menuPreviousReleaseClick = false;
                        _menuPreviousReleaseClickIndex = -1;
                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                    }
                    else
                    {
                        _savedMenuSender = sender;
                        _savedMenuEventArgs = e;

                        GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": HighlightMenuItems");
                        HighlightMenuItems(e.Location, screenLogging);

                        if (MenuCanvas.AllowLongTap)
                        {
#if GNH_MAUI
                            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                            timer.Interval = TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold);
                            timer.IsRepeating = false;
                            timer.Tick += (s, e) => { DoLongMenuTap(); };
                            timer.Start();
#else
                            Device.StartTimer(TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold), () =>
                            {
                                DoLongMenuTap();
                                return false;
                            });
#endif
                        }
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    if (_touchWithinMenuDashboardToggle || _touchWithinMenuDashboardLogToggle)
                    {
                        e.Handled = true;
                        break;
                    }
                    {
                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            SKPoint anchor = entry.Location;

                            float diffX = e.Location.X - anchor.X;
                            float diffY = e.Location.Y - anchor.Y;
                            if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                break;
                            float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                            if (MenuTouchDictionary.Count == 1)
                            {
                                /* Just one finger => Scroll the menu */
                                if (diffX != 0 || diffY != 0)
                                {
                                    HighlightMenuItems(e.Location, screenLogging);

                                    DateTime now = DateTime.Now;
                                    /* Do not scroll within button press time threshold, unless large move */
                                    long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": ScrollMenu, diffX=" + diffX + ", diffY=" + diffY + ", dist=" + dist + ", msecs=" + millisecs_elapsed);
                                    if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        lock (_menuScrollLock)
                                        {
                                            float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                            float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                            float adj_factor = 1.0f;
                                            if (_menuScrollOffset > 0)
                                                adj_factor = _menuScrollOffset >= stretchLimit ? 0 : (1 - ((_menuScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                            else if (_menuScrollOffset < bottomScrollLimit)
                                                adj_factor = _menuScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_menuScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));
                                            
                                            float adj_diffY = diffY * adj_factor;
                                            _menuScrollOffset += adj_diffY;
                                            
                                            if (_menuScrollOffset > stretchLimit)
                                                _menuScrollOffset = stretchLimit;
                                            else if (_menuScrollOffset < bottomScrollLimit - stretchLimit)
                                                _menuScrollOffset = bottomScrollLimit - stretchLimit;
                                            else
                                            {
                                                /* Calculate duration since last touch move */
                                                float duration = 0;
                                                if (!_menuScrollSpeedRecordOn)
                                                {
                                                    duration = (float)millisecs_elapsed / 1000f;
                                                    _menuScrollSpeedRecordOn = true;
                                                }
                                                else
                                                {
                                                    duration = ((float)(now.Ticks - _menuScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                }
                                                _menuScrollSpeedStamp = now;

                                                /* Discard speed records to the opposite direction */
                                                if (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    int prevsgn = Math.Sign(_menuScrollSpeedRecords[0].Distance);
                                                    if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                        _menuScrollSpeedRecords.Clear();
                                                }

                                                /* Add a new speed record */
                                                _menuScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                /* Discard too old records */
                                                while (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    long lastrecord_ms = (now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                        _menuScrollSpeedRecords.RemoveAt(_menuScrollSpeedRecords.Count - 1);
                                                    else
                                                        break;
                                                }

                                                /* Sum up the distances and durations of current records to get an average */
                                                float totaldistance = 0;
                                                float totalsecs = 0;
                                                foreach (TouchSpeedRecord r in _menuScrollSpeedRecords)
                                                {
                                                    totaldistance += r.Distance;
                                                    totalsecs += r.Duration;
                                                }
                                                _menuScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                _menuScrollSpeedOn = false;
                                            }
                                            InterlockedMenuScrollOffset = _menuScrollOffset;
                                        }
                                        MenuTouchDictionary[e.Id].Location = e.Location;
                                        MenuTouchDictionary[e.Id].UpdateTime = DateTime.Now;
                                        if (dist > GHConstants.MoveDistanceThreshold)
                                        {  /* Cancel any press, if long move */
                                            GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": CancelPress" + ", dist=" + dist);
                                            _menuTouchMoved = true;
                                            _savedMenuTimeStamp = DateTime.Now;
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                    }
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Released:
                    {
                        if (_touchWithinMenuDashboardToggle || _touchWithinMenuDashboardLogToggle)
                        {
                            if (!_performanceSuiteMode)
                            {
                                if (_touchWithinMenuDashboardToggle)
                                {
                                    MenuDashboardCollapsed = !MenuDashboardCollapsed;
                                    Preferences.Set("MenuDashboardCollapsed", MenuDashboardCollapsed);
                                }
                                else
                                {
                                    MenuDashboardLogCollapsed = !MenuDashboardLogCollapsed;
                                    Preferences.Set("MenuDashboardLogCollapsed", MenuDashboardLogCollapsed);
                                }
                            }
                            _touchWithinMenuDashboardToggle = false;
                            _touchWithinMenuDashboardLogToggle = false;
                            e.Handled = true;
                            break;
                        }

                        _savedMenuSender = null;
                        _savedMenuEventArgs = null;
                        _savedMenuTimeStamp = DateTime.Now;

                        ClearHighlightMenuItems();

                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        { 
                            long nowTicks = _savedMenuTimeStamp.Ticks;
                            long elapsedms = (nowTicks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                            SelectionMode selectionHow = MenuCanvas.SelectionHow;
                            GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": CancelPress" + ", elapsedms=" + elapsedms + ", moved=" + _menuTouchMoved + ", how=" + selectionHow);
                            if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_menuTouchMoved && selectionHow != SelectionMode.None)
                            {
                                if (e.MouseButton == SKMouseButton.Right)
                                {
                                    if(MenuCanvas.AllowLongTap)
                                        MenuCanvas_LongTap(sender, e);
                                }
                                else
                                {
                                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": MenuCanvas_NormalClickRelease");
                                    MenuClickResult clickRes = MenuCanvas_NormalClickRelease(sender, e, false);
                                    if (GHApp.OkOnDoubleClick && selectionHow == SelectionMode.Single && e.MouseButton == SKMouseButton.Left)
                                    {
                                        long timeSincePreviousReleaseInMs = (nowTicks - _savedPreviousMenuReleaseTimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (!clickRes.OkClicked && MenuOKButton.IsEnabled && _menuPreviousReleaseClick &&
                                            clickRes.MenuItemClickIndex >= 0 && clickRes.MenuItemClickIndex == _menuPreviousReleaseClickIndex &&
                                            clickRes.ItemIdentifier != 0 &&
                                            timeSincePreviousReleaseInMs <= GHConstants.DoubleClickTimeThreshold)
                                        {
                                            MenuCanvas.InvalidateSurface();
                                            PressMenuOKButton();
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                        else
                                        {
                                            _menuPreviousReleaseClick = true;
                                            _menuPreviousReleaseClickIndex = clickRes.MenuItemClickIndex;
                                            _savedPreviousMenuReleaseTimeStamp = _savedMenuTimeStamp;
                                        }
                                    }
                                }
                            }
                            if (MenuTouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                MenuTouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                MenuTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (MenuTouchDictionary.Count == 0)
                            {
                                lock(_menuScrollLock)
                                {
                                    long lastrecord_ms = 0;
                                    if(_menuScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (_menuScrollOffset > 0 || _menuScrollOffset < bottomScrollLimit)
                                    {
                                        if(lastrecord_ms > GHConstants.ScrollRecordThreshold
                                            || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                            _menuScrollSpeed = 0;

                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else if(lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    else if (Math.Abs(_menuScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                    {
                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    _menuScrollSpeedRecordOn = false;
                                    _menuScrollSpeedRecords.Clear();
                                }
                                _menuTouchMoved = false;
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Cancelled:
                    /* A cancel is reported for one pointer only; it ends the whole gesture */
                    ResetMenuCanvasTouchState();

                    ClearHighlightMenuItems();

                    lock (_menuScrollLock)
                    {
                        if (_menuScrollOffset > 0 || _menuScrollOffset < bottomScrollLimit)
                        {
                            long lastrecord_ms = 0;
                            if (_menuScrollSpeedRecords.Count > 0)
                            {
                                lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                            }

                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                _menuScrollSpeed = 0;

                            _menuScrollSpeedOn = true;
                            _menuScrollSpeedReleaseStamp = DateTime.Now;
                        }
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    ClearHighlightMenuItems();
                    break;
                case SKTouchAction.WheelChanged:
                    break;
                default:
                    break;
            }
        }


        private float _interlockedEquipmentMenuScrollOffset = 0;
        private float InterlockedEquipmentMenuScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedEquipmentMenuScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedEquipmentMenuScrollOffset, value); } }
        private float _menuEquipmentScrollOffset = 0;
        private SKRect _touchSwapButtonRect = new SKRect();

        private void HandleEquipmentTouch(object sender, SKTouchEventArgs e)
        {
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_swapButtonRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _touchSwapButtonRect = _swapButtonRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_swapButtonRectLock);
            }
            lockTaken = false;

            try
            {
                Monitor.TryEnter(_equipmentRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _equipmentDrawBounds.CopyTo(_equipmentTouchDrawBounds, 0);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_equipmentRectLock);
            }
            lockTaken = false;

            float bottomScrollLimit = Math.Min(0, canvasheight - TotalEquipmentMenuHeight);
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    break;
                case SKTouchAction.Pressed:
                    _savedMenuSender = null;
                    _savedMenuEventArgs = null;
                    _savedMenuTimeStamp = DateTime.Now;

                    if (MenuTouchDictionary.ContainsKey(e.Id))
                        MenuTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                    else
                        MenuTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                    if (MenuTouchDictionary.Count > 1)
                    {
                        _menuTouchMoved = true;
                        _menuPreviousReleaseClick = false;
                        _menuPreviousReleaseClickIndex = -1;
                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                    }
                    else
                    {
                        _savedMenuSender = sender;
                        _savedMenuEventArgs = e;
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    {
                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            SKPoint anchor = entry.Location;

                            float diffX = e.Location.X - anchor.X;
                            float diffY = e.Location.Y - anchor.Y;
                            if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                break;
                            float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                            if (MenuTouchDictionary.Count == 1)
                            {
                                /* Just one finger => Scroll the menu */
                                if (diffX != 0 || diffY != 0)
                                {
                                    DateTime now = DateTime.Now;
                                    /* Do not scroll within button press time threshold, unless large move */
                                    long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        lock (_menuScrollLock)
                                        {
                                            float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                            float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                            float adj_factor = 1.0f;
                                            if (_menuEquipmentScrollOffset > 0)
                                                adj_factor = _menuEquipmentScrollOffset >= stretchLimit ? 0 : (1 - ((_menuEquipmentScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                            else if (_menuEquipmentScrollOffset < bottomScrollLimit)
                                                adj_factor = _menuEquipmentScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_menuEquipmentScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));

                                            float adj_diffY = diffY * adj_factor;
                                            _menuEquipmentScrollOffset += adj_diffY;

                                            if (_menuEquipmentScrollOffset > stretchLimit)
                                                _menuEquipmentScrollOffset = stretchLimit;
                                            else if (_menuEquipmentScrollOffset < bottomScrollLimit - stretchLimit)
                                                _menuEquipmentScrollOffset = bottomScrollLimit - stretchLimit;
                                            else
                                            {
                                                /* Calculate duration since last touch move */
                                                float duration = 0;
                                                if (!_menuScrollSpeedRecordOn)
                                                {
                                                    duration = (float)millisecs_elapsed / 1000f;
                                                    _menuScrollSpeedRecordOn = true;
                                                }
                                                else
                                                {
                                                    duration = ((float)(now.Ticks - _menuScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                }
                                                _menuScrollSpeedStamp = now;

                                                /* Discard speed records to the opposite direction */
                                                if (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    int prevsgn = Math.Sign(_menuScrollSpeedRecords[0].Distance);
                                                    if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                        _menuScrollSpeedRecords.Clear();
                                                }

                                                /* Add a new speed record */
                                                _menuScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                /* Discard too old records */
                                                while (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    long lastrecord_ms = (now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                        _menuScrollSpeedRecords.RemoveAt(_menuScrollSpeedRecords.Count - 1);
                                                    else
                                                        break;
                                                }

                                                /* Sum up the distances and durations of current records to get an average */
                                                float totaldistance = 0;
                                                float totalsecs = 0;
                                                foreach (TouchSpeedRecord r in _menuScrollSpeedRecords)
                                                {
                                                    totaldistance += r.Distance;
                                                    totalsecs += r.Duration;
                                                }
                                                _menuScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                _menuScrollSpeedOn = false;
                                            }
                                            InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                                        }
                                        MenuTouchDictionary[e.Id].Location = e.Location;
                                        MenuTouchDictionary[e.Id].UpdateTime = DateTime.Now;
                                        if (dist > GHConstants.MoveDistanceThreshold)
                                        {  /* Cancel any press, if long move */
                                            _menuTouchMoved = true;
                                            _savedMenuTimeStamp = DateTime.Now;
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                    }
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Released:
                    {
                        _savedMenuSender = null;
                        _savedMenuEventArgs = null;
                        _savedMenuTimeStamp = DateTime.Now;

                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            long nowTicks = _savedMenuTimeStamp.Ticks;
                            long elapsedms = (nowTicks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                            SelectionMode selectionHow = MenuCanvas.SelectionHow;
                            if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_menuTouchMoved && selectionHow != SelectionMode.None)
                            {
                                //if (e.MouseButton == SKMouseButton.Right)
                                //{
                                //    if (MenuCanvas.AllowLongTap)
                                //        MenuCanvas_LongTap(sender, e);
                                //}
                                //else
                                {
                                    MenuClickResult clickRes = MenuCanvas_EquipmentClickRelease(sender, e, false, screenLogging);
                                    if (clickRes.MenuItemClickIndex == -2 && MenuCancelButton.IsEnabled)
                                    {
                                        MenuCanvas.InvalidateSurface();
                                        RequestSwapWeaponAndCloseMenu();
                                        _menuPreviousReleaseClick = false;
                                        _menuPreviousReleaseClickIndex = -1;
                                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                    }
                                    else if(GHApp.OkOnDoubleClick && selectionHow == SelectionMode.Single && e.MouseButton == SKMouseButton.Left)
                                    {
                                        long timeSincePreviousReleaseInMs = (nowTicks - _savedPreviousMenuReleaseTimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (!clickRes.OkClicked && MenuOKButton.IsEnabled && _menuPreviousReleaseClick &&
                                            clickRes.MenuItemClickIndex >= 0 && clickRes.MenuItemClickIndex == _menuPreviousReleaseClickIndex &&
                                            clickRes.ItemIdentifier != 0 &&
                                            timeSincePreviousReleaseInMs <= GHConstants.DoubleClickTimeThreshold)
                                        {
                                            MenuCanvas.InvalidateSurface();
                                            PressMenuOKButton();
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                        else
                                        {
                                            _menuPreviousReleaseClick = true;
                                            _menuPreviousReleaseClickIndex = clickRes.MenuItemClickIndex;
                                            _savedPreviousMenuReleaseTimeStamp = _savedMenuTimeStamp;
                                        }
                                    }
                                }
                            }
                            if (MenuTouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                MenuTouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                MenuTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (MenuTouchDictionary.Count == 0)
                            {
                                _menuTouchMoved = false;
                                lock (_menuScrollLock)
                                {
                                    long lastrecord_ms = 0;
                                    if (_menuScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (_menuEquipmentScrollOffset > 0 || _menuEquipmentScrollOffset < bottomScrollLimit)
                                    {
                                        if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                            || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                            _menuScrollSpeed = 0;

                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    else if (Math.Abs(_menuScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                    {
                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    _menuScrollSpeedRecordOn = false;
                                    _menuScrollSpeedRecords.Clear();
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Cancelled:
                    /* A cancel is reported for one pointer only; it ends the whole gesture */
                    ResetMenuCanvasTouchState();

                    lock (_menuScrollLock)
                    {
                        if (_menuEquipmentScrollOffset > 0 || _menuEquipmentScrollOffset < bottomScrollLimit)
                        {
                            long lastrecord_ms = 0;
                            if (_menuScrollSpeedRecords.Count > 0)
                            {
                                lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                            }

                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                _menuScrollSpeed = 0;

                            _menuScrollSpeedOn = true;
                            _menuScrollSpeedReleaseStamp = DateTime.Now;
                        }
                    }
                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    break;
                case SKTouchAction.WheelChanged:
                    break;
                default:
                    break;
            }

        }

        private void DoLongMenuTap()
        {
            if (_savedMenuSender == null || _savedMenuEventArgs == null)
                return;
            DateTime curtime = DateTime.Now;
            if (curtime - _savedMenuTimeStamp < TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold * 0.8))
                return; /* Changed touch position */

            /* Callers are a dispatcher timer tick and the UI thread */
            MenuCanvas_LongTap(_savedMenuSender, _savedMenuEventArgs);
        }

        private GHMenuItem _countMenuItem = null;
        List<GHNumberPickItem> _countPickList = new List<GHNumberPickItem>();
        private void MenuCanvas_LongTap(object sender, SKTouchEventArgs e)
        {
            int selectedidx = -1;
            var menuItems = MenuCanvas.MenuItems;
            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return;

                GHApp.MaybeWriteScreenLog("MenuTouch: LongTap: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                /* A long tap on a stash icon toggles it, as a tap does */
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return;
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        return;
                    //if (e.Location.Y >= menuItems[idx].DrawBounds.Top && e.Location.Y <= menuItems[idx].DrawBounds.Bottom)
                    if (e.Location.Y >= localDrawBounds.DrawBoundList[idx].DrawBounds.Top && e.Location.Y <= localDrawBounds.DrawBoundList[idx].DrawBounds.Bottom)
                    {
                        selectedidx = idx;
                        break;
                    }
                }

                if (selectedidx < 0)
                    return;
            }

            OpenMenuItemCountOrSpecial(selectedidx, sender, e);
        }

        /* Long tap and gamepad action on a row: the count dialog when MaxCount > 1, else the special click if the menu
           has one; returns true if either happened */
        private bool OpenMenuItemCountOrSpecial(int idx)
        {
            return OpenMenuItemCountOrSpecial(idx, null, null);
        }

        /* With touch arguments, clicks go through the touch location and the touch release is suppressed; without
           them, clicks go by index and the count entry is not focused */
        private bool OpenMenuItemCountOrSpecial(int selectedidx, object sender, SKTouchEventArgs e)
        {
            bool menuItemSelected = false;
            int menuItemMaxCount = 0;
            string menuItemMainText = "";
            var menuItems = MenuCanvas.MenuItems;
            SelectionMode selectionHow = MenuCanvas.SelectionHow;
            bool isTouch = e != null;
            if (menuItems == null || selectedidx < 0 || selectedidx >= menuItems.Count)
                return false;

            if (selectionHow == SelectionMode.None)
                return false;

            if (menuItems[selectedidx].Identifier == 0)
                return false;

            menuItemMaxCount = menuItems[selectedidx].MaxCount;
            /* A long-tap-only row takes no count, since a count is a plain selection */
            if (menuItemMaxCount <= 1 || menuItems[selectedidx].IsLongTapOnly)
            {
                if (!MenuCanvas.SpecialClickOnLongTap)
                    return false;

                if (isTouch)
                    MenuCanvas_NormalClickRelease(sender, e, true);
                else
                    ClickMenuItemAndAcceptIfDone(selectedidx, true);
                return true;
            }

            _countMenuItem = menuItems[selectedidx];
            menuItemSelected = menuItems[selectedidx].Selected;
            menuItemMainText = menuItems[selectedidx].MainText;

            if (isTouch)
            {
                /* No further action upon release */
                _menuTouchMoved = true;
                _menuPreviousReleaseClick = false;
                _menuPreviousReleaseClickIndex = -1;
                _savedPreviousMenuReleaseTimeStamp = new DateTime();
            }

            if ((selectionHow == SelectionMode.Multiple && !menuItemSelected)
                || (selectionHow == SelectionMode.Single && selectedidx != MenuCanvas.SelectionIndex))
            {
                /* Normal click selection first */
                if (isTouch)
                    MenuCanvas_NormalClickRelease(sender, e, false);
                else
                    ClickMenuItemAndAcceptIfDone(selectedidx, false);
            }

            BumpGamepadDialogSerial();
            if (_countMenuItem.MaxCount > 100)
            {
                MenuCountWidthGrid.VerticalOptions = LayoutOptions.Start;
                MenuCountWidthGrid.Margin = new Thickness(0, 50, 0, 0);
                CountPicker.IsVisible = false;
                MenuCountEntry.IsVisible = true;
                MenuCountEntry.IsEnabled = true;
                if (_countMenuItem.Count == -1)
                    MenuCountEntry.Text = _countMenuItem.MaxCount.ToString();
                else
                    MenuCountEntry.Text = _countMenuItem.Count.ToString();
            }
            else
            {
                MenuCountWidthGrid.VerticalOptions = LayoutOptions.Center;
                MenuCountWidthGrid.Margin = new Thickness(0, 0, 0, 0);
                CountPicker.IsVisible = true;
                MenuCountEntry.IsVisible = false;
                MenuCountEntry.IsEnabled = false;
                _countPickList.Clear();
                _countPickList.Add(new GHNumberPickItem(-1, "All"));
                int countselindex = -1;
                if (_countMenuItem.Count == -1)
                    countselindex = 0;
                for (int i = 0; i <= menuItemMaxCount; i++)
                {
                    _countPickList.Add(new GHNumberPickItem(i));
                    if (_countMenuItem.Count == i)
                        countselindex = i + 1;
                }
                CountPicker.ItemsSource = _countPickList;
                CountPicker.ItemDisplayBinding = new Binding("Name");
                CountPicker.SelectedIndex = countselindex;
            }

            MenuCountCaption.Text = (MenuCountEntry.IsVisible ? "Type" : "Select") + " Count for " + menuItemMainText;
            MenuCountOkButton.IsEnabled = true;
            MenuCountCancelButton.IsEnabled = true;
            MenuCountGrid.IsVisible = true;
            if(MenuCountEntry.IsVisible && isTouch)
            {
                if(GHApp.AutoFocusOnEntry)
                    MenuCountEntry.Focus();
            }
            return true;
        }

        /* A click on a row by index, accepting the menu when the click completes it, as a tap does */
        private bool ClickMenuItemAndAcceptIfDone(int idx, bool isLongTap)
        {
            bool okClicked = ClickMenuItem(idx, isLongTap) && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return okClicked;
        }

        /* Selects the row as its accelerator key does, then accepts the menu when the selection completes it or the
           menu is single-select; returns true if OK was pressed */
        private bool ActivateMenuItem(int idx, bool isLongTap)
        {
            /* A key or a tap of A does nothing on a long-tap-only row */
            var menuItems = MenuCanvas.MenuItems;
            if (!isLongTap && menuItems != null && idx >= 0 && idx < menuItems.Count && menuItems[idx].IsLongTapOnly)
            {
                _menuCountNumber = -1;
                return false;
            }
            bool doclickok = ClickMenuItem(idx, isLongTap);
            _menuCountNumber = -1;
            if (MenuOKButton.IsEnabled)
            {
                if (doclickok)
                {
                    MenuCanvas.InvalidateSurface();
                    PressMenuOKButton();
                    return true;
                }
                else
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Single)
                    {
                        PressMenuOKButton();
                        return true;
                    }
                }
            }
            return false;
        }

        private void ClearHighlightMenuItems()
        {
            if (!MenuCanvas.AllowHighlight)
                return;
            //lock (MenuCanvas.MenuItemLock)
            {
                var menuItems = MenuCanvas.MenuItems;
                if (menuItems == null)
                    return;

                for (int idx = 0; idx < menuItems.Count; idx++)
                {
                    menuItems[idx].Highlighted = false;
                }
            }
        }

        private void HighlightMenuItems(SKPoint p, bool screenLogging = false)
        {
            if (!MenuCanvas.AllowHighlight)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;

            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return;
                SelectionMode selectionHow = MenuCanvas.SelectionHow;
                bool clickOKOnSelection = MenuCanvas.ClickOKOnSelection;
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: HighlightMenuItems: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    menuItems[idx].Highlighted = false;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(p))
                    {
                        GHMenuItem mi = menuItems[idx];
                        if (mi.IsTapSelectable && (mi.IsAutoClickOk || clickOKOnSelection))
                        {
                            if (selectionHow == SelectionMode.Multiple)
                            {
                                if(!mi.Selected)
                                    mi.Highlighted = true;
                            }
                            else if (selectionHow == SelectionMode.Single)
                            {
                                mi.Highlighted = true;
                            }
                        }
                        break;
                    }
                }
            }
        }

        private MenuClickResult MenuCanvas_NormalClickRelease(object sender, SKTouchEventArgs e, bool isLongTap)
        {
            bool doclickok = false;
            bool okClicked = false;
            int clickIdx = -1;
            long identifier = 0;
            var menuItems = MenuCanvas.MenuItems;
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            if (menuItems == null)
            {
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: menuItems null");
                return new MenuClickResult(okClicked, clickIdx, identifier);
            }

            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                {
                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: localDrawBounds null");
                    return new MenuClickResult(okClicked, clickIdx, identifier);
                }
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: NormalClickRelease: first=" + localDrawBounds.FirstDrawnMenuItemIdx +", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return new MenuClickResult(false, -1, 0);
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(e.Location))
                    {
                        clickIdx = idx;
                        identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                        doclickok = ClickMenuItem(idx, isLongTap);
                        break;
                    }
                }
            }

            /* The next gamepad press continues from the tapped row */
            if (clickIdx >= 0)
                SetMenuGamepadFocusFromTap(clickIdx);

            okClicked = doclickok && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return new MenuClickResult(okClicked, clickIdx, identifier);
        }

        private MenuClickResult MenuCanvas_EquipmentClickRelease(object sender, SKTouchEventArgs e, bool isLongTap, bool screenLogging = false)
        {
            bool doclickok = false;
            bool okClicked = false;
            int clickIdx = -1;
            long identifier = 0;
            if (_swapButtonRect.Contains(e.Location))
            {
                clickIdx = -2;
                return new MenuClickResult(okClicked, clickIdx, identifier);
            }
            for (int idx = 0; idx < _equipmentSlots.Length; idx++)
            {
                if (_equipmentTouchDrawBounds[idx].Contains(e.Location))
                {
                    EquipmentSlotActive = _equipmentSlots[idx];
                    break;
                }
            }
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return new MenuClickResult(okClicked, clickIdx, identifier);
            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return new MenuClickResult(okClicked, clickIdx, identifier);
                //int sidx = SelectedEquipmentIndex;
                bool foundItem = false;
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: EquipmentClickRelease: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return new MenuClickResult(false, -1, 0);
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(e.Location))
                    {
                        clickIdx = idx;
                        identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                        doclickok = ClickMenuItem(idx, isLongTap);
                        foundItem = true;
                        break;
                    }
                }
                if (!foundItem)
                {
                    for (int idx = 0; idx < menuItems.Count; idx++)
                    {
                        if (localDrawBounds.DrawBoundList[idx].EquipmentDrawBounds.Contains(e.Location))
                        {
                            clickIdx = idx;
                            identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                            doclickok = ClickMenuItem(idx, isLongTap);
                            break;
                        }
                    }
                }
            }

            okClicked = doclickok && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return new MenuClickResult(okClicked, clickIdx, identifier);
        }

        /* The index of the drawn row whose stash icon contains location, or -1; call under _menuUIDrawBoundsLock */
        private int FindMenuStashIconAt(DrawBoundInfos localDrawBounds, IList<GHMenuItem> menuItems, SKPoint location)
        {
            if (!MenuShowsStashToggles || MenuEquipmentSideShown || localDrawBounds == null || localDrawBounds.DrawBoundList == null || menuItems == null)
                return -1;
            for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
            {
                if (idx >= menuItems.Count || idx >= localDrawBounds.DrawBoundList.Length)
                    break;
                if (localDrawBounds.DrawBoundList[idx].StashDrawBounds.Contains(location))
                    return idx;
            }
            return -1;
        }

        /* A row's stash icon: turns a lit mark off and leaves the row selected, or marks the row and selects it */
        private void ToggleMenuItemStash(int menuItemIdx)
        {
            if (PlayingReplay || !MenuShowsStashToggles)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null || menuItemIdx < 0 || menuItemIdx >= menuItems.Count)
                return;
            GHMenuItem mi = menuItems[menuItemIdx];
            if (!mi.IsTapSelectable)
                return;
            if (mi.Selected && mi.IsStashMarked)
            {
                mi.IsStashMarked = false;
            }
            else
            {
                mi.IsStashMarked = true;
                if (!mi.Selected)
                {
                    mi.Selected = true;
                    mi.Count = -1;
                }
                if (!MenuOKButton.IsEnabled)
                    MenuOKButton.IsEnabled = true;
            }
            _menuCountNumber = -1;
            MenuCanvas.InvalidateSurface();
        }

        /* Toggles the stash mark of the first stash row whose menu letter is accelerator */
        private void ToggleMenuItemStashByAccelerator(char accelerator)
        {
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;
            for (int idx = 0; idx < menuItems.Count; idx++)
            {
                if (menuItems[idx].Accelerator == accelerator && menuItems[idx].IsTapSelectable)
                {
                    ToggleMenuItemStash(idx);
                    return;
                }
            }
        }

        /* Toggles the stash mark of the first stash row whose menu letter is not a letter, such as gold's $; false if there is none */
        private bool ToggleMenuItemStashOfFirstSymbolRow()
        {
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return false;
            for (int idx = 0; idx < menuItems.Count; idx++)
            {
                char accel = menuItems[idx].Accelerator;
                if (menuItems[idx].IsTapSelectable && accel != '\0'
                    && !((accel >= 'a' && accel <= 'z') || (accel >= 'A' && accel <= 'Z')))
                {
                    ToggleMenuItemStash(idx);
                    return true;
                }
            }
            return false;
        }

        /* Stash all: every row selected and marked, or every row unselected with its mark at the menu's default */
        private void ToggleMenuStashAll()
        {
            if (PlayingReplay || !MenuShowsStashToggles)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;
            bool turnOn = !_unstashAllOnTap;
            bool markDefault = MenuStashMarkDefault;
            foreach (GHMenuItem o in menuItems)
            {
                if (!o.IsTapSelectable)
                    continue;
                if (turnOn)
                {
                    if (!o.Selected)
                    {
                        o.Selected = true;
                        o.Count = -1;
                    }
                    o.IsStashMarked = true;
                }
                else
                {
                    o.Selected = false;
                    o.Count = 0;
                    o.IsStashMarked = markDefault;
                }
            }
            _unstashAllOnTap = turnOn;
            _unselectOnTap = turnOn;
            _menuCountNumber = -1;
            MenuCanvas.InvalidateSurface();
        }

        private void MenuStashAllButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                ToggleMenuStashAll();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private bool ClickMenuItem(int menuItemIdx, bool isLongTap)
        {
            bool doclickok = false;
            //lock (MenuCanvas.MenuItemLock)
            {
                var menuItems = MenuCanvas.MenuItems;
                if (menuItems == null)
                {
                    _menuCountNumber = -1;
                    return false;
                }

                if (menuItemIdx < 0 || menuItemIdx >= menuItems.Count)
                    return false;

                GHMenuItem mi = menuItems[menuItemIdx];
                if (isLongTap ? mi.Identifier == 0 : !mi.IsTapSelectable)
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (mi.Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0)
                    {
                        foreach (GHMenuItem o in menuItems)
                        {
                            if (o.GroupAccelerator == mi.HeadingGroupAccelerator && !o.IsLongTapOnly)
                            {
                                if (!mi.HeadingUnselectGroup)
                                {
                                    o.Selected = true;
                                    o.Count = -1;
                                }
                                else
                                {
                                    o.Selected = false;
                                    o.Count = 0;
                                }
                                o.IsStashMarked = MenuStashMarkDefault;
                            }
                        }
                        mi.HeadingUnselectGroup = !mi.HeadingUnselectGroup;
                    }
                }
                else
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
                    {
                        mi.Selected = !mi.Selected;
                        mi.IsStashMarked = MenuStashMarkDefault;
                        if (mi.Selected)
                        {
                            mi.Count = _menuCountNumber > 0 && _menuCountNumber < mi.MaxCount ? _menuCountNumber : -1;
                            if (mi.IsAutoClickOk)
                                doclickok = true;
                        }
                        else
                            mi.Count = 0;
                    }
                    else
                    {
                        int selectionIndex = MenuCanvas.SelectionIndex;
                        if (selectionIndex >= 0 && selectionIndex < menuItems.Count && mi != menuItems[selectionIndex])
                            menuItems[selectionIndex].Count = 0;

                        int oldselidx = selectionIndex;
                        MenuCanvas.SelectionIndex = menuItemIdx;
                        if (mi.Count == 0)
                            mi.Count = _menuCountNumber > 0 && _menuCountNumber < mi.MaxCount ? _menuCountNumber : isLongTap ? -2 : -1;
                        else if (isLongTap)
                            mi.Count = -2;

                        /* Else keep the current selection number */
                        if (!MenuOKButton.IsEnabled)
                            MenuOKButton.IsEnabled = true;

                        if (mi.IsAutoClickOk || MenuCanvas.ClickOKOnSelection || isLongTap)
                            doclickok = true;
                    }
                }
            }

            _menuCountNumber = -1;
            return doclickok;
        }

        private void MenuCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            ScrollMenu(e.MouseWheelDelta);
        }

        private void ScrollMenu(int delta)
        {
            if (delta != 0)
            {
                //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedMenuCanvasLock)
                {
                    canvasheight = _savedMenuCanvasHeight;
                }
                ScrollMenuByPixels((canvasheight * delta) / (10 * 120));
            }
        }

        /* Scrolls the menu by dy canvas pixels, positive towards the top, and stops any fling */
        private void ScrollMenuByPixels(float dy)
        {
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            bool isEquipment = MenuEquipmentSideShown;
            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
            float scrollAmount = dy;
            lock (_menuScrollLock)
            {
                if (isEquipment)
                {
                    _menuEquipmentScrollOffset += scrollAmount;
                    if (_menuEquipmentScrollOffset < bottomScrollLimit)
                        _menuEquipmentScrollOffset = bottomScrollLimit;
                    if (_menuEquipmentScrollOffset > 0)
                        _menuEquipmentScrollOffset = 0;
                    InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                }
                else
                {
                    _menuScrollOffset += scrollAmount;
                    if (_menuScrollOffset < bottomScrollLimit)
                        _menuScrollOffset = bottomScrollLimit;
                    if (_menuScrollOffset > 0)
                        _menuScrollOffset = 0;
                    InterlockedMenuScrollOffset = _menuScrollOffset;
                }

                _menuScrollSpeedOn = false;
                _menuScrollSpeed = 0;
                _menuScrollSpeedRecordOn = false;
                _menuScrollSpeedRecords.Clear();
            }
        }

        private bool IsTextWindowAtBottomScrollLimit()
        {
            //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
            lock (_textScrollLock)
            {
                return Math.Abs(_textScrollOffset - bottomScrollLimit) < canvasheight * 0.005f; //_textScrollOffset == bottomScrollLimit
            }
        }

        private bool IsMenuAtBottomScrollLimit()
        {
            //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            bool isEquipment = MenuEquipmentSideShown;
            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
            lock (_menuScrollLock)
            {
                return Math.Abs((isEquipment ? _menuEquipmentScrollOffset : _menuScrollOffset) - bottomScrollLimit) < canvasheight * 0.005f; //_menuScrollOffset == bottomScrollLimit;
            }
        }

#pragma warning disable 414
        private readonly object _menuHoverLock = new object();
        private bool _menuIsHovering = false;
        private SKPoint _menuHoverPoint = new SKPoint();

        private void MenuCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            if (MenuDrawOnlyClear)
                return;
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}

            lock(_menuHoverLock)
            {
                _menuHoverPoint = e.Location;
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _menuIsHovering = true;
                        break;
                    case SKTouchAction.Cancelled:
                    case SKTouchAction.Exited:
                        _menuIsHovering = false;
                        break;

                }
            }
        }
#pragma warning restore 414


        //private readonly object _menuHideCancelledLock = new object();
        private int _menuHideCancelled = 0;
        private int _menuHideOn = 0;
        private bool MenuHideCancelled { get { return Interlocked.CompareExchange(ref _menuHideCancelled, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHideCancelled, value ? 1 : 0); } }
        private bool MenuHideOn { get { return Interlocked.CompareExchange(ref _menuHideOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHideOn, value ? 1 : 0); } }

        private async void MenuOKButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await MenuOKButtonPressedAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
        private void PressMenuOKButton()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await MenuOKButtonPressedAsync();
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
        private async Task MenuOKButtonPressedAsync()
        {
            MenuOKButton.IsEnabled = false;
            MenuCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _menuCountNumber = -1;

            MenuRefresh = false;
            MenuDrawOnlyClear = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuRefresh = false;
            //    _menuDrawOnlyClear = true;
            //}

            lock (_menuScrollLock)
            {
                lock (_menuPositionLock)
                {
                    if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                    {
                        _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle] = _menuScrollOffset;
                        _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle] = _menuEquipmentScrollOffset;
                        _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle] = MenuEquipmentSideShown;
                        _savedMenuFocusIndex[(int)MenuCanvas.MenuStyle] = MenuGamepadFocusIndex;
                    }
                }
                _menuScrollOffset = 0;
                _menuEquipmentScrollOffset = 0;
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
                InterlockedMenuScrollOffset = _menuScrollOffset;
                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
            }

            List<GHMenuItem> resultlist = new List<GHMenuItem>();
            var menuItems = MenuCanvas.MenuItems;
            //lock (MenuCanvas.MenuItemLock)
            if (menuItems != null)
            {
                if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
                {
                    foreach (GHMenuItem mi in menuItems)
                    {
                        if (mi.Selected && mi.Count != 0)
                        {
                            resultlist.Add(mi);
                        }
                    }
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Single)
                {
                    int selectionIndex = MenuCanvas.SelectionIndex;
                    if (selectionIndex > -1 && selectionIndex < menuItems.Count)
                    {
                        GHMenuItem mi = menuItems[selectionIndex];
                        if (mi.Count != 0)
                        {
                            resultlist.Add(mi);
                        }
                    }
                }
            }

            EnqueueMenuResponse(MenuCanvas.PublishedWindow, resultlist, false, 0);

            if (!UIUtils.StyleClosesMenuUponDestroy(MenuCanvas.MenuStyle))
                await DelayedMenuHide();
        }

        private async void MenuCancelButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await MenuCancelButtonPressedAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
        private void PressMenuCancelButton()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await MenuCancelButtonPressedAsync();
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
        public async Task MenuCancelButtonPressedAsync()
        {
            await CloseMenu(0);
        }
        private async Task CloseMenu(int responseIntValue) // 1 = request weapon swap
        {
            MenuOKButton.IsEnabled = false;
            MenuCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _menuCountNumber = -1;

            MenuRefresh = false;
            MenuDrawOnlyClear = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuRefresh = false;
            //    _menuDrawOnlyClear = true;
            //}

            lock (_menuScrollLock)
            {
                lock (_menuPositionLock)
                {
                    if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                    {
                        _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle] = _menuScrollOffset;
                        _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle] = _menuEquipmentScrollOffset;
                        _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle] = MenuEquipmentSideShown;
                        _savedMenuFocusIndex[(int)MenuCanvas.MenuStyle] = MenuGamepadFocusIndex;
                    }
                }
                _menuScrollOffset = 0;
                _menuEquipmentScrollOffset = 0;
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
                InterlockedMenuScrollOffset = _menuScrollOffset;
                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
            }

            EnqueueMenuResponse(MenuCanvas.PublishedWindow, new List<GHMenuItem>(1), true, responseIntValue);

            if (!UIUtils.StyleClosesMenuUponDestroy(MenuCanvas.MenuStyle))
                await DelayedMenuHide();
        }

        /* Answers the menu shown from ghwindow: the selected items, or a cancel; responseIntValue 1 requests a weapon swap.
           The list's OK and Cancel and the gamepad Spells radial all answer through here. */
        private void EnqueueMenuResponse(GHPublishedWindow ghwindow, List<GHMenuItem> resultlist, bool cancelled, int responseIntValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            GHWindow origWindow;
            if (ghwindow == null || ghwindow.PublishedFrom == null)
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, (GHWindow)null, resultlist, cancelled, responseIntValue));
            else if (ghwindow.PublishedFrom.TryGetTarget(out origWindow))
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, origWindow, resultlist, cancelled, responseIntValue));
            else
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, null, resultlist, cancelled, responseIntValue));
        }

        private void RequestSwapWeaponAndCloseMenu()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await CloseMenu(1);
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

#if GNH_MAUI
        private readonly List<IDispatcherTimer> _menuHideTimers = new List<IDispatcherTimer>();
        private void StopMenuHideTimers()
        {
            List <IDispatcherTimer> tempList = new List<IDispatcherTimer>(_menuHideTimers);
            foreach (IDispatcherTimer t in tempList)
            {
                t.Stop();
            }
            _menuHideTimers.Clear();
        }
        private readonly List<IDispatcherTimer> _textHideTimers = new List<IDispatcherTimer>();
        private void StopTextHideTimers()
        {
            List<IDispatcherTimer> tempList = new List<IDispatcherTimer>(_textHideTimers);
            foreach (IDispatcherTimer t in tempList)
            {
                t.Stop();
            }
            _textHideTimers.Clear();
        }
#endif

        private async Task DelayedMenuHide()
        {
#if GNH_MAUI
            StopMenuHideTimers();
#endif
            //lock(_menuHideCancelledLock)
            {
                MenuHideCancelled = false;
                MenuHideOn = true;
            }

            if(GHApp.IsiOS)
            {
                MenuStack.CancelAnimations();
#if GNH_MAUI
                await MenuStack.FadeToAsync(0.0, 64);
#else
                await MenuStack.FadeTo(0.0, 64);
#endif
            }

#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoTimedMenuHide(); };
            _menuHideTimers.Add(timer);
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoTimedMenuHide();
                return false;
            });
#endif
        }

        private void DoTimedMenuHide()
        {
            //lock (_menuHideCancelledLock)
            {
                MenuHideOn = false;
                if (Interlocked.CompareExchange(ref _menuHideCancelled, 0, 1) == 1)
                {
                    //_menuHideCancelled = false;
                    return;
                }
            }

            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            CompleteMenuHide(true);
        }

        /* Hides the menu and returns to the map; UI thread */
        private void CompleteMenuHide(bool collectGarbage)
        {
            MenuGrid.IsVisible = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            StopMenuCanvasAnimation();
            MenuWindowGlyphImage.StopAnimation();
            if (collectGarbage)
                AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.MenuClose);
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }

        //private readonly object _delayedTextHideLock = new object();
        private int _delayedTextHideOn = 0;
        private int _delayedTextHideCancelled = 0;
        private bool DelayedTextHideOn { get { return Interlocked.CompareExchange(ref _delayedTextHideOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedTextHideOn, value ? 1 : 0); } }
        private bool DelayedTextHideCancelled { get { return Interlocked.CompareExchange(ref _delayedTextHideCancelled, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedTextHideCancelled, value ? 1 : 0); } }
        private async Task DelayedTextHide()
        {
#if GNH_MAUI
            StopTextHideTimers();
#endif
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideOn = true;
                DelayedTextHideCancelled = false;
            }
            if (GHApp.IsiOS)
            {
                TextStack.CancelAnimations();
#if GNH_MAUI
                await TextStack.FadeToAsync(0.0, 64);
#else
                await TextStack.FadeTo(0.0, 64);
#endif
            }
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoTimedTextHide(); };
            _textHideTimers.Add(timer);
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoTimedTextHide();
                return false;
            });
#endif
        }

        private void DoTimedTextHide()
        {
            //lock (_delayedTextHideLock)
            {
                DelayedTextHideOn = false;
                if (Interlocked.CompareExchange(ref _delayedTextHideCancelled, 0, 1) == 1)
                {
                    //_delayedTextHideCancelled = false;
                    return;
                }
            }

            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            CompleteTextHide(true);
        }

        /* Hides the text window and returns to the map; UI thread */
        private void CompleteTextHide(bool collectGarbage)
        {
            TextGrid.IsVisible = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            TextWindowGlyphImage.StopAnimation();
            lock (_textScrollLock)
            {
                _textScrollOffset = 0;
                _textScrollSpeed = 0;
                _textScrollSpeedOn = false;
                InterlockedTextScrollOffset = _textScrollOffset;
            }
            StopTextCanvasAnimation();
            if (collectGarbage)
                AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.TextClose);
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }

        private int _menuEquipmentSideShown = 0;
        public bool MenuEquipmentSideShown { get { return Interlocked.CompareExchange(ref _menuEquipmentSideShown, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuEquipmentSideShown, value ? 1 : 0); } }
        private async Task FlipMenuCanvasAsync()
        {
            MenuFlipButton.IsEnabled = false;
            lock (_menuScrollLock)
            {
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecordOn = false;
                _menuScrollSpeedRecords.Clear();
            }

            EquipmentSlotActive = null;
            EquipmentDrawFirstTime = true;

            bool oldMenuRefresh = MenuRefresh;
            bool doAnim = GHApp.EquipmentFlipAnimation;
            if (doAnim)
            {
                MenuRefresh = false;
#if GNH_MAUI
                await MenuCanvas.RotateYToAsync(90, 250, Easing.Linear);
#else
                await MenuCanvas.RotateYTo(90, 250, Easing.Linear);
#endif
            }

            bool isEquipmentSide = MenuEquipmentSideShown;
            int maxItems = MenuCanvas.MenuItems?.Count ?? 0;
            ClearDrawBounds(maxItems);
            MenuEquipmentSideShown = !isEquipmentSide;
            MenuCanvas.InvalidateSurface();

            if (doAnim)
            {
                MenuCanvas.RotationY = -90;
#if GNH_MAUI
                await MenuCanvas.RotateYToAsync(0, 250, Easing.Linear);
#else
                await MenuCanvas.RotateYTo(0, 250, Easing.Linear);
#endif
                MenuRefresh = oldMenuRefresh;
            }
            MenuFlipButton.IsEnabled = true;
        }

        //        void FlipiOS(bool showBack)
        //        {
        //#if IOS || MACCATALYST
        //            if (MenuCanvas.Handler?.PlatformView is not UIView view)
        //                return;

        //            // Ensure anchor is centered
        //            view.Layer.AnchorPoint = new CGPoint(0.5, 0.5);

        //            var angle = showBack ? Math.PI : 0;
        //            var transform = CATransform3D.MakeRotation(
        //                (nfloat)angle,
        //                0,
        //                1,
        //                0
        //            );

        //            // Apply perspective AFTER creation
        //            transform.M34 = -1.0f / 800f; // adjust depth here

        //            UIView.Animate(
        //                duration: 0.5,
        //                delay: 0,
        //                options: UIViewAnimationOptions.CurveEaseInOut,
        //                animation: () =>
        //                {
        //                    view.Layer.Transform = transform;
        //                },
        //                completion: null
        //            );
        //#endif
        //        }

        private bool _unselectOnTap = false;
        /* The next Stash all turns every row off */
        private bool _unstashAllOnTap = false;

#if GNH_MAUI
        private void MenuTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void MenuTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;

            if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
            {
                var menuItems = MenuCanvas.MenuItems;
                //lock (MenuCanvas.MenuItemLock)
                {
                    foreach (GHMenuItem o in menuItems)
                    {
                        if (o.IsTapSelectable)
                        {
                            if (!_unselectOnTap)
                            {
                                o.Selected = true;
                                o.Count = -1;
                            }
                            else
                            {
                                o.Selected = false;
                                o.Count = 0;
                            }
                            o.IsStashMarked = MenuStashMarkDefault;
                        }
                    }
                    _unselectOnTap = !_unselectOnTap;
                    _unstashAllOnTap = false;
                }
                MenuCanvas.InvalidateSurface();
            }
            //else if (MenuCanvas.MenuStyle >= ghmenu_styles.GHMENU_STYLE_INVENTORY && MenuCanvas.MenuStyle <= ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY)
            //{
            //    await FlipMenuCanvasAsync();
            //}
        }

        private async void MenuFlipButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await FlipMenuCanvasAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MenuFlipButton.IsEnabled = true;
            }
        }

        private void MenuCountOkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            MenuCountOkButton.IsEnabled = false;
            MenuCountCancelButton.IsEnabled = false;
            if (_countMenuItem != null)
            {
                if (MenuCountEntry.IsVisible)
                {
                    string str = MenuCountEntry.Text;
                    int value;
                    bool res = int.TryParse(str, out value);
                    if (res)
                    {
                        if (value < 0 || value > _countMenuItem.MaxCount)
                            _countMenuItem.Count = -1;
                        else
                            _countMenuItem.Count = value;
                    }
                    else
                    {
                        MenuCountEntry.TextColor = GHColors.Red;
                        MenuCountEntry.Focus();
                        MenuCountOkButton.IsEnabled = true;
                        MenuCountCancelButton.IsEnabled = true;
                        return;
                    }
                }
                else
                {
                    if (CountPicker.SelectedIndex >= 0 && CountPicker.SelectedIndex < _countPickList.Count)
                    {
                        //lock (MenuCanvas.MenuItemLock)
                        {
                            _countMenuItem.Count = _countPickList[CountPicker.SelectedIndex].Number;
                            _countMenuItem.Selected = _countMenuItem.Count != 0;
                        }
                    }
                }
            }
            if (MenuCountEntry.IsVisible)
                MenuCountEntry.Unfocus();
            if (CountPicker.IsVisible)
                CountPicker.Unfocus();
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
        }

        private void MenuCountCancelButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            MenuCountOkButton.IsEnabled = false;
            MenuCountCancelButton.IsEnabled = false;
            if (MenuCountEntry.IsVisible)
                MenuCountEntry.Unfocus();
            if (CountPicker.IsVisible)
                CountPicker.Unfocus();
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
        }

        private void MenuEntry_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_countMenuItem != null)
            {
                MenuCountEntry.TextColor = GHColors.White;
            }
        }

        private void MenuCountEntry_Completed(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            if (MenuCountGrid.IsVisible && MenuCountOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                MenuCountOkButton_Clicked(sender, e);
            }
        }


        private GlyphImageSource _textGlyphImageSource = new GlyphImageSource();

        public GlyphImageSource TextGlyphImage
        {
            get
            {
                return _textGlyphImageSource;
            }
        }

        public bool IsTextGlyphVisible
        {
            get
            {
                return (Math.Abs(_textGlyphImageSource.Glyph) > 0 && _textGlyphImageSource.Glyph != GHApp.NoGlyph);
            }
        }

        //private readonly object _totalTextHeightLock = new object();
        private float _totalTextHeight = 0;
        private float TotalTextHeight 
        { 
            get 
            {
                //lock (_totalTextHeightLock)
                //{
                //    return _totalTextHeight;
                //}
                return Interlocked.CompareExchange(ref _totalTextHeight, 0.0f, 0.0f);
            } 
            set 
            {
                //lock (_totalTextHeightLock)
                //{ 
                //    _totalTextHeight = value; 
                //} 
                Interlocked.Exchange(ref _totalTextHeight, value);
            } 
        }

        private float _interlockedTextScrollOffset = 0;
        private float InterlockedTextScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedTextScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedTextScrollOffset, value); } }
        private readonly object _textScrollLock = new object();
        private float _textScrollOffset = 0;
        private float _textScrollSpeed = 0; /* pixels per second */
        private bool _textScrollSpeedRecordOn = false;
        private DateTime _textScrollSpeedStamp;
        List<TouchSpeedRecord> _textScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _textScrollSpeedOn = false;
        private DateTime _textScrollSpeedReleaseStamp;

        private ConcurrentDictionary<long, TouchEntry> TextTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedTextSender = null;
        private SKTouchEventArgs _savedTextEventArgs = null;
        private DateTime _savedTextTimeStamp;
        private bool _textTouchMoved = false;
        private bool _textCanvasThreadChecked = false;

        private readonly object _savedTextCanvasLock = new object();
        private float _savedTextCanvasWidth = 0;
        private float _savedTextCanvasHeight = 0;
        private void TextCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isTextCanvasDrawing))
                return;
            try
            {
                PaintTextCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isTextCanvasDrawing, 0);
            }
        }

        private void PaintTextCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isTextOnMainThread = MainThread.IsMainThread;
            if (!_textCanvasThreadChecked && !isTextOnMainThread)
            {
                _textCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("TextCanvas_PaintSurface not on main thread!");
            }

            if (!TextGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // TextCanvas.CanvasSize.Width;
            float canvasheight = e.Info.Height; // TextCanvas.CanvasSize.Height;
            float x = 0, y = 0;
            ReadOnlySpan<char> str;
            float canvasUIwidth = (float)TextCanvas.ThreadSafeWidth;
            float scale = canvaswidth / Math.Max(1.0f, canvasUIwidth);
            float customScale = GHApp.CustomScreenScale;
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedTextCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedTextCanvasWidth = canvaswidth;
                    _savedTextCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedTextCanvasLock);
            }
            lockTaken = false;

            canvas.Clear();
            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            //lock (TextCanvas.MenuItemLock)
            {
                var textItems = TextCanvas.PutStrItems;
                if (textItems == null || textItems.Count == 0)
                    return;
            }

            {
                GHSkiaFontPaint textPaint = _textCanvasTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                if (TextCanvas.PublishedWindow != null && TextCanvas.PublishedWindow.Ascension)
                {
                    long counter;
                    //lock (AnimationTimerLock)
                    {
                        counter = curGame.GeneralAnimationCounter; // Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                    }
                    UIUtils.DrawRandomSparkles(canvas, textPaint.Paint, canvaswidth, canvasheight, scale, counter);
                }

                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = 30 * scale;
                textPaint.Style = SKPaintStyle.Fill;
                float minrowheight = textPaint.FontSpacing;
                float leftinnerpadding = 5;
                float curmenuoffset = InterlockedTextScrollOffset;
                //lock (_textScrollLock)
                //{
                //    curmenuoffset = _textScrollOffset;
                //}
                y += curmenuoffset;
                double canvasmaxwidth = TextCanvas.PublishedWindow != null ? TextCanvas.PublishedWindow.TextWindowMaximumWidth : GHConstants.DefaultTextWindowMaxWidth;
                double menuwidth = Math.Max(1.0, Math.Min(canvasUIwidth, canvasmaxwidth) * customScale);
                float menuwidthoncanvas = (float)(menuwidth * scale);
                float leftmenupadding = Math.Max(0, (canvaswidth - menuwidthoncanvas) / 2);
                float rightmenupadding = leftmenupadding;
                float paddingAdjustment = 0;
                float topPadding = 0;
                bool wrapglyph = TextCanvas.PublishedWindow != null ? TextCanvas.PublishedWindow.WrapGlyph : false;
                bool glyphVisible = TextWindowGlyphImage.ThreadSafeIsVisible;
                double glyphX = TextWindowGlyphImage.ThreadSafeX;
                double glyphY = TextWindowGlyphImage.ThreadSafeY;
                //double glyphWidth = TextWindowGlyphImage.ThreadSafeWidth;
                double glyphHeight = TextWindowGlyphImage.ThreadSafeHeight;
                float glyphpadding = 0;
                float glyphystart = scale * (float)Math.Max(0.0, glyphY - TextCanvas.ThreadSafeY);
                float glyphyend = scale * (float)Math.Max(0.0, glyphY + glyphHeight - TextCanvas.ThreadSafeY);
                float glyphvisiblepadding = scale * (float)Math.Max(0.0, TextCanvas.ThreadSafeX + TextCanvas.ThreadSafeWidth - glyphX);

                //lock (TextCanvas.TextItemLock)
                {
                    int j = 0;
                    y += topPadding;
                    var textItems = TextCanvas.PutStrItems;
                    foreach (GHPublishedWindowRow putstritem in textItems)
                    {
                        int pos = 0;
                        x = leftmenupadding + leftinnerpadding;
                        x += (float)putstritem.LeftPaddingWidth * scale * customScale;
                        textPaint.Typeface = GHApp.GetTypefaceByName(putstritem.TextWindowFontFamily);
                        textPaint.TextSize = (float)putstritem.TextWindowFontSize * scale * customScale;
                        /* Heading margin, except on the first row */
                        if(putstritem.InstructionList.Count > 0 && j > 0)
                        {
                            if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.HalfSize) != 0)
                            {
                                textPaint.TextSize /= 2;
                            }
                            if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Heading) != 0)
                            {
                                if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Sub) != 0)
                                    y += textPaint.FontSpacing / 3.0f;
                                else
                                    y += textPaint.FontSpacing / 2.0f;
                            }
                            else if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Title) != 0)
                            {
                                if ((putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Sub) != 0)
                                    y += 0.0f;
                                else
                                    y += textPaint.FontSpacing / 2.0f;
                            }
                        }
                        float fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                        y += fontspacingpadding;
                        y -= textPaint.FontMetrics.Ascent;
                        bool firstprintonrow = true;
                        float start_x = x;
                        float indent_start_x = start_x;
                        //string indentstr = putstritem.GetIndentationString();
                        //if(indentstr != "")
                        //{
                        //    indent_start_x += textPaint.MeasureText(indentstr);
                        //}
                        ReadOnlySpan<char> indentSpan;
                        putstritem.GetIndentationSpan(out indentSpan);
                        if (!indentSpan.IsEmpty)
                            indent_start_x += textPaint.MeasureText(indentSpan);

                        if (glyphVisible && (wrapglyph || (putstritem.InstructionList.Count > 0 && (putstritem.InstructionList[0].Attributes & (int)MenuItemAttributes.Title) != 0)))
                            glyphpadding = glyphvisiblepadding;
                        else
                            glyphpadding = 0;

                        foreach (GHPutStrInstructions instr in putstritem.InstructionList)
                        {
                            if (putstritem.Text == null)
                                str = ReadOnlySpan<char>.Empty;
                            else if (pos + instr.PrintLength <= putstritem.Text.Length)
                                str = putstritem.Text.AsSpan(pos, instr.PrintLength);
                            else if (putstritem.Text.Length - pos > 0)
                                str = putstritem.Text.AsSpan(pos, putstritem.Text.Length - pos);
                            else
                                str = ReadOnlySpan<char>.Empty;

                            pos += str.Length;

                            textPaint.Color = UIUtils.NHColor2SKColorCore(
                                instr.Color < (int)NhColor.CLR_MAX ? instr.Color : TextCanvas.RevertBlackAndWhite ? (int)NhColor.CLR_BLACK : (int)NhColor.CLR_WHITE, 
                                instr.Attributes,
                                TextCanvas.RevertBlackAndWhite, false);

                            //string[] split = str.Split(' ');
                            DrawSplittableText(canvas, str, null, null, null, ref x, ref y, ref firstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, TextCanvas.PublishedWindow.UseSpecialSymbols, TextCanvas.UseTextOutline, TextCanvas.RevertBlackAndWhite, false, 0, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                        }
                        j++;
                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                    }
                    TotalTextHeight = y - curmenuoffset;
                }
            }
            canvas.Flush();
        }

        private void TextCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;
            //lock (TextCanvas.TextItemLock)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedTextSender = null;
                        _savedTextEventArgs = null;
                        _savedTextTimeStamp = DateTime.Now;

                        if (TextTouchDictionary.ContainsKey(e.Id))
                            TextTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            TextTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        lock (_textScrollLock)
                        {
                            _textScrollSpeed = 0;
                            _textScrollSpeedOn = false;
                            _textScrollSpeedRecordOn = false;
                            _textScrollSpeedRecords.Clear();
                        }

                        if (TextTouchDictionary.Count > 1)
                            _textTouchMoved = true;
                        else
                        {
                            _savedTextSender = sender;
                            _savedTextEventArgs = e;
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = TextTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                SKPoint anchor = entry.Location;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                    break;
                                float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                                if (TextTouchDictionary.Count == 1)
                                {
                                    if ((dist > 25 ||
                                        (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond > GHConstants.MoveOrPressTimeThreshold
                                           ))
                                    {
                                        /* Just one finger => Move the map */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            //lock (_textScrollLock)
                                            //{
                                            //    _textScrollOffset += diffY;
                                            //    if (_textScrollOffset > 0)
                                            //        _textScrollOffset = 0;
                                            //    else if (_textScrollOffset < bottomScrollLimit)
                                            //        _textScrollOffset = bottomScrollLimit;
                                            //}

                                            DateTime now = DateTime.Now;
                                            /* Do not scroll within button press time threshold, unless large move */
                                            long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                            if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                            {
                                                lock (_textScrollLock)
                                                {
                                                    float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                                    float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                                    float adj_factor = 1.0f;
                                                    if (_textScrollOffset > 0)
                                                        adj_factor = _textScrollOffset >= stretchLimit ? 0 : (1 - ((_textScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                                    else if (_textScrollOffset < bottomScrollLimit)
                                                        adj_factor = _textScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_textScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));

                                                    float adj_diffY = diffY * adj_factor;
                                                    _textScrollOffset += adj_diffY;

                                                    if (_textScrollOffset > stretchLimit)
                                                        _textScrollOffset = stretchLimit;
                                                    else if (_textScrollOffset < bottomScrollLimit - stretchLimit)
                                                        _textScrollOffset = bottomScrollLimit - stretchLimit;
                                                    else
                                                    {
                                                        /* Calculate duration since last touch move */
                                                        float duration = 0;
                                                        if (!_textScrollSpeedRecordOn)
                                                        {
                                                            duration = (float)millisecs_elapsed / 1000f;
                                                            _textScrollSpeedRecordOn = true;
                                                        }
                                                        else
                                                        {
                                                            duration = ((float)(now.Ticks - _textScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                        }
                                                        _textScrollSpeedStamp = now;

                                                        /* Discard speed records to the opposite direction */
                                                        if (_textScrollSpeedRecords.Count > 0)
                                                        {
                                                            int prevsgn = Math.Sign(_textScrollSpeedRecords[0].Distance);
                                                            if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                                _textScrollSpeedRecords.Clear();
                                                        }

                                                        /* Add a new speed record */
                                                        _textScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                        /* Discard too old records */
                                                        while (_textScrollSpeedRecords.Count > 0)
                                                        {
                                                            long lastrecord_ms = (now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                                _textScrollSpeedRecords.RemoveAt(_textScrollSpeedRecords.Count - 1);
                                                            else
                                                                break;
                                                        }

                                                        /* Sum up the distances and durations of current records to get an average */
                                                        float totaldistance = 0;
                                                        float totalsecs = 0;
                                                        foreach (TouchSpeedRecord r in _textScrollSpeedRecords)
                                                        {
                                                            totaldistance += r.Distance;
                                                            totalsecs += r.Duration;
                                                        }
                                                        _textScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                        _textScrollSpeedOn = false;
                                                    }
                                                    InterlockedTextScrollOffset = _textScrollOffset;
                                                }
                                                TextTouchDictionary[e.Id].Location = e.Location;
                                                _textTouchMoved = true;
                                                _savedTextTimeStamp = DateTime.Now;
                                            }
                                        }
                                    }
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedTextSender = null;
                            _savedTextEventArgs = null;
                            _savedTextTimeStamp = DateTime.Now;

                            TouchEntry entry;
                            bool res = TextTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;

                                if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_textTouchMoved)
                                {
                                    /* Normal click -- Hide the canvas */
                                    TextCanvasPressed();
                                }
                                if (TextTouchDictionary.ContainsKey(e.Id))
                                {
                                    TouchEntry removedEntry;
                                    TextTouchDictionary.TryRemove(e.Id, out removedEntry);
                                }
                                else
                                    TextTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                                //if (TextTouchDictionary.Count == 0)
                                //    _textTouchMoved = false;

                                if (TextTouchDictionary.Count == 0)
                                {
                                    lock (_textScrollLock)
                                    {
                                        long lastrecord_ms = 0;
                                        if (_textScrollSpeedRecords.Count > 0)
                                        {
                                            lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        }

                                        if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                                        {
                                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                                || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                                _textScrollSpeed = 0;

                                            _textScrollSpeedOn = true;
                                            _textScrollSpeedReleaseStamp = DateTime.Now;
                                        }
                                        else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                        {
                                            _textScrollSpeedOn = false;
                                            _textScrollSpeed = 0;
                                        }
                                        else if (Math.Abs(_textScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                        {
                                            _textScrollSpeedOn = true;
                                            _textScrollSpeedReleaseStamp = DateTime.Now;
                                        }
                                        else
                                        {
                                            _textScrollSpeedOn = false;
                                            _textScrollSpeed = 0;
                                        }
                                        _textScrollSpeedRecordOn = false;
                                        _textScrollSpeedRecords.Clear();
                                    }
                                    _textTouchMoved = false;
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        /* A cancel is reported for one pointer only; it ends the whole gesture */
                        ResetTextCanvasTouchState();

                        lock (_textScrollLock)
                        {
                            if (_textScrollOffset > 0 || _textScrollOffset < bottomScrollLimit)
                            {
                                long lastrecord_ms = 0;
                                if (_textScrollSpeedRecords.Count > 0)
                                {
                                    lastrecord_ms = (DateTime.Now.Ticks - _textScrollSpeedRecords[_textScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                }

                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                    || Math.Abs(_textScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                    _textScrollSpeed = 0;

                                _textScrollSpeedOn = true;
                                _textScrollSpeedReleaseStamp = DateTime.Now;
                            }
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Exited:
                        break;
                    case SKTouchAction.WheelChanged:
                        break;
                    default:
                        break;
                }
            }
        }

        private void TextCanvasPressed()
        {
            GenericButton_Clicked(null, null, GHConstants.CancelChar);
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await DelayedTextHide();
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

        private void TextCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            ScrollTextWindow(e.MouseWheelDelta);
        }

        private void ScrollTextWindow(int delta)
        {
            if (delta != 0)
            {
                //float canvasheight = TextCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedTextCanvasLock)
                {
                    canvasheight = _savedTextCanvasHeight;
                }
                ScrollTextWindowByPixels((canvasheight * delta) / (10 * 120));
            }
        }

        /* Scrolls the text window by dy canvas pixels, positive towards the top, and stops any fling */
        private void ScrollTextWindowByPixels(float dy)
        {
            float canvasheight;
            lock (_savedTextCanvasLock)
            {
                canvasheight = _savedTextCanvasHeight;
            }
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalTextHeight);
            float scrollAmount = dy;
            lock (_textScrollLock)
            {
                _textScrollOffset += scrollAmount;
                if (_textScrollOffset < bottomScrollLimit)
                    _textScrollOffset = bottomScrollLimit;
                if (_textScrollOffset > 0)
                    _textScrollOffset = 0;

                _textScrollSpeedOn = false;
                _textScrollSpeed = 0;
                _textScrollSpeedRecordOn = false;
                _textScrollSpeedRecords.Clear();
                InterlockedTextScrollOffset = _textScrollOffset;
            }
        }

        //private readonly object _moreCmdLock = new object();
        private int _moreCmdPage = 1;
        private float _moreCmdOffsetX = 0.0f;
        private float _moreCmdOffsetY = 0.0f;
        public int MoreCmdPage { get { return Interlocked.CompareExchange(ref _moreCmdPage, 0, 0); } set { Interlocked.Exchange(ref _moreCmdPage, value); } }
        public float MoreCmdOffsetX { get { return Interlocked.CompareExchange(ref _moreCmdOffsetX, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _moreCmdOffsetX, value); } }
        public float MoreCmdOffsetY { get { return Interlocked.CompareExchange(ref _moreCmdOffsetY, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _moreCmdOffsetY, value); } }
        private readonly float _moreCmdOffsetAutoSpeed = 5.0f; /* Screen widths per second */

        private ConcurrentDictionary<long, TouchEntry> CommandTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedCommandSender = null;
        private SKTouchEventArgs _savedCommandEventArgs = null;
        private DateTime _savedCommandTimeStamp;
        private bool _commandTouchMoved = false;
        private bool _commandChangedPage = false;

        private readonly object _cmdBtnMatrixRectLock = new object();
        private SKRect _cmdBtnMatrixRect = new SKRect();
        public SKRect CmdBtnMatrixRect { get { SKRect val; lock (_cmdBtnMatrixRectLock) { val = _cmdBtnMatrixRect; } return val; } set { lock (_cmdBtnMatrixRectLock) { _cmdBtnMatrixRect = value; } } }

        //private readonly object _commandFPSCounterLock = new object();
        private long _commandFPSCounterValue = 0;
        private long CommandFPSCounterValue { get { return Interlocked.CompareExchange(ref _commandFPSCounterValue, 0L, 0L); } set { Interlocked.Exchange(ref _commandFPSCounterValue, value); } }

        public int CurrentMoreButtonPageMaxNumber { get { return UseSimpleCmdLayout ? GHConstants.MoreButtonPages - 1 : GHConstants.MoreButtonPages; } }

        private bool _commandCanvasThreadChecked = false;
        //private double _commandFps = 0.0;

        private readonly object _savedCommandCanvasLock = new object();
        private float _savedCommandCanvasWidth = 0;
        private float _savedCommandCanvasHeight = 0;

        private void CommandCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isCommandCanvasDrawing))
                return;
            try
            {
                PaintCommandCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isCommandCanvasDrawing, 0);
            }
        }

        private void PaintCommandCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isCommandOnMainThread = MainThread.IsMainThread;
            if (!_commandCanvasThreadChecked && !isCommandOnMainThread)
            {
                _commandCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("CommandCanvas_PaintSurface not on main thread!");
            }

            if (!MoreCommandsGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // CommandCanvas.CanvasSize.Width;
            float canvasheight = e.Info.Height; // CommandCanvas.CanvasSize.Height;
            float scale = canvaswidth / Math.Max(1f, (float)CommandCanvas.ThreadSafeWidth);
            bool isLandscape = canvaswidth > canvasheight;
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedCommandCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedCommandCanvasWidth = canvaswidth;
                    _savedCommandCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedCommandCanvasLock);
            }
            lockTaken = false;

            canvas.Clear(SKColors.Black);
            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            int allNumber = GHApp.MoreButtonCount;
            int wizNumber = GHApp.WizButtonCount;
            int buttonNumber = EnableWizardMode ? allNumber : allNumber - wizNumber;
            SKColor nonFilteredColor = SKColors.White.WithAlpha(32);
            CmdBtnMatrixRect = new SKRect();
            string filter = ThreadSafeMoreCommandsFilterEntryText;
            bool useFilter;

            if (string.IsNullOrWhiteSpace(filter))
                useFilter = false;
            else
                useFilter = true;

            bool wizModeOn = EnableWizardMode;
            bool useKeyboardShortcuts = GHApp.ShowKeyboardShortcuts;
            bool useSingleCommandPage = GHApp.UseSingleMoreCommandsPage;
            float aspectRatio = canvaswidth / canvasheight;
            if (aspectRatio == 0f)
                aspectRatio = 1f;
            int buttonRows = useSingleCommandPage ? Math.Max(GHConstants.MoreButtonsPerColumn, (int)Math.Ceiling(Math.Sqrt((float)(buttonNumber) * (isLandscape ? aspectRatio : 1f / aspectRatio)))) : GHConstants.MoreButtonsPerColumn;
            int buttonsOnLastRow = buttonNumber % buttonRows;
            if (useSingleCommandPage && (buttonsOnLastRow == 1 || buttonsOnLastRow == 2) && (buttonNumber % (buttonRows + 1)) > 2)
                buttonRows++;
            int buttonColumns = useSingleCommandPage ? Math.Max(GHConstants.MoreButtonsPerRow, (buttonNumber - 1) / buttonRows + 1) : GHConstants.MoreButtonsPerRow;

            {
                GHSkiaFontPaint textPaint = _cmdTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                float cmdOffsetX = useSingleCommandPage ? 0 : MoreCmdOffsetX;
                int curpage = useSingleCommandPage ? 0 : MoreCmdPage;
                int pagemin = useSingleCommandPage ? 0 : cmdOffsetX > 0 ? Math.Max(EnableWizardMode ? 0 : 1, curpage - 1) : curpage;
                int pagemax = useSingleCommandPage ? 0 : cmdOffsetX < 0 ? Math.Min(CurrentMoreButtonPageMaxNumber - 1, curpage + 1) : curpage;

                float smalldotheight = Math.Min(canvaswidth, canvasheight) / 120 * scale;
                float largedotheight = smalldotheight * 2;
                float dotmargin = smalldotheight;

                textPaint.Style = SKPaintStyle.Fill;
                if (!useSingleCommandPage)
                {
                    for (int i = (EnableWizardMode ? 0 : 1); i < CurrentMoreButtonPageMaxNumber; i++)
                    {
                        int numdots = CurrentMoreButtonPageMaxNumber - (EnableWizardMode ? 0 : 1);
                        int dotidx = (EnableWizardMode ? i : i - 1);
                        float dotspacing = dotmargin + largedotheight;
                        float dotoffsetx = ((float)dotidx - ((float)(numdots - 1) / 2)) * dotspacing;
                        SKPoint dotpoint = new SKPoint(canvaswidth / 2 + dotoffsetx, canvasheight - dotmargin - largedotheight / 2);
                        float dotradius = (i == curpage ? largedotheight : smalldotheight) / 2;
                        textPaint.Color = i == curpage ? SKColors.LightGreen : SKColors.White;

                        canvas.DrawCircle(dotpoint, dotradius, textPaint.Paint);
                    }
                }
                textPaint.Color = SKColors.White;

                float btnMatrixEnd = canvasheight - dotmargin * 2 - largedotheight;
                float titlesize = Math.Min(48f * scale, 19f * 3.0f * Math.Min(canvaswidth, canvasheight) / 1080f);

                lock (GHApp._moreBtnLock)
                {
                    bool stopLoop = false;
                    for (int page = pagemin; page <= pagemax; page++)
                    {
                        float btnOffsetX = cmdOffsetX + canvaswidth * (page - curpage);

                        textPaint.Color = SKColors.White;
                        textPaint.Typeface = GHApp.ImmortalTypeface;
                        textPaint.TextSize = titlesize;
                        //textPaint.TextAlign = SKTextAlign.Center;

                        string titlestr = useSingleCommandPage ? GHConstants.SingleCommandPageTitle : GHApp._moreButtonPageTitle[page];
                        float titletopmargin = 5f * scale;
                        float titley = titletopmargin + textPaint.FontSpacing - textPaint.FontMetrics.Descent;
                        textPaint.DrawTextOnCanvas(canvas, titlestr, new SKPoint(canvaswidth / 2 + btnOffsetX, titley), SKTextAlign.Center);

                        float btnMatrixStart = titletopmargin * 2 + textPaint.FontSpacing;

                        float btnMatrixAreaWidth = canvaswidth;
                        float btnMatrixAreaHeight = btnMatrixEnd - btnMatrixStart;

                        if (page == curpage)
                            CmdBtnMatrixRect = new SKRect(0, btnMatrixStart, btnMatrixAreaWidth, btnMatrixEnd);

                        int usedButtonsPerRow = isLandscape ? buttonRows : buttonColumns;
                        int usedButtonsPerColumn = isLandscape ? buttonColumns : buttonRows;
                        float btnAreaWidth = btnMatrixAreaWidth / usedButtonsPerRow;
                        float btnAreaHeight = btnMatrixAreaHeight / usedButtonsPerColumn;

                        float btnImgRawWidth = Math.Min(256, Math.Min(btnAreaWidth * 0.925f, 128 * scale));
                        float textSize = 12.0f * 3.0f * btnImgRawWidth / 256.0f;

                        textPaint.Color = SKColors.White;
                        textPaint.Typeface = GHApp.LatoRegular;
                        textPaint.TextSize = textSize;
                        //textPaint.TextAlign = SKTextAlign.Center;

                        float btnImgRawHeight = Math.Min(256, Math.Min(btnAreaHeight * 0.925f - textPaint.FontSpacing * (useKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1f), 128 * scale));

                        float btnImgWidth = Math.Min(btnImgRawWidth, btnImgRawHeight);
                        float btnImgHeight = btnImgWidth;

                        {
                            SKPaint paint = _cmdPaint;
                            ResetPaint(paint);
                            int listIdx = -1;
                            for (int i = 0; i < buttonColumns; i++)
                            {
                                int pos_j = 0;
                                for (int j = 0; j < buttonRows; j++)
                                {
                                    GHCommandButtonItem usedButtonItem = null;
                                    SKImage usedBitmap = null;
                                    bool usedWiz = false;
                                    if (useSingleCommandPage)
                                    {
                                        do
                                        {
                                            listIdx++;
                                            if (listIdx >= GHApp._moreBtnList.Count)
                                            {
                                                stopLoop = true;
                                                break;
                                            }
                                            GHCommandButtonRect usedButtonRect = GHApp._moreBtnList[listIdx];
                                            usedButtonItem = usedButtonRect.CommandButtonItem;
                                            usedBitmap = usedButtonRect.Bitmap;
                                            usedWiz = usedButtonRect.IsWizardModeCommand;
                                        } while (usedWiz && !wizModeOn);
                                        if (stopLoop)
                                            break;
                                        if (usedButtonItem.GHCommand == -101 && listIdx == GHApp._moreBtnList.Count - 1)
                                        {
                                            /* Move to bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 1;
                                        }
                                        else if (usedButtonItem.GHCommand == (int)'#' && listIdx == GHApp._moreBtnList.Count - 2 && buttonRows - 2 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 2;
                                        }
                                        else if (usedButtonItem.GHCommand == -102 && listIdx == GHApp._moreBtnList.Count - 3 && buttonRows - 3 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 3;
                                        }
                                        else if (usedButtonItem.GHCommand == -103 && listIdx == GHApp._moreBtnList.Count - 4 && buttonRows - 4 >= 0)
                                        {
                                            /* Move to left side of the bottom right corner */
                                            i = buttonColumns - 1;
                                            j = pos_j = buttonRows - 4;
                                        }
                                    }
                                    else
                                    {
                                        usedButtonItem = GHApp._moreBtnMatrix[page, i, j];
                                        usedBitmap = GHApp._moreBtnBitmaps[page, i, j];
                                        usedWiz = page == 0;
                                    }

                                    if (usedButtonItem != null && usedBitmap != null)
                                    {
                                        bool notInFilter = useFilter && !usedButtonItem.Text.StartsWith(filter, StringComparison.InvariantCultureIgnoreCase);
                                        SKRect targetrect = new SKRect();
                                        int x = isLandscape ? pos_j : i;
                                        int y = isLandscape ? i : pos_j;
                                        targetrect.Left = btnOffsetX + x * btnAreaWidth + Math.Max(0, (btnAreaWidth - btnImgWidth) / 2);
                                        targetrect.Top = btnMatrixStart + y * btnAreaHeight + Math.Max(0, (btnAreaHeight - btnImgHeight - textPaint.FontSpacing * (useKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1f)) / 2);
                                        targetrect.Right = targetrect.Left + btnImgWidth;
                                        targetrect.Bottom = targetrect.Top + btnImgHeight;
                                        float text_x = (targetrect.Left + targetrect.Right) / 2;
                                        float text_y = targetrect.Bottom - textPaint.FontMetrics.Ascent;
                                        if (_isCommandHovering && targetrect.Contains(_commandHoverLocation))
                                            paint.ColorFilter = UIUtils.HighlightColorFilter;
                                        else
                                            paint.ColorFilter = null;
                                        if (useFilter)
                                        {
                                            textPaint.Color = paint.Color = notInFilter ? nonFilteredColor : SKColors.White;
                                        }
                                        canvas.DrawImage(usedBitmap, targetrect
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , paint);
                                        textPaint.DrawTextOnCanvas(canvas, usedButtonItem.Text, text_x, text_y, SKTextAlign.Center);
                                        if (useKeyboardShortcuts && usedButtonItem.MappedGHCommand > 0 && !string.IsNullOrEmpty(usedButtonItem.ShortcutText))
                                        {
                                            float kbsc_text_x = text_x = (targetrect.Left + targetrect.Right) / 2;
                                            float kbsc_text_y = targetrect.Bottom + textPaint.FontSpacing - textPaint.FontMetrics.Ascent * GHConstants.KeyboardShortcutRelativeFontSize;
                                            textPaint.Color = SKColors.Gray;
                                            textPaint.TextSize = textSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                            textPaint.DrawTextOnCanvas(canvas, usedButtonItem.ShortcutText, kbsc_text_x, kbsc_text_y, SKTextAlign.Center);
                                            textPaint.TextSize = textSize;
                                            textPaint.Color = SKColors.White;
                                        }
                                        if (useSingleCommandPage)
                                        {
                                            GHApp._moreBtnList[listIdx] = new GHCommandButtonRect(new SKRect(targetrect.Left, targetrect.Top, targetrect.Right, targetrect.Bottom + textPaint.FontMetrics.Descent), usedButtonItem, usedBitmap, usedWiz);
                                        }
                                    }
                                    pos_j++;
                                }
                                if (stopLoop)
                                    break;
                            }
                        }
                        if (stopLoop)
                            break;
                    }

                    lockTaken = false;
                    if (useSingleCommandPage)
                    {
                        try
                        {
                            Monitor.TryEnter(_cmdRectLock, ref lockTaken);
                            if (lockTaken)
                            {
                                _localMoreBtnList.Clear();
                                _localMoreBtnList.AddRange(GHApp._moreBtnList);
                            }
                        }
                        finally
                        {
                            if (lockTaken)
                                Monitor.Exit(_cmdRectLock);
                        }
                        lockTaken = false;
                    }
                }

                if (ShowFPS)
                {
                    float textscale = UIUtils.CalculateTextScale();
                    float landscapeMultiplier = UIUtils.CalculateStatusBarFontSizeMultiplier(MainCanvasView.ThreadSafeWidth, MainCanvasView.ThreadSafeHeight);
                    float statusBarTextScale = landscapeMultiplier * textscale;
                    textPaint.TextSize = GHConstants.StatusBarBaseFontSize * statusBarTextScale;
                    float target_scale = textPaint.FontSpacing / Math.Max(1,GHApp._statusWizardBitmap.Height); // All are 64px high
                    if (target_scale == 0f)
                        target_scale = 1f;
                    float target_width = target_scale * GHApp._fpsBitmap.Width;
                    float target_height = target_scale * GHApp._fpsBitmap.Height;
                    float curx = canvaswidth - target_width - 24 * target_scale;
                    float cury = 16 * target_scale;
                    SKRect statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                    canvas.DrawImage(GHApp._fpsBitmap, statusDest
#if GNH_MAUI
                    , SKSamplingOptions.Default
#endif
                    );

                    string drawtext;
                    //lockTaken = false;
                    ////lock (_fpslock)
                    //try
                    //{
                    //    Monitor.TryEnter(_fpslock, ref lockTaken);
                    //    if (lockTaken)
                    //    {
                    //        _commandFps = _fps;
                    //    }
                    //}
                    //finally
                    //{
                    //    if (lockTaken)
                    //        Monitor.Exit(_fpslock);
                    //}
                    //lockTaken = false;

                    drawtext = string.Format("{0:0.0}", FPS);

                    const int topMargin = 4, bottomMargin = 16;
                    textPaint.Color = SKColors.White;
                    textPaint.TextSize = GHConstants.StatusBarDifFontSize * statusBarTextScale;
                    //textPaint.TextAlign = SKTextAlign.Center;
                    float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                    float fsize = textPaint.FontSpacing;
                    float vpadding = (vsize - fsize) / 2;
                    SKPoint drawpoint = new SKPoint(curx + target_width / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                    textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);
                    //textPaint.TextAlign = SKTextAlign.Left;
                    textPaint.TextSize = GHConstants.StatusBarBaseFontSize * statusBarTextScale;
                }
            }
            if (Interlocked.Increment(ref _commandFPSCounterValue) == long.MaxValue)
                Interlocked.Exchange(ref _commandFPSCounterValue, 0L);
            //lock (_commandFPSCounterLock)
            //{
            //    _commandFPSCounterValue++;
            //    if (_commandFPSCounterValue < 0)
            //        _commandFPSCounterValue = 0;
            //}

            canvas.Flush();
        }

        private readonly object _cmdRectLock = new object();
        public List<GHCommandButtonRect> _localMoreBtnList = new List<GHCommandButtonRect>(GHConstants.DefaultMoreButtonListSize);

        private void CommandCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            SKRect btnRect = CmdBtnMatrixRect;
            float btnMatrixStart = btnRect.Top;
            float btnMatrixEnd = btnRect.Bottom;
            float btnMatrixWidth = btnRect.Width;
            float btnMatrixHeight = btnRect.Height;
            //SKSize canvassize = CommandCanvas.ThreadSafeCanvasSize;
            //float canvaswidth = canvassize.Width;
            //float canvasheight = canvassize.Height;
            float canvaswidth;
            float canvasheight;
            lock (_savedCommandCanvasLock)
            {
                canvaswidth = _savedCommandCanvasWidth;
                canvasheight = _savedCommandCanvasHeight;
            }

            float scale = canvaswidth / Math.Max(1f, (float)CommandCanvas.ThreadSafeWidth);
            bool isLandscape = canvaswidth > canvasheight;

            lock (_cmdRectLock)
            {
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedCommandSender = null;
                        _savedCommandEventArgs = null;
                        _savedCommandTimeStamp = DateTime.Now;

                        if (CommandTouchDictionary.ContainsKey(e.Id))
                            CommandTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            CommandTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        if (CommandTouchDictionary.Count > 1)
                            _commandTouchMoved = true;
                        else
                        {
                            _savedCommandSender = sender;
                            _savedCommandEventArgs = e;
                            _commandChangedPage = false;
                        }

                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = CommandTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res && !_commandChangedPage)
                            {
                                SKPoint anchor = entry.Location;
                                SKPoint origanchor = entry.OriginalLocation;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (diffX == float.NaN || diffY == float.NaN)
                                    break;
                                //float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));
                                float xdist = (float)Math.Abs(diffX);
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                int cmdPage = MoreCmdPage;
                                float cmdOffset = MoreCmdOffsetX;

                                if (CommandTouchDictionary.Count == 1)
                                {
                                    if (xdist > 25 || elapsedms > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        /* Just one finger */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            int minpage = EnableWizardMode ? 0 : 1;
                                            int maxpage = CurrentMoreButtonPageMaxNumber - 1;
                                            cmdOffset += diffX;
                                            if(cmdPage == minpage && cmdOffset > 0)
                                                MoreCmdOffsetX = cmdOffset = 0;
                                            else if (cmdPage == maxpage && cmdOffset < 0)
                                                MoreCmdOffsetX = cmdOffset = 0;
                                            else
                                                MoreCmdOffsetX = cmdOffset;


                                            CommandTouchDictionary[e.Id].Location = e.Location;
                                            _commandTouchMoved = true;
                                            _savedCommandTimeStamp = DateTime.Now;
                                        }
                                    }
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedCommandSender = null;
                            _savedCommandEventArgs = null;
                            _savedCommandTimeStamp = DateTime.Now;
                            _commandChangedPage = false;

                            TouchEntry entry;
                            bool res = CommandTouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                float swipelengththreshold = 30;

                                SKPoint origanchor = entry.OriginalLocation;

                                float origdiffX = e.Location.X - origanchor.X;
                                float origdiffY = e.Location.Y - origanchor.Y;
                                int cmdPage = MoreCmdPage;
                                float cmdOffset = MoreCmdOffsetX;

                                if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_commandTouchMoved)
                                {
                                    /* Normal click */
                                    /* Select command here*/
                                    GHCommandButtonItem cbi = null;
                                    int cbi_cmd = 0;
                                    if (GHApp.UseSingleMoreCommandsPage)
                                    {
                                        for(int i= 0; i < _localMoreBtnList.Count; i++)
                                        {
                                            GHCommandButtonRect rect = _localMoreBtnList[i];
                                            if (rect.CommandButtonItem != null && rect.Rect.Contains(e.Location))
                                            {
                                                cbi = rect.CommandButtonItem;
                                                cbi_cmd = cbi.MappedGHCommand;
                                                break;
                                            }
                                        }
                                    }
                                    else
                                    {
                                        int used_btnHeight = GHConstants.MoreButtonsPerColumn;
                                        int usedButtonsPerRow = isLandscape ? used_btnHeight : GHConstants.MoreButtonsPerRow;
                                        int usedButtonsPerColumn = isLandscape ? GHConstants.MoreButtonsPerRow : used_btnHeight;
                                        float btnAreaWidth = Math.Max(0.01f, btnMatrixWidth / usedButtonsPerRow);
                                        float btnAreaHeight = Math.Max(0.01f, btnMatrixHeight / usedButtonsPerColumn);
                                        int btnX = (int)((e.Location.X - MoreCmdOffsetX) / btnAreaWidth);
                                        int btnY = (int)((e.Location.Y - btnMatrixStart) / btnAreaHeight);

                                        if (e.Location.Y >= btnMatrixStart && e.Location.Y <= btnMatrixEnd
                                            && e.Location.X - MoreCmdOffsetX >= 0 && e.Location.X - MoreCmdOffsetX <= canvaswidth
                                            && btnX >= 0 && btnX < usedButtonsPerRow && btnY >= 0 && btnY < usedButtonsPerColumn)
                                        {
                                            int i, j;
                                            if (isLandscape)
                                            {
                                                i = btnY;
                                                j = btnX;
                                            }
                                            else
                                            {
                                                i = btnX;
                                                j = btnY;
                                            }

                                            int page = MoreCmdPage;
                                            cbi = GHApp._moreBtnMatrix[page, i, j];
                                            if (cbi != null)
                                                cbi_cmd = cbi.MappedGHCommand;
                                        }
                                    }

                                    if (cbi != null)
                                    {
                                        if (cbi_cmd >= 0)
                                            GenericButton_Clicked(CommandCanvas, e, cbi_cmd);
                                        else
                                            ExecuteCommandButtonCommand(cbi_cmd);

                                        /* Hide the canvas */
                                        CommandCanvas_Pressed(sender, e);
                                    }
                                }
                                else if (elapsedms <= GHConstants.SwipeTimeThreshold && Math.Abs(origdiffX) > swipelengththreshold)
                                {
                                    /* It is a swipe */
                                    if (origdiffX > swipelengththreshold)
                                    {
                                        if (cmdPage > (EnableWizardMode ? 0 : 1))
                                        {
                                            MoreCmdPage = cmdPage - 1;
                                            MoreCmdOffsetX = cmdOffset - btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                    else if (origdiffX < -swipelengththreshold)
                                    {
                                        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                                        {
                                            MoreCmdPage = cmdPage + 1;
                                            MoreCmdOffsetX = cmdOffset + btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                }
                                else
                                {
                                    if (cmdOffset > btnMatrixWidth / 2)
                                    {
                                        if (cmdPage > (EnableWizardMode ? 0 : 1))
                                        {
                                            MoreCmdPage = cmdPage - 1;
                                            MoreCmdOffsetX = cmdOffset - btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                    else if (cmdOffset < -btnMatrixWidth / 2)
                                    {
                                        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                                        {
                                            MoreCmdPage = cmdPage + 1;
                                            MoreCmdOffsetX = cmdOffset + btnMatrixWidth;
                                            UpdateMoreNextPrevButtonVisibility(true, true);
                                        }

                                        _commandChangedPage = true;
                                    }
                                }

                                if (CommandTouchDictionary.ContainsKey(e.Id))
                                {
                                    TouchEntry removedEntry;
                                    CommandTouchDictionary.TryRemove(e.Id, out removedEntry);
                                }
                                else
                                    CommandTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                                if (CommandTouchDictionary.Count == 0)
                                    _commandTouchMoved = false;
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        /* A cancel is reported for one pointer only; it ends the whole gesture */
                        ResetCommandCanvasTouchState();
                        e.Handled = true;
                        break;
                    case SKTouchAction.Exited:
                        break;
                    case SKTouchAction.WheelChanged:
                        break;
                    default:
                        break;
                }
            }
        }

        private void CommandCanvas_Pressed(object sender, EventArgs e)
        {
            MoreCommandsGrid.IsVisible = false;
            MoreCommandsFilterEntry.Unfocus();
            MoreCommandsFilterEntry.IsVisible = false;
            MoreCommandsFilterEntry.IsEnabled = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            UpdateMoreNextPrevButtonVisibility(true, true);
            StopCommandCanvasAnimation();
            AppUtils.CollectGarbagePlatformDependent();
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }

        private void CommandCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (e.MouseWheelDelta > 0)
            {
                MorePreviousButton_BtnClicked(sender, EventArgs.Empty);
            }
            else if (e.MouseWheelDelta < 0)
            {
                MoreNextButton_BtnClicked(sender, EventArgs.Empty);
            }
        }

        private readonly object _commandHighlightLock = new object();
        private bool _isCommandHovering = false;
        private SKPoint _commandHoverLocation = new SKPoint();

        private void CommandCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            lock(_commandHighlightLock)
            {
                _commandHoverLocation = e.Location;
                switch (e.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _isCommandHovering = true;
                        break;
                    case SKTouchAction.Exited:
                    case SKTouchAction.Cancelled:
                        _isCommandHovering = false;
                        break;
                }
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

        //private readonly object _tipLock = new object();
        private int _shownTip = -1;
        public int ShownTip { get { return Interlocked.CompareExchange(ref _shownTip, 0, 0); } set { Interlocked.Exchange(ref _shownTip, value); } } // { get { int val; lock (_tipLock) { val = _shownTip; } return val; } set { lock (_tipLock) { _shownTip = value; } } }
        private bool _blockingTipView = true;
        private SKRect _tipPaintLocalHealthRect;
        private SKRect _tipPaintLocalManaRect;

        private void TipView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;

            canvas.Clear(SKColors.Transparent);

            /* _tipTextPaint is disposed after the canvases shut down, and on Windows the handler stays connected */
            if (CanvasViewsShutDown)
                return;

            {
                GHSkiaFontPaint textPaint = _tipTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                float canvaswidth = e.Info.Width; // MainCanvasView.CanvasSize.Width;
                float canvasheight = e.Info.Height; // MainCanvasView.CanvasSize.Height;
                bool landscape = (canvaswidth > canvasheight);
                float maincanvaswidth = 0;
                float maincanvasheight = 0;
                lock (_savedCanvasLock)
                {
                    maincanvaswidth = _savedCanvasWidth;
                    maincanvasheight = _savedCanvasHeight;
                }

                bool lockTaken = false;
                try
                {
                    Monitor.TryEnter(_uiRectLock, ref lockTaken);
                    if (lockTaken)
                    {
                        _tipPaintLocalHealthRect = _uiHealthRect;
                        _tipPaintLocalManaRect = _uiManaRect;
                    }
                }
                finally
                {
                    if (lockTaken)
                        Monitor.Exit(_uiRectLock);
                }
                lockTaken = false;

                float xscale = maincanvaswidth <= 0 || canvaswidth <= 0 ? 1.0f : canvaswidth / maincanvaswidth;
                float yscale = maincanvasheight <= 0 || canvasheight <= 0 ? 1.0f : canvasheight / maincanvasheight;

                float tx = 0, ty = 0;
                SKRect bounds = new SKRect();
                textPaint.Color = SKColors.White;

                string str = "TestText";
                textPaint.Typeface = GHApp.LatoRegular;
                textPaint.TextSize = 36;
                textPaint.MeasureText(str, ref bounds);
                float fontsize = Math.Min(48, 36 * 0.18f / Math.Max(0.01f, (bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)))));

                str = "This is an explanation.";
                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = 36;
                textPaint.MeasureText(str, ref bounds);
                float centerfontsize = Math.Min(72, 36 * 0.62f / Math.Max(0.01f, (bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)))));

                float scale_canvas = 1.0f;
                float target_scale_canvas = 1.0f;
                float mult_canvas = 1.0f;
                float prev_bottom = 0;
                float sbheight = yscale * UIUtils.CalculateStatusBarSkiaHeight(MainCanvasView.ThreadSafeWidth, MainCanvasView.ThreadSafeHeight); // GetStatusBarSkiaHeightEx(MainCanvasView.Width, MainCanvasView.Height, DesktopButtons, UseSimpleCmdLayout);
                SKRect statusBarCenterRect = new SKRect(canvaswidth / 2 - sbheight / 2, 0, canvaswidth / 2 + sbheight / 2, sbheight);
                string decsep = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
                if (string.IsNullOrWhiteSpace(decsep))
                    decsep = ".";

                switch (ShownTip)
                {
                    case 0:
                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.ARChristyTypeface;
                        str = "Welcome to GnollHack";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = canvasheight / 2 - bounds.Height / 2;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Gold;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

                        prev_bottom = ty + textPaint.FontMetrics.Descent;

                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.UnderwoodTypeface;
                        str = "Let's review the user interface";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = prev_bottom - textPaint.FontMetrics.Ascent * 1.2f;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.White;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                    case 1:
                        PaintTipButton(canvas, textPaint, GameMenuButton, "This opens the main menu.", "Main Menu" + (GHApp.ShowKeyboardShortcuts ? " (" + GHConstants.GameMenuKeyboardShortcut.ToString() + ")" : ""), 1.5f, centerfontsize, fontsize, false, -0.15f, 0, canvaswidth, canvasheight);
                        break;
                    case 2:
                        PaintTipButton(canvas, textPaint, ESCButton, "This cancels any command.", "Escape Button" + (GHApp.ShowKeyboardShortcuts ? " (ESC)" : ""), 1.5f, centerfontsize, fontsize, false, -1.5f, 0, canvaswidth, canvasheight);
                        break;
                    case 3:
                        PaintTipButton(canvas, textPaint, ToggleAutoCenterModeButton, "This toggles auto-center on player.", "Map Auto-Center", 1.5f, centerfontsize, fontsize, false, -1.5f, 0, canvaswidth, canvasheight);
                        break;
                    case 4:
                        PaintTipButton(canvas, textPaint, ToggleZoomMiniButton, GHApp.ShowKeyboardShortcuts ? "Toggle via decimal and 0 on number pad." : "This zoom shows the entire level.", "Minimap" +(GHApp.ShowKeyboardShortcuts ? " (NumPad " + decsep + ")" : ""), 1.5f, centerfontsize, fontsize, false, landscape ? -0.15f : -0.5f, landscape ? 0 : 1.5f, canvaswidth, canvasheight);
                        break;
                    case 5:
                        PaintTipButton(canvas, textPaint, ToggleZoomAlternateButton, "This is the secondary zoom.", "Alternative Zoom", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, 0, canvaswidth, canvasheight);
                        break;
                    case 6:
                        PaintTipButton(canvas, textPaint, LookModeButton, "This allows you to inspect the map.", "Look Mode", 1.5f, centerfontsize, fontsize, false, -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 7:
                        PaintTipButton(canvas, textPaint, ToggleTravelModeButton, "Use this to set how you move around.", "Travel Mode", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 8:
                        PaintTipButton(canvas, textPaint, ToggleIgnoreModeButton, "This toggles stopping at items.", "Ignore Stopping", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 9:
                        PaintTipButton(canvas, textPaint, ToggleAutoDigButton, "This toggles auto-dig on and off.", "Auto-Dig", 1.5f, centerfontsize, fontsize, false, landscape ? -1.5f : -0.15f, landscape ? -0.5f : 0, canvaswidth, canvasheight);
                        break;
                    case 10:
                        PaintTipButtonByRect(canvas, textPaint, statusBarCenterRect, "You can " + AppUtils.GetClickTapWord(false, false) + " the status bar.", "Open status screen", 1.0f, centerfontsize, fontsize, false, -0.15f, 1.0f, canvaswidth, canvasheight, 1.0f, 1.0f);
                        break;
                    case 11:
                        PaintTipButton(canvas, textPaint, DesktopButtons ? lRowAbilitiesButton : lAbilitiesButton, DesktopButtons ? "Some commands are specially located." : "Some commands do not have buttons.", "Character status" + 
                            (GHApp.ShowKeyboardShortcuts ? " (" + GHUtils.ConstructShortcutText(DesktopButtons ? lRowAbilitiesButton : lAbilitiesButton) + ")" : ""), 
                            1.0f, centerfontsize, fontsize, true, 0.15f, DesktopButtons ? -1.0f : 1.0f, canvaswidth, canvasheight);
                        break;
                    case 12:
                        PaintTipButton(canvas, textPaint, DesktopButtons ? lRowWornItemsButton : lWornItemsButton, AppUtils.GetClickTapWord(true, false) + " here to access worn items.", "Worn Equipment" +
                            (GHApp.ShowKeyboardShortcuts ? " (" + GHUtils.ConstructShortcutText(DesktopButtons ? lRowWornItemsButton : lWornItemsButton) + ")" : ""),
                            1.0f, centerfontsize, fontsize, false, landscape ? -2.0f : -0.5f, DesktopButtons ? -2.0f : 2.0f, canvaswidth, canvasheight);
                        break;
                    case 13:
                        PaintTipButton(canvas, textPaint, ToggleMessageNumberButton, "", AppUtils.GetClickTapWord(true, false) + " here to see more messages", 1.0f, centerfontsize, fontsize, true, 0.5f, -1.0f, canvaswidth, canvasheight);
                        break;
                    case 14:
                        PaintTipButtonByRect(canvas, textPaint, _tipPaintLocalHealthRect, AppUtils.GetClickTapWord(true, true) + " shows your maximum health.", "Health Orb", 1.1f, centerfontsize, fontsize, true, 0.15f, 0.0f, canvaswidth, canvasheight, xscale, yscale);
                        break;
                    case 15:
                        PaintTipButtonByRect(canvas, textPaint, _tipPaintLocalManaRect, AppUtils.GetClickTapWord(true, true) + " reveals your maximum mana.", "Mana Orb", 1.1f, centerfontsize, fontsize, true, 0.15f, 0.0f, canvaswidth, canvasheight, xscale, yscale);
                        break;
                    case 16:
                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.ARChristyTypeface;
                        str = "You are all set";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = canvasheight / 2 - bounds.Height / 2;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Gold;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

                        prev_bottom = ty + textPaint.FontMetrics.Descent;

                        textPaint.TextSize = 36;
                        textPaint.Typeface = GHApp.UnderwoodTypeface;
                        str = AppUtils.GetClickTapWord(true, false) + " to start playing";
                        textPaint.MeasureText(str, ref bounds);
                        scale_canvas = bounds.Width / Math.Max(1f, Math.Min(canvaswidth, canvasheight)); //Math.Max(bounds.Width / canvaswidth, bounds.Height / canvasheight);
                        target_scale_canvas = 0.8f;
                        mult_canvas = target_scale_canvas / scale_canvas;
                        textPaint.TextSize = textPaint.TextSize * mult_canvas;
                        textPaint.MeasureText(str, ref bounds);
                        tx = canvaswidth / 2 - bounds.Width / 2;
                        ty = prev_bottom - textPaint.FontMetrics.Ascent * 1.2f;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.Black;
                        textPaint.MaskFilter = _blur;
                        textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = SKColors.White;
                        textPaint.MaskFilter = null;
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                    default:
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        break;
                }
            }
            canvas.Flush();
        }

        private SKRect _tipTouchLocalHealthRect;
        private SKRect _tipTouchLocalManaRect;

        private void TipView_Touch(object sender, SKTouchEventArgs e)
        {
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _tipTouchLocalHealthRect = _uiHealthRect;
                    _tipTouchLocalManaRect = _uiManaRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }
            lockTaken = false;

            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    e.Handled = true;
                    break;
                case SKTouchAction.Pressed:
                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    e.Handled = true;
                    break;
                case SKTouchAction.Released:
                    ShownTip++;
                    if (ShownTip == 5 && !ShowAltZoomButton)
                        ShownTip++;
                    if (ShownTip == 7 && !ShowTravelModeButton)
                        ShownTip++;
                    if (ShownTip == 8 && !ShowIgnoreStoppingButton)
                        ShownTip++;
                    if (ShownTip == 9 && !ShowAutoDigButton)
                        ShownTip++;
                    if (ShownTip == 14 && _tipTouchLocalHealthRect.Width == 0)
                        ShownTip++;
                    if (ShownTip == 15 && _tipTouchLocalManaRect.Width == 0)
                        ShownTip++;
                    TipView.InvalidateSurface();
                    if (ShownTip >= 17 - (_blockingTipView ? 0 : 1))
                    {
                        TipView.IsVisible = false;
                        ShownTip = -1;
                        GHApp.GUITipsShown = true;
                        try
                        {
                            Preferences.Set("GUITipsShown", true);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                        if (_blockingTipView)
                        {
                            GHGame curGame = GHApp.CurrentGHGame;
                            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowGUITips));
                        }
                    }
                    e.Handled = true;
                    break;
                case SKTouchAction.Cancelled:
                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    e.Handled = true;
                    break;
                case SKTouchAction.WheelChanged:
                    e.Handled = true;
                    break;
                default:
                    break;
            }
        }

#if GNH_MAUI
        public SKRect GetViewScreenRect(Microsoft.Maui.Controls.VisualElement view)
#else
        public SKRect GetViewScreenRect(Xamarin.Forms.VisualElement view)
#endif
        {
            //float canvaswidth = MainCanvasView.CanvasSize.Width;
            //float canvasheight = MainCanvasView.CanvasSize.Height;
            float scale = GHApp.DisplayDensity;

            double screenCoordinateX = view.X;
            double screenCoordinateY = view.Y;
            // Get the view's parent (if it has one...)
            if (view.Parent.GetType() != typeof(App))
            {
#if GNH_MAUI
                Microsoft.Maui.Controls.VisualElement parent = (Microsoft.Maui.Controls.VisualElement)view.Parent;
#else
                Xamarin.Forms.VisualElement parent = (Xamarin.Forms.VisualElement)view.Parent;
#endif
                // Loop through all parents
                while (parent != null)
                {
                    screenCoordinateX += parent.X;
                    screenCoordinateY += parent.Y;

                    // If the parent of this parent isn't the app itself, get the parent's parent.
#if GNH_MAUI
                    if (parent.Parent == null || parent.Parent.GetType() == typeof(Microsoft.Maui.Controls.Window))
                        parent = null;
                    else
                        parent = (Microsoft.Maui.Controls.VisualElement)parent.Parent;
#else
                    if (parent.Parent.GetType() == typeof(App))
                        parent = null;
                    else
                        parent = (Xamarin.Forms.VisualElement)parent.Parent;
#endif
                }
            }
            float relX = (float)(screenCoordinateX * scale); // / MainCanvasView.Width) * canvaswidth;
            float relY = (float)(screenCoordinateY * scale); // / MainCanvasView.Height) * canvasheight;
            float relWidth = (float)(StandardMeasurementButton.ThreadSafeWidth * scale); // / MainCanvasView.Width) * canvaswidth;
            float relHeight = (float)(StandardMeasurementButton.ThreadSafeHeight * scale); // / MainCanvasView.Height) * canvasheight;

            SKRect res = new SKRect(relX, relY, relX + relWidth, relY + relHeight);
            return res;
        }

        public SKRect GetThreadSafeViewScreenRect(IThreadSafeView view)
        {
            //float canvaswidth = MainCanvasView.CanvasSize.Width;
            //float canvasheight = MainCanvasView.CanvasSize.Height;
            float scale = GHApp.DisplayDensity;

            double screenCoordinateX = view.ThreadSafeX;
            double screenCoordinateY = view.ThreadSafeY;
            // Get the view's parent (if it has one...)
            var viewThreadSafeParent = view.ThreadSafeParent;
            if (viewThreadSafeParent != null && viewThreadSafeParent.TryGetTarget(out IThreadSafeView parent))
            {
                if (!(parent is App))
                {
                    // Loop through all parents
                    while (parent != null)
                    {
                        screenCoordinateX += parent.ThreadSafeX;
                        screenCoordinateY += parent.ThreadSafeY;

                        // If the parent of this parent isn't the app itself, get the parent's parent.
                        var parentThreadSafeParent = parent.ThreadSafeParent;
                        if (parentThreadSafeParent == null || !parentThreadSafeParent.TryGetTarget(out parent))
                            parent = null;
                        else if (parent is App)
                            parent = null;
#if GNH_MAUI
                        else if (parent is Microsoft.Maui.Controls.Window)
                            parent = null;
#endif
                    }
                }
            }

            float relX = (float)(screenCoordinateX * scale); // / MainCanvasView.Width) * canvaswidth;
            float relY = (float)(screenCoordinateY * scale); // / MainCanvasView.Height) * canvasheight;
            float relWidth = (float)(StandardMeasurementButton.ThreadSafeWidth * scale); // / MainCanvasView.Width) * canvaswidth;
            float relHeight = (float)(StandardMeasurementButton.ThreadSafeHeight * scale); // / MainCanvasView.Height) * canvasheight;

            SKRect res = new SKRect(relX, relY, relX + relWidth, relY + relHeight);
            return res;
        }

        public void PaintTipButton(SKCanvas canvas, GHSkiaFontPaint textPaint, IThreadSafeView view,
//#if GNH_MAUI
//            Microsoft.Maui.Controls.VisualElement view,
//#else
//            Xamarin.Forms.VisualElement view, 
//#endif
            string centertext, string boxtext, float radius_mult, float centertextfontsize, float boxfontsize, bool linefromright, float lineoffsetx, float lineoffsety, float canvaswidth, float canvasheight)
        {
            SKRect viewrect = GetThreadSafeViewScreenRect(view);
            SKRect tiprect = GetThreadSafeViewScreenRect(TipView);
            SKRect adjustedrect = new SKRect(viewrect.Left - tiprect.Left, viewrect.Top - tiprect.Top, viewrect.Right - tiprect.Left, viewrect.Bottom - tiprect.Top);
            PaintTipButtonByRect(canvas, textPaint, adjustedrect, centertext, boxtext, radius_mult, centertextfontsize, boxfontsize, linefromright, lineoffsetx, lineoffsety, canvaswidth, canvasheight, 1.0f, 1.0f);
        }

        public void PaintTipButtonByRect(SKCanvas canvas, GHSkiaFontPaint textPaint, SKRect viewrect, string centertext, string boxtext, float radius_mult, float centertextfontsize, float boxfontsize, bool linefromright, float lineoffsetx, float lineoffsety, float canvaswidth, float canvasheight, float xscale, float yscale)
        {
            float tx = 0, ty = 0;
            SKRect bounds = new SKRect();
            float padding = 0.0f;
            float relX = 0;
            float relY = 0;
            float relWidth = 0;
            float relHeight = 0;
            SKRect rect = new SKRect();
            string str;
            float usedoffsetx = 0;
            float usedoffsety = 0;
            float usedboxwidth = 0;
            float usedboxheight = 0;
            float usedboxpadding = 0;
            float usedlinestartoffset = 0;

            textPaint.TextSize = centertextfontsize;
            textPaint.Typeface = GHApp.UnderwoodTypeface;
            str = centertext;
            textPaint.MeasureText(str, ref bounds);
            tx = canvaswidth / 2 - bounds.Width / 2;
            ty = canvasheight / 2 - bounds.Height / 2;
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = SKColors.Black;
            textPaint.MaskFilter = _blur;
            textPaint.DrawTextOnCanvas(canvas, str, tx + textPaint.TextSize / 15, ty + textPaint.TextSize / 15);
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = SKColors.White;
            textPaint.MaskFilter = null;
            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

            relX = viewrect.Left * xscale;
            relY = viewrect.Top * yscale;
            relWidth = viewrect.Width * xscale;
            relHeight = viewrect.Height * yscale;

            textPaint.Typeface = GHApp.LatoRegular;
            textPaint.TextSize = boxfontsize;
            str = boxtext;
            textPaint.MeasureText(str, ref bounds);

            usedoffsetx = relWidth * lineoffsetx;
            usedoffsety = relHeight * lineoffsety;
            usedboxpadding = bounds.Height * 0.75f;
            usedboxwidth = bounds.Width + usedboxpadding * 2;
            usedboxheight = bounds.Height + usedboxpadding * 2;
            usedlinestartoffset = linefromright  ? relWidth / 2 * radius_mult  : - relWidth / 2 * radius_mult;

            tx = relX + relWidth / 2;
            ty = relY + relHeight / 2;
            textPaint.Color = SKColors.Red;
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = relWidth / 15;
            canvas.DrawCircle(tx, ty, relWidth / 2 * radius_mult, textPaint.Paint);
            textPaint.StrokeWidth = relWidth / 15;
            canvas.DrawLine(tx + usedlinestartoffset + usedoffsetx, ty + usedoffsety, tx + usedlinestartoffset, ty, textPaint.Paint);
            textPaint.Color = SKColors.DarkRed;
            textPaint.Style = SKPaintStyle.Fill;
            rect = new SKRect(tx + usedoffsetx + usedlinestartoffset - (linefromright ? 0 : usedboxwidth),
                ty + usedoffsety - usedboxheight / 2,
                tx + usedoffsetx + usedlinestartoffset + (linefromright ? usedboxwidth : 0),
                ty + usedoffsety + usedboxheight / 2);
            canvas.DrawRect(rect, textPaint.Paint);
            textPaint.Color = SKColors.Red;
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = relWidth / 25;
            canvas.DrawRect(rect, textPaint.Paint);

            padding = (rect.Width - bounds.Width) / 2;
            textPaint.Color = SKColors.White;
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.DrawTextOnCanvas(canvas, str, rect.Left + padding, ty + usedoffsety + (textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent) / 2 - textPaint.FontMetrics.Ascent);
        }

        public async Task ReportPanic(string text)
        {
            if (!PlayingReplay)
            {
                bool answer = await AppUtils.DisplayMessageBox(this, "Panic", (text != null ? text : "GnollHack has panicked. See the Panic Log.") +
                    "\nDo you want to report the panic and send a crash report to help the developer fix the cause? This will create a zip archive of the files in your game directory and ask it to be shared further.",
                    "Yes", "No");

                if (answer)
                {
                    await AppUtils.CreateCrashReport(this);
                }
                _mainPage.EnqueuePost(new GHPost(0, false, (int)diagnostic_data_types.DIAGNOSTIC_DATA_PANIC, 0, text, null, answer));
            }
            else
            {
                await AppUtils.DisplayMessageBox(this, "Panic (Replay: Press OK)", (text != null ? text : "GnollHack has panicked. See the Panic Log."), "OK");
            }

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Panic));
        }

        public async Task ShowMessage(string title, string text)
        {
            await AppUtils.DisplayMessageBox(this, title != null ? title : "Message", text != null ? text : "No message.", "OK");

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Message));
        }

        public async Task YnConfirmation(string title, string text, string accept, string cancel)
        {
            bool res = await AppUtils.DisplayMessageBox(this, title != null ? title : "Confirmation", text != null ? text : "Confirm?",
                accept != null ? accept : "Yes", cancel != null ? cancel : "No");

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.YnConfirmation, res));
        }

        public async Task ReportCrashDetected()
        {
            if(GHApp.InformAboutCrashReport && !PlayingReplay)
            {
                bool introDisplayed = false;
                string intro = "A crashed game has been detected. GnollHack will attempt to restore this game." + Environment.NewLine + Environment.NewLine;
                bool answer;
#if !SENTRY
                if (!GHApp.PostingDiagnosticData)
                {
                    introDisplayed = true;
                    answer = await AppUtils.DisplayMessageBox(this, "Crash Detected", intro + "Do you want to switch sending diagnostic data on? This will report any panic to the development team and send basic data on your the state of your device upon each such panic." 
                        //+ (GHApp.IsiOS ? Environment.NewLine + Environment.NewLine + "Further, to enable us to get information on crashes, please make sure that Share With App Developers is switched on in the Settings app under Privacy & Security > Analytics & Improvements." : "") 
                        + (UseMainGLCanvas ? Environment.NewLine + Environment.NewLine + "If the problem persists, try switching GPU Acceleration off in Settings." : ""), "Yes", "No");
                    if (answer)
                    {
                        GHApp.PostingDiagnosticData = true;
                        try
                        {
                            Preferences.Set("PostingDiagnosticData", true);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                    }
                }
#endif
                answer = await AppUtils.DisplayMessageBox(this, introDisplayed ? "Send Crash Report?" : "Crash Detected", (!introDisplayed ? intro : "")+ "Do you want to create a crash report? This will create a zip archive of the files in your game directory and ask it to be shared further.", "Yes", "No");
                if (answer)
                {
                    await AppUtils.CreateCrashReport(this);
                }
            }

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.CrashReport));
        }

        private void GetLineEntryText_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (PlayingReplay)
                return;
            if (GetLineAutoComplete.IsVisible)
                UpdateGetLineAutoComplete();
        }

        private void GetLineEntryText_Completed(object sender, EventArgs e)
        {
            /* The on-screen keyboard's Enter closes the keyboard itself */
            GHScreenKeyboard.MarkClosed();
            if (PlayingReplay)
                return;
            if (GetLineGrid.IsVisible && GetLineOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                GetLineOkButton_Clicked(sender, e);
            }
        }


#if GNH_MAUI
        private void GetLineAutoCompleteTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void GetLineAutoCompleteTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;
            if(GetLineAutoComplete.Text != "")
            {
                GetLineEntryText.Text = GetLineAutoComplete.Text;
            }
        }

        private void UpdateGetLineAutoComplete()
        {
            if(_getLineStyle == (int)getline_types.GETLINE_EXTENDED_COMMAND)
            {
                if (string.IsNullOrEmpty(GetLineEntryText.Text))
                {
                    GetLineAutoComplete.Text = "";
                    return;
                }

                if (ExtendedCommands == null)
                    return;

                string searchstring = GetLineEntryText.Text.ToLower();
                for (int i = 0; i < ExtendedCommands.Count; i++)
                {
                    string command = ExtendedCommands[i];
                    if (command == null)
                        break;
                    if (command.ToLower().StartsWith(searchstring))
                    {
                        GetLineAutoComplete.Text = command;
                        break;
                    }
                }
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

        public void DoUpdateButtonShortcutLabels()
        {
            SkillsKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand('S'));
            PolearmKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('P')));
            PrevWepKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('W')));
            MonsterKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('M')));
            EffectsKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('Z')));
            UpdateButtonShortcutLabels(RootGrid);
        }

        private void UpdateButtonShortcutLabels(View view)
        {
            if (view == null)
                return;

            if (view is Grid)
            {
                Grid grid = (Grid)view;
                foreach (View child in grid.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is StackLayout)
            {
                StackLayout layout = (StackLayout)view;
                foreach (View child in layout.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is AbsoluteLayout)
            {
                AbsoluteLayout layout = (AbsoluteLayout)view;
                foreach (View child in layout.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is LabeledImageButton)
            {
                LabeledImageButton lib = (LabeledImageButton)view;
                lib.ShortcutText = GHUtils.ConstructShortcutText(lib);
            }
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

        private void ResetMenuCanvasTouchState()
        {
            MenuTouchDictionary.Clear();
            _menuTouchMoved = false;
            _savedMenuSender = null;
            _savedMenuEventArgs = null;
            _touchWithinMenuDashboardToggle = false;
            _touchWithinMenuDashboardLogToggle = false;
        }

        private void ResetTextCanvasTouchState()
        {
            TextTouchDictionary.Clear();
            _textTouchMoved = false;
            _savedTextSender = null;
            _savedTextEventArgs = null;
        }

        private void ResetCommandCanvasTouchState()
        {
            CommandTouchDictionary.Clear();
            _commandTouchMoved = false;
            _savedCommandSender = null;
            _savedCommandEventArgs = null;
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

        public void RequestEndReplayFile()
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.EndReplayFile));
        }


        private void ReplayQuitButton_Clicked(object sender, EventArgs e)
        {
            GHApp.StopReplay = true;
            UpdateReplayHeaderLabel();
        }

        private void UpdateReplaySpeedButtons()
        {
            double speed = GHApp.ReplaySpeed;
            ReplayFasterButton.Text = string.Format("{0:0.##}x", speed * 2);
            ReplaySlowerButton.Text = string.Format("{0:0.##}x", speed / 2);
            if(GHApp.ReplaySpeed >= 128)
            {
                ReplayFasterButton.TextColor = GHColors.Gray;
                ReplayFasterButton.IsEnabled = false;
            }
            else
            {
                ReplayFasterButton.TextColor = GHColors.White;
                ReplayFasterButton.IsEnabled = true;
            }
            if (GHApp.ReplaySpeed <= 1.0/128)
            {
                ReplaySlowerButton.TextColor = GHColors.Gray;
                ReplaySlowerButton.IsEnabled = false;
            }
            else
            {
                ReplaySlowerButton.TextColor = GHColors.White;
                ReplaySlowerButton.IsEnabled = true;
            }
            if (_replayControlsLocked)
                ApplyReplayControlsLock();
            UpdateReplayHeaderLabel();
        }

        /* Playback controls other than Quit are locked while a performance suite drives the
           replay; Quit stays available and aborts the suite. UI thread only. */
        private bool _replayControlsLocked = false;

        public void SetReplayControlsLocked(bool locked)
        {
            _replayControlsLocked = locked;
            if (locked)
                ApplyReplayControlsLock();
            else
            {
                ReplayPauseButton.IsEnabled = true;
                ReplayGotoButton.IsEnabled = true;
                ReplayGotoButton.TextColor = GHColors.White;
                ReplayNextButton.IsEnabled = true;
                ReplayNextButton.TextColor = GHColors.White;
                UpdateReplayPauseButton();
                UpdateReplaySpeedButtons();
            }
        }

        /* Set for a game page a performance suite drives: the view is fixed at a canonical state the
           viewer cannot change, and zoom is not saved to Preferences. UI thread only. */
        private bool _performanceSuiteMode = false;

        public void EnterPerformanceSuiteMode()
        {
            _performanceSuiteMode = true;
            SetReplayControlsLocked(true);

            ExitZoomMini();
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            if (MapNoClipMode)
                ToggleAutoCenterModeButton_Clicked(null, null);
            lock (_mapOffsetLock)
            {
                MapFontSize = DefaultMapFontSize;
                MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
                MapFontMiniRelativeSize = 1.0f;
                _mapOffsetX = 0;
                _mapOffsetY = 0;
                _mapMiniOffsetX = 0;
                _mapMiniOffsetY = 0;
            }
            if (ForceAllMessages)
                ForceAllMessages = false;
            ShowExtendedStatusBar = false;
            DebugDashboardCollapsed = false;
            DebugDashboardLogCollapsed = false;
            MenuDashboardCollapsed = false;
            MenuDashboardLogCollapsed = false;

            ToggleZoomMiniButton.IsEnabled = false;
            ToggleZoomAlternateButton.IsEnabled = false;
            ToggleAutoCenterModeButton.IsEnabled = false;
            ToggleZoomMiniButton.Opacity = 0.5;
            ToggleZoomAlternateButton.Opacity = 0.5;
            ToggleAutoCenterModeButton.Opacity = 0.5;
        }

        private void ApplyReplayControlsLock()
        {
            ReplayPauseButton.IsEnabled = false;
            ReplayPauseButton.TextColor = GHColors.Gray;
            ReplaySlowerButton.IsEnabled = false;
            ReplaySlowerButton.TextColor = GHColors.Gray;
            ReplayFasterButton.IsEnabled = false;
            ReplayFasterButton.TextColor = GHColors.Gray;
            ReplayGotoButton.IsEnabled = false;
            ReplayGotoButton.TextColor = GHColors.Gray;
            ReplayNextButton.IsEnabled = false;
            ReplayNextButton.TextColor = GHColors.Gray;
        }

        /* Pauses or resumes the replay and shows it on the Pause/Play button; UI thread only */
        public void SetReplayPaused(bool paused)
        {
            GHApp.PauseReplay = paused;
            UpdateReplayPauseButton();
        }

        private void UpdateReplayPauseButton()
        {
            if(GHApp.PauseReplay)
            {
                ReplayPauseButton.Text = "Play";
                ReplayPauseButton.TextColor = GHColors.BrighterGreen;
                ReplaySlowerButton.IsVisible = false;
                ReplayFasterButton.IsVisible = false;
                ReplayGotoButton.IsVisible = true;
                ReplayNextButton.IsVisible = true;
            }
            else
            {
                ReplayPauseButton.Text = "Pause";
                ReplayPauseButton.TextColor = GHColors.Yellow;
                ReplaySlowerButton.IsVisible = true;
                ReplayFasterButton.IsVisible = true;
                ReplayGotoButton.IsVisible = false;
                ReplayNextButton.IsVisible = false;
            }
            if (_replayControlsLocked)
                ApplyReplayControlsLock();

            UpdateReplayHeaderLabel();
        }

        private static bool HasNonZeroDigit(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] >= '1' && text[i] <= '9')
                    return true;
            }
            return false;
        }

        /* Replaces the replay header text while non-null, e.g. a performance suite's
           progress, and hides the replay's real time, which shares the header's row;
           UI thread only */
        private string _replayHeaderOverride = null;

        public void SetReplayHeaderOverride(string text)
        {
            _replayHeaderOverride = text;
            ReplayRealTimeLabel.IsVisible = text == null;
            UpdateReplayHeaderLabel();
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

        private void UpdateReplayHeaderLabel()
        {
            string headerOverride = _replayHeaderOverride;
            if (headerOverride != null)
            {
                if (ReplayHeaderLabel.Text != headerOverride)
                    ReplayHeaderLabel.Text = headerOverride;
                return;
            }

            int currentTurn = GHApp.ReplayTurn;
            int gotoTurn = GHApp.GoToTurn;
            string searchPattern = GHApp.ReplaySearchRegexString;
            int originalTurn = GHApp.OriginalReplayTurn;
            if (GHApp.StopReplay)
            {
                ReplayHeaderLabel.Text = "Stopping Replay...";
                ReplayHeaderLabel.TextColor = GHColors.BrighterRed;
            }
            else if (gotoTurn >= 0)
            {
                double percentage = currentTurn <= originalTurn ? 0.0 : gotoTurn <= originalTurn ? 1.0 : currentTurn < gotoTurn ? (currentTurn - originalTurn) / (gotoTurn - originalTurn) : 1.0;
                if(percentage > 0.0)
                    ReplayHeaderLabel.Text = string.Format("Rewinding to T:{0} ({1:0.#}%)", gotoTurn, percentage * 100);
                else
                    ReplayHeaderLabel.Text = string.Format("Rewinding to T:{0}...", gotoTurn);

                ReplayHeaderLabel.TextColor = GHColors.LightBlue;
            }
            else if (searchPattern != null)
            {
                ReplayHeaderLabel.Text = string.Format("Searching for \'{0}\' (T:{1})", searchPattern, GHApp.ReplayTurn);
                ReplayHeaderLabel.TextColor = GHColors.LightBlue;
            }
            else
            {
                if (GHApp.PauseReplay)
                {
                    ReplayHeaderLabel.Text = string.Format("Speed: Paused at {0:0.##}x", GHApp.ReplaySpeed);
                    ReplayHeaderLabel.TextColor = GHColors.Yellow;
                }
                else
                {
                    ReplayHeaderLabel.Text = string.Format("Speed: {0:0.##}x", GHApp.ReplaySpeed);
                    ReplayHeaderLabel.TextColor = GHColors.White;
                }
            }
        }
        private void ReplayFasterButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if(GHApp.ReplaySpeed < 128)
            {
                GHApp.ReplaySpeed = GHApp.ReplaySpeed * 2;
                UpdateReplaySpeedButtons();
            }
        }


        private void ReplaySlowerButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if (GHApp.ReplaySpeed > 1.0 / 128)
            {
                GHApp.ReplaySpeed = GHApp.ReplaySpeed / 2;
                UpdateReplaySpeedButtons();
            }
        }

        private void ReplayPauseButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            GHApp.PauseReplay = !GHApp.PauseReplay;
            UpdateReplayPauseButton();
        }

        private void ReplayGotoButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if (GotoStylePicker.SelectedIndex < 1)
                GotoTurnEntryText.Text = "";
            GotoTurnEntryText.IsEnabled = true;
#if GNH_MAUI
            GotoTurnFrame.Stroke = SolidColorBrush.Black;
#else
            GotoTurnFrame.BorderColor = GHColors.Black;
#endif
            GotoTurnOkButton.IsEnabled = true;
            GotoTurnCancelButton.IsEnabled = true;
            if (GotoStylePicker.SelectedIndex < 0)
                GotoStylePicker.SelectedIndex = 0;
            GotoTurnGrid.IsVisible = true;
        }

        private void ReplayNextButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            ReplayNextButton.IsEnabled = false;
            if (GHApp.ReplayTurn >= 0)
            {
                GHApp.GoToTurn = GHApp.ReplayTurn + 1;
            }
            UpdateReplayHeaderLabel();
            ReplayNextButton.IsEnabled = true;
        }

        private void GotoTurnOkButton_Clicked(object sender, EventArgs e)
        {
            GotoTurnOkButton.IsEnabled = false;
            GotoTurnCancelButton.IsEnabled = false;

            switch(GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    if (string.IsNullOrWhiteSpace(GotoTurnEntryText.Text))
                    {
                        GHApp.GoToTurn = -1;
                    }
                    else
                    {
                        string txt = GotoTurnEntryText.Text.Trim();
                        if (int.TryParse(txt, out int turn))
                        {
                            GHApp.GoToTurn = turn;
                        }
                        else
                        {
#if GNH_MAUI
                            GotoTurnFrame.Stroke = SolidColorBrush.Red;
#else
                            GotoTurnFrame.BorderColor = GHColors.Red;
#endif
                            GotoTurnEntryText.Focus();
                            GotoTurnOkButton.IsEnabled = true;
                            GotoTurnCancelButton.IsEnabled = true;
                            return;
                        }
                    }
                    break;
                case 1:
                    if (!GHUtils.IsValidRegex(GotoTurnEntryText.Text))
                    {
                        GHApp.ReplaySearchRegexString = null;
                    }
                    else
                    {
                        string pattern = GotoTurnEntryText.Text.Trim();
                        if (GHUtils.IsValidRegex(pattern))
                        {
                            GHApp.ReplaySearchRegexString = pattern;
                        }
                        else
                        {
#if GNH_MAUI
                            GotoTurnFrame.Stroke = SolidColorBrush.Red;
#else
                            GotoTurnFrame.BorderColor = GHColors.Red;
#endif
                            GotoTurnEntryText.Focus();
                            GotoTurnOkButton.IsEnabled = true;
                            GotoTurnCancelButton.IsEnabled = true;
                            return;
                        }
                    }
                    break;
            }
            UpdateReplayHeaderLabel();
            GotoTurnGrid.IsVisible = false;
            GotoTurnEntryText.Unfocus();
            GotoTurnEntryText.IsEnabled = false;
        }

        private void GotoTurnCancelButton_Clicked(object sender, EventArgs e)
        {
            GotoTurnOkButton.IsEnabled = false;
            GotoTurnCancelButton.IsEnabled = false;

            switch (GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    GHApp.GoToTurn = -1;
                    break;
                case 1:
                    GHApp.ReplaySearchRegexString = null;
                    break;
            }
            UpdateReplayHeaderLabel();

            GotoTurnGrid.IsVisible = false;
            GotoTurnEntryText.Unfocus();
            GotoTurnEntryText.IsEnabled = false;
        }

        private void GotoStylePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            GotoTurnEntryText.Text = "";
            switch (GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    GotoTurnEntryText.Keyboard = Keyboard.Numeric;
                    GotoTurnEntryText.Placeholder = "Enter the turn here";
                    break;
                case 1:
                    GotoTurnEntryText.Keyboard = Keyboard.Default;
                    GotoTurnEntryText.Placeholder = "Enter regular expression";
                    break;
            }
        }

#if GNH_MAUI
        private async void GetLineCaptionTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private async void GetLineCaptionTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            try
            {
                await GetLineCaptionTapGestureRecognizer_TappedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GetLineCaption.IsEnabled = true;
            }
        }

#if GNH_MAUI
        private async Task GetLineCaptionTapGestureRecognizer_TappedAsync(object sender, TappedEventArgs e)
#else
        private async Task GetLineCaptionTapGestureRecognizer_TappedAsync(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;
            switch (_getLineStyle)
            {
                case (int)getline_types.GETLINE_WISHING:
                case (int)getline_types.GETLINE_GENESIS:
                case (int)getline_types.GETLINE_POLYMORPH:
                case (int)getline_types.GETLINE_GENOCIDE:
                case (int)getline_types.GETLINE_MONSTER:
                case (int)getline_types.GETLINE_MONSTER_CLASS:
                    GetLineCaption.IsEnabled = false;
                    AppUtils.PlayButtonClickedSound();
                    var menuPage = new GameMenuPage(this, true);
                    await GHApp.PushModalPageAsync(menuPage);
                    GetLineCaption.IsEnabled = true;
                    break;
                default:
                    break;

            }
        }

        private async void GetLineMenuButton_BtnClicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                GetLineMenuButton.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                var menuPage = new GameMenuPage(this, true);
                await GHApp.PushModalPageAsync(menuPage);
                GetLineMenuButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                GetLineMenuButton.IsEnabled = true;
            }
        }

        public void SendEnterPressed()
        {
#if WINDOWS
            HandleKeyDown(this, VirtualKey.Enter);
#endif
        }

        private void SetupKeyListening()
        {
//#if WINDOWS
//            try
//            {
//                var window = this.Window;
//                var handler = window.Handler;
//                var platformView = handler.PlatformView;
//                Microsoft.UI.Xaml.Window xamlWindow = platformView as Microsoft.UI.Xaml.Window;
//                if (xamlWindow != null)
//                {
//                    xamlWindow.Content.KeyDown += PageContent_KeyDown;
//                    xamlWindow.Content.KeyUp += PageContent_KeyUp;
//                    xamlWindow.Content.PreviewKeyDown += Content_PreviewKeyDown;
//                    xamlWindow.Content.PreviewKeyUp += Content_PreviewKeyUp;
//                    xamlWindow.Content.CharacterReceived += PageContent_CharacterReceived;
//                    xamlWindow.Content.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
//                }
//            }
//            catch (Exception ex)
//            {
//                Debug.WriteLine(ex.Message);
//            }
//#endif
        }

        private void StopKeyListening()
        {
//#if WINDOWS
//            try
//            {
//                var window = this.Window;
//                var handler = window.Handler;
//                var platformView = handler.PlatformView;
//                Microsoft.UI.Xaml.Window xamlWindow = platformView as Microsoft.UI.Xaml.Window;
//                if (xamlWindow != null)
//                {
//                    xamlWindow.Content.KeyDown -= PageContent_KeyDown;
//                    xamlWindow.Content.KeyUp -= PageContent_KeyUp;
//                    xamlWindow.Content.PreviewKeyDown -= Content_PreviewKeyDown;
//                    xamlWindow.Content.PreviewKeyUp -= Content_PreviewKeyUp;
//                    xamlWindow.Content.CharacterReceived -= PageContent_CharacterReceived;
//                }
//            }
//            catch(Exception ex)
//            {
//                Debug.WriteLine(ex.Message);
//            }
//#endif
        }

        private void GotoTurnEntryText_Completed(object sender, EventArgs e)
        {
            if(ReplayGrid.IsVisible && GotoTurnOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                GotoTurnOkButton_Clicked(sender, e);
            }
        }

        private int _menuCountNumber = -1;

        private void MorePreviousButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            int cmdPage = MoreCmdPage;
            if (cmdPage > (EnableWizardMode ? 0 : 1))
            {
                MoreCmdPage = cmdPage - 1;
            }
            UpdateMoreNextPrevButtonVisibility(false, true);
        }

        private void MoreNextButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            int cmdPage = MoreCmdPage;
            if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
            {
                MoreCmdPage = cmdPage + 1;
            }
            UpdateMoreNextPrevButtonVisibility(true, false);
        }

        private void UpdateMoreNextPrevButtonVisibility(bool resetPrevButton, bool resetNextButton)
        {
            if(GHApp.IsDesktop) /* Assuming mouse pointer usage */
            {
                int cmdPage = MoreCmdPage;
                bool singlePage = GHApp.UseSingleMoreCommandsPage;
                MorePreviousGrid.IsVisible = !singlePage && cmdPage > (EnableWizardMode ? 0 : 1);
                MoreNextGrid.IsVisible = !singlePage && cmdPage < CurrentMoreButtonPageMaxNumber - 1;
            }
            else
            {
                MorePreviousGrid.IsVisible = false;
                MoreNextGrid.IsVisible = false;
            }

            if (resetPrevButton || !MorePreviousGrid.IsVisible)
                MorePreviousButton.IsVisible = false;
            if(resetNextButton || !MoreNextGrid.IsVisible)
                MoreNextButton.IsVisible = false;
        }

        /* IMessagePopupPage implementation */
        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);

        /* Game requests are polled in batches and awaited together with Task.WhenAll, so more
           than one message box can be requested at the same time. MessagePopupView holds only
           a single TaskCompletionSource, and showing a new popup on top of an open one would
           resolve the earlier one as false even when it has no Cancel button, sending a wrong
           answer back to the C core. Close the previous popup explicitly instead: ClosePopup
           answers it with Cancel, or with the only button if Cancel is not shown. It is a
           no-op when no popup is open. */
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false)
        {
            MessagePopup.ClosePopup();
            return MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
        }

        /* Shown only when no other message popup is open: replacing one would answer it */
        public bool ShowResourceWarningPopup()
        {
            if (MessagePopup.IsPopupOpen)
                return false;
            _ = MessagePopup.ShowMessagePopupAsync("Resources Running Low",
                "GnollHack is using an unusually large amount of system resources. Please save your game and restart GnollHack.",
                "OK", null, GHColors.Orange);
            GHApp.AddSentryBreadcrumb("Popup: Resources Running Low", GHConstants.SentryGnollHackGeneralCategoryName);
            return true;
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            Debug.WriteLine("HandleKeyPress: " + key);

            if (GHApp.PushingModalPage) /* Ignore key presses when opening a page */
                return true;

            bool handled = false;
            if (LoadingGrid.IsVisible || key == 13 || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            {
                /* Nothing */
            }
            else if (IsRadialMenuOpen)
            {
                /* Character keys never reach the game while the radial menu is open; Escape closes it */
                if (key == 27)
                    HandleRadialSpecialKey(GHSpecialKey.Escape);
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && MoreCommandsFilterEntry.IsFocused)
            {
                handled = false;
            }
            else if (GetLineGrid.IsVisible && (key == 27))
            {
                //if (key == 13)
                //    GetLineOkButton_Clicked(null, null);
                //else if (key == 27)
                    GetLineCancelButton_Clicked(null, null);

                handled = false;
            }
            else if (PopupGrid.IsVisible && (key == 27))
            {
                PopupOkButton_Clicked(null, null);
                handled = true;
            }
            else if (YnGrid.IsVisible && !string.IsNullOrWhiteSpace(_ynResponses) && _ynResponses.Contains((char)key))
            {
                YnButton_Pressed(null, null, key);
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible)
            {
                char c = (char)key;
                if(key == 27 && MenuCancelButton.IsEnabled)
                {
                    PressMenuCancelButton();
                    handled = true;
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && c == '.')
                {
                    MenuTapGestureRecognizer_Tapped(null, null);
                    handled = true;
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && c == ';' && MenuShowsStashToggles && !PlayingReplay)
                {
                    ToggleMenuStashAll();
                    handled = true;
                }
                else if (isMeta && MenuShowsStashToggles && ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                {
                    ToggleMenuItemStashByAccelerator(c);
                    handled = true;
                }
                else
                {
                    int foundIdx = -1;
                    //lock (MenuCanvas.MenuItemLock)
                    {
                        var menuItems = MenuCanvas.MenuItems;
                        if (menuItems == null)
                            return true;

                        for (int idx = 0; idx < menuItems.Count; idx++)
                        {
                            if (menuItems[idx].Accelerator == c)
                            {
                                foundIdx = idx;
                                break;
                            }
                            else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (menuItems[idx].Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0 && menuItems[idx].HeadingGroupAccelerator == c
                                && (_menuCountNumber < 0 || menuItems[idx].HeadingGroupAccelerator < '0' || menuItems[idx].HeadingGroupAccelerator > '9'))
                            {
                                foundIdx = idx;
                                break;
                            }
                        }
                    }
                    if (foundIdx >= 0)
                    {
                        ActivateMenuItem(foundIdx, false);
                        handled = true;
                    }
                    else if (c >= '0' && c <= '9' && _menuCountNumber < int.MaxValue / 10 - 10)
                    {
                        int res;
                        if (int.TryParse(c.ToString(), out res))
                        {
                            if (_menuCountNumber >= 0)
                                _menuCountNumber *= 10;
                            else
                                _menuCountNumber = 0;
                            _menuCountNumber += res;
                        }
                    }
                }
            }
            else if (ReplayGrid.IsVisible && !GotoTurnGrid.IsVisible)
            {
                if ((key == (int)'p' || key == (int)' ') && ReplayPauseButton.IsEnabled)
                    ReplayPauseButton_Clicked(null, null);
                else if ((key == (int)'<' || key == (int)'s' || key == (int)'-') && ReplaySlowerButton.IsEnabled)
                    ReplaySlowerButton_Clicked(null, null);
                else if ((key == (int)'>' || key == (int)'f' || key == (int)'+') && ReplayFasterButton.IsEnabled)
                    ReplayFasterButton_Clicked(null, null);
                else if ((key == (int)'g' || key == (int)'?') && ReplayGotoButton.IsEnabled)
                    ReplayGotoButton_Clicked(null, null);
                else if ((key == (int)'n' || key == (int)'1' || key == (int)'.') && ReplayNextButton.IsEnabled)
                    ReplayNextButton_Clicked(null, null);
                else if (key == (int)'q' && ReplayQuitButton.IsEnabled)
                    ReplayQuitButton_Clicked(null, null);

                handled = true;
            }
            else if (!MenuGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !ReplayGrid.IsVisible && !PlayingReplay)
            {
                if (!MoreCommandsGrid.IsVisible && ForceAllMessages && MessageFilterEntry.IsFocused)
                {
                    handled = false;
                }
                else
                {
                    if (MoreCommandsGrid.IsVisible)
                    {
                        CommandCanvas_Pressed(null, null);
                    }

                    if (key != 0)
                    {
                        if (isMeta)
                            GenericButton_Clicked(null, null, GHUtils.Meta(key));
                        else if (isCtrl)
                            GenericButton_Clicked(null, null, GHUtils.Ctrl(key));
                        else
                            GenericButton_Clicked(null, null, key);

                        handled = true;
                    }
                }
            }
            return handled;
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            bool handled = false;
            if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            {
                /* Nothing */
            }
            else if(key == GHSpecialKey.None)
            {
                handled = true;
            }
            else if (key == GHSpecialKey.F8 && FrameTimeProfiler.IsEnabled)
            {
                /* Marks the frame on screen as a stutter, during play and replays alike */
                long frameId = GHFrameTimeline.LastFrameId;
                if (GHFrameTimeline.MarkUser(frameId))
                    GHApp.MaybeWriteScreenLog("MARK frame " + frameId);
                else
                    GHApp.MaybeWriteScreenLog("MARK failed for frame " + frameId);
                handled = true;
            }
            else if (IsRadialMenuOpen)
            {
                /* The radial menu takes every key while it is open */
                HandleRadialSpecialKey(key);
                handled = true;
            }
            else if (TipView.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space))
            {
                if (key == GHSpecialKey.Escape)
                    ShownTip = 100; //Move to end
                TipView_Touch(this, new SKTouchEventArgs(0L, SKTouchAction.Released, new SKPoint(0, 0), true));
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space))
            {
                CommandCanvas_Pressed(null, null);
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && (key == GHSpecialKey.Left || key == GHSpecialKey.Right || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                int cmdPage = MoreCmdPage;
                if (key == GHSpecialKey.Left || key == GHSpecialKey.PageUp)
                {
                    if (cmdPage > (EnableWizardMode ? 0 : 1))
                    {
                        MoreCmdPage = cmdPage - 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.Right || key == GHSpecialKey.PageDown)
                {
                    if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                    {
                        MoreCmdPage = cmdPage + 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.Home)
                {
                    if (cmdPage > (EnableWizardMode ? 0 : 1))
                    {
                        MoreCmdPage = 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.End)
                {
                    if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                    {
                        MoreCmdPage = CurrentMoreButtonPageMaxNumber - 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
            }
            else if (TextGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Up || key == GHSpecialKey.Down || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                if ((key == GHSpecialKey.Enter || TextGrid.IsVisible && key == GHSpecialKey.Escape) && !PlayingReplay)
                    TextCanvasPressed();
                else if (key == GHSpecialKey.Up)
                    ScrollTextWindow(120);
                else if (key == GHSpecialKey.Down)
                    ScrollTextWindow(-120);
                else if (key == GHSpecialKey.PageUp)
                    ScrollTextWindow(1200);
                else if (key == GHSpecialKey.PageDown)
                    ScrollTextWindow(-1200);
                else if (key == GHSpecialKey.Home)
                    ScrollTextWindow(1200000);
                else if (key == GHSpecialKey.End)
                    ScrollTextWindow(-1200000);
                else if (key == GHSpecialKey.Space)
                {
                    if (!IsTextWindowAtBottomScrollLimit())
                        ScrollTextWindow(-1200);
                    else if (!PlayingReplay)
                        TextCanvasPressed();
                }
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && isMeta && MenuShowsStashToggles && key >= GHSpecialKey.A && key <= GHSpecialKey.Z)
            {
                /* Meta + a row's letter toggles its stash mark, as tapping its icon does */
                ToggleMenuItemStashByAccelerator((char)((isShift ? 'A' : 'a') + (key - GHSpecialKey.A)));
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && isMeta && MenuShowsStashToggles
                && key == GHSpecialKey.Backquote && ToggleMenuItemStashOfFirstSymbolRow())
            {
                /* Meta + the key left of 1 toggles the gold row, whose menu letter is $; without one, the key falls back */
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && (key == GHSpecialKey.Tab || key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Up || key == GHSpecialKey.Down || key == GHSpecialKey.Space || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                if (MenuCancelButton.IsEnabled && key == GHSpecialKey.Escape && !PlayingReplay)
                    PressMenuCancelButton();
                else if (MenuOKButton.IsEnabled && (key == GHSpecialKey.Enter) && !PlayingReplay)
                    PressMenuOKButton();
                else if (key == GHSpecialKey.Up)
                    ScrollMenu(120);
                else if (key == GHSpecialKey.Down)
                    ScrollMenu(-120);
                else if (key == GHSpecialKey.PageUp)
                    ScrollMenu(1200);
                else if (key == GHSpecialKey.PageDown)
                    ScrollMenu(-1200);
                else if (key == GHSpecialKey.Home)
                    ScrollMenu(1200000);
                else if (key == GHSpecialKey.End)
                    ScrollMenu(-1200000);
                else if (key == GHSpecialKey.Space)
                {
                    if (!IsMenuAtBottomScrollLimit())
                        ScrollMenu(-1200);
                    else if (MenuOKButton.IsEnabled && !PlayingReplay)
                        PressMenuOKButton();
                }
                else if (key == GHSpecialKey.Tab && MenuFlipButton.IsEnabled)
                {
                    FlipMenuCanvas();
                }
                handled = true;
            }
            else if (MenuGrid.IsVisible && MenuCountGrid.IsVisible && !PlayingReplay && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter))
            {
                if (MenuCountCancelButton.IsEnabled && key == GHSpecialKey.Escape)
                    MenuCountCancelButton_Clicked(null, null);
                else if (MenuCountOkButton.IsEnabled && (key == GHSpecialKey.Enter))
                    MenuCountOkButton_Clicked(null, null);
                handled = true;
            }
            else if (GetLineGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Tab || key == GHSpecialKey.F1) && !PlayingReplay)
            {
                if (key == GHSpecialKey.Enter && GetLineOkButton.IsEnabled)
                    GetLineOkButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape && GetLineCancelButton.IsEnabled)
                    GetLineCancelButton_Clicked(null, null);
                else if (key == GHSpecialKey.Tab && GetLineAutoComplete.IsVisible && GetLineAutoComplete.IsEnabled)
                    GetLineAutoCompleteTapGestureRecognizer_Tapped(null, null);
                else if (key == GHSpecialKey.F1 && GetLineQuestionMarkButton.IsVisible && GetLineQuestionMarkButton.IsEnabled)
                    GetLineQuestionMarkButton_Clicked(null, null);
                handled = true;
            }
            else if (YnGrid.IsVisible && (key == GHSpecialKey.Escape) && !PlayingReplay)
            {
                YnButton_Pressed(null, null, GHConstants.CancelChar);
                handled = true;
            }
            else if (PopupGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && !PlayingReplay)
            {
                PopupOkButton_Clicked(null, null);
                handled = true;
            }
            else if (ReplayGrid.IsVisible && !GotoTurnGrid.IsVisible && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Escape || key == GHSpecialKey.Down || key == GHSpecialKey.Up || key == GHSpecialKey.Right))
            {
                if ((key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && ReplayPauseButton.IsEnabled)
                    ReplayPauseButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Down) && ReplaySlowerButton.IsEnabled)
                    ReplaySlowerButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Up) && ReplayFasterButton.IsEnabled)
                    ReplayFasterButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Right) && ReplayNextButton.IsEnabled)
                    ReplayNextButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape && ReplayQuitButton.IsEnabled)
                    ReplayQuitButton_Clicked(null, null);

                handled = true;
            }
            else if (ReplayGrid.IsVisible && GotoTurnGrid.IsVisible && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Escape))
            {
                if ((key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && GotoTurnOkButton.IsEnabled)
                    GotoTurnOkButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape && GotoTurnCancelButton.IsEnabled)
                    GotoTurnCancelButton_Clicked(null, null);

                handled = true;
            }
            else if (!MenuGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !ReplayGrid.IsVisible)
            {
                if (MoreCommandsGrid.IsVisible && !MoreCommandsFilterEntry.IsFocused)
                {
                    CommandCanvas_Pressed(null, null);
                }
                else if (key == GHConstants.GameMenuKeyboardShortcut)
                {
                    OpenGameMenu();
                    handled = true;
                }
                else if ((isCtrl || isMeta) && (key == GHSpecialKey.Number0 || key == GHSpecialKey.NumberPad0))
                {
                    SetZoomNormalInCurrentMode();
                    handled = true;
                }
                else if ((isCtrl || isMeta) && (key == GHSpecialKey.Decimal))
                {
                    ToggleZoomMiniButton_Clicked(null, null);
                    handled = true;
                }
                else if ((isCtrl || isMeta) && (key == GHSpecialKey.Add || key == GHSpecialKey.Subtract))
                {
                    ZoomInOutInCurrentMode(key == GHSpecialKey.Subtract, isMeta);
                    handled = true;
                }
                else if (ForceAllMessages)
                {
                    if (key == GHSpecialKey.Up)
                        ScrollMessages(120);
                    else if (key == GHSpecialKey.Down)
                        ScrollMessages(-120);
                    else if (key == GHSpecialKey.PageUp)
                        ScrollMessages(1200);
                    else if (key == GHSpecialKey.PageDown)
                        ScrollMessages(-1200);
                    else if (key == GHSpecialKey.Home)
                        ScrollMessages(1200000);
                    else if (key == GHSpecialKey.End)
                        ScrollMessages(-1200000);
                    else if (key == GHSpecialKey.Space)
                        ScrollMessages(1200);
                    handled = true;
                }
                else if (!PlayingReplay)
                {
                    int resp = 0;
                    if (key == GHSpecialKey.Escape)
                        resp = GHConstants.CancelChar;
                    else if (key == GHSpecialKey.Left)
                        resp = isCtrl == isMeta ? -4 : isCtrl ? -7 : -1;
                    else if (key == GHSpecialKey.Right)
                        resp = isCtrl == isMeta ? -6 : isCtrl ? -9 : -3;
                    else if (key == GHSpecialKey.Up)
                        resp = isCtrl == isMeta ? -8 : isCtrl ? -7 : -9;
                    else if (key == GHSpecialKey.Down)
                        resp = isCtrl == isMeta ? -2 : isCtrl ? -1 : -3;
                    else if (key == GHSpecialKey.UpLeft)
                        resp = -7;
                    else if (key == GHSpecialKey.UpRight)
                        resp = -9;
                    else if (key == GHSpecialKey.DownLeft)
                        resp = -1;
                    else if (key == GHSpecialKey.DownRight)
                        resp = -3;
                    else if (key >= GHSpecialKey.NumberPad1 && key <= GHSpecialKey.NumberPad9)
                        resp = -1 - (key - GHSpecialKey.NumberPad1);
                    else if (isMeta && key >= GHSpecialKey.A && key <= GHSpecialKey.Z)
                        resp = GHUtils.Meta((isShift ? (int)'A' : (int)'a') + (int)key - (int)GHSpecialKey.A);
                    else if ((key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && IsGetPosCursor())
                        resp = '.';

                    if (resp != 0)
                    {
                        if (isShift && resp <= -1 && resp >= -9)
                            GenericButton_Clicked(null, null, -100 - (int)nh_keyfunc.NHKF_RUN);
                        GenericButton_Clicked(null, null, resp);
                        handled = true;
                    }
                }
            }
            return handled;
        }

        private string _threadSafeMoreCommandsFilterEntryText = null;
        public string ThreadSafeMoreCommandsFilterEntryText { get { return Interlocked.CompareExchange(ref _threadSafeMoreCommandsFilterEntryText, null, null); } private set { Interlocked.Exchange(ref _threadSafeMoreCommandsFilterEntryText, value); } }
        private void MoreCommandsFilterEntry_TextChanged(object sender, TextChangedEventArgs e)
        {
            ThreadSafeMoreCommandsFilterEntryText = e.NewTextValue;
        }


        private readonly object _propertyLock = new object();

        private void ToggleAutoDigButton_BtnClicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            AppUtils.PlayMenuSelectSound();
            bool newMode = !MapAutoDig;
            ToggleMapAutoDigOnMainThread(newMode);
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

        public void StopCanvasAnimations()
        {
            StopMainCanvasAnimation();
            StopCommandCanvasAnimation();
            StopMenuCanvasAnimation();
            StopTextCanvasAnimation();
        }

        private int _canvasViewsShutDown = 0;
        public bool CanvasViewsShutDown { get { return Interlocked.CompareExchange(ref _canvasViewsShutDown, 0, 0) != 0; } }
        public void ShutDownCanvasViews()
        {
            Interlocked.Exchange(ref _canvasViewsShutDown, 1);
            MainCanvasView.ShutDown();
            MenuCanvas.ShutDown();
            TextCanvas.ShutDown();
            CommandCanvas.ShutDown();
            ShutDownRadial();
        }

        private double _threadSafeWidth = 0;
        private double _threadSafeHeight = 0;
        public double ThreadSafeWidth { get { return Interlocked.CompareExchange(ref _threadSafeWidth, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeWidth, value); } }
        public double ThreadSafeHeight { get { return Interlocked.CompareExchange(ref _threadSafeHeight, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeHeight, value); } }

#if WINDOWS
        private void PageContent_CharacterReceived(Microsoft.UI.Xaml.UIElement sender, Microsoft.UI.Xaml.Input.CharacterReceivedRoutedEventArgs args)
        {
            char c = args.Character;
            args.Handled = HandleKeyPress((int)c, GHApp.CtrlDown, GHApp.AltDown);
            //if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            //{
            //    /* Nothing */
            //}
            //else if(YnGrid.IsVisible && !string.IsNullOrWhiteSpace(_ynResponses) && _ynResponses.Contains(args.Character))
            //{
            //    char c = args.Character;
            //    YnButton_Pressed(sender, EventArgs.Empty, (int)c);
            //    args.Handled = true;
            //}
            //else if (MenuGrid.IsVisible)
            //{
            //    char c = args.Character;
            //    if(MenuCanvas.SelectionHow == SelectionMode.Multiple && c == '.')
            //    {
            //        MenuTapGestureRecognizer_Tapped(sender, new TappedEventArgs(new object()));
            //        args.Handled = true;
            //    }
            //    else
            //    {
            //        //SKPoint location = new SKPoint();
            //        bool doclickok = false;
            //        bool somethingFound = false;
            //        lock (MenuCanvas.MenuItemLock)
            //        {
            //            if (MenuCanvas.MenuItems == null)
            //                return;

            //            for (int idx = 0; idx < MenuCanvas.MenuItems.Count; idx++)
            //            {
            //                if (MenuCanvas.MenuItems[idx].Accelerator == c)
            //                {
            //                    somethingFound = true;
            //                    doclickok = ClickMenuItem(idx, false);
            //                    //location = new SKPoint(MenuCanvas.MenuItems[idx].DrawBounds.MidX, MenuCanvas.MenuItems[idx].DrawBounds.MidY);
            //                    break;
            //                }
            //                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (MenuCanvas.MenuItems[idx].Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0 && MenuCanvas.MenuItems[idx].HeadingGroupAccelerator == c
            //                    && (_menuCountNumber < 0 || MenuCanvas.MenuItems[idx].HeadingGroupAccelerator < '0' || MenuCanvas.MenuItems[idx].HeadingGroupAccelerator > '9'))
            //                {
            //                    somethingFound = true;
            //                    doclickok = ClickMenuItem(idx, false);
            //                    //location = new SKPoint(MenuCanvas.MenuItems[idx].DrawBounds.MidX, MenuCanvas.MenuItems[idx].DrawBounds.MidY);
            //                    break;
            //                }
            //            }
            //        }
            //        if(somethingFound)
            //        {
            //            _menuCountNumber = -1;
            //            if (MenuOKButton.IsEnabled)
            //            {
            //                if (doclickok)
            //                {
            //                    MenuCanvas.InvalidateSurface();
            //                    MenuOKButton_Clicked(sender, EventArgs.Empty);
            //                }
            //                else
            //                {
            //                    if (MenuCanvas.SelectionHow == SelectionMode.Single)
            //                        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //                }
            //            }
            //            args.Handled = true;
            //        }
            //        else if (c >= '0' && c <= '9' && _menuCountNumber < int.MaxValue / 10 - 10)
            //        {
            //            int res;
            //            if(int.TryParse(c.ToString(), out res))
            //            {
            //                if (_menuCountNumber >= 0)
            //                    _menuCountNumber *= 10;
            //                else
            //                    _menuCountNumber = 0;
            //                _menuCountNumber += res;
            //            }
            //        }

            //        //if (location.X > 0 && location.Y > 0)
            //        //{
            //        //    SKTouchEventArgs e = new SKTouchEventArgs(-1, SKTouchAction.Released, location, false);
            //        //    MenuCanvas_NormalClickRelease(sender, e);
            //        //    if (MenuCanvas.SelectionHow == SelectionMode.Single)
            //        //        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //        //    args.Handled = true;
            //        //}
            //    }
            //}
            //else if (!MenuGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible)
            //{
            //    if (MoreCommandsGrid.IsVisible)
            //    {
            //        CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    }

            //    char c = args.Character;
            //    if(c != 0)
            //    {
            //        if (GHApp.AltDown)
            //            GenericButton_Clicked(sender, EventArgs.Empty, GHUtils.Meta((int)c));
            //        else if (GHApp.CtrlDown)
            //            GenericButton_Clicked(sender, EventArgs.Empty, GHUtils.Ctrl((int)c));
            //        else
            //            GenericButton_Clicked(sender, EventArgs.Empty, (int)c);

            //        args.Handled = true;
            //    }
            //}
        }

        private void PageContent_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if(HandleKeyDown(sender, e.Key))
                e.Handled = true;
        }

        private bool HandleKeyDown(object sender, VirtualKey key)
        {
            bool handled = false;
            if (key == VirtualKey.LeftControl || key == VirtualKey.RightControl || key == VirtualKey.Control)
            {
                GHApp.CtrlDown = true;
                handled = true;
            }
            else if (key == VirtualKey.LeftMenu || key == VirtualKey.RightMenu || key == VirtualKey.Menu)
            {
                GHApp.AltDown = true;
                handled = true;
            }
            else if (key == VirtualKey.LeftShift || key == VirtualKey.RightShift || key == VirtualKey.Shift)
            {
                GHApp.ShiftDown = true;
                handled = true;
            }
            else
            {
                GHSpecialKey spkey = GHSpecialKey.None;
                switch(key)
                {
                    case VirtualKey.Left:
                        spkey = GHSpecialKey.Left;
                        break;
                    case VirtualKey.Right:
                        spkey = GHSpecialKey.Right;
                        break;
                    case VirtualKey.Up:
                        spkey = GHSpecialKey.Up;
                        break;
                    case VirtualKey.Down:
                        spkey = GHSpecialKey.Down;
                        break;
                    case VirtualKey.PageUp:
                        spkey = GHSpecialKey.PageUp;
                        break;
                    case VirtualKey.PageDown:
                        spkey = GHSpecialKey.PageDown;
                        break;
                    case VirtualKey.Home:
                        spkey = GHSpecialKey.Home;
                        break;
                    case VirtualKey.End:
                        spkey = GHSpecialKey.End;
                        break;
                    case VirtualKey.Escape:
                        spkey = GHSpecialKey.Escape;
                        break;
                    case VirtualKey.Enter:
                        spkey = GHSpecialKey.Enter;
                        break;
                    case VirtualKey.Space:
                        spkey = GHSpecialKey.Space;
                        break;
                    case VirtualKey.Add:
                        spkey = GHSpecialKey.Add;
                        break;
                    case VirtualKey.Subtract:
                        spkey = GHSpecialKey.Subtract;
                        break;
                    case VirtualKey.Decimal:
                        spkey = GHSpecialKey.Decimal;
                        break;
                    default:
                        if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9)
                            spkey = key - VirtualKey.Number0 + GHSpecialKey.Number0;
                        else if (key >= VirtualKey.NumberPad0 && key <= VirtualKey.NumberPad9)
                            spkey = key - VirtualKey.NumberPad0 + GHSpecialKey.NumberPad0;
                        else if (key >= VirtualKey.A && key <= VirtualKey.Z)
                            spkey = key - VirtualKey.A + GHSpecialKey.A;
                        break;
                }
                if(spkey != GHSpecialKey.None)
                    handled = HandleSpecialKeyPress(spkey, GHApp.CtrlDown, GHApp.AltDown, GHApp.ShiftDown);
            }

            //if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            //{
            //    /* Nothing */
            //}
            //else if (MoreCommandsGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space))
            //{
            //    CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (MoreCommandsGrid.IsVisible && (key == Windows.System.VirtualKey.Left || key == Windows.System.VirtualKey.Right))
            //{
            //    int cmdPage = MoreCmdPage;
            //    if (key == Windows.System.VirtualKey.Left)
            //    {
            //        if (cmdPage > (EnableWizardMode ? 0 : 1))
            //        {
            //            MoreCmdPage = cmdPage - 1;
            //            MoreCmdOffsetX = 0;
            //            CommandCanvas.InvalidateSurface();
            //            UpdateMoreNextPrevButtonVisibility(true, true);
            //        }
            //        handled = true;
            //    }
            //    else if (key == Windows.System.VirtualKey.Right)
            //    {
            //        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
            //        {
            //            MoreCmdPage = cmdPage + 1;
            //            MoreCmdOffsetX = 0;
            //            CommandCanvas.InvalidateSurface();
            //            UpdateMoreNextPrevButtonVisibility(true, true);
            //        }
            //        handled = true;
            //    }
            //}
            //else if (TextGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space || key == Windows.System.VirtualKey.Up || key == Windows.System.VirtualKey.Down))
            //{
            //    if (key == Windows.System.VirtualKey.Enter || TextGrid.IsVisible && key == Windows.System.VirtualKey.Escape)
            //        TextCanvasPressed(sender, EventArgs.Empty);
            //    else if (key == Windows.System.VirtualKey.Up)
            //        ScrollTextWindow(120);
            //    else if (key == Windows.System.VirtualKey.Down)
            //        ScrollTextWindow(-120);
            //    else if (key == Windows.System.VirtualKey.Space)
            //        ScrollTextWindow(-1200);
            //    handled = true;
            //}
            //else if (MenuGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || (MenuOKButton.IsEnabled && (key == Windows.System.VirtualKey.Enter)) || key == Windows.System.VirtualKey.Up || key == Windows.System.VirtualKey.Down || key == Windows.System.VirtualKey.Space))
            //{
            //    if(key == Windows.System.VirtualKey.Escape)
            //        MenuCancelButton_Clicked(sender, EventArgs.Empty);
            //    else if (MenuOKButton.IsEnabled && (key == Windows.System.VirtualKey.Enter))
            //        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //    else if (key == Windows.System.VirtualKey.Up)
            //        ScrollMenu(120);
            //    else if (key == Windows.System.VirtualKey.Down)
            //        ScrollMenu(-120);
            //    else if (key == Windows.System.VirtualKey.Space)
            //        ScrollMenu(-1200);
            //    handled = true;
            //}
            //else if (GetLineGrid.IsVisible && (key == Windows.System.VirtualKey.Escape))
            //{
            //    GetLineCancelButton_Clicked(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (YnGrid.IsVisible && (key == Windows.System.VirtualKey.Escape))
            //{
            //    YnButton_Pressed(sender, EventArgs.Empty, GHConstants.CancelChar);
            //    handled = true;
            //}
            //else if (PopupGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space))
            //{
            //    PopupOkButton_Clicked(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (!MenuGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible)
            //{
            //    if (MoreCommandsGrid.IsVisible)
            //    {
            //        CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    }

            //    if (GHApp.CtrlDown && key == Windows.System.VirtualKey.Number0)
            //    {
            //        if (ZoomAlternateMode)
            //            MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
            //        else if (ZoomMiniMode)
            //            MapFontMiniRelativeSize = 1.0f;
            //        else
            //            MapFontSize = DefaultMapFontSize;
            //        handled = true;
            //    }
            //    else if (GHApp.CtrlDown &&  (key == Windows.System.VirtualKey.Add || key == Windows.System.VirtualKey.Subtract))
            //    {
            //        if (ZoomMiniMode)
            //        {
            //            float canvaswidth = MainCanvasView.CanvasSize.Width;
            //            float canvasheight = MainCanvasView.CanvasSize.Height;
            //            SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
            //            float ratio = key == Windows.System.VirtualKey.Add ? (1 + (GHApp.AltDown ? 0.001f : 0.01f)) : 1 / (1 + (GHApp.AltDown ? 0.001f : 0.01f));
            //            AdjustZoomByRatio(ratio, point, point, point);
            //        }
            //        else
            //        {
            //            float multiplier = key == Windows.System.VirtualKey.Subtract ? -1.0f : 1.0f;
            //            float newfontsize;
            //            if (ZoomAlternateMode)
            //                newfontsize = MapFontAlternateSize + multiplier * (GHApp.AltDown ? 0.001f : 0.01f) * DefaultMapFontSize;
            //            else
            //                newfontsize = MapFontSize + multiplier * (GHApp.AltDown ? 0.001f : 0.01f) * DefaultMapFontSize;

            //            float canvaswidth = MainCanvasView.CanvasSize.Width;
            //            float canvasheight = MainCanvasView.CanvasSize.Height;
            //            SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
            //            SetZoomFontSize(newfontsize, point, point, point);
            //        }
            //        MapFontShowPercentageDecimal = GHApp.AltDown;
            //        handled = true;
            //    }
            //    else if (ForceAllMessages)
            //    {
            //        if (key == Windows.System.VirtualKey.Up)
            //            ScrollMessages(120);
            //        else if (key == Windows.System.VirtualKey.Down)
            //            ScrollMessages(-120);
            //        else if (key == Windows.System.VirtualKey.Space)
            //            ScrollMessages(1200);
            //        handled = true;
            //    }
            //    else
            //    {
            //        int resp = 0;
            //        if (key == Windows.System.VirtualKey.Escape)
            //            resp = GHConstants.CancelChar;
            //        else if (key == Windows.System.VirtualKey.Left)
            //            resp = -4;
            //        else if (key == Windows.System.VirtualKey.Right)
            //            resp = -6;
            //        else if (key == Windows.System.VirtualKey.Up)
            //            resp = -8;
            //        else if (key == Windows.System.VirtualKey.Down)
            //            resp = -2;
            //        else if (key >= Windows.System.VirtualKey.NumberPad1 && key <= Windows.System.VirtualKey.NumberPad9)
            //            resp = -1 - (key - Windows.System.VirtualKey.NumberPad1);
            //        else if (GHApp.AltDown && key >= Windows.System.VirtualKey.A && key <= Windows.System.VirtualKey.Z)
            //            resp = GHUtils.Meta((GHApp.ShiftDown ? (int)'A' : (int)'a') + (int)key - (int)Windows.System.VirtualKey.A);

            //        if (resp != 0)
            //        {
            //            if (GHApp.ShiftDown && resp <= -1 && resp >= -9)
            //                GenericButton_Clicked(sender, EventArgs.Empty, -100 - (int)nh_keyfunc.NHKF_RUN);
            //            GenericButton_Clicked(sender, EventArgs.Empty, resp);
            //            handled = true;
            //        }
            //    }
            //}
            return handled;
        }

        private void PageContent_KeyUp(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.LeftControl || e.Key == VirtualKey.RightControl || e.Key == VirtualKey.Control)
            {
                GHApp.CtrlDown = false;
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.LeftMenu || e.Key == VirtualKey.RightMenu || e.Key == VirtualKey.Menu)
            {
                GHApp.AltDown = false;
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.LeftShift || e.Key == VirtualKey.RightShift || e.Key == VirtualKey.Shift)
            {
                GHApp.ShiftDown = false;
                e.Handled = true;
            }
        }

        private void Content_PreviewKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {

        }

        private void Content_PreviewKeyUp(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {

        }
#endif
    }
}
