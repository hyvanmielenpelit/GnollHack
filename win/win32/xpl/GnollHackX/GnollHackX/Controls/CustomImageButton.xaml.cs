using SkiaSharp;
#if GNH_MAUI
using Microsoft.Maui.Controls;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using GnollHackX;
#else
using SkiaSharp.Views.Forms;
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;

#if GNH_MAUI
namespace GnollHackM
#else
namespace GnollHackX.Controls
#endif
{
    public partial class CustomImageButton : ContentView
    {
        public CustomImageButton()
        {
            InitializeComponent();
            customCanvasView.InvalidateSurface();
            TextColor = TextColor;
            customButton.Pressed += (object sender, EventArgs args) =>
            {
                IsPressed = true;
                if (UseVaryingTextColors)
                    customButton.TextColor = !IsEnabled ? DisabledTextColor : SelectedTextColor; // (_isPressed is true) _isPressed ? SelectedTextColor : NormalTextColor;
                customCanvasView.InvalidateSurface();
                InvalidateFocusGlow();
            };
            customButton.Released += (object sender, EventArgs args) =>
            {
                IsPressed = false;
                if (UseVaryingTextColors)
                    customButton.TextColor = !IsEnabled ? DisabledTextColor : NormalTextColor; // (_isPressed is false) _isPressed ? SelectedTextColor : NormalTextColor;
                customCanvasView.InvalidateSurface();
                InvalidateFocusGlow();
            };
            customButton.Unfocused += (object sender, FocusEventArgs args) =>
            {
                IsPressed = false;
                if (UseVaryingTextColors)
                    customButton.TextColor = !IsEnabled ? DisabledTextColor : NormalTextColor; // (_isPressed is false) _isPressed ? SelectedTextColor : NormalTextColor;
                customCanvasView.InvalidateSurface();
                InvalidateFocusGlow();
            };
            customButton.SizeChanged += (object sender, EventArgs args) =>
            {
                customCanvasView.InvalidateSurface();
            };
#if WINDOWS || GNH_AVALONIA
            customCanvasView.HandlerChanged += CustomCanvasView_HandlerChanged;
            customCanvasView.HandlerChanging += CustomCanvasView_HandlerChanging;
            customButton.HandlerChanged += CustomButton_HandlerChanged;
            customButton.HandlerChanging += CustomButton_HandlerChanging;
#endif
        }


#if WINDOWS || GNH_AVALONIA
        private bool _isHoveringEnabled = true;
        private bool _isHovering = false;
#endif
#if WINDOWS
        private void CustomCanvasView_HandlerChanged(object sender, EventArgs args)
        {
            var canvas = customCanvasView.Handler?.PlatformView as SkiaSharp.Views.Windows.SKXamlCanvas;
            if (canvas != null)
            {
                canvas.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush();
                canvas.PointerEntered += Canvas_PointerEntered;
                canvas.PointerExited += Canvas_PointerExited;
                canvas.PointerCanceled += Canvas_PointerExited;
            }
        }

        private void CustomCanvasView_HandlerChanging(object sender, HandlerChangingEventArgs args)
        {
            var canvas = args.OldHandler?.PlatformView as SkiaSharp.Views.Windows.SKXamlCanvas;
            if (canvas != null)
            {
                canvas.PointerEntered -= Canvas_PointerEntered;
                canvas.PointerExited -= Canvas_PointerExited;
                canvas.PointerCanceled -= Canvas_PointerExited;
            }
        }

        private void CustomButton_HandlerChanged(object sender, EventArgs args)
        {
            var button = customButton.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Button;
            if (button != null)
            {
                button.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush();
                button.PointerEntered += Canvas_PointerEntered;
                button.PointerExited += Canvas_PointerExited;
                button.PointerCanceled += Canvas_PointerExited;
            }
        }

        private void CustomButton_HandlerChanging(object sender, HandlerChangingEventArgs args)
        {
            var button = args.OldHandler?.PlatformView as Microsoft.UI.Xaml.Controls.Button;
            if (button != null)
            {
                button.PointerEntered -= Canvas_PointerEntered;
                button.PointerExited -= Canvas_PointerExited;
                button.PointerCanceled -= Canvas_PointerExited;
            }
        }

        private void Canvas_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
            /* WinUI raises pointer events on the UI thread */
            _isHovering = true;
            customCanvasView.InvalidateSurface();
            TextColor = TextColor;
        }
        private void Canvas_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
            /* WinUI raises pointer events on the UI thread */
            _isHovering = false;
            customCanvasView.InvalidateSurface();
            TextColor = TextColor;
        }
