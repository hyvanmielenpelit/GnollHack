using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Replay: recording the callbacks into replay files, with the file continuation and the restart handover,
       and pacing a replay that is being played. The playback itself is in GHApp.Replay.cs. */
    public sealed partial class GHGame
    {
        private void EndReplayFile()
        {
            if (IsRecording)
            {
                RecordFunctionCallImmediately(RecordedFunctionID.EndOfFile);
            }
            _replayTimeStamp = DateTime.Now;
            _replayContinuation = 0;
            GHApp.ClearReplayRestartHandover();
        }

        private void ContinueToNextReplayFile()
        {
            string plName = GHApp.LastUsedPlayerName;
            DateTime saved_timestamp = _replayTimeStamp;
            int next_replayContinuation = _replayContinuation + 1;
            if (IsRecording)
            {
                RecordFunctionCallImmediately(RecordedFunctionID.ContinueToNextFile, GHApp.GHVersionNumber, _replayTimeStamp.ToBinary(), plName, next_replayContinuation);
            }
            _replayTimeStamp = saved_timestamp; /* Use existing time stamp, and new continuation number */
            _replayContinuation = next_replayContinuation;
        }

        private List<GHRecordedFunctionCall> _recordedFunctionCalls = new List<GHRecordedFunctionCall>();

        private bool IsRecording => GHApp.RecordGame && !PlayingReplay && !_isWarmingUpCallbacks;

        private void RecordFunctionCall(RecordedFunctionID functionID, params object[] args)
        {
            if (!GHApp.RecordGame || PlayingReplay)
                return;

            _recordedFunctionCalls.Add(new GHRecordedFunctionCall(functionID, args, DateTime.Now));
        }

        private void RecordFunctionCallImmediately(RecordedFunctionID functionID, params object[] args)
        {
            if (!GHApp.RecordGame || PlayingReplay)
                return;

            RecordFunctionCall(functionID, args);
            long len = WriteFunctionCallsToDisk();
            if(functionID != RecordedFunctionID.EndOfFile && functionID != RecordedFunctionID.ContinueToNextFile)
                CheckEndReplay(len);
        }

        private void CheckEndReplay(long currentLengthInBytes)
        {
            if (!GHApp.RecordGame || PlayingReplay || currentLengthInBytes <= 0)
                return;

            if (GHApp.PlatformService.GetDeviceFreeDiskSpaceInBytes() < GHConstants.CritiallyLowFreeDiskSpaceThresholdInBytes)
            {
                EndReplayFile();
                GHApp.RecordGame = false; /* Preferences relating to RecordGame will be set off on the game page in another thread just in case */
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.InformRecordingWentOff));
            }
            else if (currentLengthInBytes >= GHConstants.MaxSingleReplayFileSizeInBytes)
            {
                ContinueToNextReplayFile();
            }
        }

        private void WriteFunctionCallsAndCheckEnd()
        {
            CheckEndReplay(WriteFunctionCallsToDisk());            
        }

        private DateTime _replayTimeStamp = DateTime.Now;
        int _replayContinuation = 0;
        private long _headerSize = 0L;
        private long _noOfCommmands = 0L;
        private long[] _commandSize = new long[(int)RecordedFunctionID.NumberOfFunctionCalls];
        private string _knownPlayerName = null;
        private int _knownFirstTurn = -1;

        /* A replay plays from its own glyph table: a main file whose first record does not load
           one starts with the table currently in use */
        private void InsertGlyphTableRecordIfMissing()
        {
            if (_recordedFunctionCalls.Count > 0)
            {
                GHRecordedFunctionCall first = _recordedFunctionCalls[0];
                if (first != null && first.RecordedFunctionID == RecordedFunctionID.IssueGuiCommand
                    && first.Args != null && first.Args.Length > 0 && first.Args[0] is int
                    && (int)first.Args[0] == (int)gui_command_types.GUI_CMD_LOAD_GLYPHS)
                    return;
            }
            int[] gl2ti = null;
            byte[] gltifl = null;
            lock (GHApp.Glyph2TileLock)
            {
                if (GHApp.Glyph2Tile != null && GHApp.GlyphTileFlags != null)
                {
                    gl2ti = (int[])GHApp.Glyph2Tile.Clone();
                    gltifl = (byte[])GHApp.GlyphTileFlags.Clone();
                }
            }
            if (gl2ti == null || gltifl == null)
                return;
            _recordedFunctionCalls.Insert(0, new GHRecordedFunctionCall(RecordedFunctionID.IssueGuiCommand,
                new object[] { (int)gui_command_types.GUI_CMD_LOAD_GLYPHS, gl2ti, gltifl }, DateTime.Now));
        }

        /* Continues the replay of the game this one restarts: its next file, with its name parts */
        public void AdoptReplayRestartHandover(GHApp.ReplayRestartHandover handover)
        {
            if (handover == null || !IsRecording)
                return;
            _replayTimeStamp = DateTime.FromBinary(handover.TimeStampBinary);
            _replayContinuation = handover.Continuation;
            _knownPlayerName = handover.PlayerName;
            _knownFirstTurn = handover.FirstTurn;
        }

        private long WriteFunctionCallsToDisk()
        {
            if (!GHApp.RecordGame || PlayingReplay)
                return 0L;

            long res = 0L;
            if (_recordedFunctionCalls.Count > 0)
            {
                try
                {
                    string dir = Path.Combine(GHApp.GHPath, GHConstants.ReplayDirectory);
                    if (!Directory.Exists(dir))
                        AppUtils.CheckCreateDirectory(dir);
                    if (Directory.Exists(dir))
                    {
                        string configString = ""; /* Used to be player name, but in replays we do not in fact know it in advance before the replay starts */
                        long timeBinary = _replayTimeStamp.ToBinary();
                        string filepath = Path.Combine(dir, GHApp.GetReplayFileName(GHApp.GHVersionNumber, timeBinary, _replayContinuation, null, -1, true));
                        bool fileDidExist = File.Exists(filepath);
                        bool eofFound = false;
                        long appendSize = 0L;
                        long existingSize = 0L;
                        using (FileStream fileStream = new FileStream(filepath, fileDidExist ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            if (fileStream != null)
                            {
                                existingSize = fileStream.Length;
                                using (BinaryWriter writer = new BinaryWriter(fileStream))
                                {
                                    if(!fileDidExist)
                                    {
                                        /* Write header */
                                        writer.Write(GHApp.GHVersionNumber);
                                        writer.Write(GHApp.GHReplayCompatibility);
                                        writer.Write(timeBinary);
                                        writer.Write(configString);
                                        writer.Write(WizardMode);
                                        writer.Write(ModernMode);
                                        writer.Write(CasualMode);
                                        writer.Write(0); /* Recording type: 0 = full; 1 = ascii only */
                                        writer.Write((int)GHApp.PlatformId);
                                        ulong versionFlags = 0L;
                                        versionFlags |= (ulong)ReplayVersionFlags.HasOffsetData; /* This was missing from replays before 4.2.0 Build 55 */
                                        writer.Write(versionFlags);
                                        ulong flags2 = 0L;
                                        writer.Write(flags2); /* flags for future use */
                                        _headerSize += 3 * 8L + (long)configString.Length + 1L + 3 * 1L + 2 * 4L + 2 * 8L;
                                        appendSize += _headerSize;
                                        if (_replayContinuation == 0)
                                            InsertGlyphTableRecordIfMissing();
                                    }
                                    foreach (GHRecordedFunctionCall rfc in _recordedFunctionCalls)
                                    {
                                        if (rfc == null)
                                            continue;

                                        _noOfCommmands++;

                                        long saveSize = 0L;
                                        if (rfc.RecordedFunctionID == RecordedFunctionID.EndOfFile || rfc.RecordedFunctionID == RecordedFunctionID.ContinueToNextFile)
                                            eofFound = true;
                                        writer.Write((byte)rfc.RecordedFunctionID);
                                        saveSize += 1L;
                                        if (GHApp.IsTimeStampedFunctionCall((byte)rfc.RecordedFunctionID))
                                        {
                                            writer.Write(rfc.Time.ToBinary());
                                            saveSize += 8L;
                                        }

                                        int noOfArgs = rfc.Args == null ? 0 : rfc.Args.Length;
                                        //writer.Write((byte)noOfArgs);
                                        for (int i = 0; i < noOfArgs; i++)
                                        {
                                            object o = rfc.Args[i];
                                            if (o == null)
                                            {
                                                writer.Write(0);
                                                saveSize += 4L;
                                            }
                                            else if (o is bool)
                                            {
                                                writer.Write((bool)o);
                                                saveSize += 1L;
                                            }
                                            else if (o is byte)
                                            {
                                                writer.Write((byte)o);
                                                saveSize += 1L;
                                            }
                                            else if (o is sbyte)
                                            {
                                                writer.Write((sbyte)o);
                                                saveSize += 1L;
                                            }
                                            else if (o is char)
                                            {
                                                writer.Write((char)o);
                                                saveSize += 2L;
                                            }
                                            else if (o is short)
                                            {
                                                writer.Write((short)o);
                                                saveSize += 2L;
                                            }
                                            else if (o is ushort)
                                            {
                                                writer.Write((ushort)o);
                                                saveSize += 2L;
                                            }
                                            else if (o is int)
                                            {
                                                writer.Write((int)o);
                                                saveSize += 4L;
                                            }
                                            else if (o is uint)
                                            {
                                                writer.Write((uint)o);
                                                saveSize += 4L;
                                            }
                                            else if (o is long)
                                            {
                                                writer.Write((long)o);
                                                saveSize += 8L;
                                            }
                                            else if (o is ulong)
                                            {
                                                writer.Write((ulong)o);
                                                saveSize += 8L;
                                            }
                                            else if (o is float)
                                            {
                                                writer.Write((float)o);
                                                saveSize += 4L;
                                            }
                                            else if (o is double)
                                            {
                                                writer.Write((double)o);
                                                saveSize += 8L;
                                            }
                                            else if (o is string)
                                            {
                                                int len = ((string)o).Length + 1;
                                                writer.Write(len);
                                                writer.Write((string)o);
                                                saveSize += 4L + (long)len;
                                            }
                                            else if (o is byte[])
                                            {
                                                int len = ((byte[])o).Length;
                                                writer.Write(len);
                                                writer.Write((byte[])o);
                                                saveSize += 4L + (long)len;
                                            }
                                            else if (o is short[])
                                            {
                                                short[] arr = (short[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 2L;
                                            }
                                            else if (o is int[])
                                            {
                                                int[] arr = (int[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 4L;
                                            }
                                            else if (o is uint[])
                                            {
                                                uint[] arr = (uint[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 4L;
                                            }
                                            else if (o is long[])
                                            {
                                                long[] arr = (long[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 8L;
                                            }
                                            else if (o is ulong[])
                                            {
                                                ulong[] arr = (ulong[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 8L;
                                            }
                                            else if (o is float[])
                                            {
                                                float[] arr = (float[])o;
                                                writer.Write(arr.Length);
                                                for (int j = 0; j < arr.Length; j++)
                                                    writer.Write(arr[j]);
                                                saveSize += 4L + (long)arr.Length * 4L;
                                            }
                                            else if (o is string[])
                                            {
                                                string[] arr = (string[])o;
                                                writer.Write(arr.Length);
                                                saveSize += 4L;
                                                for (int j = 0; j < arr.Length; j++)
                                                {
                                                    if(arr[j] == null)
                                                    {
                                                        writer.Write(0);
                                                        saveSize += 4L;
                                                    }
                                                    else
                                                    {
                                                        writer.Write(arr[j].Length + 1);
                                                        writer.Write(arr[j]);
                                                        saveSize += 4L + (long)arr[j].Length + 1L;
                                                    }
                                                }
                                            }
                                            else if (o.GetType().IsValueType) // Is struct
                                            {
                                                byte[] arr = null;
                                                IntPtr ptr = IntPtr.Zero;
                                                int size = 0;
                                                try
                                                {
                                                    size = Marshal.SizeOf(o);
                                                    arr = new byte[size];
                                                    ptr = Marshal.AllocHGlobal(size);
                                                    Marshal.StructureToPtr(o, ptr, true);
                                                    Marshal.Copy(ptr, arr, 0, size);
                                                }
                                                catch (Exception e)
                                                {
                                                    Debug.WriteLine(e.Message);
                                                }
                                                finally
                                                {
                                                    Marshal.FreeHGlobal(ptr);
                                                }
                                                writer.Write(size);
                                                writer.Write(arr);
                                                saveSize += 4L + (long)size;
                                            }
                                        }
                                        _commandSize[(int)rfc.RecordedFunctionID] += saveSize;
                                        appendSize += saveSize;
                                    }
                                }
                                _recordedFunctionCalls.Clear();
                                res = existingSize + appendSize;
                            }
                        } 
                        if(eofFound && File.Exists(filepath))
                        {
                            string newFilepath = Path.Combine(dir, GHApp.GetReplayFileName(GHApp.GHVersionNumber, timeBinary, _replayContinuation, _knownPlayerName, _knownFirstTurn, true));
                            string zipFile = newFilepath + (GHApp.UseGZipForReplays ? GHConstants.ReplayGZipFileNameSuffix : GHConstants.ReplayZipFileNameSuffix);
                            if(File.Exists(zipFile))
                                File.Delete(zipFile);
                            if (newFilepath != filepath)
                            {
                                if (File.Exists(newFilepath))
                                    File.Delete(newFilepath);
                                File.Move(filepath, newFilepath);
                            }

                            if (GHApp.UseGZipForReplays)
                            {
                                using (FileStream originalFileStream = File.Open(newFilepath, FileMode.Open))
                                {
                                    using (FileStream compressedFileStream = File.Create(zipFile))
                                    {
                                        using (var compressor = new GZipStream(compressedFileStream, CompressionMode.Compress))
                                        {
                                            originalFileStream.CopyTo(compressor);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
                                {
                                    archive.CreateEntryFromFile(newFilepath, Path.GetFileName(newFilepath));
                                }
                            }

                            if (File.Exists(newFilepath) && File.Exists(zipFile))
                                File.Delete(newFilepath);

                            GHApp.MaybeWriteGHLog("Replay Finalized: Existing: " + existingSize + " bytes; Appended: " + appendSize + " bytes; Total: " + (existingSize + appendSize).ToString());

                            long totalCommands = 0L;
                            for(RecordedFunctionID i = RecordedFunctionID.InitializeWindows; i < RecordedFunctionID.NumberOfFunctionCalls; i++)
                            {
                                totalCommands += _commandSize[(int)i];
                            }
                            GHApp.MaybeWriteGHLog("Header: " + _headerSize + " bytes; Commands (" + _noOfCommmands +"): " + totalCommands + " bytes; Total: " + (_headerSize + totalCommands));
                            for (RecordedFunctionID i = RecordedFunctionID.InitializeWindows; i < RecordedFunctionID.NumberOfFunctionCalls; i++)
                            {
                                GHApp.MaybeWriteGHLog("- " + i.ToString() + ": " + _commandSize[(int)i] + string.Format(" bytes ({0:P2})", totalCommands == 0 ? 0.0 : ((double)_commandSize[(int)i]) / ((double)totalCommands)));
                                _commandSize[(int)i] = 0L;
                            }
                            _noOfCommmands = 0L;
                            _headerSize = 0L;
                            _replayTimeStamp = DateTime.Now; /* Will be overridden if continuing to next record file, but this is here just to make it point away from the finished file just in case */
                            _replayContinuation = 0;
                            res = -1; /* Indicating the file has been finalized and zipped */
                            if (GHApp.AutoUploadReplaysEffective)
                            {
                                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PostReplayFile, 0, 0, zipFile));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
            return res;
        }

        private void WaitAndCheckPauseReplay(int baseDelay)
        {
            if (!PlayingReplay || GHApp.IsReplaySearching)
                return;

            if(!GHApp.StopReplay)
            {
                GHApp.WaitReplayDelay((int)(baseDelay / GHApp.ReplaySpeed));
                GHApp.FmodService?.PollTasks();
                do
                {
                    if (GHApp.StopReplay)
                        break;
                    else if (GHApp.PauseReplay && !GHApp.IsReplaySearching)
                    {
                        Thread.Sleep(GHConstants.PollingInterval);
                        GHApp.FmodService?.PollTasks();
                    }
                }
                while (GHApp.PauseReplay && !GHApp.IsReplaySearching);
            }
        }
    }
}
