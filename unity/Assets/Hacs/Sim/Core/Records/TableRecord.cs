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

        /// <summary>Whether <paramref name="key"/> is a key of this class (a field binds it); a TableMap takes any key.</summary>
        protected abstract bool IsKey(string key);

        /// <summary>
        /// JS <c>o.key = value</c> on an object made in code (a mutable record: the caller sets the field): the key joins Object.keys, last if
        /// it is new, and no longer holds undefined; <paramref name="undefinedValue"/> true for <c>o.key = undefined</c>.
        /// </summary>
        public void SetKey(string key, bool undefinedValue = false)
        {
            if (!IsKey(key)) throw new ArgumentException(GetType().Name + " has no key " + key);
            if (!Has(key))
            {
                var keys = new string[_keys.Length + 1];
                Array.Copy(_keys, keys, _keys.Length);
                keys[_keys.Length] = key;
                _keys = keys;
            }
            MarkUndefined(key, undefinedValue);
        }

        private void MarkUndefined(string key, bool undefinedValue)
        {
            bool now = _undefined != null && Array.IndexOf(_undefined, key) >= 0;
            if (now == undefinedValue) return;
            var list = new List<string>(_undefined ?? Array.Empty<string>());
            if (undefinedValue) list.Add(key);
            else list.Remove(key);
            _undefined = list.Count > 0 ? list.ToArray() : null;
        }

        /// <summary>
        /// The keys of `{ ...a, k1: v1, ... }` (the generated JsWith and JsLiteral): a's in its order, then each changed key a lacks, in the
        /// order given; a changed key holds undefined where its value is JsValue.Undefined, an unchanged one where it did in a.
        /// </summary>
        protected void SetWithKeys(TableRecord a, (string Key, object Value)[] changes)
        {
            _keys = (string[])a._keys.Clone();
            _undefined = a._undefined != null ? (string[])a._undefined.Clone() : null;
            for (int i = 0; i < changes.Length; i++)
                SetKey(changes[i].Key, changes[i].Value is Engine.JsValue v && v.Kind == Engine.JsKind.Undefined);
        }

        /// <summary>What the generated reader sets besides the fields (gen-tables-lib `afterRead`), for a record the snapshot codec made from a row.</summary>
        protected internal virtual void AfterRow() { }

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
