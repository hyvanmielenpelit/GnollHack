using System;
using System.Diagnostics;
using Foundation;
using GnollHackX;
using UIKit;

namespace GnollHackM;

/* iOS reports no hardware keyboard layout, so ReadCurrentLayout returns null and the shared code picks the built-in
   table for CurrentLanguage: the language of the first active text input mode, else the first preferred language.
   Main thread. */
internal sealed class GHiOSKeyboardLayout : IGHKeyboardLayoutReader
{
    public GHKeyboardLayout ReadCurrentLayout()
    {
        return null;
    }

    public string CurrentLanguage
    {
        get
        {
            try
            {
                UITextInputMode[] modes = UITextInputMode.ActiveInputModes;
                if (modes != null && modes.Length > 0)
                {
                    string language = modes[0]?.PrimaryLanguage;
                    /* Emoji and dictation input modes name no language */
                    if (!string.IsNullOrEmpty(language) && language != "emoji" && language != "dictation")
                        return language;
                }
                string[] preferred = NSLocale.PreferredLanguages;
                if (preferred != null && preferred.Length > 0 && !string.IsNullOrEmpty(preferred[0]))
                    return preferred[0];
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHiOSKeyboardLayout: " + ex.Message);
            }
            return null;
        }
    }
}
