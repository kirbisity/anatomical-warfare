// Slice C7.5a's phase parity (CORE-SEAMS "One-step parity"; unity/ENGINE-DESIGN.md 4.4): the substep phases grappling.js owns
// (physics.js:5156-5158: Clinches holdClinch, Shoots shootStep, Pins holdPin) run alone on a probe record taken before the phase,
// saved, and compared with the record the JS took after it (SnapshotDiff's defaults: 1e-9 relative on float64s, everything else
// exact, rng.state exact). The committed records (Tests/Probes~/c7-5a, unity/Tools~/probes-c7-5a.mjs) are the Pins phase; the
// Clinches phase is only in battles (scenario-ronin47, scenario-hattin: 54 and 66 men, too big to commit), so it runs when
// HACS_C75A_PHASE_DIR names a stepdump output (see PhasesOfAStepdumpOutput).
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class DownUpPhaseTests
    {
        private static readonly Tables Tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5a");

        private static string Record(string dir, string suffix)
        {
            string[] files = Directory.GetFiles(dir, "*-" + suffix + ".json");
            Assert.That(files.Length, Is.EqualTo(1), dir + " " + suffix);
            return files[0];
        }

        /// <summary>The phase run alone on `before`; the differences of its save from `after` (none: parity).</summary>
        private static List<SnapshotDifference> RunPhase(SubstepPhase phase, int substep, string beforeFile, string afterFile, double relative = 1e-9)
        {
            var codec = new SnapshotCodec(Tables);
            World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(beforeFile)));
            double h = world.Engine.Physics.H.Value;
            Stepping.Run(world, phase, new Substep(substep, h, world.Time + substep * h));
            SnapshotDoc after = SnapshotDoc.Parse(File.ReadAllText(afterFile));
            return new SnapshotDiff { Relative = relative }.Compare(after, codec.SaveProbe(world, Lifetime.Substep), 50);
        }

        [TestCase("scenario-subway", 600)]
        [TestCase("scenario-subway", 700)]
        [TestCase("scenario-subway", 760)]
        [TestCase("animals", 450)]
        public void PinsMatchesTheSource(string fight, int step)
        {
            string dir = Path.Combine(ProbeDir, fight, "step" + step);
            List<SnapshotDifference> found = RunPhase(SubstepPhase.Pins, 0, Record(dir, "sub0-before-pins"), Record(dir, "sub0-after-pins"));
            Assert.That(found, Is.Empty, fight + " step " + step + ": " + string.Join("; ", found));
        }

        /// <summary>
        /// Every committed Pins record is bit-exact, not only within 1e-9 (holdPin's sums are the source's, in its order): the
        /// figure the slice report gives as the phase's largest relative difference.
        /// </summary>
        [TestCase("scenario-subway", 600)]
        [TestCase("scenario-subway", 700)]
        [TestCase("scenario-subway", 760)]
        [TestCase("animals", 450)]
        public void PinsIsBitExact(string fight, int step)
        {
            string dir = Path.Combine(ProbeDir, fight, "step" + step);
            List<SnapshotDifference> found = RunPhase(SubstepPhase.Pins, 0, Record(dir, "sub0-before-pins"), Record(dir, "sub0-after-pins"), 0);
            Assert.That(found, Is.Empty, fight + " step " + step + ": " + string.Join("; ", found));
        }

        /// <summary>
        /// HACS_C75A_PHASE_DIR: a stepdump output (`node unity/Tools~/stepdump.mjs --fight scenario-hattin --steps 950,960 --out DIR
        /// --only before:substep:clinches@0,after:substep:clinches@0`, any fights, steps and substeps of the three phases): each
        /// `before:substep:<phase>` record with its `after`, run and compared. A record that cannot load (a key the census never saw)
        /// or a phase that reaches a placeholder is reported, by its message, and fails the test: the run says what blocks it.
        /// </summary>
        [Test]
        public void PhasesOfAStepdumpOutput()
        {
            string root = Environment.GetEnvironmentVariable("HACS_C75A_PHASE_DIR");
            if (string.IsNullOrEmpty(root)) Assert.Ignore("HACS_C75A_PHASE_DIR not set");
            var failures = new List<string>();
            int compared = 0;
            foreach (string index in Directory.GetFiles(root, "index.json", SearchOption.AllDirectories)) // js-for-of (a test's file walk)
            {
                string dir = Path.GetDirectoryName(index);
                // (Data reads the data files' envelope; stepdump's index has none, so it is read inside one.)
                DataNode records = Data.Parse("{\"version\":1,\"source\":\"index.json\",\"tables\":" + File.ReadAllText(index) + "}", "index.json")["tables"]["records"];
                for (int i = 0; i < records.Count; i++)
                {
                    DataNode before = records[i];
                    string boundary = before["boundary"].Text();
                    if (!boundary.StartsWith("before:substep:", StringComparison.Ordinal)) continue;
                    string name = boundary.Substring("before:substep:".Length);
                    SubstepPhase phase = name == "clinches" ? SubstepPhase.Clinches : name == "shoots" ? SubstepPhase.Shoots : name == "pins" ? SubstepPhase.Pins : (SubstepPhase)(-1);
                    if ((int)phase < 0) continue;
                    DataNode after = null;
                    for (int j = 0; j < records.Count && after == null; j++)
                        if (records[j]["boundary"].Text() == "after:substep:" + name && records[j]["step"].Number() == before["step"].Number() && records[j]["substep"].Number() == before["substep"].Number()) after = records[j];
                    if (after == null) continue;
                    string label = Path.GetFileName(dir) + " step " + before["step"].Number() + " " + name + "@" + before["substep"].Number();
                    try
                    {
                        List<SnapshotDifference> found = RunPhase(phase, (int)before["substep"].Number(), Path.Combine(dir, before["file"].Text()), Path.Combine(dir, after["file"].Text()));
                        compared++;
                        if (found.Count > 0) failures.Add(label + ": " + string.Join("; ", found));
                    }
                    catch (Exception thrown)
                    {
                        failures.Add(label + ": " + thrown.GetType().Name + " " + thrown.Message);
                    }
                }
            }
            TestContext.WriteLine(compared + " phases compared");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
