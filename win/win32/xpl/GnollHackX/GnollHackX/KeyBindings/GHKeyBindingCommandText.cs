using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace GnollHackX
{
    /* The kinds of actions the Key Bindings screen colors keys by */
    public enum GHKeyBindingCategory
    {
        Movement = 0,
        Combat,
        Items,
        Magic,
        Interaction,
        Info,
        Game,
        Interface,
        Macros,
        Debug,
        Other,
    }

    /* Display names, short keycap names and categories of the engine's commands and special keys, the movement and
       interface actions, and the display text of keys. Unknown commands get their engine name and Other. */
    public static class GHKeyBindingCommandText
    {
        private sealed class CommandText
        {
            public readonly string DisplayName;
            public readonly string ShortName;
            public readonly GHKeyBindingCategory Category;

            public CommandText(string displayName, string shortName, GHKeyBindingCategory category)
            {
                DisplayName = displayName;
                ShortName = shortName;
                Category = category;
            }
        }

        private static readonly Dictionary<string, CommandText> _commands = BuildCommands();
        private static readonly Dictionary<string, CommandText> _specialKeys = BuildSpecialKeys();

        /* Commands the screen does not offer whatever their flags say */
        private static readonly string[] _notOffered = { "shell", "suspend", "deletesavedgame" };

        /* Non-wizard commands whose category is Other on purpose */
        private static readonly string[] _deliberatelyOther = new string[0];

        public static IReadOnlyCollection<string> DeliberatelyOther
        {
            get { return _deliberatelyOther; }
        }

        /* The name of a macro the set of macros lacks */
        public const string MissingMacroText = "Missing macro";

        private static GHMacroSet _macros = null;

        /* The macros that names are shown from: the Key Bindings screen's while it sets them, else GHMacroSet.Current.
           Setting null returns to GHMacroSet.Current. */
        public static GHMacroSet Macros
        {
            get { return Interlocked.CompareExchange(ref _macros, null, null) ?? GHMacroSet.Current; }
            set { Interlocked.Exchange(ref _macros, value); }
        }

        /* The name of the macro of a "macro.<id>" name in a set; MissingMacroText when the set lacks it */
        public static string MacroDisplayName(string targetName, GHMacroSet macros)
        {
            GHMacro macro = macros != null ? macros.FindByTargetName(targetName) : null;
            return macro != null ? macro.Name : MissingMacroText;
        }

        public const int MaxListedMacros = 5;

        /* The question before a preset is applied that has other versions of the player's macros: one macro with both names
           and steps, more by the player's names, at most MaxListedMacros of them */
        public static string MacroVersionsText(string presetName, IReadOnlyList<GHMacro> presetMacros, GHMacroSet own, bool mac)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("The preset \"").Append(presetName).Append("\" has ");
            if (presetMacros.Count == 1)
            {
                GHMacro theirs = presetMacros[0];
                GHMacro mine = own.Find(theirs.Id) ?? theirs;
                sb.Append("another version of your macro \"").Append(mine.Name).Append("\".\n\nYours: ");
                AppendMacroVersion(sb, mine, mac);
                sb.Append("\nThe preset's: ");
                AppendMacroVersion(sb, theirs, mac);
                return sb.ToString();
            }
            sb.Append("other versions of these macros of yours:\n");
            int i;
            for (i = 0; i < presetMacros.Count && i < MaxListedMacros; i++)
                sb.Append('\n').Append((own.Find(presetMacros[i].Id) ?? presetMacros[i]).Name);
            if (presetMacros.Count > MaxListedMacros)
                sb.Append("\nand ").Append((presetMacros.Count - MaxListedMacros).ToString(CultureInfo.InvariantCulture)).Append(" more");
            return sb.ToString();
        }

        private static void AppendMacroVersion(StringBuilder sb, GHMacro macro, bool mac)
        {
            sb.Append('"').Append(macro.Name).Append("\" (").Append(macro.StepsDisplayText(mac)).Append(')');
        }

        private static void Add(Dictionary<string, CommandText> d, string name, string display, string shortName, GHKeyBindingCategory category)
        {
            d[name] = new CommandText(display, shortName, category);
        }

        private static Dictionary<string, CommandText> BuildCommands()
        {
            Dictionary<string, CommandText> d = new Dictionary<string, CommandText>(StringComparer.Ordinal);
            GHKeyBindingCategory mv = GHKeyBindingCategory.Movement;
            GHKeyBindingCategory cb = GHKeyBindingCategory.Combat;
            GHKeyBindingCategory it = GHKeyBindingCategory.Items;
            GHKeyBindingCategory mg = GHKeyBindingCategory.Magic;
            GHKeyBindingCategory ia = GHKeyBindingCategory.Interaction;
            GHKeyBindingCategory nf = GHKeyBindingCategory.Info;
            GHKeyBindingCategory gm = GHKeyBindingCategory.Game;
            GHKeyBindingCategory ui = GHKeyBindingCategory.Interface;
            GHKeyBindingCategory db = GHKeyBindingCategory.Debug;

            Add(d, "#", "Extended command", "Extended", gm);
            Add(d, "?", "List extended commands", "Commands", nf);
            Add(d, "ability", "Skills and abilities", "Abilities", nf);
            Add(d, "adjust", "Adjust inventory letters", "Adjust", it);
            Add(d, "annotate", "Annotate level", "Annotate", nf);
            Add(d, "apply", "Apply item", "Apply", it);
            Add(d, "attributes", "Attributes", "Attribs", nf);
            Add(d, "autopickup", "Toggle autopickup", "Autopick", gm);
            Add(d, "autostash", "Auto-stash item types", "Autostash", it);
            Add(d, "break", "Break", "Break", it);
            Add(d, "call", "Call (name a type)", "Call", it);
            Add(d, "cast", "Cast spell", "Cast", mg);
            Add(d, "castquick", "Cast quick spell", "Quickcast", mg);
            Add(d, "chat", "Chat", "Chat", ia);
            Add(d, "chatsteed", "Chat with steed", "Ask Steed", ia);
            Add(d, "chatnearby", "Chat with someone nearby", "Chat Near", ia);
            Add(d, "chronicle", "Chronicle", "Chronicle", nf);
            Add(d, "close", "Close door", "Close", ia);
            Add(d, "commands", "Additional actions", "Actions", ui);
            Add(d, "conduct", "Conduct", "Conduct", nf);
            Add(d, "decorations", "Toggle decorations", "Decor", ui);
            Add(d, "deletesavedgame", "Delete saved game", "Del. Save", gm);
            Add(d, "dig", "Dig down", "Dig", ia);
            Add(d, "dip", "Dip", "Dip", it);
            Add(d, "down", "Go down stairs", "Down", mv);
            Add(d, "drop", "Drop item", "Drop", it);
            Add(d, "dropmany", "Drop items", "Drop Many", it);
            Add(d, "droptype", "Drop item types", "Drop Type", it);
            Add(d, "eat", "Eat", "Eat", it);
            Add(d, "effects", "Spell effects", "Effects", mg);
            Add(d, "engage", "Attack or chat in a direction", "Engage", cb);
            Add(d, "engrave", "Engrave", "Engrave", ia);
            Add(d, "engravequick", "Engrave quick", "Engrave!", ia);
            Add(d, "enhance", "Enhance skills", "Enhance", nf);
            Add(d, "examine", "Examine item", "Examine", it);
            Add(d, "exploremode", "Explore mode", "Explore", gm);
            Add(d, "face", "Face a direction", "Face", mv);
            Add(d, "fire", "Fire", "Fire", cb);
            Add(d, "force", "Force lock", "Force", ia);
            Add(d, "genocided", "Genocided monsters", "Genocided", nf);
            Add(d, "glance", "Glance at a symbol", "Glance", nf);
            Add(d, "handedness", "Swap handedness", "Swap Hand", cb);
            Add(d, "help", "Help", "Help", nf);
            Add(d, "herecmdmenu", "Actions here", "Here", ui);
            Add(d, "inventory", "Inventory", "Inventory", it);
            Add(d, "inventtype", "Inventory by type", "Inv. Type", it);
            Add(d, "invoke", "Invoke", "Invoke", it);
            Add(d, "itemsin", "Put items into a container", "Put In", it);
            Add(d, "itemsout", "Take items out of a container", "Take Out", it);
            Add(d, "jump", "Jump", "Jump", mv);
            Add(d, "kick", "Kick", "Kick", cb);
            Add(d, "killed", "Killed monsters", "Killed", nf);
            Add(d, "known", "Discoveries", "Discovery", nf);
            Add(d, "knownclass", "Discoveries of a class", "Disc. Cls", nf);
            Add(d, "lastpickeditem", "Use last item", "Last Item", it);
            Add(d, "light", "Light", "Light", it);
            Add(d, "look", "Look here", "Look", nf);
            Add(d, "lookat", "Look at", "Look At", nf);
            Add(d, "loot", "Loot", "Loot", ia);
            Add(d, "lootin", "Put into a floor container", "Loot In", ia);
            Add(d, "lootout", "Take out of a floor container", "Loot Out", ia);
            Add(d, "managespell", "Manage spells", "Manage", mg);
            Add(d, "favorite", "Mark as favorite", "Favorite", it);
            Add(d, "unfavorite", "Unmark as favorite", "Unfav.", it);
            Add(d, "mix", "Mix a spell", "Mix", mg);
            Add(d, "monster", "Monster ability", "Monster", cb);
            Add(d, "name", "Name", "Name", it);
            Add(d, "namespecificitem", "Name an item", "Name Item", it);
            Add(d, "nameitemtype", "Name an item type", "Name Type", it);
            Add(d, "offer", "Offer", "Offer", ia);
            Add(d, "open", "Open door", "Open", ia);
            Add(d, "options", "Options", "Options", gm);
            Add(d, "overview", "Dungeon overview", "Overview", nf);
            Add(d, "panic", "Test panic", "Panic", db);
            Add(d, "pay", "Pay", "Pay", ia);
            Add(d, "pickaxequick", "Dig with a pick-axe", "Pick-axe", ia);
            Add(d, "pickstash", "Pick up and stash", "Get+Stash", it);
            Add(d, "pickup", "Pick up", "Pick Up", it);
            Add(d, "pole", "Polearm", "Polearm", cb);
            Add(d, "pray", "Pray", "Pray", ia);
            Add(d, "prevmsg", "Previous messages", "Messages", nf);
            Add(d, "prevwep", "Previous weapon", "Prev. Wpn", cb);
            Add(d, "puton", "Put on", "Put On", it);
            Add(d, "quaff", "Drink", "Drink", it);
            Add(d, "quit", "Quit", "Quit", gm);
            Add(d, "quiver", "Quiver", "Quiver", cb);
            Add(d, "read", "Read", "Read", it);
            Add(d, "redraw", "Redraw screen", "Redraw", ui);
            Add(d, "remove", "Remove accessory", "Remove", it);
            Add(d, "reorderspells", "Reorder spells", "Reorder", mg);
            Add(d, "ride", "Ride", "Ride", ia);
            Add(d, "ridenearby", "Ride a steed nearby", "Ride Near", ia);
            Add(d, "rub", "Rub", "Rub", it);
            Add(d, "save", "Save and exit", "Save", gm);
            Add(d, "search", "Search", "Search", ia);
            Add(d, "seeall", "Equipment in use", "Equipment", nf);
            Add(d, "seeamulet", "Amulet worn", "Amulet", nf);
            Add(d, "seearmor", "Armor worn", "Armor", nf);
            Add(d, "seegold", "Count gold", "Gold", nf);
            Add(d, "seerings", "Rings worn", "Rings", nf);
            Add(d, "spellmenu", "Spell menu", "Spells", mg);
            Add(d, "seetools", "Tools in use", "Tools", nf);
            Add(d, "seetrap", "Adjacent trap", "Trap", nf);
            Add(d, "seeweapon", "Weapon wielded", "Weapon", nf);
            Add(d, "seeworn", "Worn items", "Worn", nf);
            Add(d, "setquickbag", "Set quick bag", "Set Bag", it);
            Add(d, "setquickengrave", "Set quick engrave item", "Set Engr.", it);
            Add(d, "setquickpickaxe", "Set quick pick-axe", "Set Pick", it);
            Add(d, "setquickspell", "Set quick spell", "Set Spell", mg);
            Add(d, "setquickwand", "Set quick wand", "Set Wand", it);
            Add(d, "shell", "Shell escape", "Shell", gm);
            Add(d, "sit", "Sit", "Sit", ia);
            Add(d, "skill", "Skills", "Skills", nf);
            Add(d, "snapshot", "Save a snapshot", "Snapshot", gm);
            Add(d, "sortspells", "Sort spells", "Sort", mg);
            Add(d, "stash", "Stash", "Stash", it);
            Add(d, "stashfloor", "Stash into a floor container", "Stash Flr", it);
            Add(d, "suspend", "Suspend", "Suspend", gm);
            Add(d, "swap", "Swap weapon", "Swap", cb);
            Add(d, "takeoff", "Take off", "Take Off", it);
            Add(d, "takeoffall", "Take off several", "Doff All", it);
            Add(d, "teleport", "Teleport", "Teleport", mg);
            Add(d, "terrain", "Show terrain", "Terrain", nf);
            Add(d, "therecmdmenu", "Actions there", "There", ui);
            Add(d, "throw", "Throw", "Throw", cb);
            Add(d, "tip", "Tip a container", "Tip", it);
            Add(d, "travel", "Travel", "Travel", mv);
            Add(d, "twoweapon", "Two-weapon fighting", "2-Weapon", cb);
            Add(d, "unsetquickbag", "Unset quick bag", "Bag Off", it);
            Add(d, "unsetquickengrave", "Unset quick engrave item", "Engr. Off", it);
            Add(d, "unsetquickpickaxe", "Unset quick pick-axe", "Pick Off", it);
            Add(d, "unsetquickwand", "Unset quick wand", "Wand Off", it);
            Add(d, "untrap", "Untrap", "Untrap", ia);
            Add(d, "up", "Go up stairs", "Up", mv);
            Add(d, "version", "Version details", "Version", nf);
            Add(d, "versionshort", "Version", "Version", nf);
            Add(d, "history", "Game history", "History", nf);
            Add(d, "viewspell", "View spells", "Spellbook", mg);
            Add(d, "wait", "Wait", "Wait", mv);
            Add(d, "wear", "Wear", "Wear", it);
            Add(d, "wearall", "Wear several", "Wear All", it);
            Add(d, "whatdoes", "What does a key do", "What Does", nf);
            Add(d, "whatis", "What is a symbol", "What Is", nf);
            Add(d, "wield", "Wield weapon", "Wield", cb);
            Add(d, "wipe", "Wipe face", "Wipe", ia);
            Add(d, "unwield", "Unwield weapon", "Unwield", cb);
            Add(d, "yell", "Yell for companions", "Yell", ia);
            Add(d, "you", "You", "You", nf);
            Add(d, "zap", "Zap wand", "Zap", mg);
            Add(d, "zapquick", "Zap quick wand", "Zap Quick", mg);
            Add(d, "zoomnormal", "Reset zoom", "Zoom 1:1", ui);
            Add(d, "zoomin", "Zoom in", "Zoom +", ui);
            Add(d, "zoomout", "Zoom out", "Zoom -", ui);
            Add(d, "zoommini", "Minimap", "Minimap", ui);
            Add(d, "zoomhalf", "Zoom to half", "Zoom 1:2", ui);
            Add(d, "viewpet", "View pet", "Pet", nf);

            Add(d, "crashtest", "Crash test", "Crash", db);
            Add(d, "levelchange", "Level change", "Level", db);
            Add(d, "polyself", "Polymorph self", "Polymorph", db);
            Add(d, "seenv", "Seen vectors", "Seen Vecs", db);
            Add(d, "stats", "Memory statistics", "Stats", db);
            Add(d, "timeout", "Timeout queue", "Timeouts", db);
            Add(d, "vanquished", "Vanquished monsters", "Vanquish", db);
            Add(d, "vision", "Vision array", "Vision", db);
            Add(d, "wizbury", "Bury objects", "Bury", db);
            Add(d, "wizdebug", "Debug command", "Debug", db);
            Add(d, "wizdeleteitem", "Delete item", "Del. Item", db);
            Add(d, "wizdetect", "Reveal", "Reveal", db);
            Add(d, "wizgenesis", "Genesis", "Genesis", db);
            Add(d, "wizidentify", "Identify all", "Identify", db);
            Add(d, "wizintrinsic", "Set intrinsic", "Intrinsic", db);
            Add(d, "wizlevelport", "Level teleport", "Levelport", db);
            Add(d, "wizlightsources", "Light sources", "Lights", db);
            Add(d, "wizdumplog", "Write dumplog", "Dumplog", db);
            Add(d, "wizmakemap", "Recreate level", "Remake", db);
            Add(d, "wizmap", "Map level", "Map", db);
            Add(d, "wizcrown", "Crown", "Crown", db);
            Add(d, "wizfiles", "Browse files", "Files", db);
            Add(d, "wizrumorcheck", "Check rumors", "Rumors", db);
            Add(d, "wizsmell", "Smell monster", "Smell", db);
            Add(d, "wizwhere", "Special level locations", "Where", db);
            Add(d, "wizwish", "Wish", "Wish", db);
            Add(d, "wmode", "Wall modes", "Wall Mode", db);
            return d;
        }

        private static Dictionary<string, CommandText> BuildSpecialKeys()
        {
            Dictionary<string, CommandText> d = new Dictionary<string, CommandText>(StringComparer.Ordinal);
            GHKeyBindingCategory mv = GHKeyBindingCategory.Movement;
            GHKeyBindingCategory cb = GHKeyBindingCategory.Combat;
            GHKeyBindingCategory it = GHKeyBindingCategory.Items;
            GHKeyBindingCategory nf = GHKeyBindingCategory.Info;
            GHKeyBindingCategory gm = GHKeyBindingCategory.Game;
            GHKeyBindingCategory ui = GHKeyBindingCategory.Interface;

            Add(d, "repeat", "Repeat last command", "Repeat", gm);
            Add(d, "repeat.alternate", "Repeat last command (alternate)", "Repeat", gm);
            Add(d, "reqmenu", "Request a menu (prefix)", "Menu", gm);
            Add(d, "run", "Run (prefix)", "Run", mv);
            Add(d, "run.numpad", "Run (prefix, number pad)", "Run", mv);
            Add(d, "rush", "Rush (prefix)", "Rush", mv);
            Add(d, "fight", "Fight (prefix)", "Fight", cb);
            Add(d, "fight.numpad", "Fight (prefix, number pad)", "Fight", cb);
            Add(d, "nopickup", "Move without picking up (prefix)", "No Pickup", mv);
            Add(d, "run.nopickup", "Run without picking up (prefix)", "Run No Pk", mv);
            Add(d, "doinv", "Inventory (number pad)", "Inventory", it);
            Add(d, "doseeworn", "Worn items (number pad)", "Worn", nf);
            Add(d, "redraw", "Redraw screen", "Redraw", ui);
            Add(d, "redraw.numpad", "Redraw screen (number pad)", "Redraw", ui);
            Add(d, "count", "Count (prefix)", "Count", gm);
            Add(d, "count2", "Count (prefix, alternate)", "Count", gm);
            Add(d, "getdir.self", "Yourself", "Self", mv);
            Add(d, "getdir.self2", "Yourself (alternate)", "Self", mv);
            Add(d, "getdir.help", "Direction help", "Help", ui);
            Add(d, "getpos.self", "Cursor to yourself", "Self", ui);
            Add(d, "getpos.pick", "Pick location", "Pick", ui);
            Add(d, "getpos.pick.quick", "Pick location quickly", "Pick Fast", ui);
            Add(d, "getpos.pick.once", "Pick location once", "Pick Once", ui);
            Add(d, "getpos.pick.verbose", "Pick location and describe", "Pick Desc", ui);
            Add(d, "getpos.valid", "Show valid locations", "Valid", ui);
            Add(d, "getpos.autodescribe", "Toggle autodescribe", "Describe", ui);
            Add(d, "getpos.mon.next", "Next monster", "Monster", ui);
            Add(d, "getpos.mon.prev", "Previous monster", "Monster", ui);
            Add(d, "getpos.obj.next", "Next object", "Object", ui);
            Add(d, "getpos.obj.prev", "Previous object", "Object", ui);
            Add(d, "getpos.door.next", "Next door", "Door", ui);
            Add(d, "getpos.door.prev", "Previous door", "Door", ui);
            Add(d, "getpos.unexplored.next", "Next unexplored location", "Unexpl.", ui);
            Add(d, "getpos.unexplored.prev", "Previous unexplored location", "Unexpl.", ui);
            Add(d, "getpos.valid.next", "Next valid location", "Valid", ui);
            Add(d, "getpos.valid.prev", "Previous valid location", "Valid", ui);
            Add(d, "getpos.all.next", "Next interesting thing", "Anything", ui);
            Add(d, "getpos.all.prev", "Previous interesting thing", "Anything", ui);
            Add(d, "getpos.help", "Location help", "Help", ui);
            Add(d, "getpos.filter", "Limit to view", "Filter", ui);
            Add(d, "getpos.moveskip", "Toggle skipping", "Skip", ui);
            Add(d, "getpos.menu", "Location menu", "Menu", ui);
            return d;
        }

        /* ---------- Commands ---------- */

        /* A command's name as the screen lists it, or a macro's name; the engine name for a command the table does not
           know */
        public static string DisplayName(string commandName)
        {
            if (GHMacro.IsMacroName(commandName))
                return MacroDisplayName(commandName, Macros);
            CommandText t;
            if (commandName != null && _commands.TryGetValue(commandName, out t))
                return t.DisplayName;
            return commandName ?? "";
        }

        /* The name on a keycap; a macro has only the name the player gave it, which can be longer than
           MaxShortNameLength */
        public static string ShortName(string commandName)
        {
            if (GHMacro.IsMacroName(commandName))
                return MacroDisplayName(commandName, Macros);
            CommandText t;
            if (commandName != null && _commands.TryGetValue(commandName, out t))
                return t.ShortName;
            return commandName ?? "";
        }

        public static bool HasDisplayName(string commandName)
        {
            return commandName != null && _commands.ContainsKey(commandName);
        }

        /* A command's category; Debug for wizard-mode commands, Other for unknown ones */
        public static GHKeyBindingCategory Category(GHCatalogCommand command)
        {
            if (command == null)
                return GHKeyBindingCategory.Other;
            if (command.IsWizardMode)
                return GHKeyBindingCategory.Debug;
            CommandText t;
            return _commands.TryGetValue(command.Name, out t) ? t.Category : GHKeyBindingCategory.Other;
        }

        public static GHKeyBindingCategory Category(string commandName)
        {
            if (GHMacro.IsMacroName(commandName))
                return GHKeyBindingCategory.Macros;
            CommandText t;
            return commandName != null && _commands.TryGetValue(commandName, out t) ? t.Category : GHKeyBindingCategory.Other;
        }

        /* Whether the screen offers the command: not CMD_NOT_AVAILABLE or CASUALMODECMD, and not shell, suspend or
           deletesavedgame */
        public static bool IsOffered(GHCatalogCommand command)
        {
            if (command == null || command.IsNotAvailable || command.IsCasualMode)
                return false;
            return Array.IndexOf(_notOffered, command.Name) < 0;
        }

        public static string CategoryDisplayName(GHKeyBindingCategory category)
        {
            switch (category)
            {
            case GHKeyBindingCategory.Movement: return "Movement";
            case GHKeyBindingCategory.Combat: return "Combat";
            case GHKeyBindingCategory.Items: return "Items";
            case GHKeyBindingCategory.Magic: return "Magic";
            case GHKeyBindingCategory.Interaction: return "Interaction";
            case GHKeyBindingCategory.Info: return "Info";
            case GHKeyBindingCategory.Game: return "Game";
            case GHKeyBindingCategory.Interface: return "Interface";
            case GHKeyBindingCategory.Macros: return "Macros";
            case GHKeyBindingCategory.Debug: return "Debug";
            default: return "Other";
            }
        }

        /* ---------- Special keys ---------- */

        public static string SpecialKeyDisplayName(string name)
        {
            CommandText t;
            if (name != null && _specialKeys.TryGetValue(name, out t))
                return t.DisplayName;
            return name ?? "";
        }

        public static string SpecialKeyShortName(string name)
        {
            CommandText t;
            if (name != null && _specialKeys.TryGetValue(name, out t))
                return t.ShortName;
            return name ?? "";
        }

        public static GHKeyBindingCategory SpecialKeyCategory(string name)
        {
            CommandText t;
            if (name != null && _specialKeys.TryGetValue(name, out t))
                return t.Category;
            return GHKeyBindingCategory.Other;
        }

        /* ---------- Movement and interface actions ---------- */

        public static string DirectionName(GHMoveDir dir)
        {
            switch (dir)
            {
            case GHMoveDir.W: return "west";
            case GHMoveDir.NW: return "north-west";
            case GHMoveDir.N: return "north";
            case GHMoveDir.NE: return "north-east";
            case GHMoveDir.E: return "east";
            case GHMoveDir.SE: return "south-east";
            case GHMoveDir.S: return "south";
            case GHMoveDir.SW: return "south-west";
            case GHMoveDir.Up: return "up";
            case GHMoveDir.Down: return "down";
            default: return "";
            }
        }

        /* "Move north", "Move far north", "Run north", "Go up", "Go down" */
        public static string MoveDisplayName(GHMoveDir dir, GHMoveMode mode)
        {
            if (dir == GHMoveDir.Up)
                return "Go up";
            if (dir == GHMoveDir.Down)
                return "Go down";
            switch (mode)
            {
            case GHMoveMode.Far: return "Move far " + DirectionName(dir);
            case GHMoveMode.Run: return "Run " + DirectionName(dir);
            default: return "Move " + DirectionName(dir);
            }
        }

        public static string GuiDisplayName(GHGuiAction action)
        {
            switch (action)
            {
            case GHGuiAction.GameMenu: return "Game menu";
            case GHGuiAction.ZoomIn: return "Zoom in";
            case GHGuiAction.ZoomOut: return "Zoom out";
            case GHGuiAction.ZoomReset: return "Reset zoom";
            case GHGuiAction.Minimap: return "Minimap";
            case GHGuiAction.ZoomInFine: return "Zoom in a little";
            case GHGuiAction.ZoomOutFine: return "Zoom out a little";
            default: return "";
            }
        }

        /* The name of any action: a command, special key or macro, a movement, an interface action, a key code or nothing */
        public static string ActionDisplayName(GHKeyTarget action, bool mac)
        {
            switch (action.Kind)
            {
            case GHKeyTargetKind.Name:
                if (_specialKeys.ContainsKey(action.Name ?? ""))
                    return SpecialKeyDisplayName(action.Name);
                return DisplayName(action.Name);
            case GHKeyTargetKind.Move:
                return MoveDisplayName(action.Dir, action.Mode);
            case GHKeyTargetKind.Gui:
                return GuiDisplayName(action.Gui);
            case GHKeyTargetKind.Key:
                return "Send " + KeyPhrase(action.Byte, mac);
            case GHKeyTargetKind.Nothing:
                return "Nothing";
            default:
                return "";
            }
        }

        /* "key Alt+!" for a key code: the key that types the byte, or the decimal code when no key does */
        public static string KeyPhrase(int code, bool mac)
        {
            GHKeyIdentity id = GHKeyIdentity.FromClassicByte(code);
            string text = id.IsEmpty ? code.ToString(CultureInfo.InvariantCulture) : KeyDisplayText(id, mac);
            return "key " + text;
        }

        /* The keycap name of an interface action, at most MaxShortNameLength characters */
        public static string GuiShortName(GHGuiAction action)
        {
            switch (action)
            {
            case GHGuiAction.GameMenu: return "Menu";
            case GHGuiAction.ZoomIn: return "Zoom +";
            case GHGuiAction.ZoomOut: return "Zoom -";
            case GHGuiAction.ZoomReset: return "Zoom 1:1";
            case GHGuiAction.Minimap: return "Minimap";
            case GHGuiAction.ZoomInFine: return "Fine +";
            case GHGuiAction.ZoomOutFine: return "Fine -";
            default: return "";
            }
        }

        /* "N", "NW", ...; "Up" and "Down" */
        public static string DirectionAbbreviation(GHMoveDir dir)
        {
            switch (dir)
            {
            case GHMoveDir.W: return "W";
            case GHMoveDir.NW: return "NW";
            case GHMoveDir.N: return "N";
            case GHMoveDir.NE: return "NE";
            case GHMoveDir.E: return "E";
            case GHMoveDir.SE: return "SE";
            case GHMoveDir.S: return "S";
            case GHMoveDir.SW: return "SW";
            case GHMoveDir.Up: return "Up";
            case GHMoveDir.Down: return "Down";
            default: return "";
            }
        }

        /* "Move N", "Far NW", "Run SE", "Go Up", "Go Down" */
        public static string MoveShortName(GHMoveDir dir, GHMoveMode mode)
        {
            if (dir == GHMoveDir.Up)
                return "Go Up";
            if (dir == GHMoveDir.Down)
                return "Go Down";
            switch (mode)
            {
            case GHMoveMode.Far: return "Far " + DirectionAbbreviation(dir);
            case GHMoveMode.Run: return "Run " + DirectionAbbreviation(dir);
            default: return "Move " + DirectionAbbreviation(dir);
            }
        }

        /* The longest keycap name of the commands, special keys and actions the screen shows, except the player's macros */
        public const int MaxShortNameLength = 9;

        /* The keycap name of any action; a key code is shown as the key itself, such as "+" for a keypad operator */
        public static string ActionShortName(GHKeyTarget action, bool mac)
        {
            switch (action.Kind)
            {
            case GHKeyTargetKind.Name:
                if (_specialKeys.ContainsKey(action.Name ?? ""))
                    return SpecialKeyShortName(action.Name);
                return ShortName(action.Name);
            case GHKeyTargetKind.Move:
                return MoveShortName(action.Dir, action.Mode);
            case GHKeyTargetKind.Gui:
                return GuiShortName(action.Gui);
            case GHKeyTargetKind.Key:
                {
                    GHKeyIdentity id = GHKeyIdentity.FromClassicByte(action.Byte);
                    return id.IsEmpty ? action.Byte.ToString(CultureInfo.InvariantCulture) : KeyDisplayText(id, mac);
                }
            default:
                return ActionDisplayName(action, mac);
            }
        }

        /* The category of any action; for a name, a special key's own category or the command's (Debug for a wizard-mode
           command of the catalog) */
        public static GHKeyBindingCategory ActionCategory(GHKeyTarget action, GHKeyBindingCatalog catalog)
        {
            switch (action.Kind)
            {
            case GHKeyTargetKind.Name:
                if (_specialKeys.ContainsKey(action.Name ?? ""))
                    return SpecialKeyCategory(action.Name);
                if (catalog != null)
                {
                    GHCatalogCommand c = catalog.GetCommand(action.Name);
                    if (c != null)
                        return Category(c);
                }
                return Category(action.Name);
            case GHKeyTargetKind.Move:
                return GHKeyBindingCategory.Movement;
            case GHKeyTargetKind.Gui:
                return GHKeyBindingCategory.Interface;
            default:
                return GHKeyBindingCategory.Other;
            }
        }

        /* ---------- Keys ---------- */

        /* A key as the screen writes it: "F5", "Shift+F5", "Ctrl+Shift+W", "Alt+W", "Alt+Shift+W", "w", "W", "?"; a
           letter with a modifier is written in upper case with Shift named; "Option" instead of "Alt" on a Mac */
        public static string KeyDisplayText(GHKeyIdentity id, bool mac)
        {
            if (id.IsEmpty)
                return "";
            string alt = mac ? "Option" : "Alt";
            StringBuilder sb = new StringBuilder();

            if (id.NamedKey != GHNamedKey.None)
            {
                if ((id.Modifiers & GHKeyModifiers.Ctrl) != 0)
                    sb.Append("Ctrl+");
                if ((id.Modifiers & GHKeyModifiers.Alt) != 0)
                    sb.Append(alt).Append('+');
                if ((id.Modifiers & GHKeyModifiers.Shift) != 0)
                    sb.Append("Shift+");
                sb.Append(NamedKeyDisplayText(id.NamedKey));
                return sb.ToString();
            }

            int cp = id.CodePoint;
            bool ctrl = (id.Modifiers & GHKeyModifiers.Ctrl) != 0;
            bool altHeld = (id.Modifiers & GHKeyModifiers.Alt) != 0;
            bool shift = (id.Modifiers & GHKeyModifiers.Shift) != 0;
            if (!ctrl && !altHeld && !shift)
                return CharacterDisplayText(cp);

            bool isLetter = (cp >= 'a' && cp <= 'z') || (cp >= 'A' && cp <= 'Z');
            if (isLetter && cp >= 'A' && cp <= 'Z')
                shift = true;
            if (ctrl)
                sb.Append("Ctrl+");
            if (altHeld)
                sb.Append(alt).Append('+');
            if (shift && isLetter)
                sb.Append("Shift+");
            if (isLetter)
                sb.Append(char.ToUpperInvariant((char)cp));
            else
                sb.Append(CharacterDisplayText(cp));
            return sb.ToString();
        }

        /* The text of a classic byte's key; the three-digit code for a byte no key produces */
        public static string ClassicKeyDisplayText(int b, bool mac)
        {
            GHKeyIdentity id = GHKeyIdentity.FromClassicByte(b);
            if (id.IsEmpty)
                return b.ToString("D3", CultureInfo.InvariantCulture);
            return KeyDisplayText(id, mac);
        }

        private static string CharacterDisplayText(int cp)
        {
            switch (cp)
            {
            case 8: return "Backspace";
            case 9: return "Tab";
            case 13: return "Enter";
            case 27: return "Esc";
            case 32: return "Space";
            default:
                break;
            }
            if (cp < 0x20 || cp == 0x7F || (cp >= 0x80 && cp < 0xA0) || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
                return "U+" + cp.ToString("X4", CultureInfo.InvariantCulture);
            return char.ConvertFromUtf32(cp);
        }

        public static string NamedKeyDisplayText(GHNamedKey key)
        {
            if (key >= GHNamedKey.F1 && key <= GHNamedKey.F24)
                return "F" + (1 + (key - GHNamedKey.F1)).ToString(CultureInfo.InvariantCulture);
            if (key >= GHNamedKey.Kp0 && key <= GHNamedKey.Kp9)
                return "Num " + (key - GHNamedKey.Kp0).ToString(CultureInfo.InvariantCulture);
            switch (key)
            {
            case GHNamedKey.Insert: return "Insert";
            case GHNamedKey.Delete: return "Delete";
            case GHNamedKey.Home: return "Home";
            case GHNamedKey.End: return "End";
            case GHNamedKey.PageUp: return "Page Up";
            case GHNamedKey.PageDown: return "Page Down";
            case GHNamedKey.Up: return "Up";
            case GHNamedKey.Down: return "Down";
            case GHNamedKey.Left: return "Left";
            case GHNamedKey.Right: return "Right";
            case GHNamedKey.KpDecimal: return "Num .";
            case GHNamedKey.KpDivide: return "Num /";
            case GHNamedKey.KpMultiply: return "Num *";
            case GHNamedKey.KpSubtract: return "Num -";
            case GHNamedKey.KpAdd: return "Num +";
            case GHNamedKey.KpEnter: return "Num Enter";
            case GHNamedKey.Pause: return "Pause";
            case GHNamedKey.ScrollLock: return "Scroll Lock";
            case GHNamedKey.PrintScreen: return "Print Screen";
            case GHNamedKey.Menu: return "Menu";
            case GHNamedKey.UpLeft: return "Up-Left";
            case GHNamedKey.UpRight: return "Up-Right";
            case GHNamedKey.DownLeft: return "Down-Left";
            case GHNamedKey.DownRight: return "Down-Right";
            default: return "";
            }
        }
    }
}
