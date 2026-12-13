using System.Collections.Generic;

namespace GnollHackX
{
    /* The physical arrangement of the main block */
    public enum GHKeyboardFormFactor
    {
        Ansi = 0,
        Iso,
        Jis,
        Abnt2,
        Korean,
    }

    /* Full has the navigation block and the keypad, Tenkeyless only the navigation block, Compact neither */
    public enum GHKeyboardSize
    {
        Full = 0,
        Tenkeyless,
        Compact,
    }

    public enum GHKeyboardBlock
    {
        Function = 0,
        Main,
        Navigation,
        Keypad,
    }

    /* IsoEnter is an L: the full width on its upper row, and on its lower row only the part from IsoEnterLowerInset
       to the right edge */
    public enum GHKeyboardKeyShape
    {
        Rectangle = 0,
        IsoEnter,
    }

    /* One key in key units: 1 is the width of a letter key, x grows to the right and y downward */
    public struct GHKeyboardKeyGeometry
    {
        public const float IsoEnterLowerInset = 0.25f;

        public readonly GHPhysicalKey Key;
        public readonly float X;
        public readonly float Y;
        public readonly float Width;
        public readonly float Height;
        public readonly int Row;
        public readonly GHKeyboardBlock Block;
        public readonly GHKeyboardKeyShape Shape;

        public GHKeyboardKeyGeometry(GHPhysicalKey key, float x, float y, float width, float height, int row, GHKeyboardBlock block,
            GHKeyboardKeyShape shape)
        {
            Key = key;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Row = row;
            Block = block;
            Shape = shape;
        }

        public float Right { get { return X + Width; } }
        public float Bottom { get { return Y + Height; } }

        /* Whether the point lies on the key, honoring the ISO Enter's shape; the right and bottom edges are outside */
        public bool Contains(float x, float y)
        {
            if (x < X || x >= X + Width || y < Y || y >= Y + Height)
                return false;
            if (Shape == GHKeyboardKeyShape.IsoEnter && y >= Y + 1f && x < X + IsoEnterLowerInset)
                return false;
            return true;
        }
    }

    /* A drawable keyboard: every key's position and size in key units, so that a view can scale it */
    public sealed class GHKeyboardGeometry
    {
        public const int FunctionRow = 0;
        public const int NumberRow = 1;
        public const int TopLetterRow = 2;
        public const int HomeRow = 3;
        public const int BottomLetterRow = 4;
        public const int ModifierRow = 5;
        public const int RowCount = 6;

        private const float MainWidth = 15f;
        private const float NavigationX = 15.25f;
        private const float KeypadX = 18.5f;
        private const float FullWidth = 22.5f;
        private const float TenkeylessWidth = 18.25f;
        private const float RowGap = 0.5f;

        private readonly List<GHKeyboardKeyGeometry> _keys = new List<GHKeyboardKeyGeometry>();
        private readonly Dictionary<GHPhysicalKey, int> _indexByKey = new Dictionary<GHPhysicalKey, int>();

        public GHKeyboardFormFactor FormFactor { get; private set; }
        public GHKeyboardSize Size { get; private set; }
        /* Mac modifier order (Control, Option, Command) and, on ISO, the Mac swap of Backquote and IntlBackslash */
        public bool IsMac { get; private set; }
        public float Width { get; private set; }
        public float Height { get; private set; }
        public IReadOnlyList<GHKeyboardKeyGeometry> Keys { get { return _keys; } }

        private GHKeyboardGeometry(GHKeyboardFormFactor formFactor, GHKeyboardSize size, bool mac)
        {
            FormFactor = formFactor;
            Size = size;
            IsMac = mac;
            Width = size == GHKeyboardSize.Full ? FullWidth : size == GHKeyboardSize.Tenkeyless ? TenkeylessWidth : MainWidth;
            Height = RowY(ModifierRow) + 1f;
        }

        public static GHKeyboardGeometry Create(GHKeyboardFormFactor formFactor, GHKeyboardSize size = GHKeyboardSize.Full, bool mac = false)
        {
            GHKeyboardGeometry geometry = new GHKeyboardGeometry(formFactor, size, mac);
            geometry.AddFunctionRow();
            geometry.AddMainBlock();
            if (size != GHKeyboardSize.Compact)
                geometry.AddNavigationBlock();
            if (size == GHKeyboardSize.Full)
                geometry.AddKeypad();
            return geometry;
        }

