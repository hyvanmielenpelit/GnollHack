using System;
using System.Collections.Generic;
using System.Threading;

namespace GnollHackX
{
    /* The kind of read that takes a key, as the game's key wait reports it */
    public enum GHKeyReadKind
    {
        None = 0,
        GetChar,
        PosKey,
        Direction,
        YnFunction,
        UiWait,
    }

    /* The context a key is resolved in */
    public enum GHKeyContextKind
    {
        None = 0,   /* y/n questions, item, spell and "What command?" prompts, menus, text */
        Play,       /* the command read of parse(), also the second key of a prefix */
        Location,   /* getpos() */
        Direction,  /* getdir() */
    }

    /* What the resolver needs from the running game */
    public interface IGHKeyResolveLookups
    {
        /* The byte the command runs from while playing; 0 if none or not a command */
        int GetUsableCommandByte(string commandName);

        /* The NHKF value of a special key; -1 if the name is not a special key */
        int GetSpecialKeyNhkf(string specialKeyName);

        /* Whether the byte is one the game sends itself for a map click or travel */
        bool IsClickOrTravelByte(int b);
    }

    /* One keymap.gnh line: a key and its target */
    public sealed class GHKeyMapEntry
    {
        public GHKeyIdentity Key { get; }
        public GHKeyTarget Target { get; }

        public GHKeyMapEntry(GHKeyIdentity key, GHKeyTarget target)
        {
            Key = key;
            Target = target;
        }

        /* A gui.* action or nothing, which applies in every context */
        public bool AppliesAlways
        {
            get { return Target.Kind == GHKeyTargetKind.Gui || Target.Kind == GHKeyTargetKind.Nothing; }
        }

        /* A name applies in the context of its name (a command while playing); movement in the three prompt
           contexts; key: in every context; gui.* and nothing always */
        public bool AppliesIn(GHKeyContextKind context)
        {
            switch (Target.Kind)
            {
            case GHKeyTargetKind.Name:
                return context != GHKeyContextKind.None && context == GHKeyCode.ContextOfName(Target.Name);
            case GHKeyTargetKind.Move:
                return context != GHKeyContextKind.None;
            case GHKeyTargetKind.Key:
            case GHKeyTargetKind.Gui:
            case GHKeyTargetKind.Nothing:
                return true;
            default:
                return false;
            }
        }

        public override string ToString()
        {
            return GHKeyCode.KeyToText(Key) + ":" + GHKeyCode.TargetToText(Target);
        }
    }

    /* The frontend layer at key time: keymap.gnh entries over the built-in defaults. Immutable; Current is
       swapped as a whole and read without a lock from the UI thread and the game thread.

       Per key, an entry fills one slot: a name in its context (Play, Location or Direction), movement, key:,
       or "always" (gui.* and nothing). A later entry replaces the earlier one in its slot; an "always" entry
       replaces every other slot of its key, and any other entry removes the key's "always" entry.

       Precedence in a context: the name entry of that context, then the movement entry, then the key: entry,
       then all that the positional letter of a non-ASCII character does, its entries included, then the default,
       then the classic byte. In the context None only key: and what follows it apply. */
    public sealed class GHKeyMapResolver
    {
        private sealed class KeySlots
        {
            public GHKeyMapEntry Play;
            public GHKeyMapEntry Location;
            public GHKeyMapEntry Direction;
            public GHKeyMapEntry Move;
            public GHKeyMapEntry Key;
            public GHKeyMapEntry Always;

            public bool Holds(GHKeyMapEntry e)
            {
                return ReferenceEquals(e, Play) || ReferenceEquals(e, Location) || ReferenceEquals(e, Direction)
                    || ReferenceEquals(e, Move) || ReferenceEquals(e, Key) || ReferenceEquals(e, Always);
            }
        }

        /* Defaults only */
        public static readonly GHKeyMapResolver Empty = new GHKeyMapResolver(new Dictionary<GHKeyIdentity, KeySlots>(), new GHKeyMapEntry[0]);

        private static GHKeyMapResolver _current = Empty;

        private readonly Dictionary<GHKeyIdentity, KeySlots> _slots;
        private readonly GHKeyMapEntry[] _entries;

        private GHKeyMapResolver(Dictionary<GHKeyIdentity, KeySlots> slots, GHKeyMapEntry[] entries)
        {
            _slots = slots;
            _entries = entries;
        }

