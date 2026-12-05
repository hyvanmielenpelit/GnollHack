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
    /* Replays: starting and restarting a replay and its engine thread, the controls for speed, pause, next and
       go to turn, the header label, and the performance suite mode. */
    public partial class GamePage
    {
        public async Task StartReplay(string replayFileName, int fromTurn)
        {
            await StartGame(replayFileName, fromTurn);
        }

        private string _replayFileName = null;
        public string ReplayFileName { get { return Interlocked.CompareExchange(ref _replayFileName, null, null); } set { Interlocked.Exchange(ref _replayFileName, value); } }
        public bool PlayingReplay { get { return ReplayFileName != null; } }

        public async Task RestartReplay()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                /* Replay thread should have finished by now since it does not have any outstanding things to do, but wait for 50 millisecs just in case if this is not the case */

                if (GHApp.GnhThread?.IsAlive ?? false)
                    await Task.Delay(50);

                //CurrentGame = null;
                GHApp.CurrentGHGame = null;
                GHApp.GnhThread = null;

                /* Collect garbage at this point */
                AppUtils.CollectGarbage();
                await Task.Delay(50);

                Thread t = new Thread(new ThreadStart(GNHThreadProcForReplay));
                GHApp.GnhThread = t;
                t.Start();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        protected void GNHThreadProcForReplay()
        {
            try
            {
                GHApp.ClearReplayRestartHandover();
                GHGame curGame = new GHGame(RunGnollHackFlags.PlayingReplay);
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                GHApp.PlayReplay(curGame, ReplayFileName);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProcForReplay crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Replay engine crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        public void RequestEndReplayFile()
        {
            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.EndReplayFile));
        }


        private void ReplayQuitButton_Clicked(object sender, EventArgs e)
        {
            GHApp.StopReplay = true;
            UpdateReplayHeaderLabel();
        }

        private void UpdateReplaySpeedButtons()
        {
            double speed = GHApp.ReplaySpeed;
            ReplayFasterButton.Text = string.Format("{0:0.##}x", speed * 2);
            ReplaySlowerButton.Text = string.Format("{0:0.##}x", speed / 2);
            if(GHApp.ReplaySpeed >= 128)
            {
                ReplayFasterButton.TextColor = GHColors.Gray;
                ReplayFasterButton.IsEnabled = false;
            }
            else
            {
                ReplayFasterButton.TextColor = GHColors.White;
                ReplayFasterButton.IsEnabled = true;
            }
            if (GHApp.ReplaySpeed <= 1.0/128)
            {
                ReplaySlowerButton.TextColor = GHColors.Gray;
                ReplaySlowerButton.IsEnabled = false;
            }
            else
            {
                ReplaySlowerButton.TextColor = GHColors.White;
                ReplaySlowerButton.IsEnabled = true;
            }
            if (_replayControlsLocked)
                ApplyReplayControlsLock();
            UpdateReplayHeaderLabel();
        }

        /* Playback controls other than Quit are locked while a performance suite drives the
           replay; Quit stays available and aborts the suite. UI thread only. */
        private bool _replayControlsLocked = false;

        public void SetReplayControlsLocked(bool locked)
        {
            _replayControlsLocked = locked;
            if (locked)
                ApplyReplayControlsLock();
            else
            {
                ReplayPauseButton.IsEnabled = true;
                ReplayGotoButton.IsEnabled = true;
                ReplayGotoButton.TextColor = GHColors.White;
                ReplayNextButton.IsEnabled = true;
                ReplayNextButton.TextColor = GHColors.White;
                UpdateReplayPauseButton();
                UpdateReplaySpeedButtons();
            }
        }

        /* Set for a game page a performance suite drives: the view is fixed at a canonical state the
           viewer cannot change, and zoom is not saved to Preferences. UI thread only. */
        private bool _performanceSuiteMode = false;

        public void EnterPerformanceSuiteMode()
        {
            _performanceSuiteMode = true;
            SetReplayControlsLocked(true);

            ExitZoomMini();
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            if (MapNoClipMode)
                ToggleAutoCenterModeButton_Clicked(null, null);
            lock (_mapOffsetLock)
            {
                MapFontSize = DefaultMapFontSize;
                MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
                MapFontMiniRelativeSize = 1.0f;
                _mapOffsetX = 0;
                _mapOffsetY = 0;
                _mapMiniOffsetX = 0;
                _mapMiniOffsetY = 0;
            }
            if (ForceAllMessages)
                ForceAllMessages = false;
            ShowExtendedStatusBar = false;
            DebugDashboardCollapsed = false;
            DebugDashboardLogCollapsed = false;
            MenuDashboardCollapsed = false;
            MenuDashboardLogCollapsed = false;

            ToggleZoomMiniButton.IsEnabled = false;
            ToggleZoomAlternateButton.IsEnabled = false;
            ToggleAutoCenterModeButton.IsEnabled = false;
            ToggleZoomMiniButton.Opacity = 0.5;
            ToggleZoomAlternateButton.Opacity = 0.5;
            ToggleAutoCenterModeButton.Opacity = 0.5;
        }

        private void ApplyReplayControlsLock()
        {
            ReplayPauseButton.IsEnabled = false;
            ReplayPauseButton.TextColor = GHColors.Gray;
            ReplaySlowerButton.IsEnabled = false;
            ReplaySlowerButton.TextColor = GHColors.Gray;
            ReplayFasterButton.IsEnabled = false;
            ReplayFasterButton.TextColor = GHColors.Gray;
            ReplayGotoButton.IsEnabled = false;
            ReplayGotoButton.TextColor = GHColors.Gray;
            ReplayNextButton.IsEnabled = false;
            ReplayNextButton.TextColor = GHColors.Gray;
        }

        /* Pauses or resumes the replay and shows it on the Pause/Play button; UI thread only */
        public void SetReplayPaused(bool paused)
        {
            GHApp.PauseReplay = paused;
            UpdateReplayPauseButton();
        }

        private void UpdateReplayPauseButton()
        {
            if(GHApp.PauseReplay)
            {
                ReplayPauseButton.Text = "Play";
                ReplayPauseButton.TextColor = GHColors.BrighterGreen;
                ReplaySlowerButton.IsVisible = false;
                ReplayFasterButton.IsVisible = false;
                ReplayGotoButton.IsVisible = true;
                ReplayNextButton.IsVisible = true;
            }
            else
            {
                ReplayPauseButton.Text = "Pause";
                ReplayPauseButton.TextColor = GHColors.Yellow;
                ReplaySlowerButton.IsVisible = true;
                ReplayFasterButton.IsVisible = true;
                ReplayGotoButton.IsVisible = false;
                ReplayNextButton.IsVisible = false;
            }
            if (_replayControlsLocked)
                ApplyReplayControlsLock();

            UpdateReplayHeaderLabel();
        }

        private static bool HasNonZeroDigit(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] >= '1' && text[i] <= '9')
                    return true;
            }
            return false;
        }

        /* Replaces the replay header text while non-null, e.g. a performance suite's
           progress, and hides the replay's real time, which shares the header's row;
           UI thread only */
        private string _replayHeaderOverride = null;

        public void SetReplayHeaderOverride(string text)
        {
            _replayHeaderOverride = text;
            ReplayRealTimeLabel.IsVisible = text == null;
            UpdateReplayHeaderLabel();
        }

        private void UpdateReplayHeaderLabel()
        {
            string headerOverride = _replayHeaderOverride;
            if (headerOverride != null)
            {
                if (ReplayHeaderLabel.Text != headerOverride)
                    ReplayHeaderLabel.Text = headerOverride;
                return;
            }

            int currentTurn = GHApp.ReplayTurn;
            int gotoTurn = GHApp.GoToTurn;
            string searchPattern = GHApp.ReplaySearchRegexString;
            int originalTurn = GHApp.OriginalReplayTurn;
            if (GHApp.StopReplay)
            {
                ReplayHeaderLabel.Text = "Stopping Replay...";
                ReplayHeaderLabel.TextColor = GHColors.BrighterRed;
            }
            else if (gotoTurn >= 0)
            {
                double percentage = currentTurn <= originalTurn ? 0.0 : gotoTurn <= originalTurn ? 1.0 : currentTurn < gotoTurn ? (currentTurn - originalTurn) / (gotoTurn - originalTurn) : 1.0;
                if(percentage > 0.0)
                    ReplayHeaderLabel.Text = string.Format("Rewinding to T:{0} ({1:0.#}%)", gotoTurn, percentage * 100);
                else
                    ReplayHeaderLabel.Text = string.Format("Rewinding to T:{0}...", gotoTurn);

                ReplayHeaderLabel.TextColor = GHColors.LightBlue;
            }
            else if (searchPattern != null)
            {
                ReplayHeaderLabel.Text = string.Format("Searching for \'{0}\' (T:{1})", searchPattern, GHApp.ReplayTurn);
                ReplayHeaderLabel.TextColor = GHColors.LightBlue;
            }
            else
            {
                if (GHApp.PauseReplay)
                {
                    ReplayHeaderLabel.Text = string.Format("Speed: Paused at {0:0.##}x", GHApp.ReplaySpeed);
                    ReplayHeaderLabel.TextColor = GHColors.Yellow;
                }
                else
                {
                    ReplayHeaderLabel.Text = string.Format("Speed: {0:0.##}x", GHApp.ReplaySpeed);
                    ReplayHeaderLabel.TextColor = GHColors.White;
                }
            }
        }
        private void ReplayFasterButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if(GHApp.ReplaySpeed < 128)
            {
                GHApp.ReplaySpeed = GHApp.ReplaySpeed * 2;
                UpdateReplaySpeedButtons();
            }
        }


        private void ReplaySlowerButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if (GHApp.ReplaySpeed > 1.0 / 128)
            {
                GHApp.ReplaySpeed = GHApp.ReplaySpeed / 2;
                UpdateReplaySpeedButtons();
            }
        }

        private void ReplayPauseButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            GHApp.PauseReplay = !GHApp.PauseReplay;
            UpdateReplayPauseButton();
        }

        private void ReplayGotoButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            if (GotoStylePicker.SelectedIndex < 1)
                GotoTurnEntryText.Text = "";
            GotoTurnEntryText.IsEnabled = true;
