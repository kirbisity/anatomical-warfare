// Slice B7: Battle Mode's Pyongyang (scenarios.js:2510) from C#'s own world 0, with the place's floor on the Tables (Content/Places/PlacesPack).
// Fixtures: Tests/Probes~/b7-pyongyang/<fight>/, written by unity/Tools~/probes-b7-pyongyang.mjs from ORC's recorder (the fight's createWorld
// call, world0/, and its dense index, index.json: every step's two worldHashes to the JS's end).
// - TheFloorIsTheTablesOwn: the record lists the floor at scenarios.js:SCENARIOS.pyongyang.arena.terrain, its 931 solids, the three fields'
//   heights and its normal; the codec binds each to the Tables' own (PyongyangTown.TownTerrain), each matched against its row by value
//   (SnapshotCodec.BindListed, its `grid` a Map matched entry by entry), and none loads unfit.
// - World0AndItsFirstStepAreTheJs: world 0 made again by C# (World0Args), then the driver's think and step: both of step 1's worldHashes
//   are the JS's (the world by value, through sim.js:347 worldHash).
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
        }

        [Test]
        public void World0AndItsFirstStepAreTheJs([ValueSource(nameof(Fights))] string fight)
        {
            BattleWholeRow row = BattleWhole.Run(Fresh(), Ai, FixtureOf(fight), TestContext.Progress.WriteLine, 1);
            Assert.That(row.Outcome, Is.AnyOf("whole", "verdict", "ends"), row.Outcome + ": " + row.Stop + " @ " + row.Site);
            Assert.That(row.Equal, Is.EqualTo(1), "step 1's two worldHashes, after the think and after the step, are the JS's (first differing: step " + row.DiffersAt + ", " + row.DiffersHalf + ")");
        }

        [Test]
        public void RunsToItsEnd()
        {
            BattleWholeRow row = BattleWhole.Run(Fresh(), Ai, FixtureOf(Fights[0]), TestContext.Progress.WriteLine, 1800);
            Assert.That(row.Outcome, Is.AnyOf("whole", "verdict", "ends"), row.Outcome + ": " + row.Stop + " @ " + row.Site);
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
