using System;
using System.Collections.Generic;
using System.Globalization;

namespace GnollHackX
{
    /* One keycap of the drawn keyboard in DIPs: its rectangle (an ISO Enter is an L whose lower part starts at
       NotchRight below NotchTop), the category band along its top, the corner text and the body label with the font
       sizes that make them fit */
    public sealed class GHKeyCapLayout
    {
        public GHPhysicalKey Key { get; internal set; }
        public GHKeyboardBlock Block { get; internal set; }
        public int Row { get; internal set; }
        public bool IsIsoEnter { get; internal set; }

        public float Left { get; internal set; }
        public float Top { get; internal set; }
        public float Right { get; internal set; }
        public float Bottom { get; internal set; }

        /* For an ISO Enter: the lower part spans NotchRight..Right from NotchTop down */
        public float NotchRight { get; internal set; }
        public float NotchTop { get; internal set; }

        public float BandBottom { get; internal set; }

        public string Corner { get; internal set; }
        public float CornerSize { get; internal set; }
        public float CornerLeft { get; internal set; }
        public float CornerTop { get; internal set; }
        public float CornerRight { get; internal set; }
        public float CornerBottom { get; internal set; }

        /* Empty when there is no label or no room for one */
        public string Label { get; internal set; }
        public float LabelSize { get; internal set; }
        public float LabelLeft { get; internal set; }
        public float LabelTop { get; internal set; }
        public float LabelRight { get; internal set; }
        public float LabelBottom { get; internal set; }

        public float Width { get { return Right - Left; } }
        public float Height { get { return Bottom - Top; } }
        public float CenterX { get { return (Left + Right) / 2f; } }

        /* The vertical center of the cap's first row, where an ISO Enter's label sits */
        public float UpperBottom { get { return IsIsoEnter ? NotchTop : Bottom; } }

        public bool Contains(float x, float y)
        {
            if (x < Left || x >= Right || y < Top || y >= Bottom)
                return false;
            if (IsIsoEnter && y >= NotchTop && x < NotchRight)
                return false;
            return true;
        }
    }

    /* The drawn keyboard's geometry in DIPs, apart from the painting: the key unit that fits the area, each cap's
       rectangle and the texts with their font sizes. A label shrinks to MinLabelSize and is then ellipsized. */
    public sealed class GHKeyboardViewLayout
    {
        public const float MinLabelSize = 9f;
        public const float MaxLabelSize = 14f;
        public const float MinCornerSize = 8f;
        public const float MaxCornerSize = 14f;
        public const float BandHeight = 4f;
        public const string Ellipsis = "\u2026";

        private const float SizeStep = 0.5f;
        private const float LineHeightFactor = 1.25f;

        private readonly List<GHKeyCapLayout> _caps = new List<GHKeyCapLayout>();
        private readonly Dictionary<GHPhysicalKey, GHKeyCapLayout> _byKey = new Dictionary<GHPhysicalKey, GHKeyCapLayout>();

        public float Width { get; private set; }
        public float Height { get; private set; }

        /* DIPs per key unit */
        public float Unit { get; private set; }
        public float Gap { get; private set; }
        public float OffsetX { get; private set; }
        public float OffsetY { get; private set; }
        public GHKeyboardGeometry Geometry { get; private set; }

        public IReadOnlyList<GHKeyCapLayout> Caps { get { return _caps; } }

        private GHKeyboardViewLayout()
        {
        }

        public bool TryGetCap(GHPhysicalKey key, out GHKeyCapLayout cap)
        {
            return _byKey.TryGetValue(key, out cap);
        }

        public bool Contains(GHPhysicalKey key)
        {
            return _byKey.ContainsKey(key);
        }

        /* The key under a point, None on a gap or outside */
        public GHPhysicalKey HitTest(float x, float y)
        {
            int i;
            for (i = 0; i < _caps.Count; i++)
            {
                if (_caps[i].Contains(x, y))
                    return _caps[i].Key;
            }
            return GHPhysicalKey.None;
        }

