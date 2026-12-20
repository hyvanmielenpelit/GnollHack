using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using GnollHackX.Performance;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Input: the engine's input event hook ClientCallback_get_nh_event, and the callbacks that block the game
       thread until the player answers: key and position input, yes-no questions, line input and the special
       views, with ClientCallback_UIHasInput. The key wait state and PollResponseQueue, which they wait on,
       are in GHGame.Requests.cs. */
    public sealed partial class GHGame
    {
        public void ClientCallback_get_nh_event()
        {
            GHFrameTimeline.NoteGameThreadJit();
            Debug.WriteLine("ClientCallback_get_nh_event");
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.GetEvent);
            }
        }

        public int ClientCallback_nhgetch()
        {
            return GetCharCore(GHKeyWaitKind.GetChar);
        }

        /* nhgetch, with the wait published as kind */
        private int GetCharCore(GHKeyWaitKind kind)
        {
            Debug.WriteLine("ClientCallback_nhgetch");
            WriteFunctionCallsAndCheckEnd();

            if (PlayingReplay)
            {
                if (!GHApp.IsReplaySearching)
                {
                    GHApp.WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / GHApp.ReplaySpeed));
                    GHApp.FmodService?.PollTasks();
                }
                return 0;
            }
            if (FastForwardGameOver)
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.GetChar, 0);
                }
                return 0;
            }

            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.GetChar));
            RefreshKeyInputState();
            int res = 0;
            int savedKeyWait = BeginKeyWait(kind);
            try
            {
                /* A keyboard key that resolves to no code is dropped, and the wait goes on */
                do
                {
                    while (_inputBufferLocation < 0)
                    {
                        Thread.Sleep(GHConstants.PollingInterval);
                        PollResponseQueue();
                        if (FastForwardGameOver)
                        {
                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.GetChar, 0);
                            }
                            return 0;
                        }
                    }
                } while (!TakeInputCode(kind, out res));
            }
            finally
            {
                EndKeyWait(savedKeyWait);
            }
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.GetChar, res);
            }
            return res;
        }

        private readonly int[] _resolvedKeyCodes = new int[2];   /* game thread */
        private readonly byte[] _keyInputState = new byte[GHKeyBindingsEngineState.StateLength]; /* game thread */
        private bool _keyResolveExceptionReported = false; /* game thread; one report per game */

        /* Game thread: takes the first entry of the input buffer as the code the read returns. A keyboard key is
           resolved in the context of the read: with no code it is dropped and false is returned; with two codes the
           second goes to the front of the buffer. */
        private bool TakeInputCode(GHKeyWaitKind kind, out int code)
        {
            GHKeyIdentity identity;
            int first = RemoveFirstInputEntry(out identity);
            if (first != KeyboardKeyPlaceholder)
            {
                code = first;
                return true;
            }

            int count = ResolveKeyboardKey(identity, kind, _resolvedKeyCodes);
            if (count <= 0)
            {
                code = 0;
                return false;
            }
            if (count > 1)
                InsertFirstInputCode(_resolvedKeyCodes[1]);
            code = _resolvedKeyCodes[0];
            return true;
        }

        /* Game thread: the codes of a keyboard key in a read of this kind, with the engine's key input state read now.
           A resolver exception drops the key; the first one in a game is reported. */
        private int ResolveKeyboardKey(GHKeyIdentity identity, GHKeyWaitKind kind, int[] codes)
        {
            bool engineSupport = GHApp.KeyBindingsEngineSupport;
            byte[] state24 = engineSupport && ReadKeyInputState() ? _keyInputState : null;
            try
            {
                return GHKeyMapResolver.Current.Resolve(identity, ToKeyReadKind(kind), state24, engineSupport, GHApp.GetKeyResolveLookups(this), codes);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ResolveKeyboardKey: " + ex.Message);
                if (!_keyResolveExceptionReported)
                {
                    _keyResolveExceptionReported = true;
                    GHApp.ReportCaughtException(ex);
                }
                return 0;
            }
        }

        private static GHKeyReadKind ToKeyReadKind(GHKeyWaitKind kind)
        {
            switch (kind)
            {
                case GHKeyWaitKind.PosKey:
                    return GHKeyReadKind.PosKey;
                case GHKeyWaitKind.GetChar:
                    return GHKeyReadKind.GetChar;
                case GHKeyWaitKind.Direction:
                    return GHKeyReadKind.Direction;
                case GHKeyWaitKind.YnFunction:
                    return GHKeyReadKind.YnFunction;
                case GHKeyWaitKind.UiWait:
                    return GHKeyReadKind.UiWait;
                default:
                    return GHKeyReadKind.None;
            }
        }

        /* Game thread: reads the engine's key input state into _keyInputState; GHApp re-reads the command table when
           Cmd.serialno has changed */
        private bool ReadKeyInputState()
        {
            IGnollHackService gnollHackService = GHApp.GnollHackService;
            if (gnollHackService == null || !gnollHackService.GetKeyInputState(_keyInputState))
                return false;
            GHApp.NoteKeyInputState(this, _keyInputState);
            return true;
        }

        /* Game thread, before a key wait: keeps the published key input state current, so that a number_pad change made
           with O is followed even when no keyboard key is read */
        private void RefreshKeyInputState()
        {
            if (GHApp.HasLiveKeyBindings(this))
                ReadKeyInputState();
        }

        public int ClientCallback_nh_poskey(out int x, out int y, out int mod)
        {
            GHFrameTimeline.NoteGameThreadJit();
            Debug.WriteLine("ClientCallback_nh_poskey");
            WriteFunctionCallsAndCheckEnd();

            x = 0;
            y = 0;
            mod = 0;

            if (PlayingReplay)
            {
                if (!GHApp.IsReplaySearching)
                {
                    GHApp.WaitReplayDelay((int)(GHConstants.ReplayStandardDelay / GHApp.ReplaySpeed));
                    GHApp.FmodService?.PollTasks();
                }
                return 0;
            }
            if (FastForwardGameOver)
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.PosKey, x, y, mod, 0);
                }
                return 0;
            }

            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PosKey));
            RefreshKeyInputState();
            int res = GHConstants.CancelChar;
            int savedKeyWait = BeginKeyWait(GHKeyWaitKind.PosKey);
            try
            {
                /* A keyboard key that resolves to no code is dropped, and the wait goes on */
                do
                {
                    while (_inputBufferLocation < 0)
                    {
                        if (_touchLocSet)
                        {
                            _touchLocSet = false;
                            /* A cursor move belongs to a getpos() that accepts one: a hover while the hover flag is up, a click off the cursor while an area is aimed; one that outlived it is dropped, as the main command loop would take it for a click */
                            if (_touchLocMod == (int)NhGetPosMods.ClickMoveCursor && !IsHoverEnabledActive && !IsTargetingAreaActive)
                                continue;
                            x = _touchLocX;
                            y = _touchLocY;
                            mod = _touchLocMod;
                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.PosKey, x, y, mod, 0);
                            }
                            return 0;
                        }
                        Thread.Sleep(GHConstants.PollingInterval);
                        PollResponseQueue();
                        if (FastForwardGameOver)
                        {
                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.PosKey, x, y, mod, 0);
                            }
                            return 0;
                        }
                    }
                } while (!TakeInputCode(GHKeyWaitKind.PosKey, out res));
            }
            finally
            {
                EndKeyWait(savedKeyWait);
            }
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PosKey, x, y, mod, res);
            }
            return res;
        }

        public int ClientCallback_YnFunction(int style, int attr, int color, int glyph, string title, string question, string responses, string def, string descriptions, string introline, ulong ynflags)
        {
            if (_isWarmingUpCallbacks)
                return 0;

            /* A direction prompt whose answer is already in the input buffer, as a command's continuation key is. A
               keyboard key waits there unresolved and may resolve to no code, so it gets the prompt. */
            bool typedAhead = string.IsNullOrEmpty(responses) && !PlayingReplay && _inputBufferLocation >= 0
                && _inputBuffer[0] != KeyboardKeyPlaceholder;

            if (question != null && !typedAhead)
                RawPrintEx(question, attr, color, false);

            WriteFunctionCallsAndCheckEnd();

            if (FastForwardGameOver)
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.YnFunction, style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags, GHConstants.CancelChar);
                }
                return string.IsNullOrEmpty(responses) ? GHConstants.CancelChar : responses.Contains('q') ? 'q' : responses.Contains('n') ? 'n' : GHConstants.CancelChar;
            }

            if (string.IsNullOrEmpty(responses))
            {
                /* The buffered direction answers at once: no prompt, no key wait, which the UI thread could take
                   for a direction prompt, and no record, so that a replay shows no prompt either */
                int typed;
                if (typedAhead && TakeInputCode(GHKeyWaitKind.Direction, out typed))
                    return typed;

                GHApp.AddSentryBreadcrumb("YnFunction: ShowDirections Start", GHConstants.SentryGnollHackCallbackCategoryName);
                if ((ynflags & 1UL) != 0)
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowDirections, introline, descriptions)); //TODO: Show keyboard
                else
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowDirections, introline, descriptions));
                int res = GetCharCore(GHKeyWaitKind.Direction); /* Get direction / letter */
                if ((ynflags & 1UL) != 0)
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideDirections)); //TODO: Hide keyboard
                else
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideDirections));
                GHApp.AddSentryBreadcrumb("YnFunction: ShowDirections End: " + res, GHConstants.SentryGnollHackCallbackCategoryName);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.YnFunction, style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags, res);
                }
                return res;
            }
            else
            {
                GHApp.AddSentryBreadcrumb("YnFunction: " + (title != null ? title : "no title") + ", " + (question != null ? question : "no question") + ", " + (responses != null ? responses : "no responses") + ", " + (descriptions != null ? descriptions : "no descriptions"), GHConstants.SentryGnollHackCallbackCategoryName);
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowYnResponses, style, attr, color, glyph, title, question, responses, descriptions, introline, ynflags, string.IsNullOrEmpty(def) ? 0 : (int)def[0]));

                if (PlayingReplay)
                {
                    WaitAndCheckPauseReplay(GHConstants.ReplayYnDelay);
                }
                else
                {
                    int cnt = 0;
                    while (cnt < 5)
                    {
                        int val = GetCharCore(GHKeyWaitKind.YnFunction);
                        if (!string.IsNullOrEmpty(def) && (val == 0 || val == GHConstants.CancelChar))
                            val = (int)def[0];
                        string desc = "";
                        if (val < 0)
                        {
                            desc = "Numpad direction " + Math.Abs(val);
                            val = GHConstants.CancelChar;
                        }

                        string res = "n";
                        try
                        {
                            res = Char.ConvertFromUtf32(val);
                        }
                        catch(Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                        if (desc == "")
                            desc = res;

                        if (responses.Contains(res))
                        {
                            GHApp.AddSentryBreadcrumb("YnFunction: Result is " + val, GHConstants.SentryGnollHackCallbackCategoryName);
                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.YnFunction, style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags, val);
                            }
                            return val;
                        }

                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowYnResponses, style, attr, color, glyph, title, question, responses, descriptions, introline, ynflags, string.IsNullOrEmpty(def) ? 0 : (int)def[0]));
                        ClientCallback_RawPrint("'" + desc + "': Invalid input!");
                        cnt++;
                    }
                }
            }
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideYnResponses));
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.YnFunction, style, attr, color, glyph, title, question, responses, def, descriptions, introline, ynflags, GHConstants.CancelChar);
            }
            return !string.IsNullOrEmpty(def) ? def[0] : string.IsNullOrEmpty(responses) ? GHConstants.CancelChar : responses.Contains('q') ? 'q' : responses.Contains('n') ? 'n' : GHConstants.CancelChar;
        }

        public int Replay_GetLine(int style, int attr, int color, string query, string placeholder, string linesuffix, string introline, IntPtr out_string_ptr, string enteredLine)
        {
            return GetLine(style, attr, color, query, placeholder, linesuffix, introline, out_string_ptr, enteredLine);
        }

        public int ClientCallback_GetLine(int style, int attr, int color, string query, string placeholder, string linesuffix, string introline, IntPtr out_string_ptr)
        {
            if (_isWarmingUpCallbacks)
                return 0;

            return GetLine(style, attr, color, query, placeholder, linesuffix, introline, out_string_ptr, null);
        }

        private int GetLine(int style, int attr, int color, string query, string placeholder, string linesuffix, string introline, IntPtr out_string_ptr, string enteredLine)
        {
            Debug.WriteLine("ClientCallback_GetLine");
            GHApp.AddSentryBreadcrumb("GetLine: " + (query != null ? query : "no query"), GHConstants.SentryGnollHackCallbackCategoryName);

            if (query == null)
                query = "";

            string initialText = null;
            if ((style == (int)getline_types.GETLINE_GENERAL_PREFILLED
                 || style == (int)getline_types.GETLINE_GENERAL_PREFILLED_SELECTED)
                && out_string_ptr != IntPtr.Zero)
                initialText = GHUtils.PtrToEngineString(out_string_ptr);

            _getLineString = null;
            GHRequest getLineRequest = new GHRequest(this, GHRequestType.GetLine, query, placeholder, linesuffix, introline, style, attr, color);
            getLineRequest.InitialTextString = initialText;
            RequestQueue.Enqueue(getLineRequest);

            if (PlayingReplay)
            {
                WaitAndCheckPauseReplay(GHConstants.ReplayGetLineDelay1);
                if (!string.IsNullOrWhiteSpace(enteredLine) && enteredLine != "?" && enteredLine != '\x1B'.ToString()) /* If help or cancel button was pressed */
                {
                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.EnterGetLineText, enteredLine));
                    WaitAndCheckPauseReplay(GHConstants.ReplayGetLineDelay2);
                }
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideGetLine));
                return 0;
            }
            else
            {
                int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                while (_getLineString == null)
                {
                    Thread.Sleep(GHConstants.PollingInterval);
                    PollResponseQueue();
                }
                EndKeyWait(savedKeyWait);

                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.GetLine, style, attr, color, query, placeholder, linesuffix, introline, _getLineString);
                }

                byte[] utf8text = Encoding.UTF8.GetBytes(_getLineString);
                if (out_string_ptr != IntPtr.Zero)
                {
                    Marshal.Copy(utf8text, 0, out_string_ptr, utf8text.Length);
                    Marshal.WriteByte(out_string_ptr, utf8text.Length, 0);
                    GHApp.AddSentryBreadcrumb("GetLine: Result is 1: " + (_getLineString != null ? _getLineString : "no _getLineString"), GHConstants.SentryGnollHackCallbackCategoryName);
                    return 1;
                }
                else
                {
                    GHApp.AddSentryBreadcrumb("GetLine: Result is 0: out_string_ptr is IntPtr.Zero", GHConstants.SentryGnollHackCallbackCategoryName);
                    return 0;
                }
            }
        }

        public int ClientCallback_UIHasInput()
        {
            if (PlayingReplay)
                return 0;

            /* Queued responses, plus one for gamepad input that the gamepad's command gate holds back */
            int count = ResponseQueue.Count + (HasGamepadInputSignal() ? 1 : 0);
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.UIHasInput, count);
            }
            return count;
        }

        public int ClientCallback_OpenSpecialView(int viewtype, string text, string title, int attr, int color, long time_stamp)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.OpenSpecialView, viewtype, text, title, attr, color); //add time_stamp here later
            }
            switch (viewtype)
            {
                case (int)special_view_types.SPECIAL_VIEW_CHAT_MESSAGE:
                    break;
                case (int)special_view_types.SPECIAL_VIEW_SHOW_SPECIAL_EFFECT:
                    /* Do nothing currently */
                    break;
                case (int)special_view_types.SPECIAL_VIEW_GUI_TIPS:
                    {
                        if (PlayingReplay)
                        {
                            Debug.WriteLine("View GUI Tips in Replay");
                            break;
                        }

                        /* The guide explains the touch and mouse interface */
                        if (GHApp.GUITipsShown || GHGamepadService.IsActive)
                            break;

                        _guiTipsFinished = false;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.ShowGUITips));
                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                        while (!_guiTipsFinished)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            PollResponseQueue();
                        }
                        EndKeyWait(savedKeyWait);
                        break;
                    }
                case (int)special_view_types.SPECIAL_VIEW_CRASH_DETECTED:
                    {
                        if (PlayingReplay)
                        {
                            Debug.WriteLine("Crash Detected in Replay");
                            break;
                        }
                        _crashReportFinished = false;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.CrashReport));
                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                        while (!_crashReportFinished)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            PollResponseQueue();
                        }
                        EndKeyWait(savedKeyWait);
                        break;
                    }
                case (int)special_view_types.SPECIAL_VIEW_PANIC:
                    {
                        /* Already logged by IssueGuiCommand: Panic */

//                        if(!PlayingReplay)
//                        {
//#if SENTRY
//                            //SentrySdk.CaptureMessage("Panic: " + text);
//                            var sentryEvent = new SentryEvent();
//                            sentryEvent.SentryExceptions = new[]
//                            {
//                                new SentryException
//                                {
//                                    Type = "Panic",
//                                    Value = text,
//                                    Mechanism = new Mechanism
//                                    {
//                                        Type = "generic",
//                                        Description = "OpenSpecialView: SPECIAL_VIEW_PANIC"
//                                    }
//                                }
//                            };
//                            SentrySdk.CaptureEvent(sentryEvent);
//#endif
//                        }

                        _panicFinished = false;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.Panic, text));
                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                        while (!_panicFinished)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            PollResponseQueue();
                        }
                        EndKeyWait(savedKeyWait);
                        break;
                    }
                case (int)special_view_types.SPECIAL_VIEW_DEBUGLOG:
                    if (!string.IsNullOrWhiteSpace(text))
                        GHApp.MaybeWriteGHLog(text + (attr != 0 ? " [" + attr + "]" : ""));
                    break;
                case (int)special_view_types.SPECIAL_VIEW_MESSAGE:
                    {
                        if (PlayingReplay)
                        {
                            Debug.WriteLine("Message in Replay: " + text);
                            break;
                        }
                        _messageFinished = false;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.Message, title, text, null, null));
                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                        while (!_messageFinished)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            PollResponseQueue();
                        }
                        EndKeyWait(savedKeyWait);
                        break;
                    }
                case (int)special_view_types.SPECIAL_VIEW_HELP_DIR:
                    break;
                case (int)special_view_types.SPECIAL_VIEW_GUI_YN_CONFIRMATION_DEFAULT_Y:
                case (int)special_view_types.SPECIAL_VIEW_GUI_YN_CONFIRMATION_DEFAULT_N:
                    {
                        if (PlayingReplay)
                        {
                            Debug.WriteLine("YN Confirmation in Replay: " + title + ": " + text);
                            break;
                        }
                        char def = viewtype == (int)special_view_types.SPECIAL_VIEW_GUI_YN_CONFIRMATION_DEFAULT_Y ? 'y' : 'n'; ;
                        if (FastForwardGameOver)
                            return def;
                        _ynConfirmationFinished = false;
                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.YnConfirmation, title, text, "Yes", "No"));
                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                        while (!_ynConfirmationFinished)
                        {
                            Thread.Sleep(GHConstants.PollingInterval);
                            PollResponseQueue();
                            if (FastForwardGameOver)
                            {
                                EndKeyWait(savedKeyWait);
                                return def;
                            }
                        }
                        EndKeyWait(savedKeyWait);
                        return _ynConfirmationResult ? 'y' : 'n';
                    }
                case (int)special_view_types.SPECIAL_VIEW_SAVE_FILE_TRACKING_LOAD:
                case (int)special_view_types.SPECIAL_VIEW_SAVE_FILE_TRACKING_SAVE:
                    if(!PlayingReplay)
                    {
                        string filename = text;
                        try
                        {
                            if (time_stamp > 0)
                            {

                                //Calculate
                                if (!string.IsNullOrEmpty(filename) && File.Exists(filename))
                                {
                                    FileInfo fi = new FileInfo(filename);
                                    long length = fi.Length;
                                    string shaHashBase64 = "";
                                    using (var shaAlgorithm = SHA256.Create())
                                    {
                                        using (FileStream fs = File.OpenRead(filename))
                                        {
                                            byte[] shaHashbytes = shaAlgorithm.ComputeHash(fs);
                                            shaHashBase64 = Convert.ToBase64String(shaHashbytes);
                                        }
                                    }
                                    if (length > 0 && !string.IsNullOrEmpty(shaHashBase64))
                                    {
                                        //Start contacting server and saving the code to disk
                                        //Wait until contacting is done, or fails due to timeout etc.
                                        _saveFileTrackingFinished = -1;
                                        RequestQueue.Enqueue(new GHRequest(this, viewtype == (int)special_view_types.SPECIAL_VIEW_SAVE_FILE_TRACKING_LOAD ? GHRequestType.SaveFileTrackingLoad : GHRequestType.SaveFileTrackingSave, time_stamp, filename, length, shaHashBase64));
                                        int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                                        while (_saveFileTrackingFinished < 0)
                                        {
                                            Thread.Sleep(GHConstants.PollingInterval);
                                            PollResponseQueue();
                                        }
                                        EndKeyWait(savedKeyWait);
                                        return _saveFileTrackingFinished;
                                    }
                                    else
                                    {
                                        return 4;
                                    }
                                }
                                else
                                {
                                    return 3;
                                }
                            }
                            else
                            {
                                return 2;
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                            return 1;
                        }
                    }
                    break;
                default:
                    break;
            }
            return 0;
        }
    }
}
