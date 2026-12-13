using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;


#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using GnollHackX.Controls;
using Xamarin.Forms;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class NamePage : CustomModalPage, ICloseablePage, ISpecialKeyPressHandlingPage, IGHGamepadHandlingPage
    {
        public Regex ValidationExpression { get; set; }
        private GHGame _currentGame;
        private GamePage _gamePage;
        private string _replayEnteredName = null;

        public NamePage(GamePage gamePage, string modeName, string modeDescription, string replayEnteredPlayerName)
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
#if GNH_MAUI
            Loaded += ContentPage_Loaded;
#else
            Appearing += ContentPage_Loaded;
#endif
            ValidationExpression = new Regex(@"^[A-Za-z0-9_]{1,31}$");
            _currentGame = GHApp.CurrentGHGame;
            _gamePage = gamePage;
            _replayEnteredName = replayEnteredPlayerName;

            /* The entry backgrounds of SettingsPage, which shares this page's background */
            if(GHApp.DarkMode)
            {
                WhatNameLabel.TextColor = GHColors.White;
                eName.TextColor = GHColors.White;
                eName.BackgroundColor = GHColors.PickerDarkModeBkgColor;
            }
            else
            {
                eName.BackgroundColor = GHColors.PickerLightModeBkgColor;
            }

            if (!string.IsNullOrWhiteSpace(modeName))
            {
                lblModeName.Text = "Game is in " + modeName;
                lblModeName.IsVisible = true;
                if (!string.IsNullOrWhiteSpace(modeDescription))
                {
                    lblModeDescription.Text = modeDescription;
                    lblModeDescription.IsVisible = true;
                }
                else
                {
                    lblModeDescription.Text = "";
                    lblModeDescription.IsVisible = false;
                }
            }
            else
            {
                lblModeName.Text = "";
                lblModeDescription.Text = "";
                lblModeName.IsVisible = false;
                lblModeDescription.IsVisible = false;
            }
            if(_gamePage.PlayingReplay)
            {
                mainStack.IsEnabled = false;
                btnOK.IsEnabled = false;
                btnCancel.IsEnabled = false;                
            }
            InitializeGamepadNavigation();
        }

        private async void btnOK_Clicked(object sender, EventArgs e)
        {
            try
            {
                await DoPressOk();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                btnOK.IsEnabled = true;
                btnCancel.IsEnabled = true;
            }
        }

        private async Task DoPressOk()
        {
            btnOK.IsEnabled = false;
            btnCancel.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            if (string.IsNullOrWhiteSpace(eName.Text))
            {
                lblError.TextColor = GHColors.Red;
                lblError.Text = "Please enter a name.";
                btnOK.IsEnabled = true;
                btnCancel.IsEnabled = true;
                return;
            }

            string usedName = eName.Text.Trim();
            if (!ValidationExpression.IsMatch(usedName))
            {
                lblError.TextColor = GHColors.Red;
                lblError.Text = "Name is invalid.";
                btnOK.IsEnabled = true;
                btnCancel.IsEnabled = true;
                return;
            }

            await GHApp.PopModalPageAsync();
            _currentGame?.ResponseQueue.Enqueue(new GHResponse(_currentGame, GHRequestType.AskName, usedName));
        }

        private void ReplayDoEnterName()
        {
            /* Callers are a dispatcher timer tick and the UI thread */
            eName.Text = _replayEnteredName;
        }

        private void FocusToEnterName()
        {
            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            eName.Focus();
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed)
            {
                _backPressed = true;
                //await GHApp.Navigation.PopModalAsync();
            }
            await Task.FromResult(0);
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            _gamepadNavigator.Attach();
        }

        private void ContentPage_Loaded(object sender, EventArgs e)
        {
            if (_gamePage.PlayingReplay)
            {
                if (!string.IsNullOrWhiteSpace(_replayEnteredName))
                {
#if GNH_MAUI
                    var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                    timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
                    timer.IsRepeating = false;
                    timer.Tick += (s, e) => { ReplayDoEnterName(); };
                    timer.Start();
#else
                    Device.StartTimer(TimeSpan.FromMilliseconds(GHConstants.ReplayAskNameDelay1), () =>
                    {
                        ReplayDoEnterName();
                        return false;
                    });
#endif
                }
            }
            else
            {
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(GHConstants.KeyboardFocusDelay);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { FocusToEnterName(); };
                timer.Start();
#else
                eName.Focus();
#endif
            }
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
            /* Before unfocusing, which only marks the keyboard closed */
            GHScreenKeyboard.Hide();
            eName.Unfocus();
            eName.IsEnabled = false;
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

                WhatNameLabel.Margin = UIUtils.GetHeaderMarginWithBorderWithBottom(bkgView.BorderStyle, width, height, 30.0);
            }
        }

        private async void btnCancel_Clicked(object sender, EventArgs e)
        {
            try
            {
                await DoPressCancel();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        public void PressCancel()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await DoPressCancel();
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

        public async Task DoPressCancel()
        {
            btnOK.IsEnabled = false;
            btnCancel.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            await GHApp.PopModalPageAsync();
            _currentGame?.ResponseQueue.Enqueue(new GHResponse(_currentGame, GHRequestType.AskName, ""));
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so it is set here rather
                   than inside the dispatched lambda, which yields at its first await */
                if (key == GHSpecialKey.Escape)
                {
                    if (btnCancel.IsEnabled)
                    {
                        handled = true;
                        MainThread.BeginInvokeOnMainThread(async () =>
                        {
                            try
                            {
                                await DoPressCancel();
                            }
                            catch (Exception ex)
                            {
                                GHApp.ReportCaughtException(ex);
                            }
                        });
                    }
                }
                else if (key == GHSpecialKey.Enter)
                {
                    if (btnOK.IsEnabled)
                    {
                        handled = true;
                        MainThread.BeginInvokeOnMainThread(async () =>
                        {
                            try
                            {
                                await DoPressOk();
                            }
                            catch (Exception ex)
                            {
                                GHApp.ReportCaughtException(ex);
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
            return handled;
        }

        public void ClosePage()
        {
            HandleSpecialKeyPress(GHSpecialKey.Escape, false, false, false);
        }

        private async void eName_Completed(object sender, EventArgs e)
        {
            try
            {
                if (btnOK.IsEnabled)
                {
                    await DoPressOk();
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                btnOK.IsEnabled = true;
                btnCancel.IsEnabled = true;
            }
        }

        protected override bool OnBackButtonPressed()
        {
            return true;
        }

        /* Gamepad focus: the name field, OK and Cancel, starting on the field. A on the field opens the on-screen
           keyboard, whose Enter submits through Completed as OK does; B while the field is being edited ends the
           edit, otherwise it cancels as Escape does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            main.AddEntry(eName, null, GHScreenKeyboardMode.SingleLine);
            main.AddButton(btnOK);
            main.AddButton(btnCancel);
            main.HorizontalMoves = true;
            main.SetInitialFocus(eName);
            main.Back = () =>
            {
                ClosePage();
                return true;
            };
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