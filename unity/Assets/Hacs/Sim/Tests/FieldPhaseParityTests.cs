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
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name)));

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
        // B8 (Tools~/probe/mechanisms.mjs): the wall's ladder being raised (step 300), stood (643) and boarded (688); a blade caught in the
        // wolf-brush and held (40), and wrenched free (90).
        [TestCase("mech-ladder", "step300", StepPhase.Mire, "mire")]
        [TestCase("mech-ladder", "step300", StepPhase.Ladders, "ladders")]
        [TestCase("mech-ladder", "step643", StepPhase.Mire, "mire")]
        [TestCase("mech-ladder", "step643", StepPhase.Ladders, "ladders")]
        [TestCase("mech-ladder", "step688", StepPhase.Mire, "mire")]
        [TestCase("mech-ladder", "step688", StepPhase.Ladders, "ladders")]
        [TestCase("mech-brush", "step40", StepPhase.Brushes, "brushes")]
        [TestCase("mech-brush", "step90", StepPhase.Brushes, "brushes")]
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

        /// <summary>
        /// The memos a loaded world needs (walkfield.js:53 walkGrids, fieldworks.js:192 compiledWorks: identity memos, not dumped): unseeded, the
        /// world compiles its works afresh, so its loaded walk grids and its fighter's alongWall.wall are not the works it is handed; seeded
        /// (WalkFieldFns.SeedLoaded), they are, and nearestWalk asks the loaded field as it stands (walkFieldOf, :304: same grid, not yet
        /// WALKFIELD.every old) instead of making it again. Agincourt at step 8: both sides' fields on one grid, and an archer along a wall.
        /// </summary>
        [Test]
        public void ALoadedWorldsWalkFieldsAndWorksAreItsOwnOnceSeeded()
        {
            string text = Record("scenario-agincourt", "step8", "before-mire");
            World cold = Load(text);
            Grid loaded = cold.WalkFields["blue"].Grid;
            GridWorks fresh = Physics.FieldWorks.WorksOf(cold.Memo, cold.Arena);
            Assert.That(fresh, Is.Not.SameAs(loaded.Works), "unseeded: the works compiled afresh");

            World world = Load(text);
            Physics.WalkFieldFns.SeedLoaded(world);
            WalkField field = world.WalkFields["blue"];
            Grid grid = field.Grid;
            Assert.That(world.WalkFields["red"].Grid, Is.SameAs(grid), "one grid for both sides");
            GridWorks works = Physics.FieldWorks.WorksOf(world.Memo, world.Arena);
            Assert.That(works, Is.SameAs(grid.Works), "the works WorksOf hands out are the loaded grid's");
            Assert.That(Physics.FieldWorks.WallsOf(works, world), Is.SameAs(grid.Walls), "wallsOf is the loaded grid's walls array");
            Fighter along = FirstAlong(world);
            Assert.That(along, Is.Not.Null, "an archer along a wall");
            bool same = false;
            for (int w = 0; w < works.Walls.Count; w++) same |= ReferenceEquals(works.Walls[w], along.AlongWall.Wall);
            Assert.That(same, Is.True, "his alongWall.wall is one of the compiled works' walls, by reference");
            bool coldSame = false;
            for (int w = 0; w < fresh.Walls.Count; w++) coldSame |= ReferenceEquals(fresh.Walls[w], FirstAlong(cold).AlongWall.Wall);
            Assert.That(coldSame, Is.False, "unseeded, it is not");

            // nearestWalk at a spot inside the grid and its inner box (the grid stops at the floor's edge), with no man of the side within two
            // cells (so no man is asked of: inFight is C7.3b's).
            Assert.That(world.Time - field.At, Is.LessThan(Physics.WalkFieldSpec.Every), "the loaded field is fresh");
            double[] dist = field.Dist;
            double at = field.At;
            double x = Js.Max(grid.Inner.X[0], grid.X0) + 0.5;
            double z = Js.Max(grid.Inner.Z[0], grid.Z0) + 0.5;
            Assert.That(QuietCell(grid, field, x, z), Is.True, "no man near the asked spot");
            Physics.WalkNearest near = Physics.WalkFieldFns.NearestWalk(world, "blue", x, z);
            Assert.That(near, Is.Not.Null);
            Assert.That(world.WalkFields["blue"], Is.SameAs(field), "walkFieldOf kept the loaded field");
            Assert.That(field.Grid, Is.SameAs(grid));
            Assert.That(field.Dist, Is.SameAs(dist), "not made again");
            Assert.That(field.At, Is.EqualTo(at), "not spread again");
        }

        private static Fighter FirstAlong(World world)
        {
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].AlongWall != null) return world.Fighters[i];
            return null;
        }

        /// <summary>No man in `field.near` within WALK_NEAR (2) cells of the cell of (x, z).</summary>
        private static bool QuietCell(Grid grid, WalkField field, double x, double z)
        {
            double ci = Math.Floor((x - grid.X0) / 1);
            double cj = Math.Floor((z - grid.Z0) / 1);
            for (int slot = 0; slot < field.Near.Slots; slot++)
            {
                if (!field.Near.TryAt(slot, out double node, out double[] _)) continue;
                double i = Math.Floor(node / grid.Nz);
                double j = node - i * grid.Nz;
                if (Math.Abs(i - ci) <= 2 && Math.Abs(j - cj) <= 2) return false;
            }
            return true;
        }

        /// <summary>The Mire records do work: the JS's after differs from its before (else the parity above would prove nothing).</summary>
        [TestCase("scenario-agincourt", "step8")]
        [TestCase("scenario-qiJiguang", "step20")]
        public void TheMireRecordsAreAPhaseAtWork(string fight, string step) =>
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(Record(fight, step, "before-mire")), SnapshotDoc.Parse(Record(fight, step, "after-mire")), 1), Is.Not.Empty);

        /// <summary>B8's Ladders and Brushes records do work too: the raise under way, the ladder stood, a man put onto it; a blade held, then freed.</summary>
        [TestCase("mech-ladder", "step300", "ladders")]
        [TestCase("mech-ladder", "step643", "ladders")]
        [TestCase("mech-ladder", "step688", "ladders")]
        [TestCase("mech-brush", "step40", "brushes")]
        [TestCase("mech-brush", "step90", "brushes")]
        public void TheMechanismRecordsAreAPhaseAtWork(string fight, string step, string name) =>
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(Record(fight, step, "before-" + name)), SnapshotDoc.Parse(Record(fight, step, "after-" + name)), 1), Is.Not.Empty);
    }
}