        /* The top edge of a row; the function row is followed by a gap */
        public static float RowY(int row)
        {
            return row <= FunctionRow ? 0f : row + RowGap;
        }

        public bool Contains(GHPhysicalKey key)
        {
            return _indexByKey.ContainsKey(key);
        }

        public bool TryGetKey(GHPhysicalKey key, out GHKeyboardKeyGeometry geometry)
        {
            int index;
            if (_indexByKey.TryGetValue(key, out index))
            {
                geometry = _keys[index];
                return true;
            }
            geometry = default(GHKeyboardKeyGeometry);
            return false;
        }

        /* GHPhysicalKey.None when no key is at the point */
        public GHPhysicalKey KeyAt(float x, float y)
        {
            int i;
            for (i = 0; i < _keys.Count; i++)
            {
                if (_keys[i].Contains(x, y))
                    return _keys[i].Key;
            }
            return GHPhysicalKey.None;
        }

        public List<GHKeyboardKeyGeometry> KeysInRow(int row)
        {
            List<GHKeyboardKeyGeometry> result = new List<GHKeyboardKeyGeometry>();
            int i;
            for (i = 0; i < _keys.Count; i++)
            {
                if (_keys[i].Row == row)
                    result.Add(_keys[i]);
            }
            return result;
        }

        private void Add(GHPhysicalKey key, float x, int row, float width, GHKeyboardBlock block)
        {
            Add(key, x, row, width, 1f, block, GHKeyboardKeyShape.Rectangle);
        }

        private void Add(GHPhysicalKey key, float x, int row, float width, float height, GHKeyboardBlock block, GHKeyboardKeyShape shape)
        {
            _indexByKey[key] = _keys.Count;
            _keys.Add(new GHKeyboardKeyGeometry(key, x, RowY(row), width, height, row, block, shape));
        }

        /* Adds keys side by side from x, each of the given width; returns the x after the last one */
        private float AddRun(float x, int row, float width, GHKeyboardBlock block, params GHPhysicalKey[] keys)
        {
            int i;
            for (i = 0; i < keys.Length; i++)
            {
                Add(keys[i], x, row, width, block);
                x += width;
            }
            return x;
        }

        private void AddFunctionRow()
        {
            const GHKeyboardBlock block = GHKeyboardBlock.Function;
            Add(GHPhysicalKey.Escape, 0f, FunctionRow, 1f, block);
            AddRun(2f, FunctionRow, 1f, block, GHPhysicalKey.F1, GHPhysicalKey.F2, GHPhysicalKey.F3, GHPhysicalKey.F4);
            AddRun(6.5f, FunctionRow, 1f, block, GHPhysicalKey.F5, GHPhysicalKey.F6, GHPhysicalKey.F7, GHPhysicalKey.F8);
            AddRun(11f, FunctionRow, 1f, block, GHPhysicalKey.F9, GHPhysicalKey.F10, GHPhysicalKey.F11, GHPhysicalKey.F12);
        }