#if GNH_MAUI
            GotoTurnFrame.Stroke = SolidColorBrush.Black;
#else
            GotoTurnFrame.BorderColor = GHColors.Black;
#endif
            GotoTurnOkButton.IsEnabled = true;
            GotoTurnCancelButton.IsEnabled = true;
            if (GotoStylePicker.SelectedIndex < 0)
                GotoStylePicker.SelectedIndex = 0;
            GotoTurnGrid.IsVisible = true;
        }

        private void ReplayNextButton_Clicked(object sender, EventArgs e)
        {
            if (_replayControlsLocked)
                return;
            ReplayNextButton.IsEnabled = false;
            if (GHApp.ReplayTurn >= 0)
            {
                GHApp.GoToTurn = GHApp.ReplayTurn + 1;
            }
            UpdateReplayHeaderLabel();
            ReplayNextButton.IsEnabled = true;
        }

        private void GotoTurnOkButton_Clicked(object sender, EventArgs e)
        {
            GotoTurnOkButton.IsEnabled = false;
            GotoTurnCancelButton.IsEnabled = false;

            switch(GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    if (string.IsNullOrWhiteSpace(GotoTurnEntryText.Text))
                    {
                        GHApp.GoToTurn = -1;
                    }
                    else
                    {
                        string txt = GotoTurnEntryText.Text.Trim();
                        if (int.TryParse(txt, out int turn))
                        {
                            GHApp.GoToTurn = turn;
                        }
                        else
                        {
#if GNH_MAUI
                            GotoTurnFrame.Stroke = SolidColorBrush.Red;
#else
                            GotoTurnFrame.BorderColor = GHColors.Red;
#endif
                            GotoTurnEntryText.Focus();
                            GotoTurnOkButton.IsEnabled = true;
                            GotoTurnCancelButton.IsEnabled = true;
                            return;
                        }
                    }
                    break;
                case 1:
                    if (!GHUtils.IsValidRegex(GotoTurnEntryText.Text))
                    {
                        GHApp.ReplaySearchRegexString = null;
                    }
                    else
                    {
                        string pattern = GotoTurnEntryText.Text.Trim();
                        if (GHUtils.IsValidRegex(pattern))
                        {
                            GHApp.ReplaySearchRegexString = pattern;
                        }
                        else
                        {
#if GNH_MAUI
                            GotoTurnFrame.Stroke = SolidColorBrush.Red;
#else
                            GotoTurnFrame.BorderColor = GHColors.Red;
#endif
                            GotoTurnEntryText.Focus();
                            GotoTurnOkButton.IsEnabled = true;
                            GotoTurnCancelButton.IsEnabled = true;
                            return;
                        }
                    }
                    break;
            }
            UpdateReplayHeaderLabel();
            GotoTurnGrid.IsVisible = false;
            GotoTurnEntryText.Unfocus();
            GotoTurnEntryText.IsEnabled = false;
        }

        private void GotoTurnCancelButton_Clicked(object sender, EventArgs e)
        {
            GotoTurnOkButton.IsEnabled = false;
            GotoTurnCancelButton.IsEnabled = false;

            switch (GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    GHApp.GoToTurn = -1;
                    break;
                case 1:
                    GHApp.ReplaySearchRegexString = null;
                    break;
            }
            UpdateReplayHeaderLabel();

            GotoTurnGrid.IsVisible = false;
            GotoTurnEntryText.Unfocus();
            GotoTurnEntryText.IsEnabled = false;
        }

        private void GotoStylePicker_SelectedIndexChanged(object sender, EventArgs e)
        {
            GotoTurnEntryText.Text = "";
            switch (GotoStylePicker.SelectedIndex)
            {
                default:
                    break;
                case 0:
                    GotoTurnEntryText.Keyboard = Keyboard.Numeric;
                    GotoTurnEntryText.Placeholder = "Enter the turn here";
                    break;
                case 1:
                    GotoTurnEntryText.Keyboard = Keyboard.Default;
                    GotoTurnEntryText.Placeholder = "Enter regular expression";
                    break;
            }
        }

        private void GotoTurnEntryText_Completed(object sender, EventArgs e)
        {
            if(ReplayGrid.IsVisible && GotoTurnOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                GotoTurnOkButton_Clicked(sender, e);
            }
        }
    }
}
