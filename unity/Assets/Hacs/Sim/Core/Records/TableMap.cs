// An object of the body cycle's tables used as a dictionary (read by a key held in a variable, or listed whole): WEAPONS, OUTFITS, FOOT_COVERS,
// a kit's protection.regions ... Read-only: Count, a lookup, and the entries by index in the source's key order (a loop over it is an index loop,
// as RULES.md asks). A missing key reads as default (null for a record or a string), as JS's `undefined`; ContainsKey tells it from a stored null.
using System;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public sealed class TableMap<V> : TableRecord
    {
        private readonly OrderedMap<string, int> _at = new OrderedMap<string, int>(true);
        private readonly V[] _values;

        /// <summary>Reads an object node whose every value is read by <paramref name="read"/> (null values stay null); null for a null node.</summary>
        public static TableMap<V> Read(DataNode n, TableLinks links, Func<DataNode, TableLinks, V> read)
        {
            if (n.IsNull) return null;
            if (links.TryShared(n, out TableMap<V> shared)) return shared;
            return links.Made(n, new TableMap<V>(n, links, read));
        }

        private TableMap(DataNode n, TableLinks links, Func<DataNode, TableLinks, V> read)
        {
            _values = new V[n.Count];
            var keys = new string[n.Count];
            int i = 0;
            foreach (var m in n.Members) // js-for-of
            {
                keys[i] = m.Key;
                _at[m.Key] = i;
                _values[i] = m.Value.IsNull ? default : read(m.Value, links);
                i++;
            }
            SetKeys(links.KeysOf(n, keys, out string[] undefinedKeys), undefinedKeys);
            if (undefinedKeys != null) throw new FormatException(n.Path + ": a dictionary holding undefined is not supported");
        }

        /// <summary>
        /// For the snapshot codec (D13): a table dictionary made from an object row, its keys in the row's order and each value as the codec
        /// read it. A key holding undefined is refused, as in a table's (TableMap reads none).
        /// </summary>
        internal TableMap(string[] keys, V[] values, string[] undefinedKeys)
        {
            if (keys.Length != values.Length) throw new ArgumentException("a TableMap row: " + keys.Length + " keys, " + values.Length + " values");
            if (undefinedKeys != null && undefinedKeys.Length > 0) throw new FormatException("a TableMap row holding undefined at " + undefinedKeys[0] + " (a table dictionary holds none)");
            _values = values;
            for (int i = 0; i < keys.Length; i++) _at[keys[i]] = i;
            SetKeys(keys, null);
        }

        protected override bool IsKey(string key) => true;

        public int Count => _values.Length;

        /// <summary>`map[key]`: default when absent.</summary>
        public V this[string key] => _at.TryGetValue(key, out int i) ? _values[i] : default;

        public bool ContainsKey(string key) => _at.ContainsKey(key);

        public bool TryGetValue(string key, out V value)
        {
            if (_at.TryGetValue(key, out int i)) { value = _values[i]; return true; }
            value = default;
            return false;
        }

        /// <summary>The key of the i-th entry, in the source's order.</summary>
        public string KeyAt(int index) => Keys[index];

        /// <summary>The value of the i-th entry, in the source's order (Object.values).</summary>
        public V ValueAt(int index) => _values[index];

        protected override object Field(string key) => this[key];
    }
}
