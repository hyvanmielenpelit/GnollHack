using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SkiaSharp;


#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace GnollHackM
#else
using GnollHackX.Controls;
using SkiaSharp.Views.Forms;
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
            EnableScreenScaling(scaler =>
            {
                /* Sized by UpdatePremadeNameHint from the Gamepad Hint Size setting */
                scaler.Skip(GamepadHintCanvas);
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(WhatNameLabel, GHScaledParts.Margin);
                scaler.FitWidth = NameFitWidth;
            });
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
            GHGamepadService.StateChanged += GamepadService_StateChanged;
            UpdatePremadeNameHint();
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
            GHGamepadService.StateChanged -= GamepadService_StateChanged;
            GamepadHintCanvas.IsVisible = false;
            GHGamepadHintRenderer hintRenderer = _gamepadHintRenderer;
            _gamepadHintRenderer = null;
            if (hintRenderer != null)
                hintRenderer.Dispose();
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
                GamepadHintCanvas.Margin = UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height);
            }
        }

        /* The 320 DIP name entry and mainStack's padding, in NamePage.xaml */
        private const double NameFitWidth = 340.0;

        /* mainStack's scaled content at 100%: its padding, the question, the entry, the two-line rule, the error line,
           the buttons, the two mode lines and six 6 DIP gaps, rounded up */
        private const double NameContentHeight = 280.0;

        /* The page does not scroll: mainStack fits between the question's top margin and the hint strip */
        protected override double GetScreenScaleLimit(double width, double height)
        {
            double fixedHeight = UIUtils.GetHeaderMarginWithBorderWithBottom(bkgView.BorderStyle, width, height, 30.0).Top + 30.0
                + GamepadHintRowHeight * GHApp.GamepadHintScale
                + UIUtils.GetFooterMarginWithBorder(bkgView.BorderStyle, width, height).Bottom;
            return Math.Min(base.GetScreenScaleLimit(width, height),
                GHScreenScaleMath.LargestFittingScale(height, fixedHeight, NameContentHeight));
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
           edit, otherwise it cancels as Escape does. Y, LT/RT and LB/RB put a premade name (GHPremadeNames) in the field
           and move the focus to OK; a hint strip at the bottom names them while the controller is in use. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        /* The premade name the controller last put in a name field, for the rest of the app session; UI thread only */
        private static int _premadeIndex = 0;
        private static int _premadeNumber = 0;

        private const double GamepadHintRowHeight = 40.0;     /* GamepadHintCanvas's XAML height, at 100% */
        private const float GamepadHintFontSize = 13f;        /* the hint strip's label size */
        private const int GamepadHintMinimumCount = 2;        /* hints kept when dropping ones that do not fit */
        private readonly List<GHGamepadHint> _gamepadHints = new List<GHGamepadHint>();
        private readonly List<GHGamepadHint> _gamepadPaintHints = new List<GHGamepadHint>();
        private GHGamepadHintRenderer _gamepadHintRenderer;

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
            if (HandlePremadeNameButton(e))
                return true;
            return _gamepadNavigator.HandleButton(e);
        }

        /* Y puts the current premade name in the field, LT/RT step the name and LB/RB its number; each then focuses OK.
           False leaves the event to the navigator: the press that reveals the UI, replays and a closing page. */
        private bool HandlePremadeNameButton(GHGamepadButtonEvent e)
        {
            if (e.RevealsUi || _gamePage.PlayingReplay || GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen)
                return false;
            if (!btnOK.IsEnabled || !eName.IsEnabled)
                return false;
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            int nameDir = 0;
            int numberDir = 0;
            bool act;
            switch (e.Button)
            {
                case GHGamepadButton.Y:
                    act = pressed;
                    break;
                case GHGamepadButton.LT:
                case GHGamepadButton.RT:
                    act = pressed;
                    nameDir = e.Button == GHGamepadButton.LT ? -1 : 1;
                    break;
                case GHGamepadButton.LB:
                case GHGamepadButton.RB:
                    act = pressed || e.Kind == GHGamepadButtonEventKind.Repeat;
                    numberDir = e.Button == GHGamepadButton.LB ? -1 : 1;
                    break;
                default:
                    return false;
            }
            if (act)
                ApplyPremadeName(nameDir, numberDir);
            return true;
        }

        /* Continues from the field when it holds a premade name, otherwise from the remembered one. Hide also clears the
           keyboard state left set when the on-screen keyboard was closed on its own side. */
        private void ApplyPremadeName(int nameDir, int numberDir)
        {
            if (GHScreenKeyboard.IsShown)
                GHScreenKeyboard.Hide();
            int index, number;
            if (!GHPremadeNames.TryParse(eName.Text, out index, out number))
            {
                index = _premadeIndex;
                number = _premadeNumber;
            }
            index = GHPremadeNames.StepIndex(index, nameDir);
            number = GHPremadeNames.StepNumber(number, numberDir);
            _premadeIndex = index;
            _premadeNumber = number;
            eName.Text = GHPremadeNames.Format(index, number);
            lblError.Text = "";
            _gamepadNavigator.Main.Focus.SetFocus(btnOK);
            _gamepadNavigator.RefreshVisuals();
        }

        private void GamepadService_StateChanged()
        {
            UpdatePremadeNameHint();
        }

        /* The hint strip names the premade name buttons while the controller is the active input */
        private void UpdatePremadeNameHint()
        {
            if (_gamepadHints.Count == 0)
                GHPremadeNames.AddHints(_gamepadHints);
            bool show = GHGamepadService.IsActive && !_gamePage.PlayingReplay;
            double hintHeight = Math.Round(GamepadHintRowHeight * GHApp.GamepadHintScale);
            if (GamepadHintCanvas.HeightRequest != hintHeight)
                GamepadHintCanvas.HeightRequest = hintHeight;
            if (GamepadHintCanvas.IsVisible != show)
                GamepadHintCanvas.IsVisible = show;
            if (show)
                GamepadHintCanvas.InvalidateSurface();
        }

        /* One line centered at the bottom, above the border, dropping the last hints while the row needs two lines */
        private void GamepadHintCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            if (_gamepadHints.Count == 0)
                return;
            if (_gamepadHintRenderer == null)
            {
                GHGamepadHintRenderer created = new GHGamepadHintRenderer();
                created.LabelTypeface = GHApp.LatoRegular;
                created.BoldTypeface = GHApp.LatoBold;
                _gamepadHintRenderer = created;
            }
            GHGamepadHintRenderer renderer = _gamepadHintRenderer;
            int pixelWidth = e.Info.Width;
            int pixelHeight = e.Info.Height;
            double dipWidth = GamepadHintCanvas.Width;
            float scale;
            if (dipWidth > 0 && pixelWidth > 0)
                scale = (float)(pixelWidth / dipWidth);
            else
                scale = GHApp.DisplayDensity > 0 ? GHApp.DisplayDensity : 1.0f;

            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            float baseFontSize = GamepadHintFontSize * scale;
            float fontSize = baseFontSize * GHApp.GamepadHintScale;
            float maxWidth = pixelWidth - 2f * fontSize * GHGamepadHintRenderer.BackingPadOfFont;
            GHGamepadStyle style = GHGamepadService.Style;
            _gamepadPaintHints.Clear();
            _gamepadPaintHints.AddRange(_gamepadHints);
            renderer.LayoutRow(_gamepadPaintHints, style, fontSize, maxWidth);
            while (renderer.LineCount > 1 && _gamepadPaintHints.Count > GamepadHintMinimumCount)
            {
                _gamepadPaintHints.RemoveAt(_gamepadPaintHints.Count - 1);
                renderer.LayoutRow(_gamepadPaintHints, style, fontSize, maxWidth);
            }
            if (renderer.LineCount > 1)
                renderer.LayoutRowWithin(_gamepadPaintHints, style, fontSize, baseFontSize, maxWidth, 1);
            if (renderer.LineCount == 0)
                return;

            float bottomY = pixelHeight * 0.5f + renderer.RowHeight * 0.5f;
            renderer.DrawRow(canvas, _gamepadPaintHints, style, pixelWidth * 0.5f, bottomY, 1.0f, true);
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }
    }
}