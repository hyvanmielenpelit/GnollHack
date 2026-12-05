using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Replay: replay files, the replay restart handover, the playback state and controls, the playback
       itself, the replay search, the tileset adjustments for older replays, and the Android replay
       collection mode. The replay settings are in GHApp.cs */
    public static partial class GHApp
    {
        /* Which forced collections an Android replay runs, from GNOLLHACK_REPLAY_COLLECTIONS when the app starts */
        public static readonly GHReplayCollectionMode ReplayCollectionMode = GHReplayCollectionModes.Parse(
            System.Environment.GetEnvironmentVariable(GHReplayCollectionModes.EnvironmentVariable));

        /* True when an Android replay leaves out the collections the engine requests */
        public static bool SkipsEngineReplayCollections
        {
            get { return IsAndroid && ReplayCollectionMode == GHReplayCollectionMode.None; }
        }

        static Dictionary<ulong, ulong> _soundSourceIdDictionary = new Dictionary<ulong, ulong>();
        public static bool IsTimeStampedFunctionCall(byte cmd)
        {
            switch (cmd)
            {
                case (byte)RecordedFunctionID.GetEvent:
                case (byte)RecordedFunctionID.GetChar:
                case (byte)RecordedFunctionID.GetLine:
                case (byte)RecordedFunctionID.YnFunction:
                case (byte)RecordedFunctionID.SelectMenu:
                case (byte)RecordedFunctionID.DisplayWindow:
                case (byte)RecordedFunctionID.DisplayPopupText:
                case (byte)RecordedFunctionID.InitializeWindows:
                case (byte)RecordedFunctionID.ExitHack:
                    return true;
                default:
                    return false;
            }
        }

        public static void DeleteReplay(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                return;

            File.Delete(filePath);

            /* Delete also continuation files */
            FileInfo fi = new FileInfo(filePath);
            string dir = fi.DirectoryName;
            string fileName = fi.Name;
            if (fileName != null && fileName.StartsWith(GHConstants.ReplayFileNamePrefix))
            {
                bool isGZip = fileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
                bool isNormalZip = fileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && fileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
                bool isZip = isGZip || isNormalZip;
                string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
                int subLen = fileName.Length - GHConstants.ReplayFileNamePrefix.Length - GHConstants.ReplayFileNameSuffix.Length - (isZip ? usedZipSuffix.Length : 0);
                if (subLen > 0 && Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir);
                    if (files != null)
                    {
                        foreach (string file in files)
                        {
                            if (file != null)
                            {
                                string contStart = GHConstants.ReplayContinuationFileNamePrefix + fileName.Substring(GHConstants.ReplayFileNamePrefix.Length, subLen);
                                FileInfo contFI = new FileInfo(file);
                                if (contFI != null && contFI.Name != null)
                                {
                                    /* Continuation files of the same kind go with the main file: zipped ones with a zipped file, unzipped ones with an unzipped file */
                                    bool sameKind = isZip ? file.EndsWith(usedZipSuffix) : file.EndsWith(GHConstants.ReplayFileNameSuffix);
                                    if (contFI.Name.StartsWith(contStart) && sameKind && File.Exists(file))
                                    {
                                        File.Delete(file);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public static string GetReplayFileName(ulong versionCode, long timeStampInBinary, int contNumber, string playerName, int firstTurn, bool newFormat)
        {
            return (contNumber > 0 ? GHConstants.ReplayContinuationFileNamePrefix : GHConstants.ReplayFileNamePrefix)
                + (playerName != null ? playerName + "-" : "")
                + (firstTurn >= 0 ? "T" + firstTurn + "-" : "")
                + (newFormat ? AppUtils.VersionNumberToFileNameSuffix(versionCode) : versionCode.ToString())
                + GHConstants.ReplayFileNameMiddleDivisor + (newFormat ? ((ulong)timeStampInBinary).ToString() : timeStampInBinary.ToString())
                + (contNumber > 0 ? (GHConstants.ReplayFileContinuationNumberDivisor + contNumber.ToString()) : "")
                + GHConstants.ReplayFileNameSuffix;
        }

        public static bool ValidateReplayFile(string replayFileName, out string out_str)
        {
            if (string.IsNullOrWhiteSpace(replayFileName))
            {
                out_str = "File name is null or whitespace.";
                return false;
            }

            if (!File.Exists(replayFileName))
            {
                out_str = "File " + replayFileName + " does not exist.";
                return false;
            }

            bool res = false;
            bool isGZip = replayFileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
            bool isNormalZip = replayFileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);

            try
            {
                using (FileStream fs = File.OpenRead(replayFileName))
                {
                    Stream dataStream = fs;
                    ZipArchive ziparch = null;

                    try
                    {
                        if (isGZip)
                        {
                            dataStream = new GZipStream(fs, CompressionMode.Decompress);
                        }
                        else if (isNormalZip)
                        {
                            ziparch = new ZipArchive(fs, ZipArchiveMode.Read);
                            if (ziparch.Entries.Count > 0)
                            {
                                dataStream = ziparch.Entries[0].Open();
                            }
                            else
                            {
                                throw new Exception("Zip archive is empty.");
                            }
                        }

                        using (BinaryReader br = new BinaryReader(dataStream, Encoding.UTF8, true))
                        {
                            /* Header */
                            ulong verno = br.ReadUInt64();
                            ulong replaycompat = br.ReadUInt64();

                            bool isValid = GHReplayFiles.IsReplayVersionCompatible(GHVersionNumber, GHReplayCompatibility, verno, replaycompat);
                            res = isValid;
                            out_str = isValid ? "Replay is valid." : "Replay " + replayFileName + " has invalid version: " + verno + ", replay compatibility: " + replaycompat + " vs the app's " + GHVersionNumber + ", replay compatibility: " + GHReplayCompatibility;
                        }
                    }
                    finally
                    {
                        if (isGZip && dataStream != null && dataStream != fs)
                            dataStream.Dispose();
                        if (ziparch != null)
                            ziparch.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                out_str = ex.Message;
            }

            return res;
        }

        /* The recording state a game hands to the game that restarts it in place, so that the
           restarted session continues the same replay */
        public sealed class ReplayRestartHandover
        {
            public long TimeStampBinary;
            public int Continuation;
            public string PlayerName;
            public int FirstTurn;
        }

        private static readonly object _replayRestartHandoverLock = new object();
        private static ReplayRestartHandover _replayRestartHandover = null;

        public static void OfferReplayRestartHandover(ReplayRestartHandover handover)
        {
            lock (_replayRestartHandoverLock)
            {
                _replayRestartHandover = handover;
            }
        }

        /* Returns the pending hand-off, or null, and clears it */
        public static ReplayRestartHandover TakeReplayRestartHandover()
        {
            lock (_replayRestartHandoverLock)
            {
                ReplayRestartHandover handover = _replayRestartHandover;
                _replayRestartHandover = null;
                return handover;
            }
        }

        public static void ClearReplayRestartHandover()
        {
            lock (_replayRestartHandoverLock)
            {
                _replayRestartHandover = null;
            }
        }

        private static readonly object _replayLock = new object();
        private static bool _stopReplay = false;
        private static readonly ManualResetEventSlim _replayStoppedEvent = new ManualResetEventSlim(false);
        private static bool _pauseReplay = false;
        private static bool _replayRestarted = false;
        private static double _replaySpeed = 1.0;
        private static int _replayGotoTurn = -1;
        private static int _originalReplayTurn = -1;
        private static int _replayTurn = -1;
        private static int _startSearchReplayTurn = -1;
        private static string _replayRealTime = null;
        private static string _replaySearchRegexString = null;
        private static Regex _replayRegex = null;

        public static bool StopReplay { get { lock (_replayLock) { return _stopReplay; } } set { lock (_replayLock) { _stopReplay = value; if (value) _replayStoppedEvent.Set(); else _replayStoppedEvent.Reset(); } } }
        public static bool PauseReplay { get { lock (_replayLock) { return _pauseReplay; } } set { lock (_replayLock) { _pauseReplay = value; } } }
        public static double ReplaySpeed { get { lock (_replayLock) { return _replaySpeed == 0.0 ? 1.0 : _replaySpeed; } } set { lock (_replayLock) { _replaySpeed = value; } } }
        public static int GoToTurn { get { lock (_replayLock) { return _replayGotoTurn; } } set { lock (_replayLock) { _replayGotoTurn = value; if (value == -1) _originalReplayTurn = -1; else _originalReplayTurn = _replayTurn; } } }
        public static int OriginalReplayTurn { get { lock (_replayLock) { return _originalReplayTurn; } } }
        public static int ReplayTurn { get { lock (_replayLock) { return _replayTurn; } } set { lock (_replayLock) { _replayTurn = value; } } }
        public static string ReplayRealTime { get { lock (_replayLock) { return _replayRealTime; } } set { lock (_replayLock) { _replayRealTime = value; } } }
        public static string ReplaySearchRegexString { get { lock (_replayLock) { return _replaySearchRegexString; } } set { lock (_replayLock) { _replaySearchRegexString = value; if (value == null) { _startSearchReplayTurn = -1; _replayRegex = null; } else { _startSearchReplayTurn = _replayTurn; _replayRegex = new Regex(_replaySearchRegexString); } } } }
        public static int StartSearchReplayTurn { get { lock (_replayLock) { return _startSearchReplayTurn; } } }
        public static bool ReplayRestarted { get { lock (_replayLock) { return _replayRestarted; } } set { lock (_replayLock) { _replayRestarted = value; } } }

        public static bool IsReplaySearching { get { lock (_replayLock) { return _replayGotoTurn >= 0 || _replaySearchRegexString != null; } } }

        /* Waits for a replay delay of the given length; returns at once when the replay is stopped */
        public static void WaitReplayDelay(int milliseconds)
        {
            if (milliseconds > 0)
                _replayStoppedEvent.Wait(milliseconds);
        }

        public static bool ReplayShouldCallFunction
        {
            get
            {
                lock (_replayLock)
                {
                    //!IsReplaySearching || (GoToTurn >= 0 && ReplayTurn >= GoToTurn - 1)
                    return !(_replayGotoTurn >= 0 || _replaySearchRegexString != null) || (_replayGotoTurn >= 0 && _replayTurn >= _replayGotoTurn - 1);
                }
            }
        }

        /* Menus, prompts and popups show, wait and hide; a search skips the wait, so the hide
           could overtake the show and leave them on screen. They are not shown while searching */
        public static bool ReplayShouldShowPrompt { get { return !IsReplaySearching; } }

        /* Replayed input records (the recorded player being prompted for a command) since
           the app started; monotonic */
        private static long _replayInputRecordCount = 0;
        public static long ReplayInputRecordCount { get { return Interlocked.Read(ref _replayInputRecordCount); } }

        public static void ResetReplay()
        {
            lock (_replayLock)
            {
                _stopReplay = false;
                _pauseReplay = false;
                _replaySpeed = 1.0;
                _replayGotoTurn = -1;
                _originalReplayTurn = -1;
                _replayTurn = -1;
                _replayRealTime = null;
                _replaySearchRegexString = null;
                _startSearchReplayTurn = -1;
                _replayRestarted = false;
            }
        }

        /* Called from GHGame thread! */
        /* The replay of the session that restarted a session ending at exitTimeBinary on lastTurn,
           among the files in directory, or null */
        private static string FindNextReplaySessionFile(string directory, string playerName, ulong versionNumber, string compressionSuffix, long exitTimeBinary, int lastTurn)
        {
            try
            {
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return null;
                return GHReplayFiles.FindNextSessionFile(Directory.GetFiles(directory), playerName,
                    AppUtils.VersionNumberToFileNameSuffix(versionNumber), compressionSuffix, exitTimeBinary, lastTurn);
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog("FindNextReplaySessionFile: " + ex.Message);
                return null;
            }
        }

        public static PlayReplayResult PlayReplay(GHGame game, string replayFileName)
        {
            if (game == null)
                return PlayReplayResult.GameIsNull;
            if (string.IsNullOrWhiteSpace(replayFileName))
                return PlayReplayResult.FilePathIsNullOrEmpty;

            string knownPlayerName = null;
            int knownFirstTurn = -1;
            bool exitHackCalled = false;
            bool isGZip = replayFileName.Length > GHConstants.ReplayGZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayGZipFileNameSuffix);
            bool isNormalZip = replayFileName.Length > GHConstants.ReplayZipFileNameSuffix.Length && replayFileName.EndsWith(GHConstants.ReplayZipFileNameSuffix);
            bool isZip = isGZip || isNormalZip;
            string usedZipSuffix = isGZip ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix;
            bool contnextfile = false;
            string rawFileName = replayFileName;
            bool restartReplay = false;
            bool glyphTablePreloadChecked = false;
            int[] preloadedGlyph2Tile = null;
            byte[] preloadedGlyphTileFlags = null;
            string replayPath = Path.GetDirectoryName(replayFileName);
            if (string.IsNullOrEmpty(replayPath))
                replayPath = Path.Combine(GHPath, GHConstants.ReplayDirectory);

            do
            {
                if (restartReplay)
                {
                    restartReplay = false;
                    rawFileName = replayFileName;
                    ReplayTurn = 0;
                    GoToTurn = GoToTurn; /* Reset original replay turn */
                    ReplayRestarted = true;
                    game?.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.CloseAllDialogs));
                    game?.RequestQueue.Enqueue(new GHRequest(game, GHRequestType.RestartReplay));
                    return PlayReplayResult.Restarting;
                }

                if (string.IsNullOrWhiteSpace(rawFileName))
                    break;

                if (!File.Exists(rawFileName))
                {
                    if (!exitHackCalled)
                        game.ClientCallback_ExitHack(0);
                    return PlayReplayResult.FileDoesNotExist;
                }

                string usedReplayFileName = rawFileName;
                string origRawFileName = rawFileName;

                if (isZip && rawFileName.Length > usedZipSuffix.Length)
                {
                    string unZippedFileName = rawFileName.Substring(0, rawFileName.Length - usedZipSuffix.Length);
                    try
                    {
                        if (File.Exists(unZippedFileName))
                            File.Delete(unZippedFileName);

                        if (isGZip)
                        {
                            using (FileStream compressedFileStream = File.Open(rawFileName, FileMode.Open))
                            {
                                using (FileStream outputFileStream = File.Create(unZippedFileName))
                                {
                                    using (var decompressor = new GZipStream(compressedFileStream, CompressionMode.Decompress))
                                    {
                                        decompressor.CopyTo(outputFileStream);
                                    }
                                }
                            }
                        }
                        else
                        {
                            using (ZipArchive ziparch = ZipFile.OpenRead(rawFileName))
                            {
                                string dir = Path.GetDirectoryName(rawFileName);
                                ziparch.ExtractToDirectory(string.IsNullOrWhiteSpace(dir) ? "." : dir);
                            }
                        }

                        if (File.Exists(unZippedFileName))
                        {
                            usedReplayFileName = unZippedFileName;
                        }
                    }
                    catch (Exception ex)
                    {
                        MaybeWriteGHLog(ex.Message);
                        if (!exitHackCalled)
                            game.ClientCallback_ExitHack(0);
                        if (File.Exists(unZippedFileName))
                            File.Delete(unZippedFileName);
                        return PlayReplayResult.Error;
                    }
                }

                contnextfile = false;
                byte prevcmd_byte = 0;
                byte currcmd_byte = 0;
                try
                {
                    _soundSourceIdDictionary.Clear();
                    using (FileStream fs = File.OpenRead(usedReplayFileName))
                    {
                        if (fs != null)
                        {
                            using (BinaryReader br = new BinaryReader(fs))
                            {
                                /* Header */
                                ulong verno = br.ReadUInt64();
                                ulong replaycompat = br.ReadUInt64();

                                bool isValid = GHReplayFiles.IsReplayVersionCompatible(GHVersionNumber, GHReplayCompatibility, verno, replaycompat);

                                if (isValid)
                                {
                                    /* Read the rest of the header */
                                    ulong date = br.ReadUInt64();
                                    string plname = br.ReadString();
                                    bool wizmode = br.ReadBoolean();
                                    bool modernmode = br.ReadBoolean();
                                    bool casualmode = br.ReadBoolean();
                                    int replayType = br.ReadInt32();
                                    int platformType = br.ReadInt32();
                                    ulong versionFlags = br.ReadUInt64();
                                    ulong flags2 = br.ReadUInt64();

                                    GamePage gamePage = game.ActiveGamePage;
                                    if (gamePage != null)
                                    {
                                        gamePage.EnableWizardMode = wizmode;
                                        gamePage.EnableModernMode = modernmode;
                                        gamePage.EnableCasualMode = casualmode;
                                    }

                                    /* A file that does not start with its glyph table, such as a session restarted after a save,
                                       takes the first table found later in it, which belongs to the same game */
                                    if (!glyphTablePreloadChecked)
                                    {
                                        glyphTablePreloadChecked = true;
                                        long recordStart = fs.Position;
                                        if (!GHReplayFiles.IsGlyphTableRecordAt(fs, recordStart))
                                            GHReplayFiles.TryFindGlyphTableRecord(fs, recordStart, out preloadedGlyph2Tile, out preloadedGlyphTileFlags);
                                        fs.Position = recordStart;
                                    }

                                    byte cmd_byte = 0;
                                    int cmd;
                                    bool breakwhile;
                                    ulong time;
                                    do
                                    {
                                        breakwhile = false;
                                        time = 0UL;
                                        prevcmd_byte = cmd_byte;
                                        cmd_byte = br.ReadByte();
                                        currcmd_byte = cmd_byte;
                                        cmd = (int)cmd_byte;
                                        if (IsTimeStampedFunctionCall(cmd_byte))
                                            time = br.ReadUInt64(); /* Time is only for input functions */

                                        do
                                        {
                                            if (StopReplay)
                                            {
                                                /* Quitting silences the game at once, from the replay thread that plays its sounds */
                                                FmodService?.ReleaseAllGameSoundInstances();
                                                cmd = (int)RecordedFunctionID.EndOfFile;
                                                break;
                                            }
                                            else if (PauseReplay && !IsReplaySearching)
                                                Thread.Sleep(GHConstants.PollingInterval);
                                        }
                                        while (PauseReplay && !IsReplaySearching);

                                        switch (cmd)
                                        {
                                            case (int)RecordedFunctionID.EndOfFile:
                                                breakwhile = true;
                                                break;
                                            case (int)RecordedFunctionID.ContinueToNextFile:
                                                {
                                                    ulong nextfile_versionnumber = br.ReadUInt64();
                                                    long nextfile_timestamp = br.ReadInt64();
                                                    string nextfile_config_string = br.ReadInt32() == 0 ? null : br.ReadString(); /* unused */
                                                    int nextfile_replay_continuation = br.ReadInt32();
                                                    rawFileName = Path.Combine(replayPath, GetReplayFileName(nextfile_versionnumber, nextfile_timestamp, nextfile_replay_continuation, knownPlayerName, knownFirstTurn, true));
                                                    if (isZip)
                                                        rawFileName += usedZipSuffix;
                                                    for (int i = 0; i < 8; i++) /* Support for various other name formats */
                                                    {
                                                        if (File.Exists(rawFileName))
                                                            break;
                                                        rawFileName = Path.Combine(replayPath, GetReplayFileName(nextfile_versionnumber, nextfile_timestamp, nextfile_replay_continuation, (i & 1) != 0 ? null : knownPlayerName, (i & 2) != 0 ? -1 : knownFirstTurn, (i & 4) == 0));
                                                        if (isZip)
                                                            rawFileName += usedZipSuffix;
                                                    }
                                                    contnextfile = true;
                                                    breakwhile = true;
                                                }
                                                break;
                                            case (int)RecordedFunctionID.InitializeWindows:
                                                {
                                                    int gl2ti_sz = br.ReadInt32();
                                                    int[] gl2ti = new int[gl2ti_sz];
                                                    for (int j = 0; j < gl2ti_sz; j++)
                                                        gl2ti[j] = br.ReadInt32();

                                                    int gltifl_sz = br.ReadInt32();
                                                    byte[] gltifl = new byte[gltifl_sz];
                                                    for (int j = 0; j < gltifl_sz; j++)
                                                        gltifl[j] = br.ReadByte();

                                                    if (gl2ti.Length == 0 && preloadedGlyph2Tile != null && preloadedGlyphTileFlags != null)
                                                    {
                                                        gl2ti = preloadedGlyph2Tile;
                                                        gltifl = preloadedGlyphTileFlags;
                                                        preloadedGlyph2Tile = null;
                                                        preloadedGlyphTileFlags = null;
                                                    }

                                                    int ti2an_sz = br.ReadInt32();
                                                    short[] ti2an = new short[ti2an_sz];
                                                    for (int j = 0; j < ti2an_sz; j++)
                                                        ti2an[j] = br.ReadInt16();

                                                    int ti2en_sz = br.ReadInt32();
                                                    short[] ti2en = new short[ti2en_sz];
                                                    for (int j = 0; j < ti2en_sz; j++)
                                                        ti2en[j] = br.ReadInt16();

                                                    int ti2ad_sz = br.ReadInt32();
                                                    short[] ti2ad = new short[ti2ad_sz];
                                                    for (int j = 0; j < ti2ad_sz; j++)
                                                        ti2ad[j] = br.ReadInt16();

                                                    int anoff_sz = br.ReadInt32();
                                                    int[] anoff = new int[anoff_sz];
                                                    for (int j = 0; j < anoff_sz; j++)
                                                        anoff[j] = br.ReadInt32();

                                                    int enoff_sz = br.ReadInt32();
                                                    int[] enoff = new int[enoff_sz];
                                                    for (int j = 0; j < enoff_sz; j++)
                                                        enoff[j] = br.ReadInt32();

                                                    int reoff_sz = br.ReadInt32();
                                                    int[] reoff = new int[reoff_sz];
                                                    for (int j = 0; j < reoff_sz; j++)
                                                        reoff[j] = br.ReadInt32();

                                                    int nosheets = br.ReadInt32();
                                                    int notiles = br.ReadInt32();

                                                    int tilesperrow_sz = br.ReadInt32();
                                                    int[] tilesperrow = new int[tilesperrow_sz];
                                                    for (int j = 0; j < tilesperrow_sz; j++)
                                                        tilesperrow[j] = br.ReadInt32();

                                                    int animoff = 0;
                                                    int enloff = 0;
                                                    int reploff = 0;
                                                    int general_tile_off = 0;
                                                    int hit_tile_off = 0;
                                                    int ui_tile_off = 0;
                                                    int spell_tile_off = 0;
                                                    int skill_tile_off = 0;
                                                    int command_tile_off = 0;
                                                    int buff_tile_off = 0;
                                                    int cursor_off = 0;

                                                    if ((versionFlags & (ulong)ReplayVersionFlags.HasOffsetData) != 0)
                                                    {
                                                        animoff = br.ReadInt32();
                                                        enloff = br.ReadInt32();
                                                        reploff = br.ReadInt32();
                                                        general_tile_off = br.ReadInt32();
                                                        hit_tile_off = br.ReadInt32();
                                                        ui_tile_off = br.ReadInt32();
                                                        spell_tile_off = br.ReadInt32();
                                                        skill_tile_off = br.ReadInt32();
                                                        command_tile_off = br.ReadInt32();
                                                        buff_tile_off = br.ReadInt32();
                                                        cursor_off = br.ReadInt32();
                                                    }
                                                    lock (Glyph2TileLock)
                                                    {
                                                        if (gl2ti.Length > 0)
                                                            Glyph2Tile = gl2ti;
                                                        if (gltifl.Length > 0)
                                                            GlyphTileFlags = gltifl;
                                                        Tile2Animation = ti2an;
                                                        Tile2Enlargement = ti2en;
                                                        Tile2Autodraw = ti2ad;
                                                        AnimationOffsets = anoff;
                                                        EnlargementOffsets = enoff;
                                                        ReplacementOffsets = reoff;
                                                        UsedTileSheets = nosheets;
                                                        TotalTiles = notiles;
                                                        //for (int j = 0; j < tilesperrow_sz; j++)
                                                        //    TilesPerRow[j] = tilesperrow[j];
                                                        if ((versionFlags & (ulong)ReplayVersionFlags.HasOffsetData) != 0)
                                                        {
                                                            AnimationOff = animoff;
                                                            EnlargementOff = enloff;
                                                            ReplacementOff = reploff;
                                                            GeneralTileOff = general_tile_off;
                                                            HitTileOff = hit_tile_off;
                                                            UITileOff = ui_tile_off;
                                                            SpellTileOff = spell_tile_off;
                                                            SkillTileOff = skill_tile_off;
                                                            CommandTileOff = command_tile_off;
                                                            BuffTileOff = buff_tile_off;
                                                            CursorOff = cursor_off;
                                                        }
                                                        AdjustReplayTiles(verno, false);
                                                        gl2ti = Glyph2Tile;
                                                        gltifl = GlyphTileFlags;
                                                        ti2an = Tile2Animation;
                                                    }
                                                    unsafe
                                                    {
                                                        /* No glyph table yet when the file carries none before its first glyph */
                                                        if (gl2ti != null && gltifl != null)
                                                        {
                                                            fixed (int* p1 = gl2ti)
                                                            {
                                                                IntPtr ptr_gl2ti = (IntPtr)p1;
                                                                fixed (byte* p2 = gltifl)
                                                                {
                                                                    IntPtr ptr_gltifl = (IntPtr)p2;
                                                                    GnollHackService.SetGlyphArrays(ptr_gl2ti, gl2ti.Length, ptr_gltifl, gltifl.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                                }
                                                            }
                                                        }
                                                        if (ti2an != null)
                                                        {
                                                            fixed (short* p3 = ti2an)
                                                            {
                                                                IntPtr ptr_ti2an = (IntPtr)p3;
                                                                GnollHackService.SetTile2AnimationArray(ptr_ti2an, ti2an.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                            }
                                                        }
                                                    }
                                                    game.ClientCallback_InitWindows();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.CreateWindow:
                                                {
                                                    int wintype = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    byte dataflags = br.ReadByte();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr objdata_ptr = (IntPtr)objdata_byte_ptr;

                                                            int otypdata_size = br.ReadInt32();
                                                            byte[] otypdata_bytes = br.ReadBytes(otypdata_size);
                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;
                                                                game.ClientCallback_CreateGHWindow(wintype, style, glyph, dataflags, objdata_ptr, otypdata_ptr);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DestroyWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    game.ClientCallback_DestroyGHWindow(winHandle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClearWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    game.ClientCallback_ClearGHWindow(winHandle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayWindow:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    byte blocking = br.ReadByte();
                                                    game.ClientCallback_DisplayGHWindow(winHandle, blocking);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ExitWindows:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_ExitWindows(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayerSelection:
                                                {
                                                    game.ClientCallback_PlayerSelection();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.Curs:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    game.ClientCallback_Curs(winHandle, x, y);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PrintGlyph:
                                                {
                                                    int winHandle = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    int bkglyph = br.ReadInt32();
                                                    int symbol = br.ReadInt32();
                                                    int ocolor = br.ReadInt32();
                                                    ulong special = br.ReadUInt64();
                                                    int layers_size = br.ReadInt32();
                                                    byte[] layers_bytes = br.ReadBytes(layers_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* layers_byte_ptr = layers_bytes)
                                                        {
                                                            IntPtr layers_ptr = (IntPtr)layers_byte_ptr;
                                                            game.ClientCallback_PrintGlyph(winHandle, x, y, glyph, bkglyph, symbol, ocolor, special, layers_ptr);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AskName:
                                                {
                                                    string modeName = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string modeDescription = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string chName = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.Replay_AskName(modeName, modeDescription, chName);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetEvent:
                                                {
                                                    /* No function call in replay */
                                                    //game.ClientCallback_get_nh_event();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayGetEventDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetChar:
                                                {
                                                    int res = br.ReadInt32();
                                                    Interlocked.Increment(ref _replayInputRecordCount);
                                                    /* No function call in replay */
                                                    //game.ClientCallback_nhgetch();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PosKey:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int mod = br.ReadInt32();
                                                    int res = br.ReadInt32();
                                                    Interlocked.Increment(ref _replayInputRecordCount);
                                                    /* No function call in replay */
                                                    //game.ClientCallback_nh_poskey();
                                                    if (!IsReplaySearching)
                                                        WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / ReplaySpeed));
                                                }
                                                break;
                                            case (int)RecordedFunctionID.YnFunction:
                                                {
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string question = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string responses = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string def = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string descriptions = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string introline = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    ulong ynflags = br.ReadUInt64();
                                                    int res = br.ReadInt32();
                                                    CheckReplaySearchMatch(question);
                                                    if (ReplayShouldShowPrompt)
                                                        game.ClientCallback_YnFunction(style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClipAround:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    byte force = br.ReadByte();
                                                    game.ClientCallback_Cliparound(x, y, force);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.RawPrint:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_RawPrint(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.RawPrintBold:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_RawPrintBold(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutStrEx:
                                                {
                                                    int win_id = br.ReadInt32();
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attributes = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int append = br.ReadInt32();
                                                    CheckReplaySearchMatch(str);
                                                    game.ClientCallback_PutStrEx(win_id, str, attributes, color, append);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutStrEx2:
                                                {
                                                    int win_id = br.ReadInt32();
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    //int len = str.Length + 1;
                                                    int attr_len = br.ReadInt32();
                                                    byte[] attributes_bytes = attr_len == 0 ? null : br.ReadBytes(attr_len);
                                                    int color_len = br.ReadInt32();
                                                    byte[] colors_bytes = color_len == 0 ? null : br.ReadBytes(color_len);
                                                    int attributes = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int append = br.ReadInt32();
                                                    CheckReplaySearchMatch(str);
                                                    unsafe
                                                    {
                                                        fixed (byte* attributes_byte_ptr = attributes_bytes)
                                                        {
                                                            IntPtr attributes_ptr = (IntPtr)attributes_byte_ptr;
                                                            fixed (byte* colors_byte_ptr = colors_bytes)
                                                            {
                                                                IntPtr colors_ptr = (IntPtr)colors_byte_ptr;
                                                                game.ClientCallback_PutStrEx2(win_id, str, attributes_ptr, colors_ptr, attributes, color, append);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutput:
                                                {
                                                    //game.ClientCallback_DelayOutput();
                                                    double speed = ReplaySpeed;
                                                    //if (speed == 0.0)
                                                    //    speed = 1.0;
                                                    int used_ms = (int)((double)GHConstants.DelayOutputDurationInMilliseconds / speed);
                                                    if (used_ms > 0)
                                                        game.ClientCallback_DelayOutputMilliseconds(used_ms);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutputMilliseconds:
                                                {
                                                    int ms = br.ReadInt32();
                                                    double speed = ReplaySpeed;
                                                    //if (speed == 0.0) 
                                                    //    speed = 1.0;
                                                    int used_ms = (int)((double)ms / speed);
                                                    if (used_ms > 0)
                                                        game.ClientCallback_DelayOutputMilliseconds(used_ms);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DelayOutputIntervals:
                                                {
                                                    int i = br.ReadInt32();
                                                    game.ClientCallback_DelayOutputIntervals(i);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PreferenceUpdate:
                                                {
                                                    string str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_PreferenceUpdate(str);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusInit:
                                                {
                                                    int reassessment = br.ReadInt32();
                                                    game.ClientCallback_StatusInit(reassessment);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusFinish:
                                                {
                                                    game.ClientCallback_StatusFinish();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusEnable:
                                                {
                                                    int fieldidx = br.ReadInt32();
                                                    string nm = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string fmt = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    byte enable = br.ReadByte();
                                                    game.ClientCallback_StatusEnable(fieldidx, nm, fmt, enable);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StatusUpdate:
                                                {
                                                    int fieldidx = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    long condbits = br.ReadInt64();
                                                    int cng = br.ReadInt32();
                                                    int percent = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int condlen = br.ReadInt32();
                                                    short[] condcolors = new short[condlen];
                                                    for (int i = 0; i < condlen; i++)
                                                        condcolors[i] = br.ReadInt16();

                                                    if (fieldidx == (int)NhStatusFields.BL_TIME && !string.IsNullOrWhiteSpace(text) && int.TryParse(text.Trim(), out int curTurn))
                                                    {
                                                        ReplayTurn = curTurn;
                                                        if (knownFirstTurn == -1)
                                                            knownFirstTurn = curTurn;
                                                    }
                                                    else if (fieldidx == (int)NhStatusFields.BL_REALTIME && !string.IsNullOrWhiteSpace(text))
                                                    {
                                                        ReplayRealTime = text;
                                                    }
                                                    if (GoToTurn >= 0)
                                                    {
                                                        if (ReplayTurn >= GoToTurn && GoToTurn >= OriginalReplayTurn) /* Was searching for a túrn in the future */
                                                            GoToTurn = -1;
                                                        else if (GoToTurn < OriginalReplayTurn)
                                                        {
                                                            restartReplay = true;
                                                            breakwhile = true;
                                                        }
                                                    }
                                                    if (ReplaySearchRegexString != null && ReplayRestarted && ReplayTurn >= StartSearchReplayTurn)
                                                    {
                                                        string txt = ReplaySearchRegexString;
                                                        ReplaySearchRegexString = null;
                                                        ReplayRestarted = false;
                                                        game.ClientCallback_DisplayScreenText("No Match", "", txt, 0, (int)MenuItemAttributes.None, (int)NhColor.CLR_RED, 0);
                                                    }

                                                    unsafe
                                                    {
                                                        fixed (short* p = condcolors)
                                                        {
                                                            IntPtr condcolorptr = (IntPtr)p;
                                                            game.ClientCallback_StatusUpdate(fieldidx, text, condbits, cng, percent, color, condcolorptr);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetMsgHistory:
                                                {
                                                    //game.GetMsgHistory();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PutMsgHistory:
                                                {
                                                    string msg = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    //int len = msg.Length + 1;
                                                    int attr_len = br.ReadInt32();
                                                    byte[] attributes_bytes = attr_len == 0 ? null : br.ReadBytes(attr_len);
                                                    int color_len = br.ReadInt32();
                                                    byte[] colors_bytes = color_len == 0 ? null : br.ReadBytes(color_len);
                                                    byte is_restoring = br.ReadByte();
                                                    unsafe
                                                    {
                                                        fixed (byte* attributes_byte_ptr = attributes_bytes)
                                                        {
                                                            IntPtr attributes_ptr = attributes_bytes == null ? IntPtr.Zero : (IntPtr)attributes_byte_ptr;
                                                            fixed (byte* colors_byte_ptr = colors_bytes)
                                                            {
                                                                IntPtr colors_ptr = colors_bytes == null ? IntPtr.Zero : (IntPtr)colors_byte_ptr;
                                                                game.ClientCallback_PutMsgHistory(msg, attributes_ptr, colors_ptr, is_restoring);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StartMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    ulong mflags = br.ReadUInt64();
                                                    game.ClientCallback_StartMenu(winid, style, glyph, mflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddExtendedMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    long identifier = br.ReadInt64();
                                                    char accel = br.ReadChar();
                                                    char groupaccel = br.ReadChar();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    byte presel = br.ReadByte();
                                                    int maxcount = br.ReadInt32();
                                                    ulong oid = br.ReadUInt64();
                                                    ulong mid = br.ReadUInt64();
                                                    char headingaccel = br.ReadChar();
                                                    char special_mark = br.ReadChar();
                                                    ulong menuflags = br.ReadUInt64();
                                                    byte dataflags = br.ReadByte();
                                                    int style = br.ReadInt32();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);
                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr otmpdata_ptr = (IntPtr)objdata_byte_ptr;

                                                            int otypdata_size = br.ReadInt32();
                                                            byte[] otypdata_bytes = br.ReadBytes(otypdata_size);
                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;

                                                                int attrs_size = br.ReadInt32();
                                                                byte[] attrs_bytes = attrs_size > 0 ? br.ReadBytes(attrs_size) : null;
                                                                fixed (byte* attrs_byte_ptr = attrs_bytes)
                                                                {
                                                                    IntPtr attrs_ptr = attrs_bytes == null ? IntPtr.Zero : (IntPtr)attrs_byte_ptr;

                                                                    int colors_size = br.ReadInt32();
                                                                    byte[] colors_bytes = colors_size > 0 ? br.ReadBytes(colors_size) : null;
                                                                    fixed (byte* colors_byte_ptr = colors_bytes)
                                                                    {
                                                                        IntPtr colors_ptr = colors_bytes == null ? IntPtr.Zero : (IntPtr)colors_byte_ptr;
                                                                        game.ClientCallback_AddExtendedMenu(winid, glyph, identifier, accel, groupaccel, attr, color, text, presel,
                                                                            maxcount, oid, mid, headingaccel, special_mark, menuflags, dataflags, style, otmpdata_ptr, otypdata_ptr, attrs_ptr, colors_ptr);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.EndMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    string prompt = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string subtitle = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_EndMenu(winid, prompt, subtitle);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SelectMenu:
                                                {
                                                    int winid = br.ReadInt32();
                                                    int how = br.ReadInt32();
                                                    int arrsize = br.ReadInt32();
                                                    for (int i = 0; i < arrsize; i++)
                                                        br.ReadInt64();
                                                    int listsize = br.ReadInt32();
                                                    int count = br.ReadInt32();
                                                    if (ReplayShouldShowPrompt)
                                                        game.Replay_SelectMenu(winid, how, count);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.FreeMemory:
                                                {
                                                    //game.ClientCallback_FreeMemory();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ReportPlayerName:
                                                {
                                                    string name = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    knownPlayerName = name;
                                                    //game.ClientCallback_ReportPlayerName(name);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ReportPlayTime:
                                                {
                                                    long timePassed = br.ReadInt64();
                                                    long currentPlayTime = br.ReadInt64();
                                                    //game.ClientCallback_ReportPlayTime(timePassed, currentPlayTime);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendObjectData:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();

                                                    int objdata_size = br.ReadInt32();
                                                    byte[] objdata_bytes = br.ReadBytes(objdata_size);

                                                    int cmdtype = br.ReadInt32();
                                                    int where = br.ReadInt32();

                                                    int otypdata_size = br.ReadInt32();
                                                    byte[] otypdata_bytes = br.ReadBytes(otypdata_size);

                                                    ulong oflags = br.ReadUInt64();

                                                    unsafe
                                                    {
                                                        fixed (byte* objdata_byte_ptr = objdata_bytes)
                                                        {
                                                            IntPtr otmp_ptr = (IntPtr)objdata_byte_ptr;

                                                            fixed (byte* otypdata_byte_ptr = otypdata_bytes)
                                                            {
                                                                IntPtr otypdata_ptr = (IntPtr)otypdata_byte_ptr;
                                                                game.ClientCallback_SendObjectData(x, y, otmp_ptr, cmdtype, where, otypdata_ptr, oflags);
                                                            }
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendMonsterData:
                                                {
                                                    int cmdtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();

                                                    int mondata_size = br.ReadInt32();
                                                    byte[] mondata_bytes = br.ReadBytes(mondata_size);

                                                    ulong oflags = br.ReadUInt64();

                                                    unsafe
                                                    {
                                                        fixed (byte* monster_data_byte_ptr = mondata_bytes)
                                                        {
                                                            IntPtr monster_data_ptr = (IntPtr)monster_data_byte_ptr;
                                                            game.ClientCallback_SendMonsterData(cmdtype, x, y, monster_data_ptr, oflags);
                                                        }
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SendEngravingData:
                                                {
                                                    int cmdtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    string engraving_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int etype = br.ReadInt32();
                                                    ulong eflags = br.ReadUInt64();
                                                    ulong gflags = br.ReadUInt64();

                                                    game.ClientCallback_SendEngravingData(cmdtype, x, y, engraving_text, etype, eflags, gflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.GetLine:
                                                {
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    string query = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string placeholder = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string linesuffix = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string introline = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string line = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    CheckReplaySearchMatch(query);
                                                    CheckReplaySearchMatch(line);
                                                    if (ReplayShouldShowPrompt)
                                                        game.Replay_GetLine(style, attr, color, query, placeholder, linesuffix, introline, IntPtr.Zero, line);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ClearContextMenu:
                                                {
                                                    game.ClientCallback_ClearContextMenu();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddContextMenu:
                                                {
                                                    int cmd_def_char = br.ReadInt32();
                                                    int cmd_cur_char = br.ReadInt32();
                                                    int style = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    string cmd_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string target_text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    game.ClientCallback_AddContextMenu(cmd_def_char, cmd_cur_char, style, glyph, cmd_text, target_text, attr, color);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UpdateStatusButton:
                                                {
                                                    int btncmd = br.ReadInt32();
                                                    int btn = br.ReadInt32();
                                                    int val = br.ReadInt32();
                                                    ulong bflags = br.ReadUInt64();
                                                    game.ClientCallback_UpdateStatusButton(btncmd, btn, val, bflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ToggleAnimationTimer:
                                                {
                                                    int timetype = br.ReadInt32();
                                                    int timerid = br.ReadInt32();
                                                    int state = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int layer = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    game.ClientCallback_ToggleAnimationTimer(timetype, timerid, state, x, y, layer, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayFloatingText:
                                                {
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayFloatingText(x, y, text, style, attr, color, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayScreenText:
                                                {
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string supertext = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string subtext = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayScreenText(text, supertext, subtext, style, attr, color, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayPopupText:
                                                {
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int style = br.ReadInt32();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    int glyph = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldShowPrompt)
                                                        game.ClientCallback_DisplayPopupText(text, title, style, attr, color, glyph, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DisplayGUIEffect:
                                                {
                                                    int style = br.ReadInt32();
                                                    int subtype = br.ReadInt32();
                                                    int x = br.ReadInt32();
                                                    int y = br.ReadInt32();
                                                    int x2 = br.ReadInt32();
                                                    int y2 = br.ReadInt32();
                                                    ulong tflags = br.ReadUInt64();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_DisplayGUIEffect(style, subtype, x, y, x2, y2, tflags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UpdateCursor:
                                                {
                                                    int style = br.ReadInt32();
                                                    int cursor_flags = br.ReadInt32();
                                                    int show_on_u = br.ReadInt32();
                                                    game.ClientCallback_UpdateCursor(style, cursor_flags, show_on_u);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayImmediateSound:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    int parameterNameArraySize = br.ReadInt32();
                                                    string[] parameterNames = new string[parameterNameArraySize];
                                                    for (int j = 0; j < parameterNameArraySize; j++)
                                                        parameterNames[j] = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int parameterValueArraySize = br.ReadInt32();
                                                    float[] parameterValues = new float[parameterValueArraySize];
                                                    for (int j = 0; j < parameterValueArraySize; j++)
                                                        parameterValues[j] = br.ReadSingle();
                                                    int arraysize = br.ReadInt32();
                                                    int sound_type = br.ReadInt32();
                                                    int play_group = br.ReadInt32();
                                                    uint dialogue_mid = br.ReadUInt32();
                                                    uint play_flags = br.ReadUInt32();
                                                    if (ReplayShouldCallFunction)
                                                        game.ClientCallback_PlayImmediateSound(ghsound, eventPath, bankid, eventVolume, soundVolume, parameterNames, parameterValues,
                                                        arraysize, sound_type, play_group, dialogue_mid, play_flags);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayMusic:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayMusic(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayLevelAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayLevelAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayEnvironmentAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayEnvironmentAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayOccupationAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayOccupationAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.PlayEffectAmbient:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_PlayEffectAmbient(ghsound, eventPath, bankid, eventVolume, soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SetEffectAmbientVolume:
                                                {
                                                    double soundVolume = br.ReadDouble();
                                                    game.ClientCallback_SetEffectAmbientVolume(soundVolume);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.AddAmbientSound:
                                                {
                                                    int ghsound = br.ReadInt32();
                                                    string eventPath = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int bankid = br.ReadInt32();
                                                    double eventVolume = br.ReadDouble();
                                                    double soundVolume = br.ReadDouble();
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    int origRes = br.ReadInt32();
                                                    ulong soundSourceId;
                                                    int res = game.ClientCallback_AddAmbientSound(ghsound, eventPath, bankid, eventVolume, soundVolume, out soundSourceId);
                                                    _soundSourceIdDictionary.Add(origSoundSourceId, soundSourceId);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.DeleteAmbientSound:
                                                {
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    int res = br.ReadInt32();
                                                    if (_soundSourceIdDictionary.TryGetValue(origSoundSourceId, out ulong soundSourceId))
                                                    {
                                                        res = game.ClientCallback_DeleteAmbientSound(soundSourceId);
                                                        _soundSourceIdDictionary.Remove(origSoundSourceId);
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.SetAmbientSoundVolume:
                                                {
                                                    ulong origSoundSourceId = br.ReadUInt64();
                                                    double soundVolume = br.ReadDouble();
                                                    int res = br.ReadInt32();
                                                    if (_soundSourceIdDictionary.TryGetValue(origSoundSourceId, out ulong soundSourceId))
                                                    {
                                                        res = game.ClientCallback_SetAmbientSoundVolume(soundSourceId, soundVolume);
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.StopAllSounds:
                                                {
                                                    uint stop_flags = br.ReadUInt32();
                                                    uint dialogue_mid = br.ReadUInt32();
                                                    int res = br.ReadInt32();
                                                    res = game.ClientCallback_StopAllSounds(stop_flags, dialogue_mid);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.IssueGuiCommand:
                                                {
                                                    int cmd_id = br.ReadInt32();
                                                    switch (cmd_id)
                                                    {
                                                        case (int)gui_command_types.GUI_CMD_LOAD_GLYPHS:
                                                            int gl2ti_sz = br.ReadInt32();
                                                            int[] gl2ti = new int[gl2ti_sz];
                                                            for (int j = 0; j < gl2ti_sz; j++)
                                                                gl2ti[j] = br.ReadInt32();

                                                            int gltifl_sz = br.ReadInt32();
                                                            byte[] gltifl = new byte[gltifl_sz];
                                                            for (int j = 0; j < gltifl_sz; j++)
                                                                gltifl[j] = br.ReadByte();
                                                            lock (Glyph2TileLock)
                                                            {
                                                                Glyph2Tile = gl2ti;
                                                                GlyphTileFlags = gltifl;
                                                                AdjustReplayTiles(verno, true);
                                                                gl2ti = Glyph2Tile;
                                                                gltifl = GlyphTileFlags;
                                                            }
                                                            unsafe
                                                            {
                                                                fixed (int* p1 = gl2ti)
                                                                {
                                                                    IntPtr ptr_gl2ti = (IntPtr)p1;
                                                                    fixed (byte* p2 = gltifl)
                                                                    {
                                                                        IntPtr ptr_gltifl = (IntPtr)p2;
                                                                        GnollHackService.SetGlyphArrays(ptr_gl2ti, gl2ti.Length, ptr_gltifl, gltifl.Length); /* Need to initialize since the drawing routine uses the library table to do the animations */
                                                                    }
                                                                }
                                                            }
                                                            break;
                                                        default:
                                                            int cmd_param = br.ReadInt32();
                                                            int cmd_param2 = br.ReadInt32();
                                                            string cmd_str = br.ReadInt32() == 0 ? null : br.ReadString();
                                                            game.ClientCallback_IssueGuiCommand(cmd_id, cmd_param, cmd_param2, cmd_str);
                                                            break;
                                                    }
                                                }
                                                break;
                                            case (int)RecordedFunctionID.OutRip:
                                                {
                                                    int winid = br.ReadInt32();
                                                    string player_name = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int points = br.ReadInt32();
                                                    string killer = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string timestr = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    game.ClientCallback_OutRip(winid, player_name, points, killer, timestr);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.UIHasInput:
                                                {
                                                    int queueCount = br.ReadInt32();
                                                    //int res = game.ClientCallback_UIHasInput();
                                                }
                                                break;
                                            case (int)RecordedFunctionID.OpenSpecialView:
                                                {
                                                    int viewtype = br.ReadInt32();
                                                    string text = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    string title = br.ReadInt32() == 0 ? null : br.ReadString();
                                                    int attr = br.ReadInt32();
                                                    int color = br.ReadInt32();
                                                    //long time_stamp = br.ReadInt64();
                                                    game.ClientCallback_OpenSpecialView(viewtype, text, title, attr, color, 0);
                                                }
                                                break;
                                            case (int)RecordedFunctionID.ExitHack:
                                                {
                                                    int status = br.ReadInt32();
                                                    /* A session that ended in a restart after a save continues in the replay the restarted
                                                       session recorded, when that file is beside this one */
                                                    if (status == (int)exit_hack_types.EXITHACK_RESTART_EXISTING || status == (int)exit_hack_types.EXITHACK_RECOVER_NEW)
                                                    {
                                                        string nextSessionFile = FindNextReplaySessionFile(replayPath, knownPlayerName, verno, isZip ? usedZipSuffix : "", (long)time, ReplayTurn);
                                                        MaybeWriteGHLog("Replay restart at turn " + ReplayTurn + " (status " + status + ", player " + (knownPlayerName ?? "unknown") + "): "
                                                            + (nextSessionFile != null ? "continues in " + Path.GetFileName(nextSessionFile) : "no next session found in " + replayPath));
                                                        if (nextSessionFile != null)
                                                        {
                                                            rawFileName = nextSessionFile;
                                                            knownFirstTurn = -1; /* The next session's continuation files carry its own first turn */
                                                            contnextfile = true;
                                                            breakwhile = true;
                                                            break;
                                                        }
                                                    }
                                                    if (ReplaySearchRegexString != null)
                                                    {
                                                        restartReplay = true;
                                                        breakwhile = true;
                                                        break;
                                                    }
                                                    game.ClientCallback_ExitHack(0); //status  We do not restart the game upon ExitHack even if the player so does, so status is unused
                                                    exitHackCalled = true;
                                                }
                                                break;
                                            default:
                                                if (cmd <= 0 || cmd > (int)RecordedFunctionID.NumberOfFunctionCalls + 32)
                                                    breakwhile = true; /* error; quitting; otherwise, likely a new function call added in a newer game version */
                                                break;
                                        }
                                    } while (!breakwhile);
                                }
                                else
                                {
                                    if (!exitHackCalled)
                                        game.ClientCallback_ExitHack(2);
                                    MaybeWriteGHLog("Replay " + usedReplayFileName + " has invalid version: " + verno + ", replay compatibility: " + replaycompat + " vs the app's " + GHVersionNumber + ", replay compatibility: " + GHReplayCompatibility);
                                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                                    {
                                        File.Delete(usedReplayFileName);
                                    }
                                    return PlayReplayResult.InvalidVersion;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (!exitHackCalled)
                        game.ClientCallback_ExitHack(0);
                    MaybeWriteGHLog(currcmd_byte + ", " + prevcmd_byte + ": " + ex.Message);
                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                    {
                        File.Delete(usedReplayFileName);
                    }
                    return PlayReplayResult.Error;
                }
                try
                {
                    _soundSourceIdDictionary.Clear();
                    if (isZip && File.Exists(origRawFileName) && File.Exists(usedReplayFileName) && origRawFileName != usedReplayFileName)
                    {
                        File.Delete(usedReplayFileName);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog(ex.Message);
                }
                if (!contnextfile && ReplaySearchRegexString != null && !exitHackCalled)
                {
                    restartReplay = true;
                }
            }
            while (contnextfile || restartReplay);

            if (!exitHackCalled)
                game.ClientCallback_ExitHack(0);
            return PlayReplayResult.Success;
        }

        private static void CheckReplaySearchMatch(string str)
        {
            if (string.IsNullOrEmpty(str))
                return;

            lock (_replayLock)
            {
                if (_replayRegex != null)
                {
                    try
                    {
                        if (_replayRegex.IsMatch(str))
                        {
                            _replayRegex = null;
                            _replaySearchRegexString = null;
                            _startSearchReplayTurn = -1;
                            _replayRestarted = false;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                        _replayRegex = null;
                        _replaySearchRegexString = null;
                    }
                }
            }
        }

        struct TileOffset
        {
            public readonly int Position;
            public readonly int Amount;
            public TileOffset(int position, int amount)
            {
                Position = position;
                Amount = amount;
            }
        }

        struct TilesetAdjustment
        {
            public readonly ulong Version;
            public readonly List<TileOffset> Offsets;
            public TilesetAdjustment(ulong version, List<TileOffset> offsets)
            {
                Version = version;
                Offsets = offsets != null ? offsets : new List<TileOffset>();
            }
        }

        private static List<TilesetAdjustment> _tilesetAdjustments = new List<TilesetAdjustment>()
        {
            new TilesetAdjustment(
                0x04020035UL,
                new List<TileOffset>
                {
                    new TileOffset(1081, 3),
                    new TileOffset(1336, 1),
                }),
        };

        private static void AdjustReplayTiles(ulong replayVersion, bool g2tOnly)
        {
            try
            {
                foreach (TilesetAdjustment adjustment in _tilesetAdjustments)
                {
                    if (replayVersion < adjustment.Version)
                    {
                        foreach (TileOffset offset in adjustment.Offsets)
                        {
                            for (int i = 0; i < Glyph2Tile.Length; i++)
                                if (Glyph2Tile[i] >= offset.Position)
                                    Glyph2Tile[i] += offset.Amount;
                            /* GlyphTileFlags should work as is */
                            if (!g2tOnly)
                            {
                                short[] NewTile2Animation = new short[Tile2Animation.Length + offset.Amount];
                                short[] NewTile2Enlargement = new short[Tile2Enlargement.Length + offset.Amount];
                                short[] NewTile2Autodraw = new short[Tile2Autodraw.Length + offset.Amount];
                                Array.Copy(Tile2Animation, NewTile2Animation, Tile2Animation.Length);
                                Array.Copy(Tile2Enlargement, NewTile2Enlargement, Tile2Enlargement.Length);
                                Array.Copy(Tile2Autodraw, NewTile2Autodraw, Tile2Autodraw.Length);
                                for (int i = NewTile2Animation.Length - 1; i >= offset.Position + offset.Amount; i--)
                                {
                                    NewTile2Animation[i] = NewTile2Animation[i - offset.Amount];
                                    NewTile2Enlargement[i] = NewTile2Enlargement[i - offset.Amount];
                                    NewTile2Autodraw[i] = NewTile2Autodraw[i - offset.Amount];
                                }
                                for (int i = offset.Position + offset.Amount - 1; i >= offset.Position; i--)
                                {
                                    NewTile2Animation[i] = 0;
                                    NewTile2Enlargement[i] = 0;
                                    NewTile2Autodraw[i] = 0;
                                }
                                Tile2Animation = NewTile2Animation;
                                Tile2Enlargement = NewTile2Enlargement;
                                Tile2Autodraw = NewTile2Autodraw;
                            }
                        }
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
