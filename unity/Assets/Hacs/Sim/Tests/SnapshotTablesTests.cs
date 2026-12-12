using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;
using PlacesPack = Hacs.Content.PlacesPack;
using Solid = Hacs.Sim.Physics.Solid;
using TerrainData = Hacs.Sim.Physics.TerrainData;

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

        // ---- B7: a table object that holds a JS Map (places/pyongyang.js:906 pyongyangTownTerrain, its `grid`: a Map of cells to their solids) ----
        // The record of Battle Mode's Pyongyang (Tests/Probes~/b7-pyongyang, the level's createWorld call) lists the floor at FloorPath, its
        // solids, their heights and its normal; probe/identity.mjs walks no Map (isPlain), so it lists neither the grid nor a cell's list. Each
        // case loads Tables of its own: the floor is one object per Tables, and a load binds it.

        private const string FloorPath = "scenarios.js:SCENARIOS.pyongyang.arena.terrain";

        private static SnapshotDoc PyongyangCall() =>
            SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, "b7-pyongyang", "corpus-scenario-pyongyang", "world0", "argsrec-0.json")));

        private static Tables Placed() => PlacesPack.LoadTables(name => SimFiles.Read("Data", name));

        private static SnapshotRow TableList(SnapshotDoc doc)
        {
            SnapshotRow root = doc.Rows[doc.Root];
            return doc.Rows[root.Values[root.Keys.IndexOf("tables")].Row];
        }

        /// <summary>The row the record lists at <paramref name="path"/>, or -1.</summary>
        private static int ListedRow(SnapshotDoc doc, string path)
        {
            SnapshotRow list = TableList(doc);
            for (int i = 0; i < list.Values.Count; i += 2) if (list.Values[i + 1].Text == path) return list.Values[i].Row;
            return -1;
        }

        /// <summary>The record with <paramref name="path"/> taken out of its list.</summary>
        private static void Unlist(SnapshotDoc doc, string path)
        {
            SnapshotRow list = TableList(doc);
            for (int i = 0; i < list.Values.Count; i += 2)
            {
                if (list.Values[i + 1].Text != path) continue;
                list.Values.RemoveRange(i, 2);
                return;
            }
            Assert.Fail("the record lists nothing at " + path);
        }

        /// <summary>The floor's `grid`: a Map row (key, value, key, value ...), each value a cell's list of solids.</summary>
        private static SnapshotRow GridRow(SnapshotDoc doc)
        {
            SnapshotRow floor = doc.Rows[ListedRow(doc, FloorPath)];
            return doc.Rows[floor.Values[floor.Keys.IndexOf("grid")].Row];
        }

        /// <summary>The floor's row with `grid` moved first (TerrainData is a class of fields: its row binds in any key order): the codec then
        /// meets the cells' solids inside the Map before it meets them in `solids`.</summary>
        private static void GridFirst(SnapshotDoc doc)
        {
            SnapshotRow floor = doc.Rows[ListedRow(doc, FloorPath)];
            int at = floor.Keys.IndexOf("grid");
            SnapshotValue grid = floor.Values[at];
            floor.Keys.RemoveAt(at);
            floor.Values.RemoveAt(at);
            floor.Keys.Insert(0, "grid");
            floor.Values.Insert(0, grid);
        }

        /// <summary>Whether a cell of the grid holds row <paramref name="row"/>.</summary>
        private static bool InACell(SnapshotDoc doc, int row)
        {
            SnapshotRow grid = GridRow(doc);
            for (int i = 1; i < grid.Values.Count; i += 2)
                foreach (SnapshotValue solid in doc.Rows[grid.Values[i].Row].Values) if (solid.Kind == SnapshotValueKind.Ref && solid.Row == row) return true; // js-for-of
            return false;
        }

        private static List<string> FloorUnfit(SnapshotCodec codec) => codec.UnfitTableRows.FindAll(row => row.Contains("SCENARIOS.pyongyang"));

        [Test]
        public void ATableObjectHoldingAMapBindsItEntryForEntryInEitherKeyOrder()
        {
            Tables t = Placed();
            var codec = new SnapshotCodec(t);
            World world = codec.LoadProbe(PyongyangCall());
            TerrainData floor = PlacesPack.FloorOf(t, "pyongyang");
            Assert.That(world.Arena.Terrain, Is.SameAs(floor), "world.arena.terrain is the Tables' floor");
            Assert.That(world.Arena.Terrain.Grid, Is.SameAs(floor.Grid), "its grid the floor's own");
            Assert.That(FloorUnfit(codec), Is.Empty);
            foreach (KeyValuePair<object, string> listed in codec.ListedObjects) Assert.That(listed.Key, Is.Not.SameAs(floor.Grid), "the grid has no table path: the JS lists no Map"); // js-for-of
            // The grid before the solids: the cells' solids are met first inside the Map, then on their listed paths; it binds the same.
            Tables again = Placed();
            SnapshotDoc doc = PyongyangCall();
            GridFirst(doc);
            var second = new SnapshotCodec(again);
            Assert.That(second.LoadProbe(doc).Arena.Terrain, Is.SameAs(PlacesPack.FloorOf(again, "pyongyang")));
            Assert.That(FloorUnfit(second), Is.Empty);
        }

        [Test]
        public void AMapThatIsNotTheTablesFailsTheBindKeyForKeyAndEntryForEntry()
        {
            string differs = "is listed as the table object " + FloorPath + " but differs from it";
            // A cell's key moved.
            SnapshotDoc moved = PyongyangCall();
            SnapshotRow grid = GridRow(moved);
            grid.Values[0] = SnapshotValue.Of(grid.Values[0].Number + 1);
            Assert.That(Assert.Throws<FormatException>(() => new SnapshotCodec(Placed()).LoadProbe(moved)).Message, Does.Contain(differs), "a key moved");
            // An entry fewer, and an entry more (its key past the last, its value the last cell's list): the count is checked both ways.
            SnapshotDoc fewer = PyongyangCall();
            SnapshotRow cut = GridRow(fewer);
            cut.Values.RemoveRange(cut.Values.Count - 2, 2);
            Assert.That(Assert.Throws<FormatException>(() => new SnapshotCodec(Placed()).LoadProbe(fewer)).Message, Does.Contain(differs), "an entry fewer");
            SnapshotDoc more = PyongyangCall();
            SnapshotRow added = GridRow(more);
            double last = double.NegativeInfinity;
            for (int i = 0; i < added.Values.Count; i += 2) last = Math.Max(last, added.Values[i].Number);
            SnapshotValue lastCell = added.Values[added.Values.Count - 1];
            added.Values.Add(SnapshotValue.Of(last + 1));
            added.Values.Add(lastCell);
            Assert.That(Assert.Throws<FormatException>(() => new SnapshotCodec(Placed()).LoadProbe(more)).Message, Does.Contain(differs), "an entry more");
        }

        /// <summary>
        /// Which rows below a table object a record must list is where probe/identity.mjs's walk goes, not where the codec first meets a row: a
        /// solid in a cell of the grid, and the heights below it, are reached by a plain path too (`solids[i]`), so the JS lists them, and a record
        /// that does not is refused, the grid read first or not.
        /// </summary>
        [Test]
        public void ARowAMapMeetsFirstMustBeListedWhereAPlainPathReachesIt()
        {
            SnapshotDoc probe = PyongyangCall();
            int at = -1;
            for (int i = 0; i < 931 && at < 0; i++)
                if (ListedRow(probe, FloorPath + ".solids[" + i + "].heights") >= 0 && InACell(probe, ListedRow(probe, FloorPath + ".solids[" + i + "]"))) at = i;
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "a solid with heights lies in a cell of the grid");
            string solid = FloorPath + ".solids[" + at + "]", heights = solid + ".heights";
            foreach (string path in new[] { heights, solid }) // js-for-of
            {
                SnapshotDoc doc = PyongyangCall();
                GridFirst(doc);
                int row = ListedRow(doc, path);
                Unlist(doc, path);
                FormatException e = Assert.Throws<FormatException>(() => new SnapshotCodec(Placed()).LoadProbe(doc), path + " unlisted");
                Assert.That(e.Message, Does.Contain("row " + row + ", below the table object " + FloorPath + ", is not listed"));
            }
        }

        /// <summary>HACS's Tables (the places' in them) with one module more, whose SHARED is a list of solids the test makes one of the floor's grid cells.</summary>
        private sealed class SharedCellPack : ITablesPack
        {
            public sealed class Holder
            {
                public readonly List<Solid> Shared = new List<Solid>();
            }

            public readonly Holder Module = new Holder();

            public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
            {
                new Hacs.Content.HacsPack().RegisterIdentityModules(register, readData);
                register("b7-shared.js", Module);
            }
        }

        /// <summary>
        /// A row only a Map reaches is the JS's own object, never one its tables hold elsewhere: where the C# pairs it with an object the Tables
        /// hold at a path (a cell's list that is also `b7-shared.js:SHARED`), the C# would share what the JS does not, so the floor loads unfit
        /// (a new object, reported), as any table object whose sharing differs.
        /// </summary>
        [Test]
        public void AMapsOwnRowPairedWithAnObjectTheTablesHoldElsewhereLoadsUnfit()
        {
            var pack = new SharedCellPack();
            Tables t = Tables.Load(name => SimFiles.Read("Data", name), pack);
            TerrainData floor = PlacesPack.FloorOf(t, "pyongyang");
            double first = double.NaN;
            foreach (KeyValuePair<double, List<Solid>> cell in floor.Grid) // js-for-of
            {
                first = cell.Key;
                break;
            }
            pack.Module.Shared.AddRange(floor.Grid[first]);
            floor.Grid[first] = pack.Module.Shared;
            Assert.That(new SnapshotCodec(t).TableObjectAt("b7-shared.js:SHARED"), Is.SameAs(pack.Module.Shared), "the Tables hold the cell's list at a path of its own");
            var codec = new SnapshotCodec(t);
            World world = codec.LoadProbe(PyongyangCall());
            Assert.That(world.Arena.Terrain, Is.Not.SameAs(floor), "not bound: the C#'s floor shares a cell's list the JS's does not");
            Assert.That(FloorUnfit(codec).Exists(row => row.Contains(FloorPath + ": the Tables' TerrainData lacks the source's sharing")), Is.True, "reported: " + string.Join(" | ", FloorUnfit(codec)));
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
        /// E2: a class the source writes in more than one key order: a new object takes an order the source wrote for the keys it holds.
        /// handling.js:87, a bow: `{ canHold, holdLoad, speed, draw, drawEnergy, drawTime }`; :96, any other weapon: `{ canHold, holdLoad,
        /// speed, draw: 1, drawTime: 1 }`, with a crossbow's `canSpan, reloadSeconds` after. Since E4a's census the one [JsKeys] order of
        /// Handling (drawEnergy before drawTime, the span last) gives all three, its absent keys left out; [JsKeyOrders] is not needed.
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
        /// E4a (E3 review's repro): gearTraits' cover.arms is the arm slot piece's table (outfits.js:4472), its sides ARMOR_KINDS' own lists of
        /// pieces or a lone piece in a new array (outfits.js:3974 tableSide). Saved, each table node is written as the JSON it is and listed at
        /// its path (`armourkinds.js:ARMOR_KINDS...`), a made array not; one JS object at two paths of the table (MAIL, in a mailed kit's upper
        /// arm and forearm) is one row, listed at the path the JS record lists it at (TableAliases). Loaded with the Tables, each listed row is
        /// the Tables' node itself; without, a node made from the row; either way it saves back byte for byte, and coverage reads a loaded
        /// table as the one made in code.
        /// </summary>
        [Test]
        public void ACoverArmsTableRoundTripsByTheTablesIdentity()
        {
            // The footman's sides are lone steel pieces, each in a new array; the templar's lone mailed pieces, MAIL in the upper arm's and the
            // forearm's (one JS object); Saladin's kazaghand's a list of pieces, the table's own array.
            string[] kits = { "footman", "templar", "saladin" };
            for (int k = 0; k < kits.Length; k++)
            {
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(Duel("000-before-begin.json"));
                ArmTable table = Outfits.ArmPieceOf(T, world.Memo, kits[k], 0).Table;
                Assert.That(table.UpperArm?.L, Is.Not.Null, kits[k] + "'s design 0 has upper-arm pieces");
                world.Fighters[0].Body.Gear.Cover.Arms = table;
                SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
                string text = saved.ToJson();
                SnapshotRow root = saved.Rows[saved.Root];
                List<SnapshotValue> listed = saved.Rows[root.Values[root.Keys.IndexOf("tables")].Row].Values;
                var armour = new List<string>();
                for (int i = 1; i < listed.Count; i += 2) if (listed[i].Text.StartsWith("armourkinds.js:", StringComparison.Ordinal)) armour.Add(listed[i].Text);
                Assert.That(armour, Is.Not.Empty, kits[k] + ": the pieces are listed as ARMOR_KINDS' own");
                Assert.That(new HashSet<string>(armour).Count, Is.EqualTo(armour.Count), kits[k] + ": one row per JS object");

                var withTables = new SnapshotCodec(T);
                World bound = withTables.LoadProbe(SnapshotDoc.Parse(text));
                ArmTable back = bound.Fighters[0].Body.Gear.Cover.Arms;
                Assert.That(back, Is.Not.SameAs(table), "the table is made (armPieceOf's own object, a memo's)");
                Assert.That(back.UpperArm.L.Path == null, Is.EqualTo(table.UpperArm.L.Path == null), kits[k] + ": a node of the Tables where the made table holds one, else a made one");
                Assert.That(back.UpperArm.L.Path == null, Is.EqualTo(kits[k] != "saladin"));
                if (kits[k] == "saladin") Assert.That(back.UpperArm.L, Is.SameAs(table.UpperArm.L), "ARMOR_KINDS.kazaghand's own list itself");
                // (The C# tree holds a MAIL node in each piece: one row, as the source's one object; read by content only.)
                if (kits[k] == "templar") Assert.That(armour, Does.Contain("armourkinds.js:MAIL"), "MAIL listed once, at the JS record's path");
                Assert.That(withTables.SaveProbe(bound, Lifetime.Step).ToJson(), Is.EqualTo(text), kits[k] + ": saved again with the Tables");
                var without = new SnapshotCodec();
                World fresh = without.LoadProbe(SnapshotDoc.Parse(text));
                Assert.That(without.SaveProbe(fresh, Lifetime.Step).ToJson(), Is.EqualTo(text), kits[k] + ": saved again without");
                for (int side = 0; side < 2; side++)
                {
                    var options = new Armour.CoverOptions { Side = side == 0 ? "l" : "r", Arms = back.Sleeves };
                    var made = new Armour.CoverOptions { Side = options.Side, Arms = table.Sleeves };
                    Assert.That(Pieces(Armour.Coverage.CoverageOf(T, "mail", options)), Is.EqualTo(Pieces(Armour.Coverage.CoverageOf(T, "mail", made))), kits[k] + ": a loaded table covers as the made one");
                }
            }
        }

        /// <summary>A cover's arm pieces as text: `slot from-to material` each.</summary>
        private static List<string> Pieces(Armour.ArmourCover cover)
        {
            var all = new List<string>();
            foreach (Armour.CoverPiece piece in cover.UpperArm) all.Add("upperArm " + piece.From + "-" + piece.To + " " + piece.Material); // js-for-of
            foreach (Armour.CoverPiece piece in cover.Forearm) all.Add("forearm " + piece.From + "-" + piece.To + " " + piece.Material); // js-for-of
            return all;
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

        /// <summary>
        /// E4b (4): the modules whose table objects a probe record lists (unity/Tools~/probe/identity.mjs TABLE_MODULES, walked in that
        /// order) are the modules the codec resolves those paths in (Engine/SnapshotTables.cs TableObjects: the engine's own, EngineModules,
        /// then the ones a pack registers at Load, Tables.PackModules), in the same order: a module listed in one and not the other makes a
        /// record's rows fail to bind, or bind at another path than the JS walk gave them. E4b (2): HACS's pack (Content/HacsPack.cs) registers
        /// its modules after the engine's, so TABLE_MODULES lists the engine's first.
        /// </summary>
        [Test]
        public void TheProbesTableModulesAreTheCodecs()
        {
            string identity = File.ReadAllText(Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "probe", "identity.mjs")));
            List<string> Listed(string name)
            {
                Match list = Regex.Match(identity, @"export const " + name + @" = \[([^\]]*)\];");
                Assert.That(list.Success, Is.True, "identity.mjs exports " + name);
                var names = new List<string>();
                // (A4: a module's name has dashes too, levelmode/stages/dunnottar-sewer, story/battles/01-suppression.)
                foreach (Match m in Regex.Matches(list.Groups[1].Value, @"'([\w/.-]+)'")) names.Add(m.Groups[1].Value);
                return names;
            }
            List<string> probe = Listed("TABLE_MODULES");
            string tables = File.ReadAllText(Path.Combine(SimFiles.Root, "Core", "Engine", "SnapshotTables.cs"));
            Match body = Regex.Match(tables, @"private object\[\] EngineModules\(\) => new object\[\]\s*\{(.*?)\};", RegexOptions.Singleline);
            Assert.That(body.Success, Is.True, "SnapshotTables.cs declares TableObjects.EngineModules()");
            var engine = new List<string>();
            foreach (Match m in Regex.Matches(body.Groups[1].Value, @"""([\w/.-]+)\.js""")) engine.Add(m.Groups[1].Value);
            Assert.That(engine.Count, Is.GreaterThan(0));
            Assert.That(probe.GetRange(0, Math.Min(engine.Count, probe.Count)), Is.EqualTo(engine), "TABLE_MODULES lists the engine's own modules first, in EngineModules()' order");
            var codec = new List<string>();
            foreach (string file in new SnapshotCodec(Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name))).TableModuleFiles()) codec.Add(file.Substring(0, file.Length - 3));
            Assert.That(codec, Is.EqualTo(probe), "identity.mjs TABLE_MODULES and the codec's modules with HACS's pack: the same modules, in the same order");
            Assert.That(new SnapshotCodec(T).TableModuleFiles(), Is.EqualTo(engine.ConvertAll(file => file + ".js")), "without a pack, the engine's own");
            foreach (string node in Listed("NODE_MODULES")) Assert.That(probe, Does.Contain(node), "a NODE_MODULES module is one of TABLE_MODULES");
        }

        /// <summary>E4b (2): a pack registers modules after the engine's own; never one of the engine's, never one twice; With keeps them.</summary>
        [Test]
        public void APacksModulesComeAfterTheEnginesOwn()
        {
            Func<string, string> read = name => SimFiles.Read("Data", name);
            Tables packed = Hacs.Content.HacsPack.LoadTables(read);
            List<string> files = new SnapshotCodec(packed).TableModuleFiles();
            List<string> engine = new SnapshotCodec(T).TableModuleFiles();
            Assert.That(files.GetRange(0, engine.Count), Is.EqualTo(engine), "the engine's own first");
            Assert.That(files.IndexOf("scenarios.js"), Is.GreaterThanOrEqualTo(engine.Count), "then the pack's (scenarios.js among them)");
            Assert.That(new SnapshotCodec(packed.With(packed.Config.Clone())).TableModuleFiles(), Is.EqualTo(files), "With keeps the pack's modules");
            Assert.That(new SnapshotCodec(packed).TableObjectAt("scenarios.js:SCENARIOS"), Is.Not.Null, "a pack's module resolves its paths");
            Assert.That(new SnapshotCodec(T).TableObjectAt("scenarios.js:SCENARIOS"), Is.Null, "without the pack, no module of it");
            Assert.Throws<ArgumentException>(() => Tables.Load(read, new TestPack("horses.js")), "an engine module");
            Assert.Throws<ArgumentException>(() => Tables.Load(read, new TestPack("a.js", "a.js")), "twice");
            Assert.Throws<ArgumentException>(() => Tables.Load(read, new TestPack("a")), "not a source file");
        }

        /// <summary>
        /// A4: the identity modules registered with no C# table yet (a NoTableYet holder: their listed rows load unfit, reported). The day one
        /// gains a table its holder changes and this list must shrink; a module may join it only with the census (identity.mjs TABLE_MODULES).
        /// </summary>
        [Test]
        public void TheModulesWithNoTableYetAreTheseAndNoMore()
        {
            var codec = new SnapshotCodec(Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name)));
            Assert.That(codec.TableModulesWithNoTableYet(), Is.EqualTo(new[]
            {
                // (B3-T: the level modules' tables, Content/Levels; B7: places/pyongyang.js, Content/Places.)
                "story/battles/01-suppression.js", "story/battles/02-wokou.js", "story/battles/04-byeokjegwan.js", "story/battles/06-liaodong.js",
                "story/battles/08-hunriver.js",
            }));
            Assert.That(new SnapshotCodec(T).TableModulesWithNoTableYet(), Is.Empty, "the engine's own (A5a-null: finisher.js is Tables.Finisher)");
            Assert.That(codec.TableObjectAt("story/battles/01-suppression.js:SUPPRESSION"), Is.Null, "a module with no table resolves no path");
            var tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            Assert.That(new SnapshotCodec(tables).TableObjectAt("finisher.js:FINISHER.profile"), Is.SameAs(tables.Finisher.Finisher.Profile), "A5a-null: FINISHER.profile is the Tables' own object, a PunchFinisher");
        }

        /// <summary>
        /// B3-T (needs/b7.md 1): HACS's pack registers the places (HacsPack through PlacesPack.PlacedModules), so PlacesPack.LoadTables is
        /// HacsPack.LoadTables: the same modules, the same ones with no table yet, and the places' objects in both, of one class, one per Tables.
        /// A PlacesPack that wrapped HacsPack again would give scenarios.js its floor twice (WithFloors: "read already") and fail here; a HacsPack
        /// without the places would hold no PYONGYANG_PLACE and no floor.
        /// </summary>
        [Test]
        public void ThePlacesTablesAreHacsPacksTables()
        {
            Func<string, string> read = name => SimFiles.Read("Data", name);
            var hacs = new SnapshotCodec(Hacs.Content.HacsPack.LoadTables(read));
            var placed = new SnapshotCodec(PlacesPack.LoadTables(read));
            Assert.That(placed.TableModuleFiles(), Is.EqualTo(hacs.TableModuleFiles()), "the same modules, in the same order");
            Assert.That(placed.TableModulesWithNoTableYet(), Is.EqualTo(hacs.TableModulesWithNoTableYet()), "the same modules with no table yet");
            foreach (string path in new[] { "places/pyongyang.js:PYONGYANG_PLACE", "places/pyongyang.js:PYONGYANG_WEATHER", "scenarios.js:SCENARIOS.pyongyang.arena", FloorPath }) // js-for-of
            {
                object own = hacs.TableObjectAt(path), other = placed.TableObjectAt(path);
                Assert.That(own, Is.Not.Null, "HACS's Tables hold " + path);
                Assert.That(other, Is.Not.Null, "the places' Tables hold " + path);
                Assert.That(other, Is.Not.SameAs(own), path + ": one per Tables");
                Assert.That(other.GetType(), Is.EqualTo(own.GetType()), path);
            }
            Assert.That(hacs.TableObjectAt(FloorPath) is TerrainData, Is.True, "the pyongyang arena's floor is the place's (PyongyangTown.TownTerrain), not a data node");
        }

        /// <summary>
        /// A4: each module bound by reference resolves its paths to the Tables' own objects, the ones the porting code reads (never a copy the
        /// codec made): a row listed there loads as the object a ported `===` compares with.
        /// </summary>
        [Test]
        public void EachBoundModuleResolvesToTheTablesOwnObjects()
        {
            Tables packed = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            var codec = new SnapshotCodec(packed);
            Assert.That(codec.TableObjectAt("moves.js:MOVES.jab"), Is.SameAs(packed.Moves.All["jab"]));
            Assert.That(codec.TableObjectAt("moves.js:MOVES.jab.zones"), Is.SameAs(packed.Moves.All["jab"].Zones));
            Assert.That(codec.TableObjectAt("moves.js:STYLES.boxing.stance"), Is.SameAs(packed.Moves.Styles["boxing"].Stance));
            Assert.That(codec.TableObjectAt("physics/config.js:WORLD.heat.climates.temperate"), Is.SameAs(packed.Config.World.Obj("heat").Obj("climates").Held("temperate")));
            Assert.That(codec.TableObjectAt("physics/config.js:WORLD.walk.stance"), Is.SameAs(packed.Config.World.Obj("walk").Held("stance")));
            Assert.That(codec.TableObjectAt("physics/artillery.js:ARTILLERY.pieces.folangji"), Is.SameAs(packed.Artillery.Pieces["folangji"]));
            Assert.That(codec.TableObjectAt("physics/artillery.js:ARTILLERY.pieces.folangji.canister"), Is.SameAs(packed.Artillery.Pieces["folangji"].Canister));
            Assert.That(codec.TableObjectAt("horses.js:HORSES.arabian"), Is.SameAs(packed.Horses.Horses["arabian"]));
            Assert.That(codec.TableObjectAt("physics/mounted.js:HORSE_SHAPE"), Is.SameAs(packed.HorseShape));
            Assert.That(codec.TableObjectAt("props/arenasize.js:SUBWAY_ARENA"), Is.InstanceOf<Hacs.Content.PlaceArena>());
            Assert.That(codec.TableObjectAt("moves.js:MOVES.noSuchMove"), Is.Null);
        }

        private sealed class TestPack : ITablesPack
        {
            private readonly string[] _files;

            public TestPack(params string[] files) { _files = files; }

            public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
            {
                foreach (string file in _files) register(file, new object()); // js-for-of
            }
        }
    }
}
