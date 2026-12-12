// Slice B3-T: the level tables generated as data (Content/Levels: StagesTables.g.cs by gen-stages.mjs, LevelObjects, LevelTables), and HACS's
// pack registering the eleven level modules as the identity modules they are (Content/HacsPack.cs). The proof:
//   - the objects are made as the census' classes of the places a world holds them at, what the modules share shared (LevelObjects' Failures
//     and Untyped empty), and every node of census-byref.json's level modules resolves in the pack's Tables to an object of each place's class;
//   - every corpus world that holds a level module's object (Tests/Probes~/b3-t, probes-b3-t.mjs: the five census fights at their first step)
//     loads with the pack's Tables with each row listed at a level module's path bound to the pack's own object, checked by the codec equal to
//     the recorded row through every row below it with the sharing the same (SnapshotCodec.BindListed); loaded unfit only what holds
//     places/pyongyang.js's weather (B7, parked), and saved back as the record;
//   - the stage definitions by value (Tests/Golden/stage-defs.json, golden/stage-defs.mjs): every export's canonical text, and each stage's
//     sections, solids, spawns and mechanisms, against the live modules.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class LevelTablesTests
    {
        private static readonly Tables Packed = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b3-t");

        /// <summary>The eleven level modules of probe/identity.mjs TABLE_MODULES.</summary>
        private static readonly string[] LevelModules =
        {
            "levelmode/awareness.js", "levelmode/presets.js", "levelmode/stages/dnbuild.js", "levelmode/stages/dunnottar-sewer.js", "levelmode/stages/dunnottar-chapel.js",
            "levelmode/stages/dunnottar-vault.js", "levelmode/stages/dunnottar-light.js", "levelmode/stages/dunnottar.js", "levelmode/stages/pyongyang-night.js",
            "levelmode/stages/testyard-vault.js", "levelmode/stages/testyard.js",
        };

        private static string RecordText(string name)
        {
            using (FileStream stream = File.OpenRead(Path.Combine(ProbeDir, name)))
            using (var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static List<K> KeysOf<K, V>(OrderedMap<K, V> map)
        {
            var keys = new List<K>();
            map.KeysInto(keys);
            return keys;
        }

        private static bool IsLevelPath(string path) => Array.IndexOf(LevelModules, path.Substring(0, path.IndexOf(':'))) >= 0;

        [Test]
        public void TheLevelObjectsAreTheirPlacesClassesAndShareWhatTheModulesShare()
        {
            LevelObjects objects = LevelObjects.Load();
            Assert.That(objects.Failures, Is.Empty, "every census place made as its class");
            Assert.That(objects.Untyped, Is.Empty, "AWARE taken as world.stage.aware.config's class");
            var levels = new LevelTables(objects);
            Assert.That(levels.Awareness.Aware, Is.InstanceOf<AwareConfig>());
            var testyard = (Def)levels.Testyard.Testyard;
            var dunnottar = (Def)levels.Dunnottar.Dunnottar;
            Assert.That(levels.PyongyangNight.PyongyangNight, Is.InstanceOf<Def>());
            // testyard.js:131 `sections: [testYard, testHall, testVault]`: the vault is testyard-vault.js's object.
            Assert.That(testyard.Sections[2], Is.SameAs(levels.TestyardVault.Testvault));
            // testyard-vault.js:36 `inputs: LEVEL_PRESETS.cabyMiner`: the preset itself.
            var presets = (OrderedMap<string, JsValue>)levels.Presets.LevelPresets;
            Assert.That(testyard.Sections[2].Spawns[0].Inputs, Is.SameAs(presets["cabyMiner"].Object));
            Assert.That(presets["cabyMiner"].Object, Is.InstanceOf<LevelSpawnDefInputs>());
            // dunnottar.js DUNNOTTAR.levels is dnbuild.js DN_LEVELS; its ending is dunnottar-chapel.js DN_ENDING.
            Assert.That(dunnottar.Levels, Is.SameAs(levels.Dnbuild.DnLevels));
            Assert.That(dunnottar.Ending, Is.SameAs(levels.DunnottarChapel.DnEnding));
            Assert.That(dunnottar.Regions.Cesspool, Is.SameAs(levels.DunnottarSewer.DnCesspoolRegion));
            // dnbuild.js:9 `export const Y = DN_Y`: one object.
            Assert.That(levels.Dnbuild.Y, Is.SameAs(levels.Dnbuild.DnY));
            // stages.js STAGES: the modules' own stages.
            var stages = (OrderedMap<string, JsValue>)levels.Stages.Stages;
            Assert.That(KeysOf(stages), Is.EqualTo(new[] { "testyard", "dunnottar", "pyongyangNight" }));
            Assert.That(stages["dunnottar"].Object, Is.SameAs(dunnottar));
            Assert.That(levels.DunnottarVault.DnVaultSteps, Is.EqualTo(31));
            Assert.That(levels.DunnottarSewer.DnNonameSpawn, Is.EqualTo("noname"));
        }

        /// <summary>
        /// Every node census-byref.json lists for the level modules (A4c's walk of 419 corpus fights: each object a world held, by its first path,
        /// with every place it was held at) resolves, in the pack's Tables, to an object each of its places declares (a JsValue place takes any).
        /// </summary>
        [Test]
        public void EveryCensusNodeOfTheLevelModulesIsItsPlacesClass()
        {
            DataNode census = Data.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "census-byref.json"))), "census-byref.json");
            var codec = new SnapshotCodec(Packed);
            var types = LevelObjects.Load();
            int nodes = 0, places = 0;
            var modules = new OrderedSet<string>();
            foreach (DataNode module in census["modules"].Items) // js-for-of
            {
                string file = module["module"].Text();
                if (Array.IndexOf(LevelModules, file) < 0) continue;
                modules.Add(file);
                foreach (DataNode exported in module["exports"].Items) // js-for-of
                    foreach (DataNode node in exported["nodes"].Items) // js-for-of
                    {
                        string path = node["path"].Text();
                        object held = codec.TableObjectAt(path);
                        Assert.That(held, Is.Not.Null, path + ": resolves in the pack's Tables");
                        nodes++;
                        foreach (DataNode place in node["held"].Items) // js-for-of
                        {
                            (Type type, Type[] _) = types.TypeAt(place["at"].Text());
                            if (type != typeof(JsValue)) Assert.That(held, Is.InstanceOf(type), path + " held at " + place["at"].Text());
                            places++;
                        }
                    }
            }
            TestContext.Progress.WriteLine("census-byref.json: " + nodes + " nodes of " + modules.Count + " level modules, " + places + " places");
            Assert.That(modules.Count, Is.EqualTo(LevelModules.Length));
            Assert.That(nodes, Is.EqualTo(10486), "census-byref.json's level nodes (its own count, node unity/Tools~: 10,486 nodes, 10,722 places)");
            Assert.That(places, Is.EqualTo(10722));
        }

        private static IEnumerable<string> Records() => new[] { "level-testyard.json.gz", "level-dunnottar.json.gz", "level-pyongyangNight.json.gz", "level-bandage.json.gz", "heard-whipping.json.gz" };

        /// <summary>
        /// The corpus worlds that hold the level modules' objects: every row listed at a level module's path loads as the pack's own object there
        /// (the codec checks each against its row by value, through every row below it, with the sharing the same, or throws); unfit only
        /// places/pyongyang.js's weather (B7's NoTableYet) and a level row that holds, below it, a row the record lists at places/pyongyang.js or
        /// scenarios.js (pyongyang-night.js's town: its townWeather holds the place's fog and mist, its sections the pyongyang arena's terrain heights),
        /// "lacks the source's sharing below it"; and the save is the record. level-pyongyangNight is read without its scenarios.js listing (its
        /// rows then load as new objects, as without Tables): the pack's ScenariosModule does not hold the pyongyang arena's terrain (B6/B7:
        /// ThePyongyangNightRecordStillLacksTheScenariosTerrain).
        /// </summary>
        [Test]
        public void TheRecordedLevelWorldsBindTheLevelRowsToThePacksObjects()
        {
            var bound = new OrderedMap<string, int>();
            var unfit = new OrderedSet<string>();
            foreach (string name in Records()) // js-for-of
            {
                string text = RecordText(name);
                OrderedSet<int> holdingB7 = RowsHolding(SnapshotDoc.Parse(text), "places/pyongyang.js:", "scenarios.js:");
                SnapshotDoc doc = name == "level-pyongyangNight.json.gz" ? WithoutListed(text, "scenarios.js") : SnapshotDoc.Parse(text);
                if (name == "level-pyongyangNight.json.gz") text = doc.ToJson();
                OrderedMap<string, int> rowAt = ListedRows(doc);
                var codec = new SnapshotCodec(Packed);
                World world = codec.LoadProbe(doc);
                var unfitPaths = new OrderedSet<string>();
                foreach (string report in codec.UnfitTableRows) // js-for-of
                {
                    int from = report.IndexOf(" = ", StringComparison.Ordinal) + 3;
                    string path = report.Substring(from, report.IndexOf(": ", from, StringComparison.Ordinal) - from);
                    unfitPaths.Add(path);
                    unfit.Add(path + ": " + report.Substring(report.IndexOf(": ", from, StringComparison.Ordinal) + 2));
                    bool weather = path.StartsWith("places/pyongyang.js:", StringComparison.Ordinal);
                    bool holder = rowAt.TryGetValue(path, out int listedRow) && holdingB7.Contains(listedRow) && report.EndsWith("lacks the source's sharing below it", StringComparison.Ordinal);
                    Assert.That(weather || holder, Is.True, name + ": loaded unfit: " + report);
                }
                int levelRows = 0;
                foreach (KeyValuePair<object, string> listed in codec.ListedObjects) // js-for-of
                {
                    if (!IsLevelPath(listed.Value)) continue;
                    levelRows++;
                    if (unfitPaths.Contains(listed.Value)) continue;
                    Assert.That(listed.Key, Is.SameAs(codec.TableObjectAt(listed.Value)), name + ": the row listed at " + listed.Value + " is the pack's object");
                    string module = listed.Value.Substring(0, listed.Value.IndexOf(':'));
                    bound[module] = (bound.TryGetValue(module, out int n) ? n : 0) + 1;
                }
                Assert.That(levelRows, Is.GreaterThan(0), name + " lists level rows");
                Assert.That(world.Stage.Def, Is.Not.Null);
                Assert.That(codec.SaveProbe(world, Lifetime.Step).ToJson(), Is.EqualTo(text), name + ": saved, the record");
                TestContext.Progress.WriteLine(name + ": " + levelRows + " level rows listed, " + codec.UnfitTableRows.Count + " unfit");
            }
            foreach (KeyValuePair<string, int> module in bound) TestContext.Progress.WriteLine("bound: " + module.Key + " " + module.Value + " rows"); // js-for-of
            foreach (string row in unfit) TestContext.Progress.WriteLine("unfit: " + row); // js-for-of
            Assert.That(KeysOf(bound), Is.EquivalentTo(LevelModules), "every level module's rows bind in some record");
        }

        /// <summary>The rows a record's `tables` lists, by path.</summary>
        private static OrderedMap<string, int> ListedRows(SnapshotDoc doc)
        {
            SnapshotRow root = doc.Rows[doc.Root];
            SnapshotRow list = doc.Rows[root.Values[root.Keys.IndexOf("tables")].Row];
            var rows = new OrderedMap<string, int>();
            for (int i = 0; i + 1 < list.Values.Count; i += 2) rows[list.Values[i + 1].Text] = list.Values[i].Row;
            return rows;
        }

        /// <summary>Every row of a record that holds, at any depth below it, a row it lists at a path starting with one of <paramref name="prefixes"/>.</summary>
        private static OrderedSet<int> RowsHolding(SnapshotDoc doc, params string[] prefixes)
        {
            var parents = new List<int>[doc.Rows.Count];
            for (int r = 0; r < doc.Rows.Count; r++)
                foreach (SnapshotValue v in doc.Rows[r].Values) // js-for-of
                    if (v.Kind == SnapshotValueKind.Ref) (parents[v.Row] ??= new List<int>()).Add(r);
            var holding = new OrderedSet<int>();
            var todo = new List<int>();
            foreach (KeyValuePair<string, int> listed in ListedRows(doc)) // js-for-of
                foreach (string prefix in prefixes) if (listed.Key.StartsWith(prefix, StringComparison.Ordinal)) todo.Add(listed.Value); // js-for-of
            while (todo.Count > 0)
            {
                int r = todo[todo.Count - 1];
                todo.RemoveAt(todo.Count - 1);
                if (parents[r] == null) continue;
                foreach (int parent in parents[r]) if (holding.Add(parent)) todo.Add(parent); // js-for-of
            }
            return holding;
        }

        /// <summary>A probe record's text with the rows its `tables` lists at <paramref name="module"/>'s paths no longer listed.</summary>
        private static SnapshotDoc WithoutListed(string text, string module)
        {
            SnapshotDoc doc = SnapshotDoc.Parse(text);
            SnapshotRow root = doc.Rows[doc.Root];
            SnapshotRow list = doc.Rows[root.Values[root.Keys.IndexOf("tables")].Row];
            for (int i = list.Values.Count - 2; i >= 0; i -= 2)
                if (list.Values[i + 1].Text.StartsWith(module + ":", StringComparison.Ordinal)) list.Values.RemoveRange(i, 2);
            return doc;
        }

        /// <summary>
        /// Tripwire (needs/b3-t.md): level-pyongyangNight lists three rows at scenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[n].heights,
        /// which HACS's pack does not hold (ScenariosModule leaves the pyongyang arena's terrain, B7's), so it does not load with the pack's
        /// Tables. When it does, this fails: drop WithoutListed above.
        /// </summary>
        [Test]
        public void ThePyongyangNightRecordStillLacksTheScenariosTerrain()
        {
            var codec = new SnapshotCodec(Packed);
            Assert.That(() => codec.LoadProbe(SnapshotDoc.Parse(RecordText("level-pyongyangNight.json.gz"))),
                Throws.TypeOf<FormatException>().With.Message.Contains("listed as the table object scenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[0].heights, which these Tables do not hold"));
        }

        /// <summary>The level world records' table rows bind as the stage definition itself where the record's def is the module's (not bandage's spread).</summary>
        [Test]
        public void ALoadedLevelWorldHoldsTheStageItself()
        {
            var codec = new SnapshotCodec(Packed);
            World dunnottar = codec.LoadProbe(SnapshotDoc.Parse(RecordText("level-dunnottar.json.gz")));
            Assert.That(dunnottar.Stage.Def, Is.SameAs(LevelTables.Stage(Packed, "dunnottar")), "world.stage.def === DUNNOTTAR");
            World testyard = new SnapshotCodec(Packed).LoadProbe(SnapshotDoc.Parse(RecordText("level-testyard.json.gz")));
            Assert.That(testyard.Stage.Def, Is.SameAs(LevelTables.Stage(Packed, "testyard")), "world.stage.def === TESTYARD");
            Assert.That(testyard.Stage.Aware.ConfigValue.Hear, Is.SameAs(LevelTables.Aware(Packed).Hear), "aware.config.hear === AWARE.hear");
            World bandage = new SnapshotCodec(Packed).LoadProbe(SnapshotDoc.Parse(RecordText("level-bandage.json.gz")));
            Assert.That(bandage.Stage.Def, Is.Not.SameAs(LevelTables.Stage(Packed, "testyard")), "`{ ...E.testyard, aware }`: a new def");
            Assert.That(bandage.Stage.Def.Sections, Is.SameAs(LevelTables.Stage(Packed, "testyard").Sections), "holding TESTYARD's own sections");
            Assert.That(LevelTables.Stage(Packed, "noSuchStage"), Is.Null);
        }
    }
}