        /* measure(text, fontSize) gives the width of a text in DIPs; label and corner give the texts of a key (null
           or empty for none; DefaultCornerText when corner is null) */
        public static GHKeyboardViewLayout Build(float width, float height, GHKeyboardGeometry geometry, Func<string, float, float> measure)
        {
            return Build(width, height, geometry, measure, null, null);
        }

        public static GHKeyboardViewLayout Build(float width, float height, GHKeyboardGeometry geometry, Func<string, float, float> measure,
            Func<GHPhysicalKey, string> label, Func<GHPhysicalKey, string> corner)
        {
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));
            if (measure == null)
                throw new ArgumentNullException(nameof(measure));

            GHKeyboardViewLayout layout = new GHKeyboardViewLayout();
            layout.Geometry = geometry;
            layout.Width = Math.Max(0f, width);
            layout.Height = Math.Max(0f, height);
            if (geometry.Width <= 0f || geometry.Height <= 0f || width <= 0f || height <= 0f)
                return layout;

            float unit = Math.Min(width / geometry.Width, height / geometry.Height);
            float gap = Math.Max(1f, unit * 0.08f);
            layout.Unit = unit;
            layout.Gap = gap;
            layout.OffsetX = (width - geometry.Width * unit) / 2f;
            layout.OffsetY = (height - geometry.Height * unit) / 2f;

            float pad = Math.Max(1.5f, unit * 0.06f);
            float cornerSize = Clamp(unit * 0.24f, MinCornerSize, MaxCornerSize);
            float labelSize = Clamp(unit * 0.24f, MinLabelSize, MaxLabelSize);
            float half = gap / 2f;

