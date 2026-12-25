// X1 (PARITY Deviations): the lean-back of a big charge. In a fight of more than WORLD.tiers.grid men (tier 3) a man standing in the
// ranks behind the front, and in one of more than WORLD.tiers.coarse (tier 4) any man standing with no enemy within
// WORLD.tiers.engageRange, is not stepped by the physics but posed (physics.js:5906 chooseDetail, :6168 poseProxy; Physics/Intent.Detail.cs
// PoseProxy). The source eased each part to its muscle's target from where its anchor stood before this pose (the
// head before the neck before the pelvis), so the travel was eased with the shape: each part lagged its anchor by its own ease, the lags
// added up the chain, and a running man's trunk and head fell back by his speed. The port carries the pose as his stance went over the span
// first (CarryProxy) and eases only its shape.
//
// The measure: a part's pitch against his facing, from the segment's lower end to its upper (the trunk from the pelvis to the neck, the
// head from the neck to the head), + forward. An upright man's trunk stands at his stance's lean, POSE.forwardLean 0.14 rad (8 deg) in
// guard, a runner's at WORLD.runMode's (up to some 16 deg forward); his head sits over his neck (about 5 deg forward). "Back" is past
// the vertical the other way: the trunk by more than 10 deg (18 deg and more behind his own guard, more than the teep's own lean back,
// moves.js lean -0.18 rad, takes it: 8 - 10.3 = -2 deg), the head by more than 25 deg (30 deg behind where it sits). Walking backwards
// the source's lag ran the other way, forward: there the bounds are the run's own lean (16 deg) for the trunk, 25 deg for the head.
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
        private const double TrunkForward = 16;
        private const double HeadForward = 25;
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

        /// <summary>How far (m) his pelvis is ahead, along his facing, of where his stance puts it (his root and his desired pelvis, turned).</summary>
        private static double Ahead(Fighter fighter)
        {
            double c = JsMath.Cos(fighter.Yaw), s = JsMath.Sin(fighter.Yaw);
            double[] desired = fighter.Desired[P.Pelvis];
            double x = fighter.Root[0] + desired[0] * c + desired[2] * s, z = fighter.Root[1] - desired[0] * s + desired[2] * c;
            return (fighter.X[P.Pelvis * 3] - x) * c + (fighter.X[P.Pelvis * 3 + 2] - z) * -s;
        }

        private static string F(double x) => x.ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture);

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
        /// One man ('light'), the runner, at (x, 0) facing +x on a wide floor (90 m each way from the middle), in a fight of `count`: his
        /// men in a block from 80 m to 84.5 m on the -x side, the enemy's from 60 m to 64.5 m on the +x side (the last of them first, as
        /// placed). In a fight of two he is stepped in full; in one of forty (tier 4, no enemy within 3 m) he is posed.
        /// </summary>
        private static (World World, Fighter Runner) Field(int count, double x)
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
            Engine.Sim.PlaceFighter(runner, x, 0);
            runner.Yaw = 0;
            return (world, runner);
        }

        /// <summary>What the runner did standing (from 0.5 s to 1 s) and on his way (after 2.5 s), nobody thinking.</summary>
        private sealed class Run
        {
            public double StandTrunk, StandDesired, Trunk, LeastTrunk = double.PositiveInfinity, LeastHead = double.PositiveInfinity, Speed;
            public double MostTrunk = double.NegativeInfinity, MostHead = double.NegativeInfinity;
            public int Posed, Read;
            public override string ToString() => "{standing trunk " + F(StandTrunk) + " (his pose " + F(StandDesired) + "), on his way trunk mean " + F(Trunk) + " least " + F(LeastTrunk)
                + " most " + F(MostTrunk) + ", head least " + F(LeastHead) + " most " + F(MostHead) + ", speed " + F(Speed) + ", posed " + Posed + " of " + Read + "}";
        }

        /// <summary>The runner of <see cref="Field"/> at -60 m stands 1 s, then goes `move` (1 on, -1 back), `running` or not, to `steps`.</summary>
        private static Run Measure(int count, int move, bool running, int steps)
        {
            (World world, Fighter runner) = Field(count, -60);
            var run = new Run();
            int standRead = 0;
            for (int k = 1; k <= steps; k++)
            {
                // (Nobody thinks: the others stand where they are put; he stands 1 s, then goes.)
                bool going = k > 60;
                runner.Move = going ? move : 0;
                runner.Running = going && running;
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
                    run.MostTrunk = Math.Max(run.MostTrunk, Trunk(runner));
                    run.MostHead = Math.Max(run.MostHead, Head(runner));
                }
            }
            run.StandTrunk /= standRead;
            run.StandDesired /= standRead;
            run.Trunk /= run.Read;
            run.Speed /= run.Read;
            return run;
        }

        /// <summary>
        /// The runner running straight on (`move` 1, `running`) for 3 s, the last 1.5 s of it (5.4 m/s) read, and standing. Measured: in
        /// full his trunk 8.5 deg on the mean (his pose's 11.3), his head -0.2 to 5.8; posed before X1 his trunk -34 deg and his head -56;
        /// with it 11.2 and 2.8 to 8.7.
        /// </summary>
        [Test]
        public void ARunnerPosedLeansAsTheSameRunnerSteppedInFullDoesAndStandsAsUprightStill()
        {
            Run full = Measure(2, 1, true, 240);
            Run posed = Measure(40, 1, true, 240);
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

        /// <summary>
        /// The runner walking backwards (`move` -1, not running) for 4 s at 1.4 m/s, the last 2.5 s read. The source's lag ran the other way
        /// here: each part trailed its anchor toward his front, so posed he bent forward. Measured: in full his trunk 7.1 deg on the mean
        /// (5.0 to 9.4), his head 3.5 to 9.7; posed before X1 his trunk 18.1 (16.1 to 20.0) and his head 26.6 to 31.5; with it 6.1 (4.4 to
        /// 7.9) and 3.3 to 8.1.
        /// </summary>
        [Test]
        public void WalkingBackwardsPosedHeStandsAsHeDoesInFull()
        {
            Run full = Measure(2, -1, false, 300);
            Run posed = Measure(40, -1, false, 300);
            string told = "full " + full + ", posed " + posed;
            Assert.That(full.Posed, Is.EqualTo(0), told);
            Assert.That(posed.Posed, Is.GreaterThanOrEqualTo(posed.Read * 9 / 10), "the walker of the forty is posed: " + told);
            Assert.That(full.Speed, Is.GreaterThan(1), "he walks: " + told);
            Assert.That(posed.Speed, Is.GreaterThan(1), "he walks: " + told);
            Assert.That(Math.Abs(posed.Trunk - full.Trunk), Is.LessThan(4), "posed, he leans as in full: " + told);
            Assert.That(posed.MostTrunk, Is.LessThan(TrunkForward), "no more forward than a runner's lean: " + told);
            Assert.That(posed.MostHead, Is.LessThan(HeadForward), told);
            Assert.That(posed.LeastTrunk, Is.GreaterThan(TrunkBack), told);
            Assert.That(posed.LeastHead, Is.GreaterThan(HeadBack), told);
        }

        /// <summary>
        /// A stance stopped (CarryProxy's share below 1): the runner of the forty at 80 m runs at the floor's edge (90 m; nothing to face,
        /// `faceFoe` off), reaches it in some 2.3 s, and runs on into it to 5 s, his stance still driving at 5 m/s and his root held at the
        /// edge (Roots.cs, the floor's bounds). Over the last second, posed, his pelvis stays where his stance puts it (the share: as far
        /// as his stance went, not as far as its speed says) and he stands as a runner. Carried by the speed alone (the share forced to 1,
        /// a mutant run 2026-12-12): his pelvis 0.55 m ahead of his stance on the mean, his trunk 49 to 50 deg forward, his head 64.
        /// </summary>
        [Test]
        public void RunningIntoTheFloorsEdgePosedHeStaysOverHisStance()
        {
            (World world, Fighter runner) = Field(40, 80);
            runner.FaceFoe = false;
            int read = 0, posed = 0;
            double ahead = 0, speed = 0, leastRoot = double.PositiveInfinity, leastTrunk = double.PositiveInfinity, mostTrunk = double.NegativeInfinity;
            double leastHead = double.PositiveInfinity;
            for (int k = 1; k <= 300; k++)
            {
                bool going = k > 60;
                runner.Move = going ? 1 : 0;
                runner.Running = going;
                runner.Strafe = 0;
                Stepping.Step(world, Dt);
                if (k <= 240) continue;
                read++;
                if (runner.Detail == FighterDetails.Proxy) posed++;
                ahead += Ahead(runner);
                speed += Speed(runner);
                leastRoot = Math.Min(leastRoot, runner.Root[0]);
                leastTrunk = Math.Min(leastTrunk, Trunk(runner));
                mostTrunk = Math.Max(mostTrunk, Trunk(runner));
                leastHead = Math.Min(leastHead, Head(runner));
            }
            ahead /= read;
            speed /= read;
            string told = "posed " + posed + " of " + read + ", pelvis ahead of his stance " + F(ahead) + " m on the mean, stance speed " + F(speed) + ", root x from " + F(leastRoot)
                + ", trunk " + F(leastTrunk) + " to " + F(mostTrunk) + ", head from " + F(leastHead);
            // (He must be posed, at the edge, and still driving into it, or this proves nothing.)
            Assert.That(posed, Is.GreaterThanOrEqualTo(read * 9 / 10), "posed: " + told);
            Assert.That(leastRoot, Is.GreaterThan(88), "at the edge: " + told);
            Assert.That(speed, Is.GreaterThan(3), "his stance drives on: " + told);
            Assert.That(ahead, Is.LessThan(0.1), "his pelvis over his stance, not carried on past it: " + told);
            Assert.That(leastTrunk, Is.GreaterThan(TrunkBack), told);
            Assert.That(mostTrunk, Is.LessThan(TrunkForward), "no more forward than a runner's lean: " + told);
            Assert.That(leastHead, Is.GreaterThan(HeadBack), told);
        }

        /// <summary>
        /// The first pose after his detail changes: the runner of the forty runs past an enemy standing 12 m ahead, 2 m to the side. Within
        /// 3 m of him he goes into the physics (a 'coarse' man; his first step starts from the pose's velocity, which carries his travel),
        /// past him he is posed again (the first pose from where the physics left him: CarryProxy's share read off it). In the half second
        /// after each change his trunk and head stay inside the bounds, and the first poses do not jump him on. Measured with X1: into the
        /// physics trunk 6.0 deg and up, head -7.3 and up; out of it 8.4 and up, 2.1 and up, the pelvis at most 0.09 m a step past his
        /// root's. Before X1 (posed leaning back) -36.7 and -51.5 in, -34.1 and -54.6 out; with the carry but its velocity left out of the
        /// pose's (the physics starting from the eased one alone), -14.8 and -25.0 going in.
        /// </summary>
        [Test]
        public void PosedRunningPastAnEnemyHeGoesIntoThePhysicsAndOutOfItUpright()
        {
            var changes = new List<string>();
            var leastTrunk = new List<double>();
            var leastHead = new List<double>();
            var mostJump = new List<double>();
            // (He runs into the man and knocks him down, shoulder to chest. With the man getting up beside him he stays in the physics, which
            // is right and tells nothing here; so half a second after he went into it the man is laid out by hand, as the clash of heads
            // used to leave him (RunInTests), and with nobody near the runner is posed again: the case. A start that does not come to it is
            // tried again a stride further back.)
            for (int start = 0; start < 4 && changes.FindIndex(c => c.Contains(">" + FighterDetails.Proxy + "@")) < 0; start++)
            {
                (World world, Fighter runner) = Field(40, -60 - 0.37 * start);
                Fighter enemy = world.Fighters[39];
                Engine.Sim.PlaceFighter(enemy, -48, 2);
                enemy.Yaw = Math.PI;
                changes.Clear();
                leastTrunk.Clear();
                leastHead.Clear();
                mostJump.Clear();
                int changedAt = -1;
                for (int k = 1; k <= 420; k++)
                {
                    bool going = k > 60;
                    runner.Move = going ? 1 : 0;
                    runner.Running = going;
                    runner.Strafe = 0;
                    string before = runner.Detail;
                    double rootX = runner.Root[0], rootZ = runner.Root[1], pelvisX = runner.X[P.Pelvis * 3], pelvisZ = runner.X[P.Pelvis * 3 + 2];
                    Stepping.Step(world, Dt);
                    if (k > 1 && runner.Detail != before)
                    {
                        changes.Add(before + ">" + runner.Detail + "@" + k);
                        leastTrunk.Add(double.PositiveInfinity);
                        leastHead.Add(double.PositiveInfinity);
                        mostJump.Add(0);
                        changedAt = k;
                    }
                    if (changes.Count == 1 && k - changedAt == 30) enemy.State = FighterStates.Out;
                    if (changedAt > 0 && k - changedAt < 30)
                    {
                        int at = changes.Count - 1;
                        leastTrunk[at] = Math.Min(leastTrunk[at], Trunk(runner));
                        leastHead[at] = Math.Min(leastHead[at], Head(runner));
                        double pelvisStep = JsMath.Hypot(runner.X[P.Pelvis * 3] - pelvisX, runner.X[P.Pelvis * 3 + 2] - pelvisZ);
                        double rootStep = JsMath.Hypot(runner.Root[0] - rootX, runner.Root[1] - rootZ);
                        mostJump[at] = Math.Max(mostJump[at], pelvisStep - rootStep);
                    }
                }
            }
            var told = new List<string>();
            for (int i = 0; i < changes.Count; i++) told.Add(changes[i] + ": trunk from " + F(leastTrunk[i]) + ", head from " + F(leastHead[i]) + ", pelvis past his root by " + F(mostJump[i]) + " m a step at most");
            string all = string.Join("; ", told);
            // (Into the physics by the enemy and out of it again, or this proves nothing.)
            Assert.That(changes.Count, Is.GreaterThanOrEqualTo(2), all);
            Assert.That(changes[0], Does.StartWith(FighterDetails.Proxy + ">"), "posed first, then into the physics: " + all);
            Assert.That(changes.FindIndex(1, c => c.Contains(">" + FighterDetails.Proxy + "@")), Is.GreaterThan(0), "and posed again: " + all);
            for (int i = 0; i < changes.Count; i++)
            {
                Assert.That(leastTrunk[i], Is.GreaterThan(TrunkBack), all);
                Assert.That(leastHead[i], Is.GreaterThan(HeadBack), all);
                // (A step at 5.4 m/s is 0.09 m: the pose's ease of what the physics left, not a jump.)
                Assert.That(mostJump[i], Is.LessThan(0.15), all);
            }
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
        /// The bounds' calibration, not a test of CarryProxy (two men are a fight of tier 1: nobody is posed, so X1 cannot move this): a
        /// sumo push (oshi, both hands to the body, from 0.7 m) tips the man it meets back past the trunk's bound (measured -25 deg, standing
        /// 6.9), so the -10 deg the tests above hold is a lean a real blow makes, not a loose one; he keeps his feet; and a man who falls
        /// goes down, his head low.
        /// </summary>
        [Test]
        public void APushTipsAManBackPastTheBoundAndAFallTakesHimDown()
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
