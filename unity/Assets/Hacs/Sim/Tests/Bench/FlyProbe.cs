using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>A probe, run by name: who stands with his feet high over the floor in a battle, and how he got there. HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_OVER (m, 0.5).</summary>
    [Explicit("a probe: run by name")]
    public class FlyProbe
    {
        [Test]
        public void WhoIsOffTheGround()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "cerignola").Split(',');
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int s) ? s : 3;
            int first = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEED"), out int f0) ? f0 : 1;
            double most = double.TryParse(Environment.GetEnvironmentVariable("HACS_SECONDS"), NumberStyles.Float, CultureInfo.InvariantCulture, out double m) ? m : 30;
            double over = double.TryParse(Environment.GetEnvironmentVariable("HACS_OVER"), NumberStyles.Float, CultureInfo.InvariantCulture, out double o) ? o : 0.5;
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            foreach (string scene in scenes)
                for (int seed = first; seed < first + seeds; seed++)
                {
                    World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
                    int count = world.Fighters.Count;
                    var was = new double[count];
                    var lines = new int[count];
                    var watched = new bool[count];
                    var snapped = new bool[count];
                    var after = new int[count];
                    // (the last 40 steps of every man, kept so the rise itself is printed once he is seen up)
                    var ring = new string[count][];
                    for (int i = 0; i < count; i++) { ring[i] = new string[40]; was[i] = world.Fighters[i].X[P.Pelvis * 3 + 1]; }
                    int step = 0;
                    long risingUp = 0, hanging = 0; long legsUp = 0; double deepest = 0; string deepestAt = ""; double highRising = 0, highUp = 0, fastest = 0; string highRisingAt = "", highUpAt = "", fastestAt = "";
                    while (world.Time < most)
                    {
                        SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        step += 1;
                        count = Math.Min(count, world.Fighters.Count);
                        for (int i = 0; i < count; i++)
                        {
                            Fighter man = world.Fighters[i];
                            double[] x = man.X;
                            Arena arena = man.Arena ?? world.Arena;
                            double Floor(int p) => GroundContact.FloorUnder(world.Tables.Config, arena, x[p * 3 + 2], x[p * 3], x[p * 3 + 1], world.Memo);
                            double lf = x[P.LFoot * 3 + 1] - Floor(P.LFoot), rf = x[P.RFoot * 3 + 1] - Floor(P.RFoot);
                            double py = x[P.Pelvis * 3 + 1], pf = Floor(P.Pelvis);
                            double vy = (py - was[i]) / Math.Max(1e-6, world.LastDt);
                            was[i] = py;
                            string line = F(world.Time) + " #" + i + " " + man.Corner + " " + man.State + " x " + F(x[P.Pelvis * 3]) + " z " + F(x[P.Pelvis * 3 + 2]) + " pelvis " + F(py) + " floor " + F(pf) + " (+" + F(py - pf) + ") vy " + F(vy)
                                + " feet +" + F(lf) + " +" + F(rf) + " root " + (man.Root == null ? "-" : F(man.Root[0]) + "," + F(man.Root.Length > 1 ? man.Root[1] : 0) + (man.Root.Length > 2 ? "," + F(man.Root[2]) : ""))
                                + " want " + F(man.Desired[P.Pelvis][1]) + (man.Crawling == true ? " crawling" : "") + (man.Defence != null ? " " + man.Defence.Name : "") + (man.Mount != null ? " mounted" : "") + (man.Air == true ? " air" : "") + " lift " + F(man.Lift ?? 0) + (man.Rise != null ? " rise:" + man.Rise.Stage : "") + (man.DiveRoll != null ? " roll" : "") + (man.Jump != null ? " jump" : "") + (man.Punch != null ? " striking" : "") + (man.Weapon != null && man.Weapon.Held ? " armed" : "");
                            ring[i][step % 40] = line;
                            if (man.Mount == null && man.State == FighterStates.Up && step > 2)
                            {
                                if (x[P.LFoot * 3 + 1] > py && x[P.RFoot * 3 + 1] > py) legsUp += 1;
                                for (int p = 0; p < P.Count; p++)
                                {
                                    double under = Floor(p) - (x[p * 3 + 1] - man.Radius[p]);
                                    if (under > deepest) { deepest = under; deepestAt = "part " + p + " of " + line; }
                                }
                            }
                            if (after[i] > 0) { after[i] -= 1; TestContext.Out.WriteLine(line); }
                            if (man.Mount == null && step > 2 && vy > 5 && !snapped[i] && !watched[i])
                            {
                                snapped[i] = true;
                                after[i] = 8;
                                TestContext.Out.WriteLine("~~ " + scene + " seed " + seed + ": man " + i + "'s hips go up " + F(vy) + " m/s in one step; his last 10 steps and the next 8:");
                                for (int k = 31; k <= 40; k++) { string old = ring[i][(step + k) % 40]; if (old != null) TestContext.Out.WriteLine(old); }
                            }
                            bool up = man.Mount == null && Math.Min(lf, rf) > over;
                            if (up && man.State == FighterStates.Rising) risingUp += 1;
                            if (up && Math.Abs(vy) < 1) hanging += 1;
                            if (man.Mount == null && step > 2)
                            {
                                double low = Math.Min(lf, rf);
                                if (man.State == FighterStates.Rising && low > highRising) { highRising = low; highRisingAt = line; }
                                if (man.State == FighterStates.Up && low > highUp) { highUp = low; highUpAt = line; }
                                if (vy > fastest) { fastest = vy; fastestAt = line; }
                            }
                            if (up && !watched[i])
                            {
                                watched[i] = true;
                                TestContext.Out.WriteLine("== " + scene + " seed " + seed + ": man " + i + " has both feet over " + F(over) + " m; his last 40 steps:");
                                for (int k = 1; k <= 40; k++) { string old = ring[i][(step + k) % 40]; if (old != null) TestContext.Out.WriteLine(old); }
                            }
                            else if (watched[i] && lines[i] < 120 && step % 6 == 0) { lines[i] += 1; TestContext.Out.WriteLine(line); }
                        }
                    }
                    int seen = 0;
                    foreach (bool w in watched) if (w) seen += 1;
                    TestContext.Out.WriteLine("-- " + scene + " seed " + seed + ": " + seen + " of " + count + " men were up over " + F(over) + " m within " + F(most) + " s; man-steps with both feet that high: getting up " + risingUp + ", slower than 1 m/s up or down " + hanging);
                    TestContext.Out.WriteLine("   highest feet of a man getting up: " + highRisingAt);
                    TestContext.Out.WriteLine("   highest feet of a man on his feet: " + highUpAt);
                    TestContext.Out.WriteLine("   fastest upward: " + fastestAt);
                    TestContext.Out.WriteLine("   man-steps on his feet with both feet higher than his hips: " + legsUp + "; deepest part under its floor " + F(deepest) + " m: " + deepestAt);
                    int inDitch = 0;
                    int across = 0, reds = 0;
                    for (int i = 0; i < count; i++) { Fighter red = world.Fighters[i]; if (red.Corner != "red" || red.Mount != null) continue; reds += 1; if (red.X[P.Pelvis * 3] > 4.3) across += 1; else if (red.X[P.Pelvis * 3] > 1.7) inDitch += 1; }
                    TestContext.Out.WriteLine("   red men on foot past x 4.3 (Cerignola: over the ditch and up its far side) at the end: " + across + " of " + reds + ", in the ditch (x 1.7 to 4.3) " + inDitch);
                }
        }

        /// <summary>A played man alone in Cerignola's ditch, the stick held one way for 20 s: does he get out? The heaviest and the lightest red man on foot; straight at the far side, at 45 degrees to it, back to his own side; walking and running.</summary>
        [Test]
        public void PlayedInTheDitch()
        {
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            foreach (string kit in new[] { "knight", "heaviest", "lightest" })
                foreach (string way in new[] { "straight", "angle", "back" })
                    foreach (bool running in new[] { false, true })
                    {
                        World world = BodyDumpBench.Started("cerignola", 1, out ControlPlay play, out SimHost sim);
                        int who = -1;
                        for (int i = 0; i < world.Fighters.Count; i++)
                        {
                            Fighter f = world.Fighters[i];
                            if (f.Corner != "red" || (f.Mount != null) != (kit == "knight")) continue;
                            double kg = f.Body.GearKg ?? 0;
                            if (who < 0 || (kit != "lightest" ? kg > (world.Fighters[who].Body.GearKg ?? 0) : kg < (world.Fighters[who].Body.GearKg ?? 0))) who = i;
                        }
                        Fighter he = world.Fighters[who];
                        for (int i = 0; i < world.Fighters.Count; i++) if (i != who) world.Fighters[i].Dormant = true;
                        // (The knight: the rider in the heaviest harness, off his horse as one whose horse fell at the ditch.)
                        if (kit == "knight") Mounted.Unhorse(world, he, "his horse fell at the ditch", false);
                        Fighters.PlaceFighter(he, 3.0, 0);
                        sim.Command.Player = who;
                        sim.Command.Autopilot = false;
                        sim.Command.Stick = new SimStick { Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Throttle = 1 };
                        // (Two seconds to come down into the ditch and stand.)
                        while (world.Time < (kit == "knight" ? 12 : 2) && (world.Time < 2 || he.State != FighterStates.Up)) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        double from = world.Time, startX = he.X[P.Pelvis * 3];
                        double[] ahead = way == "straight" ? new double[] { 1, 0 } : way == "angle" ? new double[] { Math.Sqrt(0.5), Math.Sqrt(0.5) } : new double[] { -1, 0 };
                        sim.Command.Stick = new SimStick { Ahead = ahead, Right = new double[] { -ahead[1], ahead[0] }, Throttle = 1, Running = running };
                        sim.Command.Stick.Keys.Add("w");
                        double outAt = double.NaN, far = startX, high = -9;
                        int falls = 0; string was = he.State;
                        var rows = new List<string>();
                        int step = 0;
                        while (world.Time < from + 20)
                        {
                            SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                            double x = he.X[P.Pelvis * 3], y = he.X[P.Pelvis * 3 + 1];
                            far = way == "back" ? Math.Min(far, x) : Math.Max(far, x);
                            high = Math.Max(high, y);
                            if (he.State != was) { if (he.State == FighterStates.Down) falls += 1; was = he.State; }
                            bool isOut = way == "back" ? x < 1.5 : x > 4.4;
                            if (isOut && he.State == FighterStates.Up && double.IsNaN(outAt)) outAt = world.Time - from;
                            if (step++ % 60 == 0) rows.Add("     t " + F(world.Time - from) + " x " + F(x) + " z " + F(he.X[P.Pelvis * 3 + 2]) + " hips " + F(y) + " lift " + F(he.Lift ?? 0) + " " + he.State + (he.Crawling == true ? " crawling" : "") + (he.Rise != null ? " rise:" + he.Rise.Stage : "") + (he.DiveRoll != null ? " roll" : "") + (he.Jump != null ? " jump" : ""));
                        }
                        TestContext.Out.WriteLine("## " + kit + " (red man " + who + ", gear " + F(he.Body.GearKg ?? 0) + " kg) " + way + (running ? " running" : " walking") + ": "
                            + (double.IsNaN(outAt) ? "NOT OUT in 20 s" : "out after " + F(outAt) + " s") + "; started x " + F(startX) + ", farthest x " + F(far) + ", highest hips " + F(high) + ", falls " + falls + ", stood at " + F(from) + " s, ends " + he.State + " at x " + F(he.X[P.Pelvis * 3]) + (he.Player == true ? "" : " (NOT PLAYED)"));
                        foreach (string row in rows) TestContext.Out.WriteLine(row);
                    }
        }

        /// <summary>Horses whose middle is over Cerignola's ditch (x 1.9 to 4.0): where each hoof is and what floor is under it, and how the horse came there. HACS_SEED, HACS_SEEDS, HACS_SECONDS.</summary>
        [Test]
        public void HorsesOverTheDitch()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int s) ? s : 1;
            int first = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEED"), out int f0) ? f0 : 6;
            double most = double.TryParse(Environment.GetEnvironmentVariable("HACS_SECONDS"), NumberStyles.Float, CultureInfo.InvariantCulture, out double m) ? m : 32;
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            for (int seed = first; seed < first + seeds; seed++)
            {
                World world = BodyDumpBench.Started("cerignola", seed, out ControlPlay play, out SimHost sim);
                var was = new Dictionary<double, string>();
                var inside = new Dictionary<double, int>();
                long horseSteps = 0, onAir = 0, fallenOver = 0;
                bool quiet = Environment.GetEnvironmentVariable("HACS_QUIET") == "1";
                var side = new Dictionary<double, int>();
                var crossed = new HashSet<double>();
                var stopped = new HashSet<string>();
                double nearest = double.PositiveInfinity;
                while (world.Time < most)
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    foreach (SimEvent e in world.Events) if (e.Kind == "horseStopped") stopped.Add(F(e.Time) + ":" + e.Horse);
                    foreach (Horse horse in world.Horses)
                    {
                        string line = F(world.Time) + " horse " + horse.Id + " " + horse.Corner + " " + horse.State + " at " + F(horse.At[0]) + "," + F(horse.At[1]) + " yaw " + F(horse.Yaw) + " speed " + F(horse.Speed)
                            + " lift " + F(horse.Lift ?? 0) + " sunk " + F(horse.Sunk ?? 0) + " rider " + (horse.Rider == null ? "-" : horse.Rider.ToString()) + " shove " + (horse.Shove == null ? "-" : F(horse.Shove[0]) + "," + F(horse.Shove[horse.Shove.Length - 1]));
                        bool over = horse.At[0] > 1.9 && horse.At[0] < 4.0;
                        int now = horse.At[0] < 1.6 ? -1 : horse.At[0] > 4.3 ? 1 : 0;
                        if (now != 0)
                        {
                            if (side.TryGetValue(horse.Id, out int old0) && old0 != now) crossed.Add(horse.Id);
                            side[horse.Id] = now;
                        }
                        if (horse.State != "down" && horse.Air == null && horse.Legs != null)
                        {
                            bool air = false;
                            foreach (KeyValuePair<string, HorseLeg> leg in horse.Legs)
                            {
                                double[] hoof = leg.Value.Hoof;
                                if (hoof != null && hoof[1] - GroundContact.FloorUnder(world.Tables.Config, world.Arena, hoof[2], hoof[0], hoof[1], world.Memo) > 0.45) air = true;
                            }
                            if (air) onAir += 1;
                            if (air && !quiet && onAir % 10 == 1)
                            {
                                TestContext.Out.WriteLine("   on air: " + F(world.Time) + " horse " + horse.Id + " " + horse.State + " at " + F(horse.At[0]) + "," + F(horse.At[1]) + " yaw " + F(horse.Yaw) + " speed " + F(horse.Speed) + " fall " + F(horse.Fall));
                                foreach (KeyValuePair<string, HorseLeg> leg in horse.Legs)
                                {
                                    double[] hoof = leg.Value.Hoof, root = leg.Value.Root;
                                    if (hoof == null) continue;
                                    double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, hoof[2], hoof[0], hoof[1], world.Memo);
                                    TestContext.Out.WriteLine("      hoof " + leg.Key + " x " + F(hoof[0]) + " y " + F(hoof[1]) + " z " + F(hoof[2]) + " floor " + F(floor) + "; its root x " + F(root[0]) + " z " + F(root[2]));
                                }
                            }
                        }
                        if (over && horse.State != "up") fallenOver += 1;
                        if (horse.State == "up")
                            foreach (Horse other in world.Horses)
                                if (other.Id > horse.Id && other.State == "up") nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(other.At[0] - horse.At[0], 2) + Math.Pow(other.At[1] - horse.At[1], 2)));
                        if (over && quiet) horseSteps += 1;
                        else if (over)
                        {
                            horseSteps += 1;
                            inside.TryGetValue(horse.Id, out int n);
                            inside[horse.Id] = n + 1;
                            if (n == 0) { TestContext.Out.WriteLine("== seed " + seed + ": comes over the ditch; the step before and now:"); if (was.TryGetValue(horse.Id, out string old)) TestContext.Out.WriteLine("   " + old); }
                            if (n % 30 == 0)
                            {
                                TestContext.Out.WriteLine("   " + line);
                                if (horse.Legs != null)
                                    foreach (KeyValuePair<string, HorseLeg> leg in horse.Legs)
                                    {
                                        string key = leg.Key;
                                        double[] hoof = leg.Value.Hoof;
                                        if (hoof == null) continue;
                                        double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, hoof[2], hoof[0], hoof[1], world.Memo);
                                        TestContext.Out.WriteLine("      hoof " + key + " x " + F(hoof[0]) + " y " + F(hoof[1]) + " z " + F(hoof[2]) + " floor under it " + F(floor) + " (+" + F(hoof[1] - floor) + ")");
                                    }
                            }
                        }
                        else inside[horse.Id] = 0;
                        was[horse.Id] = line;
                    }
                }
                int up = 0, near = 0, far = 0;
                foreach (Horse horse in world.Horses) { if (horse.State == "up") up += 1; if (horse.At[0] < 1.6) near += 1; else if (horse.At[0] > 4.3) far += 1; }
                TestContext.Out.WriteLine("-- seed " + seed + ": horse-steps with the middle over the ditch: " + horseSteps + " (of them fallen or falling " + fallenOver + "), with a hoof more than 0.45 m over its floor: " + onAir
                    + "; of " + world.Horses.Count + " horses in " + F(most) + " s: went from one side of the ditch to the other " + crossed.Count + ", stopped at the works " + stopped.Count + " times, on their feet at the end " + up
                    + ", west of the ditch " + near + ", east of it " + far + "; nearest two standing horses' middles " + F(nearest) + " m");
            }
        }
    }
}
