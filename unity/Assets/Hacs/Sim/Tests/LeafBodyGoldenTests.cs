using System;
using System.Collections.Generic;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The leaf body modules (C4a: aging.js, physiology.js, maiming.js, armourkinds.js, coverage.js) against the JS (Tools~/golden/leafbody.mjs -> Tests/Golden/leafbody.json).
    /// EXACT (float64 bits; strings and integers equal): every table leaf and key order, ageCurve, ageing, restingMetabolism, metabolicAge, starvation, sprintTime,
    /// brokenLevel, bloodMl, bleedingNow/Fast, shockOf, playerStun, pieceMaterial, coverageOf, piecesAt, mostStuff, coveredShare, coverageKnown, and the table lookups.
    /// TOLERANT (1e-9 relative, with a floor of 1e-12 absolute for values that cancel to near zero): what goes through a transcendental, where System.Math's pow, log and
    /// exp need not equal V8's last bit: greyShare, greyedHair is exact (its rounding), exerciseHours, baselineLean, dailyExpenditure, settleComposition, caloriesForWeight,
    /// caloriesForBodyFat, calorieRange, boneTScore, deriveStats, inputsForProfile, openArtery's rate, stepVessels, feelShock's shock. Each tolerant test writes how many of its
    /// values came out bit-identical anyway.
    /// </summary>
    public class LeafBodyGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("leafbody");
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // ---- comparing --------------------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public int Compared;
            public int Identical;
        }

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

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

        private static void Report(string group, Tally tally) =>
            TestContext.Out.WriteLine(group + ": " + tally.Compared + " values at 1e-9, " + tally.Identical + " bit-identical");

        private static double Num(DataNode n) => SimFiles.Double(n);

        private static double? NumOrNull(DataNode n, string key) => n.Has(key) && !n[key].IsNull ? Num(n[key]) : (double?)null;

        private static BodyInputs InputsOf(DataNode n)
        {
            var inputs = new BodyInputs
            {
                Sex = n.Has("sex") ? n["sex"].Text() : null,
                HeightCm = n.Has("heightCm") ? Num(n["heightCm"]) : double.NaN,
                Age = NumOrNull(n, "age"),
                Exercise = NumOrNull(n, "exercise"),
                Calories = NumOrNull(n, "calories"),
                Frame = n.Has("frame") ? n["frame"].Text() : null,
                HasBuild = n.Has("build"),
            };
            return inputs;
        }

        private static double? FrameOf(DataNode entry) => entry["frameLean"].IsNull ? (double?)null : Num(entry["frameLean"]);

        // ---- tables -----------------------------------------------------------------------------------------------------------------------------

        private sealed class Found
        {
            public readonly List<string[]> Leaves = new List<string[]>(); // path, kind
            public readonly List<object> Values = new List<object>();
            public readonly List<string> Objects = new List<string>();
            public readonly List<string[]> ObjectKeys = new List<string[]>();
            public readonly List<string> Arrays = new List<string>();
            public readonly List<int> ArrayLengths = new List<int>();

            public void Leaf(string path, string kind, object value) { Leaves.Add(new[] { path, kind }); Values.Add(value); }

            public void Object(string path, string[] keys) { Objects.Add(path); ObjectKeys.Add(keys); }

            public void Array(string path, int length) { Arrays.Add(path); ArrayLengths.Add(length); }
        }

        // The walk of Tools~/golden/leafbody.mjs `walk`, over a generated table.
        private static void WalkTable(TableObject o, string path, Found found)
        {
            found.Object(path, o.Keys());
            string[] keys = o.Keys();
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i], at = path + "." + key;
                if (o.Num(key).HasValue) found.Leaf(at, "num", o.Num(key).Value);
                else if (o.Str(key) != null) found.Leaf(at, "str", o.Str(key));
                else if (o.Bool(key).HasValue) found.Leaf(at, "bool", o.Bool(key).Value);
                else if (o.Arr(key) != null) found.Leaf(at, "arr", o.Arr(key));
                else if (o.Arr2(key) != null)
                {
                    double[][] rows = o.Arr2(key);
                    found.Array(at, rows.Length);
                    for (int r = 0; r < rows.Length; r++) found.Leaf(at + "[" + r + "]", "arr", rows[r]);
                }
                else if (o.StrArr(key) != null)
                {
                    WalkStrings(o.StrArr(key), at, found);
                }
                else if (o.Obj(key) != null) WalkTable(o.Obj(key), at, found);
                else if (o.Objs(key) != null) WalkList(o.Objs(key), at, found);
                else Assert.Fail(at + " holds nothing");
            }
        }

        private static void WalkStrings(string[] items, string path, Found found)
        {
            found.Array(path, items.Length);
            for (int e = 0; e < items.Length; e++) found.Leaf(path + "[" + e + "]", "str", items[e]);
        }

        private static void WalkList(TableObject[] items, string path, Found found)
        {
            found.Array(path, items.Length);
            for (int e = 0; e < items.Length; e++) WalkTable(items[e], path + "[" + e + "]", found);
        }

        // The same walk over the data file's tree (ARMOR_KINDS).
        private static void WalkNode(DataNode n, string path, Found found)
        {
            if (n.IsNumber) found.Leaf(path, "num", n.Number());
            else if (n.IsString) found.Leaf(path, "str", n.Text());
            else if (n.IsBool) found.Leaf(path, "bool", n.Bool());
            else if (n.IsNull) found.Leaf(path, "null", null);
            else if (n.IsArray)
            {
                bool numbers = true;
                for (int i = 0; i < n.Count; i++) if (!n[i].IsNumber) numbers = false;
                if (numbers)
                {
                    var values = new double[n.Count];
                    for (int i = 0; i < values.Length; i++) values[i] = n[i].Number();
                    found.Leaf(path, "arr", values);
                }
                else
                {
                    found.Array(path, n.Count);
                    for (int i = 0; i < n.Count; i++) WalkNode(n[i], path + "[" + i + "]", found);
                }
            }
            else
            {
                var keys = new List<string>();
                foreach (var pair in n.Members) keys.Add(pair.Key); // js-for-of
                found.Object(path, keys.ToArray());
                for (int i = 0; i < keys.Count; i++) WalkNode(n[keys[i]], path + "." + keys[i], found);
            }
        }

        private static Found WalkAll()
        {
            var found = new Found();
            LeafBodyTables leaf = T.LeafBody;
            WalkTable(leaf.Ageing, "AGEING", found);
            WalkTable(leaf.Greying, "GREYING", found);
            WalkTable(leaf.Physiology, "PHYSIOLOGY", found);
            WalkTable(leaf.Stats, "STATS", found);
            WalkList(leaf.ReferenceProfiles, "REFERENCE_PROFILES", found);
            WalkTable(leaf.Maiming, "MAIMING", found);
            var arm = new List<string>();
            foreach (string cut in leaf.ArmCuts) arm.Add(cut); // js-for-of
            WalkStrings(arm.ToArray(), "ARM_CUTS", found);
            var legs = new List<string>();
            foreach (string cut in leaf.LegCuts) legs.Add(cut); // js-for-of
            WalkStrings(legs.ToArray(), "LEG_CUTS", found);
            DataNode kinds = Data.Parse(SimFiles.Read("Data", "armourkinds.json"), "armourkinds.json")["tables"]["ARMOR_KINDS"];
            WalkNode(kinds, "ARMOR_KINDS", found);
            WalkTable(leaf.ArmourCover, "ARMOUR_COVER", found);
            WalkTable(leaf.EdgeTurns, "EDGE_TURNS", found);
            WalkTable(leaf.CoveredStuff, "COVERED_STUFF", found);
            return found;
        }

        [Test]
        public void EveryTableLeafIsTheJsValueBitForBitAndEveryObjectHasTheJsKeysInOrder()
        {
            Found found = WalkAll();
            DataNode leaves = Golden["tables"]["leaves"];
            Assert.That(leaves.Count, Is.GreaterThan(3000));
            Assert.That(found.Leaves.Count, Is.EqualTo(leaves.Count), "the number of leaves");
            for (int i = 0; i < leaves.Count; i++)
            {
                DataNode leaf = leaves[i];
                string path = leaf["path"].Text();
                Assert.That(found.Leaves[i][0], Is.EqualTo(path), "leaf " + i);
                Assert.That(found.Leaves[i][1], Is.EqualTo(leaf["kind"].Text()), path);
                switch (leaf["kind"].Text())
                {
                    case "num": Assert.That(SimFiles.Canonical((double)found.Values[i]), Is.EqualTo(SimFiles.Bits(leaf["value"])), path); break;
                    case "str": Assert.That(found.Values[i], Is.EqualTo(leaf["value"].Text()), path); break;
                    case "bool": Assert.That(found.Values[i], Is.EqualTo(leaf["value"].Bool()), path); break;
                    case "null": Assert.That(found.Values[i], Is.Null, path); break;
                    default:
                        var array = (double[])found.Values[i];
                        Assert.That(array.Length, Is.EqualTo(leaf["value"].Count), path);
                        for (int e = 0; e < array.Length; e++) Assert.That(SimFiles.Canonical(array[e]), Is.EqualTo(SimFiles.Bits(leaf["value"][e])), path + "[" + e + "]");
                        break;
                }
            }
            DataNode objects = Golden["tables"]["objects"];
            Assert.That(found.Objects.Count, Is.EqualTo(objects.Count), "the number of objects");
            for (int i = 0; i < objects.Count; i++)
            {
                Assert.That(found.Objects[i], Is.EqualTo(objects[i]["path"].Text()), "object " + i);
                string[] keys = found.ObjectKeys[i];
                Assert.That(keys.Length, Is.EqualTo(objects[i]["keys"].Count), objects[i]["path"].Text());
                for (int k = 0; k < keys.Length; k++) Assert.That(keys[k], Is.EqualTo(objects[i]["keys"][k].Text()), objects[i]["path"].Text());
            }
            DataNode arrays = Golden["tables"]["arrays"];
            Assert.That(found.Arrays.Count, Is.EqualTo(arrays.Count), "the number of non-number arrays");
            for (int i = 0; i < arrays.Count; i++)
            {
                Assert.That(found.Arrays[i], Is.EqualTo(arrays[i]["path"].Text()), "array " + i);
                Assert.That(found.ArrayLengths[i], Is.EqualTo(arrays[i]["length"].Int()), arrays[i]["path"].Text());
            }
        }

        [Test]
        public void TheArmourKindsAreInTheJsOrderAndLookUpByName()
        {
            string[] names = T.LeafBody.ArmorKinds.Names();
            Assert.That(names.Length, Is.EqualTo(77));
            DataNode objects = Golden["tables"]["objects"];
            string[] expected = null;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i]["path"].Text() != "ARMOR_KINDS") continue;
                expected = new string[objects[i]["keys"].Count];
                for (int k = 0; k < expected.Length; k++) expected[k] = objects[i]["keys"][k].Text();
            }
            Assert.That(names, Is.EqualTo(expected));
            DataNode lookups = Golden["kindLookups"];
            for (int i = 0; i < lookups.Count; i++)
            {
                string kind = lookups[i]["kind"].IsNull ? null : lookups[i]["kind"].Text();
                Assert.That(T.LeafBody.ArmorKinds.Kind(kind) != null, Is.EqualTo(lookups[i]["has"].Bool()), "kind " + (kind ?? "undefined"));
            }
        }

        // ---- aging ------------------------------------------------------------------------------------------------------------------------------

        private static double[][] CurveOf(string table)
        {
            AgeingTable a = T.LeafBody.Ageing;
            int dot = table.IndexOf('.');
            if (dot < 0) return a.Arr2(table);
            string head = table.Substring(0, dot), tail = table.Substring(dot + 1);
            Assert.That(head, Is.EqualTo("bone"));
            return a.Bone.Arr2(tail);
        }

        [Test]
        public void AgeCurveIsExactOnEveryCurveOfTheTable()
        {
            DataNode cases = Golden["ageCurve"];
            Assert.That(cases.Count, Is.GreaterThan(700));
            for (int i = 0; i < cases.Count; i++)
                Exact(Aging.AgeCurve(CurveOf(cases[i]["table"].Text()), Num(cases[i]["age"]), Num(cases[i]["exercise"])), cases[i]["value"], "ageCurve " + i + " " + cases[i]["table"].Text());
        }

        [Test]
        public void AgeCurveOnOddCurvesIsExact()
        {
            DataNode cases = Golden["oddCurves"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode p = cases[i]["points"];
                var points = new double[p.Count][];
                for (int r = 0; r < points.Length; r++) points[r] = new[] { Num(p[r][0]), Num(p[r][1]), Num(p[r][2]) };
                Exact(Aging.AgeCurve(points, Num(cases[i]["age"]), Num(cases[i]["exercise"])), cases[i]["value"], "odd curve " + i);
            }
        }

        [Test]
        public void AgeingIsExact()
        {
            DataNode cases = Golden["ageing"];
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i], opts = c["opts"];
                AgeingResult r = Aging.Ageing(T, InputsOf(c["inputs"]), opts.Has("bodyFat") ? Num(opts["bodyFat"]) : 0.15, opts.Has("starving") ? Num(opts["starving"]) : 0);
                string where = "ageing " + i;
                Exact(r.Muscle, c["result"]["muscle"], where + " muscle");
                Exact(r.Strength, c["result"]["strength"], where + " strength");
                Exact(r.Fast, c["result"]["fast"], where + " fast");
                Exact(r.Joints, c["result"]["joints"], where + " joints");
                Exact(r.Aerobic, c["result"]["aerobic"], where + " aerobic");
                Exact(r.Bone, c["result"]["bone"], where + " bone");
                Exact(r.Stoop, c["result"]["stoop"], where + " stoop");
            }
        }

        [Test]
        public void GreyShareToleratesThePowOfTheRuntime()
        {
            DataNode cases = Golden["greyShare"];
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++) Close(Aging.GreyShare(T, Num(cases[i]["age"])), cases[i]["value"], "greyShare " + i, tally);
            Report("greyShare", tally);
        }

        [Test]
        public void GreyedHairIsTheSameStringEvenThroughThePow()
        {
            DataNode cases = Golden["greyedHair"];
            Assert.That(cases.Count, Is.GreaterThan(100));
            for (int i = 0; i < cases.Count; i++)
                Assert.That(Aging.GreyedHair(T, cases[i]["natural"].Text(), Num(cases[i]["age"])), Is.EqualTo(cases[i]["value"].Text()), "greyedHair " + i + " " + cases[i]["natural"].Text() + " at " + cases[i]["age"].Text());
        }

        // ---- physiology -------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void ExactPhysiologyWithoutATranscendental()
        {
            DataNode cases = Golden["restingMetabolism"];
            for (int i = 0; i < cases.Count; i++) Exact(Physiology.RestingMetabolism(T, Num(cases[i]["lean"]), Num(cases[i]["fat"])), cases[i]["rmr"], "restingMetabolism " + i);
            cases = Golden["metabolicAge"];
            for (int i = 0; i < cases.Count; i++) Exact(Physiology.MetabolicAge(T, cases[i]["age"].IsNull ? (double?)null : Num(cases[i]["age"])), cases[i]["value"], "metabolicAge " + i);
            cases = Golden["starvation"];
            for (int i = 0; i < cases.Count; i++) Exact(Physiology.Starvation(T, InputsOf(cases[i]["inputs"]), Num(cases[i]["bodyFat"])), cases[i]["value"], "starvation " + i);
            cases = Golden["sprintTime"];
            for (int i = 0; i < cases.Count; i++) Exact(Physiology.SprintTime(Num(cases[i]["maxForce"]), Num(cases[i]["topSpeed"]), Num(cases[i]["mass"])), cases[i]["value"], "sprintTime " + i);
        }

        [Test]
        public void PhysiologyThroughALogOrAPowIsWithinNineDigits()
        {
            var tally = new Tally();
            DataNode cases = Golden["exerciseHours"];
            for (int i = 0; i < cases.Count; i++) Close(Physiology.ExerciseHours(T, Num(cases[i]["level"])), cases[i]["value"], "exerciseHours " + i, tally);
            cases = Golden["baselineLean"];
            for (int i = 0; i < cases.Count; i++)
            {
                double? frame = FrameOf(cases[i]);
                BodyInputs inputs = InputsOf(cases[i]["inputs"]);
                Close(frame.HasValue ? Physiology.BaselineLean(T, inputs, frame.Value) : Physiology.BaselineLean(T, inputs), cases[i]["value"], "baselineLean " + i, tally);
            }
            cases = Golden["dailyExpenditure"];
            for (int i = 0; i < cases.Count; i++)
                Close(Physiology.DailyExpenditure(T, InputsOf(cases[i]["inputs"]), Num(cases[i]["lean"]), Num(cases[i]["fat"])), cases[i]["value"], "dailyExpenditure " + i, tally);
            cases = Golden["boneTScore"];
            for (int i = 0; i < cases.Count; i++)
                Close(Physiology.BoneTScore(T, InputsOf(cases[i]["inputs"]), Num(cases[i]["weight"]), Num(cases[i]["bodyFat"])), cases[i]["value"], "boneTScore " + i, tally);
            Report("physiology (pow/log)", tally);
        }

        [Test]
        public void SettleCompositionIsTheJsBodyWithinNineDigitsAndTheSameWeeksAndCap()
        {
            DataNode cases = Golden["settleComposition"];
            Assert.That(cases.Count, Is.GreaterThan(80));
            var tally = new Tally();
            var cache = new SettleCache();
            for (int i = 0; i < cases.Count; i++)
            {
                double? frame = FrameOf(cases[i]);
                BodyInputs inputs = InputsOf(cases[i]["inputs"]);
                DataNode want = cases[i]["result"];
                string where = "settle " + i;
                // with the cache, asked twice (the second is the memo's copy), and without
                SettledBody body = frame.HasValue ? Physiology.SettleComposition(T, inputs, frame.Value) : Physiology.SettleComposition(T, inputs);
                SettledBody viaCache = frame.HasValue ? Physiology.SettleComposition(T, inputs, frame.Value, cache) : Physiology.SettleComposition(T, inputs, 1, cache);
                SettledBody again = frame.HasValue ? Physiology.SettleComposition(T, inputs, frame.Value, cache) : Physiology.SettleComposition(T, inputs, 1, cache);
                Assert.That(again, Is.Not.SameAs(viaCache), where + ": a copy each time");
                foreach (SettledBody each in new[] { body, viaCache, again })
                {
                    Close(each.Lean, want["lean"], where + " lean", tally);
                    Close(each.Fat, want["fat"], where + " fat", tally);
                    Close(each.Weight, want["weight"], where + " weight", tally);
                    Close(each.BodyFat, want["bodyFat"], where + " bodyFat", tally);
                    Close(each.Bmi, want["bmi"], where + " bmi", tally);
                    Close(each.Rmr, want["rmr"], where + " rmr", tally);
                    Close(each.Tdee, want["tdee"], where + " tdee", tally);
                    Exact(each.Weeks, want["weeks"], where + " weeks");
                    Assert.That(each.Capped, Is.EqualTo(want["capped"].IsNull ? null : want["capped"].Text()), where + " capped");
                }
            }
            Report("settleComposition", tally);
        }

        [Test]
        public void TheSettleCacheIsAMemoOnly()
        {
            var cache = new SettleCache();
            BodyInputs a = new BodyInputs { Sex = "male", HeightCm = 180, Age = 28, Exercise = 0.3, Calories = 2500 };
            SettledBody first = Physiology.SettleComposition(T, a, 1, cache);
            first.Fat = -1; // a caller changing its copy does not change the memo
            SettledBody second = Physiology.SettleComposition(T, a, 1, cache);
            Assert.That(second.Fat, Is.EqualTo(Physiology.SettleComposition(T, a, 1).Fat));
            BodyInputs zero = new BodyInputs { Sex = "male", HeightCm = 180, Age = 28, Exercise = 0, Calories = 2500 };
            BodyInputs negativeZero = new BodyInputs { Sex = "male", HeightCm = 180, Age = 28, Exercise = -0.0, Calories = 2500 };
            Physiology.SettleComposition(T, zero, 1, cache);
            Assert.That(cache.Count, Is.EqualTo(2));
            Physiology.SettleComposition(T, negativeZero, 1, cache); // the source's key text is "0" for both
            Assert.That(cache.Count, Is.EqualTo(2));
        }

        [Test]
        public void CaloriesAreTheJsWithinNineDigits()
        {
            var tally = new Tally();
            DataNode cases = Golden["caloriesForWeight"];
            for (int i = 0; i < cases.Count; i++)
            {
                double? frame = FrameOf(cases[i]);
                BodyInputs inputs = InputsOf(cases[i]["inputs"]);
                double weight = Num(cases[i]["weight"]);
                Close(frame.HasValue ? Physiology.CaloriesForWeight(T, inputs, weight, frame.Value) : Physiology.CaloriesForWeight(T, inputs, weight), cases[i]["value"], "caloriesForWeight " + i, tally);
            }
            cases = Golden["caloriesForBodyFat"];
            for (int i = 0; i < cases.Count; i++)
            {
                double? frame = FrameOf(cases[i]);
                BodyInputs inputs = InputsOf(cases[i]["inputs"]);
                double bodyFat = Num(cases[i]["bodyFat"]);
                Close(frame.HasValue ? Physiology.CaloriesForBodyFat(T, inputs, bodyFat, frame.Value) : Physiology.CaloriesForBodyFat(T, inputs, bodyFat), cases[i]["value"], "caloriesForBodyFat " + i, tally);
            }
            cases = Golden["calorieRange"];
            for (int i = 0; i < cases.Count; i++)
            {
                double? frame = FrameOf(cases[i]);
                BodyInputs inputs = InputsOf(cases[i]["inputs"]);
                double[] range = frame.HasValue ? Physiology.CalorieRange(T, inputs, frame.Value) : Physiology.CalorieRange(T, inputs);
                Assert.That(range.Length, Is.EqualTo(2));
                Close(range[0], cases[i]["value"][0], "calorieRange " + i + " low", tally);
                Close(range[1], cases[i]["value"][1], "calorieRange " + i + " high", tally);
            }
            Report("calories", tally);
        }

        private static StatsSeg SegmentOf(DataNode n) => new StatsSeg { Muscle = Num(n["muscle"]), Fat = Num(n["fat"]), SkinRadius = Num(n["skinRadius"]) };

        [Test]
        public void DeriveStatsIsTheJsWithinNineDigits()
        {
            DataNode cases = Golden["deriveStats"];
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode b = cases[i]["body"];
                DataNode s = b["segments"];
                BodyInputs inputs = InputsOf(b["inputs"]);
                inputs.HasBuild = b["hasBuild"].Bool();
                var comp = new SettledBody { Lean = Num(b["composition"]["lean"]), Fat = Num(b["composition"]["fat"]), Weight = Num(b["composition"]["weight"]), BodyFat = Num(b["composition"]["bodyFat"]), Bmi = Num(b["composition"]["bmi"]), Rmr = Num(b["composition"]["rmr"]), Tdee = Num(b["composition"]["tdee"]) };
                var body = new StatsBodyDouble
                {
                    Inputs = inputs, Composition = comp, FatKg = Num(b["fatKg"]), TScore = Num(b["tScore"]), MuscleKg = Num(b["muscleKg"]), StatureM = Num(b["statureM"]),
                    ThighLength = Num(b["thigh"]), ShankLength = Num(b["shank"]), BodyMassKg = NumOrNull(b, "bodyMassKg"), MassKg = NumOrNull(b, "massKg"), AgeQuality = NumOrNull(b, "ageQuality"),
                    LThigh = SegmentOf(s["lThigh"]), RThigh = SegmentOf(s["rThigh"]), LShank = SegmentOf(s["lShank"]), RShank = SegmentOf(s["rShank"]),
                    LUpperArm = SegmentOf(s["lUpperArm"]), RUpperArm = SegmentOf(s["rUpperArm"]), LForearm = SegmentOf(s["lForearm"]), RForearm = SegmentOf(s["rForearm"]), Trunk = SegmentOf(s["trunk"]),
                };
                DerivedStats r = Physiology.DeriveStats(T, body);
                DataNode want = cases[i]["result"];
                Assert.That(want.IsNull, Is.False, "deriveStats " + i + " threw in JS");
                string where = "deriveStats " + i + " ";
                Close(r.Weight, want["weight"], where + "weight", tally);
                Close(r.BodyFat, want["bodyFat"], where + "bodyFat", tally);
                Close(r.Lean, want["lean"], where + "lean", tally);
                Close(r.Fat, want["fat"], where + "fat", tally);
                Close(r.Bmi, want["bmi"], where + "bmi", tally);
                Close(r.Rmr, want["rmr"], where + "rmr", tally);
                Close(r.Tdee, want["tdee"], where + "tdee", tally);
                Close(r.TScore, want["tScore"], where + "tScore", tally);
                Close(r.Arm, want["arm"], where + "arm", tally);
                Close(r.Squat, want["squat"], where + "squat", tally);
                Close(r.Bench, want["bench"], where + "bench", tally);
                Close(r.Grip, want["grip"], where + "grip", tally);
                Close(r.Sprint, want["sprint"], where + "sprint", tally);
                Close(r.Impact, want["impact"], where + "impact", tally);
                Close(r.Starving, want["starving"], where + "starving", tally);
            }
            Report("deriveStats", tally);
        }

        [Test]
        public void InputsForProfileIsTheJsWithinNineDigits()
        {
            DataNode cases = Golden["inputsForProfile"];
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                ReferenceProfile profile = null;
                for (int p = 0; p < T.LeafBody.ReferenceProfiles.Length; p++) if (T.LeafBody.ReferenceProfiles[p].Key == cases[i]["profile"].Text()) profile = T.LeafBody.ReferenceProfiles[p];
                Assert.That(profile, Is.Not.Null);
                BodyInputs r = cases[i]["height"].IsNull ? Physiology.InputsForProfile(T, profile) : Physiology.InputsForProfile(T, profile, Num(cases[i]["height"]), Num(cases[i]["frameLean"]));
                DataNode want = cases[i]["result"];
                string where = "inputsForProfile " + i;
                Assert.That(r.Sex, Is.EqualTo(want["sex"].Text()), where);
                Assert.That(r.Frame, Is.EqualTo(want["frame"].Text()), where);
                Exact(r.HeightCm, want["heightCm"], where + " height");
                Exact(r.Age.Value, want["age"], where + " age");
                Close(r.Exercise.Value, want["exercise"], where + " exercise", tally);
                Close(r.Calories.Value, want["calories"], where + " calories", tally);
            }
            Report("inputsForProfile", tally);
        }

        // ---- maiming ----------------------------------------------------------------------------------------------------------------------------

        private static MaimFighter FighterOf(DataNode f)
        {
            var fighter = new MaimFighter
            {
                Body = new MaimBody { BodyMassKg = NumOrNull(f, "bodyMassKg"), MassKg = NumOrNull(f, "massKg"), Skill = NumOrNull(f, "skill"), Courage = NumOrNull(f, "courage") },
                Bleed = NumOrNull(f, "bleed"),
                Adrenaline = NumOrNull(f, "adrenaline"),
                State = f.Has("state") ? f["state"].Text() : null,
                MaimShock = NumOrNull(f, "maimShock"),
                MaimShockAt = NumOrNull(f, "maimShockAt"),
            };
            if (f.Has("vessels"))
            {
                fighter.Vessels = new List<FighterVessel>();
                DataNode list = f["vessels"];
                for (int i = 0; i < list.Count; i++)
                    fighter.Vessels.Add(new FighterVessel { Level = list[i]["level"].Text(), Rate = Num(list[i]["rate"]), Clot = Num(list[i]["clot"]), Clamped = list[i]["clamped"].Bool() });
            }
            return fighter;
        }

        [Test]
        public void BrokenLevelAndTheBloodAreExact()
        {
            DataNode cases = Golden["brokenLevel"];
            for (int i = 0; i < cases.Count; i++) Assert.That(Maiming.BrokenLevel(cases[i]["joint"].Text()), Is.EqualTo(cases[i]["value"].IsNull ? null : cases[i]["value"].Text()), cases[i]["joint"].Text());
            cases = Golden["bloodMl"];
            for (int i = 0; i < cases.Count; i++) Exact(Maiming.BloodMl(T, FighterOf(cases[i]["fighter"])), cases[i]["value"], "bloodMl " + i);
            cases = Golden["bleeding"];
            for (int i = 0; i < cases.Count; i++)
            {
                MaimFighter fighter = FighterOf(cases[i]["fighter"]);
                Exact(Maiming.BleedingNow(fighter), cases[i]["now"], "bleedingNow " + i);
                Assert.That(Maiming.BleedingFast(T, fighter), Is.EqualTo(cases[i]["fast"].Bool()), "bleedingFast " + i);
            }
            cases = Golden["shockOf"];
            for (int i = 0; i < cases.Count; i++)
            {
                MaimFighter fighter = FighterOf(cases[i]["fighter"]);
                string level = cases[i]["level"].Text();
                Exact(cases[i]["broken"].IsNull ? Maiming.ShockOf(T, fighter, level) : Maiming.ShockOf(T, fighter, level, cases[i]["broken"].Bool()), cases[i]["value"], "shockOf " + i);
            }
            cases = Golden["playerStun"];
            for (int i = 0; i < cases.Count; i++) Exact(Maiming.PlayerStun(T, FighterOf(cases[i]["fighter"]), Num(cases[i]["amount"])), cases[i]["value"], "playerStun " + i);
        }

        [Test]
        public void OpenArteryDrawsOnceUnlessTornAndKeepsTheVesselOnTheFighter()
        {
            DataNode cases = Golden["openArtery"];
            var tally = new Tally();
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                MaimFighter fighter = FighterOf(c["fighter"]);
                double draw = Num(c["draw"]);
                int calls = 0;
                string where = "openArtery " + i;
                if (c["result"].Has("throws"))
                {
                    Assert.Throws<InvalidOperationException>(() => Maiming.OpenArtery(T, fighter, c["level"].Text(), () => { calls++; return draw; }, c["ruin"].Bool()), where);
                    Assert.That(calls, Is.EqualTo(c["calls"].Int()), where + " draws before the throw");
                    continue;
                }
                FighterVessel vessel = Maiming.OpenArtery(T, fighter, c["level"].Text(), () => { calls++; return draw; }, c["ruin"].Bool());
                Assert.That(calls, Is.EqualTo(c["calls"].Int()), where + " draws");
                DataNode want = c["result"];
                Assert.That(vessel.Level, Is.EqualTo(want["vessel"]["level"].Text()), where);
                Assert.That(vessel.Clamped, Is.EqualTo(want["vessel"]["clamped"].Bool()), where + " clamped");
                Exact(vessel.Clot, want["vessel"]["clot"], where + " clot");
                Close(vessel.Rate, want["vessel"]["rate"], where + " rate", tally);
                Assert.That(fighter.Vessels.Count, Is.EqualTo(want["vessels"].Count), where + " vessels");
                Assert.That(fighter.Vessels[fighter.Vessels.Count - 1], Is.SameAs(vessel), where + " kept on him");
            }
            Report("openArtery", tally);
        }

        [Test]
        public void StepVesselsAndTheShockFadeAsTheJsDoesWithinNineDigits()
        {
            var tally = new Tally();
            DataNode cases = Golden["stepVessels"];
            for (int i = 0; i < cases.Count; i++)
            {
                MaimFighter fighter = FighterOf(cases[i]["fighter"]);
                DataNode steps = cases[i]["steps"];
                for (int s = 0; s < steps.Count; s++)
                {
                    string where = "stepVessels " + i + " step " + s;
                    double lost = Maiming.StepVessels(T, fighter, Num(steps[s]["dt"]));
                    Close(lost, steps[s]["lost"], where + " lost", tally);
                    int count = fighter.Vessels == null ? 0 : fighter.Vessels.Count;
                    Assert.That(count, Is.EqualTo(steps[s]["rates"].Count), where);
                    for (int v = 0; v < count; v++) Close(fighter.Vessels[v].Rate, steps[s]["rates"][v], where + " rate " + v, tally);
                    Close(Maiming.BleedingNow(fighter), steps[s]["now"], where + " now", tally);
                    Assert.That(Maiming.BleedingFast(T, fighter), Is.EqualTo(steps[s]["fast"].Bool()), where + " fast");
                }
            }
            cases = Golden["feelShock"];
            for (int i = 0; i < cases.Count; i++)
            {
                MaimFighter fighter = FighterOf(cases[i]["fighter"]);
                double time = Num(cases[i]["time"]);
                string where = "feelShock " + i;
                Close(Maiming.MaimFear(T, fighter, time), cases[i]["before"], where + " before", tally);
                Maiming.FeelShock(T, fighter, Num(cases[i]["amount"]), time);
                if (cases[i]["afterShock"].IsNull) Assert.That(fighter.MaimShock, Is.Null, where); else Close(fighter.MaimShock.Value, cases[i]["afterShock"], where + " shock", tally);
                Exact(fighter.MaimShockAt.Value, cases[i]["afterAt"], where + " at");
                Close(Maiming.MaimFear(T, fighter, time + 25), cases[i]["later"], where + " later", tally);
                Close(Maiming.MaimFear(T, fighter, time + 60), cases[i]["muchLater"], where + " much later", tally);
            }
            Report("stepVessels, feelShock", tally);
        }

        // ---- armourkinds and coverage -----------------------------------------------------------------------------------------------------------

        [Test]
        public void PieceMaterialIsExactOnEveryPaintOfTheTableAndOnOddOnes()
        {
            DataNode cases = Golden["pieceMaterial"];
            Assert.That(cases.Count, Is.GreaterThan(150));
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode paint = cases[i].Has("paint") ? cases[i]["paint"] : null;
                Assert.That(ArmourKinds.PieceMaterial(paint), Is.EqualTo(cases[i]["value"].IsNull ? null : cases[i]["value"].Text()), "pieceMaterial " + i + " " + (paint == null ? "undefined" : paint.Path));
            }
        }

        private static CoverOptions OptionsOf(DataNode o)
        {
            if (o.IsNull) return null;
            var options = new CoverOptions();
            if (o.Has("fists") && !o["fists"].IsNull) options.Fists = o["fists"].Text();
            if (o.Has("hands") && !o["hands"].IsNull) options.Hands = o["hands"].Text();
            if (o.Has("feet") && !o["feet"].IsNull) options.Feet = o["feet"].Text();
            if (o.Has("side")) options.Side = o["side"].Text();
            if (o.Has("also") && !o["also"].IsNull)
            {
                if (o["also"].IsString) { Assert.That(o["also"].Text(), Is.EqualTo("whole")); options.AlsoWhole = true; }
                else options.Also = AlsoOf(o["also"]);
            }
            if (o.Has("arms") && !o["arms"].IsNull) options.Arms = new ArmSleeves { UpperArm = o["arms"].Has("upperArm") ? o["arms"]["upperArm"] : null, Forearm = o["arms"].Has("forearm") ? o["arms"]["forearm"] : null };
            return options;
        }

        private static CoverAlso AlsoOf(DataNode n)
        {
            var also = new CoverAlso();
            foreach (var slot in n.Members) // js-for-of
            {
                var pieces = new AlsoPiece[slot.Value.Count];
                for (int i = 0; i < pieces.Length; i++)
                {
                    DataNode piece = slot.Value[i];
                    pieces[i] = slot.Key == "skirt"
                        ? new AlsoPiece { From = piece[0].Number(), Stuff = piece[1].Text() }
                        : new AlsoPiece { From = piece[0].Number(), To = piece[1].Number(), Stuff = piece[2].Text() };
                }
                also.Slots[slot.Key] = pieces;
            }
            return also;
        }

        private static readonly string[] Parts = { "trunk", "upperArm", "forearm", "thigh", "shank" };

        private static List<CoverPiece> PartOf(ArmourCover cover, string part)
        {
            switch (part)
            {
                case "trunk": return cover.Trunk;
                case "upperArm": return cover.UpperArm;
                case "forearm": return cover.Forearm;
                case "thigh": return cover.Thigh;
                default: return cover.Shank;
            }
        }

        private static void ExpectCover(ArmourCover cover, DataNode want, string where)
        {
            for (int p = 0; p < Parts.Length; p++)
            {
                List<CoverPiece> list = PartOf(cover, Parts[p]);
                DataNode expected = want[Parts[p]];
                Assert.That(list.Count, Is.EqualTo(expected.Count), where + " " + Parts[p] + " pieces");
                for (int i = 0; i < list.Count; i++)
                {
                    string at = where + " " + Parts[p] + "[" + i + "]";
                    Exact(list[i].From, expected[i][0], at + " from");
                    Exact(list[i].To, expected[i][1], at + " to");
                    Assert.That(list[i].Material, Is.EqualTo(expected[i][2].Text()), at + " material");
                    Assert.That(list[i].Slot, Is.EqualTo(expected[i][3].Text()), at + " slot");
                }
            }
            Assert.That(cover.Hand, Is.EqualTo(want["hand"].IsNull ? null : want["hand"].Text()), where + " hand");
            Assert.That(cover.Foot, Is.EqualTo(want["foot"].IsNull ? null : want["foot"].Text()), where + " foot");
        }

        private static ArmourCover CoverOf(DataNode n)
        {
            var cover = new ArmourCover();
            for (int p = 0; p < Parts.Length; p++)
            {
                DataNode list = n[Parts[p]];
                for (int i = 0; i < list.Count; i++) PartOf(cover, Parts[p]).Add(new CoverPiece { From = Num(list[i][0]), To = Num(list[i][1]), Material = list[i][2].Text(), Slot = list[i][3].Text() });
            }
            cover.Hand = n["hand"].IsNull ? null : n["hand"].Text();
            cover.Foot = n["foot"].IsNull ? null : n["foot"].Text();
            return cover;
        }

        [Test]
        public void CoverageOfIsExactForEveryKindEverySideTheKitsOwnAlsoAndTheSleevesOfOtherKits()
        {
            DataNode cases = Golden["coverageOf"];
            Assert.That(cases.Count, Is.GreaterThan(500));
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string kind = c["kind"].IsNull ? null : c["kind"].Text();
                ArmourCover cover = Coverage.CoverageOf(T, kind, OptionsOf(c["options"]));
                ExpectCover(cover, c["cover"], "coverageOf " + i + " " + c["label"].Text() + " " + (kind ?? "undefined"));
            }
        }

        [Test]
        public void PiecesAtMostStuffAndCoveredShareAreExact()
        {
            DataNode cases = Golden["coverQueries"];
            Assert.That(cases.Count, Is.GreaterThan(70));
            double[] ts = { 0, 0.0125, 0.2, 0.25, 0.5, 0.5000001, 0.75, 0.85, 0.94, 0.98, 1, 1.0000001, -0.5, double.NaN };
            string[] parts = { "trunk", "upperArm", "forearm", "thigh", "shank", "hand", "foot", "nonesuch" };
            for (int i = 0; i < cases.Count; i++)
            {
                ArmourCover cover = CoverOf(cases[i]["cover"]);
                for (int p = 0; p < parts.Length; p++)
                {
                    string where = "coverQueries " + i + " " + cases[i]["source"].Text() + " " + parts[p];
                    DataNode want = cases[i]["parts"][parts[p]];
                    if (want.Has("throws"))
                    {
                        Assert.Throws<InvalidOperationException>(() => Coverage.MostStuff(T, cover, parts[p]), where);
                        Assert.Throws<InvalidOperationException>(() => Coverage.CoveredShare(T, cover, parts[p]), where);
                        Assert.Throws<InvalidOperationException>(() => Coverage.PiecesAt(cover, parts[p], 0.5), where);
                        continue;
                    }
                    for (int q = 0; q < 2; q++)
                    {
                        cover.Quilted = q == 1;
                        Assert.That(Coverage.MostStuff(T, cover, parts[p]), Is.EqualTo(want["most"][q].IsNull ? null : want["most"][q].Text()), where + " mostStuff quilted " + (q == 1));
                    }
                    cover.Quilted = false;
                    Exact(Coverage.CoveredShare(T, cover, parts[p]), want["share"][0], where + " coveredShare");
                    Exact(Coverage.CoveredShare(T, cover, parts[p], true), want["share"][1], where + " coveredShare any");
                    Exact(Coverage.CoveredShare(T, cover, parts[p], false), want["share"][2], where + " coveredShare not any");
                    for (int k = 0; k < ts.Length; k++)
                    {
                        List<CoverPiece> found = Coverage.PiecesAt(cover, parts[p], ts[k]);
                        DataNode indexes = want["at"][k];
                        Assert.That(found.Count, Is.EqualTo(indexes.Count), where + " piecesAt " + ts[k]);
                        List<CoverPiece> list = parts[p] == "hand" || parts[p] == "foot" || parts[p] == "nonesuch" ? new List<CoverPiece>() : PartOf(cover, parts[p]);
                        for (int f = 0; f < found.Count; f++) Assert.That(list.IndexOf(found[f]), Is.EqualTo(indexes[f].Int()), where + " piecesAt " + ts[k] + " #" + f);
                    }
                }
            }
        }

        [Test]
        public void PiecesAtAMissingCoverAndCoverageKnown()
        {
            DataNode none = Golden["piecesAtNull"];
            Assert.That(Coverage.PiecesAt(null, "trunk", 0.5).Count, Is.EqualTo(none["null"].Int()));
            Assert.That(Coverage.PiecesAt(null, "hand", 0.5).Count, Is.EqualTo(none["undefined"].Int()));
            Assert.That(Coverage.MostStuff(T, null, "trunk"), Is.Null);
            Assert.That(none["mostNullCover"].IsNull, Is.True);
            Exact(Coverage.CoveredShare(T, null, "trunk"), none["shareNull"], "coveredShare of no cover");
            DataNode cases = Golden["coverageKnown"];
            for (int i = 0; i < cases.Count; i++)
            {
                string kind = cases[i]["kind"].IsNull ? null : cases[i]["kind"].Text();
                DataNode also = cases[i]["also"];
                bool whole = also.IsString;
                bool known = Coverage.CoverageKnown(T, kind, !also.IsNull && !whole ? new CoverAlso() : null, cases[i]["arms"].IsNull ? null : new ArmSleeves(), whole);
                Assert.That(known, Is.EqualTo(cases[i]["value"].Bool()), "coverageKnown " + i + " " + (kind ?? "undefined"));
            }
        }
    }
}
