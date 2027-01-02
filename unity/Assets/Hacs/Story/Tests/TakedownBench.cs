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
                bool cry = mind.Cries > 0;
                int others = stage.Minds.Log.Where(l => !l.Contains(" " + mind.Id + " ") && Roused(l)).Select(l => l.Split(' ')[1]).Distinct().Count();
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

        private static bool Roused(string line) => line.Contains(">alert") || line.Contains(">search") || line.Contains(">look");

        /// <summary>A man of the watch taken by the neck with the grapple button, as the screen offers it: from behind and from before him, by what he wears at his throat, over some nights (HACS_TAKEN_SEEDS, 3).</summary>
        [Test]
        public void HowAManIsHeldByTheNeck([Values("dunnottar", "lastnight")] string story, [Values("behind", "front", "mail", "gorget")] string from)
        {
            int men = int.TryParse(Environment.GetEnvironmentVariable("HACS_TAKEN"), out int asked) ? asked : 24;
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_TAKEN_SEEDS"), out int nights) ? nights : 3;
            bool each = Environment.GetEnvironmentVariable("HACS_TAKEN_EACH") != null;
            var tally = new SortedDictionary<string, int[]>();
            int never = 0;
            for (int seed = 1; seed <= seeds; seed++)
                for (int i = 0; i < men; i++)
                {
                    StoryLevel level = StoryLevel.Load(StoryFiles.Content, story);
                    string who = story == "lastnight" ? "father" : null;
                    if (who != null) level.Settings.Player = level.Settings.Players.Find(p => p.Id == who).Preset;
                    StoryPlace place = StoryPlace.Load(StoryFiles.Content, story);
                    if (i >= place.Men.Count) break;
                    // (The same men with mail at the neck; with a plate collar: a tilting harness, closed there, its helm locked, so that he tells nobody anyway.)
                    if (from == "mail") { place.Men[i].Outfit = "knight"; place.Men[i].Design = 0; }
                    if (from == "gorget") { place.Men[i].Outfit = "tournament"; place.Men[i].Design = 5; }
                    var stage = new StoryStage(StoryFiles.Tables, level, place, StoryCast.Player(StoryFiles.Tables, level.Settings), (uint)seed);
                    StoryRun run = who != null ? StoryRun.Begin(level, stage, who) : StoryRun.Begin(level, stage);
                    World world = stage.World;
                    Fighter me = world.Fighters[0], him = world.Fighters[i + 1];
                    StoryMind mind = stage.Minds.Minds[i];
                    if (mind.Kind != "guard" || (mind.State != "post" && mind.State != "patrol")) continue;
                    me.Player = true;
                    var orders = new ControlOrders();
                    ControlPlay k = Play;
                    Hacs.Sim.Engine.Think think = stage.Thinker(run, (w, dt) => Hacs.Sim.AI.Think.ThinkAll(StoryFiles.Ai, w, dt, new OrderedSet<double> { 0 }));
                    bool walks = false;
                    double began = double.NaN, taken = double.NaN, faint = double.NaN, out_ = double.NaN, freed = double.NaN, pull = 0, struggle = 0;
                    string hard = NeckHold.Hard(world.Tables, him) is double h && h > 0.9 ? "gorget" : h > 0 ? "mail" : "bare";
                    Hacs.Sim.Engine.Sim.Advance(world, 90, (w, dt) =>
                    {
                        if (!double.IsNaN(out_) || me.State == "out" || w.Time > began + 45) return;
                        think(w, dt);
                        if (double.IsNaN(began))
                        {
                            // (He goes his round awhile; then the player is a step behind him, on the same floor with nothing between, and nobody of the watch has him in sight there. From before: he himself has.)
                            if (w.Time < seed * 3) return;
                            walks = Math.Sqrt(him.RootVelocity[0] * him.RootVelocity[0] + him.RootVelocity[1] * him.RootVelocity[1]) > 0.15;
                            // (A man on his round is let go by and taken as he passes: who runs up behind him is heard.)
                            double way = from == "front" ? 1.2 : walks ? -0.7 : -1.2, hx = him.X[P.Pelvis * 3], hz = him.X[P.Pelvis * 3 + 2], x = hx + Math.Cos(him.Yaw) * way, z = hz - Math.Sin(him.Yaw) * way;
                            double lift = him.Lift ?? 0, floor = Terrain.FloorAt(w.Arena.Terrain, x, z, lift + 0.5);
                            if (!(Math.Abs(floor - lift) < 0.3) || Terrain.RayBlocked(w.Arena.Terrain, new[] { hx, hz }, new[] { x, z }, lift + 0.5, floor + 0.5)) return;
                            if (from != "front" && stage.Minds.WouldSee(w, level, run.Facts, x, z, floor) != null) return;
                            Fighters.PlaceOnFloor(me, x, z, floor, from == "front" ? him.Yaw + Math.PI : him.Yaw);
                            began = w.Time;
                            return;
                        }
                        if (him.State == "out") { out_ = w.Time - began; return; }
                        bool holds = NeckHold.Holder(him) == me;
                        if (holds && double.IsNaN(taken)) { taken = w.Time - began; pull = NeckHold.Pull(w, me, him); }
                        if (NeckHold.Felt(him)) struggle = Math.Max(struggle, NeckHold.Struggle(w, him));
                        if (!holds && !double.IsNaN(taken) && double.IsNaN(freed)) freed = w.Time - began;
                        if (him.Choked && double.IsNaN(faint)) faint = w.Time - began;
                        // (once each night: a man who has torn himself loose is the fight's)
                        if (!holds && double.IsNaN(taken) && ControlFns.ContextAction(k, w, me) == "clinch" && !(me.OrderClinchUntil > w.Time)) (orders.Actions ?? (orders.Actions = new List<string>())).Add("clinch");
                        ControlFns.DirectFighter(k, w, me, orders, dt);
                    });
                    if (double.IsNaN(began)) { never++; continue; }
                    bool Since(string l) => double.Parse(l.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture) >= began - 0.01;
                    int others = stage.Minds.Log.Where(l => Since(l) && !l.Contains(" " + mind.Id + " ") && Roused(l)).Select(l => l.Split(' ')[1]).Distinct().Count();
                    bool quiet = !double.IsNaN(out_) && mind.Cries == 0;
                    string kind = hard + (walks ? ", on his round" : ", at his post");
                    if (!tally.TryGetValue(kind, out int[] n)) tally[kind] = n = new int[8];
                    n[0]++;
                    if (!double.IsNaN(taken)) n[1]++;
                    if (!double.IsNaN(faint)) n[2]++;
                    if (!double.IsNaN(out_)) n[3]++;
                    if (quiet) n[4]++;
                    if (quiet && others == 0) n[5]++;
                    if (mind.Cries > 0) n[6]++;
                    if (me.State == "out") n[7]++;
                    if (each) TestContext.Out.WriteLine("HELD " + (double.IsNaN(taken) ? "(offered " + (NeckHold.Offered(world, me) != null) + ", he " + him.State + (him.Dormant == true ? " dormant" : "") + " " + him.Corner + " " + Apart(me, him).ToString("0.0") + " m, I hold " + (me.Weapon?.Held == true ? me.Weapon.Kind : "nothing") + ") " : "") + story + " " + from + " " + seed + " " + mind.Id + " (" + kind + "): held at " + taken.ToString("0.0") + ", faint " + faint.ToString("0.0") + ", loose " + freed.ToString("0.0") + ", out " + out_.ToString("0.0") + ", cries " + mind.Cries + ", others "
                        + others + ", pull " + pull.ToString("0") + " against " + struggle.ToString("0") + " N, me " + me.State + " breath " + me.Stamina.ToString("0.00") + " | " + string.Join("; ", stage.Minds.Log.Where(Since).Take(5)));
                }
            foreach (KeyValuePair<string, int[]> t in tally)
                TestContext.Out.WriteLine("HELD-ALL " + story + " from " + from + ", neck " + t.Key + ": of " + t.Value[0] + " men " + t.Value[1] + " held, " + t.Value[2] + " fainted, " + t.Value[3] + " out, " + t.Value[4] + " of them without a cry, " + t.Value[5] + " and nobody else roused; cried " + t.Value[6] + "; the player dead " + t.Value[7] + " (and " + never + " never to be come at unseen)");
        }
    }
}
