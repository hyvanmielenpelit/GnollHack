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
using Xamarin.Essentials;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class OutRipPage : CustomModalPage, ISpecialKeyPressHandlingPage
    {
        GamePage _gamePage;
        GHPublishedWindow _window;
        int _glyph;
        bool _playingReplay = false;

        public OutRipPage(GamePage gamePage, GHPublishedWindow window, GHOutRipInfo outripinfo)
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

            _gamePage = gamePage;
            _window = window;
            _glyph = _window.Glyph;
            NameLabel.Text = outripinfo.PlayerName;
            PointsLabel.Text = outripinfo.Points + " points";
            KillerLabel.Text = outripinfo.Killer;
            _glyphImageSource.ReferenceGamePage = gamePage;
            _glyphImageSource.UseUpperSide = false;
            _glyphImageSource.AutoSize = true;
            _glyphImageSource.Grayed = true;
            _glyphImageSource.Opacity = 0.5f;
            _glyphImageSource.Glyph = _window.Glyph;
            PlayerImage.BindingContext = this;
            _playingReplay = gamePage.PlayingReplay;
            EnableScreenScaling(null);
        }

        /* The tombstone image's width and height in OutRipPage.xaml */
        private const double TombstoneSize = 350.0;

        /* The page has no border and does not scroll: the tombstone fits both ways */
        protected override double GetScreenScaleLimit(double width, double height)
        {
            return GHScreenScaleMath.LargestFittingScale(Math.Min(width, height), 0.0, TombstoneSize);
        }

        private bool _tapHide = false;
#if GNH_MAUI
        private async void TapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private async void TapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            try
            {
                if(!_playingReplay && !_tapHide && GHApp.PageFromTopOfModalNavigationStack() == this)
                {
                    _tapHide = true;
                    OutRipGrid.IsEnabled = false;
                    await GHApp.PopModalPageAsync();
                    _gamePage.GenericButton_Clicked(sender, e, GHConstants.CancelChar);
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        public void CloseOutrip()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        if (!_playingReplay && !_tapHide && GHApp.PageFromTopOfModalNavigationStack() == this)
                        {
                            _tapHide = true;
                            OutRipGrid.IsEnabled = false;
                            await GHApp.PopModalPageAsync();
                            _gamePage.GenericButton_Clicked(this, EventArgs.Empty, GHConstants.CancelChar);
                        }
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

        private GlyphImageSource _glyphImageSource = new GlyphImageSource();

        public GlyphImageSource GlyphImage
        {
            get
            {
                return _glyphImageSource;
            }
        }

        public bool IsGlyphVisible
        {
            get
            {
                return (Math.Abs(_glyph) > 0 && _glyph != GHApp.NoGlyph);
            }
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (!_backPressed)
            {
                _backPressed = true;
            }
            await Task.FromResult(0);
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            if (!_playingReplay && !_tapHide)
                _gamePage.GenericButton_Clicked(sender, e, GHConstants.CancelChar);
        }

        protected override bool OnBackButtonPressed()
        {
            return true;
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            bool handled = false;
            if (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space)
            {
                CloseOutrip();
                return true;
            }
            return handled;
        }
    }
}
