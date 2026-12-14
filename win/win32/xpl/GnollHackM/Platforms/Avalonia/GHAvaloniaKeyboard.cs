#if GNH_AVALONIA
using System;
using Avalonia.Input;
using Avalonia.Interactivity;
using GnollHackX;

namespace GnollHackM
{
    /* Routes the window's keys to the game, as the WinUI build's low-level keyboard hook does. Tunnel handlers
       on the window see every key before Avalonia's focus navigation (Tab, arrows), access keys (Alt) and back
       navigation (Alt+Left). Special keys and Ctrl or Alt combinations go to the game on KeyDown; characters
       come from TextInput, which follows the keyboard layout, dead keys and AltGr, and on macOS the Option
       combinations that GHAvaloniaKeyText.ClassifyMacOption treats as text. Avalonia raises no
       TextInput for a KeyDown marked handled, and a key the game declines continues to the focused control.
       Every key carries its identity, with the physical key from PhysicalKey; a TextInput takes the physical
       key of the KeyDown before it. Keypad keys are known by position, whatever Num Lock says. A page that
       listens to physical keys sees each press and release first. UI thread only. */
    internal static class GHAvaloniaKeyboard
    {
        /* The current keystroke was offered to the game on KeyDown, so its TextInput is not */
        private static bool _keyDownRouted = false;

        /* The physical key and Shift state of the last KeyDown, for the TextInput it produces */
        private static GHPhysicalKey _textInputPhysicalKey = GHPhysicalKey.None;
        private static bool _textInputShift = false;

        internal static bool KeyDownRouted { get { return _keyDownRouted; } }

        public static void Attach(Avalonia.Controls.Window window)
        {
            if (window == null)
                return;
            window.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, true);
            window.AddHandler(InputElement.KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, true);
            window.AddHandler(InputElement.TextInputEvent, OnTextInput, RoutingStrategies.Tunnel, true);
            window.Deactivated += OnDeactivated;
        }

        public static void Detach(Avalonia.Controls.Window window)
        {
            if (window == null)
                return;
            window.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            window.RemoveHandler(InputElement.KeyUpEvent, OnKeyUp);
            window.RemoveHandler(InputElement.TextInputEvent, OnTextInput);
            window.Deactivated -= OnDeactivated;
        }

        private static void UpdateModifiers(KeyModifiers modifiers)
        {
            GHApp.ShiftDown = (modifiers & KeyModifiers.Shift) != 0;
            GHApp.CtrlDown = (modifiers & KeyModifiers.Control) != 0;
            GHApp.AltDown = (modifiers & KeyModifiers.Alt) != 0;
        }

        /* A modifier key's own event decides its state: some platforms report the modifiers as they were before
           the event */
        private static void ApplyModifierKey(Key key, bool isDown)
        {
            switch (key)
            {
            case Key.LeftShift:
            case Key.RightShift:
                GHApp.ShiftDown = isDown;
                break;
            case Key.LeftCtrl:
            case Key.RightCtrl:
                GHApp.CtrlDown = isDown;
                break;
            case Key.LeftAlt:
            case Key.RightAlt:
                GHApp.AltDown = isDown;
                break;
            default:
                break;
            }
        }

        private static void OnDeactivated(object sender, EventArgs e)
        {
            GHApp.ShiftDown = false;
            GHApp.CtrlDown = false;
            GHApp.AltDown = false;
        }

        private static void OnKeyUp(object sender, KeyEventArgs e)
        {
            UpdateModifiers(e.KeyModifiers);
            ApplyModifierKey(e.Key, false);
            if (!GHAvaloniaGamepad.TryHandleKey(e, false) && GHApp.IsKeyboardHookEnabled)
            {
                if (GHApp.SendPhysicalKey(PhysicalKeyOf(e), false, null))
                    e.Handled = true;
            }
            GHAvaloniaKeyLog.LogKey(e, false, GHAvaloniaGamepad.LastKeyDecision);
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            RouteKeyDown(e);
            /* A key taken on KeyDown types no text, so a later TextInput, such as from an input method, is not its */
            if (_keyDownRouted || e.Handled)
                _textInputPhysicalKey = GHPhysicalKey.None;
            GHAvaloniaKeyLog.LogKey(e, true, GHAvaloniaGamepad.LastKeyDecision);
        }

