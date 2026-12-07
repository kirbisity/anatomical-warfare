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
    /// A11c: verdict, verdictPending and finalChargeAuto are census fields too (its verdict fights), and BattleEnd's BattleVerdict and
    /// BattleDefeat are gone for the census's Verdict and VerdictPending; the defeat and the verdict are written on the world below.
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
        /// battleend.js:182 keepContact, judgeBattle's first write: `world.contactLook = world.time`, a new key, so the first key the call adds
        /// after the record's own. The keys judgeBattle writes after it (collapseSince, verdictLog, sidePeoples ...) and their order are the
        /// verdict golden's (VerdictGoldenTests, sarhu60@600 judge: the same frame and call, exact by the whole record's sha256). Restated by the
        /// owner's decision (PARITY.md D36): it asserted contactLook the world's last key, true only while stillFighting was a placeholder.
        /// </summary>
        [Test]
        public void JudgeBattleWritesContactLookAsItsFirstNewKey()
        {
            World world = Battle();
            JsKeyLog log = ((IJsKeyLogged)world).KeyLog;
            Assert.That(log, Is.Not.Null, "a loaded world carries its key log");
            int before = log.Count;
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
            Assert.That(log.Count, Is.GreaterThan(before), "judgeBattle adds keys to the world");
            Assert.That(log.KeyAt(before), Is.EqualTo("contactLook"), "a new key, the first the call adds");
            Assert.That(log.UndefinedAt(before), Is.False);
            string saved = new SnapshotCodec(T).SaveProbe(world, Lifetime.Carried).ToJson();
            Assert.That(saved, Does.Contain("\"contactLook\""), "the record holds the key");
        }

        /// <summary>
        /// A11c: world.verdictPending and world.verdict are the census's fields (VerdictPending, Verdict: its verdict:collapsed and
        /// verdict:concluded fights), no longer stand-ins (a read absent, a write thrown). Blue's men all out on a real battle's record: the
        /// collapse's time kept (collapseSince, a time by corner), the defeat after the hold (battleend.js:244, a new key, last), then the
        /// player's Conclude (:277): settleVerdict writes `verdictPending = null` (the key kept, null) and the verdict, a new key last, in the
        /// literal's order with `concluded`.
        /// </summary>
        [Test]
        public void JudgeBattleKeepsTheDefeatAndTheVerdictOnTheWorld()
        {
            World world = Battle();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "blue") world.Fighters[i].State = "out";
            double broke = world.Time;
            Assert.That(BattleEnd.JudgeBattle(D, world), Is.Null, "just broken: not yet");
            Assert.That(world.CollapseSince["blue"], Is.EqualTo(broke), "world.collapseSince.blue");
            Assert.That(world.CollapseSince["red"], Is.Null, "world.collapseSince.red");
            Assert.That(world.VerdictPending, Is.Null, "no defeat before the hold");
            world.Time = broke + BattleEndSpec.HoldFor;
            Assert.That(BattleEnd.JudgeBattle(D, world), Is.Null, "the defeat is not the verdict");
            VerdictPending pending = world.VerdictPending;
            Assert.That(pending, Is.Not.Null, "world.verdictPending");
            Assert.That(new object[] { pending.Winner, pending.Loser, pending.How, pending.Time }, Is.EqualTo(new object[] { "red", "blue", "collapsed", world.Time }));
            JsKeyLog log = ((IJsKeyLogged)world).KeyLog;
            Assert.That(log.KeyAt(log.Count - 1), Is.EqualTo("verdictPending"), "a new key, last");
            Verdict verdict = BattleEnd.ConcludeBattle(world);
            Assert.That(world.Verdict, Is.SameAs(verdict), "world.verdict");
            Assert.That(world.VerdictPending, Is.Null, "the defeat cleared");
            Assert.That(new object[] { verdict.Winner, verdict.How, verdict.Since, verdict.Concluded, verdict.Time }, Is.EqualTo(new object[] { "red", "last", broke + BattleEndSpec.HoldFor, true, world.Time }));
            Assert.That(log.KeyAt(log.Count - 2), Is.EqualTo("verdictPending"));
            Assert.That(log.UndefinedAt(log.Count - 2), Is.False, "`world.verdictPending = null`: present, null");
            Assert.That(log.KeyAt(log.Count - 1), Is.EqualTo("verdict"), "a new key, last");
            string saved = new SnapshotCodec(T).SaveProbe(world, Lifetime.Carried).ToJson();
            Assert.That(saved, Does.Contain("\"verdictPending\":null,\"verdict\":{\"r\":"), "the world's two keys, in the order written");
            Assert.That(saved, Does.Contain("{\"o\":{\"winner\":\"red\",\"how\":\"last\",\"since\":"), "the verdict's row: the literal's order");
            Assert.That(saved, Does.Contain(",\"concluded\":true,\"time\":"), "concluded before time (`{ ...verdict, time }`)");
            Assert.That(BattleEnd.JudgeBattle(D, world), Is.SameAs(verdict), "decided is kept");
        }

        /// <summary>
        /// A11c, AiMindGoldenTests' tripwire flipped: ai.js:3225 sideBeaten reads `world.verdict ?? world.verdictPending` (AiFns.VerdictOf and
        /// VerdictPendingOf read the census's fields): the defeat called against a side beats it; a verdict, even a draw's, is read first.
        /// </summary>
        [Test]
        public void SideBeatenReadsTheWorldsDefeatAndVerdict()
        {
            var world = new World();
            Assert.That(AiFns.SideBeaten(D, world, "blue"), Is.False, "no call made");
            world.VerdictPending = new VerdictPending { Winner = "red", Loser = "blue", How = "collapsed", Time = 10 };
            Assert.That(AiFns.SideBeaten(D, world, "blue"), Is.True, "the defeat called against blue");
            Assert.That(AiFns.SideBeaten(D, world, "red"), Is.False, "red is its winner");
            world.Verdict = new Verdict { Winner = "blue", How = "time", Since = 20, Time = 20 };
            Assert.That(AiFns.SideBeaten(D, world, "red"), Is.True, "the verdict before the defeat");
            Assert.That(AiFns.SideBeaten(D, world, "blue"), Is.False);
            world.Verdict = new Verdict { Winner = null, How = "time", Since = 20, Time = 20 };
            Assert.That(AiFns.SideBeaten(D, world, "blue"), Is.False, "a draw's verdict beats nobody, the defeat standing or not");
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
