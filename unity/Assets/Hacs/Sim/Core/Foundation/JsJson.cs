using System.Text;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// JSON.stringify's text, written as the JS writes it (the engine director's review 1, F5: moved here from slice B2's producer, where the
    /// live packets first needed it): numbers as JS prints them (Js.NumberToString; NaN and the infinities `null`, -0 `0`), strings escaped as
    /// well-formed JSON.stringify escapes them (`"` `\` and \b \f \n \r \t by name, every other control character and a lone surrogate as a
    /// lower-case \u escape, everything else as it is). A writer of values in order: Open/Close an object, OpenArray/CloseArray an array, Key a
    /// member's key, then its value; the commas are its own. Proved against JSON.stringify by its golden (Tests/JsJsonTests.cs).
    /// </summary>
    public sealed class JsJson
    {
        private readonly StringBuilder _text = new StringBuilder();
        private bool _first = true;
        private bool _afterKey;

        /// <summary>The comma before a value or a key, unless it is the first in its container or the value of the key just written.</summary>
        private void Before()
        {
            if (_afterKey)
            {
                _afterKey = false;
                return;
            }
            if (!_first) _text.Append(',');
            _first = false;
        }

        public JsJson Open()
        {
            Before();
            _text.Append('{');
            _first = true;
            return this;
        }

        public JsJson Close()
        {
            _text.Append('}');
            _first = false;
            return this;
        }

        public JsJson OpenArray()
        {
            Before();
            _text.Append('[');
            _first = true;
            return this;
        }

        public JsJson CloseArray()
        {
            _text.Append(']');
            _first = false;
            return this;
        }

        /// <summary>A member's key (its value is written next).</summary>
        public JsJson Key(string key)
        {
            Before();
            Quote(_text, key);
            _text.Append(':');
            _afterKey = true;
            return this;
        }

        /// <summary>A string value (null: `null`).</summary>
        public JsJson String(string value)
        {
            Before();
            if (value == null) _text.Append("null");
            else Quote(_text, value);
            return this;
        }

        public JsJson Number(double value)
        {
            Before();
            _text.Append(NumberText(value));
            return this;
        }

        public JsJson Bool(bool value)
        {
            Before();
            _text.Append(value ? "true" : "false");
            return this;
        }

        public JsJson Null()
        {
            Before();
            _text.Append("null");
            return this;
        }

        // ---- a member in one call ----

        public JsJson Value(string key, string value) => Key(key).String(value);

        public JsJson Value(string key, bool value) => Key(key).Bool(value);

        public JsJson Value(string key, double value) => Key(key).Number(value);

        public JsJson Null(string key) => Key(key).Null();

        public JsJson Value(string key, double[] values)
        {
            Key(key).OpenArray();
            for (int i = 0; i < values.Length; i++) Number(values[i]);
            return CloseArray();
        }

        /// <summary>A key whose value is an object written next (Open's members, then Close).</summary>
        public JsJson Object(string key) => Key(key).Open();

        /// <summary>A value already written as JSON (a fragment this writer made before, kept whole): its comma, then the text as it is.</summary>
        public JsJson Raw(string json)
        {
            Before();
            _text.Append(json);
            _first = false;
            return this;
        }

        /// <summary>The JSON text written.</summary>
        public string Text => _text.ToString();

        /// <summary>The text let go, for another to be written in its room.</summary>
        public JsJson Clear()
        {
            _text.Clear();
            _first = true;
            _afterKey = false;
            return this;
        }

        /// <summary>The text's characters laid in <paramref name="into"/> (made longer where it is too short); how many.</summary>
        public int CopyTo(ref char[] into)
        {
            int length = _text.Length;
            if (into == null || into.Length < length) into = new char[length * 2];
            _text.CopyTo(0, into, 0, length);
            return length;
        }

        /// <summary>A number as JSON.stringify writes it: Number::toString, NaN and the infinities as null.</summary>
        public static string NumberText(double value) => double.IsNaN(value) || double.IsInfinity(value) ? "null" : Js.NumberToString(value);

        /// <summary>JSON.stringify of a string: the quotes and the escapes (see the class).</summary>
        public static string Quoted(string value)
        {
            var text = new StringBuilder(value.Length + 2);
            Quote(text, value);
            return text.ToString();
        }

        private static void Quote(StringBuilder text, string value)
        {
            text.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': text.Append("\\\""); continue;
                    case '\\': text.Append("\\\\"); continue;
                    case '\b': text.Append("\\b"); continue;
                    case '\f': text.Append("\\f"); continue;
                    case '\n': text.Append("\\n"); continue;
                    case '\r': text.Append("\\r"); continue;
                    case '\t': text.Append("\\t"); continue;
                }
                bool lone = char.IsHighSurrogate(c) ? !(i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) : char.IsLowSurrogate(c) && !(i > 0 && char.IsHighSurrogate(value[i - 1]));
                if (c < 0x20 || lone) text.Append("\\u").Append(Hex(c >> 12)).Append(Hex(c >> 8)).Append(Hex(c >> 4)).Append(Hex(c));
                else text.Append(c);
            }
            text.Append('"');
        }

        /// <summary>A lower-case hex digit of n's low four bits.</summary>
        private static char Hex(int n) => "0123456789abcdef"[n & 15];
    }
}
