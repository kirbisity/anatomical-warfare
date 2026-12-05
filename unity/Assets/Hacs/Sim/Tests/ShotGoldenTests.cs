using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The shot modules (C7.5c) against the JS (Tools~/golden/shot.mjs -> Tests/Golden/shot.json), EXACT (float64 bits; strings, booleans,
    /// key lists and lengths equal): the module tables written out by hand in Physics/ShotTables.cs, leaf by leaf in the source's key order
    /// (a JS-shaped view of them walked as the JS walks the modules); and the functions that need no world, over the tables' every entry
    /// they apply to and the edges: passWeight, passFalloff, flinchShare, painShare, missileOf, reloadKind, loadStop, reloadProps,
    /// arrowProjectile (one object for each speed, mass and kind), heldOver, gunFlight, spentShot, carriedThrowable, carriedPistol,
    /// lobVelocity, byDistance. Exact but where the number went through a transcendental that is System.Math's and not V8's (JsMath: the
    /// known last-ulp gap, e.g. Math.Pow(0.33364675589837134, 0.25) is 3fe852095f729ad7 against V8's ...ad6): passWeight's `** power`,
    /// heldOver's tan and the holdover's flight, gunFlight's drag, lobVelocity's cos, sin and tan, at 1e-12 relative (counted: how many
    /// are bit-identical all the same).
    /// </summary>
    public class ShotGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("shot");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        /// <summary>A number through a transcendental: its bits, or within 1e-12 relative of them (NaN with NaN, an infinity with itself).</summary>
        private sealed class Near
        {
            public int Identical, Within;

            public void Check(double actual, DataNode expected, string where)
            {
                double want = SimFiles.Double(expected);
                if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { Identical++; return; }
                bool close = !double.IsNaN(want) && !double.IsInfinity(want) && Math.Abs(actual - want) <= 1e-12 * Js.Max(Math.Abs(actual), Math.Abs(want));
                Assert.That(close, Is.True, where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text() + " (1e-12 relative)");
                Within++;
            }

            public void Vector(double[] actual, DataNode expected, string where)
            {
                Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
                for (int i = 0; i < actual.Length; i++) Check(actual[i], expected[i], where + "[" + i + "]");
            }

            public void Report(string group) => TestContext.Progress.WriteLine(group + ": " + Identical + " bit-identical, " + Within + " within 1e-12 relative");
        }

        private static bool IsUndefined(DataNode node) => node.IsString && node.Text() == "u";

        /// <summary>A number or undefined ('u': NaN, as the port holds an undefined number) or null.</summary>
        private static void ExactOrUndefined(double actual, DataNode expected, string where)
        {
            if (IsUndefined(expected)) Assert.That(double.IsNaN(actual), Is.True, where + ": undefined, as NaN");
            else Exact(actual, expected, where);
        }

        private static void ExactVector(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static double? NumOrUndefined(DataNode node) => IsUndefined(node) ? (double?)null : Num(node);

        private static double[] Vector(DataNode node)
        {
            var v = new double[node.Count];
            for (int i = 0; i < v.Length; i++) v[i] = Num(node[i]);
            return v;
        }

        // ---- the tables: a view of ShotTables in the source's shape, walked as shot.mjs walks the modules -------------------------------------------

        private static OrderedMap<string, object> Obj(params (string Key, object Value)[] entries)
        {
            var map = new OrderedMap<string, object>();
            for (int i = 0; i < entries.Length; i++) map[entries[i].Key] = entries[i].Value;
            return map;
        }

        private static object[] Stops(LoadStop[] stops)
        {
            var list = new object[stops.Length];
            for (int i = 0; i < stops.Length; i++) list[i] = stops[i].Gun != null ? Obj(("at", stops[i].At), ("gun", stops[i].Gun)) : Obj(("at", stops[i].At), ("body", stops[i].Body));
            return list;
        }

        private static List<(string Name, object Value)> TablesView()
        {
            ShotTables s = T.Shot;
            VolleyShockTable v = s.VolleyShock;
            NearMissTable n = s.NearMiss;
            MissileHitTable m = s.MissileHit;
            CoverTable c = s.Cover;
            LongGunTable g = s.LongGun;
            CylinderLoadTable y = s.CylinderLoad;
            StagedLoad mag = s.MagazineChange;
            StagedLoad tube = s.TubeLoad;
            var marks = new object[c.MarkParts.Length];
            for (int i = 0; i < marks.Length; i++) marks[i] = new object[] { c.MarkParts[i], c.MarkUps[i] };
            var wholeBody = new object[s.WholeBody.Count];
            for (int i = 0; i < wholeBody.Length; i++) wholeBody[i] = s.WholeBody[i];
            var throwKeys = new object[ThrowableFns.ThrowKeyCount];
            for (int i = 0; i < throwKeys.Length; i++)
                throwKeys[i] = Obj(("at", ThrowableFns.ThrowKeyAt(T.Weapons.Throw, i)), ("hand", s.ThrowHands[i]), ("twist", s.ThrowTwists[i]), ("lean", s.ThrowLeans[i]));
            return new List<(string, object)>
            {
                ("VOLLEY_SHOCK", Obj(("on", v.On), ("halfLife", v.HalfLife), ("scale", v.Scale), ("hit", v.Hit), ("near", v.Near), ("within", v.Within), ("attack", v.Attack), ("guard", v.Guard), ("give", v.Give), ("fear", v.Fear))),
                ("NEAR_MISS", Obj(("on", n.On), ("sound", n.Sound), ("ballFrom", n.BallFrom), ("crack", n.Crack),
                    ("heft", Obj(("reference", n.Heft.Reference), ("power", n.Heft.Power), ("least", n.Heft.Least), ("most", n.Heft.Most))),
                    ("core", n.Core), ("reach", n.Reach), ("halfLife", n.HalfLife), ("scale", n.Scale), ("most", n.Most), ("least", n.Least),
                    ("steady", Obj(("skill", n.Steady.Skill), ("discipline", n.Steady.Discipline), ("courage", n.Steady.Courage), ("adrenaline", n.Steady.Adrenaline), ("running", n.Steady.Running), ("fear", n.Steady.Fear))),
                    ("halt", n.Halt), ("defend", n.Defend), ("spread", n.Spread), ("pose", Obj(("dip", n.Pose.Dip), ("lean", n.Pose.Lean))))),
                ("MISSILE_HIT", Obj(("on", m.On), ("most", m.Most), ("full", m.Full), ("power", m.Power), ("spared", m.Spared), ("steadied", m.Steadied), ("guard", Obj(("from", m.GuardFrom), ("full", m.GuardFull))))),
                ("COVER", Obj(("materials", Obj(("earth", Obj(("stress", c.StressOf("earth")))), ("masonry", Obj(("stress", c.StressOf("masonry")))))),
                    ("arrowArea", c.ArrowArea), ("ballArea", c.BallArea), ("marks", marks), ("shooterUp", c.ShooterUp), ("shooterOut", c.ShooterOut), ("near", c.Near), ("sight", c.Sight), ("every", c.Every))),
                ("SUPPORT_GRIP", s.SupportGrip),
                ("SADDLE_SPREAD", Obj(("stand", ShotTables.SaddleSpread("stand").Value), ("walk", ShotTables.SaddleSpread("walk").Value), ("trot", ShotTables.SaddleSpread("trot").Value), ("canter", ShotTables.SaddleSpread("canter").Value), ("gallop", ShotTables.SaddleSpread("gallop").Value))),
                ("LONG_GUN", Obj(("handOut", g.HandOut), ("cheekRise", g.CheekRise), ("reloadHand", g.ReloadHand), ("ramFrom", g.RamFrom), ("ramStroke", g.RamStroke), ("ramPerSecond", g.RamPerSecond), ("spanHand", g.SpanHand), ("spanDir", g.SpanDir), ("spanFrom", g.SpanFrom), ("spanStroke", g.SpanStroke), ("pistolReloadHand", g.PistolReloadHand))),
                ("CYLINDER_LOAD", Obj(("hand", y.Hand), ("dir", y.Dir), ("pouch", y.Pouch), ("mouth", y.Mouth), ("rammer", y.Rammer), ("phases", y.Phases))),
                ("MAGAZINE_CHANGE", Obj(("hand", mag.Hand), ("dir", mag.Dir), ("pouch", mag.Pouch), ("drop", mag.Drop), ("take", mag.Take), ("seat", mag.Seat), ("stops", Stops(mag.Stops)))),
                ("TUBE_LOAD", Obj(("hand", tube.Hand), ("dir", tube.Dir), ("pouch", tube.Pouch), ("pushed", tube.Pushed), ("stops", Stops(tube.Stops)))),
                ("FAR_OFF_LINE", s.FarOffLine),
                ("NEAR_OFF_LINE", s.NearOffLine),
                ("ARROW_PATH", Obj(("step", s.ArrowPathStep))),
                ("FIRE_LANE", Obj(("sway", s.FireLane.Sway), ("deviations", s.FireLane.Deviations), ("beyond", s.FireLane.Beyond))),
                ("BULLET_JOINT", Obj(("UpperArm", ShotTables.BulletJoint("UpperArm")), ("Forearm", ShotTables.BulletJoint("Forearm")), ("Thigh", ShotTables.BulletJoint("Thigh")), ("Shank", ShotTables.BulletJoint("Shank")))),
                ("CATCHES", null), // a Set: its members asked of ShotTables.NetCatches
                ("WHOLE_BODY", wholeBody),
                ("THROW_KEYS", throwKeys),
                ("DRAWN_FROM", s.DrawnFrom),
                ("POINTED", s.Pointed),
            };
        }

        private static void Walk(string path, object value, List<(string Path, string Kind, object Value)> into)
        {
            switch (value)
            {
                case OrderedMap<string, object> map:
                    var keys = new List<string>();
                    foreach (KeyValuePair<string, object> entry in map) keys.Add(entry.Key); // js-for-of
                    into.Add((path, "keys", keys));
                    foreach (KeyValuePair<string, object> entry in map) Walk(path + "." + entry.Key, entry.Value, into); // js-for-of
                    return;
                case double[] numbers:
                    into.Add((path, "length", numbers.Length));
                    for (int i = 0; i < numbers.Length; i++) Walk(path + "[" + i + "]", numbers[i], into);
                    return;
                case object[] list:
                    into.Add((path, "length", list.Length));
                    for (int i = 0; i < list.Length; i++) Walk(path + "[" + i + "]", list[i], into);
                    return;
                case double number: into.Add((path, "n", number)); return;
                case string text: into.Add((path, "s", text)); return;
                case bool flag: into.Add((path, "b", flag)); return;
                case null: into.Add((path, "set", null)); return;
                default: throw new ArgumentException(path + ": " + value.GetType().Name);
            }
        }

        [Test]
        public void TheModuleTablesAreTheSourcesLeafByLeaf()
        {
            var view = new List<(string Path, string Kind, object Value)>();
            List<(string Name, object Value)> roots = TablesView();
            for (int i = 0; i < roots.Count; i++) Walk(roots[i].Name, roots[i].Value, view);
            DataNode expected = Golden["tables"];
            Assert.That(view.Count, Is.EqualTo(expected.Count), "leaves");
            for (int i = 0; i < expected.Count; i++)
            {
                DataNode e = expected[i];
                string path = e[0].Text();
                Assert.That(view[i].Path, Is.EqualTo(path), "the walk's order at entry " + i);
                Assert.That(view[i].Kind, Is.EqualTo(e[1].Text()), path + ": its kind");
                switch (view[i].Kind)
                {
                    case "n": Exact((double)view[i].Value, e[2], path); break;
                    case "s": Assert.That((string)view[i].Value, Is.EqualTo(e[2].Text()), path); break;
                    case "b": Assert.That((bool)view[i].Value, Is.EqualTo(e[2].Bool()), path); break;
                    case "length": Assert.That((int)view[i].Value, Is.EqualTo(e[2].Int()), path + ".length"); break;
                    case "keys":
                        var keys = (List<string>)view[i].Value;
                        Assert.That(keys.Count, Is.EqualTo(e[2].Count), path + ": its keys");
                        for (int k = 0; k < keys.Count; k++) Assert.That(keys[k], Is.EqualTo(e[2][k].Text()), path + ": key " + k);
                        break;
                    case "set":
                        // CATCHES: each member caught, and no other part of the body's (the capsules' keys) or edge.
                        var members = new OrderedSet<string>();
                        for (int k = 0; k < e[2].Count; k++) members.Add(e[2][k].Text());
                        foreach (string member in members) Assert.That(ShotTables.NetCatches(member), Is.True, path + " has " + member); // js-for-of
                        foreach (string other in new[] { "lThigh", "rThigh", "lShin", "rShin", "lFoot", "rFoot", "pelvis", "neck", "lHand", "rHand", "", "Head" }) // js-for-of
                            Assert.That(ShotTables.NetCatches(other), Is.EqualTo(members.Contains(other)), path + " and " + other);
                        break;
                }
            }
            // COVER.marks' particles: the parts named, as P has them.
            Assert.That(T.Shot.Cover.MarkParticles, Is.EqualTo(new[] { P.Head, P.Neck, P.Pelvis }));
        }

        // ---- suppression.js, whip.js, cover.js ---------------------------------------------------------------------------------------------------------

        [Test]
        public void PassWeight()
        {
            DataNode rows = Golden["passWeight"];
            var near = new Near();
            for (int i = 0; i < rows.Count; i++)
                near.Check(Suppression.PassWeight(T, Num(rows[i][0]), Num(rows[i][1])), rows[i][2], "passWeight[" + i + "](" + rows[i][0].Text() + ", " + rows[i][1].Text() + ")");
            near.Report("passWeight");
        }

        [Test]
        public void PassFalloff()
        {
            DataNode rows = Golden["passFalloff"];
            for (int i = 0; i < rows.Count; i++) Exact(Suppression.PassFalloff(T, Num(rows[i][0])), rows[i][1], "passFalloff(" + rows[i][0].Text() + ")");
        }

        [Test]
        public void FlinchShare()
        {
            DataNode rows = Golden["flinchShare"];
            for (int i = 0; i < rows.Count; i++)
            {
                var fighter = new Fighter { Flinch = NumOrUndefined(rows[i][0]), FlinchFor = NumOrUndefined(rows[i][1]) };
                Exact(Suppression.FlinchShare(fighter), rows[i][2], "flinchShare[" + i + "]");
            }
        }

        [Test]
        public void PainShare()
        {
            DataNode rows = Golden["painShare"];
            for (int i = 0; i < rows.Count; i++)
            {
                JsValue pain = JsValue.Undefined;
                if (!IsUndefined(rows[i][0]))
                {
                    var record = new OrderedMap<string, JsValue>();
                    record["t"] = JsValue.Of(Num(rows[i][0]));
                    pain = JsValue.OfObject(record);
                }
                Exact(Whip.PainShare(T, new Fighter { Pain = pain }), rows[i][1], "painShare[" + i + "]");
            }
        }

        [Test]
        public void MissileOf()
        {
            DataNode rows = Golden["missileOf"];
            for (int i = 0; i < rows.Count; i++)
            {
                WeaponSpec spec = rows[i][0].IsNull ? null : T.Weapons.Weapons[rows[i][0].Text()];
                ScreenMissile missile = CoverFns.MissileOf(T, spec, Num(rows[i][1]));
                string where = "missileOf[" + i + "] " + (spec == null ? "null" : rows[i][0].Text());
                Exact(missile.Area, rows[i][2], where + ".area");
                Exact(missile.Joules, rows[i][3], where + ".joules");
            }
        }

        // ---- ranged.js ----------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void ReloadKind()
        {
            DataNode rows = Golden["reloadKind"];
            for (int i = 0; i < rows.Count; i++)
            {
                WeaponShot shot = rows[i][0].IsNull ? null : T.Weapons.Weapons[rows[i][0].Text()].Shot;
                string expected = rows[i][1].IsNull ? null : rows[i][1].Text();
                Assert.That(Ranged.ReloadKind(shot), Is.EqualTo(expected), "reloadKind " + (rows[i][0].IsNull ? "undefined" : rows[i][0].Text()));
            }
        }

        [Test]
        public void LoadStop()
        {
            DataNode rows = Golden["loadStop"];
            for (int i = 0; i < rows.Count; i++)
            {
                StagedLoad load = rows[i][0].Text() == "MAGAZINE_CHANGE" ? T.Shot.MagazineChange : T.Shot.TubeLoad;
                double H = Num(rows[i][1]);
                double[] hand = { load.Hand[0] * H, load.Hand[1] * H, load.Hand[2] * H };
                ExactVector(Ranged.LoadStop(load, Num(rows[i][3]), hand, load.Dir, Num(rows[i][2]), H), rows[i][4], "loadStop[" + i + "] " + rows[i][0].Text() + " phase " + rows[i][3].Text());
            }
        }

        [Test]
        public void ReloadProps()
        {
            DataNode rows = Golden["reloadProps"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "reloadProps[" + i + "] " + row[0].Text();
                var fighter = new Fighter { Reloading = row[1].Bool() };
                var weapon = new Weapon { Spec = T.Weapons.Weapons[row[0].Text()], Loaded = row[2].Bool(), Reloaded = Num(row[3]) };
                ReloadPropsResult result = Ranged.ReloadProps(T, fighter, weapon);
                if (row[4].IsNull)
                {
                    Assert.That(result, Is.Null, where);
                    continue;
                }
                Assert.That(result, Is.Not.Null, where);
                Assert.That(result.Kind, Is.EqualTo(row[4][0].Text()), where + ".kind");
                Exact(result.Phase, row[4][1], where + ".phase");
                Assert.That(result.OnGun, Is.EqualTo(row[4][2].Bool()), where + ".onGun");
                Assert.That(result.InHand, Is.EqualTo(row[4][3].Bool()), where + ".inHand");
                if (row[4][4].IsNull) Assert.That(result.DropAge, Is.Null, where + ".dropAge");
                else Exact(result.DropAge.Value, row[4][4], where + ".dropAge");
            }
        }

        [Test]
        public void ArrowProjectileOneObjectForEachSpeedMassAndKind()
        {
            DataNode rows = Golden["arrowProjectile"];
            var memo = new ShotMemo();
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                WeaponSpec spec = T.Weapons.Weapons[row[1].Text()];
                bool bolt = row[0].Text() == "bolt";
                ArrowProjectile first = bolt ? Ranged.ArrowProjectileOf(T, memo, null, spec.Shot) : Ranged.ArrowProjectileOf(T, memo, spec);
                ArrowProjectile again = bolt ? Ranged.ArrowProjectileOf(T, memo, null, spec.Shot) : Ranged.ArrowProjectileOf(T, memo, spec);
                string where = "arrowProjectile " + row[0].Text() + " " + row[1].Text();
                Exact(first.Kg, row[2], where + ".kg");
                Exact(first.Velocity, row[3], where + ".velocity");
                Exact(first.Curve, row[4], where + ".curve");
                Exact(first.Calibre, row[5], where + ".calibre");
                Assert.That(ReferenceEquals(first, again), Is.EqualTo(row[6].Bool()), where + ": asked again, the same object");
            }
        }

        private static Projectile Flown(ShotMemo memo, DataNode kind) => Ranged.TableProjectile(T, memo, kind.IsNull ? null : T.Weapons.Weapons[kind.Text()].Shot);

        [Test]
        public void HeldOver()
        {
            DataNode rows = Golden["heldOver"];
            var memo = new ShotMemo();
            var near = new Near();
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                near.Vector(Ranged.HeldOver(T, Vector(row[1]), Flown(memo, row[0]), Num(row[2])), row[3], "heldOver[" + i + "] " + (row[0].IsNull ? "GUN" : row[0].Text()) + " at " + row[2].Text());
            }
            near.Report("heldOver");
        }

        [Test]
        public void GunFlight()
        {
            DataNode rows = Golden["gunFlight"];
            var memo = new ShotMemo();
            var near = new Near();
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                Arena arena = row[1].IsNull ? null : new Arena { HalfX = Num(row[1][0]), HalfZ = Num(row[1][1]) };
                List<FlightChord> chords = Ranged.GunFlight(T, arena, Flown(memo, row[0]), Vector(row[2]), Vector(row[3]));
                string where = "gunFlight[" + i + "] " + (row[0].IsNull ? "GUN" : row[0].Text());
                Assert.That(chords.Count, Is.EqualTo(row[4].Count), where + ": chords");
                for (int c = 0; c < chords.Count; c++)
                {
                    DataNode e = row[4][c];
                    near.Vector(chords[c].From, e[0], where + " chord " + c + ".from");
                    near.Vector(chords[c].To, e[1], where + " chord " + c + ".to");
                    near.Vector(chords[c].Speeds, e[2], where + " chord " + c + ".speeds");
                    near.Check(chords[c].Time, e[3], where + " chord " + c + ".time");
                    near.Check(chords[c].Path, e[4], where + " chord " + c + ".path");
                }
            }
            near.Report("gunFlight");
        }

        [Test]
        public void SpentShot()
        {
            DataNode rows = Golden["spentShot"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string where = "spentShot[" + i + "] " + row[0].Text();
                SpentShot spent = Physics.SpentShot.Of(T, T.Weapons.Weapons[row[0].Text()].Shot, Num(row[1]), Num(row[2]));
                Exact(spent.Energy, row[3], where + ".energy");
                Regions(spent.Lethal, row[4], where + ".lethal");
                Regions(spent.Bleed, row[5], where + ".bleed");
                Exact(spent.Impulse.Value, row[6], where + ".impulse");
                ExactOrUndefined(spent.LimbBreak, row[7], where + ".limbBreak");
            }
        }

        private static void Regions(RegionTable table, DataNode expected, string where)
        {
            Assert.That(expected[0].Count, Is.EqualTo(3), where + ": keys");
            Assert.That(new[] { expected[0][0].Text(), expected[0][1].Text(), expected[0][2].Text() }, Is.EqualTo(new[] { "head", "torso", "limb" }), where + ": keys");
            Exact(table.Head, expected[1], where + ".head");
            Exact(table.Torso, expected[2], where + ".torso");
            Exact(table.Limb, expected[3], where + ".limb");
        }

        // ---- throwable.js, beltpistol.js ----------------------------------------------------------------------------------------------------------------

        [Test]
        public void CarriedThrowable()
        {
            DataNode rows = Golden["carriedThrowable"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                GearTraits gear = row[0].IsNull ? null : new GearTraits { Throwable = IsUndefined(row[0]) ? null : row[0].Text() };
                Throwable carried = ThrowableFns.CarriedThrowable(T, gear);
                string where = "carriedThrowable[" + i + "]";
                if (IsUndefined(row[1])) { Assert.That(carried, Is.Null, where); continue; }
                Assert.That(carried.Kind, Is.EqualTo(row[1][0].Text()), where + ".kind");
                Exact(carried.Left, row[1][1], where + ".left");
            }
        }

        [Test]
        public void CarriedPistol()
        {
            DataNode rows = Golden["carriedPistol"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                GearTraits gear = row[0].IsNull ? null : new GearTraits { Pistol = IsUndefined(row[0]) ? JsValue.Undefined : JsValue.Of(row[0].Text()) };
                JsValue carried = BeltPistolFns.CarriedPistol(T, gear);
                string where = "carriedPistol[" + i + "] " + (row[0].IsNull ? "null" : row[0].Text());
                if (IsUndefined(row[1])) { Assert.That(carried.Kind, Is.EqualTo(JsKind.Undefined), where); continue; }
                var record = (OrderedMap<string, JsValue>)carried.Object;
                Assert.That(record.Count, Is.EqualTo(2), where + ": { kind, left }");
                Assert.That(record["kind"].Text, Is.EqualTo(row[1][0].Text()), where + ".kind");
                Exact(record["left"].Number, row[1][1], where + ".left");
            }
        }

        [Test]
        public void LobVelocity()
        {
            DataNode rows = Golden["lobVelocity"];
            var near = new Near();
            for (int i = 0; i < rows.Count; i++) near.Vector(ThrowableFns.LobVelocity(T, Vector(rows[i][0]), Vector(rows[i][1])), rows[i][2], "lobVelocity[" + i + "]");
            near.Report("lobVelocity");
        }

        [Test]
        public void ByDistance()
        {
            DataNode rows = Golden["byDistance"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode table = rows[i][0];
                var list = new double[table.Count][];
                for (int r = 0; r < list.Length; r++) list[r] = Vector(table[r]);
                Exact(ThrowableFns.ByDistance(list, Num(rows[i][1])), rows[i][2], "byDistance[" + i + "](" + rows[i][1].Text() + ")");
            }
        }

        /// <summary>The flash's own rows are the table's (the golden's first rows are THROWABLES' flash.stun, read by the JS).</summary>
        [Test]
        public void TheFlashRowsAreTheTables()
        {
            DataNode first = Golden["byDistance"][0][0];
            double[][] stun = null;
            TableMap<ThrowableSpec> throwables = T.Weapons.Throwables;
            for (int i = 0; i < throwables.Count && stun == null; i++) if (throwables.ValueAt(i).Flash != null) stun = throwables.ValueAt(i).Flash.Stun;
            Assert.That(stun, Is.Not.Null);
            Assert.That(stun.Length, Is.EqualTo(first.Count));
            for (int r = 0; r < stun.Length; r++) ExactVector(stun[r], first[r], "flash.stun[" + r + "]");
        }
    }
}
