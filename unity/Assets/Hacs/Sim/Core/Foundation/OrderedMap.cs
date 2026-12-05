using System;
using System.Collections;
using System.Collections.Generic;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// A JS Map (and an Object's keys): enumerates in insertion order; setting an existing key keeps its place; removing a key
    /// and adding it again puts it last. Changing the map while enumerating it throws (JS would carry on; the port must not
    /// rely on that, so it is refused rather than guessed). A missing key is a KeyNotFoundException, not undefined: use TryGetValue.
    /// </summary>
    public sealed class OrderedMap<K, V> : IEnumerable<KeyValuePair<K, V>>
    {
        private readonly Dictionary<K, int> _at = new Dictionary<K, int>();
        private readonly List<KeyValuePair<K, V>> _entries = new List<KeyValuePair<K, V>>();
        private readonly List<bool> _live = new List<bool>();
        private int _version;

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
            _version++;
            return true;
        }

        public void Clear()
        {
            _at.Clear();
            _entries.Clear();
            _live.Clear();
            _version++;
        }

        public IEnumerator<KeyValuePair<K, V>> GetEnumerator()
        {
            int version = _version;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (version != _version) throw new InvalidOperationException("OrderedMap changed while enumerating");
                if (_live[i]) yield return _entries[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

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
