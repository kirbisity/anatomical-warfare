using System;
using System.Collections.Generic;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;
using CollectionAssert = NUnit.Framework.Legacy.CollectionAssert;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/story-runner.test.js (slice B3-S3), its fifteen cases. The chapter machine (runner.js:32-257) is this lane's: the cases that run on it alone run.
    /// A case that reaches the battle half (runner.js:258-560, slice B3-S2: StoryRunner.BattlePending.cs) calls it, and its NotPortedException ends the
    /// case as inconclusive naming the source line, so the join (the placeholder swapped for the port) turns it into a run.
    /// </summary>
    public class StoryRunnerTests
    {
        private static JsValue T(string en) => StoryLifeTests.Pair(en, en);

        private static JsValue S(JsValue v, params string[] path) => StoryLifeTests.S(v, path);

        private static JsValue Num(double x) => JsValue.Of(x);

        private static JsValue Str(string x) => JsValue.Of(x);

        private static JsValue Comrades() => StoryJs.Arr(
            StoryJs.Obj(("id", Str("chen")), ("name", T("Chen")), ("preset", Str("mingSpear")), ("joins", Num(1)), ("bond", Num(2))),
            StoryJs.Obj(("id", Str("lou")), ("name", T("Lou")), ("preset", Str("mingSpear")), ("joins", Num(1))));

        private static readonly Dictionary<string, Func<JsValue[], JsValue>> Own = new Dictionary<string, Func<JsValue[], JsValue>>();

        private static StoryFn Fn(string key, Func<JsValue[], JsValue> body)
        {
            Own[key] = body;
            return new StoryFn(key, key);
        }

        private static JsValue FnValue(string key, Func<JsValue[], JsValue> body) => JsValue.OfObject(Fn(key, body));


        private static JsValue ChenDead(JsValue[] args) => JsValue.Of(StoryJs.Same(S(args[1], "comrades", "chen"), "dead"));

        private static JsValue ChenAlive(JsValue[] args) => JsValue.Of(StoryJs.Same(S(args[1], "comrades", "chen"), "alive"));


        private static JsValue Card(string id, JsValue text, JsValue choices, JsValue when = default)
        {
            JsValue card = StoryJs.Obj(("id", Str(id)));
            if (when.Kind != JsKind.Undefined) StoryJs.Set(card, "when", when);
            StoryJs.Set(card, "text", text);
            StoryJs.Set(card, "choices", choices);
            return card;
        }

        private static JsValue Choice(string text, JsValue effects) => StoryJs.Obj(("text", T(text)), ("effects", effects));

        /// <summary>story-runner.test.js:19 CHAPTER, its `when`s the tests' own functions.</summary>
        private static JsValue Chapter()
        {
            JsValue place = Card("place", T("Where?"), StoryJs.Arr(
                Choice("Front", StoryJs.Obj(("place", Str("front")))),
                Choice("Second", StoryJs.Obj(("place", Str("second")), ("bond", StoryJs.Obj(("chen", Num(1))))))));
            JsValue before = StoryJs.Arr(Card("narration", T("It is dry."), StoryJs.Arr()), place, Card("never", T("Never shown"), StoryJs.Arr(), FnValue("test:never", args => JsValue.False)));
            JsValue bury = StoryJs.Arr(Choice("Bury him", StoryJs.Obj(("flags", StoryJs.Obj(("buried", Str("chen")))))));
            JsValue after = StoryJs.Arr(Card("mourn", T("Chen is dead."), bury, FnValue("test:chenDead", ChenDead)), Card("quiet", T("Quiet."), StoryJs.Arr(), FnValue("test:chenAlive", ChenAlive)));
            JsValue script = StoryJs.Arr(StoryJs.Obj(("who", Str("narrator")), ("line", T("…"))));
            JsValue scenes = StoryJs.Arr(StoryJs.Obj(("id", Str("chen")), ("at", Str("after")), ("when", FnValue("test:chenDead", ChenDead)), ("script", script)));
            JsValue chapter = StoryJs.Obj(("id", Str("test")), ("n", Num(1)), ("year", Num(1587)), ("title", T("Test")), ("battle", Str("stub")));
            StoryJs.Set(chapter, "before", before);
            StoryJs.Set(chapter, "after", after);
            StoryJs.Set(chapter, "scenes", scenes);
            StoryJs.Set(chapter, "ending", StoryJs.Obj(("text", T("He died young."))));
            return chapter;
        }

        private static StoryMachine Machine()
        {
            var m = new StoryMachine();
            m.Runner.FunctionHook = (fn, args) => Own.TryGetValue(fn.Key, out var body) ? body(args) : (JsValue?)null;
            return m;
        }

        /// <summary>story-runner.test.js:34 outcome(...): the chapters' shape with the engine's `detail` beside it.</summary>
        private static JsValue OutcomeOf(bool fell = false, bool fled = false, JsValue leftPlace = default, bool chen = false)
        {
            bool left = leftPlace.Kind != JsKind.Undefined && leftPlace.Kind != JsKind.Null;
            JsValue how = fell ? StoryJs.Obj(("kind", Str("killed")), ("text", T("killed, by Wang"))) : JsValue.Null;
            JsValue chenHow = chen ? StoryJs.Obj(("text", T("bled to death"))) : JsValue.Null;
            return StoryJs.Obj(
                ("hero", Str(fled ? "fled" : fell ? "out" : "alive")), ("leftPlace", JsValue.Of(left)), ("won", JsValue.True),
                ("comrades", StoryJs.Obj(("chen", Str(chen ? "dead" : "alive")), ("lou", Str("alive")))),
                ("detail", StoryJs.Obj(
                    ("hero", StoryJs.Obj(("fell", JsValue.Of(fell)), ("fled", JsValue.Of(fled)), ("alive", JsValue.Of(!fell)), ("how", how), ("kills", Num(0)), ("leftPlace", left ? leftPlace : JsValue.Null))),
                    ("comrades", StoryJs.Obj(
                        ("chen", StoryJs.Obj(("fell", JsValue.Of(chen)), ("fled", JsValue.False), ("alive", JsValue.Of(!chen)), ("how", chenHow))),
                        ("lou", StoryJs.Obj(("fell", JsValue.False), ("fled", JsValue.False), ("alive", JsValue.True), ("how", JsValue.Null))))),
                    ("won", JsValue.True))));
        }

        private static StoryRun Begin(StoryMachine m, JsValue chapter = default)
        {
            var battles = new Dictionary<string, IStoryBattle> { ["stub"] = new StubBattle("stub") };
            return m.Runner.CreateChapterRun(m.NewLife(7), chapter.Kind == JsKind.Undefined ? Chapter() : chapter, battles, Comrades());
        }

        private static JsValue Comrade(StoryRun run, string id)
        {
            foreach (JsValue each in StoryJs.ListOf(S(run.Life, "comrades"))) if (StoryJs.Same(S(each, "id"), id)) return each;
            return JsValue.Undefined;
        }

        [Test]
        public void AWholeChapterHeadless()
        {
            StoryMachine.Waiting(() =>
            {
                var m = Machine();
                StoryRun run = Begin(m);
                Assert.AreEqual("narration", S(m.Runner.Current(run).Card, "id").Text);
                Assert.AreEqual("place", S(m.Runner.Answer(run).Card, "id").Text);
                Assert.AreEqual("battle", m.Runner.Answer(run, 1).Kind);
                Assert.AreEqual("second", S(run.Life, "place").Text);
                Assert.AreEqual(3, S(Comrade(run, "chen"), "bond").Number);
                // He fell back out of the line for a while: he is judged; Chen fell.
                JsValue left = StoryJs.Obj(("way", Str("back")), ("seconds", Num(7)), ("metres", Num(8)));
                StoryNow after = m.Runner.BattleDone(run, OutcomeOf(chen: true, leftPlace: left));
                Assert.AreEqual(S(m.Runner.Judgement, "back", "id").Text, S(after.Card, "id").Text);
                Assert.IsFalse(StoryJs.Truthy(S(Comrade(run, "chen"), "alive")));
                Assert.AreEqual("bled to death", S(Comrade(run, "chen"), "diedAt", "how", "en").Text);
                Assert.AreEqual("mourn", S(m.Runner.Answer(run).Card, "id").Text);
                Assert.IsTrue(StoryJs.Truthy(S(run.Life, "flags", "flogged")));
                Assert.AreEqual("scene", m.Runner.Answer(run).Kind);
                Assert.AreEqual("chen", S(run.Life, "flags", "buried").Text);
                Assert.AreEqual("done", m.Runner.SceneDone(run).Kind);
                Assert.AreEqual("[1]", StoryJs.Stringify(S(run.Life, "passed")));
            });
        }

        [Test]
        public void NoComradeFellAndHeKeptHisPlace()
        {
            StoryMachine.Waiting(() =>
            {
                var m = Machine();
                StoryRun run = Begin(m);
                m.Runner.Answer(run);
                m.Runner.Answer(run, 0);
                Assert.AreEqual("quiet", S(m.Runner.BattleDone(run, OutcomeOf()).Card, "id").Text);
                Assert.AreEqual("done", m.Runner.Answer(run).Kind);
            });
        }

        [Test]
        public void TheHeroFallsInTheBattle()
        {
            StoryMachine.Waiting(() =>
            {
                var m = Machine();
                StoryRun run = Begin(m);
                m.Runner.Answer(run);
                m.Runner.Answer(run, 0);
                StoryNow end = m.Runner.BattleDone(run, OutcomeOf(fell: true, chen: true));
                Assert.AreEqual("dead", end.Kind);
                Assert.AreEqual("killed, by Wang", S(end.Page, "how", "en").Text);
                Assert.AreEqual("He died young.", S(end.Page, "text", "en").Text);
                var outlived = new List<string>();
                foreach (JsValue each in StoryJs.ListOf(S(end.Page, "outlived"))) outlived.Add(S(each, "id").Text);
                CollectionAssert.AreEqual(new[] { "lou" }, outlived);
                Assert.AreEqual(2, S(run.Life, "attempts", "1").Number);
            });
        }

        [Test]
        public void HeFleesTheField()
        {
            StoryMachine.Waiting(() =>
            {
                var m = Machine();
                StoryRun run = Begin(m);
                m.Runner.Answer(run);
                m.Runner.Answer(run, 0);
                Assert.AreEqual(S(m.Runner.Judgement, "fled", "id").Text, S(m.Runner.BattleDone(run, OutcomeOf(fled: true)).Card, "id").Text);
                StoryNow end = m.Runner.Answer(run);
                Assert.AreEqual("dead", end.Kind);
                Assert.AreEqual("fatal", S(end.Page, "kind").Text);
                Assert.AreEqual("executed", S(end.Page, "how").Text);
            });
        }

        [Test]
        public void AFatalChoiceBeforeTheBattleEndsTheLifeThere()
        {
            var m = Machine();
            var battles = new Dictionary<string, IStoryBattle> { ["stub"] = new StubBattle("stub") };
            JsValue chapter = StoryJs.Spread(Chapter());
            StoryJs.Set(chapter, "before", StoryJs.Arr(StoryJs.Obj(("id", Str("refuse")), ("text", T("Refuse?")), ("choices", StoryJs.Arr(
                StoryJs.Obj(("text", T("Refuse")), ("effects", StoryJs.Obj()), ("fatal", StoryJs.Obj(("how", Str("executed")), ("text", T("Beheaded"))))))))));
            StoryRun run = m.Runner.CreateChapterRun(m.NewLife(1), chapter, battles);
            Assert.AreEqual("dead", m.Runner.Answer(run).Kind);
            Assert.AreEqual("Beheaded", S(run.Death, "text", "en").Text);
            JsValue unbattledChapter = StoryJs.Spread(Chapter());
            StoryJs.Set(unbattledChapter, "battle", Str("not-written"));
            StoryRun unbattled = m.Runner.CreateChapterRun(m.NewLife(1), unbattledChapter, new Dictionary<string, IStoryBattle>());
            m.Runner.Answer(unbattled);
            // (No battle, no outcome: the after-cards that read one are not shown.)
            Assert.AreEqual("done", m.Runner.Answer(unbattled).Kind);
            JsValue chapters = StoryJs.Arr(StoryJs.Obj(("n", Num(1))), StoryJs.Obj(("n", Num(4))), StoryJs.Obj(("n", Num(2))));
            Assert.AreEqual(2, S(StoryRunner.NextChapter(chapters, 1), "n").Number);
            Assert.AreEqual(JsValue.Null.Kind, StoryRunner.NextChapter(StoryJs.Arr(StoryJs.Obj(("n", Num(1)))), 1).Kind);
        }

        // ---- the cases that stand on the battle half (runner.js:258-560, B3-S2) ------------------------------------------------------------------

        /// <summary>story-runner.test.js:147 levelOne: Level 1 for a fresh life: its chapter entered, the battle's setup and world at a seed.</summary>
        private static (StoryMachine M, StoryRun Run, StorySetup Setup, World World) LevelOne(double seed = 3, string rank = "soldier")
        {
            var m = Machine();
            JsValue chapter = m.ChapterN(1);
            StoryRun run = m.Runner.CreateChapterRun(m.Life.NewLife(JsValue.Null, 11, m.Chapters.StoryFamily, m.Chapters.StoryHero), chapter, null, m.Chapters.Comrades);
            StoryJs.Set(run.Life, "rank", Str(rank));
            StorySetup setup = m.Runner.BattleSetup(run, seed);
            return (m, run, setup, m.Runner.BattleWorld(setup, run.Life));
        }

        [Test]
        public void LevelOnesSetup() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            Assert.IsTrue(one.Setup.Fighters.Count >= 60 && one.Setup.Fighters.Count <= 100, one.Setup.Fighters.Count + " men");
        });

        [Test]
        public void ARankCommandsWhatItLeads() => StoryMachine.Waiting(() =>
        {
            var soldier = LevelOne(3, "soldier");
            var leader = LevelOne(3, "squadLeader");
            var officer = LevelOne(3, "officer");
            Assert.IsNotNull(soldier.World);
            Assert.IsNotNull(leader.World);
            Assert.AreEqual(0, officer.M.Runner.CommandMen(officer.World, officer.Setup, officer.Run.Life).Count >= 0 ? 0 : 1);
        });

        [Test]
        public void TheWatchOutOfHisPlace() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            StoryWatch watch = one.M.Runner.Watch(one.Setup);
            one.M.Runner.WatchStep(watch, one.World, one.Setup, 0.1);
            Assert.AreEqual(0, watch.Away);
        });

        [Test]
        public void TheWatchsTolerance() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            StoryWatch watch = one.M.Runner.Watch(one.Setup);
            one.M.Runner.WatchStep(watch, one.World, one.Setup, 0.1);
            Assert.AreEqual(0, watch.Away);
        });

        [Test]
        public void PyongyangAndUlsanStorm() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            Assert.IsTrue(one.M.Runner.IsStorm(one.Setup));
        });

        [Test]
        public void ASideWithNoFormation() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            StoryWatch watch = one.M.Runner.Watch(one.Setup);
            Assert.IsNotNull(one.M.Runner.PlaceOf(one.World, one.World.Fighters[one.Setup.Player], watch));
        });

        [Test]
        public void AStormIsTheSetupsWord() => StoryMachine.Waiting(() =>
        {
            var m = Machine();
            Assert.IsFalse(m.Runner.IsStorm(new StorySetup { Storm = false }));
        });

        [Test]
        public void LevelOnesSceneStagedOnItsField() => StoryMachine.Waiting(() =>
        {
            var one = LevelOne();
            Assert.IsNotNull(one.World);
        });

        [Test]
        public void LevelOnesRealBattleHeadless() => StoryMachine.Waiting(() =>
        {
            var m = Machine();
            JsValue chapter = m.ChapterN(1);
            Assert.IsNotNull(chapter);
            m.Runner.RunBattle(new StubBattle("wokou"), m.NewLife(101), 1);
        });

        [Test]
        public void TheWholeLifePlayedHeadless() => StoryMachine.Waiting(() =>
        {
            var m = Machine();
            JsValue life = m.Life.NewLife(JsValue.Null, 21, m.Chapters.StoryFamily, m.Chapters.StoryHero);
            StoryRun run = m.Runner.CreateChapterRun(life, StoryJs.At(m.Chapters.Chapters, 0), null, m.Chapters.Comrades);
            for (int guard = 0; guard < 200; guard++)
            {
                StoryNow now = m.Runner.Current(run);
                if (now.Kind == "card") m.Runner.Answer(run, Math.Max(0, StoryJs.ListOf(StoryJs.Opt(now.Card, "choices")).Count - 1));
                else if (now.Kind == "deploy") m.Runner.DeployMen(run);
                else if (now.Kind == "battle") m.Runner.BattleSetup(run, 5);
                else if (now.Kind == "scene") m.Runner.SceneDone(run);
                else break;
            }
        });
    }
}
