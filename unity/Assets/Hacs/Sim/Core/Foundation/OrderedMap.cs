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
    /// not undefined: use TryGetValue. A JS Map takes null as a key like any other (its place in insertion order, has, delete, the loop); an Object's
    /// keys are strings, so as an Object a null key is an ArgumentNullException.
    /// </summary>
    public sealed class OrderedMap<K, V> : IEnumerable<KeyValuePair<K, V>>
    {
        // Whether a key can be null at all. A number asked "== null" in generic code is put in a box first, and only an optimising compiler takes the box away again: some 7,000 a step of a
        // battle of 150 men, 170 KB, in a debug build (and wherever else it is not folded).
        private static readonly bool Nullable = default(K) == null;

        private readonly Dictionary<K, int> _at;
        // The null key's slot in _entries, or -1 (a Dictionary refuses a null key; a JS Map holds one).
        private int _nullAt = -1;
        private readonly List<KeyValuePair<K, V>> _entries = new List<KeyValuePair<K, V>>();
        private readonly List<bool> _live = new List<bool>();
        private readonly bool _objectKeys;
        private int _indexKeys;
        private int _enumerating;

        public OrderedMap(bool jsObjectKeys = false)
        {
            if (jsObjectKeys && typeof(K) != typeof(string)) throw new ArgumentException("jsObjectKeys needs string keys");
            _objectKeys = jsObjectKeys;
            _at = new Dictionary<K, int>();
        }

        /// <summary>A JS Map whose keys are compared by <paramref name="comparer"/> (ReferenceComparer: by identity, whatever Equals says).</summary>
        public OrderedMap(IEqualityComparer<K> comparer)
        {
            _at = new Dictionary<K, int>(comparer);
        }

        public int Count => _nullAt >= 0 ? _at.Count + 1 : _at.Count;

        /// <summary>True for a JS plain Object used as a dictionary (made with <c>jsObjectKeys</c>), false for a JS Map: the snapshot writes the one as an object row, the other as a Map row.</summary>
        public bool JsObjectKeys => _objectKeys;

        // The key's slot in _entries; the null key's is kept apart from the Dictionary.
        private bool Find(K key, out int slot)
        {
            if (!Nullable || key != null) return _at.TryGetValue(key, out slot);
            if (_objectKeys) throw new ArgumentNullException(nameof(key), "a JS Object's keys are strings: it has no null key");
            slot = _nullAt;
            return slot >= 0;
        }

        private void Place(K key, int slot)
        {
            if (Nullable && key == null) _nullAt = slot;
            else _at[key] = slot;
        }

        public V this[K key]
        {
            get
            {
                if (!Find(key, out int i)) throw new KeyNotFoundException("The given key '" + (Nullable && key == null ? "null" : Convert.ToString(key, CultureInfo.InvariantCulture)) + "' was not present in the map.");
                return _entries[i].Value;
            }
            set
            {
                if (Find(key, out int i)) { _entries[i] = new KeyValuePair<K, V>(key, value); return; }
                if (_entries.Count > 16 && _entries.Count > 2 * Count && _enumerating == 0) Compact();
                Place(key, _entries.Count);
                _entries.Add(new KeyValuePair<K, V>(key, value));
                _live.Add(true);
                if (_objectKeys && IndexKey(key) >= 0) _indexKeys++;
            }
        }

        public bool ContainsKey(K key) => Find(key, out int _);

        public bool TryGetValue(K key, out V value)
        {
            if (Find(key, out int i)) { value = _entries[i].Value; return true; }
            value = default;
            return false;
        }

        public bool Remove(K key)
        {
            if (!Find(key, out int i)) return false;
            if (Nullable && key == null) _nullAt = -1;
            else _at.Remove(key);
            _live[i] = false;
            _entries[i] = default;
            if (_objectKeys && IndexKey(key) >= 0) _indexKeys--;
            return true;
        }

        public void Clear()
        {
            _at.Clear();
            _nullAt = -1;
            _indexKeys = 0;
            if (_enumerating == 0)
            {
                _entries.Clear();
                _live.Clear();
                return;
            }
            for (int i = 0; i < _entries.Count; i++) { _live[i] = false; _entries[i] = default; }
        }

        /// <summary>A foreach walks by this (a struct: nothing is made for a loop over a Map); see the class for what it sees.</summary>
        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<KeyValuePair<K, V>> IEnumerable<KeyValuePair<K, V>>.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<KeyValuePair<K, V>>
        {
            private readonly OrderedMap<K, V> _map;
            private List<K> _keys;   // (an Object's, taken as the loop starts)
            private int _at;
            private byte _state;     // 0 not begun, 1 in the loop, 2 over
            private KeyValuePair<K, V> _current;

            internal Enumerator(OrderedMap<K, V> map)
            {
                _map = map;
                _keys = null;
                _at = -1;
                _state = 0;
                _current = default;
            }

            public KeyValuePair<K, V> Current => _current;

            object IEnumerator.Current => _current;

            public bool MoveNext()
            {
                if (_state == 2) return false;
                if (_state == 0)
                {
                    _state = 1;
                    _map._enumerating++;
                    if (_map._objectKeys) _keys = _map.ObjectKeys();
                }
                if (_keys != null)
                {
                    while (++_at < _keys.Count)
                        if (_map._at.TryGetValue(_keys[_at], out int slot)) { _current = _map._entries[slot]; return true; }
                }
                else
                {
                    while (++_at < _map._entries.Count)
                        if (_map._live[_at]) { _current = _map._entries[_at]; return true; }
                }
                Dispose();
                return false;
            }

            public void Dispose()
            {
                if (_state == 1) _map._enumerating--;
                _state = 2;
            }

            void IEnumerator.Reset() => throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// The slots of a JS Map walked in insertion order without an enumerator (a hot loop's `for (const v of map.values())`):
        /// <c>for (int slot = 0; slot &lt; map.Slots; slot++) if (map.TryAt(slot, out K key, out V value)) ...</c>. A removed key's
        /// slot is a hole (TryAt false). Not live as an enumerator is: an add during the walk may compact the slots, so the walk only
        /// reads, sets existing keys or removes. Not for a jsObjectKeys map (a for-in's order is not the slots').
        /// </summary>
        public int Slots => _entries.Count;

        /// <summary>The key and value in <paramref name="slot"/> (0 to Slots - 1), false for a removed key's hole. See <see cref="Slots"/>.</summary>
        public bool TryAt(int slot, out K key, out V value)
        {
            if (_objectKeys) throw new InvalidOperationException("a jsObjectKeys map walks in for-in order: enumerate it");
            if (_live[slot])
            {
                key = _entries[slot].Key;
                value = _entries[slot].Value;
                return true;
            }
            key = default;
            value = default;
            return false;
        }

        /// <summary>
        /// The value in <paramref name="slot"/>, false for a hole, for a question whose answer does not hang on the order ("is any of them over so much"):
        /// so a jsObjectKeys map may be asked too, its keys not given.
        /// </summary>
        public bool ValueAt(int slot, out V value)
        {
            value = _live[slot] ? _entries[slot].Value : default;
            return _live[slot];
        }

        /// <summary>
        /// The keys an enumeration would visit, taken now (an Object's in Object.keys order), into <paramref name="into"/> (cleared
        /// first): an index loop over them, reading values live, is a for-in with no enumerator. Allocates only the list's growth, unless
        /// an Object has integer-like keys.
        /// </summary>
        public void KeysInto(List<K> into)
        {
            into.Clear();
            if (_objectKeys && _indexKeys > 0)
            {
                into.AddRange(ObjectKeys());
                return;
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_live[i]) into.Add(_entries[i].Key);
            }
        }

        /// <summary>
        /// Object.entries (a Map's <c>[...map]</c>): the pairs an enumeration would visit, keys and values both taken now (an Object's
        /// keys in Object.keys order), into <paramref name="into"/> (cleared first). A loop over them sees no write its body makes to the
        /// map: a value set, a key added or removed is not seen. Allocates only the list's growth, unless an Object has integer-like keys.
        /// </summary>
        public void EntriesInto(List<KeyValuePair<K, V>> into)
        {
            into.Clear();
            if (_objectKeys && _indexKeys > 0)
            {
                foreach (K key in ObjectKeys()) into.Add(_entries[_at[key]]);
                return;
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_live[i]) into.Add(_entries[i]);
            }
        }

        // Object.keys: the array indices ascending, then the others in insertion order, as at this moment.
        private List<K> ObjectKeys()
        {
            if (_indexKeys == 0)
            {
                var keys = new List<K>(Count);
                for (int i = 0; i < _entries.Count; i++) if (_live[i]) keys.Add(_entries[i].Key);
                return keys;
            }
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

        // Drops the dead entries; never while an enumerator is open (it indexes the entries, and JS keeps iterating whatever is deleted or added).
        private void Compact()
        {
            int to = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!_live[i]) continue;
                _entries[to] = _entries[i];
                Place(_entries[to].Key, to);
                to++;
            }
            _entries.RemoveRange(to, _entries.Count - to);
            _live.Clear();
            for (int i = 0; i < to; i++) _live.Add(true);
        }
    }
}