        private static void RouteKeyDown(KeyEventArgs e)
        {
            UpdateModifiers(e.KeyModifiers);
            ApplyModifierKey(e.Key, true);
            _keyDownRouted = false;

            KeyModifiers modifiers = e.KeyModifiers;
            bool ctrl = (modifiers & KeyModifiers.Control) != 0;
            bool alt = (modifiers & KeyModifiers.Alt) != 0;
            bool shift = (modifiers & KeyModifiers.Shift) != 0;
            GHPhysicalKey physical = PhysicalKeyOf(e);
            _textInputPhysicalKey = physical;
            _textInputShift = shift;

            /* Back-grip keys go to the gamepad before the keyboard hook check, so they never reach the game */
            if (GHAvaloniaGamepad.TryHandleKey(e, true))
            {
                _keyDownRouted = true;
                return;
            }
            /* Keys typed on the on-screen keyboard the controller opened belong to the controller */
            if (!IsModifierKey(e.Key) && !GHScreenKeyboard.IsShown)
                GHGamepadService.NoteNonGamepadInput(DescribeKey(e));

            if (!GHApp.IsKeyboardHookEnabled)
                return;

            bool systemCombination = (modifiers & KeyModifiers.Meta) != 0;
            if (GHApp.SendPhysicalKey(physical, true, e.KeySymbol) && !systemCombination)
            {
                _keyDownRouted = true;
                e.Handled = true;
                return;
            }

            if (IsModifierKey(e.Key))
                return;
            if (systemCombination) /* Windows and Super key combinations stay with the system */
                return;

            if (ctrl && alt) /* AltGr: the character comes through TextInput */
                return;

            bool handled;
            GHSpecialKey spkey;
            if (alt)
            {
                if (e.Key == Key.Tab || e.Key == Key.F4) /* Alt+Tab and Alt+F4 stay with the system */
                    return;

                /* A character key with Alt is the character it types with the current Shift */
                string textUnderShift = TextWithoutAlt(e, shift);
                GHKeyIdentity charIdentity = GHKeyIdentity.From(physical, textUnderShift, shift, false, true);

                /* The key left of 1 by position; unhandled, it continues as before */
                if (IsKeyLeftOfOne(e.PhysicalKey) && GHApp.SendSpecialKeyPress(GHSpecialKey.Backquote, false, true, shift, charIdentity))
                {
                    _keyDownRouted = true;
                    e.Handled = true;
                    return;
                }
#if MACOS
                /* Avalonia's key follows the Option character, or the US position when that is not a letter */
                char baseCharacter = GHMacKeyboardLayout.GetBaseCharacter(e.PhysicalKey);
                GHMacOptionKeyKind optionKind = GHAvaloniaKeyText.ClassifyMacOption(baseCharacter, e.KeySymbol, GHApp.AllowOptionKeys);
                if (optionKind == GHMacOptionKeyKind.Text)
                    return;
                if (optionKind == GHMacOptionKeyKind.MetaLetter)
                {
                    char baseLetter = char.ToLowerInvariant(baseCharacter);
                    spkey = GHSpecialKey.A + (baseLetter - 'a');
                    handled = GHApp.SendSpecialKeyPress(spkey, false, true, shift, LetterIdentity(baseLetter, false, true, shift, physical));
                    _keyDownRouted = true;
                    e.Handled = handled;
                    return;
                }
#endif

                spkey = GetSpecialKey(e.Key);
                if (spkey != GHSpecialKey.None && !IsPassThroughSpecialKey(spkey))
                {
                    handled = GHApp.SendSpecialKeyPress(spkey, false, true, shift, NamedKeyIdentity(spkey, physical, shift, false, true));
                }
                else
                {
                    char letter = LetterOf(e.Key, physical);
                    if (letter != '\0')
                    {
                        handled = GHApp.SendSpecialKeyPress(GHSpecialKey.A + (letter - 'a'), false, true, shift, LetterIdentity(letter, false, true, shift, physical));
                    }
                    else if ((spkey = GetCharacterSpecialKey(e.Key)) != GHSpecialKey.None)
                    {
                        handled = GHApp.SendSpecialKeyPress(spkey, false, true, shift, charIdentity);
                    }
                    else
                    {
                        string symbol = e.KeySymbol;
                        if (string.IsNullOrEmpty(symbol) || symbol.Length != 1)
                            symbol = textUnderShift;
                        if (string.IsNullOrEmpty(symbol) || symbol.Length != 1)
                            return;
                        handled = GHApp.SendKeyPress(symbol[0], false, true, charIdentity);
                    }
                }
                _keyDownRouted = true;
                e.Handled = handled;
                return;
            }

            spkey = GetSpecialKey(e.Key);
            if (spkey != GHSpecialKey.None)
            {
                handled = GHApp.SendSpecialKeyPress(spkey, ctrl, false, shift, NamedKeyIdentity(spkey, physical, shift, ctrl, false));
                _keyDownRouted = true;
                e.Handled = handled;
                return;
            }

            if (ctrl)
            {
                char letter = LetterOf(e.Key, physical);
                if (letter != '\0')
                {
                    /* The control character, as the hook gets from ToUnicodeEx: menus match accelerators on the raw key */
                    handled = GHApp.SendKeyPress(1 + (letter - 'a'), true, false, LetterIdentity(letter, true, false, shift, physical));
                    _keyDownRouted = true;
                    e.Handled = handled;
                    return;
                }

                /* Ctrl with a digit, a symbol or the keypad's * and / */
                GHKeyIdentity identity = GHKeyIdentity.From(physical, e.KeySymbol, shift, true, false);
                spkey = IsKeyLeftOfOne(e.PhysicalKey) ? GHSpecialKey.Backquote : GetCharacterSpecialKey(e.Key);
                if (spkey != GHSpecialKey.None)
                    handled = GHApp.SendSpecialKeyPress(spkey, true, false, shift, identity);
                else if (identity.CodePoint > 0 && !identity.IsPassThrough)
                    handled = GHApp.SendKeyPress(identity.ClassicByte > 0 ? identity.ClassicByte : identity.CodePoint, true, false, identity);
                else
                    return;
                _keyDownRouted = true;
                e.Handled = handled;
            }
        }

