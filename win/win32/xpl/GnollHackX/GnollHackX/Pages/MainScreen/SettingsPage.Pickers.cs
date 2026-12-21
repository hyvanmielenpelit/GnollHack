using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using GnollHackX;
using SkiaSharp;

#if GNH_MAUI
using SkiaSharp.Views.Maui;
using Picker = Microsoft.Maui.Controls.Picker;

namespace GnollHackM
#else
using SkiaSharp.Views.Forms;
using Xamarin.Forms;
using GnollHackX.Controls;
using Picker = Xamarin.Forms.Picker;

namespace GnollHackX.Pages.MainScreen
#endif
{
    /* A on a picker with the controller: a radial for commands, which have icons, on PickerRadialCanvas, eight per page;
       a scrolling list popup for a plain list of GamepadPickerListMinItems or more; nothing for a shorter list, which A
       steps. The same list popup shows the recent quick engrave texts. Everything runs on the UI thread. */
    public partial class SettingsPage : IGHGamepadFrameTickPage
    {
        private const int GamepadPickerListMinItems = 2;
        private const double PickerListRowHeight = 36.0;
        private const double PickerListMaxVisibleRows = 8.5;        /* half a row shows at an edge, so a longer list plainly scrolls */
        private const double PickerListVerticalMargin = 140.0;      /* of the page, for the caption, frame and padding */
        private const double PickerListCloseButtonHeight = 60.0;    /* the button, its margin and the spacing above it */
        private const double PickerListHintRowHeight = 40.0;        /* PickerListHintCanvas's XAML height, at 100% */
        private const float PickerListHintFontSize = 13f;
        private const int PickerListHintMinimumCount = 2;
        private const double PickerListRemoveWidth = 44.0;          /* the remove target at a row's end */
        private const int PickerListLayoutWaitMilliseconds = 40;
        private const int PickerListMaxLayoutWaits = 10;
        private const float PickerRadialTapSlopDips = 12f;          /* a touch that moves farther is a drag */

        private readonly GHRadialMenuState _pickerRadialState = new GHRadialMenuState();
        private GHRadialMenuRenderer _pickerRadialRenderer;
        private bool _pickerRadialCanvasShown;
        private long _pickerRadialTouchId = -1;
        private SKPoint _pickerRadialTouchStart;
        private bool _pickerRadialTouchDragged;
        private GHGamepadPageNavigator.Layer _pickerListLayer;

        /* The controller hints at the bottom of the screen while the list popup is open */
        private readonly List<GHGamepadHint> _pickerListHints = new List<GHGamepadHint>();
        private readonly List<GHGamepadHint> _pickerListPaintHints = new List<GHGamepadHint>();
        private GHGamepadHintRenderer _pickerListHintRenderer;
        private bool _pickerListHintsSubscribed;

        /* Buttons held while a selector was open; their later events do not reach the page once it closes */
        private readonly bool[] _gamepadPickerHeld = new bool[(int)GHGamepadButton.Count];
        /* After a selector closes, a stick waits for the center before it acts on the page again */
        private bool _gamepadPickerLeftStickDisarmed;
        private bool _gamepadPickerRightStickDisarmed;

        /* False lets A step the picker */
        private bool OpenGamepadPickerSelector(Picker picker, Label label)
        {
            string title = label?.Text?.Trim();
            IList<SelectableShortcutButton> commands = picker.ItemsSource as IList<SelectableShortcutButton>;
            if (commands != null && commands.Count > 0)
            {
                OpenPickerRadial(picker, commands, title);
                return true;
            }
            if (picker.Items.Count >= GamepadPickerListMinItems)
            {
                OpenPickerList(picker, title);
                return true;
            }
            return false;
        }

        /* From InitializeGamepadNavigation */
        private void InitializePickerListNavigation()
        {
            _pickerListLayer = _gamepadNavigator.AddOverlay(() => PickerListGrid.IsVisible);
            _pickerListLayer.ScrollView = PickerListScrollView;
            _pickerListLayer.ScrollsContent = true;
            _pickerListLayer.Back = () =>
            {
                ClosePickerList();
                return true;
            };
            PickerListGrid.PropertyChanged += GamepadOverlay_PropertyChanged;
        }

        /* A row of the list popup. Remove, when set, adds a remove target at the row's end and makes X remove too. */
        private sealed class SettingsListRow
        {
            public string Text;
            public bool IsCurrent;
            public bool IsAction;       /* an action rather than a value, in red */
            public string FontFamily;   /* null for Underwood */
            public Action Choose;
            public Action Remove;
        }

        private void OpenPickerList(Picker picker, string title)
        {
            List<SettingsListRow> rows = new List<SettingsListRow>();
            int count = picker.Items.Count;
            int i;
            for (i = 0; i < count; i++)
            {
                int index = i;
                SettingsListRow row = new SettingsListRow();
                row.Text = picker.Items[i];
                row.IsCurrent = i == picker.SelectedIndex;
                row.Choose = () => ChoosePickerListItem(picker, index);
                rows.Add(row);
            }
            OpenSettingsList(title, rows, false, false, -1);
        }

        /* The first focus is on the row at focusIndex, else on the current row, else on the first. An open list is
           rebuilt in place. canRemove adds X to the controller hints; showClose shows the Close button, for a list
           that touch and mouse open too. */
        private void OpenSettingsList(string title, IList<SettingsListRow> rows, bool canRemove, bool showClose, int focusIndex)
        {
            bool wasOpen = PickerListGrid.IsVisible;
            _pickerListLayer.Clear();
            PickerListLayout.Children.Clear();
#if GNH_AVALONIA
            _pickerListPressedRow = null;
#endif
            View currentRow = null;
            View focusRow = null;
            int i;
            for (i = 0; i < rows.Count; i++)
            {
                View row = CreateSettingsListRow(rows[i]);
                PickerListLayout.Children.Add(row);
                if (rows[i].IsCurrent && currentRow == null)
                    currentRow = row;
                if (i == focusIndex)
                    focusRow = row;
            }
            PickerListCloseButton.IsVisible = showClose;
            if (showClose)
                _pickerListLayer.AddButton(PickerListCloseButton);
            View initialRow = focusRow ?? currentRow;

            PickerListCaption.Text = title ?? "";
            _pickerListHints.Clear();
            _pickerListHints.Add(new GHGamepadHint(GHGamepadButton.A, "Select", false));
            if (canRemove)
                _pickerListHints.Add(new GHGamepadHint(GHGamepadButton.X, "Remove", false));
            _pickerListHints.Add(new GHGamepadHint(GHGamepadButton.B, "Close", false));
            if (!_pickerListHintsSubscribed)
            {
                GHGamepadService.StateChanged += PickerListGamepadService_StateChanged;
                _pickerListHintsSubscribed = true;
            }
            RefreshPickerListHints();
            double scale = AppliedScreenScale;
            double rowPitch = PickerListRowHeight * scale + PickerListLayout.Spacing;
            /* The frame is centered, so the hint strip's height stays free at both ends */
            double margin = (PickerListVerticalMargin + (showClose ? PickerListCloseButtonHeight : 0.0)) * scale
                + (PickerListHintCanvas.IsVisible ? 2.0 * PickerListHintCanvas.HeightRequest : 0.0);
            double available = RootGrid.Height > margin ? RootGrid.Height - margin : PickerListRowHeight * scale;
            PickerListScrollView.HeightRequest = Math.Min(available, Math.Min(rows.Count, PickerListMaxVisibleRows) * rowPitch);
            _pickerListLayer.SetInitialFocus(initialRow);
            if (wasOpen)
            {
                _pickerListLayer.FocusInitial();
                _gamepadNavigator.RefreshVisuals();
            }
            else
            {
                PickerListGrid.IsVisible = true;
                AppUtils.PlayMenuSelectSound();
            }
            if (initialRow != null)
                ScrollPickerListAfterLayout(initialRow);
        }

        private View CreateSettingsListRow(SettingsListRow item)
        {
            Grid row = new Grid();
            row.HeightRequest = PickerListRowHeight;
            row.ColumnSpacing = 0;
            row.BackgroundColor = GHColors.Transparent;

            Grid chooseArea = new Grid();
            chooseArea.BackgroundColor = GHColors.Transparent;  /* hit-tested across the area, not only on its text */
            if (item.IsCurrent)
            {
                Label marker = new Label();
                marker.Text = ((char)0x2022).ToString();
                marker.FontFamily = "LatoRegular";
                marker.FontSize = 17;
                marker.TextColor = GHColors.LightGreen;
                marker.HorizontalOptions = LayoutOptions.Start;
                marker.VerticalOptions = LayoutOptions.Center;
                marker.Margin = new Thickness(8, 0, 0, 0);
                chooseArea.Children.Add(marker);
            }
            Label text = new Label();
            text.Text = item.Text;
            text.FontFamily = item.FontFamily ?? "Underwood";
            text.FontSize = 17;
            text.TextColor = item.IsAction ? GHColors.BrighterRed : item.IsCurrent ? GHColors.LightGreen : GHColors.White;
            text.VerticalOptions = LayoutOptions.Center;
            text.LineBreakMode = LineBreakMode.TailTruncation;
            text.MaxLines = 1;
            text.Margin = new Thickness(24, 0, 8, 0);
            chooseArea.Children.Add(text);
            row.Children.Add(chooseArea);
            AddSettingsListTap(chooseArea, item.Choose);

            GHGamepadFocusList.EntryOptions options = null;
            if (item.Remove != null)
            {
                ColumnDefinition textColumn = new ColumnDefinition();
                textColumn.Width = GridLength.Star;
                ColumnDefinition removeColumn = new ColumnDefinition();
                removeColumn.Width = new GridLength(PickerListRemoveWidth);
                row.ColumnDefinitions.Add(textColumn);
                row.ColumnDefinitions.Add(removeColumn);

                Grid removeArea = new Grid();
                removeArea.BackgroundColor = GHColors.Transparent;
                Label cross = new Label();
                cross.Text = ((char)0x00D7).ToString();
                cross.FontFamily = "LatoRegular";
                cross.FontSize = 20;
                cross.TextColor = GHColors.White;
                cross.HorizontalOptions = LayoutOptions.Center;
                cross.VerticalOptions = LayoutOptions.Center;
                removeArea.Children.Add(cross);
                Grid.SetColumn(removeArea, 1);
                row.Children.Add(removeArea);
                AddSettingsListTap(removeArea, item.Remove);

                options = new GHGamepadFocusList.EntryOptions();
                options.Secondary = item.Remove;
            }
            _pickerListLayer.Add(row, item.Choose, null, null, options);
            return row;
        }

        private void AddSettingsListTap(View view, Action action)
        {
#if GNH_AVALONIA
            // WORKAROUND(WA-AVALONIA-0024): ACM raises a tap when the pointer goes down
            AddPickerListRowPointer(view, action);
#else
            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) => action();
            view.GestureRecognizers.Add(tap);
#endif
        }

        private void EngraveQuickRecentButton_Clicked(object sender, EventArgs e)
        {
            if (PickerListGrid.IsVisible || WaitLayout.IsVisible)
                return;
            OpenEngraveQuickHistoryList(-1);
        }

        /* The recent quick engrave texts, newest first, with Clear History last */
        private void OpenEngraveQuickHistoryList(int focusIndex)
        {
            GHTextHistory history = GHApp.EngraveQuickTextHistory;
            if (history.Count == 0)
            {
                ClosePickerList();
                return;
            }
            string current = EngraveQuickEntry.Text?.Trim();
            List<SettingsListRow> rows = new List<SettingsListRow>(history.Count + 1);
            int i;
            for (i = 0; i < history.Count; i++)
            {
                string value = history.Items[i];
                int index = i;
                SettingsListRow row = new SettingsListRow();
                row.Text = value;
                row.FontFamily = "DejaVuSansMono";
                row.IsCurrent = string.Equals(value, current, StringComparison.OrdinalIgnoreCase);
                row.Choose = () => ChooseEngraveQuickHistoryItem(value);
                row.Remove = () => RemoveEngraveQuickHistoryItem(value, index);
                rows.Add(row);
            }
            SettingsListRow clear = new SettingsListRow();
            clear.Text = "Clear History";
            clear.IsAction = true;
            clear.Choose = ClearEngraveQuickHistory;
            rows.Add(clear);
            OpenSettingsList("Recent Engrave Texts", rows, true, true, focusIndex);
        }

        private void ChooseEngraveQuickHistoryItem(string value)
        {
            EngraveQuickEntry.Text = value;
            AppUtils.PlayButtonClickedSound();
            ClosePickerList();
        }

        private void RemoveEngraveQuickHistoryItem(string value, int index)
        {
            if (!PickerListGrid.IsVisible || !GHApp.EngraveQuickTextHistory.Remove(value))
                return;
            GHApp.SaveEngraveQuickTextHistory();
            AppUtils.PlayButtonClickedSound();
            UpdateEngraveQuickRecentButton();
            OpenEngraveQuickHistoryList(Math.Min(index, GHApp.EngraveQuickTextHistory.Count - 1));
        }

        private async void ClearEngraveQuickHistory()
        {
            try
            {
                AppUtils.PlayButtonClickedSound();
                ClosePickerList();
                bool clear = await ShowMessagePopupAsync("Clear History", "Remove all recent engrave texts from this device?", "Clear", "Cancel");
                if (!clear)
                    return;
                GHApp.EngraveQuickTextHistory.Clear();
                GHApp.SaveEngraveQuickTextHistory();
                UpdateEngraveQuickRecentButton();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Enabled while there is a history; a controller focus on the disabled button moves to the text field */
        private void UpdateEngraveQuickRecentButton()
        {
            bool enabled = GHApp.EngraveQuickTextHistory.Count > 0;
            if (EngraveQuickRecentButton.IsEnabled == enabled)
                return;
            EngraveQuickRecentButton.IsEnabled = enabled;
            if (!enabled && _gamepadNavigator.Main.Focus.FocusedView == EngraveQuickRecentButton)
            {
                _gamepadNavigator.Main.Focus.SetFocus(EngraveQuickEntry);
                _gamepadNavigator.RefreshVisuals();
            }
        }

        private async void ScrollPickerListAfterLayout(View row)
        {
            try
            {
                int waits = 0;
                do
                {
                    await Task.Delay(PickerListLayoutWaitMilliseconds);
                    waits++;
                }
                while (row.Height <= 0 && waits < PickerListMaxLayoutWaits);
                if (PickerListGrid.IsVisible && ReferenceEquals(row.Parent, PickerListLayout))
                    GHGamepadFocusList.BringIntoView(PickerListScrollView, row, ScrollToPosition.MakeVisible);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void ChoosePickerListItem(Picker picker, int index)
        {
            picker.SelectedIndex = index;
            AppUtils.PlayButtonClickedSound();
            ClosePickerList();
        }

        private void ClosePickerList()
        {
            if (!PickerListGrid.IsVisible)
                return;
            PickerListGrid.IsVisible = false;
            _pickerListLayer.Clear();
            PickerListLayout.Children.Clear();
            _pickerListHints.Clear();
            PickerListHintCanvas.IsVisible = false;
            if (_pickerListHintsSubscribed)
            {
                GHGamepadService.StateChanged -= PickerListGamepadService_StateChanged;
                _pickerListHintsSubscribed = false;
            }
#if GNH_AVALONIA
            _pickerListPressedRow = null;
#endif
            _gamepadPickerLeftStickDisarmed = true;
            _gamepadPickerRightStickDisarmed = true;
        }

        /* A tap or click outside the list closes it, leaving the value as it was */
        private void PickerListBackdrop_Tapped(object sender, EventArgs e)
        {
            ClosePickerList();
        }

        private void PickerListCloseButton_Clicked(object sender, EventArgs e)
        {
            AppUtils.PlayButtonClickedSound();
            ClosePickerList();
        }

        private void PickerListGamepadService_StateChanged()
        {
            RefreshPickerListHints();
        }

        /* Shown while the list is open and the controller is the active input */
        private void RefreshPickerListHints()
        {
            bool show = _pickerListHints.Count > 0 && GHGamepadService.IsActive;
            double hintHeight = Math.Round(PickerListHintRowHeight * GHApp.GamepadHintScale);
            if (PickerListHintCanvas.HeightRequest != hintHeight)
                PickerListHintCanvas.HeightRequest = hintHeight;
            if (PickerListHintCanvas.IsVisible != show)
                PickerListHintCanvas.IsVisible = show;
            if (show)
                PickerListHintCanvas.InvalidateSurface();
        }

        /* One line centered at the bottom, dropping the last hints while the row needs two lines */
        private void PickerListHintCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            if (_pickerListHints.Count == 0)
                return;
            if (_pickerListHintRenderer == null)
            {
                GHGamepadHintRenderer created = new GHGamepadHintRenderer();
                created.LabelTypeface = GHApp.LatoRegular;
                created.BoldTypeface = GHApp.LatoBold;
                _pickerListHintRenderer = created;
            }
            GHGamepadHintRenderer renderer = _pickerListHintRenderer;
            int pixelWidth = e.Info.Width;
            int pixelHeight = e.Info.Height;
            double dipWidth = PickerListHintCanvas.Width;
            float scale;
            if (dipWidth > 0 && pixelWidth > 0)
                scale = (float)(pixelWidth / dipWidth);
            else
                scale = GHApp.DisplayDensity > 0 ? GHApp.DisplayDensity : 1.0f;

            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            float baseFontSize = PickerListHintFontSize * scale;
            float fontSize = baseFontSize * GHApp.GamepadHintScale;
            float maxWidth = pixelWidth - 2f * fontSize * GHGamepadHintRenderer.BackingPadOfFont;
            GHGamepadStyle style = GHGamepadService.Style;
            _pickerListPaintHints.Clear();
            _pickerListPaintHints.AddRange(_pickerListHints);
            renderer.LayoutRow(_pickerListPaintHints, style, fontSize, maxWidth);
            while (renderer.LineCount > 1 && _pickerListPaintHints.Count > PickerListHintMinimumCount)
            {
                _pickerListPaintHints.RemoveAt(_pickerListPaintHints.Count - 1);
                renderer.LayoutRow(_pickerListPaintHints, style, fontSize, maxWidth);
            }
            if (renderer.LineCount > 1)
                renderer.LayoutRowWithin(_pickerListPaintHints, style, fontSize, baseFontSize, maxWidth, 1);
            if (renderer.LineCount == 0)
                return;

            float bottomY = pixelHeight * 0.5f + renderer.RowHeight * 0.5f;
            renderer.DrawRow(canvas, _pickerListPaintHints, style, pixelWidth * 0.5f, bottomY, 1.0f, true);
        }

#if GNH_AVALONIA
        private const double PickerListTapSlopDips = 12.0;  /* a pointer that moves farther is a scroll */

        /* The list row a pointer went down on, and where in it */
        private View _pickerListPressedRow;
        private Point _pickerListPressPoint;

        /* Chooses when the pointer comes up over the row it went down on, within the slop, so that a touch that
           scrolls the list chooses nothing */
        private void AddPickerListRowPointer(View row, Action choose)
        {
            PointerGestureRecognizer pointer = new PointerGestureRecognizer();
            pointer.PointerPressed += (s, e) =>
            {
                Point? p = e.GetPosition(row);
                _pickerListPressedRow = p.HasValue ? row : null;
                _pickerListPressPoint = p ?? default(Point);
            };
            pointer.PointerReleased += (s, e) =>
            {
                Point? p = e.GetPosition(row);
                bool pressedHere = ReferenceEquals(_pickerListPressedRow, row);
                _pickerListPressedRow = null;
                if (!pressedHere || !p.HasValue)
                    return;
                double dx = p.Value.X - _pickerListPressPoint.X;
                double dy = p.Value.Y - _pickerListPressPoint.Y;
                if (dx * dx + dy * dy <= PickerListTapSlopDips * PickerListTapSlopDips)
                    choose();
            };
            row.GestureRecognizers.Add(pointer);
        }
#endif

        private void OpenPickerRadial(Picker picker, IList<SelectableShortcutButton> commands, string title)
        {
            List<GHRadialSourceItem> sources = new List<GHRadialSourceItem>(commands.Count);
            int i;
            for (i = 0; i < commands.Count; i++)
            {
                SelectableShortcutButton command = commands[i];
                GHRadialSourceItem source = new GHRadialSourceItem();
                source.Id = "picker:" + i.ToString();
                source.Label = command.Label;
                source.Description = GHApp.GetCommandDescription(command.GHCommand, null)
                    ?? (string.Equals(command.Name, command.Label, StringComparison.Ordinal) ? null : command.Name);
                source.IconPath = string.IsNullOrEmpty(command.ImageSourcePath) ? null : "resource://" + command.ImageSourcePath;
                source.Command = i;     /* the picker's index */
                source.Page = -1;
                source.Column = -1;
                source.Row = -1;
                sources.Add(source);
            }

            int slots = GHRadialTuning.CommandPageSlotCount;
            int selected = picker.SelectedIndex >= 0 && picker.SelectedIndex < commands.Count ? picker.SelectedIndex : 0;
            GHRadialMenuDefinition def = new GHRadialMenuDefinition();
            def.MenuId = "PICK";
            def.OwningStick = 0;
            def.Pages.AddRange(GHRadialSlotAssigner.BuildPackedPages(sources, title, slots, 0));
            def.InitialPageIndex = selected / slots;
            string currentText = "Now: " + commands[selected].Name;
            def.NoHighlightStickText = currentText;
            def.NoHighlightPointerText = currentText;
            def.ConfirmHint = "Set";
            def.CancelHint = "Close";
            def.Style = GHGamepadService.Style;
            def.OnActivate = item =>
            {
                GHRadialSourceItem source = item == null ? null : item.Tag as GHRadialSourceItem;
                if (source != null)
                    picker.SelectedIndex = source.Command;
            };
            def.OnClosed = reason =>
            {
                _gamepadPickerLeftStickDisarmed = true;
                _gamepadPickerRightStickDisarmed = true;
            };

            EnsurePickerRadialRenderer();
            if (!_pickerRadialState.Open(def, Stopwatch.GetTimestamp()))
                return;
            _pickerRadialTouchId = -1;
            _pickerRadialCanvasShown = true;
            PickerRadialCanvas.IsVisible = true;
            PickerRadialCanvas.InputTransparent = false;
            GHGamepadService.RadialTickPage = this;
            AppUtils.PlayMenuSelectSound();
            PickerRadialCanvas.InvalidateSurface();
        }

        private void EnsurePickerRadialRenderer()
        {
            if (_pickerRadialRenderer != null)
                return;
            GHRadialMenuRenderer renderer = new GHRadialMenuRenderer();
            renderer.IconLookup = p => GHApp.GetCachedImageSourceBitmap(p, true);
            renderer.TitleTypeface = GHApp.ImmortalTypeface;
            renderer.LabelTypeface = GHApp.LatoRegular;
            renderer.BoldTypeface = GHApp.LatoBold;
            renderer.DescriptionTypeface = GHApp.UnderwoodTypeface;
            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            _pickerRadialRenderer = renderer;
        }

        /* True when the event stops here. An open radial takes everything; the press that reveals the controller only
           reveals. An open list leaves the event to the navigator. */
        private bool TryHandleGamepadPickerButton(GHGamepadButtonEvent e)
        {
            int b = (int)e.Button;
            bool known = b >= 0 && b < _gamepadPickerHeld.Length;
            bool ended = e.Kind == GHGamepadButtonEventKind.Released || e.Kind == GHGamepadButtonEventKind.ShortPressed;
            if (_pickerRadialState.IsOpen)
            {
                if (known)
                    _gamepadPickerHeld[b] = !ended;
                if (!e.RevealsUi)
                    ApplyPickerRadialButton(e);
                return true;
            }
            if (PickerListGrid.IsVisible)
            {
                if (known)
                    _gamepadPickerHeld[b] = !ended;
                return false;
            }
            if (_gamepadPickerLeftStickDisarmed && IsGamepadLeftStickButton(e.Button))
                return true;
            if (!known || !_gamepadPickerHeld[b])
                return false;
            if (e.Kind == GHGamepadButtonEventKind.Pressed)
            {
                _gamepadPickerHeld[b] = false;
                return false;
            }
            if (ended)
                _gamepadPickerHeld[b] = false;
            return true;
        }

        private static bool IsGamepadLeftStickButton(GHGamepadButton button)
        {
            return button == GHGamepadButton.LeftStickUp || button == GHGamepadButton.LeftStickDown
                || button == GHGamepadButton.LeftStickLeft || button == GHGamepadButton.LeftStickRight;
        }

        /* Acts on Pressed, and on Repeat for D-pad Left and Right, as the map's radials do */
        private void ApplyPickerRadialButton(GHGamepadButtonEvent e)
        {
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            bool repeat = e.Kind == GHGamepadButtonEventKind.Repeat;
            switch (e.Button)
            {
            case GHGamepadButton.A:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.Confirm);
                break;
            case GHGamepadButton.B:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.Cancel);
                break;
            case GHGamepadButton.LB:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.PrevPage);
                break;
            case GHGamepadButton.RB:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.NextPage);
                break;
            case GHGamepadButton.DPadLeft:
                if (pressed || repeat)
                    ApplyPickerRadialInput(GHRadialInput.StepCounterClockwise);
                break;
            case GHGamepadButton.DPadRight:
                if (pressed || repeat)
                    ApplyPickerRadialInput(GHRadialInput.StepClockwise);
                break;
            case GHGamepadButton.DPadUp:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.JumpNorth);
                break;
            case GHGamepadButton.DPadDown:
                if (pressed)
                    ApplyPickerRadialInput(GHRadialInput.JumpSouth);
                break;
            default:
                break;
            }
        }

        /* False when the sticks stop here */
        private bool UpdateGamepadPickerSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            if (_pickerRadialState.IsOpen)
            {
                /* The stick pushed further selects */
                GHRadialApplyResult res = sticks.RightMagnitude > sticks.LeftMagnitude
                    ? _pickerRadialState.UpdateStick(sticks.RightX, sticks.RightY, dtSeconds)
                    : _pickerRadialState.UpdateStick(sticks.LeftX, sticks.LeftY, dtSeconds);
                PlayPickerRadialSounds(res, Stopwatch.GetTimestamp());
                return false;
            }
            if (_gamepadPickerLeftStickDisarmed && sticks.LeftMagnitude < GHConstants.GamepadStickReleaseMagnitude)
                _gamepadPickerLeftStickDisarmed = false;
            if (_gamepadPickerRightStickDisarmed && sticks.RightMagnitude < GHConstants.GamepadStickReleaseMagnitude)
                _gamepadPickerRightStickDisarmed = false;
            return !_gamepadPickerRightStickDisarmed;
        }

        /* Every Poll while GHGamepadService.RadialTickPage is this page */
        public void GamepadFrameTick(long nowTicks)
        {
            if (!_pickerRadialState.IsVisible)
            {
                HidePickerRadialCanvas();
                return;
            }
            if (_pickerRadialState.IsOpen && !GHGamepadService.IsWindowActive)
                _pickerRadialState.Close(GHRadialCloseReason.Deactivated, nowTicks, true);
            _pickerRadialState.Tick(nowTicks);
            if (!_pickerRadialState.IsVisible)
                HidePickerRadialCanvas();
            else if (_pickerRadialState.NeedsFrame)
            {
                // WORKAROUND(WA-AVALONIA-0021): An animation frame that commits nothing waits for a 16 ms timer
                PickerRadialCanvas.InvalidateSurface();
            }
        }

        /* Escape closes an open selector; other keys do nothing while one is open */
        private bool TryHandleGamepadPickerKey(GHSpecialKey key)
        {
            if (_pickerRadialState.IsOpen)
            {
                if (key == GHSpecialKey.Escape)
                    ApplyPickerRadialInput(GHRadialInput.Cancel);
                return true;
            }
            if (PickerListGrid.IsVisible)
            {
                if (key == GHSpecialKey.Escape)
                    ClosePickerList();
                return true;
            }
            return false;
        }

        /* From the page's Disappearing: no callbacks, and the next opening makes a new renderer */
        private void ShutDownGamepadPickerSelectors()
        {
            ClosePickerList();
            _pickerRadialState.Reset();
            Array.Clear(_gamepadPickerHeld, 0, _gamepadPickerHeld.Length);
            _gamepadPickerLeftStickDisarmed = false;
            _gamepadPickerRightStickDisarmed = false;
            HidePickerRadialCanvas();
            GHRadialMenuRenderer renderer = _pickerRadialRenderer;
            _pickerRadialRenderer = null;
            if (renderer != null)
                renderer.Dispose();
            GHGamepadHintRenderer hintRenderer = _pickerListHintRenderer;
            _pickerListHintRenderer = null;
            if (hintRenderer != null)
                hintRenderer.Dispose();
        }

        private void HidePickerRadialCanvas()
        {
            _pickerRadialTouchId = -1;
            if (ReferenceEquals(GHGamepadService.RadialTickPage, this))
                GHGamepadService.RadialTickPage = null;
            if (!_pickerRadialCanvasShown)
                return;
            _pickerRadialCanvasShown = false;
            PickerRadialCanvas.InputTransparent = true;
            PickerRadialCanvas.IsVisible = false;
        }

        /* Input stops reaching the canvas at the logical close; the canvas hides when the fade ends */
        private void SyncPickerRadialCanvas()
        {
            if (!_pickerRadialState.IsVisible)
                HidePickerRadialCanvas();
            else if (!_pickerRadialState.IsOpen && _pickerRadialCanvasShown)
                PickerRadialCanvas.InputTransparent = true;
        }

        private void ApplyPickerRadialInput(GHRadialInput input)
        {
            long now = Stopwatch.GetTimestamp();
            GHRadialApplyResult res;
            try
            {
                res = _pickerRadialState.Apply(input, now);
            }
            finally
            {
                SyncPickerRadialCanvas();
            }
            PlayPickerRadialSounds(res, now);
        }

        private void PlayPickerRadialSounds(GHRadialApplyResult res, long now)
        {
            if (res.Has(GHRadialEffects.Activated))
                AppUtils.PlayButtonClickedSound();
            else if (res.Has(GHRadialEffects.PageChanged))
                AppUtils.PlayMenuSelectSound();
            else if (res.Has(GHRadialEffects.HighlightChanged) && _pickerRadialState.TryClaimHighlightSound(now))
                AppUtils.PlayRadialHighlightSound();
        }

        private float GetPickerRadialDipScale(int canvasPixelWidth)
        {
            double width = PickerRadialCanvas.ThreadSafeWidth;
            if (width > 0 && canvasPixelWidth > 0)
                return (float)(canvasPixelWidth / width);
            float density = GHApp.DisplayDensity;
            return density > 0 ? density : 1.0f;
        }

        private void PickerRadialCanvas_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            SKCanvas canvas = e.Surface.Canvas;
            GHRadialMenuRenderer renderer = _pickerRadialRenderer;
            if (renderer == null)
            {
                canvas.Clear(SKColors.Transparent);
                return;
            }
            renderer.UseTextBlobCaching = GHApp.UseTextBlobCaching;
            renderer.HintScale = GHApp.GamepadHintScale;
            renderer.Paint(canvas, e.Info, _pickerRadialState, GetPickerRadialDipScale(e.Info.Width));
        }

        /* A tap or left click activates a slot, pages on a chip or dot and closes on the hub or outside; a drag
           highlights under the finger and activates only when released on the ring; a right click closes */
        private void PickerRadialCanvas_Touch(object sender, SKTouchEventArgs e)
        {
            if (e == null || !_pickerRadialState.IsOpen)
            {
                _pickerRadialTouchId = -1;
                return;
            }
            if (e.ActionType == SKTouchAction.WheelChanged)
                return;
            e.Handled = true;
            long now = Stopwatch.GetTimestamp();
            float x = e.Location.X;
            float y = e.Location.Y;
            switch (e.ActionType)
            {
            case SKTouchAction.Pressed:
                if (e.MouseButton == SKMouseButton.Right)
                {
                    _pickerRadialTouchId = -1;
                    ApplyPickerRadialInput(GHRadialInput.Cancel);
                    break;
                }
                if (e.MouseButton == SKMouseButton.Middle)
                    break;
                _pickerRadialTouchId = e.Id;
                _pickerRadialTouchStart = e.Location;
                _pickerRadialTouchDragged = false;
                PlayPickerRadialSounds(_pickerRadialState.PointerMove(x, y), now);
                break;
            case SKTouchAction.Moved:
                if (e.Id != _pickerRadialTouchId || !e.InContact)
                    break;
                if (!_pickerRadialTouchDragged)
                {
                    float slop = PickerRadialTapSlopDips * GetPickerRadialDipScale((int)_pickerRadialState.Geometry.Width);
                    float dx = x - _pickerRadialTouchStart.X;
                    float dy = y - _pickerRadialTouchStart.Y;
                    if (dx * dx + dy * dy > slop * slop)
                        _pickerRadialTouchDragged = true;
                }
                if (_pickerRadialTouchDragged)
                    PlayPickerRadialSounds(_pickerRadialState.PointerMove(x, y), now);
                break;
            case SKTouchAction.Released:
                if (e.Id != _pickerRadialTouchId)
                    break;
                _pickerRadialTouchId = -1;
                GHRadialGeometry g = _pickerRadialState.Geometry;
                float r;
                double a;
                if (!_pickerRadialTouchDragged || (g.IsValid && g.HitTest(x, y, out r, out a) == GHRadialHitZone.Ring))
                {
                    GHRadialApplyResult res;
                    try
                    {
                        res = _pickerRadialState.PointerPress(x, y, now);
                    }
                    finally
                    {
                        SyncPickerRadialCanvas();
                    }
                    PlayPickerRadialSounds(res, now);
                }
                break;
            case SKTouchAction.Cancelled:
                if (e.Id == _pickerRadialTouchId)
                    _pickerRadialTouchId = -1;
                break;
            default:
                break;
            }
        }
    }
}