        private void AddMainBlock()
        {
            const GHKeyboardBlock block = GHKeyboardBlock.Main;
            bool isoEnter = FormFactor != GHKeyboardFormFactor.Ansi && FormFactor != GHKeyboardFormFactor.Korean;
            bool macIso = IsMac && FormFactor == GHKeyboardFormFactor.Iso;

            /* Number row */
            float x = 0f;
            Add(macIso ? GHPhysicalKey.IntlBackslash : GHPhysicalKey.Backquote, x, NumberRow, 1f, block);
            x = AddRun(1f, NumberRow, 1f, block,
                GHPhysicalKey.Digit1, GHPhysicalKey.Digit2, GHPhysicalKey.Digit3, GHPhysicalKey.Digit4, GHPhysicalKey.Digit5,
                GHPhysicalKey.Digit6, GHPhysicalKey.Digit7, GHPhysicalKey.Digit8, GHPhysicalKey.Digit9, GHPhysicalKey.Digit0,
                GHPhysicalKey.Minus, GHPhysicalKey.Equal);
            if (FormFactor == GHKeyboardFormFactor.Jis)
            {
                Add(GHPhysicalKey.IntlYen, x, NumberRow, 1f, block);
                Add(GHPhysicalKey.Backspace, x + 1f, NumberRow, 1f, block);
            }
            else
            {
                Add(GHPhysicalKey.Backspace, x, NumberRow, 2f, block);
            }

            /* Top letter row */
            Add(GHPhysicalKey.Tab, 0f, TopLetterRow, 1.5f, block);
            x = AddRun(1.5f, TopLetterRow, 1f, block,
                GHPhysicalKey.KeyQ, GHPhysicalKey.KeyW, GHPhysicalKey.KeyE, GHPhysicalKey.KeyR, GHPhysicalKey.KeyT,
                GHPhysicalKey.KeyY, GHPhysicalKey.KeyU, GHPhysicalKey.KeyI, GHPhysicalKey.KeyO, GHPhysicalKey.KeyP,
                GHPhysicalKey.BracketLeft, GHPhysicalKey.BracketRight);
            if (isoEnter)
                Add(GHPhysicalKey.Enter, x, TopLetterRow, MainWidth - x, 2f, block, GHKeyboardKeyShape.IsoEnter);
            else
                Add(GHPhysicalKey.Backslash, x, TopLetterRow, MainWidth - x, block);

            /* Home row */
            Add(GHPhysicalKey.CapsLock, 0f, HomeRow, 1.75f, block);
            x = AddRun(1.75f, HomeRow, 1f, block,
                GHPhysicalKey.KeyA, GHPhysicalKey.KeyS, GHPhysicalKey.KeyD, GHPhysicalKey.KeyF, GHPhysicalKey.KeyG,
                GHPhysicalKey.KeyH, GHPhysicalKey.KeyJ, GHPhysicalKey.KeyK, GHPhysicalKey.KeyL, GHPhysicalKey.Semicolon,
                GHPhysicalKey.Quote);
            if (isoEnter)
                Add(GHPhysicalKey.Backslash, x, HomeRow, 1f, block);
            else
                Add(GHPhysicalKey.Enter, x, HomeRow, MainWidth - x, block);

            /* Bottom letter row */
            bool hasIntlBackslash = FormFactor == GHKeyboardFormFactor.Iso || FormFactor == GHKeyboardFormFactor.Abnt2;
            bool hasIntlRo = FormFactor == GHKeyboardFormFactor.Jis || FormFactor == GHKeyboardFormFactor.Abnt2;
            if (hasIntlBackslash)
            {
                Add(GHPhysicalKey.ShiftLeft, 0f, BottomLetterRow, 1.25f, block);
                Add(macIso ? GHPhysicalKey.Backquote : GHPhysicalKey.IntlBackslash, 1.25f, BottomLetterRow, 1f, block);
            }
            else
            {
                Add(GHPhysicalKey.ShiftLeft, 0f, BottomLetterRow, 2.25f, block);
            }
            x = AddRun(2.25f, BottomLetterRow, 1f, block,
                GHPhysicalKey.KeyZ, GHPhysicalKey.KeyX, GHPhysicalKey.KeyC, GHPhysicalKey.KeyV, GHPhysicalKey.KeyB,
                GHPhysicalKey.KeyN, GHPhysicalKey.KeyM, GHPhysicalKey.Comma, GHPhysicalKey.Period, GHPhysicalKey.Slash);
            if (hasIntlRo)
            {
                Add(GHPhysicalKey.IntlRo, x, BottomLetterRow, 1f, block);
                x += 1f;
            }
            Add(GHPhysicalKey.ShiftRight, x, BottomLetterRow, MainWidth - x, block);

            AddModifierRow();
        }