        private static void OnTextInput(object sender, TextInputEventArgs e)
        {
            RouteTextInput(e);
            GHAvaloniaKeyLog.LogText(e, _keyDownRouted);
        }

        private static void RouteTextInput(TextInputEventArgs e)
        {
            GHPhysicalKey physical = _textInputPhysicalKey;
            bool shift = _textInputShift;
            _textInputPhysicalKey = GHPhysicalKey.None;

            if (_keyDownRouted || !GHApp.IsKeyboardHookEnabled)
                return;

            string text = e.Text;
            if (string.IsNullOrEmpty(text))
                return;

            /* A key with a name types text only on the keypad; another named or modifier key is not this text's key */
            if (!GHPhysicalKeys.IsKeypad(physical) && (GHKeyIdentity.NamedKeyOf(physical) != GHNamedKey.None
                || GHPhysicalKeys.IsModifier(physical) || GHPhysicalKeys.IsLock(physical)))
                physical = GHPhysicalKey.None;

            bool handled = false;
            if (text.Length == 1 || (text.Length == 2 && char.IsSurrogatePair(text[0], text[1])))
            {
                /* One character, typed by the key of the KeyDown before it; its modifiers went into the text */
                handled = GHApp.SendKeyPress(text[0], false, false, GHKeyIdentity.From(physical, text, shift, false, false));
            }
            else
            {
                int i;
                for (i = 0; i < text.Length; i++)
                {
                    if (GHApp.SendKeyPress(text[i], false, false))
                        handled = true;
                }
            }
            if (handled)
                e.Handled = true;
        }

