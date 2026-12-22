using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using GnollHackX.Performance;
using SkiaSharp;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Map: the double-buffered map and object data under _mapDataBufferLock, the callbacks that write it and
       GetMapDataBuffer, which hands it to the render thread; the cursor with its lock-free mirrors; the clip
       position; and equipped object, monster, pet and engraving data. */
    public sealed partial class GHGame
    {
        private MapData[,] _mapDataMaster = new MapData[GHConstants.MapCols, GHConstants.MapRows];
        private MapData[,] _mapDataCurrent;
        private bool _mapDataCurrentUpdated = true;
        private bool _mapDataCurrentIs2 = false;
        private MapData[,] _mapDataBuffer1 = new MapData[GHConstants.MapCols, GHConstants.MapRows];
        private MapData[,] _mapDataBuffer2 = new MapData[GHConstants.MapCols, GHConstants.MapRows];
        private readonly object _mapDataBufferLock = new object();
        private int _mapCursorX;
        private int _mapCursorY;
        private game_cursor_types _cursorType;
        private bool _force_paint_at_cursor;
        private bool _show_cursor_on_u;
        private bool _targetingAreaInBuffer;
        private bool _hoverEnabledInBuffer;
        /* The engine's description of a cursor square, under _mapDataBufferLock; null when none */
        private GHCursorDescription _cursorDescription = null;

        private int _ux = 0;
        private int _uy = 0;
        private ulong _u_condition_bits = 0;
        private ulong _u_status_bits = 0;
        private ulong[] _u_buff_bits = new ulong[GHConstants.NUM_BUFF_BIT_ULONGS];
        private ObjectData[,] _objectDataMaster = new ObjectData[GHConstants.MapCols, GHConstants.MapRows];
        private ObjectData[,] _objectDataCurrent;
        private ObjectData[,] _objectDataBuffer1 = new ObjectData[GHConstants.MapCols, GHConstants.MapRows];
        private ObjectData[,] _objectDataBuffer2 = new ObjectData[GHConstants.MapCols, GHConstants.MapRows];
        private ObjectDataItem _uChain = null;
        private ObjectDataItem _uBall = null;

        private int _cursorTypeNow = 0;         /* mirror of _cursorType */
        public game_cursor_types CursorTypeNow { get { return (game_cursor_types)Interlocked.CompareExchange(ref _cursorTypeNow, 0, 0); } }

        private int _targetingAreaActive = 0;

        /* True while getpos() aims an area of effect; set and cleared on the engine thread */
        public bool IsTargetingAreaActive { get { return Interlocked.CompareExchange(ref _targetingAreaActive, 0, 0) != 0; } }

        private int _hoverEnabledActive = 0;

        /* True while getpos() accepts cursor moves from a hovering pointer; set and cleared on the engine thread */
        public bool IsHoverEnabledActive { get { return Interlocked.CompareExchange(ref _hoverEnabledActive, 0, 0) != 0; } }

        public void ClearMap()
        {
            lock (_mapDataBufferLock)
            {
                for (int x = 1; x < GHConstants.MapCols; x++)
                {
                    for (int y = 0; y < GHConstants.MapRows; y++)
                    {
                        _mapDataMaster[x, y].Glyph = GHApp.UnexploredGlyph;
                        _mapDataMaster[x, y].BkGlyph = GHApp.NoGlyph;
                        _mapDataMaster[x, y].CodePoint = 0;
                        _mapDataMaster[x, y].Symbol = null;
                        _mapDataMaster[x, y].Color = SKColors.Black;// default(MapData);
                        _mapDataMaster[x, y].Special = 0;
                        _mapDataMaster[x, y].NeedsUpdate = true;
                        _mapDataMaster[x, y].GlyphPrintAnimationCounterValue = 0;
                        _mapDataMaster[x, y].GlyphPrintMainCounterValue = 0;
                        _mapDataMaster[x, y].GlyphObjectPrintAnimationCounterValue = 0;
                        _mapDataMaster[x, y].GlyphObjectPrintMainCounterValue = 0;
                        _mapDataMaster[x, y].GlyphGeneralPrintMainCounterValue = 0;

                        _mapDataMaster[x, y].Layers = new LayerInfo();
                        /* Fixed buffers are inline and zero-initialized by new LayerInfo() */

                        unsafe
                        {
                            _mapDataMaster[x, y].Layers.layer_glyphs[0] = GHApp.UnexploredGlyph;
                            _mapDataMaster[x, y].Layers.layer_gui_glyphs[0] = GHApp.UnexploredGlyph;
                            for (int i = 1; i < (int)layer_types.MAX_LAYERS; i++)
                            {
                                _mapDataMaster[x, y].Layers.layer_glyphs[i] = GHApp.NoGlyph;
                                _mapDataMaster[x, y].Layers.layer_gui_glyphs[i] = GHApp.NoGlyph;
                            }
                        }

                        _mapDataMaster[x, y].Layers.glyph = GHApp.UnexploredGlyph;
                        _mapDataMaster[x, y].Layers.bkglyph = GHApp.NoGlyph;
                        ClearAllObjectDataUnlocked(x, y);
                        ClearEngravingDataUnlocked(x, y);

                        _mapDataCurrent[x, y] = _mapDataMaster[x, y];
                    }
                }
                _mapDataCurrentUpdated = true;
            }
        }

        public void CheckUpdateCurrentMapBufferUnlocked()
        {
            if (!_mapDataCurrentUpdated)
            {
                for (int x = 1; x < GHConstants.MapCols; x++)
                {
                    for (int y = 0; y < GHConstants.MapRows; y++)
                    {
                        _mapDataCurrent[x, y] = _mapDataMaster[x, y];
                        if (_objectDataMaster[x, y] != null)
                        {
                            if (_objectDataMaster[x, y].FloorObjectList != null)
                            {
                                if (_objectDataCurrent[x, y].FloorObjectList == null)
                                    _objectDataCurrent[x, y].FloorObjectList = new List<ObjectDataItem>(16);
                                _objectDataCurrent[x, y].FloorObjectList.Clear();
                                _objectDataCurrent[x, y].FloorObjectList.AddRange(_objectDataMaster[x, y].FloorObjectList);
                            }
                            else
                                _objectDataCurrent[x, y].FloorObjectList = null;

                            if (_objectDataMaster[x, y].CoverFloorObjectList != null)
                            {
                                if (_objectDataCurrent[x, y].CoverFloorObjectList == null)
                                    _objectDataCurrent[x, y].CoverFloorObjectList = new List<ObjectDataItem>(4);
                                _objectDataCurrent[x, y].CoverFloorObjectList.Clear();
                                _objectDataCurrent[x, y].CoverFloorObjectList.AddRange(_objectDataMaster[x, y].CoverFloorObjectList);
                            }
                            else
                                _objectDataCurrent[x, y].CoverFloorObjectList = null;

                            if (_objectDataMaster[x, y].MemoryObjectList != null)
                            {
                                if (_objectDataCurrent[x, y].MemoryObjectList == null)
                                    _objectDataCurrent[x, y].MemoryObjectList = new List<ObjectDataItem>(16);
                                _objectDataCurrent[x, y].MemoryObjectList.Clear();
                                _objectDataCurrent[x, y].MemoryObjectList.AddRange(_objectDataMaster[x, y].MemoryObjectList);
                            }
                            else
                                _objectDataCurrent[x, y].MemoryObjectList = null;

                            if (_objectDataMaster[x, y].CoverMemoryObjectList != null)
                            {
                                if (_objectDataCurrent[x, y].CoverMemoryObjectList == null)
                                    _objectDataCurrent[x, y].CoverMemoryObjectList = new List<ObjectDataItem>(4);
                                _objectDataCurrent[x, y].CoverMemoryObjectList.Clear();
                                _objectDataCurrent[x, y].CoverMemoryObjectList.AddRange(_objectDataMaster[x, y].CoverMemoryObjectList);
                            }
                            else
                                _objectDataCurrent[x, y].CoverMemoryObjectList = null;
                        }
                        else
                            _objectDataCurrent[x, y] = null;
                    }
                }
                _mapDataCurrentUpdated = true;
            }
        }


        public void ClientCallback_Curs(int winHandle, int x, int y)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.Curs, winHandle, x, y);
            }

            if (winHandle < 0 || winHandle >= GHConstants.MaxGHWindows)
                return;

            GHWindow gHWindow = _ghWindows[winHandle];
            if (gHWindow != null)
            {
                gHWindow.CursX = x;
                gHWindow.CursY = y;
                if (gHWindow.WindowType == GHWinType.Map)
                {
                    lock (_mapDataBufferLock)
                    {
                        _mapCursorX = x;
                        _mapCursorY = y;
                    }
                }
            }
        }

        public void ClientCallback_PrintGlyph(int winHandle, int x, int y, int glyph, int bkglyph, Int32 symbol, int ocolor, UInt64 special, IntPtr layers_ptr)
        {
            LayerInfo layers;
            unsafe
            {
                layers = layers_ptr == IntPtr.Zero ? default : *(LayerInfo*)layers_ptr;
            }
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PrintGlyph, winHandle, x, y, glyph, bkglyph, symbol, ocolor, special, layers);
            }

            SetMapSymbol(x, y, glyph, bkglyph, symbol, ocolor, special, ref layers);
        }

        private long _mapDataGeneration = 0;

        /* Number of map data buffer swaps the paint has taken; a paint that sees it advance drew new map data */
        public long MapDataGeneration { get { return Interlocked.Read(ref _mapDataGeneration); } }

        /* The engine's neighbor report: the slots it fills, game thread; the last complete report until a command
           wait takes it, game thread; and the report of the command wait whose serial it has, read on the UI
           thread. Reports are sent from this round on, so an older engine library never sets the last. */
        private readonly byte[] _neighborKindsStaging = new byte[8];
        private readonly uint[] _neighborIdsStaging = new uint[8];
        private readonly string[] _neighborNamesStaging = new string[8];
        private GHNeighborReport _neighborReportPending = null;
        private GHNeighborReport _neighborReport = null;
        private int _neighborReportsSeen = 0;

        /* Game thread: one GUI_CMD_REPORT_NEIGHBOR; the call for the last direction completes the report */
        private void AddNeighborReport(int param, int monsterId, string name)
        {
            int sector = param & 7;
            _neighborKindsStaging[sector] = (byte)((param >> 3) & 7);
            _neighborIdsStaging[sector] = unchecked((uint)monsterId);
            _neighborNamesStaging[sector] = name ?? "";
            if (sector == 7)
            {
                _neighborReportPending = new GHNeighborReport(_neighborKindsStaging, _neighborIdsStaging,
                    _neighborNamesStaging, (param & 0x40) != 0, 0);
                Interlocked.Exchange(ref _neighborReportsSeen, 1);
            }
        }

        /* Game thread, from BeginKeyWait before the wait is published: a command wait takes the pending report */
        private void TakeNeighborReportForWait(GHKeyWaitKind kind, int serial)
        {
            if (kind != GHKeyWaitKind.PosKey || _neighborReportPending == null)
                return;
            Volatile.Write(ref _neighborReport, _neighborReportPending.ForWait(serial));
            _neighborReportPending = null;
        }

        /* Game thread: GUI_CMD_REPORT_CURSOR_DESCRIPTION, x in bits 0-7 and y in bits 8-15 of param */
        private void SetCursorDescription(int param, int flags, string text)
        {
            GHCursorDescription description = new GHCursorDescription(param & 0xFF, (param >> 8) & 0xFF, text,
                (gui_cursor_description_flags)flags);
            lock (_mapDataBufferLock)
            {
                _cursorDescription = description;
            }
        }

        /* Whether the engine library sends neighbor reports */
        public bool ReportsNeighbors { get { return Interlocked.CompareExchange(ref _neighborReportsSeen, 0, 0) != 0; } }

        /* UI thread: the neighbor report of the key wait the game is in; null when it waits for a key with no report,
           such as a prefix's second key, and when it does not wait for a key at all, which waiting tells */
        public GHNeighborReport GetNeighborReport(out bool waiting)
        {
            int state = KeyWaitState;
            waiting = GetKeyWaitKind(state) == GHKeyWaitKind.PosKey;
            if (!waiting)
                return null;
            GHNeighborReport report = Volatile.Read(ref _neighborReport);
            return report != null && report.WaitSerial == GetKeyWaitSerial(state) ? report : null;
        }

        /* Paint thread: the last report published to a command wait, whatever wait the game is in now; null before
           the first. Its m_ids tell whether a creature it names is still where the map draws it. */
        public GHNeighborReport LatestNeighborReport { get { return Volatile.Read(ref _neighborReport); } }

        public bool GetMapDataBuffer(out MapData[,] mapBuffer, out ObjectData[,] objectBuffer, out ObjectDataItem uBall, out ObjectDataItem uChain, out int ux, out int uy, out ulong u_condition_bits, out ulong u_status_bits, ref ulong[] u_buff_bits,
            out int cursx, out int cursy, out game_cursor_types cursorType, out bool force_paint_at_cursor, out bool show_cursor_on_u, out bool targetingArea, out bool hoverEnabled,
            out GHCursorDescription cursorDescription)
        {
            bool lockTaken = false;
            //lock(_mapDataBufferLock)
            try
            {
                bool timelineOn = GHFrameTimeline.IsEnabled;
                long lockAttemptTicks = timelineOn ? Stopwatch.GetTimestamp() : 0;
                FrameTimeProfiler.StampLockAttempt();
                Monitor.TryEnter(_mapDataBufferLock, ref lockTaken); //TimeSpan.FromTicks(GHConstants.MapDataLockTimeOutTicks),
                FrameTimeProfiler.StampLockResult(lockTaken);
                if (timelineOn)
                    GHFrameTimeline.StampLock(lockAttemptTicks, Stopwatch.GetTimestamp(), lockTaken);
                if (lockTaken)
                {
                    if (_mapDataCurrentUpdated)
                    {
                        mapBuffer = _mapDataCurrent;
                        objectBuffer = _objectDataCurrent;
                        uBall = _uBall;
                        uChain = _uChain;
                        ux = _ux;
                        uy = _uy;
                        u_condition_bits = _u_condition_bits;
                        u_status_bits = _u_status_bits;
                        for (int i = 0; i < GHConstants.NUM_BUFF_BIT_ULONGS; i++)
                            u_buff_bits[i] = _u_buff_bits[i];
                        cursx = _mapCursorX;
                        cursy = _mapCursorY;
                        cursorType = _cursorType;
                        force_paint_at_cursor = _force_paint_at_cursor;
                        show_cursor_on_u = _show_cursor_on_u;
                        targetingArea = _targetingAreaInBuffer;
                        hoverEnabled = _hoverEnabledInBuffer;
                        cursorDescription = _cursorDescription;

                        _mapDataCurrentIs2 = !_mapDataCurrentIs2;
                        _mapDataCurrent = _mapDataCurrentIs2 ? _mapDataBuffer2 : _mapDataBuffer1;
                        _objectDataCurrent = _mapDataCurrentIs2 ? _objectDataBuffer2 : _objectDataBuffer1;
                        _mapDataCurrentUpdated = false;
                        Interlocked.Increment(ref _mapDataGeneration);
                        return true;
                    }
                    else
                    {
                        mapBuffer = null;
                        objectBuffer = null;
                        uBall = null;
                        uChain = null;
                        ux = 0;
                        uy = 0;
                        u_condition_bits = 0;
                        u_status_bits = 0;
                        cursx = 0;
                        cursy = 0;
                        cursorType = game_cursor_types.CURSOR_STYLE_GENERIC_CURSOR;
                        force_paint_at_cursor = false;
                        show_cursor_on_u = false;
                        targetingArea = false;
                        hoverEnabled = false;
                        cursorDescription = null;
                        return false;
                    }
                }
                else
                {
                    mapBuffer = null;
                    objectBuffer = null;
                    uBall = null;
                    uChain = null;
                    ux = 0;
                    uy = 0;
                    u_condition_bits = 0;
                    u_status_bits = 0;
                    cursx = 0;
                    cursy = 0;
                    cursorType = game_cursor_types.CURSOR_STYLE_GENERIC_CURSOR;
                    force_paint_at_cursor = false;
                    show_cursor_on_u = false;
                    targetingArea = false;
                    hoverEnabled = false;
                    cursorDescription = null;
                    return false;
                }
            }
            finally
            {
                if (lockTaken) 
                    Monitor.Exit(_mapDataBufferLock);
            }
        }

        private void SetMapSymbol(int x, int y, int glyph, int bkglyph, Int32 c, int color, UInt64 special, ref LayerInfo layers)
        {
            long generalCounter;
            long mainCounter;
            generalCounter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);
            mainCounter = MainCounterValue;
            lock (_mapDataBufferLock)
            {
                CheckUpdateCurrentMapBufferUnlocked();
                SetMapSymbolOnTimerUnlocked(x, y, glyph, bkglyph, c, color, special, ref layers, generalCounter, mainCounter);
                ClearAllObjectDataUnlocked(x, y);
                ClearEngravingDataUnlocked(x, y);
            }
        }

        private void SetMapSymbolOnTimerUnlocked(int x, int y, int glyph, int bkglyph, Int32 c, int color, UInt64 special, ref LayerInfo layers, long generalCounter, long mainCounter)
        {
            bool heroArrived = (layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0 && (_mapDataMaster[x, y].Layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) == 0;
            if (heroArrived || (layers.m_id != 0 && layers.m_id != _mapDataMaster[x, y].Layers.m_id))
            {
                /* Update counter value only if the monster just moved here, not, e.g. if it changes action in the same square,
                 * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
                 */
                _mapDataMaster[x, y].GlyphPrintAnimationCounterValue = generalCounter;
                _mapDataMaster[x, y].GlyphPrintMainCounterValue = mainCounter;
            }
            if (heroArrived)
            {
                int runStepMs = GHUtils.GetRunStepIntervalMs(layers.monster_flags);
                _heroArrivalRunStepIntervalMs = runStepMs;
                _pendingRunStepDelayMs = runStepMs;
            }
            if ((layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
            {
                _ux = x;
                _uy = y;
                _u_condition_bits = layers.condition_bits;
                _u_status_bits = layers.status_bits;
                /* buff_bits is now a fixed buffer — always valid */
                unsafe
                {
                    for (int i = 0; i < GHConstants.NUM_BUFF_BIT_ULONGS; i++)
                    {
                        _u_buff_bits[i] = layers.buff_bits[i];
                    }
                }
            }
            if (layers.o_id != 0 && layers.o_id != _mapDataMaster[x, y].Layers.o_id)
            {
                /* Update counter value only if the object just moved here, not, e.g. if it changes action in the same square,
                 * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
                 */
                _mapDataMaster[x, y].GlyphObjectPrintAnimationCounterValue = generalCounter;
                _mapDataMaster[x, y].GlyphObjectPrintMainCounterValue = mainCounter;
            }

            /* General counter that gets always set */
            _mapDataMaster[x, y].GlyphGeneralPrintAnimationCounterValue = generalCounter;
            _mapDataMaster[x, y].GlyphGeneralPrintMainCounterValue = mainCounter;
            _mapDataMaster[x, y].Glyph = glyph;
            _mapDataMaster[x, y].BkGlyph = bkglyph;
            _mapDataMaster[x, y].CodePoint = c;
            _mapDataMaster[x, y].Symbol = UseAscii ? MapData.CodePointToSymbol(c) : null;
            _mapDataMaster[x, y].Color = UIUtils.NHColor2SKColor(color, (special & 0x00002000UL) != 0 ? (int)MenuItemAttributes.AltColors : 0);
            _mapDataMaster[x, y].Special = special;
            _mapDataMaster[x, y].Layers = layers;

            _mapDataMaster[x, y].NeedsUpdate = true;
            _mapDataMaster[x, y].HasEnlargementOrAnimationOrSpecialHeight = false;

            /* copy to current */
            _mapDataCurrent[x, y] = _mapDataMaster[x, y];
        }

        private void ClearAllObjectDataUnlocked(int x, int y)
        {
            if (_objectDataMaster[x, y] != null)
            {
                if (_objectDataMaster[x, y].FloorObjectList != null)
                    _objectDataMaster[x, y].FloorObjectList.Clear();
                if (_objectDataMaster[x, y].CoverFloorObjectList != null)
                    _objectDataMaster[x, y].CoverFloorObjectList.Clear();
                if (_objectDataMaster[x, y].MemoryObjectList != null)
                    _objectDataMaster[x, y].MemoryObjectList.Clear();
                if (_objectDataMaster[x, y].CoverMemoryObjectList != null)
                    _objectDataMaster[x, y].CoverMemoryObjectList.Clear();
            }
            if (_objectDataCurrent[x, y] != null)
            {
                if (_objectDataCurrent[x, y].FloorObjectList != null)
                    _objectDataCurrent[x, y].FloorObjectList.Clear();
                if (_objectDataCurrent[x, y].CoverFloorObjectList != null)
                    _objectDataCurrent[x, y].CoverFloorObjectList.Clear();
                if (_objectDataCurrent[x, y].MemoryObjectList != null)
                    _objectDataCurrent[x, y].MemoryObjectList.Clear();
                if (_objectDataCurrent[x, y].CoverMemoryObjectList != null)
                    _objectDataCurrent[x, y].CoverMemoryObjectList.Clear();
            }
        }

        private void ClearEngravingDataUnlocked(int x, int y)
        {
            if (GHUtils.isok(x, y))
            {
                _mapDataCurrent[x, y].Engraving = _mapDataMaster[x, y].Engraving = new EngravingInfo();
            }
        }

        public void ClientCallback_Cliparound(int x, int y, byte force)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ClipAround, x, y, force);
            }
            GamePage gamePage = ActiveGamePage;
            if (gamePage == null)
                return;

            /* A look that L1 + right stick started follows its cursor whatever the clip and look modes */
            if (force == 0 && (((gamePage.MapNoClipMode || gamePage.MapLookMode) && !gamePage.GamepadStickLookActive) || gamePage.ZoomMiniMode)) //|| (!_gamePage.ZoomAlternateMode && _gamePage.MapNoClipMode) || (_gamePage.ZoomAlternateMode && _gamePage.MapAlternateNoClipMode)
                return; /* No clip mode ignores cliparound commands */

            //This may be slightly slower to register, but likely more often in UI thread, so should cause fewer lock conflicts
            //RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ClipAround, x, y, force == 1));

            gamePage.SetTargetClip(x, y, force == 1, MainCounterValue, _heroArrivalRunStepIntervalMs);
        }

        public void ClientCallback_SendObjectData(int x, int y, IntPtr otmp_ptr, int cmdtype, int where, IntPtr otypdata_ptr, ulong oflags)
        {
            Obj otmp = otmp_ptr == IntPtr.Zero ? new Obj() : (Obj)Marshal.PtrToStructure(otmp_ptr, typeof(Obj));
            ObjClassData otypdata = otypdata_ptr == IntPtr.Zero ? new ObjClassData() : (ObjClassData)Marshal.PtrToStructure(otypdata_ptr, typeof(ObjClassData));

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SendObjectData, x, y, otmp, cmdtype, where, otypdata, oflags);
            }
            AddObjectData(x, y, otmp, cmdtype, where, otypdata, oflags);
        }

        public void AddObjectData(int x, int y, in Obj otmp, int cmdtype, int where, in ObjClassData otypdata, ulong oflags)
        {
            bool is_uwep = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP) != 0UL;
            bool is_uwep2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP2) != 0UL;
            bool is_uquiver = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UQUIVER) != 0UL;
            bool is_equipped = is_uwep | is_uwep2 | is_uquiver;
            bool hallucinated = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_HALLUCINATION) != 0UL;
            bool foundthisturn = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_FOUND_THIS_TURN) != 0UL;
            bool isuchain = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UCHAIN) != 0UL;
            bool isuball = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UBALL) != 0UL;

            if (is_equipped)
            {
                AddEquippedObjectData(x, y, otmp, cmdtype, where, otypdata, oflags);
            }
            else
            {
                lock (_mapDataBufferLock)
                {
                    CheckUpdateCurrentMapBufferUnlocked();
                    if (_objectDataMaster[x, y] != null && _objectDataCurrent[x, y] != null)
                    {
                        bool is_memoryobj = (where == (int)obj_where_types.OBJ_MEMORY);
                        bool is_drawn_in_front = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_DRAWN_IN_FRONT) != 0UL;
                        List<ObjectDataItem> masterobjectList = is_memoryobj ? (is_drawn_in_front ? _objectDataMaster[x, y].CoverMemoryObjectList : _objectDataMaster[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectDataMaster[x, y].CoverFloorObjectList : _objectDataMaster[x, y].FloorObjectList);
                        List<ObjectDataItem> currentobjectList = is_memoryobj ? (is_drawn_in_front ? _objectDataCurrent[x, y].CoverMemoryObjectList : _objectDataCurrent[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectDataCurrent[x, y].CoverFloorObjectList : _objectDataCurrent[x, y].FloorObjectList);
                        ObjectDataItem newItem;
                        switch (cmdtype)
                        {
                            case 1: /* Clear */
                                if (masterobjectList != null)
                                    masterobjectList.Clear();
                                if (currentobjectList != null)
                                    currentobjectList.Clear();
                                break;
                            case 2: /* Add item */
                                if (masterobjectList == null)
                                {
                                    if (is_memoryobj)
                                    {
                                        if (is_drawn_in_front)
                                        {
                                            _objectDataMaster[x, y].CoverMemoryObjectList = new List<ObjectDataItem>(4);
                                        }
                                        else
                                        {
                                            _objectDataMaster[x, y].MemoryObjectList = new List<ObjectDataItem>(16);
                                        }
                                    }
                                    else
                                    {
                                        if (is_drawn_in_front)
                                        {
                                            _objectDataMaster[x, y].CoverFloorObjectList = new List<ObjectDataItem>(4);
                                        }
                                        else
                                        {
                                            _objectDataMaster[x, y].FloorObjectList = new List<ObjectDataItem>(16);
                                        }
                                    }
                                    masterobjectList = is_memoryobj ? (is_drawn_in_front ? _objectDataMaster[x, y].CoverMemoryObjectList : _objectDataMaster[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectDataMaster[x, y].CoverFloorObjectList : _objectDataMaster[x, y].FloorObjectList);
                                }
                                if (currentobjectList == null)
                                {
                                    if (is_memoryobj)
                                    {
                                        if (is_drawn_in_front)
                                        {
                                            _objectDataCurrent[x, y].CoverMemoryObjectList = new List<ObjectDataItem>(4);
                                        }
                                        else
                                        {
                                            _objectDataCurrent[x, y].MemoryObjectList = new List<ObjectDataItem>(16);
                                        }
                                    }
                                    else
                                    {
                                        if (is_drawn_in_front)
                                        {
                                            _objectDataCurrent[x, y].CoverFloorObjectList = new List<ObjectDataItem>(4);
                                        }
                                        else
                                        {
                                            _objectDataCurrent[x, y].FloorObjectList = new List<ObjectDataItem>(16);
                                        }
                                    }
                                    currentobjectList = is_memoryobj ? (is_drawn_in_front ? _objectDataCurrent[x, y].CoverMemoryObjectList : _objectDataCurrent[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectDataCurrent[x, y].CoverFloorObjectList : _objectDataCurrent[x, y].FloorObjectList);
                                }
                                masterobjectList.Add(new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn));
                                currentobjectList.Add(new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn));
                                break;
                            case 3: /* Add container item to previous item */
                                if (masterobjectList == null || masterobjectList.Count == 0)
                                    break;
                                //if (masterobjectList[masterobjectList.Count - 1].ContainedObjs == null)
                                //    masterobjectList[masterobjectList.Count - 1].ContainedObjs = new List<ObjectDataItem>(16);
                                ObjectDataItem item = new ObjectDataItem(otmp, otypdata, hallucinated);
                                //masterobjectList[masterobjectList.Count - 1].ContainedObjs.Add(item);
                                masterobjectList[masterobjectList.Count - 1] = masterobjectList[masterobjectList.Count - 1].CloneWithAddedContainedObj(item);

                                if (currentobjectList == null || currentobjectList.Count == 0)
                                    break;
                                //if (currentobjectList[currentobjectList.Count - 1].ContainedObjs == null)
                                //    currentobjectList[currentobjectList.Count - 1].ContainedObjs = new List<ObjectDataItem>(16);
                                currentobjectList[currentobjectList.Count - 1] = currentobjectList[currentobjectList.Count - 1].CloneWithAddedContainedObj(item);
                                break;
                            case 4: /* Clear uchain and uball */
                                _uChain = null;
                                _uBall = null;
                                break;
                            case 5: /* Add uchain or uball */
                                if (!is_memoryobj && (isuchain || isuball))
                                {
                                    newItem = new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn);
                                    if (isuchain)
                                        _uChain = newItem;
                                    if (isuball)
                                        _uBall = newItem;
                                }
                                break;
                        }
                    }
                }
            }
        }

        public ObjectDataItem[] _weaponStyleObjDataItem = new ObjectDataItem[3];
        public readonly object _weaponStyleObjDataItemLock = new object();

        public void AddEquippedObjectData(int x, int y, in Obj otmp, int cmdtype, int where, in ObjClassData otypdata, ulong oflags)
        {
            bool is_uwep = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP) != 0UL;
            bool is_uwep2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP2) != 0UL;
            bool is_uquiver = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UQUIVER) != 0UL;
            bool hallucinated = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_HALLUCINATION) != 0UL;
            bool foundthisturn = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_FOUND_THIS_TURN) != 0UL;

            bool outofammo1 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_OUT_OF_AMMO1) != 0UL;
            bool wrongammo1 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_WRONG_AMMO_TYPE1) != 0UL;
            bool notbeingused1 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_NOT_BEING_USED1) != 0UL;
            bool notweapon1 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_NOT_WEAPON1) != 0UL;
            bool outofammo2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_OUT_OF_AMMO2) != 0UL;
            bool wrongammo2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_WRONG_AMMO_TYPE2) != 0UL;
            bool notbeingused2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_NOT_BEING_USED2) != 0UL;
            bool notweapon2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_NOT_WEAPON2) != 0UL;
            bool outofammo = is_uwep ? outofammo1 : is_uwep2 ? outofammo2 : false;
            bool wrongammo = is_uwep ? wrongammo1 : is_uwep2 ? wrongammo2 : false;
            bool notbeingused = is_uwep ? notbeingused1 : is_uwep2 ? notbeingused2 : false;
            bool notweapon = is_uwep ? notweapon1 : is_uwep2 ? notweapon2 : false;
            bool isammo = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_IS_AMMO) != 0UL;
            bool isthrowingweapon = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_THROWING_WEAPON) != 0UL;
            bool prevwepfound = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_PREV_WEP_FOUND) != 0UL;
            bool prevunwield = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_PREV_UNWIELD) != 0UL;

            int idx = is_uwep ? 0 : is_uwep2 ? 1 : 2;
            lock (_weaponStyleObjDataItemLock)
            {
                switch (cmdtype)
                {
                    case 1: /* Clear */
                        _weaponStyleObjDataItem[idx] = null;
                        break;
                    case 2: /* Add item */
                        _weaponStyleObjDataItem[idx] = new ObjectDataItem(otmp, otypdata, hallucinated, outofammo, wrongammo, notbeingused, notweapon, foundthisturn, isammo, isthrowingweapon, prevwepfound, prevunwield);
                        break;
                    case 3: /* Add container item to previous item */
                        _weaponStyleObjDataItem[idx] = _weaponStyleObjDataItem[idx].CloneWithAddedContainedObj(new ObjectDataItem(otmp, otypdata, hallucinated));
                        break;
                }
            }
        }

        //private List<SavedSendMonsterDataCall> _savedSendMonsterDataCalls = new List<SavedSendMonsterDataCall>();
        public void ClientCallback_SendMonsterData(int cmdtype, int x, int y, IntPtr monster_data_ptr, ulong oflags)
        {
            monst_info monster_data = monster_data_ptr == IntPtr.Zero ? new monst_info() : (monst_info)Marshal.PtrToStructure(monster_data_ptr, typeof(monst_info));
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SendMonsterData, cmdtype, x, y, monster_data, oflags);
            }
            //_savedSendMonsterDataCalls.Add(new SavedSendMonsterDataCall(cmdtype, x, y, ref monster_data, oflags));
            switch (cmdtype)
            {
                case 0: /* Add Pet */
                    //_gamePage.AddPetData(monster_data);
                    //This may cause fewer lock conflicts since AddPetData is likely to be in the UI thread, but is a bit slower
                    AddPetData(monster_data);
                    //RequestQueue.Enqueue(new GHRequest(this, GHRequestType.AddPetData, monster_data));
                    break;
            }
        }

        public readonly object _petDataLock = new object();
        public readonly List<GHPetDataItem> _petData = new List<GHPetDataItem>(8);


        public void ClearPetData()
        {
            lock (_petDataLock)
            {
                _petData.Clear();
            }
        }

        public void AddPetData(monst_info monster_data)
        {
            lock (_petDataLock)
            {
                _petData.Add(new GHPetDataItem(monster_data));
            }
        }

        public void ClientCallback_SendEngravingData(int cmdtype, int x, int y, string engraving_text, int etype, ulong eflags, ulong gflags)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SendEngravingData, cmdtype, x, y, engraving_text, etype, eflags, gflags);
            }
            //_savedSendEngravingDataCalls.Add(new SavedSendEngravingDataCall(cmdtype, x, y, engraving_text, etype, eflags, gflags));
            switch (cmdtype)
            {
                case 0: /* Add engraving */
                    //_gamePage.AddEngravingData(x, y, engraving_text, etype, eflags, gflags);
                    AddEngravingData(x, y, engraving_text, etype, eflags, gflags);
                    break;
            }
        }

        public void AddEngravingData(int x, int y, string engraving_text, int etype, ulong eflags, ulong gflags)
        {
            lock (_mapDataBufferLock)
            {
                if (GHUtils.isok(x, y))
                {
                    CheckUpdateCurrentMapBufferUnlocked();
                    _mapDataCurrent[x, y].Engraving = _mapDataMaster[x, y].Engraving = new EngravingInfo(engraving_text, etype, eflags, gflags);
                }
            }
        }

        public void ClientCallback_UpdateCursor(int style, int cursor_flags, int show_on_u)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.UpdateCursor, style, cursor_flags, show_on_u);
            }
            //_gamePage.UpdateCursor(style, force_paint, show_on_u);
            UpdateCursor(style, cursor_flags, show_on_u);
        }

        public void UpdateCursor(int style, int cursor_flags, int show_on_u)
        {
            bool targetingArea = (cursor_flags & (int)cursor_flag_types.CURSOR_FLAGS_TARGETING_AREA) != 0;
            bool hoverEnabled = (cursor_flags & (int)cursor_flag_types.CURSOR_FLAGS_HOVER_ENABLED) != 0;
            lock (_mapDataBufferLock)
            {
                if (_cursorType != (game_cursor_types)style)
                    _cursorDescription = null; /* A new getpos() starts with no description */
                _cursorType = (game_cursor_types)style;
                _force_paint_at_cursor = (cursor_flags & (int)cursor_flag_types.CURSOR_FLAGS_FORCE_PAINT) != 0;
                _show_cursor_on_u = (show_on_u != 0);
                _targetingAreaInBuffer = targetingArea;
                _hoverEnabledInBuffer = hoverEnabled;
            }
            Interlocked.Exchange(ref _cursorTypeNow, style);
            Interlocked.Exchange(ref _targetingAreaActive, targetingArea ? 1 : 0);
            Interlocked.Exchange(ref _hoverEnabledActive, hoverEnabled ? 1 : 0);
        }
    }

    /* The engine's report of the eight squares around the hero for one command wait: what a plain step in each
       direction would meet, the creature's m_id and its short name, empty where the hero would not know it, by
       sector N, NE, E, SE, S, SW, W, NW. Immutable. */
    public sealed class GHNeighborReport
    {
        private readonly byte[] _kinds;
        private readonly uint[] _monsterIds;
        private readonly string[] _names;
        private readonly bool _hallucinating;
        private readonly int _waitSerial;

        public GHNeighborReport(byte[] kinds, uint[] monsterIds, string[] names, bool hallucinating, int waitSerial)
        {
            _kinds = (byte[])kinds.Clone();
            _monsterIds = (uint[])monsterIds.Clone();
            _names = (string[])names.Clone();
            _hallucinating = hallucinating;
            _waitSerial = waitSerial;
        }

        public bool Hallucinating { get { return _hallucinating; } }
        public int WaitSerial { get { return _waitSerial; } }
        public gui_neighbor_kinds GetKind(int sector) { return (gui_neighbor_kinds)_kinds[sector]; }
        public uint GetMonsterId(int sector) { return _monsterIds[sector]; }
        public string GetName(int sector) { return _names[sector]; }
        /* The sector of the creature after the one in current, by GHGamepadNeighborOrder, or of the first for -1;
           -1 for none */
        public int GetNextCreature(int current) { return GHGamepadNeighborOrder.Next(_kinds, _hallucinating, current); }

        /* The same report, belonging to the key wait with this serial */
        public GHNeighborReport ForWait(int waitSerial)
        {
            return new GHNeighborReport(_kinds, _monsterIds, _names, _hallucinating, waitSerial);
        }
    }

    /* The engine's autodescribe text for the square under the getpos() cursor, and that square; Text is empty
       where autodescribe gives none. Immutable. */
    public sealed class GHCursorDescription
    {
        public readonly int X;
        public readonly int Y;
        public readonly string Text;
        public readonly gui_cursor_description_flags Flags;

        public GHCursorDescription(int x, int y, string text, gui_cursor_description_flags flags)
        {
            X = x;
            Y = y;
            Text = text ?? "";
            Flags = flags;
        }
    }
}
