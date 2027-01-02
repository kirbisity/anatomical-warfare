// What a shove and a feint are worth, blow by blow (by name; HACS_SEEDS, HACS_BENCH_OUT). Two men at a blow's distance; the one who acts is moved by the bench, the other by his own mind (the computer) or by a
// person's hand: his guard pressed 0.22 s after a stroke begins, feint or not, kept 0.25 s and as long as that stroke lasts, anew 0.2 s after. Paired: the same seed with and without.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    [Explicit("a measurement: run by name")]
    public class ExchangeBench
    {
        private const string Pairs = "ronin:ronin,plate:plate,odachi:ronin,mingGuandao:ronin,mingEliteSpear:mingEliteSpear,halberdier:halberdier,tosei:tosei,ronin:mingEliteSpear,rodelero:ronin,legionary:legionary,doppelsoeldner:plate,mingDao:mingDao";
        private static double Reach(Fighter man) => Wounding.ReachOf(man);
        private static string F(double v, string f = "0.00") => double.IsNaN(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture);

        private sealed class Bout
        {
            internal World World; internal Fighter He, Foe; internal bool Person;
            private ControlPlay play; private readonly ControlOrders orders = new ControlOrders(); private int read;
            private double pressAt = double.NaN, downAt, letGo = -9, began; private Punch seen, pressedFor;
            internal readonly List<SimEvent> Met = new List<SimEvent>();


            internal Bout(string scene, int seed, double share, bool person, bool guard)
            {
                World = BodyDumpBench.Started(scene, seed, out play, out SimHost _);
                He = World.Fighters[0]; Foe = World.Fighters[1]; Person = person || guard; always = guard;
                double apart = share > 0 ? Reach(He) * share : -share;
                Fighters.PlaceFighter(He, -apart / 2, 0); Fighters.PlaceFighter(Foe, apart / 2, 0);
                Foe.Player = Person; He.Player = true;
            }
            private readonly bool always;

            internal void Step() => Engine.Sim.Advance(World, 1.0 / 60, (w, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(play.Ai, w, dt, Person ? new OrderedSet<double> { He.Id, Foe.Id } : new OrderedSet<double> { He.Id });
                if (Person)
                {
                    if (always) orders.Guard = true;
                    else
                    {
                        if (He.Punch != null && He.Punch != seen) { seen = He.Punch; began = w.Time; if (double.IsNaN(pressAt) && !orders.Guard) { pressAt = Math.Max(began + 0.22, letGo + 0.2); pressedFor = seen; } }
                        if (!double.IsNaN(pressAt) && w.Time >= pressAt) { orders.Guard = true; downAt = w.Time; pressAt = double.NaN; }
                        else if (orders.Guard && w.Time - downAt >= 0.25 && (He.Punch == null || He.Punch != pressedFor)) { orders.Guard = false; letGo = w.Time; }
                    }
                    ControlFns.DirectFighter(play, w, Foe, orders, dt);
                }
                if (read > w.Events.Count) read = 0;
                for (; read < w.Events.Count; read++) { SimEvent e = w.Events[read]; if (e.Attacker == He.Id && e.Defender == Foe.Id || (e.Kind == "parry" || e.Kind == "deflect") && e.Fighter == Foe.Id) Met.Add(e); }
            });
        }

        private static List<string> Blows(Tables t, Fighter he, bool two = false) => Arms.StyleOf(t, he.Style).Attacks.Select(a => a.Key).Where(k => t.Moves.All.TryGetValue(k, out MoveSpec m) && m.Path == "blade" && m.Couched == null && m.Art != true && m.Zones != null && (!two || m.Zones.Length > 1)).ToList();

        [Test, Timeout(7200000)]
        public void WhatAFeintWins()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 40;
            var said = new List<string> { "pair\tdefender\tn\tblow alone: landed\tstopped\tharm\tafter a feint: landed\tstopped\tharm\tonly with the feint\tonly alone\tstruck first alone\tstruck first feinting\talone it was stopped\tof those, lands after the feint\tof those, lands as plain, as late" };
            var all = new Dictionary<bool, double[]> { { false, new double[13] }, { true, new double[13] } };
            foreach (string pair in Pairs.Split(','))
                foreach (bool person in new[] { false, true })
                {
                    var sum = new double[13];
                    for (int seed = 1; seed <= seeds; seed++)
                    {
                        var got = new bool[3];
                        bool stopped = false;
                        int took = 0;
                        for (int with = 0; with < 3; with++)
                        {
                            var bout = new Bout(pair, seed, 0.85, person, false);
                            Fighter he = bout.He;
                            List<string> blows = Blows(bout.World.Tables, he, true);
                            if (blows.Count == 0) continue;
                            string move = blows[seed % blows.Count];
                            MoveSpec spec = bout.World.Tables.Moves.All[move];
                            string first = spec.Zones[seed % spec.Zones.Length], second = spec.Zones[(seed + 1) % spec.Zones.Length];
                            for (int i = 0; i < 20; i++) bout.Step();
                            bout.Met.Clear();
                            if (with == 1)
                            {
                                if (!IntentFns.ThrowPunch(bout.World, he, move, first, man: bout.Foe)) continue;
                                double last = 0;
                                while (he.Punch != null && he.Punch.T + Math.Max(1.0 / 60, he.Punch.T - last) < (spec.Windup ?? 0)) { last = he.Punch.T; bout.Step(); took++; }
                                if (he.Punch != null) Feints.GiveUp(bout.World, he);
                                bout.Step();
                                took++;
                                bout.Met.Clear();
                            }
                            else if (with == 2) { for (int i = 0; i < took; i++) bout.Step(); bout.Met.Clear(); }
                            double harmed = bout.World.Time;
                            string struck = with == 1 ? Feints.OtherLine(bout.World.Tables, move, Arms.StyleOf(bout.World.Tables, he.Style).Attacks) ?? move : move;
                            IntentFns.ThrowPunch(bout.World, he, struck, second, man: bout.Foe);
                            Punch blow = he.Punch;
                            for (int i = 0; i < 70 && (he.Punch == blow && blow != null || i < 5); i++) bout.Step();
                            SimEvent hit = bout.Met.FirstOrDefault(e => e.Kind == "landed"), stop = bout.Met.FirstOrDefault(e => e.Kind != "landed");
                            got[with] = hit != null;
                            if (with == 0) stopped = hit == null && stop != null;
                            if (with == 2) continue;
                            if (hit != null) { sum[with * 3]++; sum[with * 3 + 2] += hit.Harm ?? 0; }
                            else if (stop != null) sum[with * 3 + 1]++;
                            if (he.Hurt > 0 || he.Stagger > 0 || he.State != "up") sum[8 + with]++;
                        }
                        if (got[1] && !got[0]) sum[6]++;
                        if (got[0] && !got[1]) sum[7]++;
                        if (stopped) { sum[10]++; if (got[1]) sum[11]++; if (got[2]) sum[12]++; }
                    }
                    for (int i = 0; i < 13; i++) all[person][i] += sum[i];
                    said.Add(Row(pair, person, seeds, sum));
                }
            int pairs = Pairs.Split(',').Length;
            foreach (bool person in new[] { false, true }) said.Add(Row("ALL", person, seeds * pairs, all[person]));
            File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), said);
        }

        private static string Row(string pair, bool person, int n, double[] s) => pair + "\t" + (person ? "person" : "computer") + "\t" + n + "\t" + F(100 * s[0] / n, "0") + "%\t" + F(100 * s[1] / n, "0") + "%\t" + F(s[2] / Math.Max(1, s[0])) + "\t"
            + F(100 * s[3] / n, "0") + "%\t" + F(100 * s[4] / n, "0") + "%\t" + F(s[5] / Math.Max(1, s[3])) + "\t" + s[6] + "\t" + s[7] + "\t" + s[8] + "\t" + s[9] + "\t" + s[10] + "\t" + s[11] + "\t" + s[12];

        private static string Shove(Tables t, Fighter he)
        {
            if (he.Shield != null) return "shieldBash";
            foreach (KeyValuePair<string, double> one in Arms.StyleOf(t, he.Style).Attacks) if (t.Moves.All.TryGetValue(one.Key, out MoveSpec m) && m.Push == true) return one.Key;
            return "oshi";
        }

        /// <summary>A shove at a guard held, and at a man who holds none: whether it touches, what it does to him, and whether the blow after it (half a second on) lands where the same blow without it does not.</summary>
        [Test]
        public void HowTheyEnd()
        {
            var said = new List<string>();
            foreach (string one in Environment.GetEnvironmentVariable("HACS_ONLY").Split(','))
            {
                string[] two = one.Split('#');
                World world = BodyDumpBench.Started(two[0], int.Parse(two[1]), out ControlPlay play, out SimHost sim);
                var log = new Queue<string>(); int read = 0;
                while (world.Time < 90 && world.Verdict == null)
                {
                    Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    Hacs.Game.BattleEnd.JudgeBattle(play.Ai, world);
                    for (; read < world.Events.Count; read++)
                    {
                        SimEvent e = world.Events[read];
                        log.Enqueue(F(e.Time) + " " + e.Kind + " by " + e.Attacker + " " + e.Fighter + " on " + e.Defender + " " + (e.Target.Kind == JsKind.String ? e.Target.Text : "") + " " + e.Punch + " [" + (e.Effects == null ? "" : string.Join("; ", e.Effects)) + "]");
                        if (log.Count > 22) log.Dequeue();
                    }
                }
                said.Add("== " + one + " at " + F(world.Time) + ": " + string.Join(", ", world.Fighters.Take(2).Select(f => f.Corner + " " + f.State + " crawling " + f.Crawling + " stamina " + F(f.Stamina) + " damage " + f.Injuries.Count + " yielded " + (f.Yielded != null) + " fled " + f.Fled)) + " verdict " + world.Verdict);
                said.AddRange(log);
            }
            File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), said);
        }

        [Test, Timeout(7200000)]
        public void WhatAShoveDoes()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int n) ? n : 40;
            var said = new List<string> { "pair\tguard\tshove\tn\ttouched\tpushed m/s\tmoved m\tmoved without m\treels s\tdown\this guard down s\tblow after: landed\tblow without: landed\tonly after\tonly without\tthe shover is moved m" };
            foreach (string pair in Pairs.Split(','))
                foreach (bool guard in new[] { true, false })
                {
                    double touched = 0, speed = 0, moved = 0, still = 0, reels = 0, down = 0, open = 0, after = 0, without = 0, onlyAfter = 0, onlyWithout = 0, back = 0; string name = "";
                    for (int seed = 1; seed <= seeds; seed++)
                    {
                        var got = new bool[2];
                        for (int with = 0; with < 2; with++)
                        {
                            var bout = new Bout(pair, seed, -0.95, true, guard);
                            Fighter he = bout.He, foe = bout.Foe;
                            Tables t = bout.World.Tables;
                            string shove = name = Shove(t, he);
                            for (int i = 0; i < 20; i++) bout.Step();
                            bout.Met.Clear();
                            double x0 = foe.X[P.Pelvis * 3], z0 = foe.X[P.Pelvis * 3 + 2], h0 = he.X[P.Pelvis * 3], most = 0, lost = 0, reel = 0;
                            if (with == 1) IntentFns.ThrowPunch(bout.World, he, shove, "body", man: foe);
                            bool fell = false;
                            for (int i = 0; i < 36; i++)
                            {
                                bout.Step();
                                most = Math.Max(most, foe.V[P.Pelvis * 3]);
                                if (foe.Stagger > 0) reel += 1 / 60.0;
                                if (guard && foe.GuardUp != true) lost += 1 / 60.0;
                                fell |= foe.State != "up";
                            }
                            double far = Math.Sqrt(Math.Pow(foe.X[P.Pelvis * 3] - x0, 2) + Math.Pow(foe.X[P.Pelvis * 3 + 2] - z0, 2));
                            if (with == 1)
                            {
                                if (bout.Met.Any(e => e.Punch == shove)) touched++;
                                speed += most; moved += far; reels += reel; open += lost; if (fell) down++; back += h0 - he.X[P.Pelvis * 3];
                            }
                            else still += far;
                            bout.Met.Clear();
                            List<string> blows = Blows(t, he);
                            if (blows.Count == 0) continue;
                            he.Cooldown = 0;
                            IntentFns.ThrowPunch(bout.World, he, blows[seed % blows.Count], null, man: foe);
                            for (int i = 0; i < 60; i++) bout.Step();
                            got[with] = bout.Met.Any(e => e.Kind == "landed");
                        }
                        if (got[1]) after++; if (got[0]) without++;
                        if (got[1] && !got[0]) onlyAfter++; if (got[0] && !got[1]) onlyWithout++;
                    }
                    said.Add(pair + "\t" + (guard ? "held" : "none") + "\t" + name + "\t" + seeds + "\t" + touched + "\t" + F(speed / seeds) + "\t" + F(moved / seeds) + "\t" + F(still / seeds) + "\t" + F(reels / seeds) + "\t" + down + "\t" + F(open / seeds) + "\t" + after + "\t" + without + "\t" + onlyAfter + "\t" + onlyWithout + "\t" + F(back / seeds));
                }
            File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_BENCH_OUT"), said);
        }
    }
}
