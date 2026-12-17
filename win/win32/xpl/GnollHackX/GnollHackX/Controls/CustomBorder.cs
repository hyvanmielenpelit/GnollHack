#if GNH_MAUI
using System;
using System.Collections.Generic;
using Microsoft.Maui.Controls.Shapes;
#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using DependencyObject = Microsoft.UI.Xaml.DependencyObject;
using FrameworkElement = Microsoft.UI.Xaml.FrameworkElement;
using UIElementCollection = Microsoft.UI.Xaml.Controls.UIElementCollection;
using WBorder = Microsoft.UI.Xaml.Controls.Border;
using WBrush = Microsoft.UI.Xaml.Media.Brush;
using WCornerRadius = Microsoft.UI.Xaml.CornerRadius;
using WGrid = Microsoft.UI.Xaml.Controls.Grid;
using WPanel = Microsoft.UI.Xaml.Controls.Panel;
using WRect = Windows.Foundation.Rect;
using WSize = Windows.Foundation.Size;
using WSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WThickness = Microsoft.UI.Xaml.Thickness;
#endif

namespace GnollHackM
{
    /* A Border that is one native element on Windows: a WinUI Grid that draws the background, the stroke and the
       corners, and clips its content to rounded corners. It draws a Rectangle or RoundRectangle StrokeShape, any
       other shape as a rectangle, and ignores dash patterns, line caps and joins. Elsewhere it is MAUI's Border. */
    public class CustomBorder : Border
    {
        public static readonly BindableProperty WinUILookProperty =
            BindableProperty.Create(nameof(WinUILook), typeof(bool), typeof(CustomBorder), true);

        /* Windows only: true draws the stroke as WinUI draws borders, its thickness rounded to whole device pixels;
           false draws it unrounded, as MAUI's Border does, with one more native element */
        public bool WinUILook
        {
            get { return (bool)GetValue(WinUILookProperty); }
            set { SetValue(WinUILookProperty, value); }
        }
    }

#if WINDOWS
    // WORKAROUND(WA-MAUI-0037): Border is five native elements and a composition clip on Windows
    /* No ContentPanel, Path, clip host or WrapperView; a WrapperView only for Clip or Shadow. UI thread only. */
    public sealed class CustomBorderHandler : ViewHandler<CustomBorder, CustomBorderPanel>
    {
        public static readonly IPropertyMapper<CustomBorder, CustomBorderHandler> Mapper =
            new PropertyMapper<CustomBorder, CustomBorderHandler>(ViewMapper)
            {
                [nameof(IView.Background)] = MapBackground,
                [nameof(IStroke.Stroke)] = MapStroke,
                [nameof(IStroke.StrokeThickness)] = MapStroke,
                [nameof(CustomBorder.WinUILook)] = MapStroke,
                [nameof(IBorderStroke.Shape)] = MapShape,
                [nameof(IContentView.Content)] = MapContent,
            };

        /* One brush per color, shared by every CustomBorder */
        private static readonly Dictionary<uint, WSolidColorBrush> _brushes = new Dictionary<uint, WSolidColorBrush>();

        /* The values last set on the platform view */
        private WBrush _background;
        private WBrush _stroke;
        private double _strokeThickness;
        private bool _winUILook = true;
        private CornerRadius _cornerRadius;

        public CustomBorderHandler() : base(Mapper)
        {
        }

        public override bool NeedsContainer
        {
            get
            {
                IView view = ((IViewHandler)this).VirtualView;
                return view != null && (view.Clip != null || view.Shadow != null);
            }
        }

        protected override CustomBorderPanel CreatePlatformView()
        {
            _background = null;
            _stroke = null;
            _strokeThickness = 0;
            _winUILook = true;
            _cornerRadius = new CornerRadius(0);
            CustomBorderPanel panel = new CustomBorderPanel();
            panel.CrossPlatformLayout = VirtualView;
            return panel;
        }

        public override void SetVirtualView(IView view)
        {
            base.SetVirtualView(view);
            PlatformView.CrossPlatformLayout = VirtualView;
        }

        protected override void DisconnectHandler(CustomBorderPanel platformView)
        {
            platformView.CrossPlatformLayout = null;
            platformView.Content = null;
            base.DisconnectHandler(platformView);
        }

        private static void MapBackground(CustomBorderHandler handler, CustomBorder view)
        {
            WBrush brush = ToPlatformBrush(view.Background);
            if (brush == null && view.BackgroundColor != null)
                brush = GetBrush(view.BackgroundColor);
            /* A panel with no background lets pointers through; MAUI's Border takes them */
            if (brush == null)
                brush = GetBrush(Colors.Transparent);
            if (ReferenceEquals(brush, handler._background))
                return;
            handler._background = brush;
            handler.PlatformView.Background = brush;
        }

        private static void MapStroke(CustomBorderHandler handler, CustomBorder view)
        {
            double thickness = view.StrokeThickness;
            WBrush brush = thickness > 0 ? ToPlatformBrush(view.Stroke) : null;
            if (brush == null)
                thickness = 0;
            bool winUILook = view.WinUILook;
            if (ReferenceEquals(brush, handler._stroke) && thickness == handler._strokeThickness && winUILook == handler._winUILook)
                return;
            handler._stroke = brush;
            handler._strokeThickness = thickness;
            handler._winUILook = winUILook;
            handler.PlatformView.SetStroke(brush, thickness, winUILook);
        }

