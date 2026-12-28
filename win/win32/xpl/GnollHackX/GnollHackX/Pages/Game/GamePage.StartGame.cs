using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;

namespace GnollHackX.Pages.Game
#endif
{
    /* Starting and restarting a game: the StartExistingGame, StartNewGame and StartResetGame entry points,
       StartGame with its initial and final tasks and tile sheet loading, RestartGame, the engine threads with
       their start-failure handling, and hiding the loading screen with the fade from black at the start. */
    public partial class GamePage
    {
        public void StartExistingGame()
        {
            //CurrentGame = GHApp.CurrentGHGame;
            StartGameInitialTasks();
            //bool initAux = MaybeInitAuxCanvases();
            //MaybeFinalizeInitAuxCanvases(initAux);
            StartGameFinalTasks();
            HideLoadingScreen();
        }

        public async Task StartNewGame()
        {
            await StartGame(null, -1);
        }

        public async Task StartResetGame()
        {
            await StartGame(null, -1, true);
        }

        /* Completed when StartGame has finished; written and read on the main thread only */
        private TaskCompletionSource<bool> _startGameCompleted = null;

        /* True on Android while this page runs a game restarted from its save; main thread only */
        private bool _skipsStartCollections = false;

        public async Task StartGame(string replayFileName, int fromTurn, bool useRestart = false)
        {
            TaskCompletionSource<bool> startGameCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _startGameCompleted = startGameCompleted;
            try
            {
                _skipsStartCollections = useRestart && GHApp.IsAndroid;
                ReplayFileName = replayFileName;
                LoadingDetailsLabel.Text = "Starting loading...";
                LoadingProgressBar.Progress = 0.0;

                StartGameInitialTasks();
                bool initAuxCanvases = await MaybeInitAuxCanvases();

                LoadingDetailsLabel.Text = "Initializing GnollHack...";
                await _gnollHackService.InitializeGnollHack();

                var tasks = new List<Task>();

                LoadingDetailsLabel.Text = "Loading Music Bank...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.1, 400, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    GHApp.FmodService.LoadBanks(sound_bank_loading_type.Music);
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                if (!GHApp.StartGameDataSet)
                {
                    LoadingDetailsLabel.Text = "Loading Master Sound Banks...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.30, 400, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp.FmodService.LoadBanks(sound_bank_loading_type.Game);
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    await LoadTileSheetsAsync(tasks);

                    LoadingDetailsLabel.Text = "Loading GnollHack icon...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.600, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._logoBitmap = GHApp.LoadEmbeddedAssetsBitmap("gnollhack-icon-v2-512.png");
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading embedded bitmaps...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.65, 100, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._skillBitmap = GHApp.LoadEmbeddedUIBitmap("skill.png");
                        GHApp._polearmBitmap = GHApp.LoadEmbeddedUIBitmap("polearm.png");
                        GHApp._prevWepBitmap = GHApp.LoadEmbeddedUIBitmap("wield.png");
                        GHApp._prevUnwieldBitmap = GHApp.LoadEmbeddedUIBitmap("unwield.png");
                        GHApp._monsterBitmap = GHApp.LoadEmbeddedUIBitmap("monster.png");
                        GHApp._effectsBitmap = GHApp.LoadEmbeddedUIBitmap("effects.png");

                        GHApp.InitializeArrowButtons();
                        GHApp.InitializeUIBitmaps();
                        GHApp.InitializeMoreCommandButtons(UseSimpleCmdLayout);

                        GHApp.UnexploredGlyph = _gnollHackService.GetUnexploredGlyph();
                        GHApp.NoGlyph = _gnollHackService.GetNoGlyph();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading tile offset data...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.675, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        int animoff, enloff, reoff, general_tile_off, hit_tile_off, ui_tile_off, spell_tile_off, skill_tile_off, command_tile_off, buff_tile_off, cursor_off;
                        _gnollHackService.GetOffs(out animoff, out enloff, out reoff, out general_tile_off, out hit_tile_off, out ui_tile_off, out spell_tile_off, out skill_tile_off, out command_tile_off, out buff_tile_off,
                            out cursor_off);
                        GHApp.AnimationOff = animoff;
                        GHApp.EnlargementOff = enloff;
                        GHApp.ReplacementOff = reoff;
                        GHApp.GeneralTileOff = general_tile_off;
                        GHApp.HitTileOff = hit_tile_off;
                        GHApp.UITileOff = ui_tile_off;
                        GHApp.SpellTileOff = spell_tile_off;
                        GHApp.SkillTileOff = skill_tile_off;
                        GHApp.CommandTileOff = command_tile_off;
                        GHApp.BuffTileOff = buff_tile_off;
                        GHApp.CursorOff = cursor_off;
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading animations...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.700, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._animationDefs = _gnollHackService.GetAnimationArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading enlargements...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.725, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._enlargementDefs = _gnollHackService.GetEnlargementArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading replacements...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.75, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._replacementDefs = _gnollHackService.GetReplacementArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    LoadingDetailsLabel.Text = "Loading autodraws...";
                    tasks.Add(LoadingProgressBar.ProgressTo(0.775, 50, Easing.Linear));
                    tasks.Add(Task.Run(() =>
                    {
                        GHApp._autodraws = _gnollHackService.GetAutoDrawArray();
                    }));
                    await Task.WhenAll(tasks);
                    tasks.Clear();

                    GHApp.StartGameDataSet = true;
                }
                else if (!GHApp.AreTileSheetsLoaded)
                {
                    await LoadTileSheetsAsync(tasks);
                }

                LoadingDetailsLabel.Text = "Loading extended commands...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.90, 100, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    ExtendedCommands = _gnollHackService.GetExtendedCommands();
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                LoadingDetailsLabel.Text = "Loading manuals...";
                tasks.Add(LoadingProgressBar.ProgressTo(0.95, 50, Easing.Linear));
                tasks.Add(Task.Run(() =>
                {
                    GHApp.CalculateFoundManuals();
                }));
                await Task.WhenAll(tasks);
                tasks.Clear();

                LoadingDetailsLabel.Text = "Cleaning up memory...";
                /* Not on Android after a restart: see RestartGame */
                if (!_skipsStartCollections)
                    AppUtils.CollectGarbage();
                await LoadingProgressBar.ProgressTo(0.98, 40, Easing.Linear);

                if (PlayingReplay)
                {
                    //MainGrid.IsEnabled = false;
                    lWornItemsButton.IsEnabled = false;
                    lAbilitiesButton.IsEnabled = false;
                    //lRowWornItemsButton.IsEnabled = false;
                    //lRowAbilitiesButton.IsEnabled = false;
                    //ContextLayout.IsEnabled = false;

                    GameMenuButton.IsEnabled = false;
                    ESCButton.IsEnabled = false;
                    LookModeButton.IsEnabled = false;
                    ToggleTravelModeButton.IsEnabled = false;
                    ToggleAutoDigButton.IsEnabled = false;
                    ToggleIgnoreModeButton.IsEnabled = false;
                    //ButtonRowStack.IsEnabled = false;

                    GameMenuButton.Opacity = 0.5;
                    ESCButton.Opacity = 0.5;
                    LookModeButton.Opacity = 0.5;
                    ToggleTravelModeButton.Opacity = 0.5;

                    //SimpleGameMenuButton.IsEnabled = false;
                    //SimpleESCButton.IsEnabled = false;
                    //SimpleLookModeButton.IsEnabled = false;
                    //SimpleButtonRowStack.IsEnabled = false;

                    //SimpleGameMenuButton.Opacity = 0.5;
                    //SimpleESCButton.Opacity = 0.5;
                    //SimpleLookModeButton.Opacity = 0.5;

                    //MenuGrid.IsEnabled = false;
                    //TextGrid.IsEnabled = false;
                    //GetLineGrid.IsEnabled = false;
                    //YnGrid.IsEnabled = false;
                    //PopupGrid.IsEnabled = false;
                    //MoreCommandsGrid.IsEnabled = false;
                    //TipView.IsEnabled = false;
                    MenuCanvas.IsEnabled = false;
                    TextCanvas.IsEnabled = false;
                    CommandCanvas.IsEnabled = false;
                    TipView.IsEnabled = false;
                    GetLineEntryText.IsReadOnly = true;
                    ReplayRealTimeLabel.Text = "";
                    ReplayHeaderLabel.Text = "";
                    GHApp.ResetReplay();
                    GHApp.GoToTurn = fromTurn;
                    UpdateReplaySpeedButtons();
                    UpdateReplayPauseButton();
                    ReplayGrid.IsVisible = true;
                    DeviceDisplay.KeepScreenOn = true;
                }

                MaybeFinalizeInitAuxCanvases(initAuxCanvases);

                GHApp.FmodService?.StopAllUISounds();
                Thread t;
                if (PlayingReplay)
                    t = new Thread(new ThreadStart(GNHThreadProcForReplay));
                else if (useRestart)
                    t = new Thread(new ThreadStart(GNHThreadProcForRestart));
                else
                    t = new Thread(new ThreadStart(GNHThreadProc));
                GHApp.GnhThread = t;
                t.Start();

                LoadingDetailsLabel.Text = "Finishing up...";
                await LoadingProgressBar.ProgressTo(0.99, 40, Easing.Linear);

                StartGameFinalTasks();

                await LoadingProgressBar.ProgressTo(1.0, 20, Easing.Linear);
                LoadingDetailsLabel.Text = "Done loading.";
                SetupKeyListening();
                GHApp.DebugCheckCurrentFileDescriptor("StartGameFinished");
                GHApp.MaybeWriteGHLog("StartGame finished successfully.", true, "Start Information");
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("StartGame: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                await AppUtils.DisplayMessageBox(this, "Error", "Error occurred when setting up the game: " + ex.Message, "OK");
            }
            finally
            {
                startGameCompleted.TrySetResult(true);
            }
        }

        private void StartGameInitialTasks()
        {
            GHApp.GameStarted = true;
            MainCanvasView.Focus();

            MainCanvasView._gamePage = this;
            CommandCanvas._gamePage = this;
            MenuCanvas._gamePage = this;
            TextCanvas._gamePage = this;

            MainCanvasView._parentGrid = MainGrid;
            CommandCanvas._parentGrid = MoreCommandsGrid;
            MenuCanvas._parentGrid = MenuGrid;
            TextCanvas._parentGrid = TextGrid;
        }

        private async Task<bool> MaybeInitAuxCanvases()
        {
            bool initAuxCanvases = GHApp.IsAndroid && GHApp.UseGPU && !GHApp.DisableAuxGPU;
            if (initAuxCanvases)
            {
                MenuGrid.IsVisible = true;
                TextGrid.IsVisible = true;
                MoreCommandsGrid.IsVisible = true;
                LoadingDetailsLabel.Text = "Initializing canvases...";
                await Task.Delay(50);
                MenuCanvas.InvalidateSurface();
                await Task.Delay(50);
                TextCanvas.InvalidateSurface();
                await Task.Delay(50);
                CommandCanvas.InvalidateSurface();
            }
            return initAuxCanvases;
        }

        private void MaybeFinalizeInitAuxCanvases(bool initAuxCanvases)
        {
            if (initAuxCanvases)
            {
                MenuGrid.IsVisible = false;
                TextGrid.IsVisible = false;
                MoreCommandsGrid.IsVisible = false;
            }
        }

        private void StartGameFinalTasks()
        {
            _stopWatch.Start();

            IsGameOn = true;
            IsMainCanvasOn = true;
            MainGrid.IsVisible = true;
            MainCanvasView.InvalidateSurface();

            /* Polling timer */
#if GNH_MAUI
                _pollingTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                _pollingTimer.Interval = TimeSpan.FromSeconds(1.0 / GHConstants.PollingFrequency);
                _pollingTimer.IsRepeating = true;
                _pollingTimer.Tick += (s, e) => { DoPolling(); if (!IsGameOn) _pollingTimer?.Stop(); };
                _pollingTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(1.0 / GHConstants.PollingFrequency), () =>
            {
                DoPolling();
                return IsGameOn;
            });
#endif
            /* Cursor and FPS update timer */
#if GNH_MAUI
                _updateTimer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                _updateTimer.Interval = TimeSpan.FromSeconds(0.5);
                _updateTimer.IsRepeating = true;
                _updateTimer.Tick += (s, e) => { DoUpdateTimer(); if (!IsGameOn) _updateTimer?.Stop(); };
                _updateTimer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(0.5), () =>
            {
                DoUpdateTimer();
                return IsGameOn;
            });
#endif
            GHApp.MarkGameLoaded();
        }

        private async Task LoadTileSheetsAsync(List<Task> tasks)
        {
            GHApp.ReportAddressSpace("before tile sheets");
            Task<SKImage> tileSetTask;
            LoadingDetailsLabel.Text = "Loading Tile Sheet 1/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.45, 400, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[0] = tileSetTask.Result;
            tasks.Clear();

            LoadingDetailsLabel.Text = "Loading Tile Sheet 2/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.55, 200, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits-2.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[1] = tileSetTask.Result;
            tasks.Clear();

            LoadingDetailsLabel.Text = "Loading Tile Sheet 3/3...";
            tasks.Add(LoadingProgressBar.ProgressTo(0.575, 200, Easing.Linear));
            tileSetTask = GHApp.LoadTilesetAsync("gnollhack_64x96_transparent_32bits-3.ghpng");
            tasks.Add(tileSetTask);
            await Task.WhenAll(tasks);
            GHApp._tileMap[2] = tileSetTask.Result;
            tasks.Clear();
        }

        public async Task RestartGameAfterPageDestruction()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                GHApp.FmodService?.StopAllGameSounds((uint)StopSoundFlags.All, 0);
                GHApp.FmodService?.ResetGameState();
                //GHApp.GnollHackService?.SetExitHack((int)exit_hack_types.EXITHACK_RECOVER_NEW);
                GHApp.CurrentGHGame = null;
                await GHApp.PushModalPageAsync(this);
                _mainPage?.HideCarouselIfCovered(true);
                await StartResetGame();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        public async Task RestartGame()
        {
            GHApp.GameEngineRestartPending = true;
            try
            {
                Thread gnhThread = GHApp.GnhThread;
                if (gnhThread != null)
                {
                    /* Game thread may have outstanding things to do, but wait for up to 1 second to let them finish */
                    for (int i = 0; i < 20 && gnhThread.IsAlive; i++)
                    {
                        await Task.Delay(50);
                    }
                }
                //CurrentGame = null;
                GHApp.CurrentGHGame = null;
                GHApp.GnhThread = null;

                /* Not on Android: after a restart, a forced collection on the UI thread runs a GC-bridge round
                   over the old game's peers (KI-RUNTIME-0002) */
                if (GHApp.IsAndroid)
                    _skipsStartCollections = true;
                else
                    AppUtils.CollectGarbage();
                await Task.Delay(50);

                Thread t = new Thread(new ThreadStart(GNHThreadProcForRestart));
                GHApp.GnhThread = t;
                t.Start();
            }
            finally
            {
                GHApp.GameEngineRestartPending = false;
            }
        }

        public void HideLoadingScreen()
        {
            GHApp.ReportGameStartMemory();
            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameStart);
            DelayedLoadingScreenHide();
            DelayedFadeFromBlackAtStart();
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            StartMainCanvasAnimation();
        }

        public void DelayedLoadingScreenHide()
        {
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoHideLoadingScreen(); };
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoHideLoadingScreen();
                return false;
            });
