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
    /* Requests: PollRequestQueue, which dispatches the engine's requests, with its helpers, and the handlers
       it calls: the game windows and message history, save file tracking, dialogs and the direction and
       number pad overlays, asking a name and the rip page, fades to and from black, debug logs, and panic and
       crash reports. */
    public partial class GamePage
    {
        private List<Task> PollRequestQueue()
        {
            List<Task> tasks = null;
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                GHRequest req;
                bool timelineOn = GHFrameTimeline.IsEnabled;
                long requestWorkStart = 0;
                GHContentEvent requestEvents = GHContentEvent.None;
                while (curGame.RequestQueue.TryDequeue(out req))
                {
                    if (timelineOn)
                    {
                        if (requestWorkStart == 0)
                            requestWorkStart = Stopwatch.GetTimestamp();
                        requestEvents |= ContentEventOf(req.RequestType);
                    }
                    try
                    {
                        if (IsRadialMenuOpen && ClosesRadialMenu(req.RequestType))
                            DismissRadialMenu(GHRadialCloseReason.Superseded);
                        switch (req.RequestType)
                        {
                            case GHRequestType.PrintHistory:
                                PrintHistory(req.MessageHistory);
                                break;
                            case GHRequestType.PrintHistoryItem:
                                //PrintHistoryItem(req.MessageHistoryItem);
                                break;
                            case GHRequestType.PrintTopLine:
                                PrintTopLine(req.RequestString, req.RequestStringAttributes);
                                break;
                            case GHRequestType.ShowYnResponses:
                                ShowYnResponses(req.RequestInt, req.RequestAttr, req.RequestNhColor, req.RequestGlyph, req.TitleString, req.RequestString, req.Responses, req.ResponseDescriptions, req.IntroLineString, req.RequestFlags, req.RequestDefaultResponse);
                                break;
                            case GHRequestType.HideYnResponses:
                                HideYnResponses();
                                break;
                            case GHRequestType.ShowDirections:
                                _directionPromptVerb = req.RequestString;
                                _directionPromptObject = req.RequestString2;
                                DoShowDirections();
                                OpenGamepadDirectionRadialForPrompt();
                                break;
                            case GHRequestType.HideDirections:
                                DoHideDirections();
                                if (IsGamepadDirectionRadial(_radialState.Definition))
                                    DismissRadialMenu(GHRadialCloseReason.Superseded);
                                break;
                            case GHRequestType.GetChar:
                                GetChar();
                                break;
                            case GHRequestType.AskName:
                                EnqueueTask(ref tasks, AskName(req.RequestString, req.RequestString2, req.RequestString3));
                                break;
                            case GHRequestType.HideAskNamePage:
                                EnqueueTask(ref tasks, HideAskNamePage());
                                break;
                            case GHRequestType.GetLine:
                                GetLine(req.RequestString, req.PlaceHolderString, req.DefValueString, req.IntroLineString, req.InitialTextString, req.RequestInt, req.RequestAttr, req.RequestNhColor);
                                break;
                            case GHRequestType.HideGetLine:
                                HideGetLine();
                                break;
                            case GHRequestType.EnterGetLineText:
                                EnterGetLineText(req.RequestString);
                                break;
                            case GHRequestType.ReturnToMainMenu:
                                //IsGameOn = false;
                                MainGrid.IsEnabled = false;
                                //ClearMap();
                                StopCanvasAnimations();
                                StopTimers();
                                //CurrentGame = null;
                                //GHApp.CurrentGHGame = null;
                                GHApp.GameStarted = false;
                                GHDiagnosticsScheduler.RaiseHeavySpot(GHDiagnosticsSpotNames.GameEnd);
                                if (PlayingReplay)
                                    DeviceDisplay.KeepScreenOn = false;
                                EnqueueTask(ref tasks, ReturnToMainMenu());
                                break;
                            case GHRequestType.RestartGame:
                                EnqueueTask(ref tasks, RestartGame());
                                break;
                            case GHRequestType.RestartReplay:
                                EnqueueTask(ref tasks, RestartReplay());
                                break;
                            case GHRequestType.RestartGameAfterPageDestruction:
                                EnqueueTask(ref tasks, RestartGameAfterPageDestruction());
                                break;
                            case GHRequestType.ShowMenuPage:
                                EnqueueTask(ref tasks, ShowMenuCanvas(req.RequestMenuInfo != null ? req.RequestMenuInfo : new GHMenuInfo(ghmenu_styles.GHMENU_STYLE_GENERAL), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideMenuPage:
                                EnqueueTask(ref tasks, DelayedMenuHide());
                                break;
                            case GHRequestType.ShowOutRipPage:
                                EnqueueTask(ref tasks, ShowOutRipPage(req.RequestOutRipInfo != null ? req.RequestOutRipInfo : new GHOutRipInfo("", 0, "", ""), req.RequestingGHWindow));
                                break;
                            case GHRequestType.HideOutRipPage:
                                EnqueueTask(ref tasks, HideOutRipPage());
                                break;
                            case GHRequestType.DestroyWindowView:
                                DestroyWindowView(req.RequestInt);
                                break;
                            case GHRequestType.DisplayWindowView:
                                EnqueueTask(ref tasks, DisplayWindowView(req.RequestInt));
                                break;
                            case GHRequestType.HideTextWindow:
                                EnqueueTask(ref tasks, DelayedTextHide());
                                break;
                            case GHRequestType.HideLoadingScreen:
                                HideLoadingScreen();
                                break;
                            case GHRequestType.ClearContextMenu:
                                //ClearContextMenu();
                                break;
                            case GHRequestType.AddContextMenu:
                                //AddContextMenu(req.ContextMenuData);
                                break;
                            case GHRequestType.DisplayFloatingText:
                                DisplayFloatingText(req.FloatingTextData);
                                break;
                            case GHRequestType.DisplayScreenText:
                                DisplayScreenText(req.ScreenTextData);
                                break;
                            case GHRequestType.DisplayPopupText:
                                DisplayPopupText(req.ScreenTextData);
                                break;
                            case GHRequestType.HidePopupText:
                                HidePopupGrid();
                                break;
                            case GHRequestType.DisplayGUIEffect:
                                DisplayGUIEffect(req.GUIEffectData);
                                break;
                            case GHRequestType.ShowSkillButton:
                                //lSkillButton.IsVisible = true;
                                break;
                            case GHRequestType.HideSkillButton:
                                //lSkillButton.IsVisible = false;
                                break;
                            case GHRequestType.FadeToBlack:
                                EnqueueTask(ref tasks, FadeToBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.FadeFromBlack:
                                EnqueueTask(ref tasks, FadeFromBlack((uint)req.RequestInt));
                                break;
                            case GHRequestType.SetToBlack:
                                SetToBlack();
                                break;
                            case GHRequestType.ShowGUITips:
                                ShowGUITips(true);
                                break;
                            case GHRequestType.CrashReport:
                                EnqueueTask(ref tasks, ReportCrashDetected());
                                break;
                            case GHRequestType.Panic:
                                EnqueueTask(ref tasks, ReportPanic(req.RequestString));
                                break;
                            case GHRequestType.Message:
                                EnqueueTask(ref tasks, ShowMessage(req.TitleString, req.RequestString));
                                break;
                            case GHRequestType.YnConfirmation:
                                EnqueueTask(ref tasks, YnConfirmation(req.TitleString, req.RequestString, req.RequestString2, req.DefValueString));
                                break;
                            case GHRequestType.DisplayConditionText:
                                DisplayConditionText(req.ConditionTextData);
                                break;
                            case GHRequestType.DisplayScreenFilter:
                                DisplayScreenFilter(req.ScreenFilterData);
                                break;
                            case GHRequestType.SaveAndDisableTravelMode:
                                _savedMapTravelMode = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelMode:
                                if (MapTravelMode != _savedMapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveAndDisableTravelModeOnLevel:
                                _savedMapTravelModeOnLevel = MapTravelMode;
                                if (MapTravelMode)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.RestoreTravelModeOnLevel:
                                if (MapTravelMode != _savedMapTravelModeOnLevel)
                                    ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty);
                                break;
                            case GHRequestType.PostDiagnosticData:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostGameStatus:
                                _mainPage.EnqueuePost(new GHPost(0, req.RequestType == GHRequestType.PostGameStatus, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostXlogEntry:
                                _mainPage.EnqueuePost(new GHPost(1, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostBonesFile:
                                _mainPage.EnqueuePost(new GHPost(2, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.PostReplayFile:
                                _mainPage.EnqueuePost(new GHPost(3, true, req.RequestInt, req.RequestInt2, req.RequestString, null, false));
                                break;
                            case GHRequestType.DebugLog:
                                WriteDebugLog(req.RequestString, req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.CloseAllDialogs:
                                CloseAllDialogs();
                                break;
                            case GHRequestType.UseLongerMessageHistory:
                                LongerMessageHistory = req.RequestBool;
                                GHApp.SavedLongerMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.UseHideMessageHistory:
                                HideMessageHistory = req.RequestBool;
                                GHApp.SavedHideMessageHistory = req.RequestBool;
                                break;
                            case GHRequestType.InformRecordingWentOff:
                                GHApp.RecordGame = false;
                                try
                                {
                                    Preferences.Set("RecordGame", false);
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine(ex);
                                }
                                EnqueueTask(ref tasks, InformRecordingWentOff());
                                break;
                            case GHRequestType.ToggleMenuPositionSaving:
                                ToggleMenuPositionSaving(req.RequestInt, req.RequestInt2);
                                break;
                            case GHRequestType.ClipAround:
                                SetTargetClip(req.RequestInt, req.RequestInt2, req.RequestBool, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
                                break;
                            case GHRequestType.GameEnded:
                                GameEnded = true;
                                break;
                            case GHRequestType.ZoomNormal:
                                SetZoomNormal();
                                break;
                            case GHRequestType.ZoomIn:
                                ZoomIn();
                                break;
                            case GHRequestType.ZoomOut:
                                ZoomOut();
                                break;
                            case GHRequestType.ZoomMini:
                                SetZoomMini();
                                break;
                            case GHRequestType.ZoomHalf:
                                SetZoomHalf();
                                break;
                            case GHRequestType.ZoomToScale:
                                break;
                            case GHRequestType.SaveZoom:
                                break;
                            case GHRequestType.RestoreZoom:
                                break;
                            case GHRequestType.ToggleZoomMini:
                                ToggleZoomMiniButton_Clicked(this, EventArgs.Empty);
                                break;
                            case GHRequestType.SaveFileTrackingSave:
                                EnqueueTask(ref tasks, DoSaveFileTrackingSave(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.SaveFileTrackingLoad:
                                EnqueueTask(ref tasks, DoSaveFileTrackingLoad(req.RequestLong, req.RequestString, req.RequestLong2, req.RequestString2));
                                break;
                            case GHRequestType.ClearPetData:
                                //ClearPetData();
                                break;
                            case GHRequestType.AddPetData:
                                //AddPetData(req.MonstInfoData);
                                break;
                            case GHRequestType.UpdateGHWindow:
                                UpdateGHWindow(req.RequestInt, req.RequestingGHWindow);
                                break;
                            case GHRequestType.UpdateGHWindowVisibility:
                                UpdateGHWindowVisibility(req.RequestInt, req.RequestBool);
                                break;
                            case GHRequestType.KeyboardFocus:
                                GHApp.DoKeyboardFocus();
                                break;
                            case GHRequestType.UpdateShortcutLabels:
                                DoUpdateButtonShortcutLabels();
                                break;
                            case GHRequestType.GameEnteredMoveloop:
                                GameEnteredMoveloop = true;
                                break;
                            case GHRequestType.ProcessPendingAchievements:
                                GHApp.ProcessPendingAchievements();
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        /* Probably we should have a better handling of failed requests, but this is difficult so in order not to get requests that fail continuously, degrading performance */
                        Debug.WriteLine(ex);
                    }
                }
                if (requestWorkStart != 0)
                    GHFrameTimeline.AddRequestWork(requestEvents, Stopwatch.GetTimestamp() - requestWorkStart);
            }
            return tasks;
        }

        private void EnqueueTask(ref List<Task> tasks, Task task)
        {
            if (tasks == null)
                tasks = new List<Task>();
            tasks.Add(task);
        }

        /* The frame timeline's category for the content a request brings */
        private static GHContentEvent ContentEventOf(GHRequestType requestType)
        {
            switch (requestType)
            {
                case GHRequestType.DisplayFloatingText:
                    return GHContentEvent.FloatingText;
                case GHRequestType.DisplayScreenText:
                case GHRequestType.DisplayPopupText:
                case GHRequestType.HidePopupText:
                    return GHContentEvent.ScreenText;
                case GHRequestType.DisplayConditionText:
                    return GHContentEvent.ConditionText;
                case GHRequestType.DisplayGUIEffect:
                    return GHContentEvent.GuiEffect;
                case GHRequestType.DisplayScreenFilter:
                case GHRequestType.FadeToBlack:
                case GHRequestType.FadeFromBlack:
                case GHRequestType.SetToBlack:
                    return GHContentEvent.ScreenFilter;
                case GHRequestType.PrintHistory:
                case GHRequestType.PrintHistoryItem:
                case GHRequestType.PrintTopLine:
                    return GHContentEvent.Message;
                case GHRequestType.ClipAround:
                case GHRequestType.ZoomNormal:
                case GHRequestType.ZoomIn:
                case GHRequestType.ZoomOut:
                case GHRequestType.ZoomMini:
                case GHRequestType.ZoomHalf:
                case GHRequestType.ZoomToScale:
                case GHRequestType.ToggleZoomMini:
                    return GHContentEvent.ViewChange;
                case GHRequestType.ShowMenuPage:
                case GHRequestType.HideMenuPage:
                case GHRequestType.DisplayWindowView:
                case GHRequestType.DestroyWindowView:
                case GHRequestType.HideTextWindow:
                case GHRequestType.UpdateGHWindow:
                case GHRequestType.UpdateGHWindowVisibility:
                    return GHContentEvent.Window;
                default:
                    return GHContentEvent.OtherRequest;
            }
        }

        private readonly object _localWindowLock = new object();
        private GHPublishedWindow[] _localGHWindows = new GHPublishedWindow[GHConstants.MaxGHWindows];
        private int _localMapWindowId = 0;
        private int _localMessageWindowId = 0;
        private int _localStatusWindowId = 0;
        public void UpdateGHWindow(int winid, GHPublishedWindow ghWindow)
        {
            if (ghWindow == null)
                return;
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            lock (_localWindowLock)
            {
                GHPublishedWindow oldWin = _localGHWindows[winid];
                if (ghWindow.AutoPlacement && oldWin != null)
                {
                    ghWindow.Left = oldWin.Left;
                    ghWindow.Top = oldWin.Top;
                }
                _localGHWindows[winid] = ghWindow;
                switch(ghWindow.WindowType)
                {
                    case GHWinType.Map:
                        _localMapWindowId = winid;
                        break;
                    case GHWinType.Message:
                        _localMessageWindowId = winid;
                        break;
                    case GHWinType.Status:
                        _localStatusWindowId = winid;
                        break;
                    default:
                        break;
                }
            }
        }
        private void UpdateGHWindowVisibility(int winid, bool isVisible)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            lock (_localWindowLock)
            {
                if (_localGHWindows[winid] != null)
                    _localGHWindows[winid].Visible = isVisible;
            }
        }
        public void GetWindowIds(out int mapWindowId, out int messageWindowId, out int statusWindowId)
        {
            lock (_localWindowLock)
            {
                mapWindowId = _localMapWindowId;
                messageWindowId = _localMessageWindowId;
                statusWindowId = _localStatusWindowId;
            }
        }

        public async Task DoSaveFileTrackingSave(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (string.IsNullOrEmpty(fileName))
            {
                await AppUtils.DisplayMessageBox(this, "No File Name for Save File Tracking", "The file name for save file tracking is null or empty. Aborting tracking after saving.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, 10));
                return;
            }

            if (!await CheckSaveFileTrackingCredentials(GHRequestType.SaveFileTrackingSave))
                return;

            while (!GHApp.HasInternetAccess)
            {
                bool retry = await AppUtils.DisplayMessageBox(this, "No Internet for Save File Tracking",
                    "Save file tracking needs an internet connection to register this save on the server. Switch the internet on and select Retry."
                    + "\n\nIf you skip, this save is not registered, and when you load it you will be asked to mark it unsuccessfully tracked.",
                    "Retry", "Skip");
                if (!retry)
                {
                    GHApp.MaybeWriteGHLog("Save file tracking skipped on save: no internet connection");
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, 13));
                    return;
                }
            }

            SendResult res = await GHApp.SendSaveFileTrackingSaveRequest(this, timeStamp, fileName, fileLength, sha256hash);
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingSave, res.IsSuccess ? 0 : res.IsException ? 1000 : (int)res.StatusCode));
        }

        public async Task DoSaveFileTrackingLoad(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (string.IsNullOrEmpty(fileName))
            {
                await AppUtils.DisplayMessageBox(this, "No File Name for Save File Tracking", "The file name for save file tracking is null or empty. Aborting tracking after loading.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 10));
                return;
            }
            if (!File.Exists(fileName + GHConstants.SaveFileTrackingSuffix))
            {
                await AppUtils.DisplayMessageBox(this, "No Tracking File for Save File", "The tracking file for the save file \'" + fileName + "' does not exist. Aborting tracking after loading.", "OK");
                curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 11));
                return;
            }

            if (!await CheckSaveFileTrackingCredentials(GHRequestType.SaveFileTrackingLoad))
                return;

            while (!GHApp.HasInternetAccess)
            {
                bool retry = await AppUtils.DisplayMessageBox(this, "No Internet for Save File Tracking",
                    "Save file tracking needs an internet connection to verify this save on the server. Switch the internet on and select Retry."
                    + "\n\nIf you cancel, you will be asked whether to mark this save unsuccessfully tracked or return to the main menu.",
                    "Retry", "Cancel");
                if (!retry)
                {
                    GHApp.MaybeWriteGHLog("Save file tracking cancelled on load: no internet connection");
                    curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, 13));
                    return;
                }
            }

            SendResult res = await GHApp.SendSaveFileTrackingLoadRequest(this, timeStamp, fileName, fileLength, sha256hash);
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SaveFileTrackingLoad, res.IsSuccess ? 0 : res.IsException ? 1000 : (int)res.StatusCode));
        }

        /* Response code 12: tracking skipped because the account credentials are blank.
           13: tracking skipped because there is no internet connection.
           10 and 11 are the file-name and tracking-file checks above. */
        private async Task<bool> CheckSaveFileTrackingCredentials(GHRequestType requestType)
        {
            if (GHApp.HasXlogCredentials)
                return true;

            bool hasNoUserName = string.IsNullOrWhiteSpace(GHApp.XlogUserName);
            bool hasNoPassword = string.IsNullOrWhiteSpace(GHApp.XlogPassword);
            string missing = hasNoUserName && hasNoPassword ? "user name and password are" : hasNoUserName ? "user name is" : "password is";
            await AppUtils.DisplayMessageBox(this, "Save File Tracking Credentials Missing", "Your GnollHack account " + missing + " missing but save file tracking is on. Please go to Settings and either switch save file tracking off or add user name and password under Server Posting section.", "OK");
            GHApp.MaybeWriteGHLog("Save file tracking skipped: account credentials are not set (" + requestType + ")");
            GHGame curGame = GHApp.CurrentGHGame;
            curGame.ResponseQueue.Enqueue(new GHResponse(curGame, requestType, 12));
            return false;
        }

        private async Task InformRecordingWentOff()
        {
            await AppUtils.DisplayMessageBox(this, "Recording Switched Off", "Game recording has been switched off due to critically low disk space.", "OK");
        }

        private void CloseAllDialogs()
        {
            StopMenuCanvasAnimation();
            StopTextCanvasAnimation();

            TextGrid.IsVisible = false;
            MenuGrid.IsVisible = false;
            MenuWindowGlyphImage.StopAnimation();
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
            if (GetLineGrid.IsVisible)
                GHScreenKeyboard.Hide();
            GetLineGrid.IsVisible = false;
            PopupGrid.IsVisible = false;
            TextWindowGlyphImage.StopAnimation();
            YnGrid.IsVisible = false;
            DoHideDirections();

            if (!LoadingGrid.IsVisible && ( !IsMainCanvasOn || /* !MainGrid.IsVisible || */ (!MainCanvasView.AnimationIsRunning("GeneralAnimationCounter") && !GHApp.UsePlatformRenderLoop)))
            {
                //MainGrid.IsVisible = true;
                IsMainCanvasOn = true;
                RefreshScreen = true;
                StartMainCanvasAnimation();
            }
        }

        private void WriteDebugLog(string log_str, int log_type, int log_param)
        {
            if (!string.IsNullOrWhiteSpace(log_str))
            {
                switch (log_type)
                {
                    default:
                    case (int)debug_log_types.DEBUGLOG_GENERAL: /* Both release and debug modes */
                        GHApp.MaybeWriteGHLog(log_str);
                        break;
                    case (int)debug_log_types.DEBUGLOG_DEBUG_ONLY: /* Debug mode only */
#if DEBUG
                        GHApp.MaybeWriteGHLog(log_str);
#endif
                        break;
                    case (int)debug_log_types.DEBUGLOG_FILE_DESCRIPTOR:
                        break;
                }
            }
        }

        private void DestroyWindowView(int winid)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            GHPublishedWindow win = null;
            lock (_localWindowLock)
            {
                win = _localGHWindows[winid];
            }
            if (win != null)
            {
                _localGHWindows[winid] = null;
                win.Visible = false;
                switch (win.WindowType)
                {
                    case GHWinType.Map:
                        _localMapWindowId = 0;
                        break;
                    case GHWinType.Message:
                        _localMessageWindowId = 0;
                        break;
                    case GHWinType.Status:
                        _localStatusWindowId = 0;
                        break;
                    default:
                        break;
                }
            }
        }

        private async Task DisplayWindowView(int winid)
        {
            if (winid < 0 || winid >= GHConstants.MaxGHWindows)
                return;

            GHPublishedWindow window = null;
            lock (_localWindowLock)
            {
                window = _localGHWindows[winid];
            }
            if(window != null)
                await ShowWindowCanvas(window);
        }


        private void PrintTopLine(string str, uint attributes)
        {

        }

        private void DoShowDirections()
        {
            ShowDirections = true;
            ShowNumberPad = false;
        }
        private void DoHideDirections()
        {
            ShowDirections = false;
            ShowNumberPad = false;
            _directionPromptVerb = null;
            _directionPromptObject = null;
        }
        public void DoShowNumberPad()
        {
            if (!ShowDirections)
                ShowNumberPad = true;
        }

        //private readonly object _msgHistoryLock = new object();
        private GHMsgHistorySpan _msgHistory = null;
        private void PrintHistory(GHMsgHistorySpan msgHistory)
        {
            //lock(_msgHistoryLock)
            //{
            //    _msgHistory = msgHistory;
            //}
            Interlocked.Exchange(ref _msgHistory, msgHistory);
            RefreshMsgHistoryRowCounts = true;
        }

        //private void PrintHistoryItem(GHMsgHistoryItem msgHistoryItem)
        //{
        //    lock (_msgHistoryLock)
        //    {
        //        if (_msgHistory == null)
        //            _msgHistory = new List<GHMsgHistoryItem>(GHConstants.MaxMessageHistoryLength + 1);
        //        _msgHistory.Add(msgHistoryItem);
        //    }
        //    RefreshMsgHistoryRowCounts = true;
        //}

        private async Task AskName(string modeName, string modeDescription, string replayEnteredPlayerName)
        {
            var namePage = new NamePage(this, modeName, modeDescription, replayEnteredPlayerName);
            await GHApp.PushModalPageAsync(namePage);
        }

        private void GetChar()
        {
            // Set focus to GameViewPage
        }

        private async Task ShowOutRipPage(GHOutRipInfo outripinfo, GHPublishedWindow ghwindow)
        {
            var outRipPage = new OutRipPage(this, ghwindow, outripinfo);
            await GHApp.PushModalPageAsync(outRipPage);
        }
        private async Task HideOutRipPage()
        {
            if (!FastForwardRequested) /* If FastForwardRequested, then this will be handled by GHApp.PopAllModalPages async */
            {
                await GHApp.PopModalPageAsync();
            }
        }
        private async Task HideAskNamePage()
        {
            await GHApp.PopModalPageAsync();
        }

        public void SetToBlack()
        {
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 1.0;
                FadeFrame.IsVisible = true;
            }
            else
            {
                MainCanvasView.Opacity = 0.0;
            }
        }

        public async Task FadeToBlack(uint milliseconds)
        {
            MainGrid.IsEnabled = false;
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 0.0;
                FadeFrame.IsVisible = true;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await FadeFrame.FadeToAsync(1.0, milliseconds);
#else
                await FadeFrame.FadeTo(1.0, milliseconds);
#endif
            }
            else
            {
                MainCanvasView.Opacity = 1.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await MainCanvasView.FadeToAsync(0.0, milliseconds);
#else
                await MainCanvasView.FadeTo(0.0, milliseconds);
#endif
                MainCanvasView.Opacity = 0.0; /* Just in case */
            }
        }

        public async Task FadeFromBlack(uint milliseconds)
        {
            MainGrid.IsEnabled = true;
            if (FadeWithFadeFrame)
            {
                FadeFrame.Opacity = 1.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await FadeFrame.FadeToAsync(0.0, milliseconds);
#else
                await FadeFrame.FadeTo(0.0, milliseconds);
#endif
                FadeFrame.IsVisible = false;
            }
            else
            {
                MainCanvasView.Opacity = 0.0;
                await Task.Yield(); /* Just in case */
#if GNH_MAUI
                await MainCanvasView.FadeToAsync(1.0, milliseconds);
#else
                await MainCanvasView.FadeTo(1.0, milliseconds);
#endif
                MainCanvasView.Opacity = 1.0; /* Just in case */
            }
        }

        public async Task ReportPanic(string text)
        {
            if (!PlayingReplay)
            {
                bool answer = await AppUtils.DisplayMessageBox(this, "Panic", (text != null ? text : "GnollHack has panicked. See the Panic Log.") +
                    "\nDo you want to report the panic and send a crash report to help the developer fix the cause? This will create a zip archive of the files in your game directory and ask it to be shared further.",
                    "Yes", "No");

                if (answer)
                {
                    await AppUtils.CreateCrashReport(this);
                }
                _mainPage.EnqueuePost(new GHPost(0, false, (int)diagnostic_data_types.DIAGNOSTIC_DATA_PANIC, 0, text, null, answer));
            }
            else
            {
                await AppUtils.DisplayMessageBox(this, "Panic (Replay: Press OK)", (text != null ? text : "GnollHack has panicked. See the Panic Log."), "OK");
            }

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Panic));
        }

        public async Task ShowMessage(string title, string text)
        {
            await AppUtils.DisplayMessageBox(this, title != null ? title : "Message", text != null ? text : "No message.", "OK");

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Message));
        }

        public async Task ReportCrashDetected()
        {
            if(GHApp.InformAboutCrashReport && !PlayingReplay)
            {
                bool introDisplayed = false;
                string intro = "A crashed game has been detected. GnollHack will attempt to restore this game." + Environment.NewLine + Environment.NewLine;
                bool answer;
#if !SENTRY
                if (!GHApp.PostingDiagnosticData)
                {
                    introDisplayed = true;
                    answer = await AppUtils.DisplayMessageBox(this, "Crash Detected", intro + "Do you want to switch sending diagnostic data on? This will report any panic to the development team and send basic data on your the state of your device upon each such panic." 
                        //+ (GHApp.IsiOS ? Environment.NewLine + Environment.NewLine + "Further, to enable us to get information on crashes, please make sure that Share With App Developers is switched on in the Settings app under Privacy & Security > Analytics & Improvements." : "") 
                        + (UseMainGLCanvas ? Environment.NewLine + Environment.NewLine + "If the problem persists, try switching GPU Acceleration off in Settings." : ""), "Yes", "No");
                    if (answer)
                    {
                        GHApp.PostingDiagnosticData = true;
                        try
                        {
                            Preferences.Set("PostingDiagnosticData", true);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex);
                        }
                    }
                }
#endif
                answer = await AppUtils.DisplayMessageBox(this, introDisplayed ? "Send Crash Report?" : "Crash Detected", (!introDisplayed ? intro : "")+ "Do you want to create a crash report? This will create a zip archive of the files in your game directory and ask it to be shared further.", "Yes", "No");
                if (answer)
                {
                    await AppUtils.CreateCrashReport(this);
                }
            }

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.CrashReport));
        }
    }
}
