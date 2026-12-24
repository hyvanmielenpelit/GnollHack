using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Diagnostics;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;

namespace GnollHackM
#else
using Xamarin.Forms;
using SkiaSharp.Views.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* PaintMainGamePage, the main canvas's frame, and the state only it uses: the _local snapshot it takes of
       shared state at the start of a frame, and fields no other member touches. Paint thread. */
    public partial class GamePage
    {
        private SKColor _cursorDefaultGreen = new SKColor(0, 255, 0);

        private readonly string _fontSizeString = "FontS";

        private bool _force_paint_at_cursor;

        private bool _drawWeaponStyleAsGlyphs = true;

        private GlyphImageSource _paintGlyphImageSource = new GlyphImageSource();

        private float[] _gridIntervals = { 2.0f, 2.0f };

        private int _lastDrawCommandCount = 0;

        private int _lastSheetSwitchCount = 0;

        /* Floating texts move every frame, so Skia cannot reuse a cached blob's GPU data and only shaping is saved */
        private static readonly bool BypassFloatingTextBlobCache = true;

        //private SKBitmap _enlargementBitmap = null;

#if MAP_PROFILING
        long _totalFrames = 0L;
#endif
        private readonly StringBuilder _lineBuilder = new StringBuilder(GHConstants.LineBuilderInitialCapacity);

        private readonly short[,] _draw_shadow = new short[GHConstants.MapCols, GHConstants.MapRows];
        private readonly GHAnimationTimerList _localAnimationTimers = new GHAnimationTimerList();
        private readonly ObjectDataItem[] _localWeaponStyleObjDataItem = new ObjectDataItem[3];
        private readonly GHStatusField[] _localStatusFields = new GHStatusField[(int)NhStatusFields.MAXBLSTATS];
        private readonly int[] _localStatusButtonValues = new int[(int)status_button_types.MAX_STATUS_BUTTONS];
        /* Here window rows the left-side buttons leave room for, 0 when it is off; kept from the last frame that had a game.
           Paint thread only */
        private int _leftButtonsHereWindowRows = GHConstants.DefaultHereWindowSize + 1;
        private int _local_ux = 0;
        private int _local_uy = 0;
        /* The gamepad's square next to the hero, -1 for none: Aim and Confirm's aim, else the Facing style's faced
           square; paint thread */
        private int _localGamepadAimX = -1;
        private int _localGamepadAimY = -1;
        /* The gamepad's marker for this frame: the Facing style's faced direction, 0-10, and Aim and Confirm's aimed
           sector, -1 for none, whether the facing line is drawn, the opacity of the diagonal lock's arrows, 0 for
           none, and whether the faced square shows a peaceful creature or pet in view; paint thread */
        private int _localGamepadFacing = -1;
        private int _localGamepadAimSector = -1;
        private bool _localGamepadFacingLine = false;
        private float _localGamepadLockArrowOpacity = 0f;
        private bool _localGamepadFacedTalk = false;
        /* The tint of the creature on the gamepad's square, red when A attacks it and green when A chats with it:
           the sprite's filter, null for none, and in ASCII mode the cell's color, transparent for none; paint thread */
        private SKColorFilter _localGamepadAimMonsterFilter = null;
        private SKColor _localGamepadAimCellColor = SKColors.Empty;
        /* The short name shown above the tinted creature on the gamepad's square, null for none; paint thread */
        private string _localGamepadAimLabel = null;
        private SKColor _localGamepadAimLabelColor = SKColors.White;
        /* The engine's description of a cursor square, latched with the cursor, and the look cursor's label drawn
           from it, null for none; paint thread */
        private GHCursorDescription _localCursorDescription = null;
        private string _localLookLabel = null;
        private const int LookLabelMaxLines = 3;
        /* The hero's sliding offset in this frame, which the gamepad's marker follows; zero in ASCII mode, with
           alternative layer drawing, and while the hero does not move; paint thread */
        private float _localGamepadHeroMoveOffsetX = 0f;
        private float _localGamepadHeroMoveOffsetY = 0f;
        private ulong _local_u_condition_bits = 0;
        private ulong _local_u_status_bits = 0;
        private ulong[] _local_u_buff_bits = new ulong[GHConstants.NUM_BUFF_BIT_ULONGS];

        private GHScreenText _localScreenText = null;
        private readonly List<GHFloatingText> _localFloatingTexts = new List<GHFloatingText>();
        private readonly List<GHConditionText> _localConditionTexts = new List<GHConditionText>();
        private readonly List<GHScreenFilter> _localScreenFilters = new List<GHScreenFilter>();
        private readonly List<GHGUIEffect> _localGuiEffects = new List<GHGUIEffect>();

        private GHMsgHistorySpan _localMsgHistory = null;
        private int _localClipX = 0;
        private int _localClipY = 0;
        private float _localMapOffsetX = 0;
        private float _localMapOffsetY = 0;
        private float _localMapMiniOffsetX = 0;
        private float _localMapMiniOffsetY = 0;
        /* Taken with the map offsets in one snapshot, so a frame never mixes an old offset with a new zoom */
        private bool _localZoomAlternateMode = false;
        private float _localMapFontSize = GHConstants.MapFontDefaultSize;
        private float _localMapFontAlternateSize = GHConstants.MapFontDefaultSize * GHConstants.MapFontRelativeAlternateSize;
        private float _localMapFontMiniRelativeSize = 1.0f;
        private readonly List<GHPetDataItem> _localPetData = new List<GHPetDataItem>(8);
        private readonly List<SKRect> _localPetRects = new List<SKRect>(8);
        private readonly List<ContextMenuButton> _localContextMenuData = new List<ContextMenuButton>(10);
        private readonly List<SKRect> _localContextMenuRects = new List<SKRect>(10);
        private bool _localIsPointerHovering = false;
        private SKPoint _localPointerHoverLocation = new SKPoint();
        /* Paint-thread state for a getpos() cursor that follows a hovering pointer */
        private bool _localPointerHoverInContact = false;
        private bool _localPointerHoverOverMapUI = false;
        private bool _localTargetingArea = false;
        private bool _localHoverEnabled = false;
        private SKPoint _lastHoverPoint = new SKPoint();
        private int _lastHoverSquare = -1;

#if WINDOWS || GNH_AVALONIA
        GameCursorType _localCurrentCursorType = GameCursorType.Normal;
#endif
        private SKRect _localCanvasButtonRect = new SKRect(0, 0, 0, 0);
        private int _localQuickWandGlyph, _localQuickWandExceptinality, _localQuickSpellGlyph, _localQuickSpellOtyp;
        private string _localQuickWandName, _localQuickSpellName;
        //private double _localFps = 0.0;
        private long _localMemUsage = 0L;
        public float _localStatusOffsetY = 0;
        public float _localStatusLargestBottom = 0;
        public float _localStatusClipBottom = 0;
        private int _localMapCursorX;
        private int _localMapCursorY;
        
        private readonly List<GHScreenLogEntry> _localMainScreenDebugLogs = new List<GHScreenLogEntry>();
        private bool _localDarkeningFilterCachePruned;
        private bool _localCompositeFilterCachePruned;

        /* Approximate top of the classic status bar's glyphs, as a fraction of a line's height below the line's top */
        private const float StatusBarInkTopFraction = 0.25f;

        /* Left and right shifts in canvas pixels that keep a horizontal band of visible content clear of the rounded
           corners. existingInsetPx is how far the content already sits from the canvas's sides; scale is pixels per dp */
        private static void GetCornerShiftForBandPx(GHScreenCornerModel model, float scale, float contentTopPx, float contentBottomPx, float existingInsetPx,
            float canvasHeight, out float leftPx, out float rightPx)
        {
            leftPx = 0f;
            rightPx = 0f;
            if (model == null || model.IsEmpty || scale <= 0f)
                return;
            float fromTop = contentTopPx / scale;
            float fromBottom = (canvasHeight - contentBottomPx) / scale;
            float inset = existingInsetPx / scale;
            float left = Math.Max(model.ShiftAlongX(ScreenCornerPosition.TopLeft, fromTop, inset), model.ShiftAlongX(ScreenCornerPosition.BottomLeft, fromBottom, inset));
            float right = Math.Max(model.ShiftAlongX(ScreenCornerPosition.TopRight, fromTop, inset), model.ShiftAlongX(ScreenCornerPosition.BottomRight, fromBottom, inset));
            leftPx = left * scale;
            rightPx = right * scale;
        }

        /* A modern status bar text row's shifts, measured from the top of its glyphs and the bar's side margin */
        private static void GetStatusBarRowCornerShiftPx(GHScreenCornerModel model, float scale, float rowTopPx, float rowHeightPx, float canvasHeight,
            out float leftPx, out float rightPx)
        {
            /* The row's icons fill it from its top, so the shift is for the row's full height */
            GetCornerShiftForBandPx(model, scale, rowTopPx, rowTopPx + rowHeightPx, GHConstants.StatusBarHorizontalMargin,
                canvasHeight, out leftPx, out rightPx);
        }

#if DEBUG
        /* Outlines the detected rounded corners while a simulated radius is set */
        private void DrawDebugCornerOutline(SKCanvas canvas, GHScreenCornerModel model, float scale, float canvaswidth, float canvasheight)
        {
            if (GHScreenCorners.DebugSimulatedRadiusDp <= 0f || model == null || model.IsEmpty || scale <= 0f)
                return;
            SKPaint outlinePaint = _mapUiPaint;
            ResetPaint(outlinePaint);
            outlinePaint.Style = SKPaintStyle.Stroke;
            outlinePaint.StrokeWidth = scale;
            outlinePaint.IsAntialias = true;
            outlinePaint.Color = SKColors.Magenta;
            DrawDebugCornerArc(canvas, outlinePaint, model.Get(ScreenCornerPosition.TopLeft), scale, false, false, canvaswidth, canvasheight, 180f);
            DrawDebugCornerArc(canvas, outlinePaint, model.Get(ScreenCornerPosition.TopRight), scale, true, false, canvaswidth, canvasheight, 270f);
            DrawDebugCornerArc(canvas, outlinePaint, model.Get(ScreenCornerPosition.BottomRight), scale, true, true, canvaswidth, canvasheight, 0f);
            DrawDebugCornerArc(canvas, outlinePaint, model.Get(ScreenCornerPosition.BottomLeft), scale, false, true, canvaswidth, canvasheight, 90f);
        }

        /* The quarter of the corner's circle that faces the corner; startAngle in degrees, clockwise from the right */
        private static void DrawDebugCornerArc(SKCanvas canvas, SKPaint paint, GHCornerCircle c, float scale, bool fromRight, bool fromBottom,
            float canvaswidth, float canvasheight, float startAngle)
        {
            if (c.IsSquare)
                return;
            float cx = fromRight ? canvaswidth - c.A * scale : c.A * scale;
            float cy = fromBottom ? canvasheight - c.B * scale : c.B * scale;
            float r = c.R * scale;
            canvas.DrawArc(new SKRect(cx - r, cy - r, cx + r, cy + r), startAngle, 90f, false, paint);
        }
#endif

        private void PaintMainGamePage(object sender, SKPaintSurfaceEventArgs e, bool isCanvasOnMainThread)
        {
            if (!IsMainCanvasOn || GHApp.IsReplaySearching)
            {
                GHFrameTimeline.SetCurrentPaintOutcome(GHPaintOutcome.MainCanvasOff);
                return;
            }

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // MainCanvasView.CanvasSize.Width;
            float canvasheight = e.Info.Height; // MainCanvasView.CanvasSize.Height;

            bool forceAscii = ForceAscii;
            GHGraphicsStyle graphicsStyle = GraphicsStyle;
            bool useAscii = forceAscii || graphicsStyle == GHGraphicsStyle.ASCII;
            canvas.Clear(useAscii ? UIUtils.ASCIIOutOfMapBoundsColor : SKColors.Black);
            _localDarkeningFilterCachePruned = false;
            _localCompositeFilterCachePruned = false;
            if (canvaswidth <= 16 || canvasheight <= 16)
            {
                GHFrameTimeline.SetCurrentPaintOutcome(GHPaintOutcome.CanvasTooSmall);
                return;
            }

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedCanvasWidth = canvaswidth;
                    _savedCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedCanvasLock);
            }
            lockTaken = false;

            SKRect statusBarRect = new SKRect();
            SKRect healthRect = new SKRect();
            SKRect manaRect = new SKRect();
            SKRect skillRect = new SKRect();
            SKRect poleRect = new SKRect();
            SKRect prevWepRect = new SKRect();
            SKRect monsterRect = new SKRect();
            SKRect effectsRect = new SKRect();
            SKRect youRect = new SKRect();
            SKRect leftButtonsDeadZoneRect = new SKRect();
            SKRect contextFullColumnsDeadZoneRect = new SKRect();
            SKRect contextPartialColumnDeadZoneRect = new SKRect();
            /* Set where the orb geometry is in scope, consumed further down where it is not */
            SKRect debugDashboardAnchor = new SKRect();
            SKRect dashboardPanelToggleRect = new SKRect();
            SKRect dashboardLogToggleRect = new SKRect();
            //bool skillRectDrawn = false;
            //bool prevWepRectDrawn = false;
            //bool healthRectDrawn = false;
            //bool manaRectDrawn = false;
            //bool statusBarRectDrawn = false;
            //bool youRectDrawn = false;

            bool drawwallends = DrawWallEnds;
            bool breatheanimations = BreatheAnimations;
            bool itemTwinkles = ItemTwinkles;
            bool fixRects = GHApp.FixRects;
            bool fixFiltering = false; /* Applies only to menus */ // GHApp.FixFiltering;
            bool tileBatching = GHApp.UseTileBatching;
            bool textBlobCaching = GHApp.UseTextBlobCaching;
#if GNH_MAUI && ENABLE_RUNTIME_EFFECTS
            bool runtimeEffects = GHApp.RuntimeEffects && GHApp.RuntimeEffectsInited;
#endif
            bool showKeyboardShortcuts = GHApp.ShowKeyboardShortcuts;
            bool usingGL = UseMainGLCanvas;
            bool usingMipMap = UseMainMipMap;
            bool usingDesktopButtons = DesktopButtons;
            bool usingSimpleCmdLayout = UseSimpleCmdLayout;
            bool mapGrid = MapGrid;
            bool hitPointBars = HitPointBars;
            bool playerMark = PlayerMark;
            bool monsterTargeting = MonsterTargeting;
            bool forceAllMessages = ForceAllMessages;
            bool longerMessageHistory = LongerMessageHistory;
            bool mapLookMode = MapLookMode;
            bool zoomMiniMode = ZoomMiniMode;
            bool showDirections = ShowDirections;
            bool showNumberPad = ShowNumberPad;
            bool mapWalkMode = MapWalkMode;
            bool walkArrows = WalkArrows;
            int gridOpacity = GridOpacity;
            if (gridOpacity < 0 || gridOpacity > 20)
                gridOpacity = 0;
            SKColor gridColor = _gridColorArray[gridOpacity];

            bool isLandscape = canvaswidth > canvasheight;

            _drawCommands.Clear();
            _lastSheetSwitchCount = _sheetSwitchCount;
            _sheetSwitchCount = 0;
            _drawSheetIdx = -1;

#if MAP_PROFILING
            _totalFrames++;
            if (_totalFrames <= 0)
                _totalFrames = 1;
