using SkiaSharp;
using System;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;

#if WINDOWS
using Windows.System;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using GnollHackX.Controls;
using SkiaSharp.Views.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* Keyboard input: IKeyPressHandlingPage and ISpecialKeyPressHandlingPage, the WinUI key and character events
       that feed them, and the keyboard shortcut labels shown on buttons. */
    public partial class GamePage
    {
        private string _skillsKeyboardShortcut = GHUtils.ConstructShortcutText('S');
        private string _polearmKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('P'));
        private string _prevWepKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('<'));
        public string SkillsKeyboardShortcut { get { return Interlocked.CompareExchange(ref _skillsKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _skillsKeyboardShortcut, value); } }
        public string PolearmKeyboardShortcut { get { return Interlocked.CompareExchange(ref _polearmKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _polearmKeyboardShortcut, value); } }
        public string PrevWepKeyboardShortcut { get { return Interlocked.CompareExchange(ref _prevWepKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _prevWepKeyboardShortcut, value); } }
        private string _monsterKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('M'));
        private string _effectsKeyboardShortcut = GHUtils.ConstructShortcutText(GHUtils.Meta('Z'));
        public string MonsterKeyboardShortcut { get { return Interlocked.CompareExchange(ref _monsterKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _monsterKeyboardShortcut, value); } }
        public string EffectsKeyboardShortcut { get { return Interlocked.CompareExchange(ref _effectsKeyboardShortcut, null, null); } set { Interlocked.Exchange(ref _effectsKeyboardShortcut, value); } }

        public void DoUpdateButtonShortcutLabels()
        {
            SkillsKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand('S'));
            PolearmKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('P')));
            PrevWepKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('W')));
            MonsterKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('M')));
            EffectsKeyboardShortcut = GHUtils.ConstructShortcutText(GHApp.MapCommand(GHUtils.Meta('Z')));
            UpdateButtonShortcutLabels(RootGrid);
        }

        /* Main thread: rebuilds the shortcut labels of the buttons and the More Commands list after the key map has
           changed */
        public void RefreshKeyBindingShortcutLabels()
        {
            GHApp.InitializeMoreCommandButtons(UseSimpleCmdLayout);
            DoUpdateButtonShortcutLabels();
        }

        private void UpdateButtonShortcutLabels(View view)
        {
            if (view == null)
                return;

            if (view is Grid)
            {
                Grid grid = (Grid)view;
                foreach (View child in grid.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is StackLayout)
            {
                StackLayout layout = (StackLayout)view;
                foreach (View child in layout.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is AbsoluteLayout)
            {
                AbsoluteLayout layout = (AbsoluteLayout)view;
                foreach (View child in layout.Children)
                {
                    UpdateButtonShortcutLabels(child);
                }
            }
            else if (view is LabeledImageButton)
            {
                LabeledImageButton lib = (LabeledImageButton)view;
                lib.ShortcutText = GHUtils.ConstructShortcutText(lib);
            }
        }

        public void SendEnterPressed()
        {
#if WINDOWS
            HandleKeyDown(this, VirtualKey.Enter);
#endif
        }

        private void SetupKeyListening()
        {
//#if WINDOWS
//            try
//            {
//                var window = this.Window;
//                var handler = window.Handler;
//                var platformView = handler.PlatformView;
//                Microsoft.UI.Xaml.Window xamlWindow = platformView as Microsoft.UI.Xaml.Window;
//                if (xamlWindow != null)
//                {
//                    xamlWindow.Content.KeyDown += PageContent_KeyDown;
//                    xamlWindow.Content.KeyUp += PageContent_KeyUp;
//                    xamlWindow.Content.PreviewKeyDown += Content_PreviewKeyDown;
//                    xamlWindow.Content.PreviewKeyUp += Content_PreviewKeyUp;
//                    xamlWindow.Content.CharacterReceived += PageContent_CharacterReceived;
//                    xamlWindow.Content.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
//                }
//            }
//            catch (Exception ex)
//            {
//                Debug.WriteLine(ex.Message);
//            }
//#endif
        }

        private void StopKeyListening()
        {
//#if WINDOWS
//            try
//            {
//                var window = this.Window;
//                var handler = window.Handler;
//                var platformView = handler.PlatformView;
//                Microsoft.UI.Xaml.Window xamlWindow = platformView as Microsoft.UI.Xaml.Window;
//                if (xamlWindow != null)
//                {
//                    xamlWindow.Content.KeyDown -= PageContent_KeyDown;
//                    xamlWindow.Content.KeyUp -= PageContent_KeyUp;
//                    xamlWindow.Content.PreviewKeyDown -= Content_PreviewKeyDown;
//                    xamlWindow.Content.PreviewKeyUp -= Content_PreviewKeyUp;
//                    xamlWindow.Content.CharacterReceived -= PageContent_CharacterReceived;
//                }
//            }
//            catch(Exception ex)
//            {
//                Debug.WriteLine(ex.Message);
//            }
//#endif
        }

        public bool HandleKeyPress(int key, bool isCtrl, bool isMeta)
        {
            Debug.WriteLine("HandleKeyPress: " + key);

            if (GHApp.PushingModalPage) /* Ignore key presses when opening a page */
                return true;

            bool handled = false;
            /* A non-ASCII character on a US letter key answers questions and selects menu items as that letter */
            int positionalLetter = key > 0x7F ? GHApp.CurrentKeyIdentity.PositionalLetter : 0;
            /* Ctrl with a symbol or digit types nothing in questions, menus and replays */
            bool isCtrlSymbol = isCtrl && key >= 0x20 && !((key >= 'a' && key <= 'z') || (key >= 'A' && key <= 'Z'));
            if (LoadingGrid.IsVisible || (key == 13 && !isCtrl) /* Ctrl+M has Enter's code */ || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            {
                /* Nothing */
            }
            else if (IsRadialMenuOpen)
            {
                /* Character keys never reach the game while the radial menu is open; Escape closes it */
                if (key == 27)
                    HandleRadialSpecialKey(GHSpecialKey.Escape);
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && MoreCommandsFilterEntry.IsFocused)
            {
                handled = false;
            }
            else if (GetLineGrid.IsVisible && (key == 27))
            {
                //if (key == 13)
                //    GetLineOkButton_Clicked(null, null);
                //else if (key == 27)
                    PressGetLineEscape();

                handled = false;
            }
            else if (IsGetLineFocusPending && !isCtrl && !isMeta)
            {
                handled = TypeIntoUnfocusedGetLine(key);
            }
            else if (PopupGrid.IsVisible && (key == 27))
            {
                PopupOkButton_Clicked(null, null);
                handled = true;
            }
            else if (isCtrlSymbol && (YnGrid.IsVisible || MenuGrid.IsVisible || ReplayGrid.IsVisible))
            {
                /* Nothing */
            }
            else if (YnGrid.IsVisible && !string.IsNullOrWhiteSpace(_ynResponses) && _ynResponses.Contains((char)key))
            {
                YnButton_Pressed(null, null, key);
                handled = true;
            }
            else if (YnGrid.IsVisible && positionalLetter != 0 && !string.IsNullOrWhiteSpace(_ynResponses) && _ynResponses.Contains((char)positionalLetter))
            {
                YnButton_Pressed(null, null, positionalLetter);
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible)
            {
                char c = (char)(positionalLetter != 0 ? positionalLetter : key);
                if(key == 27 && MenuCancelButton.IsEnabled)
                {
                    PressMenuCancelButton();
                    handled = true;
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && c == '.')
                {
                    MenuTapGestureRecognizer_Tapped(null, null);
                    handled = true;
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && c == ';' && MenuShowsStashToggles && !PlayingReplay)
                {
                    ToggleMenuStashAll();
                    handled = true;
                }
                else if (isMeta && MenuShowsStashToggles && ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
                {
                    ToggleMenuItemStashByAccelerator(c);
                    handled = true;
                }
                else
                {
                    int foundIdx = -1;
                    //lock (MenuCanvas.MenuItemLock)
                    {
                        var menuItems = MenuCanvas.MenuItems;
                        if (menuItems == null)
                            return true;

                        for (int idx = 0; idx < menuItems.Count; idx++)
                        {
                            if (menuItems[idx].Accelerator == c)
                            {
                                foundIdx = idx;
                                break;
                            }
                            else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (menuItems[idx].Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0 && menuItems[idx].HeadingGroupAccelerator == c
                                && (_menuCountNumber < 0 || menuItems[idx].HeadingGroupAccelerator < '0' || menuItems[idx].HeadingGroupAccelerator > '9'))
                            {
                                foundIdx = idx;
                                break;
                            }
                        }
                    }
                    if (foundIdx >= 0)
                    {
                        ActivateMenuItem(foundIdx, false);
                        handled = true;
                    }
                    else if (c >= '0' && c <= '9' && _menuCountNumber < int.MaxValue / 10 - 10)
                    {
                        int res;
                        if (int.TryParse(c.ToString(), out res))
                        {
                            if (_menuCountNumber >= 0)
                                _menuCountNumber *= 10;
                            else
                                _menuCountNumber = 0;
                            _menuCountNumber += res;
                        }
                    }
                }
            }
            else if (ReplayGrid.IsVisible && !GotoTurnGrid.IsVisible)
            {
                if ((key == (int)'p' || key == (int)' ') && ReplayPauseButton.IsEnabled)
                    ReplayPauseButton_Clicked(null, null);
                else if ((key == (int)'<' || key == (int)'s' || key == (int)'-') && ReplaySlowerButton.IsEnabled)
                    ReplaySlowerButton_Clicked(null, null);
                else if ((key == (int)'>' || key == (int)'f' || key == (int)'+') && ReplayFasterButton.IsEnabled)
                    ReplayFasterButton_Clicked(null, null);
                else if ((key == (int)'g' || key == (int)'?') && ReplayGotoButton.IsEnabled)
                    ReplayGotoButton_Clicked(null, null);
                else if ((key == (int)'n' || key == (int)'1' || key == (int)'.') && ReplayNextButton.IsEnabled)
                    ReplayNextButton_Clicked(null, null);
                else if (key == (int)'q' && ReplayQuitButton.IsEnabled)
                    ReplayQuitButton_Clicked(null, null);

                handled = true;
            }
            else if (!MenuGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !ReplayGrid.IsVisible && !PlayingReplay)
            {
                if (!MoreCommandsGrid.IsVisible && ForceAllMessages && MessageFilterEntry.IsFocused)
                {
                    handled = false;
                }
                else
                {
                    if (MoreCommandsGrid.IsVisible)
                    {
                        CommandCanvas_Pressed(null, null);
                    }

                    if (key != 0)
                    {
                        GHKeyIdentity id = GHApp.CurrentKeyIdentity;
                        if (id.IsEmpty)
                            id = GHKeyIdentity.FromCharacter(key, isCtrl, isMeta, false, GHPhysicalKey.None);
                        if (ForceAllMessages && IsMessageHistoryKey(id))
                            ToggleMessageNumberButton_Clicked(null, EventArgs.Empty);
                        else
                            SendKeyToGamePath(id);
                        handled = true;
                    }
                }
            }
            return handled;
        }

        public bool HandleSpecialKeyPress(GHSpecialKey key, bool isCtrl, bool isMeta, bool isShift)
        {
            bool handled = false;
            if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            {
                /* Nothing */
            }
            else if(key == GHSpecialKey.None)
            {
                handled = true;
            }
            else if (key == GHSpecialKey.F8 && FrameTimeProfiler.IsEnabled)
            {
                /* Marks the frame on screen as a stutter, during play and replays alike */
                long frameId = GHFrameTimeline.LastFrameId;
                if (GHFrameTimeline.MarkUser(frameId))
                    GHApp.MaybeWriteScreenLog("MARK frame " + frameId);
                else
                    GHApp.MaybeWriteScreenLog("MARK failed for frame " + frameId);
                handled = true;
            }
            else if (IsRadialMenuOpen)
            {
                /* The radial menu takes every key while it is open; keypad keys act as the keys they are with Num Lock off */
                HandleRadialSpecialKey(KeypadKeyAsNavigationKey(key));
                handled = true;
            }
            else if (TipView.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space))
            {
                if (key == GHSpecialKey.Escape)
                    ShownTip = 100; //Move to end
                TipView_Touch(this, new SKTouchEventArgs(0L, SKTouchAction.Released, new SKPoint(0, 0), true));
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space))
            {
                CommandCanvas_Pressed(null, null);
                handled = true;
            }
            else if (MoreCommandsGrid.IsVisible && (key == GHSpecialKey.Left || key == GHSpecialKey.Right || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                int cmdPage = MoreCmdPage;
                if (key == GHSpecialKey.Left || key == GHSpecialKey.PageUp)
                {
                    if (cmdPage > (EnableWizardMode ? 0 : 1))
                    {
                        MoreCmdPage = cmdPage - 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.Right || key == GHSpecialKey.PageDown)
                {
                    if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                    {
                        MoreCmdPage = cmdPage + 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.Home)
                {
                    if (cmdPage > (EnableWizardMode ? 0 : 1))
                    {
                        MoreCmdPage = 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
                else if (key == GHSpecialKey.End)
                {
                    if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
                    {
                        MoreCmdPage = CurrentMoreButtonPageMaxNumber - 1;
                        MoreCmdOffsetX = 0;
                        CommandCanvas.InvalidateSurface();
                        UpdateMoreNextPrevButtonVisibility(true, true);
                    }
                    handled = true;
                }
            }
            else if (IsGetLineFocusPending && !isCtrl && !isMeta && GetLineCharacterOfSpecialKey(key) != 0)
            {
                handled = TypeIntoUnfocusedGetLine(GetLineCharacterOfSpecialKey(key));
            }
            else if (TextGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Up || key == GHSpecialKey.Down || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                if ((key == GHSpecialKey.Enter || TextGrid.IsVisible && key == GHSpecialKey.Escape) && !PlayingReplay)
                    TextCanvasPressed();
                else if (key == GHSpecialKey.Up)
                    ScrollTextWindow(120);
                else if (key == GHSpecialKey.Down)
                    ScrollTextWindow(-120);
                else if (key == GHSpecialKey.PageUp)
                    ScrollTextWindow(1200);
                else if (key == GHSpecialKey.PageDown)
                    ScrollTextWindow(-1200);
                else if (key == GHSpecialKey.Home)
                    ScrollTextWindow(1200000);
                else if (key == GHSpecialKey.End)
                    ScrollTextWindow(-1200000);
                else if (key == GHSpecialKey.Space)
                {
                    if (!IsTextWindowAtBottomScrollLimit())
                        ScrollTextWindow(-1200);
                    else if (!PlayingReplay)
                        TextCanvasPressed();
                }
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && isMeta && MenuShowsStashToggles && key >= GHSpecialKey.A && key <= GHSpecialKey.Z)
            {
                /* Meta + a row's letter toggles its stash mark, as tapping its icon does */
                ToggleMenuItemStashByAccelerator((char)((isShift ? 'A' : 'a') + (key - GHSpecialKey.A)));
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && isMeta && MenuShowsStashToggles
                && key == GHSpecialKey.Backquote && ToggleMenuItemStashOfFirstSymbolRow())
            {
                /* Meta + the key left of 1 toggles the gold row, whose menu letter is $; without one, the key falls back */
                handled = true;
            }
            else if (MenuGrid.IsVisible && !MenuCountGrid.IsVisible && (key == GHSpecialKey.Tab || key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Up || key == GHSpecialKey.Down || key == GHSpecialKey.Space || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown || key == GHSpecialKey.Home || key == GHSpecialKey.End))
            {
                if (MenuCancelButton.IsEnabled && key == GHSpecialKey.Escape && !PlayingReplay)
                    PressMenuCancelButton();
                else if (MenuOKButton.IsEnabled && (key == GHSpecialKey.Enter) && !PlayingReplay)
                    PressMenuOKButton();
                else if (key == GHSpecialKey.Up)
                    ScrollMenu(120);
                else if (key == GHSpecialKey.Down)
                    ScrollMenu(-120);
                else if (key == GHSpecialKey.PageUp)
                    ScrollMenu(1200);
                else if (key == GHSpecialKey.PageDown)
                    ScrollMenu(-1200);
                else if (key == GHSpecialKey.Home)
                    ScrollMenu(1200000);
                else if (key == GHSpecialKey.End)
                    ScrollMenu(-1200000);
                else if (key == GHSpecialKey.Space)
                {
                    if (!IsMenuAtBottomScrollLimit())
                        ScrollMenu(-1200);
                    else if (MenuOKButton.IsEnabled && !PlayingReplay)
                        PressMenuOKButton();
                }
                else if (key == GHSpecialKey.Tab && MenuFlipButton.IsEnabled)
                {
                    FlipMenuCanvas();
                }
                handled = true;
            }
            else if (MenuGrid.IsVisible && MenuCountGrid.IsVisible && !PlayingReplay && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter))
            {
                if (MenuCountCancelButton.IsEnabled && key == GHSpecialKey.Escape)
                    MenuCountCancelButton_Clicked(null, null);
                else if (MenuCountOkButton.IsEnabled && (key == GHSpecialKey.Enter))
                    MenuCountOkButton_Clicked(null, null);
                handled = true;
            }
            else if (GetLineGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Tab || key == GHSpecialKey.F1) && !PlayingReplay)
            {
                if (key == GHSpecialKey.Enter && GetLineOkButton.IsEnabled)
                    GetLineOkButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape)
                    PressGetLineEscape();
                else if (key == GHSpecialKey.Tab && GetLineAutoComplete.IsVisible && GetLineAutoComplete.IsEnabled)
                    GetLineAutoCompleteTapGestureRecognizer_Tapped(null, null);
                else if (key == GHSpecialKey.F1)
                    PressGetLineHelp();
                handled = true;
            }
            else if (YnGrid.IsVisible && (key == GHSpecialKey.Escape) && !PlayingReplay)
            {
                YnButton_Pressed(null, null, GHConstants.CancelChar);
                handled = true;
            }
            else if (PopupGrid.IsVisible && (key == GHSpecialKey.Escape || key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && !PlayingReplay)
            {
                PopupOkButton_Clicked(null, null);
                handled = true;
            }
            else if (ReplayGrid.IsVisible && !GotoTurnGrid.IsVisible && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Escape || key == GHSpecialKey.Down || key == GHSpecialKey.Up || key == GHSpecialKey.Right))
            {
                if ((key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && ReplayPauseButton.IsEnabled)
                    ReplayPauseButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Down) && ReplaySlowerButton.IsEnabled)
                    ReplaySlowerButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Up) && ReplayFasterButton.IsEnabled)
                    ReplayFasterButton_Clicked(null, null);
                else if ((key == GHSpecialKey.Right) && ReplayNextButton.IsEnabled)
                    ReplayNextButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape && ReplayQuitButton.IsEnabled)
                    ReplayQuitButton_Clicked(null, null);

                handled = true;
            }
            else if (ReplayGrid.IsVisible && GotoTurnGrid.IsVisible && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space || key == GHSpecialKey.Escape))
            {
                if ((key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && GotoTurnOkButton.IsEnabled)
                    GotoTurnOkButton_Clicked(null, null);
                else if (key == GHSpecialKey.Escape && GotoTurnCancelButton.IsEnabled)
                    GotoTurnCancelButton_Clicked(null, null);

                handled = true;
            }
            else if (!MenuGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !ReplayGrid.IsVisible)
            {
                GHKeyIdentity id = GHApp.CurrentKeyIdentity;
                if (id.IsEmpty)
                    id = GHApp.KeyIdentityOfSpecialKey(key, isCtrl, isMeta, isShift, GHPhysicalKey.None);

                bool filterFocused = (MoreCommandsGrid.IsVisible && MoreCommandsFilterEntry.IsFocused) || (ForceAllMessages && MessageFilterEntry.IsFocused);

                if (MoreCommandsGrid.IsVisible && !MoreCommandsFilterEntry.IsFocused)
                {
                    CommandCanvas_Pressed(null, null);
                }
                else if (ForceAllMessages && (key == GHSpecialKey.Up || key == GHSpecialKey.Down || key == GHSpecialKey.PageUp || key == GHSpecialKey.PageDown
                    || key == GHSpecialKey.Home || key == GHSpecialKey.End || key == GHSpecialKey.Space))
                {
                    if (key == GHSpecialKey.Up)
                        ScrollMessages(120);
                    else if (key == GHSpecialKey.Down)
                        ScrollMessages(-120);
                    else if (key == GHSpecialKey.PageUp)
                        ScrollMessages(1200);
                    else if (key == GHSpecialKey.PageDown)
                        ScrollMessages(-1200);
                    else if (key == GHSpecialKey.Home)
                        ScrollMessages(1200000);
                    else if (key == GHSpecialKey.End)
                        ScrollMessages(-1200000);
                    else if (key == GHSpecialKey.Space)
                        ScrollMessages(1200);
                    handled = true;
                }
                else if (filterFocused && key != GHSpecialKey.Escape)
                {
                    /* Not handled: the focused filter takes the key; a keypad digit reaches it as its digit character */
                }
                else if (ForceAllMessages && !PlayingReplay && IsMessageHistoryKey(id))
                {
                    ToggleMessageNumberButton_Clicked(null, EventArgs.Empty);
                    handled = true;
                }
                else if (!ForceAllMessages && !PlayingReplay && (key == GHSpecialKey.Enter || key == GHSpecialKey.Space) && IsGetPosCursor())
                {
                    /* Main or keypad Enter, or Space, picks the position */
                    GenericButton_Clicked(null, null, MapK(nh_keyfunc.NHKF_GETPOS_PICK));
                    handled = true;
                }
                else if (RunKeyOnUiThread(id))
                {
                    handled = true;
                }
                else if (ForceAllMessages)
                {
                    /* Other keys do nothing while all messages are shown */
                    handled = true;
                }
                else if (!PlayingReplay)
                {
                    if (key == GHSpecialKey.Escape)
                    {
                        GenericButton_Clicked(null, null, GHConstants.CancelChar);
                        handled = true;
                    }
                    else if (!id.IsEmpty && !id.IsPassThrough)
                    {
                        EnqueueKeyboardKey(id);
                        handled = true;
                    }
                }
            }
            return handled;
        }

        /* The keypad digits as the navigation keys they type with Num Lock off */
        private static GHSpecialKey KeypadKeyAsNavigationKey(GHSpecialKey key)
        {
            switch (key)
            {
            case GHSpecialKey.NumberPad1:
                return GHSpecialKey.End;
            case GHSpecialKey.NumberPad2:
                return GHSpecialKey.Down;
            case GHSpecialKey.NumberPad3:
                return GHSpecialKey.PageDown;
            case GHSpecialKey.NumberPad4:
                return GHSpecialKey.Left;
            case GHSpecialKey.NumberPad6:
                return GHSpecialKey.Right;
            case GHSpecialKey.NumberPad7:
                return GHSpecialKey.Home;
            case GHSpecialKey.NumberPad8:
                return GHSpecialKey.Up;
            case GHSpecialKey.NumberPad9:
                return GHSpecialKey.PageUp;
            default:
                return key;
            }
        }

        /* Whether the key runs the command that shows and hides the message history in the running game */
        private static bool IsMessageHistoryKey(GHKeyIdentity id)
        {
            GHLiveCommandTable table = GHApp.LiveCommandTable;
            GHKeyBindingsEngineState state = GHApp.KeyBindingsEngineState;
            if (table == null || state == null)
                return false;
            string command = GHKeyMapResolver.Current.CommandInPlay(id, state.GetRawState(), GHApp.KeyBindingsEngineSupport, table,
                b => table.IsPlaySpecialKeyByte(b) ? null : table.GetCommandName(b));
            return string.Equals(command, "prevmsg", StringComparison.Ordinal);
        }

        /* A key on the game path: run or dropped at once when the key map makes it an interface action or
           nothing, else queued for the game thread */
        private void SendKeyToGamePath(GHKeyIdentity id)
        {
            if (id.IsEmpty)
                return;
            if (!RunKeyOnUiThread(id))
                EnqueueKeyboardKey(id);
        }

        /* Runs the key's interface action, or drops the key, when the key map says so; returns whether it did */
        private bool RunKeyOnUiThread(GHKeyIdentity id)
        {
            if (id.IsEmpty)
                return false;

            GHGuiAction action;
            bool drop;
            if (!GHKeyMapResolver.Current.IsHandledOnUiThread(id, GHApp.KeyBindingsEngineSupport, out action, out drop))
                return false;
            if (!drop)
                RunGuiKeyAction(action);
            return true;
        }

        private void RunGuiKeyAction(GHGuiAction action)
        {
            switch (action)
            {
            case GHGuiAction.GameMenu:
                OpenGameMenu();
                break;
            case GHGuiAction.ZoomReset:
                SetZoomNormalInCurrentMode();
                break;
            case GHGuiAction.Minimap:
                ToggleZoomMiniButton_Clicked(null, null);
                break;
            case GHGuiAction.ZoomIn:
                ZoomInOutInCurrentMode(false, false);
                break;
            case GHGuiAction.ZoomOut:
                ZoomInOutInCurrentMode(true, false);
                break;
            case GHGuiAction.ZoomInFine:
                ZoomInOutInCurrentMode(false, true);
                break;
            case GHGuiAction.ZoomOutFine:
                ZoomInOutInCurrentMode(true, true);
                break;
            default:
                break;
            }
        }

        /* Queues a key press for the game thread, which resolves it into codes when it reads it. Hides the number
           pad as GenericButton_Clicked does, judged by the codes the key sends outside prompts. */
        private void EnqueueKeyboardKey(GHKeyIdentity id)
        {
            int[] codes = new int[2];
            int count = GHKeyMapResolver.Current.Resolve(id, GHKeyReadKind.None, null, GHApp.KeyBindingsEngineSupport, null, codes);
            int i;
            for (i = 0; i < count; i++)
            {
                int resp = codes[i];
                if (!((resp >= '0' && resp <= '9') || (resp <= -1 && resp >= -19)))
                {
                    ShowNumberPad = false;
                    break;
                }
            }

            GHGame curGame = GHApp.CurrentGHGame;
            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.KeyboardKey, id));
        }

