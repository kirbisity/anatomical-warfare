using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// One value of an exported data table (data/*.json, tools/exportdata.js, format in data/SCHEMA.md), read as asked: the
    /// caller names the type (Number, Int, Text, Bool, a child by key or index) and anything else throws a FormatException that
    /// names the value's path. There are no defaults: a missing field is an error (Has asks first when it may be absent).
    /// <c>{"$number": "Infinity" | "-Infinity" | "NaN" | "-0"}</c> is a number node; <c>{"$set": [...]}</c> is a set node (Items, in insertion order).
    /// </summary>
    public sealed class DataNode
    {
        private enum Kind { Object, Array, Set, String, Number, Bool, Null }

        private readonly Kind _kind;
        private readonly object _value;

        /// <summary>Where the value sits, e.g. <c>weapons.json.WEAPONS.longsword.reach</c> (set members as <c>{0}</c>).</summary>
        public string Path { get; }

        internal DataNode(string path, object value)
        {
            Path = path;
            _value = value;
            _kind = value switch
            {
                OrderedMap<string, DataNode> _ => Kind.Object,
                List<DataNode> _ => Kind.Array,
                string _ => Kind.String,
                double _ => Kind.Number,
                bool _ => Kind.Bool,
                _ => Kind.Null,
            };
        }

        internal DataNode(string path, List<DataNode> items, bool isSet)
        {
            Path = path;
            _value = items;
            _kind = isSet ? Kind.Set : Kind.Array;
        }

        public bool IsNull => _kind == Kind.Null;
        public bool IsObject => _kind == Kind.Object;
        public bool IsArray => _kind == Kind.Array;
        public bool IsSet => _kind == Kind.Set;
        public bool IsNumber => _kind == Kind.Number;
        public bool IsString => _kind == Kind.String;
        public bool IsBool => _kind == Kind.Bool;

        /// <summary>Members of an object, in file order (the source's key order).</summary>
        public IEnumerable<KeyValuePair<string, DataNode>> Members => (OrderedMap<string, DataNode>)Expect(Kind.Object);

        /// <summary>Elements of an array or a set, in order.</summary>
        public IReadOnlyList<DataNode> Items => (List<DataNode>)(_kind == Kind.Set ? _value : Expect(Kind.Array));

        public int Count => _kind == Kind.Object ? ((OrderedMap<string, DataNode>)_value).Count : Items.Count;

        public bool Has(string key) => ((OrderedMap<string, DataNode>)Expect(Kind.Object)).ContainsKey(key);

        public DataNode this[string key] =>
            ((OrderedMap<string, DataNode>)Expect(Kind.Object)).TryGetValue(key, out DataNode child) ? child : throw new FormatException(Path + "." + key + " is missing");

        public DataNode this[int index] =>
            index >= 0 && index < Items.Count ? Items[index] : throw new FormatException(Path + "[" + index + "] is missing");

        public double Number() => (double)Expect(Kind.Number);

        /// <summary>A number that is a whole number within int range.</summary>
        public int Int()
        {
            double n = Number();
            return n == Math.Floor(n) && n >= int.MinValue && n <= int.MaxValue ? (int)n : throw new FormatException(Path + " is " + n.ToString("R", CultureInfo.InvariantCulture) + ", not an int");
        }

        public string Text() => (string)Expect(Kind.String);

        public bool Bool() => (bool)Expect(Kind.Bool);

        private object Expect(Kind kind) =>
            _kind == kind ? _value : throw new FormatException(Path + " is " + _kind.ToString().ToLowerInvariant() + ", expected " + kind.ToString().ToLowerInvariant());
    }

    /// <summary>Reads a data file (<c>{"version": 1, "source": ..., "tables": {...}}</c>, or manifest.json) into DataNodes.</summary>
    public static class Data
    {
        /// <summary>The file's root node (<c>version</c>, <c>source</c>, <c>tables</c>); paths in errors start with <paramref name="file"/>. Malformed JSON, a duplicate key or an unknown version throws FormatException.</summary>
        public static DataNode Parse(string text, string file)
        {
            DataNode root = ParseJson(text, file);
            if (root["version"].Int() != 1) throw new FormatException(file + " has data format version " + root["version"].Int() + ", expected 1");
            return root;
        }

        /// <summary>
        /// Any JSON text's root node, with no data format to check (a file of the page's own, as the page fetches it: the faces' manifest, B2-3);
        /// malformed JSON or a duplicate key throws FormatException, as Parse.
        /// </summary>
        public static DataNode ParseJson(string text, string file)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var reader = new Reader(text);
            reader.SkipSpace();
            DataNode root = reader.Value(file);
            reader.SkipSpace();
            if (!reader.End) throw reader.Fail("trailing text");
            return root;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) { _s = s; }

            public bool End => _i >= _s.Length;

            public FormatException Fail(string why) => new FormatException("JSON: " + why + " at " + _i);

            public void SkipSpace()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++;
            }

            public DataNode Value(string path)
            {
                if (End) throw Fail("unexpected end");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject(path);
                    case '[': return new DataNode(path, ReadArray(path, "[", "]"), false);
                    case '"': return new DataNode(path, ReadString());
                    case 't': Literal("true"); return new DataNode(path, true);
                    case 'f': Literal("false"); return new DataNode(path, false);
                    case 'n': Literal("null"); return new DataNode(path, null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return new DataNode(path, ReadNumber());
                        throw Fail("unexpected '" + c + "'");
                }
            }

            private void Literal(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Fail("expected " + word);
                _i += word.Length;
            }

            private bool Peek(char c) => _i < _s.Length && _s[_i] == c;

            private DataNode ReadObject(string path)
            {
                var map = new OrderedMap<string, DataNode>();
                _i++;
                SkipSpace();
                if (Peek('}')) { _i++; return new DataNode(path, map); }
                while (true)
                {
                    SkipSpace();
                    if (!Peek('"')) throw Fail("expected a key");
                    string key = ReadString();
                    SkipSpace();
                    if (!Peek(':')) throw Fail("expected ':'");
                    _i++;
                    SkipSpace();
                    if (map.ContainsKey(key)) throw Fail("duplicate key " + key + " in " + path);
                    map[key] = key == "$set" ? ReadSet(path) : Value(path + "." + key);
                    SkipSpace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek('}')) { _i++; break; }
                    throw Fail("expected ',' or '}'");
                }
                if (map.ContainsKey("$number"))
                {
                    if (map.Count != 1 || !map["$number"].IsString) throw Fail("bad $number in " + path);
                    switch (map["$number"].Text())
                    {
                        case "Infinity": return new DataNode(path, double.PositiveInfinity);
                        case "-Infinity": return new DataNode(path, double.NegativeInfinity);
                        case "NaN": return new DataNode(path, double.NaN);
                        case "-0": return new DataNode(path, -0.0);
                        default: throw Fail("bad $number " + map["$number"].Text() + " in " + path);
                    }
                }
                if (map.ContainsKey("$set"))
                {
                    if (map.Count != 1) throw Fail("$set beside other keys in " + path);
                    return map["$set"];
                }
                return new DataNode(path, map);
            }

            // The value of a "$set" key: its array, read with the members' paths as exportdata names them, as a set node at the object's path.
            private DataNode ReadSet(string path)
            {
                if (!Peek('[')) throw Fail("$set is not an array in " + path);
                return new DataNode(path, ReadArray(path, "{", "}"), true);
            }

            private List<DataNode> ReadArray(string path, string open, string close)
            {
                var list = new List<DataNode>();
                _i++;
                SkipSpace();
                if (Peek(']')) { _i++; return list; }
                while (true)
                {
                    SkipSpace();
                    list.Add(Value(path + open + list.Count + close));
                    SkipSpace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek(']')) { _i++; return list; }
                    throw Fail("expected ',' or ']'");
                }
            }

            private string ReadString()
            {
                _i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw Fail("unterminated string");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c < ' ') throw Fail("raw control character in a string");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw Fail("unterminated escape");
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
                            if (_i + 4 > _s.Length) throw Fail("short \\u escape");
                            int code = 0;
                            for (int k = 0; k < 4; k++, _i++)
                            {
                                int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(_s[_i]));
                                if (digit < 0) throw Fail("bad \\u escape");
                                code = code * 16 + digit;
                            }
                            sb.Append((char)code);
                            break;
                        default: throw Fail("bad escape \\" + e);
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _i;
                if (Peek('-')) _i++;
                // JSON's grammar: -?(0|[1-9][0-9]*)(.[0-9]+)?([eE][+-]?[0-9]+)?
                if (Peek('0')) _i++; else Digits();
                if (Peek('.')) { _i++; Digits(); }
                if (Peek('e') || Peek('E'))
                {
                    _i++;
                    if (Peek('+') || Peek('-')) _i++;
                    Digits();
                }
                return Js.ParseNumber(_s.Substring(start, _i - start));
            }

            private void Digits()
            {
                int start = _i;
                while (_i < _s.Length && _s[_i] >= '0' && _s[_i] <= '9') _i++;
                if (_i == start) throw Fail("bad number");
            }
        }
    }
}
