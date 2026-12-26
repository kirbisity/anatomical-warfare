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
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Agincourt's archers hand to hand, man by man: whom they go for (his wind, how deep he stands), how many are on him and from where, what each of their blows does within a second, how each French
    /// foot soldier they put out fell, and how each archer died. HACS_SEEDS (10), HACS_FROM (1), HACS_THREADS (4); the counts to HACS_BENCH_OUT, the archers' deaths and the French a line each to
    /// HACS_BENCH_OUT.men.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class ArchersInBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2]);
        private static bool Up(Fighter man) => man.State == "up" && man.Crawling != true && man.Fled != true && man.Yielded == null;
        private static string Weapon(Fighter man) => man.Weapon?.Held == true ? man.Weapon.Kind : "bare hands";
        private static bool Shoots(Fighter man) => man.Weapon?.Held == true && man.Weapon.Spec.Ranged == true && man.Weapon.Spent != true;

        /// <summary>From where `by` stands to `man`: before him, at his side, behind him, by the way he faces.</summary>
        private static string Side(Fighter man, Fighter by)
        {
            double x = by.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], z = by.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2], far = JsMath.Hypot(x, z);
            double before = far < 1e-6 ? 1 : (x * JsMath.Cos(man.Yaw) - z * JsMath.Sin(man.Yaw)) / far;
            return before > 0.5 ? "front" : before > -0.5 ? "side" : "behind";
        }

        private sealed class Blow { public double At; public Fighter On, By; public string Key; public string Zone; public double Harm; public string Stood; public double Dazed, Wind; public int Foes, Mates; }

        private static void Fought(int seed, SortedDictionary<string, double> f, StringBuilder men)
        {
            World world = BodyDumpBench.Started("agincourt", seed, out ControlPlay play, out SimHost sim);
            void Add(string key, double by = 1) => f[key] = (f.TryGetValue(key, out double was) ? was : 0) + by;
            int n = world.Fighters.Count, read = 0, steps = 0;
            bool[] archer = world.Fighters.Select(m => m.Corner == "blue" && m.Weapon?.Spec.Ranged == true).ToArray(), foot = world.Fighters.Select(m => m.Corner == "red" && m.Mount == null).ToArray();
            var from = world.Fighters.Select(m => new[] { m.X[P.Pelvis * 3], m.X[P.Pelvis * 3 + 2] }).ToArray();
            var gone = new bool[n];
            var last = new Blow[n];
            var open = new List<Blow>();
            var held = new string[n];
            var downAt = new double[n];
            var downHad = new bool[n];
            for (int i = 0; i < n; i++) downAt[i] = -1;
            var met = new HashSet<(int, int)>();
            string F(double x, string how = "0.0") => x.ToString(how, CultureInfo.InvariantCulture);
            int On(Fighter man, string corner, double within) => world.Fighters.Count(m => m != man && m.Corner == corner && Up(m) && !Shoots(m) && Apart(m, man) < within);
            while (world.Time < 480 && world.Verdict == null)
            {
                var stood = world.Fighters.Select(m => m.State).ToArray();
                var dazed = world.Fighters.Select(m => m.Dazed).ToArray();
                for (int i = 0; i < n; i++) if (stood[i] == "up") held[i] = Shoots(world.Fighters[i]) ? "his bow" : Weapon(world.Fighters[i]);
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                double now = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Attacker == null || e.Defender == null || !(e.Attacker >= 0) || !(e.Defender >= 0) || e.Attacker >= n || e.Defender >= n) continue;
                    Fighter by = world.Fighters[(int)e.Attacker.Value], on = world.Fighters[(int)e.Defender.Value];
                    if (e.Kind != "landed" && e.Kind != "blocked" && e.Kind != "arrow") continue;
                    var blow = new Blow { At = now, By = by, On = on, Zone = (e.Target.Text ?? "") + (e.Gap == null ? "" : " gap"), Harm = e.Harm ?? 0, Key = (e.Kind == "arrow" ? "arrow" : e.Weapon ?? "bare hands") + " " + e.Punch, Stood = stood[(int)on.Id], Dazed = dazed[(int)on.Id], Wind = on.Stamina };
                    if (archer[(int)on.Id] && e.Harm > 0 && e.Kind != "arrow") { blow.Foes = On(on, "red", 3); blow.Mates = On(on, "blue", 3); }
                    if (e.Harm > 0) last[(int)on.Id] = blow;
                    if (!archer[(int)by.Id] || !foot[(int)on.Id] || e.Kind == "arrow" || Shoots(by)) continue;
                    string weapon = e.Weapon ?? "bare hands";
                    if (e.Kind == "blocked") { Add("blow " + weapon + " blocked"); continue; }
                    Add("blow " + weapon + " landed");
                    Add("blow " + weapon + " harm", blow.Harm);
                    Add("blow " + weapon + " from " + Side(on, by));
                    string zone = (e.Target.Text ?? "");
                    Add("blow zone " + (zone.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 ? "head" : zone.IndexOf("trunk", StringComparison.OrdinalIgnoreCase) >= 0 ? "trunk" : zone.IndexOf("Thigh", StringComparison.Ordinal) >= 0 || zone.IndexOf("Shin", StringComparison.Ordinal) >= 0 || zone.IndexOf("Foot", StringComparison.Ordinal) >= 0 ? "leg" : "arm"));
                    if (e.Gap != null) Add("blow into a gap");
                    if (!(blow.Harm > 0.02)) Add("blow " + weapon + " did nothing (under 0.02)");
                    if (on.Dazed > 0) Add("blow " + weapon + " he is dazed");
                    if (on.Stagger > 0) Add("blow " + weapon + " he reels");
                    Add("blow " + weapon + (stood[(int)on.Id] == "up" ? " on a man standing" : " on a man down"));
                    if (stood[(int)on.Id] == "up" && dazed[(int)on.Id] > 0) Add("blow on a man already dazed");
                    if (stood[(int)on.Id] == "up") open.Add(blow);
                }
                for (int k = open.Count - 1; k >= 0; k--)
                {
                    Blow blow = open[k];
                    if (blow.On.State != "up") { Add("blow " + blow.Key.Split(' ')[0] + " and he is down within a second"); open.RemoveAt(k); }
                    else if (now - blow.At > 1) open.RemoveAt(k);
                }
                // A French foot soldier gone down with archers by him: how long he lies, whether any strikes him there, whether he gets up.
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (!foot[i] || gone[i]) continue;
                    if (downAt[i] < 0)
                    {
                        if (stood[i] != "up" || man.State == "up" || man.State == "out") continue;
                        downAt[i] = now;
                        downHad[i] = world.Fighters.Any(m => archer[(int)m.Id] && Up(m) && !Shoots(m) && Apart(m, man) < 2.5);
                        if (downHad[i]) Add("down with archers by him");
                    }
                    else if (man.State == "up" || man.State == "out")
                    {
                        if (downHad[i])
                        {
                            Add("down with archers by him: " + (man.State == "up" ? "up again" : "his end"));
                            Add("down with archers by him: seconds till " + (man.State == "up" ? "up again" : "his end"), now - downAt[i]);
                        }
                        downAt[i] = -1;
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (gone[i] || man.State != "out" && man.Fled != true) continue;
                    gone[i] = true;
                    Blow blow = last[i];
                    Fighter by = blow?.By;
                    if (archer[i])
                    {
                        double off = JsMath.Hypot(man.X[P.Pelvis * 3] - from[i][0], man.X[P.Pelvis * 3 + 2] - from[i][1]);
                        string how = man.Fled == true ? "fled" : by == null ? "by nobody" : now - blow.At > 5 ? "of a wound" : "struck down";
                        Add("archer out");
                        Add("archer out " + how);
                        Add("archer out with " + (held[i] ?? "?"));
                        Add("archer out " + (off > 2.5 ? "away from his place" : "at his place"));
                        if (by != null)
                        {
                            int mates = On(by, "blue", 2.5);
                            Add("archer out, his killer had on him " + (mates >= 3 ? "3+" : mates.ToString()));
                            Add("archer out, his killer's wind", by.Stamina);
                            Add("archer out, his killer mounted", by.Mount != null ? 1 : 0);
                            Add("archer out, Frenchmen near him", On(man, "red", 3));
                            Add("archer out, killers");
                            Add("archer out, struck last " + (blow.Stood == "up" ? blow.Dazed > 0 ? "standing dazed" : "standing" : "lying"));
                            Add("archer out, struck last with " + (blow.Foes >= 3 ? "3+" : blow.Foes.ToString()) + " Frenchmen within 3 m");
                            Add("archer out, struck last with " + (blow.Mates >= 3 ? "3+" : blow.Mates.ToString()) + " comrades within 3 m");
                            Add("archer out, struck last blown (wind under 0.3)", blow.Wind < 0.3 ? 1 : 0);
                            Add("archer out by " + blow.Key + " on " + blow.Zone);
                            men.Append("s").Append(seed).Append(' ').Append(F(now)).Append(" ARCHER ").Append(i).Append(' ').Append(how).Append(", ").Append(held[i]).Append(", struck last ").Append(blow.Stood).Append(", wind ").Append(F(man.Stamina, "0.00")).Append(", ").Append(F(off)).Append(" m from his place; by ").Append(by.Id)
                                .Append(by.Mount != null ? " mounted" : "").Append(" with ").Append(blow.Key).Append(" on ").Append(blow.Zone).Append(" harm ").Append(F(blow.Harm, "0.00")).Append(", his wind ").Append(F(by.Stamina, "0.00")).Append(", sunk ").Append(F(by.Mired?.Sunk ?? 0, "0.00"))
                                .Append(", English on him ").Append(mates).Append(", French by the archer ").Append(On(man, "red", 3)).Append(", from ").Append(Side(man, by)).Append('\n');
                        }
                    }
                    else if (foot[i])
                    {
                        string who = by == null ? "nobody" : archer[(int)by.Id] ? (blow.Key.StartsWith("arrow", StringComparison.Ordinal) ? "an arrow" : "an archer hand to hand") : by.Corner == "red" ? "his own" : "a man-at-arms";
                        Add("french out " + (man.Fled == true ? "fled" : "by " + who));
                        if (who == "an archer hand to hand") Add("french out by an archer, " + blow.Key + " on " + blow.Zone + (blow.Stood == "up" ? " standing" : " lying"));
                        men.Append("s").Append(seed).Append(' ').Append(F(now)).Append(" FRENCH ").Append(i).Append(man.Fled == true ? " fled" : " by " + who + " " + blow?.Key + " on " + blow?.Zone).Append(", English on him ").Append(On(man, "blue", 2.5)).Append('\n');
                    }
                }
                // Four times a second: each French foot soldier on his feet whom archers without a shot are on (within 2.5 m, their eyes on him).
                if (steps++ % 15 != 0) continue;
                foreach (Fighter man in world.Fighters)
                {
                    // (He lies there: what keeps the nearest archer from making an end of him.)
                    if (foot[(int)man.Id] && !gone[(int)man.Id] && (man.State == "down" || man.State == "rising"))
                    {
                        Fighter near = null;
                        foreach (Fighter m in world.Fighters) if (archer[(int)m.Id] && Up(m) && !Shoots(m) && Apart(m, man) < 2.5 && (near == null || Apart(m, man) < Apart(near, man))) near = m;
                        if (near != null)
                        {
                            double reach = play.Ai.Finisher.Finisher.Reach;
                            string why = near.Finisher != null || near.Punch?.Finisher != null ? "is at it"
                                : man.State == "rising" ? "the man is getting up"
                                : near.Stagger > 0 || near.Dazed > 0 ? "he reels or is dazed"
                                : !FinisherFns.CanFinish(near) ? "he is not free (hurting, in a hold, picking up)"
                                : !FinisherFns.HelplessOnFloor(man) ? "not reckoned helpless"
                                : Apart(near, man) > reach ? "out of the reach it is offered from"
                                : FinisherFns.Engaged(play.Ai, world, near, true) ? "an enemy near has his eyes on him"
                                : FinisherFns.FinishTarget(play.Ai, world, near, new FinishTargetOptions { Watched = true, SparedOnFloor = true }) == null ? "he spares him"
                                : FinisherFns.ClaimedNear(play.Ai, world, near, reach).Contains(man.Id) ? "a comrade is at it"
                                : "nothing: he may";
                            Add("lying", 0.25);
                            Add("lying: " + why, 0.25);
                            Add("lying: archers within 2.5 m", 0.25 * world.Fighters.Count(m => archer[(int)m.Id] && Up(m) && !Shoots(m) && Apart(m, man) < 2.5));
                            if (near.Focus == man.Id) Add("lying: his eyes on the fallen man", 0.25);
                            if (near.AiBreather != null) Add("lying: he is getting his wind", 0.25);
                        }
                        continue;
                    }
                    if (!foot[(int)man.Id] || !Up(man)) continue;
                    Fighter[] on = world.Fighters.Where(m => archer[(int)m.Id] && Up(m) && !Shoots(m) && m.Focus == man.Id && Apart(m, man) < 2.5).ToArray();
                    if (on.Length == 0) continue;
                    Add("target seconds", 0.25);
                    Add("target seconds with " + (on.Length >= 4 ? "4+" : on.Length.ToString()) + " archers on him", 0.25);
                    Add("target wind", 0.25 * man.Stamina);
                    if (man.Punch != null) Add("target striking", 0.25);
                    if (man.AiBreather != null) Add("target getting his wind", 0.25);
                    if (man.Dazed > 0) Add("target dazed", 0.25);
                    if (man.Focus != null && on.Any(m => m.Id == man.Focus)) Add("target with his eyes on one of them", 0.25);
                    if (On(man, "blue", 2.5) > on.Length) Add("target with other English on him too", 0.25);
                    if (man.Stamina < play.Ai.Ai.Ai.Breather.Below) Add("target blown (under 0.3)", 0.25);
                    if (man.Stamina >= play.Ai.Ai.Ai.Breather.Until) Add("target fresh (0.7 and more)", 0.25);
                    Add("target sunk", 0.25 * (man.Mired?.Sunk ?? 0));
                    int friends = On(man, "red", 2.5);
                    Add("target with a comrade within 2.5 m", friends > 0 ? 0.25 : 0);
                    foreach (Fighter m in on)
                    {
                        Add("archer seconds", 0.25);
                        Add("archer seconds from " + Side(man, m), 0.25);
                        Add("archer seconds with " + (Weapon(m) == "bare hands" ? "bare hands" : Weapon(m)), 0.25);
                        Add("archer wind", 0.25 * m.Stamina);
                        if (m.Stamina < 0.3) Add("archer seconds blown (under 0.3)", 0.25);
                        if (m.AiBreather != null) Add("archer seconds getting his wind", 0.25);
                        int foes = On(m, "red", 3);
                        Add("archer seconds with " + (foes >= 3 ? "3+" : foes.ToString()) + " Frenchmen within 3 m", 0.25);
                        if (met.Add(((int)m.Id, (int)man.Id)))
                        {
                            Add("met");
                            Add("met: his wind", m.Stamina);
                            Add("met: the target's wind", man.Stamina);
                            Add("met: the target blown", man.Stamina < 0.3 ? 1 : 0);
                            Add("met: the target sunk", man.Mired?.Sunk ?? 0);
                            Add("met: archers on him, this one too", on.Length);
                        }
                        if (m.Punch != null) Add("archer seconds striking", 0.25);
                        if (m.WaitingAt != null && now - m.WaitingAt.Value < 0.2) Add("archer seconds waiting his turn", 0.25);
                    }
                }
            }
            Add("fights");
            Add("won by " + (world.Verdict?.Winner ?? "nobody"));
            Add("seconds", world.Time);
        }

        [Test, Timeout(7200000)]
        public void HowTheArchersFareHandToHand()
        {
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            var all = new SortedDictionary<string, double>(StringComparer.Ordinal);
            var men = new StringBuilder();
            var writing = new object();
            Parallel.ForEach(Enumerable.Range(Env("HACS_FROM", 1), Env("HACS_SEEDS", 10)), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, seed =>
            {
                var f = new SortedDictionary<string, double>(StringComparer.Ordinal);
                var told = new StringBuilder();
                string wrong = null;
                try { Fought(seed, f, told); }
                catch (Exception e) { wrong = "seed " + seed + ": " + e; }
                lock (writing)
                {
                    if (wrong != null) men.Append(wrong).Append('\n');
                    foreach (KeyValuePair<string, double> each in f) all[each.Key] = (all.TryGetValue(each.Key, out double was) ? was : 0) + each.Value;
                    men.Append(told);
                }
            });
            string text = string.Join("\n", all.Select(p => p.Key + "\t" + p.Value.ToString("0.##", CultureInfo.InvariantCulture))) + "\n";
            if (string.IsNullOrEmpty(path)) { TestContext.Out.WriteLine(text); TestContext.Out.WriteLine(men); return; }
            File.WriteAllText(path, text);
            File.WriteAllText(path + ".men", men.ToString());
        }
    }
}
