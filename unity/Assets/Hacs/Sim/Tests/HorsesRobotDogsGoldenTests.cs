using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// robotdogs.js and horses.js (C4d) against the JS (Tools~/golden/horses-robotdogs.mjs -> Tests/Golden/horses-robotdogs.json), EXACT (float64 bits;
    /// strings, booleans, key lists and lengths equal; identity by reference, the table's own object where JS hands one out): every table leaf in
    /// Object.keys order with its identity map (per module); breedOf over every breed and edge keys; bardingAt over every barding, part, height, withers
    /// and facing a caller passes; breedKeyOf, canRide, kitRides, mountOf, boltedOn and isMounted over every outfit design, every kit with each breed
    /// named, mounted flags, factions, the presets' inputs and edges; mountAll over rosters (the inputs written in place); sidesMounted over values of
    /// every kind; mountedTeams over setup files (copies, the file untouched). No tolerance: the only transcendentals, cos and sin in bardingAt, pick
    /// a branch and give an object.
    /// </summary>
    public class HorsesRobotDogsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("horses-robotdogs");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly MemoTables Memo = HorsesFixture.Memo;

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        // ---- tables: the walk of peoples-outfitsets.mjs over the loaded tables, per module --------------------------------------------------------

        private sealed class Walker
        {
            private readonly DataNode _expected;
            private int _at;
            private readonly List<object> _objects = new List<object>();
            private readonly List<string> _paths = new List<string>();
            public int Shared;
            public int Undefined;

            public Walker(DataNode expected) { _expected = expected; }

            public void Done() => Assert.That(_at, Is.EqualTo(_expected.Count), "entries walked");

            private DataNode Next(string kind, string path)
            {
                Assert.That(_at, Is.LessThan(_expected.Count), path + ": more than the JS walked");
                DataNode e = _expected[_at++];
                Assert.That(e[1].Text(), Is.EqualTo(path), "the walk's order at entry " + (_at - 1));
                Assert.That(e[0].Text(), Is.EqualTo(kind), path + ": its kind");
                return e;
            }

            private int Seen(object value)
            {
                for (int i = 0; i < _objects.Count; i++) if (ReferenceEquals(_objects[i], value)) return i;
                return -1;
            }

            public void Value(object value, bool undefined, string path)
            {
                if (undefined) { Undefined++; Next("u", path); return; }
                if (value is JsValue js)
                {
                    Assert.That(js.Kind, Is.Not.EqualTo(JsKind.Undefined), path + ": a JsValue of a present key holds undefined");
                    Value(TableRead.Unwrap(js), false, path);
                    return;
                }
                if (value == null) { Next("z", path); return; }
                if (value is double d) { Exact(d, Next("n", path)[2], path); return; }
                if (value is string s) { Assert.That(s, Is.EqualTo(Next("s", path)[2].Text()), path); return; }
                if (value is bool b) { Assert.That(b, Is.EqualTo(Next("b", path)[2].Bool()), path); return; }
                int seen = Seen(value);
                if (seen >= 0)
                {
                    Shared++;
                    Assert.That(_paths[seen], Is.EqualTo(Next("=", path)[2].Text()), path + ": the object it is");
                    return;
                }
                _objects.Add(value);
                _paths.Add(path);
                if (value is TableRecord record)
                {
                    DataNode keys = Next("o", path)[2];
                    Assert.That(record.Keys.Count, Is.EqualTo(keys.Count), path + ": its keys");
                    for (int i = 0; i < keys.Count; i++) Assert.That(record.Keys[i], Is.EqualTo(keys[i].Text()), path + ": key " + i);
                    for (int i = 0; i < keys.Count; i++)
                    {
                        string key = record.Keys[i];
                        Value(record.Get(key), record.IsUndefined(key), path + "." + key);
                    }
                    return;
                }
                if (value is IList list)
                {
                    Assert.That(list.Count, Is.EqualTo(Next("a", path)[2].Int()), path + ": its length");
                    for (int i = 0; i < list.Count; i++) Value(list[i], false, path + "[" + i + "]");
                    return;
                }
                Assert.Fail(path + ": a " + value.GetType().Name + " is not table data");
            }
        }

        /// <summary>The generator's field name of a module's table (gen-tables-lib.mjs `camel`): HORSE_LOAD is HorseLoad.</summary>
        private static string FieldOf(string table)
        {
            var name = new StringBuilder();
            string lower = table.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                if (lower[i] == '_' && i + 1 < lower.Length) name.Append(char.ToUpperInvariant(lower[++i]));
                else name.Append(name.Length == 0 ? char.ToUpperInvariant(lower[i]) : lower[i]);
            }
            return name.ToString();
        }

        private static (int Shared, int Undefined, int Tables) WalkModule(string module, object holder)
        {
            var walker = new Walker(Golden["walks"][module]);
            DataNode order = Golden["tables"];
            int tables = 0;
            for (int m = 0; m < order.Count; m++)
            {
                if (order[m]["module"].Text() != module) continue;
                DataNode names = order[m]["tables"];
                for (int i = 0; i < names.Count; i++)
                {
                    var field = holder.GetType().GetField(FieldOf(names[i].Text()));
                    Assert.That(field, Is.Not.Null, module + "." + names[i].Text() + ": no field " + FieldOf(names[i].Text()));
                    walker.Value(field.GetValue(holder), false, module + "." + names[i].Text());
                    tables++;
                }
            }
            walker.Done();
            return (walker.Shared, walker.Undefined, tables);
        }

        [Test]
        public void RobotDogsTablesEveryLeafKeyOrderAndIdentity()
        {
            var walked = WalkModule("robotdogs", T.RobotDogs);
            Assert.That(walked.Tables, Is.EqualTo(3), "ROBOT_DOGS, DOG_JUMP, ROBOT_SHELL");
            Assert.That(walked.Shared, Is.EqualTo(2), "DOG_GAITS is one array of the Vision 60 and the Spot (and the Go2)");
            Assert.That(walked.Undefined, Is.EqualTo(0));
            Assert.That(T.RobotDogs.RobotDogs["spot"].Gaits, Is.SameAs(T.RobotDogs.RobotDogs["go2"].Gaits));
            Assert.That(T.RobotDogs.RobotDogs["vision60"].Gaits, Is.SameAs(T.RobotDogs.RobotDogs["go2"].Gaits));
        }

        [Test]
        public void HorsesTablesEveryLeafKeyOrderAndIdentity()
        {
            var walked = WalkModule("horses", T.Horses);
            Assert.That(walked.Tables, Is.EqualTo(3), "HORSES, HORSE_LOAD, BARDING");
            Assert.That(walked.Shared, Is.EqualTo(16), "the bards' parts shared: PLATE_BARD, CRINET, NONE ...");
            Assert.That(walked.Undefined, Is.EqualTo(0));
            // The source's shared parts are one object each.
            BardingKit plate = T.Horses.Barding["plate"];
            Assert.That(T.Horses.Barding["mingFront"].Parts["head"], Is.SameAs(plate.Parts["head"]), "PLATE_BARD");
            Assert.That(T.Horses.Barding["bare"].Parts["head"], Is.SameAs(plate.Parts["legs"]), "NONE");
            Assert.That(T.Horses.Barding["mingFront"].Parts["body"], Is.SameAs(plate.Parts["legs"]), "NONE");
        }

        [Test]
        public void BardingRobotShellIsRobotShellInJsAndEqualHere()
        {
            // JS: BARDING.robotShell === ROBOT_SHELL, one object in two modules. The generators are per module, so here two objects of two classes,
            // equal in every value (the walks above compare each to the JS's). Nothing in src compares them.
            BardingKit shell = T.Horses.Barding["robotShell"];
            RobotShell dogs = T.RobotDogs.RobotShell;
            Assert.That((object)shell, Is.Not.SameAs(dogs), "the documented difference (PARITY)");
            Assert.That(shell.Label, Is.EqualTo(dogs.Label));
            Assert.That(shell.Mass, Is.EqualTo(dogs.Mass));
            Assert.That(shell.Parts.Count, Is.EqualTo(dogs.Parts.Count));
            for (int i = 0; i < dogs.Parts.Count; i++)
            {
                Assert.That(shell.Parts.KeyAt(i), Is.EqualTo(dogs.Parts.KeyAt(i)));
                Assert.That(shell.Parts.ValueAt(i).Blunt, Is.EqualTo(dogs.Parts.ValueAt(i).Blunt));
                Assert.That(shell.Parts.ValueAt(i).Cut, Is.EqualTo(dogs.Parts.ValueAt(i).Cut));
                Assert.That(shell.Parts.ValueAt(i).Pierce, Is.EqualTo(dogs.Parts.ValueAt(i).Pierce));
                Assert.That(shell.Parts.ValueAt(i).Deflects, Is.EqualTo(dogs.Parts.ValueAt(i).Deflects));
            }
        }

        [Test]
        public void TablesWithAnotherConfigCarryTheSameMountTables()
        {
            Tables other = T.With(T.Config.Clone());
            Assert.That(other.Horses, Is.SameAs(T.Horses));
            Assert.That(other.RobotDogs, Is.SameAs(T.RobotDogs));
        }

        // ---- breedOf ------------------------------------------------------------------------------------------------------------------------

        private static string Key(DataNode n) => OutfitsFixture.Str(n);

        [Test]
        public void BreedOfIsTheTablesOwnObject()
        {
            DataNode rows = Golden["breedOf"];
            Assert.That(rows.Count, Is.EqualTo(11 + 6));
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "breedOf(" + row["key"].Path + ")";
                IBreed actual = HorsesFns.BreedOf(T, Key(row["key"]));
                DataNode r = row["r"];
                if (OutfitsFixture.IsUndefined(r)) Assert.That(actual, Is.Null, where);
                else Assert.That(actual, Is.SameAs(HorsesFixture.Resolve(r["="].Text())), where);
            }
        }

        // ---- bardingAt ----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void BardingAtEveryBardingPartHeightWithersAndFacing()
        {
            DataNode rows = Golden["bardingAt"];
            DataNode heights = Golden["bardingPools"]["heights"];
            DataNode withers = Golden["bardingPools"]["withers"];
            DataNode facings = Golden["bardingPools"]["facings"];
            DataNode names = Golden["bardingNames"];
            var resolved = new object[names.Count];
            for (int i = 0; i < names.Count; i++) resolved[i] = HorsesFixture.Resolve(names[i].Text());
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                DataNode h = heights[row[2].Int()];
                DataNode w = withers[row[3].Int()];
                DataNode f = facings[row[4].Int()];
                double height = OutfitsFixture.IsUndefined(h) ? double.PositiveInfinity : SimFiles.Double(h);
                double wither = OutfitsFixture.IsUndefined(w) ? 1.5 : SimFiles.Double(w);
                BardingFacing facing = f.IsNull || OutfitsFixture.IsUndefined(f)
                    ? null
                    : new BardingFacing(new[] { SimFiles.Double(f["o"]["normal"][0]), SimFiles.Double(f["o"]["normal"][1]), SimFiles.Double(f["o"]["normal"][2]) }, SimFiles.Double(f["o"]["yaw"]));
                string where = "bardingAt row " + i + " (" + row[0].Path + ")";
                BardingPart actual = HorsesFns.BardingAt(T, Key(row[0]), Key(row[1]), height, wither, facing);
                Assert.That(actual, Is.SameAs(resolved[row[5].Int()]), where + " -> " + names[row[5].Int()].Text());
            }
            Assert.That(rows.Count, Is.GreaterThan(7000));
        }

        [Test]
        public void BardingAtDefaultsAreTheSources()
        {
            // bardingAt(barding, part): height Infinity, withers 1.5, facing null.
            Assert.That(HorsesFns.BardingAt(T, "plate", "chest"), Is.SameAs(T.Horses.Barding["plate"].Parts["chest"]));
            Assert.That(HorsesFns.BardingAt(T, "plate", "chest", 0.9 - 1e-12), Is.SameAs(T.Horses.Barding["plate"].Parts["legs"]), "below 0.6 of 1.5");
            string none = Golden["noneName"].Text();
            Assert.That(HorsesFixture.Resolve(none), Is.SameAs(T.Horses.Barding["bare"].Parts["head"]), "NONE is the table's own object");
        }

        // ---- the inputs ---------------------------------------------------------------------------------------------------------------------

        private static HorseInputs Inputs(DataNode row) => HorseInputs.From(Golden["inputs"][RowOf(row["name"].Text())]["inputs"]);

        private static readonly Dictionary<string, int> RowAt = BuildRowAt();

        private static Dictionary<string, int> BuildRowAt()
        {
            DataNode rows = Golden["inputs"];
            var at = new Dictionary<string, int>();
            for (int i = 0; i < rows.Count; i++) at[rows[i]["name"].Text()] = i;
            return at;
        }

        private static int RowOf(string name) => RowAt[name];

        /// <summary>Runs `call` for the case and compares: a throw where the JS threw, else the result by `check`.</summary>
        private static void Expect(DataNode result, string where, Func<object> call, Action<object, DataNode> check)
        {
            if (result.Has("threw"))
            {
                Assert.That(() => call(), Throws.Exception, where + ": the JS threw " + result["threw"].Text());
                return;
            }
            check(call(), result["r"]);
        }

        private static void CheckString(object actual, DataNode r, string where)
        {
            if (r.IsNull) Assert.That(actual, Is.Null, where);
            else Assert.That(actual, Is.EqualTo(r.Text()), where);
        }

        [Test]
        public void BreedKeyOfEveryInput()
        {
            DataNode rows = Golden["byInputs"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "breedKeyOf " + row["name"].Text();
                Expect(row["breedKeyOf"], where, () => HorsesFns.BreedKeyOf(T, Memo, Inputs(row)), (a, r) => CheckString(a, r, where));
            }
            Assert.That(rows.Count, Is.GreaterThan(1600));
        }

        [Test]
        public void CanRideKitRidesBoltedOnEveryInput()
        {
            DataNode rows = Golden["byInputs"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string name = row["name"].Text();
                Expect(row["canRide"], "canRide " + name, () => HorsesFns.CanRide(T, Memo, Inputs(row)), (a, r) => Assert.That(a, Is.EqualTo(r.Bool()), "canRide " + name));
                Expect(row["kitRides"], "kitRides " + name, () => HorsesFns.KitRides(T, Memo, Inputs(row)), (a, r) => Assert.That(a, Is.EqualTo(r.Bool()), "kitRides " + name));
                Expect(row["boltedOn"], "boltedOn " + name, () => HorsesFns.BoltedOn(T, Memo, Inputs(row)), (a, r) => Assert.That(a, Is.EqualTo(r.Bool()), "boltedOn " + name));
            }
        }

        [Test]
        public void IsMountedEveryInput()
        {
            DataNode rows = Golden["byInputs"];
            int riding = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string name = row["name"].Text();
                Expect(row["isMounted"], "isMounted " + name, () => HorsesFns.IsMounted(T, Memo, Inputs(row)), (a, r) =>
                {
                    Assert.That(a, Is.EqualTo(r.Bool()), "isMounted " + name);
                    if (r.Bool()) riding++;
                });
            }
            Assert.That(riding, Is.GreaterThan(100));
        }

        [Test]
        public void MountOfEveryInput()
        {
            DataNode rows = Golden["byInputs"];
            int made = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "mountOf " + row["name"].Text();
                Expect(row["mountOf"], where, () => HorsesFns.MountOf(T, Memo, Inputs(row)), (a, r) =>
                {
                    var kit = (MountKit)a;
                    if (r.IsNull) { Assert.That(kit, Is.Null, where); return; }
                    made++;
                    DataNode o = r["o"];
                    Assert.That(kit.Breed, Is.EqualTo(o["breed"].Text()), where + ".breed");
                    Assert.That(kit.Barding, Is.EqualTo(o["barding"].Text()), where + ".barding");
                    DataNode f = o["finish"]["o"];
                    Assert.That(f.Count, Is.EqualTo(5), where + ": finish's keys");
                    Assert.That(kit.Finish.Style, Is.EqualTo(f["style"].Text()), where + ".finish.style");
                    CheckString(kit.Finish.Steel, f["steel"], where + ".finish.steel");
                    CheckString(kit.Finish.Lace, f["lace"], where + ".finish.lace");
                    CheckString(kit.Finish.Cloth, f["cloth"], where + ".finish.cloth");
                    CheckString(kit.Finish.Gold, f["gold"], where + ".finish.gold");
                });
            }
            Assert.That(made, Is.GreaterThan(1500));
        }

        // ---- mountAll -----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void MountAllWritesInPlaceAndCountsRiders()
        {
            DataNode rows = Golden["mountAll"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "mountAll " + row["roster"].Text() + " on=" + row["on"].Bool();
                DataNode names = row["names"];
                var roster = new List<IHorseInputs>();
                for (int n = 0; n < names.Count; n++) roster.Add(HorseInputs.From(Golden["inputs"][RowOf(names[n].Text())]["inputs"]));
                double riders = HorsesFns.MountAll(T, Memo, roster, row["on"].Bool());
                Exact(riders, row["riders"], where + ": riders");
                for (int n = 0; n < roster.Count; n++) HorsesFixture.AssertSame(roster[n].Mounted, row["after"][n], where + ": roster[" + n + "].mounted");
            }
        }

        // ---- sidesMounted -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void SidesMountedEveryKindOfValue()
        {
            DataNode rows = Golden["sidesMounted"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "sidesMounted " + row["value"].Path;
                string[] actual = HorsesFns.SidesMounted(HorsesFixture.ToJs(row["value"]));
                DataNode r = row["r"];
                Assert.That(actual.Length, Is.EqualTo(r.Count), where);
                for (int n = 0; n < actual.Length; n++) Assert.That(actual[n], Is.EqualTo(r[n].Text()), where + "[" + n + "]");
            }
        }

        [Test]
        public void SidesMountedAcceptsATableRecordToo()
        {
            // An object as the table classes make one (a setup read as a TableRecord): the same keys, the same truth.
            var record = BardingPartWith(("blunt", 1.0));
            Assert.That(HorsesFns.SidesMounted(JsValue.OfObject(record)), Is.Empty, "no `red` or `blue` key");
        }

        private static BardingPart BardingPartWith(params (string Key, object Value)[] entries) => BardingPart.JsLiteral(entries);

        // ---- mountedTeams -------------------------------------------------------------------------------------------------------------------

        private static MountedFile FileOf(DataNode row)
        {
            var file = new MountedFile();
            DataNode top = row["top"]["o"];
            if (top.Has("mounted")) file.Mounted = HorsesFixture.ToJs(top["mounted"]);
            if (top.Has("mountedSides")) file.MountedSides = HorsesFixture.ToJs(top["mountedSides"]);
            if (row["teams"].IsNull) return file;
            DataNode teams = row["teams"];
            DataNode extra = teams["extra"]["o"];
            if (extra.Has("mounted")) file.TeamsMounted = HorsesFixture.ToJs(extra["mounted"]);
            if (extra.Has("mountedSides")) file.TeamsMountedSides = HorsesFixture.ToJs(extra["mountedSides"]);
            DataNode set = Golden["teamSets"][teams["set"].Text()];
            foreach (string corner in new[] { "red", "blue" })
            {
                bool omitted = false;
                for (int o = 0; o < teams["omit"].Count; o++) if (teams["omit"][o].Text() == corner) omitted = true;
                if (omitted) continue;
                var list = new List<HorseInputs>();
                for (int n = 0; n < set[corner].Count; n++) list.Add(HorseInputs.From(Golden["inputs"][RowOf(set[corner][n].Text())]["inputs"]));
                file.Teams[corner] = list;
            }
            return file;
        }

        [Test]
        public void MountedTeamsEverySetupFile()
        {
            DataNode rows = Golden["mountedTeams"];
            int threw = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "mountedTeams " + row["name"].Text();
                MountedFile file = FileOf(row);
                var before = new List<JsValue>();
                foreach (List<HorseInputs> list in file.Teams.Values) for (int n = 0; n < list.Count; n++) before.Add(list[n].Mounted);
                if (row.Has("threw"))
                {
                    threw++;
                    Assert.That(() => HorsesFns.MountedTeamsOf(T, Memo, file), Throws.Exception, where);
                    continue;
                }
                MountedTeams result = HorsesFns.MountedTeamsOf(T, Memo, file);
                DataNode r = row["r"];
                Assert.That(result.Red.Count, Is.EqualTo(r["red"].Count), where + ": red");
                Assert.That(result.Blue.Count, Is.EqualTo(r["blue"].Count), where + ": blue");
                for (int n = 0; n < result.Red.Count; n++) HorsesFixture.AssertSame(result.Red[n].Mounted, r["red"][n], where + ": red[" + n + "].mounted");
                for (int n = 0; n < result.Blue.Count; n++) HorsesFixture.AssertSame(result.Blue[n].Mounted, r["blue"][n], where + ": blue[" + n + "].mounted");
                // Copies, and the file's own fighters untouched.
                bool copies = true;
                foreach (List<HorseInputs> list in file.Teams.Values)
                    for (int n = 0; n < list.Count; n++)
                    {
                        for (int m = 0; m < result.Red.Count; m++) if (ReferenceEquals(result.Red[m], list[n])) copies = false;
                        for (int m = 0; m < result.Blue.Count; m++) if (ReferenceEquals(result.Blue[m], list[n])) copies = false;
                    }
                Assert.That(copies, Is.EqualTo(r["copies"].Bool()), where + ": copies");
                int at = 0;
                foreach (List<HorseInputs> list in file.Teams.Values)
                    for (int n = 0; n < list.Count; n++)
                    {
                        Assert.That(list[n].Mounted.Kind, Is.EqualTo(before[at].Kind), where + ": the file's own entry untouched");
                        Assert.That(list[n].Mounted.Number, Is.EqualTo(before[at].Number), where + ": the file's own entry untouched");
                        at++;
                    }
                Assert.That(row["fileUntouched"].Bool(), Is.True);
            }
            Assert.That(threw, Is.EqualTo(4), "no teams (2), no blue, no red");
            Assert.That(rows.Count, Is.EqualTo(200));
        }
    }
}
