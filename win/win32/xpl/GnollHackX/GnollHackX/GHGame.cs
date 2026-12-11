using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using GnollHackX.Performance;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
#endif
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices.ComTypes;
using System.IO.Compression;
using System.Collections;
using System.Security.Cryptography;
using SkiaSharp;
using System.Threading.Tasks;
#if SENTRY
using Sentry.Protocol;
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

        public void ClientCallback_InitWindows()
        {
            Debug.WriteLine("ClientCallback_InitWindows");
            _isWarmingUpCallbacks = false; /* The warm-up has ended by the first callback of the game */
            int animoff = 0, enloff = 0, reoff = 0, general_tile_off = 0, hit_tile_off = 0, ui_tile_off = 0, spell_tile_off = 0, skill_tile_off = 0, command_tile_off = 0, buff_tile_off = 0, cursor_off = 0;

            if (!PlayingReplay)
            {
                /* In replay, the arrays are not initialized by the game, so should not fetch them, but read them from the replay file. */
                /* Initialize now glyph2tile and other relevant arrays */
                IntPtr ti2an_ptr;
                int ti2an_size;
                IntPtr ti2en_ptr;
                int ti2en_size;
                IntPtr ti2ad_ptr;
                int ti2ad_size;
                IntPtr anoff_ptr;
                int anoff_size;
                IntPtr enoff_ptr;
                int enoff_size;
                IntPtr reoff_ptr;
                int reoff_size;
                GHApp.GnollHackService.GetTileArrays(out ti2an_ptr, out ti2an_size, out ti2en_ptr, out ti2en_size, out ti2ad_ptr, out ti2ad_size,
                    out anoff_ptr, out anoff_size, out enoff_ptr, out enoff_size, out reoff_ptr, out reoff_size);
                lock (GHApp.Glyph2TileLock)
                {
                    if (ti2an_ptr != IntPtr.Zero && ti2an_size > 0)
                    {
                        GHApp.Tile2Animation = new short[ti2an_size];
                        Marshal.Copy(ti2an_ptr, GHApp.Tile2Animation, 0, ti2an_size);
                    }
                    if (ti2en_ptr != IntPtr.Zero && ti2en_size > 0)
                    {
                        GHApp.Tile2Enlargement = new short[ti2en_size];
                        Marshal.Copy(ti2en_ptr, GHApp.Tile2Enlargement, 0, ti2en_size);
                    }
                    if (ti2ad_ptr != IntPtr.Zero && ti2ad_size > 0)
                    {
                        GHApp.Tile2Autodraw = new short[ti2ad_size];
                        Marshal.Copy(ti2ad_ptr, GHApp.Tile2Autodraw, 0, ti2ad_size);
                    }
                    if (anoff_ptr != IntPtr.Zero && anoff_size > 0)
                    {
                        GHApp.AnimationOffsets = new int[anoff_size];
                        Marshal.Copy(anoff_ptr, GHApp.AnimationOffsets, 0, anoff_size);
                    }
                    if (enoff_ptr != IntPtr.Zero && enoff_size > 0)
                    {
                        GHApp.EnlargementOffsets = new int[enoff_size];
                        Marshal.Copy(enoff_ptr, GHApp.EnlargementOffsets, 0, enoff_size);
                    }
                    if (reoff_ptr != IntPtr.Zero && reoff_size > 0)
                    {
                        GHApp.ReplacementOffsets = new int[reoff_size];
                        Marshal.Copy(reoff_ptr, GHApp.ReplacementOffsets, 0, reoff_size);
                    }
                    GHApp.GnollHackService.GetOffs(out animoff, out enloff, out reoff, out general_tile_off, out hit_tile_off, out ui_tile_off, out spell_tile_off, out skill_tile_off, out command_tile_off, out buff_tile_off,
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
                }

                int total_tiles_used = GHApp.GnollHackService?.GetTotalTiles() ?? 0;
                int total_sheets_used = Math.Min(GHConstants.MaxTileSheets, (total_tiles_used - 1) / GHConstants.NumberOfTilesPerSheet + 1);

                lock (GHApp.Glyph2TileLock)
                {
                    GHApp.UsedTileSheets = total_sheets_used;
                    GHApp.TotalTiles = total_tiles_used;
                    //for (int i = 0; i < total_sheets_used; i++)
                    //{
                    //    GHApp.TilesPerRow[i] = GHApp._tileMap[i].Width / GHConstants.TileWidth;
                    //}
                }
            }

            int[] gl2ti = null;
            byte[] gltifl = null;
            short[] ti2an = null;
            short[] ti2en = null;
            short[] ti2ad = null;
            int[] anoffs = null;
            int[] enoffs = null;
            int[] reoffs = null;
            int nosheets = 0;
            int notiles = 0;
            int[] tilesperrow = null;
            lock (GHApp.Glyph2TileLock)
            {
                ti2an = GHApp.Tile2Animation;
                ti2en = GHApp.Tile2Enlargement;
                ti2ad = GHApp.Tile2Autodraw;
                anoffs = GHApp.AnimationOffsets;
                enoffs = GHApp.EnlargementOffsets;
                reoffs = GHApp.ReplacementOffsets;
                nosheets = GHApp.UsedTileSheets;
                notiles = GHApp.TotalTiles;
                tilesperrow = GHApp.DummyTilesPerRow; // For compatibility
            }
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.InitializeWindows, gl2ti, gltifl, ti2an, ti2en, ti2ad, anoffs, enoffs, reoffs, nosheets, notiles, tilesperrow,
                    animoff, enloff, reoff, general_tile_off, hit_tile_off, ui_tile_off, spell_tile_off, skill_tile_off, command_tile_off, buff_tile_off, cursor_off);
            }
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideLoadingScreen));
        }

        public int ClientCallback_PlayerSelection()
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayerSelection);
            }

            Debug.WriteLine("ClientCallback_PlayerSelection");
            return 0;
        }

        public void ClientCallback_get_nh_event()
        {
            GHFrameTimeline.NoteGameThreadJit();
            Debug.WriteLine("ClientCallback_get_nh_event");
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.GetEvent);
            }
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

        public void ClientCallback_ReportPlayerName(string used_player_name)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ReportPlayerName, used_player_name);
            }
            _knownPlayerName = used_player_name;
            if (used_player_name != null && used_player_name != "")
            {
                if(GHApp.TournamentMode && !PlayingReplay)
                    GHApp.SaveLastUsedTournamentPlayerName(used_player_name);
                else
                    GHApp.SaveLastUsedPlayerName(used_player_name);
            }
            GHApp.AddSentryBreadcrumb("Used player name reported: " + used_player_name, GHConstants.SentryGnollHackGeneralCategoryName);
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
