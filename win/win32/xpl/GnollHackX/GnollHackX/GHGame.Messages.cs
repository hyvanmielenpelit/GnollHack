using System;
using System.Runtime.InteropServices;
using System.Text;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Messages: the message history and sending it to the page, the transient message, raw printing, and the
       callbacks that hand the history to the engine and take it back. */
    public sealed partial class GHGame
    {
        private GHMsgHistoryList _longer_message_history = new GHMsgHistoryList(GHConstants.MaxLongerMessageHistoryLength, GHConstants.MaxLongerMessageHistoryLength / 2);
        private bool _transientMessageShown = true; /* Engine thread only; starts true so a game's first clear reaches the page */

        public GHMsgHistorySpan GetMessages()
        {
            return _longer_message_history.CurrentSpan;
        }

        public void ClientCallback_RawPrint(string str)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.RawPrint, str);
            }
            RawPrintEx(str, (int)MenuItemAttributes.None, (int)NhColor.NO_COLOR, false);
        }

        public void ClientCallback_RawPrintBold(string str)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.RawPrintBold, str);
            }
            RawPrintEx(str, (int)MenuItemAttributes.Bold, (int)NhColor.NO_COLOR, false);
        }

        public void UpdateMessageHistory()
        {
            if (_useHideMessageHistory || _longer_message_history.Count == 0)
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PrintHistory)); /* Clear history */
            else
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PrintHistory, _useLongerMessageHistory ? _longer_message_history.CurrentSpan : _longer_message_history.GetSpanFromEnd(GHConstants.MaxMessageHistoryLength)));
        }

        public void AddNewMessage(GHMsgHistoryItem newmsg, bool isRestoring) //, bool updateMessageHistory, bool isFullRefresh, bool updateOnlyLongerHistory)
        {
            if (newmsg == null)
                return;

            if (newmsg.IsTransient)
            {
                ShowTransientMessage(newmsg);
                return;
            }
            ClearTransientMessage();

            if (!_longer_message_history.TryAdd(newmsg))
            {
                _longer_message_history = new GHMsgHistoryList(_longer_message_history);
                _longer_message_history.TryAdd(newmsg);
            }

            if(!isRestoring)
            {
                UpdateMessageHistory();
                SwitchOffLongerAndHideMessageHistory(); /* Just to make sure that it does not remain on the slow down the game */
            }
        }

        private void ShowTransientMessage(GHMsgHistoryItem msg)
        {
            _transientMessageShown = true;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PrintTransientMessage, msg));
        }

        private void ClearTransientMessage()
        {
            if (!_transientMessageShown)
                return;
            _transientMessageShown = false;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.PrintTransientMessage, (GHMsgHistoryItem)null));
        }

        public void SwitchOffLongerAndHideMessageHistory()
        {
            if (_useLongerMessageHistory && _longer_message_history.Count > GHConstants.MaxMessageHistoryLength)
            {
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UseLongerMessageHistory, false));
            }
            if (_useHideMessageHistory)
            {
                /* _useHideMessageHistory will be turned off by the response to this request */
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.UseHideMessageHistory, false));
            }
        }

        public void RawPrintEx(string str, int attr, int color, bool is_restoring)
        {
            GHMsgHistoryItem newmsg = new GHMsgHistoryItem(str, attr, color);
            AddNewMessage(newmsg, is_restoring);
        }

        public void RawPrintEx2(string str, byte[] attrs, byte[] colors, int attr, int color, bool is_restoring)
        {
            GHMsgHistoryItem newmsg = new GHMsgHistoryItem(str, attrs, colors, attr, color);
            AddNewMessage(newmsg, is_restoring);
        }

        private int _msgIndex = 0;
        public int ClientCallback_GetMsgHistory(IntPtr text_ptr, IntPtr attributes_ptr, IntPtr colors_ptr, byte init)
        {
            if (init != 0)
                _msgIndex = 0;

            int res = 0;
            if (_msgIndex < _longer_message_history.Count)
            {
                string text = _longer_message_history[_msgIndex].Text;
                int msgLength = text.Length;
                if (text_ptr != IntPtr.Zero)
                {
                    byte[] utf8text = Encoding.UTF8.GetBytes(text);
                    Marshal.Copy(utf8text, 0, text_ptr, utf8text.Length);
                    Marshal.WriteByte(text_ptr, utf8text.Length, 0);
                }
                if (attributes_ptr != IntPtr.Zero)
                {
                    if(_longer_message_history[_msgIndex].Attributes != null)
                    {
                        Marshal.Copy(_longer_message_history[_msgIndex].Attributes, 0, attributes_ptr, msgLength);
                    }
                    else
                    {
                        for (int i = 0; i < msgLength; i++)
                            Marshal.WriteByte(attributes_ptr, i, (byte)_longer_message_history[_msgIndex].Attribute);
                    }
                    Marshal.WriteByte(attributes_ptr, msgLength, 0);
                }
                if (colors_ptr != IntPtr.Zero)
                {
                    if (_longer_message_history[_msgIndex].Colors != null)
                    {
                        Marshal.Copy(_longer_message_history[_msgIndex].Colors, 0, colors_ptr, msgLength);
                    }
                    else
                    {
                        for(int i = 0; i < msgLength; i++)
                            Marshal.WriteByte(colors_ptr, i, (byte)_longer_message_history[_msgIndex].NHColor);
                    }
                    Marshal.WriteByte(colors_ptr, msgLength, 0);
                }

                _msgIndex++;
                if (_msgIndex < 0)
                    _msgIndex = 0;

                res = 1;
            }

            return res;
        }

        public void ClientCallback_PutMsgHistory(string msg, IntPtr attributes_ptr, IntPtr colors_ptr, byte is_restoring)
        {
            if (msg != null)
            {
                int str_length = msg.Length;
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

                RawPrintEx2(msg, attributes, colors, (int)MenuItemAttributes.None, (int)NhColor.NO_COLOR, is_restoring != 0);
            }
            else if (is_restoring != 0)
            {
                UpdateMessageHistory();
            }
        }

        internal string ExportFullMessageHistory()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Full Message History ===");
            sb.AppendLine($"Total messages: {_longer_message_history.Count}");
            sb.AppendLine();

            int index = 0;
            foreach (var msg in _longer_message_history)
            {
                sb.AppendLine($"[{index}] {msg.Text}");
                index++;
            }
            return sb.ToString();
        }
    }
}
