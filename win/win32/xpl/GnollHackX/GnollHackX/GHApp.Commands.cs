using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
#endif

namespace GnollHackX
{
    /* Commands and their input: the key-to-command map, the shortcut and command buttons, their descriptions and
       defaults, and the controller command pickers built from them */
    public static partial class GHApp
    {
        private static KeyMap[] _tempKeyMapArray = new KeyMap[256];

        private static KeyMap[] _keyMapArray = new KeyMap[256];

        private static KeyMap[] KeyMapArray { get { return Interlocked.CompareExchange(ref _keyMapArray, null, null); } set { Interlocked.Exchange(ref _keyMapArray, value); } }

        public static int MapCommand(int c)
        {
            if (c <= 0 || c >= 256)
                return c;

            KeyMap[] arr = KeyMapArray;
            if (arr[c].MappedCommand == 0)
                return c;
            else
                return arr[c].MappedCommand;
        }

        public static void ReadCommands(int customKeyBindingsRead)
        {
            IGnollHackService gnollHackService = GnollHackService;
            if (gnollHackService != null)
            {
                if (customKeyBindingsRead == 0)
                {
                    /* Set function pointers, initialize mapped command */
                    for (int i = 1; i < 256; i++)
                    {
                        IntPtr ptr = gnollHackService.GetCommandFunctionPointer(i);
                        _tempKeyMapArray[i].FunctionPointer = ptr;
                        _tempKeyMapArray[i].MappedCommand = 0;
                    }
                }
                else
                {
                    for (int i = 1; i < 256; i++)
                    {
                        bool wasFound = false;
                        IntPtr origPtr = _tempKeyMapArray[i].FunctionPointer; /* We need to look for this original one */
                        if (origPtr != IntPtr.Zero)
                        {
                            /* Find the corresponding function pointer, and set mapped command to i */
                            for (int j = 1; j < 256; j++)
                            {
                                IntPtr curPtr = gnollHackService.GetCommandFunctionPointer(j);
                                if (curPtr != IntPtr.Zero && curPtr == origPtr
                                    && (_tempKeyMapArray[i].MappedCommand == 0
                                        || i == j
                                        || ((j >= 32 && j < 128) && !(_tempKeyMapArray[i].MappedCommand >= 32 && _tempKeyMapArray[i].MappedCommand < 128))
                                        ))
                                {
                                    _tempKeyMapArray[i].MappedCommand = j;
                                    wasFound = true;
                                    //break;
                                }
                            }
                        }
                        /* This is a new command not present earlier, so we map it to where it is, if that key is free */
                        /* Since these are not used by the GUI in buttons (GUI uses only the ones present in the original bindings so that the commands in fact work), this does not do much anything */
                        if (!wasFound && origPtr == IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    /* These are old commands that are not found in new bindings; we map them where they are if there is no other mapped command overriding them */
                    /* This obviously does not cause the old command to executed but at least does something when the key is pressed */
                    for (int i = 1; i < 256; i++)
                    {
                        if (_tempKeyMapArray[i].MappedCommand == 0 && _tempKeyMapArray[i].FunctionPointer != IntPtr.Zero)
                        {
                            _tempKeyMapArray[i].MappedCommand = i;
                        }
                    }

                    _tempKeyMapArray = Interlocked.Exchange(ref _keyMapArray, _tempKeyMapArray);
                }
            }
        }

        public static List<SelectableShortcutButton> GetSimpleShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetSimpleBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetSimpleBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 6; i++)
            {
                string keystr = "SimpleUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, true).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullShortcutButtonsToAllocate()
        {
            List<SelectableShortcutButton> barlist = GetFullBarButtons();
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(defCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                {
                    if (!barlist.Contains(SelectableShortcutButtons[listselidx]))
                        list.Add(SelectableShortcutButtons[listselidx]);
                }
            }
            return list;
        }

        public static List<SelectableShortcutButton> GetFullBarButtons()
        {
            List<SelectableShortcutButton> list = new List<SelectableShortcutButton>();
            for (int i = 0; i < 13; i++)
            {
                string keystr = "FullUILayoutCommandButton" + (i + 1);
                int defCmd = GHApp.DefaultShortcutButton(0, i, false).GHCommand;
                int savedCmd = Preferences.Get(keystr, defCmd);
                int listselidx = GHApp.SelectableShortcutButtonIndexInList(savedCmd, defCmd);
                if (listselidx >= 0 && listselidx < SelectableShortcutButtons.Count)
                    list.Add(SelectableShortcutButtons[listselidx]);
            }
            return list;
        }

        public static readonly List<SelectableShortcutButton> SelectableShortcutButtons = new List<SelectableShortcutButton>()
        {
            new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png"),
            new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png"),
            new SelectableShortcutButton("Cast Quick Spell", "Cast Quick", (char)26, false, true, 0, AppResourceName + ".Assets.UI.quickcast.png"),
            new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png"),
            new SelectableShortcutButton("Drink Potion", "Drink", 'q', false, false, 0, AppResourceName + ".Assets.UI.quaff.png"),
            new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png"),
            new SelectableShortcutButton("Drop Item Types", "Drop Types", 'D', false, false, 0, AppResourceName + ".Assets.UI.droptypes.png"),
            new SelectableShortcutButton("Eat", "Eat", 'e', false, false, 0, AppResourceName + ".Assets.UI.eat.png"),
            new SelectableShortcutButton("Engrave", "Engrave", 'E', false, false, 0, AppResourceName + ".Assets.UI.engrave.png"),
            new SelectableShortcutButton("Engrave Quick", "Engrave!", 'E', false, true, 0, AppResourceName + ".Assets.UI.engravequick.png"),
            new SelectableShortcutButton("Examine Item", "Examine", 'x', false, true, 0, AppResourceName + ".Assets.UI.examine.png"),
            new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png"),
            new SelectableShortcutButton("Force Fight", "Fight", 'F', false, false, 0, AppResourceName + ".Assets.UI.fight.png"),
            new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png"),
            new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png"),
            new SelectableShortcutButton("Loot", "Loot", 'l', false, true, 0, AppResourceName + ".Assets.UI.loot.png"),
            new SelectableShortcutButton("Monster Ability", "Monster", 'M', false, true, 0, AppResourceName + ".Assets.UI.monster.png"),
            new SelectableShortcutButton("Pick-axe", "Pick-axe", 'X', false, true, 0, AppResourceName + ".Assets.UI.pickaxe.png"),
            new SelectableShortcutButton("Polearm", "Polearm", 'P', false, true, 0, AppResourceName + ".Assets.UI.polearm.png"),
            new SelectableShortcutButton("Pray", "Pray", 'p', false, true, 0, AppResourceName + ".Assets.UI.pray.png"),
            new SelectableShortcutButton("Read", "Read", 'r', false, false, 0, AppResourceName + ".Assets.UI.read.png"),
            new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png"),
            new SelectableShortcutButton("Rest", "Rest", '\0', false, false, -103, AppResourceName + ".Assets.UI.rest.png"),
            new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png"),
            new SelectableShortcutButton("Search 20 Times", "Search 20", '\0', false, false, -102, AppResourceName + ".Assets.UI.search20.png"),
            new SelectableShortcutButton("Set Quick Spell", "Quick Spell", (char)4, false, true, 0, AppResourceName + ".Assets.UI.quickset.png"),
            new SelectableShortcutButton("Spell Effects", "Effects", 'Z', false, true, 0, AppResourceName + ".Assets.UI.effects.png"),
            new SelectableShortcutButton("Swap Handedness", "Handedness", 'h', false, true, 0, AppResourceName + ".Assets.UI.handedness.png"),
            new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png"),
            new SelectableShortcutButton("Teleport", "Teleport", 't', true, false, 0, AppResourceName + ".Assets.UI.teleport.png"),
            new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png"),
            new SelectableShortcutButton("Travel", "Travel", '_', false, false, 0, AppResourceName + ".Assets.UI.travel.png"),
            new SelectableShortcutButton("Two-Weapon Fighting", "2-Weapon", 'x', true, false, 0, AppResourceName + ".Assets.UI.twoweap.png"),
            new SelectableShortcutButton("Untrap", "Untrap", 'u', false, true, 0, AppResourceName + ".Assets.UI.untrap.png"),
            new SelectableShortcutButton("Unwield Weapon", "Unwield", '\0', false, false, GHUtils.Meta(5), AppResourceName + ".Assets.UI.unwield.png"),
            new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png"),
            new SelectableShortcutButton("Wield Weapon", "Wield", 'w', false, false, 0, AppResourceName + ".Assets.UI.wield.png"),
            new SelectableShortcutButton("Yell for Companions", "Yell", 'y', false, true, 0, AppResourceName + ".Assets.UI.yell.png"),
            new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png"),
            new SelectableShortcutButton("Zap Quick Wand", "Zap Quick", (char)27, false, true, 0, AppResourceName + ".Assets.UI.zapquick.png"),
        };

        /* What a command does, in a radial's hub: keyed by the unmapped GHCommand of the shortcut buttons and the More
           list; wizard-mode commands, Back to Game and Count have none */
        private static readonly Dictionary<int, string> _commandDescriptions = new Dictionary<int, string>()
        {
            { '#', "Type the name of any command" },
            { '%', "Choose several items and drop them" },
            { '.', "Wait for one turn, doing nothing" },
            { '<', "Climb up the stairs or ladder here" },
            { '>', "Go down the stairs or ladder here" },
            { '?', "Read help on the game and its commands" },
            { '@', "Turn automatic pickup on or off" },
            { '\'', "Point at a map symbol and see what it is" },
            { '/', "Point at something and see what it is" },
            { ':', "See what is on the floor here" },
            { '\\', "List the item types you have identified" },
            { '_', "Travel to a place you choose on the map" },
            { '}', "Describe your character" },
            { '+', "List your spells and their details" },
            { 'C', "Talk to or interact with someone nearby" },
            { 'D', "Drop all items of the types you choose" },
            { 'E', "Write in the dust or engrave on the floor" },
            { 'F', "Attack in a direction, even if nothing is seen" },
            { 'P', "Put on a ring, an amulet or another accessory" },
            { 'Q', "Choose the ammunition that Fire uses" },
            { 'R', "Remove a ring, an amulet or another accessory" },
            { 'S', "View your skills and advance them" },
            { 'T', "Take off one piece of armor" },
            { 'W', "Wear a piece of armor" },
            { 'X', "Prepare a spell from material components" },
            { 'Z', "Choose a spell from your spell list and cast it" },
            { 'a', "Use a tool or another item" },
            { 'c', "Close a door" },
            { 'e', "Eat something" },
            { 'f', "Shoot or throw what is in your quiver" },
            { 'i', "Show your inventory" },
            { 'o', "Open a door" },
            { 'p', "Pay your shopping bill" },
            { 'q', "Drink a potion or from a fountain" },
            { 'r', "Read a scroll or a spellbook" },
            { 's', "Search around you for traps and secret doors" },
            { 't', "Choose an item and throw it" },
            { 'w', "Wield a weapon or another item" },
            { 'x', "Swap your wielded and alternate weapons" },
            { 'z', "Choose a wand and zap it" },
            { -102, "Search around you 20 times" },
            { -103, "Rest until healed or something happens" },
            { GHUtils.Ctrl('a'), "Do your previous command again" },
            { GHUtils.Ctrl('d'), "Kick something in a direction" },
            { GHUtils.Ctrl('g'), "Dig down through the floor" },
            { GHUtils.Ctrl('o'), "Show a summary of the explored dungeon" },
            { GHUtils.Ctrl('s'), "Sit down" },
            { GHUtils.Ctrl('t'), "Teleport, if you can" },
            { GHUtils.Ctrl('x'), "Fight with a weapon in each hand, or stop" },
            { GHUtils.Meta(2), "Show your attributes" },
            { GHUtils.Meta(3), "List the challenges you have kept" },
            { GHUtils.Meta(4), "Choose the spell that Cast Quick casts" },
            { GHUtils.Meta(5), "Stop wielding your weapon" },
            { GHUtils.Meta(15), "Choose item types to stash automatically" },
            { GHUtils.Meta(27), "Zap your quick wand without choosing it" },
            { GHUtils.Meta('B'), "Break something" },
            { GHUtils.Meta('E'), "Engrave your preset text on the floor" },
            { GHUtils.Meta('I'), "Light or snuff out something" },
            { GHUtils.Meta('M'), "Use a monster ability of your current form" },
            { GHUtils.Meta('N'), "Name a monster or an item" },
            { GHUtils.Meta('P'), "Strike from a distance with a polearm or lance" },
            { GHUtils.Meta('R'), "Mount or dismount a saddled steed" },
            { GHUtils.Meta('T'), "Empty a container onto the floor" },
            { GHUtils.Meta('X'), "Dig with a pick-axe or another digging tool" },
            { GHUtils.Meta('Z'), "Pause, resume or end spell effects" },
            { GHUtils.Meta('c'), "List additional actions" },
            { GHUtils.Meta('d'), "Dip an item into something" },
            { GHUtils.Meta('e'), "Wipe off your face" },
            { GHUtils.Meta('f'), "Force open the lock of a box" },
            { GHUtils.Meta('g'), "List the monsters that are genocided" },
            { GHUtils.Meta('h'), "Swap which hand holds your weapon" },
            { GHUtils.Meta('i'), "Invoke an item's special powers" },
            { GHUtils.Meta('j'), "Jump to another place" },
            { GHUtils.Meta('k'), "List the monsters you have killed" },
            { GHUtils.Meta('l'), "Loot a box on the floor" },
            { GHUtils.Meta('o'), "Offer a sacrifice to the gods" },
            { GHUtils.Meta('p'), "Pray to the gods for help" },
            { GHUtils.Meta('r'), "Rub a lamp or a stone" },
            { GHUtils.Meta('t'), "Take off several pieces of armor" },
            { GHUtils.Meta('u'), "Disarm a trap or free something from one" },
            { GHUtils.Meta('w'), "Wear several pieces of armor" },
            { GHUtils.Meta('x'), "Examine an item closely" },
            { GHUtils.Meta('y'), "Call your companions to you" },
            { GHUtils.Meta('z'), "View your spells" },
        };

        /* A command's description, or null; Cast Quick names the game's quick spell */
        public static string GetCommandDescription(int ghCommand, GHGame game)
        {
            if (ghCommand == GHUtils.Meta(26))
            {
                string name = game?.QuickCastSpellName;
                return name != null ? "Cast your quick spell, " + name + ", without opening the spell list"
                    : "Cast your quick spell; set one with Quick Spell";
            }
            string description;
            return _commandDescriptions.TryGetValue(ghCommand, out description) ? description : null;
        }

        private static readonly SelectableShortcutButton _defInventory = new SelectableShortcutButton("Inventory", "Inventory", 'i', false, false, 0, AppResourceName + ".Assets.UI.inventory.png");
        private static readonly SelectableShortcutButton _defSearch = new SelectableShortcutButton("Search", "Search", 's', false, false, 0, AppResourceName + ".Assets.UI.search.png");
        private static readonly SelectableShortcutButton _defSwap = new SelectableShortcutButton("Swap Weapon", "Swap", 'x', false, false, 0, AppResourceName + ".Assets.UI.swap.png");
        private static readonly SelectableShortcutButton _defKick = new SelectableShortcutButton("Kick", "Kick", 'd', true, false, 0, AppResourceName + ".Assets.UI.kick.png");
        private static readonly SelectableShortcutButton _defCast = new SelectableShortcutButton("Cast Spell", "Cast", 'Z', false, false, 0, AppResourceName + ".Assets.UI.cast.png");
        private static readonly SelectableShortcutButton _defRepeat = new SelectableShortcutButton("Repeat", "Repeat", 'a', true, false, 0, AppResourceName + ".Assets.UI.repeat.png");

        private static readonly SelectableShortcutButton _defApply = new SelectableShortcutButton("Apply Item", "Apply", 'a', false, false, 0, AppResourceName + ".Assets.UI.apply.png");
        private static readonly SelectableShortcutButton _defChat = new SelectableShortcutButton("Chat", "Chat", 'C', false, false, 0, AppResourceName + ".Assets.UI.chat.png");
        private static readonly SelectableShortcutButton _defDrop = new SelectableShortcutButton("Drop Items", "Drop Items", '%', false, false, 0, AppResourceName + ".Assets.UI.dropmany.png");
        private static readonly SelectableShortcutButton _defFire = new SelectableShortcutButton("Fire Weapon", "Fire", 'f', false, false, 0, AppResourceName + ".Assets.UI.fire.png");
        private static readonly SelectableShortcutButton _defThrow = new SelectableShortcutButton("Throw", "Throw", 't', false, false, 0, AppResourceName + ".Assets.UI.throw.png");
        private static readonly SelectableShortcutButton _defWait = new SelectableShortcutButton("Wait", "Wait", '.', false, false, 0, AppResourceName + ".Assets.UI.wait.png");
        private static readonly SelectableShortcutButton _defZap = new SelectableShortcutButton("Zap Wand", "Zap", 'z', false, false, 0, AppResourceName + ".Assets.UI.zap.png");

        public static SelectableShortcutButton DefaultShortcutButton(int row, int column, bool issimple)
        {
            if (issimple)
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defSwap;
                    case 3:
                        return _defKick;
                    case 4:
                        return _defCast;
                    case 5:
                        return _defRepeat;
                }
            }
            else
            {
                switch (column)
                {
                    default:
                    case 0:
                        return _defInventory;
                    case 1:
                        return _defSearch;
                    case 2:
                        return _defWait;
                    case 3:
                        return _defDrop;
                    case 4:
                        return _defChat;
                    case 5:
                        return _defKick;
                    case 6:
                        return _defRepeat;
                    case 7:
                        return _defSwap;
                    case 8:
                        return _defFire;
                    case 9:
                        return _defThrow;
                    case 10:
                        return _defCast;
                    case 11:
                        return _defZap;
                    case 12:
                        return _defApply;
                }
            }
        }

