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
       IsOpaqueControl keep their sizes and are not looked into; views added after Record are scaled only under a
       followed parent. */
    public sealed class GHPageScaler
    {
        /* The size every platform's font manager gives a control font left unset */
        private const double UnsetFontSize = 14.0;

        private readonly List<Action<double>> _setters = new List<Action<double>>();
        private readonly HashSet<Element> _skipped = new HashSet<Element>();
        private readonly Dictionary<Element, GHScaledParts> _kept = new Dictionary<Element, GHScaledParts>();
        /* Every element recorded, so that a view reached twice is recorded once */
        private readonly HashSet<Element> _recordedElements = new HashSet<Element>();
        /* Grid rows whose heights the page sets itself */
        private readonly HashSet<RowDefinition> _keptRows = new HashSet<RowDefinition>();
        /* The parents whose children are followed, with the parts scaled in those children */
        private readonly Dictionary<Element, GHScaledParts> _followedParents = new Dictionary<Element, GHScaledParts>();
        /* A followed child's records, released when it leaves its parent */
        private readonly Dictionary<Element, ScaledChild> _followedChildren = new Dictionary<Element, ScaledChild>();
        private readonly List<ScaledChild> _followedChildList = new List<ScaledChild>();
        /* The followed child being recorded; its setters, elements and skips go to it */
        private ScaledChild _recordingChild;
        private bool _recorded;
        private double _fitWidth;
        private double _requiredFitWidth;

        private sealed class ScaledChild
        {
            public readonly List<Action<double>> Setters = new List<Action<double>>();
            public readonly List<Element> Elements = new List<Element>();
        }

        /* The widest fixed WidthRequest recorded, at 100% */
        public double WidestFixedWidth { get; private set; }

        /* The width at 100% that must fit between the page's side borders: the width set, or WidestFixedWidth, and at
           least every width required with RequireFitWidth */
        public double FitWidth
        {
            get { return Math.Max(_fitWidth > 0.0 ? _fitWidth : WidestFixedWidth, _requiredFitWidth); }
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
            if (element == null)
                return;
            _skipped.Add(element);
            if (_recordingChild != null)
                _recordingChild.Elements.Add(element);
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
            RecordElement(root, GHScaledParts.All);
        }

        /* Records the children parent has at Record and gets later, such as rows built in code or a list's item views,
           with the parts allowed; a child that leaves goes back to its 100% sizes and is forgotten */
        public void Follow(Element parent, GHScaledParts allowed)
        {
            if (parent == null || _followedParents.ContainsKey(parent))
                return;
            _followedParents[parent] = allowed;
            parent.ChildAdded += (s, e) => AddFollowedChild(e.Element, allowed);
            parent.ChildRemoved += (s, e) => ReleaseFollowedChild(e.Element);
        }

        /* A control's own size property, set to original times the scale; unset (negative or 0) lengths are left */
        public void Track(double original, Action<double> set)
        {
            if (IsLength(original))
                AddSetter(s => set(original * s));
        }

        public void Track(Thickness original, Action<Thickness> set)
        {
            if (!IsZero(original))
                AddSetter(s => set(ScaleThickness(original, s)));
        }

        /* The page sets this grid row's height itself */
        public void KeepRow(RowDefinition row)
        {
            if (row != null)
                _keptRows.Add(row);
        }

        /* A width at 100%, such as a row of buttons, that must also fit between the page's side borders */
        public void RequireFitWidth(double width)
        {
            if (width > _requiredFitWidth)
                _requiredFitWidth = width;
        }

        /* Sets every recorded size to its 100% value times scale; false when the views already show scale */
        public bool Apply(double scale)
        {
            if (GHScreenScaleMath.IsSameScale(scale, AppliedScale))
                return false;
            AppliedScale = scale;
            for (int i = 0; i < _setters.Count; i++)
                _setters[i](scale);
            for (int i = 0; i < _followedChildList.Count; i++)
            {
                List<Action<double>> setters = _followedChildList[i].Setters;
                for (int j = 0; j < setters.Count; j++)
                    setters[j](scale);
            }
            return true;
        }

        private void AddSetter(Action<double> setter)
        {
            if (_recordingChild != null)
                _recordingChild.Setters.Add(setter);
            else
                _setters.Add(setter);
        }

        private void AddFollowedChild(Element child, GHScaledParts allowed)
        {
            if (child == null || _followedChildren.ContainsKey(child) || _recordedElements.Contains(child))
                return;
            ScaledChild record = new ScaledChild();
            _recordingChild = record;
            try
            {
                RecordElement(child, allowed);
            }
            finally
            {
                _recordingChild = null;
            }
            _followedChildren[child] = record;
            _followedChildList.Add(record);
            if (!GHScreenScaleMath.IsSameScale(AppliedScale, 1.0))
            {
                for (int i = 0; i < record.Setters.Count; i++)
                    record.Setters[i](AppliedScale);
            }
        }

        /* Sets a child that left back to its 100% sizes, so that adding it again records them, and forgets it */
        private void ReleaseFollowedChild(Element child)
        {
            ScaledChild record;
            if (child == null || !_followedChildren.TryGetValue(child, out record))
                return;
            if (!GHScreenScaleMath.IsSameScale(AppliedScale, 1.0))
            {
                for (int i = 0; i < record.Setters.Count; i++)
                    record.Setters[i](1.0);
            }
            for (int i = 0; i < record.Elements.Count; i++)
            {
                _recordedElements.Remove(record.Elements[i]);
                _skipped.Remove(record.Elements[i]);
            }
            _followedChildren.Remove(child);
            _followedChildList.Remove(record);
        }

        private void RecordElement(Element element, GHScaledParts allowed)
        {
            if (element == null)
                return;
            BackgroundView background = element as BackgroundView;
            if (background != null && Background == null)
                Background = background;
            if (_skipped.Contains(element) || IsOpaqueControl(element) || !_recordedElements.Add(element))
                return;
            if (_recordingChild != null)
                _recordingChild.Elements.Add(element);
            IGHScreenScaledView configured = element as IGHScreenScaledView;
            if (configured != null)
                configured.ConfigureScreenScaling(this);
            GHScaledParts kept;
            _kept.TryGetValue(element, out kept);
            GHScaledParts parts = allowed & ~kept;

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
            RecordChildren(element, allowed);
        }

        /* Controls with sizes of their own that this class does not set */
        private static bool IsOpaqueControl(Element element)
        {
            return element is Switch || element is CheckBox || element is SimpleImageButton || element is FileDialogView;
        }

        /* A followed parent's children are recorded as followed children, with its parts */
        private void RecordChildren(Element element, GHScaledParts allowed)
        {
            GHScaledParts followedParts = GHScaledParts.All;
            bool followed = _recordingChild == null && _followedParents.TryGetValue(element, out followedParts);
#if GNH_MAUI
            Microsoft.Maui.IVisualTreeElement tree = element as Microsoft.Maui.IVisualTreeElement;
            if (tree == null)
                return;
            foreach (Microsoft.Maui.IVisualTreeElement child in tree.GetVisualChildren())
            {
                if (followed)
                    AddFollowedChild(child as Element, followedParts);
                else
                    RecordElement(child as Element, allowed);
            }
#else
            foreach (Element child in ((IElementController)element).LogicalChildren)
            {
                if (followed)
                    AddFollowedChild(child, followedParts);
                else
                    RecordElement(child, allowed);
            }
#endif
        }

        private void RecordSize(View view)
        {
            double width = view.WidthRequest;
            if (IsLength(width))
            {
                if (width > WidestFixedWidth)
                    WidestFixedWidth = width;
                AddSetter(s => { double v = width * s; if (view.WidthRequest != v) view.WidthRequest = v; });
            }
            double height = view.HeightRequest;
            if (IsLength(height))
                AddSetter(s => { double v = height * s; if (view.HeightRequest != v) view.HeightRequest = v; });
#if GNH_MAUI
            double maxWidth = view.MaximumWidthRequest;
            if (IsLength(maxWidth))
                AddSetter(s =>
                {
                    double v = maxWidth * s;
                    if (view.MaximumWidthRequest != v)
                        view.MaximumWidthRequest = v;
                });
            double maxHeight = view.MaximumHeightRequest;
            if (IsLength(maxHeight))
                AddSetter(s =>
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
                if (!row.Height.IsAbsolute || _keptRows.Contains(row))
                    continue;
                RowDefinition scaledRow = row;
                double rowHeight = row.Height.Value;
                AddSetter(s =>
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
                AddSetter(s =>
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
            AddSetter(s =>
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
                    AddSetter(s =>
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
                    AddSetter(s =>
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
                    AddSetter(s => { double v = spacing * s; if (stack.Spacing != v) stack.Spacing = v; });
                return;
            }
            Grid grid = view as Grid;
            if (grid == null)
                return;
            double rowSpacing = grid.RowSpacing;
            if (rowSpacing > 0.0)
                AddSetter(s => { double v = rowSpacing * s; if (grid.RowSpacing != v) grid.RowSpacing = v; });
            double columnSpacing = grid.ColumnSpacing;
            if (columnSpacing > 0.0)
                AddSetter(s => { double v = columnSpacing * s; if (grid.ColumnSpacing != v) grid.ColumnSpacing = v; });
        }

        private void RecordFont(View view)
        {
            CustomLabel customLabel = view as CustomLabel;
            if (customLabel != null)
            {
                /* A plain bindable property, 12 when unset; the setters also redraw the label */
                double size = customLabel.FontSize;
                double outline = customLabel.OutlineWidth;
                AddSetter(s =>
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
            AddSetter(s =>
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
