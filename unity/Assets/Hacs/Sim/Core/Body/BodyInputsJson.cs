// JSON.stringify of a man's inputs (B-CEN), as savedsetups.js:115 setupCode and custombattle.js:548 writeCustomBattle write a man made in code:
// an object's own keys in their order (Object.keys), a key holding undefined left out and a key holding null written `null` (TableRecord's
// IsUndefined keeps the two apart, as cast.js:361's `banner` needs: undefined for a side with no banner key, null for `banner: null`); a
// JsValue holding undefined is a key holding undefined; an array's undefined or null item is `null`; numbers as JS prints them (NaN and the
// infinities `null`, -0 `0`) and strings escaped as JSON.stringify escapes them (Foundation's JsJson). The inputs' values are records (the
// look, the outfit and the rest, and `makes`/`paint`, TableMaps), arrays (`accessories`), strings, numbers and booleans, and a JsValue key's
// plain object or array (look.faceShape, inputs.pistol as JSON.parse reads a saved man: BodyInputsClone copies them); any other kind is not a
// value of the inputs and is refused, never written as something else.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    public static class BodyInputsJson
    {
        /// <summary>`JSON.stringify(inputs)`: the text (`null` for null).</summary>
        public static string Of(BodyInputs inputs)
        {
            var json = new JsJson();
            Write(json, inputs);
            return json.Text;
        }

        /// <summary>One value, written where the writer stands (after a key, or as an array's item).</summary>
        public static void Write(JsJson json, object value)
        {
            switch (value)
            {
                case null: json.Null(); return;
                case JsValue v:
                    if (v.Kind == JsKind.Object) Write(json, v.Object);
                    else if (v.Kind == JsKind.Undefined || v.Kind == JsKind.Null) json.Null();
                    else Write(json, TableRead.Unwrap(v));
                    return;
                case string s: json.String(s); return;
                case double d: json.Number(d); return;
                case bool b: json.Bool(b); return;
                case TableRecord record:
                {
                    json.Open();
                    IReadOnlyList<string> keys = record.Keys;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (Left(record, keys[i])) continue;
                        json.Key(keys[i]);
                        Write(json, record.Get(keys[i]));
                    }
                    json.Close();
                    return;
                }
                case Array array:
                {
                    json.OpenArray();
                    for (int i = 0; i < array.Length; i++) Write(json, array.GetValue(i));
                    json.CloseArray();
                    return;
                }
                case OrderedMap<string, JsValue> map:
                {
                    json.Open();
                    var keys = new List<string>();
                    map.KeysInto(keys);
                    foreach (string key in keys) // js-for-of (JSON.stringify's walk: read only)
                    {
                        JsValue item = map[key];
                        if (item.Kind == JsKind.Undefined || item.Kind == JsKind.Function) continue;
                        json.Key(key);
                        Write(json, item);
                    }
                    json.Close();
                    return;
                }
                case List<JsValue> list:
                {
                    json.OpenArray();
                    foreach (JsValue item in list) Write(json, item); // js-for-of (JSON.stringify's walk: read only)
                    json.CloseArray();
                    return;
                }
                default: throw new NotPortedException("savedsetups.js:115 JSON.stringify of a man's inputs: a " + value.GetType().Name + ", which no key of the inputs holds");
            }
        }

        /// <summary>A key JSON.stringify leaves out: one holding undefined (TableRecord's mark, or a JsValue holding undefined, or a function).</summary>
        private static bool Left(TableRecord record, string key)
        {
            if (record.IsUndefined(key)) return true;
            return record.Get(key) is JsValue v && (v.Kind == JsKind.Undefined || v.Kind == JsKind.Function);
        }
    }
}
