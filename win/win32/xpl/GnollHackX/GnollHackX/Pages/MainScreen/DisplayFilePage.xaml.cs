using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using GnollHackX.Controls;
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class DisplayFilePage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage, IMessagePopupPage, IGHGamepadPopupPage
    {
        private string _fileName;
        private int _fixedWidth;
        private bool _isHtml;
#if GNH_MAUI && WINDOWS
        /* HTML source held back until WebView2 has initialized successfully. */
        private HtmlWebViewSource _pendingHtmlSource = null;
#endif

        public DisplayFilePage(string fileName, string header) : this(fileName, header, 0)
        {
        }

        public DisplayFilePage(string fileName, string header, int fixedWidth) : this(fileName, header, fixedWidth, false, false, false)
        {
        }

        public DisplayFilePage(string fileName, string header, int fixedWidth, bool displayshare) : this(fileName, header, fixedWidth, displayshare, false, false)
        {

        }

        public string OverridingText { get; set; } = null;
        public bool UseFixedFontSize { get; set; }
        public double FontSize { get; set; } = 13.0;

        public DisplayFilePage(string fileName, string header, int fixedWidth, bool displayshare, bool isHtml, bool isScrolledDown)
        {
            InitializeComponent();
#if GNH_MAUI && WINDOWS
            DisplayWebView.Loaded += DisplayWebView_Loaded;
            DisplayWebView.HandlerChanged += (s, e) => ConfigureWebView2Background();
            DisplayWebView.Navigated += DisplayWebView_Navigated;
#endif
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);

            _fileName = fileName;
            _fixedWidth = fixedWidth;
            HeaderLabel.Text = header;
            BottomLayout.IsVisible = displayshare;
            CloseButton.IsVisible = !displayshare;
            _isHtml = isHtml;
            TextLabel.InitiallyRolledDown = isScrolledDown;
            if(GHApp.DarkMode)
            {
                HeaderLabel.TextColor = GHColors.White;
                TextLabel.TextColor = GHColors.White;
            }
            if ((GHApp.IsiOS || GHApp.IsWindows) && _isHtml)
                DisplayWebView.Opacity = 0.0;
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated: the margins from the background's border, the text size to fit the width */
                scaler.Keep(MainGrid, GHScaledParts.Margin);
                scaler.Keep(HeaderLabel, GHScaledParts.Margin);
                scaler.Keep(BottomLayout, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                scaler.Keep(TextLabel, GHScaledParts.Font | GHScaledParts.Margin);
            });
        }

        /* The web view may use the window insets itself */
        protected override bool StopsAndroidInsetsAtContent { get { return false; } }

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
                        if (MessagePopup.IsPopupOpen)
                            MessagePopup.ClosePopup();
                        else if (CloseButton.IsEnabled)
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

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (MessagePopup.IsPopupOpen)
            {
                MessagePopup.ClosePopup();
                return false;
            }
            if (!_backPressed)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
#if GNH_MAUI && WINDOWS
            DisplayWebView.Navigated -= DisplayWebView_Navigated;
#endif
        }

