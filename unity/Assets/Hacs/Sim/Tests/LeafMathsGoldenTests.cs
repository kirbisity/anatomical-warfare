using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>What a golden comparison saw: leaves compared by bits, leaves compared at 1e-9 relative, and how many of those happened to be bit-identical.</summary>
    internal sealed class Tally
    {
        public int Exact, Tol, TolIdentical;
        public override string ToString() => Exact + " exact (bits), " + Tol + " at 1e-9 relative (" + TolIdentical + " of them bit-identical)";
    }

    /// <summary>
    /// Compares a golden node (Tools~/golden/leafmaths.mjs: a number is "&lt;JS text&gt; &lt;bits&gt;", other leaves are bool, null, string) with what the C# produced
    /// (double, bool, string, null, an IList, or a Dictionary of string to these). An op marked `tol` went through a transcendental (sin, cos, atan2, exp, pow,
    /// cbrt, atan: System.Math is not V8's fdlibm, a known and logged gap): its numbers are compared at 1e-9 relative (or within 1e-12 absolute, for a sum
    /// that cancels to nothing); NaN with NaN and an infinity with the same infinity. Everything else, and booleans, counts and strings, are exact: the bits.
    /// </summary>
    internal static class GoldenCompare
    {
        public static bool Near(double got, double want)
        {
            if (double.IsNaN(want) || double.IsNaN(got)) return double.IsNaN(want) && double.IsNaN(got);
            if (double.IsInfinity(want) || double.IsInfinity(got)) return got == want;
            double difference = Math.Abs(got - want);
            return difference <= 1e-9 * Math.Max(Math.Abs(got), Math.Abs(want)) || difference <= 1e-12;
        }

        public static Dictionary<string, object> Obj(params object[] keysAndValues)
        {
            var map = new Dictionary<string, object>();
            for (int i = 0; i < keysAndValues.Length; i += 2) map[(string)keysAndValues[i]] = keysAndValues[i + 1];
            return map;
        }

        public static void Check(Tally tally, string where, DataNode expected, object actual, bool tol)
        {
            if (expected.IsNull) { Assert.That(actual, Is.Null, where); return; }
            if (expected.IsBool)
            {
                Assert.That(actual, Is.InstanceOf<bool>(), where);
                Assert.That((bool)actual, Is.EqualTo(expected.Bool()), where);
                return;
            }
            if (expected.IsString)
            {
                string text = expected.Text();
                if (text.IndexOf(' ') < 0)
                {
                    Assert.That(actual, Is.EqualTo(text), where);
                    return;
                }
                Assert.That(actual, Is.InstanceOf<double>(), where);
                double got = (double)actual;
                double want = SimFiles.Double(expected);
                bool identical = SimFiles.Canonical(got) == SimFiles.Canonical(want);
                if (!tol)
                {
                    tally.Exact++;
                    Assert.That(identical, Is.True, where + ": " + got.ToString("R") + " is not " + text);
                }
                else
                {
                    tally.Tol++;
                    if (identical) tally.TolIdentical++;
                    Assert.That(Near(got, want), Is.True, where + ": " + got.ToString("R") + " is not " + text + " within 1e-9");
                }
                return;
            }
            if (expected.IsArray)
            {
                var list = actual as IList;
                Assert.That(list, Is.Not.Null, where + " is an array");
                Assert.That(list.Count, Is.EqualTo(expected.Count), where + " length");
                for (int i = 0; i < expected.Count; i++) Check(tally, where + "[" + i + "]", expected[i], list[i], tol);
                return;
            }
            var map = actual as Dictionary<string, object>;
            Assert.That(map, Is.Not.Null, where + " is an object");
            Assert.That(map.Count, Is.EqualTo(expected.Count), where + " keys");
            foreach (KeyValuePair<string, DataNode> member in expected.Members)
            {
                Assert.That(map.ContainsKey(member.Key), Is.True, where + "." + member.Key + " present");
                Check(tally, where + "." + member.Key, member.Value, map[member.Key], tol);
            }
        }

        public static double D(DataNode n) => SimFiles.Double(n);

        public static double? ND(DataNode n) => n.IsNull ? (double?)null : SimFiles.Double(n);

        public static double[] Arr(DataNode n)
        {
            var a = new double[n.Count];
            for (int i = 0; i < a.Length; i++) a[i] = D(n[i]);
            return a;
        }

        public static double[] NArr(DataNode n) => n.IsNull ? null : Arr(n);

        /// <summary>A golden truthiness: null and false are false; a number is false for 0, -0 and NaN.</summary>
        public static bool Truthy(DataNode n)
        {
            if (n.IsNull) return false;
            if (n.IsBool) return n.Bool();
            double x = D(n);
            return !(x == 0 || double.IsNaN(x));
        }
    }

    /// <summary>
    /// terrain.js, ballistics.js, overdraft.js and press.js (C3a) against the JS (Tools~/golden/leafmaths.mjs -> Tests/Golden/leafmaths.json): the same inputs
    /// (seeded spread plus 0, -0, huge, NaN, +-Infinity edges) are read from the file, the C# is run and every result is compared with the JS's. Exact (bits) where
    /// no transcendental is on the path; 1e-9 relative where one is (each op carries `tol`). The tally of each is written to the test's output.
    /// </summary>
    public class LeafMathsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("leafmaths");
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;

        private static double D(DataNode n) => GoldenCompare.D(n);
        private static double? ND(DataNode n) => GoldenCompare.ND(n);
        private static double[] Arr(DataNode n) => GoldenCompare.Arr(n);
        private static Dictionary<string, object> Obj(params object[] kv) => GoldenCompare.Obj(kv);
        private static void Check(Tally tally, string where, DataNode expected, object actual, bool tol) => GoldenCompare.Check(tally, where, expected, actual, tol);

        // ================================================================ terrain

        private static SolidSpec SpecOf(DataNode n)
        {
            var spec = new SolidSpec();
            spec.Kind = n.Has("kind") ? n["kind"].Text() : null;
            spec.At = n.Has("at") ? Arr(n["at"]) : null;
            spec.Size = n.Has("size") ? Arr(n["size"]) : null;
            spec.Yaw = n.Has("yaw") ? D(n["yaw"]) : (double?)null;
            spec.Top = n.Has("top") ? ND(n["top"]) : null;
            spec.Bottom = n.Has("bottom") ? ND(n["bottom"]) : null;
            spec.From = n.Has("from") ? ND(n["from"]) : null;
            spec.To = n.Has("to") ? ND(n["to"]) : null;
            spec.Steps = n.Has("steps") ? ND(n["steps"]) : null;
            spec.Rise = n.Has("rise") ? ND(n["rise"]) : null;
            spec.Cells = n.Has("cells") ? Arr(n["cells"]) : null;
            spec.Heights = n.Has("heights") ? Arr(n["heights"]) : null;
            spec.Id = n.Has("id") ? n["id"].Text() : null;
            spec.Style = n.Has("style") ? n["style"].Text() : null;
            return spec;
        }

        private static List<SolidSpec> SpecsOf(DataNode list)
        {
            var specs = new List<SolidSpec>();
            for (int i = 0; i < list.Count; i++) specs.Add(SpecOf(list[i]));
            return specs;
        }

        private static string ShapeName(SolidShape shape)
        {
            switch (shape)
            {
                case SolidShape.Slab: return "slab";
                case SolidShape.Ramp: return "ramp";
                case SolidShape.Stairs: return "stairs";
                case SolidShape.Field: return "field";
                case SolidShape.Wall: return "wall";
                default: return "ceiling";
            }
        }

        private static Dictionary<string, object> Dump(Solid p) => Obj(
            "id", p.Id, "shape", ShapeName(p.Shape), "cx", p.Cx, "cz", p.Cz, "hu", p.Hu, "hv", p.Hv, "cos", p.Cos, "sin", p.Sin, "bottom", p.Bottom, "top", p.Top, "lo", p.Lo, "hi", p.Hi,
            "steps", p.Steps, "rise", p.Rise, "ex", p.Ex, "ez", p.Ez, "low", p.Low, "rail", p.Rail, "nu", p.Nu, "nv", p.Nv);

        private static object RunTerrainOp(TerrainData terrain, string op, DataNode a)
        {
            switch (op)
            {
                case "floorAt": return Terrain.FloorAt(terrain, D(a[0]), D(a[1]), ND(a[2]) ?? double.PositiveInfinity, ND(a[3]) ?? 0.02);
                case "terrainLand": return Terrain.TerrainLand(terrain, D(a[0]), D(a[1]));
                case "ceilingAt": return Terrain.CeilingAt(terrain, D(a[0]), D(a[1]), D(a[2]));
                case "awayFromEdges": return Terrain.AwayFromEdges(terrain, new[] { D(a[0]), D(a[1]) }, D(a[2]), ND(a[3]) ?? 0.05, ND(a[4]) ?? 0.02);
                case "pushOut":
                {
                    var at = new[] { D(a[0]), D(a[1]) };
                    terrain.Normal[0] = 0;
                    terrain.Normal[1] = 0;
                    bool moved = Terrain.PushOut(Cfg, terrain, at, D(a[2]), D(a[3]), D(a[4]), ND(a[5]), ND(a[6]), ND(a[7]) ?? 0);
                    return Obj("moved", moved, "at", at, "normal", new[] { terrain.Normal[0], terrain.Normal[1] });
                }
                case "feelers":
                {
                    FeelerOptions options = null;
                    if (!a[6].IsNull)
                    {
                        DataNode o = a[6];
                        options = new FeelerOptions { Reach = ND(o["reach"]), Step = ND(o["step"]), Drop = ND(o["drop"]), WallLow = ND(o["wallLow"]) };
                    }
                    List<Feeler> feelers = Terrain.Feelers(Cfg, terrain, new[] { D(a[0]), D(a[1]) }, new[] { D(a[2]), D(a[3]) }, D(a[4]), Arr(a[5]), options);
                    var list = new List<object>();
                    for (int i = 0; i < feelers.Count; i++) list.Add(Obj("angle", feelers[i].Angle, "free", feelers[i].Free, "normal", feelers[i].Normal, "edge", feelers[i].Edge));
                    return list;
                }
                case "rayBlocked":
                {
                    OrderedSet<string> through = null;
                    if (!a[6].IsNull)
                    {
                        through = new OrderedSet<string>();
                        for (int i = 0; i < a[6].Count; i++) through.Add(a[6][i].Text());
                    }
                    return Terrain.RayBlocked(terrain, new[] { D(a[0]), D(a[1]) }, new[] { D(a[2]), D(a[3]) }, D(a[4]), ND(a[5]), through);
                }
                case "sweepReach": return Terrain.SweepReach(terrain, new[] { D(a[0]), D(a[1]), D(a[2]) }, new[] { D(a[3]), D(a[4]), D(a[5]) }, D(a[6]), ND(a[7]) ?? 0.3);
                case "twReach": return Terrain.TerrainWorldOf(Cfg, terrain).Reach(new[] { D(a[0]), D(a[1]), D(a[2]) }, new[] { D(a[3]), D(a[4]), D(a[5]) }, D(a[6]), ND(a[7]) ?? 0.3);
                case "solidAt": return (double)terrain.Solids.IndexOf(Terrain.SolidAt(terrain, D(a[0]), D(a[1]), D(a[2]), ND(a[3]) ?? 0));
                case "clearOfSolids": return Terrain.ClearOfSolids(Cfg, terrain, new[] { D(a[0]), D(a[1]), D(a[2]) }, ND(a[3]) ?? 0.3);
                case "twPivot": return Terrain.TerrainWorldOf(Cfg, terrain).Pivot(new[] { D(a[0]), D(a[1]), D(a[2]) }, ND(a[3]) ?? 0.3);
                case "twFree": return ND(a[3]) == null ? Terrain.TerrainWorldOf(Cfg, terrain).Free(new[] { D(a[0]), D(a[1]), D(a[2]) }) : Terrain.TerrainWorldOf(Cfg, terrain).Free(new[] { D(a[0]), D(a[1]), D(a[2]) }, D(a[3]));
                default: throw new ArgumentException("unknown terrain op " + op);
            }
        }

        [Test]
        public void TerrainScenesQueriesMatchTheJs()
        {
            var tally = new Tally();
            DataNode scenes = Golden["terrain"]["scenes"];
            Assert.That(scenes.Count, Is.GreaterThanOrEqualTo(16));
            int ops = 0;
            for (int s = 0; s < scenes.Count; s++)
            {
                DataNode scene = scenes[s];
                string name = scene["name"].Text();
                bool sceneTol = scene["tol"].Bool();
                TerrainData terrain = Terrain.CreateTerrain(Cfg, SpecsOf(scene["solids"]), scene["sea"].IsNull ? double.NegativeInfinity : D(scene["sea"]));
                // what was compiled
                Assert.That(terrain.Solids.Count, Is.EqualTo(scene["parts"].Count), name);
                for (int p = 0; p < terrain.Solids.Count; p++)
                {
                    DataNode part = scene["parts"][p];
                    Dictionary<string, object> dump = Dump(terrain.Solids[p]);
                    foreach (KeyValuePair<string, DataNode> member in part.Members)
                    {
                        bool turned = member.Key == "cos" || member.Key == "sin" || member.Key == "ex" || member.Key == "ez";
                        Check(tally, name + " solid " + p + "." + member.Key, member.Value, dump[member.Key], turned && sceneTol);
                    }
                }
                Check(tally, name + " cell", scene["cell"], terrain.Cell, false);
                Check(tally, name + " ceilings", scene["ceilings"], terrain.Ceilings, false);
                DataNode grid = scene["grid"];
                Assert.That(terrain.Grid.Count, Is.EqualTo(grid.Count), name + " grid cells");
                int cell = 0;
                foreach (KeyValuePair<double, List<Solid>> entry in terrain.Grid) // js-for-of
                {
                    Check(tally, name + " grid key " + cell, grid[cell][0], entry.Key, false);
                    var indices = new List<object>();
                    for (int k = 0; k < entry.Value.Count; k++) indices.Add((double)terrain.Solids.IndexOf(entry.Value[k]));
                    Check(tally, name + " grid " + cell, grid[cell][1], indices, false);
                    cell++;
                }
                // the queries, in the order the JS made them (the stamp and the normal are the terrain's state)
                DataNode list = scene["ops"];
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode op = list[i];
                    string label = name + " op " + i + " " + op["op"].Text();
                    object actual = RunTerrainOp(terrain, op["op"].Text(), op["args"]);
                    Check(tally, label, op["result"], actual, op["tol"].Bool());
                    ops++;
                }
            }
            TestContext.Out.WriteLine("terrain scenes: " + ops + " queries; " + tally);
            Assert.That(tally.Exact, Is.GreaterThan(1000));
        }

        [Test]
        public void TerrainRefusesTheSameSpecsWithTheSameMessage()
        {
            DataNode refusals = Golden["terrain"]["refusals"];
            Assert.That(refusals.Count, Is.GreaterThan(20));
            for (int i = 0; i < refusals.Count; i++)
            {
                SolidSpec spec = SpecOf(refusals[i]["spec"]);
                string message = null;
                try { Terrain.CreateTerrain(Cfg, new List<SolidSpec> { spec }); }
                catch (ArgumentException error) { message = error.Message; }
                if (refusals[i]["message"].IsNull) Assert.That(message, Is.Null, "refusal " + i);
                else Assert.That(message, Is.EqualTo(refusals[i]["message"].Text()), "refusal " + i);
            }
        }

        [Test]
        public void FieldHeightMatchesTheJsBitForBit()
        {
            var tally = new Tally();
            DataNode cases = Golden["terrain"]["fieldCases"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                double got = Terrain.FieldHeight(Arr(c["heights"]), D(c["nu"]), D(c["nv"]), D(c["su"]), D(c["sv"]));
                Check(tally, "fieldHeight " + i, c["result"], got, false);
            }
            TestContext.Out.WriteLine("fieldHeight: " + cases.Count + " cases; " + tally);
        }

        private static Dictionary<string, object> SpecDump(SolidSpec s)
        {
            var map = Obj("kind", s.Kind, "at", s.At, "size", s.Size, "yaw", s.Yaw ?? 0);
            if (s.Top.HasValue) map["top"] = s.Top.Value;
            if (s.Bottom.HasValue) map["bottom"] = s.Bottom.Value;
            if (s.Id != null) map["id"] = s.Id;
            return map;
        }

        private static WindingSpec WindingOf(DataNode n)
        {
            var w = new WindingSpec { At = Arr(n["at"]), Inner = D(n["inner"]), Outer = D(n["outer"]), Steps = D(n["steps"]), Rise = D(n["rise"]) };
            if (n.Has("start")) w.Start = D(n["start"]);
            if (n.Has("turn")) w.Turn = D(n["turn"]);
            if (n.Has("from")) w.From = D(n["from"]);
            if (n.Has("bottom")) w.Bottom = D(n["bottom"]);
            if (n.Has("id")) w.Id = n["id"].Text();
            return w;
        }

        [Test]
        public void TerrainBuildersMatchTheJsAtOneNanoRelative()
        {
            var tally = new Tally();
            DataNode builders = Golden["terrain"]["builders"];
            for (int i = 0; i < builders.Count; i++)
            {
                DataNode b = builders[i];
                string fn = b["fn"].Text();
                if (fn == "windingStairs")
                {
                    List<SolidSpec> treads = Terrain.WindingStairs(WindingOf(b["spec"]));
                    var actual = new List<object>();
                    for (int k = 0; k < treads.Count; k++) actual.Add(SpecDump(treads[k]));
                    Check(tally, "windingStairs " + i, b["result"], actual, true);
                }
                else if (fn == "windingTread") Check(tally, "windingTread " + i, b["result"], Terrain.WindingTread(WindingOf(b["spec"]), D(b["step"]), ND(b["radius"])), true);
                else Check(tally, "wallLine " + i, b["result"], SpecDump(Terrain.WallLine(Arr(b["a"]), Arr(b["b"]), D(b["thickness"]), 0, 2, "w")), true);
            }
            TestContext.Out.WriteLine("terrain builders: " + builders.Count + " cases; " + tally);
        }

        // ================================================================ ballistics

        internal static Projectile ProjectileOf(DataNode n)
        {
            var p = new Projectile { Kg = D(n["kg"]), Velocity = D(n["velocity"]) };
            if (n.Has("calibre")) p.Calibre = D(n["calibre"]);
            if (n.Has("area")) p.Area = D(n["area"]);
            if (n.Has("density")) p.Density = D(n["density"]);
            if (n.Has("bc")) p.Bc = D(n["bc"]);
            if (n.Has("curve")) p.Curve = n["curve"].Text();
            if (n.Has("curveCd")) p.CurveCd = D(n["curveCd"]);
            return p;
        }

        private static object SpecValue(BallisticsSpec b, BallGunSpec g, bool gun, string path)
        {
            if (gun && path == "lead") return g.Lead;
            switch (path)
            {
                case "gravity": return b.Gravity;
                case "lead": return b.Lead;
                case "bcUnit": return b.BcUnit;
                case "air.density": return b.AirDensity;
                case "air.sound": return b.AirSound;
                case "curves.sphere": return b.CurveSphere;
                case "curves.g1": return b.CurveG1;
                case "curves.g7": return b.CurveG7;
                case "step": return b.Step;
                case "chord": return b.Chord;
                case "cutoff.path": return b.CutoffPath;
                case "cutoff.spent": return b.CutoffSpent;
                case "cutoff.seconds": return b.CutoffSeconds;
                case "cutoff.beyond": return b.CutoffBeyond;
                case "judge.spread": return b.JudgeSpread;
                case "judge.short": return b.JudgeShort;
                case "ref.velocity": return g.RefVelocity;
                case "ref.barrel": return g.RefBarrel;
                case "ref.kg": return g.RefKg;
                case "ref.charge": return g.RefCharge;
                case "chargePower": return g.ChargePower;
                case "lengthPower": return g.LengthPower;
                case "wander": return g.Wander;
                case "sighting": return g.Sighting;
                case "pointing": return g.Pointing;
                default: throw new ArgumentException("no such leaf " + path);
            }
        }

        private static object Rows(double[][] rows)
        {
            var list = new List<object>();
            for (int i = 0; i < rows.Length; i++) list.Add(rows[i]);
            return list;
        }

        [Test]
        public void BallisticsTablesAreTheJsValuesBitForBit()
        {
            var tally = new Tally();
            DataNode spec = Golden["ballistics"]["spec"];
            DataNode[] groups = { spec["ballistics"], spec["ballGun"] };
            int leaves = 0;
            foreach (DataNode group in groups)
            {
                for (int i = 0; i < group.Count; i++)
                {
                    string path = group[i]["path"].Text();
                    object value = SpecValue(Loaded.Ballistics, Loaded.BallGun, group == groups[1], path);
                    if (value is double[][] rows) value = Rows(rows);
                    Check(tally, path, group[i]["value"], value, false);
                    leaves++;
                }
            }
            Assert.That(leaves, Is.EqualTo(spec["ballistics"].Count + spec["ballGun"].Count));
            TestContext.Out.WriteLine("ballistics tables: " + leaves + " leaves; " + tally);
        }

        private static object ChordsOf(List<FlightChord> chords)
        {
            var list = new List<object>();
            for (int i = 0; i < chords.Count; i++) list.Add(ChordOf(chords[i]));
            return list;
        }

        private static Dictionary<string, object> ChordOf(FlightChord c) => Obj("from", c.From, "to", c.To, "speeds", c.Speeds, "time", c.Time, "path", c.Path);

        private static object RunBallisticsOp(BallisticsSpec b, BallGunSpec g, OrderedMap<string, Projectile> projectiles, string op, DataNode a)
        {
            switch (op)
            {
                case "dragCoefficient": return Ballistics.DragCoefficient(b.Curve(a[0].Text()), D(a[1]));
                case "dragCoefficientNumber": return Ballistics.DragCoefficient(D(a[0]), D(a[1]));
                case "dragRate": return Ballistics.DragRate(b, projectiles[a[0].Text()], D(a[1]));
                case "projectileSize": return Obj("area", Ballistics.ProjectileArea(b, projectiles[a[0].Text()]), "calibre", Ballistics.ProjectileCalibre(b, projectiles[a[0].Text()]));
                case "flightStep":
                {
                    double[] v = Arr(a[1]);
                    double kept = Ballistics.FlightStep(b, projectiles[a[0].Text()], v, D(a[2]));
                    return Obj("kept", kept, "v", v);
                }
                case "traceFlight":
                case "traceFlightEnds":
                {
                    double floor = 0;
                    FlightBox within = null;
                    if (!a[3].IsNull)
                    {
                        if (a[3].Has("floor")) floor = D(a[3]["floor"]);
                        if (a[3].Has("within")) within = new FlightBox { HalfX = D(a[3]["within"]["halfX"]), HalfZ = D(a[3]["within"]["halfZ"]) };
                    }
                    List<FlightChord> chords = Ballistics.TraceFlight(b, projectiles[a[0].Text()], Arr(a[1]), Arr(a[2]), floor, within);
                    if (op == "traceFlight") return ChordsOf(chords);
                    return Obj("count", (double)chords.Count, "first", ChordOf(chords[0]), "last", ChordOf(chords[chords.Count - 1]));
                }
                case "rangeTable":
                {
                    RangeTable t = Ballistics.RangeTableOf(b, projectiles[a[0].Text()]);
                    return Obj("speed", t.Speed.ToArray(), "drop", t.Drop.ToArray(), "time", t.Time.ToArray());
                }
                case "atRange":
                {
                    RangeRow row = Ballistics.AtRange(b, projectiles[a[0].Text()], D(a[1]));
                    return row == null ? null : Obj("speed", row.Speed, "drop", row.Drop, "time", row.Time, "joules", row.Joules);
                }
                case "holdover": return Ballistics.Holdover(b, projectiles[a[0].Text()], D(a[1]));
                case "muzzleEnergy": return Ballistics.MuzzleEnergy(projectiles[a[0].Text()]);
                case "ballGunVelocity": return Ballistics.BallGunVelocity(g, new BallGunShot { Barrel = D(a[0]), Kg = D(a[1]), Charge = D(a[2]) });
                case "ballBore": return Ballistics.BallBore(g, D(a[0]));
                case "ballGunSpread": return Ballistics.BallGunSpread(g, D(a[0]), a[1].IsNull ? null : a[1].Text(), ND(a[2]));
                case "judgedShare": return Ballistics.JudgedShare(b, ND(a[0]) ?? 0.5, ND(a[1]) ?? 0);
                case "flatFall":
                {
                    FlatFall f = Ballistics.FlatFallOf(D(a[0]), D(a[1]), D(a[2]));
                    return Obj("fall", f.Fall, "slope", f.Slope);
                }
                default: throw new ArgumentException("unknown ballistics op " + op);
            }
        }

        [Test]
        public void BallisticsFunctionsMatchTheJs()
        {
            var tally = new Tally();
            var projectiles = new OrderedMap<string, Projectile>();
            DataNode named = Golden["ballistics"]["projectiles"];
            for (int i = 0; i < named.Count; i++) projectiles[named[i]["name"].Text()] = ProjectileOf(named[i]["projectile"]);
            DataNode ops = Golden["ballistics"]["ops"];
            int count = 0;
            for (int i = 0; i < ops.Count; i++)
            {
                DataNode op = ops[i];
                string name = op["op"].Text();
                string label = "ballistics op " + i + " " + name + " " + (op["args"].Count > 0 && op["args"][0].IsString && op["args"][0].Text().IndexOf(' ') < 0 ? op["args"][0].Text() : "");
                object actual = name == "rangeTableSample" ? SampleOf(Loaded.Ballistics, projectiles[op["args"][0].Text()], op["result"]) : RunBallisticsOp(Loaded.Ballistics, Loaded.BallGun, projectiles, name, op["args"]);
                Check(tally, label, op["result"], actual, op["tol"].Bool());
                count++;
            }
            TestContext.Out.WriteLine("ballistics: " + count + " ops; " + tally);
            Assert.That(tally.Exact + tally.Tol, Is.GreaterThan(5000));
        }

        // The sampled rows of a range table: the golden names the metres.
        private static object SampleOf(BallisticsSpec b, Projectile p, DataNode expected)
        {
            RangeTable t = Ballistics.RangeTableOf(b, p);
            var rows = new List<object>();
            for (int i = 0; i < expected["rows"].Count; i++)
            {
                int metre = (int)D(expected["rows"][i]["metre"]);
                rows.Add(Obj("metre", (double)metre, "speed", t.Speed[metre], "drop", t.Drop[metre], "time", t.Time[metre]));
            }
            return Obj("length", (double)t.Speed.Count, "rows", rows);
        }

        // ================================================================ overdraft

        private static FakeMan ManOf(bool player, bool overdraw, double stamina) => new FakeMan { Player = player, Overdraw = overdraw, Stamina = stamina };

        private static object RunOverdraftOp(string op, DataNode a)
        {
            switch (op)
            {
                case "overdraftDepth": return Overdraft.OverdraftDepth(Cfg, D(a[0]));
                case "fatigueScale": return Overdraft.FatigueScale(Cfg, D(a[0]));
                case "recoveryShare": return Overdraft.RecoveryShare(Cfg, D(a[0]));
                case "overdraftScreen": return Overdraft.OverdraftScreen(Cfg, D(a[0]));
                case "staminaBar":
                {
                    StaminaBar bar = Overdraft.StaminaBarOf(Cfg, D(a[0]));
                    return Obj("fill", bar.Fill, "debt", bar.Debt);
                }
                case "fadeOf":
                {
                    FakeMan man = ManOf(false, false, D(a[0]));
                    man.Blackout = ND(a[1]);
                    return Overdraft.FadeOf(Cfg, man);
                }
                case "overdraws":
                    return Overdraft.Overdraws(new FakeMan { Player = GoldenCompare.Truthy(a[0]), Overdraw = GoldenCompare.Truthy(a[1]) });
                case "drawStamina":
                {
                    FakeMan man = ManOf(a[0].Bool(), a[1].Bool(), D(a[2]));
                    man.FaintGrace = ND(a[4]);
                    Overdraft.DrawStamina(Cfg, man, D(a[3]));
                    return Obj("stamina", man.Stamina, "faintDue", man.FaintDue);
                }
                case "takeWind":
                {
                    FakeMan man = ManOf(false, false, D(a[0]));
                    man.WindDebt = ND(a[3]);
                    Overdraft.TakeWind(Cfg, man, D(a[1]), a[2].Bool());
                    return Obj("stamina", man.Stamina, "windDebt", man.WindDebt);
                }
                default: throw new ArgumentException("unknown overdraft op " + op);
            }
        }

        [Test]
        public void OverdraftFunctionsMatchTheJs()
        {
            var tally = new Tally();
            DataNode ops = Golden["overdraft"]["ops"];
            for (int i = 0; i < ops.Count; i++)
            {
                DataNode op = ops[i];
                Check(tally, "overdraft op " + i + " " + op["op"].Text(), op["result"], RunOverdraftOp(op["op"].Text(), op["args"]), op["tol"].Bool());
            }
            TestContext.Out.WriteLine("overdraft: " + ops.Count + " ops; " + tally);
            Assert.That(tally.Exact, Is.GreaterThan(800));
        }

        // ================================================================ press

        private static FakeMan BareMan(double id, double massKg, double[] slope)
            => new FakeMan { Id = (int)id, State = "up", Body = new FakeBody { MassKg = massKg }, Knock = new double[] { 0, 0, 0 }, RootVelocity = new double[] { 0, 0 }, GroundSlope = slope };

        private static object RunPressOp(string op, DataNode a)
        {
            switch (op)
            {
                case "slopeFall": return Press.SlopeFall(BareMan(0, 80, GoldenCompare.NArr(a[0])), D(a[1]), D(a[2]));
                case "slopeHold": return Press.SlopeHold(Cfg, BareMan(0, 80, GoldenCompare.NArr(a[0])), D(a[1]), D(a[2]));
                case "gripOf": return Press.GripOf(Cfg, BareMan(0, D(a[1]), GoldenCompare.NArr(a[0])), D(a[2]));
                case "slopeOf": return Press.SlopeOf(BareMan(0, 80, GoldenCompare.NArr(a[0])));
                default: throw new ArgumentException("unknown press op " + op);
            }
        }

        private static object PressOf(PressRecord p)
        {
            if (p == null) return null;
            var others = new double[p.Others.Count];
            return Obj("load", p.Load, "count", (double)p.Count, "others", others, "nx", p.Nx.ToArray(), "nz", p.Nz.ToArray(), "fx", p.Fx, "fz", p.Fz, "tx", p.Tx, "tz", p.Tz, "dx", p.Dx, "dz", p.Dz, "knock", p.Knock);
        }

        [Test]
        public void PressFunctionsMatchTheJsBitForBit()
        {
            var tally = new Tally();
            DataNode ops = Golden["press"]["ops"];
            for (int i = 0; i < ops.Count; i++) Check(tally, "press op " + i + " " + ops[i]["op"].Text(), ops[i]["result"], RunPressOp(ops[i]["op"].Text(), ops[i]["args"]), ops[i]["tol"].Bool());

            DataNode scenarios = Golden["press"]["scenarios"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                DataNode scenario = scenarios[s];
                DataNode menNode = scenario["men"];
                var men = new List<FakeMan>();
                var footings = new double[menNode.Count];
                for (int i = 0; i < menNode.Count; i++)
                {
                    DataNode m = menNode[i];
                    FakeMan man = BareMan(D(m["id"]), D(m["massKg"]), GoldenCompare.NArr(m["groundSlope"]));
                    man.State = m["state"].Text();
                    man.Mount = m["mount"].Bool();
                    man.Crawling = m["crawling"].Bool();
                    man.Air = m["air"].Bool();
                    man.Dormant = m["dormant"].Bool();
                    man.RootVelocity = GoldenCompare.NArr(m["rootVelocity"]);
                    men.Add(man);
                    footings[i] = D(m["footing"]);
                }
                var world = new FakeWorld { Fighters = men };
                double dt = D(scenario["dt"]);
                double decay = D(scenario["decay"]);
                DataNode steps = scenario["steps"];
                for (int step = 0; step < steps.Count; step++)
                {
                    DataNode plan = steps[step];
                    string where = "press scenario " + s + " step " + step;
                    for (int c = 0; c < plan["contacts"].Count; c++)
                    {
                        DataNode contact = plan["contacts"][c];
                        Press.RecordContact(world, men[(int)D(contact["a"])], men[(int)D(contact["b"])], Arr(contact["normal"]), D(contact["depth"]));
                    }
                    Check(tally, where + " pairs", plan["worldAfterRecord"], Obj("pairs", (double)world.Press.Pairs.Count, "list", (double)world.Press.List.Count), false);
                    for (int i = 0; i < men.Count; i++)
                    {
                        DataNode drive = plan["drives"][i];
                        if (!drive.IsNull) Press.SetDrive(Cfg, men[i], Arr(drive["wanted"]), D(drive["pace"]));
                    }
                    Press.SolvePress(Cfg, world, dt, man => footings[men.IndexOf((FakeMan)man)]);
                    Check(tally, where + " cleared", plan["afterPairs"], (double)world.Press.Pairs.Count, false);
                    Check(tally, where + " cleared list", plan["afterList"], (double)world.Press.List.Count, false);
                    for (int i = 0; i < men.Count; i++)
                    {
                        DataNode want = plan["result"][i];
                        PressRecord record = men[i].Press;
                        object press = PressOf(record);
                        if (record != null)
                        {
                            var others = new double[record.Others.Count];
                            for (int k = 0; k < others.Length; k++) others[k] = men.IndexOf((FakeMan)record.Others[k]);
                            ((Dictionary<string, object>)press)["others"] = others;
                        }
                        Check(tally, where + " man " + i + " press", want["press"], press, false);
                        Check(tally, where + " man " + i + " knock", want["knock"], men[i].Knock, false);
                        Check(tally, where + " man " + i + " carried", want["carried"], Press.Carried(Cfg, men[i]), false);
                        Check(tally, where + " man " + i + " hemmed", want["hemmed"], Press.Hemmed(men[i]), false);
                    }
                    for (int i = 0; i < men.Count; i++)
                    {
                        var decayed = new double[men[i].Knock.Length];
                        for (int k = 0; k < decayed.Length; k++) decayed[k] = men[i].Knock[k] * decay;
                        men[i].Knock = decayed;
                    }
                }
                DataNode blocks = scenario["blocks"];
                for (int b = 0; b < blocks.Count; b++)
                {
                    double[] wanted = Arr(blocks[b]["wanted"]);
                    Press.BlockStep(men[(int)D(blocks[b]["man"])], wanted, Arr(blocks[b]["facing"]));
                    Check(tally, "press scenario " + s + " block " + b, blocks[b]["result"], wanted, false);
                }
            }
            TestContext.Out.WriteLine("press: " + ops.Count + " ops, " + scenarios.Count + " scenarios; " + tally);
            Assert.That(tally.Exact, Is.GreaterThan(2000));
        }
    }
}
