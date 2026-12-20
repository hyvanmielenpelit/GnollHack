using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Net.WebRequestMethods;
using static System.Net.Mime.MediaTypeNames;


#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Pages.Game;
using GnollHackX.Controls;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class AboutPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IKeyPressHandlingPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        MainPage _mainPage = null;
        public AboutPage(MainPage mainPage)
        {
            _mainPage = mainPage;

            InitializeComponent();
            if (GHApp.DarkMode)
            {
                lblHeader.TextColor = GHColors.White;
            }
            if (GHApp.IsSteam)
            {
                btnSponsor.IsVisible = false;
            }
            btnPerformanceSuite.IsVisible = GHApp.IsFrameTimeProfilerOn;
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
            });
        }

        private async void btnCreditsX_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenCreditsPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenCreditsPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, "xcredits");
            var displFilePage = new DisplayFilePage(fulltargetpath, "Credits", 77);
            string errormsg = "";
            if (!displFilePage.ReadFile(out errormsg))
            {
                await AppUtils.DisplayMessageBox(this, "Error Opening File", "GnollHack cannot open the xcredits file.", "OK");
            }
            else
            {
                await GHApp.PushModalPageAsync(displFilePage);
            }
            AboutGrid.IsEnabled = true;
        }

        //private async void btnCreditsW_Clicked(object sender, EventArgs e)
        //{
        //    AboutGrid.IsEnabled = false;
        //    AppUtils.PlayButtonClickedSound();
        //    string fulltargetpath = Path.Combine(GHApp.GHPath, "credits");
        //    var displFilePage = new DisplayFilePage(fulltargetpath, "Credits", 77);
        //    string errormsg = "";
        //    if (!displFilePage.ReadFile(out errormsg))
        //    {
        //        await AppUtils.DisplayMessageBox(this, "Error Opening File", "GnollHack cannot open the credits file.", "OK");
        //    }
        //    else
        //    {
        //        await GHApp.PushModalPageAsync(displFilePage);
        //    }
        //    AboutGrid.IsEnabled = true;
        //}

        private async void btnLicense_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenLicensePage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenLicensePage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, "license");
            var displFilePage = new DisplayFilePage(fulltargetpath, "License", 78);
            string errormsg = "";
            if (!displFilePage.ReadFile(out errormsg))
            {
                await AppUtils.DisplayMessageBox(this, "Error Opening File", "GnollHack cannot open the license file.", "OK");
            }
            else
            {
                await GHApp.PushModalPageAsync(displFilePage);
            }
            AboutGrid.IsEnabled = true;
        }

        private async void btnLegal_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenLegalPopup();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenLegalPopup()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await GHApp.ShowLegalLinksAsync(this, MessagePopup);
            AboutGrid.IsEnabled = true;
        }

        private async void btnGitHub_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenGitHubPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenGitHubPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await GHApp.OpenBrowser(this, "Source", new Uri(GHConstants.GnollHackGitHubPage));
            AboutGrid.IsEnabled = true;
        }

        private async void btnWebPage_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenWebPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenWebPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await GHApp.OpenBrowser(this, "GnollHack.com", new Uri(GHConstants.GnollHackWebPage));
            AboutGrid.IsEnabled = true;
        }

        private async void btnWiki_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenWikiPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenWikiPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await GHApp.OpenBrowser(this, "Wiki", new Uri(GHConstants.GnollHackWikiPage));
            AboutGrid.IsEnabled = true;
        }

        private async void btnOverseer_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenOverseerPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MessagePopup.IsVisible = false;
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenOverseerPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if (!GHApp.HasInternetAccess)
            {
                await ShowMessagePopupAsync("Internet Connection Required", "Internet access is required to use Gnoll Overseer.", "OK");
                AboutGrid.IsEnabled = true;
                return;
            }

            if (!GHApp.IsWebViewAvailable)
            {
                await ShowMessagePopupAsync("Web View Required", "Gnoll Overseer needs a web view component that is not available on this system. On Linux, install WebKitGTK (libwebkit2gtk-4.1 or 4.0); on Windows, the Microsoft Edge WebView2 Runtime.", "OK");
                AboutGrid.IsEnabled = true;
                return;
            }

            if (!GHApp.XlogUserNameVerified && !string.IsNullOrEmpty(GHApp.XlogUserName))
            {
                MessagePopup.ShowNonBlockingPopup("Credentials Verification", "Verifying credentials... Please wait.");
                await GHApp.TryVerifyXlogUserNameAsync(true);
                MessagePopup.HideNonBlockingPopup();
            }

            if (string.IsNullOrEmpty(GHApp.XlogUserName) || !GHApp.XlogUserNameVerified)
            {
                await ShowMessagePopupAsync("Verification Required", "Registering a GnollHack Account is required for Gnoll Overseer. Please go to Server Posting section in Settings to set this up.", "OK");
                AboutGrid.IsEnabled = true;
                return;
            }

            /* AI Data Processing Consent (Apple Guideline 5.1.2) */
            bool accepted = await GHApp.EnsureOverseerTermsAcceptedAsync(this, MessagePopup);
            //var formattedConsentMessage = new FormattedString();
            //formattedConsentMessage.Spans.Add(new Span { Text = "Gnoll Overseer uses artificial intelligence to assist you. "
            //    + "When you use Overseer, your chat messages, game data, "
            //    + "and device information are sent to our server and processed "
            //    + "by a third-party AI service."
            //    + Environment.NewLine + Environment.NewLine
            //    + "Your data is used solely to generate responses and is not "
            //    + "used for advertising or sold to third parties. "
            //    + "You can manage your data and delete chat sessions within Overseer."
            //    + Environment.NewLine + Environment.NewLine
            //    + "For full details, please review our Privacy Policy at:"
            //    + Environment.NewLine, FontFamily = "Underwood" });
            
            //var linkSpan = new Span { 
            //    Text = GHConstants.OverseerPrivacyPolicyPage, 
            //    TextColor = GHColors.LightBlue, 
            //    TextDecorations = TextDecorations.Underline,
            //    FontFamily = "Underwood"
            //};
            
            //var tapGestureRecognizer = new TapGestureRecognizer();
            //tapGestureRecognizer.Tapped += async (s, e) =>
            //{
            //    await GHApp.OpenBrowser(this, "Privacy Policy", new Uri(GHConstants.OverseerPrivacyPolicyPage));
            //};
            //linkSpan.GestureRecognizers.Add(tapGestureRecognizer);
            //formattedConsentMessage.Spans.Add(linkSpan);

            //formattedConsentMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine + "Do you agree to proceed?", FontFamily = "Underwood" });

            //bool accepted = await MessagePopup.ShowMessagePopupAsync(
            //    "AI Data Disclosure",
            //    formattedConsentMessage,
            //    linkSpan,
            //    "I Agree",
            //    "Cancel");

            if (!accepted)
            {
                AboutGrid.IsEnabled = true;
                return;
            }

            var overseerPage = new OverseerPage(GHApp.OverseerAddress, "");
            await GHApp.PushModalPageAsync(overseerPage);
            AboutGrid.IsEnabled = true;
        }

        private async void btnSponsor_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenSponsorPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenSponsorPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await GHApp.OpenBrowser(this, "Sponsor", new Uri(GHConstants.GnollHackSponsorPage));
            AboutGrid.IsEnabled = true;
        }

        private async void Button_Clicked(object sender, EventArgs e)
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

        public void ClosePage()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (AboutGrid.IsEnabled)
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

        private async Task ClosePageAsync(bool playClickSound)
        {
            AboutGrid.IsEnabled = false;
            _backPressed = true;
            if (playClickSound)
                AppUtils.PlayButtonClickedSound();
            _mainPage?.StartCarouselViewAndEnableButtons();
            await GHApp.PopModalPageAsync();
        }

        private bool _backPressed = false;
        // Set while the crash report archive is built off the UI thread and shared
        private bool _creatingCrashReport = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed && !_creatingCrashReport)
            {
                await ClosePageAsync(false);
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            AboutGrid.IsEnabled = !_creatingCrashReport;
            _gamepadNavigator.Attach();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
        }
        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}


        private async void btnCrashReport_Clicked(object sender, EventArgs e)
        {
            try
            {
                await DoCrashReport();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task DoCrashReport()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            bool answer = await AppUtils.DisplayMessageBox(this, "Send Crash Report?", "This will create a zip archive of the files in your game directory and ask it to be shared further.", "Yes", "No");
            if (answer)
            {
                _creatingCrashReport = true;
                try
                {
                    await AppUtils.CreateCrashReport(this);
                }
                finally
                {
                    _creatingCrashReport = false;
                }
            }
            AboutGrid.IsEnabled = true;
        }

        private async void btnViewPanicLog_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenPanicLog();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenPanicLog()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, "paniclog");
            var displFilePage = new DisplayFilePage(fulltargetpath, "Panic Log", 0, true);
            string errormsg;
            if (!System.IO.File.Exists(fulltargetpath))
            {
                await AppUtils.DisplayMessageBox(this, "No Panic Log", "Panic Log does not exist.", "OK");
            }
            else if (!displFilePage.ReadFile(out errormsg))
            {
                await AppUtils.DisplayMessageBox(this, "Error Opening File", "GnollHack cannot open the paniclog file: " + errormsg, "OK");
            }
            else
            {
                await GHApp.PushModalPageAsync(displFilePage);
            }
            AboutGrid.IsEnabled = true;
        }

        private async void btnViewGHLog_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenAppLog();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenAppLog()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, GHConstants.AppLogDirectory, GHConstants.AppLogFileName);
            var displFilePage = new DisplayFilePage(fulltargetpath, "App Log", 0, true, false, true);
            string errormsg;

            if (!System.IO.File.Exists(fulltargetpath))
            {
                await AppUtils.DisplayMessageBox(this, "No App Log", "App Log does not exist.", "OK");
            }
            else if (!displFilePage.ReadFile(out errormsg))
            {
                await AppUtils.DisplayMessageBox(this, "Error Opening File", "GnollHack cannot open the App Log file: " + errormsg, "OK");
            }
            else
            {
                await GHApp.PushModalPageAsync(displFilePage);
            }
            AboutGrid.IsEnabled = true;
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

                lblHeader.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
            }
        }

        private async void btnVersion_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenVersionPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenVersionPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var verPage = new VersionPage(null);
            await GHApp.PushModalPageAsync(verPage);
            AboutGrid.IsEnabled = true;
        }

        private async void btnImportExport_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenImportExportPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenImportExportPage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            ImportExportPage manageFilesPage = new ImportExportPage();
            await GHApp.PushModalPageAsync(manageFilesPage);

            AboutGrid.IsEnabled = true;
        }

        private async void btnPerformanceSuite_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenPerformanceSuitePage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AboutGrid.IsEnabled = true;
            }
        }

        private async Task OpenPerformanceSuitePage()
        {
            AboutGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var suitePage = new PerformanceSuitePage();
            await GHApp.PushModalPageAsync(suitePage);
            AboutGrid.IsEnabled = true;
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore key presses when opening a page or using a system browser */
                return true;

            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so the key is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                Func<Task> pending = null;
                switch (key)
                {
                    case (int)'v':
                        if (btnVersion.IsEnabled && btnVersion.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenVersionPage;
                        handled = true;
                        break;
                    case (int)'w':
                        if (btnWiki.IsEnabled && btnWiki.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenWikiPage;
                        handled = true;
                        break;
                    case (int)'o':
                        if (btnOverseer.IsEnabled && btnOverseer.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenOverseerPage;
                        handled = true;
                        break;
                    case (int)'c':
                        if (btnCreditsX.IsEnabled && btnCreditsX.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenCreditsPage;
                        handled = true;
                        break;
                    case (int)'l':
                        if (btnLicense.IsEnabled && btnLicense.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenLicensePage;
                        handled = true;
                        break;
                    case (int)'e':
                        if (btnLegal.IsEnabled && btnLegal.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenLegalPopup;
                        handled = true;
                        break;
                    case (int)'s':
                        if (btnGitHub.IsEnabled && btnGitHub.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenGitHubPage;
                        handled = true;
                        break;
                    case (int)'g':
                        if (btnWebPage.IsEnabled && btnWebPage.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenWebPage;
                        handled = true;
                        break;
                    case (int)'d':
                    case (int)'S':
                        if (btnSponsor.IsEnabled && btnSponsor.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenSponsorPage;
                        handled = true;
                        break;
                    case (int)'a':
                        if (btnViewGHLog.IsEnabled && btnViewGHLog.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenAppLog;
                        handled = true;
                        break;
                    case (int)'p':
                        if (btnViewPanicLog.IsEnabled && btnViewPanicLog.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenPanicLog;
                        handled = true;
                        break;
                    case (int)'m':
                        if (btnImportExport.IsEnabled && btnImportExport.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenImportExportPage;
                        handled = true;
                        break;
                    case (int)'r':
                        if (btnCrashReport.IsEnabled && btnCrashReport.IsVisible && AboutGrid.IsEnabled)
                            pending = DoCrashReport;
                        handled = true;
                        break;
                    case (int)'f':
                        if (btnPerformanceSuite.IsEnabled && btnPerformanceSuite.IsVisible && AboutGrid.IsEnabled)
                            pending = OpenPerformanceSuitePage;
                        handled = true;
                        break;
                    default:
                        break;
                }
                if (pending != null)
                {
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        try
                        {
                            await pending();
                        }
                        catch (Exception ex)
                        {
                            GHApp.ReportCaughtException(ex);
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
            return handled;
        }

        /* Gamepad focus: the buttons in layout order, Close last; B closes the page as Escape does */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButtons(AboutGrid);
            main.ScrollView = AboutScrollView;
            main.SetInitialFocus(btnVersion);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };
            main.FocusInitial();
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            return _gamepadNavigator.HandleButton(e);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
             bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }
}



