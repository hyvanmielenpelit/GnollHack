using System;
using System.Collections.Generic;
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
    public partial class AchievementsPage : CustomModalPage, IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IGHGamepadHandlingPage
    {
        public AchievementsPage()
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
                lblSubtitle2.TextColor = GHColors.White;
                EmptyLabel.TextColor = GHColors.White;
                TierFrame.BackgroundColor = GHColors.MsgBoxDarkModeBkgColor;
//#if GNH_MAUI
//                TierFrame.Stroke = GHColors.TitleGoldColor;
//#else
//                TierFrame.BorderColor = GHColors.TitleGoldColor;
//#endif
            }
            lblSubtitle.TextColor = GHApp.DarkMode ? GHColors.TitleGoldColor : GHColors.DarkGreen;
            lblSubtitle2.TextColor = GHApp.DarkMode ? GHColors.LightYellow : GHColors.SemiDarkGreen;
            //TierTitleLabel.TextColor = GHColors.TitleGoldColor;
            //TierSubNameLabel.TextColor = GHColors.LightYellow;
            InitializeGamepadNavigation();
            EnableScreenScaling(scaler =>
            {
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
                scaler.Keep(AchievementLayout, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                /* The category rows, added by ReadAchievements */
                scaler.Follow(AchievementLayout, GHScaledParts.All);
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
                AchievementLayout.Margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
                CloseButton.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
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
        }
        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
        }


        public void ReadAchievements()
        {
            AchievementTier tier = GHApp.GetAchievementTier();
            if (tier != null)
            {
                lblSubtitle.Text = tier.Name;
                if (tier.SubName != null)
                {
                    lblSubtitle2.Text = tier.SubName;
                    lblSubtitle2.IsVisible = true;
                }
                if (GHApp.IsNewAchievementTierGained())
                {
                    //TierTitleLabel.Text = "New Rank Claimed";
                    TierNameLabel.Text = tier.Name;
                    if (tier.SubName != null)
                    {
                        TierSubNameLabel.Text = tier.SubName;
                        TierSubNameLabel.IsVisible = true;
                    }
                    ImageLeft.Source = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-page.png";
                    ImageRight.Source = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-page.png";
                    TierGrid.IsVisible = true;
                    GHApp.ClearAchievementTierGained();
                }
            }

            AchievementCategory[] achievementList = GHApp.AchievementCategories;
            //lblSubtitle.Text = "Found " + manuallist.Count + " of " + maxManuals + " manuals";
            if (achievementList.Length > 0)
            {
                for(int i = 0; i < achievementList.Length; i++)
                {
                    AchievementCategory ac = achievementList[i];
                    int numCategoryAchievementsGained, numCategoryAchievementsVisible;
                    GHApp.CalculateAchievementsInCategory(i, out numCategoryAchievementsGained, out numCategoryAchievementsVisible);
                    RowImageButton rib = new RowImageButton();
                    rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-category.png";
                    rib.ImgHighFilterQuality = true;
                    rib.LblText = ac.Name + " Achievements";
                    rib.LblTextColor = GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    rib.LblFontSize = 17;
                    rib.SubLblText = numCategoryAchievementsGained + " of " + numCategoryAchievementsVisible + " achievement" + (numCategoryAchievementsVisible != 1 ? "s" : "") + " gained";
                    rib.SubLblTextColor = GHApp.DarkMode ? GHColors.LighterGray : GHColors.DarkerGray;
                    rib.SubLblFontSize = 14;
                    rib.IsSubLblVisible = true;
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
                    rib.BtnCommand = i;
                    rib.BtnClicked += AchievementButton_Clicked;
                    AchievementLayout.Children.Add(rib);
                }
            }
            else
                EmptyLabel.IsVisible = true;

            RefillGamepadNavigation();
        }

        private async void AchievementButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                RowImageButton rib = sender as RowImageButton;
                if (rib != null)
                {
                    await OpenAchievementDetailsPage(rib.BtnCommand);
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                AchievementLayout.IsEnabled = true;
            }
        }

        private async Task OpenAchievementDetailsPage(int categoryId)
        {
            AchievementLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var dispAchievementPage = new AchievementsDisplayPage();
            dispAchievementPage.ReadAchievementCategory(categoryId);
            await GHApp.PushModalPageAsync(dispAchievementPage);
            AchievementLayout.IsEnabled = true;
        }

        private void TierOkButton_Clicked(object sender, EventArgs e)
        {
            TierOkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            TierGrid.IsVisible = false;
            TierOkButton.IsEnabled = true;
        }

        private void TapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            TierOkButton_Clicked(sender, e);
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (GHApp.PushingModalPage) /* Ignore key presses when opening a page */
                return true;
            if (isCtrl || isMeta) /* Nothing should happen with these */
                return false;
            if (!AchievementLayout.IsEnabled) /* Ignore key presses when layout is disabled s*/
                return true;
            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so the match is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                int pendingCategoryId = 0;
                foreach (var child in AchievementLayout.Children)
                {
                    var rib = child as RowImageButton;
                    if (rib != null)
                    {
                        if (!string.IsNullOrEmpty(rib.LblText))
                        {

                            char upperLetter = char.ToUpper(rib.LblText[0]);
                            char lowerLetter = char.ToLower(rib.LblText[0]);
                            if (key == upperLetter || key == lowerLetter)
                            {
                                pendingCategoryId = rib.BtnCommand;
                                handled = true;
                                break;
                            }
                        }
                    }
                }
                if (handled)
                {
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        try
                        {
                            await OpenAchievementDetailsPage(pendingCategoryId);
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
        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            if (TierGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Space || key == GHSpecialKey.Enter))
            {
                if (TierOkButton.IsEnabled)
                    TierOkButton_Clicked(this, EventArgs.Empty);
                return true;
            }
            if (key == GHSpecialKey.Escape)
            {
                ClosePage();
                return true;
            }
            return false;
        }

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

        /* Gamepad focus: the category rows, then Close; the rows are added once the achievements are read, the first
           row taking the focus. The new rank popup has its OK button. B closes the popup or the page as Escape
           does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddButton(CloseButton);
            main.ScrollView = GHGamepadPageNavigator.FindScrollViewAncestor(AchievementLayout);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };

            GHGamepadPageNavigator.Layer layer = _gamepadNavigator.AddOverlay(() => TierGrid.IsVisible);
            layer.AddButton(TierOkButton);
            layer.Back = () => HandleSpecialKeyPress(GHSpecialKey.Escape, false, false, false);
        }

        private void RefillGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.Clear();
            main.AddRowButtons(AchievementLayout);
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
    }
}