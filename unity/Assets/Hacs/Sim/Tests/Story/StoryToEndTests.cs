// B3-S2's "to the end" survey (D47): each story battle made by its C# Setup (StoryNorthLife.Life: a soldier of the front rank) and run by the runner's
// own battle half (StoryBattleRunner.RunBattle: runner.js storyRunBattle: setup, themed, world, watch, the headless step, BattleOver, ReadOutcome) at seeds 1-4,
// until the battle is over (its own end, runner.js storyBattleOver, or its `seconds`), or a stop. What stops one is the row's: a NotPortedException's text
// and its C# site, or an exception's. Outcomes are not compared with the JS here (the outcome judge, O2, does that). With HACS_STORY_TOEND (a file) unset the
// test does nothing: it is the survey's, not a gate's; the rows are written to the file (JSON lines).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class StoryToEndTests
    {
        private static string J(string text) => "\"" + (text ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ") + "\"";

        [Test]
        public void TheStoryBattlesRunToTheirEndFromTheirCSharpSetups()
        {
            string file = Environment.GetEnvironmentVariable("HACS_STORY_TOEND");
            if (string.IsNullOrEmpty(file)) Assert.Ignore("HACS_STORY_TOEND is not set: the to-the-end survey is the lane's (unity/Docs~/lead/needs/b3-s2.md)");
            string only = Environment.GetEnvironmentVariable("HACS_STORY_ONLY");
            double? seconds = Environment.GetEnvironmentVariable("HACS_STORY_SECONDS") is string s && s.Length > 0 ? double.Parse(s, CultureInfo.InvariantCulture) : (double?)null;
            var runner = new StoryBattleRunner(StoryBattleFixture.Kit.Value, StoryBattleFixture.Ranks.Value, new ArmyThemes(StoryBattleFixture.T, ArmyThemesTables.Load()));
            var rows = new List<string>();
            foreach (string id in StorySetupProofTests.Ids)
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), id) < 0) continue;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var clock = Stopwatch.StartNew();
                    StoryBattle battle = StoryBattleFixture.Battle(id);
                    string outcome = "ran to its end", stopType = null, stop = null, site = null;
                    double time = 0;
                    int men = 0;
                    string winner = null;
                    try
                    {
                        JsValue life = StoryBattleFixture.Life(battle, "soldier", "front");
                        StoryBattleRun run = runner.RunBattle(StoryBattleFixture.T, battle, life, seed, seconds: seconds);
                        men = run.World.Fighters.Count;
                        time = run.World.Time;
                        winner = Hacs.Sim.Engine.Sim.BoutWinner(run.World);
                    }
                    catch (Exception e)
                    {
                        outcome = e is NotPortedException ? "stop" : "throws";
                        stopType = e.GetType().Name;
                        stop = e.Message;
                        site = OrcRunner.SiteOf(e);
                    }
                    var row = new StringBuilder();
                    row.Append("{\"battle\":").Append(J(id)).Append(",\"seed\":").Append(seed).Append(",\"outcome\":").Append(J(outcome)).Append(",\"men\":").Append(men)
                        .Append(",\"seconds\":").Append(time.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"winner\":").Append(winner == null ? "null" : J(winner));
                    if (stopType != null) row.Append(",\"stopType\":").Append(J(stopType)).Append(",\"stop\":").Append(J(stop)).Append(",\"site\":").Append(J(site));
                    row.Append(",\"ms\":").Append(((int)clock.Elapsed.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)).Append('}');
                    rows.Add(row.ToString());
                    TestContext.Progress.WriteLine("story to end " + id + "@" + seed + ": " + outcome + " " + time.ToString("0.#", CultureInfo.InvariantCulture) + " s" + (stop == null ? "" : ": " + stop + " @ " + site));
                    File.WriteAllText(file, string.Join("\n", rows) + "\n");
                }
            }
        }
    }
}
