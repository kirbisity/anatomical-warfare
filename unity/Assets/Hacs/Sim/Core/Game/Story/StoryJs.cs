// The story's plain JS values (slice B3-S1): a life (life.js), a card, an effect, an outcome, the chapters' data (StoryChaptersTables) and
// what a test writes as an object literal, held as the source holds them: a JS value (JsValue), an object an OrderedMap with JS object keys
// (an integer-like key first, as Object.keys has it), an array a List<JsValue>, a man's inputs the BodyInputs the body code takes, a function
// of the data a StoryFn (its key and source text: StoryChapters.cs is its port). life.js is a JSON document by design (storySave): its effects
// are data, `Object.assign`ed and spread into the life, and a card's `when` reads any key of it, so the port keeps it one; typed readers sit
// on top (StoryLife). The operators here are the source's: truthiness, `===`, `??`, `<`, `String(x)`, structuredClone and JSON.stringify and
// JSON.parse. Reading a key of undefined or null is the source's TypeError (StoryTypeError), `?.` is Opt.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A function the story's data holds (a card's `when`, a scene's `adjust`): its key in the tables' FUNCTIONS and its source text.</summary>
    public sealed class StoryFn
    {
        public readonly string Key;
        public readonly string Source;

        public StoryFn(string key, string source)
        {
            Key = key;
            Source = source;
        }
    }

    /// <summary>The source's TypeError: a key read of undefined or null, a call of what is not a function, a value structuredClone cannot copy.</summary>
    public sealed class StoryTypeError : InvalidOperationException
    {
        public StoryTypeError(string message) : base(message) { }
    }

    public static class StoryJs
    {
        // ---- making values -------------------------------------------------------------------------------------------------------------

        /// <summary>`{}`.</summary>
        public static JsValue Obj() => JsValue.OfObject(new OrderedMap<string, JsValue>(true));

        /// <summary>`{ k: v, ... }`, its keys in the order given (a key given twice keeps its first place, as a literal's does).</summary>
        public static JsValue Obj(params (string Key, JsValue Value)[] entries)
        {
            var map = new OrderedMap<string, JsValue>(true);
            for (int i = 0; i < entries.Length; i++) map[entries[i].Key] = entries[i].Value;
            return JsValue.OfObject(map);
        }

        /// <summary>`[a, b, ...]`.</summary>
        public static JsValue Arr(params JsValue[] items) => JsValue.OfObject(new List<JsValue>(items));

        public static JsValue Arr(List<JsValue> items) => JsValue.OfObject(items);

        public static JsValue Num(double x) => JsValue.Of(x);

        /// <summary>A string (null: JS null).</summary>
        public static JsValue Str(string text) => JsValue.Of(text);

        public static JsValue Bool(bool b) => JsValue.Of(b);

        /// <summary>A man's inputs as a value (null: JS null).</summary>
        public static JsValue Of(BodyInputs inputs) => JsValue.OfObject(inputs);

        // ---- kinds ---------------------------------------------------------------------------------------------------------------------

        public static bool IsMap(JsValue v) => v.Kind == JsKind.Object && v.Object is OrderedMap<string, JsValue>;

        public static bool IsArray(JsValue v) => v.Kind == JsKind.Object && v.Object is List<JsValue>;

        /// <summary>`typeof v === 'function'`.</summary>
        public static bool IsFunction(JsValue v) => v.Kind == JsKind.Object && v.Object is StoryFn;

        /// <summary>life.js isObject: `v !== null &amp;&amp; typeof v === 'object' &amp;&amp; !Array.isArray(v)` (a plain object or a man's inputs; a function is not).</summary>
        public static bool IsObject(JsValue v) => v.Kind == JsKind.Object && !(v.Object is List<JsValue>) && !(v.Object is StoryFn);

        public static bool IsString(JsValue v) => v.Kind == JsKind.String;

        public static bool IsNumber(JsValue v) => v.Kind == JsKind.Number;

        /// <summary>`Number.isFinite(v)`: a number, not NaN nor infinite.</summary>
        public static bool IsFinite(JsValue v) => v.Kind == JsKind.Number && !double.IsNaN(v.Number) && !double.IsInfinity(v.Number);

        /// <summary>The plain object's map (null for anything else).</summary>
        public static OrderedMap<string, JsValue> MapOf(JsValue v) => v.Kind == JsKind.Object ? v.Object as OrderedMap<string, JsValue> : null;

        /// <summary>The array's list (null for anything else).</summary>
        public static List<JsValue> ListOf(JsValue v) => v.Kind == JsKind.Object ? v.Object as List<JsValue> : null;

        // ---- reading ---------------------------------------------------------------------------------------------------------------------

        /// <summary>`o[key]`: a TypeError for undefined or null; undefined for a key the value lacks.</summary>
        public static JsValue Get(JsValue o, string key)
        {
            if (o.IsNullish) throw new StoryTypeError("Cannot read properties of " + (o.Kind == JsKind.Null ? "null" : "undefined") + " (reading '" + key + "')");
            return Own(o, key);
        }

        /// <summary>`o?.[key]`: undefined for undefined or null.</summary>
        public static JsValue Opt(JsValue o, string key) => o.IsNullish ? JsValue.Undefined : Own(o, key);

        /// <summary>`o[index]` of an array (undefined past its end or for what is not an array).</summary>
        public static JsValue At(JsValue o, int index)
        {
            List<JsValue> list = ListOf(o);
            return list != null && index >= 0 && index < list.Count ? list[index] : JsValue.Undefined;
        }

        /// <summary>`key in o` of an object (own keys: the story's objects have no prototype keys of their own).</summary>
        public static bool Has(JsValue o, string key)
        {
            OrderedMap<string, JsValue> map = MapOf(o);
            if (map != null) return map.ContainsKey(key);
            return o.Kind == JsKind.Object && o.Object is TableRecord record && record.Has(key);
        }

        private static JsValue Own(JsValue o, string key)
        {
            if (o.Kind == JsKind.String) return key == "length" ? JsValue.Of(o.Text.Length) : JsValue.Undefined;
            if (o.Kind != JsKind.Object) return JsValue.Undefined;
            switch (o.Object)
            {
                case OrderedMap<string, JsValue> map: return map.TryGetValue(key, out JsValue value) ? value : JsValue.Undefined;
                case List<JsValue> list:
                    if (key == "length") return JsValue.Of(list.Count);
                    return IsIndex(key, out int index) && index < list.Count ? list[index] : JsValue.Undefined;
                case TableRecord record: return record.IsUndefined(key) ? JsValue.Undefined : Boxed(record.Get(key));
                default: return JsValue.Undefined;
            }
        }

        /// <summary>A canonical array index ("0", "7"; not "07" nor "-1").</summary>
        private static bool IsIndex(string key, out int index)
        {
            index = 0;
            if (key.Length == 0 || key.Length > 9 || (key.Length > 1 && key[0] == '0')) return false;
            for (int i = 0; i < key.Length; i++)
            {
                if (key[i] < '0' || key[i] > '9') return false;
                index = index * 10 + (key[i] - '0');
            }
            return true;
        }

        /// <summary>A record's field (TableRecord.Get) as a value.</summary>
        private static JsValue Boxed(object value)
        {
            switch (value)
            {
                case null: return JsValue.Null;
                case JsValue js: return js;
                case double d: return JsValue.Of(d);
                case int n: return JsValue.Of(n);
                case bool b: return JsValue.Of(b);
                case string s: return JsValue.Of(s);
                default: return JsValue.OfObject(value);
            }
        }

        /// <summary>`Object.keys(o)` of a plain object (an integer-like key first, ascending; then the rest in the order they were set).</summary>
        public static List<string> Keys(JsValue o)
        {
            var keys = new List<string>();
            OrderedMap<string, JsValue> map = MapOf(o);
            if (map != null) map.KeysInto(keys);
            else if (o.Kind == JsKind.Object && o.Object is TableRecord record) for (int i = 0; i < record.Keys.Count; i++) keys.Add(record.Keys[i]);
            else if (ListOf(o) != null) for (int i = 0; i < ListOf(o).Count; i++) keys.Add(Js.NumberToString(i));
            return keys;
        }

        /// <summary>`Object.values(o)`: an object's values in its key order, an array's items.</summary>
        public static List<JsValue> Values(JsValue o)
        {
            if (o.IsNullish) throw new StoryTypeError("Cannot convert undefined or null to object");
            List<JsValue> list = ListOf(o);
            if (list != null) return new List<JsValue>(list);
            var values = new List<JsValue>();
            List<string> keys = Keys(o);
            for (int i = 0; i < keys.Count; i++) values.Add(Own(o, keys[i]));
            return values;
        }

        // ---- writing ---------------------------------------------------------------------------------------------------------------------

        /// <summary>`o[key] = value` on a plain object (a TypeError for undefined or null).</summary>
        public static void Set(JsValue o, string key, JsValue value)
        {
            if (o.IsNullish) throw new StoryTypeError("Cannot set properties of " + (o.Kind == JsKind.Null ? "null" : "undefined") + " (setting '" + key + "')");
            OrderedMap<string, JsValue> map = MapOf(o);
            if (map == null) throw new NotSupportedException("StoryJs.Set: '" + key + "' on a value that is not a plain object");
            map[key] = value;
        }

        /// <summary>`Object.assign(target, source)` (and a spread `{ ...target, ...source }` into a new target): source's own keys in its order.</summary>
        public static JsValue Assign(JsValue target, JsValue source)
        {
            if (target.IsNullish) throw new StoryTypeError("Cannot convert undefined or null to object");
            if (source.IsNullish || source.Kind != JsKind.Object) return target;
            List<string> keys = Keys(source);
            for (int i = 0; i < keys.Count; i++) Set(target, keys[i], Own(source, keys[i]));
            return target;
        }

        /// <summary>`{ ...a }`: a new object of a's own keys (nothing for undefined, null or a primitive).</summary>
        public static JsValue Spread(JsValue a) => Assign(Obj(), a);

        // ---- operators -------------------------------------------------------------------------------------------------------------------

        /// <summary>JS truthiness.</summary>
        public static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return v.Bool;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>`a === b` (NaN is not itself; +0 is -0; objects by identity).</summary>
        public static bool Same(JsValue a, JsValue b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case JsKind.Number: return a.Number == b.Number;
                case JsKind.Bool: return a.Bool == b.Bool;
                case JsKind.String: return string.Equals(a.Text, b.Text, StringComparison.Ordinal);
                case JsKind.Object: return ReferenceEquals(a.Object, b.Object);
                default: return true;
            }
        }

        /// <summary>`a === text`.</summary>
        public static bool Same(JsValue a, string text) => a.Kind == JsKind.String && string.Equals(a.Text, text, StringComparison.Ordinal);

        /// <summary>`a ?? b`.</summary>
        public static JsValue Coalesce(JsValue a, JsValue b) => a.IsNullish ? b : a;

        /// <summary>`Number(v)` (an object: its String's number).</summary>
        public static double ToNumber(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Undefined: return double.NaN;
                case JsKind.Null: return 0;
                case JsKind.Bool: return v.Bool ? 1 : 0;
                case JsKind.Number: return v.Number;
                case JsKind.String: return StringNumber(v.Text);
                default: return v.Object is OrderedMap<string, JsValue> || v.Object is StoryFn ? double.NaN : StringNumber(ToStr(v));
            }
        }

        /// <summary>`Number(text)`: whitespace trimmed, "" 0, "Infinity", and a decimal literal (Js.ToNumber); anything else NaN.</summary>
        private static double StringNumber(string text)
        {
            string trimmed = text.Trim();
            if (trimmed.Length == 0) return 0;
            if (trimmed == "Infinity" || trimmed == "+Infinity") return double.PositiveInfinity;
            if (trimmed == "-Infinity") return double.NegativeInfinity;
            return Js.ToNumber(trimmed);
        }

        /// <summary>`String(v)` (and a template literal's `${v}`).</summary>
        public static string ToStr(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Undefined: return "undefined";
                case JsKind.Null: return "null";
                case JsKind.Bool: return v.Bool ? "true" : "false";
                case JsKind.Number: return Js.NumberToString(v.Number);
                case JsKind.String: return v.Text;
                default:
                    if (v.Object is StoryFn fn) return fn.Source;
                    List<JsValue> list = ListOf(v);
                    if (list == null) return "[object Object]";
                    var parts = new List<string>(list.Count);
                    for (int i = 0; i < list.Count; i++) parts.Add(list[i].IsNullish ? "" : ToStr(list[i]));
                    return string.Join(",", parts);
            }
        }

        /// <summary>
        /// JS `a &lt; b` (IsLessThan): both strings by their code units; else both as numbers, false where either is NaN (undefined's).
        /// </summary>
        public static bool Less(JsValue a, JsValue b)
        {
            JsValue pa = Primitive(a), pb = Primitive(b);
            if (pa.Kind == JsKind.String && pb.Kind == JsKind.String) return string.CompareOrdinal(pa.Text, pb.Text) < 0;
            double x = ToNumber(pa), y = ToNumber(pb);
            return x < y;
        }

        /// <summary>JS `a &gt;= b`: not (a &lt; b), false where either is NaN.</summary>
        public static bool AtLeast(JsValue a, JsValue b)
        {
            JsValue pa = Primitive(a), pb = Primitive(b);
            if (pa.Kind == JsKind.String && pb.Kind == JsKind.String) return string.CompareOrdinal(pa.Text, pb.Text) >= 0;
            double x = ToNumber(pa), y = ToNumber(pb);
            return x >= y;
        }

        /// <summary>JS `a + b`: a string's concatenation where either is one (an object as its String), else the numbers' sum.</summary>
        public static JsValue Plus(JsValue a, JsValue b)
        {
            JsValue pa = Primitive(a), pb = Primitive(b);
            if (pa.Kind == JsKind.String || pb.Kind == JsKind.String) return JsValue.Of(ToStr(pa) + ToStr(pb));
            return JsValue.Of(ToNumber(pa) + ToNumber(pb));
        }

        /// <summary>JS `a - b`.</summary>
        public static JsValue Minus(JsValue a, JsValue b) => JsValue.Of(ToNumber(Primitive(a)) - ToNumber(Primitive(b)));

        /// <summary>`list.includes(v)` (SameValueZero: NaN finds NaN).</summary>
        public static bool Includes(JsValue list, JsValue v)
        {
            List<JsValue> items = ListOf(list);
            if (items == null) throw new StoryTypeError(ToStr(list) + ".includes is not a function");
            for (int i = 0; i < items.Count; i++) if (items[i].Equals(v)) return true;
            return false;
        }

        /// <summary>JS `a &gt; b`.</summary>
        public static bool More(JsValue a, JsValue b) => Less(b, a);

        /// <summary>JS `a &lt;= b`.</summary>
        public static bool AtMost(JsValue a, JsValue b) => AtLeast(b, a);

        private static JsValue Primitive(JsValue v) => v.Kind == JsKind.Object ? JsValue.Of(ToStr(v)) : v;

        // ---- structuredClone -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// structuredClone(v): every object and array new (an object met twice in v is one new object met twice), keys in their order (a key
        /// holding undefined kept), a man's inputs by BodyInputsClone; a function is a DataCloneError (StoryTypeError).
        /// </summary>
        public static JsValue Clone(JsValue v) => new StoryValueCloner().Value(v);

        private sealed class StoryValueCloner
        {
            private readonly OrderedMap<object, object> _made = new OrderedMap<object, object>(new ReferenceComparer());

            public JsValue Value(JsValue v)
            {
                if (v.Kind != JsKind.Object) return v;
                if (_made.TryGetValue(v.Object, out object made)) return JsValue.OfObject(made);
                switch (v.Object)
                {
                    case OrderedMap<string, JsValue> map:
                        var copy = new OrderedMap<string, JsValue>(true);
                        _made[map] = copy;
                        var keys = new List<string>();
                        map.KeysInto(keys);
                        for (int i = 0; i < keys.Count; i++) copy[keys[i]] = Value(map[keys[i]]);
                        return JsValue.OfObject(copy);
                    case List<JsValue> list:
                        var items = new List<JsValue>(list.Count);
                        _made[list] = items;
                        for (int i = 0; i < list.Count; i++) items.Add(Value(list[i]));
                        return JsValue.OfObject(items);
                    case BodyInputs inputs:
                        BodyInputs clone = BodyInputsClone.Of(inputs);
                        _made[inputs] = clone;
                        return JsValue.OfObject(clone);
                    case StoryFn fn: throw new StoryTypeError("DataCloneError: " + fn.Source + " could not be cloned.");
                    default: throw new NotSupportedException("StoryJs.Clone: a " + v.Object.GetType().Name);
                }
            }
        }

        // ---- JSON ------------------------------------------------------------------------------------------------------------------------

        /// <summary>JSON.stringify(v): null where it gives undefined (v undefined or a function).</summary>
        public static string Stringify(JsValue v) => Stringify(v, null);

        /// <summary>
        /// JSON.stringify(v, (key, x) =&gt; typeof x === 'number' ? number(x) : x): each number written as the string <paramref name="number"/> makes
        /// of it (null: as JSON writes it). A golden's bits of every number (run.mjs f64) are written this way.
        /// </summary>
        public static string Stringify(JsValue v, Func<double, string> number)
        {
            if (v.Kind == JsKind.Undefined || IsFunction(v)) return null;
            var json = new JsJson();
            Write(json, v, number);
            return json.Text;
        }

        private static void Number(JsJson json, double x, Func<double, string> number)
        {
            if (number == null) json.Number(x);
            else json.String(number(x));
        }

        private static bool Skipped(JsValue v) => v.Kind == JsKind.Undefined || IsFunction(v);

        private static void Write(JsJson json, JsValue v, Func<double, string> number)
        {
            switch (v.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: json.Null(); return;
                case JsKind.Bool: json.Bool(v.Bool); return;
                case JsKind.Number: Number(json, v.Number, number); return;
                case JsKind.String: json.String(v.Text); return;
                case JsKind.Function: json.Null(); return;
            }
            switch (v.Object)
            {
                case OrderedMap<string, JsValue> map:
                    json.Open();
                    var keys = new List<string>();
                    map.KeysInto(keys);
                    for (int i = 0; i < keys.Count; i++)
                    {
                        JsValue value = map[keys[i]];
                        if (Skipped(value)) continue;
                        json.Key(keys[i]);
                        Write(json, value, number);
                    }
                    json.Close();
                    return;
                case List<JsValue> list:
                    json.OpenArray();
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (Skipped(list[i])) json.Null();
                        else Write(json, list[i], number);
                    }
                    json.CloseArray();
                    return;
                case StoryFn _: json.Null(); return;
                case TableRecord record: WriteRecord(json, record, number); return;
                default: throw new NotSupportedException("StoryJs.Stringify: a " + v.Object.GetType().Name);
            }
        }

        private static void WriteRecord(JsJson json, TableRecord record, Func<double, string> number)
        {
            json.Open();
            for (int i = 0; i < record.Keys.Count; i++)
            {
                string key = record.Keys[i];
                if (record.IsUndefined(key)) continue;
                object value = record.Get(key);
                if (value is JsValue js && Skipped(js)) continue;
                json.Key(key);
                WriteField(json, value, number);
            }
            json.Close();
        }

        private static void WriteField(JsJson json, object value, Func<double, string> number)
        {
            switch (value)
            {
                case null: json.Null(); return;
                case JsValue js: Write(json, js, number); return;
                case double d: Number(json, d, number); return;
                case int n: Number(json, n, number); return;
                case bool b: json.Bool(b); return;
                case string s: json.String(s); return;
                case TableRecord record: WriteRecord(json, record, number); return;
                case System.Collections.IList list:
                    json.OpenArray();
                    for (int i = 0; i < list.Count; i++) WriteField(json, list[i], number);
                    json.CloseArray();
                    return;
                default: throw new NotSupportedException("StoryJs.Stringify: a " + value.GetType().Name + " in a man's inputs");
            }
        }

        /// <summary>JSON.parse(text): a FormatException where the source's throws its SyntaxError (and on a key given twice, which JSON.parse takes, the last).</summary>
        public static JsValue Parse(string text) => FromData(Data.ParseJson(text, "JSON.parse"), null);

        /// <summary>A data node as a value; a {"$fn": key} marker made by <paramref name="function"/> (the tables' functions; none for JSON.parse's).</summary>
        public static JsValue FromData(DataNode n, Func<string, StoryFn> function)
        {
            if (n.IsNull) return JsValue.Null;
            if (n.IsNumber) return JsValue.Of(n.Number());
            if (n.IsString) return JsValue.Of(n.Text());
            if (n.IsBool) return JsValue.Of(n.Bool());
            if (n.IsArray || n.IsSet)
            {
                var items = new List<JsValue>(n.Count);
                for (int i = 0; i < n.Items.Count; i++) items.Add(FromData(n.Items[i], function));
                return JsValue.OfObject(items);
            }
            if (function != null && n.Count == 1 && n.Has("$fn")) return JsValue.OfObject(function(n["$fn"].Text()));
            var map = new OrderedMap<string, JsValue>(true);
            foreach (KeyValuePair<string, DataNode> member in n.Members) map[member.Key] = FromData(member.Value, function); // js-for-of (a parsed node, never changed)
            return JsValue.OfObject(map);
        }

        /// <summary>
        /// A man's inputs as the body code takes them: the BodyInputs a value holds, or a plain object (a loaded save's) read as one through its
        /// JSON (its keys in its order); null for undefined or null (normaliseInputs' undefined).
        /// </summary>
        public static BodyInputs InputsOf(JsValue v)
        {
            if (v.IsNullish) return null;
            if (v.Kind == JsKind.Object && v.Object is BodyInputs inputs) return inputs;
            if (!IsMap(v)) throw new NotSupportedException("StoryJs.InputsOf: a " + v.Kind + " is not a man's inputs");
            return BodyInputs.Read(Data.ParseJson(Stringify(v), "inputs"), new TableLinks());
        }

        // ---- numbers as words --------------------------------------------------------------------------------------------------------------

        /// <summary>`n.toLocaleString('en-US')` of a whole number at least 0: its digits in threes, by commas ("1,234", "25,000,000,000,000,000,000,000").</summary>
        public static string Grouped(double whole)
        {
            // (Intl formats the number's shortest decimal: past 1e21, where String(n) is "2.5e+22", its digits then zeros, not its exact value.)
            string digits = Js.NumberToString(whole);
            int e = digits.IndexOf("e+", StringComparison.Ordinal);
            if (e >= 0)
            {
                string mantissa = digits.Substring(0, e);
                int exponent = 0;
                for (int i = e + 2; i < digits.Length; i++) exponent = exponent * 10 + (digits[i] - '0');
                int point = mantissa.IndexOf('.');
                string figures = point < 0 ? mantissa : mantissa.Substring(0, point) + mantissa.Substring(point + 1);
                digits = figures + new string('0', exponent + 1 - figures.Length);
            }
            var grouped = new List<char>();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) grouped.Add(',');
                grouped.Add(digits[i]);
            }
            return new string(grouped.ToArray());
        }
    }
}
