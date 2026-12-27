using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.ObjectModel;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;
using GnollHackX.Controls;
using SkiaSharp.Views.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* The menu canvas: showing, painting, scrolling, touch and mouse input, equipment, stashing, counts and
       closing a menu. */
    public partial class GamePage
    {
        private struct MenuClickResult
        {
            public bool OkClicked;
            public int MenuItemClickIndex;
            public long ItemIdentifier; /* 0 when the click cannot select the row */
            public MenuClickResult(bool okClicked, int menuItemClickIndex, long itemIdentifier)
            {
                OkClicked = okClicked;
                MenuItemClickIndex = menuItemClickIndex;
                ItemIdentifier = itemIdentifier;
            }
        };

        //private int _menuUpdateGCCounter = 0;
        public void UpdateMenuCanvas(int refreshRateStyle)
        {
            if (MenuRefresh && !IsResizing)
            {
                if (MenuGrid.ThreadSafeIsVisible)
                {
                    //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
                    float canvasheight;
                    lock (_savedMenuCanvasLock)
                    {
                        canvasheight = _savedMenuCanvasHeight;
                    }
                    float timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency(refreshRateStyle);
                    //float timePassed = 0;
                    //if (!_mapUpdateStopWatch.IsRunning)
                    //{
                    //    timePassed = 1.0f / UIUtils.GetAuxiliaryCanvasAnimationFrequency();
                    //    _mapUpdateStopWatch.Restart();
                    //}
                    //else
                    //{
                    //    _mapUpdateStopWatch.Stop();
                    //    timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                    //    _mapUpdateStopWatch.Restart();
                    //}
                    //bool doGC = false;
                    lock (_menuScrollLock)
                    {
                        if (_menuScrollSpeedOn)
                        {
                            bool isEquipment = MenuEquipmentSideShown;
                            float speed = _menuScrollSpeed; /* pixels per second */
                            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
                            int sgn = Math.Sign(_menuScrollSpeed);
                            float delta = speed * timePassed;
                            if (isEquipment)
                                _menuEquipmentScrollOffset += delta;
                            else
                                _menuScrollOffset += delta;
                            float scrollOffset = isEquipment ? _menuEquipmentScrollOffset : _menuScrollOffset;
                            if (scrollOffset < 0 && scrollOffset - delta > 0)
                            {
                                if (isEquipment)
                                    _menuEquipmentScrollOffset = 0;
                                else
                                    _menuScrollOffset = 0;
                                _menuScrollSpeed = 0;
                                _menuScrollSpeedOn = false;
                            }
                            else if (scrollOffset > bottomScrollLimit && scrollOffset - delta < bottomScrollLimit)
                            {
                                if (isEquipment)
                                    _menuEquipmentScrollOffset = bottomScrollLimit;
                                else
                                    _menuScrollOffset = bottomScrollLimit;
                                _menuScrollSpeed = 0;
                                _menuScrollSpeedOn = false;
                            }
                            else if (scrollOffset > 0 || scrollOffset < bottomScrollLimit)
                            {
                                float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                                float deceleration2 = Math.Abs(_menuScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                                float deceleration_per_second = deceleration1 + deceleration2;
                                float distance_from_edge = scrollOffset > 0 ? scrollOffset : scrollOffset - bottomScrollLimit;
                                float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                                float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                                float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                                float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                                float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                                float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                                float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                                float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                                float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                                    * (
                                    Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                                    + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                                    + target_speed_at_edge
                                    )
                                    * canvasheight;
                                if (scrollOffset > 0 ? _menuScrollSpeed <= 0 : _menuScrollSpeed >= 0)
                                {
                                    float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                    _menuScrollSpeed += (-1.0f * deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                                    if (target_factor < 1.0f)
                                    {
                                        _menuScrollSpeed = _menuScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                    }
                                }
                                else
                                    _menuScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle) / 1000;
                            }
                            else
                            {
                                //if(_menuScrollSpeedReleaseStamp != null)
                                {
                                    long millisecs_elapsed = (DateTime.Now.Ticks - _menuScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                    {
                                        float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                        float deceleration2 = Math.Abs(_menuScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                        float deceleration_per_second = deceleration1 + deceleration2;
                                        _menuScrollSpeed += -1.0f * (float)sgn * ((deceleration_per_second * (float)UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle)) / 1000);
                                        if (sgn == 0 || (sgn > 0 && _menuScrollSpeed < 0) || (sgn < 0 && _menuScrollSpeed > 0))
                                            _menuScrollSpeed = 0;
                                    }
                                }
                            }
                            if (isEquipment)
                                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                            else
                                InterlockedMenuScrollOffset = _menuScrollOffset;
                        }
                        //if (!_menuScrollSpeedOn && GHApp.IsAndroid)
                        //{
                        //    if (_menuUpdateGCCounter >= 20)
                        //        doGC = true;
                        //    else
                        //        _menuUpdateGCCounter++;
                        //}
                    }

                    /* Gamepad focus waits for painted row bounds before it scrolls into view */
                    if (IsMenuGamepadFocusPending)
                        ProcessPendingMenuGamepadFocus();

                    /* Callers run on the UI thread: the platform render loop and the animation counter */
                    MenuCanvas.InvalidateSurface();
                    //if(doGC)
                    //{
                    //    _menuUpdateGCCounter = 0;
                    //    GHApp.PlatformService?.CollectGarbage();
                    //    GC.Collect();
                    //}
                }
            }
        }

        private void StartMenuCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            int refreshRateStyle = MapRefreshRate;
            uint auxAnimationLength = GHConstants.AuxiliaryCanvasAnimationTime / UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle);
            Animation commandAnimation = new Animation(v => MenuCanvas.GeneralAnimationCounter = (long)v, 1, auxAnimationLength);
            commandAnimation.Commit(MenuCanvas, "GeneralAnimationCounter", length: GHConstants.AuxiliaryCanvasAnimationTime, 
                rate: UIUtils.GetAuxiliaryCanvasAnimationInterval(refreshRateStyle), repeat: () => true /* MenuGrid.IsVisible */);
            //_mapUpdateStopWatch.Restart();
        }

        private void StopMenuCanvasAnimation()
        {
            if (GHApp.UsePlatformRenderLoop)
                return;
            if (MenuCanvas.AnimationIsRunning("GeneralAnimationCounter"))
                MenuCanvas.AbortAnimation("GeneralAnimationCounter");
            //if(_mapUpdateStopWatch.IsRunning)
            //    _mapUpdateStopWatch.Stop();
        }


        private readonly object _menuPositionLock = new object();
        private bool[] _menuPositionSavingOn = new bool[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private float[] _savedMenuScrollOffset = new float[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private float[] _savedMenuEquipmentScrollOffset = new float[(int)ghmenu_styles.MAX_GHMENU_STYLES];
        private bool[] _savedEquipmentSideOn = new bool[(int)ghmenu_styles.MAX_GHMENU_STYLES];

        private void ToggleMenuPositionSaving(int menuStyle, int toggleValue)
        {
            lock (_menuPositionLock)
            {
                _menuPositionSavingOn[menuStyle] = toggleValue != 0;
                _savedMenuScrollOffset[menuStyle] = 0.0f;
                _savedMenuEquipmentScrollOffset[menuStyle] = 0.0f;
                _savedEquipmentSideOn[menuStyle] = false;
                _savedMenuFocusIndex[menuStyle] = -1;
            }
        }

        private GlyphImageSource _menuGlyphImageSource = new GlyphImageSource();

        public GlyphImageSource MenuGlyphImage
        {
            get
            {
                return _menuGlyphImageSource;
            }
        }

        public bool IsMenuGlyphVisible
        {
            get
            {
                return (Math.Abs(_menuGlyphImageSource.Glyph) > 0 && _menuGlyphImageSource.Glyph != GHApp.NoGlyph);
            }
        }

        //private readonly object _menuDrawOnlyLock = new object();
        private int _menuDrawOnlyClear = 1;
        private int _menuRefresh = 0;
        private int _delayedMenuShow = 0;
        private int _delayedMenuShowDoTextHide = 0;
        public bool MenuDrawOnlyClear { get { return Interlocked.CompareExchange(ref _menuDrawOnlyClear, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuDrawOnlyClear, value ? 1 : 0); } }
        public bool MenuRefresh { get { return Interlocked.CompareExchange(ref _menuRefresh, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuRefresh, value ? 1 : 0); } }
        public bool DelayedMenuShow { get { return Interlocked.CompareExchange(ref _delayedMenuShow, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedMenuShow, value ? 1 : 0); } }
        public bool DelayedMenuShowDoTextHide { get { return Interlocked.CompareExchange(ref _delayedMenuShowDoTextHide, 0, 0) != 0; } set { Interlocked.Exchange(ref _delayedMenuShowDoTextHide, value ? 1 : 0); } }

        /* allowRadial false shows the list even where a gamepad radial would answer the menu */
        private async Task ShowMenuCanvas(GHMenuInfo menuinfo, GHPublishedWindow ghwindow, bool allowRadial = true)
        {
            /* The Cast menu and its spell command menu go to the gamepad Spells radial, which answers them without the canvas */
            if (allowRadial && TryShowMenuAsGamepadSpellRadial(menuinfo, ghwindow))
                return;

            MenuShowsHotbarSlots = GHGamepadService.IsEnabled && GHGamepadService.IsActive;

            /* Cancel delayed menu hide */
#if GNH_MAUI
            StopMenuHideTimers();
#endif
            //lock (_menuHideCancelledLock)
            {
                if(MenuHideOn)
                {
                    MenuHideCancelled = true;
#if GNH_MAUI
                    /* The stopped timer never runs DoTimedMenuHide, which clears MenuHideOn */
                    MenuHideOn = false;
#endif
                }
            }

            MenuCancelButton.IsEnabled = true;
            /* Enabling OKButton is done below */

            /* On iOS, hide MenuStack to start fade in */
            if (GHApp.IsiOS)
            {
                MenuStack.IsVisible = false;
            }

            /* Cancel delayed text hide */
            bool dohidetext = false;
            //lock(_delayedTextHideLock)
            {
                if(DelayedTextHideOn)
                {
                    DelayedTextHideCancelled = true;
                    dohidetext = true;
                }
            }
            RefreshScreen = false;

            EquipmentSlotActive = null;
            EquipmentDrawFirstTime = true;
            MenuEquipmentSideShown = menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT;
            MenuDrawOnlyClear = true;
            MenuRefresh = false;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuDrawOnlyClear = true;
            //    _menuRefresh = false;
            //}

            if (menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY || menuinfo.Style == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT || menuinfo.Style == ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY)
            {
                GHGame curGame = GHApp.CurrentGHGame;
                if (curGame != null)
                {
                    lock (curGame.StatusFieldLock)
                    {
                        MenuIsTwoWeap = curGame.StatusFields[(int)NhStatusFields.BL_2WEP].IsEnabled && !string.IsNullOrWhiteSpace(curGame.StatusFields[(int)NhStatusFields.BL_2WEP].Text);
                    }
                }
                else
                    MenuIsTwoWeap = false;
            }
            else
            {
                MenuIsTwoWeap = false;
            }

            GHApp.DebugWriteProfilingStopwatchTimeAndStart("ShowMenuCanvas Start");
            float customScale = GHApp.CustomScreenScale;
            float menuTextScale = customScale * GHApp.MenuTextSizeScale;
            MenuTouchDictionary.Clear();
            lock(_menuScrollLock)
            {
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
            }

            /* Set headers */
            if (menuinfo.Header == null)
            {
                MenuHeaderLabel.IsVisible = true;
                MenuHeaderLabel.Text = " ";
                MenuHeaderLabel.OutlineWidth = 0;
            }
            else
            {
                MenuHeaderLabel.IsVisible = true;
                MenuHeaderLabel.Text = menuinfo.Header;
                MenuHeaderLabel.OutlineWidth = UIUtils.MenuHeaderOutlineWidth(menuinfo.Style);
            }
            MenuHeaderLabel.FontFamily = UIUtils.MenuHeaderFontFamily(menuinfo.Style);
            MenuHeaderLabel.FontSize = UIUtils.MenuHeaderFontSize(menuinfo.Style) * menuTextScale;
            MenuHeaderLabel.TextColor = UIUtils.MenuHeaderTextColor(menuinfo.Style);
            MenuHeaderLabel.OutlineColor = UIUtils.MenuHeaderOutlineColor(menuinfo.Style);

            if (menuinfo.Subtitle == null)
            {
                MenuSubtitleLabel.IsVisible = false;
                MenuSubtitleLabel.Text = "";
                MenuSubtitleLabel.OutlineWidth = 0;
                MenuSubtitleLabel.Margin = new Thickness();
            }
            else
            {
                MenuSubtitleLabel.Text = menuinfo.Subtitle;
                MenuSubtitleLabel.FontFamily = UIUtils.MenuSubtitleFontFamily(menuinfo.Style);
                MenuSubtitleLabel.FontSize = UIUtils.MenuSubtitleFontSize(menuinfo.Style) * menuTextScale;
                MenuSubtitleLabel.UseSpecialSymbols = UIUtils.MenuSubtitleUsesSpecialSymbols(menuinfo.Style);
                MenuSubtitleLabel.WordWrapSeparator = UIUtils.MenuSubtitleWordWrapSeparator(menuinfo.Style);
                MenuSubtitleLabel.DisplayWrapSeparator = UIUtils.MenuSubtitleDisplayWrapSeparator(menuinfo.Style);
                MenuSubtitleLabel.TextColor = UIUtils.MenuSubtitleTextColor(menuinfo.Style);
                MenuSubtitleLabel.OutlineColor = UIUtils.MenuSubtitleOutlineColor(menuinfo.Style);
                MenuSubtitleLabel.OutlineWidth = UIUtils.MenuSubtitleOutlineWidth(menuinfo.Style);
                MenuSubtitleLabel.Margin = UIUtils.MenuSubtitleMargin(menuinfo.Style, CurrentPageWidth, CurrentPageHeight);
                MenuSubtitleLabel.IsVisible = true;
            }

            /* Update canvas */
            MenuCanvas.PublishedWindow = ghwindow;
            MenuCanvas.MenuStyle = menuinfo.Style;
            MenuCanvas.SelectionHow = menuinfo.SelectionHow;
            MenuCanvas.SelectionIndex = -1;
            if (menuinfo.SelectionHow == SelectionMode.Single)
            {
                bool selectedFound = false;
                int idx = -1;
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                {
                    idx++;
                    if (mi.Selected)
                    {
                        mi.Selected = false; /* Clear out, with single selection we are using SelectionIndex */
                        MenuCanvas.SelectionIndex = idx;
                        selectedFound = true;
                        break;
                    }
                }
                MenuOKButton.IsEnabled = selectedFound;
            }
            else
            {
                MenuOKButton.IsEnabled = true;
            }

            MenuFlipButton.IsEnabled = false;
            MenuFlipButton.IsVisible = false;
            MenuStashAllButton.IsEnabled = false;
            MenuStashAllButton.IsVisible = false;
            switch (menuinfo.Style)
            {
                case ghmenu_styles.GHMENU_STYLE_START_GAME_MENU:
                    MenuBackground.BackgroundStyle = BackgroundStyles.FitToScreen;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.LoadingScreen;
                    MenuBackground.BorderStyle = BorderStyles.None;
                    MenuCanvas.RevertBlackAndWhite = false;
                    MenuCanvas.UseTextOutline = true;
                    MenuCanvas.HideMenuLetters = true;
                    MenuCanvas.MenuButtonStyle = true;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_CHOOSE_DIFFICULTY:
                case ghmenu_styles.GHMENU_STYLE_ACCEPT_PLAYER:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleAlternative;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = true;
                    MenuCanvas.MenuButtonStyle = true;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = true;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_GENERAL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_SKILL_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_CHARACTER:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL:
                case ghmenu_styles.GHMENU_STYLE_VIEW_SPELL_ALTERNATE:
                case ghmenu_styles.GHMENU_STYLE_CHAT:
                case ghmenu_styles.GHMENU_STYLE_SKILLS:
                case ghmenu_styles.GHMENU_STYLE_SKILLS_ALTERNATE:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = menuinfo.SelectionHow == SelectionMode.Single;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuBackground.BorderStyle = MenuCanvas.ClickOKOnSelection ? BorderStyles.SimpleAlternative : BorderStyles.Simple;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELL_COMMAND:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_CATEGORY_LIST:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST_AUTO_OK:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleAlternative;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = true;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = false;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_ITEM_COMMAND:
                case ghmenu_styles.GHMENU_STYLE_PICK_ITEM_LIST:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = true;
                    break;
                case ghmenu_styles.GHMENU_STYLE_SPELLS:
                case ghmenu_styles.GHMENU_STYLE_SPELLS_ALTERNATE:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = true;
                    MenuCanvas.AllowHighlight = false;
                    break;
                case ghmenu_styles.GHMENU_STYLE_INVENTORY:
                case ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT:
                case ghmenu_styles.GHMENU_STYLE_PERMANENT_INVENTORY:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.SimpleTransformTopLeft;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = false;
                    MenuFlipButton.HorizontalOptions = LayoutOptions.Start;
                    double buttonSize = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, CurrentPageWidth, CurrentPageHeight);
                    MenuFlipButton.WidthRequest = buttonSize;
                    //MenuFlipButton.HeightRequest = buttonSize;
                    MenuFlipButton.IsEnabled = true;
                    MenuFlipButton.IsVisible = true;
                    break;
                default:
                    MenuBackground.BackgroundStyle = BackgroundStyles.Automatic;
                    MenuBackground.BackgroundBitmap = BackgroundBitmaps.AutoMenuBackground;
                    MenuBackground.BorderStyle = BorderStyles.Simple;
                    MenuCanvas.RevertBlackAndWhite = !GHApp.DarkMode;
                    MenuCanvas.UseTextOutline = false;
                    MenuCanvas.HideMenuLetters = false;
                    MenuCanvas.MenuButtonStyle = false;
                    MenuCanvas.ClickOKOnSelection = false;
                    MenuCanvas.MenuGlyphAtBottom = false;
                    MenuCanvas.AllowLongTap = true;
                    MenuCanvas.SpecialClickOnLongTap = false;
                    MenuCanvas.AllowHighlight = false;
                    break;
            }

            /* Pick up and Take out menus: per-row stash marks and the Stash all corner */
            MenuShowsStashToggles = (menuinfo.StartFlags & (ulong)GHMenuStartFlags.StashToggles) != 0 && menuinfo.SelectionHow == SelectionMode.Multiple;
            MenuStashMarkDefault = MenuShowsStashToggles && (menuinfo.StartFlags & (ulong)GHMenuStartFlags.StashByDefault) != 0;
            if (MenuShowsStashToggles)
            {
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                    mi.IsStashMarked = MenuStashMarkDefault;
                MenuBackground.BorderStyle = BorderStyles.SimpleStashTopRight;
                MenuStashAllButton.WidthRequest = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, CurrentPageWidth, CurrentPageHeight);
                MenuStashAllButton.IsEnabled = true;
                MenuStashAllButton.IsVisible = true;
            }

            /* Menus that select several items: the Select all corner, where the flip button is in inventory menus */
            bool showSelectAll = menuinfo.SelectionHow == SelectionMode.Multiple && !MenuFlipButton.IsVisible
                && MenuBackground.BorderStyle != BorderStyles.None;
            MenuBackground.ShowSelectAllCorner = showSelectAll;
            if (showSelectAll)
                MenuSelectAllButton.WidthRequest = UIUtils.GetBorderCornerWidth(MenuBackground.BorderStyle, CurrentPageWidth, CurrentPageHeight);
            MenuSelectAllButton.IsEnabled = showSelectAll;
            MenuSelectAllButton.IsVisible = showSelectAll;

            if (MenuCanvas.ClickOKOnSelection && !MenuCanvas.MenuButtonStyle)
            {
                MenuOKButton.Text = "Auto";
                MenuOKButton.Opacity = 0.5;
            }
            else
            {
                MenuOKButton.Text = "OK";
                MenuOKButton.Opacity = 1.0;
            }

            /* Reset glyph */
            MenuWindowGlyphImage.Source = null;

            _menuGlyphImageSource.ReferenceGamePage = this;
            _menuGlyphImageSource.AutoSize = true;
            _menuGlyphImageSource.ObjData = ghwindow.ObjData;
            _menuGlyphImageSource.Glyph = ghwindow.Glyph;
            _menuGlyphImageSource.UseUpperSide = ghwindow.UseUpperSide;

            MenuWindowGlyphImage.WidthRequest = 75 * menuTextScale;
            MenuWindowGlyphImage.HeightRequest = 75 * menuTextScale;
            MenuWindowGlyphImage.ActiveGlyphImageSource = MenuGlyphImage;
            MenuWindowGlyphImage.VerticalOptions = MenuCanvas.MenuGlyphAtBottom ? LayoutOptions.End : LayoutOptions.Start;
            MenuWindowGlyphImage.IsVisible = IsMenuGlyphVisible;

            MenuHeaderLabel.Margin = UIUtils.GetHeaderMarginWithBorder(MenuBackground.BorderStyle, _currentPageWidth, _currentPageHeight);
            MenuCloseGrid.Margin = UIUtils.GetFooterMarginWithBorder(MenuBackground.BorderStyle, _currentPageWidth, _currentPageHeight);
            MenuOKButton.WidthRequest = 135 * customScale;
            MenuOKButton.HeightRequest = 60 * customScale;
            MenuOKButton.FontSize = 20 * customScale;
            MenuCancelButton.WidthRequest = 135 * customScale;
            MenuCancelButton.HeightRequest = 60 * customScale;
            MenuCancelButton.FontSize = 20 * customScale;

            ObservableCollection<GHMenuItem> newmis = new ObservableCollection<GHMenuItem>();
            if (menuinfo != null)
            {
                foreach (GHMenuItem mi in menuinfo.MenuItems)
                {
                    newmis.Add(mi);
                }
            }

            //MainCanvasView.MenuItems = newmis;
            MenuCanvas.MenuItems = newmis;
            //lock (MenuCanvas.MenuItemLock)
            //{
            //    MenuCanvas.MenuItems = newmis;
            //}
            int maxItems = newmis.Count;
            MenuDrawBounds = new DrawBoundInfos(maxItems + 1);
            MenuUIDrawBounds = new DrawBoundInfos(maxItems + 1);

            RefreshMenuRowCounts = true;
            _unselectOnTap = false;

            MenuDrawOnlyClear = false;
            MenuRefresh = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuDrawOnlyClear = false;
            //    _menuRefresh = true;
            //}

            lock (_menuPositionLock)
            {
                if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                {
                    lock(_menuScrollLock)
                    {
                        _menuScrollOffset = _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle];
                        _menuEquipmentScrollOffset = 0; // _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle];
                        MenuEquipmentSideShown = _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle];
                        InterlockedMenuScrollOffset = _menuScrollOffset;
                        InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                    }
                }
            }

            InitMenuGamepadFocus();

            //if (PlayingReplay)
            //{
            //    MenuOKButton.IsEnabled = false;
            //    MenuCancelButton.IsEnabled = false;
            //    MenuHeaderLabel.IsEnabled = false;
            //    MenuStack.IsEnabled = false;
            //    MenuCanvas.IsEnabled = false;
            //    MenuCanvas.EnableTouchEvents = false;
            //}

            DelayedMenuShow = DelayedFadeFromBlackAtStartOn;
            DelayedMenuShowDoTextHide = dohidetext;

            if (!DelayedMenuShow)
                await DoShowMenuCanvas(dohidetext);

            StopMainCanvasAnimation();
            StartMenuCanvasAnimation();
            GHApp.DebugWriteProfilingStopwatchTimeAndStart("ShowMenuCanvas End");
        }

        private async Task DoShowMenuCanvas(bool dohidetext)
        {
            if (GHApp.IsiOS)
            {
                /* On iOS, fade in the menu. NOTE: this was originally a work-around for bad layout performance on iOS */
#if GNH_MAUI
                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                timer.Interval = TimeSpan.FromSeconds(1.0 / 20);
                timer.IsRepeating = false;
                timer.Tick += (s, e) => { DoiOSShowMenuCanvas(dohidetext); };
                timer.Start();
#else
                Device.StartTimer(TimeSpan.FromSeconds(1.0 / 20), () =>
                {
                    DoiOSShowMenuCanvas(dohidetext);
                    return false;
                });
#endif
            }
            else
            {
                //MainGrid.IsVisible = false;
                /* Before the fade, so that a hide during the fade is not overridden */
                IsMainCanvasOn = false;
                if(MenuFadeEffects && !MenuGrid.IsVisible && !TextGrid.IsVisible)
                {
                    MenuGrid.Opacity = 0;
                    MenuGrid.IsVisible = true;
#if GNH_MAUI
                    await MenuGrid.FadeToAsync(1.0);
#else
                    await MenuGrid.FadeTo(1.0);
#endif
                }
                else
                    MenuGrid.IsVisible = true;

                if (dohidetext)
                {
                    TextGrid.IsVisible = false;
                }
            }
        }

        private void DoiOSShowMenuCanvas(bool dohidetext)
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(
#if !DEBUG
                    async
#endif
                    () =>
                {
                    try
                    {
                        MenuStack.CancelAnimations();
                        MenuStack.Opacity = 0.0;
                        MenuStack.IsVisible = true;

                        MenuGrid.IsVisible = true;
                        IsMainCanvasOn = false;
                        if (dohidetext)
                        {
                            TextGrid.IsVisible = false;
                        }
#if !GNH_MAUI
                        MenuStack.ForceLayout();
#endif
#if DEBUG
                        MenuStack.Opacity = 1.0;
#else
#if GNH_MAUI
                        await MenuStack.FadeToAsync(1.0, 256);
#else
                        await MenuStack.FadeTo(1.0, 256);
#endif
#endif
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private readonly GHSkiaFontPaint _menuTextPaint = new GHSkiaFontPaint(GHConstants.MaxMenuTextBlobCacheSize, GHConstants.MaxCachedTextLength, GHConstants.MaxMenuCachedTotalChars);

        private readonly GHSkiaFontPaint _menuDashboardTextPaint = new GHSkiaFontPaint(GHConstants.MaxMenuDashboardTextBlobCacheSize, GHConstants.MaxMenuDashboardCachedTextLength, GHConstants.MaxMenuDashboardCachedTotalChars);
        private readonly GHDebugDashboard _menuDebugDashboard = new GHDebugDashboard(GHDashboardSurface.Menu);

        private SKRect _uiMenuDashboardPanelToggleRect;
        private SKRect _uiMenuDashboardLogToggleRect;

        private SKRect _uiLocalMenuDashboardPanelToggleRect;
        private SKRect _uiLocalMenuDashboardLogToggleRect;
        private bool _touchWithinMenuDashboardToggle = false;
        private bool _touchWithinMenuDashboardLogToggle = false;

        private void FlipMenuCanvas()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await FlipMenuCanvasAsync();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }


        private readonly SKColor _suffixTextColor = new SKColor(220, 220, 220);
        private readonly SKColor _suffixTextColorReverted = new SKColor(35, 35, 35);
        private readonly SKColor _keyIdentifierTextColor = new SKColor(192, 192, 192);
        private readonly SKColor _keyIdentifierTextColorReverted = new SKColor(64, 64, 64);

        private readonly SKColor _inventorySlotBackgroundColor = new SKColor(0xFF, 0x88, 0x00, 0x11);
        private readonly SKColor _menuHighlightSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0x88);
        private readonly SKColor _menuHighlightAutoClickedColor = new SKColor(0xFF, 0xBB, 0x00, 0x99);
        private readonly SKColor _menuHighlightHoverOverSelectableColor = new SKColor(0xFF, 0x88, 0x00, 0x44);
        private readonly SKColor _menuHighlightHoverOverAutoClickableColor = new SKColor(0xFF, 0xBB, 0x00, 0x55);
        private readonly SKColor _menuHighlightHoverOverSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0xAA);
        private readonly SKColor _menuHighlightHoverOverAutoClickedColor = new SKColor(0xFF, 0xBB, 0x00, 0xAA);
        private readonly SKColor _menuHighlightWornColor = new SKColor(0xFF, 0xCC, 0x88, 0x20);

        private readonly SKColor _inventorySlotBackgroundDarkColor = new SKColor(0x66, 0x66, 0x66, 0x44);
        private readonly SKColor _menuHighlightSelectedDarkColor = new SKColor(0x88, 0x88, 0xAA, 0x77);
        private readonly SKColor _menuHighlightHoverOverSelectedDarkColor = new SKColor(0xBB, 0xBB, 0xEE, 0x88);

        /* Gamepad focus selector: a row gets a rounded gradient fill and a glow around it, a button a brightened bitmap
           and a glow; the row glow uses its own scratch paint so the text paint keeps its style */
        private readonly SKColor _menuGamepadFocusFillStartColor = new SKColor(0xFF, 0xC0, 0x30, 0xA0);
        private readonly SKColor _menuGamepadFocusFillEndColor = new SKColor(0xFF, 0xA0, 0x00, 0x50);
        private readonly SKColor _menuGamepadFocusOverSelectedColor = new SKColor(0xFF, 0x88, 0x00, 0xAA);
        private readonly SKColor _menuGamepadFocusGlowDarkColor = new SKColor(0xFF, 0xB0, 0x20, 0xFF);
        private readonly SKColor _menuGamepadFocusGlowLightColor = new SKColor(0xB3, 0x6B, 0x00, 0xC0);
        private readonly SKPaint _menuGamepadFocusGlowPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true };
        private readonly SKPaint _menuGamepadFocusFillPaint = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true, Color = SKColors.White };
        private readonly SKPaint _menuGamepadFocusImagePaint = new SKPaint { ColorFilter = GHGamepadFocusGlow.FocusedImageColorFilter };

        //private readonly object _totalMenuHeightLock = new object();
        private float _totalMenuHeight = 0;
        private float _totalEquipmentMenuHeight = 0;
        private float TotalMenuHeight 
        { 
            get 
            {
                return Interlocked.CompareExchange(ref _totalMenuHeight, 0.0f, 0.0f);
            }
            set 
            { 
                Interlocked.Exchange(ref _totalMenuHeight, value);
            } 
        }
        private float TotalEquipmentMenuHeight
        {
            get
            {
                return Interlocked.CompareExchange(ref _totalEquipmentMenuHeight, 0.0f, 0.0f);
            }
            set
            {
                Interlocked.Exchange(ref _totalEquipmentMenuHeight, value);
            }
        }

        private int _refreshMenuRowCounts = 1;
        //private readonly object _refreshMenuRowCountLock = new object();
        private bool RefreshMenuRowCounts { get { return Interlocked.CompareExchange(ref _refreshMenuRowCounts, 0, 0) != 0; } set { Interlocked.Exchange(ref _refreshMenuRowCounts, value ? 1 : 0); } }
        private bool _menuCanvasThreadChecked = false;

        private readonly object _savedMenuCanvasLock = new object();
        private float _savedMenuCanvasWidth = 0;
        private float _savedMenuCanvasHeight = 0;


        SKColor _darkEquipmentSlotTitleColor = new SKColor(192, 192, 192);
        EquipmentSlot[] _equipmentSlots = new EquipmentSlot[] 
        {
            new EquipmentSlot("Right Hand", (int)InventorySlotPictureIndices.WeaponRight, 0, 0, obj_worn_flags.W_WEP, obj_class_types.WEAPON_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Hand", (int)InventorySlotPictureIndices.WeaponLeft, (int)InventorySlotPictureIndices.Shield, 1, obj_worn_flags.W_WEP2, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SHIELD),
            new EquipmentSlot("Right Swap", (int)InventorySlotPictureIndices.SwapWeaponRight, 0, 0, obj_worn_flags.W_SWAPWEP, obj_class_types.ILLOBJ_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Swap", (int)InventorySlotPictureIndices.SwapWeaponLeft, 0, 0, obj_worn_flags.W_SWAPWEP2, obj_class_types.ILLOBJ_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Quiver", (int)InventorySlotPictureIndices.Quiver, 0, 0, obj_worn_flags.W_QUIVER, obj_class_types.WEAPON_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Amulet",(int)InventorySlotPictureIndices.Amulet, 0, 0, obj_worn_flags.W_AMUL, obj_class_types.AMULET_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Suit", (int)InventorySlotPictureIndices.Suit, 0, 0, obj_worn_flags.W_ARM, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SUIT),
            new EquipmentSlot("Cloak", (int)InventorySlotPictureIndices.Cloak, 0, 0, obj_worn_flags.W_ARMC, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_CLOAK),
            new EquipmentSlot("Robe", (int)InventorySlotPictureIndices.Robe, 0, 0, obj_worn_flags.W_ARMO, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_ROBE),
            new EquipmentSlot("Shirt", (int)InventorySlotPictureIndices.Shirt, 0, 0, obj_worn_flags.W_ARMU, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_SHIRT),
            new EquipmentSlot("Helmet", (int)InventorySlotPictureIndices.Helmet, 0, 0, obj_worn_flags.W_ARMH, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_HELM),
            new EquipmentSlot("Gloves", (int)InventorySlotPictureIndices.Gloves, 0, 0, obj_worn_flags.W_ARMG, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_GLOVES),
            new EquipmentSlot("Boots", (int)InventorySlotPictureIndices.Boots, 0, 0, obj_worn_flags.W_ARMF, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_BOOTS),
            new EquipmentSlot("Bracers", (int)InventorySlotPictureIndices.Bracers, 0, 0, obj_worn_flags.W_ARMB, obj_class_types.ARMOR_CLASS, obj_armor_types.ARM_BRACERS),
            new EquipmentSlot("Right Ring", (int)InventorySlotPictureIndices.RingRight, 0, 0, obj_worn_flags.W_RINGR, obj_class_types.RING_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Left Ring", (int)InventorySlotPictureIndices.RingLeft, 0, 0, obj_worn_flags.W_RINGL, obj_class_types.RING_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Blindfold", (int)InventorySlotPictureIndices.Blindfold, 0, 0, obj_worn_flags.W_BLINDFOLD, obj_class_types.TOOL_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous1, 0, 0, obj_worn_flags.W_MISC, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous2, 0, 0, obj_worn_flags.W_MISC2, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous3, 0, 0, obj_worn_flags.W_MISC3, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous4, 0, 0, obj_worn_flags.W_MISC4, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
            new EquipmentSlot("Misc", (int)InventorySlotPictureIndices.Miscellaneous5, 0, 0, obj_worn_flags.W_MISC5, obj_class_types.MISCELLANEOUS_CLASS, obj_armor_types.MAX_ARMOR_TYPES),
        };

        EquipmentSlot _equipmentSlotActive = null;
        EquipmentSlot EquipmentSlotActive { get { return Interlocked.CompareExchange(ref _equipmentSlotActive, null, null); } set { Interlocked.Exchange(ref _equipmentSlotActive, value); } }
        SKRect[] _equipmentDrawBounds = new SKRect[32];
        SKRect[] _equipmentPaintDrawBounds = new SKRect[32];
        SKRect[] _equipmentTouchDrawBounds = new SKRect[32];
        private readonly object _equipmentRectLock = new object();
        private readonly object _swapButtonRectLock = new object();
        SKRect _swapButtonRect = new SKRect();
        private string _swapButtonImagePath = "resource://" + GHApp.AppResourceName + ".Assets.UI.swap.png";
        private long _allWornBits = 0;

        private int _equipmentDrawFirstTime = 1;
        bool EquipmentDrawFirstTime { get { return Interlocked.CompareExchange(ref _equipmentDrawFirstTime, 0, 0) != 0; } set { Interlocked.Exchange(ref _equipmentDrawFirstTime, value ? 1 : 0); } }

        List<GHMenuItem> _wornMenuItems = new List<GHMenuItem>(32);
        int[] _equipmentMatchingItems = new int[32];
        //int _selectedEquipmentIndex = -1;
        //int SelectedEquipmentIndex { get { return Interlocked.CompareExchange(ref _selectedEquipmentIndex, 0, 0); } set { Interlocked.Exchange(ref _selectedEquipmentIndex, value); } }
        struct DrawBoundInfo
        {
            public SKRect DrawBounds;
            public SKRect EquipmentDrawBounds;
            public SKRect StashDrawBounds;
        }

        class DrawBoundInfos
        {
            public DrawBoundInfo[] DrawBoundList = null;
            public int FirstDrawnMenuItemIdx = -1;
            public int LastDrawnMenuItemIdx = -1;
            public float ScrollOffset = 0;  /* the scroll offset included in the bounds' Top and Bottom */
            public DrawBoundInfos(int boundsSize)
            {
                DrawBoundList = new DrawBoundInfo[boundsSize];
            }
            public void CopyTo(DrawBoundInfos destination, int index)
            {
                if (destination == null)
                    return;
                if (DrawBoundList != null)
                {
                    if (destination.DrawBoundList == null)
                        destination.DrawBoundList = new DrawBoundInfo[DrawBoundList.Length];
                    DrawBoundList.CopyTo(destination.DrawBoundList, index);
                }
                destination.FirstDrawnMenuItemIdx = FirstDrawnMenuItemIdx;
                destination.LastDrawnMenuItemIdx = LastDrawnMenuItemIdx;
                destination.ScrollOffset = ScrollOffset;
            }
        }

        private DrawBoundInfos _menuDrawBounds = null;
        private DrawBoundInfos _menuUIDrawBounds = null;

        private readonly object _menuUIDrawBoundsLock = new object();
        private DrawBoundInfos MenuDrawBounds { get { return Interlocked.CompareExchange(ref _menuDrawBounds, null, null); } set { Interlocked.Exchange(ref _menuDrawBounds, value); } }
        private DrawBoundInfos MenuUIDrawBounds { get { return Interlocked.CompareExchange(ref _menuUIDrawBounds, null, null); } set { Interlocked.Exchange(ref _menuUIDrawBounds, value); } }

        private int _menuIsTwoWeap = 0;
        private bool MenuIsTwoWeap { get { return Interlocked.CompareExchange(ref _menuIsTwoWeap, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuIsTwoWeap, value ? 1 : 0); } }

        public string GetInventorySlotName(long wornBits)
        {
            if (wornBits == 0)
                return "";
            foreach(var slot in _equipmentSlots)
            {
                if (wornBits == (long)slot.WornFlag)
                    return slot.SlotName;
            }
            return "";
        }
        public int GetInventorySlotPictureIndex(long wornBits, bool isShield)
        {
            if (wornBits == 0)
                return -1;
            foreach (var slot in _equipmentSlots)
            {
                if (wornBits == (long)slot.WornFlag)
                {
                    if (slot.AltPictureStyle == 0)
                        return slot.PictureIndex;
                    else if (slot.AltPictureStyle == 1 && isShield)
                        return slot.AltPictureIndex;
                    else
                        return slot.PictureIndex;
                }
            }
            return -1;
        }

        private void ClearDrawBounds(int maxItems)
        {
            if (maxItems > 0)
            {
                MenuDrawBounds = new DrawBoundInfos(maxItems + 1);
                MenuUIDrawBounds = new DrawBoundInfos(maxItems + 1);
            }
        }
        //private void ClearNormalDrawBounds()
        //{
        //    if (MenuCanvas.MenuItems == null)
        //        return;
        //    for (int i = 0; i < MenuCanvas.MenuItems.Count; i++)
        //        MenuCanvas.MenuItems[i].DrawBounds = new SKRect();
        //}
        //private void ClearEquipmentDrawBounds()
        //{
        //    if (MenuCanvas.MenuItems == null)
        //        return;
        //    for (int i = 0; i < MenuCanvas.MenuItems.Count; i++)
        //        MenuCanvas.MenuItems[i].EquipmentDrawBounds = new SKRect();
        //}

        /* To be used only from PaintSurfance thread */
        private readonly List<GHScreenLogEntry> _localMenuScreenDebugLogs = new List<GHScreenLogEntry>();

        private void MenuCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            if (!TryBeginAuxiliaryPaint(ref _isMenuCanvasDrawing))
                return;
            try
            {
                PaintMenuCanvas(sender, e);
            }
            finally
            {
                Interlocked.Exchange(ref _isMenuCanvasDrawing, 0);
            }
        }

        private void PaintMenuCanvas(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isMenuOnMainThread = MainThread.IsMainThread;
            if (!_menuCanvasThreadChecked && !isMenuOnMainThread)
            {
                _menuCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("MenuCanvas_PaintSurface not on main thread!");
            }

            if (!MenuGrid.ThreadSafeIsVisible || LoadingGrid.ThreadSafeIsVisible)
                return;

            SKSurface surface = e.Surface;
            SKCanvas canvas = surface.Canvas;
            float canvaswidth = e.Info.Width; // referenceCanvasView.CanvasSize.Width;
            float canvasheight = e.Info.Height; // referenceCanvasView.CanvasSize.Height;
            bool isLandscape = canvaswidth > canvasheight;

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_savedMenuCanvasLock, ref lockTaken);
                if (lockTaken)
                {
                    _savedMenuCanvasWidth = canvaswidth;
                    _savedMenuCanvasHeight = canvasheight;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_savedMenuCanvasLock);
            }
            lockTaken = false;

            SKRect menuDashboardPanelToggleRect = new SKRect();
            SKRect menuDashboardLogToggleRect = new SKRect();

            canvas.Clear();
            if (MenuDrawOnlyClear)
                return;
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}

            if (canvaswidth <= 16 || canvasheight <= 16)
                return;

            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;

            var localMenuDrawBounds = MenuDrawBounds;
            if (localMenuDrawBounds == null)
                return;

            GHApp.CopyRecentScreenLog(_localMenuScreenDebugLogs, GHConstants.MenuDashboardLogLines);

            ghmenu_styles menuStyle = MenuCanvas.MenuStyle;
            int selectionIndex = MenuCanvas.SelectionIndex;
            SelectionMode selectionHow = MenuCanvas.SelectionHow;
            float scale = GHApp.DisplayDensity; // (float)Math.Sqrt((double)(canvaswidth * canvasheight / (float)(referenceCanvasView.Width * referenceCanvasView.Height)));
            float screenScale = GHApp.CustomScreenScale;
            float customScale = screenScale * GHApp.MenuTextSizeScale;
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            bool isHighFilterQuality = MenuHighFilterQuality;
            bool isHighlightedKeys = MenuHighlightedKeys;
            bool usingGL = MenuCanvas.UseGL;
            bool fixRects = GHApp.FixRects;
            bool fixFiltering = isHighFilterQuality && GHApp.FixFiltering; /* Applies only when high quality filtering is on; it is to remove the coloring from outside the tile due to linear filtering */
            bool revertBW = MenuCanvas.RevertBlackAndWhite;
            bool isInventory = (menuStyle >= ghmenu_styles.GHMENU_STYLE_INVENTORY && menuStyle <= ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY) || menuStyle == ghmenu_styles.GHMENU_STYLE_INVENTORY_EQUIPMENT;
            float x = 0, y = 0;
            string str;
            SKRect textBounds = new SKRect();
            SKPoint menuHoverPoint = new SKPoint();
            bool isMenuHovering = false;
            /* While the gamepad is the active input, its focus replaces the mouse hover */
            bool gamepadFocusVisible = GHGamepadService.IsActive;
            int gamepadFocusIndex = MenuGamepadFocusIndex;
