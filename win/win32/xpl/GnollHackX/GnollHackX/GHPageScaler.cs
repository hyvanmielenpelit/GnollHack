using System;
using System.Collections.Generic;
#if GNH_MAUI
using Microsoft.Maui.Controls;
using GnollHackX;
using Switch = Microsoft.Maui.Controls.Switch;
using Thickness = Microsoft.Maui.Thickness;
using GridLength = Microsoft.Maui.GridLength;

namespace GnollHackM
#else
using Xamarin.Forms;
using GnollHackX.Controls;
using Switch = Xamarin.Forms.Switch;

namespace GnollHackX
#endif
{
    /* The sizes of a view that a GHPageScaler sets */
    [Flags]
    public enum GHScaledParts
    {
        None = 0,
        Size = 1,     /* Width and height requests and their maximums; a grid's absolute rows and columns */
        Margin = 2,
        Padding = 4,
        Spacing = 8,  /* A stack's spacing; a grid's row and column spacing */
        Font = 16,    /* Font size; a CustomLabel's outline width */
        All = Size | Margin | Padding | Spacing | Font,
    }

    /* A view with parts of its own that a GHPageScaler leaves alone; asked before the view is recorded */
    public interface IGHScreenScaledView
    {
        void ConfigureScreenScaling(GHPageScaler scaler);
    }

    /* Records the sizes of the views in a page as their 100% values and sets them to those values times a scale.
       A CustomImageButton is sized as one view; its parts fill it. Switches, check boxes and the controls in
       IsOpaqueControl keep their sizes and are not looked into; views added after Record are not scaled. */
    public sealed class GHPageScaler
    {
        /* The size every platform's font manager gives a control font left unset */
        private const double UnsetFontSize = 14.0;

        private readonly List<Action<double>> _setters = new List<Action<double>>();
        private readonly HashSet<Element> _skipped = new HashSet<Element>();
        private readonly Dictionary<Element, GHScaledParts> _kept = new Dictionary<Element, GHScaledParts>();
        private bool _recorded;
        private double _fitWidth;

        /* The widest fixed WidthRequest recorded, at 100% */
        public double WidestFixedWidth { get; private set; }

        /* The width at 100% that must fit between the page's side borders: WidestFixedWidth unless set */
        public double FitWidth
        {
            get { return _fitWidth > 0.0 ? _fitWidth : WidestFixedWidth; }
            set { _fitWidth = value; }
        }

        /* The page's background, whose border the fit width stays inside; null when it has none */
        internal BackgroundView Background { get; private set; }

        public GHPageScaler()
        {
            AppliedScale = 1.0;
        }

        /* The scale the recorded views show */
        public double AppliedScale { get; private set; }

        /* element and the views in it keep their sizes */
        public void Skip(Element element)
        {
            if (element != null)
                _skipped.Add(element);
        }

        /* The page sets these sizes of element itself */
        public void Keep(Element element, GHScaledParts parts)
        {
            if (element == null)
                return;
            GHScaledParts kept;
            _kept.TryGetValue(element, out kept);
            _kept[element] = kept | parts;
        }

        /* Records the views under root at their current sizes; only the first call records */
        public void Record(Element root)
        {
            if (_recorded)
                return;
            _recorded = true;
            RecordElement(root);
        }

        /* Sets every recorded size to its 100% value times scale; false when the views already show scale */
        public bool Apply(double scale)
        {
            if (GHScreenScaleMath.IsSameScale(scale, AppliedScale))
                return false;
            AppliedScale = scale;
            foreach (Action<double> setter in _setters)
                setter(scale);
            return true;
        }

        private void RecordElement(Element element)
        {
            if (element == null)
                return;
            BackgroundView background = element as BackgroundView;
            if (background != null && Background == null)
                Background = background;
            if (_skipped.Contains(element) || IsOpaqueControl(element))
                return;
            IGHScreenScaledView configured = element as IGHScreenScaledView;
            if (configured != null)
                configured.ConfigureScreenScaling(this);
            GHScaledParts kept;
            _kept.TryGetValue(element, out kept);
            GHScaledParts parts = GHScaledParts.All & ~kept;

            View view = element as View;
            if (view != null)
            {
                if ((parts & GHScaledParts.Size) != 0)
                    RecordSize(view);
                if ((parts & GHScaledParts.Margin) != 0)
                    RecordMargin(view);
                if ((parts & GHScaledParts.Padding) != 0)
                    RecordPadding(view);
                if ((parts & GHScaledParts.Spacing) != 0)
                    RecordSpacing(view);
                if ((parts & GHScaledParts.Font) != 0)
                    RecordFont(view);
            }
            /* A CustomImageButton's grid, canvas, inner button and focus glow fill it */
            if (element is CustomImageButton)
                return;
            RecordChildren(element);
        }

        /* Controls with sizes of their own that this class does not set */
        private static bool IsOpaqueControl(Element element)
        {
            return element is Switch || element is CheckBox
                || element is RowImageButton || element is LabeledImageButton || element is SimpleImageButton
                || element is FileDialogView;
        }

        private void RecordChildren(Element element)
        {
#if GNH_MAUI
            Microsoft.Maui.IVisualTreeElement tree = element as Microsoft.Maui.IVisualTreeElement;
            if (tree == null)
                return;
            foreach (Microsoft.Maui.IVisualTreeElement child in tree.GetVisualChildren())
                RecordElement(child as Element);
#else
            foreach (Element child in ((IElementController)element).LogicalChildren)
                RecordElement(child);
#endif
        }

        private void RecordSize(View view)
        {
            double width = view.WidthRequest;
            if (IsLength(width))
            {
                if (width > WidestFixedWidth)
                    WidestFixedWidth = width;
                _setters.Add(s => { double v = width * s; if (view.WidthRequest != v) view.WidthRequest = v; });
            }
            double height = view.HeightRequest;
            if (IsLength(height))
                _setters.Add(s => { double v = height * s; if (view.HeightRequest != v) view.HeightRequest = v; });
#if GNH_MAUI
            double maxWidth = view.MaximumWidthRequest;
            if (IsLength(maxWidth))
                _setters.Add(s =>
                {
                    double v = maxWidth * s;
                    if (view.MaximumWidthRequest != v)
                        view.MaximumWidthRequest = v;
                });
            double maxHeight = view.MaximumHeightRequest;
            if (IsLength(maxHeight))
                _setters.Add(s =>
                {
                    double v = maxHeight * s;
                    if (view.MaximumHeightRequest != v)
                        view.MaximumHeightRequest = v;
                });
#endif
            Grid grid = view as Grid;
            if (grid == null)
                return;
            foreach (RowDefinition row in grid.RowDefinitions)
            {
                if (!row.Height.IsAbsolute)
                    continue;
                RowDefinition scaledRow = row;
                double rowHeight = row.Height.Value;
                _setters.Add(s =>
                {
                    GridLength v = new GridLength(rowHeight * s);
                    if (!scaledRow.Height.Equals(v))
                        scaledRow.Height = v;
                });
            }
            foreach (ColumnDefinition column in grid.ColumnDefinitions)
            {
                if (!column.Width.IsAbsolute)
                    continue;
                ColumnDefinition scaledColumn = column;
                double columnWidth = column.Width.Value;
                _setters.Add(s =>
                {
                    GridLength v = new GridLength(columnWidth * s);
                    if (!scaledColumn.Width.Equals(v))
                        scaledColumn.Width = v;
                });
            }
        }

        private void RecordMargin(View view)
        {
            Thickness margin = view.Margin;
            if (IsZero(margin))
                return;
            _setters.Add(s =>
            {
                Thickness v = ScaleThickness(margin, s);
                if (!view.Margin.Equals(v))
                    view.Margin = v;
            });
        }

        private void RecordPadding(View view)
        {
            Layout layout = view as Layout;
            if (layout != null)
            {
                Thickness padding = layout.Padding;
                if (!IsZero(padding))
                    _setters.Add(s =>
                    {
                        Thickness v = ScaleThickness(padding, s);
                        if (!layout.Padding.Equals(v))
                            layout.Padding = v;
                    });
                return;
            }
#if GNH_MAUI
            Border border = view as Border;
            if (border != null)
            {
                Thickness padding = border.Padding;
                if (!IsZero(padding))
                    _setters.Add(s =>
                    {
                        Thickness v = ScaleThickness(padding, s);
                        if (!border.Padding.Equals(v))
                            border.Padding = v;
                    });
            }
#endif
        }

        private void RecordSpacing(View view)
        {
#if GNH_MAUI
            StackBase stack = view as StackBase;
#else
            StackLayout stack = view as StackLayout;
#endif
            if (stack != null)
            {
                double spacing = stack.Spacing;
                if (spacing > 0.0)
                    _setters.Add(s => { double v = spacing * s; if (stack.Spacing != v) stack.Spacing = v; });
                return;
            }
            Grid grid = view as Grid;
            if (grid == null)
                return;
            double rowSpacing = grid.RowSpacing;
            if (rowSpacing > 0.0)
                _setters.Add(s => { double v = rowSpacing * s; if (grid.RowSpacing != v) grid.RowSpacing = v; });
            double columnSpacing = grid.ColumnSpacing;
            if (columnSpacing > 0.0)
                _setters.Add(s => { double v = columnSpacing * s; if (grid.ColumnSpacing != v) grid.ColumnSpacing = v; });
        }

        private void RecordFont(View view)
        {
            CustomLabel customLabel = view as CustomLabel;
            if (customLabel != null)
            {
                /* A plain bindable property, 12 when unset; the setters also redraw the label */
                double size = customLabel.FontSize;
                double outline = customLabel.OutlineWidth;
                _setters.Add(s =>
                {
                    double v = GHScreenScaleMath.ScaleFontSize(size, s, UnsetFontSize);
                    if (customLabel.FontSize != v)
                        customLabel.FontSize = v;
                    double o = outline * s;
                    if (customLabel.OutlineWidth != o)
                        customLabel.OutlineWidth = o;
                });
                return;
            }
            CustomImageButton imageButton = view as CustomImageButton;
            if (imageButton != null)
                RecordFontSize(imageButton.FontSizeOwner, Button.FontSizeProperty);
            else if (view is Label)
                RecordFontSize(view, Label.FontSizeProperty);
            else if (view is Button)
                RecordFontSize(view, Button.FontSizeProperty);
            else if (view is Entry)
                RecordFontSize(view, Entry.FontSizeProperty);
            else if (view is Editor)
                RecordFontSize(view, Editor.FontSizeProperty);
            else if (view is Picker)
                RecordFontSize(view, Picker.FontSizeProperty);
        }

        /* An unset font size is neither read nor written while the page shows 100%: before a control has a handler,
           either access stores 0 as its default, which iOS renders larger than 14. Once a scale has been applied, an
           unset size is written as UnsetFontSize times the scale, 100% included. */
        private void RecordFontSize(BindableObject target, BindableProperty property)
        {
            double size = target.IsSet(property) ? (double)target.GetValue(property) : 0.0;
            bool unset = !(size > 0.0) || double.IsInfinity(size);
            _setters.Add(s =>
            {
                bool isSet = target.IsSet(property);
                if (unset && !isSet && GHScreenScaleMath.IsSameScale(s, 1.0))
                    return;
                double v = GHScreenScaleMath.ScaleFontSize(size, s, UnsetFontSize);
                if (isSet && (double)target.GetValue(property) == v)
                    return;
                target.SetValue(property, v);
            });
        }

        /* A set length: not unset (-1), an unset maximum (infinite), NaN or 0 */
        private static bool IsLength(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value > 0.0;
        }

        private static bool IsZero(Thickness t)
        {
            return t.Left == 0.0 && t.Top == 0.0 && t.Right == 0.0 && t.Bottom == 0.0;
        }

        private static Thickness ScaleThickness(Thickness t, double scale)
        {
            return new Thickness(t.Left * scale, t.Top * scale, t.Right * scale, t.Bottom * scale);
        }
    }
}