#if GNH_MAUI && WINDOWS
        // WORKAROUND(WA-MAUI-0020): WebViewHandler dereferences a null CoreWebView2 when WebView2 fails to initialize
        /* MAUI's WebViewHandler dereferences CoreWebView2 without a null check when
           WebView2 initialization fails, so the core is initialized here first and the
           source is assigned only on success. */
        private async void DisplayWebView_Loaded(object sender, EventArgs e)
        {
            try
            {
                await DisplayWebView_LoadedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task DisplayWebView_LoadedAsync(object sender, EventArgs e)
        {
            HtmlWebViewSource source = _pendingHtmlSource;
            if (source == null)
                return;
            _pendingHtmlSource = null;
            try
            {
                ConfigureWebView2Background();
                var webView2 = DisplayWebView.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.WebView2;
                if (webView2 != null)
                    await webView2.EnsureCoreWebView2Async();
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("WebView2 initialization failed: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                ShowHtmlDisplayError();
                return;
            }
            try
            {
                DisplayWebView.Source = source;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("WebView2 source assignment failed: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                ShowHtmlDisplayError();
            }
        }

        /* The WebView starts at opacity 0 on Windows so the WebView2 surface is not
           seen before content exists; reveal it once the HTML has loaded. */
        private async void DisplayWebView_Navigated(object sender, WebNavigatedEventArgs e)
        {
            try
            {
                if (DisplayWebView.Opacity < 1.0)
                    await DisplayWebView.FadeToAsync(1.0, 256);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* WebView2 paints an opaque white surface until content renders; match the
           dumplog body colour instead. */
        private void ConfigureWebView2Background()
        {
            var webView2 = DisplayWebView.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.WebView2;
            if (webView2 != null)
                webView2.DefaultBackgroundColor = Windows.UI.Color.FromArgb(255, 0x22, 0x22, 0x22);
        }

        private void ShowHtmlDisplayError()
        {
            DisplayWebView.IsVisible = false;
            TextLabel.Text = "Failed to initialize the web view. HTML content cannot be displayed on this computer.";
            TextLabel.IsVisible = true;
        }
#endif
        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}


        public bool ReadFile(out string errorMessage)
        {
            string res = "";
            try
            {
                if (_isHtml)
                {
                    string text = OverridingText != null ? OverridingText : File.ReadAllText(_fileName, Encoding.UTF8);
                    var htmlSource = new HtmlWebViewSource();
                    htmlSource.Html = text;
                    htmlSource.BaseUrl = GHApp.PlatformService.GetBaseUrl();
#if GNH_MAUI && WINDOWS
                    // WORKAROUND(WA-MAUI-0020): WebViewHandler dereferences a null CoreWebView2 if WebView2 init fails
                    _pendingHtmlSource = htmlSource;
#else
                    DisplayWebView.Source = htmlSource;
#endif
                    DisplayWebView.IsVisible = true;
                }
                else
                {
                    string text = OverridingText != null ? OverridingText : File.ReadAllText(_fileName, Encoding.UTF8);
                    if (_fixedWidth > 0)
                    {
                        int firstLineBreak = text.IndexOf(Environment.NewLine);
                        int len = 0;
                        if (firstLineBreak < 0)
                        {
                            len = text.Length;
                            if (len < _fixedWidth)
                            {
                                text = text + new string(' ', _fixedWidth - len);
                            }
                        }
                        else
                        {
                            len = firstLineBreak;
                            if (len < _fixedWidth)
                            {
                                text = text.Substring(0, firstLineBreak) + new string(' ', _fixedWidth - len) + text.Substring(firstLineBreak);
                            }
                        }
                    }
                    TextLabel.Text = text;
                    TextLabel.IsVisible = true;
                }
            }
            catch (Exception e)
            {
                errorMessage = e.Message;
                return false;
            }
            errorMessage = res;
            return true;
        }

        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;
                Thickness margins = new Thickness();
                margins = TextLabel.Margin;

                if (UseFixedFontSize)
                {
                    TextLabel.FontSize = FontSize * AppliedScreenScale;
                    TextLabel.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
                }
                else
                {
                    Thickness safearea = new Thickness();
#if GNH_MAUI
                    bool usingsafe = SafeAreaEdges != SafeAreaEdges.None; // On<iOS>().UsingSafeArea();
#else
                    bool usingsafe = On<Xamarin.Forms.PlatformConfiguration.iOS>().UsingSafeArea();
#endif
                    if (usingsafe)
                    {
#if GNH_MAUI
                        safearea = On<iOS>().SafeAreaInsets();
#else
                        safearea = On<Xamarin.Forms.PlatformConfiguration.iOS>().SafeAreaInsets();
#endif
                    }
                    Thickness usedpadding = usingsafe ? safearea : MainGrid.Padding;
                    double bordermargin = UIUtils.GetBorderWidth(bkgView.BorderStyle, width, height);
                    MainGrid.Margin = new Thickness(bordermargin, 0, bordermargin, 0);
                    double limited_width = Math.Min(Math.Min(width,
#if GNH_MAUI
                        MainGrid.MaximumWidthRequest
#else
                        MainGrid.WidthRequest
#endif
                        ), DeviceDisplay.MainDisplayInfo.Width);
                    double target_width = limited_width - MainGrid.Margin.Left - MainGrid.Margin.Right
                        - usedpadding.Left - usedpadding.Right - margins.Left - margins.Right;
                    double testsize = 12.5;
                    double newsize = testsize * target_width / 640;
                    if (_fixedWidth > 0)
                    {
                        TextLabel.FontSize = testsize;
                        double textwidth = TextLabel.MeasureWidth(new string('A', _fixedWidth));
                        if (textwidth > 0)
                            newsize = testsize * target_width / textwidth;
                    }
                    TextLabel.FontSize = newsize;
                    TextLabel.Margin = new Thickness();
                }
                HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                BottomLayout.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = BottomLayout.Margin;
            }
        }

        private async void ShareButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ShareButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                ShareButton.IsEnabled = true;
            }
        }

        private async Task ShareButton_ClickedAsync(object sender, EventArgs e)
        {
            ShareButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            try
            {
                await Share.RequestAsync(new ShareFileRequest
                {
                    Title = HeaderLabel.Text,
                    File = new ShareFile(_fileName)
                });
            }
            catch (Exception ex)
            {
                await AppUtils.DisplayMessageBox(this, "Share File Failure", "GnollHack failed to share " + HeaderLabel.Text + ": " + ex.Message, "OK");
            }
            ShareButton.IsEnabled = true;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            _gamepadNavigator.Attach();
            if (GHApp.IsiOS && _isHtml)
            {
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(1.0 / 2);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { DoiOSShowGrid(); };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / 20), () =>
                {
                    DoiOSShowGrid();
                    return false;
                });
#endif
            }
        }

        private void DoiOSShowGrid()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