#if WINDOWS || GNH_AVALONIA
            if (!gamepadFocusVisible)
            {
                lock (_menuHoverLock)
                {
                    menuHoverPoint = _menuHoverPoint;
                    isMenuHovering = _menuIsHovering;
                }
            }
#endif

            {
                GHSkiaFontPaint textPaint = _menuTextPaint;
                /* Owning thread only: applies a setting change and any requested clear */
                textPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                _menuDashboardTextPaint.SyncBlobCache(GHApp.UseTextBlobCaching);
                textPaint.Reset();
                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = GHConstants.MenuDefaultRowHeight * scale * customScale;
                float picturewidth = 64.0f * textPaint.FontSpacing / 48.0f;
                float picturepadding = 9 * scale * customScale;
                float leftinnerpadding = 5;
                double menumarginx = MenuCanvas.MenuButtonStyle ? 30.0 : 15.0;
                double menuwidth = Math.Max(1.0, Math.Min(MenuCanvas.ThreadSafeWidth - menumarginx * 2, UIUtils.MenuViewWidthRequest(menuStyle) * customScale));
                float menuwidthoncanvas = (float)(menuwidth * scale);
                float scaledmenumarginx = (float)menumarginx * scale;
                float leftmenupadding = Math.Max(0, (canvaswidth - menuwidthoncanvas) / 2);
                float rightmenupadding = leftmenupadding;
                bool isDarkMode = GHApp.DarkMode;
                bool isEquipmentSideShown = MenuEquipmentSideShown;
                bool areEquipmentIconsShown = GHApp.ShowEquipmentIcons;
                GHMenuItem selectedEquipmentItem = null;
                float innerleftpadding = 0;
                float curmenuoffset = isEquipmentSideShown ? InterlockedEquipmentMenuScrollOffset : InterlockedMenuScrollOffset;
                EquipmentSlot equipmentSlotActive = EquipmentSlotActive;
                bool menuIsTwoWeap = MenuIsTwoWeap;
                bool equipmentDrawFirstTime = EquipmentDrawFirstTime;

                if (isEquipmentSideShown)
                {
                    y = curmenuoffset;
                    int numRows = isLandscape ? 4 : 6;
                    int numColumns = (_equipmentSlots.Length - 1) / numRows + 1;
                    float framewidth = picturewidth + picturewidth / 2;
                    float framepadding = (framewidth - picturewidth) / 2;
                    float frameborderpadding = (framewidth * 19) / 177;
                    float minrowheight = textPaint.FontSpacing;
                    float pictureverticalpadding = (picturewidth - minrowheight) / 2;
                    float framexmargin = framewidth / 5;
                    float frameymargin = framewidth / 10;
                    float totalgridwith = numColumns * framewidth + (numColumns - 1) * framexmargin;
                    innerleftpadding = Math.Max(0, (menuwidthoncanvas - totalgridwith) / 2);
                    bool showSwapButton = (equipmentSlotActive != null && (equipmentSlotActive.WornFlag == obj_worn_flags.W_SWAPWEP || equipmentSlotActive.WornFlag == obj_worn_flags.W_SWAPWEP2));

                    if (equipmentDrawFirstTime)
                    {
                        _wornMenuItems.Clear();
                        _allWornBits = 0;
                        for (int j = 0; j < _equipmentSlots.Length; j++)
                            _equipmentMatchingItems[j] = 0;
                        for (int i = 0; i < menuItems?.Count; i++)
                        {
                            var menuItem = menuItems[i];
                            if (menuItem != null)
                            {
                                long wornBits = menuItem.ObjWornBits;
                                if (wornBits != 0L)
                                {
                                    _allWornBits |= wornBits;
                                    _wornMenuItems.Add(menuItem);
                                }
                                for (int j = 0; j < _equipmentSlots.Length; j++)
                                    if (menuItem.EquipmentSlotMatch(_equipmentSlots[j], menuIsTwoWeap))
                                        _equipmentMatchingItems[j]++;
                            }
                        }
                        EquipmentDrawFirstTime = false;
                    }
                    int count = 0;
                    float baseTextSize = 10 * scale * customScale;
                    textPaint.TextSize = baseTextSize;
                    x += leftmenupadding + innerleftpadding;
                    float start_x = x;
                    SKImage slotBitmap = isDarkMode ? GHApp.InventorySlotDarkBitmap : GHApp.InventorySlotLightBitmap;
                    textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                    float gridHeight = 0;
                    bool gridHeightFirst = true;
                    bool isBimanual = false;
                    bool isSwapBimanual = false;
                    GHMenuItem foundBimanualItem = null;
                    GHMenuItem foundBimanualSwapItem = null;
                    int equipIdx = -1;

                    foreach (var slot in _equipmentSlots)
                    {
                        equipIdx++;
                        GHMenuItem foundItem = null;
                        int foundItemIndex = -1;
                        if ((_allWornBits & (long)slot.WornFlag) != 0)
                        {
                            for (int i = 0; i < _wornMenuItems.Count; i++)
                            {
                                var menuItem = _wornMenuItems[i];
                                if (menuItem != null)
                                {
                                    long wornBits = menuItem.ObjWornBits;
                                    if (wornBits == (long)slot.WornFlag)
                                    {
                                        foundItem = menuItem;
                                        foundItemIndex = MenuCanvas.MenuItems?.IndexOf(foundItem) ?? -1;
                                        if (slot.WornFlag == obj_worn_flags.W_WEP && foundItem.IsObjBimanual)
                                        {
                                            isBimanual = true;
                                            foundBimanualItem = foundItem;
                                        }
                                        else if (slot.WornFlag == obj_worn_flags.W_SWAPWEP && foundItem.IsObjBimanual)
                                        {
                                            isSwapBimanual = true;
                                            foundBimanualSwapItem = foundItem;
                                        }
                                        break;
                                    }
                                }
                            }
                        }

                        float textpadding = - textPaint.FontMetrics.Ascent;
                        x += framewidth / 2;
                        y += textpadding;
                        if (!string.IsNullOrEmpty(slot.SlotName))
                            textPaint.DrawTextOnCanvas(canvas, slot.SlotName, x, y, SKTextAlign.Center);

                        x = start_x;
                        y += textPaint.FontMetrics.Descent;
                        float highLightPadding = (framewidth * 4) / 177;
                        SKRect picRect = new SKRect(x, y, x + framewidth, y + framewidth);
                        SKRect highlightRect = new SKRect(x + highLightPadding, y + highLightPadding, x + framewidth - highLightPadding, y + framewidth - highLightPadding);
                        _equipmentPaintDrawBounds[equipIdx] = picRect;
                        bool isHover = isMenuHovering && picRect.Contains(menuHoverPoint);
                        bool selMatches = selectionIndex >= 0 && foundItemIndex >= 0 && selectionIndex == foundItemIndex;
                        bool isItemSelected = (foundItem != null && (selMatches || foundItem.Selected));
                        bool isHighlighted = (equipmentSlotActive != null && slot.WornFlag == equipmentSlotActive.WornFlag);
                        bool isNotActiveBimanual = (slot.WornFlag == obj_worn_flags.W_WEP2 && isBimanual);
                        bool isNotActiveSwapBimanual = (slot.WornFlag == obj_worn_flags.W_SWAPWEP2 && isSwapBimanual);
                        bool isNotActive = isNotActiveBimanual || isNotActiveSwapBimanual;
                        float extraOpacity = 1.0f;
                        if (foundItem != null && selMatches)
                        {
                            selectedEquipmentItem = foundItem;
                        }
                        SKColor oldColor = textPaint.Color;
                        textPaint.Color = isHighlighted ? (isDarkMode ? (isHover ? _menuHighlightHoverOverSelectedDarkColor : _menuHighlightSelectedDarkColor) : (isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor)) : (isDarkMode ? _inventorySlotBackgroundDarkColor : _inventorySlotBackgroundColor);
                        textPaint.Style = SKPaintStyle.Fill;
                        if (!isNotActive)
                            canvas.DrawRect(highlightRect, textPaint.Paint);
                        textPaint.Color = oldColor;

                        if (isNotActive)
                            textPaint.Color = UIUtils.GHSemiTransparentBlack;
                        else if (isHover)
                            textPaint.Paint.ColorFilter = UIUtils.HighlightColorFilter;
                        else if (isHighlighted)
                            textPaint.Paint.ColorFilter = UIUtils.MapHighlightColorFilter;
                        canvas.DrawImage(slotBitmap, picRect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , textPaint.Paint);
                        textPaint.Paint.ColorFilter = null;
                        textPaint.Color = oldColor;
                        if (foundItem != null && foundItemIndex >= 0)
                        {
                            localMenuDrawBounds.DrawBoundList[foundItemIndex].EquipmentDrawBounds = picRect;
                        }

                        x += framepadding;
                        y += framepadding;

                        bool origItemFound = foundItem != null;

                        if (isNotActive && foundItem == null)
                        {
                            if (isNotActiveBimanual && foundBimanualItem != null)
                            {
                                foundItem = foundBimanualItem;
                                extraOpacity = 0.5f;
                            }
                            else if (isNotActiveSwapBimanual && foundBimanualSwapItem != null)
                            {
                                foundItem = foundBimanualSwapItem;
                                extraOpacity = 0.5f;
                            }
                        }

                        if (foundItem != null)
                        {
                            y += pictureverticalpadding;
                            /* Icon */
                            float glyph_start_y = y;
                            if (!(glyph_start_y + minrowheight <= 0 || glyph_start_y >= canvasheight))
                            {
                                canvas.Save();
                                try
                                {
                                    foundItem.GlyphImageSource.AutoSize = true;
                                    foundItem.GlyphImageSource.DoAutoSize();
                                    if (foundItem.GlyphImageSource.Height > 0)
                                    {
                                        float glyphxcenterpadding = (picturewidth - minrowheight * foundItem.GlyphImageSource.Width / foundItem.GlyphImageSource.Height) / 2;
                                        canvas.Translate(x + glyphxcenterpadding, glyph_start_y);
                                        canvas.Scale(minrowheight / Math.Max(1, foundItem.GlyphImageSource.Height));
                                        foundItem.GlyphImageSource.DrawOnCanvas(canvas, usingGL, isHover, isHighFilterQuality, fixRects, fixFiltering, extraOpacity);
                                    }
                                }
                                finally
                                {
                                    canvas.Restore();
                                }
                                if (foundItem.MaxCount > 1)
                                {
                                    textPaint.TextSize = baseTextSize * 1.1f;
                                    textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                                    textPaint.DrawTextOnCanvas(canvas, foundItem.MaxCount.ToString(), 
                                        //x + picturewidth, y + minrowheight + pictureverticalpadding - textPaint.FontMetrics.Descent,
                                        //x + picturewidth, y - pictureverticalpadding + framepadding / 8 - textPaint.FontMetrics.Ascent,
                                        x, y - pictureverticalpadding - textPaint.FontMetrics.Ascent,
                                        SKTextAlign.Left);
                                    textPaint.Color = oldColor;
                                    textPaint.TextSize = baseTextSize;
                                }
                            }
                        }
                        else
                        {
                            int slotPicIndex = slot.AltPictureStyle == 0 ? slot.PictureIndex : slot.AltPictureStyle == 1 && !menuIsTwoWeap ? slot.AltPictureIndex : slot.PictureIndex;
                            SKRect wornRect = new SKRect(x, y, x + picturewidth, y + picturewidth);
                            SKImage bitmap = GHApp.InventoryIconBitmaps[slotPicIndex];
                            textPaint.Paint.ColorFilter = isNotActive ? (isDarkMode ? UIUtils.InventoryDarkInactiveColorFilter : UIUtils.InventoryLightInactiveColorFilter) : (isDarkMode ? UIUtils.InventoryDarkUnwornColorFilter : UIUtils.InventoryLightUnwornColorFilter);
                            if (bitmap != null)
                                canvas.DrawImage(bitmap, wornRect
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                , textPaint.Paint);
                            textPaint.Paint.ColorFilter = null;

                            y += pictureverticalpadding;
                        }

                        int numOtherItems = _equipmentMatchingItems[equipIdx] - (origItemFound ? 1 : 0);
                        if (numOtherItems > 0)
                        {
                            textPaint.TextSize = baseTextSize * 1.1f;
                            textPaint.Color = isDarkMode ? _darkEquipmentSlotTitleColor : SKColors.SaddleBrown;
                            textPaint.DrawTextOnCanvas(canvas, numOtherItems.ToString(),
                                //x + picturewidth / 2, y + picturewidth / 2 - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent,
                                x + picturewidth - framepadding / 8, y - pictureverticalpadding + picturewidth - framepadding / 8,
                                SKTextAlign.Right);
                            textPaint.Color = oldColor;
                            textPaint.TextSize = baseTextSize;
                        }

                        x = start_x;
                        y += minrowheight + pictureverticalpadding + framepadding;
                        //y += textPaint.FontMetrics.Descent + frameborderpadding;
                        y += frameymargin;
                        count++;
                        if ((count % numRows) == 0)
                        {
                            if (y > gridHeight || gridHeightFirst)
                            {
                                gridHeight = y;
                                gridHeightFirst = false;
                            }
                            x += framewidth + framexmargin;
                            start_x = x;
                            y = curmenuoffset;
                        }
                    }

                    SKRect swapButtonRect;
                    if (showSwapButton)
                    {
                        y += textPaint.FontMetrics.Descent + framepadding;
                        swapButtonRect = new SKRect(x, y, x + framewidth, y + framewidth);
                        bool isSwapHover = isMenuHovering && swapButtonRect.Contains(menuHoverPoint);
                        if (isSwapHover)
                            textPaint.Paint.ColorFilter = UIUtils.HighlightColorFilter;
                        canvas.DrawImage(GHApp.GetCachedImageSourceBitmap(_swapButtonImagePath, true), swapButtonRect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        , textPaint.Paint);
                        textPaint.Paint.ColorFilter = null;
                    }
                    else 
                        swapButtonRect = new SKRect();

                    lockTaken = false;
                    try
                    {
                        Monitor.TryEnter(_swapButtonRectLock, ref lockTaken);
                        if (lockTaken)
                        {
                            _swapButtonRect = swapButtonRect;
                        }
                    }
                    finally
                    {
                        if (lockTaken)
                            Monitor.Exit(_swapButtonRectLock);
                    }
                    lockTaken = false;

                    x = leftmenupadding + innerleftpadding;
                    y = gridHeight;
                    TotalEquipmentMenuHeight = y - curmenuoffset;

                    lockTaken = false;
                    try
                    {
                        Monitor.TryEnter(_equipmentRectLock, ref lockTaken);
                        if (lockTaken)
                        {
                            _equipmentPaintDrawBounds.CopyTo(_equipmentDrawBounds, 0);
                        }
                    }
                    finally
                    {
                        if (lockTaken)
                            Monitor.Exit(_equipmentRectLock);
                    }
                    lockTaken = false;
                }

                if (!isEquipmentSideShown || selectedEquipmentItem != null || equipmentSlotActive != null)
                {
                    if (!isEquipmentSideShown)
                        y = curmenuoffset;
                    float accel_fixed_width = 10;
                    bool first = true, firstDrawn = true;
                    float bottomPadding = 0;
                    float topPadding = 0;
                    float maintext_x_start = 0;
                    float fontspacingpadding = 0;
                    bool wrapglyph = MenuCanvas.PublishedWindow != null && isEquipmentSideShown ? MenuCanvas.PublishedWindow.WrapGlyph : false;
                    float glyphpadding = 0;
                    float glyphystart = isEquipmentSideShown ? 0 : scale * (float)Math.Max(0.0, MenuWindowGlyphImage.ThreadSafeY - MenuCanvas.ThreadSafeY);
                    float glyphyend = isEquipmentSideShown ? 0 : scale * (float)Math.Max(0.0, MenuWindowGlyphImage.ThreadSafeY + MenuWindowGlyphImage.ThreadSafeHeight - MenuCanvas.ThreadSafeY);
                    //lock (MenuCanvas.MenuItemLock)
                    {
                        bool has_pictures = false;
                        bool has_identifiers = false;
                        localMenuDrawBounds.FirstDrawnMenuItemIdx = -1;
                        localMenuDrawBounds.LastDrawnMenuItemIdx = -1;
                        localMenuDrawBounds.ScrollOffset = curmenuoffset;
                        foreach (GHMenuItem mi in menuItems)
                        {
                            if (mi.IsTapSelectable || mi.SpecialMark != '\0')
                                has_identifiers = true;

                            if (mi.IsGlyphVisible)
                                has_pictures = true;

                            if (has_identifiers && has_pictures)
                                break;
                        }

                        bool showHotbarSlots = MenuShowsHotbarSlots;
                        bool showStashToggles = MenuShowsStashToggles;
                        //lock (_refreshMenuRowCountLock)
                        {
                            int idx = -1;
                            float firstMinRowHeight = -1;
                            foreach (GHMenuItem mi in menuItems)
                            {
                                idx++;
                                if (isEquipmentSideShown && (equipmentSlotActive != null ? !mi.EquipmentSlotMatch(equipmentSlotActive, menuIsTwoWeap) : selectedEquipmentItem != mi))
                                {
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds = new SKRect();
                                    continue;
                                }

                                bool IsMiButton = mi.IsButton;
                                float extra_vertical_padding = IsMiButton ? 12f : 0f;

                                /* Padding */
                                bottomPadding = (mi.BottomPadding + extra_vertical_padding) * scale * customScale;
                                topPadding = (mi.TopPadding + extra_vertical_padding) * scale * customScale;

                                /* Text Size and Minimum Row Height */
                                if ((mi.NHAttribute & (int)MenuItemAttributes.HalfSize) != 0)
                                    textPaint.TextSize = (mi.MinimumTouchableTextSize / 2) * scale * customScale;
                                else
                                    textPaint.TextSize = mi.MinimumTouchableTextSize * scale * customScale;
                                float minrowheight = mi.MinimumRowHeight(textPaint.FontSpacing, bottomPadding, topPadding, canvaswidth, canvasheight);
                                /* A hotbar slot circle or a container's item count circle sits at the row's right end; the text wraps short of it */
                                float rowrightpadding = rightmenupadding + ((showHotbarSlots && mi.HotbarSlot > 0) || mi.IsContentsKnown ? minrowheight * 1.1f : 0f);
                                /* The stash icon takes the worn icon's place at the row's right end; the count circle moves left of it */
                                bool rowShowsStashIcon = showStashToggles && mi.IsTapSelectable;
                                float stashSlotWidth = rowShowsStashIcon ? minrowheight * 1.1f : 0f;
                                float paddingAdjustment = 0;
                                if (firstMinRowHeight == -1)
                                    firstMinRowHeight = minrowheight;
                                if ((isInventory || showStashToggles) && !isEquipmentSideShown && firstMinRowHeight > 0 && leftmenupadding > firstMinRowHeight / 2 + scaledmenumarginx)
                                    paddingAdjustment += -firstMinRowHeight / 2;
                                if (!isEquipmentSideShown || !isLandscape)
                                    x = leftmenupadding + paddingAdjustment;
                                else
                                    x = leftmenupadding + innerleftpadding;
                                /* Where the icon column right of the text does not fit, the text wraps short of the stash icon */
                                if (rowShowsStashIcon
                                    && !(x + (canvaswidth - leftmenupadding - rightmenupadding - (isEquipmentSideShown && isLandscape ? innerleftpadding * 2 : 0)) + minrowheight < canvaswidth - scaledmenumarginx))
                                    rowrightpadding += stashSlotWidth;

                                //mi.DrawBounds.Left = x;
                                localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Left = x;

                                float mainfontsize = (float)mi.FontSize * scale * customScale;
                                float relsuffixsize = (float)mi.RelativeSuffixFontSize;
                                float suffixfontsize = relsuffixsize * mainfontsize;
                                string mainFontFamily = mi.FontFamily;
                                SKTypeface mainFont = GHApp.GetTypefaceByName(mainFontFamily);
                                textPaint.Typeface = mainFont;
                                textPaint.TextSize = mainfontsize;
                                //textPaint.TextAlign = SKTextAlign.Left;

                                if (MenuWindowGlyphImage.ThreadSafeIsVisible && wrapglyph)
                                    glyphpadding = scale * (float)Math.Max(0.0, MenuCanvas.ThreadSafeX + MenuCanvas.ThreadSafeWidth - MenuWindowGlyphImage.ThreadSafeX);
                                else
                                    glyphpadding = 0;

                                float drawbtop = y;
                                float drawbbottom = 0;
                                float drawbright = 0;
                                //mi.DrawBounds.Top = drawbtop;
                                localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Top = drawbtop;
                                //if (mi.DrawBounds.Top >= canvasheight)
                                //    break;

                                if (first)
                                {
                                    accel_fixed_width = textPaint.MeasureText("A"); // textPaint.FontMetrics.AverageCharacterWidth; // + 3 * textPaint.MeasureText(" ");
                                    maintext_x_start = leftmenupadding + paddingAdjustment + leftinnerpadding + (has_identifiers && !MenuCanvas.HideMenuLetters ? accel_fixed_width : 0) + (has_pictures ? picturepadding + picturewidth + picturepadding : !MenuCanvas.HideMenuLetters ? accel_fixed_width : 0 /*textPaint.FontMetrics.AverageCharacterWidth*/);
                                    first = false;
                                }

                                int maintextrows = 1;
                                int suffixtextrows = 0;
                                int suffix2textrows = 0;

                                string[] maintextsplit = mi.MainTextSplit;
                                string[] suffixtextsplit = mi.SuffixTextSplit;
                                string[] suffix2textsplit = mi.Suffix2TextSplit;
                                List<byte[]> mainattrssplit = mi.MainSplitAttrs;
                                List<byte[]> suffixattrssplit = mi.SuffixSplitAttrs;
                                List<byte[]> suffix2attrssplit = mi.Suffix2SplitAttrs;
                                List<byte[]> maincolorssplit = mi.MainSplitColors;
                                List<byte[]> suffixcolorssplit = mi.SuffixSplitColors;
                                List<byte[]> suffix2colorssplit = mi.Suffix2SplitColors;

                                List<float> mainrowwidths = null, suffixrowwidths = null, suffix2rowwidths = null;

                                if (RefreshMenuRowCounts || !mi.TextRowCountsSet)
                                {
                                    maintextrows = CountTextSplitRows(maintextsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out mainrowwidths);
                                    mi.MainTextRows = maintextrows;
                                    mi.MainTextRowWidths = mainrowwidths;

                                    textPaint.TextSize = suffixfontsize;
                                    suffixtextrows = CountTextSplitRows(suffixtextsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out suffixrowwidths);
                                    mi.SuffixTextRows = suffixtextrows;
                                    mi.SuffixTextRowWidths = suffixrowwidths;

                                    suffix2textrows = CountTextSplitRows(suffix2textsplit, maintext_x_start, canvaswidth, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, out suffix2rowwidths);
                                    mi.Suffix2TextRows = suffix2textrows;
                                    mi.Suffix2TextRowWidths = suffix2rowwidths;

                                    mi.TextRowCountsSet = true;
                                }
                                else
                                {
                                    maintextrows = mi.MainTextRows;
                                    suffixtextrows = mi.SuffixTextRows;
                                    suffix2textrows = mi.Suffix2TextRows;
                                    mainrowwidths = mi.MainTextRowWidths;
                                    suffixrowwidths = mi.SuffixTextRowWidths;
                                    suffix2rowwidths = mi.Suffix2TextRowWidths;
                                }
                                textPaint.TextSize = mainfontsize;

                                fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                                float generallinepadding = Math.Max(0.0f, (minrowheight - (textPaint.FontSpacing) * ((float)maintextrows + suffixtextrows * (mi.IsSuffixTextVisible ? relsuffixsize : 0.0f) + (mi.IsSuffix2TextVisible ? relsuffixsize : 0.0f))) / 2);

                                bool isselected = selectionHow == SelectionMode.Multiple ? mi.Selected :
                                    selectionHow == SelectionMode.Single ? idx == selectionIndex : false;

                                float totalRowHeight = topPadding + bottomPadding + ((float)maintextrows + suffixtextrows * (mi.IsSuffixTextVisible ? relsuffixsize : 0.0f) + (mi.IsSuffix2TextVisible ? relsuffixsize : 0.0f)) * (textPaint.FontSpacing) + 2 * generallinepadding;
                                float totalRowWidth = canvaswidth - leftmenupadding - rightmenupadding - (isEquipmentSideShown && isLandscape ? innerleftpadding * 2 : 0);
                                float totalRowExtraSpacing = IsMiButton ? 12.0f * scale * customScale : 0f;

                                drawbright = localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Left + totalRowWidth;
                                drawbbottom = localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Top + totalRowHeight;

                                if (y + totalRowHeight <= 0 || y >= canvasheight)
                                {
                                    /* Just add the total row height */
                                    y += totalRowHeight;
                                    //mi.DrawBounds.Right = mi.DrawBounds.Left + totalRowWidth;
                                    //mi.DrawBounds.Bottom = mi.DrawBounds.Top + totalRowHeight;
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Right = drawbright;
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Bottom = drawbbottom;
                                    y += totalRowExtraSpacing;
                                }
                                else
                                {
                                    if (firstDrawn)
                                    {
                                        localMenuDrawBounds.FirstDrawnMenuItemIdx = idx;
                                        firstDrawn = false;
                                    }

                                    /* Selection rectangle */
                                    bool isSelectable = selectionHow != SelectionMode.None && mi.IsTapSelectable;
                                    bool iconsFitRight = x + totalRowWidth + minrowheight < canvaswidth - scaledmenumarginx;
                                    SKRect selectionrect = new SKRect(x, y, x + totalRowWidth + ((isInventory || showStashToggles) && iconsFitRight ? minrowheight : 0), y + totalRowHeight);
                                    bool isFocused = gamepadFocusVisible && idx == gamepadFocusIndex && !isEquipmentSideShown;
#if WINDOWS || GNH_AVALONIA
                                    bool isHover = false;
                                    if (!gamepadFocusVisible)
                                    {
                                        lock (_menuHoverLock)
                                        {
                                            isHover = _menuIsHovering && selectionrect.Contains(_menuHoverPoint);
                                        }
                                    }
#else
                                    bool isHover = IsMiButton; /* On mobile, all buttons are normal / hover color automatically */
#endif
                                    float focusScale = scale * customScale;
                                    float focusRadius = 6f * focusScale;
                                    SKRect focusRect = selectionrect;
                                    focusRect.Inflate(-focusScale, -focusScale);
                                    if (IsMiButton)
                                    {
                                        /* A focused button gets the hover look, brightened, with a glow behind it */
                                        isHover |= isFocused;
                                        SKImage buttonImage = isselected || mi.Highlighted ? GHApp.ButtonSelectedBitmap : isHover ? GHApp.ButtonNormalBitmap : GHApp.ButtonDisabledBitmap;
                                        if (isFocused)
                                            GHGamepadFocusGlow.DrawImageGlow(canvas, buttonImage, selectionrect, focusScale);
                                        SKPaint buttonPaint = isFocused && buttonImage != GHApp.ButtonSelectedBitmap ? _menuGamepadFocusImagePaint : null;
                                        canvas.DrawImage(buttonImage, selectionrect
#if GNH_MAUI
                                        , SKSamplingOptions.Default
#endif
                                        , buttonPaint);
                                    }
                                    else // if (!isEquipmentSideShown)
                                    {
                                        if (isselected)
                                        {
                                            textPaint.Color = isFocused ? _menuGamepadFocusOverSelectedColor : isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                        else if (mi.Highlighted)
                                        {
                                            textPaint.Color = isHover ? _menuHighlightHoverOverAutoClickedColor : _menuHighlightAutoClickedColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                        else if (isFocused)
                                        {
                                            using (SKShader focusShader = SKShader.CreateLinearGradient(new SKPoint(focusRect.Left, focusRect.Top), new SKPoint(focusRect.Right, focusRect.Top),
                                                new SKColor[] { _menuGamepadFocusFillStartColor, _menuGamepadFocusFillEndColor }, null, SKShaderTileMode.Clamp))
                                            {
                                                _menuGamepadFocusFillPaint.Shader = focusShader;
                                                canvas.DrawRoundRect(focusRect, focusRadius, focusRadius, _menuGamepadFocusFillPaint);
                                                _menuGamepadFocusFillPaint.Shader = null;
                                            }
                                        }
                                        else if (isHover && isSelectable)
                                        {
                                            textPaint.Color = mi.IsAutoClickOk || MenuCanvas.ClickOKOnSelection ? _menuHighlightHoverOverAutoClickableColor : _menuHighlightHoverOverSelectableColor;
                                            textPaint.Style = SKPaintStyle.Fill;
                                            canvas.DrawRect(selectionrect, textPaint.Paint);
                                        }
                                    }
                                    //else if (isHover)
                                    //{
                                    //    textPaint.Color = _menuHighlightHoverOverAutoClickableColor; //(isDarkMode ? (isHover ? _menuHighlightHoverOverSelectedDarkColor : _menuHighlightSelectedDarkColor) : (isHover ? _menuHighlightHoverOverSelectedColor : _menuHighlightSelectedColor));
                                    //    textPaint.Style = SKPaintStyle.Fill;
                                    //    canvas.DrawRect(selectionrect, textPaint.Paint);
                                    //}

                                    if (isFocused && !IsMiButton)
                                    {
                                        /* The glow around the row marks the focus over any selection or highlight fill */
                                        GHGamepadFocusGlow.DrawRowGlow(canvas, focusRect, focusRadius, focusScale,
                                            revertBW ? _menuGamepadFocusGlowLightColor : _menuGamepadFocusGlowDarkColor,
                                            _menuGamepadFocusGlowPaint);
                                    }

                                    float singlelinepadding = Math.Max(0.0f, ((float)(maintextrows - 1) * (textPaint.FontSpacing)) / 2);
                                    y += topPadding;
                                    y += generallinepadding;
                                    y += fontspacingpadding;
                                    y -= textPaint.FontMetrics.Ascent;
                                    x += leftinnerpadding;

                                    if (has_identifiers && !MenuCanvas.HideMenuLetters)
                                    {
                                        if (!mi.IsTapSelectable && mi.SpecialMark != '\0')
                                            str = mi.FormattedSpecialMark;
                                        else
                                            str = mi.FormattedAccelerator;
                                        textPaint.Color = isHighlightedKeys ? (revertBW ? _keyIdentifierTextColorReverted : _keyIdentifierTextColor) : SKColors.Gray;
                                        float identifier_y =
                                            mi.IsSuffixTextVisible || mi.IsSuffix2TextVisible ? (selectionrect.Top + selectionrect.Bottom) / 2 - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent
                                            : y + singlelinepadding;
                                        if (!(y + singlelinepadding + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + singlelinepadding + textPaint.FontMetrics.Ascent >= canvasheight))
                                            textPaint.DrawTextOnCanvas(canvas, str, x, identifier_y);
                                        x += accel_fixed_width;
                                    }

                                    if (has_pictures)
                                    {
                                        x += picturepadding;

                                        /* Icon */
                                        float glyph_start_y = drawbtop + Math.Max(0, (totalRowHeight - minrowheight) / 2);
                                        if (mi.IsGlyphVisible && !(glyph_start_y + minrowheight <= 0 || glyph_start_y >= canvasheight))
                                        {
                                            canvas.Save();
                                            try
                                            {
                                                mi.GlyphImageSource.AutoSize = true;
                                                mi.GlyphImageSource.DoAutoSize();
                                                if (mi.GlyphImageSource.Height > 0)
                                                {
                                                    float glyphxcenterpadding = (picturewidth - minrowheight * mi.GlyphImageSource.Width / mi.GlyphImageSource.Height) / 2;
                                                    canvas.Translate(x + glyphxcenterpadding, glyph_start_y);
                                                    canvas.Scale(minrowheight / Math.Max(1, mi.GlyphImageSource.Height));
                                                    mi.GlyphImageSource.DrawOnCanvas(canvas, usingGL, false, isHighFilterQuality, fixRects, fixFiltering);
                                                }
                                            }
                                            finally
                                            {
                                                canvas.Restore();
                                            }
                                        }
                                        x += picturewidth + picturepadding;
                                    }
                                    else if (!MenuCanvas.HideMenuLetters)
                                    {
                                        x += accel_fixed_width; // textPaint.FontMetrics.AverageCharacterWidth;
                                    }

                                    /* Worn icon */
                                    bool hasWornIcon = mi.IsObjWorn;
                                    if (hasWornIcon && areEquipmentIconsShown && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        long wornBits = mi.ObjWornBits;
                                        bool isShield = mi.IsObjShield;
                                        int slotPicIndex = GetInventorySlotPictureIndex(wornBits, isShield);
                                        if (slotPicIndex >= 0)
                                        {
                                            float wornmargin = minrowheight * 0.025f + minrowheight / 10;
                                            SKRect wornRect = new SKRect(selectionrect.Right - minrowheight - wornmargin, selectionrect.Top + (selectionrect.Height - minrowheight) / 2, selectionrect.Right - wornmargin, selectionrect.Bottom - (selectionrect.Height - minrowheight) / 2);
                                            SKImage bitmap = GHApp.InventoryIconBitmaps[slotPicIndex];
                                            textPaint.Paint.ColorFilter = isDarkMode ? UIUtils.InventoryDarkWornColorFilter : UIUtils.InventoryLightWornColorFilter;
                                            canvas.DrawImage(bitmap, wornRect
#if GNH_MAUI
                                            , SKSamplingOptions.Default
#endif
                                            , textPaint.Paint);
                                            textPaint.Paint.ColorFilter = null;
                                        }
                                    }

                                    /* Main text */
                                    SKColor maincolor = UIUtils.NHColor2SKColorCore(mi.NHColor, mi.NHAttribute, revertBW && !IsMiButton, IsMiButton && isselected);
                                    textPaint.Color = !IsMiButton || isHover ? maincolor : UIUtils.NonHoveringSKColorAdjustment(maincolor);

                                    //int split_idx_on_row = -1;
                                    bool firstprintonrow = true;
                                    float start_x = x;
                                    float indent_start_x = start_x;
                                    string trimmed_maintext = mi.TrimmedMainText;
                                    //string indentstr = GHUtils.GetIndentationString(trimmed_maintext, mi.NHAttribute);
                                    //if (indentstr != "")
                                    //{
                                    //    indent_start_x += textPaint.MeasureText(indentstr);
                                    //}
                                    ReadOnlySpan<char> indentSpan;
                                    GHUtils.GetIndentationSpan(trimmed_maintext, mi.NHAttribute, out indentSpan);
                                    if (!indentSpan.IsEmpty)
                                        indent_start_x += textPaint.MeasureText(indentSpan);

                                    string altFontFamily;
                                    if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                        textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                    DrawTextSplit(canvas, maintextsplit, mainattrssplit, maincolorssplit, mainrowwidths, ref x, ref y, ref firstprintonrow, indent_start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                    textPaint.Typeface = mainFont;
                                    /* Rewind and next line */
                                    x = start_x;
                                    y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                    firstprintonrow = true;

                                    /* Suffix text */
                                    if (mi.IsSuffixTextVisible)
                                    {
                                        SKColor suffixcolor = mi.UseColorForSuffixes ? maincolor : revertBW && !IsMiButton ? _suffixTextColorReverted : _suffixTextColor;
                                        textPaint.Color = !IsMiButton || isHover ? suffixcolor : UIUtils.NonHoveringSKColorAdjustment(suffixcolor);
                                        textPaint.TextSize = suffixfontsize;
                                        y += fontspacingpadding;
                                        y -= textPaint.FontMetrics.Ascent;
                                        if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                            textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                        DrawTextSplit(canvas, suffixtextsplit, suffixattrssplit, suffixcolorssplit, suffixrowwidths, ref x, ref y, ref firstprintonrow, start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                        textPaint.Typeface = mainFont;
                                        /* Rewind and next line */
                                        x = start_x;
                                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                        firstprintonrow = true;
                                    }

                                    /* Suffix 2 text */
                                    if (mi.IsSuffix2TextVisible)
                                    {
                                        SKColor suffix2color = mi.UseColorForSuffixes ? maincolor : revertBW && !IsMiButton ? _suffixTextColorReverted : _suffixTextColor;
                                        textPaint.Color = !IsMiButton || isHover ? suffix2color : UIUtils.NonHoveringSKColorAdjustment(suffix2color);
                                        textPaint.TextSize = suffixfontsize;
                                        fontspacingpadding = (textPaint.FontSpacing - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2;
                                        y += fontspacingpadding;
                                        y -= textPaint.FontMetrics.Ascent;
                                        if (UIUtils.MaybeSmallFontFamily(mainFontFamily, textPaint.TextSize, out altFontFamily))
                                            textPaint.Typeface = GHApp.GetTypefaceByName(altFontFamily);
                                        DrawTextSplit(canvas, suffix2textsplit, suffix2attrssplit, suffix2colorssplit, suffix2rowwidths, ref x, ref y, ref firstprintonrow, start_x, canvaswidth, canvasheight, rowrightpadding, paddingAdjustment, textPaint, mi.UseSpecialSymbols, MenuCanvas.UseTextOutline || IsMiButton, revertBW && !IsMiButton, IsMiButton, totalRowWidth, curmenuoffset, glyphystart, glyphyend, glyphpadding);
                                        textPaint.Typeface = mainFont;
                                        /* Rewind and next line */
                                        x = start_x;
                                        y += textPaint.FontMetrics.Descent + fontspacingpadding;
                                        firstprintonrow = true;
                                    }

                                    y += generallinepadding;

                                    y += bottomPadding;
                                    drawbright = canvaswidth - (rightmenupadding + paddingAdjustment);
                                    drawbbottom = y;
                                    //mi.DrawBounds.Bottom = y;
                                    //mi.DrawBounds.Right = canvaswidth - (rightmenupadding + paddingAdjustment); //This should cover the worn icon, too
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Right = drawbright; //This should cover the worn icon, too
                                    localMenuDrawBounds.DrawBoundList[idx].DrawBounds.Bottom = drawbbottom;
                                    localMenuDrawBounds.LastDrawnMenuItemIdx = idx;
                                    //if (isEquipmentSideShown)
                                    //{
                                    //    //SelectedEquipmentDrawBounds = mi.DrawBounds;
                                    //    localMenuDrawBounds[localMenuDrawBounds.Length - 1].DrawBounds = localMenuDrawBounds[idx].DrawBounds;
                                    //}

                                    /* Stash icon, in the worn icon's rectangle and over it if both are shown */
                                    localMenuDrawBounds.DrawBoundList[idx].StashDrawBounds = new SKRect();
                                    if (rowShowsStashIcon && GHApp._inventoryBitmap != null && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float iconmargin = minrowheight * 0.025f + minrowheight / 10;
                                        SKRect iconrect = new SKRect(selectionrect.Right - minrowheight - iconmargin, selectionrect.Top + (selectionrect.Height - minrowheight) / 2,
                                            selectionrect.Right - iconmargin, selectionrect.Bottom - (selectionrect.Height - minrowheight) / 2);
                                        bool stashlit = mi.Selected && mi.IsStashMarked;
                                        _menuStashIconPaint.ColorFilter = stashlit ? null : UIUtils.GrayedColorFilter;
                                        _menuStashIconPaint.Color = stashlit ? SKColors.White : SKColors.White.WithAlpha(140);
                                        canvas.DrawImage(GHApp._inventoryBitmap, iconrect,
#if GNH_MAUI
                                            new SKSamplingOptions(SKFilterMode.Linear),
#endif
                                            _menuStashIconPaint);
                                        localMenuDrawBounds.DrawBoundList[idx].StashDrawBounds = iconrect;
                                    }

                                    /* Count circle */
                                    if (mi.Count > 0 && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2); // mi.DrawBounds.Height * 0.90f
                                        float circlex = drawbright - circleradius - minrowheight / 10 - stashSlotWidth;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = SKColors.Red;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        //textPaint.TextAlign = SKTextAlign.Center;
                                        textPaint.Color = SKColors.White;
                                        str = mi.Count.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Num items circle */
                                    else if (mi.UseNumItems && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, (drawbbottom - drawbtop) * 0.90f / 2);
                                        float circlex = drawbright - circleradius - 5;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = revertBW ? _numItemsBackgroundColor : _numItemsBackgroundColorDarkMode;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Style = SKPaintStyle.Fill;
                                        //textPaint.TextAlign = SKTextAlign.Center;
                                        textPaint.Color = revertBW ? SKColors.Black : SKColors.White;
                                        str = mi.NumItems.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Container item count circle */
                                    else if (mi.IsContentsKnown && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2);
                                        float circlex = drawbright - circleradius - minrowheight / 10 - stashSlotWidth;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = isDarkMode ? UIUtils.InventoryDarkWornColor : _numItemsBackgroundColor;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Color = isDarkMode ? SKColors.White : SKColors.Black;
                                        str = mi.ContentsNumItems.ToString();
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }
                                    /* Hotbar slot circle */
                                    else if (showHotbarSlots && mi.HotbarSlot > 0 && !(drawbbottom <= 0 || drawbtop >= canvasheight))
                                    {
                                        float circleradius = Math.Max(0.01f, minrowheight * 0.90f / 2);
                                        float circlex = drawbright - circleradius - minrowheight / 10;
                                        float circley = (drawbtop + drawbbottom) / 2;
                                        textPaint.Color = _hotbarSlotBackgroundColor;
                                        textPaint.Style = SKPaintStyle.Fill;
                                        canvas.DrawCircle(circlex, circley, circleradius, textPaint.Paint);
                                        textPaint.Color = revertBW ? SKColors.Black : SKColors.White;
                                        str = GHSpellHotbar.GetSlotCode(mi.HotbarSlot);
                                        float maxsize = 1.0f * 2.0f * circleradius / (float)Math.Sqrt(2);
                                        textPaint.TextSize = 0.7f * (float)mi.FontSize * scale * customScale;
                                        textPaint.MeasureText(str, ref textBounds);
                                        float scalex = textBounds.Width / maxsize;
                                        float scaley = textBounds.Height / maxsize;
                                        float totscale = Math.Max(scalex, scaley);
                                        textPaint.TextSize = textPaint.TextSize / Math.Max(1.0f, totscale);
                                        textPaint.DrawTextOnCanvas(canvas, str, circlex, circley - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) / 2 - textPaint.FontMetrics.Ascent, SKTextAlign.Center);
                                    }

                                    /* Space between buttons / rows */
                                    y += totalRowExtraSpacing;
                                }
                            }
                            if (IsLandscape ? canvaswidth > canvasheight : canvaswidth <= canvasheight)
                                RefreshMenuRowCounts = false;
                        }
                        float menuInset = isEquipmentSideShown ? 0f : MenuGamepadBottomReserveDips * scale;
                        TotalMenuHeight = y - curmenuoffset + menuInset;
                        MenuGamepadBottomInsetPx = menuInset;
                        if (isEquipmentSideShown)
                            TotalEquipmentMenuHeight = y - curmenuoffset;
                    }
                }

                if (screenLogging)
                {
                    if (Interlocked.CompareExchange(ref _publishMenuDashboardStats, 0, 1) != 0)
                    {
                        GHDebugDashboard.PublishMenuStats(
                            menuItems?.Count ?? 0, TotalMenuHeight,
                            _menuTextPaint, _menuDashboardTextPaint);
                    }

                    bool menuPanelCollapsed = MenuDashboardCollapsed;
                    _menuDebugDashboard.SetCollapsed(menuPanelCollapsed, MenuDashboardLogCollapsed);
                    _menuDebugDashboard.TryRefresh(!menuPanelCollapsed,
                        _localMenuScreenDebugLogs, GHConstants.MenuDashboardLogLines);
                    _menuDebugDashboard.Draw(canvas, _menuDashboardTextPaint,
                        5f, 5f, canvaswidth - 5f, canvasheight - 5f, scale * screenScale);

                    menuDashboardPanelToggleRect = _menuDebugDashboard.PanelToggleRect;
                    menuDashboardLogToggleRect = _menuDebugDashboard.LogToggleRect;
                }
            }
            canvas.Flush();

            lockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _uiMenuDashboardPanelToggleRect = menuDashboardPanelToggleRect;
                    _uiMenuDashboardLogToggleRect = menuDashboardLogToggleRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_uiRectLock);
            }

            lockTaken = false;
            try
            {
                Monitor.TryEnter(_menuUIDrawBoundsLock, ref lockTaken);
                if (lockTaken)
                {
                    var localUIDrawBounds = MenuUIDrawBounds;
                    if (localUIDrawBounds != null && localUIDrawBounds.DrawBoundList != null && localUIDrawBounds.DrawBoundList.Length == localMenuDrawBounds.DrawBoundList.Length)
                    {
                        localMenuDrawBounds.CopyTo(localUIDrawBounds, 0);
                    }
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_menuUIDrawBoundsLock);
            }
            lockTaken = false;
        }
        /* Light-mode background of the num-items and container item count circles; over light parchment it looks like SaddleBrown at alpha 40 */
        private readonly SKColor _numItemsBackgroundColor = new SKColor(198, 160, 114, 128); // new SKColor(183, 136, 89, 80), new SKColor(204, 169, 123, 160)
        private readonly SKColor _numItemsBackgroundColorDarkMode = new SKColor(2, 2, 2);
        private readonly SKColor _hotbarSlotBackgroundColor = new SKColor(0xD4, 0xA0, 0x17, 0x80); /* the Spells radial's gold, half transparent */
        /* Hotbar slot circles show only when the menu is opened from the controller, decided as each menu is shown so
           that the rows' cached text wrap matches */
        private int _menuShowsHotbarSlots = 0;
        private bool MenuShowsHotbarSlots { get { return Interlocked.CompareExchange(ref _menuShowsHotbarSlots, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuShowsHotbarSlots, value ? 1 : 0); } }
        /* The menu shows per-row stash icons and the Stash all corner (GHMenuStartFlags.StashToggles) */
        private int _menuShowsStashToggles = 0;
        private bool MenuShowsStashToggles { get { return Interlocked.CompareExchange(ref _menuShowsStashToggles, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuShowsStashToggles, value ? 1 : 0); } }
        /* The stash mark a row takes when its selection changes other than by its icon or Stash all (GHMenuStartFlags.StashByDefault) */
        private int _menuStashMarkDefault = 0;
        private bool MenuStashMarkDefault { get { return Interlocked.CompareExchange(ref _menuStashMarkDefault, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuStashMarkDefault, value ? 1 : 0); } }
        /* Used only from the menu canvas paint */
        private readonly SKPaint _menuStashIconPaint = new SKPaint();

        private int CountTextSplitRows(string[] textsplit, float x_start, float canvaswidth, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, out List<float> rowWidths)
        {
            if (textsplit == null)
            {
                rowWidths = new List<float>(1);
                return 0;
            }

            rowWidths = new List<float>();
            int rows = 1;
            float calc_x_start = x_start;
            int rowidx = -1;
            float spacelength = textPaint.MeasureText(" ");
            float curendpos = calc_x_start;

            for (int s_idx = 0, s_cnt = textsplit.Length; s_idx < s_cnt; s_idx++)
            {
                string s = textsplit[s_idx];
                bool nowrap = false;
                if (string.IsNullOrWhiteSpace(s))
                    nowrap = true;
                rowidx++;
                SKImage symbolbitmap = null;
                float printlength = 0;
                float marginlength = 0;
                SKRect source_rect = new SKRect();
                if (usespecialsymbols && (symbolbitmap = GetGameSpecialSymbol(s.AsSpan(), out source_rect)) != null)
                {
                    float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                    float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                    float bmpmargin = bmpheight / 8;
                    printlength = bmpwidth;
                    marginlength = bmpmargin;
                }
                else
                {
                    printlength = textPaint.MeasureText(s);
                    marginlength = spacelength;
                }
                float endposition = calc_x_start + printlength;
                bool pastend = endposition > canvaswidth - rightmenupadding + paddingAdjustment;
                if (pastend && rowidx > 0 & !nowrap)
                {
                    rowWidths.Add(curendpos - x_start);
                    rows++;
                    curendpos = x_start + printlength;
                    rowidx = 0;
                }
                else
                {
                    curendpos = endposition;
                }
                calc_x_start = curendpos + marginlength;
            }
            rowWidths.Add(curendpos - x_start);
            return rows;
        }



        //public SKImage GetGameSpecialSymbol(string str, out SKRect source_rect)
        //{
        //    return GetGameSpecialSymbolFromSpan(str != null ? str.AsSpan() : ReadOnlySpan<char>.Empty, out source_rect);
        //}

        public SKImage GetGameSpecialSymbol(ReadOnlySpan<char> str, out SKRect source_rect)
        {
            source_rect = new SKRect();
            str = str.Trim();
            if (str.IsEmpty || str[0] != '&' || str[str.Length - 1] != ';')
                return null;
            else if (str.StartsWith("&status-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 8)
            {
                int status_mark = 0;
                GHSubstring substr = new GHSubstring(str, 8).Substring(0, str.Length - 8 - 1);
                if (int.TryParse(substr.Value, out status_mark)
                    && status_mark >= 0 && status_mark < (int)game_ui_status_mark_types.MAX_STATUS_MARKS)
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    int mglyph = (int)game_ui_tile_types.STATUS_MARKS + status_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                    int mtile = GHApp.Glyph2Tile[mglyph];
                    int sheet_idx = GHApp.TileSheetIdx(mtile);
                    //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                    //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                    int tile_x, tile_y;
                    GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                    int within_tile_x = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                    int within_tile_y = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                    int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                    int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                    source_rect.Left = c_x;
                    source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                    source_rect.Top = c_y;
                    source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                    return TileMap[sheet_idx];
                }
                return null;
            }
            else if (str.StartsWith("&cond-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 6)
            {
                int condition_mark = 0;
                GHSubstring substr = new GHSubstring(str, 6).Substring(0, str.Length - 6 - 1);
                if (int.TryParse(substr.Value, out condition_mark)
                    && condition_mark >= 0 && condition_mark < (int)bl_conditions.NUM_BL_CONDITIONS)
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    int mglyph = (int)game_ui_tile_types.CONDITION_MARKS + condition_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                    int mtile = GHApp.Glyph2Tile[mglyph];
                    int sheet_idx = GHApp.TileSheetIdx(mtile);
                    //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                    //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                    int tile_x, tile_y;
                    GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                    int within_tile_x = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                    int within_tile_y = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                    int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                    int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                    source_rect.Left = c_x;
                    source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                    source_rect.Top = c_y;
                    source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                    return TileMap[sheet_idx];
                }
                return null;
            }
            else if (str.StartsWith("&buff-"
#if !GNH_MAUI
                    .AsSpan()
#endif
                    ) && str.Length > 6)
            {
                int propidx = 0;
                GHSubstring substr = new GHSubstring(str, 6).Substring(0, str.Length - 6 - 1);
                if (int.TryParse(substr.Value, out propidx))
                {
                    if (propidx >= 1 && propidx <= GHConstants.LAST_PROP)
                    {
                        int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                        int mglyph = (propidx - 1) / GHConstants.BUFFS_PER_TILE + GHApp.BuffTileOff;
                        int mtile = GHApp.Glyph2Tile[mglyph];
                        int sheet_idx = GHApp.TileSheetIdx(mtile);
                        //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                        //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                        int tile_x, tile_y;
                        GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                        int buff_mark = (propidx - 1) % GHConstants.BUFFS_PER_TILE;
                        int within_tile_x = buff_mark % tiles_per_row;
                        int within_tile_y = buff_mark / tiles_per_row;
                        int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                        int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                        source_rect.Left = c_x;
                        source_rect.Right = c_x + GHConstants.StatusMarkWidth;
                        source_rect.Top = c_y;
                        source_rect.Bottom = c_y + GHConstants.StatusMarkHeight;

                        return TileMap[sheet_idx];
                    }
                }
                return null;
            }
            else
            {
                SKImage bitmap = GHApp.GetSpecialSymbol(str, out source_rect);
                return bitmap;
            }
        }

        private void DrawTextSpan(SKCanvas canvas, ReadOnlySpan<char> textSpan, ReadOnlySpan<byte> attrs, ReadOnlySpan<byte> colors, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding, bool addSpace, float spaceLength)
        {
            if (textSpan.IsEmpty)
                return;

#if !GNH_MAUI
            SKColor oldColor = textPaint.Paint.Color;
            SKFilterQuality oldFilterQuality = textPaint.Paint.FilterQuality;
#endif
            int rowidx = 0;
            SKColor orig_color = textPaint.Color;
            GHSubstring printedsubline = new GHSubstring("");

            bool nowrap = false;
            if (textSpan.Length == 0 || textSpan[0] == ' ')
                nowrap = true;

            float centering_padding = 0.0f;
            if (centertext && rowwidths != null && rowidx < rowwidths.Count)
            {
                centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
            }

            if (isfirstprintonrow)
                x += centering_padding;

            float endposition = x;
            float usedglyphpadding = 0.0f;
            if (y - curmenuoffset + textPaint.FontMetrics.Ascent <= glyphyend
                && y - curmenuoffset + textPaint.FontMetrics.Descent >= glyphystart)
                usedglyphpadding = glyphpadding;

            SKImage symbolbitmap = null;
            SKRect source_rect = new SKRect();
            if (usespecialsymbols && (symbolbitmap = GetGameSpecialSymbol(textSpan, out source_rect)) != null)
            {
                textPaint.Color = orig_color;
                float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
                float bmpwidth = bmpheight * source_rect.Width / Math.Max(1f, source_rect.Height);
                float bmpmargin = bmpheight / 8;
                endposition = x + bmpwidth + bmpmargin;
                bool pastend = x + bmpwidth > canvaswidth - usedglyphpadding - rightmenupadding + paddingAdjustment;
                if (pastend && !isfirstprintonrow && !nowrap)
                {
                    x = indent_start_x;
                    y += textPaint.FontSpacing;
                    isfirstprintonrow = true;
                    endposition = x + bmpwidth + bmpmargin;
                }
                if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
                {
                    float bmpx = x;
                    float bmpy = y + textPaint.FontMetrics.Ascent;
                    SKRect bmptargetrect = new SKRect(bmpx, bmpy, bmpx + bmpwidth, bmpy + bmpheight);
#if !GNH_MAUI
                    textPaint.Paint.Color = SKColors.White;
                    textPaint.Paint.FilterQuality = SKFilterQuality.High;
#endif
                    canvas.DrawImage(symbolbitmap, source_rect, bmptargetrect,
#if GNH_MAUI
                            new SKSamplingOptions(SKFilterMode.Linear));
#else
                        textPaint.Paint);
                    textPaint.Paint.FilterQuality = oldFilterQuality;
                    textPaint.Paint.Color = oldColor;
#endif
                }
                isfirstprintonrow = false;
            }
            else
            {
                int char_idx = 0;
                bool do_once_empty_string = textSpan.Length == 0;
                while (char_idx < textSpan.Length || do_once_empty_string)
                {
                    do_once_empty_string = false;
                    int charidx_len = 0;
                    int new_nhcolor = !colors.IsEmpty && colors.Length > 0 && char_idx < colors.Length ? colors[char_idx] : (int)NhColor.NO_COLOR;
                    int new_nhattr = !attrs.IsEmpty && attrs.Length > 0 && char_idx < attrs.Length ? attrs[char_idx] : 0;
                    int char_idx2 = char_idx;
                    int new_nhcolor2 = new_nhcolor;
                    int new_nhattr2 = new_nhattr;

                    while (char_idx2 < textSpan.Length && new_nhcolor == new_nhcolor2 && new_nhattr == new_nhattr2)
                    {
                        char_idx2++;
                        new_nhcolor2 = !colors.IsEmpty && colors.Length > 0 && char_idx2 < colors.Length ? colors[char_idx2] : (int)NhColor.NO_COLOR;
                        new_nhattr2 = !attrs.IsEmpty && attrs.Length > 0 && char_idx2 < attrs.Length ? attrs[char_idx2] : 0;
                        charidx_len = char_idx2 - char_idx;
                    }

                    SKColor new_skcolor = UIUtils.NHColor2SKColorCore(new_nhcolor, new_nhattr, revertblackandwhite, false);
                    printedsubline.SetValue(textSpan, char_idx, charidx_len);
                    if (new_nhcolor != (int)NhColor.NO_COLOR)
                        textPaint.Color = new_skcolor;

                    float printlength = textPaint.MeasureText(printedsubline.Value);
                    endposition = x + printlength;
                    bool pastend = x + printlength > canvaswidth - usedglyphpadding - rightmenupadding + paddingAdjustment;
                    if (pastend && !isfirstprintonrow && !nowrap)
                    {
                        rowidx++;
                        isfirstprintonrow = true;

                        x = indent_start_x;

                        if (centertext && rowwidths != null && rowidx < rowwidths.Count)
                            centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
                        x += centering_padding;

                        y += textPaint.FontSpacing;
                        endposition = x + printlength;
                    }

                    if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
                    {
                        if (usetextoutline)
                        {
                            SKColor oldcolor = textPaint.Color;
                            textPaint.Color = revertblackandwhite ? SKColors.White : SKColors.Black;
                            textPaint.StrokeWidth = textPaint.TextSize / 10;
                            textPaint.Style = SKPaintStyle.Stroke;
                            textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
                            textPaint.Color = oldcolor;
                            textPaint.Style = SKPaintStyle.Fill;
                            textPaint.StrokeWidth = 0;
                        }
                        textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
                    }

                    if (new_nhcolor != (int)NhColor.NO_COLOR)
                        textPaint.Color = orig_color;

                    isfirstprintonrow = false;
                    char_idx += charidx_len;
                    x += printlength;
                }

                if (addSpace)
                    endposition += spaceLength;
            }

            x = endposition;
        }

        private void DrawTextSplit(SKCanvas canvas, string[] textsplit, List<byte[]> attrs_list, List<byte[]> colors_list, List<float> rowwidths, ref float x, ref float y, ref bool isfirstprintonrow, float indent_start_x, float canvaswidth, float canvasheight, float rightmenupadding, float paddingAdjustment, GHSkiaFontPaint textPaint, bool usespecialsymbols, bool usetextoutline, bool revertblackandwhite, bool centertext, float totalrowwidth, float curmenuoffset, float glyphystart, float glyphyend, float glyphpadding)
        {
            if (textsplit == null)
                return;

//#if !GNH_MAUI
//            SKColor oldColor = textPaint.Paint.Color;
//            SKFilterQuality oldFilterQuality = textPaint.Paint.FilterQuality;
//#endif
            float spacelength = textPaint.MeasureText(" ");
            //int idx = 0;
            //int rowidx = 0;
            //SKColor orig_color = textPaint.Color;
            //GHSubstring printedsubline = new GHSubstring("");
            for (int idx = 0, cnt = textsplit.Length; idx < cnt; idx++)
            {
                string split_str = textsplit[idx];
                byte[] attrs = attrs_list != null && idx < attrs_list.Count ? attrs_list[idx] : null;
                byte[] colors = colors_list != null && idx < colors_list.Count ? colors_list[idx] : null;

                DrawTextSpan(canvas, split_str
#if !GNH_MAUI
                    .AsSpan()
#endif
                    , attrs, colors, rowwidths, ref x, ref y, ref isfirstprintonrow, indent_start_x, canvaswidth, canvasheight, rightmenupadding, paddingAdjustment, textPaint, usespecialsymbols, usetextoutline, revertblackandwhite, centertext, totalrowwidth, curmenuoffset, glyphystart, glyphyend, glyphpadding, idx < textsplit.Length - 1, spacelength);

//                bool nowrap = false;
//                if (string.IsNullOrWhiteSpace(split_str))
//                    nowrap = true;

//                float centering_padding = 0.0f;
//                if(centertext && rowwidths != null && rowidx < rowwidths.Count)
//                {
//                    centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
//                }

//                if(isfirstprintonrow)
//                    x += centering_padding;

//                float endposition = x;
//                float usedglyphpadding = 0.0f;
//                if (y - curmenuoffset + textPaint.FontMetrics.Ascent <= glyphyend
//                    && y - curmenuoffset + textPaint.FontMetrics.Descent >= glyphystart)
//                    usedglyphpadding = glyphpadding;

//                SKImage symbolbitmap = null;
//                SKRect source_rect = new SKRect();
//                if(usespecialsymbols && (symbolbitmap = GetGameSpecialSymbol(split_str, out source_rect)) != null)
//                {
//                    textPaint.Color = orig_color;
//                    float bmpheight = textPaint.FontMetrics.Descent / 2 - textPaint.FontMetrics.Ascent;
//                    float bmpwidth = bmpheight * (float)symbolbitmap.Width / (float)Math.Max(1, symbolbitmap.Height);
//                    float bmpmargin = bmpheight / 8;
//                    endposition = x + bmpwidth + bmpmargin;
//                    bool pastend = x + bmpwidth > canvaswidth - usedglyphpadding - rightmenupadding;
//                    if (pastend && !isfirstprintonrow && !nowrap)
//                    {
//                        x = indent_start_x;
//                        y += textPaint.FontSpacing;
//                        isfirstprintonrow = true;
//                        endposition = x + bmpwidth + bmpmargin;
//                    }
//                    if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
//                    {
//                        float bmpx = x;
//                        float bmpy = y + textPaint.FontMetrics.Ascent;
//                        SKRect bmptargetrect = new SKRect(bmpx, bmpy, bmpx + bmpwidth, bmpy + bmpheight);
//#if !GNH_MAUI
//                        textPaint.Paint.Color = SKColors.White;
//                        textPaint.Paint.FilterQuality = SKFilterQuality.High;
//#endif
//                        canvas.DrawImage(symbolbitmap, source_rect, bmptargetrect,
//#if GNH_MAUI
//                            new SKSamplingOptions(SKFilterMode.Linear));
//#else
//                            textPaint.Paint);
//                        textPaint.Paint.FilterQuality = oldFilterQuality;
//                        textPaint.Paint.Color = oldColor;
//#endif
//                    }
//                    isfirstprintonrow = false;
//                }
//                else
//                {
//                    int char_idx = 0;
//                    bool do_once_empty_string =  split_str.Length == 0;
//                    while (char_idx < split_str.Length || do_once_empty_string)
//                    {
//                        do_once_empty_string = false;
//                        int charidx_len = 0;
//                        int new_nhcolor = colors != null && colors.Length > 0 && char_idx < colors.Length ? colors[char_idx] : (int)NhColor.NO_COLOR;
//                        int new_nhattr = attrs != null && attrs.Length > 0 && char_idx < attrs.Length ? attrs[char_idx] : 0;
//                        int char_idx2 = char_idx;
//                        int new_nhcolor2 = new_nhcolor;
//                        int new_nhattr2 = new_nhattr;

//                        while (char_idx2 < split_str.Length && new_nhcolor == new_nhcolor2 && new_nhattr == new_nhattr2)
//                        {
//                            char_idx2++;
//                            new_nhcolor2 = colors != null && colors.Length > 0 && char_idx2 < colors.Length ? colors[char_idx2] : (int)NhColor.NO_COLOR;
//                            new_nhattr2 = attrs != null && attrs.Length > 0 && char_idx2 < attrs.Length ? attrs[char_idx2] : 0;
//                            charidx_len = char_idx2 - char_idx;
//                        }

//                        SKColor new_skcolor = UIUtils.NHColor2SKColorCore(new_nhcolor, new_nhattr, revertblackandwhite, false);
//                        printedsubline.SetValue(split_str, char_idx, charidx_len);
//                        if (new_nhcolor != (int)NhColor.NO_COLOR)
//                            textPaint.Color = new_skcolor;

//                        float printlength = textPaint.MeasureText(printedsubline.Value);
//                        endposition = x + printlength;
//                        bool pastend = x + printlength > canvaswidth - usedglyphpadding - rightmenupadding;
//                        if (pastend && !isfirstprintonrow && !nowrap)
//                        {
//                            rowidx++;
//                            isfirstprintonrow = true;

//                            x = indent_start_x;

//                            if (centertext && rowwidths != null && rowidx < rowwidths.Count)
//                                centering_padding = (totalrowwidth - rowwidths[rowidx]) / 2;
//                            x += centering_padding;

//                            y += textPaint.FontSpacing;
//                            endposition = x + printlength;
//                        }

//                        if (!(y + textPaint.FontSpacing + textPaint.FontMetrics.Ascent <= 0 || y + textPaint.FontMetrics.Ascent >= canvasheight))
//                        {
//                            if (usetextoutline)
//                            {
//                                SKColor oldcolor = textPaint.Color;
//                                textPaint.Color = revertblackandwhite ? SKColors.White : SKColors.Black;
//                                textPaint.StrokeWidth = textPaint.TextSize / 10;
//                                textPaint.Style = SKPaintStyle.Stroke;
//                                textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
//                                textPaint.Color = oldcolor;
//                                textPaint.Style = SKPaintStyle.Fill;
//                                textPaint.StrokeWidth = 0;
//                            }
//                            textPaint.DrawTextOnCanvas(canvas, printedsubline.Value, x, y);
//                        }

//                        if (new_nhcolor != (int)NhColor.NO_COLOR)
//                            textPaint.Color = orig_color;

//                        isfirstprintonrow = false;
//                        char_idx += charidx_len;
//                        x += printlength;
//                    }
//                    if (idx < textsplit.Length - 1)
//                        endposition += spacelength;
//                }

//                x = endposition;
                //idx++;
            }
        }

        private float _interlockedMenuScrollOffset = 0;
        private float InterlockedMenuScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedMenuScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMenuScrollOffset, value); } }
        private readonly object _menuScrollLock = new object();
        private float _menuScrollOffset = 0;
        private float _menuScrollSpeed = 0; /* pixels per second */
        private bool _menuScrollSpeedRecordOn = false;
        private DateTime _menuScrollSpeedStamp;
        List<TouchSpeedRecord> _menuScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _menuScrollSpeedOn = false;
        private DateTime _menuScrollSpeedReleaseStamp;

        private ConcurrentDictionary<long, TouchEntry> MenuTouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private object _savedMenuSender = null;
        private SKTouchEventArgs _savedMenuEventArgs = null;
        private DateTime _savedMenuTimeStamp;
        private bool _menuTouchMoved = false;
        private bool _menuPreviousReleaseClick = false;
        private int _menuPreviousReleaseClickIndex = -1;
        private DateTime _savedPreviousMenuReleaseTimeStamp;
        private void MenuCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            if (MenuDrawOnlyClear)
                return;
            if (MenuEquipmentSideShown)
            {
                try
                {
                    HandleEquipmentTouch(sender, e);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
                return;
            }
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}
            //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;
            float bottomScrollLimit = Math.Min(0, canvasheight - TotalMenuHeight);
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;

            bool rectLockTaken = false;
            try
            {
                Monitor.TryEnter(_uiRectLock, ref rectLockTaken);
                if (rectLockTaken)
                {
                    _uiLocalMenuDashboardPanelToggleRect = _uiMenuDashboardPanelToggleRect;
                    _uiLocalMenuDashboardLogToggleRect = _uiMenuDashboardLogToggleRect;
                }
            }
            finally
            {
                if (rectLockTaken)
                    Monitor.Exit(_uiRectLock);
            }

            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    break;
                case SKTouchAction.Pressed:
                    _savedMenuSender = null;
                    _savedMenuEventArgs = null;
                    _savedMenuTimeStamp = DateTime.Now;
                    _touchWithinMenuDashboardToggle = false;
                    _touchWithinMenuDashboardLogToggle = false;

                    /* The panel overlays the menu list, so its toggles are tested
                       before the highlight; an undrawn toggle has an empty rect */
                    if (_uiLocalMenuDashboardPanelToggleRect.Contains(e.Location))
                    {
                        _touchWithinMenuDashboardToggle = true;
                        e.Handled = true;
                        break;
                    }
                    if (_uiLocalMenuDashboardLogToggleRect.Contains(e.Location))
                    {
                        _touchWithinMenuDashboardLogToggle = true;
                        e.Handled = true;
                        break;
                    }

                    if (MenuTouchDictionary.ContainsKey(e.Id))
                        MenuTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                    else
                        MenuTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                    lock(_menuScrollLock)
                    {
                        _menuScrollSpeed = 0;
                        _menuScrollSpeedOn = false;
                        _menuScrollSpeedRecordOn = false;
                        _menuScrollSpeedRecords.Clear();
                    }

                    if (MenuTouchDictionary.Count > 1)
                    {
                        GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": Err, Count=" + MenuTouchDictionary.Count);
                        _menuTouchMoved = true;
                        _menuPreviousReleaseClick = false;
                        _menuPreviousReleaseClickIndex = -1;
                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                    }
                    else
                    {
                        _savedMenuSender = sender;
                        _savedMenuEventArgs = e;

                        GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": HighlightMenuItems");
                        HighlightMenuItems(e.Location, screenLogging);

                        if (MenuCanvas.AllowLongTap)
                        {
#if GNH_MAUI
                            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                            timer.Interval = TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold);
                            timer.IsRepeating = false;
                            timer.Tick += (s, e) => { DoLongMenuTap(); };
                            timer.Start();
