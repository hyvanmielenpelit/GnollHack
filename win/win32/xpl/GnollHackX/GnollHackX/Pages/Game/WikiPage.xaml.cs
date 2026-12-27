using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SkiaSharp;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using SkiaSharp.Views.Maui;
#if GNH_AVALONIA
using GHPlatformWebScriptHost = GnollHackM.GHAvaloniaWebScriptHost;
#elif WINDOWS
using GHPlatformWebScriptHost = GnollHackM.GHWinUIWebScriptHost;
#elif ANDROID
using GHPlatformWebScriptHost = GnollHackM.GHAndroidWebScriptHost;
#elif IOS
using GHPlatformWebScriptHost = GnollHackM.GHiOSWebScriptHost;
#endif

namespace GnollHackM
#else
using SkiaSharp.Views.Forms;
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;
using GnollHackX.Controls;
using GnollHackX.Pages.MainScreen;
using static System.Net.Mime.MediaTypeNames;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class WikiPage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage
    {
#if GNH_MAUI
        IDispatcherTimer _timer = null;
#endif
        private const float GamepadHintFontSizeDips = 13f;     /* the hint strip's label size */
        private const int GamepadHintMinimumCount = 3;         /* hints kept when dropping ones that do not fit */
        private const double WikiHintRowPaddingDips = 8.0;     /* around the hint line in the toolbar row */
#if GNH_MAUI && WINDOWS
        private const double ToolbarRowBaseHeight = 82.0;      /* the toolbar row at 100%, with room for the title */
#else
        private const double ToolbarRowBaseHeight = 50.0;      /* the toolbar row at 100%, as in WikiPage.xaml */
#endif
        private const double HintStripLeftMargin = 290.0;      /* the hint strip's left margin in WikiPage.xaml, past the buttons */

        private readonly GHWebGamepadNavigator _webNavigator;
#if GNH_AVALONIA || WINDOWS || ANDROID || IOS
        private GHPlatformWebScriptHost _webScriptHost;
#endif
        private GHGamepadHintRenderer _gamepadHintRenderer;
        private readonly List<GHGamepadHint> _gamepadPaintHints = new List<GHGamepadHint>();
        /* Between Appearing and Disappearing; the hint strip draws nothing otherwise */
        private bool _gamepadHintsShown = false;

        public WikiPage(string title, string wikiUrl)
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
            UrlWebViewSource Source = new UrlWebViewSource
            {
                Url = wikiUrl,
            };
            DisplayWebView.Source = Source;
            UpdateNavigationButtons(true);
            InitializeGamepadNavigation();
            _webNavigator = new GHWebGamepadNavigator(_gamepadNavigator, DisplayWebView);
            _webNavigator.CanGoBack = () => DisplayWebView.CanGoBack;
            _webNavigator.GoBack = GoBackInHistory;
            _webNavigator.ClosePage = ClosePage;
            _webNavigator.CanGoForward = () => DisplayWebView.CanGoForward;
            _webNavigator.GoForward = GoForwardInHistory;
#if GNH_AVALONIA || WINDOWS || ANDROID || IOS
            _webScriptHost = new GHPlatformWebScriptHost(DisplayWebView);
            _webNavigator.Host = _webScriptHost;
#endif
#if GNH_MAUI && WINDOWS
            if (!string.IsNullOrWhiteSpace(title))
            {
                TitleLabel.Text = title;
                TitleLabel.IsVisible = true;
            }
            ButtonRowDefinition.Height = ToolbarRowBaseHeight;
            Appearing += (s, e) =>
            {
                _timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                _timer.Interval = TimeSpan.FromSeconds(0.5);
                _timer.IsRepeating = true;
                _timer.Tick += (s, e) =>
                {
                    /* Dispatcher timer ticks on the UI thread */
                    UpdateNavigationButtons();
                    _webNavigator.RefreshHints();
                };
                _timer.Start();
            };
            Disappearing += (s, e) =>
            {
                if (_timer != null)
                {
                    _timer.Stop();
                }
            };
#endif
            UpdateGamepadHintRowHeight();
#if GNH_MAUI && WINDOWS
            TitleLabel.SizeChanged += (s, e) => UpdateGamepadHintRowHeight();
#endif
            EnableScreenScaling(scaler =>
            {
                /* Set by the constructor, OnScreenScaleApplied and UpdateGamepadHintRowHeight */
                scaler.KeepRow(ButtonRowDefinition);
                scaler.RequireFitWidth(HintStripLeftMargin);
            });
        }

        /* The web view may use the window insets itself */
        protected override bool StopsAndroidInsetsAtContent { get { return false; } }

        protected override void OnScreenScaleApplied(double scale)
        {
            ButtonRowDefinition.Height = ToolbarRowBaseHeight * scale;
            UpdateGamepadHintRowHeight();
        }

        /* The bottom of the title, in DIPs from the toolbar row's top; 0 when no title is shown or laid out */
        private double GetTitleBandHeight()
        {
            if (!TitleLabel.IsVisible || TitleLabel.Height <= 0)
                return 0;
            return Math.Max(0, TitleLabel.Y + TitleLabel.Height + TitleLabel.Margin.Bottom);
        }

        /* The toolbar row holds the title and, below it, the hint strip's line at the Hint Size */
        private void UpdateGamepadHintRowHeight()
        {
            if (!GHApp.IsGamepadAvailable)
                return;
            double needed = GetTitleBandHeight()
                + Math.Ceiling(GHGamepadHintRenderer.GetLineBoxHeight(GamepadHintFontSizeDips * GHApp.GamepadHintScale))
                + WikiHintRowPaddingDips;
            if (needed > ButtonRowDefinition.Height.Value)
                ButtonRowDefinition.Height = needed;
        }

        private void DisplayWebView_Navigating(object sender, WebNavigatingEventArgs e)
        {
            LoadingIndicator.IsRunning = true;
            LoadingIndicator.IsVisible = true;
            UpdateNavigationButtons();
            _webNavigator?.OnNavigating();
        }

        private void DisplayWebView_Navigated(object sender, WebNavigatedEventArgs e)
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            UpdateNavigationButtons();
            _webNavigator?.OnNavigated();
