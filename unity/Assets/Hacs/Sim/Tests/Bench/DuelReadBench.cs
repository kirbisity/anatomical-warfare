// A measurement, not a test: how a duel is fought and ended. For each side: the distance between the men when he throws and when he lands,
// what he lands with and on what, what his blows meet, the blow that ended it, and how the time is shared by distance.
// dotnet test unity/dotnet-sim -c Release --filter Name~DuelsAreRead, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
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
    public class DuelReadBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static readonly double[] Bands = { 0.8, 1.2, 1.6, 2.0, 2.5, 3.5 };

        private sealed class Side
        {
            public int Wins;
            public readonly List<double> ThrownAt = new List<double>(), LandedAt = new List<double>();
            public readonly SortedDictionary<string, int> Throws = new SortedDictionary<string, int>(), Lands = new SortedDictionary<string, int>(), Met = new SortedDictionary<string, int>(),
                Ending = new SortedDictionary<string, int>(), Effects = new SortedDictionary<string, int>();
            public readonly long[] ThrownIn = new long[Bands.Length + 1], LandedIn = new long[Bands.Length + 1], HitOf = new long[Bands.Length + 1], MetOf = new long[Bands.Length + 1], OpeningOf = new long[Bands.Length + 1];
            public string Weapon = "";
        }

        private sealed class Tally
        {
            public readonly Side[] Sides = { new Side(), new Side() };
            public readonly long[] StepsIn = new long[Bands.Length + 1];
            public double Seconds;
            public int Undecided;
        }

        private static void Count(SortedDictionary<string, int> into, string key, int by = 1) { into.TryGetValue(key, out int had); into[key] = had + by; }
        private static int Band(double apart) { int k = 0; while (k < Bands.Length && apart >= Bands[k]) k++; return k; }

        private static Tally Fought(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var tally = new Tally();
            Fighter[] men = { world.Fighters[0], world.Fighters[1] };
            for (int i = 0; i < 2; i++)
            {
                Weapon w = men[i].Weapon;
                tally.Sides[i].Weapon = w == null ? "no weapon" : w.Kind + " " + (w.Spec.Length ?? 0).ToString("0.00", CultureInfo.InvariantCulture) + " m, striking from " + (w.Spec.StrikeFrom ?? 0).ToString("0.00", CultureInfo.InvariantCulture)
                    + (men[i].OffWeapon != null ? " + " + men[i].OffWeapon.Kind + " " + (men[i].OffWeapon.Spec.Length ?? 0).ToString("0.00", CultureInfo.InvariantCulture) + " m" : "");
            }
            var thrown = new double[2];
            var band = new[] { -1, -1 };
            var hit = new bool[2];
            var met = new bool[2];
            double was = double.NaN;
            var last = new SimEvent[2];
            int read = 0;
            double? decided = null;
            while (world.Time < most && (decided == null || world.Time < decided + 1))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                double apart = Math.Sqrt(Math.Pow(men[0].X[P.Pelvis * 3] - men[1].X[P.Pelvis * 3], 2) + Math.Pow(men[0].X[P.Pelvis * 3 + 2] - men[1].X[P.Pelvis * 3 + 2], 2));
                if (decided == null && men[0].State == FighterStates.Up && men[1].State == FighterStates.Up) tally.StepsIn[Band(apart)]++;
                for (int i = 0; i < 2; i++)
                {
                    if (men[i].Stats.Thrown > thrown[i])
                    {
                        thrown[i] = men[i].Stats.Thrown;
                        if (band[i] >= 0) { if (hit[i]) tally.Sides[i].HitOf[band[i]]++; else if (met[i]) tally.Sides[i].MetOf[band[i]]++; }
                        band[i] = Band(apart); hit[i] = false; met[i] = false;
                        if (apart > was + 0.5 / 60) tally.Sides[i].OpeningOf[band[i]]++;
                        tally.Sides[i].ThrownAt.Add(apart);
                        tally.Sides[i].ThrownIn[Band(apart)]++;
                        Punch stroke = men[i].Punch;
                        if (stroke != null) Count(tally.Sides[i].Throws, (stroke.Spec.Mode ?? "strike") + (men[1 - i].State != FighterStates.Up ? " at a man off his feet" : ""));
                    }
                }
                was = apart;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    int by = e.Attacker.HasValue ? Array.FindIndex(men, m => m.Id == e.Attacker.Value) : -1;
                    if (by < 0) continue;
                    Side side = tally.Sides[by];
                    if (e.Kind == "landed")
                    {
                        string what = (e.Haft == true ? "haft" : e.Mode ?? "strike") + " on " + Where(e);
                        Count(side.Lands, what);
                        side.LandedAt.Add(apart);
                        side.LandedIn[Band(apart)]++;
                        if (e.Effects != null) foreach (string effect in e.Effects) Count(side.Effects, effect);
                        last[by] = e;
                        hit[by] = true;
                    }
                    else if (e.Kind == "blocked" || e.Kind == "parry" || e.Kind == "deflect" || e.Kind == "bladeBlock" || e.Kind == "clash" || e.Kind == "beatenThrough" || e.Kind == "glance" || e.Kind == "lodged" || e.Kind == "disarmed")
                    { met[by] = true; Count(side.Met, e.Kind == "blocked" ? "blocked on " + Where(e) + (e.Haft == true ? " (haft)" : "") : e.Kind); }
                }
            }
            for (int i = 0; i < 2; i++) if (band[i] >= 0) { if (hit[i]) tally.Sides[i].HitOf[band[i]]++; else if (met[i]) tally.Sides[i].MetOf[band[i]]++; }
            tally.Seconds = world.Time;
            bool redUp = men[0].State != FighterStates.Out, blueUp = men[1].State != FighterStates.Out;
            int won = redUp && !blueUp ? 0 : blueUp && !redUp ? 1 : -1;
            if (won < 0) tally.Undecided++;
            else
            {
                tally.Sides[won].Wins++;
                SimEvent e = last[won];
                string how = e == null ? "no blow of his told"
                    : (e.Haft == true ? "haft" : e.Mode ?? "strike") + " on " + Where(e)
                      + (e.Effects != null && e.Effects.Count > 0 ? " (" + string.Join("; ", e.Effects.Take(3)) + ")" : "")
                      + (decided.HasValue && decided.Value - e.Time > 1.5 ? ", he went down later" : "");
                Count(tally.Sides[won].Ending, how);
            }
            return tally;
        }

        // (past 0.8 of a forearm is his hand: the cover's own share may differ a little)
        private static string Where(SimEvent e) => e.Neck == true ? "neck" : e.Target.Text != null && e.Target.Text.EndsWith("Forearm") && e.StruckAt > 0.8 ? e.Target.Text.Substring(0, 1) + "Hand" : e.Target.Text ?? "?";

        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        private static string Quartiles(List<double> values)
        {
            if (values.Count == 0) return "none";
            values.Sort();
            return F(values[values.Count / 4]) + " / " + F(values[values.Count / 2]) + " / " + F(values[Math.Min(values.Count - 1, values.Count * 3 / 4)]);
        }
        private static string Top(SortedDictionary<string, int> counts, int most = 10) => counts.Count == 0 ? "nothing" : string.Join(", ", counts.OrderByDescending(k => k.Value).Take(most).Select(k => k.Key + " " + k.Value));
        private static string Shares(long[] counts)
        {
            double all = Math.Max(1, counts.Sum());
            var parts = new List<string>();
            for (int k = 0; k <= Bands.Length; k++)
                parts.Add((k == 0 ? "under " + F(Bands[0], "0.0") : k == Bands.Length ? "past " + F(Bands[k - 1], "0.0") : F(Bands[k - 1], "0.0") + " to " + F(Bands[k], "0.0")) + " m: " + F(100 * counts[k] / all, "0") + "%");
            return string.Join(", ", parts);
        }

        [Test, Timeout(14400000)]
        public void DuelsAreRead()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "mingGuandao:ronin").Split(',');
            int seeds = Env("HACS_SEEDS", 100);
            double most = Env("HACS_SECONDS", 90);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var tallies = new Tally[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => tallies[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most));
            var o = new StringBuilder();
            for (int at = 0; at < scenes.Length; at++)
            {
                var sum = new Tally();
                foreach (int j in Enumerable.Range(0, jobs.Count).Where(j => jobs[j].scene == at))
                {
                    Tally t = tallies[j];
                    sum.Seconds += t.Seconds; sum.Undecided += t.Undecided;
                    for (int k = 0; k <= Bands.Length; k++) sum.StepsIn[k] += t.StepsIn[k];
                    for (int i = 0; i < 2; i++)
                    {
                        Side from = t.Sides[i], to = sum.Sides[i];
                        to.Wins += from.Wins; to.Weapon = from.Weapon; to.ThrownAt.AddRange(from.ThrownAt); to.LandedAt.AddRange(from.LandedAt);
                        foreach (var k in from.Throws) Count(to.Throws, k.Key, k.Value);
                        foreach (var k in from.Lands) Count(to.Lands, k.Key, k.Value);
                        foreach (var k in from.Met) Count(to.Met, k.Key, k.Value);
                        foreach (var k in from.Ending) Count(to.Ending, k.Key, k.Value);
                        foreach (var k in from.Effects) Count(to.Effects, k.Key, k.Value);
                        for (int k = 0; k <= Bands.Length; k++) { to.ThrownIn[k] += from.ThrownIn[k]; to.LandedIn[k] += from.LandedIn[k]; to.HitOf[k] += from.HitOf[k]; to.MetOf[k] += from.MetOf[k]; to.OpeningOf[k] += from.OpeningOf[k]; }
                    }
                }
                string[] names = scenes[at].Split(':');
                o.Append("## ").Append(scenes[at]).Append(", ").Append(seeds).Append(" seeds to ").Append(most).Append(" s: ").Append(sum.Sides[0].Wins).Append(" / ").Append(sum.Sides[1].Wins).Append(", undecided ").Append(sum.Undecided)
                    .Append(", ").Append(F(sum.Seconds / seeds, "0.0")).Append(" s a fight\n");
                o.Append("both on their feet, the hips apart: ").Append(Shares(sum.StepsIn)).Append("\n\n");
                for (int i = 0; i < 2; i++)
                {
                    Side s = sum.Sides[i];
                    o.Append("### ").Append(names[Math.Min(i, names.Length - 1)]).Append(i == 0 ? " (red)" : " (blue)").Append(": ").Append(s.Weapon).Append('\n');
                    o.Append("- throws ").Append(s.ThrownAt.Count).Append(" (").Append(Top(s.Throws)).Append("), hips apart then, quartiles m: ").Append(Quartiles(s.ThrownAt)).Append("; by distance: ").Append(Shares(s.ThrownIn)).Append('\n');
                    o.Append("- lands ").Append(s.LandedAt.Count).Append(", hips apart then, quartiles m: ").Append(Quartiles(s.LandedAt)).Append("; by distance: ").Append(Shares(s.LandedIn)).Append('\n');
                    o.Append("- of the blows thrown at each distance, landed / met a guard or arm / met nothing (and thrown as the gap was opening):");
                    for (int k = 0; k <= Bands.Length; k++) if (s.ThrownIn[k] > 0) o.Append(k == 0 ? " under " + F(Bands[0], "0.0") : k == Bands.Length ? "; past " + F(Bands[k - 1], "0.0") : "; " + F(Bands[k - 1], "0.0") + " to " + F(Bands[k], "0.0")).Append(" m: ")
                        .Append(s.HitOf[k]).Append(" / ").Append(s.MetOf[k]).Append(" / ").Append(s.ThrownIn[k] - s.HitOf[k] - s.MetOf[k]).Append(" (").Append(s.OpeningOf[k]).Append(")");
                    o.Append('\n');
                    o.Append("- lands with and on: ").Append(Top(s.Lands, 14)).Append('\n');
                    o.Append("- what those blows did: ").Append(Top(s.Effects, 14)).Append('\n');
                    o.Append("- his blows otherwise met: ").Append(Top(s.Met, 16)).Append('\n');
                    o.Append("- his last blow in the fights he won: ").Append(Top(s.Ending, 12)).Append("\n\n");
                }
            }
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, text);
        }
    }
}
