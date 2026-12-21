using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO.Compression;
using System.IO;
using GnollHackX.Performance;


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
using GnollHackX.Pages.MainScreen;
using GnollHackX.Controls;

namespace GnollHackX.Pages.Game
#endif
{
    public partial class GameMenuPage : CustomModalPage, ICloseablePage, IMessagePopupPage, IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IGHGamepadHandlingPage, IGHGamepadPopupPage
    {
        public GamePage _gamePage;

        /* The frame on screen when the player opened this menu */
        private readonly long _openedAtFrameId;

        public GameMenuPage(GamePage gamePage)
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
            if (gamePage.EnableCasualMode)
            {
                btnSave.Text = "Save Game";
                btnQuit.Text = "Quit Game";
            }
            else if (!gamePage.EnableWizardMode)
            {
                btnQuit.Text = "Delete Character";
            }

            if (gamePage.GameEnded)
            {
                btnQuit.Text = "Finish Game Over";
                btnSave.TextColor = GHColors.Gray;
                btnSave.IsEnabled = false;
                btnDevOptions.TextColor = GHColors.Gray;
                btnDevOptions.IsEnabled = false;
                btnDevAiSnapshot.TextColor = GHColors.Gray;
                btnDevAiSnapshot.IsEnabled = false;
                btnDevTestPerformance.TextColor = GHColors.Gray;
                btnDevTestPerformance.IsEnabled = false;
            }

            btnDeveloper.IsVisible = GHApp.DeveloperMode;
            UpdateDarknessMode();
            InitializeGamepadFocus();

            FrameTimeProfiler.MarkPauseEvent();
            _openedAtFrameId = GHFrameTimeline.LastFrameId;
            EnableScreenScaling(scaler =>
            {
                scaler.Skip(bkgView);
                /* Set by OnSizeAllocated from the background's border */
                scaler.Keep(lblHeader, GHScaledParts.Margin);
            });
        }

        public GameMenuPage(GamePage gamePage, bool isLimited) : this(gamePage)
        {
            if(isLimited)
            {
                btnSave.IsVisible = false;
                btnQuit.IsVisible = false;
                btnSettings.IsVisible = false;
                btnDeveloper.IsVisible = false;
                btnVersion.IsVisible = false;
                btnTips.IsVisible = false;
                btnSnapshot.IsVisible = false;
                _isLimited = true;
            }
        }

        public void UpdateDarknessMode()
        {
            bool isDarkMode = GHApp.DarkMode;
            lblHeader.TextColor = isDarkMode ? GHColors.White : GHColors.Black;
            DeveloperPopupFrame.BackgroundColor = isDarkMode ? GHColors.MsgBoxDarkModeBkgColor : GHColors.MsgBoxLightModeBkgColor;
            bkgView.InvalidateSurface();
        }

        private async void btnSave_Clicked(object sender, EventArgs e)
        {
            try
            {
                await CloseAndSaveGame();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task CloseAndSaveGame()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            //GHApp.AddSentryBreadcrumb(btnSave.Text + " menu button pressed.", GHConstants.SentryGnollHackButtonClickCategoryName);
            _gamePage.GenericButton_Clicked(btnSave, EventArgs.Empty, GHApp.MapCommand(GHUtils.Meta('s')));
            await GHApp.PopModalPageAsync();
        }

        private async void btnQuit_Clicked(object sender, EventArgs e)
        {
            try
            {
                await CloseAndQuitGame();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task CloseAndQuitGame()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            //GHApp.AddSentryBreadcrumb(btnQuit.Text + " menu button pressed.", GHConstants.SentryGnollHackButtonClickCategoryName);
            _gamePage.GenericButton_Clicked(btnQuit, EventArgs.Empty, _gamePage.GameEnded ? 'q' : GHApp.MapCommand(GHUtils.Meta('q')));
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
                        if (MainLayout.IsEnabled)
                            await BackToGame();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private async void btnBackToGame_Clicked(object sender, EventArgs e)
        {
            try
            {
                await BackToGame();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task BackToGame()
        {
            MainLayout.IsEnabled = false;
            _backPressed = true;
            AppUtils.PlayButtonClickedSound();
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            await GHApp.PopModalPageAsync();
        }

        private async void btnOptions_Clicked(object sender, EventArgs e)
        {
            try
            {
                await CloseAndShowOptions();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task CloseAndShowOptions()
        {
            MainLayout.IsEnabled = false;
            DeveloperPopupGrid.IsVisible = false;
            AppUtils.PlayButtonClickedSound();
            GHApp.DebugWriteRestart("ProfilingStopwatch.Restart: Options");
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            _gamePage.GenericButton_Clicked(btnDevOptions, EventArgs.Empty, GHApp.MapCommand('O'));
            await GHApp.PopModalPageAsync();
        }

        private async void btnSnapshot_Clicked(object sender, EventArgs e)
        {
            try
            {
                await TakeSnapshot();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task TakeSnapshot()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            _gamePage.GenericButton_Clicked(btnSnapshot, EventArgs.Empty, GHApp.MapCommand(GHUtils.Meta(29)));
            await GHApp.PopModalPageAsync();
        }

        private async void btnSettings_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenSettingsPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenSettingsPage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var settingsPage = new SettingsPage(this, null);
            await GHApp.PushModalPageAsync(settingsPage);
            MainLayout.IsEnabled = true;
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
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenLibraryPage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var libPage = new LibraryPage();
            libPage.ReadLibrary();
            await GHApp.PushModalPageAsync(libPage);
            MainLayout.IsEnabled = true;
        }

        private async void btnDelphi_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenOraclePage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenOraclePage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var oraclePage = new OraclePage();
            oraclePage.ReadConsultations();
            await GHApp.PushModalPageAsync(oraclePage);
            MainLayout.IsEnabled = true;
        }

        public void UpdateLayout()
        {
            MainLayout.IsEnabled = true;
            btnDeveloper.IsVisible = GHApp.DeveloperMode;
            btnDevAiSnapshot.IsVisible = GHApp.DebugLogMessages;
            UpdateScreenScale();
        }

        private bool _backPressed = false;
        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if(!_backPressed)
            {
                _backPressed = true;
                MainLayout.IsEnabled = false;
                FrameTimeProfiler.MarkPauseEvent();
                AppUtils.CollectGarbagePlatformDependent();
                GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
                await GHApp.PopModalPageAsync();
            }
            return false;
        }

        private void ContentPage_Appearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed += BackButtonPressed;
            GHGamepadService.StateChanged += GamepadService_StateChanged;
            _gamepadAArmed = false;
            UpdateTipsButtonVisibility();
            RefreshGamepadVisuals();
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            GHGamepadService.StateChanged -= GamepadService_StateChanged;
        }

        //protected override bool OnBackButtonPressed()
        //{
        //    return true;
        //}

        private void btnDeveloper_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            /* The frame tools read the Frame Time Profiler's data */
            btnDevDumpFrameLog.IsVisible = GHApp.IsFrameTimeProfilerOn;
            btnDevAnalyzeHitches.IsVisible = GHApp.IsFrameTimeProfilerOn;
            btnDevTestPerformance.IsVisible = GHApp.IsFrameTimeProfilerOn;
            btnDevAiSnapshot.IsVisible = GHApp.DebugLogMessages;
            if (btnDevGC.IsEnabled)
            {
                btnDevGC.Text = "Collect Garbage";
                btnDevGC.TextColor = GHColors.White;
            }
            DeveloperPopupGrid.IsEnabled = true;
            DeveloperPopupGrid.IsVisible = true;
            _gamepadDevFocus.SetFocus(0);
        }

        private void CloseDeveloperPopup()
        {
            AppUtils.PlayButtonClickedSound();
            DeveloperPopupGrid.IsVisible = false;
            _gamepadDevFocus.ClearVisuals();
        }

        private void btnDevClose_Clicked(object sender, EventArgs e)
        {
            CloseDeveloperPopup();
        }

        private void DeveloperPopupOverlay_Tapped(object sender, EventArgs e)
        {
            CloseDeveloperPopup();
        }

        private async void btnGC_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnGC_ClickedAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                btnDevGC.IsEnabled = true;
            }
        }

        private async Task btnGC_ClickedAsync()
        {
            btnDevGC.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            btnDevGC.Text = "Collecting...";
            btnDevGC.TextColor = GHColors.Yellow;

            GHApp.DebugWriteRestart("Garbage Collection Start");
            await Task.Run(() => AppUtils.CollectGarbage());
            GHApp.DebugWriteProfilingStopwatchTimeAndStop("Garbage Collection End");

            btnDevGC.Text = "Done";
            btnDevGC.TextColor = GHColors.Red;
            btnDevGC.IsEnabled = true;
        }

        private async void btnTips_Clicked(object sender, EventArgs e)
        {
            try
            {
                await CloseAndShowGUITips();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task CloseAndShowGUITips()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            if (_gamePage.ShownTip == -1)
                _gamePage.ShowGUITips(false);
            FrameTimeProfiler.MarkPauseEvent();
            AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameMenu);
            await GHApp.PopModalPageAsync();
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
            }
        }

        /* The WidthRequest of the main buttons in GameMenuPage.xaml */
        private const double MainButtonWidth = 320.0;

        /* The main buttons fit between the background's side borders; the list scrolls vertically */
        protected override double GetScreenScaleLimit(double width, double height)
        {
            var margin = UIUtils.GetMiddleElementMarginWithBorder(bkgView.BorderStyle, width, height);
            return GHScreenScaleMath.LargestFittingScale(width - margin.Left - margin.Right, 0.0, MainButtonWidth);
        }

        private async void btnVersion_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenVersionPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenVersionPage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            var verPage = new VersionPage(_gamePage);
            await GHApp.PushModalPageAsync(verPage);
            MainLayout.IsEnabled = true;
        }

        private async void btnMessages_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnMessages_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeveloperPopupGrid.IsEnabled = true;
            }
        }

        private async Task btnMessages_ClickedAsync(object sender, EventArgs e)
        {
            DeveloperPopupGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);

            try
            {
                string ghdir = GHApp.GnollHackService.GetGnollHackPath();
                string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);
                if (!Directory.Exists(targetpath))
                    AppUtils.CheckCreateDirectory(targetpath);

                ulong vernum = GHApp.GHVersionNumber;
                ulong majorver = (vernum >> 24) & 0xFFUL;
                ulong minorver = (vernum >> 16) & 0xFFUL;
                ulong patchlvl = (vernum >> 8) & 0xFFUL;
                ulong editlvl = (vernum) & 0xFFUL;
                string versionstring = majorver.ToString() + minorver.ToString() + patchlvl.ToString() + "-" + editlvl;
                string filepath = Path.Combine(targetpath, "messages-" + versionstring + ".txt");
                if (File.Exists(filepath))
                    File.Delete(filepath);

                var curgame = GHApp.CurrentGHGame;
                GHMsgHistorySpan messages = curgame.GetMessages();
                using (StreamWriter sw = File.CreateText(filepath))
                {
                    foreach (GHMsgHistoryItem msg in messages)
                    {
                        sw.WriteLine(msg.Text);
                    }
                }

                if (File.Exists(filepath))
                {
                    await AppUtils.ShareFile(this, filepath, "GnollHack Messages");
                }
                else
                {
                    await AppUtils.DisplayMessageBox(this, "Message File Not Found", "GnollHack could not find " + filepath + ".", "OK");
                }
            }
            catch (Exception ex) 
            {
                Debug.WriteLine(ex.Message);
                await AppUtils.DisplayMessageBox(this, "Error Creating Message File", "An error occurred while creating the message file: " + ex.Message, "OK");
            }

            DeveloperPopupGrid.IsEnabled = true;
        }

        private async void btnDumpFrameLog_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnDumpFrameLog_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeveloperPopupGrid.IsEnabled = true;
            }
        }

        private async Task btnDumpFrameLog_ClickedAsync(object sender, EventArgs e)
        {
            DeveloperPopupGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);

            try
            {
                string ghdir = GHApp.GnollHackService.GetGnollHackPath();
                string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);
                if (!Directory.Exists(targetpath))
                    AppUtils.CheckCreateDirectory(targetpath);

                string frameLogPath = Path.Combine(targetpath, "framelog.csv");
                string filepath = Path.Combine(targetpath, "framelog.zip");
                foreach (string oldFile in new string[] { frameLogPath, filepath })
                {
                    if (File.Exists(oldFile))
                        File.Delete(oldFile);
                }

                FrameTimeProfiler.DumpToCsv(frameLogPath);

                /* A run record of everything the frame timeline still holds, with its CSVs */
                List<string> parts = new List<string> { frameLogPath };
                string runJsonPath = GHPerformanceRunRecord.SaveRecent(GHPerformanceRunRecord.DefaultDirectory, "manual", "dump");
                if (runJsonPath != null)
                {
                    string runDir = Path.GetDirectoryName(runJsonPath);
                    string stem = Path.GetFileNameWithoutExtension(runJsonPath);
                    parts.Add(runJsonPath);
                    parts.Add(Path.Combine(runDir, "frametimeline_" + stem + ".csv"));
                    parts.Add(Path.Combine(runDir, "compositorframes_" + stem + ".csv"));
                }

                using (ZipArchive archive = ZipFile.Open(filepath, ZipArchiveMode.Create))
                {
                    foreach (string part in parts)
                    {
                        if (File.Exists(part))
                            archive.CreateEntryFromFile(part, Path.GetFileName(part));
                    }

                    /* The in-app screen log, which holds entries only while screen logging is on */
                    List<GHScreenLogEntry> screenLog = new List<GHScreenLogEntry>(GHConstants.MaxSavedScreenLogs);
                    GHApp.CopyRecentScreenLog(screenLog, GHConstants.MaxSavedScreenLogs);
                    if (screenLog.Count > 0)
                    {
                        ZipArchiveEntry screenLogEntry = archive.CreateEntry("screenlog.txt");
                        using (StreamWriter sw = new StreamWriter(screenLogEntry.Open(), new UTF8Encoding(false)))
                        {
                            foreach (GHScreenLogEntry logEntry in screenLog)
                            {
                                sw.WriteLine(FormattableString.Invariant($"{logEntry.Time:HH:mm:ss.fff}") + " " + logEntry.Text);
                            }
                        }
                    }
                }

                if (runJsonPath == null)
                {
                    /* With the profiler off there is no run record and the legacy log is empty */
                    if (File.Exists(filepath))
                        File.Delete(filepath);
                    await AppUtils.DisplayMessageBox(this, "No Frame Log",
                        "The frame timeline holds no frames. Enable Settings > Frame Time Profiler first, then play for a while.", "OK");
                }
                else if (File.Exists(filepath))
                {
                    await AppUtils.ShareFile(this, filepath, "GnollHack Frame Log");
                }
                else
                {
                    await AppUtils.DisplayMessageBox(this, "Frame Log File Not Found", "GnollHack could not find " + filepath + ".", "OK");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                await AppUtils.DisplayMessageBox(this, "Error Creating Frame Log", "An error occurred while creating the frame log: " + ex.Message, "OK");
            }

            DeveloperPopupGrid.IsEnabled = true;
        }

        private async void btnAnalyzeHitches_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnAnalyzeHitches_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeveloperPopupGrid.IsEnabled = true;
            }
        }

        private async Task btnAnalyzeHitches_ClickedAsync(object sender, EventArgs e)
        {
            DeveloperPopupGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            try
            {
                string text = GHPerformanceRunRecord.BuildRecentHitchesReport(_openedAtFrameId, 30.0);
                if (text == null)
                {
                    await AppUtils.DisplayMessageBox(this, "No Frame Data",
                        "No frame data. Turn on the Frame Time Profiler and play for a while.", "OK");
                }
                else
                {
                    string targetpath = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                    if (!Directory.Exists(targetpath))
                        AppUtils.CheckCreateDirectory(targetpath);
                    string filepath = Path.Combine(targetpath, "recent_hitches.txt");
                    File.WriteAllText(filepath, text, new UTF8Encoding(false));

                    var displFilePage = new DisplayFilePage(filepath, "Recent Hitches", GHPerformanceTextReport.MaxLineWidth, true, false, false);
                    string errormsg;
                    if (!displFilePage.ReadFile(out errormsg))
                        await AppUtils.DisplayMessageBox(this, "Error Opening Report", "GnollHack cannot open the report file: " + errormsg, "OK");
                    else
                        await GHApp.PushModalPageAsync(displFilePage);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                await AppUtils.DisplayMessageBox(this, "Error Analyzing Frames", "An error occurred while analyzing recent frames: " + ex.Message, "OK");
            }

            DeveloperPopupGrid.IsEnabled = true;
        }

        private async void btnTestPerformance_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnTestPerformance_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeveloperPopupGrid.IsEnabled = true;
            }
        }

        private async Task btnTestPerformance_ClickedAsync(object sender, EventArgs e)
        {
            DeveloperPopupGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            /* On confirmation the runner closes this menu; its final message goes to the page then on top */
            try
            {
                await GHPerformanceDiagnosticRunner.RunAsync(_gamePage, this);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            DeveloperPopupGrid.IsEnabled = true;
        }

        private async void btnAiSnapshot_Clicked(object sender, EventArgs e)
        {
            try
            {
                await btnAiSnapshot_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                DeveloperPopupGrid.IsEnabled = true;
            }
        }

        private async Task btnAiSnapshot_ClickedAsync(object sender, EventArgs e)
        {
            DeveloperPopupGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            await AppUtils.CheckAndRequestWritePermission(this);
            await AppUtils.CheckAndRequestReadPermission(this);

            try
            {
                /* The game thread generates the snapshot on its next poll,
                   as in OpenOverseerPage() */
                AiSnapshotResult snapshot = await GHApp.GenerateAiSnapshotTextAsync();
                if (snapshot == null || snapshot.Text == null || snapshot.FilePath == null)
                {
                    await AppUtils.DisplayMessageBox(this, "AI Snapshot Failed", "GnollHack could not generate an AI snapshot.", "OK");
                }
                else
                {
                    await AppUtils.ShareFile(this, snapshot.FilePath, "GnollHack AI Snapshot");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                await AppUtils.DisplayMessageBox(this, "Error Creating AI Snapshot", "An error occurred while creating the AI snapshot: " + ex.Message, "OK");
            }

            DeveloperPopupGrid.IsEnabled = true;
        }

        private async void btnWiki_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenWikiPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenWikiPage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            if (!GHApp.HasInternetAccess)
            {
                await ShowMessagePopupAsync("Internet Connection Required", "Internet access is required to open the wiki.", "OK");
                MainLayout.IsEnabled = true;
                return;
            }
            if ((GHApp.IsiOS && !(GHGamepadService.IsEnabled && GHGamepadService.IsAvailable))
                || !GHApp.IsWebViewAvailable)
            {
                // WORKAROUND(WA-MAUI-0011): WebView Navigated event is not raised on iOS
                /* Navigated event does not trigger with WebView on iOS, making navigation buttons inactivate all the time; use OpenBrowser instead (does not trigger OnSleep / OnResume on iOS) */
                /* Without a WebView (Linux without WebKitGTK), OpenBrowser uses the system browser */
                await GHApp.OpenBrowser(this, "Wiki", new Uri(GHConstants.GnollHackWikiPage));
            }
            else
            {
                /* Android seems to trigger app switching (OnSleep / OnResume) using OpenBrowser; use WebView instead */
                var wikiPage = new WikiPage("Wiki", GHConstants.GnollHackWikiPage);
                await GHApp.PushModalPageAsync(wikiPage);
            }
            MainLayout.IsEnabled = true;
        }

        private async void btnOverseer_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenOverseerPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MessagePopup.IsVisible = false;
                MainLayout.IsEnabled = true;
            }
        }

        private async Task OpenOverseerPage()
        {
            MainLayout.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();

            if (!GHApp.HasInternetAccess)
            {
                await ShowMessagePopupAsync("Internet Connection Required", "Internet access is required to use Gnoll Overseer.", "OK");
                MainLayout.IsEnabled = true;
                return;
            }

            if (!GHApp.IsWebViewAvailable)
            {
                await ShowMessagePopupAsync("Web View Required", "Gnoll Overseer needs a web view component that is not available on this system. On Linux, install WebKitGTK (libwebkit2gtk-4.1 or 4.0); on Windows, the Microsoft Edge WebView2 Runtime.", "OK");
                MainLayout.IsEnabled = true;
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
                await ShowMessagePopupAsync("Verification Required", "Registering a GnollHack Account is required for Gnoll Overseer. Please go to Server Posting section in Settings to set this up.", "OK");
                MainLayout.IsEnabled = true;
                return;
            }

            /* AI Data Processing Consent (Apple Guideline 5.1.2) */
            bool accepted = await GHApp.EnsureOverseerTermsAcceptedAsync(this, MessagePopup);
            //var formattedConsentMessage = new FormattedString();
            //formattedConsentMessage.Spans.Add(new Span { Text = "Gnoll Overseer uses artificial intelligence to assist you. "
            //    + "When you use Overseer, your chat messages, game data, "
            //    + "and device information are sent to our server and processed "
            //    + "by a third-party AI service."
            //    + Environment.NewLine + Environment.NewLine
            //    + "Your data is used solely to generate responses and is not "
            //    + "used for advertising or sold to third parties. "
            //    + "You can manage your data and delete chat sessions within Overseer."
            //    + Environment.NewLine + Environment.NewLine
            //    + "For full details, please review our Privacy Policy at:"
            //    + Environment.NewLine, FontFamily = "Underwood" });
            
            //var linkSpan = new Span { 
            //    Text = GHConstants.OverseerPrivacyPolicyPage, 
            //    TextColor = GHColors.LightBlue, 
            //    TextDecorations = TextDecorations.Underline,
            //    FontFamily = "Underwood"
            //};
            
            //var tapGestureRecognizer = new TapGestureRecognizer();
            //tapGestureRecognizer.Tapped += async (s, e) =>
            //{
            //    await GHApp.OpenBrowser(this, "Privacy Policy", new Uri(GHConstants.OverseerPrivacyPolicyPage));
            //};
            //linkSpan.GestureRecognizers.Add(tapGestureRecognizer);
            //formattedConsentMessage.Spans.Add(linkSpan);

            //formattedConsentMessage.Spans.Add(new Span { Text = Environment.NewLine + Environment.NewLine + "Do you agree to proceed?", FontFamily = "Underwood" });

            //bool accepted = await MessagePopup.ShowMessagePopupAsync(
            //    "AI Data Disclosure",
            //    formattedConsentMessage,
            //    linkSpan,
            //    "I Agree",
            //    "Cancel");

            if (!accepted)
            {
                MainLayout.IsEnabled = true;
                return;
            }

            string snapshotText = "";

            /* 1. Generate AI snapshot (the game thread makes the native call on its next poll) */
            try
            {
                AiSnapshotResult snapshot = await GHApp.GenerateAiSnapshotTextAsync();
                string text = OverseerPage.TruncateSnapshotForLlm(snapshot != null ? snapshot.Text : null);
                if (text != null)
                    snapshotText = text;
                else
                    GHApp.WriteGHLog("AI snapshot generation failed.");
            }
            catch (Exception ex)
            {
                GHApp.WriteGHLog("AI snapshot generation failed: " + ex.Message);
            }

            /* Message history and directory manifest are now accessed via AI tools, */
            /* not uploaded at session start. This speeds up Overseer startup. */

            /* 4. Open OverseerPage — it handles the upload + progress display */
            var overseerPage = new OverseerPage(GHApp.OverseerAddress,
                GHApp.OverseerSendGameContext ? snapshotText : "");
            await GHApp.PushModalPageAsync(overseerPage);

            MainLayout.IsEnabled = true;
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore key presses when opening a page or using a system browser */
                return true;

            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so the key is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                Func<Task> pending = null;
                if (DeveloperPopupGrid.IsVisible)
                {
                    if (DeveloperPopupGrid.IsEnabled)
                    {
                        /* Developer popup is open — handle popup-specific keys */
                        switch (key)
                        {
                            case (int)'o':
                                if (btnDevOptions.IsEnabled && btnDevOptions.IsVisible)
                                    pending = CloseAndShowOptions;
                                handled = true;
                                break;
                            case (int)'m':
                                if (btnDevMessages.IsEnabled && btnDevMessages.IsVisible)
                                    btnMessages_Clicked(btnDevMessages, EventArgs.Empty);
                                handled = true;
                                break;
                            case (int)'f':
                                if (btnDevDumpFrameLog.IsEnabled && btnDevDumpFrameLog.IsVisible)
                                    btnDumpFrameLog_Clicked(btnDevDumpFrameLog, EventArgs.Empty);
                                handled = true;
                                break;
                            case (int)'h':
                                if (btnDevAnalyzeHitches.IsEnabled && btnDevAnalyzeHitches.IsVisible)
                                    btnAnalyzeHitches_Clicked(btnDevAnalyzeHitches, EventArgs.Empty);
                                handled = true;
                                break;
                            case (int)'p':
                                if (btnDevTestPerformance.IsEnabled && btnDevTestPerformance.IsVisible)
                                    btnTestPerformance_Clicked(btnDevTestPerformance, EventArgs.Empty);
                                handled = true;
                                break;
                            case (int)'a':
                                if (DeveloperPopupGrid.IsEnabled && btnDevAiSnapshot.IsEnabled && btnDevAiSnapshot.IsVisible)
                                    btnAiSnapshot_Clicked(btnDevAiSnapshot, EventArgs.Empty);
                                handled = true;
                                break;
                            case (int)'g':
                                if (btnDevGC.IsEnabled && btnDevGC.IsVisible)
                                    btnGC_Clicked(btnDevGC, EventArgs.Empty);
                                handled = true;
                                break;
                            case ' ':
                            case 13: /* Enter */
                                CloseDeveloperPopup();
                                handled = true;
                                break;
                            default:
                                break;
                        }
                    }
                }
                else
                {
                    /* Main menu keys */
                    switch (key)
                    {
                        case (int)'s':
                            if(isMeta)
                            {
                                if (btnSave.IsEnabled && btnSave.IsVisible && MainLayout.IsEnabled)
                                    pending = CloseAndSaveGame;
                                handled = true;
                            }
                            else if (!isCtrl)
                            {
                                if (btnSettings.IsEnabled && btnSettings.IsVisible && MainLayout.IsEnabled)
                                    pending = OpenSettingsPage;
                                handled = true;
                            }
                            break;
                        case (int)'v':
                            if (btnVersion.IsEnabled && btnVersion.IsVisible && MainLayout.IsEnabled)
                                pending = OpenVersionPage;
                            handled = true;
                            break;
                        case (int)'t':
                            if (btnSnapshot.IsEnabled && btnSnapshot.IsVisible && MainLayout.IsEnabled)
                                pending = TakeSnapshot;
                            handled = true;
                            break;
                        case (int)'l':
                            if (btnLibrary.IsEnabled && btnLibrary.IsVisible && MainLayout.IsEnabled)
                                pending = OpenLibraryPage;
                            handled = true;
                            break;
                        case (int)'D':
                            if (btnDeveloper.IsEnabled && btnDeveloper.IsVisible && MainLayout.IsEnabled)
                                btnDeveloper_Clicked(btnDeveloper, EventArgs.Empty);
                            handled = true;
                            break;
                        case (int)'d':
                            if (btnDelphi.IsEnabled && btnDelphi.IsVisible && MainLayout.IsEnabled)
                                pending = OpenOraclePage;
                            handled = true;
                            break;
                        case (int)'w':
                            if (btnWiki.IsEnabled && btnWiki.IsVisible && MainLayout.IsEnabled)
                                pending = OpenWikiPage;
                            handled = true;
                            break;
                        case (int)'o':
                            if (btnOverseer.IsEnabled && btnOverseer.IsVisible && MainLayout.IsEnabled)
                                pending = OpenOverseerPage;
                            handled = true;
                            break;
                        case (int)'u':
                            if (btnTips.IsEnabled && btnTips.IsVisible && MainLayout.IsEnabled)
                                pending = CloseAndShowGUITips;
                            handled = true;
                            break;
                        default:
                            break;
                    }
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
                Debug.WriteLine(ex);
            }
            return handled;
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore key presses when opening a page or using a system browser */
                return true;

            bool handled = false;
            try
            {
                /* handled is read as soon as this method returns, so the key is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                Func<Task> pending = null;
                if (DeveloperPopupGrid.IsVisible)
                {
                    /* Developer popup is open — ESC/Enter/Space closes it */
                    if (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space)
                    {
                        CloseDeveloperPopup();
                        handled = true;
                    }
                }
                else
                {
                    if (key == GHSpecialKey.Escape)
                    {
                        if (btnBackToGame.IsEnabled && btnBackToGame.IsVisible && MainLayout.IsEnabled)
                            pending = BackToGame;
                        handled = true;
                    }
                    else if (isMeta && key == GHSpecialKey.A + 's' - 'a')
                    {
                        if (btnSave.IsEnabled && btnSave.IsVisible && MainLayout.IsEnabled)
                            pending = CloseAndSaveGame;
                        handled = true;
                    }
                    else if (isMeta && key == GHSpecialKey.A + 'q' - 'a')
                    {
                        if (btnQuit.IsEnabled && btnQuit.IsVisible && MainLayout.IsEnabled)
                            pending = CloseAndQuitGame;
                        handled = true;
                    }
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
                Debug.WriteLine(ex);
            }
            return handled;
        }

        /* Gamepad focus: the main buttons in layout order, and the developer popup buttons while it is shown */
        private readonly GHGamepadFocusList _gamepadMainFocus = new GHGamepadFocusList();
        private readonly GHGamepadFocusList _gamepadDevFocus = new GHGamepadFocusList();
        private bool _isLimited = false;
        private bool _gamepadAArmed = false;
        private int _gamepadAPressId = 0;

        private void InitializeGamepadFocus()
        {
            AddMainGamepadButton(btnBackToGame);
            AddMainGamepadButton(btnSave);
            AddMainGamepadButton(btnSettings);
            AddMainGamepadButton(btnDeveloper);
            AddMainGamepadButton(btnSnapshot);
            AddMainGamepadButton(btnVersion);
            AddMainGamepadButton(btnQuit);
            AddMainGamepadButton(btnTips);
            AddMainGamepadButton(btnWiki);
            AddMainGamepadButton(btnOverseer);
            AddMainGamepadButton(btnLibrary);
            AddMainGamepadButton(btnDelphi);

            AddDevGamepadButton(btnDevOptions);
            AddDevGamepadButton(btnDevMessages);
            AddDevGamepadButton(btnDevTestPerformance);
            AddDevGamepadButton(btnDevDumpFrameLog);
            AddDevGamepadButton(btnDevAnalyzeHitches);
            AddDevGamepadButton(btnDevAiSnapshot);
            AddDevGamepadButton(btnDevGC);
            AddDevGamepadButton(btnDevClose);

            /* Return to Game is at the top, so the initial focus needs no scrolling */
            _gamepadMainFocus.SetFocus(btnBackToGame);
            _gamepadMainFocus.ScrollView = GameMenuScrollView;
        }

        private void AddMainGamepadButton(CustomImageButton button)
        {
            _gamepadMainFocus.Add(button, button.PerformClick, () => button.IsVisible && button.IsEnabled && MainLayout.IsEnabled);
        }

        private void AddDevGamepadButton(CustomImageButton button)
        {
            _gamepadDevFocus.Add(button, button.PerformClick, () => button.IsVisible && button.IsEnabled && DeveloperPopupGrid.IsEnabled);
        }

        private void RefreshGamepadVisuals()
        {
            _gamepadMainFocus.RefreshVisuals();
            if (DeveloperPopupGrid.IsVisible)
                _gamepadDevFocus.RefreshVisuals();
        }

        private void GamepadService_StateChanged()
        {
            UpdateTipsButtonVisibility();
            RefreshGamepadVisuals();
        }

        /* The guide explains the touch and mouse interface */
        private void UpdateTipsButtonVisibility()
        {
            btnTips.IsVisible = !_isLimited && !GHGamepadService.IsActive;
        }

        /* Back to Game through the same posted path as the Escape key */
        private void RequestGamepadBackToGame()
        {
            if (!btnBackToGame.IsEnabled || !btnBackToGame.IsVisible || !MainLayout.IsEnabled)
                return;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (MainLayout.IsEnabled)
                        await BackToGame();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore input when opening a page or using a system browser */
                return true;

            try
            {
                bool devPopupOpen = DeveloperPopupGrid.IsVisible;
                GHGamepadFocusList focusList = devPopupOpen ? _gamepadDevFocus : _gamepadMainFocus;

                if (e.RevealsUi)
                {
                    if (e.Button == GHGamepadButton.A)
                        _gamepadAArmed = false;
                    focusList.RefreshVisuals();
                    return true;
                }

                switch (e.Button)
                {
                    case GHGamepadButton.DPadUp:
                    case GHGamepadButton.LeftStickUp:
                        /* Wraps only on a fresh press, so a held direction stops at the end */
                        if (e.Kind == GHGamepadButtonEventKind.Pressed)
                            focusList.Move(-1, true);
                        else if (e.Kind == GHGamepadButtonEventKind.Repeat)
                            focusList.Move(-1, false);
                        break;
                    case GHGamepadButton.DPadDown:
                    case GHGamepadButton.LeftStickDown:
                        if (e.Kind == GHGamepadButtonEventKind.Pressed)
                            focusList.Move(1, true);
                        else if (e.Kind == GHGamepadButtonEventKind.Repeat)
                            focusList.Move(1, false);
                        break;
                    case GHGamepadButton.A:
                        if (e.Kind == GHGamepadButtonEventKind.Pressed)
                        {
                            _gamepadAArmed = true;
                            _gamepadAPressId = e.PressId;
                        }
                        else if (e.Kind == GHGamepadButtonEventKind.Released)
                        {
                            if (e.IsCancelled && e.PressId == _gamepadAPressId)
                                _gamepadAArmed = false;
                        }
                        else if (e.Kind == GHGamepadButtonEventKind.ShortPressed)
                        {
                            if (_gamepadAArmed && e.PressId == _gamepadAPressId)
                            {
                                _gamepadAArmed = false;
                                focusList.Activate();
                            }
                        }
                        break;
                    case GHGamepadButton.B:
                        if (e.Kind == GHGamepadButtonEventKind.Pressed)
                        {
                            if (devPopupOpen)
                            {
                                if (DeveloperPopupGrid.IsEnabled)
                                    CloseDeveloperPopup();
                            }
                            else
                            {
                                RequestGamepadBackToGame();
                            }
                        }
                        break;
                    case GHGamepadButton.Menu:
                        /* Menu toggles the game menu; not while a developer tool is running */
                        if (e.Kind == GHGamepadButtonEventKind.Pressed && (!devPopupOpen || DeveloperPopupGrid.IsEnabled))
                            RequestGamepadBackToGame();
                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            return true;
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            return;
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e) => MessagePopup.HandleGamepadButton(e);

        /* IMessagePopupPage implementation */
        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
#if GNH_MAUI
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
             Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
#else
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
             Xamarin.Forms.Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false) => MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
#endif
    }
}
