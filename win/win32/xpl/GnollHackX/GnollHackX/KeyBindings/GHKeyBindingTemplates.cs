using System;
using System.Collections.Generic;

namespace GnollHackX
{
    public enum GHKeyBindingTemplateKind
    {
        GnollHackDefault = 0,
        Wasd,
        ViKeys,
    }

    public sealed class GHKeyBindingTemplateOptions
    {
        /* WASD: Shift with a movement key moves far; off, the upper-case keys keep their commands */
        public bool ShiftMovesFar { get; set; }

        /* Key texts say "Option" instead of "Alt" */
        public bool Mac { get; set; }

        public GHKeyBindingTemplateOptions()
        {
            ShiftMovesFar = true;
        }
    }

    /* One key of a template, by its position: the action on the key the layout has there, in a context (None for
       movement, which applies while playing, choosing a location and choosing a direction) */
    public sealed class GHTemplateKeyEntry
    {
        public GHPhysicalKey Key { get; }
        public bool Shift { get; }
        public GHKeyTarget Target { get; }
        public GHKeyContextKind Context { get; }

        public GHTemplateKeyEntry(GHPhysicalKey key, bool shift, GHKeyTarget target, GHKeyContextKind context)
        {
            Key = key;
            Shift = shift;
            Target = target;
            Context = context;
        }
    }

    public sealed class GHKeyBindingTemplate
    {
        public GHKeyBindingTemplateKind Kind { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public bool HasShiftMovesFarOption { get; }

        public GHKeyBindingTemplate(GHKeyBindingTemplateKind kind, string id, string displayName, string description, bool hasShiftMovesFarOption)
        {
            Kind = kind;
            Id = id;
            DisplayName = displayName;
            Description = description;
            HasShiftMovesFarOption = hasShiftMovesFarOption;
        }
    }

    /* A row of a template's preview: Action, was, will be */
    public sealed class GHTemplatePreviewRow
    {
        public string Action { get; }
        public string Was { get; }
        public string WillBe { get; }
        public GHKeyContextKind Context { get; }

        public GHTemplatePreviewRow(string action, string was, string willBe, GHKeyContextKind context)
        {
            Action = action;
            Was = was;
            WillBe = willBe;
            Context = context;
        }
    }

    /* What applying a template does: the editor applies it as one step */
    public sealed class GHTemplatePlan
    {
        private readonly List<GHKeyMapEntry> _entries = new List<GHKeyMapEntry>();
        private readonly List<GHTemplatePreviewRow> _rows = new List<GHTemplatePreviewRow>();
        private readonly List<string> _notes = new List<string>();
        private readonly List<GHKeyBindingRelocation> _relocations = new List<GHKeyBindingRelocation>();

        public GHTemplatePlan(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options)
        {
            Template = template;
            Options = options;
        }

        public GHKeyBindingTemplate Template { get; }
        public GHKeyBindingTemplateOptions Options { get; }

        /* Remove every change of the screen first */
        public bool ResetAll { get; internal set; }

        /* Set the Default Vi-Keys setting; null leaves it */
        public bool? SetViKeys { get; internal set; }

        /* Remove the screen's movement entries */
        public bool RemoveMovementEntries { get; internal set; }

        /* The frontend entries to add, in order */
        public List<GHKeyMapEntry> Entries
        {
            get { return _entries; }
        }

        public List<GHTemplatePreviewRow> Rows
        {
            get { return _rows; }
        }

        public List<string> Notes
        {
            get { return _notes; }
        }

        /* The displaced actions and where they went; To is empty when no key was free */
        public List<GHKeyBindingRelocation> Relocations
        {
            get { return _relocations; }
        }
    }

    /* The built-in templates and the relocation rule for displaced actions */
    public static class GHKeyBindingTemplates
    {
        public const string NoFreeKeyText = "no free key; still in the # menu and on its button";
        public const string OtherBindingsStayText = "Your other bindings stay as they are.";

        public const string SystemActiveIdPrefix = "system:";
        public const string GnollHackDefaultActiveId = "system:default";
        public const string ViKeysActiveId = "system:vikeys";
        /* WASD with Shift moving far, and without */
        public const string WasdActiveId = "system:wasd";
        public const string WasdNearActiveId = "system:wasd-near";

