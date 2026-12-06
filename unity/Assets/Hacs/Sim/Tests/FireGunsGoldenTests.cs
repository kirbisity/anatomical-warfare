using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// flame.js, artillery.js and tableduel.js (C7.5e) against the JS (Tools~/golden/fire-guns.mjs -> Tests/Golden/fire-guns.json): FLAME,
    /// ARTILLERY and TABLE_DUEL leaf by leaf in their keys' order; strengthTables' fit; and every function over fixed inputs on the paths that
    /// reach no other slice's code (the port throws NotPortedException there). The men, horses and guns handed in are the golden's own (read
    /// here, key by key: an unknown key fails), so both sides start from one state.
    /// EXACT (float64 bits; strings, booleans, key lists, lengths and ids equal; identity by reference where the JS hands out one object):
    /// everything with no transcendental on its path, and every boolean, id and order (gunInArc, atGun, gunCrewAt, keepTable's strike and
    /// draws, keptInFull: hypot is V8's own, JsMath.Hypot). TOLERANT (1e-9 relative, floor 1e-12; System.Math's sin, cos, atan2, exp, log, cbrt
    /// and pow need not equal V8's last bit): aimJet, torchFlameHeight and torchFire's top, strengthTables, tissueLoss, ballShape,
    /// ballReferenceLoss, a gun's facing, postOf, gunMuzzle, serveGun's goTo and faceAt, gunProjectile's area. Each such check writes how many
    /// of its values came out bit-identical.
    /// Where the JS writes `undefined` to a key the census types as one nullable field (keepTable's `fighter.goTo = undefined`, leaveTable's
    /// `tableDuel`), C# writes null: the golden's undefined is read as null there (named at each site; the census need is filed).
    /// </summary>
    public class FireGunsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("fire-guns");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // ---- reading the golden ------------------------------------------------------------------------------------------------------------------

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual, Is.Not.Null, where);
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        /// <summary>How many of a check's values through a transcendental came out bit-identical.</summary>
        private sealed class Tally
        {
            public int Compared;
            public int Identical;

            public void Report(string name) => TestContext.Out.WriteLine(name + ": " + Identical + " of " + Compared + " compared values bit-identical");
        }

        /// <summary>
        /// A value with a transcendental on its path (System.Math's sin, cos, atan2, exp, log, cbrt, pow need not equal V8's last bit: JsMath):
        /// bit-identical, or within 1e-9 relative (floor 1e-12); NaN and the infinities exactly.
        /// </summary>
        private static void Close(double actual, DataNode expected, string where, Tally tally)
        {
            double want = D(expected);
            tally.Compared++;
            if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { tally.Identical++; return; }
            if (double.IsNaN(actual) || double.IsNaN(want) || double.IsInfinity(actual) || double.IsInfinity(want)) { Assert.Fail(where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text()); return; }
            Assert.That(Math.Abs(actual - want), Is.LessThanOrEqualTo(Math.Max(1e-12, 1e-9 * Math.Abs(want))), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        private static void Close(double[] actual, DataNode expected, string where, Tally tally)
        {
            Assert.That(actual, Is.Not.Null, where);
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Close(actual[i], expected[i], where + "[" + i + "]", tally);
        }

        private static double D(DataNode n) => SimFiles.Double(n);

        private static double[] Vec(DataNode n)
        {
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = D(n[i]);
            return v;
        }

        /// <summary>The golden's `undefined` ({"u":0}).</summary>
        private static bool IsUndefined(DataNode n) => n.IsObject && n.Count == 1 && n.Has("u");

        private static bool IsNullish(DataNode n) => n.IsNull || IsUndefined(n);

        private static double? OptD(DataNode n) => IsNullish(n) ? (double?)null : D(n);

        private static bool? OptBool(DataNode n) => IsNullish(n) ? (bool?)null : n.Bool();

        private static double[] OptVec(DataNode n) => IsNullish(n) ? null : Vec(n);

        /// <summary>A JsValue field the golden holds as undefined, null, a boolean or a number (f64).</summary>
        private static JsValue JsOf(DataNode n)
        {
            if (IsUndefined(n)) return JsValue.Undefined;
            if (n.IsNull) return JsValue.Null;
            if (n.IsBool) return JsValue.Of(n.Bool());
            if (n.IsString) return JsValue.Of(D(n));
            throw new FormatException(n.Path + ": not a value these fields hold");
        }

        /// <summary>A record the golden holds as `true` (the JS test's truthy stand-in for one) or nullish: an empty one of the census type, or none.</summary>
        private static R Held<R>(DataNode n) where R : class, new()
        {
            if (IsNullish(n)) return null;
            if (n.IsBool && n.Bool()) return new R();
            throw new FormatException(n.Path + ": not a value these fields hold");
        }

        private static void Nullish(object actual, DataNode expected, string where)
        {
            Assert.That(IsNullish(expected), Is.True, where + ": the JS has a value");
            Assert.That(actual, Is.Null, where);
        }

        private static void OptExact(double? actual, DataNode expected, string where)
        {
            if (IsNullish(expected)) Assert.That(actual, Is.Null, where);
            else
            {
                Assert.That(actual, Is.Not.Null, where);
                Exact(actual.Value, expected, where);
            }
        }

        private static void OptBool(bool? actual, DataNode expected, string where)
        {
            if (IsNullish(expected)) Assert.That(actual, Is.Null, where);
            else Assert.That(actual, Is.EqualTo(expected.Bool()), where);
        }

        /// <summary>A man as the golden has him: every key read (an unknown key fails).</summary>
        private static Fighter FighterFrom(DataNode n)
        {
            var f = new Fighter();
            foreach (KeyValuePair<string, DataNode> member in n.Members)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "id": f.Id = (int)D(v); break;
                    case "corner": f.Corner = v.Text(); break;
                    case "state": f.State = v.Text(); break;
                    case "unperceived": f.Unperceived = OptBool(v); break;
                    case "x": f.X = Vec(v); break;
                    case "root": f.Root = Vec(v); break;
                    case "style": f.Style = v.Text(); break;
                    case "mount": f.Mount = new Horse { State = v["state"].Text() }; break;
                    case "player": f.Player = OptBool(v); break;
                    case "climbing": f.Climbing = Held<LadderClimb>(v); break;
                    case "caught": f.Caught = Held<BrushHold>(v); break;
                    case "holding": f.Holding = JsOf(v); break;
                    case "netted": f.Netted = Held<Netted>(v); break;
                    case "gunCrew": f.GunCrew = OptD(v); break;
                    case "clinch": Assert.That(v.Count, Is.EqualTo(0), v.Path); f.Clinch = new Clinch(); break;
                    case "pin": Assert.That(v.Count, Is.EqualTo(0), v.Path); f.Pin = new Pin(); break;
                    case "finisher": Assert.That(v.Count, Is.EqualTo(0), v.Path); f.Finisher = new Finisher(); break;
                    case "crawling": f.Crawling = OptBool(v); break;
                    case "panicked": f.Panicked = OptBool(v); break;
                    case "fled": f.Fled = OptBool(v); break;
                    case "dormant": f.Dormant = OptBool(v); break;
                    case "hidden": f.Hidden = OptBool(v); break;
                    case "ghost": f.Ghost = OptBool(v); break;
                    case "tableStrength": f.TableStrength = new TableStrength { Style = v["style"].Text(), Value = D(v["value"]) }; break;
                    case "tableDuel": f.TableDuel = IsNullish(v) ? null : new TableDuel { Foe = D(v["foe"]), Since = D(v["since"]), CheckAt = D(v["checkAt"]) }; break;
                    case "tableStruck": f.TableStruck = OptBool(v); break;
                    case "move": f.Move = D(v); break;
                    case "running": f.Running = OptBool(v); break;
                    case "goTo": f.GoTo = OptVec(v); break;
                    case "focus": f.Focus = OptD(v); break;
                    default: throw new FormatException(v.Path + ": a key this test does not read");
                }
            }
            return f;
        }

        private static List<Fighter> FightersFrom(DataNode n)
        {
            var list = new List<Fighter>(n.Count);
            for (int i = 0; i < n.Count; i++) list.Add(FighterFrom(n[i]));
            return list;
        }

        /// <summary>The Tables with a TABLE_DUEL switch set, as the oracle sets it (on a Clone of the Config).</summary>
        private static Tables WithTableDuel(Action<TableDuelTable> set)
        {
            Config config = T.Config.Clone();
            set(config.TableDuel);
            return T.With(config);
        }

        // ---- tables --------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The walk of fire-guns.mjs over the C# tables: a class's public fields in declaration order (the JS keys' order), camelCased.</summary>
        private sealed class TableWalk
        {
            private readonly DataNode _expected;
            private int _at;

            public TableWalk(DataNode expected) { _expected = expected; }

            public void Done() => Assert.That(_at, Is.EqualTo(_expected.Count), "entries walked");

            private DataNode Next(string path)
            {
                Assert.That(_at, Is.LessThan(_expected.Count), path + ": more than the JS walked");
                DataNode entry = _expected[_at++];
                Assert.That(entry[0].Text(), Is.EqualTo(path), "the walk's order at entry " + (_at - 1));
                return entry[1];
            }

            private static string Key(string field) => char.ToLowerInvariant(field[0]) + field.Substring(1);

            private static List<string> KeysOf(DataNode keys)
            {
                var list = new List<string>(keys.Count);
                for (int i = 0; i < keys.Count; i++) list.Add(keys[i].Text());
                return list;
            }

            public void Value(object value, string path)
            {
                DataNode e = Next(path);
                switch (value)
                {
                    case double d: Exact(d, e, path); return;
                    case string s: Assert.That(e.Text(), Is.EqualTo(s), path); return;
                    case bool b: Assert.That(e.Bool(), Is.EqualTo(b), path); return;
                    case double[] list:
                        Assert.That(e["length"].Int(), Is.EqualTo(list.Length), path + ": length");
                        for (int i = 0; i < list.Length; i++) Value(list[i], path + "[" + i + "]");
                        return;
                    case OrderedMap<string, GunPieceSpec> pieces:
                        var pieceKeys = new List<string>();
                        foreach (KeyValuePair<string, GunPieceSpec> piece in pieces) pieceKeys.Add(piece.Key);
                        Assert.That(pieceKeys, Is.EqualTo(KeysOf(e["keys"])), path + ": keys");
                        foreach (KeyValuePair<string, GunPieceSpec> piece in pieces) Value(piece.Value, path + "." + piece.Key);
                        return;
                }
                Assert.That(value, Is.Not.Null, path);
                var fields = new List<FieldInfo>(value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance));
                Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
                var keys = new List<string>(fields.Count);
                for (int i = 0; i < fields.Count; i++) keys.Add(Key(fields[i].Name));
                Assert.That(keys, Is.EqualTo(KeysOf(e["keys"])), path + ": keys, in order");
                for (int i = 0; i < fields.Count; i++) Value(fields[i].GetValue(value), path + "." + keys[i]);
            }
        }

        [Test]
        public void TheTablesAreTheSourcesLeafByLeaf()
        {
            var walk = new TableWalk(Golden["tables"]);
            walk.Value(T.Flame, "FLAME");
            walk.Value(T.Artillery, "ARTILLERY");
            walk.Value(T.Config.TableDuel, "TABLE_DUEL");
            walk.Done();
        }

        [Test]
        public void StrengthTablesFitsAsTheSource()
        {
            DataNode g = Golden["strengths"];
            TableStrengths s = T.TableStrengths;
            var tally = new Tally();
            Close(s.Centre, g["centre"], "centre", tally);
            Same(s.ByType, g["byType"], "byType", tally);
            Same(s.OfStyle, g["ofStyle"], "ofStyle", tally);
            Same(s.OfKind, g["ofKind"], "ofKind", tally);
            tally.Report("strengthTables (log, exp)");
        }

        private static void Same(OrderedMap<string, double> map, DataNode expected, string where, Tally tally)
        {
            Assert.That(map.Count, Is.EqualTo(expected.Count), where + ": size");
            int i = 0;
            foreach (KeyValuePair<string, double> entry in map)
            {
                Assert.That(entry.Key, Is.EqualTo(expected[i][0].Text()), where + " entry " + i + ": key, in the Map's order");
                Close(entry.Value, expected[i][1], where + "." + entry.Key, tally);
                i++;
            }
        }

        // ---- flame.js ------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AimJet()
        {
            DataNode cases = Golden["aimJet"];
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode a = cases[i]["args"];
                double got = Flame.AimJet(T, D(a[0]), D(a[1]), OptD(a[2]), OptD(a[3]), OptD(a[4]));
                Close(got, cases[i]["out"], "aimJet " + i, tally);
            }
            tally.Report("aimJet (cos, sin, log)");
        }

        [Test]
        public void PatchReachTorchFlameHeightAndTheSuits()
        {
            DataNode reach = Golden["patchReach"];
            for (int i = 0; i < reach.Count; i++) Exact(Flame.PatchReach(T, new FirePatch { Fuel = D(reach[i]["fuel"]) }), reach[i]["out"], "patchReach " + i);

            DataNode heights = Golden["torchFlameHeight"];
            var kinds = new List<string>();
            var named = new List<string> { "katana", "dao", "spear", "handgun" };
            for (int i = 0; i < T.Weapons.Weapons.Count; i++)
                if (T.Weapons.Weapons.ValueAt(i).Torch != null || named.Contains(T.Weapons.Weapons.KeyAt(i))) kinds.Add(T.Weapons.Weapons.KeyAt(i));
            Assert.That(kinds.Count, Is.EqualTo(heights.Count), "the weapons with a torch, and those named");
            var tally = new Tally();
            for (int i = 0; i < heights.Count; i++)
            {
                Assert.That(kinds[i], Is.EqualTo(heights[i]["kind"].Text()));
                Close(Flame.TorchFlameHeight(T, T.Weapons.Weapons[kinds[i]]), heights[i]["out"], "torchFlameHeight " + kinds[i], tally);
            }
            tally.Report("torchFlameHeight (pow)");

            DataNode suits = Golden["suits"];
            var suited = new List<string>();
            for (int i = 0; i < T.Outfits.Outfits.Count; i++) if (T.Outfits.Outfits.ValueAt(i).Fireproof != null) suited.Add(T.Outfits.Outfits.KeyAt(i));
            Assert.That(suited.Count, Is.EqualTo(suits.Count), "the outfits with a fireproof suit");
            for (int i = 0; i < suits.Count; i++)
            {
                string kind = suits[i]["kind"].Text();
                Assert.That(suited[i], Is.EqualTo(kind));
                OutfitFireproof suit = T.Outfits.Outfits[kind].Fireproof;
                Exact(Flame.SuitBudget(T, suit), suits[i]["budget"], kind + " budget");
                DataNode through = suits[i]["through"];
                for (int k = 0; k < through.Count; k++) Exact(Flame.SuitThrough(suit, D(through[k][0])), through[k][1], kind + " through " + through[k][0].Text());
            }
        }

        [Test]
        public void FireExposureMachineHeatingAndWarmed()
        {
            DataNode exposure = Golden["fireExposure"];
            for (int i = 0; i < exposure.Count; i++)
            {
                var man = new Fighter { Body = new BodyModel { Gear = new GearTraits { CutProof = exposure[i]["cutProof"].Bool() } } };
                Exact(Flame.FireExposure(T, man), exposure[i]["out"], "fireExposure " + i);
            }
            DataNode heating = Golden["machineHeating"];
            for (int i = 0; i < heating.Count; i++) Exact(Flame.MachineHeating(T, D(heating[i][0])), heating[i][1], "machineHeating " + i);
            DataNode warmed = Golden["warmed"];
            for (int i = 0; i < warmed.Count; i++)
            {
                DataNode a = warmed[i]["args"];
                Exact(Flame.Warmed(T, OptD(a[0]), D(a[1]), D(a[2]), D(a[3])), warmed[i]["out"], "warmed " + i);
            }
        }

        [Test]
        public void StruckHorse()
        {
            DataNode g = Golden["struckHorse"];
            var horses = new List<Horse>();
            for (int i = 0; i < g["horses"].Count; i++)
            {
                DataNode h = g["horses"][i];
                var capsules = new List<Capsule>();
                for (int c = 0; c < h["capsules"].Count; c++)
                    capsules.Add(new Capsule { A = Vec(h["capsules"][c]["a"]), B = Vec(h["capsules"][c]["b"]), Radius = D(h["capsules"][c]["radius"]) });
                horses.Add(new Horse { State = h["state"].Text(), At = Vec(h["at"]), Withers = D(h["withers"]), Capsules = capsules });
            }
            var world = new World(T) { Horses = horses };
            DataNode cases = g["cases"];
            for (int i = 0; i < cases.Count; i++)
            {
                Horse got = Flame.StruckHorse(world, Vec(cases[i]["at"]));
                if (cases[i]["out"].IsNull) Assert.That(got, Is.Null, "struckHorse " + i);
                else Assert.That(got, Is.SameAs(horses[cases[i]["out"].Int()]), "struckHorse " + i);
            }
            Assert.That(Flame.StruckHorse(new World(T), new double[] { 0, 0, 0 }), Is.Null, "no horses (`world.horses ?? []`)");
        }

        private static Weapon WeaponFrom(DataNode n) =>
            n.IsNull ? null : new Weapon { Kind = n["kind"].Text(), Spec = T.Weapons.Weapons[n["kind"].Text()], Held = n["held"].Bool(), Lit = n["lit"].Bool() };

        [Test]
        public void LitTorchAndTorchFire()
        {
            DataNode lit = Golden["litTorch"];
            for (int i = 0; i < lit.Count; i++)
            {
                var man = new Fighter { Weapon = WeaponFrom(lit[i]["weapon"]), OffWeapon = WeaponFrom(lit[i]["offWeapon"]) };
                Assert.That(Name(man, Flame.LitTorch(man)), Is.EqualTo(lit[i]["first"].IsNull ? null : lit[i]["first"].Text()), "litTorch " + i);
                Assert.That(Name(man, Flame.LitTorch(man, true)), Is.EqualTo(lit[i]["second"].IsNull ? null : lit[i]["second"].Text()), "litTorch second " + i);
            }
            DataNode fires = Golden["torchFire"];
            var tally = new Tally();
            for (int i = 0; i < fires.Count; i++)
            {
                var man = new Fighter { X = Vec(fires[i]["x"]) };
                var torch = new Weapon { Kind = "torch", Spec = T.Weapons.Weapons["torch"], Held = true, Lit = true, Main = fires[i]["main"].Text(), Dir = Vec(fires[i]["dir"]) };
                var output = new TorchFirePoints();
                Assert.That(Flame.TorchFire(T, man, torch, output), Is.SameAs(output), "torchFire returns `out`");
                Exact(output.Base, fires[i]["out"]["base"], "torchFire " + i + " base");
                Exact(output.Tip, fires[i]["out"]["tip"], "torchFire " + i + " tip");
                // (The top's height has torchFlameHeight's pow in it.)
                Exact(output.Top[0], fires[i]["out"]["top"][0], "torchFire " + i + " top[0]");
                Close(output.Top[1], fires[i]["out"]["top"][1], "torchFire " + i + " top[1]", tally);
                Exact(output.Top[2], fires[i]["out"]["top"][2], "torchFire " + i + " top[2]");
            }
            tally.Report("torchFire's top (pow)");
        }

        private static string Name(Fighter man, Weapon weapon) => weapon == null ? null : ReferenceEquals(weapon, man.Weapon) ? "weapon" : "offWeapon";

        // ---- artillery.js --------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TissueLossBallShapeAndTheReferenceBall()
        {
            var tally = new Tally();
            DataNode tissue = Golden["tissueLoss"];
            for (int i = 0; i < tissue.Count; i++)
            {
                DataNode a = tissue[i]["args"];
                TissueLoss loss = Physics.Artillery.TissueLossOf(T, D(a[0]), D(a[1]), D(a[2]), D(a[3]));
                Close(loss.Left, tissue[i]["left"], "tissueLoss " + i + " left", tally);
                Close(loss.Kept, tissue[i]["kept"], "tissueLoss " + i + " kept", tally);
            }
            DataNode shapes = Golden["ballShape"];
            for (int i = 0; i < shapes.Count; i++)
            {
                DataNode a = shapes[i]["args"];
                BallSize shape = Physics.Artillery.BallShape(T, D(a[0]), OptD(a[1]));
                Close(shape.Radius, shapes[i]["radius"], "ballShape " + i + " radius", tally);
                Close(shape.Area, shapes[i]["area"], "ballShape " + i + " area", tally);
            }
            DataNode reference = Golden["ballReferenceLoss"];
            for (int i = 0; i < reference.Count; i++) Close(Physics.Artillery.BallReferenceLoss(T, D(reference[i][0])), reference[i][1], "ballReferenceLoss " + i, tally);
            tally.Report("tissueLoss, ballShape, ballReferenceLoss (exp, cbrt)");
        }

        [Test]
        public void CreateArtillery()
        {
            DataNode g = Golden["createArtillery"];
            DataNode corners = g["corners"];
            DataNode cases = g["cases"];
            string[] keys = typeof(GunPiece).GetCustomAttribute<JsKeysAttribute>().Keys.Split(',');
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                var world = new World(T) { Fighters = new List<Fighter>() };
                for (int id = 0; id < corners.Count; id++) world.Fighters.Add(new Fighter { Id = id, Corner = corners[id].Text() });
                var orders = new List<GunOrder>();
                for (int k = 0; k < cases[i]["orders"].Count; k++) orders.Add(OrderFrom(cases[i]["orders"][k]));
                ArtilleryState made = Physics.Artillery.CreateArtillery(world, orders);
                Assert.That(made.Balls.Count, Is.EqualTo(cases[i]["balls"].Int()));
                DataNode pieces = cases[i]["pieces"];
                Assert.That(made.Pieces.Count, Is.EqualTo(pieces.Count), "case " + i + ": pieces");
                for (int k = 0; k < pieces.Count; k++)
                {
                    string where = "case " + i + " piece " + k;
                    var jsKeys = new List<string>();
                    foreach (KeyValuePair<string, DataNode> member in pieces[k].Members) jsKeys.Add(member.Key);
                    // (`ground` is gunServe's, added later: the literal's keys are the rest, in order.)
                    Assert.That(jsKeys, Is.EqualTo(new List<string>(keys).GetRange(0, keys.Length - 1)), where + ": keys");
                    PieceIs(made.Pieces[k], pieces[k], where, tally);
                }
                DataNode crew = cases[i]["gunCrew"];
                for (int id = 0; id < crew.Count; id++)
                {
                    double? got = world.Fighters[id].GunCrew;
                    string at = "case " + i + " fighter " + id + " gunCrew";
                    if (IsUndefined(crew[id])) Assert.That(got, Is.Null, at);
                    else
                    {
                        Assert.That(got, Is.Not.Null, at);
                        Exact(got.Value, crew[id], at);
                    }
                }
            }
            tally.Report("createArtillery's facing (atan2)");
            var none = new World(T) { Fighters = new List<Fighter>() };
            Assert.That(g["none"][0].IsNull && g["none"][1].IsNull, Is.True);
            Assert.That(Physics.Artillery.CreateArtillery(none, new List<GunOrder>()), Is.Null, "no guns");
            Assert.That(Physics.Artillery.CreateArtillery(none, null), Is.Null, "none ordered");
        }

        private static GunOrder OrderFrom(DataNode n)
        {
            var order = new GunOrder();
            foreach (KeyValuePair<string, DataNode> member in n.Members)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "kind": order.Kind = v.Text(); break;
                    case "at": order.At = Vec(v); break;
                    case "facing": order.Facing = Vec(v); break;
                    case "arc": order.Arc = D(v); break;
                    case "crew": order.Crew = Vec(v); break;
                    case "load": order.Load = v.Text(); break;
                    case "corner": order.Corner = v.Text(); break;
                    case "rounds": order.Rounds = D(v); break;
                    default: throw new FormatException(v.Path + ": a key this test does not read");
                }
            }
            return order;
        }

        private static void PieceIs(GunPiece p, DataNode e, string where, Tally tally)
        {
            Exact(p.Index, e["index"], where + ".index");
            Assert.That(p.Kind, Is.EqualTo(e["kind"].Text()), where + ".kind");
            Assert.That(p.Spec, Is.SameAs(T.Artillery.Pieces[e["spec"].Text()]), where + ".spec: ARTILLERY.pieces' own object");
            Exact(p.At, e["at"], where + ".at");
            // (facing, and bearing from it: an atan2.)
            Close(p.Facing, e["facing"], where + ".facing", tally);
            Exact(p.Arc, e["arc"], where + ".arc");
            Close(p.Bearing, e["bearing"], where + ".bearing", tally);
            Exact(p.Elevation, e["elevation"], where + ".elevation");
            Exact(p.Crew, e["crew"], where + ".crew");
            Assert.That(p.Load, Is.EqualTo(e["load"].Text()), where + ".load");
            Assert.That(p.Corner, Is.EqualTo(e["corner"].Text()), where + ".corner");
            Exact(p.Ready, e["ready"], where + ".ready");
            Exact(p.Spent, e["spent"], where + ".spent");
            Assert.That(p.Seated, Is.EqualTo(e["seated"].Bool()), where + ".seated");
            Exact(p.Swapping, e["swapping"], where + ".swapping");
            Exact(p.Charging, e["charging"], where + ".charging");
            Exact(p.Rounds, e["rounds"], where + ".rounds");
            Assert.That(e["mark"].IsNull && p.Mark == null, Is.True, where + ".mark");
            Assert.That(e["markId"].IsNull && p.MarkId == null, Is.True, where + ".markId");
            Exact(p.PickIn, e["pickIn"], where + ".pickIn");
            Exact(p.Recoil, e["recoil"], where + ".recoil");
            Exact(p.Shots, e["shots"], where + ".shots");
            Exact(p.Hits, e["hits"], where + ".hits");
            Exact(p.Kills, e["kills"], where + ".kills");
            Exact(p.FiredAt, e["firedAt"], where + ".firedAt");
            Exact(p.Served, e["served"], where + ".served");
            Assert.That(p.Ground, Is.Null, where + ".ground: not yet");
        }

        [Test]
        public void PostOfGunMuzzleGunInArcAndCrewFit()
        {
            var tally = new Tally();
            DataNode posts = Golden["postOf"];
            for (int i = 0; i < posts.Count; i++)
            {
                var piece = new GunPiece { At = new double[] { 3, -2 }, Bearing = D(posts[i]["bearing"]), Crew = new double[] { 4, 7, 1, 9, 3 } };
                Close(Physics.Artillery.PostOf(T, piece, new Fighter { Id = posts[i]["id"].Int() }), posts[i]["out"], "postOf " + i, tally);
            }
            DataNode muzzles = Golden["gunMuzzle"];
            for (int i = 0; i < muzzles.Count; i++)
            {
                DataNode m = muzzles[i];
                var piece = new GunPiece { At = new double[] { 4, -6 }, Bearing = D(m["bearing"]), Elevation = D(m["elevation"]), Spec = T.Artillery.Pieces[m["kind"].Text()], Ground = OptD(m["ground"]) };
                Close(Physics.Artillery.GunMuzzle(piece), m["out"], "gunMuzzle " + i, tally);
                Close(Physics.Artillery.GunMuzzle(piece, 0.4, 0.2), m["laid"], "gunMuzzle laid " + i, tally);
            }
            tally.Report("postOf, gunMuzzle (cos, sin)");
            DataNode arcs = Golden["gunInArc"];
            for (int i = 0; i < arcs.Count; i++)
            {
                DataNode a = arcs[i]["args"];
                Assert.That(Physics.Artillery.GunInArc(new GunPiece { Facing = D(a[0]), Arc = D(a[1]) }, D(a[2])), Is.EqualTo(arcs[i]["out"].Bool()), "gunInArc " + i);
            }
            DataNode fits = Golden["crewFit"];
            for (int i = 0; i < fits.Count; i++)
            {
                Fighter man = fits[i]["fighter"].IsNull ? null : FighterFrom(fits[i]["fighter"]);
                Assert.That(Physics.Artillery.CrewFit(man), Is.EqualTo(fits[i]["out"].Bool()), "crewFit " + i);
            }
        }

        /// <summary>fire-guns.mjs crewWorld: a gun with its crew about it, an enemy, a man of no side.</summary>
        private static World CrewWorld(out GunPiece piece)
        {
            DataNode g = Golden["gunCrewAt"];
            DataNode p = g["piece"];
            piece = new GunPiece { At = Vec(p["at"]), Bearing = D(p["bearing"]), Crew = Vec(p["crew"]), Rounds = D(p["rounds"]), Ready = D(p["ready"]), Seated = p["seated"].Bool() };
            Assert.That(p.Count, Is.EqualTo(6), "the piece's keys read");
            var world = new World(T) { Time = D(g["time"]), Fighters = FightersFrom(g["world"]) };
            world.Artillery = new ArtilleryState { Pieces = new List<GunPiece> { piece }, Balls = new List<GunBall>() };
            return world;
        }

        [Test]
        public void GunCrewAtAtGunAndServeGun()
        {
            World world = CrewWorld(out GunPiece piece);
            List<Fighter> at = Physics.Artillery.GunCrewAt(world, piece);
            DataNode ids = Golden["gunCrewAt"]["out"];
            Assert.That(at.Count, Is.EqualTo(ids.Count), "gunCrewAt");
            for (int i = 0; i < ids.Count; i++) Assert.That(at[i], Is.SameAs(world.Fighters[ids[i].Int()]), "gunCrewAt " + i);

            DataNode cases = Golden["atGun"]["cases"];
            int[] asked = { 0, 1, 3, 4 };
            for (int i = 0; i < cases.Count; i++)
            {
                World w = CrewWorld(out GunPiece p);
                p.Rounds = D(cases[i]["rounds"]);
                p.Ready = D(cases[i]["ready"]);
                p.Seated = cases[i]["seated"].Bool();
                w.Fighters[4] = FighterFrom(cases[i]["enemy"]);
                for (int k = 0; k < asked.Length; k++) Assert.That(Physics.Artillery.AtGun(w, w.Fighters[asked[k]]), Is.EqualTo(cases[i]["out"][k].Bool()), "atGun case " + i + " man " + asked[k]);
            }
            var gunless = new World(T) { Fighters = new List<Fighter>() };
            Assert.That(Physics.Artillery.AtGun(gunless, new Fighter { GunCrew = 0 }), Is.EqualTo(Golden["atGun"]["noGun"].Bool()), "no guns in the world");

            DataNode serves = Golden["serveGun"];
            var tally = new Tally();
            for (int i = 0; i < serves.Count; i++)
            {
                DataNode c = serves[i];
                World w = CrewWorld(out _);
                Fighter man = w.Fighters[c["id"].Int()];
                man.Root = Vec(c["root"]);
                var punch = new Punch();
                man.Punch = punch;
                string where = "serveGun " + i;
                Assert.That(Physics.Artillery.ServeGun(w, man), Is.EqualTo(c["out"].Bool()), where);
                if (c["punch"].IsNull) Assert.That(man.Punch, Is.Null, where + ": punch");
                else Assert.That(man.Punch, Is.SameAs(punch), where + ": punch kept");
                DataNode told = c["told"];
                if (told.IsNull)
                {
                    Assert.That(man.GoTo == null && man.Move == 0 && man.Running == null && man.FaceAt == null, Is.True, where + ": left as he was");
                    continue;
                }
                // (His post and where the gun points: cos and sin.)
                if (told["goTo"].IsNull) Assert.That(man.GoTo, Is.Null, where + ".goTo");
                else Close(man.GoTo, told["goTo"], where + ".goTo", tally);
                Exact(man.Move, told["move"], where + ".move");
                OptBool(man.Running, told["running"], where + ".running");
                if (IsUndefined(told["faceAt"])) Assert.That(man.FaceAt, Is.Null, where + ".faceAt");
                else
                {
                    Close(man.FaceAt.At, told["faceAt"]["at"], where + ".faceAt.at", tally);
                    Exact(man.FaceAt.Until, told["faceAt"]["until"], where + ".faceAt.until");
                }
            }
            tally.Report("serveGun's goTo and faceAt (cos, sin)");
        }

        [Test]
        public void GunProjectileIsOneObjectPerGunAndLoad()
        {
            DataNode cases = Golden["gunProjectile"];
            var memo = new MemoTables();
            var made = new List<Projectile>();
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string kind = c["kind"].Text();
                string load = c["load"].Text();
                var piece = new GunPiece { Kind = kind, Spec = T.Artillery.Pieces[kind] };
                Projectile p = Physics.Artillery.GunProjectile(T, memo, piece, load);
                string where = "gunProjectile " + kind + ":" + load;
                Assert.That(c["keys"].Count, Is.EqualTo(4));
                Exact(p.Kg, c["out"]["kg"], where + ".kg");
                Close(p.Area.Value, c["out"]["area"], where + ".area (cbrt)", tally);
                Exact(p.Velocity, c["out"]["velocity"], where + ".velocity");
                Assert.That(p.Curve, Is.EqualTo(c["out"]["curve"].Text()), where + ".curve");
                Assert.That(p.Calibre == null && p.Density == null && p.Bc == null && p.CurveCd == null, Is.True, where + ": no other key");
                Assert.That(ReferenceEquals(Physics.Artillery.GunProjectile(T, memo, new GunPiece { Kind = kind, Spec = T.Artillery.Pieces[kind] }, load), p), Is.EqualTo(c["same"].Bool()), where + ": the memo's object");
                for (int k = 0; k < made.Count; k++) Assert.That(made[k], Is.Not.SameAs(p), where + ": one per gun and load");
                made.Add(p);
            }
            tally.Report("gunProjectile's area (cbrt)");
            Assert.That(Physics.Artillery.GunProjectile(T, new MemoTables(), new GunPiece { Kind = "folangji", Spec = T.Artillery.Pieces["folangji"] }, "ball"), Is.Not.SameAs(made[0]), "per world (design 1.5)");
        }

        [Test]
        public void BallGroundOnPathAndBallGraze()
        {
            DataNode ground = Golden["ballGroundOnPath"];
            for (int i = 0; i < ground.Count; i++)
                OptExact(Physics.Artillery.BallGroundOnPath(null, Vec(ground[i]["from"]), Vec(ground[i]["to"])), ground[i]["out"], "ballGroundOnPath " + i);
            DataNode grazes = Golden["ballGraze"];
            for (int i = 0; i < grazes.Count; i++)
            {
                DataNode c = grazes[i];
                var ball = new GunBall { V = Vec(c["v"]), X = new double[] { 0, 0, 0 }, Done = false };
                double[] at = { 3, 0.02, -1 };
                Physics.Artillery.BallGraze(T, ball, at, null);
                string where = "ballGraze " + i;
                Assert.That(ball.Done, Is.EqualTo(c["done"].Bool()), where + ".done");
                Exact(ball.V, c["vAfter"], where + ".v");
                Exact(ball.X, c["x"], where + ".x");
                Assert.That(ReferenceEquals(ball.X, at), Is.EqualTo(c["sameAt"].Bool()), where + ": x is `at` itself");
            }
        }

        // ---- tableduel.js --------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TableOnLargeBattleOfAndFullCircle()
        {
            DataNode on = Golden["tableOn"];
            for (int i = 0; i < on.Count; i++)
            {
                bool enabled = on[i]["enabled"].Bool();
                var world = new World(WithTableDuel(table => table.Enabled = enabled)) { LargeBattle = OptBool(on[i]["largeBattle"]) };
                Assert.That(TableDuelFns.TableOn(world), Is.EqualTo(on[i]["out"].Bool()), "tableOn " + i);
            }
            Assert.That(T.Config.TableDuel.Enabled, Is.False, "the loaded table untouched by a Clone's switch");
            DataNode large = Golden["largeBattleOf"];
            for (int i = 0; i < large.Count; i++)
            {
                var world = new World(T) { Fighters = new List<Fighter>(new Fighter[large[i]["length"].Int()]) };
                Assert.That(TableDuelFns.LargeBattleOf(world), Is.EqualTo(large[i]["out"].Bool()), "largeBattleOf " + i);
            }
            FullCircle circle = TableDuelFns.FullCircleOf(new World(T));
            Exact(circle.Far, Golden["fullCircle"]["far"], "fullCircle.far");
            Exact(circle.InFull, Golden["fullCircle"]["inFull"], "fullCircle.inFull");
            Exact(circle.Watch, Golden["fullCircle"]["watch"], "fullCircle.watch");
        }

        [Test]
        public void WatchPlaceTableEligibleAndGhostable()
        {
            DataNode watch = Golden["watchPlace"];
            for (int i = 0; i < watch.Count; i++)
            {
                DataNode c = watch[i];
                var world = new World(T) { Perceiver = OptD(c["perceiver"]), Fighters = FightersFrom(c["fighters"]), LargeBattle = OptBool(c["largeBattle"]) };
                double[] got = TableDuelFns.WatchPlace(world);
                if (c["out"].IsNull) Assert.That(got, Is.Null, "watchPlace " + i);
                else Exact(got, c["out"], "watchPlace " + i);
            }
            DataNode eligible = Golden["tableEligible"];
            for (int i = 0; i < eligible.Count; i++)
            {
                DataNode c = eligible[i];
                var world = new World(T) { Perceiver = OptD(c["perceiver"]), Fighters = FightersFrom(c["fighters"]) };
                string where = "case " + i + " (" + string.Join(",", KeysOf(c["change"])) + ")";
                Assert.That(TableDuelFns.TableEligible(world, world.Fighters[1]), Is.EqualTo(c["eligible"].Bool()), "tableEligible " + where);
                Assert.That(TableDuelFns.Ghostable(world, world.Fighters[1]), Is.EqualTo(c["ghostable"].Bool()), "ghostable " + where);
            }
        }

        private static List<string> KeysOf(DataNode n)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in n.Members) keys.Add(member.Key);
            return keys;
        }

        [Test]
        public void GhostStillOffItsBeat()
        {
            DataNode cases = Golden["ghostStill"];
            for (int i = 0; i < cases.Count; i++)
            {
                double? steps = OptD(cases[i]["steps"]);
                var world = new World(T) { Steps = steps == null ? (int?)null : (int)steps.Value, Fighters = new List<Fighter>() };
                // (Off the beat the source returns `fighter.unperceived` itself, undefined where unset; its caller, ai.js:1034, reads its truth: C#'s bool.)
                DataNode want = cases[i]["out"];
                Assert.That(TableDuelFns.GhostStill(world, FighterFrom(cases[i]["fighter"])), Is.EqualTo(!IsUndefined(want) && want.Bool()), "ghostStill " + i);
            }
        }

        [Test]
        public void KeepTableShortOfItsRecheck()
        {
            DataNode cases = Golden["keepTable"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string where = "keepTable " + c["name"].Text();
                DataNode before = c["before"];
                var world = new World(T) { Time = D(before["time"]), Fighters = FightersFrom(before["fighters"]), Rng = new Rng((uint)c["seed"].Int()) };
                if (!IsUndefined(before["tableDowned"]))
                {
                    world.TableDowned = new OrderedMap<string, double>(jsObjectKeys: true);
                    foreach (KeyValuePair<string, DataNode> member in before["tableDowned"].Members) world.TableDowned[member.Key] = D(member.Value);
                }
                Fighter a = world.Fighters[0];
                Fighter b = world.Fighters[1];
                var struck = new List<string>();
                bool got = TableDuelFns.KeepTable(world, a, D(c["dt"]), (loser, seconds, winner) =>
                    struck.Add(loser.Id + " " + SimFiles.Canonical(seconds) + " " + winner.Id));
                Assert.That(got, Is.EqualTo(c["out"].Bool()), where);
                var expected = new List<string>();
                for (int k = 0; k < c["struck"].Count; k++) expected.Add(c["struck"][k][0].Int() + " " + SimFiles.Bits(c["struck"][k][1]) + " " + c["struck"][k][2].Int());
                Assert.That(struck, Is.EqualTo(expected), where + ": strike(loser, collapse, winner)");
                ManAfter(a, c["a"], where + " a");
                ManAfter(b, c["b"], where + " b");
                if (IsUndefined(c["tableDowned"])) Assert.That(world.TableDowned, Is.Null, where + ".tableDowned");
                else SameObject(world.TableDowned, c["tableDowned"], where + ".tableDowned");
                Assert.That((double)world.Rng.State, Is.EqualTo(c["rng"].Number()), where + ": the draws");
            }
        }

        /// <summary>The tableDowned object's entries, in its keys' order.</summary>
        private static void SameObject(OrderedMap<string, double> map, DataNode expected, string where)
        {
            var keys = KeysOf(expected);
            Assert.That(map.Count, Is.EqualTo(keys.Count), where + ": keys");
            int i = 0;
            foreach (KeyValuePair<string, double> entry in map)
            {
                Assert.That(entry.Key, Is.EqualTo(keys[i]), where + ": keys, in order");
                Exact(entry.Value, expected[keys[i]], where + "." + entry.Key);
                i++;
            }
        }

        private static void ManAfter(Fighter f, DataNode e, string where)
        {
            Exact(f.Move, e["move"], where + ".move");
            OptBool(f.Running, e["running"], where + ".running");
            // (keepTable writes `goTo = undefined`; the census' GoTo, one nullable field, holds it as null: the JS's undefined is C#'s null here.)
            if (IsNullish(e["goTo"])) Assert.That(f.GoTo, Is.Null, where + ".goTo");
            else Exact(f.GoTo, e["goTo"], where + ".goTo");
            OptExact(f.Focus, e["focus"], where + ".focus");
            OptBool(f.FaceFoe, e["faceFoe"], where + ".faceFoe");
            // (leaveTable writes `tableDuel = undefined`: null here, as above.)
            if (IsNullish(e["tableDuel"])) Assert.That(f.TableDuel, Is.Null, where + ".tableDuel");
            else
            {
                Exact(f.TableDuel.Foe, e["tableDuel"]["foe"], where + ".tableDuel.foe");
                Exact(f.TableDuel.Since, e["tableDuel"]["since"], where + ".tableDuel.since");
                Exact(f.TableDuel.CheckAt, e["tableDuel"]["checkAt"], where + ".tableDuel.checkAt");
            }
            OptBool(f.TableStruck, e["tableStruck"], where + ".tableStruck");
        }

        [Test]
        public void JoinTableShortOfGhostNow()
        {
            DataNode cases = Golden["joinTable"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string where = "joinTable " + c["name"].Text();
                var world = new World(T) { Time = 3, Fighters = FightersFrom(c["fighters"]) };
                Fighter a = world.Fighters[0];
                TableDuel before = a.TableDuel;
                TableDuelFns.JoinTable(world, a);
                OptExact(a.Focus, c["focus"], where + ".focus");
                Assert.That(ReferenceEquals(a.TableDuel, before), Is.EqualTo(c["same"].Bool()), where + ": tableDuel untouched");
                if (IsNullish(c["tableDuel"])) Assert.That(a.TableDuel, Is.Null, where + ".tableDuel");
                else Exact(a.TableDuel.Foe, c["tableDuel"]["foe"], where + ".tableDuel.foe");
            }
        }

        private sealed class View : IPerceptionView
        {
            public double[] At { get; set; }
            public double[] Eye { get; set; }
            public OrderedSet<double> Engaged { get; set; }
        }

        private static OrderedSet<double> SetOf(DataNode n)
        {
            if (n.IsNull) return null;
            var set = new OrderedSet<double>();
            for (int i = 0; i < n.Count; i++) set.Add(n[i].Number());
            return set;
        }

        [Test]
        public void KeptInFull()
        {
            DataNode g = Golden["keptInFull"];
            DataNode cases = g["cases"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                double inFull = c["inFull"].Number();
                var world = new World(WithTableDuel(table => table.InFull = inFull)) { Fighters = FightersFrom(g["fighters"]), InFull = SetOf(c["before"]) };
                var view = new View { At = Vec(c["at"]), Eye = Vec(c["eye"]), Engaged = SetOf(c["engaged"]) };
                int mod = c["perceivedMod"].Int();
                OrderedSet<double> kept = TableDuelFns.KeptInFull(world, view, fighter => fighter.Id % mod != 0 || mod == 1);
                var got = new List<double>();
                foreach (double id in kept) got.Add(id);
                var expected = new List<double>();
                for (int k = 0; k < c["out"].Count; k++) expected.Add(c["out"][k].Number());
                Assert.That(got, Is.EqualTo(expected), "keptInFull " + i + ": the ids, in the Set's order");
                Assert.That(ReferenceEquals(world.InFull, kept), Is.EqualTo(c["same"].Bool()), "keptInFull " + i + ": world.inFull is the Set returned");
            }
        }

        [Test]
        public void FightingStrengthKeptForHisStyle()
        {
            var man = new Fighter { Style = "zweihander", TableStrength = new TableStrength { Style = "zweihander", Value = 140 } };
            Exact(TableDuelFns.FightingStrength(new World(T), man), Golden["fightingStrength"]["kept"], "fightingStrength");
        }
    }
}
