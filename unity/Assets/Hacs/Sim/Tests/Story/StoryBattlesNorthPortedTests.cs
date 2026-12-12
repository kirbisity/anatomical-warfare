// test/story-battles-north.test.js (slice B3-S2), its five cases whole: the same battles, lives, seeds, assertions and tolerances.
using System;
using System.Collections.Generic;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StoryBattlesNorthPortedTests
    {
        private static readonly string[] Ids = { "liaodong", "sarhu", "hunriver" };

        private static StoryBattle Battle(string id) => StoryBattleFixture.Battle(id);

        private static double[] At(Fighter fighter) => StoryBattlesKoreaPortedTests.At(fighter);

        private static double Apart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        private static int Side(StorySetup setup, string corner)
        {
            int n = 0;
            foreach (StoryFighter entry in setup.Fighters) if (entry.Corner == corner) n++;
            return n;
        }

        private static JsValue NorthLife(StoryBattle battle, string rank = "squadLeader", string place = "front") => StoryBattleFixture.Life(battle, rank, place);

        /// <summary>:20 each north battle: the contract shape, its numbers at the stated ratio, every name both ways.</summary>
        [Test]
        public void EachNorthBattleTheContractShapeItsNumbersAtTheStatedRatioEveryNameBothWays()
        {
            var expected = new Dictionary<string, int[]> { ["liaodong"] = new[] { 49, 40 }, ["sarhu"] = new[] { 21, 68 }, ["hunriver"] = new[] { 18, 68 } };
            foreach (string id in Ids)
            {
                StoryBattle battle = Battle(id);
                Assert.That(battle.Id.Length > 0 && battle.N != 0 && battle.Year != 0 && StoryJs.Truthy(StoryJs.Get(battle.Title, "zh")) && StoryJs.Truthy(StoryJs.Get(battle.Title, "en")) && battle.Seconds > 0, Is.True);
                StorySetup setup = battle.Setup(NorthLife(battle), 3);
                int red = Side(setup, "red"), blue = Side(setup, "blue");
                Assert.That(new[] { red, blue }, Is.EqualTo(expected[id]), id + ": Ming and Jin");
                Assert.That(red + blue >= 60 && red + blue <= 90, Is.True, id + ": ~60-90 men (" + (red + blue) + ")");
                // Red first, then blue: the formation's layout is the side's men in order.
                for (int i = 0; i < red; i++) Assert.That(setup.Fighters[i].Corner, Is.EqualTo("red"));
                Assert.That(setup.Options.Formation["red"].Layout.Length, Is.EqualTo(red));
                Assert.That(setup.Options.Formation["blue"].Layout.Length, Is.EqualTo(blue));
                for (int index = 0; index < setup.Fighters.Count; index++)
                {
                    JsValue name = index < setup.Names.Count ? setup.Names[index] : JsValue.Undefined;
                    Assert.That(StoryJs.Truthy(StoryJs.Opt(name, "zh")) && StoryJs.Truthy(StoryJs.Opt(name, "en")), Is.True, id + ": name " + index);
                }
                Assert.That(StoryBattleFixture.T.Config.World.Heat.Climates.Held(setup.Options.Climate), Is.Not.Null, id + ": its season's air");
            }
        }

        /// <summary>:38 the hero stands where his rank puts him, his living comrades beside him, a dead one nowhere.</summary>
        [Test]
        public void TheHeroStandsWhereHisRankPutsHimHisLivingComradesBesideHimADeadOneNowhere()
        {
            foreach (string id in Ids)
            {
                StoryBattle battle = Battle(id);
                foreach (string rank in new[] { "soldier", "squadLeader", "officer" })
                {
                    JsValue life = NorthLife(battle, rank, "front");
                    StoryJs.Set(StoryJs.At(StoryJs.Get(life, "comrades"), 2), "alive", JsValue.False);
                    StorySetup setup = battle.Setup(life, 2);
                    StoryFighter hero = setup.Fighters[setup.Player];
                    Assert.That(hero.Corner, Is.EqualTo("red"));
                    Assert.That(hero.Inputs.Name, Is.EqualTo("Wu Er"));
                    // His rank's kit, or the better one his place in the line was issued (korea.js koreaKitFor).
                    var kits = new List<string> { "mingGarrison", "mingBrigandine", "mingElite" };
                    Assert.That(kits.IndexOf(hero.Inputs.Outfit.Kind), Is.GreaterThanOrEqualTo(kits.IndexOf(StoryJs.Get(life, "kit").Text)), id + " " + rank + ": at least his rank's kit");
                    Assert.That(hero.Inputs.Age, Is.EqualTo(battle.Year - 1568), "his age that year");
                    var keys = new List<string>();
                    foreach (var each in setup.Comrades) keys.Add(each.Key);
                    keys.Sort(StringComparer.Ordinal);
                    Assert.That(keys, Is.EqualTo(new[] { "a", "b" }), "the living two placed, the dead one not");
                    foreach (var entry in setup.Comrades)
                    {
                        Assert.That(setup.Fighters[entry.Value].Inputs.Name, Is.EqualTo("Comrade " + entry.Key));
                        Assert.That(setup.Fighters[entry.Value].Corner, Is.EqualTo("red"));
                    }
                    World world = StoryBattleFixture.Made(setup);
                    // He starts in his slot (a man's place is jittered by the order's `loose`), the slot is the one his rank has.
                    Assert.That(Apart(At(world.Fighters[setup.Player]), new[] { setup.Slot.Value.X, setup.Slot.Value.Z }), Is.LessThan(1), id + " " + rank + ": in his slot");
                    double max = double.NegativeInfinity;
                    var near = new List<string>();
                    foreach (var each in setup.Comrades)
                    {
                        int index = each.Value;
                        double d = Apart(At(world.Fighters[index]), At(world.Fighters[setup.Player]));
                        max = Math.Max(max, d);
                        near.Add(d.ToString("0.0"));
                    }
                    Assert.That(max, Is.LessThan(4), id + " " + rank + ": comrades beside him (" + string.Join(",", near) + ")");
                    Assert.That(setup.Squad.Count > 0 && !setup.Squad.Contains(setup.Player), Is.True, "his unit");
                }
            }
        }

        /// <summary>:63 the parts of the line: a soldier in the front of a file, a squad leader at its head, an officer behind; history's men kept.</summary>
        [Test]
        public void ThePartsOfTheLineASoldierInTheFrontOfAFileASquadLeaderAtItsHeadAnOfficerBehindHistorysMenKept()
        {
            StoryBattle liaodong = Battle("liaodong"), sarhu = Battle("sarhu"), hunriver = Battle("hunriver");
            // (`patrol('squadLeader')`: the place is undefined, so storyNorthLife's `place = 'front'` default.)
            double Patrol(string rank, string place = "front") => liaodong.Setup(NorthLife(liaodong, rank, place), 1).Slot.Value.X;
            // The patrol faces +x: the front rank's x is the largest, the squad's leader behind it, the 哨长 behind the leaders.
            Assert.That(Patrol("soldier", "front"), Is.GreaterThan(Patrol("soldier", "rear")));
            Assert.That(Patrol("soldier", "rear"), Is.GreaterThan(Patrol("squadLeader")));
            Assert.That(Patrol("squadLeader"), Is.GreaterThan(Patrol("officer")));
            StorySetup column = sarhu.Setup(NorthLife(sarhu, "officer"), 1);
            Assert.That(column.Fighters[0].Inputs.Name, Is.EqualTo("Liu Ting"));
            Assert.That(column.Fighters.Exists(e => e.Inputs.Name == "Hong Taiji") && column.Fighters.Exists(e => e.Inputs.Name == "Daišan"), Is.True);
            Assert.That(column.Options.Formation["blue"].Ambush, Is.Not.Null, "the Jin lie hidden on the heights");
            StorySetup camp = hunriver.Setup(NorthLife(hunriver, "officer"), 1);
            foreach (string name in new[] { "Qi Jin", "Tong Zhongkui", "Chen Ce" }) Assert.That(camp.Fighters.Exists(e => e.Inputs.Name == name), Is.True, name);
            Assert.That(new[] { "Qi Jin", "Tong Zhongkui", "Chen Ce" }, Does.Not.Contain(camp.Fighters[camp.Player].Inputs.Name), "the hero takes no historical man's place");
            // An officer inside the camp's palisade, on its main face.
            Assert.That(Math.Abs(camp.Slot.Value.X) < 7.5 && Math.Abs(camp.Slot.Value.Z) < 7.5 && camp.Slot.Value.X > 0, Is.True);
        }

        /// <summary>:85 the ground: the rise and stream on the frontier, the valley under Abdali, the camp on a plain field.</summary>
        [Test]
        public void TheGroundTheRiseAndStreamOnTheFrontierTheValleyUnderAbdaliTheCampOnAPlainField()
        {
            GridWorks Works(string id)
            {
                StoryBattle battle = Battle(id);
                return FieldWorks.WorksOf(new MemoTables(), battle.Setup(NorthLife(battle), 1).Options.Arena);
            }
            GridWorks frontier = Works("liaodong");
            Assert.That(FieldWorks.ReliefAt(frontier, 20, 0) == 0 && FieldWorks.ReliefAt(frontier, -10, 0) == 0, Is.True, "a plain field (no rise raised)");
            Assert.That(FieldWorks.SoftAt(frontier, 2, 0).Area != null && FieldWorks.SoftAt(frontier, -6, 0).Area == null, Is.True, "the stream between them");
            GridWorks valley = Works("sarhu");
            Assert.That(FieldWorks.ReliefAt(valley, 15, 0) == 0 && FieldWorks.ReliefAt(valley, -20, 0) == 0, Is.True, "a plain field (no heights raised)");
            Assert.That(Works("hunriver"), Is.Null, "no works: no carts, trench or palisade, a plain field");
        }

        /// <summary>:94 each north battle runs 20 s headless with the hero AI-driven, nobody lost off the floor.</summary>
        [Test]
        public void EachNorthBattleRuns20SecondsHeadlessWithTheHeroAIDrivenNobodyLostOffTheFloor()
        {
            foreach (string id in Ids)
            {
                StoryBattle battle = Battle(id);
                StoryNorthResult result = StoryBattleFixture.North.Value.Battle(battle, NorthLife(battle), 1, 20);
                World world = result.World;
                Assert.That(world.Time, Is.GreaterThanOrEqualTo(19.9), id + ": ran");
                Assert.That(world.Climate.Air, Is.EqualTo(((Climate)StoryBattleFixture.T.Config.World.Heat.Climates.Held(result.Setup.Options.Climate)).Air), id + ": in its season's air");
                foreach (Fighter fighter in world.Fighters)
                {
                    double[] at = At(fighter);
                    Assert.That(double.IsFinite(at[0]) && double.IsFinite(at[1]) && Math.Abs(at[0]) <= world.Arena.HalfX + 1 && Math.Abs(at[1]) <= world.Arena.HalfZ + 1, Is.True, id + ": " + fighter.Body.Inputs.Name + " on the field");
                }
            }
        }
    }
}
