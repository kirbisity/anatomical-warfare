// Slice B7: Battle Mode's Pyongyang (scenarios.js:2510) from C#'s own world 0, with the place's floor on the Tables (Content/Places/PlacesPack).
// Fixtures: Tests/Probes~/b7-pyongyang/<fight>/, written by unity/Tools~/probes-b7-pyongyang.mjs from ORC's recorder (the fight's createWorld
// call, world0/, and its dense index, index.json: every step's two worldHashes to the JS's end).
// - TheFloorIsTheTablesOwn: the record lists the floor at scenarios.js:SCENARIOS.pyongyang.arena.terrain, its 931 solids, the three fields'
//   heights and its normal; the codec binds each to the Tables' own (PyongyangTown.TownTerrain), each matched against its row by value
//   (SnapshotCodec.BindListed, its `grid` a Map matched entry by entry), and none loads unfit; world 0 saved lists the floor, no Map, and
//   loads back bound and saves the same text.
// - World0AndItsFirstStepAreTheJs: world 0 made again by C# (World0Args), then the driver's think and step: step 1's think hash is the
//   JS's (the world by value, through sim.js:347 worldHash); its step hash may differ since D58 (posed men carried by their travel).
// - RunsToItsEnd: from that world 0, think then step at 1/60 s (probe/corpus.mjs stepOut) to a side's win or 1800 steps, with no stop
//   (D47: a battle is judged by running to its end; a later hash difference is logged, not chased).
// - Rows (explicit): each fight folder under B7_FIGHTS (the tool's --runs: seeds 1-8, recorded whole by the JS, step 1's think.json too),
//   run as B10's table runs a row (BattleWhole.Run: world 0 against step 1's think.json, exactly), one JSON line per row into
//   B7_FIGHTS/results.jsonl for the tool's table.
// Each test loads Tables of its own (a fresh process's): the town's floor is one object per run, which a fight's queries stamp.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Places
{
    public class PyongyangRunTests
    {
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static Tables Fresh() => PlacesPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string FixtureOf(string fight) => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b7-pyongyang", fight);

        private static readonly string[] Fights = { "corpus-scenario-pyongyang", "corpus-scenario-pyongyang@3" };

        [Test]
        public void TheFloorIsTheTablesOwn([ValueSource(nameof(Fights))] string fight)
        {
            Tables t = Fresh();
            World world = OrcFights.Made(t, Ai, fight, Path.Combine(FixtureOf(fight), "world0"), out SnapshotCodec codec);
            TerrainData floor = PlacesPack.FloorOf(t, "pyongyang");
            Assert.That(floor, Is.Not.Null, "the Tables hold SCENARIOS.pyongyang.arena.terrain");
            Assert.That(world.Arena.Terrain, Is.SameAs(floor), "world.arena.terrain is the Tables' floor, by reference (pyongyangTownTerrain, made once)");
            Assert.That(floor.Solids.Count, Is.EqualTo(931));
            var unfit = new List<string>();
            foreach (string row in codec.UnfitTableRows) if (row.Contains("SCENARIOS.pyongyang")) unfit.Add(row); // js-for-of
            Assert.That(unfit, Is.Empty, "no row of the floor loads unfit");

            // The save side: world 0 saved (at Carried, as World0Differences saves it) lists the floor at its path and its grid nowhere (the
            // grid written as the JS writes a Map, one row of its own); loaded again it is the Tables' floor, and saved again the same text.
            string saved = codec.SaveProbe(world, Lifetime.Carried).ToJson();
            SnapshotDoc doc = SnapshotDoc.Parse(saved);
            SnapshotRow root = doc.Rows[doc.Root];
            SnapshotRow list = doc.Rows[root.Values[root.Keys.IndexOf("tables")].Row];
            int floorRow = -1;
            for (int i = 0; i < list.Values.Count; i += 2)
            {
                if (list.Values[i + 1].Text == Floor) floorRow = list.Values[i].Row;
                Assert.That(doc.Rows[list.Values[i].Row].Kind, Is.Not.EqualTo(SnapshotRowKind.Map), "no Map is listed: " + list.Values[i + 1].Text);
            }
            Assert.That(floorRow, Is.GreaterThanOrEqualTo(0), "the saved world lists " + Floor);
            SnapshotRow saveFloor = doc.Rows[floorRow];
            SnapshotRow grid = doc.Rows[saveFloor.Values[saveFloor.Keys.IndexOf("grid")].Row];
            Assert.That(grid.Kind, Is.EqualTo(SnapshotRowKind.Map));
            Assert.That(grid.Values.Count, Is.EqualTo(2 * floor.Grid.Count), "every cell written, key and list");
            var again = new SnapshotCodec(t);
            World back = again.LoadProbe(doc);
            Assert.That(back.Arena.Terrain, Is.SameAs(floor), "loaded again: the Tables' floor");
            Assert.That(again.UnfitTableRows.FindAll(row => row.Contains("SCENARIOS.pyongyang")), Is.Empty);
            Assert.That(again.SaveProbe(back, Lifetime.Carried).ToJson(), Is.EqualTo(saved), "save, load, save: the same text");
        }

        private const string Floor = "scenarios.js:SCENARIOS.pyongyang.arena.terrain";

        [Test]
        public void World0AndItsFirstStepAreTheJs([ValueSource(nameof(Fights))] string fight)
        {
            BattleWholeRow row = BattleWhole.Run(Fresh(), Ai, FixtureOf(fight), TestContext.Progress.WriteLine, 1);
            Assert.That(row.Outcome, Is.EqualTo("whole").Or.EqualTo("verdict").Or.EqualTo("ends"), row.Outcome + ": " + row.Stop + " @ " + row.Site);
            // Since D58 (X1, the owner's deviation from the JS's lean-back) posed men are carried by their own travel, so step 1's
            // step half leaves the JS's record in this town, which has posed men from the first tick. World 0 and the think (every
            // man's decision) must still be the JS's: a difference there is a port gap, not the deviation.
            bool thinkHolds = row.Equal == 1 || (row.DiffersAt == 1 && row.DiffersHalf == "step");
            Assert.That(thinkHolds, Is.True, "world 0 and step 1's think are the JS's; only the step half may differ, by D58 (first differing: step " + row.DiffersAt + ", " + row.DiffersHalf + ")");
        }

        [Test]
        public void RunsToItsEnd()
        {
            BattleWholeRow row = BattleWhole.Run(Fresh(), Ai, FixtureOf(Fights[0]), TestContext.Progress.WriteLine, 1800);
            Assert.That(row.Outcome, Is.EqualTo("whole").Or.EqualTo("verdict").Or.EqualTo("ends"), row.Outcome + ": " + row.Stop + " @ " + row.Site);
        }

        /// <summary>
        /// Diagnosis (explicit): B7_STEP is seed 1's fight recorded at one step N with the walk (orc.mjs --fight corpus-scenario-pyongyang
        /// --steps N --walk --out DIR: DIR/corpus-scenario-pyongyang). A mid-fight record cannot load on fresh Tables (the town floor it lists
        /// carries the stamps the fight's terrain queries wrote, a fresh floor none), so the C# runs from its own world 0 to step N's think as
        /// RunsToItsEnd does, then compares its world with the JS's after the think and after each step phase (the walk's records): the first
        /// phase whose world differs, and how, printed. Step 591 (needs/b7.md 6): fighter 72's helmet knocked off, its mass shed (PARITY FIX-1 Q1).
        /// </summary>
        [Test, Explicit("diagnosis: B7_STEP holds seed 1's fight recorded at one step with the walk")]
        public void Step()
        {
            string dir = Environment.GetEnvironmentVariable("B7_STEP");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("B7_STEP is not set");
            string stepDir = Directory.GetDirectories(dir, "step*")[0];
            int n = int.Parse(Path.GetFileName(stepDir).Substring(4));
            Tables t = Fresh();
            World world = OrcFights.Made(t, Ai, Fights[0], Path.Combine(FixtureOf(Fights[0]), "world0"), out SnapshotCodec codec);
            OrderedSet<double> still = OrcFights.Still(Fights[0], world);
            double dt = Data.Parse(File.ReadAllText(Path.Combine(dir, "index.json")), "index.json")["dt"].Number();
            for (int k = 1; k < n; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, still);
                Stepping.Step(world, dt);
            }
            Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, still);
            Print("step " + n + " after the think", Real(new SnapshotDiff { Relative = 0 }.Compare(Read(Path.Combine(stepDir, "000-before-begin.json")), codec.SaveProbe(world, Lifetime.Step), 100000)));
            var walk = new Walk(codec, stepDir);
            Stepping.Step(world, dt, walk);
            Print("step " + n + " equal through " + string.Join(", ", walk.Equal) + "; first differing phase " + (walk.Phase ?? "none"), walk.Found ?? new List<SnapshotDifference>());
        }

        private static SnapshotDoc Read(string path) => SnapshotDoc.Parse(File.ReadAllText(path));

        private static void Print(string what, List<SnapshotDifference> found)
        {
            TestContext.Progress.WriteLine(what + ": " + found.Count + " differ");
            // Where: the paths with their array indices past the first dropped (world.fighters[18].x), with how many differ at each.
            var where = new OrderedMap<string, int>();
            for (int i = 0; i < found.Count; i++)
            {
                string path = found[i].Path;
                int first = path.IndexOf(']');
                string head = first < 0 ? path : path.Substring(0, first + 1) + System.Text.RegularExpressions.Regex.Replace(path.Substring(first + 1), @"\[\d+\]", "[]");
                where[head] = where.TryGetValue(head, out int count) ? count + 1 : 1;
            }
            foreach (KeyValuePair<string, int> at in where) TestContext.Progress.WriteLine("  " + at.Key + ": " + at.Value); // js-for-of
            for (int i = 0; i < found.Count; i++)
                if (!found[i].Path.Contains(".x[") && !found[i].Path.Contains(".prev[")) TestContext.Progress.WriteLine("  " + found[i].Path + ": JS " + found[i].Expected + ", C# " + found[i].Actual);
        }

        /// <summary>The world's differences (`world.`), less a standard's `taker` (undefined in the walk's record, no key in a save at Step);
        /// the engine's rows (its crowd grids, physics' h and stride) are leftovers of where a step was, not the world's state.</summary>
        private static List<SnapshotDifference> Real(List<SnapshotDifference> found) =>
            found.FindAll(d => d.Path.StartsWith("world.", StringComparison.Ordinal) && !d.Path.EndsWith(".taker", StringComparison.Ordinal));

        /// <summary>After each step phase, the C# world against the JS's walk record of it (`NNN-after-<phase>.json`), to the first that differs.</summary>
        private sealed class Walk : IPhaseProbe
        {
            private readonly SnapshotCodec _codec;
            private readonly string _dir;
            public readonly List<string> Equal = new List<string>();
            public string Phase;
            public List<SnapshotDifference> Found;

            public Walk(SnapshotCodec codec, string dir)
            {
                _codec = codec;
                _dir = dir;
            }

            public void Before(World world, StepPhase phase) { }

            public void After(World world, StepPhase phase)
            {
                if (Phase != null) return;
                string key = OrcRunner.Key(phase);
                string[] files = Directory.GetFiles(_dir, "*-after-" + key + ".json");
                if (files.Length == 0) return;
                List<SnapshotDifference> found = Real(new SnapshotDiff { Relative = 0 }.Compare(Read(files[0]), _codec.SaveProbe(world, Lifetime.Step), 100000));
                if (found.Count == 0) Equal.Add(key);
                else
                {
                    Phase = key;
                    Found = found;
                }
            }

            public void Before(World world, SubstepPhase phase, in Substep substep) { }

            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }

        [Test, Explicit("the tool's rows: B7_FIGHTS holds the recorded fights (unity/Tools~/probes-b7-pyongyang.mjs --runs)")]
        public void Rows()
        {
            string dir = Environment.GetEnvironmentVariable("B7_FIGHTS");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("B7_FIGHTS is not set");
            var names = new List<string>();
            foreach (string fight in Directory.GetDirectories(dir)) names.Add(fight); // js-for-of
            names.Sort(StringComparer.Ordinal);
            var lines = new StringBuilder();
            foreach (string fight in names) // js-for-of
            {
                BattleWholeRow row = BattleWhole.Run(Fresh(), Ai, fight, TestContext.Progress.WriteLine, 1800);
                string Text(string s) => s == null ? "null" : JsJson.Quoted(s);
                string Num(double n) => JsJson.NumberText(n);
                lines.Append("{\"fight\":").Append(Text(row.Fight)).Append(",\"men\":").Append(Num(row.Men)).Append(",\"outcome\":").Append(Text(row.Outcome))
                    .Append(",\"world0\":").Append(Text(row.World0)).Append(",\"ran\":").Append(Num(row.Ran)).Append(",\"equal\":").Append(Num(row.Equal))
                    .Append(",\"differsAt\":").Append(Num(row.DiffersAt)).Append(",\"winner\":").Append(Text(row.Winner)).Append(",\"seconds\":").Append(Num(row.Seconds))
                    .Append(",\"down\":").Append(row.Down == null ? "null" : "[" + Num(row.Down[0]) + "," + Num(row.Down[1]) + "]")
                    .Append(",\"jsWinner\":").Append(Text(row.JsWinner)).Append(",\"stop\":").Append(Text(row.Stop)).Append(",\"site\":").Append(Text(row.Site))
                    .Append(",\"ms\":").Append(Num(Math.Round(row.Ms))).Append("}\n");
            }
            File.WriteAllText(Path.Combine(dir, "results.jsonl"), lines.ToString());
        }
    }
}
