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
    /// test/story-scenes.test.js (slice B3-S3), its eight cases: chapter scenes resolve to playable scripts, the sets build and play, the runner queues scenes
    /// and the finale, the finale's flashbacks and shots, and the standing and lying figures. A case that reaches another lane's port (cast.js starvedRebel,
    /// B3-S; the physics lane's `ease` pose; the battle half of the runner, B3-S2) ends as inconclusive at the placeholder naming it.
    /// </summary>
    public class StoryScenesTests
    {
        private static JsValue S(JsValue v, params string[] path) => StoryLifeTests.S(v, path);

        private static JsValue Str(string x) => JsValue.Of(x);

        private static JsValue FamilyEffects(JsValue flags = default) => StoryJs.Obj(
            ("family", StoryJs.Obj(("wife", JsValue.True), ("son", JsValue.True), ("daughter", JsValue.True))),
            ("flags", flags.Kind == JsKind.Undefined ? StoryJs.Obj(("married", JsValue.True)) : flags));

        private static JsValue Flags(params string[] names)
        {
            JsValue flags = StoryJs.Obj();
            foreach (string name in names) StoryJs.Set(flags, name, JsValue.True);
            return flags;
        }

        private static JsValue Dies(params (string, string)[] who)
        {
            JsValue dies = StoryJs.Obj();
            foreach (var (id, how) in who) StoryJs.Set(dies, id, Str(how));
            return dies;
        }

        private static bool Finite(World world)
        {
            foreach (Fighter fighter in world.Fighters) foreach (double v in fighter.X) if (double.IsNaN(v) || double.IsInfinity(v)) return false;
            return true;
        }

        [Test]
        public void EveryChapterSceneResolvesToAPlayableScript()
        {
            var m = new StoryMachine();
            var stageWords = new HashSet<string> { "cut", "approach", "turn", "kneel", "search", "still", "rise", "dark", "lift", "fall", "shot" };
            foreach (string pose in m.SetSpec.Poses.Keys) stageWords.Add(pose);
            var ids = new HashSet<string>();
            foreach (JsValue chapter in StoryJs.ListOf(m.Chapters.Chapters))
            {
                var beforeCards = new HashSet<string>();
                var fatalScenes = new HashSet<string>();
                foreach (JsValue card in StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(chapter, "before"), StoryJs.Arr())))
                {
                    beforeCards.Add(S(card, "id").Text);
                    foreach (JsValue choice in StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(card, "choices"), StoryJs.Arr())))
                    {
                        JsValue scene = StoryJs.Opt(StoryJs.Opt(choice, "fatal"), "scene");
                        if (StoryJs.Truthy(scene)) fatalScenes.Add(scene.Text);
                    }
                }
                var chapterScenes = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(chapter, "scenes"), StoryJs.Arr()));
                foreach (JsValue scene in chapterScenes)
                {
                    string id = S(scene, "id").Text;
                    List<JsValue> script = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(scene, "script"), StoryJs.Arr()));
                    Assert.IsTrue(script.Count > 0, id + ": a script");
                    foreach (JsValue line in script)
                    {
                        JsValue text = StoryJs.Opt(line, "line");
                        Assert.IsTrue(!StoryJs.Opt(text, "zh").IsNullish || StoryJs.Has(text, "zh"), id + ": a line in both languages");
                        Assert.IsTrue(StoryJs.Has(text, "zh") && StoryJs.Has(text, "en"), id + ": a line in both languages");
                        foreach (SceneWord word in StoryStage.Words(StoryJs.Opt(line, "stage")))
                        {
                            Assert.IsTrue(stageWords.Contains(word.Word), id + ": stage word " + word.Word);
                            // A shot named is one of its set's.
                            if (word.Word == "shot")
                                Assert.IsTrue(word.Who == "main" || !StoryJs.Opt(StoryJs.Opt(m.Sets.SetOf(StoryJs.ToStr(StoryJs.Opt(scene, "set"))), "cameras"), word.Who).IsNullish, id + ": shot " + word.Who);
                        }
                    }
                    JsValue set = StoryJs.Opt(scene, "set");
                    if (StoryJs.Truthy(set)) Assert.IsFalse(m.Sets.SetOf(set.Text).IsNullish, id + ": set " + set.Text);
                    JsValue after = StoryJs.Opt(scene, "after");
                    if (StoryJs.Truthy(after)) Assert.IsTrue(beforeCards.Contains(after.Text), id + ": after a card of its chapter (" + after.Text + ")");
                    if (StoryJs.Same(StoryJs.Opt(scene, "at"), "fatal")) Assert.IsTrue(fatalScenes.Contains(id), id + ": a fatal choice plays it");
                    if (StoryJs.Truthy(set) || id == "suppression-mud") ids.Add(id);
                }
                foreach (string id in fatalScenes)
                    Assert.IsTrue(chapterScenes.Exists(scene => S(scene, "id").Text == id && StoryJs.Same(StoryJs.Opt(scene, "at"), "fatal")), S(chapter, "id").Text + ": fatal scene " + id);
            }
            // The key scenes are staged: the brother on the flats (on the battle's own field), the tally, the drill ground, the homecoming, the pole.
            foreach (string id in new[] { "suppression-mud", "pyongyang-tally", "ulsan-drillground", "ulsan-drillground-others", "ulsan-drillground-self", "liaodong-homecoming", "sarhu-pole" })
                Assert.IsTrue(ids.Contains(id), id);
        }

        /// <summary>A set's world for a life, its scene played to the end (story-scenes.test.js:46 playSet): through the placeholders it needs.</summary>
        private static void PlaySet(StoryMachine m, JsValue sceneDef, JsValue life)
        {
            StorySetup setup = m.Sets.Setup(m.Sets.SetOf(S(sceneDef, "set").Text), life, StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(sceneDef, "year"), S(life, "year"))));
            World world = Engine.Sim.CreateWorld(StoryMachine.T, setup.Fighters, setup.Options);
            ScenePlay play = m.Stage.CreatePlay(world, sceneDef, setup.Player, setup.Comrades, figures: setup.Figures, camera: setup.Camera, life: life);
            const double step = 1.0 / 30;
            for (double t = 0; t < 90 && !play.Done; t += step)
            {
                Engine.Sim.Advance(world, step, (current, dt) => { m.Stage.Think(play); });
                m.Stage.Step(play, step);
            }
            Assert.IsTrue(play.Done, S(sceneDef, "id").Text + ": played to its end");
            Assert.IsTrue(Finite(world), S(sceneDef, "id").Text + ": no NaN");
        }

        [Test]
        public void EverySetScenePlaysHeadlessToItsEnd() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            var cases = new List<(double N, string Id, JsValue Effects, string[] Fell)>
            {
                (3, "pyongyang-tally", StoryJs.Obj(), new string[0]),
                (5, "ulsan-drillground", StoryJs.Obj(("flags", Flags("jinExecuted", "watchedJin")), ("dies", Dies(("jin", "executed")))), new string[0]),
                (5, "ulsan-drillground", StoryJs.Obj(("flags", Flags("jinExecuted")), ("dies", Dies(("jin", "executed")))), new string[0]),
                (5, "ulsan-drillground-others", StoryJs.Obj(), new[] { "jin" }),
                (5, "ulsan-drillground-self", StoryJs.Obj(), new string[0]),
                (6, "liaodong-homecoming", FamilyEffects(Flags("married", "waitedForAhe")), new string[0]),
                (6, "liaodong-homecoming", FamilyEffects(), new string[0]),
                (7, "sarhu-pole", StoryJs.Obj(), new string[0]),
                (7, "sarhu-pole-self", StoryJs.Obj(), new string[0]),
            };
            foreach (var (n, id, effects, fell) in cases)
            {
                JsValue chapter = m.ChapterN(n);
                JsValue sceneDef = StoryJs.ListOf(S(chapter, "scenes")).Find(scene => S(scene, "id").Text == id);
                PlaySet(m, sceneDef, m.LifeAt(n, 5, effects, fell));
            }
        });

        [Test]
        public void TheHomecomingTheGirlComesToHimIfHeWaited() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue chapter = m.ChapterN(6);
            JsValue sceneDef = StoryJs.ListOf(S(chapter, "scenes")).Find(scene => S(scene, "id").Text == "liaodong-homecoming");
            PlaySet(m, sceneDef, m.LifeAt(6, 5, FamilyEffects(Flags("married", "waitedForAhe"))));
        });

        [Test]
        public void TheRunnerQueuesASceneAfterItsCardAFatalScenesBeforeItsPage()
        {
            var m = new StoryMachine();
            // Ulsan: the drill ground plays as soon as the card of Jin at the pole is answered.
            JsValue ulsan = m.ChapterN(5);
            var battles = new Dictionary<string, IStoryBattle>();
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Chapters))
            {
                JsValue id = StoryJs.Opt(each, "battle");
                if (id.Kind == JsKind.String) battles[id.Text] = new StubBattle(id.Text);
            }
            StoryRun run = m.Runner.CreateChapterRun(m.LifeAt(4), ulsan, battles, m.Chapters.Comrades, m.Chapters.Flashbacks);
            Assert.AreEqual("ulsan-shimenzhai", S(m.Runner.Current(run).Card, "id").Text);
            m.Runner.Answer(run, 1);
            Assert.AreEqual("ulsan-jin", S(m.Runner.Current(run).Card, "id").Text);
            m.Runner.Answer(run, 0);
            Assert.AreEqual("scene", m.Runner.Current(run).Kind);
            Assert.AreEqual("ulsan-drillground", S(m.Runner.Current(run).Scene, "id").Text);
            Assert.AreEqual("card", m.Runner.SceneDone(run).Kind);
            // He goes to the drill ground: his own execution staged, then his page.
            StoryRun fatal = m.Runner.CreateChapterRun(m.LifeAt(4), ulsan, battles, m.Chapters.Comrades);
            m.Runner.Answer(fatal, 0);
            Assert.AreEqual("ulsan-drillground-self", S(m.Runner.Current(fatal).Scene, "id").Text);
            Assert.AreEqual("dead", m.Runner.SceneDone(fatal).Kind);
            // Sarhu: the pole as the oath is read.
            JsValue sarhu = m.ChapterN(7);
            StoryRun oath = m.Runner.CreateChapterRun(m.LifeAt(6), sarhu, battles, m.Chapters.Comrades);
            while (m.Runner.Current(oath).Kind == "card" && S(m.Runner.Current(oath).Card, "id").Text != "sarhu-oath") m.Runner.Answer(oath, 0);
            m.Runner.Answer(oath, 0);
            Assert.AreEqual("sarhu-pole", S(m.Runner.Current(oath).Scene, "id").Text);
        }

        [Test]
        public void TheRunnersFinaleBeforeTheLastPage() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue hun = m.ChapterN(8);
            var battles = new Dictionary<string, IStoryBattle>();
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Chapters))
            {
                JsValue id = StoryJs.Opt(each, "battle");
                if (id.Kind == JsKind.String) battles[id.Text] = new StubBattle(id.Text);
            }
            foreach (bool fell in new[] { true, false })
            {
                StoryRun last = m.Runner.CreateChapterRun(m.LifeAt(7), hun, battles, m.Chapters.Comrades, m.Chapters.Flashbacks);
                while (m.Runner.Current(last).Kind == "card") m.Runner.Answer(last, 0);
                // (An officer by now: the camp's deploy screen first, taken as it stands.)
                if (m.Runner.Current(last).Kind == "deploy") m.Runner.DeployMen(last);
                Assert.AreEqual("battle", m.Runner.Current(last).Kind);
                m.Runner.BattleDone(last, StoryJs.Obj(("hero", Str(fell ? "out" : "alive")), ("leftPlace", JsValue.False), ("won", JsValue.False), ("comrades", StoryJs.Obj())));
                for (int guard = 0; guard < 40 && m.Runner.Current(last).Kind != "finale"; guard += 1)
                {
                    StoryNow now = m.Runner.Current(last);
                    if (now.Kind == "card") m.Runner.Answer(last, 0);
                    else if (now.Kind == "scene") m.Runner.SceneDone(last);
                }
                StoryNow finale = m.Runner.Current(last);
                Assert.AreEqual("finale", finale.Kind, fell ? "fallen: the finale" : "through it: the finale");
                Assert.IsTrue(StoryJs.ListOf(finale.Flashbacks).Count > 0);
                StoryNow page = m.Runner.FinaleDone(last);
                Assert.AreEqual("dead", page.Kind);
                Assert.IsTrue(StoryJs.Truthy(S(page.Page, "finale")));
                Assert.AreEqual(fell ? "battle" : "lived", S(page.Page, "kind").Text);
            }
        });

        private static List<string> FinaleIds(StoryMachine m, JsValue life)
        {
            var ids = new List<string>();
            foreach (FinaleShot shot in m.Finale.Shots(life, m.Chapters.Flashbacks)) ids.Add(shot.Id ?? shot.Kind);
            return ids;
        }

        [Test]
        public void TheFinalesFlashbacksTheSameForALifeDifferentBetweenLives()
        {
            var m = new StoryMachine();
            CollectionAssert.AreEqual(FinaleIds(m, m.LifeAt(8)), FinaleIds(m, m.LifeAt(8)), "the same life sees the same");
            var lives = new Dictionary<string, JsValue>
            {
                ["plain"] = m.LifeAt(8),
                ["family"] = m.LifeAt(8, 5, StoryJs.Obj(("family", StoryJs.Obj(("wife", JsValue.True), ("son", JsValue.True), ("daughter", JsValue.True))),
                    ("flags", Flags("married", "waitedForAhe", "letterRead", "aheWarmedHands")))),
                ["jin"] = m.LifeAt(8, 9, StoryJs.Obj(("flags", Flags("jinExecuted", "single")), ("dies", Dies(("jin", "executed"))))),
                ["dead"] = m.LifeAt(8, 13, StoryJs.Obj(("dies", Dies(("wang", "killed"), ("lou", "killed"), ("ye", "killed"), ("he", "killed"))))),
                ["otherMan"] = m.LifeAt(8, 77),
            };
            var seen = new Dictionary<string, List<string>>();
            foreach (var pair in lives) seen[pair.Key] = FinaleIds(m, pair.Value);
            var distinct = new HashSet<string>();
            foreach (var ids in seen.Values) distinct.Add(string.Join(",", ids));
            Assert.AreEqual(lives.Count, distinct.Count, "each life its own");
            List<List<string>> keep = m.Finale.Keep();
            foreach (var pair in lives)
            {
                JsValue life = pair.Value;
                var (drawn, last) = m.Finale.Flashbacks(life, m.Chapters.Flashbacks);
                // Only what the life allows.
                foreach (JsValue entry in drawn)
                    Assert.IsTrue(StoryJs.Truthy(StoryJs.Coalesce(m.Kit.Call(StoryJs.Get(entry, "when"), life), JsValue.True)), pair.Key + ": " + S(entry, "id").Text + " is this life's");
                // His brother, always.
                Assert.IsTrue(drawn.Exists(entry => keep[0].Contains(S(entry, "id").Text)), pair.Key + ": his brother");
                // One of the slightly beautiful moments.
                Assert.IsTrue(drawn.Exists(entry => StoryJs.Same(StoryJs.Opt(entry, "tone"), "beautiful")), pair.Key + ": a beautiful moment");
                // In the order he lived them.
                var years = new List<double>();
                foreach (JsValue entry in drawn)
                {
                    JsValue year = StoryJs.Opt(m.Finale.MemoryOf(S(entry, "id").Text), "year");
                    years.Add(year.IsNullish ? 0 : year.Number);
                }
                var sorted = new List<double>(years);
                sorted.Sort();
                CollectionAssert.AreEqual(sorted, years, pair.Key + ": in order");
                // The last lines: the waist tag, then the letter (read to him, or never).
                var lastIds = new List<string>();
                foreach (JsValue entry in last) lastIds.Add(S(entry, "id").Text);
                CollectionAssert.AreEqual(new[] { "fb-last-tag", StoryJs.Truthy(S(life, "flags", "letterRead")) ? "fb-last-letter" : "fb-last-unread" }, lastIds);
                // Every moment has its set.
                foreach (FinaleShot shot in m.Finale.Shots(life, m.Chapters.Flashbacks))
                    if (shot.Set != null) Assert.IsFalse(m.Sets.SetOf(shot.Set).IsNullish, pair.Key + ": " + shot.Id + " on set " + shot.Set);
            }
            Assert.Contains("fb-jin-pole", seen["jin"], "Jin at the pole, if he died there");
            Assert.IsTrue(!seen["plain"].Contains("fb-jin-pole") && !seen["dead"].Contains("fb-jin-pole"), "not if he did not");
            Assert.IsTrue(seen["family"].Exists(id => keep[2].Contains(id)), "the family, if he had one");
            Assert.IsFalse(seen["plain"].Exists(id => System.Array.IndexOf(new[] { "fb-cotton", "fb-children", "fb-ahe-wait", "fb-ahe-lift", "fb-ahe-hands" }, id) >= 0), "no family he never had");
            Assert.IsTrue(seen["dead"].Exists(id => keep[3].Contains(id)), "a comrade who died");
            // The shots: the field first, returns to it between, the last field on the tag, the letter on black last.
            foreach (var ids in seen.Values)
            {
                Assert.AreEqual("field", ids[0]);
                Assert.IsTrue(ids.FindAll(id => id == "field").Count >= 2);
                Assert.AreEqual("fb-last-tag", ids[ids.Count - 2]);
                Assert.Contains(ids[ids.Count - 1], new[] { "fb-last-letter", "fb-last-unread" });
            }
        }

        [Test]
        public void TheFinalePlaysToItsEnd()
        {
            var m = new StoryMachine();
            JsValue life = m.LifeAt(8, 5, StoryJs.Obj(("family", StoryJs.Obj(("wife", JsValue.True), ("son", JsValue.True), ("daughter", JsValue.True))),
                ("flags", Flags("married", "waitedForAhe", "letterRead", "jinExecuted")), ("dies", Dies(("jin", "executed")))), "shen", "lou");
            List<FinaleShot> shots = m.Finale.Shots(life, m.Chapters.Flashbacks);
            double en = m.Finale.Seconds(shots, "en"), zh = m.Finale.Seconds(shots, "zh");
            Assert.IsTrue(en > 60 && en < 300 && zh > 60 && zh < 300, "two to four minutes or so (" + en.ToString("F0") + " s, " + zh.ToString("F0") + " s)");
            foreach (string language in new[] { "en", "zh" })
            {
                FinalePlay play = StoryFinale.CreatePlay(shots, language);
                var begun = new List<int>();
                bool darkBetween = true;
                for (double t = 0; t < 400 && !play.Done; t += 0.05)
                {
                    foreach (FinaleDue due in m.Finale.Step(play, 0.05)) if (due.Shot.HasValue) begun.Add(due.Shot.Value);
                    FinaleView look = m.Finale.Look(play);
                    foreach (double v in new[] { look.Black, look.Grey, look.Dim, look.Vignette }) Assert.IsTrue(v >= 0 && v <= 1, "look " + v);
                    // (A shot opens out of the dark: just after it begins, the screen is black.)
                    if (begun.Count > 1 && play.Into < 0.05 && look.Black < 0.9 && !shots[play.Index].First) darkBetween = false;
                    if (play.Index == shots.Count - 1) Assert.AreEqual(1, look.Black, "the letter on black");
                }
                Assert.IsTrue(play.Done, language + ": played to its end");
                var all = new List<int>();
                for (int i = 0; i < shots.Count; i++) all.Add(i);
                CollectionAssert.AreEqual(all, begun);
                Assert.IsTrue(darkBetween, "dark between the shots");
            }
        }

        [Test]
        public void EverySetOfTheFinaleIsBuiltAndPosedForItsLife() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = m.LifeAt(8, 5, StoryJs.Obj(("family", StoryJs.Obj(("wife", JsValue.True), ("son", JsValue.True), ("daughter", JsValue.True))),
                ("flags", Flags("married", "waitedForAhe", "letterRead", "jinExecuted")), ("dies", Dies(("jin", "executed")))), "shen", "lou");
            foreach (FinaleShot shot in m.Finale.Shots(life, m.Chapters.Flashbacks))
            {
                if (shot.Set == null) continue;
                StorySetup setup = m.Sets.Setup(m.Sets.SetOf(shot.Set), life, shot.Year ?? 1621, shot.Kind == "memory", 1, shot.Alias);
                World world = Engine.Sim.CreateWorld(StoryMachine.T, setup.Fighters, setup.Options);
                var figures = m.Stage.StageSetFigures(world, setup.Figures.ConvertAll(figure => figure.Copy()));
                for (double t = 0; t < 1; t += 1.0 / 30) { Engine.Sim.Advance(world, 1.0 / 30, (current, dt) => { }); m.Stage.PoseSetFigures(world, figures, t); }
                Assert.IsTrue(Finite(world), (shot.Id ?? shot.Kind) + ": no NaN");
            }
            // The field after: his comrades who fell in this battle lie by him; one who died long ago does not.
            StorySetup field = m.Sets.Setup(m.Sets.SetOf("field"), life, 1621);
            Assert.IsTrue(field.Comrades.ContainsKey("shen") && field.Comrades.ContainsKey("lou"));
            Assert.IsFalse(field.Comrades.ContainsKey("jin"));
        });

        [Test]
        public void MenStandingInASceneStandAtEase() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = m.LifeAt(5, 5, StoryJs.Obj(("flags", Flags("jinExecuted")), ("dies", Dies(("jin", "executed")))));
            StorySetup setup = m.Sets.Setup(m.Sets.SetOf("drillGround"), life, 1595);
            World world = Engine.Sim.CreateWorld(StoryMachine.T, setup.Fighters, setup.Options);
            var figures = m.Stage.StageSetFigures(world, setup.Figures.ConvertAll(figure => figure.Copy()));
            for (double t = 0; t < 2.5; t += 1.0 / 30) { Engine.Sim.Advance(world, 1.0 / 30, (current, dt) => { }); m.Stage.PoseSetFigures(world, figures, t); }
            foreach (SceneFigure figure in figures.FindAll(each => each.Pose == "stand")) Assert.AreEqual(FighterStates.Up, world.Fighters[figure.Index].State);
        });

        [Test]
        public void TheDeadLieAsTheyFell() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            StorySetup setup = m.Sets.Setup(m.Sets.SetOf("flatsAfter"), m.LifeAt(1), 1587);
            World world = Engine.Sim.CreateWorld(StoryMachine.T, setup.Fighters, setup.Options);
            var figures = m.Stage.StageSetFigures(world, setup.Figures.ConvertAll(figure => figure.Copy()));
            for (double t = 0; t < 3; t += 1.0 / 30) { Engine.Sim.Advance(world, 1.0 / 30, (current, dt) => { }); m.Stage.PoseSetFigures(world, figures, t); }
            foreach (SceneFigure figure in figures.FindAll(each => each.Pose == "lie")) Assert.AreEqual(FighterStates.Out, world.Fighters[figure.Index].State);
        });
    }
}
