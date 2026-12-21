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
    public partial class AchievementsDisplayPage : CustomModalPage, ICloseablePage, IGHGamepadHandlingPage
    {
        public AchievementsDisplayPage()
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
                scaler.Keep(AchievementLayout, GHScaledParts.Margin);
                scaler.Keep(CloseButton, GHScaledParts.Margin);
                /* The achievement rows, added by ReadAchievementCategory */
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

        public void ReadAchievementCategory(int categoryId)
        {
            if (categoryId < 0 || categoryId >= (int)gui_achievement_categories.NumberOfCategories)
                return;

            int gained, visible;
            GHApp.CalculateAchievementsInCategory(categoryId, out gained, out visible);
            lblHeader.Text = GHApp.AchievementCategories[categoryId].Name;
            lblSubtitle.Text = "Gained " + gained + " of " + visible + " achievement" + (visible != 1 ? "s" : "");
            
            Achievement[] achievementList = GHApp.AchievementDefinitions;
            if (achievementList.Length > 0)
            {
                List<RowImageButton> ribList = new List<RowImageButton>();
                for (int i = 0; i < achievementList.Length; i++)
                {
                    Achievement achievement = achievementList[i];
                    if (achievement == null)
                        continue;
                    if (categoryId >= 0 && achievement.CategoryId != categoryId)
                        continue;
                    if (!GHApp.IsAchievementVisible(i))
                        continue;

                    bool isAchieved = GHApp.IsAchievementGained(i);
                    RowImageButton rib = new RowImageButton();
                    rib.ImgSourcePath = "resource://" + GHApp.AppResourceName 
                        + ".Assets.UI."
                        + (isAchieved ? "achievement-gained" : "achievement-locked") 
                        + ".png";
                    rib.ImgHighFilterQuality = true;
                    rib.LblText = achievement.Name;
                    rib.LblTextColor = isAchieved ? (GHApp.DarkMode ? GHColors.TitleGoldColor : GHColors.SemiDarkGreen) : (GHApp.DarkMode ? GHColors.White : GHColors.Black);
                    rib.LblFontSize = 17;
                    rib.SubLblText = achievement.Description;
                    rib.SubLblTextColor = isAchieved ? (GHApp.DarkMode ? GHColors.LightYellow : GHColors.DarkGreen) : (GHApp.DarkMode ? GHColors.LighterGray : GHColors.DarkerGray);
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
                    //rib.BtnClicked += AchievementButton_Clicked;
                    ribList.Add(rib);
                }
                ribList.Sort((a, b) => 
                {
                    int gainDiff = (GHApp.IsAchievementGained(a.BtnCommand) ? 1 : 0) - (GHApp.IsAchievementGained(b.BtnCommand) ? 1 : 0);
                    if (gainDiff != 0)
                        return -gainDiff;
                    int catDiff = achievementList[a.BtnCommand].SubCategoryId - achievementList[b.BtnCommand].SubCategoryId;
                    if (catDiff != 0)
                        return catDiff;
                    return string.Compare(achievementList[a.BtnCommand].SortName, achievementList[b.BtnCommand].SortName); 
                });
                foreach(var rib in ribList)
                    AchievementLayout.Children.Add(rib);
            }
            else
                EmptyLabel.IsVisible = true;

            RefillGamepadNavigation();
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

        /* Gamepad focus: the achievement rows, focused only to scroll the list as A does nothing on them, then Close;
           the rows are added once the category is read, the first row taking the focus. B closes the page as Escape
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
        }

        private void RefillGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.Clear();
            foreach (var child in AchievementLayout.Children)
            {
                RowImageButton rib = child as RowImageButton;
                if (rib != null)
                    main.Add(rib, null, null);
            }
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