#if GNH_MAUI
                        await DisplayWebView.FadeToAsync(1.0, 512);
#else
                        await DisplayWebView.FadeTo(1.0, 512);
#endif
                        //Animation displayFileAnimation = new Animation(v => DisplayWebView.Opacity = (double)v, 0.01, 1.00);
                        //displayFileAnimation.Commit(MainGrid, "DisplayFileShowAnimation", length: 512, rate: 16, repeat: () => false);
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

        /* Gamepad focus: Close, or Share and Close; B closes the page. While the text label shows, D-pad Up/Down
           scroll it by a line, held to repeat, the left and right sticks scroll it continuously by their vertical
           deflection, LB/RB by a page, and LT/RT jump to the start and end of the text. The HTML view leaves
           only the buttons. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        /* A text line in font sizes */
        private const float GamepadLineHeightFactor = 1.2f;

        /* Dips per second at full stick deflection */
        private const float GamepadStickScrollSpeed = 1200f;

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.AddButton(ShareButton);
            main.AddButton(CloseButton2);
            main.HorizontalMoves = true;
            main.SetInitialFocus(CloseButton, CloseButton2);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };
        }

        private bool IsTextScrollable { get { return TextLabel.IsVisible && TextLabel.IsScrollable; } }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen)
                return true;
            if (!e.RevealsUi && IsTextScrollable)
            {
                bool step = e.Kind == GHGamepadButtonEventKind.Pressed || e.Kind == GHGamepadButtonEventKind.Repeat;
                try
                {
                    switch (e.Button)
                    {
                        case GHGamepadButton.DPadUp:
                        case GHGamepadButton.DPadDown:
                            if (step)
                            {
                                float line = (float)TextLabel.FontSize * GamepadLineHeightFactor;
                                TextLabel.ScrollBy(e.Button == GHGamepadButton.DPadUp ? -line : line);
                            }
                            return true;
                        case GHGamepadButton.LeftStickUp:
                        case GHGamepadButton.LeftStickDown:
                        case GHGamepadButton.RightStickUp:
                        case GHGamepadButton.RightStickDown:
                            /* The sticks scroll in UpdateGamepadSticks */
                            return true;
                        case GHGamepadButton.LB:
                        case GHGamepadButton.RB:
                            if (step)
                                TextLabel.ScrollPage(e.Button == GHGamepadButton.LB ? -1 : 1);
                            return true;
                        case GHGamepadButton.LT:
                        case GHGamepadButton.RT:
                            if (e.Kind == GHGamepadButtonEventKind.Pressed)
                                TextLabel.ScrollToEdge(e.Button == GHGamepadButton.LT ? -1 : 1);
                            return true;
                        default:
                            break;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    return true;
                }
            }
            return _gamepadNavigator.HandleButton(e);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            if (sticks.IsNeutral || dtSeconds <= 0.0 || !IsTextScrollable
                || GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen)
                return;
            float deflection = Math.Max(-1f, Math.Min(1f, sticks.LeftY + sticks.RightY));
            if (deflection == 0f)
                return;
            try
            {
                TextLabel.ScrollBy(deflection * GamepadStickScrollSpeed * (float)dtSeconds);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false
#else
            Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false
#endif
            ) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }
 }