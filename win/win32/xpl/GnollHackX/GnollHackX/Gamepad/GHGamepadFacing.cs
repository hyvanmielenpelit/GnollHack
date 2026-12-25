using System;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /// <summary>
    /// How the controller moves and attacks on the map: the values of Settings, Controller, Play Style,
    /// where Standard is shown as Traditional and Facing as Directional.
    /// </summary>
    public enum GHGamepadControlStyle
    {
        /// <summary>The left stick moves, and A does what is possible on the hero's square.</summary>
        Standard = 0,
        /// <summary>The hero faces a direction, and A acts on the square in front.</summary>
        Facing = 1
    }

    /// <summary>
    /// The direction the hero faces in the Facing control style: one of the eight compass sectors, the hero itself,
    /// up or down, which are the answers a direction prompt takes, and the sector arithmetic the style needs. Free of
    /// UI types, so that the unit tests compile it.
    /// </summary>
    public sealed class GHGamepadFacing
    {
        /// <summary>The hero itself. The compass sectors are 0-7, clockwise from north.</summary>
        public const int Self = 8;
        /// <summary>Upward.</summary>
        public const int Up = 9;
        /// <summary>Downward.</summary>
        public const int Down = 10;
        /// <summary>How many directions there are. Their numbers are the order <see cref="Step"/> goes through.</summary>
        public const int DirectionCount = 11;
        /// <summary>The direction a new game starts with: south.</summary>
        public const int InitialDirection = 4;

        private int _direction = InitialDirection;

        /// <summary>The faced direction: 0-7 for a compass sector, or Self, Up or Down.</summary>
        public int Direction { get { return _direction; } }

        /// <summary>
        /// Faces <paramref name="direction"/>. A value that is no direction is ignored.
        /// </summary>
        /// <returns>True when the facing changed.</returns>
        public bool Set(int direction)
        {
            if (direction < 0 || direction >= DirectionCount || direction == _direction)
                return false;
            _direction = direction;
            return true;
        }

        /// <summary>Faces south again, as at the start of a game.</summary>
        public void Reset()
        {
            _direction = InitialDirection;
        }

        /// <summary>Whether <paramref name="direction"/> is one of the eight compass sectors.</summary>
        public static bool IsCompass(int direction)
        {
            return direction >= 0 && direction <= 7;
        }

        /// <summary>The sector of a context button that is for no direction.</summary>
        public const int ContextSectorNone = -1;
        /// <summary>The sector of a context button that finds its own target next to the hero.</summary>
        public const int ContextSectorNearby = -2;

        /// <summary>
        /// The compass sector a context button is for, by the style the engine gave it, or ContextSectorNearby or
        /// ContextSectorNone.
        /// </summary>
        public static int GetContextMenuSector(int style)
        {
            if (style == (int)context_menu_styles.CONTEXT_MENU_STYLE_NEARBY)
                return ContextSectorNearby;
            int sector = style - (int)context_menu_styles.CONTEXT_MENU_STYLE_DIRECTIONAL_N;
            return IsCompass(sector) ? sector : ContextSectorNone;
        }

        /// <summary>
        /// Whether a context button is offered: one for no direction always, one for a neighboring square only while
        /// the hero faces that square, and one that finds its own target only while there is no facing.
        /// </summary>
        /// <param name="buttonSector">The button's sector, by <see cref="GetContextMenuSector"/>.</param>
        /// <param name="facedDirection">The faced direction, Self, Up and Down included; -1 when there is no facing.</param>
        public static bool IsContextButtonOffered(int buttonSector, int facedDirection)
        {
            if (buttonSector == ContextSectorNearby)
                return facedDirection < 0;
            return buttonSector < 0 || buttonSector == facedDirection;
        }

        /// <summary>
        /// The direction <paramref name="steps"/> places on from <paramref name="direction"/> in the order north,
        /// clockwise to northwest, self, up, down, and around; backward for a negative count.
        /// </summary>
        /// <returns>The new direction, or <paramref name="direction"/> itself when it is no direction.</returns>
        public static int Step(int direction, int steps)
        {
            if (direction < 0 || direction >= DirectionCount)
                return direction;
            int result = (direction + steps) % DirectionCount;
            return result < 0 ? result + DirectionCount : result;
        }

        /// <summary>Whether <paramref name="sector"/> is northeast, southeast, southwest or northwest.</summary>
        public static bool IsDiagonal(int sector)
        {
            return sector >= 0 && sector <= 7 && (sector & 1) == 1;
        }

        /// <summary>
        /// The side of the hero's sprite a sector shows: -1 for the west sectors, +1 for the east ones, and 0 for
        /// north, south and a value outside 0-7, which leave the sprite as it is.
        /// </summary>
        public static int HorizontalSide(int sector)
        {
            if (sector >= 1 && sector <= 3)
                return 1;
            if (sector >= 5 && sector <= 7)
                return -1;
            return 0;
        }

        /// <summary>
        /// The diagonal sector of a stick vector for the diagonal lock, with +X right and +Y down.
        /// </summary>
        /// <param name="x">The stick's horizontal axis.</param>
        /// <param name="y">The stick's vertical axis.</param>
        /// <param name="current">The sector the stick holds now, or -1 for none.</param>
        /// <param name="axisDeadDegrees">A push this close to straight up, down, left or right is no direction.</param>
        /// <param name="hysteresisDegrees">A held diagonal stays this far past the edges of its quadrant.</param>
        /// <returns>1 (NE), 3 (SE), 5 (SW) or 7 (NW), or -1 for no direction.</returns>
        public static int SnapToDiagonal(float x, float y, int current, double axisDeadDegrees, double hysteresisDegrees)
        {
            if (x == 0f && y == 0f)
                return -1;

            double angle = Math.Atan2(x, -y) * 180.0 / Math.PI;
            if (angle < 0)
                angle += 360.0;

            if (IsDiagonal(current))
            {
                double delta = (angle - current * 45.0) % 360.0;
                if (delta > 180.0)
                    delta -= 360.0;
                else if (delta < -180.0)
                    delta += 360.0;
                if (Math.Abs(delta) <= 45.0 + hysteresisDegrees)
                    return current;
            }

            double fromAxis = angle % 90.0;
            if (Math.Min(fromAxis, 90.0 - fromAxis) <= axisDeadDegrees)
                return -1;
            int quadrant = (int)(angle / 90.0);
            if (quadrant > 3)
                quadrant = 3;
            return quadrant * 2 + 1;
        }

        /// <summary>
        /// Whether the diagonal lock is on at the map's command level: R1 held without L1 in the Facing style. With L1
        /// the D-pad zooms instead.
        /// </summary>
        public static bool IsDiagonalLockOn(GHGamepadControlStyle style, bool leftModifierHeld, bool rightModifierHeld)
        {
            return style == GHGamepadControlStyle.Facing && rightModifierHeld && !leftModifierHeld;
        }

        /// <summary>
        /// Whether a button does nothing while B is held in the Facing style, where B held is a state of its own: L1,
        /// L2, R2, L3 and the back grips. L1 and L3 still act for X's turn hold.
        /// </summary>
        public static bool IsIgnoredWithDash(GHGamepadButton button, bool turnHeld)
        {
            switch (button)
            {
                case GHGamepadButton.LT:
                case GHGamepadButton.RT:
                case GHGamepadButton.L4:
                case GHGamepadButton.L5:
                case GHGamepadButton.R4:
                case GHGamepadButton.R5:
                    return true;
                case GHGamepadButton.LB:
                case GHGamepadButton.L3:
                    return !turnHeld;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether a button does nothing because of the shoulders held with it, in both control styles: a back grip
        /// while L1 or R1 is held, and L2 and R2 while both are.
        /// </summary>
        public static bool IsIgnoredWithModifiers(GHGamepadButton button, bool leftModifierHeld, bool rightModifierHeld)
        {
            switch (button)
            {
                case GHGamepadButton.L4:
                case GHGamepadButton.L5:
                case GHGamepadButton.R4:
                case GHGamepadButton.R5:
                    return leftModifierHeld || rightModifierHeld;
                case GHGamepadButton.LT:
                case GHGamepadButton.RT:
                    return leftModifierHeld && rightModifierHeld;
                default:
                    return false;
            }
        }

        /// <summary>The opacity of a map overlay that fades in evenly, such as the diagonal lock's arrows.</summary>
        /// <param name="shownSinceTicks">When it started to appear, or 0 while it is hidden.</param>
        /// <param name="nowTicks">The time now, in the same ticks.</param>
        /// <param name="fadeTicks">How long the fade takes.</param>
        /// <returns>0 for hidden to 1 for fully shown.</returns>
        public static float FadeInOpacity(long shownSinceTicks, long nowTicks, long fadeTicks)
        {
            if (shownSinceTicks == 0)
                return 0f;
            long elapsed = nowTicks - shownSinceTicks;
            if (elapsed >= fadeTicks)
                return 1f;
            return elapsed <= 0 ? 0f : (float)elapsed / fadeTicks;
        }
    }

    /// <summary>
    /// What a step or run of the controller toward a neighboring square does in the Facing control style. Free of UI
    /// types, so that the unit tests compile it.
    /// </summary>
    public static class GHGamepadBump
    {
        /// <summary>
        /// Whether a step goes ahead, by what the engine reported a plain step there would meet: always for nothing
        /// and for the hero's pet; for a peaceful creature only when the hero was stopped at that same creature
        /// before; never for a creature the step would attack or a remembered unseen one, which only A attacks.
        /// </summary>
        /// <param name="kind">What a plain step there would meet.</param>
        /// <param name="monsterId">The creature's m_id, 0 for none.</param>
        /// <param name="stoppedAtId">The m_id of the peaceful creature the last step stopped at, 0 for none.</param>
        public static bool StepGoesAhead(gui_neighbor_kinds kind, uint monsterId, uint stoppedAtId)
        {
            switch (kind)
            {
                case gui_neighbor_kinds.GUI_NEIGHBOR_NONE:
                case gui_neighbor_kinds.GUI_NEIGHBOR_PET:
                    return true;
                case gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE:
                case gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_ASK:
                    return monsterId != 0 && monsterId == stoppedAtId;
                default:
                    return false;
            }
        }

        /// <summary>Whether a step there would meet a peaceful creature.</summary>
        public static bool IsPeaceful(gui_neighbor_kinds kind)
        {
            return kind == gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE
                || kind == gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_ASK;
        }
    }

    /// <summary>
    /// The order in which the Facing control style's X held + L1 goes through the creatures next to the hero: the
    /// hostile ones clockwise from north, then the peaceful ones and pets clockwise from north. Free of UI types, so
    /// that the unit tests compile it.
    /// </summary>
    public static class GHGamepadNeighborOrder
    {
        /* 0 for the creatures that come first, 1 for the rest, -1 for a square with none */
        private static int GetGroup(gui_neighbor_kinds kind, bool cannotTell)
        {
            switch (kind)
            {
                case gui_neighbor_kinds.GUI_NEIGHBOR_ATTACK:
                    return 0;
                case gui_neighbor_kinds.GUI_NEIGHBOR_PET:
                case gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_DISPLACE:
                case gui_neighbor_kinds.GUI_NEIGHBOR_PEACEFUL_ASK:
                    return cannotTell ? 0 : 1;
                default:
                    return -1;
            }
        }

        /// <summary>The next creature in the order, and around from the last to the first.</summary>
        /// <param name="kinds">What a step in each compass sector would meet, as gui_neighbor_kinds.</param>
        /// <param name="cannotTell">The hero cannot tell hostile from peaceful; all are then one group.</param>
        /// <param name="current">The sector to go on from; -1, or one with no creature, gives the first.</param>
        /// <returns>The creature's sector, or -1 when there is none.</returns>
        public static int Next(byte[] kinds, bool cannotTell, int current)
        {
            int currentGroup = GHGamepadFacing.IsCompass(current)
                ? GetGroup((gui_neighbor_kinds)kinds[current], cannotTell) : -1;
            int currentOrder = currentGroup < 0 ? -1 : currentGroup * 8 + current;
            int first = -1;
            int order;
            for (order = 0; order < 16; order++)
            {
                int sector = order & 7;
                if (GetGroup((gui_neighbor_kinds)kinds[sector], cannotTell) != order >> 3)
                    continue;
                if (order > currentOrder)
                    return sector;
                if (first < 0)
                    first = sector;
            }
            return first;
        }
    }

    /// <summary>
    /// A button that is a hold modifier while it is down and a tap when it is released unused. One per button.
    /// </summary>
    /// <remarks>
    /// The page calls <see cref="Release"/> for every release of the button, and <see cref="Press"/> only for a
    /// press that starts a hold. The tap is then taken with <see cref="TakeTap"/> on the button tracker's short
    /// press event, which does not come for a long press. Free of UI types, so that the unit tests compile it.
    /// </remarks>
    public sealed class GHGamepadHoldTap
    {
        private bool _held;
        private bool _used;
        private bool _tapPending;

        /// <summary>Whether a hold is in progress.</summary>
        public bool IsHeld { get { return _held; } }

        /// <summary>Starts a hold, unused, and drops a tap that an earlier press left behind.</summary>
        public void Press()
        {
            _held = true;
            _used = false;
            _tapPending = false;
        }

        /// <summary>The hold did something, so its release is no tap. Does nothing while no hold is in progress.</summary>
        public void NoteUsed()
        {
            if (_held)
                _used = true;
        }

        /// <summary>
        /// Ends the hold. A tap is pending afterward exactly when a hold was in progress and unused, so a release
        /// that follows no <see cref="Press"/> also clears a tap that was never taken.
        /// </summary>
        public void Release()
        {
            _tapPending = _held && !_used;
            _held = false;
            _used = false;
        }

        /// <summary>Takes the pending tap.</summary>
        /// <returns>True once for a pending tap.</returns>
        public bool TakeTap()
        {
            bool tap = _tapPending;
            _tapPending = false;
            return tap;
        }

        /// <summary>Takes the pending tap, which counts only when the button was held for less than a limit.</summary>
        /// <param name="heldSeconds">How long the button was down.</param>
        /// <param name="limitMs">The limit in milliseconds; a press exactly this long is no tap.</param>
        /// <returns>True once for a pending tap that was short enough. A longer one is dropped.</returns>
        public bool TakeTap(double heldSeconds, int limitMs)
        {
            return TakeTap() && heldSeconds * 1000.0 < limitMs;
        }

        /// <summary>Ends the hold with no tap pending.</summary>
        public void Cancel()
        {
            _held = false;
            _used = false;
            _tapPending = false;
        }
    }

    /// <summary>
    /// The opacity of a map overlay that shows while a button is held. It fades in after a delay, slowly at first, and
    /// when the button is let go it fades out from the opacity it had. Times are in ticks of any unit. Free of UI
    /// types, so that the unit tests compile it.
    /// </summary>
    public sealed class GHGamepadHoldFade
    {
        private readonly long _delayTicks;
        private readonly long _fadeInTicks;
        private readonly long _fadeOutTicks;
        private bool _held;
        private long _heldSinceTicks;
        private float _releasedOpacity;
        private long _releasedTicks;

        /// <param name="delayTicks">How long a hold shows nothing.</param>
        /// <param name="fadeInTicks">How long the fade in then takes.</param>
        /// <param name="fadeOutTicks">How long the fade out takes, whatever opacity it starts from.</param>
        public GHGamepadHoldFade(long delayTicks, long fadeInTicks, long fadeOutTicks)
        {
            _delayTicks = delayTicks;
            _fadeInTicks = fadeInTicks;
            _fadeOutTicks = fadeOutTicks;
        }

        /// <summary>Notes whether the overlay should show now. Called every frame.</summary>
        /// <returns>The opacity now, 0 for hidden to 1 for fully shown.</returns>
        public float Update(bool held, long now)
        {
            if (held != _held)
            {
                if (held)
                    _heldSinceTicks = now;
                else
                {
                    _releasedOpacity = GetOpacity(now);
                    _releasedTicks = now;
                }
                _held = held;
            }
            return GetOpacity(now);
        }

        /* A new hold during a fade out takes over once it is the more opaque of the two */
        private float GetOpacity(long now)
        {
            float fadeOut = _releasedOpacity * (1f - GetProgress(now - _releasedTicks, _fadeOutTicks));
            float fadeIn = _held ? GetProgress(now - _heldSinceTicks - _delayTicks, _fadeInTicks) : 0f;
            return Math.Max(fadeOut, fadeIn * fadeIn);
        }

        private static float GetProgress(long elapsed, long duration)
        {
            if (elapsed >= duration)
                return 1f;
            return elapsed <= 0 ? 0f : (float)elapsed / duration;
        }
    }

    /// <summary>
    /// The repeat of an action while its buttons stay held: once after the first delay, then at the interval.
    /// Times are in ticks of any unit. Free of UI types, so that the unit tests compile it.
    /// </summary>
    public sealed class GHGamepadHoldRepeat
    {
        private readonly long _firstDelayTicks;
        private readonly long _intervalTicks;
        private bool _active;
        private long _nextTicks;

        public GHGamepadHoldRepeat(long firstDelayTicks, long intervalTicks)
        {
            _firstDelayTicks = firstDelayTicks;
            _intervalTicks = intervalTicks;
        }

        /// <summary>Whether the buttons are held since <see cref="Start"/>.</summary>
        public bool IsActive { get { return _active; } }

        /// <summary>The action was done once by the press itself; the next one is due after the first delay.</summary>
        public void Start(long now)
        {
            _active = true;
            _nextTicks = now + _firstDelayTicks;
        }

        /// <summary>Whether the next repeat is due.</summary>
        public bool IsDue(long now)
        {
            return _active && now >= _nextTicks;
        }

        /// <summary>The due repeat was sent; the next one is due after the interval.</summary>
        public void NoteSent(long now)
        {
            _nextTicks = now + _intervalTicks;
        }

        /// <summary>A button was released.</summary>
        public void Stop()
        {
            _active = false;
        }
    }
}