        public static readonly GHKeyBindingTemplate GnollHackDefault = new GHKeyBindingTemplate(GHKeyBindingTemplateKind.GnollHackDefault,
            "default", "GnollHack default", "The game's default key bindings, which Reset also restores.", false);

        public static readonly GHKeyBindingTemplate Wasd = new GHKeyBindingTemplate(GHKeyBindingTemplateKind.Wasd,
            "wasd", "WASD", "Moves with the keys at the W, A, S and D positions, the diagonals on Q, E, Z and C, and waits with X."
            + " Commands on those keys move to Alt with the same letter, or to a function key.", true);

        public static readonly GHKeyBindingTemplate ViKeys = new GHKeyBindingTemplate(GHKeyBindingTemplateKind.ViKeys,
            "vikeys", "Vi-keys (classic NetHack)", "The game's default key bindings with Vi-keys movement: h, j, k and l, and y, u, b and n for the diagonals.", false);

        private static readonly GHKeyBindingTemplate[] _all = { GnollHackDefault, Wasd, ViKeys };

        /* The WASD positions in the order of the template's table */
        private static readonly GHPhysicalKey[] WasdKeys =
        {
            GHPhysicalKey.KeyW, GHPhysicalKey.KeyA, GHPhysicalKey.KeyS, GHPhysicalKey.KeyD,
            GHPhysicalKey.KeyQ, GHPhysicalKey.KeyE, GHPhysicalKey.KeyZ, GHPhysicalKey.KeyC,
        };

        private static readonly GHMoveDir[] WasdDirs =
        {
            GHMoveDir.N, GHMoveDir.W, GHMoveDir.S, GHMoveDir.E,
            GHMoveDir.NW, GHMoveDir.NE, GHMoveDir.SW, GHMoveDir.SE,
        };

        public static IReadOnlyList<GHKeyBindingTemplate> All
        {
            get { return _all; }
        }

        public static GHKeyBindingTemplate Get(GHKeyBindingTemplateKind kind)
        {
            foreach (GHKeyBindingTemplate t in _all)
            {
                if (t.Kind == kind)
                    return t;
            }
            return null;
        }

        /* The active template id of a system template and its options: custom template ids are GUIDs, so ids with
           this prefix cannot collide with them */
        public static string ActiveId(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options)
        {
            if (template == null)
                throw new ArgumentNullException(nameof(template));
            switch (template.Kind)
            {
            case GHKeyBindingTemplateKind.Wasd:
                return options == null || options.ShiftMovesFar ? WasdActiveId : WasdNearActiveId;
            case GHKeyBindingTemplateKind.ViKeys:
                return ViKeysActiveId;
            default:
                return GnollHackDefaultActiveId;
            }
        }

        /* Whether an active template id names a system template, known or not */
        public static bool IsSystemActiveId(string id)
        {
            return id != null && id.StartsWith(SystemActiveIdPrefix, StringComparison.Ordinal);
        }

        /* The system template and options of an active template id; false for a custom or unknown id */
        public static bool TryParseActiveId(string id, out GHKeyBindingTemplate template, out GHKeyBindingTemplateOptions options)
        {
            template = null;
            options = null;
            if (!IsSystemActiveId(id))
                return false;
            GHKeyBindingTemplateOptions opts = new GHKeyBindingTemplateOptions();
            switch (id)
            {
            case GnollHackDefaultActiveId:
                template = GnollHackDefault;
                break;
            case ViKeysActiveId:
                template = ViKeys;
                break;
            case WasdActiveId:
                template = Wasd;
                break;
            case WasdNearActiveId:
                template = Wasd;
                opts.ShiftMovesFar = false;
                break;
            default:
                return false;
            }
            options = opts;
            return true;
        }

        /* The physical entries of a template; empty for the templates that bind no keys */
        public static List<GHTemplateKeyEntry> Entries(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options)
        {
            List<GHTemplateKeyEntry> list = new List<GHTemplateKeyEntry>();
            if (template == null || template.Kind != GHKeyBindingTemplateKind.Wasd)
                return list;
            bool far = options == null || options.ShiftMovesFar;
            int i;
            for (i = 0; i < WasdKeys.Length; i++)
                list.Add(new GHTemplateKeyEntry(WasdKeys[i], false, GHKeyTarget.FromMove(WasdDirs[i], GHMoveMode.Step), GHKeyContextKind.None));
            if (far)
            {
                for (i = 0; i < WasdKeys.Length; i++)
                    list.Add(new GHTemplateKeyEntry(WasdKeys[i], true, GHKeyTarget.FromMove(WasdDirs[i], GHMoveMode.Far), GHKeyContextKind.None));
            }
            list.Add(new GHTemplateKeyEntry(GHPhysicalKey.KeyX, false, GHKeyTarget.FromName("wait"), GHKeyContextKind.Play));
            list.Add(new GHTemplateKeyEntry(GHPhysicalKey.KeyX, false, GHKeyTarget.FromName("getdir.self"), GHKeyContextKind.Direction));
            return list;
        }

