using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/story-chapters.test.js (slice B3-S1), its eleven cases whole, over the generated tables (StoryChaptersTables, gen-story.mjs) and the
    /// port of their functions (StoryChapters.Call); and that every function text the data holds has its port.
    /// </summary>
    public class StoryChaptersTests
    {
        private static readonly string[] Roles = { "hero", "narrator", "squadLeader", "officer", "official", "northTrooper", "wife", "daughter", "son" };
        private static readonly string[] EffectKeys = { "rank", "promoted", "merit", "place", "flags", "bond", "family", "dies" };

        private static StoryChapters Chapters()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            return new StoryChapters(tables, new StoryRanks(tables));
        }

        private static JsValue S(JsValue value, params string[] path) => StoryLifeTests.S(value, path);

        private static JsValue Str(string text) => JsValue.Of(text);

        private static List<JsValue> Items(JsValue list) => StoryJs.ListOf(list);

        private static HashSet<string> ComradeIds(StoryChaptersTables tables)
        {
            var ids = new HashSet<string>();
            foreach (JsValue each in Items(tables.Comrades)) ids.Add(S(each, "id").Text);
            return ids;
        }

        private static HashSet<string> RankIds(StoryChaptersTables tables)
        {
            var ids = new HashSet<string> { "soldier", "squadLeader", "officer" };
            foreach (JsValue rank in Items(tables.StoryRanks)) ids.Add(S(rank, "id").Text);
            return ids;
        }

        /// <summary>story-chapters.test.js:17 texts: every {zh, en} pair anywhere in a value, with where it was found.</summary>
        private static List<(string Path, JsValue Value)> Texts(JsValue value, string path, List<(string, JsValue)> found)
        {
            if (!StoryJs.Truthy(value) || value.Kind != JsKind.Object || StoryJs.IsFunction(value)) return found;
            if (StoryJs.Has(value, "zh") || StoryJs.Has(value, "en")) found.Add((path, value));
            foreach (string key in StoryJs.Keys(value))
            {
                JsValue child = StoryJs.Get(value, key);
                if (child.Kind == JsKind.Null || (child.Kind == JsKind.Object && !StoryJs.IsFunction(child))) Texts(child, path + "." + key, found);
            }
            return found;
        }

        /// <summary>story-chapters.test.js:24 plain: JSON's round trip is itself, and String(value) names no function.</summary>
        private static bool Plain(JsValue value) =>
            StoryJs.Stringify(value) == StoryJs.Stringify(StoryJs.Parse(StoryJs.Stringify(value))) && !Regex.IsMatch(StoryJs.ToStr(value), "function");

        /// <summary>story-chapters.test.js:26 cards(chapter): its before-cards, then its after-cards.</summary>
        private static List<JsValue> Cards(JsValue chapter)
        {
            var all = new List<JsValue>(Items(S(chapter, "before")));
            all.AddRange(Items(S(chapter, "after")));
            return all;
        }

        /// <summary>story-chapters.test.js:31 lives(chapter): early and late, comrades alive and dead, flags on and off.</summary>
        internal static List<JsValue> Lives(StoryChaptersTables tables, JsValue chapter)
        {
            JsValue Comrades(bool alive)
            {
                var men = new List<JsValue>();
                foreach (JsValue each in Items(tables.Comrades))
                {
                    men.Add(StoryJs.Obj(("id", S(each, "id")), ("name", S(each, "name")), ("alive", JsValue.Of(alive)), ("bond", JsValue.Of(0)), ("rank", Str("soldier")),
                        ("diedAt", alive ? JsValue.Null : StoryJs.Obj(("chapter", S(chapter, "n")), ("how", Str("battle"))))));
                }
                return StoryJs.Arr(men);
            }
            JsValue flags = StoryJs.Obj(("keptLetter", JsValue.True), ("letterRead", JsValue.True), ("married", JsValue.True), ("jinExecuted", JsValue.True), ("finished", JsValue.True),
                ("drove", JsValue.True), ("helpedOldMan", JsValue.True), ("waitedForAhe", JsValue.True), ("silentForDead", JsValue.True));
            return new List<JsValue>
            {
                StoryJs.Obj(("chapter", S(chapter, "n")), ("rank", Str("soldier")), ("comrades", Comrades(true)), ("flags", StoryJs.Obj()), ("family", StoryJs.Obj())),
                StoryJs.Obj(("chapter", S(chapter, "n")), ("rank", Str("officer")), ("comrades", Comrades(false)), ("flags", flags),
                    ("family", StoryJs.Obj(("wife", JsValue.True), ("son", JsValue.True), ("daughter", JsValue.True)))),
                StoryJs.Obj(("chapter", S(chapter, "n"))),
                StoryJs.Obj(),
            };
        }

        /// <summary>story-chapters.test.js:41 OUTCOMES.</summary>
        private static List<JsValue> Outcomes(StoryChaptersTables tables)
        {
            JsValue dead = StoryJs.Obj();
            foreach (JsValue each in Items(tables.Comrades)) StoryJs.Set(dead, S(each, "id").Text, Str("dead"));
            return new List<JsValue>
            {
                JsValue.Undefined,
                StoryJs.Obj(("hero", Str("alive")), ("leftPlace", JsValue.False), ("comrades", StoryJs.Obj())),
                StoryJs.Obj(("hero", Str("out"))),
                StoryJs.Obj(("hero", Str("alive")), ("leftPlace", JsValue.True), ("comrades", dead)),
            };
        }

        [Test]
        public void TheEightChaptersLoadInTheOrderOfTheLife()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            List<JsValue> chapters = Items(tables.Chapters);
            Assert.That(chapters.Count, Is.EqualTo(8));
            var years = new List<double>();
            for (int index = 0; index < chapters.Count; index++)
            {
                JsValue chapter = chapters[index];
                string id = S(chapter, "id").Text;
                Assert.That(S(chapter, "n"), Is.EqualTo(JsValue.Of(index + 1)), id);
                Assert.That(StoryJs.Truthy(S(chapter, "id")) && StoryJs.Truthy(S(chapter, "battle")) && StoryJs.Truthy(S(chapter, "year")), Is.True, id);
                Assert.That(StoryJs.IsArray(S(chapter, "before")) && StoryJs.IsArray(S(chapter, "after")) && StoryJs.IsArray(S(chapter, "scenes")), Is.True, id);
                years.Add(S(chapter, "year").Number);
            }
            var sorted = new List<double>(years);
            sorted.Sort();
            Assert.That(years, Is.EqualTo(sorted));
            Assert.That(years[0] == 1587 && years[7] == 1621, Is.True);
        }

        [Test]
        public void EveryTextIsThereInChineseAndInEnglish()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            var all = new List<(string Path, JsValue Value)>();
            Texts(tables.Chapters, "CHAPTERS", all);
            Texts(tables.Comrades, "COMRADES", all);
            Texts(tables.Flashbacks, "FLASHBACKS", all);
            Texts(tables.StoryFamily, "FAMILY", all);
            Texts(tables.StoryHero, "HERO", all);
            Assert.That(all.Count > 300, Is.True, "only " + all.Count + " texts");
            var chinese = new Regex("[一-鿿]");
            foreach ((string path, JsValue value) in all)
            {
                JsValue zh = S(value, "zh"), en = S(value, "en");
                Assert.That(zh.Kind == JsKind.String && zh.Text.Trim().Length > 0, Is.True, path + ": no zh");
                Assert.That(en.Kind == JsKind.String && en.Text.Trim().Length > 0, Is.True, path + ": no en");
                Assert.That(chinese.IsMatch(zh.Text), Is.True, path + ": zh has no Chinese");
                Assert.That(!chinese.IsMatch(Regex.Replace(en.Text, @"\([^)]*\)", "")), Is.True, path + ": Chinese outside a gloss in en");
            }
        }

        [Test]
        public void CardIdsAreUniqueAndEveryCardHasTextAndAChoicesList()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            var ids = new HashSet<string>();
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue card in Cards(chapter))
                {
                    string id = S(card, "id").Text;
                    Assert.That(!ids.Contains(id), Is.True, "duplicate card " + id);
                    ids.Add(id);
                    Assert.That(StoryJs.Truthy(S(card, "text")), Is.True, id);
                    Assert.That(StoryJs.IsArray(S(card, "choices")), Is.True, id);
                    if (StoryJs.Truthy(S(card, "when"))) Assert.That(StoryJs.IsFunction(S(card, "when")), Is.True, id);
                }
            }
        }

        [Test]
        public void EveryChoicesEffectsArePlainDataWithKnownKeys()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            HashSet<string> rankIds = RankIds(tables);
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue card in Cards(chapter))
                {
                    string id = S(card, "id").Text;
                    foreach (JsValue choice in Items(S(card, "choices")))
                    {
                        Assert.That(StoryJs.Truthy(S(choice, "text")), Is.True, id + ": a choice without text");
                        JsValue effects = S(choice, "effects");
                        Assert.That(StoryJs.Truthy(effects) && effects.Kind == JsKind.Object && !StoryJs.IsFunction(effects), Is.True, id + ": no effects");
                        Assert.That(Plain(effects), Is.True, id + ": effects not plain data");
                        foreach (string key in StoryJs.Keys(effects)) Assert.That(Array.IndexOf(EffectKeys, key) >= 0, Is.True, id + ": unknown effect " + key);
                        if (StoryJs.Truthy(S(effects, "rank"))) Assert.That(rankIds.Contains(StoryJs.ToStr(S(effects, "rank"))) && S(effects, "rank").Kind == JsKind.String, Is.True, id);
                        JsValue merit = S(effects, "merit");
                        if (merit.Kind != JsKind.Undefined) Assert.That(StoryJs.Same(merit, "withhold") || StoryJs.Same(merit, "taken") || StoryJs.IsFinite(merit), Is.True, id);
                        JsValue fatal = S(choice, "fatal");
                        if (StoryJs.Truthy(fatal)) Assert.That(Plain(fatal) && StoryJs.Truthy(S(fatal, "how")) && StoryJs.Truthy(S(fatal, "text")), Is.True, id + ": fatal");
                    }
                }
            }
        }

        [Test]
        public void ANarrationCardsOwnEffectsMeritKeptBackArePlainDataWithKnownKeys()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            int withheld = 0;
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue card in Cards(chapter))
                {
                    JsValue effects = S(card, "effects");
                    if (!StoryJs.Truthy(effects)) continue;
                    string id = S(card, "id").Text;
                    Assert.That(Plain(effects), Is.True, id + ": effects not plain data");
                    foreach (string key in StoryJs.Keys(effects)) Assert.That(Array.IndexOf(EffectKeys, key) >= 0, Is.True, id + ": unknown effect " + key);
                    if (StoryJs.Same(S(effects, "merit"), "withhold")) withheld += 1;
                }
            }
            Assert.That(withheld >= 3, Is.True, "the officials keep merit back in a few chapters");
        }

        [Test]
        public void EveryComradeNamedExistsAndEveryComradeIsBuiltFromARealPreset()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            HashSet<string> comradeIds = ComradeIds(tables);
            var presets = StoryLifeTests.T.Body.Presets;
            foreach (JsValue man in Items(tables.Comrades))
            {
                string id = S(man, "id").Text;
                Assert.That(presets.ContainsKey(StoryJs.ToStr(S(man, "preset"))), Is.True, id + ": no preset " + StoryJs.ToStr(S(man, "preset")));
                Assert.That(StoryJs.AtLeast(S(man, "joins"), JsValue.Of(1)) && StoryJs.AtMost(S(man, "joins"), JsValue.Of(8)) && StoryJs.Truthy(S(man, "born")), Is.True, id);
            }
            Assert.That(Items(tables.Comrades).Count >= 6 && Items(tables.Comrades).Count <= 10, Is.True);
            Assert.That(presets.ContainsKey(StoryJs.ToStr(S(tables.StoryHero, "preset"))), Is.True);
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue card in Cards(chapter))
                {
                    string id = S(card, "id").Text;
                    foreach (JsValue choice in Items(S(card, "choices")))
                    {
                        foreach (string who in StoryJs.Keys(StoryJs.Coalesce(S(choice, "effects", "bond"), StoryJs.Obj()))) Assert.That(comradeIds.Contains(who), Is.True, id + ": bond " + who);
                        foreach (string who in StoryJs.Keys(StoryJs.Coalesce(S(choice, "effects", "dies"), StoryJs.Obj()))) Assert.That(comradeIds.Contains(who), Is.True, id + ": dies " + who);
                    }
                }
                foreach (JsValue scene in Items(S(chapter, "scenes")))
                {
                    string id = S(scene, "id").Text;
                    // (A fatal choice's scene, `at: 'fatal'`, plays before its page.)
                    Assert.That(StoryJs.Same(S(scene, "at"), "before") || StoryJs.Same(S(scene, "at"), "after") || StoryJs.Same(S(scene, "at"), "fatal"), Is.True, id);
                    foreach (JsValue line in Items(S(scene, "script")))
                    {
                        JsValue who = S(line, "who");
                        Assert.That(comradeIds.Contains(StoryJs.ToStr(who)) || Array.IndexOf(Roles, StoryJs.ToStr(who)) >= 0, Is.True, id + ": who " + StoryJs.ToStr(who));
                    }
                }
            }
            foreach (JsValue flashback in Items(tables.Flashbacks))
            {
                foreach (JsValue who in Items(S(flashback, "cast"))) Assert.That(comradeIds.Contains(StoryJs.ToStr(who)), Is.True, S(flashback, "id").Text + ": cast " + StoryJs.ToStr(who));
            }
        }

        [Test]
        public void TwoOrThreeChoicesAreFatalInAll()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            var fatal = new List<string>();
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue card in Cards(chapter))
                {
                    foreach (JsValue choice in Items(S(card, "choices"))) if (StoryJs.Truthy(S(choice, "fatal"))) fatal.Add(S(chapter, "id").Text + "/" + S(card, "id").Text);
                }
            }
            Assert.That(fatal.Count >= 2 && fatal.Count <= 3, Is.True, string.Join(", ", fatal));
        }

        [Test]
        public void EveryChapterHasItsDeathPage()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                JsValue text = StoryJs.Opt(StoryJs.Opt(S(chapter, "ending"), "text"), "zh");
                Assert.That(StoryJs.Truthy(text) && StoryJs.Truthy(S(chapter, "ending", "text", "en")), Is.True, S(chapter, "id").Text);
            }
        }

        [Test]
        public void EveryWhenCanBeAskedOfAnyLifeAndOutcomeWithoutThrowing()
        {
            StoryChapters story = Chapters();
            StoryChaptersTables tables = story.Tables;
            List<JsValue> outcomes = Outcomes(tables);
            foreach (JsValue chapter in Items(tables.Chapters))
            {
                foreach (JsValue life in Lives(tables, chapter))
                {
                    foreach (JsValue outcome in outcomes)
                    {
                        var items = Cards(chapter);
                        items.AddRange(Items(S(chapter, "scenes")));
                        foreach (JsValue item in items)
                        {
                            JsValue when = S(item, "when");
                            if (StoryJs.Truthy(when)) Assert.That(story.Call(when, life, outcome).Kind, Is.EqualTo(JsKind.Bool), S(item, "id").Text);
                        }
                    }
                }
            }
            foreach (JsValue life in Lives(tables, StoryJs.At(tables.Chapters, 7)))
            {
                foreach (JsValue flashback in Items(tables.Flashbacks)) Assert.That(story.Call(S(flashback, "when"), life).Kind, Is.EqualTo(JsKind.Bool), S(flashback, "id").Text);
            }
        }

        [Test]
        public void TheFlashbacksAPoolOfTonesAndALastLineForAnyLife()
        {
            StoryChapters story = Chapters();
            StoryChaptersTables tables = story.Tables;
            string[] tones = { "heavy", "sad", "beautiful" };
            foreach (JsValue flashback in Items(tables.Flashbacks)) Assert.That(Array.IndexOf(tones, StoryJs.ToStr(S(flashback, "tone"))) >= 0, Is.True, S(flashback, "id").Text);
            foreach (string tone in tones) Assert.That(Items(tables.Flashbacks).Exists(each => StoryJs.Same(S(each, "tone"), tone)), Is.True);
            foreach (JsValue life in Lives(tables, StoryJs.At(tables.Chapters, 7)))
            {
                Assert.That(Items(tables.Flashbacks).Exists(each => StoryJs.Truthy(S(each, "last")) && !StoryJs.Same(S(each, "id"), "fb-last-tag")
                    && StoryJs.Truthy(story.Call(S(each, "when"), life))), Is.True);
            }
        }

        [Test]
        public void AComradeWhoFellIsMournedOneWhoLivedIsNot()
        {
            StoryChapters story = Chapters();
            StoryChaptersTables tables = story.Tables;
            JsValue ulsan = StoryJs.At(tables.Chapters, 4);
            var men = new List<JsValue>();
            foreach (JsValue each in Items(tables.Comrades)) men.Add(StoryJs.Obj(("id", S(each, "id")), ("alive", JsValue.True)));
            JsValue life = StoryJs.Obj(("chapter", JsValue.Of(5)), ("comrades", StoryJs.Arr(men)), ("flags", StoryJs.Obj()));
            List<string> Shown(JsValue outcome)
            {
                var shown = new List<string>();
                foreach (JsValue card in Items(S(ulsan, "after")))
                {
                    JsValue when = S(card, "when");
                    if (!StoryJs.Truthy(when) || StoryJs.Truthy(story.Call(when, life, outcome))) shown.Add(S(card, "id").Text);
                }
                return shown;
            }
            Assert.That(Shown(StoryJs.Obj(("hero", Str("alive")), ("comrades", StoryJs.Obj(("zhu", Str("dead")))))).Contains("ulsan-fell-zhu"), Is.True);
            Assert.That(!Shown(StoryJs.Obj(("hero", Str("alive")), ("comrades", StoryJs.Obj(("zhu", Str("alive")))))).Contains("ulsan-fell-zhu"), Is.True);
            // A man who has not joined yet is not in the battle, even if the life lists him.
            JsValue fell = Items(S(StoryJs.At(tables.Chapters, 2), "after")).Find(card => StoryJs.Same(S(card, "id"), "pyongyang-fell-he"));
            JsValue early = StoryJs.Obj(("chapter", JsValue.Of(2)), ("comrades", StoryJs.Arr(StoryJs.Obj(("id", Str("he")), ("alive", JsValue.False), ("diedAt", StoryJs.Obj(("chapter", JsValue.Of(2))))))));
            Assert.That(!StoryJs.Truthy(story.Call(S(fell, "when"), early, StoryJs.Obj())), Is.True);
        }

        // ---- slice B3-S1's own: the data's functions are each ported ----------------------------------------------------------------------

        [Test]
        public void EveryFunctionTextTheDataHoldsHasItsPort()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            var missing = new List<string>();
            var texts = new HashSet<string>();
            foreach (StoryFn fn in tables.Functions)
            {
                texts.Add(fn.Source);
                if (StoryChapters.PortOf(fn.Source) < 0) missing.Add(fn.Key + ": " + fn.Source);
            }
            Assert.That(missing, Is.Empty);
            Assert.That(tables.Functions.Count, Is.EqualTo(165), "gen-story.mjs's count");
            Assert.That(texts.Count, Is.EqualTo(61), "gen-story.mjs's distinct texts");
        }
    }
}
