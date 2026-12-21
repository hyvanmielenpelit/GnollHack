using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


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
using GnollHackX.Controls;
using Xamarin.Essentials;

namespace GnollHackX.Pages.MainScreen
#endif
{
	public partial class OraclePage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage, IMessagePopupPage, IGHGamepadPopupPage
    {
		public OraclePage ()
		{
			InitializeComponent ();
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);
            if (GHApp.DarkMode)
            {
                lblHeader.TextColor = GHColors.White;
                lblSubtitle.TextColor = GHColors.White;
                EmptyLabel.TextColor = GHColors.White;
            }
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(OracleLayout, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                /* The consultation rows, added by ReadConsultations */
                scaler.Follow(OracleLayout, GHScaledParts.All);
            });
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

        private async Task ClosePageAsync(bool playClickedSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            if (playClickedSound )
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

        Dictionary<int, StoredManual> _consultations = new Dictionary<int, StoredManual>();

        public void ReadConsultations()
        {
            GHApp.PopulateHints(_consultations, GHConstants.OracleMajorConsultationFilePrefix);

            int maxConsultations = GHApp.GnollHackService.GetMaxMajorConsultations();
            List<StoredManual> consultationlist = _consultations.Values.ToList();
            lblSubtitle.Text = "Received " + consultationlist.Count + " of " + maxConsultations + " consultations";
            if (consultationlist.Count > 0)
            {
                Comparison<StoredManual> comp = new Comparison<StoredManual>((m1, m2) => { return string.Compare(m1.Name, m2.Name); });
                consultationlist.Sort(comp);
                foreach (StoredManual sm in consultationlist)
                {
                    RowImageButton rib = new RowImageButton();
                    rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.oracle.png";
                    rib.ImgHighFilterQuality = true;
                    rib.LblText = GetShortName(sm);
                    rib.LblTextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    rib.LblFontSize = 17;
                    rib.ImgWidth = 80;
                    rib.ImgHeight = 80;
                    rib.Padding = new Thickness(6);
                    rib.GridWidth = 480;
                    rib.GridHeight = 80;
#if GNH_MAUI
                    rib.MaximumWidthRequest = 480;
                    rib.MaximumHeightRequest = 80;
#else
                    rib.WidthRequest = 480;
                    rib.HeightRequest = 80;
#endif
                    rib.GridMargin = new Thickness(rib.ImgWidth / 15, 0);
                    rib.BtnCommand = sm.Id;
                    rib.BtnClicked += OracleButton_Clicked;
                    OracleLayout.Children.Add(rib);
                }
            }
            else
                EmptyLabel.IsVisible = true;

            RefillGamepadNavigation();
        }

        private string GetShortName(StoredManual sm)
        {
            if (sm == null || string.IsNullOrEmpty(sm.Name))
                return "";

            int nameLen = sm.Name.Length;
            if (nameLen <= 51)
                return sm.Name;

            int newLineIdx = sm.Name.IndexOf(Environment.NewLine, 25);
            if (newLineIdx >= 0 && newLineIdx <= 48)
                return sm.Name.Substring(0, newLineIdx) + "...";

            int periodIdx = sm.Name.IndexOf('.', 25);
            if (periodIdx >= 0 && periodIdx <= 48)
                return sm.Name.Substring(0, periodIdx) + "...";

            int commaIdx = sm.Name.IndexOf(',', 25);
            if (commaIdx >= 0 && commaIdx <= 48)
                return sm.Name.Substring(0, commaIdx) + "...";

            int spaceIdx = sm.Name.IndexOf(' ', 32);
            if (spaceIdx >= 0 && spaceIdx <= 48)
                return sm.Name.Substring(0, spaceIdx) + "...";

            if (nameLen > 51)
                return sm.Name.Substring(0, 48) + "...";
            else
                return sm.Name;
        }

        private async void OracleButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OracleButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                OracleLayout.IsEnabled = true;
            }
        }

        private async Task OracleButton_ClickedAsync(object sender, EventArgs e)
        {
            OracleLayout.IsEnabled = false;
            RowImageButton ghbutton = sender as RowImageButton;
            if (ghbutton != null)
            {
                StoredManual sm;
                if (_consultations.TryGetValue(ghbutton.BtnCommand, out sm))
                {
                    string errormsg;
                    var dispfilepage = new DisplayFilePage(null, GetShortName(sm), 0, false, false, false);
                    int textLen = sm.Text.Length;
                    int newLineLen = Environment.NewLine.Length;
                    int firstNewLine = sm.Text.IndexOf(Environment.NewLine);
                    int secondNewLine = firstNewLine >= 0 && firstNewLine + newLineLen < textLen ? sm.Text.IndexOf(Environment.NewLine, firstNewLine + newLineLen) : -1;
                    string text;
                    if (secondNewLine >= 0 && secondNewLine + newLineLen < textLen)
                        text = sm.Text.Substring(0, secondNewLine + newLineLen) + sm.Text.Substring(secondNewLine + newLineLen).Replace(Environment.NewLine, " ");
                    else
                        text = sm.Text;
                    dispfilepage.OverridingText = text;
                    dispfilepage.UseFixedFontSize = true;
                    dispfilepage.FontSize = 14;
                    if (dispfilepage.ReadFile(out errormsg))
                        await GHApp.PushModalPageAsync(dispfilepage);
                    else
                        await AppUtils.DisplayMessageBox(this, "Error Reading Consultation", "Reading the consultation entitled " + sm.Name + " failed: " + errormsg, "OK");
                }
            }
            OracleLayout.IsEnabled = true;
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
                OracleLayout.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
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

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
        }
        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}

        /* The XAML does not hook ContentPage_Appearing and ContentPage_Disappearing */
        protected override void OnAppearing()
        {
            base.OnAppearing();
            _gamepadNavigator.Attach();
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _gamepadNavigator.Detach();
        }

        /* Gamepad focus: the consultation rows, then Close; the rows are added once the consultations are read, the
           first row taking the focus. B closes the page as Escape does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.ScrollView = GHGamepadPageNavigator.FindScrollViewAncestor(OracleLayout);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };
        }

        private void RefillGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.Clear();
            main.AddRowButtons(OracleLayout);
            main.AddButton(CloseButton);
            if (main.Focus.FocusIndex < 0)
                main.FocusInitial();
            _gamepadNavigator.RefreshVisuals();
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
            Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false
#else
            Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false
#endif
            ) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
    }

}