#elif GNH_AVALONIA
        private void CustomCanvasView_HandlerChanged(object sender, EventArgs args)
        {
            var canvas = customCanvasView.Handler?.PlatformView as Avalonia.Input.InputElement;
            if (canvas != null)
            {
                canvas.PointerEntered += Canvas_PointerEntered;
                canvas.PointerExited += Canvas_PointerExited;
            }
        }

        private void CustomCanvasView_HandlerChanging(object sender, HandlerChangingEventArgs args)
        {
            var canvas = args.OldHandler?.PlatformView as Avalonia.Input.InputElement;
            if (canvas != null)
            {
                canvas.PointerEntered -= Canvas_PointerEntered;
                canvas.PointerExited -= Canvas_PointerExited;
            }
        }

        private void CustomButton_HandlerChanged(object sender, EventArgs args)
        {
            var button = customButton.Handler?.PlatformView as Avalonia.Input.InputElement;
            if (button != null)
            {
                button.PointerEntered += Canvas_PointerEntered;
                button.PointerExited += Canvas_PointerExited;
            }
        }

        private void CustomButton_HandlerChanging(object sender, HandlerChangingEventArgs args)
        {
            var button = args.OldHandler?.PlatformView as Avalonia.Input.InputElement;
            if (button != null)
            {
                button.PointerEntered -= Canvas_PointerEntered;
                button.PointerExited -= Canvas_PointerExited;
            }
        }

        private void Canvas_PointerEntered(object sender, Avalonia.Input.PointerEventArgs e)
        {
            e.Handled = true;
            /* Avalonia raises pointer events on the UI thread */
            _isHovering = true;
            customCanvasView.InvalidateSurface();
            TextColor = TextColor;
        }
        private void Canvas_PointerExited(object sender, Avalonia.Input.PointerEventArgs e)
        {
            e.Handled = true;
            /* Avalonia raises pointer events on the UI thread */
            _isHovering = false;
            customCanvasView.InvalidateSurface();
            TextColor = TextColor;
        }
#else
        private bool _isHoveringEnabled = false;
        private bool _isHovering = false;
