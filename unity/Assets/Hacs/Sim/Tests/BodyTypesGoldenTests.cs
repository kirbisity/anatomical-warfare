using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The body cycle's types and leaves (C6a) against the JS (Tools~/golden/bodytypes.mjs -> Tests/Golden/bodytypes.json).
    /// EXACT (float64 bits; strings, booleans, key lists and lengths equal; identity by reference): every table leaf of weapons.js, loadout.js, outfits.js,
    /// body.js and pose.js in Object.keys order, the keys holding undefined, the identity map (each object or array met again is the one first met), every
    /// weapon make spread over its weapon (madeSpec's `{ ...spec, ...own }`); vec (sqrt is correctly rounded on both), trunkAxes, twistRange, twistExcess,
    /// shoulderRangeOf, shoulderBehindLimit.
    /// TOLERANT (1e-9 relative, floor 1e-12 absolute; System.Math's sin, cos, acos, asin, atan2 need not equal V8's last bit): yawCos, yawSin, yawRotate,
    /// turnAbout, limbTwist (and its twistExcess), wristAngle, shoulderExcess, swivelIntoRange. Each writes how many of its values came out bit-identical.
    /// </summary>
    public class BodyTypesGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("bodytypes");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // ---- comparing --------------------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public int Compared;
            public int Identical;
        }

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        private static void Close(double actual, DataNode expected, string where, Tally tally)
        {
            double want = SimFiles.Double(expected);
            tally.Compared++;
            if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { tally.Identical++; return; }
            if (double.IsNaN(actual) || double.IsNaN(want) || double.IsInfinity(actual) || double.IsInfinity(want))
            {
                Assert.Fail(where + ": " + actual + " vs " + expected.Text());
                return;
            }
            double scale = Math.Max(Math.Abs(actual), Math.Abs(want));
            Assert.That(Math.Abs(actual - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        private static void Close(double[] actual, DataNode expected, string where, Tally tally)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Close(actual[i], expected[i], where + "[" + i + "]", tally);
        }

        private static void Report(string group, Tally tally) =>
            TestContext.Out.WriteLine(group + ": " + tally.Compared + " values at 1e-9, " + tally.Identical + " bit-identical");

        private static double Num(DataNode n) => SimFiles.Double(n);

        private static double[] Vec(DataNode n)
        {
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = Num(n[i]);
            return v;
        }

        // ---- tables: the walk of bodytypes.mjs `walk` over the loaded tables --------------------------------------------------------------------

        private sealed class Walker
        {
            private readonly DataNode _expected;
            private int _at;
            private readonly List<object> _objects = new List<object>();
            private readonly List<string> _paths = new List<string>();

            public Walker(DataNode expected) { _expected = expected; }

            public void Done() => Assert.That(_at, Is.EqualTo(_expected.Count), "entries walked");

            public void Restart(DataNode expected, out Walker next)
            {
                next = new Walker(expected);
                next._objects.AddRange(_objects);
                next._paths.AddRange(_paths);
            }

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
                if (undefined) { Next("u", path); return; }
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

        /// <summary>The generator's field name of a module's table (gen-tables-lib.mjs `camel`): WEAPON_KEYS is WeaponKeys.</summary>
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

        private static object ModuleOf(string module)
        {
            switch (module)
            {
                case "weapons": return T.Weapons;
                case "loadout": return T.Loadout;
                case "outfits": return T.Outfits;
                case "body": return T.Body;
                case "pose": return T.Pose;
                default: throw new ArgumentException(module);
            }
        }

        private static Walker WalkTables()
        {
            var walker = new Walker(Golden["tables"]);
            DataNode order = Golden["tableOrder"];
            for (int m = 0; m < order.Count; m++)
            {
                string module = order[m]["module"].Text();
                object tables = ModuleOf(module);
                DataNode names = order[m]["tables"];
                for (int i = 0; i < names.Count; i++)
                {
                    var field = tables.GetType().GetField(FieldOf(names[i].Text()));
                    Assert.That(field, Is.Not.Null, module + "." + names[i].Text() + ": no field " + FieldOf(names[i].Text()));
                    walker.Value(field.GetValue(tables), false, module + "." + names[i].Text());
                }
            }
            walker.Done();
            return walker;
        }

        [Test]
        public void EveryTableLeafKeyOrderAndIdentity() => WalkTables();

        [Test]
        public void EveryWeaponMakeSpreadOverItsWeapon()
        {
            WalkTables().Restart(Golden["made"], out Walker walker);
            DataNode spreads = Golden["spreads"];
            for (int i = 0; i < spreads.Count; i++)
            {
                string kind = spreads[i][0].Text(), make = spreads[i][1].Text();
                WeaponSpec spec = T.Weapons.Weapons[kind];
                WeaponSpec made = WeaponSpec.JsSpread(spec, spec.Makes[make]);
                Assert.That(made, Is.Not.SameAs(spec), kind + "/" + make + ": a new object");
                walker.Value(made, false, "made." + kind + "." + make);
            }
            walker.Done();
        }

        [Test]
        public void TheKeyThatHoldsUndefined()
        {
            WeaponShot turret = T.Weapons.TurretRifle;
            Assert.That(turret.Has("automatic"), Is.True, "'automatic' in TURRET_RIFLE");
            Assert.That(turret.IsUndefined("automatic"), Is.True, "TURRET_RIFLE.automatic === undefined");
            Assert.That(turret.Automatic, Is.Null);
            // `{ ...RIFLE, automatic: undefined }`: RIFLE's key, in RIFLE's place, now undefined; RIFLE's own is untouched.
            Assert.That(T.Weapons.Rifle.IsUndefined("automatic"), Is.False, "RIFLE.automatic is an object");
            Assert.That(T.Weapons.Rifle.Automatic, Is.Not.Null);
            Assert.That(turret.Keys.Count, Is.EqualTo(T.Weapons.Rifle.Keys.Count));
            for (int i = 0; i < turret.Keys.Count; i++) Assert.That(turret.Keys[i], Is.EqualTo(T.Weapons.Rifle.Keys[i]), "key " + i);
            Assert.That(turret, Is.Not.SameAs(T.Weapons.Rifle), "{ ...RIFLE, ... } is a new object");
            // A spread of it over another keeps the key undefined (TableRecord.SetSpreadKeys).
            WeaponShot spread = WeaponShot.JsSpread(T.Weapons.Rifle, turret);
            Assert.That(spread.IsUndefined("automatic") && spread.Has("automatic"), Is.True, "{ ...RIFLE, ...TURRET_RIFLE }.automatic");
            Assert.That(WeaponShot.JsSpread(turret, T.Weapons.Rifle).Automatic, Is.SameAs(T.Weapons.Rifle.Automatic), "{ ...TURRET_RIFLE, ...RIFLE }.automatic");
        }

        // ---- vec and yaw -------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void Vec()
        {
            DataNode cases = Golden["vec"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "vec[" + i + "]";
                double[] a = Vec(c["a"]), b = Vec(c["b"]);
                double s = Num(c["s"]);
                Exact(V3.Add(a, b), c["add"], at + ".add");
                Exact(V3.Sub(a, b), c["sub"], at + ".sub");
                Exact(V3.Scale(a, s), c["scale"], at + ".scale");
                Exact(V3.Dot(a, b), c["dot"], at + ".dot");
                Exact(V3.Cross(a, b), c["cross"], at + ".cross");
                Exact(V3.Length(a), c["length"], at + ".length");
                Exact(V3.Normalize(a), c["normalize"], at + ".normalize");
                Exact(V3.Lerp(a, b, s), c["lerp"], at + ".lerp");
            }
        }

        [Test]
        public void YawCosSinRotate()
        {
            var tally = new Tally();
            DataNode cases = Golden["yaw"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "yaw[" + i + "]";
                double angle = Num(c["angle"]);
                Close(Yaw.Rotate(Vec(c["point"]), angle), c["rotate"], at + ".rotate", tally);
                Close(Yaw.Cos(angle), c["cos"], at + ".cos", tally);
                Close(Yaw.Sin(angle), c["sin"], at + ".sin", tally);
            }
            Report("yaw", tally);
        }

        // ---- joints ------------------------------------------------------------------------------------------------------------------------------

        private static TrunkAxes AxesOf(DataNode c) => Joints.TrunkAxes(Vec(c["pelvis"]), Vec(c["neck"]), Vec(c["left"]), Vec(c["right"]));

        [Test]
        public void TrunkAxes()
        {
            DataNode cases = Golden["trunkAxes"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "trunkAxes[" + i + "]";
                TrunkAxes axes = AxesOf(c);
                if (c["axes"].IsNull) { Assert.That(axes, Is.Null, at); continue; }
                Assert.That(axes, Is.Not.Null, at);
                Exact(axes.Up, c["axes"]["up"], at + ".up");
                Exact(axes.Left, c["axes"]["left"], at + ".left");
                Exact(axes.Forward, c["axes"]["forward"], at + ".forward");
            }
        }

        [Test]
        public void TurnAbout()
        {
            var tally = new Tally();
            DataNode cases = Golden["turnAbout"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Close(Joints.TurnAbout(Vec(c["v"]), Vec(c["axis"]), Num(c["angle"])), c["out"], "turnAbout[" + i + "]", tally);
            }
            Report("turnAbout", tally);
        }

        [Test]
        public void LimbTwistAndItsExcess()
        {
            var tally = new Tally();
            DataNode trunks = Golden["trunkAxes"];
            DataNode cases = Golden["limbTwist"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "limbTwist[" + i + "]";
                int trunk = c["trunk"].Int();
                TrunkAxes axes = trunk < 0 ? null : AxesOf(trunks[trunk]);
                string kind = c["kind"].Text();
                LimbTurn turn = Joints.LimbTwist(T, axes, kind, c["side"].Text(), Vec(c["root"]), Vec(c["middle"]), Vec(c["end"]));
                if (c["turn"].IsNull) Assert.That(turn, Is.Null, at);
                else
                {
                    Assert.That(turn, Is.Not.Null, at);
                    Close(turn.Twist, c["turn"]["twist"], at + ".twist", tally);
                    Close(turn.Elevation, c["turn"]["elevation"], at + ".elevation", tally);
                    Close(turn.Bend, c["turn"]["bend"], at + ".bend", tally);
                }
                Close(Joints.TwistExcess(T, kind, turn, Num(c["margin"])), c["excess"], at + ".excess", tally);
            }
            Report("limbTwist", tally);
        }

        [Test]
        public void TwistRangeAndExcess()
        {
            DataNode cases = Golden["twistRange"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "twistRange[" + i + "]";
                string kind = c["kind"].Text();
                double elevation = Num(c["elevation"]);
                TwistLimits range = Joints.TwistRange(T, kind, elevation);
                Exact(range.Inward, c["inward"], at + ".inward");
                Exact(range.Outward, c["outward"], at + ".outward");
                var turn = new LimbTurn { Twist = Num(c["twist"]), Elevation = elevation, Bend = 1 };
                Exact(Joints.TwistExcess(T, kind, turn, Num(c["margin"])), c["excess"], at + ".excess");
            }
            Assert.Throws<ArgumentException>(() => Joints.TwistRange(T, "from", 0), "WORLD.limbTwist.from has no `low`: the source throws");
        }

        [Test]
        public void WristAngle()
        {
            var tally = new Tally();
            DataNode cases = Golden["wristAngle"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Close(Joints.WristAngle(Vec(c["elbow"]), Vec(c["hand"]), Vec(c["blade"])), c["out"], "wristAngle[" + i + "]", tally);
            }
            Report("wristAngle", tally);
        }

        /// <summary>A number of a golden as JSON for the data reader (its $number for what JSON cannot hold).</summary>
        private static string Json(DataNode f64)
        {
            string text = f64.Text().Split(' ')[0];
            return text == "NaN" || text == "Infinity" || text == "-Infinity" || text == "-0" ? "{\"$number\":\"" + text + "\"}" : text;
        }

        /// <summary>A build `{ shoulder }` read as the tables read one: the shoulder's JSON, and its keys that hold undefined through TableLinks.</summary>
        private static BodyBuild BuildOf(DataNode c)
        {
            var json = new StringBuilder("{\"version\":1,\"build\":{");
            DataNode shoulder = c["shoulder"];
            if (shoulder.IsNull) json.Append("\"shoulder\":null");
            else if (shoulder.IsObject)
            {
                json.Append("\"shoulder\":{");
                bool first = true;
                foreach (var m in shoulder.Members) // js-for-of
                {
                    json.Append(first ? "" : ",").Append('"').Append(m.Key).Append("\":").Append(m.Value.IsNull ? "null" : Json(m.Value));
                    first = false;
                }
                json.Append('}');
            }
            json.Append("}}");
            DataNode build = Data.Parse(json.ToString(), "case")["build"];
            var links = new StringBuilder("{\"version\":1,\"shared\":[],\"undefined\":[");
            DataNode undefinedKeys = c["undefinedKeys"];
            for (int i = 0; i < undefinedKeys.Count; i++)
                links.Append(i == 0 ? "" : ",").Append("[\"").Append(build["shoulder"].Path).Append("\",\"").Append(undefinedKeys[i][0].Text()).Append("\",").Append(undefinedKeys[i][1].Int()).Append(']');
            links.Append("]}");
            return BodyBuild.Read(build, new TableLinks(Data.Parse(links.ToString(), "links")));
        }

        [Test]
        public void ShoulderRangeOf()
        {
            CfgWorldJointShoulder world = T.Config.World.Joint.Shoulder;
            DataNode cases = Golden["shoulderRangeOf"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "shoulderRangeOf[" + i + "] (" + c["case"].Text() + ")";
                BodyModel body;
                switch (c["case"].Text())
                {
                    case "nothing": body = null; break;
                    case "no inputs": body = new BodyModel(); break;
                    case "preset": body = new BodyModel { Inputs = new BodyInputsRecord { Build = T.Body.Presets[c["preset"].Text()].Build } }; break;
                    default:
                        var inputs = new BodyInputsRecord { Build = c["shoulder"].IsString ? EmptyBuild() : BuildOf(c) };
                        body = new BodyModel { Inputs = inputs };
                        break;
                }
                CfgWorldJointShoulder range = Joints.ShoulderRangeOf(T, body);
                DataNode o = c["out"];
                Assert.That(ReferenceEquals(range, world), Is.EqualTo(o["world"].Bool()), at + ": WORLD.joint.shoulder itself");
                DataNode keys = o["keys"];
                Assert.That(keys.Count, Is.EqualTo(3), at + ": keys");
                for (int k = 0; k < keys.Count; k++)
                {
                    string key = keys[k].Text();
                    double actual = key == "hanging" ? range.Hanging : key == "level" ? range.Level : key == "overhead" ? range.Overhead : double.NaN;
                    DataNode value = o["values"][k];
                    // A build's key holding undefined reads NaN, one holding null 0, as JS's arithmetic reads them (the range is a double each).
                    if (value.Text() == "undefined") Assert.That(double.IsNaN(actual), at + "." + key);
                    else if (value.Text() == "null") Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Canonical(0.0)), at + "." + key);
                    else Exact(actual, value, at + "." + key);
                }
            }
        }

        private static BodyBuild EmptyBuild() =>
            BodyBuild.Read(Data.Parse("{\"version\":1,\"build\":{}}", "case")["build"], new TableLinks());

        private static CfgWorldJointShoulder RangeOf(int index)
        {
            CfgWorldJointShoulder world = T.Config.World.Joint.Shoulder;
            if (index <= 0) return index < 0 ? null : world;
            DataNode r = Golden["ranges"][index - 1];
            CfgWorldJointShoulder range = world.Clone();
            range.Hanging = Num(r["hanging"]);
            range.Level = Num(r["level"]);
            range.Overhead = Num(r["overhead"]);
            return range;
        }

        [Test]
        public void ShoulderBehindLimit()
        {
            DataNode cases = Golden["shoulderBehindLimit"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                Exact(Joints.ShoulderBehindLimit(RangeOf(c["range"].Int()), Num(c["elevation"])), c["out"], "shoulderBehindLimit[" + i + "]");
            }
        }

        [Test]
        public void ShoulderExcess()
        {
            var tally = new Tally();
            DataNode cases = Golden["shoulderExcess"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                TrunkAxes axes = i % 60 == 0 ? null : AxesOf(c);
                Close(Joints.ShoulderExcess(axes, RangeOf(c["range"].Int()), Vec(c["left"]), Vec(c["elbow"])), c["out"], "shoulderExcess[" + i + "]", tally);
            }
            Report("shoulderExcess", tally);
        }

        [Test]
        public void SwivelIntoRange()
        {
            var tally = new Tally();
            DataNode cases = Golden["swivelIntoRange"];
            int swivelled = 0;
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string at = "swivelIntoRange[" + i + "]";
                TrunkAxes axes = c["noAxes"].Bool() ? null : AxesOf(c);
                double[] middle = Vec(c["middle"]);
                double[] result = Joints.SwivelIntoRange(T, axes, c["kind"].Text(), c["side"].Text(), Vec(c["root"]), middle, Vec(c["end"]),
                    c["bladeDir"].IsNull ? null : Vec(c["bladeDir"]), Num(c["margin"]), Num(c["samples"]), RangeOf(c["shoulder"].Int()), c["twist"].Bool());
                Assert.That(ReferenceEquals(result, middle), Is.EqualTo(c["same"].Bool()), at + ": the middle itself");
                if (!c["same"].Bool()) swivelled++;
                Close(result, c["out"], at, tally);
            }
            Assert.That(swivelled, Is.GreaterThan(50), "cases that swivel");
            Report("swivelIntoRange", tally);
        }
    }
}
