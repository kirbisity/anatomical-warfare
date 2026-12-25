// A measurement, not a test: after each blade's blow, how deep the blade then lies in the part it wounded against the depth the wound was
// told at, how long the stroke takes to be over after it lands, and how the fights go.
// dotnet test unity/dotnet-sim -c Release --filter Name~BladesAgainstTheirWounds, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    [Explicit("a measurement: run by name")]
    public class WoundBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private sealed class Open
        {
            public Fighter By, On; public Weapon Weapon; public Punch Stroke; public string Part, Who; public double Depth, At, Deepest, Worst; public bool Thrust, Was, Over, Closed;
            public int Steps, Deeper;
        }

        private sealed class Tally
        {
            public double Seconds, Thrown, Landed, Blocked;
            public int Red, Blue, Blows, Thrusts, Through, Stopped, Lodged;
            public long StepsIn, StepsDeeper, StepsDeeper3;
            public double Excess;
            public readonly List<double> Recovery = new List<double>(), In = new List<double>();
            public readonly List<Open> Worst = new List<Open>();
        }

        private static double DepthNow(World world, Open o)
        {
            Weapon weapon = o.Weapon;
            if (weapon.Tip == null || weapon.Dir == null || !weapon.Held) return double.NaN;
            int hand = weapon.Main == "l" ? P.LHand : P.RHand;
            double from = weapon.Spec.StrikeFrom ?? 0;
            foreach (CapsuleCacheList capsule in Capsules.BladeCapsules(world.Tables, o.On))
            {
                if ((capsule.Contact ?? capsule.Key) != o.Part) continue;
                double[][] ends = Capsules.CapsuleEnds(o.On, capsule);
                double[] pair =
                {
                    o.By.X[hand * 3] + weapon.Dir[0] * from, o.By.X[hand * 3 + 1] + weapon.Dir[1] * from, o.By.X[hand * 3 + 2] + weapon.Dir[2] * from,
                    weapon.Tip[0], weapon.Tip[1], weapon.Tip[2], ends[0][0], ends[0][1], ends[0][2], ends[1][0], ends[1][1], ends[1][2],
                };
                return capsule.Radius + (weapon.Spec.Radius ?? 0) - Contacts.SegmentsGap(pair);
            }
            return double.NaN;
        }

        private static Tally Fought(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var tally = new Tally();
            var open = new List<Open>();
            int read = 0;
            double? decided = null;
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind == "lodged") tally.Lodged++;
                    if (e.Kind != "landed" || e.Haft == true || !e.Attacker.HasValue || !e.Defender.HasValue) continue;
                    Fighter by = world.Fighters.FirstOrDefault(f => f.Id == e.Attacker.Value), on = world.Fighters.FirstOrDefault(f => f.Id == e.Defender.Value);
                    if (by == null || on == null) continue;
                    Weapon weapon = e.Off == true ? by.OffWeapon : by.Weapon;
                    if (weapon == null || weapon.WoundIn != on.Id) continue;
                    tally.Blows++;
                    if (double.IsPositiveInfinity(weapon.WoundDepth)) { tally.Through++; continue; }
                    if (weapon.WoundThrust) tally.Thrusts++;
                    if (weapon.WoundDepth <= 0) tally.Stopped++;
                    open.RemoveAll(o => o.Weapon == weapon);
                    open.Add(new Open
                    {
                        By = by, On = on, Weapon = weapon, Stroke = Arms.StrokeOf(by, weapon), Part = weapon.WoundPart, Depth = weapon.WoundDepth, Thrust = weapon.WoundThrust, At = world.Time,
                        Who = scene + " seed " + seed + " t " + world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + by.Id + ">" + on.Id + " " + e.Mode + " on " + weapon.WoundPart,
                    });
                }
                for (int i = open.Count - 1; i >= 0; i--)
                {
                    Open o = open[i];
                    if (!o.Over && (o.Stroke == null || !ReferenceEquals(Arms.StrokeOf(o.By, o.Weapon), o.Stroke)))
                    {
                        o.Over = true;
                        if (o.Stroke != null && o.By.State == FighterStates.Up) tally.Recovery.Add(world.Time - o.At);
                    }
                    if (!o.Closed)
                    {
                        double now = DepthNow(world, o);
                        bool inside = now > 0.005;
                        if (inside)
                        {
                            o.Was = true; o.Steps++;
                            tally.StepsIn++;
                            o.Deepest = Math.Max(o.Deepest, now);
                            double excess = now - o.Depth;
                            if (excess > 0.01) { tally.StepsDeeper++; o.Deeper++; tally.Excess += excess * 100; o.Worst = Math.Max(o.Worst, excess); }
                            if (excess > 0.03) tally.StepsDeeper3++;
                        }
                        // (closed once the blade is out of the part again, lost, never came in within a quarter second, or after two seconds)
                        if (double.IsNaN(now) || (o.Was && !inside) || world.Time - o.At > 2 || (!o.Was && world.Time - o.At > 0.25))
                        {
                            o.Closed = true;
                            if (o.Was) tally.In.Add(o.Steps / 60.0);
                            if (o.Deeper > 0) tally.Worst.Add(o);
                        }
                    }
                    if (o.Closed && (o.Over || world.Time - o.At > 3)) open.RemoveAt(i);
                }
            }
            tally.Seconds = world.Time;
            foreach (Fighter man in world.Fighters) { tally.Thrown += man.Stats.Thrown; tally.Landed += man.Stats.Landed; tally.Blocked += man.Stats.Blocked; }
            bool redUp = world.Fighters[0].State != FighterStates.Out, blueUp = world.Fighters[1].State != FighterStates.Out;
            if (redUp && !blueUp) tally.Red++; else if (blueUp && !redUp) tally.Blue++;
            return tally;
        }

        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        private static double Pick(List<double> sorted, double share) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];

        [Test, Timeout(14400000)]
        public void BladesAgainstTheirWounds()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "mingGuandao:ronin").Split(',');
            int seeds = Env("HACS_SEEDS", 20), only = Env("HACS_SEED_ONLY", 0);
            double most = Env("HACS_SECONDS", 90);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = only > 0 ? only : 1; seed <= (only > 0 ? only : seeds); seed++) jobs.Add((at, seed));
            var tallies = new Tally[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => tallies[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most));
            var o = new StringBuilder();
            o.Append("## blades against the wounds they made, ").Append(seeds).Append(" seeds to ").Append(most).Append(" s\n\n");
            o.Append("| scene | red / blue wins | seconds | thrown a minute | landed of thrown % | blade blows | through (severed) | stopped on him (depth 0) | points | lodged | steps in the wounded part | deeper than told by 1 cm | by 3 cm | excess summed, cm steps | in him s: median / 90th | stroke over after landing s: median / 90th |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            var worst = new List<Open>();
            for (int at = 0; at < scenes.Length; at++)
            {
                var sum = new Tally();
                foreach (int j in Enumerable.Range(0, jobs.Count).Where(j => jobs[j].scene == at))
                {
                    Tally t = tallies[j];
                    sum.Seconds += t.Seconds; sum.Thrown += t.Thrown; sum.Landed += t.Landed; sum.Blocked += t.Blocked; sum.Red += t.Red; sum.Blue += t.Blue; sum.Blows += t.Blows; sum.Thrusts += t.Thrusts;
                    sum.Through += t.Through; sum.Stopped += t.Stopped; sum.Lodged += t.Lodged; sum.StepsIn += t.StepsIn; sum.StepsDeeper += t.StepsDeeper; sum.StepsDeeper3 += t.StepsDeeper3; sum.Excess += t.Excess;
                    sum.Recovery.AddRange(t.Recovery); sum.In.AddRange(t.In); sum.Worst.AddRange(t.Worst);
                }
                sum.Recovery.Sort(); sum.In.Sort();
                o.Append("| ").Append(scenes[at]).Append(" | ").Append(sum.Red).Append(" / ").Append(sum.Blue).Append(" | ").Append(F(sum.Seconds, "0")).Append(" | ").Append(F(sum.Thrown / Math.Max(1, sum.Seconds) * 60, "0.0"))
                    .Append(" | ").Append(F(100 * sum.Landed / Math.Max(1, sum.Thrown), "0.0")).Append(" | ").Append(sum.Blows).Append(" | ").Append(sum.Through).Append(" | ").Append(sum.Stopped).Append(" | ").Append(sum.Thrusts)
                    .Append(" | ").Append(sum.Lodged).Append(" | ").Append(sum.StepsIn).Append(" | ").Append(sum.StepsDeeper).Append(" | ").Append(sum.StepsDeeper3).Append(" | ").Append(F(sum.Excess, "0"))
                    .Append(" | ").Append(F(Pick(sum.In, 0.5))).Append(" / ").Append(F(Pick(sum.In, 0.9))).Append(" | ").Append(F(Pick(sum.Recovery, 0.5))).Append(" / ").Append(F(Pick(sum.Recovery, 0.9))).Append(" |\n");
                worst.AddRange(sum.Worst.OrderByDescending(w => w.Worst).Take(only > 0 ? 40 : 4));
            }
            o.Append("\n### the deepest past their wounds\n");
            foreach (Open w in worst) o.Append(w.Who).Append(": told ").Append(F(w.Depth * 100, "0.0")).Append(" cm").Append(w.Thrust ? " (a point)" : "").Append(", lay ").Append(F(w.Deepest * 100, "0.0")).Append(" cm deep, ").Append(w.Deeper).Append(" steps deeper\n");
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, text);
        }
    }
}
