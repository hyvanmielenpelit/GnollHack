using System.Diagnostics;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Timers: the main counter and the animation timers, which IncrementCounters advances, and the output
       delays with the run step pacing. */
    public sealed partial class GHGame
    {
        //private readonly object _mainCounterLock = new object();
        private long _mainCounterValue = 0;

        /* Game thread only: the run step interval of the hero's latest arrival, and the delay it expects */
        private int _heroArrivalRunStepIntervalMs = 0;
        private int _pendingRunStepDelayMs = 0;
        private long _lastRunStepDelayEndTicks = 0;

        public readonly object AnimationTimerLock = new object();
        public readonly GHAnimationTimerList AnimationTimers = new GHAnimationTimerList();

        public long MainCounterValue
        {
            get
            {
                //lock (_mainCounterLock) 
                {
                    return Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
                }
            }
        }

        public long GeneralAnimationCounter
        {
            get
            {
                return Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);
            }
        }

        public void IncrementCounters(long counter_increment)
        {
            long res = Interlocked.Increment(ref _mainCounterValue);
            if (res == long.MaxValue)
            {
                Interlocked.Exchange(ref _mainCounterValue, 0L);
                res = 0L;
            }
            //lock (_mainCounterLock)
            //{
            //    _mainCounterValue++;
            //    if (_mainCounterValue < 0)
            //        _mainCounterValue = 0;

            //    maincountervalue = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            //}

            if (counter_increment > 0)
            {
                /* Only general counter is interlocked and can be accessed without a lock, achieving most of the benefits of having not to lock */
                /* Moved this outside of the lock to minimize the time spent in lock; InvalidateSurface is called after IncrementCounters, so AnimationTimers should always be fully updated when PaintSurface is called (and there will be no lock taken because of IncrementCounters) */
                res = Interlocked.Add(ref AnimationTimers.general_animation_counter, counter_increment);
                if (res < 0) /* Overflowed */
                {
                    Interlocked.Exchange(ref AnimationTimers.general_animation_counter, 0L);
                    res = 0;
                    lock (AnimationTimerLock)
                    {
                        AnimationTimers.CalculateCounterTimeStampsOnOverflowToZero();
                    }
                }
                //generalcountervalue = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;

                //lock (AnimationTimerLock)
                //{
                //    //AnimationTimers.general_animation_counter += counter_increment;
                //    //if (AnimationTimers.general_animation_counter < 0)
                //    //    AnimationTimers.general_animation_counter = 0;

                //    if (AnimationTimers.u_action_animation_counter_on)
                //    {
                //        //Interlocked.Add(ref AnimationTimers.u_action_animation_counter, counter_increment);
                //        //if (AnimationTimers.u_action_animation_counter < 0)
                //        //    Interlocked.Exchange(ref AnimationTimers.u_action_animation_counter, 0L);
                //        if (AnimationTimers.u_action_animation_counter > long.MaxValue - counter_increment)
                //            AnimationTimers.u_action_animation_counter = 0;
                //        else
                //            AnimationTimers.u_action_animation_counter += counter_increment;
                //    }

                //    if (AnimationTimers.m_action_animation_counter_on)
                //    {
                //        //Interlocked.Add(ref AnimationTimers.m_action_animation_counter, counter_increment);
                //        //if (AnimationTimers.m_action_animation_counter < 0)
                //        //    Interlocked.Exchange(ref AnimationTimers.m_action_animation_counter, 0L);
                //        if (AnimationTimers.m_action_animation_counter > long.MaxValue - counter_increment)
                //            AnimationTimers.m_action_animation_counter = 0;
                //        else
                //            AnimationTimers.m_action_animation_counter += counter_increment;
                //    }

                //    if (AnimationTimers.explosion_animation_counter_on)
                //    {
                //        //Interlocked.Add(ref AnimationTimers.explosion_animation_counter, counter_increment);
                //        //if (AnimationTimers.explosion_animation_counter < 0)
                //        //    Interlocked.Exchange(ref AnimationTimers.explosion_animation_counter, 0L);
                //        if (AnimationTimers.explosion_animation_counter > long.MaxValue - counter_increment)
                //            AnimationTimers.explosion_animation_counter = 0;
                //        else
                //            AnimationTimers.explosion_animation_counter += counter_increment;
                //    }

                //    for (i = 0; i < GHConstants.MaxPlayedZapAnimations; i++)
                //    {
                //        if (AnimationTimers.zap_animation_counter_on[i])
                //        {
                //            //Interlocked.Add(ref AnimationTimers.zap_animation_counter[i], counter_increment);
                //            //if (AnimationTimers.zap_animation_counter[i] < 0)
                //            //    Interlocked.Exchange(ref AnimationTimers.zap_animation_counter[i], 0L);
                //            if (AnimationTimers.zap_animation_counter[i] > long.MaxValue - counter_increment)
                //                AnimationTimers.zap_animation_counter[i] = 0;
                //            else
                //                AnimationTimers.zap_animation_counter[i] += counter_increment;
                //        }
                //    }

                //    for (i = 0; i < GHConstants.MaxPlayedSpecialEffects; i++)
                //    {
                //        if (AnimationTimers.special_effect_animation_counter_on[i])
                //        {
                //            //Interlocked.Add(ref AnimationTimers.special_effect_animation_counter[i], counter_increment);
                //            //if (AnimationTimers.special_effect_animation_counter[i] < 0)
                //            //    Interlocked.Exchange(ref AnimationTimers.special_effect_animation_counter[i], 0L);
                //            if (AnimationTimers.special_effect_animation_counter[i] > long.MaxValue - counter_increment)
                //                AnimationTimers.special_effect_animation_counter[i] = 0;
                //            else
                //                AnimationTimers.special_effect_animation_counter[i] += counter_increment;
                //        }
                //    }
                //}
            }
        }

        public void ClientCallback_ToggleAnimationTimer(int timertype, int timerid, int state, int x, int y, int layer, ulong tflags)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ToggleAnimationTimer, timertype, timerid, state, x, y, layer, tflags);
            }
            bool ison = (state != 0);
            long general_counter_value = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);
            lock (AnimationTimerLock)
            {
                switch ((animation_timer_types)timertype)
                {
                    case animation_timer_types.ANIMATION_TIMER_GENERAL:
                        break;
                    case animation_timer_types.ANIMATION_TIMER_YOU:
                        //_AnimationTimers.u_action_animation_counter = 0L;
                        AnimationTimers.u_action_animation_counter_timestamp = general_counter_value;
                        AnimationTimers.u_action_animation_counter_on = ison;
                        break;
                    case animation_timer_types.ANIMATION_TIMER_MONSTER:
                        //_AnimationTimers.m_action_animation_counter = 0L;
                        AnimationTimers.m_action_animation_counter_timestamp = general_counter_value;
                        AnimationTimers.m_action_animation_counter_on = ison;
                        AnimationTimers.m_action_animation_x = (byte)x;
                        AnimationTimers.m_action_animation_y = (byte)y;
                        break;
                    case animation_timer_types.ANIMATION_TIMER_EXPLOSION:
                        //_AnimationTimers.explosion_animation_counter = 0L;
                        AnimationTimers.explosion_animation_counter_timestamp = general_counter_value;
                        AnimationTimers.explosion_animation_counter_on = ison;
                        AnimationTimers.explosion_animation_x = (byte)x;
                        AnimationTimers.explosion_animation_y = (byte)y;
                        break;
                    case animation_timer_types.ANIMATION_TIMER_ZAP:
                        if (timerid < 0 || timerid >= GHConstants.MaxPlayedZapAnimations)
                            break;
                        //_AnimationTimers.zap_animation_counter[timerid] = 0L;
                        AnimationTimers.zap_animation_counter_timestamp[timerid] = general_counter_value;
                        AnimationTimers.zap_animation_counter_on[timerid] = ison;
                        AnimationTimers.zap_animation_x[timerid] = (byte)x;
                        AnimationTimers.zap_animation_y[timerid] = (byte)y;
                        break;
                    case animation_timer_types.ANIMATION_TIMER_SPECIAL_EFFECT:
                        if (timerid < 0 || timerid >= GHConstants.MaxPlayedSpecialEffects)
                            break;
                        //_AnimationTimers.special_effect_animation_counter[timerid] = 0L;
                        AnimationTimers.special_effect_animation_counter_timestamp[timerid] = general_counter_value;
                        AnimationTimers.special_effect_animation_counter_on[timerid] = ison;
                        AnimationTimers.spef_action_animation_x[timerid] = (byte)x;
                        AnimationTimers.spef_action_animation_y[timerid] = (byte)y;
                        AnimationTimers.spef_action_animation_layer[timerid] = (layer_types)layer;
                        break;
                    default:
                        break;
                }
            }
        }

        public void ClientCallback_DelayOutput()
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DelayOutput);
            }
            if (ClientCallback_UIHasInput() > 0)
                return;
            if (!PlayingReplay || !GHApp.IsReplaySearching)
            {
                Thread.Sleep(GHConstants.DelayOutputDurationInMilliseconds / 2);
                GHApp.FmodService?.PollTasks();
                Thread.Sleep(GHConstants.DelayOutputDurationInMilliseconds / 2);
                GHApp.FmodService?.PollTasks();
            }
        }

        public void ClientCallback_DelayOutputMilliseconds(int milliseconds)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DelayOutputMilliseconds, milliseconds);
            }
            int runStepDelayMs = _pendingRunStepDelayMs;
            _pendingRunStepDelayMs = 0;
            if (ClientCallback_UIHasInput() > 0)
            {
                _lastRunStepDelayEndTicks = 0;
                return;
            }
            if (!PlayingReplay || !GHApp.IsReplaySearching)
            {
                if (runStepDelayMs > 0 && runStepDelayMs == milliseconds)
                {
                    SleepUntilRunStepDeadline(milliseconds);
                }
                else
                {
                    _lastRunStepDelayEndTicks = 0;
                    Thread.Sleep(milliseconds);
                }
                GHApp.FmodService?.PollTasks();
            }
        }

        /* Consecutive run steps are paced against a deadline, so the engine's work between them does not lengthen the step */
        private void SleepUntilRunStepDeadline(int milliseconds)
        {
            long now = Stopwatch.GetTimestamp();
            long intervalTicks = (long)milliseconds * Stopwatch.Frequency / 1000L;
            long deadline = now + intervalTicks;
            long last = _lastRunStepDelayEndTicks;
            if (last != 0 && now - last < 2 * intervalTicks)
                deadline = last + intervalTicks;

            long remainingTicks = deadline - now;
            if (remainingTicks > 0)
            {
                int sleepMs = (int)(remainingTicks * 1000L / Stopwatch.Frequency);
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
                _lastRunStepDelayEndTicks = deadline;
            }
            else
            {
                _lastRunStepDelayEndTicks = now;
            }
        }
        public void ClientCallback_DelayOutputIntervals(int intervals)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DelayOutputIntervals, intervals);
            }
            if (PlayingReplay && GHApp.IsReplaySearching)
                return;

            long start_counter_value = 0L;
            long current_counter_value = 0L;
            //lock (_gamePage.AnimationTimerLock)
            {
                start_counter_value = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            }

            do
            {
                if (ClientCallback_UIHasInput() > 0)
                    break;

                Thread.Sleep(5);
                //lock (_gamePage.AnimationTimerLock)
                {
                    current_counter_value = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                }
            } while (current_counter_value < start_counter_value + (long)intervals);
            GHApp.FmodService?.PollTasks();
        }
    }
}
