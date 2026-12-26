using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// How men stand, walk, run and strike, written flat for a look from outside (unity/Tools~/motion/measure.py reads it): a measurement, never a check. Every man's particles, a few times a
    /// second, with what he is doing, how far his nearest foe is, and how far each foot slid while it was planted since the last line (measured every step). Run by name:
    /// <c>dotnet test unity/dotnet-sim -c Release --filter Name~MotionIsDumped</c>, with HACS_DUMP_OUT (a folder), HACS_SCENES (names, commas; a duel is red:blue), HACS_SEEDS (1),
    /// HACS_SECONDS (40), HACS_EVERY (steps between lines, 2), HACS_MEN (the most men a scene writes, 60: the first of each side).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class MotionBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        // (his own, not public: read as a probe reads)
        private static readonly System.Reflection.FieldInfo RestField = typeof(Fighter).GetField("Rest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance),
            EaseField = typeof(Fighter).GetField("MarchesAtEase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        private sealed class Feet { public double SlipL, SlipR, DownL, DownR; public double[] WasL, WasR; public int Falls; public string State; }

        private static bool Down(Fighter man, Foot foot) => man.State == FighterStates.Up && man.Mount == null && foot.Step == null && foot.Lifted != true;

        private static void Dump(string folder, string scene, int seed, double most, int every, int menMost)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            using var file = new StreamWriter(File.Create(Path.Combine(folder, scene.Replace(':', '-') + "." + seed + ".csv")), Encoding.ASCII, 1 << 16);
            file.WriteLine("t,id,corner,name,state,detail,punch,punchT,punchLanded,defence,walking,running,runPose,rest,atEase,mount,crawl,clinch,H,mass,stamina,foe,yaw,vx,vz,floor,downL,downR,slipL,slipR,falls,move,x");
            var feet = new Dictionary<int, Feet>();
            int steps = 0;
            double? decided = null;
            double dt = 1.0 / 60;
            var fell = new SortedDictionary<string, int>();
            int eventsTo = 0;
            while (world.Time < most && (decided == null || world.Time < decided + 3))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (world.Events.Count < eventsTo) eventsTo = 0;
                for (int e = eventsTo; e < world.Events.Count; e++)
                    if (world.Events[e].Kind == "fell") { string why = world.Events[e].Effects != null && world.Events[e].Effects.Count > 0 ? world.Events[e].Effects[0] : "?"; fell.TryGetValue(why, out int had); fell[why] = had + 1; }
                eventsTo = world.Events.Count;
                bool line = steps++ % every == 0;
                int written = 0;
                var sides = new Dictionary<string, int>();
                foreach (Fighter man in world.Fighters)
                {
                    if (man.Body?.Segments == null || man.Body.Gear == null || man.Body.Gear.Machine || man.Dormant == true || !man.Body.Segments.ContainsKey("lUpperArm")) continue;
                    sides.TryGetValue(man.Corner ?? "", out int of);
                    sides[man.Corner ?? ""] = of + 1;
                    if (of >= menMost / 2) continue;
                    if (!feet.TryGetValue(man.Id, out Feet f)) feet[man.Id] = f = new Feet { State = man.State };
                    if (man.State != f.State) { if (man.State == FighterStates.Down && f.State == FighterStates.Up) f.Falls++; f.State = man.State; }
                    for (int s = 0; s < 2; s++)
                    {
                        Foot foot = s == 0 ? man.Feet?.L : man.Feet?.R;
                        int at = s == 0 ? P.LFoot : P.RFoot;
                        double[] was = s == 0 ? f.WasL : f.WasR;
                        if (foot != null && Down(man, foot))
                        {
                            if (was != null)
                            {
                                double slid = Math.Sqrt((man.X[at * 3] - was[0]) * (man.X[at * 3] - was[0]) + (man.X[at * 3 + 2] - was[1]) * (man.X[at * 3 + 2] - was[1]));
                                if (s == 0) { f.SlipL += slid; f.DownL += dt; } else { f.SlipR += slid; f.DownR += dt; }
                            }
                            else was = new double[2];
                            was[0] = man.X[at * 3]; was[1] = man.X[at * 3 + 2];
                        }
                        else was = null;
                        if (s == 0) f.WasL = was; else f.WasR = was;
                    }
                    if (!line) continue;
                    written++;
                    double foe = double.PositiveInfinity;
                    foreach (Fighter other in world.Fighters)
                    {
                        if (other.Corner == man.Corner || other.State == FighterStates.Out || other.Dormant == true) continue;
                        double dx = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2];
                        foe = Math.Min(foe, Math.Sqrt(dx * dx + dz * dz));
                    }
                    double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, man.X[P.Pelvis * 3 + 2], man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 1], world.Memo);
                    string name = (man.Body.Inputs?.Style ?? "?") + "/" + (man.Weapon?.Kind ?? "none") + "/" + (man.Body.Gear.Cover?.Armor ?? "none");
                    double mass = 0;
                    for (int i = 0; i < P.Count; i++) mass += man.InvMass[i] > 0 ? 1 / man.InvMass[i] : 0;
                    var o = new StringBuilder(640);
                    o.Append(F(world.Time)).Append(',').Append(man.Id).Append(',').Append(man.Corner).Append(',').Append(name).Append(',').Append(man.State).Append(',').Append(man.Detail)
                        .Append(',').Append(man.Punch == null ? "" : man.Punch.TypeValue).Append(',').Append(man.Punch == null ? "" : F(man.Punch.T)).Append(',').Append(man.Punch != null && man.Punch.Landed ? 1 : 0)
                        .Append(',').Append(man.Defence != null ? 1 : 0).Append(',').Append(man.Walking == true ? 1 : 0).Append(',').Append(man.Running == true ? 1 : 0)
                        .Append(',').Append(F(man.RunPose ?? 0)).Append(',').Append(F((double)RestField.GetValue(man))).Append(',').Append((bool)EaseField.GetValue(man) ? 1 : 0).Append(',').Append(man.Mount != null ? 1 : 0)
                        .Append(',').Append(man.Crawling == true ? 1 : 0).Append(',').Append(man.Clinch != null ? 1 : 0).Append(',').Append(F((double)man.Body.HeightM)).Append(',').Append(F(mass))
                        .Append(',').Append(F(man.Stamina)).Append(',').Append(double.IsInfinity(foe) ? "999" : F(foe)).Append(',').Append(F(man.Yaw))
                        .Append(',').Append(F(man.RootVelocity[0])).Append(',').Append(F(man.RootVelocity[1])).Append(',').Append(F(floor))
                        .Append(',').Append(F(f.DownL)).Append(',').Append(F(f.DownR)).Append(',').Append(F(f.SlipL)).Append(',').Append(F(f.SlipR)).Append(',').Append(f.Falls).Append(',').Append(F(man.Move));
                    f.SlipL = f.SlipR = f.DownL = f.DownR = 0;
                    for (int i = 0; i < P.Count * 3; i++) o.Append(',').Append(F(man.X[i]));
                    file.WriteLine(o.ToString());
                }
            }
            file.WriteLine("#end," + F(world.Time) + "," + (world.Verdict == null ? "none" : "decided"));
            foreach (var kv in fell) file.WriteLine("#fell," + kv.Key + "," + kv.Value);
        }

        /// <summary>Why a man who stands with no foe within 15 m is not at ease: each reason's share of such men's time (HACS_SCENES, HACS_SECONDS).</summary>
        [Test, Timeout(7200000)]
        public void WhyNotAtEase()
        {
            var clearField = typeof(Fighter).GetField("ClearFor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (string scene in (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(','))
            {
                World world = BodyDumpBench.Started(scene, 1, out ControlPlay play, out SimHost sim);
                var why = new SortedDictionary<string, int>();
                int all = 0, eased = 0;
                double most = Env("HACS_SECONDS", 20);
                bool moving = Environment.GetEnvironmentVariable("HACS_MOVING") == "1";
                int steps = 0;
                while (world.Time < most)
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    if (steps++ % 6 != 0) continue;
                    foreach (Fighter man in world.Fighters)
                    {
                        if (man.State != FighterStates.Up || man.Mount != null || man.Dormant == true || man.Body?.Gear == null || man.Body.Gear.Machine || man.Punch != null) continue;
                        double speed = Math.Sqrt(man.RootVelocity[0] * man.RootVelocity[0] + man.RootVelocity[1] * man.RootVelocity[1]);
                        if (speed > 1.2 || moving != (speed > 0.25)) continue;
                        double foe = double.PositiveInfinity; Fighter nearest = null;
                        foreach (Fighter other in world.Fighters)
                        {
                            if (other.Corner == man.Corner || other.State == FighterStates.Out || other.Dormant == true) continue;
                            double dx = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2], d = Math.Sqrt(dx * dx + dz * dz);
                            if (d < foe) { foe = d; nearest = other; }
                        }
                        if (foe < 15) continue;
                        all++;
                        double rest = (double)RestField.GetValue(man), clear = (double)clearField.GetValue(man);
                        if (rest > 0.9) { eased++; continue; }
                        var said = new List<string>();
                        if (man.Move != 0) said.Add("move");
                        if (man.Strafe != null && man.Strafe != 0) said.Add("strafe");
                        if (man.Brace != null) said.Add("brace");
                        if (man.Rally != null) said.Add("rally");
                        if (!string.IsNullOrEmpty(man.ShieldPose)) said.Add("shieldPose");
                        if (man.RunPose > 0) said.Add("runPose");
                        if (man.AimAt.HasValue) said.Add("aimAt");
                        if (man.Reloading == true) said.Add("reloading");
                        if (man.GuardHigh > 0) said.Add("guardHigh");
                        if (man.Defence != null) said.Add("defence");
                        if (man.Walking == true) said.Add("walking");
                        if (man.Running == true) said.Add("running");
                        if (nearest?.Punch != null) said.Add("foeStrikes");
                        if (man.Weapon == null || !man.Weapon.Held) said.Add("noWeapon");
                        if (man.Carry > 0.5) said.Add("carry");
                        if (clear <= 10) said.Add("clear<10");
                        if (said.Count == 0) said.Add(rest > 0 ? "settling" : "none");
                        string key = string.Join("+", said);
                        why.TryGetValue(key, out int n); why[key] = n + 1;
                    }
                }
                TestContext.Progress.WriteLine(scene + ": " + all + " man-samples standing with no foe within 15 m, at ease " + eased);
                foreach (var kv in why) if (kv.Value * 200 > all) TestContext.Progress.WriteLine("   " + kv.Key + " " + kv.Value);
            }
        }

        private static double Knee(Fighter man, int hip, int knee, int foot)
        {
            double ax = man.X[hip * 3] - man.X[knee * 3], ay = man.X[hip * 3 + 1] - man.X[knee * 3 + 1], az = man.X[hip * 3 + 2] - man.X[knee * 3 + 2];
            double bx = man.X[foot * 3] - man.X[knee * 3], by = man.X[foot * 3 + 1] - man.X[knee * 3 + 1], bz = man.X[foot * 3 + 2] - man.X[knee * 3 + 2];
            double cos = (ax * bx + ay * by + az * bz) / Math.Max(1e-9, Math.Sqrt((ax * ax + ay * ay + az * az) * (bx * bx + by * by + bz * bz)));
            return Math.Acos(Math.Max(-1, Math.Min(1, cos))) * 180 / Math.PI;
        }

        private sealed class Walked { public bool StepL, StepR; public double[] WasL, WasR; }

        /// <summary>
        /// How fights come out and how men move in them, for a before and an after (the second PC): each scene of HACS_SCENES for HACS_SEEDS seeds (10) to its verdict or HACS_SECONDS (90).
        /// Who won and when; the falls a man-minute and their reasons; the steps a minute of men going 0.4 to 1.6 m/s who do not stride (the guard's steps); how fast a planted foot slides
        /// (cm/s, every man on his feet); of the men on their feet who strike at nobody and have no foe within 15 m, how many have their knees bent under 150 degrees, and their mean knee;
        /// a step's cost a man. One thread, so the cost is a cost. A short table, to the test's output and to HACS_BENCH_OUT (a file) if it is set.
        /// </summary>
        [Test, Timeout(14400000)]
        public void MotionOutcomes()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "plate:tosei,mingGuandao:ronin,boxer:muayThai,halberdier:naginata,sekigahara,agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 10);
            double most = Env("HACS_SECONDS", 90), dt = 1.0 / 60;
            var o = new StringBuilder();
            o.AppendLine("scene                 seed  winner  at s   men  falls/man-min  guard steps/min  slip cm/s  no foe: crouched %  knee deg  us/man-step  falls by reason");
            foreach (string scene in scenes)
            {
                var wins = new SortedDictionary<string, int>();
                var allFell = new SortedDictionary<string, int>();
                double minutes = 0, costSum = 0, endSum = 0, stepsAll = 0, stepSecondsAll = 0, slipAll = 0, downAll = 0, noFoeAll = 0, crouchedAll = 0, kneeAll = 0;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
                    var fell = new SortedDictionary<string, int>();
                    var walked = new Dictionary<int, Walked>();
                    int eventsTo = 0, falls = 0, steps = 0;
                    long ticks = 0, manSteps = 0;
                    double manMinutes = 0, guardSteps = 0, guardSeconds = 0, slip = 0, down = 0, noFoe = 0, crouched = 0, knees = 0;
                    while (world.Time < most && world.Verdict == null)
                    {
                        long t = System.Diagnostics.Stopwatch.GetTimestamp();
                        SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t;
                        BattleEnd.JudgeBattle(play.Ai, world);
                        if (world.Events.Count < eventsTo) eventsTo = 0;
                        for (int e = eventsTo; e < world.Events.Count; e++)
                            if (world.Events[e].Kind == "fell") { string why = world.Events[e].Effects != null && world.Events[e].Effects.Count > 0 ? world.Events[e].Effects[0] : "?"; fell.TryGetValue(why, out int had); fell[why] = had + 1; falls++; }
                        eventsTo = world.Events.Count;
                        bool look = steps++ % 30 == 0;
                        int alive = 0;
                        foreach (Fighter man in world.Fighters)
                        {
                            if (man.State == FighterStates.Out || man.Dormant == true) continue;
                            alive++;
                            if (man.Body?.Gear == null || man.Body.Gear.Machine || man.Feet == null || man.Feet.L == null || man.Feet.R == null || man.Mount != null) continue;
                            bool up = man.State == FighterStates.Up && man.Crawling != true;
                            double speed = Math.Sqrt(man.RootVelocity[0] * man.RootVelocity[0] + man.RootVelocity[1] * man.RootVelocity[1]);
                            bool guardWalk = up && speed > 0.4 && speed < 1.6 && !(man.RunPose > 0.3);
                            if (guardWalk) guardSeconds += dt;
                            if (!walked.TryGetValue(man.Id, out Walked w)) walked[man.Id] = w = new Walked();
                            for (int s = 0; s < 2; s++)
                            {
                                Foot foot = s == 0 ? man.Feet.L : man.Feet.R;
                                int at = s == 0 ? P.LFoot : P.RFoot;
                                bool stepping = foot.Step != null, was = s == 0 ? w.StepL : w.StepR;
                                if (guardWalk && was && !stepping) guardSteps++;
                                if (s == 0) w.StepL = stepping; else w.StepR = stepping;
                                double[] place = s == 0 ? w.WasL : w.WasR;
                                if (Down(man, foot))
                                {
                                    if (place != null)
                                    {
                                        slip += Math.Sqrt((man.X[at * 3] - place[0]) * (man.X[at * 3] - place[0]) + (man.X[at * 3 + 2] - place[1]) * (man.X[at * 3 + 2] - place[1]));
                                        down += dt;
                                    }
                                    else place = new double[2];
                                    place[0] = man.X[at * 3]; place[1] = man.X[at * 3 + 2];
                                }
                                else place = null;
                                if (s == 0) w.WasL = place; else w.WasR = place;
                            }
                            if (!look || !up || man.Punch != null || speed > 1.6) continue;
                            double foe = double.PositiveInfinity;
                            foreach (Fighter other in world.Fighters)
                            {
                                if (other.Corner == man.Corner || other.State == FighterStates.Out || other.Dormant == true) continue;
                                double dx = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2];
                                foe = Math.Min(foe, dx * dx + dz * dz);
                            }
                            if (foe < 15 * 15) continue;
                            double knee = (Knee(man, P.LHip, P.LKnee, P.LFoot) + Knee(man, P.RHip, P.RKnee, P.RFoot)) / 2;
                            noFoe++; knees += knee;
                            if (knee < 150) crouched++;
                        }
                        manSteps += alive;
                        manMinutes += alive / 3600.0;
                    }
                    string winner = world.Verdict?.Winner ?? "none";
                    wins.TryGetValue(winner, out int won1); wins[winner] = won1 + 1;
                    foreach (var kv in fell) { allFell.TryGetValue(kv.Key, out int had); allFell[kv.Key] = had + kv.Value; }
                    double cost = ticks * 1e6 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1, manSteps);
                    minutes += manMinutes; costSum += cost; endSum += world.Time;
                    stepsAll += guardSteps; stepSecondsAll += guardSeconds; slipAll += slip; downAll += down; noFoeAll += noFoe; crouchedAll += crouched; kneeAll += knees;
                    var reasons = new StringBuilder();
                    foreach (var kv in fell) reasons.Append(kv.Key).Append(' ').Append(kv.Value).Append("; ");
                    o.AppendLine(scene.PadRight(22) + seed.ToString().PadLeft(4) + "  " + winner.PadRight(7) + F(Math.Round(world.Time, 1)).PadLeft(5) + world.Fighters.Count.ToString().PadLeft(6)
                        + F(Math.Round(falls / Math.Max(1e-9, manMinutes), 2)).PadLeft(15) + (guardSeconds > 1 ? F(Math.Round(guardSteps / guardSeconds * 60)) : "-").PadLeft(17) + F(Math.Round(100 * slip / Math.Max(1e-9, down), 1)).PadLeft(11)
                        + (noFoe > 0 ? F(Math.Round(100 * crouched / noFoe)) : "-").PadLeft(20) + (noFoe > 0 ? F(Math.Round(knees / noFoe)) : "-").PadLeft(10) + F(Math.Round(cost, 1)).PadLeft(13) + "  " + reasons);
                }
                var won = new StringBuilder();
                foreach (var kv in wins) won.Append(kv.Key).Append(' ').Append(kv.Value).Append("  ");
                int total = 0;
                var why2 = new StringBuilder();
                foreach (var kv in allFell) { total += kv.Value; why2.Append(kv.Key).Append(' ').Append(kv.Value).Append("; "); }
                o.AppendLine("= " + scene + ": " + won + "| ends at " + F(Math.Round(endSum / seeds, 1)) + " s | falls " + F(Math.Round(total / Math.Max(1e-9, minutes), 3)) + " a man-minute | guard steps "
                    + (stepSecondsAll > 1 ? F(Math.Round(stepsAll / stepSecondsAll * 60)) : "-") + " a minute | slip " + F(Math.Round(100 * slipAll / Math.Max(1e-9, downAll), 1)) + " cm/s | no foe within 15 m: "
                    + (noFoeAll > 0 ? F(Math.Round(100 * crouchedAll / noFoeAll)) + " % crouched, knee " + F(Math.Round(kneeAll / noFoeAll)) + " deg" : "nobody") + " | " + F(Math.Round(costSum / seeds, 1)) + " us a man-step | " + why2);
            }
            TestContext.Progress.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, o.ToString());
        }

        [Test, Timeout(7200000)]
        public void MotionIsDumped()
        {
            string folder = Environment.GetEnvironmentVariable("HACS_DUMP_OUT") ?? Path.GetTempPath();
            Directory.CreateDirectory(folder);
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "plate:tosei").Split(',');
            int seeds = Env("HACS_SEEDS", 1), every = Env("HACS_EVERY", 2), men = Env("HACS_MEN", 60);
            double most = Env("HACS_SECONDS", 40);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(string scene, int seed)>();
            foreach (string scene in scenes) for (int seed = 1; seed <= seeds; seed++) jobs.Add((scene, seed));
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 2) }, job => Dump(folder, job.scene, job.seed, most, every, men));
        }
    }
}
