using System.Collections.Generic;
using System.IO;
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
    /// phases here: this is the guards' parity. The phases' work is checked against the JS by FireGunsGoldenTests.
    /// </summary>
    public class FireGunsPhaseParityTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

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
    }
}
