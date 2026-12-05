using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    /* Yes/no questions: the response buttons the game shows for a question, their images and presses, and the
       confirmation box. */
    public partial class GamePage
    {
        private GlyphImageSource _ynImageSource = new GlyphImageSource();
        private string _ynResponses = null;
        private int _ynDefaultResponse = 0; /* the default answer character of the shown y/n question, 0 = none */
        private void ShowYnResponses(int style, int attr, int color, int glyph, string title, string question, string responses, string descriptions, string introline, ulong ynflags, int defaultResponse)
        {
            _ynDefaultResponse = defaultResponse;
            string[] descr_list = null;
            if (descriptions != null)
            {
                descr_list = descriptions.Split('\n');
            }

            /* Title Label */
            if (title == null)
            {
                YnTitleLabel.IsVisible = false;
                YnTitleLabel.Text = "";
                YnTitleLabel.TextColor = GHColors.White;
            }
            else
            {
                YnTitleLabel.Text = title;
                YnTitleLabel.IsVisible = true;
                YnQuestionLabel.TextColor = GHColors.White;
                switch (style)
                {
                    case (int)yn_function_styles.YN_STYLE_MONSTER_QUESTION:
                        YnTitleLabel.TextColor = _titleGoldColor;
                        break;
                    default:
                        YnTitleLabel.TextColor = UIUtils.NHColor2XColor(color, attr, false, true);
                        break;
                }
            }

            /* Title Glyph */
            YnImage.Source = null;
            if (glyph != 0 && glyph != GHApp.NoGlyph)
            {
                YnTitleLayout.HorizontalOptions = LayoutOptions.Start;
                _ynImageSource.ReferenceGamePage = this;
                _ynImageSource.UseUpperSide = (ynflags & 1) != 0;
                _ynImageSource.Glyph = glyph;
                _ynImageSource.AutoSize = true;
                YnImage.ActiveGlyphImageSource = _ynImageSource;
                YnImage.IsVisible = true;
            }
            else
            {
                YnTitleLayout.HorizontalOptions = LayoutOptions.Center;
                YnImage.IsVisible = false;
            }

            if (!YnImage.IsVisible && !YnTitleLabel.IsVisible)
                YnTitleLayout.IsVisible = false;
            else
                YnTitleLayout.IsVisible = true;

            string txt;
            /* Question */
            if(!string.IsNullOrWhiteSpace(introline))
                txt = introline + " ";
            else
                txt = "";

            if (!string.IsNullOrWhiteSpace(question))
                txt += question;

            YnQuestionLabel.Text = txt;

            /* Buttons */
            LabeledImageButton[] btnList = { ZeroButton, FirstButton, SecondButton, ThirdButton, FourthButton };
            if (responses == null || responses.Length == 0)
                return;
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    if (i < responses.Length)
                    {
                        btnList[i].BtnLetter = responses[i];
                        if (descriptions != null && descr_list != null && descr_list.Length > i)
                            btnList[i].LblText = descr_list[i];
                        else
                            btnList[i].LblText = btnList[i].BtnLetter.ToString();
                        btnList[i].IsVisible = true;
                    }
                    else
                    {
                        btnList[i].BtnLetter = '?';
                        btnList[i].LblText = "?";
                        btnList[i].IsVisible = false;
                    }
                    btnList[i].ImgSourcePath = GetYnImgSourcePath(btnList[i].BtnLetter, btnList[i].LblText);
                    //if (PlayingReplay)
                    //    btnList[i].IsEnabled = false;
                }
            }
            _ynResponses = responses;

            float inverseCanvasScale = GHApp.DisplayDensity;
            float customScale = GHApp.CustomScreenScale;
            bool usingDesktopButtons = DesktopButtons;
            bool usingSimpleCmdLayout = UseSimpleCmdLayout;
            bool showShortcuts = GHApp.ShowKeyboardShortcuts;
            int stoneButtonRows = StoneButtonGrid.RowDefinitions?.Count ?? 0;
            for (int i = 0; i < 5; i++)
                btnList[i].SetSideSize(_currentPageWidth, _currentPageHeight, usingDesktopButtons, usingSimpleCmdLayout, false, stoneButtonRows, inverseCanvasScale, customScale);

            YnButtonStack.HeightRequest = btnList[0].GridHeight;
            switch(style)
            {
                case (int)yn_function_styles.YN_STYLE_END:
                    YnGrid.BackgroundColor = GHColors.VeryTransparentBlack;
                    YnFrame.BackgroundColor = GHColors.LessTransparentBlack;
                    break;
                default:
                    YnGrid.BackgroundColor = GHColors.SemiTransparentBlack;
                    YnFrame.BackgroundColor = GHColors.SemiTransparentBlack;
                    break;
            }
            InitYnGamepadFocus();
            YnGrid.IsVisible = true;
        }

        private string GetYnImgSourcePath(char ch, string desc)
        {
            string res = "resource://" + GHApp.AppResourceName + ".Assets.UI.missing_icon.png";
            switch (ch)
            {
                case 'm':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.name.png";
                    break;
                case 's':
                case 'i':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.inventory.png";
                    break;
                case 'd':
                    if (desc != null && desc.Length >= 4 && desc.Substring(0, 4) == "Drop")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.dropmany.png";
                    else if (desc == "Disarm")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yes.png";
                    break;
                case 'y':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yes.png";
                    break;
                case 'n':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.no.png";
                    break;
                case 'q':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.cancel.png";
                    break;
                case 'a':
                    if (desc == "Auto")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.autostash.png";
                    else
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.yestoall.png";
                    break;
                case 'r':
                    res = "resource://" + GHApp.AppResourceName + ".Assets.UI.rightring.png";
                    break;
                case 'l':
                    if (desc == "Load")
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.load.png";
                    else
                        res = "resource://" + GHApp.AppResourceName + ".Assets.UI.leftring.png";
                    break;
                default:
                    break;
            }
            return res;
        }

        private void HideYnResponses()
        {
            YnGrid.IsVisible = false;
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.YnAnswer);
        }

        private void YnButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            LabeledImageButton ghb = sender as LabeledImageButton;
            if (ghb != null)
                YnButton_Pressed(sender, e, ghb.GHCommand);
        }

        private void YnButton_Pressed(object sender, EventArgs e, int resp)
        {
            /* This is slightly slower and flickers less with two consecutive yn questions than a direct call to HideYnResponses() */
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                curGame.RequestQueue.Enqueue(new GHRequest(curGame, GHRequestType.HideYnResponses));
                GenericButton_Clicked(sender, e, resp);
            }
        }

        public async Task YnConfirmation(string title, string text, string accept, string cancel)
        {
            bool res = await AppUtils.DisplayMessageBox(this, title != null ? title : "Confirmation", text != null ? text : "Confirm?",
                accept != null ? accept : "Yes", cancel != null ? cancel : "No");

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.YnConfirmation, res));
        }
    }
}
