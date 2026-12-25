using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Hacs.Menu
{
    /// <summary>
    /// The UI strings and proper names in the language in force: t(), tname(), setLang() of src/i18n.js and src/i18n/words.js.
    /// Not ported: tname()'s personalName() fallback (a soldier's name built from parts; no menu text uses it) and tlist().
    /// </summary>
    public sealed class Strings
    {
        private readonly Dictionary<string, Localized> _ui;
        private readonly Dictionary<string, string> _names;
        private readonly List<KeyValuePair<string, string>> _nameList;
        private Dictionary<string, string> _kitTails;

        private Strings(Dictionary<string, Localized> ui, List<KeyValuePair<string, string>> names, Lang lang)
        {
            _ui = ui;
            _nameList = names;
            _names = new Dictionary<string, string>();
            foreach (var pair in names) _names[pair.Key] = pair.Value;
            Lang = lang;
        }

        public Lang Lang { get; private set; }

        public event Action LangChanged;

        public static Strings FromJson(string uiJson, string namesJson, Lang lang)
        {
            var ui = new Dictionary<string, Localized>();
            foreach (var pair in Json.Object(Json.Parse(uiJson), "ui-strings"))
            {
                var entry = Json.Object(pair.Value, "ui-strings." + pair.Key);
                entry.TryGetValue("en", out object en);
                entry.TryGetValue("zh", out object zh);
                ui[pair.Key] = new Localized(en as string, zh as string);
            }

            var names = new List<KeyValuePair<string, string>>();
            foreach (var pair in Json.Object(Json.Parse(namesJson), "names"))
                names.Add(new KeyValuePair<string, string>(pair.Key, Json.String(pair.Value, "names." + pair.Key)));

            return new Strings(ui, names, lang);
        }

        /// <summary>Switch language; LangChanged fires only when it changed (i18n.js setLang).</summary>
        public void SetLang(Lang lang)
        {
            if (lang == Lang) return;
            Lang = lang;
            LangChanged?.Invoke();
        }

        /// <summary>A UI string by key, its {placeholders} filled from vars; an unknown key comes back as the key.</summary>
        public string T(string key, IReadOnlyDictionary<string, string> vars = null)
        {
            if (key == null || !_ui.TryGetValue(key, out Localized entry)) return key;
            // U+2605 is in no bundled menu font (only Noto Serif SC, not the text face): shown as an empty box. U+2022 is in all of them, so a star in a string is a bullet here.
            return Fill(entry.Pick(Lang), vars).Replace('\u2605', '\u2022');
        }

        /// <summary>Every UI string's key, and whether it has words of its own in a language (what the tests hold the tables to).</summary>
        public IEnumerable<string> Keys => _ui.Keys;
        public bool Has(string key, Lang lang) => _ui.TryGetValue(key, out Localized entry) && !string.IsNullOrEmpty(lang == Lang.Zh ? entry.Zh : entry.En);

        private static readonly Regex About = new Regex(@"\bc\.\s*"), Before = new Regex(@"(\d+)\s*BC\b"), After = new Regex(@"\bAD\s*(\d+)");

        /// <summary>A period's years kept English in the data ("c. 1400-1480", "105 BC-AD 404"), in the language in force.</summary>
        public string Years(string english)
        {
            if (string.IsNullOrEmpty(english) || Lang == Lang.En) return english ?? "";
            if (_names.TryGetValue(english, out string zh)) return zh;
            return After.Replace(Before.Replace(About.Replace(english, "约"), "公元前$1年"), "公元$1年");
        }

        /// <summary>A line of names joined by dots ("Long sword · mail, surcoat and great helm"), each put in the language in force.</summary>
        public string NameLine(string english)
        {
            if (string.IsNullOrEmpty(english) || Lang == Lang.En) return english ?? "";
            string[] parts = english.Split(new[] { " · " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = Name(parts[i]);
            return string.Join(" · ", parts);
        }

        /// <summary>A proper name kept English in the data, in the language in force; the English itself when there is no Chinese.</summary>
        public string Name(Localized english) => english.Pick(Lang); // tname()'s object branch: a word given in both languages is picked as it is

        public string Name(string english)
        {
            if (english == null) return "";
            if (Lang == Lang.En) return english;
            if (_names.TryGetValue(english, out string zh)) return zh;
            // (a rank and its arms, "Archer · Longbow": each part by itself; the custom battle's units stood in English)
            return KitTail(english) ?? NameParts.Chinese(english) ?? (english.Contains(" · ") ? NameLine(english) : english);
        }

        // A {name} whose name is in vars is replaced, one not in vars stays as written (words.js fillVars; \w is ASCII word characters).
        private static string Fill(string template, IReadOnlyDictionary<string, string> vars)
        {
            if (vars == null) return template;
            var sb = new StringBuilder(template.Length);
            for (int i = 0; i < template.Length; i++)
            {
                if (template[i] == '{')
                {
                    int end = i + 1;
                    while (end < template.Length && IsWord(template[end])) end++;
                    if (end > i + 1 && end < template.Length && template[end] == '}')
                    {
                        string name = template.Substring(i + 1, end - i - 1);
                        if (vars.TryGetValue(name, out string value))
                        {
                            sb.Append(value);
                            i = end;
                            continue;
                        }
                    }
                }
                sb.Append(template[i]);
            }
            return sb.ToString();
        }

        private static bool IsWord(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';

        // A kit's name past its dash ('Knights Templar — mail, surcoat and great helm' -> 'mail, surcoat and great helm'),
        // in Chinese the same way, built once on first need (words.js kitTail).
        private string KitTail(string english)
        {
            if (_kitTails == null)
            {
                _kitTails = new Dictionary<string, string>();
                foreach (var pair in _nameList)
                {
                    if (pair.Key.Contains(" — ") && pair.Value.Contains("——"))
                        _kitTails[Last(pair.Key, " — ")] = Last(pair.Value, "——");
                }
            }
            return _kitTails.TryGetValue(english, out string tail) ? tail : null;
        }

        private static string Last(string text, string separator) => text.Substring(text.LastIndexOf(separator, StringComparison.Ordinal) + separator.Length);
    }
}
