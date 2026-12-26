using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* Where a key's action comes from, as the Key Bindings screen shows it */
    public enum GHKeyBindingSource
    {
        None = 0,
        Default,            /* the engine's default binding or the movement scheme */
        DefaultBehavior,    /* the game page's built-in handling of a key no binding names (GHKeyMapDefaults) */
        Positional,         /* a non-ASCII letter acting as the US letter on the same key */
        OptionsFile,        /* a BINDINGS line of defaults.gnh */
        ThisScreen,         /* keybindings.gnh or keymap.gnh */
        Pending,            /* a change of this screen that a running game takes at its next start or load */
    }

    [Flags]
    public enum GHKeyBindingFlags
    {
        None = 0,
        SchemeKey = 1,              /* the movement scheme owns the key in this context; locked */
        CountDigit = 2,             /* a count digit in Vi-keys; locked */
        Reserved = 4,               /* kept by the game, the system or Steam; never rebindable */
        Unavailable = 8,            /* the platform cannot deliver the key */
        OverriddenInContext = 16,   /* the key's movement entry is overridden by this context's own entry */
        HiddenByFrontendEntry = 32, /* a frontend entry hides the key's engine binding in this context */
        Internal = 64,              /* the byte is an internal key */
        ChangedFromDefault = 128,
    }

    public enum GHKeyBindingLayer
    {
        None = 0,
        Engine,     /* keybindings.gnh, the options file or the engine's defaults */
        Frontend,   /* keymap.gnh */
    }

    public enum GHKeyBindingPlatform
    {
        Windows = 0,
        MacOS,
        Linux,
        Android,
        iOS,
    }

    /* Everything the display resolver reads */
    public sealed class GHKeyBindingResolverInput
    {
        public GHKeyBindingCatalog Catalog { get; set; }

        /* The Default Vi-Keys setting, which sets the scheme a game starts with before the options file */
        public bool DefaultViKeys { get; set; }

        /* The engine's scheme when a game is running; null otherwise */
        public GHMovementScheme RunningScheme { get; set; }

        public bool RestOnSpace { get; set; }
        public GHOptionsFileBindings OptionsFile { get; set; }
        public GHEngineBindings EngineBindings { get; set; }

        /* keybindings.gnh as the running game loaded it; null when no game is running */
        public GHEngineBindings RunningEngineBindings { get; set; }

        public IList<GHKeyMapEntry> FrontendEntries { get; set; }

        /* The macros that entries name; null for GHMacroSet.Current */
        public GHMacroSet Macros { get; set; }

        public GHKeyBindingPlatform Platform { get; set; }

        /* The Steam Deck's grip key bridge is active: F2-F5 with no modifier are its keys */
        public bool GripBridgeActive { get; set; }

        /* Started from Steam, which keeps F12 */
        public bool Steam { get; set; }

        public GHKeyBindingResolverInput Clone()
        {
            return (GHKeyBindingResolverInput)MemberwiseClone();
        }
    }

    /* What one key does in one context, for the Key Bindings screen */
    public sealed class GHKeyBindingDisplay
    {
        public GHKeyIdentity Key { get; internal set; }
        public GHKeyContextKind Context { get; internal set; }

        /* The effective action; Kind None when the key does nothing here */
        public GHKeyTarget Action { get; internal set; }
        public GHKeyBindingSource Source { get; internal set; }
        public int OptionsFileLine { get; internal set; }
        public GHKeyBindingLayer Layer { get; internal set; }
        public GHKeyBindingFlags Flags { get; internal set; }

        /* What the key does with no options file and no change of this screen */
        public GHKeyTarget DefaultAction { get; internal set; }
        public GHKeyBindingSource DefaultSource { get; internal set; }

        /* The engine binding a frontend entry hides; Kind None when nothing is hidden */
        public GHKeyTarget HiddenEngineAction { get; internal set; }

        /* The classic byte of the key; -1 for an extended key */
        public int Byte { get; internal set; }

        /* For a positional default, the US letter whose action the key has */
        public int PositionalLetter { get; internal set; }

        public string ReservedOwner { get; internal set; }
        public string UnavailableReason { get; internal set; }

        public bool HasAction
        {
            get { return Action.Kind != GHKeyTargetKind.None && Action.Kind != GHKeyTargetKind.Nothing; }
        }

        public bool IsLocked
        {
            get { return (Flags & (GHKeyBindingFlags.SchemeKey | GHKeyBindingFlags.CountDigit | GHKeyBindingFlags.Reserved | GHKeyBindingFlags.Unavailable)) != 0; }
        }

        public bool IsPending
        {
            get { return Source == GHKeyBindingSource.Pending; }
        }
    }

    /* The display side of key bindings: the effective engine table (defaults, the options file, Rest on Space and
       keybindings.gnh, followed through the movement scheme) and keymap.gnh over the built-in defaults, resolved per
       key and context with the precedence the game uses. Immutable. */
    public sealed class GHKeyBindingResolver
    {
        /* The owner of a classic key whose byte is one of the eight unnamed travel and click keys while playing */
        public const string ClickAndTravelOwner = "The game uses this key for map clicks and travel";

        private static readonly GHKeyContextKind[] PromptContexts = { GHKeyContextKind.Play, GHKeyContextKind.Location, GHKeyContextKind.Direction };

        private readonly GHKeyBindingResolverInput _input;
        private readonly GHKeyBindingCatalog _catalog;
        private readonly GHEngineKeyTable _defaultTable;
        private readonly GHEngineKeyTable _baseTable;
        private readonly GHEngineKeyTable _effectiveTable;
        private readonly GHEngineKeyTable _runningTable;
        private readonly GHEngineBindings _engine;
        private readonly GHKeyMapResolver _frontend;
        private readonly Dictionary<GHKeyContextKind, Dictionary<GHKeyTarget, List<GHKeyIdentity>>> _keysByAction =
            new Dictionary<GHKeyContextKind, Dictionary<GHKeyTarget, List<GHKeyIdentity>>>();

        public GHKeyBindingResolver(GHKeyBindingResolverInput input)
        {
            if (input == null || input.Catalog == null)
                throw new ArgumentNullException(nameof(input));
            _input = input.Clone();
            _catalog = input.Catalog;
            _engine = input.EngineBindings != null ? input.EngineBindings.Clone() : new GHEngineBindings();
            _input.EngineBindings = _engine;
            _input.Macros = input.Macros ?? GHMacroSet.Current;
            _input.RunningEngineBindings = input.RunningEngineBindings != null ? input.RunningEngineBindings.Clone() : null;

            GHMovementScheme gui = GuiScheme(input.DefaultViKeys);
            GHMovementScheme display = EffectiveScheme(input.RunningScheme, input.OptionsFile, input.DefaultViKeys);

            _defaultTable = _catalog.CreateDefaultTable(display);
            _baseTable = BuildTable(_catalog, gui, input.OptionsFile, input.RestOnSpace, null, input.RunningScheme);
            _effectiveTable = BuildTable(_catalog, gui, input.OptionsFile, input.RestOnSpace, _engine, input.RunningScheme);
            _runningTable = _input.RunningEngineBindings != null
                ? BuildTable(_catalog, gui, input.OptionsFile, input.RestOnSpace, _input.RunningEngineBindings, input.RunningScheme)
                : null;
            _frontend = GHKeyMapResolver.Create(input.FrontendEntries);
            _input.FrontendEntries = new List<GHKeyMapEntry>(_frontend.Entries);
        }

        private GHKeyBindingResolver(GHKeyBindingResolver other, IList<GHKeyMapEntry> frontendEntries)
        {
            _input = other._input.Clone();
            _catalog = other._catalog;
            _engine = other._engine;
            _defaultTable = other._defaultTable;
            _baseTable = other._baseTable;
            _effectiveTable = other._effectiveTable;
            _runningTable = other._runningTable;
            _frontend = GHKeyMapResolver.Create(frontendEntries);
            _input.FrontendEntries = new List<GHKeyMapEntry>(_frontend.Entries);
        }

        /* The same engine state with other frontend entries */
        public GHKeyBindingResolver WithFrontendEntries(IList<GHKeyMapEntry> entries)
        {
            return new GHKeyBindingResolver(this, entries);
        }

        public GHKeyBindingCatalog Catalog
        {
            get { return _catalog; }
        }

        /* A copy that shares nothing mutable with the resolver */
        public GHKeyBindingResolverInput Input
        {
            get
            {
                GHKeyBindingResolverInput copy = _input.Clone();
                copy.EngineBindings = _input.EngineBindings != null ? _input.EngineBindings.Clone() : null;
                copy.RunningEngineBindings = _input.RunningEngineBindings != null ? _input.RunningEngineBindings.Clone() : null;
                copy.FrontendEntries = _input.FrontendEntries != null ? new List<GHKeyMapEntry>(_input.FrontendEntries) : null;
                return copy;
            }
        }

        /* The scheme the screen shows: the running game's, else the options file's, else the Default Vi-Keys setting's */
        public GHMovementScheme Scheme
        {
            get { return _effectiveTable.Scheme; }
        }

        /* The engine's defaults for the scheme: no options file, no keybindings.gnh */
        public GHEngineKeyTable DefaultTable
        {
            get { return _defaultTable.Clone(); }
        }

        /* Defaults, the options file and Rest on Space, without keybindings.gnh */
        public GHEngineKeyTable BaseTable
        {
            get { return _baseTable.Clone(); }
        }

        /* Everything the engine reads at a game start */
        public GHEngineKeyTable EffectiveTable
        {
            get { return _effectiveTable.Clone(); }
        }

        /* The table the running game uses; null when no game is running */
        public GHEngineKeyTable RunningTable
        {
            get { return _runningTable != null ? _runningTable.Clone() : null; }
        }

        public GHKeyMapResolver FrontendMap
        {
            get { return _frontend; }
        }

        public IReadOnlyList<GHKeyMapEntry> FrontendEntries
        {
            get { return _frontend.Entries; }
        }

        /* The scheme a game starts with before the options file */
        public static GHMovementScheme GuiScheme(bool defaultViKeys)
        {
            return defaultViKeys ? GHMovementSchemes.ViKeys : GHMovementSchemes.NumberPad;
        }

        /* The engine's scheme when a game runs, else the options file's number_pad, else the Default Vi-Keys setting */
        public static GHMovementScheme EffectiveScheme(GHMovementScheme running, GHOptionsFileBindings optionsFile, bool defaultViKeys)
        {
            if (running != null)
                return running;
            if (optionsFile != null && optionsFile.HasNumberPad)
            {
                GHMovementScheme s = GHMovementScheme.FromNumberPadOption(optionsFile.NumberPad);
                if (s != null)
                    return s;
            }
            return GuiScheme(defaultViKeys);
        }

        /* The engine table a game start builds: defaults with the GUI's scheme, the options file in order, Rest on
           Space, then keybindings.gnh; followed by the running game's scheme when it differs (an O change) */
        public static GHEngineKeyTable BuildTable(GHKeyBindingCatalog catalog, GHMovementScheme guiScheme, GHOptionsFileBindings optionsFile,
            bool restOnSpace, GHEngineBindings engine, GHMovementScheme runningScheme)
        {
            GHEngineKeyTable table = catalog.CreateDefaultTable(guiScheme ?? GHMovementSchemes.NumberPad);
            if (optionsFile != null)
                optionsFile.ApplyTo(table);
            if (restOnSpace)
                table.BindKey(' ', "wait", GHBindingOrigin.Default);
            if (engine != null)
                engine.ApplyTo(table);
            if (runningScheme != null && !SameScheme(runningScheme, table.Scheme))
                table.ApplyScheme(runningScheme);
            return table;
        }

        public static bool SameScheme(GHMovementScheme a, GHMovementScheme b)
        {
            if (a == null || b == null)
                return a == b;
            return a.NumPad == b.NumPad && a.SwapYz == b.SwapYz && a.GnhLayout == b.GnhLayout
                && a.PcHackCompat == b.PcHackCompat && a.PhoneLayout == b.PhoneLayout;
        }

        /* ---------- Per key ---------- */

        /* The precedence of a key press: a frontend entry (keymap.gnh is resolved before the engine sees the key), then
           while playing a byte of the eight travel and click keys (reserved), then the movement scheme for a classic
           byte it owns, then a built-in default (sent instead of the classic byte), then the engine binding of the
           classic byte, then the positional letter */
        public GHKeyBindingDisplay Resolve(GHKeyIdentity id, GHKeyContextKind context)
        {
            GHKeyBindingDisplay d = new GHKeyBindingDisplay();
            d.Key = id;
            d.Context = context;
            d.Byte = id.IsClassic ? id.ClassicByte : -1;
            d.Action = default(GHKeyTarget);
            d.DefaultAction = default(GHKeyTarget);
            d.HiddenEngineAction = default(GHKeyTarget);
            if (id.IsEmpty)
                return d;

            string owner;
            if (IsReserved(id, _input.Platform, _input.GripBridgeActive, _input.Steam, out owner))
            {
                d.Flags |= GHKeyBindingFlags.Reserved;
                d.ReservedOwner = owner;
                return d;
            }
            string reason;
            if (IsUnavailable(id, _input.Platform, out reason))
            {
                d.Flags |= GHKeyBindingFlags.Unavailable;
                d.UnavailableReason = reason;
                return d;
            }
            if (context == GHKeyContextKind.None)
                return d;

            GHKeyTarget defAction;
            GHKeyBindingSource defSource;
            int defPositional;
            ResolveDefault(id, context, out defAction, out defSource, out defPositional);
            d.DefaultAction = defAction;
            d.DefaultSource = defSource;

            int b = d.Byte;
            GHKeyMapDefault def;
            bool hasDefault = GHKeyMapDefaults.TryGetDefault(id, out def);
            GHKeyBindingFlags lockFlag = GHKeyBindingFlags.None;
            GHKeyTarget schemeAction = default(GHKeyTarget);
            bool locked = b > 0 && !hasDefault && IsSchemeLocked(b, context, _effectiveTable.Scheme, out lockFlag, out schemeAction);

            GHKeyMapEntry entry = EffectiveEntry(_frontend, id, context);
            if (entry != null)
            {
                d.Action = entry.Target;
                d.Layer = GHKeyBindingLayer.Frontend;
                d.Source = IsFrontendEntryPending(entry) ? GHKeyBindingSource.Pending : GHKeyBindingSource.ThisScreen;
                if (entry.Target.Kind == GHKeyTargetKind.Name && HasMoveEntry(_frontend, id))
                    d.Flags |= GHKeyBindingFlags.OverriddenInContext;
                if (locked)
                {
                    if (schemeAction.Kind != GHKeyTargetKind.None)
                    {
                        d.HiddenEngineAction = schemeAction;
                        d.Flags |= GHKeyBindingFlags.HiddenByFrontendEntry;
                    }
                }
                else if (hasDefault)
                {
                    if (def.DisplayTarget != entry.Target)
                    {
                        d.HiddenEngineAction = def.DisplayTarget;
                        d.Flags |= GHKeyBindingFlags.HiddenByFrontendEntry;
                    }
                }
                else if (b > 0)
                {
                    GHKeyTarget hidden;
                    GHBindingOrigin hiddenOrigin;
                    bool hiddenInternal;
                    if (EngineAction(_effectiveTable, b, context, out hidden, out hiddenOrigin, out hiddenInternal) && hidden.Kind != GHKeyTargetKind.None)
                    {
                        d.HiddenEngineAction = hidden;
                        d.Flags |= GHKeyBindingFlags.HiddenByFrontendEntry;
                    }
                }
                MarkChanged(d);
                return d;
            }

            if (context == GHKeyContextKind.Play && b > 0 && !hasDefault && _effectiveTable.IsClickOrTravelByte(b))
            {
                d.Flags |= GHKeyBindingFlags.Reserved;
                d.ReservedOwner = ClickAndTravelOwner;
                d.DefaultAction = default(GHKeyTarget);
                d.DefaultSource = GHKeyBindingSource.None;
                return d;
            }

            if (locked)
            {
                d.Flags |= lockFlag;
                d.Action = schemeAction;
                d.Source = GHKeyBindingSource.Default;
                d.Layer = GHKeyBindingLayer.Engine;
                return d;
            }

            if (hasDefault)
            {
                d.Action = def.DisplayTarget;
                d.Source = GHKeyBindingSource.DefaultBehavior;
                return d;
            }

            if (b > 0)
            {
                GHKeyTarget action;
                GHBindingOrigin origin;
                bool isInternal;
                EngineAction(_effectiveTable, b, context, out action, out origin, out isInternal);
                d.Action = action;
                d.Layer = GHKeyBindingLayer.Engine;
                d.Source = origin.Source == GHKeyBindingSource.None ? GHKeyBindingSource.Default : origin.Source;
                d.OptionsFileLine = origin.Source == GHKeyBindingSource.OptionsFile ? origin.Line : 0;
                if (isInternal)
                    d.Flags |= GHKeyBindingFlags.Internal;
                if (_runningTable != null && IsEngineBytePending(b, context))
                    d.Source = GHKeyBindingSource.Pending;
                if (action.Kind == GHKeyTargetKind.None && origin.Source == GHKeyBindingSource.Default)
                    d.Source = GHKeyBindingSource.None;
                MarkChanged(d);
                return d;
            }

            int positional = id.PositionalClassicByte;
            if (positional > 0)
            {
                GHKeyBindingDisplay p = Resolve(GHKeyIdentity.FromClassicByte(positional), context);
                d.Action = p.Action;
                d.Source = GHKeyBindingSource.Positional;
                d.PositionalLetter = id.PositionalLetter;
                d.Flags |= p.Flags & (GHKeyBindingFlags.SchemeKey | GHKeyBindingFlags.CountDigit);
                return d;
            }
            return d;
        }

        /* A Ctrl+Shift+letter key whose only action is its built-in alias of Ctrl+letter (key:^x): it counts as free,
           and assigning over it displaces nothing, since Ctrl+letter keeps working */
        public static bool IsAliasDefault(GHKeyBindingDisplay d)
        {
            if (d == null || d.Source != GHKeyBindingSource.DefaultBehavior || d.Action.Kind != GHKeyTargetKind.Key)
                return false;
            GHKeyIdentity id = d.Key;
            int cp = id.CodePoint;
            return id.NamedKey == GHNamedKey.None && id.Modifiers == (GHKeyModifiers.Ctrl | GHKeyModifiers.Shift)
                && cp >= 'a' && cp <= 'z';
        }

        /* Whether the key has a built-in default, which the game sends instead of the key's classic byte */
        public static bool HasDefault(GHKeyIdentity id)
        {
            GHKeyMapDefault def;
            return GHKeyMapDefaults.TryGetDefault(id, out def);
        }

        private static void MarkChanged(GHKeyBindingDisplay d)
        {
            if (d.Action != d.DefaultAction && !(IsEmptyAction(d.Action) && IsEmptyAction(d.DefaultAction)))
                d.Flags |= GHKeyBindingFlags.ChangedFromDefault;
        }

        private static bool IsEmptyAction(GHKeyTarget t)
        {
            return t.Kind == GHKeyTargetKind.None || t.Kind == GHKeyTargetKind.Nothing;
        }

        /* The key's action with the engine's defaults alone, for the scheme the screen shows */
        private void ResolveDefault(GHKeyIdentity id, GHKeyContextKind context, out GHKeyTarget action, out GHKeyBindingSource source, out int positional)
        {
            action = default(GHKeyTarget);
            source = GHKeyBindingSource.None;
            positional = 0;
            int b = id.IsClassic ? id.ClassicByte : -1;
            GHKeyMapDefault def;
            bool hasDefault = GHKeyMapDefaults.TryGetDefault(id, out def);
            if (b > 0 && !hasDefault)
            {
                GHKeyBindingFlags lockFlag;
                if (IsSchemeLocked(b, context, _defaultTable.Scheme, out lockFlag, out action))
                {
                    source = GHKeyBindingSource.Default;
                    return;
                }
            }
            if (hasDefault)
            {
                action = def.DisplayTarget;
                source = GHKeyBindingSource.DefaultBehavior;
                return;
            }
            if (b > 0)
            {
                GHBindingOrigin origin;
                bool isInternal;
                EngineAction(_defaultTable, b, context, out action, out origin, out isInternal);
                source = action.Kind != GHKeyTargetKind.None ? GHKeyBindingSource.Default : GHKeyBindingSource.None;
                return;
            }
            int p = id.PositionalClassicByte;
            if (p > 0)
            {
                int dummy;
                ResolveDefault(GHKeyIdentity.FromClassicByte(p), context, out action, out source, out dummy);
                if (action.Kind != GHKeyTargetKind.None)
                    source = GHKeyBindingSource.Positional;
                positional = id.PositionalLetter;
            }
        }

        /* Whether the scheme owns the byte in the context, and the movement (or pcHack prefix) it is there */
        public static bool IsSchemeLocked(int b, GHKeyContextKind context, GHMovementScheme scheme, out GHKeyBindingFlags flag, out GHKeyTarget action)
        {
            flag = GHKeyBindingFlags.None;
            action = default(GHKeyTarget);
            if (scheme == null || b <= 0 || b > 255)
                return false;
            switch (context)
            {
            case GHKeyContextKind.Play:
                if (scheme.IsOwnedInPlay(b))
                {
                    flag = GHKeyBindingFlags.SchemeKey;
                    action = SchemeActionInPlay(b, scheme);
                    return true;
                }
                if (scheme.IsCountDigit(b))
                {
                    flag = GHKeyBindingFlags.CountDigit;
                    return true;
                }
                return false;
            case GHKeyContextKind.Location:
                if (scheme.IsOwnedInLocation(b))
                {
                    flag = GHKeyBindingFlags.SchemeKey;
                    int i = DirectionIndexForLocation(b, scheme);
                    action = GHKeyTarget.FromMove((GHMoveDir)i, scheme.DirectionIndex(b) >= 0 ? GHMoveMode.Step : GHMoveMode.Far);
                    return true;
                }
                return false;
            case GHKeyContextKind.Direction:
                {
                    int i = scheme.DirectionIndex(b);
                    if (i >= 0)
                    {
                        flag = GHKeyBindingFlags.SchemeKey;
                        action = GHKeyTarget.FromMove((GHMoveDir)i, GHMoveMode.Step);
                        return true;
                    }
                    if (b == scheme.UpKey || b == scheme.DownKey)
                    {
                        flag = GHKeyBindingFlags.SchemeKey;
                        action = GHKeyTarget.FromMove(b == scheme.UpKey ? GHMoveDir.Up : GHMoveDir.Down, GHMoveMode.Step);
                        return true;
                    }
                    return false;
                }
            default:
                return false;
            }
        }

        private static int DirectionIndexForLocation(int b, GHMovementScheme scheme)
        {
            int i = scheme.DirectionIndex(b);
            if (i >= 0)
                return i;
            int low = GHKeyCode.Lowc(b);
            for (i = 0; i < 8; i++)
            {
                if (scheme.GetAlphadirchar(i) == low)
                    return i;
            }
            i = scheme.DirectionIndex(b & 0x7F);
            return i >= 0 ? i : 0;
        }

        /* What rhack() and parse() make of a byte the scheme owns while playing */
        private static GHKeyTarget SchemeActionInPlay(int b, GHMovementScheme scheme)
        {
            int i = scheme.DirectionIndex(b);
            if (i >= 0)
                return GHKeyTarget.FromMove((GHMoveDir)i, GHMoveMode.Step);
            if (scheme.PcHackCompat)
            {
                if (b == '5')
                    return GHKeyTarget.FromName("rush");
                if (b == GHKeyCode.Meta('5'))
                    return GHKeyTarget.FromName("run");
                if (b == GHKeyCode.Meta('0'))
                    return GHKeyTarget.FromName("doinv");
            }
            int um = GHKeyCode.Unmeta(b);
            int low = GHKeyCode.Lowc(b);
            if (scheme.GnhLayout)
            {
                if (!IsDigit(b) && scheme.DirectionIndex(low) >= 0)
                    return GHKeyTarget.FromMove((GHMoveDir)scheme.DirectionIndex(low), GHMoveMode.Far);
                if (IsDigit(um) && scheme.DirectionIndex(um) >= 0)
                    return GHKeyTarget.FromMove((GHMoveDir)scheme.DirectionIndex(um), GHMoveMode.Far);
            }
            else
            {
                int far = scheme.DirectionIndex(scheme.NumPad ? um : low);
                if (far >= 0)
                    return GHKeyTarget.FromMove((GHMoveDir)far, GHMoveMode.Far);
            }
            int run = scheme.DirectionIndex(GHKeyCode.Unctrl(b));
            if (run >= 0)
                return GHKeyTarget.FromMove((GHMoveDir)run, GHMoveMode.Run);
            return default(GHKeyTarget);
        }

        private static bool IsDigit(int c)
        {
            return c >= '0' && c <= '9';
        }

        /* The engine's action for a byte in a context: a special key of the context, else (while playing) the command */
        private bool EngineAction(GHEngineKeyTable table, int b, GHKeyContextKind context, out GHKeyTarget action, out GHBindingOrigin origin, out bool isInternal)
        {
            action = default(GHKeyTarget);
            origin = GHBindingOrigin.Default;
            isInternal = false;
            List<GHCatalogSpecialKey> specials = table.SpecialKeysOn(b, context);
            if (specials.Count > 0)
            {
                action = GHKeyTarget.FromName(specials[0].Name);
                origin = table.GetSpecialKeyOrigin(specials[0].Nhkf);
                return true;
            }
            if (context != GHKeyContextKind.Play)
                return false;
            string cmd = table.GetCommand(b);
            origin = table.GetOrigin(b);
            if (cmd == null)
                return origin.Source != GHKeyBindingSource.Default;
            action = GHKeyTarget.FromName(cmd);
            isInternal = ReferenceEquals(table, _effectiveTable) && _engine.IsInternal(b);
            return true;
        }

        private bool IsEngineBytePending(int b, GHKeyContextKind context)
        {
            if (_runningTable == null)
                return false;
            GHKeyTarget now;
            GHKeyTarget then;
            GHBindingOrigin o;
            bool i;
            EngineAction(_effectiveTable, b, context, out now, out o, out i);
            EngineAction(_runningTable, b, context, out then, out o, out i);
            return now != then;
        }

        /* A frontend entry naming a command that has a byte only after the next game start, or a macro with such a
           command */
        private bool IsFrontendEntryPending(GHKeyMapEntry entry)
        {
            if (_runningTable == null || entry.Target.Kind != GHKeyTargetKind.Name)
                return false;
            if (!GHMacro.IsMacroName(entry.Target.Name))
                return IsCommandPending(entry.Target.Name);
            GHMacro macro = _input.Macros.FindByTargetName(entry.Target.Name);
            if (macro == null)
                return false;
            foreach (GHMacroStep step in macro.Steps)
            {
                if (!step.IsDirection && step.Action.Kind == GHKeyTargetKind.Name && !_catalog.IsSpecialKey(step.Action.Name)
                    && IsCommandPending(step.Action.Name))
                    return true;
            }
            return false;
        }

        private bool IsCommandPending(string command)
        {
            return _catalog.IsCommand(command) && _runningTable.UsableByte(command) == 0 && _effectiveTable.UsableByte(command) != 0;
        }

        /* The frontend entry that decides the key in the context: an interface action or nothing (every context), then
           the context's name entry, the movement entry and the key: entry */
        public static GHKeyMapEntry EffectiveEntry(GHKeyMapResolver map, GHKeyIdentity id, GHKeyContextKind context)
        {
            if (map == null || context == GHKeyContextKind.None)
                return null;
            List<GHKeyMapEntry> entries = map.GetEntries(id);
            GHKeyMapEntry move = null;
            GHKeyMapEntry key = null;
            foreach (GHKeyMapEntry e in entries)
            {
                switch (e.Target.Kind)
                {
                case GHKeyTargetKind.Gui:
                case GHKeyTargetKind.Nothing:
                    return e;
                case GHKeyTargetKind.Name:
                    if (e.AppliesIn(context))
                        return e;
                    break;
                case GHKeyTargetKind.Move:
                    move = e;
                    break;
                case GHKeyTargetKind.Key:
                    key = e;
                    break;
                default:
                    break;
                }
            }
            return move ?? key;
        }

        private static bool HasMoveEntry(GHKeyMapResolver map, GHKeyIdentity id)
        {
            foreach (GHKeyMapEntry e in map.GetEntries(id))
            {
                if (e.Target.Kind == GHKeyTargetKind.Move)
                    return true;
            }
            return false;
        }

        /* ---------- Per action ---------- */

        /* Every key whose effective action in the context is the action: classic keys, keys with frontend entries and
           keys with built-in defaults; internal keys no keyboard produces are not keys */
        public List<GHKeyIdentity> KeysFor(GHKeyTarget action, GHKeyContextKind context)
        {
            Dictionary<GHKeyTarget, List<GHKeyIdentity>> map = KeysByAction(context);
            List<GHKeyIdentity> list;
            return map.TryGetValue(action, out list) ? new List<GHKeyIdentity>(list) : new List<GHKeyIdentity>();
        }

        /* KeysFor in the context the action belongs to: a special key's context, Play for commands, interface actions
           and key codes; for movement, the keys of all three contexts without repeats */
        public List<GHKeyIdentity> KeysFor(GHKeyTarget action)
        {
            if (action.Kind == GHKeyTargetKind.Name)
                return KeysFor(action, GHKeyCode.ContextOfName(action.Name));
            if (action.Kind != GHKeyTargetKind.Move)
                return KeysFor(action, GHKeyContextKind.Play);
            List<GHKeyIdentity> result = new List<GHKeyIdentity>();
            foreach (GHKeyContextKind c in PromptContexts)
            {
                foreach (GHKeyIdentity id in KeysFor(action, c))
                {
                    if (!result.Contains(id))
                        result.Add(id);
                }
            }
            return result;
        }

        public bool HasKeyboardKey(GHKeyTarget action, GHKeyContextKind context)
        {
            Dictionary<GHKeyTarget, List<GHKeyIdentity>> map = KeysByAction(context);
            List<GHKeyIdentity> list;
            return map.TryGetValue(action, out list) && list.Count > 0;
        }

        /* Every key the screen resolves: the classic bytes a keyboard produces, the keys of frontend entries and the
           keys with built-in defaults */
        public List<GHKeyIdentity> KnownKeys()
        {
            List<GHKeyIdentity> result = new List<GHKeyIdentity>();
            HashSet<GHKeyIdentity> seen = new HashSet<GHKeyIdentity>();
            int b;
            for (b = 1; b <= 255; b++)
            {
                GHKeyIdentity id = GHKeyIdentity.FromClassicByte(b);
                if (id.IsEmpty || id.IsPassThrough)
                    continue;
                if (seen.Add(id))
                    result.Add(id);
            }
            foreach (GHKeyMapEntry e in _frontend.Entries)
            {
                if (seen.Add(e.Key))
                    result.Add(e.Key);
            }
            foreach (GHKeyIdentity id in GHKeyMapDefaults.GetDefaultKeys())
            {
                if (seen.Add(id))
                    result.Add(id);
            }
            return result;
        }

        private Dictionary<GHKeyTarget, List<GHKeyIdentity>> KeysByAction(GHKeyContextKind context)
        {
            Dictionary<GHKeyTarget, List<GHKeyIdentity>> map;
            lock (_keysByAction)
            {
                if (_keysByAction.TryGetValue(context, out map))
                    return map;
            }
            map = new Dictionary<GHKeyTarget, List<GHKeyIdentity>>();
            foreach (GHKeyIdentity id in KnownKeys())
            {
                GHKeyBindingDisplay d = Resolve(id, context);
                if (!d.HasAction)
                    continue;
                AddKeyOfAction(map, d.Action, id);
                if (d.Layer == GHKeyBindingLayer.Engine && d.Byte > 0 && (d.Flags & GHKeyBindingFlags.SchemeKey) == 0
                    && d.Action.Kind == GHKeyTargetKind.Name && _catalog.IsSpecialKey(d.Action.Name))
                {
                    foreach (GHCatalogSpecialKey s in _effectiveTable.SpecialKeysOn(d.Byte, context))
                        AddKeyOfAction(map, GHKeyTarget.FromName(s.Name), id);
                }
            }
            lock (_keysByAction)
            {
                _keysByAction[context] = map;
            }
            return map;
        }

        private static void AddKeyOfAction(Dictionary<GHKeyTarget, List<GHKeyIdentity>> map, GHKeyTarget action, GHKeyIdentity id)
        {
            List<GHKeyIdentity> list;
            if (!map.TryGetValue(action, out list))
            {
                list = new List<GHKeyIdentity>();
                map[action] = list;
            }
            if (!list.Contains(id))
                list.Add(id);
        }

        /* The byte a command runs from while playing in the effective table; 0 when none */
        public int UsableByte(string command)
        {
            return _effectiveTable.UsableByte(command);
        }

        /* ---------- Reserved and unavailable keys ---------- */

        /* Escape, Enter, Tab, Backspace and Space keep their own handling; Alt+F4 closes the window; F2-F5 with no
           modifier belong to the Steam Deck's grips while the grip key bridge is active. On Steam, F12 with any
           modifiers belongs to Steam, as do Shift+Tab and Ctrl+Tab, which fold into Tab; GHApp.SendSpecialKeyPress
           drops the same keys. Windows and Command combinations, Alt+Tab and the keys an operating system keeps on
           Android and iOS (Back, Home, App Switch, Globe, volume, power and media keys) never reach the game as key
           identities. */
        public static bool IsReserved(GHKeyIdentity id, GHKeyBindingPlatform platform, bool gripBridgeActive, bool steam, out string owner)
        {
            owner = null;
            if (id.IsPassThrough)
            {
                switch (id.CodePoint)
                {
                case 27: owner = "Escape closes menus and cancels prompts"; break;
                case 13: owner = "Enter confirms"; break;
                case 9:
                    if (steam)
                        owner = "Tab moves between controls, and Steam keeps Shift+Tab and Ctrl+Tab";
                    else
                        owner = "Tab moves between controls";
                    break;
                case 8: owner = "Backspace edits text"; break;
                case 32: owner = "Space is set by the Rest on Space option"; break;
                default: owner = "The game keeps this key"; break;
                }
                return true;
            }
            if (id.NamedKey == GHNamedKey.F4 && (id.Modifiers & GHKeyModifiers.Alt) != 0)
            {
                owner = platform == GHKeyBindingPlatform.MacOS ? "The system keeps Option+F4" : "Alt+F4 closes the window";
                return true;
            }
            if (gripBridgeActive && id.Modifiers == GHKeyModifiers.None && id.NamedKey >= GHNamedKey.F2 && id.NamedKey <= GHNamedKey.F5)
            {
                owner = "The Steam Deck's back grips";
                return true;
            }
            if (steam && id.NamedKey == GHNamedKey.F12)
            {
                owner = "Steam takes screenshots with F12";
                return true;
            }
            return false;
        }

        /* Ctrl+Alt is AltGr on Windows and, with a letter, Alt on Android; Print Screen goes to the system */
        public static bool IsUnavailable(GHKeyIdentity id, GHKeyBindingPlatform platform, out string reason)
        {
            reason = null;
            GHKeyModifiers ca = GHKeyModifiers.Ctrl | GHKeyModifiers.Alt;
            if (platform == GHKeyBindingPlatform.Windows && (id.Modifiers & ca) == ca)
            {
                reason = "Ctrl+Alt is AltGr on Windows";
                return true;
            }
            if (platform == GHKeyBindingPlatform.Android && (id.Modifiers & ca) == ca && id.CodePoint >= 'a' && id.CodePoint <= 'z')
            {
                reason = "Android reads Ctrl+Alt with a letter as Alt";
                return true;
            }
            if (id.NamedKey == GHNamedKey.PrintScreen)
            {
                reason = "The system keeps Print Screen";
                return true;
            }
            return false;
        }

        /* ---------- Helpers for the game integration ---------- */

        /* Whether a frontend entry on the classic key of byte b applies while playing, so that the key does not reach
           the engine binding of b */
        public static bool IsClassicByteHiddenInPlay(GHKeyMapResolver map, int b)
        {
            if (map == null || b <= 0 || b > 255)
                return false;
            GHKeyIdentity id = GHKeyIdentity.FromClassicByte(b);
            if (id.IsEmpty || id.IsPassThrough)
                return false;
            return EffectiveEntry(map, id, GHKeyContextKind.Play) != null;
        }

        /* The key of the first frontend entry, in the order keymap.gnh lists them, that names the command while
           playing; an empty identity when none does */
        public static GHKeyIdentity FirstFrontendKeyForCommand(GHKeyMapResolver map, string commandName)
        {
            if (map == null || string.IsNullOrEmpty(commandName))
                return default(GHKeyIdentity);
            List<GHKeyMapEntry> entries = new List<GHKeyMapEntry>(map.Entries);
            entries.Sort((a, c) =>
            {
                int r = GHKeyBindingFile.EntryContextOrder(a).CompareTo(GHKeyBindingFile.EntryContextOrder(c));
                return r != 0 ? r : string.CompareOrdinal(GHKeyCode.KeyToText(a.Key), GHKeyCode.KeyToText(c.Key));
            });
            foreach (GHKeyMapEntry e in entries)
            {
                if (e.Target.Kind == GHKeyTargetKind.Name && string.Equals(e.Target.Name, commandName, StringComparison.Ordinal)
                    && GHKeyCode.ContextOfName(commandName) == GHKeyContextKind.Play
                    && ReferenceEquals(EffectiveEntry(map, e.Key, GHKeyContextKind.Play), e))
                    return e.Key;
            }
            return default(GHKeyIdentity);
        }
    }
}
