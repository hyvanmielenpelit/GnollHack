using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* Windows: the window table and the callbacks that work on a window handle: creating, clearing,
       displaying and destroying windows, putting text into them, menus and their selection, and the
       tombstone. The message history that the message window shows is in GHGame.Messages.cs. */
    public sealed partial class GHGame
    {
        private int _lastWindowHandle = 0;
        private GHWindow[] _ghWindows = new GHWindow[GHConstants.MaxGHWindows];

        private int _mapWindowId;
        private int _messageWindowId;
        private int _statusWindowId;

        public int ClientCallback_CreateGHWindow(int wintype, int style, int glyph, byte dataflags, IntPtr objdata_ptr, IntPtr otypdata_ptr)
        {
            Obj objdata = objdata_ptr == IntPtr.Zero ? new Obj() : (Obj)Marshal.PtrToStructure(objdata_ptr, typeof(Obj));
            ObjClassData otypdata = otypdata_ptr == IntPtr.Zero ? new ObjClassData() : (ObjClassData)Marshal.PtrToStructure(otypdata_ptr, typeof(ObjClassData));

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.CreateWindow, wintype, style, glyph, dataflags, objdata, otypdata);
            }

            if (_lastWindowHandle >= GHConstants.MaxGHWindows) /* Should not happen, but paranoid */
                _lastWindowHandle = GHConstants.MaxGHWindows - 1;

            while (_lastWindowHandle > 0 && _ghWindows[_lastWindowHandle] == null)
                _lastWindowHandle--;

            if (_ghWindows[_lastWindowHandle] != null)
                _lastWindowHandle++;

            if (_lastWindowHandle >= GHConstants.MaxGHWindows)
                return 0;

            int handle = _lastWindowHandle;
            GHWindow ghwin = new GHWindow((GHWinType)wintype, (ghwindow_styles)style, glyph, 
                (dataflags & 8) != 0, 
                (dataflags & 16) != 0,
                (dataflags & 32) != 0,
                (dataflags & 1) == 0 ? null : new ObjectDataItem(objdata, otypdata, (dataflags & 4) != 0), 
                handle);

            _ghWindows[handle] = ghwin;
            UIUtils.SetCreateGHWindow(ghwin);
            if (wintype == (int)GHWinType.Map)
                _mapWindowId = handle;
            else if (wintype == (int)GHWinType.Message)
                _messageWindowId = handle;
            else if (wintype == (int)GHWinType.Status)
                _statusWindowId = handle;

            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindow, handle, ghwin.Publish()));
            return handle;
        }

        public void ClientCallback_DestroyGHWindow(int winHandle)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DestroyWindow, winHandle);
            }

            if (winHandle < 0)
                return;

            //lock (_ghWindowsLock)
            {
                GHWindow ghwin = _ghWindows[winHandle];
                if (ghwin != null)
                {
                    if (ghwin.WindowType == GHWinType.Map)
                        _mapWindowId = 0;
                    else if (ghwin.WindowType == GHWinType.Message)
                        _messageWindowId = 0;
                    else if (ghwin.WindowType == GHWinType.Status)
                        _statusWindowId = 0;
                    DestroyGHWindow(ghwin);
                }
                _ghWindows[winHandle] = null;
            }
        }

        private void DestroyGHWindow(GHWindow ghwin)
        {
            if (ghwin == null)
                return;
            ghwin.Visible = false;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DestroyWindowView, ghwin.WindowID));
            if (ghwin.WindowType == GHWinType.Menu && ghwin.MenuInfo != null && ghwin.MenuInfo.MenuCloseUponDestroy)
            {
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideMenuPage, ghwin.WindowID));
            }
        }

        public void ClientCallback_ClearGHWindow(int winHandle)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ClearWindow, winHandle);
            }

            if (winHandle < 0)
                return;
            ClearGHWindow(_ghWindows[winHandle]);
        }

        private void ClearGHWindow(GHWindow win)
        {
            if (win == null)
                return;

            switch (win.WindowType)
            {
                case GHWinType.Map:
                    ClearMap();
                    break;
                case GHWinType.Message:
                    ClearTransientMessage();
                    break;
            }

            win.PutStrs.Clear();
            win.SetWidthHeight(0, 0);
            win.CursX = 0;
            win.CursY = 0;

            if (win.WindowType != GHWinType.Status || (ActiveGamePage?.ClassicStatusBar ?? true))
            {
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindow, win.WindowID, win.Publish()));
            }
        }

        public void SyncStatusWindow()
        {
            GamePage gamePage = ActiveGamePage;
            if (gamePage == null)
                return;

            if (_statusWindowId > 0 && _statusWindowId < GHConstants.MaxGHWindows && _ghWindows[_statusWindowId] != null)
            {
                gamePage.UpdateGHWindow(_statusWindowId, _ghWindows[_statusWindowId].Publish());
            }
        }

        public void ClientCallback_DisplayGHWindow(int winHandle, byte blocking)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DisplayWindow, winHandle, blocking);
            }

            if (winHandle < 0)
                return;
            bool ismenu = false;
            bool istext = false;
            bool ismap = false;
            //lock (_ghWindowsLock)
            {
                if (_ghWindows[winHandle] != null)
                {
                    if(!PlayingReplay || !GHApp.IsReplaySearching)
                    {
                        DisplayGHWindow(_ghWindows[winHandle]);
                    }
                    else
                    {
                        _ghWindows[winHandle].Visible = true;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindowVisibility, winHandle, true));
                    }
                    ismenu = (_ghWindows[winHandle].WindowType == GHWinType.Menu);
                    istext = (_ghWindows[winHandle].WindowType == GHWinType.Text);
                    ismap = (_ghWindows[winHandle].WindowType == GHWinType.Map);
                    if (ismenu || istext)
                        GHApp.AddSentryBreadcrumb("DisplayGHWindow: Displaying " + _ghWindows[winHandle].WindowType.ToString() + " Window", GHConstants.SentryGnollHackCallbackCategoryName);
                }
            }

            if((blocking != 0 && ismap) || ismenu || istext)
            {
                if((PlayingReplay && !GHApp.IsReplaySearching) || FastForwardGameOver)
                {
                    if(!FastForwardGameOver)
                        WaitAndCheckPauseReplay(GHConstants.ReplayDisplayWindowDelay);
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideTextWindow));
                }
                else
                {
                    int res = GetCharCore(ismap ? GHKeyWaitKind.GetChar : GHKeyWaitKind.UiWait); /* A blocking map waits for any key; a menu or text window until it is dismissed */
                }
            }
        }

        private void DisplayGHWindow(GHWindow win)
        {
            if (win == null)
                return;

            win.Visible = true;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindowVisibility, win.WindowID, true));
            if (win.WindowType == GHWinType.Menu || win.WindowType == GHWinType.Text)
            {
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindow, win.WindowID, win.Publish()));
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayWindowView, win.WindowID));
            }
        }

        public void ClientCallback_ExitWindows(string str)
        {
            Debug.WriteLine("ClientCallback_ExitWindows");
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ExitWindows, str);
            }

            ClientCallback_RawPrint(str);

            if (!string.IsNullOrWhiteSpace(str) && !GHApp.IsReplaySearching)
                Thread.Sleep(GHConstants.ExitWindowsWithStringDelay);

            //lock (_ghWindowsLock)
            {
                for(int winHandle = 0; winHandle <= _lastWindowHandle && winHandle < GHConstants.MaxGHWindows; winHandle++)
                {
                    GHWindow ghwin = _ghWindows[winHandle];
                    if (ghwin == null)
                        continue;
                    if (ghwin.WindowType == GHWinType.Map)
                        _mapWindowId = 0;
                    else if (ghwin.WindowType == GHWinType.Message)
                        _messageWindowId = 0;
                    else if (ghwin.WindowType == GHWinType.Status)
                        _statusWindowId = 0;

                    //ghwin.Destroy();
                    DestroyGHWindow(ghwin);
                    _ghWindows[winHandle] = null;
                }
                _lastWindowHandle = 0; /* As in a new game: a replay continuing across a restart creates its windows again from handle 0 */
            }
        }

        public void ClientCallback_PutStrEx(int win_id, string str, int attributes, int color, int append)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PutStrEx, win_id, str, attributes, color, append);
            }
            if (win_id < 0 || win_id >= GHConstants.MaxGHWindows || _ghWindows[win_id] == null || str == null)
                return;

            if (_ghWindows[win_id].WindowPrintStyle == GHWindowPrintLocations.RawPrint)
            {
                RawPrintEx(str, attributes, color, false);
            }
            else
            {
                _ghWindows[win_id].PutStrEx(attributes, str, append, color);
            }
        }

        public void ClientCallback_PutStrEx2(int win_id, string str, IntPtr attributes_ptr, IntPtr colors_ptr, int attr, int color, int append)
        {
            if (win_id < 0 || win_id >= GHConstants.MaxGHWindows || _ghWindows[win_id] == null || str == null)
                return;

            int str_length = str.Length;

            byte[] attributes = new byte[str_length + 1];
            for (int i = 0; i < str_length; i++)
                attributes[i] = (int)MenuItemAttributes.None;
            attributes[str_length] = 0;

            if (attributes_ptr != IntPtr.Zero)
            {
                Marshal.Copy(attributes_ptr, attributes, 0, str_length + 1);
            }

            byte[] colors = new byte[str_length + 1];
            for (int i = 0; i < str_length; i++)
                colors[i] = (int)NhColor.NO_COLOR;
            colors[str_length] = 0;

            if (colors_ptr != IntPtr.Zero)
            {
                Marshal.Copy(colors_ptr, colors, 0, str_length + 1);
            }

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PutStrEx2, win_id, str, attributes, colors, attr, color, append);
            }
            if (_ghWindows[win_id].WindowPrintStyle == GHWindowPrintLocations.RawPrint)
            {
                RawPrintEx2(str, attributes, colors, attr, color, false);
            }
            else
            {
                _ghWindows[win_id].PutStrEx2(str, attributes_ptr != IntPtr.Zero ? attributes : null, colors_ptr != IntPtr.Zero ? colors : null, attr, color, append);
            }
        }

        public void ClientCallback_StartMenu(int winid, int style, int glyph, ulong mflags)
        {
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("StartMenu");
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.StartMenu, winid, style, glyph, mflags);
            }

            //lock (_ghWindowsLock)
            {
                if (winid >= 0 && winid < GHConstants.MaxGHWindows && _ghWindows[winid] != null)
                {
                    /* Do not dispose old MenuInfo's GHMenuItems here;
                     * the render thread may still hold references to the
                     * same GHMenuItem objects (via its ObservableCollection
                     * copy) and actively use their text blobs and
                     * GlyphImageSource. The old items will be GC'd once
                     * both threads release their references. */
                    GHMenuInfo menuInfo = new GHMenuInfo((ghmenu_styles)style);
                    menuInfo.StartFlags = mflags;
                    _ghWindows[winid].MenuInfo = menuInfo;
                }
            }
        }
        public void ClientCallback_AddMenu(int winid, int glyph, long identifier, char accel, char groupaccel, int attr, int color, string text, byte presel)
        {
            ClientCallback_AddExtendedMenu(winid, glyph, identifier, accel, groupaccel, attr, color, text, presel,
                0, 0UL, 0UL, '\0', '\0', 0UL, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        }
        public void ClientCallback_AddExtendedMenu(int winid, int glyph, long identifier, char accel, char groupaccel, int attr, int color, string text, byte presel, 
            int maxcount, ulong oid, ulong mid, char headingaccel, char special_mark, ulong menuflags, byte dataflags, int style, 
            IntPtr otmpdata_ptr, IntPtr otypdata_ptr, IntPtr attrs_ptr, IntPtr colors_ptr)
        {
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("AddExtendedMenu");
            Obj otmpdata = otmpdata_ptr == IntPtr.Zero ? new Obj() : (Obj)Marshal.PtrToStructure(otmpdata_ptr, typeof(Obj));
            ObjClassData otypdata = otypdata_ptr == IntPtr.Zero ? new ObjClassData() : (ObjClassData)Marshal.PtrToStructure(otypdata_ptr, typeof(ObjClassData));
            byte[] attrs = null;
            byte[] colors = null;
            int attrs_colors_size = text?.Length + 1 ?? 0;
            if (attrs_ptr != IntPtr.Zero && colors_ptr != IntPtr.Zero && attrs_colors_size > 0)
            {
                attrs = new byte[attrs_colors_size];
                colors = new byte[attrs_colors_size];
                Marshal.Copy(attrs_ptr, attrs, 0, attrs_colors_size);
                Marshal.Copy(colors_ptr, colors, 0, attrs_colors_size);
            }

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.AddExtendedMenu, winid, glyph, identifier, accel, groupaccel, attr, color, text, presel,
                    maxcount, oid, mid, headingaccel, special_mark, menuflags, dataflags, style, otmpdata, otypdata, attrs, colors);
            }

            //lock (_ghWindowsLock)
            {
                if (winid >= 0 && winid < GHConstants.MaxGHWindows && _ghWindows[winid] != null && _ghWindows[winid].MenuInfo != null)
                {
                    bool useNumItems = (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_NUM_ITEMS) != 0;
                    /* A radial-only or long-tap-only row takes no automatic accelerator, so that the list's letters stay as they are */
                    bool radialOnly = (menuflags & (ulong)MenuFlags.MENU_FLAGS_RADIAL_ONLY) != 0;
                    bool longTapOnly = (menuflags & (ulong)MenuFlags.MENU_FLAGS_LONG_TAP_ONLY) != 0;
                    GHMenuItem mi = new GHMenuItem(_ghWindows[winid].MenuInfo, GHApp.NoGlyph, ActiveGamePage, identifier,
                        accel == 0 && identifier != 0 && !radialOnly && !longTapOnly ? _ghWindows[winid].MenuInfo.AutoAccelerator : accel, groupaccel, special_mark,
                        attr, color, attrs, colors, glyph,
                        (menuflags & (ulong)MenuFlags.MENU_FLAGS_ACTIVE) != 0,
                        (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_COLOR_FOR_SUFFIXES) != 0,
                        (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_SPECIAL_SYMBOLS) != 0,
                        (dataflags & (byte)MenuDataFlags.MENU_DATAFLAGS_HAS_OBJECT_DATA) != 0 ? new ObjectDataItem(otmpdata, otypdata, (dataflags & (byte)MenuDataFlags.MENU_DATAFLAGS_HALLUCINATED) != 0) : null,
                        text, 
                        (presel != 0) ? -1 : 0,
                        useNumItems,
                        useNumItems ? maxcount : 0,
                         (menuflags & (ulong)MenuFlags.MENU_FLAGS_BUTTON_STYLE) != 0,
                         (menuflags & (ulong)MenuFlags.MENU_FLAGS_AUTO_CLICK_OK) != 0,
                         (presel != 0),
                         maxcount,
                         oid,
                         mid,
                         headingaccel,
                         menuflags
                        );

                    //mi.Glyph = glyph;
                    //mi.UseUpperSide = (menuflags & (ulong)MenuFlags.MENU_FLAGS_ACTIVE) != 0;
                    //mi.UseColorForSuffixes = (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_COLOR_FOR_SUFFIXES) != 0;
                    //mi.UseSpecialSymbols = (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_SPECIAL_SYMBOLS) != 0;
                    //if ((dataflags & (byte)MenuDataFlags.MENU_DATAFLAGS_HAS_OBJECT_DATA) != 0)
                    //{
                    //    ObjectDataItem odi = new ObjectDataItem(otmpdata, otypdata, (dataflags & (byte)MenuDataFlags.MENU_DATAFLAGS_HALLUCINATED) != 0);
                    //    mi.ObjData = odi;
                    //}
                    //mi.Text = text;
                    //mi.Count = (presel != 0) ? -1 : 0;
                    //mi.UseNumItems = (menuflags & (ulong)MenuFlags.MENU_FLAGS_USE_NUM_ITEMS) != 0;
                    //mi.NumItems = mi.UseNumItems ? maxcount : 0;
                    //mi.IsButtonStyle = (menuflags & (ulong)MenuFlags.MENU_FLAGS_BUTTON_STYLE) != 0;
                    //mi.IsAutoClickOk = (menuflags & (ulong)MenuFlags.MENU_FLAGS_AUTO_CLICK_OK) != 0;
                    //mi.Selected = (presel != 0);
                    //mi.MaxCount = maxcount;
                    //mi.Oid = oid;
                    //mi.Mid = mid;
                    //mi.HeadingGroupAccelerator = headingaccel;
                    //mi.Flags = menuflags;
                    mi.ItemStyle = style;
                    if (radialOnly)
                        _ghWindows[winid].MenuInfo.RadialOnlyItems.Add(mi);
                    else
                        _ghWindows[winid].MenuInfo.MenuItems.Add(mi);
                }
            }
        }

        public void ClientCallback_EndMenu(int winid, string prompt, string subtitle)
        {
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("EndMenu");
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.EndMenu, winid, prompt, subtitle);
            }
            GHApp.AddSentryBreadcrumb("EndMenu: " + (prompt != null ? prompt : "no prompt") + ", " + (subtitle != null ? subtitle : "no subtitle"), GHConstants.SentryGnollHackCallbackCategoryName);

            //lock (_ghWindowsLock)
            {
                if (winid >= 0 && winid < GHConstants.MaxGHWindows && _ghWindows[winid] != null && _ghWindows[winid].MenuInfo != null)
                {
                    _ghWindows[winid].MenuInfo.Header = prompt;
                    _ghWindows[winid].MenuInfo.Subtitle = subtitle;
                }
            }
        }

        bool DoShowMenu(int winid, int how)
        {
            bool enqueued = false;
            if (winid >= 0 && winid < GHConstants.MaxGHWindows && _ghWindows[winid] != null && _ghWindows[winid].MenuInfo != null)
            {
                SelectionMode smode = (SelectionMode)how;
                _ghWindows[winid].MenuInfo.SelectionHow = smode;

                /* Clear menu response */
                _ghWindows[winid].SelectedMenuItems = null;
                _ghWindows[winid].WasCancelled = false;

                GHPublishedWindow clonedWindow = _ghWindows[winid].Publish();
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindow, winid, clonedWindow));
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowMenuPage, clonedWindow, clonedWindow.MenuInfo));
                enqueued = true;
            }
            return enqueued;
        }

        public int Replay_SelectMenu(int winid, int how, int cnt)
        {
            bool enqueued = DoShowMenu(winid, how);
            if(enqueued)
            {
                WaitAndCheckPauseReplay(GHConstants.ReplayMenuDelay);
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideMenuPage));
            }
            return cnt;
        }

        public void AddSelectMenuBreadcrumb(List<GHMenuItem> selectedMenuItems)
        {
            if (selectedMenuItems == null)
                return;

            int cnt = selectedMenuItems.Count;
            if (cnt == 1)
            {
                string text = selectedMenuItems[0].Text;
                if (!string.IsNullOrEmpty(text))
                    GHApp.AddSentryBreadcrumb("SelectMenu: " + text, GHConstants.SentryGnollHackCallbackCategoryName);
                else
                    GHApp.AddSentryBreadcrumb("SelectMenu: 1 item selected, no text", GHConstants.SentryGnollHackCallbackCategoryName);
            }
            else
            {
                StringBuilder builder = new StringBuilder(32 + 128 * cnt);
                builder.Append("SelectMenu: ");
                builder.Append(cnt.ToString());
                builder.Append(" items selected: ");
                int i = 0;
                foreach (GHMenuItem mi in selectedMenuItems)
                {
                    i++;
                    builder.Append(!string.IsNullOrEmpty(mi.Text) ? mi.Text : "(no text)");
                    if (i == 10 && cnt > 10)
                    {
                        /* Print at most 10 items */
                        builder.Append("...");
                        break;
                    }
                    if (i < cnt)
                        builder.Append(", ");
                }
                GHApp.AddSentryBreadcrumb(builder.ToString(), GHConstants.SentryGnollHackCallbackCategoryName);
            }
        }

        public int ClientCallback_SelectMenu(int winid, int how, out IntPtr picklistptr, out int listsize)
        {
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("SelectMenu");
            Debug.WriteLine("ClientCallback_SelectMenu");

            bool enqueued = DoShowMenu(winid, how);
            _abortShowMenuPage = false;
            _requestSwapWeapon = false;

            if (enqueued)
            {
                bool continuepolling = true;
                int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                while (continuepolling)
                {
                    //lock (_ghWindowsLock)
                    {
                        if (_ghWindows[winid] == null)
                            continuepolling = false;
                        else
                            continuepolling = (_ghWindows[winid].SelectedMenuItems == null);
                    }
                    if (!continuepolling || FastForwardGameOver || _abortShowMenuPage)
                        break;

                    Thread.Sleep(GHConstants.PollingInterval);
                    PollResponseQueue();
                }
                EndKeyWait(savedKeyWait);
            }

            /* Handle result */
            int cnt = 0;
            long[] picklist = null;

            IntPtr arrayptr;

            //lock (_ghWindowsLock)
            {
                if (_requestSwapWeapon)
                    cnt = -2;
                else if (_abortShowMenuPage || winid < 0 || winid >= GHConstants.MaxGHWindows || _ghWindows[winid] == null || _ghWindows[winid].SelectedMenuItems == null || _ghWindows[winid].WasCancelled || FastForwardGameOver)
                    cnt = -1;
                else if (_ghWindows[winid].SelectedMenuItems.Count <= 0)
                    cnt = 0;
                else
                {
                    cnt = _ghWindows[winid].SelectedMenuItems.Count;
                    /* Three values per row, as menu_item: identifier, count and MENU_ITEMFLAGS_* */
                    picklist = new long[cnt * 3];
                    ulong startFlags = _ghWindows[winid].MenuInfo != null ? _ghWindows[winid].MenuInfo.StartFlags : 0UL;
                    bool stashToggles = (startFlags & (ulong)GHMenuStartFlags.StashToggles) != 0;
                    bool stashDefault = (startFlags & (ulong)GHMenuStartFlags.StashByDefault) != 0;
                    for(int i = 0; i < cnt; i++)
                    {
                        GHMenuItem selectedItem = _ghWindows[winid].SelectedMenuItems[i];
                        picklist[3 * i] = selectedItem.Identifier;
                        picklist[3 * i + 1] = (long)selectedItem.Count;
                        /* A row whose stash mark differs from the menu's default is marked toggled */
                        picklist[3 * i + 2] = stashToggles && selectedItem.IsStashMarked != stashDefault
                            ? (long)MenuItemFlags.MENU_ITEMFLAGS_STASH_TOGGLED : (long)MenuItemFlags.MENU_ITEMFLAGS_NONE;
                    }
                    AddSelectMenuBreadcrumb(_ghWindows[winid].SelectedMenuItems);
                }
                long i64var = 0;
                int size = (picklist == null ? 0 : picklist.Length);
                if (cnt < 1)
                    arrayptr = Marshal.AllocHGlobal(Marshal.SizeOf(i64var) * 1); /* One int */
                else
                {
                    arrayptr = Marshal.AllocHGlobal(Marshal.SizeOf(i64var) * size);
                    Marshal.Copy(picklist, 0, arrayptr, size);
                }
            }

            picklistptr = arrayptr;
            _outGoingIntPtr = arrayptr;
            listsize = cnt < 1 ? 1 : cnt * 3;

            _abortShowMenuPage = false;
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SelectMenu, winid, how, picklist, listsize, cnt);
            }
            return cnt;
        }

        private IntPtr _outGoingIntPtr;

        public void ClientCallback_FreeMemory(IntPtr ptr)
        {
            //RecordFunctionCall(RecordedFunctionID.FreeMemory);

            IntPtr inComingIntPtr = ptr;
            bool issame = (inComingIntPtr == _outGoingIntPtr);
            if (!issame)
                Debug.WriteLine("Not same");

            Marshal.FreeHGlobal(issame ? ptr : _outGoingIntPtr);
        }

        public void ClientCallback_OutRip(int winid, string plname, int points, string killer, string time)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.OutRip, winid, plname, points, killer, time);
            }

            if (FastForwardGameOver)
                return;

            if (_ghWindows[winid] != null)
            {
                GHPublishedWindow clonedWindow = _ghWindows[winid].Publish();
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UpdateGHWindow, winid, clonedWindow));
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowOutRipPage, clonedWindow, new GHOutRipInfo(plname, points, killer, time)));
            }

            int res = ClientCallback_nhgetch();
            if(PlayingReplay || FastForwardGameOver)
            {
                /* Only like this for replay, as normal hiding code is a bit more robust */
                if (!FastForwardGameOver && !GHApp.StopReplay && !GHApp.IsReplaySearching) /* No pause, since outrip page hides the controls */
                {
                    GHApp.WaitReplayDelay((int)(GHConstants.ReplayOutripDelay / GHApp.ReplaySpeed));
                    GHApp.FmodService?.PollTasks();
                }

                //lock (_ghWindowsLock)
                {
                    if (_ghWindows[winid] != null)
                    {
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideOutRipPage));
                    }
                }
            }
        }
    }
}