        /* The key the layout has at a position: what it types there, or the US letter when that is not printable
           ASCII (the positional rule) */
        public static GHKeyIdentity KeyFor(GHKeyboardLayout layout, GHPhysicalKey key, bool shift)
        {
            GHKeyboardLevel level = GHKeyboardLayout.LevelOf(shift, false);
            char ch = layout != null ? layout.GetCharacter(key, level) : '\0';
            if (ch < 0x21 || ch > 0x7E || (layout != null && layout.IsDeadKey(key, level)))
            {
                char us = GHPhysicalKeys.UsCharacter(key, shift);
                if (us == '\0')
                    return default(GHKeyIdentity);
                ch = us;
            }
            return GHKeyIdentity.FromCharacter(ch, false, false, shift, key);
        }

        /* The relocation rule: for a letter, Alt with the same letter (lower case) or Alt+Shift with it (upper case),
           then Ctrl+Shift with it; for another printable character, Alt with it; then F2-F12 and Shift+F2-F12 */
        public static List<GHKeyIdentity> RelocationCandidates(GHKeyIdentity from)
        {
            List<GHKeyIdentity> list = new List<GHKeyIdentity>();
            int cp = from.NamedKey == GHNamedKey.None ? from.CodePoint : 0;
            if (cp >= 'a' && cp <= 'z')
            {
                list.Add(GHKeyIdentity.FromCharacter(cp, false, true, false, GHPhysicalKey.None));
                list.Add(GHKeyIdentity.FromCharacter(cp, true, false, true, GHPhysicalKey.None));
            }
            else if (cp >= 'A' && cp <= 'Z')
            {
                list.Add(GHKeyIdentity.FromCharacter(cp, false, true, true, GHPhysicalKey.None));
                list.Add(GHKeyIdentity.FromCharacter(cp | 0x20, true, false, true, GHPhysicalKey.None));
            }
            else if (cp >= 0x21 && cp <= 0x7E)
            {
                list.Add(GHKeyIdentity.FromCharacter(cp, false, true, false, GHPhysicalKey.None));
            }
            GHNamedKey f;
            for (f = GHNamedKey.F2; f <= GHNamedKey.F12; f++)
                list.Add(GHKeyIdentity.FromNamed(f, GHKeyModifiers.None, GHPhysicalKey.None));
            for (f = GHNamedKey.F2; f <= GHNamedKey.F12; f++)
                list.Add(GHKeyIdentity.FromNamed(f, GHKeyModifiers.Shift, GHPhysicalKey.None));
            return list;
        }

        /* Further classic keys for an action that needs one byte: Alt with a letter, lower case then upper case, then
           the printable characters, then Ctrl with a letter */
        public static List<GHKeyIdentity> ClassicFallbackCandidates()
        {
            List<GHKeyIdentity> list = new List<GHKeyIdentity>();
            int c;
            for (c = 'a'; c <= 'z'; c++)
                list.Add(GHKeyIdentity.FromCharacter(c, false, true, false, GHPhysicalKey.None));
            for (c = 'A'; c <= 'Z'; c++)
                list.Add(GHKeyIdentity.FromCharacter(c, false, true, true, GHPhysicalKey.None));
            for (c = 0x21; c <= 0x7E; c++)
                list.Add(GHKeyIdentity.FromCharacter(c, false, false, c >= 'A' && c <= 'Z', GHPhysicalKey.None));
            for (c = 'a'; c <= 'z'; c++)
                list.Add(GHKeyIdentity.FromCharacter(c, true, false, false, GHPhysicalKey.None));
            return list;
        }

