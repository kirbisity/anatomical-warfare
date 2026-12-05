using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice E1: the snapshot codec and the tables. A row that is a table object loads as it (the identity the source compares); one that is
    /// not loads as a new object of the table's type; a table dictionary loads as a TableMap; a mixed field's objects load as the types the
    /// tables hold; and objects made in code (JsSpread, JsWith, JsLiteral) carry the source's key order.
    /// </summary>
    public class SnapshotTablesTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

        private static SnapshotDoc Duel(string file) => SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, "duel", "step2", file)));

        [Test]
        public void AWeaponSpecRowLoadsAsTheTableObject()
        {
            var codec = new SnapshotCodec(T);
            World world = codec.Load(Duel("world.json"));
            Weapon weapon = world.Fighters[0].Weapon;
            Assert.That(weapon.Spec, Is.SameAs(T.Weapons.Weapons[weapon.Kind]), "weapon.spec === WEAPONS[kind] (weapons.js createWeapon)");
            Assert.That(codec.Save(world).ToJson(), Is.EqualTo(Duel("world.json").ToJson()), "and saves back as the record");
            // Without tables nothing can be the table object: a new one, equal key for key.
            Weapon fresh = new SnapshotCodec().Load(Duel("world.json")).Fighters[0].Weapon;
            Assert.That(fresh.Spec, Is.Not.SameAs(T.Weapons.Weapons[weapon.Kind]));
            Assert.That(fresh.Spec.Keys, Is.EqualTo(weapon.Spec.Keys));
        }

        [Test]
        public void ADerivedSpecRowLoadsAsANewObjectOfTheTableType()
        {
            var codec = new SnapshotCodec(T);
            World world = codec.Load(Duel("world.json"));
            WeaponSpec table = world.Fighters[0].Weapon.Spec;
            world.Fighters[0].Weapon.Spec = WeaponSpec.JsWith(table, ("mass", table.Mass + 1));
            World back = new SnapshotCodec(T).Load(codec.Save(world));
            WeaponSpec derived = back.Fighters[0].Weapon.Spec;
            Assert.That(derived, Is.Not.SameAs(table));
            Assert.That(derived.Keys, Is.EqualTo(table.Keys), "{ ...spec, mass } keeps spec's keys in their places");
            Assert.That(derived.Mass, Is.EqualTo(table.Mass + 1));
            Assert.That(derived.Length, Is.EqualTo(table.Length));
        }

        [Test]
        public void ATableMapRowLoadsAsATableMap()
        {
            // No tables: each protection is made from its row, its regions a TableMap in the row's key order.
            World world = new SnapshotCodec().LoadProbe(Duel("000-before-begin.json"));
            int found = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                OutfitProtection protection = world.Fighters[i].Body.Gear?.Protection;
                if (protection?.Regions == null) continue;
                found++;
                Assert.That(protection.Regions.Count, Is.EqualTo(protection.Regions.Keys.Count));
                Assert.That(protection.Regions.Count, Is.GreaterThan(0));
                // With the tables: gear.protection is made (outfits.js:4455 layeredProtection over `{ ...NO_PROTECTION, ...spec.protection }`),
                // so a new object; gear.handCover is HAND_COVERS[kind] itself (outfits.js:4464), so the table's.
                World bound = new SnapshotCodec(T).LoadProbe(Duel("000-before-begin.json"));
                GearTraits gear = bound.Fighters[i].Body.Gear;
                Assert.That(gear.Protection.Regions.Keys, Is.EqualTo(protection.Regions.Keys));
                if (gear.HandCover != null) Assert.That(Held(T.Outfits.HandCovers, gear.HandCover), Is.True, "gear.handCover is a HAND_COVERS entry");
                Assert.That(Held(T.Outfits.FootCovers, gear.FootCover), Is.True, "gear.footCover is a FOOT_COVERS entry");
            }
            Assert.That(found, Is.GreaterThan(0), "the fixture holds a protection with regions");
        }

        /// <summary>
        /// E2: the record says which rows are table objects (`tables`, stepdump.mjs / probe/identity.mjs), and the codec binds exactly those.
        /// In the duel the knight's gear.protection.bullet is made (outfits.js:4455 layeredProtection over a spread), yet equal key for key
        /// to a table's bullet: the record does not list it, so it loads as a new object (the deep-equality fallback, with the list taken
        /// out, binds it to that table object: E1's known limit). The samurai's bullet is OUTFITS.samuraiTosei.protection.bullet itself:
        /// listed, it loads as that object. Saved, loaded and saved again: the same text, the record's.
        /// </summary>
        [Test]
        public void TheRecordedTableRowsBindAndADerivedTwinLoadsNew()
        {
            SnapshotDoc doc = Duel("000-before-begin.json");
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(doc);
            OutfitProtectionBullet derived = world.Fighters[0].Body.Gear.Protection.Bullet;
            OutfitProtectionBullet real = world.Fighters[1].Body.Gear.Protection.Bullet;
            Assert.That(real, Is.SameAs(T.Outfits.Outfits["samuraiTosei"].Protection.Bullet), "listed: OUTFITS.samuraiTosei.protection.bullet itself");
            Assert.That(TableBullet(derived), Is.Null, "not listed: a new object, though a table holds one equal to it");
            Assert.That(world.Fighters[0].Weapon.Spec, Is.SameAs(T.Weapons.Weapons[world.Fighters[0].Weapon.Kind]), "weapon.spec === WEAPONS[kind]");
            Assert.That(codec.UnfitTableRows, Is.Empty, "every listed row binds (E3: the knight's helmet, OUTFIT_SETS' own, is gen-outfitsets' HelmetSpec as the place declares)");

            // The same record without its list: the fallback guesses, and binds the knight's made bullet to a table's.
            int at = doc.Rows[doc.Root].Keys.IndexOf("tables");
            Assert.That(at, Is.EqualTo(3), "the list is the root's last key");
            SnapshotDoc bare = Duel("000-before-begin.json");
            bare.Rows[bare.Root].Keys.RemoveAt(at);
            bare.Rows[bare.Root].Values.RemoveAt(at);
            OutfitProtectionBullet guessed = new SnapshotCodec(T).LoadProbe(bare).Fighters[0].Body.Gear.Protection.Bullet;
            Assert.That(TableBullet(guessed), Is.Not.Null, "deep equality takes the made bullet for a table's");
            Assert.That(guessed.Keys, Is.EqualTo(derived.Keys));

            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            Assert.That(saved, Is.EqualTo(doc.ToJson()), "saved: the record, its list too");
            var again = new SnapshotCodec(T);
            World back = again.LoadProbe(SnapshotDoc.Parse(saved));
            Assert.That(back.Fighters[1].Body.Gear.Protection.Bullet, Is.SameAs(real));
            Assert.That(TableBullet(back.Fighters[0].Body.Gear.Protection.Bullet), Is.Null);
            Assert.That(again.SaveProbe(back, Lifetime.Step).ToJson(), Is.EqualTo(saved), "save, load, save: the same text");
        }

        /// <summary>
        /// E2: a class the source writes in more than one key order ([JsKeyOrders] without a key): a new object takes an order the source
        /// wrote for the keys it holds. handling.js:87, a bow: `{ canHold, holdLoad, speed, draw, drawEnergy, drawTime }`; :96, any other
        /// weapon: `{ canHold, holdLoad, speed, draw: 1, drawTime: 1 }` (the census met :96 first, so [JsKeys] puts drawTime before drawEnergy).
        /// </summary>
        [Test]
        public void ANewObjectOfAClassWithSeveralKeyOrdersWritesTheSourcesOrder()
        {
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(Duel("000-before-begin.json"));
            world.Fighters[0].Weapon.Handling = new Handling { CanHold = true, HoldLoad = 0.5, Speed = 0.8, Draw = 0.9, DrawEnergy = 0.7, DrawTime = 1.25 };
            world.Fighters[1].Weapon.Handling = new Handling { CanHold = true, HoldLoad = 0.5, Speed = 1, Draw = 1, DrawTime = 1 };
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            Assert.That(HandlingKeys(saved, 0), Is.EqualTo(new[] { "canHold", "holdLoad", "speed", "draw", "drawEnergy", "drawTime" }), "a bow's (handling.js:87)");
            Assert.That(HandlingKeys(saved, 1), Is.EqualTo(new[] { "canHold", "holdLoad", "speed", "draw", "drawTime" }), "any other weapon's (handling.js:96)");
        }

        private static List<string> HandlingKeys(SnapshotDoc doc, int man) => RowAt(doc, man, "world", "fighters", null, "weapon", "handling").Keys;

        /// <summary>The probe record's row at <paramref name="steps"/> from the root (null: the fighter <paramref name="man"/>).</summary>
        private static SnapshotRow RowAt(SnapshotDoc doc, int man, params string[] steps)
        {
            SnapshotRow row = doc.Rows[doc.Root];
            for (int s = 0; s < steps.Length; s++)
            {
                SnapshotValue next = steps[s] == null ? row.Values[man] : row.Values[row.Keys.IndexOf(steps[s])];
                row = doc.Rows[next.Row];
            }
            return row;
        }

        /// <summary>
        /// E3 review: gearTraits' cover.arms is the arm slot piece's table (outfits.js:4472), its pieces ARMOR_KINDS' data nodes (ArmSides.L/R),
        /// which no row holds: the writer put {} for each, and the record then failed to load with no place named. The codec refuses them,
        /// naming the place, both ways: saving a world that holds one (as a world and as a probe record), and loading a record that holds one
        /// as that writer wrote it. Writing the pieces is later work.
        /// </summary>
        [Test]
        public void ACoverArmsTableIsRefusedNamingThePlaceBothWays()
        {
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(Duel("000-before-begin.json"));
            ArmTable table = Outfits.ArmPieceOf(T, world.Memo, "footman", 0).Table;
            Assert.That(table.UpperArm?.L, Is.Not.Null.And.Not.Empty, "the footman's design 0 has upper-arm pieces");
            world.Fighters[0].Body.Gear.Cover.Arms = table;
            const string refused = "snapshot: world.fighters[0].body.gear.cover.arms.upperArm: ArmSides.L holds DataNode[], not snapshot-bindable";
            Assert.That(Assert.Throws<InvalidOperationException>(() => codec.SaveProbe(world, Lifetime.Step)).Message, Does.StartWith(refused));
            Assert.That(Assert.Throws<InvalidOperationException>(() => codec.Save(world)).Message, Does.StartWith(refused));
            // With no pieces at all the table still cannot be made back from its row, so it is not written either.
            world.Fighters[0].Body.Gear.Cover.Arms = new ArmTable(null, null, null);
            const string unmakeable = "snapshot: world.fighters[0].body.gear.cover.arms: ArmTable has no parameterless constructor: the codec cannot make one from a row (not snapshot-loadable)";
            Assert.That(Assert.Throws<InvalidOperationException>(() => codec.SaveProbe(world, Lifetime.Step)).Message, Is.EqualTo(unmakeable));

            // The record with cover.arms as the writer wrote it before: { upperArm: { l: [{}], r: null }, forearm: null }.
            SnapshotDoc doc = Duel("000-before-begin.json");
            int piece = Add(doc, new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() });
            var list = new SnapshotRow { Kind = SnapshotRowKind.Array };
            list.Values.Add(SnapshotValue.Ref(piece));
            int pieces = Add(doc, list);
            int sides = Add(doc, ObjectRow(("l", SnapshotValue.Ref(pieces)), ("r", SnapshotValue.Null)));
            int arms = Add(doc, ObjectRow(("upperArm", SnapshotValue.Ref(sides)), ("forearm", SnapshotValue.Null)));
            SnapshotRow cover = RowAt(doc, 0, "world", "fighters", null, "body", "gear", "cover");
            Assert.That(cover.Keys, Does.Not.Contain("arms"));
            cover.Keys.Add("arms");
            cover.Values.Add(SnapshotValue.Ref(arms));
            Assert.That(Assert.Throws<FormatException>(() => new SnapshotCodec(T).LoadProbe(doc)).Message, Is.EqualTo(unmakeable));
        }

        /// <summary>
        /// E3 review: a man's `outfit.design` may hold null, which the source reads as design 0 (outfits.js:3831 `inputs.outfit?.design ?? 0`):
        /// a record holding it loads (BodyOutfit.Design is a double?), outfitOf gives design 0 as for an outfit with none, and it saves back.
        /// </summary>
        [Test]
        public void AnOutfitsNullDesignLoadsAndReadsAsZero()
        {
            SnapshotDoc doc = Duel("000-before-begin.json");
            SnapshotRow outfit = RowAt(doc, 0, "world", "fighters", null, "body", "inputs", "outfit");
            int at = outfit.Keys.IndexOf("design");
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "the duel's first man's outfit has a design");
            outfit.Values[at] = SnapshotValue.Null;
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(doc);
            BodyOutfit loaded = world.Fighters[0].Body.Inputs.Outfit;
            Assert.That(loaded.Has("design") && !loaded.IsUndefined("design") && loaded.Design == null, Is.True, "design: null");
            Assert.That(Outfits.OutfitOf(T, world.Memo, new OutfitInputs { Outfit = loaded }).Design, Is.EqualTo(0.0));
            BodyOutfit none = BodyOutfit.JsLiteral(("kind", loaded.Kind));
            Assert.That(Outfits.OutfitOf(T, world.Memo, new OutfitInputs { Outfit = none }).Design, Is.EqualTo(0.0), "as an outfit with no design");
            Assert.That(codec.SaveProbe(world, Lifetime.Step).ToJson(), Is.EqualTo(doc.ToJson()), "saved: null again");
        }

        private static int Add(SnapshotDoc doc, SnapshotRow row)
        {
            doc.Rows.Add(row);
            return doc.Rows.Count - 1;
        }

        private static SnapshotRow ObjectRow(params (string Key, SnapshotValue Value)[] entries)
        {
            var row = new SnapshotRow { Kind = SnapshotRowKind.Object, Keys = new List<string>() };
            for (int i = 0; i < entries.Length; i++)
            {
                row.Keys.Add(entries[i].Key);
                row.Values.Add(entries[i].Value);
            }
            return row;
        }

        /// <summary>The OUTFITS entry whose protection.bullet is <paramref name="bullet"/> itself, or null.</summary>
        private static string TableBullet(OutfitProtectionBullet bullet)
        {
            for (int i = 0; i < T.Outfits.Outfits.Count; i++)
                if (ReferenceEquals(T.Outfits.Outfits.ValueAt(i).Protection?.Bullet, bullet)) return T.Outfits.Outfits.KeyAt(i);
            return null;
        }

        /// <summary>A table path names the object the tables hold there, and a walk of the tables gives each object a path that names it back.</summary>
        [Test]
        public void ATablePathResolvesBothWays()
        {
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(Duel("000-before-begin.json"));
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            // Every listed row of the record, its path resolved: the object the world holds there (with the paths the record gave).
            SnapshotRow root = saved.Rows[saved.Root];
            List<SnapshotValue> list = saved.Rows[root.Values[root.Keys.IndexOf("tables")].Row].Values;
            Assert.That(list.Count, Is.GreaterThan(100));
            Assert.That(list[1].Text, Does.StartWith("outfits.js:OUTFITS."));
            // C#-put table objects get a path from the C# walk: a weapon spec put in by C#, then saved, is listed at WEAPONS.<kind>.
            world.Fighters[0].Weapon.Spec = T.Weapons.Weapons["staff"];
            SnapshotDoc changed = codec.SaveProbe(world, Lifetime.Step);
            SnapshotRow changedRoot = changed.Rows[changed.Root];
            List<SnapshotValue> changedList = changed.Rows[changedRoot.Values[changedRoot.Keys.IndexOf("tables")].Row].Values;
            var paths = new List<string>();
            for (int i = 1; i < changedList.Count; i += 2) paths.Add(changedList[i].Text);
            Assert.That(paths, Does.Contain("weapons.js:WEAPONS.staff"));
            World back = new SnapshotCodec(T).LoadProbe(changed);
            Assert.That(back.Fighters[0].Weapon.Spec, Is.SameAs(T.Weapons.Weapons["staff"]));
        }

        private static bool Held<V>(TableMap<V> map, V value) where V : class
        {
            for (int i = 0; i < map.Count; i++) if (ReferenceEquals(map.ValueAt(i), value)) return true;
            return false;
        }

        [Test]
        public void AMixedFieldsObjectLoadsAsTheTypeTheTablesHold()
        {
            // gear.cover.also is spec.coverAlso (outfits.js:4470): a dictionary of arrays (OutfitSpec.CoverAlso, [JsAny] TableMap<JsValue[][]>).
            // The duel's kits have none, so one is put on and saved.
            JsValue also = JsValue.Undefined;
            for (int i = 0; i < T.Outfits.Outfits.Count && also.Kind != JsKind.Object; i++) also = T.Outfits.Outfits.ValueAt(i).CoverAlso;
            Assert.That(also.Kind, Is.EqualTo(JsKind.Object), "some kit has a coverAlso");
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(Duel("000-before-begin.json"));
            world.Fighters[0].Body.Gear.Cover.Also = also;
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Carried);
            JsValue fresh = new SnapshotCodec().LoadProbe(saved).Fighters[0].Body.Gear.Cover.Also;
            Assert.That(fresh.Object, Is.InstanceOf<TableMap<JsValue[][]>>());
            Assert.That(((TableMap<JsValue[][]>)fresh.Object).Keys, Is.EqualTo(((TableMap<JsValue[][]>)also.Object).Keys));
            Assert.That(new SnapshotCodec(T).LoadProbe(saved).Fighters[0].Body.Gear.Cover.Also.Object, Is.SameAs(also.Object), "with the tables, the kit's own");
        }

        [Test]
        public void NormaliseInputsSpreadKeepsTheSourcesKeyOrder()
        {
            // body.js:1092 `{ ...DEFAULT_INPUTS, ...rawInputs, look: { ...DEFAULT_INPUTS.look, ...rawInputs?.look } }`, rawInputs
            // `{ hero: true, style: 'x', rankUnit: 'u', exercise: 2 }`: Object.keys as node prints them (E1 report).
            BodyInputs raw = BodyInputs.JsLiteral(("hero", (bool?)true), ("style", "x"), ("rankUnit", "u"), ("exercise", (double?)2.0));
            Assert.That(raw.Keys, Is.EqualTo(new[] { "hero", "style", "rankUnit", "exercise" }));
            BodyInputs d = T.Body.DefaultInputs;
            BodyInputs inputs = BodyInputs.JsWith(BodyInputs.JsSpread(d, raw), ("look", BodyLook.JsWith(d.Look)));
            Assert.That(d.Keys, Is.EqualTo(new[] { "name", "sex", "heightCm", "frame", "age", "exercise", "calories", "style", "skill", "look" }));
            Assert.That(inputs.Keys, Is.EqualTo(new[] { "name", "sex", "heightCm", "frame", "age", "exercise", "calories", "style", "skill", "look", "hero", "rankUnit" }));
            Assert.That(inputs.Look, Is.Not.SameAs(d.Look));
            Assert.That(inputs.Look.Keys, Is.EqualTo(new[] { "skinTone", "hairStyle", "hairColor", "facialHair", "eyeColor" }));
            Assert.That(inputs.Exercise, Is.EqualTo(2.0));
            Assert.That(inputs.Style, Is.EqualTo("x"));
            Assert.That(inputs.Hero, Is.True);
            Assert.That(inputs.HeightCm, Is.EqualTo(d.HeightCm));
        }

        /// <summary>
        /// An event C# makes (no remembered row) writes its keys as the source's literal for its kind does, a key it writes holding
        /// undefined or null so ([JsKeyOrders], item 4): every event of the duel at step 300, copied field for field into a new SimEvent,
        /// saves as the record.
        /// </summary>
        [Test]
        public void ANewEventWritesItsKindsKeyOrder()
        {
            SnapshotDoc doc = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, "duel", "step300", "world.json")));
            var codec = new SnapshotCodec();
            World world = codec.Load(doc);
            Assert.That(world.Events.Count, Is.GreaterThan(5));
            System.Reflection.FieldInfo[] fields = typeof(SimEvent).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < world.Events.Count; i++)
            {
                var fresh = new SimEvent();
                for (int f = 0; f < fields.Length; f++) fields[f].SetValue(fresh, fields[f].GetValue(world.Events[i]));
                world.Events[i] = fresh;
            }
            Assert.That(codec.Save(world).ToJson(), Is.EqualTo(doc.ToJson()));
        }

        [Test]
        public void JsWithSetsUndefinedAndRefusesAKeyTheClassLacks()
        {
            WeaponSpec spec = T.Weapons.Weapons["longsword"];
            WeaponSpec gone = WeaponSpec.JsWith(spec, ("mass", JsValue.Undefined));
            Assert.That(gone.Keys, Is.EqualTo(spec.Keys));
            Assert.That(gone.Has("mass") && gone.IsUndefined("mass"), Is.True, "{ ...spec, mass: undefined }: the key is there, holding undefined");
            Assert.That(gone.Mass, Is.Null);
            Assert.That(spec.IsUndefined("mass"), Is.False, "the table's own object is untouched");
            Assert.Throws<ArgumentException>(() => WeaponSpec.JsWith(spec, ("noSuchKey", 1.0)));
        }
    }
}
