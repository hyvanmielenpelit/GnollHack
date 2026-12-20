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
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class EditorPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IGHGamepadPopupPage
    {
        private string _fileName;
        private MainPage _mainPage;

        /* Save, Close and Reset, 100 DIP each, 6 DIP apart, in EditorPage.xaml */
        private const double ButtonRowWidth = 312.0;

        public EditorPage(MainPage mainPage, string fileName, string header)
        {
            _mainPage = mainPage;

            InitializeComponent();
//#if GNH_MAUI
//            SafeAreaEdges = SafeAreaEdges.All;
//#else
//            On<iOS>().SetUseSafeArea(true);
//#endif
            //UIUtils.AdjustRootLayout(RootGrid);
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //UIUtils.SetViewCursorOnHandler(RootGrid, GameCursorType.Normal);

            _fileName = fileName;
            HeaderLabel.Text = header;
            if(GHApp.DarkMode)
            {
                HeaderLabel.TextColor = GHColors.White;
                TextEditor.TextColor = GHColors.White;
            }
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(HeaderLabel, GHScaledParts.Margin);
                scaler.Keep(CloseGrid, GHScaledParts.Margin);
                scaler.Keep(TextEditor, GHScaledParts.Margin);
                scaler.FitWidth = ButtonRowWidth;
            });
        }

        public void ReadFile()
        {
            TextEditor.Text = "(Reading file)";
            string str = File.ReadAllText(_fileName, Encoding.UTF8);
            TextEditor.Text = str; //Note that in UWP on Windows each Environment.NewLine gets here changed into \r only (!)
            TextEditor.IsEnabled = true;
            _registerChanges = true;
        }

        public void ClearTextEditor()
        {
            TextEditor.Text = "";
        }

        private async void OKButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OKButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                OKButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                ResetButton.IsEnabled = true;
            }
        }

        private async Task OKButton_ClickedAsync(object sender, EventArgs e)
        {
            OKButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            ResetButton.IsEnabled = false;
            _backPressed = true;
            AppUtils.PlayButtonClickedSound();
            if (_textChanged)
            {
                bool answer = await AppUtils.DisplayMessageBox(this, "Save Changes?", "Are you sure to save changes to the options file?", "Yes", "No");
                if (answer)
                {
                    try
                    {
#if WINDOWS
                        // WORKAROUND(WA-WINUI-0006): TextBox reports line breaks as a lone CR
                        // In UWP on Windows line endings are just \r so they need to be changed back to Environment.NewLine
                        string str = TextEditor.Text.Replace("\r", Environment.NewLine);
#else
                        string str = TextEditor.Text;
#endif
                        byte[] data = Encoding.UTF8.GetBytes(str);
                        File.WriteAllBytes(_fileName, data);
                        //File.WriteAllText(_fileName, str4, Encoding.UTF8); //WriteAllText seems to add 3 bytes in the front of the file on Windows, so cannot be used
                    }
                    catch (Exception ex)
                    {
                        ErrorLabel.Text = ex.Message;
                        OKButton.IsEnabled = true;
                        return;
                    }
                    ErrorLabel.Text = "";
                    _mainPage?.StartCarouselViewAndEnableButtons();
                    await GHApp.PopModalPageAsync();
                }
                else
                {
                    OKButton.IsEnabled = true;
                    CancelButton.IsEnabled = true;
                    ResetButton.IsEnabled = true;
                    _backPressed = false;
                }
            }
            else
            {
                ErrorLabel.Text = "";
                _mainPage?.StartCarouselViewAndEnableButtons();
                await GHApp.PopModalPageAsync();
            }
        }

        private async void CancelButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ClosePageAsync(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                OKButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                ResetButton.IsEnabled = true;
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
                        if (MessagePopup.IsPopupOpen)
                            MessagePopup.ClosePopup();
                        else if (CancelButton.IsEnabled)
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

        private async Task ClosePageAsync(bool playClickedSound)
        {
            OKButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            ResetButton.IsEnabled = false;
            _backPressed = true;
            if (playClickedSound)
                AppUtils.PlayButtonClickedSound();
            if (_textChanged)
            {
                bool answer = await AppUtils.DisplayMessageBox(this, "Close without Saving?", "Are you sure to close without saving changes?", "Yes", "No");
                if (answer)
                {
                    ErrorLabel.Text = "";
                    _mainPage?.StartCarouselViewAndEnableButtons();
                    await GHApp.PopModalPageAsync();
                }
                else
                {
                    OKButton.IsEnabled = true;
                    CancelButton.IsEnabled = true;
                    ResetButton.IsEnabled = true;
                    _backPressed = false;
                }
            }
            else
            {
                ErrorLabel.Text = "";
                _mainPage?.StartCarouselViewAndEnableButtons();
                await GHApp.PopModalPageAsync();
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


        private async void ResetButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ResetButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                OKButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                ResetButton.IsEnabled = true;
            }
        }

        private async Task ResetButton_ClickedAsync(object sender, EventArgs e)
        {
            OKButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            ResetButton.IsEnabled = false;
            _backPressed = true;
            AppUtils.PlayButtonClickedSound();
            bool answer = await AppUtils.DisplayMessageBox(this, "Reset Options File?", "Are you sure to reset the options file?", "Yes", "No");
            if(answer)
            {
                ErrorLabel.Text = "";
                await GHApp.GnollHackService.ResetDefaultsFile();
                _mainPage?.StartCarouselViewAndEnableButtons();
                await GHApp.PopModalPageAsync();
            }
            else
            {
                OKButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                ResetButton.IsEnabled = true;
                _backPressed = false;
            }
        }

        private bool _registerChanges = false;
        private bool _textChanged = false;
        private void TextEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            if(_registerChanges)
                _textChanged = true;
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

                HeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseGrid.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
                double bordermargin = UIUtils.GetBorderWidth(bkgView.BorderStyle, width, height);
                TextEditor.Margin = new Thickness(bordermargin, 0, bordermargin, 0);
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