        /* A key is free in a context when it has no action there, or only the Ctrl+Shift+letter alias of Ctrl+letter, and
           is not locked or reserved */
        public static bool IsFree(GHKeyBindingResolver resolver, GHKeyIdentity id, GHKeyContextKind context)
        {
            if (id.IsEmpty || id.IsPassThrough)
                return false;
            GHKeyBindingDisplay d = resolver.Resolve(id, context);
            return !d.IsLocked && (d.Action.Kind == GHKeyTargetKind.None || GHKeyBindingResolver.IsAliasDefault(d));
        }

        /* The edits and the preview of a template on a layout, from the current bindings */
        public static GHTemplatePlan Plan(GHKeyBindingTemplate template, GHKeyBindingTemplateOptions options, GHKeyboardLayout layout,
            GHKeyBindingResolver resolver)
        {
            if (template == null)
                throw new ArgumentNullException(nameof(template));
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));
            GHKeyBindingTemplateOptions opts = options ?? new GHKeyBindingTemplateOptions();
            GHTemplatePlan plan = new GHTemplatePlan(template, opts);
            switch (template.Kind)
            {
            case GHKeyBindingTemplateKind.GnollHackDefault:
                plan.ResetAll = true;
                plan.Rows.Add(new GHTemplatePreviewRow("All key bindings", "your changes", "the game's defaults", GHKeyContextKind.None));
                plan.Notes.Add("Your options file is not affected.");
                break;
            case GHKeyBindingTemplateKind.ViKeys:
                PlanViKeys(plan, resolver);
                plan.Notes.Add(OtherBindingsStayText);
                break;
            case GHKeyBindingTemplateKind.Wasd:
                PlanWasd(plan, opts, layout ?? GHKeyboardLayout.EnglishUs, resolver);
                plan.Notes.Add(OtherBindingsStayText);
                break;
            default:
                break;
            }
            return plan;
        }

        private static void PlanViKeys(GHTemplatePlan plan, GHKeyBindingResolver resolver)
        {
            bool mac = plan.Options.Mac;
            plan.SetViKeys = true;
            plan.RemoveMovementEntries = true;
            GHMovementScheme scheme = resolver.Scheme;
            plan.Rows.Add(new GHTemplatePreviewRow("Movement keys", scheme.NumPad ? "Number pad" : "Vi-keys", "Vi-keys", GHKeyContextKind.None));
            foreach (GHKeyMapEntry e in resolver.FrontendEntries)
            {
                if (e.Target.Kind == GHKeyTargetKind.Move)
                    plan.Rows.Add(new GHTemplatePreviewRow(GHKeyBindingCommandText.ActionDisplayName(e.Target, mac),
                        GHKeyBindingCommandText.KeyDisplayText(e.Key, mac), "removed", GHKeyContextKind.None));
            }
            if (resolver.Input.OptionsFile != null && resolver.Input.OptionsFile.HasNumberPad)
                plan.Notes.Add("Your options file sets number_pad, which decides the Movement keys at every game start.");
        }

        private sealed class WasdKey
        {
            public GHKeyIdentity Id;
            public GHKeyTarget PlayTarget;
            public GHKeyTarget DirectionTarget;
            public bool IsMovement;
        }

