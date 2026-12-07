using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.4a's phase parity (unity/ENGINE-DESIGN.md 4.4): the probe before the step phase `press` (press.js solvePress) or the
    /// substep phase `contacts` (physics.js:7973 collideFighters), loaded with the Tables, run alone, saved and compared with the JS's
    /// probe after it: numbers to 1e-9 relative, everything discrete exact, rng.state exact. The probes are Tests/Probes~/c7-4a, written
    /// by Tools~/probes-c7-4a.mjs (its header says why each step). Every probe runs whole since A8b-2 swapped the contacts' placeholders
    /// for Arms' ports: a run that reaches a call not ported (NotPortedException) fails, naming the call (it was inconclusive, with no list
    /// of the stop each probe expected, so a stop that moved stayed silent).
    /// </summary>
    public class ContactsPhaseTests
    {
        private static readonly Tables Loaded = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-4a");

        /// <summary>stepdump's dt: every fight it drives steps 1/60 s.</summary>
        private const double Dt = 1.0 / 60;

        /// <summary>
        /// duel 244 and 2v2 581: the press list empty, the step before's records reset (solvePress :102-113), all of solvePress that
        /// such a step runs. duel 243: two standing men in the list, so solvePress asks for their footing (physics.js:5793
        /// balanceFooting, C7.3a's Roots since I1a), which reads physics.js:11815 legCapacity (C7.4b's, ported).
        /// </summary>
        [TestCase("duel", 244)]
        [TestCase("2v2", 581)]
        [TestCase("duel", 243)]
        public void PressIsTheJsPhase(string fight, int step)
        {
            string dir = Path.Combine(Dir, "press", fight, "step" + step);
            Check(One(dir, "-before-press.json"), One(dir, "-after-press.json"), Lifetime.Step,
                world => Stepping.Run(world, StepPhase.Press, Dt));
        }

        /// <summary>
        /// I1a: solvePress's `balanceFooting` is Roots.BalanceFooting bound to the world's tables once (EngineState.PressFooting): every Press
        /// phase of a world hands solvePress the same delegate, not a closure made per call.
        /// </summary>
        [Test]
        public void PressBindsBalanceFootingOncePerWorld()
        {
            string dir = Path.Combine(Dir, "press", "duel", "step244");
            World world = new SnapshotCodec(Loaded).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(One(dir, "-before-press.json"))));
            Assert.That(world.Engine.PressFooting.Of, Is.Null, "unbound before the world's first Press phase");
            Stepping.Run(world, StepPhase.Press, Dt);
            System.Func<Fighter, double> first = world.Engine.PressFooting.Of;
            Assert.That(first, Is.Not.Null);
            Assert.That(world.Engine.PressFooting.Tables, Is.SameAs(world.Tables));
            Stepping.Run(world, StepPhase.Press, Dt);
            Assert.That(world.Engine.PressFooting.Of, Is.SameAs(first), "the same delegate the next step");
        }

        /// <summary>
        /// duel 242 substep 1: the bodies meet (pushApart, a bump, a press pair recorded). staff 45 substep 5: the staffSmash meets
        /// the knight's guard. Both stopped at the held blades (physics.js:444 heldBlades, C7.1) until A8b-2 swapped in Arms' ports (its
        /// pure functions are bound by ContactsGoldenTests).
        /// </summary>
        [TestCase("duel", 242, 1)]
        [TestCase("staff", 45, 5)]
        public void ContactsAreTheJsPhase(string fight, int step, int substep)
        {
            string dir = Path.Combine(Dir, "contacts", fight, "step" + step);
            Check(One(dir, "-sub" + substep + "-before-contacts.json"), One(dir, "-sub" + substep + "-after-contacts.json"), Lifetime.Substep,
                world =>
                {
                    double h = world.Engine.Physics.H.Value;
                    Stepping.Run(world, SubstepPhase.Contacts, new Substep(substep, h, world.Time + substep * h));
                });
        }

        /// <summary>The one file in `dir` whose name ends so (stepdump numbers them by their place in the step).</summary>
        private static string One(string dir, string suffix)
        {
            string[] files = Directory.GetFiles(dir, "*" + suffix);
            Assert.That(files.Length, Is.EqualTo(1), dir + " *" + suffix);
            return files[0];
        }

        private static void Check(string beforeFile, string afterFile, Lifetime from, System.Action<World> phase)
        {
            var codec = new SnapshotCodec(Loaded);
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(beforeFile));
            World world = codec.LoadProbe(before);
            SnapshotDoc expected = SnapshotDoc.Parse(File.ReadAllText(afterFile));
            // The probes are of steps where the phase does work: the JS's after is not its before.
            int changed = new SnapshotDiff { Relative = 0 }.Compare(before, expected, int.MaxValue).Count;
            Assert.That(changed, Is.GreaterThan(0), "the JS phase changed nothing");
            try
            {
                phase(world);
            }
            catch (NotPortedException missing)
            {
                Assert.Fail(Path.GetFileName(beforeFile) + " ran whole since A8b-2 and now stops: " + missing.Message);
            }
            SnapshotDoc actual = codec.SaveProbe(world, from);
            List<SnapshotDifference> found = new SnapshotDiff().Compare(expected, actual, 50);
            Assert.That(found, Is.Empty, afterFile + ":\n" + string.Join("\n", found));
            uint rng = new SnapshotCodec(Loaded).LoadProbe(expected).Rng.State;
            Assert.That(world.Rng.State, Is.EqualTo(rng), "rng.state");
            TestContext.Progress.WriteLine(Path.GetFileName(afterFile) + ": " + changed + " values the phase changed; max relative difference " + MaxRelative(expected, actual)
                + ", rng.state " + rng + " exact");
        }

        /// <summary>The largest relative difference of any number, compared exactly (0 when the save is the record by value).</summary>
        private static double MaxRelative(SnapshotDoc expected, SnapshotDoc actual)
        {
            List<SnapshotDifference> all = new SnapshotDiff { Relative = 0 }.Compare(expected, actual, int.MaxValue);
            double max = 0;
            for (int i = 0; i < all.Count; i++)
            {
                double e = Js.ToNumber(all[i].Expected);
                double a = Js.ToNumber(all[i].Actual);
                double scale = System.Math.Max(System.Math.Abs(e), System.Math.Abs(a));
                double relative = double.IsNaN(e) || double.IsNaN(a) ? double.PositiveInfinity : System.Math.Abs(e - a) / scale;
                if (relative > max) max = relative;
            }
            return max;
        }
    }
}
