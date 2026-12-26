using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace GnollHackX
{
    /* The directions a macro can give, the first ten in the order of GHMoveDir; Self is the hero's own square */
    public enum GHMacroDirection
    {
        W = 0,
        NW,
        N,
        NE,
        E,
        SE,
        S,
        SW,
        Up,
        Down,
        Self,
    }

    /* One step of a macro: a command, a prefix key or a movement with a count, or a direction. Immutable. */
    public sealed class GHMacroStep
    {
        public const string DirectionPrefix = "dir.";

        public bool IsDirection { get; }

        /* Kind Name or Move; Kind None for a direction */
        public GHKeyTarget Action { get; }

        /* 1 to GHMacro.MaxCount; 1 for a direction */
        public int Count { get; }

        public GHMacroDirection Direction { get; }

        private GHMacroStep(bool isDirection, GHKeyTarget action, int count, GHMacroDirection direction)
        {
            IsDirection = isDirection;
            Action = action;
            Count = count;
            Direction = direction;
        }

        public static GHMacroStep FromAction(GHKeyTarget action, int count)
        {
            return new GHMacroStep(false, action, count, GHMacroDirection.W);
        }

        public static GHMacroStep FromDirection(GHMacroDirection direction)
        {
            return new GHMacroStep(true, default(GHKeyTarget), 1, direction);
        }

        /* "West", "North-west", "Up", "Yourself" */
        public static string DirectionDisplayName(GHMacroDirection direction)
        {
            if (direction == GHMacroDirection.Self)
                return GHKeyBindingCommandText.SpecialKeyDisplayName(GHMacroRunner.SelfDirectionName);
            string name = GHKeyBindingCommandText.DirectionName((GHMoveDir)(int)direction);
            return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
        }

        /* "Wait x 200" with a multiplication sign, "Kick" for a count of 1, "West" for a direction */
        public string DisplayText(bool mac)
        {
            if (IsDirection)
                return DirectionDisplayName(Direction);
            string name = GHKeyBindingCommandText.ActionDisplayName(Action, mac);
            return Count == 1 ? name : name + " \u00D7 " + Count.ToString(CultureInfo.InvariantCulture);
        }

        /* The step as a MACRO line writes it: "200*wait", "kick", "dir.w" */
        public string ToText()
        {
            if (IsDirection)
                return DirectionPrefix + DirectionText(Direction);
            string text = GHKeyCode.TargetToText(Action);
            return Count == 1 ? text : Count.ToString(CultureInfo.InvariantCulture) + "*" + text;
        }

        /* Reads one step of a MACRO line; false for a count outside 1 to GHMacro.MaxCount, an unknown direction and an
           action no macro can have. A command name is not checked against the catalog. */
        public static bool TryParse(string text, out GHMacroStep step)
        {
            step = null;
            if (text == null)
                return false;
            string s = text.Trim();
            if (s.StartsWith(DirectionPrefix, StringComparison.Ordinal))
            {
                string name = s.Substring(DirectionPrefix.Length);
                GHMacroDirection d;
                for (d = GHMacroDirection.W; d <= GHMacroDirection.Self; d++)
                {
                    if (name == DirectionText(d))
                    {
                        step = FromDirection(d);
                        return true;
                    }
                }
                return false;
            }

            int count = 1;
            int star = s.IndexOf('*');
            if (star >= 0)
            {
                if (!int.TryParse(s.Substring(0, star), NumberStyles.None, CultureInfo.InvariantCulture, out count)
                    || count < 1 || count > GHMacro.MaxCount)
                    return false;
                s = s.Substring(star + 1);
                /* A direction has no count */
                if (s.StartsWith(DirectionPrefix, StringComparison.Ordinal))
                    return false;
            }
            GHKeyTarget action;
            if (!GHKeyCode.TryParseTarget(s, out action) || !GHMacro.IsAllowedKind(action))
                return false;
            step = FromAction(action, count);
            return true;
        }

        /* w nw n ne e se s sw up down self */
        private static string DirectionText(GHMacroDirection direction)
        {
            return direction == GHMacroDirection.Self ? "self" : GHKeyCode.MoveDirName((GHMoveDir)(int)direction);
        }

        public override string ToString()
        {
            return ToText();
        }
    }

    /* A macro: a named list of steps that a key runs while playing. Its key binding target is the name
       "macro.<id>". Immutable; the constructor does not check anything, Validate does. */
    public sealed class GHMacro
    {
        public const string NamePrefix = "macro.";
        public const int MaxSteps = 12;
        public const int MaxCount = 999;
        public const int MaxUserMacros = 50;
        public const int MaxNameLength = 40;
        public const int IdLength = 8;

        /* The ids of the built-in macros */
        public const string RestId = "rest";
        public const string Search20Id = "search20";

        public const string EmptyNameText = "Type a name for the macro.";

        /* Commands and special keys no macro can have: counts, repeats, prompts for a name, leaving the game, and special
           keys that depend on the number pad or belong to prompts */
        private static readonly string[] _notAllowed =
        {
            "#", "count", "count2", "repeat", "repeat.alternate", "reqmenu", "save", "quit", "run.numpad", "fight.numpad",
            "doinv", "doseeworn", "redraw", "redraw.numpad",
        };

        /* The prefix keys, after which the game reads the direction key at once */
        private static readonly string[] _prefixes = { "fight", "run", "rush", "nopickup", "run.nopickup" };

        private readonly GHMacroStep[] _steps;

        /* A built-in id, or eight lower-case hexadecimal digits */
        public string Id { get; }

        public string Name { get; }

        public IReadOnlyList<GHMacroStep> Steps
        {
            get { return _steps; }
        }

        public GHMacro(string id, string name, IEnumerable<GHMacroStep> steps)
        {
            Id = id ?? "";
            Name = name ?? "";
            List<GHMacroStep> list = new List<GHMacroStep>();
            if (steps != null)
            {
                foreach (GHMacroStep step in steps)
                {
                    if (step != null)
                        list.Add(step);
                }
            }
            _steps = list.ToArray();
        }

        public bool IsBuiltIn
        {
            get { return IsBuiltInId(Id); }
        }

        /* "macro.<id>", the name its key bindings hold */
        public string TargetName
        {
            get { return NamePrefix + Id; }
        }

        public GHKeyTarget Target
        {
            get { return GHKeyTarget.FromName(TargetName); }
        }

        /* A random id for a new macro */
        public static string NewId()
        {
            return Guid.NewGuid().ToString("N").Substring(0, IdLength);
        }

        /* Eight characters 0-9 and a-f; false for the built-in ids */
        public static bool IsValidUserId(string id)
        {
            if (id == null || id.Length != IdLength)
                return false;
            foreach (char c in id)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                    return false;
            }
            return true;
        }

        public static bool IsBuiltInId(string id)
        {
            return id == RestId || id == Search20Id;
        }

        public static bool IsMacroName(string targetName)
        {
            return targetName != null && targetName.StartsWith(NamePrefix, StringComparison.Ordinal);
        }

        /* Whether an action can be a step: a movement, or a command the screen offers or a prefix key. Without a catalog,
           any name that is not excluded. */
        public static bool IsAllowedStep(GHKeyTarget action, GHKeyBindingCatalog catalog)
        {
            if (!IsAllowedKind(action))
                return false;
            if (action.Kind == GHKeyTargetKind.Move || catalog == null || catalog.IsSpecialKey(action.Name))
                return true;
            return GHKeyBindingCommandText.IsOffered(catalog.GetCommand(action.Name));
        }

        /* IsAllowedStep without the check that the command exists */
        internal static bool IsAllowedKind(GHKeyTarget action)
        {
            if (action.Kind == GHKeyTargetKind.Move)
                return true;
            return action.Kind == GHKeyTargetKind.Name && !string.IsNullOrEmpty(action.Name) && !IsMacroName(action.Name)
                && GHKeyCode.ContextOfName(action.Name) == GHKeyContextKind.Play
                && Array.IndexOf(_notAllowed, action.Name) < 0;
        }

        /* Whether the action is a prefix key: fight, run, rush, nopickup or run.nopickup */
        public static bool NeedsDirection(GHKeyTarget action)
        {
            return action.Kind == GHKeyTargetKind.Name && Array.IndexOf(_prefixes, action.Name) >= 0;
        }

        /* Null when the macro can be saved, else the message to show. The name follows the rules of preset names. */
        public string Validate(GHKeyBindingCatalog catalog)
        {
            string name = GHKeyBindingUserTemplateFile.CleanName(Name);
            if (name.Length == 0)
                return EmptyNameText;
            if (name.Length > MaxNameLength)
                return "Use at most " + MaxNameLength.ToString(CultureInfo.InvariantCulture) + " characters.";
            if (_steps.Length == 0)
                return "Add at least one command.";
            if (_steps.Length > MaxSteps)
                return "A macro can have at most " + MaxSteps.ToString(CultureInfo.InvariantCulture) + " steps.";

            int i;
            for (i = 0; i < _steps.Length; i++)
            {
                GHMacroStep step = _steps[i];
                if (step.IsDirection)
                {
                    if (i == 0)
                        return "A macro must start with a command.";
                    if (_steps[i - 1].IsDirection)
                        return "A direction must follow a command.";
                    continue;
                }
                string display = GHKeyBindingCommandText.ActionDisplayName(step.Action, false);
                if (!IsAllowedStep(step.Action, catalog))
                    return display.Length > 0 ? display + " can't be used in a macro." : "Choose a command for every step.";
                if (step.Count < 1 || step.Count > MaxCount)
                    return "Use a count from 1 to " + MaxCount.ToString(CultureInfo.InvariantCulture) + ".";
                if (NeedsDirection(step.Action) && i < _steps.Length - 1 && !_steps[i + 1].IsDirection)
                    return "Add a direction after " + display + ".";
            }
            return null;
        }

        /* "Kick, West" */
        public string StepsDisplayText(bool mac)
        {
            StringBuilder sb = new StringBuilder();
            foreach (GHMacroStep step in _steps)
            {
                if (sb.Length > 0)
                    sb.Append(", ");
                sb.Append(step.DisplayText(mac));
            }
            return sb.ToString();
        }

        /* Whether both macros have the same steps in the same order, whatever their ids and names */
        public bool SameSteps(GHMacro other)
        {
            if (other == null || other._steps.Length != _steps.Length)
                return false;
            int i;
            for (i = 0; i < _steps.Length; i++)
            {
                if (!string.Equals(_steps[i].ToText(), other._steps[i].ToText(), StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        /* "MACRO=3f2a9c01:kick,dir.w:Kick west"; the name is written cleaned, so that it stays on the line */
        public string ToLine()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(GHKeyBindingFile.MacroPrefix).Append(Id).Append(':');
            int i;
            for (i = 0; i < _steps.Length; i++)
            {
                if (i > 0)
                    sb.Append(',');
                sb.Append(_steps[i].ToText());
            }
            return sb.Append(':').Append(GHKeyBindingUserTemplateFile.CleanName(Name)).ToString();
        }

        /* Reads a MACRO line; the name is all that follows the second ':'. False for a built-in or malformed id, a step
           that cannot be read, no steps or more than MaxSteps, and an empty name. A command this version does not know
           is kept. */
        public static bool TryParseLine(string line, out GHMacro macro)
        {
            macro = null;
            if (line == null)
                return false;
            string s = line.Trim();
            if (!s.StartsWith(GHKeyBindingFile.MacroPrefix, StringComparison.OrdinalIgnoreCase))
                return false;
            s = s.Substring(GHKeyBindingFile.MacroPrefix.Length);
            int first = s.IndexOf(':');
            int second = first >= 0 ? s.IndexOf(':', first + 1) : -1;
            if (second < 0)
                return false;

            string id = s.Substring(0, first).Trim();
            if (!IsValidUserId(id))
                return false;
            string name = GHKeyBindingUserTemplateFile.NormalizeName(s.Substring(second + 1));
            if (name.Length == 0)
                return false;
            string[] parts = s.Substring(first + 1, second - first - 1).Split(',');
            if (parts.Length > MaxSteps)
                return false;
            List<GHMacroStep> steps = new List<GHMacroStep>();
            foreach (string part in parts)
            {
                GHMacroStep step;
                if (!GHMacroStep.TryParse(part, out step))
                    return false;
                steps.Add(step);
            }
            macro = new GHMacro(id, name, steps);
            return true;
        }

        public override string ToString()
        {
            return ToLine();
        }
    }

    /* The built-in macros and the player's own. Immutable; Current is swapped as a whole and read without a lock from
       the UI thread and the game thread. */
    public sealed class GHMacroSet
    {
        private static readonly GHMacro[] _builtIns =
        {
            new GHMacro(GHMacro.RestId, "Rest", new GHMacroStep[] { GHMacroStep.FromAction(GHKeyTarget.FromName("wait"), 200) }),
            new GHMacro(GHMacro.Search20Id, "Search 20", new GHMacroStep[] { GHMacroStep.FromAction(GHKeyTarget.FromName("search"), 20) }),
        };

        public static readonly GHMacroSet BuiltInOnly = new GHMacroSet(null);

        private static GHMacroSet _current = BuiltInOnly;

        private readonly GHMacro[] _userMacros;

        /* Macros with a built-in id are left out; of two with the same id, the later one is kept */
        public GHMacroSet(IEnumerable<GHMacro> userMacros)
        {
            List<GHMacro> list = new List<GHMacro>();
            if (userMacros != null)
            {
                foreach (GHMacro macro in userMacros)
                {
                    if (macro == null || macro.IsBuiltIn)
                        continue;
                    list.RemoveAll(m => m.Id == macro.Id);
                    list.Add(macro);
                }
            }
            list.Sort(CompareMacros);
            _userMacros = list.ToArray();
        }

        /* The macros in use; setting null restores BuiltInOnly */
        public static GHMacroSet Current
        {
            get { return Interlocked.CompareExchange(ref _current, null, null); }
            set { Interlocked.Exchange(ref _current, value ?? BuiltInOnly); }
        }

        public IReadOnlyList<GHMacro> BuiltIns
        {
            get { return _builtIns; }
        }

        /* Sorted by name, ignoring case */
        public IReadOnlyList<GHMacro> UserMacros
        {
            get { return _userMacros; }
        }

        /* The built-in macros and then the player's own */
        public IEnumerable<GHMacro> All
        {
            get
            {
                List<GHMacro> all = new List<GHMacro>(_builtIns);
                all.AddRange(_userMacros);
                return all;
            }
        }

        /* Null when no macro has the id */
        public GHMacro Find(string id)
        {
            foreach (GHMacro macro in _builtIns)
            {
                if (macro.Id == id)
                    return macro;
            }
            foreach (GHMacro macro in _userMacros)
            {
                if (macro.Id == id)
                    return macro;
            }
            return null;
        }

        /* The macro of a "macro.<id>" name; null when the name is not one or the set lacks the macro */
        public GHMacro FindByTargetName(string targetName)
        {
            return GHMacro.IsMacroName(targetName) ? Find(targetName.Substring(GHMacro.NamePrefix.Length)) : null;
        }

        /* The set with the macro added, or put in the place of the one with its id; a built-in id changes nothing */
        public GHMacroSet With(GHMacro macro)
        {
            if (macro == null || macro.IsBuiltIn)
                return this;
            List<GHMacro> list = new List<GHMacro>(_userMacros);
            list.Add(macro);
            return new GHMacroSet(list);
        }

        /* The set without the player's macro of the id */
        public GHMacroSet Without(string id)
        {
            List<GHMacro> list = new List<GHMacro>(_userMacros);
            return list.RemoveAll(m => m.Id == id) > 0 ? new GHMacroSet(list) : this;
        }

        /* Whether both sets have the same macros with the same names and steps */
        public bool ContentEquals(GHMacroSet other)
        {
            if (other == null || other._userMacros.Length != _userMacros.Length)
                return false;
            int i;
            for (i = 0; i < _userMacros.Length; i++)
            {
                if (!string.Equals(_userMacros[i].ToLine(), other._userMacros[i].ToLine(), StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        /* Whether both sets have macros with the same ids and steps; names are not compared */
        public bool SameIdsAndSteps(GHMacroSet other)
        {
            if (other == null || other._userMacros.Length != _userMacros.Length)
                return false;
            foreach (GHMacro macro in _userMacros)
            {
                if (!macro.SameSteps(other.Find(macro.Id)))
                    return false;
            }
            return true;
        }

        /* The macro, with a numbered name such as "Sleep (2)" when another macro of the set, built-in ones included, has
           its name */
        public GHMacro WithFreeName(GHMacro macro)
        {
            List<string> taken = new List<string>();
            foreach (GHMacro other in All)
            {
                if (other.Id != macro.Id)
                    taken.Add(other.Name);
            }
            string name = GHKeyBindingUserTemplateFile.FreeName(GHKeyBindingUserTemplateFile.NormalizeName(macro.Name), taken, "Macro");
            return string.Equals(name, macro.Name, StringComparison.Ordinal) ? macro : new GHMacro(macro.Id, name, macro.Steps);
        }

        private static int CompareMacros(GHMacro a, GHMacro b)
        {
            int c = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            if (c != 0)
                return c;
            c = string.CompareOrdinal(a.Name, b.Name);
            return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
        }
    }
}
