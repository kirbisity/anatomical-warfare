using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The look's values by path (slice F4): a flat table of "root.Field" (and "root.Field.Field" into a struct) to a number, a switch, a text or a list of numbers
    /// (a colour or a vector), read from JSON and set by reflection on the showcase's own objects: <c>profile.</c> (<see cref="ShowcaseProfile"/>), <c>look.</c>
    /// (<see cref="ShowcaseLook"/>, its air under <c>look.Air.</c>), <c>forest.</c> (<see cref="ForestLook"/>) and <c>grade.Component.parameter</c> (a Volume override the
    /// director puts on top). The live loop writes them from <c>unity/Live/look.json</c>; the values kept are <c>Looks/mist-look.json</c>, read when the showcase begins.
    /// </summary>
    public static class ShowcaseTuning
    {
        /// <summary>The values in force: path to value (double, bool, string or double[]).</summary>
        public static readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        /// <summary>Paths that set nothing (a wrong name), for the live loop's report.</summary>
        public static readonly List<string> Unknown = new List<string>();

        public static void Clear() { Values.Clear(); Unknown.Clear(); }

        /// <summary>Add a JSON object's values, nested objects flattened to dotted paths; later values replace earlier ones.</summary>
        public static void Add(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            int at = 0;
            object root = Parse(json, ref at);
            if (root is Dictionary<string, object> table) Flatten("", table);
        }

        private static void Flatten(string prefix, Dictionary<string, object> table)
        {
            foreach (var pair in table)
            {
                string path = prefix.Length > 0 ? prefix + "." + pair.Key : pair.Key;
                if (pair.Value is Dictionary<string, object> inner) Flatten(path, inner);
                else Values[path] = pair.Value;
            }
        }

        /// <summary>Set every value under <paramref name="root"/> ("look", "profile", "forest") on <paramref name="target"/>'s public fields.</summary>
        public static void Apply(string root, object target)
        {
            if (target == null) return;
            string prefix = root + ".";
            foreach (var pair in Values)
            {
                if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (!Set(target, pair.Key.Substring(prefix.Length).Split('.'), 0, pair.Value) && !Unknown.Contains(pair.Key)) Unknown.Add(pair.Key);
            }
        }

        /// <summary>The values under a root, each as (the rest of the path, the value): the director's grade reads them.</summary>
        public static IEnumerable<KeyValuePair<string, object>> Under(string root)
        {
            string prefix = root + ".";
            foreach (var pair in Values) if (pair.Key.StartsWith(prefix, StringComparison.Ordinal)) yield return new KeyValuePair<string, object>(pair.Key.Substring(prefix.Length), pair.Value);
        }

        private static bool Set(object target, string[] path, int at, object value)
        {
            FieldInfo field = target.GetType().GetField(path[at], BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (field == null) return false;
            if (at < path.Length - 1)
            {
                object inner = field.GetValue(target);
                if (inner == null || !Set(inner, path, at + 1, value)) return false;
                if (field.FieldType.IsValueType) field.SetValue(target, inner);
                return true;
            }
            object converted = Convert(value, field.FieldType);
            if (converted == null) return false;
            field.SetValue(target, converted);
            return true;
        }

        /// <summary>A JSON value as a field's type: numbers, switches, texts, enums by name, and lists of numbers as colours and vectors.</summary>
        public static object Convert(object value, Type type)
        {
            if (value is double d)
            {
                if (type == typeof(float)) return (float)d;
                if (type == typeof(double)) return d;
                if (type == typeof(int)) return (int)Math.Round(d);
                if (type == typeof(bool)) return d > 0.5;
                if (type.IsEnum) return Enum.ToObject(type, (int)Math.Round(d));
            }
            else if (value is bool b)
            {
                if (type == typeof(bool)) return b;
                if (type == typeof(float)) return b ? 1f : 0f;
            }
            else if (value is string s)
            {
                if (type == typeof(string)) return s;
                if (type.IsEnum) { try { return Enum.Parse(type, s, true); } catch (ArgumentException) { return null; } }
            }
            else if (value is double[] list)
            {
                float At(int i, float otherwise) => i < list.Length ? (float)list[i] : otherwise;
                if (type == typeof(Color)) return new Color(At(0, 0), At(1, 0), At(2, 0), At(3, 1));
                if (type == typeof(Vector4)) return new Vector4(At(0, 0), At(1, 0), At(2, 0), At(3, 0));
                if (type == typeof(Vector3)) return new Vector3(At(0, 0), At(1, 0), At(2, 0));
                if (type == typeof(Vector2)) return new Vector2(At(0, 0), At(1, 0));
            }
            return null;
        }

        // ---- a small JSON reader: objects, lists of numbers, numbers, texts, true, false, null

        private static void Space(string s, ref int at) { while (at < s.Length && (char.IsWhiteSpace(s[at]) || s[at] == ',' || s[at] == ':')) at++; }

        private static object Parse(string s, ref int at)
        {
            Space(s, ref at);
            if (at >= s.Length) return null;
            char c = s[at];
            if (c == '{')
            {
                at++;
                var table = new Dictionary<string, object>();
                while (true)
                {
                    Space(s, ref at);
                    if (at >= s.Length) break;
                    if (s[at] == '}') { at++; break; }
                    string key = Parse(s, ref at) as string;
                    object value = Parse(s, ref at);
                    if (key != null) table[key] = value;
                }
                return table;
            }
            if (c == '[')
            {
                at++;
                var list = new List<double>();
                while (true)
                {
                    Space(s, ref at);
                    if (at >= s.Length) break;
                    if (s[at] == ']') { at++; break; }
                    object item = Parse(s, ref at);
                    if (item is double number) list.Add(number);
                }
                return list.ToArray();
            }
            if (c == '"')
            {
                var text = new StringBuilder();
                at++;
                while (at < s.Length && s[at] != '"') { if (s[at] == '\\' && at + 1 < s.Length) at++; text.Append(s[at++]); }
                at++;
                return text.ToString();
            }
            int from = at;
            while (at < s.Length && ",}] \t\r\n".IndexOf(s[at]) < 0) at++;
            string word = s.Substring(from, at - from);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            return double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : (object)null;
        }
    }
}
