using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Viewer.Audio
{
    public enum AudioJsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>
    /// A JSON value, read whole: the sound packet the sidecar sends (0x8d: a tick's sound events and the men's state) and the cue golden. The sound
    /// log's events carry different fields by their type, and JS reads an absent field as undefined (`event.speed ?? 1.4`): JsonUtility can do
    /// neither, so this small reader keeps what is there and says what is not (<see cref="Num"/> gives NaN for an absent or null number).
    /// </summary>
    public sealed class AudioJson
    {
        public AudioJsonKind Kind;
        public double Number;
        public bool Bool;
        public string Text;
        public List<AudioJson> Items;
        public List<KeyValuePair<string, AudioJson>> Fields;

        public AudioJson this[string key]
        {
            get
            {
                if (Fields == null) return null;
                for (int i = 0; i < Fields.Count; i++) if (Fields[i].Key == key) return Fields[i].Value;
                return null;
            }
        }

        public AudioJson this[int index] => Items[index];
        public int Count => Items?.Count ?? Fields?.Count ?? 0;
        public bool IsNull => Kind == AudioJsonKind.Null;

        /// <summary>A number field, or <paramref name="absent"/> (NaN: JS's undefined, to be met by `??`) where it is missing or null.</summary>
        public double Num(string key, double absent = double.NaN)
        {
            AudioJson value = this[key];
            return value != null && value.Kind == AudioJsonKind.Number ? value.Number : absent;
        }

        /// <summary>A string field, or null.</summary>
        public string Str(string key)
        {
            AudioJson value = this[key];
            return value != null && value.Kind == AudioJsonKind.String ? value.Text : null;
        }

        /// <summary>A field as JS's truthiness reads it (`event.deflect`).</summary>
        public bool Truthy(string key)
        {
            AudioJson value = this[key];
            if (value == null) return false;
            switch (value.Kind)
            {
                case AudioJsonKind.Bool: return value.Bool;
                case AudioJsonKind.Number: return value.Number != 0 && !double.IsNaN(value.Number);
                case AudioJsonKind.String: return value.Text.Length > 0;
                case AudioJsonKind.Null: return false;
                default: return true;
            }
        }

        /// <summary>An integer field (an id), or <paramref name="absent"/>.</summary>
        public int Int(string key, int absent)
        {
            double value = Num(key);
            return double.IsNaN(value) ? absent : (int)value;
        }

        /// <summary>An object's JSON with one more field (`"key":value`, written) before its closing brace; a field alone in braces for null or empty text.</summary>
        public static string WithField(string json, string field)
        {
            if (string.IsNullOrEmpty(json)) return "{" + field + "}";
            int open = json.IndexOf('{'), close = json.LastIndexOf('}');
            if (open < 0 || close < open) return json;
            bool empty = true;
            for (int i = open + 1; i < close && empty; i++) if (!char.IsWhiteSpace(json[i])) empty = false;
            return json.Substring(0, close) + (empty ? "" : ",") + field + json.Substring(close);
        }

        public static AudioJson Parse(string text)
        {
            int at = 0;
            AudioJson value = Read(text, ref at);
            Skip(text, ref at);
            if (at != text.Length) throw new FormatException("audio json: text after the value at " + at);
            return value;
        }

        private static void Skip(string s, ref int at)
        {
            while (at < s.Length && (s[at] == ' ' || s[at] == '\n' || s[at] == '\r' || s[at] == '\t')) at++;
        }

        private static AudioJson Read(string s, ref int at)
        {
            Skip(s, ref at);
            if (at >= s.Length) throw new FormatException("audio json: unexpected end");
            char c = s[at];
            switch (c)
            {
                case '{':
                {
                    at++;
                    var node = new AudioJson { Kind = AudioJsonKind.Object, Fields = new List<KeyValuePair<string, AudioJson>>() };
                    Skip(s, ref at);
                    if (s[at] == '}') { at++; return node; }
                    for (;;)
                    {
                        Skip(s, ref at);
                        string key = ReadString(s, ref at);
                        Skip(s, ref at);
                        if (s[at] != ':') throw new FormatException("audio json: ':' expected at " + at);
                        at++;
                        node.Fields.Add(new KeyValuePair<string, AudioJson>(key, Read(s, ref at)));
                        Skip(s, ref at);
                        if (s[at] == ',') { at++; continue; }
                        if (s[at] == '}') { at++; return node; }
                        throw new FormatException("audio json: ',' or '}' expected at " + at);
                    }
                }
                case '[':
                {
                    at++;
                    var node = new AudioJson { Kind = AudioJsonKind.Array, Items = new List<AudioJson>() };
                    Skip(s, ref at);
                    if (s[at] == ']') { at++; return node; }
                    for (;;)
                    {
                        node.Items.Add(Read(s, ref at));
                        Skip(s, ref at);
                        if (s[at] == ',') { at++; continue; }
                        if (s[at] == ']') { at++; return node; }
                        throw new FormatException("audio json: ',' or ']' expected at " + at);
                    }
                }
                case '"':
                    return new AudioJson { Kind = AudioJsonKind.String, Text = ReadString(s, ref at) };
                case 't':
                    Expect(s, ref at, "true");
                    return new AudioJson { Kind = AudioJsonKind.Bool, Bool = true };
                case 'f':
                    Expect(s, ref at, "false");
                    return new AudioJson { Kind = AudioJsonKind.Bool, Bool = false };
                case 'n':
                    Expect(s, ref at, "null");
                    return new AudioJson { Kind = AudioJsonKind.Null };
                default:
                {
                    int from = at;
                    while (at < s.Length && "+-0123456789.eE".IndexOf(s[at]) >= 0) at++;
                    if (at == from) throw new FormatException("audio json: a value expected at " + at);
                    return new AudioJson { Kind = AudioJsonKind.Number, Number = double.Parse(s.Substring(from, at - from), NumberStyles.Float, CultureInfo.InvariantCulture) };
                }
            }
        }

        private static void Expect(string s, ref int at, string word)
        {
            if (string.CompareOrdinal(s, at, word, 0, word.Length) != 0) throw new FormatException("audio json: '" + word + "' expected at " + at);
            at += word.Length;
        }

        private static string ReadString(string s, ref int at)
        {
            if (s[at] != '"') throw new FormatException("audio json: a string expected at " + at);
            at++;
            int from = at;
            while (at < s.Length && s[at] != '"' && s[at] != '\\') at++;
            if (at < s.Length && s[at] == '"')
            {
                string plain = s.Substring(from, at - from);
                at++;
                return plain;
            }
            var text = new StringBuilder(s, from, at - from, at - from + 16);
            while (at < s.Length)
            {
                char c = s[at++];
                if (c == '"') return text.ToString();
                if (c != '\\') { text.Append(c); continue; }
                char e = s[at++];
                switch (e)
                {
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u': text.Append((char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); at += 4; break;
                    default: text.Append(e); break;
                }
            }
            throw new FormatException("audio json: an unterminated string");
        }
    }
}
