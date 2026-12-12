using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/story-life.test.js (slice B3-S1), its nine cases whole: the same lives, effects, cards and storages, the same assertions. A life is
    /// the source's plain object (StoryJs); `S` reads a path of it as the source's `life.a.b` does.
    /// </summary>
    public class StoryLifeTests
    {
        internal static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Lazy<CastMakers> Cast = new Lazy<CastMakers>(() => new CastMakers(T, CastTables.Load()));

        /// <summary>life.js's module as a test imports it: its own tables, ranks and life.</summary>
        internal static StoryLife Life()
        {
            StoryChaptersTables tables = StoryChaptersTables.Load();
            return new StoryLife(T, Cast.Value, tables, new StoryRanks(tables));
        }

        internal static JsValue S(JsValue value, params string[] path)
        {
            for (int i = 0; i < path.Length; i++) value = StoryJs.Get(value, path[i]);
            return value;
        }

        internal static JsValue Str(string text) => JsValue.Of(text);

        internal static JsValue Num(double x) => JsValue.Of(x);

        internal static JsValue Pair(string zh, string en) => StoryJs.Obj(("zh", Str(zh)), ("en", Str(en)));

        /// <summary>story-life.test.js:10 COMRADES.</summary>
        private static JsValue Comrades() => StoryJs.Arr(
            StoryJs.Obj(("id", Str("chen")), ("name", Pair("陈", "Chen")), ("preset", Str("mingSpear")), ("joins", Num(1)), ("bond", Num(1))),
            StoryJs.Obj(("id", Str("lou")), ("name", Pair("楼", "Lou")), ("preset", Str("mingSpear")), ("joins", Num(2))));

        /// <summary>story-life.test.js:14 chapter(n, year).</summary>
        private static JsValue Chapter(int n, double year) => StoryJs.Obj(("id", Str("c" + n)), ("n", Num(n)), ("year", Num(year)),
            ("title", Pair("第" + n + "章", "Chapter " + n)), ("before", StoryJs.Arr()), ("after", StoryJs.Arr()));

        /// <summary>story-life.test.js:15 memory(): a Map behind getItem, setItem (String(value)) and removeItem.</summary>
        private sealed class Memory : IStoryStorage
        {
            public readonly Dictionary<string, string> Store = new Dictionary<string, string>();

            public string GetItem(string key) => Store.TryGetValue(key, out string value) ? value : null;

            public void SetItem(string key, string value) => Store[key] = value;

            public void RemoveItem(string key) => Store.Remove(key);
        }

        /// <summary>story-life.test.js:159 `throwing`: getItem and setItem throw (it has no removeItem).</summary>
        private sealed class Throwing : IStoryStorage
        {
            public string GetItem(string key) => throw new InvalidOperationException("denied");

            public void SetItem(string key, string value) => throw new InvalidOperationException("denied");

            public void RemoveItem(string key) => throw new StoryTypeError("throwing.removeItem is not a function");
        }

        private static JsValue Brother() => StoryJs.Obj(("brother", StoryJs.Obj(("name", Pair("吴大", "Wu Da")))));

        private static List<string> Ids(JsValue list)
        {
            var ids = new List<string>();
            List<JsValue> items = StoryJs.ListOf(list);
            for (int i = 0; i < items.Count; i++) ids.Add(S(items[i], "id").Text);
            return ids;
        }

        [Test]
        public void ANewLifeChapter0APrivateSoldierInTheFrontRankHisKitTheGarrisonCoatNineteenIn1587()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 5, family: Brother());
            Assert.That(S(life, "rank"), Is.EqualTo(Str("soldier")));
            Assert.That(S(life, "place"), Is.EqualTo(Str("front")));
            Assert.That(S(life, "lives"), Is.EqualTo(Num(1)));
            Assert.That(S(life, "family", "brother", "alive"), Is.EqualTo(JsValue.True));
            story.EnterChapter(life, Chapter(1, 1587), Comrades());
            BodyInputs inputs = story.HeroInputs(life);
            Assert.That(inputs.Age, Is.EqualTo(1587 - S(story.Story, "born").Number));
            Assert.That(inputs.Outfit.Kind, Is.EqualTo("mingGarrison"));
            // Only the comrades who have joined by this chapter.
            Assert.That(Ids(S(life, "comrades")), Is.EqualTo(new[] { "chen" }));
        }

        [Test]
        public void TheHeroIsAgedByTheChaptersYearThroughAgingAndWearsHisRanksKit()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 5);
            story.EnterChapter(life, Chapter(8, 1621));
            story.ApplyEffects(life, StoryJs.Obj(("rank", Str("officer"))));
            BodyInputs old = story.HeroInputs(life);
            Assert.That(old.Age, Is.EqualTo(1621 - S(story.Story, "born").Number));
            Assert.That(old.Outfit.Kind, Is.EqualTo("mingElite"));
            // (At nineteen he is not yet at his peak either: aging.js has strength peak at 25-30.)
            BodyInputs prime = story.HeroInputs(life, 1597);
            Assert.That(Aging.Ageing(T, old).Aerobic < Aging.Ageing(T, prime).Aerobic && Aging.Ageing(T, old).Joints < Aging.Ageing(T, prime).Joints, Is.True,
                "fifty-three has less wind and worse joints than twenty-nine");
        }

        [Test]
        public void EffectsAreDataRankPlaceFlagsBondsFamilyUnknownKeysAndRubbishAreLeftAlone()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 1, family: Brother());
            story.EnterChapter(life, Chapter(1, 1587), Comrades());
            story.ApplyEffects(life, StoryJs.Obj(("rank", Str("squadLeader")), ("place", Str("second")), ("flags", StoryJs.Obj(("letter", JsValue.True))),
                ("bond", StoryJs.Obj(("chen", Num(2)), ("nobody", Num(5)))), ("family", StoryJs.Obj(("brother", StoryJs.Obj(("buried", JsValue.True))))), ("weird", Num(1))));
            Assert.That(S(life, "rank"), Is.EqualTo(Str("squadLeader")));
            Assert.That(S(life, "kit"), Is.EqualTo(Str("mingBrigandine")));
            Assert.That(S(life, "place"), Is.EqualTo(Str("second")));
            Assert.That(S(life, "flags", "letter"), Is.EqualTo(JsValue.True));
            Assert.That(S(StoryJs.At(S(life, "comrades"), 0), "bond"), Is.EqualTo(Num(3)));
            Assert.That(S(life, "family", "brother", "buried"), Is.EqualTo(JsValue.True));
            Assert.That(S(life, "family", "brother", "name", "en"), Is.EqualTo(Str("Wu Da")));
            story.ApplyEffects(life, JsValue.Null);
            story.ApplyEffects(life, StoryJs.Obj(("rank", Str("emperor"))));
            Assert.That(S(life, "rank"), Is.EqualTo(Str("squadLeader")));
        }

        [Test]
        public void AFatalChoiceEndsTheLifeAnAttemptCountedAtThatChapterTheEndingPageWritten()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 2);
            story.EnterChapter(life, Chapter(3, 1593), Comrades());
            JsValue card = StoryJs.Obj(("id", Str("credit")), ("text", Pair("", "")), ("choices", StoryJs.Arr(
                StoryJs.Obj(("text", Pair("沉默", "Say nothing")), ("effects", StoryJs.Obj())),
                StoryJs.Obj(("text", Pair("说出来", "Speak up")), ("effects", StoryJs.Obj(("flags", StoryJs.Obj(("spoke", JsValue.True))))),
                    ("fatal", StoryJs.Obj(("how", Str("executed")), ("text", Pair("被斩", "Beheaded"))))))));
            Assert.That(story.Choose(life, card, 0).Fatal, Is.EqualTo(JsValue.Null));
            JsValue fatal = story.Choose(life, card, 1).Fatal;
            Assert.That(S(fatal, "how"), Is.EqualTo(Str("executed")));
            Assert.That(S(life, "flags", "spoke"), Is.EqualTo(JsValue.True));
            JsValue page = story.Die(life, StoryJs.Obj(("kind", Str("fatal")), ("how", S(fatal, "how")), ("text", S(fatal, "text"))));
            Assert.That(S(page, "chapter"), Is.EqualTo(Num(3)));
            Assert.That(S(page, "kind"), Is.EqualTo(Str("fatal")));
            Assert.That(S(life, "attempts", "3"), Is.EqualTo(Num(2)));
            Assert.That(S(life, "record", "length"), Is.EqualTo(Num(1)));
            Assert.That(Ids(S(page, "outlived")), Is.EqualTo(new[] { "chen", "lou" }));
        }

        [Test]
        public void LuckTheProductOfOneOverAttemptsOverTheChaptersHeLivedThroughDeathsInAnyLifeCountTheNeverFellCase()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 3);
            story.EnterChapter(life, Chapter(1, 1587));
            story.PassChapter(life);
            story.EnterChapter(life, Chapter(2, 1588));
            Assert.That(story.Luck(life).Never, Is.EqualTo(true));
            Assert.That(Regex.IsMatch(S(story.Luck(life).Text, "en").Text, "never fell"), Is.True);
            // Dies at chapter 2 twice (once as this man, once as the next), then a third man lives through it.
            story.Die(life, StoryJs.Obj());
            life = story.BeginAnew(life);
            Assert.That(S(life, "lives"), Is.EqualTo(Num(2)));
            story.EnterChapter(life, Chapter(1, 1587));
            story.PassChapter(life);
            story.EnterChapter(life, Chapter(2, 1588));
            story.Die(life, StoryJs.Obj());
            life = story.Retry(life);
            Assert.That(S(life, "lives"), Is.EqualTo(Num(2)), "a retry is the same man");
            Assert.That(S(life, "chapter"), Is.EqualTo(Num(2)));
            story.PassChapter(life);
            // Chapter 1 took one try; chapter 2 took three (two deaths in two lives, then this): 1 in 3.
            StoryLuck luck = story.Luck(life);
            Assert.That(luck.Odds, Is.EqualTo(3));
            Assert.That(Math.Abs(luck.Percent - 100.0 / 3) < 1e-9, Is.True);
            Assert.That(Regex.IsMatch(S(luck.Text, "en").Text, @"^1 in 3 lived this life\. He was the luckiest 33%\.$"), Is.True);
            Assert.That(Regex.IsMatch(S(luck.Text, "zh").Text, "3 人中只有一人"), Is.True);
            // More chapters multiply: chapter 3 at its fourth try.
            StoryJs.Set(S(life, "attempts"), "3", Num(4));
            story.PassChapter(life, Num(3));
            Assert.That(story.Luck(life).Odds, Is.EqualTo(12));
            Assert.That(Regex.IsMatch(S(story.Luck(life).Text, "en").Text, @"luckiest 8\.3%"), Is.True);
            StoryJs.Set(S(life, "attempts"), "4", Num(4));
            story.PassChapter(life, Num(4));
            Assert.That(Regex.IsMatch(S(story.Luck(life).Text, "en").Text, "1 in 48 lived this life"), Is.True);
        }

        [Test]
        public void RetryGoesBackToTheManAsHeEnteredTheChapterBeginningAnewIsANewManTheRecordKept()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 9);
            story.EnterChapter(life, Chapter(1, 1587), Comrades());
            story.ApplyEffects(life, StoryJs.Obj(("flags", StoryJs.Obj(("brave", JsValue.True))), ("bond", StoryJs.Obj(("chen", Num(4))))));
            story.MarkDead(life, Str("chen"), how: Pair("被杀", "killed"));
            story.Die(life, StoryJs.Obj());
            JsValue again = story.Retry(life);
            Assert.That(S(again, "flags", "brave"), Is.EqualTo(JsValue.Undefined));
            Assert.That(S(StoryJs.At(S(again, "comrades"), 0), "alive"), Is.EqualTo(JsValue.True));
            Assert.That(S(StoryJs.At(S(again, "comrades"), 0), "bond"), Is.EqualTo(Num(1)));
            Assert.That(S(again, "attempts", "1"), Is.EqualTo(Num(2)));
            Assert.That(S(again, "record", "length"), Is.EqualTo(Num(1)));
            Assert.That(S(again, "dead"), Is.EqualTo(JsValue.Null));
            JsValue fresh = story.BeginAnew(again);
            Assert.That(S(fresh, "lives"), Is.EqualTo(Num(2)));
            Assert.That(S(fresh, "chapter"), Is.EqualTo(Num(0)));
            Assert.That(S(fresh, "comrades", "length"), Is.EqualTo(Num(0)));
            Assert.That(S(fresh, "record", "length"), Is.EqualTo(Num(1)));
            Assert.That(S(fresh, "attempts", "1"), Is.EqualTo(Num(2)));
            Assert.That(StoryJs.Same(S(fresh, "seed"), S(life, "seed")), Is.False);
        }

        [Test]
        public void AComradeOrOneOfTheFamilyMarkedDeadStaysDeadWithHow()
        {
            StoryLife story = Life();
            JsValue life = story.NewLife(JsValue.Null, seed: 4, family: Brother());
            story.EnterChapter(life, Chapter(1, 1587), Comrades());
            story.MarkDead(life, Str("brother"), how: Pair("倒在泥里", "in the mud"));
            story.MarkDead(life, Str("chen"), how: Pair("被杀", "killed"));
            story.MarkDead(life, Str("chen"), how: Pair("又一次", "again"));
            Assert.That(S(life, "family", "brother", "alive"), Is.EqualTo(JsValue.False));
            Assert.That(S(life, "family", "brother", "diedAt", "how", "en"), Is.EqualTo(Str("in the mud")));
            Assert.That(S(StoryJs.At(S(life, "comrades"), 0), "diedAt", "how", "en"), Is.EqualTo(Str("killed")));
            Assert.That(story.MarkDead(life, Str("nobody")), Is.EqualTo(JsValue.Null));
        }

        [Test]
        public void SaveAndLoadTheLifeComesBackRubbishAnOldShapeAThrowingStorageOrNoneAtAllGiveNullAndNeverThrow()
        {
            StoryLife story = Life();
            var storage = new Memory();
            JsValue life = story.NewLife(JsValue.Null, seed: 6);
            story.EnterChapter(life, Chapter(1, 1587), Comrades());
            Assert.That(story.Save(storage, life), Is.EqualTo(true));
            JsValue back = story.Load(storage);
            Assert.That(story.ValidLife(back), Is.True);
            Assert.That(Ids(S(back, "comrades")), Is.EqualTo(new[] { "chen" }));
            JsValue With(string key, JsValue value)
            {
                JsValue copy = StoryJs.Spread(life);
                StoryJs.Set(copy, key, value);
                return copy;
            }
            string storageKey = S(story.Story, "storageKey").Text;
            var rubbish = new[]
            {
                "{", "null", "42", "\"text\"", "[]", "{\"version\":1}", StoryJs.Stringify(With("version", Num(0))), StoryJs.Stringify(With("rank", Str("king"))),
                StoryJs.Stringify(With("comrades", StoryJs.Arr(StoryJs.Obj(("id", Num(5)))))),
            };
            foreach (string text in rubbish)
            {
                storage.SetItem(storageKey, text);
                Assert.That(story.Load(storage), Is.EqualTo(JsValue.Null), text.Substring(0, Math.Min(40, text.Length)));
            }
            var throwing = new Throwing();
            Assert.That(story.Load(throwing), Is.EqualTo(JsValue.Null));
            Assert.That(story.Save(throwing, life), Is.EqualTo(false));
            Assert.That(story.Load(null), Is.EqualTo(JsValue.Null));
            Assert.That(story.Save(null, life), Is.EqualTo(false));
            Assert.That(story.Save(storage, StoryJs.Obj(("not", Str("a life")))), Is.EqualTo(false));
        }

        [Test]
        public void TheLanguageEnglishUnlessChosenKeptTolerantOfAStorageThatThrows()
        {
            StoryLife story = Life();
            var storage = new Memory();
            Assert.That(story.Language(storage), Is.EqualTo("en"));
            Assert.That(story.SetLanguage(storage, "zh"), Is.EqualTo(true));
            Assert.That(story.Language(storage), Is.EqualTo("zh"));
            Assert.That(story.SetLanguage(storage, "fr"), Is.EqualTo(false));
            storage.SetItem(S(story.Story, "languageKey").Text, "klingon");
            Assert.That(story.Language(storage), Is.EqualTo("en"));
            var throwing = new Throwing();
            Assert.That(story.Language(throwing), Is.EqualTo("en"));
            Assert.That(story.SetLanguage(throwing, "zh"), Is.EqualTo(false));
        }
    }
}
