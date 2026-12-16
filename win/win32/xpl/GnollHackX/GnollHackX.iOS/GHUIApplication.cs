using CoreGraphics;
using Foundation;
using ObjCRuntime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UIKit;
using System.Diagnostics;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM.Platforms.iOS
#else
namespace GnollHackX.iOS
#endif
{
    public class GHUIApplication : UIApplication
    {
        private UIKeyCommand[] _cachedAllKeyCommands;
        private UIKeyCommand[] _cachedSpecialOnlyKeyCommands;

        public GHUIApplication() : base()
        {

        }

        public GHUIApplication(IntPtr handle) : base(handle)
        {

        }

        public GHUIApplication(Foundation.NSObjectFlag t) : base(t)
        {

        }

#if GNH_MAUI
        // WORKAROUND(WA-IOS-0001): Liquid Glass flex pan recognizers lose taps on switches
        /* Disables Liquid Glass flex recognizers before UIKit dispatches a touch-down; see FlexGestureSuppressor */
        public override void SendEvent(UIEvent uievent)
        {
            FlexGestureSuppressor.BeforeEvent(uievent);
            /* A touch that begins in the game's window ends controller mode */
            if (GHGamepadService.IsActive)
                GHiOSGamepad.NoteTouches(uievent);
            bool trace = IsMacTouchTraceOn;
            if (trace)
                TraceTouches(uievent, "before");
            base.SendEvent(uievent);
            if (trace)
                TraceTouches(uievent, "after");
        }

        /* Pointer diagnostics for the iPad app on a Mac, written to the App Log while low-level logging is on */
        private static bool IsMacTouchTraceOn { get { return _isiOSAppOnMac && GHApp.IsDebugLowLevelLoggingOn; } }

        /* Logs each touch's began, ended and cancelled phases: the hit view, its button state, its ancestors,
           and the gesture recognizers that receive it */
        private static void TraceTouches(UIEvent uievent, string stage)
        {
            try
            {
                if (uievent == null || uievent.Type != UIEventType.Touches)
                    return;
                NSSet allTouches = uievent.AllTouches;
                if (allTouches == null)
                    return;

                foreach (UITouch touch in allTouches.ToArray<UITouch>())
                {
                    if (touch == null || touch.Phase == UITouchPhase.Moved || touch.Phase == UITouchPhase.Stationary)
                        continue;

                    UIWindow window = touch.Window;
                    CGPoint location = touch.LocationInView(window);
                    StringBuilder sb = new StringBuilder();
                    sb.Append("MacTouch ").Append(stage)
                        .Append(" t=").Append(uievent.Timestamp.ToString("0.000"))
                        .Append(" id=").Append(((IntPtr)touch.Handle).ToInt64().ToString("X"))
                        .Append(" phase=").Append(touch.Phase)
                        .Append(" type=").Append(touch.Type)
                        .Append(" taps=").Append(touch.TapCount)
                        .Append(" buttons=").Append(uievent.ButtonMask)
                        .Append(" at=").Append(location.X.ToString("0")).Append(",").Append(location.Y.ToString("0"))
                        .Append(" touches=").Append(allTouches.Count)
                        .Append(" windowKey=").Append(window != null && window.IsKeyWindow);
                    sb.Append(" | view=").Append(DescribeView(touch.View));

                    if (stage == "before" && touch.Phase == UITouchPhase.Began)
                    {
                        UIView hitView = window?.HitTest(location, uievent);
                        if (hitView != touch.View)
                            sb.Append(" | hitTest=").Append(DescribeView(hitView));
                        sb.Append(" | ancestors=").Append(DescribeAncestors(touch.View));
                    }

                    UIGestureRecognizer[] recognizers = touch.GestureRecognizers;
                    sb.Append(" | recognizers=");
                    if (recognizers == null || recognizers.Length == 0)
                    {
                        sb.Append("none");
                    }
                    else
                    {
                        int i;
                        for (i = 0; i < recognizers.Length; i++)
                        {
                            UIGestureRecognizer r = recognizers[i];
                            if (r == null)
                                continue;
                            if (i > 0)
                                sb.Append("; ");
                            sb.Append(r.Class.Name).Append(":").Append(r.State);
                            if (!r.Enabled)
                                sb.Append(":disabled");
                            sb.Append("@").Append(r.View != null ? r.View.Class.Name : "null");
                        }
                    }
                    GHApp.MaybeWriteLowLevelGHLog(sb.ToString());
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteLowLevelGHLog("MacTouch: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static string DescribeView(UIView view)
        {
            if (view == null)
                return "null";
            StringBuilder sb = new StringBuilder();
            sb.Append(view.Class.Name);
            UIButton button = view as UIButton;
            if (button != null)
            {
                sb.Append(" title='").Append(button.CurrentTitle ?? "").Append("'")
                    .Append(" enabled=").Append(button.Enabled)
                    .Append(" tracking=").Append(button.Tracking)
                    .Append(" highlighted=").Append(button.Highlighted);
            }
            CGRect frame = view.ConvertRectToView(view.Bounds, null);
            sb.Append(" frame=").Append(frame.X.ToString("0")).Append(",").Append(frame.Y.ToString("0"))
                .Append(",").Append(frame.Width.ToString("0")).Append("x").Append(frame.Height.ToString("0"))
                .Append(" hidden=").Append(view.Hidden)
                .Append(" alpha=").Append(view.Alpha.ToString("0.##"))
                .Append(" interaction=").Append(view.UserInteractionEnabled);
            return sb.ToString();
        }

        /* Superview classes up to the window, nearest first; a hidden one is marked with (h) */
        private static string DescribeAncestors(UIView view)
        {
            StringBuilder sb = new StringBuilder();
            UIView v = view?.Superview;
            int depth = 0;
            while (v != null && depth < 12)
            {
                if (depth > 0)
                    sb.Append(" > ");
                sb.Append(v.Class.Name);
                if (v.Hidden)
                    sb.Append("(h)");
                if (v.GestureRecognizers != null && v.GestureRecognizers.Length > 0)
                    sb.Append("[gr=").Append(v.GestureRecognizers.Length).Append("]");
                v = v.Superview;
                depth++;
            }
            return sb.ToString();
        }
#endif

        private static readonly bool _isiOSAppOnMac = GetIsiOSAppOnMac();

        private static bool GetIsiOSAppOnMac()
        {
            try
            {
                return NSProcessInfo.ProcessInfo?.IsiOSApplicationOnMac ?? false;
            }
            catch
            {
                return false;
            }
        }

        /* UIKeyCommand-based keyboard handling.
         * 
         * On iOS with a physical keyboard, PressesBegan works for all keys.
         * However, when the iOS app runs on Mac via "Designed for iPad",
         * macOS intercepts alphanumeric key presses for its text input system,
         * so UIPress.Key is nil and PressesBegan silently drops them.
         * 
         * UIKeyCommand is Apple's recommended mechanism for keyboard input
         * and works reliably on both iOS and Mac. When a UIKeyCommand matches,
         * its handler is invoked instead of PressesBegan, so there is no
         * double-firing of key events.
         * 
         * On a Mac, character key commands are returned too, and those keys
         * arrive through HandleCharKeyInput without a physical key. On a real
         * device, and on a Mac while a text input control (UITextField /
         * UITextView) is the first responder, only special key commands
         * (arrows, escape, etc.) are returned: character keys then reach
         * PressesBegan with their UIKey, or flow to the text field normally.
         */

        public override UIKeyCommand[] KeyCommands
        {
            get
            {
                if (_cachedAllKeyCommands == null)
                    BuildAllKeyCommands();

                if (!_isiOSAppOnMac || IsTextInputActive())
                    return _cachedSpecialOnlyKeyCommands;
                return _cachedAllKeyCommands;
            }
        }

        private bool IsTextInputActive()
        {
            try
            {
                UIWindow keyWindow = this.KeyWindow;
                if (keyWindow == null)
                    return false;
                return HasFirstResponderOfType<UITextField>(keyWindow)
                    || HasFirstResponderOfType<UITextView>(keyWindow);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasFirstResponderOfType<T>(UIView view) where T : UIView
        {
            if (view is T && view.IsFirstResponder)
                return true;
            foreach (UIView subview in view.Subviews)
            {
                if (HasFirstResponderOfType<T>(subview))
                    return true;
            }
            return false;
        }

        private void BuildAllKeyCommands()
        {
            var charCommands = new List<UIKeyCommand>();
            var specialCommands = new List<UIKeyCommand>();

            var charSelector = new Selector("HandleCharKeyInput:");
            var specialSelector = new Selector("HandleSpecialKeyInput:");

            /* Character keys: letters, digits, and symbols */
            string keys = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890<>!\"#$%&/()=+?,.-;:_*{}[]\'\\ §";

            /* Register with no modifier (plain keys) */
            foreach (char c in keys)
            {
                var cmd = UIKeyCommand.Create((NSString)c.ToString(), 0, charSelector);
                MaybeSetPriorityOverSystem(cmd);
                charCommands.Add(cmd);
            }

            /* Register with Control modifier */
            string ctrlKeys = "abcdefghijklmnopqrstuvwxyz";
            foreach (char c in ctrlKeys)
            {
                var cmd = UIKeyCommand.Create((NSString)c.ToString(), UIKeyModifierFlags.Control, charSelector);
                MaybeSetPriorityOverSystem(cmd);
                charCommands.Add(cmd);
            }

            /* Register with Alternate (Option/Alt) modifier for meta keys.
             * Both lowercase and uppercase are registered because Alt+a and Alt+A
             * are different commands in GnollHack. */
            string metaKeys = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            foreach (char c in metaKeys)
            {
                var cmd = UIKeyCommand.Create((NSString)c.ToString(), UIKeyModifierFlags.Alternate, charSelector);
                MaybeSetPriorityOverSystem(cmd);
                charCommands.Add(cmd);
            }

            /* Special keys: arrows, enter, escape, space, tab */
            var specialKeyInputs = new (NSString input, UIKeyModifierFlags[] modifiers)[]
            {
                ((NSString)UIKeyCommand.UpArrow, new UIKeyModifierFlags[] { 0, UIKeyModifierFlags.Control, UIKeyModifierFlags.Alternate, UIKeyModifierFlags.Shift }),
                ((NSString)UIKeyCommand.DownArrow, new UIKeyModifierFlags[] { 0, UIKeyModifierFlags.Control, UIKeyModifierFlags.Alternate, UIKeyModifierFlags.Shift }),
                ((NSString)UIKeyCommand.LeftArrow, new UIKeyModifierFlags[] { 0, UIKeyModifierFlags.Control, UIKeyModifierFlags.Alternate, UIKeyModifierFlags.Shift }),
                ((NSString)UIKeyCommand.RightArrow, new UIKeyModifierFlags[] { 0, UIKeyModifierFlags.Control, UIKeyModifierFlags.Alternate, UIKeyModifierFlags.Shift }),
                ((NSString)UIKeyCommand.Escape, new UIKeyModifierFlags[] { (UIKeyModifierFlags)0 }),
                ((NSString)"\r", new UIKeyModifierFlags[] { (UIKeyModifierFlags)0 }),      /* Enter */
                ((NSString)"\t", new UIKeyModifierFlags[] { (UIKeyModifierFlags)0 }),      /* Tab */
            };

            foreach (var (input, modifiers) in specialKeyInputs)
            {
                foreach (var mod in modifiers)
                {
                    var cmd = UIKeyCommand.Create(input, mod, specialSelector);
                    MaybeSetPriorityOverSystem(cmd);
                    specialCommands.Add(cmd);
                }
            }

            /* Numpad digits */
            for (char c = '0'; c <= '9'; c++)
            {
                var cmd = UIKeyCommand.Create((NSString)c.ToString(), UIKeyModifierFlags.NumericPad, charSelector);
                MaybeSetPriorityOverSystem(cmd);
                charCommands.Add(cmd);
            }

            /* Cmd+Q: intercept quit to save game first (Mac only).
             * On "Designed for iPad" apps, Cmd+Q immediately kills the process.
             * By registering it as a UIKeyCommand with priority over system behavior,
             * we can trigger the save flow instead. */
            var quitSelector = new Selector("HandleQuitKeyInput:");
            var quitCmd = UIKeyCommand.Create((NSString)"q", UIKeyModifierFlags.Command, quitSelector);
            MaybeSetPriorityOverSystem(quitCmd);
            specialCommands.Add(quitCmd);

            _cachedSpecialOnlyKeyCommands = specialCommands.ToArray();
            _cachedAllKeyCommands = charCommands.Concat(specialCommands).ToArray();
        }

        private static void MaybeSetPriorityOverSystem(UIKeyCommand cmd)
        {
            /* WantsPriorityOverSystemBehavior prevents macOS from intercepting
             * key commands for its own menu shortcuts (e.g., Cmd+H for hide).
             * Available on iOS 15+ / macOS 12+. All Apple Silicon Macs support this. */
            if (OperatingSystem.IsIOSVersionAtLeast(15, 0) || OperatingSystem.IsMacCatalystVersionAtLeast(15, 0))
            {
                cmd.WantsPriorityOverSystemBehavior = true;
            }
        }

        [Export("HandleCharKeyInput:")]
        public void HandleCharKeyInput(UIKeyCommand cmd)
        {
            if (cmd?.Input == null || cmd.Input.Length < 1)
                return;
#if GNH_MAUI
            GHiOSGamepad.NoteKey("key command");
#endif

            bool isCtrl = (cmd.ModifierFlags & UIKeyModifierFlags.Control) != 0;
            bool isMeta = (cmd.ModifierFlags & UIKeyModifierFlags.Alternate) != 0;
            bool isNumPad = (cmd.ModifierFlags & UIKeyModifierFlags.NumericPad) != 0;
            char ch = cmd.Input[0];

            if (isNumPad && ch >= '0' && ch <= '9')
            {
                /* Numpad digits are sent as special keys */
                GHApp.SendSpecialKeyPress(GHSpecialKey.NumberPad0 + (int)(ch - '0'), false, false, false);
            }
            else if (ch == '$' || ch == '¢')
            {
                /* Dollar sign special case (some keyboards produce ¢ for $) */
                GHApp.SendKeyPress((int)'$', false, false);
            }
            else
            {
                GHApp.SendKeyPress((int)ch, isCtrl, isMeta);
            }
        }

        [Export("HandleSpecialKeyInput:")]
        public void HandleSpecialKeyInput(UIKeyCommand cmd)
        {
            if (cmd?.Input == null)
                return;
#if GNH_MAUI
            GHiOSGamepad.NoteKey("key command");
#endif

            bool isCtrl = (cmd.ModifierFlags & UIKeyModifierFlags.Control) != 0;
            bool isMeta = (cmd.ModifierFlags & UIKeyModifierFlags.Alternate) != 0;
            bool isShift = (cmd.ModifierFlags & UIKeyModifierFlags.Shift) != 0;

            string input = cmd.Input;
            GHSpecialKey spkey = GHSpecialKey.None;

            if (input == UIKeyCommand.UpArrow)
                spkey = GHSpecialKey.Up;
            else if (input == UIKeyCommand.DownArrow)
                spkey = GHSpecialKey.Down;
            else if (input == UIKeyCommand.LeftArrow)
                spkey = GHSpecialKey.Left;
            else if (input == UIKeyCommand.RightArrow)
                spkey = GHSpecialKey.Right;
            else if (input == UIKeyCommand.Escape)
                spkey = GHSpecialKey.Escape;
            else if (input.Length > 0 && (int)input[0] == 13)
                spkey = GHSpecialKey.Enter;
            else if (input.Length > 0 && (int)input[0] == 9)
                spkey = GHSpecialKey.Tab;

            if (spkey != GHSpecialKey.None)
                GHApp.SendSpecialKeyPress(spkey, isCtrl, isMeta, isShift);
        }

        /* Cmd+Q handler: mirrors the Windows AppWindow.Closing logic.
         * Saves the game gracefully instead of allowing immediate termination. */
        [Export("HandleQuitKeyInput:")]
        public void HandleQuitKeyInput(UIKeyCommand cmd)
        {
            try
            {
                var curGamePage = GHApp.CurrentGamePage;
                if (curGamePage != null)
                {
                    GHApp.AddSentryBreadcrumb("HandleQuitKeyInput: Saving game before quit", GHConstants.SentryGnollHackGeneralCategoryName);
                    MainThread.InvokeOnMainThreadAsync(async () =>
                    {
                        try
                        {
#if GNH_MAUI
                            Page topPage = GHApp.PageFromTopOfModalNavigationStack();
                            if (topPage is NamePage)
                            {
                                await ((NamePage)topPage).DoPressCancel();
                            }
                            else
                            {
                                await GHApp.PopAllModalPagesAboveGamePageAsync();
                                curGamePage?.CloseMoreCommands();
                                curGamePage?.PressCharForSaving();
                            }
#endif
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                    });
                }
                else
                {
                    var curMainPage = GHApp.CurrentMainPage;
                    if (curMainPage != null)
                    {
                        MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            try
                            {
#if GNH_MAUI
                                await curMainPage.CheckPendingOrPressOk();
#endif
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex.Message);
                            }
                        });
                    }
                    else
                    {
                        /* No game or main page active, allow quit */
                        GHGame curGame = GHApp.CurrentGHGame;
                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.StopAllGameSounds));
                        GHApp.FmodService?.StopAllUISounds();
                        GHApp.PlatformService?.CloseApplication();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
        {
            if (presses == null || evt == null)
                return;
#if GNH_MAUI
            GHiOSGamepad.NotePresses(presses);
#endif

            bool wasHandled = false;
            foreach (UIPress p in presses)
            {
                UIKey key = p?.Key;
                if (key == null)
                    continue;
                if (HandlePressBegan(key))
                    wasHandled = true;
            }
            if (!wasHandled)
                base.PressesBegan(presses, evt);
        }

        public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
        {
            HandlePressesEnded(presses);
            base.PressesEnded(presses, evt);
        }

        public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
        {
            HandlePressesEnded(presses);
            base.PressesCancelled(presses, evt);
        }

        /* One key press. The physical key comes from the USB HID usage and the modifiers from the key. Modifier keys set
           the modifier state; named keys go out as special keys and the rest as characters, each with its key identity,
           after a page that listens for physical keys has had the key. Command combinations and the Command keys stay
           with the system. On a Mac a character key's identity has no physical key. */
        private static bool HandlePressBegan(UIKey key)
        {
            UIKeyModifierFlags flags = key.ModifierFlags;
            GHPhysicalKey physicalKey = PhysicalKeyOf(key);
            if ((flags & UIKeyModifierFlags.Command) != 0 || physicalKey == GHPhysicalKey.MetaLeft || physicalKey == GHPhysicalKey.MetaRight)
                return false;

            bool shift = (flags & UIKeyModifierFlags.Shift) != 0;
            bool ctrl = (flags & UIKeyModifierFlags.Control) != 0;
            bool alt = (flags & UIKeyModifierFlags.Alternate) != 0;
            if (GHPhysicalKeys.IsModifier(physicalKey))
            {
                UpdateModifierKey(physicalKey, true);
                return GHApp.SendPhysicalKey(physicalKey, true, null);
            }
            GHApp.ShiftDown = shift;
            GHApp.CtrlDown = ctrl;
            GHApp.AltDown = alt;

            string chars = key.Characters;
            string charsIm = key.CharactersIgnoringModifiers;
            if (physicalKey != GHPhysicalKey.None && GHApp.SendPhysicalKey(physicalKey, true, chars))
                return true;
            if (GHPhysicalKeys.IsLock(physicalKey))
                return false;

            GHSpecialKey spkey = SpecialKeyOf(physicalKey);
            if (spkey == GHSpecialKey.None)
                spkey = SpecialKeyOfInput(charsIm);
            if (spkey != GHSpecialKey.None)
                return GHApp.SendSpecialKeyPress(spkey, ctrl, alt, shift, SpecialKeyIdentity(spkey, physicalKey, shift, ctrl, alt));

            int c = string.IsNullOrEmpty(chars) ? 0 : chars[0];
            int cim = string.IsNullOrEmpty(charsIm) ? 0 : charsIm[0];
            if (c == 13 && (!ctrl || physicalKey == GHPhysicalKey.Enter)) /* Ctrl+M and Ctrl+I have the codes of Enter and Tab */
                return GHApp.SendSpecialKeyPress(GHSpecialKey.Enter, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, "\r", shift, ctrl, alt));
            if (c == ' ')
                return GHApp.SendSpecialKeyPress(GHSpecialKey.Space, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, " ", shift, ctrl, alt));
            if (c == 9 && !alt && (!ctrl || physicalKey == GHPhysicalKey.Tab))
                return GHApp.SendSpecialKeyPress(GHSpecialKey.Tab, ctrl, alt, shift, GHKeyIdentity.From(physicalKey, "\t", shift, ctrl, alt));
            /* Typed with Option on many layouts; with Option on a key that is $ by itself, the key is Option+$ */
            if (!ctrl && (c == (int)'$' || c == (int)'¢') && !(alt && cim == (int)'$'))
                return GHApp.SendKeyPress((int)'$', false, false, GHKeyIdentity.FromCharacter('$', false, false, shift, physicalKey));

            if (ctrl || alt)
            {
                /* A letter key keeps its letter under Ctrl and Alt: the layout's when it is a Latin letter, else the
                   letter of the key's US position, except for punctuation on a letter key of a Latin layout, such as the
                   comma of AZERTY; Shift gives the upper case */
                char letter = '\0';
                if (cim < 0x80 && char.IsLetter((char)cim))
                    letter = char.ToLowerInvariant((char)cim);
                else if (cim == 0 || cim >= 0x80 || !GHKeyboardLayout.DetectCurrent().IsLatin)
                    letter = GHPhysicalKeys.UsLetter(physicalKey);
                if (letter != '\0')
                {
                    int shiftedLetter = shift ? char.ToUpperInvariant(letter) : letter;
                    return GHApp.SendKeyPress(ctrl ? letter : shiftedLetter, ctrl, alt,
                        GHKeyIdentity.FromCharacter(shiftedLetter, ctrl, alt, shift, physicalKey));
                }
                if (cim == 0 && GHPhysicalKeys.IsAlphanumericBlock(physicalKey))
                    cim = GHPhysicalKeys.UsCharacter(physicalKey, shift);
                if (cim == 0)
                    return false;
                return GHApp.SendKeyPress(cim, ctrl, alt, GHKeyIdentity.FromCharacter(cim, ctrl, alt, shift, physicalKey));
            }

            if (c == 0)
                return false;
            return GHApp.SendKeyPress(c, false, false, GHKeyIdentity.From(physicalKey, chars, shift, false, false));
        }

        /* Clears released modifiers and sends each release to a page that listens for physical keys */
        private static void HandlePressesEnded(NSSet<UIPress> presses)
        {
            if (presses == null)
                return;
            foreach (UIPress p in presses)
            {
                UIKey key = p?.Key;
                if (key == null)
                    continue;
                GHPhysicalKey physicalKey = PhysicalKeyOf(key);
                if (physicalKey == GHPhysicalKey.None || physicalKey == GHPhysicalKey.MetaLeft || physicalKey == GHPhysicalKey.MetaRight)
                    continue;
                if (GHPhysicalKeys.IsModifier(physicalKey))
                    UpdateModifierKey(physicalKey, false);
                else if ((key.ModifierFlags & UIKeyModifierFlags.Command) != 0)
                    continue;
                GHApp.SendPhysicalKey(physicalKey, false, null);
            }
        }

        /* From the USB HID usage; None on a Mac for keys other than the named, modifier and lock keys */
        private static GHPhysicalKey PhysicalKeyOf(UIKey key)
        {
            GHPhysicalKey physicalKey = GHPhysicalKeys.FromHidUsage((int)key.KeyCode);
            if (_isiOSAppOnMac && GHKeyIdentity.NamedKeyOf(physicalKey) == GHNamedKey.None
                && !GHPhysicalKeys.IsModifier(physicalKey) && !GHPhysicalKeys.IsLock(physicalKey))
                return GHPhysicalKey.None;
            return physicalKey;
        }

        private static void UpdateModifierKey(GHPhysicalKey physicalKey, bool isDown)
        {
            switch (physicalKey)
            {
                case GHPhysicalKey.ShiftLeft:
                case GHPhysicalKey.ShiftRight:
                    GHApp.ShiftDown = isDown;
                    break;
                case GHPhysicalKey.ControlLeft:
                case GHPhysicalKey.ControlRight:
                    GHApp.CtrlDown = isDown;
                    break;
                case GHPhysicalKey.AltLeft:
                case GHPhysicalKey.AltRight:
                    GHApp.AltDown = isDown;
                    break;
                default:
                    break;
            }
        }

        /* The special key of a named physical key that a hardware keyboard delivers: F1-F24, Pause, Scroll Lock, Menu,
           the navigation keys, the arrows and the keypad, with Insert at the Help key */
        private static GHSpecialKey SpecialKeyOf(GHPhysicalKey key)
        {
            if (key >= GHPhysicalKey.F1 && key <= GHPhysicalKey.F12)
                return GHSpecialKey.F1 + (key - GHPhysicalKey.F1);
            if (key >= GHPhysicalKey.F13 && key <= GHPhysicalKey.F24)
                return GHSpecialKey.F13 + (key - GHPhysicalKey.F13);
            if (key >= GHPhysicalKey.Numpad0 && key <= GHPhysicalKey.Numpad9)
                return GHSpecialKey.NumberPad0 + (key - GHPhysicalKey.Numpad0);
            switch (key)
            {
                case GHPhysicalKey.Pause: return GHSpecialKey.Pause;
                case GHPhysicalKey.ContextMenu: return GHSpecialKey.ContextMenu;
                case GHPhysicalKey.ScrollLock: return GHSpecialKey.ScrollLock;
                case GHPhysicalKey.Insert: return GHSpecialKey.Insert;
                case GHPhysicalKey.Delete: return GHSpecialKey.Delete;
                case GHPhysicalKey.Home: return GHSpecialKey.Home;
                case GHPhysicalKey.End: return GHSpecialKey.End;
                case GHPhysicalKey.PageUp: return GHSpecialKey.PageUp;
                case GHPhysicalKey.PageDown: return GHSpecialKey.PageDown;
                case GHPhysicalKey.ArrowUp: return GHSpecialKey.Up;
                case GHPhysicalKey.ArrowDown: return GHSpecialKey.Down;
                case GHPhysicalKey.ArrowLeft: return GHSpecialKey.Left;
                case GHPhysicalKey.ArrowRight: return GHSpecialKey.Right;
                case GHPhysicalKey.NumpadDecimal: return GHSpecialKey.Decimal;
                case GHPhysicalKey.NumpadDivide: return GHSpecialKey.Divide;
                case GHPhysicalKey.NumpadMultiply: return GHSpecialKey.Multiply;
                case GHPhysicalKey.NumpadSubtract: return GHSpecialKey.Subtract;
                case GHPhysicalKey.NumpadAdd: return GHSpecialKey.Add;
                case GHPhysicalKey.NumpadEnter: return GHSpecialKey.NumberPadEnter;
                default: return GHSpecialKey.None;
            }
        }

        /* The arrows, navigation keys and Escape by the key's input, for a press with no physical key */
        private static GHSpecialKey SpecialKeyOfInput(string input)
        {
            if (string.IsNullOrEmpty(input))
                return GHSpecialKey.None;
            if (input == UIKeyCommand.UpArrow)
                return GHSpecialKey.Up;
            if (input == UIKeyCommand.DownArrow)
                return GHSpecialKey.Down;
            if (input == UIKeyCommand.LeftArrow)
                return GHSpecialKey.Left;
            if (input == UIKeyCommand.RightArrow)
                return GHSpecialKey.Right;
            if (input == UIKeyCommand.PageUp)
                return GHSpecialKey.PageUp;
            if (input == UIKeyCommand.PageDown)
                return GHSpecialKey.PageDown;
            if (input == UIKeyCommand.Home)
                return GHSpecialKey.Home;
            if (input == UIKeyCommand.End)
                return GHSpecialKey.End;
            if (input == UIKeyCommand.Escape)
                return GHSpecialKey.Escape;
            return GHSpecialKey.None;
        }

        private static GHKeyIdentity SpecialKeyIdentity(GHSpecialKey spkey, GHPhysicalKey physicalKey, bool shift, bool ctrl, bool alt)
        {
            if (physicalKey != GHPhysicalKey.None)
                return GHKeyIdentity.From(physicalKey, null, shift, ctrl, alt);
            if (spkey == GHSpecialKey.Escape)
                return GHKeyIdentity.From(GHPhysicalKey.None, "\u001B", shift, ctrl, alt);

            GHNamedKey namedKey;
            switch (spkey)
            {
                case GHSpecialKey.Up: namedKey = GHNamedKey.Up; break;
                case GHSpecialKey.Down: namedKey = GHNamedKey.Down; break;
                case GHSpecialKey.Left: namedKey = GHNamedKey.Left; break;
                case GHSpecialKey.Right: namedKey = GHNamedKey.Right; break;
                case GHSpecialKey.PageUp: namedKey = GHNamedKey.PageUp; break;
                case GHSpecialKey.PageDown: namedKey = GHNamedKey.PageDown; break;
                case GHSpecialKey.Home: namedKey = GHNamedKey.Home; break;
                case GHSpecialKey.End: namedKey = GHNamedKey.End; break;
                default: namedKey = GHNamedKey.None; break;
            }
            GHKeyModifiers mods = GHKeyModifiers.None;
            if (shift)
                mods |= GHKeyModifiers.Shift;
            if (ctrl)
                mods |= GHKeyModifiers.Ctrl;
            if (alt)
                mods |= GHKeyModifiers.Alt;
            return GHKeyIdentity.FromNamed(namedKey, mods, GHPhysicalKey.None);
        }
    }
}