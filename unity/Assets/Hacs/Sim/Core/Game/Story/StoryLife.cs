// src/story/life.js (slice B3-S1), line for line: one Ming conscript's life, 1587-1621, as its state and nothing else. The life is the source's
// plain object (a JSON document: storySave writes it whole), held as one here (StoryJs: keys in their order, a key holding undefined kept), so
// a save, a retry's checkpoint and a card's `when` see it as the source's do. Every draw of the man and his comrades is the source's
// (seededRandom over the life's seed, cast.js mingSoldier and varyCharacter in CastMakers, body.js normaliseInputs, aging.js greyedHair).
// The language: the story's text is both languages, as the source's data (StoryChaptersTables); storyText reads 'en' unless told
// otherwise, and nothing in the sim tells it otherwise (the language shown is the page's: PARITY, B3-S1). storyLanguage and
// storySetLanguage are ported for the page, over a storage (IStoryStorage) as localStorage.
// Where the source reads a key of undefined or null it throws a TypeError, and so does this (StoryTypeError).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A browser's localStorage, as storyLoad, storySave and storyLanguage use it (any of these may throw: a page denied its storage).</summary>
    public interface IStoryStorage
    {
        /// <summary>The text kept under the key, or null.</summary>
        string GetItem(string key);

        void SetItem(string key, string value);

        void RemoveItem(string key);
    }

    /// <summary>storyChoose's `{ fatal, choice }`: the choice's `fatal` (or null) and the choice (null for no such choice).</summary>
    public sealed class StoryChoice
    {
        public readonly JsValue Fatal;
        public readonly JsValue Choice;

        public StoryChoice(JsValue fatal, JsValue choice)
        {
            Fatal = fatal;
            Choice = choice;
        }
    }

    /// <summary>storyLuck's `{ odds, share, percent, never, text }`.</summary>
    public sealed class StoryLuck
    {
        public readonly double Odds;
        public readonly double Share;
        public readonly double Percent;
        public readonly bool Never;
        /// <summary>storyLuckText's `{ zh, en, odds: { zh, en }, rank: { zh, en } }`.</summary>
        public readonly JsValue Text;

        public StoryLuck(double odds, double share, double percent, bool never, JsValue text)
        {
            Odds = odds;
            Share = share;
            Percent = percent;
            Never = never;
            Text = text;
        }
    }

    /// <summary>life.js: the life's state and what is done to it.</summary>
    public sealed class StoryLife
    {
        private readonly Tables _t;
        private readonly CastMakers _cast;
        private readonly StoryRanks _ranks;
        private readonly JsValue _story;

        /// <summary>The engine's tables (body.js PRESETS, aging.js), the cast's makers, and the story's tables and ladder.</summary>
        public StoryLife(Tables t, CastMakers cast, StoryChaptersTables tables, StoryRanks ranks)
        {
            _t = t;
            _cast = cast;
            _ranks = ranks;
            _story = tables.Story;
        }

        /// <summary>life.js:26 STORY.</summary>
        public JsValue Story => _story;

        public StoryRanks Ranks => _ranks;

        private JsValue S(string key) => StoryJs.Get(_story, key);

        /// <summary>STORY.kit[scope].</summary>
        private JsValue KitOfScope(JsValue scope) => StoryJs.Get(S("kit"), StoryJs.ToStr(scope));

        /// <summary>life.js:118 STORY_GLOBAL: the fields of a life that belong to the player, not to the man.</summary>
        private static bool IsGlobal(string key) => key == "attempts" || key == "lives" || key == "record";

        /// <summary>life.js:49 ageIn(born, year): `Math.max(16, Math.round(year - born))`.</summary>
        private static double AgeIn(JsValue born, JsValue year) => Js.Max(16, Js.Round(StoryJs.ToNumber(year) - StoryJs.ToNumber(born)));

        /// <summary>`clone(value)`: structuredClone, undefined for undefined.</summary>
        private static JsValue Clone(JsValue value) => value.Kind == JsKind.Undefined ? JsValue.Undefined : StoryJs.Clone(value);

        /// <summary>`PRESETS[key]` (a key converted to its string; undefined for none: null).</summary>
        private BodyInputs PresetOf(JsValue key) => _t.Body.Presets.TryGetValue(StoryJs.ToStr(key), out BodyInputs preset) ? preset : null;

        /// <summary>`inputs.name = value` on a man's inputs.</summary>
        private static void SetName(BodyInputs inputs, JsValue value)
        {
            if (value.Kind == JsKind.Undefined)
            {
                inputs.Name = null;
                inputs.SetKey("name", true);
                return;
            }
            inputs.Name = value.Kind == JsKind.String ? value.Text : value.Kind == JsKind.Null ? null : throw new NotSupportedException("StoryLife: a name that is not a string");
            inputs.SetKey("name");
        }

        /// <summary>`inputs.look.hairColor = greyedHair(natural, inputs.age)` (the look a fresh object of normaliseInputs's, so a new one in its place).</summary>
        private void Grey(BodyInputs inputs, JsValue natural)
        {
            if (natural.Kind != JsKind.String) throw new NotSupportedException("StoryLife: a natural hair colour that is not a string");
            inputs.Look = BodyLook.JsWith(inputs.Look, ("hairColor", Aging.GreyedHair(_t, natural.Text, inputs.Age ?? double.NaN)));
        }

        /// <summary>`inputs.outfit = { ...inputs.outfit, kind }`.</summary>
        private static void Dress(BodyInputs inputs, string kind)
        {
            inputs.Outfit = inputs.Outfit == null ? BodyOutfit.JsLiteral(("kind", kind)) : BodyOutfit.JsWith(inputs.Outfit, ("kind", kind));
            inputs.SetKey("outfit");
        }

        // ---- life.js:52 storyHeroBase, :59 storyComradeInputs, :67 storyHash ------------------------------------------------------------------

        /// <summary>The hero's body as made when the life begins: a southern garrison spearman, from the life's seed.</summary>
        private BodyInputs HeroBase(double seed, JsValue preset)
        {
            Rng random = Rng.Seeded(seed);
            string style = PresetOf(preset)?.Style ?? S("style").Text;
            BodyInputs inputs = _cast.MingSoldier(random, style, "garrison", S("people").Text);
            BodyOutfit outfit = BodyOutfit.JsLiteral(("kind", KitOfScope(JsValue.Of("soldier")).Text), ("design", 0.0));
            return _cast.Normalise(_cast.With(inputs, ("name", StoryJs.Get(S("name"), "en").Text), ("outfit", outfit)));
        }

        /// <summary>A comrade's body (a COMRADES entry): its `preset` a PRESETS key (varied by his seed) or inputs of his own.</summary>
        private BodyInputs ComradeInputs(JsValue entry, double seed)
        {
            Rng random = Rng.Seeded(seed);
            JsValue given = StoryJs.Get(entry, "preset");
            bool named = given.Kind == JsKind.String;
            BodyInputs preset = named ? PresetOf(given) : StoryJs.Truthy(given) ? StoryJs.InputsOf(given) : null;
            BodyInputs b = preset != null
                ? (named ? _cast.VaryCharacter(preset, random, "male") : Bodies.NormaliseInputs(_t, BodyInputsClone.Of(preset)))
                : _cast.MingSoldier(random, "spear", "garrison", S("people").Text);
            JsValue name = StoryJs.Coalesce(StoryJs.Opt(StoryJs.Get(entry, "name"), "en"), JsValue.Of(b.Name));
            BodyInputs his = _cast.With(b, ("sex", "male"), ("name", name.Kind == JsKind.String ? name.Text : b.Name));
            return _cast.Normalise(his);
        }

        /// <summary>life.js:67 storyHash(text): FNV-1a over the first code unit of each code point, a uint32.</summary>
        public static uint Hash(string text)
        {
            uint hash = 2166136261;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                hash = unchecked((hash ^ c) * 16777619u);
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
            }
            return hash;
        }

        // ---- life.js:77 storyNewLife -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A new life. `previous`: the life before (its deaths, lives and record carried on); `seed` makes the man (null: a new man each life);
        /// `family`: the FAMILY entries (undefined: none), `hero`: STORY_HERO or null.
        /// </summary>
        public JsValue NewLife(JsValue previous = default, double? seed = null, JsValue family = default, JsValue hero = default)
        {
            if (family.Kind == JsKind.Undefined) family = StoryJs.Obj();
            JsValue lives = StoryJs.Plus(StoryJs.Coalesce(StoryJs.Opt(previous, "lives"), JsValue.Of(0)), JsValue.Of(1));
            double heroSeed = seed ?? (Js.ToInt32(Hash("hero:" + StoryJs.ToStr(lives))) ^ Js.ToInt32(StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(previous, "record"), "length"), JsValue.Of(0)))));
            BodyInputs inputs = HeroBase(heroSeed, StoryJs.Opt(hero, "preset"));
            JsValue name = StoryJs.Coalesce(Clone(StoryJs.Opt(hero, "name")), Clone(S("name")));
            SetName(inputs, StoryJs.Get(name, "en"));
            JsValue born = StoryJs.Coalesce(StoryJs.Opt(hero, "born"), S("born"));
            var kin = StoryJs.Obj();
            if (family.IsNullish) throw new StoryTypeError("Cannot convert undefined or null to object");
            List<string> who = StoryJs.Keys(family);
            for (int i = 0; i < who.Count; i++)
            {
                JsValue entry = StoryJs.Get(family, who[i]);
                if (!StoryJs.Less(StoryJs.Coalesce(StoryJs.Get(entry, "born"), JsValue.Of(double.NegativeInfinity)), born)) continue;
                JsValue member = StoryJs.Spread(Clone(entry));
                StoryJs.Set(member, "alive", JsValue.True);
                StoryJs.Set(member, "diedAt", JsValue.Null);
                StoryJs.Set(kin, who[i], member);
            }
            return StoryJs.Obj(
                ("version", S("version")),
                ("seed", JsValue.Of(heroSeed)),
                ("hero", StoryJs.Obj(("name", name), ("born", born), ("inputs", StoryJs.Of(inputs)), ("natural", JsValue.Of(inputs.Look?.HairColor)))),
                ("chapter", JsValue.Of(0)),
                ("year", JsValue.Null),
                ("rank", JsValue.Of("soldier")),
                ("grade", JsValue.Of("bing")),
                ("merit", JsValue.Of(0)),
                ("meritThis", JsValue.Of(0)),
                ("withheld", JsValue.Of(0)),
                ("promotions", StoryJs.Arr()),
                ("place", JsValue.Of("front")),
                ("kit", KitOfScope(JsValue.Of("soldier"))),
                ("comrades", StoryJs.Arr()),
                ("family", kin),
                ("flags", StoryJs.Obj()),
                ("passed", StoryJs.Arr()),
                ("interludes", StoryJs.Arr()),
                ("heads", JsValue.Of(0)),
                ("attempts", StoryJs.Coalesce(Clone(StoryJs.Opt(previous, "attempts")), StoryJs.Obj())),
                ("lives", lives),
                ("record", StoryJs.Coalesce(Clone(StoryJs.Opt(previous, "record")), StoryJs.Arr())),
                ("dead", JsValue.Null),
                ("checkpoint", JsValue.Null));
        }

        /// <summary>life.js:121 storySnapshot(life): the man as he is, without the player's fields or the checkpoint.</summary>
        private static JsValue Snapshot(JsValue life)
        {
            var snapshot = StoryJs.Obj();
            List<string> keys = StoryJs.Keys(life);
            for (int i = 0; i < keys.Count; i++) if (!IsGlobal(keys[i]) && keys[i] != "checkpoint") StoryJs.Set(snapshot, keys[i], Clone(StoryJs.Get(life, keys[i])));
            return snapshot;
        }

        // ---- life.js:128 storyHeroInputs, :138 storyComradeFighter -------------------------------------------------------------------------

        /// <summary>
        /// The hero's fighter inputs in a year (null: `life.year ?? life.hero.born + 19`): his age then, his hair greying with it, his grade's kit.
        /// </summary>
        public BodyInputs HeroInputs(JsValue life, double? year = null)
        {
            JsValue hero = StoryJs.Get(life, "hero");
            JsValue at = year.HasValue ? JsValue.Of(year.Value) : StoryJs.Coalesce(StoryJs.Get(life, "year"), StoryJs.Plus(StoryJs.Get(hero, "born"), JsValue.Of(19)));
            BodyInputs inputs = Bodies.NormaliseInputs(_t, CloneInputs(StoryJs.Get(hero, "inputs")));
            inputs.Age = AgeIn(StoryJs.Get(hero, "born"), at);
            inputs.SetKey("age");
            SetName(inputs, StoryJs.Get(StoryJs.Get(hero, "name"), "en"));
            JsValue natural = StoryJs.Get(hero, "natural");
            if (StoryJs.Truthy(natural) && inputs.Look != null) Grey(inputs, natural);
            Dress(inputs, _ranks.KitOf(life));
            return Bodies.NormaliseInputs(_t, inputs);
        }

        /// <summary>A comrade's fighter inputs in a year: his age then, greying, his command's kit.</summary>
        public BodyInputs ComradeFighter(JsValue comrade, double year)
        {
            BodyInputs inputs = Bodies.NormaliseInputs(_t, CloneInputs(StoryJs.Get(comrade, "inputs")));
            inputs.Age = AgeIn(StoryJs.Get(comrade, "born"), JsValue.Of(year));
            inputs.SetKey("age");
            JsValue natural = StoryJs.Get(comrade, "natural");
            if (StoryJs.Truthy(natural) && inputs.Look != null) Grey(inputs, natural);
            JsValue kit = StoryJs.Coalesce(StoryJs.Coalesce(KitOfScope(StoryJs.Get(comrade, "rank")), JsValue.Of(inputs.Outfit?.Kind)), KitOfScope(JsValue.Of("soldier")));
            Dress(inputs, kit.Text);
            return Bodies.NormaliseInputs(_t, inputs);
        }

        /// <summary>`clone(inputs)` of a man's inputs: a deep copy (a loaded save's plain object read as inputs is already one).</summary>
        private static BodyInputs CloneInputs(JsValue inputs)
        {
            if (inputs.Kind == JsKind.Object && inputs.Object is BodyInputs held) return BodyInputsClone.Of(held);
            return StoryJs.InputsOf(inputs);
        }

        // ---- life.js:150 storyEnterChapter ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Into a chapter: its year, his age, the comrades who join him by then (COMRADES `joins` &lt;= the chapter's n), his kit, and the checkpoint a
        /// retry goes back to. `comrades`: the COMRADES entries (undefined: none).
        /// </summary>
        public JsValue EnterChapter(JsValue life, JsValue chapter, JsValue comrades = default)
        {
            if (comrades.Kind == JsKind.Undefined) comrades = StoryJs.Arr();
            JsValue n = StoryJs.Get(chapter, "n");
            StoryJs.Set(life, "chapter", n);
            StoryJs.Set(life, "year", StoryJs.Get(chapter, "year"));
            // (A save from before the ladder: its grade from its rank.)
            StoryJs.Set(life, "grade", JsValue.Of(_ranks.GradeOf(life)));
            if (StoryJs.Get(life, "merit").IsNullish) StoryJs.Set(life, "merit", JsValue.Of(0));
            if (StoryJs.Get(life, "withheld").IsNullish) StoryJs.Set(life, "withheld", JsValue.Of(0));
            if (StoryJs.Get(life, "promotions").IsNullish) StoryJs.Set(life, "promotions", StoryJs.Arr());
            StoryJs.Set(life, "meritThis", JsValue.Of(0));
            StoryJs.Set(life, "kit", JsValue.Of(_ranks.KitOf(life)));
            JsValue attempts = StoryJs.Get(life, "attempts");
            string at = StoryJs.ToStr(n);
            if (StoryJs.Get(attempts, at).IsNullish) StoryJs.Set(attempts, at, JsValue.Of(1));
            List<JsValue> entries = Items(comrades);
            JsValue mine = StoryJs.Get(life, "comrades");
            List<JsValue> men = Items(mine);
            for (int e = 0; e < entries.Count; e++)
            {
                JsValue entry = entries[e];
                if (StoryJs.More(StoryJs.Coalesce(StoryJs.Get(entry, "joins"), JsValue.Of(1)), n) || Some(men, entry)) continue;
                BodyInputs inputs = ComradeInputs(entry, Hash(StoryJs.ToStr(StoryJs.Get(life, "seed")) + ":" + StoryJs.ToStr(StoryJs.Get(entry, "id"))));
                JsValue id = StoryJs.Get(entry, "id");
                JsValue name = StoryJs.Coalesce(Clone(StoryJs.Get(entry, "name")), StoryJs.Obj(("zh", id), ("en", id)));
                JsValue born = StoryJs.Coalesce(StoryJs.Get(entry, "born"), StoryJs.Minus(StoryJs.Get(chapter, "year"), JsValue.Of(inputs.Age ?? 22)));
                men.Add(StoryJs.Obj(
                    ("id", id),
                    ("name", name),
                    ("inputs", StoryJs.Of(inputs)),
                    ("natural", JsValue.Of(inputs.Look?.HairColor)),
                    ("joins", StoryJs.Coalesce(StoryJs.Get(entry, "joins"), JsValue.Of(1))),
                    ("born", born),
                    ("rank", StoryJs.Coalesce(StoryJs.Get(entry, "rank"), JsValue.Of("soldier"))),
                    ("alive", JsValue.True),
                    ("bond", StoryJs.Coalesce(StoryJs.Get(entry, "bond"), JsValue.Of(0))),
                    ("diedAt", JsValue.Null)));
            }
            // A comrade still living rises as his entry says (`rises`: [{ chapter, rank }]).
            for (int c = 0; c < men.Count; c++)
            {
                JsValue comrade = men[c];
                JsValue entry = Find(entries, StoryJs.Get(comrade, "id"));
                List<JsValue> rises = Items(StoryJs.Coalesce(StoryJs.Opt(entry, "rises"), StoryJs.Arr()));
                for (int r = 0; r < rises.Count; r++)
                {
                    JsValue rise = rises[r];
                    if (StoryJs.Truthy(StoryJs.Get(comrade, "alive")) && StoryJs.AtMost(StoryJs.Get(rise, "chapter"), n) && StoryJs.Includes(S("ranks"), StoryJs.Get(rise, "rank")))
                        StoryJs.Set(comrade, "rank", StoryJs.Get(rise, "rank"));
                }
            }
            StoryJs.Set(life, "checkpoint", Snapshot(life));
            return life;
        }

        /// <summary>An array's items (a TypeError where the source iterates or calls an array method on what is not one).</summary>
        private static List<JsValue> Items(JsValue array)
        {
            List<JsValue> items = StoryJs.ListOf(array);
            if (items == null) throw new StoryTypeError(StoryJs.ToStr(array) + " is not iterable");
            return items;
        }

        /// <summary>`men.some((comrade) => comrade.id === entry.id)`.</summary>
        private static bool Some(List<JsValue> men, JsValue entry)
        {
            for (int i = 0; i < men.Count; i++) if (StoryJs.Same(StoryJs.Get(men[i], "id"), StoryJs.Get(entry, "id"))) return true;
            return false;
        }

        /// <summary>`list.find((each) => each.id === id)` (undefined for none).</summary>
        private static JsValue Find(List<JsValue> list, JsValue id)
        {
            for (int i = 0; i < list.Count; i++) if (StoryJs.Same(StoryJs.Get(list[i], "id"), id)) return list[i];
            return JsValue.Undefined;
        }

        // ---- life.js:179 storyPerson ------------------------------------------------------------------------------------------------------

        /// <summary>A comrade by id, or a family member by name (`{ id, ...family[who] }`), or null.</summary>
        public JsValue Person(JsValue life, JsValue id)
        {
            JsValue comrade = Find(Items(StoryJs.Get(life, "comrades")), id);
            if (!comrade.IsNullish) return comrade;
            JsValue kin = StoryJs.Get(StoryJs.Get(life, "family"), StoryJs.ToStr(id));
            if (!StoryJs.Truthy(kin)) return JsValue.Null;
            JsValue person = StoryJs.Obj(("id", id));
            return StoryJs.Assign(person, kin);
        }

        // ---- life.js:187 storySetRank -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// His rank set (a STORY_RANKS id, or a command scope: its lowest rank, unless he already holds that scope), his command and kit with it. A
        /// rise is a promotion (`how`: 'merit' | 'vacancy' | 'bought' | 'given'): written down, his books cleared.
        /// </summary>
        public JsValue SetRank(JsValue life, JsValue id, JsValue how = default)
        {
            if (how.Kind == JsKind.Undefined) how = JsValue.Of("given");
            StoryRank rank = _ranks.RankOf(id);
            if (rank == null && StoryJs.Includes(S("ranks"), id))
            {
                StoryRank held = _ranks.RankOf(StoryJs.Get(life, "grade"));
                rank = held != null && StoryJs.Same(id, held.Scope) ? held : _ranks.RankOfScope(id);
            }
            if (rank == null) return life;
            int was = _ranks.RankIndex(_ranks.GradeOf(life));
            StoryJs.Set(life, "grade", JsValue.Of(rank.Id));
            StoryJs.Set(life, "rank", JsValue.Of(rank.Scope));
            StoryJs.Set(life, "kit", JsValue.Of(rank.Kit));
            if (_ranks.RankIndex(rank.Id) > was)
            {
                var promotions = new List<JsValue>(Items(StoryJs.Coalesce(StoryJs.Get(life, "promotions"), StoryJs.Arr())));
                promotions.Add(StoryJs.Obj(("chapter", StoryJs.Get(life, "chapter")), ("rank", JsValue.Of(rank.Id)), ("how", how)));
                StoryJs.Set(life, "promotions", StoryJs.Arr(promotions));
                StoryJs.Set(life, "merit", JsValue.Of(0));
            }
            return life;
        }

        // ---- life.js:202 storyCreditBattle, :213 storyWithholdMerit ---------------------------------------------------------------------------

        /// <summary>A battle's merit onto his books (ranks.js storyBattleMerit): this chapter's, and the running count since his last promotion.</summary>
        public double CreditBattle(JsValue life, JsValue outcome)
        {
            double merit = _ranks.BattleMerit(outcome);
            StoryJs.Set(life, "meritThis", StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(life, "meritThis"), JsValue.Of(0)), JsValue.Of(merit)));
            StoryJs.Set(life, "merit", StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(life, "merit"), JsValue.Of(0)), JsValue.Of(merit)));
            return merit;
        }

        /// <summary>Merit kept back from him: this chapter's off his books, counted as withheld; `all`, everything on them (冒功). Returns what was taken.</summary>
        public JsValue WithholdMerit(JsValue life, bool all = false)
        {
            JsValue merit = StoryJs.Coalesce(StoryJs.Get(life, "merit"), JsValue.Of(0));
            JsValue taken = all ? merit : JsValue.Of(Js.Min(StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Get(life, "meritThis"), JsValue.Of(0))), StoryJs.ToNumber(merit)));
            StoryJs.Set(life, "merit", StoryJs.Minus(StoryJs.Coalesce(StoryJs.Get(life, "merit"), JsValue.Of(0)), taken));
            StoryJs.Set(life, "withheld", StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(life, "withheld"), JsValue.Of(0)), taken));
            StoryJs.Set(life, "meritThis", JsValue.Of(0));
            return taken;
        }

        // ---- life.js:226 storyApplyEffects, :257 storyChoose ------------------------------------------------------------------------------------

        /// <summary>
        /// A choice's effects (data: { rank?, promoted?, merit?, place?, flags?, bond?, family?, dies?, comrades? }) applied to the life; unknown keys
        /// and anything that is not an object left alone. Undefined: `{}`.
        /// </summary>
        public JsValue ApplyEffects(JsValue life, JsValue effects = default)
        {
            if (effects.Kind == JsKind.Undefined) effects = StoryJs.Obj();
            if (!StoryJs.IsObject(effects)) return life;
            JsValue rank = StoryJs.Get(effects, "rank");
            if (rank.Kind == JsKind.String) SetRank(life, rank, StoryJs.Coalesce(StoryJs.Get(effects, "promoted"), JsValue.Of("given")));
            JsValue merit = StoryJs.Get(effects, "merit");
            if (StoryJs.Same(merit, "withhold") || StoryJs.Same(merit, "taken")) WithholdMerit(life, StoryJs.Same(merit, "taken"));
            else if (StoryJs.IsFinite(merit)) StoryJs.Set(life, "merit", JsValue.Of(Js.Max(0, StoryJs.ToNumber(StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(life, "merit"), JsValue.Of(0)), merit)))));
            JsValue place = StoryJs.Get(effects, "place");
            if (place.Kind == JsKind.String) StoryJs.Set(life, "place", place);
            JsValue flags = StoryJs.Get(effects, "flags");
            if (StoryJs.IsObject(flags)) StoryJs.Assign(StoryJs.Get(life, "flags"), Clone(flags));
            JsValue bond = StoryJs.Get(effects, "bond");
            if (StoryJs.IsObject(bond))
            {
                List<string> ids = StoryJs.Keys(bond);
                for (int i = 0; i < ids.Count; i++)
                {
                    JsValue change = StoryJs.Get(bond, ids[i]);
                    JsValue comrade = Find(Items(StoryJs.Get(life, "comrades")), JsValue.Of(ids[i]));
                    if (StoryJs.Truthy(comrade) && StoryJs.IsFinite(change)) StoryJs.Set(comrade, "bond", StoryJs.Plus(StoryJs.Get(comrade, "bond"), change));
                }
            }
            JsValue family = StoryJs.Get(effects, "family");
            if (StoryJs.IsObject(family))
            {
                List<string> who = StoryJs.Keys(family);
                for (int i = 0; i < who.Count; i++)
                {
                    JsValue change = StoryJs.Get(family, who[i]);
                    JsValue kin = StoryJs.Get(life, "family");
                    JsValue now = StoryJs.IsObject(change) ? StoryJs.Assign(StoryJs.Spread(StoryJs.Get(kin, who[i])), Clone(change)) : Clone(change);
                    StoryJs.Set(kin, who[i], now);
                }
            }
            // A named man killed off the battlefield (`dies: { id: how }`: executed after the pay protest, ...).
            JsValue dies = StoryJs.Get(effects, "dies");
            if (StoryJs.IsObject(dies))
            {
                List<string> ids = StoryJs.Keys(dies);
                for (int i = 0; i < ids.Count; i++) MarkDead(life, JsValue.Of(ids[i]), how: StoryJs.Get(dies, ids[i]));
            }
            JsValue comrades = StoryJs.Get(effects, "comrades");
            if (StoryJs.IsObject(comrades))
            {
                List<string> ids = StoryJs.Keys(comrades);
                for (int i = 0; i < ids.Count; i++)
                {
                    JsValue change = StoryJs.Get(comrades, ids[i]);
                    JsValue comrade = Find(Items(StoryJs.Get(life, "comrades")), JsValue.Of(ids[i]));
                    if (StoryJs.Truthy(comrade) && StoryJs.IsObject(change)) StoryJs.Assign(comrade, Clone(change));
                }
            }
            return life;
        }

        /// <summary>The player chooses `index` of a card's choices: its effects applied. Its `fatal` (or null) ends the life where it stands (storyDie).</summary>
        public StoryChoice Choose(JsValue life, JsValue card, int index)
        {
            JsValue choice = StoryJs.At(StoryJs.Opt(card, "choices"), index);
            if (!StoryJs.Truthy(choice)) return new StoryChoice(JsValue.Null, JsValue.Null);
            ApplyEffects(life, StoryJs.Get(choice, "effects"));
            return new StoryChoice(StoryJs.Coalesce(StoryJs.Get(choice, "fatal"), JsValue.Null), choice);
        }

        // ---- life.js:265 storyMarkDead, :283 storyPassChapter ---------------------------------------------------------------------------------

        /// <summary>
        /// A named man fallen (a comrade or one of his family): dead in the story from now on, with how. `chapter` and `year` undefined: the life's.
        /// Returns him (as he was if already dead), or null.
        /// </summary>
        public JsValue MarkDead(JsValue life, JsValue id, JsValue chapter = default, JsValue year = default, JsValue how = default)
        {
            if (chapter.Kind == JsKind.Undefined) chapter = StoryJs.Get(life, "chapter");
            if (year.Kind == JsKind.Undefined) year = StoryJs.Get(life, "year");
            if (how.Kind == JsKind.Undefined) how = JsValue.Null;
            JsValue comrade = Find(Items(StoryJs.Get(life, "comrades")), id);
            JsValue diedAt = StoryJs.Obj(("chapter", chapter), ("year", year), ("how", Clone(how)));
            if (StoryJs.Truthy(comrade))
            {
                if (!StoryJs.Truthy(StoryJs.Get(comrade, "alive"))) return comrade;
                StoryJs.Set(comrade, "alive", JsValue.False);
                StoryJs.Set(comrade, "diedAt", diedAt);
                return comrade;
            }
            JsValue family = StoryJs.Get(life, "family");
            string who = StoryJs.ToStr(id);
            JsValue kin = StoryJs.Get(family, who);
            if (StoryJs.Truthy(kin))
            {
                if (StoryJs.Same(StoryJs.Get(kin, "alive"), JsValue.False)) return kin;
                JsValue dead = StoryJs.Spread(kin);
                StoryJs.Set(dead, "alive", JsValue.False);
                StoryJs.Set(dead, "diedAt", diedAt);
                StoryJs.Set(family, who, dead);
                return dead;
            }
            return JsValue.Null;
        }

        /// <summary>A chapter lived through (undefined: the life's): counted for his luck.</summary>
        public JsValue PassChapter(JsValue life, JsValue n = default)
        {
            if (n.Kind == JsKind.Undefined) n = StoryJs.Get(life, "chapter");
            JsValue passed = StoryJs.Get(life, "passed");
            if (!StoryJs.Includes(passed, n)) Items(passed).Add(n);
            return life;
        }

        // ---- life.js:292 storyLuck, :299 storyPercent, :307 storyLuckText ------------------------------------------------------------------------

        /// <summary>His luck: the product over the chapters he lived through (undefined: `life.passed`) of 1 / the attempts each took.</summary>
        public StoryLuck Luck(JsValue life, JsValue chapters = default)
        {
            if (chapters.Kind == JsKind.Undefined) chapters = StoryJs.Get(life, "passed");
            List<JsValue> list = Items(chapters);
            double odds = 1;
            for (int i = 0; i < list.Count; i++)
            {
                JsValue tries = StoryJs.Coalesce(StoryJs.Get(StoryJs.Get(life, "attempts"), StoryJs.ToStr(list[i])), JsValue.Of(1));
                odds = odds * Js.Max(1, StoryJs.ToNumber(tries));
            }
            double percent = 100 / odds;
            return new StoryLuck(odds, 1 / odds, percent, odds == 1, LuckText(odds, percent));
        }

        /// <summary>A percentage as people say it: 50%, 12%, 2%, 0.4%, 0.03%.</summary>
        private static string Percent(double percent)
        {
            if (percent >= 10) return Js.NumberToString(Js.Round(percent));
            if (percent >= 1) return Js.NumberToString(Js.Round(percent * 10) / 10);
            double digits = Js.Max(1, -Math.Floor(JsMath.Log10(percent)) + 1);
            // (toFixed's digits as ToIntegerOrInfinity reads them: NaN's 0, a NaN percent written "NaN"; past 100 a RangeError, as the source's.)
            if (double.IsNaN(digits)) digits = 0;
            if (digits > 100) throw new ArgumentOutOfRangeException(nameof(percent), "toFixed() digits argument must be between 0 and 100");
            string text = Js.ToFixed(percent, (int)digits);
            int end = text.Length;
            while (end > 0 && text[end - 1] == '0') end--;
            text = text.Substring(0, end);
            return text.EndsWith(".", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;
        }

        /// <summary>The luck in words, both ways: the never-fell case, "1 in N lived this life", "the luckiest p%".</summary>
        public static JsValue LuckText(double odds, double percent)
        {
            if (odds <= 1)
            {
                const string zh = "他一次也没有倒下。", en = "He never fell once.";
                return StoryJs.Obj(("zh", JsValue.Of(zh)), ("en", JsValue.Of(en)), ("odds", Pair(zh, en)), ("rank", Pair("", "")));
            }
            string p = Percent(percent);
            string n = odds >= 100 ? StoryJs.Grouped(Js.Round(odds)) : Js.NumberToString(Js.Round(odds * 10) / 10);
            return StoryJs.Obj(
                ("zh", JsValue.Of(n + " 人中只有一人活成这一生。他是最幸运的 " + p + "%。")),
                ("en", JsValue.Of("1 in " + n + " lived this life. He was the luckiest " + p + "%.")),
                ("odds", Pair(n + " 人中只有一人活成这一生。", "1 in " + n + " lived this life.")),
                ("rank", Pair("最幸运的 " + p + "%", "the luckiest " + p + "%")));
        }

        private static JsValue Pair(string zh, string en) => StoryJs.Obj(("zh", JsValue.Of(zh)), ("en", JsValue.Of(en)));

        // ---- life.js:324 storyDie, :353 storyLivedThrough ------------------------------------------------------------------------------------

        /// <summary>
        /// His death: counted as an attempt at this chapter, and the ending page written into the record. `death`: { where, how, text, kind }
        /// (undefined: `{}`). Returns the page.
        /// </summary>
        public JsValue Die(JsValue life, JsValue death = default)
        {
            if (death.Kind == JsKind.Undefined) death = StoryJs.Obj();
            JsValue n = StoryJs.Get(life, "chapter");
            JsValue attempts = StoryJs.Get(life, "attempts");
            string at = StoryJs.ToStr(n);
            StoryJs.Set(attempts, at, StoryJs.Plus(StoryJs.Coalesce(StoryJs.Get(attempts, at), JsValue.Of(1)), JsValue.Of(1)));
            StoryLuck luck = Luck(life);
            JsValue page = Page(life, n, StoryJs.Coalesce(Clone(StoryJs.Get(death, "where")), JsValue.Null), StoryJs.Coalesce(Clone(StoryJs.Get(death, "how")), JsValue.Null),
                StoryJs.Coalesce(Clone(StoryJs.Get(death, "text")), JsValue.Null), StoryJs.Coalesce(StoryJs.Get(death, "kind"), JsValue.Of("battle")), luck);
            StoryJs.Set(life, "dead", page);
            Items(StoryJs.Get(life, "record")).Add(page);
            return page;
        }

        /// <summary>The ending of a life that lived through every chapter: written into the record as a death is (no attempt counted).</summary>
        public JsValue LivedThrough(JsValue life, JsValue ending = default)
        {
            if (ending.Kind == JsKind.Undefined) ending = StoryJs.Obj();
            StoryLuck luck = Luck(life);
            JsValue page = Page(life, StoryJs.Get(life, "chapter"), StoryJs.Coalesce(Clone(StoryJs.Get(ending, "where")), JsValue.Null), JsValue.Null,
                StoryJs.Coalesce(Clone(StoryJs.Get(ending, "text")), JsValue.Null), JsValue.Of("lived"), luck);
            StoryJs.Set(life, "dead", page);
            Items(StoryJs.Get(life, "record")).Add(page);
            return page;
        }

        /// <summary>The ending page (life.js:328-346, :355-362: the same keys in the same order).</summary>
        private JsValue Page(JsValue life, JsValue n, JsValue where, JsValue how, JsValue text, JsValue kind, StoryLuck luck)
        {
            JsValue hero = StoryJs.Get(life, "hero");
            JsValue year = StoryJs.Get(life, "year");
            List<JsValue> comrades = Items(StoryJs.Get(life, "comrades"));
            var outlived = new List<JsValue>();
            var fallen = new List<JsValue>();
            for (int i = 0; i < comrades.Count; i++)
            {
                JsValue comrade = comrades[i];
                if (StoryJs.Truthy(StoryJs.Get(comrade, "alive"))) outlived.Add(StoryJs.Obj(("id", StoryJs.Get(comrade, "id")), ("name", Clone(StoryJs.Get(comrade, "name")))));
            }
            for (int i = 0; i < comrades.Count; i++)
            {
                JsValue comrade = comrades[i];
                if (!StoryJs.Truthy(StoryJs.Get(comrade, "alive"))) fallen.Add(StoryJs.Obj(("id", StoryJs.Get(comrade, "id")), ("name", Clone(StoryJs.Get(comrade, "name"))), ("diedAt", Clone(StoryJs.Get(comrade, "diedAt")))));
            }
            return StoryJs.Obj(
                ("life", StoryJs.Get(life, "lives")),
                ("name", Clone(StoryJs.Get(hero, "name"))),
                ("chapter", n),
                ("year", year),
                ("age", StoryJs.Truthy(year) ? JsValue.Of(AgeIn(StoryJs.Get(hero, "born"), year)) : JsValue.Null),
                ("rank", StoryJs.Get(life, "rank")),
                ("grade", JsValue.Of(_ranks.GradeOf(life))),
                ("where", where),
                ("how", how),
                ("text", text),
                ("kind", kind),
                ("outlived", StoryJs.Arr(outlived)),
                ("fallen", StoryJs.Arr(fallen)),
                ("family", Clone(StoryJs.Get(life, "family"))),
                ("luck", StoryJs.Obj(("odds", JsValue.Of(luck.Odds)), ("percent", JsValue.Of(luck.Percent)), ("never", JsValue.Of(luck.Never)))),
                ("passed", StoryJs.Arr(new List<JsValue>(Items(StoryJs.Get(life, "passed"))))),
                ("heads", StoryJs.Coalesce(StoryJs.Get(life, "heads"), JsValue.Of(0))));
        }

        // ---- life.js:369 storyRetry, :378 storyBeginAnew -----------------------------------------------------------------------------------

        /// <summary>Retry the chapter as the same man: as he entered it (its checkpoint), the deaths, lives and record kept.</summary>
        public JsValue Retry(JsValue life)
        {
            JsValue checkpoint = StoryJs.Get(life, "checkpoint");
            if (!StoryJs.Truthy(checkpoint)) return life;
            JsValue again = StoryJs.Spread(Clone(checkpoint));
            StoryJs.Set(again, "checkpoint", Clone(checkpoint));
            StoryJs.Set(again, "attempts", Clone(StoryJs.Get(life, "attempts")));
            StoryJs.Set(again, "lives", Clone(StoryJs.Get(life, "lives")));
            StoryJs.Set(again, "record", Clone(StoryJs.Get(life, "record")));
            StoryJs.Set(again, "dead", JsValue.Null);
            return again;
        }

        /// <summary>Begin a new man: a new life from the first chapter, the deaths and the record carried on.</summary>
        public JsValue BeginAnew(JsValue life, double? seed = null, JsValue family = default, JsValue hero = default) => NewLife(life, seed, family, hero);

        // ---- life.js:385 storyValidLife, :393 storyLoad, :405 storySave, :416 storyForget --------------------------------------------------------

        /// <summary>Whether a loaded thing is a life this code can play (a save from an older shape, or rubbish, is not).</summary>
        public bool ValidLife(JsValue life)
        {
            if (!StoryJs.IsObject(life) || !StoryJs.Same(StoryJs.Get(life, "version"), S("version"))) return false;
            JsValue hero = StoryJs.Get(life, "hero");
            if (!StoryJs.IsObject(hero) || !StoryJs.IsObject(StoryJs.Get(hero, "inputs")) || !StoryJs.IsObject(StoryJs.Get(hero, "name"))) return false;
            if (!StoryJs.IsFinite(StoryJs.Get(life, "chapter"))) return false;
            List<JsValue> comrades = StoryJs.ListOf(StoryJs.Get(life, "comrades"));
            if (comrades == null) return false;
            for (int i = 0; i < comrades.Count; i++) if (!StoryJs.IsObject(comrades[i]) || StoryJs.Get(comrades[i], "id").Kind != JsKind.String) return false;
            if (!StoryJs.IsObject(StoryJs.Get(life, "family")) || !StoryJs.IsObject(StoryJs.Get(life, "flags")) || !StoryJs.IsObject(StoryJs.Get(life, "attempts"))) return false;
            if (!StoryJs.IsArray(StoryJs.Get(life, "record")) || !StoryJs.IsArray(StoryJs.Get(life, "passed"))) return false;
            JsValue rank = StoryJs.Get(life, "rank");
            if (!StoryJs.Includes(S("ranks"), rank)) return false;
            JsValue grade = StoryJs.Get(life, "grade");
            // (`storyRankOf(life.grade)?.scope === life.rank`: an unknown grade's undefined is no rank of STORY.ranks.)
            StoryRank graded = _ranks.RankOf(grade);
            if (!(grade.Kind == JsKind.Undefined || (graded != null && StoryJs.Same(rank, graded.Scope)))) return false;
            return StoryJs.IsFinite(StoryJs.Get(life, "lives"));
        }

        /// <summary>The life saved in `storage`, or null: none, unreadable, or not a life. Never throws.</summary>
        public JsValue Load(IStoryStorage storage)
        {
            try
            {
                string text = storage?.GetItem(S("storageKey").Text);
                if (string.IsNullOrEmpty(text)) return JsValue.Null;
                JsValue life = StoryJs.Parse(text);
                return ValidLife(life) ? life : JsValue.Null;
            }
            catch (Exception)
            {
                return JsValue.Null;
            }
        }

        /// <summary>Save the life (true if it was written). Never throws: a page denied its storage plays on unsaved.</summary>
        public bool Save(IStoryStorage storage, JsValue life)
        {
            try
            {
                if (storage == null || !ValidLife(life)) return false;
                storage.SetItem(S("storageKey").Text, StoryJs.Stringify(life));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Forget the saved life (the record with it).</summary>
        public bool Forget(IStoryStorage storage)
        {
            try
            {
                storage?.RemoveItem(S("storageKey").Text);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---- life.js:431 storyInterludeDue, :439 storyInterludePassed -------------------------------------------------------------------------

        /// <summary>The interlude due before chapter `n` in this life (the first of `interludes` before it that the life has not passed), or null.</summary>
        public static JsValue InterludeDue(JsValue life, JsValue n, JsValue interludes)
        {
            List<JsValue> list = Items(interludes);
            JsValue passed = StoryJs.Coalesce(StoryJs.Opt(life, "interludes"), StoryJs.Arr());
            for (int i = 0; i < list.Count; i++)
                if (StoryJs.Same(StoryJs.Get(list[i], "before"), n) && !StoryJs.Includes(passed, StoryJs.Get(list[i], "id"))) return list[i];
            return JsValue.Null;
        }

        /// <summary>An interlude passed in this life (played through, or left on its stage).</summary>
        public static JsValue InterludePassed(JsValue life, JsValue id)
        {
            if (StoryJs.Get(life, "interludes").IsNullish) StoryJs.Set(life, "interludes", StoryJs.Arr());
            JsValue passed = StoryJs.Get(life, "interludes");
            if (!StoryJs.Includes(passed, id)) Items(passed).Add(id);
            return life;
        }

        // ---- life.js:446 storyLanguage, :456 storySetLanguage, :467 storyText --------------------------------------------------------------------

        /// <summary>The language chosen ('zh' | 'en'), English unless chosen.</summary>
        public string Language(IStoryStorage storage)
        {
            try
            {
                string value = storage?.GetItem(S("languageKey").Text);
                return value != null && StoryJs.Includes(S("languages"), JsValue.Of(value)) ? value : "en";
            }
            catch (Exception)
            {
                return "en";
            }
        }

        /// <summary>Remember the language chosen.</summary>
        public bool SetLanguage(IStoryStorage storage, string language)
        {
            if (!StoryJs.Includes(S("languages"), JsValue.Of(language))) return false;
            try
            {
                storage?.SetItem(S("languageKey").Text, language);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// A {zh, en} text in a language (a plain string is the same in both; a missing one is ''). The sim's language is 'en' (PARITY, B3-S1). A
        /// value that is neither a string nor nullish (none in the story's data) is its String.
        /// </summary>
        public static string Text(JsValue text, string language = "en")
        {
            if (text.IsNullish) return "";
            if (text.Kind == JsKind.String) return text.Text;
            JsValue picked = StoryJs.Coalesce(StoryJs.Coalesce(StoryJs.Coalesce(StoryJs.Get(text, language), StoryJs.Get(text, "en")), StoryJs.Get(text, "zh")), JsValue.Of(""));
            return StoryJs.ToStr(picked);
        }
    }
}
