using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// JSON text read into the <see cref="DressValue"/> tree the dress record uses (so the page's tables and the golden's look and paint objects
    /// are one kind of value, key order kept). Numbers are doubles parsed as the JS parses them; a string 'Infinity' or 'NaN' stays a string.
    /// </summary>
    public static class PaintJson
    {
        public static DressValue Parse(string text)
        {
            int at = 0;
            DressValue value = Value(text, ref at);
            Skip(text, ref at);
            if (at != text.Length) throw new InvalidDataException("JSON: text after the value at " + at);
            return value;
        }

        private static void Skip(string s, ref int at)
        {
            while (at < s.Length && (s[at] == ' ' || s[at] == '\n' || s[at] == '\r' || s[at] == '\t')) at++;
        }

        private static DressValue Value(string s, ref int at)
        {
            Skip(s, ref at);
            if (at >= s.Length) throw new InvalidDataException("JSON: the text ends early");
            char c = s[at];
            if (c == '{')
            {
                at++;
                var keys = new List<string>();
                var items = new List<DressValue>();
                Skip(s, ref at);
                if (s[at] == '}') at++;
                else
                {
                    while (true)
                    {
                        Skip(s, ref at);
                        keys.Add(Text(s, ref at));
                        Skip(s, ref at);
                        if (s[at++] != ':') throw new InvalidDataException("JSON: a colon is missing at " + at);
                        items.Add(Value(s, ref at));
                        Skip(s, ref at);
                        char d = s[at++];
                        if (d == '}') break;
                        if (d != ',') throw new InvalidDataException("JSON: a comma is missing at " + at);
                    }
                }
                return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
            }
            if (c == '[')
            {
                at++;
                var items = new List<DressValue>();
                Skip(s, ref at);
                if (s[at] == ']') at++;
                else
                {
                    while (true)
                    {
                        items.Add(Value(s, ref at));
                        Skip(s, ref at);
                        char d = s[at++];
                        if (d == ']') break;
                        if (d != ',') throw new InvalidDataException("JSON: a comma is missing at " + at);
                    }
                }
                return new DressValue(DressKind.Array) { Items = items.ToArray() };
            }
            if (c == '"') return new DressValue(DressKind.String) { Text = Text(s, ref at) };
            if (string.CompareOrdinal(s, at, "null", 0, 4) == 0) { at += 4; return DressValue.Null; }
            if (string.CompareOrdinal(s, at, "true", 0, 4) == 0) { at += 4; return new DressValue(DressKind.True); }
            if (string.CompareOrdinal(s, at, "false", 0, 5) == 0) { at += 5; return new DressValue(DressKind.False); }
            int start = at;
            while (at < s.Length && (char.IsDigit(s[at]) || s[at] == '-' || s[at] == '+' || s[at] == '.' || s[at] == 'e' || s[at] == 'E')) at++;
            if (at == start) throw new InvalidDataException("JSON: unexpected " + c + " at " + at);
            return new DressValue(DressKind.Number) { Number = double.Parse(s.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture) };
        }

        private static string Text(string s, ref int at)
        {
            if (s[at++] != '"') throw new InvalidDataException("JSON: a string is expected at " + at);
            var b = new StringBuilder();
            while (s[at] != '"')
            {
                char c = s[at++];
                if (c != '\\') { b.Append(c); continue; }
                char e = s[at++];
                switch (e)
                {
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); at += 4; break;
                    default: b.Append(e); break;
                }
            }
            at++;
            return b.ToString();
        }
    }

    /// <summary>
    /// The page's paint tables (detailmaps.js's and clothwear.js's): the lofted armour's one copy of the tables, Resources/hacs-loftdata.bytes
    /// (unity/Tools~/gen-loftdata.mjs; <see cref="LoftData"/>), which the build reads too.
    /// </summary>
    internal static class PaintTables
    {
        internal static DressValue Table(string name) => LoftData.Shared.Tables.Get(name);
    }
}
