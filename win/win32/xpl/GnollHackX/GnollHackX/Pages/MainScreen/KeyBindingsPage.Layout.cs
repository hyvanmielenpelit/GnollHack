using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using SkiaSharp;

#if GNH_MAUI
using GnollHackX;
using SkiaSharp.Views.Maui;
using Microsoft.Maui.Layouts;
using Picker = Microsoft.Maui.Controls.Picker;
using Entry = Microsoft.Maui.Controls.Entry;

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Essentials;
using SkiaSharp.Views.Forms;
using GnollHackX.Controls;
using GnollHackX.Pages.Game;
using Picker = Xamarin.Forms.Picker;
using Entry = Xamarin.Forms.Entry;

namespace GnollHackX.Pages.MainScreen
#endif
{
    /* The Key Bindings screen's layout: the frame margins, the top area, the content area from
       GHKeyBindingsPageLayout, and the search dropdown of the one-column form */
    public partial class KeyBindingsPage
#if GNH_MAUI
        : Microsoft.Maui.ICrossPlatformLayout
#endif
    {
#if GNH_MAUI
        /* Temporary open-sequence timing trace: ContentPage's own measure and arrange of the page's content, as in
           MAUI's ContentPage, timed */
        Size Microsoft.Maui.ICrossPlatformLayout.CrossPlatformMeasure(double widthConstraint, double heightConstraint)
        {
            double start = _openTraceWatch.Elapsed.TotalMilliseconds;
            Size content = Microsoft.Maui.Layouts.LayoutExtensions.MeasureContent(this, widthConstraint, heightConstraint);
            TraceOpen("page measure for " + widthConstraint.ToString("F0", CultureInfo.InvariantCulture) + "x"
                + heightConstraint.ToString("F0", CultureInfo.InvariantCulture) + " took "
                + (_openTraceWatch.Elapsed.TotalMilliseconds - start).ToString("F1", CultureInfo.InvariantCulture)
                + " ms, content " + content.Width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                + content.Height.ToString("F0", CultureInfo.InvariantCulture));
            return new Size(widthConstraint, heightConstraint);
        }

        Size Microsoft.Maui.ICrossPlatformLayout.CrossPlatformArrange(Rect bounds)
        {
            double start = _openTraceWatch.Elapsed.TotalMilliseconds;
            Frame = bounds;
            Microsoft.Maui.Layouts.LayoutExtensions.ArrangeContent(this, bounds);
            TraceOpen("page arrange for " + bounds.Width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                + bounds.Height.ToString("F0", CultureInfo.InvariantCulture) + " took "
                + (_openTraceWatch.Elapsed.TotalMilliseconds - start).ToString("F1", CultureInfo.InvariantCulture) + " ms");
            return bounds.Size;
        }
#endif

        /* A page narrower than this has NarrowContentMargin inside the frame instead of ContentMargin */
        private const double NarrowMarginPageWidth = 600.0;
        private const double NarrowContentMargin = 12.0;
        /* The part of the page's height outside the content area and the frame band, with the title in the pickers'
           row */
        private const double InitialTopAndFooterEstimate = 150.0;
        /* The selection bar's text keeps this width beside its buttons; a button's glyph with its spacing */
        private const double InspectorMinTextWidth = 380.0;
        private const double InspectorGlyphWidth = 20.0;
        /* Height left free in the content area for its rows' rounding to whole pixels */
        private const double LayoutRoundingAllowance = 2.0;
        /* The filter's text padding when only the Compact keyboard is shown */
        private const double CompactFilterTextPadding = 10.0;

        private static readonly string[] ContextFullTexts =
        {
            "While playing", "Choosing a location", "Choosing a direction",
        };
        private static readonly string[] ContextShortTexts = { "Playing", "Location", "Direction" };

        /* The layout last applied; null before the first */
        private GHKeyBindingsPageLayout _pageLayout;
        /* The form in use: the list at the side, as in the XAML, or the one-column form */
        private bool _sidePanel = true;
        private bool _compactOnly = false;
        /* The command buttons are in a row of their own under the pickers */
        private bool _commandsBelow = false;
        private bool _dropdownOpen = false;
        /* The last pass kept a form that the calculator would have changed */
        private bool _formHeld = false;
        private bool _updatingPageLayout = false;
        /* The legend's entries from BuildLegend, and the lines it was last built in */
        private readonly List<string> _legendTexts = new List<string>();
        private readonly List<Color> _legendColors = new List<Color>();
        private int[][] _legendLines;
        private bool _legendDirty = false;
        /* Text widths already measured for the layout calculator */
        private readonly Dictionary<string, double> _layoutTextWidths = new Dictionary<string, double>();

        private static bool IsUsableSize(double width, double height)
        {
            return width > 0 && height > 0 && !double.IsNaN(width) && !double.IsNaN(height);
        }

        /* Before the first native layout, from the best estimate of the page's size: the frame margins, compact-only,
           the command bar when compact-only, the form and the keyboard's height, so that the first layout already has
           the page's form. The estimate is the opening page's size, else the game page's, else the window's. The
           first layout pass applies the real size; this one leaves _pageWidth, _pageHeight, _pageLayout and
           _columnSettled unset. Must run before StartLoading, which builds the keyboard's states for _geometry. */
        private void ApplyInitialLayout(double openerWidth, double openerHeight)
        {
            double width = 0;
            double height = 0;
            string source = "none";
            try
            {
                if (IsUsableSize(openerWidth, openerHeight))
                {
                    width = openerWidth;
                    height = openerHeight;
                    source = "opener";
                }
                else if (_gamePage != null && IsUsableSize(_gamePage.CurrentPageWidth, _gamePage.CurrentPageHeight))
                {
                    width = _gamePage.CurrentPageWidth;
                    height = _gamePage.CurrentPageHeight;
                    source = "game page";
                }
                else
                {
#if GNH_MAUI
                    Application app = Application.Current;
                    if (app != null && app.Windows.Count > 0 && app.Windows[0] != null)
                    {
                        width = app.Windows[0].Width;
                        height = app.Windows[0].Height;
                        source = "window";
                    }
#else
                    Page main = Application.Current != null ? Application.Current.MainPage : null;
                    if (main != null)
                    {
                        width = main.Width;
                        height = main.Height;
                        source = "main page";
                    }
#endif
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("KeyBindingsPage: estimating the page size: " + ex.Message);
                width = 0;
            }
            if (!IsUsableSize(width, height) || _layout == null)
            {
                TraceOpen("constructor: no size estimate");
                return;
            }

            ApplyFrameMargins(width, height);
            double band = FrameBandInnerEdge * FrameScale(width, height);
            double contentWidth = width - 2 * _contentSide;
            double contentHeight = height - 2 * band - InitialTopAndFooterEstimate;
            if (contentWidth <= 0 || contentHeight <= 0)
                return;
            UpdateCompactOnly(contentWidth);
            /* Measuring the title and the buttons needs their handlers; the first layout pass places them for real */
            if (_compactOnly)
            {
                _commandsBelow = true;
                _titleInRow = false;
                ArrangeCommandBar();
            }
            GHKeyBindingsPageLayout layout = GHKeyBindingsPageLayout.Compute(
                CreateLayoutInput(contentWidth, contentHeight));
            ApplyForm(layout);
            KeyboardCanvas.HeightRequest = Math.Max(MinCanvasHeight, Math.Floor(layout.KeyboardHeight));
            TraceOpen("constructor: estimate " + width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                + height.ToString("F0", CultureInfo.InvariantCulture) + " from " + source + ", compact only " + _compactOnly
                + ", side panel " + _sidePanel + ", commands below " + _commandsBelow);
        }

        /* ---------- Page layout ---------- */

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            TraceOpen("size allocated " + width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                + height.ToString("F0", CultureInfo.InvariantCulture) + " (pass already queued " + _layoutPassQueued + ")");
            QueueLayoutPass(false);
        }

        /* Size events only queue one layout pass, posted to the dispatcher so that it runs after the layout they come
           from; content changes in the keyboard column also make the pass lay out the column again */
        private void QueueLayoutPass(bool column)
        {
            if (column)
                _columnLayoutDirty = true;
            if (_layoutPassQueued)
                return;
            _layoutPassQueued = true;
            try
            {
                PostToUiThread(RunLayoutPass);
            }
            catch (Exception ex)
            {
                _layoutPassQueued = false;
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Queues an action on the UI thread through the page's dispatcher, which runs it after the current work. Where
           the page has no dispatcher or it refuses, MainThread takes it, which runs it at once on the UI thread. */
        private void PostToUiThread(Action action)
        {
#if GNH_MAUI
            if (Dispatcher == null || !Dispatcher.Dispatch(action))
                MainThread.BeginInvokeOnMainThread(action);
#else
            Device.BeginInvokeOnMainThread(action);
#endif
        }

        private void RequestLeftColumnLayout()
        {
            QueueLayoutPass(true);
        }

        /* Lays out for the settled sizes: the page's size and the frame margins when the page's size changed; whether
           only the Compact keyboard is offered and the command bar's arrangement, in every pass; and the content area
           when its size changed or it was marked dirty. A page below MinLayoutSide in either direction is skipped; the
           first pass that is not lets MainGrid show. */
        private void RunLayoutPass()
        {
            _layoutPassQueued = false;
            if (_popping)
                return;
            bool sized = false;
            try
            {
                double width = Width;
                double height = Height;
                if (width < MinLayoutSide || height < MinLayoutSide || double.IsNaN(width) || double.IsNaN(height))
                {
                    TraceOpen("layout pass: skipped, page " + width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                        + height.ToString("F0", CultureInfo.InvariantCulture));
                    return;
                }
                sized = true;
                TraceOpen("layout pass: begin, page " + width.ToString("F0", CultureInfo.InvariantCulture) + "x"
                    + height.ToString("F0", CultureInfo.InvariantCulture));
                bool pageChanged = width != _pageWidth || height != _pageHeight;
                if (pageChanged)
                {
                    _pageWidth = width;
                    _pageHeight = height;
                    ApplyFrameMargins(width, height);
                    ApplyPageSize(width, height);
                    TraceOpen("layout pass: frame margins and page size applied");
                }
                UpdateCompactOnly(ContentAreaWidth());
                TraceOpen("layout pass: compact only " + _compactOnly);
                UpdateTitlePlacement();
                TraceOpen("layout pass: title placed (in row " + _titleInRow + ", commands below " + _commandsBelow + ")");

                double contentWidth = ContentAreaWidth();
                double contentHeight = ContentGrid.Height;
                if (pageChanged || _columnLayoutDirty || Math.Abs(contentWidth - _passContentWidth) >= 0.5
                    || Math.Abs(contentHeight - _passContentHeight) >= 0.5)
                {
                    _passContentWidth = contentWidth;
                    _passContentHeight = contentHeight;
                    _columnLayoutDirty = false;
                    UpdatePageLayout();
                    TraceOpen("layout pass: content area laid out for " + contentWidth.ToString("F0", CultureInfo.InvariantCulture)
                        + "x" + contentHeight.ToString("F0", CultureInfo.InvariantCulture) + " (side panel " + _sidePanel
                        + ", column settled " + _columnSettled + ")");
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
            /* After the catch, so that a pass that throws still shows the page */
            if (sized && !_firstLayoutPassRun)
            {
                _firstLayoutPassRun = true;
                TryShowMainGrid();
            }
        }

        /* The popups', the footer buttons' and the toast's sizes for a new page size */
        private void ApplyPageSize(double width, double height)
        {
            ApplyPopupSize();
            UpdateFooterButtons();
#if GNH_MAUI
            ToastFrame.MaximumWidthRequest = Math.Max(ToastMinWidth, Math.Min(ToastMaxWidth, width - 2 * Math.Max(10, _contentSide)));
#endif
        }

        /* Reset and Close at their own widths where both fit the width inside the side margins, else each at half of
           it less the gap between them, which is the footer's column spacing on both sides of its empty middle column */
        private void UpdateFooterButtons()
        {
            double available = _pageWidth - 2 * _contentSide - 2 * FooterGrid.ColumnSpacing;
            if (available <= 0)
                return;
            bool fits = _resetButtonWidth + _doneButtonWidth <= available;
            SetImageButtonWidth(ResetButton, fits ? _resetButtonWidth : Math.Floor(available / 2));
            SetImageButtonWidth(DoneButton, fits ? _doneButtonWidth : Math.Floor(available / 2));
        }

        /* The button's own WidthRequest, which also sizes what it draws; changes under 0.5 DIP are skipped */
        private static void SetImageButtonWidth(CustomImageButton button, double width)
        {
            if (Math.Abs(button.WidthRequest - width) >= 0.5)
                button.WidthRequest = width;
        }

        /* The rows' width is a page-level value, never from the list's own layout: the side panel's fixed width, or the
           search box's width in the one-column form. When it changes, every row is told so and arranges itself anew in
           place. */
        private void UpdateActionRowWidth()
        {
            double panel = _sidePanel || _pageLayout == null ? GHKeyBindingsPageLayout.SidePanelWidth
                : _pageLayout.SearchWidth;
            double width = panel - ActionListChrome;
            if (width <= 0 || Math.Abs(_listRowHost.RowWidth - width) < 0.5)
                return;
            _listRowHost.RowWidth = width;
            NotifyRowWidthChanged(_allItems);
        }

        /* Tells every item of a list, shown or not, that the row width changed: a row kept for reuse holds its item and
           is not bound again when it shows the same one. Only called outside a layout, since rows change their heights
           on it. */
        private static void NotifyRowWidthChanged(List<KeyBindingsListItem> items)
        {
            foreach (KeyBindingsListItem item in items)
                item.NotifyRowWidthChanged();
        }

        /* The scale BackgroundView draws its frame bitmaps at, in DIPs per bitmap pixel */
        private static double FrameScale(double width, double height)
        {
            double verticalWidth = GHApp.SimpleFrameLeftVerticalBitmap != null ? GHApp.SimpleFrameLeftVerticalBitmap.Width : 44;
            double horizontalHeight = GHApp.SimpleFrameTopHorizontalBitmap != null ? GHApp.SimpleFrameTopHorizontalBitmap.Height : 44;
            double sx = (width / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1.0, verticalWidth);
            double sy = (height / GHConstants.BackgroundBorderDivisor / 6) / Math.Max(1.0, horizontalHeight);
            return Math.Max(0.1, Math.Min(10.0, Math.Sqrt(Math.Max(0.0, sx * sy))));
        }

        /* The frame band's inner line plus a content margin on every side, for a page of this size */
        private void ApplyFrameMargins(double width, double height)
        {
            if (width <= 0 || height <= 0)
                return;
            double band = FrameBandInnerEdge * FrameScale(width, height);
            double margin = width < NarrowMarginPageWidth ? NarrowContentMargin : ContentMargin;
            double side = band + margin;
            _contentSide = side;
            Thickness padding = new Thickness(side, band + 8, side, band + 12);
            if (!MainGrid.Padding.Equals(padding))
                MainGrid.Padding = padding;
        }

        /* The width a view asks for with no limits, with its own margin */
        private static double DesiredWidth(View view)
        {
#if GNH_MAUI
            Size size = view.Measure(double.PositiveInfinity, double.PositiveInfinity);
            return size.Width;
#else
            SizeRequest request = view.Measure(double.PositiveInfinity, double.PositiveInfinity,
                MeasureFlags.IncludeMargins);
            return request.Request.Width;
#endif
        }

        /* ---------- The top area ---------- */

        /* The content area's width: MainGrid's width inside the side margins, which ContentGrid takes at the next native
           layout; before MainGrid has a width, the page's width inside them */
        private double ContentAreaWidth()
        {
            double width = MainGrid.Width;
            return (width > 0 ? width : _pageWidth) - 2 * _contentSide;
        }

        /* Below a width only the Compact keyboard is offered: the Size picker and the picker captions are hidden */
        private void UpdateCompactOnly(double contentWidth)
        {
            bool compactOnly = GHKeyBindingsPageLayout.IsCompactOnly(contentWidth);
            if (compactOnly == _compactOnly)
                return;
            _compactOnly = compactOnly;
            CloseDropdown();
            foreach (Label caption in new Label[] { LayoutLabel, SizeLabel, MovementLabel })
                caption.IsVisible = !compactOnly;
            SizePickerGroup.IsVisible = !compactOnly;
            FilterSegments.TextPadding = compactOnly ? CompactFilterTextPadding : GHSegmentedControl.SegmentTextPadding;
            UpdateGeometry();
            RebuildStates();
        }

        /* The title shares the pickers' row when the row has room for the title, every visible picker on one line and
           the command buttons. A width that cannot be measured yet counts as no room. */
        private bool TitleFitsInCommandRow()
        {
            if (_pageWidth <= 0 || _contentSide <= 0)
                return false;
            double title = DesiredWidth(TitleStack) - TitleStack.Margin.HorizontalThickness;
            double buttons = DesiredWidth(CommandButtonsLayout) - CommandButtonsLayout.Margin.HorizontalThickness;
            if (title <= 0 || buttons <= 0)
                return false;
            double pickers = 0;
            foreach (View group in new View[] { LayoutPickerGroup, SizePickerGroup, MovementPickerGroup })
            {
                if (!group.IsVisible)
                    continue;
                double width = DesiredWidth(group);
                if (width <= 0)
                    return false;
                pickers += width;
            }
            if (pickers <= 0)
                return false;
            double available = ContentAreaWidth();
            double spacing = CommandBarGrid.ColumnSpacing;
            double needed = title + TitleInRowGap + spacing + pickers + spacing + buttons + TitleFitAllowance;
            return needed <= available;
        }

        /* The command buttons share the pickers' row when the visible pickers on one line and the buttons fit the
           content area's width. A width that cannot be measured yet counts as no room. */
        private bool CommandButtonsFitInPickersRow()
        {
            if (_pageWidth <= 0 || _contentSide <= 0)
                return false;
            double buttons = DesiredWidth(CommandButtonsLayout) - CommandButtonsLayout.Margin.HorizontalThickness;
            if (buttons <= 0)
                return false;
            double pickers = 0;
            foreach (View group in new View[] { LayoutPickerGroup, SizePickerGroup, MovementPickerGroup })
            {
                if (!group.IsVisible)
                    continue;
                double width = DesiredWidth(group);
                if (width <= 0)
                    return false;
                pickers += width;
            }
            if (pickers <= 0)
                return false;
            return pickers + CommandBarGrid.ColumnSpacing + buttons + TitleFitAllowance <= ContentAreaWidth();
        }

        private void UpdateTitlePlacement()
        {
            bool commandsBelow = !CommandButtonsFitInPickersRow();
            bool inRow = !commandsBelow && TitleFitsInCommandRow();
            bool subtitleShown = TemplateSubtitleLabel.IsVisible;
            if (inRow == _titleInRow && commandsBelow == _commandsBelow && subtitleShown == _titleSubtitleShown)
                return;
            _titleInRow = inRow;
            _commandsBelow = commandsBelow;
            ArrangeCommandBar();
        }

        /* The command bar: the title and the active template's line at the left of the pickers' row, the last line
           level with the picker boxes' bottom, or centered in a row of their own above it; the command buttons at the
           right end of the pickers' row, or in a row of their own under it */
        private void ArrangeCommandBar()
        {
            bool inRow = _titleInRow && !_commandsBelow;
            _titleSubtitleShown = TemplateSubtitleLabel.IsVisible;
            Grid.SetRow(TitleStack, inRow ? 1 : 0);
            Grid.SetColumnSpan(TitleStack, inRow ? 1 : 3);
            TitleStack.HorizontalOptions = inRow ? LayoutOptions.Start : LayoutOptions.Center;
            TitleStack.VerticalOptions = inRow ? LayoutOptions.End : LayoutOptions.Start;
            TitleStack.Margin = inRow ? new Thickness(0, 0, TitleInRowGap, 0)
                : new Thickness(0, 0, 0, TitleRowBottomMargin);
            foreach (Label label in new Label[] { HeaderLabel, TemplateSubtitleLabel })
            {
                label.HorizontalOptions = inRow ? LayoutOptions.Start : LayoutOptions.Center;
                label.HorizontalTextAlignment = inRow ? TextAlignment.Start : TextAlignment.Center;
            }
            HeaderLabel.HeightRequest = inRow && !_titleSubtitleShown ? CommandButtonHeight : -1;

            Grid.SetColumn(PickersLayout, inRow ? 1 : 0);
            Grid.SetColumnSpan(PickersLayout, _commandsBelow ? 3 : (inRow ? 1 : 2));

            Grid.SetRow(CommandButtonsLayout, _commandsBelow ? 2 : 1);
            Grid.SetColumn(CommandButtonsLayout, _commandsBelow ? 0 : 2);
            Grid.SetColumnSpan(CommandButtonsLayout, _commandsBelow ? 3 : 1);
            CommandButtonsLayout.HorizontalOptions = _commandsBelow ? LayoutOptions.Start : LayoutOptions.End;
            CommandButtonsLayout.Margin = _commandsBelow ? new Thickness(0, CommandBarRowGap, 0, 0) : new Thickness(0);
        }

        /* ---------- The content area ---------- */

        /* Lays out the content area from the calculator's result for its size. The content area's size depends on
           nothing set here, so one pass settles it. */
        private void UpdatePageLayout()
        {
            if (_updatingPageLayout)
                return;
            _updatingPageLayout = true;
            try
            {
                double width = ContentAreaWidth();
                double height = ContentGrid.Height - LayoutRoundingAllowance;
                if (width <= 0 || height <= 0 || _geometry == null)
                    return;
                GHKeyBindingsPageLayoutInput input = CreateLayoutInput(width, height);
                GHKeyBindingsPageLayout layout = GHKeyBindingsPageLayout.Compute(input);
                /* The form stays while the dropdown is open and, on touch platforms, while a text box has the focus:
                   the on-screen keyboard can make the page lower, and a change of form would close it */
                _formHeld = _pageLayout != null && !layout.CompactOnly && layout.SidePanel != _sidePanel
                    && (_dropdownOpen || (!GHApp.IsDesktop && IsTextBoxFocused));
                if (_formHeld)
                    layout = GHKeyBindingsPageLayout.Fit(input, _sidePanel, layout.EffectiveSize);
                ApplyForm(layout);
                ApplySelectors(layout);
                ApplyLegend(layout);
                ApplyInspector(layout);
                ApplyColumn(layout);
                _pageLayout = layout;
                UpdateActionRowWidth();
                if (!_columnSettled)
                {
                    _columnSettled = true;
                    TryShowContent();
                }
            }
            finally
            {
                _updatingPageLayout = false;
            }
        }

        private GHKeyBindingsPageLayoutInput CreateLayoutInput(double contentWidth, double contentHeight)
        {
            double buttonHeight = InspectorButtonHeight();
            GHKeyBindingsPageLayoutInput input = new GHKeyBindingsPageLayoutInput();
            input.ContentWidth = contentWidth;
            input.ContentHeight = contentHeight;
            input.ControlHeight = GHApp.IsDesktop ? GHSegmentedControl.DesktopSegmentHeight
                : GHSegmentedControl.TouchSegmentHeight;
            input.SearchBoxHeight = SearchGrid.HeightRequest + 2;
            input.SelectedSize = _size;
            input.SidePanelShowing = _pageLayout != null ? (bool?)_pageLayout.SidePanel : null;
            input.ContextTexts = ContextFullTexts;
            input.ContextShortTexts = ContextShortTexts;
            List<string> layers = new List<string>();
            int i;
            for (i = 0; i < LayerSegments.Items.Count; i++)
            {
                if (LayerSegments.IsSegmentVisible(i))
                    layers.Add(LayerSegments.Items[i]);
            }
            input.LayerTexts = layers;
            input.CaptionWidth = ContextLabel.WidthRequest;
            input.HintText = LayerHintLabel.Text;
            input.LegendTexts = _legendTexts;
            input.InspectorButtonTextsSidePanel = new string[]
            {
                ChangeButton.Text, AddKeyButton.Text, ClearButton.Text, RestoreButton.Text,
            };
            input.InspectorButtonTextsOneColumn = new string[]
            {
                ChangeButton.Text, AddKeyButton.Text, ClearButton.Text, RestoreButton.Text, ShowInActionsButton.Text,
            };
            input.InspectorOneRowHeight = InspectorCardHeight(true, buttonHeight);
            input.InspectorTwoRowHeight = InspectorCardHeight(false, buttonHeight);
            input.InspectorSecondLineHeight = 0;
            input.InspectorMinTextWidth = InspectorMinTextWidth;
            input.InspectorGlyphWidth = InspectorGlyphWidth;
            input.Measure = MeasureLayoutText;
            return input;
        }

        /* A text's width for the calculator: the Skia width rounded up, plus 1 */
        private double MeasureLayoutText(string text, double fontSize, bool bold)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            string key = (bold ? "b" : "r") + fontSize.ToString("0.##", CultureInfo.InvariantCulture) + ":" + text;
            double width;
            if (!_layoutTextWidths.TryGetValue(key, out width))
            {
                width = Math.Ceiling(MeasureTextWidth(text, bold ? GHApp.LatoBold : GHApp.LatoRegular, fontSize)) + 1;
                _layoutTextWidths[key] = width;
            }
            return width;
        }

        /* The side list, or the one-column form with the search box above the keyboard column and the list as its
           dropdown */
        private void ApplyForm(GHKeyBindingsPageLayout layout)
        {
            bool sidePanel = layout.SidePanel;
            if (_pageLayout == null || sidePanel != _sidePanel)
            {
                CloseDropdown();
                _sidePanel = sidePanel;
                ContentView oldHost = sidePanel ? ColumnSearchHost : PanelSearchHost;
                ContentView newHost = sidePanel ? PanelSearchHost : ColumnSearchHost;
                if (!ReferenceEquals(SearchBox.Parent, newHost))
                {
                    if (SearchEntry.IsFocused)
                        SearchEntry.Unfocus();
                    oldHost.Content = null;
                    newHost.Content = SearchBox;
                }
                ContentGrid.ColumnDefinitions[1].Width = new GridLength(
                    sidePanel ? GHKeyBindingsPageLayout.SidePanelWidth : 0);
                ContentGrid.ColumnSpacing = sidePanel ? GHKeyBindingsPageLayout.SidePanelGap : 0;
                Grid.SetColumn(ActionPanel, sidePanel ? 1 : 0);
                ActionPanel.HorizontalOptions = sidePanel ? LayoutOptions.Fill : LayoutOptions.Start;
                ActionPanel.VerticalOptions = sidePanel ? LayoutOptions.Fill : LayoutOptions.Start;
                ActionPanel.Margin = new Thickness(0, sidePanel ? 0 : GHKeyBindingsPageLayout.DropdownTopMargin, 0, 0);
                if (sidePanel)
                {
                    ActionPanel.WidthRequest = -1;
                    ActionPanel.HeightRequest = -1;
                }
#if GNH_MAUI && IOS
                // WORKAROUND(WA-MAUI-0039): CollectionView under a hidden ancestor creates every row on iOS
                if (!sidePanel)
                    SyncActionList();
                ActionPanel.IsVisible = sidePanel;
                if (sidePanel)
                    SyncActionList();
#else
                ActionPanel.IsVisible = sidePanel;
#endif
                /* The dropdown's body has no search box in its first row, which leaves that row's spacing */
                ActionBodyGrid.Padding = new Thickness(12, sidePanel ? 12 : 4, 12, 4);
                bool dark = GHApp.DarkMode;
                KeyBindingsStyle.SetBoxColors(ActionPanel.Content, GHSegmentedControl.OutlineColor(dark),
                    sidePanel ? KeyBindingsStyle.ListPanelFill(dark) : KeyBindingsStyle.DropdownFill(dark));
                ColumnSearchHost.IsVisible = !sidePanel;
                SearchGlyphHost.IsVisible = sidePanel;
                SearchDropButton.IsVisible = !sidePanel;
                SearchTapCatcher.IsVisible = !sidePanel;
                RefreshDetails();
            }
            /* The panel's title leaves its height to the list while the column beside it scrolls */
            SetVisible(ActionHeaderBar, sidePanel && !layout.Scroll);
            if (!sidePanel)
            {
                SetWidthRequest(ColumnSearchHost, layout.SearchWidth);
                SetWidthRequest(ActionPanel, layout.SearchWidth);
                SetHeightRequest(ActionPanel, layout.DropdownHeight);
            }
        }

        /* The Context and Modifier controls: their text padding and font size, the Context texts, the captions, one row or
           two, and the hint's place */
        private void ApplySelectors(GHKeyBindingsPageLayout layout)
        {
            bool first = _pageLayout == null;
            ContextSegments.TextPadding = layout.SegmentPadding;
            ContextSegments.FontSize = layout.SegmentFontSize;
            LayerSegments.TextPadding = layout.SegmentPadding;
            LayerSegments.FontSize = layout.SegmentFontSize;
            if (first || layout.ShortContext != _pageLayout.ShortContext)
                ContextSegments.SetItemTexts(layout.ShortContext ? ContextShortTexts : ContextFullTexts);
            /* A hidden caption takes no spacing in its StackLayout */
            SetVisible(ContextLabel, layout.ShowCaptions);
            SetVisible(LayerLabel, layout.ShowCaptions);
            if (first || layout.SelectorRows != _pageLayout.SelectorRows)
            {
                bool oneRow = layout.SelectorRows < 2;
                Grid.SetRow(LayerRow, oneRow ? 0 : 1);
                Grid.SetColumn(LayerRow, oneRow ? 1 : 0);
                Grid.SetColumnSpan(LayerRow, oneRow ? 1 : 2);
                LayerRow.Margin = oneRow ? new Thickness(GHKeyBindingsPageLayout.SelectorGroupGap, 0, 0, 0)
                    : new Thickness(0, GHKeyBindingsPageLayout.SelectorRowGap, 0, 0);
                Grid.SetColumnSpan(ContextGroup, oneRow ? 1 : 2);
            }
            SetVisible(LayerHintLabel, layout.HintPlacement == GHKeyBindingsHintPlacement.Beside);
            SetVisible(LayerHintLineLabel, layout.HintPlacement == GHKeyBindingsHintPlacement.OwnLine);
        }

        /* The legend in the calculator's lines; its views are built again only when its entries or lines changed */
        private void ApplyLegend(GHKeyBindingsPageLayout layout)
        {
            int[][] lines = layout.LegendLines;
            bool show = layout.ShowLegend && lines != null && lines.Length > 0;
            if (show && (_legendDirty || !SameLegendLines(lines, _legendLines)))
            {
                LegendLayout.Children.Clear();
                Color textColor = KeyBindingsStyle.PageSecondaryTextColor(GHApp.DarkMode);
                foreach (int[] line in lines)
                {
                    StackLayout row = new StackLayout();
                    row.Orientation = StackOrientation.Horizontal;
                    row.Spacing = GHKeyBindingsPageLayout.LegendEntryGap;
                    row.HeightRequest = GHKeyBindingsPageLayout.LegendLineHeight;
                    if (line != null)
                    {
                        foreach (int index in line)
                        {
                            if (index < 0 || index >= _legendTexts.Count || index >= _legendColors.Count)
                                continue;
                            StackLayout entry = new StackLayout();
                            entry.Orientation = StackOrientation.Horizontal;
                            entry.Spacing = GHKeyBindingsPageLayout.LegendSwatchGap;
                            entry.VerticalOptions = LayoutOptions.Center;
                            View swatch = KeyBindingsStyle.CreateSwatch(_legendColors[index], 2);
                            swatch.WidthRequest = GHKeyBindingsPageLayout.LegendSwatchWidth;
                            swatch.HeightRequest = GHKeyBindingsPageLayout.LegendSwatchWidth;
                            swatch.VerticalOptions = LayoutOptions.Center;
                            entry.Children.Add(swatch);
                            Label name = new Label();
                            name.Text = _legendTexts[index];
                            name.FontFamily = "LatoRegular";
                            name.FontSize = GHKeyBindingsPageLayout.LegendFontSize;
                            name.TextColor = textColor;
                            name.LineBreakMode = LineBreakMode.NoWrap;
                            name.VerticalOptions = LayoutOptions.Center;
                            entry.Children.Add(name);
                            row.Children.Add(entry);
                        }
                    }
                    LegendLayout.Children.Add(row);
                }
                _legendLines = lines;
                _legendDirty = false;
            }
            SetVisible(LegendLayout, show);
        }

        private static bool SameLegendLines(int[][] a, int[][] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            int i;
            for (i = 0; i < a.Length; i++)
            {
                int[] x = a[i];
                int[] y = b[i];
                if (x == null || y == null || x.Length != y.Length)
                    return false;
                int j;
                for (j = 0; j < x.Length; j++)
                {
                    if (x[j] != y[j])
                        return false;
                }
            }
            return true;
        }

        /* The selection bar: the buttons beside or under the text, their padding, font size and spacing, and their
           glyphs */
        private void ApplyInspector(GHKeyBindingsPageLayout layout)
        {
            ArrangeInspector(layout.InspectorOneRow);
            foreach (GHFlatButton button in new GHFlatButton[] { ChangeButton, AddKeyButton, ClearButton, RestoreButton,
                ShowInActionsButton })
            {
                button.HorizontalTextPadding = layout.InspectorButtonPadding;
                button.FontSize = layout.InspectorButtonFontSize;
            }
            if (Math.Abs(InspectorButtonsLayout.Spacing - layout.InspectorButtonSpacing) >= 0.01)
                InspectorButtonsLayout.Spacing = layout.InspectorButtonSpacing;
            if (_pageLayout == null || layout.InspectorGlyphs != _pageLayout.InspectorGlyphs)
            {
                bool glyphs = layout.InspectorGlyphs;
                ChangeButton.Glyph = glyphs ? ChangeGlyph : null;
                AddKeyButton.Glyph = glyphs ? AddGlyph : null;
                ClearButton.Glyph = glyphs ? ClearGlyph : null;
                RestoreButton.Glyph = glyphs ? RestoreGlyph : null;
            }
        }

        /* The gaps above the rows as margins, the keyboard's height, and whether the column scrolls. In the one-column
           form the column starts a gap below the search box. */
        private void ApplyColumn(GHKeyBindingsPageLayout layout)
        {
            double top = layout.SidePanel ? 0 : layout.RowGap;
            MoveLeftColumn(layout.Scroll);
            SetTopMargin(LeftScroll, layout.Scroll ? top : 0);
            SetTopMargin(LeftColumn, layout.Scroll ? 0 : top);
            SetTopMargin(KeyboardCanvas, layout.RowGap);
            SetTopMargin(LegendLayout, layout.RowGap);
            SetTopMargin(InspectorCard, layout.RowGap);
            double height = Math.Max(MinCanvasHeight, Math.Floor(layout.KeyboardHeight));
            if (Math.Abs(KeyboardCanvas.HeightRequest - height) >= 0.5)
                KeyboardCanvas.HeightRequest = height;
        }

        /* The keyboard column fills the content area's left column, and scrolls only when it does not fit there */
        private void MoveLeftColumn(bool intoScrollView)
        {
            if (intoScrollView)
            {
                if (ReferenceEquals(LeftColumn.Parent, ContentGrid))
                {
                    ContentGrid.Children.Remove(LeftColumn);
                    LeftScroll.Content = LeftColumn;
                }
            }
            else if (ReferenceEquals(LeftColumn.Parent, LeftScroll))
            {
                LeftScroll.Content = null;
                Grid.SetRow(LeftColumn, 1);
                Grid.SetColumn(LeftColumn, 0);
                /* Under the backdrop and the dropdown */
                ContentGrid.Children.Insert(ContentGrid.Children.IndexOf(LeftScroll) + 1, LeftColumn);
            }
            SetVisible(LeftScroll, intoScrollView);
        }

        private static void SetVisible(VisualElement view, bool visible)
        {
            if (view.IsVisible != visible)
                view.IsVisible = visible;
        }

        /* Changes under 0.5 DIP are skipped */
        private static void SetWidthRequest(VisualElement view, double width)
        {
            if (Math.Abs(view.WidthRequest - width) >= 0.5)
                view.WidthRequest = width;
        }

        private static void SetHeightRequest(VisualElement view, double height)
        {
            if (Math.Abs(view.HeightRequest - height) >= 0.5)
                view.HeightRequest = height;
        }

        private static void SetTopMargin(View view, double top)
        {
            Thickness margin = new Thickness(0, top, 0, 0);
            if (!view.Margin.Equals(margin))
                view.Margin = margin;
        }

        /* ---------- The search dropdown of the one-column form ---------- */

        /* The actions list is shown: the side panel, or the open dropdown of the one-column form */
        private bool IsActionListShown
        {
            get { return _sidePanel || _dropdownOpen; }
        }

        /* Copies _shownItems into the list's collection, in place with one Reset when they differ. On iOS the
           collection is kept empty while the list is hidden: there rows under a hidden ancestor measure 0 high, and
           the list would create every one of them. */
        private void SyncActionList()
        {
#if GNH_MAUI && IOS
            // WORKAROUND(WA-MAUI-0039): CollectionView under a hidden ancestor creates every row on iOS
            if (!IsActionListShown)
            {
                if (_items.Count > 0)
                    _items.ReplaceAll(null);
                return;
            }
#endif
            bool same = _shownItems.Count == _items.Count;
            int i;
            for (i = 0; same && i < _shownItems.Count; i++)
                same = ReferenceEquals(_shownItems[i], _items[i]);
            if (!same)
                _items.ReplaceAll(_shownItems);
        }

        private void OpenDropdown(bool focusEntry)
        {
            if (_sidePanel || _pageLayout == null)
                return;
            if (!_dropdownOpen)
            {
                _dropdownOpen = true;
                DropdownBackdrop.IsVisible = true;
                ActionPanel.IsVisible = true;
                SearchTapCatcher.IsVisible = false;
#if GNH_MAUI && IOS
                // WORKAROUND(WA-MAUI-0039): CollectionView under a hidden ancestor creates every row on iOS
                SyncActionList();
#endif
#if GNH_MAUI && IOS
                // WORKAROUND(WA-MAUI-0038): CollectionView shows no items after a hidden ancestor is shown on iOS
                PostToUiThread(RelayoutActionsList);
#endif
            }
            if (focusEntry && !SearchEntry.IsFocused)
                SearchEntry.Focus();
        }

        /* Keeps the search text and takes the focus out of the box */
        private void CloseDropdown()
        {
            if (!_dropdownOpen)
                return;
            bool focused = SearchEntry.IsFocused;
            _dropdownOpen = false;
            _pendingScrollItem = null;
#if GNH_MAUI && IOS
            // WORKAROUND(WA-MAUI-0039): CollectionView under a hidden ancestor creates every row on iOS
            SyncActionList();
#endif
            ActionPanel.IsVisible = false;
            DropdownBackdrop.IsVisible = false;
            SearchTapCatcher.IsVisible = true;
            if (focused)
                SearchEntry.Unfocus();
            /* A held form is decided anew; with an on-screen keyboard open, by the size event when it has closed */
            if (_formHeld && (GHApp.IsDesktop || !focused))
                RequestLeftColumnLayout();
        }

        /* From the constructor, once the list has its items source: on iOS the list's relayout, then, on every platform,
           the scroll that waits for the list's first size; posted in that order, so that the scroll comes after the
           relayout */
        private void AttachActionsListRelayout()
        {
#if GNH_MAUI && IOS
            // WORKAROUND(WA-MAUI-0038): CollectionView shows no items after a hidden ancestor is shown on iOS
            ActionsView.SizeChanged += (s, e) =>
            {
                /* Posted: the native frame is set after SizeChanged */
                if (ActionPanel.IsVisible)
                    PostToUiThread(RelayoutActionsList);
            };
#endif
            ActionsView.SizeChanged += (s, e) =>
            {
                if (_pendingScrollItem != null && ActionsView.Width > 0 && ActionsView.Height > 0)
                    PostToUiThread(ScrollToPendingItem);
            };
        }

        /* Scrolls the shown list to _pendingScrollItem once the list has a size; until then the item waits for the
           list's SizeChanged */
        private void ScrollToPendingItem()
        {
            try
            {
                KeyBindingsListItem item = _pendingScrollItem;
                if (item == null)
                    return;
                if (!IsActionListShown)
                {
                    _pendingScrollItem = null;
                    return;
                }
                if (ActionsView.Width <= 0 || ActionsView.Height <= 0)
                    return;
                _pendingScrollItem = null;
                ActionsView.ScrollTo(item, null, ScrollToPosition.Center, false);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

#if GNH_MAUI && IOS
        // WORKAROUND(WA-MAUI-0038): CollectionView shows no items after a hidden ancestor is shown on iOS
        /* Lays the native list out again for its current size and reloads its cells */
        private void RelayoutActionsList()
        {
            try
            {
                UIKit.UICollectionView collectionView = FindCollectionView(ActionsView.Handler?.PlatformView as UIKit.UIView);
                if (collectionView == null || collectionView.Bounds.Width <= 0 || collectionView.Bounds.Height <= 0)
                    return;
                collectionView.CollectionViewLayout?.InvalidateLayout();
                collectionView.ReloadData();
                collectionView.LayoutIfNeeded();
#if DEBUG
                GHApp.MaybeWriteGHLog("KeyBindingsPage: list relayout " + collectionView.Bounds.Width.ToString("F0", CultureInfo.InvariantCulture)
                    + "x" + collectionView.Bounds.Height.ToString("F0", CultureInfo.InvariantCulture) + ", "
                    + collectionView.VisibleCells.Length.ToString(CultureInfo.InvariantCulture) + " visible cells");
#endif
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* The view itself or its first UICollectionView descendant */
        private static UIKit.UICollectionView FindCollectionView(UIKit.UIView view)
        {
            if (view == null)
                return null;
            UIKit.UICollectionView collectionView = view as UIKit.UICollectionView;
            if (collectionView != null)
                return collectionView;
            UIKit.UIView[] subviews = view.Subviews;
            if (subviews == null)
                return null;
            foreach (UIKit.UIView subview in subviews)
            {
                UIKit.UICollectionView found = FindCollectionView(subview);
                if (found != null)
                    return found;
            }
            return null;
        }
#endif

        private void SearchTapCatcher_Tapped(object sender, EventArgs e)
        {
            try
            {
                OpenDropdown(true);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* The chevron opens the dropdown without focusing the entry, so that a touch device shows no on-screen
           keyboard */
        private void SearchDropButton_Tapped(object sender, EventArgs e)
        {
            try
            {
                AppUtils.PlayButtonClickedSound();
                if (_dropdownOpen)
                    CloseDropdown();
                else
                    OpenDropdown(false);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* The tap is used up and selects no key */
        private void DropdownBackdrop_Tapped(object sender, EventArgs e)
        {
            try
            {
                CloseDropdown();
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        /* Enter in the open dropdown with a search selects the first matching action and closes the dropdown */
        private void SearchEntry_Completed(object sender, EventArgs e)
        {
            try
            {
                if (_sidePanel || !_dropdownOpen || (SearchEntry.Text ?? "").Trim().Length == 0)
                    return;
                int i;
                for (i = 0; i < _shownItems.Count; i++)
                {
                    KeyBindingsListItem item = _shownItems[i];
                    if (item == null || item.IsHeader)
                        continue;
                    AppUtils.PlayButtonClickedSound();
                    OnItemTapped(item);
                    CloseDropdown();
                    return;
                }
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }
    }
}
