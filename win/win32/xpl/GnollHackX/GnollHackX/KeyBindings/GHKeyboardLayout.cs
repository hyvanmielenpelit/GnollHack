using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* AltGr is Ctrl+Alt (right Alt) on Windows and Linux, and Option on macOS */
    public enum GHKeyboardLevel
    {
        Base = 0,
        Shift = 1,
        AltGr = 2,
        AltGrShift = 3,
    }

    [Flags]
    public enum GHKeyboardDeadKeys
    {
        None = 0,
        Base = 1,
        Shift = 2,
        AltGr = 4,
        AltGrShift = 8,
    }

    /* Reads the keyboard layout the platform has active. GHKeyboardLayout.Reader holds the one for this platform. */
    public interface IGHKeyboardLayoutReader
    {
        /* Null when the platform cannot tell the layout */
        GHKeyboardLayout ReadCurrentLayout();

        /* The language or locale tag of the active input source, such as "fi-FI"; null when unknown */
        string CurrentLanguage { get; }
    }

    /* What a keyboard layout types on each physical key, on four levels. A dead key's text is its spacing accent. The
       built-in layouts are read-only; Clone and WithOverrides give writable copies. */
    public sealed partial class GHKeyboardLayout
    {
        public const int LevelCount = 4;
        public const string EnglishUsId = "us";

        private sealed class KeyEntry
        {
            public readonly string[] Texts = new string[LevelCount];
            public GHKeyboardDeadKeys DeadKeys;
        }

        private struct KeyLevel
        {
            public GHPhysicalKey Key;
            public GHKeyboardLevel Level;
        }

        private static GHKeyboardLayout[] _builtInLayouts;

        private static readonly GHPhysicalKey[] LetterKeys = new GHPhysicalKey[]
        {
            GHPhysicalKey.KeyA, GHPhysicalKey.KeyB, GHPhysicalKey.KeyC, GHPhysicalKey.KeyD, GHPhysicalKey.KeyE, GHPhysicalKey.KeyF,
            GHPhysicalKey.KeyG, GHPhysicalKey.KeyH, GHPhysicalKey.KeyI, GHPhysicalKey.KeyJ, GHPhysicalKey.KeyK, GHPhysicalKey.KeyL,
            GHPhysicalKey.KeyM, GHPhysicalKey.KeyN, GHPhysicalKey.KeyO, GHPhysicalKey.KeyP, GHPhysicalKey.KeyQ, GHPhysicalKey.KeyR,
            GHPhysicalKey.KeyS, GHPhysicalKey.KeyT, GHPhysicalKey.KeyU, GHPhysicalKey.KeyV, GHPhysicalKey.KeyW, GHPhysicalKey.KeyX,
            GHPhysicalKey.KeyY, GHPhysicalKey.KeyZ,
        };

        /* The keys of the alphanumeric block that a layout gives characters, which the platform readers read */
        public static readonly IReadOnlyList<GHPhysicalKey> CharacterKeys = new GHPhysicalKey[]
        {
            GHPhysicalKey.Backquote, GHPhysicalKey.Digit1, GHPhysicalKey.Digit2, GHPhysicalKey.Digit3, GHPhysicalKey.Digit4,
            GHPhysicalKey.Digit5, GHPhysicalKey.Digit6, GHPhysicalKey.Digit7, GHPhysicalKey.Digit8, GHPhysicalKey.Digit9,
            GHPhysicalKey.Digit0, GHPhysicalKey.Minus, GHPhysicalKey.Equal, GHPhysicalKey.IntlYen,
            GHPhysicalKey.KeyQ, GHPhysicalKey.KeyW, GHPhysicalKey.KeyE, GHPhysicalKey.KeyR, GHPhysicalKey.KeyT, GHPhysicalKey.KeyY,
            GHPhysicalKey.KeyU, GHPhysicalKey.KeyI, GHPhysicalKey.KeyO, GHPhysicalKey.KeyP, GHPhysicalKey.BracketLeft,
            GHPhysicalKey.BracketRight, GHPhysicalKey.Backslash,
            GHPhysicalKey.KeyA, GHPhysicalKey.KeyS, GHPhysicalKey.KeyD, GHPhysicalKey.KeyF, GHPhysicalKey.KeyG, GHPhysicalKey.KeyH,
            GHPhysicalKey.KeyJ, GHPhysicalKey.KeyK, GHPhysicalKey.KeyL, GHPhysicalKey.Semicolon, GHPhysicalKey.Quote,
            GHPhysicalKey.IntlBackslash, GHPhysicalKey.KeyZ, GHPhysicalKey.KeyX, GHPhysicalKey.KeyC, GHPhysicalKey.KeyV,
            GHPhysicalKey.KeyB, GHPhysicalKey.KeyN, GHPhysicalKey.KeyM, GHPhysicalKey.Comma, GHPhysicalKey.Period,
            GHPhysicalKey.Slash, GHPhysicalKey.IntlRo,
        };

        private readonly SortedDictionary<GHPhysicalKey, KeyEntry> _keys = new SortedDictionary<GHPhysicalKey, KeyEntry>();
        private Dictionary<char, KeyLevel> _inverse;
        private string[] _windowsKlids = new string[0];

        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public GHKeyboardFormFactor FormFactor { get; private set; }
        /* False for layouts whose letter keys type a non-Latin script, which play positionally */
        public bool IsLatin { get; private set; }
        public bool IsReadOnly { get; private set; }

        /* Null means the built-in table chosen by the locale */
        public static IGHKeyboardLayoutReader Reader { get; set; }

        public GHKeyboardLayout(string id, string displayName, GHKeyboardFormFactor formFactor, bool isLatin)
        {
            Id = id ?? "";
            DisplayName = displayName ?? Id;
            FormFactor = formFactor;
            IsLatin = isLatin;
        }

        /* The Windows keyboard layout identifiers (KLIDs) that this built-in layout stands for */
        public IReadOnlyList<string> WindowsKlids { get { return _windowsKlids; } }

        /* The keys with at least one level, in enum order */
        public IEnumerable<GHPhysicalKey> Keys { get { return _keys.Keys; } }

        public bool HasAltGr
        {
            get
            {
                foreach (KeyEntry entry in _keys.Values)
                {
                    if (entry.Texts[(int)GHKeyboardLevel.AltGr] != null || entry.Texts[(int)GHKeyboardLevel.AltGrShift] != null)
                        return true;
                }
                return false;
            }
        }

        public void SetKey(GHPhysicalKey key, string baseText, string shiftText, string altGrText, string altGrShiftText,
            GHKeyboardDeadKeys deadKeys)
        {
            CheckWritable();
            if (string.IsNullOrEmpty(baseText) && string.IsNullOrEmpty(shiftText) && string.IsNullOrEmpty(altGrText)
                && string.IsNullOrEmpty(altGrShiftText))
            {
                _keys.Remove(key);
            }
            else
            {
                KeyEntry entry = new KeyEntry();
                entry.Texts[(int)GHKeyboardLevel.Base] = NullIfEmpty(baseText);
                entry.Texts[(int)GHKeyboardLevel.Shift] = NullIfEmpty(shiftText);
                entry.Texts[(int)GHKeyboardLevel.AltGr] = NullIfEmpty(altGrText);
                entry.Texts[(int)GHKeyboardLevel.AltGrShift] = NullIfEmpty(altGrShiftText);
                entry.DeadKeys = deadKeys;
                _keys[key] = entry;
            }
            _inverse = null;
        }

        /* A null or empty text removes the level */
        public void SetLevel(GHPhysicalKey key, GHKeyboardLevel level, string text, bool isDead)
        {
            CheckWritable();
            KeyEntry entry;
            if (!_keys.TryGetValue(key, out entry))
            {
                if (string.IsNullOrEmpty(text))
                    return;
                entry = new KeyEntry();
                _keys[key] = entry;
            }
            entry.Texts[(int)level] = NullIfEmpty(text);
            GHKeyboardDeadKeys flag = DeadFlag(level);
            if (isDead && entry.Texts[(int)level] != null)
                entry.DeadKeys |= flag;
            else
                entry.DeadKeys &= ~flag;
            if (entry.Texts[0] == null && entry.Texts[1] == null && entry.Texts[2] == null && entry.Texts[3] == null)
                _keys.Remove(key);
            _inverse = null;
        }

        /* Null when the key types nothing on the level */
        public string GetText(GHPhysicalKey key, GHKeyboardLevel level)
        {
            KeyEntry entry;
            return _keys.TryGetValue(key, out entry) ? entry.Texts[(int)level] : null;
        }

        /* '\0' when the key types nothing or more than one character on the level */
        public char GetCharacter(GHPhysicalKey key, GHKeyboardLevel level)
        {
            string text = GetText(key, level);
            return text != null && text.Length == 1 ? text[0] : '\0';
        }

        public bool IsDeadKey(GHPhysicalKey key, GHKeyboardLevel level)
        {
            KeyEntry entry;
            return _keys.TryGetValue(key, out entry) && (entry.DeadKeys & DeadFlag(level)) != 0;
        }

        public GHKeyboardDeadKeys GetDeadKeys(GHPhysicalKey key)
        {
            KeyEntry entry;
            return _keys.TryGetValue(key, out entry) ? entry.DeadKeys : GHKeyboardDeadKeys.None;
        }

        /* The physical key that types the character, GHPhysicalKey.None when none does. Dead keys do not count. The
           lowest level wins, then the lowest key in enum order. */
        public GHPhysicalKey PhysicalKeyFor(char character)
        {
            GHKeyboardLevel level;
            GHPhysicalKey key;
            return TryGetPhysicalKey(character, out key, out level) ? key : GHPhysicalKey.None;
        }

        public bool TryGetPhysicalKey(char character, out GHPhysicalKey key, out GHKeyboardLevel level)
        {
            Dictionary<char, KeyLevel> inverse = _inverse;
            if (inverse == null)
            {
                inverse = BuildInverse();
                _inverse = inverse;
            }
            KeyLevel keyLevel;
            if (inverse.TryGetValue(character, out keyLevel))
            {
                key = keyLevel.Key;
                level = keyLevel.Level;
                return true;
            }
            key = GHPhysicalKey.None;
            level = GHKeyboardLevel.Base;
            return false;
        }

        private Dictionary<char, KeyLevel> BuildInverse()
        {
            Dictionary<char, KeyLevel> inverse = new Dictionary<char, KeyLevel>();
            int level;
            for (level = 0; level < LevelCount; level++)
            {
                GHKeyboardDeadKeys flag = DeadFlag((GHKeyboardLevel)level);
                foreach (KeyValuePair<GHPhysicalKey, KeyEntry> kvp in _keys)
                {
                    string text = kvp.Value.Texts[level];
                    if (text == null || text.Length != 1 || (kvp.Value.DeadKeys & flag) != 0 || inverse.ContainsKey(text[0]))
                        continue;
                    KeyLevel keyLevel;
                    keyLevel.Key = kvp.Key;
                    keyLevel.Level = (GHKeyboardLevel)level;
                    inverse[text[0]] = keyLevel;
                }
            }
            return inverse;
        }

        /* The letter 'a'-'z' that a key is under Ctrl or Alt: the one it types on the Base level; else the US letter of
           a KeyA-KeyZ that types a non-ASCII character there or whose layout has no Latin letters. '\0' for a key that
           stays the character it types, such as the comma key of AZERTY. */
        public char LetterUnderModifiers(GHPhysicalKey key)
        {
            char c = GetCharacter(key, GHKeyboardLevel.Base);
            if (c >= 'a' && c <= 'z')
                return c;
            return !IsLatin || c > 0x7F ? GHPhysicalKeys.UsLetter(key) : '\0';
        }

        /* The identity of a key of the alphanumeric block pressed with Ctrl, Alt or both. The Key Bindings screen and the
           platforms both name such a key with this, so that a binding made on the screen is the key a press sends. A key
           without a letter is the character it types with the current Shift, or its US character when the layout has
           none; empty for a dead key. AltGr is neither: its character has no modifiers. */
        public GHKeyIdentity KeyUnderModifiers(GHPhysicalKey key, bool shift, bool ctrl, bool alt)
        {
            char letter = LetterUnderModifiers(key);
            if (letter != '\0')
                return GHKeyIdentity.FromCharacter(shift ? char.ToUpperInvariant(letter) : letter, ctrl, alt, shift, key);
            GHKeyboardLevel level = LevelOf(shift, false);
            if (IsDeadKey(key, level))
                return default(GHKeyIdentity);
            string text = GetText(key, level);
            return GHKeyIdentity.FromCharacter(text != null ? char.ConvertToUtf32(text, 0) : GHPhysicalKeys.UsCharacter(key, shift),
                ctrl, alt, shift, key);
        }

        /* A writable copy, optionally with another id, name, form factor or script */
        public GHKeyboardLayout Clone(string id = null, string displayName = null, GHKeyboardFormFactor? formFactor = null,
            bool? isLatin = null)
        {
            GHKeyboardLayout copy = new GHKeyboardLayout(id ?? Id, displayName ?? DisplayName, formFactor ?? FormFactor, isLatin ?? IsLatin);
            copy._windowsKlids = _windowsKlids;
            foreach (KeyValuePair<GHPhysicalKey, KeyEntry> kvp in _keys)
            {
                KeyEntry entry = new KeyEntry();
                Array.Copy(kvp.Value.Texts, entry.Texts, LevelCount);
                entry.DeadKeys = kvp.Value.DeadKeys;
                copy._keys[kvp.Key] = entry;
            }
            return copy;
        }

        /* A writable copy with the learned characters in place of the table's; a learned level is never dead */
        public GHKeyboardLayout WithOverrides(GHKeyboardLayoutOverrides overrides)
        {
            GHKeyboardLayout copy = Clone();
            if (overrides != null)
            {
                foreach (KeyValuePair<GHPhysicalKey, string[]> kvp in overrides.Entries)
                {
                    int level;
                    for (level = 0; level < LevelCount; level++)
                    {
                        if (kvp.Value[level] != null)
                            copy.SetLevel(kvp.Key, (GHKeyboardLevel)level, kvp.Value[level], false);
                    }
                }
            }
            return copy;
        }

        /* Whether at least half of the letter keys type a Latin letter on the base level, for layouts read from a
           platform that does not name the script */
        public bool HasLatinLetters()
        {
            int latin = 0;
            int i;
            for (i = 0; i < LetterKeys.Length; i++)
            {
                char c = GetCharacter(LetterKeys[i], GHKeyboardLevel.Base);
                if (c != '\0' && char.IsLetter(c) && c < 0x0250)
                    latin++;
            }
            return latin >= 13;
        }

        /* ISO when the key beside left Shift types something other than Backslash does, else ANSI */
        public GHKeyboardFormFactor GuessFormFactor()
        {
            string intlBase = GetText(GHPhysicalKey.IntlBackslash, GHKeyboardLevel.Base);
            if (intlBase == null)
                return GHKeyboardFormFactor.Ansi;
            if (intlBase == GetText(GHPhysicalKey.Backslash, GHKeyboardLevel.Base)
                && GetText(GHPhysicalKey.IntlBackslash, GHKeyboardLevel.Shift) == GetText(GHPhysicalKey.Backslash, GHKeyboardLevel.Shift))
                return GHKeyboardFormFactor.Ansi;
            return GHKeyboardFormFactor.Iso;
        }

        /* Eight hexadecimal digits that stay the same between runs for the same character table: FNV-1a over the
           texts and dead flags of the character keys */
        public string TableId()
        {
            uint hash = 2166136261;
            int i, level;
            for (i = 0; i < CharacterKeys.Count; i++)
            {
                GHPhysicalKey key = CharacterKeys[i];
                for (level = 0; level < LevelCount; level++)
                {
                    string text = GetText(key, (GHKeyboardLevel)level);
                    if (text != null)
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(text);
                        int j;
                        for (j = 0; j < bytes.Length; j++)
                            hash = FnvStep(hash, bytes[j]);
                    }
                    hash = FnvStep(hash, 0x1F);
                }
                hash = FnvStep(hash, (byte)GetDeadKeys(key));
                hash = FnvStep(hash, 0x1E);
            }
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        private static uint FnvStep(uint hash, byte value)
        {
            unchecked
            {
                return (hash ^ value) * 16777619;
            }
        }

        public void MakeReadOnly()
        {
            IsReadOnly = true;
        }

        private void CheckWritable()
        {
            if (IsReadOnly)
                throw new InvalidOperationException("Keyboard layout " + Id + " is read-only.");
        }

        private void SetWindowsKlids(params string[] klids)
        {
            _windowsKlids = klids ?? new string[0];
        }

        private static string NullIfEmpty(string text)
        {
            return string.IsNullOrEmpty(text) ? null : text;
        }

        public static GHKeyboardDeadKeys DeadFlag(GHKeyboardLevel level)
        {
            return (GHKeyboardDeadKeys)(1 << (int)level);
        }

        public static GHKeyboardLevel LevelOf(bool shift, bool altGr)
        {
            return (GHKeyboardLevel)((shift ? 1 : 0) | (altGr ? 2 : 0));
        }

        /* Whether text is what Caps Lock makes of the key: an uppercase letter on the Base or AltGr level, or a
           lowercase one on a Shift level, that is the other case of the layout's letter there. The opposite is a
           correction of a letter learned with Caps Lock on. */
        public bool IsCapsLockVariant(GHPhysicalKey key, GHKeyboardLevel level, string text)
        {
            string shown = GetText(key, level);
            if (shown == null || shown.Length != 1 || text == null || text.Length != 1)
                return false;
            bool isShiftLevel = level == GHKeyboardLevel.Shift || level == GHKeyboardLevel.AltGrShift;
            return isShiftLevel ? IsUpperOf(shown[0], text[0]) : IsUpperOf(text[0], shown[0]);
        }

        /* The Turkish pairs are not in the invariant case mapping */
        private static bool IsUpperOf(char upper, char lower)
        {
            if (upper == lower)
                return false;
            return (char.IsUpper(upper) && char.ToLowerInvariant(upper) == lower) || (upper == 'I' && lower == 'ı')
                || (upper == 'İ' && lower == 'i');
        }

        /* The built-in layouts, read-only, in display order with English (US) first */
        public static IReadOnlyList<GHKeyboardLayout> BuiltInLayouts
        {
            get
            {
                GHKeyboardLayout[] layouts = _builtInLayouts;
                if (layouts == null)
                {
                    layouts = CreateBuiltInLayouts();
                    int i;
                    for (i = 0; i < layouts.Length; i++)
                        layouts[i].MakeReadOnly();
                    _builtInLayouts = layouts;
                }
                return layouts;
            }
        }

        public static GHKeyboardLayout EnglishUs { get { return GetBuiltIn(EnglishUsId); } }

        /* Null when no built-in layout has the id */
        public static GHKeyboardLayout GetBuiltIn(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            IReadOnlyList<GHKeyboardLayout> layouts = BuiltInLayouts;
            int i;
            for (i = 0; i < layouts.Count; i++)
            {
                if (string.Equals(layouts[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return layouts[i];
            }
            return null;
        }

        /* Null when no built-in layout stands for the Windows KLID, such as "0000040B" */
        public static GHKeyboardLayout FindByWindowsKlid(string klid)
        {
            if (string.IsNullOrEmpty(klid))
                return null;
            IReadOnlyList<GHKeyboardLayout> layouts = BuiltInLayouts;
            int i, j;
            for (i = 0; i < layouts.Count; i++)
            {
                for (j = 0; j < layouts[i]._windowsKlids.Length; j++)
                {
                    if (string.Equals(layouts[i]._windowsKlids[j], klid, StringComparison.OrdinalIgnoreCase))
                        return layouts[i];
                }
            }
            return null;
        }

        public static GHKeyboardLayout ForLanguage(string languageTag)
        {
            return GetBuiltIn(LayoutIdForLanguage(languageTag)) ?? EnglishUs;
        }

        /* The platform's live layout when the reader gives one, else the built-in table for the reader's language,
           else for the fallback language (the UI culture when null) */
        public static GHKeyboardLayout DetectCurrent(string fallbackLanguage = null)
        {
            IGHKeyboardLayoutReader reader = Reader;
            string language = null;
            if (reader != null)
            {
                GHKeyboardLayout layout = reader.ReadCurrentLayout();
                if (layout != null)
                    return layout;
                language = reader.CurrentLanguage;
            }
            if (string.IsNullOrEmpty(language))
                language = fallbackLanguage ?? CultureInfo.CurrentUICulture.Name;
            return ForLanguage(language);
        }

        /* The built-in layout id for a language or locale tag such as "fi-FI", "de", "fr_BE.UTF-8" or "pt-BR";
           English (US) when the language has no table */
        public static string LayoutIdForLanguage(string languageTag)
        {
            if (string.IsNullOrEmpty(languageTag))
                return EnglishUsId;
            string tag = languageTag.Trim().Replace('_', '-').ToLowerInvariant();
            int cut = tag.IndexOfAny(new char[] { '.', '@' });
            if (cut >= 0)
                tag = tag.Substring(0, cut);
            string[] parts = tag.Split('-');
            string language = parts[0];
            string region = "";
            int i;
            for (i = 1; i < parts.Length; i++)
            {
                /* A region is two letters or three digits; a four-letter part is a script */
                if (parts[i].Length == 2 || (parts[i].Length == 3 && char.IsDigit(parts[i][0])))
                {
                    region = parts[i];
                    break;
                }
            }

            switch (language)
            {
            case "en":
                return region == "gb" || region == "ie" ? "gb" : EnglishUsId;
            case "fi":
            case "sv":
                return "fi";
            case "nb":
            case "nn":
            case "no":
                return "no";
            case "da":
                return "dk";
            case "de":
                return region == "ch" || region == "li" ? "ch" : "de";
            case "gsw":
                return "ch";
            case "fr":
                if (region == "be")
                    return "be";
                if (region == "ch")
                    return "ch";
                if (region == "ca")
                    return EnglishUsId;
                return "fr";
            case "nl":
                return region == "be" ? "be" : EnglishUsId;
            case "es":
            case "ca":
            case "eu":
            case "gl":
                return "es";
            case "it":
                return "it";
            case "pt":
                return region == "br" ? "br" : "pt";
            case "pl":
                return "pl";
            case "cs":
                return "cz";
            case "tr":
                return "tr";
            case "ja":
                return "jp";
            case "ko":
                return "kr";
            case "ru":
                return "ru";
            case "uk":
                return "ua";
            case "bg":
                return "bg";
            case "el":
                return "gr";
            case "he":
            case "iw":
                return "il";
            case "ar":
                return "ara";
            case "th":
                return "th";
            default:
                return EnglishUsId;
            }
        }

        /* Spacing accents of the X dead keysyms dead_grave (0xFE50) to dead_ogonek (0xFE5C) */
        private static readonly string[] XDeadKeysymAccents = new string[]
        {
            "`", "´", "^", "~", "¯", "˘", "˙", "¨", "˚", "˝", "ˇ", "¸", "˛",
        };

        /* The text an X keysym types, null when none or when it is not known without libxkbcommon. A dead keysym gives
           its spacing accent. */
        public static string TextOfXKeysym(long keysym, out bool isDead)
        {
            isDead = false;
            string text = null;
            if (keysym >= 0xFE50 && keysym <= 0xFE93)
            {
                if (keysym - 0xFE50 < XDeadKeysymAccents.Length)
                {
                    isDead = true;
                    return XDeadKeysymAccents[keysym - 0xFE50];
                }
                return null;
            }
            if ((keysym >= 0x20 && keysym <= 0x7E) || (keysym >= 0xA0 && keysym <= 0xFF))
                text = ((char)keysym).ToString();
            else if (keysym >= 0x01000100 && keysym <= 0x0110FFFF)
            {
                long codePoint = keysym - 0x01000000;
                if (codePoint >= 0xD800 && codePoint <= 0xDFFF)
                    return null;
                text = char.ConvertFromUtf32((int)codePoint);
            }
            else if (keysym == 0x20AC)
                text = "€";
            if (text == null || text.Length == 0 || char.IsControl(text[0]))
                return null;
            return text;
        }

        /* The first built-in layout whose Base and Shift levels equal the layout's on every character key, the keys
           that depend on the keyboard model excepted; null when none does */
        public static GHKeyboardLayout FindMatchingBuiltIn(GHKeyboardLayout live)
        {
            if (live == null)
                return null;
            IReadOnlyList<GHKeyboardLayout> layouts = BuiltInLayouts;
            int i;
            for (i = 0; i < layouts.Count; i++)
            {
                if (HaveSameBaseAndShift(live, layouts[i]))
                    return layouts[i];
            }
            return null;
        }

        private static bool HaveSameBaseAndShift(GHKeyboardLayout a, GHKeyboardLayout b)
        {
            GHKeyboardDeadKeys deadMask = GHKeyboardDeadKeys.Base | GHKeyboardDeadKeys.Shift;
            int i;
            for (i = 0; i < CharacterKeys.Count; i++)
            {
                GHPhysicalKey key = CharacterKeys[i];
                if (key == GHPhysicalKey.IntlBackslash || key == GHPhysicalKey.IntlYen || key == GHPhysicalKey.IntlRo)
                    continue;
                if (a.GetText(key, GHKeyboardLevel.Base) != b.GetText(key, GHKeyboardLevel.Base)
                    || a.GetText(key, GHKeyboardLevel.Shift) != b.GetText(key, GHKeyboardLevel.Shift)
                    || (a.GetDeadKeys(key) & deadMask) != (b.GetDeadKeys(key) & deadMask))
                    return false;
            }
            return true;
        }
    }

    /* Characters learned from real key presses for one layout, which replace the table's. Stored as compact JSON:
       {"KeyQ":["a","A",null,null]} with the four levels in GHKeyboardLevel order. */
    public sealed class GHKeyboardLayoutOverrides
    {
        private readonly SortedDictionary<GHPhysicalKey, string[]> _entries = new SortedDictionary<GHPhysicalKey, string[]>();

        public string LayoutId { get; private set; }

        public GHKeyboardLayoutOverrides(string layoutId)
        {
            LayoutId = layoutId ?? "";
        }

        public int Count { get { return _entries.Count; } }

        public IEnumerable<KeyValuePair<GHPhysicalKey, string[]>> Entries { get { return _entries; } }

        /* Null when nothing is learned for the key and level */
        public string Get(GHPhysicalKey key, GHKeyboardLevel level)
        {
            string[] texts;
            return _entries.TryGetValue(key, out texts) ? texts[(int)level] : null;
        }

        /* A null or empty text forgets the level; returns whether anything changed */
        public bool Set(GHPhysicalKey key, GHKeyboardLevel level, string text)
        {
            if (key == GHPhysicalKey.None)
                return false;
            if (string.IsNullOrEmpty(text))
                text = null;
            string[] texts;
            if (!_entries.TryGetValue(key, out texts))
            {
                if (text == null)
                    return false;
                texts = new string[GHKeyboardLayout.LevelCount];
                _entries[key] = texts;
            }
            if (texts[(int)level] == text)
                return false;
            texts[(int)level] = text;
            if (texts[0] == null && texts[1] == null && texts[2] == null && texts[3] == null)
                _entries.Remove(key);
            return true;
        }

        public void Clear()
        {
            _entries.Clear();
        }

        public string Serialize()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<GHPhysicalKey, string[]> kvp in _entries)
            {
                if (!first)
                    sb.Append(',');
                first = false;
                AppendJsonString(sb, kvp.Key.ToString());
                sb.Append(":[");
                int level;
                for (level = 0; level < GHKeyboardLayout.LevelCount; level++)
                {
                    if (level > 0)
                        sb.Append(',');
                    if (kvp.Value[level] == null)
                        sb.Append("null");
                    else
                        AppendJsonString(sb, kvp.Value[level]);
                }
                sb.Append(']');
            }
            sb.Append('}');
            return sb.ToString();
        }

        /* Empty overrides when the text is null, empty or malformed; unknown key names are skipped */
        public static GHKeyboardLayoutOverrides Deserialize(string layoutId, string json)
        {
            GHKeyboardLayoutOverrides result = new GHKeyboardLayoutOverrides(layoutId);
            if (string.IsNullOrEmpty(json))
                return result;
            JsonReader reader = new JsonReader(json);
            if (!reader.ReadObject(result))
                result.Clear();
            return result;
        }

        private static void AppendJsonString(StringBuilder sb, string text)
        {
            sb.Append('"');
            int i;
            for (i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\')
                {
                    sb.Append('\\');
                    sb.Append(c);
                }
                else if (c < 0x20 || c == 0x7F || (c >= 0xD800 && c <= 0xDFFF))
                {
                    sb.Append("\\u");
                    sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(c);
                }
            }
            sb.Append('"');
        }

        private static bool TryParseKey(string name, out GHPhysicalKey key)
        {
            key = GHPhysicalKey.None;
            if (string.IsNullOrEmpty(name) || !char.IsLetter(name[0]))
                return false;
            return Enum.TryParse(name, false, out key) && Enum.IsDefined(typeof(GHPhysicalKey), key) && key != GHPhysicalKey.None;
        }

        /* Reads exactly the stored shape: an object of arrays of up to four strings or nulls */
        private sealed class JsonReader
        {
            private readonly string _text;
            private int _pos;

            public JsonReader(string text)
            {
                _text = text;
            }

            public bool ReadObject(GHKeyboardLayoutOverrides result)
            {
                SkipWhitespace();
                if (!Consume('{'))
                    return false;
                SkipWhitespace();
                if (Consume('}'))
                    return AtEnd();
                while (true)
                {
                    string name;
                    SkipWhitespace();
                    if (!ReadString(out name))
                        return false;
                    SkipWhitespace();
                    if (!Consume(':'))
                        return false;
                    string[] texts;
                    if (!ReadArray(out texts))
                        return false;
                    GHPhysicalKey key;
                    if (TryParseKey(name, out key))
                    {
                        int level;
                        for (level = 0; level < texts.Length; level++)
                            result.Set(key, (GHKeyboardLevel)level, texts[level]);
                    }
                    SkipWhitespace();
                    if (Consume(','))
                        continue;
                    if (Consume('}'))
                        return AtEnd();
                    return false;
                }
            }

            private bool ReadArray(out string[] texts)
            {
                texts = new string[GHKeyboardLayout.LevelCount];
                SkipWhitespace();
                if (!Consume('['))
                    return false;
                SkipWhitespace();
                if (Consume(']'))
                    return true;
                int count = 0;
                while (true)
                {
                    SkipWhitespace();
                    string value = null;
                    if (_pos + 4 <= _text.Length && string.CompareOrdinal(_text, _pos, "null", 0, 4) == 0)
                        _pos += 4;
                    else if (!ReadString(out value))
                        return false;
                    if (count < texts.Length)
                        texts[count] = value;
                    count++;
                    SkipWhitespace();
                    if (Consume(','))
                        continue;
                    return Consume(']');
                }
            }

            private bool ReadString(out string value)
            {
                value = null;
                if (!Consume('"'))
                    return false;
                StringBuilder sb = new StringBuilder();
                while (_pos < _text.Length)
                {
                    char c = _text[_pos++];
                    if (c == '"')
                    {
                        value = sb.ToString();
                        return true;
                    }
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (_pos >= _text.Length)
                        return false;
                    char e = _text[_pos++];
                    switch (e)
                    {
                    case '"':
                    case '\\':
                    case '/':
                        sb.Append(e);
                        break;
                    case 'b':
                        sb.Append('\b');
                        break;
                    case 'f':
                        sb.Append('\f');
                        break;
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'u':
                        int code;
                        if (_pos + 4 > _text.Length
                            || !int.TryParse(_text.Substring(_pos, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                            return false;
                        sb.Append((char)code);
                        _pos += 4;
                        break;
                    default:
                        return false;
                    }
                }
                return false;
            }

            private void SkipWhitespace()
            {
                while (_pos < _text.Length && (_text[_pos] == ' ' || _text[_pos] == '\t' || _text[_pos] == '\r' || _text[_pos] == '\n'))
                    _pos++;
            }

            private bool Consume(char c)
            {
                if (_pos < _text.Length && _text[_pos] == c)
                {
                    _pos++;
                    return true;
                }
                return false;
            }

            private bool AtEnd()
            {
                SkipWhitespace();
                return _pos == _text.Length;
            }
        }
    }
}
