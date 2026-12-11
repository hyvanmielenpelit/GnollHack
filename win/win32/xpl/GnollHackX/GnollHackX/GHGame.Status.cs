using System;
using System.Runtime.InteropServices;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Status: the status fields and status buttons under StatusFieldLock, the condition names, and the here
       window's size and visibility. */
    public sealed partial class GHGame
    {
        public readonly object StatusFieldLock = new object();
        public readonly GHStatusField[] StatusFields = new GHStatusField[(int)NhStatusFields.MAXBLSTATS];
        /* Indexed by status_button_types; 1 when the button applies; guarded by StatusFieldLock */
        public readonly int[] StatusButtonValues = new int[(int)status_button_types.MAX_STATUS_BUTTONS];

        private int _hereWindowSize = GHConstants.DefaultHereWindowSize;
        /* Object rows the here window shows at most, below its header row; read by the render thread */
        public int HereWindowSize { get { return Interlocked.CompareExchange(ref _hereWindowSize, 0, 0); } }
        private int _hereWindowShown = 1;
        /* The engine's herewindow option; read by the render thread */
        public bool HereWindowShown { get { return Interlocked.CompareExchange(ref _hereWindowShown, 0, 0) != 0; } }

        public void ClientCallback_StatusInit(int reassessment)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.StatusInit, reassessment);
            }

            if (reassessment != 0)
                return;
            lock(StatusFieldLock)
            {
                for (int i = 0; i < (int)NhStatusFields.MAXBLSTATS; i++)
                {
                    StatusFields[i] = new GHStatusField();
                }
            }
        }

        public void ClientCallback_StatusFinish()
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.StatusFinish);
            }
        }

        public void ClientCallback_StatusEnable(int fieldidx, string nm, string fmt, byte enable)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.StatusEnable, fieldidx, nm, fmt, enable);
            }
            if (fieldidx >= 0 && fieldidx < (int)NhStatusFields.MAXBLSTATS)
            {
                lock (StatusFieldLock)
                {
                    StatusFields[fieldidx].Name = nm;
                    StatusFields[fieldidx].Format = fmt;
                    StatusFields[fieldidx].IsEnabled = enable != 0;
                }
            }
        }

        static public string[] cond_names_short = new string[(int)bl_conditions.NUM_BL_CONDITIONS] {
            "Stone", "Slime", "Strngl", "Suffoc", "FoodPois", "TermIll", "Blind",
            "Deaf", "Stun", "Conf", "Hallu", "Lev", "Fly", "Ride", "Slow", "Paral", 
            "Fear", "Sleep", "Cancl", "Silent", "Grab", "Rot", "Lyca", "Legs"
        };

        static public string[] cond_names_long = new string[(int)bl_conditions.NUM_BL_CONDITIONS] {
            "Petrifying", "Slimed", "Being Strangled", "Suffocating", "Food Poisoned", "Terminally Ill", "Blind",
            "Deaf", "Stunned", "Confused", "Hallucinating", "Levitating", "Flying", "Riding", "Slowed", "Paralyzed", 
            "Frightened", "Sleeping", "Cancelled", "Silenced", "Grabbed", "Mummy Rot", "Lycanthropy", "Wounded Legs"
        };

        public void ClientCallback_StatusUpdate(int fieldidx, string text, long condbits, int cng, int percent, int color, IntPtr condcolorptr)
        {
            if(fieldidx != (int)NhStatusFields.BL_CONDITION)
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.StatusUpdate, fieldidx, text, condbits, cng, percent, color, null);
                }
            }

            long oldbits = 0L;
            if (fieldidx >= 0 && fieldidx < (int)NhStatusFields.MAXBLSTATS)
            {
                lock (StatusFieldLock)
                {
                    oldbits = StatusFields[fieldidx].Bits;

                    StatusFields[fieldidx].Text = text;
                    StatusFields[fieldidx].Bits = condbits;
                    StatusFields[fieldidx].Change = cng;
                    StatusFields[fieldidx].Percent = percent;
                    StatusFields[fieldidx].Color = color;
                }
            }

            switch(fieldidx)
            {
                case (int)NhStatusFields.BL_TIME:
                    if (GHApp.RecordGame && _knownFirstTurn == -1 && !string.IsNullOrWhiteSpace(text) && int.TryParse(text.Trim(), out int turn))
                    {
                        _knownFirstTurn = turn;
                    }
                    break;
                case (int)NhStatusFields.BL_SKILL:
                    {
                        GHRequestType rtype;
                        if (text != null && text == "Skill")
                            rtype = GHRequestType.ShowSkillButton;
                        else
                            rtype = GHRequestType.HideSkillButton;

                        RequestQueue.Enqueue(new GHRequest(this, rtype));
                        break;
                    }
                case (int)NhStatusFields.BL_CAP:
                case (int)NhStatusFields.BL_HUNGER:
                    {
                        if (cng != 0 && text != null && text != "")
                        {
                            DisplayConditionTextData data = new DisplayConditionTextData();
                            data.text = text.Trim();
                            data.style = 0;
                            data.color = (int)(color & 15);
                            data.tflags = 0UL;
                            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayConditionText, data));
                        }
                        break;
                    }
                case (int)NhStatusFields.BL_CONDITION:
                    {
                        if (cng != 0 && condbits != 0)
                        {
                            int arraysize = (int)bl_conditions.NUM_BL_CONDITIONS; // (int)NhColor.CLR_MAX + 5;
                            short[] condcolors = new short[arraysize];
                            bool condcolorset = false;
                            if (condcolorptr != IntPtr.Zero)
                            {
                                Marshal.Copy(condcolorptr, condcolors, 0, arraysize);
                                condcolorset = true;
                            }
                            else
                            {
                                for (int i = 0; i < arraysize; i++)
                                {
                                    condcolors[i] = 0;
                                }
                            }

                            if (IsRecording)
                            {
                                RecordFunctionCall(RecordedFunctionID.StatusUpdate, fieldidx, text, condbits, cng, percent, color, condcolors);
                            }
                            for (int i = 0; i < (int)bl_conditions.NUM_BL_CONDITIONS; i++)
                            {
                                long bit = 1L << i;
                                bool has_bit = (condbits & bit) != 0;
                                bool had_bit = (oldbits & bit) != 0;

                                if (has_bit && !had_bit)
                                {
                                    int condcolor = (color & 15);
                                    if (condcolorset)
                                    {
                                        condcolor = ((int)condcolors[i] & 15);
                                        //for(int c = 0; c < (int)NhColor.CLR_MAX; c++)
                                        //{
                                        //    long cbit = 1L << c;
                                        //    bool has_cbit = (condcolormasks[c] & cbit) != 0;
                                        //    if (has_cbit)
                                        //    {
                                        //        condcolor = c;
                                        //        break;
                                        //    }
                                        //}
                                    }

                                    DisplayConditionTextData data = new DisplayConditionTextData();
                                    data.text = GHGame.cond_names_long[i];
                                    data.style = 0;
                                    data.attr = 0;
                                    data.color = condcolor;
                                    data.tflags = 0UL;
                                    RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayConditionText, data));

                                    int filtercolor = (int)NhColor.CLR_MAX;
                                    switch (i)
                                    {
                                        case (int)bl_conditions.BL_COND_STONE:
                                            filtercolor = (int)NhColor.CLR_BROWN;
                                            break;
                                        case (int)bl_conditions.BL_COND_SLIME:
                                            filtercolor = (int)NhColor.CLR_BRIGHT_GREEN;
                                            break;
                                        case (int)bl_conditions.BL_COND_STRNGL:
                                            filtercolor = (int)NhColor.CLR_RED;
                                            break;
                                        case (int)bl_conditions.BL_COND_SUFFOC:
                                            filtercolor = (int)NhColor.CLR_RED;
                                            break;
                                        case (int)bl_conditions.BL_COND_FOODPOIS:
                                            filtercolor = (int)NhColor.CLR_MAGENTA;
                                            break;
                                        case (int)bl_conditions.BL_COND_TERMILL:
                                            filtercolor = (int)NhColor.CLR_MAGENTA;
                                            break;
                                    }

                                    if (filtercolor != (int)NhColor.CLR_MAX)
                                    {
                                        DisplayScreenFilterData fdata = new DisplayScreenFilterData();
                                        fdata.style = 0;
                                        fdata.attr = 0;
                                        fdata.color = filtercolor;
                                        fdata.fflags = 0UL;
                                        RequestQueue.Enqueue(new GHRequest(this, GHRequestType.DisplayScreenFilter, fdata));
                                        break;
                                    }
                                }
                            }
                        }
                        break;
                    }
                default:
                    break;
            }
        }

        public void ClientCallback_UpdateStatusButton(int cmd, int btn, int val, ulong bflags)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.UpdateStatusButton, cmd, btn, val, bflags);
            }

            if (btn >= 0 && btn < (int)status_button_types.MAX_STATUS_BUTTONS)
            {
                lock (StatusFieldLock)
                {
                    StatusButtonValues[btn] = val;
                }
            }
        }
    }
}
