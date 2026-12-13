using GnollHackX;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
#if ANDROID || WINDOWS || IOS
using Microsoft.Maui.Handlers;
#endif
#if ANDROID || IOS
using Microsoft.Maui.Platform;
#endif

namespace GnollHackM
{
    /* Caret and focused underline colors of text entries, chosen from each entry's own text color rather than from
       the theme: light text sits on a dark box, whatever the mode, and gets LightBlue; dark text sits on a light box
       and keeps colors that show on it. The Avalonia mapping is in GHAvaloniaHandlerMappings. */
    internal static class GHEntryInkColors
    {
        /* Caret and focused underline on a dark box */
        public static readonly Color DarkBoxAccent = GHColors.LightBlue;

        /* As GHAvaloniaHandlerMappings.MapPickerColors decides */
        public static bool IsLightText(Color textColor)
        {
            return textColor != null ? textColor.GetLuminosity() > 0.5f : GHApp.DarkMode;
        }

        /* Before any entry handler is created */
        public static void Register()
        {
#if ANDROID || WINDOWS || IOS
            /* Background too, since a new Android background replaces the tinted underline */
            Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(ITextStyle.TextColor), MapEntryInkColors);
            Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(IView.Background), MapEntryInkColors);
#endif
        }

#if ANDROID
        /* Light box: the MAUI template's colorAccent, 13:1 on white; the line colors are Material's colorControlNormal */
        private static readonly Color LightBoxAccent = Color.FromArgb("#2B0B98");
        private static readonly Color DarkBoxLine = Color.FromRgba(1.0, 1.0, 1.0, 0.70);
        private static readonly Color LightBoxLine = Color.FromRgba(0.0, 0.0, 0.0, 0.54);

        private static void MapEntryInkColors(IEntryHandler handler, IEntry entry)
        {
            Android.Widget.EditText editText = handler.PlatformView;
            bool lightText = IsLightText(entry.TextColor);
            int accent = (lightText ? DarkBoxAccent : LightBoxAccent).ToPlatform().ToArgb();
            int line = (lightText ? DarkBoxLine : LightBoxLine).ToPlatform().ToArgb();

            /* Android 8 and 9 have no per-view caret drawable, and keep the theme's colorAccent */
            if (System.OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                Android.Graphics.Drawables.Drawable cursor = editText.TextCursorDrawable;
                if (cursor != null)
                {
                    cursor = cursor.Mutate();
                    cursor.SetTint(accent);
                    editText.TextCursorDrawable = cursor;
                }
            }

            /* The AppCompat underline shares its state with every other entry and picker until mutated. MAUI puts it
               over the background color as the last layer, or uses it alone when the entry has no background color;
               any other drawable was set in platform code and is left alone. Only the underline is mutated: mutating
               MAUI's layer drawable would replace its background color layer with a copy that paints black. */
            Android.Graphics.Drawables.Drawable background = editText.Background;
            Android.Graphics.Drawables.Drawable underline;
            if (background is Android.Graphics.Drawables.LayerDrawable layers && layers.NumberOfLayers > 1)
                underline = layers.GetDrawable(layers.NumberOfLayers - 1);
            else
                underline = background;
            if (!(underline is Android.Graphics.Drawables.InsetDrawable))
                return;
            underline.Mutate();

            int[][] states =
            {
                new int[] { Android.Resource.Attribute.StateFocused },
                new int[] { Android.Resource.Attribute.StatePressed },
                new int[0],
            };
            underline.SetTintList(new Android.Content.Res.ColorStateList(states, new int[] { accent, accent, line }));
        }
#endif

#if WINDOWS
        /* The caret follows the text color by itself; the focused underline is the theme's accent otherwise */
        private const string FocusedBorderKey = "TextControlBorderBrushFocused";

        private static void MapEntryInkColors(IEntryHandler handler, IEntry entry)
        {
            Microsoft.UI.Xaml.Controls.TextBox textBox = handler.PlatformView;
            bool lightText = IsLightText(entry.TextColor);
            if (lightText == textBox.Resources.ContainsKey(FocusedBorderKey))
                return;

            if (lightText)
            {
                DarkBoxAccent.ToRgba(out byte r, out byte g, out byte b, out byte a);
                textBox.Resources[FocusedBorderKey] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(a, r, g, b));
            }
            else
            {
                textBox.Resources.Remove(FocusedBorderKey);
            }

            /* Re-resolves the template's ThemeResource references, as MAUI does after changing its own (dotnet/maui#7820) */
            Microsoft.UI.Xaml.ElementTheme previous = textBox.RequestedTheme;
            textBox.RequestedTheme = textBox.ActualTheme == Microsoft.UI.Xaml.ElementTheme.Dark
                ? Microsoft.UI.Xaml.ElementTheme.Light
                : Microsoft.UI.Xaml.ElementTheme.Dark;
            textBox.RequestedTheme = previous;
        }
#endif

#if IOS
        /* The tint colors the caret, the selection and its handles; null inherits the system tint */
        private static void MapEntryInkColors(IEntryHandler handler, IEntry entry)
        {
            UIKit.UITextField textField = handler.PlatformView;
            textField.TintColor = IsLightText(entry.TextColor) ? DarkBoxAccent.ToPlatform() : null;
        }
#endif
    }
}