        /* The resolver in use; setting null restores Empty */
        public static GHKeyMapResolver Current
        {
            get { return Interlocked.CompareExchange(ref _current, null, null); }
            set { Interlocked.Exchange(ref _current, value ?? Empty); }
        }

        /* The entries in effect, in their input order */
        public IReadOnlyList<GHKeyMapEntry> Entries
        {
            get { return _entries; }
        }

        /* Skips null entries, entries without a target and keys that cannot be mapped (empty and pass-through) */
        public static GHKeyMapResolver Create(IEnumerable<GHKeyMapEntry> entries)
        {
            Dictionary<GHKeyIdentity, KeySlots> slots = new Dictionary<GHKeyIdentity, KeySlots>();
            List<GHKeyMapEntry> accepted = new List<GHKeyMapEntry>();
            if (entries != null)
            {
                foreach (GHKeyMapEntry e in entries)
                {
                    if (e == null || e.Key.IsEmpty || e.Key.IsPassThrough || e.Target.Kind == GHKeyTargetKind.None)
                        continue;
                    if (e.Target.Kind == GHKeyTargetKind.Name && string.IsNullOrEmpty(e.Target.Name))
                        continue;

                    KeySlots s;
                    if (!slots.TryGetValue(e.Key, out s))
                    {
                        s = new KeySlots();
                        slots[e.Key] = s;
                    }

                    if (e.AppliesAlways)
                    {
                        s.Play = null;
                        s.Location = null;
                        s.Direction = null;
                        s.Move = null;
                        s.Key = null;
                        s.Always = e;
                    }
                    else
                    {
                        s.Always = null;
                        switch (e.Target.Kind)
                        {
                        case GHKeyTargetKind.Name:
                            switch (GHKeyCode.ContextOfName(e.Target.Name))
                            {
                            case GHKeyContextKind.Location:
                                s.Location = e;
                                break;
                            case GHKeyContextKind.Direction:
                                s.Direction = e;
                                break;
                            default:
                                s.Play = e;
                                break;
                            }
                            break;
                        case GHKeyTargetKind.Move:
                            s.Move = e;
                            break;
                        case GHKeyTargetKind.Key:
                            s.Key = e;
                            break;
                        default:
                            break;
                        }
                    }
                    accepted.Add(e);
                }
            }

            List<GHKeyMapEntry> effective = new List<GHKeyMapEntry>();
            foreach (GHKeyMapEntry e in accepted)
            {
                KeySlots s;
                if (slots.TryGetValue(e.Key, out s) && s.Holds(e))
                    effective.Add(e);
            }
            return new GHKeyMapResolver(slots, effective.ToArray());
        }

        /* The context of a read from its kind and the engine's key input state (byte 0: 1 in_parse, 2 in_getpos,
           4 in_getdir); None without a state */
        public static GHKeyContextKind ContextFrom(GHKeyReadKind kind, byte[] state24)
        {
            if (state24 == null || state24.Length < 1)
                return GHKeyContextKind.None;
            int f = state24[0];
            switch (kind)
            {
            case GHKeyReadKind.Direction:
                return (f & 4) != 0 ? GHKeyContextKind.Direction : GHKeyContextKind.None;
            case GHKeyReadKind.PosKey:
                if ((f & 2) != 0)
                    return GHKeyContextKind.Location;
                if ((f & 1) != 0)
                    return GHKeyContextKind.Play;
                return GHKeyContextKind.None;
            case GHKeyReadKind.GetChar:
                return (f & 1) != 0 ? GHKeyContextKind.Play : GHKeyContextKind.None;
            default:
                return GHKeyContextKind.None;
            }
        }

        /* Every entry in effect for a key: always, then play, location, direction, movement and key: */
        public List<GHKeyMapEntry> GetEntries(GHKeyIdentity id)
        {
            List<GHKeyMapEntry> result = new List<GHKeyMapEntry>();
            KeySlots s;
            if (!_slots.TryGetValue(id, out s))
                return result;
            if (s.Always != null)
                result.Add(s.Always);
            if (s.Play != null)
                result.Add(s.Play);
            if (s.Location != null)
                result.Add(s.Location);
            if (s.Direction != null)
                result.Add(s.Direction);
            if (s.Move != null)
                result.Add(s.Move);
            if (s.Key != null)
                result.Add(s.Key);
            return result;
        }

