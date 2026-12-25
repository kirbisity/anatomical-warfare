using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// Dunnottar measured from outside: each way between two areas, its length, how much of it is lit, and how much of it lies under the eyes of the watch at its posts, for a plain
    /// man and for one in the coat, at the night's first bells. A measure, written to a file; it asserts nothing and runs only when it is asked for by name.
    /// </summary>
    public class StoryCriticTests
    {
        private static StoryLevel Level => StorySeaTests.LevelOnce.Value;

        private static StoryRun Night(out StoryStage stage)
        {
            stage = new StoryStage(StoryFiles.Tables, Level, StoryPlace.Load(StoryFiles.Content, "dunnottar"), StoryCast.Player(StoryFiles.Tables, Level.Settings), 1);
            return StoryRun.Begin(Level, stage);
        }

        private static TerrainData Open(StoryPlace place)
        {
            Def def = place.ToDef();
            var states = new OrderedMap<string, string>();
            foreach (StoryDoor door in place.Doors) states[door.Gate] = "open";
            return StageFns.StageTerrain(StoryFiles.Tables.Config, def, new List<string> { def.Sections[0].Id }, states);
        }

        [Test]
        [Explicit("a measure, not a rule: writes castle-critic-watch.txt to the temp folder")]
        public void HowLongEachWayIsAndHowMuchOfItIsWatched()
        {
            var text = new StringBuilder();
            foreach (int rests in new[] { 0, 1, 3 })
            {
                StoryRun run = Night(out StoryStage stage);
                for (int i = 0; i < rests; i++) run.Do(new StoryMove { Kind = StoryMoveKind.Rest, Id = "moor" });
                TerrainData ground = Open(stage.Place);
                Fighter me = stage.World.Fighters[0];
                text.AppendLine("== rests " + rests + ", bell " + StoryClock.BellOfDay(Level, run.Facts) + ", tide " + StoryClock.Tide(Level, run.Facts));
                foreach (string carried in new[] { "plain", "coat" })
                {
                    if (carried == "coat") { run.Facts.Held.Add("coat"); run.Facts.Marks.Add("steel_up"); SimStep.WalkMode(stage.World, me, true); }
                    foreach (string part in new[] { "place.json", "place-top.json", "place-sea.json", "place-palace.json", "place-deep.json" })
                    {
                        DataNode walks = StoryFiles.Content.Parse("stories/dunnottar/" + part)["proof"]["walks"];
                        for (int i = 0; i < walks.Count; i++)
                        {
                            List<double[]> points = StorySeaTests.Points(walks[i]["points"]);
                            double from = walks[i].Has("floor") ? Terrain.FloorAt(ground, points[0][0], points[0][1], walks[i]["floor"].Number() + 0.5) : Terrain.FloorAt(ground, points[0][0], points[0][1]);
                            List<double[]> way = StorySeaTests.Walk(ground, points, from, out string why);
                            int metres = 0, seen = 0, lit = 0;
                            var who = new Dictionary<string, int>();
                            for (int k = 0; k < way.Count; k += 10)
                            {
                                metres++;
                                Fighters.PlaceOnFloor(me, way[k][0], way[k][2], way[k][1], 0);
                                if (stage.Minds.LitAt(stage.World, Level, way[k][0], way[k][2], way[k][1] + 0.5) >= 0.5) lit++;
                                bool any = false;
                                foreach (StoryMind mind in stage.Minds.Minds)
                                {
                                    if (mind.Kind == "servant" || mind.Kind == "camp" || mind.State == "dead") continue;
                                    if (!stage.Minds.Sees(stage.World, Level, stage.Place, run.Facts, mind)) continue;
                                    any = true;
                                    who[mind.Id] = who.TryGetValue(mind.Id, out int n) ? n + 1 : 1;
                                }
                                if (any) seen++;
                            }
                            text.AppendLine(string.Join("\t", carried, walks[i]["link"].Text(), metres.ToString(CultureInfo.InvariantCulture), seen.ToString(CultureInfo.InvariantCulture), lit.ToString(CultureInfo.InvariantCulture), why ?? "", string.Join(" ", who.OrderByDescending(w => w.Value).Select(w => w.Key + ":" + w.Value))));
                        }
                    }
                }
            }
            string file = Path.Combine(Path.GetTempPath(), "castle-critic-watch.txt");
            File.WriteAllText(file, text.ToString());
            TestContext.Out.WriteLine(file);
        }
    }
}
