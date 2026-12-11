using System;
using System.IO;
using System.Text;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
using Xamarin.Essentials;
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

    public sealed partial class GHGame
    {
        public readonly RunGnollHackFlags StartFlags;
        public bool PlayingReplay { get { return (StartFlags & RunGnollHackFlags.PlayingReplay) != 0; } }

        public GamePage ActiveGamePage => GHApp.CurrentGamePage;
        //{
        //    get { return Interlocked.CompareExchange(ref _gamePage, null, null); }
        //    set { Interlocked.Exchange(ref _gamePage, value); }
        //}

        public string CharacterName 
        {
            get { return Interlocked.CompareExchange(ref _characterName, null, null); }
            set { Interlocked.Exchange(ref _characterName, value); }
        }
        public bool WizardMode { get { return ActiveGamePage?.EnableWizardMode ?? false; } }
        public bool CasualMode { get { return ActiveGamePage?.EnableCasualMode ?? false; } }
        public bool ModernMode { get { return ActiveGamePage?.EnableModernMode ?? false; } }

        private int _useAscii = 0;
        public bool UseAscii { get { return Interlocked.CompareExchange(ref _useAscii, 0, 0) != 0; } set { Interlocked.Exchange(ref _useAscii, value ? 1 : 0); } }

        private int _blobCacheCleared = 0;
        public bool BlobCacheCleared { get { return Interlocked.CompareExchange(ref _blobCacheCleared, 0, 0) != 0; } set { Interlocked.Exchange(ref _blobCacheCleared, value ? 1 : 0); } }


        public GHGame(RunGnollHackFlags startFlags)
        {
            StartFlags = startFlags;

            lock (_mapDataBufferLock)
            {
                for (int i = 0; i < GHConstants.MapCols; i++)
                {
                    for (int j = 0; j < GHConstants.MapRows; j++)
                    {
                        _mapDataBuffer1[i, j] = _mapDataBuffer2[i, j] = _mapDataMaster[i, j] = new MapData();
                        _mapDataBuffer1[i, j].Glyph = _mapDataBuffer2[i, j].Glyph = _mapDataMaster[i, j].Glyph = GHApp.UnexploredGlyph;
                        _mapDataBuffer1[i, j].BkGlyph = _mapDataBuffer2[i, j].BkGlyph = _mapDataMaster[i, j].BkGlyph = GHApp.NoGlyph;
                        _mapDataBuffer1[i, j].NeedsUpdate = _mapDataBuffer2[i, j].NeedsUpdate = _mapDataMaster[i, j].NeedsUpdate = true;

                        _objectDataMaster[i, j] = new ObjectData();
                        _objectDataBuffer1[i, j] = new ObjectData();
                        _objectDataBuffer2[i, j] = new ObjectData();
                    }
                }
            }
            _mapDataCurrent = _mapDataBuffer1;
            _objectDataCurrent = _objectDataBuffer1;

            GamePage gamePage = GHApp.CurrentGamePage;
            if(gamePage != null)
                _useLongerMessageHistory = gamePage.LongerMessageHistory;
        }

        public void ReactivateGame()
        {
            GamePage gamePage = ActiveGamePage;
            if (gamePage == null)
                return;

            int x, y;
            lock (_mapDataBufferLock)
            {
                x = _ux;
                y = _uy;
            }
            gamePage.SetTargetClip(x, y, true, MainCounterValue);
            for (int winHandle = 0; winHandle <= _lastWindowHandle && winHandle < GHConstants.MaxGHWindows; winHandle++)
            {
                if(_ghWindows[winHandle] != null)
                {
                    if (_ghWindows[winHandle].WindowType != GHWinType.Status || gamePage.ClassicStatusBar)
                        gamePage.UpdateGHWindow(winHandle, _ghWindows[winHandle].Publish());
                }
            }
        }

        ~GHGame()
        {

        }

        public void ClientCallback_ExitHack(int status)
        {
            if (IsRecording)
            {
                if (status == (int)exit_hack_types.EXITHACK_RESTART_EXISTING || status == (int)exit_hack_types.EXITHACK_RECOVER_NEW)
                {
                    /* The same game restarts in place: the restarted session continues this replay in its next file */
                    ContinueToNextReplayFile();
                    GHApp.ReplayRestartHandover handover = new GHApp.ReplayRestartHandover();
                    handover.TimeStampBinary = _replayTimeStamp.ToBinary();
                    handover.Continuation = _replayContinuation;
                    handover.PlayerName = _knownPlayerName;
                    handover.FirstTurn = _knownFirstTurn;
                    GHApp.OfferReplayRestartHandover(handover);
                }
                else
                {
                    RecordFunctionCall(RecordedFunctionID.ExitHack, status);
                    RecordFunctionCallImmediately(RecordedFunctionID.EndOfFile);
                    GHApp.ClearReplayRestartHandover();
                }
            }
            GHApp.MaybeWriteGHLog("ExitHack: " + status, true, GHConstants.SentryGnollHackCallbackCategoryName);

            switch (status)
            {
                case (int)exit_hack_types.EXITHACK_EXITTHREAD: /* Just forcing the exit of the GnollHack thread before exiting the app; do nothing */
                    break;
                case (int)exit_hack_types.EXITHACK_RECOVER_NEW: /* OS destroyed the activity on Android, or an equivalent situation occurred */
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.RestartGameAfterPageDestruction));
                    ActiveGamePage?.DoPolling(); /* A new game page will not have polling timer on */
                    break;
                case (int)exit_hack_types.EXITHACK_RESTART_EXISTING: /* Restart in the same game page (after saving) */
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.RestartGame));
                    ActiveGamePage?.DoPolling(); /* A new game page will not have polling timer on */
                    break;
                default:
                case (int)exit_hack_types.EXITHACK_NORMAL: /* Normal case; return to main menu */
                    /* A saved game never reaches GUI_CMD_GAME_ENDED, so its last snapshot is cleared here */
                    if (!PlayingReplay)
                        GHApp.ClearSentryCrashContextScope();
                    GHApp.FmodService?.StopAllGameSounds((uint)StopSoundFlags.All, 0);
                    GHApp.FmodService?.ResetGameState();
                    GHApp.ProcessDiscoveredMusic();
                    GHApp.ProcessPendingAchievements();
                    GHApp.CheckWriteUserDataToDisk();
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ReturnToMainMenu));
                    break;
            }
        }

        public void ClientCallback_PreferenceUpdate(string str)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PreferenceUpdate, str);
            }

            if (str == "statuslines")
            {
                ClearGHWindow(_ghWindows[_statusWindowId]);
            }
        }

        private long _gamePlayTime = 0L;
        public long GamePlayTime { get { return Interlocked.CompareExchange(ref _gamePlayTime, 0, 0); } set { Interlocked.Exchange(ref _gamePlayTime, value); } }

        private long _sessionPlayTime = 0L;
        public long SessionPlayTime { get { return Interlocked.CompareExchange(ref _sessionPlayTime, 0, 0); } set { Interlocked.Exchange(ref _sessionPlayTime, value); } }
        public void AddSessionPlayTime(long addition)
        {
            if (addition < 0) /* Something's wrong */
                return;

            if (Interlocked.Add(ref _sessionPlayTime, addition) < 0)
                Interlocked.Exchange(ref _sessionPlayTime, 0);
        }

        public void ClientCallback_ReportPlayTime(long timePassed, long currentPlayTime)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ReportPlayTime, timePassed, currentPlayTime);
            }
            if (PlayingReplay)
                return;

            long playedalready = GHApp.RealPlayTime;
            long totaltime = playedalready + timePassed;
            GHApp.SaveRealPlayTime(totaltime);
            GamePlayTime = currentPlayTime;
            AddSessionPlayTime(timePassed);
            GHApp.AddAggragateSessionPlayTime(timePassed);
        }


        /* Dummies */
        public void ClientCallback_VoidVoidDummy()
        {

        }
        public void ClientCallback_VoidCharDummy(string value)
        {

        }
        public void ClientCallback_VoidConstCharDummy(string value)
        {

        }
        public int ClientCallback_IntIntDummy(int value1)
        {
            return 0;
        }
        public void ClientCallback_VoidIntDummy(int value1)
        {

        }
        public void ClientCallback_VoidIntIntDummy(int value1, int value2)
        {

        }
        public void ClientCallback_VoidIntIntIntDummy(int value1, int value2, int value3)
        {

        }
        public void ClientCallback_VoidIntBooleanDummy(int value1, byte value2)
        {

        }
        public void ClientCallback_VoidIntCharDummy(int value1, string value2)
        {

        }
        public void ClientCallback_VoidIntIntConstCharDummy(int value1, int value2, string value3)
        {

        }
        public void ClientCallback_VoidIntIntConstCharIntDummy(int value1, int value2, string value3, int value4)
        {

        }
        public void ClientCallback_VoidConstCharIntDummy(string value1, int value2)
        {

        }
        public void ClientCallback_VoidConstCharBooleanDummy(string value1, byte value2)
        {

        }
        public int ClientCallback_IntVoidDummy()
        {
            return 0;
        }
        public byte ClientCallback_BooleanVoidDummy()
        {
            return 0;
        }

        public string ClientCallback_GetCwd()
        {
            return Directory.GetCurrentDirectory();
        }
        public int ClientCallback_MessageBox(string text, string title, uint type)
        {
            return 1;
        }
        public int ClientCallback_IntIntIntVoidPtrDummy(int value1, int value2, IntPtr value3)
        {
            return 0;
        }
        public int ClientCallback_IntIntPtrIntPtrIntPtrDummy(ref int value1, ref int value2, ref int value3)
        {
            return 0;
        }
        public void ClientCallback_VoidIntIntPtrIntIntIntUlongPtrDummy(int value1, ref int value2, int value3, int value4, int value5, ref ulong value6)
        {
            return;
        }
        public void ClientCallback_VoidUlongDummy(ulong value1)
        {

        }
        public byte ClientCallback_BooleanIntDoubleDummy(int value1, double value2)
        {
            return 0;
        }
        public byte ClientCallback_BooleanDoubleDummy(double value1)
        {
            return 0;
        }
        public byte ClientCallback_BooleanIntDoubleVoidPtrDummy(int value1, double value2, IntPtr value3)
        {
            return 0;
        }
        public byte ClientCallback_BooleanDoubleVoidPtrDummy(double value1, IntPtr value2)
        {
            return 0;
        }
        public byte ClientCallback_BooleanVoidPtrDummy(IntPtr value1)
        {
            return 0;
        }
        public int ClientCallback_IntConstCharPtrConstCharPtrCharPtrDummy(string value1, string value2, string value3)
        {
            return 0;
        }
        public void ClientCallback_VoidConstCharPtrCharPtrDummy(string value1, string value2)
        {
            return;
        }
        public string ClientCallback_CharPtrBooleanDummy(byte value1)
        {
            return null;
        }
        public string ClientCallback_CharVoidDummy()
        {
            return "";
        }
        public void ClientCallback_VoidIntIntIntIntIntDummy(int value1, int value2, int value3, int value4, int value5)
        {
            return;
        }
        public void ClientCallback_VoidIntConstCharPtrConstCharPtrBooleanDummy(int value1, string value2, string value3, byte value4)
        {
            return;
        }

        internal static string GenerateDirectoryManifest()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Game Directory Manifest ===");
            sb.AppendLine($"GHPath: {GHApp.GHPath}");
            sb.AppendLine($"Platform: {DeviceInfo.Platform}");
            sb.AppendLine($"App Version: {GHApp.GHVersionString}");
            sb.AppendLine();

            try
            {
                foreach (var file in Directory.EnumerateFiles(GHApp.GHPath, "*", SearchOption.AllDirectories))
                {
                    var info = new FileInfo(file);
                    string relative = file;
                    if (file.StartsWith(GHApp.GHPath))
                        relative = file.Substring(GHApp.GHPath.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    sb.AppendLine($"{relative}\t{info.Length}\t{info.LastWriteTimeUtc:O}");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"Error enumerating files: {ex.Message}");
            }
            return sb.ToString();
        }
    }
}
