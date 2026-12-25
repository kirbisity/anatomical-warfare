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
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Why the men on foot stand: after contact, every half second, each man on his feet is doing one thing (fighting, shooting, going somewhere) or stands for one reason, read off his own state after his
    /// think. One line a fight, `key=value` tab-separated, seconds of man-time by `side arm reason`, to HACS_BENCH_OUT. HACS_BATTLES, HACS_SEEDS (3), HACS_FROM (1), HACS_THREADS (3).
    /// HACS_STILLS: a line for each standing man every ten seconds of the fight goes to HACS_BENCH_OUT.stills.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class IdleReasonBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static double X(Fighter man) => man.X[P.Pelvis * 3];
        private static double Z(Fighter man) => man.X[P.Pelvis * 3 + 2];
        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(X(a) - X(b), Z(a) - Z(b));
        private static bool Up(Fighter man) => man.State == "up" && man.Crawling != true && man.Fled != true && man.Yielded == null;
        private static bool Shoots(Fighter man) => man.Weapon?.Held == true && man.Weapon.Spec.Ranged == true && man.Weapon.Spent != true;

        /// <summary>Whether he could be at somebody: an enemy on his feet within `within` m with fewer than three of his own men on him already, and no comrade on the line between.</summary>
        private static bool WayOpen(AiData d, World world, Fighter man, double within)
        {
            foreach (Fighter foe in world.Fighters)
            {
                if (foe.Corner == man.Corner || !Up(foe) || foe.Panicked == true || Apart(man, foe) > within) continue;
                int on = world.Fighters.Count(m => m != man && m.Corner == man.Corner && Up(m) && Apart(m, foe) < Wounding.ReachOf(m) + 0.5);
                if (on < 3 && !AiFns.LineBlocked(d, world, man, foe, d.Ai.Ai.LineOfFire)) return true;
            }
            return false;
        }

        /// <summary>How hard his leader's cohesion holds him back (AiFns.KeepWithLeader): 0 to 1, 0 when his leader is not behind him.</summary>
        private static double LeaderHolds(AiData d, World world, Fighter man, Fighter foe)
        {
            if (world.Leaders == null || !world.Leaders.TryGetValue(man.Corner, out Leader side) || side == null || (side.General ?? side.LeaderValue) == man || foe == null) return 0;
            var spec = d.Ai.Ai.Cohesion;
            double ox = side.At[0] - X(man), oz = side.At[1] - Z(man);
            if (ox * (X(foe) - X(man)) + oz * (Z(foe) - Z(man)) >= 0) return 0;
            return Math.Min(1, Math.Max(0, (JsMath.Hypot(ox, oz) - spec.Radius - spec.RadiusPerSqrt * Math.Sqrt(side.Standing)) / spec.Ramp));
        }

        private static string Reason(AiData d, World world, Fighter man, double pace, double busyFor, Fighter foe, double near)
        {
            double now = world.Time;
            if (man.Panicked == true) return pace > 0.4 ? "running" : "shaken";
            if (man.Punch != null || man.Clinch != null || man.Pin != null || man.Finisher != null || man.Defence != null || busyFor < 3) return Shoots(man) && near > 4 ? "shooting" : "fighting";
            if (man.Reloading == true || Shoots(man) && man.AimAt != null) return "shooting";
            if (man.Pickup != null) return "moving";
            if (pace > 0.4) return "moving";
            if (man.Pain != null || now < (man.RecoilUntil ?? 0) || now < (man.ShakyUntil ?? 0)) return "shaken";
            string order = CommandFns.StandingOrder(world, man.Corner, CommandFns.GroupOf(man));
            if (man.GuardOf == null && !string.IsNullOrEmpty(order) && order != "free" && order != "charge") return "order " + order;
            if (man.AiBreather != null) return "winded";
            if (Shoots(man)) return "shooter holds";
            if (man.Focus == null || foe == null) return "no target";
            if (man.GuardOf != null) return "guards his general";
            if (man.Slot != null) return man.InFront == true ? "in the ranks, front" : "in the ranks, behind";
            if (man.Hesitant?.Stalled == true) return "stops short";
            if (world.Leaders != null && world.Leaders.TryGetValue(man.Corner, out Leader side) && (side?.General ?? side?.LeaderValue) == man) return "leads";
            if (man.WaitingAt != null && now - man.WaitingAt.Value < 0.3) return "waits his turn";
            if (foe.State != "up") return "his man is down";
            if (!CommandFns.OrderKeepsPlace(d, world, man) && LeaderHolds(d, world, man, foe) > 0.3) return "held back to his leader";
            bool mate = world.Fighters.Any(m => m != man && m.Corner == man.Corner && Up(m) && Apart(m, man) < 1.5 && (X(m) - X(man)) * (X(foe) - X(man)) + (Z(m) - Z(man)) * (Z(foe) - Z(man)) > 0.7 * Apart(m, man) * Apart(foe, man));
            if (mate) return "behind a comrade";
            if (man.Move > 0.4) return "goes, does not get on";
            return near < 3 ? "target, stands (near)" : "target, stands (far)";
        }

        /// <summary>Why a man who does nothing does not strike at the enemy he could reach from where he stands; null where he can reach none.</summary>
        private static string InReach(AiData d, World world, Fighter man, double busyFor)
        {
            Fighter at = null;
            foreach (Fighter foe in world.Fighters)
                if (foe.Corner != man.Corner && Up(foe) && foe.Mount == null && Apart(man, foe) < Wounding.ReachOf(man) + foe.Body.Lengths.HeadRadius + 0.1 && (at == null || Apart(man, foe) < Apart(man, at))) at = foe;
            if (at == null) return null;
            if (AiFns.LineBlocked(d, world, man, at, d.Ai.Ai.LineOfFire)) return "a comrade in the line";
            if (man.AiBreather != null) return "winded";
            if (man.Focus != at.Id) return "minds another";
            if (man.WaitingAt != null && world.Time - man.WaitingAt.Value < 0.3) return "waits his turn";
            if (man.RelievedAt != null && world.Time - man.RelievedAt.Value < d.Formation.Drill.Relief) return "relieved";
            if (man.AiCadence?.Name == "move" || man.AiCadence?.Name == "retreat") return "holds off";
            if (man.AiRoom != null) return "makes room for his point";
            if (man.Cooldown > 0) return "between blows";
            return man.Slot == null ? "strikes not, loose" : man.InFront == true ? "strikes not, front" : "strikes not, behind";
        }

        internal static SortedDictionary<string, double> Fought(string battle, int seed, out string words, StringBuilder stills)
        {
            World world = BodyDumpBench.Started(battle, seed, out ControlPlay play, out SimHost sim);
            var f = new SortedDictionary<string, double>(StringComparer.Ordinal);
            void Add(string key, double by = 1) => f[key] = (f.TryGetValue(key, out double was) ? was : 0) + by;
            int n = world.Fighters.Count, read = 0, steps = 0;
            string[] arm = world.Fighters.Select(m => m.Weapon?.Spec.Ranged == true ? "shot" : "foot").ToArray();
            var busyAt = Enumerable.Repeat(-1e9, n).ToArray();
            double contact = -1, met = -1;
            int loosed = 0, struckByShot = 0;
            const double every = 0.5;
            while (world.Time < 800 && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                double now = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    int by = e.Attacker >= 0 && e.Attacker < n ? (int)e.Attacker.Value : -1, to = e.Defender >= 0 && e.Defender < n ? (int)e.Defender.Value : -1;
                    if (met < 0 && by >= 0 && world.Fighters[by].Corner == "blue")
                    {
                        if (e.Kind == "loosed") loosed++;
                        if (to >= 0 && e.Harm > 0 && arm[by] == "shot" && Apart(world.Fighters[by], world.Fighters[to]) > 3) struckByShot++;
                    }
                    if (by >= 0 && (e.Kind == "landed" || e.Kind == "blocked" || e.Kind == "parry" || e.Kind == "clash" || e.Kind == "loosed" || e.Kind == "shot")) busyAt[by] = now;
                    if (to >= 0 && (e.Kind == "landed" || e.Kind == "blocked" || e.Kind == "parry")) busyAt[to] = now;
                    if (by < 0 || to < 0) continue;
                    bool own = world.Fighters[by].Corner == world.Fighters[to].Corner;
                    if (own && (e.Kind == "landed" || e.Kind == "arrow" || e.Kind == "trampled" || e.Kind == "trodden" || e.Kind == "trod")) Add("own " + e.Kind);
                    if (e.Harm > 0) Add(own ? "own wounds" : "wounds");
                }
                if (steps++ % (int)Math.Round(every / SimStep.Step) != 0) continue;
                // The lines meet: three of red's foot have a man of blue within 3 m. With what wind, and what the way cost.
                if (met < 0)
                {
                    Fighter[] red = Enumerable.Range(0, n).Where(i => arm[i] == "foot").Select(i => world.Fighters[i]).Where(m => m.Corner == "red" && m.Mount == null && Up(m) && m.Panicked != true).ToArray();
                    if (red.Count(m => world.Fighters.Any(o => o.Corner == "blue" && Up(o) && Apart(o, m) < 3)) >= 3)
                    {
                        met = now;
                        f["met"] = now;
                        f["met wind of red foot"] = red.Average(m => m.Stamina);
                        f["met red foot left"] = red.Length;
                        f["met blue loosed before"] = loosed;
                        f["met wounds by blue's shot before"] = struckByShot;
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (!Up(man) || man.Mount != null) continue;
                    double near = 1e9;
                    foreach (Fighter other in world.Fighters) if (other.Corner != man.Corner && Up(other)) near = Math.Min(near, Apart(man, other));
                    if (contact < 0) { if (near < 3) contact = now; else continue; }
                    if (now < contact + 5) continue;
                    Fighter foe = man.Focus == null ? null : JsObj.At(world.Fighters, man.Focus.Value);
                    double pace = JsMath.Hypot(man.RootVelocity[0], man.RootVelocity[1]);
                    string reason = Reason(play.Ai, world, man, pace, now - busyAt[i], foe, near), who = man.Corner + " " + arm[i];
                    Add(who + " | " + reason, every);
                    Add(who, every);
                    if (reason == "fighting" || reason == "shooting" || reason == "moving" || reason == "running") continue;
                    string within = Shoots(man) || reason == "shaken" ? null : InReach(play.Ai, world, man, now - busyAt[i]);
                    if (within != null) Add(who + " | REACH " + within, every);
                    Add(who + " | near " + (near < 3 ? "<3" : near < 6 ? "3-6" : near < 12 ? "6-12" : ">12"), every);
                    if (WayOpen(play.Ai, world, man, near < 3 ? 3 : 8)) Add(who + " | OPEN " + reason, every);
                    if (stills != null && steps % 600 == 1)
                        stills.Append(string.Join("\t", battle, seed, now.ToString("0"), man.Id, who, reason + (within == null ? "" : " / " + within), "x" + X(man).ToString("0.0"), "z" + Z(man).ToString("0.0"), "near" + near.ToString("0.0"),
                            "foe" + (foe == null ? "-" : foe.Id + "@" + X(foe).ToString("0.0") + "," + Z(foe).ToString("0.0") + " " + foe.State + (foe.Mount != null ? " mounted" : "")),
                            "move" + man.Move.ToString("0.00") + "/" + (man.Strafe ?? 0).ToString("0.00"), "goto" + (man.GoTo == null ? "-" : "y"), "wind" + man.Stamina.ToString("0.00"), "fear" + (man.Fear ?? 0).ToString("0.00"),
                            "hold" + LeaderHolds(play.Ai, world, man, foe).ToString("0.00"), "cad" + (man.AiCadence?.Name ?? "-"), man.Style, man.Weapon?.Held == true ? man.Weapon.Kind : "none")).Append('\n');
                }
            }
            f["contact"] = contact; f["ends"] = world.Time;
            foreach (string corner in new[] { "red", "blue" }) f[corner + " left"] = world.Fighters.Count(m => m.Corner == corner && Up(m) && m.Panicked != true);
            words = "won=" + (world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw") + "\thow=" + (world.Verdict?.How ?? "none");
            return f;
        }

        [Test, Timeout(7200000)]
        public void WhyTheyStand()
        {
            string[] battles = (Environment.GetEnvironmentVariable("HACS_BATTLES") ?? "agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 3), from = Env("HACS_FROM", 1);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            bool dump = Environment.GetEnvironmentVariable("HACS_STILLS") != null && !string.IsNullOrEmpty(path);
            (string Battle, int Seed)[] jobs = battles.SelectMany(b => Enumerable.Range(from, seeds).Select(s => (b, s))).ToArray();
            var writing = new object();
            Parallel.ForEach(Partitioner.Create(jobs, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 3) }, job =>
            {
                string line;
                StringBuilder stills = dump ? new StringBuilder() : null;
                try
                {
                    SortedDictionary<string, double> f = Fought(job.Battle, job.Seed, out string words, stills);
                    line = "battle=" + job.Battle + "\tseed=" + job.Seed + "\t" + words + "\t" + string.Join("\t", f.Select(p => p.Key + "=" + p.Value.ToString("0.###", CultureInfo.InvariantCulture)));
                }
                catch (Exception e) { line = "battle=" + job.Battle + "\tseed=" + job.Seed + "\terror=" + e; }
                lock (writing)
                {
                    if (stills != null) File.AppendAllText(path + ".stills", stills.ToString());
                    if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line + "\n"); else TestContext.Progress.WriteLine(line);
                }
            });
        }
    }
}
