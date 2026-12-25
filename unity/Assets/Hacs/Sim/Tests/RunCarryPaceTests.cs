using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A man told to run carries his weapon as a runner only as far as he really runs: held to a walk with a foe near he keeps his guard; with none near he walks (Agincourt's mud). Empty hands are as they were.</summary>
    public class RunCarryPaceTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // (his run's pose after two seconds at a speed over the ground, told to run, no enemy near)
        private static double Pose(string preset, double speed, bool running = true, double foe = double.PositiveInfinity)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[preset]), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" } };
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            Fighter man = world.Fighters[0];
            man.NearestFoe = foe;
            man.Yaw = 0;
            man.Running = running;
            man.Move = 1;
            for (int i = 0; i < 120; i++)
            {
                man.RootVelocity = new[] { speed, 0 };
                IntentFns.EaseRunPose(world, man, 1.0 / 60);
            }
            return man.RunPose ?? 0;
        }

        [Test]
        public void AKnightToldToRunHasTheRunsCarryOnlyAtARun()
        {
            // (a foe within the runner's guard distance: his pace alone tells how much of the run's carry he has)
            Assert.That(Pose("knight", 0.3, foe: 3), Is.EqualTo(0), "wading towards a man near him: his guard is up");
            Assert.That(Pose("knight", 0.8, foe: 3), Is.EqualTo(0), "at a walk too");
            double between = Pose("knight", 1.7, foe: 3);
            Assert.That(between, Is.InRange(0.15, 0.95), "half way to a run, half the carry");
            Assert.That(Pose("knight", 3), Is.GreaterThan(0.95), "at a run, the whole of it");
        }

        [Test]
        public void AKnightToldToRunWhomTheMudHoldsToAWalkWalksWhileNoFoeIsNear()
        {
            Assert.That(Pose("knight", 0.8), Is.GreaterThan(0.95), "held to a walk with no foe near he walks, upright, as a man told to walk does: he waded in his guard (the motion lane)");
            Assert.That(Pose("knight", 0.2), Is.EqualTo(0), "slower than any walk: no walk's pose (he stands at ease instead, IntentFns.EaseRest)");
        }

        [Test]
        public void EmptyHandsAndAWalkAtEaseAreAsTheyWere()
        {
            Assert.That(Pose("contender", 0.4), Is.GreaterThan(0.95), "nothing in his hands");
            Assert.That(Pose("knight", 1, running: false), Is.GreaterThan(0.95), "walking with no enemy near and no order to run");
        }
    }
}
