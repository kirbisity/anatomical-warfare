using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// A JS Map, or with <c>jsObjectKeys</c> a JS plain Object (string keys): enumerates in insertion order; setting an
    /// existing key keeps its place; removing a key and adding it again puts it last. As an Object it lists the integer-like keys
    /// ("0", "7", ... up to 4294967294, canonical form) first in ascending numeric order, then the rest in insertion order
    /// (Object.keys). Changing the map while enumerating it throws (JS would carry on; the port must not rely on that, so it is
    /// refused rather than guessed). A missing key is a KeyNotFoundException, not undefined: use TryGetValue.
    /// </summary>
    public sealed class OrderedMap<K, V> : IEnumerable<KeyValuePair<K, V>>
    {
        private readonly Dictionary<K, int> _at = new Dictionary<K, int>();
        private readonly List<KeyValuePair<K, V>> _entries = new List<KeyValuePair<K, V>>();
        private readonly List<bool> _live = new List<bool>();
        private readonly bool _objectKeys;
        private int _indexKeys;
        private int _version;

        public OrderedMap(bool jsObjectKeys = false)
        {
            if (jsObjectKeys && typeof(K) != typeof(string)) throw new ArgumentException("jsObjectKeys needs string keys");
            _objectKeys = jsObjectKeys;
        }

        public int Count => _at.Count;

        public V this[K key]
        {
            get => _entries[_at[key]].Value;
            set
            {
                if (_at.TryGetValue(key, out int i)) { _entries[i] = new KeyValuePair<K, V>(key, value); return; }
                if (_entries.Count > 16 && _entries.Count > 2 * _at.Count) Compact();
                _at[key] = _entries.Count;
                _entries.Add(new KeyValuePair<K, V>(key, value));
                _live.Add(true);
                if (_objectKeys && IndexKey(key) >= 0) _indexKeys++;
                _version++;
            }
        }

        public bool ContainsKey(K key) => _at.ContainsKey(key);

        public bool TryGetValue(K key, out V value)
        {
            if (_at.TryGetValue(key, out int i)) { value = _entries[i].Value; return true; }
            value = default;
            return false;
        }

        public bool Remove(K key)
        {
            if (!_at.TryGetValue(key, out int i)) return false;
            _at.Remove(key);
            _live[i] = false;
            _entries[i] = default;
            if (_objectKeys && IndexKey(key) >= 0) _indexKeys--;
            _version++;
            return true;
        }

        public void Clear()
        {
            _at.Clear();
            _entries.Clear();
            _live.Clear();
            _indexKeys = 0;
            _version++;
        }

        public IEnumerator<KeyValuePair<K, V>> GetEnumerator()
        {
            int version = _version;
            var order = new List<KeyValuePair<K, V>>(_at.Count);
            for (int i = 0; i < _entries.Count; i++) if (_live[i]) order.Add(_entries[i]);
            if (_indexKeys > 0)
            {
                var indexed = order.FindAll(e => IndexKey(e.Key) >= 0);
                Js.StableSort(indexed, (a, b) => IndexKey(a.Key).CompareTo(IndexKey(b.Key)));
                indexed.AddRange(order.FindAll(e => IndexKey(e.Key) < 0));
                order = indexed;
            }
            foreach (var entry in order)
            {
                if (version != _version) throw new InvalidOperationException("OrderedMap changed while enumerating");
                yield return entry;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>The key as an array index (canonical decimal, 0..4294967294), or -1.</summary>
        private static long IndexKey(K key)
        {
            string s = (string)(object)key;
            if (s.Length == 0 || s.Length > 10 || (s.Length > 1 && s[0] == '0')) return -1;
            foreach (char c in s) if (c < '0' || c > '9') return -1;
            long n = long.Parse(s, CultureInfo.InvariantCulture);
            return n <= 4294967294L ? n : -1;
        }

        private void Compact()
        {
            int to = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!_live[i]) continue;
                _entries[to] = _entries[i];
                _at[_entries[to].Key] = to;
                to++;
            }
            _entries.RemoveRange(to, _entries.Count - to);
            _live.Clear();
            for (int i = 0; i < to; i++) _live.Add(true);
        }
    }
}