#endif
            //if (_enlargementBitmap == null || _enlargementBitmap.Width != (int)canvaswidth || _enlargementBitmap.Height != (int)canvasheight)
            //    _enlargementBitmap = new SKBitmap(Math.Max(1, (int)canvaswidth), Math.Max(1, (int)canvasheight));

            //double canvas_scale = GetCanvasScale();
            //float inverse_canvas_scale = canvas_scale == 0 ? 0.0f : 1.0f / (float)canvas_scale;
            double stdButtonWidth = StandardMeasurementButton.ThreadSafeWidth;
            double stdButtonHeight = StandardMeasurementButton.ThreadSafeHeight;
            double stdButtonY = StandardMeasurementButton.ThreadSafeY;
            double canvasViewWidth = MainCanvasView.ThreadSafeWidth;
            double canvasViewHeight = MainCanvasView.ThreadSafeHeight;
            Thickness stdCmdLayoutMargin = StandardMeasurementCmdLayout.ThreadSafeMargin;
            double stdCmdLayoutHeight = StandardMeasurementCmdLayout.ThreadSafeHeight;
            double usedButtonRowStackHeight = UsedButtonRowStack.ThreadSafeHeight;
            /* The reference button's size before the bottom bar was narrowed for the corners */
            double stdRefButtonWidth = ReferenceButtonWidth;
            double stdRefButtonHeight = ReferenceButtonHeight;
            if (stdRefButtonWidth <= 0.0 || stdRefButtonHeight <= 0.0)
            {
                stdRefButtonWidth = StandardReferenceButton.ThreadSafeWidth;
                stdRefButtonHeight = StandardReferenceButton.ThreadSafeHeight;
            }
            GHScreenCornerModel cornerModel = Volatile.Read(ref _screenCornerModel);
            bool stoneButtonGridVisible = StoneButtonGrid.ThreadSafeIsVisible;
            double stoneButtonGridX = StoneButtonGrid.ThreadSafeX;
            double stoneButtonGridY = StoneButtonGrid.ThreadSafeY;
            double stoneButtonGridWidth = stoneButtonGridVisible ? StoneButtonGrid.ThreadSafeWidth : 0.0;
            bool stoneButtonsHidden = GamepadStoneButtonsHidden;
            /* Without spans the whole grid is the limit: the context buttons use the area of hidden stone buttons */
            int[] stoneButtonRowSpans = stoneButtonsHidden ? null : Volatile.Read(ref _stoneButtonRowSpans);
            double gamePageHeight = this.ThreadSafeHeight;
            if (canvasViewWidth == 0.0)
                canvasViewWidth = 1.0;
            if (canvasViewHeight == 0.0)
                canvasViewHeight = 1.0;

            float inverse_canvas_scale = GHApp.DisplayDensity;
            float customScale = GHApp.CustomScreenScale;
            float textscale = UIUtils.CalculateTextScale(inverse_canvas_scale, customScale);// GetTextScaleEx(MainCanvasView.Width, MainCanvasView.Height, usingDesktopButtons, usingSimpleCmdLayout, inverse_canvas_scale, customScale);
            float statusBarTextMultiplier = UIUtils.CalculateStatusBarFontSizeMultiplier(canvasViewWidth, canvasViewHeight);
            float statusBarTextScale = textscale * statusBarTextMultiplier;
            float statusBarSkiaHeight = UIUtils.CalculateStatusBarSkiaHeight(statusBarTextScale); // GetStatusBarSkiaHeightEx(textscale);
            float messageBaseTextMultiplier = UIUtils.CalculateMessageFontSizeMultiplier(stdButtonWidth, stdButtonHeight, statusBarSkiaHeight, textscale * GHConstants.WindowMessageFontSize,
                canvaswidth, canvasheight, canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, inverse_canvas_scale, customScale);
            float messageTextMultiplier = messageBaseTextMultiplier * GHApp.MenuTextSizeScale;
            float messageTextScale = textscale * messageTextMultiplier;
            float messageBaseTextScale = textscale * messageBaseTextMultiplier;
            int mapRefreshRate = MapRefreshRate;
            double mainCounter2AnimationMultiplier = GetMainCounterIncrementMultiplierForGUIAnimations(mapRefreshRate); /* Many animations using generalcounterdiff used to be benchmarked to 60 FPS */
            if (mainCounter2AnimationMultiplier <= 0.0)
                mainCounter2AnimationMultiplier = 1.0;

            GHGame curGame = GHApp.CurrentGHGame;
            int clearCacheRequest = Interlocked.Exchange(ref _forceClearCaches, 0);
            int clearCacheLevel = clearCacheRequest & ClearCacheLevelMask;
            bool clearCacheRequestedWhileSuspended = (clearCacheRequest & ClearCachesRequestedWhileSuspended) != 0;
            bool clearCaches = clearCacheLevel > 0;
            bool clearDarkeningCaches = Interlocked.Exchange(ref _lighterDarkeningUpdated, 0) == 1;
            bool clearTextCaches = Interlocked.Exchange(ref _forceClearTextCaches, 0) != 0;

            if (clearDarkeningCaches || clearCaches)
            {
                ClearColorFilterCaches();
            }

            if (clearTextCaches || clearCaches)
            {
                /* Request only: five of these seven are owned by the main thread and this
                   block can run on the map's paint thread. Each clears itself at the top
                   of its own next paint. */
                _mapTextPaint.RequestBlobCacheClear();
                _menuTextPaint.RequestBlobCacheClear();
                _textCanvasTextPaint.RequestBlobCacheClear();
                _cmdTextPaint.RequestBlobCacheClear();
                _tipTextPaint.RequestBlobCacheClear();
                _dashboardTextPaint.RequestBlobCacheClear();
                _menuDashboardTextPaint.RequestBlobCacheClear();
            }

            if (clearCaches)
            {
                foreach (SKImage bmp in _savedRects.Values)
                    bmp.Dispose();
                _savedRects.Clear();
                bool clearLockTaken = false;
                try
                {
                    Monitor.TryEnter(_saveAutoDrawLock, ref clearLockTaken);
                    if (clearLockTaken)
                        ClearAutoDrawCache();
                    else
                        Interlocked.Exchange(ref _autoDrawClearRequested, 1);
                }
                finally
                {
                    if (clearLockTaken)
                        Monitor.Exit(_saveAutoDrawLock);
                }

                /* Collected on the thread pool; see GHApp.CollectGarbageForMemoryPressure */
                /* Not for a request made while suspended: the warning's own collection, if any, ran during the suspension, and one here would walk a heap paged out meanwhile */
                if (!clearCacheRequestedWhileSuspended)
                {
                    switch (clearCacheLevel)
                    {
                        default:
                            break;
                        case (int)MemoryPressureLevel.Critical:
                        case (int)MemoryPressureLevel.Background:
                            GHApp.CollectGarbageForMemoryPressure(false);
                            break;
                        case (int)MemoryPressureLevel.Complete:
                            GHApp.CollectGarbageForMemoryPressure(true);
                            break;
                    }
                }
            }

            if (curGame == null)
            {
                GHFrameTimeline.SetCurrentPaintOutcome(GHPaintOutcome.NoGame);
                return;
            }

            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            long generalcountervalue, maincountervalue;
            maincountervalue = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            /* Moved general_animation_counter outside of the lock to minimize the time spent in lock;  since InvalidateSurface is called after IncrementCounters and nothing else modifies general_animation_counter, generalcountervalue should be consistent of the copy result below */
            generalcountervalue = curGame.GeneralAnimationCounter; // Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            _paintedMainCounterValue = maincountervalue;
            _paintedGeneralCounterValue = generalcountervalue;

            /* Twinkle clock: 60 Hz GUI ticks accumulated from counter differences, so a change in
               the effective map FPS never makes it jump */
            if (!ReferenceEquals(curGame, _itemTwinkleGame))
                ResetItemTwinkleGameState(curGame);
            long twinkleCounterDelta = maincountervalue - _itemTwinkleLastMainCounter;
            if (_itemTwinkleLastMainCounter < 0 || twinkleCounterDelta < 0)
                twinkleCounterDelta = 0;
            _itemTwinkleLastMainCounter = maincountervalue;
            _itemTwinkleClock += twinkleCounterDelta * mainCounter2AnimationMultiplier;
            long twinkleTick = (long)_itemTwinkleClock;
            //lock (AnimationTimerLock)
            //{
            //    /* Note that animation timer is updated too frequently so that it does not make sense to use TryEnter; however, since InvalidateSurface is called after IncrementCounters, there should practically never be a conflict here due to IncrementCounters */
            //    AnimationTimers.CopyTo(_localAnimationTimers, false);
            //}
            try
            {
                Monitor.TryEnter(curGame.AnimationTimerLock, ref lockTaken);
                if (lockTaken)
                {
                    curGame.AnimationTimers.CopyTo(_localAnimationTimers, false, false);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(curGame.AnimationTimerLock);
            }
            lockTaken = false;

            _localAnimationTimers.CalculateCounterValues(generalcountervalue);

            //lock (_mainCounterLock)
            //{
            //    maincountervalue = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            //}

            try
            {
                Monitor.TryEnter(_clipLock, ref lockTaken);
                if (lockTaken)
                {
                    _localClipX = _clipX;
                    _localClipY = _clipY;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_clipLock);
            }
            lockTaken = false;

            try
            {
                Monitor.TryEnter(_mapOffsetLock, ref lockTaken);
                if (lockTaken)
                {
                    _localMapOffsetX = _mapOffsetX;
                    _localMapOffsetY = _mapOffsetY;
                    _localMapMiniOffsetX = _mapMiniOffsetX;
                    _localMapMiniOffsetY = _mapMiniOffsetY;
                    _localZoomAlternateMode = ZoomAlternateMode;
                    _localMapFontSize = MapFontSize;
                    _localMapFontAlternateSize = MapFontAlternateSize;
                    _localMapFontMiniRelativeSize = MapFontMiniRelativeSize;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_mapOffsetLock);
            }
            lockTaken = false;

            //lock (_statusOffsetLock)
            try
            {
                Monitor.TryEnter(_statusOffsetLock, ref lockTaken);
                if (lockTaken)
                {
                    _localStatusOffsetY = _statusOffsetY;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_statusOffsetLock);
            }
            lockTaken = false;

            //lock (_weaponStyleObjDataItemLock)
            try
            {
                Monitor.TryEnter(curGame._weaponStyleObjDataItemLock, ref lockTaken);
                if (lockTaken)
                {
                    curGame._weaponStyleObjDataItem.CopyTo(_localWeaponStyleObjDataItem, 0);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(curGame._weaponStyleObjDataItemLock);
            }
            lockTaken = false;

            //lock (StatusFieldLock)
            try
            {
                Monitor.TryEnter(curGame.StatusFieldLock, ref lockTaken);
                if (lockTaken)
                {
                    curGame.StatusFields.CopyTo(_localStatusFields, 0);
                    curGame.StatusButtonValues.CopyTo(_localStatusButtonValues, 0);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(curGame.StatusFieldLock);
            }
            lockTaken = false;

            int u_x;
            int u_y;
            ulong status_bits;
            ulong condition_bits;

            int mapCursorX, mapCursorY;
            game_cursor_types cursorType;
            bool targetingArea;
            bool hoverEnabled;
            bool force_paint_at_cursor,show_cursor_on_u;
            GHCursorDescription cursorDescription;
            MapData[,] mapBuffer;
            ObjectData[,] objectBuffer;
            ObjectDataItem uBall, uChain;
            if (curGame.GetMapDataBuffer(out mapBuffer, out objectBuffer, out uBall, out uChain, out u_x, out u_y, out condition_bits, out status_bits, ref _local_u_buff_bits,
                out mapCursorX, out mapCursorY, out cursorType, out force_paint_at_cursor, out show_cursor_on_u, out targetingArea, out hoverEnabled,
                out cursorDescription))
            {
                _mapData = mapBuffer;
                _objectData = objectBuffer;
                _uBall = uBall;
                _uChain = uChain;
                _local_u_condition_bits = condition_bits;
                _local_u_status_bits = status_bits;
                _local_ux = u_x;
                _local_uy = u_y;
                _localMapCursorX = mapCursorX;
                _localMapCursorY = mapCursorY;
                _localCursorDescription = cursorDescription;
                CursorType = cursorType;
                _localTargetingArea = targetingArea;
                _localHoverEnabled = hoverEnabled;
                _force_paint_at_cursor = force_paint_at_cursor;
                _show_cursor_on_u = show_cursor_on_u;
                lockTaken = false;
                //lock (_uLock)
                try
                {
                    Monitor.TryEnter(_uLock, ref lockTaken);
                    if (lockTaken)
                    {
                        _ux = u_x;
                        _uy = u_y;
                    }
                }
                finally
                {
                    if (lockTaken)
                        Monitor.Exit(_uLock);
                }
                lockTaken = false;
            }
            if (_mapData == null)
            {
                GHFrameTimeline.SetCurrentPaintOutcome(GHPaintOutcome.NoGame);
                return;
            }

            /* The gamepad's square next to the hero, if any: Aim and Confirm's aim, else the Facing style's faced
               square; both have a marker */
            int aimSector = Interlocked.CompareExchange(ref _gamepadAimSectorShown, 0, 0);
            int facingSector = Interlocked.CompareExchange(ref _gamepadFacingShown, 0, 0);
            bool aimShown = aimSector >= 0 && aimSector < 8;
            _localGamepadAimSector = aimShown ? aimSector : -1;
            _localGamepadFacing = !aimShown && facingSector >= 0 && facingSector < GHGamepadFacing.DirectionCount ? facingSector : -1;
            _localGamepadFacingLine = Interlocked.CompareExchange(ref _gamepadFacingLineShown, 0, 0) != 0;
            _localGamepadLockArrowOpacity = _localGamepadFacing >= 0
                ? GHGamepadFacing.FadeInOpacity(Interlocked.Read(ref _gamepadDiagonalLockSince), Stopwatch.GetTimestamp(),
                    GamepadMsToTicks(GHConstants.GamepadDiagonalLockFadeMs))
                : 0f;
            /* The Facing style's X hold shows the grid while the Grid setting is off */
            if (!mapGrid)
            {
                float turnGridOpacity = Interlocked.CompareExchange(ref _gamepadTurnGridOpacity, 0f, 0f);
                if (turnGridOpacity > 0f)
                {
                    mapGrid = true;
                    gridColor = gridColor.WithAlpha((byte)(gridColor.Alpha * turnGridOpacity + 0.5f));
                }
            }
            _localGamepadFacedTalk = false;
            _localGamepadAimMonsterFilter = null;
            _localGamepadAimCellColor = SKColors.Empty;
            _localGamepadAimLabel = null;
            if (!aimShown)
                aimSector = _localGamepadFacing;
            _localGamepadAimX = -1;
            _localGamepadAimY = -1;
            _localGamepadHeroMoveOffsetX = 0f;
            _localGamepadHeroMoveOffsetY = 0f;
            if (aimSector >= 0 && aimSector < 8)
            {
                int aimX = _local_ux + GamepadSectorDx[aimSector];
                int aimY = _local_uy + GamepadSectorDy[aimSector];
                if (GHUtils.isok(aimX, aimY))
                {
                    _localGamepadAimX = aimX;
                    _localGamepadAimY = aimY;

                    /* A chats with a peaceful creature or pet in view, unless the hero is confused or stunned; the
                       engine marks none as such while the hero hallucinates */
                    ulong aimMonsterFlags = _mapData[aimX, aimY].Layers.monster_flags;
                    bool aimSpotted = (aimMonsterFlags & (ulong)LayerMonsterFlags.LMFLAGS_CANSPOTMON) != 0;
                    bool aimFriendly = (aimMonsterFlags & (ulong)(LayerMonsterFlags.LMFLAGS_PET | LayerMonsterFlags.LMFLAGS_PEACEFUL)) != 0;
                    bool cannotTell = (_local_u_condition_bits & ((1UL << (int)bl_conditions.BL_COND_CONF) | (1UL << (int)bl_conditions.BL_COND_STUN))) != 0;
                    _localGamepadFacedTalk = aimSpotted && aimFriendly;
                    bool attackTint, chatTint;
                    if (_localGamepadFacing >= 0)
                    {
                        chatTint = aimSpotted && aimFriendly && !cannotTell;
                        attackTint = aimSpotted && !chatTint;
                    }
                    else
                    {
                        chatTint = false;
                        attackTint = aimSpotted && !aimFriendly;
                    }
                    if (attackTint || chatTint)
                    {
                        /* The tint breathes between a trace and its full strength */
                        int pulseStep = UIUtils.GetGamepadAimPulseStep(Environment.TickCount);
                        float pulse = (float)pulseStep / (UIUtils.GamepadAimPulseSteps - 1);
                        SKColor labelHue;
                        if (attackTint)
                        {
                            _localGamepadAimMonsterFilter = UIUtils.GamepadAimHostileColorFilters[pulseStep];
                            _localGamepadAimCellColor = GamepadAimHostileTintColor.WithAlpha(
                                (byte)(GamepadAimHostileTintTraceAlpha + (GamepadAimHostileTintColor.Alpha - GamepadAimHostileTintTraceAlpha) * pulse + 0.5f));
                            labelHue = GamepadAimHostileTintColor;
                        }
                        else
                        {
                            _localGamepadAimMonsterFilter = UIUtils.GamepadAimChatColorFilters[pulseStep];
                            _localGamepadAimCellColor = GamepadAimChatTintColor.WithAlpha(
                                (byte)(GamepadAimChatTintTraceAlpha + (GamepadAimChatTintColor.Alpha - GamepadAimChatTintTraceAlpha) * pulse + 0.5f));
                            labelHue = GamepadAimChatTintColor;
                        }
                        /* The label breathes with the tint, from white to the tint's hue */
                        _localGamepadAimLabelColor = new SKColor(
                            (byte)(255 + (labelHue.Red - 255) * pulse + 0.5f),
                            (byte)(255 + (labelHue.Green - 255) * pulse + 0.5f),
                            (byte)(255 + (labelHue.Blue - 255) * pulse + 0.5f));

                        /* The engine's name for it, while the report's creature in that direction is the drawn one */
                        GHNeighborReport neighborReport = curGame?.LatestNeighborReport;
                        uint drawnId = _mapData[aimX, aimY].Layers.m_id;
                        if (neighborReport != null && drawnId != 0 && neighborReport.GetMonsterId(aimSector) == drawnId)
                        {
                            string neighborName = neighborReport.GetName(aimSector);
                            if (!string.IsNullOrEmpty(neighborName))
                                _localGamepadAimLabel = neighborName;
                        }
                    }
                }
            }

            /* The engine's look text, while it describes the look cursor's square */
            _localLookLabel = null;
            GHCursorDescription lookDescription = _localCursorDescription;
            if (lookDescription != null && CursorType == game_cursor_types.CURSOR_STYLE_LOOK_CURSOR
                && lookDescription.X == _localMapCursorX && lookDescription.Y == _localMapCursorY
                && lookDescription.Text.Length > 0 && GHUtils.isok(lookDescription.X, lookDescription.Y))
                _localLookLabel = lookDescription.Text;

            lockTaken = false;
            //lock (_floatingTextLock)
            try
            {
                Monitor.TryEnter(_floatingTextLock, ref lockTaken);
                if (lockTaken)
                {
                    _localFloatingTexts.Clear();
                    _localFloatingTexts.AddRange(_floatingTexts);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_floatingTextLock);
            }
            lockTaken = false;

            //lock (_screenTextLock)
            try
            {
                Monitor.TryEnter(_screenTextLock, ref lockTaken);
                if (lockTaken)
                {
                    _localScreenText = _screenText;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_screenTextLock);
            }
            lockTaken = false;

            //lock (_conditionTextLock)
            try
            {
                Monitor.TryEnter(_conditionTextLock, ref lockTaken);
                if (lockTaken)
                {
                    _localConditionTexts.Clear();
                    _localConditionTexts.AddRange(_conditionTexts);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_conditionTextLock);
            }
            lockTaken = false;

            //lock (_screenFilterLock)
            try
            {
                Monitor.TryEnter(_screenFilterLock, ref lockTaken);
                if (lockTaken)
                {
                    _localScreenFilters.Clear();
                    _localScreenFilters.AddRange(_screenFilters);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_screenFilterLock);
            }
            lockTaken = false;

            //lock (_guiEffectLock)
            try
            {
                Monitor.TryEnter(_guiEffectLock, ref lockTaken);
                if (lockTaken)
                {
                    _localGuiEffects.Clear();
                    _localGuiEffects.AddRange(_guiEffects);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_guiEffectLock);
            }
            lockTaken = false;

            //lock (_petDataLock)
            try
            {
                Monitor.TryEnter(curGame._petDataLock, ref lockTaken);
                if (lockTaken)
                {
                    _localPetData.Clear();
                    _localPetData.AddRange(curGame._petData);
                    _localPetRects.Clear();
                    int petCnt = curGame._petData.Count;
                    for (int i = 0; i < petCnt; i++)
                        _localPetRects.Add(SKRect.Empty);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(curGame._petDataLock);
            }
            lockTaken = false;

            //lock (_contextMenuDataLock)
            try
            {
                Monitor.TryEnter(curGame._contextMenuDataLock, ref lockTaken);
                if (lockTaken)
                {
                    int facedDirection = Interlocked.CompareExchange(ref _gamepadFacedDirectionShown, 0, 0);
                    /* The facing answers a direction prompt that is not shown, and the last buttons stay meanwhile */
                    bool keepLast = facedDirection >= 0 && !showDirections && curGame._contextMenuData.Count > 0
                        && curGame._contextMenuData[0] != null && curGame._contextMenuData[0].IsDirectionPrompt;
                    if (!keepLast)
                    {
                        _localContextMenuData.Clear();
                        _localContextMenuRects.Clear();
                        foreach (ContextMenuButton cmb in curGame._contextMenuData)
                        {
                            if (cmb != null && !GHGamepadFacing.IsContextButtonOffered(cmb.Sector, facedDirection))
                                continue;
                            _localContextMenuData.Add(cmb);
                            _localContextMenuRects.Add(SKRect.Empty);
                        }
                    }
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(curGame._contextMenuDataLock);
            }
            lockTaken = false;

            _localMsgHistory = Interlocked.CompareExchange(ref _msgHistory, null, null);
            ////lock (_msgHistoryLock)
            //try
            //{
            //    Monitor.TryEnter(_msgHistoryLock, ref lockTaken);
            //    if (lockTaken)
            //    {
            //        _localMsgHistory = _msgHistory;
            //    }
            //}
            //finally
            //{
            //    if (lockTaken)
            //        Monitor.Exit(_msgHistoryLock);
            //}
            //lockTaken = false;

            /* Slides and pans keep their pace at every animation speed, as the steps that cause them do */
            long moveIntervals = Math.Max(2, (long)Math.Ceiling((double)UIUtils.GetMainCanvasAnimationFrequency(mapRefreshRate) / 10.0));
            float runStepFramesPerMs = GetRunStepFramesPerMs(mapRefreshRate);
            bool lighterDarkening = LighterDarkening;
            bool coloredXRayVision = ColoredXRayVision;
#if WINDOWS || GNH_AVALONIA
            //lock (_canvasPointerLock)
            try
            {
                Monitor.TryEnter(_canvasPointerLock, ref lockTaken);
                if (lockTaken)
                {
                    _localIsPointerHovering = _isCanvasHovering;
                    _localPointerHoverLocation = _canvasHoverLocation;
                    _localPointerHoverInContact = _canvasHoverInContact;
                    _localPointerHoverOverMapUI = _canvasHoverOverMapUI;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_canvasPointerLock);
            }
            lockTaken = false;

#endif
            /* Screen logging. A copy, not a drain: the menu canvas reads the same
               log and consuming here would hide those lines from it. */
            GHApp.CopyRecentScreenLog(_localMainScreenDebugLogs, GHConstants.DebugDashboardLogLines);

            {
                GHSkiaFontPaint textPaint = _mapTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(textBlobCaching);
                _dashboardTextPaint.SyncBlobCache(textBlobCaching);
                textPaint.Reset();
                string str = "";
                SKRect textBounds = new SKRect();
                SKPathEffect pathEffect = SKPathEffect.CreateDash(_gridIntervals, 0);

                textPaint.Color = SKColors.White;
                textPaint.Typeface = GHApp.LatoRegular;

                /* Map */
                float usedFontSize = _localZoomAlternateMode ? _localMapFontAlternateSize : _localMapFontSize;
                textPaint.Typeface = GHApp.DejaVuSansMonoTypeface;
                textPaint.TextSize = usedFontSize;
                if (zoomMiniMode)
                {
                    float tmpwidth = textPaint.MeasureText("A"); //textPaint.FontMetrics.AverageCharacterWidth;
                    float tmpheight = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                    if (!useAscii)
                    {
                        tmpwidth = GHConstants.TileWidth * usedFontSize / GHConstants.MapFontDefaultSize;
                        tmpheight = GHConstants.TileHeight * usedFontSize / GHConstants.MapFontDefaultSize;
                    }
                    if (tmpwidth == 0f)
                        tmpwidth = 1f;
                    if (tmpheight == 0f)
                        tmpheight = 1f;
                    float tmpmapwidth = tmpwidth * (GHConstants.MapCols - 1);
                    float tmpmapheight = tmpheight * GHConstants.MapRows;
                    float xscale = tmpmapwidth > 0 ? canvaswidth / tmpmapwidth : 0;
                    float yscale = tmpmapheight > 0 ? canvasheight / tmpmapheight : 0;
                    float cscale = Math.Min(xscale, yscale);
                    usedFontSize = Math.Max(2.0f, usedFontSize * cscale);
                    usedFontSize = usedFontSize * _localMapFontMiniRelativeSize;
                    textPaint.TextSize = usedFontSize;
                }

                float width = textPaint.MeasureText("A"); //textPaint.FontMetrics.AverageCharacterWidth;
                float height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;

                if (!useAscii)
                {
                    width = GHConstants.TileWidth * usedFontSize / GHConstants.MapFontDefaultSize * GHConstants.TileSizeAdjustmentModifier;
                    height = GHConstants.TileHeight * usedFontSize / GHConstants.MapFontDefaultSize * GHConstants.TileSizeAdjustmentModifier;
                }
                if (width == 0f)
                    width = 1f;
                if (height == 0f)
                    height = 1f;

                float mapwidth = width * (GHConstants.MapCols - 1);
                float mapheight = height * (GHConstants.MapRows);
                float mapFontAscent = textPaint.FontMetrics.Ascent;

                //lock (_tileSizeLock)
                try
                {
                    Monitor.TryEnter(_tileSizeLock, ref lockTaken);
                    if (lockTaken)
                    {
                        _usedTileWidth = width;
                        _usedTileHeight = height;
                        _mapWidth = mapwidth;
                        _mapHeight = mapheight;
                        if (usedFontSize > 0)
                        {
                            _tileWidthPerFontSize = width / usedFontSize;
                            _tileHeightPerFontSize = height / usedFontSize;
                            _mapFontAscentPerFontSize = mapFontAscent / usedFontSize;
                        }
                    }
                }
                finally
                {
                    if (lockTaken)
                        Monitor.Exit(_tileSizeLock);
                }
                lockTaken = false;

                UsedMapFontAscent = mapFontAscent;
                float targetscale = height / (float)GHConstants.TileHeight;
                if (targetscale == 0f)
                    targetscale = 1f;

                _tileBatch.Reset();

                /* MaybeFixRects insets the source and pads the destination by a pixel; a uniform
                   atlas scale cannot pad both axes independently, so the vertical source inset is
                   solved for instead, which lands the destination on nominal+pad on both axes. */
                bool atlasFix = (usingGL || GHApp.IsWindows) && fixRects;
                float atlasSrcHInset = atlasFix ? 0.01f : 0f;
                float atlasDestPad = atlasFix ? 1.0f : 0f;
                float atlasSrcWidth = (float)GHConstants.TileWidth - 2f * atlasSrcHInset;
                float atlasScale = (width + atlasDestPad) / atlasSrcWidth;
                float atlasSrcHeight = (height + atlasDestPad) / atlasScale;
                float atlasSrcVInset = ((float)GHConstants.TileHeight - atlasSrcHeight) / 2f;
                SKRect atlasCullRect = new SKRect(0, 0, canvaswidth, canvasheight);
                _tileBatch.SetFrameGeometry(atlasScale, atlasSrcHInset, atlasSrcVInset, in atlasCullRect);

                int startX = 1;
                int endX = GHConstants.MapCols - 1;
                int startY = 0;
                int endY = GHConstants.MapRows - 1;

                float offsetX;
                float offsetY;
                float usedOffsetX;
                float usedOffsetY;
                GetMapOffsetsLocal(canvaswidth, canvasheight, mapwidth, mapheight, width, height, out offsetX, out offsetY, out usedOffsetX, out usedOffsetY, zoomMiniMode);

                int mapHoverX = 0, mapHoverY = 0;
                bool hasMapHoverLocation = false;
                if (_localIsPointerHovering)
                {
                    hasMapHoverLocation = GetMapTileHoverLocation(_localPointerHoverLocation.X, _localPointerHoverLocation.Y, out mapHoverX, out mapHoverY, width, height,
                        mapwidth, mapheight, _localMapOffsetX, _localMapOffsetY, _localMapMiniOffsetX, _localMapMiniOffsetY, _localClipX, _localClipY, canvaswidth, canvasheight,
                        mapFontAscent, showDirections, showNumberPad, zoomMiniMode, mapWalkMode, walkArrows);
                }

                bool targetingAreaShown = _localTargetingArea && IsGetPosCursor();
                int targetingPulseStep = UIUtils.GetTargetingPulseStep(Environment.TickCount);
                int hoverSquare = hasMapHoverLocation ? mapHoverY * GHConstants.MapCols + mapHoverX : -1;
                if (_localHoverEnabled && IsGetPosCursor() && curGame != null && !PlayingReplay)
                {
                    /* A pointer hovering, not in contact, onto another map square moves the getpos() cursor there; a map panning under a resting pointer does not; nor does one over the map's own UI */
                    if (hoverSquare >= 0 && hoverSquare != _lastHoverSquare
                        && _localPointerHoverLocation != _lastHoverPoint
                        && !_localPointerHoverInContact && !_localPointerHoverOverMapUI && GHApp.HoverInGetPosition)
                    {
                        curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Location, mapHoverX, mapHoverY, (int)NhGetPosMods.ClickMoveCursor));
                    }
                }
                _lastHoverPoint = _localPointerHoverLocation;
                _lastHoverSquare = _localPointerHoverOverMapUI ? -1 : hoverSquare;

                float tx = 0, ty = 0;
                float startx = 0, starty = 0;
                int mapWindowId = 0, messageWindowId = 0, statusWindowId = 0;
                if (curGame != null)
                {
                    GetWindowIds(out mapWindowId, out messageWindowId, out statusWindowId);
                    GHPublishedWindow win = null;
                    lock (_localWindowLock)
                    {
                        win = _localGHWindows[mapWindowId];
                    }
                    if (win != null)
                    {
                        startx = win.Left;
                        starty = win.Top;
                    }
                }

                if (!forceAllMessages || HasAllMessagesTransparentBackground)
                {
                    lock (GHApp.Glyph2TileLock)
                    {
                        //lock (_mapDataLock)
                        {
                            if (useAscii)
                            {
                                tx = (offsetX + usedOffsetX + width * startX);
                                ty = (offsetY + usedOffsetY + height * startY);
                                SKRect backRect = new SKRect(tx, ty + textPaint.FontMetrics.Ascent, tx + width * (endX + 1), ty + textPaint.FontMetrics.Ascent + height * (endY + 1));
                                textPaint.Style = SKPaintStyle.Fill;
                                textPaint.Color = SKColors.Black;
                                canvas.DrawRect(backRect, textPaint.Paint);
                                for (int mapx = startX; mapx <= endX; mapx++)
                                {
                                    for (int mapy = startY; mapy <= endY; mapy++)
                                    {
                                        ref MapData currentCell = ref _mapData[mapx, mapy];
                                        if (mapx == _localGamepadAimX && mapy == _localGamepadAimY && _localGamepadAimCellColor.Alpha != 0)
                                        {
                                            /* The tinted creature on the gamepad's square; each cell sets its own color below */
                                            float aimTx = offsetX + usedOffsetX + width * (float)mapx;
                                            float aimTy = offsetY + usedOffsetY + height * (float)mapy + textPaint.FontMetrics.Ascent;
                                            DrawGamepadAimTint(canvas, textPaint, new SKRect(aimTx, aimTy, aimTx + width, aimTy + height), _localGamepadAimCellColor);
                                        }
                                        if (targetingAreaShown && (currentCell.Layers.layer_flags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA) != 0)
                                        {
                                            float areaTx = offsetX + usedOffsetX + width * (float)mapx;
                                            float areaTy = offsetY + usedOffsetY + height * (float)mapy + textPaint.FontMetrics.Ascent;
                                            DrawTargetingAreaCell(canvas, textPaint.Paint, new SKRect(areaTx, areaTy, areaTx + width, areaTy + height), mapx, mapy, currentCell.Layers.layer_flags);
                                        }
                                        if (currentCell.CodePoint != 0)
                                        {
                                            str = currentCell.Symbol;
                                            if (str == null)
                                            {
                                                str = MapData.CodePointToSymbol(currentCell.CodePoint);
                                                if (str == null)
                                                    continue;
                                                currentCell.Symbol = str;
                                            }
                                            textPaint.Color = currentCell.Color;
                                            tx = (offsetX + usedOffsetX + width * (float)mapx);
                                            ty = (offsetY + usedOffsetY + height * (float)mapy);
                                            if (CursorStyle == TTYCursorStyle.GreenBlock && _localMapCursorX == mapx && _localMapCursorY == mapy)
                                            {
                                                textPaint.Style = SKPaintStyle.Fill;
                                                textPaint.Color = _cursorDefaultGreen;
                                                SKRect winRect = new SKRect(tx, ty + textPaint.FontMetrics.Ascent, tx + width, ty + textPaint.FontMetrics.Ascent + height);
                                                canvas.DrawRect(winRect, textPaint.Paint);
                                                textPaint.Color = SKColors.Black;
                                            }
                                            else if ((currentCell.Special & (UInt64)MapSpecial.Inverse) != 0)
                                            {
                                                textPaint.Style = SKPaintStyle.Fill;
                                                SKRect winRect = new SKRect(tx, ty + textPaint.FontMetrics.Ascent, tx + width, ty + textPaint.FontMetrics.Ascent + height);
                                                canvas.DrawRect(winRect, textPaint.Paint);
                                                textPaint.Color = SKColors.Black;
                                            }

                                            //canvas.DrawText(str, tx, ty, textPaint);
                                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);

                                            if ((currentCell.Special & (UInt64)MapSpecial.Underline) != 0)
                                            {
                                                //canvas.DrawText("_", tx, ty, textPaint);
                                                textPaint.DrawTextOnCanvas(canvas, "_", tx, ty);
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (GHApp.Glyph2Tile != null /* && GHApp._tilesPerRow[0] > 0 */ && GHApp.UsedTileSheets > 0)
                                {
                                    {
                                        SKPaint paint = _mapPaint;
                                        ResetPaint(paint);
                                        //paint.FilterQuality = SKFilterQuality.None;

                                        Array.Clear(_draw_shadow, 0, _draw_shadow.Length);
                                        float pit_border = (float)GHConstants.PIT_BOTTOM_BORDER * height / (float)GHConstants.TileHeight;
                                        long currentcountervalue = generalcountervalue;
                                        float altStartX = -(offsetX + usedOffsetX) / width - 1;
                                        float altEndX = (canvaswidth - (offsetX + usedOffsetX)) / width;
                                        float altStartY = -(offsetY + usedOffsetY) / height - 1;
                                        float altEndY = (canvasheight - (offsetY + usedOffsetY)) / height;
                                        altStartX -= 3;
                                        altEndX += 3;
                                        altStartY -= 1;
                                        altEndY += 3;
                                        startX = Math.Max(startX, (int)(Math.Sign(altStartX) * Math.Floor(Math.Abs(altStartX))));
                                        endX = Math.Min(endX, (int)Math.Ceiling(altEndX));
                                        startY = Math.Max(startY, (int)(Math.Sign(altStartY) * Math.Floor(Math.Abs(altStartY))));
                                        endY = Math.Min(endY, (int)Math.Ceiling(altEndY));

                                        bool alternativeLayerDrawing = AlternativeLayerDrawing;
                                        if (!alternativeLayerDrawing && (_localGamepadAimSector >= 0 || _localGamepadFacing >= 0) && GHUtils.isok(_local_ux, _local_uy))
                                        {
                                            /* The offset the layer loop below gives the hero's own square */
                                            ref MapData heroCell = ref _mapData[_local_ux, _local_uy];
                                            int heroRunStepMs = GHUtils.GetRunStepIntervalMs(heroCell.Layers.monster_flags);
                                            float heroMoveFrames = heroRunStepMs > 0 ? Math.Max(1f, heroRunStepMs * runStepFramesPerMs) : (float)moveIntervals;
                                            GetBaseMoveOffsets(_local_ux, _local_uy, heroCell.Layers.monster_origin_x, heroCell.Layers.monster_origin_y, width, height,
                                                maincountervalue - heroCell.GlyphPrintMainCounterValue, heroMoveFrames, ref _localGamepadHeroMoveOffsetX, ref _localGamepadHeroMoveOffsetY);
                                        }
                                        if (alternativeLayerDrawing)
                                        {
                                            lock (_drawOrderLock)
                                            {
                                                for (int mapy = startY; mapy <= endY; mapy++)
                                                {
                                                    for (int mapx = startX; mapx <= endX; mapx++)
                                                    {
                                                        ref MapData currentCell = ref _mapData[mapx, mapy];
                                                        ref LayerInfo currentLayerInfo = ref currentCell.Layers;

                                                        int draw_cnt = _draw_order.Count;
                                                        for (int draw_idx = 0; draw_idx < draw_cnt; draw_idx++)
                                                        {
                                                            int enl_idx = _draw_order[draw_idx].enlargement_position;
                                                            int layer_idx = _draw_order[draw_idx].layer;
                                                            bool is_monster_or_shadow_layer = (layer_idx == (int)layer_types.LAYER_MONSTER || layer_idx == (int)layer_types.MAX_LAYERS);
                                                            bool is_monster_like_layer = (is_monster_or_shadow_layer || layer_idx == (int)layer_types.LAYER_MONSTER_EFFECT);
                                                            bool is_object_like_layer = (layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT);
                                                            bool is_missile_layer = (layer_idx == (int)layer_types.LAYER_MISSILE);
                                                            if (layer_idx == (int)layer_types.MAX_LAYERS)
                                                            {
                                                                if (_draw_shadow[mapx, mapy] == 0)
                                                                    continue;

                                                                unsafe
                                                                {
                                                                    if (currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_MONSTER] == GHApp.NoGlyph)
                                                                        continue;
                                                                }
                                                            }

                                                            int source_x = mapx, source_y = mapy;
                                                            switch(enl_idx)
                                                            {
                                                                default:
                                                                case -1:
                                                                    break;
                                                                case 0:
                                                                    source_x = mapx + 1;
                                                                    source_y = mapy + 1;
                                                                    break;
                                                                case 1:
                                                                    source_y = mapy + 1;
                                                                    break;
                                                                case 2:
                                                                    source_x = mapx - 1;
                                                                    source_y = mapy + 1;
                                                                    break;
                                                                case 3:
                                                                    source_x = mapx + 1;
                                                                    break;
                                                                case 4:
                                                                    source_x = mapx - 1;
                                                                    break;
                                                            }
                                                            if (!GHUtils.isok(source_x, source_y))
                                                                continue;

                                                            ref MapData sourceCell = ref _mapData[source_x, source_y];
                                                            ref LayerInfo sourceLayerInfo = ref sourceCell.Layers;
                                                            ObjectData sourceObjCell = _objectData[source_x, source_y];

                                                            if (enl_idx >= 0 && !sourceCell.HasEnlargementOrAnimationOrSpecialHeight)
                                                                continue;

                                                            bool loc_is_you = (sourceLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0;
                                                            bool showing_detection = (sourceLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_DETECTION) != 0;
                                                            bool canspotself = (sourceLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_CAN_SPOT_SELF) != 0;
                                                            sbyte monster_height = sourceLayerInfo.special_monster_layer_height;
                                                            sbyte feature_doodad_height = sourceLayerInfo.special_feature_doodad_layer_height;
                                                            short missile_special_quality = sourceLayerInfo.missile_special_quality;
                                                            sbyte monster_origin_x = sourceLayerInfo.monster_origin_x;
                                                            sbyte monster_origin_y = sourceLayerInfo.monster_origin_y;
                                                            long glyphprintmaincountervalue = sourceCell.GlyphPrintMainCounterValue;
                                                            int movediffx = (int)monster_origin_x - source_x;
                                                            int movediffy = (int)monster_origin_y - source_y;
                                                            long maincounterdiff = maincountervalue - glyphprintmaincountervalue;
                                                            long glyphobjectprintmaincountervalue = sourceCell.GlyphObjectPrintMainCounterValue;
                                                            long objectcounterdiff = maincountervalue - glyphobjectprintmaincountervalue;
                                                            long glyphgeneralprintmaincountervalue = sourceCell.GlyphGeneralPrintMainCounterValue;
                                                            long generalcounterdiff = (long)((double)(maincountervalue - glyphgeneralprintmaincountervalue) * mainCounter2AnimationMultiplier);
                                                            short missile_height = sourceLayerInfo.missile_height;
                                                            bool obj_in_pit = (sourceLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_O_IN_PIT) != 0;
                                                            bool isPointerHoveringOnTile = hasMapHoverLocation && source_x == mapHoverX && source_y == mapHoverY;

                                                            float base_move_offset_x = 0, base_move_offset_y = 0;
                                                            //GetBaseMoveOffsets(source_x, source_y, monster_origin_x, monster_origin_y, width, height, maincounterdiff, moveIntervals, ref base_move_offset_x, ref base_move_offset_y);

                                                            //lock (_objectDataLock)
                                                            {
                                                                if (layer_idx == (int)layer_types.MAX_LAYERS + 1)
                                                                {
                                                                    PaintMapUIElements(canvas, textPaint, paint, pathEffect, ref currentCell, ref currentLayerInfo, mapx, mapy, width, height, offsetX, offsetY, usedOffsetX, usedOffsetY, base_move_offset_x, base_move_offset_y, targetscale, generalcountervalue, usedFontSize, mapFontAscent, monster_height, loc_is_you, canspotself, usingGL, fixRects, fixFiltering, mapGrid, gridColor, hitPointBars, playerMark, monsterTargeting, targetingAreaShown);
                                                                }
                                                                else
                                                                {
                                                                    bool is_source_dir;
                                                                    int sub_layer_cnt = GetSubLayerCount(ref sourceCell, ref sourceLayerInfo, sourceObjCell, layer_idx, out is_source_dir);
                                                                    for (int sub_layer_idx = sub_layer_cnt - 1; sub_layer_idx >= 0; sub_layer_idx--)
                                                                    {
                                                                        int signed_glyph = GHApp.NoGlyph; //Default
                                                                        short obj_height = sourceLayerInfo.object_height; //Default
                                                                        sbyte object_origin_x = 0; //Default
                                                                        sbyte object_origin_y = 0; //Default
                                                                        ObjectDataItem otmp_round = null;

                                                                        int source_dir_main_idx = sub_layer_idx;
                                                                        int source_dir_idx = is_source_dir ? GetSourceDirIndex(layer_idx, source_dir_main_idx) : 0;

                                                                        bool manual_hflip = false;
                                                                        bool manual_vflip = false;
                                                                        int adj_x = source_x;
                                                                        int adj_y = source_y;
                                                                        bool foundthisturn = false;

                                                                        if (!GetLayerGlyph(source_x, source_y, ref sourceCell, ref sourceLayerInfo, sourceObjCell, layer_idx, sub_layer_idx, source_dir_idx, ref signed_glyph,
                                                                            ref adj_x, ref adj_y, ref manual_hflip, ref manual_vflip, ref otmp_round, ref obj_height,
                                                                            ref object_origin_x, ref object_origin_y, ref foundthisturn))
                                                                            continue;

                                                                        int glyph = Math.Abs(signed_glyph);
                                                                        if (glyph == 0 || glyph >= GHApp.Glyph2Tile.Length)
                                                                            continue;

                                                                        float object_move_offset_x = 0, object_move_offset_y = 0;
                                                                        //GetObjectMoveOffsets(source_x, source_y, ref sourceCell, ref sourceLayerInfo, object_origin_x, object_origin_y, width, height, objectcounterdiff, moveIntervals, ref object_move_offset_x, ref object_move_offset_y);

                                                                        bool vflip_glyph = false;
                                                                        bool hflip_glyph = false;
                                                                        GetFlips(signed_glyph, manual_hflip, manual_vflip, ref hflip_glyph, ref vflip_glyph);

                                                                        /* Tile flags */
                                                                        bool tileflag_halfsize = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HALF_SIZED_TILE) != 0;
                                                                        bool tileflag_floortile = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HAS_FLOOR_TILE) != 0;
                                                                        bool tileflag_normalobjmissile = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_NORMAL_ITEM_AS_MISSILE) != 0 && layer_idx == (int)layer_types.LAYER_MISSILE;
                                                                        bool tileflag_fullsizeditem = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FULL_SIZED_ITEM) != 0;
                                                                        bool tileflag_height_is_clipping = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HEIGHT_IS_CLIPPING) != 0;

                                                                        /* All items are big when showing detection */
                                                                        CheckShowingDetection(showing_detection, ref obj_height, ref tileflag_floortile, ref tileflag_height_is_clipping);

                                                                        /*Determine y move for tiles */
                                                                        float scaled_y_height_change = GetScaledYHeightChange(layer_idx, sub_layer_idx, sub_layer_cnt, height, monster_height, feature_doodad_height, targetscale, is_monster_like_layer, tileflag_halfsize, otmp_round);

                                                                        int ntile = GHApp.Glyph2Tile[glyph];
                                                                        int autodraw = GHApp.Tile2Autodraw[ntile];

                                                                        /* Determine animation tile here */
                                                                        int anim_frame_idx = 0, main_tile_idx = 0;
                                                                        ntile = GetTileFromAnimation(_localAnimationTimers, ntile, glyph, source_x, source_y, ref sourceCell, ref sourceLayerInfo, layer_idx, generalcountervalue, is_monster_or_shadow_layer, ref anim_frame_idx, ref main_tile_idx, ref autodraw);

                                                                        /* Draw enlargement tiles */
                                                                        int enlargement = GHApp.Tile2Enlargement[ntile];
                                                                        int dx = 0, dy = 0;
                                                                        if (!GetEnlargementTileB(enlargement, enl_idx, hflip_glyph, vflip_glyph, main_tile_idx, anim_frame_idx, ref ntile, ref autodraw, ref dx, ref dy))
                                                                            continue;

                                                                        int draw_map_x = source_x + dx + (adj_x - source_x);
                                                                        int draw_map_y = source_y + dy + (adj_y - source_y);

                                                                        //float minDrawX = 0, maxDrawX = 0, minDrawY = 0, maxDrawY = 0;
                                                                        //float enlMinDrawX = 0, enlMaxDrawX = 0, enlMinDrawY = 0, enlMaxDrawY = 0;

                                                                        /* This drawing path has no item twinkles */
                                                                        ItemSpriteRecord unusedSpriteRecord = default(ItemSpriteRecord);
                                                                        PaintMapTile(canvas, false, textPaint, paint, ref sourceCell, ref sourceLayerInfo, layer_idx, source_x, source_y, draw_map_x, draw_map_y, dx, dy, ntile, width, height,
                                                                            offsetX, offsetY, usedOffsetX, usedOffsetY, base_move_offset_x, base_move_offset_y, object_move_offset_x, object_move_offset_y,
                                                                            scaled_y_height_change, pit_border, targetscale, generalcountervalue, usedFontSize, mapFontAscent,
                                                                            monster_height, is_monster_like_layer, is_object_like_layer, obj_in_pit, obj_height, is_missile_layer, missile_height,
                                                                            loc_is_you, canspotself, tileflag_halfsize, tileflag_normalobjmissile, tileflag_fullsizeditem, tileflag_floortile, tileflag_height_is_clipping,
                                                                            hflip_glyph, vflip_glyph, otmp_round, autodraw, drawwallends, breatheanimations, generalcounterdiff, canvaswidth, canvasheight, enlargement, usingGL, usingMipMap, fixRects, fixFiltering,
                                                                            isPointerHoveringOnTile, mapLookMode, lighterDarkening, alternativeLayerDrawing, tileBatching, targetingAreaShown, targetingPulseStep, ref unusedSpriteRecord); //, ref minDrawX, ref maxDrawX, ref minDrawY, ref maxDrawY, ref enlMinDrawX, ref enlMaxDrawX, ref enlMinDrawY, ref enlMaxDrawY);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        else
                                        {
                                            ItemSpriteRecord spriteRecord = default(ItemSpriteRecord);
                                            _itemTwinkleCandidateCount = 0;
                                            TrimItemTwinkleStates();
                                            for (int layer_idx = 0; layer_idx < (int)layer_types.MAX_LAYERS + 2; layer_idx++)
                                            {
                                                bool is_monster_or_shadow_layer = (layer_idx == (int)layer_types.LAYER_MONSTER || layer_idx == (int)layer_types.MAX_LAYERS);
                                                bool is_monster_like_layer = (is_monster_or_shadow_layer || layer_idx == (int)layer_types.LAYER_MONSTER_EFFECT);
                                                bool is_object_like_layer = (layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT);
                                                bool is_missile_layer = (layer_idx == (int)layer_types.LAYER_MISSILE);
                                                for (int mapy = startY; mapy <= endY; mapy++)
                                                {
                                                    for (int mapx = startX; mapx <= endX; mapx++)
                                                    {
                                                        ref MapData currentCell = ref _mapData[mapx, mapy];
                                                        ref LayerInfo currentLayerInfo = ref currentCell.Layers;
                                                        ObjectData currentObjCell = _objectData[mapx, mapy];

                                                        if (layer_idx == (int)layer_types.LAYER_FEATURE_DOODAD && currentCell.Engraving.HasEngraving)
                                                            DrawEngraving(canvas, textPaint, ref currentCell, mapx, mapy, offsetX, offsetY, usedOffsetX, usedOffsetY, mapFontAscent, width, height, generalcountervalue);

                                                        if (layer_idx == (int)layer_types.MAX_LAYERS)
                                                        {
                                                            if (_draw_shadow[mapx, mapy] == 0)
                                                                continue;

                                                            unsafe
                                                            {
                                                                if (currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_MONSTER] == GHApp.NoGlyph)
                                                                    continue;
                                                            }
                                                        }

                                                        bool loc_is_you = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0;
                                                        bool showing_detection = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_DETECTION) != 0;
                                                        bool canspotself = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_CAN_SPOT_SELF) != 0;
                                                        sbyte monster_height = currentLayerInfo.special_monster_layer_height;
                                                        sbyte feature_doodad_height = currentLayerInfo.special_feature_doodad_layer_height;
                                                        short missile_special_quality = currentLayerInfo.missile_special_quality;
                                                        sbyte monster_origin_x = currentLayerInfo.monster_origin_x;
                                                        sbyte monster_origin_y = currentLayerInfo.monster_origin_y;
                                                        long glyphprintmaincountervalue = currentCell.GlyphPrintMainCounterValue;
                                                        long maincounterdiff = maincountervalue - glyphprintmaincountervalue;
                                                        long glyphobjectprintmaincountervalue = currentCell.GlyphObjectPrintMainCounterValue;
                                                        long objectcounterdiff = maincountervalue - glyphobjectprintmaincountervalue;
                                                        long glyphgeneralprintmaincountervalue = currentCell.GlyphGeneralPrintMainCounterValue;
                                                        long generalcounterdiff = (long)((maincountervalue - glyphgeneralprintmaincountervalue) * mainCounter2AnimationMultiplier);
                                                        short missile_height = currentLayerInfo.missile_height;
                                                        bool obj_in_pit = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_O_IN_PIT) != 0;
                                                        bool isPointerHoveringOnTile = hasMapHoverLocation && mapx == mapHoverX && mapy == mapHoverY;

                                                        float base_move_offset_x = 0, base_move_offset_y = 0;
                                                        int runStepMs = GHUtils.GetRunStepIntervalMs(currentLayerInfo.monster_flags);
                                                        float cellMoveFrames = runStepMs > 0 ? Math.Max(1f, runStepMs * runStepFramesPerMs) : (float)moveIntervals;
                                                        GetBaseMoveOffsets(mapx, mapy, monster_origin_x, monster_origin_y, width, height, maincounterdiff, cellMoveFrames, ref base_move_offset_x, ref base_move_offset_y);

                                                        //lock (_objectDataLock)
                                                        {
                                                            if (layer_idx == (int)layer_types.MAX_LAYERS + 1)
                                                            {
                                                                PaintMapUIElements(canvas, textPaint, paint, pathEffect, ref currentCell, ref currentLayerInfo, mapx, mapy, width, height, offsetX, offsetY, usedOffsetX, usedOffsetY, base_move_offset_x, base_move_offset_y, targetscale, generalcountervalue, usedFontSize, mapFontAscent, monster_height, loc_is_you, canspotself, usingGL, fixRects, fixFiltering, mapGrid, gridColor, hitPointBars, playerMark, monsterTargeting, targetingAreaShown);
                                                            }
                                                            else
                                                            {
                                                                bool is_source_dir;
                                                                int sub_layer_cnt = GetSubLayerCount(ref currentCell, ref currentLayerInfo, currentObjCell, layer_idx, out is_source_dir);
                                                                if (layer_idx == (int)layer_types.LAYER_OBJECT)
                                                                    spriteRecord.Item = null;
                                                                for (int sub_layer_idx = sub_layer_cnt - 1; sub_layer_idx >= 0; sub_layer_idx--)
                                                                {
                                                                    int signed_glyph = GHApp.NoGlyph; //Default
                                                                    short obj_height = currentLayerInfo.object_height; //Default
                                                                    sbyte object_origin_x = 0; //Default
                                                                    sbyte object_origin_y = 0; //Default
                                                                    ObjectDataItem otmp_round = null;

                                                                    int source_dir_main_idx = sub_layer_idx;
                                                                    int source_dir_idx = is_source_dir ? GetSourceDirIndex(layer_idx, source_dir_main_idx) : 0;

                                                                    bool manual_hflip = false;
                                                                    bool manual_vflip = false;
                                                                    int adj_x = mapx;
                                                                    int adj_y = mapy;
                                                                    bool foundthisturn = false;

                                                                    if (!GetLayerGlyph(mapx, mapy, ref currentCell, ref currentLayerInfo, currentObjCell, layer_idx, sub_layer_idx, source_dir_idx, ref signed_glyph,
                                                                        ref adj_x, ref adj_y, ref manual_hflip, ref manual_vflip, ref otmp_round, ref obj_height,
                                                                        ref object_origin_x, ref object_origin_y, ref foundthisturn))
                                                                        continue;

                                                                    int glyph = Math.Abs(signed_glyph);
                                                                    if (glyph == 0 || glyph >= GHApp.Glyph2Tile.Length)
                                                                        continue;

                                                                    float object_move_offset_x = 0, object_move_offset_y = 0;
                                                                    GetObjectMoveOffsets(mapx, mapy, ref currentCell, ref currentLayerInfo, object_origin_x, object_origin_y, width, height, objectcounterdiff, cellMoveFrames, generalcounterdiff,
                                                                        foundthisturn, sub_layer_idx, sub_layer_cnt, targetscale, loc_is_you, obj_height, otmp_round, ref object_move_offset_x, ref object_move_offset_y);

                                                                    bool vflip_glyph = false;
                                                                    bool hflip_glyph = false;
                                                                    GetFlips(signed_glyph, manual_hflip, manual_vflip, ref hflip_glyph, ref vflip_glyph);

                                                                    /* Tile flags */
                                                                    bool tileflag_halfsize = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HALF_SIZED_TILE) != 0;
                                                                    bool tileflag_floortile = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HAS_FLOOR_TILE) != 0;
                                                                    bool tileflag_normalobjmissile = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_NORMAL_ITEM_AS_MISSILE) != 0 && layer_idx == (int)layer_types.LAYER_MISSILE;
                                                                    bool tileflag_fullsizeditem = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FULL_SIZED_ITEM) != 0;
                                                                    bool tileflag_height_is_clipping = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HEIGHT_IS_CLIPPING) != 0;

                                                                    /* All items are big when showing detection */
                                                                    CheckShowingDetection(showing_detection, ref obj_height, ref tileflag_floortile, ref tileflag_height_is_clipping);

                                                                    /*Determine y move for tiles */
                                                                    float scaled_y_height_change = GetScaledYHeightChange(layer_idx, sub_layer_idx, sub_layer_cnt, height, monster_height, feature_doodad_height, targetscale, is_monster_like_layer, tileflag_halfsize, otmp_round);

                                                                    int ntile = GHApp.Glyph2Tile[glyph];
                                                                    int autodraw = GHApp.Tile2Autodraw[ntile];

                                                                    /* Determine animation tile here */
                                                                    int anim_frame_idx = 0, main_tile_idx = 0;
                                                                    ntile = GetTileFromAnimation(_localAnimationTimers, ntile, glyph, mapx, mapy, ref currentCell, ref currentLayerInfo, layer_idx, generalcountervalue, is_monster_or_shadow_layer, ref anim_frame_idx, ref main_tile_idx, ref autodraw);

                                                                    /* Draw enlargement tiles */
                                                                    int enlargement = GHApp.Tile2Enlargement[ntile];
                                                                    for (int order_idx = -1; order_idx < 5; order_idx++)
                                                                    {
                                                                        if (enlargement == 0 && order_idx >= 0)
                                                                            break;
                                                                        int enl_idx = GetUsedEnlargementIndex(order_idx);
                                                                        int dx = 0, dy = 0;
                                                                        if (!GetEnlargementTileB(enlargement, enl_idx, hflip_glyph, vflip_glyph, main_tile_idx, anim_frame_idx, ref ntile, ref autodraw, ref dx, ref dy))
                                                                            continue;

                                                                        int draw_map_x = mapx + dx + (adj_x - mapx);
                                                                        int draw_map_y = mapy + dy + (adj_y - mapy);

                                                                        /* Top row enlargement positions and monster shadows wait for the
                                                                           end of the frame */
                                                                        bool frame_delayed = (enlargement > 0 && enl_idx >= 0 && enl_idx <= 2) || layer_idx == (int)layer_types.MAX_LAYERS;

                                                                        PaintMapTile(canvas, frame_delayed, textPaint, paint, ref currentCell, ref currentLayerInfo, layer_idx, mapx, mapy, draw_map_x, draw_map_y, dx, dy, ntile, width, height,
                                                                            offsetX, offsetY, usedOffsetX, usedOffsetY, base_move_offset_x, base_move_offset_y, object_move_offset_x, object_move_offset_y,
                                                                            scaled_y_height_change, pit_border, targetscale, generalcountervalue, usedFontSize, mapFontAscent,
                                                                            monster_height, is_monster_like_layer, is_object_like_layer, obj_in_pit, obj_height, is_missile_layer, missile_height,
                                                                            loc_is_you, canspotself, tileflag_halfsize, tileflag_normalobjmissile, tileflag_fullsizeditem, tileflag_floortile, tileflag_height_is_clipping,
                                                                            hflip_glyph, vflip_glyph, otmp_round, autodraw, drawwallends, breatheanimations, generalcounterdiff, canvaswidth, canvasheight, enlargement, usingGL, usingMipMap, fixRects, fixFiltering,
                                                                            isPointerHoveringOnTile, mapLookMode, lighterDarkening, alternativeLayerDrawing, tileBatching, targetingAreaShown, targetingPulseStep, ref spriteRecord); //, ref minDrawX, ref maxDrawX, ref minDrawY, ref maxDrawY, ref _enlBmpMinX, ref _enlBmpMaxX, ref _enlBmpMinY, ref _enlBmpMaxY);
                                                                    }
                                                                }

                                                                if (layer_idx == (int)layer_types.LAYER_OBJECT)
                                                                    CollectItemTwinkleCandidate(mapx, mapy, ref currentLayerInfo, currentObjCell, ref spriteRecord, itemTwinkles, zoomMiniMode, twinkleTick, width);
                                                            }
                                                        }
                                                    }
                                                }

                                                if (_tileBatch.TotalCount > 0)
                                                {
                                                    SKColor savedColor = paint.Color;
                                                    SKColorFilter savedFilter = paint.ColorFilter;
                                                    paint.Color = SKColors.White;
                                                    paint.ColorFilter = null;
                                                    for (int sheet = 0; sheet < GHConstants.MaxTileSheets; sheet++)
                                                    {
                                                        if (_tileBatch.Count(sheet) == 0)
                                                            continue;
                                                        StartProfiling(GHProfilingStyle.Bitmap);
                                                        int drawn = _tileBatch.Flush(canvas, sheet,
                                                            sheet < TileMap.Length ? TileMap[sheet] : null, paint
#if GNH_MAUI
                                                            , new SKSamplingOptions(SKFilterMode.Nearest,
                                                                usingGL && usingMipMap ? SKMipmapMode.Nearest : SKMipmapMode.None)
#endif
                                                            );
                                                        StopProfiling(GHProfilingStyle.Bitmap);
                                                        if (drawn > 0)
                                                            CountSheetDraw(sheet);
                                                    }
                                                    paint.Color = savedColor;
                                                    paint.ColorFilter = savedFilter;
                                                }

                                                switch (layer_idx)
                                                {
                                                    /* Darkening at the end of layers */
                                                    case (int)layer_types.LAYER_OBJECT:
                                                    {
                                                        for (int mapx = startX; mapx <= endX; mapx++)
                                                        {
                                                            for (int mapy = startY; mapy <= endY; mapy++)
                                                            {
                                                                ref MapData currentCell = ref _mapData[mapx, mapy];
                                                                ref LayerInfo currentLayerInfo = ref currentCell.Layers;
                                                                //bool darken = DarkenedPos(ref currentLayerInfo);
                                                                bool validpos = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_L_LEGAL) != 0 && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0;
                                                                bool invalidpos = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_L_ILLEGAL) != 0 && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0;

                                                                // Draw rectangle with blend mode in bottom half
                                                                //if (darken)
                                                                //{
                                                                    // tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                    // ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                    // DoDarkening(canvas, paint, tx, ty, width, height, GetDarkenPercentage(ref currentLayerInfo, lighterDarkening));
                                                                //}
                                                                if (validpos)
                                                                {
                                                                    paint.Color = new SKColor((byte)0, (byte)255, (byte)0, (byte)(targetingAreaShown ? 24 : 72));
                                                                    SKBlendMode old_bm = paint.BlendMode;
                                                                    paint.BlendMode = SKBlendMode.SrcOver;
                                                                    tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                    ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                    SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                                                                    StartProfiling(GHProfilingStyle.Rect);
                                                                    canvas.DrawRect(targetrect, paint);
                                                                    //enlCanvas.DrawRect(targetrect, paint);
                                                                    StopProfiling(GHProfilingStyle.Rect);
                                                                    paint.BlendMode = old_bm;
                                                                }
                                                                else if (invalidpos)
                                                                {
                                                                    paint.Color = new SKColor((byte)255, (byte)0, (byte)0, (byte)72);
                                                                    SKBlendMode old_bm = paint.BlendMode;
                                                                    paint.BlendMode = SKBlendMode.SrcOver;
                                                                    tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                    ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                    SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                                                                    StartProfiling(GHProfilingStyle.Rect);
                                                                    canvas.DrawRect(targetrect, paint);
                                                                    //enlCanvas.DrawRect(targetrect, paint);
                                                                    StopProfiling(GHProfilingStyle.Rect);
                                                                    paint.BlendMode = old_bm;
                                                                }

                                                                if (targetingAreaShown && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA) != 0)
                                                                {
                                                                    tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                    ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                    DrawTargetingAreaCell(canvas, paint, new SKRect(tx, ty, tx + width, ty + height), mapx, mapy, currentLayerInfo.layer_flags);
                                                                }

                                                                if (coloredXRayVision)
                                                                {
                                                                    if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_V_XRAY_VISION) != 0)
                                                                    {
                                                                        paint.Color = new SKColor((byte)0, (byte)128, (byte)255, (byte)32);
                                                                        SKBlendMode old_bm = paint.BlendMode;
                                                                        paint.BlendMode = SKBlendMode.SrcOver;
                                                                        tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                        ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                        SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                                                                        StartProfiling(GHProfilingStyle.Rect);
                                                                        canvas.DrawRect(targetrect, paint);
                                                                        //enlCanvas.DrawRect(targetrect, paint);
                                                                        StopProfiling(GHProfilingStyle.Rect);
                                                                        paint.BlendMode = old_bm;
                                                                    }
                                                                }
                                                            }
                                                        }
                                                        /* Above every object, below monsters */
                                                        DrawItemTwinkles(canvas, twinkleTick, width, mainCounter2AnimationMultiplier);
                                                        break;
                                                    }
                                                    /* Enlargement bitmaps */
                                                    case (int)layer_types.MAX_LAYERS:
                                                    canvas.Save();
                                                    try
                                                    {
                                                        int frameCmdCount = _drawCommands.Count;
                                                        for (int i = 0; i < frameCmdCount; i++)
                                                            ReplayDrawCommand(canvas, paint, in _drawCommands[i], targetscale, usingGL, usingMipMap, fixRects, fixFiltering);
                                                        _lastDrawCommandCount = frameCmdCount;
                                                        canvas.Restore();
                                                        canvas.Save();

                                                        paint.Color = SKColors.Black;
                                                        for (int mapx = startX; mapx <= endX; mapx++)
                                                        {
                                                            for (int mapy = startY; mapy <= endY; mapy++)
                                                            {
                                                                ref MapData currentCell = ref _mapData[mapx, mapy];
                                                                ref LayerInfo currentLayerInfo = ref currentCell.Layers;
                                                                bool ascension_radiance = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_ASCENSION_RADIANCE) != 0
                                                                    && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0;
                                                                if (ascension_radiance)
                                                                {
                                                                    float multiplier = 1.0f - Math.Min(1.0f, 0.3f + (float)Math.Sqrt(Math.Pow(mapx - _local_ux, 2) + Math.Pow(mapy - _local_uy, 2)) / 6.0f);
                                                                    int val = (int)(multiplier * 255);
                                                                    SKColor color = new SKColor((byte)val, (byte)val, (byte)val);

                                                                    paint.Color = color;
                                                                    SKBlendMode old_bm = paint.BlendMode;
                                                                    paint.BlendMode = SKBlendMode.Screen;
                                                                    tx = (offsetX + usedOffsetX + width * (float)mapx);
                                                                    ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);
                                                                    SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                                                                    StartProfiling(GHProfilingStyle.Rect);
                                                                    canvas.DrawRect(targetrect, paint);
                                                                    StopProfiling(GHProfilingStyle.Rect);
                                                                    paint.BlendMode = old_bm;
                                                                    if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
                                                                    {
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.5f * width, ty + 0.5f * height, 15f * targetscale, generalcountervalue, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.25f * width, ty + 0.25f * height, 10f * targetscale, generalcountervalue - 10, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.75f * width, ty + 0.25f * height, 10f * targetscale, generalcountervalue - 20, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.25f * width, ty + 0.75f * height, 10f * targetscale, generalcountervalue - 30, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.75f * width, ty + 0.75f * height, 10f * targetscale, generalcountervalue - 40, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.5f * width, ty, 7f * targetscale, generalcountervalue - 50, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + 0.5f * width, ty + height, 7f * targetscale, generalcountervalue - 60, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx, ty + 0.5f * height, 7f * targetscale, generalcountervalue - 70, true);
                                                                        UIUtils.DrawSparkle(canvas, paint, tx + width, ty + 0.5f * height, 7f * targetscale, generalcountervalue - 80, true);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                        break;
                                                    }
                                                    finally
                                                    {
                                                        canvas.Restore();
                                                        _drawCommands.Clear();
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        /* Cursor */
                        if (useAscii && CursorStyle == TTYCursorStyle.BlinkingUnderline && CursorIsOn && _localMapCursorX >= 1 && _localMapCursorY >= 0)
                        {
                            int cx = _localMapCursorX, cy = _localMapCursorY;
                            str = "_";
                            textPaint.Color = SKColors.White;
                            tx = (offsetX + usedOffsetX + width * (float)cx);
                            ty = (offsetY + usedOffsetY + height * (float)cy);
                            //canvas.DrawText(str, tx, ty, textPaint);
                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        }

                        /* The gamepad's pointer, and the Facing style's line, over the map's squares, and the tinted
                           creature's name above it; A's hint reads Talk while the faced square shows a peaceful
                           creature or pet */
                        int markerSector = _localGamepadFacing >= 0 ? _localGamepadFacing : _localGamepadAimSector;
                        if (markerSector >= 0)
                        {
                            float markerMapLeft = offsetX + usedOffsetX + _localGamepadHeroMoveOffsetX;
                            float markerMapTop = offsetY + usedOffsetY + mapFontAscent + _localGamepadHeroMoveOffsetY;
                            if (_localGamepadLockArrowOpacity > 0f)
                                DrawGamepadDiagonalLockArrows(canvas, textPaint, markerSector, _localGamepadLockArrowOpacity,
                                    markerMapLeft, markerMapTop, width, height);
                            DrawGamepadFacingMarker(canvas, textPaint, markerSector, _localGamepadFacing >= 0 && _localGamepadFacingLine,
                                markerMapLeft, markerMapTop, width, height);
                            if (_localGamepadAimLabel != null && _localGamepadAimX >= 0)
                                DrawMapSquareLabel(canvas, textPaint, _gamepadAimLabelLayout, _localGamepadAimLabel, _localGamepadAimLabelColor,
                                    GHConstants.WindowMessageFontSize * messageBaseTextScale, _localGamepadAimX, _localGamepadAimY,
                                    markerMapLeft, markerMapTop, width, height, 2.5f * width, 0, false, canvaswidth);
                        }
                        Interlocked.Exchange(ref _gamepadFacedTalkShown, _localGamepadFacing >= 0 && _localGamepadFacedTalk ? 1 : 0);

                        /* The look cursor's square's description above it */
                        if (_localLookLabel != null)
                        {
                            float lookLabelFontSize = GHConstants.WindowMessageFontSize * messageBaseTextScale;
                            DrawMapSquareLabel(canvas, textPaint, _lookLabelLayout, _localLookLabel, SKColors.White,
                                lookLabelFontSize, _localMapCursorX, _localMapCursorY, offsetX + usedOffsetX,
                                offsetY + usedOffsetY + mapFontAscent, width, height,
                                Math.Max(4f * width, 14f * lookLabelFontSize), LookLabelMaxLines, true, canvaswidth);
                        }
                    }

                    /* Screen Filter */
                    foreach (GHScreenFilter ft in _localScreenFilters)
                    {
                        SKColor fillcolor = SKColors.White;
                        fillcolor = ft.GetColor(generalcountervalue);
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = fillcolor;
                        SKRect filterrect = new SKRect(0, 0, canvaswidth, canvasheight);
                        StartProfiling(GHProfilingStyle.Rect);
                        canvas.DrawRect(filterrect, textPaint.Paint);
                        StopProfiling(GHProfilingStyle.Rect);
                    }

                    /* Floating Texts */
                    if (!useAscii)
                    {
                        textPaint.BypassBlobCache = BypassFloatingTextBlobCache;
                        foreach (GHFloatingText ft in _localFloatingTexts)
                        {
                            SKPoint p;
                            float relativestrokewidth = 0.0f;
                            SKColor strokecolor = SKColors.White;
                            SKColor fillcolor = SKColors.White;
                            p = ft.GetPosition(maincountervalue);
                            fillcolor = ft.GetColor(maincountervalue);
                            textPaint.Typeface = ft.GetTypeface(maincountervalue);
                            textPaint.TextSize = usedFontSize * ft.GetRelativeTextSize(maincountervalue);
                            relativestrokewidth = ft.GetRelativeOutlineWidth(maincountervalue);
                            strokecolor = ft.GetOutlineColor(maincountervalue);
                            str = ft.GetText(maincountervalue);
                            textPaint.MeasureText(str, ref textBounds);
                            tx = (offsetX + usedOffsetX + width * p.X - textBounds.Width / 2);
                            ty = (offsetY + usedOffsetY + height * p.Y - textBounds.Height / 2);
                            if (relativestrokewidth > 0)
                            {
                                textPaint.Style = SKPaintStyle.Stroke;
                                textPaint.StrokeWidth = textPaint.TextSize * relativestrokewidth;
                                textPaint.Color = strokecolor;
                                StartProfiling(GHProfilingStyle.Text);
                                //canvas.DrawText(str, tx, ty, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                                StopProfiling(GHProfilingStyle.Text);
                            }
                            textPaint.Style = SKPaintStyle.Fill;
                            textPaint.Color = fillcolor;
                            StartProfiling(GHProfilingStyle.Bitmap);
                            //canvas.DrawText(str, tx, ty, textPaint);
                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                            StopProfiling(GHProfilingStyle.Bitmap);
                        }
                        textPaint.BypassBlobCache = false;
                        if (_localScreenText != null)
                        {
                            /* Sized from its own string, so each screen text is a new font bucket that no later text reuses */
                            textPaint.BypassBlobCache = true;
                            float targetwidth = 0, yoffsetpct = 0, relativestrokewidth = 0, relativesuperstrokewidth = 0, relativesubstrokewidth = 0;
                            SKColor strokecolor = SKColors.White, superstrokecolor = SKColors.White, substrokecolor = SKColors.White;
                            SKColor fillcolor = SKColors.White;
                            float maxfontsize = 9999.0f;
                            double canvasheightscale = gamePageHeight / Math.Max(1.0, canvasViewHeight);
                            fillcolor = _localScreenText.GetTextColor(maincountervalue);
                            textPaint.Typeface = _localScreenText.GetTextTypeface(maincountervalue);
                            targetwidth = Math.Min(canvaswidth, canvasheight * (float)canvasheightscale) * _localScreenText.GetMainTextSizeRelativeToScreenWidth(maincountervalue);
                            maxfontsize = _localScreenText.GetMainTextMaxFontSize(maincountervalue);
                            yoffsetpct = _localScreenText.GetYOffsetPctOfScreen(maincountervalue);
                            relativestrokewidth = _localScreenText.GetRelativeTextOutlineWidth(maincountervalue);
                            strokecolor = _localScreenText.GetTextOutlineColor(maincountervalue);
                            str = _localScreenText.GetText(maincountervalue);
                            bool useFontSizeStr = str == null || str.Length < 5;
                            textPaint.TextSize = usedFontSize;
                            textPaint.MeasureText(useFontSizeStr ? _fontSizeString : str, ref textBounds);
                            if (textBounds.Width > 0)
                            {
                                float relativesize = targetwidth / Math.Max(1.0f, textBounds.Width);
                                //if (relativesize > maxfontsize)
                                //    relativesize = maxfontsize;
                                textPaint.TextSize = usedFontSize * relativesize;
                            }

                            textPaint.MeasureText(str, ref textBounds);
                            float maintextascent = textPaint.FontMetrics.Ascent;
                            float maintextdescent = textPaint.FontMetrics.Descent;

                            tx = (canvaswidth / 2 - textBounds.Width / 2);
                            ty = (canvasheight / 2 - textBounds.Height / 2 - (maintextascent + maintextdescent) / 2) + yoffsetpct * canvasheight;
                            StartProfiling(GHProfilingStyle.Text);
                            /* Shadow first */
                            {
                                textPaint.Color = SKColors.Black.WithAlpha(fillcolor.Alpha);
                                textPaint.MaskFilter = _blur;
                                float offset = textPaint.TextSize / 15;
                                //canvas.DrawText(str, tx + offset, ty + offset, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, str, tx + offset, ty + offset);
                                textPaint.MaskFilter = null;
                            }

                            if (relativestrokewidth > 0)
                            {
                                textPaint.Style = SKPaintStyle.Stroke;
                                textPaint.StrokeWidth = textPaint.TextSize * relativestrokewidth;
                                textPaint.Color = strokecolor;
                                //canvas.DrawText(str, tx, ty, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                            }

                            textPaint.Style = SKPaintStyle.Fill;
                            textPaint.Color = fillcolor;
                            //canvas.DrawText(str, tx, ty, textPaint);
                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                            StopProfiling(GHProfilingStyle.Text);

                            float maintextsize = textPaint.TextSize;
                            float maintextspacing = textPaint.FontSpacing;
                            float maintexty = ty;

                            if (_localScreenText.HasSuperText)
                            {
                                fillcolor = _localScreenText.GetSuperTextColor(maincountervalue);
                                textPaint.Typeface = _localScreenText.GetSuperTextTypeface(maincountervalue);
                                textPaint.TextSize = maintextsize * _localScreenText.GetSuperTextSizeRelativeToMainText(maincountervalue);
                                relativesuperstrokewidth = _localScreenText.GetRelativeSuperTextOutlineWidth(maincountervalue);
                                superstrokecolor = _localScreenText.GetSuperTextOutlineColor(maincountervalue);
                                str = _localScreenText.GetSuperText(maincountervalue);
                                textPaint.MeasureText(str, ref textBounds);
                                tx = (canvaswidth / 2 - textBounds.Width / 2);
                                ty = maintexty + maintextascent - textPaint.FontMetrics.Descent;

                                StartProfiling(GHProfilingStyle.Text);
                                /* Shadow first */
                                {
                                    SKMaskFilter oldfilter = textPaint.MaskFilter;
                                    textPaint.Color = SKColors.Black.WithAlpha(fillcolor.Alpha);
                                    textPaint.MaskFilter = _blur;
                                    float offset = textPaint.TextSize / 15;
                                    //canvas.DrawText(str, tx + offset, ty + offset, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, str, tx + offset, ty + offset);
                                    textPaint.MaskFilter = null;
                                }

                                if (relativesuperstrokewidth > 0)
                                {
                                    textPaint.Style = SKPaintStyle.Stroke;
                                    textPaint.StrokeWidth = textPaint.TextSize * relativesuperstrokewidth;
                                    textPaint.Color = superstrokecolor;
                                    //canvas.DrawText(str, tx, ty, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                                }

                                textPaint.Style = SKPaintStyle.Fill;
                                textPaint.Color = fillcolor;
                                //canvas.DrawText(str, tx, ty, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                                StopProfiling(GHProfilingStyle.Text);
                            }

                            if (_localScreenText.HasSubText)
                            {
                                fillcolor = _localScreenText.GetSubTextColor(maincountervalue);
                                textPaint.Typeface = _localScreenText.GetSubTextTypeface(maincountervalue);
                                textPaint.TextSize = maintextsize * _localScreenText.GetSubTextSizeRelativeToMainText(maincountervalue);
                                relativesubstrokewidth = _localScreenText.GetRelativeSubTextOutlineWidth(maincountervalue);
                                substrokecolor = _localScreenText.GetSubTextOutlineColor(maincountervalue);
                                str = _localScreenText.GetSubText(maincountervalue);
                                textPaint.MeasureText(str, ref textBounds);
                                tx = (canvaswidth / 2 - textBounds.Width / 2);
                                ty = maintexty + maintextdescent - textPaint.FontMetrics.Ascent;

                                StartProfiling(GHProfilingStyle.Text);
                                /* Shadow first */
                                {
                                    SKMaskFilter oldfilter = textPaint.MaskFilter;
                                    textPaint.Color = SKColors.Black.WithAlpha(fillcolor.Alpha);
                                    textPaint.MaskFilter = _blur;
                                    float offset = textPaint.TextSize / 15;
                                    //canvas.DrawText(str, tx + offset, ty + offset, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, str, tx + offset, ty + offset);
                                    textPaint.MaskFilter = null;
                                }

                                if (relativesubstrokewidth > 0)
                                {
                                    textPaint.Style = SKPaintStyle.Stroke;
                                    textPaint.StrokeWidth = textPaint.TextSize * relativesubstrokewidth;
                                    textPaint.Color = substrokecolor;
                                    //canvas.DrawText(str, tx, ty, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                                    textPaint.Style = SKPaintStyle.Fill;
                                }

                                textPaint.Style = SKPaintStyle.Fill;
                                textPaint.Color = fillcolor;
                                //canvas.DrawText(str, tx, ty, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                                StopProfiling(GHProfilingStyle.Text);
                            }
                            textPaint.BypassBlobCache = false;
                        }
                        foreach (GHConditionText ft in _localConditionTexts)
                        {
                            float relativestrokewidth = 0.0f;
                            SKColor strokecolor = SKColors.White;
                            SKColor fillcolor = SKColors.White;
                            float relativetoscreenwidth = 0.0f;
                            string sampletext = "";
                            fillcolor = ft.GetColor(maincountervalue);
                            textPaint.Typeface = ft.GetTypeface(maincountervalue);
                            relativetoscreenwidth = ft.GetRelativeSampleTextSize(maincountervalue);
                            relativestrokewidth = ft.GetRelativeOutlineWidth(maincountervalue);
                            strokecolor = ft.GetOutlineColor(maincountervalue);
                            str = ft.GetText(maincountervalue);

                            textPaint.TextSize = usedFontSize;
                            sampletext = ft.GetSampleText();
                            textPaint.MeasureText(sampletext, ref textBounds);
                            if (textBounds.Width > 0)
                            {
                                float relativesize = relativetoscreenwidth * Math.Min(canvaswidth, canvasheight) / textBounds.Width;
                                textPaint.TextSize = usedFontSize * relativesize;
                            }

                            //textPaint.TextAlign = SKTextAlign.Center;
                            tx = canvaswidth / 2;
                            string condsecondline = null;
                            if (ft.FitsBetweenSideButtons())
                            {
                                /* Centered between the orb column drawn later in this paint and the stone buttons beside the text */
                                float condbasesize = textPaint.TextSize;
                                /* The outline extends half its stroke width beyond each end */
                                float condoutlinewidth = condbasesize * relativestrokewidth;
                                float condsidegap = 5.0f * inverse_canvas_scale;
                                float condlinetop = statusBarSkiaHeight + 1.5f * inverse_canvas_scale * (float)stdButtonHeight;
                                float condleftedge = 5.0f + (float)stdRefButtonWidth * inverse_canvas_scale + condsidegap;
                                float condminwidth = 0.4f * canvaswidth;
                                float condlineheight = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;

                                float condrightedge = GetStoneButtonsLeftLimit(condlinetop, condlinetop + condlineheight, canvaswidth, inverse_canvas_scale,
                                    stoneButtonGridX, stoneButtonGridY, stoneButtonGridWidth, stdButtonWidth, stdButtonHeight, stoneButtonRowSpans) - condsidegap;
                                float condavailwidth = Math.Max(condminwidth, 2 * Math.Min(tx - condleftedge, condrightedge - tx));
                                textPaint.MeasureText(str, ref textBounds);
                                float condtextwidth = textBounds.Width + condoutlinewidth;
                                float condfitscale = condtextwidth > condavailwidth ? condavailwidth / condtextwidth : 1.0f;

                                string condwrapfirst, condwrapsecond;
                                if (condfitscale < GHConstants.ConditionTextMinimumFitScale && ft.TryGetWrappedLines(out condwrapfirst, out condwrapsecond))
                                {
                                    condrightedge = GetStoneButtonsLeftLimit(condlinetop, condlinetop + condlineheight + textPaint.FontSpacing, canvaswidth, inverse_canvas_scale,
                                        stoneButtonGridX, stoneButtonGridY, stoneButtonGridWidth, stdButtonWidth, stdButtonHeight, stoneButtonRowSpans) - condsidegap;
                                    float condwrapavailwidth = Math.Max(condminwidth, 2 * Math.Min(tx - condleftedge, condrightedge - tx));
                                    textPaint.MeasureText(condwrapfirst, ref textBounds);
                                    float condwrapwidth = textBounds.Width;
                                    textPaint.MeasureText(condwrapsecond, ref textBounds);
                                    condwrapwidth = Math.Max(condwrapwidth, textBounds.Width) + condoutlinewidth;
                                    float condwrapscale = condwrapwidth > condwrapavailwidth ? condwrapavailwidth / condwrapwidth : 1.0f;
                                    if (condwrapscale > condfitscale)
                                    {
                                        condfitscale = condwrapscale;
                                        str = condwrapfirst;
                                        condsecondline = condwrapsecond;
                                    }
                                }
                                textPaint.TextSize = condbasesize * condfitscale;
                            }
                            ty = statusBarSkiaHeight + 1.5f * inverse_canvas_scale * (float)stdButtonHeight - textPaint.FontMetrics.Ascent;
                            StartProfiling(GHProfilingStyle.Text);
                            int condlinecount = condsecondline != null ? 2 : 1;
                            int condlineidx;
                            for (condlineidx = 0; condlineidx < condlinecount; condlineidx++)
                            {
                                string condlinestr = condlineidx == 0 ? str : condsecondline;
                                float condliney = ty + condlineidx * textPaint.FontSpacing;
                                if (relativestrokewidth > 0)
                                {
                                    textPaint.Style = SKPaintStyle.Stroke;
                                    textPaint.StrokeWidth = textPaint.TextSize * relativestrokewidth;
                                    textPaint.Color = strokecolor;
                                    //canvas.DrawText(str, tx, ty, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, condlinestr, tx, condliney, SKTextAlign.Center);
                                }
                                textPaint.Style = SKPaintStyle.Fill;
                                textPaint.Color = fillcolor;
                                //canvas.DrawText(str, tx, ty, textPaint);
                                textPaint.DrawTextOnCanvas(canvas, condlinestr, tx, condliney, SKTextAlign.Center);
                            }
                            StopProfiling(GHProfilingStyle.Text);
                            //textPaint.TextAlign = SKTextAlign.Left;
                        }
                        foreach (GHGUIEffect eff in _localGuiEffects)
                        {
                            SKPoint p;
                            SKColor effcolor;
                            p = eff.GetPosition(maincountervalue);
                            effcolor = eff.GetColor(maincountervalue);
                            tx = offsetX + usedOffsetX + width * p.X;
                            ty = offsetY + usedOffsetY + height * p.Y + mapFontAscent;
                            textPaint.Color = effcolor;
                            StartProfiling(GHProfilingStyle.Bitmap);
                            switch (eff.Style)
                            {
                                case (int)gui_effect_types.GUI_EFFECT_SEARCH:
                                    for (int search_x = -1; search_x <= 1; search_x++)
                                    {
                                        for (int search_y = -1; search_y <= 1; search_y++)
                                        {
                                            if (search_x == 0 && search_y == 0)
                                                continue;
                                            if (p.X + search_x < 1 || p.X + search_x >= GHConstants.MapCols
                                                || p.Y + search_y < 0 || p.Y + search_y >= GHConstants.MapRows)
                                                continue;
                                            float rectsize = Math.Min(width, height);
                                            float rectxmargin = (width - rectsize) / 2;
                                            float rectymargin = (height - rectsize) / 2;
                                            float rectleft = tx + search_x * width + rectxmargin;
                                            float recttop = ty + search_y * height + rectymargin;
                                            SKRect effRect = new SKRect(rectleft, recttop, rectleft + rectsize, recttop + rectsize);
                                            SKRect sourcerect = new SKRect(0, 0, GHApp._searchBitmap.Width, GHApp._searchBitmap.Height);
                                            UIUtils.MaybeFixRects(ref sourcerect, ref effRect, targetscale, usingGL, fixRects, fixFiltering);
                                            canvas.DrawImage(GHApp._searchBitmap, sourcerect, effRect
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            , textPaint.Paint);
                                        }
                                    }
                                    break;
                                case (int)gui_effect_types.GUI_EFFECT_WAIT:
                                    {
                                        float rectsize = Math.Min(width, height);
                                        float rectxmargin = (width - rectsize) / 2;
                                        float rectymargin = (height - rectsize) / 2;
                                        float rectleft = tx + rectxmargin;
                                        float recttop = ty + rectymargin;
                                        SKRect effRect = new SKRect(rectleft, recttop, rectleft + rectsize, recttop + rectsize);
                                        SKRect sourcerect = new SKRect(0, 0, GHApp._waitBitmap.Width, GHApp._waitBitmap.Height);
                                        UIUtils.MaybeFixRects(ref sourcerect, ref effRect, targetscale, usingGL, fixRects, fixFiltering);
                                        canvas.DrawImage(GHApp._waitBitmap, effRect
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , textPaint.Paint);
                                    }
                                    break;
#if GNH_MAUI && ENABLE_RUNTIME_EFFECTS
                                case (int)gui_effect_types.GUI_EFFECT_LIGHTNING:
                                case (int)gui_effect_types.GUI_EFFECT_FIRE:
                                case (int)gui_effect_types.GUI_EFFECT_FREEZE:
                                case (int)gui_effect_types.GUI_EFFECT_MAGIC_HIT:
                                case (int)gui_effect_types.GUI_EFFECT_STUN_HIT:
                                case (int)gui_effect_types.GUI_EFFECT_DEATH_MAGIC:
                                    if (usingGL && runtimeEffects)
                                    {
                                        SKRuntimeEffect effect;
                                        int divisor = 50;
                                        switch ((gui_effect_types)eff.Style)
                                        {
                                            case gui_effect_types.GUI_EFFECT_LIGHTNING:
                                                effect = GHApp.LightningEffect;
                                                break;
                                            case gui_effect_types.GUI_EFFECT_FIRE:
                                                effect = GHApp.FlameHitEffect;
                                                break;
                                            case gui_effect_types.GUI_EFFECT_FREEZE:
                                                effect = GHApp.FreezeHitEffect;
                                                break;
                                            case gui_effect_types.GUI_EFFECT_MAGIC_HIT:
                                                effect = GHApp.MagicHitEffect;
                                                break;
                                            case gui_effect_types.GUI_EFFECT_STUN_HIT:
                                                effect = GHApp.StunHitEffect;
                                                break;
                                            case gui_effect_types.GUI_EFFECT_DEATH_MAGIC:
                                                effect = GHApp.DeathMagicEffect;
                                                divisor = 100;
                                                break;
                                            default:
                                                effect = GHApp.LightningEffect;
                                                break;
                                        }
                                        
                                        float hitTime = Math.Max(0f, Math.Min(1f, (float)(maincountervalue - eff.CreatedAt) / divisor));
                                        var uniforms = new SKRuntimeEffectUniforms(effect);
                                        uniforms["time"] = hitTime;
                                        uniforms["tileSize"] = width;
                                        using var shader = effect.ToShader(uniforms);
                                        using var paint = new SKPaint
                                        {
                                            Shader = shader,
                                            BlendMode = SKBlendMode.Plus // additive glow
                                        };
                                        canvas.Save();
                                        canvas.Translate(tx + width / 2, ty + height / 2);
                                        float effectSize = width * 3f;
                                        canvas.DrawRect(
                                            -effectSize,
                                            -effectSize,
                                            effectSize * 2,
                                            effectSize * 2,
                                            paint);
                                        canvas.Restore();
                                    }
                                    break;
#endif
                                case (int)gui_effect_types.GUI_EFFECT_POLEARM:
                                    {
                                        canvas.Save();
                                        try
                                        {
                                            int dx = eff.X2 - eff.X1;
                                            int dy = eff.Y2 - eff.Y1;
                                            if (dx == 0 && dy == 0)
                                                break;

                                            float length;
                                            canvas.Translate(tx + width / 2, ty + height / 2);
                                            if (dx == 0)
                                            {
                                                canvas.RotateDegrees(dy < 0 ? 0f : 180f);
                                                length = Math.Abs(dy * height);
                                            }
                                            else if (dy == 0)
                                            {
                                                canvas.RotateDegrees(dx < 0 ? -90f : 90f);
                                                length = Math.Abs(dx * width);
                                            }
                                            else
                                            {
                                                canvas.RotateRadians((float)Math.Atan2(-dx * width, dy * height) + (float)Math.PI);
                                                length = (float)Math.Sqrt(Math.Pow(dx * width, 2) + Math.Pow(dy * height, 2));
                                            }
                                            /* Secondary drawing first */
#if GNH_MAUI && !SKIASHARP_3119
                                            using (SKPathBuilder path = new SKPathBuilder())
#else
                                            using (SKPath path = new SKPath())
#endif
                                            {
                                                switch (eff.SubType)
                                                {
                                                    case (int)gui_polearm_types.GUI_POLEARM_LANCE: /* Handle */
                                                        path.MoveTo(-0.04f * width, 0f);
                                                        path.LineTo(0.04f * width, 0f);
                                                        path.LineTo(0.04f * width, -0.52f * width);
                                                        path.LineTo(-0.04f * width, -0.52f * width);
                                                        path.LineTo(-0.04f * width, 0f);
                                                        path.Close();
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = eff.GetSecondaryColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.015f * width, -0.05f * width);
                                                            path2.LineTo(0.015f * width, -0.05f * width);
                                                            path2.LineTo(0.015f * width, -0.47f * width);
                                                            path2.LineTo(-0.015f * width, -0.47f * width);
                                                            path2.LineTo(-0.015f * width, -0.05f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                    default:
                                                        break;
                                                }
                                            }
                                            /* Primary drawing */
#if GNH_MAUI && !SKIASHARP_3119
                                            using (SKPathBuilder path = new SKPathBuilder())
#else
                                            using (SKPath path = new SKPath())
#endif
                                            {
                                                switch (eff.SubType)
                                                {
                                                    case (int)gui_polearm_types.GUI_POLEARM_SPEAR:
                                                        path.MoveTo(-0.04f * width, 0f);
                                                        path.LineTo(0.04f * width, 0f);
                                                        path.LineTo(0.04f * width, -length + 0.4f * width);
                                                        path.LineTo(-0.04f * width, -length + 0.4f * width);
                                                        path.LineTo(-0.04f * width, 0f);
                                                        path.Close();
                                                        textPaint.Color = eff.GetColor(maincountervalue);
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.015f * width, -0.05f * width);
                                                            path2.LineTo(0.015f * width, -0.05f * width);
                                                            path2.LineTo(0.015f * width, -length + 0.35f * width);
                                                            path2.LineTo(-0.015f * width, -length + 0.35f * width);
                                                            path2.LineTo(-0.015f * width, -0.05f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                    case (int)gui_polearm_types.GUI_POLEARM_LANCE:
                                                        path.MoveTo(-0.12f * width, -0.52f * width);
                                                        path.LineTo(0.12f * width, -0.52f * width);
                                                        path.LineTo(0.05f * width, -0.68f * width);
                                                        path.LineTo(0f, -length - 0.2f * width);
                                                        path.LineTo(-0.05f * width, -0.68f * width);
                                                        path.LineTo(-0.12f * width, -0.52f * width);
                                                        path.Close();
                                                        textPaint.Color = eff.GetColor(maincountervalue);
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.08f * width, -0.58f * width);
                                                            path2.LineTo(0.08f * width, -0.58f * width);
                                                            path2.LineTo(0.02f * width, -0.74f * width);
                                                            path2.LineTo(0f, -length - 0.14f * width);
                                                            path2.LineTo(-0.02f * width, -0.74f * width);
                                                            path2.LineTo(-0.08f * width, -0.58f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                    case (int)gui_polearm_types.GUI_POLEARM_THRUSTED:
                                                    case (int)gui_polearm_types.GUI_POLEARM_POLEAXE:
                                                    default:
                                                        path.MoveTo(-0.05f * width, 0f);
                                                        path.LineTo(0.05f * width, 0f);
                                                        path.LineTo(0.05f * width, -length);
                                                        path.LineTo(-0.05f * width, -length);
                                                        path.LineTo(-0.05f * width, 0f);
                                                        path.Close();
                                                        textPaint.Color = eff.GetColor(maincountervalue);
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.02f * width, -0.05f * width);
                                                            path2.LineTo(0.02f * width, -0.05f * width);
                                                            path2.LineTo(0.02f * width, -length - 0.05f * width);
                                                            path2.LineTo(-0.02f * width, -length - 0.05f * width);
                                                            path2.LineTo(-0.02f * width, -0.05f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                }
                                            }
                                            /* Secondary drawing last */
#if GNH_MAUI && !SKIASHARP_3119
                                            using (SKPathBuilder path = new SKPathBuilder())
#else
                                            using (SKPath path = new SKPath())
#endif
                                            {
                                                switch (eff.SubType)
                                                {
                                                    case (int)gui_polearm_types.GUI_POLEARM_SPEAR: /* Spearhead */
                                                        path.MoveTo(-0.06f * width, -length + 0.4f * width);
                                                        path.LineTo(0.06f * width, -length + 0.4f * width);
                                                        path.LineTo(0f, -length);
                                                        path.LineTo(-0.06f * width, -length + 0.4f * width);
                                                        path.Close();
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = eff.GetSecondaryColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.025f * width, -length + 0.35f * width);
                                                            path2.LineTo(0.025f * width, -length + 0.35f * width);
                                                            path2.LineTo(0f, -length + 0.05f * width);
                                                            path2.LineTo(-0.025f * width, -length + 0.35f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                    case (int)gui_polearm_types.GUI_POLEARM_POLEAXE: /* Polearm head */
                                                    case (int)gui_polearm_types.GUI_POLEARM_THRUSTED: /* Polearm head */
                                                        /* Tip */
                                                        path.MoveTo(-0.04f * width, -length);
                                                        path.LineTo(0.04f * width, -length);
                                                        path.LineTo(0f, -length - 0.4f * width);
                                                        path.LineTo(-0.04f * width, -length);
                                                        path.Close();
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = eff.GetSecondaryColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = width * 0.02f;
                                                        textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (var finalPath = path.Snapshot())
                                                            canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                        canvas.DrawPath(path, textPaint.Paint);
#endif
                                                        textPaint.Style = SKPaintStyle.Fill;
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            path2.MoveTo(-0.02f * width, -length - 0.05f * width);
                                                            path2.LineTo(0.02f * width, -length - 0.05f * width);
                                                            path2.LineTo(0f, -length - 0.35f * width);
                                                            path2.LineTo(-0.02f * width, -length - 0.05f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        /* Left side */
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Middle color part 1 */
                                                            path2.MoveTo(-0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.25f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(-0.04f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(-0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInner2Color(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Middle color part 2 */
                                                            path2.MoveTo(-0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.75f * width);
                                                            path2.LineTo(-0.3f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.15f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.25f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(-0.24f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Outline */
                                                            path2.MoveTo(-0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.75f * width);
                                                            path2.LineTo(-0.3f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.15f * width);
                                                            path2.LineTo(-0.1f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(-0.04f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(-0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Stroke;
                                                            textPaint.StrokeWidth = width * 0.03f;
                                                            textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Inner color */
                                                            path2.MoveTo(-0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(-0.24f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(-0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        /* Right side */
                                                        //using (SKPath path2 = new SKPath())
                                                        //{
                                                        //    /* Middle color */
                                                        //    path2.MoveTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                        //    path2.LineTo(0.1f * width, -length - 0.4f * width + 0.5f * width);
                                                        //    path2.LineTo(0.1f * width, -length - 0.4f * width + 0.75f * width);
                                                        //    path2.LineTo(0.3f * width, -length - 0.4f * width + 0.45f * width);
                                                        //    path2.LineTo(0.1f * width, -length - 0.4f * width + 0.15f * width);
                                                        //    path2.LineTo(0.1f * width, -length - 0.4f * width + 0.4f * width);
                                                        //    path2.LineTo(0.04f * width, -length - 0.4f * width + 0.4f * width);
                                                        //    path2.LineTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                        //    path2.Close();
                                                        //    textPaint.Style = SKPaintStyle.Fill;
                                                        //    textPaint.Color = eff.GetSecondaryColor(maincountervalue);
                                                        //    canvas.DrawPath(path2, textPaint);
                                                        //    textPaint.Style = SKPaintStyle.Stroke;
                                                        //    textPaint.StrokeWidth = width * 0.03f;
                                                        //    textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
                                                        //    canvas.DrawPath(path2, textPaint);
                                                        //    textPaint.Style = SKPaintStyle.Fill;
                                                        //}
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Middle color part 1 */
                                                            path2.MoveTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.25f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(0.04f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInner2Color(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Middle color part 2 */
                                                            path2.MoveTo(0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.75f * width);
                                                            path2.LineTo(0.3f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.15f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.25f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(0.24f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.65f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Outline */
                                                            path2.MoveTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.75f * width);
                                                            path2.LineTo(0.3f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.15f * width);
                                                            path2.LineTo(0.1f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(0.04f * width, -length - 0.4f * width + 0.4f * width);
                                                            path2.LineTo(0.04f * width, -length - 0.4f * width + 0.5f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Stroke;
                                                            textPaint.StrokeWidth = width * 0.03f;
                                                            textPaint.Color = eff.GetSecondaryOutlineColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                        }
#if GNH_MAUI && !SKIASHARP_3119
                                                        using (SKPathBuilder path2 = new SKPathBuilder())
#else
                                                        using (SKPath path2 = new SKPath())
#endif
                                                        {
                                                            /* Inner color */
                                                            path2.MoveTo(0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.LineTo(0.24f * width, -length - 0.4f * width + 0.45f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.30f * width);
                                                            path2.LineTo(0.16f * width, -length - 0.4f * width + 0.60f * width);
                                                            path2.Close();
                                                            textPaint.Style = SKPaintStyle.Fill;
                                                            textPaint.Color = eff.GetSecondaryInnerColor(maincountervalue);
#if GNH_MAUI && !SKIASHARP_3119
                                                            using (var finalPath = path2.Snapshot())
                                                                canvas.DrawPath(finalPath, textPaint.Paint);
#else
                                                            canvas.DrawPath(path2, textPaint.Paint);
#endif
                                                        }
                                                        break;
                                                    default:
                                                        break;
                                                }
                                            }
                                        }
                                        finally
                                        {
                                            canvas.Restore();
                                        }
                                    }
                                    break;
                                default:
                                    break;
                            }
                            StopProfiling(GHProfilingStyle.Bitmap);

                        }
                    }

                    /* Look mode rectangle */
                    if (mapLookMode)
                    {
                        SKColor oldcolor = textPaint.Color;
                        SKMaskFilter oldfilter = textPaint.MaskFilter;
                        SKPaintStyle oldstyle = textPaint.Style;
                        textPaint.MaskFilter = _lookBlur;
                        textPaint.Style = SKPaintStyle.Stroke;
                        textPaint.StrokeWidth = Math.Max(3, Math.Min(canvasheight, canvaswidth) / 15);
                        textPaint.Color = SKColors.Purple.WithAlpha(128);
                        StartProfiling(GHProfilingStyle.Rect);
                        canvas.DrawRect(0, 0, canvaswidth, canvasheight, textPaint.Paint);
                        StopProfiling(GHProfilingStyle.Rect);
                        textPaint.Style = oldstyle;
                        textPaint.Color = oldcolor;
                        textPaint.MaskFilter = oldfilter;
                    }
                }

                /* Darkening background */
                if (forceAllMessages || showNumberPad || ShownTip >= 0)
                {
                    textPaint.Style = SKPaintStyle.Fill;
                    textPaint.Color = forceAllMessages && !HasAllMessagesTransparentBackground ? SKColors.Black : SKColors.Black.WithAlpha(128);
                    StartProfiling(GHProfilingStyle.Rect);
                    canvas.DrawRect(0, 0, canvaswidth, canvasheight, textPaint.Paint);
                    StopProfiling(GHProfilingStyle.Rect);
                }

                /* Window strings */
                float lastStatusRowPrintY = 0.0f;
                float lastStatusRowFontSpacing = 0.0f;
                float herewindowtop = canvasheight;
                float messagewindowtop = canvasheight;

                //lock (_canvasButtonLock)
                {
                    _localCanvasButtonRect.Top = 0; /* Maybe overrwritten below */
                    _localCanvasButtonRect.Bottom = canvasheight; /* Maybe overrwritten below */
                    GHPublishedWindow ghWindow = null;
                    GHPublishedWindow messageWindow = null;
                    GHSubstring substr = new GHSubstring("");
                    for (int i = 0; i < GHConstants.MaxGHWindows; i++)
                    {
                        if (curGame == null)
                            break;
                        lock (_localWindowLock)
                        {
                            ghWindow = _localGHWindows[i];
                            messageWindow = _localGHWindows[messageWindowId];
                        }
                        if (ghWindow == null || messageWindow == null)
                            break;

                        if (ghWindow.Visible && (
                            ghWindow.WindowPrintStyle == GHWindowPrintLocations.PrintToMap
                            || ghWindow.WindowPrintStyle == GHWindowPrintLocations.RawPrint))
                        {
                            if (ghWindow.WindowType == GHWinType.Status && !ClassicStatusBar)
                                continue;

                            textPaint.Typeface = ghWindow.Typeface;
                            textPaint.TextSize = ghWindow.TextSize * (ghWindow.WindowType == GHWinType.Status ? statusBarTextScale : messageTextScale);
                            textPaint.Color = ghWindow.TextColor;
                            width = textPaint.MeasureText("A"); // textPaint.FontMetrics.AverageCharacterWidth;
                            height = textPaint.FontSpacing; // textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;

                            if (ghWindow.AutoPlacement)
                            {
                                if (ghWindow.WindowType == GHWinType.Message)
                                {
                                    float newleft = 0;
                                    float newtop = canvasheight - height * ActualDisplayedMessages - (float)usedButtonRowStackHeight * inverse_canvas_scale - GHConstants.ContextButtonBottomStartMargin;
                                    if (!cornerModel.IsEmpty)
                                    {
                                        /* The text moves in from the rounded corners; its padding already keeps it off the side */
                                        float windowRightShift;
                                        GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, newtop, newtop + height * ActualDisplayedMessages, ghWindow.Padding.Left, canvasheight,
                                            out newleft, out windowRightShift);
                                    }
                                    ghWindow.Left = newleft;
                                    ghWindow.Top = newtop;
                                }
                                else if (ghWindow.WindowType == GHWinType.Here)
                                {
                                    float newleft = 0;
                                    float messagetop = messageWindow.Top;
                                    float newtop = messagetop - height * ghWindow.HeightInChars - ghWindow.Padding.Top - ghWindow.Padding.Bottom - 10f * messageTextScale;
                                    if (!cornerModel.IsEmpty)
                                    {
                                        float windowRightShift;
                                        GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, newtop + ghWindow.Padding.Top, newtop + ghWindow.Padding.Top + height * ghWindow.HeightInChars,
                                            ghWindow.Padding.Left, canvasheight, out newleft, out windowRightShift);
                                    }
                                    ghWindow.Left = newleft;
                                    ghWindow.Top = newtop;
                                }
                            }

                            SKRect winRect = ghWindow.GetWindowRect(ghWindow.WindowType == GHWinType.Status ? statusBarTextMultiplier : messageTextMultiplier);

                            if (ghWindow.CenterHorizontally && winRect.Right - winRect.Left < canvaswidth)
                            {
                                float newleft = (canvaswidth - (winRect.Right - winRect.Left)) / 2;
                                float addition = newleft - winRect.Left;
                                winRect.Left += addition;
                                winRect.Right += addition;
                            }

                            switch (ghWindow.WindowType)
                            {
                                case GHWinType.Here:
                                    herewindowtop = winRect.Top;
                                    break;
                                case GHWinType.Message:
                                    messagewindowtop = winRect.Top;
                                    break;
                                default:
                                    break;
                            }

                            {
                                SKPaint winPaint = _mapUiPaint;
                                ResetPaint(winPaint);
                                //winPaint.FilterQuality = SKFilterQuality.None;

                                winPaint.Color = ghWindow.BackgroundColor;
                                winPaint.Style = SKPaintStyle.Fill;

                                if (winPaint.Color != SKColors.Transparent)
                                {
                                    StartProfiling(GHProfilingStyle.Rect);
                                    canvas.DrawRect(winRect, winPaint);
                                    StopProfiling(GHProfilingStyle.Rect);
                                }

                                if (i == statusWindowId && ClassicStatusBar)
                                    _localCanvasButtonRect.Top = winRect.Bottom;
                                else if (i == messageWindowId)
                                    _localCanvasButtonRect.Bottom = winRect.Top;
                            }

                            if (ghWindow.WindowType != GHWinType.Message && !forceAllMessages)
                            {
                                //lock (_localPutStrLock)
                                {
                                    int j = -1;
                                    if (ghWindow.PutStrs != null)
                                    {
                                        List<GHPublishedWindowRow> putStrs = ghWindow.PutStrs;
                                        foreach (GHPublishedWindowRow putstritem in putStrs)
                                        {
                                            if (putstritem == null)
                                                break;
                                            j++;
                                            int pos = 0;
                                            float xpos = 0;
                                            float totwidth = 0;
                                            /* The classic status bar's lines move in from the rounded corners one by one */
                                            float lineLeftShift = 0f;
                                            if (ghWindow.WindowType == GHWinType.Status && !cornerModel.IsEmpty)
                                            {
                                                float lineTop = winRect.Top + ghWindow.Padding.Top + j * height;
                                                float lineRightShift;
                                                GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, lineTop + StatusBarInkTopFraction * height, lineTop + height,
                                                    winRect.Left + ghWindow.Padding.Left, canvasheight, out lineLeftShift, out lineRightShift);
                                            }
                                            foreach (GHPutStrInstructions instr in putstritem.InstructionList)
                                            {
                                                if (putstritem.Text == null)
                                                    substr.SetValue("");
                                                else if (pos + instr.PrintLength <= putstritem.Text.Length)
                                                    substr.SetValue(putstritem.Text, pos, instr.PrintLength);
                                                else if (putstritem.Text.Length - pos > 0)
                                                    substr.SetValue(putstritem.Text, pos, putstritem.Text.Length - pos);
                                                else
                                                    substr.SetValue("");
                                                pos += substr.Length;
                                                totwidth = textPaint.MeasureText(substr.Value, ref textBounds);

                                                /* attributes */
                                                tx = xpos + winRect.Left + ghWindow.Padding.Left + lineLeftShift;
                                                ty = winRect.Top + ghWindow.Padding.Top - textPaint.FontMetrics.Ascent + j * height;

                                                StartProfiling(GHProfilingStyle.Text);
                                                if (ghWindow.HasShadow)
                                                {
                                                    textPaint.Style = SKPaintStyle.Fill;
                                                    textPaint.Color = SKColors.Black;
                                                    textPaint.MaskFilter = _blur;
                                                    float shadow_offset = 0.15f * textPaint.TextSize;
                                                    textPaint.DrawTextOnCanvas(canvas, substr.Value, tx + shadow_offset, ty + shadow_offset);
                                                    textPaint.MaskFilter = null;
                                                }
                                                if (ghWindow.StrokeWidth > 0)
                                                {
                                                    textPaint.Style = SKPaintStyle.Stroke;
                                                    textPaint.StrokeWidth = ghWindow.StrokeWidth * (ghWindow.WindowType == GHWinType.Status ? statusBarTextScale : messageTextScale);
                                                    textPaint.Color = SKColors.Black;
                                                    textPaint.DrawTextOnCanvas(canvas, substr.Value, tx, ty);
                                                }
                                                textPaint.Style = SKPaintStyle.Fill;
                                                textPaint.Color = UIUtils.NHColor2SKColor(instr.Color < (int)NhColor.CLR_MAX ? instr.Color : (int)NhColor.CLR_WHITE, instr.Attributes);
                                                textPaint.DrawTextOnCanvas(canvas, substr.Value, tx, ty);
                                                textPaint.Style = SKPaintStyle.Fill;
                                                xpos += totwidth;
                                                StopProfiling(GHProfilingStyle.Text);

                                                if (ghWindow.WindowType == GHWinType.Status && lastStatusRowPrintY < ty + textPaint.FontMetrics.Descent)
                                                {
                                                    lastStatusRowPrintY = ty + textPaint.FontMetrics.Descent;
                                                    lastStatusRowFontSpacing = textPaint.FontSpacing;
                                                }
                                            }
                                        }
                                    }
                                }
                            }

                            if (ghWindow.WindowType == GHWinType.Message)
                            {
                                if (_localMsgHistory != null)
                                {
                                    /* Every row here is drawn once as it scrolls past, so a
                                       cache entry is never read back; filing the whole of a
                                       16384 message history would only flush */
                                    textPaint.BypassBlobCache = forceAllMessages && longerMessageHistory;
                                    int j = ActualDisplayedMessages - 1, idx;
                                    float lineLengthLimit = 0.85f * canvaswidth;
                                    float spaceLength = textPaint.MeasureText(" ");

                                    /* The transient line is a virtual newest item; its change flag is taken before it, both after the history */
                                    bool refreshsmallesttop = Interlocked.Exchange(ref _transientMessageChanged, 0) != 0;
                                    GHMsgHistoryItem transientItem = Interlocked.CompareExchange(ref _transientMessage, null, null);
                                    GHMsgHistorySpan historySpan = _localMsgHistory;
                                    int historyLength = historySpan.Length;
                                    int msgCount = historyLength + (transientItem != null ? 1 : 0);
                                    GHSubstring printedsubline = new GHSubstring("");
                                    for (idx = msgCount - 1; idx >= 0 && j >= 0; idx--)
                                    {
                                        GHMsgHistoryItem msgHistoryItem = idx < historyLength ? historySpan[idx] : transientItem;
                                        //longLine = msgHistoryItem.Text;
                                        SKColor printColor = UIUtils.NHColor2SKColor(
                                            msgHistoryItem.Colors != null && msgHistoryItem.Colors.Length > 0 ? msgHistoryItem.Colors[0] : msgHistoryItem.NHColor < (int)NhColor.CLR_MAX ? msgHistoryItem.NHColor : (int)NhColor.CLR_WHITE, 
                                            msgHistoryItem.Attributes != null && msgHistoryItem.Attributes.Length > 0 ? msgHistoryItem.Attributes[0] : msgHistoryItem.Attribute);

                                        bool use_one_color = msgHistoryItem.Colors == null && msgHistoryItem.Attributes == null;
                                        int char_idx = 0;

                                        if (RefreshMsgHistoryRowCounts || msgHistoryItem.WrappedTextRows.Count == 0)
                                        {
                                            refreshsmallesttop = true;
                                            msgHistoryItem.WrappedTextRows.Clear();
                                            float lineLength = 0.0f;
                                            //string line = "";
                                            _lineBuilder.Clear();
                                            string[] txtsplit = msgHistoryItem.TextSplit;
                                            bool firstonline = true;
                                            for (int widx = 0; widx < txtsplit.Length; widx++)
                                            {
                                                string word = txtsplit[widx];
                                                //string wordWithSpace = word + " ";
                                                float wordLength = textPaint.MeasureText(word);
                                                float wordWithSpaceLength = wordLength + spaceLength;
                                                if (lineLength + wordLength > lineLengthLimit && !firstonline)
                                                {
                                                    msgHistoryItem.WrappedTextRows.Add(_lineBuilder.ToString());
                                                    //line = wordWithSpace;
                                                    _lineBuilder.Clear();
                                                    _lineBuilder.Append(word);
                                                    _lineBuilder.Append(" ");
                                                    lineLength = wordWithSpaceLength;
                                                    firstonline = true;
                                                }
                                                else
                                                {
                                                    //line += wordWithSpace;
                                                    _lineBuilder.Append(word);
                                                    _lineBuilder.Append(" ");
                                                    lineLength += wordWithSpaceLength;
                                                    firstonline = false;
                                                }
                                            }
                                            msgHistoryItem.WrappedTextRows.Add(_lineBuilder.ToString());
                                        }

                                        if(!msgHistoryItem.MatchFilter)
                                            continue;

                                        int lineidx;
                                        for (lineidx = 0; lineidx < msgHistoryItem.WrappedTextRows.Count; lineidx++)
                                        {
                                            string wrappedLine = msgHistoryItem.WrappedTextRows[lineidx];
                                            int window_row_idx = j + lineidx - msgHistoryItem.WrappedTextRows.Count + 1;
                                            if (window_row_idx < 0)
                                            {
                                                char_idx += wrappedLine.Length;
                                                continue;
                                            }
                                            tx = winRect.Left + ghWindow.Padding.Left;
                                            ty = winRect.Top + ghWindow.Padding.Top - textPaint.FontMetrics.Ascent + window_row_idx * height;
                                            if (forceAllMessages)
                                            {
                                                ty += InterlockedMessageScrollOffset;
                                            }
                                            if (ty + textPaint.FontMetrics.Descent < 0)
                                            {
                                                char_idx += wrappedLine.Length;
                                                continue;
                                            }
                                            if (ty - textPaint.FontMetrics.Ascent > canvasheight)
                                            {
                                                char_idx += wrappedLine.Length;
                                                continue;
                                            }

                                            if (use_one_color)
                                            {
                                                StartProfiling(GHProfilingStyle.Text);
                                                textPaint.Style = SKPaintStyle.Stroke;
                                                textPaint.StrokeWidth = ghWindow.StrokeWidth * (ghWindow.WindowType == GHWinType.Status ? statusBarTextScale : messageTextScale);
                                                textPaint.Color = SKColors.Black;
                                                //canvas.DrawText(wrappedLine, tx, ty, textPaint);
                                                textPaint.DrawTextOnCanvas(canvas, wrappedLine, tx, ty);
                                                textPaint.Style = SKPaintStyle.Fill;
                                                textPaint.StrokeWidth = 0;
                                                textPaint.Color = printColor;
                                                //canvas.DrawText(wrappedLine, tx, ty, textPaint);
                                                textPaint.DrawTextOnCanvas(canvas, wrappedLine, tx, ty);
                                                textPaint.Style = SKPaintStyle.Fill;
                                                textPaint.StrokeWidth = 0;
                                                textPaint.Color = SKColors.White;
                                                char_idx += wrappedLine.Length;
                                                StopProfiling(GHProfilingStyle.Text);
                                            }
                                            else
                                            {
                                                int charidx_start = 0;
                                                while (char_idx < msgHistoryItem.Text.Length && charidx_start < wrappedLine.Length)
                                                {
                                                    int charidx_len = 0;
                                                    int new_nhcolor = msgHistoryItem.Colors != null && msgHistoryItem.Colors.Length > 0 && char_idx < msgHistoryItem.Colors.Length ? msgHistoryItem.Colors[char_idx] : msgHistoryItem.NHColor < (int)NhColor.CLR_MAX ? msgHistoryItem.NHColor : (int)NhColor.CLR_WHITE;
                                                    int new_nhattr = msgHistoryItem.Attributes != null && msgHistoryItem.Attributes.Length > 0 && char_idx < msgHistoryItem.Attributes.Length ? msgHistoryItem.Attributes[char_idx] : msgHistoryItem.Attribute;
                                                    int char_idx2 = char_idx;
                                                    int new_nhcolor2 = new_nhcolor;
                                                    int new_nhattr2 = new_nhattr;

                                                    while (char_idx2 < msgHistoryItem.Text.Length && charidx_start + charidx_len < wrappedLine.Length && new_nhcolor == new_nhcolor2 && new_nhattr == new_nhattr2)
                                                    {
                                                        char_idx2++;
                                                        new_nhcolor2 = msgHistoryItem.Colors != null && msgHistoryItem.Colors.Length > 0 && char_idx2 < msgHistoryItem.Colors.Length ? msgHistoryItem.Colors[char_idx2] : msgHistoryItem.NHColor < (int)NhColor.CLR_MAX ? msgHistoryItem.NHColor : (int)NhColor.CLR_WHITE;
                                                        new_nhattr2 = msgHistoryItem.Attributes != null && msgHistoryItem.Attributes.Length > 0 && char_idx2 < msgHistoryItem.Attributes.Length ? msgHistoryItem.Attributes[char_idx2] : msgHistoryItem.Attribute;
                                                        charidx_len = char_idx2 - char_idx;
                                                    }

                                                    StartProfiling(GHProfilingStyle.Text);
                                                    SKColor new_skcolor = UIUtils.NHColor2SKColor(new_nhcolor, new_nhattr);
                                                    printedsubline.SetValue(wrappedLine, charidx_start, charidx_len);
                                                    textPaint.Style = SKPaintStyle.Stroke;
                                                    textPaint.StrokeWidth = ghWindow.StrokeWidth * (ghWindow.WindowType == GHWinType.Status ? statusBarTextScale : messageTextScale);
                                                    textPaint.Color = SKColors.Black;
                                                    textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, tx, ty);
                                                    textPaint.Style = SKPaintStyle.Fill;
                                                    textPaint.StrokeWidth = 0;
                                                    textPaint.Color = new_skcolor;
                                                    textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, tx, ty);
                                                    float twidth = textPaint.MeasureText(printedsubline.Value);
                                                    textPaint.Style = SKPaintStyle.Fill;
                                                    textPaint.StrokeWidth = 0;
                                                    textPaint.Color = SKColors.White;
                                                    StopProfiling(GHProfilingStyle.Text);

                                                    tx += twidth;
                                                    char_idx += charidx_len;
                                                    charidx_start += charidx_len;
                                                }
                                            }
                                        }
                                        j -= msgHistoryItem.WrappedTextRows.Count;
                                    }
                                    RefreshMsgHistoryRowCounts = false;

                                    /* Calculate smallest top */
                                    if(refreshsmallesttop)
                                    {
                                        //lock (_messageScrollLock)
                                        {
                                            float localSmallestTop = canvasheight;
                                            //_messageSmallestTop = canvasheight;
                                            j = ActualDisplayedMessages - 1;
                                            for (idx = msgCount - 1; idx >= 0 && j >= 0; idx--)
                                            {
                                                GHMsgHistoryItem msgHistoryItem = idx < historyLength ? historySpan[idx] : transientItem;
                                                if (!msgHistoryItem.MatchFilter)
                                                    continue;
                                                int lineidx;
                                                for (lineidx = 0; lineidx < msgHistoryItem.WrappedTextRows.Count; lineidx++)
                                                {
                                                    string wrappedLine = msgHistoryItem.WrappedTextRows[lineidx];
                                                    int window_row_idx = j + lineidx - msgHistoryItem.WrappedTextRows.Count + 1;
                                                    if (window_row_idx < 0)
                                                        continue;
                                                    ty = winRect.Top + ghWindow.Padding.Top - textPaint.FontMetrics.Ascent + window_row_idx * height;
                                                    if (ty + textPaint.FontMetrics.Ascent < localSmallestTop)
                                                        localSmallestTop = ty + textPaint.FontMetrics.Ascent;
                                                }
                                                j -= msgHistoryItem.WrappedTextRows.Count;
                                            }
                                            float topScrollLimit = Math.Max(0, -localSmallestTop);
                                            InterlockedMessageSmallestTop = localSmallestTop;
                                            if (InterlockedMessageScrollOffset > topScrollLimit)
                                            {
                                                lock (_messageScrollLock)
                                                {
                                                    _messageScrollOffset = topScrollLimit;
                                                    _messageScrollSpeed = 0;
                                                    _messageScrollSpeedOn = false;
                                                    _messageScrollSpeedRecords.Clear();
                                                    InterlockedMessageScrollOffset = _messageScrollOffset;
                                                }
                                            }
                                        }
                                    }
                                    textPaint.BypassBlobCache = false;
                                }
                            }
                        }
                    }
                    

                    float abilitybuttonbottom = (float)(stdCmdLayoutMargin.Top / canvasViewHeight) * canvasheight; ; // (float)((lAbilitiesButton.Y + lAbilitiesButton.Height) / MainCanvasView.Height) * canvasheight;
                    float escbuttonbottom = (float)((stdButtonY + stdButtonHeight) / canvasViewHeight) * canvasheight;
                    if (_localCanvasButtonRect.Top < escbuttonbottom)
                        _localCanvasButtonRect.Top = escbuttonbottom;
                    if (_localCanvasButtonRect.Top < abilitybuttonbottom)
                        _localCanvasButtonRect.Top = abilitybuttonbottom;

                    bool statusfieldsok = false;
                    statusfieldsok = _localStatusFields != null;

                    //_statusBarRectDrawn = false;
                    //_healthRectDrawn = false;
                    //_manaRectDrawn = false;
                    //_skillRectDrawn = false;
                    //_prevWepRectDrawn = false;
                    float orbleft = 5.0f;
                    float orbbordersize = (float)(stdRefButtonWidth * inverse_canvas_scale);

                    if (statusfieldsok && !forceAllMessages)
                    {
                        float statusbarheight = 0;
                        if (!ClassicStatusBar)
                        {
                            float hmargin = GHConstants.StatusBarHorizontalMargin;
                            float vmargin = GHConstants.StatusBarVerticalMargin;
                            float rowmargin = GHConstants.StatusBarRowMargin;
                            float basefontsize = GHConstants.StatusBarBaseFontSize * statusBarTextScale;
                            float shieldfontsize = GHConstants.StatusBarShieldFontSize * statusBarTextScale;
                            float diffontsize = GHConstants.StatusBarDifFontSize * statusBarTextScale;

                            float curx = hmargin;
                            float cury = vmargin;
                            textPaint.TextSize = basefontsize;
                            textPaint.Color = SKColors.Black.WithAlpha(128);
                            float rowheight = textPaint.FontSpacing;
                            float stdspacing = rowheight / 3;
                            float innerspacing = rowheight / 20;
                            statusbarheight = rowheight * 2 + vmargin * 2 + rowmargin;
                            /* Each row's fields move in from the rounded corners; the darkened band stays full width */
                            float row1LeftShift = 0f, row1RightShift = 0f, row2LeftShift = 0f, row2RightShift = 0f;
                            if (!cornerModel.IsEmpty)
                            {
                                GetStatusBarRowCornerShiftPx(cornerModel, inverse_canvas_scale, vmargin, rowheight, canvasheight, out row1LeftShift, out row1RightShift);
                                GetStatusBarRowCornerShiftPx(cornerModel, inverse_canvas_scale, vmargin + rowheight + rowmargin, rowheight, canvasheight, out row2LeftShift, out row2RightShift);
                                curx += row1LeftShift;
                            }
                            SKRect darkenrect = new SKRect(0, 0, canvaswidth, statusbarheight);
                            statusBarRect = darkenrect;
                            //statusBarRectDrawn = true;
                            _localCanvasButtonRect.Top = darkenrect.Bottom + 1.25f * inverse_canvas_scale * (float)stdButtonWidth;
                            StartProfiling(GHProfilingStyle.Rect);
                            canvas.DrawRect(darkenrect, textPaint.Paint);
                            StopProfiling(GHProfilingStyle.Rect);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float target_scale = rowheight / Math.Max(1, GHApp._statusWizardBitmap.Height); // All are 64px high
                            if (target_scale == 0f)
                                target_scale = 1f;

                            {
                                SKPaint highQualityPaint = _mapUiPaint;
                                ResetPaint(highQualityPaint);
#if !GNH_MAUI
                                highQualityPaint.FilterQuality = SKFilterQuality.High;
#endif
                                string valtext = "";
                                int valcolor = (int)NhColor.CLR_WHITE;
                                SKRect statusDest;
                                SKRect bounds = new SKRect();

                                if (_localStatusFields[(int)NhStatusFields.BL_MODE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MODE].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_MODE].Text;
                                }

                                float target_width = 0;
                                float target_height = 0;
                                if (valtext.Contains("W"))
                                {
                                    target_width = target_scale * GHApp._statusWizardBitmap.Width;
                                    target_height = target_scale * GHApp._statusWizardBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusWizardBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                }

                                if (valtext.Contains("C"))
                                {
                                    target_width = target_scale * GHApp._statusCasualBitmap.Width;
                                    target_height = target_scale * GHApp._statusCasualBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusCasualBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                }
                                else if (valtext.Contains("R"))
                                {
                                    target_width = target_scale * GHApp._statusCasualClassicBitmap.Width;
                                    target_height = target_scale * GHApp._statusCasualClassicBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusCasualClassicBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                }
                                else if (valtext.Contains("M"))
                                {
                                    target_width = target_scale * GHApp._statusModernBitmap.Width;
                                    target_height = target_scale * GHApp._statusModernBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusModernBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                }

                                SKImage difbmp = GHApp._statusDifficultyBitmap;
                                string diftext = "";
                                if (valtext.Contains("s"))
                                {
                                    diftext = "s";
                                    difbmp = GHApp._statusDifficultyVeryEasyBitmap;
                                }
                                else if (valtext.Contains("e"))
                                {
                                    diftext = "e";
                                    difbmp = GHApp._statusDifficultyEasyBitmap;
                                }
                                else if (valtext.Contains("a"))
                                {
                                    diftext = "a";
                                    difbmp = GHApp._statusDifficultyAverageBitmap;
                                }
                                else if (valtext.Contains("v"))
                                {
                                    diftext = "v";
                                    difbmp = GHApp._statusDifficultyHardBitmap;
                                }
                                else if (valtext.Contains("x"))
                                {
                                    diftext = "x";
                                    difbmp = GHApp._statusDifficultyExpertBitmap;
                                }
                                else if (valtext.Contains("m"))
                                {
                                    diftext = "m";
                                    difbmp = GHApp._statusDifficultyMasterBitmap;
                                }
                                else if (valtext.Contains("g"))
                                {
                                    diftext = "g";
                                    difbmp = GHApp._statusDifficultyGrandMasterBitmap;
                                }

                                if (diftext != "")
                                {
                                    target_width = target_scale * difbmp.Width;
                                    target_height = target_scale * difbmp.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(difbmp, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    textPaint.MeasureText(diftext, ref bounds);
                                    //textPaint.TextAlign = SKTextAlign.Center;
                                    textPaint.Color = SKColors.Black;
                                    textPaint.TextSize = diffontsize;
                                    StartProfiling(GHProfilingStyle.Text);
                                    //canvas.DrawText(diftext, curx + target_width / 2, cury + (rowheight - (textPaint.FontSpacing)) / 2 - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, diftext, curx + target_width / 2, cury + (rowheight - (textPaint.FontSpacing)) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += target_width;
                                    curx += stdspacing;
                                    //textPaint.TextAlign = SKTextAlign.Left;
                                    textPaint.Color = SKColors.White;
                                    textPaint.TextSize = basefontsize;
                                }


                                /* STATS on Desktop */
                                if (DesktopStatusBar)
                                {
                                    curx += stdspacing * 2;
                                    //target_width = target_scale * GHApp._statusSeparatorBitmap.Width;
                                    //target_height = target_scale * GHApp._statusSeparatorBitmap.Height;
                                    //statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    //canvas.DrawImage(GHApp._statusSeparatorBitmap, statusDest);
                                    //curx += target_width;
                                    //curx += stdspacing;

                                    for (int i = 0; i < 6; i++)
                                    {
                                        valtext = "";
                                        if (_localStatusFields[(int)NhStatusFields.BL_STR + i].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_STR + i].Text != null)
                                        {
                                            valtext = _localStatusFields[(int)NhStatusFields.BL_STR + i].Text;
                                            valcolor = _localStatusFields[(int)NhStatusFields.BL_STR + i].Color;
                                        }
                                        if (valtext != "")
                                        {
                                            SKImage statIcon = GetStatIcon(i);
                                            target_width = target_scale * statIcon.Width;
                                            target_height = target_scale * statIcon.Height;
                                            statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                            canvas.DrawImage(statIcon, statusDest
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            );
                                            curx += target_width;
                                            curx += innerspacing;
                                            float print_width = textPaint.MeasureText(valtext);
                                            SKColor oldColor = textPaint.Color;
                                            textPaint.Color = UIUtils.NHColor2SKColorCore(valcolor, 0, false, false);
                                            textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                            textPaint.Color = oldColor;
                                            curx += print_width + stdspacing;
                                        }
                                    }

                                    valtext = "";
                                    if (_localStatusFields[(int)NhStatusFields.BL_ALIGN].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_ALIGN].Text != null)
                                    {
                                        valtext = _localStatusFields[(int)NhStatusFields.BL_ALIGN].Text;
                                    }
                                    if (valtext != "")
                                    {
                                        curx += stdspacing / 2;

                                        SKImage statIcon = GetAlignmentIcon(valtext);
                                        target_width = target_scale * statIcon.Width;
                                        target_height = target_scale * statIcon.Height;
                                        statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                        canvas.DrawImage(statIcon, statusDest,
#if GNH_MAUI
                                            new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                            highQualityPaint);
                                        curx += target_width;
                                        if (valtext.Length >= 3)
                                        {
                                            curx += innerspacing;
                                            GHSubstring print_text = new GHSubstring(valtext, 0, 3);
                                            float print_width = textPaint.MeasureText(print_text.Value);
                                            textPaint.DrawTextOnCanvas(canvas, print_text.Value, curx, cury - textPaint.FontMetrics.Ascent);
                                            curx += print_width;
                                        }

                                        curx += stdspacing / 2;
                                        curx += stdspacing;
                                    }
                                    curx += stdspacing * 2;
                                }


                                /* Normal non-desktop stats */
                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_XP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_XP].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_XP].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusXPLevelBitmap.Width;
                                    target_height = target_scale * GHApp._statusXPLevelBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusXPLevelBitmap, statusDest,
#if GNH_MAUI
                                        new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                        highQualityPaint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                    float print_width = textPaint.MeasureText(valtext);
                                    StartProfiling(GHProfilingStyle.Text);
                                    //canvas.DrawText(valtext, curx, cury - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += print_width + stdspacing;
                                }

                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_HD].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_HD].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_HD].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusHDBitmap.Width;
                                    target_height = target_scale * GHApp._statusHDBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusHDBitmap, statusDest,
#if GNH_MAUI
                                        new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                        highQualityPaint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                    float print_width = textPaint.MeasureText(valtext);
                                    StartProfiling(GHProfilingStyle.Text);
                                    //canvas.DrawText(valtext, curx, cury - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += print_width + stdspacing;
                                }

                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_AC].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_AC].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_AC].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusACBitmap.Width;
                                    target_height = target_scale * GHApp._statusACBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusACBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    //textPaint.TextAlign = SKTextAlign.Center;
                                    textPaint.Color = SKColors.Black;
                                    textPaint.TextSize = shieldfontsize;
                                    StartProfiling(GHProfilingStyle.Text);
                                    //canvas.DrawText(valtext, curx + target_width / 2, cury + (rowheight - textPaint.FontSpacing) / 2 - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx + target_width / 2, cury + (rowheight - textPaint.FontSpacing) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += target_width;
                                    curx += stdspacing;
                                    //textPaint.TextAlign = SKTextAlign.Left;
                                    textPaint.Color = SKColors.White;
                                    textPaint.TextSize = basefontsize;
                                }

                                valtext = "";
                                string valtext2 = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_MC_LVL].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MC_LVL].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_MC_LVL].Text;
                                }
                                if (_localStatusFields[(int)NhStatusFields.BL_MC_PCT].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MC_PCT].Text != null)
                                {
                                    valtext2 = _localStatusFields[(int)NhStatusFields.BL_MC_PCT].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusMCBitmap.Width;
                                    target_height = target_scale * GHApp._statusMCBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusMCBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    //textPaint.TextAlign = SKTextAlign.Center;
                                    textPaint.Color = SKColors.Black;
                                    textPaint.TextSize = shieldfontsize;
                                    StartProfiling(GHProfilingStyle.Text);
                                    //canvas.DrawText(valtext, curx + target_width / 2, cury + (rowheight - textPaint.FontSpacing) / 2 - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx + target_width / 2, cury + (rowheight - textPaint.FontSpacing) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += target_width;
                                    curx += innerspacing;
                                    //textPaint.TextAlign = SKTextAlign.Left;
                                    textPaint.Color = SKColors.White;
                                    textPaint.TextSize = basefontsize;
                                    string printtext = valtext2 + "%";
                                    float print_width = textPaint.MeasureText(printtext);
                                    //canvas.DrawText(printtext, curx, cury - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, printtext, curx, cury - textPaint.FontMetrics.Ascent);
                                    curx += print_width + stdspacing;
                                }

                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_MOVE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MOVE].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_MOVE].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusMoveBitmap.Width;
                                    target_height = target_scale * GHApp._statusMoveBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusMoveBitmap, statusDest,
#if GNH_MAUI
                                        new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                        highQualityPaint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                    float print_width = textPaint.MeasureText(valtext);
                                    //canvas.DrawText(valtext, curx, cury - textPaint.FontMetrics.Ascent, textPaint);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                    curx += print_width + stdspacing;
                                }

                                valtext = "";
                                valtext2 = "";
                                string valtext3 = "";
                                bool isenabled1 = false;
                                bool isenabled2 = false;
                                bool isenabled3 = false;
                                if (_localStatusFields[(int)NhStatusFields.BL_UWEP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UWEP].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_UWEP].Text;
                                    isenabled1 = _localStatusFields[(int)NhStatusFields.BL_UWEP].IsEnabled;
                                }
                                if (_localStatusFields[(int)NhStatusFields.BL_UWEP2].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UWEP2].Text != null)
                                {
                                    valtext2 = _localStatusFields[(int)NhStatusFields.BL_UWEP2].Text;
                                    isenabled2 = _localStatusFields[(int)NhStatusFields.BL_UWEP2].IsEnabled;
                                }
                                if (_localStatusFields[(int)NhStatusFields.BL_UQUIVER].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UQUIVER].Text != null)
                                {
                                    valtext3 = _localStatusFields[(int)NhStatusFields.BL_UQUIVER].Text;
                                    isenabled3 = _localStatusFields[(int)NhStatusFields.BL_UQUIVER].IsEnabled;
                                }
                                if (valtext != "" || valtext2 != "" || valtext3 != "")
                                {
                                    target_width = target_scale * GHApp._statusWeaponStyleBitmap.Width;
                                    target_height = target_scale * GHApp._statusWeaponStyleBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusWeaponStyleBitmap, statusDest,
#if GNH_MAUI
                                        new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                        highQualityPaint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                    float print_width = 0;
                                    if (_drawWeaponStyleAsGlyphs)
                                    {
                                        SKTypeface savedtypeface = textPaint.Typeface;
                                        float savedfontsize = textPaint.TextSize;
                                        //lock (_weaponStyleObjDataItemLock)
                                        {
                                            if (isenabled1 && valtext != "")
                                            {
                                                /* Right-hand weapon */
                                                if (_localWeaponStyleObjDataItem[0] != null)
                                                {
                                                    float startpicturex = curx;
                                                    canvas.Save();
                                                    try
                                                    {
                                                        GlyphImageSource gis = _paintGlyphImageSource;
                                                        gis.ReferenceGamePage = this;
                                                        gis.UseUpperSide = false;
                                                        gis.AutoSize = true;
                                                        gis.Glyph = Math.Abs(_localWeaponStyleObjDataItem[0].ObjData.gui_glyph);
                                                        gis.ObjData = _localWeaponStyleObjDataItem[0];
                                                        gis.DoAutoSize();
                                                        float wep_scale = gis.Height == 0 ? 1.0f : target_height / gis.Height;
                                                        float weppicturewidth = wep_scale * gis.Width;
                                                        float weppictureheight = wep_scale * gis.Height;
                                                        canvas.Translate(curx + 0, cury + (target_height - weppictureheight) / 2);
                                                        canvas.Scale(wep_scale);
                                                        StartProfiling(GHProfilingStyle.Bitmap);
                                                        gis.DrawOnCanvas(canvas, usingGL, false, true, fixRects, fixFiltering);
                                                        StopProfiling(GHProfilingStyle.Bitmap);
                                                        curx += weppicturewidth;
                                                        curx += innerspacing;
                                                    }
                                                    finally
                                                    {
                                                        canvas.Restore();
                                                    }
                                                    float endpicturex = curx;
                                                    StartProfiling(GHProfilingStyle.Text);
                                                    if (_localWeaponStyleObjDataItem[0].OutOfAmmo)
                                                    {
                                                        textPaint.TextSize = basefontsize;
                                                        string printtext = "X";
                                                        SKColor oldcolor = textPaint.Color;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Red;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;
                                                    }

                                                    if (_localWeaponStyleObjDataItem[0].WrongAmmoType)
                                                    {
                                                        textPaint.Typeface = GHApp.LatoBold;
                                                        textPaint.TextSize = basefontsize;
                                                        string printtext = "?";
                                                        SKColor oldcolor = textPaint.Color;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Red;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;
                                                        textPaint.Typeface = GHApp.LatoRegular;
                                                    }
                                                    if (_localWeaponStyleObjDataItem[0].NotBeingUsed || _localWeaponStyleObjDataItem[0].NotWeapon)
                                                    {
                                                        textPaint.Typeface = GHApp.LatoBold;
                                                        textPaint.TextSize = basefontsize;
                                                        string printtext = "!";
                                                        SKColor oldcolor = textPaint.Color;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Orange;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;
                                                        textPaint.Typeface = GHApp.LatoRegular;
                                                    }
                                                    StopProfiling(GHProfilingStyle.Text);
                                                }
                                                else
                                                {
                                                    SKRect emptyHandedSource = new SKRect(0, 0, GHApp._statusEmptyHandedBitmap.Width, GHApp._statusEmptyHandedBitmap.Height);
                                                    float empty_handed_scale = rowheight / Math.Max(1, GHApp._statusEmptyHandedBitmap.Height);
                                                    if (valtext2 != "")
                                                    {
                                                        emptyHandedSource = new SKRect(0, 0, GHApp._statusEmptyHandedBitmap.Width / 2, GHApp._statusEmptyHandedBitmap.Height);
                                                        target_width = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Width / 2;
                                                        target_height = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Height;
                                                    }
                                                    else
                                                    {
                                                        target_width = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Width;
                                                        target_height = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Height;
                                                    }
                                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                    canvas.DrawImage(GHApp._statusEmptyHandedBitmap, emptyHandedSource, statusDest
#if GNH_MAUI
                                                    , SKSamplingOptions.Default
#endif
                                                    );
                                                    StopProfiling(GHProfilingStyle.Bitmap);
                                                    curx += target_width;
                                                    curx += innerspacing;
                                                }
                                            }
                                            if (isenabled2 && valtext2 != "")
                                            {
                                                /* Left-hand weapon */
                                                if (_localWeaponStyleObjDataItem[1] != null)
                                                {
                                                    textPaint.TextSize = shieldfontsize;
                                                    string printtext = "+";
                                                    print_width = textPaint.MeasureText(printtext);
                                                    //canvas.DrawText(printtext, curx, cury - textPaint.FontMetrics.Ascent, textPaint);
                                                    textPaint.DrawTextOnCanvas(canvas, printtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                    curx += print_width;

                                                    float startpicturex = curx;
                                                    canvas.Save();
                                                    try
                                                    {
                                                        GlyphImageSource gis = _paintGlyphImageSource;
                                                        gis.ReferenceGamePage = this;
                                                        gis.UseUpperSide = false;
                                                        gis.AutoSize = true;
                                                        gis.Glyph = Math.Abs(_localWeaponStyleObjDataItem[1].ObjData.gui_glyph);
                                                        gis.ObjData = _localWeaponStyleObjDataItem[1];
                                                        gis.DoAutoSize();
                                                        float wep_scale = gis.Height == 0 ? 1.0f : target_height / gis.Height;
                                                        float weppicturewidth = wep_scale * gis.Width;
                                                        float weppictureheight = wep_scale * gis.Height;
                                                        canvas.Translate(curx + 0, cury + (target_height - weppictureheight) / 2);
                                                        canvas.Scale(wep_scale);
                                                        StartProfiling(GHProfilingStyle.Bitmap);
                                                        gis.DrawOnCanvas(canvas, usingGL, false, true, fixRects, fixFiltering);
                                                        StopProfiling(GHProfilingStyle.Bitmap);
                                                        curx += weppicturewidth;
                                                        curx += innerspacing;
                                                    }
                                                    finally
                                                    {
                                                        canvas.Restore();
                                                    }
                                                    float endpicturex = curx;
                                                    StartProfiling(GHProfilingStyle.Text);
                                                    if (_localWeaponStyleObjDataItem[1].OutOfAmmo)
                                                    {
                                                        textPaint.TextSize = basefontsize;
                                                        printtext = "X";
                                                        SKColor oldcolor = textPaint.Color;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Red;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;

                                                    }
                                                    if (_localWeaponStyleObjDataItem[1].WrongAmmoType)
                                                    {
                                                        textPaint.Typeface = GHApp.LatoBold;
                                                        textPaint.TextSize = basefontsize;
                                                        printtext = "?";
                                                        SKColor oldcolor = textPaint.Color;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Red;
                                                        //canvas.DrawText(printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2, textPaint);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;
                                                        textPaint.Typeface = GHApp.LatoRegular;
                                                    }
                                                    if (_localWeaponStyleObjDataItem[1].NotBeingUsed || _localWeaponStyleObjDataItem[1].NotWeapon)
                                                    {
                                                        textPaint.Typeface = GHApp.LatoBold;
                                                        textPaint.TextSize = basefontsize;
                                                        printtext = "!";
                                                        SKColor oldcolor = textPaint.Color;
                                                        textPaint.Color = SKColors.Orange;
                                                        print_width = textPaint.MeasureText(printtext);
                                                        float ontopx = ((endpicturex - startpicturex) - print_width) / 2 + startpicturex;
                                                        float font_height = textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                                                        textPaint.Color = SKColors.Black;
                                                        textPaint.Style = SKPaintStyle.Stroke;
                                                        textPaint.StrokeWidth = textPaint.TextSize / 5;
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Style = SKPaintStyle.Fill;
                                                        textPaint.Color = SKColors.Orange;
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, ontopx, cury - textPaint.FontMetrics.Ascent + (target_height - font_height) / 2);
                                                        textPaint.Color = oldcolor;
                                                        textPaint.Typeface = GHApp.LatoRegular;
                                                    }
                                                    StopProfiling(GHProfilingStyle.Text);
                                                }
                                                else
                                                {
                                                    SKRect emptyHandedSource = new SKRect(0, 0, GHApp._statusEmptyHandedBitmap.Width, GHApp._statusEmptyHandedBitmap.Height);
                                                    float empty_handed_scale = rowheight / Math.Max(1, GHApp._statusEmptyHandedBitmap.Height);
                                                    if (valtext != "")
                                                    {
                                                        string printtext = "+";
                                                        print_width = textPaint.MeasureText(printtext);
                                                        textPaint.DrawTextOnCanvas(canvas, printtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                        curx += print_width;

                                                        emptyHandedSource = new SKRect(GHApp._statusEmptyHandedBitmap.Width / 2, 0, GHApp._statusEmptyHandedBitmap.Width, GHApp._statusEmptyHandedBitmap.Height);
                                                        target_width = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Width / 2;
                                                        target_height = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Height;
                                                    }
                                                    else
                                                    {
                                                        target_width = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Width;
                                                        target_height = empty_handed_scale * GHApp._statusEmptyHandedBitmap.Height;
                                                    }
                                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                    canvas.DrawImage(GHApp._statusEmptyHandedBitmap, emptyHandedSource, statusDest
#if GNH_MAUI
                                                    , SKSamplingOptions.Default
#endif
                                                    );
                                                    StopProfiling(GHProfilingStyle.Bitmap);
                                                    curx += target_width;
                                                    curx += innerspacing;
                                                }
                                            }

                                            if (isenabled3 && valtext3 != "")
                                            {
                                                /* Throwing weapons in quiver (which are not ammo by definition) */
                                                if (_localWeaponStyleObjDataItem[2] != null && _localWeaponStyleObjDataItem[2].IsThrowingWeapon && !_localWeaponStyleObjDataItem[2].IsAmmo)
                                                {
                                                    curx += innerspacing; /* More space to other weapon styles */
                                                    target_width = target_scale * GHApp._statusQuiveredWeaponStyleBitmap.Width;
                                                    target_height = target_scale * GHApp._statusQuiveredWeaponStyleBitmap.Height;
                                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                    canvas.DrawImage(GHApp._statusQuiveredWeaponStyleBitmap, statusDest,
#if GNH_MAUI
                                                        new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                                        highQualityPaint);
                                                    StopProfiling(GHProfilingStyle.Bitmap);
                                                    curx += target_width;
                                                    curx += innerspacing;

                                                    canvas.Save();
                                                    try
                                                    {
                                                        GlyphImageSource gis = _paintGlyphImageSource;
                                                        gis.ReferenceGamePage = this;
                                                        gis.UseUpperSide = false;
                                                        gis.AutoSize = true;
                                                        gis.Glyph = Math.Abs(_localWeaponStyleObjDataItem[2].ObjData.gui_glyph);
                                                        gis.ObjData = _localWeaponStyleObjDataItem[2];
                                                        gis.DoAutoSize();
                                                        float wep_scale = gis.Height == 0 ? 1.0f : target_height / gis.Height;
                                                        float weppicturewidth = wep_scale * gis.Width;
                                                        float weppictureheight = wep_scale * gis.Height;
                                                        canvas.Translate(curx + 0, cury + (target_height - weppictureheight) / 2);
                                                        canvas.Scale(wep_scale);
                                                        gis.DrawOnCanvas(canvas, usingGL, false, true, fixRects, fixFiltering);
                                                        curx += weppicturewidth;
                                                        curx += innerspacing;
                                                    }
                                                    finally
                                                    {
                                                        canvas.Restore();
                                                    }
                                                }
                                            }
                                        }
                                        textPaint.TextSize = savedfontsize;
                                        textPaint.Typeface = savedtypeface;
                                    }
                                    else
                                    {
                                        StartProfiling(GHProfilingStyle.Text);
                                        if (valtext != "")
                                        {
                                            print_width = textPaint.MeasureText(valtext);
                                            textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                            curx += print_width;
                                        }
                                        if (valtext2 != "")
                                        {
                                            string printtext = "/" + valtext2;
                                            print_width = textPaint.MeasureText(printtext);
                                            textPaint.DrawTextOnCanvas(canvas, printtext, curx, cury - textPaint.FontMetrics.Ascent);
                                            curx += print_width;
                                        }
                                        StopProfiling(GHProfilingStyle.Text);
                                    }
                                    curx += stdspacing;
                                }

                                /* Quick spell and wand */
                                lockTaken = false;
                                //lock (_quickLock)
                                try
                                {
                                    Monitor.TryEnter(curGame._quickLock, ref lockTaken);
                                    if (lockTaken)
                                    {
                                        _localQuickWandExceptinality = curGame._quickWandExceptionality;
                                        _localQuickWandGlyph = curGame._quickWandGlyph;
                                        _localQuickWandName = curGame._quickWandName;
                                        _localQuickSpellOtyp = curGame._quickSpellOtyp;
                                        _localQuickSpellGlyph = curGame._quickSpellGlyph;
                                        _localQuickSpellName = curGame._quickSpellName;
                                    }
                                }
                                finally
                                {
                                    if (lockTaken)
                                        Monitor.Exit(curGame._quickLock);
                                }
                                lockTaken = false;

                                if (_localQuickWandGlyph != GHApp.NoGlyph)
                                {
                                    target_width = target_scale * GHApp._statusQuickWandBitmap.Width;
                                    target_height = target_scale * GHApp._statusQuickWandBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._statusQuickWandBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    curx += target_width;
                                    curx += innerspacing;

                                    canvas.Save();
                                    try
                                    {
                                        GlyphImageSource gis = _paintGlyphImageSource;
                                        gis.ReferenceGamePage = this;
                                        gis.UseUpperSide = false;
                                        gis.AutoSize = true;
                                        gis.Glyph = Math.Abs(_localQuickWandGlyph);
                                        gis.ObjData = new ObjectDataItem(new Obj() { exceptionality = (byte)_localQuickWandExceptinality }, new ObjClassData(), false);
                                        gis.DoAutoSize();
                                        float wep_scale = gis.Height == 0 ? 1.0f : target_height / gis.Height;
                                        float weppicturewidth = wep_scale * gis.Width;
                                        float weppictureheight = wep_scale * gis.Height;
                                        canvas.Translate(curx + 0, cury + (target_height - weppictureheight) / 2);
                                        canvas.Scale(wep_scale);
                                        gis.DrawOnCanvas(canvas, usingGL, false, true, fixRects, fixFiltering);
                                        curx += weppicturewidth;
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                    curx += stdspacing;
                                }
                                if (_localQuickSpellGlyph != GHApp.NoGlyph)
                                {
                                    target_width = target_scale * GHApp._statusQuickSpellBitmap.Width;
                                    target_height = target_scale * GHApp._statusQuickSpellBitmap.Height;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._statusQuickSpellBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    curx += target_width;
                                    curx += innerspacing;
                                    canvas.Save();
                                    try
                                    {
                                        GlyphImageSource gis = _paintGlyphImageSource;
                                        gis.ReferenceGamePage = this;
                                        gis.UseUpperSide = true;
                                        gis.AutoSize = true;
                                        gis.ObjData = null;
                                        gis.Glyph = Math.Abs(_localQuickSpellGlyph);
                                        gis.DoAutoSize();
                                        float wep_scale = gis.Height == 0 ? 1.0f : target_height / gis.Height;
                                        float weppicturewidth = wep_scale * gis.Width;
                                        float weppictureheight = wep_scale * gis.Height;
                                        canvas.Translate(curx + 0, cury + (target_height - weppictureheight) / 2);
                                        canvas.Scale(wep_scale);
                                        gis.DrawOnCanvas(canvas, usingGL, false, true, fixRects, fixFiltering);
                                        curx += weppicturewidth;
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                    curx += stdspacing;
                                }


                                /* Right aligned */
                                bool turnsprinted = false;
                                float finalleftcurx = curx;
                                curx = canvaswidth - hmargin - row1RightShift;
                                float turnsleft = curx;

                                /* Turns */
                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_TIME].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_TIME].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_TIME].Text;
                                }
                                if (valtext != "")
                                {
                                    target_width = target_scale * GHApp._statusTurnsBitmap.Width;
                                    target_height = target_scale * GHApp._statusTurnsBitmap.Height;
                                    float print_width = textPaint.MeasureText(valtext);
                                    float newcurx = canvaswidth - hmargin - row1RightShift - print_width - innerspacing - target_width;
                                    if (newcurx >= finalleftcurx) /* Avoid printing status bar elements over each other */
                                    {
                                        turnsprinted = true;
                                        curx = newcurx;
                                        turnsleft = curx;
                                        statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                        StartProfiling(GHProfilingStyle.Bitmap);
                                        canvas.DrawImage(GHApp._statusTurnsBitmap, statusDest
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        );
                                        StopProfiling(GHProfilingStyle.Bitmap);
                                        curx += target_width;
                                        curx += innerspacing;
                                        StartProfiling(GHProfilingStyle.Text);
                                        textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                        StopProfiling(GHProfilingStyle.Text);
                                        curx += print_width;
                                    }
                                }

                                /* Gold */
                                bool goldprinted = false;
                                float goldleft = turnsleft;
                                if (!RightAligned2ndRow)
                                {
                                    valtext = "";
                                    if (_localStatusFields[(int)NhStatusFields.BL_GOLD].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_GOLD].Text != null)
                                    {
                                        valtext = _localStatusFields[(int)NhStatusFields.BL_GOLD].Text;
                                    }
                                    if (valtext != "")
                                    {
                                        GHSubstring printtext = valtext.Length > 11 && valtext[0] == '\\' ? new GHSubstring(valtext, 11) : new GHSubstring(valtext);
                                        target_width = target_scale * GHApp._statusGoldBitmap.Width;
                                        target_height = target_scale * GHApp._statusGoldBitmap.Height;
                                        float print_width = textPaint.MeasureText(printtext.Value);
                                        float newcurx = turnsleft - (turnsprinted ? stdspacing : 0) - print_width - innerspacing - target_width;
                                        if (newcurx >= finalleftcurx) /* Avoid printing status bar elements over each other */
                                        {
                                            goldprinted = true;
                                            curx = newcurx;
                                            goldleft = curx;
                                            statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                            canvas.DrawImage(GHApp._statusGoldBitmap, statusDest
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            );
                                            curx += target_width;
                                            curx += innerspacing;
                                            textPaint.DrawTextOnCanvas(canvas, printtext.Value, curx, cury - textPaint.FontMetrics.Ascent);
                                            curx += print_width;
                                        }
                                    }

                                    float scoreleft = goldleft;
                                    bool scoreprinted = false;
                                    if (ShowScore)
                                    {
                                        /* Score */
                                        valtext = "";
                                        if (_localStatusFields[(int)NhStatusFields.BL_SCORE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_SCORE].Text != null)
                                        {
                                            valtext = _localStatusFields[(int)NhStatusFields.BL_SCORE].Text;
                                        }
                                        if (valtext != "")
                                        {
                                            target_width = target_scale * GHApp._statusScoreBitmap.Width;
                                            target_height = target_scale * GHApp._statusScoreBitmap.Height;
                                            float print_width = textPaint.MeasureText(valtext);
                                            float newcurx = goldleft - (goldprinted || turnsprinted ? stdspacing : 0) - print_width - innerspacing - target_width;
                                            if (newcurx >= finalleftcurx) /* Avoid printing status bar elements over each other */
                                            {
                                                scoreprinted = true;
                                                curx = newcurx;
                                                scoreleft = curx;
                                                statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                canvas.DrawImage(GHApp._statusScoreBitmap, statusDest
#if GNH_MAUI
                                                , SKSamplingOptions.Default
#endif
                                                );
                                                curx += target_width;
                                                curx += innerspacing;
                                                textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                curx += print_width;
                                            }
                                        }
                                    }
                                    if (ShowXP)
                                    {
                                        /* XP Points */
                                        valtext = "";
                                        if (_localStatusFields[(int)NhStatusFields.BL_EXP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_EXP].Text != null)
                                        {
                                            valtext = _localStatusFields[(int)NhStatusFields.BL_EXP].Text;
                                        }
                                        if (valtext != "")
                                        {
                                            target_width = target_scale * GHApp._statusXPPointsBitmap.Width;
                                            target_height = target_scale * GHApp._statusXPPointsBitmap.Height;
                                            float print_width = textPaint.MeasureText(valtext);
                                            float newcurx = scoreleft - (goldprinted || turnsprinted || scoreprinted ? stdspacing : 0) - print_width - innerspacing - target_width;
                                            if (newcurx >= finalleftcurx) /* Avoid printing status bar elements over each other */
                                            {
                                                curx = newcurx;
                                                statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                canvas.DrawImage(GHApp._statusXPPointsBitmap, statusDest,
#if GNH_MAUI
                                                    new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                                    highQualityPaint);
                                                curx += target_width;
                                                curx += innerspacing;
                                                textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                curx += print_width;
                                            }
                                        }
                                    }
                                }


                                /* Second row */
                                curx = hmargin + row2LeftShift;
                                cury += rowheight + rowmargin;

                                /* Title */
                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_TITLE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_TITLE].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_TITLE].Text;
                                }
                                valtext = valtext.Trim();
                                if (valtext != "")
                                {
                                    StartProfiling(GHProfilingStyle.Text);
                                    textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                    StopProfiling(GHProfilingStyle.Text);
                                    float textprint_length = textPaint.MeasureText(valtext);
                                    curx += textprint_length;
                                    curx += stdspacing;
                                }

                                {
                                    /* Condition, status and buff marks */
                                    float marksize = rowheight * 0.80f;
                                    float markpadding = marksize / 8;
                                    if (_local_u_status_bits != 0)
                                    {
                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                        foreach (int status_mark in _statusmarkorder)
                                        {
                                            ulong statusbit = 1UL << status_mark;
                                            if ((_local_u_status_bits & statusbit) != 0)
                                            {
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

                                                SKRect source_rt = new SKRect();
                                                source_rt.Left = c_x;
                                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                source_rt.Top = c_y;
                                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                SKRect target_rt = new SKRect();
                                                target_rt.Left = curx;
                                                target_rt.Right = target_rt.Left + marksize;
                                                target_rt.Top = cury + (rowheight - marksize) / 2;
                                                target_rt.Bottom = target_rt.Top + marksize;
                                                StartProfiling(GHProfilingStyle.Bitmap);
                                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                , SKSamplingOptions.Default
#endif
                                                );
                                                StopProfiling(GHProfilingStyle.Bitmap);

                                                curx += marksize;
                                                curx += markpadding;
                                            }
                                        }
                                    }

                                    if (_local_u_condition_bits != 0)
                                    {
                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                        for (int condition_mark = 0; condition_mark < (int)bl_conditions.NUM_BL_CONDITIONS; condition_mark++)
                                        {
                                            ulong conditionbit = 1UL << condition_mark;
                                            if ((_local_u_condition_bits & conditionbit) != 0)
                                            {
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

                                                SKRect source_rt = new SKRect();
                                                source_rt.Left = c_x;
                                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                source_rt.Top = c_y;
                                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                SKRect target_rt = new SKRect();
                                                target_rt.Left = curx;
                                                target_rt.Right = target_rt.Left + marksize;
                                                target_rt.Top = cury + (rowheight - marksize) / 2;
                                                target_rt.Bottom = target_rt.Top + marksize;
                                                StartProfiling(GHProfilingStyle.Bitmap);
                                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                , SKSamplingOptions.Default
#endif
                                                );
                                                StopProfiling(GHProfilingStyle.Bitmap);

                                                curx += marksize;
                                                curx += markpadding;
                                            }
                                        }
                                    }

                                    ulong buff_bits;
                                    for (int buff_ulong = 0; buff_ulong < GHConstants.NUM_BUFF_BIT_ULONGS; buff_ulong++)
                                    {
                                        buff_bits = _local_u_buff_bits[buff_ulong];
                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                        if (buff_bits != 0)
                                        {
                                            for (int buff_idx = 0; buff_idx < 32; buff_idx++)
                                            {
                                                ulong buffbit = 1UL << buff_idx;
                                                if ((buff_bits & buffbit) != 0)
                                                {
                                                    int propidx = buff_ulong * 32 + buff_idx;
                                                    if (propidx > GHConstants.LAST_PROP)
                                                        break;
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

                                                    SKRect source_rt = new SKRect();
                                                    source_rt.Left = c_x;
                                                    source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                    source_rt.Top = c_y;
                                                    source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                    SKRect target_rt = new SKRect();
                                                    target_rt.Left = curx;
                                                    target_rt.Right = target_rt.Left + marksize;
                                                    target_rt.Top = cury + (rowheight - marksize) / 2;
                                                    target_rt.Bottom = target_rt.Top + marksize;
                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                    canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                    , SKSamplingOptions.Default
#endif
                                                    );
                                                    StopProfiling(GHProfilingStyle.Bitmap);

                                                    curx += marksize;
                                                    curx += markpadding;
                                                }
                                            }
                                        }
                                    }

                                    bool colorfound = false;
                                    for (int i = (int)NhColor.CLR_BLACK + 1; i < (int)NhColor.CLR_WHITE; i++)
                                    {
                                        if (i == (int)NhColor.NO_COLOR || i == (int)NhColor.CLR_GRAY)
                                            continue;

                                        colorfound = false;
                                        for (int j = 0; j < 6; j++)
                                        {
                                            if (_localStatusFields[(int)NhStatusFields.BL_STR + j].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_STR + j].Text != null)
                                            {
                                                if (_localStatusFields[(int)NhStatusFields.BL_STR + j].Color == i)
                                                {
                                                    colorfound = true;
                                                    break;
                                                }
                                            }
                                        }
                                        if (colorfound)
                                        {
                                            SKColor dotcolor = UIUtils.NHColor2SKColorCore(i, 0, true, false);
                                            SKPoint dotpoint = new SKPoint(curx + marksize / 4, cury + (rowheight - marksize) / 2 + marksize / 2);
                                            float dotradius = marksize / 8;
                                            textPaint.Color = dotcolor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawCircle(dotpoint, dotradius, textPaint.Paint);
                                            curx += marksize / 2;
                                            curx += markpadding;
                                        }
                                    }
                                    textPaint.Color = SKColors.White;
                                }

                                float final2ndrowleftcurx = curx;


                                /* Right aligned */
                                float dungeonleft = canvaswidth - hmargin - row2RightShift;
                                /* Dungeon level */
                                valtext = "";
                                if (_localStatusFields[(int)NhStatusFields.BL_LEVELDESC].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_LEVELDESC].Text != null)
                                {
                                    valtext = _localStatusFields[(int)NhStatusFields.BL_LEVELDESC].Text;
                                }
                                if (valtext != "")
                                {
                                    GHSubstring printtext;
                                    if (valtext.Length > 3 && (new GHSubstring(valtext, 0, 3)).IsEqualTo("DL:"))
                                    {
                                        printtext = new GHSubstring(valtext, 3);
                                    }
                                    else if (valtext.Length > 5 && (new GHSubstring(valtext, 0, 5)).IsEqualTo("Dlvl:"))
                                    {
                                        printtext = new GHSubstring(valtext, 5);
                                    }
                                    else
                                        printtext = new GHSubstring(valtext);

                                    target_width = target_scale * GHApp._statusDungeonLevelBitmap.Width;
                                    target_height = target_scale * GHApp._statusDungeonLevelBitmap.Height;
                                    float print_width = textPaint.MeasureText(printtext.Value);
                                    curx = canvaswidth - hmargin - row2RightShift - print_width - innerspacing - target_width;
                                    dungeonleft = curx;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    canvas.DrawImage(GHApp._statusDungeonLevelBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                    curx += target_width;
                                    curx += innerspacing;
                                    StartProfiling(GHProfilingStyle.Text);
                                    textPaint.DrawTextOnCanvas(canvas, printtext.Value, curx, cury - textPaint.FontMetrics.Ascent);
                                    StopProfiling(GHProfilingStyle.Text);
                                    curx += print_width;
                                }

                                float desktopleft = dungeonleft;
                                if (RightAligned2ndRow)
                                {
                                    valtext = "";
                                    if (_localStatusFields[(int)NhStatusFields.BL_GOLD].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_GOLD].Text != null)
                                    {
                                        valtext = _localStatusFields[(int)NhStatusFields.BL_GOLD].Text;
                                    }
                                    if (valtext != "")
                                    {
                                        GHSubstring printtext = valtext.Length > 11 && valtext[0] == '\\' ? new GHSubstring(valtext, 11) : new GHSubstring(valtext);
                                        target_width = target_scale * GHApp._statusGoldBitmap.Width;
                                        target_height = target_scale * GHApp._statusGoldBitmap.Height;
                                        float print_width = textPaint.MeasureText(printtext.Value);
                                        float newcurx = desktopleft - stdspacing - print_width - innerspacing - target_width;
                                        if (newcurx >= final2ndrowleftcurx) /* Avoid printing status bar elements over each other */
                                        {
                                            curx = newcurx;
                                            desktopleft = curx;
                                            statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                            canvas.DrawImage(GHApp._statusGoldBitmap, statusDest
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            );
                                            curx += target_width;
                                            curx += innerspacing;
                                            textPaint.DrawTextOnCanvas(canvas, printtext.Value, curx, cury - textPaint.FontMetrics.Ascent);
                                            curx += print_width;
                                        }
                                    }

                                    if (ShowScore)
                                    {
                                        /* Score */
                                        valtext = "";
                                        if (_localStatusFields[(int)NhStatusFields.BL_SCORE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_SCORE].Text != null)
                                        {
                                            valtext = _localStatusFields[(int)NhStatusFields.BL_SCORE].Text;
                                        }
                                        if (valtext != "")
                                        {
                                            target_width = target_scale * GHApp._statusScoreBitmap.Width;
                                            target_height = target_scale * GHApp._statusScoreBitmap.Height;
                                            float print_width = textPaint.MeasureText(valtext);
                                            float newcurx = desktopleft - stdspacing - print_width - innerspacing - target_width;
                                            if (newcurx >= final2ndrowleftcurx) /* Avoid printing status bar elements over each other */
                                            {
                                                curx = newcurx;
                                                desktopleft = curx;
                                                statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                canvas.DrawImage(GHApp._statusScoreBitmap, statusDest
#if GNH_MAUI
                                                , SKSamplingOptions.Default
#endif
                                                );
                                                curx += target_width;
                                                curx += innerspacing;
                                                textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                curx += print_width;
                                            }
                                        }
                                    }
                                    if (ShowXP)
                                    {
                                        /* XP Points */
                                        valtext = "";
                                        if (_localStatusFields[(int)NhStatusFields.BL_EXP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_EXP].Text != null)
                                        {
                                            valtext = _localStatusFields[(int)NhStatusFields.BL_EXP].Text;
                                        }
                                        if (valtext != "")
                                        {
                                            target_width = target_scale * GHApp._statusXPPointsBitmap.Width;
                                            target_height = target_scale * GHApp._statusXPPointsBitmap.Height;
                                            float print_width = textPaint.MeasureText(valtext);
                                            float newcurx = desktopleft - stdspacing - print_width - innerspacing - target_width;
                                            if (newcurx >= final2ndrowleftcurx) /* Avoid printing status bar elements over each other */
                                            {
                                                curx = newcurx;
                                                desktopleft = curx;
                                                statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                                canvas.DrawImage(GHApp._statusXPPointsBitmap, statusDest
#if GNH_MAUI
                                                , SKSamplingOptions.Default
#endif
                                                );
                                                curx += target_width;
                                                curx += innerspacing;
                                                textPaint.DrawTextOnCanvas(canvas, valtext, curx, cury - textPaint.FontMetrics.Ascent);
                                                curx += print_width;
                                            }
                                        }
                                    }
                                }

                                double chargeLevel = GHApp.BatteryChargeLevel;
                                float chargePercentage = (float)chargeLevel / 100;
                                if (ShowBattery || chargePercentage <= GHConstants.CriticalBatteryChargeLevel)
                                {
                                    target_width = target_scale * GHApp._batteryFrameBitmap.Width;
                                    target_height = target_scale * GHApp._batteryFrameBitmap.Height;
                                    curx = desktopleft - innerspacing * 5 - target_width;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._batteryFrameBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    desktopleft = curx;

                                    int alen = _shineAnimation.Length;
                                    if (chargePercentage <= GHConstants.CriticalBatteryChargeLevel)
                                    {
                                        textPaint.Color = _magicShineOutlineColor.WithAlpha((byte)(_shineAnimation[generalcountervalue % alen] * 255));
                                        canvas.DrawImage(GHApp._batteryRedFrameBitmap, statusDest
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , textPaint.Paint);
                                    }

                                    const int topMargin = 12, bottomMargin = 5, hMargin = 6;

                                    if (chargeLevel <= 9)
                                    {
                                        string drawtext = ((int)chargeLevel).ToString();
                                        textPaint.TextSize = diffontsize;
                                        //textPaint.TextAlign = SKTextAlign.Center;
                                        float alpha = _shineAnimation[generalcountervalue % alen];
                                        textPaint.Color = new SKColor(255, (byte)(alpha * 0 + (1 - alpha) * 255), (byte)(alpha * 0 + (1 - alpha) * 255));
                                        float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                                        float fsize = textPaint.FontSpacing;
                                        float vpadding = (vsize - fsize) / 2;
                                        SKPoint drawpoint = new SKPoint(curx + target_width / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                                        textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);
                                        //textPaint.TextAlign = SKTextAlign.Left;
                                        textPaint.TextSize = basefontsize;
                                        textPaint.Color = SKColors.White;
                                    }

                                    int totalHeight = GHApp._batteryFrameBitmap.Height;
                                    int fillHeight = totalHeight - topMargin - bottomMargin;
                                    float calcFillHeight = fillHeight * chargePercentage;
                                    float addedFillTop = fillHeight - calcFillHeight;

                                    float r_mult = chargePercentage <= 0.25f ? chargePercentage * 2.0f + 0.5f : chargePercentage <= 0.5f ? 1.0f : (1.0f - chargePercentage) * 2.0f;
                                    float g_mult = chargePercentage <= 0.25f ? 0 : chargePercentage <= 0.5f ? (chargePercentage - 0.25f) * 4.0f : 1.0f;
                                    textPaint.Color = new SKColor((byte)(255 * r_mult), (byte)(255 * g_mult), 0);

                                    statusDest = new SKRect(curx + hMargin * target_scale, cury + (topMargin + addedFillTop) * target_scale, curx + target_width - hMargin * target_scale, cury + target_height - bottomMargin * target_scale);
                                    canvas.DrawRect(statusDest, textPaint.Paint);
                                    textPaint.Color = SKColors.White;

                                    curx += target_width;
                                }

                                ulong freeDiskSpaceInBytes = GHApp.FreeDiskSpaceInBytes;
                                if (WarnLowDiskSpace && freeDiskSpaceInBytes <= GHConstants.DiskSpaceLowThresholdInBytes)
                                {
                                    target_width = target_scale * GHApp._diskBitmap.Width;
                                    target_height = target_scale * GHApp._diskBitmap.Height;
                                    curx = desktopleft - innerspacing * 5 - target_width;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(freeDiskSpaceInBytes <= GHConstants.DiskSpaceCriticalThresholdInBytes ? GHApp._diskRedBitmap : GHApp._diskYellowBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    desktopleft = curx;

                                    int alen = _shineAnimation.Length;
                                    if (freeDiskSpaceInBytes <= GHConstants.DiskSpaceSuperCriticalThresholdInBytes)
                                    {
                                        textPaint.Color = _magicShineOutlineColor.WithAlpha((byte)(_shineAnimation[generalcountervalue % alen] * 255));
                                        canvas.DrawImage(GHApp._diskBitmap, statusDest
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , textPaint.Paint);
                                    }

                                    curx += target_width;
                                }

                                if (ShowFPS)
                                {
                                    target_width = target_scale * GHApp._fpsBitmap.Width;
                                    target_height = target_scale * GHApp._fpsBitmap.Height;
                                    curx = desktopleft - innerspacing * 5 - target_width;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._fpsBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    desktopleft = curx;

                                    string drawtext;
                                    //lockTaken = false;
                                    //lock (_fpslock)
                                    //try
                                    //{
                                    //    Monitor.TryEnter(_fpslock, ref lockTaken);
                                    //    if (lockTaken)
                                    //    {
                                    //        _localFps = _fps;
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
                                    textPaint.TextSize = diffontsize;
                                    //textPaint.TextAlign = SKTextAlign.Center;
                                    float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                                    float fsize = textPaint.FontSpacing;
                                    float vpadding = (vsize - fsize) / 2;
                                    SKPoint drawpoint = new SKPoint(curx + target_width / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                                    textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);
                                    //textPaint.TextAlign = SKTextAlign.Left;
                                    textPaint.TextSize = basefontsize;
                                }

                                if (ShowMemory)
                                {
                                    target_width = target_scale * GHApp._memoryBitmap.Width;
                                    target_height = target_scale * GHApp._memoryBitmap.Height;
                                    curx = desktopleft - innerspacing * 5 - target_width;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._memoryBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    desktopleft = curx;

                                    string drawtext;
                                    _localMemUsage = GHApp.MemoryUsageInBytes;
                                    drawtext = (_localMemUsage / (1024 * 1024)).ToString();

                                    const int topMargin = 7, bottomMargin = 20;
                                    textPaint.Color = SKColors.White;
                                    textPaint.TextSize = diffontsize;
                                    float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                                    float fsize = textPaint.FontSpacing;
                                    float vpadding = (vsize - fsize) / 2;
                                    SKPoint drawpoint = new SKPoint(curx + target_width / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                                    textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);
                                    textPaint.TextSize = basefontsize;
                                }

                                if (ShowZoom)
                                {
                                    target_width = target_scale * GHApp._zoomBitmap.Width;
                                    target_height = target_scale * GHApp._zoomBitmap.Height;
                                    curx = desktopleft - innerspacing * 5 - target_width;
                                    statusDest = new SKRect(curx, cury, curx + target_width, cury + target_height);
                                    canvas.DrawImage(GHApp._zoomBitmap, statusDest
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    desktopleft = curx;

                                    float percentage = usedFontSize / DefaultMapFontSize;
                                    int percentage_int = (int)(percentage * 100);
                                    string drawtext = percentage_int.ToString();

                                    const int topMargin = 12, bottomMargin = 12;
                                    const int leftMargin = 5, rightMargin = 11;
                                    textPaint.Color = SKColors.White;
                                    textPaint.TextSize = diffontsize * 0.9f;
                                    float vsize = target_height - (topMargin + bottomMargin) * target_scale;
                                    float fsize = textPaint.FontSpacing;
                                    float vpadding = (vsize - fsize) / 2;
                                    SKPoint drawpoint = new SKPoint(curx + leftMargin + (target_width - leftMargin - rightMargin) / 2, cury + (topMargin * target_scale) + vpadding - textPaint.FontMetrics.Ascent);
                                    textPaint.DrawTextOnCanvas(canvas, drawtext, drawpoint, SKTextAlign.Center);

                                    if (MapFontShowPercentageDecimal)
                                    {
                                        const int topFractionMargin = 46, bottomFractionMargin = 4;
                                        int fraction_int = (int)((percentage * 100 - (float)Math.Floor(percentage * 100)) * 10);
                                        string drawtext2 = fraction_int.ToString();
                                        textPaint.TextSize = textPaint.TextSize * 0.7f;
                                        float vsize2 = target_height - (topFractionMargin + bottomFractionMargin) * target_scale;
                                        float fsize2 = textPaint.FontSpacing;
                                        float vpadding2 = (vsize2 - fsize2) / 2;
                                        SKPoint drawpoint2 = new SKPoint(curx + leftMargin + (target_width - leftMargin - rightMargin) / 2, cury + (topFractionMargin * target_scale) + vpadding2 - textPaint.FontMetrics.Ascent);
                                        textPaint.DrawTextOnCanvas(canvas, drawtext2, drawpoint2, SKTextAlign.Center);
                                    }

                                    textPaint.TextSize = basefontsize;
                                }

                                if (ShowRecording)
                                {
                                    if (GHApp.RecordGame && !PlayingReplay)
                                    {
                                        target_width = rowheight / 4;
                                        target_height = rowheight;
                                        curx = desktopleft - innerspacing * 6 - target_width;
                                        desktopleft = curx;
                                        SKPoint dotpoint = new SKPoint(curx + target_width / 2, cury + target_height / 2);
                                        float dotradius = target_width / 2;
                                        textPaint.Color = SKColors.Red;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(dotpoint, dotradius, textPaint.Paint);
                                        curx += target_width;
                                    }
                                }

                                /* Pets */
                                if (ShowPets)
                                {
                                    //lock (_petDataLock)
                                    {
                                        textPaint.Color = SKColors.White;
                                        textPaint.Typeface = GHApp.LatoRegular;
                                        textPaint.TextSize = 36;
                                        float pet_target_height = inverse_canvas_scale * (float)(stdButtonHeight + stdRefButtonWidth) / 2;
                                        float pet_picture_target_height = pet_target_height * 0.56f;
                                        float pet_hp_target_height = pet_target_height * 0.24f;
                                        float pet_status_target_height = pet_target_height * 0.2f;
                                        float pet_hp_size = textPaint.TextSize * pet_hp_target_height / textPaint.FontSpacing;
                                        float pet_target_width = pet_target_height;

                                        SKRect menubuttonrect = GetThreadSafeViewScreenRect(GameMenuButton); //UseSimpleCmdLayout ? SimpleGameMenuButton : GameMenuButton
                                        SKRect canvasrect = GetThreadSafeViewScreenRect(MainCanvasView);
                                        SKRect adjustedrect = new SKRect(menubuttonrect.Left - canvasrect.Left, menubuttonrect.Top - canvasrect.Top, menubuttonrect.Right - canvasrect.Left, menubuttonrect.Bottom - canvasrect.Top);
                                        float menu_button_left = adjustedrect.Left;
                                        /* Below is a bit more efficient, but needs to be updated if UI is changed */
                                        //float menu_button_left = (float)(UseSimpleCmdLayout ? UIGrid.ThreadSafeX + SimpleUpperCmdLayout.ThreadSafeX + SimpleGameMenuLayout.ThreadSafeX + SimpleGameMenuButton.ThreadSafeX
                                        //    : UIGrid.ThreadSafeX + UpperCmdLayout.ThreadSafeX + GameMenuLayout.ThreadSafeX + GameMenuButton.ThreadSafeX)
                                        //    * inverse_canvas_scale;
                                        float pet_tx_start = orbleft + orbbordersize * 1.1f;
                                        if (!cornerModel.IsEmpty)
                                        {
                                            /* The pets' rows move in from the rounded corners as the orb column beside them does */
                                            float petsTop = statusbarheight + 5.0f;
                                            float petsBottom = petsTop + Math.Max(1, NumDisplayedPetRows) * (pet_target_height + textPaint.FontSpacing / 2);
                                            float petsLeftShift, petsRightShift;
                                            GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, petsTop, petsBottom, orbleft, canvasheight, out petsLeftShift, out petsRightShift);
                                            pet_tx_start += petsLeftShift;
                                        }
                                        tx = pet_tx_start;
                                        ty = statusbarheight + 5.0f;
                                        int petrownum = 0;
                                        int petidx = -1;

                                        foreach (GHPetDataItem pdi in _localPetData)
                                        {
                                            petidx++;
                                            monst_info mi = pdi.Data;
                                            canvas.Save();
                                            try
                                            {
                                                canvas.ClipRect(new SKRect(tx - 1, ty - 1, tx + pet_target_width + 1, ty + pet_target_height + 2));
                                                SKRect usedRect = new SKRect();
                                                if (petidx < _localPetRects.Count)
                                                    _localPetRects[petidx] = usedRect = new SKRect(tx, ty, tx + pet_target_width, ty + pet_target_height);

                                                float petpicturewidth = 0f;
                                                float petpictureheight = 0f;
                                                canvas.Save();
                                                try
                                                {
                                                    GlyphImageSource gis = _paintGlyphImageSource;
                                                    gis.ReferenceGamePage = this;
                                                    gis.UseUpperSide = false; /* Monsters are generally full-sized */
                                                    gis.AutoSize = true;
                                                    gis.ObjData = null;
                                                    gis.Glyph = Math.Abs(mi.gui_glyph);
                                                    gis.DoAutoSize();
                                                    float pet_scale = Math.Min(gis.Width == 0 ? 1.0f : pet_target_width / gis.Width, gis.Height == 0 ? 1.0f : pet_picture_target_height / gis.Height);
                                                    petpicturewidth = pet_scale * gis.Width;
                                                    petpictureheight = pet_scale * gis.Height;
                                                    canvas.Translate(tx + (pet_target_width - petpicturewidth) / 2, ty + (pet_picture_target_height - petpictureheight));
                                                    canvas.Scale(pet_scale);
                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                    gis.DrawOnCanvas(canvas, usingGL, _localIsPointerHovering && usedRect.Contains(_localPointerHoverLocation), false, fixRects, fixFiltering);
                                                    StopProfiling(GHProfilingStyle.Bitmap);
                                                }
                                                finally
                                                {
                                                    canvas.Restore();
                                                }

                                                float curpety = ty + pet_picture_target_height;
                                                textPaint.TextSize = pet_hp_size;
                                                //textPaint.TextAlign = SKTextAlign.Center;
                                                float petHPHeight = textPaint.FontSpacing;
                                                float barpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                                                SKRect petHPRect = new SKRect(tx, curpety, tx + pet_target_width, curpety + petHPHeight);
                                                float petpct = mi.mhpmax <= 0 ? 0.0f : (float)mi.mhp / (float)mi.mhpmax;
                                                SKRect petHPFill = new SKRect(tx, curpety, tx + pet_target_width * petpct, curpety + petHPHeight);
                                                textPaint.Color = SKColors.Red.WithAlpha(144);
                                                StartProfiling(GHProfilingStyle.Rect);
                                                canvas.DrawRect(petHPFill, textPaint.Paint);
                                                SKRect petHPNonFill = new SKRect(tx + pet_target_width * petpct, curpety, tx + pet_target_width, curpety + petHPHeight);
                                                textPaint.Color = SKColors.Gray.WithAlpha(144);
                                                canvas.DrawRect(petHPNonFill, textPaint.Paint);
                                                textPaint.Color = SKColors.Black.WithAlpha(144);
                                                textPaint.Style = SKPaintStyle.Stroke;
                                                textPaint.StrokeWidth = 2;
                                                canvas.DrawRect(petHPRect, textPaint.Paint);
                                                StopProfiling(GHProfilingStyle.Rect);

                                                curpety += barpadding - textPaint.FontMetrics.Ascent;
                                                textPaint.Style = SKPaintStyle.Fill;
                                                textPaint.Color = SKColors.White;
                                                StartProfiling(GHProfilingStyle.Text);
                                                textPaint.DrawTextOnCanvas(canvas, mi.mhp + "(" + mi.mhpmax + ")", tx + pet_target_width / 2, curpety, SKTextAlign.Center);
                                                StopProfiling(GHProfilingStyle.Text);

                                                {
                                                    /* Condition, status and buff marks */
                                                    curx = tx;
                                                    cury = petHPRect.Bottom;
                                                    rowheight = pet_status_target_height;

                                                    float marksize = rowheight * 0.95f;
                                                    float markpadding = marksize / 8;
                                                    ulong pet_status_bits;
                                                    pet_status_bits = mi.status_bits;
                                                    if (pet_status_bits != 0)
                                                    {
                                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                                        foreach (int status_mark in _statusmarkorder)
                                                        {
                                                            ulong statusbit = 1UL << status_mark;
                                                            if ((pet_status_bits & statusbit) != 0)
                                                            {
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

                                                                SKRect source_rt = new SKRect();
                                                                source_rt.Left = c_x;
                                                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                                source_rt.Top = c_y;
                                                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                                SKRect target_rt = new SKRect();
                                                                target_rt.Left = curx;
                                                                target_rt.Right = target_rt.Left + marksize;
                                                                target_rt.Top = cury + (rowheight - marksize) / 2;
                                                                target_rt.Bottom = target_rt.Top + marksize;
                                                                StartProfiling(GHProfilingStyle.Bitmap);
                                                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                                , SKSamplingOptions.Default
#endif
                                                                );
                                                                StopProfiling(GHProfilingStyle.Bitmap);

                                                                curx += marksize;
                                                                curx += markpadding;
                                                            }
                                                        }
                                                    }

                                                    ulong pet_condition_bits;
                                                    pet_condition_bits = mi.condition_bits;
                                                    if (pet_condition_bits != 0)
                                                    {
                                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                                        for (int condition_mark = 0; condition_mark < (int)bl_conditions.NUM_BL_CONDITIONS; condition_mark++)
                                                        {
                                                            ulong conditionbit = 1UL << condition_mark;
                                                            if ((pet_condition_bits & conditionbit) != 0)
                                                            {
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

                                                                SKRect source_rt = new SKRect();
                                                                source_rt.Left = c_x;
                                                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                                source_rt.Top = c_y;
                                                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                                SKRect target_rt = new SKRect();
                                                                target_rt.Left = curx;
                                                                target_rt.Right = target_rt.Left + marksize;
                                                                target_rt.Top = cury + (rowheight - marksize) / 2;
                                                                target_rt.Bottom = target_rt.Top + marksize;
                                                                StartProfiling(GHProfilingStyle.Bitmap);
                                                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                                , SKSamplingOptions.Default
#endif
                                                                );
                                                                StopProfiling(GHProfilingStyle.Bitmap);

                                                                curx += marksize;
                                                                curx += markpadding;
                                                            }
                                                        }
                                                    }

                                                    ulong buff_bits;
                                                    for (int buff_ulong = 0; buff_ulong < GHConstants.NUM_BUFF_BIT_ULONGS; buff_ulong++)
                                                    {
                                                        buff_bits = mi.buff_bits[buff_ulong];
                                                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                                                        if (buff_bits != 0)
                                                        {
                                                            for (int buff_idx = 0; buff_idx < 32; buff_idx++)
                                                            {
                                                                ulong buffbit = 1UL << buff_idx;
                                                                if ((buff_bits & buffbit) != 0)
                                                                {
                                                                    int propidx = buff_ulong * 32 + buff_idx;
                                                                    if (propidx > GHConstants.LAST_PROP)
                                                                        break;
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

                                                                    SKRect source_rt = new SKRect();
                                                                    source_rt.Left = c_x;
                                                                    source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                                                    source_rt.Top = c_y;
                                                                    source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                                                    SKRect target_rt = new SKRect();
                                                                    target_rt.Left = curx;
                                                                    target_rt.Right = target_rt.Left + marksize;
                                                                    target_rt.Top = cury + (rowheight - marksize) / 2;
                                                                    target_rt.Bottom = target_rt.Top + marksize;
                                                                    StartProfiling(GHProfilingStyle.Bitmap);
                                                                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                                                    canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                                                    , SKSamplingOptions.Default
#endif
                                                                    );
                                                                    StopProfiling(GHProfilingStyle.Bitmap);

                                                                    curx += marksize;
                                                                    curx += markpadding;
                                                                }
                                                            }
                                                        }
                                                    }
                                                }

                                                /* Next pet */
                                                tx += pet_target_width;
                                                if (tx + pet_target_width * 1.08f > menu_button_left)
                                                {
                                                    tx = pet_tx_start;
                                                    ty += pet_target_height + textPaint.FontSpacing / 2;
                                                    petrownum++;
                                                    if (petrownum >= NumDisplayedPetRows)
                                                        break;
                                                }
                                                else
                                                    tx += pet_target_width * 0.08f;
                                            }
                                            finally
                                            {
                                                canvas.Restore();
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        bool orbsok = false;
                        bool prevwepok = false;
                        bool isunwield = false;
                        bool polearmok = false;
                        bool skillbuttonok = false;
                        orbsok = _localStatusFields[(int)NhStatusFields.BL_HPMAX].Text != "" && _localStatusFields[(int)NhStatusFields.BL_HPMAX].Text != "0";
                        skillbuttonok = _localStatusFields[(int)NhStatusFields.BL_SKILL].Text != null && _localStatusFields[(int)NhStatusFields.BL_SKILL].Text == "Skill" && GHApp.ShowSkillContextButton;
                        if (_localWeaponStyleObjDataItem[0] != null)
                        {
                            prevwepok = _localWeaponStyleObjDataItem[0].PreviousWeaponFound || _localWeaponStyleObjDataItem[0].PreviousUnwield;
                            isunwield = _localWeaponStyleObjDataItem[0].PreviousUnwield;
                            polearmok = _localWeaponStyleObjDataItem[0].IsAppliablePolearm && GHApp.ShowPolearmContextButton;
                        }
                        float lastdrawnrecty = ClassicStatusBar ? Math.Max(abilitybuttonbottom, lastStatusRowPrintY + 0.0f * lastStatusRowFontSpacing) : statusbarheight;
                        tx = orbleft;
                        ty = lastdrawnrecty + 5.0f;
                        /* Aligned with the orb column top, which in classic mode sits
                           below the ability button rather than at the status bar */
                        debugDashboardAnchor = new SKRect(
                            orbleft + orbbordersize + GHConstants.DebugDashboardLeftMargin,
                            lastdrawnrecty + GHConstants.DebugDashboardTopMargin,
                            canvaswidth, canvasheight);
                        float oldFontSize = textPaint.TextSize;
                        float testFontSize = GHConstants.SkillButtonBaseFontSize * orbbordersize / 50.0f;
                        textPaint.TextSize = testFontSize;
                        float fontspaceneeded = textPaint.FontSpacing * (showKeyboardShortcuts ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1f);
                        /* The message and here windows' row height, from the font UIUtils.SetCreateGHWindow gives both */
                        SKTypeface oldTypeface = textPaint.Typeface;
                        textPaint.Typeface = GHApp.DejaVuSansMonoTypeface;
                        textPaint.TextSize = GHConstants.WindowMessageFontSize * messageTextScale;
                        float messageRowHeight = textPaint.FontSpacing;
                        textPaint.Typeface = oldTypeface;
                        textPaint.TextSize = oldFontSize;

                        int leftButtonsAvailable = 0;
                        if (skillbuttonok)
                            leftButtonsAvailable |= GHLeftSideButtons.Skills;
                        if (polearmok)
                            leftButtonsAvailable |= GHLeftSideButtons.Polearm;
                        if (prevwepok)
                            leftButtonsAvailable |= GHLeftSideButtons.WieldLast;
                        if (_localStatusButtonValues[(int)status_button_types.STATUS_BUTTON_MONSTER_ABILITIES] != 0)
                            leftButtonsAvailable |= GHLeftSideButtons.Monster;
                        if (_localStatusButtonValues[(int)status_button_types.STATUS_BUTTON_EFFECTS] != 0)
                            leftButtonsAvailable |= GHLeftSideButtons.Effects;

                        /* The column's start below the orbs, whether or not their values are there to draw them */
                        float leftButtonsFirstTop = ShowOrbs || !ClassicStatusBar ? ty + orbbordersize + 5 + orbbordersize : lastdrawnrecty;

                        /* HP and MP */
                        if ((ShowOrbs || !ClassicStatusBar) && orbsok)
                        {
                            float orbfillpercentage;
                            string valtext;
                            string maxtext;
                            GetOrbValues(_localStatusFields, false, out valtext, out maxtext, out orbfillpercentage);
                            SKRect orbBorderDest = new SKRect(tx, ty, tx + orbbordersize, ty + orbbordersize);
                            healthRect = orbBorderDest;
                            //healthRectDrawn = true;
                            DrawOrb(canvas, textPaint, orbBorderDest, SKColors.Red, valtext, maxtext, orbfillpercentage, ShowMaxHealthInOrb, false /* isPointerHovering && orbBorderDest.Contains(pointerHoverLocation) */);

                            GetOrbValues(_localStatusFields, true, out valtext, out maxtext, out orbfillpercentage);
                            orbBorderDest = new SKRect(tx, ty + orbbordersize + 5, tx + orbbordersize, ty + orbbordersize + 5 + orbbordersize);
                            manaRect = orbBorderDest;
                            //manaRectDrawn = true;
                            DrawOrb(canvas, textPaint, orbBorderDest, SKColors.Blue, valtext, maxtext, orbfillpercentage, ShowMaxManaInOrb, false /* isPointerHovering && orbBorderDest.Contains(pointerHoverLocation) */);
                            lastdrawnrecty = orbBorderDest.Bottom;
                        }

                        /* The limit is where the message and here windows would reach at the sizes the settings allow, so the
                           count does not follow what they show now or whether they exist; each button advances the column by
                           its gap, image and label rows */
                        if (curGame != null)
                            _leftButtonsHereWindowRows = curGame.HereWindowShown ? curGame.HereWindowSize + 1 : 0;
                        float leftButtonsWindowTop = GHLeftSideButtons.GetMessageWindowTop(canvasheight, messageRowHeight, NumDisplayedMessages,
                            (float)usedButtonRowStackHeight * inverse_canvas_scale + GHConstants.ContextButtonBottomStartMargin);
                        if (_leftButtonsHereWindowRows > 0)
                            leftButtonsWindowTop = GHLeftSideButtons.GetMaximumHereWindowTop(leftButtonsWindowTop, messageRowHeight, _leftButtonsHereWindowRows,
                                GHWindow.DefaultPadding.Top + GHWindow.DefaultPadding.Bottom + 10f * messageTextScale);
                        int leftButtonsCapacity = GHLeftSideButtons.GetCapacity(leftButtonsFirstTop, leftButtonsWindowTop, 15.0f + orbbordersize + fontspaceneeded);
                        int leftButtonsShown = GHLeftSideButtons.Select(leftButtonsAvailable, leftButtonsCapacity);

                        if (!cornerModel.IsEmpty)
                        {
                            /* The orbs and the left column move in from the rounded corners over the column's whole span */
                            float columnLeftShift, columnRightShift;
                            GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, ty, Math.Max(ty, leftButtonsWindowTop), orbleft, canvasheight,
                                out columnLeftShift, out columnRightShift);
                            tx = orbleft + columnLeftShift;
                            debugDashboardAnchor.Left += columnLeftShift;
                        }

                        /* Top to bottom by permanency: form, wielded polearm, spell effects, weapon swap, skill alert */
                        if ((leftButtonsShown & GHLeftSideButtons.Monster) != 0)
                        {
                            SKRect monsterDest = new SKRect(tx, lastdrawnrecty + 15.0f, tx + orbbordersize, lastdrawnrecty + 15.0f + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float btnBaseFontSize = GHConstants.SkillButtonBaseFontSize * monsterDest.Width / 50.0f;
                            textPaint.TextSize = btnBaseFontSize;
                            string monsterKeyboardShortcut = MonsterKeyboardShortcut;
                            bool showMonsterShortcut = showKeyboardShortcuts && !string.IsNullOrEmpty(monsterKeyboardShortcut);
                            float monsterLabelHeight = textPaint.FontSpacing * (showMonsterShortcut ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1.0f);
                            SKRect monsterHitRect = new SKRect(monsterDest.Left, monsterDest.Top, monsterDest.Right, monsterDest.Bottom + monsterLabelHeight);
                            monsterRect = monsterHitRect;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && monsterHitRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(GHApp._monsterBitmap, monsterDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (monsterDest.Left + monsterDest.Right) / 2;
                            float text_y = monsterDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, "Monster", text_x, text_y, SKTextAlign.Center);
                            lastdrawnrecty = monsterDest.Bottom + textPaint.FontSpacing;
                            if (showMonsterShortcut)
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = btnBaseFontSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, monsterKeyboardShortcut, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.Color = SKColors.White;
                                lastdrawnrecty += textPaint.FontSpacing;
                                textPaint.TextSize = btnBaseFontSize;
                            }
                        }

                        if ((leftButtonsShown & GHLeftSideButtons.Polearm) != 0)
                        {
                            SKRect poleDest = new SKRect(tx, lastdrawnrecty + 15.0f, tx + orbbordersize, lastdrawnrecty + 15.0f + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float btnBaseFontSize = GHConstants.SkillButtonBaseFontSize * poleDest.Width / 50.0f;
                            textPaint.TextSize = btnBaseFontSize;
                            string polearmKeyboardShortcut = PolearmKeyboardShortcut;
                            bool showPolearmShortcut = showKeyboardShortcuts && !string.IsNullOrEmpty(polearmKeyboardShortcut);
                            float poleLabelHeight = textPaint.FontSpacing * (showPolearmShortcut ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1.0f);
                            SKRect poleHitRect = new SKRect(poleDest.Left, poleDest.Top, poleDest.Right, poleDest.Bottom + poleLabelHeight);
                            poleRect = poleHitRect;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && poleHitRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(GHApp._polearmBitmap, poleDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (poleDest.Left + poleDest.Right) / 2;
                            float text_y = poleDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, "Polearm", text_x, text_y, SKTextAlign.Center);
                            lastdrawnrecty = poleDest.Bottom + textPaint.FontSpacing;
                            if (showPolearmShortcut)
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = btnBaseFontSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, polearmKeyboardShortcut, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.Color = SKColors.White;
                                lastdrawnrecty += textPaint.FontSpacing;
                                textPaint.TextSize = btnBaseFontSize;
                            }
                        }

                        if ((leftButtonsShown & GHLeftSideButtons.Effects) != 0)
                        {
                            SKRect effectsDest = new SKRect(tx, lastdrawnrecty + 15.0f, tx + orbbordersize, lastdrawnrecty + 15.0f + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float btnBaseFontSize = GHConstants.SkillButtonBaseFontSize * effectsDest.Width / 50.0f;
                            textPaint.TextSize = btnBaseFontSize;
                            string effectsKeyboardShortcut = EffectsKeyboardShortcut;
                            bool showEffectsShortcut = showKeyboardShortcuts && !string.IsNullOrEmpty(effectsKeyboardShortcut);
                            float effectsLabelHeight = textPaint.FontSpacing * (showEffectsShortcut ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1.0f);
                            SKRect effectsHitRect = new SKRect(effectsDest.Left, effectsDest.Top, effectsDest.Right, effectsDest.Bottom + effectsLabelHeight);
                            effectsRect = effectsHitRect;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && effectsHitRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(GHApp._effectsBitmap, effectsDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (effectsDest.Left + effectsDest.Right) / 2;
                            float text_y = effectsDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, "Effects", text_x, text_y, SKTextAlign.Center);
                            lastdrawnrecty = effectsDest.Bottom + textPaint.FontSpacing;
                            if (showEffectsShortcut)
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = btnBaseFontSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, effectsKeyboardShortcut, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.Color = SKColors.White;
                                lastdrawnrecty += textPaint.FontSpacing;
                                textPaint.TextSize = btnBaseFontSize;
                            }
                        }

                        if ((leftButtonsShown & GHLeftSideButtons.WieldLast) != 0)
                        {
                            SKRect prevWepDest = new SKRect(tx, lastdrawnrecty + 15.0f, tx + orbbordersize, lastdrawnrecty + 15.0f + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float btnBaseFontSize = GHConstants.SkillButtonBaseFontSize * prevWepDest.Width / 50.0f;
                            textPaint.TextSize = btnBaseFontSize;
                            string prevWepKeyboardShortcut = PrevWepKeyboardShortcut;
                            bool showPrevWepShortcut = showKeyboardShortcuts && !string.IsNullOrEmpty(prevWepKeyboardShortcut);
                            float prevWepLabelHeight = textPaint.FontSpacing * (showPrevWepShortcut ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1.0f);
                            SKRect prevWepHitRect = new SKRect(prevWepDest.Left, prevWepDest.Top, prevWepDest.Right, prevWepDest.Bottom + prevWepLabelHeight);
                            prevWepRect = prevWepHitRect;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && prevWepHitRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(isunwield ? GHApp._prevUnwieldBitmap : GHApp._prevWepBitmap, prevWepDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (prevWepDest.Left + prevWepDest.Right) / 2;
                            float text_y = prevWepDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, isunwield ? "Unwield" : "Wield Last", text_x, text_y, SKTextAlign.Center);
                            lastdrawnrecty = prevWepDest.Bottom + textPaint.FontSpacing;
                            if (showPrevWepShortcut)
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = btnBaseFontSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, prevWepKeyboardShortcut, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.Color = SKColors.White;
                                lastdrawnrecty += textPaint.FontSpacing;
                                textPaint.TextSize = btnBaseFontSize;
                            }
                        }

                        if ((leftButtonsShown & GHLeftSideButtons.Skills) != 0)
                        {
                            SKRect skillDest = new SKRect(tx, lastdrawnrecty + 15.0f, tx + orbbordersize, lastdrawnrecty + 15.0f + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            float btnBaseFontSize = GHConstants.SkillButtonBaseFontSize * skillDest.Width / 50.0f;
                            textPaint.TextSize = btnBaseFontSize;
                            string skillsKeyboardShortcut = SkillsKeyboardShortcut;
                            bool showSkillsShortcut = showKeyboardShortcuts && !string.IsNullOrEmpty(skillsKeyboardShortcut);
                            float skillLabelHeight = textPaint.FontSpacing * (showSkillsShortcut ? 1.0f + GHConstants.KeyboardShortcutRelativeFontSize : 1.0f);
                            SKRect skillHitRect = new SKRect(skillDest.Left, skillDest.Top, skillDest.Right, skillDest.Bottom + skillLabelHeight);
                            skillRect = skillHitRect;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && skillHitRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(GHApp._skillBitmap, skillDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (skillDest.Left + skillDest.Right) / 2;
                            float text_y = skillDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, "Skills", text_x, text_y, SKTextAlign.Center);
                            lastdrawnrecty = skillDest.Bottom + textPaint.FontSpacing;
                            if (showSkillsShortcut)
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = btnBaseFontSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, skillsKeyboardShortcut, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.Color = SKColors.White;
                                lastdrawnrecty += textPaint.FontSpacing;
                                textPaint.TextSize = btnBaseFontSize;
                            }
                        }
                    }

                    AddToBoundingRect(ref leftButtonsDeadZoneRect, healthRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, manaRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, skillRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, poleRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, prevWepRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, monsterRect);
                    AddToBoundingRect(ref leftButtonsDeadZoneRect, effectsRect);
                    InflateNonEmptyRect(ref leftButtonsDeadZoneRect, GHConstants.MapUIButtonDeadZoneMargin * inverse_canvas_scale);

                    /* Context Menu */
                    //lock(_contextMenuDataLock)
                    {
                        float startBottom = canvasheight - (float)usedButtonRowStackHeight * inverse_canvas_scale - GHConstants.ContextButtonBottomStartMargin;
                        float textSize = GHConstants.ContextButtonBaseFontSize * orbbordersize / 50.0f;
                        float textRowsSize = textSize * (showKeyboardShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1.0f);
                        float internalPadding = (float)GHConstants.ContextButtonSpacing * inverse_canvas_scale;
                        float startTop = startBottom + internalPadding;
                        float horizontalPadding = 2f * inverse_canvas_scale;
                        float startLeft = canvaswidth - orbbordersize - horizontalPadding;
                        float topLimit = (float)(stdCmdLayoutHeight + stdCmdLayoutMargin.Top) * inverse_canvas_scale;
                        /* Columns within the area of hidden stone buttons rise to its top; pets can fill the rows left of it */
                        float stoneAreaTop = (float)stdCmdLayoutMargin.Top * inverse_canvas_scale;
                        float stoneAreaLeft = (float)stoneButtonGridX * inverse_canvas_scale;
                        if (!cornerModel.IsEmpty)
                        {
                            /* The columns move in from the rounded corners over the span they can fill */
                            float contextLeftShift, contextRightShift;
                            GetCornerShiftForBandPx(cornerModel, inverse_canvas_scale, Math.Min(stoneButtonsHidden ? stoneAreaTop : topLimit, startBottom), startBottom, horizontalPadding, canvasheight,
                                out contextLeftShift, out contextRightShift);
                            startLeft -= contextRightShift;
                        }
                        float columnTopLimit = stoneButtonsHidden && startLeft >= stoneAreaLeft ? stoneAreaTop : topLimit;
                        bool isFirstCmb = true;
                        SKRect contextColumnRect = new SKRect();
                        int contextColumnButtons = 0;
                        int contextFirstColumnButtons = 0;
                        int cbIdx = -1;
                        foreach (ContextMenuButton cmb in _localContextMenuData) /* foreach, since _contextMenuData may in theory be cleared concurrently in the same thread */
                        {
                            cbIdx++;
                            SKRect usedRect = new SKRect();
                            startTop -= (orbbordersize + internalPadding + textRowsSize);
                            if (startTop < columnTopLimit && !isFirstCmb)
                            {
                                startTop = startBottom - orbbordersize - textRowsSize;
                                startLeft -= (internalPadding + orbbordersize);
                                columnTopLimit = stoneButtonsHidden && startLeft >= stoneAreaLeft ? stoneAreaTop : topLimit;

                                /* Every column before the last one is full */
                                if (contextFirstColumnButtons == 0)
                                    contextFirstColumnButtons = contextColumnButtons;
                                AddToBoundingRect(ref contextFullColumnsDeadZoneRect, contextColumnRect);
                                contextColumnRect = new SKRect();
                                contextColumnButtons = 0;
                            }
                            else
                            {
                                isFirstCmb = false;
                            }
                            if(cbIdx < _localContextMenuRects.Count)
                                _localContextMenuRects[cbIdx] = usedRect = new SKRect(startLeft, startTop, startLeft + orbbordersize, startTop + orbbordersize + textRowsSize);
                            AddToBoundingRect(ref contextColumnRect, usedRect);
                            contextColumnButtons++;
                            SKRect imgDest = new SKRect(startLeft, startTop, startLeft + orbbordersize, startTop + orbbordersize);
                            textPaint.Color = SKColors.White;
                            textPaint.Typeface = GHApp.LatoRegular;
                            textPaint.TextSize = textSize;
                            {
                                SKPaint btnPaint = _mapUiPaint;
                                ResetPaint(btnPaint);
                                if (_localIsPointerHovering && usedRect.Contains(_localPointerHoverLocation))
                                {
                                    btnPaint.ColorFilter = UIUtils.HighlightColorFilter;
                                }
                                canvas.DrawImage(cmb.Bitmap, imgDest
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , btnPaint);
                            }
                            float text_x = (imgDest.Left + imgDest.Right) / 2;
                            float text_y = imgDest.Bottom - textPaint.FontMetrics.Ascent;
                            textPaint.DrawTextOnCanvas(canvas, cmb.LblText, text_x, text_y, SKTextAlign.Center);
                            if (showKeyboardShortcuts && !string.IsNullOrEmpty(cmb.ShortcutText))
                            {
                                textPaint.Color = SKColors.Gray;
                                textPaint.TextSize = textSize * GHConstants.KeyboardShortcutRelativeFontSize;
                                textPaint.DrawTextOnCanvas(canvas, cmb.ShortcutText, text_x, text_y + textPaint.FontSpacing, SKTextAlign.Center);
                                textPaint.TextSize = textSize;
                                textPaint.Color = SKColors.White;
                            }
                        }

                        /* A single column counts as full */
                        if (contextFirstColumnButtons == 0 || contextColumnButtons >= contextFirstColumnButtons)
                            AddToBoundingRect(ref contextFullColumnsDeadZoneRect, contextColumnRect);
                        else
                            contextPartialColumnDeadZoneRect = contextColumnRect;
                        InflateNonEmptyRect(ref contextFullColumnsDeadZoneRect, GHConstants.MapUIButtonDeadZoneMargin * inverse_canvas_scale);
                        InflateNonEmptyRect(ref contextPartialColumnDeadZoneRect, GHConstants.MapUIButtonDeadZoneMargin * inverse_canvas_scale);
                    }
                    
                    //if(!statusBarRectDrawn)
                    //    statusBarRect = new SKRect();
                    //if (!healthRectDrawn)
                    //    healthRect = new SKRect();
                    //if (!manaRectDrawn)
                    //    manaRect = new SKRect();
                    //if (!skillRectDrawn)
                    //    skillRect = new SKRect();
                    //if (!prevWepRectDrawn)
                    //    prevWepRect = new SKRect();

                    /* Number Pad and Direction Arrows */
                    _localCanvasButtonRect.Right = canvaswidth * (float)(0.8);
                    _localCanvasButtonRect.Left = canvaswidth * (float)(0.2);
                }

                if (showDirections && GamepadDirectionRadialShown)
                {
                    /* The direction radial replaces the arrows */
                }
                else if (showDirections || (mapWalkMode && walkArrows))
                {
                    SKRect targetrect;
                    float buttonsize = showDirections ? GHConstants.ArrowButtonSize : GHConstants.MoveArrowButtonSize;
                    SKColor oldcolor = textPaint.Color;
                    textPaint.Color = showDirections ? textPaint.Color.WithAlpha(170) : textPaint.Color.WithAlpha(85);

                    for (int i = 0; i < 9; i++)
                    {
                        //lock (_canvasButtonLock)
                        {
                            switch (i)
                            {
                                case 0:
                                    tx = _localCanvasButtonRect.Left;
                                    ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height / 2 - _localCanvasButtonRect.Height * (buttonsize / 2);
                                    break;
                                case 1:
                                    tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width / 2 - _localCanvasButtonRect.Width * (buttonsize / 2);
                                    ty = _localCanvasButtonRect.Top;
                                    break;
                                case 2:
                                    tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width - _localCanvasButtonRect.Width * buttonsize;
                                    ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height / 2 - _localCanvasButtonRect.Height * (buttonsize / 2);
                                    break;
                                case 3:
                                    tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width / 2 - _localCanvasButtonRect.Width * (buttonsize / 2);
                                    ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height - _localCanvasButtonRect.Height * buttonsize;
                                    break;
                                case 4:
                                    tx = _localCanvasButtonRect.Left;
                                    ty = _localCanvasButtonRect.Top;
                                    break;
                                case 5:
                                    continue;
                                case 6:
                                    tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (1.0f - buttonsize);
                                    ty = _localCanvasButtonRect.Top;
                                    break;
                                case 7:
                                    tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (1.0f - buttonsize);
                                    ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize);
                                    break;
                                case 8:
                                    tx = _localCanvasButtonRect.Left;
                                    ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize);
                                    break;
                                default:
                                    continue;
                            }

                            float px = Math.Max(0, _localCanvasButtonRect.Width - _localCanvasButtonRect.Height) * buttonsize / 2;
                            float py = Math.Max(0, _localCanvasButtonRect.Height - _localCanvasButtonRect.Width) * buttonsize / 2;
                            float truesize = Math.Min(_localCanvasButtonRect.Width, _localCanvasButtonRect.Height) * buttonsize;
                            targetrect = new SKRect(tx + px, ty + py, tx + px + truesize, ty + py + truesize);
                        }
                        canvas.DrawImage(GHApp._arrowBitmap[i], targetrect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , textPaint.Paint);
                    }
                    textPaint.Color = oldcolor;
                }
                else if (showNumberPad)
                {
                    for (int j = 0; j <= 2; j++)
                    {
                        float buttonsize = GHConstants.NumberButtonSize;
                        float offset = 0;
                        SKColor oldcolor = textPaint.Color;
                        SKMaskFilter oldfilter = textPaint.MaskFilter;
                        textPaint.Typeface = GHApp.DiabloTypeface;
                        textPaint.TextSize = 225;
                        if (j == 0)
                        {
                            textPaint.Color = SKColors.Black.WithAlpha(oldcolor.Alpha);
                            textPaint.MaskFilter = _blur;
                            offset = textPaint.TextSize / 15;
                            textPaint.Style = SKPaintStyle.Fill;
                        }
                        else if (j == 1)
                        {
                            textPaint.Color = new SKColor(255, 255, 0xD7, 255);
                            textPaint.Style = SKPaintStyle.Fill;
                        }
                        else
                        {
                            textPaint.Color = new SKColor(80, 80, 50, 255);
                            textPaint.Style = SKPaintStyle.Stroke;
                            textPaint.StrokeWidth = textPaint.TextSize / 20;
                        }
                        float avgwidth = textPaint.MeasureText("A");
                        for (int i = 0; i <= 9; i++)
                        {
                            //lock (_canvasButtonLock)
                            {
                                switch (i)
                                {
                                    case 0:
                                        str = "4";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height / 2 + textPaint.FontMetrics.Descent;
                                        break;
                                    case 1:
                                        str = "8";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width / 2 - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 2:
                                        str = "6";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (1.0f - buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height / 2 + textPaint.FontMetrics.Descent;
                                        break;
                                    case 3:
                                        str = "2";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width / 2 - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 4:
                                        str = "7";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 5:
                                        str = "5";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width / 2 - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height / 2 + textPaint.FontMetrics.Descent;
                                        break;
                                    case 6:
                                        str = "9";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (1.0f - buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 7:
                                        str = "3";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (1.0f - buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 8:
                                        str = "1";
                                        tx = _localCanvasButtonRect.Left + _localCanvasButtonRect.Width * (buttonsize / 2) - avgwidth / 2;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        break;
                                    case 9:
                                        str = "0";
                                        tx = 0 + _localCanvasButtonRect.Left / 2 - avgwidth / 2;
                                        //ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        ty = _localCanvasButtonRect.Top + _localCanvasButtonRect.Height * (1.0f - buttonsize / 2) + textPaint.FontMetrics.Descent;
                                        textPaint.TextSize = Math.Max(10.0f, textPaint.TextSize * Math.Min(1.0f, _localCanvasButtonRect.Left / Math.Max(0.01f, _localCanvasButtonRect.Width * buttonsize)));
                                        break;
                                }
                            }
                            textPaint.DrawTextOnCanvas(canvas, str, tx + offset, ty + offset);
                        }
                        textPaint.Color = oldcolor;
                        textPaint.MaskFilter = oldfilter;
                    }
                    textPaint.Style = SKPaintStyle.Fill;
                }

                //youRectDrawn = false;
                /* Status Screen */
                if (ShowExtendedStatusBar)
                {
                    DrawExtendedStatusBar(canvas, textPaint, canvaswidth, canvasheight, inverse_canvas_scale, statusBarSkiaHeight, canvasViewWidth, canvasViewHeight, stdButtonWidth, stdButtonHeight, usedButtonRowStackHeight, usingGL, fixRects, fixFiltering, ref youRect);
                }

                if (screenLogging)
                {
                    if (Interlocked.CompareExchange(ref _publishDashboardStats, 0, 1) != 0)
                    {
                        CacheUsageInfo gpuCacheUsage = GetPrimaryCanvasResourceCacheUsage();
                        GHDebugDashboard.PublishDrawStats(
                            _lastDrawCommandCount, _lastSheetSwitchCount,
                            _savedRects?.Count ?? 0, _savedAutoDrawBitmaps?.Count ?? 0,
                            _localCompositeColorFiltersFallback?.Count ?? 0,
                            _mapTextPaint, _menuTextPaint, _dashboardTextPaint,
                            gpuCacheUsage.MaxResourceBytes, GHApp.CurrentGPUCacheSize);
                    }

                    /* Cache prune diagnostics — one line per cache, at most once per draw.
                       A prune is an event, so it stays a log line; the dashboard carries
                       only the standing cache sizes. */
                    if (_localDarkeningFilterCachePruned)
                        GHApp.MaybeWriteScreenLog(screenLogging, "Darkening color filter cache pruned (" + GHConstants.MaxColorFilterCacheSize + " entries)");
                    if (_localCompositeFilterCachePruned)
                        GHApp.MaybeWriteScreenLog(screenLogging, "Composite color filter cache pruned (" + GHConstants.MaxColorFilterCacheSize + " entries)");
                }

                if (screenLogging && !GHDebugDashboard.Suppressed)
                {
                    bool panelCollapsed = DebugDashboardCollapsed;
                    float dashLeft = debugDashboardAnchor.IsEmpty
                        ? 5.0f + (float)(stdRefButtonWidth * inverse_canvas_scale) + GHConstants.DebugDashboardLeftMargin
                        : debugDashboardAnchor.Left;
                    float dashTop = debugDashboardAnchor.IsEmpty
                        ? statusBarRect.Bottom + GHConstants.DebugDashboardTopMargin
                        : debugDashboardAnchor.Top;

                    SKRect dashMenuButtonRect = GetThreadSafeViewScreenRect(GameMenuButton);
                    SKRect dashCanvasRect = GetThreadSafeViewScreenRect(MainCanvasView);
                    float dashMaxRight = dashMenuButtonRect.Left - dashCanvasRect.Left;
                    float dashMaxBottom = Math.Min(herewindowtop, messagewindowtop);

                    /* Its own paint, so a flush of the panel's short-lived value strings
                       cannot discard the map's cached blobs */
                    _debugDashboard.SetCollapsed(panelCollapsed, DebugDashboardLogCollapsed);
                    _debugDashboard.TryRefresh(!panelCollapsed,
                        _localMainScreenDebugLogs, GHConstants.DebugDashboardLogLines);
                    _debugDashboard.Draw(canvas, _dashboardTextPaint, dashLeft, dashTop, dashMaxRight, dashMaxBottom,
                        inverse_canvas_scale * customScale);

                    dashboardPanelToggleRect = _debugDashboard.PanelToggleRect;
                    dashboardLogToggleRect = _debugDashboard.LogToggleRect;
                }

#if WINDOWS || GNH_AVALONIA
                GameCursorType newCursor = GameCursorType.Normal;
                bool doChangeCursor = false;
                //lock (_canvasPointerLock)
                {
                    GameCursorType usedCursor = _localIsPointerHovering && (statusBarRect.Contains(_localPointerHoverLocation) || youRect.Contains(_localPointerHoverLocation) || healthRect.Contains(_localPointerHoverLocation) || manaRect.Contains(_localPointerHoverLocation) || dashboardPanelToggleRect.Contains(_localPointerHoverLocation) || dashboardLogToggleRect.Contains(_localPointerHoverLocation)) ? GameCursorType.Info : GameCursorType.Normal;
                    if (usedCursor != _localCurrentCursorType)
                    {
                        doChangeCursor = true;
                        _localCurrentCursorType = newCursor = usedCursor;
                    }
                }
                if (doChangeCursor)
                    UIUtils.ChangeElementCursor(RootGrid, newCursor);
#endif
            }

            if (clearTextCaches && curGame != null)
                curGame.BlobCacheCleared = true;

            lockTaken = false;
            //lock (_uiPetRectLock)
            try
            {
                Monitor.TryEnter(_uiPetRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiPetData.Clear();
                    _uiPetData.AddRange(_localPetData);
                    _uiPetRects.Clear();
                    _uiPetRects.AddRange(_localPetRects);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiPetRectLock);
            }
            lockTaken = false;

            //lock (_uiContextMenuRectLock)
            try
            {
                Monitor.TryEnter(_uiContextMenuRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiContextMenuData.Clear();
                    _uiContextMenuData.AddRange(_localContextMenuData);
                    _uiContextMenuRects.Clear();
                    _uiContextMenuRects.AddRange(_localContextMenuRects);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiContextMenuRectLock);
            }
            lockTaken = false;

            //lock (_canvasButtonLock)
            try
            {
                Monitor.TryEnter(_canvasButtonLock, ref lockTaken);
                if (lockTaken)
                {
                    _canvasButtonRect = _localCanvasButtonRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_canvasButtonLock);
            }
            lockTaken = false;

            //lock (_statusOffsetLock)
            try
            {
                Monitor.TryEnter(_statusOffsetLock, ref lockTaken);
                if (lockTaken)
                {
                    _statusClipBottom = _localStatusClipBottom;
                    _statusLargestBottom = _localStatusLargestBottom;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_statusOffsetLock);
            }
            lockTaken = false;

            //lock (_uiRectLock)
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiStatusBarRect = statusBarRect;
                    _uiHealthRect = healthRect;
                    _uiManaRect = manaRect;
                    _uiSkillRect = skillRect;
                    _uiPoleRect = poleRect;
                    _uiPrevWepRect = prevWepRect;
                    _uiMonsterRect = monsterRect;
                    _uiEffectsRect = effectsRect;
                    _uiYouRect = youRect;
                    _uiDashboardPanelToggleRect = dashboardPanelToggleRect;
                    _uiDashboardLogToggleRect = dashboardLogToggleRect;
                    _uiLeftButtonsDeadZoneRect = leftButtonsDeadZoneRect;
                    _uiContextFullColumnsDeadZoneRect = contextFullColumnsDeadZoneRect;
                    _uiContextPartialColumnDeadZoneRect = contextPartialColumnDeadZoneRect;
                    _uiMapCursorX = _localMapCursorX;
                    _uiMapCursorY = _localMapCursorY;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }
            lockTaken = false;

            if (GHApp.IsFrameMarkerOn && GHFrameTimeline.IsEnabled && !GHFrameMarker.Suppressed)
                GHFrameMarker.Draw(canvas, canvaswidth, canvasheight, GHFrameTimeline.CurrentPaintFrameId, maincountervalue,
                    UIUtils.GetMainCanvasAnimationFrequency(mapRefreshRate), GHApp.DisplayDensity);
            if (GHDiagnosticCountdown.IsActive)
                GHDiagnosticCountdown.Draw(canvas, canvaswidth, canvasheight, GHApp.DisplayDensity);
#if DEBUG
            DrawDebugCornerOutline(canvas, Volatile.Read(ref _detectedCornerModel), inverse_canvas_scale, canvaswidth, canvasheight);
#endif

#if MAP_PROFILING
            if ((_totalFrames % 120) == 0)
                Debug.WriteLine("Frames: " + _totalFrames + ", bmp: " + _profilingStopwatchBmp.ElapsedTicks / _totalFrames + ", text: " + _profilingStopwatchText.ElapsedTicks / _totalFrames + ", rect: " + _profilingStopwatchRect.ElapsedTicks / _totalFrames);
#endif
        }
    }
}
