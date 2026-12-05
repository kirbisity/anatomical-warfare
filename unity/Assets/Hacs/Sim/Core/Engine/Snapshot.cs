// The snapshot as data (unity/ENGINE-DESIGN.md section 4). Source: src/simsnapshot.js (format :34-39, write :40-70, restore :77-131).
// SnapshotDoc is the row table as JSON.stringify(snapshotWorld(x)) writes it, read and written back byte for byte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>What a row of the snapshot is (simsnapshot.js:36).</summary>
    public enum SnapshotRowKind
    {
        /// <summary>`{ o: { key: value } }`, keys in the object's own order.</summary>
        Object,
        /// <summary>`{ a: [...] }`.</summary>
        Array,
        /// <summary>`{ t: 'Float64Array', v: [...] }` (the nine kinds of simsnapshot.js:21).</summary>
        Typed,
        /// <summary>`{ s: [...] }`, in insertion order.</summary>
        Set,
        /// <summary>`{ m: [[k, v] ...] }`, in insertion order.</summary>
        Map,
    }

    /// <summary>What a value is (simsnapshot.js:36-38).</summary>
    public enum SnapshotValueKind
    {
        Null,
        /// <summary>`{ u: 1 }`.</summary>
        Undefined,
        Bool,
        /// <summary>A JSON number, or `{ n: 'NaN' | 'Inf' | '-Inf' | '-0' }` (:24-32).</summary>
        Number,
        String,
        /// <summary>`{ r: row }`.</summary>
        Ref,
        /// <summary>`{ f: 1 }`: code, left to the fresh world.</summary>
        Function,
    }

    public readonly struct SnapshotValue
    {
        public readonly SnapshotValueKind Kind;
        public readonly double Number;
        public readonly string Text;
        /// <summary>The row referred to (Ref), or the boolean as 0 / 1.</summary>
        public readonly int Row;

        public SnapshotValue(SnapshotValueKind kind, double number, string text, int row)
        {
            Kind = kind;
            Number = number;
            Text = text;
            Row = row;
        }

        public static readonly SnapshotValue Null = new SnapshotValue(SnapshotValueKind.Null, 0, null, 0);
        public static readonly SnapshotValue Undefined = new SnapshotValue(SnapshotValueKind.Undefined, 0, null, 0);
        public static readonly SnapshotValue Function = new SnapshotValue(SnapshotValueKind.Function, 0, null, 0);
        public static SnapshotValue Of(double number) => new SnapshotValue(SnapshotValueKind.Number, number, null, 0);
        public static SnapshotValue Of(bool value) => new SnapshotValue(SnapshotValueKind.Bool, 0, null, value ? 1 : 0);
        public static SnapshotValue Of(string text) => text == null ? Null : new SnapshotValue(SnapshotValueKind.String, 0, text, 0);
        public static SnapshotValue Ref(int row) => new SnapshotValue(SnapshotValueKind.Ref, 0, null, row);

        public bool IsNullish => Kind == SnapshotValueKind.Null || Kind == SnapshotValueKind.Undefined;
    }

    public sealed class SnapshotRow
    {
        public SnapshotRowKind Kind;
        /// <summary>Typed: the array's class name, as written (`Float64Array`, `Float32Array`, `Uint8Array` ...).</summary>
        public string TypedName;
        /// <summary>Object: the keys, in order. Null otherwise.</summary>
        public List<string> Keys;
        /// <summary>Object: the values by key order. Array, Typed, Set: the entries. Map: key, value, key, value ...</summary>
        public List<SnapshotValue> Values = new List<SnapshotValue>();
    }

    /// <summary>`{ version, root, rows }` (simsnapshot.js:69), version 1 (:19).</summary>
    public sealed class SnapshotDoc
    {
        public const int FormatVersion = 1;

        public int Version = FormatVersion;
        public int Root;
        public List<SnapshotRow> Rows = new List<SnapshotRow>();

        /// <summary>From the JSON text snapshotWorld's result serialises to. Numbers keep their bits (Js.ParseNumber).</summary>
        public static SnapshotDoc Parse(string json) => new SnapshotJsonReader(json).Document();

        /// <summary>The same JSON back, as JSON.stringify writes it: `Parse(text).ToJson() == text`, and JS `restoreWorld` reads it.</summary>
        public string ToJson()
        {
            var sb = new TextSink(Rows.Count * 64);
            sb.Append("{\"version\":").Append(Js.NumberToString(Version)).Append(",\"root\":").Append(Js.NumberToString(Root)).Append(",\"rows\":[");
            for (int i = 0; i < Rows.Count; i++)
            {
                if (i > 0) sb.Append(',');
                WriteRow(sb, Rows[i]);
            }
            sb.Append("]}");
            return sb.Text();
        }

        private static void WriteRow(TextSink sb, SnapshotRow row)
        {
            List<SnapshotValue> values = row.Values;
            switch (row.Kind)
            {
                case SnapshotRowKind.Object:
                    sb.Append("{\"o\":{");
                    for (int i = 0; i < values.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteString(sb, row.Keys[i]);
                        sb.Append(':');
                        WriteValue(sb, values[i]);
                    }
                    sb.Append("}}");
                    return;
                case SnapshotRowKind.Typed:
                    sb.Append("{\"t\":");
                    WriteString(sb, row.TypedName);
                    sb.Append(",\"v\":");
                    WriteList(sb, values);
                    sb.Append('}');
                    return;
                case SnapshotRowKind.Array: sb.Append("{\"a\":"); WriteList(sb, values); sb.Append('}'); return;
                case SnapshotRowKind.Set: sb.Append("{\"s\":"); WriteList(sb, values); sb.Append('}'); return;
                case SnapshotRowKind.Map:
                    sb.Append("{\"m\":[");
                    for (int i = 0; i < values.Count; i += 2)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append('[');
                        WriteValue(sb, values[i]);
                        sb.Append(',');
                        WriteValue(sb, values[i + 1]);
                        sb.Append(']');
                    }
                    sb.Append("]}");
                    return;
                default: throw new ArgumentOutOfRangeException(nameof(row));
            }
        }

        private static void WriteList(TextSink sb, List<SnapshotValue> values)
        {
            sb.Append('[');
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0) sb.Append(',');
                WriteValue(sb, values[i]);
            }
            sb.Append(']');
        }

        /// <summary>simsnapshot.js encode/numberOut: tags for what JSON has not.</summary>
        private static void WriteValue(TextSink sb, SnapshotValue value)
        {
            switch (value.Kind)
            {
                case SnapshotValueKind.Null: sb.Append("null"); return;
                case SnapshotValueKind.Undefined: sb.Append("{\"u\":1}"); return;
                case SnapshotValueKind.Function: sb.Append("{\"f\":1}"); return;
                case SnapshotValueKind.Bool: sb.Append(value.Row != 0 ? "true" : "false"); return;
                case SnapshotValueKind.String: WriteString(sb, value.Text); return;
                case SnapshotValueKind.Ref: sb.Append("{\"r\":").Append(Js.NumberToString(value.Row)).Append('}'); return;
                case SnapshotValueKind.Number:
                    double n = value.Number;
                    if (double.IsNaN(n)) sb.Append("{\"n\":\"NaN\"}");
                    else if (double.IsPositiveInfinity(n)) sb.Append("{\"n\":\"Inf\"}");
                    else if (double.IsNegativeInfinity(n)) sb.Append("{\"n\":\"-Inf\"}");
                    else if (n == 0 && double.IsNegative(n)) sb.Append("{\"n\":\"-0\"}");
                    else sb.Append(Js.NumberToString(n));
                    return;
                default: throw new ArgumentOutOfRangeException(nameof(value));
            }
        }

        private const string Hex = "0123456789abcdef";

        /// <summary>JSON.stringify's QuoteJSONString: the short escapes, other controls and lone surrogates as \u00xx (lower case).</summary>
        private static void WriteString(TextSink sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); continue;
                    case '\\': sb.Append("\\\\"); continue;
                    case '\b': sb.Append("\\b"); continue;
                    case '\f': sb.Append("\\f"); continue;
                    case '\n': sb.Append("\\n"); continue;
                    case '\r': sb.Append("\\r"); continue;
                    case '\t': sb.Append("\\t"); continue;
                }
                bool lone = (char.IsHighSurrogate(c) && !(i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])))
                    || (char.IsLowSurrogate(c) && !(i > 0 && char.IsHighSurrogate(s[i - 1])));
                if (c < ' ' || lone)
                {
                    sb.Append("\\u").Append(Hex[(c >> 12) & 15]).Append(Hex[(c >> 8) & 15]).Append(Hex[(c >> 4) & 15]).Append(Hex[c & 15]);
                    continue;
                }
                sb.Append(c);
            }
            sb.Append('"');
        }
    }

    /// <summary>Reads the snapshot JSON: the shape simsnapshot.js writes and nothing else (anything else throws, with the place).</summary>
    internal sealed class SnapshotJsonReader
    {
        private readonly string _s;
        private int _i;

        public SnapshotJsonReader(string s) { _s = s ?? throw new ArgumentNullException(nameof(s)); }

        private FormatException Fail(string why) => new FormatException("snapshot JSON: " + why + " at " + _i);

        private void Space() { while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\n' || _s[_i] == '\r' || _s[_i] == '\t')) _i++; }

        private void Expect(char c)
        {
            Space();
            if (_i >= _s.Length || _s[_i] != c) throw Fail("expected '" + c + "'");
            _i++;
        }

        private bool Take(char c)
        {
            Space();
            if (_i < _s.Length && _s[_i] == c) { _i++; return true; }
            return false;
        }

        public SnapshotDoc Document()
        {
            var doc = new SnapshotDoc();
            bool hasRows = false;
            Expect('{');
            do
            {
                string key = String();
                Expect(':');
                switch (key)
                {
                    case "version": doc.Version = Int(); break;
                    case "root": doc.Root = Int(); break;
                    case "rows":
                        hasRows = true;
                        Expect('[');
                        if (!Take(']'))
                        {
                            do doc.Rows.Add(Row()); while (Take(','));
                            Expect(']');
                        }
                        break;
                    default: throw Fail("unknown key " + key);
                }
            } while (Take(','));
            Expect('}');
            Space();
            if (_i != _s.Length) throw Fail("trailing text");
            if (doc.Version != SnapshotDoc.FormatVersion) throw Fail("snapshot version " + doc.Version + ", this reads " + SnapshotDoc.FormatVersion);
            if (!hasRows || doc.Root < 0 || doc.Root >= doc.Rows.Count) throw Fail("no rows, or root outside them");
            return doc;
        }

        private SnapshotRow Row()
        {
            var row = new SnapshotRow();
            Expect('{');
            string key = String();
            Expect(':');
            switch (key)
            {
                case "o":
                    row.Kind = SnapshotRowKind.Object;
                    row.Keys = new List<string>();
                    Expect('{');
                    if (!Take('}'))
                    {
                        do
                        {
                            row.Keys.Add(String());
                            Expect(':');
                            row.Values.Add(Value());
                        } while (Take(','));
                        Expect('}');
                    }
                    break;
                case "a": row.Kind = SnapshotRowKind.Array; List(row.Values); break;
                case "s": row.Kind = SnapshotRowKind.Set; List(row.Values); break;
                case "t":
                    row.Kind = SnapshotRowKind.Typed;
                    row.TypedName = String();
                    Expect(',');
                    if (String() != "v") throw Fail("a typed row without v");
                    Expect(':');
                    List(row.Values);
                    break;
                case "m":
                    row.Kind = SnapshotRowKind.Map;
                    Expect('[');
                    if (!Take(']'))
                    {
                        do
                        {
                            Expect('[');
                            row.Values.Add(Value());
                            Expect(',');
                            row.Values.Add(Value());
                            Expect(']');
                        } while (Take(','));
                        Expect(']');
                    }
                    break;
                default: throw Fail("unknown row kind " + key);
            }
            Expect('}');
            return row;
        }

        private void List(List<SnapshotValue> into)
        {
            Expect('[');
            if (Take(']')) return;
            do into.Add(Value()); while (Take(','));
            Expect(']');
        }

        private SnapshotValue Value()
        {
            Space();
            if (_i >= _s.Length) throw Fail("unexpected end");
            char c = _s[_i];
            if (c == '"') return SnapshotValue.Of(String());
            if (c == 'n') { Word("null"); return SnapshotValue.Null; }
            if (c == 't') { Word("true"); return SnapshotValue.Of(true); }
            if (c == 'f') { Word("false"); return SnapshotValue.Of(false); }
            if (c == '-' || (c >= '0' && c <= '9')) return SnapshotValue.Of(Number());
            if (c != '{') throw Fail("unexpected '" + c + "'");
            _i++;
            string tag = String();
            Expect(':');
            SnapshotValue value;
            switch (tag)
            {
                case "u": if (Int() != 1) throw Fail("{u} not 1"); value = SnapshotValue.Undefined; break;
                case "f": if (Int() != 1) throw Fail("{f} not 1"); value = SnapshotValue.Function; break;
                case "r": value = SnapshotValue.Ref(Int()); break;
                case "n":
                    string name = String();
                    double n = name == "NaN" ? double.NaN : name == "Inf" ? double.PositiveInfinity : name == "-Inf" ? double.NegativeInfinity : name == "-0" ? -0.0 : throw Fail("unknown number tag " + name);
                    value = SnapshotValue.Of(n);
                    break;
                default: throw Fail("unknown value tag " + tag);
            }
            Expect('}');
            return value;
        }

        private void Word(string word)
        {
            if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Fail("expected " + word);
            _i += word.Length;
        }

        private int Int()
        {
            double n = Number();
            if (n != Math.Floor(n) || n < int.MinValue || n > int.MaxValue) throw Fail("not an integer");
            return (int)n;
        }

        private double Number()
        {
            Space();
            int start = _i;
            if (_i < _s.Length && _s[_i] == '-') _i++;
            while (_i < _s.Length && ((_s[_i] >= '0' && _s[_i] <= '9') || _s[_i] == '.' || _s[_i] == 'e' || _s[_i] == 'E' || _s[_i] == '+' || _s[_i] == '-')) _i++;
            if (_i == start) throw Fail("expected a number");
            return Js.ParseNumber(_s.Substring(start, _i - start));
        }

        private string String()
        {
            Space();
            if (_i >= _s.Length || _s[_i] != '"') throw Fail("expected a string");
            _i++;
            int plain = _i;
            while (_i < _s.Length && _s[_i] != '"' && _s[_i] != '\\') _i++;
            if (_i < _s.Length && _s[_i] == '"') return _s.Substring(plain, _i++ - plain);
            var sb = new TextSink(_i - plain + 16);
            sb.Append(_s, plain, _i - plain);
            while (true)
            {
                if (_i >= _s.Length) throw Fail("unterminated string");
                char c = _s[_i++];
                if (c == '"') return sb.Text();
                if (c != '\\') { sb.Append(c); continue; }
                char e = _s[_i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        int code = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(_s[_i++]));
                            if (digit < 0) throw Fail("bad \\u escape");
                            code = code * 16 + digit;
                        }
                        sb.Append((char)code);
                        break;
                    default: throw Fail("bad escape");
                }
            }
        }
    }

    /// <summary>Text written char by char (the snapshot's JSON): a growing buffer, made a string once.</summary>
    internal sealed class TextSink
    {
        private char[] _buffer;
        private int _length;

        public TextSink(int capacity) { _buffer = new char[capacity < 16 ? 16 : capacity]; }

        private void Room(int more)
        {
            if (_length + more <= _buffer.Length) return;
            int size = _buffer.Length * 2;
            while (size < _length + more) size *= 2;
            Array.Resize(ref _buffer, size);
        }

        public TextSink Append(char c)
        {
            Room(1);
            _buffer[_length++] = c;
            return this;
        }

        public TextSink Append(string s) => Append(s, 0, s.Length);

        public TextSink Append(string s, int start, int count)
        {
            Room(count);
            s.CopyTo(start, _buffer, _length, count);
            _length += count;
            return this;
        }

        public string Text() => new string(_buffer, 0, _length);
    }

    /// <summary>A type whose source object holds functions (a terrain's lookups: simsnapshot.js:12): remade from its data once loaded.</summary>
    public interface IRemadeAfterLoad
    {
        void AfterLoad(World world);
    }

    /// <summary>
    /// The source's key of a field, where it is not the field's name with a small first letter, and how the key behaves when the
    /// value is null (design 5.3; the census decides, gen-shape.mjs writes it).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class JsAttribute : Attribute
    {
        public readonly string Key;
        /// <summary>The key is not always on the object (the census saw it absent): a null value of a new object writes no key.</summary>
        public bool Optional;
        /// <summary>The census saw the value undefined (and never null): a null writes `{ u: 1 }`.</summary>
        public bool Undefined;
        public JsAttribute(string key = null) { Key = key; }
    }

    /// <summary>
    /// The order a new object of this class writes its keys in (the census' order: the source's object literal's, then keys as
    /// they were added), comma-separated; gen-shape.mjs writes it. A loaded object writes its row's own order. Fields not listed
    /// (hand-written ones) follow in declaration order.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class JsKeysAttribute : Attribute
    {
        public readonly string Keys;
        public JsKeysAttribute(string keys) { Keys = keys; }
    }

    /// <summary>
    /// The key orders the source writes an object of this class in, by the value of its <see cref="Discriminator"/> key (an event's
    /// `kind`): pairs of (value, order), most seen first; gen-shape.mjs writes them from the census (E1). A key in an order is
    /// `key`, or `key:u` / `key:n` / `key:b` where the source wrote it holding undefined / null / either. A new object takes the
    /// first order of its kind with the fewest keys that holds every key it has a value for; its nullish keys in that order are
    /// written as the source writes them. A loaded object writes its row's own order (as for [JsKeys]). A discriminator "" (E2): no key
    /// picks them; every order of the class is listed under the kind "", for a class whose orders no one declaration order holds but
    /// whose key set (its shape) gives the order (gen-shape sourceOrder).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class JsKeyOrdersAttribute : Attribute
    {
        public readonly string Discriminator;
        public readonly string[] KindsAndOrders;
        public JsKeyOrdersAttribute(string discriminator, params string[] kindsAndOrders) { Discriminator = discriminator; KindsAndOrders = kindsAndOrders; }
    }

    /// <summary>A `double[]` that is a Float64Array in the source (a typed row), not a plain array; on a collection, its double[] elements are.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class F64Attribute : Attribute { }

    /// <summary>A `float[]` that is a Float32Array in the source. The field's name ends `F32` (CORE-SEAMS); the key does not.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class F32Attribute : Attribute { }

    /// <summary>
    /// On a JsValue field (or a collection of them) that the census saw holding objects of a known class beside other kinds: the
    /// class an object row there is made as (so it is the same C# object as where that class is typed). Without it an object is untyped.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class JsAnyAttribute : Attribute
    {
        public readonly Type[] Types;
        public JsAnyAttribute(params Type[] types) { Types = types; }
    }

    /// <summary>A field the source's world does not have: neither read from a snapshot nor written to one.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class NotInSnapshotAttribute : Attribute { }

    /// <summary>One difference between an expected snapshot and an actual one.</summary>
    public readonly struct SnapshotDifference
    {
        /// <summary>As restoreWorld names paths (simsnapshot.js:110-126): `world.fighters[1].x[24]`.</summary>
        public readonly string Path;
        public readonly string Expected;
        public readonly string Actual;

        public SnapshotDifference(string path, string expected, string actual)
        {
            Path = path;
            Expected = expected;
            Actual = actual;
        }

        public override string ToString() => Path + ": expected " + Expected + ", got " + Actual;
    }
}
