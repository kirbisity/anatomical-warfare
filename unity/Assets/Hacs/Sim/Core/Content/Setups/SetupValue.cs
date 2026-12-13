// A JSON value as JS holds one (null, boolean, number, string, array, plain object), for the saved setups' codes (src/savedsetups.js): a code's
// text is JSON.stringify of such a value, so to read and write the web's codes byte for byte the value keeps what JS keeps: an object's keys in
// for-in order (integer-like keys first, ascending, then insertion order; OrderedMap's jsObjectKeys), numbers as doubles printed as JS prints
// them (JsJson), the last of a repeated key winning in the first one's place (JSON.parse).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public enum SetupKind { Null, Bool, Number, Text, Array, Object }

    /// <summary>A JSON value (immutable by convention once made; Clone for a copy, as structuredClone).</summary>
    public sealed class SetupValue
    {
        public readonly SetupKind Kind;
        public readonly bool Flag;
        public readonly double Num;
        public readonly string Str;
        /// <summary>The elements of an array.</summary>
        public readonly List<SetupValue> Items;
        /// <summary>The members of an object, as a JS object holds them.</summary>
        public readonly OrderedMap<string, SetupValue> Members;

        private SetupValue(SetupKind kind, bool flag, double num, string str, List<SetupValue> items, OrderedMap<string, SetupValue> members)
        {
            Kind = kind;
            Flag = flag;
            Num = num;
            Str = str;
            Items = items;
            Members = members;
        }

        public static SetupValue Null => new SetupValue(SetupKind.Null, false, 0, null, null, null);
        public static SetupValue True => new SetupValue(SetupKind.Bool, true, 0, null, null, null);
        public static SetupValue False => new SetupValue(SetupKind.Bool, false, 0, null, null, null);

        public static SetupValue Of(bool value) => value ? True : False;
        public static SetupValue Of(double value) => new SetupValue(SetupKind.Number, false, value, null, null, null);
        public static SetupValue Of(string value) => value == null ? Null : new SetupValue(SetupKind.Text, false, 0, value, null, null);
        public static SetupValue NewArray() => new SetupValue(SetupKind.Array, false, 0, null, new List<SetupValue>(), null);
        public static SetupValue NewObject() => new SetupValue(SetupKind.Object, false, 0, null, null, new OrderedMap<string, SetupValue>(true));

        public bool IsNull => Kind == SetupKind.Null;
        public bool IsNumber => Kind == SetupKind.Number;
        public bool IsText => Kind == SetupKind.Text;
        public bool IsArray => Kind == SetupKind.Array;
        /// <summary>savedsetups.js isPlain: an object that is not an array (and not null).</summary>
        public bool IsPlain => Kind == SetupKind.Object;

        /// <summary>JS truthiness of the value.</summary>
        public bool Truthy
        {
            get
            {
                switch (Kind)
                {
                    case SetupKind.Null: return false;
                    case SetupKind.Bool: return Flag;
                    case SetupKind.Number: return Num != 0 && !double.IsNaN(Num);
                    case SetupKind.Text: return Str.Length > 0;
                    default: return true;
                }
            }
        }

        /// <summary>Sets a member of an object (an existing key keeps its place); returns this.</summary>
        public SetupValue Set(string key, SetupValue value)
        {
            Members[key] = value;
            return this;
        }

        public SetupValue Set(string key, string value) => Set(key, Of(value));
        public SetupValue Set(string key, double value) => Set(key, Of(value));
        public SetupValue Set(string key, bool value) => Set(key, Of(value));

        /// <summary>Adds an element to an array; returns this.</summary>
        public SetupValue Add(SetupValue value)
        {
            Items.Add(value);
            return this;
        }

        /// <summary>The member of an object, or null (JS undefined) where it has none or this is no object.</summary>
        public SetupValue Get(string key) => Kind == SetupKind.Object && Members.TryGetValue(key, out SetupValue value) ? value : null;

        /// <summary>The member's text, or null where it is missing or not a string.</summary>
        public string TextOf(string key)
        {
            SetupValue value = Get(key);
            return value != null && value.IsText ? value.Str : null;
        }

        /// <summary>A deep copy (structuredClone).</summary>
        public SetupValue Clone()
        {
            switch (Kind)
            {
                case SetupKind.Array:
                {
                    SetupValue copy = NewArray();
                    for (int i = 0; i < Items.Count; i++) copy.Items.Add(Items[i].Clone());
                    return copy;
                }
                case SetupKind.Object:
                {
                    SetupValue copy = NewObject();
                    foreach (KeyValuePair<string, SetupValue> member in Members) copy.Members[member.Key] = member.Value.Clone(); // js-for-of
                    return copy;
                }
                default: return this;
            }
        }

        /// <summary>JSON.stringify(value).</summary>
        public string Stringify()
        {
            var json = new JsJson();
            Write(json);
            return json.Text;
        }

        public void Write(JsJson json)
        {
            switch (Kind)
            {
                case SetupKind.Null: json.Null(); break;
                case SetupKind.Bool: json.Bool(Flag); break;
                case SetupKind.Number: json.Number(Num); break;
                case SetupKind.Text: json.String(Str); break;
                case SetupKind.Array:
                    json.OpenArray();
                    for (int i = 0; i < Items.Count; i++) Items[i].Write(json);
                    json.CloseArray();
                    break;
                default:
                    json.Open();
                    foreach (KeyValuePair<string, SetupValue> member in Members) // js-for-of
                    {
                        json.Key(member.Key);
                        member.Value.Write(json);
                    }
                    json.Close();
                    break;
            }
        }

        /// <summary>JSON.parse(text); a FormatException where the text is not JSON (or nests past 512 levels, where JS's own stack would give out).</summary>
        public static SetupValue Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var reader = new JsonReader(text);
            reader.Space();
            SetupValue value = reader.Read(0);
            reader.Space();
            if (!reader.End) throw reader.Fail("trailing text");
            return value;
        }

        private sealed class JsonReader
        {
            private readonly string _s;
            private int _i;

            public JsonReader(string s) { _s = s; }

            public bool End => _i >= _s.Length;

            public FormatException Fail(string why) => new FormatException("JSON: " + why + " at " + _i);

            // JSON's whitespace: space, tab, line feed, carriage return, nothing else.
            public void Space()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++;
            }

            private bool Peek(char c) => _i < _s.Length && _s[_i] == c;

            private void Word(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Fail("expected " + word);
                _i += word.Length;
            }

            public SetupValue Read(int depth)
            {
                if (depth > 512) throw Fail("too deep");
                if (End) throw Fail("unexpected end");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return Of(ReadString());
                    case 't': Word("true"); return True;
                    case 'f': Word("false"); return False;
                    case 'n': Word("null"); return Null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Of(ReadNumber());
                        throw Fail("unexpected '" + c + "'");
                }
            }

            private SetupValue ReadObject(int depth)
            {
                SetupValue obj = NewObject();
                _i++;
                Space();
                if (Peek('}')) { _i++; return obj; }
                while (true)
                {
                    Space();
                    if (!Peek('"')) throw Fail("expected a key");
                    string key = ReadString();
                    Space();
                    if (!Peek(':')) throw Fail("expected ':'");
                    _i++;
                    Space();
                    obj.Members[key] = Read(depth + 1);
                    Space();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek('}')) { _i++; return obj; }
                    throw Fail("expected ',' or '}'");
                }
            }

            private SetupValue ReadArray(int depth)
            {
                SetupValue array = NewArray();
                _i++;
                Space();
                if (Peek(']')) { _i++; return array; }
                while (true)
                {
                    Space();
                    array.Items.Add(Read(depth + 1));
                    Space();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek(']')) { _i++; return array; }
                    throw Fail("expected ',' or ']'");
                }
            }

            private string ReadString()
            {
                _i++;
                var sb = new List<char>();
                while (true)
                {
                    if (End) throw Fail("unterminated string");
                    char c = _s[_i++];
                    if (c == '"') return new string(sb.ToArray());
                    if (c < ' ') throw Fail("raw control character in a string");
                    if (c != '\\') { sb.Add(c); continue; }
                    if (End) throw Fail("unterminated escape");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Add('"'); break;
                        case '\\': sb.Add('\\'); break;
                        case '/': sb.Add('/'); break;
                        case 'b': sb.Add('\b'); break;
                        case 'f': sb.Add('\f'); break;
                        case 'n': sb.Add('\n'); break;
                        case 'r': sb.Add('\r'); break;
                        case 't': sb.Add('\t'); break;
                        case 'u':
                        {
                            if (_i + 4 > _s.Length) throw Fail("short \\u escape");
                            int code = 0;
                            for (int k = 0; k < 4; k++, _i++)
                            {
                                int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(_s[_i]));
                                if (digit < 0) throw Fail("bad \\u escape");
                                code = code * 16 + digit;
                            }
                            sb.Add((char)code);
                            break;
                        }
                        default: throw Fail("bad escape \\" + e);
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _i;
                if (Peek('-')) _i++;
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
