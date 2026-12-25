// A measurement, not a test: after each blade's blow, how deep the blade then lies in the part it wounded against the depth the wound was
// told at, how long the stroke takes to be over after it lands, and how the fights go.
// dotnet test unity/dotnet-sim -c Release --filter Name~BladesAgainstTheirWounds, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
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
    public class WoundBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private sealed class Open
        {
            public Fighter By, On; public Weapon Weapon; public Punch Stroke; public string Part, Who; public double Depth, At, Deepest, Worst; public bool Thrust, Was, Over, Closed, Next; public double ThrownThen;
            public int Steps, Deeper; public string Trace = ""; public double Apart0;
        }

        private sealed class Tally
        {
            public double Seconds, Thrown, Landed, Blocked;
            public int Red, Blue, Blows, Thrusts, Through, Stopped, Lodged;
            public long StepsIn, StepsDeeper, StepsDeeper3, Close, BothUp;
            public double Excess;
            public readonly List<double> Recovery = new List<double>(), In = new List<double>(), NextEdge = new List<double>(), NextPoint = new List<double>();
            public readonly SortedDictionary<string, int> Kinds = new SortedDictionary<string, int>();
            public readonly List<double> FallGap = new List<double>(), DownGap = new List<double>();
            public readonly List<string> Met = new List<string>();
            public readonly List<Open> Worst = new List<Open>(), Long = new List<Open>();
        }

        // (read by name: the bench is run on the tree before the hold too, where the weapon has no such field)
        private static readonly System.Reflection.FieldInfo SunkField = typeof(Weapon).GetField("WoundSunk");
        private static double Sunk(Weapon weapon) => SunkField == null ? 0 : (double)SunkField.GetValue(weapon);

        private static readonly System.Reflection.FieldInfo SeenField = typeof(Weapon).GetField("WoundTime");
        private static double Seen(Weapon weapon) => SeenField == null ? 0 : (double)SeenField.GetValue(weapon);

        private static double DepthNow(World world, Open o) => DepthIn(world, o.By, o.Weapon, o.On, o.Part);

        /// <summary>How deep (m) a held weapon's striking span lies in a part of another man now: the part's radius and the blade's less the gap between their lines.</summary>
        internal static double DepthIn(World world, Fighter by, Weapon weapon, Fighter on, string part)
        {
            var o = new { By = by, On = on, Part = part };
            if (weapon.Tip == null || weapon.Dir == null || !weapon.Held) return double.NaN;
            int hand = weapon.Main == "l" ? P.LHand : P.RHand;
            double from = weapon.Spec.StrikeFrom ?? 0;
            foreach (CapsuleCacheList capsule in Capsules.BladeCapsules(world.Tables, o.On))
            {
                if ((capsule.Contact ?? capsule.Key) != o.Part) continue;
                double[][] ends = Capsules.CapsuleEnds(o.On, capsule);
                double[] pair =
                {
                    o.By.X[hand * 3] + weapon.Dir[0] * from, o.By.X[hand * 3 + 1] + weapon.Dir[1] * from, o.By.X[hand * 3 + 2] + weapon.Dir[2] * from,
                    weapon.Tip[0], weapon.Tip[1], weapon.Tip[2], ends[0][0], ends[0][1], ends[0][2], ends[1][0], ends[1][1], ends[1][2],
                };
                return capsule.Radius + (weapon.Spec.Radius ?? 0) - Contacts.SegmentsGap(pair);
            }
            return double.NaN;
        }

        private static Tally Fought(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var tally = new Tally();
            var open = new List<Open>();
            int read = 0;
            double lastBlade = -9;
            var was = new string[2];
            var fell = new double[] { -9, -9 };
            var fellHow = new string[] { "", "" };
            double? decided = null;
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                double hips = Math.Sqrt(Math.Pow(world.Fighters[0].X[P.Pelvis * 3] - world.Fighters[1].X[P.Pelvis * 3], 2) + Math.Pow(world.Fighters[0].X[P.Pelvis * 3 + 2] - world.Fighters[1].X[P.Pelvis * 3 + 2], 2));
                for (int k = 0; k < 2; k++)
                {
                    Fighter f = world.Fighters[k], g = world.Fighters[1 - k];
                    if (was[k] == FighterStates.Up && f.State != FighterStates.Up)
                    {
                        // (A man leaves his feet: how far off the other is, and whether the other's point is in him.)
                        fell[k] = world.Time;
                        bool point = (g.Weapon != null && g.Weapon.WoundThrust && g.Weapon.WoundIn == f.Id && Sunk(g.Weapon) > 0) || (g.OffWeapon != null && g.OffWeapon.WoundThrust && g.OffWeapon.WoundIn == f.Id && Sunk(g.OffWeapon) > 0);
                        fellHow[k] = "the other " + F(hips) + " m off" + (point ? ", his point in him" : "") + (world.Time - lastBlade < 0.5 ? ", a blade landed in the half second before" : "");
                        if (g.State == FighterStates.Up) tally.FallGap.Add(hips);
                    }
                    was[k] = f.State;
                    if (f.State != FighterStates.Up && g.State == FighterStates.Up && world.Verdict == null) tally.DownGap.Add(hips);
                }
                if (world.Fighters[0].State == FighterStates.Up && world.Fighters[1].State == FighterStates.Up)
                {
                    tally.BothUp++;
                    if (Math.Sqrt(Math.Pow(world.Fighters[0].X[P.Pelvis * 3] - world.Fighters[1].X[P.Pelvis * 3], 2) + Math.Pow(world.Fighters[0].X[P.Pelvis * 3 + 2] - world.Fighters[1].X[P.Pelvis * 3 + 2], 2)) < 0.8) tally.Close++;
                }
                if (read > world.Events.Count) read = 0;
                if (world.Time < 0.02) lastBlade = -9;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind == "lodged") tally.Lodged++;
                    if (e.Kind == "landed" && e.Haft != true) lastBlade = e.Time;
                    string kind = e.Kind == "landed" ? (e.Haft == true ? "landed (haft)" : "landed (" + e.Mode + ")") : e.Kind;
                    if (e.Kind == "crash")
                    {
                        bool held = world.Fighters.Any(f => (f.Weapon != null && f.Weapon.WoundThrust && Sunk(f.Weapon) > 0 && world.Time - Seen(f.Weapon) < 0.1) || (f.OffWeapon != null && f.OffWeapon.WoundThrust && Sunk(f.OffWeapon) > 0 && world.Time - Seen(f.OffWeapon) < 0.1));
                        kind = "crash on " + e.Target.Text + " at " + (e.Speed < 1.5 ? "under 1.5" : e.Speed < 3 ? "1.5 to 3" : "over 3") + " m/s" + (held ? " with a point in" : "");
                        {
                            Fighter hit = world.Fighters.FirstOrDefault(f => f.Id == e.Defender), other = world.Fighters.FirstOrDefault(f => f != hit);
                            double gap = Math.Sqrt(Math.Pow(hit.X[P.Pelvis * 3] - other.X[P.Pelvis * 3], 2) + Math.Pow(hit.X[P.Pelvis * 3 + 2] - other.X[P.Pelvis * 3 + 2], 2));
                            kind += " [" + (hit.Corner == world.Fighters[0].Corner ? "red" : "blue") + " struck, " + hit.State + " by " + other.State + (other.Rush != null ? " rushing" : "") + (hit.Rush != null ? ", himself rushing" : "")
                                + (other.Punch != null ? ", the other striking" : "") + (world.Time - lastBlade < 0.5 ? ", a blade landed in the half second before" : "") + "]";
                        }
                        {
                            Fighter hit = world.Fighters.FirstOrDefault(f => f.Id == e.Defender);
                            int k = world.Fighters.IndexOf(hit);
                            if (k >= 0 && (hit.State != FighterStates.Up || world.Fighters[1 - k].State != FighterStates.Up))
                            {
                                int down = hit.State != FighterStates.Up ? k : 1 - k;
                                tally.Met.Add(scene + " seed " + seed + " t " + F(world.Time) + ": " + kind + "; " + (down == 0 ? "red" : "blue") + " left his feet " + F(world.Time - fell[down]) + " s before, " + fellHow[down]);
                            }
                        }
                        if (held)
                        {
                            Fighter victim = world.Fighters.FirstOrDefault(f => f.Id == e.Defender);
                            Fighter bearer = world.Fighters.FirstOrDefault(f => (f.Weapon != null && f.Weapon.WoundThrust && Sunk(f.Weapon) > 0) || (f.OffWeapon != null && f.OffWeapon.WoundThrust && Sunk(f.OffWeapon) > 0));
                            Weapon w = bearer.Weapon != null && bearer.Weapon.WoundThrust && Sunk(bearer.Weapon) > 0 ? bearer.Weapon : bearer.OffWeapon;
                            kind += victim == bearer ? ", the bearer's" : ", the wounded man's";
                            kind += " (bearer " + bearer.State + ", wounded " + world.Fighters.First(f => f != bearer).State + ", point in " + w.WoundPart + ")";
                        }
                    }
                    if (e.Kind == "landed" || e.Kind == "blocked" || e.Kind == "parry" || e.Kind == "clash" || e.Kind == "deflect" || e.Kind == "bladeBlock" || e.Kind == "beatenThrough" || e.Kind == "glance" || e.Kind == "abandoned" || e.Kind == "disarmed" || e.Kind == "crash")
                    { tally.Kinds.TryGetValue(kind, out int had); tally.Kinds[kind] = had + 1; }
                    if (e.Kind != "landed" || e.Haft == true || !e.Attacker.HasValue || !e.Defender.HasValue) continue;
                    Fighter by = world.Fighters.FirstOrDefault(f => f.Id == e.Attacker.Value), on = world.Fighters.FirstOrDefault(f => f.Id == e.Defender.Value);
                    if (by == null || on == null) continue;
                    Weapon weapon = e.Off == true ? by.OffWeapon : by.Weapon;
                    if (weapon == null || weapon.WoundIn != on.Id) continue;
                    tally.Blows++;
                    if (double.IsPositiveInfinity(weapon.WoundDepth)) { tally.Through++; continue; }
                    if (weapon.WoundThrust) tally.Thrusts++;
                    if (weapon.WoundDepth <= 0) tally.Stopped++;
                    open.RemoveAll(o => o.Weapon == weapon);
                    open.Add(new Open
                    {
                        By = by, On = on, Weapon = weapon, Stroke = Arms.StrokeOf(by, weapon), Part = weapon.WoundPart, Depth = weapon.WoundDepth, Thrust = weapon.WoundThrust, At = world.Time, ThrownThen = by.Stats.Thrown,
                        Who = scene + " seed " + seed + " t " + world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + by.Id + ">" + on.Id + " " + e.Mode + " on " + weapon.WoundPart,
                    });
                }
                for (int i = open.Count - 1; i >= 0; i--)
                {
                    Open o = open[i];
                    if (!o.Over && (o.Stroke == null || !ReferenceEquals(Arms.StrokeOf(o.By, o.Weapon), o.Stroke)))
                    {
                        o.Over = true;
                        if (o.Stroke != null && o.By.State == FighterStates.Up) tally.Recovery.Add(world.Time - o.At);
                    }
                    if (!o.Next && o.By.Stats.Thrown > o.ThrownThen)
                    {
                        o.Next = true;
                        (o.Thrust ? tally.NextPoint : tally.NextEdge).Add(world.Time - o.At);
                    }
                    if (!o.Closed)
                    {
                        double now = DepthNow(world, o);
                        bool inside = now > 0.005;
                        if (inside)
                        {
                            o.Was = true; o.Steps++;
                            if (o.Steps % 6 == 1)
                            {
                                Punch doing = Arms.StrokeOf(o.By, o.Weapon);
                                double apart = Math.Sqrt(Math.Pow(o.By.X[P.Pelvis * 3] - o.On.X[P.Pelvis * 3], 2) + Math.Pow(o.By.X[P.Pelvis * 3 + 2] - o.On.X[P.Pelvis * 3 + 2], 2));
                                o.Trace += " [" + F(now * 100, "0") + "cm sunk " + F(Sunk(o.Weapon) * 100, "0") + (o.Weapon.WoundThrust ? "p" : "e") + " " + (doing == null ? "idle" : ReferenceEquals(doing, o.Stroke) ? "T" + F(doing.T) : "new" + F(doing.T)) + " " + o.By.State + "/" + o.On.State + " " + F(apart) + "m]";
                            }
                            tally.StepsIn++;
                            o.Deepest = Math.Max(o.Deepest, now);
                            double excess = now - o.Depth;
                            if (excess > 0.01) { tally.StepsDeeper++; o.Deeper++; tally.Excess += excess * 100; o.Worst = Math.Max(o.Worst, excess); }
                            if (excess > 0.03) tally.StepsDeeper3++;
                        }
                        // (closed once the blade is out of the part again, lost, never came in within a quarter second, or after two seconds)
                        if (double.IsNaN(now) || (o.Was && !inside) || world.Time - o.At > 2 || (!o.Was && world.Time - o.At > 0.25))
                        {
                            o.Closed = true;
                            if (o.Was) tally.In.Add(o.Steps / 60.0);
                            if (o.Deeper > 0) tally.Worst.Add(o);
                            if (o.Steps >= 18) tally.Long.Add(o);
                        }
                    }
                    if (o.Closed && ((o.Over && o.Next) || world.Time - o.At > 3 || o.By.State != FighterStates.Up)) open.RemoveAt(i);
                }
            }
            tally.Seconds = world.Time;
            foreach (Fighter man in world.Fighters) { tally.Thrown += man.Stats.Thrown; tally.Landed += man.Stats.Landed; tally.Blocked += man.Stats.Blocked; }
            bool redUp = world.Fighters[0].State != FighterStates.Out, blueUp = world.Fighters[1].State != FighterStates.Out;
            if (redUp && !blueUp) tally.Red++; else if (blueUp && !redUp) tally.Blue++;
            return tally;
        }

        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        private static double Pick(List<double> sorted, double share) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];

        [Test, Timeout(14400000)]
        public void BladesAgainstTheirWounds()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "mingGuandao:ronin").Split(',');
            int seeds = Env("HACS_SEEDS", 20), only = Env("HACS_SEED_ONLY", 0);
            double most = Env("HACS_SECONDS", 90);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = only > 0 ? only : 1; seed <= (only > 0 ? only : seeds); seed++) jobs.Add((at, seed));
            var tallies = new Tally[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => tallies[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most));
            var o = new StringBuilder();
            o.Append("## blades against the wounds they made, ").Append(seeds).Append(" seeds to ").Append(most).Append(" s\n\n");
            o.Append("| scene | red / blue wins | seconds | thrown a minute | landed of thrown % | blade blows | through (severed) | stopped on him (depth 0) | points | lodged | steps in the wounded part | deeper than told by 1 cm | by 3 cm | excess summed, cm steps | in him s: median / 90th | stroke over after landing s: median / 90th | his next stroke begun after an edge landed s: median / 90th | after a point |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            var worst = new List<Open>();
            var kinds = new StringBuilder("\n### what was told\n");
            var met = new StringBuilder();
            for (int at = 0; at < scenes.Length; at++)
            {
                var sum = new Tally();
                foreach (int j in Enumerable.Range(0, jobs.Count).Where(j => jobs[j].scene == at))
                {
                    Tally t = tallies[j];
                    sum.Seconds += t.Seconds; sum.Thrown += t.Thrown; sum.Landed += t.Landed; sum.Blocked += t.Blocked; sum.Red += t.Red; sum.Blue += t.Blue; sum.Blows += t.Blows; sum.Thrusts += t.Thrusts;
                    sum.Through += t.Through; sum.Stopped += t.Stopped; sum.Lodged += t.Lodged; sum.StepsIn += t.StepsIn; sum.StepsDeeper += t.StepsDeeper; sum.StepsDeeper3 += t.StepsDeeper3; sum.Close += t.Close; sum.BothUp += t.BothUp; sum.Excess += t.Excess;
                    sum.Recovery.AddRange(t.Recovery); sum.NextEdge.AddRange(t.NextEdge); sum.NextPoint.AddRange(t.NextPoint); sum.In.AddRange(t.In); sum.FallGap.AddRange(t.FallGap); sum.DownGap.AddRange(t.DownGap); sum.Met.AddRange(t.Met); sum.Worst.AddRange(t.Worst); foreach (var k in t.Kinds) { sum.Kinds.TryGetValue(k.Key, out int had); sum.Kinds[k.Key] = had + k.Value; } sum.Long.AddRange(t.Long);
                }
                sum.Recovery.Sort(); sum.In.Sort(); sum.NextEdge.Sort(); sum.NextPoint.Sort();
                o.Append("| ").Append(scenes[at]).Append(" | ").Append(sum.Red).Append(" / ").Append(sum.Blue).Append(" | ").Append(F(sum.Seconds, "0")).Append(" | ").Append(F(sum.Thrown / Math.Max(1, sum.Seconds) * 60, "0.0"))
                    .Append(" | ").Append(F(100 * sum.Landed / Math.Max(1, sum.Thrown), "0.0")).Append(" | ").Append(sum.Blows).Append(" | ").Append(sum.Through).Append(" | ").Append(sum.Stopped).Append(" | ").Append(sum.Thrusts)
                    .Append(" | ").Append(sum.Lodged).Append(" | ").Append(sum.StepsIn).Append(" | ").Append(sum.StepsDeeper).Append(" | ").Append(sum.StepsDeeper3).Append(" | ").Append(F(sum.Excess, "0"))
                    .Append(" | ").Append(F(Pick(sum.In, 0.5))).Append(" / ").Append(F(Pick(sum.In, 0.9))).Append(" | ").Append(F(Pick(sum.Recovery, 0.5))).Append(" / ").Append(F(Pick(sum.Recovery, 0.9)))
                    .Append(" | ").Append(F(Pick(sum.NextEdge, 0.5))).Append(" / ").Append(F(Pick(sum.NextEdge, 0.9))).Append(" | ").Append(F(Pick(sum.NextPoint, 0.5))).Append(" / ").Append(F(Pick(sum.NextPoint, 0.9))).Append(" |\n");
                sum.FallGap.Sort(); sum.DownGap.Sort();
                met.Append(string.Join("\n", sum.Met.Take(60))).Append(sum.Met.Count > 0 ? "\n" : "");
                kinds.Append(scenes[at]).Append(": hips under 0.8 m apart ").Append(F(100.0 * sum.Close / Math.Max(1, sum.BothUp), "0.0")).Append("% of the time both are up; as a man leaves his feet the other is ")
                    .Append(F(Pick(sum.FallGap, 0.25))).Append(" / ").Append(F(Pick(sum.FallGap, 0.5))).Append(" / ").Append(F(Pick(sum.FallGap, 0.75))).Append(" m off (quartiles, ").Append(sum.FallGap.Count).Append(" falls); while one is off his feet and the fight on, ")
                    .Append(F(Pick(sum.DownGap, 0.25))).Append(" / ").Append(F(Pick(sum.DownGap, 0.5))).Append(" / ").Append(F(Pick(sum.DownGap, 0.75))).Append(" m, under 0.8 m ").Append(F(100.0 * sum.DownGap.Count(d => d < 0.8) / Math.Max(1, sum.DownGap.Count), "0.0")).Append("% of ").Append(F(sum.DownGap.Count / 60.0, "0")).Append(" s; ").Append(string.Join(", ", sum.Kinds.Select(k => k.Key + " " + k.Value))).Append('\n');
                worst.AddRange(sum.Worst.OrderByDescending(w => w.Worst).Take(only > 0 ? 40 : 4));
            }
            o.Append(kinds);
            o.Append("\n### meetings with a man off his feet\n").Append(met);
            o.Append("\n### long in him\n");
            foreach (Tally t in tallies) foreach (Open w in t.Long.Take(only > 0 ? 20 : 1).Take(tallies.Length > 40 ? (t == tallies[0] || t.Long.Count > 2 ? 1 : 0) : 20))
                o.Append(w.Who).Append(": told ").Append(F(w.Depth * 100, "0.0")).Append(" cm").Append(w.Thrust ? " (a point)" : "").Append(", draw ").Append(F(w.Weapon.WoundDraw)).Append(" m/s, in ").Append(F(w.Steps / 60.0)).Append(" s:").Append(w.Trace).Append('\n');
            o.Append("\n### the deepest past their wounds\n");
            foreach (Open w in worst) o.Append(w.Who).Append(": told ").Append(F(w.Depth * 100, "0.0")).Append(" cm").Append(w.Thrust ? " (a point)" : "").Append(", lay ").Append(F(w.Deepest * 100, "0.0")).Append(" cm deep, ").Append(w.Deeper).Append(" steps deeper\n");
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, text);
        }
    }
}
