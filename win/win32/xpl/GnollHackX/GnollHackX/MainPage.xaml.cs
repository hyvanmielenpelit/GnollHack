using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SkiaSharp;

using System.Runtime.InteropServices;
using System.Buffers.Text;
using System.Net.Http;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using Newtonsoft.Json;
using System.Net;
using System.Net.Http.Headers;
using System.Collections;
using System.Collections.Concurrent;
using System.Text.Json;



#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Newtonsoft.Json.Linq;
using Microsoft.Extensions.Primitives;


#if WINDOWS
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using GnollHackM.Platforms.Windows;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using SkiaSharp.Views.Forms;
using GnollHackX.Pages.Game;
using GnollHackX.Pages.MainScreen;
using Xamarin.Essentials;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using GnollHackX.Controls;

namespace GnollHackX
#endif
{
    public partial class MainPage : CustomContentPage, IKeyPressHandlingPage, ISpecialKeyPressHandlingPage, IGHGamepadHandlingPage
    {
        //private readonly object _generalTimerLock = new object();
        private int _generaTimerIsOn = 0;
        public bool GeneralTimerIsOn { get { return Interlocked.CompareExchange(ref _generaTimerIsOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _generaTimerIsOn, value ? 1 : 0); } }
        public bool CheckAndSetGeneralTimerIsOn { get { return Interlocked.Exchange(ref _generaTimerIsOn, 1) != 0; } } // { get { lock (_generalTimerLock) { bool oldval = _generaTimerIsOn; _generaTimerIsOn = true; return oldval; } } }

        //private readonly object _generalTimerWorkOnTasksLock = new object();
        private int _generaTimerWorkOnTasks = 0;
        public bool GeneralTimerWorkOnTasks { get { return Interlocked.CompareExchange(ref _generaTimerWorkOnTasks, 0, 0) != 0; } set { Interlocked.Exchange(ref _generaTimerWorkOnTasks, value ? 1 : 0); } }
        public bool CheckAndSetGeneralTimerWorkOnTasks { get { return Interlocked.Exchange(ref _generaTimerWorkOnTasks, 1) != 0; } }

        //private readonly object _stopGeneralTimerLock = new object();
        private int _stopGeneraTimerIsOn = 0;
        public bool StopGeneralTimer { get { return Interlocked.CompareExchange(ref _stopGeneraTimerIsOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _stopGeneraTimerIsOn, value ? 1 : 0); } }
#if GNH_MAUI
        IDispatcherTimer _generalTimer;
#endif

        private const string ClassicModeDescription = "Death is permanent.";
        private const string CasualModeDescription = "Non-scoring mode with persistent saves.";
        private const string WizardModeDescription = "Debug mode with immortality and special commands.";
        /* Play Game's width less the padding of modeDescriptionBackground */
        private const double ModeDescriptionMaxTextWidth = 284.0;

        public MainPage()
        {
            GHApp.MaybeWriteGHLog("MainPage constructor: " + GHApp.MainPageConstructorRunNumber, true, GHConstants.SentryGnollHackGeneralCategoryName);
            InitializeComponent();
            InitializeGamepadNavigation();
            GHApp.CurrentMainPage = this;
            GamePage gamePage = GHApp.CurrentGamePage;
            if (gamePage != null) /* Might be non-null and stale after a restart */
            {
                gamePage.StopCanvasAnimations();
                gamePage.StopTimers();
                gamePage.ShutDownCanvasViews();
                AppUtils.DisconnectIViewHandlers(gamePage);
                gamePage.Cleanup();
                GHApp.CurrentGamePage = null;
            }
            GHApp.IncrementMainConstructorRunNumber();
            //carouselView.FPSDebug = true;
            //UIUtils.SetPageThemeOnHandler(this, GHApp.DarkMode);
            //TierTitleLabel.TextColor = GHColors.TitleGoldColor;
            //TierSubNameLabel.TextColor = GHColors.LightYellow;
            if (GHApp.CurrentGHGame != null)
            {
                WaitLabel.Text = "Please Wait...";
                WaitLayout.IsVisible = true;
            }
#if WINDOWS
            classicModeGrid.HeightRequest = 40;
            casualModeGrid.HeightRequest = 40;
            wizardModeGrid.HeightRequest = 40;
            tournamentModeGrid.HeightRequest = 40;
#endif
            EnableScreenScaling(scaler =>
            {
                /* The start-up logos and the background keep their size */
                scaler.Skip(FmodLogoImage);
                scaler.Skip(StartLogoImage);
                scaler.Skip(carouselView);
                /* Set by UpdateScreenCornerMargins and UpdateModeDescription */
                scaler.Keep(UpperButtonGrid, GHScaledParts.Margin);
                scaler.Keep(modeDescriptionLabel, GHScaledParts.Size);
            });
#if GNH_MAUI
#if WINDOWS
            classicModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = classicModeSwitch.Handler?.PlatformView as ToggleSwitch;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            casualModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = casualModeSwitch.Handler?.PlatformView as ToggleSwitch;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            wizardModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = wizardModeSwitch.Handler?.PlatformView as ToggleSwitch;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            UIUtils.SetStyledToolTip(classicModeLabel, ClassicModeDescription);
            UIUtils.SetStyledToolTip(casualModeLabel, CasualModeDescription);
            UIUtils.SetStyledToolTip(wizardModeLabel, WizardModeDescription,
                new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 173, 216, 230)));
#elif GNH_AVALONIA
            classicModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = classicModeSwitch.Handler?.PlatformView as Avalonia.Input.InputElement;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            casualModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = casualModeSwitch.Handler?.PlatformView as Avalonia.Input.InputElement;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            wizardModeSwitch.HandlerChanged += (s, e) =>
            {
                var pv = wizardModeSwitch.Handler?.PlatformView as Avalonia.Input.InputElement;
                if (pv != null)
                {
                    pv.IsTabStop = false;
                }
            };
            UIUtils.SetStyledToolTip(classicModeLabel, ClassicModeDescription);
            UIUtils.SetStyledToolTip(casualModeLabel, CasualModeDescription);
            UIUtils.SetStyledToolTip(wizardModeLabel, WizardModeDescription,
                new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Color.FromArgb(255, 173, 216, 230)));
#endif
            Shell.SetNavBarIsVisible(this, false);
            _generalTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            _generalTimer.Interval = TimeSpan.FromSeconds(GHConstants.MainScreenGeneralCounterIntervalInSeconds);
            _generalTimer.IsRepeating = true;
            _generalTimer.Tick += (s, e) => 
            { 
                bool res = DoGeneralTimerTick();
                if (!res) 
                    _generalTimer.Stop(); 
            };

            FinishedLogoFadeIn = false;
            StartStartUpTimer();

            HandlerChanged += (s, e) => {
                GHApp.DisplayRefreshRate = Math.Max(60.0f, DeviceDisplay.Current.MainDisplayInfo.RefreshRate);
                GHApp.DisplayDensity = DeviceDisplay.Current.MainDisplayInfo.Density <= 0.0 ? 1.0f : (float)DeviceDisplay.Current.MainDisplayInfo.Density;
                GHApp.LoadCustomCursor();
                UIUtils.ChangeElementCursor(RootGrid, GameCursorType.Normal);
                UIUtils.ChangeElementCursor(classicModeLabel, GameCursorType.Info);
                UIUtils.ChangeElementCursor(casualModeLabel, GameCursorType.Info);
                UIUtils.ChangeElementCursor(wizardModeLabel, GameCursorType.Info);
            };
#endif
        }

        public void StartGeneralTimer()
        {
            if (!CheckAndSetGeneralTimerIsOn)
            {
                GeneralTimerTasks();
                StartTimerCore();
            }
        }

        public async Task StartGeneralTimerAsync()
        {
            if (!CheckAndSetGeneralTimerIsOn)
            {
                await GeneralTimerTasksAsync();
                StartTimerCore();
            }
        }

        private void StartTimerCore()
        {
#if GNH_MAUI
            _generalTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(GHConstants.MainScreenGeneralCounterIntervalInSeconds), () =>
            {
                return DoGeneralTimerTick();
            });
