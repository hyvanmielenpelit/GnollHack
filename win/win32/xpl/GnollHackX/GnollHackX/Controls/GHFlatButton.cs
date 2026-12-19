using System;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.Shapes;

namespace GnollHackM
#else
using Xamarin.Forms;

namespace GnollHackX.Controls
#endif
{
    /* A flat outlined button in the look of GHSegmentedControl: Lato 14 on its plate color in a rounded 1 DIP outline,
       its width from the text. On desktop a hovered button is shaded; a pressed one is shaded more. The accent style
       is filled with the accent color. A disabled button keeps its plate and outline, dims its text, and raises no
       Clicked. Built in code from a Border (MAUI)
       or Frame (Xamarin), a Label and gestures. An optional glyph of DejaVu Sans Mono, or a drawn icon, goes left of
       the text, in its color; with no text, the glyph or icon shows alone, centered. UI thread only. */
    public sealed class GHFlatButton : ContentView
    {
        public const double DesktopHeight = 36;
        public const double TouchHeight = 44;
        public const double OutlineCornerRadius = 6;
        public const double TextPadding = 16;
        public const double ButtonFontSize = 14;
        public const double DisabledTextAlpha = 0.5;
        public const double GlyphFontSize = 16;
        public const double GlyphSpacing = 6;

        private readonly Label _label = new Label();
        private readonly Label _glyph = new Label();
        private readonly Image _icon = new Image();
        private GHButtonIcon _iconKind = GHButtonIcon.None;
        private GHButtonIcon _shownIcon = GHButtonIcon.None;
        private Color _shownIconColor;
#if GNH_MAUI
        private readonly Border _box = new Border();
#else
        private readonly Frame _box = new Frame();
#endif
        private bool _darkMode;
        private bool _isAccent;
        private bool _hover;
        private bool _pressed;
        private StackLayout _row;
        private double _horizontalTextPadding = TextPadding;
        private double _fontSize = ButtonFontSize;

        public event EventHandler Clicked;

        public GHFlatButton()
        {
            _darkMode = GHApp.DarkMode;
            _label.FontFamily = "LatoRegular";
            _label.FontSize = ButtonFontSize;
            _label.HorizontalTextAlignment = TextAlignment.Center;
            _label.VerticalTextAlignment = TextAlignment.Center;
            _label.HorizontalOptions = LayoutOptions.Center;
            _label.VerticalOptions = LayoutOptions.Center;
            _label.LineBreakMode = LineBreakMode.NoWrap;
            _label.Margin = new Thickness(TextPadding, 0, TextPadding, 0);
            _label.InputTransparent = true;
            _glyph.FontFamily = "DejaVuSansMono";
            _glyph.FontSize = GlyphFontSize;
            _glyph.LineBreakMode = LineBreakMode.NoWrap;
            _glyph.VerticalTextAlignment = TextAlignment.Center;
            _glyph.VerticalOptions = LayoutOptions.Center;
            _glyph.InputTransparent = true;
            _glyph.Margin = new Thickness(0, 0, GlyphSpacing, 0);
            _glyph.IsVisible = false;
            double iconSize = GHApp.IsDesktop ? GHButtonIcons.DesktopIconSize : GHButtonIcons.TouchIconSize;
            _icon.WidthRequest = iconSize;
            _icon.HeightRequest = iconSize;
            _icon.Aspect = Aspect.AspectFit;
            _icon.VerticalOptions = LayoutOptions.Center;
            _icon.InputTransparent = true;
            _icon.Margin = new Thickness(0, 0, GlyphSpacing, 0);
            _icon.IsVisible = false;
#if GNH_MAUI
            _box.StrokeThickness = 1;
            _box.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(OutlineCornerRadius) };
#else
            _box.CornerRadius = (float)OutlineCornerRadius;
            _box.HasShadow = false;
            _box.IsClippedToBounds = true;
#endif
            _box.Padding = new Thickness(0);
            _box.HeightRequest = GHApp.IsDesktop ? DesktopHeight : TouchHeight;
            _box.HorizontalOptions = LayoutOptions.Start;
            _box.VerticalOptions = LayoutOptions.Center;
            _box.Content = _label;

            TapGestureRecognizer tap = new TapGestureRecognizer();
            tap.Tapped += Box_Tapped;
            _box.GestureRecognizers.Add(tap);
#if GNH_MAUI
            PointerGestureRecognizer pointer = new PointerGestureRecognizer();
            if (GHApp.IsDesktop)
            {
                pointer.PointerEntered += (s, e) => SetHover(true);
                pointer.PointerExited += (s, e) =>
                {
                    SetHover(false);
                    SetPressed(false);
                };
            }
            pointer.PointerPressed += (s, e) => SetPressed(true);
            pointer.PointerReleased += (s, e) => SetPressed(false);
            _box.GestureRecognizers.Add(pointer);
#endif
            UIUtils.SetViewCursorOnHandler(_box, GameCursorType.Info);

            HorizontalOptions = LayoutOptions.Start;
            VerticalOptions = LayoutOptions.Center;
            Content = _box;
            UpdateColors();
        }

        public string Text
        {
            get { return _label.Text; }
            set
            {
                _label.Text = value;
                UpdateGlyphOnly();
#if GNH_AVALONIA
                UpdateWidth();
#endif
            }
        }

        /* A glyph left of the text; null or empty for none. A button that is given a glyph holds the glyph and the
           text in a row; one that never is keeps the text alone. */
        public string Glyph
        {
            get { return _glyph.Text; }
            set
            {
                bool hasGlyph = !string.IsNullOrEmpty(value);
                if (hasGlyph)
                    EnsureRow();
                _glyph.Text = value;
                _glyph.IsVisible = hasGlyph && _iconKind == GHButtonIcon.None;
                UpdateGlyphOnly();
#if GNH_AVALONIA
                UpdateWidth();
#endif
            }
        }

        /* A drawn icon left of the text, in the text's color; None for none. An icon hides the glyph. */
        public GHButtonIcon Icon
        {
            get { return _iconKind; }
            set
            {
                if (_iconKind == value)
                    return;
                _iconKind = value;
                bool hasIcon = value != GHButtonIcon.None;
                if (hasIcon)
                    EnsureRow();
                _icon.IsVisible = hasIcon;
                _glyph.IsVisible = !hasIcon && !string.IsNullOrEmpty(_glyph.Text);
                UpdateGlyphOnly();
#if GNH_AVALONIA
                UpdateWidth();
#endif
                UpdateColors();
            }
        }

        /* Holds the glyph, the icon and the text in a row, built the first time a glyph or an icon is given */
        private void EnsureRow()
        {
            if (_row != null)
                return;
            StackLayout row = new StackLayout();
            row.Orientation = StackOrientation.Horizontal;
            row.Spacing = 0;
            row.HorizontalOptions = LayoutOptions.Center;
            row.VerticalOptions = LayoutOptions.Center;
            row.InputTransparent = true;
            row.Margin = new Thickness(_horizontalTextPadding, 0, _horizontalTextPadding, 0);
            _box.Content = null;
            _label.Margin = new Thickness(0);
            row.Children.Add(_glyph);
            row.Children.Add(_icon);
            row.Children.Add(_label);
            _box.Content = row;
            _row = row;
        }

        /* A glyph or icon with no text shows alone: centered with no spacing after it, the empty label hidden, and the
           outline as wide as the button, so a WidthRequest makes it square. A button with text, or without a glyph or
           icon, keeps its form. */
        private void UpdateGlyphOnly()
        {
            bool hasSymbol = _iconKind != GHButtonIcon.None || !string.IsNullOrEmpty(_glyph.Text);
            bool glyphOnly = _row != null && hasSymbol && string.IsNullOrEmpty(_label.Text);
            _label.IsVisible = !glyphOnly;
            Thickness symbolMargin = new Thickness(0, 0, glyphOnly ? 0 : GlyphSpacing, 0);
            _glyph.Margin = symbolMargin;
            _icon.Margin = symbolMargin;
            _box.HorizontalOptions = glyphOnly ? LayoutOptions.Fill : LayoutOptions.Start;
        }

        /* Filled with the accent color, for a primary action */
        public bool IsAccent
        {
            get { return _isAccent; }
            set
            {
                if (_isAccent == value)
                    return;
                _isAccent = value;
                UpdateColors();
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
        public double ButtonHeight
        {
            get { return _box.HeightRequest; }
            set
            {
                if (value > 0)
                    _box.HeightRequest = value;
            }
        }

        /* The room left and right of the content; TextPadding by default */
        public double HorizontalTextPadding
        {
            get { return _horizontalTextPadding; }
            set
            {
                if (value < 0 || Math.Abs(_horizontalTextPadding - value) < 0.01)
                    return;
                _horizontalTextPadding = value;
                Thickness margin = new Thickness(_horizontalTextPadding, 0, _horizontalTextPadding, 0);
                if (_row != null)
                    _row.Margin = margin;
                else
                    _label.Margin = margin;
#if GNH_AVALONIA
                UpdateWidth();
#endif
            }
        }

        /* The font size of the text, not of the glyph; ButtonFontSize by default */
        public double FontSize
        {
            get { return _fontSize; }
            set
            {
                if (value <= 0 || Math.Abs(_fontSize - value) < 0.01)
                    return;
                _fontSize = value;
                _label.FontSize = _fontSize;
#if GNH_AVALONIA
                UpdateWidth();
#endif
            }
        }

#if GNH_AVALONIA
        // WORKAROUND(WA-AVALONIA-0031): ACM measures a flat button narrower than its text
        /* The outline's width from Skia widths: the padding on both sides, the glyph or icon and its spacing, the text,
           and the 1 DIP outline on both sides. A glyph or icon alone keeps the width the button is given. A new width
           invalidates the measure of the outline and of every ancestor up to the page, which ACM does not do itself. */
        private void UpdateWidth()
        {
            bool hasIcon = _iconKind != GHButtonIcon.None;
            bool hasGlyph = !hasIcon && !string.IsNullOrEmpty(_glyph.Text);
            bool hasText = !string.IsNullOrEmpty(_label.Text);
            bool glyphOnly = !hasText && _row != null && (hasGlyph || hasIcon);
            bool unmeasurable = (hasText && GHApp.LatoRegular == null)
                || (hasGlyph && GHApp.DejaVuSansMonoTypeface == null);
            double width = -1;
            if (!glyphOnly && !unmeasurable)
            {
                width = 2 * _horizontalTextPadding + 2;
                if (hasText)
                    width += MeasureWidth(_label.Text, GHApp.LatoRegular, _fontSize);
                if (hasGlyph)
                    width += MeasureWidth(_glyph.Text, GHApp.DejaVuSansMonoTypeface, GlyphFontSize) + GlyphSpacing;
                else if (hasIcon)
                    width += _icon.WidthRequest + GlyphSpacing;
                width = Math.Ceiling(width);
            }
            if (Math.Abs(_box.WidthRequest - width) < 0.01)
                return;
            _box.WidthRequest = width;
            Element element = _box;
            while (element != null)
            {
                Microsoft.Maui.IView view = element as Microsoft.Maui.IView;
                if (view != null)
                    view.InvalidateMeasure();
                if (element is Page)
                    break;
                element = element.Parent;
            }
        }

        private static double MeasureWidth(string text, SkiaSharp.SKTypeface typeface, double fontSize)
        {
            using (GHSkiaFontPaint paint = new GHSkiaFontPaint())
            {
                paint.Typeface = typeface;
                paint.TextSize = (float)fontSize;
                return paint.MeasureText(text);
            }
        }
#endif

        protected override void OnPropertyChanged(string propertyName = null)
        {
            base.OnPropertyChanged(propertyName);
            if (propertyName == IsEnabledProperty.PropertyName)
            {
                if (!IsEnabled)
                {
                    _hover = false;
                    _pressed = false;
                }
                UpdateColors();
            }
        }

        private void Box_Tapped(object sender, EventArgs e)
        {
            try
            {
                _pressed = false;
                UpdateColors();
                if (!IsEnabled || !IsVisible)
                    return;
                EventHandler handler = Clicked;
                if (handler != null)
                    handler(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                GHApp.ReportCaughtException(ex);
            }
        }

        private void SetHover(bool hover)
        {
            if (!IsEnabled)
                hover = false;
            if (_hover == hover)
                return;
            _hover = hover;
            UpdateColors();
        }

        private void SetPressed(bool pressed)
        {
            if (!IsEnabled)
                pressed = false;
            if (_pressed == pressed)
                return;
            _pressed = pressed;
            UpdateColors();
        }

        private void UpdateColors()
        {
            bool dark = _darkMode;
            Color stroke;
            Color fill;
            Color text;
            if (!IsEnabled)
            {
                /* Legible but dim: the resting plate and outline, the text at about 3:1 */
                stroke = GHSegmentedControl.OutlineColor(dark);
                fill = GHSegmentedControl.PlateColor(dark);
                text = dark ? Color.FromRgba(1.0, 1.0, 1.0, DisabledTextAlpha)
                    : GHSegmentedControl.FromArgb(GHKeyBindingsPalette.DisabledText);
                _label.FontFamily = _isAccent ? "LatoBold" : "LatoRegular";
            }
            else if (_isAccent)
            {
                stroke = GHSegmentedControl.AccentColor(dark);
                fill = GHSegmentedControl.AccentColor(dark);
                text = GHSegmentedControl.AccentTextColor(dark);
                _label.FontFamily = "LatoBold";
            }
            else
            {
                stroke = GHSegmentedControl.OutlineColor(dark);
                if (_pressed)
                    fill = dark ? Color.FromRgba(0x9C / 255.0, 0x9C / 255.0, 0xA4 / 255.0, 0.50)
                        : GHSegmentedControl.FromArgb(GHKeyBindingsPalette.ControlPlatePressed);
                else if (_hover)
                    fill = GHSegmentedControl.HoverColor(dark);
                else
                    fill = GHSegmentedControl.PlateColor(dark);
                text = GHSegmentedControl.BodyTextColor(dark);
                _label.FontFamily = "LatoRegular";
            }
#if GNH_MAUI
            _box.Stroke = new SolidColorBrush(stroke);
#else
            _box.BorderColor = stroke;
#endif
            _box.BackgroundColor = fill;
            _label.TextColor = text;
            _glyph.TextColor = text;
            UpdateIconSource(text);
            _box.Opacity = IsEnabled && _isAccent && (_pressed || _hover) ? 0.85 : 1.0;
        }

        /* Redraws the icon only when the icon or its color differs from the one shown */
        private void UpdateIconSource(Color color)
        {
            if (_iconKind == GHButtonIcon.None)
            {
                if (_shownIcon != GHButtonIcon.None)
                {
                    _icon.Source = null;
                    _shownIcon = GHButtonIcon.None;
                }
                return;
            }
            if (_shownIcon == _iconKind && _shownIconColor.Equals(color))
                return;
            _icon.Source = GHButtonIcons.ImageSourceFor(_iconKind, color, _icon.WidthRequest);
            _shownIcon = _iconKind;
            _shownIconColor = color;
        }
    }
}
