using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Prefs
{
    /// <summary>
    /// How a blow feels to the player (src/hitfeel.js HITFEEL.effects, loadHitFeel, saveHitFeel): each effect on or off with its intensity (0..2, 1 as tuned), kept as the
    /// page keeps them (one JSON object, `{ name: { on, intensity } }`, under <see cref="PrefKeys.HitFeel"/>; the page's own key 'gladiator-hitfeel' is copied once). An
    /// effect's level is its intensity when on, else 0 (hitfeel.js `level`): the fight scales each effect by it, and an effect at 0 is not drawn at all.
    /// No engine: the menu's rows and the fight's views read the same object (a test hands a store in).
    /// </summary>
    public sealed class HitFeelSettings
    {
        /// <summary>HITFEEL.effects' names, in its order (the page's panel lists them so).</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "kick", "hitStop", "puff", "vignette", "dim", "haptic", "thump", "fov", "sparks", "trail", "screen", "frame" };

        /// <summary>The most an intensity may be (the page's slider runs 0..200%).</summary>
        public const double MostIntensity = 2;

        private readonly bool[] _on = new bool[Names.Count];
        private readonly double[] _intensity = new double[Names.Count];

        /// <summary>The page's defaults: every effect on, at intensity 1.</summary>
        public HitFeelSettings()
        {
            for (int i = 0; i < _on.Length; i++) { _on[i] = true; _intensity[i] = 1; }
        }

        private static int IndexOf(string name)
        {
            for (int i = 0; i < Names.Count; i++) if (Names[i] == name) return i;
            return -1;
        }

        private static int Must(string name)
        {
            int at = IndexOf(name);
            if (at < 0) throw new ArgumentException("no hit-feel effect '" + name + "' (hitfeel.js HITFEEL.effects)", nameof(name));
            return at;
        }

        public bool On(string name) => _on[Must(name)];

        public double Intensity(string name) => _intensity[Must(name)];

        /// <summary>hitfeel.js `level(name)`: the effect's intensity when it is on, else 0.</summary>
        public double Level(string name)
        {
            int at = Must(name);
            return _on[at] ? _intensity[at] : 0;
        }

        public void SetOn(string name, bool on) => _on[Must(name)] = on;

        /// <summary>Sets the intensity, held to 0..<see cref="MostIntensity"/> (a number that is no number is ignored).</summary>
        public void SetIntensity(string name, double intensity)
        {
            int at = Must(name);
            if (double.IsNaN(intensity) || double.IsInfinity(intensity)) return;
            _intensity[at] = Math.Max(0, Math.Min(MostIntensity, intensity));
        }

        // ---- kept

        /// <summary>
        /// hitfeel.js loadHitFeel: the kept settings over the defaults. An unknown effect, a value that is no object, an `on` that is no boolean or an intensity
        /// that is no finite number are skipped; broken JSON gives the defaults.
        /// </summary>
        public static HitFeelSettings FromJson(string json)
        {
            var settings = new HitFeelSettings();
            if (string.IsNullOrEmpty(json)) return settings;
            object kept;
            try { kept = new Reader(json).Document(); }
            catch (FormatException) { return settings; }
            if (!(kept is Dictionary<string, object> effects)) return settings;
            foreach (KeyValuePair<string, object> pair in effects)
            {
                int at = IndexOf(pair.Key);
                if (at < 0 || !(pair.Value is Dictionary<string, object> value)) continue;
                if (value.TryGetValue("on", out object on) && on is bool flag) settings._on[at] = flag;
                if (value.TryGetValue("intensity", out object intensity) && intensity is double number && !double.IsInfinity(number) && !double.IsNaN(number))
                    settings._intensity[at] = Math.Max(0, Math.Min(MostIntensity, number));
            }
            return settings;
        }

        /// <summary>hitfeel.js saveHitFeel's JSON: `{"kick":{"on":true,"intensity":1},...}` in HITFEEL.effects' order.</summary>
        public string ToJson()
        {
            var sb = new StringBuilder("{");
            for (int i = 0; i < Names.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(Names[i]).Append("\":{\"on\":").Append(_on[i] ? "true" : "false").Append(",\"intensity\":")
                    .Append(_intensity[i].ToString("R", CultureInfo.InvariantCulture)).Append('}');
            }
            return sb.Append('}').ToString();
        }

        /// <summary>The settings kept in <paramref name="store"/> (the old keys copied first), the defaults where none are.</summary>
        public static HitFeelSettings Load(IPrefsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            PrefKeys.Migrate(store);
            return store.HasKey(PrefKeys.HitFeel) ? FromJson(store.GetString(PrefKeys.HitFeel)) : new HitFeelSettings();
        }

        public void Save(IPrefsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            store.SetString(PrefKeys.HitFeel, ToJson());
        }

        public HitFeelSettings Clone() => FromJson(ToJson());

        // ---- a small JSON reader (Prefs has no engine and no JSON of its own): objects, arrays, strings, numbers, booleans and null

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) { _s = s; }

            public object Document()
            {
                object value = Value();
                Space();
                if (_i != _s.Length) throw new FormatException("trailing text");
                return value;
            }

            private void Space()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            private char Peek()
            {
                Space();
                if (_i >= _s.Length) throw new FormatException("unexpected end");
                return _s[_i];
            }

            private void Expect(char c)
            {
                if (Peek() != c) throw new FormatException("expected '" + c + "'");
                _i++;
            }

            private bool Word(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) return false;
                _i += word.Length;
                return true;
            }

            private object Value()
            {
                char c = Peek();
                if (c == '{') return Object();
                if (c == '[') return Array();
                if (c == '"') return Text();
                if (Word("true")) return true;
                if (Word("false")) return false;
                if (Word("null")) return null;
                return Number();
            }

            private Dictionary<string, object> Object()
            {
                var o = new Dictionary<string, object>();
                Expect('{');
                if (Peek() == '}') { _i++; return o; }
                while (true)
                {
                    if (Peek() != '"') throw new FormatException("expected a key");
                    string key = Text();
                    Expect(':');
                    o[key] = Value();
                    char next = Peek();
                    _i++;
                    if (next == '}') return o;
                    if (next != ',') throw new FormatException("expected ',' or '}'");
                }
            }

            private List<object> Array()
            {
                var a = new List<object>();
                Expect('[');
                if (Peek() == ']') { _i++; return a; }
                while (true)
                {
                    a.Add(Value());
                    char next = Peek();
                    _i++;
                    if (next == ']') return a;
                    if (next != ',') throw new FormatException("expected ',' or ']'");
                }
            }

            private string Text()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (_i >= _s.Length) throw new FormatException("unterminated string");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) throw new FormatException("unterminated escape");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("short \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                }
            }

            private double Number()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (_i == start || !double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                    throw new FormatException("expected a value");
                return n;
            }
        }
    }
}