        private void AddModifierRow()
        {
            const GHKeyboardBlock block = GHKeyboardBlock.Main;
            const int row = ModifierRow;
            float x;
            if (IsMac)
            {
                if (FormFactor == GHKeyboardFormFactor.Jis)
                {
                    x = AddRun(0f, row, 1.25f, block, GHPhysicalKey.ControlLeft, GHPhysicalKey.AltLeft, GHPhysicalKey.MetaLeft,
                        GHPhysicalKey.Lang2);
                    Add(GHPhysicalKey.Space, x, row, 5f, block);
                    AddRun(x + 5f, row, 1.25f, block, GHPhysicalKey.Lang1, GHPhysicalKey.MetaRight, GHPhysicalKey.AltRight,
                        GHPhysicalKey.ControlRight);
                }
                else
                {
                    Add(GHPhysicalKey.ControlLeft, 0f, row, 1.5f, block);
                    Add(GHPhysicalKey.AltLeft, 1.5f, row, 1.25f, block);
                    Add(GHPhysicalKey.MetaLeft, 2.75f, row, 1.5f, block);
                    Add(GHPhysicalKey.Space, 4.25f, row, 6.5f, block);
                    Add(GHPhysicalKey.MetaRight, 10.75f, row, 1.5f, block);
                    Add(GHPhysicalKey.AltRight, 12.25f, row, 1.25f, block);
                    Add(GHPhysicalKey.ControlRight, 13.5f, row, 1.5f, block);
                }
                return;
            }

            switch (FormFactor)
            {
            case GHKeyboardFormFactor.Jis:
                x = AddRun(0f, row, 1.25f, block, GHPhysicalKey.ControlLeft, GHPhysicalKey.MetaLeft, GHPhysicalKey.AltLeft,
                    GHPhysicalKey.NonConvert);
                Add(GHPhysicalKey.Space, x, row, 3.75f, block);
                AddRun(x + 3.75f, row, 1.25f, block, GHPhysicalKey.Convert, GHPhysicalKey.KanaMode, GHPhysicalKey.AltRight,
                    GHPhysicalKey.ContextMenu, GHPhysicalKey.ControlRight);
                break;
            case GHKeyboardFormFactor.Korean:
                x = AddRun(0f, row, 1.25f, block, GHPhysicalKey.ControlLeft, GHPhysicalKey.MetaLeft, GHPhysicalKey.AltLeft,
                    GHPhysicalKey.Lang2);
                Add(GHPhysicalKey.Space, x, row, 3.75f, block);
                AddRun(x + 3.75f, row, 1.25f, block, GHPhysicalKey.Lang1, GHPhysicalKey.AltRight, GHPhysicalKey.MetaRight,
                    GHPhysicalKey.ContextMenu, GHPhysicalKey.ControlRight);
                break;
            default:
                x = AddRun(0f, row, 1.25f, block, GHPhysicalKey.ControlLeft, GHPhysicalKey.MetaLeft, GHPhysicalKey.AltLeft);
                Add(GHPhysicalKey.Space, x, row, 6.25f, block);
                AddRun(x + 6.25f, row, 1.25f, block, GHPhysicalKey.AltRight, GHPhysicalKey.MetaRight, GHPhysicalKey.ContextMenu,
                    GHPhysicalKey.ControlRight);
                break;
            }
        }

        private void AddNavigationBlock()
        {
            const GHKeyboardBlock block = GHKeyboardBlock.Navigation;
            AddRun(NavigationX, FunctionRow, 1f, block, GHPhysicalKey.PrintScreen, GHPhysicalKey.ScrollLock, GHPhysicalKey.Pause);
            AddRun(NavigationX, NumberRow, 1f, block, GHPhysicalKey.Insert, GHPhysicalKey.Home, GHPhysicalKey.PageUp);
            AddRun(NavigationX, TopLetterRow, 1f, block, GHPhysicalKey.Delete, GHPhysicalKey.End, GHPhysicalKey.PageDown);
            Add(GHPhysicalKey.ArrowUp, NavigationX + 1f, BottomLetterRow, 1f, block);
            AddRun(NavigationX, ModifierRow, 1f, block, GHPhysicalKey.ArrowLeft, GHPhysicalKey.ArrowDown, GHPhysicalKey.ArrowRight);
        }

        private void AddKeypad()
        {
            const GHKeyboardBlock block = GHKeyboardBlock.Keypad;
            AddRun(KeypadX, NumberRow, 1f, block, GHPhysicalKey.NumLock, GHPhysicalKey.NumpadDivide, GHPhysicalKey.NumpadMultiply,
                GHPhysicalKey.NumpadSubtract);
            AddRun(KeypadX, TopLetterRow, 1f, block, GHPhysicalKey.Numpad7, GHPhysicalKey.Numpad8, GHPhysicalKey.Numpad9);
            Add(GHPhysicalKey.NumpadAdd, KeypadX + 3f, TopLetterRow, 1f, 2f, block, GHKeyboardKeyShape.Rectangle);
            AddRun(KeypadX, HomeRow, 1f, block, GHPhysicalKey.Numpad4, GHPhysicalKey.Numpad5, GHPhysicalKey.Numpad6);
            AddRun(KeypadX, BottomLetterRow, 1f, block, GHPhysicalKey.Numpad1, GHPhysicalKey.Numpad2, GHPhysicalKey.Numpad3);
            Add(GHPhysicalKey.NumpadEnter, KeypadX + 3f, BottomLetterRow, 1f, 2f, block, GHKeyboardKeyShape.Rectangle);
            Add(GHPhysicalKey.Numpad0, KeypadX, ModifierRow, 2f, block);
            Add(GHPhysicalKey.NumpadDecimal, KeypadX + 2f, ModifierRow, 1f, block);
        }
    }
}
