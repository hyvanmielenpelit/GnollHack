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
    /* Ending a game: returning to the main menu, Cleanup and CleanupAsync with the paint guard they wait on,
       disposing paint resources, stopping canvas animations, and shutting down the canvas views. */
    public partial class GamePage
    {
        private async Task ReturnToMainMenu()
        {
            GHApp.AddSentryBreadcrumb("ReturnToMainMenu", GHConstants.SentryGnollHackGeneralCategoryName);
            try
            {
                /* These need to be returned to their non-game default values */
                GHApp.TournamentMode = Preferences.Get("TournamentMode", false);
                GHApp.SetMirroredOptionsToDefaults();
                /* These need to be set also here in the case game over was fast forwarded */
                Preferences.Set("WentToSleepWithGameOn", false);
                Preferences.Set("GameSaveResult", 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }

            StopKeyListening();
            if (MainPageBackgroundNeedsUpdate)
            {
                _mainPage.UpdateMainScreenBackgroundStyle();
                MainPageBackgroundNeedsUpdate = false;
            }
            _mainPage.UpdateLayout();
            _mainPage.ActivateLocalGameButton();
            GHApp.FmodService.UnloadBanks(sound_bank_loading_type.Music);
            if (GHApp.GameMuteMode)
                GHApp.GameMuteMode = false;
            //GHApp.CurrentGamePage = null;
            //GHApp.ReportLockDataResults();
            /* MainPage shows again only when no other modal page lies below this one; under another
               page the main screen music plays, and the carousel starts when that page closes */
            var modalStack = GHApp.Navigation?.ModalStack;
            if (modalStack == null || modalStack.Count == 0 || modalStack[0] == this)
                _mainPage.PlayMainScreenVideoAndMusic(); /* Just to be doubly sure */
            else
                AppUtils.PlayMainScreenMusic();
            bool fastForward = FastForwardRequested;
            if (fastForward && GHApp.IsAndroid) /* FragmentManager cannot deal with closing pages when going to sleep; needs to be done with a delay after returning */
            {
                GHApp.PopAllModalRequested = true;
            }
            else
            {
                await GHApp.PopAllModalPagesAsync(!fastForward);
            }
            /* After a completed pop, CleanupAsync has already shut the canvases down */
            ShutDownCanvasViews();
            GHApp.CurrentGHGame = null;
            IsGameOn = false;
            if (GHApp.DoAppExitOnReturn)
                _mainPage.ForceCloseApp();
            else
            {
                _mainPage.DisplaySaveFailedOnBackgroundInfo();
                _mainPage.DisplayAchievementsGained();
            }
            await _mainPage.StartGeneralTimerAsync(); /* Just to be doubly sure */
        }

        private int _isCleanedUp = 0;
        private const int CleanupPaintWaitIntervalMs = 16;
        private const int CleanupPaintWaitMaxMs = 1000;

        /* For callers that have already stopped all canvas paints */
        public void Cleanup()
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 1, 0) != 0) return;

            DisposePaintResources();
        }

        /* Waits for map, menu, text and command paints in progress before disposing the resources they draw with */
        public async Task CleanupAsync()
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 1, 0) != 0) return;

            ShutDownCanvasViews();

            /* Each flag is kept once taken, so any later paint of that canvas returns at once */
            bool mapTaken = false, menuTaken = false, textTaken = false, commandTaken = false;
            int waitedMs = 0;
            while (true)
            {
                if (!mapTaken)
                    mapTaken = Interlocked.CompareExchange(ref _isMainCanvasDrawing, 1, 0) == 0;
                if (!menuTaken)
                    menuTaken = Interlocked.CompareExchange(ref _isMenuCanvasDrawing, 1, 0) == 0;
                if (!textTaken)
                    textTaken = Interlocked.CompareExchange(ref _isTextCanvasDrawing, 1, 0) == 0;
                if (!commandTaken)
                    commandTaken = Interlocked.CompareExchange(ref _isCommandCanvasDrawing, 1, 0) == 0;
                if (mapTaken && menuTaken && textTaken && commandTaken)
                    break;
                if (waitedMs >= CleanupPaintWaitMaxMs)
                {
                    GHApp.MaybeWriteGHLog("GamePage.CleanupAsync: Paint still in progress ("
                        + (mapTaken ? "" : "map ") + (menuTaken ? "" : "menu ") + (textTaken ? "" : "text ")
                        + (commandTaken ? "" : "command") + "), resources left undisposed");
                    return;
                }
                await Task.Delay(CleanupPaintWaitIntervalMs);
                waitedMs += CleanupPaintWaitIntervalMs;
            }

            DisposePaintResources();
            if (GHApp.LowMemoryPolicyActive && !GHApp.GameStarted)
                GHApp.ReleaseTileSheets();
        }

        /* Never waits: false if the page is cleaned up or the canvas is already painting */
        private bool TryBeginAuxiliaryPaint(ref int paintFlag)
        {
            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0)
                return false;
            if (Interlocked.CompareExchange(ref paintFlag, 1, 0) != 0)
                return false;
            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0)
            {
                /* Cleanup started in between and is waiting for this flag */
                Interlocked.Exchange(ref paintFlag, 0);
                return false;
            }
            return true;
        }

        private void DisposePaintResources()
        {
            /* Each section has its own try/catch so a failure in one
             * does not prevent the remaining resources from being released. */

            try
            {
                /* Dispose of all cached bitmaps */
                /* UI thread; waits at most for one jar draw on a paint thread */
                lock (_saveAutoDrawLock)
                {
                    _paintBitmap?.Dispose();
                    ClearAutoDrawCache();
                }
                _tempBitmap?.Dispose();
                foreach (SKImage bmp in _savedRects.Values)
                    bmp?.Dispose();
                _savedRects.Clear();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup bitmap error: " + ex.Message);
            }

            try
            {
                ClearColorFilterCaches();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup color filter error: " + ex.Message);
            }

            try
            {
                /* Dispose of cached paint instances */
                _mapPaint?.Dispose();
                _mapUiPaint?.Dispose();
                _mapOrbPaint?.Dispose();
                _radialOrbPaint?.Dispose();
                _radialOrbLayerPaint?.Dispose();
                _radialOrbTextPaint?.Dispose();
                _cmdPaint?.Dispose();
                _mapTextPaint?.Dispose();
                _menuTextPaint?.Dispose();
                _textCanvasTextPaint?.Dispose();
                _cmdTextPaint?.Dispose();
                _tipTextPaint?.Dispose();
                _dashboardTextPaint?.Dispose();
                _debugDashboard?.Dispose();
                _menuDashboardTextPaint?.Dispose();
                _menuDebugDashboard?.Dispose();
                _menuGamepadFocusGlowPaint?.Dispose();
                _menuGamepadFocusFillPaint?.Dispose();
                _menuGamepadFocusImagePaint?.Dispose();
                _itemTwinklePaint?.Dispose();
                _itemTwinklePaint = null;
                for (int i = 0; i < _itemPixmaps.Length; i++)
                {
                    _itemPixmaps[i]?.Dispose();
                    _itemPixmaps[i] = null;
                    _itemPixmapSources[i] = null;
                    _itemPixmapUsable[i] = false;
                }
                _itemTileOpacity.Clear();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup paint error: " + ex.Message);
            }

            try
            {
                /* Dispose of cached mask filters */
                _blur?.Dispose();
                _lookBlur?.Dispose();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("GamePage.Cleanup filter error: " + ex.Message);
            }
        }

        public void StopCanvasAnimations()
        {
            StopMainCanvasAnimation();
            StopCommandCanvasAnimation();
            StopMenuCanvasAnimation();
            StopTextCanvasAnimation();
        }

        private int _canvasViewsShutDown = 0;
        public bool CanvasViewsShutDown { get { return Interlocked.CompareExchange(ref _canvasViewsShutDown, 0, 0) != 0; } }
        public void ShutDownCanvasViews()
        {
            Interlocked.Exchange(ref _canvasViewsShutDown, 1);
            MainCanvasView.ShutDown();
            MenuCanvas.ShutDown();
            TextCanvas.ShutDown();
            CommandCanvas.ShutDown();
            ShutDownRadial();
        }
    }
}
