using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity for slice C7.3a's step phases (Begin, Prelude, Aftermath, Props): the JS engine's state before a phase (Probes~/c7-3a, written by
    /// unity/Tools~/probes-c7-3a.mjs), loaded, the C# phase run on it, saved, and compared with the JS state after it: numbers to 1e-9 relative,
    /// everything discrete (and rng.state) exactly. A phase whose path reaches another slice's placeholder is ignored, naming the placeholder.
    /// </summary>
    public class RootsFeetPhaseTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-3a");
        private static readonly string[] Phases = { "begin", "prelude", "aftermath", "props" };

        /// <summary>Each (fight, step, phase) whose two boundaries the probes hold.</summary>
        public static IEnumerable<TestCaseData> Cases()
        {
            string[] fights = { "duel", "2v2", "staff" };
            for (int f = 0; f < fights.Length; f++)
            {
                // (stepdump's index.json is plain JSON: read in the data files' envelope.)
                string text = File.ReadAllText(Path.Combine(ProbeDir, fights[f], "index.json"));
                DataNode index = Data.Parse("{\"version\":1,\"tables\":" + text + "}", fights[f] + "/index.json")["tables"];
                DataNode records = index["records"];
                for (int p = 0; p < Phases.Length; p++)
                {
                    string before = null, after = null;
                    double step = 0;
                    for (int r = 0; r < records.Count; r++)
                    {
                        string boundary = records[r]["boundary"].Text();
                        if (boundary == "before:step:" + Phases[p]) { before = records[r]["file"].Text(); step = records[r]["step"].Number(); }
                        if (boundary == "after:step:" + Phases[p]) after = records[r]["file"].Text();
                    }
                    if (before != null && after != null)
                        yield return new TestCaseData(fights[f], Phases[p], before, after).SetName("PhaseParity(" + fights[f] + " step " + step.ToString(CultureInfo.InvariantCulture) + " " + Phases[p] + ")");
                }
            }
        }

        // The test's name (`PhaseParity(<fight> step <n> <phase>)`) -> the placeholder its run reaches first (the source site in the
        // NotPortedException), until that port is swapped in. A stop not listed here fails, as does a listed case that runs (REVIEW-5 F4).
        private static readonly string[][] Blocked =
        {
        };

        private static string BlockedBy(string key)
        {
            for (int i = 0; i < Blocked.Length; i++) if (Blocked[i][0] == key) return Blocked[i][1];
            return null;
        }

        private static StepPhase PhaseOf(string name) => (StepPhase)Enum.Parse(typeof(StepPhase), char.ToUpperInvariant(name[0]) + name.Substring(1));

        [TestCaseSource(nameof(Cases))]
        public void PhaseParity(string fight, string phase, string before, string after)
        {
            SnapshotDoc expected = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, fight, after)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, fight, before))));
            string key = TestContext.CurrentContext.Test.Name;
            string blocker = BlockedBy(key);
            try
            {
                Stepping.Run(world, PhaseOf(phase), 1.0 / 60);
            }
            catch (NotPortedException e)
            {
                if (blocker != null && e.Message.Contains(blocker)) Assert.Ignore("blocked by a placeholder: " + e.Message);
                throw;
            }
            Assert.That(blocker, Is.Null, key + " is listed in Blocked (" + blocker + ") and runs to its end: unlist it");
            SnapshotDoc actual = codec.SaveProbe(world, Lifetime.Step);
            // The largest relative difference of any number, for the record (every difference, none tolerated).
            List<SnapshotDifference> all = new SnapshotDiff { Relative = 0, Absolute = 0 }.Compare(expected, actual, 100000);
            double most = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (double.TryParse(all[i].Expected, NumberStyles.Float, CultureInfo.InvariantCulture, out double e) && double.TryParse(all[i].Actual, NumberStyles.Float, CultureInfo.InvariantCulture, out double a))
                    most = Math.Max(most, e == 0 ? Math.Abs(a) : Math.Abs(a - e) / Math.Abs(e));
                else most = double.PositiveInfinity;
            }
            TestContext.Progress.WriteLine(fight + " " + phase + ": " + all.Count + " differing values, max relative " + most.ToString("R", CultureInfo.InvariantCulture));
            List<SnapshotDifference> found = new SnapshotDiff().Compare(expected, actual);
            Assert.That(found, Is.Empty, fight + " " + phase + ": " + string.Join("; ", found));
        }
    }
}
