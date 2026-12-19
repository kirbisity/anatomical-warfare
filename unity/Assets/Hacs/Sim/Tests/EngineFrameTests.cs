using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The engine frame (unity/ENGINE-DESIGN.md E0) against the JS: the snapshot codec on the probe fixtures that
    /// Tools~/stepdump.mjs --fixtures wrote (Tests/Probes~/duel: the probe root `{ world, engine, memo }` at boundaries of the duel's
    /// steps 2 and 300, and the world alone in the source's format), the step order a real JS step fired, and the probes' dump list.
    /// </summary>
    public class EngineFrameTests
    {
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

        private static IEnumerable<string> Fixtures(string fight)
        {
            string dir = Path.Combine(ProbeDir, fight);
            string[] files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
            var list = new List<string>();
            for (int i = 0; i < files.Length; i++) if (Path.GetFileName(files[i]) != "index.json") list.Add(files[i]);
            Js.StableSort(list, (a, b) => string.CompareOrdinal(a, b));
            return list;
        }

        /// <summary>Which lifetime a fixture's engine was dumped from (stepdump: a substep boundary dumps from Substep, a step's from Step).</summary>
        /// (stepdump names a substep boundary's record `NNN-sub<k>-edge-phase.json`; the step phase `substeps` is `NNN-after-substeps.json`.)
        private static Lifetime FromOf(string file) =>
            System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file), @"^\d{3}-sub\d+-") ? Lifetime.Substep : Lifetime.Step;

        /// <summary>A float[] ([F32]) field takes only a Float32Array, and only numbers single precision holds exactly.</summary>
        [TestCase(@"{""a"":[0.1,0.2]}", "plain array")]
        [TestCase(@"{""t"":""Float32Array"",""v"":[0.1,0.2]}", "single-precision")]
        [TestCase(@"{""t"":""Float64Array"",""v"":[0.5,0.25]}", "Float64Array")]
        public void PoseVelocityIsAFloat32ArrayOrALoudFailure(string row, string why)
        {
            string text = @"{""version"":1,""root"":0,""rows"":[{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""poseVelocity"":{""r"":3}}}," + row + "]}";
            var thrown = Assert.Throws<FormatException>(() => new SnapshotCodec().Load(SnapshotDoc.Parse(text)));
            Assert.That(thrown.Message, Does.Contain(why).And.Contain("world.fighters[0].poseVelocity"));
            string exact = @"{""version"":1,""root"":0,""rows"":[{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""poseVelocity"":{""r"":3}}},{""t"":""Float32Array"",""v"":[0.5,-0.25]}]}";
            World world = new SnapshotCodec().Load(SnapshotDoc.Parse(exact));
            Assert.That(world.Fighters[0].PoseVelocityF32.Length, Is.EqualTo(2));
        }

        [TestCase("028-sub0-after-contacts.json", Lifetime.Substep)]
        [TestCase("220-sub7-after-crashQueue.json", Lifetime.Substep)]
        [TestCase("221-after-substeps.json", Lifetime.Step)]
        [TestCase("012-before-substeps.json", Lifetime.Step)]
        [TestCase("000-before-begin.json", Lifetime.Step)]
        public void ARecordsLifetimeIsItsLevels(string name, Lifetime from) => Assert.That(FromOf(name), Is.EqualTo(from));

        private const string MountNull = @"{""version"":1,""root"":0,""rows"":[{""o"":{""world"":{""r"":1}}},{""o"":{""fighters"":{""r"":2}}},{""a"":[{""r"":3}]},{""o"":{""mount"":null,""x"":1e-17}}]}";
        private const string MountUndefined = @"{""version"":1,""root"":0,""rows"":[{""o"":{""world"":{""r"":1}}},{""o"":{""fighters"":{""r"":2}}},{""a"":[{""r"":3}]},{""o"":{""mount"":{""u"":1},""x"":0}}]}";
        private const string MountAbsent = @"{""version"":1,""root"":0,""rows"":[{""o"":{""world"":{""r"":1}}},{""o"":{""fighters"":{""r"":2}}},{""a"":[{""r"":3}]},{""o"":{""x"":0}}]}";

        /// <summary>Design 5.3: null, undefined and an absent key differ unless the field is listed; numbers near 0 within the absolute floor are one.</summary>
        [Test]
        public void SnapshotDiffIsStrictButForTheListedFields()
        {
            SnapshotDoc nulled = SnapshotDoc.Parse(MountNull), undefinedDoc = SnapshotDoc.Parse(MountUndefined), absent = SnapshotDoc.Parse(MountAbsent);
            var strict = new SnapshotDiff();
            Assert.That(strict.Compare(nulled, undefinedDoc).Count, Is.EqualTo(1));
            Assert.That(strict.Compare(nulled, undefinedDoc)[0].Path, Is.EqualTo("world.fighters[0].mount"));
            Assert.That(strict.Compare(nulled, absent).Count, Is.EqualTo(1));
            var loose = new SnapshotDiff();
            loose.NullishEqual.Add("world.fighters[].mount");
            Assert.That(loose.Compare(nulled, undefinedDoc), Is.Empty, "listed: null and undefined are one; 1e-17 and 0 within the absolute floor");
            Assert.That(loose.Compare(nulled, absent), Is.Empty);
            Assert.That(new SnapshotDiff { Relative = 0 }.Compare(nulled, nulled), Is.Empty);
            var exact = new SnapshotDiff { Relative = 0 };
            exact.NullishEqual.Add("world.fighters[].mount");
            Assert.That(exact.Compare(nulled, undefinedDoc).Count, Is.EqualTo(1), "exact: 1e-17 is not 0");
        }

        [TestCase("world.fighters[12].mount", "world.fighters[].mount")]
        [TestCase("engine.crowdgrid.crowdGrids.step.found[3]", "engine.crowdgrid.crowdGrids.step.found[]")]
        [TestCase("memo.poleSpecs<key 2>", "memo.poleSpecs<key>")]
        [TestCase("memo.poleSpecs<2>.x", "memo.poleSpecs<>.x")]
        [TestCase("world.sets{4}", "world.sets{}")]
        public void ADiffPathsLabelIsTheCensus(string path, string label) => Assert.That(SnapshotDiff.Label(path), Is.EqualTo(label));

        public sealed class WithAnUnbindableField
        {
            public double Kept;
            public Action Callback;
        }

        public sealed class WithAReadonlyField
        {
            public readonly double Fixed = 3;
        }

        /// <summary>
        /// E4a: a JsValue keys a collection as a JS Set or Map keys (SameValueZero): NaN is NaN, +0 is -0, a string or number by value,
        /// an object by reference (two equal-looking objects are two keys), one kind never another's (1 is not "1" nor true), and the hash
        /// agrees, so an OrderedSet and an OrderedMap find what the source's would.
        /// </summary>
        [Test]
        public void AJsValueKeysAsAJsSetDoes()
        {
            var one = new List<JsValue>();
            var other = new List<JsValue>();
            var set = new OrderedSet<JsValue>();
            JsValue[] distinct =
            {
                JsValue.Of(double.NaN), JsValue.Of(0.0), JsValue.Of(1), JsValue.Of("1"), JsValue.True, JsValue.False, JsValue.Null, JsValue.Undefined,
                JsValue.Of("h3"), JsValue.OfObject(one), JsValue.OfObject(other),
            };
            for (int i = 0; i < distinct.Length; i++) Assert.That(set.Add(distinct[i]), Is.True, "new: " + i);
            JsValue[] again =
            {
                JsValue.Of(0.0 / 0.0), JsValue.Of(-0.0), JsValue.Of(1.0), JsValue.Of("1"), JsValue.Of(true), JsValue.Of(false), JsValue.Null, JsValue.Undefined,
                JsValue.Of("h" + 3), JsValue.OfObject(one), JsValue.OfObject(other),
            };
            for (int i = 0; i < again.Length; i++)
            {
                Assert.That(set.Add(again[i]), Is.False, "the same key: " + i);
                Assert.That(again[i], Is.EqualTo(distinct[i]));
                Assert.That(again[i].GetHashCode(), Is.EqualTo(distinct[i].GetHashCode()), "the hash agrees: " + i);
                Assert.That(again[i] == distinct[i], Is.True);
            }
            Assert.That(set.Count, Is.EqualTo(distinct.Length));
            Assert.That(JsValue.OfObject(new List<JsValue>()) != JsValue.OfObject(new List<JsValue>()), Is.True, "two empty arrays are two keys");
            var map = new OrderedMap<JsValue, double>();
            map[JsValue.Of(-0.0)] = 5;
            Assert.That(map.TryGetValue(JsValue.Of(0.0), out double found) && found == 5, Is.True);
        }

        /// <summary>The object row reached from `row` by keys (string) and indices (int).</summary>
        private static SnapshotRow RowAt(SnapshotDoc doc, int row, params object[] steps)
        {
            for (int s = 0; s < steps.Length; s++)
            {
                SnapshotRow at = doc.Rows[row];
                SnapshotValue next = steps[s] is string key ? at.Values[at.Keys.IndexOf(key)] : at.Values[(int)steps[s]];
                Assert.That(next.Kind, Is.EqualTo(SnapshotValueKind.Ref), string.Join(".", steps));
                row = next.Row;
            }
            return doc.Rows[row];
        }

        private static bool IsWorldFormat(string file) => Path.GetFileName(file) == "world.json";

        /// <summary>
        /// A4: the fixture folders' files that are no world record: their indexes, the step order, the hashes of the after records, B2's frame
        /// list, and c7-1's argument files (probes-c7-1.mjs: `args-k.json`, createWorld's plain arguments, and `lie-k.json`, the content it reads
        /// for a place, both `{ version, source, tables }`; `argsrec-k.json`, the objects among the arguments as a probe record whose world holds
        /// only the fighters' inputs, the arena and the rules: World0ParityTests reads all three).
        /// </summary>
        private static readonly string[] NotARecordName = { "index.json", "step-order.json", "after.json", "frames.json.gz" };

        private static bool NotARecord(string name) =>
            Array.IndexOf(NotARecordName, name) >= 0 || System.Text.RegularExpressions.Regex.IsMatch(name, @"^(args|argsrec|lie)-\d+\.json$");

        /// <summary>A4: a record's text, a gzipped one (`.json.gz`) unzipped.</summary>
        private static string RecordText(string file)
        {
            if (!file.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllText(file);
            using (var stream = File.OpenRead(file))
            using (var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, System.Text.Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static void RoundTrip(string file)
        {
            string text = File.ReadAllText(file);
            var codec = new SnapshotCodec();
            SnapshotDoc doc = SnapshotDoc.Parse(text);
            string back;
            if (IsWorldFormat(file)) back = codec.Save(codec.Load(doc)).ToJson();
            else back = codec.SaveProbe(codec.LoadProbe(doc), FromOf(file)).ToJson();
            if (back == text) return;
            var differences = new SnapshotDiff { Relative = 0 }.Compare(doc, SnapshotDoc.Parse(back));
            Assert.Fail(file + ": the text differs; " + (differences.Count == 0 ? "no difference by value (row order or number text)" : string.Join("; ", differences)));
        }

        /// <summary>
        /// The same over a whole stepdump output (2v2, staff, sarhu60 ...), when HACS_PROBE_DIR names one (`node unity/Tools~/stepdump.mjs
        /// --fight sarhu60 --steps 1,600 --out DIR`): not committed, too large; the slices run it on their fights.
        /// </summary>
        [Test]
        public void RoundTripOverAStepdumpOutput()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_PROBE_DIR not set");
            string[] files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
            int done = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (name == "index.json" || name == "step-order.json") continue;
                RoundTrip(files[i]);
                done++;
            }
            Assert.That(done, Is.GreaterThan(0));
        }

        /// <summary>
        /// E2, the same with the Tables, when HACS_PROBE_DIR names a stepdump output: every row a probe record lists as a table object
        /// loads as it (by path, checked equal through its rows), the rest as new objects, and the save is the record byte for byte; a
        /// world.json (no list) binds by the fallback and saves back the same. Prints the load times and the listed rows that the Tables
        /// hold as another class than the place declares (SnapshotCodec.UnfitTableRows, a known gap).
        /// </summary>
        [Test]
        public void RoundTripOverAStepdumpOutputWithTheTables()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_PROBE_DIR not set");
            // (With HACS's pack: a record lists the rows of its modules too, scenarios.js, E4b part 2.)
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            var objects = new SnapshotCodec(tables);
            // (A4: every fixture folder's records too, gzipped ones included, so a re-record is proven over all of them.)
            var found = new List<string>(Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories));
            found.AddRange(Directory.GetFiles(dir, "*.json.gz", SearchOption.AllDirectories));
            string[] files = found.ToArray();
            System.Array.Sort(files, string.CompareOrdinal);
            var unfit = new OrderedSet<string>();
            var boundByModule = new OrderedMap<string, int>();
            var unfitByModule = new OrderedMap<string, int>();
            var blocked = new List<string>();
            int done = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (NotARecord(name)) continue;
                string text = RecordText(files[i]);
                SnapshotDoc doc = SnapshotDoc.Parse(text);
                // (A world in the source's own format has no probe root: stepdump's world.json, and B2's frame<n>.world.json.gz.)
                bool worldFormat = IsWorldFormat(files[i]) || !doc.Rows[doc.Root].Keys.Contains("world");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var bare = new SnapshotCodec();
                World bareWorld;
                try
                {
                    bareWorld = worldFormat ? bare.Load(doc) : bare.LoadProbe(doc);
                }
                catch (FormatException e) when (e.Message.Contains("binds this key"))
                {
                    // (A record the codec refuses with no Tables at all, a key the census never saw, each asserted where its phase is tested: c7-3b's
                    // stage records taken inside thinkAll, where ai.js's headcount is set (IntentPhaseTests, needs/c7-3b.md); B8's mech-torch with
                    // a body.inputs.look.faceId (FireGunsPhaseParityTests). Not the Tables' binding: listed, and the walk goes on.)
                    blocked.Add(files[i].Substring(dir.Length) + ": " + e.Message);
                    continue;
                }
                long bareMs = clock.ElapsedMilliseconds;
                // The boundary a record was written at decides what a save writes (Lifetime); a stepdump output says it in the file's name, any
                // other record is saved at the first boundary at which the codec without the Tables writes it back as it is.
                Lifetime boundary = FromOf(files[i]);
                if (!worldFormat && bare.SaveProbe(bareWorld, boundary).ToJson() != text)
                    foreach (Lifetime other in new[] { Lifetime.Step, Lifetime.Substep, Lifetime.Carried }) // js-for-of
                        if (bare.SaveProbe(bareWorld, other).ToJson() == text) { boundary = other; break; }
                var codec = new SnapshotCodec(tables);
                clock.Restart();
                World world = worldFormat ? codec.Load(doc) : codec.LoadProbe(doc);
                long loadMs = clock.ElapsedMilliseconds;
                string back = worldFormat ? codec.Save(world).ToJson() : codec.SaveProbe(world, boundary).ToJson();
                TestContext.Progress.WriteLine(files[i].Substring(dir.Length) + ": " + doc.Rows.Count + " rows, load without the Tables " + bareMs + " ms, with them "
                    + loadMs + " ms (" + (worldFormat ? "deep-equality fallback" : "recorded list") + ")");
                for (int u = 0; u < codec.UnfitTableRows.Count; u++) unfit.Add(SnapshotDiff.Label(codec.UnfitTableRows[u]));
                // E4b (4): every listed row loaded as the Tables' own object at its path (ReferenceEquals), or, where the place declares
                // another class than the Tables hold there, as a new object the load reported (UnfitTableRows, E2's known gap).
                var unfitPaths = new OrderedSet<string>();
                for (int u = 0; u < codec.UnfitTableRows.Count; u++)
                {
                    // ("<place> = <path>: <why>", SnapshotCodec.Make: another class, no table yet (A4) or the sharing lacking (A4); a path
                    // holds a colon but never a colon and a space.)
                    string report = codec.UnfitTableRows[u];
                    int from = report.IndexOf(" = ", StringComparison.Ordinal) + 3;
                    unfitPaths.Add(report.Substring(from, report.IndexOf(": ", from, StringComparison.Ordinal) - from));
                }
                foreach (KeyValuePair<object, string> listed in codec.ListedObjects) // js-for-of
                {
                    string module = listed.Value.Substring(0, listed.Value.IndexOf(':'));
                    if (ReferenceEquals(objects.TableObjectAt(listed.Value), listed.Key)) boundByModule[module] = (boundByModule.TryGetValue(module, out int b) ? b : 0) + 1;
                    else
                    {
                        Assert.That(unfitPaths.Contains(listed.Value), Is.True, files[i] + ": the row listed at " + listed.Value + " loaded as another object than the Tables hold there, and the load did not report it unfit");
                        unfitByModule[module] = (unfitByModule.TryGetValue(module, out int n) ? n : 0) + 1;
                    }
                }
                if (back != text)
                {
                    var differences = new SnapshotDiff { Relative = 0 }.Compare(doc, SnapshotDoc.Parse(back));
                    Assert.Fail(files[i] + ": the text differs; " + (differences.Count == 0 ? "no difference by value (row order or number text)" : string.Join("; ", differences)));
                }
                done++;
            }
            foreach (string row in unfit) TestContext.Progress.WriteLine("unfit: " + row); // js-for-of
            foreach (KeyValuePair<string, int> module in boundByModule) TestContext.Progress.WriteLine("bound by reference: " + module.Key + " " + module.Value + " rows"); // js-for-of
            foreach (KeyValuePair<string, int> module in unfitByModule) TestContext.Progress.WriteLine("loaded unfit: " + module.Key + " " + module.Value + " rows"); // js-for-of
            foreach (string file in blocked) TestContext.Progress.WriteLine("refused by the codec without the Tables: " + file); // js-for-of
            TestContext.Progress.WriteLine("records round-tripped " + done + ", blocked " + blocked.Count);
            Assert.That(done, Is.GreaterThan(0));
        }

        private static string Probe(string step, string suffix)
        {
            string[] files = Directory.GetFiles(Path.Combine(ProbeDir, "duel", step), "*-" + suffix + ".json");
            Assert.That(files.Length, Is.EqualTo(1), step + " " + suffix);
            return Path.GetFileName(files[0]);
        }

        private static string KeyOf(FieldInfo field)
        {
            var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
            return js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1);
        }

        /// <summary>A different value of the field's type: numbers +1, booleans flipped, strings lengthened, a held object dropped, an absent one made.</summary>
        private static bool Poke(Type type, object value, out object poked)
        {
            poked = null;
            Type plain = Nullable.GetUnderlyingType(type) ?? type;
            if (plain == typeof(double)) { poked = value == null ? 1.0 : (double)value + 1 == (double)value ? 0.5 : (double)value + 1; return true; }
            if (plain == typeof(int)) { poked = value == null ? 1 : (int)value + 1; return true; }
            if (plain == typeof(uint)) { poked = value == null ? 1u : (uint)value + 1u; return true; }
            if (plain == typeof(bool)) { poked = value == null || !(bool)value; return true; }
            if (type == typeof(string)) { poked = (string)value + "~"; return true; }
            if (type == typeof(JsValue)) { poked = ((JsValue)value).Kind == JsKind.Number ? JsValue.Of(((JsValue)value).Number + 1) : JsValue.Of(1.0); return true; }
            if (type.IsValueType) return false;
            if (value != null) return true;
            if (type == typeof(JsFunction)) { poked = JsFunction.Held; return true; }
            if (type.IsArray) { poked = Array.CreateInstance(type.GetElementType(), 0); return true; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(OrderedMap<,>)) { poked = Activator.CreateInstance(type, new object[] { type.GetGenericArguments()[0] == typeof(string) }); return true; }
            ConstructorInfo make = type.GetConstructor(Type.EmptyTypes);
            if (make == null) return false;
            poked = make.Invoke(null);
            return true;
        }

        /// <summary>The first object of each class reached from the root, fields first, depth first.</summary>
        private static void Collect(object value, List<object> firstOfType, OrderedSet<Type> types, OrderedSet<object> seen)
        {
            if (value == null || value is string || value.GetType().IsValueType && !(value is JsValue)) return;
            if (value is JsValue any)
            {
                if (any.Kind == JsKind.Object) Collect(any.Object, firstOfType, types, seen);
                return;
            }
            if (!seen.Add(value)) return;
            Type type = value.GetType();
            if (value is IEnumerable items)
            {
                if (type.IsArray && type.GetElementType().IsPrimitive) return;
                foreach (object item in items) // js-for-of
                {
                    if (item != null && item.GetType().IsGenericType && item.GetType().GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                    {
                        Collect(item.GetType().GetProperty("Key").GetValue(item), firstOfType, types, seen);
                        Collect(item.GetType().GetProperty("Value").GetValue(item), firstOfType, types, seen);
                    }
                    else Collect(item, firstOfType, types, seen);
                }
                return;
            }
            if (types.Add(type)) firstOfType.Add(value);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++) Collect(fields[i].GetValue(value), firstOfType, types, seen);
        }

        private static void AssertOrder(DataNode fired, Type phases, int count)
        {
            string[] names = Enum.GetNames(phases);
            Assert.That(fired.Count, Is.EqualTo(names.Length), phases.Name);
            Assert.That(count, Is.EqualTo(names.Length));
            for (int i = 0; i < names.Length; i++)
            {
                Assert.That((int)Enum.Parse(phases, names[i]), Is.EqualTo(i), phases.Name + "." + names[i] + " is in declaration order");
                Assert.That(fired[i].Text(), Is.EqualTo(char.ToLowerInvariant(names[i][0]) + names[i].Substring(1)), phases.Name + "[" + i + "]");
            }
        }

        /// <summary>Tools~/probe-fields.json (what the JS probes dump) is the [Lives] and [Memo] attributes, now: rerun gen-shape.mjs when this fails.</summary>
        [Test]
        public void ProbeFieldsAreTheLivesAttributes()
        {
            string path = Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "probe-fields.json");
            DataNode file = Data.Parse(File.ReadAllText(path), "probe-fields.json");
            DataNode engine = file["engine"];
            FieldInfo[] modules = typeof(EngineState).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(engine.Count, Is.EqualTo(modules.Length), "one entry per EngineState member");
            for (int m = 0; m < modules.Length; m++)
            {
                DataNode list = engine[KeyOf(modules[m])];
                var expected = new List<FieldInfo>();
                FieldInfo[] fields = modules[m].FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < fields.Length; i++)
                {
                    var lives = (LivesAttribute)fields[i].GetCustomAttribute(typeof(LivesAttribute), false);
                    Assert.That(lives, Is.Not.Null, modules[m].FieldType.Name + "." + fields[i].Name + " has its [Lives]");
                    if (lives.Lifetime != Lifetime.Scratch) expected.Add(fields[i]);
                }
                Assert.That(list.Count, Is.EqualTo(expected.Count), modules[m].Name);
                for (int i = 0; i < expected.Count; i++)
                {
                    var lives = (LivesAttribute)expected[i].GetCustomAttribute(typeof(LivesAttribute), false);
                    Assert.That(list[i]["key"].Text(), Is.EqualTo(KeyOf(expected[i])), list[i].Path);
                    Assert.That(list[i]["lifetime"].Text(), Is.EqualTo(lives.Lifetime.ToString()), list[i].Path);
                    Assert.That(list[i].Has("local") ? list[i]["local"].Text() : null, Is.EqualTo(lives.Local), list[i].Path);
                }
            }
            FieldInfo[] memo = typeof(MemoTables).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(file["memo"].Count, Is.EqualTo(memo.Length));
            for (int i = 0; i < memo.Length; i++)
            {
                var tag = (MemoAttribute)memo[i].GetCustomAttribute(typeof(MemoAttribute), false);
                Assert.That(tag, Is.Not.Null, "MemoTables." + memo[i].Name + " has its [Memo]");
                Assert.That(file["memo"][i]["key"].Text(), Is.EqualTo(KeyOf(memo[i])));
                Assert.That(file["memo"][i]["module"].Text(), Is.EqualTo(tag.Module));
            }
        }

        [TestCase(0.1, "0.1")]
        [TestCase(1e21, "1e+21")]
        [TestCase(1e-7, "1e-7")]
        [TestCase(0.000001, "0.000001")]
        [TestCase(123456789012345680000.0, "123456789012345680000")]
        [TestCase(5e-324, "5e-324")]
        [TestCase(1.7976931348623157e308, "1.7976931348623157e+308")]
        [TestCase(-0.0, "0")]
        [TestCase(-1.5, "-1.5")]
        [TestCase(1.0 / 3, "0.3333333333333333")]
        [TestCase(2.0 / 3, "0.6666666666666666")]
        [TestCase(9007199254740993.0, "9007199254740992")]
        [TestCase(1e-6 * 1.5, "0.0000015")]
        public void NumberToStringIsJsString(double x, string expected)
        {
            Assert.That(Js.NumberToString(x), Is.EqualTo(expected));
        }
    }
}
