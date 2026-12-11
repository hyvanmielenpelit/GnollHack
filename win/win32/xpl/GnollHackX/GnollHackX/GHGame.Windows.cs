using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Windows: the window table and the callbacks that work on a window handle: creating, clearing,
       displaying and destroying windows, putting text into them, and the tombstone. The menus are in
       GHGame.Menu.cs, and the message history that the message window shows is in GHGame.Messages.cs. */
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
