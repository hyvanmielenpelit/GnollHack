using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* What the game thread is waiting for. UiWait is a wait for a dialog or page rather than a key. */
    public enum GHKeyWaitKind
    {
        None = 0,
        PosKey,
        GetChar,
        Direction,
        YnFunction,
        UiWait
    }

    /* Requests: the request and response queues; PollResponseQueue, which takes the responses on the game
       thread, with the key wait state that tagged responses are checked against and the input and flags
       the responses set; and the save, restore, checkpoint, exit, time tally and AI snapshot requests it
       carries out. GamePage.PollRequestQueue in GamePage.Requests.cs takes the requests. */
    public sealed partial class GHGame
    {
        private int[] _inputBuffer = new int[GHConstants.InputBufferLength];
        private int _inputBufferLocation = -1;

        /* The code a keyboard key holds in _inputBuffer until the read that takes it resolves it; outside every code
           convert_gnhch() accepts */
        private const int KeyboardKeyPlaceholder = int.MinValue + 1;

        /* The key identity of each KeyboardKeyPlaceholder in _inputBuffer, at the same index; moved with _inputBuffer */
        private readonly GHKeyIdentity[] _inputKeyIdentities = new GHKeyIdentity[GHConstants.InputBufferLength];

        /* (serial << 4) | GHKeyWaitKind, written by the game thread and read with one Interlocked operation, so the
           kind and the serial never tear. The serial is incremented on every entry into a wait and kept after it. */
        private int _keyWaitState = 0;
        private int _keyWaitSerialCounter = 0;  /* game thread */
        private int _answeredSerial = 0;        /* game thread: the wait that took a tagged response */
        private int _droppedSerial = 0;         /* game thread: the last tagged response dropped */
        /* Gamepad input held back while the game is busy: the busy period's key wait serial + 1, 0 for none. Set by
           the UI thread, cleared by BeginKeyWait, and counted by ClientCallback_UIHasInput only while no wait has
           begun since. */
        private int _gamepadInputSignal = 0;

        public int KeyWaitState { get { return Interlocked.CompareExchange(ref _keyWaitState, 0, 0); } }
        public GHKeyWaitKind KeyWaitKind { get { return GetKeyWaitKind(KeyWaitState); } }
        public int KeyWaitSerial { get { return GetKeyWaitSerial(KeyWaitState); } }

        public static GHKeyWaitKind GetKeyWaitKind(int keyWaitState)
        {
            return (GHKeyWaitKind)(keyWaitState & 0xF);
        }

        public static int GetKeyWaitSerial(int keyWaitState)
        {
            return (int)((uint)keyWaitState >> 4);
        }

        /* Game thread: enters a wait of this kind under a new serial; returns the state to pass to EndKeyWait, since
           a wait can begin inside another one's PollResponseQueue (saving parks the game thread there) */
        private int BeginKeyWait(GHKeyWaitKind kind)
        {
            int previous = Interlocked.CompareExchange(ref _keyWaitState, 0, 0);
            int serial = (_keyWaitSerialCounter + 1) & 0x07FFFFFF;
            if (serial == 0)
                serial = 1;
            _keyWaitSerialCounter = serial;
            TakeNeighborReportForWait(kind, serial);
            Interlocked.Exchange(ref _gamepadInputSignal, 0);
            Interlocked.Exchange(ref _keyWaitState, (serial << 4) | (int)kind);
            return previous;
        }

        /* UI thread: the gamepad has input for the game while it is busy, so animations and output delays end early
           and running and traveling stop, as they do for queued touch input. Lasts until the next wait begins. */
        public void SignalGamepadInput()
        {
            int state = Interlocked.CompareExchange(ref _keyWaitState, 0, 0);
            if (GetKeyWaitKind(state) != GHKeyWaitKind.None)
                return;
            Interlocked.Exchange(ref _gamepadInputSignal, GetKeyWaitSerial(state) + 1);
        }

        /* Game thread: a signal counts only in the busy period it was set in, not after a later wait has begun */
        private bool HasGamepadInputSignal()
        {
            int signal = Interlocked.CompareExchange(ref _gamepadInputSignal, 0, 0);
            return signal != 0 && signal - 1 == _keyWaitSerialCounter;
        }

        /* Game thread: leaves the wait, back to the enclosing wait if there is one, else to None keeping the serial */
        private void EndKeyWait(int previousState)
        {
            if (GetKeyWaitKind(previousState) != GHKeyWaitKind.None)
                Interlocked.Exchange(ref _keyWaitState, previousState);
            else
                Interlocked.Exchange(ref _keyWaitState, _keyWaitSerialCounter << 4);
        }

        /* Game thread, inside PollResponseQueue: whether a tagged GetChar or Location response is taken */
        private bool AcceptTaggedResponse(int waitSerial)
        {
            if (waitSerial < 0)
                return -waitSerial != _droppedSerial;

            int state = Interlocked.CompareExchange(ref _keyWaitState, 0, 0);
            GHKeyWaitKind kind = GetKeyWaitKind(state);
            bool accept = kind != GHKeyWaitKind.None && kind != GHKeyWaitKind.UiWait
                && waitSerial == GetKeyWaitSerial(state) && waitSerial != _answeredSerial
                && _inputBufferLocation < 0 && !(kind == GHKeyWaitKind.PosKey && _touchLocSet && _touchLocMod != (int)NhGetPosMods.ClickMoveCursor);
            if (accept)
                _answeredSerial = waitSerial;
            else
                _droppedSerial = waitSerial;
            return accept;
        }

        /* Game thread: removes the first entry of the input buffer and returns its code and key identity */
        private int RemoveFirstInputEntry(out GHKeyIdentity identity)
        {
            int code = _inputBuffer[0];
            identity = _inputKeyIdentities[0];
            for (int i = 1; i <= _inputBufferLocation; i++)
            {
                _inputBuffer[i - 1] = _inputBuffer[i];
                _inputKeyIdentities[i - 1] = _inputKeyIdentities[i];
            }
            _inputBuffer[_inputBufferLocation] = 0;
            _inputKeyIdentities[_inputBufferLocation] = default(GHKeyIdentity);
            _inputBufferLocation--;
            return code;
        }

        /* Game thread: puts a resolved code at the front of the input buffer; a full buffer loses its last entry */
        private void InsertFirstInputCode(int code)
        {
            int last = Math.Min(_inputBufferLocation + 1, GHConstants.InputBufferLength - 1);
            for (int i = last; i >= 1; i--)
            {
                _inputBuffer[i] = _inputBuffer[i - 1];
                _inputKeyIdentities[i] = _inputKeyIdentities[i - 1];
            }
            _inputBuffer[0] = code;
            _inputKeyIdentities[0] = default(GHKeyIdentity);
            _inputBufferLocation = last;
        }

        /* Game thread: removes every press of the keyboard key from the input buffer; returns whether there was one */
        private bool RemoveInputKey(GHKeyIdentity identity)
        {
            int before = _inputBufferLocation;
            int kept = 0;
            int i;
            for (i = 0; i <= _inputBufferLocation; i++)
            {
                if (_inputBuffer[i] == KeyboardKeyPlaceholder && _inputKeyIdentities[i] == identity)
                    continue;
                _inputBuffer[kept] = _inputBuffer[i];
                _inputKeyIdentities[kept] = _inputKeyIdentities[i];
                kept++;
            }
            for (i = kept; i <= _inputBufferLocation; i++)
            {
                _inputBuffer[i] = 0;
                _inputKeyIdentities[i] = default(GHKeyIdentity);
            }
            _inputBufferLocation = kept - 1;
            return _inputBufferLocation != before;
        }

        private string _getLineString = null;
        private bool _screenTextSet = false;
        private bool _crashReportFinished = false;
        private bool _guiTipsFinished = false;
        private bool _panicFinished = false;
        private bool _messageFinished = false;
        private bool _ynConfirmationFinished = false;
        private bool _ynConfirmationResult = false;
        private bool _characternameSet = false;
        private string _characterName = "";
        private bool _useLongerMessageHistory = false;
        private bool _useHideMessageHistory = false;
        private int _saveFileTrackingFinished = -1;
        private bool _abortShowMenuPage = false;
        private bool _requestSwapWeapon = false;

        private bool _touchLocSet = false;
        private int _touchLocX;
        private int _touchLocY;
        private int _touchLocMod;

        public readonly ConcurrentQueue<GHRequest> RequestQueue = new ConcurrentQueue<GHRequest>();
        public readonly ConcurrentQueue<GHResponse> ResponseQueue = new ConcurrentQueue<GHResponse>();

        private bool _gameHasEnded = false;
        private int _fastForwardGameOver = 0;
        public bool FastForwardGameOver { get { return Interlocked.CompareExchange(ref _fastForwardGameOver, 0, 0) != 0; } set { Interlocked.Exchange(ref _fastForwardGameOver, value ? 1 : 0); } }

        private void GameOverHandling()
        {
            if(_gameHasEnded && GHApp.OperatingSystemKillsAppsOnBackground)
                FastForwardGameOver = true;
        }

        private void PollResponseQueue()
        {
            /* Makes sure that whatever is happening, the game gets saved and then restored upon sleep / restore */
            if(_saveRequested)
            {
                _saveRequested = false;
                _checkPointRequested = false;
                if (!GHApp.CancelSaveGame)
                {
                    GHApp.SavingGame = true;
                    GHApp.NoteBackgroundSaveWriting();
                    GHApp.AddSentryBreadcrumb("GHGame PollResponseQueue: Saving game: " + GHApp.AppSwitchSaveStyle, GHConstants.SentryGnollHackGeneralCategoryName);
                    GHApp.GnollHackService?.SaveAndRestoreSavedGame(GHApp.AppSwitchSaveStyle);
                    GameOverHandling();
                }
                GHApp.GameSaved = false;
                GHApp.SavingGame = false;
                SaveDoneConfirmed = true;
            }
            else if (_checkPointRequested)
            {
                _checkPointRequested = false;
                GHApp.AddSentryBreadcrumb("GHGame PollResponseQueue: Saving checkpoint", GHConstants.SentryGnollHackGeneralCategoryName);
                GHApp.GnollHackService?.SaveAndRestoreSavedGame(2); /* Check point and return immediately */
                GameOverHandling();
            }

            if (_timeTallyRequested)
            {
                _timeTallyRequested = false;
                GHApp.GnollHackService?.TallyRealTime();
            }

            /* The native snapshot call reads the game data, so it runs here on the game thread */
            TaskCompletionSource<string> aiSnapshotRequest = Interlocked.Exchange(ref _pendingAiSnapshot, null);
            if (aiSnapshotRequest != null)
            {
                string aiSnapshotPath = null;
                try
                {
                    aiSnapshotPath = GHApp.GnollHackService?.GenerateAiSnapshot();
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("GHGame PollResponseQueue: AI snapshot failed: " + ex.Message);
                }
                aiSnapshotRequest.TrySetResult(aiSnapshotPath);
            }

            GHApp.ProcessDiscoveredMusic();
            GHApp.ProcessPendingAchievements();
            GHApp.CheckWriteUserDataToDisk();
            GHApp.FmodService?.PollTasks();  

            GHResponse response;
            while (ResponseQueue.TryDequeue(out response))
            {
                switch (response.RequestType)
                {
                    case GHRequestType.AskName:
                        CharacterName = response.ResponseStringValue;
                        _characternameSet = true;
                        break;
                    case GHRequestType.GetChar:
                    case GHRequestType.KeyboardKey:
                        if (response.WaitSerial != 0 && !AcceptTaggedResponse(response.WaitSerial))
                            break;
                        /* A key supersedes a pending hover */
                        if (_touchLocSet && _touchLocMod == (int)NhGetPosMods.ClickMoveCursor)
                            _touchLocSet = false;
                        _inputBufferLocation++;
                        if (_inputBufferLocation >= GHConstants.InputBufferLength)
                            _inputBufferLocation = GHConstants.InputBufferLength - 1;
                        /* A keyboard key is stored unresolved and resolved by the read that takes it */
                        if (response.RequestType == GHRequestType.KeyboardKey)
                        {
                            _inputBuffer[_inputBufferLocation] = KeyboardKeyPlaceholder;
                            _inputKeyIdentities[_inputBufferLocation] = response.KeyIdentity;
                        }
                        else
                        {
                            _inputBuffer[_inputBufferLocation] = response.ResponseIntValue;
                            _inputKeyIdentities[_inputBufferLocation] = default(GHKeyIdentity);
                        }
                        break;
                    case GHRequestType.Location:
                        if (response.WaitSerial != 0 && !AcceptTaggedResponse(response.WaitSerial))
                            break;
                        /* A hover never replaces a pending click */
                        if (response.Mod == (int)NhGetPosMods.ClickMoveCursor && _touchLocSet && _touchLocMod != (int)NhGetPosMods.ClickMoveCursor)
                            break;
                        _touchLocX = response.X;
                        _touchLocY = response.Y;
                        _touchLocMod = response.Mod;
                        _touchLocSet = true;
                        break;
                    case GHRequestType.GetLine:
                        _getLineString = response.ResponseStringValue;
                        break;
                    case GHRequestType.ShowMenuPage:
                        if (response.RequestingGHWindow != null)
                        {
                            if (response.SelectedMenuItems != null)
                                response.RequestingGHWindow.SelectedMenuItems = response.SelectedMenuItems;
                            else
                                response.RequestingGHWindow.SelectedMenuItems = new List<GHMenuItem>(); /* Empty selection */

                            response.RequestingGHWindow.WasCancelled = response.ResponseBoolValue;
                        }
                        else
                        {
                            _abortShowMenuPage = true;
                        }
                        switch (response.ResponseIntValue)
                        {
                            case 1:
                                _requestSwapWeapon = true;
                                break;
                            case 0:
                            default:
                                break;
                        }
                        break;
                    case GHRequestType.DisplayScreenText:
                        _screenTextSet = true;
                        break;
                    case GHRequestType.SetPetMID:
                        GHApp.GnollHackService?.SetPetMID(response.ResponseUIntValue);
                        break;
                    case GHRequestType.ShowGUITips:
                        _guiTipsFinished = true;
                        break;
                    case GHRequestType.CrashReport:
                        _crashReportFinished = true;
                        break;
                    case GHRequestType.Panic:
                        _panicFinished = true;
                        break;
                    case GHRequestType.Message:
                        _messageFinished = true;
                        break;
                    case GHRequestType.YnConfirmation:
                        _ynConfirmationResult = response.ResponseBoolValue;
                        _ynConfirmationFinished = true;
                        break;
                    case GHRequestType.SaveGameAndWaitForResume:
                        RequestSaveGame();
                        break;
                    case GHRequestType.SaveInsuranceCheckPoint:
                        RequestCheckPoint();
                        break;
                    case GHRequestType.StopWaitAndRestoreSavedGame:
                        RequestRestoreSavedGame();
                        break;
                    case GHRequestType.ForceExitThread:
                        ForceExitThread();
                        break;
                    case GHRequestType.TerminateGnollHackAndRestartGameInNewGamePage:
                        ForceTerminateGnollHack(exit_hack_types.EXITHACK_RECOVER_NEW);
                        break;
                    case GHRequestType.TallyRealTime:
                        RequestTallyRealTime();
                        break;
                    case GHRequestType.DrainPendingAmbientDeletes:
                        GHApp.FmodService?.DrainPendingAmbientDeletes();
                        break;
                    case GHRequestType.UseLongerMessageHistory:
                        if (_useLongerMessageHistory != response.ResponseBoolValue)
                        {
                            _useLongerMessageHistory = response.ResponseBoolValue;
                            UpdateMessageHistory();
                        }
                        break;
                    case GHRequestType.UseHideMessageHistory:
                        if (_useHideMessageHistory != response.ResponseBoolValue)
                        {
                            _useHideMessageHistory = response.ResponseBoolValue;
                            UpdateMessageHistory();
                        }
                        break;
                    case GHRequestType.EndReplayFile:
                        EndReplayFile();
                        break;
                    case GHRequestType.SetCharacterClickAction:
                        GHApp.GnollHackService?.SetCharacterClickAction(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetMetricSystem:
                        GHApp.GnollHackService?.SetMetricSystem(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetGetPositionArrows:
                        GHApp.GnollHackService?.SetGetPositionArrows(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetGetPositionLookArrows:
                        GHApp.GnollHackService?.SetGetPositionLookArrows(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetDiceAsRanges:
                        GHApp.GnollHackService?.SetDiceAsRanges(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetDamageFormula:
                        GHApp.GnollHackService?.SetDamageFormula(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetWornShowsEquipment:
                        GHApp.GnollHackService?.SetWornShowsEquipment(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetNoPetsPreference:
                        GHApp.GnollHackService?.SetNoPetsPreference(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetAutoDig:
                        GHApp.GnollHackService?.SetAutoDig(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetIgnoreStopping:
                        GHApp.GnollHackService?.SetIgnoreStopping(response.ResponseBoolValue);
                        break;
                    case GHRequestType.SetSpellHotbarAutoAdd:
                        /* New Spells to Favorites */
                        GHApp.GnollHackService?.SetSpellHotbarAutoAdd(GHApp.SpellFavoritesAutoAdd);
                        break;
                    case GHRequestType.SetSpellHotbarAutoAddInitial:
                        /* Initial Spells to Favorites */
                        GHApp.GnollHackService?.SetSpellHotbarAutoAddInitial(GHApp.SpellFavoritesInitialAdd);
                        break;
                    case GHRequestType.SetRightMouseCommand:
                    case GHRequestType.SetMiddleMouseCommand:
                        GHApp.GnollHackService?.SetMouseCommand(response.ResponseIntValue, response.RequestType == GHRequestType.SetMiddleMouseCommand);
                        break;
                    case GHRequestType.SetEngraveQuickText:
                        GHApp.GnollHackService?.SetEngraveQuickText(response.ResponseStringValue);
                        break;
                    case GHRequestType.SetEngraveQuickStyle:
                        GHApp.GnollHackService?.SetEngraveQuickStyle(response.ResponseIntValue);
                        break;
                    case GHRequestType.SaveFileTrackingLoad:
                    case GHRequestType.SaveFileTrackingSave:
                        _saveFileTrackingFinished = response.ResponseIntValue;
                        break;
                    case GHRequestType.StopAllGameSounds:
                        GHApp.FmodService?.StopAllGameSounds((uint)StopSoundFlags.All, 0U);
                        break;
                    case GHRequestType.SetVolume:
                        GHApp.FmodService?.AdjustGameVolumes(response.GeneralVolume, response.MusicVolume, response.AmbientVolume, 
                            response.DialogueVolume, response.EffectsVolume, response.GameUIVolume);
                        break;
                    case GHRequestType.PlayButtonClickSound:
                        AppUtils.PlayButtonClickedSoundCore();
                        break;
                    case GHRequestType.PlayMenuSelectSound:
                        AppUtils.PlayMenuSelectSoundCore();
                        break;
                    case GHRequestType.PlayRadialTickSound:
                        AppUtils.PlayRadialHighlightSoundCore();
                        break;
                    case GHRequestType.PlayMusic:
                        GHApp.FmodService?.PlayMusic(response.ResponseIntValue, response.ResponseStringValue, response.X, response.GeneralVolume, response.MusicVolume);
                        break;
                    case GHRequestType.UpdateGameMusic:
                        GHApp.GnollHackService?.UpdateGameMusic();
                        break;
                    default:
                        break;
                }
            }
        }

        public void StopWaitAndResumeSavedGame()
        {
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.StopWaitAndRestoreSavedGame));
        }

        public void SaveGameAndWaitForResume()
        {
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.SaveGameAndWaitForResume));
        }

        public void SaveCheckPoint()
        {
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.SaveInsuranceCheckPoint));
        }

        private int _saveDoneConfirmed = 0;
        public bool SaveDoneConfirmed { get { return Interlocked.CompareExchange(ref _saveDoneConfirmed, 0, 0) != 0; } set { Interlocked.Exchange(ref _saveDoneConfirmed, value ? 1 : 0); } }

        /* This is called from the UI thread */
        public async Task SaveGameAndWaitForFinishedConfirmation()
        {
            if (PlayingReplay)
                return;

            SaveDoneConfirmed = false;
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.SaveGameAndWaitForResume));
            if (GHApp.AppSwitchSaveStyle == 2) /* Checkpoint only and no wait: no GUI_CMD_WAIT_FOR_RESUME will arrive */
                return;
            /* This keeps background task and the app alive */
            for (int i = 0; i < GHConstants.SavePollingTimeoutCount; i++)
            {
                await Task.Delay(GHConstants.PollingInterval);
                if (SaveDoneConfirmed)
                    return;
            }
        }

        public void RequestForceExitThread()
        {
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.ForceExitThread));
        }
        public void TerminateGnollHackAndRestartGameInNewGamePage()
        {
            ResponseQueue.Enqueue(new GHResponse(this, GHRequestType.TerminateGnollHackAndRestartGameInNewGamePage));
        }


        bool _saveRequested = false;
        bool _restoreRequested = false;
        bool _checkPointRequested = false;
        private int _isWaitingForResume = 0;
        private int _resumeRequestSent = 0;

        /// <summary>
        /// True while the game thread is parked inside GUI_CMD_WAIT_FOR_RESUME.
        /// Read by the render-loop watchdog and EnsureGameThreadResumed.
        /// </summary>
        public bool IsWaitingForResume
        {
            get { return Interlocked.CompareExchange(ref _isWaitingForResume, 0, 0) != 0; }
            private set { Interlocked.Exchange(ref _isWaitingForResume, value ? 1 : 0); }
        }

        /// <summary>
        /// Requests that a parked game thread resume, at most once per park episode.
        /// Several callers may legitimately try (Window.Activated, iOS OnActivated,
        /// CheckResumeSavedGame); enqueueing more than one response would leave a stale
        /// _restoreRequested behind that makes the *next* park exit immediately.
        /// </summary>
        /// <returns>True if a resume request was enqueued by this call.</returns>
        public bool TryRequestResumeFromPark()
        {
            if (PlayingReplay || !IsWaitingForResume)
                return false;
            if (GHApp.GamePageDestroyedWithGameOn)
                return false;
            if (Interlocked.CompareExchange(ref _resumeRequestSent, 1, 0) != 0)
                return false; /* Already requested for this park episode */
            StopWaitAndResumeSavedGame();
            return true;
        }

        private void RequestSaveGame()
        {
            if (PlayingReplay)
                return;
            _saveRequested = true;
        }

        private void RequestRestoreSavedGame()
        {
            if (PlayingReplay)
                return;
            _restoreRequested = true;
        }

        private void ForceExitThread()
        {
            if (PlayingReplay)
                return;
            /* The fact that this function is only called from GnhThread should ensure the thread is alive */
            GHApp.GnollHackService?.ExitGnhThread(exit_hack_types.EXITHACK_EXITTHREAD);
        }

        private void ForceTerminateGnollHack(exit_hack_types used_exit_hack_code)
        {
            if (PlayingReplay)
                return;
            /* The fact that this function is only called from GnhThread should ensure the thread is alive */
            GHApp.GnollHackService?.TerminateGnollHack(used_exit_hack_code);
        }

        private void RequestCheckPoint()
        {
            if (PlayingReplay)
                return;
            _checkPointRequested = true;
        }

        bool _timeTallyRequested = false;
        private void RequestTallyRealTime()
        {
            if (PlayingReplay)
                return;
            _timeTallyRequested = true;
        }

        private TaskCompletionSource<string> _pendingAiSnapshot;

        /// <summary>
        /// Asks the game thread to generate an AI snapshot on its next PollResponseQueue().
        /// Callable from any thread. At most one request is pending at a time; a call made
        /// while one is pending returns that request's task. The continuations run
        /// asynchronously, so none of them executes on the game thread.
        /// </summary>
        /// <returns>A task that completes with the path the native side returned, or with
        /// null if it refused or failed. The task stays incomplete while the game thread
        /// does not poll, so callers bound the wait and then call WithdrawAiSnapshotRequest().</returns>
        public Task<string> RequestAiSnapshotPathAsync()
        {
            if (PlayingReplay)
                return Task.FromResult<string>(null);
            TaskCompletionSource<string> tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource<string> pending = Interlocked.CompareExchange(ref _pendingAiSnapshot, tcs, null);
            return pending != null ? pending.Task : tcs.Task;
        }

        /// <summary>
        /// Withdraws a request made with RequestAiSnapshotPathAsync() that the game thread has
        /// not taken yet, and completes its task with null. Does nothing if the game thread
        /// has already taken the request or if another request is pending. Callable from any thread.
        /// </summary>
        /// <param name="task">The task RequestAiSnapshotPathAsync() returned.</param>
        public void WithdrawAiSnapshotRequest(Task<string> task)
        {
            TaskCompletionSource<string> pending = Interlocked.CompareExchange(ref _pendingAiSnapshot, null, null);
            if (pending == null || pending.Task != task)
                return;
            if (Interlocked.CompareExchange(ref _pendingAiSnapshot, null, pending) == pending)
                pending.TrySetResult(null);
        }
    }
}