#endif
        //private readonly object _isPressedLock = new object();
        private int _isPressed = 0;
        private bool IsPressed { get { return Interlocked.CompareExchange(ref _isPressed, 0, 0) != 0; } set { Interlocked.Exchange(ref _isPressed, value ? 1 : 0); } }

        /* While the gamepad is the active input, the gamepad focus replaces the pointer hover */
        private bool _gamepadFocused = false;
        private bool _gamepadLookActive = false;
        private bool IsHoverLook { get { return GHGamepadService.IsActive ? _gamepadFocused : _isHovering; } }

        public bool GamepadFocused
        {
            get { return _gamepadFocused; }
            set
            {
                bool active = GHGamepadService.IsActive;
                if (_gamepadFocused == value && _gamepadLookActive == active)
                    return;
                _gamepadFocused = value;
                _gamepadLookActive = active;
                TextColor = TextColor;
                customCanvasView.InvalidateSurface();
                UpdateFocusGlow();
            }
        }

        /* Created on the first gamepad focus; reaches ImageGlowExtent beyond the button, takes no input and shows
           only while the gamepad focus does */
        private CustomCanvasView _focusGlowView;

        /* The bitmap of the gamepad focus look: pressed or normal */
        private SKImage GamepadFocusBitmap
        {
            get { return UseVaryingBackgroundImages && IsPressed ? GHApp.ButtonSelectedBitmap : GHApp.ButtonNormalBitmap; }
        }

        private void UpdateFocusGlow()
        {
            bool show = _gamepadFocused && _gamepadLookActive;
            if (show && _focusGlowView == null)
            {
                _focusGlowView = new CustomCanvasView
                {
                    Margin = new Thickness(-GHGamepadFocusGlow.ImageGlowExtent),
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Fill,
                    InputTransparent = true,
                    EnableTouchEvents = false,
                    IsVisible = false
                };
                _focusGlowView.PaintSurface += FocusGlowView_PaintSurface;
                customGrid.Children.Insert(0, _focusGlowView);
            }
            if (_focusGlowView == null)
                return;
            _focusGlowView.IsVisible = show;
            if (show)
                _focusGlowView.InvalidateSurface();
        }

        private void InvalidateFocusGlow()
        {
            if (_focusGlowView != null && _focusGlowView.IsVisible)
                _focusGlowView.InvalidateSurface();
        }

        private void FocusGlowView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKImageInfo info = e.Info;
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear();
            if (!IsEnabled || _focusGlowView == null)
                return;
            SKImage bitmap = GamepadFocusBitmap;
            if (bitmap == null)
                return;
            float dpScale = _focusGlowView.Width > 0 ? info.Width / (float)_focusGlowView.Width : 1.0f;
            float pad = (float)Math.Ceiling(GHGamepadFocusGlow.ImageGlowExtent * dpScale);
            SKRect rect = new SKRect(pad, pad, info.Width - pad, info.Height - pad);
            if (rect.Width < 1 || rect.Height < 1)
                return;
            GHGamepadFocusGlow.DrawImageGlow(canvas, bitmap, rect, dpScale);
        }

        public void PerformClick()
        {
            if (IsEnabled)
                CustomButton_Clicked(this, EventArgs.Empty);
        }

        public event EventHandler Clicked;

        public static readonly BindableProperty ButtonRelativeWidthProperty = BindableProperty.Create(nameof(ButtonRelativeWidthProperty), typeof(double), typeof(CustomImageButton), 10.0 / 12.0);
        public static readonly BindableProperty NormalTextColorProperty = BindableProperty.Create(nameof(NormalTextColorProperty), typeof(Color), typeof(CustomImageButton), GHColors.White);
        public static readonly BindableProperty SelectedTextColorProperty = BindableProperty.Create(nameof(SelectedTextColorProperty), typeof(Color), typeof(CustomImageButton), GHColors.White);
        public static readonly BindableProperty DisabledTextColorProperty = BindableProperty.Create(nameof(DisabledTextColorProperty), typeof(Color), typeof(CustomImageButton), GHColors.Gray);
        public static readonly BindableProperty TextColorProperty = BindableProperty.Create(nameof(TextColorProperty), typeof(Color), typeof(CustomImageButton), GHColors.White, propertyChanged: OnTextColorChanged);
        public static readonly BindableProperty UseVaryingTextColorsProperty = BindableProperty.Create(nameof(UseVaryingTextColorsProperty), typeof(bool), typeof(CustomImageButton), false);
        public static readonly BindableProperty UseVaryingBackgroundImagesProperty = BindableProperty.Create(nameof(UseVaryingBackgroundImages), typeof(bool), typeof(CustomImageButton), true);

        private static void OnTextColorChanged(BindableObject bindable, object oldValue, object newValue)
        {
            CustomImageButton cib = bindable as CustomImageButton;
            if (cib != null && newValue is Color)
            {
                Color newColor = (Color)newValue;
                cib.customButton.TextColor = cib._isHoveringEnabled && (!cib.IsHoverLook || !cib.IsEnabled) ? UIUtils.NonHoveringColorAdjustment(newColor, true) : UIUtils.HoveringColorAdjustment(newColor, true);
            }
        }

        public double ButtonRelativeWidth
        {
            get => (double)GetValue(CustomImageButton.ButtonRelativeWidthProperty);
            set => SetValue(CustomImageButton.ButtonRelativeWidthProperty, value);
        }
        public Color TextColor
        {
            get { return (Color)GetValue(TextColorProperty); }
            set 
            { 
                SetValue(TextColorProperty, value);
                customButton.TextColor = _isHoveringEnabled && (!IsHoverLook || !IsEnabled) ? UIUtils.NonHoveringColorAdjustment(value, true) : UIUtils.HoveringColorAdjustment(value, true);
            }
        }
        public Color NormalTextColor
        {
            get { return (Color)GetValue(NormalTextColorProperty); }
            set { SetValue(NormalTextColorProperty, value); }
        }
        public Color SelectedTextColor
        {
            get { return (Color)GetValue(SelectedTextColorProperty); }
            set { SetValue(SelectedTextColorProperty, value); }
        }
        public Color DisabledTextColor
        {
            get { return (Color)GetValue(DisabledTextColorProperty); }
            set { SetValue(DisabledTextColorProperty, value); }
        }
        public string Text
        {
            get { return (string)customButton.GetValue(Button.TextProperty); }
            set { customButton.SetValue(Button.TextProperty, value); }
        }
        public string FontFamily
        {
            get => (string)customButton.GetValue(Button.FontFamilyProperty);
            set { customButton.SetValue(Button.FontFamilyProperty, value); }
        }
        public double FontSize
        {
            get => (double)customButton.GetValue(Button.FontSizeProperty);
            set { customButton.SetValue(Button.FontSizeProperty, value); }
        }
        /* The inner button, which holds FontSize */
        public BindableObject FontSizeOwner
        {
            get { return customButton; }
        }
        public new double WidthRequest
        {
            get { return (double)GetValue(CustomImageButton.WidthRequestProperty); }
            set { SetValue(CustomImageButton.WidthRequestProperty, value); customGrid.WidthRequest = value; customCanvasView.WidthRequest = value; customButton.WidthRequest = value * ButtonRelativeWidth; customCanvasView.InvalidateSurface(); }
        }
        public new double HeightRequest
        {
            get { return (double)GetValue(CustomImageButton.HeightRequestProperty); }
            set { SetValue(CustomImageButton.HeightRequestProperty, value); customGrid.HeightRequest = value; customCanvasView.HeightRequest = value; customButton.HeightRequest = value; customCanvasView.InvalidateSurface(); }
        }

        private readonly object _propertyLock = new object();
        public new bool IsEnabled
        {
            get { lock (_propertyLock) { return (bool)GetValue(CustomImageButton.IsEnabledProperty); } }
            set 
            {
                lock (_propertyLock) 
                { 
                    SetValue(CustomImageButton.IsEnabledProperty, value);
                }
                customGrid.IsEnabled = value;
                if (UseVaryingTextColors)
                {
                    TextColor = !value ? DisabledTextColor : IsPressed ? SelectedTextColor : NormalTextColor;
                }
                customCanvasView.InvalidateSurface();
                InvalidateFocusGlow();
            }
        }
        public bool UseVaryingTextColors
        {
            get { lock (_propertyLock) { return (bool)GetValue(CustomImageButton.UseVaryingTextColorsProperty); } }
            set 
            { 
                lock (_propertyLock) 
                { 
                    SetValue(CustomImageButton.UseVaryingTextColorsProperty, value); 
                } 
                if (value) 
                { 
                    TextColor = !IsEnabled ? DisabledTextColor : IsPressed ? SelectedTextColor : NormalTextColor; 
                } 
            }
        }
        public bool UseVaryingBackgroundImages
        {
            get { lock (_propertyLock) { return (bool)GetValue(CustomImageButton.UseVaryingBackgroundImagesProperty); } }
            set 
            {
                lock (_propertyLock) 
                { 
                    SetValue(CustomImageButton.UseVaryingBackgroundImagesProperty, value); 
                } 
                customCanvasView.InvalidateSurface(); 
            }
        }


        private void CustomButton_Clicked(object sender, EventArgs e)
        {
            GHApp.AddSentryBreadcrumb("CustomImageButton: " + Text, GHConstants.SentryGnollHackButtonClickCategoryName);
            Clicked?.Invoke(this, e);
        }

        private void CustomCanvasView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKImageInfo info = e.Info;
            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = info.Width; // customCanvasView.CanvasSize.Width;
            float canvasheight = info.Height; // customCanvasView.CanvasSize.Height;
            bool gamepadFocusLook = _gamepadFocused && GHGamepadService.IsActive && IsEnabled;
