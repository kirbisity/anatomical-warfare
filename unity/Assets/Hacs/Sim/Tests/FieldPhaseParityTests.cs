using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity for slice C7.5d (unity/ENGINE-DESIGN.md 4.4): the step phases Mire (physics.js:5085), Ladders (:5231) and Brushes
    /// (:5233), each run from the JS's `before` record and compared with its `after` (Tests/Probes~/c7-5d-field, written by
    /// Tools~/probes-c7-5d-field.mjs, gzipped). Numbers to 1e-9 relative, everything discrete exact (rng.state among them).
    /// </summary>
    public class FieldPhaseParityTests
    {
        private const double Dt = 1.0 / 60;
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));

        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5d-field");

        /// <summary>The record `*-<suffix>.json.gz` of one step of a fight, unzipped.</summary>
        internal static string Record(string fight, string step, string suffix)
        {
            string[] files = Directory.GetFiles(Path.Combine(Dir, fight, step), "*-" + suffix + ".json.gz");
            Assert.That(files.Length, Is.EqualTo(1), fight + " " + step + " " + suffix);
            using (var file = File.OpenRead(files[0]))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>A world loaded from a record, with the Tables bound (World.Tables is the codec's).</summary>
        internal static World Load(string text) => new SnapshotCodec(TablesOnce.Value).LoadProbe(SnapshotDoc.Parse(text));

        /// <summary>The phase run from `before`, saved: the differences from `after` (at most `limit`), the numbers not bit-equal, and the worst of them.</summary>
        private static List<SnapshotDifference> RunPhase(string before, SnapshotDoc expected, StepPhase phase, out int inexactCount, out double worst, out string where)
        {
            var codec = new SnapshotCodec(TablesOnce.Value);
            World world = codec.LoadProbe(SnapshotDoc.Parse(before));
            Stepping.Run(world, phase, Dt);
            SnapshotDoc actual = codec.SaveProbe(world, Lifetime.Step);
            List<SnapshotDifference> found = new SnapshotDiff().Compare(expected, actual, 30);
            List<SnapshotDifference> inexact = new SnapshotDiff { Relative = 0 }.Compare(expected, actual, 1000000);
            inexactCount = inexact.Count;
            worst = 0;
            var labels = new OrderedSet<string>();
            for (int i = 0; i < inexact.Count; i++)
            {
                double e = Js.ParseNumber(inexact[i].Expected);
                double a = Js.ParseNumber(inexact[i].Actual);
                double scale = Js.Max(Math.Abs(e), Math.Abs(a));
                if (scale > 0) worst = Js.Max(worst, Math.Abs(e - a) / scale);
                labels.Add(SnapshotDiff.Label(inexact[i].Path));
            }
            var named = new List<string>();
            foreach (string label in labels) named.Add(label); // js-for-of
            where = string.Join(", ", named);
            return found;
        }

        private static string Measure(string what, bool moved, int inexact, double worst, string where) =>
            what + ": " + (moved ? "the JS phase changed the world" : "the JS phase left the world as it was") + "; " + inexact + " numbers not bit-equal, max relative "
            + worst.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + (where.Length > 0 ? " (" + where + ")" : "");

        /// <summary>
        /// The same over a whole stepdump output, when HACS_FIELD_PROBE_DIR names one (`node unity/Tools~/stepdump.mjs --fight scenario-agincourt
        /// --steps 2,30,300 --out DIR --only before:step:mire,after:step:mire,...`): every before/after pair of Mire, Ladders and Brushes in it.
        /// Not committed (a few MB a record).
        /// </summary>
        [Test]
        public void ThePhasesAreTheJsOverAStepdumpOutput()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_FIELD_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_FIELD_PROBE_DIR not set");
            string[] files = Directory.GetFiles(dir, "*-before-*.json", SearchOption.AllDirectories);
            Array.Sort(files, string.CompareOrdinal);
            int done = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                string phaseName = name.Substring(name.IndexOf("-before-", StringComparison.Ordinal) + 8).Replace(".json", "");
                StepPhase phase;
                if (phaseName == "mire") phase = StepPhase.Mire;
                else if (phaseName == "ladders") phase = StepPhase.Ladders;
                else if (phaseName == "brushes") phase = StepPhase.Brushes;
                else continue;
                string[] afters = Directory.GetFiles(Path.GetDirectoryName(files[i]), "*-after-" + phaseName + ".json");
                Assert.That(afters.Length, Is.EqualTo(1), files[i]);
                string before = File.ReadAllText(files[i]);
                SnapshotDoc expected = SnapshotDoc.Parse(File.ReadAllText(afters[0]));
                List<SnapshotDifference> found = RunPhase(before, expected, phase, out int inexact, out double worst, out string where);
                Assert.That(found, Is.Empty, files[i] + ": " + string.Join("; ", found));
                bool moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(before), expected, 1).Count > 0;
                TestContext.Progress.WriteLine(Measure(files[i].Substring(dir.Length), moved, inexact, worst, where));
                done++;
            }
            Assert.That(done, Is.GreaterThan(0));
        }

        [TestCase("scenario-agincourt", "step8", StepPhase.Mire, "mire")]
        [TestCase("scenario-qiJiguang", "step20", StepPhase.Mire, "mire")]
        [TestCase("scenario-qiJiguang", "step20", StepPhase.Ladders, "ladders")]
        [TestCase("scenario-qiJiguang", "step20", StepPhase.Brushes, "brushes")]
        public void ThePhaseIsTheJs(string fight, string step, StepPhase phase, string name)
        {
            string before = Record(fight, step, "before-" + name);
            SnapshotDoc expected = SnapshotDoc.Parse(Record(fight, step, "after-" + name));
            List<SnapshotDifference> found = RunPhase(before, expected, phase, out int inexact, out double worst, out string where);
            Assert.That(found, Is.Empty, fight + " " + step + " " + name + ": " + string.Join("; ", found));
            // The measure the report gives: whether the JS phase did anything, how many numbers differ in their bits, and by how much at the most.
            bool moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(before), expected, 1).Count > 0;
            TestContext.Progress.WriteLine(Measure(fight + " " + step + " " + name, moved, inexact, worst, where));
        }

        /// <summary>The Mire records do work: the JS's after differs from its before (else the parity above would prove nothing).</summary>
        [TestCase("scenario-agincourt", "step8")]
        [TestCase("scenario-qiJiguang", "step20")]
        public void TheMireRecordsAreAPhaseAtWork(string fight, string step) =>
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(Record(fight, step, "before-mire")), SnapshotDoc.Parse(Record(fight, step, "after-mire")), 1), Is.Not.Empty);
    }
}