#else
                            Device.StartTimer(TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold), () =>
                            {
                                DoLongMenuTap();
                                return false;
                            });
#endif
                        }
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    if (_touchWithinMenuDashboardToggle || _touchWithinMenuDashboardLogToggle)
                    {
                        e.Handled = true;
                        break;
                    }
                    {
                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            SKPoint anchor = entry.Location;

                            float diffX = e.Location.X - anchor.X;
                            float diffY = e.Location.Y - anchor.Y;
                            if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                break;
                            float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                            if (MenuTouchDictionary.Count == 1)
                            {
                                /* Just one finger => Scroll the menu */
                                if (diffX != 0 || diffY != 0)
                                {
                                    HighlightMenuItems(e.Location, screenLogging);

                                    DateTime now = DateTime.Now;
                                    /* Do not scroll within button press time threshold, unless large move */
                                    long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": ScrollMenu, diffX=" + diffX + ", diffY=" + diffY + ", dist=" + dist + ", msecs=" + millisecs_elapsed);
                                    if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        lock (_menuScrollLock)
                                        {
                                            float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                            float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                            float adj_factor = 1.0f;
                                            if (_menuScrollOffset > 0)
                                                adj_factor = _menuScrollOffset >= stretchLimit ? 0 : (1 - ((_menuScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                            else if (_menuScrollOffset < bottomScrollLimit)
                                                adj_factor = _menuScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_menuScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));
                                            
                                            float adj_diffY = diffY * adj_factor;
                                            _menuScrollOffset += adj_diffY;
                                            
                                            if (_menuScrollOffset > stretchLimit)
                                                _menuScrollOffset = stretchLimit;
                                            else if (_menuScrollOffset < bottomScrollLimit - stretchLimit)
                                                _menuScrollOffset = bottomScrollLimit - stretchLimit;
                                            else
                                            {
                                                /* Calculate duration since last touch move */
                                                float duration = 0;
                                                if (!_menuScrollSpeedRecordOn)
                                                {
                                                    duration = (float)millisecs_elapsed / 1000f;
                                                    _menuScrollSpeedRecordOn = true;
                                                }
                                                else
                                                {
                                                    duration = ((float)(now.Ticks - _menuScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                }
                                                _menuScrollSpeedStamp = now;

                                                /* Discard speed records to the opposite direction */
                                                if (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    int prevsgn = Math.Sign(_menuScrollSpeedRecords[0].Distance);
                                                    if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                        _menuScrollSpeedRecords.Clear();
                                                }

                                                /* Add a new speed record */
                                                _menuScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                /* Discard too old records */
                                                while (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    long lastrecord_ms = (now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                        _menuScrollSpeedRecords.RemoveAt(_menuScrollSpeedRecords.Count - 1);
                                                    else
                                                        break;
                                                }

                                                /* Sum up the distances and durations of current records to get an average */
                                                float totaldistance = 0;
                                                float totalsecs = 0;
                                                foreach (TouchSpeedRecord r in _menuScrollSpeedRecords)
                                                {
                                                    totaldistance += r.Distance;
                                                    totalsecs += r.Duration;
                                                }
                                                _menuScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                _menuScrollSpeedOn = false;
                                            }
                                            InterlockedMenuScrollOffset = _menuScrollOffset;
                                        }
                                        MenuTouchDictionary[e.Id].Location = e.Location;
                                        MenuTouchDictionary[e.Id].UpdateTime = DateTime.Now;
                                        if (dist > GHConstants.MoveDistanceThreshold)
                                        {  /* Cancel any press, if long move */
                                            GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": CancelPress" + ", dist=" + dist);
                                            _menuTouchMoved = true;
                                            _savedMenuTimeStamp = DateTime.Now;
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                    }
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Released:
                    {
                        if (_touchWithinMenuDashboardToggle || _touchWithinMenuDashboardLogToggle)
                        {
                            if (!_performanceSuiteMode)
                            {
                                if (_touchWithinMenuDashboardToggle)
                                {
                                    MenuDashboardCollapsed = !MenuDashboardCollapsed;
                                    Preferences.Set("MenuDashboardCollapsed", MenuDashboardCollapsed);
                                }
                                else
                                {
                                    MenuDashboardLogCollapsed = !MenuDashboardLogCollapsed;
                                    Preferences.Set("MenuDashboardLogCollapsed", MenuDashboardLogCollapsed);
                                }
                            }
                            _touchWithinMenuDashboardToggle = false;
                            _touchWithinMenuDashboardLogToggle = false;
                            e.Handled = true;
                            break;
                        }

                        _savedMenuSender = null;
                        _savedMenuEventArgs = null;
                        _savedMenuTimeStamp = DateTime.Now;

                        ClearHighlightMenuItems();

                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        { 
                            long nowTicks = _savedMenuTimeStamp.Ticks;
                            long elapsedms = (nowTicks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                            SelectionMode selectionHow = MenuCanvas.SelectionHow;
                            GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": CancelPress" + ", elapsedms=" + elapsedms + ", moved=" + _menuTouchMoved + ", how=" + selectionHow);
                            if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_menuTouchMoved && selectionHow != SelectionMode.None)
                            {
                                if (e.MouseButton == SKMouseButton.Right)
                                {
                                    if(MenuCanvas.AllowLongTap)
                                        MenuCanvas_LongTap(sender, e);
                                }
                                else
                                {
                                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch " + e?.ActionType.ToString() + ": MenuCanvas_NormalClickRelease");
                                    MenuClickResult clickRes = MenuCanvas_NormalClickRelease(sender, e, false);
                                    if (GHApp.OkOnDoubleClick && selectionHow == SelectionMode.Single && e.MouseButton == SKMouseButton.Left)
                                    {
                                        long timeSincePreviousReleaseInMs = (nowTicks - _savedPreviousMenuReleaseTimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (!clickRes.OkClicked && MenuOKButton.IsEnabled && _menuPreviousReleaseClick &&
                                            clickRes.MenuItemClickIndex >= 0 && clickRes.MenuItemClickIndex == _menuPreviousReleaseClickIndex &&
                                            clickRes.ItemIdentifier != 0 &&
                                            timeSincePreviousReleaseInMs <= GHConstants.DoubleClickTimeThreshold)
                                        {
                                            MenuCanvas.InvalidateSurface();
                                            PressMenuOKButton();
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                        else
                                        {
                                            _menuPreviousReleaseClick = true;
                                            _menuPreviousReleaseClickIndex = clickRes.MenuItemClickIndex;
                                            _savedPreviousMenuReleaseTimeStamp = _savedMenuTimeStamp;
                                        }
                                    }
                                }
                            }
                            if (MenuTouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                MenuTouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                MenuTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (MenuTouchDictionary.Count == 0)
                            {
                                lock(_menuScrollLock)
                                {
                                    long lastrecord_ms = 0;
                                    if(_menuScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (_menuScrollOffset > 0 || _menuScrollOffset < bottomScrollLimit)
                                    {
                                        if(lastrecord_ms > GHConstants.ScrollRecordThreshold
                                            || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                            _menuScrollSpeed = 0;

                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else if(lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    else if (Math.Abs(_menuScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                    {
                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    _menuScrollSpeedRecordOn = false;
                                    _menuScrollSpeedRecords.Clear();
                                }
                                _menuTouchMoved = false;
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Cancelled:
                    /* A cancel is reported for one pointer only; it ends the whole gesture */
                    ResetMenuCanvasTouchState();

                    ClearHighlightMenuItems();

                    lock (_menuScrollLock)
                    {
                        if (_menuScrollOffset > 0 || _menuScrollOffset < bottomScrollLimit)
                        {
                            long lastrecord_ms = 0;
                            if (_menuScrollSpeedRecords.Count > 0)
                            {
                                lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                            }

                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                _menuScrollSpeed = 0;

                            _menuScrollSpeedOn = true;
                            _menuScrollSpeedReleaseStamp = DateTime.Now;
                        }
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    ClearHighlightMenuItems();
                    break;
                case SKTouchAction.WheelChanged:
                    break;
                default:
                    break;
            }
        }


        private float _interlockedEquipmentMenuScrollOffset = 0;
        private float InterlockedEquipmentMenuScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedEquipmentMenuScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedEquipmentMenuScrollOffset, value); } }
        private float _menuEquipmentScrollOffset = 0;
        private SKRect _touchSwapButtonRect = new SKRect();

        private void HandleEquipmentTouch(object sender, SKTouchEventArgs e)
        {
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            if (canvasheight == 0f)
                canvasheight = 1f;

            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_swapButtonRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _touchSwapButtonRect = _swapButtonRect;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_swapButtonRectLock);
            }
            lockTaken = false;

            try
            {
                Monitor.TryEnter(_equipmentRectLock, ref lockTaken);
                if (lockTaken)
                {
                    _equipmentDrawBounds.CopyTo(_equipmentTouchDrawBounds, 0);
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(_equipmentRectLock);
            }
            lockTaken = false;

            float bottomScrollLimit = Math.Min(0, canvasheight - TotalEquipmentMenuHeight);
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            switch (e?.ActionType)
            {
                case SKTouchAction.Entered:
                    break;
                case SKTouchAction.Pressed:
                    _savedMenuSender = null;
                    _savedMenuEventArgs = null;
                    _savedMenuTimeStamp = DateTime.Now;

                    if (MenuTouchDictionary.ContainsKey(e.Id))
                        MenuTouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                    else
                        MenuTouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                    if (MenuTouchDictionary.Count > 1)
                    {
                        _menuTouchMoved = true;
                        _menuPreviousReleaseClick = false;
                        _menuPreviousReleaseClickIndex = -1;
                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                    }
                    else
                    {
                        _savedMenuSender = sender;
                        _savedMenuEventArgs = e;
                    }

                    e.Handled = true;
                    break;
                case SKTouchAction.Moved:
                    {
                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            SKPoint anchor = entry.Location;

                            float diffX = e.Location.X - anchor.X;
                            float diffY = e.Location.Y - anchor.Y;
                            if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                break;
                            float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                            if (MenuTouchDictionary.Count == 1)
                            {
                                /* Just one finger => Scroll the menu */
                                if (diffX != 0 || diffY != 0)
                                {
                                    DateTime now = DateTime.Now;
                                    /* Do not scroll within button press time threshold, unless large move */
                                    long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                    {
                                        lock (_menuScrollLock)
                                        {
                                            float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                            float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                            float adj_factor = 1.0f;
                                            if (_menuEquipmentScrollOffset > 0)
                                                adj_factor = _menuEquipmentScrollOffset >= stretchLimit ? 0 : (1 - ((_menuEquipmentScrollOffset + stretchConstant) / (stretchLimit + stretchConstant)));
                                            else if (_menuEquipmentScrollOffset < bottomScrollLimit)
                                                adj_factor = _menuEquipmentScrollOffset < bottomScrollLimit - stretchLimit ? 0 : (1 - ((bottomScrollLimit - (_menuEquipmentScrollOffset - stretchConstant)) / (stretchLimit + stretchConstant)));

                                            float adj_diffY = diffY * adj_factor;
                                            _menuEquipmentScrollOffset += adj_diffY;

                                            if (_menuEquipmentScrollOffset > stretchLimit)
                                                _menuEquipmentScrollOffset = stretchLimit;
                                            else if (_menuEquipmentScrollOffset < bottomScrollLimit - stretchLimit)
                                                _menuEquipmentScrollOffset = bottomScrollLimit - stretchLimit;
                                            else
                                            {
                                                /* Calculate duration since last touch move */
                                                float duration = 0;
                                                if (!_menuScrollSpeedRecordOn)
                                                {
                                                    duration = (float)millisecs_elapsed / 1000f;
                                                    _menuScrollSpeedRecordOn = true;
                                                }
                                                else
                                                {
                                                    duration = ((float)(now.Ticks - _menuScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                }
                                                _menuScrollSpeedStamp = now;

                                                /* Discard speed records to the opposite direction */
                                                if (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    int prevsgn = Math.Sign(_menuScrollSpeedRecords[0].Distance);
                                                    if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                        _menuScrollSpeedRecords.Clear();
                                                }

                                                /* Add a new speed record */
                                                _menuScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                /* Discard too old records */
                                                while (_menuScrollSpeedRecords.Count > 0)
                                                {
                                                    long lastrecord_ms = (now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                        _menuScrollSpeedRecords.RemoveAt(_menuScrollSpeedRecords.Count - 1);
                                                    else
                                                        break;
                                                }

                                                /* Sum up the distances and durations of current records to get an average */
                                                float totaldistance = 0;
                                                float totalsecs = 0;
                                                foreach (TouchSpeedRecord r in _menuScrollSpeedRecords)
                                                {
                                                    totaldistance += r.Distance;
                                                    totalsecs += r.Duration;
                                                }
                                                _menuScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                _menuScrollSpeedOn = false;
                                            }
                                            InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                                        }
                                        MenuTouchDictionary[e.Id].Location = e.Location;
                                        MenuTouchDictionary[e.Id].UpdateTime = DateTime.Now;
                                        if (dist > GHConstants.MoveDistanceThreshold)
                                        {  /* Cancel any press, if long move */
                                            _menuTouchMoved = true;
                                            _savedMenuTimeStamp = DateTime.Now;
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                    }
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Released:
                    {
                        _savedMenuSender = null;
                        _savedMenuEventArgs = null;
                        _savedMenuTimeStamp = DateTime.Now;

                        TouchEntry entry;
                        bool res = MenuTouchDictionary.TryGetValue(e.Id, out entry);
                        if (res)
                        {
                            long nowTicks = _savedMenuTimeStamp.Ticks;
                            long elapsedms = (nowTicks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                            SelectionMode selectionHow = MenuCanvas.SelectionHow;
                            if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_menuTouchMoved && selectionHow != SelectionMode.None)
                            {
                                //if (e.MouseButton == SKMouseButton.Right)
                                //{
                                //    if (MenuCanvas.AllowLongTap)
                                //        MenuCanvas_LongTap(sender, e);
                                //}
                                //else
                                {
                                    MenuClickResult clickRes = MenuCanvas_EquipmentClickRelease(sender, e, false, screenLogging);
                                    if (clickRes.MenuItemClickIndex == -2 && MenuCancelButton.IsEnabled)
                                    {
                                        MenuCanvas.InvalidateSurface();
                                        RequestSwapWeaponAndCloseMenu();
                                        _menuPreviousReleaseClick = false;
                                        _menuPreviousReleaseClickIndex = -1;
                                        _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                    }
                                    else if(GHApp.OkOnDoubleClick && selectionHow == SelectionMode.Single && e.MouseButton == SKMouseButton.Left)
                                    {
                                        long timeSincePreviousReleaseInMs = (nowTicks - _savedPreviousMenuReleaseTimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (!clickRes.OkClicked && MenuOKButton.IsEnabled && _menuPreviousReleaseClick &&
                                            clickRes.MenuItemClickIndex >= 0 && clickRes.MenuItemClickIndex == _menuPreviousReleaseClickIndex &&
                                            clickRes.ItemIdentifier != 0 &&
                                            timeSincePreviousReleaseInMs <= GHConstants.DoubleClickTimeThreshold)
                                        {
                                            MenuCanvas.InvalidateSurface();
                                            PressMenuOKButton();
                                            _menuPreviousReleaseClick = false;
                                            _menuPreviousReleaseClickIndex = -1;
                                            _savedPreviousMenuReleaseTimeStamp = new DateTime();
                                        }
                                        else
                                        {
                                            _menuPreviousReleaseClick = true;
                                            _menuPreviousReleaseClickIndex = clickRes.MenuItemClickIndex;
                                            _savedPreviousMenuReleaseTimeStamp = _savedMenuTimeStamp;
                                        }
                                    }
                                }
                            }
                            if (MenuTouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                MenuTouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                MenuTouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (MenuTouchDictionary.Count == 0)
                            {
                                _menuTouchMoved = false;
                                lock (_menuScrollLock)
                                {
                                    long lastrecord_ms = 0;
                                    if (_menuScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (_menuEquipmentScrollOffset > 0 || _menuEquipmentScrollOffset < bottomScrollLimit)
                                    {
                                        if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                            || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                            _menuScrollSpeed = 0;

                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    else if (Math.Abs(_menuScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                    {
                                        _menuScrollSpeedOn = true;
                                        _menuScrollSpeedReleaseStamp = DateTime.Now;
                                    }
                                    else
                                    {
                                        _menuScrollSpeedOn = false;
                                        _menuScrollSpeed = 0;
                                    }
                                    _menuScrollSpeedRecordOn = false;
                                    _menuScrollSpeedRecords.Clear();
                                }
                            }
                        }
                        e.Handled = true;
                    }
                    break;
                case SKTouchAction.Cancelled:
                    /* A cancel is reported for one pointer only; it ends the whole gesture */
                    ResetMenuCanvasTouchState();

                    lock (_menuScrollLock)
                    {
                        if (_menuEquipmentScrollOffset > 0 || _menuEquipmentScrollOffset < bottomScrollLimit)
                        {
                            long lastrecord_ms = 0;
                            if (_menuScrollSpeedRecords.Count > 0)
                            {
                                lastrecord_ms = (DateTime.Now.Ticks - _menuScrollSpeedRecords[_menuScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                            }

                            if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                || Math.Abs(_menuScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                _menuScrollSpeed = 0;

                            _menuScrollSpeedOn = true;
                            _menuScrollSpeedReleaseStamp = DateTime.Now;
                        }
                    }
                    e.Handled = true;
                    break;
                case SKTouchAction.Exited:
                    break;
                case SKTouchAction.WheelChanged:
                    break;
                default:
                    break;
            }

        }

        private void DoLongMenuTap()
        {
            if (_savedMenuSender == null || _savedMenuEventArgs == null)
                return;
            DateTime curtime = DateTime.Now;
            if (curtime - _savedMenuTimeStamp < TimeSpan.FromSeconds(GHConstants.LongMenuTapThreshold * 0.8))
                return; /* Changed touch position */

            /* Callers are a dispatcher timer tick and the UI thread */
            MenuCanvas_LongTap(_savedMenuSender, _savedMenuEventArgs);
        }

        private GHMenuItem _countMenuItem = null;
        List<GHNumberPickItem> _countPickList = new List<GHNumberPickItem>();
        private void MenuCanvas_LongTap(object sender, SKTouchEventArgs e)
        {
            int selectedidx = -1;
            var menuItems = MenuCanvas.MenuItems;
            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return;

                GHApp.MaybeWriteScreenLog("MenuTouch: LongTap: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                /* A long tap on a stash icon toggles it, as a tap does */
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return;
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        return;
                    //if (e.Location.Y >= menuItems[idx].DrawBounds.Top && e.Location.Y <= menuItems[idx].DrawBounds.Bottom)
                    if (e.Location.Y >= localDrawBounds.DrawBoundList[idx].DrawBounds.Top && e.Location.Y <= localDrawBounds.DrawBoundList[idx].DrawBounds.Bottom)
                    {
                        selectedidx = idx;
                        break;
                    }
                }

                if (selectedidx < 0)
                    return;
            }

            OpenMenuItemCountOrSpecial(selectedidx, sender, e);
        }

        /* Long tap and gamepad action on a row: the count dialog when MaxCount > 1, else the special click if the menu
           has one; returns true if either happened */
        private bool OpenMenuItemCountOrSpecial(int idx)
        {
            return OpenMenuItemCountOrSpecial(idx, null, null);
        }

        /* With touch arguments, clicks go through the touch location and the touch release is suppressed; without
           them, clicks go by index and the count entry is not focused */
        private bool OpenMenuItemCountOrSpecial(int selectedidx, object sender, SKTouchEventArgs e)
        {
            bool menuItemSelected = false;
            int menuItemMaxCount = 0;
            string menuItemMainText = "";
            var menuItems = MenuCanvas.MenuItems;
            SelectionMode selectionHow = MenuCanvas.SelectionHow;
            bool isTouch = e != null;
            if (menuItems == null || selectedidx < 0 || selectedidx >= menuItems.Count)
                return false;

            if (selectionHow == SelectionMode.None)
                return false;

            if (menuItems[selectedidx].Identifier == 0)
                return false;

            menuItemMaxCount = menuItems[selectedidx].MaxCount;
            /* A long-tap-only row takes no count, since a count is a plain selection */
            if (menuItemMaxCount <= 1 || menuItems[selectedidx].IsLongTapOnly)
            {
                if (!MenuCanvas.SpecialClickOnLongTap)
                    return false;

                if (isTouch)
                    MenuCanvas_NormalClickRelease(sender, e, true);
                else
                    ClickMenuItemAndAcceptIfDone(selectedidx, true);
                return true;
            }

            _countMenuItem = menuItems[selectedidx];
            menuItemSelected = menuItems[selectedidx].Selected;
            menuItemMainText = menuItems[selectedidx].MainText;

            if (isTouch)
            {
                /* No further action upon release */
                _menuTouchMoved = true;
                _menuPreviousReleaseClick = false;
                _menuPreviousReleaseClickIndex = -1;
                _savedPreviousMenuReleaseTimeStamp = new DateTime();
            }

            if ((selectionHow == SelectionMode.Multiple && !menuItemSelected)
                || (selectionHow == SelectionMode.Single && selectedidx != MenuCanvas.SelectionIndex))
            {
                /* Normal click selection first */
                if (isTouch)
                    MenuCanvas_NormalClickRelease(sender, e, false);
                else
                    ClickMenuItemAndAcceptIfDone(selectedidx, false);
            }

            BumpGamepadDialogSerial();
            if (_countMenuItem.MaxCount > 100)
            {
                MenuCountWidthGrid.VerticalOptions = LayoutOptions.Start;
                MenuCountWidthGrid.Margin = new Thickness(0, 50, 0, 0);
                CountPicker.IsVisible = false;
                MenuCountEntry.IsVisible = true;
                MenuCountEntry.IsEnabled = true;
                if (_countMenuItem.Count == -1)
                    MenuCountEntry.Text = _countMenuItem.MaxCount.ToString();
                else
                    MenuCountEntry.Text = _countMenuItem.Count.ToString();
                _menuCountDialogSerial++;
                _menuCountInitialSelectionPending = true;
            }
            else
            {
                MenuCountWidthGrid.VerticalOptions = LayoutOptions.Center;
                MenuCountWidthGrid.Margin = new Thickness(0, 0, 0, 0);
                CountPicker.IsVisible = true;
                MenuCountEntry.IsVisible = false;
                MenuCountEntry.IsEnabled = false;
                _menuCountInitialSelectionPending = false;
                _countPickList.Clear();
                _countPickList.Add(new GHNumberPickItem(-1, "All"));
                int countselindex = -1;
                if (_countMenuItem.Count == -1)
                    countselindex = 0;
                for (int i = 0; i <= menuItemMaxCount; i++)
                {
                    _countPickList.Add(new GHNumberPickItem(i));
                    if (_countMenuItem.Count == i)
                        countselindex = i + 1;
                }
                CountPicker.ItemsSource = _countPickList;
                CountPicker.ItemDisplayBinding = new Binding("Name");
                CountPicker.SelectedIndex = countselindex;
            }

            MenuCountCaption.Text = (MenuCountEntry.IsVisible ? "Type" : "Select") + " Count for " + menuItemMainText;
            MenuCountOkButton.IsEnabled = true;
            MenuCountCancelButton.IsEnabled = true;
            /* Black would only darken the Dark Mode marble behind the menu, so the frame takes the message box color */
            MenuCountFrame.BackgroundColor = GHApp.DarkMode ? GHColors.MsgBoxDarkModeBkgColor : GHColors.MsgBoxLightModeBkgColorSemiTransparent;
            MenuCountGrid.IsVisible = true;
            if(MenuCountEntry.IsVisible && isTouch)
            {
                if(GHApp.AutoFocusOnEntry)
                    MenuCountEntry.Focus();
            }
            return true;
        }

        /* A click on a row by index, accepting the menu when the click completes it, as a tap does */
        private bool ClickMenuItemAndAcceptIfDone(int idx, bool isLongTap)
        {
            bool okClicked = ClickMenuItem(idx, isLongTap) && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return okClicked;
        }

        /* Selects the row as its accelerator key does, then accepts the menu when the selection completes it or the
           menu is single-select; returns true if OK was pressed */
        private bool ActivateMenuItem(int idx, bool isLongTap)
        {
            /* A key or a tap of A does nothing on a long-tap-only row */
            var menuItems = MenuCanvas.MenuItems;
            if (!isLongTap && menuItems != null && idx >= 0 && idx < menuItems.Count && menuItems[idx].IsLongTapOnly)
            {
                _menuCountNumber = -1;
                return false;
            }
            bool doclickok = ClickMenuItem(idx, isLongTap);
            _menuCountNumber = -1;
            if (MenuOKButton.IsEnabled)
            {
                if (doclickok)
                {
                    MenuCanvas.InvalidateSurface();
                    PressMenuOKButton();
                    return true;
                }
                else
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Single)
                    {
                        PressMenuOKButton();
                        return true;
                    }
                }
            }
            return false;
        }

        private void ClearHighlightMenuItems()
        {
            if (!MenuCanvas.AllowHighlight)
                return;
            //lock (MenuCanvas.MenuItemLock)
            {
                var menuItems = MenuCanvas.MenuItems;
                if (menuItems == null)
                    return;

                for (int idx = 0; idx < menuItems.Count; idx++)
                {
                    menuItems[idx].Highlighted = false;
                }
            }
        }

        private void HighlightMenuItems(SKPoint p, bool screenLogging = false)
        {
            if (!MenuCanvas.AllowHighlight)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;

            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return;
                SelectionMode selectionHow = MenuCanvas.SelectionHow;
                bool clickOKOnSelection = MenuCanvas.ClickOKOnSelection;
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: HighlightMenuItems: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    menuItems[idx].Highlighted = false;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(p))
                    {
                        GHMenuItem mi = menuItems[idx];
                        if (mi.IsTapSelectable && (mi.IsAutoClickOk || clickOKOnSelection))
                        {
                            if (selectionHow == SelectionMode.Multiple)
                            {
                                if(!mi.Selected)
                                    mi.Highlighted = true;
                            }
                            else if (selectionHow == SelectionMode.Single)
                            {
                                mi.Highlighted = true;
                            }
                        }
                        break;
                    }
                }
            }
        }

        private MenuClickResult MenuCanvas_NormalClickRelease(object sender, SKTouchEventArgs e, bool isLongTap)
        {
            bool doclickok = false;
            bool okClicked = false;
            int clickIdx = -1;
            long identifier = 0;
            var menuItems = MenuCanvas.MenuItems;
            bool screenLogging = GHApp.IsDebugScreenLoggingOn;
            if (menuItems == null)
            {
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: menuItems null");
                return new MenuClickResult(okClicked, clickIdx, identifier);
            }

            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                {
                    GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: localDrawBounds null");
                    return new MenuClickResult(okClicked, clickIdx, identifier);
                }
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: NormalClickRelease: first=" + localDrawBounds.FirstDrawnMenuItemIdx +", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return new MenuClickResult(false, -1, 0);
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(e.Location))
                    {
                        clickIdx = idx;
                        identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                        doclickok = ClickMenuItem(idx, isLongTap);
                        break;
                    }
                }
            }

            /* The next gamepad press continues from the tapped row */
            if (clickIdx >= 0)
                SetMenuGamepadFocusFromTap(clickIdx);

            okClicked = doclickok && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return new MenuClickResult(okClicked, clickIdx, identifier);
        }

        private MenuClickResult MenuCanvas_EquipmentClickRelease(object sender, SKTouchEventArgs e, bool isLongTap, bool screenLogging = false)
        {
            bool doclickok = false;
            bool okClicked = false;
            int clickIdx = -1;
            long identifier = 0;
            if (_swapButtonRect.Contains(e.Location))
            {
                clickIdx = -2;
                return new MenuClickResult(okClicked, clickIdx, identifier);
            }
            for (int idx = 0; idx < _equipmentSlots.Length; idx++)
            {
                if (_equipmentTouchDrawBounds[idx].Contains(e.Location))
                {
                    EquipmentSlotActive = _equipmentSlots[idx];
                    break;
                }
            }
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return new MenuClickResult(okClicked, clickIdx, identifier);
            lock (_menuUIDrawBoundsLock)
            {
                var localDrawBounds = MenuUIDrawBounds;
                if (localDrawBounds == null)
                    return new MenuClickResult(okClicked, clickIdx, identifier);
                //int sidx = SelectedEquipmentIndex;
                bool foundItem = false;
                GHApp.MaybeWriteScreenLog(screenLogging, "MenuTouch: EquipmentClickRelease: first=" + localDrawBounds.FirstDrawnMenuItemIdx + ", last=" + localDrawBounds.LastDrawnMenuItemIdx);
                int stashIdx = FindMenuStashIconAt(localDrawBounds, menuItems, e.Location);
                if (stashIdx >= 0)
                {
                    ToggleMenuItemStash(stashIdx);
                    return new MenuClickResult(false, -1, 0);
                }
                for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
                {
                    if (idx >= menuItems.Count)
                        break;
                    if (localDrawBounds.DrawBoundList[idx].DrawBounds.Contains(e.Location))
                    {
                        clickIdx = idx;
                        identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                        doclickok = ClickMenuItem(idx, isLongTap);
                        foundItem = true;
                        break;
                    }
                }
                if (!foundItem)
                {
                    for (int idx = 0; idx < menuItems.Count; idx++)
                    {
                        if (localDrawBounds.DrawBoundList[idx].EquipmentDrawBounds.Contains(e.Location))
                        {
                            clickIdx = idx;
                            identifier = isLongTap || menuItems[idx].IsTapSelectable ? menuItems[idx].Identifier : 0;
                            doclickok = ClickMenuItem(idx, isLongTap);
                            break;
                        }
                    }
                }
            }

            okClicked = doclickok && MenuOKButton.IsEnabled;
            if (okClicked)
            {
                MenuCanvas.InvalidateSurface();
                PressMenuOKButton();
            }
            return new MenuClickResult(okClicked, clickIdx, identifier);
        }

        /* The index of the drawn row whose stash icon contains location, or -1; call under _menuUIDrawBoundsLock */
        private int FindMenuStashIconAt(DrawBoundInfos localDrawBounds, IList<GHMenuItem> menuItems, SKPoint location)
        {
            if (!MenuShowsStashToggles || MenuEquipmentSideShown || localDrawBounds == null || localDrawBounds.DrawBoundList == null || menuItems == null)
                return -1;
            for (int idx = localDrawBounds.FirstDrawnMenuItemIdx; idx >= 0 && idx <= localDrawBounds.LastDrawnMenuItemIdx; idx++)
            {
                if (idx >= menuItems.Count || idx >= localDrawBounds.DrawBoundList.Length)
                    break;
                if (localDrawBounds.DrawBoundList[idx].StashDrawBounds.Contains(location))
                    return idx;
            }
            return -1;
        }

        /* A row's stash icon: turns a lit mark off and leaves the row selected, or marks the row and selects it */
        private void ToggleMenuItemStash(int menuItemIdx)
        {
            if (PlayingReplay || !MenuShowsStashToggles)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null || menuItemIdx < 0 || menuItemIdx >= menuItems.Count)
                return;
            GHMenuItem mi = menuItems[menuItemIdx];
            if (!mi.IsTapSelectable)
                return;
            if (mi.Selected && mi.IsStashMarked)
            {
                mi.IsStashMarked = false;
            }
            else
            {
                mi.IsStashMarked = true;
                if (!mi.Selected)
                {
                    mi.Selected = true;
                    mi.Count = -1;
                }
                if (!MenuOKButton.IsEnabled)
                    MenuOKButton.IsEnabled = true;
            }
            _menuCountNumber = -1;
            MenuCanvas.InvalidateSurface();
        }

        /* Toggles the stash mark of the first stash row whose menu letter is accelerator */
        private void ToggleMenuItemStashByAccelerator(char accelerator)
        {
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;
            for (int idx = 0; idx < menuItems.Count; idx++)
            {
                if (menuItems[idx].Accelerator == accelerator && menuItems[idx].IsTapSelectable)
                {
                    ToggleMenuItemStash(idx);
                    return;
                }
            }
        }

        /* Toggles the stash mark of the first stash row whose menu letter is not a letter, such as gold's $; false if there is none */
        private bool ToggleMenuItemStashOfFirstSymbolRow()
        {
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return false;
            for (int idx = 0; idx < menuItems.Count; idx++)
            {
                char accel = menuItems[idx].Accelerator;
                if (menuItems[idx].IsTapSelectable && accel != '\0'
                    && !((accel >= 'a' && accel <= 'z') || (accel >= 'A' && accel <= 'Z')))
                {
                    ToggleMenuItemStash(idx);
                    return true;
                }
            }
            return false;
        }

        /* At least one row is selected, and every selected row is marked to be stashed */
        private bool AreSelectedMenuItemsStashed(out bool anySelected)
        {
            anySelected = false;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return false;
            foreach (GHMenuItem o in menuItems)
            {
                if (!o.IsTapSelectable || !o.Selected)
                    continue;
                anySelected = true;
                if (!o.IsStashMarked)
                    return false;
            }
            return anySelected;
        }

        /* Stash all: marks every selected row, or unmarks them if all are marked; with none selected, selects and marks every row */
        private void ToggleMenuStashAll()
        {
            if (PlayingReplay || !MenuShowsStashToggles)
                return;
            var menuItems = MenuCanvas.MenuItems;
            if (menuItems == null)
                return;
            bool turnOn = !AreSelectedMenuItemsStashed(out bool anySelected);
            foreach (GHMenuItem o in menuItems)
            {
                if (!o.IsTapSelectable)
                    continue;
                if (!anySelected)
                {
                    o.Selected = true;
                    o.Count = -1;
                }
                if (o.Selected)
                    o.IsStashMarked = turnOn;
            }
            if (!anySelected)
                _unselectOnTap = true;
            _menuCountNumber = -1;
            MenuCanvas.InvalidateSurface();
        }

        private void MenuStashAllButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                ToggleMenuStashAll();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private bool ClickMenuItem(int menuItemIdx, bool isLongTap)
        {
            bool doclickok = false;
            //lock (MenuCanvas.MenuItemLock)
            {
                var menuItems = MenuCanvas.MenuItems;
                if (menuItems == null)
                {
                    _menuCountNumber = -1;
                    return false;
                }

                if (menuItemIdx < 0 || menuItemIdx >= menuItems.Count)
                    return false;

                GHMenuItem mi = menuItems[menuItemIdx];
                if (isLongTap ? mi.Identifier == 0 : !mi.IsTapSelectable)
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Multiple && (mi.Flags & (ulong)MenuFlags.MENU_FLAGS_IS_GROUP_HEADING) != 0)
                    {
                        foreach (GHMenuItem o in menuItems)
                        {
                            if (o.GroupAccelerator == mi.HeadingGroupAccelerator && !o.IsLongTapOnly)
                            {
                                if (!mi.HeadingUnselectGroup)
                                {
                                    o.Selected = true;
                                    o.Count = -1;
                                }
                                else
                                {
                                    o.Selected = false;
                                    o.Count = 0;
                                }
                                o.IsStashMarked = MenuStashMarkDefault;
                            }
                        }
                        mi.HeadingUnselectGroup = !mi.HeadingUnselectGroup;
                    }
                }
                else
                {
                    if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
                    {
                        mi.Selected = !mi.Selected;
                        mi.IsStashMarked = MenuStashMarkDefault;
                        if (mi.Selected)
                        {
                            mi.Count = _menuCountNumber > 0 && _menuCountNumber < mi.MaxCount ? _menuCountNumber : -1;
                            if (mi.IsAutoClickOk)
                                doclickok = true;
                        }
                        else
                            mi.Count = 0;
                    }
                    else
                    {
                        int selectionIndex = MenuCanvas.SelectionIndex;
                        if (selectionIndex >= 0 && selectionIndex < menuItems.Count && mi != menuItems[selectionIndex])
                            menuItems[selectionIndex].Count = 0;

                        int oldselidx = selectionIndex;
                        MenuCanvas.SelectionIndex = menuItemIdx;
                        if (mi.Count == 0)
                            mi.Count = _menuCountNumber > 0 && _menuCountNumber < mi.MaxCount ? _menuCountNumber : isLongTap ? -2 : -1;
                        else if (isLongTap)
                            mi.Count = -2;

                        /* Else keep the current selection number */
                        if (!MenuOKButton.IsEnabled)
                            MenuOKButton.IsEnabled = true;

                        if (mi.IsAutoClickOk || MenuCanvas.ClickOKOnSelection || isLongTap)
                            doclickok = true;
                    }
                }
            }

            _menuCountNumber = -1;
            return doclickok;
        }

        private void MenuCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            ScrollMenu(e.MouseWheelDelta);
        }

        private void ScrollMenu(int delta)
        {
            if (delta != 0)
            {
                //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
                float canvasheight;
                lock (_savedMenuCanvasLock)
                {
                    canvasheight = _savedMenuCanvasHeight;
                }
                ScrollMenuByPixels((canvasheight * delta) / (10 * 120));
            }
        }

        /* Scrolls the menu by dy canvas pixels, positive towards the top, and stops any fling */
        private void ScrollMenuByPixels(float dy)
        {
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            bool isEquipment = MenuEquipmentSideShown;
            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
            float scrollAmount = dy;
            lock (_menuScrollLock)
            {
                if (isEquipment)
                {
                    _menuEquipmentScrollOffset += scrollAmount;
                    if (_menuEquipmentScrollOffset < bottomScrollLimit)
                        _menuEquipmentScrollOffset = bottomScrollLimit;
                    if (_menuEquipmentScrollOffset > 0)
                        _menuEquipmentScrollOffset = 0;
                    InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
                }
                else
                {
                    _menuScrollOffset += scrollAmount;
                    if (_menuScrollOffset < bottomScrollLimit)
                        _menuScrollOffset = bottomScrollLimit;
                    if (_menuScrollOffset > 0)
                        _menuScrollOffset = 0;
                    InterlockedMenuScrollOffset = _menuScrollOffset;
                }

                _menuScrollSpeedOn = false;
                _menuScrollSpeed = 0;
                _menuScrollSpeedRecordOn = false;
                _menuScrollSpeedRecords.Clear();
            }
        }

        private bool IsMenuAtBottomScrollLimit()
        {
            //float canvasheight = MenuCanvas.ThreadSafeCanvasSize.Height;
            float canvasheight;
            lock (_savedMenuCanvasLock)
            {
                canvasheight = _savedMenuCanvasHeight;
            }
            bool isEquipment = MenuEquipmentSideShown;
            float bottomScrollLimit = Math.Min(0, canvasheight - (isEquipment ? TotalEquipmentMenuHeight : TotalMenuHeight));
            lock (_menuScrollLock)
            {
                return Math.Abs((isEquipment ? _menuEquipmentScrollOffset : _menuScrollOffset) - bottomScrollLimit) < canvasheight * 0.005f; //_menuScrollOffset == bottomScrollLimit;
            }
        }

#pragma warning disable 414
        private readonly object _menuHoverLock = new object();
        private bool _menuIsHovering = false;
        private SKPoint _menuHoverPoint = new SKPoint();

        private void MenuCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            if (MenuDrawOnlyClear)
                return;
            //lock (_menuDrawOnlyLock)
            //{
            //    if (_menuDrawOnlyClear)
            //        return;
            //}

            lock(_menuHoverLock)
            {
                _menuHoverPoint = e.Location;
                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _menuIsHovering = true;
                        break;
                    case SKTouchAction.Cancelled:
                    case SKTouchAction.Exited:
                        _menuIsHovering = false;
                        break;

                }
            }
        }
#pragma warning restore 414


        //private readonly object _menuHideCancelledLock = new object();
        private int _menuHideCancelled = 0;
        private int _menuHideOn = 0;
        private bool MenuHideCancelled { get { return Interlocked.CompareExchange(ref _menuHideCancelled, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHideCancelled, value ? 1 : 0); } }
        private bool MenuHideOn { get { return Interlocked.CompareExchange(ref _menuHideOn, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuHideOn, value ? 1 : 0); } }

        private async void MenuOKButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await MenuOKButtonPressedAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
        private void PressMenuOKButton()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await MenuOKButtonPressedAsync();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }
        private async Task MenuOKButtonPressedAsync()
        {
            MenuOKButton.IsEnabled = false;
            MenuCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _menuCountNumber = -1;

            MenuRefresh = false;
            MenuDrawOnlyClear = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuRefresh = false;
            //    _menuDrawOnlyClear = true;
            //}

            lock (_menuScrollLock)
            {
                lock (_menuPositionLock)
                {
                    if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                    {
                        _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle] = _menuScrollOffset;
                        _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle] = _menuEquipmentScrollOffset;
                        _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle] = MenuEquipmentSideShown;
                        _savedMenuFocusIndex[(int)MenuCanvas.MenuStyle] = MenuGamepadFocusIndex;
                    }
                }
                _menuScrollOffset = 0;
                _menuEquipmentScrollOffset = 0;
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
                InterlockedMenuScrollOffset = _menuScrollOffset;
                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
            }

            List<GHMenuItem> resultlist = new List<GHMenuItem>();
            var menuItems = MenuCanvas.MenuItems;
            //lock (MenuCanvas.MenuItemLock)
            if (menuItems != null)
            {
                if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
                {
                    foreach (GHMenuItem mi in menuItems)
                    {
                        if (mi.Selected && mi.Count != 0)
                        {
                            resultlist.Add(mi);
                        }
                    }
                }
                else if (MenuCanvas.SelectionHow == SelectionMode.Single)
                {
                    int selectionIndex = MenuCanvas.SelectionIndex;
                    if (selectionIndex > -1 && selectionIndex < menuItems.Count)
                    {
                        GHMenuItem mi = menuItems[selectionIndex];
                        if (mi.Count != 0)
                        {
                            resultlist.Add(mi);
                        }
                    }
                }
            }

            EnqueueMenuResponse(MenuCanvas.PublishedWindow, resultlist, false, 0);

            if (!UIUtils.StyleClosesMenuUponDestroy(MenuCanvas.MenuStyle))
                await DelayedMenuHide();
        }

        private async void MenuCancelButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await MenuCancelButtonPressedAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
        private void PressMenuCancelButton()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await MenuCancelButtonPressedAsync();
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }
        public async Task MenuCancelButtonPressedAsync()
        {
            await CloseMenu(0);
        }
        private async Task CloseMenu(int responseIntValue) // 1 = request weapon swap
        {
            MenuOKButton.IsEnabled = false;
            MenuCancelButton.IsEnabled = false;
            AppUtils.PlayButtonClickedSound();
            _menuCountNumber = -1;

            MenuRefresh = false;
            MenuDrawOnlyClear = true;
            //lock (_menuDrawOnlyLock)
            //{
            //    _menuRefresh = false;
            //    _menuDrawOnlyClear = true;
            //}

            lock (_menuScrollLock)
            {
                lock (_menuPositionLock)
                {
                    if (_menuPositionSavingOn[(int)MenuCanvas.MenuStyle])
                    {
                        _savedMenuScrollOffset[(int)MenuCanvas.MenuStyle] = _menuScrollOffset;
                        _savedMenuEquipmentScrollOffset[(int)MenuCanvas.MenuStyle] = _menuEquipmentScrollOffset;
                        _savedEquipmentSideOn[(int)MenuCanvas.MenuStyle] = MenuEquipmentSideShown;
                        _savedMenuFocusIndex[(int)MenuCanvas.MenuStyle] = MenuGamepadFocusIndex;
                    }
                }
                _menuScrollOffset = 0;
                _menuEquipmentScrollOffset = 0;
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecords.Clear();
                InterlockedMenuScrollOffset = _menuScrollOffset;
                InterlockedEquipmentMenuScrollOffset = _menuEquipmentScrollOffset;
            }

            EnqueueMenuResponse(MenuCanvas.PublishedWindow, new List<GHMenuItem>(1), true, responseIntValue);

            if (!UIUtils.StyleClosesMenuUponDestroy(MenuCanvas.MenuStyle))
                await DelayedMenuHide();
        }

        /* Answers the menu shown from ghwindow: the selected items, or a cancel; responseIntValue 1 requests a weapon swap.
           The list's OK and Cancel and the gamepad Spells radial all answer through here. */
        private void EnqueueMenuResponse(GHPublishedWindow ghwindow, List<GHMenuItem> resultlist, bool cancelled, int responseIntValue)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            GHWindow origWindow;
            if (ghwindow == null || ghwindow.PublishedFrom == null)
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, (GHWindow)null, resultlist, cancelled, responseIntValue));
            else if (ghwindow.PublishedFrom.TryGetTarget(out origWindow))
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, origWindow, resultlist, cancelled, responseIntValue));
            else
                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.ShowMenuPage, null, resultlist, cancelled, responseIntValue));
        }

        private void RequestSwapWeaponAndCloseMenu()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await CloseMenu(1);
                    }
                    catch (Exception ex)
                    {
                        GHApp.ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

#if GNH_MAUI
        private readonly List<IDispatcherTimer> _menuHideTimers = new List<IDispatcherTimer>();
        private void StopMenuHideTimers()
        {
            List <IDispatcherTimer> tempList = new List<IDispatcherTimer>(_menuHideTimers);
            foreach (IDispatcherTimer t in tempList)
            {
                t.Stop();
            }
            _menuHideTimers.Clear();
        }
#endif

        private async Task DelayedMenuHide()
        {
#if GNH_MAUI
            StopMenuHideTimers();
#endif
            //lock(_menuHideCancelledLock)
            {
                MenuHideCancelled = false;
                MenuHideOn = true;
            }

            if(GHApp.IsiOS)
            {
                MenuStack.CancelAnimations();
#if GNH_MAUI
                await MenuStack.FadeToAsync(0.0, 64);
#else
                await MenuStack.FadeTo(0.0, 64);
#endif
            }

#if GNH_MAUI
            var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs());
            timer.IsRepeating = false;
            timer.Tick += (s, e) => { DoTimedMenuHide(); };
            _menuHideTimers.Add(timer);
            timer.Start();
#else
            Device.StartTimer(TimeSpan.FromSeconds(UIUtils.GetWindowHideSecs()), () =>
            {
                DoTimedMenuHide();
                return false;
            });
#endif
        }

        private void DoTimedMenuHide()
        {
            //lock (_menuHideCancelledLock)
            {
                MenuHideOn = false;
                if (Interlocked.CompareExchange(ref _menuHideCancelled, 0, 1) == 1)
                {
                    //_menuHideCancelled = false;
                    return;
                }
            }

            /* Only caller is a dispatcher timer tick, which runs on the UI thread */
            CompleteMenuHide(true);
        }

        /* Hides the menu and returns to the map; UI thread */
        private void CompleteMenuHide(bool collectGarbage)
        {
            MenuGrid.IsVisible = false;
            //MainGrid.IsVisible = true;
            IsMainCanvasOn = true;
            StopMenuCanvasAnimation();
            MenuWindowGlyphImage.StopAnimation();
            if (collectGarbage)
                AppUtils.CollectGarbagePlatformDependent();
            GHDiagnosticsScheduler.RaiseLightSpot(GHDiagnosticsSpotNames.MenuClose);
            RefreshScreen = true;
            StartMainCanvasAnimation();
        }

        private int _menuEquipmentSideShown = 0;
        public bool MenuEquipmentSideShown { get { return Interlocked.CompareExchange(ref _menuEquipmentSideShown, 0, 0) != 0; } set { Interlocked.Exchange(ref _menuEquipmentSideShown, value ? 1 : 0); } }
        private async Task FlipMenuCanvasAsync()
        {
            MenuFlipButton.IsEnabled = false;
            lock (_menuScrollLock)
            {
                _menuScrollSpeed = 0;
                _menuScrollSpeedOn = false;
                _menuScrollSpeedRecordOn = false;
                _menuScrollSpeedRecords.Clear();
            }

            EquipmentSlotActive = null;
            EquipmentDrawFirstTime = true;

            bool oldMenuRefresh = MenuRefresh;
            bool doAnim = GHApp.EquipmentFlipAnimation;
            if (doAnim)
            {
                MenuRefresh = false;
#if GNH_MAUI
                await MenuCanvas.RotateYToAsync(90, 250, Easing.Linear);
#else
                await MenuCanvas.RotateYTo(90, 250, Easing.Linear);
#endif
            }

            bool isEquipmentSide = MenuEquipmentSideShown;
            int maxItems = MenuCanvas.MenuItems?.Count ?? 0;
            ClearDrawBounds(maxItems);
            MenuEquipmentSideShown = !isEquipmentSide;
            MenuCanvas.InvalidateSurface();

            if (doAnim)
            {
                MenuCanvas.RotationY = -90;
#if GNH_MAUI
                await MenuCanvas.RotateYToAsync(0, 250, Easing.Linear);
#else
                await MenuCanvas.RotateYTo(0, 250, Easing.Linear);
#endif
                MenuRefresh = oldMenuRefresh;
            }
            MenuFlipButton.IsEnabled = true;
        }

        //        void FlipiOS(bool showBack)
        //        {
        //#if IOS || MACCATALYST
        //            if (MenuCanvas.Handler?.PlatformView is not UIView view)
        //                return;

        //            // Ensure anchor is centered
        //            view.Layer.AnchorPoint = new CGPoint(0.5, 0.5);

        //            var angle = showBack ? Math.PI : 0;
        //            var transform = CATransform3D.MakeRotation(
        //                (nfloat)angle,
        //                0,
        //                1,
        //                0
        //            );

        //            // Apply perspective AFTER creation
        //            transform.M34 = -1.0f / 800f; // adjust depth here

        //            UIView.Animate(
        //                duration: 0.5,
        //                delay: 0,
        //                options: UIViewAnimationOptions.CurveEaseInOut,
        //                animation: () =>
        //                {
        //                    view.Layer.Transform = transform;
        //                },
        //                completion: null
        //            );
        //#endif
        //        }

        private bool _unselectOnTap = false;

