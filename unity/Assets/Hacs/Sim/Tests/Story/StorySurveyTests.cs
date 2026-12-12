// B3-R / B3-S2: the survey of the story's battles. unity/Tools~/probes-b3-story.mjs records each battle's createWorld call (ORC's recorder, the
// census corpus' `story:<id>` fight at a seed) and the story's own set-up after it (story.json: runner.js storyBattleWorld's perceiver and
// commandMen), then runs this test with HACS_STORY_SURVEY set to the folder of rows (`<fight>/world0/args-0.json`, `<fight>/story.json`).
// Each battle is made by Sim.CreateWorld of the recorded call in C#, given its set-up, then thought and stepped at 1/60 s as probe/corpus.mjs
// stepOn does (on past a winner) for `steps` steps; what stops it, a NotPortedException's text and its C# site, is the row, written to
// <folder>/survey.json. With HACS_STORY_SURVEY unset the test does nothing (it is the probe's, not a gate's).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StorySurveyTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static string J(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ") + "\"";

        [Test]
        public void TheStoryBattlesRunFromTheirRecordedCalls()
        {
            string folder = Environment.GetEnvironmentVariable("HACS_STORY_SURVEY");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("HACS_STORY_SURVEY is not set: the story survey is the probe's (unity/Tools~/probes-b3-story.mjs)");
            int steps = int.Parse(Environment.GetEnvironmentVariable("HACS_STORY_STEPS") ?? "1800", CultureInfo.InvariantCulture);
            var rows = new List<string>();
            var names = new List<string>(Directory.GetDirectories(folder));
            names.Sort(StringComparer.Ordinal);
            foreach (string dir in names)
            {
                string fight = Path.GetFileName(dir);
                var clock = Stopwatch.StartNew();
                int men = 0, ran = 0;
                string made = "made", stopType = null, stop = null, site = null, half = "think", winner = null;
                int[] down = null;
                World world = null;
                try
                {
                    world = OrcFights.Made(T, Ai, fight, Path.Combine(dir, "world0"), out SnapshotCodec _);
                    men = world.Fighters.Count;
                    using System.Text.Json.JsonDocument story = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "story.json")));
                    System.Text.Json.JsonElement root = story.RootElement;
                    // runner.js storyBattleWorld: world.largeBattle, world.perceiver = setup.player, storyCommandMen.
                    world.LargeBattle = TableDuelFns.LargeBattleOf(world);
                    world.Perceiver = root.GetProperty("perceiver").GetDouble();
                    if (root.TryGetProperty("commandMen", out System.Text.Json.JsonElement men0) && men0.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        var commandMen = new OrderedMap<string, List<JsValue>>(true);
                        foreach (System.Text.Json.JsonProperty member in men0.EnumerateObject())
                        {
                            var ids = new List<JsValue>();
                            foreach (System.Text.Json.JsonElement id in member.Value.EnumerateArray()) ids.Add(JsValue.Of(id.GetDouble()));
                            commandMen[member.Name] = ids;
                        }
                        world.CommandMen = commandMen;
                    }
                }
                catch (Exception e)
                {
                    made = "not made";
                    stopType = e.GetType().Name;
                    stop = e.Message;
                    site = OrcRunner.SiteOf(e);
                }
                if (made == "made")
                {
                    var still = new OrderedSet<double>();
                    try
                    {
                        for (int k = 0; k < steps; k++)
                        {
                            half = "think";
                            Hacs.Sim.AI.Think.ThinkAll(Ai, world, 1.0 / 60, still);
                            half = "step";
                            Stepping.Step(world, 1.0 / 60);
                            ran = k + 1;
                        }
                    }
                    catch (Exception e)
                    {
                        stopType = e.GetType().Name;
                        stop = e.Message;
                        site = OrcRunner.SiteOf(e);
                    }
                    winner = Engine.Sim.BoutWinner(world);
                    down = BattleWhole.DownOf(world);
                }
                string outcome = made != "made" ? "not made" : stopType == null ? "ran" : stopType == nameof(NotPortedException) ? "stop" : "throws";
                var row = new StringBuilder();
                row.Append("{\"fight\":").Append(J(fight)).Append(",\"outcome\":").Append(J(outcome)).Append(",\"men\":").Append(men).Append(",\"asked\":").Append(steps)
                    .Append(",\"ran\":").Append(ran).Append(",\"half\":").Append(J(half));
                if (stopType != null) row.Append(",\"stopType\":").Append(J(stopType)).Append(",\"stop\":").Append(J(stop ?? "")).Append(",\"site\":").Append(J(site ?? ""));
                if (made == "made") row.Append(",\"winner\":").Append(winner == null ? "null" : J(winner)).Append(",\"down\":[").Append(down[0]).Append(',').Append(down[1]).Append("],\"seconds\":").Append(world.Time.ToString("0.###", CultureInfo.InvariantCulture));
                row.Append(",\"ms\":").Append(((int)clock.Elapsed.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)).Append('}');
                rows.Add(row.ToString());
                TestContext.Progress.WriteLine("story survey " + fight + ": " + outcome + (stop == null ? "" : ": " + stop + " @ " + site));
            }
            File.WriteAllText(Path.Combine(folder, "survey.json"), "[\n " + string.Join(",\n ", rows) + "\n]\n");
        }
    }
}
