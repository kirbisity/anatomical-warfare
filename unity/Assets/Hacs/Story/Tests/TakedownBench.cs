using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>A man of the watch taken from behind by the player's own blows, in both stories, each of the first men at his post: how long till he is out, whether he cries out, who else is roused.</summary>
    [Explicit("a measurement: run by name")]
    public class TakedownBench
    {
        private static ControlPlay Play => ControlPlay.Load(name => File.ReadAllText(Path.Combine(StoryFiles.SimRoot, "Data", name)), StoryFiles.Ai).Fresh();

        private static double Apart(Fighter a, Fighter b) => Math.Sqrt(Math.Pow(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], 2) + Math.Pow(a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2], 2));

        /// <summary>(The man of The Last Night goes with his hands bare and is no taker of men: one way of his tells it.)</summary>
        [Test]
        public void HowAManIsTakenFromBehind([Values("dunnottar", "lastnight")] string story, [Values(0, 1, 2, 3)] int way, [Values("head", "body")] string zone, [Values("quick", "heavy")] string strength)
        {
            string who = story == "lastnight" ? "father" : null;
            if (who != null && (way > 0 || zone != "head" || strength != "quick")) return;
            string named = null;
            int quiet = 0;
            var times = new List<double>();
            int taken = 0, cried = 0, roused = 0, died = 0, all = 0;
            int men = int.TryParse(Environment.GetEnvironmentVariable("HACS_TAKEN"), out int asked) ? asked : 24;
            for (int i = 0; i < men; i++)
            {
                StoryLevel level = StoryLevel.Load(StoryFiles.Content, story);
                if (who != null) level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
                StoryPlace place = StoryPlace.Load(StoryFiles.Content, story);
                if (i >= place.Men.Count) break;
                var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), 1);
                StoryRun run = who != null ? StoryRun.Begin(level, stage, who) : StoryRun.Begin(level, stage);
                World world = stage.World;
                Fighter me = world.Fighters[0], him = world.Fighters[i + 1];
                StoryMind mind = stage.Minds.Minds[i];
                if (mind.State != "post" && mind.State != "patrol") continue;
                double x = him.X[P.Pelvis * 3] - Math.Cos(him.Yaw) * 1.2, z = him.X[P.Pelvis * 3 + 2] + Math.Sin(him.Yaw) * 1.2;
                double floor = Terrain.FloorAt(world.Arena.Terrain, x, z, (him.Lift ?? 0) + 0.5);
                if (!(Math.Abs(floor - (him.Lift ?? 0)) < 0.3)) continue;
                Fighters.PlaceOnFloor(me, x, z, floor, him.Yaw);
                me.Player = true;
                var orders = new ControlOrders();
                ControlPlay k = Play;
                Hacs.Sim.Engine.Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
                var layout = ControlFns.AttackLayout(k.C, world.Tables, me.Style);
                if (way >= layout.Count) return;
                string move = named = layout[way].Move;
                double next = world.Time + 0.2, began = world.Time, end = began + 30, out_ = double.NaN;
                Hacs.Sim.Engine.Sim.Advance(world, 30, (w, dt) =>
                {
                    think(w, dt);
                    if (w.Time > end || !double.IsNaN(out_)) return;
                    if (him.State == "out") { out_ = w.Time - began; end = w.Time; return; }
                    if (me.State == "up" && me.Punch == null && me.Finisher == null && me.LowStrike.IsNullish && w.Time >= next)
                    {
                        next = w.Time + 0.25;
                        orders.Requests.Clear();
                        orders.Requests.Add(new ControlRequest { Move = move, Zone = zone, Strength = strength, At = w.Time });
                    }
                    ControlFns.DirectFighter(k, w, me, orders, dt);
                });
                all++;
                bool cry = stage.Minds.Sounds.Last.Any(s => s.Kind == "shout") || stage.Minds.Log.Any(l => l.Contains(" " + mind.Id + " ") && l.Contains(">alert"));
                int others = stage.Minds.Log.Where(l => !l.Contains(" " + mind.Id + " ") && (l.Contains(">alert") || l.Contains(">search") || l.Contains(">look"))).Select(l => l.Split(' ')[1]).Distinct().Count();
                if (!double.IsNaN(out_)) { taken++; times.Add(out_); }
                if (cry) cried++;
                if (!double.IsNaN(out_) && !cry && others == 0) quiet++;
                if (others > 0) roused++;
                if (me.State == "out") died++;
                if (Environment.GetEnvironmentVariable("HACS_TAKEN_EACH") != null) TestContext.Out.WriteLine("TAKEN " + story + " " + mind.Id + ": out after " + out_.ToString("0.0") + " s, he " + me.State + ", cried " + cry + ", others " + others + ", armed " + (me.Weapon?.Kind ?? "-"));
            }
            times.Sort();
            TestContext.Out.WriteLine("TAKEN-ALL " + story + " " + named + " " + zone + " " + strength + ": " + quiet + " quietly, " + taken + " of " + all + " out within 30 s, middle " + (times.Count > 0 ? times[times.Count / 2].ToString("0.0") : "-") + " s, mean " + (times.Count > 0 ? times.Average().ToString("0.0") : "-") + " s; cried or alert " + cried + ", others roused " + roused + ", the player dead " + died);
        }
    }
}
