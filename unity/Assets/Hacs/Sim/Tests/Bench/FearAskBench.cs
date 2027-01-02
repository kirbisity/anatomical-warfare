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
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// The men asked why they ran: for the first HACS_FIRST (10) who break in each of HACS_BATTLES for HACS_SEEDS (4) seeds, what made up each one's fear second by second for
    /// the ten seconds before, piece by piece as AiFns.FearTarget adds them, and where he stood. Reads only; a line a second a man to HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class FearAskBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static string N(double v) => double.IsInfinity(v) || double.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
        private static double X(Fighter m) => m.X[Hacs.Sim.P.Pelvis * 3];
        private static double Z(Fighter m) => m.X[Hacs.Sim.P.Pelvis * 3 + 2];
        private static bool InIt(Fighter m) => m.State != "out" && m.Fled != true && m.Yielded == null;

        /// <summary>One man's fear at this moment, in its pieces (FearTarget's sum before its multipliers, the multipliers' product, and what he sees).</summary>
        private static string Pieces(AiData d, World world, Fighter man)
        {
            AiPanic spec = d.Ai.Ai.Panic;
            Fighter foe = null;
            double apart = double.PositiveInfinity;
            foreach (Fighter other in world.Fighters)
            {
                if (other.Corner == man.Corner || other.State != "up" || other.Fled == true || other.Yielded != null) continue;
                double far = Math.Sqrt(Math.Pow(X(other) - X(man), 2) + Math.Pow(Z(other) - Z(man), 2));
                if (far < apart) { apart = far; foe = other; }
            }
            double nerve = foe != null ? AiFns.Confidence(d, man, foe, world) : 0;
            double outmatched = foe != null ? AiFns.Outmatched(d, man, nerve, foe) : 0, dread = foe != null ? AiFns.WeaponDread(d, man, foe) : 0;
            double hurt = AiFns.HurtShare(d, world.Tables, man);
            Leader leader = null;
            if (world.Leaders != null) world.Leaders.TryGetValue(man.Corner, out leader);
            double standard = leader != null && leader.Shaken ? spec.StandardDown : 0;
            double arms = AiFns.BrokenArms(world.Tables, man) * spec.BrokenArm;
            double[] terms = man.FieldFear?.Terms;
            AiRout rout = d.Ai.Ai.Rout;
            Side side = world.Sides != null && world.Sides.TryGetValue(man.Corner, out Side s) ? s : null;
            double losses = side == null ? 0 : rout.Losses * Math.Max(0, Math.Min(1, (side.Lost - rout.LossesFrom) / (rout.LossesFull - rout.LossesFrom)));
            double shock = side == null ? 0 : d.Ai.Ai.Morale.Shock * Math.Min(1, side.Shock / d.Ai.Ai.Morale.ShockFull);
            double runners = AiFns.RunnersSeen(d, world, man);
            double contagion = Math.Min(rout.ContagionMost, rout.Contagion * runners);
            double blows = Math.Min(1, (man.AiFelt?.Count ?? 0) / spec.Proven);
            double mismatch = Math.Min(1, outmatched + dread) * (spec.UnprovenMismatch + (1 - spec.UnprovenMismatch) * blows);
            AiAdrenaline adrenaline = d.Ai.Ai.Adrenaline;
            double rush = adrenaline.Nerve + (adrenaline.NerveOutmatched - adrenaline.Nerve) * mismatch;
            double ranks = man.Slot != null && world.Formations != null && man.Formation != null && world.Formations.ContainsKey(man.Formation) ? spec.Drilled : 1;
            double discipline = 1 - d.Ai.Ai.Morale.Discipline * AiFns.DisciplineOf(world, man);
            double times = spec.Felt * (1 + spec.Mismatch * mismatch) * (1 - man.Body.Gear.Courage) * (1 - rush * (man.Adrenaline ?? 0)) * ranks * discipline;
            int friends = 0, ownOut = 0, ownBroken = 0, own = 0;
            foreach (Fighter other in world.Fighters)
            {
                if (other.Corner != man.Corner || other == man) continue;
                own++;
                if (!InIt(other) || other.State != "up" || other.Crawling == true) { ownOut++; continue; }
                if (other.Panicked == true) { ownBroken++; continue; }
                if (Math.Sqrt(Math.Pow(X(other) - X(man), 2) + Math.Pow(Z(other) - Z(man), 2)) <= d.Ai.Ai.Morale.Near) friends++;
            }
            var o = new StringBuilder();
            o.Append("fear ").Append(N(man.Fear ?? 0)).Append(" | outmatched ").Append(N(spec.Outmatched * outmatched)).Append(" weapon ").Append(N(spec.Armed * dread)).Append(" hurt ").Append(N(spec.Hurt * hurt))
                .Append(" arms ").Append(N(arms)).Append(" standard ").Append(N(standard));
            string[] names = { "side", "company", "standing", "exchange", "general", "charge", "volley" };
            for (int k = 0; k < 7; k++) o.Append(' ').Append(names[k]).Append(' ').Append(terms == null ? "-" : N(terms[k]));
            o.Append(" | side: losses ").Append(N(losses)).Append(" shock ").Append(N(shock)).Append(" runners ").Append(N(contagion))
                .Append(" | times ").Append(N(times)).Append(" courage ").Append(N(man.Body.Gear.Courage)).Append(" ranks ").Append(N(ranks)).Append(" mismatch ").Append(N(mismatch))
                .Append(" | sees: foe ").Append(N(apart)).Append(" m, nerve ").Append(N(nerve)).Append(", friends near ").Append(friends).Append(", runners near ").Append(N(runners))
                .Append(", own down or gone ").Append(ownOut).Append('/').Append(own).Append(", own broken ").Append(ownBroken).Append(", side lost ").Append(N(side?.Lost ?? 0))
                .Append(", blows felt ").Append(man.AiFelt?.Count ?? 0).Append(", stamina ").Append(N(man.Stamina));
            return o.ToString();
        }

        /// <summary>Where he stands in his side: front, middle or rear by how near the enemy's middle he is among his own, and whether on a flank.</summary>
        private static string Place(World world, Fighter man)
        {
            double ox = 0, oz = 0, ex = 0, ez = 0;
            int on = 0, en = 0;
            foreach (Fighter m in world.Fighters)
            {
                if (!InIt(m)) continue;
                if (m.Corner == man.Corner) { ox += X(m); oz += Z(m); on++; } else { ex += X(m); ez += Z(m); en++; }
            }
            if (on == 0 || en == 0) return "alone";
            ox /= on; oz /= on; ex /= en; ez /= en;
            double ax = ex - ox, az = ez - oz, len = Math.Sqrt(ax * ax + az * az);
            if (len < 1e-6) return "mixed";
            ax /= len; az /= len;
            double Depth(Fighter m) => (X(m) - ox) * ax + (Z(m) - oz) * az;
            double Across(Fighter m) => -(X(m) - ox) * az + (Z(m) - oz) * ax;
            int ahead = 0, left = 0, all = 0;
            foreach (Fighter m in world.Fighters)
            {
                if (m.Corner != man.Corner || m == man || !InIt(m)) continue;
                all++;
                if (Depth(m) > Depth(man)) ahead++;
                if (Across(m) < Across(man)) left++;
            }
            if (all == 0) return "alone";
            double depth = ahead / (double)all, across = left / (double)all;
            return (depth < 1.0 / 3 ? "front" : depth > 2.0 / 3 ? "rear" : "middle") + (across < 0.15 || across > 0.85 ? "+flank" : "") + " (" + ahead + " of " + all + " ahead)";
        }

        private static string Asked(string battle, int seed, int first)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"battle\",\"key\":\"" + battle + "\"},\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            if (errors.Count > 0) return "ERROR " + battle + " " + seed + " " + errors[0] + "\n";
            SimHost sim = host.Host;
            ControlPlay play = BigBattleBench.HostData.Value.Play.Fresh();
            AiData d = play.Ai;
            World world = host.World;
            int n = world.Fighters.Count, read = 0, asked = 0;
            var kept = new List<string>[n];
            var broke = new bool[n];
            for (int i = 0; i < n; i++) kept[i] = new List<string>();
            double next = 0;
            var o = new StringBuilder();
            o.Append("FIGHT ").Append(battle).Append(' ').Append(seed).Append(" men red ").Append(world.Fighters.Count(m => m.Corner == "red")).Append(" blue ").Append(world.Fighters.Count(m => m.Corner == "blue")).Append('\n');
            while (world.Time < 900 && world.Verdict == null && asked < first)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if ((e.Kind != "panic" && e.Kind != "yield") || e.Fighter == null || e.Fighter < 0 || e.Fighter >= n) continue;
                    int i = (int)e.Fighter.Value;
                    if (broke[i] || asked >= first) continue;
                    broke[i] = true;
                    asked++;
                    Fighter man = world.Fighters[i];
                    string why = e.Kind == "yield" ? "yields" : (man.Fear ?? 0) > d.Ai.Ai.Panic.BreakAt ? "fear" : "follows";
                    o.Append("BREAK ").Append(battle).Append(' ').Append(seed).Append(" #").Append(asked).Append(" t ").Append(N(world.Time)).Append(" contact ").Append(world.ContactAt == null ? "-" : N(world.ContactAt.Value))
                        .Append(' ').Append(man.Corner).Append(" man ").Append(i).Append(' ').Append(man.Weapon?.Kind ?? "hands").Append(man.Mount != null ? " mounted" : "").Append(" | ").Append(why)
                        .Append(" | ").Append(Place(world, man)).Append('\n');
                    foreach (string line in kept[i]) o.Append("  ").Append(line).Append('\n');
                    o.Append("  t ").Append(N(world.Time)).Append(" NOW ").Append(Pieces(d, world, man)).Append('\n');
                }
                if (world.Time < next) continue;
                next = world.Time + 1;
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (broke[i] || !InIt(man) || man.Panicked == true) continue;
                    kept[i].Add("t " + N(world.Time) + " " + Pieces(d, world, man));
                    if (kept[i].Count > 10) kept[i].RemoveAt(0);
                }
            }
            return o.ToString();
        }

        [Test]
        public void WhyTheFirstMenRan()
        {
            string[] battles = (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "qiJiguang,cerignola,agincourt,byeokjegwan,nagashino,sekigahara").Split(',');
            int seeds = Env("HACS_SEEDS", 4), from = Env("HACS_FROM", 1), first = Env("HACS_FIRST", 10);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 3) }, job =>
            {
                string text;
                try { text = Asked(job.Battle, job.Seed, first); }
                catch (Exception e) { text = "ERROR " + job.Battle + " " + job.Seed + " " + e.GetType().Name + ": " + e.Message.Replace('\n', ' ') + "\n"; }
                lock (writing)
                {
                    TestContext.Progress.WriteLine(text.Split('\n')[0]);
                    if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text);
                }
            });
        }
    }
}
