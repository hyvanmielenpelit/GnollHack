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
    /* Game controllers: availability, the grip and trigger commands, their preferences and migrations */
    public static partial class GHApp
    {
        private static int _gamepadGripL4Command = 0;

        private static int _gamepadGripL5Command = 0;

        private static int _gamepadGripR4Command = 0;

        private static int _gamepadGripR5Command = 0;

        /* A controller can be used: see GHGamepadService.IsAvailable; independent of the setting */
        public static bool IsGamepadAvailable { get { return GHGamepadService.IsAvailable; } }

        public static readonly GHGamepadButton[] GamepadGrips = { GHGamepadButton.L4, GHGamepadButton.L5, GHGamepadButton.R4, GHGamepadButton.R5 };

        /* Use Controller, Hide Command Bar, Hide Stone Buttons, Move Left Buttons, Hint Size, Play Style, Aim and Confirm,
           Facing Line, Grid While Turning, Initial Spells to Favorites, New Spells to Favorites, the grips, the trigger commands and
           the Quick radial slots from the preferences, each missing one at its default */
        public static void LoadGamepadSettings()
        {
            GamepadEnabled = Preferences.Get("GamepadEnabled", true);
            GamepadHideCommandBar = Preferences.Get("GamepadHideCommandBar", true);
            GamepadHideStoneButtons = Preferences.Get("GamepadHideStoneButtons", true);
            GamepadMoveLeftButtons = Preferences.Get("GamepadMoveLeftButtons", true);
            GamepadHintScale = Preferences.Get("GamepadHintScale", 1.0f);
            GamepadControlStyle = Preferences.Get("GamepadControlStyle", (int)GHGamepadControlStyle.Facing) == (int)GHGamepadControlStyle.Facing
                ? GHGamepadControlStyle.Facing : GHGamepadControlStyle.Standard;
            GamepadAimAndConfirm = Preferences.Get("GamepadAimAndConfirm", false);
            GamepadFacingLine = Preferences.Get("GamepadFacingLine", false);
            GamepadTurnGrid = Preferences.Get("GamepadTurnGrid", true);
            SpellFavoritesAutoAdd = Preferences.Get("GamepadSpellHotbarAutoAdd", true);
            SpellFavoritesInitialAdd = Preferences.Get("SpellFavoritesInitialAdd", true);
            MigrateGamepadDefaultCommands();
            MigrateGamepadGripDefaultsToNone();
            foreach (GHGamepadButton grip in GamepadGrips)
                SetGamepadGripCommand(grip, Preferences.Get(GamepadGripPreferenceKey(grip), DefaultGamepadGripCommand(grip)));
            foreach (GHGamepadButton trigger in GamepadTriggers)
            {
                int slot;
                for (slot = 0; slot < GamepadTriggerSlotCount; slot++)
                    SetGamepadTriggerSlotCommand(trigger, slot, Preferences.Get(GamepadTriggerSlotPreferenceKey(trigger, slot), DefaultGamepadTriggerSlotCommand(trigger, slot)));
                MigrateGamepadTriggerPreference(trigger);
                if (trigger == GHGamepadButton.RT)
                    MigrateGamepadRightTriggerByRole();
                SetGamepadTriggerCommand(trigger, Preferences.Get(GamepadTriggerPreferenceKey(trigger), DefaultGamepadTriggerCommand(trigger)));
                SetGamepadTriggerSecondaryCommand(trigger, Preferences.Get(GamepadTriggerSecondaryPreferenceKey(trigger), DefaultGamepadTriggerSecondaryCommand(trigger)));
            }
        }

        /* Switches the Facing style's line from the hero on or off, and stores the choice */
        public static void ToggleGamepadFacingLine()
        {
            bool on = !GamepadFacingLine;
            GamepadFacingLine = on;
            Preferences.Set("GamepadFacingLine", on);
        }

        /* Once: a grip or Quick radial slot still saved at its old default takes the current one; other choices stay */
        private static void MigrateGamepadDefaultCommands()
        {
            const string migratedKey = "GamepadDefaultCommandsMigrated";
            if (Preferences.ContainsKey(migratedKey))
                return;
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L4), 'a');
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L5), 'Z');
            foreach (GHGamepadButton trigger in GamepadTriggers)
            {
                int slot;
                for (slot = 0; slot < GamepadTriggerSlotCount; slot++)
                    RemoveGamepadPreferenceIfEqual(GamepadTriggerSlotPreferenceKey(trigger, slot), OldDefaultGamepadTriggerSlotCommand(trigger, slot));
            }
            Preferences.Set(migratedKey, true);
        }

        /* Once: a grip still stored at its earlier default (L4 Pick-axe, L5 Polearm, R4 Cast Quick, R5 Zap Quick) takes the
           current default, None; other choices stay */
        private static void MigrateGamepadGripDefaultsToNone()
        {
            const string migratedKey = "GamepadGripDefaultsNoneMigrated";
            if (Preferences.ContainsKey(migratedKey))
                return;
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L4), GHUtils.Meta('X'));
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.L5), GHUtils.Meta('P'));
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.R4), GHUtils.Meta(26));
            RemoveGamepadPreferenceIfEqual(GamepadGripPreferenceKey(GHGamepadButton.R5), GHUtils.Meta(27));
            Preferences.Set(migratedKey, true);
        }

        private static void RemoveGamepadPreferenceIfEqual(string key, int value)
        {
            if (Preferences.ContainsKey(key) && Preferences.Get(key, 0) == value)
                Preferences.Remove(key);
        }

        /* Earlier builds stored the quick-action slot a trigger ran; that slot's command becomes the trigger's own */
        private static void MigrateGamepadTriggerPreference(GHGamepadButton trigger)
        {
            string oldKey = "GamepadTrigger" + trigger.ToString() + "Assigned";
            if (!Preferences.ContainsKey(oldKey))
                return;
            int slot = Preferences.Get(oldKey, -1);
            string key = GamepadTriggerPreferenceKey(trigger);
            if (IsGamepadTriggerSlot(trigger, slot) && !Preferences.ContainsKey(key))
            {
                Preferences.Set(key, Preferences.Get(GamepadTriggerSlotPreferenceKey(trigger, slot), OldDefaultGamepadTriggerSlotCommand(trigger, slot)));
            }
            Preferences.Remove(oldKey);
        }

        /* Once: R2 still saved as Fire, its earlier default, takes By Role */
        private static void MigrateGamepadRightTriggerByRole()
        {
            const string migratedKey = "GamepadTriggerRTByRoleMigrated";
            if (Preferences.ContainsKey(migratedKey))
                return;
            RemoveGamepadPreferenceIfEqual(GamepadTriggerPreferenceKey(GHGamepadButton.RT), 'f');
            Preferences.Set(migratedKey, true);
        }

        /* The slot's default in those builds; R2 differed only in slot 1, which was Fire */
        private static int OldDefaultGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (trigger == GHGamepadButton.LT)
                return _oldDefaultGamepadLTSlots[slot];
            return slot == 0 ? 'f' : DefaultGamepadTriggerSlotCommand(trigger, slot);
        }

        public static string GamepadGripPreferenceKey(GHGamepadButton grip)
        {
            return "GamepadGrip" + grip.ToString() + "Command";
        }

        /* Every grip runs no command (None) until the player sets one */
        public static int DefaultGamepadGripCommand(GHGamepadButton grip)
        {
            return 0;
        }

        /* The GHCommand bound to a grip; 0 is None */
        public static int GetGamepadGripCommand(GHGamepadButton grip)
        {
            switch (grip)
            {
                case GHGamepadButton.L4:
                    return Interlocked.CompareExchange(ref _gamepadGripL4Command, 0, 0);
                case GHGamepadButton.L5:
                    return Interlocked.CompareExchange(ref _gamepadGripL5Command, 0, 0);
                case GHGamepadButton.R4:
                    return Interlocked.CompareExchange(ref _gamepadGripR4Command, 0, 0);
                case GHGamepadButton.R5:
                    return Interlocked.CompareExchange(ref _gamepadGripR5Command, 0, 0);
                default:
                    return 0;
            }
        }

        /* A command not in GamepadGripCommandItems falls back to the grip's default */
        public static void SetGamepadGripCommand(GHGamepadButton grip, int command)
        {
            int index = GamepadGripCommandIndexInList(command, DefaultGamepadGripCommand(grip));
            int value = GamepadGripCommandItems[index].GHCommand;
            switch (grip)
            {
                case GHGamepadButton.L4:
                    Interlocked.Exchange(ref _gamepadGripL4Command, value);
                    break;
                case GHGamepadButton.L5:
                    Interlocked.Exchange(ref _gamepadGripL5Command, value);
                    break;
                case GHGamepadButton.R4:
                    Interlocked.Exchange(ref _gamepadGripR4Command, value);
                    break;
                case GHGamepadButton.R5:
                    Interlocked.Exchange(ref _gamepadGripR5Command, value);
                    break;
                default:
                    break;
            }
        }

        /* L2 and R2 each run a SelectableShortcutButton.GHCommand (0 is None, GamepadByRoleCommand is By Role) when
           pressed alone, and open a Quick radial of GamepadTriggerSlotCount slots of such commands */
        public const int GamepadTriggerSlotCount = 8;
        public static readonly GHGamepadButton[] GamepadTriggers = { GHGamepadButton.LT, GHGamepadButton.RT };

        /* L2's Quick radial: Apply, Drop Items, Drop Types, Pray, Yell, Engrave, Pick-axe, Polearm */
        private static readonly int[] _defaultGamepadLTSlots = { 'a', '%', 'D', GHUtils.Meta('p'), GHUtils.Meta('y'), 'E', GHUtils.Meta('X'), GHUtils.Meta('P') };
        /* L2's slots in the builds where a trigger ran one of them: Kick, Drop Items, Pray, Yell, Engrave, Two-Weapon, Pick-axe, Polearm */
        private static readonly int[] _oldDefaultGamepadLTSlots = { GHUtils.Ctrl('d'), '%', GHUtils.Meta('p'), GHUtils.Meta('y'), 'E', GHUtils.Ctrl('x'), GHUtils.Meta('X'), GHUtils.Meta('P') };
        /* R2's Quick radial: Two-Weapon, Swap, Chat, Throw, Cast, Quick Cast, Zap, Quick Zap */
        private static readonly int[] _defaultGamepadRTSlots = { GHUtils.Ctrl('x'), 'x', 'C', 't', 'Z', GHUtils.Meta(26), 'z', GHUtils.Meta(27) };
        private static readonly int[] _gamepadTriggerSlotCommands = new int[2 * GamepadTriggerSlotCount];
        private static readonly int[] _gamepadTriggerCommands = new int[2];
        /* The command a trigger runs with its own side's modifier held: L1 + R2, R1 + L2 */
        private static readonly int[] _gamepadTriggerSecondaryCommands = new int[2];

        /* 0 L2, 1 R2, -1 other buttons */
        private static int GamepadTriggerIndex(GHGamepadButton trigger)
        {
            return trigger == GHGamepadButton.LT ? 0 : trigger == GHGamepadButton.RT ? 1 : -1;
        }

        private static bool IsGamepadTriggerSlot(GHGamepadButton trigger, int slot)
        {
            return GamepadTriggerIndex(trigger) >= 0 && slot >= 0 && slot < GamepadTriggerSlotCount;
        }

        /* slot is 0-based; the key numbers slots from 1 */
        public static string GamepadTriggerSlotPreferenceKey(GHGamepadButton trigger, int slot)
        {
            return "GamepadTrigger" + trigger.ToString() + "Slot" + (slot + 1).ToString() + "Command";
        }

        public static string GamepadTriggerPreferenceKey(GHGamepadButton trigger)
        {
            return "GamepadTrigger" + trigger.ToString() + "Command";
        }

        public static string GamepadTriggerSecondaryPreferenceKey(GHGamepadButton trigger)
        {
            return "GamepadTrigger" + trigger.ToString() + "SecondaryCommand";
        }

        public static int DefaultGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return 0;
            return trigger == GHGamepadButton.LT ? _defaultGamepadLTSlots[slot] : _defaultGamepadRTSlots[slot];
        }

        /* R2 By Role, L2 Kick */
        public static int DefaultGamepadTriggerCommand(GHGamepadButton trigger)
        {
            switch (trigger)
            {
                case GHGamepadButton.LT:
                    return GHUtils.Ctrl('d');
                case GHGamepadButton.RT:
                    return GamepadByRoleCommand;
                default:
                    return 0;
            }
        }

        /* L1 + R2 Cast, R1 + L2 Throw */
        public static int DefaultGamepadTriggerSecondaryCommand(GHGamepadButton trigger)
        {
            switch (trigger)
            {
                case GHGamepadButton.LT:
                    return 't'; // GHUtils.Meta('X');
                case GHGamepadButton.RT:
                    return 'Z'; // GamepadByRoleCommand;
                default:
                    return 0;
            }
        }

        /* The GHCommand in a trigger slot; 0 is None */
        public static int GetGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return 0;
            return Interlocked.CompareExchange(ref _gamepadTriggerSlotCommands[GamepadTriggerIndex(trigger) * GamepadTriggerSlotCount + slot], 0, 0);
        }

        /* A command not in GamepadGripCommandItems falls back to the slot's default */
        public static void SetGamepadTriggerSlotCommand(GHGamepadButton trigger, int slot, int command)
        {
            if (!IsGamepadTriggerSlot(trigger, slot))
                return;
            int index = GamepadGripCommandIndexInList(command, DefaultGamepadTriggerSlotCommand(trigger, slot));
            Interlocked.Exchange(ref _gamepadTriggerSlotCommands[GamepadTriggerIndex(trigger) * GamepadTriggerSlotCount + slot],
                GamepadGripCommandItems[index].GHCommand);
        }

        /* The command a trigger runs when pressed alone, as stored: 0 is None, GamepadByRoleCommand is By Role */
        public static int GetGamepadTriggerCommand(GHGamepadButton trigger)
        {
            int t = GamepadTriggerIndex(trigger);
            return t < 0 ? 0 : Interlocked.CompareExchange(ref _gamepadTriggerCommands[t], 0, 0);
        }

        /* A command not in GamepadTriggerCommandItems falls back to the trigger's default */
        public static void SetGamepadTriggerCommand(GHGamepadButton trigger, int command)
        {
            int t = GamepadTriggerIndex(trigger);
            if (t < 0)
                return;
            int index = GamepadTriggerCommandIndexInList(command, DefaultGamepadTriggerCommand(trigger));
            Interlocked.Exchange(ref _gamepadTriggerCommands[t], GamepadTriggerCommandItems[index].GHCommand);
        }

        /* The command a trigger runs with its own side's modifier held, as stored: 0 is None, GamepadByRoleCommand is
           By Role */
        public static int GetGamepadTriggerSecondaryCommand(GHGamepadButton trigger)
        {
            int t = GamepadTriggerIndex(trigger);
            return t < 0 ? 0 : Interlocked.CompareExchange(ref _gamepadTriggerSecondaryCommands[t], 0, 0);
        }

        /* A command not in GamepadTriggerCommandItems falls back to the trigger's secondary default */
        public static void SetGamepadTriggerSecondaryCommand(GHGamepadButton trigger, int command)
        {
            int t = GamepadTriggerIndex(trigger);
            if (t < 0)
                return;
            int index = GamepadTriggerCommandIndexInList(command, DefaultGamepadTriggerSecondaryCommand(trigger));
            Interlocked.Exchange(ref _gamepadTriggerSecondaryCommands[t], GamepadTriggerCommandItems[index].GHCommand);
        }

        /* A trigger's command with By Role replaced by the current game's: Cast Quick (Cast while no quick spell is set),
           Polearm, else Fire */
        public static int ResolveGamepadCommand(int command)
        {
            if (command != GamepadByRoleCommand)
                return command;
            GHGame game = CurrentGHGame;
            if (game == null)
                return 'f';
            switch (game.RoleRightClickCommand)
            {
                case (int)NhGetPosMods.ClickCast:
                    return game.HasQuickCastSpell ? GHUtils.Meta(26) : 'Z';
                case (int)NhGetPosMods.ClickPole:
                    return GHUtils.Meta('P');
                default:
                    return 'f';
            }
        }

        /* A secondary trigger command with By Role replaced by the current game's: Cast for the roles whose By Role is
           Cast Quick, else Throw */
        public static int ResolveGamepadSecondaryCommand(int command)
        {
            if (command != GamepadByRoleCommand)
                return command;
            GHGame game = CurrentGHGame;
            if (game != null && game.RoleRightClickCommand == (int)NhGetPosMods.ClickCast)
                return 'Z';
            return 't';
        }

        /* The picker item for a command, for its name, label and icon; None when the command is 0 or unknown */
        public static SelectableShortcutButton GetGamepadCommandItem(int command)
        {
            return GamepadGripCommandItems[GamepadGripCommandIndexInList(command, 0)];
        }

        public static readonly List<ScreenScaleItem> GamepadHintScaleItems = new List<ScreenScaleItem>()
        {
            new ScreenScaleItem("100%", 1.0f),
            new ScreenScaleItem("125%", 1.25f),
            new ScreenScaleItem("150%", 1.5f),
            new ScreenScaleItem("175%", 1.75f),
            new ScreenScaleItem("200%", 2.0f),
        };

        /* The Play Style picker's items, Traditional for Standard and Directional for Facing, in the order of GHGamepadControlStyle */
        public static readonly List<string> GamepadControlStyleItems = new List<string>() { "Traditional", "Directional" };

        /* The default keys of the engine's "face" and "engage" commands, Alt+( and Alt+), which the Facing control
           style sends through MapCommand */
        public static readonly int GamepadFaceCommand = GHUtils.Meta('(');
        public static readonly int GamepadEngageCommand = GHUtils.Meta(')');
    }
}
