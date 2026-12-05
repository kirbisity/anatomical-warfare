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
