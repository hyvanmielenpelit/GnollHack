using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Effects: the callbacks that display floating, screen and popup texts and GUI effects. */
    public sealed partial class GHGame
    {
        public void ClientCallback_DisplayFloatingText(int x, int y, string text, int style, int attr, int color, ulong tflags)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DisplayFloatingText, x, y, text, style, attr, color, tflags);
            }

            DisplayFloatingTextData floatingTextData = new DisplayFloatingTextData();
            floatingTextData.x = x;
            floatingTextData.y = y;
            floatingTextData.text = text;
            floatingTextData.style = style;
            floatingTextData.attr = attr;
            floatingTextData.color = color;
            floatingTextData.tflags = tflags;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayFloatingText, floatingTextData));
        }

        public void ClientCallback_DisplayScreenText(string text, string supertext, string subtext, int style, int attr, int color, ulong tflags)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DisplayScreenText, text, supertext, subtext, style, attr, color, tflags);
            }

            _screenTextSet = false;
            if ((tflags & 2UL) != 0)
            {
                DisplayConditionTextData data = new DisplayConditionTextData();
                data.text = text.Trim();
                data.style = style;
                data.attr = attr;
                data.color = color;
                data.tflags = tflags;
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayConditionText, data));
            }
            else
            {
                DisplayScreenTextData data = new DisplayScreenTextData();
                data.text = text;
                data.supertext = supertext;
                data.subtext = subtext;
                data.style = style;
                data.attr = attr;
                data.color = color;
                data.tflags = tflags;
                RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayScreenText, data));
            }

            if ((tflags & 1UL) != 0)
            {
                /* Blocking call */
                int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
                while (!_screenTextSet)
                {
                    Thread.Sleep(GHConstants.PollingInterval);
                    PollResponseQueue();
                }
                EndKeyWait(savedKeyWait);

                int cnt = 0;
                long countervalue;
                GamePage gamePage = ActiveGamePage;
                if (gamePage == null)
                    return;
                do
                {
                    countervalue = MainCounterValue;
                    lock (gamePage._screenTextLock)
                    {
                        if (gamePage._screenText != null)
                        {
                            if (gamePage._screenText.IsFinished(countervalue))
                                break;
                        }
                        else
                            break;
                    }
                    Thread.Sleep(GHConstants.PollingInterval);
                    GHApp.FmodService?.PollTasks();
                    cnt++;
                } while (cnt < 2000);
            }
        }

        public void ClientCallback_DisplayPopupText(string text, string title, int style, int attr, int color, int glyph, ulong tflags)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DisplayPopupText, text, title, style, attr, color, glyph, tflags);
            }

            DisplayScreenTextData data = new DisplayScreenTextData();
            data.text = text;
            data.supertext = title;
            data.subtext = title;
            data.style = style;
            data.attr = attr;
            data.color = color;
            data.glyph = glyph;
            data.tflags = tflags;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayPopupText, data));

            int val = GetCharCore(GHKeyWaitKind.UiWait); /* Until the popup is dismissed */
            if(PlayingReplay)
                WaitAndCheckPauseReplay(GHConstants.ReplayPopupDelay);
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HidePopupText));
        }

        public void ClientCallback_DisplayGUIEffect(int style, int subtype, int x, int y, int x2, int y2, ulong tflags)
        {
            if (_isWarmingUpCallbacks)
                return;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DisplayGUIEffect, style, subtype, x, y, x2, y2, tflags);
            }

            DisplayGUIEffectData effectData = new DisplayGUIEffectData();
            effectData.style = style;
            effectData.subtype = subtype;
            effectData.x = x;
            effectData.y = y;
            effectData.x2 = x2;
            effectData.y2 = y2;
            effectData.tflags = tflags;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayGUIEffect, effectData));
        }
    }
}
