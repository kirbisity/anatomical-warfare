// test/story-deploy.test.js (slice B3-S2), its eight cases: the same battles, grades, choices, assertions and tolerances. `deepEqual` of two setups is by
// value over what a setup holds: its men (their inputs), the world createWorld makes of it (SnapshotCodec.Save's sha256), its slot, squad, comrades, names,
// player and view. The third case is the chapter machine's (runner.js createChapterRun, storyCurrent, storyAnswer, storyDeploy: lane B3-S3): Inconclusive.
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Game.Control;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StoryDeployPortedTests
    {
        private static StoryBattle Battle(string id) => StoryBattleFixture.Battle(id);

        private static StorySetup Setup(StoryBattle battle, JsValue life, double seed, string formation = null, string post = null, bool deploy = false)
        {
            if (!deploy) return battle.Setup(life, seed);
            var entries = new List<(string, JsValue)>();
            if (formation != null) entries.Add(("formation", JsValue.Of(formation)));
            if (post != null) entries.Add(("post", JsValue.Of(post)));
            return battle.Setup(life, seed, new StorySetupOptions { Deploy = StoryJs.Obj(entries.ToArray()) });
        }

        /// <summary>:25 graded(battle, grade): storyNorthLife at the grade's scope, with the grade.</summary>
        private static JsValue Graded(StoryBattle battle, string grade)
        {
            string scope = StoryBattleFixture.Ranks.Value.RankOf(grade).Scope;
            JsValue life = StoryBattleFixture.Life(battle, scope, "front");
            StoryJs.Set(life, "grade", JsValue.Of(grade));
            return life;
        }

        private static double MinApart(double[][] places)
        {
            double min = double.PositiveInfinity;
            for (int i = 0; i < places.Length; i++)
                for (int j = i + 1; j < places.Length; j++) min = Math.Min(min, JsMath.Hypot(places[i][0] - places[j][0], places[i][1] - places[j][1]));
            return min;
        }

        private static JsValue Offer(StoryBattle battle, JsValue life) => StoryBattleFixture.Deploy.Value.Offer(battle.AsValue(), life);

        private static JsValue Resolve(StoryBattle battle, JsValue life, JsValue chosen) => StoryBattleFixture.Deploy.Value.Resolve(battle.AsValue(), life, chosen);

        private static JsValue Choice(string formation, string post = null, bool hasPost = true)
        {
            var entries = new List<(string, JsValue)>();
            if (formation != null) entries.Add(("formation", JsValue.Of(formation)));
            if (hasPost && post != null) entries.Add(("post", JsValue.Of(post)));
            return StoryJs.Obj(entries.ToArray());
        }

        private static List<string> Ids(JsValue options)
        {
            var ids = new List<string>();
            foreach (JsValue option in StoryJs.ListOf(options)) ids.Add(StoryJs.Get(option, "id").Text);
            return ids;
        }

        private static string Json(JsValue v) => StoryJs.Stringify(v);

        private static string Layout(double[][] layout)
        {
            var text = new StringBuilder();
            foreach (double[] at in layout) text.Append('[').Append(string.Join(",", Array.ConvertAll(at, Js.NumberToString))).Append(']');
            return text.ToString();
        }

        private static string Guns(IReadOnlyList<GunOrder> guns)
        {
            var text = new StringBuilder();
            if (guns == null) return "none";
            foreach (GunOrder g in guns)
                text.Append(g.Kind).Append('|').Append(g.At == null ? "-" : string.Join(",", g.At)).Append('|').Append(g.Facing == null ? "-" : string.Join(",", g.Facing))
                    .Append('|').Append(g.Arc).Append('|').Append(g.Crew == null ? "-" : string.Join(",", g.Crew)).Append('|').Append(g.Load).Append('|').Append(g.Corner).Append('|').Append(g.Rounds).Append(';');
            return text.ToString();
        }

        /// <summary>A setup as `strip` leaves it (without its `deploy`), by value: the same text is the same setup.</summary>
        private static string Stripped(StorySetup setup)
        {
            var text = new StringBuilder();
            foreach (StoryFighter f in setup.Fighters) text.Append(f.Corner).Append(JsPlain.Sorted(f.Inputs)).Append('\n');
            var codec = new SnapshotCodec(StoryBattleFixture.T);
            text.Append(StorySetupProofTests.Sha(StoryBattleFixture.Made(setup), codec));
            text.Append('|').Append(setup.Player).Append('|').Append(setup.Slot.HasValue ? setup.Slot.Value.X + "," + setup.Slot.Value.Z : "-");
            text.Append('|').Append(setup.Squad == null ? "-" : string.Join(",", setup.Squad));
            foreach (var c in setup.Comrades) text.Append('|').Append(c.Key).Append('=').Append(c.Value);
            foreach (JsValue n in setup.Names) text.Append('|').Append(Json(n));
            text.Append('|').Append(Json(setup.View)).Append('|').Append(setup.Storm);
            return text.ToString();
        }

        private static World MadeOf(StorySetup setup) => StoryBattleFixture.Made(setup);

        private static void AllFinite(World world)
        {
            foreach (Fighter f in world.Fighters) Assert.That(double.IsFinite(f.X[Hacs.Sim.P.Pelvis * 3]), Is.True);
        }

        /// <summary>:30 the deploy screen is a man of rank's: none below the 哨长 at Liaodong; at Sarhu the post an officer's, the order of march a 把总's.</summary>
        [Test]
        public void TheDeployScreenIsAManOfRanksNoneBelowTheShaozhangAtLiaodongAtSarhuThePostAnOfficersTheOrderOfMarchABazongs()
        {
            StoryBattle liaodong = Battle("liaodong"), sarhu = Battle("sarhu");
            foreach (string grade in new[] { "bing", "jiazhang", "duizhang" }) Assert.That(Offer(liaodong, Graded(liaodong, grade)).Kind, Is.EqualTo(JsKind.Null), grade);
            JsValue chief = Offer(liaodong, Graded(liaodong, "shaozhang"));
            Assert.That(Ids(StoryJs.Get(chief, "formations")), Is.EqualTo(new[] { "line", "support", "square" }));
            Assert.That(Json(StoryJs.Get(chief, "defaults")), Is.EqualTo(Json(Choice("line", "chief"))));
            Assert.That(Offer(sarhu, Graded(sarhu, "shaozhang")).Kind, Is.EqualTo(JsKind.Null));
            JsValue officer = Offer(sarhu, Graded(sarhu, "shaoguan"));
            Assert.That(StoryJs.Get(officer, "formations").Kind, Is.EqualTo(JsKind.Null), "the column's order is not his");
            Assert.That(StoryJs.Get(StoryJs.Get(officer, "ordered"), "id").Text, Is.EqualTo("file"), "he is told it: in file, as Liu Ting had it");
            Assert.That(Ids(StoryJs.Get(officer, "posts")), Is.EqualTo(new[] { "head", "middle", "tail" }));
            Assert.That(StoryJs.Truthy(StoryJs.Get(Offer(sarhu, Graded(sarhu, "bazong")), "formations")), Is.True);
            // Every option named and noted both ways.
            foreach (StoryBattle battle in new[] { liaodong, sarhu })
            {
                var options = new List<JsValue>();
                options.AddRange(StoryJs.ListOf(StoryJs.Get(StoryJs.Get(battle.Deploy, "formations"), "options")));
                options.AddRange(StoryJs.ListOf(StoryJs.Get(StoryJs.Get(battle.Deploy, "posts"), "options")));
                foreach (JsValue option in options)
                    Assert.That(StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "name"), "zh")) && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "name"), "en"))
                        && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "note"), "zh")) && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "note"), "en")), Is.True, battle.Id + " " + StoryJs.Get(option, "id").Text);
            }
        }

        /// <summary>:55 a choice is read only where it is his and holds; the rest is the battle's defaults.</summary>
        [Test]
        public void AChoiceIsReadOnlyWhereItIsHisAndHoldsTheRestIsTheBattlesDefaults()
        {
            StoryBattle liaodong = Battle("liaodong"), sarhu = Battle("sarhu");
            JsValue chief = Graded(liaodong, "shaozhang");
            string Want(string formation, string post) => Json(StoryJs.Obj(("formation", formation == null ? JsValue.Null : JsValue.Of(formation)), ("post", post == null ? JsValue.Null : JsValue.Of(post))));
            Assert.That(Json(Resolve(liaodong, chief, JsValue.Null)), Is.EqualTo(Want("line", "chief")));
            Assert.That(Json(Resolve(liaodong, chief, Choice("square", "right"))), Is.EqualTo(Want("square", "right")));
            // The second line is only in the formation that has one.
            Assert.That(Json(Resolve(liaodong, chief, Choice("line", "second"))), Is.EqualTo(Want("line", "chief")));
            Assert.That(Ids(StoryDeploy.PostsIn(StoryJs.Get(liaodong.Deploy, "posts"), JsValue.Of("support"))), Is.EqualTo(new[] { "chief", "right", "left", "second" }));
            Assert.That(Json(Resolve(liaodong, chief, Choice("wedge"))), Is.EqualTo(Want("line", "chief")));
            // A squad leader's pick is nobody's: the patrol stands as history had it, he where his rank stands him.
            Assert.That(Json(Resolve(liaodong, Graded(liaodong, "duizhang"), Choice("square", "right"))), Is.EqualTo(Want("line", null)));
            // An officer below the 把总 picks his post, not the column's order.
            Assert.That(Json(Resolve(sarhu, Graded(sarhu, "shaoguan"), Choice("closed", "tail"))), Is.EqualTo(Want("file", "tail")));
        }

        /// <summary>:69 the runner: the deploy phase after the before-cards, where offered; his choice builds the battle; none for a soldier.</summary>
        [Test]
        public void TheRunnerTheDeployPhaseAfterTheBeforeCardsWhereOfferedHisChoiceBuildsTheBattleNoneForASoldier()
        {
            Assert.Inconclusive("waits on B3-S3: the chapter machine (runner.js createChapterRun, storyCurrent, storyAnswer, storyDeploy; storyBattleSetup is B3-S2's StoryBattleRunner.BattleSetup)");
        }

        /// <summary>:92 Liaodong's formations: the same 49 men, no man in another's place, the line as it always stood; the posts where they say.</summary>
        [Test]
        public void LiaodongsFormationsTheSame49MenNoManInAnothersPlaceTheLineAsItAlwaysStoodThePostsWhereTheySay()
        {
            var liaodong = (LiaodongBattle)Battle("liaodong");
            JsValue life = Graded(liaodong, "shaozhang");
            StorySetup plain = liaodong.Setup(StoryBattleFixture.Life(liaodong, "squadLeader", "front"), 4);
            StorySetup line = Setup(liaodong, StoryBattleFixture.Life(liaodong, "squadLeader", "front"), 4, "line", deploy: true);
            Assert.That(Layout(line.Options.Formation["red"].Layout), Is.EqualTo(Layout(plain.Options.Formation["red"].Layout)), "the default is the patrol as it stood");
            double floor = MinApart(plain.Options.Formation["red"].Layout);
            foreach (string formation in new[] { "line", "support", "square" })
            {
                StorySetup setup = Setup(liaodong, life, 4, formation, deploy: true);
                Assert.That(setup.Fighters.FindAll(e => e.Corner == "red").Count, Is.EqualTo(49), formation);
                Assert.That(MinApart(setup.Options.Formation["red"].Layout), Is.GreaterThanOrEqualTo(floor - 1e-9), formation + ": no closer than the squad's own spacing");
                // Built and stood up: every man in his place.
                AllFinite(MadeOf(setup));
            }
            var support = liaodong.SquadsOf("support").Squads;
            // The second line in the forward squads' files, behind them by a squad's depth and the gap.
            for (int i = 0; i < 2; i++) Assert.That(support[i + 2].At[1], Is.EqualTo(support[i].At[1]));
            Assert.That(support.Count - 2, Is.EqualTo(2));
            Assert.That(support[0].At[0] - support[2].At[0], Is.GreaterThan(LiaodongBattle.SupportGapMetres));
            // The square's four faces, the 哨长 in its middle.
            var faces = liaodong.SquadsOf("square").Squads;
            var wanted = new[] { new[] { 0.0, -1 }, new[] { 1.0, 0 }, new[] { 0.0, 1 }, new[] { -1.0, 0 } };
            Assert.That(faces.Count, Is.EqualTo(4));
            for (int i = 0; i < 4; i++) Assert.That(faces[i].Face, Is.EqualTo(wanted[i]));
            // His post: the right squad is the one furthest to the line's right (+z facing +x), the left the furthest left.
            foreach (string formation in new[] { "line", "support", "square" })
            {
                StorySlot right = Setup(liaodong, life, 4, formation, "right", true).Slot.Value;
                StorySlot left = Setup(liaodong, life, 4, formation, "left", true).Slot.Value;
                StorySlot chief = Setup(liaodong, life, 4, formation, "chief", true).Slot.Value;
                Assert.That(right.Z > chief.Z && left.Z < chief.Z, Is.True, formation + ": right of the middle and left of it");
            }
            StorySlot second = Setup(liaodong, life, 4, "support", "second", true).Slot.Value;
            StorySlot forward = Setup(liaodong, life, 4, "support", "left", true).Slot.Value;
            Assert.That(second.X, Is.LessThan(forward.X), "the second line behind the first");
        }

        /// <summary>:123 Sarhu: the closed column four abreast on the valley floor and half as long; at the head an officer rides a household horse.</summary>
        [Test]
        public void SarhuTheClosedColumnFourAbreastOnTheValleyFloorAndHalfAsLongAtTheHeadAnOfficerRidesAHouseholdHorse()
        {
            StoryBattle sarhu = Battle("sarhu");
            JsValue life = Graded(sarhu, "bazong");
            double Span(StorySetup setup)
            {
                double max = double.NegativeInfinity, min = double.PositiveInfinity;
                double[][] layout = setup.Options.Formation["red"].Layout;
                for (int i = 0; i < layout.Length; i++)
                {
                    if (setup.Fighters[i].Inputs.Mounted == true) continue;
                    max = Math.Max(max, layout[i][1]);
                    min = Math.Min(min, layout[i][1]);
                }
                return max - min;
            }
            StorySetup file = Setup(sarhu, life, 2, "file", deploy: true);
            StorySetup closed = Setup(sarhu, life, 2, "closed", deploy: true);
            Assert.That(Span(closed), Is.LessThan(Span(file) * 0.6), "closed " + Span(closed) + " m against " + Span(file) + " m");
            // (Red's layout is the world mirrored: x = -back.)
            foreach (double[] at in closed.Options.Formation["red"].Layout) Assert.That(-at[0] > SarhuBattle.HillsideFrom && -at[0] < SarhuBattle.RidgeFrom, Is.True);
            World plainWorld = MadeOf(file);
            StorySetup head = Setup(sarhu, life, 2, null, "head", true);
            World world = MadeOf(head);
            Fighter hero = world.Fighters[head.Player];
            Assert.That(hero.Mount, Is.Not.Null, "he rides");
            Assert.That(hero.Body.Inputs.Outfit.Kind, Is.EqualTo("mingElite"), "in his own coat");
            Assert.That(world.Horses.Count, Is.EqualTo(plainWorld.Horses.Count), "the household's horses, not one more");
            // A comrade put in a rider's place rides too, in the rider's harness where his own coat is no rider's.
            foreach (var entry in head.Comrades)
            {
                if (head.Fighters[entry.Value].Inputs.Mounted != true) continue;
                Assert.That(world.Fighters[entry.Value].Mount, Is.Not.Null, "a comrade in a rider's place rides");
            }
            // In the middle or the tail he marches.
            foreach (string post in new[] { "middle", "tail" })
            {
                StorySetup afoot = Setup(sarhu, life, 2, null, post, true);
                Assert.That(MadeOf(afoot).Fighters[afoot.Player].Mount, Is.Null, post);
            }
        }

        /// <summary>:154 the Hun River: the camp's order a 把总's, the face an officer's; the defaults the camp as it stood.</summary>
        [Test]
        public void TheHunRiverTheCampsOrderABazongsTheFaceAnOfficersTheDefaultsTheCampAsItStood()
        {
            StoryBattle hunriver = Battle("hunriver");
            Assert.That(Offer(hunriver, Graded(hunriver, "shaozhang")).Kind, Is.EqualTo(JsKind.Null));
            JsValue officer = Offer(hunriver, Graded(hunriver, "shaoguan"));
            Assert.That(StoryJs.Get(officer, "formations").Kind, Is.EqualTo(JsKind.Null));
            Assert.That(StoryJs.Get(StoryJs.Get(officer, "ordered"), "id").Text, Is.EqualTo("stood"));
            Assert.That(Ids(StoryJs.Get(officer, "posts")), Is.EqualTo(new[] { "main", "rear", "side", "reserve" }));
            JsValue commander = Offer(hunriver, Graded(hunriver, "bazong"));
            Assert.That(Ids(StoryJs.Get(commander, "formations")), Is.EqualTo(new[] { "stood", "square", "reserve" }));
            Assert.That(Json(StoryJs.Get(commander, "defaults")), Is.EqualTo(Json(Choice("stood", "main"))));
            var every = new List<JsValue>();
            every.AddRange(StoryJs.ListOf(StoryJs.Get(StoryJs.Get(hunriver.Deploy, "formations"), "options")));
            every.AddRange(StoryJs.ListOf(StoryJs.Get(StoryJs.Get(hunriver.Deploy, "posts"), "options")));
            foreach (JsValue option in every)
                Assert.That(StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "name"), "zh")) && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "name"), "en"))
                    && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "note"), "zh")) && StoryJs.Truthy(StoryJs.Get(StoryJs.Get(option, "note"), "en")), Is.True, StoryJs.Get(option, "id").Text);
            // The reserve's post only with a reserve.
            string Want(string formation, string post) => Json(Choice(formation, post));
            Assert.That(Json(Resolve(hunriver, Graded(hunriver, "bazong"), Choice("square", "reserve"))), Is.EqualTo(Want("square", "main")));
            Assert.That(Json(Resolve(hunriver, Graded(hunriver, "shaoguan"), Choice("reserve", "rear"))), Is.EqualTo(Want("stood", "rear")));

            // The defaults, chosen or not, build the camp exactly as it stood before there was a choice (every rank's).
            foreach (string rank in new[] { "soldier", "squadLeader", "officer" })
            {
                StorySetup plain0 = hunriver.Setup(StoryBattleFixture.Life(hunriver, rank, "front"), 3);
                StorySetup chosen = Setup(hunriver, StoryBattleFixture.Life(hunriver, rank, "front"), 3, "stood", "main", true);
                Assert.That(Stripped(chosen), Is.EqualTo(Stripped(plain0)), rank);
            }
            JsValue life = Graded(hunriver, "bazong");
            StorySetup plain = hunriver.Setup(life, 3);
            Assert.That(Stripped(Setup(hunriver, life, 3, "stood", "main", true)), Is.EqualTo(Stripped(plain)));
            double[][] redLayout = plain.Options.Formation["red"].Layout;
            for (int i = 0; i < HunRiverBattle.Camp.Length; i++)
                Assert.That(new[] { redLayout[i][0], redLayout[i][1] }, Is.EqualTo(new[] { -HunRiverBattle.Camp[i].X, -HunRiverBattle.Camp[i].Z }), "the camp's own places");

            // Every order and face: the same 18 men and the Jin as ever, no man nearer another than the camp already stands them, built.
            double floor = MinApart(redLayout);
            string jin = Layout(plain.Options.Formation["blue"].Layout);
            foreach (string formation in Ids(StoryJs.Get(StoryJs.Get(hunriver.Deploy, "formations"), "options")))
            {
                foreach (string post in Ids(StoryDeploy.PostsIn(StoryJs.Get(hunriver.Deploy, "posts"), JsValue.Of(formation))))
                {
                    StorySetup setup = Setup(hunriver, life, 3, formation, post, true);
                    Assert.That(setup.Fighters.FindAll(e => e.Corner == "red").Count, Is.EqualTo(18));
                    Assert.That(Layout(setup.Options.Formation["blue"].Layout), Is.EqualTo(jin), "the Jin as they stood");
                    Assert.That(Guns(setup.Options.Artillery), Is.EqualTo(Guns(plain.Options.Artillery)), "the guns and their crews");
                    Assert.That(MinApart(setup.Options.Formation["red"].Layout), Is.GreaterThanOrEqualTo(floor - 1e-9), formation + " " + post);
                    AllFinite(MadeOf(setup));
                }
            }
            // His face: the officer's place behind the face he holds; the commanders where they stood.
            StorySlot Slot(string post, string formation = "stood") => Setup(hunriver, life, 3, formation, post, true).Slot.Value;
            Assert.That(Slot("main").X > 0 && Slot("rear").X < 0 && Slot("side").Z > 3 && Math.Abs(Slot("side").X) < 2, Is.True);
            Assert.That(JsMath.Hypot(Slot("reserve", "reserve").X, Slot("reserve", "reserve").Z), Is.LessThan(3), "the reserve's in the middle");
            string Named(StorySetup setup)
            {
                var text = new StringBuilder();
                for (int i = 0; i < setup.Fighters.Count; i++)
                {
                    string name = setup.Fighters[i].Inputs.Name;
                    if (name == "Qi Jin" || name == "Tong Zhongkui" || name == "Chen Ce") text.Append(name).Append('=').Append(Layout(new[] { setup.Options.Formation["red"].Layout[i] })).Append(';');
                }
                return text.ToString();
            }
            Assert.That(Named(Setup(hunriver, life, 3, "reserve", "side", true)), Is.EqualTo(Named(plain)));
            // The square: a third man on each side; the reserve: four in the middle, off every face.
            List<double[]> Red(string formation)
            {
                var places = new List<double[]>();
                double[][] layout = Setup(hunriver, life, 3, formation, null, true).Options.Formation["red"].Layout;
                for (int i = 0; i < 18; i++) places.Add(new[] { -layout[i][0], -layout[i][1] });
                return places;
            }
            int OnSide(List<double[]> places, double sign) => places.FindAll(p => p[1] * sign > 6).Count;
            foreach (double sign in new[] { 1.0, -1.0 }) Assert.That(OnSide(Red("square"), sign), Is.EqualTo(OnSide(Red("stood"), sign) + 1));
            int Inside(List<double[]> places) => places.FindAll(p => Math.Abs(p[0]) < 2 && Math.Abs(p[1]) < 3).Count;
            Assert.That(Inside(Red("reserve")) - Inside(Red("stood")), Is.EqualTo(4));
        }

        /// <summary>:213 his coat by his grade: hemp in the file, the brigandine with a squad, the officer's coat from the 哨长 up.</summary>
        [Test]
        public void HisCoatByHisGradeHempInTheFileTheBrigandineWithASquadTheOfficersCoatFromTheShaozhangUp()
        {
            StoryLife story = StoryBattleFixture.Kit.Value.Life;
            StoryRanks ranks = StoryBattleFixture.Ranks.Value;
            var kits = new List<string>();
            foreach (StoryRank rank in ranks.Ranks) kits.Add(ranks.KitOf(StoryJs.Obj(("grade", JsValue.Of(rank.Id)), ("rank", JsValue.Of(rank.Scope)))));
            Assert.That(kits, Is.EqualTo(new[] { "mingGarrison", "mingGarrison", "mingBrigandine", "mingElite", "mingElite", "mingElite" }));
            StoryChaptersTables tables = StoryBattleFixture.Chapters.Value;
            JsValue life = story.NewLife(JsValue.Null, 3, tables.StoryFamily, tables.StoryHero);
            story.EnterChapter(life, StoryJs.At(tables.Chapters, 0), tables.Comrades);
            story.ApplyEffects(life, StoryJs.Obj(("rank", JsValue.Of("duizhang"))));
            Assert.That(StoryJs.Get(life, "kit").Text, Is.EqualTo("mingBrigandine"));
            story.ApplyEffects(life, StoryJs.Obj(("rank", JsValue.Of("shaozhang"))));
            Assert.That(StoryJs.Get(life, "rank").Text, Is.EqualTo("squadLeader"), "still a squad leader's command");
            Assert.That(StoryJs.Get(life, "kit").Text, Is.EqualTo("mingElite"), "but the officer's coat");
            Assert.That(story.HeroInputs(life).Outfit.Kind, Is.EqualTo("mingElite"));
            // Into the next chapter in it.
            story.EnterChapter(life, StoryJs.At(tables.Chapters, 1), tables.Comrades);
            Assert.That(StoryJs.Get(life, "kit").Text, Is.EqualTo("mingElite"));
            // And into a battle: Liaodong's 哨长 at his post in it.
            StoryBattle liaodong = Battle("liaodong");
            JsValue north = StoryBattleFixture.Life(liaodong, "squadLeader", "front");
            StoryJs.Set(north, "grade", JsValue.Of("shaozhang"));
            StoryJs.Set(north, "kit", StoryJs.Get(life, "kit"));
            StorySetup setup = liaodong.Setup(north, 1);
            Assert.That(setup.Fighters[setup.Player].Inputs.Outfit.Kind, Is.EqualTo("mingElite"));
        }

        /// <summary>:233 a loose horse: told of within reach of a run, the control when it stands beside him; mounted, it is his.</summary>
        [Test]
        public void ALooseHorseToldOfWithinReachOfARunTheControlWhenItStandsBesideHimMountedItIsHis()
        {
            StoryBattle liaodong = Battle("liaodong");
            StorySetup setup = liaodong.Setup(StoryBattleFixture.Life(liaodong, "officer", "front"), 1);
            World world = MadeOf(setup);
            Fighter hero = world.Fighters[setup.Player];
            var remount = new StoryRemount(StoryBattleFixture.Chapters.Value);
            Assert.That(remount.LooseHorse(world, hero), Is.Null, "every horse has its rider");
            Fighter rider = world.Fighters.Find(f => f.Mount != null);
            Horse horse = rider.Mount;
            Mounted.Unhorse(world, rider, "shot from the saddle (a test)", false);
            // It has run off and stands.
            horse.BoltUntil = -1;
            horse.Speed = 0;
            horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
            double near = remount.Near - 2;
            Hacs.Sim.Engine.Sim.PlaceFighter(hero, horse.At[0] - near, horse.At[1]);
            hero.Yaw = 0;
            StoryLooseHorse seen = remount.LooseHorse(world, hero);
            Assert.That(seen.Horse, Is.SameAs(horse));
            Assert.That(seen.Ready, Is.False, "too far to mount");
            Assert.That(seen.Ahead > near - 1 && Math.Abs(seen.Right) < 1, Is.True, "ahead of him as he faces");
            Hacs.Sim.Engine.Sim.PlaceFighter(hero, horse.At[0] - remount.Near - 3, horse.At[1]);
            Assert.That(remount.LooseHorse(world, hero), Is.Null, "beyond a run");
            Hacs.Sim.Engine.Sim.PlaceFighter(hero, horse.At[0] - StoryBattleFixture.T.Config.World.Mount.Dismount.Reach * 0.6, horse.At[1]);
            Assert.That(remount.LooseHorse(world, hero).Ready, Is.True, "beside it");
            ControlPlay play = ControlPlay.Load(name => SimFiles.Read("Data", name), StoryBattleFixture.Ai);
            Assert.That(ControlFns.DoAction(play, world, hero, "mount"), Is.True, "the horse button");
            Assert.That(hero.Mount, Is.SameAs(horse));
            Assert.That(horse.Corner, Is.EqualTo(hero.Corner), "the Jurchen's horse is his now");
            Assert.That(remount.LooseHorse(world, hero), Is.Null, "nothing to tell a man in the saddle");
        }
    }
}