#endif
        }

        private int _delayedFadeFromBlackAtStartOn = 0;
        public bool DelayedFadeFromBlackAtStartOn { get { return Interlocked.CompareExchange(ref _delayedFadeFromBlackAtStartOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedFadeFromBlackAtStartOn, value ? 1 : 0); } }
        public void DelayedFadeFromBlackAtStart()
        {
            DelayedFadeFromBlackAtStartOn = true;
#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs() + GHConstants.FadeFromBlackAtStartExtraDelaySecs);
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoFadeFromBlackAtStart(); };
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs() + GHConstants.FadeFromBlackAtStartExtraDelaySecs), () =>
            {
                DoFadeFromBlackAtStart();
                return false;
            });
#endif
        }

        private void DoHideLoadingScreen()
        {
            /* Callers are a dispatcher timer tick and the UI thread */
            LoadingGrid.IsVisible = false;
        }
        private void DoFadeFromBlackAtStart()
        {
            /* Not on Android after a restart: see RestartGame */
            if (_skipsStartCollections)
                GHApp.MaybeWriteGHLog("CollectGarbageAtStart skipped after a restart", true, GHConstants.SentryGnollHackGeneralCategoryName, true);
            else
                AppUtils.CollectGarbageAtStart();
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    { 
                        /* Before taking the waiting menu, so that a menu arriving during the fade is shown at once */
                        DelayedFadeFromBlackAtStartOn = false;
                        if (Interlocked.CompareExchange(ref _delayedMenuShow, 0, 1) == 1) // If was originally 1, set to 0
                        {
                            //_delayedMenuShow = false;
                            await DoShowMenuCanvas(DelayedMenuShowDoTextHide);
                        }
                        await FadeFromBlackAtStart(GHConstants.FadeFromBlackDurationAtStart);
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

        /* Called on the engine thread when the engine never started. Waits for StartGame, which may still be
           starting the timers, then shows why and returns to the main menu. */
        private void HandleEngineStartFailure(GHGame game, int startResult)
        {
            bool pathNotRepresentable = startResult == GHConstants.RunGnollHackErrorPathNotRepresentable;
            string kind = pathNotRepresentable ? "path-not-representable" : "data-directory";
            string dataPath = _gnollHackService.GetGnollHackPath();
            GHApp.MaybeWriteGHLog("Engine start failed: " + kind, true, GHConstants.SentryGnollHackGeneralCategoryName);
#if SENTRY
            string codePage = "n/a";
            string systemCodePage = "n/a";
            string pathIsAscii = "n/a";
#if WINDOWS || WINDOWS_AVALONIA
            codePage = GHWindowsCodePage.AnsiCodePage.ToString(CultureInfo.InvariantCulture);
            systemCodePage = GHWindowsCodePage.SystemAnsiCodePage.ToString(CultureInfo.InvariantCulture);
            pathIsAscii = GHWindowsCodePage.IsAscii(dataPath) ? "true" : "false";
#endif
            /* The path itself is never sent: it contains the user name */
            SentrySdk.CaptureMessage("Engine start failed: " + kind, scope =>
            {
                scope.SetTag("engine_start_failure", kind);
                scope.SetTag("ansi_code_page", codePage);
                scope.SetTag("system_code_page", systemCodePage);
                scope.SetTag("data_path_ascii", pathIsAscii);
            }, SentryLevel.Error);
#endif
            string message;
            if (pathNotRepresentable)
            {
                string utf8Setting = "open Region in Control Panel, go to the Administrative tab, press \"Change system " +
                    "locale...\", tick \"Beta: Use Unicode UTF-8 for worldwide language support\", and restart the computer.";
                bool olderThan1903 = System.Environment.OSVersion.Version.Build < 18362;
                message = "GnollHack cannot start the game, because the path of its data folder contains characters " +
                    "that Windows cannot pass to the game engine with the current system locale.\n\n" +
                    (olderThan1903
                        ? "Update Windows to version 1903 or later, or " + utf8Setting
                        : "To fix this, " + utf8Setting) +
                    "\n\nData folder: " + dataPath;
            }
            else
            {
                message = "GnollHack could not open its data folder, so the game cannot start. Restart GnollHack and " +
                    "try again.\n\nData folder: " + dataPath;
            }
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    Task startGameTask = _startGameCompleted != null ? _startGameCompleted.Task : null;
                    if (startGameTask != null)
                        await startGameTask;
                    try
                    {
                        await AppUtils.DisplayMessageBox(this, "Cannot Start Game", message, "OK");
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                    game.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.ReturnToMainMenu));
                    DoPolling();
                }
                catch (Exception ex)
                {
                    GHApp.ReportCaughtException(ex);
                }
            });
        }

        protected void GNHThreadProc()
        {
            try
            {
                GHApp.GamePageDestroyedWithGameOn = false;
                GHApp.ClearReplayRestartHandover();
                GHGame curGame = new GHGame(RunGnollHackFlags.None);
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                int startResult = _gnollHackService.StartGnollHack(curGame);
                if (startResult < 0)
                    HandleEngineStartFailure(curGame, startResult);
                else
                    GHApp.MaybeWriteGHLog("Engine thread returned: " + startResult, true, GHConstants.SentryGnollHackGeneralCategoryName, true);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProc crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        IsGameOn = false;
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Game engine thread crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        protected void GNHThreadProcForRestart()
        {
            try
            {
                GHApp.GamePageDestroyedWithGameOn = false;
                GHGame curGame = new GHGame(RunGnollHackFlags.ForceLastPlayerName);
                curGame.AdoptReplayRestartHandover(GHApp.TakeReplayRestartHandover());
                GHApp.CurrentGHGame = curGame;
                curGame.UseAscii = (GraphicsStyle == GHGraphicsStyle.ASCII);
                int startResult = _gnollHackService.StartGnollHack(curGame);
                if (startResult < 0)
                    HandleEngineStartFailure(curGame, startResult);
                else
                    GHApp.MaybeWriteGHLog("Engine thread returned: " + startResult, true, GHConstants.SentryGnollHackGeneralCategoryName, true);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("GNHThreadProcForRestart crashed: " + ex.Message);
#if SENTRY
                SentrySdk.CaptureException(ex);
#endif
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        IsGameOn = false;
                        await AppUtils.DisplayMessageBox(this, "Fatal Error",
                            "Game engine thread crashed: " + ex.Message, "OK");
                    }
                    catch (Exception displayEx)
                    {
                        GHApp.ReportCaughtException(displayEx);
                    }
                });
            }
        }

        public void StartAtBlack()
        {
            FadeFrameAtStart.Opacity = 1.0;
            FadeFrameAtStart.IsVisible = true;
        }

        public async Task FadeFromBlackAtStart(uint milliseconds)
        {
            FadeFrameAtStart.Opacity = 1.0;
#if GNH_MAUI
            await FadeFrameAtStart.FadeToAsync(0.0, milliseconds);
#else
            await FadeFrameAtStart.FadeTo(0.0, milliseconds);
#endif
            FadeFrameAtStart.IsVisible = false;
        }
    }
}
