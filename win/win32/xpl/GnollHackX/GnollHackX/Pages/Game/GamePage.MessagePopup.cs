using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    /* IMessagePopupPage: showing and closing the page's message popup and passing keys to it. */
    public partial class GamePage
    {
        /* IMessagePopupPage implementation */
        public bool IsPopupOpen => MessagePopup.IsPopupOpen;
        public void ClosePopup() => MessagePopup.ClosePopup();
        public bool SendKeyToPopup(int key, bool isCtrl, bool isMeta) => MessagePopup.SendKeyToPopup(key, isCtrl, isMeta);
        public bool SendSpecialKeyToPopup(GHSpecialKey spkey, bool isCtrl, bool isMeta, bool isShift) => MessagePopup.SendSpecialKeyToPopup(spkey, isCtrl, isMeta, isShift);

        /* Game requests are polled in batches and awaited together with Task.WhenAll, so more
           than one message box can be requested at the same time. MessagePopupView holds only
           a single TaskCompletionSource, and showing a new popup on top of an open one would
           resolve the earlier one as false even when it has no Cancel button, sending a wrong
           answer back to the C core. Close the previous popup explicitly instead: ClosePopup
           answers it with Cancel, or with the only button if Cancel is not shown. It is a
           no-op when no popup is open. */
        public Task<bool> ShowMessagePopupAsync(string title, string message, string okButtonText, string cancelButtonText = null,
#if GNH_MAUI
            Color titleColor = null,
#else
            Color? titleColor = null,
#endif
            bool acceptEnterSpaceForOkCancel = false)
        {
            MessagePopup.ClosePopup();
            return MessagePopup.ShowMessagePopupAsync(title, message, okButtonText, cancelButtonText, titleColor, acceptEnterSpaceForOkCancel);
        }

        /* Shown only when no other message popup is open: replacing one would answer it */
        public bool ShowResourceWarningPopup()
        {
            if (MessagePopup.IsPopupOpen)
                return false;
            _ = MessagePopup.ShowMessagePopupAsync("Resources Running Low",
                "GnollHack is using an unusually large amount of system resources. Please save your game and restart GnollHack.",
                "OK", null, GHColors.Orange);
            GHApp.AddSentryBreadcrumb("Popup: Resources Running Low", GHConstants.SentryGnollHackGeneralCategoryName);
            return true;
        }
    }
}
