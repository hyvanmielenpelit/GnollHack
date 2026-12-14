using System;
using System.Collections.Generic;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Forms;
#endif

namespace GnollHackX
{
    /* A page with unsaved work that it saves when the app exits without a game running */
    public interface ISavesOnAppExit
    {
        /* Main thread; must not wait for the user */
        void SaveOnAppExit();
    }

    public static class SavesOnAppExit
    {
        /* Main thread: calls SaveOnAppExit on every page on the modal navigation stack that implements it, from the
           top down. A failure is logged and the next page is still saved. */
        public static void SaveModalPages()
        {
            IReadOnlyList<Page> modalStack = null;
            try
            {
                modalStack = GHApp.Navigation?.ModalStack;
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("SaveModalPages: " + ex.Message);
            }
            if (modalStack == null || modalStack.Count == 0)
                return;

            Page[] pages = new Page[modalStack.Count];
            int i;
            for (i = 0; i < pages.Length; i++)
                pages[i] = modalStack[i];

            for (i = pages.Length - 1; i >= 0; i--)
            {
                ISavesOnAppExit page = pages[i] as ISavesOnAppExit;
                if (page == null)
                    continue;
                try
                {
                    page.SaveOnAppExit();
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("SaveModalPages: " + pages[i].GetType().Name + ": " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
            }
        }
    }
}