        public bool IsHandledOnUiThread(GHKeyIdentity id, out GHGuiAction action, out bool drop)
        {
            return IsHandledOnUiThread(id, true, out action, out drop);
        }

        /* Whether the UI thread runs or drops the key at once instead of sending it to the game: its entry is
           gui.* (action) or nothing (drop) in every context; with no entry, its default is an interface action;
           or it is extended with no entry, no default and no positional letter (drop). Without engine support
           entries are ignored. */
        public bool IsHandledOnUiThread(GHKeyIdentity id, bool engineSupport, out GHGuiAction action, out bool drop)
        {
            action = GHGuiAction.None;
            drop = false;
            if (id.IsEmpty || id.IsPassThrough)
                return false;

            KeySlots s;
            if (engineSupport && _slots.TryGetValue(id, out s))
            {
                if (s.Always != null)
                {
                    if (s.Always.Target.Kind == GHKeyTargetKind.Gui && s.Always.Target.Gui != GHGuiAction.None)
                        action = s.Always.Target.Gui;
                    else
                        drop = true;
                    return true;
                }
                return false;
            }

            GHKeyIdentity positional = PositionalKey(id);
            if (!positional.IsEmpty)
                return IsHandledOnUiThread(positional, engineSupport, out action, out drop);

            GHKeyMapDefault d;
            if (GHKeyMapDefaults.TryGetDefault(id, out d))
            {
                if (d.Gui != GHGuiAction.None)
                {
                    action = d.Gui;
                    return true;
                }
                return false;
            }

            if (id.IsExtended)
            {
                drop = true;
                return true;
            }
            return false;
        }

        /* Writes the codes a key sends to the engine in the read that takes it into codes (at least two long) and
           returns how many: 0, 1 or 2. Without engine support entries are ignored and the context is None.
           A pass-through key gives its own byte, except main Enter, which gives none. */
        public int Resolve(GHKeyIdentity id, GHKeyReadKind kind, byte[] state24, bool engineSupport, IGHKeyResolveLookups lookups, int[] codes)
        {
            string macroName;
            return Resolve(id, kind, state24, engineSupport, lookups, codes, out macroName);
        }

        /* As the overload above, for a caller that runs macros: when the key's entry while playing is a macro and the read
           is one of play, returns 0 and sets macroName to its "macro.<id>" name; null in every other case */
        public int Resolve(GHKeyIdentity id, GHKeyReadKind kind, byte[] state24, bool engineSupport, IGHKeyResolveLookups lookups, int[] codes,
            out string macroName)
        {
            macroName = null;
            if (codes == null || codes.Length < 2)
                throw new ArgumentException("The code buffer must hold at least two codes.", nameof(codes));
            if (id.IsEmpty)
                return 0;

            if (id.IsPassThrough)
            {
                int pb = id.ClassicByte;
                if (pb > 0 && pb != 13)
                {
                    codes[0] = pb;
                    return 1;
                }
                return 0;
            }

            GHKeyContextKind context = engineSupport ? ContextFrom(kind, state24) : GHKeyContextKind.None;

            KeySlots s;
            if (engineSupport && _slots.TryGetValue(id, out s))
            {
                if (s.Always != null)
                    return 0;

                if (context != GHKeyContextKind.None)
                {
                    GHKeyMapEntry nameEntry = context == GHKeyContextKind.Play ? s.Play
                        : context == GHKeyContextKind.Location ? s.Location : s.Direction;
                    if (nameEntry != null && context == GHKeyContextKind.Play && GHMacro.IsMacroName(nameEntry.Target.Name))
                    {
                        macroName = nameEntry.Target.Name;
                        return 0;
                    }
                    if (nameEntry != null)
                        return ResolveName(nameEntry.Target.Name, context, lookups, codes);
                    if (s.Move != null)
                        return ResolveMove(s.Move.Target, context, state24, codes);
                }

                if (s.Key != null)
                {
                    codes[0] = s.Key.Target.Byte;
                    return codes[0] > 0 ? 1 : 0;
                }
            }

            GHKeyIdentity positional = PositionalKey(id);
            if (!positional.IsEmpty)
                return Resolve(positional, kind, state24, engineSupport, lookups, codes, out macroName);

            GHKeyMapDefault d;
            if (GHKeyMapDefaults.TryGetDefault(id, out d))
            {
                if (d.Gui != GHGuiAction.None)
                    return 0;
                /* A run is one step where no run prefix is read, as it is for a movement entry */
                if (engineSupport && state24 != null && context != GHKeyContextKind.Play && d.DisplayTarget.Kind == GHKeyTargetKind.Move
                    && d.DisplayTarget.Mode == GHMoveMode.Run && d.NoneContextCodeIn(context) == 0)
                {
                    if (context != GHKeyContextKind.None)
                        return ResolveMove(d.DisplayTarget, context, state24, codes);
                    codes[0] = GHMovementScheme.StepCode(d.DisplayTarget.Dir);
                    return 1;
                }
                return d.CopyCodes(context, codes);
            }

            int b = id.ClassicByte;
            if (b > 0)
            {
                if (context == GHKeyContextKind.Play && lookups != null && lookups.IsClickOrTravelByte(b))
                    return 0;
                codes[0] = b;
                return 1;
            }
            return 0;
        }