            foreach (GHKeyboardKeyGeometry g in geometry.Keys)
            {
                GHKeyCapLayout cap = new GHKeyCapLayout();
                cap.Key = g.Key;
                cap.Block = g.Block;
                cap.Row = g.Row;
                cap.IsIsoEnter = g.Shape == GHKeyboardKeyShape.IsoEnter;
                cap.Left = layout.OffsetX + g.X * unit + half;
                cap.Top = layout.OffsetY + g.Y * unit + half;
                cap.Right = layout.OffsetX + g.Right * unit - half;
                cap.Bottom = layout.OffsetY + g.Bottom * unit - half;
                if (cap.IsIsoEnter)
                {
                    cap.NotchRight = layout.OffsetX + (g.X + GHKeyboardKeyGeometry.IsoEnterLowerInset) * unit + half;
                    cap.NotchTop = layout.OffsetY + (g.Y + 1f) * unit - half;
                }
                else
                {
                    cap.NotchRight = cap.Left;
                    cap.NotchTop = cap.Bottom;
                }
                cap.BandBottom = cap.Top + Math.Min(BandHeight, (cap.UpperBottom - cap.Top) / 4f);

                float innerLeft = cap.Left + pad;
                float innerRight = cap.Right - pad;
                float upperBottom = cap.UpperBottom - pad;

                /* Corner text: one line under the band */
                string cornerText = corner != null ? corner(g.Key) : DefaultCornerText(g.Key, geometry.IsMac);
                cap.CornerLeft = innerLeft;
                cap.CornerRight = innerRight;
                cap.CornerTop = cap.BandBottom + 1f;
                float cs = FitSize(measure, cornerText, cornerSize, MinCornerSize, innerRight - innerLeft);
                cap.CornerSize = cs;
                cap.Corner = Ellipsize(measure, cornerText, cs, innerRight - innerLeft);
                cap.CornerBottom = Math.Min(upperBottom, cap.CornerTop + cs * LineHeightFactor);

                /* Body label: what is left of the first row below the corner text */
                string labelText = label != null ? label(g.Key) : null;
                cap.LabelLeft = innerLeft;
                cap.LabelRight = innerRight;
                cap.LabelTop = cap.CornerBottom;
                cap.LabelBottom = upperBottom;
                cap.Label = "";
                cap.LabelSize = labelSize;
                if (!string.IsNullOrEmpty(labelText) && innerRight > innerLeft)
                {
                    float available = cap.LabelBottom - cap.LabelTop;
                    float size = Math.Min(labelSize, available / LineHeightFactor);
                    if (size >= MinLabelSize)
                    {
                        size = FitSize(measure, labelText, size, MinLabelSize, innerRight - innerLeft);
                        cap.LabelSize = size;
                        cap.Label = Ellipsize(measure, labelText, size, innerRight - innerLeft);
                    }
                }

                layout._caps.Add(cap);
                layout._byKey[g.Key] = cap;
            }
            return layout;
        }

        /* The largest size from start down to min, in steps, at which the text fits; min when none does */
        private static float FitSize(Func<string, float, float> measure, string text, float start, float min, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return start;
            float size = start;
            while (size > min && measure(text, size) > maxWidth)
                size = Math.Max(min, size - SizeStep);
            return size;
        }

        /* The text, or its longest prefix with an ellipsis that fits; empty when not even the ellipsis fits */
        public static string Ellipsize(Func<string, float, float> measure, string text, float size, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            if (maxWidth <= 0f)
                return "";
            if (measure(text, size) <= maxWidth)
                return text;
            int n;
            for (n = text.Length - 1; n > 0; n--)
            {
                if (char.IsLowSurrogate(text[n]))
                    continue;
                string candidate = text.Substring(0, n).TrimEnd() + Ellipsis;
                if (measure(candidate, size) <= maxWidth)
                    return candidate;
            }
            return measure(Ellipsis, size) <= maxWidth ? Ellipsis : "";
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : v > max ? max : v;
        }

        /* What a key is called on its cap when the layout gives no character: the US character for the alphanumeric
           block, else a short name such as "Esc", "PgUp" or "Num /"; "Option" and "Cmd" on a Mac */
        public static string DefaultCornerText(GHPhysicalKey key, bool mac)
        {
            if (key >= GHPhysicalKey.F1 && key <= GHPhysicalKey.F24)
                return "F" + (1 + (key - GHPhysicalKey.F1)).ToString(CultureInfo.InvariantCulture);
            if (key >= GHPhysicalKey.Numpad0 && key <= GHPhysicalKey.Numpad9)
                return "Num " + (key - GHPhysicalKey.Numpad0).ToString(CultureInfo.InvariantCulture);
            switch (key)
            {
            case GHPhysicalKey.Escape: return "Esc";
            case GHPhysicalKey.Tab: return "Tab";
            case GHPhysicalKey.CapsLock: return "Caps";
            case GHPhysicalKey.ShiftLeft:
            case GHPhysicalKey.ShiftRight: return "Shift";
            case GHPhysicalKey.ControlLeft:
            case GHPhysicalKey.ControlRight: return "Ctrl";
            case GHPhysicalKey.AltLeft: return mac ? "Option" : "Alt";
            case GHPhysicalKey.AltRight: return mac ? "Option" : "AltGr";
            case GHPhysicalKey.MetaLeft:
            case GHPhysicalKey.MetaRight: return mac ? "Cmd" : "Win";
            case GHPhysicalKey.ContextMenu: return "Menu";
            case GHPhysicalKey.Space: return "Space";
            case GHPhysicalKey.Enter: return "Enter";
            case GHPhysicalKey.Backspace: return "Bksp";
            case GHPhysicalKey.PrintScreen: return "PrtSc";
            case GHPhysicalKey.ScrollLock: return "ScrLk";
            case GHPhysicalKey.Pause: return "Pause";
            case GHPhysicalKey.Insert: return "Ins";
            case GHPhysicalKey.Delete: return "Del";
            case GHPhysicalKey.Home: return "Home";
            case GHPhysicalKey.End: return "End";
            case GHPhysicalKey.PageUp: return "PgUp";
            case GHPhysicalKey.PageDown: return "PgDn";
            case GHPhysicalKey.ArrowUp: return "Up";
            case GHPhysicalKey.ArrowDown: return "Down";
            case GHPhysicalKey.ArrowLeft: return "Left";
            case GHPhysicalKey.ArrowRight: return "Right";
            case GHPhysicalKey.NumLock: return "Num";
            case GHPhysicalKey.NumpadDecimal: return "Num .";
            case GHPhysicalKey.NumpadDivide: return "Num /";
            case GHPhysicalKey.NumpadMultiply: return "Num *";
            case GHPhysicalKey.NumpadSubtract: return "Num -";
            case GHPhysicalKey.NumpadAdd: return "Num +";
            case GHPhysicalKey.NumpadEnter: return "Enter";
            case GHPhysicalKey.NumpadEqual: return "Num =";
            case GHPhysicalKey.Lang1: return "Lang1";
            case GHPhysicalKey.Lang2: return "Lang2";
            case GHPhysicalKey.KanaMode: return "Kana";
            case GHPhysicalKey.Convert: return "Conv";
            case GHPhysicalKey.NonConvert: return "NConv";
            default:
                break;
            }
            char c = GHPhysicalKeys.UsCharacter(key, false);
            return c != '\0' ? c.ToString() : key.ToString();
        }
    }

    /* The modifier layer the drawn keyboard shows; AltGr is the layout's third level */
    public enum GHKeyboardLayer
    {
        None = 0,
        Shift,
        Ctrl,
        CtrlShift,
        Alt,
        AltShift,
        AltGr,
    }

    [Flags]
    public enum GHKeyCapFlags
    {
        None = 0,
        Modifier = 1,           /* Shift, Ctrl, Alt, Windows/Command and the lock keys */
        Free = 2,               /* no action in this context */
        SchemeKey = 4,
        CountDigit = 8,
        Reserved = 16,
        Unavailable = 32,
        Positional = 64,        /* a non-ASCII letter acting as the US letter of its key */
        Changed = 128,
        Pending = 256,
        DefaultBehavior = 512,  /* the game page's built-in handling of the key */
        Overridden = 1024,      /* the key's movement entry is overridden in this context */
        Internal = 2048,
    }

    /* What one keycap shows on a layer in a context */
    public sealed class GHKeyCapState
    {
        public GHPhysicalKey Key { get; internal set; }
        public GHKeyIdentity Identity { get; internal set; }
        public GHKeyBindingDisplay Display { get; internal set; }
        public string Corner { get; internal set; }
        public string Label { get; internal set; }
        public bool HasCategory { get; internal set; }
        public GHKeyBindingCategory Category { get; internal set; }
        public GHKeyCapFlags Flags { get; internal set; }

        /* A movement action other than up and down: drawn as an arrow, two for far, three for run */
        public bool IsMove { get; internal set; }
        public GHMoveDir MoveDir { get; internal set; }
        public GHMoveMode MoveMode { get; internal set; }

        /* "as A" for a positional default; null otherwise */
        public string Badge { get; internal set; }

        /* Why the key cannot be bound here, for the details bar; null when it can */
        public string LockReason { get; internal set; }

        public bool Has(GHKeyCapFlags flag)
        {
            return (Flags & flag) != 0;
        }
    }

    /* The keycap states of the drawn keyboard: each physical key's identity on a layer, from the selected layout, and
       what the display resolver says it does in a context */
    public static class GHKeyboardViewStates
    {
        public static GHKeyModifiers ModifiersOf(GHKeyboardLayer layer)
        {
            switch (layer)
            {
            case GHKeyboardLayer.Shift: return GHKeyModifiers.Shift;
            case GHKeyboardLayer.Ctrl: return GHKeyModifiers.Ctrl;
            case GHKeyboardLayer.CtrlShift: return GHKeyModifiers.Ctrl | GHKeyModifiers.Shift;
            case GHKeyboardLayer.Alt: return GHKeyModifiers.Alt;
            case GHKeyboardLayer.AltShift: return GHKeyModifiers.Alt | GHKeyModifiers.Shift;
            case GHKeyboardLayer.AltGr: return GHKeyModifiers.Ctrl | GHKeyModifiers.Alt;
            default: return GHKeyModifiers.None;
            }
        }

        /* The layer of the held modifiers; None when none is held */
        public static GHKeyboardLayer LayerOf(bool shift, bool ctrl, bool alt)
        {
            if (ctrl && alt)
                return GHKeyboardLayer.AltGr;
            if (ctrl)
                return shift ? GHKeyboardLayer.CtrlShift : GHKeyboardLayer.Ctrl;
            if (alt)
                return shift ? GHKeyboardLayer.AltShift : GHKeyboardLayer.Alt;
            return shift ? GHKeyboardLayer.Shift : GHKeyboardLayer.None;
        }

        /* "Shift", "Ctrl+Shift", "Option" and so on */
        public static string LayerDisplayName(GHKeyboardLayer layer, bool mac)
        {
            string alt = mac ? "Option" : "Alt";
            switch (layer)
            {
            case GHKeyboardLayer.Shift: return "Shift";
            case GHKeyboardLayer.Ctrl: return "Ctrl";
            case GHKeyboardLayer.CtrlShift: return "Ctrl+Shift";
            case GHKeyboardLayer.Alt: return alt;
            case GHKeyboardLayer.AltShift: return alt + "+Shift";
            case GHKeyboardLayer.AltGr: return "AltGr";
            default: return "None";
            }
        }

        /* The identity a physical key has on a layer with the layout; empty for a modifier key and for a key that
           types nothing there. corner is what the cap shows in its corner; reason says why a key has no identity. */
        public static GHKeyIdentity IdentityFor(GHPhysicalKey key, GHKeyboardLayer layer, GHKeyboardLayout layout, bool mac,
            out string corner, out string reason)
        {
            reason = null;
            corner = GHKeyboardViewLayout.DefaultCornerText(key, mac);
            GHKeyModifiers mods = ModifiersOf(layer);
            bool shift = (mods & GHKeyModifiers.Shift) != 0;
            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
                return default(GHKeyIdentity);

            GHNamedKey named = GHKeyIdentity.NamedKeyOf(key);
            if (named != GHNamedKey.None)
                return GHKeyIdentity.FromNamed(named, mods, key);

            if (!GHPhysicalKeys.IsAlphanumericBlock(key) || key == GHPhysicalKey.Space)
                return GHKeyIdentity.From(key, null, shift, (mods & GHKeyModifiers.Ctrl) != 0, (mods & GHKeyModifiers.Alt) != 0);

            bool altGr = layer == GHKeyboardLayer.AltGr;
            GHKeyboardLevel level = GHKeyboardLayout.LevelOf(shift, altGr);
            GHKeyboardLayout l = layout ?? GHKeyboardLayout.EnglishUs;
            string text = l.GetText(key, level);
            if (l.IsDeadKey(key, level))
            {
                corner = text ?? "";
                reason = "A dead key: it types an accent with the next key";
                return default(GHKeyIdentity);
            }
            if (string.IsNullOrEmpty(text))
            {
                if (altGr)
                {
                    corner = "";
                    reason = "The layout types nothing with AltGr on this key";
                    return default(GHKeyIdentity);
                }
                char us = GHPhysicalKeys.UsCharacter(key, shift);
                text = us != '\0' ? us.ToString() : null;
                if (text == null)
                {
                    corner = "";
                    reason = "The layout types nothing on this key";
                    return default(GHKeyIdentity);
                }
            }
            corner = text;
            if (altGr)
                return GHKeyIdentity.From(key, text, shift, false, false);
            return GHKeyIdentity.From(key, text, shift, (mods & GHKeyModifiers.Ctrl) != 0, (mods & GHKeyModifiers.Alt) != 0);
        }

        /* The state of one key on a layer in a context */
        public static GHKeyCapState Build(GHPhysicalKey key, GHKeyboardLayer layer, GHKeyContextKind context, GHKeyboardLayout layout,
            GHKeyBindingResolver resolver, bool mac)
        {
            GHKeyCapState state = new GHKeyCapState();
            state.Key = key;
            state.Label = "";
            string corner;
            string reason;
            GHKeyIdentity id = IdentityFor(key, layer, layout, mac, out corner, out reason);
            state.Identity = id;
            state.Corner = corner ?? "";

            if (GHPhysicalKeys.IsModifier(key) || GHPhysicalKeys.IsLock(key))
            {
                state.Flags = GHKeyCapFlags.Modifier;
                return state;
            }
            if (id.IsEmpty || resolver == null)
            {
                state.Flags = GHKeyCapFlags.Unavailable;
                state.LockReason = reason ?? "This key can't be used here";
                return state;
            }

            GHKeyBindingDisplay d = resolver.Resolve(id, context);
            state.Display = d;
            GHKeyCapFlags flags = GHKeyCapFlags.None;
            if ((d.Flags & GHKeyBindingFlags.Reserved) != 0)
            {
                state.Flags = GHKeyCapFlags.Reserved;
                state.LockReason = d.ReservedOwner;
                return state;
            }
            if ((d.Flags & GHKeyBindingFlags.Unavailable) != 0)
            {
                state.Flags = GHKeyCapFlags.Unavailable;
                state.LockReason = d.UnavailableReason;
                return state;
            }
            if ((d.Flags & GHKeyBindingFlags.SchemeKey) != 0)
            {
                flags |= GHKeyCapFlags.SchemeKey;
                state.LockReason = "The Movement keys setting uses this key";
            }
            if ((d.Flags & GHKeyBindingFlags.CountDigit) != 0)
            {
                flags |= GHKeyCapFlags.CountDigit;
                state.LockReason = "In Vi-keys this key types a count";
                state.Label = "Count";
            }
            if ((d.Flags & GHKeyBindingFlags.ChangedFromDefault) != 0)
                flags |= GHKeyCapFlags.Changed;
            if ((d.Flags & GHKeyBindingFlags.OverriddenInContext) != 0)
                flags |= GHKeyCapFlags.Overridden;
            if ((d.Flags & GHKeyBindingFlags.Internal) != 0)
                flags |= GHKeyCapFlags.Internal;
            if (d.IsPending)
                flags |= GHKeyCapFlags.Pending;
            if (d.Source == GHKeyBindingSource.DefaultBehavior)
                flags |= GHKeyCapFlags.DefaultBehavior;
            if (d.Source == GHKeyBindingSource.Positional && d.PositionalLetter > 0)
            {
                flags |= GHKeyCapFlags.Positional;
                state.Badge = "as " + char.ToUpperInvariant((char)d.PositionalLetter);
            }

            if (d.HasAction)
            {
                state.HasCategory = true;
                state.Category = GHKeyBindingCommandText.ActionCategory(d.Action, resolver.Catalog);
                if (d.Action.Kind == GHKeyTargetKind.Move && d.Action.Dir != GHMoveDir.Up && d.Action.Dir != GHMoveDir.Down)
                {
                    state.IsMove = true;
                    state.MoveDir = d.Action.Dir;
                    state.MoveMode = d.Action.Mode;
                }
                else if ((flags & GHKeyCapFlags.CountDigit) == 0)
                {
                    state.Label = GHKeyBindingCommandText.ActionShortName(d.Action, mac);
                }
            }
            else if ((flags & GHKeyCapFlags.CountDigit) == 0)
            {
                flags |= GHKeyCapFlags.Free;
            }
            state.Flags = flags;
            return state;
        }

        /* Every key of a geometry */
        public static Dictionary<GHPhysicalKey, GHKeyCapState> BuildAll(GHKeyboardGeometry geometry, GHKeyboardLayer layer, GHKeyContextKind context,
            GHKeyboardLayout layout, GHKeyBindingResolver resolver, bool mac)
        {
            Dictionary<GHPhysicalKey, GHKeyCapState> result = new Dictionary<GHPhysicalKey, GHKeyCapState>();
            if (geometry == null)
                return result;
            foreach (GHKeyboardKeyGeometry g in geometry.Keys)
                result[g.Key] = Build(g.Key, layer, context, layout, resolver, mac);
            return result;
        }
    }
}
