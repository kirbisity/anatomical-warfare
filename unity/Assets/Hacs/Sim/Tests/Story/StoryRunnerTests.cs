using System;
using System.Collections.Generic;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;
using CollectionAssert = NUnit.Framework.Legacy.CollectionAssert;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/story-runner.test.js (slice B3-S3), its sixteen cases (the storm loop is two cases). The chapter machine (runner.js:32-257) is this lane's: the cases that run on it alone run.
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
        // Each is the source's case with the source's assertions, calling the real members. Until the join they stop at the placeholder that
        // throws NotPorted and end as inconclusive naming it; none can end green without running what the source's case runs.

        private static readonly Hacs.Sim.AI.AiData Ai = Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name));

        private static double X(Fighter f) => f.X[P.Pelvis * 3];

        private static double Z(Fighter f) => f.X[P.Pelvis * 3 + 2];

        /// <summary>STORY_BATTLES: the battle of each chapter that has one, by id (the join swaps S2's registry in).</summary>
        private static Dictionary<string, IStoryBattle> Registry(StoryMachine m)
        {
            var battles = new Dictionary<string, IStoryBattle>();
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Chapters))
            {
                JsValue id = StoryJs.Opt(each, "battle");
                if (id.Kind == JsKind.String) battles[id.Text] = new StubBattle(id.Text);
            }
            return battles;
        }

        private static void StepFor(StoryMachine m, StoryWatch watch, World world, StorySetup setup, double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1) m.Runner.WatchStep(watch, world, setup, 0.1);
        }

        /// <summary>story-runner.test.js:147 levelOne: Level 1 for a fresh life: its chapter entered, the battle's setup and world at a seed.</summary>
        private static (StoryMachine M, StoryRun Run, StorySetup Setup, World World) LevelOne(double seed = 3, string rank = "soldier")
        {
            var m = Machine();
            JsValue chapter = m.ChapterN(1);
            StoryRun run = m.Runner.CreateChapterRun(m.Life.NewLife(JsValue.Null, 11, m.Chapters.StoryFamily, m.Chapters.StoryHero), chapter, Registry(m), m.Chapters.Comrades);
            StoryJs.Set(run.Life, "rank", Str(rank));
            StorySetup setup = m.Runner.BattleSetup(run, seed);
            return (m, run, setup, m.Runner.BattleWorld(setup, run.Life));
        }

        /// <summary>story-runner.test.js:240 stormOf: a Korea battle's world for a soldier in the front, unstepped: his slot stays put.</summary>
        private static (StoryMachine M, StorySetup Setup, World World) StormOf(string battleId)
        {
            var m = Machine();
            JsValue chapter = m.ChapterOfBattle(battleId);
            StoryRun run = m.Runner.CreateChapterRun(m.Life.NewLife(JsValue.Null, 11, m.Chapters.StoryFamily, m.Chapters.StoryHero), chapter, Registry(m), m.Chapters.Comrades);
            StoryJs.Set(run.Life, "rank", Str("soldier"));
            StoryJs.Set(run.Life, "place", Str("front"));
            StorySetup setup = m.Runner.BattleSetup(run, 3);
            return (m, setup, m.Runner.BattleWorld(setup, run.Life));
        }

        [Test]
        public void LevelOnesSetup() => StoryMachine.Waiting(() =>
        {
            var (m, run, setup, world) = LevelOne();
            Fighter hero = world.Fighters[setup.Player];
            Assert.AreEqual("red", hero.Corner);
            Assert.AreEqual(S(run.Life, "hero", "name", "en").Text, hero.Body.Inputs.Name);
            Assert.IsTrue(setup.Fighters.Count >= 60 && setup.Fighters.Count <= 100, setup.Fighters.Count + " men");
            foreach (JsValue comrade in StoryJs.ListOf(S(run.Life, "comrades")))
            {
                Fighter man = world.Fighters[setup.Comrades[S(comrade, "id").Text]];
                Assert.AreEqual("red", man.Corner);
                Assert.IsTrue(JsMath.Hypot(X(man) - X(hero), Z(man) - Z(hero)) < 4, S(comrade, "id").Text + " stands beside him");
            }
            Assert.AreEqual("blue", world.Fighters[setup.Comrades["brother"]].Corner);
            Assert.IsNull(world.Fighters[setup.Comrades["brother"]].Weapon, "the brother carries no weapon");
        });

        [Test]
        public void ARankCommandsWhatItLeads() => StoryMachine.Waiting(() =>
        {
            var soldier = LevelOne(3, "soldier");
            Fighter hero = soldier.World.Fighters[soldier.Setup.Player];
            Assert.IsFalse(Hacs.Sim.AI.CommandFns.CanCommand(Ai, soldier.World, hero));
            var leader = LevelOne(3, "squadLeader");
            Fighter squadHero = leader.World.Fighters[leader.Setup.Player];
            Assert.IsTrue(Hacs.Sim.AI.CommandFns.CanCommand(Ai, leader.World, squadHero));
            List<JsValue> squad = leader.World.CommandMen["red"];
            Assert.IsTrue(squad.Count >= 5 && squad.Count <= 11);
            // (command.js giveOrder(world, hero, "hold") has no assertion of its own and the command lane has not ported it: it is not called here.)
            Fighter outsider = leader.World.Fighters.Find(f => f.Corner == "red" && f != squadHero && !squad.Exists(id => id.Number == f.Id));
            Assert.IsNotNull(outsider);
            var officer = LevelOne(3, "officer");
            Assert.IsTrue(officer.World.CommandMen == null || !officer.World.CommandMen.ContainsKey("red"));
            Assert.IsTrue(Hacs.Sim.AI.CommandFns.CanCommand(Ai, officer.World, officer.World.Fighters[officer.Setup.Player]));
            officer.M.Runner.CommandMen(officer.World, officer.Setup, StoryJs.Obj(("rank", Str("soldier"))));
            Assert.IsFalse(Hacs.Sim.AI.CommandFns.CanCommand(Ai, officer.World, officer.World.Fighters[officer.Setup.Player]));
        });

        [Test]
        public void TheWatchOutOfHisPlaceIsLeavingItAndWhichWay() => StoryMachine.Waiting(() =>
        {
            var (m, run, setup, world) = LevelOne();
            Fighter hero = world.Fighters[setup.Player];
            StoryWatch watch = m.Runner.Watch(setup);
            m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.AreEqual(0, watch.Away);
            // Back from the line (red faces +x): further than the distance.
            Engine.Sim.PlaceFighter(hero, X(hero) - (m.Runner.Spec.LeftPlaceMetres + 2), Z(hero));
            for (double t = 0; t < m.Runner.Spec.LeftPlaceSeconds - 0.5; t += 0.1) m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.IsTrue(watch.LeftPlace.IsNullish, "not yet");
            for (double t = 0; t < 1; t += 0.1) m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.AreEqual("back", S(watch.LeftPlace, "way").Text);
        });

        [Test]
        public void TheWatchsToleranceAColumnsDepthOffHisPlaceIsNotLeavingIt() => StoryMachine.Waiting(() =>
        {
            var (m, run, setup, world) = LevelOne();
            Fighter hero = world.Fighters[setup.Player];
            StoryWatch watch = m.Runner.Watch(setup);
            // Within the named distance (a column's depth and a rank more, 8 m): never away, however long.
            Assert.IsTrue(m.Runner.Spec.LeftPlaceMetres >= 8 && m.Runner.Spec.LeftPlaceSeconds >= 10);
            Engine.Sim.PlaceFighter(hero, X(hero) - (m.Runner.Spec.LeftPlaceMetres - 1), Z(hero));
            for (double t = 0; t < 30; t += 0.1) m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.AreEqual(0, watch.Away);
            Assert.IsTrue(watch.LeftPlace.IsNullish);
            // Out past it and back within the named time: not counted, and the countdown starts again.
            Engine.Sim.PlaceFighter(hero, X(hero) - 4, Z(hero));
            for (double t = 0; t < m.Runner.Spec.LeftPlaceSeconds - 1; t += 0.1) m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.IsTrue(watch.Away > 0 && S(watch.ToPlace, "ahead").Number > 0, "away, his place ahead of him");
            Engine.Sim.PlaceFighter(hero, X(hero) + 4, Z(hero));
            m.Runner.WatchStep(watch, world, setup, 0.1);
            Assert.AreEqual(0, watch.Away);
            Assert.IsTrue(watch.LeftPlace.IsNullish);
        });

        [TestCase("pyongyang")]
        [TestCase("ulsan")]
        public void AStormForwardToTheLadderIsHisDuty(string battle) => StoryMachine.Waiting(() =>
        {
            var (m, setup, world) = StormOf(battle);
            Assert.IsTrue(m.Runner.IsStorm(setup));
            Fighter hero = world.Fighters[setup.Player];
            double x = X(hero), z = Z(hero);
            double metres = m.Runner.Spec.LeftPlaceMetres, past = m.Runner.Spec.LeftPlaceSeconds + 1;
            // Well ahead of his slot toward the wall (red faces +x), a little aside (his column's ladder): not away.
            StoryWatch watch = m.Runner.Watch(setup);
            Engine.Sim.PlaceFighter(hero, x + 3 * metres, z + 2);
            StepFor(m, watch, world, setup, past);
            Assert.AreEqual(0, watch.Away);
            Assert.IsTrue(watch.LeftPlace.IsNullish);
            // Back from it: counted as ever.
            watch = m.Runner.Watch(setup);
            Engine.Sim.PlaceFighter(hero, x - (metres + 2), z);
            StepFor(m, watch, world, setup, past);
            Assert.AreEqual("back", watch.LeftPlace.IsNullish ? null : S(watch.LeftPlace, "way").Text);
            // Ahead but far along the wall (past the next ladder and more): counted.
            watch = m.Runner.Watch(setup);
            Engine.Sim.PlaceFighter(hero, x + 3, z + metres + 2);
            StepFor(m, watch, world, setup, past);
            Assert.IsTrue(StoryJs.Truthy(watch.LeftPlace), "far aside counts");
        });

        [Test]
        public void ASideWithNoFormationHisPlaceGoesWithTheMenRoundHim() => StoryMachine.Waiting(() =>
        {
            (double Moved, StoryWatch Watch) Run(bool still)
            {
                var (m, setup, world) = StormOf("pyongyang");
                Fighter hero = world.Fighters[setup.Player];
                StoryWatch watch = m.Runner.Watch(setup);
                Assert.IsTrue(world.Formations == null || !world.Formations.ContainsKey(hero.Corner), "no drill: the columns go each man on his own");
                // The hero standing still (the player doing nothing), or going as every man goes (the AI's mind).
                var held = new Hacs.Sim.Foundation.OrderedSet<double>();
                if (still) held.Add(hero.Id);
                for (double t = 0; t < 20; t += 0.1)
                {
                    Engine.Sim.Advance(world, 0.1, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, held));
                    m.Runner.WatchStep(watch, world, setup, 0.1);
                }
                double[] place = m.Runner.PlaceOf(world, hero, watch);
                return (place[0] - setup.Slot[0], watch);
            }
            var going = Run(false);
            var m0 = Machine();
            Assert.IsTrue(going.Moved > m0.Runner.Spec.LeftPlaceMetres, "his place went forward with the column (" + going.Moved.ToString("F1") + " m)");
            Assert.IsTrue(going.Watch.LeftPlace.IsNullish, "he went with it: in his place");
            var still = Run(true);
            Assert.AreEqual("back", still.Watch.LeftPlace.IsNullish ? null : S(still.Watch.LeftPlace, "way").Text, "left standing on the form-up line: fallen back");
        });

        private static StorySetup WithLadders(bool? storm, WorksLadder ladder)
        {
            var arena = new Arena { Works = new Works { Ladders = new List<WorksLadder> { ladder } } };
            return new StorySetup { Storm = storm, Options = new WorldOptions { Arena = arena } };
        }

        [Test]
        public void AStormIsTheSetupsWordElseLaddersInItsWorks() => StoryMachine.Waiting(() =>
        {
            var m = Machine();
            Assert.IsFalse(m.Runner.IsStorm(WithLadders(false, new WorksLadder())));
            Assert.IsTrue(m.Runner.IsStorm(WithLadders(null, new WorksLadder { X = 0, Z = 0 })));
            var (m1, run, setup, world) = LevelOne();
            Assert.IsFalse(m1.Runner.IsStorm(setup));
            // Out of a storm, ahead of his place is leaving it (forward after a runner).
            Fighter hero = world.Fighters[setup.Player];
            StoryWatch watch = m1.Runner.Watch(setup);
            Engine.Sim.PlaceFighter(hero, X(hero) + m1.Runner.Spec.LeftPlaceMetres + 2, Z(hero));
            StepFor(m1, watch, world, setup, m1.Runner.Spec.LeftPlaceSeconds + 1);
            Assert.AreEqual("ahead", watch.LeftPlace.IsNullish ? null : S(watch.LeftPlace, "way").Text);
        });

        [Test]
        public void LevelOnesSceneStagedOnItsField() => StoryMachine.Waiting(() =>
        {
            var (m, run, setup, world) = LevelOne();
            Fighter brother = world.Fighters[setup.Comrades["brother"]];
            Hacs.Sim.Physics.Wounding.KnockOut(world, brother, new SimEvent { Time = world.Time, Effects = new List<string>() }, "cut down", "killed");
            // The field after the battle: the column gone (dormant: not stepped), so nobody fights round the scene.
            foreach (Fighter fighter in world.Fighters) if (fighter.Corner == "blue" && fighter != brother) fighter.Dormant = true;
            // The chapter's own scene (the writer's: its subject found as the brother who fell, opened in the dark, the body turned), else a stand-in.
            JsValue scenes = StoryJs.Opt(run.Chapter, "scenes");
            JsValue scene;
            if (!scenes.IsNullish && StoryJs.ListOf(scenes).Count > 0) scene = StoryJs.At(scenes, 0);
            else
            {
                JsValue Line(string who, string stage) => StoryJs.Obj(("who", Str(who)), ("stage", Str(stage)), ("line", T("")));
                scene = StoryJs.Obj(("id", Str("brother")), ("script", StoryJs.Arr(Line("narrator", "cut"), Line("hero", "turn"), Line("narrator", "kneel"), Line("narrator", "search"))));
            }
            ScenePlay play = m.Stage.CreatePlay(world, scene, setup.Player, setup.Comrades, new[] { "brother" }, "en");
            Assert.AreEqual("brother", play.SubjectId);
            const double step = 1.0 / 30;
            double? downFirst = null;
            double kneeled = 0;
            var held = new Hacs.Sim.Foundation.OrderedSet<double>();
            held.Add(setup.Player);
            for (double t = 0; t < 60 && !play.Done; t += step)
            {
                m.Stage.Step(play, step);
                Engine.Sim.Advance(world, step, (current, dt) =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, held);
                    m.Stage.Think(play);
                });
                if (play.Set && downFirst == null)
                {
                    downFirst = StoryStage.BodyAxes(brother).Chest[1];
                    // The ground round the two of them cleared: no other body within STORY_SCENE.clear of their middle, no one standing nearer than clearStanding.
                    Fighter hero = world.Fighters[setup.Player];
                    double[] middle = { (X(hero) + X(brother)) / 2, (Z(hero) + Z(brother)) / 2 };
                    foreach (Fighter other in world.Fighters)
                    {
                        if (other == hero || other == brother) continue;
                        double distance = JsMath.Hypot(X(other) - middle[0], Z(other) - middle[1]);
                        Assert.IsTrue(distance >= (other.State == FighterStates.Out ? m.Stage.Spec.Clear : m.Stage.Spec.ClearStanding) - 0.2, other.Id + " cleared (" + distance.ToString("F2") + " m)");
                    }
                }
                if (play.Stage == "kneel" || play.Stage == "search" || play.Stage == "still") kneeled = Math.Max(kneeled, world.Fighters[setup.Player].Kneel?.Share ?? 0);
            }
            Assert.IsTrue(play.Done);
            Assert.IsTrue(downFirst < -0.5, "laid face down (chest " + downFirst + ")");
            Assert.IsTrue(StoryStage.BodyAxes(brother).Chest[1] > 0.3, "turned face up (chest " + StoryStage.BodyAxes(brother).Chest[1].ToString("F2") + ")");
            Assert.IsTrue(kneeled > 0.9, "he kneels by him");
            Assert.AreEqual(0, m.Stage.Look(play).Bars);
        });

        [Test, CancelAfter(900000)]
        public void LevelOnesRealBattleHeadlessAFewSeedsReported() => StoryMachine.Waiting(() =>
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("STORY_SEEDS"), out int n) ? n : 3;
            var m = Machine();
            JsValue chapter = m.ChapterN(1);
            Dictionary<string, IStoryBattle> battles = Registry(m);
            IStoryBattle battle = battles[S(chapter, "battle").Text];
            double hero = 0, fled = 0, left = 0;
            var people = new Dictionary<string, double>();
            var lines = new List<string>();
            for (int seed = 1; seed <= seeds; seed += 1)
            {
                StoryRun run = m.Runner.CreateChapterRun(m.Life.NewLife(JsValue.Null, 100 + seed, m.Chapters.StoryFamily, m.Chapters.StoryHero), chapter, battles, m.Chapters.Comrades);
                var (world, setup, watch, read) = m.Runner.RunBattle(battle, run.Life, seed);
                Assert.Contains(S(read, "hero").Text, new[] { "alive", "out", "fled" });
                JsValue result = S(read, "detail");
                Assert.AreEqual(JsKind.Bool, S(result, "hero", "fell").Kind);
                if (StoryJs.Truthy(S(result, "hero", "fell"))) hero += 1;
                if (StoryJs.Truthy(S(result, "hero", "fled"))) fled += 1;
                if (StoryJs.Truthy(S(result, "hero", "leftPlace"))) left += 1;
                foreach (string id in StoryJs.Keys(S(result, "comrades")))
                {
                    people.TryGetValue(id, out double had);
                    people[id] = had + (StoryJs.Truthy(S(result, "comrades", id, "fell")) ? 1 : 0);
                }
                lines.Add("seed " + seed + ": " + world.Time.ToString("F0") + " s; hero " + (StoryJs.Truthy(S(result, "hero", "fell")) ? "fell" : StoryJs.Truthy(S(result, "hero", "fled")) ? "fled" : "lived"));
            }
            TestContext.WriteLine(string.Join("\n", lines));
            TestContext.WriteLine("hero fell " + hero + "/" + seeds + ", fled " + fled + "/" + seeds + ", left his place " + left + "/" + seeds);
        });

        [Test]
        public void TheWholeLifeEveryChapterThereIsPlayedHeadless() => StoryMachine.Waiting(() =>
        {
            var m = Machine();
            JsValue life = m.Life.NewLife(JsValue.Null, 21, m.Chapters.StoryFamily, m.Chapters.StoryHero);
            JsValue chapter = StoryJs.At(m.Chapters.Chapters, 0);
            var seen = new List<string>();
            JsValue page = JsValue.Null;
            Dictionary<string, IStoryBattle> battles = Registry(m);
            while (chapter.Kind == JsKind.Object && page.Kind == JsKind.Null)
            {
                StoryRun run = m.Runner.CreateChapterRun(life, chapter, battles, m.Chapters.Comrades);
                for (int guard = 0; guard < 200; guard += 1)
                {
                    StoryNow now = m.Runner.Current(run);
                    if (now.Kind == "card")
                    {
                        JsValue choices = StoryJs.Opt(now.Card, "choices");
                        m.Runner.Answer(run, Math.Max(0, (choices.IsNullish ? 1 : StoryJs.ListOf(choices).Count) - 1));
                    }
                    else if (now.Kind == "deploy") m.Runner.DeployMen(run);
                    else if (now.Kind == "battle")
                    {
                        StorySetup setup = m.Runner.BattleSetup(run, 5);
                        Assert.IsTrue(setup.Player >= 0 && setup.Player < setup.Fighters.Count, S(chapter, "id").Text + ": the hero is in the battle");
                        JsValue comrades = StoryJs.Obj();
                        var ids = new List<string>();
                        setup.Comrades.KeysInto(ids);
                        foreach (string id in ids) StoryJs.Set(comrades, id, Str("alive"));
                        m.Runner.BattleDone(run, StoryJs.Obj(("hero", Str("alive")), ("leftPlace", JsValue.False), ("won", JsValue.True), ("comrades", comrades)));
                    }
                    else if (now.Kind == "scene") m.Runner.SceneDone(run);
                    else if (now.Kind == "dead")
                    {
                        page = now.Page;
                        break;
                    }
                    else break;
                }
                seen.Add(S(chapter, "n").Number + (run.Battle != null ? "" : " (no battle yet)") + (run.Phase == "dead" ? " (died)" : ""));
                life = run.Life;
                chapter = page.Kind != JsKind.Null ? JsValue.Null : StoryRunner.NextChapter(m.Chapters.Chapters, S(chapter, "n").Number);
            }
            Assert.IsTrue(seen.Count >= 1);
            TestContext.WriteLine("chapters played: " + string.Join(", ", seen));
        });
    }
}
