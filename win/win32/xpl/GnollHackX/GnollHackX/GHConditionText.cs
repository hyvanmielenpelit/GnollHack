using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Text;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    public sealed class GHConditionText
    {
        private DisplayConditionTextData _data;
        private long _created_at_count;
        private GamePage _gamePage;
        private int _animationFrequency; /* the map frame rate, whatever the animation speed, so that texts stay readable */

        public GHConditionText(DisplayConditionTextData data, long created_at_count, GamePage gamePage)
        {
            _data = data;
            _created_at_count = created_at_count;
            _gamePage = gamePage;
            _animationFrequency = Math.Max(1, UIUtils.GetMainCanvasAnimationFrequency(_gamePage.MapRefreshRate));
        }

        public long CreatedAt { get { return _created_at_count; } }

        public bool IsPermanent()
        {
            return (_data.tflags & 4) != 0;
        }

        public float GetFinishTime()
        {
            return 1.5f;
        }
        public float GetFadeOutTime()
        {
            return 1.25f;
        }
        public float GetFadeInTime()
        {
            return 0.10f;
        }
        public float GetFadeInLength()
        {
            return GetFadeInTime();
        }
        public float GetFadeOutLength()
        {
            return GetFinishTime() - GetFadeOutTime();
        }

        public float GetVSecs(long counter_value)
        {
            if (counter_value < 5)
                return 999.0f;

            return ((float)(counter_value - _created_at_count)) / _animationFrequency;
        }

        public long GetFinishCounterValue()
        {
            return (long)(GetFinishTime() * _animationFrequency) + _created_at_count;
        }

        public bool IsVisible(long counter_value)
        {
            if (counter_value < _created_at_count || IsFinished(counter_value))
                return false;
            else
                return true;
        }

        public bool IsFinished(long counter_value)
        {
            if (IsPermanent())
                return false;

            if (counter_value < 5)
                return true; //Assume counter has exceeded max value and reverted to 0

            float vsecs = GetVSecs(counter_value);
            if (vsecs >= GetFinishTime())
                return true;
            else
                return false;
        }


        public string GetText(long counter_value)
        {
            return _data.text;
        }
        public string GetSampleText()
        {
            switch (_data.style)
            {
                case (int)screen_text_types.SCREEN_TEXT_ACTION_INTERRUPTED:
                case (int)screen_text_types.SCREEN_TEXT_PET_WARNING:
                    return "Disrobing interrupted";
                default:
                    break;
            }
            return "Terminally Ill";
        }
        public float GetRelativeSampleTextSize(long counter_value)
        {
            switch (_data.style)
            {
                case (int)screen_text_types.SCREEN_TEXT_ACTION_INTERRUPTED:
                case (int)screen_text_types.SCREEN_TEXT_PET_WARNING:
                    return 0.85f;
                default:
                    break;
            }
            return 0.65f;
        }
        public bool FitsBetweenSideButtons()
        {
            switch (_data.style)
            {
                case (int)screen_text_types.SCREEN_TEXT_ACTION_INTERRUPTED:
                case (int)screen_text_types.SCREEN_TEXT_PET_WARNING:
                    return true;
                default:
                    break;
            }
            return false;
        }

        private string _wrapFirstLine;
        private string _wrapSecondLine;
        private bool _wrapSplitDone;

        /* Splits at the space closest to the middle; computed once per text */
        public bool TryGetWrappedLines(out string firstLine, out string secondLine)
        {
            if (!_wrapSplitDone)
            {
                string text = _data.text;
                string first = null, second = null;
                if (!string.IsNullOrEmpty(text))
                {
                    int middle = text.Length / 2;
                    int bestIdx = -1;
                    int i;
                    for (i = 0; i < text.Length; i++)
                    {
                        if (text[i] == ' ' && (bestIdx < 0 || Math.Abs(i - middle) < Math.Abs(bestIdx - middle)))
                            bestIdx = i;
                    }
                    if (bestIdx >= 0)
                    {
                        first = text.Substring(0, bestIdx).Trim();
                        second = text.Substring(bestIdx + 1).Trim();
                    }
                }
                _wrapFirstLine = first;
                _wrapSecondLine = second;
                _wrapSplitDone = true;
            }
            firstLine = _wrapFirstLine;
            secondLine = _wrapSecondLine;
            return !string.IsNullOrEmpty(firstLine) && !string.IsNullOrEmpty(secondLine);
        }

        public SKTypeface GetTypeface(long counter_value)
        {
            return GHApp.ImmortalTypeface;
        }
        public SKColor GetBaseColor(long counter_value)
        {
            switch (_data.style)
            {
                case 0:
                    return UIUtils.NHColor2SKColor(_data.color, _data.attr);
                default:
                    break;
            }
            return SKColors.Red;
        }
        public SKColor GetColor(long counter_value)
        {
            return GetTimedColor(GetBaseColor(counter_value), counter_value);
        }

        public SKColor GetTimedColor(SKColor baseclr, long counter_value)
        {
            float vsecs = GetVSecs(counter_value);
            if (!IsVisible(counter_value))
                return SKColors.Transparent;
            else if (vsecs < GetFadeInTime())
            {
                byte val = (byte)(baseclr.Alpha * Math.Max(0.0f, Math.Min(1.0f, (vsecs) / GetFadeInLength())));
                SKColor clr = new SKColor(baseclr.Red, baseclr.Green, baseclr.Blue, val);
                return clr;
            }
            else if (!IsPermanent() && vsecs >= GetFadeOutTime())
            {
                byte val = (byte)(baseclr.Alpha * Math.Max(0.0f, Math.Min(1.0f, (GetFinishTime() - vsecs) / GetFadeOutLength())));
                SKColor clr = new SKColor(baseclr.Red, baseclr.Green, baseclr.Blue, val);
                return clr;
            }
            else
                return baseclr;
        }
        public float GetRelativeOutlineWidth(long counter_value)
        {
            return 1f / 10f;
        }
        public SKColor GetOutlineBaseColor(long counter_value)
        {
            return SKColors.Black;
        }
        public SKColor GetOutlineColor(long counter_value)
        {
            return GetTimedColor(GetOutlineBaseColor(counter_value), counter_value);
        }
    }
}
