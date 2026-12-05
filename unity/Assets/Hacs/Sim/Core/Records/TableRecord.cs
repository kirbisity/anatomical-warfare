// The common face of a record of the body cycle's tables (weapons.js, outfits.js, loadout.js, pose.js, body.js; slice C6a). The generated
// classes (*.g.cs, by unity/Tools~/gen-<module>.mjs) hold each key in a typed field named after it; this base keeps what a field cannot say:
// which keys the object has, in the order Object.keys gives them (a key holding `undefined` included), so that `'k' in o`, `Object.keys`,
// a spread and a snapshot see the object as the source's. A record is immutable: its fields are readonly, its arrays are the table's own
// (do not write into them). Compared by reference, as the source's objects are (no Equals override, no `record`: ENGINE-DESIGN 3.1).
using System;
using System.Collections.Generic;

namespace Hacs.Sim
{
    public abstract class TableRecord
    {
        private string[] _keys = Array.Empty<string>();
        private string[] _undefined;

        /// <summary>Object.keys of the object: the source's key order, a key that holds `undefined` included.</summary>
        public IReadOnlyList<string> Keys => _keys;

        /// <summary>`key in o` (an own key: the tables' objects have no prototype keys of their own).</summary>
        public bool Has(string key) => Array.IndexOf(_keys, key) >= 0;

        /// <summary>`o[key] === undefined`: the key is absent, or present and holding `undefined` (as TURRET_RIFLE.automatic does).</summary>
        public bool IsUndefined(string key) => !Has(key) || (_undefined != null && Array.IndexOf(_undefined, key) >= 0);

        /// <summary>
        /// `o[key]` as an object: a number boxed, a string, a bool, a record, an array, a TableMap, a JsValue[] (a JsValue field unwrapped); null for null, undefined or absent
        /// (Has and IsUndefined tell those apart). For the source's reads by a runtime key and the tests' walk; the typed fields are the normal way in.
        /// </summary>
        public object Get(string key) => Has(key) ? Field(key) : null;

        /// <summary>The value of a key this object has (the generated switch).</summary>
        protected abstract object Field(string key);

        /// <summary>Sets the key list once, from the generated constructor (Object.keys order; <paramref name="undefinedKeys"/> null when none holds undefined).</summary>
        protected void SetKeys(string[] keys, string[] undefinedKeys)
        {
            _keys = keys;
            _undefined = undefinedKeys != null && undefinedKeys.Length > 0 ? undefinedKeys : null;
        }

        /// <summary>
        /// For the snapshot codec, which makes a record from a row: its Object.keys and those holding undefined (each field's key is its [Js("key")]).
        /// </summary>
        internal void SetKeysFromRow(string[] keys, string[] undefinedKeys) => SetKeys(keys, undefinedKeys);

        /// <summary>
        /// The keys of `{ ...a, ...b }`: a's in its order, then b's that a lacks, in b's; a key holds undefined where the object that gave it its
        /// value (b if b has it, else a) holds undefined there.
        /// </summary>
        protected void SetSpreadKeys(TableRecord a, TableRecord b)
        {
            var keys = new List<string>(a._keys.Length + b._keys.Length);
            List<string> undefinedKeys = null;
            for (int i = 0; i < a._keys.Length; i++) keys.Add(a._keys[i]);
            for (int i = 0; i < b._keys.Length; i++) if (Array.IndexOf(a._keys, b._keys[i]) < 0) keys.Add(b._keys[i]);
            for (int i = 0; i < keys.Count; i++)
            {
                TableRecord from = b.Has(keys[i]) ? b : a;
                if (from._undefined != null && Array.IndexOf(from._undefined, keys[i]) >= 0) (undefinedKeys ??= new List<string>()).Add(keys[i]);
            }
            SetKeys(keys.ToArray(), undefinedKeys?.ToArray());
        }
    }
}