        private static GHPhysicalKey PhysicalKeyOf(KeyEventArgs e)
        {
            if (e == null || e.PhysicalKey == PhysicalKey.None)
                return GHPhysicalKey.None;
            int index = (int)e.PhysicalKey;
            GHPhysicalKey[] table = _physicalKeyTable;
            return index >= 0 && index < table.Length ? table[index] : GHPhysicalKey.None;
        }

        /* GHPhysicalKey by Avalonia's PhysicalKey value, from the enum names, built once */
        private static readonly GHPhysicalKey[] _physicalKeyTable = BuildPhysicalKeyTable();

        private static GHPhysicalKey[] BuildPhysicalKeyTable()
        {
            PhysicalKey[] values = Enum.GetValues<PhysicalKey>();
            int max = 0;
            foreach (PhysicalKey value in values)
            {
                if ((int)value > max)
                    max = (int)value;
            }
            GHPhysicalKey[] table = new GHPhysicalKey[max + 1];
            foreach (PhysicalKey value in values)
            {
                if ((int)value >= 0)
                    table[(int)value] = GHPhysicalKeys.FromAvaloniaName(value.ToString());
            }
            return table;
        }

        /* The character a key types with the current Shift and without Alt, or null when unknown. On macOS,
           Avalonia reports the Option character, so the layout's base character is used without Shift and the
           US character of the position with it. */
        private static string TextWithoutAlt(KeyEventArgs e, bool shift)
        {
#if MACOS
            if (shift)
                return null;
            char baseCharacter = GHMacKeyboardLayout.GetBaseCharacter(e.PhysicalKey);
            return baseCharacter != '\0' ? baseCharacter.ToString() : null;
#else
            string symbol = e.KeySymbol;
            if (string.IsNullOrEmpty(symbol) || char.IsControl(symbol[0]))
                return null;
            return symbol;
#endif
        }

        /* 'a'-'z' for a letter key: by Avalonia's key, else by position when the key is not A-Z, as on a non-Latin
           layout; '\0' otherwise */
        private static char LetterOf(Key key, GHPhysicalKey physical)
        {
            if (key >= Key.A && key <= Key.Z)
                return (char)('a' + (key - Key.A));
            return GHPhysicalKeys.UsLetter(physical);
        }

        private static GHKeyIdentity LetterIdentity(char letter, bool ctrl, bool alt, bool shift, GHPhysicalKey physical)
        {
            return GHKeyIdentity.FromCharacter(shift ? char.ToUpperInvariant(letter) : letter, ctrl, alt, shift, physical);
        }

        /* A typed character is not named in the log, which reaches Sentry breadcrumbs */
        private static string DescribeKey(KeyEventArgs e)
        {
            string symbol = e.KeySymbol;
            if (!string.IsNullOrEmpty(symbol) && symbol.Length == 1 && !char.IsControl(symbol[0]))
                return "key (character)";
            Key key = e.Key;
            if ((key >= Key.A && key <= Key.Z) || (key >= Key.D0 && key <= Key.D9) || (key >= Key.NumPad0 && key <= Key.NumPad9))
                return "key (character)";
            return "key " + key;
        }

        private static bool IsModifierKey(Key key)
        {
            switch (key)
            {
            case Key.LeftShift:
            case Key.RightShift:
            case Key.LeftCtrl:
            case Key.RightCtrl:
            case Key.LeftAlt:
            case Key.RightAlt:
            case Key.LWin:
            case Key.RWin:
                return true;
            default:
                return false;
            }
        }

        private static bool IsPassThroughSpecialKey(GHSpecialKey spkey)
        {
            return spkey == GHSpecialKey.Space || spkey == GHSpecialKey.Escape || spkey == GHSpecialKey.Enter || spkey == GHSpecialKey.Tab;
        }

