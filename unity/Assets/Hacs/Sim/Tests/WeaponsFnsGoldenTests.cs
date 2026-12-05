using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.WeaponsFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The functions of weapons.js and loadout.js (C6b.1) against the JS (Tools~/golden/weapons-fns.mjs -> Tests/Golden/weapons-fns.json), over
    /// every weapon and make, shield, outfit, move, style and kit they apply to, and the edges.
    /// EXACT (float64 bits; strings, booleans equal; identity by reference where the JS hands out an input's or a table's own object):
    /// cartridgeRecoil, buildOf, freeShaft, shieldReach (V8's hypot), shieldClosest / behindShield / shieldContact on a round shield,
    /// bulletRatingAt, bulletProof, bulletRegion, offHandAlong, segmentToDisc, createWeapon, handShares, pointFirst, stoppedBlunt, edgeThrough,
    /// pointWidthOf, cuttingWidth, guardTargets, contactShare, levelCut, and every loadout.js function.
    /// TOLERANT (1e-9 relative, floor 1e-12; System.Math's transcendentals need not equal V8's last bit): shieldClosest / shieldContact on a
    /// shaped shield (atan2, cos, sin), bowCast (pow ^2 on its reference arrow), bleedRate and bleedToLose (exp), shaftFlexOf (pow ^0.25), effectiveMassAt (pow ^2), harmMix,
    /// cutOfEdgeProof, edgeProofOf, pierceOfPuncture, punctureOf, pointThrough (pow), sliceGain and edgeSlide (atan, cos, sin), slerpDir
    /// (acos, sin), bladeTargets (pow, acos, sin). Each writes how many of its values came out bit-identical.
    /// </summary>
    public class WeaponsFnsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("weapons-fns");

        // ---- reading and comparing --------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public int Compared;
            public int Identical;
        }

        private static bool IsU(DataNode n) => n.IsString && n.Text() == "u";

        /// <summary>An optional argument or result: undefined ("u") and null are null.</summary>
        private static double? Opt(DataNode n) => n.IsNull || IsU(n) ? (double?)null : SimFiles.Double(n);

        /// <summary>A number argument: undefined reads as NaN in the source's arithmetic.</summary>
        private static double D(DataNode n) => IsU(n) ? double.NaN : SimFiles.Double(n);

        private static string Str(DataNode n) => n.IsNull || IsU(n) ? null : n.Text();

        private static double[] Vec(DataNode n)
        {
            if (n.IsNull || IsU(n)) return null;
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = SimFiles.Double(n[i]);
            return v;
        }

        private static string Show(double? x) => x.HasValue ? Js.ToFixed(x.Value, 17) : "null";

        private static void Exact(double? actual, DataNode expected, string where)
        {
            if (expected.IsNull || IsU(expected))
            {
                Assert.That(actual, Is.Null, where + ": " + Show(actual) + " vs " + (expected.IsNull ? "null" : "undefined"));
                return;
            }
            Assert.That(actual.HasValue, Is.True, where + ": null vs " + expected.Text());
            Assert.That(SimFiles.Canonical(actual.Value), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Show(actual) + " vs " + expected.Text());
        }

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            if (expected.IsNull || IsU(expected)) { Assert.That(actual, Is.Null, where); return; }
            Assert.That(actual, Is.Not.Null, where);
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        private static void Close(double? actual, DataNode expected, string where, Tally tally)
        {
            if (expected.IsNull || IsU(expected)) { Exact(actual, expected, where); return; }
            Assert.That(actual.HasValue, Is.True, where + ": null vs " + expected.Text());
            double want = SimFiles.Double(expected);
            double got = actual.Value;
            tally.Compared++;
            if (SimFiles.Canonical(got) == SimFiles.Canonical(want)) { tally.Identical++; return; }
            if (double.IsNaN(got) || double.IsNaN(want) || double.IsInfinity(got) || double.IsInfinity(want))
            {
                Assert.Fail(where + ": " + Show(got) + " vs " + expected.Text());
                return;
            }
            double scale = Math.Max(Math.Abs(got), Math.Abs(want));
            Assert.That(Math.Abs(got - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Show(got) + " vs " + expected.Text());
        }

        private static void Close(double[] actual, DataNode expected, string where, Tally tally)
        {
            if (expected.IsNull || IsU(expected)) { Assert.That(actual, Is.Null, where); return; }
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Close(actual[i], expected[i], where + "[" + i + "]", tally);
        }

        private static void Keys(string[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": keys");
            for (int i = 0; i < actual.Length; i++) Assert.That(actual[i], Is.EqualTo(expected[i].Text()), where + ": key " + i);
        }

        private static void Strings(string[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Assert.That(actual[i], Is.EqualTo(Str(expected[i])), where + "[" + i + "]");
        }

        private static void Report(string group, Tally tally) =>
            TestContext.Out.WriteLine(group + ": " + tally.Compared + " values at 1e-9, " + tally.Identical + " bit-identical");

        private static DataNode Group(string name) => Golden[name];

        // ---- the module's private tables the port spells out ----------------------------------------------------------------------------------

        [Test]
        public void PrivateTablesAreTheSourcesShaftFlexNoBuildDrawnStyle()
        {
            DataNode c = Group("constants");
            Exact(Weapons.ShaftFlexPulse, c["shaftFlex"]["pulse"], "SHAFT_FLEX.pulse");
            Exact(Weapons.ShaftFlexDefaultSeconds, c["shaftFlex"]["defaultSeconds"], "SHAFT_FLEX.defaultSeconds");
            Keys(new[] { "pulse", "defaultSeconds" }, c["shaftFlex"]["keys"], "SHAFT_FLEX");
            Build none = new WeaponsMemo().NoBuild;
            Keys(new[] { "edge", "blade", "shaft", "shaftRadius", "langets", "section" }, c["noBuild"]["keys"], "NO_BUILD");
            Assert.That(none.Edge, Is.EqualTo(Str(c["noBuild"]["edge"])));
            Assert.That(none.Blade, Is.EqualTo(Str(c["noBuild"]["blade"])));
            Assert.That(none.Shaft, Is.EqualTo(Str(c["noBuild"]["shaft"])));
            Exact(none.ShaftRadius, c["noBuild"]["shaftRadius"], "NO_BUILD.shaftRadius");
            Exact(none.Langets, c["noBuild"]["langets"], "NO_BUILD.langets");
            Assert.That(none.Section.Kind, Is.EqualTo(JsKind.Null), "NO_BUILD.section");
            Assert.That(c["noBuild"]["section"].IsNull, Is.True);
            DataNode drawn = c["drawnStyle"];
            string[] keys = Loadout.DrawnStyleKeys();
            Assert.That(keys.Length, Is.EqualTo(drawn.Count), "DRAWN_STYLE keys");
            for (int i = 0; i < drawn.Count; i++)
            {
                Assert.That(keys[i], Is.EqualTo(drawn[i][0].Text()), "DRAWN_STYLE key " + i);
                Assert.That(Loadout.DrawnStyleOf(keys[i]), Is.EqualTo(drawn[i][1].Text()), "DRAWN_STYLE." + keys[i]);
            }
            Exact(T.Config.World.Wear.ShaftFrom, c["shaftFrom"], "WORLD.wear.shaftFrom");
            Exact(Weapons.Sqrt1Over2, c["sqrt1_2"], "Math.SQRT1_2");
        }

        // ---- weapons.js ---------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void CartridgeRecoil()
        {
            DataNode g = Group("cartridgeRecoil");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                Exact(Weapons.CartridgeRecoil(D(c["bulletKg"]), D(c["muzzle"]), D(c["chargeKg"]), Opt(c["gasSpeed"]), Opt(c["gasShare"])), c["out"], "cartridgeRecoil[" + i + "]");
            }
        }

        [Test]
        public void BowCast()
        {
            DataNode g = Group("bowCast");
            var tally = new Tally();
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "bowCast[" + i + "] " + c["spec"].Text();
                BowCastResult cast = Weapons.BowCast(T, Spec(c["spec"].Text()), IsU(c["share"]) ? 1 : D(c["share"]), Opt(c["arrowKg"]));
                DataNode o = c["out"];
                Close(cast.Stroke, o["stroke"], where + ".stroke", tally);
                Close(cast.Stored, o["stored"], where + ".stored", tally);
                Close(cast.Efficiency, o["efficiency"], where + ".efficiency", tally);
                Close(cast.Joules, o["joules"], where + ".joules", tally);
                Close(cast.Kg, o["kg"], where + ".kg", tally);
                Close(cast.Speed, o["speed"], where + ".speed", tally);
            }
            Report("bowCast", tally);
        }

        [Test]
        public void BuildOfAndFreeShaft()
        {
            DataNode g = Group("buildOf");
            // One world's memo: NO_BUILD is its one object, the same across calls (another world has its own).
            var memo = new WeaponsMemo();
            Build noBuild = memo.NoBuild;
            Assert.That(ReferenceEquals(noBuild, new WeaponsMemo().NoBuild), Is.False, "NO_BUILD is per world");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "buildOf[" + i + "] " + c["spec"].Text();
                WeaponSpec spec = Spec(c["spec"].Text());
                Build build = Weapons.BuildOf(memo, spec, D(c["shaftFrom"]));
                DataNode o = c["out"];
                Assert.That(ReferenceEquals(build, noBuild), Is.EqualTo(o["noBuild"].Bool()), where + ": NO_BUILD");
                Assert.That(ReferenceEquals(Weapons.BuildOf(memo, spec, D(c["shaftFrom"])), build), Is.EqualTo(o["noBuild"].Bool()), where + ": the same object again only for NO_BUILD");
                Assert.That(build.Edge, Is.EqualTo(Str(o["edge"])), where + ".edge");
                Assert.That(build.Blade, Is.EqualTo(Str(o["blade"])), where + ".blade");
                Assert.That(build.Shaft, Is.EqualTo(Str(o["shaft"])), where + ".shaft");
                Exact(build.ShaftRadius, o["shaftRadius"], where + ".shaftRadius");
                Exact(build.Langets, o["langets"], where + ".langets");
                DataNode section = o["section"];
                if (section.IsNull) Assert.That(build.Section.Kind, Is.EqualTo(JsKind.Null), where + ".section");
                else
                {
                    Assert.That(build.Section.Kind, Is.EqualTo(JsKind.Object), where + ".section");
                    if (section.IsString) Assert.That(build.Section.Object != null && ReferenceEquals(build.Section.Object, spec.Build.Section), Is.True, where + ".section is the spec's own");
                    else Exact((double[])build.Section.Object, section, where + ".section");
                }
            }
            g = Group("freeShaft");
            double shaftFrom = T.Config.World.Wear.ShaftFrom;
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                WeaponSpec spec = Spec(c["spec"].Text());
                Build build = Weapons.BuildOf(memo, spec, shaftFrom);
                if (!c["build"].IsString || c["build"].Text() != "world")
                    build = new Build { Edge = build.Edge, Blade = build.Blade, Shaft = build.Shaft, ShaftRadius = build.ShaftRadius, Langets = D(c["build"]), Section = build.Section };
                Exact(Weapons.FreeShaft(spec, build), c["out"], "freeShaft[" + i + "] " + c["spec"].Text());
            }
        }

        [Test]
        public void ShieldReachClosestBehindContact()
        {
            DataNode g = Group("shieldReach");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.ShieldReach(T.Weapons.Shields[g[i]["shield"].Text()]), g[i]["out"], "shieldReach." + g[i]["shield"].Text());
            g = Group("shieldGeometry");
            var tally = new Tally();
            int contacts = 0;
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string key = c["shield"].Text();
                string where = "shieldGeometry[" + i + "] " + key;
                var disc = new ShieldDisc
                {
                    Centre = Vec(c["centre"]), Normal = Vec(c["normal"]), Up = Vec(c["up"]), Across = Vec(c["across"]), Radius = Opt(c["radius"]),
                    Spec = key == "none" ? null : T.Weapons.Shields[key],
                };
                bool shaped = disc.Spec != null && !string.IsNullOrEmpty(disc.Spec.Shape);
                double[] p = Vec(c["p"]);
                double[] closest = Weapons.ShieldClosest(p, disc);
                if (shaped) Close(closest, c["closest"], where + ".closest", tally);
                else Exact(closest, c["closest"], where + ".closest");
                Assert.That(Weapons.BehindShield(p, disc), Is.EqualTo(c["behind"].Bool()), where + ".behind");
                Assert.That(Weapons.BehindShield(Vec(c["a"]), disc), Is.EqualTo(c["behindA"].Bool()), where + ".behindA");
                ShieldContactResult hit = Weapons.ShieldContact(Vec(c["a"]), Vec(c["b"]), disc, SimFiles.Double(c["r"]));
                DataNode o = c["contact"];
                if (o.IsNull) { Assert.That(hit, Is.Null, where + ".contact"); continue; }
                Assert.That(hit, Is.Not.Null, where + ".contact");
                contacts++;
                if (shaped)
                {
                    Close(hit.Depth, o["depth"], where + ".depth", tally);
                    Close(hit.Point, o["point"], where + ".point", tally);
                    Close(hit.Away, o["away"], where + ".away", tally);
                }
                else
                {
                    Exact(hit.Depth, o["depth"], where + ".depth");
                    Exact(hit.Point, o["point"], where + ".point");
                    Exact(hit.Away, o["away"], where + ".away");
                }
                Exact(hit.Along, o["along"], where + ".along");
                Exact(hit.From, o["from"], where + ".from");
                Assert.That(ReferenceEquals(hit.Away, disc.Normal), Is.EqualTo(o["awayIsNormal"].Bool()), where + ": away is the disc's normal");
                Keys(new[] { "depth", "point", "along", "from", "away" }, o["keys"], where);
            }
            Assert.That(contacts, Is.GreaterThan(100), "contacts met");
            Report("shield geometry (shaped)", tally);
        }

        [Test]
        public void BleedingAndBullets()
        {
            var tally = new Tally();
            DataNode g = Group("bleedRate");
            for (int i = 0; i < g.Count; i++)
                Close(Weapons.BleedRate(T, g[i]["kind"].Text(), D(g[i]["joules"]), g[i]["zone"].Text()), g[i]["out"], "bleedRate[" + i + "]", tally);
            g = Group("bleedToLose");
            for (int i = 0; i < g.Count; i++) Close(Weapons.BleedToLose(T, D(g[i]["left"]), D(g[i]["seconds"])), g[i]["out"], "bleedToLose[" + i + "]", tally);
            Report("bleedRate, bleedToLose", tally);
            g = Group("bulletRatingAt");
            for (int i = 0; i < g.Count; i++)
            {
                string key = g[i]["outfit"].Text();
                Exact(Weapons.BulletRatingAt(T, key == "u" ? null : T.Outfits.Outfits[key], g[i]["region"].Text()), g[i]["out"], "bulletRatingAt[" + i + "] " + key);
            }
            g = Group("bulletProof");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.BulletProof(T, Opt(g[i]["rating"]), Opt(g[i]["energy"])), g[i]["out"], "bulletProof[" + i + "]");
            g = Group("bulletRegion");
            for (int i = 0; i < g.Count; i++) Assert.That(Weapons.BulletRegion(Str(g[i]["key"])), Is.EqualTo(g[i]["out"].Text()), "bulletRegion[" + i + "]");
        }

        [Test]
        public void OffHandAlong()
        {
            DataNode g = Group("offHandAlong");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                Exact(Weapons.OffHandAlong(Spec(c["spec"].Text()), c["half"].Bool(), Move(c["move"].Text())), c["out"], "offHandAlong[" + i + "] " + c["spec"].Text() + " " + c["move"].Text());
            }
            g = Group("offHandAlongDefault");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.OffHandAlong(Spec(g[i]["spec"].Text())), g[i]["out"], "offHandAlong(spec) " + g[i]["spec"].Text());
        }

        [Test]
        public void SegmentToDisc()
        {
            DataNode g = Group("segmentToDisc");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "segmentToDisc[" + i + "]";
                double[] centre = Vec(c["centre"]);
                DiscNearest best = IsU(c["samples"])
                    ? Weapons.SegmentToDisc(Vec(c["a"]), Vec(c["b"]), centre, Vec(c["normal"]), SimFiles.Double(c["radius"]))
                    : Weapons.SegmentToDisc(Vec(c["a"]), Vec(c["b"]), centre, Vec(c["normal"]), SimFiles.Double(c["radius"]), SimFiles.Double(c["samples"]));
                DataNode o = c["out"];
                Exact(best.Distance, o["distance"], where + ".distance");
                Exact(best.Point, o["point"], where + ".point");
                Assert.That(ReferenceEquals(best.Point, centre), Is.EqualTo(o["pointIsCentre"].Bool()), where + ": point is the centre");
                Exact(best.Along, o["along"], where + ".along");
                Exact(best.From, o["from"], where + ".from");
                Assert.That(o["keys"].Count, Is.EqualTo(best.From == null ? 3 : 4), where + ": keys");
            }
        }

        [Test]
        public void CreateWeaponAndHandShares()
        {
            DataNode g = Group("createWeapon");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string kind = Str(c["kind"]);
                string where = "createWeapon(" + (kind ?? "undefined") + ")";
                WeaponInHand weapon = Weapons.CreateWeapon(T, kind);
                if (c["out"].IsNull) { Assert.That(weapon, Is.Null, where); continue; }
                string[] keys = CreatedKeys;
                Keys(keys, c["out"]["keys"], where);
                DataNode values = c["out"]["values"];
                for (int k = 0; k < keys.Length; k++)
                {
                    DataNode e = values[k];
                    string at = where + "." + keys[k];
                    switch (keys[k])
                    {
                        case "kind": Assert.That(weapon.Kind, Is.EqualTo(e.Text()), at); break;
                        case "spec": Assert.That(ReferenceEquals(weapon.Spec, T.Weapons.Weapons[kind]) ? "table" : "other", Is.EqualTo(e.Text()), at); break;
                        case "main": Assert.That(weapon.Main, Is.EqualTo(e.Text()), at); break;
                        case "off": Assert.That(weapon.Off, Is.EqualTo(e.Text()), at); break;
                        case "held": Assert.That(weapon.Held, Is.EqualTo(e.Bool()), at); break;
                        case "twoHanded": Assert.That(weapon.TwoHanded, Is.EqualTo(e.Bool()), at); break;
                        case "dir": Exact(weapon.Dir, e, at); break;
                        case "spin": Exact(weapon.Spin, e, at); break;
                        case "tip": Exact(weapon.Tip, e, at); break;
                        case "tipPrev": Assert.That(weapon.TipPrev.Kind, Is.EqualTo(JsKind.Null), at); Assert.That(e.IsNull, Is.True, at); break;
                        case "tipVelocity": Exact(weapon.TipVelocity, e, at); break;
                        case "strain": Exact(weapon.Strain, e, at); break;
                        case "turnPace": Exact(weapon.TurnPace, e, at); break;
                        case "loaded": Assert.That(weapon.Loaded, Is.EqualTo(e.Bool()), at); break;
                        case "reloaded": Exact(weapon.Reloaded, e, at); break;
                        case "make": Assert.That(weapon.Make, Is.Null, at); Assert.That(e.IsNull, Is.True, at); break;
                        case "lit": Assert.That(weapon.Lit, Is.EqualTo(e.Bool()), at); break;
                        default:
                            Assert.That(IsU(e), Is.True, at + ": undefined in the JS");
                            Assert.That(Undefined(weapon, keys[k]), Is.True, at + ": JsValue.Undefined");
                            break;
                    }
                }
                Assert.That(ReferenceEquals(weapon.Dir, Weapons.CreateWeapon(T, kind).Dir), Is.False, where + ": a fresh dir each time");
            }
            // WeaponInHand is E0's Weapon in waiting: the same keys first, and every field but `spec` (E1) of Weapon's type.
            var jsKeys = (JsKeysAttribute)Attribute.GetCustomAttribute(typeof(Weapon), typeof(JsKeysAttribute));
            Assert.That(jsKeys.Keys.StartsWith(string.Join(",", CreatedKeys) + ",", StringComparison.Ordinal), Is.True, "Weapon's keys begin with createWeapon's");
            System.Reflection.FieldInfo[] mine = typeof(WeaponInHand).GetFields();
            Assert.That(mine.Length, Is.EqualTo(CreatedKeys.Length), "WeaponInHand's fields");
            for (int f = 0; f < mine.Length; f++)
            {
                if (mine[f].Name == "Spec") continue;
                System.Reflection.FieldInfo theirs = typeof(Weapon).GetField(mine[f].Name);
                Assert.That(theirs, Is.Not.Null, "Weapon." + mine[f].Name);
                Assert.That(mine[f].FieldType, Is.EqualTo(theirs.FieldType), "Weapon." + mine[f].Name + "'s type");
            }
            g = Group("handShares");
            for (int i = 0; i < g.Count; i++)
            {
                HandSharesResult shares = Weapons.HandShares(Spec(g[i]["spec"].Text()));
                Keys(new[] { "main", "off" }, g[i]["keys"], "handShares");
                Exact(shares.Main, g[i]["main"], "handShares[" + i + "].main");
                Exact(shares.Off, g[i]["off"], "handShares[" + i + "].off");
            }
        }

        /// <summary>createWeapon's keys in the source's order (weapons.js:2713-2728): the first 28 of E0's Weapon [JsKeys] (checked).</summary>
        private static readonly string[] CreatedKeys =
        {
            "kind", "spec", "main", "off", "held", "twoHanded", "dir", "spin", "tip", "tipPrev", "tipVelocity", "strain", "turnPace", "loaded", "reloaded",
            "handling", "charges", "colour", "edge", "dulled", "spent", "draw", "facing", "rope", "wear", "saddled", "make", "lit",
        };

        /// <summary>A key the source sets to undefined, typed as E0's Weapon: null for a reference or nullable, JsValue.Undefined for a JsValue.</summary>
        private static bool Undefined(WeaponInHand w, string key)
        {
            switch (key)
            {
                case "handling": return w.Handling == null;
                case "charges": return w.Charges == null;
                case "colour": return w.Colour == null;
                case "edge": return w.Edge.Kind == JsKind.Undefined;
                case "dulled": return w.Dulled.Kind == JsKind.Undefined;
                case "spent": return w.Spent == null;
                case "draw": return w.Draw == null;
                case "facing": return w.Facing == null;
                case "rope": return w.Rope.Kind == JsKind.Undefined;
                case "wear": return w.Wear == null;
                case "saddled": return w.Saddled.Kind == JsKind.Undefined;
                default: return false;
            }
        }

        [Test]
        public void ShaftFlexAndEffectiveMass()
        {
            var tally = new Tally();
            var memo = new WeaponsMemo();
            DataNode g = Group("shaftFlexOf");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "shaftFlexOf " + c["spec"].Text();
                WeaponSpec spec = Spec(c["spec"].Text());
                ShaftFlexResult flex = Weapons.ShaftFlexOf(T, memo, spec);
                Keys(new[] { "reach", "wood" }, c["keys"], where);
                Close(flex.Reach, c["reach"], where + ".reach", tally);
                Close(flex.Wood, c["wood"], where + ".wood", tally);
                Assert.That(ReferenceEquals(Weapons.ShaftFlexOf(T, memo, spec), flex), Is.EqualTo(c["again"].Bool()), where + ": the memo's object again");
            }
            g = Group("effectiveMassAt");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                double armLength = IsU(c["armLength"]) ? 0.6 : D(c["armLength"]);
                double along = IsU(c["along"]) ? 0 : D(c["along"]);
                bool held = c["held"].IsBool && c["held"].Bool();
                WeaponSpec spec = Spec(c["spec"].Text());
                string where = "effectiveMassAt[" + i + "] " + c["spec"].Text();
                Close(Weapons.EffectiveMassAt(T, memo, spec, D(c["armMass"]), D(c["distance"]), armLength, along, held), c["out"], where, tally);
            }
            Report("shaftFlexOf, effectiveMassAt", tally);
        }

        [Test]
        public void PointFirstStoppedBluntHarmMix()
        {
            DataNode g = Group("pointFirst");
            for (int i = 0; i < g.Count; i++)
                Assert.That(Weapons.PointFirst(T, Spec(g[i]["spec"].Text()), D(g[i]["along"]), D(g[i]["at"])), Is.EqualTo(g[i]["out"].Bool()), "pointFirst[" + i + "]");
            g = Group("stoppedBlunt");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.StoppedBlunt(T, D(g[i]["blunt"]), D(g[i]["stopped"])), g[i]["out"], "stoppedBlunt[" + i + "]");
            g = Group("harmMix");
            var tally = new Tally();
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "harmMix[" + i + "] " + c["spec"].Text() + " " + c["mode"].Text();
                HarmMixResult mix = Weapons.HarmMix(T, Spec(c["spec"].Text()), Str(c["mode"]), D(c["along"]), D(c["at"]));
                Keys(new[] { "blunt", "cut", "pierce" }, c["keys"], where);
                Close(mix.Blunt, c["blunt"], where + ".blunt", tally);
                Close(mix.Cut, c["cut"], where + ".cut", tally);
                Close(mix.Pierce, c["pierce"], where + ".pierce", tally);
            }
            Report("harmMix", tally);
        }

        [Test]
        public void EdgesAndPointsAgainstArmour()
        {
            var tally = new Tally();
            DataNode g = Group("cutOfEdgeProof");
            for (int i = 0; i < g.Count; i++) Close(Weapons.CutOfEdgeProof(T, Opt(g[i]["joules"])), g[i]["out"], "cutOfEdgeProof[" + i + "]", tally);
            g = Group("edgeProofOf");
            for (int i = 0; i < g.Count; i++) Close(Weapons.EdgeProofOf(T, Opt(g[i]["cut"]), Opt(g[i]["roll"])), g[i]["out"], "edgeProofOf[" + i + "]", tally);
            g = Group("edgeThrough");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.EdgeThrough(T, Opt(g[i]["cut"]), Opt(g[i]["past"])), g[i]["out"], "edgeThrough[" + i + "]");
            g = Group("pierceOfPuncture");
            for (int i = 0; i < g.Count; i++) Close(Weapons.PierceOfPuncture(T, Opt(g[i]["joules"]), Opt(g[i]["width"])), g[i]["out"], "pierceOfPuncture[" + i + "]", tally);
            g = Group("punctureOf");
            for (int i = 0; i < g.Count; i++) Close(Weapons.PunctureOf(T, Opt(g[i]["pierce"]), Opt(g[i]["width"])), g[i]["out"], "punctureOf[" + i + "]", tally);
            g = Group("pointWidthOf");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.PointWidthOf(T, Spec(g[i]["spec"].Text())), g[i]["out"], "pointWidthOf " + g[i]["spec"].Text());
            g = Group("cuttingWidth");
            for (int i = 0; i < g.Count; i++) Exact(Weapons.CuttingWidth(T, Opt(g[i]["width"]), Opt(g[i]["cutProof"])), g[i]["out"], "cuttingWidth[" + i + "]");
            g = Group("pointThrough");
            for (int i = 0; i < g.Count; i++)
                Close(Weapons.PointThrough(T, Opt(g[i]["joules"]), Opt(g[i]["pierce"]), Opt(g[i]["roll"]), Opt(g[i]["width"])), g[i]["out"], "pointThrough[" + i + "]", tally);
            Report("edges and points", tally);
        }

        [Test]
        public void SliceGainAndEdgeSlide()
        {
            var tally = new Tally();
            DataNode g = Group("sliceGain");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "sliceGain[" + i + "] " + c["spec"].Text();
                WeaponSpec spec = Spec(c["spec"].Text());
                DataNode p = c["protection"];
                ICutProtection protection = p.IsString && p.Text() == "u" ? null
                    : p.IsString && (p.Text() == "empty" || p.Text() == "nullCut") ? new CutProtection(null)
                    : new CutProtection(SimFiles.Double(p));
                double[] relative = Vec(c["relative"]);
                double[] dir = Vec(c["dir"]);
                double distance = D(c["distance"]);
                Close(Weapons.SliceGain(T, spec, relative, dir, distance, protection), c["out"], where, tally);
                EdgeSlideResult slide = Weapons.EdgeSlide(spec, relative, dir, distance);
                Keys(new[] { "slide", "press", "chord", "across" }, c["slide"]["keys"], where);
                Close(slide.Slide, c["slide"]["slide"], where + ".slide", tally);
                Close(slide.Press, c["slide"]["press"], where + ".press", tally);
                Exact(slide.Chord, c["slide"]["chord"], where + ".chord");
                Exact(slide.Across, c["slide"]["across"], where + ".across");
            }
            Report("sliceGain, edgeSlide", tally);
        }

        [Test]
        public void SlerpDir()
        {
            var tally = new Tally();
            DataNode g = Group("slerpDir");
            for (int i = 0; i < g.Count; i++) Close(Weapons.SlerpDir(Vec(g[i]["a"]), Vec(g[i]["b"]), D(g[i]["t"])), g[i]["out"], "slerpDir[" + i + "]", tally);
            Report("slerpDir", tally);
        }

        private static BladeBody[] Bodies()
        {
            DataNode g = Group("bodies");
            var bodies = new BladeBody[g.Count];
            for (int i = 0; i < g.Count; i++)
                bodies[i] = new BladeBody { HeightM = D(g[i]["heightM"]), Ankle = D(g[i]["ankle"]), Shank = D(g[i]["shank"]), Thigh = D(g[i]["thigh"]), Trunk = D(g[i]["trunk"]) };
            return bodies;
        }

        [Test]
        public void GuardTargetsContactShareLevelCut()
        {
            BladeBody[] bodies = Bodies();
            DataNode g = Group("guardTargets");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "guardTargets " + c["style"].Text();
                StyleSpec style = M.Styles[c["style"].Text()];
                HandDir guard = Weapons.GuardTargets(style, bodies[c["body"].Int()]);
                Keys(new[] { "hand", "dir" }, c["keys"], where);
                Exact(guard.Hand, c["hand"], where + ".hand");
                Exact(guard.Dir, c["dir"], where + ".dir");
                Assert.That(ReferenceEquals(guard.Dir, style.WeaponGuard.Dir), Is.EqualTo(c["dirIsTable"].Bool()), where + ": dir is the table's");
                Assert.That(ReferenceEquals(guard.Hand, style.WeaponGuard.Hand), Is.EqualTo(c["handIsTable"].Bool()), where + ": hand is the table's");
            }
            g = Group("contactShare");
            for (int i = 0; i < g.Count; i++)
                Exact(Weapons.ContactShare(Move(g[i]["move"].Text()), Spec(g[i]["spec"].Text())), g[i]["out"], "contactShare[" + i + "] " + g[i]["move"].Text());
            g = Group("levelCut");
            var memo = new WeaponsMemo();
            for (int i = 0; i < g.Count; i++)
            {
                MoveSpec move = Move(g[i]["move"].Text());
                string where = "levelCut " + g[i]["move"].Text();
                Assert.That(Weapons.LevelCut(memo, move), Is.EqualTo(g[i]["out"].Bool()), where);
                Assert.That(Weapons.LevelCut(memo, move), Is.EqualTo(g[i]["again"].Bool()), where + " (again, from the memo)");
            }
        }

        [Test]
        public void BladeTargets()
        {
            BladeBody[] bodies = Bodies();
            var tally = new Tally();
            var memo = new WeaponsMemo();
            DataNode g = Group("bladeTargets");
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                string where = "bladeTargets[" + i + "] " + c["move"].Text() + " t=" + c["t"].Text();
                MoveSpec move = Move(c["move"].Text());
                double reachShare = IsU(c["reachShare"]) ? 1 : D(c["reachShare"]);
                HandDir got = Weapons.BladeTargets(memo, move, D(c["t"]), Vec(c["aim"]), bodies[c["body"].Int()], Spec(c["spec"].Text()), reachShare);
                DataNode o = c["out"];
                Assert.That(o.Has("threw"), Is.False, where + ": the JS threw");
                Keys(new[] { "hand", "dir" }, o["keys"], where);
                Close(got.Hand, o["hand"], where + ".hand", tally);
                Close(got.Dir, o["dir"], where + ".dir", tally);
            }
            Report("bladeTargets", tally);
        }

        // ---- loadout.js -----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void CarriedAsAndDrawnStyle()
        {
            DataNode g = Group("carriedAs");
            for (int i = 0; i < g.Count; i++) Assert.That(Loadout.CarriedAs(T, Str(g[i]["kind"])), Is.EqualTo(Str(g[i]["out"])), "carriedAs(" + g[i]["kind"].Text() + ")");
            g = Group("drawnStyle");
            for (int i = 0; i < g.Count; i++)
            {
                string kind = g[i]["kind"].IsNull ? null : Str(g[i]["kind"]);
                Assert.That(Loadout.DrawnStyle(M, kind), Is.EqualTo(Str(g[i]["out"])), "drawnStyle(" + (kind ?? "nullish") + ")");
            }
        }

        [Test]
        public void EveryLoadoutFunctionOverKitsStylesAndPresets()
        {
            DataNode g = Group("loadout");
            Assert.That(g.Count, Is.GreaterThan(1000));
            for (int i = 0; i < g.Count; i++)
            {
                DataNode c = g[i];
                LoadoutInputs inputs = LoadoutInputs.From(c["inputs"]);
                string where = "loadout[" + i + "] " + (inputs == null ? "undefined" : (inputs.OutfitKind ?? "-") + "/" + (inputs.Style ?? "-") + (inputs.Mounted ? " mounted" : ""));
                ILoadoutInputs riding = Loadout.RidingInputs(T, M, inputs);
                DataNode r = c["riding"];
                if (r.IsString) Assert.That(ReferenceEquals(riding, inputs), Is.True, where + ": ridingInputs gives the same inputs");
                else
                {
                    Assert.That(ReferenceEquals(riding, inputs), Is.False, where + ": ridingInputs gives new inputs");
                    Assert.That(riding.Style, Is.EqualTo(Str(r["style"])), where + ": riding style");
                    Assert.That(((LoadoutInputs)riding).FootStyle, Is.EqualTo(Str(r["footStyle"])), where + ": riding footStyle");
                    Assert.That(r["keys"][r["keys"].Count - 1].Text(), Is.EqualTo("footStyle"), where + ": footStyle the new key, last");
                }
                Strings(Loadout.FirstOptions(T, M, inputs), c["firstOptions"], where + ": firstOptions");
                Assert.That(Loadout.FirstWeapon(M, inputs), Is.EqualTo(Str(c["firstWeapon"])), where + ": firstWeapon");
                Strings(Loadout.SecondOptions(T, M, inputs), c["secondOptions"], where + ": secondOptions");
                string[] third = Loadout.ThirdOptions(T, M, inputs);
                Strings(third, c["thirdOptions"], where + ": thirdOptions");
                Assert.That(Loadout.SecondFor(T, M, inputs), Is.EqualTo(Str(c["secondFor"])), where + ": secondFor");
                Assert.That(Loadout.ThirdFor(T, M, inputs), Is.EqualTo(Str(c["thirdFor"])), where + ": thirdFor");
                Assert.That(Loadout.ThirdFor(T, M, inputs, null), Is.EqualTo(Str(c["thirdForNull"])), where + ": thirdFor(inputs, null)");
                if (third.Length > 0) Assert.That(Loadout.ThirdFor(T, M, inputs, third[0]), Is.EqualTo(Str(c["thirdForFirst"])), where + ": thirdFor(inputs, first saddle option)");
                ArmsBySlot arms = Loadout.ResolveArms(T, M, inputs);
                Keys(new[] { "first", "second", "third" }, c["resolveArms"]["keys"], where);
                Assert.That(arms.First, Is.EqualTo(Str(c["resolveArms"]["first"])), where + ": resolveArms.first");
                Assert.That(arms.Second, Is.EqualTo(Str(c["resolveArms"]["second"])), where + ": resolveArms.second");
                Assert.That(arms.Third, Is.EqualTo(Str(c["resolveArms"]["third"])), where + ": resolveArms.third");
            }
        }
    }
}
