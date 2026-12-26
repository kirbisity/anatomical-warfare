using System;
using System.Collections.Concurrent;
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
    /// What each side's general does in a battle nobody plays: the orders standing over each side as they change, how each side's foot stands when the lines meet, when horse, foot and
    /// shot first close, who puts the horse out and from where, what the shot does once the foot are at it, how many never fight, and how it ends. One line a fight, tab-separated
    /// `key=value`, to HACS_BENCH_OUT; with HACS_TRACE a minute-by-minute account to HACS_BENCH_OUT + ".trace". HACS_BATTLES (comma-separated), HACS_SEEDS (10), HACS_FROM (1), HACS_THREADS (4).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class GeneralBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string ArmOf(Fighter man) => man.Mount != null ? "horse" : man.Weapon?.Spec.Ranged == true ? "shot" : "foot";

        private static bool Gone(Fighter man) => man.State == "out" || man.Fled == true;

        private static double X(Fighter man) => man.X[P.Pelvis * 3];

        private static double Z(Fighter man) => man.X[P.Pelvis * 3 + 2];

        private static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>The orders standing over a side, as one word: all/foot/shot/horse and whether its shot holds fire.</summary>
        private static string Standing(World world, string corner) =>
            CommandFns.StandingOrder(world, corner) + "/" + CommandFns.StandingOrder(world, corner, "foot") + "/" + CommandFns.StandingOrder(world, corner, "shot") + "/"
            + CommandFns.StandingOrder(world, corner, "horse") + (CommandFns.HoldingFire(world, corner) ? "/holdfire" : "");

        internal static SortedDictionary<string, double> Fought(string battle, int seed, out string words, double most, StringBuilder trace)
        {
            World world = battle.StartsWith("field", StringComparison.Ordinal) ? Field(int.Parse(battle.Substring(5), CultureInfo.InvariantCulture), 0, seed, out ControlPlay play, out SimHost sim)
                : battle.StartsWith("horse", StringComparison.Ordinal) ? Field(int.Parse(battle.Substring(5), CultureInfo.InvariantCulture), 8, seed, out play, out sim)
                : battle.StartsWith("shots", StringComparison.Ordinal) ? Field(int.Parse(battle.Substring(5), CultureInfo.InvariantCulture), -1, seed, out play, out sim)
                : BodyDumpBench.Started(battle, seed, out play, out sim);
            world.NoFieldGenerals = Environment.GetEnvironmentVariable("HACS_NO_GENERALS") != null;
            world.NoStandstill = Environment.GetEnvironmentVariable("HACS_NO_STANDSTILL") != null;
            string mends = Environment.GetEnvironmentVariable("HACS_ROUT_MENDS") ?? "";
            world.RoutNoLossWhileOnField = mends.Contains("a");
            world.RoutByShare = mends.Contains("b");
            world.RoutNerveByNearness = mends.Contains("c");
            var f = new SortedDictionary<string, double>(StringComparer.Ordinal);
            void Add(string key, double by = 1) => f[key] = (f.TryGetValue(key, out double was) ? was : 0) + by;
            double Get(string key) => f.TryGetValue(key, out double was) ? was : 0;
            int n = world.Fighters.Count, read = 0, steps = 0;
            string[] arm = world.Fighters.Select(ArmOf).ToArray(), side = world.Fighters.Select(m => m.Corner).ToArray();
            string[] weapon = world.Fighters.Select(m => m.Weapon?.Kind ?? "hands").ToArray();
            var gone = new bool[n];
            var broke = new bool[n];
            var struckBy = new int[n];
            var struckWith = new string[n];
            var struckFront = new bool[n];
            var met = Enumerable.Repeat(-1.0, n).ToArray();
            for (int i = 0; i < n; i++) { struckBy[i] = -1; Add(side[i] + " men"); Add(side[i] + " " + arm[i] + " men"); }
            var sides = new[] { "red", "blue" };
            var contactOf = new Dictionary<string, double> { ["red"] = -1, ["blue"] = -1 };
            var armMet = new Dictionary<string, double>();
            var standing = new Dictionary<string, string> { ["red"] = Standing(world, "red"), ["blue"] = Standing(world, "blue") };
            double contact = -1;
            string orders = "";
            trace?.Append("0:00 red ").Append(standing["red"]).Append(" | blue ").Append(standing["blue"]).Append(" | commanders ")
                .Append(world.Commanders == null ? "none" : string.Join(",", sides.Select(s => world.Commanders.TryGetValue(s, out double? id) && id != null ? s + "=" + id : s + "=nobody")))
                .Append(" | battleMode ").Append(world.BattleMode == true).Append(" | drill ")
                .Append(string.Join(",", sides.Select(s => world.Formations != null && world.Formations.TryGetValue(s, out Formation fm) && fm != null
                    ? s + "=" + (fm.Drill.Advance ? "advance" : "stand") + (fm.Drill.HoldFire == true ? "+holdfire" : "") + (fm.Drill.Square == true ? "+square" : "") + (fm.Drill.Squad == true ? "+squad" : "") + "(" + fm.Members.Length + ")" : s + "=none")))
                .Append(" | wings ").Append(world.Wings == null ? "none" : "release " + F(world.Wings.Release) + " by " + F(world.Wings.By) + " held " + world.Fighters.Count(m => m.Wing != null && m.Wing.Held)).Append('\n');
            const double every = 0.5;
            int stride = (int)Math.Round(every / SimStep.Step);
            while (world.Time < most && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                double now = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    int by = e.Attacker >= 0 && e.Attacker < n ? (int)e.Attacker.Value : -1, to = e.Defender >= 0 && e.Defender < n ? (int)e.Defender.Value : -1;
                    if ((e.Kind == "loosed" || e.Kind == "shot") && by >= 0 && (e.Kind == "loosed" || e.Effects?.Contains("pellet") != true))
                    {
                        f["longest quiet"] = Math.Max(Get("longest quiet"), now - Math.Max(Get("last blow at"), Get("last shot at")));
                        Add(side[by] + " shots " + (contactOf[side[by]] < 0 ? "before" : "after") + " contact");
                        f["last shot at"] = now;
                        if (world.StandWouldAt != null && !f.ContainsKey("shot after standstill at")) f["shot after standstill at"] = now;
                    }
                    // (The field's quiet: the last blow that did harm between the sides, the last shot loosed, and the longest the field lay quiet before its end.)
                    if (by >= 0 && to >= 0 && e.Harm > 0 && side[by] != side[to])
                    {
                        f["longest quiet"] = Math.Max(Get("longest quiet"), now - Math.Max(Get("last blow at"), Get("last shot at")));
                        f["last blow at"] = now;
                        if (world.StandWouldAt != null && !f.ContainsKey("blow after standstill at")) f["blow after standstill at"] = now;
                    }
                    if (by >= 0 && to >= 0 && e.Harm > 0)
                    {
                        if (side[by] == side[to]) { Add(side[by] + " wounds on own men"); Add(side[by] + " own wounds " + arm[by] + " " + e.Kind); continue; }
                        struckBy[to] = by;
                        struckWith[to] = e.Weapon ?? (e.Kind == "arrow" ? "arrow" : "hands");
                        Fighter killer = world.Fighters[by], struck = world.Fighters[to];
                        // (From his front: the man struck stood within the striker's forward quarter.)
                        double dx = X(struck) - X(killer), dz = Z(struck) - Z(killer), far = Math.Sqrt(dx * dx + dz * dz);
                        struckFront[to] = far > 1e-6 && (dx * Math.Cos(killer.Yaw) - dz * Math.Sin(killer.Yaw)) / far > 0.7;
                        Add(side[by] + " " + arm[by] + " wounds");
                    }
                    if (e.Kind == "finalCharge") { Add((e.Corner ?? "") + " last charge at", now); trace?.Append(Clock(now)).Append(' ').Append(e.Corner).Append(" LAST CHARGE\n"); }
                }
                // Who breaks, and how: never struck till then, and with no enemy on his feet within 3 m of him.
                for (int i = 0; i < n; i++)
                {
                    if (broke[i] || gone[i] || world.Fighters[i].Panicked != true) continue;
                    broke[i] = true;
                    Add(side[i] + " broke");
                    if (struckBy[i] < 0) Add(side[i] + " broke unstruck");
                    double nearest = double.PositiveInfinity;
                    foreach (Fighter other in world.Fighters)
                        if (other.Corner != side[i] && other.State == "up" && other.Fled != true)
                            nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(X(other) - X(world.Fighters[i]), 2) + Math.Pow(Z(other) - Z(world.Fighters[i]), 2)));
                    if (nearest > 3) Add(side[i] + " broke with no enemy within 3 m");
                    if (nearest > 3 && struckBy[i] < 0) Add(side[i] + " broke unstruck with no enemy within 3 m");
                    if (!f.ContainsKey(side[i] + " first broke at")) f[side[i] + " first broke at"] = now;
                }
                for (int i = 0; i < n; i++)
                    if (!gone[i] && Gone(world.Fighters[i]))
                    {
                        gone[i] = true;
                        Add(side[i] + " lost");
                        Add(side[i] + " " + arm[i] + " lost");
                        if (world.Fighters[i].Fled == true) { Add(side[i] + " fled"); continue; }
                        if (struckBy[i] < 0) continue;
                        int k = struckBy[i];
                        Add(side[i] + " " + arm[i] + " put out by " + arm[k]);
                        if (arm[i] == "horse")
                        {
                            bool pike = weapon[k].IndexOf("pike", StringComparison.OrdinalIgnoreCase) >= 0 || weapon[k].IndexOf("spear", StringComparison.OrdinalIgnoreCase) >= 0
                                || weapon[k].IndexOf("yari", StringComparison.OrdinalIgnoreCase) >= 0 || weapon[k].IndexOf("halberd", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (arm[k] == "foot" && pike) { Add(side[i] + " horse lost to pikes"); if (struckFront[i]) Add(side[i] + " horse lost to pikes head on"); }
                            Add("horse put out with " + (arm[k] == "foot" ? weapon[k] : arm[k]));
                        }
                        if (arm[i] == "shot" && arm[k] != "shot") Add(side[i] + " shot lost hand to hand");
                    }
                foreach (string s in sides)
                {
                    string stands = Standing(world, s);
                    if (stands == standing[s]) continue;
                    standing[s] = stands;
                    Add(s + " orders");
                    orders += (orders.Length > 0 ? ";" : "") + Clock(now) + " " + s + " " + stands;
                    trace?.Append(Clock(now)).Append(' ').Append(s).Append(" ORDER ").Append(stands).Append('\n');
                }
                if (steps++ % stride != 0) continue;
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (gone[i] || man.State == "out") continue;
                    double near = 1e9, mx = X(man), mz = Z(man);
                    for (int j = 0; j < n; j++)
                    {
                        if (side[j] == side[i] || gone[j] || world.Fighters[j].State == "out") continue;
                        double dx = X(world.Fighters[j]) - mx, dz = Z(world.Fighters[j]) - mz;
                        near = Math.Min(near, dx * dx + dz * dz);
                    }
                    if (near >= 9 || met[i] >= 0) continue;
                    met[i] = now;
                    if (contact < 0) contact = now;
                    if (!armMet.ContainsKey(side[i] + " " + arm[i])) armMet[side[i] + " " + arm[i]] = now;
                    if (contactOf[side[i]] >= 0 || arm[i] != "foot") continue;
                    // The side's foot meet the enemy: how its foot stand at that moment, front to back along the field and across it, and how winded.
                    contactOf[side[i]] = now;
                    Fighter[] foot = Enumerable.Range(0, n).Where(j => side[j] == side[i] && arm[j] == "foot" && !gone[j]).Select(j => world.Fighters[j]).ToArray();
                    double[] xs = foot.Select(X).OrderBy(x => x).ToArray(), zs = foot.Select(Z).OrderBy(z => z).ToArray();
                    f[side[i] + " foot depth at contact"] = xs[(int)(0.9 * (xs.Length - 1))] - xs[(int)(0.1 * (xs.Length - 1))];
                    f[side[i] + " foot width at contact"] = zs[(int)(0.9 * (zs.Length - 1))] - zs[(int)(0.1 * (zs.Length - 1))];
                    f[side[i] + " foot wind at contact"] = 100 * foot.Average(m => m.Stamina);
                    f[side[i] + " foot pace at contact"] = foot.Average(m => Math.Sqrt(m.RootVelocity[0] * m.RootVelocity[0] + m.RootVelocity[1] * m.RootVelocity[1]));
                }
                if (trace != null && steps % (Env("HACS_TRACE_EVERY", 30) * 60) == 1)
                {
                    trace.Append(Clock(now));
                    foreach (string key in Enumerable.Range(0, n).Select(i => side[i] + " " + arm[i]).Distinct().OrderBy(k => k, StringComparer.Ordinal))
                    {
                        int[] ids = Enumerable.Range(0, n).Where(i => side[i] + " " + arm[i] == key && !gone[i]).ToArray();
                        if (ids.Length == 0) { trace.Append(" | ").Append(key).Append(" none"); continue; }
                        double[] xs = ids.Select(i => X(world.Fighters[i])).OrderBy(x => x).ToArray();
                        double[] zs = ids.Select(i => Z(world.Fighters[i])).OrderBy(x => x).ToArray();
                        trace.Append(" | ").Append(key).Append(' ').Append(ids.Length).Append(" met").Append(ids.Count(i => met[i] >= 0)).Append(" brk").Append(ids.Count(i => world.Fighters[i].Panicked == true))
                            .Append(" x").Append(F(xs[0])).Append('/').Append(F(xs[xs.Length / 2])).Append('/').Append(F(xs[xs.Length - 1]))
                            .Append(" z").Append(F(zs[0])).Append('/').Append(F(zs[zs.Length - 1]))
                            .Append(" wind").Append(F(100 * ids.Average(i => world.Fighters[i].Stamina)));
                    }
                    // Each side's general: whether it has one, what he counts (the enemy standing unbroken, his own who hear him, how near the nearest), and his mind.
                    foreach (string s in sides)
                    {
                        List<Fighter> line = CommandFns.EnemyLine(world, s);
                        int theirs = line.Count(m => m.Panicked != true && m.Yielded == null), own = 0, crawl = 0;
                        double nearest = double.PositiveInfinity;
                        foreach (Fighter man in world.Fighters)
                        {
                            if (man.Corner != s) continue;
                            if (man.Crawling == true && man.Fled != true && man.State != "out") crawl++;
                            if (!CommandFns.InStateToHear(man)) continue;
                            own++;
                            foreach (Fighter foe in line) if (foe.Panicked != true && foe.Yielded == null) nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(X(foe) - X(man), 2) + Math.Pow(Z(foe) - Z(man), 2)));
                        }
                        FieldGeneral mind = world.FieldGenerals != null && world.FieldGenerals.TryGetValue(s, out FieldGeneral kept) ? kept : null;
                        bool led = world.Commanders != null && world.Commanders.TryGetValue(s, out double? who) && who != null;
                        if (s == "red") trace.Append(" || quiet ").Append(F(now - Math.Max(Get("last blow at"), Get("last shot at")))).Append("s");
                        trace.Append(" || ").Append(s).Append(led ? " general" : " NO GENERAL").Append(" own").Append(own).Append(" crawling").Append(crawl).Append(" theirs").Append(theirs).Append(" of").Append(mind?.Theirs ?? -1)
                            .Append(" nearest").Append(F(nearest)).Append(" stance ").Append(mind?.Stance ?? "-").Append(" stoodFor ").Append(world.StandSince != null ? F(now - world.StandSince.Value) : "-").Append(" pending ").Append(world.VerdictPending != null ? world.VerdictPending.Loser + " beaten" : "-");
                    }
                    trace.Append('\n');
                }
            }
            foreach (string s in sides)
            {
                int[] men = Enumerable.Range(0, n).Where(i => side[i] == s).ToArray();
                double first = contactOf[s] >= 0 ? contactOf[s] : contact;
                f[s + " foot contact"] = contactOf[s];
                // Of the side's men, how many had closed with an enemy within half a minute of its foot meeting him, and how many never did at all.
                f[s + " share met in 30s"] = first < 0 ? 0 : men.Count(i => met[i] >= 0 && met[i] <= first + 30) / (double)men.Length;
                f[s + " share never met"] = men.Count(i => met[i] < 0) / (double)men.Length;
                foreach (string a in new[] { "foot", "shot", "horse" }) f[s + " " + a + " first met"] = armMet.TryGetValue(s + " " + a, out double at) ? at : -1;
                f[s + " shots left"] = men.Where(i => !gone[i]).Sum(i => world.Fighters[i].Rounds ?? 0);
            }
            f["contact"] = contact;
            f["ends"] = world.Time;
            f["standstill would be at"] = world.StandWouldAt ?? -1;
            foreach (string s in sides) f[s + " still fighting"] = world.Fighters.Count(man => man.Corner == s && AiFns.StillFighting(man));
            words = "won=" + (world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw") + "\thow=" + (world.Verdict?.How ?? "none") + "\torders=" + (orders.Length > 0 ? orders : "none");
            trace?.Append(Clock(world.Time)).Append(" END ").Append(words.Replace('\t', ' ')).Append(" | red lost ").Append(Get("red lost")).Append('/').Append(Get("red men")).Append(" fled ").Append(Get("red fled"))
                .Append(" | blue lost ").Append(Get("blue lost")).Append('/').Append(Get("blue men")).Append(" fled ").Append(Get("blue fled")).Append('\n');
            return f;
        }

        private static readonly string[] RedUnits = { "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "lords.foot.spear", "commons.rebel.bow", "england.archer.shortSword" };
        private static readonly string[] BlueUnits = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };
        /// <summary>Blue with two shooters in three (riders -1, "shots150"): the side that has clearly the more shot.</summary>
        private static readonly string[] ShotUnits = { "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.yari", "east.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata" };

        /// <summary>A custom battle on the open field, `men` in all: each side three ranks deep, its front rank 22 m from the middle (BigBattleBench's custom file has them 8 m apart: met before anybody can command).</summary>
        private static World Field(int men, int riders, int seed, out ControlPlay play, out SimHost sim)
        {
            var o = new StringBuilder("{\"version\":1,\"map\":\"field\",\"weather\":null,\"factions\":{\"red\":\"england\",\"blue\":\"japanese\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{");
            for (int s = 0; s < 2; s++)
            {
                int perSide = men / 2, perRow = (perSide + 2) / 3, dir = s == 0 ? -1 : 1;
                o.Append(s == 0 ? "\"red\":{\"men\":[" : ",\"blue\":{\"men\":[");
                for (int i = 0; i < perSide; i++)
                {
                    double x = dir * (22 + (i / perRow) * 1.8), z = (i % perRow - (perRow - 1) / 2.0) * 1.5;
                    // (The last `riders` of the side are horse, half beyond each end of its line.)
                    int rider = riders > 0 ? i - (perSide - riders) : -1;
                    if (rider >= 0) { x = dir * 24; z = (rider % 2 == 0 ? 1 : -1) * ((perRow - 1) / 2.0 * 1.5 + 4 + (rider / 2) * 2.2); }
                    o.Append(i > 0 ? "," : "").Append("{\"unit\":\"").Append(i == 0 ? (s == 0 ? "plate@england" : "nanban") : rider >= 0 ? (s == 0 ? "lords.knight.longsword" : "west.horse.yari") : (s == 0 ? RedUnits : riders < 0 ? ShotUnits : BlueUnits)[i % 6]).Append("\",\"at\":[")
                        .Append(x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',').Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(']').Append(i == 0 ? ",\"leads\":true}" : "}");
                }
                o.Append("]}");
            }
            o.Append("},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}");
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + o + "},\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start of the field");
            sim = host.Host;
            play = BigBattleBench.HostData.Value.Play.Fresh();
            return host.World;
        }

        private static string Clock(double seconds) => ((int)(seconds / 60)).ToString(CultureInfo.InvariantCulture) + ":" + ((int)(seconds % 60)).ToString("00", CultureInfo.InvariantCulture);

        [Test, Timeout(14400000)]
        public void WhatTheGeneralsDo()
        {
            string asked = Environment.GetEnvironmentVariable("HACS_BATTLES");
            string[] battles = string.IsNullOrEmpty(asked) ? new[] { "cerignola", "pavia", "agincourt", "sekigahara", "qiJiguang", "custom150", "field150", "horse150", "shots150" } : asked.Split(',');
            int seeds = Env("HACS_SEEDS", 10), from = Env("HACS_FROM", 1);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            // (HACS_FIGHTS: these fights alone, `battle:seed` comma-separated.)
            string fights = Environment.GetEnvironmentVariable("HACS_FIGHTS");
            if (!string.IsNullOrEmpty(fights)) jobs = fights.Split(',').Select(one => (one.Split(':')[0], int.Parse(one.Split(':')[1], CultureInfo.InvariantCulture))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, job =>
            {
                string line;
                try
                {
                    StringBuilder trace = Environment.GetEnvironmentVariable("HACS_TRACE") == null ? null : new StringBuilder("### " + job.Battle + " " + job.Seed + "\n");
                    SortedDictionary<string, double> f = Fought(job.Battle, job.Seed, out string words, 900, trace);
                    if (trace != null) lock (writing) File.AppendAllText(path + ".trace", trace.ToString());
                    line = "battle=" + job.Battle + "\tseed=" + job.Seed + "\t" + words + "\t" + string.Join("\t", f.Select(p => p.Key + "=" + p.Value.ToString("0.###", CultureInfo.InvariantCulture)));
                }
                catch (Exception e) { line = "battle=" + job.Battle + "\tseed=" + job.Seed + "\terror=" + e.GetType().Name + " " + e.Message.Split('\n')[0]; }
                lock (writing)
                {
                    if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line + "\n");
                    else TestContext.Progress.WriteLine(line);
                }
            });
        }
    }
}
