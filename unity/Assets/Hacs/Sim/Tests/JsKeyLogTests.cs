using System.Collections.Generic;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice E4b (1): the key log of a class whose key order the fight's history decides (Engine/JsKeyLog.cs). The intent is the case
    /// that asks for it: physics.js:3356 makes it from a literal, then adds keys by branch (sway, bank :3398, roll :3409), so the order a
    /// step leaves is the statements', not the census' (which puts bank before roll). Each test sets the same values with and without
    /// the log's calls: only the log changes what the snapshot says.
    /// </summary>
    public class JsKeyLogTests
    {
        /// <summary>A world whose one fighter's intent is <paramref name="intent"/> (the row's JSON).</summary>
        private static string WorldWithIntent(string intent) =>
            @"{""version"":1,""root"":0,""rows"":[{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""intent"":{""r"":3}}}," + intent + "]}";

        private static SnapshotRow IntentRow(SnapshotDoc doc)
        {
            int row = doc.Root;
            foreach (object step in new object[] { "fighters", 0, "intent" })
            {
                SnapshotRow at = doc.Rows[row];
                SnapshotValue next = step is string key ? at.Values[at.Keys.IndexOf(key)] : at.Values[(int)step];
                Assert.That(next.Kind, Is.EqualTo(SnapshotValueKind.Ref));
                row = next.Row;
            }
            return doc.Rows[row];
        }

        private static (List<string> Keys, List<SnapshotValueKind> Kinds) KeysOf(SnapshotRow row)
        {
            var kinds = new List<SnapshotValueKind>();
            for (int i = 0; i < row.Values.Count; i++) kinds.Add(row.Values[i].Kind);
            return (row.Keys, kinds);
        }

        [Test]
        public void ALoadedObjectSavesBackAsItCame()
        {
            // (The intent's row only: a world this small saves its non-nullable fields too, before E4b as after.)
            string text = WorldWithIntent(@"{""o"":{""lean"":0.25,""offArm"":{""u"":1},""twist"":0.5}}");
            var codec = new SnapshotCodec();
            World world = codec.Load(SnapshotDoc.Parse(text));
            Assert.That(((IJsKeyLogged)world.Fighters[0].Intent).KeyLog.Count, Is.EqualTo(3), "the codec logs a loaded intent's keys");
            (List<string> keys, List<SnapshotValueKind> kinds) = KeysOf(IntentRow(codec.Save(world)));
            Assert.That(keys, Is.EqualTo(new[] { "lean", "offArm", "twist" }), "out of the census' order: as it came");
            Assert.That(kinds, Is.EqualTo(new[] { SnapshotValueKind.Number, SnapshotValueKind.Undefined, SnapshotValueKind.Number }));
        }

        [Test]
        public void AKeyAddedToALoadedObjectGoesLastInTheOrderTheCodeAddsIt()
        {
            string text = WorldWithIntent(@"{""o"":{""twist"":0.5,""lean"":0.25}}");
            var codec = new SnapshotCodec();
            World world = codec.Load(SnapshotDoc.Parse(text));
            Intent intent = world.Fighters[0].Intent;
            intent.Roll = 0.1;
            intent.JsSet("roll");
            intent.Bank = 0.2;
            intent.JsSet("bank");
            Assert.That(KeysOf(IntentRow(codec.Save(world))).Keys, Is.EqualTo(new[] { "twist", "lean", "roll", "bank" }));

            // The same values with no log entries: the census' order (bank before roll), as before E4b.
            World unlogged = new SnapshotCodec().Load(SnapshotDoc.Parse(text));
            ((IJsKeyLogged)unlogged.Fighters[0].Intent).KeyLog = null;
            unlogged.Fighters[0].Intent.Roll = 0.1;
            unlogged.Fighters[0].Intent.Bank = 0.2;
            Assert.That(KeysOf(IntentRow(new SnapshotCodec().Save(unlogged))).Keys, Is.EqualTo(new[] { "twist", "lean", "bank", "roll" }));
        }

        [Test]
        public void SettingAKeyUndefinedAddsItHoldingUndefinedAndDeletingRemovesIt()
        {
            string text = WorldWithIntent(@"{""o"":{""twist"":0.5,""lean"":0.25}}");
            var codec = new SnapshotCodec();
            World world = codec.Load(SnapshotDoc.Parse(text));
            Intent intent = world.Fighters[0].Intent;
            intent.OffArm = null;
            intent.JsSetUndefined("offArm");
            intent.Lean = null;
            intent.JsDelete("lean");
            (List<string> keys, List<SnapshotValueKind> kinds) = KeysOf(IntentRow(codec.Save(world)));
            Assert.That(keys, Is.EqualTo(new[] { "twist", "offArm" }));
            Assert.That(kinds[1], Is.EqualTo(SnapshotValueKind.Undefined));

            // `o.k = null` on a key that held undefined: null from then on.
            intent.JsSet("offArm");
            Assert.That(KeysOf(IntentRow(codec.Save(world))).Kinds[1], Is.EqualTo(SnapshotValueKind.Null));
        }

        [Test]
        public void ANewObjectFromALiteralKeepsTheLiteralsOrder()
        {
            World world = new SnapshotCodec().Load(SnapshotDoc.Parse(WorldWithIntent(@"{""o"":{}}")));
            var intent = new Intent { Lean = 0.25, Twist = 0.5 };
            intent.JsKeysFrom("lean", "twist");
            world.Fighters[0].Intent = intent;
            Assert.That(KeysOf(IntentRow(new SnapshotCodec().Save(world))).Keys, Is.EqualTo(new[] { "lean", "twist" }));

            // Made with no log (code not ported with one yet): the census' order, as before E4b.
            world.Fighters[0].Intent = new Intent { Lean = 0.25, Twist = 0.5 };
            Assert.That(KeysOf(IntentRow(new SnapshotCodec().Save(world))).Keys, Is.EqualTo(new[] { "twist", "lean" }));
        }

        [Test]
        public void AKeyLoggedUndefinedThatTheCodeGaveAValueIsThatValueThenItsNull()
        {
            var codec = new SnapshotCodec();
            World world = codec.Load(SnapshotDoc.Parse(WorldWithIntent(@"{""o"":{""offArm"":{""u"":1}}}")));
            Intent intent = world.Fighters[0].Intent;
            intent.OffArm = "l";
            Assert.That(KeysOf(IntentRow(codec.Save(world))).Kinds[0], Is.EqualTo(SnapshotValueKind.String));
            intent.OffArm = null;
            Assert.That(KeysOf(IntentRow(codec.Save(world))).Kinds[0], Is.EqualTo(SnapshotValueKind.Null), "as a loaded key was before E4b");
        }

        [Test]
        public void ALogWithAKeyNoFieldBindsFailsTheSave()
        {
            World world = new SnapshotCodec().Load(SnapshotDoc.Parse(WorldWithIntent(@"{""o"":{""twist"":0.5}}")));
            world.Fighters[0].Intent.JsSet("noSuchKey");
            var thrown = Assert.Throws<System.InvalidOperationException>(() => new SnapshotCodec().Save(world));
            Assert.That(thrown.Message, Does.Contain("noSuchKey"));
        }

        [Test]
        public void TheLogIsJsKeySemantics()
        {
            JsKeyLog log = JsKeyLog.Of("a", "b");
            log.Set("a", true);
            Assert.That(log.KeyAt(0), Is.EqualTo("a"), "an existing key keeps its place");
            Assert.That(log.UndefinedAt(0), Is.True);
            log.Set("c");
            log.Delete("a");
            log.Set("a");
            Assert.That(new[] { log.KeyAt(0), log.KeyAt(1), log.KeyAt(2) }, Is.EqualTo(new[] { "b", "c", "a" }), "deleted then set: last");
            Assert.That(log.UndefinedAt(2), Is.False);
            Assert.That(log.Has("a") && !log.Has("d"), Is.True);
        }
    }
}
