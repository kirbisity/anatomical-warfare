using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The tables GT2 and GT3 generated where the C# once held them hand-typed (Tools~/gen-downup.mjs and the rest, srctables.mjs), against the JS
    /// (Tools~/golden/handtyped.mjs -> Tests/Golden/handtyped.json), by bits, leaf by leaf: every leaf of each source table is claimed by
    /// exactly one C# member (a field by its name, a lookup by its key), in the source's key order, or named here as held nowhere with why.
    /// A field's name is its path under the class's base, each key capitalised (`cold.shell.fat.k` -> ShellFatK) unless a rename says
    /// otherwise; a class the generator writes whole holds no other number. Every lookup by key or index is also tried on a key the table
    /// lacks, against what the source's own expression gives there (undefined, a throw).
    /// </summary>
    public class HandTypedGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("handtyped");
        private const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const BindingFlags Instances = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        // ---- the walk ----------------------------------------------------------------------------------------------------------------------------

        private static string Pascal(string key) => char.ToUpperInvariant(key[0]) + key.Substring(1);

        /// <summary>A path under a base as one field name: `shell.fat.k` -> ShellFatK.</summary>
        private static string Flat(string rel)
        {
            string[] parts = rel.Split('.');
            string name = "";
            for (int i = 0; i < parts.Length; i++) name += Pascal(parts[i]);
            return name;
        }

        private static bool Under(string path, string prefix) =>
            path == prefix || path.StartsWith(prefix + ".", StringComparison.Ordinal) || path.StartsWith(prefix + "[", StringComparison.Ordinal);

        /// <summary>One value against a leaf: a number by its bits (an int as the double it is), a string or a boolean equal.</summary>
        private static void Same(object actual, DataNode expected, string where)
        {
            switch (actual)
            {
                case double d:
                    Assert.That(SimFiles.Canonical(d), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(d, 17) + " vs " + expected.Text());
                    return;
                case int i:
                    Assert.That(SimFiles.Canonical(i), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + i + " vs " + expected.Text());
                    return;
                case bool b:
                    Assert.That(expected.IsBool, Is.True, where + ": the source's is not a boolean");
                    Assert.That(b, Is.EqualTo(expected.Bool()), where);
                    return;
                case string s:
                    Assert.That(expected.IsString && !expected.Text().Contains(" "), Is.True, where + ": the source's is not a string");
                    Assert.That(s, Is.EqualTo(expected.Text()), where);
                    return;
                default:
                    Assert.Fail(where + ": " + (actual == null ? "null" : actual.GetType().Name) + " where the source has " + expected.Text());
                    return;
            }
        }

        /// <summary>The fields of a type that hold a table's numbers: const or static readonly (or, for an instance, every field) of number, bool or string type.</summary>
        private static List<FieldInfo> NumberFields(Type type, BindingFlags flags)
        {
            var fields = new List<FieldInfo>();
            foreach (FieldInfo field in type.GetFields(flags))
            {
                Type t = field.FieldType;
                if (t != typeof(double) && t != typeof(int) && t != typeof(bool) && t != typeof(string)) continue;
                if (field.IsStatic && !field.IsLiteral && !field.IsInitOnly) continue;
                fields.Add(field);
            }
            Js.StableSort(fields, (a, b) => a.MetadataToken - b.MetadataToken);
            return fields;
        }

        /// <summary>The leaves of the source's tables, each claimed once.</summary>
        private sealed class Leaves
        {
            private readonly List<string> _paths = new List<string>();
            private readonly List<DataNode> _values = new List<DataNode>();
            private readonly List<bool> _claimed = new List<bool>();

            public Leaves(params string[] tables)
            {
                for (int t = 0; t < tables.Length; t++)
                {
                    DataNode list = Golden[tables[t]];
                    for (int i = 0; i < list.Count; i++)
                    {
                        _paths.Add(list[i][0].Text());
                        _values.Add(list[i][1]);
                        _claimed.Add(false);
                    }
                }
            }

            /// <summary>The leaves under a path, in the source's order (not yet claimed: a leaf claimed twice fails).</summary>
            private List<int> UnderPath(string prefix, string[] except)
            {
                var found = new List<int>();
                for (int i = 0; i < _paths.Count; i++)
                {
                    if (!Under(_paths[i], prefix)) continue;
                    bool skip = false;
                    if (except != null) for (int e = 0; e < except.Length; e++) skip |= Under(_paths[i], except[e]);
                    if (!skip) found.Add(i);
                }
                Assert.That(found.Count, Is.GreaterThan(0), prefix + ": no leaf of the source there");
                return found;
            }

            private DataNode Claim(int i)
            {
                Assert.That(_claimed[i], Is.False, _paths[i] + ": claimed twice");
                _claimed[i] = true;
                return _values[i];
            }

            /// <summary>The leaf at a path, claimed.</summary>
            public DataNode Leaf(string path)
            {
                int at = _paths.IndexOf(path);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), path + ": no such leaf in the source");
                return Claim(at);
            }

            /// <summary>The leaf at a path, not claimed (a second copy of a value checked against the same leaf).</summary>
            public DataNode Peek(string path)
            {
                int at = _paths.IndexOf(path);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), path + ": no such leaf in the source");
                return _values[at];
            }

            /// <summary>The keys of the object at a path, in order (the first segment of each leaf under it).</summary>
            public List<string> Keys(string prefix)
            {
                var keys = new List<string>();
                for (int i = 0; i < _paths.Count; i++)
                {
                    if (!Under(_paths[i], prefix) || _paths[i] == prefix) continue;
                    string rest = _paths[i].Substring(prefix.Length + 1);
                    int end = rest.IndexOfAny(new[] { '.', '[' });
                    string key = end < 0 ? rest : rest.Substring(0, end);
                    if (!keys.Contains(key)) keys.Add(key);
                }
                return keys;
            }

            /// <summary>The number of elements of the array at a path.</summary>
            public int Length(string prefix)
            {
                int n = 0;
                while (_paths.Exists(p => Under(p, prefix + "[" + n + "]"))) n++;
                return n;
            }

            /// <summary>
            /// The constants of `type` (const or static readonly): every leaf under `prefix` but those under `except` is the field of its
            /// flattened name (or `renames`' "rel=Name"; "*=Pre": every name prefixed), the fields in the leaves' order. Returns the type's
            /// number fields no leaf claimed: none for a class the generator writes whole, a length (`HorseBodyCount`) checked by the caller.
            /// </summary>
            public List<string> Class(Type type, string prefix, string[] except = null, params string[] renames) =>
                Fields(type, null, Statics, prefix, except, renames);

            /// <summary>The fields of a table instance, as Class.</summary>
            public List<string> Instance(object value, string prefix, string[] except = null, params string[] renames) =>
                Fields(value.GetType(), value, Instances, prefix, except, renames);

            /// <summary>One constant of `type` named `field` against the leaf at `path` (a module's single constant).</summary>
            public void Constant(Type type, string field, string path)
            {
                FieldInfo f = type.GetField(field, Statics);
                Assert.That(f != null && (f.IsLiteral || f.IsInitOnly), Is.True, type.Name + "." + field + ": no such constant");
                Same(f.GetValue(null), Leaf(path), path + " (" + type.Name + "." + field + ")");
            }

            private List<string> Fields(Type type, object owner, BindingFlags flags, string prefix, string[] except, string[] renames)
            {
                var named = new Dictionary<string, string>();
                for (int r = 0; r < renames.Length; r++) named[renames[r].Split('=')[0]] = renames[r].Split('=')[1];
                string pre = named.TryGetValue("*", out string all) ? all : "";
                List<FieldInfo> fields = NumberFields(type, flags);
                var names = new List<string>();
                for (int k = 0; k < fields.Count; k++) names.Add(fields[k].Name);
                List<int> leaves = UnderPath(prefix, except);
                int last = -1;
                var matched = new List<string>();
                for (int k = 0; k < leaves.Count; k++)
                {
                    string path = _paths[leaves[k]];
                    string rel = path.Substring(prefix.Length + 1);
                    string name = named.TryGetValue(rel, out string given) ? given : pre + Flat(rel);
                    int at = names.IndexOf(name);
                    Assert.That(at, Is.GreaterThanOrEqualTo(0), path + ": " + type.Name + " has no field " + name);
                    Assert.That(at, Is.GreaterThan(last), path + ": " + type.Name + "." + name + " out of the source's key order");
                    last = at;
                    matched.Add(name);
                    Same(fields[at].GetValue(owner), Claim(leaves[k]), path + " (" + type.Name + "." + name + ")");
                }
                var left = new List<string>();
                for (int k = 0; k < names.Count; k++) if (!matched.Contains(names[k])) left.Add(names[k]);
                return left;
            }

            /// <summary>
            /// A lookup by key: `read(key)` for every key of the object at `prefix` (each leaf of the key's value claimed by `check`), then for
            /// the golden's absent key (`absentOk` given the source's result there).
            /// </summary>
            public void Lookup(string prefix, Func<string, object> read, Action<object, string> check, Action<object, DataNode> absentOk)
            {
                List<string> keys = Keys(prefix);
                Assert.That(keys.Count, Is.GreaterThan(0), prefix + ": no keys");
                for (int k = 0; k < keys.Count; k++) check(read(keys[k]), prefix + "." + keys[k]);
                Absent(prefix, read, absentOk);
            }

            /// <summary>
            /// A lookup by index over the array at `prefix` (its rows' column `column`, or -1 for the elements themselves): `read(i)` for each,
            /// then for the golden's index past the end. Returns the array's length.
            /// </summary>
            public int Indexed(string prefix, int column, Func<int, object> read, Action<object, DataNode> absentOk)
            {
                int n = Length(prefix);
                Assert.That(n, Is.GreaterThan(0), prefix + ": no elements");
                for (int i = 0; i < n; i++)
                {
                    string path = prefix + "[" + i + "]" + (column >= 0 ? "[" + column + "]" : "");
                    Same(read(i), Leaf(path), path);
                }
                Absent(prefix, key => read(int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)), absentOk);
                return n;
            }

            private static void Absent(string prefix, Func<string, object> read, Action<object, DataNode> absentOk)
            {
                DataNode cases = Golden["absent"];
                int tried = 0;
                for (int i = 0; i < cases.Count; i++)
                {
                    if (cases[i][0].Text() != prefix) continue;
                    tried++;
                    DataNode result = cases[i][2];
                    string key = cases[i][1].IsString ? cases[i][1].Text() : SimFiles.Double(cases[i][1]).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (result.IsObject && result.Has("throws"))
                    {
                        Exception thrown = null;
                        try { read(key); }
                        catch (TargetInvocationException e) { thrown = e.InnerException; }
                        catch (Exception e) { thrown = e; }
                        Assert.That(thrown, Is.Not.Null, prefix + "[" + key + "]: the source throws (" + result["throws"].Text() + "), the C# does not");
                        continue;
                    }
                    absentOk(read(key), result);
                }
                Assert.That(tried, Is.GreaterThan(0), prefix + ": the golden tries no absent key");
            }

            /// <summary>Every leaf claimed, or named in `notHeld` ("path: why"): a leaf no C# member holds.</summary>
            public void Done(params string[] notHeld)
            {
                var left = new List<string>();
                for (int i = 0; i < _paths.Count; i++)
                {
                    if (_claimed[i]) continue;
                    bool named = false;
                    for (int n = 0; n < notHeld.Length; n++) named |= Under(_paths[i], notHeld[n].Split(':')[0]);
                    if (!named) left.Add(_paths[i]);
                }
                Assert.That(left, Is.Empty, "leaves of the source no C# member holds");
                for (int n = 0; n < notHeld.Length; n++)
                    Assert.That(_paths.Exists(p => Under(p, notHeld[n].Split(':')[0])), Is.True, notHeld[n] + ": the source has no such leaf");
            }
        }

        private static bool IsUndefined(DataNode n) => n.IsObject && n.Count == 1 && n.Has("u");

        private static void Undefined(object actual, DataNode expected, string where)
        {
            Assert.That(IsUndefined(expected), Is.True, where + ": the source's is not undefined");
            Assert.That(actual, Is.Null, where + ": the source's undefined");
        }

        private static void NaN(object actual, DataNode expected, string where)
        {
            Assert.That(IsUndefined(expected), Is.True, where + ": the source's is not undefined");
            Assert.That(actual is double d && double.IsNaN(d), Is.True, where + ": undefined in the source's arithmetic, NaN");
        }

        /// <summary>Whether `action` throws (a lookup past its end).</summary>
        private static bool Thrown(Action action)
        {
            try { action(); }
            catch (Exception) { return true; }
            return false;
        }

        private static object Call(Type type, string method, params object[] args)
        {
            MethodInfo m = type.GetMethod(method, Statics);
            Assert.That(m, Is.Not.Null, type.Name + "." + method);
            return m.Invoke(null, args);
        }

        /// <summary>A record against the source's object at `prefix`: each key a public field of its name; a field whose key the object lacks holds its default (null, false).</summary>
        private static void Record(Leaves leaves, object value, string prefix)
        {
            Assert.That(value, Is.Not.Null, prefix);
            List<string> keys = leaves.Keys(prefix);
            FieldInfo[] fields = value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public);
            for (int k = 0; k < keys.Count; k++)
                Assert.That(Array.Exists(fields, f => f.Name == Pascal(keys[k])), Is.True, prefix + "." + keys[k] + ": " + value.GetType().Name + " has no such field");
            for (int f = 0; f < fields.Length; f++)
            {
                string key = char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1);
                object v = fields[f].GetValue(value);
                if (keys.Contains(key)) Same(v, leaves.Leaf(prefix + "." + key), prefix + "." + key);
                else Assert.That(v == null || (v is bool b && !b), Is.True, prefix + "." + key + ": the source has no such key, the C# holds " + v);
            }
        }

        // ---- afflictions.js, quadruped.js (gen-downup.mjs) ------------------------------------------------------------------------------------

        [Test]
        public void AfflictIsTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("AFFLICT");
            Assert.That(leaves.Class(typeof(Afflictions.AfflictNausea), "AFFLICT.nausea", null, "retchEvery[0]=RetchEveryFrom", "retchEvery[1]=RetchEveryTo"), Is.Empty);
            Assert.That(leaves.Class(typeof(Afflictions.AfflictCold), "AFFLICT.cold", new[] { "AFFLICT.cold.dress", "AFFLICT.cold.ground.kinds", "AFFLICT.cold.ground.surfaces" }), Is.Empty);
            leaves.Lookup("AFFLICT.cold.dress", key => Afflictions.AfflictCold.Dress(key), (v, path) => Same(((double?)v).Value, leaves.Leaf(path), path),
                (v, expected) => Undefined(v, expected, "AFFLICT.cold.dress (absent)"));
            leaves.Lookup("AFFLICT.cold.ground.kinds", key => Afflictions.AfflictCold.GroundKindOf(key), (v, path) => Record(leaves, v, path),
                (v, expected) => Undefined(v, expected, "AFFLICT.cold.ground.kinds (absent)"));
            leaves.Lookup("AFFLICT.cold.ground.surfaces", key => Afflictions.AfflictCold.GroundSurface(key), (v, path) => Same(v, leaves.Leaf(path), path),
                (v, expected) => Undefined(v, expected, "AFFLICT.cold.ground.surfaces (absent)"));
            leaves.Done();
        }

        [Test]
        public void QuadrupedIsTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("QUADRUPED");
            leaves.Class(typeof(Quadruped), "QUADRUPED");
            leaves.Done();
        }

        // ---- fieldworks.js, levelmode/config.js wade, ladders.js, groundplan.js, stepover.js, walkfield.js, brush.js (gen-fieldtables.mjs) ----

        private static object Const(Type type, string name) => type.GetField(name, Statics).GetValue(null);

        private static void Throws(object actual, DataNode expected, string where) => Assert.Fail(where + ": the source throws, the C# returned " + actual);

        [Test]
        public void FieldTablesAreTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("FIELDWORKS", "LEVEL_CONFIG.wade", "LADDERS", "GROUND_PLAN", "PLAN_SHUT", "PLAN_MAN", "PLAN_HORSE", "PLAN_STEPS", "STEPOVER", "WALKFIELD",
                "WALK_NEAR", "WALK_STEPS", "BRUSH");
            Assert.That(leaves.Keys("FIELDWORKS"), Is.EqualTo(new[] { "stake", "wall", "horse", "climb", "face", "mud", "smother" }));
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Stakes), "FIELDWORKS.stake"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Walls), "FIELDWORKS.wall"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Horses), "FIELDWORKS.horse"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Climb), "FIELDWORKS.climb"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Face), "FIELDWORKS.face"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Mud), "FIELDWORKS.mud"), Is.Empty);
            Assert.That(leaves.Class(typeof(FieldWorksSpec.Smother), "FIELDWORKS.smother"), Is.Empty);

            // LEVEL_CONFIG.wade: FieldWorks' private Wade* (sole, tire, mire: level.js wadeGear's, not ported); its table by row.
            leaves.Class(typeof(FieldWorks), "LEVEL_CONFIG.wade", new[] { "LEVEL_CONFIG.wade.table", "LEVEL_CONFIG.wade.sole", "LEVEL_CONFIG.wade.tire", "LEVEL_CONFIG.wade.mire" }, "*=Wade");
            int rows = leaves.Indexed("LEVEL_CONFIG.wade.table", 0, k => Call(typeof(FieldWorks), "WadeDepth", k), (v, e) => Throws(v, e, "WadeDepth past the end"));
            leaves.Indexed("LEVEL_CONFIG.wade.table", 1, k => Call(typeof(FieldWorks), "WadeShare", k), (v, e) => Throws(v, e, "WadeShare past the end"));
            Assert.That(Const(typeof(FieldWorks), "WadeRows"), Is.EqualTo(rows), "WadeRows: the table's length");

            Assert.That(leaves.Class(typeof(LaddersSpec), "LADDERS", new[] { "LADDERS.climb", "LADDERS.queue" }), Is.Empty);
            Assert.That(leaves.Class(typeof(LaddersSpec.Climb), "LADDERS.climb"), Is.Empty);
            Assert.That(leaves.Class(typeof(LaddersSpec.Queue), "LADDERS.queue"), Is.Empty);

            Assert.That(leaves.Class(typeof(GroundPlanSpec), "GROUND_PLAN", new[] { "GROUND_PLAN.man", "GROUND_PLAN.horse", "GROUND_PLAN.horseBody", "GROUND_PLAN.steer" }),
                Is.EqualTo(new[] { "HorseBodyCount" }));
            Assert.That(leaves.Class(typeof(GroundPlanSpec.Horses), "GROUND_PLAN.horse"), Is.Empty);
            Assert.That(leaves.Class(typeof(GroundPlanSpec.Steer), "GROUND_PLAN.steer"), Is.Empty);
            int bodies = leaves.Indexed("GROUND_PLAN.horseBody", 0, k => GroundPlanSpec.HorseBodyAhead(k), (v, e) => Throws(v, e, "HorseBodyAhead past the end"));
            leaves.Indexed("GROUND_PLAN.horseBody", 1, k => GroundPlanSpec.HorseBodyRadius(k), (v, e) => Throws(v, e, "HorseBodyRadius past the end"));
            Assert.That(GroundPlanSpec.HorseBodyCount, Is.EqualTo(bodies), "HorseBodyCount: horseBody's length");
            leaves.Constant(typeof(GroundPlanFns), "PlanShut", "PLAN_SHUT");
            leaves.Constant(typeof(GroundPlanFns), "PlanMan", "PLAN_MAN");
            leaves.Constant(typeof(GroundPlanFns), "PlanHorse", "PLAN_HORSE");
            int steps = leaves.Indexed("PLAN_STEPS", 0, s => Call(typeof(GroundPlanFns), "PlanStepDi", s), (v, e) => Throws(v, e, "PlanStepDi past the end"));
            leaves.Indexed("PLAN_STEPS", 1, s => Call(typeof(GroundPlanFns), "PlanStepDj", s), (v, e) => Throws(v, e, "PlanStepDj past the end"));
            leaves.Indexed("PLAN_STEPS", 2, s => Call(typeof(GroundPlanFns), "PlanStepLength", s), (v, e) => Throws(v, e, "PlanStepLength past the end"));
            Assert.That(Const(typeof(GroundPlanFns), "PlanStepCount"), Is.EqualTo(steps), "PlanStepCount: PLAN_STEPS' length");

            Assert.That(leaves.Class(typeof(StepOverSpec), "STEPOVER", new[] { "STEPOVER.leap", "STEPOVER.attention", "STEPOVER.horse" }), Is.Empty);
            Assert.That(leaves.Class(typeof(StepOverSpec.Leap), "STEPOVER.leap"), Is.Empty);
            Assert.That(leaves.Class(typeof(StepOverSpec.Attention), "STEPOVER.attention"), Is.Empty);
            Assert.That(leaves.Class(typeof(StepOverSpec.Horses), "STEPOVER.horse"), Is.Empty);

            Assert.That(leaves.Class(typeof(WalkFieldSpec), "WALKFIELD"), Is.Empty);
            leaves.Constant(typeof(WalkFieldFns), "WalkNear", "WALK_NEAR");
            int walkSteps = leaves.Indexed("WALK_STEPS", 0, k => Call(typeof(WalkFieldFns), "WalkStepDi", k), (v, e) => Throws(v, e, "WalkStepDi past the end"));
            leaves.Indexed("WALK_STEPS", 1, k => Call(typeof(WalkFieldFns), "WalkStepDj", k), (v, e) => Throws(v, e, "WalkStepDj past the end"));
            Assert.That(Const(typeof(WalkFieldFns), "WalkStepCount"), Is.EqualTo(walkSteps), "WalkStepCount: WALK_STEPS' length");

            Assert.That(leaves.Class(typeof(BrushSpec), "BRUSH"), Is.Empty);
            leaves.Done("LEVEL_CONFIG.wade.sole: level.js wadeGear's, not ported", "LEVEL_CONFIG.wade.tire: the same", "LEVEL_CONFIG.wade.mire: the same",
                "GROUND_PLAN.man.room: WORLD.terrain.bodyRadius, which GroundPlanFns reads from the Config (gen-fieldtables.mjs checks it is that number)");
        }

        // ---- body.js, joints.js private constants (gen-bodyconsts.mjs) -------------------------------------------------------------------------

        [Test]
        public void BodyConstantsAreTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("SHARE", "DENSITY", "LENGTH", "NECK_RISE", "RIG_STATURE", "LIMB_BIND", "ASSISTED");
            List<string> tissues = leaves.Keys("SHARE");
            Assert.That(tissues, Is.EqualTo(new[] { "muscle", "bone", "fat", "other" }), "SHARE's rows: MuscleShare, BoneShare, FatShare, OtherShare");
            for (int t = 0; t < tissues.Count; t++)
            {
                FieldInfo field = typeof(Bodies).GetField(Pascal(tissues[t]) + "Share", Statics);
                Assert.That(field != null && field.IsInitOnly, Is.True, "Bodies." + Pascal(tissues[t]) + "Share");
                object row = field.GetValue(null);
                MethodInfo of = row.GetType().GetMethod("Of");
                string where = "SHARE." + tissues[t];
                leaves.Lookup(where, kind => of.Invoke(row, new object[] { kind }), (v, path) => Same(v, leaves.Leaf(path), path), (v, e) => NaN(v, e, where + " (absent)"));
            }
            leaves.Class(typeof(Bodies), "DENSITY", null, "muscle=MuscleDensity", "bone=BoneDensityKg", "fat=FatDensity", "other=OtherDensity");
            leaves.Class(typeof(Bodies), "LENGTH", null, "*=Length");
            leaves.Constant(typeof(Bodies), "NeckRise", "NECK_RISE");
            leaves.Constant(typeof(Bodies), "RigStature", "RIG_STATURE");
            leaves.Lookup("LIMB_BIND", kind => Call(typeof(Joints), "LimbBind", kind), (v, path) => Same(v, leaves.Leaf(path), path), (v, e) => NaN(v, e, "LIMB_BIND (absent)"));

            // ASSISTED: Bodies.AssistedPart(part) (its keys in order, AssistedPartCount of them) and AssistedJoint(part, index) (each part's
            // names, as P's indices, in its list's order, AssistedJointCount(part) of them); past either end, a throw (the source reads none).
            List<string> parts = leaves.Keys("ASSISTED");
            Assert.That(Const(typeof(Bodies), "AssistedPartCount"), Is.EqualTo(parts.Count), "AssistedPartCount: ASSISTED's keys");
            for (int p = 0; p < parts.Count; p++)
            {
                Assert.That(Call(typeof(Bodies), "AssistedPart", p), Is.EqualTo(parts[p]), "AssistedPart(" + p + ")");
                string list = "ASSISTED." + parts[p];
                int count = (int)Call(typeof(Bodies), "AssistedJointCount", p);
                Assert.That(count, Is.EqualTo(leaves.Length(list)), list + ": its length (AssistedJointCount(" + p + "))");
                for (int j = 0; j < count; j++)
                {
                    string name = leaves.Leaf(list + "[" + j + "]").Text();
                    FieldInfo index = typeof(P).GetField(Pascal(name), Statics);
                    Assert.That(index != null && index.IsLiteral, Is.True, list + "[" + j + "]: P has no " + name);
                    Assert.That(Call(typeof(Bodies), "AssistedJoint", p, j), Is.EqualTo((int)index.GetValue(null)), list + "[" + j + "]: " + name + " (AssistedJoint(" + p + ", " + j + "))");
                }
                Assert.That(Thrown(() => Call(typeof(Bodies), "AssistedJoint", p, count)), Is.True, "AssistedJoint(" + p + ", " + count + "): past the list's end");
            }
            Assert.That(Thrown(() => Call(typeof(Bodies), "AssistedPart", parts.Count)), Is.True, "AssistedPart past the end");
            Assert.That(Thrown(() => Call(typeof(Bodies), "AssistedJointCount", parts.Count)), Is.True, "AssistedJointCount past the end");
            leaves.Done();
        }

        // ---- display.js, life.js, arts.js, setpoint.js (gen-intenttables.mjs) ----------------------------------------------------------------

        [Test]
        public void IntentTablesAreTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("DISPLAY", "LIFE", "ART_MECHANICS", "BRACE_SWING");
            leaves.Class(typeof(DisplayFns), "DISPLAY");
            leaves.Class(typeof(LifeFns), "LIFE", new[] { "LIFE.periods" });
            leaves.Indexed("LIFE.periods", -1, i => Call(typeof(LifeFns), "Period", i), (v, e) => NaN(v, e, "Period past the end"));
            leaves.Class(typeof(Arts), "ART_MECHANICS", null, "hilt.knob=HiltKnobM");
            leaves.Constant(typeof(SetPoint), "BraceSwing", "BRACE_SWING");
            leaves.Done();

            // LIFE's second copy: Physics/Fighters.cs LifeTable (TA7's file, still hand-typed; GT's finding), checked against the same leaves.
            var life = new LifeTable();
            Assert.That(life.Periods.Length, Is.EqualTo(leaves.Length("LIFE.periods")), "LifeTable.Periods: LIFE.periods' length");
            for (int i = 0; i < life.Periods.Length; i++) Same(life.Periods[i], leaves.Peek("LIFE.periods[" + i + "]"), "LifeTable.Periods[" + i + "]");
            Same(life.BounceHzMin, leaves.Peek("LIFE.bounceHz.min"), "LifeTable.BounceHzMin");
            Same(life.BounceHzRange, leaves.Peek("LIFE.bounceHz.range"), "LifeTable.BounceHzRange");
            Same(life.FeintEvery, leaves.Peek("LIFE.feintEvery"), "LifeTable.FeintEvery");
        }

        // ---- handling.js, stancefit.js, crowdgrid.js (gen-handlingtables.mjs) -----------------------------------------------------------------

        [Test]
        public void HandlingTablesAreTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("HANDLING", "STANCE_FIT", "CROWD_GRID");
            var handling = new HandlingTable();
            Assert.That(leaves.Instance(handling, "HANDLING"), Is.Empty);
            var fit = new StanceFitTable();
            Assert.That(leaves.Keys("STANCE_FIT"), Is.EqualTo(new[] { "legs", "jointPower", "arms", "guardDrop", "spent", "kick" }), "STANCE_FIT's keys: Legs, Arms, Kick their classes");
            Assert.That(leaves.Instance(fit, "STANCE_FIT", new[] { "STANCE_FIT.legs", "STANCE_FIT.arms", "STANCE_FIT.kick" }), Is.Empty);
            Assert.That(leaves.Instance(fit.Legs, "STANCE_FIT.legs"), Is.Empty);
            Assert.That(leaves.Instance(fit.Arms, "STANCE_FIT.arms"), Is.Empty);
            Assert.That(leaves.Instance(fit.Kick, "STANCE_FIT.kick", new[] { "STANCE_FIT.kick.trained" }), Is.Empty);
            Assert.That(fit.Kick.Trained.Length, Is.EqualTo(leaves.Length("STANCE_FIT.kick.trained")), "StanceFitKick.Trained: kick.trained's length");
            for (int i = 0; i < fit.Kick.Trained.Length; i++) Same(fit.Kick.Trained[i], leaves.Leaf("STANCE_FIT.kick.trained[" + i + "]"), "STANCE_FIT.kick.trained[" + i + "]");
            Assert.That(leaves.Instance(new CrowdGridTable(), "CROWD_GRID"), Is.Empty);
            leaves.Done();

            // A Clone holds every number of its table (each field by its bits) and shares nothing with it.
            HandlingTable handlingCopy = handling.Clone();
            foreach (FieldInfo f in NumberFields(typeof(HandlingTable), Instances)) Same(f.GetValue(handlingCopy), leaves.Peek("HANDLING." + char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1)), "HandlingTable.Clone()." + f.Name); // js-for-of
            StanceFitTable fitCopy = fit.Clone();
            Assert.That(fitCopy.Legs, Is.Not.SameAs(fit.Legs));
            Assert.That(fitCopy.Arms, Is.Not.SameAs(fit.Arms));
            Assert.That(fitCopy.Kick, Is.Not.SameAs(fit.Kick));
            Assert.That(fitCopy.Kick.Trained, Is.Not.SameAs(fit.Kick.Trained));
            var pairs = new (object Copy, object Table, string Prefix)[] { (fitCopy, fit, "STANCE_FIT"), (fitCopy.Legs, fit.Legs, "STANCE_FIT.legs"), (fitCopy.Arms, fit.Arms, "STANCE_FIT.arms"), (fitCopy.Kick, fit.Kick, "STANCE_FIT.kick") };
            for (int p = 0; p < pairs.Length; p++)
                foreach (FieldInfo f in NumberFields(pairs[p].Table.GetType(), Instances)) // js-for-of
                    Same(f.GetValue(pairs[p].Copy), leaves.Peek(pairs[p].Prefix + "." + char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1)), pairs[p].Prefix + " Clone()." + f.Name);
            for (int i = 0; i < fitCopy.Kick.Trained.Length; i++) Same(fitCopy.Kick.Trained[i], leaves.Peek("STANCE_FIT.kick.trained[" + i + "]"), "StanceFitTable.Clone().Kick.Trained[" + i + "]");
            CrowdGridTable gridCopy = new CrowdGridTable().Clone();
            foreach (FieldInfo f in NumberFields(typeof(CrowdGridTable), Instances)) Same(f.GetValue(gridCopy), leaves.Peek("CROWD_GRID." + char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1)), "CrowdGridTable.Clone()." + f.Name); // js-for-of
        }

        // ---- single module constants (gen-physicsconsts.mjs) -----------------------------------------------------------------------------------

        [Test]
        public void SingleConstantsAreTheSources()
        {
            var leaves = new Leaves("REACH_MARGIN", "UNDER_LEG_EASE", "ROLL_G", "ROLL_TURN", "REFERENCE_LEG", "GAP_DEGREES", "G", "SET_POINT_AGAIN", "GROUND_MASS",
                "HELMET_PROP_RADIUS", "PEN_LOOK", "PEN_BACK", "LOW_WALL", "CLATTER_FROM", "STANDARD_GRAVITY", "HEEL_SOLE_BELOW_ANKLE", "FOOT_PER_METRE", "HELM_SLOT_MIN_KG",
                "HELM_SLOT_BODY_KG", "SHAFT_FLEX", "HILT", "HORSE_HEALTH", "POLE_GRIP");
            leaves.Constant(typeof(Contacts), "ReachMargin", "REACH_MARGIN");
            leaves.Constant(typeof(Contacts), "UnderLegEase", "UNDER_LEG_EASE");
            leaves.Constant(typeof(DiveRoll), "RollG", "ROLL_G");
            leaves.Constant(typeof(DiveRoll), "RollTurn", "ROLL_TURN");
            leaves.Constant(typeof(GaitFns), "ReferenceLeg", "REFERENCE_LEG");
            leaves.Constant(typeof(Gaps), "GapDegrees", "GAP_DEGREES");
            leaves.Constant(typeof(Jump), "G", "G");
            leaves.Constant(typeof(Mounted), "SetPointAgain", "SET_POINT_AGAIN");
            leaves.Constant(typeof(Mounted), "GroundMass", "GROUND_MASS");
            leaves.Constant(typeof(Props), "HelmetPropRadius", "HELMET_PROP_RADIUS");
            leaves.Constant(typeof(Roots), "PenLook", "PEN_LOOK");
            leaves.Constant(typeof(Roots), "PenBack", "PEN_BACK");
            leaves.Constant(typeof(Terrain), "LowWall", "LOW_WALL");
            leaves.Constant(typeof(Wounding), "ClatterFrom", "CLATTER_FROM");
            leaves.Constant(typeof(HandlingFns), "StandardGravity", "STANDARD_GRAVITY");
            leaves.Constant(typeof(Hacs.Sim.Outfits), "HeelSoleBelowAnkle", "HEEL_SOLE_BELOW_ANKLE");
            leaves.Constant(typeof(Hacs.Sim.Outfits), "FootPerMetre", "FOOT_PER_METRE");
            leaves.Constant(typeof(Hacs.Sim.Outfits), "HelmSlotMinKg", "HELM_SLOT_MIN_KG");
            leaves.Constant(typeof(Hacs.Sim.Outfits), "HelmSlotBodyKg", "HELM_SLOT_BODY_KG");
            leaves.Constant(typeof(Hacs.Sim.Weapons), "ShaftFlexPulse", "SHAFT_FLEX.pulse");
            leaves.Constant(typeof(Hacs.Sim.Weapons), "ShaftFlexDefaultSeconds", "SHAFT_FLEX.defaultSeconds");
            leaves.Constant(typeof(Hilt), "Plane", "HILT.plane");
            leaves.Constant(typeof(Mounted), "HorseHealthLame", "HORSE_HEALTH.lame");
            leaves.Constant(typeof(Mounted), "HorseHealthFastBleed", "HORSE_HEALTH.fastBleed");
            leaves.Class(typeof(PoleGrip), "POLE_GRIP");
            leaves.Done();
        }

        // ---- physics/blunt.js BLUNT: still hand-typed (Engine/Tables.Wounds.cs BluntTable) --------------------------------------------------

        /// <summary>
        /// blunt.js:9 BLUNT against Engine/Tables.Wounds.cs BluntTable (SRC-MOVE-1's finding: no golden held it): its numbers and strings by
        /// their flattened names (`reference.heightCm` -> ReferenceHeightCm), `cover` and `bony` by kind (the rows in the source's order, none
        /// more, each kind's record whole; a kind the rows lack is undefined, as bluntFlesh's and bluntPart's `?? ` read it), `toll` by index.
        /// </summary>
        [Test]
        public void BluntIsTheSourcesLeafByLeaf()
        {
            var leaves = new Leaves("BLUNT");
            var blunt = new Hacs.Sim.Engine.BluntTable();
            Assert.That(leaves.Instance(blunt, "BLUNT", new[] { "BLUNT.cover", "BLUNT.bony", "BLUNT.toll" }), Is.Empty, "BluntTable's numbers and strings no leaf of BLUNT holds");
            var coverKinds = new List<string>();
            blunt.Cover.KeysInto(coverKinds);
            Assert.That(coverKinds, Is.EqualTo(leaves.Keys("BLUNT.cover")), "BluntTable.Cover's kinds: BLUNT.cover's, in order");
            leaves.Lookup("BLUNT.cover", kind => blunt.Cover.TryGetValue(kind, out Hacs.Sim.Engine.BluntCover cover) ? cover : null, (v, path) => Record(leaves, v, path),
                (v, e) => Undefined(v, e, "BLUNT.cover (absent)"));
            var bonyKinds = new List<string>();
            blunt.Bony.KeysInto(bonyKinds);
            Assert.That(bonyKinds, Is.EqualTo(leaves.Keys("BLUNT.bony")), "BluntTable.Bony's kinds: BLUNT.bony's, in order");
            leaves.Lookup("BLUNT.bony", kind => blunt.Bony.TryGetValue(kind, out double bony) ? bony : (object)null, (v, path) => Same(v, leaves.Leaf(path), path),
                (v, e) => Undefined(v, e, "BLUNT.bony (absent)"));
            Assert.That(blunt.Toll.Length, Is.EqualTo(leaves.Length("BLUNT.toll")), "BluntTable.Toll: BLUNT.toll's length");
            for (int i = 0; i < blunt.Toll.Length; i++) Same(blunt.Toll[i], leaves.Leaf("BLUNT.toll[" + i + "]"), "BLUNT.toll[" + i + "]");
            leaves.Done();
        }
    }
}
