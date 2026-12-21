#if GNH_AVALONIA
using System.Linq;
using Avalonia.VisualTree;
using GnollHackX;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using AcmButtonHandler = Avalonia.Controls.Maui.Handlers.ButtonHandler;
using AcmEntryHandler = Avalonia.Controls.Maui.Handlers.EntryHandler;
using AcmLabelHandler = Avalonia.Controls.Maui.Handlers.LabelHandler;
using AcmPickerHandler = Avalonia.Controls.Maui.Handlers.PickerHandler;
using AcmScrollViewHandler = Avalonia.Controls.Maui.Handlers.ScrollViewHandler;

namespace GnollHackM
{
    /* Mappings appended to ACM's handlers: control colors that ACM leaves to the Fluent theme, set as the WinUI build
       shows them, scroll bar space that the Avalonia layout, not MAUI's, decides on, and a label's line height */
    internal static class GHAvaloniaHandlerMappings
    {
        /* Before any handler is created */
        public static void Register()
        {
            AcmButtonHandler.Mapper.AppendToMapping(nameof(IView.Background), MapButtonDisabledBackground);
            AcmPickerHandler.Mapper.AppendToMapping(nameof(ITextStyle.TextColor), MapPickerColors);
            AcmEntryHandler.Mapper.AppendToMapping(nameof(ITextStyle.TextColor), MapEntryFocusedBorder);
            AcmScrollViewHandler.Mapper.AppendToMapping(nameof(IContentView.Content), MapScrollBarSpace);
            AcmLabelHandler.Mapper.AppendToMapping(nameof(ITextStyle.Font), MapLabelLineHeight);
        }

        // WORKAROUND(WA-AVALONIA-0033): ACM's label keeps its old line height when its font size changes
        /* The platform line height is in pixels, LineHeight times the font size, so a new font needs it set again */
        private static void MapLabelLineHeight(AcmLabelHandler handler, ILabel label)
        {
            if (label.LineHeight >= 0)
                handler.UpdateValue(nameof(ILabel.LineHeight));
        }

        private static Avalonia.Media.IBrush ToBrush(Color color)
        {
            color.ToRgba(out byte r, out byte g, out byte b, out byte a);
            return new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromArgb(a, r, g, b));
        }

        // WORKAROUND(WA-AVALONIA-0008): ACM leaves some control colors to the Fluent theme
        /* A disabled button's background in its own background, as MAUI's WinUI handler sets it. ACM sets the
           pointer-over and pressed backgrounds only, which left the Fluent theme's translucent disabled background
           over transparent buttons. Runs after ACM's mapping has set the platform background. */
        private static void MapButtonDisabledBackground(AcmButtonHandler handler, IButton button)
        {
            Avalonia.Controls.Button platformButton = ((IElementHandler)handler).PlatformView as Avalonia.Controls.Button;
            if (platformButton == null)
                return;

            Avalonia.Media.IBrush brush = button.Background == null ? null : platformButton.Background;
            if (brush == null)
                platformButton.Resources.Remove("ButtonBackgroundDisabled");
            else
                platformButton.Resources["ButtonBackgroundDisabled"] = brush;
        }

        /* A picker's own dropdown list in the settings popups' panel color, its items white and the current one light
           green, in Dark Mode and light mode alike; the closed picker's arrow and focused text in its text color, and its
           pointer-over and pressed background in the text fields' veil that shows against its text color. Otherwise the
           Fluent theme draws them in the system's theme variant. Applies to every picker in the app. */
        private static readonly Color ItemPointerOverColor = Color.FromRgba(1.0, 1.0, 1.0, 0.10);
        private static readonly Color ItemSelectedColor = Color.FromRgba(1.0, 1.0, 1.0, 0.15);
        private static readonly Color ItemSelectedPointerOverColor = Color.FromRgba(1.0, 1.0, 1.0, 0.22);
        private static readonly Color ItemPressedColor = Color.FromRgba(1.0, 1.0, 1.0, 0.25);

        private static readonly string[] TextColorResourceKeys =
        {
            "ComboBoxDropDownGlyphForeground",
            "ComboBoxDropDownGlyphForegroundFocused",
            "ComboBoxDropDownGlyphForegroundFocusedPressed",
            "ComboBoxForegroundFocused",
            "ComboBoxForegroundFocusedPressed",
        };

