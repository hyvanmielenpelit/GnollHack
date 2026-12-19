using System;
using System.Collections.Generic;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.Shapes;

namespace GnollHackM
#else
using Xamarin.Forms;

namespace GnollHackX.Controls
#endif
{
    /* A row of mutually exclusive choices in one rounded outline, with dividers between the segments. The selected
       segment is filled with the accent color and its text is bold in the contrasting color; the others are on the
       plate color. On desktop a hovered segment is shaded. Segments can be hidden, and marked with a dot at their top
       right. Built in code from a Grid, a Border (MAUI) or Frame (Xamarin), Labels and tap gestures; the dividers are
       filled content views and the dots rounded borders, never a BoxView or a Shape, each of which is a Win2D control on
       Windows. UI thread only. */
    public sealed class GHSegmentedControl : ContentView
    {
        public const double DesktopSegmentHeight = 36;
        public const double TouchSegmentHeight = 44;
        public const double OutlineCornerRadius = 6;
        public const double SegmentTextPadding = 16;
        public const double SegmentFontSize = 14;
        public const double MarkerSize = 5;
        private const double MarkerMargin = 3;

        private sealed class Segment
        {
            public View Container;
            public Label Label;
            public View Divider;
            public View Marker;
            public bool Visible = true;
            public bool Marked;
        }

        private readonly Grid _grid = new Grid();
        private readonly List<Segment> _segments = new List<Segment>();
        private readonly List<string> _items = new List<string>();
#if GNH_MAUI
        private readonly Border _outline = new Border();
#else
        private readonly Frame _outline = new Frame();
#endif
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private bool _darkMode;
        private double _segmentHeight;
        private double _textPadding = SegmentTextPadding;
        private double _fontSize = SegmentFontSize;

        /* Raised when the user chooses a segment other than the selected one; not when SelectedIndex is set in code */
        public event EventHandler SelectedIndexChanged;

        public GHSegmentedControl()
        {
            _darkMode = GHApp.DarkMode;
            _segmentHeight = GHApp.IsDesktop ? DesktopSegmentHeight : TouchSegmentHeight;
            _grid.ColumnSpacing = 0;
            _grid.RowSpacing = 0;
            _grid.Padding = new Thickness(0);
            _grid.HorizontalOptions = LayoutOptions.Start;
            _grid.VerticalOptions = LayoutOptions.Fill;
#if GNH_MAUI
            _outline.StrokeThickness = 1;
            _outline.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(OutlineCornerRadius) };
            _outline.Padding = new Thickness(0);
#else
            _outline.CornerRadius = (float)OutlineCornerRadius;
            _outline.Padding = new Thickness(0);
            _outline.HasShadow = false;
            _outline.IsClippedToBounds = true;
#endif
            _outline.BackgroundColor = GHColors.Transparent;
            _outline.HorizontalOptions = LayoutOptions.Start;
            _outline.VerticalOptions = LayoutOptions.Center;
            _outline.Content = _grid;
            HorizontalOptions = LayoutOptions.Start;
            VerticalOptions = LayoutOptions.Center;
            Content = _outline;
            UpdateColors();
        }

        /* The accent fill of selected items on the Key Bindings screen: a deep gold on parchment, a light silver on
           dark marble */
        public static Color AccentColor(bool dark)
        {
            return dark ? Color.FromRgba(0xC9 / 255.0, 0xCC / 255.0, 0xD1 / 255.0, 1.0)
                : FromArgb(GHKeyBindingsPalette.Accent);
        }

        /* A 0xAARRGGBB value of GHKeyBindingsPalette as a color */
        public static Color FromArgb(uint argb)
        {
            return Color.FromRgba(((argb >> 16) & 0xFF) / 255.0, ((argb >> 8) & 0xFF) / 255.0, (argb & 0xFF) / 255.0,
                ((argb >> 24) & 0xFF) / 255.0);
        }

        /* The fill under unselected segments and flat buttons: a near-opaque cream on parchment, a translucent gray on
           dark marble */
        public static Color PlateColor(bool dark)
        {
            return dark ? Color.FromRgba(0x66 / 255.0, 0x66 / 255.0, 0x6A / 255.0, 0.33)
                : FromArgb(GHKeyBindingsPalette.ControlPlate);
        }

        /* Text on the accent fill: white on the gold (5.4:1), near-black on the silver (11.7:1) */
        public static Color AccentTextColor(bool dark)
        {
            return dark ? Color.FromRgba(0x11 / 255.0, 0x11 / 255.0, 0x11 / 255.0, 1.0) : GHColors.White;
        }

        /* Control outlines: a dark warm brown on parchment and a mid gray on dark marble, both at least 3:1 */
        public static Color OutlineColor(bool dark)
        {
            return dark ? Color.FromRgba(0x8A / 255.0, 0x8A / 255.0, 0x8A / 255.0, 1.0)
                : FromArgb(GHKeyBindingsPalette.Outline);
        }

        public static Color BodyTextColor(bool dark)
        {
            return dark ? GHColors.White : GHColors.Black;
        }

        /* The plate of a hovered segment or flat button */
        public static Color HoverColor(bool dark)
        {
            return dark ? Color.FromRgba(0x84 / 255.0, 0x84 / 255.0, 0x8A / 255.0, 0.42)
                : FromArgb(GHKeyBindingsPalette.ControlPlateHover);
        }

        private static Color DividerColor(bool dark)
        {
            return dark ? Color.FromRgba(0x8A / 255.0, 0x8A / 255.0, 0x8A / 255.0, 0.6) : Color.FromRgba(0x5A / 255.0, 0x46 / 255.0, 0x30 / 255.0, 0.6);
        }

        /* The segment texts; setting them rebuilds the control, shows every segment and clears the selection when it
           no longer exists */
        public IList<string> Items
        {
            get { return _items.AsReadOnly(); }
            set
            {
                _items.Clear();
                if (value != null)
                    _items.AddRange(value);
                Build();
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int index = value >= 0 && value < _segments.Count ? value : -1;
                if (index == _selectedIndex)
                    return;
                _selectedIndex = index;
                UpdateVisuals();
            }
        }

        /* Follows GHApp.DarkMode at construction */
        public bool DarkMode
        {
            get { return _darkMode; }
            set
            {
                if (_darkMode == value)
                    return;
                _darkMode = value;
                UpdateColors();
            }
        }

        /* 36 DIP on desktop, 44 DIP on touch platforms */
        public double SegmentHeight
        {
            get { return _segmentHeight; }
            set
            {
                if (value <= 0 || Math.Abs(_segmentHeight - value) < 0.01)
                    return;
                _segmentHeight = value;
                foreach (Segment s in _segments)
                    s.Container.HeightRequest = _segmentHeight - 2;
            }
        }

        /* The room on each side of a segment's text; SegmentTextPadding by default */
        public double TextPadding
        {
            get { return _textPadding; }
            set
            {
                if (value < 0 || Math.Abs(_textPadding - value) < 0.01)
                    return;
                _textPadding = value;
                foreach (Segment s in _segments)
                    s.Label.Margin = new Thickness(_textPadding, 0, _textPadding, 0);
            }
        }

        /* The font size of the segments' texts; SegmentFontSize by default */
        public double FontSize
        {
            get { return _fontSize; }
            set
            {
                if (value <= 0 || Math.Abs(_fontSize - value) < 0.01)
                    return;
                _fontSize = value;
                foreach (Segment s in _segments)
                    s.Label.FontSize = _fontSize;
            }
        }

        /* Replaces the texts in place, keeping the selection and the hidden and marked segments, when the count is
           unchanged; otherwise the same as setting Items. Raises no SelectedIndexChanged. */
        public void SetItemTexts(IList<string> texts)
        {
            int count = texts != null ? texts.Count : 0;
            if (_segments.Count == 0 || count != _segments.Count)
            {
                Items = texts;
                return;
            }
            int i;
            for (i = 0; i < count; i++)
            {
                _items[i] = texts[i];
                _segments[i].Label.Text = texts[i] ?? "";
            }
        }

        public int Count
        {
            get { return _segments.Count; }
        }

        public bool IsSegmentVisible(int index)
        {
            return index >= 0 && index < _segments.Count && _segments[index].Visible;
        }

        public void SetSegmentVisible(int index, bool visible)
        {
            if (index < 0 || index >= _segments.Count || _segments[index].Visible == visible)
                return;
            _segments[index].Visible = visible;
            if (!visible && _hoverIndex == index)
                _hoverIndex = -1;
            UpdateVisibility();
            UpdateVisuals();
        }

        public bool IsSegmentMarked(int index)
        {
            return index >= 0 && index < _segments.Count && _segments[index].Marked;
        }

        /* A marked segment shows a MarkerSize dot at its top right, in the accent color, or in the accent's text color on
           the selected segment; the dot takes no room and lets taps through */
        public void SetSegmentMarked(int index, bool marked)
        {
            if (index < 0 || index >= _segments.Count || _segments[index].Marked == marked)
                return;
            Segment s = _segments[index];
            s.Marked = marked;
            s.Marker.IsVisible = s.Visible && s.Marked;
        }

        private void Build()
        {
            _grid.Children.Clear();
            _grid.ColumnDefinitions.Clear();
            _segments.Clear();
            _hoverIndex = -1;
            if (_selectedIndex >= _items.Count)
                _selectedIndex = -1;

            int column = 0;
            int i;
            for (i = 0; i < _items.Count; i++)
            {
                Segment segment = new Segment();
                if (i > 0)
                {
                    ContentView divider = new ContentView();
                    divider.WidthRequest = 1;
                    divider.InputTransparent = true;
                    divider.VerticalOptions = LayoutOptions.Fill;
                    divider.HorizontalOptions = LayoutOptions.Fill;
                    _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    Grid.SetColumn(divider, column++);
                    _grid.Children.Add(divider);
                    segment.Divider = divider;
                }

                Label label = new Label();
                label.Text = _items[i] ?? "";
                label.FontFamily = "LatoRegular";
                label.FontSize = _fontSize;
                label.HorizontalTextAlignment = TextAlignment.Center;
                label.VerticalTextAlignment = TextAlignment.Center;
                label.HorizontalOptions = LayoutOptions.Center;
                label.VerticalOptions = LayoutOptions.Center;
                label.Margin = new Thickness(_textPadding, 0, _textPadding, 0);
                label.LineBreakMode = LineBreakMode.NoWrap;
                label.InputTransparent = true;
                segment.Label = label;

#if GNH_MAUI
                Border container = new Border();
                container.StrokeThickness = 0;
                container.Padding = new Thickness(0);
                container.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(0) };
#else
                ContentView container = new ContentView();
                container.Padding = new Thickness(0);
#endif
                container.Content = label;
                container.HeightRequest = _segmentHeight - 2;
                container.VerticalOptions = LayoutOptions.Fill;
                container.HorizontalOptions = LayoutOptions.Fill;
                container.BackgroundColor = GHColors.Transparent;
                segment.Container = container;

                int index = i;
                TapGestureRecognizer tap = new TapGestureRecognizer();
                tap.Tapped += (s, e) => OnSegmentTapped(index);
                container.GestureRecognizers.Add(tap);
#if GNH_MAUI
                if (GHApp.IsDesktop)
                {
                    PointerGestureRecognizer pointer = new PointerGestureRecognizer();
                    pointer.PointerEntered += (s, e) => SetHover(index);
                    pointer.PointerExited += (s, e) =>
                    {
                        if (_hoverIndex == index)
                            SetHover(-1);
                    };
                    container.GestureRecognizers.Add(pointer);
                }
#endif
                UIUtils.SetViewCursorOnHandler(container, GameCursorType.Info);

#if GNH_MAUI
                Border marker = new Border();
                marker.StrokeThickness = 0;
                marker.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(MarkerSize / 2) };
#else
                Frame marker = new Frame();
                marker.CornerRadius = (float)(MarkerSize / 2);
                marker.HasShadow = false;
                marker.IsClippedToBounds = true;
#endif
                marker.Padding = new Thickness(0);
                marker.WidthRequest = MarkerSize;
                marker.HeightRequest = MarkerSize;
                marker.HorizontalOptions = LayoutOptions.End;
                marker.VerticalOptions = LayoutOptions.Start;
                marker.Margin = new Thickness(0, MarkerMargin, MarkerMargin, 0);
                marker.InputTransparent = true;
                marker.IsVisible = false;
                segment.Marker = marker;

                _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(container, column);
                Grid.SetColumn(marker, column);
                column++;
                _grid.Children.Add(container);
                _grid.Children.Add(marker);
                _segments.Add(segment);
            }
            UpdateVisibility();
            UpdateColors();
        }

        private void OnSegmentTapped(int index)
        {
            try
            {
                if (!IsEnabled || index < 0 || index >= _segments.Count || !_segments[index].Visible || index == _selectedIndex)
                    return;
                _selectedIndex = index;
                UpdateVisuals();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null)
                    handler(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void SetHover(int index)
        {
            if (_hoverIndex == index)
                return;
            _hoverIndex = index;
            UpdateVisuals();
        }

        /* Hidden segments take no room; a divider shows only between two shown segments; the end segments get the
           outline's rounding */
        private void UpdateVisibility()
        {
            int first = -1;
            int last = -1;
            int i;
            for (i = 0; i < _segments.Count; i++)
            {
                if (!_segments[i].Visible)
                    continue;
                if (first < 0)
                    first = i;
                last = i;
            }
            bool seenVisible = false;
            for (i = 0; i < _segments.Count; i++)
            {
                Segment s = _segments[i];
                s.Container.IsVisible = s.Visible;
                s.Marker.IsVisible = s.Visible && s.Marked;
                if (s.Divider != null)
                    s.Divider.IsVisible = s.Visible && seenVisible;
                if (s.Visible)
                    seenVisible = true;
#if GNH_MAUI
                double r = OutlineCornerRadius - 1;
                double left = i == first ? r : 0;
                double right = i == last ? r : 0;
                ((Border)s.Container).StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(left, right, left, right) };
#endif
            }
        }

        private void UpdateColors()
        {
            bool dark = _darkMode;
#if GNH_MAUI
            _outline.Stroke = new SolidColorBrush(OutlineColor(dark));
#else
            _outline.BorderColor = OutlineColor(dark);
#endif
            Color divider = DividerColor(dark);
            foreach (Segment s in _segments)
            {
                if (s.Divider != null)
                    s.Divider.BackgroundColor = divider;
            }
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            bool dark = _darkMode;
            Color accent = AccentColor(dark);
            Color accentText = AccentTextColor(dark);
            Color text = BodyTextColor(dark);
            Color hover = HoverColor(dark);
            Color plate = PlateColor(dark);
            int i;
            for (i = 0; i < _segments.Count; i++)
            {
                Segment s = _segments[i];
                bool selected = i == _selectedIndex;
                s.Container.BackgroundColor = selected ? accent : i == _hoverIndex ? hover : plate;
                s.Label.TextColor = selected ? accentText : text;
                s.Label.FontFamily = selected ? "LatoBold" : "LatoRegular";
                s.Marker.BackgroundColor = selected ? accentText : accent;
            }
        }
    }
}
