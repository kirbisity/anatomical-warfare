using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5c, phase parity: the step's `arrows`, `nets`, `thrown` (physics.js:5227-5229) and the substep's `whips` (:5164) run alone
    /// from the JS's `before` record (Tools~/probes-c7-5c.mjs, Tests/Probes~/c7-5c) and saved: the JS's `after` record, positions and
    /// velocities to 1e-9 relative, the rest exact, `rng.state` exact; an `after` kept as the sha256 of its text (.sha256, to keep the set
    /// small) is compared EXACT: the sha256 of the save's text (a record round trips byte for byte). A boundary whose phase reaches another
    /// slice's unported function (or a key the census never saw) has its `before` alone, and the run must stop there, at that slice's
    /// placeholder and nowhere else; once that placeholder is the port, it must run to the end, inconclusive until its `after` is written.
    /// </summary>
    public class ShotPhaseTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5c");

        private const double Dt = 1.0 / 60;

        /// <summary>The pairs the C# runs to the end: fight, step, phase.</summary>
        private static readonly object[] Pairs =
        {
            new object[] { "archers", 100, "arrows" },  // one arrow on the ground (aging), the others done
            new object[] { "archers", 300, "arrows" },  // that arrow 3.33 s on the ground: past half of ARROW.stays (6 s), not done (hashed)
            new object[] { "archers", 460, "arrows" },  // that arrow goes done (ARROW.stays)
            new object[] { "archers", 100, "nets" },    // no net: world.nets undefined
            new object[] { "archers", 100, "whips" },   // no whip in hand: every man passed over
            new object[] { "port", 100, "thrown" },     // a grenade in the air: it falls toward the floor under it
        };

        /// <summary>
        /// The `before` records written alone because their phase stopped at another slice's placeholder, which run to the end since that
        /// placeholder became the merged port (A8a: IntentFns.Hostile, FieldWorks.WorksOf): fight, step, phase, the placeholder's source site.
        /// With no `after` to compare, each is inconclusive until probes-c7-5c.mjs writes its `after` (the boundary added there, the script rerun,
        /// the row moved to Pairs), in the one re-record pass after A4 (D34). A8a ran both against their `after` recorded by a scratch copy of
        /// the script (the same drive, the committed `before` byte for byte): the save's text the JS's exactly, rng.state too.
        /// </summary>
        private static readonly object[] AwaitingAfter =
        {
            // Two arrows in the air: flyArrows -> firstHit, the other archer near the line -> nearMissable -> hostile.
            new object[] { "archers", 34, "arrows", "physics.js:3991 hostile (C7.3b)" },
            // One arrow in free flight, no man within NEAR_OFF_LINE of its step: flightStep, firstHit (nothing near: no nearMissable, no
            // capsule), horseOnPath (no horses) run; then screenOnPath (cover.js:68) -> worksOf, whatever the arena (every arrow in flight).
            new object[] { "archers", 50, "arrows", "physics/fieldworks.js:218 worksOf (C7.5d)" },
        };

        /// <summary>
        /// The keys the shot modules read and write that the census never saw (CensusGap; needs/c7-5c-shot.md): no C# world holds one, the
        /// codec fails on it. When E3 types a key, its row here fails: CensusGap's read of it is then the field's. E4a typed world.nets,
        /// world.stage, world.ear, fighter.supplied, weapon.turret, weapon.turretMark and a robot dog's spec.machine: their rows fired and moved
        /// to TheKeysE4aTypedLoadIntoTheirFields.
        /// </summary>
        [TestCase(@"{""o"":{""hangFires"":{""r"":1}}},{""a"":[]}", "hangFires")]
        public void AKeyTheCensusNeverSawDoesNotLoad(string rows, string key)
        {
            SnapshotDoc doc = SnapshotDoc.Parse(@"{""version"":1,""root"":0,""rows"":[" + rows + "]}");
            var thrown = Assert.Throws<FormatException>(() => new SnapshotCodec(T).Load(doc));
            Assert.That(thrown.Message, Does.Contain("." + key + ": no field of ").And.Contain("binds this key"));
        }

        /// <summary>The rows AKeyTheCensusNeverSawDoesNotLoad held for the keys E4a typed: each loads into its field, which the shot modules read.</summary>
        [Test]
        public void TheKeysE4aTypedLoadIntoTheirFields()
        {
            World Load(string rows) => new SnapshotCodec(T).Load(SnapshotDoc.Parse(@"{""version"":1,""root"":0,""rows"":[" + rows + "]}"));
            Assert.That(Load(@"{""o"":{""nets"":{""r"":1}}},{""a"":[]}").Nets, Is.Empty, "world.nets");
            Assert.That(Load(@"{""o"":{""stage"":{""r"":1}}},{""o"":{}}").Stage, Is.Not.Null, "world.stage");
            Assert.That(Load(@"{""o"":{""ear"":{""r"":1}}},{""o"":{""x"":1,""y"":2,""z"":3,""radius"":4}}").Ear.Radius, Is.EqualTo(4.0), "world.ear");
            Assert.That(Load(@"{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""supplied"":1}}").Fighters[0].Supplied, Is.EqualTo(1.0), "fighter.supplied");
            Assert.That(Load(@"{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""weapon"":{""r"":3}}},{""o"":{""turret"":{""r"":4}}},{""o"":{}}").Fighters[0].Weapon.Turret,
                Is.Not.Null, "weapon.turret");
            Assert.That(Load(@"{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""weapon"":{""r"":3}}},{""o"":{""turretMark"":{""r"":4}}},{""a"":[0,1,2]}").Fighters[0].Weapon.TurretMark,
                Is.EqualTo(new double[] { 0, 1, 2 }), "weapon.turretMark");
            IBreed spec = Load(@"{""o"":{""horses"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""spec"":{""r"":3}}},{""o"":{""machine"":true}}").Horses[0].Spec;
            Assert.That(spec, Is.InstanceOf<RobotDog>(), "horse.spec with machine: a robot dog's");
            Assert.That(((RobotDog)spec).Machine, Is.True, "horse.spec.machine");
        }

        [TestCaseSource(nameof(Pairs))]
        public void APhaseRunFromItsBeforeRecordIsItsAfterRecord(string fight, int step, string phase)
        {
            Record before = Find(fight, step, "before", phase);
            Record after = Find(fight, step, "after", phase);
            Assert.That(after, Is.Not.Null, "no after record");
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(Doc(fight, before));
            uint rngBefore = world.Rng.State;
            Run(world, phase);
            SnapshotDoc actual = codec.SaveProbe(world, before.From);
            if (after.File.EndsWith(".sha256", StringComparison.Ordinal))
            {
                // Kept as its hash: the save's text exactly, or where the save moved from the before record.
                string hash = File.ReadAllText(Path.Combine(ProbeDir, fight, after.File)).Trim();
                if (Sha256(actual.ToJson()) != hash)
                {
                    List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(Doc(fight, before), actual);
                    Assert.Fail("the save is not the JS's after record (sha256); against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
                }
                TestContext.Progress.WriteLine(fight + " step " + step + " " + phase + ": the after record's text exactly (sha256)");
                return;
            }
            SnapshotDoc expected = Doc(fight, after);
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 1e-9 }.Compare(expected, actual);
            Assert.That(differences, Is.Empty, string.Join("; ", differences));

            // The report: how far from exact (every difference a number, its relative distance), and the generator's state.
            List<SnapshotDifference> inexact = new SnapshotDiff { Relative = 0 }.Compare(expected, actual, 1000000);
            double most = 0;
            for (int i = 0; i < inexact.Count; i++)
            {
                double e = Js.ToNumber(inexact[i].Expected);
                double a = Js.ToNumber(inexact[i].Actual);
                Assert.That(double.IsNaN(e) || double.IsNaN(a), Is.False, "a difference that is not a number: " + inexact[i]);
                double scale = Js.Max(Math.Abs(e), Math.Abs(a));
                double relative = scale == 0 ? 0 : Math.Abs(e - a) / scale;
                if (relative > most) most = relative;
            }
            uint rngAfter = new SnapshotCodec(T).LoadProbe(expected).Rng.State;
            Assert.That(world.Rng.State, Is.EqualTo(rngAfter), "rng.state");
            TestContext.Progress.WriteLine(fight + " step " + step + " " + phase + ": " + inexact.Count + " values not bit-exact, max relative "
                + Js.NumberToString(most) + "; rng " + (rngBefore == rngAfter ? "untouched" : "advanced") + ", exact");
        }

        /// <summary>
        /// A record of AwaitingAfter runs to the end (a stop anywhere fails it), then is inconclusive for want of its `after`. (C7.5c's test that
        /// such a record stops at its placeholder and nowhere else had these two rows; it goes with them, and comes back with a Stops list when
        /// the script writes a `before` alone again.)
        /// </summary>
        [TestCaseSource(nameof(AwaitingAfter))]
        public void APhaseWhosePlaceholderWasSwappedRunsToTheEnd(string fight, int step, string phase, string site)
        {
            Record before = Find(fight, step, "before", phase);
            Assert.That(Find(fight, step, "after", phase), Is.Null, "an after record: move this row to Pairs");
            World world = new SnapshotCodec(T).LoadProbe(Doc(fight, before));
            Run(world, phase);
            Assert.Inconclusive(fight + " step " + step + " " + phase + " runs to the end (before A8a it stopped at " + site + "); no after record to compare: add 'after:step:"
                + phase + "' at step " + step + " to probes-c7-5c.mjs in the re-record after A4");
        }

        /// <summary>Every record the script wrote is one of the cases above, and the set stays small.</summary>
        [Test]
        public void EveryFixtureIsACaseAndTheSetIsSmall()
        {
            var used = new OrderedSet<string>();
            AddUsed(used, Pairs, true);
            AddUsed(used, AwaitingAfter, false);
            string[] fights = Directory.GetDirectories(ProbeDir);
            long bytes = 0;
            var unused = new List<string>();
            for (int f = 0; f < fights.Length; f++)
            {
                string fight = Path.GetFileName(fights[f]);
                List<Record> records = Index(fight);
                for (int r = 0; r < records.Count; r++)
                {
                    string key = fight + "/" + records[r].File;
                    if (!used.Contains(key)) unused.Add(key + " (" + records[r].Boundary + ")");
                }
                string[] files = Directory.GetFiles(fights[f], "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++) bytes += new FileInfo(files[i]).Length;
            }
            Assert.That(unused, Is.Empty);
            Assert.That(bytes, Is.LessThan(5L * 1024 * 1024), "Probes~/c7-5c is " + bytes + " bytes");
        }

        private static void AddUsed(OrderedSet<string> used, object[] cases, bool after)
        {
            for (int i = 0; i < cases.Length; i++)
            {
                var row = (object[])cases[i];
                string fight = (string)row[0];
                int step = (int)row[1];
                string phase = (string)row[2];
                used.Add(fight + "/" + Find(fight, step, "before", phase).File);
                if (after) used.Add(fight + "/" + Find(fight, step, "after", phase).File);
            }
        }

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static void Run(World world, string phase)
        {
            switch (phase)
            {
                case "arrows": Stepping.Run(world, StepPhase.Arrows, Dt); return;
                case "nets": Stepping.Run(world, StepPhase.Nets, Dt); return;
                case "thrown": Stepping.Run(world, StepPhase.Thrown, Dt); return;
                case "whips":
                    // The probes dump the first substep (physics.js:5124-5125: h = dt / WORLD.substeps, time = world.time + substep * h).
                    double h = world.Engine.Physics.H.Value;
                    Stepping.Run(world, SubstepPhase.Whips, new Substep(0, h, world.Time));
                    return;
                default: throw new ArgumentException(phase);
            }
        }

        private sealed class Record
        {
            public int Step;
            public int Substep;
            public string Boundary;
            public string File;
            public Lifetime From;
        }

        private static readonly Regex Entry = new Regex(
            "\\{\\s*\"step\": (\\d+),\\s*\"substep\": (-?\\d+),\\s*\"boundary\": \"([^\"]+)\",\\s*\"events\": \\d+,\\s*\"file\": \"([^\"]+)\"(?:,\\s*\"from\": \"(\\w+)\")?\\s*\\}");

        /// <summary>A fight's index.json (the script's, stepdump's format): its records in order.</summary>
        private static List<Record> Index(string fight)
        {
            string text = File.ReadAllText(Path.Combine(ProbeDir, fight, "index.json"));
            var records = new List<Record>();
            MatchCollection found = Entry.Matches(text);
            for (int i = 0; i < found.Count; i++)
            {
                Match m = found[i];
                string file = m.Groups[4].Value;
                // A record sharing the previous boundary's file has no `from`: its file's name says (a substep's is NNN-sub<k>-...).
                bool substep = m.Groups[5].Success ? m.Groups[5].Value == "Substep" : Regex.IsMatch(Path.GetFileName(file), @"^\d{3}-sub\d+-");
                records.Add(new Record
                {
                    Step = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                    Substep = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                    Boundary = m.Groups[3].Value,
                    File = file,
                    From = substep ? Lifetime.Substep : Lifetime.Step,
                });
            }
            Assert.That(found.Count, Is.EqualTo(Regex.Matches(text, "\"boundary\"").Count), fight + "/index.json: every record read");
            return records;
        }

        /// <summary>The record at `edge` of `phase` in the step (a substep phase: its first substep), or null.</summary>
        private static Record Find(string fight, int step, string edge, string phase)
        {
            string level = phase == "whips" ? "substep" : "step";
            List<Record> records = Index(fight);
            for (int i = 0; i < records.Count; i++)
                if (records[i].Step == step && records[i].Boundary == edge + ":" + level + ":" + phase && records[i].Substep == (level == "substep" ? 0 : -1))
                    return records[i];
            return null;
        }

        private static SnapshotDoc Doc(string fight, Record record)
        {
            Assert.That(record, Is.Not.Null, fight + ": no such record");
            return SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, fight, record.File)));
        }
    }
}
