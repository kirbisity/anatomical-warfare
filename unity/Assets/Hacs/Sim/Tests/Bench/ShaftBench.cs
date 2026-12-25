// A measurement, not a test: how often a weapon lies inside the other man's trunk, by what part of it (the head past strikeFrom, or the
// haft) and by what its stroke is doing, and whether a blow of that weapon was told on him while it lay there.
// dotnet test unity/dotnet-sim -c Release --filter Name~WeaponsInTrunksAreCounted, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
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
    public class ShaftBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static readonly string[] Parts = { "head", "haft" };
        private static readonly string[] Strokes = { "striking", "struck or spent", "no stroke" };
        private const double Deep = 0.03;

        private sealed class Lie { public int Part, Stroke, Steps; public double Deepest, From, Nearest = double.PositiveInfinity, Furthest; public bool Told; public string Who, States = ""; }

        private sealed class Tally
        {
            public long ArmedSteps;
            public readonly long[,] Steps = new long[2, 3];
            public readonly List<Lie> Lies = new List<Lie>();
            public long Landed, Thrown;
            public string Designs;
            public double Seconds, StatThrown, StatLanded, StatBlocked;
            public int Red, Blue;
            public long HaftSteps, HeadSteps, HaftDeep, HeadDeep, HaftDeepSolid;
            public double HaftDepth;
        }

        private static double Gap(double[] a, int ai, int bi, double[] p, double[] q, out double along)
        {
            double[] pair = { p[0], p[1], p[2], q[0], q[1], q[2], a[ai * 3], a[ai * 3 + 1], a[ai * 3 + 2], a[bi * 3], a[bi * 3 + 1], a[bi * 3 + 2] };
            // (where along the weapon the trunk's axis is nearest: sampled, the bench's own)
            double best = double.PositiveInfinity; along = 0;
            for (int k = 0; k <= 20; k++)
            {
                double t = k / 20.0;
                double x = p[0] + (q[0] - p[0]) * t, y = p[1] + (q[1] - p[1]) * t, z = p[2] + (q[2] - p[2]) * t;
                double d = Capsules.GapToSegment(x, y, z, pair[6], pair[7], pair[8], pair[9], pair[10], pair[11]);
                if (d < best) { best = d; along = t; }
            }
            return Contacts.SegmentsGap(pair);
        }

        private static Tally Fought(string scene, int seed, double most)
        {
            // ("red:blue@place": the menu's own duel at that place, as the film's seed pick fights it (Player/DuelPick): a 3 s face-off, the host's tick.)
            int place = scene.IndexOf('@');
            World world;
            ControlPlay play = null;
            SimHost sim;
            if (place > 0)
            {
                string[] sides = scene.Substring(0, place).Split(':');
                LiveHostData data = BigBattleBench.HostData.Value;
                GameBout made;
                lock (BigBattleBench.HostData) made = GameEntries.Create(GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"" + sides[0] + "\"],\"blue\":[\"" + sides[1] + "\"],\"place\":\"" + scene.Substring(place + 1) + "\",\"faceOff\":3}"), seed, data.Game, data.Modes.Of("versus"), -1);
                world = made.World;
                sim = new SimHost(data.Play.Fresh(), world, () => 0, made.Setup.Mode, null, null, 600) { FaceOff = 3 };
            }
            else world = BodyDumpBench.Started(scene, seed, out play, out sim);
            var tally = new Tally();
            tally.Designs = world.Fighters[0].Body.Inputs.Outfit.Design + "/" + world.Fighters[1].Body.Inputs.Outfit.Design;
            var open = new Dictionary<string, Lie>();
            int read = 0;
            double? decided = null;
            var told = new List<(double At, double By, double On)>();
            while (world.Time < most && (decided == null || world.Time < decided + 4))
            {
                if (play == null) sim.Tick(new HostTick { Dt = 1 / 60.0, Speed = 1 });
                else
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    BattleEnd.JudgeBattle(play.Ai, world);
                }
                if (world.Verdict != null && decided == null) decided = world.Time;
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind == "landed" || e.Kind == "glance" || e.Kind == "blocked" || e.Kind == "beatenThrough" || e.Kind == "lodged")
                    {
                        if (e.Kind == "landed") tally.Landed++;
                        if (e.Attacker.HasValue && e.Defender.HasValue) told.Add((world.Time, e.Attacker.Value, e.Defender.Value));
                    }
                }
                foreach (Fighter man in world.Fighters)
                {
                    if (man.State != FighterStates.Up) continue;
                    Arms.HeldPair(man, out Weapon first, out Weapon second);
                    for (int w = 0; w < 2; w++)
                    {
                        Weapon weapon = w == 0 ? first : second;
                        if (weapon == null || weapon.Tip == null || weapon.Spec.Rope != null) continue;
                        tally.ArmedSteps++;
                        int hand = weapon.Main == "l" ? P.LHand : P.RHand;
                        double[] grip = { man.X[hand * 3], man.X[hand * 3 + 1], man.X[hand * 3 + 2] };
                        double length = Math.Sqrt(Math.Pow(weapon.Tip[0] - grip[0], 2) + Math.Pow(weapon.Tip[1] - grip[1], 2) + Math.Pow(weapon.Tip[2] - grip[2], 2));
                        Punch stroke = Arms.StrokeOf(man, weapon);
                        int doing = stroke == null ? 2 : stroke.Landed || stroke.Stopped == true || stroke.T > Wounding.StrikeLiveUntil(stroke.Spec) ? 1 : 0;
                        foreach (Fighter other in world.Fighters)
                        {
                            if (other == man || other.Corner == man.Corner || other.State == FighterStates.Out) continue;
                            if (Math.Abs(other.X[P.Pelvis * 3] - grip[0]) > 4 || Math.Abs(other.X[P.Pelvis * 3 + 2] - grip[2]) > 4) continue;
                            double radius = 0.12;
                            // (the trunk a blade meets: bladeCapsules')
                            foreach (CapsuleCacheList capsule in Capsules.BladeCapsules(world.Tables, other)) if (capsule.Key == "trunk") { radius = capsule.Radius; break; }
                            double gap = Gap(other.X, P.Pelvis, P.Neck, grip, weapon.Tip, out double along);
                            double deep = radius - gap;
                            string key = man.Id + ">" + other.Id + ":" + w;
                            if (deep < Deep)
                            {
                                if (open.TryGetValue(key, out Lie done)) { open.Remove(key); tally.Lies.Add(done); }
                                continue;
                            }
                            int part = along * length >= (weapon.Spec.StrikeFrom ?? 0) ? 0 : 1;
                            tally.Steps[part, doing]++;
                            // (past 7 cm the weapon's line is through the middle half of him; and the depth summed, cm steps)
                            if (deep > 0.07) { if (part == 1) { tally.HaftDeep++; if (doing != 0) tally.HaftDeepSolid++; } else tally.HeadDeep++; }
                            if (part == 1) tally.HaftDepth += deep * 100;
                            if (!open.TryGetValue(key, out Lie lie)) open[key] = lie = new Lie { Part = part, Stroke = doing, From = world.Time, Who = scene + " seed " + seed + " t " + world.Time.ToString("0.00", CultureInfo.InvariantCulture) + " " + man.Id + ">" + other.Id };
                            lie.Steps++;
                            lie.Deepest = Math.Max(lie.Deepest, deep);
                            if (part == 1) lie.Part = 1;
                            lie.Stroke = Math.Min(lie.Stroke, doing);
                            // (where along the weapon from the grip, m, and what the two men were at)
                            lie.Nearest = Math.Min(lie.Nearest, along * length);
                            lie.Furthest = Math.Max(lie.Furthest, along * length);
                            string states = man.State + (weapon.TwoHanded ? "/two hands" : "/one hand") + " on " + other.State + (other.Mount != null ? " mounted" : "");
                            if (!lie.States.Contains(states)) lie.States += (lie.States.Length > 0 ? ", " : "") + states;
                        }
                    }
                }
                // (a blow told by that man on that man while it lay there, or a quarter second either side)
                foreach (var each in open) Mark(each.Value, each.Key, told, world.Time);
            }
            foreach (var each in open) tally.Lies.Add(each.Value);
            tally.Seconds = world.Time;
            foreach (Fighter man in world.Fighters) { tally.StatThrown += man.Stats.Thrown; tally.StatLanded += man.Stats.Landed; tally.StatBlocked += man.Stats.Blocked; }
            bool redUp = world.Fighters[0].State != FighterStates.Out, blueUp = world.Fighters[1].State != FighterStates.Out;
            if (redUp && !blueUp) tally.Red++; else if (blueUp && !redUp) tally.Blue++;
            return tally;
        }

        private static void Mark(Lie lie, string key, List<(double At, double By, double On)> told, double now)
        {
            if (lie.Told) return;
            string pair = key.Substring(0, key.IndexOf(':'));
            for (int i = told.Count - 1; i >= 0 && told[i].At > lie.From - 0.25; i--)
                if (told[i].By + ">" + told[i].On == pair) { lie.Told = true; return; }
        }

        [Test, Timeout(14400000)]
        public void WeaponsInTrunksAreCounted()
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
            o.Append("## weapons lying more than 3 cm inside the other man's trunk (grip to tip against pelvis to neck), ").Append(seeds).Append(" seeds to ").Append(most).Append(" s\n\n");
            o.Append("| scene | armed man-steps | landed | lies | of them 0.1 s and longer | longest s | no blow told | head: striking / struck or spent / no stroke (steps) | haft: the same |\n|---|---|---|---|---|---|---|---|---|\n");
            var worst = new List<Lie>();
            for (int at = 0; at < scenes.Length; at++)
            {
                long armed = 0, landed = 0;
                var steps = new long[2, 3];
                var lies = new List<Lie>();
                for (int j = 0; j < jobs.Count; j++)
                {
                    if (jobs[j].scene != at) continue;
                    armed += tallies[j].ArmedSteps; landed += tallies[j].Landed; lies.AddRange(tallies[j].Lies);
                    for (int a = 0; a < 2; a++) for (int b = 0; b < 3; b++) steps[a, b] += tallies[j].Steps[a, b];
                }
                var longOnes = lies.Where(l => l.Steps >= 6).ToList();
                o.Append("| ").Append(scenes[at]).Append(" | ").Append(armed).Append(" | ").Append(landed).Append(" | ").Append(lies.Count).Append(" | ").Append(longOnes.Count).Append(" | ")
                    .Append((lies.Count == 0 ? 0 : lies.Max(l => l.Steps) / 60.0).ToString("0.00", CultureInfo.InvariantCulture)).Append(" | ").Append(longOnes.Count(l => !l.Told)).Append(" of the long | ")
                    .Append(steps[0, 0]).Append(" / ").Append(steps[0, 1]).Append(" / ").Append(steps[0, 2]).Append(" | ").Append(steps[1, 0]).Append(" / ").Append(steps[1, 1]).Append(" / ").Append(steps[1, 2]).Append(" |\n");
                worst.AddRange(longOnes.OrderByDescending(l => l.Steps).Take(6));
            }
            if (only > 0)
            {
                worst.Clear();
                foreach (Tally tally in tallies) { o.Append("designs ").Append(tally.Designs).Append('\n'); worst.AddRange(tally.Lies.Where(l => l.Steps >= 2).OrderBy(l => l.From)); }
            }
            o.Append("\n### the fights\n| scene | seconds fought | red wins / blue wins | thrown | landed | blocked | thrown a minute | landed of thrown % | haft steps inside | head steps inside | lies of 0.1 s and longer | haft steps past 7 cm | of them not striking | haft depth summed, cm steps | head steps past 7 cm |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            for (int at = 0; at < scenes.Length; at++)
            {
                double seconds = 0, thrown = 0, hit = 0, blocked = 0;
                int red = 0, blue = 0, longLies = 0;
                long haft = 0, head = 0, haftDeep = 0, headDeep = 0, haftDeepSolid = 0;
                double depth = 0;
                for (int j = 0; j < jobs.Count; j++)
                {
                    if (jobs[j].scene != at) continue;
                    Tally t = tallies[j];
                    seconds += t.Seconds; thrown += t.StatThrown; hit += t.StatLanded; blocked += t.StatBlocked; red += t.Red; blue += t.Blue;
                    for (int b = 0; b < 3; b++) { head += t.Steps[0, b]; haft += t.Steps[1, b]; }
                    longLies += t.Lies.Count(l => l.Steps >= 6);
                    haftDeep += t.HaftDeep; headDeep += t.HeadDeep; haftDeepSolid += t.HaftDeepSolid; depth += t.HaftDepth;
                }
                o.Append("| ").Append(scenes[at]).Append(" | ").Append(seconds.ToString("0", CultureInfo.InvariantCulture)).Append(" | ").Append(red).Append(" / ").Append(blue).Append(" | ").Append(thrown).Append(" | ").Append(hit).Append(" | ").Append(blocked)
                    .Append(" | ").Append((thrown / Math.Max(1, seconds) * 60).ToString("0.0", CultureInfo.InvariantCulture)).Append(" | ").Append((100 * hit / Math.Max(1, thrown)).ToString("0.0", CultureInfo.InvariantCulture))
                    .Append(" | ").Append(haft).Append(" | ").Append(head).Append(" | ").Append(longLies).Append(" | ").Append(haftDeep).Append(" | ").Append(haftDeepSolid).Append(" | ").Append(depth.ToString("0", CultureInfo.InvariantCulture)).Append(" | ").Append(headDeep).Append(" |\n");
            }
            o.Append("\n### the longest\n");
            foreach (Lie lie in worst) o.Append(lie.Who).Append(": ").Append((lie.Steps / 60.0).ToString("0.00", CultureInfo.InvariantCulture)).Append(" s, ").Append(Parts[lie.Part]).Append(", ").Append(Strokes[lie.Stroke]).Append(", deepest ")
                .Append((lie.Deepest * 100).ToString("0", CultureInfo.InvariantCulture)).Append(" cm, ").Append(lie.Told ? "a blow told" : "no blow told")
                .Append(", ").Append(lie.Nearest.ToString("0.00", CultureInfo.InvariantCulture)).Append(" to ").Append(lie.Furthest.ToString("0.00", CultureInfo.InvariantCulture)).Append(" m from the grip, ").Append(lie.States).Append('\n');
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, o.ToString());
            TestContext.WriteLine(o.ToString());
        }
    }
}
