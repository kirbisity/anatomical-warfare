// Slice B3-T: the level modules' data by value against the live modules (Tests/Golden/stage-defs.json, unity/Tools~/golden/stage-defs.mjs):
// every export Content/Levels holds (StagesTables.g.cs read by LevelObjects into the engine's classes) and each stage of stages.js STAGES, its
// definition's keys and each section's (bounds, terrain: the solids, portals, spawns, items, rest, levers, gates, ladders, seals ...), as the
// canonical text's sha256 the golden script writes of the source's objects, written here of the made ones by the same rules (stage-defs.mjs's
// head): a class's fields by the keys the snapshot codec binds them to, a field holding null left out.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StageDefsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("stage-defs");

        /// <summary>stage-defs.mjs `canon` of a made object: its kind and value, an object's keys sorted, a nullish key left out.</summary>
        internal static string Canon(object value)
        {
            var text = new StringBuilder();
            Write(text, value);
            return text.ToString();
        }

        private static bool Nullish(object value) => value == null || value is JsValue any && any.IsNullish;

        private static void Write(StringBuilder text, object value)
        {
            if (value is JsValue any)
            {
                switch (any.Kind)
                {
                    case JsKind.Undefined:
                    case JsKind.Null: text.Append('z'); return;
                    case JsKind.Bool: text.Append(any.Bool ? 't' : 'f'); return;
                    case JsKind.Number: Write(text, any.Number); return;
                    case JsKind.String: Write(text, any.Text); return;
                    case JsKind.Object: Write(text, any.Object); return;
                    default: throw new InvalidOperationException("canon: a " + any.Kind + " is not level data");
                }
            }
            switch (value)
            {
                case null: text.Append('z'); return;
                case double number: text.Append('n').Append(number == 0 && double.IsNegative(number) ? "-0" : Js.NumberToString(number)); return;
                case string s: text.Append('s').Append(s.Length).Append(':').Append(s); return;
                case bool flag: text.Append(flag ? 't' : 'f'); return;
            }
            if (value is TableRecord record)
            {
                // (A table record, gen-levelmode.mjs's: the keys its object has, TableRecord.Keys, each its field or a TableMap's value.)
                var keys = new List<KeyValuePair<string, object>>();
                foreach (string key in record.Keys) keys.Add(new KeyValuePair<string, object>(key, record.Get(key))); // js-for-of
                WriteObject(text, keys);
                return;
            }
            Type type = value.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OrderedMap<,>))
            {
                var members = new List<KeyValuePair<string, object>>();
                PropertyInfo keyOf = null, valueOf = null;
                foreach (object pair in (IEnumerable)value) // js-for-of
                {
                    keyOf ??= pair.GetType().GetProperty("Key");
                    valueOf ??= pair.GetType().GetProperty("Value");
                    members.Add(new KeyValuePair<string, object>((string)keyOf.GetValue(pair), valueOf.GetValue(pair)));
                }
                WriteObject(text, members);
                return;
            }
            if (value is IList list)
            {
                text.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) text.Append(',');
                    Write(text, list[i]);
                }
                text.Append(']');
                return;
            }
            var fields = new List<KeyValuePair<string, object>>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
            {
                // (SnapshotCodec.Bind: every public field but [NotInSnapshot] and Lives(Scratch), by [Js]'s key or its name with a small first letter.)
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                if (field.GetCustomAttribute(typeof(LivesAttribute), false) is LivesAttribute lives && lives.Lifetime == Lifetime.Scratch) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                fields.Add(new KeyValuePair<string, object>(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1), field.GetValue(value)));
            }
            WriteObject(text, fields);
        }

        private static void WriteObject(StringBuilder text, List<KeyValuePair<string, object>> members)
        {
            members.RemoveAll(member => Nullish(member.Value));
            members.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            text.Append('{');
            for (int i = 0; i < members.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append('s').Append(members[i].Key.Length).Append(':').Append(members[i].Key).Append('=');
                Write(text, members[i].Value);
            }
            text.Append('}');
        }

        private static string Sha(object value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Canon(value)));
                var hex = new StringBuilder(64);
                foreach (byte b in hash) hex.Append(b.ToString("x2")); // js-for-of
                return hex.ToString();
            }
        }

        /// <summary>A made object's value at a key: a class's field by its binding key, a map's value.</summary>
        private static object At(object owner, string key)
        {
            if (owner is OrderedMap<string, JsValue> map) return map.TryGetValue(key, out JsValue v) ? (object)v : null;
            foreach (FieldInfo field in owner.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
            {
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                if ((js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1)) == key) return field.GetValue(owner);
            }
            throw new InvalidOperationException(owner.GetType().Name + " has no field for " + key);
        }

        [Test]
        public void EveryExportIsTheSourcesValue()
        {
            LevelObjects objects = LevelObjects.Load();
            int checkedExports = 0;
            foreach (KeyValuePair<string, DataNode> exported in Golden["exports"].Members) // js-for-of
            {
                int colon = exported.Key.IndexOf(':');
                string module = exported.Key.Substring(0, colon), name = exported.Key.Substring(colon + 1);
                Assert.That(Sha(objects.Value(module, name)), Is.EqualTo(exported.Value.Text()), exported.Key);
                checkedExports++;
            }
            Assert.That(checkedExports, Is.EqualTo(objects.ExportCount), "the golden's exports are the data's");
        }

        [Test]
        public void EachStageIsTheSourcesSectionsSolidsSpawnsAndMechanisms()
        {
            Tables t = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            int sections = 0;
            foreach (KeyValuePair<string, DataNode> stage in Golden["stages"].Members) // js-for-of
            {
                Def def = LevelTables.Stage(t, stage.Key);
                Assert.That(def, Is.Not.Null, stage.Key);
                foreach (KeyValuePair<string, DataNode> key in stage.Value["keys"].Members) // js-for-of
                    Check(At(def, key.Key), key.Value, stage.Key + "." + key.Key);
                IReadOnlyList<DataNode> golden = stage.Value["sections"].Items;
                Assert.That(def.Sections.Count, Is.EqualTo(golden.Count), stage.Key + ": sections");
                for (int i = 0; i < golden.Count; i++)
                {
                    Section section = def.Sections[i];
                    string where = stage.Key + ".sections[" + i + "] " + golden[i]["id"].Text();
                    Assert.That(section.Id, Is.EqualTo(golden[i]["id"].Text()), where);
                    foreach (KeyValuePair<string, DataNode> key in golden[i]["keys"].Members) // js-for-of
                        Check(At(section, key.Key), key.Value, where + "." + key.Key);
                    Assert.That(section.Terrain?.Count ?? 0, Is.EqualTo(golden[i]["solids"].Int()), where + ": solids");
                    var spawns = new List<string>();
                    if (section.Spawns != null) foreach (LevelSpawnDef spawn in section.Spawns) spawns.Add(((spawn.Id ?? "") + " " + (spawn.Preset ?? "")).Trim()); // js-for-of
                    Assert.That(spawns, Is.EqualTo(Texts(golden[i]["spawns"])), where + ": spawns");
                    sections++;
                }
                Assert.That(Sha(def), Is.EqualTo(stage.Value["sha"].Text()), stage.Key + ": the whole definition");
            }
            Assert.That(sections, Is.EqualTo(17), "3 testyard, 10 dunnottar, 4 pyongyangNight");
        }

        /// <summary>
        /// Level Mode's constant tables (LevelModeTables.g.cs, gen-levelmode.mjs: config.js LEVEL_CONFIG, cutscene.js CUTSCENE, ending.js
        /// ENDING_WAIT and TWIST, water.js WATER, BATTLE_WATER and STENCH, stage.js SEAL) are the source's by value; BATTLE_WATER, water.js:49
        /// `{ ...WATER, ... }`, holds WATER's own viscosity.
        /// </summary>
        [Test]
        public void LevelModesConstantTablesAreTheSourcesValues()
        {
            LevelModeTables tables = LevelModeTables.Load(name => SimFiles.Read("Data", name));
            int count = 0;
            foreach (KeyValuePair<string, DataNode> table in Golden["levelmode"].Members) // js-for-of
            {
                // (gen-tables-lib.mjs camel: LEVEL_CONFIG -> LevelConfig.)
                var name = new StringBuilder();
                foreach (string part in table.Key.ToLowerInvariant().Split('_')) name.Append(char.ToUpperInvariant(part[0])).Append(part.Substring(1)); // js-for-of
                FieldInfo field = typeof(LevelModeTables).GetField(name.ToString());
                Assert.That(field, Is.Not.Null, table.Key);
                Assert.That(Sha(field.GetValue(tables)), Is.EqualTo(table.Value.Text()), table.Key);
                count++;
            }
            Assert.That(count, Is.EqualTo(8));
            Assert.That(tables.BattleWater.Viscosity, Is.SameAs(tables.Water.Viscosity));
            Assert.That(tables.Water.Viscosity["sludge"], Is.EqualTo(1.6));
            Assert.That(tables.Seal.Text, Is.EqualTo("The way out is shut."));
        }

        /// <summary>presets.js:259 levelPreset(key) (LevelPresets.Preset): every preset of LEVEL_PRESETS completed as the source's, by value.</summary>
        [Test]
        public void EveryLevelPresetIsTheSourcesNormalisedCopy()
        {
            Tables t = Hacs.Sim.Engine.Tables.Load(name => SimFiles.Read("Data", name));
            int count = 0;
            foreach (KeyValuePair<string, DataNode> preset in Golden["levelPresets"].Members) // js-for-of
            {
                Assert.That(Sha(LevelPresets.Preset(t, preset.Key)), Is.EqualTo(preset.Value.Text()), preset.Key);
                count++;
            }
            Assert.That(count, Is.EqualTo(LevelPresets.Keys().Length));
            Assert.That(LevelPresets.Preset(t, "pyDaughter"), Is.Not.SameAs(LevelPresets.Preset(t, "pyDaughter")), "a copy each time");
            Assert.That(() => LevelPresets.Preset(t, "noSuchPreset"), Throws.ArgumentException);
        }

        private static List<string> Texts(DataNode list)
        {
            var texts = new List<string>();
            foreach (DataNode item in list.Items) texts.Add(item.Text()); // js-for-of
            return texts;
        }

        private static void Check(object made, DataNode golden, string where)
        {
            // (A JsValue field's array is its object: Section.Bounds.)
            object array = made is JsValue any && any.Kind == JsKind.Object ? any.Object : made;
            if (golden.Has("n")) Assert.That(array is IList list ? list.Count : -1, Is.EqualTo(golden["n"].Int()), where + ": its length");
            Assert.That(Sha(made), Is.EqualTo(golden["sha"].Text()), where);
        }
    }
}
