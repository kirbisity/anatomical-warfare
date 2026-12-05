using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity (ENGINE-DESIGN 4.4) for slice C7.5e's two phases, Artillery (physics.js:5230) and Flame (:5232), on the fixtures
    /// Tools~/probes-c7-5e-fire-guns.mjs dumps (Tests/Probes~/c7-5e-fire-guns: scenario-pride, steps 1 and 2): each `before:step:<phase>` record
    /// loaded with the Tables, the phase run alone (Stepping.Run, dt 1/60 as the fight steps), saved, and compared EXACT (SnapshotDiff with
    /// Relative 0: every number to the bit, every key, kind, length and sharing) with the `after:step:<phase>` record; and `world.rng` drawn alike.
    /// No corpus fight has a gun, a flamethrower or a lit torch, so stepWorld's guards (`if (world.artillery)`, `if (world.flame)`) skip both
    /// phases here: this is the guards' parity. The phases' work is checked against the JS by FireGunsGoldenTests.
    /// </summary>
    public class FireGunsPhaseParityTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5e-fire-guns", "scenario-pride");

        /// <summary>The record of `<edge>-<phase>` at `step` (stepdump names it `step<n>/<seq>-<edge>-<phase>.json`).</summary>
        private static string Record(int step, string edge, string phase)
        {
            string[] files = Directory.GetFiles(Path.Combine(Fixtures, "step" + step), "*-" + edge + "-" + phase + ".json");
            Assert.That(files.Length, Is.EqualTo(1), edge + " " + phase + " at step " + step);
            return files[0];
        }

        [TestCase(StepPhase.Artillery, "artillery", 1)]
        [TestCase(StepPhase.Artillery, "artillery", 2)]
        [TestCase(StepPhase.Flame, "flame", 1)]
        [TestCase(StepPhase.Flame, "flame", 2)]
        public void ThePhaseAloneTakesTheBeforeRecordToTheAfter(StepPhase phase, string name, int step)
        {
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Record(step, "before", name)));
            SnapshotDoc after = SnapshotDoc.Parse(File.ReadAllText(Record(step, "after", name)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            Assert.That(world.Fighters.Count, Is.EqualTo(2), "scenario-pride's two men");
            uint rng = world.Rng.State;
            Stepping.Run(world, phase, 1.0 / 60);
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(after, codec.SaveProbe(world, Lifetime.Step));
            Assert.That(differences, Is.Empty, name + " step " + step + ": " + string.Join("; ", differences));
            Assert.That(world.Rng.State, Is.EqualTo(rng), "no draw: the JS drew none between the records");
        }
    }
}