        public static int SelectableShortcutButtonIndexInList(int cmd, int defcmd)
        {
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == cmd)
                    return i;
            }
            for (int i = 0; i < SelectableShortcutButtons.Count; i++)
            {
                SelectableShortcutButton button = SelectableShortcutButtons[i];
                if (button.GHCommand == defcmd)
                    return i;
            }
            return -1;
        }

        /* The grip picker's items: None (GHCommand 0), then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadGripCommandItems = CreateGamepadGripCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadGripCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(SelectableShortcutButtons.Count + 1);
            items.Add(new SelectableShortcutButton("None", "None", '\0', false, false, 0, null));
            items.AddRange(SelectableShortcutButtons);
            return items;
        }

        /* The index of cmd in GamepadGripCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadGripCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadGripCommandItems.Count; i++)
            {
                if (GamepadGripCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }

        /* By Role in a trigger picker; ResolveGamepadCommand replaces it before anything runs */
        public const int GamepadByRoleCommand = -106;

        /* The trigger pickers' items: None, By Role, then SelectableShortcutButtons */
        public static readonly List<SelectableShortcutButton> GamepadTriggerCommandItems = CreateGamepadTriggerCommandItems();

        private static List<SelectableShortcutButton> CreateGamepadTriggerCommandItems()
        {
            List<SelectableShortcutButton> items = new List<SelectableShortcutButton>(GamepadGripCommandItems);
            items.Insert(1, new SelectableShortcutButton("By Role", "By Role", '\0', false, false, GamepadByRoleCommand, AppResourceName + ".Assets.UI.you.png"));
            return items;
        }

        /* The index of cmd in GamepadTriggerCommandItems, else of defcmd, else 0 (None) */
        public static int GamepadTriggerCommandIndexInList(int cmd, int defcmd)
        {
            int i;
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == cmd)
                    return i;
            }
            for (i = 0; i < GamepadTriggerCommandItems.Count; i++)
            {
                if (GamepadTriggerCommandItems[i].GHCommand == defcmd)
                    return i;
            }
            return 0;
        }
    }

    public struct KeyMap
    {
        public int MappedCommand;
        public IntPtr FunctionPointer;
    }
}
