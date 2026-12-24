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
    /// <summary>
    /// How often a body is somewhere a body cannot be, over whole battles and duels (Physics/BodyFaults.cs, per man per sample), with what the fights came to beside it (who won, how
    /// long, every event by its kind) and how steady the arms are held. A measurement, never a check and never a target. Run by name:
    /// <c>dotnet test unity/dotnet-sim -c Release --filter Name~BodiesAreMeasured</c>, with HACS_SCENES (names, commas; a duel is red:blue), HACS_SEEDS (4), HACS_SECONDS (120),
    /// HACS_EVERY (steps between samples, 10) and HACS_BENCH_OUT for the file the tables are added to.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class BodyFaultsBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static readonly string[] Classes = { "standing, full", "standing, far", "mounted", "rising", "falling", "lying still" };
        private static readonly string[] Columns =
        {
            "arm in trunk >2cm", "arm in trunk >5cm", "leg in trunk >2cm", "leg in trunk >5cm", "arm in head >2cm", "limb in limb >2cm", "elbow folded >0.05", "knee folded >0.05",
            "elbow back >1cm", "knee back >1cm", "shoulder behind >0.1", "shoulder across >0.1", "hip >0.1", "arm twist >0.1", "leg twist >0.1", "neck >0.05", "spine >1.0", "under floor >1cm",
        };

        private sealed class Tally
        {
            public readonly long[] Men = new long[Classes.Length];
            public readonly long[,] Over = new long[Classes.Length, Columns.Length];
            public readonly SortedDictionary<string, long[]> ByKind = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, long> Events = new SortedDictionary<string, long>(StringComparer.Ordinal);
            public readonly List<(double depth, string what)> Worst = new List<(double, string)>();
            // Each man who lay still: samples, of them with an arm over 2 cm in his trunk, the deepest (mm), and the last word on him.
            public readonly SortedDictionary<string, long[]> Lying = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> LyingHow = new Dictionary<string, string>();
            public readonly List<float> Jitter = new List<float>(), Settle = new List<float>(), Neck = new List<float>(), Spine = new List<float>();
            public long Restless, Fell;
            /// <summary>A limp man still not asleep 3 s after he went down: which part was fastest (counts), its speed summed (m/s), and his state (down, out).</summary>
            public readonly long[] Fastest = new long[P.Count];
            public readonly double[] FastestSpeed = new double[P.Count];
            public long AwakeDown, AwakeOut, AwakeHeld;
            /// <summary>Of those whose head was fastest: a forearm within 1 cm of touching it, the neck within 0.03 of its range, the head's ball on the floor, a head locked to the trunk, its speed mostly up and down.</summary>
            public long HeadByArm, HeadAtRange, HeadOnFloor, HeadLocked, HeadVertical;
            /// <summary>At each shot loosed, by the shooter's weapon: how far apart his hands were, and how far the nearer hand from his head's middle (m).</summary>
            public readonly SortedDictionary<string, List<float>[]> Draws = new SortedDictionary<string, List<float>[]>(StringComparer.Ordinal);
            public string Winner;
            public double Seconds;

            public void Add(Tally o)
            {
                for (int c = 0; c < Classes.Length; c++) { Men[c] += o.Men[c]; for (int k = 0; k < Columns.Length; k++) Over[c, k] += o.Over[c, k]; }
                foreach (var e in o.ByKind) { if (!ByKind.TryGetValue(e.Key, out long[] mine)) ByKind[e.Key] = mine = new long[3]; for (int i = 0; i < 3; i++) mine[i] += e.Value[i]; }
                foreach (var e in o.Events) Events[e.Key] = (Events.TryGetValue(e.Key, out long was) ? was : 0) + e.Value;
                Worst.AddRange(o.Worst);
                foreach (var e in o.Lying) Lying[e.Key] = e.Value;
                foreach (var e in o.LyingHow) LyingHow[e.Key] = e.Value;
                Jitter.AddRange(o.Jitter); Settle.AddRange(o.Settle); Neck.AddRange(o.Neck); Spine.AddRange(o.Spine);
                Restless += o.Restless; Fell += o.Fell;
                for (int k = 0; k < P.Count; k++) { Fastest[k] += o.Fastest[k]; FastestSpeed[k] += o.FastestSpeed[k]; }
                AwakeDown += o.AwakeDown; AwakeOut += o.AwakeOut; AwakeHeld += o.AwakeHeld;
                HeadByArm += o.HeadByArm; HeadAtRange += o.HeadAtRange; HeadOnFloor += o.HeadOnFloor; HeadLocked += o.HeadLocked; HeadVertical += o.HeadVertical;
                foreach (var e in o.Draws) { if (!Draws.TryGetValue(e.Key, out List<float>[] mine)) Draws[e.Key] = mine = new[] { new List<float>(), new List<float>() }; mine[0].AddRange(e.Value[0]); mine[1].AddRange(e.Value[1]); }
            }
        }

        private static Tally Fought(string scene, int seed, double most, int every)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var tally = new Tally();
            int count = world.Fighters.Count, steps = 0, read = 0;
            // (each man's hands and elbows from his pelvis, the two steps before: how unevenly they move)
            var was = new double[count][];
            var before = new double[count][];
            var downAt = new double[count];
            var slept = new bool[count];
            for (int i = 0; i < count; i++) { was[i] = new double[12]; before[i] = new double[12]; downAt[i] = -1; }
            var seenSteady = new int[count]; var fellWith = new HashSet<string>();
            double? decided = null;
            int[] arms = { P.LElbow, P.RElbow, P.LHand, P.RHand };
            var now = new double[12];
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    string kind = world.Events[read].Kind ?? "?";
                    tally.Events[kind] = (tally.Events.TryGetValue(kind, out long n) ? n : 0) + 1;
                    if (kind != "loosed") continue;
                    Fighter shooter = null;
                    foreach (Fighter each in world.Fighters) if (each.Id == world.Events[read].Attacker) { shooter = each; break; }
                    if (shooter?.Weapon == null || shooter.Body?.Gear == null || shooter.Body.Gear.Machine) continue;
                    string with = shooter.Weapon.Kind + (shooter.Mount != null ? " / mounted" : "");
                    if (!tally.Draws.TryGetValue(with, out List<float>[] lists)) tally.Draws[with] = lists = new[] { new List<float>(), new List<float>() };
                    double[] sx = shooter.X;
                    double Apart(int a, int b) => Math.Sqrt(Math.Pow(sx[a * 3] - sx[b * 3], 2) + Math.Pow(sx[a * 3 + 1] - sx[b * 3 + 1], 2) + Math.Pow(sx[a * 3 + 2] - sx[b * 3 + 2], 2));
                    lists[0].Add((float)Apart(P.LHand, P.RHand));
                    lists[1].Add((float)Math.Min(Apart(P.LHand, P.Head), Apart(P.RHand, P.Head)));
                }
                bool sample = steps++ % every == 0;
                for (int i = 0; i < count && i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Body?.Gear == null || man.Body.Gear.Machine || man.Dormant == true || man.Halves != null) continue;
                    bool up = man.State == FighterStates.Up, limp = Solver.IsLimp(man), full = man.Detail == FighterDetails.Full || man.Detail == null;
                    // How long a man who went down takes to lie still (asleep), and who never does.
                    if (limp && downAt[i] < 0) { downAt[i] = world.Time; slept[i] = false; tally.Fell++; }
                    if (!limp) downAt[i] = -1;
                    if (limp && !slept[i] && Solver.Asleep(world.Tables, man)) { slept[i] = true; tally.Settle.Add((float)(world.Time - downAt[i])); }
                    if (sample && limp && !slept[i] && world.Time - downAt[i] > 3)
                    {
                        int fastest = 0; double speed = 0;
                        for (int k = 0; k < P.Count; k++) { double sp = Math.Sqrt(man.V[k * 3] * man.V[k * 3] + man.V[k * 3 + 1] * man.V[k * 3 + 1] + man.V[k * 3 + 2] * man.V[k * 3 + 2]); if (sp > speed) { speed = sp; fastest = k; } }
                        tally.Fastest[fastest]++; tally.FastestSpeed[fastest] += speed;
                        if (man.State == FighterStates.Out) tally.AwakeOut++; else tally.AwakeDown++;
                        if (fastest == P.Head && BodyFaults.Measure(world, man, out BodyFault hf))
                        {
                            if (hf.ArmInHead > -0.01) tally.HeadByArm++;
                            if (hf.NeckOver > -0.03) tally.HeadAtRange++;
                            if (man.X[P.Head * 3 + 1] - man.Radius[P.Head] <= GroundContact.FloorUnder(world.Tables.Config, world.Arena, man.X[P.Head * 3 + 2], man.X[P.Head * 3], man.X[P.Head * 3 + 1], world.Memo) + 0.005) tally.HeadOnFloor++;
                            if (man.Body.Gear.HeadLocked) tally.HeadLocked++;
                            if (Math.Abs(man.V[P.Head * 3 + 1]) > 0.7 * speed) tally.HeadVertical++;
                        }
                        if (man.Clinch != null) tally.AwakeHeld++;
                    }
                    // The arms' unevenness: a man on his feet, at full detail, not striking, for three steps running.
                    bool steady = up && full && man.Punch == null && man.Mount == null && man.Clinch == null;
                    for (int k = 0; k < 4; k++) for (int axis = 0; axis < 3; axis++) now[k * 3 + axis] = man.X[arms[k] * 3 + axis] - man.X[P.Pelvis * 3 + axis];
                    if (steady && seenSteady[i] >= 2 && i % 4 == steps % 4)
                        for (int k = 0; k < 4; k++)
                        {
                            double ax = now[k * 3] - 2 * was[i][k * 3] + before[i][k * 3], ay = now[k * 3 + 1] - 2 * was[i][k * 3 + 1] + before[i][k * 3 + 1], az = now[k * 3 + 2] - 2 * was[i][k * 3 + 2] + before[i][k * 3 + 2];
                            tally.Jitter.Add((float)(Math.Sqrt(ax * ax + ay * ay + az * az) * 1000));
                        }
                    seenSteady[i] = steady ? seenSteady[i] + 1 : 0;
                    Array.Copy(was[i], before[i], 12);
                    Array.Copy(now, was[i], 12);
                    if (!sample || !BodyFaults.Measure(world, man, out BodyFault f)) continue;
                    int c = up ? (man.Mount != null ? 2 : full ? 0 : 1) : man.State == FighterStates.Rising ? 3 : Solver.Asleep(world.Tables, man) || (man.StillFor ?? 0) > 0.2 ? 5 : 4;
                    tally.Men[c]++;
                    double[] v =
                    {
                        f.ArmInTrunk - 0.02, f.ArmInTrunk - 0.05, f.LegInTrunk - 0.02, f.LegInTrunk - 0.05, f.ArmInHead - 0.02, f.LimbInLimb - 0.02, f.ElbowFold - 0.05, f.KneeFold - 0.05,
                        f.ElbowBack - 0.01, f.KneeBack - 0.01, f.ShoulderBehind - 0.1, f.ShoulderAcross - 0.1, f.Hip - 0.1, f.ArmTwist - 0.1, f.LegTwist - 0.1, f.NeckOver - 0.05, f.SpineTwist - 1.0, f.BelowGround - 0.01,
                    };
                    for (int k = 0; k < v.Length; k++) if (v[k] > 0) tally.Over[c, k]++;
                    if (c == 0 && (steps + i) % 7 == 0) { tally.Neck.Add((float)f.Neck); tally.Spine.Add((float)f.SpineTwist); }
                    if (c <= 2)
                    {
                        string kind = (man.Body.Inputs?.Style ?? "?") + " / " + (man.Weapon != null && man.Weapon.Held ? man.Weapon.Kind + (man.Weapon.TwoHanded ? " (two hands)" : "") : "empty") + (man.Mount != null ? " / mounted" : "");
                        if (!tally.ByKind.TryGetValue(kind, out long[] mine)) tally.ByKind[kind] = mine = new long[3];
                        mine[0]++; if (f.ArmInTrunk > 0.02) mine[1]++; if (f.ArmInTrunk > 0.05) mine[2]++;
                    }
                    // (3: an arm in his trunk at his first sample lying still, 1, or not, 0; 4: in some sample of the fall before it; 5: samples lying before the first with it.)
                    if (c == 4 || c == 3 || c <= 2)
                    {
                        string who = scene + " seed " + seed + " man " + man.Id;
                        if (c != 4) fellWith.Remove(who);
                        else if (f.ArmInTrunk > 0.02) fellWith.Add(who);
                    }
                    if (c == 5)
                    {
                        string who = scene + " seed " + seed + " man " + man.Id;
                        if (!tally.Lying.TryGetValue(who, out long[] lain)) { tally.Lying[who] = lain = new long[6]; lain[3] = f.ArmInTrunk > 0.02 ? 1 : 0; lain[4] = fellWith.Contains(who) ? 1 : 0; }
                        if (lain[1] == 0 && !(f.ArmInTrunk > 0.02)) lain[5]++;
                        lain[0]++;
                        if (f.ArmInTrunk > 0.02)
                        {
                            lain[1]++;
                            if (f.ArmInTrunk * 1000 > lain[2])
                            {
                                lain[2] = (long)(f.ArmInTrunk * 1000);
                                Fighter rider = man.Mount != null ? null : world.Fighters.FirstOrDefault(h => h != man && h.Mount == null && h.State != FighterStates.Up && Math.Abs(h.X[P.Pelvis * 3] - man.X[P.Pelvis * 3]) < 1 && Math.Abs(h.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2]) < 1);
                                tally.LyingHow[who] = (man.Body.Inputs?.Style ?? "?") + " " + man.State + " t=" + world.Time.ToString("0.0", CultureInfo.InvariantCulture) + " bone " + f.ArmBone + " side " + f.ArmSide.ToString("0.0", CultureInfo.InvariantCulture)
                                    + " hips y " + (man.X[P.Pelvis * 3 + 1] - (man.Lift ?? 0)).ToString("0.00", CultureInfo.InvariantCulture) + (Solver.Asleep(world.Tables, man) ? " asleep" : " awake") + (rider != null ? " another down within 1 m" : "");
                            }
                        }
                    }
                    if (f.ArmInTrunk > 0.06 && c == 0)
                        tally.Worst.Add((f.ArmInTrunk, scene + " seed " + seed + " t=" + world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " man " + man.Id + " " + (man.Body.Inputs?.Style ?? "?") + "/" + (man.Weapon?.Kind ?? "none")
                            + " bone " + f.ArmBone + " side " + f.ArmSide.ToString("0.0", CultureInfo.InvariantCulture) + (man.Punch != null ? " striking" : "") + " " + (f.ArmInTrunk * 100).ToString("0.0", CultureInfo.InvariantCulture) + "cm"));
                }
            }
            for (int i = 0; i < count && i < world.Fighters.Count; i++) if (downAt[i] >= 0 && !slept[i] && world.Time - downAt[i] > 3) tally.Restless++;
            tally.Worst.Sort((a, b) => b.depth.CompareTo(a.depth));
            if (tally.Worst.Count > 12) tally.Worst.RemoveRange(12, tally.Worst.Count - 12);
            tally.Winner = world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw";
            tally.Seconds = world.Time;
            return tally;

        }

        private static string Pct(long over, long of) => of == 0 ? "-" : (100.0 * over / of).ToString("0.00", CultureInfo.InvariantCulture);

        private static double At(List<float> sorted, double share) => sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, share * sorted.Count)];

        [Test, Timeout(14400000)]
        public void BodiesAreMeasured()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 4), every = Env("HACS_EVERY", 10);
            double most = Env("HACS_SECONDS", 120);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var tallies = new Tally[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j =>
            {
                tallies[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most, every);
            });
            var o = new StringBuilder();
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            var all = new Tally();
            o.Append("## bodies, ").Append(scenes.Length).Append(" scenes x ").Append(seeds).Append(" seeds, to ").Append(most).Append(" s\n\n### what the fights came to\n");
            for (int at = 0; at < scenes.Length; at++)
            {
                var own = Enumerable.Range(0, jobs.Count).Where(j => jobs[j].scene == at).Select(j => tallies[j]).ToList();
                var sum = new Tally();
                foreach (Tally t in own) { sum.Add(t); all.Add(t); }
                o.Append(scenes[at]).Append(": ").Append(string.Join(", ", own.GroupBy(t => t.Winner).OrderBy(g => g.Key).Select(g => g.Key + " " + g.Count()))).Append("; seconds ").Append(F(own.Average(t => t.Seconds)));
                o.Append("; events ").Append(string.Join(" ", sum.Events.Select(e => e.Key + "=" + e.Value))).Append('\n');
                o.Append("  arm in trunk >2cm / >5cm, % of man-samples: standing full ").Append(Pct(sum.Over[0, 0], sum.Men[0])).Append(" / ").Append(Pct(sum.Over[0, 1], sum.Men[0]))
                    .Append(", far ").Append(Pct(sum.Over[1, 0], sum.Men[1])).Append(" / ").Append(Pct(sum.Over[1, 1], sum.Men[1]))
                    .Append(", mounted ").Append(Pct(sum.Over[2, 0], sum.Men[2])).Append(" / ").Append(Pct(sum.Over[2, 1], sum.Men[2]))
                    .Append(", lying still ").Append(Pct(sum.Over[5, 0], sum.Men[5])).Append(" / ").Append(Pct(sum.Over[5, 1], sum.Men[5]));
                sum.Jitter.Sort();
                o.Append("; arms' unevenness mm p50 ").Append(F(At(sum.Jitter, 0.5))).Append(" p90 ").Append(F(At(sum.Jitter, 0.9))).Append(" p99 ").Append(F(At(sum.Jitter, 0.99))).Append(" of ").Append(sum.Jitter.Count).Append('\n');
            }
            o.Append("\n### all events\n").Append(string.Join(" ", all.Events.Select(e => e.Key + "=" + e.Value))).Append('\n');
            o.Append("\n### % of man-samples past each limit, by what the man is doing\n| limit | ").Append(string.Join(" | ", Classes)).Append(" |\n|---|").Append(string.Concat(Classes.Select(_ => "---|"))).Append('\n');
            o.Append("| man-samples | ").Append(string.Join(" | ", all.Men)).Append(" |\n");
            for (int k = 0; k < Columns.Length; k++)
            {
                o.Append("| ").Append(Columns[k]).Append(" | ");
                for (int c = 0; c < Classes.Length; c++) o.Append(Pct(all.Over[c, k], all.Men[c])).Append(" | ");
                o.Append('\n');
            }
            all.Jitter.Sort(); all.Settle.Sort(); all.Neck.Sort(); all.Spine.Sort();
            o.Append("\n### steadiness\nhands and elbows of a standing man not striking, change of their step's move (mm): median ").Append(F(At(all.Jitter, 0.5))).Append(", p90 ").Append(F(At(all.Jitter, 0.9)))
                .Append(", p99 ").Append(F(At(all.Jitter, 0.99))).Append(" (").Append(all.Jitter.Count).Append(" samples)\n");
            o.Append("a man down, seconds until he lies still: median ").Append(F(At(all.Settle, 0.5))).Append(", p90 ").Append(F(At(all.Settle, 0.9))).Append(", p99 ").Append(F(At(all.Settle, 0.99)))
                .Append("; went down ").Append(all.Fell).Append(", lay still ").Append(all.Settle.Count).Append(", still moving after 3 s at the end ").Append(all.Restless).Append('\n');
            o.Append("limp over 3 s and not asleep, samples: down ").Append(all.AwakeDown).Append(", out ").Append(all.AwakeOut).Append(", of them held ").Append(all.AwakeHeld).Append("; fastest part (count, mean m/s):");
            for (int k = 0; k < P.Count; k++) if (all.Fastest[k] > 0) o.Append(' ').Append(k).Append('=').Append(all.Fastest[k]).Append('@').Append(F(all.FastestSpeed[k] / all.Fastest[k]));
            o.Append("; head fastest: by a forearm ").Append(all.HeadByArm).Append(", at the neck's range ").Append(all.HeadAtRange).Append(", on the floor ").Append(all.HeadOnFloor).Append(", locked ").Append(all.HeadLocked).Append(", moving up and down ").Append(all.HeadVertical);
            o.Append('\n');
            o.Append("standing, full: neck's angle p50 ").Append(F(At(all.Neck, 0.5))).Append(" p99 ").Append(F(At(all.Neck, 0.99))).Append(" p99.9 ").Append(F(At(all.Neck, 0.999))).Append(" max ").Append(F(At(all.Neck, 1)))
                .Append("; spine's turn p50 ").Append(F(At(all.Spine, 0.5))).Append(" p99 ").Append(F(At(all.Spine, 0.99))).Append(" p99.9 ").Append(F(At(all.Spine, 0.999))).Append(" max ").Append(F(At(all.Spine, 1))).Append('\n');
            o.Append("\n### at each shot loosed, by weapon: shots, his hands apart (m) median and p10, the nearer hand from his head's middle (m) median and p90\n");
            foreach (var e in all.Draws.Where(e => e.Value[0].Count >= 5))
            {
                e.Value[0].Sort(); e.Value[1].Sort();
                o.Append(e.Key).Append(": ").Append(e.Value[0].Count).Append(", ").Append(F(At(e.Value[0], 0.5))).Append(", ").Append(F(At(e.Value[0], 0.1))).Append(", ").Append(F(At(e.Value[1], 0.5))).Append(", ").Append(F(At(e.Value[1], 0.9))).Append('\n');
            }
            o.Append("\n### arm in trunk by style and weapon, on his feet or mounted: man-samples, % >2cm, % >5cm\n");
            foreach (var e in all.ByKind.Where(e => e.Value[0] >= 50).OrderByDescending(e => (double)e.Value[2] / e.Value[0]))
                o.Append(e.Key).Append(": ").Append(e.Value[0]).Append(", ").Append(Pct(e.Value[1], e.Value[0])).Append(", ").Append(Pct(e.Value[2], e.Value[0])).Append('\n');
            o.Append("\n### men lying still: ").Append(all.Lying.Count).Append(" men, ").Append(all.Lying.Values.Sum(v => v[0])).Append(" samples; with an arm over 2 cm in the trunk: ").Append(all.Lying.Count(e => e.Value[1] > 0)).Append(" men, ").Append(all.Lying.Values.Sum(v => v[1])).Append(" samples\n");
            o.Append("of the men with it: in the trunk already at the first sample lying still ").Append(all.Lying.Count(e => e.Value[1] > 0 && e.Value[3] > 0)).Append(" (of them with it in the fall too ").Append(all.Lying.Count(e => e.Value[1] > 0 && e.Value[3] > 0 && e.Value[4] > 0))
                .Append("); only later, while lying ").Append(all.Lying.Count(e => e.Value[1] > 0 && e.Value[3] == 0)).Append("; men who had it in the fall and not lying ").Append(all.Lying.Count(e => e.Value[1] == 0 && e.Value[4] > 0)).Append('\n');
            foreach (var e in all.Lying.Where(e => e.Value[1] > 0).OrderByDescending(e => e.Value[1]).Take(40)) o.Append("- ").Append(e.Key).Append(": ").Append(e.Value[1]).Append(" of ").Append(e.Value[0]).Append(" samples, deepest ").Append(e.Value[2]).Append(" mm; at first lying ").Append(e.Value[3] > 0 ? "yes" : "no, after " + e.Value[5] + " samples").Append(e.Value[4] > 0 ? ", in the fall yes; " : ", in the fall no; ").Append(all.LyingHow[e.Key]).Append('\n');
            all.Worst.Sort((a, b) => b.depth.CompareTo(a.depth));
            o.Append("\n### worst, standing at full detail\n");
            foreach (var w in all.Worst.Take(30)) o.Append(w.what).Append('\n');
            TestContext.Progress.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, o.ToString());
        }
    }
}