        private static void PlanWasd(GHTemplatePlan plan, GHKeyBindingTemplateOptions opts, GHKeyboardLayout layout, GHKeyBindingResolver resolver)
        {
            bool mac = opts.Mac;
            GHMovementScheme scheme = resolver.Scheme;
            List<GHKeyMapEntry> current = new List<GHKeyMapEntry>(resolver.FrontendEntries);
            List<WasdKey> lower = new List<WasdKey>();
            List<WasdKey> upper = new List<WasdKey>();

            int pass;
            for (pass = 0; pass < 2; pass++)
            {
                bool shift = pass == 1;
                if (shift && !opts.ShiftMovesFar)
                    break;
                int i;
                for (i = 0; i < WasdKeys.Length; i++)
                {
                    GHKeyIdentity id = KeyFor(layout, WasdKeys[i], shift);
                    GHKeyTarget move = GHKeyTarget.FromMove(WasdDirs[i], shift ? GHMoveMode.Far : GHMoveMode.Step);
                    string text = GHKeyBindingCommandText.ActionDisplayName(move, mac);
                    if (id.IsEmpty || IsLocked(id, GHKeyContextKind.Play, scheme))
                    {
                        plan.Rows.Add(new GHTemplatePreviewRow(text, KeyText(id, mac), "unchanged: the Movement keys use this key", GHKeyContextKind.None));
                        continue;
                    }
                    plan.Rows.Add(new GHTemplatePreviewRow(text, WasText(resolver, id, GHKeyContextKind.Play, mac), KeyText(id, mac), GHKeyContextKind.None));
                    plan.Entries.Add(new GHKeyMapEntry(id, move));
                    WasdKey k = new WasdKey();
                    k.Id = id;
                    k.PlayTarget = move;
                    k.DirectionTarget = move;
                    k.IsMovement = true;
                    (shift ? upper : lower).Add(k);
                }
            }

            GHKeyIdentity x = KeyFor(layout, GHPhysicalKey.KeyX, false);
            if (!x.IsEmpty && !IsLocked(x, GHKeyContextKind.Play, scheme))
            {
                GHKeyTarget wait = GHKeyTarget.FromName("wait");
                GHKeyTarget self = GHKeyTarget.FromName("getdir.self");
                plan.Rows.Add(new GHTemplatePreviewRow(GHKeyBindingCommandText.ActionDisplayName(wait, mac),
                    WasText(resolver, x, GHKeyContextKind.Play, mac), KeyText(x, mac), GHKeyContextKind.Play));
                plan.Entries.Add(new GHKeyMapEntry(x, wait));
                if (!IsLocked(x, GHKeyContextKind.Direction, scheme))
                {
                    plan.Rows.Add(new GHTemplatePreviewRow(GHKeyBindingCommandText.ActionDisplayName(self, mac),
                        WasText(resolver, x, GHKeyContextKind.Direction, mac), KeyText(x, mac), GHKeyContextKind.Direction));
                    plan.Entries.Add(new GHKeyMapEntry(x, self));
                }
                WasdKey k = new WasdKey();
                k.Id = x;
                k.PlayTarget = wait;
                k.DirectionTarget = self;
                k.IsMovement = false;
                lower.Add(k);
            }

            List<WasdKey> ordered = new List<WasdKey>(lower);
            ordered.AddRange(upper);

            /* While playing */
            foreach (WasdKey k in ordered)
            {
                GHKeyBindingDisplay prev = resolver.Resolve(k.Id, GHKeyContextKind.Play);
                if (prev.Action.Kind == GHKeyTargetKind.Name && prev.Action != k.PlayTarget)
                    RelocateByRule(plan, resolver, current, prev.Action, k.Id, GHKeyContextKind.Play, scheme, mac);
            }

            /* Choosing a location */
            foreach (WasdKey k in ordered)
            {
                if (!k.IsMovement)
                    continue;
                GHKeyBindingDisplay prev = resolver.Resolve(k.Id, GHKeyContextKind.Location);
                if (prev.Action.Kind == GHKeyTargetKind.Name)
                    RelocateInLocation(plan, resolver, current, prev.Action, k.Id, scheme, mac);
            }

            /* Choosing a direction */
            foreach (WasdKey k in ordered)
            {
                GHKeyBindingDisplay prev = resolver.Resolve(k.Id, GHKeyContextKind.Direction);
                if (prev.Action.Kind == GHKeyTargetKind.Name && prev.Action != k.DirectionTarget)
                    RelocateByRule(plan, resolver, current, prev.Action, k.Id, GHKeyContextKind.Direction, scheme, mac);
            }
        }

        private static bool AlreadyRelocated(GHTemplatePlan plan, GHKeyTarget action, GHKeyContextKind context)
        {
            foreach (GHKeyBindingRelocation r in plan.Relocations)
            {
                if (r.Action == action && r.Context == context)
                    return true;
            }
            return false;
        }

        private static GHKeyBindingResolver WithPlanned(GHKeyBindingResolver resolver, List<GHKeyMapEntry> current, GHTemplatePlan plan)
        {
            List<GHKeyMapEntry> all = new List<GHKeyMapEntry>(current);
            all.AddRange(plan.Entries);
            return resolver.WithFrontendEntries(all);
        }

        private static void RelocateByRule(GHTemplatePlan plan, GHKeyBindingResolver resolver, List<GHKeyMapEntry> current, GHKeyTarget action,
            GHKeyIdentity from, GHKeyContextKind context, GHMovementScheme scheme, bool mac)
        {
            if (AlreadyRelocated(plan, action, context))
                return;
            GHKeyBindingResolver r = WithPlanned(resolver, current, plan);
            GHKeyIdentity to = default(GHKeyIdentity);
            foreach (GHKeyIdentity c in RelocationCandidates(from))
            {
                if (c.IsClassic && IsLocked(c, context, scheme))
                    continue;
                if (IsFree(r, c, context))
                {
                    to = c;
                    break;
                }
            }
            AddRelocation(plan, action, from, to, context, mac);
        }

