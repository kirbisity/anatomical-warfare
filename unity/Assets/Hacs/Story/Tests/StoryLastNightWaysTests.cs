// The Last Night's ways walked by the body itself, from the bed to the gap over the bank, with nobody else in the town: no wall, hole, step or drop of them stops him or hurts him. The points are
// the tool's (stories/lastnight/ways.json: Tools~/story/make_lastnight_place.py finds them on the solids), each with its floor and whether he creeps to it.
using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryLastNightWaysTests
    {
        [Test]
        public void EveryWayIsWalkedFromTheBedToTheBank([Values("quick", "slow", "silent")] string name, [Values("father", "daughter")] string who)
        {
            DataFolder content = DataFolder.Content();
            StoryLevel level = StoryLevel.Load(content, "lastnight");
            level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            place.Men.Clear(); place.Searches.Clear(); place.Opening = null;
            var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
            StoryRun run = StoryRun.Begin(level, stage, who);
            var points = new List<(double[] At, bool Low, string Plan)>();
            foreach (DataNode leg in content.Parse("stories/lastnight/ways.json")["ways"][name].Items)
                foreach (DataNode p in leg["points"].Items)
                    points.Add((StorySpace.Ground(p[0].Number(), p[1].Number()), p[3].Number() > 0, p[0].Number() + "," + p[1].Number() + " floor " + p[2].Number()));
            World world = stage.World;
            Fighter me = world.Fighters[0];
            int next = 0;
            double nearer = 0, left = double.NaN, creeping = 0;
            string stuck = null;
            Think think = stage.Thinker(run, null);
            for (int second = 0; second < 1500 && next < points.Count && stuck == null && me.State != "out"; second++)
                Hacs.Sim.Engine.Sim.Advance(world, 1, (w, dt) =>
                {
                    think(w, dt);
                    if (next >= points.Count) return;
                    double far = StoryMinds.Flat(me, points[next].At);
                    while (next < points.Count && far < (points[next].Low ? 0.35 : 0.5)) { next++; left = double.NaN; if (next < points.Count) far = StoryMinds.Flat(me, points[next].At); }
                    if (next >= points.Count) { me.Move = 0; me.GoTo = null; return; }
                    if (!(far > left - 0.1)) { left = far; nearer = w.Time; }
                    else if (w.Time - nearer > 25) stuck = "before point " + next + " (" + points[next].Plan + (points[next].Low ? ", creeping" : "") + "), at " + string.Join(",", StorySpace.Plan(me.X[P.Pelvis * 3], me.X[P.Pelvis * 3 + 2]).Select(v => v.ToString("0.0"))) + " hips " + me.X[P.Pelvis * 3 + 1].ToString("0.00") + " " + me.State + (me.Crawling == true ? " crawling" : "");
                    bool low = points[next].Low;
                    if (low && me.Crawling != true) { me.CrawlChosen = true; Hacs.Sim.Physics.IntentFns.StartCrawl(w, me, "goes down", keep: true); }
                    else if (!low && me.Crawling == true && !Hacs.Sim.Physics.Roots.LowOver(w, me)) Hacs.Sim.Physics.Timers.RetryFromKnees(w, me);
                    if (me.Crawling == true) creeping += dt;
                    me.Walking = true;
                    me.GoTo = new[] { points[next].At[0], 0, points[next].At[1] };
                    me.Move = 1;
                });
            TestContext.Out.WriteLine("way: " + name + " " + who + ": " + next + " of " + points.Count + " points in " + world.Time.ToString("0") + " s, creeping " + creeping.ToString("0") + " s, " + me.State + (stuck != null ? ", STUCK " + stuck : "") + (me.State == "up" ? "" : "; " + string.Join(" | ", world.Events.Skip(Math.Max(0, world.Events.Count - 8)).Select(e => e.Time.ToString("0.0") + " " + e.Kind + " " + string.Join("/", e.Effects ?? new List<string>())))));
            Assert.That(stuck, Is.Null);
            Assert.That(me.State, Is.Not.EqualTo("out"));
            Assert.That(next, Is.EqualTo(points.Count));
        }
    }
}
