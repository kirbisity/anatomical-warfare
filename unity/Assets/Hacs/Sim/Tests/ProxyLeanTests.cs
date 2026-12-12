// X1 (PARITY Deviations): the lean-back of a big charge. In a fight of more than WORLD.tiers.grid men a man with no enemy within
// WORLD.tiers.engageRange, or standing in the ranks behind the front, is not stepped by the physics but posed (physics.js:6168 poseProxy;
// Physics/Intent.Detail.cs PoseProxy). The source eased each part to its muscle's target from where its anchor stood before this pose (the
// head before the neck before the pelvis), so the travel was eased with the shape: each part lagged its anchor by its own ease, the lags
// added up the chain, and a running man's trunk and head fell back by his speed. The port carries the pose as his stance went over the span
// first (CarryProxy) and eases only its shape.
//
// The measure: a part's pitch against his facing, from the segment's lower end to its upper (the trunk from the pelvis to the neck, the
// head from the neck to the head), + forward. An upright man's trunk stands at his stance's lean, POSE.forwardLean 0.14 rad (8 deg) in
// guard, a runner's at WORLD.runMode's (up to some 16 deg forward); his head sits over his neck (about 5 deg forward). "Back" is past
// the vertical the other way: the trunk by more than 10 deg (18 deg and more behind his own guard, more than the teep's own lean back,
// moves.js lean -0.18 rad, takes it: 8 - 10.3 = -2 deg), the head by more than 25 deg (30 deg behind where it sits).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class ProxyLeanTests
    {
        private static Tables T => OrdersTool.T;
        private static AiData Ai => OrdersTool.Ai;
        private const double TrunkBack = -10;
        private const double HeadBack = -25;
        private const double Dt = 1.0 / 60;

        /// <summary>The pitch (deg, + forward) of the segment from part `a` to part `b` against his facing (local +x: cos yaw, 0, -sin yaw).</summary>
        private static double Pitch(Fighter fighter, int a, int b)
        {
            double fx = JsMath.Cos(fighter.Yaw), fz = -JsMath.Sin(fighter.Yaw);
            double dx = fighter.X[b * 3] - fighter.X[a * 3], dy = fighter.X[b * 3 + 1] - fighter.X[a * 3 + 1], dz = fighter.X[b * 3 + 2] - fighter.X[a * 3 + 2];
            return JsMath.Atan2(dx * fx + dz * fz, dy) * 180 / Math.PI;
        }

        private static double Trunk(Fighter fighter) => Pitch(fighter, P.Pelvis, P.Neck);

        private static double Head(Fighter fighter) => Pitch(fighter, P.Neck, P.Head);

        private static double Speed(Fighter fighter) => JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);

        private static string F(double x) => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// A level's two armies sent at each other (otumba, seed 1: 30 against 50, the fight's tier 4, so the men with no enemy within 3 m
        /// are posed), its first 5 s: the charge, from 18 m apart to the lines meeting (about 4.5 s). Of every man on his feet each step,
        /// those whose trunk or head is back past the bounds, all of them and the posed men running (2.5 m/s and more) alone. Before X1
        /// (515af919's poseProxy, the JS the same to the bit) 22 to 28 of the 75 men on their feet were back from 1 s to 4.2 s, and of the
        /// posed men running over the whole 30 s 88.6% (mean trunk -16.8 deg, head -37.8 deg); with it, none to 5 men, and 0.02%.
        /// </summary>
        [Test]
        public void InAChargeTheMenOnTheirFeetDoNotLeanBackNorTipTheirHeadsBack()
        {
            World world = OrdersTool.ScenarioWorld("otumba", 1);
            var still = new OrderedSet<double>();
            long men = 0, trunkBack = 0, headBack = 0, posedRunning = 0, posedRunningBack = 0;
            double posedRunningTrunk = 0;
            for (int k = 1; k <= 300; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, Dt, still);
                Stepping.Step(world, Dt);
                foreach (Fighter fighter in world.Fighters) // js-for-of
                {
                    if (fighter.State != FighterStates.Up || fighter.Mount != null || fighter.Dormant == true) continue;
                    double trunk = Trunk(fighter), head = Head(fighter);
                    men++;
                    if (trunk < TrunkBack) trunkBack++;
                    if (head < HeadBack) headBack++;
                    if (fighter.Detail == FighterDetails.Proxy && Speed(fighter) >= 2.5)
                    {
                        posedRunning++;
                        posedRunningTrunk += trunk;
                        if (trunk < TrunkBack || head < HeadBack) posedRunningBack++;
                    }
                }
            }
            string told = "of " + men + " man-steps on their feet, trunk back " + trunkBack + ", head back " + headBack + "; posed running " + posedRunning
                + " (back " + posedRunningBack + ", mean trunk " + F(posedRunningTrunk / Math.Max(1, posedRunning)) + " deg)";
            // (The fight must pose running men, or this proves nothing.)
            Assert.That(posedRunning, Is.GreaterThan(1000), "the charge poses men running: " + told);
            // (A few at the clash, shoved or turned about faster than a pose eases the turn: 3%, against some 30% before.)
            Assert.That(trunkBack, Is.LessThanOrEqualTo(men * 3 / 100), "at most 3% lean back: " + told);
            Assert.That(headBack, Is.LessThanOrEqualTo(men * 3 / 100), "at most 3% tip their heads back: " + told);
            Assert.That(posedRunningBack, Is.LessThanOrEqualTo(posedRunning / 100), "a posed runner leans as a runner: " + told);
            Assert.That(posedRunningTrunk / posedRunning, Is.GreaterThan(0), "a posed runner's trunk leans forward on the mean: " + told);
        }

        /// <summary>
        /// One man ('light') on a wide floor, his men in a block 20 m behind him and the enemy's 120 m off, nobody thinking, standing 1 s and
        /// then running straight on (`move` 1, `running`) for 3 s: in a fight of two he is stepped in full, in one of forty (tier 4, no
        /// enemy near) he is posed. What his trunk and head do in the last 1.5 s of the run (5.4 m/s), and standing. Measured: in full his
        /// trunk 8.5 deg on the mean (his pose's 11.3), his head -0.2 to 5.8; posed before X1 his trunk -34 deg and his head -56; with it
        /// 11.2 and 2.8 to 8.7.
        /// </summary>
        private sealed class Run
        {
            public double StandTrunk, StandDesired, Trunk, LeastTrunk = double.PositiveInfinity, LeastHead = double.PositiveInfinity, Speed;
            public int Posed, Read;
            public override string ToString() => "{standing trunk " + F(StandTrunk) + " (his pose " + F(StandDesired) + "), running trunk mean " + F(Trunk) + " least " + F(LeastTrunk)
                + ", head least " + F(LeastHead) + ", speed " + F(Speed) + ", posed " + Posed + " of " + Read + "}";
        }

        [Test]
        public void ARunnerPosedLeansAsTheSameRunnerSteppedInFullDoesAndStandsAsUprightStill()
        {
            Run full = Measure(2);
            Run posed = Measure(40);
            string told = "full " + full + ", posed " + posed;
            Assert.That(full.Posed, Is.EqualTo(0), told);
            Assert.That(posed.Posed, Is.GreaterThanOrEqualTo(posed.Read * 9 / 10), "the runner of the forty is posed: " + told);
            Assert.That(full.Speed, Is.GreaterThan(3), "he runs: " + told);
            Assert.That(posed.Speed, Is.GreaterThan(3), "he runs: " + told);
            // Standing: his trunk at his pose's lean.
            Assert.That(Math.Abs(posed.StandTrunk - posed.StandDesired), Is.LessThan(3), "posed standing, upright as his pose: " + told);
            // Running: forward as the runner in full is, never back.
            Assert.That(full.Trunk, Is.GreaterThan(0), told);
            Assert.That(posed.Trunk, Is.GreaterThan(0), told);
            Assert.That(Math.Abs(posed.Trunk - full.Trunk), Is.LessThan(8), "posed, he leans as in full: " + told);
            Assert.That(posed.LeastTrunk, Is.GreaterThan(TrunkBack), told);
            Assert.That(posed.LeastHead, Is.GreaterThan(HeadBack), told);
            Assert.That(full.LeastTrunk, Is.GreaterThan(TrunkBack), told);
            Assert.That(full.LeastHead, Is.GreaterThan(HeadBack), told);
        }

        private static Run Measure(int count)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < count; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = i < count / 2 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 90, HalfZ = 90 } }));
            Fighter runner = world.Fighters[0];
            for (int i = 1; i < count; i++)
            {
                Fighter man = world.Fighters[i];
                int rank = man.Corner == "red" ? i - 1 : i - count / 2;
                Engine.Sim.PlaceFighter(man, man.Corner == "red" ? -80 - (rank % 4) * 1.5 : 60 + (rank % 4) * 1.5, (rank / 4) * 1.5 - 6);
            }
            Engine.Sim.PlaceFighter(runner, -60, 0);
            runner.Yaw = 0;
            var run = new Run();
            int standRead = 0;
            for (int k = 1; k <= 240; k++)
            {
                // (Nobody thinks: the others stand where they are put; he stands 1 s, then runs.)
                bool running = k > 60;
                runner.Move = running ? 1 : 0;
                runner.Running = running;
                runner.Strafe = 0;
                Stepping.Step(world, Dt);
                if (k > 30 && k <= 60)
                {
                    run.StandTrunk += Trunk(runner);
                    run.StandDesired += JsMath.Atan2(runner.Desired[P.Neck][0] - runner.Desired[P.Pelvis][0], runner.Desired[P.Neck][1] - runner.Desired[P.Pelvis][1]) * 180 / Math.PI;
                    standRead++;
                }
                if (k > 150)
                {
                    run.Read++;
                    if (runner.Detail == FighterDetails.Proxy) run.Posed++;
                    run.Trunk += Trunk(runner);
                    run.Speed += Speed(runner);
                    run.LeastTrunk = Math.Min(run.LeastTrunk, Trunk(runner));
                    run.LeastHead = Math.Min(run.LeastHead, Head(runner));
                }
            }
            run.StandTrunk /= standRead;
            run.StandDesired /= standRead;
            run.Trunk /= run.Read;
            run.Speed /= run.Read;
            return run;
        }

        /// <summary>Two men ('light') `gap` m apart, facing, settled 0.3 s with nobody thinking: the first's world and the two.</summary>
        private static (World World, Fighter First, Fighter Second) Pair(double gap)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 90, HalfZ = 90 } }));
            Engine.Sim.PlaceFighter(world.Fighters[0], -gap / 2, 0);
            Engine.Sim.PlaceFighter(world.Fighters[1], gap / 2, 0);
            Engine.Sim.Advance(world, 0.3);
            return (world, world.Fighters[0], world.Fighters[1]);
        }

        /// <summary>
        /// What X1 leaves alone still looks as it did (the physics; X1 changes only a pose): a sumo push (oshi, both hands to the body, from
        /// 0.7 m) still tips the man it meets back past the bound (measured -25 deg, standing 6.9) and he keeps his feet; and a man who
        /// falls still goes down, his head low.
        /// </summary>
        [Test]
        public void APushStillTipsAManBackAndAFallStillTakesHimDown()
        {
            (World world, Fighter pusher, Fighter man) = Pair(0.7);
            double standing = Trunk(man);
            Assert.That(IntentFns.ThrowPunch(world, pusher, "oshi", "body"), Is.True, "the push is thrown");
            double least = double.PositiveInfinity;
            for (int k = 0; k < 60; k++)
            {
                Stepping.Step(world, Dt);
                least = Math.Min(least, Trunk(man));
            }
            Assert.That(standing, Is.GreaterThan(0), "standing, his trunk at his guard's lean: " + F(standing));
            Assert.That(least, Is.LessThan(TrunkBack), "the push tips him back: least " + F(least) + " deg");
            Assert.That(man.State, Is.EqualTo(FighterStates.Up), "and he keeps his feet");

            (World fallen, _, Fighter faller) = Pair(3);
            Balance.Fall(fallen, faller, "X1 test");
            double lowest = double.PositiveInfinity;
            for (int k = 0; k < 90; k++)
            {
                Stepping.Step(fallen, Dt);
                lowest = Math.Min(lowest, faller.X[P.Head * 3 + 1]);
            }
            Assert.That(faller.State, Is.Not.EqualTo(FighterStates.Up), "he is down");
            Assert.That(lowest, Is.LessThan(0.5), "his head comes down to the floor: lowest " + F(lowest) + " m");
        }
    }
}
