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
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// How often a held weapon lies in its own holder's body, over whole battles and duels: its line from the main hand to the tip (the simulation's
    /// weapon), the haft between a two-handed weapon's hands, and a quarter metre of haft behind the rear hand (the simulation has none: what a drawn
    /// pole's butt would do), each against his trunk's sections (Body/BodyVolume.cs) and his thighs. A measurement, never a check. Run by name:
    /// <c>dotnet test unity/dotnet-sim -c Release --filter Name~HeldWeaponsAreMeasured</c>, with HACS_SCENES, HACS_SEEDS (4), HACS_SECONDS (120), HACS_EVERY (10), HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class WeaponInBodyBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        /// <summary>How far behind the rear hand a pole's haft is taken to run (m).</summary>
        private const double ButtBehind = 0.25;

        // per kind: samples, then >2 cm and >5 cm for: tip part in trunk, between the hands in trunk, butt in trunk, any part in a thigh
        private static void Measure(Fighter man, long[] into)
        {
            BodyVolume volume = BodyVolume.Of(man.Body);
            double[] x = man.X;
            Weapon weapon = man.Weapon;
            if (volume == null || !SpineFrame.From(x, out SpineFrame frame) || weapon.Dir == null || weapon.Tip == null) return;
            int main = weapon.Main == "l" ? P.LHand : P.RHand, off = weapon.Main == "l" ? P.RHand : P.LHand;
            double r = weapon.Spec.Radius ?? 0.015;
            double[] hand = { x[main * 3], x[main * 3 + 1], x[main * 3 + 2] }, rear = { x[off * 3], x[off * 3 + 1], x[off * 3 + 2] }, d = weapon.Dir;
            into[0]++;
            double[] from = { hand[0] + d[0] * 0.12, hand[1] + d[1] * 0.12, hand[2] + d[2] * 0.12 };
            Count(into, 1, Math.Max(InTrunk(volume, frame, r, from, weapon.Tip), 0));
            double thigh = InThighs(volume, x, r, from, weapon.Tip);
            if (weapon.TwoHanded)
            {
                Count(into, 3, InTrunk(volume, frame, r, rear, hand));
                double[] butt = { rear[0] - d[0] * ButtBehind, rear[1] - d[1] * ButtBehind, rear[2] - d[2] * ButtBehind };
                double[] near = { rear[0] - d[0] * 0.06, rear[1] - d[1] * 0.06, rear[2] - d[2] * 0.06 };
                Count(into, 5, InTrunk(volume, frame, r, butt, near));
                thigh = Math.Max(thigh, Math.Max(InThighs(volume, x, r, rear, hand), InThighs(volume, x, r, butt, near)));
            }
            Count(into, 7, thigh);
        }

        private static void Count(long[] into, int at, double depth)
        {
            if (depth > 0.02) into[at]++;
            if (depth > 0.05) into[at + 1]++;
        }

        private static double InTrunk(BodyVolume volume, in SpineFrame frame, double r, double[] a, double[] b)
        {
            if (!volume.Deepest(frame, false, r, a[0], a[1], a[2], b[0], b[1], b[2], 0, out TrunkContact c)) return 0;
            c.Normal(out double across, out double fore);
            return c.Exit(across, fore);
        }

        private static double InThighs(BodyVolume volume, double[] x, double r, double[] a, double[] b)
        {
            double deepest = 0;
            for (int leg = 0; leg < 2; leg++)
            {
                int hip = (leg == 0 ? P.LHip : P.RHip) * 3, knee = (leg == 0 ? P.LKnee : P.RKnee) * 3;
                for (int i = 0; i <= 16; i++)
                {
                    double s = i / 16.0, px = a[0] + (b[0] - a[0]) * s, py = a[1] + (b[1] - a[1]) * s, pz = a[2] + (b[2] - a[2]) * s;
                    double kx = x[knee] - x[hip], ky = x[knee + 1] - x[hip + 1], kz = x[knee + 2] - x[hip + 2], len = kx * kx + ky * ky + kz * kz;
                    double u = len < 1e-9 ? 0 : Math.Max(0.15, Math.Min(1, ((px - x[hip]) * kx + (py - x[hip + 1]) * ky + (pz - x[hip + 2]) * kz) / len));
                    double ex = px - x[hip] - kx * u, ey = py - x[hip + 1] - ky * u, ez = pz - x[hip + 2] - kz * u;
                    deepest = Math.Max(deepest, volume.Thigh + r - Math.Sqrt(ex * ex + ey * ey + ez * ez));
                }
            }
            return deepest;
        }

        private static SortedDictionary<string, long[]> Fought(string scene, int seed, double most, int every)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var kinds = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
            int steps = 0;
            double? decided = null;
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                steps++;
                if (steps % every != 0) continue;
                foreach (Fighter man in world.Fighters)
                {
                    if (man.State != FighterStates.Up || man.Weapon == null || !man.Weapon.Held || man.Body?.Gear == null || man.Body.Gear.Machine || !(man.Detail == FighterDetails.Full || man.Detail == null)) continue;
                    string kind = man.Weapon.Kind + (man.Weapon.TwoHanded ? " (two hands)" : "") + (man.Mount != null ? " / mounted" : "") + (man.Punch != null ? " / striking" : "");
                    if (!kinds.TryGetValue(kind, out long[] mine)) kinds[kind] = mine = new long[9];
                    Measure(man, mine);
                }
            }
            return kinds;
        }

        [Test, Timeout(14400000)]
        public void HeldWeaponsAreMeasured()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 4), every = Env("HACS_EVERY", 10);
            double most = Env("HACS_SECONDS", 120);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var each = new SortedDictionary<string, long[]>[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => each[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most, every));
            var all = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
            foreach (var one in each) foreach (var e in one) { if (!all.TryGetValue(e.Key, out long[] mine)) all[e.Key] = mine = new long[9]; for (int i = 0; i < 9; i++) mine[i] += e.Value[i]; }
            string Pct(long over, long of) => of == 0 ? "-" : (100.0 * over / of).ToString("0.0", CultureInfo.InvariantCulture);
            var o = new StringBuilder("## a held weapon in its own man, standing (not far proxies), " + scenes.Length + " scenes x " + seeds + " seeds\n\n");
            o.Append("| weapon | man-samples | hand to tip in trunk >2 / >5 cm % | between the hands in trunk >2 / >5 | 25 cm behind the rear hand in trunk >2 / >5 | any of it in a thigh >2 / >5 |\n|---|---|---|---|---|---|\n");
            foreach (var e in all.Where(e => e.Value[0] >= 100).OrderByDescending(e => (double)(e.Value[1] + e.Value[3] + e.Value[5] + e.Value[7]) / e.Value[0]))
            {
                long[] v = e.Value;
                bool two = e.Key.Contains("(two hands)");
                o.Append("| ").Append(e.Key).Append(" | ").Append(v[0]).Append(" | ").Append(Pct(v[1], v[0])).Append(" / ").Append(Pct(v[2], v[0])).Append(" | ")
                    .Append(two ? Pct(v[3], v[0]) + " / " + Pct(v[4], v[0]) : "-").Append(" | ").Append(two ? Pct(v[5], v[0]) + " / " + Pct(v[6], v[0]) : "-").Append(" | ")
                    .Append(Pct(v[7], v[0])).Append(" / ").Append(Pct(v[8], v[0])).Append(" |\n");
            }
            TestContext.Out.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, o.ToString());
        }
    }
}