#if GNH_MAUI
            if(_timer == null)
            {
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(0.5);
                timer.IsRepeating = false;
                timer.Tick += (s, e) =>
                {
                    /* Dispatcher timer ticks on the UI thread */
                    UpdateNavigationButtons();
                    _webNavigator?.RefreshHints();
                };
                timer.Start();
            }
#else
            Device.StartTimer(TimeSpan.FromSeconds(0.5), () =>
            {
                /* Device.StartTimer fires on the main thread */
                UpdateNavigationButtons();
                _webNavigator?.RefreshHints();
                return false;
            });
#endif
        }

        private void UpdateNavigationButtons(bool force = false)
        {
            if (force || BackButton.IsEnabled != DisplayWebView.CanGoBack)
            {
                BackButton.IsEnabled = DisplayWebView.CanGoBack;
                BackButton.TextColor = BackButton.IsEnabled ? GHColors.White : GHColors.Gray;
            }

            if (force || ForwardButton.IsEnabled != DisplayWebView.CanGoForward)
            {
                ForwardButton.IsEnabled = DisplayWebView.CanGoForward;
                ForwardButton.TextColor = ForwardButton.IsEnabled ? GHColors.White : GHColors.Gray;
            }
        }

        private async void CloseButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ClosePageAsync(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task ClosePageAsync(bool playClickSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            if (playClickSound)
                AppUtils.PlayButtonClickedSound();
            await GHApp.PopModalPageAsync();
        }

        public void ClosePage()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (CloseButton.IsEnabled)
                            await ClosePageAsync(true);
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }

                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void BackButton_Clicked(object sender, EventArgs e)
        {
            if (DisplayWebView.CanGoBack)
            {
                AppUtils.PlayButtonClickedSound();
                GoBackInHistory();
            }
        }

        /* Without the click sound */
        private void GoBackInHistory()
        {
            if (DisplayWebView.CanGoBack)
            {
                BackButton.IsEnabled = false;
                ForwardButton.IsEnabled = false;
                DisplayWebView.GoBack();
                UpdateNavigationButtons();
            }
        }

        private void ForwardButton_Clicked(object sender, EventArgs e)
        {
            if (DisplayWebView.CanGoForward)
            {
                AppUtils.PlayButtonClickedSound();
                GoForwardInHistory();
            }
        }

        /* Without the click sound */
        private void GoForwardInHistory()
        {
            if (DisplayWebView.CanGoForward)
            {
                BackButton.IsEnabled = false;
                ForwardButton.IsEnabled = false;
                DisplayWebView.GoForward();
                UpdateNavigationButtons();
            }
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
#if GNH_AVALONIA || WINDOWS || ANDROID || IOS
            if (_webScriptHost == null)
            {
                _webScriptHost = new GHPlatformWebScriptHost(DisplayWebView);
                _webNavigator.Host = _webScriptHost;
            }
#endif
            _gamepadHintsShown = true;
            _webNavigator.HintsChanged -= WebNavigator_HintsChanged;
            _webNavigator.HintsChanged += WebNavigator_HintsChanged;
            _webNavigator.Attach();
            WebNavigator_HintsChanged();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _webNavigator.HintsChanged -= WebNavigator_HintsChanged;
            _webNavigator.Detach();
#if GNH_AVALONIA || WINDOWS || ANDROID || IOS
            _webNavigator.Host = null;
            if (_webScriptHost != null)
            {
                _webScriptHost.Dispose();
                _webScriptHost = null;
            }
#endif
            _gamepadHintsShown = false;
            GamepadHintCanvas.IsVisible = false;
            if (_gamepadHintRenderer != null)
            {
                _gamepadHintRenderer.Dispose();
                _gamepadHintRenderer = null;
            }
        }

        /* Gamepad: _webNavigator moves a focus ring over the page's links and controls, with Close, back and forward
           in the button row as its toolbar mode; without a script host the button row is all it navigates. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.AddButton(BackButton);
            main.AddButton(ForwardButton);
            main.HorizontalMoves = true;
            main.SetInitialFocus(CloseButton);
            main.Back = null;
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            return _webNavigator.HandleButton(e);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _webNavigator.UpdateSticks(sticks, dtSeconds);
        }

        private void WebNavigator_HintsChanged()
        {
            IList<GHGamepadHint> hints = _webNavigator.CurrentHints;
            bool show = _gamepadHintsShown && GHGamepadService.IsActive && hints != null && hints.Count > 0;
            if (GamepadHintCanvas.IsVisible != show)
                GamepadHintCanvas.IsVisible = show;
            GamepadHintCanvas.InvalidateSurface();
        }

        private GHGamepadHintRenderer EnsureGamepadHintRenderer()
        {
            if (!_gamepadHintsShown)
                return null;
            if (_gamepadHintRenderer == null)
            {
                GHGamepadHintRenderer renderer = new GHGamepadHintRenderer();
                renderer.LabelTypeface = GHApp.LatoRegular;
                renderer.BoldTypeface = GHApp.LatoBold;
                renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
                _gamepadHintRenderer = renderer;
            }
            return _gamepadHintRenderer;
        }

        /* The gamepad hint strip, painted on the UI thread: one line centered below any title, dropping
           the last hints, down to GamepadHintMinimumCount, while the row needs two lines */
        private void GamepadHintCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            IList<GHGamepadHint> hints = _webNavigator != null ? _webNavigator.CurrentHints : null;
            if (hints == null || hints.Count == 0 || !_gamepadHintsShown)
                return;
            GHGamepadHintRenderer renderer = EnsureGamepadHintRenderer();
            if (renderer == null)
                return;

            int pixelWidth = e.Info.Width;
            int pixelHeight = e.Info.Height;
            double dipWidth = GamepadHintCanvas.Width;
            float scale;
            if (dipWidth > 0 && pixelWidth > 0)
                scale = (float)(pixelWidth / dipWidth);
            else
                scale = GHApp.DisplayDensity > 0 ? GHApp.DisplayDensity : 1.0f;

            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            float baseFontSize = GamepadHintFontSizeDips * scale;
            /* The line is centered in the band below the title, beside the toolbar buttons */
            float bandTop = Math.Min(pixelHeight, (float)GetTitleBandHeight() * scale);
            float usableHeight = pixelHeight - bandTop;
            float fontSize = Math.Max(baseFontSize, Math.Min(baseFontSize * GHApp.GamepadHintScale,
                GHGamepadHintRenderer.GetFontSizeForLineBox(usableHeight)));
            float maxWidth = pixelWidth - 2f * fontSize * GHGamepadHintRenderer.BackingPadOfFont;
            GHGamepadStyle style = GHGamepadService.Style;
            List<GHGamepadHint> paintHints = _gamepadPaintHints;
            paintHints.Clear();
            paintHints.AddRange(hints);
            renderer.LayoutRow(paintHints, style, fontSize, maxWidth);
            while (renderer.LineCount > 1 && paintHints.Count > GamepadHintMinimumCount)
            {
                paintHints.RemoveAt(paintHints.Count - 1);
                renderer.LayoutRow(paintHints, style, fontSize, maxWidth);
            }
            /* Still two lines at the fewest hints: back toward the 100% size */
            if (renderer.LineCount > 1)
                renderer.LayoutRowWithin(paintHints, style, fontSize, baseFontSize, maxWidth, 1);
            if (renderer.LineCount == 0)
                return;

            float bottomY = bandTop + usableHeight * 0.5f + renderer.RowHeight * 0.5f;
            renderer.DrawRow(canvas, paintHints, style, pixelWidth * 0.5f, bottomY, 1.0f, true);
        }
        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}
    }
}