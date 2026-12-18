namespace GnollHackX
{
    /* A far look started by L1 + right stick. Idle until the look key is sent; Requested until the look prompt
       appears, or until the timeout passes without it; Steering while the prompt is up, and through the busy gaps
       between its keys. Leaving the prompt for another context ends the look once, and tells whether the left
       stick's Escape ended it. Times are in ticks of any unit. Free of UI types, so that the unit tests compile
       it. */
    public sealed class GHGamepadLookStick
    {
        private enum LookState
        {
            Idle,
            Requested,
            Steering
        }

        private readonly long _startTimeoutTicks;
        private LookState _state = LookState.Idle;
        private long _requestedTicks;
        private bool _walkExitSent;
        private bool _endedByWalkExit;

        public GHGamepadLookStick(long startTimeoutTicks)
        {
            _startTimeoutTicks = startTimeoutTicks;
        }

        /* The look prompt is up and the right stick moves its cursor */
        public bool IsSteering { get { return _state == LookState.Steering; } }

        /* The look key was sent or its prompt is up */
        public bool IsActive { get { return _state != LookState.Idle; } }

        /* The left stick's Escape was sent for the steered look */
        public bool WalkExitSent { get { return _walkExitSent; } }

        /* The look that NoteContext last ended was ended by the left stick's Escape */
        public bool EndedByWalkExit { get { return _endedByWalkExit; } }

        /* L1 alone, on the map with the game waiting for a command, no overlay open, and the right stick engaged */
        public bool ShouldStart(bool leftModifier, bool rightModifier, bool normalContext, bool overlayOpen, bool stickEngaged)
        {
            return _state == LookState.Idle && leftModifier && !rightModifier && normalContext && !overlayOpen && stickEngaged;
        }

        /* The look key was sent */
        public void NoteStarted(long now)
        {
            _state = LookState.Requested;
            _requestedTicks = now;
            _walkExitSent = false;
            _endedByWalkExit = false;
        }

        /* The left stick sent Escape to end the steered look and walk; nothing outside Steering */
        public void NoteWalkExitSent()
        {
            if (_state == LookState.Steering)
                _walkExitSent = true;
        }

        /* Once per stick update; true when a steered look has just ended. gameBusy: the game is between waits, as it
           is after every cursor step, or in a wait the gamepad does not model; it does not end a steered look. */
        public bool NoteContext(bool lookPrompt, bool gameBusy, long now)
        {
            switch (_state)
            {
                case LookState.Requested:
                    if (lookPrompt)
                        _state = LookState.Steering;
                    else if (now - _requestedTicks >= _startTimeoutTicks)
                        _state = LookState.Idle;
                    return false;
                case LookState.Steering:
                    if (lookPrompt || gameBusy)
                        return false;
                    _state = LookState.Idle;
                    _endedByWalkExit = _walkExitSent;
                    _walkExitSent = false;
                    return true;
                default:
                    return false;
            }
        }

        public void Reset()
        {
            _state = LookState.Idle;
            _requestedTicks = 0;
            _walkExitSent = false;
            _endedByWalkExit = false;
        }
    }
}
