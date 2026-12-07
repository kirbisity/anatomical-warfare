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
    /// src/physics/config.js (C1) against the JS (Tools~/golden/config.mjs -> Tests/Golden/config.json): every WORLD and SPACING value by its bits, the keys
    /// in Object.keys order, the data file, and the oracle's --perturb. config.js exports no function. No test of the repo's test/ exercises config.js on its
    /// own (all 29 files that import it test other modules), so there are none to port here.
    /// </summary>
    public class ConfigGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("config");
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));

        private static long Bits(double x) => SimFiles.Canonical(x);

        private static ConfigObject Root(Config config, string name) => name == "WORLD" ? config.World : name == "SPACING" ? (ConfigObject)config.Spacing : throw new ArgumentException(name);

        // The object at a dotted path of keys (the first is WORLD or SPACING), or the parent of a leaf when `parentOf` is set.
        private static ConfigObject At(Config config, string path, bool parentOf)
        {
            string[] keys = path.Split('.');
            ConfigObject node = Root(config, keys[0]);
            for (int i = 1; i < keys.Length - (parentOf ? 1 : 0); i++) node = Child(node, keys[i]);
            return node;
        }

        // The object under a key: a ConfigObject, or a node of a census kind (gen-config KINDS, engine-review RULING-6: WORLD.heat.climates' Climate,
        // WORLD.walk.stance's and WORLD.runMode.stance's Stance), which is not a ConfigObject (Obj gives null; ConfigObject.Held gives it) and is
        // read through a KindView.
        private static ConfigObject Child(ConfigObject node, string key)
        {
            ConfigObject child = node.Obj(key);
            if (child != null) return child;
            object held = node.Held(key);
            return held == null || held is double[] ? null : new KindView(held);
        }

        // A census class's object as the JS object it is: its keys those of its fields that hold a value (a JS key is the field's [Js] key or its
        // name, first letter small, as the snapshot codec binds it), in the census' order ([JsKeys]); a number field is its number.
        private sealed class KindView : ConfigObject
        {
            private readonly object _held;
            private readonly List<KeyValuePair<string, FieldInfo>> _fields = new List<KeyValuePair<string, FieldInfo>>();

            public KindView(object held)
            {
                _held = held;
                var byKey = new List<KeyValuePair<string, FieldInfo>>();
                foreach (FieldInfo field in held.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
                {
                    var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                    byKey.Add(new KeyValuePair<string, FieldInfo>(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1), field));
                }
                var order = (JsKeysAttribute)held.GetType().GetCustomAttribute(typeof(JsKeysAttribute), false);
                Assert.That(order, Is.Not.Null, held.GetType().Name + " is a census class ([JsKeys])");
                foreach (string key in order.Keys.Split(',')) // js-for-of
                    foreach (KeyValuePair<string, FieldInfo> field in byKey) // js-for-of
                        if (field.Key == key && field.Value.GetValue(held) != null) _fields.Add(field);
            }

            private FieldInfo Field(string key)
            {
                foreach (KeyValuePair<string, FieldInfo> field in _fields) if (field.Key == key) return field.Value; // js-for-of
                return null;
            }

            public override string[] Keys()
            {
                var keys = new string[_fields.Count];
                for (int i = 0; i < keys.Length; i++) keys[i] = _fields[i].Key;
                return keys;
            }

            public override double? Num(string key) => Field(key)?.GetValue(_held) is double number ? number : (double?)null;

            public override double[] Arr(string key) => Field(key)?.GetValue(_held) as double[];

            public override string Str(string key) => Field(key)?.GetValue(_held) as string;

            public override ConfigObject Obj(string key) => null;

            public override void Scale(string[] path, int at, double k) => throw new NotSupportedException("a view reads only");
        }

        private static string Last(string path) => path.Substring(path.LastIndexOf('.') + 1);

        // Every leaf under a node, in the walk of its keys: "path" -> kind.
        private static void Collect(ConfigObject node, string path, List<string> into)
        {
            string[] keys = node.Keys();
            for (int i = 0; i < keys.Length; i++)
            {
                string at = path + "." + keys[i];
                ConfigObject child = Child(node, keys[i]);
                int kinds = (child != null ? 1 : 0) + (node.Num(keys[i]).HasValue ? 1 : 0) + (node.Arr(keys[i]) != null ? 1 : 0) + (node.Str(keys[i]) != null ? 1 : 0);
                Assert.That(kinds, Is.EqualTo(1), at + " is exactly one kind of value");
                if (child != null) Collect(child, at, into); else into.Add(at);
            }
        }

        private static void ExpectLeaf(Config config, DataNode leaf, string where)
        {
            string path = leaf["path"].Text();
            ConfigObject parent = At(config, path, true);
            string key = Last(path);
            string kind = leaf["kind"].Text();
            if (kind == "num")
            {
                double? value = parent.Num(key);
                Assert.That(value.HasValue, Is.True, where + path);
                Assert.That(Bits(value.Value), Is.EqualTo(SimFiles.Bits(leaf["value"])), where + path);
            }
            else if (kind == "str") Assert.That(parent.Str(key), Is.EqualTo(leaf["value"].Text()), where + path);
            else
            {
                double[] array = parent.Arr(key);
                Assert.That(array, Is.Not.Null, where + path);
                Assert.That(array.Length, Is.EqualTo(leaf["value"].Count), where + path);
                for (int i = 0; i < array.Length; i++) Assert.That(Bits(array[i]), Is.EqualTo(SimFiles.Bits(leaf["value"][i])), where + path + "[" + i + "]");
            }
        }

        [Test]
        public void EveryLeafOfWorldAndSpacingIsTheJsValueBitForBit()
        {
            Assert.That(Golden["leaves"].Count, Is.GreaterThan(1000));
            for (int i = 0; i < Golden["leaves"].Count; i++) ExpectLeaf(Loaded.Config, Golden["leaves"][i], "");
        }

        [Test]
        public void TheTreeHasExactlyTheJsLeavesAndKeysInTheJsOrder()
        {
            var found = new List<string>();
            Collect(Loaded.Config.World, "WORLD", found);
            Collect(Loaded.Config.Spacing, "SPACING", found);
            Assert.That(found.Count, Is.EqualTo(Golden["leaves"].Count));
            for (int i = 0; i < found.Count; i++) Assert.That(found[i], Is.EqualTo(Golden["leaves"][i]["path"].Text()), "leaf " + i);
            for (int i = 0; i < Golden["objects"].Count; i++)
            {
                DataNode entry = Golden["objects"][i];
                string[] keys = At(Loaded.Config, entry["path"].Text(), false).Keys();
                Assert.That(keys.Length, Is.EqualTo(entry["keys"].Count), entry["path"].Text());
                for (int k = 0; k < keys.Length; k++) Assert.That(keys[k], Is.EqualTo(entry["keys"][k].Text()), entry["path"].Text());
            }
        }

        [Test]
        public void TheDataFileHoldsTheJsValuesToo()
        {
            DataNode file = Data.Parse(SimFiles.Read("Data", "physics-config.json"), "physics-config.json")["tables"]["WORLD"];
            int checkedLeaves = 0;
            for (int i = 0; i < Golden["leaves"].Count; i++)
            {
                DataNode leaf = Golden["leaves"][i];
                string[] keys = leaf["path"].Text().Split('.');
                if (keys[0] != "WORLD") continue;
                DataNode node = file;
                for (int k = 1; k < keys.Length; k++) node = node[keys[k]];
                string kind = leaf["kind"].Text();
                if (kind == "num") Assert.That(Bits(node.Number()), Is.EqualTo(SimFiles.Bits(leaf["value"])), leaf["path"].Text());
                else if (kind == "str") Assert.That(node.Text(), Is.EqualTo(leaf["value"].Text()), leaf["path"].Text());
                else for (int e = 0; e < node.Count; e++) Assert.That(Bits(node[e].Number()), Is.EqualTo(SimFiles.Bits(leaf["value"][e])), leaf["path"].Text());
                checkedLeaves++;
            }
            Assert.That(checkedLeaves, Is.GreaterThan(1000));
        }

        [Test]
        public void TypedFieldsAndTheComputedLeaves()
        {
            CfgWorld world = Loaded.Config.World;
            Assert.That(world.Gravity, Is.EqualTo(9.81));
            Assert.That(world.Substeps, Is.EqualTo(8));
            Assert.That(double.IsPositiveInfinity(world.Fists.Gloved.CutForce), Is.True);
            Assert.That(Bits(world.BlindsideAngle), Is.EqualTo(Bits(Math.PI / 3)), "blindsideAngle: Math.PI / 3 computed");
            Assert.That(Bits(world.HeadLock.Sight), Is.EqualTo(Bits(Math.PI / 5)), "headLock.sight: Math.PI / 5 computed");
            Assert.That(world.Standard.Colours.Red, Is.EqualTo("#b3161b"));
            Assert.That(world.Skill.EdgeTilt, Is.EqualTo(new[] { 0.9, 1.5 }));
            Assert.That(Loaded.Config.Spacing.Foot, Is.EqualTo(1.3));
            Assert.That(Loaded.Config.Spacing.Horse, Is.EqualTo(1.6));
        }

        [Test]
        public void LookupByARuntimeKeyIsUndefinedAsNullWhenAbsent()
        {
            ConfigObject stride = Loaded.Config.World.Tiers.Stride;
            Assert.That(stride.Num("3"), Is.EqualTo(2.0), "WORLD.tiers.stride[3]");
            Assert.That(stride.Num("4"), Is.EqualTo(4.0));
            Assert.That(stride.Num("2"), Is.Null, "WORLD.tiers.stride[2] is undefined (physics.js:5881 `?? 1`)");
            Assert.That(stride.Obj("3"), Is.Null);
            Assert.That(Loaded.Config.World.Obj("nothing"), Is.Null);
        }

        [Test]
        public void PerturbedScalesOneNumberAndLeavesTheOriginalAlone()
        {
            for (int i = 0; i < Golden["perturbed"].Count; i++)
            {
                DataNode entry = Golden["perturbed"][i];
                string spec = entry["spec"].Text();
                Tables changed = Loaded.Perturbed(spec);
                string path = entry["path"].Text();
                for (int l = 0; l < Golden["leaves"].Count; l++)
                {
                    DataNode leaf = Golden["leaves"][l];
                    ExpectLeaf(Loaded.Config, leaf, spec + " (the original) ");
                    string leafPath = leaf["path"].Text();
                    if (path != leafPath && !path.StartsWith(leafPath + ".", StringComparison.Ordinal)) ExpectLeaf(changed.Config, leaf, spec + " (the others) ");
                }
                // the scaled number: JS's `holder[last] *= Number(factor)`
                for (int l = 0; l < Golden["leaves"].Count; l++)
                {
                    // the siblings of a scaled array element are as they were
                    DataNode leaf = Golden["leaves"][l];
                    string leafPath = leaf["path"].Text();
                    if (leaf["kind"].Text() != "arr" || !path.StartsWith(leafPath + ".", StringComparison.Ordinal)) continue;
                    int scaled = int.Parse(Last(path));
                    double[] elements = At(changed.Config, leafPath, true).Arr(Last(leafPath));
                    Assert.That(elements.Length, Is.GreaterThan(1), spec);
                    for (int e = 0; e < elements.Length; e++)
                        if (e != scaled) Assert.That(Bits(elements[e]), Is.EqualTo(SimFiles.Bits(leaf["value"][e])), spec + " sibling " + e);
                }
                double got = Number(changed.Config, path);
                Assert.That(Bits(got), Is.EqualTo(SimFiles.Bits(entry["value"])), spec);
                if (!double.IsInfinity(got)) Assert.That(Bits(Number(Loaded.Config, path)), Is.Not.EqualTo(Bits(got)), spec + ": the original is untouched"); // Infinity * k is Infinity
            }
        }

        // The number at a path: a key of an object, else an element of the array under the key before the last.
        private static double Number(Config config, string path)
        {
            string[] keys = path.Split('.');
            ConfigObject node = Root(config, keys[0]);
            for (int i = 1; i < keys.Length - 1; i++)
            {
                ConfigObject next = Child(node, keys[i]);
                if (next == null) return node.Arr(keys[i])[int.Parse(keys[i + 1])];
                node = next;
            }
            return node.Num(keys[keys.Length - 1]).Value;
        }

        [Test]
        public void ToNumberIsJsNumberOfTheText()
        {
            for (int i = 0; i < Golden["factors"].Count; i++)
            {
                DataNode entry = Golden["factors"][i];
                Assert.That(Bits(Js.ToNumber(entry["text"].Text())), Is.EqualTo(SimFiles.Bits(entry["number"])), "Number(\"" + entry["text"].Text() + "\")");
            }
        }

        [Test]
        public void ASpecRunsOrIsRefusedForTheOraclesReason()
        {
            int ran = 0;
            for (int i = 0; i < Golden["specCases"].Count; i++)
            {
                DataNode entry = Golden["specCases"][i];
                string spec = entry["spec"].Text();
                if (!entry["runs"].Bool())
                {
                    Assert.Throws<ArgumentException>(() => Loaded.Perturbed(spec), spec);
                    continue;
                }
                ran++;
                Assert.That(Bits(Number(Loaded.Perturbed(spec).Config, entry["path"].Text())), Is.EqualTo(SimFiles.Bits(entry["value"])), spec);
            }
            Assert.That(ran, Is.GreaterThan(20));
        }

        [Test]
        public void TablesHasNoSetterAndHandsOutItsOwnConfigUnlessAPerturbationIsAsked()
        {
            var type = typeof(Tables);
            foreach (var field in type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                Assert.That(field.IsInitOnly, Is.True, field.Name + " is readonly");
            foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                Assert.That(property.SetMethod, Is.Null, property.Name + " has no setter");
            Assert.That(Loaded.Config, Is.SameAs(Loaded.Config));
            Assert.That(Loaded.With(Loaded.Config).Config, Is.SameAs(Loaded.Config));
            Tables same = Loaded.Perturbed("physics/config.js:WORLD.gravity*1");
            Assert.That(same.Config, Is.Not.SameAs(Loaded.Config), "a perturbation, even by 1, is a new Config");
            Assert.That(same.Config.World, Is.Not.SameAs(Loaded.Config.World));
            Assert.That(same.Config.World.Fists, Is.Not.SameAs(Loaded.Config.World.Fists), "and shares no table with the original");
        }

        [Test]
        public void TheComputedLeavesScaleAsTheirValues()
        {
            Tables changed = Loaded.Perturbed("physics/config.js:WORLD.blindsideAngle*1.1");
            Assert.That(Bits(changed.Config.World.BlindsideAngle), Is.EqualTo(Bits(Math.PI / 3 * 1.1)));
            Assert.That(Bits(Loaded.Config.World.BlindsideAngle), Is.EqualTo(Bits(Math.PI / 3)));
        }

        [Test]
        public void ACloneSharesNothingWithItsOriginal()
        {
            Config copy = Loaded.Config.Clone();
            copy.World.Gravity = 1;
            copy.World.Skill.EdgeTilt[0] = 99;
            copy.World.Fists.Bare.Radius = 7;
            copy.Spacing.Foot = 5;
            Assert.That(Loaded.Config.World.Gravity, Is.EqualTo(9.81));
            Assert.That(Loaded.Config.World.Skill.EdgeTilt[0], Is.EqualTo(0.9));
            Assert.That(Loaded.Config.World.Fists.Bare.Radius, Is.EqualTo(0.042));
            Assert.That(Loaded.Config.Spacing.Foot, Is.EqualTo(1.3));
            Tables fight = Loaded.With(copy);
            Assert.That(fight.Config, Is.SameAs(copy));
            Assert.That(Loaded.Config, Is.Not.SameAs(copy));
        }

        [Test]
        public void ThePathsTheOracleRefusesAreRefused()
        {
            for (int i = 0; i < Golden["refused"].Count; i++)
            {
                string path = Golden["refused"][i].Text();
                Assert.Throws<ArgumentException>(() => Loaded.Perturbed("physics/config.js:" + path + "*2"), path);
            }
            string[] notIndexes = { "01", "1.0", "-0", " 1", "", "+1", "1e0", "00", "0x1" };
            for (int i = 0; i < notIndexes.Length; i++)
                Assert.Throws<ArgumentException>(() => Loaded.Config.Clone().Scale("WORLD.skill.edgeTilt." + notIndexes[i], 2), "edgeTilt[\"" + notIndexes[i] + "\"]");
            Assert.DoesNotThrow(() => Loaded.Config.Clone().Scale("WORLD.skill.edgeTilt.0", 2));
            Assert.Throws<ArgumentException>(() => Loaded.Perturbed("weapons.js:PUNCTURE.joules*0.7"), "another module");
            Assert.Throws<ArgumentException>(() => Loaded.Perturbed("physics/config.js:WORLD.gravity"), "no factor");
            Assert.Throws<ArgumentException>(() => Loaded.Perturbed("physics/config.js:WORLD.gravity*"), "empty factor");
            Assert.Throws<ArgumentException>(() => Loaded.Perturbed("WORLD.gravity*2"), "no module");
            Assert.Throws<ArgumentException>(() => Loaded.Perturbed("physics/config.js:OTHER.gravity*2"), "not an export");
        }
    }
}
