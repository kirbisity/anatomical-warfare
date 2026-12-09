// A5a-null-2b (DECISION-SETTER-LOG): the setter-logged fields' invariant, at every step of milestone (a)'s five fights (WholeFightTests'
// set-up: C#'s world 0, thinkAll then step at 1/60 s). gen-shape makes each optional field of a key-logged class a storage field
// (`Stored<Name>`) and a property whose setter logs a value to a key the object's presence mask holds absent. Inside each step, at
// after:step:end (where ORC saves), every object of the snapshot's world is walked: on one with a key log, every optional key holding a value
// (not null, not a nullish JsValue) is in the log, and each key's mask bit is set exactly when the log holds it; on one with no log, no bit
// is set. Then the world is saved, and the codec's "valued but unlogged" append (SnapshotCodec.ValuedUnlogged: a key C# gave a value
// with no log entry, written after the log's keys) wrote nothing over the whole fight.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Orc
{
    public class SetterLogInvariantTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole");

        private static IEnumerable<string> Fights() => new[] { "duel-sengoku", "duel-colosseum", "duel-field", "2v2", "staff" };

        /// <summary>A setter-logged field: its storage, its key, and its bit in the presence mask (the i-th storage field: word i / 32, bit i % 32).</summary>
        private sealed class Masked
        {
            public FieldInfo Storage;
            public string Key;
            public FieldInfo Word;
            public uint Bit;
        }

        private static readonly Dictionary<Type, List<Masked>> MaskedOf = new Dictionary<Type, List<Masked>>();

        private static List<Masked> FieldsOf(Type type)
        {
            if (MaskedOf.TryGetValue(type, out List<Masked> found)) return found;
            var list = new List<Masked>();
            if (typeof(IJsKeyMasked).IsAssignableFrom(type))
            {
                var fields = new List<FieldInfo>(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
                fields.Sort((a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
                foreach (FieldInfo field in fields) // js-for-of
                {
                    var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                    if (js == null || !js.Optional || !field.Name.StartsWith("Stored", StringComparison.Ordinal)) continue;
                    Assert.That(type.GetProperty(field.Name.Substring("Stored".Length)), Is.Not.Null, type.Name + "." + field.Name + ": a storage field with no property");
                    int at = list.Count;
                    FieldInfo word = type.GetField("_jsKeyMask" + (at >> 5), BindingFlags.NonPublic | BindingFlags.Instance);
                    Assert.That(word, Is.Not.Null, type.Name + ": no mask word " + (at >> 5));
                    list.Add(new Masked { Storage = field, Key = js.Key, Word = word, Bit = 1u << (at & 31) });
                }
                Assert.That(list, Is.Not.Empty, type.Name + ": IJsKeyMasked with no storage field");
            }
            MaskedOf[type] = list;
            return list;
        }

        /// <summary>Every object the snapshot's world holds (public instance fields, [NotInSnapshot] aside; collections; a JsValue's object).</summary>
        private static List<object> Objects(World world)
        {
            var seen = new HashSet<object>(new ReferenceComparer());
            var all = new List<object>();
            var stack = new Stack<object>();
            stack.Push(world);
            while (stack.Count > 0)
            {
                object o = stack.Pop();
                if (o == null) continue;
                Type type = o.GetType();
                if (type.IsPrimitive || type.IsEnum || o is string || o is Delegate || o is JsFunction || o is DataNode) continue;
                if (o is JsValue value)
                {
                    stack.Push(value.Object);
                    continue;
                }
                if (type.IsArray && type.GetElementType().IsPrimitive) continue;
                if (!type.IsValueType && !seen.Add(o)) continue;
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                {
                    stack.Push(type.GetProperty("Key").GetValue(o));
                    stack.Push(type.GetProperty("Value").GetValue(o));
                    continue;
                }
                if (o is IEnumerable items)
                {
                    foreach (object item in items) stack.Push(item); // js-for-of
                    continue;
                }
                all.Add(o);
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
                {
                    if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                    stack.Push(field.GetValue(o));
                }
            }
            return all;
        }

        private sealed class Checker : IPhaseProbe
        {
            private readonly SnapshotCodec _codec;
            public readonly List<string> Failures = new List<string>();
            public int Step;
            public long Checked;

            public Checker(SnapshotCodec codec) { _codec = codec; }

            public void Before(World world, StepPhase phase) { }

            public void After(World world, StepPhase phase)
            {
                if (phase != StepPhase.End) return;
                foreach (object o in Objects(world)) // js-for-of
                {
                    List<Masked> fields = FieldsOf(o.GetType());
                    if (fields.Count == 0) continue;
                    JsKeyLog log = ((IJsKeyLogged)o).KeyLog;
                    foreach (Masked field in fields) // js-for-of
                    {
                        object held = field.Storage.GetValue(o);
                        bool valued = held != null && !(held is JsValue any && any.IsNullish);
                        bool logged = log != null && log.Has(field.Key);
                        bool bit = ((uint)field.Word.GetValue(o) & field.Bit) != 0;
                        Checked++;
                        string why = log == null ? (bit ? "no key log, yet its bit is set" : null)
                            : valued && !logged ? "holds a value the key log lacks"
                            : bit != logged ? (bit ? "its bit is set, the key log lacks it" : "the key log holds it, its bit is clear") : null;
                        if (why != null && Failures.Count < 16) Failures.Add("step " + Step + ": " + o.GetType().Name + "." + field.Key + " " + why);
                    }
                }
                _codec.SaveProbe(world, Lifetime.Step);
            }

            public void Before(World world, SubstepPhase phase, in Substep substep) { }

            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }

        [TestCaseSource(nameof(Fights))]
        public void EveryValuedOptionalKeyIsLoggedWithItsBitAtEveryStep(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            double dt = head["dt"].Number();
            int steps = head["steps"].Int();
            World world = OrcFights.Made(T, Ai, fight, dir, out SnapshotCodec codec);
            var checker = new Checker(codec);
            for (int k = 1; k <= steps; k++)
            {
                checker.Step = k;
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, OrcFights.Still(fight, world));
                Stepping.Step(world, dt, checker);
            }
            var unlogged = new List<string>();
            foreach (KeyValuePair<string, int> entry in codec.ValuedUnlogged) unlogged.Add(entry.Key + " x" + entry.Value); // js-for-of
            TestContext.Progress.WriteLine("setter-log " + fight + ": " + steps + " steps, " + checker.Checked + " optional keys checked; valued but unlogged: " + (unlogged.Count == 0 ? "none" : string.Join(", ", unlogged)));
            Assert.That(checker.Checked, Is.GreaterThan(0), fight + ": no setter-logged field met");
            Assert.That(checker.Failures, Is.Empty, fight + ": " + string.Join(" | ", checker.Failures));
            Assert.That(unlogged, Is.Empty, fight + ": the codec wrote keys C# gave a value with no log entry");
        }
    }
}
