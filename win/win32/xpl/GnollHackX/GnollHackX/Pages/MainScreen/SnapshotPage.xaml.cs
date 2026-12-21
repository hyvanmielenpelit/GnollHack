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
    public partial class SnapshotPage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage, IMessagePopupPage, IGHGamepadPopupPage
    {
        public SnapshotPage()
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
                scaler.Keep(SnapshotLayout, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                /* The snapshot rows, added by LoadSnapshots */
                scaler.Follow(SnapshotLayout, GHScaledParts.All);
            });
        }

        List<GHSnapshot> _snapshots = new List<GHSnapshot>();

        public void LoadSnapshots()
        {
            _snapshots.Clear();
            string datadir = Path.Combine(GHApp.GHPath, GHConstants.SnapshotDirectory);
            if (Directory.Exists(datadir))
            {
                string[] files = Directory.GetFiles(datadir);
                foreach (string file in files)
                {
                    bool fileexists = File.Exists(file);
                    FileInfo fileinfo = new FileInfo(file);
                    string suffix = ".json";
                    if (fileinfo.Name.Length > suffix.Length && fileinfo.Name.EndsWith(suffix) && fileexists)
                    {
                        GHSnapshot snapshot = null;
                        try
                        {
                            using (FileStream fs = File.OpenRead(file))
                            {
                                using (StreamReader sr = new StreamReader(fs))
                                {
                                    string json = sr.ReadToEnd();
                                    snapshot = JsonConvert.DeserializeObject<GHSnapshot>(json);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(ex);
                        }
                        if (snapshot != null)
                            _snapshots.Add(snapshot);
                    }
                }
            }

            lblSubtitle.Text = _snapshots.Count + " snapshot" + (_snapshots.Count != 1 ? "s" : "") + " taken";
            if (_snapshots.Count > 0)
            {
                Comparison<GHSnapshot> comp = new Comparison<GHSnapshot>((snap1, snap2) => { return (int)(snap2.timestamp - snap1.timestamp); }); /* Descending */
                _snapshots.Sort(comp);
                int i = -1;
                Color btnLblColor = GHApp.DarkMode ? GHColors.LightBlue : GHColors.DarkBlue;
                Color btnSubLblColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                foreach (GHSnapshot snap in _snapshots)
                {
                    i++;
                    RowImageButton rib = new RowImageButton();
                    if(GHApp.Glyph2Tile != null && GHApp._tileMap[0] != null 
                        && (snap.gnh_version < GHApp.GHVersionNumber ? snap.gnh_version >= GHApp.GHVersionCompatibility : snap.gnh_version > GHApp.GHVersionNumber ? GHApp.GHVersionNumber >= snap.gnh_compatibility : true))
                    {
                        GlyphImageSource gis = new GlyphImageSource();
                        gis.Glyph = snap.gui_glyph;
                        gis.AutoSize = true;
                        rib.ImgGlyphImageSource = gis;
                    }
                    else
                    {
                        rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.you.png";
                    }
                    rib.ImgHighFilterQuality = true;
                    rib.LblText = snap.name;
                    rib.LblTextColor = btnLblColor;
                    rib.LblFontSize = 19;
                    rib.SubLblText = snap.character;
                    rib.SubLbl2Text = snap.location;
                    rib.SubLbl3Text = snap.gamemode;
                    rib.SubLbl4Text =  snap.timing;
                    rib.SubLblTextColor = btnSubLblColor;
                    rib.SubLbl2TextColor = btnSubLblColor;
                    rib.SubLbl3TextColor = btnSubLblColor;
                    rib.SubLbl4TextColor = btnSubLblColor;
                    rib.SubLblFontSize = 15;
                    rib.SubLbl2FontSize = 15;
                    rib.SubLbl3FontSize = 15;
                    rib.SubLbl4FontSize = 15;
                    rib.IsSubLblVisible = true;
                    rib.IsSubLbl2Visible = true;
                    rib.IsSubLbl3Visible = true;
                    rib.IsSubLbl4Visible = true;
                    rib.ImgWidth = 80;
                    rib.ImgHeight = 80;
                    rib.Padding = new Thickness(6);
                    rib.GridWidth = 480;
                    rib.GridHeight = 280;
#if GNH_MAUI
                    rib.MaximumWidthRequest = 480;
                    rib.MaximumHeightRequest = 280;
#else
                    rib.WidthRequest = 480;
                    rib.HeightRequest = 280;
#endif
                    rib.GridMargin = new Thickness(rib.ImgWidth / 15, 0);
                    rib.BtnCommand = i;
                    rib.BtnClicked += SnapshotButton_Clicked;

                    SnapshotLayout.Children.Add(rib);
                }
            }
            else
                EmptyLabel.IsVisible = true;

            RefillGamepadNavigation();
        }

        private async void SnapshotButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await SnapshotButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                SnapshotLayout.IsEnabled = true;
            }
        }

        private async Task SnapshotButton_ClickedAsync(object sender, EventArgs e)
        {
            SnapshotLayout.IsEnabled = false;
            RowImageButton ghbutton = sender as RowImageButton;
            if (ghbutton != null)
            {
                if (ghbutton.BtnCommand >= 0 && ghbutton.BtnCommand < _snapshots.Count)
                {
                    GHSnapshot snap = _snapshots[ghbutton.BtnCommand];
                    string logdir = Path.GetDirectoryName(snap.dumplog);
                    string htmldir = Path.GetDirectoryName(snap.dumphtml);
                    string logfile = Path.GetFileName(snap.dumplog);
                    string htmlfile = Path.GetFileName(snap.dumphtml);
                    string logFilePath = string.IsNullOrWhiteSpace(logfile) ? snap.dumplog : !string.IsNullOrWhiteSpace(logdir) ? Path.Combine(GHApp.GHPath, logdir, logfile) : Path.Combine(GHApp.GHPath, logfile);
                    string htmlFilePath = string.IsNullOrWhiteSpace(htmlfile) ? snap.dumphtml : !string.IsNullOrWhiteSpace(htmldir) ? Path.Combine(GHApp.GHPath, htmldir, htmlfile) : Path.Combine(GHApp.GHPath, htmlfile);
                    string usedFilePath = GHApp.UseHTMLDumpLogs && !string.IsNullOrWhiteSpace(htmlFilePath) && File.Exists(htmlFilePath) ? htmlFilePath :
                         !string.IsNullOrWhiteSpace(logFilePath) && File.Exists(logFilePath) ? logFilePath : "";

                    if (!string.IsNullOrWhiteSpace(usedFilePath))
                    {
                        bool usingHTML = GHApp.UseHTMLDumpLogs && !string.IsNullOrWhiteSpace(htmlFilePath) && usedFilePath == htmlFilePath;
                        var dispfilepage = new DisplayFilePage(usedFilePath, snap.name, 0, true, usingHTML, false);
                        dispfilepage.FontSize = 15;
                        string errormsg;
                        if (dispfilepage.ReadFile(out errormsg))
                            await GHApp.PushModalPageAsync(dispfilepage);
                        else
                            await AppUtils.DisplayMessageBox(this, "Error Reading Snapshot", "Error reading snapshot at " + usedFilePath + ": " + errormsg, "OK");
                    }
                }
            }
            SnapshotLayout.IsEnabled = true;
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
            if (playClickedSound)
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
                SnapshotLayout.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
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

        /* Gamepad focus: the snapshot rows, then Close; the rows are added once the snapshots are loaded, the first
           row taking the focus. B closes the page as Escape does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.ScrollView = GHGamepadPageNavigator.FindScrollViewAncestor(SnapshotLayout);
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
            main.AddRowButtons(SnapshotLayout);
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