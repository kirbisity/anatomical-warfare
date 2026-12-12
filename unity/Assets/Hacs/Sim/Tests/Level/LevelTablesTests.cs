// Slice B3-T: the level tables generated as data (Content/Levels: StagesTables.g.cs by gen-stages.mjs, LevelObjects, LevelTables), and HACS's
// pack registering the eleven level modules as the identity modules they are (Content/HacsPack.cs). The proof:
//   - the objects are made as the census' classes of the places a world holds them at, what the modules share shared (LevelObjects' Failures
//     and Untyped empty), and every node of census-byref.json's level modules resolves in the pack's Tables to an object of each place's class;
//   - every corpus world that holds a level module's object (Tests/Probes~/b3-t, probes-b3-t.mjs: the five census fights at their first step)
//     loads with the pack's Tables with each row listed at a level module's path bound to the pack's own object, checked by the codec equal to
//     the recorded row through every row below it with the sharing the same (SnapshotCodec.BindListed); none loaded unfit, pyongyang-night.js's
//     town holding B7's place's own objects (WhatTheLevelHoldsOfThePlaceIsThePlacesOwn); and saved back as the record;
//   - the exports no census place reaches, made untyped, named (UntypedAsOfToday);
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
        /// (the codec checks each against its row by value, through every row below it, with the sharing the same, or throws); unfit exactly
        /// none, level-pyongyangNight's town too, which holds B7's place's objects (its townWeather places/pyongyang.js's fog and mist; its
        /// sections[3].terrain the heights of the pyongyang arena's floor, scenarios.js's), the level objects the place's own
        /// (<see cref="WhatTheLevelHoldsOfThePlaceIsThePlacesOwn"/>); and the save is the record. Every record is read whole.
        /// </summary>
        [Test]
        public void TheRecordedLevelWorldsBindTheLevelRowsToThePacksObjects()
        {
            var bound = new OrderedMap<string, int>();
            var unfit = new OrderedSet<string>();
            foreach (string name in Records()) // js-for-of
            {
                string text = RecordText(name);
                SnapshotDoc doc = SnapshotDoc.Parse(text);
                var codec = new SnapshotCodec(Packed);
                World world = codec.LoadProbe(doc);
                var unfitPaths = new OrderedSet<string>();
                var unfitHere = new List<string>();
                foreach (string report in codec.UnfitTableRows) // js-for-of
                {
                    int from = report.IndexOf(" = ", StringComparison.Ordinal) + 3;
                    string path = report.Substring(from, report.IndexOf(": ", from, StringComparison.Ordinal) - from);
                    string why = report.Substring(report.IndexOf(": ", from, StringComparison.Ordinal) + 2);
                    unfitPaths.Add(path);
                    unfit.Add(path + ": " + why);
                    unfitHere.Add(path + ": " + (why.StartsWith("no table on these Tables yet", StringComparison.Ordinal) ? "no table on these Tables yet" : why));
                }
                Assert.That(unfitHere, Is.Empty, name + ": the rows loaded unfit");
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

        /// <summary>
        /// The level data's objects that are another identity module's (StagesTables.Foreign, gen-stages.mjs: tablePaths gives them that
        /// module's path), each `<level path>` TAB `<that module's path>`: pyongyang-night.js's town weather holds places/pyongyang.js's fog and
        /// mist (`{ name: 'night', ...PYONGYANG_WEATHER.night }`), its town section's terrain the heights of the place's floor (pnSolids: the
        /// place's solids, whose heights pyongyangTownTerrain's moved solids share).
        /// </summary>
        private static readonly string[] ForeignAsOfToday =
        {
            "levelmode/stages/pyongyang-night.js:PYONGYANG_NIGHT.townWeather.mist\tplaces/pyongyang.js:PYONGYANG_WEATHER.night.mist",
            "levelmode/stages/pyongyang-night.js:PYONGYANG_NIGHT.townWeather.fog\tplaces/pyongyang.js:PYONGYANG_PLACE.fog",
            "levelmode/stages/pyongyang-night.js:PYONGYANG_NIGHT.sections[3].terrain[0].heights\tscenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[0].heights",
            "levelmode/stages/pyongyang-night.js:PYONGYANG_NIGHT.sections[3].terrain[1].heights\tscenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[1].heights",
            "levelmode/stages/pyongyang-night.js:PYONGYANG_NIGHT.sections[3].terrain[2].heights\tscenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[2].heights",
        };

        /// <summary>
        /// What the level holds of the place is the place's own: the foreign objects are these and no more, and in HACS's Tables each level path
        /// resolves to the very object of its module's path (HacsPack builds the level modules over the places' holders). LevelObjects says
        /// which it took: all five, given the places' holders (none failing its check against its row); none without, five copies.
        /// </summary>
        [Test]
        public void WhatTheLevelHoldsOfThePlaceIsThePlacesOwn()
        {
            Assert.That(StagesTables.Foreign.Split('\n'), Is.EqualTo(ForeignAsOfToday), "gen-stages.mjs Foreign");
            var codec = new SnapshotCodec(Packed);
            foreach (string line in ForeignAsOfToday) // js-for-of
            {
                string[] parts = line.Split('\t');
                object own = codec.TableObjectAt(parts[1]);
                Assert.That(own, Is.Not.Null, "HACS's Tables hold " + parts[1]);
                Assert.That(codec.TableObjectAt(parts[0]), Is.SameAs(own), parts[0] + " is " + parts[1]);
            }
            var places = new PlacesPack.PlacedModules(name => SimFiles.Read("Data", name));
            var held = new OrderedMap<string, object>();
            held["places/pyongyang.js"] = places.Placed("places/pyongyang.js", null);
            held["scenarios.js"] = places.Placed("scenarios.js", new ScenariosModule(ScenariosTables.Load()));
            LevelObjects placed = LevelObjects.Load(file => held.TryGetValue(file, out object holder) ? holder : null);
            Assert.That(placed.Failures, Is.Empty, "each checked equal to its row");
            Assert.That(placed.OwnCopies, Is.Empty);
            Assert.That(placed.FromTheirModules.Count, Is.EqualTo(ForeignAsOfToday.Length));
            LevelObjects alone = LevelObjects.Load();
            Assert.That(alone.FromTheirModules, Is.Empty);
            Assert.That(alone.OwnCopies.Count, Is.EqualTo(ForeignAsOfToday.Length), "without the places, each a copy, said");
        }

        /// <summary>
        /// The level modules' object exports no census place nor StagesTables.TypedAs reaches (no corpus world holds them: the builders' inputs
        /// the stages are made from, LEVEL_PRESETS (levelPreset copies), STAGES), made untyped: an OrderedMap&lt;string, JsValue&gt; or a List&lt;JsValue&gt;
        /// (needs/b3-t.md: what would type them). 35 of the 48.
        /// </summary>
        private static readonly string[] UntypedAsOfToday =
        {
            "levelmode/presets.js:LEVEL_PRESETS", "levelmode/presets.js:LEVEL_PRESET_KEYS",
            "levelmode/stages/dnbuild.js:DN_Y", "levelmode/stages/dnbuild.js:Y", "levelmode/stages/dnbuild.js:DN_FACE", "levelmode/stages/dnbuild.js:DIRS",
            "levelmode/stages/dunnottar-sewer.js:DN_CAVE", "levelmode/stages/dunnottar-sewer.js:DN_CAVE_STAIR", "levelmode/stages/dunnottar-sewer.js:DN_CESSPOOL",
            "levelmode/stages/dunnottar-sewer.js:DN_CESSPOOL_SEAL", "levelmode/stages/dunnottar-sewer.js:DN_REST", "levelmode/stages/dunnottar-sewer.js:DN_POCKET",
            "levelmode/stages/dunnottar-sewer.js:DN_SEAGATE_DOOR",
            "levelmode/stages/dunnottar-chapel.js:DN_CHAPEL", "levelmode/stages/dunnottar-chapel.js:DN_HORDE", "levelmode/stages/dunnottar-chapel.js:DN_GARDEROBE",
            "levelmode/stages/dunnottar-vault.js:DN_SHAFT", "levelmode/stages/dunnottar-vault.js:DN_SHAFT_SPIRAL", "levelmode/stages/dunnottar-vault.js:DN_SHAFT_ROUTE",
            "levelmode/stages/dunnottar-light.js:DN_INTERIOR",
            "levelmode/stages/dunnottar.js:DN_RAVINE", "levelmode/stages/dunnottar.js:DN_BRIDGE", "levelmode/stages/dunnottar.js:DN_BARBICAN",
            "levelmode/stages/dunnottar.js:DN_LOOPS", "levelmode/stages/dunnottar.js:DN_ARCH_BAR", "levelmode/stages/dunnottar.js:DN_TEAM",
            "levelmode/stages/dunnottar.js:DUNNOTTAR_ROUTE", "levelmode/stages/dunnottar.js:DUNNOTTAR_SEWER_ROUTE", "levelmode/stages/dunnottar.js:DUNNOTTAR_SHORTCUTS",
            "levelmode/stages/dunnottar.js:DUNNOTTAR_BRANCHES",
            "levelmode/stages/pyongyang-night.js:NIGHT_CAST", "levelmode/stages/pyongyang-night.js:NIGHT_GAP", "levelmode/stages/pyongyang-night.js:NIGHT_START",
            "levelmode/stages/pyongyang-night.js:NIGHT_ROUTE",
            "levelmode/stages.js:STAGES",
        };

        /// <summary>
        /// The untyped exports are these and no more (each untyped as the codec makes a row no class types), so a lane that reads one as a class
        /// learns it here, not at a late cast: an export a census place or a TypedAs line comes to reach leaves the list, and this fails.
        /// </summary>
        [Test]
        public void TheUntypedExportsAreTheseAndNoMore()
        {
            LevelObjects objects = LevelObjects.Load();
            Assert.That(objects.UntypedExports, Is.EqualTo(UntypedAsOfToday), "the object exports no census place nor TypedAs reaches, in the modules' order");
            foreach (string export in objects.UntypedExports) // js-for-of
            {
                object made = objects.Export(export.Substring(0, export.IndexOf(':')), export.Substring(export.IndexOf(':') + 1));
                Assert.That(made is OrderedMap<string, JsValue> || made is List<JsValue>, Is.True, export + " is untyped: a " + made.GetType().Name);
            }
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
