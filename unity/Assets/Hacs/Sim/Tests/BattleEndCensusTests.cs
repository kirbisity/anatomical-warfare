using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A6 (E4c): battleend.js's world keys the census now types (collapseSince, verdictLog, contactLook, contactAt; chaseQuietSince ADDED) are
    /// read and written as World's fields in Game/BattleEnd.cs, no longer A11a's stand-ins (a read absent, a write thrown). The reads and
    /// writes a battle reaches on this base, before BattleEnd's placeholders (stillFighting, strengthOf) stop it: keepContact's look
    /// (judgeBattle's first write) and battleTimeLimit's contact. collapseSince and verdictLog lie past sideFighting's placeholders; their
    /// hand-written classes are gone (EngineArchitectureTests: the engine's World names no Hacs.Game type).
    /// </summary>
    public class BattleEndCensusTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        /// <summary>A battle's record (B2's sarhu60 frame 600, a verdict golden site's): 60 men a side, no contact key on its world.</summary>
        private static World Battle()
        {
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "b2-frames", "sarhu60", "frame600.world.json.gz");
            string text;
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                text = reader.ReadToEnd();
            World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(BattleEnd.IsBattle(world), Is.True, "sarhu60 is a battle");
            Assert.That(world.ContactAt, Is.Null, "no contact kept on the record");
            Assert.That(world.ContactLook, Is.Null, "no look kept on the record");
            return world;
        }

        /// <summary>
        /// battleend.js:182 keepContact, judgeBattle's first write: `world.contactLook = world.time`, a new key, last. Then inContact asks
        /// stillFighting (a placeholder here), which throws NotPorted: the write before it stands, as the JS's would.
        /// </summary>
        [Test]
        public void JudgeBattleKeepsItsContactLookOnTheWorldLast()
        {
            World world = Battle();
            NotPortedException stopped = null;
            try
            {
                BattleEnd.JudgeBattle(D, world);
            }
            catch (NotPortedException error)
            {
                stopped = error;
            }
            if (stopped != null) Assert.That(stopped.Message, Does.Not.Contain("contactLook"), "the look's write is no stand-in");
            Assert.That(world.ContactLook, Is.EqualTo(world.Time), "world.contactLook");
            JsKeyLog log = ((IJsKeyLogged)world).KeyLog;
            Assert.That(log, Is.Not.Null, "a loaded world carries its key log");
            Assert.That(log.KeyAt(log.Count - 1), Is.EqualTo("contactLook"), "a new key, last");
            Assert.That(log.UndefinedAt(log.Count - 1), Is.False);
            string saved = new SnapshotCodec(T).SaveProbe(world, Lifetime.Carried).ToJson();
            Assert.That(saved, Does.Contain("\"contactLook\""), "the record holds the key");
        }

        /// <summary>battleend.js:190 battleTimeLimit reads world.contactAt: `max(base, contactAt + timeLimit)`, and `base + approachMost` without one.</summary>
        [Test]
        public void BattleTimeLimitCountsFromTheWorldsContact()
        {
            World world = Battle();
            double @base = world.TimeLimit ?? BattleEndSpec.TimeLimit;
            Assert.That(BattleEnd.BattleTimeLimit(world), Is.EqualTo(@base + BattleEndSpec.ApproachMost), "no contact yet");
            world.ContactAt = 100;
            Assert.That(BattleEnd.BattleTimeLimit(world), Is.EqualTo(Js.Max(@base, 100 + BattleEndSpec.TimeLimit)), "from first contact");
            world.ContactAt = @base + 50;
            Assert.That(BattleEnd.BattleTimeLimit(world), Is.EqualTo(@base + 50 + BattleEndSpec.TimeLimit));
        }
    }
}
