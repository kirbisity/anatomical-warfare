// Slice B6c: a value as the source's assert.deepEqual weighs it, written out as text: a table record's own keys in their order (a key holding
// undefined as `undefined`), arrays in order, maps by their keys, numbers as JS writes them. Two values are deepEqual when their texts are
// one (key order aside, as deepEqual's: `Sorted` sorts each object's keys).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    internal static class JsPlain
    {
        /// <summary>The value's text, each object's keys in their own order.</summary>
        public static string Of(object value) => Write(new StringBuilder(), value, false).ToString();

        /// <summary>The value's text, each object's keys sorted (assert.deepEqual ignores key order).</summary>
        public static string Sorted(object value) => Write(new StringBuilder(), value, true).ToString();

        private static StringBuilder Write(StringBuilder sb, object value, bool sorted)
        {
            switch (value)
            {
                case null: return sb.Append("null");
                case string s: return sb.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
                case bool b: return sb.Append(b ? "true" : "false");
                case double d: return sb.Append(Js.NumberToString(d));
                case int i: return sb.Append(Js.NumberToString(i));
                case JsValue j: return sb.Append(j.Kind == JsKind.Undefined ? "undefined" : j.Kind == JsKind.Null ? "null" : "jsvalue");
                case DataNode n: return WriteNode(sb, n, sorted);
                case TableRecord record:
                {
                    var keys = new List<string>(record.Keys);
                    if (sorted) keys.Sort(string.CompareOrdinal);
                    sb.Append('{');
                    for (int k = 0; k < keys.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        sb.Append(keys[k]).Append(':');
                        if (record.IsUndefined(keys[k])) sb.Append("undefined");
                        else Write(sb, record.Get(keys[k]), sorted);
                    }
                    return sb.Append('}');
                }
                case IDictionary dictionary:
                {
                    var keys = new List<string>();
                    foreach (object key in dictionary.Keys) keys.Add((string)key); // js-for-of
                    if (sorted) keys.Sort(string.CompareOrdinal);
                    sb.Append('{');
                    for (int k = 0; k < keys.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        sb.Append(keys[k]).Append(':');
                        Write(sb, dictionary[keys[k]], sorted);
                    }
                    return sb.Append('}');
                }
                case IEnumerable list:
                {
                    // (An OrderedMap enumerates KeyValuePairs: an object.)
                    var items = new List<object>();
                    foreach (object item in list) items.Add(item); // js-for-of
                    if (items.Count > 0 && items[0] != null && items[0].GetType().IsGenericType && items[0].GetType().GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                    {
                        var pairs = new List<(string, object)>();
                        foreach (object item in items) pairs.Add(((string)item.GetType().GetProperty("Key").GetValue(item), item.GetType().GetProperty("Value").GetValue(item))); // js-for-of
                        if (sorted) pairs.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
                        sb.Append('{');
                        for (int k = 0; k < pairs.Count; k++)
                        {
                            if (k > 0) sb.Append(',');
                            sb.Append(pairs[k].Item1).Append(':');
                            Write(sb, pairs[k].Item2, sorted);
                        }
                        return sb.Append('}');
                    }
                    sb.Append('[');
                    for (int k = 0; k < items.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        Write(sb, items[k], sorted);
                    }
                    return sb.Append(']');
                }
                default: throw new ArgumentException("JsPlain: a " + value.GetType().Name + " is not a value it writes");
            }
        }

        private static StringBuilder WriteNode(StringBuilder sb, DataNode n, bool sorted)
        {
            if (n.IsNull) return sb.Append("null");
            if (n.IsString) return Write(sb, n.Text(), sorted);
            if (n.IsNumber) return sb.Append(Js.NumberToString(n.Number()));
            if (n.IsBool) return sb.Append(n.Bool() ? "true" : "false");
            if (n.IsArray)
            {
                sb.Append('[');
                for (int i = 0; i < n.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteNode(sb, n[i], sorted);
                }
                return sb.Append(']');
            }
            var pairs = new List<KeyValuePair<string, DataNode>>(n.Members);
            if (sorted) pairs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            sb.Append('{');
            for (int i = 0; i < pairs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(pairs[i].Key).Append(':');
                WriteNode(sb, pairs[i].Value, sorted);
            }
            return sb.Append('}');
        }
    }
}
