namespace GnollHackX
{
    /* Decides when pointer input ends controller mode. A pointer move waits, because the Steam Deck's Gaming Mode
       reports a tap as a mouse move followed by a press; a press or a controller button within the wait replaces it.
       A press waits only while a game canvas may still claim it, and Poll ends what nobody resolved. The canvas may
       see a press before or after NotePress does. Times are in the unit of the constructor's argument. Methods with
       a cause return the one that ends controller mode now, or null. UI thread only. */
    public sealed class GHGamepadPointerGate
    {
        private enum Resolution
        {
            None,
            Keep,
            End
        }

        private readonly long _moveHold;
        private string _moveCause = null;
        private long _moveTime = 0;
        private string _pressCause = null;
        private Resolution _early = Resolution.None;    /* the canvas resolved a press NotePress has not reported yet */

        public GHGamepadPointerGate(long moveHold)
        {
            _moveHold = moveHold;
        }

        /* Later moves do not extend the wait, so steady mouse movement ends controller mode */
        public void NoteMove(string cause, long now)
        {
            if (_moveCause != null)
                return;
            _moveCause = cause;
            _moveTime = now;
        }

        public string NotePress(string cause, bool canvasMayClaim)
        {
            _moveCause = null;
            Resolution early = _early;
            _early = Resolution.None;
            if (early == Resolution.Keep)
                return null;
            if (early == Resolution.End || !canvasMayClaim)
            {
                _pressCause = null;
                return cause;
            }
            _pressCause = cause;
            return null;
        }

        /* From the canvas, once it knows what the press hit */
        public string ResolvePress(bool keep)
        {
            string cause = _pressCause;
            _pressCause = null;
            if (cause == null)
            {
                _early = keep ? Resolution.Keep : Resolution.End;
                return null;
            }
            return keep ? null : cause;
        }

        /* A controller button went down */
        public void NoteControllerPress()
        {
            _moveCause = null;
        }

        /* Once per frame, before controller input */
        public string Poll(long now)
        {
            _early = Resolution.None;
            string cause = _pressCause;
            if (cause == null && _moveCause != null && now - _moveTime >= _moveHold)
                cause = _moveCause;
            if (cause != null)
                Clear();
            return cause;
        }

        public void Clear()
        {
            _moveCause = null;
            _pressCause = null;
            _early = Resolution.None;
        }
    }
}