#if WINDOWS || GNH_AVALONIA
            SKImage targetBitmap = gamepadFocusLook ? GamepadFocusBitmap : !UseVaryingBackgroundImages ? GHApp.ButtonNormalBitmap : IsPressed && IsEnabled ? GHApp.ButtonSelectedBitmap : IsHoverLook && IsEnabled ? GHApp.ButtonNormalBitmap : GHApp.ButtonDisabledBitmap;
#else
            SKImage targetBitmap = gamepadFocusLook ? GamepadFocusBitmap : !UseVaryingBackgroundImages ? GHApp.ButtonNormalBitmap : !IsEnabled ? GHApp.ButtonDisabledBitmap : IsPressed ? GHApp.ButtonSelectedBitmap : GHApp.ButtonNormalBitmap;
#endif
            if (targetBitmap == null)
                return;
            canvas.Clear();
            SKRect sourcerect = new SKRect(0, 0, targetBitmap.Width, targetBitmap.Height);
            SKRect targetrect = new SKRect(0, 0, canvaswidth, canvasheight);
            using (SKPaint paint = new SKPaint() )
            {
#if !GNH_MAUI
                paint.FilterQuality = SKFilterQuality.High;
#endif
                /* The gamepad focus brightens the bitmap; the pressed bitmap is shown as is */
                if (gamepadFocusLook && targetBitmap != GHApp.ButtonSelectedBitmap)
                    paint.ColorFilter = GHGamepadFocusGlow.FocusedImageColorFilter;
                canvas.DrawImage(targetBitmap, sourcerect, targetrect,
#if GNH_MAUI
                    new SKSamplingOptions(SKFilterMode.Linear),
#endif
                    paint);
            }
        }
    }
}