using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Layouts;

namespace GnollHackM
#else
using GnollHackX.Controls;
using Xamarin.Essentials;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;

namespace GnollHackX.Pages.MainScreen
#endif
{
    public partial class VaultPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IKeyPressHandlingPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        private MainPage _mainPage;
        List<LabeledImageButton> _buttons = new List<LabeledImageButton>();

        public VaultPage(MainPage mainPage)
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
            if (GHApp.DarkMode)
            {
                lblHeader.TextColor = GHColors.White;

            }
            Thickness gridMargin = new Thickness(110.0 / 10, 0);
            Thickness margin = new Thickness(110.0 / 8, 0, 110.0 / 8, 110.0 / 8);

            LabeledImageButton rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.conduct.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Top Scores";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnTopScores_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-page.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Achievements";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnAchievements_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.manual.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Library";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnLibrary_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.delphi.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Delphi";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnOracle_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.chronicle.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Replays";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnReplays_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.music.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Sound Tracks";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnSoundTracks_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.you.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Snapshots";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnSnapshots_Clicked);

            rib = new LabeledImageButton();
            rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.load.png";
            rib.ImgHighFilterQuality = true;
            rib.LblText = "Save Transfer";
            rib.LblFontSize = 20;
            rib.LblFontColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
            rib.LblFontFamily = "Immortal";
            rib.ImgWidth = 110;
            rib.ImgHeight = 110;
            rib.GridWidth = 200;
            rib.GridHeight = 140;
            rib.GridMargin = gridMargin;
            rib.WidthRequest = 200 + rib.ImgWidth / 5;
            rib.HeightRequest = 140;
            rib.Margin = margin;
            rib.HorizontalOptions = LayoutOptions.Center;
            rib.VerticalOptions = LayoutOptions.Center;
            AddVaultButton(rib, btnSaveTransfer_Clicked);
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by UpdateVaultGrid from the background's border and the applied scale */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                scaler.Keep(ViewGrid, GHScaledParts.Size);
                scaler.Keep(VaultGrid, GHScaledParts.Size);
                scaler.Follow(VaultGrid, GHScaledParts.All);
            });
        }

        private void AddVaultButton(LabeledImageButton button, EventHandler<EventArgs> clicked)
        {
            button.BtnClicked += clicked;
            _buttons.Add(button);
            _gamepadNavigator.Main.Add(button, () => clicked(button, EventArgs.Empty), null);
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

        private async Task ClosePageAsync(bool playClickSound)
        {
            CloseButton.IsEnabled = false;
            _backPressed = true;
            if (playClickSound)
                AppUtils.PlayButtonClickedSound();
            _mainPage?.StartCarouselViewAndEnableButtons();
            await GHApp.PopModalPageAsync();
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
            //VaultGrid.IsEnabled = true;
            VaultGrid.IsEnabled = true;
            _gamepadNavigator.Attach();
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
        }

        /* Gamepad focus: the vault buttons as the grid they are laid out in, then Close; Up/Down move by row,
           Left/Right by one; B closes the page as Escape does */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.GridCount = main.Count;
            main.GridColumns = () => VaultGrid.ColumnDefinitions.Count;
            main.AddButton(CloseButton);
            main.ScrollView = VaultScrollView;
            main.HorizontalMoves = true;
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

        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}

        private double _currentPageWidth = 0;
        private double _currentPageHeight = 0;
        private bool _buttonsAdded = false;
        //private bool _usingFlex = false;

        private void UpdateVaultGrid(double width, double height)
        {
            bool _currentLandscape = _currentPageWidth > _currentPageHeight;
            bool isLandscape = width > height;

            lblHeader.Margin = UIUtils.GetHeaderMarginWithBorder(bkgView.BorderStyle, width, height);
            CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);

            if (width > 0)
            {
                //bool shouldUseFlex = width >= 460 && height >= 600; // && !GHApp.IsWindows;
                //bool widerWidth = height < 280 + 6 + 24 + 60 + lblHeader.Margin.Top + lblHeader.Margin.Bottom + CloseButton.Margin.Top + CloseButton.Margin.Bottom;
                double scale = AppliedScreenScale;
                double usedWidth = 800 * scale; // widerWidth ? 2048 : 720;
#if GNH_MAUI
                ViewGrid.MaximumWidthRequest = usedWidth;
#else
                    ViewGrid.WidthRequest = usedWidth;
#endif

                //if (!_buttonsAdded || isLandscape != _currentLandscape) //_usingFlex != shouldUseFlex || 
                {
                    if (_buttonsAdded)
                    {
                        VaultGrid.Children.Clear();
                        VaultGrid.ColumnDefinitions.Clear();
                        VaultGrid.RowDefinitions.Clear();

                        //if (_usingFlex)
                        //    VaultFlexLayout.Children.Clear();
                        //else
                        //    VaultLayout.Children.Clear();
                    }

                    double widthAvailableFull = Math.Max(0, usedWidth - 2 * 10 * scale);
                    int noOfColumnsFull = Math.Max(1, (int)(widthAvailableFull / (180 * scale)));
                    int noOfRowsFull = 1 + (_buttons.Count - 1) / noOfColumnsFull;

                    double widthAvailable = Math.Max(0, Math.Min(width, usedWidth) - 2 * 10 * scale);
                    double heightAvailable = height - (60 + 80) * scale;
                    int noOfColumnsScreen = Math.Max(1, (int)(widthAvailable / (180 * scale)));
                    int noOfRowsScreen = 1 + (_buttons.Count - 1) / noOfColumnsScreen;
                    double heightTaken = 160 * scale * noOfRowsScreen;

                    int noOfRows = noOfRowsScreen;
                    int noOfColumns = noOfColumnsScreen;
                    if (heightTaken > heightAvailable)
                    {
                        int rowsAvailable = (int)(heightAvailable / (160 * scale));
                        if (rowsAvailable == 1 && isLandscape) /* Special case scrolling sideways */
                        {
                            noOfRows = 1;
                            noOfColumns = _buttons.Count;
                            VaultGrid.HorizontalOptions = LayoutOptions.Fill;
                            VaultGrid.VerticalOptions = LayoutOptions.Center;
                            VaultScrollView.VerticalOptions = LayoutOptions.Center;
                            VaultScrollView.Orientation = ScrollOrientation.Horizontal;
                            VaultScrollView.HorizontalScrollBarVisibility = ScrollBarVisibility.Default;
                            VaultScrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Never;
                        }
                        else /*Normal case scrolling vertically */
                        {
                            VaultGrid.HorizontalOptions = LayoutOptions.Fill;
                            VaultGrid.VerticalOptions = LayoutOptions.Fill;
                            VaultScrollView.VerticalOptions = LayoutOptions.Fill;
                            VaultScrollView.Orientation = ScrollOrientation.Vertical;
                            VaultScrollView.HorizontalScrollBarVisibility = ScrollBarVisibility.Never;
                            VaultScrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Default;
                        }
                    }
                    else
                    {
                        VaultGrid.HorizontalOptions = LayoutOptions.Center;
                        VaultGrid.VerticalOptions = LayoutOptions.Center;
                        VaultScrollView.VerticalOptions = LayoutOptions.Fill;
                        VaultScrollView.Orientation = ScrollOrientation.Vertical;
                        VaultScrollView.HorizontalScrollBarVisibility = ScrollBarVisibility.Never;
                        VaultScrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Never;
                    }


                    for (int i = 0; i < noOfColumns; i++)
                    {
                        VaultGrid.ColumnDefinitions.Add(new ColumnDefinition());
                    }
                    for (int i = 0; i < noOfRows; i++)
                    {
                        VaultGrid.RowDefinitions.Add(new RowDefinition());
                    }
                    int j = 0;
                    foreach (LabeledImageButton button in _buttons)
                    {
                        int column = j % noOfColumns;
                        int row = j / noOfColumns;
                        VaultGrid.Children.Add(button);
                        Grid.SetColumn(button, column);
                        Grid.SetRow(button, row);
                        j++;
                    }
                    VaultGrid.WidthRequest = noOfColumns * 200 * scale;

                    //if (widthAvailable < noOfColumns * 230)
                    //    VaultScrollView.HorizontalScrollBarVisibility = ScrollBarVisibility.Default;
                    //else
                    //    VaultScrollView.HorizontalScrollBarVisibility = ScrollBarVisibility.Never;

                    //if (heightAvailable < noOfRows * 160)
                    //    VaultScrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Default;
                    //else
                    //    VaultScrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Never;

                    //if (shouldUseFlex)
                    //{
                    //    foreach (LabeledImageButton button in _buttons)
                    //        VaultFlexLayout.Children.Add(button);
                    //}
                    //else
                    //{
                    //    VaultLayout.Orientation = isLandscape ? StackOrientation.Horizontal : StackOrientation.Vertical;
                    //    VaultScrollView.HorizontalScrollBarVisibility = isLandscape ? ScrollBarVisibility.Default : ScrollBarVisibility.Never;
                    //    VaultScrollView.VerticalScrollBarVisibility = isLandscape ? ScrollBarVisibility.Never : ScrollBarVisibility.Default;
                    //    VaultScrollView.Orientation = isLandscape ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;
                    //    VaultScrollView.VerticalOptions = isLandscape ? LayoutOptions.Center : LayoutOptions.Fill;
                    //    foreach (LabeledImageButton button in _buttons)
                    //        VaultLayout.Children.Add(button);
                    //}
                    _buttonsAdded = true;
                    //_usingFlex = shouldUseFlex;
                    //VaultFlexLayout.IsVisible = shouldUseFlex;
                    //VaultScrollView.IsVisible = !shouldUseFlex;
                }
            }

        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width != _currentPageWidth || height != _currentPageHeight)
            {
                _currentPageWidth = width;
                _currentPageHeight = height;
                UpdateVaultGrid(width, height);
            }
        }

        private async void btnTopScores_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenTopScorePage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenTopScorePage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, "xlogfile");
            if (File.Exists(fulltargetpath))
            {
                var topScorePage = new TopScorePage(fulltargetpath);
                string errormsg = "";
                if (!topScorePage.ReadFile(out errormsg))
                {
                    await ShowMessagePopupAsync("Reading Top Scores Failed", "GnollHack failed to read the top scores file: " + errormsg, "OK");
                    VaultGrid.IsEnabled = true;
                }
                else
                {
                    await GHApp.PushModalPageAsync(topScorePage);
                }
            }
            else
            {
                /* No top scores */
                var topScorePage = new TopScorePage();
                await GHApp.PushModalPageAsync(topScorePage);
            }
            VaultGrid.IsEnabled = true;
        }

        private async void btnLibrary_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenLibraryPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenLibraryPage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var libPage = new LibraryPage();
            libPage.ReadLibrary();
            await GHApp.PushModalPageAsync(libPage);
            VaultGrid.IsEnabled = true;
        }

        private async void btnAchievements_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenAchievementsPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenAchievementsPage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var achievementsPage = new AchievementsPage();
            achievementsPage.ReadAchievements();
            await GHApp.PushModalPageAsync(achievementsPage);
            VaultGrid.IsEnabled = true;
        }


        private async void btnOracle_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenOraclePage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenOraclePage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var oraclePage = new OraclePage();
            oraclePage.ReadConsultations();
            await GHApp.PushModalPageAsync(oraclePage);
            VaultGrid.IsEnabled = true;
        }

        private async void btnSoundTracks_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenMusicPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenMusicPage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var musicPage = new MusicPage();
            await GHApp.PushModalPageAsync(musicPage);
            VaultGrid.IsEnabled = true;
        }

        private async void btnSnapshots_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenSnapshotPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenSnapshotPage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var snapPage = new SnapshotPage();
            snapPage.LoadSnapshots();
            await GHApp.PushModalPageAsync(snapPage);
            VaultGrid.IsEnabled = true;
        }

        private async void btnReplays_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenReplayPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenReplayPage()
        {
            VaultGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            ReplayPage selectFilePage = new ReplayPage(_mainPage);
            await GHApp.PushModalPageAsync(selectFilePage);
            VaultGrid.IsEnabled = true;
        }

        private async void btnSaveTransfer_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenSaveTransferPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MessagePopup.IsVisible = false;
                VaultGrid.IsEnabled = true;
            }
        }

        private async Task OpenSaveTransferPage()
        {
            VaultGrid.IsEnabled = false;
            if (!GHApp.HasInternetAccess)
            {
                await ShowMessagePopupAsync("Internet Connection Required", "Internet access is required to use Save Transfer.", "OK");
                VaultGrid.IsEnabled = true;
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
                await ShowMessagePopupAsync("Verification Required", "Registering or logging into a GnollHack server account is required for Save Transfer. Please go to Server Posting section in Settings to set this up.", "OK");
                VaultGrid.IsEnabled = true;
                return;
            }

            if (!GHApp.IsCloudStorageAvailable(GHCloudArea.SaveTransfer))
            {
                await ShowMessagePopupAsync("Save Transfer Unavailable", "Cloud save transfer is temporarily unavailable.", "OK");
                VaultGrid.IsEnabled = true;
                return;
            }

            AppUtils.PlayButtonClickedSound();
            var transferPage = new SaveTransferPage();
            await GHApp.PushModalPageAsync(transferPage);
            await transferPage.RefreshAsync();
            VaultGrid.IsEnabled = true;
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (GHApp.PushingModalPage) /* Ignore key presses when opening a page */
                return true;

            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so the key is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                Func<Task> pending = null;
                switch (key)
                {
                    case (int)'t':
                    case (int)'T':
                        if (VaultGrid.IsEnabled)
                            pending = OpenTopScorePage;
                        handled = true;
                        break;
                    case (int)'a':
                    case (int)'A':
                        if (VaultGrid.IsEnabled)
                            pending = OpenAchievementsPage;
                        handled = true;
                        break;
                    case (int)'l':
                    case (int)'L':
                        if (VaultGrid.IsEnabled)
                            pending = OpenLibraryPage;
                        handled = true;
                        break;
                    case (int)'m':
                    case (int)'M':
                        if (VaultGrid.IsEnabled)
                            pending = OpenMusicPage;
                        handled = true;
                        break;
                    case (int)'s':
                    case (int)'S':
                        if (VaultGrid.IsEnabled)
                            pending = OpenSnapshotPage;
                        handled = true;
                        break;
                    case (int)'r':
                    case (int)'R':
                        if (VaultGrid.IsEnabled)
                            pending = OpenReplayPage;
                        handled = true;
                        break;
                    case (int)'f':
                    case (int)'F':
                        if (VaultGrid.IsEnabled)
                            pending = OpenSaveTransferPage;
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


