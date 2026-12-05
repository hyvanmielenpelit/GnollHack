using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Forms;
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* Navigation: the modal page stack, pushing and popping pages on it, and the back button. The
       current main and game pages are in GHApp.cs */
    public static partial class GHApp
    {
        private static int _pushingModalPage = 0;
        public static bool PushingModalPage { get { return Interlocked.CompareExchange(ref _pushingModalPage, 0, 0) != 0; } set { Interlocked.Exchange(ref _pushingModalPage, value ? 1 : 0); } }

        public static INavigation Navigation
        {
            get
            {
                return App.Current?.
#if GNH_MAUI
                    Windows[0]?.
#else
                    MainPage?.
#endif
                    Navigation;
            }
        }

        public static async Task PopModalPageAsync()
        {
            try
            {
                var page = await Navigation.PopModalAsync();
                AppUtils.DisconnectIViewHandlers(page);
                if (page is GamePage gp)
                {
                    await gp.CleanupAsync();
                }
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
        }

        public static async Task PushModalPageAsync(Page page)
        {
            try
            {
                PushingModalPage = true;
                await Task.Yield();
                await Navigation.PushModalAsync(page);
                _platformService?.EnsureWindowFocus();
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                PushingModalPage = false;
            }
        }

        /* False when the page could not be presented; the page is then off the modal stack and its handlers are disconnected */
        public static async Task<bool> TryPushModalPageAsync(Page page)
        {
            bool pushed = false;
            try
            {
                PushingModalPage = true;
                await Task.Yield();
                await Navigation.PushModalAsync(page);
                pushed = true;
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                PushingModalPage = false;
            }

            if (pushed)
            {
                try
                {
                    _platformService?.EnsureWindowFocus();
                }
                catch (Exception ex)
                {
                    ReportCaughtException(ex);
                }
                return true;
            }

            await RemoveFailedModalPageAsync(page);
            return false;
        }

        /* MAUI keeps a page whose presentation threw on its modal stack */
        private static async Task RemoveFailedModalPageAsync(Page page)
        {
            try
            {
                INavigation navigation = Navigation;
                IReadOnlyList<Page> modalStack = navigation?.ModalStack;
                if (modalStack != null && modalStack.Count > 0 && modalStack[modalStack.Count - 1] == page)
                    await navigation.PopModalAsync(false);
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            AppUtils.DisconnectIViewHandlers(page);
            if (page is GamePage gp)
                await gp.CleanupAsync();
        }

        public static async Task PushModalPageAsync(Page page, bool animated)
        {
            try
            {
                await Task.Yield();
                await Navigation.PushModalAsync(page, animated);
                _platformService?.EnsureWindowFocus();
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
        }

        public static bool PopAllModalRequested = false; /* Always used from MainThread */
        public static async Task PopAllModalPagesAsync(bool animated)
        {
            try
            {
                bool popagain = false;
                do
                {
                    /* A page that closed itself while this loop awaited may have emptied the stack already */
                    if ((Navigation?.ModalStack?.Count ?? 0) == 0)
                        break;
                    var page = await Navigation.PopModalAsync(animated);
                    popagain = !(page is GamePage || page == null);
                    AppUtils.DisconnectIViewHandlers(page);
                    if (page is GamePage gp)
                    {
                        await gp.CleanupAsync();
                    }
                } while (popagain);
            }
            catch (Exception ex)
            {
                ReportCaughtException(ex);
            }
            finally
            {
                CurrentGamePage = null;
            }
        }

        public static async Task PopAllModalPagesAboveGamePageAsync()
        {
            try
            {
                Page topPage;
                while ((topPage = PageFromTopOfModalNavigationStack()) != null && !(topPage is GamePage))
                {
                    if (topPage is ICloseablePage)
                    {
                        (topPage as ICloseablePage)?.ClosePage();
                    }
                    else
                    {
                        await PopModalPageAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static event BackButtonHandler BackButtonPressed;

        public static async Task<bool> OnBackButtonPressed()
        {
            var handler = BackButtonPressed;
            if (handler != null)
            {
                var result = await handler.Invoke(App.Current, EventArgs.Empty);
                return result;
            }
            return true;
        }

        public static async Task<bool> EmptyBackButtonPressed(object sender, EventArgs e)
        {
            return await Task.FromResult(false);
        }

        public static bool IsPageOnTopOfModalNavigationStack(Page page)
        {
            Page topPage = PageFromTopOfModalNavigationStack();
            if (topPage == null)
                return false;
            return topPage == page;
        }

        /* The page that takes input: the top modal page, else the game page, else the main page; null before the main
           page exists */
        public static Page GetInputTargetPage()
        {
            Page top = PageFromTopOfModalNavigationStack();
            if (top == null)
                top = CurrentGamePage;
            if (top == null)
                top = CurrentMainPage;
            return top;
        }

        public static Page PageFromTopOfModalNavigationStack()
        {
            Page topPage = null;
            try
            {
                //var stack = Navigation?.ModalStack;
                //topPage = (stack?.Count ?? 0) <= 0 ? null : stack[stack.Count - 1];
                topPage = Navigation?.ModalStack?.LastOrDefault(); /* Same using Linq */
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            return topPage;
        }
    }

    public delegate Task<bool> BackButtonHandler(object sender, EventArgs e);
}
