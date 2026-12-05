// The readers the generated table classes share: arrays (with their identity kept through TableLinks: an array met at two paths is one array),
// and a value of a key or element that holds more than one kind (E0's JsValue: a number, string, boolean, null, or an object or array read as
// its slot's type, with its identity).
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class TableRead
    {
        /// <summary>Object.keys of a table's object, as a new array (as JS's is).</summary>
        public static string[] KeysOf(TableRecord o)
        {
            var keys = new string[o.Keys.Count];
            for (int i = 0; i < keys.Length; i++) keys[i] = o.Keys[i];
            return keys;
        }

        public static T[] Array<T>(DataNode n, TableLinks links, Func<DataNode, TableLinks, T> read)
        {
            if (n.IsNull) return null;
            if (links.TryShared(n, out T[] shared)) return shared;
            var a = new T[n.Count];
            for (int i = 0; i < a.Length; i++) a[i] = read(n[i], links);
            return links.Made(n, a);
        }

        /// <summary>
        /// A value of several kinds: a number (its bits kept), a string, a boolean, null; an object or array by <paramref name="readObject"/> or
        /// <paramref name="readArray"/> (null where the slot never holds that kind). An absent key, or one holding undefined, is never read: the
        /// field keeps <c>default(JsValue)</c>, which is JsValue.Undefined.
        /// </summary>
        public static JsValue Value(DataNode n, TableLinks links, Func<DataNode, TableLinks, object> readObject, Func<DataNode, TableLinks, object> readArray)
        {
            if (n.IsNull) return JsValue.Null;
            if (n.IsNumber) return JsValue.Of(n.Number());
            if (n.IsString) return JsValue.Of(n.Text());
            if (n.IsBool) return JsValue.Of(n.Bool());
            if (n.IsObject && readObject != null) return JsValue.OfObject(readObject(n, links));
            if (n.IsArray && readArray != null) return JsValue.OfObject(readArray(n, links));
            throw new FormatException(n.Path + ": a kind of value this slot never held (rerun the table generator)");
        }

        /// <summary>A JsValue as TableRecord.Get gives a value: a boxed number or bool, a string, the object; null for null or undefined.</summary>
        public static object Unwrap(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Number: return v.Number;
                case JsKind.String: return v.Text;
                case JsKind.Bool: return v.Bool;
                case JsKind.Object: return v.Object;
                default: return null;
            }
        }
    }
}
