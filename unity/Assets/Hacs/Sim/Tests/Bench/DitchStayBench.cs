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
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// What the French on foot are about in Cerignola's ditch (x 1.7 to 4.3): their seconds there by what they do, and of each who stands ten seconds together neither striking nor struck, where his goal
    /// lies, how fast he pushes at the slope and who stands before him. HACS_SEEDS (12), HACS_FROM, HACS_THREADS; the seconds to HACS_BENCH_OUT, each such stand a line to HACS_BENCH_OUT.men.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class DitchStayBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static double X(Fighter man) => man.X[P.Pelvis * 3];
        private static double Z(Fighter man) => man.X[P.Pelvis * 3 + 2];
        private static bool Within(Fighter man) => X(man) > 1.7 && X(man) < 4.3;

        private sealed class Stand { public double From, Seconds; public readonly SortedDictionary<string, double> Told = new SortedDictionary<string, double>(StringComparer.Ordinal); public double X0, X1; }

        private static void Fought(int seed, SortedDictionary<string, double> f, StringBuilder men)
        {
            World world = BodyDumpBench.Started("cerignola", seed, out ControlPlay play, out SimHost sim);
            void Add(string key, double by) => f[key] = (f.TryGetValue(key, out double was) ? was : 0) + by;
            string F(double v) => v.ToString("0.0#", CultureInfo.InvariantCulture);
            int n = world.Fighters.Count, read = 0;
            var busy = Enumerable.Repeat(double.NegativeInfinity, n).ToArray();
            var stands = new Stand[n];
            double before = world.Time;
            void End(int i)
            {
                Stand s = stands[i];
                stands[i] = null;
                if (s == null) return;
                Add("idle stands " + (s.Seconds >= 10 ? "of 10 s and more" : "shorter"), 1);
                Add("idle seconds in stands " + (s.Seconds >= 10 ? "of 10 s and more" : "shorter"), s.Seconds);
                if (s.Seconds < 10) return;
                foreach (KeyValuePair<string, double> told in s.Told) Add("long: " + told.Key, told.Value);
                men.Append("s").Append(seed).Append(" man ").Append(i).Append(" from ").Append(F(s.From)).Append(" for ").Append(F(s.Seconds)).Append(" s, x ").Append(F(s.X0)).Append(" to ").Append(F(s.X1)).Append(": ")
                    .Append(string.Join(", ", s.Told.Where(t => t.Value / s.Seconds > 0.2).OrderByDescending(t => t.Value).Select(t => t.Key + " " + (100 * t.Value / s.Seconds).ToString("0") + "%"))).Append('\n');
            }
            while (world.Time < 900 && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                double now = world.Time, dt = now - before;
                before = now;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Defender >= 0 && e.Defender < n) busy[(int)e.Defender.Value] = now;
                    if (e.Attacker >= 0 && e.Attacker < n && e.Defender != null) busy[(int)e.Attacker.Value] = now;
                }
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Corner != "red" || man.Mount != null) continue;
                    if (man.State == "out" || man.Fled == true || !Within(man)) { End(i); continue; }
                    Add("seconds", dt);
                    // (Busy: a blow of his or at him that met something. A guard up or a stroke in the air alone is told apart.)
                    if (man.Clinch != null || man.Finisher != null) busy[i] = now;
                    string doing = man.State == "down" || man.State == "rising" ? "down or getting up" : man.Crawling == true ? "crawling" : now - busy[i] < 4 ? "up, striking or struck" : "up and neither";
                    Add("seconds " + doing, dt);
                    if (doing != "up and neither") { End(i); continue; }
                    if (man.Punch != null) Add("seconds up and neither: a stroke in the air", dt);
                    else if (man.Defence != null) Add("seconds up and neither: his guard up", dt);
                    Stand s = stands[i];
                    if (s == null) stands[i] = s = new Stand { From = now, X0 = X(man) };
                    s.Seconds += dt;
                    s.X1 = X(man);
                    void Tell(string key) => s.Told[key] = (s.Told.TryGetValue(key, out double was) ? was : 0) + dt;
                    double[] goal = man.GoTo != null ? new[] { man.GoTo[0], man.GoTo[2] } : null;
                    Tell(goal != null ? goal[0] > 4.3 ? "goal beyond the ditch" : goal[0] < 1.7 ? "goal behind it" : "goal in it" : man.Move > 0.05 ? "no goal, steps forward" : man.Move < -0.05 ? "no goal, steps back" : "no goal, no step");
                    double pace = JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]);
                    Tell(pace < 0.05 ? "pace 0" : pace < 0.3 ? "pace under 0.3" : "pace 0.3 and more");
                    Tell(X(man) < 2.5 ? "at the near side" : X(man) < 3.5 ? "on the floor" : "at the far side");
                    Fighter foe = man.Focus is double id && id >= 0 && id < n ? world.Fighters[(int)id] : null;
                    double apart = foe == null ? double.NaN : JsMath.Hypot(X(foe) - X(man), Z(foe) - Z(man));
                    Tell(foe == null ? "his man: none" : foe.State != "up" ? "his man is down" : apart < 1.5 ? "his man within 1.5 m" : apart < 3 ? "his man within 3 m" : "his man farther");
                    if (foe != null && X(foe) < 1.7) Tell("his man behind the ditch");
                    else if (foe != null && X(foe) > 4.3) Tell("his man beyond it");
                    Fighter ahead = null;
                    double ux = foe == null ? 1 : (X(foe) - X(man)) / Js.Max(1e-6, apart), uz = foe == null ? 0 : (Z(foe) - Z(man)) / Js.Max(1e-6, apart);
                    foreach (Fighter other in world.Fighters)
                    {
                        if (other == man || other.State == "out" || other.Fled == true) continue;
                        double x = X(other) - X(man), z = Z(other) - Z(man), along = x * ux + z * uz;
                        if (along > 0 && along < 1.1 && Math.Abs(x * uz - z * ux) < 0.45 && ahead == null) ahead = other;
                    }
                    Tell(ahead == null ? "nobody before him" : ahead.Corner == "red" ? "a comrade before him" : "an enemy before him");
                    if (man.AiBreather != null) Tell("getting his wind");
                    if (man.Punch != null) Tell("strikes at the air");
                    else if (man.Defence != null) Tell("his guard up");
                    if (foe != null && apart >= 1.5) Tell(foe.Focus == man.Id ? "his man's eyes on him" : "his man's eyes elsewhere");
                    if (foe != null) Tell(foe.X[P.Pelvis * 3 + 1] - man.X[P.Pelvis * 3 + 1] > 0.6 ? "his man stands over 0.6 m higher" : "his man about level");
                    if (foe?.Weapon?.Held == true) Tell("his man has a " + foe.Weapon.Kind);
                    if (man.Weapon?.Held == true) Tell("he has a " + man.Weapon.Kind);
                    if (man.Stamina < 0.3) Tell("blown (under 0.3)");
                    if (man.Hesitant != null) Tell("hesitates");
                    if (man.WaitingAt != null && now - man.WaitingAt.Value < 0.3) Tell("waits his turn");
                    if (man.Panicked == true) Tell("broken");
                    if (man.Yielded != null) Tell("has yielded");
                    if (man.Pain != null) Tell("in pain on his knees");
                    if (man.Slot != null) Tell("has a place in the ranks");
                    if (man.Order != null) Tell("under an order");
                    if (man.Air == true) Tell("in the air");
                    if (man.Dazed > 0 || man.Stagger > 0) Tell("dazed or reeling");
                    if (man.Weapon?.Held == true && man.Weapon.Spec.Ranged == true) Tell("a bow or gun in his hands");
                    else if (man.Weapon?.Held != true) Tell("bare hands");
                }
            }
            for (int i = 0; i < n; i++) End(i);
            Add("fights", 1);
            Add("won by " + (world.Verdict?.Winner ?? "nobody"), 1);
        }

        [Test, Timeout(7200000)]
        public void WhatTheyDoInTheDitch()
        {
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            var all = new SortedDictionary<string, double>(StringComparer.Ordinal);
            var men = new StringBuilder();
            var writing = new object();
            Parallel.ForEach(Enumerable.Range(Env("HACS_FROM", 1), Env("HACS_SEEDS", 12)), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, seed =>
            {
                var f = new SortedDictionary<string, double>(StringComparer.Ordinal);
                var told = new StringBuilder();
                try { Fought(seed, f, told); }
                catch (Exception e) { told.Append("seed ").Append(seed).Append(": ").Append(e).Append('\n'); }
                lock (writing)
                {
                    foreach (KeyValuePair<string, double> each in f) all[each.Key] = (all.TryGetValue(each.Key, out double was) ? was : 0) + each.Value;
                    men.Append(told);
                }
            });
            string text = string.Join("\n", all.Select(p => p.Key + "\t" + p.Value.ToString("0.#", CultureInfo.InvariantCulture))) + "\n";
            TestContext.Out.WriteLine(text);
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, text);
            File.WriteAllText(path + ".men", men.ToString());
        }
    }
}
