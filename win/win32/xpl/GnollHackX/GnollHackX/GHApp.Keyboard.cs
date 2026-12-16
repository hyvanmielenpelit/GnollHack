using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* The keyboard: connection, focus, modifier key state and the key presses sent to the game */
    public static partial class GHApp
    {
        public static bool IsKeyboardConnected
        {
            get
            {
                return PlatformService == null ? false : PlatformService.GetKeyboardConnected();
            }
        }

        public static void DoKeyboardFocus()
        {
            if (CurrentMainPage != null)
                CurrentMainPage.DoKeyboardFocus();
        }

        private static int _ctrlDown = 0;

        private static int _altDown = 0;

        private static int _shiftDown = 0;

        private static int _windowsKeyDown = 0;

        public static bool CtrlDown { get { return Interlocked.CompareExchange(ref _ctrlDown, 0, 0) != 0; } set { SetModifierState(ref _ctrlDown, value); } }

        public static bool AltDown { get { return Interlocked.CompareExchange(ref _altDown, 0, 0) != 0; } set { SetModifierState(ref _altDown, value); } }

        public static bool ShiftDown { get { return Interlocked.CompareExchange(ref _shiftDown, 0, 0) != 0; } set { SetModifierState(ref _shiftDown, value); } }

        public static bool WindowsKeyDown { get { return Interlocked.CompareExchange(ref _windowsKeyDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _windowsKeyDown, value ? 1 : 0); } }

        private static int _capsLockOn = 0;

        /* Whether Caps Lock was on at the last physical key press, where the platform reports it (Windows); false
           elsewhere */
        public static bool CapsLockOn { get { return Interlocked.CompareExchange(ref _capsLockOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _capsLockOn, value ? 1 : 0); } }

        /* Raised on the main thread after CtrlDown, AltDown or ShiftDown has changed */
        public static event Action ModifiersChanged;

        private static void SetModifierState(ref int field, bool value)
        {
            int newValue = value ? 1 : 0;
            if (Interlocked.Exchange(ref field, newValue) != newValue)
                RaiseModifiersChanged();
        }

        private static void RaiseModifiersChanged()
        {
            if (ModifiersChanged == null)
                return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    ModifiersChanged?.Invoke();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
            });
        }

        private static GHKeyIdentity _currentKeyIdentity;

        /* The identity of the key press being dispatched by SendKeyPress or SendSpecialKeyPress; empty outside a
           dispatch and when the platform gave none. Main thread only. */
        public static GHKeyIdentity CurrentKeyIdentity { get { return _currentKeyIdentity; } }

        public static bool SendKeyPress(int key, bool isCtrl, bool isMeta, GHKeyIdentity identity = default(GHKeyIdentity))
        {
            bool onMainThread = MainThread.IsMainThread;
            GHKeyIdentity previousIdentity = _currentKeyIdentity;
            if (onMainThread)
                _currentKeyIdentity = identity;
            try
            {
                return DispatchKeyPress(key, isCtrl, isMeta);
            }
            finally
            {
                if (onMainThread)
                    _currentKeyIdentity = previousIdentity;
            }
        }

        private static bool DispatchKeyPress(int key, bool isCtrl, bool isMeta)
        {
            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage is IMessagePopupPage popupPage && popupPage.IsPopupOpen)
                return popupPage.SendKeyToPopup(key, isCtrl, isMeta);
            else if (GHFileDialogHost.IsOpen)
                return true;
            else if (topPage == null)
                return CurrentMainPage?.HandleKeyPress(key, isCtrl, isMeta) ?? false;
            else if (topPage is IKeyPressHandlingPage keyPressPage)
                return keyPressPage.HandleKeyPress(key, isCtrl, isMeta);
            else
                return false;
        }

        public static bool SendSpecialKeyPress(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift, GHKeyIdentity identity = default(GHKeyIdentity))
        {
            /* Special unblocked keypresses on desktop */
            if (IsDesktop)
            {
                if (spkey == GHSpecialKey.Tab && isMeta) /* Windows switch apps */
                    return false;
                if (spkey == GHSpecialKey.F4 && isMeta) /* Windows close window */
                    return false;
                if (IsSteam)
                {
                    if (spkey == GHSpecialKey.F12) /* Keys reserved for Steam use */
                        return false;
                    if (spkey == GHSpecialKey.Tab && (isShift || isCtrl)) /* Keys reserved for Steam overlay navigation */
                    {
                        /* Close overlays that would render on top of the Steam overlay */
                        //MainThread.BeginInvokeOnMainThread(() =>
                        //{
                        //    CurrentGamePage?.HideOverlaysForSteam();
                        //});
                        return false;
                    }
                }
            }

            /* Pages take keypad Enter as Enter; the identity tells them apart */
            if (spkey == GHSpecialKey.NumberPadEnter)
            {
                if (identity.IsEmpty)
                    identity = KeyIdentityOfSpecialKey(spkey, isCtrl, isMeta, isShift, GHPhysicalKey.None);
                spkey = GHSpecialKey.Enter;
            }

            bool onMainThread = MainThread.IsMainThread;
            GHKeyIdentity previousIdentity = _currentKeyIdentity;
            if (onMainThread)
                _currentKeyIdentity = identity;
            try
            {
                if (DispatchSpecialKeyPress(spkey, isCtrl, isMeta, isShift))
                    return true;
            }
            finally
            {
                if (onMainThread)
                    _currentKeyIdentity = previousIdentity;
            }

            /* A keypad digit no page takes as a special key goes on as its digit character */
            if (spkey >= GHSpecialKey.NumberPad0 && spkey <= GHSpecialKey.NumberPad9)
                return SendKeyPress('0' + (spkey - GHSpecialKey.NumberPad0), isCtrl, isMeta, identity);
            return false;
        }

        private static bool DispatchSpecialKeyPress(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift)
        {
            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage is IMessagePopupPage popupPage && popupPage.IsPopupOpen)
                return popupPage.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);
            else if (GHFileDialogHost.IsOpen)
            {
                if (spkey == GHSpecialKey.Escape)
                    GHFileDialogHost.SendBack();
                return true;
            }
            else if (topPage == null)
                return CurrentMainPage?.HandleSpecialKeyPress(spkey, isCtrl, isMeta, isShift) ?? false;
            else if (topPage is ISpecialKeyPressHandlingPage keyPressPage)
                return keyPressPage.HandleSpecialKeyPress(spkey, isCtrl, isMeta, isShift);
            else if (spkey == GHSpecialKey.Escape && topPage is ICloseablePage closeablePage)
            {
                closeablePage.ClosePage();
                return true;
            }

            return false;
        }

        /* The named key a special key is; None for character keys (A-Z, Number0-9, punctuation) and the keys
           Escape, Enter, Space and Tab */
        public static GHNamedKey NamedKeyOfSpecialKey(GHSpecialKey key)
        {
            if (key >= GHSpecialKey.F1 && key <= GHSpecialKey.F12)
                return GHNamedKey.F1 + (key - GHSpecialKey.F1);
            if (key >= GHSpecialKey.F13 && key <= GHSpecialKey.F24)
                return GHNamedKey.F13 + (key - GHSpecialKey.F13);
            if (key >= GHSpecialKey.NumberPad0 && key <= GHSpecialKey.NumberPad9)
                return GHNamedKey.Kp0 + (key - GHSpecialKey.NumberPad0);

            switch (key)
            {
            case GHSpecialKey.Left: return GHNamedKey.Left;
            case GHSpecialKey.Right: return GHNamedKey.Right;
            case GHSpecialKey.Up: return GHNamedKey.Up;
            case GHSpecialKey.Down: return GHNamedKey.Down;
            case GHSpecialKey.UpLeft: return GHNamedKey.UpLeft;
            case GHSpecialKey.UpRight: return GHNamedKey.UpRight;
            case GHSpecialKey.DownLeft: return GHNamedKey.DownLeft;
            case GHSpecialKey.DownRight: return GHNamedKey.DownRight;
            case GHSpecialKey.PageDown: return GHNamedKey.PageDown;
            case GHSpecialKey.PageUp: return GHNamedKey.PageUp;
            case GHSpecialKey.Home: return GHNamedKey.Home;
            case GHSpecialKey.End: return GHNamedKey.End;
            case GHSpecialKey.Insert: return GHNamedKey.Insert;
            case GHSpecialKey.Delete: return GHNamedKey.Delete;
            case GHSpecialKey.Add: return GHNamedKey.KpAdd;
            case GHSpecialKey.Subtract: return GHNamedKey.KpSubtract;
            case GHSpecialKey.Multiply: return GHNamedKey.KpMultiply;
            case GHSpecialKey.Divide: return GHNamedKey.KpDivide;
            case GHSpecialKey.Decimal: return GHNamedKey.KpDecimal;
            case GHSpecialKey.NumberPadEnter: return GHNamedKey.KpEnter;
            case GHSpecialKey.Pause: return GHNamedKey.Pause;
            case GHSpecialKey.ScrollLock: return GHNamedKey.ScrollLock;
            case GHSpecialKey.PrintScreen: return GHNamedKey.PrintScreen;
            case GHSpecialKey.ContextMenu: return GHNamedKey.Menu;
            default:
                return GHNamedKey.None;
            }
        }

        /* The identity of a special key press when the platform knows no better: a named key with its modifiers;
           a character key (A-Z, Number0-9, Period, Comma, Plus, Minus, Backquote) as its US character; Escape,
           Enter, Space and Tab as pass-through keys */
        public static GHKeyIdentity KeyIdentityOfSpecialKey(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift, GHPhysicalKey physicalKey)
        {
            GHNamedKey named = NamedKeyOfSpecialKey(key);
            if (named != GHNamedKey.None)
            {
                GHKeyModifiers mods = GHKeyModifiers.None;
                if (isShift)
                    mods |= GHKeyModifiers.Shift;
                if (isCtrl)
                    mods |= GHKeyModifiers.Ctrl;
                if (isMeta)
                    mods |= GHKeyModifiers.Alt;
                return GHKeyIdentity.FromNamed(named, mods, physicalKey);
            }

            int c = 0;
            if (key >= GHSpecialKey.A && key <= GHSpecialKey.Z)
                c = (isShift ? 'A' : 'a') + (key - GHSpecialKey.A);
            else if (key >= GHSpecialKey.Number0 && key <= GHSpecialKey.Number9)
                c = '0' + (key - GHSpecialKey.Number0);
            else
            {
                switch (key)
                {
                case GHSpecialKey.Period: c = '.'; break;
                case GHSpecialKey.Comma: c = ','; break;
                case GHSpecialKey.Plus: c = '+'; break;
                case GHSpecialKey.Minus: c = '-'; break;
                case GHSpecialKey.Backquote: c = '`'; break;
                case GHSpecialKey.Escape: return GHKeyIdentity.FromCharacter(27, false, isMeta, isShift, physicalKey);
                case GHSpecialKey.Enter: return GHKeyIdentity.FromCharacter(13, false, isMeta, isShift, physicalKey);
                case GHSpecialKey.Space: return GHKeyIdentity.FromCharacter(32, false, isMeta, isShift, physicalKey);
                case GHSpecialKey.Tab: return GHKeyIdentity.FromCharacter(9, false, isMeta, isShift, physicalKey);
                default: break;
                }
            }
            if (c == 0)
                return default(GHKeyIdentity);
            return GHKeyIdentity.FromCharacter(c, isCtrl, isMeta, isShift, physicalKey);
        }

        /* Whether the top modal page listens to physical keys. Main thread only. */
        public static bool IsPhysicalKeyListenerOnTop
        {
            get { return PageFromTopOfModalNavigationStack() is IPhysicalKeyListeningPage; }
        }

        /* Sends a physical key press or release, modifiers included, to the top modal page if it listens to them;
           text is what the press types, if known. Returns whether the page consumed the key. A key without a
           physical key is not sent. While a popup or file dialog is open only releases are sent. Modifier and
           lock keys, and the keys reserved for the system and Steam, are never consumed. Main thread only. */
        public static bool SendPhysicalKey(GHPhysicalKey key, bool isDown, string text)
        {
            if (key == GHPhysicalKey.None)
                return false;

            Page topPage = PageFromTopOfModalNavigationStack();
            IPhysicalKeyListeningPage listener = topPage as IPhysicalKeyListeningPage;
            if (listener == null)
                return false;

            bool dialogOpen = (topPage is IMessagePopupPage popupPage && popupPage.IsPopupOpen) || GHFileDialogHost.IsOpen;
            if (dialogOpen && isDown)
                return false;

            bool consumed = listener.HandlePhysicalKey(key, isDown, text);
            return consumed && !dialogOpen && !IsUnconsumablePhysicalKey(key);
        }

        private static bool IsUnconsumablePhysicalKey(GHPhysicalKey key)
        {
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return true;
            if (!IsDesktop)
                return false;
            if (WindowsKeyDown && !DisableWindowsKey)
                return true;
            if (AltDown && (key == GHPhysicalKey.Tab || key == GHPhysicalKey.F4))
                return true;
            if (IsSteam && (key == GHPhysicalKey.F12 || (key == GHPhysicalKey.Tab && (ShiftDown || CtrlDown))))
                return true;
            return false;
        }

        private static int _isKeyboardHookEnabled = 1;

        public static bool IsKeyboardHookEnabled { get { return Interlocked.CompareExchange(ref _isKeyboardHookEnabled, 0, 0) != 0; } set { Interlocked.Exchange(ref _isKeyboardHookEnabled, value ? 1 : 0); } }
    }
}
