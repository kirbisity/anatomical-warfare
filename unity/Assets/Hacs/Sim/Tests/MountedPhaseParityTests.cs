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
    /// Phase parity of mounted.js (slice C7.5b, unity/ENGINE-DESIGN.md 4.4) on the probes Tools~/probes-c7-5b.mjs wrote (Tests/Probes~/c7-5b:
    /// riders, riderfoot, bleeds; each fight's index.json lists its before/after pairs): the record before the phase loaded with the Tables,
    /// the phase run alone (Stepping.Run), saved, and compared with the record after it: numbers to 1e-9 relative (the diff's floor 1e-12 near
    /// 0), everything discrete exact, `rng.state` exact. A pair whose run reaches another slice's placeholder (NotPortedException) is skipped
    /// naming it, and only if it is the one listed for it here: any other placeholder, or none, fails.
    /// </summary>
    public class MountedPhaseParityTests
    {
        private static readonly Tables T = HorsesFixture.T;

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5b");

        /// <summary>
        /// The placeholder each blocked pair reaches first (fight/step/phase); none since A8b-2 (a horse going asked fieldworks.js whether it
        /// founders, horseFounders, C7.5d, then pose.js twoBoneIK, C6b.3, posed it; a man with a stroke going looked at his held blades, heldBlades,
        /// C7.1). A pair not listed runs whole.
        /// </summary>
        private static readonly string[] Blocked =
        {
            // (riders/206/horseContacts ran to crowdNear until A8a swapped it for CrowdGridFns.CrowdNear; riderfoot/227/horseContacts ran to
            // heldBlades until A8b-2 swapped it for Arms.HeldBlades.)
        };

        private static string BlockerOf(string pair)
        {
            for (int i = 0; i < Blocked.Length; i += 2) if (Blocked[i] == pair) return Blocked[i + 1];
            return null;
        }

        public static IEnumerable<TestCaseData> Pairs()
        {
            string[] fights = Directory.GetDirectories(ProbeDir);
            Array.Sort(fights, string.CompareOrdinal);
            for (int f = 0; f < fights.Length; f++)
            {
                string fight = Path.GetFileName(fights[f]);
                // (An index has stepdump's shape, not a data file's: read inside one.)
                string text = File.ReadAllText(Path.Combine(fights[f], "index.json"));
                DataNode records = Data.Parse("{\"version\":1,\"index\":" + text + "}", fight + "/index.json")["index"]["records"];
                for (int r = 0; r < records.Count; r++)
                {
                    DataNode record = records[r];
                    int step = record["step"].Int();
                    int substep = record["substep"].Int();
                    string phase = record["phase"].Text();
                    yield return new TestCaseData(fight, step, substep, phase, record["before"].Text(), record["after"].Text())
                        .SetName("PhaseMatchesTheJs(" + fight + " step " + step + (substep >= 0 ? " sub " + substep : "") + " " + phase + ")");
                }
            }
        }

        [TestCaseSource(nameof(Pairs))]
        public void PhaseMatchesTheJs(string fight, int step, int substep, string phase, string before, string after)
        {
            SnapshotDoc beforeDoc = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, fight, before)));
            SnapshotDoc afterDoc = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, fight, after)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(beforeDoc);
            Lifetime from = substep >= 0 ? Lifetime.Substep : Lifetime.Step;
            Assert.That(codec.SaveProbe(world, from).ToJson(), Is.EqualTo(beforeDoc.ToJson()), "the record before loads and saves back as it is");

            string blocker = BlockerOf(fight + "/" + step + "/" + phase);
            try
            {
                Run(world, phase, substep);
            }
            catch (NotPortedException e)
            {
                Assert.That(e.Message, Is.EqualTo("not ported: " + blocker), "the placeholder this pair reaches is the one listed for it");
                Assert.Ignore("blocked by " + blocker);
            }
            Assert.That(blocker, Is.Null, "listed as blocked by " + blocker + ", but it ran");

            SnapshotDoc saved = codec.SaveProbe(world, from);
            List<SnapshotDifference> found = new SnapshotDiff().Compare(afterDoc, saved, 50);
            TestContext.Progress.WriteLine(fight + " step " + step + " " + phase + ": max relative difference " + Js.NumberToString(MaxRelative(afterDoc, saved))
                + ", rng.state " + (world.Rng.State == RngStateOf(afterDoc) ? "exact" : "DIFFERS"));
            Assert.That(found, Is.Empty, string.Join("; ", found));
        }

        /// <summary>The phase alone, with the locals stepWorld gives it: h (physics.js:5120), the substep's time (:5125), dt = h × WORLD.substeps.</summary>
        private static void Run(World world, string phase, int substep)
        {
            double h = world.Engine.Physics.H.Value;
            switch (phase)
            {
                case "horses":
                    Stepping.Run(world, SubstepPhase.Horses, new Substep(substep, h, world.Time + substep * h));
                    return;
                case "horseContacts":
                    Stepping.Run(world, SubstepPhase.HorseContacts, new Substep(substep, h, world.Time + substep * h));
                    return;
                case "horseTimers":
                    Stepping.Run(world, StepPhase.HorseTimers, h * T.Config.World.Substeps);
                    return;
                default: throw new ArgumentException("no phase " + phase);
            }
        }

        /// <summary>The largest relative difference of any number between the two (an exact walk; 0 where they are equal).</summary>
        private static double MaxRelative(SnapshotDoc expected, SnapshotDoc actual)
        {
            List<SnapshotDifference> all = new SnapshotDiff { Relative = 0 }.Compare(expected, actual, 100000);
            double most = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (!double.TryParse(all[i].Expected, NumberStyles.Float, CultureInfo.InvariantCulture, out double e)) continue;
                if (!double.TryParse(all[i].Actual, NumberStyles.Float, CultureInfo.InvariantCulture, out double a)) continue;
                double scale = Math.Max(Math.Abs(e), Math.Abs(a));
                if (scale > 0) most = Math.Max(most, Math.Abs(e - a) / scale);
            }
            return most;
        }

        /// <summary>`world.rng.state` of a record.</summary>
        private static uint RngStateOf(SnapshotDoc doc)
        {
            World world = new SnapshotCodec(T).LoadProbe(doc);
            return world.Rng.State;
        }

        /// <summary>
        /// Mounted.Seams.cs reads `world.arena.ride` as a constant because the census' Arena has no field for it: every world the codec can load
        /// has it undefined. Once the generated Arena gains the key the constant is wrong; this fails then, naming the key, so the accessor is
        /// replaced by a read of the new field. (The E4a merge: a robot dog's keys, world.ear, weapon.turret, a leg's `severed` and the wounds by
        /// key are typed now; this fired for them and their accessors read the fields. A6's census gained `world.arena.ride`, the Last Gate's:
        /// steerInside reads Arena.Ride (F5; CensusReaderFlipTests.ARiderKeepsToTheArenasRide), and no constant accessor is left to list.)
        /// </summary>
        [Test]
        public void TheCensusAccessorsHoldOnlyWhileTheCensusLacksTheirKeys()
        {
            var absent = new (Type Type, string[] Keys)[]
            {
            };
            var found = new List<string>();
            for (int t = 0; t < absent.Length; t++)
            {
                System.Reflection.FieldInfo[] fields = absent[t].Type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                for (int f = 0; f < fields.Length; f++)
                {
                    var js = (JsAttribute)Attribute.GetCustomAttribute(fields[f], typeof(JsAttribute), false);
                    string key = js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1);
                    if (Array.IndexOf(absent[t].Keys, key) >= 0) found.Add(absent[t].Type.Name + "." + key);
                }
            }
            Assert.That(found, Is.Empty, "the census now has these keys: replace their constant accessors in Mounted.Seams.cs");
        }

        /// <summary>Every pair the index lists has both records, and the fixtures stay small.</summary>
        [Test]
        public void FixturesAreListedAndSmall()
        {
            long bytes = 0;
            int pairs = 0;
            foreach (TestCaseData pair in Pairs()) // js-for-of
            {
                for (int i = 4; i < 6; i++)
                {
                    string file = Path.Combine(ProbeDir, (string)pair.Arguments[0], (string)pair.Arguments[i]);
                    Assert.That(File.Exists(file), Is.True, file);
                    bytes += new FileInfo(file).Length;
                }
                pairs++;
            }
            Assert.That(pairs, Is.EqualTo(5));
            Assert.That(bytes, Is.LessThan(5L * 1024 * 1024), "the committed fixtures stay under 5 MB");
        }
    }
}
