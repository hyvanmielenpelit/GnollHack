using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GnollHackX
{
    /* Most recently used text values, newest first: at most Capacity, no two equal ignoring case, none empty and none
       with a control character. Not thread-safe; the app uses it on the UI thread only. */
    public sealed class GHTextHistory
    {
        private const char Separator = '\n';

        private readonly List<string> _items = new List<string>();
        private readonly ReadOnlyCollection<string> _readOnlyItems;
        private readonly int _capacity;

        public GHTextHistory(int capacity)
        {
            _capacity = Math.Max(1, capacity);
            _readOnlyItems = _items.AsReadOnly();
        }

        public int Capacity { get { return _capacity; } }
        public int Count { get { return _items.Count; } }

        /* Newest first */
        public IReadOnlyList<string> Items { get { return _readOnlyItems; } }

        /* Trims the value. An empty value, or one with a control character, changes nothing. Otherwise an entry equal
           ignoring case is replaced, the value goes first, and the oldest entries past Capacity are dropped. True if
           the list changed. */
        public bool Add(string value)
        {
            if (value == null)
                return false;
            string text = value.Trim();
            if (text.Length == 0 || HasControlCharacter(text))
                return false;
            if (_items.Count > 0 && string.Equals(_items[0], text, StringComparison.Ordinal))
                return false;
            int index = IndexOf(text);
            if (index >= 0)
                _items.RemoveAt(index);
            _items.Insert(0, text);
            while (_items.Count > _capacity)
                _items.RemoveAt(_items.Count - 1);
            return true;
        }

        /* Ignoring case; true if found */
        public bool Remove(string value)
        {
            if (value == null)
                return false;
            int index = IndexOf(value.Trim());
            if (index < 0)
                return false;
            _items.RemoveAt(index);
            return true;
        }

        public void Clear()
        {
            _items.Clear();
        }

        /* Ignoring case; -1 if not found */
        public int IndexOf(string value)
        {
            if (value == null)
                return -1;
            int i;
            for (i = 0; i < _items.Count; i++)
            {
                if (string.Equals(_items[i], value, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        /* One entry per line, newest first */
        public string Serialize()
        {
            return string.Join(Separator.ToString(), _items);
        }

        /* Lines are added oldest first, so Add's rules hold for whatever was stored; null or empty gives an empty
           history */
        public static GHTextHistory Parse(string serialized, int capacity)
        {
            GHTextHistory history = new GHTextHistory(capacity);
            if (string.IsNullOrEmpty(serialized))
                return history;
            string[] lines = serialized.Split(Separator);
            int i;
            for (i = lines.Length - 1; i >= 0; i--)
                history.Add(lines[i].TrimEnd('\r'));
            return history;
        }

        private static bool HasControlCharacter(string text)
        {
            int i;
            for (i = 0; i < text.Length; i++)
            {
                if (char.IsControl(text[i]))
                    return true;
            }
            return false;
        }
    }
}
