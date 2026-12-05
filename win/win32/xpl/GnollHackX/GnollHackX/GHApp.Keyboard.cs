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

        public static bool CtrlDown { get { return Interlocked.CompareExchange(ref _ctrlDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _ctrlDown, value ? 1 : 0); } }

        public static bool AltDown { get { return Interlocked.CompareExchange(ref _altDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _altDown, value ? 1 : 0); } }

        public static bool ShiftDown { get { return Interlocked.CompareExchange(ref _shiftDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _shiftDown, value ? 1 : 0); } }

        public static bool WindowsKeyDown { get { return Interlocked.CompareExchange(ref _windowsKeyDown, 0, 0) != 0; } set { Interlocked.Exchange(ref _windowsKeyDown, value ? 1 : 0); } }

        public static bool SendKeyPress(int key, bool isCtrl, bool isMeta)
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

        public static bool SendSpecialKeyPress(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift)
        {
            /* Special unblocked keypresses on desktop */
            if (IsDesktop)
            {
                if (spkey == GHSpecialKey.Tab && isMeta) /* Windows switch apps */
                    return false;
                if (spkey == GHSpecialKey.F4) /* Windows close window */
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

        private static int _isKeyboardHookEnabled = 1;

        public static bool IsKeyboardHookEnabled { get { return Interlocked.CompareExchange(ref _isKeyboardHookEnabled, 0, 0) != 0; } set { Interlocked.Exchange(ref _isKeyboardHookEnabled, value ? 1 : 0); } }
    }
}
