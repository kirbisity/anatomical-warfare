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
    /// What becomes of the blows men throw, per man-second with an enemy in reach (2.5 m, hips to hips): begun, given up before the arm was out, stopped,
    /// swung and not landed, landed; by weapon and move; with how near the striking hand (or the weapon's tip) came to its mark, how straight the arm
    /// got, and the hand's top speed. A measurement, never a check. Run by name: <c>--filter Name~StrikesAreCounted</c>, HACS_SCENES, HACS_SEEDS (4),
    /// HACS_SECONDS (120), HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class StrikesBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private const double Reach = 2.5;

        private sealed class Row
        {
            public long Begun, GivenUp, Stopped, Swung, Landed;
            public double Near, Straight, Speed, Out;
            public long Ended, Gaps, Fires;
            public double Lasted, Gap, FiredAt;
        }

        private sealed class Tally
        {
            public double InReach, Up;
            /// <summary>Per corner: seconds up, down, rising; falls; and for a man with a hand weapon and an enemy in reach: seconds, striking, resting
            /// (cooldown), flinching, staggered, free; summed distance to the nearest enemy, stamina and wind.</summary>
            public readonly double[,] Side = new double[4, 13];
            public readonly SortedDictionary<string, Row> Rows = new SortedDictionary<string, Row>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, long> Events = new SortedDictionary<string, long>(StringComparer.Ordinal);
            public Row Of(string key) { if (!Rows.TryGetValue(key, out Row r)) Rows[key] = r = new Row(); return r; }
        }

        private static Tally Fought(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var tally = new Tally();
            int count = world.Fighters.Count, read = 0;
            var held = new Punch[count];
            var key = new string[count];
            var near = new double[count];
            var straight = new double[count];
            var wasOut = new bool[count];
            var wasUp = new bool[count];
            var began = new double[count];
            var ended = new double[count];
            var fired = new bool[count];
            for (int i = 0; i < count; i++) ended[i] = double.NaN;
            double? decided = null;
            const double dt = 1.0 / 60;
            while (world.Time < most && (decided == null || world.Time < decided + 2))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    string kind = e.Kind ?? "?";
                    if (kind == "fell" || kind == "stopped" || kind == "knockdown" || kind == "knockout" || kind == "killed")
                    {
                        Fighter who = null;
                        double? id = e.Defender ?? e.Fighter;
                        foreach (Fighter f in world.Fighters) if (f.Id == id) { who = f; break; }
                        kind = kind + (kind == "fell" && e.Effects != null && e.Effects.Count > 0 ? " (" + e.Effects[0] + ")" : "") + " " + (who?.Corner ?? "?") + " " + (who?.Style ?? "?") + (who != null && who.Punch != null ? " striking" : "");
                    }
                    if (kind == "broken")
                    {
                        Fighter who = null;
                        foreach (Fighter f in world.Fighters) if (f.Id == e.Fighter) { who = f; break; }
                        bool struck = false;
                        if (who != null) for (int k = 0; k < who.HitAt.Length; k++) if (who.HitAt[k] > world.Time - 0.5) struck = true;
                        kind = "broken " + e.Joint + " " + (who?.State ?? "?") + (struck ? " struck" : "");
                    }
                    if (kind == "trampled" || kind == "trodden")
                    {
                        Fighter who = null;
                        double? id = kind == "trampled" ? e.Fighter : e.Defender;
                        foreach (Fighter f in world.Fighters) if (f.Id == id) { who = f; break; }
                        kind = kind + " " + (who?.Corner ?? "?") + " " + (who?.State ?? "?") + (who?.Crawling == true ? " crawling" : "") + (e.Fell == true ? " fell" : "") + (e.Harmed == true ? " harmed" : "");
                    }
                    if (kind == "impact") kind = "impact " + (e.Effects != null && e.Effects.Count > 0 ? e.Effects[0].Replace(' ', '_') : "");
                    tally.Events[kind] = (tally.Events.TryGetValue(kind, out long n) ? n : 0) + 1;
                    // (when: the opening's arrows, the horses' coming, the falls, by half minutes)
                    string root = e.Kind ?? "?";
                    if (root == "loosed" || root == "arrow" || root == "trampled" || root == "horseHit" || root == "fell" || root == "landed" || root == "unhorsed" || root == "horseDown")
                    {
                        if (root == "loosed") { Fighter by = null; foreach (Fighter f in world.Fighters) if (f.Id == e.Attacker) { by = f; break; } root = "loosed-" + (by?.Detail ?? "full") + (by?.Mount != null ? "-mounted" : ""); }
                        string when = "when " + root + " " + ((int)(world.Time / 30) * 30).ToString("000");
                        tally.Events[when] = (tally.Events.TryGetValue(when, out long m) ? m : 0) + 1;
                    }
                }
                for (int i = 0; i < count && i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Body?.Gear == null || man.Body.Gear.Machine) continue;
                    bool full = man.Detail == FighterDetails.Full || man.Detail == null;
                    int c = man.Corner == "red" ? 0 : 1;
                    if (man.State == FighterStates.Up) tally.Side[c, 0] += dt; else if (man.State == FighterStates.Down) tally.Side[c, 1] += dt; else if (man.State == FighterStates.Rising) tally.Side[c, 2] += dt;
                    if (wasUp[i] && man.State == FighterStates.Down) tally.Side[c, 3]++;
                    wasUp[i] = man.State == FighterStates.Up;
                    if (man.State == FighterStates.Up && full)
                    {
                        tally.Up += dt;
                        bool reach = false;
                        double nearest = Reach * Reach;
                        foreach (Fighter other in world.Fighters)
                        {
                            if (other.Corner == man.Corner || other.State == FighterStates.Out || other.Dormant == true) continue;
                            double dx = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2];
                            if (dx * dx + dz * dz < nearest) { reach = true; nearest = dx * dx + dz * dz; }
                        }
                        if (reach) tally.InReach += dt;
                        bool hand = man.Weapon != null && man.Weapon.Held && !(man.Weapon.Kind ?? "").ToLowerInvariant().Contains("bow");
                        if (reach && hand)
                        {
                            tally.Side[c, 4] += dt;
                            if (man.Punch != null) tally.Side[c, 5] += dt;
                            else if (man.Flinch > 0) tally.Side[c, 7] += dt;
                            else if (man.Stagger > 0) tally.Side[c, 8] += dt;
                            else if (man.Cooldown > 0) tally.Side[c, 6] += dt;
                            else tally.Side[c, 9] += dt;
                            tally.Side[c, 10] += Math.Sqrt(nearest) * dt; tally.Side[c, 11] += man.Stamina * dt; tally.Side[c, 12] += man.WindDebt * dt;
                        }
                    }
                    Punch now = man.State == FighterStates.Up && full ? man.Punch : null;
                    if (!ReferenceEquals(now, held[i]))
                    {
                        Punch was = held[i];
                        if (was != null)
                        {
                            Row row = tally.Of(key[i]);
                            if (was.Landed) row.Landed++;
                            else if (was.Stopped == true) row.Stopped++;
                            else if (!wasOut[i]) row.GivenUp++;
                            else row.Swung++;
                            row.Lasted += world.Time - began[i]; ended[i] = world.Time;
                            row.Ended++; row.Near += near[i]; row.Straight += straight[i]; row.Speed += was.PeakSpeed ?? 0; if (wasOut[i]) row.Out++;
                        }
                        held[i] = now;
                        if (now != null)
                        {
                            key[i] = (man.Weapon != null && man.Weapon.Held ? man.Weapon.Kind + (man.Weapon.TwoHanded ? " (2h)" : "") : "empty") + " / " + (now.TypeValue ?? "?") + (man.Mount != null ? " / mounted" : "");
                            tally.Of(key[i]).Begun++;
                            if (!double.IsNaN(ended[i]) && world.Time - ended[i] < 30) { tally.Of(key[i]).Gap += world.Time - ended[i]; tally.Of(key[i]).Gaps++; }
                            began[i] = world.Time; fired[i] = false;
                            near[i] = 9; straight[i] = 0; wasOut[i] = false;
                        }
                    }
                    if (now == null) continue;
                    if (!fired[i] && now.Fired == true) { fired[i] = true; Row r = tally.Of(key[i]); r.Fires++; r.FiredAt += world.Time - began[i]; }
                    if (now.Spec?.ExtendUntil != null && now.T >= now.Spec.ExtendUntil.Value) wasOut[i] = true;
                    double[] at = now.At ?? now.Aim;
                    if (at != null && at.Length >= 3)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            int hand = (side == 0 ? P.LHand : P.RHand) * 3;
                            double d = Math.Sqrt(Sq(man.X[hand] - at[0]) + Sq(man.X[hand + 1] - at[1]) + Sq(man.X[hand + 2] - at[2]));
                            if (d < near[i]) near[i] = d;
                        }
                        if (man.Weapon != null && man.Weapon.Held && man.Weapon.Tip != null)
                        {
                            double d = Math.Sqrt(Sq(man.Weapon.Tip[0] - at[0]) + Sq(man.Weapon.Tip[1] - at[1]) + Sq(man.Weapon.Tip[2] - at[2]));
                            if (d < near[i]) near[i] = d;
                        }
                    }
                    Lengths L = man.Body.Lengths;
                    for (int side = 0; side < 2; side++)
                    {
                        int hand = (side == 0 ? P.LHand : P.RHand) * 3, shoulder = (side == 0 ? P.LShoulder : P.RShoulder) * 3;
                        double d = Math.Sqrt(Sq(man.X[hand] - man.X[shoulder]) + Sq(man.X[hand + 1] - man.X[shoulder + 1]) + Sq(man.X[hand + 2] - man.X[shoulder + 2])) / (L.UpperArm + L.ForearmToFist);
                        if (d > straight[i]) straight[i] = d;
                    }
                }
            }
            tally.Events["ended " + (world.Verdict == null ? "undecided" : "decided")] = 1;
            tally.Events["seconds"] = (long)world.Time;
            return tally;
        }

        private static double Sq(double v) => v * v;

        [Test, Timeout(14400000)]
        public void StrikesAreCounted()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "agincourt").Split(',');
            int seeds = Env("HACS_SEEDS", 4);
            double most = Env("HACS_SECONDS", 120);
            _ = BigBattleBench.HostData.Value;
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var each = new Tally[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => each[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most));
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            var o = new StringBuilder("## blows, " + seeds + " seeds, to " + most + " s\n");
            for (int at = 0; at < scenes.Length; at++)
            {
                var sum = new Tally();
                for (int j = 0; j < jobs.Count; j++)
                {
                    if (jobs[j].scene != at) continue;
                    sum.InReach += each[j].InReach; sum.Up += each[j].Up;
                    for (int c = 0; c < 4; c++) for (int k = 0; k < 13; k++) sum.Side[c, k] += each[j].Side[c, k];
                    foreach (var e in each[j].Events) sum.Events[e.Key] = (sum.Events.TryGetValue(e.Key, out long n) ? n : 0) + e.Value;
                    foreach (var e in each[j].Rows)
                    {
                        Row r = sum.Of(e.Key), v = e.Value;
                        r.Begun += v.Begun; r.GivenUp += v.GivenUp; r.Stopped += v.Stopped; r.Swung += v.Swung; r.Landed += v.Landed; r.Near += v.Near; r.Straight += v.Straight; r.Speed += v.Speed; r.Out += v.Out; r.Ended += v.Ended; r.Gaps += v.Gaps; r.Fires += v.Fires; r.Lasted += v.Lasted; r.Gap += v.Gap; r.FiredAt += v.FiredAt;
                    }
                }
                var all = new Row();
                foreach (Row v in sum.Rows.Values) { all.Begun += v.Begun; all.GivenUp += v.GivenUp; all.Stopped += v.Stopped; all.Swung += v.Swung; all.Landed += v.Landed; all.Near += v.Near; all.Straight += v.Straight; all.Speed += v.Speed; all.Out += v.Out; all.Ended += v.Ended; all.Gaps += v.Gaps; all.Fires += v.Fires; all.Lasted += v.Lasted; all.Gap += v.Gap; all.FiredAt += v.FiredAt; }
                o.Append("\n### ").Append(scenes[at]).Append(": man-seconds up (full detail) ").Append(F(sum.Up)).Append(", with an enemy in reach ").Append(F(sum.InReach)).Append("\n");
                o.Append("events: ").Append(string.Join(" ", sum.Events.Select(e => e.Key + "=" + e.Value))).Append("\n");
                for (int c = 0; c < 4; c++)
                {
                    if (sum.Side[c, 0] + sum.Side[c, 1] <= 0) continue;
                    double m = Math.Max(1e-9, sum.Side[c, 4]);
                    o.Append(c == 0 ? "red" : "blue").Append(": up ").Append(F(sum.Side[c, 0])).Append(" s, down ").Append(F(sum.Side[c, 1])).Append(", rising ").Append(F(sum.Side[c, 2])).Append(", falls ").Append(sum.Side[c, 3])
                        .Append("; hand weapon and an enemy in reach ").Append(F(sum.Side[c, 4])).Append(" s: striking ").Append(F(100 * sum.Side[c, 5] / m)).Append(" %, resting ").Append(F(100 * sum.Side[c, 6] / m))
                        .Append(", flinching ").Append(F(100 * sum.Side[c, 7] / m)).Append(", staggered ").Append(F(100 * sum.Side[c, 8] / m)).Append(", free ").Append(F(100 * sum.Side[c, 9] / m))
                        .Append("; nearest enemy ").Append(F(sum.Side[c, 10] / m)).Append(" m, stamina ").Append(F(sum.Side[c, 11] / m)).Append(", wind debt ").Append(F(sum.Side[c, 12] / m)).Append("\n");
                }
                o.Append("| weapon / move | begun | per man-s in reach | given up % | stopped % | swung, not landed % | landed % | nearest to mark m | arm's reach share | hand top m/s | lasts s | let go at s | let go % | wait before s |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
                void Line(string name, Row v)
                {
                    double n = Math.Max(1, v.Ended);
                    o.Append("| ").Append(name).Append(" | ").Append(v.Begun).Append(" | ").Append((v.Begun / Math.Max(1e-9, sum.InReach)).ToString("0.000", CultureInfo.InvariantCulture)).Append(" | ")
                        .Append(F(100 * v.GivenUp / n)).Append(" | ").Append(F(100 * v.Stopped / n)).Append(" | ").Append(F(100 * v.Swung / n)).Append(" | ").Append(F(100 * v.Landed / n)).Append(" | ")
                        .Append(F(v.Near / n)).Append(" | ").Append(F(v.Straight / n)).Append(" | ").Append(F(v.Speed / n)).Append(" | ").Append(F(v.Lasted / n)).Append(" | ").Append(F(v.FiredAt / Math.Max(1, v.Fires))).Append(" | ").Append(F(100.0 * v.Fires / Math.Max(1, v.Begun))).Append(" | ").Append(F(v.Gap / Math.Max(1, v.Gaps))).Append(" |\n");
                }
                Line("ALL", all);
                foreach (var e in sum.Rows.OrderByDescending(e => e.Value.Begun).Take(18)) Line(e.Key, e.Value);
            }
            TestContext.Out.WriteLine(o.ToString());
            string file = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(file)) File.AppendAllText(file, o.ToString());
        }
    }
}