#if GNH_MAUI
        private void MenuTapGestureRecognizer_Tapped(object sender, TappedEventArgs e)
#else
        private void MenuTapGestureRecognizer_Tapped(object sender, EventArgs e)
#endif
        {
            if (PlayingReplay)
                return;

            if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
            {
                var menuItems = MenuCanvas.MenuItems;
                //lock (MenuCanvas.MenuItemLock)
                {
                    foreach (GHMenuItem o in menuItems)
                    {
                        if (o.IsTapSelectable)
                        {
                            if (!_unselectOnTap)
                            {
                                o.Selected = true;
                                o.Count = -1;
                            }
                            else
                            {
                                o.Selected = false;
                                o.Count = 0;
                            }
                            o.IsStashMarked = MenuStashMarkDefault;
                        }
                    }
                    _unselectOnTap = !_unselectOnTap;
                }
                MenuCanvas.InvalidateSurface();
            }
            //else if (MenuCanvas.MenuStyle >= ghmenu_styles.GHMENU_STYLE_INVENTORY && MenuCanvas.MenuStyle <= ghmenu_styles.GHMENU_STYLE_OTHERS_INVENTORY)
            //{
            //    await FlipMenuCanvasAsync();
            //}
        }

        private void MenuSelectAllButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                MenuTapGestureRecognizer_Tapped(null, null);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private async void MenuFlipButton_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (PlayingReplay)
                    return;
                await FlipMenuCanvasAsync();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
                MenuFlipButton.IsEnabled = true;
            }
        }

        /* Sets the count dialog's row to count; a zero count unselects the row */
        private void SetCountMenuItemCount(int count)
        {
            GHMenuItem mi = _countMenuItem;
            if (mi == null)
                return;
            mi.Count = count;
            if (MenuCanvas.SelectionHow == SelectionMode.Multiple)
            {
                mi.Selected = count != 0;
            }
            else if (MenuCanvas.SelectionHow == SelectionMode.Single && count == 0)
            {
                var menuItems = MenuCanvas.MenuItems;
                int selectionIndex = MenuCanvas.SelectionIndex;
                if (menuItems != null && selectionIndex >= 0 && selectionIndex < menuItems.Count && menuItems[selectionIndex] == mi)
                {
                    MenuCanvas.SelectionIndex = -1;
                    MenuOKButton.IsEnabled = false;
                }
            }
            MenuCanvas.InvalidateSurface();
        }

        private void MenuCountOkButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            MenuCountOkButton.IsEnabled = false;
            MenuCountCancelButton.IsEnabled = false;
            if (_countMenuItem != null)
            {
                if (MenuCountEntry.IsVisible)
                {
                    string str = MenuCountEntry.Text;
                    int value;
                    bool res = int.TryParse(str, out value);
                    if (res)
                    {
                        /* Below zero is zero, above the stack is All */
                        SetCountMenuItemCount(value < 0 ? 0 : value > _countMenuItem.MaxCount ? -1 : value);
                    }
                    else
                    {
                        MenuCountEntry.TextColor = GHColors.Red;
                        /* The rejected text is selected, so the next typing replaces it */
                        _menuCountInitialSelectionPending = true;
                        if (MenuCountEntry.IsFocused)
                            MenuCountEntry_Focused(MenuCountEntry, null);
                        else
                            MenuCountEntry.Focus();
                        MenuCountOkButton.IsEnabled = true;
                        MenuCountCancelButton.IsEnabled = true;
                        return;
                    }
                }
                else
                {
                    if (CountPicker.SelectedIndex >= 0 && CountPicker.SelectedIndex < _countPickList.Count)
                    {
                        //lock (MenuCanvas.MenuItemLock)
                        {
                            SetCountMenuItemCount(_countPickList[CountPicker.SelectedIndex].Number);
                        }
                    }
                }
            }
            if (MenuCountEntry.IsVisible)
                MenuCountEntry.Unfocus();
            if (CountPicker.IsVisible)
                CountPicker.Unfocus();
            _menuCountInitialSelectionPending = false;
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
        }

        private void MenuCountCancelButton_Clicked(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            MenuCountOkButton.IsEnabled = false;
            MenuCountCancelButton.IsEnabled = false;
            if (MenuCountEntry.IsVisible)
                MenuCountEntry.Unfocus();
            if (CountPicker.IsVisible)
                CountPicker.Unfocus();
            _menuCountInitialSelectionPending = false;
            MenuCountGrid.IsVisible = false;
            MenuCountEntry.IsEnabled = false;
        }

        private void MenuEntry_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_countMenuItem != null)
            {
                MenuCountEntry.TextColor = GHColors.White;
            }
        }

        private void MenuCountEntry_Completed(object sender, EventArgs e)
        {
            if (PlayingReplay)
                return;
            if (MenuCountGrid.IsVisible && MenuCountOkButton.IsEnabled && GHApp.PressOkOnEntryCompleted)
            {
                MenuCountOkButton_Clicked(sender, e);
            }
        }

        private void MenuCountEntry_Focused(object sender, FocusEventArgs e)
        {
            if (!_menuCountInitialSelectionPending)
                return;
            _menuCountInitialSelectionPending = false;
            int dialogSerial = _menuCountDialogSerial;
            /* Runs after the platform has placed the caret for the tap that focused the entry */
            Action apply = () =>
            {
                if (dialogSerial == _menuCountDialogSerial && MenuCountGrid.IsVisible && MenuCountEntry.IsVisible)
                    SelectMenuCountEntryText();
            };
#if GNH_MAUI
            if (Dispatcher == null || !Dispatcher.Dispatch(apply))
                apply();
#else
            Device.BeginInvokeOnMainThread(apply);
#endif
        }

        private void SelectMenuCountEntryText()
        {
            string text = MenuCountEntry.Text;
            int length = text == null ? 0 : text.Length;
            // WORKAROUND(WA-AVALONIA-0028): ACM's entry does not report caret moves back to the Entry
            MenuCountEntry.SelectionLength = 0;
            MenuCountEntry.CursorPosition = 0;
            MenuCountEntry.SelectionLength = length;
        }

        private void ResetMenuCanvasTouchState()
        {
            MenuTouchDictionary.Clear();
            _menuTouchMoved = false;
            _savedMenuSender = null;
            _savedMenuEventArgs = null;
            _touchWithinMenuDashboardToggle = false;
            _touchWithinMenuDashboardLogToggle = false;
        }

        private int _menuCountNumber = -1;
        /* The count entry's text is selected on its first focus after the dialog opens, so typing replaces it */
        private bool _menuCountInitialSelectionPending = false;
        /* Counts count dialog openings, so that a dispatched selection acts only on the dialog that queued it */
        private int _menuCountDialogSerial = 0;
    }
}