        /* The command the key runs while playing, whatever read is waiting now; null for none, a macro, a movement or an
           interface action. state24 gives the movement scheme, and commandOfByte the command bound to a byte. */
        public string CommandInPlay(GHKeyIdentity id, byte[] state24, bool engineSupport, IGHKeyResolveLookups lookups,
            Func<int, string> commandOfByte)
        {
            if (id.IsEmpty || state24 == null || state24.Length < 1 || commandOfByte == null)
                return null;
            byte[] play = (byte[])state24.Clone();
            play[0] = 1; /* in_parse */
            int[] codes = new int[2];
            return Resolve(id, GHKeyReadKind.GetChar, play, engineSupport, lookups, codes) == 1 ? commandOfByte(codes[0]) : null;
        }

        /* The key whose bindings a non-ASCII character on a letter key has: the US letter there; empty for any other
           key */
        private static GHKeyIdentity PositionalKey(GHKeyIdentity id)
        {
            int b = id.PositionalClassicByte;
            return b > 0 ? GHKeyIdentity.FromClassicByte(b) : default(GHKeyIdentity);
        }

        /* A special key of the context sends -100 - NHKF; a command while playing sends its usable byte; anything
           else does nothing */
        internal static int ResolveName(string name, GHKeyContextKind context, IGHKeyResolveLookups lookups, int[] codes)
        {
            if (lookups == null || string.IsNullOrEmpty(name))
                return 0;

            int nhkf = lookups.GetSpecialKeyNhkf(name);
            if (nhkf >= 0)
            {
                if (GHKeyCode.ContextOfName(name) != context)
                    return 0;
                codes[0] = -100 - nhkf;
                return 1;
            }

            if (context == GHKeyContextKind.Play)
            {
                int b = lookups.GetUsableCommandByte(name);
                if (b > 0 && b <= 255)
                {
                    codes[0] = b;
                    return 1;
                }
            }
            return 0;
        }

        /* The movement table: a step sends the step code everywhere; far sends the scheme's far key while playing,
           the eight-square key in a location prompt (the step code when there is none) and the step code in a
           direction prompt; run sends the run prefix and the step code while playing, and is as far elsewhere
           except the direction prompt; up and down send dirchars[9] ('<') and [8] ('>') except in a location prompt */
        internal static int ResolveMove(GHKeyTarget target, GHKeyContextKind context, byte[] state24, int[] codes)
        {
            GHMovementScheme scheme = GHMovementScheme.FromInputState(state24);
            if (scheme == null)
                return 0;

            GHMoveDir dir = target.Dir;
            if (dir == GHMoveDir.Up || dir == GHMoveDir.Down)
            {
                if (context == GHKeyContextKind.Location)
                    return 0;
                int k = dir == GHMoveDir.Up ? scheme.UpKey : scheme.DownKey;
                if (k <= 0)
                    return 0;
                codes[0] = k;
                return 1;
            }

            int step = GHMovementScheme.StepCode(dir);
            if (target.Mode == GHMoveMode.Step || context == GHKeyContextKind.Direction)
            {
                codes[0] = step;
                return 1;
            }

            if (context == GHKeyContextKind.Play)
            {
                if (target.Mode == GHMoveMode.Run)
                {
                    codes[0] = GHKeyMapDefaults.RunPrefixCode;
                    codes[1] = step;
                    return 2;
                }
                int far = scheme.FarKey(dir);
                codes[0] = far != 0 ? far : step;
                return 1;
            }

            int locationFar = scheme.LocationFarKey(dir);
            codes[0] = locationFar != 0 ? locationFar : step;
            return 1;
        }
    }
}
