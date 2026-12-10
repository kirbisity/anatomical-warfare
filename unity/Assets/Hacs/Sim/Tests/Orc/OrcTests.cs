using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Orc
{
    /// <summary>
    /// ORC, the whole-step parity gate (OrcRunner; the JS side is unity/Tools~/live/orc.mjs). The runner on committed records (read, never
    /// written): the duel's step 300 as stepdump's fixtures and C7.3a's hold it (its before:step:begin is the same file in both, sha256 c4464d46),
    /// and its proof that it sees one ulp. With HACS_ORC_DIR naming a recorded corpus (orc.mjs --corpus), every step of it.
    /// </summary>
    public class OrcTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Probes(params string[] parts) => Path.Combine(SimFiles.Root, "Tests", "Probes~", Path.Combine(parts));

        /// <summary>
        /// The duel's step 300 (stepdump `duel`: plate against tosei, seed 7): before:step:begin and after:step:end from Probes~/duel, and the walk's
        /// boundaries C7.3a recorded of the same step (begin, prelude, aftermath, props).
        /// </summary>
        private static OrcRecordedStep DuelStep300()
        {
            var step = new OrcRecordedStep { Fight = "duel", Dir = Probes("duel", "step300"), Step = 300, Dt = 1.0 / 60, Before = "000-before-begin.json", After = "251-after-end.json", Kinds = new string[0] };
            string c73a = Probes("c7-3a", "duel", "step300");
            step.Boundaries["before:step:begin"] = Path.Combine(c73a, "000-before-begin.json");
            step.Boundaries["after:step:begin"] = Path.Combine(c73a, "001-after-begin.json");
            step.Boundaries["before:step:prelude"] = Path.Combine(c73a, "006-before-prelude.json");
            step.Boundaries["after:step:prelude"] = Path.Combine(c73a, "007-after-prelude.json");
            step.Boundaries["before:step:aftermath"] = Path.Combine(c73a, "226-before-aftermath.json");
            step.Boundaries["after:step:aftermath"] = Path.Combine(c73a, "227-after-aftermath.json");
            step.Boundaries["after:step:props"] = Path.Combine(c73a, "229-after-props.json");
            return step;
        }

        /// <summary>One ulp up, away from 0 or toward it by the sign: never the same bits.</summary>
        private static double OneUlp(double x) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) + 1);

        private static OrcPhaseResult AloneOf(OrcStepResult result, string phase)
        {
            for (int i = 0; i < result.Alone.Count; i++) if (result.Alone[i].Phase == phase) return result.Alone[i];
            return null;
        }

        [Test]
        public void TheDuelsStepRunsAsFarAsThePortGoesAndItsBeginIsTheJs()
        {
            OrcStepResult result = new OrcRunner(T).Run(DuelStep300());
            TestContext.WriteLine(result.Outcome + " " + result.Phase + " " + result.Reason + " @ " + result.Site);
            // Whatever stops it today is a placeholder named with its source site, or the step ran whole and is classed.
            Assert.That(result.Outcome, Is.Not.EqualTo(OrcOutcome.Unloadable).And.Not.EqualTo(OrcOutcome.Threw), result.Reason);
            if (result.Outcome == OrcOutcome.Stopped) Assert.That(result.Reason, Does.StartWith("not ported: "));
            // Begin ran in the whole step and its world is the JS's after:step:begin, bit for bit; alone too.
            Assert.That(result.EqualPhases, Does.Contain("begin"));
            Assert.That(result.DriftPhase, Is.Not.EqualTo("begin"));
            Assert.That(AloneOf(result, "begin").Outcome, Is.EqualTo(OrcOutcome.Equal), AloneOf(result, "begin").FirstDifference);
        }

        [Test]
        public void ARunnerThatSeesOneUlp()
        {
            var options = new OrcOptions { MutateAfter = StepPhase.Begin, Mutate = world => world.Fighters[0].X[0] = OneUlp(world.Fighters[0].X[0]) };
            OrcStepResult result = new OrcRunner(T, options).Run(DuelStep300());
            // One ulp in one coordinate, after a phase that runs: the step's world is no longer the JS's after that phase, and that is the first thing named.
            Assert.That(result.DriftPhase, Is.EqualTo("begin"));
            Assert.That(result.DriftDifferences, Is.Not.Empty);
            Assert.That(result.DriftDifferences[0].Path, Is.EqualTo("world.fighters[0].x[0]"));
            Assert.That(OrcClass.Of(result.DriftDifferences), Is.EqualTo(OrcOutcome.Differs));
            OrcPhaseResult begin = AloneOf(result, "begin");
            Assert.That(begin.Outcome, Is.EqualTo(OrcOutcome.Differs));
            Assert.That(begin.FirstDifference, Does.StartWith("world.fighters[0].x[0]: "));
        }

        [Test]
        public void TheCodecsClassesAreApartFromAValues()
        {
            Assert.That(OrcClass.Of(new SnapshotDifference("world.fighters[0].x[0]", "0.5", "0.5000000000000001")), Is.EqualTo(OrcOutcome.Differs));
            Assert.That(OrcClass.Of(new SnapshotDifference("world.fighters[0].state", "\"up\"", "\"down\"")), Is.EqualTo(OrcOutcome.Differs));
            Assert.That(OrcClass.Of(new SnapshotDifference("world.quarter", "undefined", "null")), Is.EqualTo(OrcOutcome.Nullish));
            Assert.That(OrcClass.Of(new SnapshotDifference("world.steps", "1", "no key")), Is.EqualTo(OrcOutcome.Keys));
            Assert.That(OrcClass.Of(new SnapshotDifference("world (key order)", "a,b", "b,a")), Is.EqualTo(OrcOutcome.Keys));
            Assert.That(OrcClass.Of(new SnapshotDifference("world.fighters[1].weapon.spec", "row 3 (paired with 4)", "row 9 (paired with 2): sharing differs")), Is.EqualTo(OrcOutcome.Identity));
            Assert.That(OrcClass.Of(new SnapshotDifference("tables(world.fighters[0].weapon.spec)", "weapons.js:WEAPONS.katana", "not listed")), Is.EqualTo(OrcOutcome.Identity));
            // A value's difference anywhere makes the comparison Differs; codec classes alone take the first one's class.
            var mixed = new List<SnapshotDifference> { new SnapshotDifference("world.quarter", "undefined", "null"), new SnapshotDifference("world.time", "1", "2") };
            Assert.That(OrcClass.Of(mixed), Is.EqualTo(OrcOutcome.Differs));
            Assert.That(OrcClass.Of(new List<SnapshotDifference> { new SnapshotDifference("world.quarter", "undefined", "null") }), Is.EqualTo(OrcOutcome.Nullish));
            Assert.That(OrcClass.Of(new List<SnapshotDifference>()), Is.EqualTo(OrcOutcome.Equal));
        }

        /// <summary>
        /// Every recorded step of HACS_ORC_DIR (orc.mjs --corpus --walk): each is equal or stopped by a named placeholder. A step that ran whole and
        /// differs, in a value or in the codec's classes, or threw, or could not be loaded, fails here with its first difference: that is a port gap.
        /// The one exception is a step a deviation row names in its `orc` list (a D39 fix moves it by design): a step that ran and differs there is
        /// excused, counted and named in the output with its row; a listed step that is equal, stopped, or not in the corpus fails, so an excusal
        /// cannot go stale. A step that threw or could not be loaded is never excused.
        /// </summary>
        [Test]
        public void EveryRecordedStepIsEqualOrStoppedByAPlaceholder()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_ORC_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_ORC_DIR not set (node unity/Tools~/live/orc.mjs --corpus --walk --out <dir>)");
            Dictionary<string, string> excusable = ExcusedSteps();
            var excusedHere = new Dictionary<string, string>();
            var runner = new OrcRunner(T);
            var gaps = new List<string>();
            int count = 0;
            foreach (OrcRecordedStep step in OrcCorpus.Steps(dir)) // js-for-of
            {
                OrcStepResult result = runner.Run(step);
                count += 1;
                string key = result.Fight + "@" + result.Step;
                if (result.Outcome == OrcOutcome.Equal || result.Outcome == OrcOutcome.Stopped)
                {
                    if (excusable.TryGetValue(key, out string stale)) gaps.Add(key + " is excused by " + stale + " but is " + result.Outcome + ": the excusal is stale");
                    continue;
                }
                if (OrcClass.Ran(result.Outcome) && excusable.TryGetValue(key, out string row))
                {
                    excusedHere[key] = row;
                    continue;
                }
                gaps.Add(key + " " + result.Outcome + ": " + (OrcClass.Ran(result.Outcome) ? result.Differences[0].ToString() : result.Phase + " " + result.Reason + " @ " + result.Site));
            }
            Assert.That(count, Is.GreaterThan(0), "no recorded steps in " + dir);
            foreach (KeyValuePair<string, string> excusal in excusable)
                if (!excusedHere.ContainsKey(excusal.Key) && !gaps.Exists(g => g.StartsWith(excusal.Key + " "))) gaps.Add(excusal.Key + " is excused by " + excusal.Value + " but is not in the corpus: the excusal is stale");
            foreach (KeyValuePair<string, string> excusal in excusedHere) TestContext.WriteLine("excused: " + excusal.Key + " by " + excusal.Value + " (ran and differs, by a declared fix)");
            TestContext.WriteLine(count + " recorded steps, " + excusedHere.Count + " excused by deviation rows");
            Assert.That(gaps, Is.Empty, string.Join("\n", gaps));
        }

        /// <summary>
        /// The ORC steps the deviation rows excuse (unity/oracle2/deviations/*.json, D39: a fix the C# makes on purpose differs from the JS record
        /// there, and the row says which recorded steps it moves, `"orc": ["fight@step", ...]`): "fight@step" -> the row's file.
        /// </summary>
        private static Dictionary<string, string> ExcusedSteps()
        {
            string dir = null;
            for (var d = new DirectoryInfo(SimFiles.Root); d != null && dir == null; d = d.Parent)
            {
                string at = Path.Combine(d.FullName, "oracle2", "deviations");
                if (Directory.Exists(at)) dir = at;
            }
            if (dir == null) throw new DirectoryNotFoundException("oracle2/deviations not found above " + SimFiles.Root);
            var excused = new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                DataNode row = Data.ParseJson(File.ReadAllText(file), Path.GetFileName(file));
                if (!row.Has("orc")) continue;
                foreach (DataNode item in row["orc"].Items) excused[item.Text()] = Path.GetFileName(file);
            }
            return excused;
        }
    }
}