        /* The identity of a key with a name: the keypad or other named key at its position, whatever Num Lock says,
           else the key Avalonia's key names */
        private static GHKeyIdentity NamedKeyIdentity(GHSpecialKey spkey, GHPhysicalKey physical, bool shift, bool ctrl, bool alt)
        {
            if (GHKeyIdentity.NamedKeyOf(physical) != GHNamedKey.None)
                return GHKeyIdentity.From(physical, null, shift, ctrl, alt);
            return GHApp.KeyIdentityOfSpecialKey(spkey, ctrl, alt, shift, physical);
        }

        /* The WinUI hook's special-key table, by Avalonia's key: a keypad key with Num Lock off is the navigation
           key it types, and its identity still names the keypad key. Print Screen is not delivered. */
        private static GHSpecialKey GetSpecialKey(Key key)
        {
            if (key >= Key.NumPad0 && key <= Key.NumPad9)
                return GHSpecialKey.NumberPad0 + (key - Key.NumPad0);
            if (key == Key.Clear) /* keypad 5 with Num Lock off */
                return GHSpecialKey.NumberPad5;
            if (key >= Key.F1 && key <= Key.F12)
                return GHSpecialKey.F1 + (key - Key.F1);
            if (key >= Key.F13 && key <= Key.F24)
                return GHSpecialKey.F13 + (key - Key.F13);

            switch (key)
            {
            case Key.Space:
                return GHSpecialKey.Space;
            case Key.PageUp:
                return GHSpecialKey.PageUp;
            case Key.PageDown:
                return GHSpecialKey.PageDown;
            case Key.End:
                return GHSpecialKey.End;
            case Key.Home:
                return GHSpecialKey.Home;
            case Key.Left:
                return GHSpecialKey.Left;
            case Key.Up:
                return GHSpecialKey.Up;
            case Key.Right:
                return GHSpecialKey.Right;
            case Key.Down:
                return GHSpecialKey.Down;
            case Key.Escape:
                return GHSpecialKey.Escape;
            case Key.Enter:
                return GHSpecialKey.Enter;
            case Key.Add:
                return GHSpecialKey.Add;
            case Key.Subtract:
                return GHSpecialKey.Subtract;
            case Key.Decimal:
                return GHSpecialKey.Decimal;
            case Key.Tab:
                return GHSpecialKey.Tab;
            case Key.Insert:
                return GHSpecialKey.Insert;
            case Key.Delete:
                return GHSpecialKey.Delete;
            case Key.Pause:
                return GHSpecialKey.Pause;
            case Key.Scroll:
                return GHSpecialKey.ScrollLock;
            case Key.Apps:
                return GHSpecialKey.ContextMenu;
            default:
                return GHSpecialKey.None;
            }
        }

        /* The key left of 1, by position; Mac ISO keyboards report it as IntlBackslash */
        private static bool IsKeyLeftOfOne(PhysicalKey physicalKey)
        {
#if MACOS
            if (physicalKey == PhysicalKey.IntlBackslash)
                return true;
#endif
            return physicalKey == PhysicalKey.Backquote;
        }

        /* The WinUI hook's character keys sent with Alt or Ctrl as special keys: main-row digits, + , - . and the
           keypad's * and / */
        private static GHSpecialKey GetCharacterSpecialKey(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9)
                return GHSpecialKey.Number0 + (key - Key.D0);

            switch (key)
            {
            case Key.OemPlus:
                return GHSpecialKey.Plus;
            case Key.OemComma:
                return GHSpecialKey.Comma;
            case Key.OemMinus:
                return GHSpecialKey.Minus;
            case Key.OemPeriod:
                return GHSpecialKey.Period;
            case Key.Multiply:
                return GHSpecialKey.Multiply;
            case Key.Divide:
                return GHSpecialKey.Divide;
            default:
                return GHSpecialKey.None;
            }
        }
    }
}
#endif
