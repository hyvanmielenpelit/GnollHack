using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* Menu: the menu callbacks: starting a menu, adding its items, ending and showing it, the player's
       selection and its replay, and ClientCallback_FreeMemory, which frees the selection list handed to
       the engine. */
    public sealed partial class GHGame
    {
        private IntPtr _outGoingIntPtr;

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

            if (cnt == -1 && how != (int)SelectionMode.None)
                _macroRunner.StopByPlayer();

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

        public void ClientCallback_FreeMemory(IntPtr ptr)
        {
            //RecordFunctionCall(RecordedFunctionID.FreeMemory);

            IntPtr inComingIntPtr = ptr;
            bool issame = (inComingIntPtr == _outGoingIntPtr);
            if (!issame)
                Debug.WriteLine("Not same");

            Marshal.FreeHGlobal(issame ? ptr : _outGoingIntPtr);
        }
    }
}
