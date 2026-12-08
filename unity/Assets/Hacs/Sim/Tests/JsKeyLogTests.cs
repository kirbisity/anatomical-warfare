using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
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

        /// <summary>A world whose debris are <paramref name="debris"/> (each a row's JSON, none holding a reference).</summary>
        private static string WorldWithDebris(params string[] debris)
        {
            var items = new List<string>();
            for (int i = 0; i < debris.Length; i++) items.Add(@"{""r"":" + (2 + i) + "}");
            return @"{""version"":1,""root"":0,""rows"":[{""o"":{""debris"":{""r"":1}}},{""a"":[" + string.Join(",", items) + "]}," + string.Join(",", debris) + "]}";
        }

        private static SnapshotRow DebrisRow(SnapshotDoc doc, int at)
        {
            SnapshotRow world = doc.Rows[doc.Root];
            SnapshotValue list = world.Values[world.Keys.IndexOf("debris")];
            Assert.That(list.Kind, Is.EqualTo(SnapshotValueKind.Ref));
            SnapshotValue item = doc.Rows[list.Row].Values[at];
            Assert.That(item.Kind, Is.EqualTo(SnapshotValueKind.Ref));
            return doc.Rows[item.Row];
        }

        [Test]
        public void ADebrisFromALiteralKeepsItsKeysHoldingUndefinedAndALoadedOneSavesBackAsItCame()
        {
            // A loaded debris (releaseWeapon's, of a weapon with no charges, colour or wear): logged from its row, saved back as it came.
            string loaded = @"{""o"":{""id"":0,""kind"":""weapon"",""weapon"":""knife"",""owner"":0,""loaded"":false,""charges"":{""u"":1},""make"":null,"
                + @"""colour"":{""u"":1},""wear"":{""u"":1},""radius"":0.02,""half"":0.15,""resting"":true}}";
            var codec = new SnapshotCodec();
            World world = codec.Load(SnapshotDoc.Parse(WorldWithDebris(loaded)));
            Assert.That(((IJsKeyLogged)world.Debris[0]).KeyLog.Count, Is.EqualTo(12), "the codec logs a loaded debris' keys");

            // releaseWeapon's literal (physics.js:683-687) for such a weapon, logged as Hands.ReleaseWeapon logs it.
            var made = new Debris
            {
                Id = 1, Kind = "weapon", Weapon = "knife", Owner = 0, X = new double[] { 0, 1, 0 }, Loaded = false, Charges = null, Make = null, Colour = null, Wear = null,
                V = new double[] { 0, 0.6, 0 }, Q = new double[] { 0, 0, 0, 1 }, Spin = new double[] { 3, -4, 5 }, Radius = 0.02, Axis = new double[] { 0, 1, 0 }, Half = 0.15,
                Resting = false,
            };
            made.JsKeysFrom("id", "kind", "weapon", "owner", "x", "loaded", "charges", "make", "colour", "wear", "v", "q", "spin", "radius", "axis", "half", "resting");
            made.JsSetUndefined("charges");
            made.JsSetUndefined("colour");
            made.JsSetUndefined("wear");
            world.Debris.Add(made);
            SnapshotDoc saved = codec.Save(world);

            (List<string> keys, List<SnapshotValueKind> kinds) = KeysOf(DebrisRow(saved, 0));
            Assert.That(keys, Is.EqualTo(new[] { "id", "kind", "weapon", "owner", "loaded", "charges", "make", "colour", "wear", "radius", "half", "resting" }), "as it came");
            Assert.That(new[] { kinds[5], kinds[6], kinds[7], kinds[8] },
                Is.EqualTo(new[] { SnapshotValueKind.Undefined, SnapshotValueKind.Null, SnapshotValueKind.Undefined, SnapshotValueKind.Undefined }));

            (keys, kinds) = KeysOf(DebrisRow(saved, 1));
            Assert.That(keys, Is.EqualTo(new[] { "id", "kind", "weapon", "owner", "x", "loaded", "charges", "make", "colour", "wear", "v", "q", "spin", "radius", "axis", "half", "resting" }),
                "the literal's keys, colour and wear among them");
            Assert.That(new[] { kinds[6], kinds[7], kinds[8], kinds[9] },
                Is.EqualTo(new[] { SnapshotValueKind.Undefined, SnapshotValueKind.Null, SnapshotValueKind.Undefined, SnapshotValueKind.Undefined }));

            // Made with no log: the census' fewest-keyed order holding its non-nullish keys, which has neither colour nor wear (A8b-0's four
            // arms golden calls before FX1).
            ((IJsKeyLogged)made).KeyLog = null;
            keys = KeysOf(DebrisRow(new SnapshotCodec().Save(world), 1)).Keys;
            Assert.That(keys, Does.Not.Contain("colour"));
            Assert.That(keys, Does.Not.Contain("wear"));
        }

        [Test]
        public void ALogWithAKeyNoFieldBindsFailsTheSave()
        {
            World world = new SnapshotCodec().Load(SnapshotDoc.Parse(WorldWithIntent(@"{""o"":{""twist"":0.5}}")));
            world.Fighters[0].Intent.JsSet("noSuchKey");
            var thrown = Assert.Throws<System.InvalidOperationException>(() => new SnapshotCodec().Save(world));
            Assert.That(thrown.Message, Does.Contain("noSuchKey"));
        }

        /// <summary>The keys of <paramref name="logged"/>'s key log, in order (null where it has none).</summary>
        private static string[] LogKeys(object logged)
        {
            JsKeyLog log = ((IJsKeyLogged)logged).KeyLog;
            if (log == null) return null;
            var keys = new string[log.Count];
            for (int i = 0; i < keys.Length; i++) keys[i] = log.KeyAt(i);
            return keys;
        }

        /// <summary>The keys of <paramref name="logged"/>'s key log that hold undefined, in order (null where it has no log).</summary>
        private static string[] LogUndefinedKeys(object logged)
        {
            JsKeyLog log = ((IJsKeyLogged)logged).KeyLog;
            if (log == null) return null;
            var keys = new List<string>();
            for (int i = 0; i < log.Count; i++) if (log.UndefinedAt(i)) keys.Add(log.KeyAt(i));
            return keys.ToArray();
        }

        private static string[] DataKeys(DataNode node)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in node.Members) keys.Add(member.Key); // js-for-of
            return keys.ToArray();
        }

        private static string[] Texts(DataNode list)
        {
            var texts = new string[list.Count];
            for (int i = 0; i < texts.Length; i++) texts[i] = list[i].Text();
            return texts;
        }

        /// <summary>
        /// A5a: a world holds MOVES' entries themselves (physics.js:2946 throwPunch: `punch.spec` is MOVES[type]), and a record writes each with
        /// its own keys in its own order (MOVES.lunge: 19 of MoveSpec's 66). gen-moves' reader logs them (OWN_KEYS), so every entry of the
        /// tables, and every object in it a record writes (mass, from, to, fits, couched), holds the source's own keys, those holding undefined
        /// among them (D37: Tests/Golden/moves-keys.json, gen-moves' from the live module: the mirrored moves' `to` and `mid`, moves.js:410,
        /// which moves.json drops); a copy (`{ ...move }`) holds its own log, and `{ ...move, ...change }` adds change's new keys last.
        /// </summary>
        [Test]
        public void AMoveOfTheTablesHoldsTheSourcesKeysAndACopyItsOwnLog()
        {
            DataNode tables = Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"];
            DataNode source = SimFiles.Golden("moves-keys")["MOVES"];
            Moves moves = Moves.Load(tables);
            Assert.That(DataKeys(source), Is.EqualTo(DataKeys(tables["MOVES"])), "the source's MOVES are the data's, in their order");
            int checkedObjects = 0;
            foreach (KeyValuePair<string, DataNode> entry in tables["MOVES"].Members) // js-for-of
            {
                MoveSpec move = moves.All[entry.Key];
                DataNode sourceEntry = source[entry.Key];
                Assert.That(LogKeys(move), Is.EqualTo(Texts(sourceEntry["keys"])), "MOVES." + entry.Key);
                Assert.That(LogUndefinedKeys(move), Is.EqualTo(Texts(sourceEntry["undefined"])), "MOVES." + entry.Key + ": the keys holding undefined");
                var inner = new (string Key, object Held)[] { ("mass", move.Mass), ("from", move.From), ("to", move.To), ("fits", move.Fits), ("couched", move.Couched) };
                foreach ((string key, object held) in inner) // js-for-of
                {
                    Assert.That(held != null, Is.EqualTo(entry.Value.Has(key)), "MOVES." + entry.Key + "." + key + " present as in the data");
                    if (held == null) continue;
                    DataNode sourceObject = sourceEntry["objects"][key];
                    Assert.That(LogKeys(held), Is.EqualTo(Texts(sourceObject["keys"])), "MOVES." + entry.Key + "." + key);
                    Assert.That(LogUndefinedKeys(held), Is.EqualTo(Texts(sourceObject["undefined"])), "MOVES." + entry.Key + "." + key + ": the keys holding undefined");
                    checkedObjects++;
                }
            }
            Assert.That(checkedObjects, Is.GreaterThan(0));

            MoveSpec lunge = moves.All["lunge"];
            string[] own = LogKeys(lunge);
            MoveSpec copy = lunge.Copy();
            Assert.That(LogKeys(copy), Is.EqualTo(own), "a copy holds the original's keys in their order");
            copy.MirrorOf = "lunge";
            copy.JsSet("mirrorOf");
            Assert.That(LogKeys(copy)[own.Length], Is.EqualTo("mirrorOf"), "a key new to the copy: last");
            Assert.That(LogKeys(lunge), Is.EqualTo(own), "the table's own log untouched");
            Assert.That(LogKeys(lunge.From.Copy()), Is.EqualTo(LogKeys(lunge.From)));

            DataNode literal = Data.Parse(@"{""version"":1,""tables"":{""change"":{""holds"":true,""windup"":0.08}}}", "change")["tables"]["change"];
            MoveSpec changed = lunge.Copy();
            changed.Override(MoveSpec.Read(literal));
            string[] keys = LogKeys(changed);
            Assert.That(keys.Length, Is.EqualTo(own.Length + 1), "windup keeps its place; holds is new");
            Assert.That(keys[own.Length], Is.EqualTo("holds"));
            Assert.That(changed.Windup, Is.EqualTo(0.08));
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