#if WINDOWS
        private void PageContent_CharacterReceived(Microsoft.UI.Xaml.UIElement sender, Microsoft.UI.Xaml.Input.CharacterReceivedRoutedEventArgs args)
        {
            char c = args.Character;
            args.Handled = HandleKeyPress((int)c, GHApp.CtrlDown, GHApp.AltDown);
            //if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            //{
            //    /* Nothing */
            //}
            //else if(YnGrid.IsVisible && !string.IsNullOrWhiteSpace(_ynResponses) && _ynResponses.Contains(args.Character))
            //{
            //    char c = args.Character;
            //    YnButton_Pressed(sender, EventArgs.Empty, (int)c);
            //    args.Handled = true;
            //}
            //else if (MenuGrid.IsVisible)
            //{
            //    char c = args.Character;
            //    if(MenuCanvas.SelectionHow == SelectionMode.Multiple && c == '.')
            //    {
            //        MenuTapGestureRecognizer_Tapped(sender, new TappedEventArgs(new object()));
            //        args.Handled = true;
            //    }
            //    else
            //    {
            //        //SKPoint location = new SKPoint();
            //        bool doclickok = false;
            //        bool somethingFound = false;
            //        lock (MenuCanvas.MenuItemLock)
            //        {
            //            if (MenuCanvas.MenuItems == null)
            //                return;

            //            for (int idx = 0; idx < MenuCanvas.MenuItems.Count; idx++)
            //            {
            //                if (MenuCanvas.MenuItems[idx].Accelerator == c)
            //                {
            //                    somethingFound = true;
            //                    doclickok = ClickMenuItem(idx, false);
            //                    //location = new SKPoint(MenuCanvas.MenuItems[idx].DrawBounds.MidX, MenuCanvas.MenuItems[idx].DrawBounds.MidY);
            //                    break;
            //                }
            //                else if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (MenuCanvas.MenuItems[idx].Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0 && MenuCanvas.MenuItems[idx].HeadingGroupAccelerator == c
            //                    && (_menuCountNumber < 0 || MenuCanvas.MenuItems[idx].HeadingGroupAccelerator < '0' || MenuCanvas.MenuItems[idx].HeadingGroupAccelerator > '9'))
            //                {
            //                    somethingFound = true;
            //                    doclickok = ClickMenuItem(idx, false);
            //                    //location = new SKPoint(MenuCanvas.MenuItems[idx].DrawBounds.MidX, MenuCanvas.MenuItems[idx].DrawBounds.MidY);
            //                    break;
            //                }
            //            }
            //        }
            //        if(somethingFound)
            //        {
            //            _menuCountNumber = -1;
            //            if (MenuOKButton.IsEnabled)
            //            {
            //                if (doclickok)
            //                {
            //                    MenuCanvas.InvalidateSurface();
            //                    MenuOKButton_Clicked(sender, EventArgs.Empty);
            //                }
            //                else
            //                {
            //                    if (MenuCanvas.SelectionHow == SelectionMode.Single)
            //                        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //                }
            //            }
            //            args.Handled = true;
            //        }
            //        else if (c >= '0' && c <= '9' && _menuCountNumber < int.MaxValue / 10 - 10)
            //        {
            //            int res;
            //            if(int.TryParse(c.ToString(), out res))
            //            {
            //                if (_menuCountNumber >= 0)
            //                    _menuCountNumber *= 10;
            //                else
            //                    _menuCountNumber = 0;
            //                _menuCountNumber += res;
            //            }
            //        }

            //        //if (location.X > 0 && location.Y > 0)
            //        //{
            //        //    SKTouchEventArgs e = new SKTouchEventArgs(-1, SKTouchAction.Released, location, false);
            //        //    MenuCanvas_NormalClickRelease(sender, e);
            //        //    if (MenuCanvas.SelectionHow == SelectionMode.Single)
            //        //        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //        //    args.Handled = true;
            //        //}
            //    }
            //}
            //else if (!MenuGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible)
            //{
            //    if (MoreCommandsGrid.IsVisible)
            //    {
            //        CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    }

            //    char c = args.Character;
            //    if(c != 0)
            //    {
            //        if (GHApp.AltDown)
            //            GenericButton_Clicked(sender, EventArgs.Empty, GHUtils.Meta((int)c));
            //        else if (GHApp.CtrlDown)
            //            GenericButton_Clicked(sender, EventArgs.Empty, GHUtils.Ctrl((int)c));
            //        else
            //            GenericButton_Clicked(sender, EventArgs.Empty, (int)c);

            //        args.Handled = true;
            //    }
            //}
        }

        private void PageContent_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if(HandleKeyDown(sender, e.Key))
                e.Handled = true;
        }

        private bool HandleKeyDown(object sender, VirtualKey key)
        {
            bool handled = false;
            if (key == VirtualKey.LeftControl || key == VirtualKey.RightControl || key == VirtualKey.Control)
            {
                GHApp.CtrlDown = true;
                handled = true;
            }
            else if (key == VirtualKey.LeftMenu || key == VirtualKey.RightMenu || key == VirtualKey.Menu)
            {
                GHApp.AltDown = true;
                handled = true;
            }
            else if (key == VirtualKey.LeftShift || key == VirtualKey.RightShift || key == VirtualKey.Shift)
            {
                GHApp.ShiftDown = true;
                handled = true;
            }
            else
            {
                GHSpecialKey spkey = GHSpecialKey.None;
                switch(key)
                {
                    case VirtualKey.Left:
                        spkey = GHSpecialKey.Left;
                        break;
                    case VirtualKey.Right:
                        spkey = GHSpecialKey.Right;
                        break;
                    case VirtualKey.Up:
                        spkey = GHSpecialKey.Up;
                        break;
                    case VirtualKey.Down:
                        spkey = GHSpecialKey.Down;
                        break;
                    case VirtualKey.PageUp:
                        spkey = GHSpecialKey.PageUp;
                        break;
                    case VirtualKey.PageDown:
                        spkey = GHSpecialKey.PageDown;
                        break;
                    case VirtualKey.Home:
                        spkey = GHSpecialKey.Home;
                        break;
                    case VirtualKey.End:
                        spkey = GHSpecialKey.End;
                        break;
                    case VirtualKey.Escape:
                        spkey = GHSpecialKey.Escape;
                        break;
                    case VirtualKey.Enter:
                        spkey = GHSpecialKey.Enter;
                        break;
                    case VirtualKey.Space:
                        spkey = GHSpecialKey.Space;
                        break;
                    case VirtualKey.Add:
                        spkey = GHSpecialKey.Add;
                        break;
                    case VirtualKey.Subtract:
                        spkey = GHSpecialKey.Subtract;
                        break;
                    case VirtualKey.Decimal:
                        spkey = GHSpecialKey.Decimal;
                        break;
                    default:
                        if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9)
                            spkey = key - VirtualKey.Number0 + GHSpecialKey.Number0;
                        else if (key >= VirtualKey.NumberPad0 && key <= VirtualKey.NumberPad9)
                            spkey = key - VirtualKey.NumberPad0 + GHSpecialKey.NumberPad0;
                        else if (key >= VirtualKey.A && key <= VirtualKey.Z)
                            spkey = key - VirtualKey.A + GHSpecialKey.A;
                        break;
                }
                if(spkey != GHSpecialKey.None)
                    handled = HandleSpecialKeyPress(spkey, GHApp.CtrlDown, GHApp.AltDown, GHApp.ShiftDown);
            }

            //if (LoadingGrid.IsVisible || !GHApp.IsPageOnTopOfModalNavigationStack(this))
            //{
            //    /* Nothing */
            //}
            //else if (MoreCommandsGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space))
            //{
            //    CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (MoreCommandsGrid.IsVisible && (key == Windows.System.VirtualKey.Left || key == Windows.System.VirtualKey.Right))
            //{
            //    int cmdPage = MoreCmdPage;
            //    if (key == Windows.System.VirtualKey.Left)
            //    {
            //        if (cmdPage > (EnableWizardMode ? 0 : 1))
            //        {
            //            MoreCmdPage = cmdPage - 1;
            //            MoreCmdOffsetX = 0;
            //            CommandCanvas.InvalidateSurface();
            //            UpdateMoreNextPrevButtonVisibility(true, true);
            //        }
            //        handled = true;
            //    }
            //    else if (key == Windows.System.VirtualKey.Right)
            //    {
            //        if (cmdPage < CurrentMoreButtonPageMaxNumber - 1)
            //        {
            //            MoreCmdPage = cmdPage + 1;
            //            MoreCmdOffsetX = 0;
            //            CommandCanvas.InvalidateSurface();
            //            UpdateMoreNextPrevButtonVisibility(true, true);
            //        }
            //        handled = true;
            //    }
            //}
            //else if (TextGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space || key == Windows.System.VirtualKey.Up || key == Windows.System.VirtualKey.Down))
            //{
            //    if (key == Windows.System.VirtualKey.Enter || TextGrid.IsVisible && key == Windows.System.VirtualKey.Escape)
            //        TextCanvasPressed(sender, EventArgs.Empty);
            //    else if (key == Windows.System.VirtualKey.Up)
            //        ScrollTextWindow(120);
            //    else if (key == Windows.System.VirtualKey.Down)
            //        ScrollTextWindow(-120);
            //    else if (key == Windows.System.VirtualKey.Space)
            //        ScrollTextWindow(-1200);
            //    handled = true;
            //}
            //else if (MenuGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || (MenuOKButton.IsEnabled && (key == Windows.System.VirtualKey.Enter)) || key == Windows.System.VirtualKey.Up || key == Windows.System.VirtualKey.Down || key == Windows.System.VirtualKey.Space))
            //{
            //    if(key == Windows.System.VirtualKey.Escape)
            //        MenuCancelButton_Clicked(sender, EventArgs.Empty);
            //    else if (MenuOKButton.IsEnabled && (key == Windows.System.VirtualKey.Enter))
            //        MenuOKButton_Clicked(sender, EventArgs.Empty);
            //    else if (key == Windows.System.VirtualKey.Up)
            //        ScrollMenu(120);
            //    else if (key == Windows.System.VirtualKey.Down)
            //        ScrollMenu(-120);
            //    else if (key == Windows.System.VirtualKey.Space)
            //        ScrollMenu(-1200);
            //    handled = true;
            //}
            //else if (GetLineGrid.IsVisible && (key == Windows.System.VirtualKey.Escape))
            //{
            //    GetLineCancelButton_Clicked(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (YnGrid.IsVisible && (key == Windows.System.VirtualKey.Escape))
            //{
            //    YnButton_Pressed(sender, EventArgs.Empty, GHConstants.CancelChar);
            //    handled = true;
            //}
            //else if (PopupGrid.IsVisible && (key == Windows.System.VirtualKey.Escape || key == Windows.System.VirtualKey.Enter || key == Windows.System.VirtualKey.Space))
            //{
            //    PopupOkButton_Clicked(sender, EventArgs.Empty);
            //    handled = true;
            //}
            //else if (!MenuGrid.IsVisible && !PopupGrid.IsVisible && !GetLineGrid.IsVisible && !YnGrid.IsVisible && !TextGrid.IsVisible && !PopupGrid.IsVisible)
            //{
            //    if (MoreCommandsGrid.IsVisible)
            //    {
            //        CommandCanvas_Pressed(sender, EventArgs.Empty);
            //    }

            //    if (GHApp.CtrlDown && key == Windows.System.VirtualKey.Number0)
            //    {
            //        if (ZoomAlternateMode)
            //            MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
            //        else if (ZoomMiniMode)
            //            MapFontMiniRelativeSize = 1.0f;
            //        else
            //            MapFontSize = DefaultMapFontSize;
            //        handled = true;
            //    }
            //    else if (GHApp.CtrlDown &&  (key == Windows.System.VirtualKey.Add || key == Windows.System.VirtualKey.Subtract))
            //    {
            //        if (ZoomMiniMode)
            //        {
            //            float canvaswidth = MainCanvasView.CanvasSize.Width;
            //            float canvasheight = MainCanvasView.CanvasSize.Height;
            //            SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
            //            float ratio = key == Windows.System.VirtualKey.Add ? (1 + (GHApp.AltDown ? 0.001f : 0.01f)) : 1 / (1 + (GHApp.AltDown ? 0.001f : 0.01f));
            //            AdjustZoomByRatio(ratio, point, point, point);
            //        }
            //        else
            //        {
            //            float multiplier = key == Windows.System.VirtualKey.Subtract ? -1.0f : 1.0f;
            //            float newfontsize;
            //            if (ZoomAlternateMode)
            //                newfontsize = MapFontAlternateSize + multiplier * (GHApp.AltDown ? 0.001f : 0.01f) * DefaultMapFontSize;
            //            else
            //                newfontsize = MapFontSize + multiplier * (GHApp.AltDown ? 0.001f : 0.01f) * DefaultMapFontSize;

            //            float canvaswidth = MainCanvasView.CanvasSize.Width;
            //            float canvasheight = MainCanvasView.CanvasSize.Height;
            //            SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
            //            SetZoomFontSize(newfontsize, point, point, point);
            //        }
            //        MapFontShowPercentageDecimal = GHApp.AltDown;
            //        handled = true;
            //    }
            //    else if (ForceAllMessages)
            //    {
            //        if (key == Windows.System.VirtualKey.Up)
            //            ScrollMessages(120);
            //        else if (key == Windows.System.VirtualKey.Down)
            //            ScrollMessages(-120);
            //        else if (key == Windows.System.VirtualKey.Space)
            //            ScrollMessages(1200);
            //        handled = true;
            //    }
            //    else
            //    {
            //        int resp = 0;
            //        if (key == Windows.System.VirtualKey.Escape)
            //            resp = GHConstants.CancelChar;
            //        else if (key == Windows.System.VirtualKey.Left)
            //            resp = -4;
            //        else if (key == Windows.System.VirtualKey.Right)
            //            resp = -6;
            //        else if (key == Windows.System.VirtualKey.Up)
            //            resp = -8;
            //        else if (key == Windows.System.VirtualKey.Down)
            //            resp = -2;
            //        else if (key >= Windows.System.VirtualKey.NumberPad1 && key <= Windows.System.VirtualKey.NumberPad9)
            //            resp = -1 - (key - Windows.System.VirtualKey.NumberPad1);
            //        else if (GHApp.AltDown && key >= Windows.System.VirtualKey.A && key <= Windows.System.VirtualKey.Z)
            //            resp = GHUtils.Meta((GHApp.ShiftDown ? (int)'A' : (int)'a') + (int)key - (int)Windows.System.VirtualKey.A);

            //        if (resp != 0)
            //        {
            //            if (GHApp.ShiftDown && resp <= -1 && resp >= -9)
            //                GenericButton_Clicked(sender, EventArgs.Empty, -100 - (int)nh_keyfunc.NHKF_RUN);
            //            GenericButton_Clicked(sender, EventArgs.Empty, resp);
            //            handled = true;
            //        }
            //    }
            //}
            return handled;
        }

        private void PageContent_KeyUp(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.LeftControl || e.Key == VirtualKey.RightControl || e.Key == VirtualKey.Control)
            {
                GHApp.CtrlDown = false;
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.LeftMenu || e.Key == VirtualKey.RightMenu || e.Key == VirtualKey.Menu)
            {
                GHApp.AltDown = false;
                e.Handled = true;
            }
            else if (e.Key == VirtualKey.LeftShift || e.Key == VirtualKey.RightShift || e.Key == VirtualKey.Shift)
            {
                GHApp.ShiftDown = false;
                e.Handled = true;
            }
        }

        private void Content_PreviewKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {

        }

        private void Content_PreviewKeyUp(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {

        }
#endif
    }
}
