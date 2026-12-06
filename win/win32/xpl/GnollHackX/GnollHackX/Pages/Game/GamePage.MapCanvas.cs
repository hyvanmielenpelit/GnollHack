using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;
using SkiaSharp.Views.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* The main canvas: its PaintSurface handler and rendering, map modes and offsets, clipping and zoom, layer
       draw order, floating texts and effects, and touch, mouse and hover input on the map. */
    public partial class GamePage
    {
        private readonly object _canvasButtonLock = new object();
        private SKRect _canvasButtonRect = new SKRect(0, 0, 0, 0);

        //private readonly object _skillRectLock = new object();
        //private SKRect _skillRect = new SKRect();
        //public SKRect SkillRect { get { lock (_skillRectLock) { return _skillRect; } } set { lock (_skillRectLock) { _skillRect = value; } } }

        //private readonly object _prevWepRectLock = new object();
        //private SKRect _prevWepRect = new SKRect();
        //public SKRect PrevWepRect { get { lock (_prevWepRectLock) { return _prevWepRect; } } set { lock (_prevWepRectLock) { _prevWepRect = value; } } }

        //private readonly object _healthRectLock = new object();
        //private SKRect _healthRect = new SKRect();
        //public SKRect HealthRect { get { lock (_healthRectLock) { return _healthRect; } } set { lock (_healthRectLock) { _healthRect = value; } } }

        //private readonly object _manaRectLock = new object();
        //private SKRect _manaRect = new SKRect();
        //public SKRect ManaRect { get { lock (_manaRectLock) { return _manaRect; } } set { lock (_manaRectLock) { _manaRect = value; } } }

        //private readonly object _statusBarRectLock = new object();
        //private SKRect _statusBarRect = new SKRect();
        //public SKRect StatusBarRect { get { lock (_statusBarRectLock) { return _statusBarRect; } } set { lock (_statusBarRectLock) { _statusBarRect = value; } } }
        //private readonly object _youRectLock = new object();
        //private SKRect _youRect = new SKRect();
        //public SKRect YouRect { get { lock (_youRectLock) { return _youRect; } } set { lock (_youRectLock) { _youRect = value; } } }

        private float _originMapOffsetWithNewClipX;
        private float _originMapOffsetWithNewClipY;
        private bool _targetClipOn;
        private long _targetClipStartCounterValue;
        private double _targetClipPanTime;

        private int _clipX;
        private int _clipY;
        private readonly object _clipLock = new object();

        private int _mapNoClipMode = 0;
        public bool MapNoClipMode { get { return Interlocked.CompareExchange(ref _mapNoClipMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapNoClipMode, value ? 1 : 0); } }

        private int _mapLookMode = 0;
        public bool MapLookMode { get { return Interlocked.CompareExchange(ref _mapLookMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapLookMode, value ? 1 : 0); } }

        private bool _savedMapTravelMode = false;
        private bool _savedMapTravelModeOnLevel = false;
        private int _mapTravelMode = 0;
        public bool MapTravelMode { get { return Interlocked.CompareExchange(ref _mapTravelMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapTravelMode, value ? 1 : 0); } }
        public bool MapWalkMode { get { return (!MapTravelMode && !MapLookMode); } }
        private int _mapIgnoreMode = 0;
        public bool MapIgnoreMode { get { return Interlocked.CompareExchange(ref _mapIgnoreMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapIgnoreMode, value ? 1 : 0); } }
        private int _mapAutoDig = 0;
        public bool MapAutoDig { get { return Interlocked.CompareExchange(ref _mapAutoDig, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapAutoDig, value ? 1 : 0); } }

        private int _mapMiniMode = 0;
        public bool ZoomMiniMode { get { return Interlocked.CompareExchange(ref _mapMiniMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapMiniMode, value ? 1 : 0); } }

        private int _mapAlternateMode = 0;
        public bool ZoomAlternateMode { get { return Interlocked.CompareExchange(ref _mapAlternateMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapAlternateMode, value ? 1 : 0); } }

        private float _defaultMapFontSize = GHConstants.MapFontDefaultSize;
        private float _mapFontSize = GHConstants.MapFontDefaultSize;
        private float _mapFontAlternateSize = GHConstants.MapFontDefaultSize * GHConstants.MapFontRelativeAlternateSize;
        private float _mapFontMiniRelativeSize = 1.0f;
        private int _mapFontShowPercentageDecimal = 0;

        public float DefaultMapFontSize 
        { 
            get 
            { 
                float res = Interlocked.CompareExchange(ref _defaultMapFontSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            } 
            set { Interlocked.Exchange(ref _defaultMapFontSize, value); } }
        public float MapFontSize 
        {
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontSize, value); } 
        }
        public float MapFontAlternateSize 
        {
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontAlternateSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontAlternateSize, value); } 
        }
        public float MapFontMiniRelativeSize 
        {            
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontMiniRelativeSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontMiniRelativeSize, value); } 
        }
        public bool MapFontShowPercentageDecimal { get { return Interlocked.CompareExchange(ref _mapFontShowPercentageDecimal, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapFontShowPercentageDecimal, value ? 1 : 0); } }

        private readonly object _tileSizeLock = new object();
        private float _usedTileWidth;
        private float _usedTileHeight;
        private float _mapWidth;
        private float _mapHeight;
        /* Tile size and font ascent per unit of map font size, from the last paint; 0 until the first paint */
        private float _tileWidthPerFontSize;
        private float _tileHeightPerFontSize;
        private float _mapFontAscentPerFontSize;

        private float _mapFontAscent = 0.0f;
        private float UsedMapFontAscent { get { return Interlocked.CompareExchange(ref _mapFontAscent, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _mapFontAscent, value); } }
        public SKImage[] TileMap { get { return GHApp._tileMap; } }

        public readonly object _floatingTextLock = new object();
        public readonly List<GHFloatingText> _floatingTexts = new List<GHFloatingText>();
        public readonly object _screenTextLock = new object();
        public GHScreenText _screenText = null;
        public readonly object _conditionTextLock = new object();
        public readonly List<GHConditionText> _conditionTexts = new List<GHConditionText>();
        public readonly object _screenFilterLock = new object();
        public readonly List<GHScreenFilter> _screenFilters = new List<GHScreenFilter>();
        public readonly object _guiEffectLock = new object();
        public readonly List<GHGUIEffect> _guiEffects = new List<GHGUIEffect>();

        /* Preferences may hold a value from a corrupt or hand-edited store, which the
           matching saves never produce */
        private static float ClampLoadedFontSize(float storedSize, float defaultSize, float minSize, float maxSize)
        {
            if (float.IsNaN(storedSize))
                return defaultSize;
            if (storedSize > maxSize)
                return maxSize;
            if (storedSize < minSize)
                return minSize;
            return storedSize;
        }

        private float GetDefaultMapFontSize()
        {
            float c_numerator = 1.0f;
            float c_denominator = 1.0f;
            var mainDisplayInfo = DeviceDisplay.MainDisplayInfo;
            float density = (float)mainDisplayInfo.Density;
#if GNH_MAUI
            DeviceIdiom ti = DeviceInfo.Idiom;
            if (ti == DeviceIdiom.Tablet || ti == DeviceIdiom.Phone)
            {
                c_numerator = 2.0f;
                c_denominator = 3.0f;
            }
#else
            TargetIdiom ti = Device.Idiom;
            switch (ti)
            {
                case TargetIdiom.Tablet:
                case TargetIdiom.Phone:
                    c_numerator = 2.0f;
                    c_denominator = 3.0f;
                    break;
                default:
                    break;
            }
#endif
            return GHConstants.MapFontDefaultSize * (density * c_numerator) / c_denominator;
        }

        public void UpdateMainCanvas(int refreshRateStyle)
        {
            FrameTimeProfiler.StampUpdate();
            if (GHFrameTimeline.IsEnabled)
            {
                GHGame timelineGame = GHApp.CurrentGHGame;
                if (timelineGame != null)
                    GHFrameTimeline.StampUpdate(timelineGame.MainCounterValue, timelineGame.GeneralAnimationCounter);
            }
            bool resizing = IsResizing;
            if (resizing)
            {
                GHApp.MaybeWriteScreenLog("UpdateMainCanvas: Resizing");
                GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.Resizing);
            }
            else if (!RefreshScreen)
            {
                GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.RefreshOff);
            }
            if (RefreshScreen && !resizing)
            {
                if (!MainCanvasView.ThreadSafeIsVisible)
                {
                    GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.NotVisible);
                }
                else
                {
                    if (ForceAllMessages)
                    {
                        float timePassed = 0;
                        if (!_mapUpdateStopWatch.IsRunning)
                        {
                            timePassed = 1.0f / UIUtils.GetMainCanvasAnimationFrequency(refreshRateStyle);
                            _mapUpdateStopWatch.Restart();
                        }
                        else
                        {
                            _mapUpdateStopWatch.Stop();
                            timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                            _mapUpdateStopWatch.Restart();
                        }

                        //float canvasheight = MainCanvasView.ThreadSafeCanvasSize.Height;
                        float canvasheight;
                        lock (_savedCanvasLock)
                        {
                            canvasheight = _savedCanvasHeight;
                        }
                        if (canvasheight <= 0)
                        {
                            GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.NoCanvasSize);
                            return;
                        }

                        lock (_messageScrollLock)
                        {
                            if (_messageScrollSpeedOn)
                            {
                                float speed = _messageScrollSpeed; /* pixels per second */
                                float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                int sgn = Math.Sign(_messageScrollSpeed);
                                float delta = speed * timePassed; /* pixels */
                                _messageScrollOffset += delta;
                                if (_messageScrollOffset < topScrollLimit && _messageScrollOffset - delta > topScrollLimit)
                                {
                                    _messageScrollOffset = topScrollLimit;
                                    _messageScrollSpeed = 0;
                                    _messageScrollSpeedOn = false;
                                }
                                else if (_messageScrollOffset > 0 && _messageScrollOffset - delta < 0)
                                {
                                    _messageScrollOffset = 0;
                                    _messageScrollSpeed = 0;
                                    _messageScrollSpeedOn = false;
                                }
                                else if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                {
                                    float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                                    float deceleration2 = Math.Abs(_messageScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                                    float deceleration_per_second = deceleration1 + deceleration2;
                                    float distance_from_edge = _messageScrollOffset > topScrollLimit ? _messageScrollOffset - topScrollLimit : _messageScrollOffset - 0;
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
                                    if (_messageScrollOffset > topScrollLimit ? _messageScrollSpeed <= 0 : _messageScrollSpeed >= 0)
                                    {
                                        float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                        _messageScrollSpeed += (-1.0f * deceleration3) * timePassed;
                                        if (target_factor < 1.0f)
                                        {
                                            _messageScrollSpeed = _messageScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                        }
                                    }
                                    else
                                        _messageScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * timePassed;
                                }
                                else
                                {
                                    //if (_messageScrollSpeedReleaseStamp != null)
                                    {
                                        long millisecs_elapsed = (DateTime.Now.Ticks - _messageScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                        {
                                            float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                            float deceleration2 = Math.Abs(_messageScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                            float deceleration_per_second = deceleration1 + deceleration2;
                                            _messageScrollSpeed += -1.0f * (float)sgn * (deceleration_per_second * timePassed);
                                            if (sgn == 0 || (sgn > 0 && _messageScrollSpeed < 0) || (sgn < 0 && _messageScrollSpeed > 0))
                                                _messageScrollSpeed = 0;
                                        }
                                    }
                                }
                                InterlockedMessageScrollOffset = _messageScrollOffset;
                            }
                        }
                    }
                    /* Callers run on the UI thread: the platform render loop and the animation counter */
                    GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.Invalidated);
                    MainCanvasView.InvalidateSurface();
                }
            }
        }

        private void StartMainCanvasAnimation(bool settingToggled = false)
        {
            if (!settingToggled && GHApp.UsePlatformRenderLoop)
                return;
            uint mainAnimationLength = GHConstants.MainCanvasAnimationTime / UIUtils.GetMainCanvasAnimationInterval(MapRefreshRate);
            Animation canvasAnimation = new Animation(v => MainCanvasView.GeneralAnimationCounter = (long)v, 1, mainAnimationLength);
            canvasAnimation.Commit(MainCanvasView, "GeneralAnimationCounter", length: GHConstants.MainCanvasAnimationTime,
                rate: UIUtils.GetMainCanvasAnimationInterval(MapRefreshRate), repeat: () => true /* MainGrid.IsVisible */);
            _mapUpdateStopWatch.Restart();
        }

        private void StopMainCanvasAnimation(bool settingToggled = false)
        {
            if (!settingToggled && GHApp.UsePlatformRenderLoop)
                return;
            if (MainCanvasView.AnimationIsRunning("GeneralAnimationCounter"))
                MainCanvasView.AbortAnimation("GeneralAnimationCounter");
            if (_mapUpdateStopWatch.IsRunning)
                _mapUpdateStopWatch.Stop();
        }

        public void DisplayFloatingText(DisplayFloatingTextData data)
        {
            lock (_floatingTextLock)
            {
                bool foundanother = false;
                long highestcounter = 0;
                SKPoint speedvector = new SKPoint(0, -1);
                foreach (GHFloatingText fl in _floatingTexts)
                {
                    if (fl.X == data.x && fl.Y == data.y)
                    {
                        foundanother = true;
                        if (fl.CreatedAt > highestcounter)
                        {
                            highestcounter = fl.CreatedAt;
                            speedvector = fl.GetVelocity(highestcounter);
                        }
                    }
                }

                long counter = 0;
                //lock (AnimationTimerLock)
                //{
                //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                //}
                //lock (_mainCounterLock)
                {
                    counter = GHApp.CurrentGHGame?.MainCounterValue ?? 0; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
                }

                if (foundanother)
                {
                    float YSpeed = Math.Abs(speedvector.Y);
                    float secs = 0.5f / YSpeed;
                    long ticks = (long)(secs * UIUtils.GetMainCanvasAnimationFrequency(MapRefreshRate));
                    if (counter - highestcounter >= -ticks * 10 && counter - highestcounter < ticks)
                    {
                        counter += ticks - (counter - highestcounter);
                    }
                }

                _floatingTexts.Add(new GHFloatingText(data, counter, this));
            }
        }

        public void DisplayScreenText(DisplayScreenTextData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long countervalue;
            //lock (AnimationTimerLock)
            //{
            //    countervalue = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                countervalue = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }
            lock (_screenTextLock)
            {
                _screenText = new GHScreenText(data, countervalue, this);
            }

            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.DisplayScreenText));
        }

        public void DisplayConditionText(DisplayConditionTextData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_conditionTextLock)
            {
                long highestcounter = 0;
                foreach (GHConditionText fl in _conditionTexts)
                {
                    long finishcount = fl.GetFinishCounterValue();
                    if (finishcount > highestcounter)
                    {
                        highestcounter = finishcount;
                    }
                }

                if (highestcounter > 0 && highestcounter > counter)
                {
                    counter = highestcounter;
                }

                _conditionTexts.Add(new GHConditionText(data, counter, this));
            }
        }

        public void DisplayScreenFilter(DisplayScreenFilterData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_screenFilterLock)
            {
                long highestcounter = 0;
                foreach (GHScreenFilter fl in _screenFilters)
                {
                    long finishcount = fl.GetFinishCounterValue();
                    if (finishcount > highestcounter)
                    {
                        highestcounter = finishcount;
                    }
                }

                if (highestcounter > 0 && highestcounter > counter)
                {
                    counter = highestcounter;
                }

                _screenFilters.Add(new GHScreenFilter(data, counter, this));
            }
        }

        public void DisplayGUIEffect(DisplayGUIEffectData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_guiEffectLock)
            {
                foreach (GHGUIEffect eff in _guiEffects)
                {
                    if (eff.X == data.x && eff.Y == data.y)
                    {
                        _guiEffects.Remove(eff);
                        break;
                    }
                }

                _guiEffects.Add(new GHGUIEffect(data, counter, this));
            }
        }

        public struct layer_draw_order_definition
        {
            public int layer;
            public int enlargement_position;
            public bool darken;
        }

        private readonly object _drawOrderLock = new object();
        private List<layer_draw_order_definition> _draw_order = new List<layer_draw_order_definition>();

        private void SetLayerDrawOrder()
        {
            lock (_drawOrderLock)
            {
                _draw_order.Clear();

                layer_draw_order_definition dodfloor = new layer_draw_order_definition();
                dodfloor.layer = (int)layer_types.LAYER_FLOOR;
                dodfloor.enlargement_position = -1;
                _draw_order.Add(dodfloor);

                layer_draw_order_definition dodcarpet = new layer_draw_order_definition();
                dodcarpet.layer = (int)layer_types.LAYER_CARPET;
                dodcarpet.enlargement_position = -1;
                _draw_order.Add(dodcarpet);

                for (int partition = 0; partition <= 1; partition++)
                {
                    int[] partition_start = { (int)layer_types.LAYER_CARPET + 1, (int)layer_types.LAYER_GENERAL_UI, (int)layer_types.MAX_LAYERS };
                    for (int enl_round = 0; enl_round <= 1; enl_round++)
                    {
                        for (int i = partition_start[partition]; i < partition_start[partition + 1]; i++)
                        {
                            for (int j = 0; j < 3; j++)
                            {
                                int[] pos0 = { 3, -1, 4 };
                                int[] pos1 = { 0, 1, 2 };
                                layer_draw_order_definition dod = new layer_draw_order_definition();
                                dod.layer = i;
                                dod.enlargement_position = enl_round == 0 ? pos0[j] : pos1[j];
                                if (i == partition_start[partition + 1] - 1 && dod.enlargement_position == -1)
                                    dod.darken = true;
                                _draw_order.Add(dod);
                            }
                        }
                    }
                }
                layer_draw_order_definition dodmax = new layer_draw_order_definition();
                dodmax.layer = (int)layer_types.MAX_LAYERS;
                dodmax.enlargement_position = -1;
                _draw_order.Add(dodmax);

                layer_draw_order_definition dodmax1 = new layer_draw_order_definition();
                dodmax1.layer = (int)layer_types.MAX_LAYERS + 1;
                dodmax1.enlargement_position = -1;
                _draw_order.Add(dodmax1);
            }
        }

        private bool _mainCanvasThreadChecked = false;
        /* Touched only on the main canvas's paint thread */
        private long _lastGpuCacheUsageSampleTimestamp = 0L;

        /* Content counters the current map paint drew; written and read on the paint thread */
        private long _paintedMainCounterValue = 0;
        private long _paintedGeneralCounterValue = 0;

        private void canvasView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isCanvasOnMainThread = MainThread.IsMainThread;
            if (!_mainCanvasThreadChecked && !isCanvasOnMainThread)
            {
                _mainCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("canvasView_PaintSurface not on main thread!");
            }

            /* The early returns record their outcome without taking over the frame of a paint
               that may still be in progress */
            if (MenuGrid.ThreadSafeIsVisible || TextGrid.ThreadSafeIsVisible || MoreCommandsGrid.ThreadSafeIsVisible || !IsGameOn)
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.OverlayVisible);
                return;
            }

            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0) /* Resources have been disposed */
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.CleanedUp);
                return;
            }

            if (IsMainCanvasDrawingAndSetTrue) /* In the case of some sort of reentrancy or new draw before previous is finished */
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.Reentrant);
                return;
            }

            long paintFrameId = 0;

            SKCanvas canvas = e.Surface.Canvas;
            /* Save count of the state the canvas is handed over in */
            int paintSaveCount = canvas.SaveCount;
            _paintedMainCounterValue = 0;
            _paintedGeneralCounterValue = 0;

            try
            {
                paintFrameId = GHFrameTimeline.BeginPaint(isCanvasOnMainThread);
                GHPresentFeedback.PaintBegin(paintFrameId);

                FrameTimeProfiler.StampPaintStart();

                PaintMainGamePage(sender, e, isCanvasOnMainThread);

                long gpuSampleNow = Stopwatch.GetTimestamp();
                if (gpuSampleNow - _lastGpuCacheUsageSampleTimestamp >= GHConstants.GpuCacheUsageSampleIntervalSeconds * Stopwatch.Frequency)
                {
                    _lastGpuCacheUsageSampleTimestamp = gpuSampleNow;
                    GHApp.CurrentGPUCacheUsage = MainCanvasView.ResourceCacheUsage;
                }

                if (Interlocked.Increment(ref _mainFPSCounterValue) == long.MaxValue)
                    Interlocked.Exchange(ref _mainFPSCounterValue, 0L);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                GHFrameTimeline.SetPaintOutcome(paintFrameId, GHPaintOutcome.Failed);
            }
            finally
            {
                /* The canvas is reused between frames, so a save left on the stack would carry
                   its clip and matrix over into the next one */
                if (canvas.SaveCount > paintSaveCount)
                {
                    Debug.WriteLine("canvasView_PaintSurface: unbalanced canvas save stack");
                    canvas.RestoreToCount(paintSaveCount);
                }

                GHFrameTimeline.StampDrawEnd(paintFrameId);
                GHPresentFeedback.FlushBegin(paintFrameId);

                /* Finally, flush */
                canvas.Flush();

                FrameTimeProfiler.StampPaintEnd();
                if (paintFrameId != 0)
                {
                    GHGame paintedGame = GHApp.CurrentGHGame;
                    GHFrameTimeline.EndPaint(paintFrameId, _paintedMainCounterValue, _paintedGeneralCounterValue,
                        paintedGame != null ? paintedGame.MapDataGeneration : 0);
                    GHPresentFeedback.PaintEnd(paintFrameId);
                }

                IsMainCanvasDrawing = false;
            }
        }

        public CanvasTypes GetActiveCanvas()
        {
            CanvasTypes canvasType;
            if (TextGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.TextCanvas;
            else if (MenuGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.MenuCanvas;
            else if (MoreCommandsGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.CommandCanvas;
            else
                canvasType = CanvasTypes.MainCanvas;

            return canvasType;
        }

        public void RenderCanvas()
        {
            RenderCanvasByCanvasType(GetActiveCanvas());
        }

        public void RenderCanvasByCanvasType(CanvasTypes canvasType)
        {
            int refreshRateStyle = MapRefreshRate;
            switch (canvasType)
            {
                case CanvasTypes.MainCanvas:
                    {
                        IncrementCounters(refreshRateStyle, true);
                        UpdateMainCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.CommandCanvas:
                    {
                        UpdateCommandCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.MenuCanvas:
                    {
                        IncrementCounters(refreshRateStyle, false);
                        UpdateMenuCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.TextCanvas:
                    {
                        IncrementCounters(refreshRateStyle, false);
                        UpdateTextCanvas(refreshRateStyle);
                        break;
                    }
                default:
                    break;
            }
        }

#if GNH_MAUI && GNH_AVALONIA
        /* Shows the active canvas's last frame again on a tick that skips rendering; true when a
           frame was asked for. The conditions are those of the matching Update*Canvas method. */
        public bool PresentCanvasByCanvasType(CanvasTypes canvasType)
        {
            switch (canvasType)
            {
                case CanvasTypes.MainCanvas:
                    /* PresentSurface checks the canvas's own visibility */
                    if (RefreshScreen && !IsResizing)
                        return MainCanvasView.PresentSurface();
                    break;
                case CanvasTypes.CommandCanvas:
                    if (MoreCommandsGrid.ThreadSafeIsVisible && !IsResizing)
                        return CommandCanvas.PresentSurface();
                    break;
                case CanvasTypes.MenuCanvas:
                    if (MenuRefresh && !IsResizing && MenuGrid.ThreadSafeIsVisible)
                        return MenuCanvas.PresentSurface();
                    break;
                case CanvasTypes.TextCanvas:
                    if (TextGrid.ThreadSafeIsVisible && !IsResizing)
                        return TextCanvas.PresentSurface();
                    break;
                default:
                    break;
            }
            return false;
        }
#endif

        private void GetMapOffsets(float canvaswidth, float canvasheight, float mapwidth, float mapheight, float width, float height, out float offsetX, out float offsetY, out float usedOffsetX, out float usedOffsetY)
        {
            offsetX = (canvaswidth - mapwidth) / 2;
            offsetY = (canvasheight - mapheight) / 2;
            lock (_mapOffsetLock)
            {
                usedOffsetX = _mapOffsetX;
                usedOffsetY = _mapOffsetY;
            }
            if (ZoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    usedOffsetX = _mapMiniOffsetX;
                    usedOffsetY = _mapMiniOffsetY;
                }
            }
            else
            {
                lock (_clipLock)
                {
                    if (_clipX > 0 && (mapwidth > canvaswidth || mapheight > canvasheight))
                    {
                        offsetX -= (_clipX - (GHConstants.MapCols - 1) / 2) * width;
                        offsetY -= (_clipY - GHConstants.MapRows / 2) * height;
                    }
                }
            }
        }

        private readonly object _savedCanvasLock = new object();
        private float _savedCanvasWidth = 0;
        private float _savedCanvasHeight = 0;

        private ConcurrentDictionary<long, TouchEntry> TouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private readonly object _mapOffsetLock = new object();
        public float _mapOffsetX = 0;
        public float _mapOffsetY = 0;
        public float _mapMiniOffsetX = 0;
        public float _mapMiniOffsetY = 0;
        private readonly object _statusOffsetLock = new object();
        public float _statusOffsetY = 0;
        public float _statusLargestBottom = 0;
        public float _statusClipBottom = 0;
        private bool _touchMoved = false;
        private bool _touchWithinSkillButton = false;
        private bool _touchWithinPoleButton = false;
        private bool _touchWithinPrevWepButton = false;
        private bool _touchWithinMonsterButton = false;
        private bool _touchWithinEffectsButton = false;
        private bool _touchWithinHealthOrb = false;
        private bool _touchWithinManaOrb = false;
        private bool _touchWithinStatusBar = false;
        private uint _touchWithinPet = 0;
        private bool _touchWithinYouButton = false;
        private int _touchWithinContextButton = 0;
        private bool _touchWithinButtonDeadZone = false;
        private bool _touchWithinDashboardToggle = false;
        private bool _touchWithinDashboardLogToggle = false;
        private object _savedSender = null;
        private SKTouchEventArgs _savedEventArgs = null;


        private float _interlockedMessageScrollOffset = 0;
        private float InterlockedMessageScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedMessageScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMessageScrollOffset, value); } }
        public float _interlockedMessageSmallestTop = 0;
        private float InterlockedMessageSmallestTop { get { return Interlocked.CompareExchange(ref _interlockedMessageSmallestTop, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMessageSmallestTop, value); } }
        private readonly object _messageScrollLock = new object();
        public float _messageScrollOffset = 0;
        private float _messageScrollSpeed = 0; /* pixels per second */
        private bool _messageScrollSpeedRecordOn = false;
        private DateTime _messageScrollSpeedStamp;
        List<TouchSpeedRecord> _messageScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _messageScrollSpeedOn = false;
        private DateTime _messageScrollSpeedReleaseStamp;


        private void canvasView_Touch(object sender, SKTouchEventArgs e)
        {
            canvasView_Touch_MainPage(sender, e);
        }

        private readonly object _uiRectLock = new object();
        private SKRect _uiStatusBarRect;
        private SKRect _uiHealthRect;
        private SKRect _uiManaRect;
        private SKRect _uiSkillRect;
        private SKRect _uiPoleRect;
        private SKRect _uiPrevWepRect;
        private SKRect _uiMonsterRect;
        private SKRect _uiEffectsRect;
        private SKRect _uiYouRect;
        private SKRect _uiDashboardPanelToggleRect;
        private SKRect _uiDashboardLogToggleRect;
        private SKRect _uiLeftButtonsDeadZoneRect;
        private SKRect _uiContextFullColumnsDeadZoneRect;
        private SKRect _uiContextPartialColumnDeadZoneRect;
        private int _uiMapCursorX = -1;
        private int _uiMapCursorY = -1;

        private SKRect _uiLocalStatusBarRect;
        private SKRect _uiLocalHealthRect;
        private SKRect _uiLocalManaRect;
        private SKRect _uiLocalSkillRect;
        private SKRect _uiLocalPoleRect;
        private SKRect _uiLocalPrevWepRect;
        private SKRect _uiLocalMonsterRect;
        private SKRect _uiLocalEffectsRect;
        private SKRect _uiLocalYouRect;
        private SKRect _uiLocalDashboardPanelToggleRect;
        private SKRect _uiLocalDashboardLogToggleRect;
        private SKRect _uiLocalLeftButtonsDeadZoneRect;
        private SKRect _uiLocalContextFullColumnsDeadZoneRect;
        private SKRect _uiLocalContextPartialColumnDeadZoneRect;
        private int _uiLocalMapCursorX = -1;
        private int _uiLocalMapCursorY = -1;

        /* UI thread: refreshes the _uiLocal* copies of the rectangles the paint thread publishes; keeps the previous copies when the lock is busy */
        private void CopyUIRectsToLocal()
        {
            bool lockTaken = false;
            //lock (_uiRectLock)
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiLocalStatusBarRect = _uiStatusBarRect;
                    _uiLocalHealthRect = _uiHealthRect;
                    _uiLocalManaRect = _uiManaRect;
                    _uiLocalSkillRect = _uiSkillRect;
                    _uiLocalPoleRect = _uiPoleRect;
                    _uiLocalPrevWepRect = _uiPrevWepRect;
                    _uiLocalMonsterRect = _uiMonsterRect;
                    _uiLocalEffectsRect = _uiEffectsRect;
                    _uiLocalYouRect = _uiYouRect;
                    _uiLocalDashboardPanelToggleRect = _uiDashboardPanelToggleRect;
                    _uiLocalDashboardLogToggleRect = _uiDashboardLogToggleRect;
                    _uiLocalLeftButtonsDeadZoneRect = _uiLeftButtonsDeadZoneRect;
                    _uiLocalContextFullColumnsDeadZoneRect = _uiContextFullColumnsDeadZoneRect;
                    _uiLocalContextPartialColumnDeadZoneRect = _uiContextPartialColumnDeadZoneRect;
                    _uiLocalMapCursorX = _uiMapCursorX;
                    _uiLocalMapCursorY = _uiMapCursorY;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }
        }

        private void canvasView_Touch_MainPage(object sender, SKTouchEventArgs e)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                CopyUIRectsToLocal();

                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedSender = null;
                        _savedEventArgs = null;
                        _touchWithinSkillButton = false;
                        _touchWithinPoleButton = false;
                        _touchWithinPrevWepButton = false;
                        _touchWithinMonsterButton = false;
                        _touchWithinEffectsButton = false;
                        _touchWithinHealthOrb = false;
                        _touchWithinManaOrb = false;
                        _touchWithinStatusBar = false;
                        _touchWithinPet = 0;
                        _touchWithinYouButton = false;
                        _touchWithinContextButton = 0;
                        _touchWithinButtonDeadZone = false;
                        _touchWithinDashboardToggle = false;
                        _touchWithinDashboardLogToggle = false;

                        if (TouchDictionary.ContainsKey(e.Id))
                            TouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            TouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        if (TouchDictionary.Count > 1)
                            _touchMoved = true;
                        else if (!ForceAllMessages && !ShowExtendedStatusBar)
                        {
                            uint m_id = 0;
                            int cmd = 0;
                            /* The dashboard overlays the pet row, so its toggles are
                               tested first; an undrawn toggle has an empty rect */
                            if (_uiLocalDashboardPanelToggleRect.Contains(e.Location))
                            {
                                _touchWithinDashboardToggle = true;
                            }
                            else if (_uiLocalDashboardLogToggleRect.Contains(e.Location))
                            {
                                _touchWithinDashboardLogToggle = true;
                            }
                            else if (_uiLocalSkillRect.Contains(e.Location))
                            {
                                _touchWithinSkillButton = true;
                            }
                            else if (_uiLocalPoleRect.Contains(e.Location))
                            {
                                _touchWithinPoleButton = true;
                            }
                            else if (_uiLocalPrevWepRect.Contains(e.Location))
                            {
                                _touchWithinPrevWepButton = true;
                            }
                            else if (_uiLocalMonsterRect.Contains(e.Location))
                            {
                                _touchWithinMonsterButton = true;
                            }
                            else if (_uiLocalEffectsRect.Contains(e.Location))
                            {
                                _touchWithinEffectsButton = true;
                            }
                            else if (_uiLocalHealthRect.Contains(e.Location))
                            {
                                _touchWithinHealthOrb = true;
                            }
                            else if (_uiLocalManaRect.Contains(e.Location))
                            {
                                _touchWithinManaOrb = true;
                            }
                            else if (_uiLocalStatusBarRect.Contains(e.Location))
                            {
                                _touchWithinStatusBar = true;
                            }
                            else if ((cmd = PointWithinContextMenuButton(e.Location)) != 0)
                            {
                                _touchWithinContextButton = cmd;
                            }
                            else if (!ShowDirections && !ShowNumberPad && ShowPets && (m_id = PetRectContains(e.Location)) != 0)
                            {
                                _touchWithinPet = m_id;
                            }
                            else if (!ShowDirections && !ShowNumberPad
                                && (_uiLocalLeftButtonsDeadZoneRect.Contains(e.Location)
                                    || _uiLocalContextFullColumnsDeadZoneRect.Contains(e.Location)
                                    || _uiLocalContextPartialColumnDeadZoneRect.Contains(e.Location)))
                            {
                                _touchWithinButtonDeadZone = true;
                            }
                            else if (!MapLookMode && !MapTravelMode)
                            {
                                _savedSender = sender;
                                _savedEventArgs = e;
#if GNH_MAUI
                                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                                timer.Interval = TimeSpan.FromSeconds(GHConstants.MoveByHoldingDownThreshold);
                                timer.IsRepeating = true;
                                timer.Tick += (s, e) => { if(!DoMoveByHoldingDown()) timer.Stop(); };
                                timer.Start();
#else
                                Device.StartTimer(TimeSpan.FromSeconds(GHConstants.MoveByHoldingDownThreshold), () =>
                                {
                                    return DoMoveByHoldingDown();
                                });
#endif
                            }
                        }
                        else if (ShowExtendedStatusBar)
                        {
                            if (_uiLocalYouRect.Contains(e.Location))
                            {
                                _touchWithinYouButton = true;
                            }
                        }
                        else if (ForceAllMessages)
                        {
                            lock (_messageScrollLock)
                            {
                                _messageScrollSpeed = 0;
                                _messageScrollSpeedOn = false;
                                _messageScrollSpeedRecordOn = false;
                                _messageScrollSpeedRecords.Clear();
                            }
                        }
                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                SKPoint anchor = entry.Location;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                    break;
                                float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                                if (TouchDictionary.Count == 1)
                                {
                                    if (_touchWithinSkillButton || _touchWithinPoleButton || _touchWithinPrevWepButton || _touchWithinMonsterButton || _touchWithinEffectsButton || _touchWithinHealthOrb || _touchWithinManaOrb || _touchWithinStatusBar || (_touchWithinPet > 0 && !ShowDirections && !ShowNumberPad) || _touchWithinYouButton || _touchWithinContextButton != 0 || _touchWithinButtonDeadZone || _touchWithinDashboardToggle || _touchWithinDashboardLogToggle)
                                    {
                                        /* Do nothing */
                                    }
                                    else if (!MapLookMode && !MapTravelMode && !ForceAllMessages && !ShowExtendedStatusBar)
                                    {
                                        /* Move the save location */
                                        _savedSender = sender;
                                        _savedEventArgs = e;
                                    }
                                    else if (/*!ZoomMiniMode && */ (dist > GHConstants.MoveDistanceThreshold ||
                                        (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond > GHConstants.MoveOrPressTimeThreshold
                                           ))
                                    {
                                        /* Just one finger => Move the map */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            if (ShowExtendedStatusBar)
                                            {
                                                lock (_statusOffsetLock)
                                                {
                                                    if (diffY < 0)
                                                    {
                                                        if (_statusLargestBottom > _statusClipBottom)
                                                        {
                                                            _statusOffsetY += -Math.Min(_statusLargestBottom - _statusClipBottom, -diffY);
                                                        }
                                                    }
                                                    else
                                                        _statusOffsetY += diffY;

                                                    if (_statusOffsetY > 0)
                                                    {
                                                        _statusOffsetY = 0;
                                                    }
                                                }
                                            }
                                            else if (ForceAllMessages)
                                            {
                                                //lock (_messageScrollLock)
                                                //{
                                                //    if (diffY > 0)
                                                //    {
                                                //        if (_messageSmallestTop < 0)
                                                //        {
                                                //            _messageScrollOffset += Math.Min(-_messageSmallestTop, diffY);
                                                //        }
                                                //    }
                                                //    else
                                                //        _messageScrollOffset += diffY;

                                                //    if (_messageScrollOffset < 0)
                                                //    {
                                                //        _messageScrollOffset = 0;
                                                //    }
                                                //}

                                                DateTime now = DateTime.Now;
                                                /* Do not scroll within button press time threshold, unless large move */
                                                long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                                if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                                {
                                                    float canvasheight;
                                                    lock (_savedCanvasLock)
                                                    {
                                                        canvasheight = _savedCanvasHeight;
                                                    }
                                                    if (canvasheight == 0f)
                                                        canvasheight = 1f;
                                                    lock (_messageScrollLock)
                                                    {
                                                        float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                                        float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                                        float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                                        float stretchLimitPlusConstant = stretchLimit + stretchConstant;
                                                        if (stretchLimitPlusConstant == 0f)
                                                            stretchLimitPlusConstant = 1f;
                                                        float adj_factor = 1.0f;
                                                        if (_messageScrollOffset > topScrollLimit)
                                                            adj_factor = _messageScrollOffset >= topScrollLimit + stretchLimit ? 0 : (1 - ((_messageScrollOffset - topScrollLimit + stretchConstant) / stretchLimitPlusConstant));
                                                        else if (_messageScrollOffset < 0)
                                                            adj_factor = _messageScrollOffset < 0 - stretchLimit ? 0 : (1 - ((0 - (_messageScrollOffset - stretchConstant)) / stretchLimitPlusConstant));

                                                        float adj_diffY = diffY * adj_factor;
                                                        _messageScrollOffset += adj_diffY;

                                                        if (_messageScrollOffset > stretchLimit + topScrollLimit)
                                                            _messageScrollOffset = stretchLimit;
                                                        else if (_messageScrollOffset < 0 - stretchLimit)
                                                            _messageScrollOffset = 0 - stretchLimit;
                                                        else
                                                        {
                                                            /* Calculate duration since last touch move */
                                                            float duration = 0;
                                                            if (!_messageScrollSpeedRecordOn)
                                                            {
                                                                duration = (float)millisecs_elapsed / 1000f;
                                                                _messageScrollSpeedRecordOn = true;
                                                            }
                                                            else
                                                            {
                                                                duration = ((float)(now.Ticks - _messageScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                            }
                                                            _messageScrollSpeedStamp = now;

                                                            /* Discard speed records to the opposite direction */
                                                            if (_messageScrollSpeedRecords.Count > 0)
                                                            {
                                                                int prevsgn = Math.Sign(_messageScrollSpeedRecords[0].Distance);
                                                                if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                                    _messageScrollSpeedRecords.Clear();
                                                            }

                                                            /* Add a new speed record */
                                                            _messageScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                            /* Discard too old records */
                                                            while (_messageScrollSpeedRecords.Count > 0)
                                                            {
                                                                long lastrecord_ms = (now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                                    _messageScrollSpeedRecords.RemoveAt(_messageScrollSpeedRecords.Count - 1);
                                                                else
                                                                    break;
                                                            }

                                                            /* Sum up the distances and durations of current records to get an average */
                                                            float totaldistance = 0;
                                                            float totalsecs = 0;
                                                            foreach (TouchSpeedRecord r in _messageScrollSpeedRecords)
                                                            {
                                                                totaldistance += r.Distance;
                                                                totalsecs += r.Duration;
                                                            }
                                                            _messageScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                            _messageScrollSpeedOn = false;
                                                        }
                                                        InterlockedMessageScrollOffset = _messageScrollOffset;
                                                    }
                                                }
                                            }
                                            else if (!_performanceSuiteMode)
                                            {
                                                float mapWidth;
                                                float mapHeight;
                                                lock (_tileSizeLock)
                                                {
                                                    mapWidth = _mapWidth;
                                                    mapHeight = _mapHeight;
                                                }
                                                lock (_mapOffsetLock)
                                                {
                                                    if (ZoomMiniMode)
                                                    {
                                                        _mapMiniOffsetX += diffX;
                                                        _mapMiniOffsetY += diffY;
                                                        if (mapWidth > 0 && Math.Abs(_mapMiniOffsetX) > 1 * mapWidth)
                                                        {
                                                            _mapMiniOffsetX = 1 * mapWidth * Math.Sign(_mapMiniOffsetX);
                                                        }
                                                        if (mapHeight > 0 && Math.Abs(_mapMiniOffsetY) > 1 * mapHeight)
                                                        {
                                                            _mapMiniOffsetY = 1 * mapHeight * Math.Sign(_mapMiniOffsetY);
                                                        }
                                                    }
                                                    else
                                                    {
                                                        _mapOffsetX += diffX;
                                                        _mapOffsetY += diffY;
                                                        if (mapWidth > 0 && Math.Abs(_mapOffsetX) > 10 * mapWidth)
                                                        {
                                                            _mapOffsetX = 10 * mapWidth * Math.Sign(_mapOffsetX);
                                                        }
                                                        if (mapHeight > 0 && Math.Abs(_mapOffsetY) > 10 * mapHeight)
                                                        {
                                                            _mapOffsetY = 10 * mapHeight * Math.Sign(_mapOffsetY);
                                                        }
                                                    }
                                                }
                                            }

                                            entry.Location = e.Location;
                                            _touchMoved = true;
                                        }
                                    }

                                }
                                else /* Two or more fingers */
                                {
                                    _savedSender = null;
                                    _savedEventArgs = null;
                                    _touchWithinSkillButton = false;
                                    _touchWithinPoleButton = false;
                                    _touchWithinPrevWepButton = false;
                                    _touchWithinMonsterButton = false;
                                    _touchWithinEffectsButton = false;
                                    _touchWithinHealthOrb = false;
                                    _touchWithinManaOrb = false;
                                    _touchWithinStatusBar = false;
                                    _touchWithinPet = 0;
                                    _touchWithinYouButton = false;
                                    _touchWithinContextButton = 0;
                                    _touchWithinButtonDeadZone = false;
                                    _touchWithinDashboardToggle = false;
                                    _touchWithinDashboardLogToggle = false;

                                    SKPoint prevloc = entry.Location;
                                    SKPoint curloc = e.Location;

                                    /* The pinch pair is the two fingers that touched down first, so an
                                       extra finger or a resting palm neither changes nor stops the gesture */
                                    long first_key = 0, second_key = 0;
                                    TouchEntry first_entry = null, second_entry = null;
                                    foreach (KeyValuePair<long, TouchEntry> kvp in TouchDictionary)
                                    {
                                        TouchEntry te = kvp.Value;
                                        if (te == null)
                                            continue;
                                        if (first_entry == null || te.PressTime < first_entry.PressTime
                                            || (te.PressTime == first_entry.PressTime && kvp.Key < first_key))
                                        {
                                            second_key = first_key;
                                            second_entry = first_entry;
                                            first_key = kvp.Key;
                                            first_entry = te;
                                        }
                                        else if (second_entry == null || te.PressTime < second_entry.PressTime
                                            || (te.PressTime == second_entry.PressTime && kvp.Key < second_key))
                                        {
                                            second_key = kvp.Key;
                                            second_entry = te;
                                        }
                                    }

                                    /* Pointer id 0 is an ordinary id on Android, so pair membership is
                                       decided by identity rather than by a sentinel key */
                                    TouchEntry other_entry = null;
                                    if (first_entry != null && second_entry != null)
                                    {
                                        if (e.Id == first_key)
                                            other_entry = second_entry;
                                        else if (e.Id == second_key)
                                            other_entry = first_entry;
                                    }

                                    /* Two-finger zoom applies to the map only; the message and status
                                       overlays own the screen while they are up */
                                    if (other_entry != null && !ForceAllMessages && !ShowExtendedStatusBar && !_performanceSuiteMode /* && !ZoomMiniMode */)
                                    {
                                        SKPoint otherloc = other_entry.Location;
                                        float prevdist = (float)Math.Sqrt((Math.Pow((double)otherloc.X - (double)prevloc.X, 2) + Math.Pow((double)otherloc.Y - (double)prevloc.Y, 2)));
                                        float curdist = (float)Math.Sqrt((Math.Pow((double)otherloc.X - (double)curloc.X, 2) + Math.Pow((double)otherloc.Y - (double)curloc.Y, 2)));
                                        /* Below this separation the ratio is dominated by noise; NaN
                                           coordinates fail both comparisons and are skipped here */
                                        if (prevdist > GHConstants.MinimumPinchDistance && curdist > GHConstants.MinimumPinchDistance)
                                        {
                                            float ratio = curdist / prevdist;
                                            if (ratio > GHConstants.MaximumPinchRatioPerEvent)
                                                ratio = GHConstants.MaximumPinchRatioPerEvent;
                                            else if (ratio < 1.0f / GHConstants.MaximumPinchRatioPerEvent)
                                                ratio = 1.0f / GHConstants.MaximumPinchRatioPerEvent;
                                            AdjustZoomByRatio(ratio, curloc, prevloc, otherloc);
                                            MapFontShowPercentageDecimal = false;
                                        }
                                    }

                                    /* Updated for every finger, so no stored location goes stale while a
                                       third finger rests on the screen */
                                    entry.Location = e.Location;
                                    _touchMoved = true;
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedSender = null;
                            _savedEventArgs = null;

                            if(ForceAllMessages)
                            {
                                TouchEntry entry;
                                bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                                if (res)
                                {
                                    long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_touchMoved)
                                    {
                                        ToggleMessageNumberButton_Clicked(sender, e);
                                    }
                                    else if (TouchDictionary.Count == 1) /* Not removed yet */
                                    {
                                        float canvasheight;
                                        lock (_savedCanvasLock)
                                        {
                                            canvasheight = _savedCanvasHeight;
                                        }
                                        lock (_messageScrollLock)
                                        {
                                            float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                            long lastrecord_ms = 0;
                                            if (_messageScrollSpeedRecords.Count > 0)
                                            {
                                                lastrecord_ms = (DateTime.Now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                            }

                                            if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                            {
                                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                                    || Math.Abs(_messageScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                                    _messageScrollSpeed = 0;

                                                _messageScrollSpeedOn = true;
                                                _messageScrollSpeedReleaseStamp = DateTime.Now;
                                            }
                                            else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                            {
                                                _messageScrollSpeedOn = false;
                                                _messageScrollSpeed = 0;
                                            }
                                            else if (Math.Abs(_messageScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                            {
                                                _messageScrollSpeedOn = true;
                                                _messageScrollSpeedReleaseStamp = DateTime.Now;
                                            }
                                            else
                                            {
                                                _messageScrollSpeedOn = false;
                                                _messageScrollSpeed = 0;
                                            }
                                            _messageScrollSpeedRecordOn = false;
                                            _messageScrollSpeedRecords.Clear();
                                        }
                                        _touchMoved = false;
                                    }
                                }
                            }
                            else if (_performanceSuiteMode)
                            {
                                /* The view is fixed during a performance suite */
                            }
                            else if (_touchWithinDashboardToggle)
                            {
                                DebugDashboardCollapsed = !DebugDashboardCollapsed;
                                Preferences.Set("DebugDashboardCollapsed", DebugDashboardCollapsed);
                            }
                            else if (_touchWithinDashboardLogToggle)
                            {
                                DebugDashboardLogCollapsed = !DebugDashboardLogCollapsed;
                                Preferences.Set("DebugDashboardLogCollapsed", DebugDashboardLogCollapsed);
                            }
                            else if (_touchWithinSkillButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, (int)'S');
                            }
                            else if (_touchWithinPoleButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('P'));
                            }
                            else if (_touchWithinPrevWepButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('W'));
                            }
                            else if (_touchWithinMonsterButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('M'));
                            }
                            else if (_touchWithinEffectsButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('Z'));
                            }
                            else if (_touchWithinContextButton != 0 && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, _touchWithinContextButton);
                            }
                            else if (_touchWithinHealthOrb)
                            {
                                ShowMaxHealthInOrb = !ShowMaxHealthInOrb;
                            }
                            else if (_touchWithinManaOrb)
                            {
                                ShowMaxManaInOrb = !ShowMaxManaInOrb;
                            }
                            else if (_touchWithinStatusBar)
                            {
                                ShowExtendedStatusBar = !ShowExtendedStatusBar;
                                //if (ShowExtendedStatusBar)
                                //    ToggleShowUI();
                                lock (_statusOffsetLock)
                                {
                                    _statusOffsetY = 0.0f;
                                }
                            }
                            else if (_touchWithinYouButton && !PlayingReplay)
                            {
                                ShowExtendedStatusBar = false;
                                GenericButton_Clicked(sender, e, (int)'}');
                            }
                            else if (_touchWithinPet > 0 && !ShowDirections && !ShowNumberPad && !PlayingReplay)
                            {
                                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetPetMID, _touchWithinPet));
                                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, (int)'{'));
                            }
                            else if (_touchWithinButtonDeadZone)
                            {
                                /* Missed touch near a canvas button group */
                            }
                            else if (!PlayingReplay || ShowExtendedStatusBar)
                            {
                                TouchEntry entry;
                                bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                                if (res)
                                {
                                    long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;

                                    if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_touchMoved)
                                    {
                                        if (ShowExtendedStatusBar)
                                        {
                                            ShowExtendedStatusBar = false;
                                            lock (_statusOffsetLock)
                                            {
                                                _statusOffsetY = 0.0f;
                                            }
                                        }
                                        else
                                            IssueNHCommandViaTouch(sender, e);
                                    }
                                }
                            }
                            if (TouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                TouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                TouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (TouchDictionary.Count == 0)
                                _touchMoved = false;

                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        // WORKAROUND(WA-SKIASHARP-0010): Android touch cancel reaches only one pointer
                        /* Android reports a cancelled gesture once, for ActionIndex only, so the
                           other pointers never receive an event of their own */
                        ResetMainCanvasTouchState();

                        if(ForceAllMessages)
                        {
                            float canvasheight;
                            lock (_savedCanvasLock)
                            {
                                canvasheight = _savedCanvasHeight;
                            }
                            lock (_messageScrollLock)
                            {
                                float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                {
                                    long lastrecord_ms = 0;
                                    if (_messageScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                        || Math.Abs(_messageScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                        _messageScrollSpeed = 0;

                                    _messageScrollSpeedOn = true;
                                    _messageScrollSpeedReleaseStamp = DateTime.Now;
                                }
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

        private readonly object _uiContextMenuRectLock = new object();
        private List<ContextMenuButton> _uiContextMenuData = new List<ContextMenuButton>(10);
        private List<SKRect> _uiContextMenuRects = new List<SKRect>(10);

        private int PointWithinContextMenuButton(SKPoint point)
        {
            lock (_uiContextMenuRectLock)
            {
                int cbIdx = -1;
                foreach (ContextMenuButton cmb in _uiContextMenuData)
                {
                    cbIdx++;
                    if (cbIdx < _uiContextMenuRects.Count && _uiContextMenuRects[cbIdx].Contains(point))
                        return cmb?.BtnCommand ?? 0;
                }
            }
            return 0;

        }

        private void AdjustZoomByRatio(float ratio, SKPoint curloc, SKPoint prevloc, SKPoint otherloc)
        {
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0)
                return;

            float curfontsize = ZoomMiniMode ? MapFontMiniRelativeSize : ZoomAlternateMode ? MapFontAlternateSize : MapFontSize;
            float newfontsize = curfontsize * ratio;
            SetZoomFontSize(newfontsize, curloc, prevloc, otherloc);
        }

        private void SetZoomFontSize(float newfontsize, SKPoint curloc, SKPoint prevloc, SKPoint otherloc)
        {
            bool zoomMiniMode = ZoomMiniMode;
            bool zoomAlternateMode = ZoomAlternateMode;
            float curfontsize = zoomMiniMode ? MapFontMiniRelativeSize : zoomAlternateMode ? MapFontAlternateSize : MapFontSize;
            if (zoomMiniMode)
            {
                if (newfontsize > GHConstants.MaximumMapMiniRelativeFontSize)
                    newfontsize = GHConstants.MaximumMapMiniRelativeFontSize;
                if (newfontsize < GHConstants.MinimumMapMiniRelativeFontSize)
                    newfontsize = GHConstants.MinimumMapMiniRelativeFontSize;
            }
            else
            {
                if (newfontsize > GHConstants.MaximumMapFontSize)
                    newfontsize = GHConstants.MaximumMapFontSize;
                if (newfontsize < GHConstants.MinimumMapFontSize)
                    newfontsize = GHConstants.MinimumMapFontSize;
            }

            float newratio = newfontsize / Math.Max(0.0001f, curfontsize);

            /* Tile size for curfontsize; the last paint may have used an older font size */
            float usedTileWidth;
            float usedTileHeight;
            float mapFontAscent;
            float mapWidth;
            float mapHeight;
            lock (_tileSizeLock)
            {
                if (!zoomMiniMode && _tileWidthPerFontSize > 0 && _tileHeightPerFontSize > 0)
                {
                    usedTileWidth = _tileWidthPerFontSize * curfontsize;
                    usedTileHeight = _tileHeightPerFontSize * curfontsize;
                    mapFontAscent = _mapFontAscentPerFontSize * curfontsize;
                }
                else
                {
                    usedTileWidth = _usedTileWidth;
                    usedTileHeight = _usedTileHeight;
                    mapFontAscent = UsedMapFontAscent;
                }
                mapWidth = _mapWidth;
                mapHeight = _mapHeight;
            }

            /* The font size and the map offset change together under _mapOffsetLock, which the paint snapshots */
            if (zoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    MapFontMiniRelativeSize = newfontsize;
                    _mapMiniOffsetX *= newratio;
                    _mapMiniOffsetY *= newratio;
                    if (mapWidth > 0 && Math.Abs(_mapMiniOffsetX) > 1 * mapWidth)
                    {
                        _mapMiniOffsetX = 1 * mapWidth * Math.Sign(_mapMiniOffsetX);
                    }
                    if (mapHeight > 0 && Math.Abs(_mapMiniOffsetY) > 1 * mapHeight)
                    {
                        _mapMiniOffsetY = 1 * mapHeight * Math.Sign(_mapMiniOffsetY);
                    }
                }
            }
            else
            {
                float width = usedTileWidth;
                float height = usedTileHeight;
                float mapwidth = width * (GHConstants.MapCols - 1);
                float mapheight = height * (GHConstants.MapRows);
                float canvaswidth;
                float canvasheight;
                lock (_savedCanvasLock)
                {
                    canvaswidth = _savedCanvasWidth;
                    canvasheight = _savedCanvasHeight;
                }
                if (canvaswidth <= 0 || canvasheight <= 0)
                {
                    lock (_mapOffsetLock)
                    {
                        if (zoomAlternateMode)
                            MapFontAlternateSize = newfontsize;
                        else
                            MapFontSize = newfontsize;
                    }
                    return;
                }

                float offsetX, offsetY, usedOffsetX, usedOffsetY;
                GetMapOffsets(canvaswidth, canvasheight, mapwidth, mapheight, width, height, out offsetX, out offsetY, out usedOffsetX, out usedOffsetY);
                float totalOffsetX = offsetX + usedOffsetX;
                float totalOffsetY = offsetY + usedOffsetY + mapFontAscent;
                SKPoint oldLoc = new SKPoint((prevloc.X + otherloc.X) / 2, (prevloc.Y + otherloc.Y) / 2);
                SKPoint newLoc = new SKPoint((curloc.X + otherloc.X) / 2, (curloc.Y + otherloc.Y) / 2);
                float newTotalOffsetX = newLoc.X - (oldLoc.X - totalOffsetX) * newratio;
                float newTotalOffsetY = newLoc.Y - (oldLoc.Y - totalOffsetY) * newratio;
                float newWidth = width * newratio;
                float newHeight = height * newratio;
                float newMapwidth = newWidth * (GHConstants.MapCols - 1);
                float newMapheight = newHeight * (GHConstants.MapRows);
                float newMapFontAscent = mapFontAscent * newratio;
                float newOffsetX, newOffsetY, newUsedOffsetX, newUsedOffsetY;
                GetMapOffsets(canvaswidth, canvasheight, newMapwidth, newMapheight, newWidth, newHeight, out newOffsetX, out newOffsetY, out newUsedOffsetX, out newUsedOffsetY);

                lock (_mapOffsetLock)
                {
                    if (zoomAlternateMode)
                        MapFontAlternateSize = newfontsize;
                    else
                        MapFontSize = newfontsize;
                    _mapOffsetX = newTotalOffsetX - newOffsetX;
                    _mapOffsetY = newTotalOffsetY - newOffsetY - newMapFontAscent;
                    if (mapWidth > 0 && Math.Abs(_mapOffsetX) > 10 * mapWidth)
                    {
                        _mapOffsetX = 10 * mapWidth * Math.Sign(_mapOffsetX);
                    }
                    if (mapHeight > 0 && Math.Abs(_mapOffsetY) > 10 * mapHeight)
                    {
                        _mapOffsetY = 10 * mapHeight * Math.Sign(_mapOffsetY);
                    }
                }
            }
        }

        private void canvasView_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (_performanceSuiteMode)
                return;
            if(e.MouseWheelDelta != 0)
            {
                if (ForceAllMessages)
                {
                    ScrollMessages(e.MouseWheelDelta);
                }
                else
                {
                    /* 1.1x per 120-unit notch; fractional smooth-scroll deltas zoom proportionally in the same direction */
                    float ratio = (float)Math.Pow(1.1, e.MouseWheelDelta / 120.0);
                    float canvaswidth;
                    float canvasheight;
                    lock (_savedCanvasLock)
                    {
                        canvaswidth = _savedCanvasWidth;
                        canvasheight = _savedCanvasHeight;
                    }
                    if (canvaswidth <= 0 || canvasheight <= 0)
                        return;
                    SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                    AdjustZoomByRatio(ratio, point, point, point);
                    MapFontShowPercentageDecimal = false;
                }
            }
        }

#if WINDOWS || GNH_AVALONIA
        private readonly object _canvasPointerLock = new object();
        private bool _isCanvasHovering = false;
        private SKPoint _canvasHoverLocation = new SKPoint();
        private bool _canvasHoverInContact = false;
        private bool _canvasHoverOverMapUI = false;

        /* UI thread: whether a point is on the map canvas's own UI or its dead zones, as a press there would be; mirrors the press tests in canvasView_Touch_MainPage */
        private bool IsPointWithinMapUIElement(SKPoint p)
        {
            if (ForceAllMessages || ShowExtendedStatusBar)
                return true;
            CopyUIRectsToLocal();
            if (_uiLocalDashboardPanelToggleRect.Contains(p) || _uiLocalDashboardLogToggleRect.Contains(p)
                || _uiLocalSkillRect.Contains(p) || _uiLocalPoleRect.Contains(p) || _uiLocalPrevWepRect.Contains(p)
                || _uiLocalMonsterRect.Contains(p) || _uiLocalEffectsRect.Contains(p)
                || _uiLocalHealthRect.Contains(p) || _uiLocalManaRect.Contains(p) || _uiLocalStatusBarRect.Contains(p))
                return true;
            if (PointWithinContextMenuButton(p) != 0)
                return true;
            if (ShowDirections || ShowNumberPad)
                return false;
            if (ShowPets && PetRectContains(p) != 0)
                return true;
            return _uiLocalLeftButtonsDeadZoneRect.Contains(p)
                || _uiLocalContextFullColumnsDeadZoneRect.Contains(p)
                || _uiLocalContextPartialColumnDeadZoneRect.Contains(p);
        }
#endif

        private void canvasView_MousePointer(object sender, SKTouchEventArgs e)
        {
#if WINDOWS || GNH_AVALONIA
            bool overMapUI = (e.ActionType == SKTouchAction.Entered || e.ActionType == SKTouchAction.Moved) && IsPointWithinMapUIElement(e.Location);
            lock (_canvasPointerLock)
            {
                _canvasHoverLocation = e.Location;
                _canvasHoverInContact = e.InContact;
                _canvasHoverOverMapUI = overMapUI;
                switch (e.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _isCanvasHovering = true;
                        break;
                    case SKTouchAction.Exited:
                    case SKTouchAction.Cancelled:
                        _isCanvasHovering = false;
                        break;
                }
            }
#endif
        }

        private void ScrollMessages(int delta)
        {
            if (delta != 0)
            {
                float canvasheight;
                lock (_savedCanvasLock)
                {
                    canvasheight = _savedCanvasHeight;
                }
                if (canvasheight <= 0)
                    return;

                lock (_messageScrollLock)
                {
                    float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                    float scrollAmount = (canvasheight * delta) / (10 * 120);
                    _messageScrollOffset += scrollAmount;

                    if (_messageScrollOffset > topScrollLimit)
                        _messageScrollOffset = topScrollLimit;
                    else if (_messageScrollOffset < 0)
                        _messageScrollOffset = 0;

                    _messageScrollSpeedOn = false;
                    _messageScrollSpeed = 0;
                    _messageScrollSpeedRecordOn = false;
                    _messageScrollSpeedRecords.Clear();
                    InterlockedMessageScrollOffset = _messageScrollOffset;
                }
            }
        }


        private bool DoMoveByHoldingDown()
        {
            if (_savedSender == null || _savedEventArgs == null)
                return false;

            /* Aiming an area without hovering takes clicks and taps only; holding neither aims nor casts */
            GHGame curGame = GHApp.CurrentGHGame;
            if (!GHApp.HoverInGetPosition && curGame != null && curGame.IsTargetingAreaActive && IsGetPosCursor())
                return true;

            IssueNHCommandViaTouch(_savedSender, _savedEventArgs);
            return true; /* Continue until cancelled */
        }

        private readonly object _uiPetRectLock = new object();
        private List<GHPetDataItem> _uiPetData = new List<GHPetDataItem>(8);
        private List<SKRect> _uiPetRects = new List<SKRect>(8);

        public uint PetRectContains(SKPoint p)
        {
            lock(_uiPetRectLock)
            {
                int pdiIdx = -1;
                foreach (GHPetDataItem pdi in _uiPetData)
                {
                    pdiIdx++;
                    if (pdiIdx < _uiPetRects.Count && _uiPetRects[pdiIdx].Contains(p))
                        return pdi?.Data.m_id ?? 0;
                }
            }
            return 0;
        }

        public void IssueNHCommandViaTouch(object sender, SKTouchEventArgs e)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            int x = 0, y = 0, mod = 0;
            float canvaswidth;
            float canvasheight;
            lock(_savedCanvasLock)
            {
                canvaswidth = _savedCanvasWidth;
                canvasheight = _savedCanvasHeight;
            }
            if (canvaswidth <= 0 || canvasheight <= 0)
                return;

            float usedTileWidth;
            float usedTileHeight;
            float mapWidth;
            float mapHeight;
            lock (_tileSizeLock)
            {
                usedTileWidth = _usedTileWidth;
                usedTileHeight = _usedTileHeight;
                mapWidth = _mapWidth;
                mapHeight = _mapHeight;
            }
            float offsetX = (canvaswidth - mapWidth) / 2;
            float offsetY = (canvasheight - mapHeight) / 2;

            if (ZoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    offsetX -= _mapOffsetX;
                    offsetY -= _mapOffsetY;
                    offsetX += _mapMiniOffsetX;
                    offsetY += _mapMiniOffsetY;
                }
            }
            else
            {
                lock (_clipLock)
                {
                    if (_clipX > 0 && (mapWidth > canvaswidth || mapHeight > canvasheight))
                    {
                        offsetX -= (_clipX - (GHConstants.MapCols - 1) / 2) * usedTileWidth;
                        offsetY -= (_clipY - GHConstants.MapRows / 2) * usedTileHeight;
                    }
                }
            }

            lock (_mapOffsetLock)
            {
                offsetX += _mapOffsetX;
                offsetY += _mapOffsetY + UsedMapFontAscent;
            }

            if (usedTileWidth > 0)
                x = (int)((e.Location.X - offsetX) / usedTileWidth);
            if (usedTileHeight > 0)
                y = (int)((e.Location.Y - offsetY) / usedTileHeight);

            if (!ShowDirections && !ShowNumberPad && !(MapWalkMode && WalkArrows))
            {
                if (x > 0 && x < GHConstants.MapCols && y >= 0 && y < GHConstants.MapRows)
                {
                    if (MapLookMode)
                        mod = (int)NhGetPosMods.ClickLook;
                    else if (e.MouseButton == SKMouseButton.Right)
                        mod = (int)NhGetPosMods.ClickSecondary;
                    else if (e.MouseButton == SKMouseButton.Middle)
                        mod = (int)NhGetPosMods.ClickTertiary;
                    else if (MapTravelMode)
                        mod = (int)NhGetPosMods.ClickPrimary;
                    else
                        mod = (int)NhGetPosMods.ClickMove;

                    /* Aiming an area without hovering: a click or tap off the cursor's square only moves the cursor there; one on it casts */
                    if (!GHApp.HoverInGetPosition
                        && (mod == (int)NhGetPosMods.ClickPrimary || mod == (int)NhGetPosMods.ClickMove || mod == (int)NhGetPosMods.ClickLook)
                        && curGame != null && curGame.IsTargetingAreaActive && IsGetPosCursor()
                        && (x != _uiLocalMapCursorX || y != _uiLocalMapCursorY))
                    {
                        mod = (int)NhGetPosMods.ClickMoveCursor;
                    }

                    curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Location, x, y, mod));
                }
            }
            else
            {
                float buttonsize = ShowNumberPad ? GHConstants.NumberButtonSize : ShowDirections ? GHConstants.ArrowButtonSize : GHConstants.MoveArrowButtonSize;
                SKRect canvasRect;
                lock (_canvasButtonLock)
                {
                    canvasRect = _canvasButtonRect;
                }
                //lock (_canvasButtonLock)
                {
                    if (e.Location.X >= canvasRect.Left && e.Location.X <= canvasRect.Right && e.Location.Y >= canvasRect.Top && e.Location.Y <= canvasRect.Bottom)
                    {
                        int resp = 0;
                        SKPoint RectLoc = new SKPoint(e.Location.X - canvasRect.Left, e.Location.Y - canvasRect.Top);

                        if (RectLoc.Y < canvasRect.Height * buttonsize && RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -7;
                        else if (RectLoc.Y < canvasRect.Height * buttonsize && RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -9;
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize) && RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -1;
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize) && RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -3;
                        else if (RectLoc.Y < canvasRect.Height * buttonsize)
                            resp += -8; //ch = "k";
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize))
                            resp += -2; // ch = "j";
                        else if (RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -4; // ch = "h";
                        else if (RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -6; // ch = "l";
                        else
                        {
                            int ux, uy;
                            lock (_uLock)
                            {
                                ux = _ux;
                                uy = _uy;
                            }
                            if (ShowDirections && GHUtils.isok(ux, uy) && GHUtils.isok(x, y))
                            {
                                int dx = x - ux;
                                int dy = y - uy;
                                if (Math.Abs(x - ux) <= 1 && Math.Abs(y - uy) <= 1)
                                {
                                    int dres = -1 * (5 + dx - 3 * dy);
                                    if (dres == -5)
                                        resp = GHConstants.SelfChar; /* '.', or self */
                                    else
                                        resp += dres;
                                }
                                else
                                    return;
                            }
                            else
                            {
                                if (ShowNumberPad)
                                    resp += -5;
                                else
                                    resp = GHConstants.SelfChar; /* '.', or self */
                            }
                        }

                        if (ShowNumberPad && resp <= -1 && resp >= -9)
                            resp -= 10;

                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
                    }
                    else if (ShowNumberPad && e.Location.X < canvasRect.Left
                        && e.Location.Y >= canvasRect.Top + canvasRect.Height * (1.0f - buttonsize)
                        && e.Location.Y <= canvasRect.Top + canvasRect.Height)
                    {
                        int resp = -10;
                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
                    }
                }
            }
        }

        //public void SetMapSymbol(int x, int y, int glyph, int bkglyph, int c, int color, uint special, ref LayerInfo layers)
        //{
        //    long generalCounter;
        //    long mainCounter;
        //    lock (AnimationTimerLock)
        //    {
        //        generalCounter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
        //    }
        //    lock (_mainCounterLock)
        //    {
        //        mainCounter = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
        //    }
        //    lock (_mapDataLock)
        //    {
        //        SetMapSymbolOnTimerUnlocked(x, y, glyph, bkglyph, c, color, special, ref layers, generalCounter, mainCounter);
        //        ClearAllObjectDataUnlocked(x, y);
        //        ClearEngravingDataUnlocked(x, y);
        //    }
        //}

        //private void SetMapSymbolOnTimerUnlocked(int x, int y, int glyph, int bkglyph, int c, int color, uint special, ref LayerInfo layers, long generalCounter, long mainCounter)
        //{
        //    if (((layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0 && (_mapData[x, y].Layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) == 0) ||
        //        (layers.m_id != 0 && layers.m_id != _mapData[x, y].Layers.m_id))
        //    {
        //        /* Update counter value only if the monster just moved here, not, e.g. if it changes action in the same square,
        //         * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
        //         */
        //        _mapData[x, y].GlyphPrintAnimationCounterValue = generalCounter;
        //        _mapData[x, y].GlyphPrintMainCounterValue = mainCounter;
        //    }
        //    if ((layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
        //    {
        //        lock (_uLock)
        //        {
        //            _ux = x;
        //            _uy = y;
        //            _u_condition_bits = layers.condition_bits;
        //            _u_status_bits = layers.status_bits;
        //            if (layers.buff_bits != null)
        //            {
        //                for (int i = 0; i < GHConstants.NUM_BUFF_BIT_ULONGS; i++)
        //                {
        //                    _u_buff_bits[i] = layers.buff_bits[i];
        //                }
        //            }
        //        }
        //    }
        //    if (layers.o_id != 0 && layers.o_id != _mapData[x, y].Layers.o_id)
        //    {
        //        /* Update counter value only if the object just moved here, not, e.g. if it changes action in the same square,
        //         * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
        //         */
        //        _mapData[x, y].GlyphObjectPrintAnimationCounterValue = generalCounter;
        //        _mapData[x, y].GlyphObjectPrintMainCounterValue = mainCounter;
        //    }

        //    /* General counter that gets always set */
        //    _mapData[x, y].GlyphGeneralPrintAnimationCounterValue = generalCounter;
        //    _mapData[x, y].GlyphGeneralPrintMainCounterValue = mainCounter;
        //    _mapData[x, y].Glyph = glyph;
        //    _mapData[x, y].BkGlyph = bkglyph;
        //    _mapData[x, y].Symbol = Char.ConvertFromUtf32(c);
        //    _mapData[x, y].Color = UIUtils.NHColor2SKColor(color, (special & 0x00002000UL) != 0 ? (int)MenuItemAttributes.AltColors : 0);
        //    _mapData[x, y].Special = special;
        //    _mapData[x, y].Layers = layers;

        //    _mapData[x, y].NeedsUpdate = true;
        //    _mapData[x, y].HasEnlargementOrAnimationOrSpecialHeight = AlternativeLayerDrawing ? DetermineHasEnlargementOrAnimationOrSpecialHeight(ref layers) : false;
        //}

        //public void ProcessPrintGlyphCallList(List<SavedPrintGlyphCall> list, List<SavedSendObjectDataCall> olist, List<SavedSendMonsterDataCall> mlist, List<SavedSendEngravingDataCall> elist)
        //{
        //    long generalCounter;
        //    long mainCounter;
        //    lock (AnimationTimerLock)
        //    {
        //        generalCounter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
        //    }
        //    lock (_mainCounterLock)
        //    {
        //        mainCounter = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
        //    }
        //    lock (_mapDataLock)
        //    {
        //        for (int i = 0; i < list.Count; i++)
        //        {
        //            SavedPrintGlyphCall pg = list[i];
        //            SetMapSymbolOnTimerUnlocked(pg.X, pg.Y, pg.Glyph, pg.Bkglyph, pg.Symbol, pg.Ocolor, pg.Special, ref pg.Layers, generalCounter, mainCounter);
        //            if (GHUtils.isok(pg.X, pg.Y))
        //                _mapData[pg.X, pg.Y].Engraving = new EngravingInfo();
        //        }
        //        for (int i = 0; i < elist.Count; i++)
        //        {
        //            SavedSendEngravingDataCall e = elist[i];
        //            if (e.cmdtype == 0)

        //                if (GHUtils.isok(e.x, e.y))
        //                    _mapData[e.x, e.y].Engraving = new EngravingInfo(e.engraving_text, e.etype, e.eflags, e.gflags);
        //        }
        //    }

        //    lock (_mapDataLock)
        //    {
        //        for (int i = 0; i < list.Count; i++)
        //        {
        //            SavedPrintGlyphCall pg = list[i];
        //            int x = pg.X;
        //            int y = pg.Y;
        //            if (_objectData[x, y] != null)
        //            {
        //                if (_objectData[x, y].FloorObjectList != null)
        //                    _objectData[x, y].FloorObjectList.Clear();
        //                if (_objectData[x, y].CoverFloorObjectList != null)
        //                    _objectData[x, y].CoverFloorObjectList.Clear();
        //                if (_objectData[x, y].MemoryObjectList != null)
        //                    _objectData[x, y].MemoryObjectList.Clear();
        //                if (_objectData[x, y].CoverMemoryObjectList != null)
        //                    _objectData[x, y].CoverMemoryObjectList.Clear();
        //            }
        //        }
        //        for (int i = 0; i < olist.Count; i++)
        //        {
        //            SavedSendObjectDataCall o = olist[i];
        //            AddObjectData(o.x, o.y, o.otmp, o.cmdtype, o.where, o.otypdata, o.oflags);
        //        }
        //    }

        //    lock (_petDataLock)
        //    {
        //        for (int i = 0; i < mlist.Count; i++)
        //        {
        //            SavedSendMonsterDataCall m = mlist[i];
        //            if(m.cmdtype == 0)
        //                _petData.Add(new GHPetDataItem(m.monster_data));
        //        }
        //    }
        //}

        //public void SetMapCursor(int x, int y)
        //{
        //    lock (_mapDataLock)
        //    {
        //        _localMapCursorX = x;
        //        _localMapCursorY = y;
        //    }
        //}
        //public void UpdateCursor(int style, int force_paint, int show_on_u)
        //{
        //    lock (_mapDataLock)
        //    {
        //        _cursorType = (game_cursor_types)style;
        //        _force_paint_at_cursor = (force_paint != 0);
        //        _show_cursor_on_u = (show_on_u != 0);
        //    }
        //}

        //public void ClearMap()
        //{
        //    lock (_mapDataLock)
        //    {
        //        for (int x = 1; x < GHConstants.MapCols; x++)
        //        {
        //            for (int y = 0; y < GHConstants.MapRows; y++)
        //            {
        //                _mapData[x, y].Glyph = GHApp.UnexploredGlyph;
        //                _mapData[x, y].BkGlyph = GHApp.NoGlyph;
        //                _mapData[x, y].Symbol = "";
        //                _mapData[x, y].Color = SKColors.Black;// default(MapData);
        //                _mapData[x, y].Special = 0;
        //                _mapData[x, y].NeedsUpdate = true;
        //                _mapData[x, y].GlyphPrintAnimationCounterValue = 0;
        //                _mapData[x, y].GlyphPrintMainCounterValue = 0;
        //                _mapData[x, y].GlyphObjectPrintAnimationCounterValue = 0;
        //                _mapData[x, y].GlyphObjectPrintMainCounterValue = 0;
        //                _mapData[x, y].GlyphGeneralPrintMainCounterValue = 0;

        //                _mapData[x, y].Layers = new LayerInfo();
        //                _mapData[x, y].Layers.layer_glyphs = new int[(int)layer_types.MAX_LAYERS];
        //                _mapData[x, y].Layers.layer_gui_glyphs = new int[(int)layer_types.MAX_LAYERS];
        //                _mapData[x, y].Layers.leash_mon_x = new sbyte[GHConstants.MaxLeashed + 1];
        //                _mapData[x, y].Layers.leash_mon_y = new sbyte[GHConstants.MaxLeashed + 1];

        //                _mapData[x, y].Layers.layer_glyphs[0] = GHApp.UnexploredGlyph;
        //                _mapData[x, y].Layers.layer_gui_glyphs[0] = GHApp.UnexploredGlyph;
        //                for (int i = 1; i < (int)layer_types.MAX_LAYERS; i++)
        //                {
        //                    _mapData[x, y].Layers.layer_glyphs[i] = GHApp.NoGlyph;
        //                    _mapData[x, y].Layers.layer_gui_glyphs[i] = GHApp.NoGlyph;
        //                }

        //                _mapData[x, y].Layers.glyph = GHApp.UnexploredGlyph;
        //                _mapData[x, y].Layers.bkglyph = GHApp.NoGlyph;
        //            }
        //        }
        //    }
        //}


        public void SetTargetClip(int x, int y, bool immediate_pan, long curtimervalue, int runStepIntervalMs = 0)
        {
            int mapRefreshRate = MapRefreshRate;
            double pantime = Math.Max(2, Math.Ceiling((double)UIUtils.GetMainCanvasAnimationFrequency(mapRefreshRate) / 8.0));

            /* Copy some values to local variables to avoid nested locks */
            bool forceAscii = ForceAscii;
            GHGraphicsStyle graphicsStyle = GraphicsStyle;
            //long curtimervalue = 0;
            float usedTileWidth;
            float usedTileHeight;
            int clipX;
            int clipY;

            //lock (_mainCounterLock)
            //{
            //    curtimervalue = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            //}
            lock (_tileSizeLock)
            {
                usedTileWidth = _usedTileWidth;
                usedTileHeight = _usedTileHeight;
            }
            lock (_clipLock)
            {
                clipX = _clipX;
                clipY = _clipY;

                /* Can set these here already a bit in advance */
                _clipX = x;
                _clipY = y;
            }

            /* A run step pans over the step's own interval, as its slide does */
            if (runStepIntervalMs > 0 && (x != clipX || y != clipY))
                pantime = Math.Max(1.0, runStepIntervalMs * (double)GetRunStepFramesPerMs(mapRefreshRate));

            /* While the gamepad pans the map, the view stays where it is: the offset absorbs the clip change */
            bool gamepadPanHold = !immediate_pan && GamepadPanHold;
            float holdShiftX = 0;
            float holdShiftY = 0;
            if (gamepadPanHold)
            {
                float mapWidth;
                float mapHeight;
                float canvasWidth;
                float canvasHeight;
                lock (_tileSizeLock)
                {
                    mapWidth = _mapWidth;
                    mapHeight = _mapHeight;
                }
                lock (_savedCanvasLock)
                {
                    canvasWidth = _savedCanvasWidth;
                    canvasHeight = _savedCanvasHeight;
                }
                bool largeMap = mapWidth > canvasWidth || mapHeight > canvasHeight;
                holdShiftX = GetClipTermX(x, largeMap, usedTileWidth) - GetClipTermX(clipX, largeMap, usedTileWidth);
                holdShiftY = GetClipTermY(x, y, largeMap, usedTileHeight) - GetClipTermY(clipX, clipY, largeMap, usedTileHeight);
            }

            float newClipX;
            float newClipY;
            lock (_mapOffsetLock)
            {
                if (gamepadPanHold)
                {
                    _targetClipOn = false;
                    newClipX = _mapOffsetX + holdShiftX;
                    newClipY = _mapOffsetY + holdShiftY;
                }
                else if (immediate_pan || graphicsStyle == GHGraphicsStyle.ASCII || forceAscii)
                {
                    _targetClipOn = false;
                    newClipX = 0;
                    newClipY = 0;
                }
                else
                {
                    _targetClipOn = true;
                    newClipX = _mapOffsetX + (float)(x - clipX) * usedTileWidth;
                    newClipY = _mapOffsetY + (float)(y - clipY) * usedTileHeight;
                    _targetClipStartCounterValue = curtimervalue;
                    _targetClipPanTime = pantime; // GHConstants.DefaultPanTime;
                }

                _originMapOffsetWithNewClipX = newClipX;
                _originMapOffsetWithNewClipY = newClipY;
                _mapOffsetX = newClipX;
                _mapOffsetY = newClipY;
            }
        }

        //public void ClearAllObjectDataUnlocked(int x, int y)
        //{
        //    if (_objectData[x, y] != null)
        //    {
        //        if (_objectData[x, y].FloorObjectList != null)
        //            _objectData[x, y].FloorObjectList.Clear();
        //        if (_objectData[x, y].CoverFloorObjectList != null)
        //            _objectData[x, y].CoverFloorObjectList.Clear();
        //        if (_objectData[x, y].MemoryObjectList != null)
        //            _objectData[x, y].MemoryObjectList.Clear();
        //        if (_objectData[x, y].CoverMemoryObjectList != null)
        //            _objectData[x, y].CoverMemoryObjectList.Clear();
        //    }
        //}

        //public void AddObjectData(int x, int y, Obj otmp, int cmdtype, int where, ObjClassData otypdata, ulong oflags)
        //{
        //    bool is_uwep = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP) != 0UL;
        //    bool is_uwep2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP2) != 0UL;
        //    bool is_uquiver = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UQUIVER) != 0UL;
        //    bool is_equipped = is_uwep | is_uwep2 | is_uquiver;
        //    bool hallucinated = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_HALLUCINATION) != 0UL;
        //    bool foundthisturn = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_FOUND_THIS_TURN) != 0UL;
        //    bool isuchain = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UCHAIN) != 0UL;
        //    bool isuball = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UBALL) != 0UL;

        //    if (is_equipped)
        //    {
        //        AddEquippedObjectData(x, y, otmp, cmdtype, where, otypdata, oflags);
        //    }
        //    else
        //    {
        //        lock (_mapDataLock)
        //        {
        //            if (_objectData[x, y] != null)
        //            {
        //                bool is_memoryobj = (where == (int)obj_where_types.OBJ_MEMORY);
        //                bool is_drawn_in_front = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_DRAWN_IN_FRONT) != 0UL;
        //                List<ObjectDataItem> objectList = is_memoryobj ? (is_drawn_in_front ? _objectData[x, y].CoverMemoryObjectList : _objectData[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectData[x, y].CoverFloorObjectList : _objectData[x, y].FloorObjectList);
        //                ObjectDataItem newItem;
        //                switch (cmdtype)
        //                {
        //                    case 1: /* Clear */
        //                        if (objectList != null)
        //                            objectList.Clear();
        //                        break;
        //                    case 2: /* Add item */
        //                        if (objectList == null)
        //                        {
        //                            if (is_memoryobj)
        //                            {
        //                                if (is_drawn_in_front)
        //                                    _objectData[x, y].CoverMemoryObjectList = new List<ObjectDataItem>(4);
        //                                else
        //                                    _objectData[x, y].MemoryObjectList = new List<ObjectDataItem>(16);
        //                            }
        //                            else
        //                            {
        //                                if (is_drawn_in_front)
        //                                    _objectData[x, y].CoverFloorObjectList = new List<ObjectDataItem>(4);
        //                                else
        //                                    _objectData[x, y].FloorObjectList = new List<ObjectDataItem>(16);
        //                            }

        //                            objectList = is_memoryobj ? (is_drawn_in_front ? _objectData[x, y].CoverMemoryObjectList : _objectData[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectData[x, y].CoverFloorObjectList : _objectData[x, y].FloorObjectList);
        //                        }
        //                        newItem = new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn);
        //                        objectList.Add(newItem);
        //                        break;
        //                    case 3: /* Add container item to previous item */
        //                        if (objectList == null || objectList.Count == 0)
        //                            break;
        //                        if (objectList[objectList.Count - 1].ContainedObjs == null)
        //                            objectList[objectList.Count - 1].ContainedObjs = new List<ObjectDataItem>(16);
        //                        objectList[objectList.Count - 1].ContainedObjs.Add(new ObjectDataItem(otmp, otypdata, hallucinated));
        //                        break;
        //                    case 4: /* Clear uchain and uball */
        //                        _uChain = null;
        //                        _uBall = null;
        //                        break;
        //                    case 5: /* Add uchain or uball */
        //                        if (!is_memoryobj && (isuchain || isuball))
        //                        {
        //                            newItem = new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn);
        //                            if (isuchain)
        //                                _uChain = newItem;
        //                            if (isuball)
        //                                _uBall = newItem;
        //                        }
        //                        break;
        //                }
        //            }
        //        }
        //    }
        //}

        //public void ClearEngravingDataUnlocked(int x, int y)
        //{
        //    if (GHUtils.isok(x, y))
        //        _mapData[x, y].Engraving = new EngravingInfo();
        //}

        //public void AddEngravingData(int x, int y, string engraving_text, int etype, ulong eflags, ulong gflags)
        //{
        //    lock(_mapDataLock)
        //    {
        //        if (GHUtils.isok(x, y))
        //            _mapData[x, y].Engraving = new EngravingInfo(engraving_text, etype, eflags, gflags);
        //    }
        //}

        public void ClearConditionTexts()
        {
            lock (_conditionTextLock)
            {
                _conditionTexts.Clear();
            }
        }

        public void ClearFloatingTexts()
        {
            lock (_floatingTextLock)
            {
                _floatingTexts.Clear();
            }
        }

        public void ClearGuiEffects()
        {
            lock (_guiEffectLock)
            {
                _guiEffects.Clear();
            }
        }

        //private readonly object _mainFPSCounterLock = new object();
        private long _mainFPSCounterValue = 0;
        public long MainFPSCounterValue { get { return Interlocked.CompareExchange(ref _mainFPSCounterValue, 0L, 0L); } private set { Interlocked.Exchange(ref _mainFPSCounterValue, value); } }

        /// <summary>
        /// True when the render loop should be producing main canvas frames: a game is on,
        /// the map canvas is on and visible, screen refreshing is enabled and no resize
        /// pause is in effect. The paint stall watchdog uses this to avoid false positives.
        /// </summary>
        public bool IsMainCanvasPaintExpected
        {
            get
            {
                return IsGameOn && IsMainCanvasOn && RefreshScreen && !IsResizing
                    && MainCanvasView.ThreadSafeIsVisible && !LoadingGrid.ThreadSafeIsVisible;
            }
        }

        /* A gesture that ends without a release leaves no pending press: the hold-to-move
           and long-tap timers stop once the saved event is null */
        private void ResetMainCanvasTouchState()
        {
            TouchDictionary.Clear();
            _touchMoved = false;
            _savedSender = null;
            _savedEventArgs = null;
            _touchWithinSkillButton = false;
            _touchWithinPoleButton = false;
            _touchWithinPrevWepButton = false;
            _touchWithinMonsterButton = false;
            _touchWithinEffectsButton = false;
            _touchWithinHealthOrb = false;
            _touchWithinManaOrb = false;
            _touchWithinStatusBar = false;
            _touchWithinPet = 0;
            _touchWithinYouButton = false;
            _touchWithinContextButton = 0;
            _touchWithinButtonDeadZone = false;
            _touchWithinDashboardToggle = false;
            _touchWithinDashboardLogToggle = false;
        }

        public void SetZoomNormal()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            MapFontSize = DefaultMapFontSize;
        }

        public void SetZoomNormalInCurrentMode()
        {
            if (ZoomAlternateMode)
                MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
            else if (ZoomMiniMode)
                MapFontMiniRelativeSize = 1.0f;
            else
                MapFontSize = DefaultMapFontSize;
        }

        public void ZoomIn()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            ZoomInOutInCurrentMode(false, false);
        }

        public void ZoomOut()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            ZoomInOutInCurrentMode(true, false);
        }

        public void ZoomInOutInCurrentMode(bool isOut, bool isSmallChange)
        {
            bool isMeta = isSmallChange;
            float canvaswidth;
            float canvasheight;
            lock (_savedCanvasLock)
            {
                canvaswidth = _savedCanvasWidth;
                canvasheight = _savedCanvasHeight;
            }
            if (canvaswidth <= 0 || canvasheight <= 0)
                return;

            if (ZoomMiniMode)
            {
                SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                float ratio = !isOut ? (1 + (isMeta ? 0.001f : 0.01f)) : 1 / (1 + (isMeta ? 0.001f : 0.01f));
                AdjustZoomByRatio(ratio, point, point, point);
            }
            else
            {
                float multiplier = isOut ? -1.0f : 1.0f;
                float newfontsize;
                if (ZoomAlternateMode)
                    newfontsize = MapFontAlternateSize + multiplier * (isMeta ? 0.001f : 0.01f) * DefaultMapFontSize;
                else
                    newfontsize = MapFontSize + multiplier * (isMeta ? 0.001f : 0.01f) * DefaultMapFontSize;

                SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                SetZoomFontSize(newfontsize, point, point, point);
            }
            MapFontShowPercentageDecimal = isMeta;
        }

        public void SetZoomMini()
        {
            if (!ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
        }
        /* Leaves minimap mode without touching the normal-mode map font size */
        public void ExitZoomMini()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
        }
        public void SetZoomHalf()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (!ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
        }
    }
}
