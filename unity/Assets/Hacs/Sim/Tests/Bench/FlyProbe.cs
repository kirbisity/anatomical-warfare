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
    }
}