        private static void MapShape(CustomBorderHandler handler, CustomBorder view)
        {
            RoundRectangle rounded = view.StrokeShape as RoundRectangle;
            System.Diagnostics.Debug.Assert(rounded != null || view.StrokeShape == null || view.StrokeShape is Rectangle,
                "CustomBorder draws only a Rectangle or a RoundRectangle");
            CornerRadius radius = rounded != null ? rounded.CornerRadius : new CornerRadius(0);
            if (radius == handler._cornerRadius)
                return;
            handler._cornerRadius = radius;
            handler.PlatformView.SetCornerRadius(new WCornerRadius(radius.TopLeft, radius.TopRight, radius.BottomRight,
                radius.BottomLeft));
        }

        private static void MapContent(CustomBorderHandler handler, CustomBorder view)
        {
            CustomBorderPanel panel = handler.PlatformView;
            IView content = ((IContentView)view).PresentedContent;
            if (content == null)
            {
                panel.Content = null;
                return;
            }
            IMauiContext context = handler.MauiContext ?? throw new InvalidOperationException("CustomBorderHandler has no MauiContext");
            FrameworkElement platformContent = content.ToPlatform(context);
            DependencyObject parent = platformContent.Parent;
            if (ReferenceEquals(parent, panel) && ReferenceEquals(panel.Content, platformContent))
                return;
            /* WinUI allows one parent: a view moved from another panel leaves it first */
            if (parent != null && !ReferenceEquals(parent, panel))
            {
                WPanel oldPanel = parent as WPanel;
                if (oldPanel != null)
                    oldPanel.Children.Remove(platformContent);
            }
            panel.Content = null;
            panel.Content = platformContent;
        }

        /* A solid color as its shared brush; any other brush converted as MAUI converts it */
        private static WBrush ToPlatformBrush(Brush brush)
        {
            if (Brush.IsNullOrEmpty(brush))
                return null;
            SolidColorBrush solid = brush as SolidColorBrush;
            if (solid != null)
                return GetBrush(solid.Color);
            Paint paint = brush;
            return paint != null ? paint.ToPlatform() : null;
        }

        private static WSolidColorBrush GetBrush(Color color)
        {
            byte r, g, b, a;
            color.ToRgba(out r, out g, out b, out a);
            uint key = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            WSolidColorBrush brush;
            if (!_brushes.TryGetValue(key, out brush))
            {
                brush = new WSolidColorBrush(global::Windows.UI.Color.FromArgb(a, r, g, b));
                _brushes.Add(key, brush);
            }
            return brush;
        }
    }

    /* CustomBorder's platform view. WinUI draws a Grid's Background, BorderBrush, BorderThickness and CornerRadius
       whatever lays it out, and with rounded corners clips the children to them and draws the border over them. The
       MAUI view lays out the content, stroke and padding included, as in MAUI's own panels. */
    public sealed class CustomBorderPanel : WGrid
    {
        private UIElementCollection _children;
        private FrameworkElement _content;
        /* Draws the stroke unrounded, under the content; only while WinUILook is false */
        private WBorder _strokeElement;

        internal ICrossPlatformLayout CrossPlatformLayout { get; set; }

        /* The content: the only child, or the last one, above the stroke element */
        internal FrameworkElement Content
        {
            get { return _content; }
            set
            {
                if (ReferenceEquals(_content, value))
                    return;
                if (_children == null)
                    _children = Children;
                if (_content != null)
                    _children.Remove(_content);
                _content = value;
                if (_content != null)
                    _children.Add(_content);
            }
        }

        /* With winUILook the stroke is the Grid's own border, whose thickness WinUI rounds to whole device pixels. Without
           it, a child Border with layout rounding off draws it under the content: arranged on the Grid's rounded bounds, its
           unrounded thickness covers the pixels that MAUI's centered stroke covers. Layout rounding passes down to children,
           so it cannot be turned off on the Grid itself without unrounding the content. */
        internal void SetStroke(WBrush brush, double thickness, bool winUILook)
        {
            if (_children == null)
                _children = Children;
            WThickness border = new WThickness(thickness);
            if (winUILook || brush == null || thickness <= 0)
            {
                if (_strokeElement != null)
                {
                    _children.Remove(_strokeElement);
                    _strokeElement = null;
                }
                BorderBrush = brush;
                BorderThickness = border;
                return;
            }
            BorderBrush = null;
            BorderThickness = new WThickness(0);
            if (_strokeElement == null)
            {
                _strokeElement = new WBorder();
                _strokeElement.UseLayoutRounding = false;
                _strokeElement.IsHitTestVisible = false;
                _strokeElement.CornerRadius = CornerRadius;
                _children.Insert(0, _strokeElement);
            }
            _strokeElement.BorderBrush = brush;
            _strokeElement.BorderThickness = border;
        }

        internal void SetCornerRadius(WCornerRadius radius)
        {
            CornerRadius = radius;
            if (_strokeElement != null)
                _strokeElement.CornerRadius = radius;
        }

        protected override WSize MeasureOverride(WSize availableSize)
        {
            ICrossPlatformLayout layout = CrossPlatformLayout;
            if (layout == null || availableSize.Width * availableSize.Height == 0)
                return base.MeasureOverride(availableSize);
            Size measured = layout.CrossPlatformMeasure(availableSize.Width, availableSize.Height);
            if (_strokeElement != null)
                _strokeElement.Measure(availableSize);
            return new WSize(Math.Max(measured.Width, 0), Math.Max(measured.Height, 0));
        }

        protected override WSize ArrangeOverride(WSize finalSize)
        {
            ICrossPlatformLayout layout = CrossPlatformLayout;
            if (layout == null)
                return base.ArrangeOverride(finalSize);
            Size arranged = layout.CrossPlatformArrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
            if (_strokeElement != null)
                _strokeElement.Arrange(new WRect(0, 0, finalSize.Width, finalSize.Height));
            return new WSize(arranged.Width, arranged.Height);
        }
    }
#endif
}
#endif
