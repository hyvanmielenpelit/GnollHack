using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using GnollHackX;
using SkiaSharp;

#if GNH_MAUI
using SkiaSharp.Views.Maui;

namespace GnollHackM
#else
using SkiaSharp.Views.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* Radial menu host: shows one GHRadialMenuState on RadialCanvas, translates controller buttons, sticks, keys,
       mouse and touch into its inputs and plays its sounds. TickRadialMenu, called from the gamepad frame tick on
       every frame, advances the animation, repaints, hides the canvas after the fade and closes the menu when the
       page or the window loses the player. Everything runs on the UI thread. */
    public partial class GamePage
    {
        private const float RadialTapSlopDips = 12f;            /* a touch that moves farther is a drag */
        private const int RadialWheelNotch = 120;               /* wheel units per page */
        private const double RadialWheelIdleSeconds = 0.3;      /* the first wheel event after this pages at once */
        private const float GamepadHintFontSizeDips = 14f;      /* the hint strip's label size */
        private const float GamepadHintMaxWidthShare = 0.9f;    /* of the canvas width, backing included */
        private const float GamepadHintExtraHeightDips = 2f;    /* above the backing */

        /* The hint canvas's height at a Hint Size: LayoutRowWithin makes at most two lines and never enlarges the font */
        private static float GetGamepadHintCanvasHeightDips(float hintScale)
        {
            float fontSize = GamepadHintFontSizeDips * hintScale;
            return (float)Math.Ceiling(2f * fontSize * GHGamepadHintRenderer.LineHeightOfFont
                + 2f * GHGamepadHintRenderer.GetBackingPadY(fontSize)) + GamepadHintExtraHeightDips;
        }

        /* Hint Size as the hint canvas was last sized for it, 0 before that, and that height; UI thread only */
        private float _gamepadHintScaleApplied = 0f;
        private float _gamepadHintCanvasHeightDips = 0f;

        private readonly GHRadialMenuState _radialState = new GHRadialMenuState();
        private GHRadialMenuRenderer _radialRenderer;
        private bool _radialCanvasShown;
        private long _radialTouchId = -1;
        private SKPoint _radialTouchStart;
        private bool _radialTouchDragged;
        private bool _radialHasPointerLocation;
        private SKPoint _radialPointerLocation;
        private int _radialWheelAccumulator;
        private long _radialLastWheelTicks;

        /* The orb toggle icons; separate from the map's paints, which may paint on another thread */
        private readonly SKPaint _radialOrbPaint = new SKPaint();
        private readonly SKPaint _radialOrbLayerPaint = new SKPaint();
        private readonly GHSkiaFontPaint _radialOrbTextPaint = new GHSkiaFontPaint();
        /* The glyph tiles of radial items; separate from the map's glyph image source for the same reason */
        private readonly GlyphImageSource _radialGlyphImageSource = new GlyphImageSource();

        /* False from the moment of confirm or cancel, while the closing fade may still show */
        public bool IsRadialMenuOpen { get { return _radialState.IsOpen; } }

        public void OpenRadialMenu(GHRadialMenuDefinition def)
        {
            if (def == null || !CanOpenRadialMenu())
                return;
            if (EnsureRadialRenderer() == null)
                return;

            long now = Stopwatch.GetTimestamp();
            if (_radialState.IsOpen)
                _radialState.Close(GHRadialCloseReason.Superseded, now);
            if (!_radialState.Open(def, now))
            {
                SyncRadialCanvas();
                return;
            }

            ResetRadialPointerState();
            _radialCanvasShown = true;
            RadialCanvas.IsVisible = true;
            RadialCanvas.InputTransparent = false;
            AppUtils.PlayMenuSelectSound();
            InvalidateRadialCanvas();
        }

        /* PageHidden, Deactivated and GameEnded hide at once; the other reasons fade out */
        public void DismissRadialMenu(GHRadialCloseReason reason)
        {
            if (!_radialState.IsOpen)
                return;
            bool immediate = reason == GHRadialCloseReason.PageHidden || reason == GHRadialCloseReason.Deactivated
                || reason == GHRadialCloseReason.GameEnded;
            try
            {
                _radialState.Close(reason, Stopwatch.GetTimestamp(), immediate);
            }
            finally
            {
                SyncRadialCanvas();
            }
        }

        /* Acts on Pressed, and on Repeat for D-pad Left and Right; every other event is swallowed, except the release
           of the opener of a radial that confirms on it, where a cancelled release leaves the prompt under the radial
           unanswered. The direction radial's D-pad, R1, L1 and Y go to TryHandleGamepadDirectionRadialButton; elsewhere
           Y is the definition's item action, or else goes to its Quick page, X switches sets in a radial with set tabs and
           returns to the context page in the Actions radial, and L2 and R2 jump to the first and last jump pages in a
           radial that sets them.
           Menu closes the radial and returns false, so that the caller opens the game menu; in a Spells radial it shows
           the same menu as the list instead. */
        public bool HandleRadialGamepadButton(GHGamepadButtonEvent e)
        {
            if (!_radialState.IsOpen)
                return false;
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            bool repeat = e.Kind == GHGamepadButtonEventKind.Repeat;
            GHRadialMenuDefinition def = _radialState.Definition;
            GHGamepadButton opener = GetRadialOpenerButton(def);
            if (def != null && def.ReleaseConfirms && e.Kind == GHGamepadButtonEventKind.Released && e.Button == opener)
            {
                if (e.IsCancelled)
                    DismissRadialMenu(GHRadialCloseReason.Superseded);
                else
                    ApplyRadialInput(GHRadialInput.OpenerReleased);
                return true;
            }
            if (IsGamepadDirectionRadial(def) && TryHandleGamepadDirectionRadialButton(e))
                return true;
            if (!pressed && !repeat)
                return true;

            bool isActionsMenu = opener == GHGamepadButton.L3;
            bool hasSetTabs = def != null && def.HasSetTabs;
            bool hasItemAction = def != null && def.OnItemAction != null;
            bool hasInput = false;
            GHRadialInput input = GHRadialInput.Confirm;
            switch (e.Button)
            {
            case GHGamepadButton.A:
                hasInput = pressed;
                input = GHRadialInput.Confirm;
                break;
            case GHGamepadButton.B:
                hasInput = pressed;
                input = GHRadialInput.Cancel;
                break;
            case GHGamepadButton.X:
                hasInput = pressed && (isActionsMenu || hasSetTabs);
                input = GHRadialInput.SwitchSet;
                break;
            case GHGamepadButton.Y:
                /* The definition's item action, else its Quick page */
                if (hasItemAction && def.ItemActionButton == GHGamepadButton.Y)
                {
                    hasInput = pressed;
                    input = GHRadialInput.ItemAction;
                }
                else
                {
                    hasInput = pressed && def != null && def.QuickPageIndex >= 0 && def.QuickPageButton == GHGamepadButton.Y;
                    input = GHRadialInput.JumpToQuickPage;
                }
                break;
            case GHGamepadButton.LB:
                /* The shoulder that opened a Quick radial closes it; elsewhere the shoulders page */
                hasInput = pressed;
                input = e.Button == opener ? GHRadialInput.OpenerPressed : GHRadialInput.PrevPage;
                break;
            case GHGamepadButton.RB:
                hasInput = pressed;
                input = e.Button == opener ? GHRadialInput.OpenerPressed : GHRadialInput.NextPage;
                break;
            case GHGamepadButton.L3:
            case GHGamepadButton.R3:
                /* The button that opened the radial closes it */
                hasInput = pressed && e.Button == opener;
                input = GHRadialInput.OpenerPressed;
                break;
            case GHGamepadButton.LT:
            case GHGamepadButton.RT:
                /* The opener closes the radial; otherwise L2 and R2 jump to the definition's first and last jump pages */
                if (e.Button == opener)
                {
                    hasInput = pressed;
                    input = GHRadialInput.OpenerPressed;
                }
                else
                {
                    bool first = e.Button == GHGamepadButton.LT;
                    int jump = def == null ? -1 : first ? def.FirstJumpPageIndex : def.LastJumpPageIndex;
                    hasInput = pressed && jump >= 0;
                    input = first ? GHRadialInput.JumpToFirstPage : GHRadialInput.JumpToLastPage;
                }
                break;
            case GHGamepadButton.DPadLeft:
                hasInput = true;
                input = GHRadialInput.StepCounterClockwise;
                break;
            case GHGamepadButton.DPadRight:
                hasInput = true;
                input = GHRadialInput.StepClockwise;
                break;
            case GHGamepadButton.DPadUp:
                hasInput = pressed;
                input = GHRadialInput.JumpNorth;
                break;
            case GHGamepadButton.DPadDown:
                hasInput = pressed;
                input = GHRadialInput.JumpSouth;
                break;
            case GHGamepadButton.Menu:
                if (pressed)
                {
                    /* A Spells radial's menu, still waiting for an answer, shows as the list */
                    bool spellRadial = IsGamepadSpellRadial(def);
                    DismissRadialMenu(GHRadialCloseReason.Superseded);
                    return spellRadial;
                }
                break;
            default:
                /* View and the back grips are swallowed */
                break;
            }
            if (hasInput)
                ApplyRadialInput(input);
            return true;
        }

        /* The stick pushed further selects; the owning stick wins a tie */
        public void UpdateRadialSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            if (!_radialState.IsOpen)
                return;
            GHRadialMenuDefinition def = _radialState.Definition;
            /* The direction radial's R1 locks the stick to the diagonals, as the Facing style's R1 does */
            _radialState.SetDiagonalLock(IsGamepadDirectionRadial(def) && _gamepadDirectionRadialPad.ShoulderHeld,
                GHConstants.GamepadDiagonalLockAxisDeadDegrees, GHConstants.GamepadSectorHysteresisDegrees);
            bool owningRight = def != null && def.OwningStick == 1;
            bool useRight = sticks.RightMagnitude > sticks.LeftMagnitude
                || (sticks.RightMagnitude == sticks.LeftMagnitude && owningRight);
            GHRadialApplyResult res = useRight
                ? _radialState.UpdateStick(sticks.RightX, sticks.RightY, dtSeconds)
                : _radialState.UpdateStick(sticks.LeftX, sticks.LeftY, dtSeconds);
            PlayRadialSounds(res, Stopwatch.GetTimestamp());
        }

        /* Runs inside the Avalonia frame callback, so every radial repaint happens here */
        public void TickRadialMenu()
        {
            ExpireGamepadSpellRadialMemory();
            if (!_radialState.IsVisible)
            {
                if (_radialCanvasShown)
                    HideRadialCanvas();
                return;
            }

            if (_radialState.IsOpen)
            {
                if (CanvasViewsShutDown || !IsGameOn)
                    DismissRadialMenu(GHRadialCloseReason.GameEnded);
                else if (!GHApp.IsPageOnTopOfModalNavigationStack(this))
                    DismissRadialMenu(GHRadialCloseReason.PageHidden);
                else if (!GHGamepadService.IsWindowActive)
                    DismissRadialMenu(GHRadialCloseReason.Deactivated);
                else if (IsGamepadDirectionRadial(_radialState.Definition) && !_radialState.Definition.ReleaseConfirms && !GHGamepadService.IsActive)
                    DismissRadialMenu(GHRadialCloseReason.Superseded); /* Touch, the mouse or a key: the prompt's arrows return */
                else if (IsGamepadSpellRadial(_radialState.Definition) && !GHGamepadService.IsActive)
                    DismissRadialMenu(GHRadialCloseReason.Superseded); /* Touch, the mouse or a key: the same menu shows as the list */
                else
                    NoteGamepadSpellRadialPage();
            }

            _radialState.Tick(Stopwatch.GetTimestamp());
            if (!_radialState.IsVisible)
            {
                HideRadialCanvas();
                return;
            }
            if (_radialState.NeedsFrame)
                InvalidateRadialCanvas();
        }

        /* Resets the state without callbacks and frees the radial and hint strip renderers, when the canvases shut down */
        public void ShutDownRadial()
        {
            _radialState.Reset();
            _radialTouchId = -1;
            Interlocked.Exchange(ref _gamepadDirectionRadialShown, 0);
            GHRadialMenuRenderer renderer = _radialRenderer;
            _radialRenderer = null;
            if (renderer != null)
                renderer.Dispose();
            GHGamepadHintRenderer hintRenderer = _gamepadHintRenderer;
            _gamepadHintRenderer = null;
            if (hintRenderer != null)
                hintRenderer.Dispose();
            if (_radialCanvasShown)
            {
                _radialCanvasShown = false;
                RadialCanvas.InputTransparent = true;
                RadialCanvas.IsVisible = false;
            }
        }

        /* Game on, no replay, the page on top and no other overlay or dialog showing */
        private bool CanOpenRadialMenu()
        {
            return GHApp.CurrentGHGame != null && IsGameOn && !PlayingReplay && !CanvasViewsShutDown && !GHApp.PushingModalPage
                && GHApp.IsPageOnTopOfModalNavigationStack(this)
                && !LoadingGrid.IsVisible && !MenuGrid.IsVisible && !TextGrid.IsVisible && !YnGrid.IsVisible
                && !GetLineGrid.IsVisible && !PopupGrid.IsVisible && !MoreCommandsGrid.IsVisible && !TipView.IsVisible;
        }

        /* Requests that replace the map's input with a dialog, a page or the end of the game */
        private static bool ClosesRadialMenu(GHRequestType requestType)
        {
            switch (requestType)
            {
            case GHRequestType.ShowYnResponses:
            case GHRequestType.ShowDirections:
            case GHRequestType.GetLine:
            case GHRequestType.AskName:
            case GHRequestType.ShowMenuPage:
            case GHRequestType.ShowOutRipPage:
            case GHRequestType.DisplayWindowView:
            case GHRequestType.DisplayPopupText:
            case GHRequestType.ReturnToMainMenu:
            case GHRequestType.RestartGame:
            case GHRequestType.RestartReplay:
            case GHRequestType.RestartGameAfterPageDestruction:
                return true;
            default:
                return false;
            }
        }

        private static bool IsGamepadDirectionRadial(GHRadialMenuDefinition def)
        {
            return def != null && def.MenuId == "DIR";
        }

        private static GHGamepadButton GetRadialOpenerButton(GHRadialMenuDefinition def)
        {
            if (def == null)
                return GHGamepadButton.L3;
            if (def.OpenerButton != GHGamepadButton.Count)
                return def.OpenerButton;
            if (def.ReleaseConfirms)
                return def.ConfirmButton;
            if (IsGamepadDirectionRadial(def))
                return GHGamepadButton.Count;   /* no button closes it, since aiming hard can click a stick */
            if (def.MenuId == "R3")
                return GHGamepadButton.R3;
            if (def.MenuId == "L3")
                return GHGamepadButton.L3;
            if (def.MenuId == "LT")
                return GHGamepadButton.LB;  /* Left Quick: R1, then L1 */
            if (def.MenuId == "RT")
                return GHGamepadButton.RB;  /* Right Quick: L1, then R1 */
            return def.OwningStick == 1 ? GHGamepadButton.R3 : GHGamepadButton.L3;
        }

        private GHRadialMenuRenderer EnsureRadialRenderer()
        {
            if (CanvasViewsShutDown)
                return null;
            if (_radialRenderer == null)
            {
                GHRadialMenuRenderer renderer = new GHRadialMenuRenderer();
                renderer.IconLookup = p => GHApp.GetCachedImageSourceBitmap(p, true);
                renderer.CustomIconDrawer = DrawRadialOrbIcon;
                renderer.TitleTypeface = GHApp.ImmortalTypeface;
                renderer.LabelTypeface = GHApp.LatoRegular;
                renderer.BoldTypeface = GHApp.LatoBold;
                renderer.DescriptionTypeface = GHApp.UnderwoodTypeface;
                renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
                renderer.ShowKeyboardShortcuts = GHApp.ShowKeyboardShortcuts;
                renderer.SymbolLookup = GHApp.GetSpecialSymbol;
                renderer.NhColorLookup = c => UIUtils.NHColor2SKColor(c, 0);
                _radialRenderer = renderer;
            }
            return _radialRenderer;
        }

        /* The Max Hit Points and Max Mana toggles show their orb as the map draws it, with the maximum always shown;
           an item with a Glyph shows its tile, grayed when disabled */
        private bool DrawRadialOrbIcon(SKCanvas canvas, GHRadialItem item, SKRect dest, bool enabled, bool highlighted)
        {
            bool mana;
            if (item.Id == GamepadMaxHitPointsToggleId)
                mana = false;
            else if (item.Id == GamepadMaxManaToggleId)
                mana = true;
            else
                return item.Glyph > 0 && DrawRadialGlyphIcon(canvas, item, dest, enabled, highlighted);

            string val = "", maxval = "";
            float fill = 0.0f;
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                lock (curGame.StatusFieldLock)
                {
                    GetOrbValues(curGame.StatusFields, mana, out val, out maxval, out fill);
                }
            }

            int saveCount = -1;
            if (!enabled)
            {
                _radialOrbLayerPaint.ColorFilter = UIUtils.GrayedColorFilter;
                saveCount = canvas.SaveLayer(dest, _radialOrbLayerPaint);
            }
            DrawOrb(canvas, _radialOrbPaint, _radialOrbTextPaint, dest, mana ? SKColors.Blue : SKColors.Red, val, maxval, fill, true, highlighted && enabled, default(OrbEffects));
            if (saveCount >= 0)
                canvas.RestoreToCount(saveCount);
            return true;
        }

        /* The item's glyph tile, scaled to fit dest and centered in it; false when the glyph cannot be drawn */
        private bool DrawRadialGlyphIcon(SKCanvas canvas, GHRadialItem item, SKRect dest, bool enabled, bool highlighted)
        {
            int glyph = item.Glyph;
            if (glyph <= 0 || glyph == GHApp.NoGlyph || glyph >= GHApp.NumberOfGlyphs || GHApp.Glyph2Tile == null || GHApp.GlyphTileFlags == null)
                return false;

            GlyphImageSource gis = _radialGlyphImageSource;
            gis.ReferenceGamePage = this;
            gis.UseUpperSide = GetRadialGlyphUpperSide(item);
            gis.AutoSize = true;
            gis.ObjData = null;
            gis.Grayed = !enabled;
            gis.Glyph = glyph;
            gis.DoAutoSize();
            if (gis.Width <= 0 || gis.Height <= 0)
                return false;

            float scale = Math.Min(dest.Width / gis.Width, dest.Height / gis.Height);
            float width = scale * gis.Width;
            float height = scale * gis.Height;
            canvas.Save();
            try
            {
                canvas.Translate(dest.MidX - width / 2, dest.MidY - height / 2);
                canvas.Scale(scale);
                gis.DrawOnCanvas(canvas, false, highlighted && enabled, true, GHApp.FixRects, false);
            }
            finally
            {
                canvas.Restore();
            }
            return true;
        }

        private void ResetRadialPointerState()
        {
            _radialTouchId = -1;
            _radialTouchDragged = false;
            _radialHasPointerLocation = false;
            _radialWheelAccumulator = 0;
            _radialLastWheelTicks = 0;
        }

        /* Input stops reaching the canvas at the logical close; the canvas hides when the fade ends */
        private void SyncRadialCanvas()
        {
            if (!_radialState.IsVisible)
            {
                HideRadialCanvas();
                return;
            }
            if (!_radialState.IsOpen && _radialCanvasShown && !RadialCanvas.InputTransparent)
                RadialCanvas.InputTransparent = true;
        }

        private void HideRadialCanvas()
        {
            _radialTouchId = -1;
            Interlocked.Exchange(ref _gamepadDirectionRadialShown, 0);
            if (!_radialCanvasShown)
                return;
            _radialCanvasShown = false;
            RadialCanvas.InputTransparent = true;
            RadialCanvas.IsVisible = false;
        }

        private void InvalidateRadialCanvas()
        {
            if (!_radialCanvasShown || CanvasViewsShutDown)
                return;
            // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
            RadialCanvas.InvalidateSurface();
        }

        private void ApplyRadialInput(GHRadialInput input)
        {
            long now = Stopwatch.GetTimestamp();
            GHRadialApplyResult res;
            try
            {
                res = _radialState.Apply(input, now);
            }
            finally
            {
                SyncRadialCanvas();
            }
            PlayRadialSounds(res, now);
        }

        /* Confirm after OnActivate unless the item plays its own; Menu Select on paging; a throttled quiet tick on
           highlight changes; silence on cancel and on refused confirms */
        private void PlayRadialSounds(GHRadialApplyResult res, long now)
        {
            if (res.Has(GHRadialEffects.Activated))
            {
                if (res.Item != null && !res.Item.PlaysOwnSound)
                    AppUtils.PlayButtonClickedSound();
            }
            else if (res.Has(GHRadialEffects.PageChanged))
            {
                AppUtils.PlayMenuSelectSound();
            }
            else if (res.Has(GHRadialEffects.HighlightChanged))
            {
                if (_radialState.TryClaimHighlightSound(now))
                    AppUtils.PlayRadialHighlightSound();
            }
        }

        /* Escape closes, Enter or Space confirms, Left and Right step, Up and Down jump, Page Up and Page Down page;
           other keys do nothing while the radial is open */
        private void HandleRadialSpecialKey(GHSpecialKey key)
        {
            if (!_radialState.IsOpen)
                return;
            switch (key)
            {
            case GHSpecialKey.Escape:
                ApplyRadialInput(GHRadialInput.Cancel);
                break;
            case GHSpecialKey.Enter:
            case GHSpecialKey.Space:
                ApplyRadialInput(GHRadialInput.Confirm);
                break;
            case GHSpecialKey.Left:
                ApplyRadialInput(GHRadialInput.StepCounterClockwise);
                break;
            case GHSpecialKey.Right:
                ApplyRadialInput(GHRadialInput.StepClockwise);
                break;
            case GHSpecialKey.Up:
                ApplyRadialInput(GHRadialInput.JumpNorth);
                break;
            case GHSpecialKey.Down:
                ApplyRadialInput(GHRadialInput.JumpSouth);
                break;
            case GHSpecialKey.PageUp:
                ApplyRadialInput(GHRadialInput.PrevPage);
                break;
            case GHSpecialKey.PageDown:
                ApplyRadialInput(GHRadialInput.NextPage);
                break;
            default:
                break;
            }
        }

        /* Canvas pixels per device-independent pixel */
        private float GetRadialDipScale(int canvasPixelWidth)
        {
            double width = RadialCanvas.ThreadSafeWidth;
            if (width > 0 && canvasPixelWidth > 0)
                return (float)(canvasPixelWidth / width);
            float density = GHApp.DisplayDensity;
            return density > 0 ? density : 1.0f;
        }

        private bool IsRadialRingPoint(float x, float y)
        {
            GHRadialGeometry g = _radialState.Geometry;
            if (!g.IsValid)
                return false;
            float r;
            double a;
            return g.HitTest(x, y, out r, out a) == GHRadialHitZone.Ring;
        }

        private GHGamepadHintRenderer EnsureGamepadHintRenderer()
        {
            if (CanvasViewsShutDown)
                return null;
            if (_gamepadHintRenderer == null)
            {
                GHGamepadHintRenderer renderer = new GHGamepadHintRenderer();
                renderer.LabelTypeface = GHApp.LatoRegular;
                renderer.BoldTypeface = GHApp.LatoBold;
                renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
                _gamepadHintRenderer = renderer;
            }
            return _gamepadHintRenderer;
        }

        /* The gamepad hint strip, painted on the UI thread: the row is centered horizontally, at most
           GamepadHintMaxWidthShare of the width with its backing, and wraps onto a second line. Its backing box
           is centered on _gamepadHintRowCenterDips above the canvas bottom, kept inside the canvas below the
           extra height; 0 anchors it to the bottom. The canvas height follows Hint Size only, so a new row is only
           a repaint. A row too wide at the Hint Size shrinks back toward the 100% size. */
        private void GamepadHintCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            List<GHGamepadHint> hints = _gamepadHints;
            if (hints.Count == 0 || CanvasViewsShutDown)
                return;
            GHGamepadHintRenderer renderer = EnsureGamepadHintRenderer();
            if (renderer == null)
                return;

            int pixelWidth = e.Info.Width;
            int pixelHeight = e.Info.Height;
            double dipWidth = GamepadHintCanvas.Width;
            float scale;
            if (dipWidth > 0 && pixelWidth > 0)
                scale = (float)(pixelWidth / dipWidth);
            else
                scale = GHApp.DisplayDensity > 0 ? GHApp.DisplayDensity : 1.0f;

            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            float hintScale = _gamepadHintScaleApplied > 0f ? _gamepadHintScaleApplied : 1f;
            float baseFontSize = GamepadHintFontSizeDips * scale;
            float fontSize = baseFontSize * hintScale;
            float maxWidth = pixelWidth * GamepadHintMaxWidthShare - 2f * fontSize * GHGamepadHintRenderer.BackingPadOfFont;
            renderer.LayoutRowWithin(hints, _gamepadHintStyle, fontSize, baseFontSize, maxWidth, 2);
            if (renderer.LineCount == 0)
                return;

            float padY = renderer.BackingPadY;
            float boxHeight = renderer.RowHeight + 2f * padY;
            float areaHeight = pixelHeight - GamepadHintExtraHeightDips * scale;
            float boxBottom = Math.Min(_gamepadHintRowCenterDips * scale - boxHeight * 0.5f, areaHeight - boxHeight);
            boxBottom = Math.Max(0f, boxBottom);
            renderer.DrawRow(canvas, hints, _gamepadHintStyle, pixelWidth * 0.5f, pixelHeight - boxBottom - padY, 1.0f, true);
        }

        private void RadialCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            GHRadialMenuRenderer renderer = _radialRenderer;
            if (renderer == null || CanvasViewsShutDown)
            {
                canvas.Clear(SKColors.Transparent);
                return;
            }
            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            renderer.ShowKeyboardShortcuts = GHApp.ShowKeyboardShortcuts;
            renderer.HintScale = GHApp.GamepadHintScale;
            renderer.Paint(canvas, e.Info, _radialState, GetRadialDipScale(e.Info.Width));
        }

        /* A tap or left click activates a slot, pages on a chip or dot and closes on the hub or outside; a drag
           highlights under the finger and activates only when released on the ring; a right click closes */
        private void RadialCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            if (e == null)
                return;
            if (!_radialState.IsOpen)
            {
                _radialTouchId = -1;
                return;
            }
            if (e.ActionType == SKTouchAction.WheelChanged)
                return; /* RadialCanvas_MouseWheel pages */

            e.Handled = true;
            long now = Stopwatch.GetTimestamp();
            float x = e.Location.X;
            float y = e.Location.Y;
            switch (e.ActionType)
            {
            case SKTouchAction.Pressed:
                if (e.MouseButton == SKMouseButton.Right)
                {
                    _radialTouchId = -1;
                    ApplyRadialInput(GHRadialInput.Cancel);
                    break;
                }
                if (e.MouseButton == SKMouseButton.Middle)
                    break;
                _radialTouchId = e.Id;
                _radialTouchStart = e.Location;
                _radialTouchDragged = false;
                PlayRadialSounds(_radialState.PointerMove(x, y), now);
                break;
            case SKTouchAction.Moved:
                if (e.Id != _radialTouchId || !e.InContact)
                    break;
                if (!_radialTouchDragged)
                {
                    float slop = RadialTapSlopDips * GetRadialDipScale((int)_radialState.Geometry.Width);
                    float dx = x - _radialTouchStart.X;
                    float dy = y - _radialTouchStart.Y;
                    if (dx * dx + dy * dy > slop * slop)
                        _radialTouchDragged = true;
                }
                if (_radialTouchDragged)
                    PlayRadialSounds(_radialState.PointerMove(x, y), now);
                break;
            case SKTouchAction.Released:
                if (e.Id != _radialTouchId)
                    break;
                _radialTouchId = -1;
                if (!_radialTouchDragged || IsRadialRingPoint(x, y))
                {
                    GHRadialApplyResult res;
                    try
                    {
                        res = _radialState.PointerPress(x, y, now);
                    }
                    finally
                    {
                        SyncRadialCanvas();
                    }
                    PlayRadialSounds(res, now);
                }
                break;
            case SKTouchAction.Cancelled:
                if (e.Id == _radialTouchId)
                    _radialTouchId = -1;
                break;
            default:
                break;
            }
        }

        /* Forward pages back, backward pages forward, one page per notch */
        private void RadialCanvas_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (e == null || e.MouseWheelDelta == 0 || !_radialState.IsOpen)
                return;
            long now = Stopwatch.GetTimestamp();
            int delta = e.MouseWheelDelta;
            bool idle = _radialLastWheelTicks == 0 || now - _radialLastWheelTicks > (long)(RadialWheelIdleSeconds * Stopwatch.Frequency);
            _radialLastWheelTicks = now;
            if (idle || (_radialWheelAccumulator != 0 && Math.Sign(delta) != Math.Sign(_radialWheelAccumulator)))
                _radialWheelAccumulator = Math.Abs(delta) < RadialWheelNotch ? Math.Sign(delta) * RadialWheelNotch : delta;
            else
                _radialWheelAccumulator += delta;

            int steps = 0;
            while (_radialWheelAccumulator >= RadialWheelNotch)
            {
                steps--;
                _radialWheelAccumulator -= RadialWheelNotch;
            }
            while (_radialWheelAccumulator <= -RadialWheelNotch)
            {
                steps++;
                _radialWheelAccumulator += RadialWheelNotch;
            }
            if (steps != 0)
                PlayRadialSounds(_radialState.PointerWheel(steps, now), now);
        }

        /* Hover highlights; the first event after opening only records the position, so that a mouse resting
           over the ring does not preselect a slot */
        private void RadialCanvas_MousePointer(object sender, SKTouchEventArgs e)
        {
            if (e == null)
                return;
            SKPoint p = e.Location;
            bool moved = _radialHasPointerLocation && p != _radialPointerLocation;
            _radialHasPointerLocation = true;
            _radialPointerLocation = p;
            if (!_radialState.IsOpen || e.ActionType != SKTouchAction.Moved || !moved)
                return;
            PlayRadialSounds(_radialState.PointerMove(p.X, p.Y), Stopwatch.GetTimestamp());
        }
    }
}
