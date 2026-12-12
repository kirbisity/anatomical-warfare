// test/story-battles-korea.test.js (slice B3-S2), its six cases with the same lives, battles, assertions and tolerances (the first is a loop over
// the four battles, one test each here). Pyongyang's setup waits on B7 (places/pyongyang.js pyongyangPlan().outside, the ground table): where a case
// reaches it the case is Inconclusive naming B7, after the other battles' assertions have run.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StoryBattlesKoreaPortedTests
    {
        private static readonly string[] Battles = { "wokou", "pyongyang", "byeokjegwan", "ulsan" };
        private const string WaitsOnB7 = "waits on B7: places/pyongyang.js pyongyangPlan().outside and the SCENARIOS.pyongyang ground table (StoryPending.PyongyangOutside)";

        private static BodyInputs Spear() => BodyInputsClone.Of(StoryBattleFixture.T.Body.Presets["mingSpear"]);

        private static JsValue Man(string id, string en, double bond, bool alive = true, JsValue? diedAt = null) => StoryJs.Obj(
            ("id", JsValue.Of(id)), ("name", StoryName.Of(en, en)), ("born", JsValue.Of(1566)), ("inputs", StoryJs.Of(Spear())), ("rank", JsValue.Of("soldier")),
            ("alive", JsValue.Of(alive)), ("bond", JsValue.Of(bond)), ("diedAt", diedAt ?? JsValue.Null));

        /// <summary>:25 lifeOf: a life as the engine keeps one: the hero, three comrades (one dead, who must not be placed), his rank and place.</summary>
        internal static JsValue LifeOf(double n, string rank = "soldier", string place = "front") => StoryJs.Obj(
            ("hero", StoryJs.Obj(("name", StoryName.Of("英", "The Hero")), ("born", JsValue.Of(1568)), ("inputs", StoryJs.Of(Spear())))),
            ("chapter", JsValue.Of(n)), ("rank", JsValue.Of(rank)), ("place", JsValue.Of(place)),
            ("comrades", StoryJs.Arr(Man("chen", "Chen", 5), Man("wang", "Wang", 3), Man("li", "Li", 4),
                Man("zhou", "Zhou", 9, false, StoryJs.Obj(("chapter", JsValue.Of(1)), ("how", JsValue.Of("killed")))))),
            ("flags", StoryJs.Obj()), ("attempts", StoryJs.Obj()), ("lives", JsValue.Of(1)), ("record", StoryJs.Arr()));

        internal static double[] At(Fighter fighter) => new[] { fighter.X[Hacs.Sim.P.Pelvis * 3], fighter.X[Hacs.Sim.P.Pelvis * 3 + 2] };

        private static double Hypot(double a, double b) => JsMath.Hypot(a, b);

        /// <summary>The battle's setup; null (and the need named) where it waits on B7.</summary>
        private static StorySetup SetupOrWait(StoryBattle battle, JsValue life, double seed, out string waits)
        {
            waits = null;
            try
            {
                return battle.Setup(life, seed);
            }
            catch (NotPortedException e)
            {
                waits = battle.Id + " " + WaitsOnB7 + ": " + e.Message;
                return null;
            }
        }

        /// <summary>:44 each of the four battles: the hero at his slot, his living comrades beside him, 60-90 men, 20 s headless.</summary>
        [TestCaseSource(nameof(Battles))]
        public void TheHeroAtHisSlotHisLivingComradesBesideHim60To90Men20SecondsHeadless(string id)
        {
            StoryBattle battle = StoryBattleFixture.Battle(id);
            JsValue life = LifeOf(battle.N);
            StorySetup setup = SetupOrWait(battle, life, 3, out string waits);
            if (setup == null) Assert.Inconclusive(waits);
            Assert.That(setup.Fighters.Count >= 60 && setup.Fighters.Count <= 90, Is.True, setup.Fighters.Count + " men");
            World world = StoryBattleFixture.Made(setup);
            Fighter hero = world.Fighters[setup.Player];
            Assert.That(hero.Body.Inputs.Name, Is.EqualTo("The Hero"));
            Assert.That(hero.Body.Inputs.Age, Is.EqualTo(battle.Year - 1568));
            Assert.That(Hypot(At(hero)[0] - setup.Slot.Value.X, At(hero)[1] - setup.Slot.Value.Z), Is.LessThan(0.5), "the hero stands at his slot");
            var ids = new List<string>();
            foreach (var each in setup.Comrades) ids.Add(each.Key);
            ids.Sort(StringComparer.Ordinal);
            Assert.That(ids, Is.EqualTo(new[] { "chen", "li", "wang" }), "the three living comrades, not the dead one");
            foreach (var entry in setup.Comrades)
            {
                Fighter comrade = world.Fighters[entry.Value];
                Assert.That(comrade.Corner, Is.EqualTo(hero.Corner));
                Assert.That(comrade.Body.Inputs.Name, Is.EqualTo(Names(life, entry.Key)));
                double apart0 = Hypot(At(comrade)[0] - At(hero)[0], At(comrade)[1] - At(hero)[1]);
                Assert.That(apart0, Is.LessThan(3.5), entry.Key + " beside him (" + apart0.ToString("0.00") + " m)");
            }
            // The closest bond the nearest.
            double Apart(string comrade) => Hypot(At(world.Fighters[setup.Comrades[comrade]])[0] - At(hero)[0], At(world.Fighters[setup.Comrades[comrade]])[1] - At(hero)[1]);
            Assert.That(Apart("chen"), Is.LessThanOrEqualTo(Apart("wang") + 1e-9));
            // On fieldworks with relief every man stands on the ground where he is put (not inside a rampart or a hill).
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            foreach (Fighter fighter in world.Fighters)
            {
                if (fighter.Mount != null) continue;
                double ground = works != null ? FieldWorks.ReliefAt(works, At(fighter)[0], At(fighter)[1]) : 0;
                double lift = fighter.Lift ?? 0;
                Assert.That(Math.Abs(lift - ground), Is.LessThan(0.05), fighter.Id + " on the ground (" + lift.ToString("0.00") + " vs " + ground.ToString("0.00") + ")");
            }
            var still = new OrderedSet<double>();
            for (double t = 0; t < 20; t += 0.1) Hacs.Sim.Engine.Sim.Advance(world, 0.1, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryBattleFixture.Ai, current, dt, still));
            foreach (Fighter fighter in world.Fighters)
            {
                foreach (double v in fighter.X) Assert.That(double.IsFinite(v), Is.True, fighter.Id + " finite");
            }
        }

        private static string Names(JsValue life, string id)
        {
            foreach (JsValue c in StoryJs.ListOf(StoryJs.Get(life, "comrades")))
                if (StoryJs.Get(c, "id").Text == id) return StoryJs.Get(StoryJs.Get(c, "name"), "en").Text;
            throw new ArgumentException(id);
        }

        /// <summary>:79 a squad leader and an officer stand behind the front; a man in the second row behind a man in the front.</summary>
        [Test]
        public void ASquadLeaderAndAnOfficerStandBehindTheFrontAManInTheSecondRowBehindAManInTheFront()
        {
            string waits = null;
            foreach (string id in Battles)
            {
                StoryBattle battle = StoryBattleFixture.Battle(id);
                double sign = battle.Id == "wokou" ? 1 : -1;
                double? Depth(string rank, string place)
                {
                    StorySetup setup = SetupOrWait(battle, LifeOf(battle.N, rank, place), 1, out string w);
                    waits ??= w;
                    return setup == null ? (double?)null : sign * setup.Slot.Value.X;
                }
                double? soldier = Depth("soldier", "front");
                if (soldier == null) continue;
                Assert.That(Depth("soldier", "second"), Is.GreaterThan(soldier), battle.Id + ": second behind front");
                Assert.That(Depth("officer", "front"), Is.GreaterThan(soldier), battle.Id + ": the officer behind");
                Assert.That(Depth("squadLeader", "front"), Is.GreaterThan(soldier), battle.Id + ": the squad leader behind");
            }
            if (waits != null) Assert.Inconclusive(waits);
        }

        /// <summary>:89 the winter battles are fought in their own cold air.</summary>
        [Test]
        public void TheWinterBattlesAreFoughtInTheirOwnColdAir()
        {
            Config config = StoryBattleFixture.T.Config;
            Assert.That(HeatFns.ClimateOf(config, "ulsan").Air, Is.LessThanOrEqualTo(2));
            Assert.That(HeatFns.ClimateOf(config, "pyongyang").Air, Is.LessThan(0));
            Assert.That(StoryBattleFixture.Battle("ulsan").Setup(LifeOf(5), 1).Options.Place, Is.EqualTo("ulsan"));
        }

        /// <summary>:95 a wall: its face kept by a stone line, open only at its ladders, the walk at its height.</summary>
        [Test]
        public void AWallItsFaceKeptByAStoneLineOpenOnlyAtItsLaddersTheWalkAtItsHeight()
        {
            StoryWallWorks wall = StoryWalls.WallWorks(0, new double[] { -9, 9 }, 4.5, ladders: new double[] { -6, 0, 6 });
            GridWorks compiled = FieldWorks.WorksOf(new MemoTables(), new Arena { Works = wall.Works });
            Assert.That(compiled.Walls.Count, Is.EqualTo(4), "three ladders cut the line into four");
            Assert.That(Math.Abs(FieldWorks.ReliefAt(compiled, (wall.Walk[0] + wall.Walk[1]) / 2, 3) - 4.5), Is.LessThan(1e-9), "the walk at 4.5 m");
            Assert.That(FieldWorks.ReliefAt(compiled, -0.5, 3), Is.EqualTo(0), "the ground before it");
            Assert.That(wall.Works.Ladders.Count, Is.EqualTo(3));
        }

        /// <summary>:104 men at the foot of a ladder climb it to the walk.</summary>
        [Test]
        public void MenAtTheFootOfALadderClimbItToTheWalk()
        {
            StoryWallWorks wall = StoryWalls.WallWorks(0, new double[] { -9, 9 }, 4.5, ladders: new double[] { 0 });
            double[] walk = wall.Walk;
            // Three spearmen below, four men holding the walk (a drill holds them at their places: formation.js, four or more), along it away from the
            // ladder's head. (Relentless, so that they go in at once: three men alone below a wall hesitate, as men do: ai.js AI.hesitation.)
            var entries = new List<WorldEntry>();
            for (int k = 0; k < 3; k++) { BodyInputs spear = Spear(); spear.Relentless = true; entries.Add(new WorldEntry { Inputs = spear, Corner = "red" }); }
            for (int k = 0; k < 4; k++) entries.Add(new WorldEntry { Inputs = Spear(), Corner = "blue" });
            double[] blueZ = { -5, -3, 3, 5 };
            var blueLayout = new double[4][];
            for (int k = 0; k < 4; k++) blueLayout[k] = new[] { walk[0] + 1.5, blueZ[k] };
            var formation = new OrderedMap<string, SideOrder>
            {
                ["red"] = new SideOrder { Front = 0, Layout = new[] { new[] { 1.5, 1 }, new[] { 2.5, -1 }, new[] { 3.5, 0 } } },
                ["blue"] = new SideOrder { Front = 0, Layout = blueLayout, Drill = DrillAdvanceOff() },
            };
            World world = Hacs.Sim.Engine.Sim.CreateWorld(StoryBattleFixture.T, entries, StoryBattleFixture.Content.Value.Given(
                new WorldOptions { Seed = 1, Arena = new Arena { HalfX = 10, HalfZ = 9, Works = wall.Works }, Formation = formation }));
            double highest = 0;
            var still = new OrderedSet<double>();
            // (The ladder lies at the foot first: raised, then climbed.)
            for (double t = 0; t < 40; t += 0.1)
            {
                Hacs.Sim.Engine.Sim.Advance(world, 0.1, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryBattleFixture.Ai, current, dt, still));
                for (int i = 0; i < 3; i++) highest = Math.Max(highest, world.Fighters[i].Lift ?? 0);
            }
            Assert.That(highest, Is.GreaterThan(3), "climbed to " + highest.ToString("0.00") + " m");
            // And none went through the wall's line but at the ladder.
            for (int i = 0; i < 3; i++)
            {
                double[] at = At(world.Fighters[i]);
                Assert.That(at[0] < 0.05 || Math.Abs(at[1]) < 0.9 || at[0] > walk[0] - 0.1, Is.True, "red " + world.Fighters[i].Id + " at (" + at[0].ToString("0.00") + ", " + at[1].ToString("0.00") + ")");
            }
        }

        private static Drill DrillAdvanceOff()
        {
            var drill = new Drill();
            var log = (IJsKeyLogged)drill;
            log.JsKeysFrom();
            drill.Advance = false;
            log.JsSet("advance");
            return drill;
        }

        /// <summary>:132 pyongyang: the columns form up just out of the walls' aimed shot, the guns behind them in reach, the time the march's and the storm's.</summary>
        [Test]
        public void PyongyangTheColumnsFormUpJustOutOfTheWallsAimedShotTheGunsBehindThemInReachTheTimeTheMarchsAndTheStorms()
        {
            SetupOrWait(StoryBattleFixture.Battle("pyongyang"), LifeOf(3), 3, out string waits);
            if (waits != null) Assert.Inconclusive(waits);
            Assert.Fail("pyongyang's setup is made now: port story-battles-korea.test.js:132's body (PYONGYANG_1593, the guns' layout) here");
        }
    }
}
