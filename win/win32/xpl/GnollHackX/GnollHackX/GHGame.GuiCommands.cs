using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Newtonsoft.Json;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
using Xamarin.Essentials;
#endif
#if SENTRY
using Sentry.Protocol;
#endif

namespace GnollHackX
{
    /* GUI commands: ClientCallback_IssueGuiCommand, which carries out the engine's gui_command_types commands,
       the state only those commands use, and the native callback warm-up flag with its measurement. */
    public sealed partial class GHGame
    {
        private bool _travelModeRestorePending = false; /* Engine thread only; getpos has disabled travel mode and not yet restored it */
        private bool _savedZoomMiniMode = false;

        /* Set on the game thread between the native callback warm-up's start and end commands; the guarded callbacks return at once while it is set */
        private bool _isWarmingUpCallbacks = false;
#if GNH_MAUI
        private long _warmUpJitTicksAtStart = 0;
        private long _warmUpJitMethodsAtStart = 0;
#endif

        public void ClientCallback_IssueGuiCommand(int cmd_id, int cmd_param, int cmd_param2, string cmd_str)
        {
            if (cmd_id != (int)gui_command_types.GUI_CMD_LOAD_GLYPHS
                && cmd_id != (int)gui_command_types.GUI_CMD_CALLBACK_WARM_UP_START
                && cmd_id != (int)gui_command_types.GUI_CMD_CALLBACK_WARM_UP_END
                && cmd_id != (int)gui_command_types.GUI_CMD_REPORT_NEIGHBOR
                && cmd_id != (int)gui_command_types.GUI_CMD_REPORT_INTERRUPTION)
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.IssueGuiCommand, cmd_id, cmd_param, cmd_param2, cmd_str);
                }
            }

            string status_str = "";
            switch (cmd_id)
            {
                case (int)gui_command_types.GUI_CMD_LOAD_GLYPHS:
                    if(!PlayingReplay)
                    {
                        /* Reinitialize  glyph2tile after object shuffling */
                        IntPtr gl2ti_ptr;
                        int gl2ti_size;
                        IntPtr gltifl_ptr;
                        int gltifl_size;

                        GHApp.GnollHackService.GetGlyphArrays(out gl2ti_ptr, out gl2ti_size, out gltifl_ptr, out gltifl_size);
                        lock (GHApp.Glyph2TileLock)
                        {
                            if (gl2ti_ptr != IntPtr.Zero && gl2ti_size > 0)
                            {
                                if (GHApp.Glyph2Tile == null || gl2ti_size != GHApp.Glyph2Tile.Length)
                                    GHApp.Glyph2Tile = new int[gl2ti_size];
                                Marshal.Copy(gl2ti_ptr, GHApp.Glyph2Tile, 0, gl2ti_size);
                            }
                            if (gltifl_ptr != IntPtr.Zero && gltifl_size > 0)
                            {
                                if (GHApp.GlyphTileFlags == null || gltifl_size != GHApp.GlyphTileFlags.Length)
                                    GHApp.GlyphTileFlags = new byte[gltifl_size];
                                Marshal.Copy(gltifl_ptr, GHApp.GlyphTileFlags, 0, gltifl_size);
                            }
                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.IssueGuiCommand, cmd_id, GHApp.Glyph2Tile, GHApp.GlyphTileFlags);
                            }
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_FADE_TO_BLACK:
                    if (PlayingReplay && GHApp.IsReplaySearching)
                        return;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.FadeToBlack, GHConstants.FadeToBlackDuration));
                    Thread.Sleep(GHConstants.FadeToBlackDelay);
                    break;
                case (int)gui_command_types.GUI_CMD_FADE_FROM_BLACK_SLOWLY_NONBLOCKING:
                    if (PlayingReplay && GHApp.IsReplaySearching)
                        return;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.FadeFromBlack, GHConstants.FadeFromBlackDurationAtStart + (int)(GHConstants.FadeFromBlackAtStartExtraDelaySecs * 1000)));
                    break;
                case (int)gui_command_types.GUI_CMD_SET_TO_BLACK:
                    if (PlayingReplay && GHApp.IsReplaySearching)
                        return;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.SetToBlack));
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_TEXT_CACHES:
                    {
                        if (PlayingReplay && GHApp.IsReplaySearching)
                            return;
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null)
                        {
                            BlobCacheCleared = false;
                            gamePage.ForceClearTextCaches = true;
                            for (int i = 0; i < 8; i++)
                            {
                                Thread.Sleep(GHConstants.PollingInterval);
                                if (Interlocked.CompareExchange(ref _blobCacheCleared, 0, 1) == 1)
                                    break;
                            }
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_COLLECT_GARBAGE:
                    if (PlayingReplay && GHApp.IsReplaySearching)
                        return;
                    switch (cmd_param)
                    {
                        case 0:
                            GHApp.IsCriticalClearCachesAndMemoryOk = true;
                            GHApp.IsCompleteClearCachesAndMemoryOk = true;
                            if (!(PlayingReplay && GHApp.SkipsEngineReplayCollections))
                                AppUtils.CollectGarbage(); /* Collect all, may take a lot of time */
                            GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.LevelChange);
                            break;
                        case 1:
                            //GC.Collect(cmd_param2); /* Collect only from 0 up to the specified generation, 0 = only nursery */
                            if (!(PlayingReplay && GHApp.SkipsEngineReplayCollections))
                                AppUtils.CollectNursery();
                            break;
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_FADE_FROM_BLACK:
                    if (PlayingReplay && GHApp.IsReplaySearching)
                        return;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.FadeFromBlack, GHConstants.FadeFromBlackDuration));
                    break;
                case (int)gui_command_types.GUI_CMD_FORCE_ASCII:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null)
                            gamePage.ForceAscii = true;
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_UNFORCE_ASCII:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null)
                            gamePage.ForceAscii = false;
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_MUTE_SOUNDS:
                    GHApp.GameMuteMode = true;
                    break;
                case (int)gui_command_types.GUI_CMD_UNMUTE_SOUNDS:
                    GHApp.GameMuteMode = false;
                    break;
                case (int)gui_command_types.GUI_CMD_ACTIVATE_QUIETER_MODE:
                    GHApp.FmodService?.SetQuieterMode(true);
                    break;
                case (int)gui_command_types.GUI_CMD_DEACTIVATE_QUIETER_MODE:
                    GHApp.FmodService?.SetQuieterMode(false);
                    break;
                case (int)gui_command_types.GUI_CMD_LOAD_VIDEOS:
                    break;
                case (int)gui_command_types.GUI_CMD_ENABLE_WIZARD_MODE:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null)
                        {
                            gamePage.EnableWizardMode = true;
                            gamePage.ExtendedCommands = GHApp.GnollHackService.GetExtendedCommands();
                            GHApp.AddSentryBreadcrumb("Wizard Mode Enabled", GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_DISABLE_WIZARD_MODE:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null && gamePage.EnableWizardMode)
                        {
                            gamePage.EnableWizardMode = false;
                            gamePage.ExtendedCommands = GHApp.GnollHackService.GetExtendedCommands();
                            GHApp.AddSentryBreadcrumb("Wizard Mode Disabled", GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_ENABLE_CASUAL_MODE:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null)
                        {
                            gamePage.EnableCasualMode = true;
                            gamePage.ExtendedCommands = GHApp.GnollHackService.GetExtendedCommands();
                            GHApp.AddSentryBreadcrumb("Casual Mode Enabled", GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_DISABLE_CASUAL_MODE:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null && gamePage.EnableCasualMode)
                        {
                            gamePage.EnableCasualMode = false;
                            gamePage.ExtendedCommands = GHApp.GnollHackService.GetExtendedCommands();
                            GHApp.AddSentryBreadcrumb("Casual Mode Disabled", GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_ENABLE_TOURNAMENT_MODE:
                    GHApp.TournamentMode = true;
                    GHApp.AddSentryBreadcrumb("Tournament Mode Enabled", GHConstants.SentryGnollHackGeneralCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_DISABLE_TOURNAMENT_MODE:
                    GHApp.TournamentMode = false;
                    GHApp.AddSentryBreadcrumb("Tournament Mode Disabled", GHConstants.SentryGnollHackGeneralCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_PET_DATA:
                    ClearPetData();
                    //RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ClearPetData));
                    break;
                case (int)gui_command_types.GUI_CMD_SAVE_AND_DISABLE_TRAVEL_MODE:
                    _travelModeRestorePending = true;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.SaveAndDisableTravelMode));
                    break;
                case (int)gui_command_types.GUI_CMD_RESTORE_TRAVEL_MODE:
                    _travelModeRestorePending = false;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.RestoreTravelMode));
                    break;
                case (int)gui_command_types.GUI_CMD_SAVE_AND_DISABLE_TRAVEL_MODE_ON_LEVEL:
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.SaveAndDisableTravelModeOnLevel));
                    break;
                case (int)gui_command_types.GUI_CMD_RESTORE_TRAVEL_MODE_ON_LEVEL:
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.RestoreTravelModeOnLevel));
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_CONDITION_TEXTS:
                    ActiveGamePage?.ClearConditionTexts();
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_FLOATING_TEXTS:
                    ActiveGamePage?.ClearFloatingTexts();
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_GUI_EFFECTS:
                    ActiveGamePage?.ClearGuiEffects();
                    break;
                case (int)gui_command_types.GUI_CMD_CLEAR_MESSAGE_HISTORY:
                    ClearTransientMessage();
                    _longer_message_history = new GHMsgHistoryList(_longer_message_history.Capacity, _longer_message_history.Excess);
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PrintHistory));
                    break;
                case (int)gui_command_types.GUI_CMD_LOAD_INTRO_SOUND_BANK:
                    if(GHApp.LoadBanks)
                        GHApp.FmodService.LoadIntroSoundBank();
                    break;
                case (int)gui_command_types.GUI_CMD_UNLOAD_INTRO_SOUND_BANK:
                    if (GHApp.LoadBanks)
                        GHApp.FmodService.UnloadIntroSoundBank();
                    break;
                case (int)gui_command_types.GUI_CMD_WAIT_FOR_RESUME:
                    if (PlayingReplay)
                        break;
                    GHApp.GameSaved = true;
                    GHApp.GameSaveResult = cmd_param;
                    GHApp.SavingGame = false;
                    if (cmd_param == (int)save_resume_results.SAVE_RESUME_FAILED && GHApp.BackgroundSaveInProgress)
                        GHApp.SetBackgroundSaveFailed(true);
                    else if (cmd_param == (int)save_resume_results.SAVE_RESUME_SAVED)
                        GHApp.SetBackgroundSaveFailed(false);
                    GHApp.BackgroundSaveInProgress = false;
                    int saveState = cmd_param == (int)save_resume_results.SAVE_RESUME_SAVED ? GHExitStateSummary.SaveSaved
                        : cmd_param == (int)save_resume_results.SAVE_RESUME_CHECKPOINT ? GHExitStateSummary.SaveCheckpoint
                        : GHExitStateSummary.SaveFailed;
                    GHApp.NoteBackgroundSaveResult(saveState);
                    /* Last: SaveGameAndWaitForFinishedConfirmation returns on this,
                       and the fields above must already be visible to it. */
                    SaveDoneConfirmed = true;
                    if (cmd_param == (int)save_resume_results.SAVE_RESUME_SAVED)
                    {
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.CloseAllDialogs));
                        /* The saved game restarts on this page, so a getpos that disabled travel mode never restores it */
                        if (_travelModeRestorePending)
                        {
                            _travelModeRestorePending = false;
                            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.RestoreTravelMode));
                        }
                    }
                    Interlocked.Exchange(ref _resumeRequestSent, 0); /* New park episode */
                    IsWaitingForResume = true;
                    GHApp.AddSentryBreadcrumb("GUI_CMD_WAIT_FOR_RESUME: Parking game thread",
                                              GHConstants.SentryGnollHackGeneralCategoryName);
                    long activeSinceTicks = 0;
                    bool heldForPageRecovery = false;
                    int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                    try
                    {
                        while (!_restoreRequested || GHApp.GamePageDestroyedWithGameOn)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            _saveRequested = false; //Should be the case. but just in case there is some sort of a mixup going on so that we do not save and restore again in PollResponseQueue
                            PollResponseQueue();

                            if (GHApp.GamePageDestroyedWithGameOn)
                            {
                                /* The main page ends this thread with TerminateGnollHackAndRestartGameInNewGamePage, polled above; resume requests are dropped */
                                _restoreRequested = false;
                                activeSinceTicks = 0;
                                if (!heldForPageRecovery)
                                {
                                    heldForPageRecovery = true;
                                    GHApp.MaybeWriteGHLog("GUI_CMD_WAIT_FOR_RESUME: Game page destroyed; staying parked for the main page",
                                                          true, GHConstants.SentryGnollHackGeneralCategoryName);
                                }
                                continue;
                            }

                            /* Safety net: never stay parked while the app is verifiably
                             * foreground-active. PlatformAppActive is refreshed only by
                             * the render loop (main thread, and only while parked or
                             * suspended), so both conditions require the app to be on
                             * screen and active. */
                            if (GHApp.PlatformAppActive && !GHApp.IsSuspended && !GHApp.GamePageDestroyedWithGameOn)
                            {
                                if (activeSinceTicks == 0)
                                    activeSinceTicks = DateTime.UtcNow.Ticks;
                                else if ((DateTime.UtcNow.Ticks - activeSinceTicks) / TimeSpan.TicksPerMillisecond
                                         > GHConstants.ParkAutoResumeTimeoutMs)
                                {
                                    /* MaybeWriteGHLog with addBreadcrumb also records the
                                     * Sentry breadcrumb, so do not add it separately. */
                                    GHApp.MaybeWriteGHLog("GUI_CMD_WAIT_FOR_RESUME: Auto-resuming after timeout"
                                                          + " (app active but no resume request arrived)",
                                                          true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    break;
                                }
                            }
                            else
                            {
                                activeSinceTicks = 0;
                            }
                        }
                    }
                    finally
                    {
                        EndKeyWait(savedKeyWait);
                        IsWaitingForResume = false;
                        _restoreRequested = false;
                        Interlocked.Exchange(ref _resumeRequestSent, 0);
                    }
                    GHApp.AddSentryBreadcrumb("GUI_CMD_WAIT_FOR_RESUME: Starting to restore saved game", GHConstants.SentryGnollHackGeneralCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_POST_DIAGNOSTIC_DATA:
                    if (PlayingReplay)
                        break;

                    if (cmd_str != null)
                        status_str = cmd_str;
#if SENTRY
                    switch(cmd_param)
                    {
                        case (int)diagnostic_data_types.DIAGNOSTIC_DATA_CRITICAL:
                        default:
                            string data_title = cmd_param == (int)diagnostic_data_types.DIAGNOSTIC_DATA_CRITICAL ? "C - " : "D - ";
                            SentrySdk.CaptureMessage(data_title + status_str);
                            break;
                        case (int)diagnostic_data_types.DIAGNOSTIC_DATA_IMPOSSIBLE:
                        case (int)diagnostic_data_types.DIAGNOSTIC_DATA_PANIC:
                            string[] strs = status_str.Split('|');
                            if (strs == null || strs.Length == 0)
                                break;
                            var sentryEvent = new SentryEvent();
                            sentryEvent.SentryExceptions = new[]
                            {
                                new SentryException
                                {
                                    Type = cmd_param == (int)diagnostic_data_types.DIAGNOSTIC_DATA_IMPOSSIBLE ? "Impossible" : "Panic",
                                    Value = strs[0],
                                    Mechanism = new Mechanism
                                    {
                                        Type = "generic",
                                        Description = "IssueGuiCommand: GUI_CMD_POST_DIAGNOSTIC_DATA"
                                    }
                                }
                            };
                            if (strs.Length > 1)
                                sentryEvent.SetExtra(GHConstants.SentryExtraDebugBuffers, strs[1]);
                            if (strs.Length > 2)
                                sentryEvent.SetExtra(GHConstants.SentryExtraGameState, strs[2]);
                            sentryEvent.SetExtra("Disk Space", (GHApp.FreeDiskSpaceInBytes / (1024 * 1024)).ToString() + " MB");
                            sentryEvent.SetExtra("Used Memory", (GHApp.MemoryUsageInBytes / (1024 * 1024)).ToString() + " MB");
                            sentryEvent.SetExtra("Total Memory", (GHApp.TotalMemory / (1024 * 1024)).ToString() + " MB");
                            string playerName = GHApp.TournamentMode ? GHApp.LastUsedTournamentPlayerName : GHApp.LastUsedPlayerName;
                            sentryEvent.SetExtra("Player Name", playerName == null ? "[was null]" : playerName);
                            SentrySdk.CaptureEvent(sentryEvent);
                            break;
                    }
#else
                    if (GHApp.PostingDiagnosticData)
                    {
                        RequestQueue.Enqueue(new GHRequest(this,
                            GHRequestType.PostDiagnosticData,
                            cmd_param, cmd_param2, status_str));
                    }
#endif
                    break;
                case (int)gui_command_types.GUI_CMD_POST_GAME_STATUS:
                    if (PlayingReplay)
                        break;

                    if (cmd_param == (int)game_status_types.GAME_STATUS_POST_IF_CLOUD_REPLAY_ON
                        && (!GHApp.RecordGame || !GHApp.AutoUploadReplaysEffective))
                        break;

                    if (cmd_str != null)
                        status_str = cmd_str;

                    if (GHApp.PostingGameStatus)
                    {
                        if (cmd_param == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT)
                        {
                            GHApp.MaybeWriteGHLog("Forum Post: Attaching the file " + cmd_str + " to the next post.");
                        }
                        else
                        {
                            GHApp.MaybeWriteGHLog("Forum Post: Posting game progress to the server: " + status_str);
                        }
                        RequestQueue.Enqueue(new GHRequest(this,
                            GHRequestType.PostGameStatus,
                            cmd_param, cmd_param2, status_str));
                    }
                    else
                    {
                        GHApp.MaybeWriteGHLog("Forum Post: Received a request to " + (cmd_param == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT ? "attach a file to the next forum post" : "post game progress to the server") + ", but Post Game Progress setting is off.");
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_POST_XLOG_ENTRY:
                    if (PlayingReplay)
                        break;

                    if (cmd_str != null)
                        status_str = cmd_str;
                    if (GHApp.PostingXlogEntries)
                    {
                        if(cmd_param == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT)
                            GHApp.MaybeWriteGHLog("XLog Post: Attaching the file " + cmd_str + " to the next post.");
                        else
                            GHApp.MaybeWriteGHLog("XLog Post: Posting the top score entry to the server.");
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PostXlogEntry, cmd_param, cmd_param2, status_str));
                    }
                    else
                    {
                        GHApp.MaybeWriteGHLog("Received a request to " + (cmd_param == (int)game_status_types.GAME_STATUS_RESULT_ATTACHMENT ? "attach a file to the next top score post" : "post the top score entry to the server") + ", but Post Top Scores setting is off.");
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_POST_BONES_FILE:
                    if (PlayingReplay)
                        break;

                    if (cmd_str != null)
                        status_str = cmd_str;

                    if (GHApp.AllowBones && GHApp.PostingBonesFiles)
                    {
                        Random rnd = new Random();
                        if (GHApp.ForcePostBones || rnd.NextDouble() < GHConstants.BonesPostBaseChance)
                        {
                            GHApp.MaybeWriteGHLog("Bones Post: Chose to post the bones file (" + status_str + ") to the server for user " + GHApp.XlogUserName + ".");
                            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PostBonesFile, cmd_param, cmd_param2, status_str));
                        }
                        else
                        {
                            GHApp.MaybeWriteGHLog("Bones Retention: Chose not to post the bones file (" + status_str + ") to the server for user " + GHApp.XlogUserName + ". Bones file retained locally.");
                        }
                    }
                    else
                    {
                        GHApp.MaybeWriteGHLog("Received a request to post the bones file " + status_str + " to the server, but "
                            + (!GHApp.AllowBones && !GHApp.PostingBonesFiles ? "Allow Ghost Levels and Share Bones Files settings are both off" : GHApp.AllowBones ? "Allow Ghost Levels setting is off" : "Share Bones Files setting is off")
                            + (!GHApp.AllowBones ? ". Allow Ghost Levels was probably on when the game was started" : "")
                            + ". Retaining the bones file locally.");
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_LIBRARY_MANUAL:
                case (int)gui_command_types.GUI_CMD_ORACLE_MAJOR_CONSULTATION:
                    if (PlayingReplay)
                        break;

                    if (cmd_param >= 0 && cmd_param < GHConstants.MaxGHWindows)
                    {
                        string windowText = "";
                        //lock (_ghWindowsLock)
                        {
                            if (_ghWindows[cmd_param] != null)
                            {
                                foreach(GHWindowRow psi in _ghWindows[cmd_param].PutStrs)
                                {
                                    if(windowText != "")
                                        windowText += Environment.NewLine;
                                    windowText += psi.Text;
                                }
                            }
                        }
                        if(windowText != "" && cmd_str != null && cmd_str != "")
                        {
                            string datadir = Path.Combine(GHApp.GHPath, GHConstants.UserDataDirectory);
                            if(!Directory.Exists(datadir))
                                AppUtils.CheckCreateDirectory(datadir);
                            if(Directory.Exists(datadir))
                            {
                                string filename = (cmd_id == (int)gui_command_types.GUI_CMD_LIBRARY_MANUAL ? GHConstants.ManualFilePrefix : GHConstants.OracleMajorConsultationFilePrefix) + cmd_param2.ToString() + ".json";
                                string filepath = Path.Combine(datadir, filename);
                                if (File.Exists(filepath))
                                {
                                    try
                                    {
                                        File.Delete(filepath); /* Delete and update with the newest version; the existing one can be outdated */
                                    }
                                    catch (Exception ex)
                                    {
                                        Debug.WriteLine(ex);
                                    }
                                }
                                if (!File.Exists(filepath))
                                {
                                    try
                                    {
                                        StoredManual manual = new StoredManual(cmd_str, cmd_param2, windowText);
                                        string json = JsonConvert.SerializeObject(manual, Formatting.Indented);
                                        using (FileStream fs = File.Create(filepath))
                                        {
                                            using (StreamWriter sw = new StreamWriter(fs))
                                            {
                                                sw.Write(json);
                                            }
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Debug.WriteLine(ex);
                                    }
                                }
                            }
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_DEBUGLOG:
                    if(!PlayingReplay && !string.IsNullOrWhiteSpace(cmd_str))
                    {
                        if (cmd_param == (int)debug_log_types.DEBUGLOG_CRASH_CONTEXT)
                        {
                            /* Handled before the logging below on purpose: these are
                               posted at every prompt and must not reach the log file. */
                            GHApp.UpdateSentryCrashContextScope(cmd_str);
                            break;
                        }
                        if (cmd_param == (int)debug_log_types.DEBUGLOG_DEBUG_ONLY && !GHApp.IsDebug)
                            break;
                        /* Only these three carry the pipe-delimited payload that
                           allocate_buffer_with_debug_buffers() builds; the rest are
                           plain messages that may legitimately contain a pipe. */
                        bool has_payload = cmd_param == (int)debug_log_types.DEBUGLOG_PANIC
                            || cmd_param == (int)debug_log_types.DEBUGLOG_IMPOSSIBLE
                            || cmd_param == (int)debug_log_types.DEBUGLOG_ERROR;
                        string log_msg = cmd_str;
                        if (has_payload)
                        {
                            int pipe_idx = cmd_str.IndexOf('|');
                            if (pipe_idx >= 0)
                                log_msg = cmd_str.Substring(0, pipe_idx);
                        }
                        string logged_str = log_msg + (cmd_param2 != 0 ? " [" + cmd_param2 + "]" : "");
                        if (!(cmd_param == (int)debug_log_types.DEBUGLOG_IMPOSSIBLE && cmd_param2 == 1)) /* Silent impossible */
                            GHApp.MaybeWriteGHLog(logged_str);
                        if (cmd_param == (int)debug_log_types.DEBUGLOG_PRIORITY)
                        {
#if SENTRY
                            SentrySdk.CaptureMessage("Log: " + logged_str);
#endif
                        }
                        else if (cmd_param == (int)debug_log_types.DEBUGLOG_PANIC || cmd_param == (int)debug_log_types.DEBUGLOG_IMPOSSIBLE || cmd_param == (int)debug_log_types.DEBUGLOG_ERROR)
                        {
#if SENTRY
                            string[] strs = cmd_str.Split('|');
                            if (strs == null || strs.Length == 0)
                                break;
                            string exceptionType;
                            string debugLogTypeName;
                            if (cmd_param == (int)debug_log_types.DEBUGLOG_IMPOSSIBLE)
                            {
                                exceptionType = cmd_param2 == 1 ? "Silent Impossible" : "Impossible";
                                debugLogTypeName = "DEBUGLOG_IMPOSSIBLE";
                            }
                            else if (cmd_param == (int)debug_log_types.DEBUGLOG_ERROR)
                            {
                                exceptionType = cmd_param2 == (int)debug_log_error_severities.DEBUGLOG_ERROR_FATAL ? "Fatal Error"
                                    : cmd_param2 == (int)debug_log_error_severities.DEBUGLOG_ERROR_SILENT ? "Silent Error"
                                    : "Error";
                                debugLogTypeName = "DEBUGLOG_ERROR";
                            }
                            else
                            {
                                exceptionType = "Panic";
                                debugLogTypeName = "DEBUGLOG_PANIC";
                            }
                            var sentryEvent = new SentryEvent();
                            sentryEvent.SentryExceptions = new[]
                            {
                                new SentryException
                                {
                                    Type = exceptionType,
                                    Value = strs[0],
                                    Mechanism = new Mechanism
                                    {
                                        Type = "generic",
                                        Description = "IssueGuiCommand: " + debugLogTypeName
                                    }
                                }
                            };
                            if (strs.Length > 1)
                                sentryEvent.SetExtra(GHConstants.SentryExtraDebugBuffers, strs[1]);
                            if (strs.Length > 2)
                                sentryEvent.SetExtra(GHConstants.SentryExtraGameState, strs[2]);
                            sentryEvent.SetExtra("Disk Space", (GHApp.FreeDiskSpaceInBytes / (1024 * 1024)).ToString() + " MB");
                            sentryEvent.SetExtra("Used Memory", (GHApp.MemoryUsageInBytes / (1024 * 1024)).ToString() + " MB");
                            sentryEvent.SetExtra("Total Memory", (GHApp.TotalMemory / (1024 * 1024)).ToString() + " MB");
                            SentrySdk.CaptureEvent(sentryEvent);
#endif
                        }
                    }
                    //if (GHGame.RequestDictionary.TryGetValue(this, out queue))
                    //{
                    //    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DebugLog, cmd_param, cmd_param2, cmd_str));
                    //}
                    break;
                case (int)gui_command_types.GUI_CMD_GAME_ENDED:
                    _gameHasEnded = true;
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.GameEnded));
                    if (PlayingReplay)
                        break;
                    /* The notice points at a checkpoint of a game that no longer exists */
                    GHApp.SetBackgroundSaveFailed(false);
                    /* Otherwise a later crash outside the game would carry this game's
                       final snapshot and look as though a game were still running. */
                    GHApp.ClearSentryCrashContextScope();
                    GHApp.TryVerifyXlogUserName(); /* In case not verified yet; in advance of possibly posting files to the server and forums */
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_MENU_POSITION_SAVING:
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ToggleMenuPositionSaving, cmd_param, cmd_param2));
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_CHARACTER_CLICK_ACTION:
                    GHApp.MirroredCharacterClickAction = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_METRIC_SYSTEM:
                    GHApp.MirroredMetricSystem = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_HERE_WINDOW_SIZE:
                    Interlocked.Exchange(ref _hereWindowSize, Math.Max(GHConstants.MinHereWindowSize, Math.Min(GHConstants.MaxHereWindowSize, cmd_param)));
                    Interlocked.Exchange(ref _hereWindowShown, cmd_param2 != 0 ? 1 : 0);
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_DICE_AS_RANGES:
                    GHApp.MirroredDiceAsRanges = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_DAMAGE_FORMULA:
                    GHApp.MirroredDamageFormula = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_WORN_SHOWS_EQUIPMENT:
                    GHApp.MirroredWornShowsEquipment = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_NO_PET:
                    GHApp.MirroredPetsNotGifted = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_AUTODIG:
                    GHApp.MirroredAutoDig = cmd_param != 0;
                    ActiveGamePage?.ToggleMapAutoDigOnMainThread(cmd_param != 0); //Do not set the game value of autodig; this is GUI notification that it has been changed
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_IGNORE_STOPPING:
                    GHApp.MirroredIgnoreStopping = cmd_param != 0;
                    ActiveGamePage?.ToggleMapIgnoreModeOnMainThread(cmd_param != 0); //Do not set the game value of autodig; this is GUI notification that it has been changed
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_GETPOS_ARROWS:
                    GHApp.GetPositionArrows = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_GETPOS_LOOK_ARROWS:
                    GHApp.GetPositionLookArrows = cmd_param != 0;
                    break;
                case (int)gui_command_types.GUI_CMD_DELETE_TRACKING_FILE:
                    try
                    {
                        if (!string.IsNullOrEmpty(status_str))
                        {
                            string trackingFile = status_str + GHConstants.SaveFileTrackingSuffix;
                            if (File.Exists(trackingFile))
                                File.Delete(trackingFile);
                        }
                    }
                    catch (Exception ex)
                    {
                        GHApp.MaybeWriteGHLog("Delete tracking file: " + ex.Message);
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_START_FLUSH:
                    break;
                case (int)gui_command_types.GUI_CMD_FINISH_FLUSH:
                    //_gamePage.ProcessPrintGlyphCallList(_savedPrintGlyphCalls, _savedSendObjectDataCalls, _savedSendMonsterDataCalls, _savedSendEngravingDataCalls);
                    //_savedPrintGlyphCalls.Clear();
                    //_savedSendObjectDataCalls.Clear();
                    //_savedSendMonsterDataCalls.Clear();
                    //_savedSendEngravingDataCalls.Clear();
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_MOUSE_COMMAND:
                    if (cmd_param2 != 0)
                        GHApp.MirroredMiddleMouseCommand = cmd_param;
                    else
                        GHApp.MirroredRightMouseCommand = cmd_param;
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_ROLE_CLICK_COMMAND:
                    Interlocked.Exchange(ref _roleRightClickCommand, cmd_param);
                    Interlocked.Exchange(ref _roleMiddleClickCommand, cmd_param2);
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_NEIGHBOR:
                    AddNeighborReport(cmd_param, cmd_param2, cmd_str);
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_CURSOR_DESCRIPTION:
                    SetCursorDescription(cmd_param, cmd_param2, cmd_str);
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_INTERRUPTION:
                    if (!PlayingReplay)
                        _macroRunner.StopByInterruption();
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_HIT_POINT_LOSS:
                    if (!PlayingReplay)
                        _macroRunner.StopByHitPointLoss();
                    if (!string.IsNullOrEmpty(cmd_str) && (!PlayingReplay || !GHApp.IsReplaySearching))
                    {
                        DisplayDamageFlashData flashData = new DisplayDamageFlashData();
                        flashData.damage = cmd_param;
                        flashData.hit_points_left = cmd_param2;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayDamageFlash, flashData));
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_LEVEL_LOSS:
                    if (!PlayingReplay || !GHApp.IsReplaySearching)
                    {
                        DisplayDamageFlashData levelData = new DisplayDamageFlashData();
                        levelData.levels_lost = cmd_param;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayDamageFlash, levelData));
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_ENGRAVE_QUICK_TEXT:
                    if (!PlayingReplay)
                    {
                        string engraveQuickText = cmd_str != null ? cmd_str : "";
                        GHApp.MirroredEngraveQuickText = engraveQuickText;
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
                            /* Setting the compound option in the game should change the setting in GUI, too */
                            Preferences.Set("EngraveQuickText", engraveQuickText);
                            GHApp.RecordEngraveQuickText(engraveQuickText);
                        });
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_ENGRAVE_QUICK_STYLE:
                    if (!PlayingReplay)
                    {
                        GHApp.MirroredEngraveQuickStyle = cmd_param;
                        MainThread.BeginInvokeOnMainThread(() =>
                        {
                            /* Setting the compound option in the game should change the setting in GUI, too */
                            Preferences.Set("EngraveQuickStyle", cmd_param);
                        });
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_QUICK_ZAP_WAND:
                    SetQuickZapWand(cmd_param, cmd_param2, cmd_str);
                    break;
                case (int)gui_command_types.GUI_CMD_TOGGLE_QUICK_CAST_SPELL:
                    SetQuickCastSpell(cmd_param, cmd_param2, cmd_str);
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_NORMAL:
                    if (!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ZoomNormal));
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_IN:
                    if (!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ZoomIn));
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_OUT:
                    if (!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ZoomOut));
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_MINI:
                    if (!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ZoomMini));
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_HALF:
                    if (!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ZoomHalf));
                    break;
                case (int)gui_command_types.GUI_CMD_ZOOM_TO_SCALE:
                    break;
                case (int)gui_command_types.GUI_CMD_SAVE_ZOOM:
                    _savedZoomMiniMode = ActiveGamePage?.ZoomMiniMode ?? false;
                    break;
                case (int)gui_command_types.GUI_CMD_RESTORE_ZOOM:
                    {
                        GamePage gamePage = ActiveGamePage;
                        if (gamePage != null && gamePage.ZoomMiniMode != _savedZoomMiniMode)
                            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ToggleZoomMini));
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_KEYBOARD_FOCUS:
                    if(!PlayingReplay)
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.KeyboardFocus));
                    break;
                case (int)gui_command_types.GUI_CMD_EXIT_APP_ON_MAIN_SCREEN:
                    GHApp.DoAppExitOnReturn = true;
                    break;
                case (int)gui_command_types.GUI_CMD_BREADCRUMB:
                    GHApp.AddSentryBreadcrumb(cmd_str, GHConstants.SentryGnollHackLibraryCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_BREADCRUMB2:
                    GHApp.AddSentryBreadcrumb(cmd_str + ": " + cmd_param, GHConstants.SentryGnollHackLibraryCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_BREADCRUMB3:
                    GHApp.AddSentryBreadcrumb(cmd_str + ": " + cmd_param + ", " + cmd_param2, GHConstants.SentryGnollHackLibraryCategoryName);
                    break;
                case (int)gui_command_types.GUI_CMD_REPORT_COMMANDS:
                    if (!PlayingReplay)
                    {
                        if (cmd_param == 0)
                            GHApp.ResetLiveKeyBindings();
                        GHApp.ReadCommands(cmd_param);
                        if (cmd_param == 1)
                        {
                            /* The live command table comes first: the shortcut labels below read it */
                            GHApp.ReadLiveKeyBindings(this);
                            GHApp.InitializeMoreCommandButtons(ActiveGamePage?.UseSimpleCmdLayout ?? false);
                            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateShortcutLabels));
                        }
                    }
                    break;
                case (int)gui_command_types.GUI_CMD_GAME_ENTERED_MOVELOOP:
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.GameEnteredMoveloop));
                    break;
                case (int)gui_command_types.GUI_CMD_ACHIEVEMENT:
                    if (!PlayingReplay)
                        GHApp.AddPendingAchievement(cmd_param);
                    break;
                case (int)gui_command_types.GUI_CMD_CALLBACK_WARM_UP_START:
                    _isWarmingUpCallbacks = true;
                    BeginCallbackWarmUpMeasurement();
                    break;
                case (int)gui_command_types.GUI_CMD_CALLBACK_WARM_UP_END:
                    _isWarmingUpCallbacks = false;
                    EndCallbackWarmUpMeasurement();
                    break;

                default:
                    break;
            }
        }

        private void BeginCallbackWarmUpMeasurement()
        {
#if GNH_MAUI
            try
            {
                _warmUpJitTicksAtStart = System.Runtime.JitInfo.GetCompilationTime(true).Ticks;
                _warmUpJitMethodsAtStart = System.Runtime.JitInfo.GetCompiledMethodCount(true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }

        private void EndCallbackWarmUpMeasurement()
        {
#if GNH_MAUI
            try
            {
                double milliseconds = (System.Runtime.JitInfo.GetCompilationTime(true).Ticks - _warmUpJitTicksAtStart) / (double)TimeSpan.TicksPerMillisecond;
                long methods = System.Runtime.JitInfo.GetCompiledMethodCount(true) - _warmUpJitMethodsAtStart;
                GHApp.MaybeWriteGHLog("Callback warm-up: " + methods + " methods compiled in " + milliseconds.ToString("F1") + " ms");
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
#endif
        }
    }
}
