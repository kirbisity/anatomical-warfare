// Lane pace: the pace levels a large battle's far men are made cheaper by (Content/Detail/PaceTables.cs), put in force by SimStep.ThinkStep
// from the command (only in a large battle), read by the full circle (TableDuelFns.FullCircleOf), the far poses' beat (IntentFns.ProxyEveryOf);
// and the host's controller (Game/Host/PaceController.cs), which picks the level from the clock: never in a small fight, never when the sim
// keeps real time, a level shed when it cannot and taken back when there is room, without flicker.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class PaceTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static World Duel()
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
        }

        private static void Think(World world, int pace) =>
            SimStep.ThinkStep(Play.Fresh(), world, new SimCommand { Mode = "battle", Pace = pace }, ControlFns.NewOrders(), SimStep.Step);

        // ---- the levels in the sim -----------------------------------------------------------------------------------------------------

        [Test]
        public void ASmallFightIsNeverPaced_WhateverTheCommandSays()
        {
            World world = Duel();
            Assert.That(TableDuelFns.TableOn(world), Is.False);
            Think(world, 3);
            Assert.That(world.Engine.Pace.Level, Is.EqualTo(0));
        }

        [Test]
        public void ALargeBattlesLevelShrinksTheFullCircle_NeverInsideTheNearOne_AndLevelZeroIsTheCircleAsItWas()
        {
            World world = Duel();
            world.LargeBattle = true;
            TableDuelTable table = T.Config.TableDuel;
            double unseenFar = T.Config.World.Tiers.Unseen.Far;
            Think(world, 0);
            Assert.That(world.Engine.Pace.Level, Is.EqualTo(0));
            FullCircle before = TableDuelFns.FullCircleOf(world);
            double share = world.DetailShare ?? 1;
            Assert.That((before.Far, before.InFull, before.Watch), Is.EqualTo((table.Far * share, Js.Round(table.InFull * share * share), unseenFar * share)), "level 0: the circle as the share makes it");

            PaceTables pace = Play.Detail.Pace;
            Think(world, 2);
            Assert.That(world.Engine.Pace.Level, Is.EqualTo(2));
            FullCircle paced = TableDuelFns.FullCircleOf(world);
            double cap = System.Math.Min(share, pace.At(2).ShareCap);
            // (each measure the level's, never below the near circle's floor, never above level 0's)
            Assert.That(paced.Far, Is.EqualTo(System.Math.Min(before.Far, System.Math.Max(pace.NearFar, table.Far * cap))));
            Assert.That(paced.InFull, Is.EqualTo(System.Math.Min(before.InFull, System.Math.Max(pace.InFullFloor, Js.Round(table.InFull * cap * cap)))));
            Assert.That(paced.Watch, Is.EqualTo(System.Math.Min(before.Watch, System.Math.Max(pace.NearFar, unseenFar * cap))));
            Assert.That(paced.Far, Is.LessThan(before.Far).And.GreaterThanOrEqualTo(pace.NearFar), "smaller, never inside the near circle");

            // A level past the deepest is the deepest; back to 0, the circle as it was.
            Think(world, 99);
            Assert.That(world.Engine.Pace.Level, Is.EqualTo(pace.Deepest));
            Think(world, 0);
            FullCircle after = TableDuelFns.FullCircleOf(world);
            Assert.That((after.Far, after.InFull, after.Watch), Is.EqualTo((before.Far, before.InFull, before.Watch)));
        }

        [Test]
        public void AFarPoseIsPosedOnTheLevelsBeat_ARankPoseOnItsOwn()
        {
            World world = Duel();
            world.LargeBattle = true;
            Fighter ghost = world.Fighters[0], rank = world.Fighters[1];
            // (the think decides who is a ghost: he is made one after it)
            Think(world, 0);
            ghost.Ghost = true;
            Assert.That(IntentFns.ProxyEveryOf(world, ghost), Is.EqualTo(T.Config.World.Tiers.GhostEvery));
            Think(world, 3);
            ghost.Ghost = true;
            Assert.That(IntentFns.ProxyEveryOf(world, ghost), Is.EqualTo(Play.Detail.Pace.At(3).PoseEvery));
            Assert.That(IntentFns.ProxyEveryOf(world, rank), Is.EqualTo(T.Config.World.Tiers.ProxyEvery), "a man the player may perceive keeps the rank's beat");
        }

        // ---- the controller ------------------------------------------------------------------------------------------------------------

        /// <summary>A tick every <paramref name="wallMs"/> ms of wall, asking that much game time, stepping `kept` of it at `load` ms a game ms.</summary>
        private sealed class Ticker
        {
            public readonly PaceController C = new PaceController(Play.Detail.Pace);
            public double Wall;

            public int Tick(double kept, double load, bool large = true, double wallMs = 50)
            {
                Wall += wallMs;
                double asked = wallMs / 1000, stepped = asked * kept;
                return C.Measure(Wall, stepped * 1000 * load, asked, stepped, large);
            }

            public int Run(double seconds, double kept, double load, bool large = true)
            {
                for (double t = 0; t < seconds; t += 0.05) Tick(kept, load, large);
                return C.Level;
            }
        }

        [Test]
        public void AFightThatKeepsRealTimeIsNeverPaced()
        {
            var t = new Ticker();
            Assert.That(t.Run(60, 1, 0.3), Is.EqualTo(0), "a large battle with room");
            Assert.That(t.Run(60, 1, 0.9), Is.EqualTo(0), "a large battle that just keeps up");
            Assert.That(t.C.Sheds, Is.EqualTo(0));
        }

        [Test]
        public void ASmallFightIsNeverPacedHoweverSlow()
        {
            var t = new Ticker();
            Assert.That(t.Run(30, 0.4, 2.5, large: false), Is.EqualTo(0));
        }

        [Test]
        public void AClockThatDoesNotMoveNeverAdapts()
        {
            var c = new PaceController(Play.Detail.Pace);
            for (int i = 0; i < 1000; i++) Assert.That(c.Measure(0, 0, 0.05, 0.02, true), Is.EqualTo(0), "clock-free: wall 0");
        }

        [Test]
        public void ASlowBattleShedsALevelAfterShedSeconds_DownToTheDeepest()
        {
            PaceTables p = Play.Detail.Pace;
            var t = new Ticker();
            t.Run(p.ShedSeconds * 0.8, 0.5, 2);
            Assert.That(t.C.Level, Is.EqualTo(0), "not before ShedSeconds of it");
            t.Run(p.ShedSeconds * 0.6, 0.5, 2);
            Assert.That(t.C.Level, Is.EqualTo(1), "one level, once ShedSeconds have gone");
            t.Run(30, 0.5, 2);
            Assert.That(t.C.Level, Is.EqualTo(p.Deepest), "never past the deepest");
        }

        [Test]
        public void RoomTakesALevelBack_ButNotOneThatWasJustTooSlow()
        {
            PaceTables p = Play.Detail.Pace;
            var t = new Ticker();
            // Level 0 too slow (load 1.6): shed to 1, where it keeps up with load 0.6.
            for (int i = 0; i < 200 && t.C.Level == 0; i++) t.Tick(0.6, 1.6);
            Assert.That(t.C.Level, Is.EqualTo(1));
            // At level 1 with room by its own load (0.6 * RicherCost = 0.9, over RichLoad), but level 0 was measured at 1.6: held at 1.
            t.Run(p.ForgetSeconds * 0.8, 1, 0.6);
            Assert.That(t.C.Level, Is.EqualTo(1), "level 0's measure remembered: no going back only to be shed again");
            Assert.That(t.C.Raises, Is.EqualTo(0));
            // Much room (load 0.3): once level 0's measure is forgotten, it is tried again.
            int level = t.Run(p.ForgetSeconds + p.RichSeconds + 1, 1, 0.3);
            Assert.That(level, Is.EqualTo(0));
            Assert.That(t.C.Raises, Is.EqualTo(1));
        }

        [Test]
        public void ALoadOnTheEdgeDoesNotFlicker()
        {
            // Level 0 cannot keep up (kept 0.9), level 1 can with little room (load 0.7): one shed, then held, over a minute.
            var t = new Ticker();
            int changes = 0, last = 0;
            for (double s = 0; s < 60; s += 0.05)
            {
                int level = t.C.Level == 0 ? t.Tick(0.9, 1.1) : t.Tick(1, 0.7);
                if (level != last) changes++;
                last = level;
            }
            Assert.That(changes, Is.EqualTo(1), "shed once, held");
            Assert.That(t.C.Level, Is.EqualTo(1));
        }
    }
}
