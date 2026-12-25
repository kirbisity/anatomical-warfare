// A man running into a man standing. Two who see each other meet shoulder to chest: each turns his head out of it (Contacts.OnTheShoulder),
// so the meeting is their trunks'. Run into from behind, the standing man's head is where it is, and the runner's shoulder takes it.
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
    public sealed class RunInTests
    {
        private static Tables T => OrdersTool.T;
        private const double Dt = 1.0 / 60;
        private const int Starts = 12;

        private sealed class Met
        {
            public int Out, Down, Up, RunnerOut, RunnerDown, HeadCrashes, RunnerHeadCrashes, Falling, Bumps;
            public double MostHeadSpeed;
            public string Line => "standing man out " + Out + ", down " + Down + ", up " + Up + "; runner out " + RunnerOut + ", down " + RunnerDown + "; crashes on the standing man's head " + HeadCrashes
 + ", on the runner's " + RunnerHeadCrashes + ", on a head of either once he was off his feet " + Falling + "; bumps " + Bumps + "; most head speed change " + MostHeadSpeed.ToString("0.00") + " m/s";
        }

        /// <summary>Two men alone on a wide field, nobody thinking: one stands at x -48, facing `yaw`; the other stands 1 s, then runs at him from `Starts` places.</summary>
        private static Met RunIns(double yaw)
        {
            var met = new Met();
            for (int start = 0; start < Starts; start++)
            {
                var entries = new List<WorldEntry>();
                for (int i = 0; i < 2; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = i == 0 ? "red" : "blue" });
                World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 90, HalfZ = 90 } }));
                Fighter runner = world.Fighters[0], man = world.Fighters[1];
                Engine.Sim.PlaceFighter(runner, -60 - 0.37 * start, 0);
                runner.Yaw = 0;
                Engine.Sim.PlaceFighter(man, -48, 0);
                man.Yaw = yaw;
                int seen = 0;
                bool touched = false;
                string least = FighterStates.Up, runnerLeast = FighterStates.Up;
                for (int k = 1; k <= 330; k++)
                {
                    bool going = k > 60 && !touched;
                    runner.Move = going ? 1 : 0;
                    runner.Running = going;
                    runner.Strafe = 0;
                    man.Move = 0;
                    man.Strafe = 0;
                    man.Yaw = man.State == FighterStates.Up && !touched ? yaw : man.Yaw;
                    // (The meeting is of two men on their feet. Once one is knocked off them his head is where it falls, and may well strike
                    // the other on his way down: counted apart, `Falling`.)
                    bool manUp = man.State == FighterStates.Up, runnerUp = runner.State == FighterStates.Up;
                    Stepping.Step(world, Dt);
                    if (seen > world.Events.Count) seen = 0;
                    for (; seen < world.Events.Count; seen++)
                    {
                        SimEvent e = world.Events[seen];
                        if (e.Kind == "bump") { met.Bumps++; touched = true; }
                        if (e.Kind != "crash" || e.Target.Kind != JsKind.String || e.Target.Text != "head") continue;
                        if (!(e.Defender == man.Id ? manUp : runnerUp)) met.Falling++;
                        else if (e.Defender == man.Id) { met.HeadCrashes++; met.MostHeadSpeed = Math.Max(met.MostHeadSpeed, e.HeadDeltaV ?? 0); }
                        else met.RunnerHeadCrashes++;
                    }
                    if (man.State == FighterStates.Out) least = FighterStates.Out; else if (man.State != FighterStates.Up && least == FighterStates.Up) least = man.State;
                    if (runner.State == FighterStates.Out) runnerLeast = FighterStates.Out; else if (runner.State != FighterStates.Up && runnerLeast == FighterStates.Up) runnerLeast = runner.State;
                }
                if (least == FighterStates.Out) met.Out++; else if (least == FighterStates.Up) met.Up++; else met.Down++;
                if (runnerLeast == FighterStates.Out) met.RunnerOut++; else if (runnerLeast != FighterStates.Up) met.RunnerDown++;
            }
            TestContext.WriteLine("RUNIN facing " + (yaw == 0 ? "away" : "him") + ": " + met.Line);
            return met;
        }

        [Test]
        public void TwoWhoSeeEachOtherMeetShoulderToChest()
        {
            Met met = RunIns(Math.PI);
            Assert.That(met.Bumps, Is.GreaterThanOrEqualTo(Starts), "they met: " + met.Line);
            Assert.That(met.HeadCrashes + met.RunnerHeadCrashes, Is.EqualTo(0), "no head of a man on his feet in it: " + met.Line);
        }

        /// <summary>
        /// Run into from behind he does not see it coming: his head is where it is (OnTheShoulder false, told below), while the runner, who
        /// sees him, keeps his own out of it. Whether the two heads then meet before he is knocked off his feet goes by how he stands (once in
        /// twelve starts, at 2.9 m/s, when this was written; not at all with the resting stance), so that is told in the line, not asked.
        /// </summary>
        [Test]
        public void RunIntoFromBehindTheRunnerKeepsHisHeadOutOfIt()
        {
            Met met = RunIns(0);
            Assert.That(met.Bumps, Is.GreaterThanOrEqualTo(Starts), "they met: " + met.Line);
            Assert.That(met.RunnerHeadCrashes, Is.EqualTo(0), "the runner sees him: " + met.Line);
        }

        [Test]
        public void AManTakesItOnTheShoulderOnlyOnHisFeetSeeingItWithHisWitsAboutHim()
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 2; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = i == 0 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 90, HalfZ = 90 } }));
            Fighter runner = world.Fighters[0], man = world.Fighters[1];
            Engine.Sim.PlaceFighter(runner, -50, 0);
            runner.Yaw = 0;
            Engine.Sim.PlaceFighter(man, -48, 0);
            man.Yaw = Math.PI;
            Assert.That(Contacts.OnTheShoulder(world, man, runner), Is.True, "facing him");
            Assert.That(Contacts.OnTheShoulder(world, runner, man), Is.True, "and the runner, facing him");
            man.Yaw = 0;
            Assert.That(Contacts.OnTheShoulder(world, man, runner), Is.False, "his back to him: his head is where it is");
            man.Yaw = Math.PI;
            man.Dazed = 1;
            man.DazedFor = 1;
            Assert.That(Contacts.OnTheShoulder(world, man, runner), Is.False, "dazed");
            man.Dazed = 0;
            man.State = FighterStates.Down;
            Assert.That(Contacts.OnTheShoulder(world, man, runner), Is.False, "off his feet");
        }
    }
}
