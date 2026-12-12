// src/i18n/words.js (slice B3-S): the game's words as the simulation's modes say them: getLang :12, pick :20, t :30 (fillVars :26) and tname
// :39, over the keys the modes ask for (WordsTables.g.cs, unity/Tools~/gen-words.mjs). The modes put these in the world (a toast's text, a
// comrade's cry, the Last Gate's share line and poster words), so they are simulation output.
//
// The language is fixed at 'en', the source's own default (words.js:10 `let langNow = 'en'`, until the page's setLang). Delegated
// 2026-12-11: the simulation keeps the source's English toasts and story text; the Chinese is the UI layer's (D40). So with 'en' in force:
// pick of `{ en, zh }` is its en (else ''), t gives the key's English filled, and tname gives a name as it is (the NAMES_ZH, kit tail and
// personal-name readings words.js:42 makes only in another language are never reached, and are not ported). The class is GameWords, not
// Words: a Game type may not share a name an engine module calls (Foundation's V8Ieee754 calls a Words method; EngineArchitectureTests).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public static class GameWords
    {
        /// <summary>getLang() (words.js:12): the language in force. The simulation's is always 'en'.</summary>
        public static string GetLang() => "en";

        /// <summary>pick(text) (words.js:20) of a string (or null/undefined: ''): the string as it is.</summary>
        public static string Pick(string text) => text ?? "";

        /// <summary>pick({ en, zh }) (words.js:20): `(langNow !== 'en' && text[langNow]) || text.en || ''`; with 'en' in force, en where it is not empty.</summary>
        public static string Pick(string en, string zh) => string.IsNullOrEmpty(en) ? "" : en;

        /// <summary>tname(english) (words.js:39) of a name the data keeps in English: with 'en' in force, the name as it is ('' for none).</summary>
        public static string TName(string english) => english ?? "";

        /// <summary>tname({ en, zh }) (words.js:40): a word the data gives in both languages, picked.</summary>
        public static string TName(string en, string zh) => Pick(en, zh);

        /// <summary>t(key) (words.js:30) with no vars: the key's text as it is. A key outside WordsTables throws (NotTaken).</summary>
        public static string T(string key) => WordsTables.English(key) ?? throw NotTaken(key);

        /// <summary>
        /// t(key, vars) (words.js:30): the key's text with each `{name}` the vars hold filled by String(value) (fillVars :26, `/\{(\w+)\}/g`
        /// left to right; a name the vars lack is left as written). A value is a string, a number (written as JS writes it), a bool, null or
        /// JsValue.Undefined. A key outside WordsTables throws (NotTaken).
        /// </summary>
        public static string T(string key, params (string Name, object Value)[] vars)
        {
            string template = WordsTables.English(key) ?? throw NotTaken(key);
            return FillVars(template, vars);
        }

        /// <summary>
        /// A key outside WordsTables (the 35 gen-words.mjs takes from the modes' t calls): the source gives UI's text for it, or the key
        /// itself where UI has none (words.js:30 `const entry = UI[key]; if (!entry) return key;`); neither is ported, so it is refused (the
        /// lead, 2026-12-12), never answered with the key.
        /// </summary>
        private static NotPortedException NotTaken(string key) =>
            new NotPortedException("i18n/words.js:30 t('" + key + "'): a key unity/Tools~/gen-words.mjs did not take from the modes (Game/Words/WordsTables.g.cs)");

        /// <summary>fillVars(template, vars) (words.js:26): `template.replace(/\{(\w+)\}/g, ...)` as a scan (JS's \w: [A-Za-z0-9_]).</summary>
        private static string FillVars(string template, (string Name, object Value)[] vars)
        {
            if (vars == null) return template;
            string text = "";
            int at = 0;
            while (at < template.Length)
            {
                if (template[at] == '{')
                {
                    int end = at + 1;
                    while (end < template.Length && WordChar(template[end])) end++;
                    if (end > at + 1 && end < template.Length && template[end] == '}')
                    {
                        string name = template.Substring(at + 1, end - at - 1);
                        int found = -1;
                        for (int v = 0; v < vars.Length; v++) if (vars[v].Name == name) found = v;
                        // (`name in vars ? String(vars[name]) : whole`: an object's last write of a name is the one it holds.)
                        text += found >= 0 ? JsString(vars[found].Value) : template.Substring(at, end - at + 1);
                        at = end + 1;
                        continue;
                    }
                }
                text += template[at];
                at++;
            }
            return text;
        }

        private static bool WordChar(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';

        /// <summary>String(value) of a word's var.</summary>
        private static string JsString(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string s: return s;
                case double d: return Js.NumberToString(d);
                case int i: return Js.NumberToString(i);
                case bool b: return b ? "true" : "false";
                case JsValue j when j.Kind == JsKind.Undefined: return "undefined";
                default: throw new System.ArgumentException("GameWords.T: a var of a kind words.js is never given: " + value.GetType().Name);
            }
        }
    }
}