        /* When the picker connects and when its text color changes, as a Dark Mode change does */
        private static void MapPickerColors(AcmPickerHandler handler, IPicker picker)
        {
            Avalonia.Controls.ComboBox comboBox = ((IElementHandler)handler).PlatformView as Avalonia.Controls.ComboBox;
            if (comboBox == null)
                return;

            bool darkMode = GHApp.DarkMode;
            Avalonia.Controls.IResourceDictionary resources = comboBox.Resources;
            resources["ComboBoxDropDownBackground"] = ToBrush(darkMode ? GHColors.MsgBoxDarkModeBkgColor : GHColors.MsgBoxLightModeBkgColor);
            resources["ComboBoxDropDownBorderBrush"] = ToBrush(GHColors.Black);
            SetBrush(resources, GHColors.White, "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundPressed");
            SetBrush(resources, GHColors.LightGreen, "ComboBoxItemForegroundSelected", "ComboBoxItemForegroundSelectedPointerOver", "ComboBoxItemForegroundSelectedPressed");
            SetBrush(resources, GHColors.Gray, "ComboBoxItemForegroundDisabled", "ComboBoxItemForegroundSelectedDisabled");
            SetBrush(resources, ItemPointerOverColor, "ComboBoxItemBackgroundPointerOver");
            SetBrush(resources, ItemSelectedColor, "ComboBoxItemBackgroundSelected");
            SetBrush(resources, ItemSelectedPointerOverColor, "ComboBoxItemBackgroundSelectedPointerOver");
            SetBrush(resources, ItemPressedColor, "ComboBoxItemBackgroundPressed", "ComboBoxItemBackgroundSelectedPressed");

            /* Light text sits on a dark background, whatever the mode */
            Color textColor = ((ITextStyle)picker).TextColor;
            bool lightText = textColor != null ? textColor.GetLuminosity() > 0.5f : darkMode;
            SetBrush(resources, lightText ? GHColors.PickerDarkModeBkgColor : GHColors.PickerLightModeBkgColor, "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");

            foreach (string key in TextColorResourceKeys)
            {
                if (textColor == null)
                    resources.Remove(key);
                else
                    resources[key] = ToBrush(textColor);
            }
        }

        /* A light-text entry's focused border in GHEntryInkColors' dark-box accent, as the other builds draw it; ACM's
           entry theme otherwise draws it in the theme accent whatever the entry's background. ACM already sets the
           caret to the text color. */
        private const string EntryFocusedBorderKey = "EntryBorderBrushFocused";

        private static void MapEntryFocusedBorder(AcmEntryHandler handler, IEntry entry)
        {
            Avalonia.Controls.TextBox textBox = ((IElementHandler)handler).PlatformView as Avalonia.Controls.TextBox;
            if (textBox == null)
                return;

            if (GHEntryInkColors.IsLightText(((ITextStyle)entry).TextColor))
                textBox.Resources[EntryFocusedBorderKey] = ToBrush(GHEntryInkColors.DarkBoxAccent);
            else
                textBox.Resources.Remove(EntryFocusedBorderKey);
        }

        private static void SetBrush(Avalonia.Controls.IResourceDictionary resources, Color color, params string[] keys)
        {
            Avalonia.Media.IBrush brush = ToBrush(color);
            foreach (string key in keys)
                resources[key] = brush;
        }

        /* Room for the vertical scroll bar while the content scrolls vertically. The Fluent ScrollViewer shows
           auto-hiding scroll bars over its content, where the bar covered the controls at the edge (SettingsPage);
           padding the content by the bar's width keeps the auto-hide and leaves the bar its own space. */
        private const double DefaultScrollBarWidth = 12.0;

        private static void MapScrollBarSpace(AcmScrollViewHandler handler, IScrollView scrollView)
        {
            Avalonia.Controls.ScrollViewer scrollViewer = ((IElementHandler)handler).PlatformView as Avalonia.Controls.ScrollViewer;
            if (scrollViewer == null)
                return;

            scrollViewer.PropertyChanged -= OnScrollViewerPropertyChanged;
            scrollViewer.PropertyChanged += OnScrollViewerPropertyChanged;
            UpdateScrollBarSpace(scrollViewer);
        }

        private static void OnScrollViewerPropertyChanged(object sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Avalonia.Controls.ScrollViewer.ExtentProperty
                || e.Property == Avalonia.Controls.ScrollViewer.ViewportProperty
                || e.Property == Avalonia.Controls.ScrollViewer.VerticalScrollBarVisibilityProperty)
            {
                UpdateScrollBarSpace((Avalonia.Controls.ScrollViewer)sender);
            }
        }

        private static void UpdateScrollBarSpace(Avalonia.Controls.ScrollViewer scrollViewer)
        {
            Avalonia.Controls.Primitives.ScrollBarVisibility visibility = scrollViewer.VerticalScrollBarVisibility;
            bool scrolls = (visibility == Avalonia.Controls.Primitives.ScrollBarVisibility.Auto && scrollViewer.Extent.Height > scrollViewer.Viewport.Height + 0.5)
                || visibility == Avalonia.Controls.Primitives.ScrollBarVisibility.Visible;

            double width = 0;
            if (scrolls)
            {
                foreach (Avalonia.Controls.Primitives.ScrollBar bar in scrollViewer.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>())
                {
                    if (bar.Orientation == Avalonia.Layout.Orientation.Vertical)
                    {
                        width = bar.Bounds.Width;
                        break;
                    }
                }
                if (width <= 0)
                    width = DefaultScrollBarWidth;
            }

            Avalonia.Thickness padding = new Avalonia.Thickness(0, 0, width, 0);
            if (scrollViewer.Padding != padding)
                scrollViewer.Padding = padding;
        }
    }
}
#endif
