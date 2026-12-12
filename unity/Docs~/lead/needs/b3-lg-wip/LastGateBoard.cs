// src/lastgate.js (slice B3-LG), line for line: the best runs (:810 LAST_GATE_BOARD's board: lastGateCompare :816, lastGateRank :821,
// lastGateBoardKey :829, createLastGateBoard :840) and the run's words (lastGateShareText :878, lastGatePosterWords :888, lastGateFoeName
// :902; lastGateClock is LastGateFns'). No DOM here, as in the source: the board keeps its runs in a storage given it (`getItem`,
// `setItem`: a localStorage, or anything with those; null or one that throws: a board that lasts as long as its object).
// A run on the board is a JS object, as JSON.parse gives it back (a run saved in the waves' days keeps its `waves`): an OrderedMap<string,
// JsValue> of JS object keys, written back as JSON.stringify writes it (JsJson). The words are GameWords' (the language fixed at 'en').
// localeCompare (the board's dates, squad.js's labels) is ICU's root collation as V8 gives it with no locale named (en): LastGateCollate below.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>What the board asks of a storage (a localStorage's two calls). Either may throw (a sandboxed page): the board keeps on without it.</summary>
    public interface ILastGateStorage
    {
        /// <summary>The text kept under <paramref name="key"/>, or null.</summary>
        string GetItem(string key);

        void SetItem(string key, string value);
    }

    /// <summary>lastGateRank's `{ runs, rank }`: the board with the run in it, and where it stands (null: not on it).</summary>
    public sealed class LastGateRanked
    {
        public List<OrderedMap<string, JsValue>> Runs;
        public double? Rank;
    }

    /// <summary>lastGatePosterWords' `{ over, held, fell, by, name, title, mark }`.</summary>
    public sealed class LastGatePoster
    {
        public string Over, Held, Fell, By, Name, Title, Mark;
    }

    /// <summary>The board's functions of plain values, and the run's words.</summary>
    public static class LastGateBoardFns
    {
        /// <summary>
        /// lastGateCompare(a, b) (lastgate.js:816): better first: more kills, then longer lasted, then earlier (`String(date)` by localeCompare).
        /// Any other field (a run's `waves`) is read past.
        /// </summary>
        public static double Compare(OrderedMap<string, JsValue> a, OrderedMap<string, JsValue> b) =>
            Or(Or(ToNumber(Get(b, "kills")) - ToNumber(Get(a, "kills")), ToNumber(Get(b, "seconds")) - ToNumber(Get(a, "seconds"))),
                LastGateCollate.LocaleCompare(JsString(Get(a, "date")), JsString(Get(b, "date"))));

        /// <summary>lastGateRank(runs, entry, keep) (lastgate.js:821): the board with this run in it, best first, `keep` long; and its place (by identity).</summary>
        public static LastGateRanked Rank(LastGateTables lg, IReadOnlyList<OrderedMap<string, JsValue>> runs, OrderedMap<string, JsValue> entry, double keep = double.NaN)
        {
            if (double.IsNaN(keep)) keep = lg.LastGateBoard.Keep;
            var all = new List<OrderedMap<string, JsValue>>(runs) { entry };
            Js.StableSort(all, Compare);
            List<OrderedMap<string, JsValue>> kept = Slice(all, keep);
            int at = kept.IndexOf(entry);
            return new LastGateRanked { Runs = kept, Rank = at < 0 ? (double?)null : at + 1 };
        }

        /// <summary>lastGateBoardKey(mode) (lastgate.js:829): a level's board's key in storage.</summary>
        public static string BoardKey(LastGateTables lg, string mode) => lg.LastGateBoard.Key + "/" + (mode != null && lg.LastGateModes.ContainsKey(mode) ? mode : "samurai");

        /// <summary>`all.slice(0, keep)`.</summary>
        internal static List<OrderedMap<string, JsValue>> Slice(List<OrderedMap<string, JsValue>> all, double keep)
        {
            // (slice's end: ToIntegerOrInfinity, a negative counted from the end.)
            double end = double.IsNaN(keep) ? 0 : keep < 0 ? Js.Max(0, all.Count + Math.Ceiling(keep)) : Js.Min(all.Count, Math.Floor(keep));
            return all.GetRange(0, (int)end);
        }

        // ---- the words (lastgate.js:878-905) --------------------------------------------------------------------------------------------------

        /// <summary>lastGateShareText(result) (lastgate.js:878): "Last Stand Squad as the Samurai: 57 rebels cut down (21 by my hand), 3:42. HACS".</summary>
        public static string ShareText(LastGateTables lg, LastGateResult result)
        {
            LastGateMode mode = LastGateFns.LgMode(lg, result.Hero);
            string foes = result.Kills == 1 ? mode.Foe : mode.Foes;
            return GameWords.T("squad.shareLine", ("title", GameWords.TName(lg.LastGate.Title)), ("label", GameWords.TName(mode.Label)), ("kills", result.Kills),
                ("foes", GameWords.TName(foes)), ("felled", GameWords.TName(mode.Felled)), ("mine", result.HeroKills ?? 0), ("clock", LastGateFns.LastGateClock(result.Seconds)));
        }

        /// <summary>
        /// lastGatePosterWords(result, name = null) (lastgate.js:888): the line over the time, the time the squad lasted, the foes it felled ("57
        /// FELL"), the hero's own ("21 BY HIS HAND"), the hero's name and what he is ("THE SAMURAI · ŌDACHI"), and the mark.
        /// </summary>
        public static LastGatePoster PosterWords(LastGateTables lg, LastGateResult result, string name = null)
        {
            LastGateMode mode = LastGateFns.LgMode(lg, result.Hero);
            return new LastGatePoster
            {
                Over = GameWords.T("squad.poster.over"),
                Held = LastGateFns.LastGateClock(result.Seconds),
                Fell = GameWords.T("squad.poster.fell", ("n", result.Kills)),
                By = GameWords.T("squad.poster.by", ("mine", result.HeroKills ?? 0)),
                Name = JsUpper(GameWords.TName(name ?? mode.Label)),
                Title = GameWords.T("squad.poster.title", ("label", JsUpper(GameWords.TName(mode.Label))), ("weapon", JsUpper(GameWords.TName(mode.Weapon)))),
                Mark = "HACS · " + JsUpper(GameWords.TName(lg.LastGate.Title)),
            };
        }

        /// <summary>lastGateFoeName(kind) (lastgate.js:902): a ladder rung's name (or the androids' `android`); null for none.</summary>
        public static string FoeName(string kind) => string.IsNullOrEmpty(kind) ? null : GameWords.T("squad.foe." + kind);

        /// <summary>
        /// String.prototype.toUpperCase: the full case mapping. Invariant upper casing is the simple one, which differs only where a letter
        /// becomes more than one: ß (SS) is the one the game's words hold; the others (SpecialCasing.txt's) are refused, not guessed.
        /// </summary>
        public static string JsUpper(string text)
        {
            string upper = "";
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == 'ß') upper += "SS";
                else if (Expands(c)) throw new NotPortedException("String.prototype.toUpperCase of U+" + Hex(c) + " (a letter that becomes more than one: SpecialCasing.txt)");
                else upper += char.ToUpperInvariant(c);
            }
            return upper;
        }

        /// <summary>A UTF-16 unit as four hex digits.</summary>
        private static string Hex(char c)
        {
            const string digits = "0123456789ABCDEF";
            return "" + digits[(c >> 12) & 15] + digits[(c >> 8) & 15] + digits[(c >> 4) & 15] + digits[c & 15];
        }

        /// <summary>SpecialCasing.txt's unconditional upper cases of more than one letter, ß aside.</summary>
        private static bool Expands(char c) =>
            c == 'ŉ' || c == 'ǰ' || c == 'ΐ' || c == 'ΰ' || c == 'և' || (c >= 'ẖ' && c <= 'ẚ') || (c >= 'ὐ' && c <= 'ῼ')
            || (c >= 'ᾀ' && c <= 'ᾯ') || (c >= 'ﬀ' && c <= 'ﬆ') || (c >= 'ﬓ' && c <= 'ﬗ');

        // ---- JS values of a board (JSON.parse's, JSON.stringify's) ---------------------------------------------------------------------------

        /// <summary>`record[key]`: undefined where it lacks the key.</summary>
        internal static JsValue Get(OrderedMap<string, JsValue> record, string key) => record != null && record.TryGetValue(key, out JsValue value) ? value : JsValue.Undefined;

        /// <summary>`a || b` of numbers: a where it is truthy (neither 0 nor NaN), else b.</summary>
        private static double Or(double a, double b) => a != 0 && !double.IsNaN(a) ? a : b;

        /// <summary>ToNumber of a JS value (the `-` operator's).</summary>
        internal static double ToNumber(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Number: return value.Number;
                case JsKind.Undefined: return double.NaN;
                case JsKind.Null: return 0;
                case JsKind.Bool: return value.Bool ? 1 : 0;
                case JsKind.String: return Js.ToNumber(value.Text);
                default: return double.NaN; // (an object's ToPrimitive: '[object Object]' or an array's join, NaN for every board the source writes)
            }
        }

        /// <summary>`String(value)`.</summary>
        internal static string JsString(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Number: return Js.NumberToString(value.Number);
                case JsKind.String: return value.Text;
                case JsKind.Undefined: return "undefined";
                case JsKind.Null: return "null";
                case JsKind.Bool: return value.Bool ? "true" : "false";
                case JsKind.Object when value.Object is OrderedMap<string, JsValue>: return "[object Object]";
                case JsKind.Object when value.Object is List<JsValue> items:
                    string joined = "";
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (i > 0) joined += ",";
                        if (!items[i].IsNullish) joined += JsString(items[i]);
                    }
                    return joined;
                default: throw new NotPortedException("String(value) of a " + value.Kind + " on a Last Gate board");
            }
        }

        /// <summary>JSON.parse(text) as JS values (objects as JS object keys, arrays as lists). Text that is not JSON throws, as JSON.parse does.</summary>
        internal static JsValue ParseJson(string text, string file) => FromData(Data.ParseJson(text, file));

        private static JsValue FromData(DataNode node)
        {
            if (node.IsNull) return JsValue.Null;
            if (node.IsBool) return JsValue.Of(node.Bool());
            if (node.IsNumber) return JsValue.Of(node.Number());
            if (node.IsString) return JsValue.Of(node.Text());
            if (node.IsArray)
            {
                var items = new List<JsValue>(node.Count);
                for (int i = 0; i < node.Count; i++) items.Add(FromData(node[i]));
                return JsValue.OfObject(items);
            }
            var record = new OrderedMap<string, JsValue>(jsObjectKeys: true);
            foreach (KeyValuePair<string, DataNode> member in node.Members) record[member.Key] = FromData(member.Value); // js-for-of (JSON.parse's keys, in order)
            return JsValue.OfObject(record);
        }

        /// <summary>JSON.stringify(value) of a board's runs: objects' undefined members left out, an array's written null.</summary>
        internal static string Stringify(JsValue value)
        {
            var json = new JsJson();
            Write(json, value, false);
            return json.Text;
        }

        private static void Write(JsJson json, JsValue value, bool inArray)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: json.Null(); return;
                case JsKind.Bool: json.Bool(value.Bool); return;
                case JsKind.Number: json.Number(value.Number); return;
                case JsKind.String: json.String(value.Text); return;
                case JsKind.Object when value.Object is List<JsValue> items:
                    json.OpenArray();
                    for (int i = 0; i < items.Count; i++) Write(json, items[i], true);
                    json.CloseArray();
                    return;
                case JsKind.Object when value.Object is OrderedMap<string, JsValue> record:
                    json.Open();
                    foreach (KeyValuePair<string, JsValue> member in record) // js-for-of (JSON.stringify's keys: the object's own, in its order)
                    {
                        if (member.Value.Kind == JsKind.Undefined || member.Value.Kind == JsKind.Function) continue;
                        json.Key(member.Key);
                        Write(json, member.Value, false);
                    }
                    json.Close();
                    return;
                default: throw new NotPortedException("JSON.stringify of a " + value.Kind + " on a Last Gate board");
            }
        }
    }

    /// <summary>
    /// createLastGateBoard(storage, { today }) (lastgate.js:840): the boards kept in `storage`, one for each level. List(mode): its runs best first;
    /// Best(mode): the first or null; Add(run): a run put on its level's board (`run.hero`, the level), its place said. `today()` dates a run that
    /// comes without its own date (the page's clock; null where none is given).
    /// </summary>
    public sealed class LastGateBoard
    {
        private readonly LastGateTables _lg;
        private readonly ILastGateStorage _storage;
        private readonly Func<JsValue> _today;
        private readonly OrderedMap<string, List<OrderedMap<string, JsValue>>> _memory = new OrderedMap<string, List<OrderedMap<string, JsValue>>>();

        public LastGateBoard(LastGateTables lg, ILastGateStorage storage, Func<JsValue> today = null)
        {
            _lg = lg;
            _storage = storage;
            _today = today ?? (() => JsValue.Null);
        }

        /// <summary>`read(mode)`: the level's runs kept (those with a finite kills and seconds); storage that throws or holds rubbish: the memory's.</summary>
        private List<OrderedMap<string, JsValue>> Read(string mode)
        {
            string key = LastGateBoardFns.BoardKey(_lg, mode);
            try
            {
                string raw = _storage?.GetItem(key);
                JsValue runs;
                if (!string.IsNullOrEmpty(raw)) runs = LastGateBoardFns.ParseJson(raw, key);
                else runs = _memory.TryGetValue(key, out List<OrderedMap<string, JsValue>> held) ? JsValue.OfObject(ListOf(held)) : JsValue.OfObject(new List<JsValue>());
                var kept = new List<OrderedMap<string, JsValue>>();
                if (!(runs.Kind == JsKind.Object && runs.Object is List<JsValue> items)) return kept;
                for (int i = 0; i < items.Count; i++)
                {
                    // `run && Number.isFinite(run.kills) && Number.isFinite(run.seconds)` (a run not an object has neither).
                    if (!(items[i].Kind == JsKind.Object && items[i].Object is OrderedMap<string, JsValue> run)) continue;
                    if (Finite(LastGateBoardFns.Get(run, "kills")) && Finite(LastGateBoardFns.Get(run, "seconds"))) kept.Add(run);
                }
                return kept;
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                return _memory.TryGetValue(key, out List<OrderedMap<string, JsValue>> held) ? new List<OrderedMap<string, JsValue>>(held) : new List<OrderedMap<string, JsValue>>();
            }
        }

        private static List<JsValue> ListOf(List<OrderedMap<string, JsValue>> runs)
        {
            var items = new List<JsValue>(runs.Count);
            for (int i = 0; i < runs.Count; i++) items.Add(JsValue.OfObject(runs[i]));
            return items;
        }

        /// <summary>Number.isFinite.</summary>
        private static bool Finite(JsValue value) => value.Kind == JsKind.Number && !double.IsNaN(value.Number) && !double.IsInfinity(value.Number);

        /// <summary>`list(mode = 'samurai')`: the level's runs, best first, LAST_GATE_BOARD.keep long.</summary>
        public List<OrderedMap<string, JsValue>> List(string mode = "samurai")
        {
            List<OrderedMap<string, JsValue>> runs = Read(mode);
            Js.StableSort(runs, LastGateBoardFns.Compare);
            return LastGateBoardFns.Slice(runs, _lg.LastGateBoard.Keep);
        }

        /// <summary>`best(mode = 'samurai')`: the level's first, or null.</summary>
        public OrderedMap<string, JsValue> Best(string mode = "samurai")
        {
            List<OrderedMap<string, JsValue>> runs = List(mode);
            return runs.Count > 0 ? runs[0] : null;
        }

        /// <summary>`add(run)`: the run (its hero, kills, heroKills, seconds, toughest, squad, date) put on its level's board, and its place.</summary>
        public LastGateRanked Add(OrderedMap<string, JsValue> run)
        {
            JsValue hero = LastGateBoardFns.Get(run, "hero");
            // (`run.hero in LAST_GATE_MODES`: the key as a string.)
            string named = LastGateBoardFns.JsString(hero);
            string mode = _lg.LastGateModes.ContainsKey(named) ? named : "samurai";
            JsValue heroKills = LastGateBoardFns.Get(run, "heroKills");
            JsValue toughest = LastGateBoardFns.Get(run, "toughest");
            JsValue squad = LastGateBoardFns.Get(run, "squad");
            JsValue date = LastGateBoardFns.Get(run, "date");
            var entry = new OrderedMap<string, JsValue>(jsObjectKeys: true)
            {
                ["hero"] = JsValue.Of(mode),
                ["kills"] = LastGateBoardFns.Get(run, "kills"),
                ["heroKills"] = heroKills.IsNullish ? JsValue.Of(0) : heroKills,
                ["seconds"] = LastGateBoardFns.Get(run, "seconds"),
                ["toughest"] = toughest.IsNullish ? JsValue.Null : toughest,
                ["squad"] = squad.IsNullish ? JsValue.Null : squad,
                ["date"] = date.IsNullish ? _today() : date,
            };
            LastGateRanked ranked = LastGateBoardFns.Rank(_lg, Read(mode), entry);
            string key = LastGateBoardFns.BoardKey(_lg, mode);
            _memory[key] = ranked.Runs;
            try
            {
                _storage?.SetItem(key, LastGateBoardFns.Stringify(JsValue.OfObject(ListOf(ranked.Runs))));
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                // (Storage denied or full: the board lasts as long as the page.)
            }
            return ranked;
        }
    }

    /// <summary>
    /// String.prototype.localeCompare with no locale named, as V8's ICU gives it (the root collation, en's): three levels, the first difference
    /// deciding. Primary: the characters' base weights, punctuation not ignored (CLDR root: the spaces, then the common punctuation and symbols in
    /// root's order, then any other, then the digits by value, then the letters by their base letter, case and accents aside); secondary: the
    /// accents (none before any); tertiary: the case (lower before upper). Equal at all three: 0. Characters past what the game's text holds
    /// (letters with no decomposition beyond ASCII, the expansions and contractions beyond ß) are weighed by code point after the Latin letters.
    /// </summary>
    public static class LastGateCollate
    {
        /// <summary>CLDR root's order of the common punctuation and symbols, after the spaces and before the digits.</summary>
        private const string Marks = "_-,;:!?.'\"()[]{}@*/\\&#%`^+<=>|~$";

        private struct Element
        {
            public long Primary;
            public string Accents;
            public int Case;
        }

        /// <summary>`a.localeCompare(b)`: -1, 0 or 1.</summary>
        public static int LocaleCompare(string a, string b)
        {
            List<Element> x = Elements(a);
            List<Element> y = Elements(b);
            int n = x.Count < y.Count ? x.Count : y.Count;
            for (int i = 0; i < n; i++) if (x[i].Primary != y[i].Primary) return x[i].Primary < y[i].Primary ? -1 : 1;
            if (x.Count != y.Count) return x.Count < y.Count ? -1 : 1;
            for (int i = 0; i < n; i++)
            {
                int accents = string.CompareOrdinal(x[i].Accents, y[i].Accents);
                if (accents != 0) return accents < 0 ? -1 : 1;
            }
            for (int i = 0; i < n; i++) if (x[i].Case != y[i].Case) return x[i].Case < y[i].Case ? -1 : 1;
            return 0;
        }

        private static List<Element> Elements(string text)
        {
            string decomposed = text.Normalize(NormalizationForm.FormD);
            var elements = new List<Element>(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
                if ((category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.EnclosingMark || category == UnicodeCategory.SpacingCombiningMark) && elements.Count > 0)
                {
                    // An accent: the letter before it weighed again at the second level.
                    Element last = elements[elements.Count - 1];
                    last.Accents += c;
                    elements[elements.Count - 1] = last;
                    continue;
                }
                if (c == 'ß')
                {
                    // ß: ss at the first level, after it at the third.
                    elements.Add(new Element { Primary = Letter('s'), Accents = "", Case = 2 });
                    elements.Add(new Element { Primary = Letter('s'), Accents = "", Case = 2 });
                    continue;
                }
                long primary;
                int caseOf = 0;
                if (char.IsWhiteSpace(c)) primary = (1L << 32) + c;
                else if (Marks.IndexOf(c) >= 0) primary = (2L << 32) + Marks.IndexOf(c);
                else if (c >= '0' && c <= '9') primary = (4L << 32) + (c - '0');
                else if (char.IsLetter(c))
                {
                    primary = Letter(char.ToLowerInvariant(c));
                    caseOf = char.IsUpper(c) ? 1 : 0;
                }
                else if (char.IsDigit(c)) primary = (4L << 32) + (long)CharUnicodeInfo.GetNumericValue(c);
                else primary = (3L << 32) + c;
                elements.Add(new Element { Primary = primary, Accents = "", Case = caseOf });
            }
            return elements;
        }

        private static long Letter(char lower) => (5L << 32) + lower;
    }
}
