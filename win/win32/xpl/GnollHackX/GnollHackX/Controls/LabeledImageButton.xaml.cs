using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;

namespace GnollHackX.Controls
#endif
{
    public partial class LabeledImageButton : ContentView, IThreadSafeView, IGHScreenScaledView
    {
        public static readonly BindableProperty LblTextProperty = BindableProperty.Create(nameof(LblText), typeof(string), typeof(LabeledImageButton), string.Empty);
        public static readonly BindableProperty LblFontSizeProperty = BindableProperty.Create(nameof(LblFontSize), typeof(double), typeof(LabeledImageButton), 9.0);
        public static readonly BindableProperty LblFontFamilyProperty = BindableProperty.Create(nameof(LblFontFamily), typeof(string), typeof(LabeledImageButton), "LatoRegular");
        public static readonly BindableProperty LblFontColorProperty = BindableProperty.Create(nameof(LblFontColor), typeof(Color), typeof(LabeledImageButton), GHColors.White);
        public static readonly BindableProperty ImgSourcePathProperty = BindableProperty.Create(nameof(ImgSourcePath), typeof(string), typeof(LabeledImageButton), string.Empty);
        public static readonly BindableProperty ImgHighFilterQualityProperty = BindableProperty.Create(nameof(ImgHighFilterQuality), typeof(bool), typeof(LabeledImageButton), false);
        public static readonly BindableProperty GridWidthProperty = BindableProperty.Create(nameof(GridWidth), typeof(double), typeof(LabeledImageButton), 50.0);
        public static readonly BindableProperty GridHeightProperty = BindableProperty.Create(nameof(GridHeight), typeof(double), typeof(LabeledImageButton), 60.0);
        public static readonly BindableProperty GridMarginProperty = BindableProperty.Create(nameof(GridMargin), typeof(Thickness), typeof(LabeledImageButton), new Thickness());
        public static readonly BindableProperty ImgWidthProperty = BindableProperty.Create(nameof(ImgWidth), typeof(double), typeof(LabeledImageButton), 50.0);
        public static readonly BindableProperty ImgHeightProperty = BindableProperty.Create(nameof(ImgHeight), typeof(double), typeof(LabeledImageButton), 50.0);
        public static readonly BindableProperty BtnLetterProperty = BindableProperty.Create(nameof(BtnLetter), typeof(char), typeof(LabeledImageButton), (char)0);
        public static readonly BindableProperty BtnMetaProperty = BindableProperty.Create(nameof(BtnMeta), typeof(bool), typeof(LabeledImageButton), false);
        public static readonly BindableProperty BtnCtrlProperty = BindableProperty.Create(nameof(BtnCtrl), typeof(bool), typeof(LabeledImageButton), false);
        public static readonly BindableProperty BtnCommandProperty = BindableProperty.Create(nameof(BtnCommand), typeof(int), typeof(LabeledImageButton), 0);
        public static readonly BindableProperty ShortcutTextProperty = BindableProperty.Create(nameof(ShortcutText), typeof(string), typeof(LabeledImageButton), string.Empty);
        public static readonly BindableProperty ShortcutFontSizeProperty = BindableProperty.Create(nameof(ShortcutFontSize), typeof(double), typeof(LabeledImageButton), 9.0);
        public static readonly BindableProperty ShortcutFontFamilyProperty = BindableProperty.Create(nameof(ShortcutFontFamily), typeof(string), typeof(LabeledImageButton), "LatoRegular");
        public static readonly BindableProperty ShortcutFontColorProperty = BindableProperty.Create(nameof(ShortcutFontColor), typeof(Color), typeof(LabeledImageButton), GHColors.Gray);
        public static readonly BindableProperty IsShortcutVisibleProperty = BindableProperty.Create(nameof(IsShortcutVisible), typeof(bool), typeof(LabeledImageButton), false);
        public static readonly BindableProperty IsCommandMappingEnabledProperty = BindableProperty.Create(nameof(IsCommandMappingEnabled), typeof(bool), typeof(LabeledImageButton), true);

        public event EventHandler<EventArgs> BtnClicked;
        public char BtnLetter
        {
            get => (char)GetValue(LabeledImageButton.BtnLetterProperty);
            set => SetValue(LabeledImageButton.BtnLetterProperty, value);
        }
        public bool BtnMeta
        {
            get => (bool)GetValue(LabeledImageButton.BtnMetaProperty);
            set => SetValue(LabeledImageButton.BtnMetaProperty, value);
        }
        public bool BtnCtrl
        {
            get => (bool)GetValue(LabeledImageButton.BtnCtrlProperty);
            set => SetValue(LabeledImageButton.BtnCtrlProperty, value);
        }
        public int BtnCommand
        {
            get => (int)GetValue(LabeledImageButton.BtnCommandProperty);
            set => SetValue(LabeledImageButton.BtnCommandProperty, value);
        }

        public string LblText
        {
            get => (string)GetValue(LabeledImageButton.LblTextProperty);
            set => SetValue(LabeledImageButton.LblTextProperty, value);
        }
        public double LblFontSize
        {
            get => (double)GetValue(LabeledImageButton.LblFontSizeProperty);
            set => SetValue(LabeledImageButton.LblFontSizeProperty, value);
        }
        public string LblFontFamily
        {
            get => (string)GetValue(LabeledImageButton.LblFontFamilyProperty);
            set => SetValue(LabeledImageButton.LblFontFamilyProperty, value);
        }
        public Color LblFontColor
        {
            get => (Color)GetValue(LabeledImageButton.LblFontColorProperty);
            set => SetValue(LabeledImageButton.LblFontColorProperty, value);
        }

        public string ShortcutText
        {
            get => (string)GetValue(LabeledImageButton.ShortcutTextProperty);
            set => SetValue(LabeledImageButton.ShortcutTextProperty, value);
        }
        public double ShortcutFontSize
        {
            get => (double)GetValue(LabeledImageButton.ShortcutFontSizeProperty);
            set => SetValue(LabeledImageButton.ShortcutFontSizeProperty, value);
        }
        public string ShortcutFontFamily
        {
            get => (string)GetValue(LabeledImageButton.ShortcutFontFamilyProperty);
            set => SetValue(LabeledImageButton.ShortcutFontFamilyProperty, value);
        }
        public Color ShortcutFontColor
        {
            get => (Color)GetValue(LabeledImageButton.ShortcutFontColorProperty);
            set => SetValue(LabeledImageButton.ShortcutFontColorProperty, value);
        }
        public bool IsShortcutVisible
        {
            get => (bool)GetValue(LabeledImageButton.IsShortcutVisibleProperty);
            set => SetValue(LabeledImageButton.IsShortcutVisibleProperty, value);
        }
        public bool IsCommandMappingEnabled
        {
            get => (bool)GetValue(LabeledImageButton.IsCommandMappingEnabledProperty);
            set => SetValue(LabeledImageButton.IsCommandMappingEnabledProperty, value);
        }
        public string ImgSourcePath
        {
            get => (string)GetValue(LabeledImageButton.ImgSourcePathProperty);
            set => SetValue(LabeledImageButton.ImgSourcePathProperty, value); 
        }
        public double ImgWidth
        {
            get => (double)GetValue(LabeledImageButton.ImgWidthProperty);
            set => SetValue(LabeledImageButton.ImgWidthProperty, value);
        }
        public double ImgHeight
        {
            get => (double)GetValue(LabeledImageButton.ImgHeightProperty);
            set => SetValue(LabeledImageButton.ImgHeightProperty, value);
        }
        public bool ImgHighFilterQuality
        {
            get => (bool)GetValue(LabeledImageButton.ImgHighFilterQualityProperty);
            set => SetValue(LabeledImageButton.ImgHighFilterQualityProperty, value);
        }

        public double GridWidth
        {
            get => (double)GetValue(LabeledImageButton.GridWidthProperty);
            set => SetValue(LabeledImageButton.GridWidthProperty, value);
        }
        public double GridHeight
        {
            get => (double)GetValue(LabeledImageButton.GridHeightProperty);
            set => SetValue(LabeledImageButton.GridHeightProperty, value);
        }
        public Thickness GridMargin
        {
            get => (Thickness)GetValue(LabeledImageButton.GridMarginProperty);
            set => SetValue(LabeledImageButton.GridMarginProperty, value);
        }

        /* The inner views take their sizes from these properties */
        public void ConfigureScreenScaling(GHPageScaler scaler)
        {
            scaler.Skip(ViewGrid);
            scaler.Track(Padding, v => Padding = v);
            scaler.Track(LblFontSize, v => LblFontSize = v);
            scaler.Track(ShortcutFontSize, v => ShortcutFontSize = v);
            scaler.Track(ImgWidth, v => ImgWidth = v);
            scaler.Track(ImgHeight, v => ImgHeight = v);
            scaler.Track(GridWidth, v => GridWidth = v);
            scaler.Track(GridHeight, v => GridHeight = v);
            scaler.Track(GridMargin, v => GridMargin = v);
        }

        public int GHCommand
        {
            get
            {
                return ViewButton.GHCommand;
            }
        }
        public char MappedBtnLetter
        {
            get => IsCommandMappingEnabled ? ViewButton.MappedLetter : ViewButton.Letter;
        }
        public bool MappedBtnMeta
        {
            get => IsCommandMappingEnabled ? ViewButton.MappedMeta : ViewButton.ApplyMeta;
        }
        public bool MappedBtnCtrl
        {
            get => IsCommandMappingEnabled ? ViewButton.MappedCtrl : ViewButton.ApplyCtrl;
        }
        public int MappedBtnCommand
        {
            get => IsCommandMappingEnabled ? ViewButton.MappedRawCommand : ViewButton.RawCommand;
        }
        public int MappedGHCommand
        {
            get => IsCommandMappingEnabled ? ViewButton.MappedGHCommand : ViewButton.GHCommand;
        }

        public bool LargerFont { get; set; }
        public int LandscapeButtonsInRow { get; set; } = 0;
        public int PortraitButtonsInRow { get; set; } = 0;

        /* rowWidthReduction narrows the width the button's row is divided into; see UIUtils.CalculateButtonSideWidth */
        public void SetSideSize(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, bool showShortcuts, int stoneButtonRows, float inverseCanvasScale, float customScale, double rowWidthReduction = 0)
        {
            double imgsidewidth, imgsideheight, fontsize, gridsidewidth, gridsideheight;
            CalculateGridSize(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, showShortcuts, stoneButtonRows, inverseCanvasScale, customScale,
                LandscapeButtonsInRow, PortraitButtonsInRow, LargerFont, rowWidthReduction, out imgsidewidth, out imgsideheight, out fontsize, out gridsidewidth, out gridsideheight);

            LblFontSize = fontsize;
            ShortcutFontSize = fontsize * GHConstants.KeyboardShortcutRelativeFontSize;
            IsShortcutVisible = showShortcuts;
            ShortcutText = GHUtils.ConstructShortcutText(this);
            GridWidth = gridsidewidth;
            GridHeight = gridsideheight;
            ImgWidth = imgsidewidth;
            ImgHeight = imgsideheight;
            //if(ImgSourcePath != null && ImgSourcePath != "")
            //    ViewImage.Source = ImageSource.FromResource(ImgSourcePath);
        }

        /* The sizes SetSideSize gives a button with these row settings; fontSize is the label's font size */
        public static void CalculateGridSize(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, bool showShortcuts, int stoneButtonRows, float inverseCanvasScale, float customScale,
            int landscapeButtonsInRow, int portraitButtonsInRow, bool largerFont, double rowWidthReduction,
            out double imgSideWidth, out double imgSideHeight, out double fontSize, out double gridWidth, out double gridHeight)
        {
            double imgsidewidth = UIUtils.CalculateButtonSideWidth(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, stoneButtonRows, inverseCanvasScale, customScale, landscapeButtonsInRow, portraitButtonsInRow, false, showShortcuts, rowWidthReduction);
            double imgsideheight = imgsidewidth;
            double fontsize = 8.5 * imgsidewidth / 50.0;
            double fontsize_larger = 9.0 * imgsidewidth / 50.0;
            double gridsidewidth = imgsidewidth;
            double gridsideheight = imgsideheight + fontsize * (double)(showShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1.0f) + 2;
            double gridsideheight_larger = imgsideheight + fontsize_larger * (double)(showShortcuts ? GHConstants.TextRowMultiplierWithKeyboardShortcuts : 1.0f) + 2;

            imgSideWidth = imgsidewidth;
            imgSideHeight = imgsideheight;
            fontSize = largerFont ? fontsize_larger : fontsize;
            gridWidth = gridsidewidth;
            gridHeight = largerFont ? gridsideheight_larger : gridsideheight;
        }

        private double _threadSafeWidth = 0;
        private double _threadSafeHeight = 0;
        private double _threadSafeX = 0;
        private double _threadSafeY = 0;
        private int _threadSafeIsVisible = 1;

        private readonly object _propertyLock = new object();
        private Thickness _threadSafeMargin = new Thickness();
        WeakReference<IThreadSafeView> _threadSafeParent = null;

        public double ThreadSafeWidth { get { return Interlocked.CompareExchange(ref _threadSafeWidth, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeWidth, value); } }
        public double ThreadSafeHeight { get { return Interlocked.CompareExchange(ref _threadSafeHeight, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeHeight, value); } }
        public double ThreadSafeX { get { return Interlocked.CompareExchange(ref _threadSafeX, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeX, value); } }
        public double ThreadSafeY { get { return Interlocked.CompareExchange(ref _threadSafeY, 0.0, 0.0); } private set { Interlocked.Exchange(ref _threadSafeY, value); } }
        public bool ThreadSafeIsVisible { get { return Interlocked.CompareExchange(ref _threadSafeIsVisible, 0, 0) != 0; } private set { Interlocked.Exchange(ref _threadSafeIsVisible, value ? 1 : 0); } }
        public Thickness ThreadSafeMargin { get { lock (_propertyLock) { return _threadSafeMargin; } } private set { lock (_propertyLock) { _threadSafeMargin = value; } } }
        public WeakReference<IThreadSafeView> ThreadSafeParent { get { return Interlocked.CompareExchange(ref _threadSafeParent, null, null); } private set { Interlocked.Exchange(ref _threadSafeParent, value); } }

        private void LabeledImageButton_SizeChanged(object sender, EventArgs e)
        {
            ThreadSafeWidth = Width;
            ThreadSafeHeight = Height;
        }

        public void SetButtonFocus()
        {
            ViewButton.Focus();
        }

        public LabeledImageButton()
        {
            InitializeComponent();
            SizeChanged += LabeledImageButton_SizeChanged;
            PropertyChanged += LabeledImageButton_PropertyChanged;
            ThreadSafeWidth = Width;
            ThreadSafeHeight = Height;
            ThreadSafeX = X;
            ThreadSafeY = Y;
            ThreadSafeIsVisible = IsVisible;
            if (Parent == null || !(Parent is IThreadSafeView))
                ThreadSafeParent = null;
            else
                ThreadSafeParent = new WeakReference<IThreadSafeView>((IThreadSafeView)Parent);
            lock (_propertyLock)
            {
                _threadSafeMargin = Margin;
            }
            ViewButton.Clicked += ViewButton_Clicked;
#if WINDOWS
            ViewButton.HandlerChanged += (s, e) =>
            {
                if (ViewButton.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button)
                {
                    var platformView = ViewButton.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Button;
                    if (platformView != null)
                    {
                        platformView.PointerEntered += PlatformView_PointerEntered;
                        platformView.PointerExited += PlatformView_PointerExited;
                        platformView.PointerCanceled += PlatformView_PointerExited;
                        platformView.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush();
                    }
                }
            };
            ViewButton.HandlerChanging += (s, e) =>
            {
                if (e.OldHandler != null && e.NewHandler == null)
                {
                    if (e.OldHandler?.PlatformView is Microsoft.UI.Xaml.Controls.Button)
                    {
                        var platformView = e.OldHandler?.PlatformView as Microsoft.UI.Xaml.Controls.Button;
                        if (platformView != null)
                        {
                            platformView.PointerEntered -= PlatformView_PointerEntered;
                            platformView.PointerExited -= PlatformView_PointerExited;
                            platformView.PointerCanceled -= PlatformView_PointerExited;
                        }
                    }
                }
            };
#elif GNH_AVALONIA
            ViewButton.HandlerChanged += (s, e) =>
            {
                var platformView = ViewButton.Handler?.PlatformView as Avalonia.Input.InputElement;
                if (platformView != null)
                {
                    platformView.PointerEntered += PlatformView_PointerEntered;
                    platformView.PointerExited += PlatformView_PointerExited;
                }
            };
            ViewButton.HandlerChanging += (s, e) =>
            {
                if (e.OldHandler != null && e.NewHandler == null)
                {
                    var platformView = e.OldHandler?.PlatformView as Avalonia.Input.InputElement;
                    if (platformView != null)
                    {
                        platformView.PointerEntered -= PlatformView_PointerEntered;
                        platformView.PointerExited -= PlatformView_PointerExited;
                    }
                }
            };
#endif
        }

        /* Pointer hover and gamepad focus share the highlight; the gamepad focus also tints the background */
        private bool _pointerHover = false;
        private bool _gamepadFocused = false;

        public bool GamepadFocused
        {
            get { return _gamepadFocused; }
            set
            {
                if (_gamepadFocused == value)
                    return;
                _gamepadFocused = value;
                UpdateHighlight();
            }
        }

        private void UpdateHighlight()
        {
            ViewImage.IsHighlighted = _pointerHover || _gamepadFocused;
            ViewGrid.BackgroundColor = _gamepadFocused ? UIUtils.GamepadFocusBackgroundColor : GHColors.Transparent;
        }

        public void InvalidateSurface()
        {
            ViewImage.InvalidateSurface();
        }

        private void LabeledImageButton_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IsVisible))
            {
                ThreadSafeIsVisible = IsVisible;
            }
            else if (e.PropertyName == nameof(Width))
            {
                ThreadSafeWidth = Width;
            }
            else if (e.PropertyName == nameof(Height))
            {
                ThreadSafeHeight = Height;
            }
            else if (e.PropertyName == nameof(X))
            {
                ThreadSafeX = X;
            }
            else if (e.PropertyName == nameof(Y))
            {
                ThreadSafeY = Y;
            }
            else if (e.PropertyName == nameof(Margin))
            {
                ThreadSafeMargin = Margin;
            }
            else if (e.PropertyName == nameof(Parent))
            {
                if (Parent == null || !(Parent is IThreadSafeView))
                    ThreadSafeParent = null;
                else
                    ThreadSafeParent = new WeakReference<IThreadSafeView>((IThreadSafeView)Parent);
            }
        }

#if WINDOWS
        private void PlatformView_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
            /* WinUI raises pointer events on the UI thread */
            _pointerHover = true;
            UpdateHighlight();
        }

        private void PlatformView_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
            /* WinUI raises pointer events on the UI thread */
            _pointerHover = false;
            UpdateHighlight();
        }
#elif GNH_AVALONIA
        private void PlatformView_PointerEntered(object sender, Avalonia.Input.PointerEventArgs e)
        {
            e.Handled = true;
            /* Avalonia raises pointer events on the UI thread */
            _pointerHover = true;
            UpdateHighlight();
        }

        private void PlatformView_PointerExited(object sender, Avalonia.Input.PointerEventArgs e)
        {
            e.Handled = true;
            /* Avalonia raises pointer events on the UI thread */
            _pointerHover = false;
            UpdateHighlight();
        }
#endif

        private void ViewButton_Clicked(object sender, EventArgs e)
        {
            GHApp.AddSentryBreadcrumb("LabeledImageButton: " + LblText + ": " + GHCommand, GHConstants.SentryGnollHackButtonClickCategoryName);
            BtnClicked?.Invoke(this, e);
        }
    }
}