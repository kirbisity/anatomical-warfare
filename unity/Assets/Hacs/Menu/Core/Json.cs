using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>
    /// A small JSON reader (rejects malformed text with FormatException; no number-grammar or duplicate-key checks) (System.Text.Json is not in Unity 6 without packages). Values come back as
    /// Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool or null.
    /// </summary>
    internal static class Json
    {
        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var reader = new Reader(text);
            reader.SkipSpace();
            object value = reader.Value();
            reader.SkipSpace();
            if (!reader.End) throw reader.Fail("trailing text");
            return value;
        }

        public static Dictionary<string, object> Object(object value, string what) =>
            value as Dictionary<string, object> ?? throw new FormatException(what + " is not a JSON object");

        public static List<object> Array(object value, string what) =>
            value as List<object> ?? throw new FormatException(what + " is not a JSON array");

        public static string String(object value, string what) =>
            value as string ?? throw new FormatException(what + " is not a JSON string");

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

            public object Value()
            {
                if (End) throw Fail("unexpected end");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Literal("true"); return true;
                    case 'f': Literal("false"); return false;
                    case 'n': Literal("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                        throw Fail("unexpected '" + c + "'");
                }
            }

            private void Literal(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw Fail("expected " + word);
                _i += word.Length;
            }

            private bool Peek(char c) => _i < _s.Length && _s[_i] == c;

            private Dictionary<string, object> ReadObject()
            {
                var map = new Dictionary<string, object>();
                _i++;
                SkipSpace();
                if (Peek('}')) { _i++; return map; }
                while (true)
                {
                    SkipSpace();
                    if (!Peek('"')) throw Fail("expected a key");
                    string key = ReadString();
                    SkipSpace();
                    if (!Peek(':')) throw Fail("expected ':'");
                    _i++;
                    SkipSpace();
                    map[key] = Value();
                    SkipSpace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek('}')) { _i++; return map; }
                    throw Fail("expected ',' or '}'");
                }
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                _i++;
                SkipSpace();
                if (Peek(']')) { _i++; return list; }
                while (true)
                {
                    SkipSpace();
                    list.Add(Value());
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
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Fail("bad escape \\" + e);
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _i;
                if (Peek('-')) _i++;
                while (_i < _s.Length && "0123456789.eE+-".IndexOf(_s[_i]) >= 0) _i++;
                try
                {
                    return JsNumber.Parse(_s.Substring(start, _i - start));   // not double.Parse: see JsNumber
                }
                catch (FormatException)
                {
                    throw Fail("bad number");
                }
            }
        }
    }
}
