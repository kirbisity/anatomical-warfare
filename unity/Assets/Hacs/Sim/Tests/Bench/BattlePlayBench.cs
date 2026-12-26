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
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// How the battles of the menu play when nobody is played: when the lines meet, how it goes on, who stands idle, what each arm does and how it ends. One line of figures a fight, tab-separated
    /// `key=value`, to HACS_BENCH_OUT. HACS_BATTLES (comma-separated keys; none: all of them), HACS_SEEDS (10), HACS_FROM (1), HACS_THREADS (6).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class BattlePlayBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        /// <summary>A man's arm as he came: on horse, with something to shoot, on foot.</summary>
        private static string ArmOf(Fighter man) => man.Mount != null ? (man.Weapon?.Spec.Ranged == true ? "horseShot" : "horse") : man.Weapon?.Spec.Ranged == true ? "shot" : "foot";

        private static bool Gone(Fighter man) => man.State == "out" || man.Fled == true;

        /// <summary>One fight watched to its verdict: its figures by name.</summary>
        internal static SortedDictionary<string, double> Fought(string battle, int seed, out string words, double most = 650, StringBuilder trace = null)
        {
            World world = BodyDumpBench.Started(battle, seed, out ControlPlay play, out SimHost sim);
            var f = new SortedDictionary<string, double>(StringComparer.Ordinal);
            void Add(string key, double by = 1) => f[key] = (f.TryGetValue(key, out double was) ? was : 0) + by;
            int n = world.Fighters.Count, read = 0, steps = 0;
            string[] arm = world.Fighters.Select(ArmOf).ToArray(), side = world.Fighters.Select(m => m.Corner).ToArray();
            var gone = new bool[n];
            var wrestled = new HashSet<int>();
            var down = new bool[n];
            var struckBy = new double?[n];
            var struckWith = new string[n];
            var busyAt = Enumerable.Repeat(-1e9, n).ToArray();
            var still = new double[n];
            var longest = new double[n];
            for (int i = 0; i < n; i++) { Add(side[i] + " men"); Add(side[i] + " " + arm[i] + " men"); }
            double contact = -1, firstShot = -1, firstHarm = -1, firstGone = -1, half = -1, lastHarm = 0, quiet = 0, quiets = 0, decided = -1;
            const double every = 0.5;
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
                    if (e.Kind == "loosed" || e.Kind == "shot")
                    {
                        if (firstShot < 0) firstShot = now;
                        if (by >= 0) { busyAt[by] = now; if (e.Kind == "loosed" || e.Effects?.Contains("pellet") != true) Add(side[by] + " shots"); }
                    }
                    if (by >= 0 && to >= 0 && side[by] != side[to] && e.Harm > 0)
                    {
                        if (firstHarm < 0) firstHarm = now;
                        if (contact >= 0 && now - lastHarm > 10) { quiets++; quiet += now - Math.Max(lastHarm, contact); double q = f.TryGetValue("longest quiet", out double w) ? w : 0; f["longest quiet"] = Math.Max(q, now - Math.Max(lastHarm, contact)); }
                        lastHarm = now;
                        struckBy[to] = by;
                        struckWith[to] = e.Weapon ?? (e.Kind == "arrow" ? "arrow" : "hands");
                        busyAt[by] = now;
                        Add(side[by] + " " + arm[by] + " wounds");
                        if (contact < 0) Add(side[by] + " wounds before contact");
                    }
                    else if (by >= 0 && (e.Kind == "landed" || e.Kind == "blocked" || e.Kind == "parry" || e.Kind == "clash")) busyAt[by] = now;
                    // (Who lets his weapon fall to wrestle, and has none in his hands at the end, or when he goes out.)
                    if (e.Kind == "grips" && e.Fighter.HasValue && wrestled.Add((int)e.Fighter.Value)) Add(side[(int)e.Fighter.Value] + " " + arm[(int)e.Fighter.Value] + " went to grips");
                    if (e.Kind == "takedown" || e.Kind == "throw") Add("throws and takedowns");
                    if (e.Kind == "fled" && e.Fighter.HasValue) Add(side[(int)e.Fighter.Value] + " fled");
                    if (e.Kind == "yield" && e.Fighter.HasValue) Add(side[(int)e.Fighter.Value] + " yielded");
                    if (e.Kind == "panic" && e.Fighter.HasValue) Add(side[(int)e.Fighter.Value] + " broke");
                    if (e.Kind == "charge") Add("charges");
                    if (e.Kind == "finalCharge") Add((e.Corner ?? "") + " last charge");
                }
                // (How often a man goes to the ground: a duel's figure above all.)
                for (int i = 0; i < n; i++)
                {
                    bool lies = world.Fighters[i].State == "down";
                    if (lies && !down[i]) Add(side[i] + " went down");
                    down[i] = lies;
                }
                for (int i = 0; i < n; i++)
                    if (!gone[i] && Gone(world.Fighters[i]))
                    {
                        gone[i] = true;
                        if (firstGone < 0) firstGone = now;
                        Add(side[i] + " lost");
                        Add(side[i] + " " + arm[i] + " lost");
                        if (contact < 0) Add(side[i] + " lost before contact");
                        if (world.Fighters[i].Fled != true)
                        {
                            string who = struckBy[i].HasValue ? side[(int)struckBy[i].Value] + " " + arm[(int)struckBy[i].Value] : "nobody";
                            Add("put out by " + who);
                            Add("put out with " + (struckWith[i] ?? "nothing"));
                        }
                        if (half < 0 && (f.TryGetValue(side[i] + " lost", out double lost) ? lost : 0) >= f[side[i] + " men"] / 2) half = now;
                    }
                if (decided < 0 && world.VerdictPending != null) decided = now;
                if (steps++ % (int)Math.Round(every / SimStep.Step) != 0) continue;
                // (A line every five seconds: each side's arms, how many are up, broken, down, where along the field they are, how fast, and how much wind they have.)
                if (trace != null && steps % 300 == 1)
                {
                    trace.Append(now.ToString("0", CultureInfo.InvariantCulture)).Append("s ");
                    foreach (string key in Enumerable.Range(0, n).Select(i => side[i] + " " + arm[i]).Distinct().OrderBy(k => k, StringComparer.Ordinal))
                    {
                        Fighter[] men = Enumerable.Range(0, n).Where(i => side[i] + " " + arm[i] == key && !gone[i]).Select(i => world.Fighters[i]).ToArray();
                        if (men.Length == 0) continue;
                        double[] xs = men.Select(m => m.X[P.Pelvis * 3]).OrderBy(x => x).ToArray();
                        trace.Append("| ").Append(key).Append(' ').Append(men.Length).Append(" up").Append(men.Count(m => m.State == "up")).Append(" brk").Append(men.Count(m => m.Panicked == true))
                            .Append(" x").Append(xs[0].ToString("0")).Append('/').Append(xs[xs.Length / 2].ToString("0")).Append('/').Append(xs[xs.Length - 1].ToString("0"))
                            .Append(" wind").Append((100 * men.Average(m => m.Stamina)).ToString("0")).Append(" fear").Append((100 * men.Average(m => m.Fear ?? 0)).ToString("0"));
                    }
                    trace.Append('\n');
                }
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (gone[i] || man.State != "up" || man.Crawling == true || man.Yielded != null) { still[i] = 0; continue; }
                    double near = 1e9, mx = man.X[P.Pelvis * 3], mz = man.X[P.Pelvis * 3 + 2];
                    for (int j = 0; j < n; j++)
                    {
                        if (side[j] == side[i] || gone[j] || world.Fighters[j].State == "out") continue;
                        double dx = world.Fighters[j].X[P.Pelvis * 3] - mx, dz = world.Fighters[j].X[P.Pelvis * 3 + 2] - mz;
                        near = Math.Min(near, dx * dx + dz * dz);
                    }
                    near = Math.Sqrt(near);
                    if (near < 3 && contact < 0) contact = now;
                    double pace = man.Mount != null ? Math.Abs(man.Mount.Speed) : Math.Sqrt(man.RootVelocity[0] * man.RootVelocity[0] + man.RootVelocity[1] * man.RootVelocity[1]);
                    if (man.Punch != null || man.Reloading == true) busyAt[i] = now;
                    bool idle = pace < 0.4 && near > 5 && now - busyAt[i] > 4;
                    still[i] = idle ? still[i] + every : 0;
                    longest[i] = Math.Max(longest[i], still[i]);
                    string when = contact < 0 ? "before" : "after";
                    Add("seconds " + when, every);
                    if (idle) { Add("idle " + when, every); Add("idle " + when + " " + side[i] + " " + arm[i], every); }
                    Add("seconds " + when + " " + side[i] + " " + arm[i], every);
                    if (contact >= 0 && near < 3) Add("close", every);
                }
            }
            foreach (int i in wrestled) if (world.Fighters[i].Weapon?.Held != true) Add(side[i] + " " + arm[i] + " never armed again");
            for (int i = 0; i < n; i++) if (!gone[i] && world.Fighters[i].State == "up" && world.Fighters[i].Weapon?.Held != true) Add(side[i] + " " + arm[i] + " bare-handed at the end");
            f["contact"] = contact; f["first shot"] = firstShot; f["first wound"] = firstHarm; f["first out"] = firstGone; f["half gone"] = half; f["decided"] = decided;
            f["ends"] = world.Time; f["quiets"] = quiets; f["quiet"] = quiet;
            f["last wound"] = lastHarm;
            f["longest idle"] = longest.Average();
            f["idle a minute"] = longest.Count(s => s >= 60);
            for (int i = 0; i < n; i++) if (!gone[i]) Add(side[i] + " shots left", world.Fighters[i].Rounds ?? 0);
            words = "won=" + (world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw") + "\thow=" + (world.Verdict?.How ?? "none");
            return f;
        }

        [Test, Timeout(7200000)]
        public void TheBattlesOfTheMenu()
        {
            string asked = Environment.GetEnvironmentVariable("HACS_BATTLES");
            string[] battles = string.IsNullOrEmpty(asked) ? BigBattleBench.HostData.Value.Game.Scenarios.Keys().ToArray() : asked.Split(',');
            int seeds = Env("HACS_SEEDS", 10), from = Env("HACS_FROM", 1);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 6) }, job =>
            {
                string line;
                try
                {
                    StringBuilder trace = Environment.GetEnvironmentVariable("HACS_TRACE") == null ? null : new StringBuilder("### " + job.Battle + " " + job.Seed + "\n");
                    SortedDictionary<string, double> f = Fought(job.Battle, job.Seed, out string words, 650, trace);
                    if (trace != null) lock (writing) File.AppendAllText(path + ".trace", trace + words + "\n");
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
