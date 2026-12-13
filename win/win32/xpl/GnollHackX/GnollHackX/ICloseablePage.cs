using System;
using System.Collections.Generic;
using System.Text;

#if GNH_MAUI
using GnollHackX;

namespace GnollHackM
#else
using System.Threading.Tasks;

namespace GnollHackX
#endif
{
    public interface ICloseablePage
    {
        void ClosePage();
    }
    public interface IMessagePopupPage
    {
        bool IsPopupOpen { get; }
        void ClosePopup();
        bool SendKeyToPopup(int key, bool isCtrl, bool isMeta);
        bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift);
#if GNH_MAUI
        Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null, Microsoft.Maui.Graphics.Color titleColor = null, bool acceptEnterSpaceForOkCancel = false);
#else
        Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null, Xamarin.Forms.Color? titleColor = null, bool acceptEnterSpaceForOkCancel = false);
#endif
    }
    public interface IKeyPressHandlingPage
    {
        bool HandleKeyPress(int key, bool isCtrl, bool isMeta);
    }
    public interface ISpecialKeyPressHandlingPage
    {
        bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift);
    }
    /* A page that sees every physical key press and release, modifiers included, before the key is
       routed as a character or special key; returns true when it consumed the key */
    public interface IPhysicalKeyListeningPage
    {
        bool HandlePhysicalKey(GHPhysicalKey key, bool isDown, string text);
    }
}
