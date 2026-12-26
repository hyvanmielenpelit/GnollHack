using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* A special key moved to another key by an edit */
    public sealed class GHKeyBindingRelocation
    {
        public GHKeyTarget Action { get; }
        public GHKeyContextKind Context { get; }
        public GHKeyIdentity From { get; }
        public GHKeyIdentity To { get; }

        public GHKeyBindingRelocation(GHKeyTarget action, GHKeyContextKind context, GHKeyIdentity from, GHKeyIdentity to)
        {
            Action = action;
            Context = context;
            From = from;
            To = to;
        }
    }

    /* The outcome of one editor operation */
    public sealed class GHKeyBindingEditResult
    {
        private readonly List<string> _notes = new List<string>();
        private readonly List<GHKeyBindingRelocation> _relocations = new List<GHKeyBindingRelocation>();

        internal GHKeyBindingEditResult()
        {
        }

        /* False when the edit was refused; RefusalReason then says why */
        public bool Succeeded { get; internal set; }

        /* Whether the model changed (and an undo step was added) */
        public bool Changed { get; internal set; }

        public string RefusalReason { get; internal set; }

        /* The toast text, such as "F5 was Search. Search now has no key."; null when there is nothing to say */
        public string Toast { get; internal set; }

        /* Further lines, such as the bindings a scheme change removed */
        public List<string> Notes
        {
            get { return _notes; }
        }

        /* An engine-layer change made while a game runs: it takes effect at the next game start or load */
        public bool IsPending { get; internal set; }

        /* True when the edit did more than the person picked: an action lost its last key or one of its keys, moved to
           another key, or bindings were removed. The screen shows the toast only then. */
        public bool NeedsAttention { get; internal set; }

        public GHKeyIdentity Key { get; internal set; }
        public GHKeyContextKind Context { get; internal set; }

        /* The action the key had before the edit, for the toast's Swap; Kind None when it had none */
        public GHKeyTarget DisplacedAction { get; internal set; }

        public List<GHKeyBindingRelocation> Relocations
        {
            get { return _relocations; }
        }

        internal static GHKeyBindingEditResult Refused(string reason)
        {
            GHKeyBindingEditResult r = new GHKeyBindingEditResult();
            r.Succeeded = false;
            r.RefusalReason = reason;
            return r;
        }

        internal static GHKeyBindingEditResult NoChange()
        {
            GHKeyBindingEditResult r = new GHKeyBindingEditResult();
            r.Succeeded = true;
            return r;
        }
    }

    /* The Key Bindings screen's model and its operations. It holds the options file's bindings (read-only), the engine
       layer (keybindings.gnh, only entries that differ from the defaults and the options
       file, plus internal keys), the frontend layer (keymap.gnh), the macros (macros.gnh) and the Default Vi-Keys
       setting. Every operation is one undo step. Edits choose their layer: a command or special key on a classic key goes
       to the engine layer; extended keys, movement, interface actions, key codes and macros go to the frontend layer. */
    public sealed class GHKeyBindingEditor
    {
        public const string NoInternalKeysLeftText = "No internal keys are left. Give one of the commands that have no key a key first.";
        public const string ReqMenuNeedsPrefixText = "Request a menu works only on a key that is also a movement prefix.";
        public const string ReqMenuName = "reqmenu";
        public const string MacroGoneText = "That macro no longer exists.";

        private static readonly GHKeyContextKind[] PromptContexts = { GHKeyContextKind.Play, GHKeyContextKind.Location, GHKeyContextKind.Direction };

        private sealed class State
        {
            public bool ViKeys;
            public GHEngineBindings Engine;
            public List<GHKeyMapEntry> Frontend;
            public GHOptionsFileBindings OptionsFile;
            public GHMacroSet Macros;
            /* The active template: a custom template's id, a system template's (system:...), or null for none */
            public string ActiveTemplateId;

            public State Clone()
            {
                State s = new State();
                s.ViKeys = ViKeys;
                s.Engine = Engine.Clone();
                s.Frontend = new List<GHKeyMapEntry>(Frontend);
                s.OptionsFile = OptionsFile;
                s.Macros = Macros;
                s.ActiveTemplateId = ActiveTemplateId;
                return s;
            }
        }

        private sealed class EditTrace
        {
            public readonly List<GHKeyBindingRelocation> Relocations = new List<GHKeyBindingRelocation>();
        }

        private readonly GHKeyBindingCatalog _catalog;
        private readonly bool _restOnSpace;
        private readonly bool _isRunningGame;
        private readonly GHMovementScheme _runningScheme;
        private readonly GHEngineBindings _runningEngine;
        private readonly List<State> _undo = new List<State>();
        private readonly List<State> _redo = new List<State>();
        private State _state;
        private State _saved;
        private State _opened;
        private bool _engineRewrite;
        private bool _frontendRewrite;
        private bool _macrosRewrite;
        private GHKeyBindingResolver _resolver;
        /* The game's defaults for _defaultResolverViKeys; null until needed */
        private GHKeyBindingResolver _defaultResolver;
        private bool _defaultResolverViKeys;
        private GHKeyBindingPlatform _platform;
        private bool _gripBridgeActive;
        private bool _steam;

        /* engineBindings and frontendEntries are the loaded files; runningEngineBindings is keybindings.gnh as the
           running game loaded it (engineBindings when null). Stale internal keys and frontend entries naming commands
           without a byte get internal keys at once; NeedsSave then says the files should be written. activeTemplateId
           is the active template's id (see ResolveStoredActiveTemplateId), null or empty for none. macros are those of
           macros.gnh; null for GHMacroSet.Current. */
        public GHKeyBindingEditor(GHKeyBindingCatalog catalog, GHOptionsFileBindings optionsFile, GHEngineBindings engineBindings,
            IEnumerable<GHKeyMapEntry> frontendEntries, bool defaultViKeys, bool restOnSpace, bool isRunningGame,
            GHMovementScheme runningScheme, GHEngineBindings runningEngineBindings = null,
            GHKeyBindingPlatform platform = GHKeyBindingPlatform.Windows, bool gripBridgeActive = false, bool steam = false,
            string activeTemplateId = null, bool engineFileNeedsRewrite = false, bool frontendFileNeedsRewrite = false,
            GHMacroSet macros = null, bool macrosFileNeedsRewrite = false)
        {
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));
            _catalog = catalog;
            _restOnSpace = restOnSpace;
            _isRunningGame = isRunningGame;
            _runningScheme = isRunningGame ? runningScheme : null;
            _platform = platform;
            _gripBridgeActive = gripBridgeActive;
            _steam = steam;

            State s = new State();
            s.ViKeys = defaultViKeys;
            s.Engine = engineBindings != null ? engineBindings.Clone() : new GHEngineBindings();
            s.Frontend = new List<GHKeyMapEntry>(GHKeyMapResolver.Create(frontendEntries).Entries);
            s.OptionsFile = optionsFile ?? GHOptionsFileBindings.Empty;
            s.Macros = macros ?? GHMacroSet.Current;
            s.ActiveTemplateId = string.IsNullOrEmpty(activeTemplateId) ? null : activeTemplateId;
            _runningEngine = isRunningGame ? (runningEngineBindings ?? s.Engine).Clone() : null;

            _saved = s.Clone();
            State normalized = s.Clone();
            string refusal;
            if (Normalize(normalized, out refusal))
                s = normalized;
            _state = s;
            _opened = s.Clone();
            _engineRewrite = engineFileNeedsRewrite || !_state.Engine.ContentEquals(_saved.Engine);
            _frontendRewrite = frontendFileNeedsRewrite || FrontendText(_state.Frontend) != FrontendText(_saved.Frontend);
            _macrosRewrite = macrosFileNeedsRewrite;
        }

        /* ---------- State ---------- */

        public GHKeyBindingCatalog Catalog
        {
            get { return _catalog; }
        }

        public bool IsRunningGame
        {
            get { return _isRunningGame; }
        }

        public bool DefaultViKeys
        {
            get { return _state.ViKeys; }
        }

        public bool RestOnSpace
        {
            get { return _restOnSpace; }
        }

        public GHKeyBindingPlatform Platform
        {
            get { return _platform; }
            set
            {
                _platform = value;
                _resolver = null;
                _defaultResolver = null;
            }
        }

        public bool GripBridgeActive
        {
            get { return _gripBridgeActive; }
            set
            {
                _gripBridgeActive = value;
                _resolver = null;
                _defaultResolver = null;
            }
        }

        public bool Steam
        {
            get { return _steam; }
            set
            {
                _steam = value;
                _resolver = null;
                _defaultResolver = null;
            }
        }

        public bool IsMac
        {
            get { return _platform == GHKeyBindingPlatform.MacOS || _platform == GHKeyBindingPlatform.iOS; }
        }

        /* A copy of the engine layer */
        public GHEngineBindings EngineBindings
        {
            get { return _state.Engine.Clone(); }
        }

        public IReadOnlyList<GHKeyMapEntry> FrontendEntries
        {
            get { return _state.Frontend.ToArray(); }
        }

        public GHOptionsFileBindings OptionsFile
        {
            get { return _state.OptionsFile; }
        }

        /* The built-in macros and the player's own */
        public GHMacroSet Macros
        {
            get { return _state.Macros; }
        }

        /* The display resolver of the current model */
        public GHKeyBindingResolver Resolver
        {
            get
            {
                if (_resolver == null)
                    _resolver = BuildResolver(_state);
                return _resolver;
            }
        }

        /* The scheme the screen shows */
        public GHMovementScheme Scheme
        {
            get { return Resolver.Scheme; }
        }

        public bool SchemeSetByOptionsFile
        {
            get { return _state.OptionsFile.HasNumberPad; }
        }

        /* "Set by your options file (number_pad:2)"; null when the options file does not set number_pad */
        public string SchemeSetByOptionsFileText
        {
            get
            {
                if (!_state.OptionsFile.HasNumberPad)
                    return null;
                return "Set by your options file (number_pad:" + _state.OptionsFile.NumberPad.ToString(CultureInfo.InvariantCulture) + ")";
            }
        }

        public bool EngineLayerChanged
        {
            get { return _engineRewrite || !_state.Engine.ContentEquals(_saved.Engine); }
        }

        public bool FrontendLayerChanged
        {
            get { return _frontendRewrite || FrontendText(_state.Frontend) != FrontendText(_saved.Frontend); }
        }

        public bool MacrosChanged
        {
            get { return _macrosRewrite || !_state.Macros.ContentEquals(_saved.Macros); }
        }

        public bool DefaultViKeysChanged
        {
            get { return _state.ViKeys != _saved.ViKeys; }
        }

        /* Whether anything is to be written when the screen is left */
        public bool NeedsSave
        {
            get { return LayersNeedSave || ActiveTemplateChanged; }
        }

        /* Whether a binding file or the Default Vi-Keys setting is to be written */
        public bool LayersNeedSave
        {
            get { return EngineLayerChanged || FrontendLayerChanged || MacrosChanged || DefaultViKeysChanged; }
        }

        /* The active template: a custom template's id, a system template's (system:...), or null for none */
        public string ActiveTemplateId
        {
            get { return _state.ActiveTemplateId; }
        }

        /* The active template id to start the screen with. When the screen has no bindings and none, GnollHack default or
           Vi-keys is stored, it is GnollHack default or Vi-keys by the Movement keys; a stored one of the two is kept when
           the options file sets number_pad. Else it is the stored one, or null. */
        public static string ResolveStoredActiveTemplateId(string storedId, bool viKeys, GHEngineBindings engine,
            IEnumerable<GHKeyMapEntry> frontend, GHOptionsFileBindings optionsFile = null)
        {
            string stored = string.IsNullOrEmpty(storedId) ? null : storedId;
            if (stored != null)
            {
                bool followsMovementKeys = stored == GHKeyBindingTemplates.GnollHackDefaultActiveId
                    || stored == GHKeyBindingTemplates.ViKeysActiveId;
                if (!followsMovementKeys || (optionsFile != null && optionsFile.HasNumberPad))
                    return stored;
            }
            if (engine != null && !engine.IsEmpty)
                return stored;
            if (frontend != null)
            {
                foreach (GHKeyMapEntry e in frontend)
                {
                    if (e != null)
                        return stored;
                }
            }
            return viKeys ? GHKeyBindingTemplates.ViKeysActiveId : GHKeyBindingTemplates.GnollHackDefaultActiveId;
        }

        /* Whether the active template differs from the saved one */
        public bool ActiveTemplateChanged
        {
            get { return !string.Equals(_state.ActiveTemplateId, _saved.ActiveTemplateId, StringComparison.Ordinal); }
        }

        /* Whether the Movement keys, the engine layer, the frontend layer or the macros differ from those the screen opened
           with; the active template is not compared */
        public bool ChangedSinceOpened
        {
            get { return !SameLayers(_state, _opened) || !_state.Macros.ContentEquals(_opened.Macros); }
        }

        /* Puts back the bindings, the macros and the active template the screen opened with, and clears the undo and redo
           steps. Not an undo step; NeedsSave then says whether the files differ from what was last written. */
        public void RestoreOpened()
        {
            _state = _opened.Clone();
            _resolver = null;
            _undo.Clear();
            _redo.Clear();
        }

        /* Whether the engine layer differs from what the running game loaded: those changes take effect at the next
           game start or load */
        public bool HasPendingChanges
        {
            get { return _isRunningGame && !_state.Engine.ContentEquals(_runningEngine); }
        }

        public string FormatKeyBindingsText(string newline)
        {
            return GHKeyBindingFile.FormatKeyBindingsText(_state.Engine, newline);
        }

        public string FormatKeymapText(string newline)
        {
            return GHKeyBindingFile.FormatKeymapText(_state.Frontend, newline);
        }

        /* Called after the page has written the files */
        public void MarkSaved()
        {
            MarkEngineSaved();
            MarkFrontendSaved();
            MarkMacrosSaved();
            _saved = _state.Clone();
        }

        /* Called as soon as keybindings.gnh is written: EngineLayerChanged becomes false, and the other layers keep
           their own state, so a later failed write leaves NeedsSave true for them alone */
        public void MarkEngineSaved()
        {
            _saved.Engine = _state.Engine.Clone();
            _engineRewrite = false;
        }

        /* Called as soon as keymap.gnh is written: FrontendLayerChanged becomes false */
        public void MarkFrontendSaved()
        {
            _saved.Frontend = new List<GHKeyMapEntry>(_state.Frontend);
            _frontendRewrite = false;
        }

        /* Called as soon as macros.gnh is written: MacrosChanged becomes false */
        public void MarkMacrosSaved()
        {
            _saved.Macros = _state.Macros;
            _macrosRewrite = false;
        }

        public bool CanUndo
        {
            get { return _undo.Count > 0; }
        }

        public bool CanRedo
        {
            get { return _redo.Count > 0; }
        }

        public bool Undo()
        {
            if (_undo.Count == 0)
                return false;
            _redo.Add(_state);
            _state = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _resolver = null;
            return true;
        }

        public bool Redo()
        {
            if (_redo.Count == 0)
                return false;
            _undo.Add(_state);
            _state = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _resolver = null;
            return true;
        }

        /* ---------- Operations ---------- */

        /* Gives a key an action in a context. A used key's action is replaced; a special key that loses its classic key
           is moved to the first free key by the relocation rule. */
        public GHKeyBindingEditResult Assign(GHKeyIdentity id, GHKeyContextKind context, GHKeyTarget target)
        {
            if (target.Kind == GHKeyTargetKind.Nothing)
                return Clear(id, context);
            if (target.Kind == GHKeyTargetKind.Key)
                return SetKeyCode(id, target.Byte);

            GHKeyBindingResolver r = Resolver;
            string reason = CheckKey(r, id, ContextsOf(target, context)) ?? CheckTarget(target, context);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            GHKeyBindingDisplay before = r.Resolve(id, context);
            if (before.Action == target && before.Source != GHKeyBindingSource.Positional)
                return GHKeyBindingEditResult.NoChange();

            State next = _state.Clone();
            EditTrace trace = new EditTrace();
            reason = ApplyAction(next, id, context, target, trace);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);
            return Commit(next, trace, id, context, before, null);
        }

        /* Removes a key's action in a context: its frontend entry when it has one, else its engine binding; a key whose
           action is a built-in default behavior gets a "nothing" entry. Special keys cannot be cleared. */
        public GHKeyBindingEditResult Clear(GHKeyIdentity id, GHKeyContextKind context)
        {
            GHKeyBindingResolver r = Resolver;
            string reason = CheckKey(r, id, new GHKeyContextKind[] { context });
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            GHKeyBindingDisplay before = r.Resolve(id, context);
            State next = _state.Clone();
            GHKeyMapEntry entry = GHKeyBindingResolver.EffectiveEntry(r.FrontendMap, id, context);
            if (entry == null && before.Action.Kind == GHKeyTargetKind.Name && _catalog.IsSpecialKey(before.Action.Name))
            {
                string name = GHKeyBindingCommandText.ActionDisplayName(before.Action, IsMac);
                return GHKeyBindingEditResult.Refused(name + " always keeps one key. Give " + KeyText(id) + " another action to move "
                    + name + " to a free key.");
            }
            if (!ClearPrimitive(next, r, id, context))
                return GHKeyBindingEditResult.NoChange();
            return Commit(next, new EditTrace(), id, context, before, null);
        }

        /* Gives a key back its default action in a context: its frontend entries there are removed, and its engine
           bindings return to the defaults and the options file */
        public GHKeyBindingEditResult RestoreDefault(GHKeyIdentity id, GHKeyContextKind context)
        {
            GHKeyBindingResolver r = Resolver;
            string reason = CheckKey(r, id, new GHKeyContextKind[] { context });
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            GHKeyBindingDisplay before = r.Resolve(id, context);
            State next = _state.Clone();
            bool changed = RemoveFrontendEntries(next, e => e.Key == id && (e.AppliesAlways || e.AppliesIn(context)));
            GHKeyMapDefault def;
            if (id.NamedKey != GHNamedKey.None && GHKeyMapDefaults.TryGetDefault(id, out def) && def.Gui != GHGuiAction.None)
            {
                GHGuiAction gui = def.Gui;
                GHNamedKey named = id.NamedKey;
                changed |= RemoveFrontendEntries(next, e =>
                {
                    GHKeyMapDefault ed;
                    return e.Key.NamedKey == named && e.Target.Kind == GHKeyTargetKind.Nothing
                        && GHKeyMapDefaults.TryGetDefault(e.Key, out ed) && ed.Gui == gui;
                });
            }

            int b = id.IsClassic ? id.ClassicByte : -1;
            List<GHCatalogSpecialKey> leaving = new List<GHCatalogSpecialKey>();
            if (b > 0)
            {
                string t;
                if (context == GHKeyContextKind.Play && next.Engine.TryGetCommand(b, out t) && !next.Engine.IsInternal(b))
                {
                    next.Engine.RemoveCommand(b);
                    changed = true;
                }
                foreach (GHCatalogSpecialKey s in _catalog.SpecialKeys)
                {
                    int sb;
                    if (!s.IsNamed || s.Context != context || !next.Engine.TryGetSpecialKey(s.Name, out sb))
                        continue;
                    if ((sb == b && s.DefaultKey != b) || (s.DefaultKey == b && sb != b))
                    {
                        next.Engine.RemoveSpecialKey(s.Name);
                        changed = true;
                        if (sb == b)
                            leaving.Add(s);
                    }
                }
            }
            if (!changed)
                return GHKeyBindingEditResult.NoChange();
            GHEngineKeyTable restored = StartTable(next, true);
            GHKeyBindingEditResult result = Commit(next, new EditTrace(), id, context, before, null);
            if (result.Succeeded)
            {
                string lost = LostKeysNote(r, Resolver, restored, leaving, b);
                if (lost != null)
                {
                    result.Toast = result.Toast == null ? lost : result.Toast + " " + lost;
                    result.Notes.Add(lost);
                    result.NeedsAttention = true;
                }
            }
            return result;
        }

        /* "Pray lost F." for each action that had the key a special key returned to; with " Pray now has no key." when
           that was its last key. Null when no action lost a key. */
        private string LostKeysNote(GHKeyBindingResolver before, GHKeyBindingResolver after, GHEngineKeyTable restored,
            List<GHCatalogSpecialKey> returned, int from)
        {
            StringBuilder sb = new StringBuilder();
            foreach (GHCatalogSpecialKey s in returned)
            {
                int nb = restored.GetSpecialKey(s.Nhkf);
                if (nb <= 0 || nb == from)
                    continue;
                GHKeyIdentity key = GHKeyIdentity.FromClassicByte(nb);
                if (key.IsEmpty)
                    continue;
                GHKeyBindingDisplay was = before.Resolve(key, s.Context);
                GHKeyBindingDisplay now = after.Resolve(key, s.Context);
                if (!was.HasAction || was.Action == now.Action || was.Action == GHKeyTarget.FromName(s.Name))
                    continue;
                string name = ActionName(was.Action);
                if (sb.Length > 0)
                    sb.Append(' ');
                sb.Append(name).Append(" lost ").Append(KeyText(key)).Append('.');
                GHKeyContextKind actionContext = was.Action.Kind == GHKeyTargetKind.Name ? GHKeyCode.ContextOfName(was.Action.Name) : s.Context;
                if (!after.HasKeyboardKey(was.Action, actionContext))
                    sb.Append(' ').Append(name).Append(" now has no key.");
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        /* Exchanges the actions of two keys in a context */
        public GHKeyBindingEditResult Swap(GHKeyIdentity a, GHKeyIdentity b, GHKeyContextKind context)
        {
            GHKeyBindingResolver r = Resolver;
            GHKeyContextKind[] ctx = { context };
            string reason = CheckKey(r, a, ctx) ?? CheckKey(r, b, ctx);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);
            if (a == b)
                return GHKeyBindingEditResult.NoChange();

            GHKeyTarget actA = r.Resolve(a, context).Action;
            GHKeyTarget actB = r.Resolve(b, context).Action;
            if (actA == actB)
                return GHKeyBindingEditResult.NoChange();
            reason = CheckSwapTarget(r, a, actB, context) ?? CheckSwapTarget(r, b, actA, context)
                ?? CheckSpecialKeyStays(r, a, actA, b, actB, context) ?? CheckSpecialKeyStays(r, b, actB, a, actA, context);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            State next = _state.Clone();
            EditTrace trace = new EditTrace();
            reason = SetOrClear(next, a, context, actB, trace) ?? SetOrClear(next, b, context, actA, trace);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);
            trace.Relocations.Clear();
            return Commit(next, trace, a, context, null, KeyText(a) + " and " + KeyText(b) + " were swapped.");
        }

        private string CheckSwapTarget(GHKeyBindingResolver r, GHKeyIdentity id, GHKeyTarget target, GHKeyContextKind context)
        {
            if (target.Kind == GHKeyTargetKind.None || target.Kind == GHKeyTargetKind.Nothing)
                return null;
            return CheckKey(r, id, ContextsOf(target, context)) ?? CheckTarget(target, context);
        }

        /* A special key of the engine layer cannot leave its classic key for an empty key the engine does not read (an
           extended key or one with a built-in default): it would stay where it is, and the swap would only add it */
        private string CheckSpecialKeyStays(GHKeyBindingResolver r, GHKeyIdentity from, GHKeyTarget action, GHKeyIdentity to,
            GHKeyTarget otherAction, GHKeyContextKind context)
        {
            if (action.Kind != GHKeyTargetKind.Name || !_catalog.IsSpecialKey(action.Name))
                return null;
            if (otherAction.Kind != GHKeyTargetKind.None && otherAction.Kind != GHKeyTargetKind.Nothing)
                return null;
            if (r.Resolve(from, context).Layer != GHKeyBindingLayer.Engine)
                return null;
            if (to.IsClassic && !GHKeyBindingResolver.HasDefault(to))
                return null;
            return GHKeyBindingCommandText.SpecialKeyDisplayName(action.Name) + " stays on a key the game reads, so it can't be swapped with "
                + KeyText(to) + ".";
        }

        private string SetOrClear(State s, GHKeyIdentity id, GHKeyContextKind context, GHKeyTarget target, EditTrace trace)
        {
            if (target.Kind == GHKeyTargetKind.None || target.Kind == GHKeyTargetKind.Nothing)
            {
                ClearPrimitive(s, BuildResolver(s), id, context);
                return null;
            }
            if (target.Kind == GHKeyTargetKind.Key)
            {
                SetFrontendEntry(s, new GHKeyMapEntry(id, target));
                return null;
            }
            return ApplyAction(s, id, context, target, trace);
        }

        /* Makes GnollHack default the active template: removes the engine layer and the frontend layer, and sets the
           Movement keys to the default unless the options file sets number_pad. The options file and the player's macros
           stay. */
        public GHKeyBindingEditResult ResetAll()
        {
            return ActivateBuiltIn(GHKeyBindingTemplates.GnollHackDefault, null, null,
                "All key bindings are back to the game's defaults.");
        }

        /* Replaces the bindings with a system template's complete set (SnapshotFromBuiltIn) and makes it the active
           template, as one step. NoChange when the bindings match and it is already active; only the active template
           changes when the bindings match and another one is active. What is not changed as planned goes to Notes. */
        public GHKeyBindingEditResult ActivateBuiltIn(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options,
            GHKeyboardLayout layout)
        {
            if (template == null)
                return GHKeyBindingEditResult.Refused("No preset was chosen.");
            return ActivateBuiltIn(template, options, layout, template.DisplayName + " is active.");
        }

        private GHKeyBindingEditResult ActivateBuiltIn(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options,
            GHKeyboardLayout layout, string toast)
        {
            List<string> notes = new List<string>();
            GHKeyBindingSnapshot snapshot;
            try
            {
                snapshot = SnapshotFromBuiltIn(template, options, layout, notes);
            }
            catch (InvalidOperationException ex)
            {
                return GHKeyBindingEditResult.Refused(ex.Message);
            }
            return LoadSnapshot(snapshot, GHKeyBindingTemplates.ActiveId(template, options), notes, false, toast);
        }

        /* Changes the Default Vi-Keys setting; the screen's bindings on keys the new scheme owns are removed in the same
           step and listed in Notes */
        public GHKeyBindingEditResult SetScheme(bool viKeys)
        {
            if (_state.OptionsFile.HasNumberPad)
                return GHKeyBindingEditResult.Refused(SchemeSetByOptionsFileText + ".");
            if (_state.ViKeys == viKeys)
                return GHKeyBindingEditResult.NoChange();
            State next = _state.Clone();
            next.ViKeys = viKeys;
            List<GHKeyIdentity> removed = DropOwnedBindings(next, GHKeyBindingResolver.GuiScheme(viKeys));
            string note = RemovedNote(removed, viKeys);
            GHKeyBindingEditResult result = Commit(next, new EditTrace(), default(GHKeyIdentity), GHKeyContextKind.Play, null, note);
            if (result.Succeeded && note != null)
            {
                result.Notes.Add(note);
                result.NeedsAttention = true;
            }
            return result;
        }

        /* Makes a key send one engine byte in every context (a key: entry) */
        public GHKeyBindingEditResult SetKeyCode(GHKeyIdentity id, int code)
        {
            if (code < 1 || code > 255)
                return GHKeyBindingEditResult.Refused("Choose a key code from 1 to 255.");
            GHKeyBindingResolver r = Resolver;
            string reason = CheckKey(r, id, PromptContexts);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);
            GHKeyBindingDisplay before = r.Resolve(id, GHKeyContextKind.Play);
            GHKeyTarget target = GHKeyTarget.FromKey(code);
            if (before.Action == target && before.Layer == GHKeyBindingLayer.Frontend)
                return GHKeyBindingEditResult.NoChange();

            State next = _state.Clone();
            EditTrace trace = new EditTrace();
            reason = ApplyFrontend(next, id, GHKeyContextKind.Play, target, trace);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);
            return Commit(next, trace, id, GHKeyContextKind.Play, before, null);
        }

        /* Applies a planned template on top of the bindings as one step; a plan that resets all makes GnollHack
           default the active template, any other keeps the active template */
        public GHKeyBindingEditResult ApplyTemplate(GHTemplatePlan plan)
        {
            if (plan == null)
                return GHKeyBindingEditResult.Refused("No preset was chosen.");
            State next = _state.Clone();
            List<string> notes = new List<string>();
            ApplyPlanTo(next, plan, notes);
            if (plan.ResetAll)
                next.ActiveTemplateId = GHKeyBindingTemplates.GnollHackDefaultActiveId;

            GHKeyBindingEditResult result = Commit(next, new EditTrace(), default(GHKeyIdentity), GHKeyContextKind.Play, null,
                plan.Template.DisplayName + " was applied.");
            if (result.Succeeded && notes.Count > 0)
            {
                result.Notes.AddRange(notes);
                result.NeedsAttention = true;
            }
            return result;
        }

        /* Edits a state as a planned template does; what is not changed as planned is added to notes */
        private void ApplyPlanTo(State next, GHTemplatePlan plan, List<string> notes)
        {
            if (plan.ResetAll)
            {
                next.Engine.Clear();
                next.Frontend.Clear();
            }
            if (plan.SetViKeys.HasValue && next.ViKeys != plan.SetViKeys.Value)
            {
                if (next.OptionsFile.HasNumberPad)
                {
                    notes.Add(SchemeSetByOptionsFileText + ": the Movement keys are not changed.");
                }
                else
                {
                    next.ViKeys = plan.SetViKeys.Value;
                    string note = RemovedNote(DropOwnedBindings(next, GHKeyBindingResolver.GuiScheme(next.ViKeys)), next.ViKeys);
                    if (note != null)
                        notes.Add(note);
                }
            }
            if (plan.RemoveMovementEntries)
                RemoveFrontendEntries(next, e => e.Target.Kind == GHKeyTargetKind.Move);
            List<GHKeyMapEntry> list = new List<GHKeyMapEntry>(next.Frontend);
            list.AddRange(plan.Entries);
            next.Frontend = new List<GHKeyMapEntry>(GHKeyMapResolver.Create(list).Entries);
        }

        /* ---------- Macros ---------- */

        /* Adds a macro of the player's own, or replaces the one with its id; keys that name it then run the new steps.
           Refused with the message to show when GHMacro.Validate refuses it, another macro has its name, or there are
           GHMacro.MaxUserMacros already. */
        public GHKeyBindingEditResult SaveMacro(GHMacro macro)
        {
            if (macro == null)
                return GHKeyBindingEditResult.Refused("No macro was chosen.");
            if (macro.IsBuiltIn)
                return GHKeyBindingEditResult.Refused("Built-in macros can't be changed.");
            if (!GHMacro.IsValidUserId(macro.Id))
                return GHKeyBindingEditResult.Refused("The macro has no valid id.");
            string reason = macro.Validate(_catalog);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            GHMacro cleaned = new GHMacro(macro.Id, GHKeyBindingUserTemplateFile.CleanName(macro.Name), macro.Steps);
            foreach (GHMacro other in _state.Macros.All)
            {
                if (other.Id != cleaned.Id && GHKeyBindingUserTemplateFile.NamesEqual(other.Name, cleaned.Name))
                    return GHKeyBindingEditResult.Refused("A macro named \"" + other.Name + "\" already exists.");
            }
            GHMacro existing = _state.Macros.Find(cleaned.Id);
            if (existing == null && _state.Macros.UserMacros.Count >= GHMacro.MaxUserMacros)
                return GHKeyBindingEditResult.Refused(MacroLimitText);
            if (existing != null && string.Equals(existing.ToLine(), cleaned.ToLine(), StringComparison.Ordinal))
                return GHKeyBindingEditResult.NoChange();

            State next = _state.Clone();
            next.Macros = next.Macros.With(cleaned);
            return Commit(next, new EditTrace(), default(GHKeyIdentity), GHKeyContextKind.Play, null, null);
        }

        /* Deletes a macro of the player's own together with its keys, as one step */
        public GHKeyBindingEditResult DeleteMacro(string id)
        {
            GHMacro macro = _state.Macros.Find(id);
            if (macro == null)
                return GHKeyBindingEditResult.Refused(MacroGoneText);
            if (macro.IsBuiltIn)
                return GHKeyBindingEditResult.Refused("Built-in macros can't be deleted.");

            GHKeyTarget target = macro.Target;
            List<string> keys = new List<string>();
            foreach (GHKeyMapEntry e in _state.Frontend)
            {
                if (e.Target == target)
                    keys.Add(KeyText(e.Key));
            }
            State next = _state.Clone();
            next.Macros = next.Macros.Without(id);
            RemoveFrontendEntries(next, e => e.Target == target);
            string toast = macro.Name + " was deleted.";
            if (keys.Count > 0)
                toast += " " + JoinAnd(keys) + (keys.Count == 1 ? " no longer runs it." : " no longer run it.");
            GHKeyBindingEditResult result = Commit(next, new EditTrace(), default(GHKeyIdentity), GHKeyContextKind.Play, null, toast);
            if (result.Succeeded && keys.Count > 0)
                result.NeedsAttention = true;
            return result;
        }

        private static string MacroLimitText
        {
            get
            {
                return "You can have at most " + GHMacro.MaxUserMacros.ToString(CultureInfo.InvariantCulture)
                    + " macros of your own.";
            }
        }

        /* Brings the macros of a snapshot into a state whose frontend layer is the snapshot's. Only the steps decide
           whether two macros are the same:
           - One whose id the player has: the player's stays, unless the steps differ and replaceDiffering is true.
           - Another with the steps of one of the player's own: its keys run the player's, and it is not added.
           - Any other is added, with a numbered name and a note when its name is taken; those over GHMacro.MaxUserMacros
             are left out, with a note. */
        private void MergeMacros(State s, GHKeyBindingSnapshot snapshot, bool replaceDiffering, List<string> notes)
        {
            GHMacroSet own = _state.Macros;
            HashSet<string> snapshotIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (GHMacro macro in snapshot.Macros)
                snapshotIds.Add(macro.Id);

            List<GHMacro> added = new List<GHMacro>();
            foreach (GHMacro macro in snapshot.Macros)
            {
                GHMacro mine = own.Find(macro.Id);
                if (mine != null)
                {
                    if (replaceDiffering && !mine.SameSteps(macro))
                        s.Macros = s.Macros.With(s.Macros.WithFreeName(macro));
                    continue;
                }
                mine = OwnMacroWithSteps(macro, snapshot, snapshotIds);
                if (mine != null)
                    RetargetFrontend(s, macro.Target, mine.Target);
                else
                    added.Add(macro);
            }

            List<string> leftOut = new List<string>();
            foreach (GHMacro macro in added)
            {
                if (s.Macros.UserMacros.Count >= GHMacro.MaxUserMacros)
                {
                    leftOut.Add(macro.Name);
                    continue;
                }
                GHMacro named = s.Macros.WithFreeName(macro);
                s.Macros = s.Macros.With(named);
                if (!GHKeyBindingUserTemplateFile.NamesEqual(named.Name, macro.Name))
                    notes.Add("The macro " + macro.Name + " was added as " + named.Name + ", because the name was taken.");
            }
            if (leftOut.Count == 1)
                notes.Add("The macro " + leftOut[0] + " was left out. " + MacroLimitText);
            else if (leftOut.Count > 1)
                notes.Add(leftOut.Count.ToString(CultureInfo.InvariantCulture) + " macros were left out. " + MacroLimitText);
        }

        /* The player's own macro with the steps of a snapshot's macro, null for none: one that a key of the snapshot's macro
           runs now, else one with its name, else the first by name. One whose id the snapshot has too is not taken, as
           its steps may be replaced. */
        private GHMacro OwnMacroWithSteps(GHMacro macro, GHKeyBindingSnapshot snapshot, HashSet<string> snapshotIds)
        {
            GHMacro found = null;
            bool foundHasName = false;
            foreach (GHMacro mine in _state.Macros.UserMacros)
            {
                if (snapshotIds.Contains(mine.Id) || !mine.SameSteps(macro))
                    continue;
                if (SharesKey(mine.Target, macro.Target, snapshot))
                    return mine;
                bool hasName = GHKeyBindingUserTemplateFile.NamesEqual(mine.Name, macro.Name);
                if (found == null || (hasName && !foundHasName))
                {
                    found = mine;
                    foundHasName = hasName;
                }
            }
            return found;
        }

        /* Whether a key runs one target now and the other in the snapshot */
        private bool SharesKey(GHKeyTarget current, GHKeyTarget inSnapshot, GHKeyBindingSnapshot snapshot)
        {
            foreach (GHKeyMapEntry e in _state.Frontend)
            {
                if (e.Target != current)
                    continue;
                foreach (GHKeyMapEntry other in snapshot.Frontend)
                {
                    if (other.Target == inSnapshot && other.Key == e.Key)
                        return true;
                }
            }
            return false;
        }

        private static void RetargetFrontend(State s, GHKeyTarget from, GHKeyTarget to)
        {
            int i;
            for (i = 0; i < s.Frontend.Count; i++)
            {
                if (s.Frontend[i].Target == from)
                    s.Frontend[i] = new GHKeyMapEntry(s.Frontend[i].Key, to);
            }
        }

        /* The snapshot's macros that the player has with other steps, by name: loading the snapshot either replaces the
           player's or keeps them */
        public List<GHMacro> DifferingMacros(GHKeyBindingSnapshot snapshot)
        {
            List<GHMacro> differing = new List<GHMacro>();
            if (snapshot == null)
                return differing;
            foreach (GHMacro macro in snapshot.Macros)
            {
                GHMacro mine = _state.Macros.Find(macro.Id);
                if (mine != null && !mine.SameSteps(macro))
                    differing.Add(macro);
            }
            return differing;
        }

        /* Whether saving the current bindings over the snapshot would change it: it does not match, or a macro of its keys
           has another name */
        public bool UpdateWouldChange(GHKeyBindingSnapshot snapshot)
        {
            return !Matches(snapshot)
                || !new GHMacroSet(CurrentSnapshot().Macros).ContentEquals(new GHMacroSet(snapshot.Macros));
        }

        /* ---------- Custom templates ---------- */

        /* The current bindings as a custom template holds them */
        public GHKeyBindingSnapshot CurrentSnapshot()
        {
            return new GHKeyBindingSnapshot(_state.ViKeys, _state.Engine, _state.Frontend, _state.Macros.UserMacros);
        }

        /* Whether loading the snapshot with its versions of the macros would leave the bindings, the Movement keys and the
           steps of the macros as they are; the names of macros are not compared */
        public bool Matches(GHKeyBindingSnapshot snapshot)
        {
            if (snapshot == null)
                return false;
            State next = BuildLoadedState(snapshot, _state.ActiveTemplateId, true, new List<string>());
            string refusal;
            if (!Normalize(next, out refusal))
                return false;
            return SameLayers(next, _state) && next.Macros.SameIdsAndSteps(_state.Macros);
        }

        /* Replaces the engine and frontend layers with a snapshot's, brings in its macros (MergeMacros), takes its Movement
           keys unless the options file sets them, and makes templateId the active template, as one step.
           replaceDifferingMacros takes the snapshot's version of the macros DifferingMacros gives; else the player's stay.
           The step's notes and extraNotes go to Notes, an extra note the same as one of the step's only once;
           NeedsAttention is true when there is one. */
        public GHKeyBindingEditResult LoadSnapshot(GHKeyBindingSnapshot snapshot, string templateId,
            IEnumerable<string> extraNotes, bool replaceDifferingMacros = false)
        {
            return LoadSnapshot(snapshot, templateId, extraNotes, replaceDifferingMacros, null);
        }

        /* LoadSnapshot with the toast of a changed step */
        private GHKeyBindingEditResult LoadSnapshot(GHKeyBindingSnapshot snapshot, string templateId,
            IEnumerable<string> extraNotes, bool replaceDifferingMacros, string toast)
        {
            if (snapshot == null)
                return GHKeyBindingEditResult.Refused("No preset was chosen.");
            List<string> notes = new List<string>();
            State next = BuildLoadedState(snapshot, string.IsNullOrEmpty(templateId) ? null : templateId, replaceDifferingMacros,
                notes);
            string refusal;
            if (!Normalize(next, out refusal))
                return GHKeyBindingEditResult.Refused(refusal);
            if (SameLayers(next, _state) && next.Macros.ContentEquals(_state.Macros)
                && string.Equals(next.ActiveTemplateId, _state.ActiveTemplateId, StringComparison.Ordinal))
                return GHKeyBindingEditResult.NoChange();

            GHKeyBindingEditResult result = Commit(next, new EditTrace(), default(GHKeyIdentity), GHKeyContextKind.Play,
                null, toast);
            if (result.Succeeded)
            {
                result.Notes.AddRange(notes);
                if (extraNotes != null)
                {
                    foreach (string note in extraNotes)
                    {
                        if (!string.IsNullOrEmpty(note) && !notes.Contains(note))
                            result.Notes.Add(note);
                    }
                }
                result.NeedsAttention = result.Notes.Count > 0;
            }
            return result;
        }

        /* Makes a template that no longer exists inactive in the current state, in the opening state and in every undo
           and redo step that names it. Not an undo step; the saved state keeps it, so NeedsSave is true until the next
           save. */
        public void ForgetTemplate(string id)
        {
            if (string.IsNullOrEmpty(id))
                return;
            ForgetTemplateIn(_state, id);
            ForgetTemplateIn(_opened, id);
            foreach (State s in _undo)
                ForgetTemplateIn(s, id);
            foreach (State s in _redo)
                ForgetTemplateIn(s, id);
        }

        private static void ForgetTemplateIn(State s, string id)
        {
            if (string.Equals(s.ActiveTemplateId, id, StringComparison.Ordinal))
                s.ActiveTemplateId = null;
        }

        /* A system template applied to empty layers with the current options file and the game's default Movement
           keys, as a snapshot, so that it does not depend on the current bindings; what is not changed as planned is
           added to notes. The editor's state does not change. Throws InvalidOperationException when the result cannot
           be normalized. */
        public GHKeyBindingSnapshot SnapshotFromBuiltIn(GHKeyBindingTemplate template,
            GHKeyBindingTemplateOptions options, GHKeyboardLayout layout, List<string> notes)
        {
            if (template == null)
                throw new ArgumentNullException(nameof(template));
            State baseState = _state.Clone();
            baseState.Engine.Clear();
            baseState.Frontend.Clear();
            baseState.ViKeys = false;
            GHTemplatePlan plan = GHKeyBindingTemplates.Plan(template, options, layout, BuildResolver(baseState));
            ApplyPlanTo(baseState, plan, notes ?? new List<string>());
            string refusal;
            if (!Normalize(baseState, out refusal))
                throw new InvalidOperationException(refusal);
            return new GHKeyBindingSnapshot(baseState.ViKeys, baseState.Engine, baseState.Frontend);
        }

        /* The current state with a snapshot loaded, not yet normalized; see MergeMacros for the macros. Unless the options file sets
           number_pad, the snapshot's Movement keys are taken and the bindings on keys their scheme owns are removed. */
        private State BuildLoadedState(GHKeyBindingSnapshot snapshot, string templateId, bool replaceDifferingMacros,
            List<string> notes)
        {
            State next = _state.Clone();
            next.Engine = snapshot.Engine.Clone();
            next.Frontend = new List<GHKeyMapEntry>(GHKeyMapResolver.Create(snapshot.Frontend).Entries);
            MergeMacros(next, snapshot, replaceDifferingMacros, notes);
            if (next.OptionsFile.HasNumberPad)
            {
                if (snapshot.ViKeys != next.ViKeys)
                    notes.Add(SchemeSetByOptionsFileText + ": the Movement keys are not changed.");
            }
            else
            {
                next.ViKeys = snapshot.ViKeys;
                List<GHKeyIdentity> removed = DropOwnedBindings(next, GHKeyBindingResolver.GuiScheme(next.ViKeys));
                string note = RemovedNote(removed, next.ViKeys);
                if (note != null)
                    notes.Add(note);
            }
            string unsafeNote = UnsafeSpecialKeysNote(DropUnsafeSpecialKeys(next));
            if (unsafeNote != null)
                notes.Add(unsafeNote);
            next.ActiveTemplateId = templateId;
            return next;
        }

        /* Whether two states have the same Movement keys, engine layer and frontend layer */
        private static bool SameLayers(State a, State b)
        {
            return a.ViKeys == b.ViKeys && a.Engine.ContentEquals(b.Engine)
                && FrontendText(a.Frontend) == FrontendText(b.Frontend);
        }

        /* ---------- Edit primitives ---------- */

        /* Sets a command or special key on a classic key in the engine layer when no frontend movement or key: entry
           sits on the key, else a frontend entry; a macro always gets a frontend entry. Specials displaced from the key
           are relocated; reqmenu follows a prefix that leaves the key they shared. */
        private string ApplyAction(State s, GHKeyIdentity id, GHKeyContextKind context, GHKeyTarget target, EditTrace trace)
        {
            if (target.Kind == GHKeyTargetKind.Name && GHMacro.IsMacroName(target.Name))
                return ApplyFrontend(s, id, context, target, trace);
            int b = id.IsClassic ? id.ClassicByte : -1;
            GHEngineKeyTable start = StartTable(s, true);
            if (target.Kind == GHKeyTargetKind.Name && context == GHKeyContextKind.Play && IsCommandBehindSpecialKey(target.Name, start))
                return CheckCommandBehindSpecialKey(target.Name, start) ?? ApplyFrontend(s, id, context, target, trace);
            GHCatalogSpecialKey targetSpecial = target.Kind == GHKeyTargetKind.Name ? _catalog.GetSpecialKey(target.Name) : null;
            bool targetIsReqMenu = targetSpecial != null && targetSpecial.Nhkf == GHKeyBindingCatalog.NhkfReqMenu;
            bool isUnsafe = targetSpecial != null && IsUnsafeSpecialKey(targetSpecial, id);
            if (isUnsafe && context != GHKeyContextKind.Location)
                return targetIsReqMenu && !start.IsPrefixByte(b) ? ReqMenuNeedsPrefixText : UnsafeSpecialKeyText(targetSpecial, id);
            if (target.Kind != GHKeyTargetKind.Name || b <= 0 || HasBlockingEntry(s, id) || GHKeyBindingResolver.HasDefault(id)
                || IsLockedIn(b, context, start.Scheme) || (context == GHKeyContextKind.Play && start.IsClickOrTravelByte(b))
                || isUnsafe)
                return ApplyFrontend(s, id, context, target, trace);

            if (targetIsReqMenu && context == GHKeyContextKind.Play && !start.IsPrefixByte(b))
                return ReqMenuNeedsPrefixText;

            List<GHCatalogSpecialKey> displaced = new List<GHCatalogSpecialKey>();
            foreach (GHCatalogSpecialKey sp in start.AllSpecialKeysOn(b, context))
            {
                if (sp.Name == target.Name)
                    continue;
                if (context != GHKeyContextKind.Play || IsDisplacedInPlay(sp, targetSpecial, start))
                    displaced.Add(sp);
            }

            int oldTargetByte = targetSpecial != null ? start.GetSpecialKey(targetSpecial.Nhkf) : 0;
            RemoveFrontendEntries(s, e => e.Key == id && (e.AppliesAlways || (e.Target.Kind == GHKeyTargetKind.Name && e.AppliesIn(context))));
            if (targetSpecial != null)
                s.Engine.SetSpecialKey(target.Name, b);
            else
                s.Engine.SetCommand(b, target.Name, false);

            if (displaced.Count > 0)
            {
                GHKeyBindingResolver after = BuildResolver(s);
                GHKeyIdentity to = FindRelocation(after, id, context, true);
                if (to.IsEmpty)
                    return "No free key is left for " + GHKeyBindingCommandText.SpecialKeyDisplayName(displaced[0].Name) + ".";
                foreach (GHCatalogSpecialKey sp in displaced)
                {
                    s.Engine.SetSpecialKey(sp.Name, to.ClassicByte);
                    trace.Relocations.Add(new GHKeyBindingRelocation(GHKeyTarget.FromName(sp.Name), context, id, to));
                }
            }

            if (context == GHKeyContextKind.Play && targetSpecial != null && !targetIsReqMenu && GHKeyBindingCatalog.IsPrefix(targetSpecial.Nhkf)
                && oldTargetByte > 0 && oldTargetByte != b && start.IsReqMenuEffective()
                && start.GetSpecialKey(GHKeyBindingCatalog.NhkfReqMenu) == oldTargetByte && !StartTable(s, true).IsReqMenuEffective())
            {
                s.Engine.SetSpecialKey(ReqMenuName, b);
                trace.Relocations.Add(new GHKeyBindingRelocation(GHKeyTarget.FromName(ReqMenuName), context,
                    GHKeyIdentity.FromClassicByte(oldTargetByte), id));
            }
            return null;
        }

        /* Whether a special key on the byte of an edit while playing has to leave it. The keys of ch2spkeys() are
           taken in table order, the first one only: an active one is in the way of anything, and an inactive one is in
           the way of a later key of that range. reqmenu stays with a prefix and leaves with anything else; a new
           reqmenu leaves the prefix alone. Any other key leaves when rhack() or parse() acts on it. */
        private static bool IsDisplacedInPlay(GHCatalogSpecialKey sp, GHCatalogSpecialKey target, GHEngineKeyTable start)
        {
            int[] spkeys = start.GetSpecialKeys();
            bool effective = GHKeyBindingCatalog.IsEffectiveInPlay(sp.Nhkf, spkeys, start.Scheme);
            bool spInChain = sp.Nhkf >= GHKeyBindingCatalog.NhkfRun && sp.Nhkf <= GHKeyBindingCatalog.NhkfClickPole;
            if (target != null && target.Nhkf == GHKeyBindingCatalog.NhkfReqMenu)
                return !spInChain && effective;
            if (sp.Nhkf == GHKeyBindingCatalog.NhkfReqMenu)
                return effective && (target == null || !GHKeyBindingCatalog.IsPrefix(target.Nhkf));
            if (spInChain && target != null && target.Nhkf >= GHKeyBindingCatalog.NhkfRun && target.Nhkf <= GHKeyBindingCatalog.NhkfClickPole
                && sp.Nhkf < target.Nhkf)
                return true;
            return effective;
        }

        /* A name that is both a command and a special key of play that rhack() never acts on (redraw): BINDINGS binds
           the special key, so only a frontend entry, which sends the special key's byte, can reach the command */
        private bool IsCommandBehindSpecialKey(string name, GHEngineKeyTable table)
        {
            GHCatalogSpecialKey sp = _catalog.GetSpecialKey(name);
            return sp != null && sp.Context == GHKeyContextKind.Play && _catalog.IsCommand(name)
                && !GHKeyBindingCatalog.IsEffectiveInPlay(sp.Nhkf, table.GetSpecialKeys(), table.Scheme);
        }

        /* Null when the special key's byte runs the command while playing, so that a frontend entry reaches it */
        private string CheckCommandBehindSpecialKey(string name, GHEngineKeyTable table)
        {
            int rb = table.GetSpecialKey(name);
            if (rb > 0 && string.Equals(table.GetCommand(rb), name, StringComparison.Ordinal)
                && table.Scheme.IsUsableInPlay(rb, table.PlaySpecialKeyBytes()))
                return null;
            string keyText = rb > 0 ? GHKeyBindingCommandText.ClassicKeyDisplayText(rb, IsMac) : "its own key";
            return GHKeyBindingCommandText.DisplayName(name) + " can be given another key only while " + keyText + " runs it.";
        }

        /* A frontend entry; a special key whose classic key the entry hides and that has no other key in that context
           gets a frontend entry on the first free relocation key */
        private string ApplyFrontend(State s, GHKeyIdentity id, GHKeyContextKind context, GHKeyTarget target, EditTrace trace)
        {
            GHKeyBindingResolver r = BuildResolver(s);
            GHKeyMapEntry entry = new GHKeyMapEntry(id, target);
            List<KeyValuePair<GHKeyContextKind, GHKeyTarget>> hidden = new List<KeyValuePair<GHKeyContextKind, GHKeyTarget>>();
            foreach (GHKeyContextKind c in PromptContexts)
            {
                if (!entry.AppliesIn(c))
                    continue;
                GHKeyBindingDisplay d = r.Resolve(id, c);
                if (d.Layer == GHKeyBindingLayer.Engine && d.Action.Kind == GHKeyTargetKind.Name && _catalog.IsSpecialKey(d.Action.Name)
                    && d.Action != target)
                    hidden.Add(new KeyValuePair<GHKeyContextKind, GHKeyTarget>(c, d.Action));
            }

            SetFrontendEntry(s, entry);

            foreach (KeyValuePair<GHKeyContextKind, GHKeyTarget> h in hidden)
            {
                GHKeyBindingResolver after = BuildResolver(s);
                if (after.HasKeyboardKey(h.Value, h.Key))
                    continue;
                GHKeyIdentity to = FindRelocation(after, id, h.Key, false);
                if (to.IsEmpty)
                    return "No free key is left for " + GHKeyBindingCommandText.ActionDisplayName(h.Value, IsMac) + ".";
                SetFrontendEntry(s, new GHKeyMapEntry(to, h.Value));
                trace.Relocations.Add(new GHKeyBindingRelocation(h.Value, h.Key, id, to));
            }
            return null;
        }

        private bool ClearPrimitive(State s, GHKeyBindingResolver r, GHKeyIdentity id, GHKeyContextKind context)
        {
            GHKeyMapEntry entry = GHKeyBindingResolver.EffectiveEntry(r.FrontendMap, id, context);
            if (entry != null)
                return RemoveFrontendEntries(s, e => e.Key == id && e.Target == entry.Target);

            GHKeyBindingDisplay before = r.Resolve(id, context);
            if (!before.HasAction)
                return false;
            int b = id.IsClassic ? id.ClassicByte : -1;
            if (b > 0 && !GHKeyBindingResolver.HasDefault(id))
            {
                if (context != GHKeyContextKind.Play || before.Action.Kind != GHKeyTargetKind.Name || _catalog.IsSpecialKey(before.Action.Name))
                    return false;
                s.Engine.SetCommand(b, GHKeyCode.NothingTargetName, false);
                return true;
            }
            foreach (GHKeyIdentity v in SameDefaultVariants(r, id))
                SetFrontendEntry(s, new GHKeyMapEntry(v, GHKeyTarget.NothingTarget));
            return true;
        }

        /* A named key whose built-in default is an interface action has that one default on all its modifier
           variants (F10 with any modifier opens the game menu); clearing or restoring it covers every variant that
           has the same default, no frontend entry of its own and is usable here. Any other key is just itself. */
        private List<GHKeyIdentity> SameDefaultVariants(GHKeyBindingResolver r, GHKeyIdentity id)
        {
            List<GHKeyIdentity> result = new List<GHKeyIdentity>();
            result.Add(id);
            GHKeyMapDefault def;
            if (id.NamedKey == GHNamedKey.None || !GHKeyMapDefaults.TryGetDefault(id, out def) || def.Gui == GHGuiAction.None)
                return result;
            int m;
            for (m = 0; m < 8; m++)
            {
                GHKeyIdentity v = GHKeyIdentity.FromNamed(id.NamedKey, (GHKeyModifiers)m, GHPhysicalKey.None);
                GHKeyMapDefault vd;
                if (v == id || !GHKeyMapDefaults.TryGetDefault(v, out vd) || vd.Gui != def.Gui)
                    continue;
                GHKeyBindingDisplay d = r.Resolve(v, GHKeyContextKind.Play);
                if (d.IsLocked || d.Layer == GHKeyBindingLayer.Frontend)
                    continue;
                result.Add(v);
            }
            return result;
        }

        /* The first free key by the relocation rule for an action displaced from a key; classic keys only when the
           action is a special key of the engine layer */
        private GHKeyIdentity FindRelocation(GHKeyBindingResolver r, GHKeyIdentity from, GHKeyContextKind context, bool classicOnly)
        {
            List<GHKeyIdentity> candidates = GHKeyBindingTemplates.RelocationCandidates(from);
            if (classicOnly)
                candidates.AddRange(GHKeyBindingTemplates.ClassicFallbackCandidates());
            foreach (GHKeyIdentity c in candidates)
            {
                if (c == from || (classicOnly && !c.IsClassic))
                    continue;
                if (GHKeyBindingTemplates.IsFree(r, c, context))
                    return c;
            }
            return default(GHKeyIdentity);
        }

        /* A movement or key: entry on the key keeps its engine binding hidden, so a new name goes to the frontend too */
        private static bool HasBlockingEntry(State s, GHKeyIdentity id)
        {
            foreach (GHKeyMapEntry e in s.Frontend)
            {
                if (e.Key == id && (e.Target.Kind == GHKeyTargetKind.Move || e.Target.Kind == GHKeyTargetKind.Key))
                    return true;
            }
            return false;
        }

        private static void SetFrontendEntry(State s, GHKeyMapEntry entry)
        {
            List<GHKeyMapEntry> list = new List<GHKeyMapEntry>(s.Frontend);
            list.Add(entry);
            s.Frontend = new List<GHKeyMapEntry>(GHKeyMapResolver.Create(list).Entries);
        }

        private static bool RemoveFrontendEntries(State s, Predicate<GHKeyMapEntry> match)
        {
            int n = s.Frontend.RemoveAll(match);
            return n > 0;
        }

        /* Removes the screen's bindings on keys the scheme owns: engine commands, special keys moved onto such keys and
           frontend entries on such classic keys; returns the keys */
        private List<GHKeyIdentity> DropOwnedBindings(State s, GHMovementScheme scheme)
        {
            List<GHKeyIdentity> removed = new List<GHKeyIdentity>();
            List<int> drop = new List<int>();
            foreach (KeyValuePair<int, string> kv in s.Engine.Commands)
            {
                if (!s.Engine.IsInternal(kv.Key) && IsLockedIn(kv.Key, GHKeyContextKind.Play, scheme))
                    drop.Add(kv.Key);
            }
            foreach (int b in drop)
            {
                s.Engine.RemoveCommand(b);
                AddKey(removed, GHKeyIdentity.FromClassicByte(b));
            }

            List<string> dropSpecials = new List<string>();
            foreach (KeyValuePair<string, int> kv in s.Engine.SpecialKeys)
            {
                GHCatalogSpecialKey sp = _catalog.GetSpecialKey(kv.Key);
                if (sp != null && IsLockedIn(kv.Value, sp.Context, scheme))
                {
                    dropSpecials.Add(kv.Key);
                    AddKey(removed, GHKeyIdentity.FromClassicByte(kv.Value));
                }
            }
            foreach (string name in dropSpecials)
                s.Engine.RemoveSpecialKey(name);

            List<GHKeyMapEntry> keep = new List<GHKeyMapEntry>();
            foreach (GHKeyMapEntry e in s.Frontend)
            {
                int b = e.Key.IsClassic ? e.Key.ClassicByte : -1;
                bool owned = false;
                if (b > 0 && !GHKeyBindingResolver.HasDefault(e.Key))
                    owned = IsLockedIn(b, GHKeyContextKind.Play, scheme);
                if (owned)
                    AddKey(removed, e.Key);
                else
                    keep.Add(e);
            }
            s.Frontend = keep;
            return removed;
        }

        private static void AddKey(List<GHKeyIdentity> list, GHKeyIdentity id)
        {
            if (!id.IsEmpty && !list.Contains(id))
                list.Add(id);
        }

        private static bool IsLockedIn(int b, GHKeyContextKind context, GHMovementScheme scheme)
        {
            GHKeyBindingFlags flag;
            GHKeyTarget action;
            return GHKeyBindingResolver.IsSchemeLocked(b, context, scheme, out flag, out action);
        }

        /* Whether the special key may sit on the byte: its own default key always may; any other byte may not when
           Vi-keys or Number pad uses it, for movement or as a count digit, in the special key's context. The redraw
           keys may not sit on a direction key either, since direction and location prompts test them before movement. */
        internal static bool CanHoldSpecialKey(GHCatalogSpecialKey sp, int b)
        {
            if (sp == null || b <= 0 || b > 255)
                return false;
            if (b == sp.DefaultKey)
                return true;
            bool isRedraw = sp.Nhkf == GHKeyBindingCatalog.NhkfRedraw || sp.Nhkf == GHKeyBindingCatalog.NhkfRedraw2;
            GHMovementScheme[] schemes = { GHKeyBindingResolver.GuiScheme(true), GHKeyBindingResolver.GuiScheme(false) };
            foreach (GHMovementScheme scheme in schemes)
            {
                if (IsLockedIn(b, sp.Context, scheme))
                    return false;
                if (isRedraw && IsLockedIn(b, GHKeyContextKind.Direction, scheme))
                    return false;
            }
            return true;
        }

        /* Whether the key sends the engine a byte CanHoldSpecialKey refuses */
        private static bool IsUnsafeSpecialKey(GHCatalogSpecialKey sp, GHKeyIdentity id)
        {
            return id.IsClassic && id.ClassicByte > 0 && !GHKeyBindingResolver.HasDefault(id)
                && !CanHoldSpecialKey(sp, id.ClassicByte);
        }

        private string UnsafeSpecialKeyText(GHCatalogSpecialKey sp, GHKeyIdentity id)
        {
            return "Vi-keys or Number pad uses " + KeyText(id) + ", so " + GHKeyBindingCommandText.SpecialKeyDisplayName(sp.Name)
                + " can't go there.";
        }

        /* Removes the special keys of the engine layer on bytes CanHoldSpecialKey refuses, and the frontend entries that
           put a special key (not also a command) on such a key while playing or choosing a direction; returns the keys */
        private List<GHKeyIdentity> DropUnsafeSpecialKeys(State s)
        {
            List<GHKeyIdentity> removed = new List<GHKeyIdentity>();
            List<string> engineNames = new List<string>();
            foreach (KeyValuePair<string, int> kv in s.Engine.SpecialKeys)
            {
                GHCatalogSpecialKey sp = _catalog.GetSpecialKey(kv.Key);
                if (sp != null && !CanHoldSpecialKey(sp, kv.Value))
                {
                    engineNames.Add(kv.Key);
                    AddKey(removed, GHKeyIdentity.FromClassicByte(kv.Value));
                }
            }
            foreach (string name in engineNames)
                s.Engine.RemoveSpecialKey(name);

            List<GHKeyMapEntry> keep = new List<GHKeyMapEntry>();
            foreach (GHKeyMapEntry e in s.Frontend)
            {
                GHCatalogSpecialKey sp = e.Target.Kind == GHKeyTargetKind.Name && !_catalog.IsCommand(e.Target.Name)
                    ? _catalog.GetSpecialKey(e.Target.Name) : null;
                if (sp != null && GHKeyCode.ContextOfName(e.Target.Name) != GHKeyContextKind.Location && IsUnsafeSpecialKey(sp, e.Key))
                    AddKey(removed, e.Key);
                else
                    keep.Add(e);
            }
            s.Frontend = keep;
            return removed;
        }

        private string UnsafeSpecialKeysNote(List<GHKeyIdentity> removed)
        {
            if (removed == null || removed.Count == 0)
                return null;
            List<string> texts = new List<string>();
            foreach (GHKeyIdentity id in removed)
                texts.Add(KeyText(id));
            if (removed.Count == 1)
                return "The special key on " + texts[0] + " was removed: Vi-keys or Number pad uses that key.";
            return "Special keys on " + JoinAnd(texts) + " were removed: Vi-keys or Number pad uses those keys.";
        }

        private string RemovedNote(List<GHKeyIdentity> removed, bool viKeys)
        {
            if (removed == null || removed.Count == 0)
                return null;
            List<string> texts = new List<string>();
            foreach (GHKeyIdentity id in removed)
                texts.Add(KeyText(id));
            string count = removed.Count == 1 ? "1 binding on " : removed.Count.ToString(CultureInfo.InvariantCulture) + " bindings on ";
            return count + JoinAnd(texts) + (removed.Count == 1 ? " was" : " were") + " removed: "
                + (viKeys ? "Vi-keys" : "Number pad") + " uses " + (removed.Count == 1 ? "that key." : "those keys.");
        }

        private static string JoinAnd(List<string> items)
        {
            if (items.Count == 0)
                return "";
            if (items.Count == 1)
                return items[0];
            StringBuilder sb = new StringBuilder();
            int i;
            for (i = 0; i < items.Count; i++)
            {
                if (i > 0)
                    sb.Append(i == items.Count - 1 ? " and " : ", ");
                sb.Append(items[i]);
            }
            return sb.ToString();
        }

        /* ---------- Checks ---------- */

        private static IEnumerable<GHKeyContextKind> ContextsOf(GHKeyTarget target, GHKeyContextKind context)
        {
            switch (target.Kind)
            {
            case GHKeyTargetKind.Move:
            case GHKeyTargetKind.Gui:
            case GHKeyTargetKind.Key:
                return PromptContexts;
            default:
                return new GHKeyContextKind[] { context };
            }
        }

        /* Null when the key can be edited in every given context, else why not: reserved and unavailable keys, and a
           classic key the scheme owns while playing or that types a count, are refused. A key the scheme owns only in
           a location prompt takes frontend entries, which the game resolves before the engine sees the key. */
        private string CheckKey(GHKeyBindingResolver r, GHKeyIdentity id, IEnumerable<GHKeyContextKind> contexts)
        {
            if (id.IsEmpty)
                return "No key was chosen.";
            foreach (GHKeyContextKind c in contexts)
            {
                if (c == GHKeyContextKind.None)
                    return "Choose while playing, choosing a location or choosing a direction.";
                GHKeyBindingDisplay d = r.Resolve(id, c);
                if ((d.Flags & GHKeyBindingFlags.Reserved) != 0)
                    return "This key is reserved: " + d.ReservedOwner + ".";
                if ((d.Flags & GHKeyBindingFlags.Unavailable) != 0)
                    return "This key can't be used here: " + d.UnavailableReason + ".";
            }
            int b = id.IsClassic ? id.ClassicByte : -1;
            if (b > 0 && !GHKeyBindingResolver.HasDefault(id))
            {
                GHKeyBindingFlags flag;
                GHKeyTarget action;
                if (GHKeyBindingResolver.IsSchemeLocked(b, GHKeyContextKind.Play, r.Scheme, out flag, out action))
                {
                    if (flag == GHKeyBindingFlags.CountDigit)
                        return "In Vi-keys " + KeyText(id) + " types a count.";
                    return "The Movement keys setting uses " + KeyText(id) + ".";
                }
            }
            return null;
        }

        private string CheckTarget(GHKeyTarget target, GHKeyContextKind context)
        {
            switch (target.Kind)
            {
            case GHKeyTargetKind.Name:
                {
                    if (GHMacro.IsMacroName(target.Name))
                    {
                        if (_state.Macros.FindByTargetName(target.Name) == null)
                            return MacroGoneText;
                        return context == GHKeyContextKind.Play ? null : "Macros work only while playing.";
                    }
                    GHCatalogSpecialKey sp = _catalog.GetSpecialKey(target.Name);
                    if (sp != null)
                    {
                        if (sp.Context != context)
                            return GHKeyBindingCommandText.SpecialKeyDisplayName(sp.Name) + " works only " + ContextText(sp.Context) + ".";
                        return null;
                    }
                    GHCatalogCommand c = _catalog.GetCommand(target.Name);
                    if (c == null)
                        return "There is no action called " + target.Name + ".";
                    if (!GHKeyBindingCommandText.IsOffered(c))
                        return GHKeyBindingCommandText.DisplayName(c.Name) + " is not available.";
                    if (context != GHKeyContextKind.Play)
                        return "Commands work only while playing.";
                    return null;
                }
            case GHKeyTargetKind.Move:
            case GHKeyTargetKind.Gui:
                return null;
            default:
                return "Choose an action.";
            }
        }

        private static string ContextText(GHKeyContextKind context)
        {
            switch (context)
            {
            case GHKeyContextKind.Location: return "while choosing a location";
            case GHKeyContextKind.Direction: return "while choosing a direction";
            default: return "while playing";
            }
        }

        private static string CheckProtected(GHKeyBindingResolver before, GHKeyBindingResolver after)
        {
            GHKeyTarget hash = GHKeyTarget.FromName("#");
            if (before.HasKeyboardKey(hash, GHKeyContextKind.Play) && !after.HasKeyboardKey(hash, GHKeyContextKind.Play))
                return "The extended command prompt (#) must keep at least one key.";
            GHKeyTarget menu = GHKeyTarget.FromGui(GHGuiAction.GameMenu);
            if (before.HasKeyboardKey(menu, GHKeyContextKind.Play) && !after.HasKeyboardKey(menu, GHKeyContextKind.Play))
                return "Game Menu must keep at least one key: it leads back to this screen.";
            return null;
        }

        /* ---------- Commit and normalization ---------- */

        private GHKeyBindingEditResult Commit(State next, EditTrace trace, GHKeyIdentity id, GHKeyContextKind context,
            GHKeyBindingDisplay before, string fixedToast)
        {
            string reason;
            if (!Normalize(next, out reason))
                return GHKeyBindingEditResult.Refused(reason);
            GHKeyBindingResolver current = Resolver;
            GHKeyBindingResolver after = BuildResolver(next);
            reason = CheckProtected(current, after);
            if (reason != null)
                return GHKeyBindingEditResult.Refused(reason);

            GHKeyBindingEditResult result = new GHKeyBindingEditResult();
            result.Succeeded = true;
            result.Changed = true;
            result.Key = id;
            result.Context = context;
            result.IsPending = _isRunningGame && !next.Engine.ContentEquals(_state.Engine);
            result.Relocations.AddRange(trace.Relocations);
            if (before != null)
            {
                result.DisplacedAction = before.HasAction && !GHKeyBindingResolver.IsAliasDefault(before) ? before.Action : default(GHKeyTarget);
                bool needsAttention;
                result.Toast = BuildToast(id, context, before, after, trace, out needsAttention);
                result.NeedsAttention = needsAttention;
            }
            else
            {
                result.Toast = fixedToast;
            }

            _undo.Add(_state);
            _redo.Clear();
            _state = next;
            _resolver = after;
            return result;
        }

        /* needsAttention is true when the displaced action moved to another key or has no key left */
        private string BuildToast(GHKeyIdentity id, GHKeyContextKind context, GHKeyBindingDisplay before, GHKeyBindingResolver after, EditTrace trace,
            out bool needsAttention)
        {
            needsAttention = false;
            if (!before.HasAction || GHKeyBindingResolver.IsAliasDefault(before))
                return null;
            GHKeyBindingDisplay now = after.Resolve(id, context);
            if (now.Action == before.Action)
                return null;
            string prev = ActionName(before.Action);
            string text = KeyText(id) + " was " + prev + ".";
            foreach (GHKeyBindingRelocation rel in trace.Relocations)
            {
                if (rel.Action == before.Action)
                {
                    needsAttention = true;
                    return text + " " + prev + " moved to " + KeyText(rel.To) + ".";
                }
            }
            GHKeyContextKind actionContext = before.Action.Kind == GHKeyTargetKind.Name ? GHKeyCode.ContextOfName(before.Action.Name) : context;
            if (!after.HasKeyboardKey(before.Action, actionContext))
            {
                /* An action that has no key here by default has lost nothing */
                if (!DefaultResolver().HasKeyboardKey(before.Action, actionContext))
                    return text;
                needsAttention = true;
                return text + " " + prev + " now has no key.";
            }
            return text;
        }

        private bool Normalize(State s, out string refusal)
        {
            PruneEngine(s);
            PruneFrontend(s);
            return NormalizeInternalKeys(s, out refusal);
        }

        /* The table the next game start builds, with or without keybindings.gnh */
        private GHEngineKeyTable StartTable(State s, bool withEngine)
        {
            return GHKeyBindingResolver.BuildTable(_catalog, GHKeyBindingResolver.GuiScheme(s.ViKeys), s.OptionsFile, _restOnSpace,
                withEngine ? s.Engine : null, null);
        }

        /* Drops engine bindings the defaults and the options file already give */
        private void PruneEngine(State s)
        {
            GHEngineKeyTable baseTable = StartTable(s, false);
            List<int> drop = new List<int>();
            foreach (KeyValuePair<int, string> kv in s.Engine.Commands)
            {
                if (s.Engine.IsInternal(kv.Key))
                    continue;
                string cur = baseTable.GetCommand(kv.Key);
                bool same = kv.Value == GHKeyCode.NothingTargetName ? cur == null : string.Equals(cur, kv.Value, StringComparison.Ordinal);
                if (same)
                    drop.Add(kv.Key);
            }
            foreach (int b in drop)
                s.Engine.RemoveCommand(b);

            List<string> dropSpecials = new List<string>();
            foreach (KeyValuePair<string, int> kv in s.Engine.SpecialKeys)
            {
                if (baseTable.GetSpecialKey(kv.Key) == kv.Value)
                    dropSpecials.Add(kv.Key);
            }
            foreach (string name in dropSpecials)
                s.Engine.RemoveSpecialKey(name);
        }

        /* Drops frontend entries that repeat a key's built-in default or its engine binding */
        private void PruneFrontend(State s)
        {
            if (s.Frontend.Count == 0)
                return;
            State bare = s.Clone();
            bare.Frontend = new List<GHKeyMapEntry>();
            GHKeyBindingResolver r = BuildResolver(bare);
            List<GHKeyMapEntry> keep = new List<GHKeyMapEntry>();
            foreach (GHKeyMapEntry e in s.Frontend)
            {
                GHKeyMapDefault def;
                if ((e.Target.Kind == GHKeyTargetKind.Move || e.Target.Kind == GHKeyTargetKind.Gui)
                    && GHKeyMapDefaults.TryGetDefault(e.Key, out def) && def.DisplayTarget == e.Target)
                    continue;
                if (e.Target.Kind == GHKeyTargetKind.Name && e.Key.IsClassic && !HasBlockingEntry(s, e.Key))
                {
                    GHKeyBindingDisplay d = r.Resolve(e.Key, GHKeyCode.ContextOfName(e.Target.Name));
                    if (d.Action == e.Target && d.Layer == GHKeyBindingLayer.Engine)
                        continue;
                }
                keep.Add(e);
            }
            s.Frontend = keep;
        }

        /* Gives an internal key to each offered command that has no usable byte while it needs one (the screen took
           its last key, or a frontend entry names it or a macro with it), and releases internal keys no longer needed */
        private bool NormalizeInternalKeys(State s, out string refusal)
        {
            refusal = null;
            GHEngineKeyTable baseTable = StartTable(s, false);
            GHEngineKeyTable eff = StartTable(s, true);
            HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
            foreach (GHKeyMapEntry e in s.Frontend)
            {
                if (e.Target.Kind != GHKeyTargetKind.Name)
                    continue;
                GHMacro macro = s.Macros.FindByTargetName(e.Target.Name);
                if (macro == null)
                {
                    AddNamedCommand(named, e.Target);
                    continue;
                }
                foreach (GHMacroStep step in macro.Steps)
                    AddNamedCommand(named, step.Action);
            }

            foreach (int ib in s.Engine.InternalKeys)
            {
                string cmd;
                if (!s.Engine.TryGetCommand(ib, out cmd) || !NeedsInternalKey(cmd, eff, baseTable, named, ib))
                {
                    s.Engine.RemoveCommand(ib);
                    eff = StartTable(s, true);
                }
            }

            foreach (GHCatalogCommand c in _catalog.Commands)
            {
                if (!GHKeyBindingCommandText.IsOffered(c) || _catalog.IsSpecialKey(c.Name) || s.Engine.InternalKeyOf(c.Name) != 0)
                    continue;
                if (!NeedsInternalKey(c.Name, eff, baseTable, named, 0))
                    continue;
                int ib = GHInternalKeys.Allocate(_catalog, eff);
                if (ib == 0)
                {
                    refusal = NoInternalKeysLeftText;
                    return false;
                }
                s.Engine.SetCommand(ib, c.Name, true);
                eff.BindKey(ib, c.Name, GHBindingOrigin.ThisScreen);
            }
            return true;
        }

        /* Adds the name of a target that is a command and not also a special key */
        private void AddNamedCommand(HashSet<string> named, GHKeyTarget target)
        {
            if (target.Kind == GHKeyTargetKind.Name && _catalog.IsCommand(target.Name) && !_catalog.IsSpecialKey(target.Name))
                named.Add(target.Name);
        }

        private static bool NeedsInternalKey(string command, GHEngineKeyTable eff, GHEngineKeyTable baseTable, HashSet<string> named, int ownInternal)
        {
            ICollection<int> exclude = ownInternal != 0 ? new int[] { ownInternal } : null;
            if (eff.UsableByte(command, exclude) != 0)
                return false;
            return baseTable.UsableByte(command) != 0 || named.Contains(command);
        }

        private GHKeyBindingResolver BuildResolver(State s)
        {
            GHKeyBindingResolverInput input = new GHKeyBindingResolverInput();
            input.Catalog = _catalog;
            input.DefaultViKeys = s.ViKeys;
            input.RunningScheme = _isRunningGame ? _runningScheme : null;
            input.RestOnSpace = _restOnSpace;
            input.OptionsFile = s.OptionsFile;
            input.EngineBindings = s.Engine;
            input.RunningEngineBindings = _isRunningGame ? _runningEngine : null;
            input.FrontendEntries = s.Frontend;
            input.Macros = s.Macros;
            input.Platform = _platform;
            input.GripBridgeActive = _gripBridgeActive;
            input.Steam = _steam;
            return new GHKeyBindingResolver(input);
        }

        /* The game's defaults for the current Default Vi-Keys setting: no options file, no binding files and no running
           game */
        private GHKeyBindingResolver DefaultResolver()
        {
            if (_defaultResolver != null && _defaultResolverViKeys == _state.ViKeys)
                return _defaultResolver;
            GHKeyBindingResolverInput input = new GHKeyBindingResolverInput();
            input.Catalog = _catalog;
            input.DefaultViKeys = _state.ViKeys;
            input.RestOnSpace = _restOnSpace;
            input.OptionsFile = GHOptionsFileBindings.Empty;
            input.FrontendEntries = new List<GHKeyMapEntry>();
            input.Platform = _platform;
            input.GripBridgeActive = _gripBridgeActive;
            input.Steam = _steam;
            _defaultResolver = new GHKeyBindingResolver(input);
            _defaultResolverViKeys = _state.ViKeys;
            return _defaultResolver;
        }

        /* The action's name; a macro's from the editor's own macros */
        private string ActionName(GHKeyTarget action)
        {
            if (action.Kind == GHKeyTargetKind.Name && GHMacro.IsMacroName(action.Name))
                return GHKeyBindingCommandText.MacroDisplayName(action.Name, _state.Macros);
            return GHKeyBindingCommandText.ActionDisplayName(action, IsMac);
        }

        private string KeyText(GHKeyIdentity id)
        {
            return GHKeyBindingCommandText.KeyDisplayText(id, IsMac);
        }

        private static string FrontendText(List<GHKeyMapEntry> entries)
        {
            return GHKeyBindingFile.FormatKeymapText(entries, "\n");
        }
    }
}