        /* In a location prompt: anything (a/A) goes to i/I, doors (d/D) to g/G, valid locations (z/Z) to v/V, any other
           action to the letter after its own; each falls back to the next free letter of the same case, never a letter
           the scheme moves the cursor with */
        private static void RelocateInLocation(GHTemplatePlan plan, GHKeyBindingResolver resolver, List<GHKeyMapEntry> current, GHKeyTarget action,
            GHKeyIdentity from, GHMovementScheme scheme, bool mac)
        {
            if (AlreadyRelocated(plan, action, GHKeyContextKind.Location))
                return;
            GHKeyBindingResolver r = WithPlanned(resolver, current, plan);
            int start = PreferredLocationLetter(action.Name);
            if (start == 0)
            {
                int cp = from.NamedKey == GHNamedKey.None ? from.CodePoint : 0;
                bool letter = (cp >= 'a' && cp <= 'z') || (cp >= 'A' && cp <= 'Z');
                start = letter ? (cp == 'z' ? 'a' : cp == 'Z' ? 'A' : cp + 1) : 'a';
            }
            bool isUpper = start >= 'A' && start <= 'Z';
            int baseChar = isUpper ? 'A' : 'a';
            GHKeyIdentity to = default(GHKeyIdentity);
            int i;
            for (i = 0; i < 26; i++)
            {
                int c = baseChar + ((start - baseChar + i) % 26);
                if ("hjklyubn".IndexOf((char)(c | 0x20)) >= 0)
                    continue;
                GHKeyIdentity id = GHKeyIdentity.FromCharacter(c, false, false, isUpper, GHPhysicalKey.None);
                if (IsLocked(id, GHKeyContextKind.Location, scheme))
                    continue;
                if (IsFree(r, id, GHKeyContextKind.Location))
                {
                    to = id;
                    break;
                }
            }
            AddRelocation(plan, action, from, to, GHKeyContextKind.Location, mac);
        }

        private static int PreferredLocationLetter(string name)
        {
            switch (name)
            {
            case "getpos.all.next": return 'i';
            case "getpos.all.prev": return 'I';
            case "getpos.door.next": return 'g';
            case "getpos.door.prev": return 'G';
            case "getpos.valid.next": return 'v';
            case "getpos.valid.prev": return 'V';
            default: return 0;
            }
        }

        private static void AddRelocation(GHTemplatePlan plan, GHKeyTarget action, GHKeyIdentity from, GHKeyIdentity to, GHKeyContextKind context, bool mac)
        {
            string name = GHKeyBindingCommandText.ActionDisplayName(action, mac);
            plan.Relocations.Add(new GHKeyBindingRelocation(action, context, from, to));
            if (to.IsEmpty)
            {
                plan.Rows.Add(new GHTemplatePreviewRow(name, KeyText(from, mac), NoFreeKeyText, context));
                return;
            }
            plan.Entries.Add(new GHKeyMapEntry(to, action));
            plan.Rows.Add(new GHTemplatePreviewRow(name, KeyText(from, mac), KeyText(to, mac), context));
        }

        private static bool IsLocked(GHKeyIdentity id, GHKeyContextKind context, GHMovementScheme scheme)
        {
            if (!id.IsClassic)
                return false;
            GHKeyBindingFlags flag;
            GHKeyTarget action;
            return GHKeyBindingResolver.IsSchemeLocked(id.ClassicByte, context, scheme, out flag, out action);
        }

        private static string WasText(GHKeyBindingResolver resolver, GHKeyIdentity id, GHKeyContextKind context, bool mac)
        {
            GHKeyBindingDisplay d = resolver.Resolve(id, context);
            if (!d.HasAction)
                return KeyText(id, mac) + ": nothing";
            return KeyText(id, mac) + ": " + GHKeyBindingCommandText.ActionDisplayName(d.Action, mac);
        }

        private static string KeyText(GHKeyIdentity id, bool mac)
        {
            return GHKeyBindingCommandText.KeyDisplayText(id, mac);
        }
    }
}
