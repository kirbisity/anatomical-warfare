using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity (ENGINE-DESIGN 4.4) for slice C7.5e's two phases, Artillery (physics.js:5230) and Flame (:5232), on the fixtures
    /// Tools~/probes-c7-5e-fire-guns.mjs makes (Tests/Probes~/c7-5e-fire-guns: scenario-pride, step 1): each `before:step:<phase>` record
    /// loaded with the Tables, the phase run alone (Stepping.Run, dt 1/60 as the fight steps), saved, and the save's text compared EXACT with the
    /// JS's `after:step:<phase>` record, kept as the sha256 of its text (after.json: a record round trips byte for byte); and `world.rng` drawn
    /// alike (no draw). On a mismatch the save is diffed against the before record to show where it moved.
    /// No corpus fight has a gun, a flamethrower or a lit torch, so stepWorld's guards (`if (world.artillery)`, `if (world.flame)`) skip both
    /// phases here: this is the guards' parity. The phases' work is checked against the JS by FireGunsGoldenTests, and (B8) on the records of
    /// the fights made for them (ThePhaseAtWorkIsTheJs).
    /// </summary>
    public class FireGunsPhaseParityTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5e-fire-guns", "scenario-pride");

        /// <summary>The before record of `phase` at step 1 (stepdump names it `step1/<seq>-before-<phase>.json`).</summary>
        private static string Before(string phase)
        {
            string[] files = Directory.GetFiles(Path.Combine(Fixtures, "step1"), "*-before-" + phase + ".json");
            Assert.That(files.Length, Is.EqualTo(1), "before " + phase);
            return files[0];
        }

        /// <summary>The sha256 (hex) of the JS's after record of `phase` at step 1, from after.json.</summary>
        private static string AfterHash(string phase)
        {
            DataNode after = Data.Parse(File.ReadAllText(Path.Combine(Fixtures, "after.json")), "after.json")["tables"]["after"];
            string found = null;
            foreach (KeyValuePair<string, DataNode> record in after.Members) // js-for-of
                if (record.Key.StartsWith("step1/") && record.Key.EndsWith("-after-" + phase + ".json")) found = record.Value.Text();
            Assert.That(found, Is.Not.Null, "after " + phase);
            return found;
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

        [TestCase(StepPhase.Artillery, "artillery")]
        [TestCase(StepPhase.Flame, "flame")]
        public void ThePhaseAloneTakesTheBeforeRecordToTheAfter(StepPhase phase, string name)
        {
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Before(name)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            Assert.That(world.Fighters.Count, Is.EqualTo(2), "scenario-pride's two men");
            uint rng = world.Rng.State;
            Stepping.Run(world, phase, 1.0 / 60);
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            string text = saved.ToJson();
            if (Sha256(text) != AfterHash(name))
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail(name + ": the save is not the JS's after record; against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
            Assert.That(world.Rng.State, Is.EqualTo(rng), "no draw: the JS drew none between the records");
        }

        // ---- B8: the phases at work ----------------------------------------------------------------------------------------------

        /// <summary>A record of B8's (Probes~/c7-5e-fire-guns/<fight>/<step>/*-<suffix>.json.gz, Tools~/probes-c7-5e-fire-guns.mjs AT_WORK), unzipped.</summary>
        private static string AtWork(string fight, string step, string suffix)
        {
            string[] files = Directory.GetFiles(Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5e-fire-guns", fight, step), "*-" + suffix + ".json.gz");
            Assert.That(files.Length, Is.EqualTo(1), fight + " " + step + " " + suffix);
            using (var file = File.OpenRead(files[0]))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>
        /// B8's fights where the phases do their work (Tools~/probe/mechanisms.mjs, and the census corpus' flamethrower): mech-cannon, the folangji's
        /// canister fired at step 1 and its balls in the rank at 3, its gunner serving it at 100; corpus-flame-douse, the jet at 1, the man alight
        /// at 15 and burning at 100; mech-torch, the torch held at 1, let fall before 301. Each phase run alone from the JS's before record, saved and
        /// diffed EXACT (Relative 0) against its after record. `blocker`: what stops it today (a placeholder, or the codec refusing the record),
        /// asserted as the one listed, then the case is ignored; ORC's table (scratchpad b8/TABLE.md) names the same stops.
        /// </summary>
        [TestCase("mech-cannon", "step1", StepPhase.Artillery, "artillery", null)]
        // (Cover's worksOf is FieldWorks.WorksOf since A8a; bulletReference's normaliseInputs and buildBody are Bodies' since A8b-2, so a ball in
        // the rank now reaches the roots' fitToHands.)
        [TestCase("mech-cannon", "step3", StepPhase.Artillery, "artillery", "not ported: physics.js:618 fitToHands (C7.1)")]
        [TestCase("mech-cannon", "step100", StepPhase.Artillery, "artillery", null)]
        [TestCase("corpus-flame-douse", "step1", StepPhase.Flame, "flame", null)]
        // (surfaceAt is SURF's Surface.SurfaceAt, protectionAt and dropWeapon Arms', since A8b-2: the man burning at 100 runs whole; the man
        // alight at 15 reaches the roots' shakenLoose.)
        [TestCase("corpus-flame-douse", "step15", StepPhase.Flame, "flame", "not ported: physics.js:728 shakenLoose (C7.1)")]
        [TestCase("corpus-flame-douse", "step100", StepPhase.Flame, "flame", null)]
        [TestCase("mech-torch", "step1", StepPhase.Flame, "flame", "snapshot: world.fighters[1].body.inputs.look.faceId: no field of BodyLook binds this key")]
        [TestCase("mech-torch", "step301", StepPhase.Flame, "flame", "snapshot: world.fighters[1].body.inputs.look.faceId: no field of BodyLook binds this key")]
        public void ThePhaseAtWorkIsTheJs(string fight, string step, StepPhase phase, string name, string blocker)
        {
            string before = AtWork(fight, step, "before-" + name);
            SnapshotDoc expected = SnapshotDoc.Parse(AtWork(fight, step, "after-" + name));
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(before), expected, 1), Is.Not.Empty, "the JS phase does work in this record");
            var codec = new SnapshotCodec(T);
            World world;
            try
            {
                world = codec.LoadProbe(SnapshotDoc.Parse(before));
                Stepping.Run(world, phase, 1.0 / 60);
            }
            catch (System.Exception e) when (e is NotPortedException || e is System.FormatException)
            {
                Assert.That(blocker, Is.Not.Null, "stopped: " + e.Message);
                Assert.That(e.Message, Does.StartWith(blocker), "the stop this record reaches is the one listed for it");
                Assert.Ignore("blocked by " + blocker);
                return;
            }
            Assert.That(blocker, Is.Null, "listed as blocked by " + blocker + ", but it ran");
            List<SnapshotDifference> found = new SnapshotDiff { Relative = 0 }.Compare(expected, codec.SaveProbe(world, Lifetime.Step), 30);
            Assert.That(found, Is.Empty, fight + " " + step + " " + name + ": " + string.Join("; ", found));
        }
    }
}
