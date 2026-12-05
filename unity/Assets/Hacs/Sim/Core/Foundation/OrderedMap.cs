using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// A JS Map, or with <c>jsObjectKeys</c> a JS plain Object (string keys). Enumerates in insertion order; setting an
    /// existing key keeps its place; removing a key and adding it again puts it last. Enumeration is live as a JS Map's is:
    /// a value set during the loop is seen when its turn comes, a key added during the loop is visited, a removed key not yet
    /// visited is skipped, Clear ends it (until something is added). As an Object it is a for-in: the integer-like keys ("0", "7",
    /// ... up to 4294967294, canonical form) first in ascending numeric order, then the rest in insertion order, the keys taken
    /// when the loop starts (a key added during it is not visited), a key removed since is skipped, values read live. A missing key is a KeyNotFoundException,
    /// not undefined: use TryGetValue.
    /// </summary>
    public sealed class OrderedMap<K, V> : IEnumerable<KeyValuePair<K, V>>
    {
        private readonly Dictionary<K, int> _at = new Dictionary<K, int>();
        private readonly List<KeyValuePair<K, V>> _entries = new List<KeyValuePair<K, V>>();
        private readonly List<bool> _live = new List<bool>();
        private readonly bool _objectKeys;
        private int _indexKeys;
        private int _enumerating;
        private int _epoch;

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
                if (_entries.Count > 16 && _entries.Count > 2 * _at.Count && (_enumerating == 0 || _entries.Count > 4 * _at.Count + 1024)) Compact();
                _at[key] = _entries.Count;
                _entries.Add(new KeyValuePair<K, V>(key, value));
                _live.Add(true);
                if (_objectKeys && IndexKey(key) >= 0) _indexKeys++;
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
            return true;
        }

        public void Clear()
        {
            _at.Clear();
            _indexKeys = 0;
            if (_enumerating == 0)
            {
                _entries.Clear();
                _live.Clear();
                return;
            }
            for (int i = 0; i < _entries.Count; i++) { _live[i] = false; _entries[i] = default; }
        }

        public IEnumerator<KeyValuePair<K, V>> GetEnumerator()
        {
            _enumerating++;
            int epoch = _epoch;
            try
            {
                if (_objectKeys)
                {
                    foreach (K key in ObjectKeys())
                        if (_at.TryGetValue(key, out int at)) yield return _entries[at];
                    yield break;
                }
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (epoch != _epoch) throw new InvalidOperationException("OrderedMap was compacted under this enumerator (more than 1024 dead entries built up while it was open)");
                    if (_live[i]) yield return _entries[i];
                }
            }
            finally { _enumerating--; }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        // Object.keys: the array indices ascending, then the others in insertion order, as at this moment.
        private List<K> ObjectKeys()
        {
            var indexed = new List<K>();
            var rest = new List<K>();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!_live[i]) continue;
                K key = _entries[i].Key;
                if (IndexKey(key) >= 0) indexed.Add(key); else rest.Add(key);
            }
            Js.StableSort(indexed, (a, b) => IndexKey(a).CompareTo(IndexKey(b)));
            indexed.AddRange(rest);
            return indexed;
        }

        /// <summary>The key as an array index (canonical decimal, 0..4294967294), or -1.</summary>
        private static long IndexKey(K key)
        {
            string s = (string)(object)key;
            if (s.Length == 0 || s.Length > 10 || (s.Length > 1 && s[0] == '0')) return -1;
            foreach (char c in s) if (c < '0' || c > '9') return -1;
            long n = long.Parse(s, CultureInfo.InvariantCulture);
            return n <= 4294967294L ? n : -1;
        }

        // Drops the dead entries. An enumerator open across this would index the wrong entry, so it throws on its next step; an
        // enumerator that is never disposed cannot stop compaction for ever (it would, unbounded, hold every dead entry).
        private void Compact()
        {
            _epoch++;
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