#endif
        }

        private bool DoGeneralTimerTick()
        {
            if (GHApp.GameStarted || StopGeneralTimer)
            {
                GeneralTimerIsOn = false;
                StopGeneralTimer = false;
                return false;
            }
            GeneralTimerTasks();
            return true;
        }

        //private async Task<bool> DoGeneralTimerTickAsync()
        //{
        //    if (GameStarted || StopGeneralTimer)
        //    {
        //        GeneralTimerIsOn = false;
        //        StopGeneralTimer = false;
        //        return false;
        //    }
        //    await GeneralTimerTasksAsync();
        //    return true;
        //}

        private void GeneralTimerTasks()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await GeneralTimerTasksAsync();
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

        private int _pendingGeneralTimerTasks = 0;
        private int PendingGeneralTimerTasks
        {
            get { return Interlocked.CompareExchange(ref _pendingGeneralTimerTasks, 0, 0); }
            set { Interlocked.Exchange(ref _pendingGeneralTimerTasks, value); }
        }

        private async Task GeneralTimerTasksAsync()
        {
            bool workingOnTasks = false;
            try
            {
                bool hasinternet = GHApp.HasInternetAccess;
                if (!CheckAndSetGeneralTimerWorkOnTasks)
                {
                    workingOnTasks = true;
                    bool dopostbones = GHApp.PostingBonesFiles && GHApp.AllowBones;
                    bool dopostreplays = GHApp.AutoUploadReplaysEffective;
                    string directory = Path.Combine(GHApp.GHPath, GHConstants.ForumPostQueueDirectory);
                    string directory2 = Path.Combine(GHApp.GHPath, GHConstants.XlogPostQueueDirectory);
                    string directory3 = Path.Combine(GHApp.GHPath, GHConstants.BonesPostQueueDirectory);
                    string directory4 = Path.Combine(GHApp.GHPath, GHConstants.ReplayPostQueueDirectory);
                    string directory5 = Path.Combine(GHApp.GHPath, GHConstants.GeneralTaskQueueDirectory);
                    bool has_files = Directory.Exists(directory) && Directory.GetFiles(directory)?.Length > 0;
                    bool has_files2 = Directory.Exists(directory2) && Directory.GetFiles(directory2)?.Length > 0;
                    bool has_files3 = Directory.Exists(directory3) && Directory.GetFiles(directory3)?.Length > 0;
                    bool has_files4 = Directory.Exists(directory4) && Directory.GetFiles(directory4)?.Length > 0;
                    bool has_files5 = Directory.Exists(directory5) && Directory.EnumerateFiles(directory5, GHConstants.BonesDeleteFileNamePrefix + "*").Any();
                    bool missingcredentials = string.IsNullOrEmpty(GHApp.XlogUserName);
                    bool incorrectcredentials = GHApp.XlogCredentialsIncorrect;
                    bool missingorincorrectcredentials = missingcredentials || incorrectcredentials;
                    bool postingqueueempty = _postingQueue.Count == 0;

                    PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                    UpdateGeneralTimerTasksLabel(false);

                    if (postingqueueempty
                        && (GHApp.XlogUserNameVerified || missingorincorrectcredentials || (!GHApp.PostingXlogEntries && !dopostbones && !dopostreplays))
                        && (!has_files || !GHApp.PostingGameStatus)
                        && (!has_files2 || !GHApp.PostingXlogEntries || missingorincorrectcredentials)
                        && (!has_files3 || !dopostbones || GHApp.GameStarted || missingorincorrectcredentials)
                        && (!has_files4 || !dopostreplays || incorrectcredentials)
                        && (!has_files5 || GHApp.GameStarted)
                        )
                    {
                        StopGeneralTimer = true;
                    }
                    else
                    {
                        if (_postingQueue.Count > 0)
                        {
                            ProcessPostingQueue(); /* Saves now posts first to disk in the case app is switched off very quickly before sending is finished */
                            has_files = Directory.Exists(directory) && Directory.GetFiles(directory)?.Length > 0;
                            has_files2 = Directory.Exists(directory2) && Directory.GetFiles(directory2)?.Length > 0;
                            has_files3 = Directory.Exists(directory3) && Directory.GetFiles(directory3)?.Length > 0;
                            has_files4 = Directory.Exists(directory4) && Directory.GetFiles(directory4)?.Length > 0;
                            has_files5 = Directory.Exists(directory5) && Directory.EnumerateFiles(directory5, GHConstants.BonesDeleteFileNamePrefix + "*").Any();
                        }

                        if (hasinternet && !GHApp.XlogUserNameVerified && (GHApp.PostingXlogEntries || dopostbones || dopostreplays) && !missingorincorrectcredentials)
                            await GHApp.TryVerifyXlogUserNameAsync();

                        PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                        UpdateGeneralTimerTasksLabel(false);

                        if (hasinternet && has_files && GHApp.PostingGameStatus)
                        {
                            await ProcessSavedPosts(0, directory, GHConstants.ForumPostFileNamePrefix);
                            PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                            UpdateGeneralTimerTasksLabel(false);
                        }

                        if (hasinternet && has_files2 && GHApp.PostingXlogEntries && !missingorincorrectcredentials)
                        {
                            await ProcessSavedPosts(1, directory2, GHConstants.XlogPostFileNamePrefix);
                            PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                            UpdateGeneralTimerTasksLabel(false);
                        }

                        if (hasinternet && has_files3 && dopostbones && !GHApp.GameStarted && !missingorincorrectcredentials) // Do not fetch bones files while the game is on
                        {
                            await ProcessSavedPosts(2, directory3, GHConstants.BonesPostFileNamePrefix);
                            PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                            UpdateGeneralTimerTasksLabel(false);
                        }

                        if (hasinternet && has_files4 && dopostreplays && !incorrectcredentials)
                        {
                            await ProcessSavedPosts(3, directory4, GHConstants.ReplayPostFileNamePrefix);
                            PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
                            UpdateGeneralTimerTasksLabel(false);
                        }

                        if (has_files5 && !GHApp.GameStarted)
                        {
                            ProcessBonesDeletions(directory5, GHConstants.BonesDeleteFileNamePrefix);
                        }
                    }
                    GeneralTimerWorkOnTasks = false;
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("Exception (GeneralTimerTasks): " + ex.Message);
                if(workingOnTasks)
                    GeneralTimerWorkOnTasks = false;
            }
        }

        private int CalculatePendingGeneralTimerTasks()
        {
            bool hasinternet = GHApp.HasInternetAccess;
            bool dopostbones = GHApp.PostingBonesFiles && GHApp.AllowBones;
            bool dopostreplays = GHApp.AutoUploadReplaysEffective;
            string directory = Path.Combine(GHApp.GHPath, GHConstants.ForumPostQueueDirectory);
            string directory2 = Path.Combine(GHApp.GHPath, GHConstants.XlogPostQueueDirectory);
            string directory3 = Path.Combine(GHApp.GHPath, GHConstants.BonesPostQueueDirectory);
            string directory4 = Path.Combine(GHApp.GHPath, GHConstants.ReplayPostQueueDirectory);
            bool has_files = Directory.Exists(directory) && Directory.GetFiles(directory)?.Length > 0;
            bool has_files2 = Directory.Exists(directory2) && Directory.GetFiles(directory2)?.Length > 0;
            bool has_files3 = Directory.Exists(directory3) && Directory.GetFiles(directory3)?.Length > 0;
            bool has_files4 = Directory.Exists(directory4) && Directory.GetFiles(directory4)?.Length > 0;
            bool missingcredentials = string.IsNullOrEmpty(GHApp.XlogUserName);
            bool incorrectcredentials = GHApp.XlogCredentialsIncorrect;
            bool missingorincorrectcredentials = missingcredentials || incorrectcredentials;

            // Note: We purposefully exclude the general task queue (e.g. bones deletions) from the UI task counts 
            // so that app exit is never blocked if a bones file is persistently locked or deletion fails.

            int tasks1 = _postingQueue.Count;
            //int tasks2 = hasinternet && !GHApp.XlogUserNameVerified && (GHApp.PostingXlogEntries || dopostbones || dopostreplays) && !missingorincorrectcredentials ? 1 : 0;
            int tasks3 = hasinternet && has_files && GHApp.PostingGameStatus ? Directory.GetFiles(directory).Length : 0;
            int tasks4 = hasinternet && has_files2 && GHApp.PostingXlogEntries && !missingorincorrectcredentials ? Directory.GetFiles(directory2).Length : 0;
            int tasks5 = hasinternet && has_files3 && dopostbones && !GHApp.GameStarted && !missingorincorrectcredentials ? Directory.GetFiles(directory3).Length : 0;
            int tasks6 = hasinternet && has_files4 && dopostreplays && !incorrectcredentials ? Directory.GetFiles(directory4).Length : 0;

            return tasks1 + /* tasks2 + */ tasks3 + tasks4 + tasks5 + tasks6;
        }

        private async Task ProcessSavedPosts(int post_type, string dir, string fileprefix)
        {
            if (dir != null && Directory.Exists(dir))
            {
                string[] filepaths = Directory.GetFiles(dir);
                if (filepaths != null)
                {
                    bool stopReplays = false; /* Set by a rate limit or a credential refusal; the rest wait for the next tick */
                    GHApp.MaybeWriteGHLog("ProcessSavedPosts in " + dir + ": " + filepaths.Length);
                    foreach (string str in filepaths)
                    {
                        GHApp.MaybeWriteGHLog(str);
                    }
                    foreach (string filepath in filepaths)
                    {
                        if (filepath != null)
                        {
                            FileInfo fileinfo = new FileInfo(filepath);
                            if (fileinfo != null && fileinfo.Exists && (fileprefix == null || fileprefix == "" || fileinfo.Name.StartsWith(fileprefix)))
                            {
                                GHPost post = null;
                                try
                                {
                                    string json = "";
                                    using (Stream stream = File.OpenRead(filepath))
                                    {
                                        if (stream != null)
                                        {
                                            using (StreamReader sr = new StreamReader(stream))
                                            {
                                                json = sr.ReadToEnd();
                                            }
                                            post = JsonConvert.DeserializeObject<GHPost>(json);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    GHApp.MaybeWriteGHLog("Exception occurred while reading " + filepath + ": " + ex.Message);
                                    File.Delete(filepath); // Assume corrupted
                                    post = null;
                                    PendingGeneralTimerTasks--;
                                    UpdateGeneralTimerTasksLabel(false);
                                }

                                if (post != null && post_type == 3 && stopReplays)
                                    post = null;

                                if (post != null && post_type == 0 && post.is_game_status
                                    && GHCloudRules.IsStaleQueuedGamePost(fileinfo.LastWriteTimeUtc, DateTime.UtcNow))
                                {
                                    GHApp.MaybeWriteGHLog("Stale game progress post discarded from the queue: " + filepath);
                                    File.Delete(filepath);
                                    PendingGeneralTimerTasks--;
                                    UpdateGeneralTimerTasksLabel(false);
                                    post = null;
                                }

                                if (post != null)
                                {
                                    string typestr = "";
                                    try
                                    {
                                        SendResult res;
                                        switch (post_type)
                                        {
                                            case 3:
                                                {
                                                    typestr = "Replay";
                                                    res = await GHApp.SendReplayFile(post.status_string, post.status_type, post.status_datatype, true);
                                                    if (!res.IsSuccess && res.HasHttpStatusCode && ((int)res.StatusCode == 429 || (int)res.StatusCode == 403))
                                                        stopReplays = true;
                                                }
                                                break;
                                            case 2:
                                                typestr = "Bones file";
                                                res = await GHApp.SendBonesFile(post.status_string, post.status_type, post.status_datatype, true);
                                                break;
                                            case 1:
                                                {
                                                    typestr = "Xlog";
                                                    string adjusted_string = post.status_string;
                                                    if (!string.IsNullOrWhiteSpace(adjusted_string))
                                                        adjusted_string = adjusted_string.Replace("○", "\t").Replace("◙", Environment.NewLine).Replace(Environment.NewLine, "");
                                                    res = await GHApp.SendXLogEntry(adjusted_string, post.status_datatype, post.status_type, post.attachments, true);
                                                    CheckTopScore(res, adjusted_string);
                                                }
                                                break;
                                            case 0:
                                            default:
                                                typestr = "Forum post";
                                                res = await GHApp.SendForumPost(post.is_game_status, post.status_string, post.status_type, post.status_datatype, post.attachments, post.forcesend, true);
                                                break;
                                        }

                                        if (res.IsSuccess)
                                        {
                                            GHApp.MaybeWriteGHLog(typestr + " was sent successfully: " + filepath);
                                            File.Delete(filepath);
                                            PendingGeneralTimerTasks--;
                                            UpdateGeneralTimerTasksLabel(false);
                                        }
                                        else
                                        {
                                            GHApp.MaybeWriteGHLog("Sending " + typestr.ToLower() + " failed: " + filepath +
                                                (!res.HasHttpStatusCode ? "" : ", StatusCode: " + (int)res.StatusCode) + " (" + res.StatusCode.ToString() + ")" +
                                                (res.Message == null ? "" : ", Message: " + res.Message));
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        GHApp.MaybeWriteGHLog("Exception occurred while sending " + typestr == "" ? "post of unknown type" : typestr.ToLower() + ": " + ex.Message);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private void CheckTopScore(SendResult res, string xlogentry_string)
        {
            if (res.IsSuccess && res.PostResponseInfo != null && res.PostResponseInfo.TopScoreDisplayIndex > 0)
            {
                if (res.PostResponseInfo.TopScoreDisplayIndex <= 10)
                {
                    GHTopScoreItem tsi = new GHTopScoreItem(xlogentry_string);
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        _popupStyle = popup_style.GeneralDialog;
                        _popupViewUrl = res.PostResponseInfo.TopScorePageUrl;
                        _popupViewTitle = "Top Scores";
                        PopupCheckBoxLayout.IsVisible = false;
                        PopupOkButton.IsVisible = false;
                        PopupButtonGrid.IsVisible = true;
                        PopupTitleLabel.TextColor = GHColors.BrighterGreen;
                        PopupTitleLabel.Text = "Top Ten List";
                        PopupLabel.Text =
                            "You made the top ten list!" +
                            Environment.NewLine + Environment.NewLine +
                            "#" + res.PostResponseInfo.TopScoreDisplayIndex + ". " + tsi.Name + ": " + tsi.Score;
                        PopupGrid.IsVisible = true;
                    });
                }
            }
        }

        private void UpdateGeneralTimerTasksLabel(bool force)
        {
            if (force || PendingTasksGrid.IsVisible)
            {
                try
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        int tasks = PendingGeneralTimerTasks;
                        PendingTasksLabel.Text = "There " + (tasks == 1 ? "is" : "are") + " " + tasks + " task" + (tasks == 1 ? "" : "s") + " pending.";
                        if (tasks <= 0)
                        {
                            PendingTasksGrid.IsEnabled = false;
                            PendingTasksGrid.IsVisible = false;
                        }
                    });
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        try
                        {
                            if (PendingGeneralTimerTasks <= 0)
                            {
                                await CloseApp();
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
                    Debug.WriteLine(ex);
                }
            }
        }

        private readonly ConcurrentQueue<GHPost> _postingQueue = new ConcurrentQueue<GHPost>();

        public void EnqueuePost(GHPost post)
        {
            _postingQueue.Enqueue(post);
            StartGeneralTimer();
        }

        private void ProcessPostingQueue()
        {
            while (_postingQueue.TryDequeue(out var post))
            {
                switch (post.post_type)
                {
                    case 3:
                        GHApp.SaveReplayPostToDisk(post.status_type, post.status_datatype, post.status_string);
                        break;
                    case 2:
                        //await PostBonesFileAsync(post.status_type, post.status_datatype, post.status_string);
                        GHApp.SaveBonesPostToDisk(post.status_type, post.status_datatype, post.status_string);
                        break;
                    case 1:
                        if (post.status_type == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT)
                        {
                            lock (_attachmentLock)
                            {
                                switch (post.status_datatype)
                                {
                                    case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_GENERIC:
                                        _xlogPostAttachments.Add(new GHPostAttachment(post.status_string, "application/zip", "game data", false, post.status_type, false));
                                        break;
                                    case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_DUMPLOG_TEXT:
                                        _xlogPostAttachments.Add(new GHPostAttachment(post.status_string, "text/plain", "dumplog", false, post.status_type, false));
                                        break;
                                    case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_DUMPLOG_HTML:
                                        _xlogPostAttachments.Add(new GHPostAttachment(post.status_string, "text/html", "HTML dumplog", false, post.status_type, false));
                                        break;
                                }
                            }
                        }
                        else
                        {
                            List<GHPostAttachment> forumPosts = new List<GHPostAttachment>();
                            lock (_attachmentLock)
                            {
                                forumPosts.AddRange(_xlogPostAttachments);
                                _xlogPostAttachments.Clear();
                            }
                            GHApp.SaveXLogEntryToDisk(post.status_type, post.status_datatype, post.status_string, forumPosts);
                        }
                        break;
                    case 0:
                    default:
                        if (post.is_game_status && post.status_type == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT
                            || (!post.is_game_status && post.status_type == (int)diagnostic_data_types.DIAGNOSTIC_DATA_ATTACHMENT)
                            || (!post.is_game_status && post.status_type == (int)diagnostic_data_types.DIAGNOSTIC_DATA_CREATE_ATTACHMENT_FROM_TEXT))
                        {
                            AddForumPostAttachment(post.is_game_status, post.status_type, post.status_datatype, post.status_string);
                        }
                        else
                        {
                            List <GHPostAttachment> forumPosts = new List < GHPostAttachment >();
                            lock (_attachmentLock)
                            {
                                forumPosts.AddRange(_forumPostAttachments);
                                _forumPostAttachments.Clear();
                            }
                            GHApp.SaveForumPostToDisk(post.is_game_status, post.status_type, post.status_datatype,
                                post.is_game_status ? GHApp.AddForumPostInfo(post.status_string) : GHApp.AddDiagnosticInfo(GHApp.AddForumPostInfo(post.status_string), post.status_type),
                                forumPosts, post.forcesend);
                        }
                        break;
                }
                UpdateGeneralTimerTasksLabel(false);
            }
        }

        private void AddForumPostAttachment(bool is_game_status, int status_type, int status_datatype, string status_string)
        {
            if (is_game_status && status_string != null && status_string != "" && status_type == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT)
            {
                lock (_attachmentLock)
                {
                    switch (status_datatype)
                    {
                        case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_GENERIC:
                            _forumPostAttachments.Add(new GHPostAttachment(status_string, "application/zip", "game data", !is_game_status, status_type, false));
                            break;
                        case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_DUMPLOG_TEXT:
                            _forumPostAttachments.Add(new GHPostAttachment(status_string, "text/plain", "dumplog", !is_game_status, status_type, false));
                            break;
                        case (int)game_status_data_types.GAME_STATUS_ATTACHMENT_DUMPLOG_HTML:
                            _forumPostAttachments.Add(new GHPostAttachment(status_string, "text/html", "HTML dumplog", !is_game_status, status_type, false));
                            break;
                    }
                }
            }
            else if (!is_game_status && status_string != null && status_string != "" && status_type == (int)diagnostic_data_types.DIAGNOSTIC_DATA_ATTACHMENT)
            {
                lock (_attachmentLock)
                {
                    switch (status_datatype)
                    {
                        case (int)diagnostic_data_attachment_types.DIAGNOSTIC_DATA_ATTACHMENT_GENERIC:
                            _forumPostAttachments.Add(new GHPostAttachment(status_string, "application/zip", "diagnostic data", !is_game_status, status_type, false));
                            break;
                        case (int)diagnostic_data_attachment_types.DIAGNOSTIC_DATA_ATTACHMENT_FILE_DESCRIPTOR_LIST:
                            _forumPostAttachments.Add(new GHPostAttachment(status_string, "text/plain", "file descriptor list", !is_game_status, status_type, true));
                            break;
                    }
                }
            }
            else if (!is_game_status && status_string != null && status_string != "" && status_type == (int)diagnostic_data_types.DIAGNOSTIC_DATA_CREATE_ATTACHMENT_FROM_TEXT)
            {
                if (status_datatype == (int)diagnostic_data_attachment_types.DIAGNOSTIC_DATA_ATTACHMENT_FILE_DESCRIPTOR_LIST)
                {
                    status_string = status_string.Replace(" | ", Environment.NewLine);
                    status_string = status_string.Replace("◙", Environment.NewLine);
                }

                string tempdirpath = Path.Combine(GHApp.GHPath, GHConstants.UploadDirectory);
                if (!Directory.Exists(tempdirpath))
                    AppUtils.CheckCreateDirectory(tempdirpath);
                int number = 0;
                string temp_string;
                do
                {
                    temp_string = Path.Combine(tempdirpath, "tmp_attachment_" + number + ".txt");
                    number++;
                } while (File.Exists(temp_string));

                GHApp.GnollHackService.Chmod(tempdirpath, (uint)ChmodPermissions.S_IALL);
                try
                {
                    using (FileStream fs = new FileStream(temp_string, FileMode.Create))
                    {
                        using (StreamWriter sw = new StreamWriter(fs))
                        {
                            sw.Write(status_string);
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.WriteLine(e.Message);
                }
                lock (_attachmentLock)
                {
                    _forumPostAttachments.Add(new GHPostAttachment(temp_string, "text/plain", "diagnostic data", !is_game_status, status_type, true));
                }
            }
        }

        private readonly object _attachmentLock = new object();
        private List<GHPostAttachment> _forumPostAttachments = new List<GHPostAttachment>();
        private List<GHPostAttachment> _xlogPostAttachments = new List<GHPostAttachment>();

        public void ActivateLocalGameButton()
        {
            StartLocalGrid.IsEnabled = true;
            StartLocalGameButton.TextColor = GHColors.White;
        }

        private async void StartLocalGameButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await StartLocalGame();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        public async Task StartLocalGame()
        {
            try
            {
                StartLocalGrid.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();

                if (!await GHApp.WaitForGameEngineThreadToEndAsync(GHConstants.GameStartEngineWaitTimeoutMs))
                {
                    GHApp.ReportRefusedGameStart("StartLocalGame");
                    DisplayAlertGrid("Game Still Running",
                        "Your previous game is still running in the background, so a new game cannot start. Please wait a moment and try again. If this keeps happening, close GnollHack and start it again.",
                        "OK", GHColors.Orange);
                    StartLocalGrid.IsEnabled = true;
                    return;
                }

                if (GHApp.TournamentMode)
                {
                    if (!GHApp.HasInternetAccess)
                    {
                        _popupStyle = popup_style.GeneralDialog;
                        PopupCheckBoxLayout.IsVisible = false;
                        PopupTitleLabel.TextColor = GHColors.Orange;
                        PopupTitleLabel.Text = "No Internet";
                        PopupLabel.Text = "You must be connected to internet to start a Tournament game. Please make sure you have an internet connection.";
                        PopupGrid.IsVisible = true;
                        StartLocalGrid.IsEnabled = true;
                        GHApp.AddSentryBreadcrumb("Popup: " + PopupTitleLabel.Text, GHConstants.SentryGnollHackGeneralCategoryName);
                        return;
                    }

                    if (!GHApp.XlogUserNameVerified)
                    {
                        bool missingcredentials = string.IsNullOrEmpty(GHApp.XlogUserName);
                        bool incorrectcredentials = GHApp.XlogCredentialsIncorrect;
                        bool missingorincorrectcredentials = missingcredentials || incorrectcredentials;
                        if (!missingorincorrectcredentials)
                        {
                            DisplayAlertGrid("Credentials Verification", "Verifying credentials... Please wait.", "OK", GHColors.TitleGoldColor);
                            await GHApp.TryVerifyXlogUserNameAsync();
                            AlertGrid.IsVisible = false;
                        }
                        if (!GHApp.XlogUserNameVerified)
                        {
                            _popupStyle = popup_style.GeneralDialog;
                            PopupCheckBoxLayout.IsVisible = false;
                            PopupTitleLabel.TextColor = GHColors.Orange;
                            PopupTitleLabel.Text = "Tournament Verification Failed";
                            PopupLabel.Text = "User name and password for Server Posting have not been verified. Please set and verify these in Settings in the Server Posting section.";
                            PopupGrid.IsVisible = true;
                            StartLocalGrid.IsEnabled = true;
                            GHApp.AddSentryBreadcrumb("Popup: " + PopupTitleLabel.Text, GHConstants.SentryGnollHackGeneralCategoryName);
                            return;
                        }
                    }
                }

                if (GHApp.IsSaveFileTrackingNeeded && GHApp.SaveFileTracking && !GHApp.HasXlogCredentials
                    && !wizardModeSwitch.IsToggled && !casualModeSwitch.IsToggled)
                {
                    bool hasNoUserName = string.IsNullOrWhiteSpace(GHApp.XlogUserName);
                    bool hasNoPassword = string.IsNullOrWhiteSpace(GHApp.XlogPassword);
                    string missing = hasNoUserName && hasNoPassword ? "user name and password are" : hasNoUserName ? "user name is" : "password is";
                    _popupStyle = popup_style.GeneralDialog;
                    PopupCheckBoxLayout.IsVisible = false;
                    PopupTitleLabel.TextColor = GHColors.Orange;
                    PopupTitleLabel.Text = "Save File Tracking Credentials Missing";
                    PopupLabel.Text = "Your GnollHack account " + missing + " missing but save file tracking is on. Please go to Settings and either switch save file tracking off or add user name and password under Server Posting section before starting the game.";
                    PopupGrid.IsVisible = true;
                    StartLocalGrid.IsEnabled = true;
                    GHApp.AddSentryBreadcrumb("Popup: " + PopupTitleLabel.Text, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }

                StartLocalGameButton.TextColor = GHColors.Gray;
                carouselView.Stop();

                //GHGame curGame = GHApp.CurrentGHGame;
                //if (curGame != null)
                //{
                //    await TerminateAndRestartGame(curGame);
                //}
                //else
                {
                    long numberofgames = Preferences.Get("NumberOfGames", 0L);
                    Preferences.Set("NumberOfGames", numberofgames + 1L);

                    var gamePage = new GamePage(this);
                    gamePage.EnableWizardMode = wizardModeSwitch.IsToggled;
                    gamePage.EnableCasualMode = casualModeSwitch.IsToggled;
                    gamePage.EnableModernMode = !classicModeSwitch.IsToggled;
                    if (await GHApp.TryPushModalPageAsync(gamePage))
                    {
                        HideCarouselIfCovered(true);
                        await gamePage.StartNewGame();
                    }
                    else
                    {
                        ActivateLocalGameButton();
                        carouselView.Play();
                        DisplayAlertGrid("Error", "Error occurred when starting the game: the game screen could not be opened.", "OK", GHColors.Red);
                    }
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("StartLocalGameButton_Clicked: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                DisplayAlertGrid("Error", "Error occurred when starting the game: " + ex.Message, "OK", GHColors.Red);
            }
        }

        private bool _firsttime = true;

        public void UpdateLayout()
        {
            wizardModeGrid.IsVisible = GHApp.DeveloperMode && !GHApp.TournamentMode;
            if (!GHApp.DeveloperMode || GHApp.TournamentMode)
                wizardModeSwitch.IsToggled = false;

            tournamentModeGrid.IsVisible = GHApp.TournamentMode;

            classicModeGrid.IsVisible = !GHApp.TournamentMode;
            classicModeSwitch.IsToggled = GHApp.ClassicMode || GHApp.TournamentMode;
            casualModeGrid.IsVisible = !GHApp.TournamentMode;
            casualModeSwitch.IsToggled = GHApp.CasualMode && !GHApp.TournamentMode;

            ResetButton.IsVisible = GHApp.DeveloperMode;
            OptionsButton.IsVisible = GHApp.DeveloperMode;

            UpdateMobileVersionLabel();
            UpdateModeDescription();
            UpdateScreenCornerMargins();
            UpdateScreenScale();
        }

        /* The upper button grid's top and right margin, clear of a rounded display corner */
        private double GetScreenCornerMargin()
        {
            GHDisplayCornerInfo cornerInfo;
            GHScreenCorners.TryGetDisplayCornerInfo(this, out cornerInfo);
            GHScreenCornerModel cornerModel = GHScreenCorners.BuildModel(cornerInfo, GHApp.AvoidRoundedCorners);
            return Math.Max(10.0, cornerModel.DiagonalShift(ScreenCornerPosition.TopRight));
        }

        /* Keeps the top-right button grid clear of a rounded display corner */
        private void UpdateScreenCornerMargins()
        {
            double cornerMargin = GetScreenCornerMargin();
#if GNH_MAUI
            UpperButtonGrid.Margin = new Microsoft.Maui.Thickness(10, cornerMargin, cornerMargin, 5);
#else
            UpperButtonGrid.Margin = new Thickness(10, cornerMargin, cornerMargin, 5);
#endif
        }

        protected override double GetScreenScaleLimit(double width, double height)
        {
            return GHScreenScaleMath.MainMenuLimit(width, height, CountVisibleUpperButtons(), GetScreenCornerMargin());
        }

        private int CountVisibleUpperButtons()
        {
            int count = 0;
            if (ResetButton.IsVisible)
                count++;
            if (VaultButton.IsVisible)
                count++;
            if (OptionsButton.IsVisible)
                count++;
            if (SettingsButton.IsVisible)
                count++;
            if (AboutButton.IsVisible)
                count++;
            if (ExitButton.IsVisible)
                count++;
            return count;
        }

        protected override void OnScreenScaleApplied(double scale)
        {
            if (!string.IsNullOrEmpty(modeDescriptionLabel.Text))
                modeDescriptionLabel.SizeToText(ModeDescriptionMaxTextWidth * scale);
        }

        private async Task<bool> BackButtonPressed(object sender, EventArgs e)
        {
            if (ExitButton.IsEnabled && ExitButton.IsVisible && StartButtonLayout.IsVisible)
                await ExitApp();
            return false;
        }

        private void TerminateAndRestartGame()
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null) 
            {
                //if (WasGameSaved)
                //{
                    carouselView.Stop();
                    var gamePage = new GamePage(this);
                    gamePage.EnableWizardMode = curGame.WizardMode;
                    gamePage.EnableCasualMode = curGame.CasualMode;
                    gamePage.EnableModernMode = curGame.ModernMode;
                    GHApp.CancelSaveGame = true;
                    curGame.TerminateGnollHackAndRestartGameInNewGamePage();
                //}
                //else
                //{
                    //await GHApp.PushModalPageAsync(gamePage, false);
                    //gamePage.StartExistingGame();
                    //curGame.ReactivateGame();
                    //ShowWaitAndCloseApp();
                //}
            }
            WaitLayout.IsVisible = false;
        }

        private bool AllowStartExistingGame 
        {  
            get 
            {
                return GHConstants.AllowRestartGameUponActivityDestruction && GHApp.IsAndroid && GHApp.WasGameSaved && GHApp.GameStarted; 
            } 
        }

        private async void ContentPage_Appearing(object sender, EventArgs e)
        {
            try
            {
                await ContentPage_AppearingAsync(sender, e);
            }
            catch (Exception ex)
            {
                // WORKAROUND(WA-MAUI-0035): An animation on a destroyed window throws ObjectDisposedException
                if (GHCaughtExceptionPolicy.IsWindowTeardown(ex, IsWindowDestroyed))
                {
                    GHApp.MaybeWriteGHLog("MainPage.ContentPage_Appearing: stopped (window destroyed " + IsWindowDestroyed + "): "
                                          + ex.GetType().Name + ": " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }
                GHApp.ReportCaughtException(ex);
                throw;
            }
        }

        private async Task ContentPage_AppearingAsync(object sender, EventArgs e)
        {
            TrackWindowLifetime();
            GHApp.BackButtonPressed += BackButtonPressed;
            _gamepadNavigator.Attach();
            UpdateLayout();
            GHGame curGame = GHApp.CurrentGHGame;
            if (_firsttime && (curGame != null || GHApp.MainPageConstructorRunNumber > 1)) // Restart
            {
                GHApp.MaybeWriteGHLog("MainPage restart: game " + (curGame != null)
                                      + ", engine thread active " + GHApp.IsGameEngineThreadActive
                                      + ", page destroyed with game on " + GHApp.GamePageDestroyedWithGameOn
                                      + ", allow existing game " + AllowStartExistingGame,
                                      true, GHConstants.SentryGnollHackGeneralCategoryName);
                _firsttime = false;
                await _startUpBitmapsTask;

                bool shownWait = false;
                Task processStartUpTask = _processStartUpTask;
                if (processStartUpTask == null || !processStartUpTask.IsCompleted)
                {
                    shownWait = !WaitLayout.IsVisible;
                    if (shownWait)
                        WaitLayout.IsVisible = true;
                    GHApp.MaybeWriteGHLog("MainPage restart: waiting for startup tasks", true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                bool processStartUpFailed = false;
                try
                {
                    await GetOrStartProcessStartUp();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                    processStartUpFailed = true;
                }
                if (shownWait)
                    WaitLayout.IsVisible = false;
                if (IsPresentationStopped)
                    return;
                if (processStartUpFailed)
                {
                    DisplayAlertGrid("Startup Incomplete", "GnollHack could not finish starting. Please press OK to exit the app and then restart GnollHack.", "OK", GHColors.Orange, AppCloseStyle.ExitApp);
                    return;
                }

                AppUtils.SetWindowFocus();
                GnollHackLabel.Text = "GnollHack";
                FinishedLogoFadeIn = true;
                StartLogoImage.Opacity = 0.0; /* To make sure */
                StartLogoImage.IsVisible = false;
                FmodLogoImage.Opacity = 0.0; /* To make sure */
                FmodLogoImage.IsVisible = false;

                carouselView.Init();
                ShowCarousel();
                carouselView.InvalidateSurface();
                carouselView.Opacity = 1.0; /* To make sure */
                UpperButtonGrid.IsVisible = true;
                UpperButtonGrid.Opacity = 1.0;  /* To make sure */
                StartButtonLayout.IsVisible = true;
                StartButtonLayout.Opacity = 1.0;  /* To make sure */
                LogoGrid.IsVisible = true;
                LogoGrid.Opacity = 1.0;  /* To make sure */

                if (curGame != null)
                {
                    StartLocalGameButton.TextColor = GHColors.Gray;
                    StartLocalGrid.IsEnabled = false;
                    WaitLayout.IsVisible = false;
                    carouselView.Play();

                    if (AllowStartExistingGame)
                    {
                        Preferences.Set("WentToSleepWithGameOn", false);
                        Preferences.Set("GameSaveResult", 0);
                        DisplayAlertGrid(GHApp.IsAndroid ? "Android Activity Restart" : "Game Screen Restart",
                            "Android destroyed GnollHack's " + (GHApp.IsAndroid ? "activity" : "game screen") + " when backgrounded. Please press OK to return to your game.",
                                "OK", GHColors.Orange, AppCloseStyle.ReturnToGame, true);
                    }
                    else
                    {
                        Preferences.Set("WentToSleepWithGameOn", false);
                        Preferences.Set("GameSaveResult", 0);
                        if (GHApp.IsAndroid)
                        {
                            DisplayAlertGrid("Android Activity Restart",
                                "Android destroyed GnollHack's activity when backgrounded, which may lead to unstable performance. Please press OK to exit the app and then restart GnollHack.",
                                    "OK", GHColors.Orange, AppCloseStyle.ExitApp);
                        }
                        else
                        {
                            DisplayAlertGrid("Unexpected App Restart",
                                "GnollHack experienced an unexpected app window restart, which may lead to unstable performance. Please press OK to exit the app and then restart GnollHack.",
                                    "OK", GHColors.Orange, AppCloseStyle.ExitApp);
                        }
                    }

                    return;
                }
                else
                {
                    /* The Android activity was recreated with the process still alive, so
                       StartUpTasks does not run on this path. Silent mode must therefore be
                       re-read and re-applied here, before the intro music starts. */
                    GHApp.SilentMode = Preferences.Get("SilentMode", false);
                    GHApp.FmodService?.StopAllUISounds();
                    PlayMainScreenVideoAndMusic();
                    if (!_startUpNoticesShown)
                        await ShowPendingStartUpNoticesAsync();
                }
            }
            else if (_firsttime)
            {
                _firsttime = false;
                GHStartupTimeline.Current.Mark(GHStartupMilestone.MainPage);
                GHApp.DebugWriteProfilingStopwatchTimeAndRestart("MainPage First Time");
                GHApp.InitializeConnectivity();
                GHApp.InitializeBattery();
                AppUtils.SetWindowFocus();

                if (GHApp.IsAndroid && !GHApp.UsePlatformRenderLoop && GHApp.PlatformService != null)
                {
                    string animationSettingName = GHApp.OneUIAnimationSettingName;
                    bool removeanimationson = GHApp.PlatformService.IsRemoveAnimationsOn();
                    if (removeanimationson)
                    {
                        DisplayAlertGrid(GHApp.IsSamsung ? animationSettingName + " is On" : "Invalid Animator Duration Scale",
                            "GnollHack has detected invalid animation settings." 
                            + (GHApp.IsPlatformRenderLoopAvailable ? " You can either turn on Platform Render Loop in GnollHack settings or adjust your device animation settings." : "") 
                            + (GHApp.IsSamsung ? " In the Android Settings app, please switch off \"" + animationSettingName + "\" under Accessibility > Visibility Enhancements." : " In the Android settings app, please adjust the value of \"Animator duration scale\" to 1x under Developer Options > Animator duration scale."),
                            "OK", GHColors.Orange, GHApp.IsPlatformRenderLoopAvailable ? AppCloseStyle.Normal : AppCloseStyle.ExitAppOnHangupAndRemoveAnimations);
                    }
                    else
                    {
                        float scalesetting = GHApp.PlatformService.GetAnimatorDurationScaleSetting();
                        float scalecurrent = GHApp.PlatformService.GetCurrentAnimatorDurationScale();
                        if (scalecurrent == 0.0f)
                        {
                            if (scalesetting == 0.0f)
                                DisplayAlertGrid("Invalid Animator Duration Scale",
                                    "GnollHack failed to automatically adjust Animator Duration Scale and it remains switched off." 
                                    + (GHApp.IsPlatformRenderLoopAvailable ? " You can either turn on Platform Render Loop in GnollHack settings or adjust your device animation settings." : "") 
                                    + (GHApp.IsAndroid ? " In the Android Settings app, please adjust the value to 1x under Developer Options > Animator duration scale. If your device has a setting named \"" + animationSettingName + "\" under Accessibility > Visibility Enhancements, this setting needs to be disabled, too." : ""),
                                    "OK", GHColors.Orange, GHApp.IsPlatformRenderLoopAvailable ? AppCloseStyle.Normal : AppCloseStyle.ExitAppOnHangupAndAnimatorDuration);
                            else
                                DisplayAlertGrid("Invalid Animator Duration Scale",
                                    "GnollHack failed to automatically adjust Animator Duration Scale and it has become turned off." 
                                    + (GHApp.IsPlatformRenderLoopAvailable ? " You can either turn on Platform Render Loop in GnollHack settings or adjust your device animation settings." : "") 
                                    + (GHApp.IsAndroid ? " In the Android Settings app, please check that the value is 1x under Developer Options > Animator duration scale. If your device has a setting named \"" + animationSettingName + "\" under Accessibility > Visibility Enhancements, this setting needs to be disabled, too." : ""),
                                    "OK", GHColors.Orange, GHApp.IsPlatformRenderLoopAvailable ? AppCloseStyle.Normal : AppCloseStyle.ExitAppOnHangupAndAnimatorDuration);
                        }
                        else if (scalecurrent == -1.0f)
                        {
                            /* GnollHack could not determine current animator duration scale */
                        }
                    }
                }

                await StartFadeLogoIn();
                await GetOrStartProcessStartUp();
                GHStartupTimeline.Current.Mark(GHStartupMilestone.StartUpTasks);
                await StartFadeIn();
                if (IsPresentationStopped)
                {
                    GHApp.MaybeWriteGHLog("MainPage: Startup presentation stopped: window destroyed " + IsWindowDestroyed + ", app closing " +
                                          GHApp.IsAppClosing, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }
                GHStartupTimeline.Current.Mark(GHStartupMilestone.MainMenu);
                GHApp.MaybeWriteGHLog("Startup timing: " + GHStartupTimeline.Current.FormatTimings(), true, GHConstants.SentryGnollHackGeneralCategoryName);
                StartLogoImage.IsVisible = false;
                FmodLogoImage.IsVisible = false;

                bool previousInformationShown = await ShowPendingStartUpNoticesAsync();
                if (IsPresentationStopped)
                    return;
#if GNH_AVALONIA && LINUX
                GnollHackM.GHAvaloniaDesktopEntry.RefreshIfMoved();
                if (!previousInformationShown && GnollHackM.GHAvaloniaDesktopEntry.ShouldOffer())
                {
                    Preferences.Set(GnollHackM.GHAvaloniaDesktopEntry.AskedPreferenceKey, true);
                    DisplayEventGrid("Application Menu",
                        "Add GnollHack to your application menu? The menu entry will start this AppImage file. You can add or remove the entry later in Settings.",
                        "Add", "Not Now", 2);
                    previousInformationShown = true;
                }
#endif
                if (!previousInformationShown && GHConstants.EventAskForStarGazers && GHApp.HasInternetAccess)
                {
                    bool showStarGazers = false;
                    int star_gazers = 0;
                    try
                    {
                        bool StarGazersRequested = Preferences.Get("StarGazersRequested", false);
                        long NumberOfGames = Preferences.Get("NumberOfGames", 0L);
                        long TotalPlayTime = GHApp.RealPlayTime;

                        if (!StarGazersRequested && ((NumberOfGames >= GHConstants.StarGazerRequestNumberOfGames && TotalPlayTime >= GHConstants.StarGazerRequestTotalPlayTime) || GHApp.DeveloperMode))
                        {
                            using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                            {
                                client.DefaultRequestHeaders.Add("User-Agent", "GnollHack");
                                HttpResponseMessage message = await client.GetAsync(new Uri(GHConstants.GnollHackiGitHubApiPage));
                                if (message != null && message.IsSuccessStatusCode && message.Content != null)
                                {
                                    string content = await message.Content.ReadAsStringAsync();
                                    if (!string.IsNullOrWhiteSpace(content))
                                    {
                                        using (JsonDocument doc = JsonDocument.Parse(content))
                                        {
                                            JsonElement root = doc.RootElement;
                                            star_gazers = root.GetProperty("stargazers_count").GetInt32();
                                            if (star_gazers > 0)
                                            {
                                                Preferences.Set("StarGazersRequested", true);
                                                if (star_gazers < 500)
                                                {
                                                    showStarGazers = true;
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                    if (showStarGazers)
                    {
                        DisplayEventGrid("Give Us a Star on GitHub", 
                            "You can help our GitHub wiki to gain more search engine visibility by starring the GnollHack repository! When we reach 500 stars, search engines are allowed to index the wiki.\n\nWe have currently " + star_gazers + " stars.",
                            "Give Star", "Later", 1);
                    }
                }

                if (IsPresentationStopped)
                    return;

                //if (!previousInformationShown)
                {
                    if (DisplayAchievementsGained())
                        previousInformationShown = true;
                }

                /* This last, since the store review may not show up */
                if (!previousInformationShown && GHApp.HasInternetAccess)
                {
                    try
                    {
                        bool ReviewRequested = Preferences.Get("StoreReviewRequested", false);
                        long NumberOfGames = Preferences.Get("NumberOfGames", 0L);
                        long TotalPlayTime = GHApp.RealPlayTime;

                        if (!ReviewRequested && ((NumberOfGames >= GHConstants.StoreReviewRequestNumberOfGames && TotalPlayTime >= GHConstants.StoreReviewRequestTotalPlayTime) || GHApp.DeveloperMode))
                        {
                            previousInformationShown = true;
                            Preferences.Set("StoreReviewRequested", true);
                            UpperButtonGrid.IsEnabled = true; /* Just in case of a hangup */
                            LogoGrid.IsEnabled = true; /* Just in case of a hangup */
                            await GHApp.PlatformService?.RequestAppReview(this); /* Platform implementation is async, so this should return immediately */
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                }
            }
            else if (!GHApp.GameStarted)
            {
                if ((!GHApp.MainScreenMusicStarted))
                    PlayMainScreenVideoAndMusic();
            }

            if (IsPresentationStopped)
                return;
            UpperButtonGrid.IsEnabled = true;
            LogoGrid.IsEnabled = true;

            await StartGeneralTimerAsync();
        }

        /* Shows the one-time startup notices on this page unless the startup presentation has stopped;
           true when a notice was shown */
        private async Task<bool> ShowPendingStartUpNoticesAsync()
        {
            if (IsPresentationStopped)
                return false;

            LowMemoryExitNoticeKind lowMemoryExit = LowMemoryExitNoticeKind.None;
            try
            {
                lowMemoryExit = await Task.Run(() => GHApp.CheckPreviousLowMemoryExit());
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            if (IsPresentationStopped)
                return false;

            bool previousInformationShown = false;
            if (GHApp.InformAboutSaveGameBreakingVersion)
            {
                GHApp.InformAboutSaveGameBreakingVersion = false;

                string endText = "";
                bool isfromgoogleplay = true;
                if (GHApp.IsAndroid && isfromgoogleplay)
                    endText = "We recommend that you turn off Auto-Update from Google Play Store for GnollHack and manually apply updates when you have no saved games.";
                else if (GHApp.IsiOS)
                    endText = "We recommend that you disable automatic updates by toggling off App Updates under App Store section in the Settings app, and manually apply updates when you have no saved games.";
                else if (GHApp.IsWindows)
                {
                    if (GHApp.IsPackaged)
                        endText = "We recommend that you disable automatic updates by toggling off App Updates under Profile > Settings in the Microsoft Store app, and manually apply updates when you have no saved games.";
                    else
                    {
                        if (GHApp.IsSteam)
                        {
                            endText = "You can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                        }
                        else
                        {
                            endText = "We recommend that you do not use an automatic update of GnollHack, and manually apply updates only when you have no saved games.";
                        }
                    }
                }
                else if (GHApp.IsLinux || GHApp.IsMacOS)
                {
                    if (GHApp.IsSteam)
                        endText = "You can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                    else if (GHApp.IsAppImage)
                        endText = "We recommend that you turn off automatic updates for GnollHack in your AppImage updater, such as Gear Lever or AppImageUpdate, and manually apply updates when you have no saved games.";
                    else
                        endText = "We recommend that you do not use an automatic update of GnollHack, and manually apply updates only when you have no saved games.";
                }
                else
                    endText = "We recommend that you disable automatic updates in your device settings and manually apply updates when you have no saved games.";

                bool isImminent = GHApp.IsSaveGameBreakingChangeUpcoming;
                DisplayAlertGrid(isImminent ? "Upcoming Save Incompatibility" : "Save Incompatibility Warning",
                    (isImminent ? "GnollHack is soon to be updated to a newer version " + GHApp.UpcomingSaveGameBreakingVersionText + ", for which your existing saved games are incompatible." 
                                : "A new version of GnollHack, version " + GHApp.UpcomingSaveGameBreakingVersionText + " or later, may be available for update but it is incompatible with your existing saved games.") 
                    + (string.IsNullOrEmpty(endText) ? "" : " " + endText)
                    , "OK", GHColors.Orange);

                Preferences.Set("Version" + GHApp.UpcomingSaveGameBreakingVersionShortText + "WarningShown", true);
                Preferences.Set("ShowUpcomingVersion" + GHApp.UpcomingSaveGameBreakingVersionShortText + "AutoUpdateAlert", true);
                previousInformationShown = true;
            }
            if (GHApp.InformAboutGameTermination && (GHApp.DebugLogMessages || GHApp.GameSaveStatus == 0))
            {
                GHApp.InformAboutGameTermination = false;
                DisplayAlertGrid("Unexpected Game Termination", "GnollHack was unexpectedly terminated when running on background. " + (lowMemoryExit == LowMemoryExitNoticeKind.InBackground ? GHLowMemoryExitNotice.BackgroundTerminationText : "This may have been instructed by the operating system or the user.") + (GHApp.GameSaveStatus == 0 ? " Your game may be recoverable from the crash." : " Your game was saved before the termination."), "OK", GHColors.Orange);
                previousInformationShown = true;
            }
            string lowMemoryMessage = GHLowMemoryExitNotice.Message(lowMemoryExit);
            if (lowMemoryMessage != null)
            {
                DisplayAlertGrid(GHLowMemoryExitNotice.Title, lowMemoryMessage, "OK", GHColors.Orange);
                previousInformationShown = true;
            }
            if (DisplaySaveFailedOnBackgroundInfo())
                previousInformationShown = true;
            if (GHApp.InformAboutIncompatibleSavedGames)
            {
                GHApp.InformAboutIncompatibleSavedGames = false;
                try
                {
                    Preferences.Set("IncompatibleSavedGamesNoticePending", false);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
                DisplayAlertGrid("Incompatible Saved Games", "GnollHack has been updated to a newer version, for which your existing saved games are incompatible.", "OK", GHColors.Orange); // To downgrade back to the earlier version, back up first your save files using About -> Export Saved Games and then follow the instructions at About -> Downgrade.
                previousInformationShown = true;
            }
            if (GHApp.InformAboutSlowSounds)
            {
                DisplayAlertGrid("Slow Sounds", "GnollHack is running on Android in Debug Mode using the APK format, which causes sounds to play slow. Please switch Streaming Banks to Memory on in Settings.", "OK", GHColors.Orange);
                previousInformationShown = true;
            }
#if WINDOWS || WINDOWS_AVALONIA
            if (GHApp.GpuPreferenceRestartNeeded)
            {
                DisplayAlertGrid("High-Performance GPU", "GnollHack has requested Windows to run it on your high-performance GPU. Please restart GnollHack for the setting to take effect.", "OK", GHColors.Orange);
                previousInformationShown = true;
            }
            else
#endif
            if (GHApp.InformAboutGPU)
            {
                if (GHApp.IsWindowsAvalonia)
                {
                    DisplayAlertGrid("Multiple GPUs", "GnollHack is currently not using a high-performance GPU, which may impact performance. Please switch to a high performance graphics preference in Windows Settings App at System > Display > Graphics > Add Desktop App > " + Path.Combine(AppContext.BaseDirectory, "GnollHackM.exe") + ".", "OK", GHColors.Orange);
                }
                else if (GHApp.IsSteam)
                {
                    DisplayAlertGrid("Multiple GPUs", "GnollHack is currently not using a high-performance GPU, which may impact performance. Please switch to a high performance graphics preference in Windows Settings App at System > Display > Graphics > Add Desktop App > the .exe file under C:\\Program Files (x86)\\Steam\\steamapps\\common\\GnollHack.", "OK", GHColors.Orange);
                }
                else
                {
                    DisplayAlertGrid("Multiple GPUs", "GnollHack is currently not using a high-performance GPU, which may impact performance. Please switch to a high performance graphics preference in Windows Settings App at System > Display > Graphics > Add App > Microsoft Store App > Options.", "OK", GHColors.Orange);
                }
                GHApp.HasInformedAboutGPU = true;
                previousInformationShown = true;
            }
            if (GHApp.InformAboutRecordingSetOff)
            {
                DisplayAlertGrid("Recording Switched Off", string.Format("You are are running low on free disk space ({0:0.00} GB). Game recording has been switched off in Settings." + (GHApp.InformAboutFreeDiskSpace ? " Please consider freeing disk space on your device." : ""), (double)GHConstants.LowFreeDiskSpaceThresholdInBytes / (1024 * 1024 * 1024)), "OK", GHColors.Orange);
                previousInformationShown = true;
            }
            else if (GHApp.InformAboutFreeDiskSpace)
            {
                DisplayAlertGrid("Very Low Free Disk Space", string.Format("You are are running very low on free disk space ({0:0.00} GB). Please consider freeing disk space on your device.", (double)GHConstants.VeryLowFreeDiskSpaceThresholdInBytes / (1024 * 1024 * 1024)), "OK", GHColors.Orange);
                previousInformationShown = true;
            }
            _startUpNoticesShown = true;
            return previousInformationShown;
        }

        public async Task InitializeServices()
        {
            try
            {
                GHApp.ReportPreferencesStartupProblems();
                bool resetFiles = Preferences.Get("ResetAtStart", true);
                if (resetFiles)
                {
                    /* Regenerable files only: empty preferences do not mean an empty data folder */
                    AppUtils.ClearCoreFiles();
                    Preferences.Set("ResetAtStart", false);
                    Preferences.Set("ResetExternalFiles", true);
                }
                AppUtils.ResetAcquiredFiles();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }

            await TryInitializeGnollHack();
            await TryInitializeSecrets();
            if (!GHApp.IsAppClosing)
                TryInitializeFMOD();
        }

        public void TryReadSettings()
        {
            try
            {
                GHApp.ReadSettings();
                Array.Sort<SecretsFile>(GHApp.CurrentSettings.files, new SecretsFileSizeComparer());
            }
            catch (Exception ex)
            {
                DisplayAlertGrid("Reading Secrets File Failed", "GnollHack failed to read secrets file: " + ex.Message, "OK", GHColors.Red);
            }
        }

        public async Task TryInitializeGnollHack()
        {
            try
            {
                await GHApp.GnollHackService.InitializeGnollHack();
            }
            catch (Exception ex)
            {
                DisplayAlertGrid("GnollHack Initialization Failed", "Initializing GnollHack failed: " + ex.Message, "OK", GHColors.Red);
            }
        }
        public async Task TryInitializeSecrets()
        {
            try
            {
                await GHApp.GnollHackService.InitializeFilesInSettings(GHApp.CurrentSettings);
            }
            catch (Exception ex)
            {
                DisplayAlertGrid("Secrets Initialization Failed", "Initializing secrets failed: " + ex.Message, "OK", GHColors.Red);
            }
        }

        public void TryInitializeFMOD()
        {
            try
            {
                GHApp.FmodService.InitializeFmod();
                GHApp.ApplyCurrentMuteState(); /* A fresh FMOD system starts unmuted */
            }
            catch (Exception ex)
            {
#if GNH_MAUI && (WINDOWS || WINDOWS_AVALONIA)
                if (ex is DllNotFoundException || ex is BadImageFormatException)
                    NativeLibraryPreflightWindows.ReportNonFatalLoadFailure(ex, "fmod.dll", "fmodstudio.dll");
#endif
                DisplayAlertGrid("FMOD Initialization Failed", "Initializing FMOD failed: " + ex.Message, "OK", GHColors.Red);
            }
        }

        public void TryClearCoreFiles()
        {
            try
            {
                AppUtils.ClearCoreFiles();
            }
            catch (Exception ex)
            {
                DisplayAlertGrid("File Clearing Failure", "GnollHack failed to clear core files: " + ex.Message, "OK", GHColors.Orange);
            }
        }

        private void ProcessBonesDeletions(string dir, string fileprefix)
        {
            if (dir != null && Directory.Exists(dir))
            {
                string[] filepaths = Directory.GetFiles(dir);
                if (filepaths != null)
                {
                    GHApp.MaybeWriteGHLog("ProcessBonesDeletions in " + dir + ": " + filepaths.Length);
                    foreach (string filepath in filepaths)
                    {
                        if (filepath != null)
                        {
                            FileInfo fileinfo = new FileInfo(filepath);
                            if (fileinfo != null && fileinfo.Exists && (fileprefix == null || fileprefix == "" || fileinfo.Name.StartsWith(fileprefix)))
                            {
                                GHBonesDeletion bd = null;
                                try
                                {
                                    string json = "";
                                    using (Stream stream = File.OpenRead(filepath))
                                    {
                                        if (stream != null)
                                        {
                                            using (StreamReader sr = new StreamReader(stream))
                                            {
                                                json = sr.ReadToEnd();
                                            }
                                            bd = JsonConvert.DeserializeObject<GHBonesDeletion>(json);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    GHApp.MaybeWriteGHLog("Exception occurred while reading bones deletion reminder " + filepath + ": " + ex.Message);
                                    try
                                    {
                                        File.Delete(filepath); // Delete corrupted reminder file
                                    }
                                    catch (Exception deleteEx)
                                    {
                                        GHApp.MaybeWriteGHLog("Deleting corrupted reminder file failed: " + deleteEx.Message);
                                    }
                                    bd = null;
                                }

                                if (bd != null && !string.IsNullOrWhiteSpace(bd.BonesFileName))
                                {
                                    string full_filepath = Path.Combine(GHApp.GHPath, bd.BonesFileName);
                                    bool success = false;
                                    try
                                    {
                                        if (File.Exists(full_filepath))
                                        {
                                            File.Delete(full_filepath);
                                            GHApp.MaybeWriteGHLog("Successfully deleted bones file from reminder: " + full_filepath);
                                        }
                                        else
                                        {
                                            // Targeted bones file does not exist, so reminder is obsolete
                                            GHApp.MaybeWriteGHLog("Bones file in reminder does not exist: " + full_filepath);
                                        }
                                        success = true;
                                    }
                                    catch (Exception ex)
                                    {
                                        GHApp.MaybeWriteGHLog("Deleting bones file " + full_filepath + " from reminder failed: " + ex.Message);
                                    }

                                    if (success)
                                    {
                                        try
                                        {
                                            File.Delete(filepath); // Delete the reminder file
                                        }
                                        catch (Exception ex)
                                        {
                                            GHApp.MaybeWriteGHLog("Deleting bones deletion reminder file failed: " + ex.Message);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private async Task StartUpTasks()
        {
            /* About a hundred PNG decodes, run alongside the rest of the start-up; only pages opened after
               startup read these images. Started first so that a MainPage built after an activity restart
               always waits for this decode. */
            _startUpBitmapsTask = Task.Run(() =>
            {
                GHApp.InitAdditionalCachedBitmaps();
                GHApp.InitSymbolBitmaps();
                GHApp.InitGameBitmaps();
            });

            // WORKAROUND(WA-MAUI-0033): An awaited MAUI animation resumes inside the animation frame callback
            /* StartFadeLogoIn completes inside the logo fade's last animation frame */
            await Task.Yield();
            GHApp.InitFileDescriptors();
            GHApp.MigrateMapRefreshRatePreference();

            TryReadSettings();
            await InitializeServices();

            AppUtils.ClearAiFiles();
            CleanTransferDirectories();
            TryDeleteFrameLog();
            TryDeleteMessageExports();
            TryDeleteOverseerDebugLogs();

            GHApp.InitAdditionalTypefaces();
            await _startUpBitmapsTask;
#if GNH_MAUI && ENABLE_RUNTIME_EFFECTS
            GHApp.InitRuntimeEffects();
#endif

            // WORKAROUND(WA-MAUI-0022): First use of a custom font sometimes fails on Windows
            /* Loading MAUI fonts is needed on Windows to avoid COM re-entrancy issues */
#if WINDOWS
            await GHApp.InitBaseFontsViaGrid(RootGrid);
#endif

            GHApp.ReadUserData();
            GHApp.CheckUserData();
            GHApp.DiscoveredMusicBits = GHApp.GetDiscoveredTracks();
            GHApp.AddPreDiscoveredMusic();
            GHApp.InitAchievements();
            GHApp.AddGainedAchievements();

            carouselView.Init();

            string verstr = "?";
            string verid = "?";
            string fmodverstr = "?";
            string skiaverstr = "?";
            string skiasharpverstr = "?";
            string frameworkverstr = "?";
            string frameworkUIverstr = "?";
            string frameworkUIfullverstr = "";
            string avaloniaverstr = "";
            string avaloniamauiverstr = "";
            string runtimeverstr = "?";
            ulong vernum = 0UL;
            ulong vercompat = 0UL;
            bool isdebug = false;
            try
            {
                verstr = GHApp.GnollHackService.GetVersionString();
                verid = GHApp.GnollHackService.GetVersionId();
                vernum = GHApp.GnollHackService.GetVersionNumber();
                vercompat = GHApp.GnollHackService.GetVersionCompatibility();
                isdebug = GHApp.GnollHackService.IsDebug();
                fmodverstr = GHApp.FmodService.GetVersionString();
                skiaverstr = SkiaSharpVersion.Native.ToString();
                frameworkverstr = RuntimeInformation.FrameworkDescription ?? "?";
                int pidx = frameworkverstr.IndexOf(" (");
                if (pidx > 0)
                {
                    frameworkverstr = frameworkverstr.Substring(0, pidx);
                }
                //string pverstr_detailed = (Attribute.GetCustomAttribute(typeof(Button).Assembly, typeof(AssemblyFileVersionAttribute), false) as AssemblyFileVersionAttribute)?.Version;
                string pverstr = "";
#if GNH_MAUI
                pverstr = (Attribute.GetCustomAttribute(typeof(Microsoft.Maui.Controls.Button).Assembly, typeof(AssemblyInformationalVersionAttribute), false) as AssemblyInformationalVersionAttribute)?.InformationalVersion;
#else
                pverstr = (Attribute.GetCustomAttribute(typeof(Xamarin.Forms.Button).Assembly, typeof(AssemblyInformationalVersionAttribute), false) as AssemblyInformationalVersionAttribute)?.InformationalVersion;
#endif
                if (!string.IsNullOrWhiteSpace(pverstr))
                {
                    int plusIdx = pverstr.IndexOf("+");
                    if (plusIdx > 0)
                    {
                        pverstr = pverstr.Substring(0, plusIdx);
                    }
                    frameworkUIfullverstr = pverstr;
                    int minusIdx = pverstr.IndexOf("-");
                    if (minusIdx > 0)
                    {
                        pverstr = pverstr.Substring(0, minusIdx);
                    }

                    frameworkUIverstr = pverstr;
                }
                runtimeverstr = Environment.Version.ToString() ?? "?";
                pidx = runtimeverstr.IndexOf(" (");
                if (pidx > 0)
                {
                    runtimeverstr = runtimeverstr.Substring(0, pidx);
                }
                Assembly skiaSharpAssem = typeof(SkiaSharpVersion).Assembly;
                AssemblyName skiaSharpAssemName = skiaSharpAssem.GetName();
                Version ver = skiaSharpAssemName.Version;
                skiasharpverstr = ver.Major + "." + ver.Minor;
                var attr = skiaSharpAssem
                    .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false)
                    as AssemblyInformationalVersionAttribute[];
                if (attr != null && attr.Length > 0)
                {
                    string fullverid = attr[0].InformationalVersion;
                    if (!string.IsNullOrWhiteSpace(fullverid))
                    {
                        skiasharpverstr = AppUtils.ParseSkiaSharpVersionString(fullverid);
                    }
                }
                GHApp.ListGPUs();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#if GNH_AVALONIA
            try
            {
                avaloniaverstr = GetInformationalVersionWithoutMetadata(typeof(Avalonia.AvaloniaObject).Assembly);
                avaloniamauiverstr = GetInformationalVersionWithoutMetadata(Assembly.Load(new AssemblyName("Avalonia.Controls.Maui")));
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
            GHApp.GHVersionString = verstr;
            GHApp.GHVersionNumber = vernum;
            GHApp.GHVersionCompatibility = vercompat;
            GHApp.GHVersionId = verid;
            GHApp.GHDebug = isdebug;
            GHApp.FMODVersionString = fmodverstr;
            GHApp.SkiaVersionString = skiaverstr;
            GHApp.SkiaSharpVersionString = skiasharpverstr;
            GHApp.FrameworkVersionString = frameworkverstr;
            GHApp.UIFrameworkVersionString = frameworkUIverstr;
            GHApp.UIFrameworkFullVersionString = frameworkUIfullverstr;
            GHApp.AvaloniaVersionString = avaloniaverstr;
            GHApp.AvaloniaMauiVersionString = avaloniamauiverstr;
            GHApp.RuntimeVersionString = runtimeverstr;

            if (GHApp.GHVersionNumber != 0UL && GHApp.GHReplayCompatibility > GHApp.GHVersionNumber)
            {
                string msg = "GHConstants.ReplayVersionCompatibility " + GHApp.GHReplayCompatibility.ToString("X8")
                    + " is newer than the engine version " + GHApp.GHVersionNumber.ToString("X8") + ".";
                Debug.WriteLine(msg);
                GHApp.MaybeWriteGHLog(msg);
#if DEBUG
                Debug.Fail(msg);
#endif
            }

            //VersionLabel.Text = verid;
            GnollHackLabel.Text = "GnollHack";

            try
            {
                string prev_version = Preferences.Get("VersionId", "");
                ulong prev_vernum = (ulong)Preferences.Get("VersionNumber", 0L);
                GHApp.GHPreviousVersionNumber = prev_vernum;

                if (prev_version != verid || prev_vernum != vernum)
                {
                    TryClearCoreFiles();
                    await TryInitializeGnollHack();
                    await TryInitializeSecrets();
                }
                if (prev_vernum > 0 && prev_vernum < vercompat)
                    GHApp.CheckForIncompatibleSavedGames();

                Preferences.Set("VersionId", verid);
                Preferences.Set("VersionNumber", (long)vernum);
            }
            catch (Exception ex)
            { 
                Debug.WriteLine(ex.Message); 
            }

            CleanDirectories();

            GHApp.PlatformService.OnDemandPackStatusNotification += OnDemandPackEventHandler;
            StartFetchOnDemandFiles();

            if (GHApp.IsAppClosing)
                return;
            await GHApp.SetSoundBanksUpForLoading();
            if (GHApp.LoadBanks)
            {
                /* loadBankFile blocks until the Studio update thread has run the load */
                await Task.Run(() =>
                {
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Master);
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Preliminary);
                });
            }

            float generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume;
            generalVolume = Preferences.Get("GeneralVolume", GHConstants.DefaultGeneralVolume);
            musicVolume = Preferences.Get("MusicVolume", GHConstants.DefaultMusicVolume);
            ambientVolume = Preferences.Get("AmbientVolume", GHConstants.DefaultAmbientVolume);
            dialogueVolume = Preferences.Get("DialogueVolume", GHConstants.DefaultDialogueVolume);
            effectsVolume = Preferences.Get("EffectsVolume", GHConstants.DefaultEffectsVolume);
            uiVolume = Preferences.Get("UIVolume", GHConstants.DefaultUIVolume);

            /* Apply the user's silent mode setting BEFORE any sound is started, and
               outside the try block below, so that an exception thrown by any of the
               FMOD calls can never leave the app running unmuted. */
            GHApp.SilentMode = Preferences.Get("SilentMode", false);

            try
            {
                /* Adjust first UI volumes */
                GHApp.FmodService?.AdjustUIVolumes(generalVolume, musicVolume, uiVolume);
                GHGame curGame = GHApp.CurrentGHGame;
                if (curGame != null)
                {
                    /* Game is ongoing, so ask GHGame to handle this */
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetVolume, generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume));
                }
                else
                {
                    /* Adjust directly, since there's no game thread */
                    GHApp.FmodService?.AdjustGameVolumes(generalVolume, musicVolume, ambientVolume, dialogueVolume, effectsVolume, uiVolume);
                }
                if (GHApp.LoadBanks)
                {
                    MainScreenMusicAttempted = true;
                    AppUtils.PlayMainScreenMusic();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            string directory5 = Path.Combine(GHApp.GHPath, GHConstants.GeneralTaskQueueDirectory);
            if (Directory.Exists(directory5))
            {
                ProcessBonesDeletions(directory5, GHConstants.BonesDeleteFileNamePrefix);
            }

            GHApp.DebugCheckCurrentFileDescriptor("StartUpTasksFinish");
        }

#if GNH_AVALONIA
        /* The informational version without its "+<commit>" build metadata, or "?" */
        private static string GetInformationalVersionWithoutMetadata(Assembly assembly)
        {
            string version = assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (string.IsNullOrWhiteSpace(version))
                return "?";
            int plusIdx = version.IndexOf('+');
            return plusIdx > 0 ? version.Substring(0, plusIdx) : version;
        }
#endif

        private void CleanDirectories()
        {
            try
            {
                /* Clean the archive temp directory */
                string archive_path = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                if (Directory.Exists(archive_path))
                    Directory.Delete(archive_path, true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

//#if IOS
//            try
//            {
//                /* Clean any leftover share-cache files from a previous session.
//                 * ShareFile() copies files to CacheDirectory on iOS to work
//                 * around an NSItemProvider sandbox crash, and those copies
//                 * cannot be deleted immediately because the share sheet may
//                 * still be using them when the await returns. */
//                string cacheDir = FileSystem.CacheDirectory;
//                if (Directory.Exists(cacheDir))
//                {
//                    foreach (string file in Directory.GetFiles(cacheDir))
//                    {
//                        try
//                        {
//                            File.Delete(file);
//                        }
//                        catch (Exception ex2)
//                        {
//                            Debug.WriteLine($"Failed to delete cached share file '{file}': {ex2.Message}");
//                        }
//                    }
//                }
//            }
//            catch (Exception ex)
//            {
//                Debug.WriteLine(ex.Message);
//            }
//#endif
        }

        private void OnDemandPackEventHandler(object sender, AssetPackStatusEventArgs e)
        {
            int status = e.Status;
            switch (status)
            {
                case GHAssetPackStatus.Pending:
                    DownloadLabel.Text = "On-demand pack is pending";
                    break;
                case GHAssetPackStatus.Downloading:
                    DownloadLabel.Text = "On-demand pack is downloading: " + e.DownloadedBytes + " / " + e.TotalBytes + " (" + Math.Round(e.PercentDownloaded, 1) + ")";
                    break;
                case GHAssetPackStatus.Transferring:
                    DownloadLabel.Text = "On-demand pack is transferring";
                    break;
                case GHAssetPackStatus.Completed:
                    DownloadLabel.Text = "On-demand pack has completed download: " + e.CompletedAssetPackPath;
                    break;
                case GHAssetPackStatus.Failed:
                    DownloadLabel.Text = "On-demand pack download failed";
                    break;
                case GHAssetPackStatus.Canceled:
                    DownloadLabel.Text = "On-demand pack download was cancelled";
                    break;
                case GHAssetPackStatus.WaitingForWifi:
                    DownloadLabel.Text = "On-demand pack download is waiting for wifi";
                    break;
                case GHAssetPackStatus.NotInstalled:
                    DownloadLabel.Text = "On-demand pack is not installed";
                    break;
            }
        }

        private void StartFetchOnDemandFiles()
        {
            if (GHApp.IsAndroid && GHApp.DownloadOnDemandPackage)
            {
                DownloadLabel.Text = "";
                string path = GHApp.PlatformService.GetAbsoluteOnDemandAssetPath(GHConstants.OnDemandPackName);
                if (path == null)
                {
                    int res = GHApp.PlatformService.FetchOnDemandPack(GHConstants.OnDemandPackName);
                }
            }
        }

        public void PlayMainScreenVideoAndMusic()
        {
            ShowCarousel();
            carouselView.Play();
            AppUtils.PlayMainScreenMusic();
        }

        //private readonly object _startUpLock = new object();
        private int _finishedLogoFadeIn = 0;
        /* The first MainPage's startup image decode; a MainPage built after an activity restart waits for it */
        private static Task _startUpBitmapsTask = Task.CompletedTask;
        private bool FinishedLogoFadeIn { get { return Interlocked.CompareExchange(ref _finishedLogoFadeIn, 0, 0) != 0; } set { Interlocked.Exchange(ref _finishedLogoFadeIn, value ? 1 : 0); } }
        /* Set when StartUpTasks has loaded the banks and tried the main screen music */
        private int _mainScreenMusicAttempted = 0;
        private bool MainScreenMusicAttempted { get { return Interlocked.CompareExchange(ref _mainScreenMusicAttempted, 0, 0) != 0; } set { Interlocked.Exchange(ref _mainScreenMusicAttempted, value ? 1 : 0); } }
#if GNH_MAUI
        IDispatcherTimer _startUpTimer;
#endif

        /* StartUpTasks of the process, started by the first MainPage to need it; it outlives that page's window */
        private static Task _processStartUpTask;
        /* Set when a MainPage has shown the one-time startup notices */
        private static bool _startUpNoticesShown = false;

        private readonly CancellationTokenSource _windowLifetime = new CancellationTokenSource();
#if GNH_MAUI
        private Microsoft.Maui.Controls.Window _lifetimeWindow;
#endif
        /* True once the window showing this page has been destroyed; a new window gets a new MainPage */
        private bool IsWindowDestroyed { get { return _windowLifetime.IsCancellationRequested; } }
        /* True when the startup presentation must stop: the window is gone, or the app is closing, which on
           desktop is routed to CloseApp without destroying the window first */
        private bool IsPresentationStopped { get { return IsWindowDestroyed || GHApp.IsAppClosing; } }

        private Task GetOrStartProcessStartUp()
        {
            if (_processStartUpTask == null)
                _processStartUpTask = StartUpTasks();
            return _processStartUpTask;
        }

        private void TrackWindowLifetime()
        {
#if GNH_MAUI
            if (_lifetimeWindow != null)
                return;
            Microsoft.Maui.Controls.Window window = Window;
            if (window == null)
            {
                GHApp.MaybeWriteGHLog("MainPage: No window to track at Appearing", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }
            _lifetimeWindow = window;
            _lifetimeWindow.Destroying += LifetimeWindow_Destroying;
#endif
        }

#if GNH_MAUI
        private void LifetimeWindow_Destroying(object sender, EventArgs e)
        {
            _lifetimeWindow.Destroying -= LifetimeWindow_Destroying;
            GHApp.MaybeWriteGHLog("MainPage: Window destroyed", true, GHConstants.SentryGnollHackGeneralCategoryName);
            /* Destroying is raised before the handler is disconnected and the window scope disposed, so the abort
               registrations of running fades still find their services */
            try
            {
                _windowLifetime.Cancel();
            }
            catch (AggregateException ex)
            {
                Debug.WriteLine(ex);
            }
            _startUpTimer?.Stop();
        }
#endif

        /* Fades view unless the startup presentation has stopped; false when it had, before or during the fade */
#if GNH_MAUI
        private async Task<bool> FadeWhilePresentingAsync(Microsoft.Maui.Controls.VisualElement view, double opacity)
#else
        private async Task<bool> FadeWhilePresentingAsync(Xamarin.Forms.VisualElement view, double opacity)
#endif
        {
            if (IsPresentationStopped)
                return false;
#if GNH_MAUI
            await view.FadeToAsync(opacity, 250, null, _windowLifetime.Token);
#else
            await view.FadeTo(opacity, 250);
#endif
            return !IsPresentationStopped;
        }

        private async Task StartFadeLogoIn()
        {
            if (await FadeWhilePresentingAsync(StartLogoImage, 1))
            {
                StartLogoImage.Opacity = 1.0; /* To make sure */
                if (await FadeWhilePresentingAsync(FmodLogoImage, 1))
                    FmodLogoImage.Opacity = 1.0; /* To make sure */
            }
            FinishedLogoFadeIn = true;

            //List<Task> tasklist = new List<Task> { t1, t2 };
            //await Task.WhenAll(tasklist);
        }

        private void StartStartUpTimer()
        {
#if GNH_MAUI
            _startUpTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            _startUpTimer.Interval = TimeSpan.FromSeconds(GHConstants.StartUpTimeOut);
            _startUpTimer.IsRepeating = false;
            _startUpTimer.Tick += (s, e) =>
            {
                if (!FinishedLogoFadeIn)
                    ShowStartUpTimeOutAlert();
            };
            _startUpTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(GHConstants.StartUpTimeOut), () =>
            {
                if (!FinishedLogoFadeIn)
                    ShowStartUpTimeOutAlert();
                return false;
            });
#endif
        }

        private void ShowStartUpTimeOutAlert()
        {
            DisplayAlertGrid("Startup Timeout", 
                "GnollHack has exceeded its startup timeout limit, possibly due to animations being turned off." 
                    + (GHApp.IsAndroid && GHApp.IsSamsung ? " In Android Settings, please switch off Accessibility > Visual Enhancements > " 
                    + GHApp.OneUIAnimationSettingName + "." 
                : " Please check your device animation settings."), 
                "OK", GHColors.Orange, AppCloseStyle.ExitAppOnHangup);
        }

        private async Task StartFadeIn()
        {
            if (!await FadeWhilePresentingAsync(StartLogoImage, 0))
                return;
            StartLogoImage.Opacity = 0.0; /* To make sure */
            if (!await FadeWhilePresentingAsync(FmodLogoImage, 0))
                return;
            FmodLogoImage.Opacity = 0.0; /* To make sure */
            //Task[] tasklist1 = new Task[2] { t1, t2 };
            //Task.WaitAll(tasklist1);

            ShowCarousel();
            carouselView.InvalidateSurface();
            if (!await FadeWhilePresentingAsync(carouselView, 1))
                return;
            carouselView.Opacity = 1.0; /* To make sure */
            carouselView.Play();

            UpperButtonGrid.IsVisible = true;

            if (!await FadeWhilePresentingAsync(UpperButtonGrid, 1))
                return;
            UpperButtonGrid.Opacity = 1.0;  /* To make sure */
            StartButtonLayout.IsVisible = true;
            if (!await FadeWhilePresentingAsync(StartButtonLayout, 1))
                return;
            StartButtonLayout.Opacity = 1.0;  /* To make sure */
            LogoGrid.IsVisible = true;
            if (!await FadeWhilePresentingAsync(LogoGrid, 1))
                return;
            LogoGrid.Opacity = 1.0;  /* To make sure */

            //List<Task> tasklist2 = new List<Task> { t3, t4, t5 };
            //await Task.WhenAll(tasklist2);
        }

        private async void ExitAppButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                GHApp.AddSentryBreadcrumb("Exit button clicked.", GHConstants.SentryGnollHackGeneralCategoryName);
                await ExitApp();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                throw;
            }
        }

        private async Task ExitApp(bool allowAlerts = true)
        {
            GHApp.AddSentryBreadcrumb("ExitApp", GHConstants.SentryGnollHackGeneralCategoryName);
            UpperButtonGrid.IsEnabled = false;
            ExitButton.IsEnabled = false;
            ExitButton.TextColor = GHColors.Red;
            AppUtils.PlayButtonClickedSound();

            bool hideautoupdatealert = Preferences.Get("HideAutoUpdateAlert", false);
            bool showautoupdatealertupcoming = GHApp.IsSaveGameBreakingNotificationOn ? Preferences.Get("ShowUpcomingVersion" + GHApp.UpcomingSaveGameBreakingVersionShortText + "AutoUpdateAlert", false) : false;
            bool isfromgoogleplay = true;
            if (allowAlerts && (!hideautoupdatealert || showautoupdatealertupcoming) && !GHApp.IsNoStore)
            {
                _popupStyle = popup_style.DisableAutoUpdate;
                PopupCheckBoxLayout.IsVisible = true;
                PopupTitleLabel.TextColor = GHColors.Red;
                PopupTitleLabel.Text = "Auto-Update Warning";
                bool isImminient = showautoupdatealertupcoming ? GHApp.IsSaveGameBreakingChangeUpcoming : false;
                string startText = showautoupdatealertupcoming 
                    ? (isImminient ? "Updating GnollHack to the upcoming version " + GHApp.UpcomingSaveGameBreakingVersionText + " will"
                                   : "Updating GnollHack to version " + GHApp.UpcomingSaveGameBreakingVersionText + " or later will") 
                    : "Updating GnollHack may";
                if (GHApp.IsAndroid && isfromgoogleplay)
                    PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you turn off Auto-Update from Google Play Store for GnollHack and manually apply updates when you have no saved games.";
                else if (GHApp.IsiOS)
                    PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you disable automatic updates by toggling off App Updates under App Store section in the Settings app, and manually apply updates when you have no saved games.";
                else if (GHApp.IsWindows)
                {
                    if (GHApp.IsPackaged)
                        PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you disable automatic updates by toggling off App Updates under Profile > Settings in the Microsoft Store app, and manually apply updates when you have no saved games.";
                    else
                    {
                        if (GHApp.IsSteam)
                        {
                            if (showautoupdatealertupcoming)
                                PopupLabel.Text = (isImminient ? "The upcoming GnollHack version " + GHApp.UpcomingSaveGameBreakingVersionText + " will be incompatible with your saved games." 
                                    : "A newer version of GnollHack, version " + GHApp.UpcomingSaveGameBreakingVersionText + " or later, is incompatible with your saved games.") 
                                    + " You can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                            else
                                PopupLabel.Text = "Some updates of GnollHack may be incompatible with your saved games. In such a case, you can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                        }
                        else
                        {
                            PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you do not use an automatic update of GnollHack, and manually apply updates only when you have no saved games.";
                        }
                    }
                }
                else if (GHApp.IsLinux || GHApp.IsMacOS)
                {
                    if (GHApp.IsSteam)
                    {
                        if (showautoupdatealertupcoming)
                            PopupLabel.Text = (isImminient ? "The upcoming GnollHack version " + GHApp.UpcomingSaveGameBreakingVersionText + " will be incompatible with your saved games."
                                : "A newer version of GnollHack, version " + GHApp.UpcomingSaveGameBreakingVersionText + " or later, is incompatible with your saved games.")
                                + " You can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                        else
                            PopupLabel.Text = "Some updates of GnollHack may be incompatible with your saved games. In such a case, you can revert to an old version of the game by going to the Betas tab under GnollHack Properties and activating a compatible version therein.";
                    }
                    else if (GHApp.IsAppImage)
                    {
                        PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you turn off automatic updates for GnollHack in your AppImage updater, such as Gear Lever or AppImageUpdate, and manually apply updates only when you have no saved games.";
                    }
                    else
                    {
                        PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you do not use an automatic update of GnollHack, and manually apply updates only when you have no saved games.";
                    }
                }
                else
                    PopupLabel.Text = startText + " cause your saved games to become invalid. We recommend that you disable automatic updates in your device settings and manually apply updates when you have no saved games.";
                PopupGrid.IsVisible = true;
            }
            else
            {
                await CheckPendingTasksAndExit();
            }
        }

        public async Task CheckPendingOrPressOk()
        {
            if (PopupGrid.IsVisible)
            {
                PopupOkButton.IsEnabled = false;
                PopupOkButton2.IsEnabled = false;
                PopupGrid.IsVisible = false;
                PopupOkButton.IsVisible = true;
                PopupButtonGrid.IsVisible = false;
            }

            if (PendingTasksGrid.IsVisible)
            {
                if (PendingTasksGrid.IsEnabled)
                    await PendingTasksOk();
            }
            else
            {
                if (!ExitButton.IsEnabled)
                    return;
                await ExitApp(false);
            }
        }

        public void ForceCloseApp()
        {
            //_popupStyle = popup_style.ForceCloseApp;
            //PopupCheckBoxLayout.IsVisible = false;
            //PopupTitleLabel.TextColor = GHColors.Red;
            //PopupTitleLabel.Text = "Restart Required";
            //PopupLabel.Text = "A panic may have caused the app state to become unstable. Please exit and restart GnollHack.";
            //PopupGrid.IsVisible = true;
            //GHApp.AddSentryBreadcrumb("Popup: " + PopupTitleLabel.Text, GHConstants.SentryGnollHackGeneralCategoryName);
            DisplayAlertGrid("Restart Required",
                "A panic may have caused the app state to become unstable. Please exit and restart GnollHack.",
                    "OK", GHColors.Orange, AppCloseStyle.ExitApp);
        }

        private async Task CheckPendingTasksAndExit()
        {
            GHApp.AddSentryBreadcrumb("CheckPendingTasksAndExit", GHConstants.SentryGnollHackGeneralCategoryName);
            GHApp.CheckWriteUserDataToDisk(); /* Just in case */
            PendingGeneralTimerTasks = CalculatePendingGeneralTimerTasks();
            if (PendingGeneralTimerTasks > 0)
            {
                await StartGeneralTimerAsync();
                UpdateGeneralTimerTasksLabel(true);
                PendingTasksGrid.IsEnabled = true;
                PendingTasksGrid.IsVisible = true;
                GHApp.AddSentryBreadcrumb("Pending General Timer Tasks", GHConstants.SentryGnollHackGeneralCategoryName);
            }
            else
            {
                await CloseApp();
                ExitButton.TextColor = GHColors.White;
                ExitButton.IsEnabled = true;
                UpperButtonGrid.IsEnabled = true;
            }
        }

        //private readonly object _closingAppLock = new object();
        private async Task CloseApp()
        {
            if (GHApp.CheckCloseAndSetTrue)
                return;

            try
            {
                Task processStartUpTask = _processStartUpTask;
                if (processStartUpTask != null && !processStartUpTask.IsCompleted)
                {
                    GHApp.AddSentryBreadcrumb("CloseApp: waiting for startup tasks", GHConstants.SentryGnollHackGeneralCategoryName);
                    await Task.WhenAny(processStartUpTask, Task.Delay(GHConstants.CloseAppStartUpWaitMilliseconds));
                }
                GHApp.AddSentryBreadcrumb("CloseApp", GHConstants.SentryGnollHackGeneralCategoryName);
                DoStopGeneralTimer();
                GHApp.StopPlatformRenderLoop();
                GHApp.ShutDownMemoryWarnings();
                GHApp.UnsubscribeFromEvents();
                GHApp.CheckCloseGnhThread(); /* Close GnhThread if a game is still ongoing for some reason */
                Task t1 = GeneralTimerTasksAsync(); /* Make sure outstanding queues are processed before closing application */
                Task t2 = Task.Delay(1000); /* Give 1 second to close at maximum */
                await Task.WhenAny(t1, t2);
                carouselView.Stop();
                GHApp.FmodService?.StopAllGameSounds((uint)StopSoundFlags.All, 0U);
                await Task.Delay(100);
                GHApp.FmodService?.StopAllUISounds();
                await Task.Delay(100);
                GHApp.FmodService?.ShutdownFmod();
                await Task.Delay(60);
                GHApp.BeforeExitApp();
                await GHApp.FinishApp();
                await GHApp.EndSentrySessionAndFlushAsync();
                GHApp.PlatformService?.CloseApplication();
                GHApp.AddSentryBreadcrumb("Post CloseApplication", GHConstants.SentryGnollHackGeneralCategoryName);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog(ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                Environment.Exit(0);
            }

#if !GNH_MAUI
            await Task.Delay(100);
            try
            {
                Xamarin.Forms.Application.Current.Quit();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            await Task.Delay(100);
            try
            {
                Process.GetCurrentProcess().Kill();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        private void DoStopGeneralTimer()
        {
#if GNH_MAUI
            _generalTimer?.Stop();
            StopGeneralTimer = false;
            GeneralTimerIsOn = false;
#else
            StopGeneralTimer = true; /* Stop timer */
#endif
        }

        private async void ResetButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenResetPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        private async Task OpenResetPage()
        {
            UpperButtonGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            carouselView.Stop();
            StopGeneralTimer = true;
            var resetPage = new ResetPage(this);
            //await GHApp.PushModalPageAsync(resetPage);
            await GHApp.PushModalPageAsync(resetPage);
            HideCarouselIfCovered();
            StopGeneralTimer = false;
            await StartGeneralTimerAsync();
            UpperButtonGrid.IsEnabled = true;
        }

        private async void SettingsButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenSettingsPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        public async Task OpenSettingsPage()
        {
            UpperButtonGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            carouselView.Stop();
            var settingsPage = new SettingsPage(null, this);
            await GHApp.PushModalPageAsync(settingsPage);
            //await GHApp.PushModalPageAsync(settingsPage);
            HideCarouselIfCovered();
            UpperButtonGrid.IsEnabled = true;
        }

        private async void OptionsButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenOptionsPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        public async Task OpenOptionsPage()
        {
            UpperButtonGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            string fulltargetpath = Path.Combine(GHApp.GHPath, "defaults.gnh");
            var editorPage = new EditorPage(this, fulltargetpath, "Default Options File");
            try
            {
                editorPage.ReadFile();
                carouselView.Stop();
                await GHApp.PushModalPageAsync(editorPage);
                HideCarouselIfCovered();
            }
            catch (Exception ex)
            {
                editorPage.ClearTextEditor();
                DisplayAlertGrid("Reading Options File Failed", "GnollHack failed to read the options file: " + ex.Message, "OK", GHColors.Red);
            }
            UpperButtonGrid.IsEnabled = true;
        }

        private async void CreditsButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenAboutPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        /* The About page from the macOS application menu: only when the main menu shows with nothing over it */
        public async Task TryOpenAboutPageFromMenu()
        {
            try
            {
                if (GHApp.CurrentGamePage != null || GHApp.PageFromTopOfModalNavigationStack() != null || !UpperButtonGrid.IsEnabled)
                    return;
                await OpenAboutPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        private async Task OpenAboutPage()
        {
            UpperButtonGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            carouselView.Stop();
            StopGeneralTimer = true;
            var aboutPage = new AboutPage(this);
            //await GHApp.PushModalPageAsync(aboutPage);
            await GHApp.PushModalPageAsync(aboutPage);
            HideCarouselIfCovered();
            StopGeneralTimer = false;
            await StartGeneralTimerAsync();
            UpperButtonGrid.IsEnabled = true;
        }

        private void ContentPage_Disappearing(object sender, EventArgs e)
        {
            GHApp.BackButtonPressed -= BackButtonPressed;
            _gamepadNavigator.Detach();
            carouselView.Stop();
        }

        protected override bool OnBackButtonPressed()
        {
            return true;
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
                UpdateMainScreenBackgroundElement(true);
                UpdateScreenCornerMargins();
            }
        }

        public void UpdateMainScreenBackgroundStyle()
        {
            /* Change the situation as it would have been from the start */
            ShowCarousel();
        }

        public void UpdateMainScreenBackgroundElement(bool playAfterUpdate)
        {
            carouselView.InvalidateSurface();
        }

        private async void VaultButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await OpenVaultPage();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                UpperButtonGrid.IsEnabled = true;
            }
        }

        private async Task OpenVaultPage()
        {
            UpperButtonGrid.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            carouselView.Stop();
            var vaultPage = new VaultPage(this);
            await GHApp.PushModalPageAsync(vaultPage);
            HideCarouselIfCovered();
            UpperButtonGrid.IsEnabled = true;
        }

        /* Changes each time the carousel is shown or asked to hide, so a delayed hide that has been overtaken does
           nothing. Main thread only. */
        private int _carouselVisibilityRequest = 0;

        private void ShowCarousel()
        {
            _carouselVisibilityRequest++;
            carouselView.IsVisible = true;
        }

        /* Called after a push. A collapsed carousel allocates no canvas bitmap when the window is resized; the
           check keeps it visible when the push failed and nothing covers the main menu. releaseImages also frees the
           images, which a visible carousel needs for every repaint; Play loads them again. */
        public void HideCarouselIfCovered(bool releaseImages = false)
        {
            _carouselVisibilityRequest++;
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0034): A modal push completes when its slide-in starts
            int request = _carouselVisibilityRequest;
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(GHConstants.AvaloniaModalPushSlideWaitMs), () =>
            {
                if (request == _carouselVisibilityRequest)
                    HideCarouselNowIfCovered(releaseImages);
            });
#else
            HideCarouselNowIfCovered(releaseImages);
#endif
        }

        private void HideCarouselNowIfCovered(bool releaseImages)
        {
            if (GHApp.PageFromTopOfModalNavigationStack() == null)
                return;
            carouselView.IsVisible = false;
            if (releaseImages)
                carouselView.ShutDown();
        }

        /* Called before the page over the main menu is popped, so the carousel draws while still covered */
        public void StartCarouselViewAndEnableButtons()
        {
            ShowCarousel();
            carouselView.Play();
            UpperButtonGrid.IsEnabled = true;
        }

        public void PlayCarouselView()
        {
            ShowCarousel();
            carouselView.Play();
        }

        /* Leaves an already open popup alone */
        public bool ShowResourceWarningPopup()
        {
            if (PopupGrid.IsVisible)
                return false;
            _popupStyle = popup_style.GeneralDialog;
            PopupCheckBoxLayout.IsVisible = false;
            PopupTitleLabel.TextColor = GHColors.Orange;
            PopupTitleLabel.Text = "Resources Running Low";
            PopupLabel.Text = "GnollHack is using an unusually large amount of system resources. Please restart GnollHack.";
            PopupGrid.IsVisible = true;
            GHApp.AddSentryBreadcrumb("Popup: " + PopupTitleLabel.Text, GHConstants.SentryGnollHackGeneralCategoryName);
            return true;
        }

        private void UpdateMobileVersionLabel()
        {
#if GNH_AVALONIA
            MobileVersionLabel.Text = GHApp.PlatformDisplayName;
#else
            MobileVersionLabel.Text = GHApp.RuntimePlatform + " Version";
#endif
        }

        private void ClassicModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            GHApp.ClassicMode = e.Value;
            Preferences.Set("ClassicMode", GHApp.ClassicMode);
        }

        private void CasualModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {
            GHApp.CasualMode = e.Value;
            Preferences.Set("CasualMode", GHApp.CasualMode);
        }

        private enum popup_style
        {
            GeneralDialog = 0,
            DisableAutoUpdate,
            ForceCloseApp,
        }

        private string _popupViewUrl = string.Empty;
        private string _popupViewTitle = string.Empty;
        private popup_style _popupStyle = popup_style.GeneralDialog;
        private async void PopupOkButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await ClosePopup();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                PopupOkButton.IsEnabled = true;
                PopupOkButton2.IsEnabled = true;
            }
        }

        private async Task ClosePopup()
        {
            PopupOkButton.IsEnabled = false;
            PopupOkButton2.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            PopupGrid.IsVisible = false;
            PopupOkButton.IsVisible = true;
            PopupButtonGrid.IsVisible = false;
            if (_popupStyle == popup_style.DisableAutoUpdate)
            {
                if (PopupNoAgainCheckBox.IsChecked)
                {
                    Preferences.Set("HideAutoUpdateAlert", true);
                    if (GHApp.IsSaveGameBreakingNotificationOn)
                        Preferences.Set("ShowUpcomingVersion" + GHApp.UpcomingSaveGameBreakingVersionShortText + "AutoUpdateAlert", false);
                    await Task.Delay(50);
                }

                await CheckPendingTasksAndExit();
            }
            else if (_popupStyle == popup_style.ForceCloseApp)
            {
                await CheckPendingTasksAndExit();
            }
            PopupOkButton.IsEnabled = true;
            PopupOkButton2.IsEnabled = true;
        }

        private void TapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            _popupStyle = popup_style.GeneralDialog;
            PopupCheckBoxLayout.IsVisible = false;
            PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
            PopupTitleLabel.Text = "Classic Mode";
            PopupLabel.Text = "In Classic Mode, a character's death is permanent. The resulting score is listed in top scores. A dead character may arise as a ghost.\n\nIn Modern Mode, your god will revive you at the starting altar, or at another special location. Each such revival will reduce your game score, which will be recorded in top scores upon quitting or winning the game.";
            PopupGrid.IsVisible = true;
        }

        private void CasualTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            _popupStyle = popup_style.GeneralDialog;
            PopupCheckBoxLayout.IsVisible = false;
            PopupTitleLabel.TextColor = UIUtils.NHColor2XColor((int)NhColor.NO_COLOR, 0, false, true);
            PopupTitleLabel.Text = "Casual Mode";
            PopupLabel.Text = "Casual Mode is a non-scoring game mode in which your saved games will not be deleted after loading, enabling you to load them again after quitting or dying. Games in Casual Mode are recorded in top scores with zero score upon winning the game.";
            PopupGrid.IsVisible = true;
        }

        private void WizTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            _popupStyle = popup_style.GeneralDialog;
            PopupCheckBoxLayout.IsVisible = false;
            PopupTitleLabel.TextColor = GHColors.LightBlue;
            PopupTitleLabel.Text = "Wizard Mode";
            PopupLabel.Text = "Wizard Mode is a debug mode that makes you immortal and enables you to issue special wizard mode commands.";
            PopupGrid.IsVisible = true;
        }

        private void wizardModeSwitch_Toggled(object sender, ToggledEventArgs e)
        {

        }

        private void PopupNoAgainTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            PopupNoAgainCheckBox.IsChecked = !PopupNoAgainCheckBox.IsChecked;
        }

        public void Suspend()
        {
            carouselView.Stop();
            StopGeneralTimer = true;
        }

        public void Resume()
        {
            /* Plays only while MainPage itself is showing */
            if (GHApp.CurrentGamePage == null && GHApp.PageFromTopOfModalNavigationStack() == null)
            {
                carouselView.Play();
                if (MainScreenMusicAttempted && !GHApp.GameStarted && !GHApp.MainScreenMusicStarted)
                    AppUtils.PlayMainScreenMusic();
            }
            StopGeneralTimer = false;
            StartGeneralTimer();
            //DoKeyboardFocus();
        }

        public void DoKeyboardFocus()
        {
#if WINDOWS
            Microsoft.UI.Xaml.Controls.Button fbtn = KeyboardFocusButton.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.Button;
            if (fbtn != null)
            {
                fbtn.Focus(FocusState.Programmatic);
            }
#endif
        }

        private async void PendingTasksOkButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await PendingTasksOk();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                PendingTasksGrid.IsVisible = false;
                ExitButton.IsEnabled = true;
                UpperButtonGrid.IsEnabled = true;
            }
        }

        private async Task PendingTasksOk()
        {
            PendingTasksGrid.IsEnabled = false;
            await CloseApp();
            PendingTasksGrid.IsVisible = false; /* Insurance */
            ExitButton.TextColor = GHColors.White;
            ExitButton.IsEnabled = true;
            UpperButtonGrid.IsEnabled = true;
        }

        private void PendingTasksCancelButton_Clicked(object sender, EventArgs e)
        {
            PendingTasksGrid.IsEnabled = false;
            PendingTasksGrid.IsVisible = false;
            ExitButton.TextColor = GHColors.White;
            ExitButton.IsEnabled = true;
            UpperButtonGrid.IsEnabled = true;
        }

        private void TournamentTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            _popupStyle = popup_style.GeneralDialog;
            PopupCheckBoxLayout.IsVisible = false;
            PopupTitleLabel.TextColor = GHColors.LightGreen;
            PopupTitleLabel.Text = "Tournament Mode";
            PopupLabel.Text = "Tournament Mode is Classic Mode with minimum difficulty at Expert. It also forces on game progress and top score reporting, bones sharing, and game recording.";
            PopupGrid.IsVisible = true;
        }

        private void KeyboardFocusButton_Clicked(object sender, EventArgs e)
        {
            //if (GHApp.CurrentGamePage != null)
            //{
            //    GHApp.CurrentGamePage.SendEnterPressed();
            //}
        }

        private async void PopupViewButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_popupViewUrl) && Uri.IsWellFormedUriString(_popupViewUrl, UriKind.Absolute))
                    await GHApp.OpenBrowser(this, _popupViewTitle, new Uri(_popupViewUrl));
                else
                    DisplayAlertGrid("Malformed URL", "The URL was malformed: " + _popupViewUrl, "OK", GHColors.Orange);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async void AlertOkButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await AlertOkButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                throw;
            }
        }

        private async Task AlertOkButton_ClickedAsync(object sender, EventArgs e)
        {
            AlertOkButton.IsEnabled = false;
            AlertOkButton2.IsEnabled = false;
            AlertExitButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            AlertGrid.IsVisible = false;
            switch (_alertGridCloseAppStyle)
            {
                default:
                case AppCloseStyle.Normal:
                    /* Nothing special */
                    break;
                case AppCloseStyle.ExitAppOnHangup:
                    if (!FinishedLogoFadeIn)
                        await ShowWaitAndCloseApp();
                    break;
                case AppCloseStyle.ExitAppOnHangupAndRemoveAnimations:
                    if (!FinishedLogoFadeIn || (GHApp.PlatformService?.IsRemoveAnimationsOn() ?? true))
                        await ShowWaitAndCloseApp();
                    break;
                case AppCloseStyle.ExitAppOnHangupAndAnimatorDuration:
                    if (!FinishedLogoFadeIn || ((GHApp.PlatformService?.GetCurrentAnimatorDurationScale() ?? -1.0f) <= 0.0f))
                        await ShowWaitAndCloseApp();
                    break;
                case AppCloseStyle.ExitApp:
                    await ShowWaitAndCloseApp();
                    break;
                case AppCloseStyle.ReturnToGame:
                    TerminateAndRestartGame();
                    break;
            }
            AlertOkButton.IsEnabled = true;
            AlertOkButton2.IsEnabled = true;
            AlertExitButton.IsEnabled = true;
            DisplayNewAlert(); //Show next alert if there are more in the queue
        }

        private async void AlertExitButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                AlertOkButton.IsEnabled = false;
                AlertOkButton2.IsEnabled = false;
                AlertExitButton.IsEnabled = false;
                AppUtils.PlayButtonClickedSound();
                await ShowWaitAndCloseApp();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                throw;
            }
        }

        private async Task ShowWaitAndCloseApp()
        {
            WaitLabel.Text = "Exiting...";
            WaitLayout.IsVisible = true;
            await CloseApp();
        }

        private class DisplayAlertGridItem
        {
            public DisplayAlertGridItem()
            {

            }
            public DisplayAlertGridItem(string title, string message, string buttonText, Color titleColor, AppCloseStyle closeAppStyle = AppCloseStyle.Normal, bool showExitButton = false)
            {
                Title = title;
                Message = message;
                ButtonText = buttonText;
                TitleColor = titleColor;
                CloseAppStyle = closeAppStyle;
                ShowExitButton = showExitButton;
            }
            public string Title;
            public string Message;
            public string ButtonText;
            public Color TitleColor;
            public AppCloseStyle CloseAppStyle;
            public bool ShowExitButton;
        }

        private readonly Queue<DisplayAlertGridItem> _alertQueue = new Queue<DisplayAlertGridItem>();
        private enum AppCloseStyle
        {
            Normal = 0,
            ExitAppOnHangup = 1,
            ExitAppOnHangupAndRemoveAnimations = 2,
            ExitAppOnHangupAndAnimatorDuration = 3,
            ExitApp = 4,
            ReturnToGame = 5,
        }
        private AppCloseStyle _alertGridCloseAppStyle = AppCloseStyle.Normal;

        private void DisplayAlertGrid(string title, string message, string buttonText, Color titleColor, AppCloseStyle closeAppStyle = AppCloseStyle.Normal, bool showExitButton = false)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _alertQueue.Enqueue(new DisplayAlertGridItem(title, message, buttonText, titleColor, closeAppStyle, showExitButton));
                if (!AlertGrid.IsVisible)
                    DisplayNewAlert();
            });
        }

        /* One-button message box from AppUtils.DisplayMessageBox; returns before it is dismissed */
        public void DisplayMessageBoxAlert(string title, string message, string buttonText)
        {
            DisplayAlertGrid(title, message, buttonText, GHColors.Orange);
        }

        private void DisplayNewAlert()
        {
            if (_alertQueue.Count > 0)
            {
                try
                {
                    DisplayAlertGridItem alert = _alertQueue.Dequeue();
                    if (alert != null)
                    {
                        _alertGridCloseAppStyle = alert.CloseAppStyle;
                        AlertTitleLabel.Text = alert.Title;
                        AlertTitleLabel.TextColor = alert.TitleColor;
                        AlertLabel.Text = alert.Message;
                        AlertOkButton.Text = alert.ButtonText;
                        AlertOkButton2.Text = alert.ButtonText;
                        AlertOkButton.IsVisible = !alert.ShowExitButton;
                        AlertButtonGrid.IsVisible = alert.ShowExitButton;
                        AlertOkButton.IsEnabled = true;
                        AlertOkButton2.IsEnabled = true;
                        AlertExitButton.IsEnabled = true;
                        AlertGrid.IsVisible = true;
                        GHApp.AddSentryBreadcrumb("DisplayAlertAsync: " + alert.Message, GHConstants.SentryGnollHackGeneralCategoryName);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        //private async Task DisplayAlertOrGrid(string title, string message, string buttonText, Color titleColor)
        //{
        //    if (AlertGrid.IsVisible)
        //        await AppUtils.DisplayMessageBox(this, title, message, buttonText);
        //    else
        //        DisplayAlertGrid(title, message, buttonText, titleColor);
        //}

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
                if (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space)
                {
                    if (PendingTasksGrid.IsVisible && key == GHSpecialKey.Escape && PendingTasksCancelButton.IsVisible && PendingTasksCancelButton.IsEnabled)
                    {
                        PendingTasksCancelButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (PendingTasksGrid.IsVisible && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && PendingTasksOkButton.IsVisible && PendingTasksOkButton.IsEnabled)
                    {
                        pending = PendingTasksOk;
                        handled = true;
                    }
                    else if (AchievementGrid.IsVisible && AchievementOkButton.IsEnabled)
                    {
                        AchievementOkButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (TierGrid.IsVisible && TierOkButton.IsEnabled)
                    {
                        TierOkButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (EventGrid.IsVisible && EventButtonGrid.IsEnabled && key == GHSpecialKey.Escape)
                    {
                        EventCancelButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (EventGrid.IsVisible && EventButtonGrid.IsEnabled && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space))
                    {
                        EventOkButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (AlertGrid.IsVisible && AlertOkButton.IsEnabled)
                    {
                        AlertOkButton_Clicked(this, EventArgs.Empty);
                        handled = true;
                    }
                    else if (PopupGrid.IsVisible && ((PopupOkButton.IsVisible && PopupOkButton.IsEnabled) || (PopupButtonGrid.IsVisible && PopupOkButton2.IsVisible && PopupOkButton2.IsEnabled)))
                    {
                        pending = ClosePopup;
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

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            if (GHApp.PushingModalPage || GHApp.IsSystemBrowserOpen) /* Ignore key presses when opening a page or using a browser */
                return true;

            bool handled = false;
            if (AlertGrid.IsVisible || PopupGrid.IsVisible || PendingTasksGrid.IsVisible)
                return false;

            try
            {
                /* handled is read as soon as this method returns, so the key is resolved
                   synchronously here; the dispatched lambda yields at its first await */
                Func<Task> pending = null;
                switch (key)
                {
                    case (int)'p':
                        if (StartLocalGameButton.IsEnabled && StartLocalGrid.IsEnabled && StartLocalGameButton.IsVisible && StartLocalGrid.IsVisible && UpperButtonGrid.IsVisible)
                            pending = StartLocalGame;
                        handled = true;
                        break;
                    case (int)'s':
                        if (SettingsButton.IsEnabled && SettingsButton.IsVisible && UpperButtonGrid.IsVisible)
                            pending = OpenSettingsPage;
                        handled = true;
                        break;
                    case (int)'o':
                        if (OptionsButton.IsEnabled && OptionsButton.IsVisible && UpperButtonGrid.IsVisible)
                            pending = OpenOptionsPage;
                        handled = true;
                        break;
                    case (int)'r':
                        if (ResetButton.IsEnabled && ResetButton.IsVisible && UpperButtonGrid.IsVisible)
                            pending = OpenResetPage;
                        handled = true;
                        break;
                    case (int)'a':
                        if (AboutButton.IsEnabled && AboutButton.IsVisible && UpperButtonGrid.IsVisible)
                            pending = OpenAboutPage;
                        handled = true;
                        break;
                    case (int)'v':
                        if (VaultButton.IsEnabled && VaultButton.IsVisible && UpperButtonGrid.IsVisible)
                            pending = OpenVaultPage;
                        handled = true;
                        break;
                    case (int)'w': //Wizard mode
                        if (wizardModeSwitch.IsEnabled && wizardModeGrid.IsVisible && StartButtonLayout.IsVisible)
                            wizardModeSwitch.IsToggled = !wizardModeSwitch.IsToggled;
                        handled = true;
                        break;
                    case (int)'c': //Classic mode
                        if (classicModeSwitch.IsEnabled && classicModeGrid.IsVisible && StartButtonLayout.IsVisible)
                            classicModeSwitch.IsToggled = !classicModeSwitch.IsToggled;
                        handled = true;
                        break;
                    case (int)'C': //Casual mode
                        if (casualModeSwitch.IsEnabled && casualModeGrid.IsVisible && StartButtonLayout.IsVisible)
                            casualModeSwitch.IsToggled = !casualModeSwitch.IsToggled;
                        handled = true;
                        break;
                    case (int)'e':
                    case (int)'x':
                    case (int)'q':
                        if (ExitButton.IsEnabled && ExitButton.IsVisible && StartButtonLayout.IsVisible)
                            pending = () => ExitApp();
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
                Debug.WriteLine(ex);
            }
            return handled;
        }

        /* Gamepad focus: the upper buttons, the mode switches and Play Game, and each in-page popup's buttons while
           it is shown, in the order the special-key handler checks them; B on a popup acts as Escape, on the main
           layer nothing. A switch or check box shows its focus as a tint on the row holding it and its label. Right on
           a mode switch or Play Game goes to Exit, Left on an upper button to Classic Mode, and X, Y, Menu and View
           are shortcuts (HandleGamepadButton). modeDescriptionLabel says what the focused mode switch does. */
        private readonly GHGamepadPageNavigator _gamepadNavigator = new GHGamepadPageNavigator();

        private void InitializeGamepadNavigation()
        {
            _gamepadNavigator.IsBusy = () => WaitLayout.IsVisible;

            GHGamepadPageNavigator.Layer main = _gamepadNavigator.Main;
            modeDescriptionBackground.BackgroundColor = UIUtils.GamepadDescriptionBackgroundColor;
#if WINDOWS
            // WORKAROUND(WA-MAUI-0032): Input-transparent layout loses its background when its handler is created
            modeDescriptionBackground.HandlerChanged += (s, e) =>
                modeDescriptionBackground.Handler?.UpdateValue(nameof(Microsoft.Maui.IView.Background));
#endif
            main.Focus.ShownFocusChanged = view =>
            {
                _gamepadShownFocus = view;
                UpdateModeDescription();
            };
            /* Left on an upper button goes to Classic Mode, or Play Game while that is hidden */
            GHGamepadFocusList.EntryOptions leftToModesOptions = new GHGamepadFocusList.EntryOptions();
            leftToModesOptions.Adjust = dir =>
            {
                if (dir < 0 && !main.Focus.SetFocus(classicModeSwitch))
                    main.Focus.SetFocus(StartLocalGameButton);
            };
            foreach (CustomImageButton upperButton in new CustomImageButton[] { ResetButton, VaultButton, OptionsButton, SettingsButton, AboutButton, ExitButton })
                main.Add(upperButton, upperButton.PerformClick, null, null, leftToModesOptions);
            /* Right on a mode switch or Play Game goes to Exit */
            GHGamepadFocusList.EntryOptions rightToExitOptions = new GHGamepadFocusList.EntryOptions();
            rightToExitOptions.Adjust = dir =>
            {
                if (dir > 0)
                    main.Focus.SetFocus(ExitButton);
            };
            main.Add(classicModeSwitch, () => classicModeSwitch.IsToggled = !classicModeSwitch.IsToggled, null, classicModeGrid, rightToExitOptions);
            main.Add(casualModeSwitch, () => casualModeSwitch.IsToggled = !casualModeSwitch.IsToggled, null, casualModeGrid, rightToExitOptions);
            main.Add(wizardModeSwitch, () => wizardModeSwitch.IsToggled = !wizardModeSwitch.IsToggled, null, wizardModeGrid, rightToExitOptions);
            main.Add(StartLocalGameButton, StartLocalGameButton.PerformClick, null, null, rightToExitOptions);
            main.SetInitialFocus(StartLocalGameButton);

            GHGamepadPageNavigator.Layer layer = _gamepadNavigator.AddOverlay(() => PendingTasksGrid.IsVisible);
            layer.AddButton(PendingTasksOkButton);
            layer.AddButton(PendingTasksCancelButton);
            layer.HorizontalMoves = true;
            layer.Back = GamepadPopupBack;

            layer = _gamepadNavigator.AddOverlay(() => AchievementGrid.IsVisible);
            layer.AddButton(AchievementOkButton);
            layer.ScrollView = AchievementScrollView;
            layer.ScrollsContent = true;
            layer.Back = GamepadPopupBack;

            layer = _gamepadNavigator.AddOverlay(() => TierGrid.IsVisible);
            layer.AddButton(TierOkButton);
            layer.Back = GamepadPopupBack;

            layer = _gamepadNavigator.AddOverlay(() => EventGrid.IsVisible);
            layer.AddButton(EventOkButton);
            layer.AddButton(EventCancelButton);
            layer.HorizontalMoves = true;
            layer.Back = GamepadPopupBack;

            layer = _gamepadNavigator.AddOverlay(() => AlertGrid.IsVisible);
            layer.AddButton(AlertOkButton);
            layer.AddButton(AlertOkButton2);
            layer.AddButton(AlertExitButton);
            layer.HorizontalMoves = true;
            layer.Back = GamepadPopupBack;

            layer = _gamepadNavigator.AddOverlay(() => PopupGrid.IsVisible);
            layer.AddCheckBox(PopupNoAgainCheckBox, PopupCheckBoxLayout);
            layer.AddButton(PopupOkButton);
            layer.AddButton(PopupViewButton);
            layer.AddButton(PopupOkButton2);
            layer.SetInitialFocus(PopupOkButton, PopupOkButton2);
            layer.HorizontalMoves = true;
            layer.Back = GamepadPopupBack;

            main.FocusInitial();
        }

        private View _gamepadShownFocus;

        /* The text of the mode switch showing the gamepad focus; empty for anything else. The row is reserved
           from when a controller can be used, so that the switches stay put as the text changes. */
        private void UpdateModeDescription()
        {
            if (!modeDescriptionGrid.IsVisible && GHGamepadService.IsAvailable)
                modeDescriptionGrid.IsVisible = true;

            View view = _gamepadShownFocus;
            string text = "";
            if (view != null && GHGamepadPageNavigator.IsViewAvailable(view))
            {
                if (view == classicModeSwitch)
                    text = ClassicModeDescription;
                else if (view == casualModeSwitch)
                    text = CasualModeDescription;
                else if (view == wizardModeSwitch)
                    text = WizardModeDescription;
            }
            modeDescriptionBackground.IsVisible = text.Length > 0;
            if (text.Length == 0 || text == modeDescriptionLabel.Text)
                return;
            modeDescriptionLabel.TextColor = view == wizardModeSwitch ? GHColors.LightBlue : GHColors.White;
            modeDescriptionLabel.Text = text;
            modeDescriptionLabel.SizeToText(ModeDescriptionMaxTextWidth * AppliedScreenScale);
        }

        /* Escape through the special-key handler, which posts the asynchronous closes */
        private bool GamepadPopupBack()
        {
            return HandleSpecialKeyPress(GHSpecialKey.Escape, false, false, false);
        }

        private bool _gamepadShortcutArmed;
        private int _gamepadShortcutPressId;

        /* X Play Game, Y About, Menu Settings, View Vault: the keyboard shortcuts' keys */
        private static int GetGamepadShortcutKey(GHGamepadButton button)
        {
            switch (button)
            {
            case GHGamepadButton.X:
                return 'p';
            case GHGamepadButton.Y:
                return 'a';
            case GHGamepadButton.Menu:
                return 's';
            case GHGamepadButton.View:
                return 'v';
            default:
                return 0;
            }
        }

        private bool IsGamepadOverlayShown()
        {
            return WaitLayout.IsVisible || PendingTasksGrid.IsVisible || AchievementGrid.IsVisible || TierGrid.IsVisible
                || EventGrid.IsVisible || AlertGrid.IsVisible || PopupGrid.IsVisible;
        }

        /* The shortcut buttons act on the main layer through HandleKeyPress, which checks that the button is
           available, on a short press that did not only reveal the focus; everything else goes to the navigator */
        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            int key = GetGamepadShortcutKey(e.Button);
            if (key == 0 || IsGamepadOverlayShown())
                return _gamepadNavigator.HandleButton(e);

            if (e.Kind == GHGamepadButtonEventKind.Pressed)
            {
                _gamepadShortcutArmed = !e.RevealsUi;
                _gamepadShortcutPressId = e.PressId;
                if (e.RevealsUi)
                    return _gamepadNavigator.HandleButton(e);
            }
            else if (e.Kind == GHGamepadButtonEventKind.Released)
            {
                if (e.IsCancelled && e.PressId == _gamepadShortcutPressId)
                    _gamepadShortcutArmed = false;
            }
            else if (e.Kind == GHGamepadButtonEventKind.ShortPressed)
            {
                if (_gamepadShortcutArmed && e.PressId == _gamepadShortcutPressId)
                {
                    _gamepadShortcutArmed = false;
                    HandleKeyPress(key, false, false);
                }
            }
            return true;
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadNavigator.UpdateSticks(sticks, dtSeconds);
        }

        private async void EventOkButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                await EventOkButton_ClickedAsync(sender, e);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async Task EventOkButton_ClickedAsync(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            EventButtonGrid.IsEnabled = false;
            EventGrid.IsVisible = false;
            switch (_eventStyle)
            {
                case 1:
                    await GHApp.OpenBrowser(this, "Give Us a Star on GitHub", new Uri(GHConstants.GnollHackGitHubStarPage), ForceBrowserOptions.SystemBrowser);
                    break;
#if GNH_AVALONIA && LINUX
                case 2:
                    if (!GnollHackM.GHAvaloniaDesktopEntry.Install())
                        DisplayAlertGrid("Application Menu", "GnollHack could not add the application menu entry. The game log has the details.", "OK", GHColors.Orange);
                    break;
#endif
                default:
                    break;
            }
        }

        private void EventCancelButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            EventButtonGrid.IsEnabled = false;
            EventGrid.IsVisible = false;
        }

        private int _eventStyle = 0;

        private void DisplayEventGrid(string title, string text, string ok, string cancel, int eventStyle)
        {
            EventTitleLabel.Text = title;
            EventLabel.Text = text;
            EventOkButton.Text = ok;
            EventCancelButton.Text = cancel;
            _eventStyle = eventStyle;
            switch (eventStyle)
            {
                case 1:
                    EventTitleLabel.TextColor = GHColors.TitleGoldColor;
                    EventOkButton.TextColor = GHColors.Yellow;
                    break;
                case 2:
                    EventTitleLabel.TextColor = GHColors.TitleGoldColor;
                    EventOkButton.TextColor = GHColors.White;
                    break;
                default:
                    EventTitleLabel.TextColor = GHColors.White;
                    EventOkButton.TextColor = GHColors.White;
                    break;
            }

            EventButtonGrid.IsEnabled = true;
            EventGrid.IsVisible = true;
        }

        //private void CalculateAndSetAchievementScrollViewHeight(double totalHeight, int newAchievementsGained, int newAchievementsUnlocked)
        //{
        //    double spaceAvailable = totalHeight
        //            - AchievementFrameCenterGrid.Padding.Top - AchievementFrameCenterGrid.Padding.Bottom - AchievementFrameCenterGrid.Margin.Top - AchievementFrameCenterGrid.Margin.Bottom
        //            - AchievementFrame.Padding.Top - AchievementFrame.Padding.Bottom - AchievementFrame.Margin.Top - AchievementFrame.Margin.Bottom
        //            - AchievementMainLayout.Padding.Top - AchievementMainLayout.Padding.Bottom - AchievementMainLayout.Margin.Top - AchievementMainLayout.Margin.Bottom
        //            - 24 /* Title */
        //            - (newAchievementsUnlocked > 0 ? 18 + 3 + 14 * 2 : 0) /* Subtitle */
        //            - 55 - 10 /* Button */
        //            ;
        //    double spaceNeeded = newAchievementsGained * 90;
        //    double spaceRequested = Math.Min(450, Math.Max(90, Math.Min(spaceAvailable, spaceNeeded)));
        //    AchievementScrollView.HeightRequest = spaceRequested;
        //}

        private int CompareAchievements(int a, int b)
        {
            Achievement achA = (a < 0 || a >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                ? null
                : GHApp.AchievementDefinitions[a];

            Achievement achB = (b < 0 || b >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                ? null
                : GHApp.AchievementDefinitions[b];

            if (achA == null || achB == null)
                return (achA == null ? 0 : 1) - (achB == null ? 0 : 1);

            return string.Compare(achA.SortName, achB.SortName);
        }

        /* Returns true when the notice was shown, so callers can suppress other prompts */
        public bool DisplaySaveFailedOnBackgroundInfo()
        {
            if (!GHApp.InformAboutSaveFailedOnBackground)
                return false;

            GHApp.InformAboutSaveFailedOnBackground = false;
            try
            {
                Preferences.Set("SaveFailedOnBackground", false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            DisplayAlertGrid("Save Error", "A background save could not complete because a game data file was missing. It may have been removed by the operating system or by another program. Your most recent checkpoint or backup save should still be available.", "OK", GHColors.Orange);
            return true;
        }

        public bool DisplayAchievementsGained()
        {
            bool didShowGrid = false;
            List<int> achievementsGained = GHApp.GetAchievementsGained();
            int newAchievementsGained = achievementsGained?.Count ?? 0;
            if (newAchievementsGained > 0)
            {
                if (newAchievementsGained > 1)
                    AchievementTitleLabel.Text = newAchievementsGained + " Achievement" + (newAchievementsGained == 1 ? "" : "s") + " Gained";
                else
                    AchievementTitleLabel.Text = "Achievement Gained";

                //AchievementTitleLabel.TextColor = GHColors.TitleGoldColor;

                List<int> achievementsUnlocked = GHApp.GetAchievementsUnlocked(achievementsGained);
                int newAchievementsUnlocked = achievementsUnlocked?.Count ?? 0;
                if (newAchievementsUnlocked > 0)
                {
                    StringBuilder builder = new StringBuilder();
                    builder.Append(newAchievementsGained == 1 ? "This has" : "These have");
                    builder.Append(" unlocked ");
                    builder.Append(newAchievementsUnlocked == 1 ? "a" : newAchievementsUnlocked.ToString());
                    builder.Append(" new achievement");
                    builder.Append(newAchievementsUnlocked == 1 ? "" : "s");
                    builder.Append("!");

                    AchievementUnlockLabel.Text = builder.ToString();
                    AchievementUnlockLabel.TextColor = GHColors.White;
                    AchievementUnlockLabel.IsVisible = true;

                    achievementsUnlocked.Sort(CompareAchievements);
                    builder.Clear();
                    for (int i = 0; i < newAchievementsUnlocked; i++)
                    {
                        Achievement unlocked = GHApp.AchievementDefinitions[achievementsUnlocked[i]];
                        builder.Append(unlocked?.Name ?? "(null, id=" + achievementsUnlocked[i] +")");
                        if (i < newAchievementsUnlocked - 2)
                        {
                            if (i == 9)
                            {
                                /* Show maximum of 10 unlocked achievements */
                                builder.Append("...");
                                break;
                            }
                            builder.Append(", ");
                        }
                        else if (i == newAchievementsUnlocked - 2)
                            builder.Append(newAchievementsUnlocked == 2 ? " and " : ", and ");
                    }

                    AchievementUnlockDetailLabel.Text = builder.ToString();
                    AchievementUnlockDetailLabel.TextColor = GHColors.LighterGray;
                    AchievementUnlockDetailLabel.IsVisible = true;
                }
                else
                {
                    AchievementUnlockLabel.IsVisible = false;
                    AchievementUnlockDetailLabel.IsVisible = false;
                }

                //CalculateAndSetAchievementScrollViewHeight(RootGrid.Height, newAchievementsGained, newAchievementsUnlocked);
                achievementsGained.Sort(CompareAchievements);
                AchievementGainedLayout.Children.Clear();

                double scale = AppliedScreenScale;
                foreach (int achievementId in achievementsGained)
                {
                    var achievement = GHApp.AchievementDefinitions[achievementId];
                    RowImageButton rib = new RowImageButton();
                    rib.IgnoreDarkMode = true;
                    rib.ImgSourcePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-gained.png";
                    rib.ImgHighFilterQuality = true;
                    rib.LblText = achievement?.Name ?? "(null, id=" + achievementId + ")";
                    rib.LblTextColor = GHColors.TitleGoldColor; // GHApp.DarkMode ? GHColors.White : GHColors.Black;
                    rib.LblFontSize = 17 * scale;
                    rib.SubLblText = achievement?.Description ?? "(null, id=" + achievementId + ")";
                    rib.SubLblTextColor = GHColors.LightGray;
                    rib.SubLblFontSize = 14 * scale;
                    rib.IsSubLblVisible = true;
                    rib.ImgWidth = 80 * scale;
                    rib.ImgHeight = 80 * scale;
                    rib.GridWidth = 480 * scale;
                    rib.GridHeight = 80 * scale;
#if GNH_MAUI
                    rib.MaximumWidthRequest = 480 * scale;
                    rib.GridMargin = new Microsoft.Maui.Thickness(rib.ImgWidth / 15, 0);
                    rib.MaximumHeightRequest = 80 * scale;
#else
                    rib.WidthRequest = 480 * scale;
                    rib.GridMargin = new Thickness(rib.ImgWidth / 15, 0);
                    rib.HeightRequest = 80 * scale;
#endif
                    AchievementGainedLayout.Children.Add(rib);
                }
                AchievementGrid.IsVisible = true;
                GHApp.ClearAchievementsGained();
                didShowGrid = true;
            }
            return didShowGrid;
        }

        private void AchievementOkButton_Clicked(object sender, EventArgs e)
        {
            AchievementOkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            AchievementGrid.IsVisible = false;
            AchievementOkButton.IsEnabled = true;
            AchievementGainedLayout.Children.Clear();
            CheckNewTier();
        }

        private void AchievementTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            AchievementOkButton_Clicked(sender, e);
        }

        private void CheckNewTier()
        {
            AchievementTier tier = GHApp.GetAchievementTier();
            if (tier != null)
            {
                if (GHApp.IsNewAchievementTierGained())
                {
                    TierNameLabel.Text = tier.Name;
                    if (tier.SubName != null)
                    {
                        TierSubNameLabel.Text = tier.SubName;
                        TierSubNameLabel.IsVisible = true;
                    }
                    else
                    {
                        TierSubNameLabel.Text = "";
                        TierSubNameLabel.IsVisible = false;
                    }
                    ImageLeft.Source = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-page.png";
                    ImageRight.Source = "resource://" + GHApp.AppResourceName + ".Assets.UI.achievement-page.png";
                    TierGrid.IsVisible = true;
                    GHApp.ClearAchievementTierGained();
                }
            }
        }

        private void TierOkButton_Clicked(object sender, EventArgs e)
        {
            TierOkButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            TierGrid.IsVisible = false;
            TierOkButton.IsEnabled = true;
        }

        private void TierTapGestureRecognizer_Tapped(object sender, EventArgs e)
        {
            TierOkButton_Clicked(sender, e);
        }

        private class StartupSaveManifest
        {
            public long CreationDateUtc { get; set; }  // Unix timestamp (seconds since UTC epoch)
        }

        private void CleanTransferDirectories()
        {
            try
            {
                // 1) Clean transfer_temp folder completely, and also any numbered fallback dirs
                //    (transfer_temp2..transfer_temp10) created when the primary dir was locked
                string tempDir = Path.Combine(GHApp.GHPath, GHConstants.TransferTempDirectory);
                for (int i = 0; i <= 10; i++)
                {
                    string candidate = i == 0 ? tempDir : tempDir + i.ToString();
                    if (Directory.Exists(candidate))
                    {
                        try
                        {
                            Directory.Delete(candidate, true);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine("CleanTransferDirectories: could not delete " + candidate + ": " + ex.Message);
                        }
                    }
                }
                Directory.CreateDirectory(tempDir);

                // 2) Query available disk space once and prune both log directories with the same policy.
                //    PlatformService is available here because InitializeServices() was called before us.
                //    Returns -1 if the value cannot be determined; pruning then falls back to the normal
                //    30-day policy without any count cap.
                long freeBytes;
                {
                    ulong? freeBytesRaw = GHApp.PlatformService?.GetDeviceFreeDiskSpaceInBytes();
                    freeBytes = freeBytesRaw.HasValue
                        ? (freeBytesRaw.Value > (ulong)long.MaxValue ? long.MaxValue : (long)freeBytesRaw.Value)
                        : -1L;
                }
                Debug.WriteLine("CleanTransferDirectories: free bytes = " + freeBytes);

                string uploadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferUploadDirectory);
                PruneTransferSessionDirs(uploadDir, freeBytes);

                string downloadDir = Path.Combine(GHApp.GHPath, GHConstants.TransferDownloadDirectory);
                PruneTransferSessionDirs(downloadDir, freeBytes);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("CleanTransferDirectories exception: " + ex.Message);
            }
        }

        private void TryDeleteFrameLog()
        {
            try
            {
                string filepath = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory, "framelog.csv");
                if (File.Exists(filepath))
                    File.Delete(filepath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("TryDeleteFrameLog: " + ex.Message);
            }
        }

        private void TryDeleteMessageExports()
        {
            try
            {
                string dirpath = Path.Combine(GHApp.GHPath, GHConstants.ArchiveDirectory);
                if (!Directory.Exists(dirpath))
                    return;

                /* The file name carries the version number, so match the exports of earlier versions, too */
                foreach (string filepath in Directory.GetFiles(dirpath, "messages-*.txt"))
                {
                    try
                    {
                        File.Delete(filepath);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("TryDeleteMessageExports: " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("TryDeleteMessageExports: " + ex.Message);
            }
        }

        private void TryDeleteOverseerDebugLogs()
        {
            try
            {
                /* OverseerPage writes these to the cache directory under a file name chosen by the Overseer web app */
                string dirpath = FileSystem.CacheDirectory;
                if (string.IsNullOrEmpty(dirpath) || !Directory.Exists(dirpath))
                    return;

                foreach (string filepath in Directory.GetFiles(dirpath, "overseer-debug-log*.txt"))
                {
                    try
                    {
                        File.Delete(filepath);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("TryDeleteOverseerDebugLogs: " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("TryDeleteOverseerDebugLogs: " + ex.Message);
            }
        }

        /// <summary>
        /// Reads the creation timestamp (Unix seconds UTC) of a transfer session directory.
        /// Tries the manifest JSON first; falls back to the file-system creation time.
        /// Returns 0 if neither source can be read.
        /// </summary>
        private static long GetSessionCreationUtc(string sessionDir)
        {
            try
            {
                foreach (string jsonFile in Directory.GetFiles(sessionDir, "*.json"))
                {
                    var manifest = JsonConvert.DeserializeObject<StartupSaveManifest>(
                        File.ReadAllText(jsonFile));
                    if (manifest != null && manifest.CreationDateUtc > 0)
                        return manifest.CreationDateUtc;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GetSessionCreationUtc manifest read failed: " + ex.Message);
            }
            try
            {
                return ((DateTimeOffset)Directory.GetCreationTimeUtc(sessionDir)).ToUnixTimeSeconds();
            }
            catch
            {
                return 0L;
            }
        }

        /// <summary>
        /// Prunes <c>files-*</c> session subdirectories inside <paramref name="parentDir"/>
        /// according to the available free disk space:
        /// <list type="bullet">
        ///   <item><description>
        ///     &lt;= 1 GB (critical) — delete all sessions.
        ///   </description></item>
        ///   <item><description>
        ///     &lt;= 2 GB (high) — keep only the single newest session.
        ///   </description></item>
        ///   <item><description>
        ///     &lt;= 5 GB (medium) — keep the newest session plus up to
        ///     <see cref="GHConstants.TransferLogMaxKeepCount"/> - 1 others that are at most
        ///     <see cref="GHConstants.TransferLogShortRetentionDays"/> days old.
        ///   </description></item>
        ///   <item><description>
        ///     &lt;= 10 GB (low) — keep the newest session plus up to
        ///     <see cref="GHConstants.TransferLogMaxKeepCount"/> - 1 others within the normal
        ///     <see cref="GHConstants.TransferLogRetentionDays"/>-day window.
        ///   </description></item>
        ///   <item><description>
        ///     &gt; 10 GB or unknown (&lt; 0) — keep all sessions within the normal
        ///     <see cref="GHConstants.TransferLogRetentionDays"/>-day window (original behaviour).
        ///   </description></item>
        /// </list>
        /// </summary>
        private void PruneTransferSessionDirs(string parentDir, long freeBytes)
        {
            if (!Directory.Exists(parentDir)) return;

            // Collect all files-* session directories with their timestamps
            var sessions = new List<(string Path, long CreationUtc)>();
            foreach (string sessionDir in Directory.GetDirectories(parentDir))
            {
                if (!Path.GetFileName(sessionDir).StartsWith("files-")) continue;
                sessions.Add((sessionDir, GetSessionCreationUtc(sessionDir)));
            }
            if (sessions.Count == 0) return;

            // Sort newest-first (unknown dates treated as oldest)
            sessions.Sort((a, b) => b.CreationUtc.CompareTo(a.CreationUtc));

            long nowUnix  = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long normalSec = (long)GHConstants.TransferLogRetentionDays * 86400L;
            long shortSec  = (long)GHConstants.TransferLogShortRetentionDays * 86400L;
            int  maxKeep   = GHConstants.TransferLogMaxKeepCount;

            var toKeep = new HashSet<string>(StringComparer.Ordinal);

            if (freeBytes >= 0 && freeBytes <= GHConstants.TransferDiskPressureCriticalBytes)
            {
                // Critical (<= 1 GB): delete everything — toKeep stays empty
            }
            else if (freeBytes >= 0 && freeBytes <= GHConstants.TransferDiskPressureHighBytes)
            {
                // High (<= 2 GB): keep only the single newest session
                toKeep.Add(sessions[0].Path);
            }
            else if (freeBytes >= 0 && freeBytes <= GHConstants.TransferDiskPressureMediumBytes)
            {
                // Medium (<= 5 GB): keep newest + up to (maxKeep - 1) others within 7 days
                toKeep.Add(sessions[0].Path);
                int extras = 0;
                for (int i = 1; i < sessions.Count && extras < maxKeep - 1; i++)
                {
                    long age = sessions[i].CreationUtc > 0 ? nowUnix - sessions[i].CreationUtc : long.MaxValue;
                    if (age <= shortSec)
                    {
                        toKeep.Add(sessions[i].Path);
                        extras++;
                    }
                }
            }
            else if (freeBytes >= 0 && freeBytes <= GHConstants.TransferDiskPressureLowBytes)
            {
                // Low (<= 10 GB): keep newest + up to (maxKeep - 1) others within 30 days
                toKeep.Add(sessions[0].Path);
                int extras = 0;
                for (int i = 1; i < sessions.Count && extras < maxKeep - 1; i++)
                {
                    long age = sessions[i].CreationUtc > 0 ? nowUnix - sessions[i].CreationUtc : long.MaxValue;
                    if (age <= normalSec)
                    {
                        toKeep.Add(sessions[i].Path);
                        extras++;
                    }
                }
            }
            else
            {
                // Normal (> 10 GB or free space unknown): keep all sessions within 30 days.
                // Sessions whose date could not be determined are kept conservatively.
                foreach (var (path, creation) in sessions)
                {
                    if (creation == 0 || nowUnix - creation <= normalSec)
                        toKeep.Add(path);
                }
            }

            // Delete whatever was not selected for retention
            foreach (var (path, _) in sessions)
            {
                if (toKeep.Contains(path)) continue;
                try
                {
                    Directory.Delete(path, true);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("PruneTransferSessionDirs: could not delete " + path + ": " + ex.Message);
                }
            }
        }

        class SecretsFileSizeComparer : IComparer<SecretsFile>
        {
            public SecretsFileSizeComparer()
            {

            }

            public int Compare(SecretsFile x, SecretsFile y)
            {
                if(GHApp.IsDesktop)
                    return (int)(y.length_desktop - x.length_desktop);
                else
                    return (int)(y.length_mobile - x.length_mobile);
            }
        }
    }
}

