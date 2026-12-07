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
    /// Phase parity (ENGINE-DESIGN 4.4) for slice C7.4b's two step phases, Debris (moveDebris, physics.js:5226) and Lodged (carryStuck, :5235),
    /// on the fixtures Tools~/probes-c7-4b.mjs makes (Tests/Probes~/c7-4b): each `before:step:<phase>` record loaded with the Tables, the phase
    /// run alone (Stepping.Run, dt 1/60 as the fight steps), saved, and the save's text compared EXACT with the JS's after record, kept as the
    /// sha256 of its text (after.json); `world.rng` drawn alike (none). On a mismatch the save is diffed against the before record. Each fixture
    /// is a step at which the phase does work: a weapon falling (the 2v2), a severed piece tumbling (the duel), a shield and weapons falling
    /// (Sarhu's 60), a weapon riding the body it is held in (the wokou level).
    /// </summary>
    public class WoundsPhaseTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-4b");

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

        private static string AfterHash(string fight, int step, string phase)
        {
            DataNode after = Data.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "after.json")), fight + "/after.json")["tables"]["after"];
            string found = null;
            foreach (KeyValuePair<string, DataNode> record in after.Members) // js-for-of
                if (record.Key.StartsWith("step" + step + "/") && record.Key.EndsWith("-after-" + phase + ".json")) found = record.Value.Text();
            Assert.That(found, Is.Not.Null, fight + " after " + phase);
            return found;
        }

        [TestCase("2v2", 310, StepPhase.Debris, "debris")]
        [TestCase("duel", 750, StepPhase.Debris, "debris")]
        [TestCase("battle-sarhu60", 600, StepPhase.Debris, "debris")]
        [TestCase("scenario-wokou", 820, StepPhase.Lodged, "lodged")]
        public void ThePhaseAloneTakesTheBeforeRecordToTheAfter(string fight, int step, StepPhase phase, string name)
        {
            string[] files = Directory.GetFiles(Path.Combine(Fixtures, fight, "step" + step), "*-before-" + name + ".json");
            Assert.That(files.Length, Is.EqualTo(1), fight + " before " + name);
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(files[0]));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            uint rng = world.Rng.State;
            // (The fixture is one where the phase has work: a piece in the air, or one riding a body.)
            bool work = false;
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Engine.Debris piece = world.Debris[i];
                if (phase == StepPhase.Debris ? !piece.Resting && piece.Taken != true && piece.Stuck == null : piece.Stuck != null && piece.Taken != true) work = true;
            }
            Assert.That(work, Is.True, fight + ": the phase has work at this step");
            Stepping.Run(world, phase, 1.0 / 60);
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            if (Sha256(saved.ToJson()) != AfterHash(fight, step, name))
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail(fight + " " + name + ": the save is not the JS's after record; against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
            Assert.That(world.Rng.State, Is.EqualTo(rng), "no draw: the JS drew none between the records");
        }
    }
}
