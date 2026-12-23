using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;


#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace GnollHackM
#else
using SkiaSharp.Views.Forms;
using Xamarin.Forms;
using Xamarin.Essentials;

namespace GnollHackX
#endif
{
    public struct CarouselBitmap
    {
        public string ResourcePath;
        public SKImage Bitmap;
        public TextAlignment HorizontalFitAlignment;
        public TextAlignment VerticalFitAlignment;

        public CarouselBitmap(string resourcePath, TextAlignment hAlign, TextAlignment vAlign)
        {
            ResourcePath = resourcePath;
            HorizontalFitAlignment = hAlign;
            VerticalFitAlignment = vAlign;
            Bitmap = null;
        }
    }

    public class ImageCarousel : SKCanvasView
    {
        public static readonly BindableProperty FPSDebugProperty =
            BindableProperty.Create(nameof(FPSDebug), typeof(bool), typeof(ImageCarousel), false);

        public bool FPSDebug
        {
            get => (bool)GetValue(FPSDebugProperty);
            set => SetValue(FPSDebugProperty, value);
        }

        private readonly System.Diagnostics.Stopwatch _fpsStopwatch = new System.Diagnostics.Stopwatch();
        private int _frameCount = 0;
        private double _fps = 0;
        private double _lastFpsUpdateTime = 0;

        public ImageCarousel() : base()
        {
            PaintSurface += Base_PaintSurface;
        }

        CarouselBitmap[] _caruselBitmaps = new CarouselBitmap[]
        {
            new CarouselBitmap(GHApp.AppResourceName + ".Assets.main-menu-ranger.jpg", TextAlignment.Center, TextAlignment.Center),
            new CarouselBitmap(GHApp.AppResourceName + ".Assets.main-menu-dwarf.jpg", TextAlignment.Center, TextAlignment.Center),
            new CarouselBitmap(GHApp.AppResourceName + ".Assets.main-menu-gnoll.jpg", TextAlignment.Center, TextAlignment.Center),
        };

        private bool _inited = false;
        public void Init()
        {
            if (_inited)
                return;

            Assembly assembly = GetType().GetTypeInfo().Assembly;
            for (int i = 0; i < _caruselBitmaps.Length; i++)
            {
                using (Stream stream = assembly.GetManifestResourceStream(_caruselBitmaps[i].ResourcePath))
                {
                    if (stream != null)
                    {
                        SKBitmap res = SKBitmap.Decode(stream);
                        res.SetImmutable();
                        _caruselBitmaps[i].Bitmap = SKImage.FromBitmap(res);
                        if (_caruselBitmaps[i].Bitmap != null)
                            GHApp.AddUsedBitmapBytes(_caruselBitmaps[i].Bitmap.Info.BytesSize64);
                    }
                }
            }

            _inited = true; 
        }

        public void ShutDown()
        {
            if (_inited)
            {
                Stop();
                for (int i = 0; i < _caruselBitmaps.Length; i++)
                {
                    if (_caruselBitmaps[i].Bitmap != null)
                    {
                        GHApp.AddUsedBitmapBytes(-1L * _caruselBitmaps[i].Bitmap.Info.BytesSize64);
                        _caruselBitmaps[i].Bitmap.Dispose();
                        _caruselBitmaps[i].Bitmap = null;
                    }
                }
                _inited = false;
            }
        }

        public readonly long _refreshFrequency = (long)UIUtils.GetGeneralAnimationFrequency();
        public const long _slideDurationInMilliseconds = 15000;
        public const long _transitionDurationInMilliseconds = 3000;

        //private readonly object _counterValueLock = new object();
        private long _counterValue;
        public long CounterValue { get { return Interlocked.CompareExchange(ref _counterValue, 0L, 0L); } set { Interlocked.Exchange(ref _counterValue, value); } }

        //private readonly object _timerIsOnLock = new object();
        private int _timerIsOn = 0;
        public bool CheckTimerOnAndSetTrue { get { return Interlocked.Exchange(ref _timerIsOn, 1) != 0; } } // lock (_timerIsOnLock) { bool oldValue = _timerIsOn; _timerIsOn = true; return oldValue; }
        public bool TimerIsOn { get { return Interlocked.CompareExchange(ref _timerIsOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _timerIsOn, value ? 1 : 0); } }
        /* Each timer started by Play keeps its generation and stops once a newer timer exists, so a Stop
           followed by Play within one tick does not leave two timers running */
        private int _timerGeneration = 0;
        private bool IsCurrentTimer(int generation) { return TimerIsOn && generation == Interlocked.CompareExchange(ref _timerGeneration, 0, 0); }
        public void Play()
        {
            if (!_inited)
                Init();

            if (FPSDebug)
            {
                _fpsStopwatch.Restart();
                _lastFpsUpdateTime = 0;
                _frameCount = 0;
                _fps = 0;
            }

            InvalidateSurface();
            if(!CheckTimerOnAndSetTrue)
            {
                int generation = Interlocked.Increment(ref _timerGeneration);
#if GNH_MAUI
                    var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                    timer.Interval = TimeSpan.FromSeconds(1.0 / _refreshFrequency);
                    timer.IsRepeating = true;
                    timer.Tick += (s, e) => { if (IsCurrentTimer(generation)) DoIncrementCounter(); else timer.Stop(); };
                    timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / _refreshFrequency), () =>
                {
                    if (!IsCurrentTimer(generation))
                        return false;
                    DoIncrementCounter();
                    return true;
                });
#endif
            }
        }

        private void DoIncrementCounter()
        {
            /* Only caller is the animation timer tick, which runs on the UI thread */
            long counter = Interlocked.Increment(ref _counterValue);
            if (counter == long.MaxValue)
            {
                Interlocked.Exchange(ref _counterValue, 0);
                counter = 0;
            }
            //lock (_counterValueLock)
            //{
            //    _counterValue++;
            //    if (_counterValue >= (long)int.MaxValue)
            //        _counterValue = 0;
            //    counter = _counterValue;
            //}
            byte alpha = GetSecondBitmapAlpha(counter);
            byte prevalpha = GetSecondBitmapAlpha(counter - 1);
            if (alpha > 0 || prevalpha > 0 || FPSDebug)
                InvalidateSurface();
        }

        public void Stop()
        {
            TimerIsOn = false;
            if (FPSDebug)
            {
                _fpsStopwatch.Stop();
            }
        }

        private void UpdateCarousel()
        {
            InvalidateSurface();
        }

        private double _currentWidth = 0;
        private double _currentHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentWidth || height != _currentHeight)
            {
                _currentWidth = width;
                _currentHeight = height;
                UpdateCarousel();
            }
        }

        /* Paints even while stopped: after a size change the surface starts empty */
        private void Base_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (FPSDebug)
            {
                if (!_fpsStopwatch.IsRunning)
                {
                    _fpsStopwatch.Start();
                    _lastFpsUpdateTime = 0;
                    _frameCount = 0;
                }

                double currentTime = _fpsStopwatch.Elapsed.TotalSeconds;
                _frameCount++;
                double elapsed = currentTime - _lastFpsUpdateTime;
                if (elapsed >= 0.5)
                {
                    _fps = _frameCount / elapsed;
                    _frameCount = 0;
                    _lastFpsUpdateTime = currentTime;
                }
            }

            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = info.Width;
            float canvasheight = info.Height;

            canvas.Clear();

            int cnt = _caruselBitmaps.Length;
            if (cnt > 0)
            {
                SKRect sourceRect, targetRect;
                float source_width, source_height;
                float target_x, target_y, target_width, target_height;
                float scale_x, scale_y, scale;
                TextAlignment halign;
                TextAlignment valign;
                using (SKPaint bmpPaint = new SKPaint())
                {
                    int idx = GetFirstBitmapIndex();
                    if(_caruselBitmaps[idx].Bitmap != null)
                    {
                        source_width = (float)Math.Max(1, _caruselBitmaps[idx].Bitmap.Width);
                        source_height = (float)Math.Max(1, _caruselBitmaps[idx].Bitmap.Height);
                        sourceRect = new SKRect(0, 0, source_width, source_height);
                        scale_x = canvaswidth / source_width;
                        scale_y = canvasheight / source_height;
                        scale = Math.Max(scale_x, scale_y);
                        target_width = scale * source_width;
                        target_height = scale * source_height;
                        halign = _caruselBitmaps[idx].HorizontalFitAlignment;
                        valign = _caruselBitmaps[idx].VerticalFitAlignment;
                        switch (halign)
                        {
                            case TextAlignment.Start:
                                target_x = 0;
                                break;
                            default:
                            case TextAlignment.Center:
                                target_x = (canvaswidth - target_width) / 2;
                                break;
                            case TextAlignment.End:
                                target_x = (canvaswidth - target_width);
                                break;
                        }
                        switch (valign)
                        {
                            case TextAlignment.Start:
                                target_y = 0;
                                break;
                            default:
                            case TextAlignment.Center:
                                target_y = (canvasheight - target_height) / 2;
                                break;
                            case TextAlignment.End:
                                target_y = (canvasheight - target_height);
                                break;
                        }
                        targetRect = new SKRect(target_x, target_y, target_x + target_width, target_y + target_height);
                        canvas.DrawImage(_caruselBitmaps[idx].Bitmap, sourceRect, targetRect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , bmpPaint);

                        if (cnt > 1)
                        {
                            byte alpha = GetSecondBitmapAlpha(CounterValue);
                            if (alpha > 0)
                            {
                                int idx2 = GetSecondBitmapIndex();
                                if (_caruselBitmaps[idx2].Bitmap != null)
                                {
                                    source_width = (float)Math.Max(1, _caruselBitmaps[idx2].Bitmap.Width);
                                    source_height = (float)Math.Max(1, _caruselBitmaps[idx2].Bitmap.Height);
                                    sourceRect = new SKRect(0, 0, source_width, source_height);
                                    scale_x = canvaswidth / source_width;
                                    scale_y = canvasheight / source_height;
                                    scale = Math.Max(scale_x, scale_y);
                                    target_width = scale * source_width;
                                    target_height = scale * source_height;
                                    halign = _caruselBitmaps[idx2].HorizontalFitAlignment;
                                    valign = _caruselBitmaps[idx2].VerticalFitAlignment;
                                    switch (halign)
                                    {
                                        case TextAlignment.Start:
                                            target_x = 0;
                                            break;
                                        default:
                                        case TextAlignment.Center:
                                            target_x = (canvaswidth - target_width) / 2;
                                            break;
                                        case TextAlignment.End:
                                            target_x = (canvaswidth - target_width);
                                            break;
                                    }
                                    switch (valign)
                                    {
                                        case TextAlignment.Start:
                                            target_y = 0;
                                            break;
                                        default:
                                        case TextAlignment.Center:
                                            target_y = (canvasheight - target_height) / 2;
                                            break;
                                        case TextAlignment.End:
                                            target_y = (canvasheight - target_height);
                                            break;
                                    }
                                    targetRect = new SKRect(target_x, target_y, target_x + target_width, target_y + target_height);

                                    byte oldalpha = bmpPaint.Color.Alpha;
                                    bmpPaint.Color = bmpPaint.Color.WithAlpha(alpha);
                                    canvas.DrawImage(_caruselBitmaps[idx2].Bitmap, sourceRect, targetRect
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    , bmpPaint);
                                    bmpPaint.Color = bmpPaint.Color.WithAlpha(oldalpha);
                                }
                            }
                        }
                    }
                }
            }
            if (FPSDebug)
            {
                using (GHSkiaFontPaint textPaint = new GHSkiaFontPaint())
                {
                    textPaint.Color = SKColors.Red;
                    textPaint.TextSize = 24;
                    textPaint.Paint.IsAntialias = true;
                    string fpsText = $"FPS: {_fps:F1}";

                    SKRect textBounds = new SKRect();
                    textPaint.MeasureText(fpsText, ref textBounds);

                    using (SKPaint bgPaint = new SKPaint())
                    {
                        bgPaint.Color = new SKColor(0, 0, 0, 180);
                        float rectLeft = 10;
                        float rectTop = 10;
                        float rectRight = rectLeft + textBounds.Width + 20;
                        float rectBottom = rectTop + textBounds.Height + 15;
                        canvas.DrawRect(new SKRect(rectLeft, rectTop, rectRight, rectBottom), bgPaint);
                    }

                    float textX = 20;
                    float textY = 10 + Math.Abs(textBounds.Height) + 5;
                    textPaint.DrawTextOnCanvas(canvas, fpsText, textX, textY);
                }
            }
        }

        private int GetFirstBitmapIndex()
        {
            int cnt = _caruselBitmaps.Length;
            if(cnt == 0)
                return 0;
            long idx = CounterValue * 1000 / (_slideDurationInMilliseconds * _refreshFrequency);
            return (int)idx % cnt;
        }

        private int GetSecondBitmapIndex()
        {
            int cnt = _caruselBitmaps.Length;
            if (cnt == 0)
                return 0;
            long firstidx = GetFirstBitmapIndex();
            return (int)(firstidx + 1) % cnt;
        }

        private byte GetSecondBitmapAlpha(long counter)
        {
            long slidedurationinticks = (_slideDurationInMilliseconds * _refreshFrequency) / 1000;
            long transitiondurationinticks = (_transitionDurationInMilliseconds * _refreshFrequency) / 1000;
            long countercycleticks = counter % slidedurationinticks;
            double opacity = Math.Min(1.0, (double)Math.Max(0, transitiondurationinticks - (slidedurationinticks - countercycleticks)) / (double)transitiondurationinticks);
            return (byte)(255.0 * opacity);
        }
    }
}
