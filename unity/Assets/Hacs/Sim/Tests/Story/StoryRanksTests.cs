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
    /// test/story-ranks.test.js (slice B3-S3), its nine cases: the ladder, the merit of a battle, and the promotions the chapters give, driven through the real
    /// chapters with stub battle outcomes. The cases that play a chapter through reach the battle half's `storyBattleDone` (runner.js:499, B3-S2): they end
    /// as inconclusive at its placeholder, and run when it lands.
    /// </summary>
    public class StoryRanksTests
    {
        private static JsValue S(JsValue v, params string[] path) => StoryLifeTests.S(v, path);

        private static JsValue Num(double x) => JsValue.Of(x);

        private static JsValue Str(string x) => JsValue.Of(x);

        private static JsValue NewLife(StoryMachine m) => m.Life.NewLife(JsValue.Null, 7, m.Chapters.StoryFamily, m.Chapters.StoryHero);

        /// <summary>story-ranks.test.js:17 fought: a stub outcome in the chapters' shape: he lived and held, his side won, his living comrades all came out.</summary>
        private static JsValue Fought(JsValue life, bool won = true, double kills = 2, bool leftPlace = false, bool superiorFell = false, string hero = "alive")
        {
            JsValue comrades = StoryJs.Obj();
            foreach (JsValue each in StoryJs.ListOf(S(life, "comrades"))) if (StoryJs.Truthy(S(each, "alive"))) StoryJs.Set(comrades, S(each, "id").Text, Str("alive"));
            return StoryJs.Obj(("hero", Str(hero)), ("leftPlace", JsValue.Of(leftPlace)), ("won", JsValue.Of(won)), ("kills", Num(kills)), ("superiorFell", JsValue.Of(superiorFell)), ("comrades", comrades));
        }

        /// <summary>story-ranks.test.js:24 choose: the first choice of a card that does not end the life, unless `picks` names one by card id.</summary>
        private static int Choose(JsValue card, Dictionary<string, int> picks)
        {
            if (picks.TryGetValue(S(card, "id").Text, out int picked)) return picked;
            List<JsValue> choices = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Opt(card, "choices"), StoryJs.Arr()));
            int index = choices.FindIndex(choice => !StoryJs.Truthy(StoryJs.Opt(choice, "fatal")));
            return Math.Max(0, index);
        }

        /// <summary>story-ranks.test.js:27 play: a chapter played through with a stub outcome; returns the cards shown.</summary>
        private static List<string> Play(StoryMachine m, JsValue life, double n, Func<JsValue, JsValue> battle = null, Dictionary<string, int> picks = null)
        {
            picks ??= new Dictionary<string, int>();
            var battles = new Dictionary<string, IStoryBattle>();
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Chapters))
            {
                JsValue id = StoryJs.Opt(each, "battle");
                if (id.Kind == JsKind.String) battles[id.Text] = new StubBattle(id.Text);
            }
            StoryRun run = m.Runner.CreateChapterRun(life, m.ChapterN(n), battles, m.Chapters.Comrades);
            var shown = new List<string>();
            for (int guard = 0; guard < 400; guard += 1)
            {
                StoryNow current = m.Runner.Current(run);
                if (current.Kind == "card")
                {
                    shown.Add(S(current.Card, "id").Text);
                    m.Runner.Answer(run, Choose(current.Card, picks));
                }
                else if (current.Kind == "deploy") m.Runner.DeployMen(run);
                else if (current.Kind == "battle") m.Runner.BattleDone(run, battle != null ? battle(life) : Fought(life));
                else if (current.Kind == "scene") m.Runner.SceneDone(run);
                else break;
            }
            Assert.IsFalse(StoryJs.Truthy(S(life, "dead")), "chapter " + n + ": he died");
            return shown;
        }

        private static List<string> Grades(StoryMachine m, JsValue life, params string[] _) => new List<string>();

        [Test]
        public void TheLadderUniqueRanksLowestFirst()
        {
            var m = new StoryMachine();
            IReadOnlyList<StoryRank> ranks = m.Ranks.Ranks;
            Assert.AreEqual(ranks.Count, new HashSet<string>(Ids(ranks)).Count);
            Assert.AreEqual("bing", ranks[0].Id);
            for (int index = 0; index < ranks.Count; index++)
            {
                StoryRank rank = ranks[index];
                Assert.Contains(rank.Scope, new List<string>(m.Ranks.Scopes), rank.Id);
                Assert.IsTrue(StoryJs.Truthy(S(rank.Name, "zh")) && StoryJs.Truthy(S(rank.Name, "en")) && StoryJs.Truthy(S(rank.Leads, "zh")) && StoryJs.Truthy(S(rank.Leads, "en")), rank.Id);
                if (index == 0) continue;
                StoryRank below = ranks[index - 1];
                Assert.IsTrue(rank.Men >= below.Men && rank.From >= below.From, rank.Id);
                var scopes = new List<string>(m.Ranks.Scopes);
                Assert.IsTrue(scopes.IndexOf(rank.Scope) >= scopes.IndexOf(below.Scope), rank.Id);
                Assert.IsTrue(StoryJs.Truthy(S(rank.Take, "zh")) && StoryJs.Truthy(S(rank.Take, "en")), rank.Id);
            }
            // Every command the battles know has a rank on it.
            foreach (string scope in m.Ranks.Scopes) Assert.IsTrue(new List<StoryRank>(ranks).Exists(rank => rank.Scope == scope), scope);
        }

        private static List<string> Ids(IReadOnlyList<StoryRank> ranks)
        {
            var ids = new List<string>();
            foreach (StoryRank rank in ranks) ids.Add(rank.Id);
            return ids;
        }

        [Test]
        public void EachRankCommandsInBattleWhatItLeads() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            foreach (StoryRank rank in m.Ranks.Ranks)
            {
                JsValue life = NewLife(m);
                m.Life.ApplyEffects(life, StoryJs.Obj(("rank", Str(rank.Id))));
                m.Life.EnterChapter(life, m.ChapterN(2), m.Chapters.Comrades);
                StoryRun run = m.Runner.CreateChapterRun(life, m.ChapterN(2), null, m.Chapters.Comrades);
                StorySetup setup = m.Runner.BattleSetup(run, 1);
                World world = m.Runner.BattleWorld(setup, life);
                Fighter hero = world.Fighters[setup.Player];
                List<int> ordered = m.Runner.CommandMen(world, setup, life);
                int side = world.Fighters.FindAll(each => each.Corner == hero.Corner).Count - 1;
                if (double.IsPositiveInfinity(rank.Men)) Assert.IsNull(ordered, rank.Id + ": his whole side");
                else Assert.AreEqual(Math.Min(rank.Men, side), ordered.Count, rank.Id);
                Assert.AreEqual(rank.Scope, S(life, "rank").Text, rank.Id);
            }
        });

        [Test]
        public void TheMeritOfABattle()
        {
            var m = new StoryMachine();
            JsValue best = StoryJs.Obj(("hero", Str("alive")), ("leftPlace", JsValue.False), ("won", JsValue.True), ("kills", Num(9)), ("comrades", StoryJs.Obj(("a", Str("alive")))));
            JsValue With(params (string, JsValue)[] changes)
            {
                JsValue copy = StoryJs.Spread(best);
                foreach (var (key, value) in changes) StoryJs.Set(copy, key, value);
                return copy;
            }
            double lived = m.Ranks.MeritOf("lived"), held = m.Ranks.MeritOf("held"), won = m.Ranks.MeritOf("won"), killsMax = m.Ranks.MeritOf("killsMax"), kept = m.Ranks.MeritOf("kept");
            Assert.AreEqual(lived + held + won + killsMax + kept, m.Ranks.BattleMerit(best));
            Assert.AreEqual(lived + held + kept, m.Ranks.BattleMerit(With(("won", JsValue.False))));
            Assert.Less(m.Ranks.BattleMerit(With(("leftPlace", JsValue.True))), m.Ranks.BattleMerit(best));
            Assert.AreEqual(0, m.Ranks.BattleMerit(With(("hero", Str("out")))));
            Assert.AreEqual(0, m.Ranks.BattleMerit(With(("hero", Str("fled")))));
            Assert.AreEqual(0, m.Ranks.BattleMerit(JsValue.Null));
        }

        [Test]
        public void ALifeThatFightsWell() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = NewLife(m);
            var grades = new List<string>();
            // He buries his brother on the flats (carrying a "bandit" back would cost him the day's merit); he does not buy a post.
            var picks = new Dictionary<string, int> { ["suppression-grave"] = 1, ["liaodong-post"] = 1 };
            foreach (int n in new[] { 1, 2, 3, 4, 5, 6, 7 })
            {
                Play(m, life, n, n == 4 ? (Func<JsValue, JsValue>)(l => Fought(l, won: false)) : null, picks);
                grades.Add(m.Ranks.GradeOf(life));
            }
            CollectionAssert.AreEqual(new[] { "jiazhang", "duizhang", "shaozhang", "shaozhang", "shaozhang", "shaoguan", "bazong" }, grades);
            Assert.AreEqual("[[1,\"merit\"],[2,\"merit\"],[3,\"vacancy\"],[6,\"merit\"],[7,\"vacancy\"]]", PromotionPairs(life));
            // Pyongyang's credit, Ulsan's report and Sarhu's rout kept merit back from him.
            Assert.Greater(S(life, "withheld").Number, 0);
            Assert.AreEqual("officer", S(life, "rank").Text);
            Assert.IsTrue(m.Life.ValidLife(life));
        });

        private static string PromotionPairs(JsValue life)
        {
            var pairs = new List<JsValue>();
            foreach (JsValue each in StoryJs.ListOf(S(life, "promotions"))) pairs.Add(StoryJs.Arr(S(each, "chapter"), S(each, "how")));
            return StoryJs.Stringify(StoryJs.Arr(pairs));
        }

        [Test]
        public void TheOfficialsKeepItBack() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue carried = NewLife(m);
            Play(m, carried, 1, null, new Dictionary<string, int> { ["suppression-grave"] = 0 });
            Assert.AreEqual("bing", m.Ranks.GradeOf(carried));
            Assert.IsTrue(S(carried, "withheld").Number >= 4 && S(carried, "merit").Number == 0);
            // Byeokjegwan: his merit has earned a squad, and a household man's cousin gets it.
            JsValue life = NewLife(m);
            Play(m, life, 1, null, new Dictionary<string, int> { ["suppression-grave"] = 1 });
            m.Life.ApplyEffects(life, StoryJs.Obj(("merit", Num(10))));
            List<string> shown = Play(m, life, 4);
            Assert.Contains("byeokjegwan-passed-over", shown);
            Assert.AreEqual("jiazhang", m.Ranks.GradeOf(life));
            Assert.AreEqual(0, S(life, "merit").Number);
            Assert.IsTrue(StoryJs.Truthy(S(life, "flags", "passedOver")));
        });

        [Test]
        public void ADeadSuperiorOpensHisPlace() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = NewLife(m);
            Func<JsValue, JsValue> lost = l => Fought(l, won: false, kills: 0);
            var grave = new Dictionary<string, int> { ["suppression-grave"] = 1 };
            Play(m, life, 1, lost, grave);
            Assert.AreEqual("bing", m.Ranks.GradeOf(life));
            List<string> shown = Play(m, life, 2, l => Fought(l, won: false, kills: 0, superiorFell: true));
            Assert.Contains("wokou-promoted-jiazhang-vacancy", shown);
            Assert.AreEqual("jiazhang", m.Ranks.GradeOf(life));

            JsValue ran = NewLife(m);
            Play(m, ran, 1, lost, grave);
            Play(m, ran, 2, l => Fought(l, superiorFell: true, leftPlace: true));
            Assert.AreEqual("bing", m.Ranks.GradeOf(ran));
            JsValue third = StoryJs.Spread(ran);
            StoryJs.Set(third, "chapter", Num(3));
            Assert.IsNull(m.Ranks.PromotionDue(third, Fought(ran, leftPlace: true), true));
        });

        [Test]
        public void OnePromotionAChapterNoneBeforeARanksChapter() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = StoryJs.Obj(("chapter", Num(2)), ("grade", Str("jiazhang")), ("rank", Str("soldier")), ("merit", Num(99)), ("promotions", StoryJs.Arr()));
            JsValue alive = StoryJs.Obj(("hero", Str("alive")));
            StoryDue due = m.Ranks.PromotionDue(life, alive);
            Assert.AreEqual("duizhang", due.Rank);
            Assert.AreEqual("merit", due.How);
            JsValue taken = StoryJs.Spread(life);
            StoryJs.Set(taken, "promotions", StoryJs.Arr(StoryJs.Obj(("chapter", Num(2)))));
            Assert.IsNull(m.Ranks.PromotionDue(taken, alive));
            JsValue company = StoryJs.Spread(life);
            StoryJs.Set(company, "grade", Str("shaozhang"));
            StoryJs.Set(company, "rank", Str("squadLeader"));
            Assert.IsNull(m.Ranks.PromotionDue(company, alive), "a company only from Liaodong");

            // (The post bought: chapter 6's card, played through the stub battle.)
            JsValue buyer = NewLife(m);
            m.Life.ApplyEffects(buyer, StoryJs.Obj(("rank", Str("duizhang"))));
            Play(m, buyer, 6, null, new Dictionary<string, int> { ["liaodong-post"] = 0 });
            Assert.AreEqual("shaoguan", m.Ranks.GradeOf(buyer));
            JsValue last = StoryJs.ListOf(S(buyer, "promotions")).FindLast(_ => true);
            Assert.AreEqual("{\"chapter\":6,\"rank\":\"shaoguan\",\"how\":\"bought\"}", StoryJs.Stringify(last));
            Assert.IsTrue(StoryJs.Truthy(S(buyer, "flags", "boughtRank")));
        });

        [Test]
        public void ARankEffectByCommandAloneKeepsTheRankHeHoldsInIt()
        {
            var m = new StoryMachine();
            JsValue life = NewLife(m);
            m.Life.ApplyEffects(life, StoryJs.Obj(("rank", Str("shaozhang"))));
            m.Life.ApplyEffects(life, StoryJs.Obj(("rank", Str("squadLeader"))));
            Assert.AreEqual("shaozhang", S(life, "grade").Text);
            m.Life.ApplyEffects(life, StoryJs.Obj(("rank", Str("officer"))));
            Assert.AreEqual("shaoguan", S(life, "grade").Text);
            Assert.AreEqual("mingElite", S(life, "kit").Text);
            m.Life.ApplyEffects(life, StoryJs.Obj(("rank", Str("emperor"))));
            Assert.AreEqual("shaoguan", S(life, "grade").Text);
            Assert.AreEqual("duizhang", m.Ranks.GradeOf(StoryJs.Obj(("rank", Str("squadLeader")))));
            Assert.AreEqual("shaoguan", m.Ranks.GradeOf(StoryJs.Obj(("rank", Str("officer")), ("grade", Str("bing")))));
            JsValue lowered = StoryJs.Spread(life);
            StoryJs.Set(lowered, "grade", Str("bing"));
            Assert.IsFalse(m.Life.ValidLife(lowered));
            Assert.IsNull(m.Ranks.RankOf("nobody"));
        }

        [Test]
        public void TheRaidsBattleNamesHisSquadLeader() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            JsValue life = NewLife(m);
            m.Life.EnterChapter(life, m.ChapterN(2), m.Chapters.Comrades);
            StoryRun run = m.Runner.CreateChapterRun(life, m.ChapterN(2), null, m.Chapters.Comrades);
            StorySetup setup = m.Runner.BattleSetup(run, 1);
            Assert.IsTrue(setup.Superior.HasValue && setup.Superior.Value != setup.Player);
            Assert.AreEqual(11, setup.Squad.Count);
            World world = m.Runner.BattleWorld(setup, life);
            Assert.AreEqual(world.Fighters[setup.Player].Corner, world.Fighters[setup.Superior.Value].Corner);
            Assert.IsFalse(StoryJs.Truthy(S(m.Runner.ReadOutcome(world, setup, m.Runner.Watch(setup)), "superiorFell")));
        });
    }
}
