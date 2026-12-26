using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* What a running macro does at a key read */
    public enum GHMacroFeed
    {
        None = 0,       /* no macro runs */
        Code,           /* it answers the read */
        WaitForPlayer,  /* the player answers the read, and the macro goes on after it */
        Stopped,        /* it ends here */
    }

    /* Decides, for each key read of the game, what the running macro sends. Each step is checked against what the game
       reads: a command goes only to a command read, and a direction only to a direction prompt or, in the same step as
       its prefix, to the second key of the prefix. Game thread only. */
    public sealed class GHMacroRunner
    {
        /* The special key that answers a direction prompt with the hero's own square */
        public const string SelfDirectionName = "getdir.self";

        private const string InterruptedText = "you were interrupted";
        private const string HitPointLossText = "you lost hit points";
        private const string NoDirectionAskedText = "the game did not ask for a direction";
        private const string OtherQuestionText = "the game asked for something else";

        private GHMacro _macro;
        private int _index;                                     /* the step the next codes come from */
        private int _repeatsLeft;                               /* times the step is still sent; 0 before its first code */
        private int _pairsLeft;                                 /* times a command is still sent with its direction */
        private readonly List<int> _codes = new List<int>();    /* the codes of the step being sent */
        private int _codesSent;
        private int _stepsInCodes;                              /* 2 when _codes holds a prefix and its direction */
        private bool _checked;                                  /* every action was found to have a key */
        private string _pendingStop;                            /* the reason of a stop the engine reported; null for none */
        private readonly int[] _actionCodes = new int[2];

        /* Whether codes or steps of a macro remain */
        public bool IsActive
        {
            get { return _macro != null; }
        }

        /* The key of the last started macro, also after it ended, until ClearLaunchKey */
        public GHKeyIdentity LaunchKey { get; private set; }

        public void ClearLaunchKey()
        {
            LaunchKey = default(GHKeyIdentity);
        }

        /* Whether some codes of the current step are sent and some are not */
        public bool IsMidStep
        {
            get { return _macro != null && _codesSent > 0; }
        }

        /* Starts a macro from its first step, in the place of a running one */
        public void Start(GHMacro macro, GHKeyIdentity launchKey)
        {
            End();
            LaunchKey = launchKey;
            _macro = macro != null && macro.Steps.Count > 0 ? macro : null;
        }

        /* What Next() would do, without doing it; only Next() finds out that a command has no key */
        public GHMacroFeed Peek(GHKeyContextKind context)
        {
            if (_macro == null)
                return GHMacroFeed.None;
            if (_pendingStop != null)
                return GHMacroFeed.Stopped;
            if (IsMidStep)
                return context == GHKeyContextKind.Play ? GHMacroFeed.Code : GHMacroFeed.Stopped;
            if (!_macro.Steps[_index].IsDirection)
                return context == GHKeyContextKind.Play ? GHMacroFeed.Code : GHMacroFeed.WaitForPlayer;
            if (context == GHKeyContextKind.Direction)
                return GHMacroFeed.Code;
            return context == GHKeyContextKind.Play ? GHMacroFeed.Stopped : GHMacroFeed.WaitForPlayer;
        }

        /* Called at a key read: code is set for Code; reason for Stopped, as the full line for the message window */
        public GHMacroFeed Next(GHKeyContextKind context, byte[] state24, IGHKeyResolveLookups lookups, out int code,
            out string reason)
        {
            code = 0;
            reason = null;
            GHMacroFeed feed = Peek(context);
            if (feed == GHMacroFeed.Stopped)
            {
                reason = Stop(_pendingStop ?? (IsMidStep ? OtherQuestionText : NoDirectionAskedText));
                return feed;
            }
            if (feed != GHMacroFeed.Code)
                return feed;

            if (!IsMidStep)
            {
                string noKey = _checked ? null : FindActionWithoutKey(state24, lookups);
                _checked = true;
                if (noKey == null)
                    noKey = BuildCodes(state24, lookups);
                if (noKey != null)
                {
                    reason = Stop(noKey + " has no key in this game");
                    return GHMacroFeed.Stopped;
                }
            }
            code = TakeCode();
            return GHMacroFeed.Code;
        }

        /* Ends the macro at once and without a message */
        public void StopByPlayer()
        {
            End();
        }

        /* The engine reported an interruption: the next Next() stops the macro when anything of it remains */
        public void StopByInterruption()
        {
            if (_macro != null && _pendingStop == null)
                _pendingStop = InterruptedText;
        }

        /* As StopByInterruption, for lost hit points, which are named also when both were reported */
        public void StopByHitPointLoss()
        {
            if (_macro != null)
                _pendingStop = HitPointLossText;
        }

        private void End()
        {
            _macro = null;
            _index = 0;
            _repeatsLeft = 0;
            _pairsLeft = 0;
            _codes.Clear();
            _codesSent = 0;
            _stepsInCodes = 0;
            _checked = false;
            _pendingStop = null;
        }

        private string Stop(string why)
        {
            string text = "Macro \"" + _macro.Name + "\" stopped: " + why + ".";
            End();
            return text;
        }

        /* The next code of _codes; after the last one the macro moves to its next step, or ends */
        private int TakeCode()
        {
            int code = _codes[_codesSent++];
            if (_codesSent < _codes.Count)
                return code;
            _codes.Clear();
            _codesSent = 0;
            _repeatsLeft--;
            if (_repeatsLeft > 0)
                return code;
            _repeatsLeft = 0;
            bool endsPair = _pairsLeft > 0 && _macro.Steps[_index].IsDirection;
            _index += _stepsInCodes;
            if (endsPair && --_pairsLeft > 0)
                _index -= 2;
            if (_index >= _macro.Steps.Count)
                End();
            return code;
        }

        /* The display name of the first step that cannot be sent in this game; null when every one can */
        private string FindActionWithoutKey(byte[] state24, IGHKeyResolveLookups lookups)
        {
            foreach (GHMacroStep step in _macro.Steps)
            {
                int count = step.IsDirection ? GetDirectionCode(step.Direction, state24, lookups, _actionCodes)
                    : GetActionCodes(step.Action, state24, lookups, _actionCodes);
                if (count <= 0)
                    return DisplayName(step);
            }
            return null;
        }

        /* Fills _codes with the current step: the count, the action, and the direction after a prefix. The count key is
           sent only where the engine needs it to read digits. An action whose own key is a digit, such as a number pad
           direction, would be read as part of the count, so it is sent as a step of its own as many times instead. So is
           a command with the direction after it, because the engine asks for the direction at every repeat.
           Returns the display name of an action without a key, else null. */
        private string BuildCodes(byte[] state24, IGHKeyResolveLookups lookups)
        {
            GHMacroStep step = _macro.Steps[_index];
            _codes.Clear();
            _stepsInCodes = 1;
            bool isRepeat = _repeatsLeft > 0;
            if (!isRepeat)
                _repeatsLeft = 1;
            if (step.IsDirection)
            {
                if (GetDirectionCode(step.Direction, state24, lookups, _actionCodes) <= 0)
                    return DisplayName(step);
                _codes.Add(_actionCodes[0]);
                return null;
            }

            int count = GetActionCodes(step.Action, state24, lookups, _actionCodes);
            if (count <= 0)
                return DisplayName(step);
            GHMovementScheme scheme = GHMovementScheme.FromInputState(state24);
            bool directionNext = _index + 1 < _macro.Steps.Count && _macro.Steps[_index + 1].IsDirection;
            bool isPrefix = GHMacro.NeedsDirection(step.Action);
            if (step.Count > 1 && !isRepeat && _pairsLeft == 0)
            {
                if (directionNext && !isPrefix)
                    _pairsLeft = step.Count;
                else if (IsDigitKey(_actionCodes[0], scheme))
                    _repeatsLeft = step.Count;
                else
                    AddCount(step.Count, scheme);
            }
            int i;
            for (i = 0; i < count; i++)
                _codes.Add(_actionCodes[i]);

            if (isPrefix && directionNext)
            {
                GHMacroStep next = _macro.Steps[_index + 1];
                if (GetDirectionCode(next.Direction, state24, lookups, _actionCodes) <= 0)
                    return DisplayName(next);
                _codes.Add(_actionCodes[0]);
                _stepsInCodes = 2;
            }
            return null;
        }

        /* The count key, only with number_pad or the GnollHack layout, and the decimal digits as -10 - digit */
        private void AddCount(int count, GHMovementScheme scheme)
        {
            if (scheme != null && (scheme.NumPad || scheme.GnhLayout))
                _codes.Add(-100 - GHKeyBindingCatalog.NhkfCount2);
            foreach (char c in count.ToString(CultureInfo.InvariantCulture))
                _codes.Add(-10 - (c - '0'));
        }

        /* Whether the engine gets a digit for the code: the digit itself, or a step code whose direction key is one */
        private static bool IsDigitKey(int code, GHMovementScheme scheme)
        {
            GHMoveDir dir;
            int key = code;
            if (scheme != null && GHMovementScheme.TryGetDirectionOfStepCode(code, out dir))
                key = scheme.GetDirchar((int)dir);
            return key >= '0' && key <= '9';
        }

        /* What the action sends while playing; returns the number of codes, 0 when it has none */
        private static int GetActionCodes(GHKeyTarget action, byte[] state24, IGHKeyResolveLookups lookups, int[] codes)
        {
            if (action.Kind == GHKeyTargetKind.Move)
                return GHKeyMapResolver.ResolveMove(action, GHKeyContextKind.Play, state24, codes);
            return GHKeyMapResolver.ResolveName(action.Name, GHKeyContextKind.Play, lookups, codes);
        }

        /* The one code that answers a direction prompt; 0 when there is none */
        private static int GetDirectionCode(GHMacroDirection direction, byte[] state24, IGHKeyResolveLookups lookups, int[] codes)
        {
            if (direction == GHMacroDirection.Self)
                return GHKeyMapResolver.ResolveName(SelfDirectionName, GHKeyContextKind.Direction, lookups, codes);
            return GHKeyMapResolver.ResolveMove(GHKeyTarget.FromMove((GHMoveDir)(int)direction, GHMoveMode.Step),
                GHKeyContextKind.Direction, state24, codes);
        }

        private static string DisplayName(GHMacroStep step)
        {
            return step.IsDirection ? GHMacroStep.DirectionDisplayName(step.Direction)
                : GHKeyBindingCommandText.ActionDisplayName(step.Action, false);
        }
    }
}
