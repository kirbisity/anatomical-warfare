using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The step's frame (physics.js:5073 step, :5078 stepWorld, :5419 advance), run through Stepping.Step itself: the phases one real JS step fired
    /// (Golden/step-order.json, stepdump.mjs --fixtures) in its order, WORLD.substeps substeps with the source's `h` and `time`, the step's crowd
    /// grid live round them and let go after, the crash queue cleared (:5190-5193), the end (:5237-5238), and advance's steps.
    /// The world is createWorld's with no men: every phase runs on it and the frame's order and counts are the frame's alone.
    /// </summary>
    public class SteppingFrameTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private const double Dt = 1.0 / 60;

        private static World Empty() => Engine.Sim.CreateWorld(T, new List<WorldEntry>());

        /// <summary>Every boundary Stepping fires, in order, as the JS probe names them; each substep's locals; the step grid at each.</summary>
        private sealed class Fired : IPhaseProbe
        {
            public readonly List<string> Boundaries = new List<string>();
            public readonly List<string> StepPhases = new List<string>();
            public readonly List<List<string>> SubstepPhases = new List<List<string>>();
            public readonly List<Substep> Locals = new List<Substep>();
            /// <summary>Boundaries at which the step's crowd grid was not the live one, of this world.</summary>
            public readonly List<string> GridNotLive = new List<string>();

            private static string Key(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

            private void Grid(World world, string boundary)
            {
                CrowdGridState state = world.Engine.CrowdGrid;
                if (state.LiveCrowdGrid == null || !ReferenceEquals(state.LiveCrowdGrid, state.CrowdGrids.Step) || !ReferenceEquals(state.LiveCrowdGrid.World, world)) GridNotLive.Add(boundary);
            }

            public void Before(World world, StepPhase phase)
            {
                Boundaries.Add("before:step:" + Key(phase.ToString()));
                StepPhases.Add(Key(phase.ToString()));
                Grid(world, Boundaries[Boundaries.Count - 1]);
            }

            public void After(World world, StepPhase phase)
            {
                Boundaries.Add("after:step:" + Key(phase.ToString()));
                Grid(world, Boundaries[Boundaries.Count - 1]);
            }

            public void Before(World world, SubstepPhase phase, in Substep substep)
            {
                if (SubstepPhases.Count == substep.Index)
                {
                    SubstepPhases.Add(new List<string>());
                    Locals.Add(substep);
                }
                SubstepPhases[substep.Index].Add(Key(phase.ToString()));
                Boundaries.Add("before:substep:" + Key(phase.ToString()));
                Grid(world, Boundaries[Boundaries.Count - 1]);
            }

            public void After(World world, SubstepPhase phase, in Substep substep)
            {
                Boundaries.Add("after:substep:" + Key(phase.ToString()));
                Grid(world, Boundaries[Boundaries.Count - 1]);
            }
        }

        private static List<string> Texts(DataNode list)
        {
            var texts = new List<string>();
            for (int i = 0; i < list.Count; i++) texts.Add(list[i].Text());
            return texts;
        }

        /// <summary>Stepping.Step fires the step phases and, WORLD.substeps times, the substep phases one real JS step fired, each before then after.</summary>
        [Test]
        public void StepFiresThePhasesARealJsStepFiredInItsOrder()
        {
            DataNode golden = SimFiles.Golden("step-order");
            World world = Empty();
            var fired = new Fired();
            Stepping.Step(world, Dt, fired);
            Assert.That(fired.StepPhases, Is.EqualTo(Texts(golden["step"])), "the step phases Stepping.Step ran, in order");
            Assert.That(fired.SubstepPhases.Count, Is.EqualTo(golden["substeps"].Int()), "substeps run (WORLD.substeps)");
            Assert.That(fired.SubstepPhases.Count, Is.EqualTo(T.Config.World.Substeps));
            for (int s = 0; s < fired.SubstepPhases.Count; s++) Assert.That(fired.SubstepPhases[s], Is.EqualTo(Texts(golden["substep"])), "substep " + s + "'s phases");
            Assert.That(fired.Boundaries.Count, Is.EqualTo(golden["fired"].Int()), "boundaries fired in the step");
            // Each substep's phases sit inside the step's `substeps` phase, and each phase's after follows its own before.
            int substepsAt = fired.Boundaries.IndexOf("before:step:substeps");
            Assert.That(fired.Boundaries[substepsAt + 1], Is.EqualTo("before:substep:horses"));
            Assert.That(fired.Boundaries[substepsAt + 1 + 2 * Stepping.SubstepPhaseCount * fired.SubstepPhases.Count], Is.EqualTo("after:step:substeps"));
            foreach (string level in new[] { ":step:", ":substep:" }) // js-for-of
            {
                List<string> edges = fired.Boundaries.FindAll(b => b.Contains(level));
                for (int i = 0; i < edges.Count; i += 2) Assert.That(edges[i + 1], Is.EqualTo(edges[i].Replace("before:", "after:")), level + " boundary " + i);
            }
        }

        /// <summary>:5120 `h = dt / WORLD.substeps`, :5125 `time = world.time + substep * h`: each substep's index, h and time.</summary>
        [Test]
        public void EachSubstepHasTheSourcesIndexHAndTime()
        {
            World world = Empty();
            world.Time = 12.5;
            var fired = new Fired();
            Stepping.Step(world, Dt, fired);
            double substeps = T.Config.World.Substeps;
            double h = Dt / substeps;
            Assert.That(fired.Locals.Count, Is.EqualTo((int)substeps));
            for (int s = 0; s < fired.Locals.Count; s++)
            {
                Assert.That(fired.Locals[s].Index, Is.EqualTo(s));
                Assert.That(Bits(fired.Locals[s].H), Is.EqualTo(Bits(h)), "h of substep " + s);
                Assert.That(Bits(fired.Locals[s].Time), Is.EqualTo(Bits(12.5 + s * h)), "time of substep " + s + " (world.time before the end)");
            }
        }

        /// <summary>physics.js:5075 withCrowdGrid('step'): the step's grid is the live one, of this world, at every boundary; after the step it is let go.</summary>
        [Test]
        public void TheStepsCrowdGridIsLiveRoundEveryPhaseAndLetGoAfter()
        {
            World world = Empty();
            Assert.That(T.CrowdGrid.Enabled, Is.True, "CROWD_GRID.enabled (crowdgrid.js:18)");
            var fired = new Fired();
            Stepping.Step(world, Dt, fired);
            Assert.That(fired.GridNotLive, Is.Empty);
            CrowdGridState state = world.Engine.CrowdGrid;
            Assert.That(state.LiveCrowdGrid, Is.Null, "liveCrowdGrid restored to what it was before the step (none)");
            Assert.That(state.CrowdGrids.Step.World, Is.Null, "the step grid's world let go (crowdgrid.js:90)");
        }

        /// <summary>:5237-5238: the end adds dt to world.time once and keeps it as world.lastDt; the step counts itself once (:5081).</summary>
        [Test]
        public void TheEndAdvancesTheTimeByDtOnce()
        {
            World world = Empty();
            world.Time = 3.25;
            Stepping.Run(world, StepPhase.End, 0.1);
            Assert.That(Bits(world.Time), Is.EqualTo(Bits(3.25 + 0.1)));
            Assert.That(Bits(world.LastDt), Is.EqualTo(Bits(0.1)));

            World stepped = Empty();
            stepped.Time = 3.25;
            int? steps = stepped.Steps;
            Stepping.Step(stepped, Dt);
            Assert.That(Bits(stepped.Time), Is.EqualTo(Bits(3.25 + Dt)), "one step: world.time + dt");
            Assert.That(Bits(stepped.LastDt), Is.EqualTo(Bits(Dt)));
            Assert.That(stepped.Steps, Is.EqualTo((steps ?? 0) + 1), "world.steps (:5081)");
        }

        /// <summary>:5190-5193: each queued man's crashDv set null and the queue emptied, the same list kept; no queue, nothing.</summary>
        [Test]
        public void TheCrashQueueIsClearedInPlace()
        {
            World world = Empty();
            var first = new Fighter { CrashDv = new[] { 1.0, 0, 0 } };
            var second = new Fighter { CrashDv = new[] { 0, 2.0, 0 } };
            var queue = new List<Fighter> { first, second };
            world.CrashQueued = queue;
            Stepping.Run(world, SubstepPhase.CrashQueue, new Substep(0, Dt / 8, 0));
            Assert.That(first.CrashDv, Is.Null);
            Assert.That(second.CrashDv, Is.Null);
            Assert.That(world.CrashQueued, Is.SameAs(queue), "`crashQueued.length = 0`: the same list");
            Assert.That(queue, Is.Empty);

            World none = Empty();
            none.CrashQueued = null;
            Stepping.Run(none, SubstepPhase.CrashQueue, new Substep(0, Dt / 8, 0));
            Assert.That(none.CrashQueued, Is.Null, "`if (world.crashQueued)`: none made");
        }

        /// <summary>A whole step leaves no crash queued: a man queued before the step's substeps has his crashDv let go by the first.</summary>
        [Test]
        public void AStepLeavesNoCrashQueued()
        {
            World world = Empty();
            var queued = new Fighter { CrashDv = new[] { 1.0, 0, 0 } };
            world.CrashQueued = new List<Fighter> { queued };
            Stepping.Step(world, Dt);
            Assert.That(world.CrashQueued, Is.Empty);
            Assert.That(queued.CrashDv, Is.Null);
        }

        /// <summary>
        /// physics.js:5419 advance: `dt = Math.min(stepSeconds, left)` while `left &gt; 1e-9`, the think before each step with that dt; the world's
        /// time is the sum of the steps.
        /// </summary>
        [TestCase(0.05, 1.0 / 60)]
        [TestCase(0.02, 1.0 / 60)]
        [TestCase(1.0 / 60, 1.0 / 60)]
        [TestCase(0.0, 1.0 / 60)]
        [TestCase(0.1, 0.03)]
        public void AdvanceThinksThenStepsAtTheFixedStep(double seconds, double stepSeconds)
        {
            var expected = new List<double>();
            double left = seconds;
            while (left > 1e-9)
            {
                double dt = Js.Min(stepSeconds, left);
                expected.Add(dt);
                left -= dt;
            }
            World world = Empty();
            var thought = new List<double>();
            var stepsAtThink = new List<int?>();
            Engine.Sim.Advance(world, seconds, (w, dt) =>
            {
                Assert.That(w, Is.SameAs(world));
                thought.Add(dt);
                stepsAtThink.Add(w.Steps);
            }, stepSeconds);
            Assert.That(thought, Is.EqualTo(expected), "the think's dt, once per step");
            Assert.That(world.Steps ?? 0, Is.EqualTo(expected.Count), "steps taken");
            for (int i = 0; i < stepsAtThink.Count; i++) Assert.That(stepsAtThink[i] ?? 0, Is.EqualTo(i), "the think before step " + (i + 1));
            double time = 0;
            for (int i = 0; i < expected.Count; i++) time += expected[i];
            Assert.That(Bits(world.Time), Is.EqualTo(Bits(time)));
            if (expected.Count > 0) Assert.That(Bits(world.LastDt), Is.EqualTo(Bits(expected[expected.Count - 1])));
        }

        /// <summary>Sim.Step is Stepping.Step; Advance with no think steps alone.</summary>
        [Test]
        public void SimStepIsTheStep()
        {
            World world = Empty();
            Engine.Sim.Step(world, Dt);
            Assert.That(world.Steps, Is.EqualTo(1));
            Assert.That(Bits(world.Time), Is.EqualTo(Bits(Dt)));
            Engine.Sim.Advance(world, 2 * Dt);
            Assert.That(world.Steps, Is.EqualTo(3));
        }

        private static long Bits(double x) => System.BitConverter.DoubleToInt64Bits(x);
    }
}
