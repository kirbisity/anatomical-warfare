// A measurement, not a test: does a duel read and answer as one. Three runs, each by name:
// - DuelsAreWatched: the roster's common pairs, the computer on both sides: how long, how many exchanges, who begins, how often both strike at
//   once, how often nothing happens for more than four seconds, how a parry leads to an answer, how the distance is kept and broken, what a man
//   does who is run at, how long a blow shows before it lands (by weapon). One row a fight besides (HACS_BENCH_OUT + ".tsv"): the win shares.
// - ThePlayersHandIsTimed: red played by orders, as the page's buttons lay them: the button to the blade's movement and to the hit, by weapon;
//   a button pressed during a blow; a guard held, and a guard raised so long after the enemy's blow begins.
// - ADuelIsDumped: the bodies and weapons of one fight every few steps, for the strips (scratchpad duel-feel/strip.py).
// dotnet test unity/dotnet-sim -c Release --filter Name~DuelsAreWatched, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_THREADS, HACS_BENCH_OUT.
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
    public class DuelFeelBench
    {
        public const string Pairs = "plate:tosei,plate:plate,ronin:ronin,mingEliteInfantry:ronin,mingGuandao:ronin,rodelero:ashigaruSpear,legionary:footSpear,templar:ashigaruSpear,"
            + "doppelsoeldner:odachi,halberdier:naginata,mingEliteSpear:mingEliteSpear,orderPike:ashigaruSpear,hidalgo:wokou,murmillo:thraex,swordSaint:wuxia,kanabo:plate,"
            + "mingShield:mingDao,tosei:tosei,cuirassier:footSpear,sipahi:halberdier";

        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static string F(double v, string f = "0.00") => double.IsNaN(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture);
        private static double Apart(Fighter a, Fighter b) => Math.Sqrt(Math.Pow(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], 2) + Math.Pow(a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2], 2));
        private static double Median(List<double> values) { if (values.Count == 0) return double.NaN; var s = values.OrderBy(v => v).ToList(); return s[s.Count / 2]; }
        private static double Quart(List<double> values, double q) { if (values.Count == 0) return double.NaN; var s = values.OrderBy(v => v).ToList(); return s[Math.Min(s.Count - 1, (int)(s.Count * q))]; }
        private static string Q3(List<double> values) => values.Count == 0 ? "none" : F(Quart(values, 0.25)) + " / " + F(Quart(values, 0.5)) + " / " + F(Quart(values, 0.75));
        private static string Pct(double part, double all) => all <= 0 ? "-" : F(100 * part / all, "0") + "%";
        private static void Count(SortedDictionary<string, int> into, string key, int by = 1) { into.TryGetValue(key, out int had); into[key] = had + by; }
        private static string Top(SortedDictionary<string, int> counts, int most = 8) => counts.Count == 0 ? "nothing" : string.Join(", ", counts.OrderByDescending(k => k.Value).Take(most).Select(k => k.Key + " " + k.Value));

        // What a blow meets short of landing: a blade ('parry', 'deflect'; 'beatenThrough' goes on), or 'blocked': a shield, or an arm in its way (which is
        // hurt by it). ('bladeBlock' is a limb on a blade, told with the blade's owner as its attacker: not a blow stopped.)
        private static bool Met(string kind) => kind == "blocked" || kind == "parry" || kind == "deflect" || kind == "beatenThrough";
        private static bool OnShield(SimEvent e) => e.Kind == "blocked" && e.Target.Kind == JsKind.String && e.Target.Text == "shield";
        /// <summary>A blow stopped by a guard: on a blade put in its way, or on a shield.</summary>
        private static bool Stopped(SimEvent e) => e.Kind == "parry" || e.Kind == "deflect" || OnShield(e);
        private static string MetName(SimEvent e) => e.Kind != "blocked" ? e.Kind : OnShield(e) ? "on the shield" : "on an arm";
        // Who stopped it: a parry's and a deflect's `fighter`; a shield's `defender`.
        private static double? Stopper(SimEvent e) => e.Kind == "blocked" ? e.Defender : e.Fighter;
        private static double ReachOf(Fighter man) => (man.Weapon != null && man.Weapon.Held ? man.Weapon.Spec.Length ?? 0 : 0) + (man.Body.Reach ?? 0.7);
        private static string WeaponName(Fighter man) => man.Weapon == null ? "bare" : man.Weapon.Kind;

        private sealed class Stroke
        {
            public int By;
            public double Start, End = double.NaN, Contact = double.NaN, HandMoved = double.NaN, TipFast = double.NaN;
            public string Type, Mode, Outcome = "air";
            public double ApartAtStart, Mass;
            public bool IntoAStroke, Riposte, Heavy;
            public double[] Hand0;
        }

        private sealed class Fight
        {
            public string Scene; public int Seed; public int Won = -1; public double Seconds; public string Ending = "";
            public readonly List<Stroke> Strokes = new List<Stroke>();
            public int Exchanges, DoubleHits, IntoAStroke, Lulls; public double LullSeconds, FirstAt = double.NaN; public int First = -1;
            // A guard's answer: after a blow met (parry, deflect, block, blade on blade), who strikes next and how soon.
            public int Stops, AnswerByStopper, AnswerByStriker, NoAnswer, AnswerLanded; public readonly List<double> AnswerAfter = new List<double>();
            public int BeatenThrough, Parried;
            // Distance: steps outside both reaches, inside the longer only, inside both; the shorter man's way in.
            public long Outside, LongOnly, Both; public int Entries, EntriesStruck; public readonly List<double> EntrySeconds = new List<double>();
            // A man run at: the closing speed past 3 m/s as the gap closes to the longer reach; what the other did in the half second before.
            public int Runs, RunMetByStroke, RunMetByGuard, RunSteppedOff, RunStoodStill; public readonly List<double> RunSide = new List<double>();
            public readonly double[] Mass = new double[2]; public readonly string[] Weapon = new string[2];
        }

        private static Fight Watched(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var fight = new Fight { Scene = scene, Seed = seed };
            Fighter[] men = { world.Fighters[0], world.Fighters[1] };
            double[] reach = { ReachOf(men[0]), ReachOf(men[1]) };
            int longer = reach[0] >= reach[1] ? 0 : 1, shorter = 1 - longer;
            for (int i = 0; i < 2; i++) { fight.Mass[i] = men[i].Weapon?.Spec.Mass ?? 0; fight.Weapon[i] = WeaponName(men[i]); }
            var thrown = new double[2];
            var open = new Stroke[2];
            int read = 0;
            double? decided = null;
            double quietSince = 0;
            bool quiet = true;
            var lastLanded = new[] { double.NegativeInfinity, double.NegativeInfinity };
            // (stop, stopper, striker, time)
            var pending = new List<(int stopper, double at)>();
            double enteredLong = double.NaN; bool inLong = false, inBoth = false; bool struckOnWay = false;
            var trail = new Queue<(double t, double apart, double x0, double z0, double x1, double z1)>();
            double lastRun = double.NegativeInfinity;
            var lastTip = new double[2][];
            while (world.Time < most && decided == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null) decided = world.Time;
                double now = world.Time;
                double apart = Apart(men[0], men[1]);
                bool bothUp = men[0].State == FighterStates.Up && men[1].State == FighterStates.Up;
                // Strokes begun and ended.
                for (int i = 0; i < 2; i++)
                {
                    if (men[i].Stats.Thrown > thrown[i])
                    {
                        thrown[i] = men[i].Stats.Thrown;
                        Punch p = men[i].Punch;
                        var s = new Stroke { By = i, Start = now, Type = p?.TypeValue ?? "?", Mode = p?.Spec.Mode ?? "strike", ApartAtStart = apart, Mass = fight.Mass[i], Riposte = p?.Riposte == true, Heavy = p?.Heavy == true };
                        if (p != null) s.Hand0 = Rel(men[i], (int)(p.Limb ?? P.RHand));
                        Stroke other = open[1 - i];
                        if (other != null && double.IsNaN(other.Contact)) { s.IntoAStroke = true; fight.IntoAStroke++; }
                        if (fight.First < 0) { fight.First = i; fight.FirstAt = now; }
                        if (open[i] != null) open[i].End = now;
                        open[i] = s;
                        fight.Strokes.Add(s);
                        // The answer to a stop: the next stroke of either.
                        for (int k = pending.Count - 1; k >= 0; k--)
                        {
                            if (i == pending[k].stopper) { fight.AnswerByStopper++; fight.AnswerAfter.Add(now - pending[k].at); s.Riposte = true; }
                            else fight.AnswerByStriker++;
                            pending.RemoveAt(k);
                        }
                    }
                    if (open[i] != null)
                    {
                        Stroke s = open[i];
                        Punch p = men[i].Punch;
                        if (p != null && s.Hand0 != null)
                        {
                            double[] h = Rel(men[i], (int)(p.Limb ?? P.RHand));
                            if (double.IsNaN(s.HandMoved) && Math.Sqrt(Math.Pow(h[0] - s.Hand0[0], 2) + Math.Pow(h[1] - s.Hand0[1], 2) + Math.Pow(h[2] - s.Hand0[2], 2)) > 0.08) s.HandMoved = now;
                            double[] tip = men[i].Weapon?.Tip;
                            if (tip != null && lastTip[i] != null && double.IsNaN(s.TipFast)
                                && Math.Sqrt(Math.Pow(tip[0] - lastTip[i][0], 2) + Math.Pow(tip[1] - lastTip[i][1], 2) + Math.Pow(tip[2] - lastTip[i][2], 2)) * 60 > 5) s.TipFast = now;
                        }
                        if (p == null) { s.End = now; open[i] = null; }
                    }
                    double[] t = men[i].Weapon?.Tip;
                    lastTip[i] = t == null ? null : new[] { t[0], t[1], t[2] };
                }
                for (int k = pending.Count - 1; k >= 0; k--) if (now - pending[k].at > 1.5) { fight.NoAnswer++; pending.RemoveAt(k); }
                // Lulls: nobody's stroke going, both on their feet.
                bool active = men[0].Punch != null || men[1].Punch != null || !bothUp;
                if (active) { if (quiet && now - quietSince > 4) { fight.Lulls++; fight.LullSeconds += now - quietSince; } quiet = false; }
                else if (!quiet) { quiet = true; quietSince = now; }
                // Events.
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    int by = e.Attacker.HasValue ? Array.FindIndex(men, m => m.Id == e.Attacker.Value) : -1;
                    if (by < 0) continue;
                    Stroke s = open[by] ?? fight.Strokes.LastOrDefault(x => x.By == by);
                    if (e.Kind == "landed")
                    {
                        if (s != null && double.IsNaN(s.Contact)) { s.Contact = now; s.Outcome = "landed"; }
                        if (now - lastLanded[1 - by] < 0.35) fight.DoubleHits++;
                        lastLanded[by] = now;
                        if (by == longer && inLong && !inBoth) struckOnWay = true;
                        if (s != null && s.Riposte && now - s.Start < 1.2) fight.AnswerLanded++;
                    }
                    else if (Met(e.Kind))
                    {
                        if (s != null && double.IsNaN(s.Contact)) { s.Contact = now; s.Outcome = MetName(e); }
                        if (e.Kind == "beatenThrough") fight.BeatenThrough++;
                        else if (Stopped(e))
                        {
                            if (e.Kind == "parry" || e.Kind == "deflect") fight.Parried++;
                            double? who = Stopper(e);
                            int stopper = who.HasValue ? Array.FindIndex(men, m => m.Id == who.Value) : -1;
                            if (stopper >= 0 && stopper != by && !pending.Any(q => q.stopper == stopper && now - q.at < 0.3)) { fight.Stops++; pending.Add((stopper, now)); }
                        }
                    }
                }
                // Distance.
                if (bothUp)
                {
                    bool nowLong = apart <= reach[longer], nowBoth = apart <= reach[shorter];
                    if (!nowLong) fight.Outside++; else if (!nowBoth) fight.LongOnly++; else fight.Both++;
                    if (nowLong && !inLong) { enteredLong = now; struckOnWay = false; }
                    if (nowBoth && !inBoth && inLong && reach[longer] - reach[shorter] > 0.25 && !double.IsNaN(enteredLong))
                    { fight.Entries++; if (struckOnWay) fight.EntriesStruck++; fight.EntrySeconds.Add(now - enteredLong); }
                    // A run at a man: the gap closing faster than 3 m/s as it comes to the longer reach + 0.5 m.
                    trail.Enqueue((now, apart, men[0].X[P.Pelvis * 3], men[0].X[P.Pelvis * 3 + 2], men[1].X[P.Pelvis * 3], men[1].X[P.Pelvis * 3 + 2]));
                    while (trail.Count > 31) trail.Dequeue();
                    if (trail.Count == 31 && now - lastRun > 2)
                    {
                        var then = trail.Peek();
                        double closing = (then.apart - apart) / (now - then.t);
                        if (closing > 3 && apart <= reach[longer] + 0.3 && then.apart > reach[longer] + 0.3)
                        {
                            lastRun = now;
                            fight.Runs++;
                            // The runner: who moved more. The other: what he did.
                            double m0 = Math.Sqrt(Math.Pow(men[0].X[P.Pelvis * 3] - then.x0, 2) + Math.Pow(men[0].X[P.Pelvis * 3 + 2] - then.z0, 2));
                            double m1 = Math.Sqrt(Math.Pow(men[1].X[P.Pelvis * 3] - then.x1, 2) + Math.Pow(men[1].X[P.Pelvis * 3 + 2] - then.z1, 2));
                            int runner = m0 >= m1 ? 0 : 1, met = 1 - runner;
                            // His step off the runner's line (m, across the line between them as it was).
                            double lx = (runner == 0 ? then.x1 - then.x0 : then.x0 - then.x1), lz = (runner == 0 ? then.z1 - then.z0 : then.z0 - then.z1);
                            double ll = Math.Max(1e-6, Math.Sqrt(lx * lx + lz * lz));
                            double dx = men[met].X[P.Pelvis * 3] - (met == 0 ? then.x0 : then.x1), dz = men[met].X[P.Pelvis * 3 + 2] - (met == 0 ? then.z0 : then.z1);
                            double side = Math.Abs(dx * -lz / ll + dz * lx / ll);
                            fight.RunSide.Add(side);
                            if (men[met].Punch != null) fight.RunMetByStroke++;
                            else if (men[met].Defence != null) fight.RunMetByGuard++;
                            else if (side > 0.25) fight.RunSteppedOff++;
                            else fight.RunStoodStill++;
                        }
                    }
                    inLong = nowLong; inBoth = nowBoth;
                }
                else trail.Clear();
            }
            fight.Seconds = world.Time;
            bool redUp = men[0].State != FighterStates.Out && men[0].Crawling != true, blueUp = men[1].State != FighterStates.Out && men[1].Crawling != true;   // (one crawling off broken has lost)
            fight.Won = redUp && !blueUp ? 0 : blueUp && !redUp ? 1 : -1;
            // Exchanges: strokes whose beginnings lie less than 1.2 s after the last one's end.
            double lastEnd = double.NegativeInfinity;
            foreach (Stroke s in fight.Strokes.OrderBy(x => x.Start))
            {
                if (s.Start - lastEnd > 1.2) fight.Exchanges++;
                lastEnd = Math.Max(lastEnd, double.IsNaN(s.End) ? s.Start + 0.6 : s.End);
            }
            return fight;
        }

        private static double[] Rel(Fighter man, int index) => new[] { man.X[index * 3] - man.X[P.Pelvis * 3], man.X[index * 3 + 1] - man.X[P.Pelvis * 3 + 1], man.X[index * 3 + 2] - man.X[P.Pelvis * 3 + 2] };

        private static string OutPath(string fallback)
        {
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            return string.IsNullOrEmpty(path) ? Path.Combine(TestContext.CurrentContext.WorkDirectory, fallback) : path;
        }

        [Test, Timeout(14400000)]
        public void DuelsAreWatched()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? Pairs).Split(',');
            int seeds = Env("HACS_SEEDS", 20);
            double most = Env("HACS_SECONDS", 90);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var fights = new Fight[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => fights[j] = Watched(scenes[jobs[j].scene], jobs[j].seed, most));
            var o = new StringBuilder();
            var rows = new StringBuilder("scene\tseed\twon\tseconds\tstrokes\texchanges\tlulls\n");
            var all = new List<Fight>();
            // By weapon: how long a blow shows.
            var show = new SortedDictionary<string, (double mass, List<double> toContact, List<double> toMove, List<double> seen)>();
            o.Append("| pair | red / blue / none | s a fight | strokes | exchanges | strokes an exchange | first stroke red | begun into a stroke | both hit within 0.35 s | lulls over 4 s a fight (share of time) | stops answered by the stopper / by the striker again / by nobody in 1.5 s | answer after s (quartiles) | answers that landed | beaten through of blades met | outside / long only / both | shorter man's ways in (struck on the way) | runs: met by a stroke / a guard / a step off / standing |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            for (int at = 0; at <= scenes.Length; at++)
            {
                List<Fight> set = at < scenes.Length ? Enumerable.Range(0, jobs.Count).Where(j => jobs[j].scene == at).Select(j => fights[j]).ToList() : all;
                if (at < scenes.Length) all.AddRange(set);
                int n = set.Count;
                int strokes = set.Sum(f => f.Strokes.Count), exchanges = set.Sum(f => f.Exchanges);
                int stops = set.Sum(f => f.Stops);
                var answers = set.SelectMany(f => f.AnswerAfter).ToList();
                long steps = set.Sum(f => f.Outside + f.LongOnly + f.Both);
                int runs = set.Sum(f => f.Runs);
                o.Append("| ").Append(at < scenes.Length ? scenes[at] : "ALL").Append(" | ")
                    .Append(set.Count(f => f.Won == 0)).Append(" / ").Append(set.Count(f => f.Won == 1)).Append(" / ").Append(set.Count(f => f.Won < 0)).Append(" | ")
                    .Append(F(set.Sum(f => f.Seconds) / n, "0.0")).Append(" | ").Append(F((double)strokes / n, "0.0")).Append(" | ").Append(F((double)exchanges / n, "0.0")).Append(" | ")
                    .Append(F((double)strokes / Math.Max(1, exchanges), "0.0")).Append(" | ").Append(Pct(set.Count(f => f.First == 0), set.Count(f => f.First >= 0))).Append(" | ")
                    .Append(Pct(set.Sum(f => f.IntoAStroke), strokes)).Append(" | ").Append(F((double)set.Sum(f => f.DoubleHits) / n, "0.00")).Append(" a fight | ")
                    .Append(F((double)set.Sum(f => f.Lulls) / n, "0.00")).Append(" (").Append(Pct(set.Sum(f => f.LullSeconds), set.Sum(f => f.Seconds))).Append(") | ")
                    .Append(Pct(set.Sum(f => f.AnswerByStopper), stops)).Append(" / ").Append(Pct(set.Sum(f => f.AnswerByStriker), stops)).Append(" / ").Append(Pct(set.Sum(f => f.NoAnswer), stops)).Append(" of ").Append(stops).Append(" | ")
                    .Append(Q3(answers)).Append(" | ").Append(Pct(set.Sum(f => f.AnswerLanded), set.Sum(f => f.AnswerByStopper))).Append(" | ")
                    .Append(Pct(set.Sum(f => f.BeatenThrough), set.Sum(f => f.BeatenThrough + f.Parried))).Append(" of ").Append(set.Sum(f => f.BeatenThrough + f.Parried)).Append(" | ")
                    .Append(Pct(set.Sum(f => f.Outside), steps)).Append(" / ").Append(Pct(set.Sum(f => f.LongOnly), steps)).Append(" / ").Append(Pct(set.Sum(f => f.Both), steps)).Append(" | ")
                    .Append(F((double)set.Sum(f => f.Entries) / n, "0.0")).Append(" a fight (").Append(Pct(set.Sum(f => f.EntriesStruck), set.Sum(f => f.Entries))).Append(") | ")
                    .Append(runs).Append(": ").Append(set.Sum(f => f.RunMetByStroke)).Append(" / ").Append(set.Sum(f => f.RunMetByGuard)).Append(" / ").Append(set.Sum(f => f.RunSteppedOff)).Append(" / ").Append(set.Sum(f => f.RunStoodStill)).Append(" |\n");
                if (at == scenes.Length) break;
                foreach (Fight f in set)
                {
                    rows.Append(f.Scene).Append('\t').Append(f.Seed).Append('\t').Append(f.Won).Append('\t').Append(F(f.Seconds)).Append('\t').Append(f.Strokes.Count).Append('\t').Append(f.Exchanges).Append('\t').Append(f.Lulls).Append('\n');
                    foreach (Stroke s in f.Strokes)
                    {
                        if (double.IsNaN(s.Contact) || s.Heavy) continue;
                        string key = f.Weapon[s.By] + " " + s.Mode;
                        if (!show.TryGetValue(key, out var entry)) show[key] = entry = (s.Mass, new List<double>(), new List<double>(), new List<double>());
                        entry.toContact.Add(s.Contact - s.Start);
                        if (!double.IsNaN(s.HandMoved) && s.HandMoved <= s.Contact) { entry.toMove.Add(s.HandMoved - s.Start); entry.seen.Add(s.Contact - s.HandMoved); }
                    }
                }
            }
            o.Append("\n## How long a blow shows before it meets anything, by weapon (the computer's strokes; s, medians)\n\n| weapon and stroke | kg | strokes | begun to met | begun to the hand 8 cm on its way | the hand on its way to met (what the other man has to read it) | under 0.20 s to read |\n|---|---|---|---|---|---|---|\n");
            foreach (var k in show.Where(e => e.Value.toContact.Count >= 8).OrderBy(e => e.Value.mass))
                o.Append("| ").Append(k.Key).Append(" | ").Append(F(k.Value.mass)).Append(" | ").Append(k.Value.toContact.Count).Append(" | ").Append(F(Median(k.Value.toContact))).Append(" | ").Append(F(Median(k.Value.toMove))).Append(" | ")
                    .Append(F(Median(k.Value.seen))).Append(" | ").Append(Pct(k.Value.seen.Count(v => v < 0.2), k.Value.seen.Count)).Append(" |\n");
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            string path = OutPath("duelfeel.md");
            File.WriteAllText(path, text);
            File.WriteAllText(path + ".tsv", rows.ToString());
        }

        // ---- the player's hand ---------------------------------------------------------------------------------------------------------------

        private static World Played(string scene, int seed, bool enemyStill, out ControlPlay play, out SimHost sim, out ControlOrders orders)
        {
            World world = BodyDumpBench.Started(scene, seed, out play, out sim);
            sim.Command.Player = 0;
            sim.Command.Autopilot = false;
            sim.Command.Stick = new SimStick { Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Throttle = 1 };
            sim.Command.StandStill = enemyStill ? "blue" : "";
            orders = sim.Orders.Orders;
            orders.Lock = (int)world.Fighters[1].Id;
            return world;
        }

        private static void Go(World world, ControlPlay play, SimHost sim, double seconds, Action each = null)
        {
            double until = world.Time + seconds;
            while (world.Time < until - 1e-9)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                each?.Invoke();
            }
        }

        private sealed class Press { public string Weapon, Line, Strength, Move, Outcome = "nothing"; public double Mass, Begun = double.NaN, Moved = double.NaN, Fast = double.NaN, Contact = double.NaN; }

        private static Press Pressed(string scene, int seed, string line, string strength)
        {
            World world = Played(scene, seed, true, out ControlPlay play, out SimHost sim, out ControlOrders orders);
            Fighter me = world.Fighters[0];
            Go(world, play, sim, 3.5);
            var press = new Press { Weapon = WeaponName(me), Mass = me.Weapon?.Spec.Mass ?? 0, Line = line, Strength = strength };
            if (me.State != FighterStates.Up) return press;
            double t0 = world.Time;
            int events = world.Events.Count;
            orders.Requests.Add(new ControlRequest { Line = line, Strength = strength, At = t0 });
            double[] hand0 = null, lastTip = null;
            Go(world, play, sim, 2.5, () =>
            {
                double now = world.Time - t0;
                Punch p = me.Punch;
                if (p != null && double.IsNaN(press.Begun)) { press.Begun = now - 1.0 / 60; press.Move = p.TypeValue; }
                int limb = (int)(p?.Limb ?? P.RHand);
                double[] hand = Rel(me, limb);
                hand0 ??= hand;
                if (double.IsNaN(press.Moved) && !double.IsNaN(press.Begun) && Math.Sqrt(Math.Pow(hand[0] - hand0[0], 2) + Math.Pow(hand[1] - hand0[1], 2) + Math.Pow(hand[2] - hand0[2], 2)) > 0.08) press.Moved = now;
                double[] tip = me.Weapon?.Tip ?? Fighters.Point(me.X, limb);
                if (lastTip != null && double.IsNaN(press.Fast) && !double.IsNaN(press.Begun) && Math.Sqrt(Math.Pow(tip[0] - lastTip[0], 2) + Math.Pow(tip[1] - lastTip[1], 2) + Math.Pow(tip[2] - lastTip[2], 2)) * 60 > 5) press.Fast = now;
                lastTip = new[] { tip[0], tip[1], tip[2] };
                for (; events < world.Events.Count; events++)
                {
                    SimEvent e = world.Events[events];
                    if (e.Attacker != me.Id || !double.IsNaN(press.Contact)) continue;
                    if (e.Kind == "landed" || Met(e.Kind)) { press.Contact = now; press.Outcome = e.Kind == "landed" ? "landed" : MetName(e); }
                }
            });
            return press;
        }

        /// <summary>A second button `after` s after the first: whether a second stroke came, and how long after the second button it began.</summary>
        private static (bool came, double after, double firstLength) PressedTwice(string scene, int seed, double gap)
        {
            World world = Played(scene, seed, true, out ControlPlay play, out SimHost sim, out ControlOrders orders);
            Fighter me = world.Fighters[0];
            Go(world, play, sim, 3.5);
            double t0 = world.Time;
            orders.Requests.Add(new ControlRequest { Line = "mid", Strength = "quick", At = t0 });
            double thrownAtFirst = double.NaN, second = double.NaN, firstEnd = double.NaN;
            bool asked = false;
            double begun = me.Stats.Thrown;
            Go(world, play, sim, 4, () =>
            {
                if (double.IsNaN(thrownAtFirst) && me.Stats.Thrown > begun) thrownAtFirst = me.Stats.Thrown;
                if (!double.IsNaN(thrownAtFirst) && double.IsNaN(firstEnd) && me.Punch == null) firstEnd = world.Time - t0;
                if (!asked && world.Time - t0 >= gap - 1e-9) { asked = true; orders.Requests.Add(new ControlRequest { Line = "mid", Strength = "quick", At = world.Time }); }
                if (asked && double.IsNaN(second) && !double.IsNaN(thrownAtFirst) && (me.Stats.Thrown > thrownAtFirst || me.Finisher != null || JsTruthy(me))) second = world.Time - t0 - gap;
            });
            return (!double.IsNaN(second), second, firstEnd);
        }

        private static bool JsTruthy(Fighter me) => !me.LowStrike.IsNullish;

        /// <summary>A guard held against the computer: every blow of his at me, landed or stopped. `late` s after his blow begins (negative: held all the time).</summary>
        private const double Person = 9, PersonDelay = 0.22, PersonHold = 0.25, PersonRest = 0.2;

        private static SortedDictionary<string, int> Guarded(string scene, int seed, double late, double seconds)
        {
            World world = Played(scene, seed, false, out ControlPlay play, out SimHost sim, out ControlOrders orders);
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            var met = new SortedDictionary<string, int>();
            int events = 0;
            double began = double.NaN, thrown = him.Stats.Thrown;
            if (late < 0) orders.Guard = true;
            string outcome = null;
            // (A shove at him, the computer's way at a guard held, is told apart: it is no blow to stop.)
            bool shove = false, feint = false;
            double pressAt = double.NaN, downAt = 0, letGo = double.NegativeInfinity, seenThrown = thrown;
            Punch pressFor = null;
            void Close() { if (!double.IsNaN(began)) Count(met, feint ? "shove or feint: a feint" : (shove ? "shove or feint: a shove, " : "") + (outcome ?? "met nothing")); began = double.NaN; outcome = null; }
            Go(world, play, sim, seconds, () =>
            {
                if (me.State != FighterStates.Up || him.State != FighterStates.Up) { if (late >= 0) orders.Guard = false; return; }
                if (him.Stats.Thrown > thrown) { Close(); thrown = him.Stats.Thrown; began = world.Time; shove = him.Punch?.Spec.Push == true; feint = him.AiFeint != null; }
                if (late >= Person)
                {
                    // A person's hand: he presses PersonDelay after he sees a stroke begin, whether it is still coming or not (he cannot know a
                    // feint), keeps the button down PersonHold and as long as that stroke lasts, and presses anew no sooner than PersonRest after letting go.
                    if (seenThrown < thrown && double.IsNaN(pressAt) && !orders.Guard) { seenThrown = thrown; pressAt = Math.Max(began + PersonDelay, letGo + PersonRest); pressFor = him.Punch; }
                    else if (seenThrown < thrown && (orders.Guard || !double.IsNaN(pressAt))) seenThrown = thrown;
                    if (!double.IsNaN(pressAt) && world.Time >= pressAt - 1e-9) { orders.Guard = true; downAt = world.Time; pressAt = double.NaN; }
                    else if (orders.Guard && world.Time - downAt >= PersonHold - 1e-9 && (him.Punch == null || !ReferenceEquals(him.Punch, pressFor))) { orders.Guard = false; letGo = world.Time; }
                }
                else if (late >= 0) orders.Guard = him.Punch != null && !double.IsNaN(began) && world.Time - began >= late - 1e-9;
                for (; events < world.Events.Count; events++)
                {
                    SimEvent e = world.Events[events];
                    if (e.Attacker != him.Id || double.IsNaN(began) || (outcome != null && outcome.StartsWith("landed", StringComparison.Ordinal))) continue;
                    // (Held: by how long the guard had been up when the blow came, and whether a block was still on him.)
                    string when = late < 0 ? (world.Time - (me.GuardSince ?? world.Time) <= 1 ? " (guard up under 1 s)" : " (guard up over 1 s)") + (me.Defence != null ? "" : ", no block left") : "";
                    if (e.Kind == "landed") outcome = "landed" + when;
                    else if (Met(e.Kind)) outcome ??= MetName(e) + when;
                }
            });
            Close();
            return met;
        }

        [Test, Timeout(14400000)]
        public void ThePlayersHandIsTimed()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "ronin:ronin,plate:plate,tosei:plate,mingEliteInfantry:ronin,mingGuandao:ronin,rodelero:ashigaruSpear,ashigaruSpear:rodelero,doppelsoeldner:odachi,halberdier:naginata,kanabo:plate,hidalgo:wokou,murmillo:thraex").Split(',');
            int seeds = Env("HACS_SEEDS", 6);
            int threads = Env("HACS_THREADS", 4);
            _ = BigBattleBench.HostData.Value;
            var o = new StringBuilder();
            // 1. The button to the blade and to the hit.
            var pressJobs = new List<(string scene, int seed, string line, string strength)>();
            foreach (string scene in scenes) for (int seed = 1; seed <= seeds; seed++) foreach (string line in new[] { "high", "mid", "low" }) foreach (string strength in new[] { "quick", "heavy" }) pressJobs.Add((scene, seed, line, strength));
            var presses = new Press[pressJobs.Count];
            Parallel.For(0, pressJobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, j => presses[j] = Pressed(pressJobs[j].scene, pressJobs[j].seed, pressJobs[j].line, pressJobs[j].strength));
            o.Append("## The button to the blade and to the hit (red played, locked on a man who stands still; s after the button, medians)\n\n| weapon | kg | strength | presses | a stroke began | to the stroke begun | to the hand 8 cm on its way | to the point at 5 m/s | to the hit | hit / met / nothing | moves |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var g in presses.GroupBy(p => (p.Weapon, p.Strength)).OrderBy(g => g.First().Mass).ThenBy(g => g.Key.Strength == "quick" ? 0 : 1))
            {
                var list = g.ToList();
                var moves = new SortedDictionary<string, int>();
                foreach (Press p in list) if (p.Move != null) Count(moves, p.Move);
                o.Append("| ").Append(g.Key.Weapon).Append(" | ").Append(F(list[0].Mass)).Append(" | ").Append(g.Key.Strength).Append(" | ").Append(list.Count).Append(" | ").Append(Pct(list.Count(p => !double.IsNaN(p.Begun)), list.Count)).Append(" | ")
                    .Append(F(Median(list.Where(p => !double.IsNaN(p.Begun)).Select(p => p.Begun).ToList()))).Append(" | ").Append(F(Median(list.Where(p => !double.IsNaN(p.Moved)).Select(p => p.Moved).ToList()))).Append(" | ")
                    .Append(F(Median(list.Where(p => !double.IsNaN(p.Fast)).Select(p => p.Fast).ToList()))).Append(" | ").Append(F(Median(list.Where(p => p.Outcome == "landed").Select(p => p.Contact).ToList()))).Append(" | ")
                    .Append(list.Count(p => p.Outcome == "landed")).Append(" / ").Append(list.Count(p => p.Outcome != "landed" && p.Outcome != "nothing")).Append(" / ").Append(list.Count(p => p.Outcome == "nothing")).Append(" | ").Append(Top(moves, 4)).Append(" |\n");
            }
            // 2. A button during a blow.
            double[] gaps = { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.2, 1.5 };
            var twiceJobs = new List<(string scene, int seed, int gap)>();
            foreach (string scene in scenes) for (int seed = 1; seed <= seeds; seed++) for (int k = 0; k < gaps.Length; k++) twiceJobs.Add((scene, seed, k));
            var twice = new (bool came, double after, double firstLength)[twiceJobs.Count];
            Parallel.For(0, twiceJobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, j => twice[j] = PressedTwice(twiceJobs[j].scene, twiceJobs[j].seed, gaps[twiceJobs[j].gap]));
            o.Append("\n## A second button during the first blow: the share of second buttons that brought a second stroke, by how long after the first it was pressed\n\n| red of | the first stroke's length s (median) |");
            foreach (double gap in gaps) o.Append(' ').Append(F(gap, "0.0")).Append(" s |");
            o.Append("\n|---|---|").Append(string.Concat(gaps.Select(_ => "---|"))).Append('\n');
            foreach (string scene in scenes.Concat(new[] { "ALL" }))
            {
                var mine = Enumerable.Range(0, twiceJobs.Count).Where(j => scene == "ALL" || twiceJobs[j].scene == scene).ToList();
                o.Append("| ").Append(scene).Append(" | ").Append(F(Median(mine.Select(j => twice[j].firstLength).Where(v => !double.IsNaN(v)).ToList()))).Append(" |");
                for (int k = 0; k < gaps.Length; k++)
                {
                    var at = mine.Where(j => twiceJobs[j].gap == k).ToList();
                    o.Append(' ').Append(Pct(at.Count(j => twice[j].came), at.Count)).Append(" (").Append(F(Median(at.Where(j => twice[j].came).Select(j => twice[j].after).ToList()))).Append(") |");
                }
                o.Append('\n');
            }
            // 3. The guard.
            double[] lates = { -1, 0, 0.1, 0.2, 0.3, Person };
            var guardJobs = new List<(string scene, int seed, int late)>();
            foreach (string scene in scenes) for (int seed = 1; seed <= seeds; seed++) for (int k = 0; k < lates.Length; k++) guardJobs.Add((scene, seed, k));
            var guards = new SortedDictionary<string, int>[guardJobs.Count];
            Parallel.For(0, guardJobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, j => guards[j] = Guarded(guardJobs[j].scene, guardJobs[j].seed, lates[guardJobs[j].late], 25));
            o.Append("\n## The guard: the computer's blows at red, who only guards (25 s a fight, or until one is off his feet): landed (and taken on an arm) of the blows that met anything\n\n| red:blue | held all the time | raised as his blow begins | 0.1 s after | 0.2 s after | 0.3 s after | a person (0.22 s after he sees a stroke begin, feint or not; down 0.25 s at least; anew 0.2 s after letting go) | what a held guard did |\n|---|---|---|---|---|---|---|---|\n");
            foreach (string scene in scenes.Concat(new[] { "ALL" }))
            {
                o.Append("| ").Append(scene).Append(" |");
                SortedDictionary<string, int> held = null;
                for (int k = 0; k < lates.Length; k++)
                {
                    var sum = new SortedDictionary<string, int>();
                    foreach (int j in Enumerable.Range(0, guardJobs.Count).Where(j => (scene == "ALL" || guardJobs[j].scene == scene) && guardJobs[j].late == k)) foreach (var e in guards[j]) Count(sum, e.Key, e.Value);
                    if (k == 0) held = sum;
                    int landed = sum.Where(e => e.Key.StartsWith("landed", StringComparison.Ordinal)).Sum(e => e.Value), arm = sum.Where(e => e.Key.StartsWith("on an arm", StringComparison.Ordinal)).Sum(e => e.Value);
                    int touched = sum.Where(e => e.Key != "met nothing" && !e.Key.StartsWith("shove", StringComparison.Ordinal)).Sum(e => e.Value);
                    o.Append(' ').Append(Pct(landed, touched)).Append(" + ").Append(Pct(arm, touched)).Append(" on an arm, of ").Append(touched);
                    int feints = sum.Where(e => e.Key.Contains("a feint")).Sum(e => e.Value), shoved = sum.Where(e => e.Key.Contains("a shove") || e.Key.StartsWith("shove:", StringComparison.Ordinal)).Sum(e => e.Value);
                    if (feints + shoved > 0) o.Append("; feints ").Append(feints).Append(", shoves ").Append(shoved);
                    o.Append(" |");
                }
                o.Append(' ').Append(Top(held, 12)).Append(" |\n");
            }
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            File.WriteAllText(OutPath("playerhand.md"), text);
        }

        // ---- the strips ----------------------------------------------------------------------------------------------------------------------

        /// <summary>The computer's shoves at a guard held, step by step: the shover's hands, the nearest of the other man to them, how he is moved.</summary>
        [Test, Timeout(3600000)]
        public void AShoveIsDumped()
        {
            string scene = Environment.GetEnvironmentVariable("HACS_SCENES") ?? "ronin:ronin";
            int seed = Env("HACS_SEED", 1), shoves = Env("HACS_SHOVES", 4);
            _ = BigBattleBench.HostData.Value;
            World world = Played(scene, seed, false, out ControlPlay play, out SimHost sim, out ControlOrders orders);
            sim.Command.Stick.Throttle = 0;
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            orders.Guard = true;
            var o = new StringBuilder();
            int events = 0, seen = 0;
            Punch shove = null;
            double until = 0;
            int particles = me.X.Length / 3;
            while (world.Time < 40 && seen <= shoves && me.State == FighterStates.Up && him.State == FighterStates.Up)
            {
                SimStep.StepSim(play, world, sim.Command, orders, null, sim.Hooks);
                if (him.Punch != null && him.Punch.Spec.Push == true && !ReferenceEquals(him.Punch, shove))
                {
                    shove = him.Punch;
                    seen++;
                    until = world.Time + 0.9;
                    o.AppendLine("SHOVE " + seen + " t " + F(world.Time) + " move " + shove.TypeValue + " limb " + shove.Spec.Limb + " path " + shove.Spec.Path + " windup " + F(shove.Spec.Windup ?? 0, "0.000") + " extendUntil " + F(shove.Spec.ExtendUntil ?? 0, "0.000") + " apart " + F(Apart(me, him)));
                }
                string evs = "";
                for (; events < world.Events.Count; events++) { SimEvent e = world.Events[events]; if (world.Time < until) evs += " " + e.Kind + "(" + e.Attacker + ">" + e.Fighter + ")"; }
                if (world.Time >= until) continue;
                double best = double.MaxValue; int bestHand = 0, bestPart = 0;
                foreach (int hand in new[] { P.LHand, P.RHand })
                    for (int k = 0; k < particles; k++)
                    {
                        double d = Math.Sqrt(Math.Pow(him.X[hand * 3] - me.X[k * 3], 2) + Math.Pow(him.X[hand * 3 + 1] - me.X[k * 3 + 1], 2) + Math.Pow(him.X[hand * 3 + 2] - me.X[k * 3 + 2], 2));
                        if (d < best) { best = d; bestHand = hand; bestPart = k; }
                    }
                double handSpeed = Math.Sqrt(Math.Pow(him.V[bestHand * 3], 2) + Math.Pow(him.V[bestHand * 3 + 1], 2) + Math.Pow(him.V[bestHand * 3 + 2], 2));
                double mySpeed = Math.Sqrt(Math.Pow(me.V[P.Pelvis * 3], 2) + Math.Pow(me.V[P.Pelvis * 3 + 2], 2));
                o.AppendLine(F(world.Time) + " T " + (him.Punch != null ? F(him.Punch.T, "0.000") : "-") + (ReferenceEquals(him.Punch, shove) ? "" : " (not the shove)") + " apart " + F(Apart(me, him)) + " hand" + bestHand + " to my part " + bestPart + " " + F(best)
                    + " hand m/s " + F(handSpeed) + " | me pelvis m/s " + F(mySpeed) + " move " + F(me.Move) + " guard " + (me.GuardHeld == true) + " defence " + (me.Defence?.Name ?? "-") + " | his move " + F(him.Move) + evs);
            }
            o.AppendLine("END t " + F(world.Time) + " shoves " + seen + " me " + me.State + " him " + him.State + " thrown " + him.Stats.Thrown + " walled " + (him.AiWalled != null) + " guardHeld " + (me.GuardHeld == true) + " apart " + F(Apart(me, him)));
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT") ?? "shove-dump.txt";
            File.WriteAllText(file, o.ToString());
            TestContext.Progress.WriteLine(o.ToString());
        }

        [Test, Timeout(3600000)]
        public void ADuelIsDumped()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "plate:tosei").Split(',');
            int seed = Env("HACS_SEED", 1);
            double most = Env("HACS_SECONDS", 40);
            int every = Env("HACS_EVERY", 3);
            _ = BigBattleBench.HostData.Value;
            foreach (string scene in scenes)
            {
                World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
                var o = new StringBuilder();
                int steps = 0, read = 0;
                double? decided = null;
                while (world.Time < most && (decided == null || world.Time < decided + 1.5))
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    BattleEnd.JudgeBattle(play.Ai, world);
                    if (world.Verdict != null && decided == null) decided = world.Time;
                    for (; read < world.Events.Count; read++)
                    {
                        SimEvent e = world.Events[read];
                        if (e.Kind == "landed" || Met(e.Kind) || e.Kind == "evade" || e.Kind == "clash")
                            o.Append("E ").Append(F(world.Time, "0.000")).Append(' ').Append(e.Kind).Append(' ').Append(e.Attacker?.ToString(CultureInfo.InvariantCulture) ?? "-").Append(' ').Append(e.Punch ?? "-").Append('\n');
                    }
                    if (steps++ % every != 0) continue;
                    o.Append("D ").Append(F(world.Time, "0.000"));
                    for (int i = 0; i < 2; i++)
                    {
                        Fighter man = world.Fighters[i];
                        o.Append(';').Append(man.State).Append(' ').Append(man.Punch?.TypeValue ?? "-").Append(' ').Append(man.Punch != null ? F(man.Punch.T) : "-").Append(' ').Append(man.Defence?.Name ?? "-").Append(' ').Append(F(man.Stamina)).Append(';');
                        for (int k = 0; k < P.Count * 3; k++) o.Append(k > 0 ? " " : "").Append(F(man.X[k], "0.000"));
                        o.Append(';');
                        Weapon w = man.Weapon;
                        if (w != null && w.Held && w.Tip != null && w.Dir != null)
                        {
                            int hand = (w.Main == "l" ? P.LHand : P.RHand) * 3;
                            o.Append(F(man.X[hand], "0.000")).Append(' ').Append(F(man.X[hand + 1], "0.000")).Append(' ').Append(F(man.X[hand + 2], "0.000")).Append(' ')
                                .Append(F(w.Tip[0], "0.000")).Append(' ').Append(F(w.Tip[1], "0.000")).Append(' ').Append(F(w.Tip[2], "0.000"));
                        }
                    }
                    o.Append('\n');
                }
                File.WriteAllText(OutPath("dump") + "." + scene.Replace(':', '-') + "." + seed + ".txt", o.ToString());
            }
        }
    }
}
