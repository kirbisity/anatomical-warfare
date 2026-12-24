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
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// What a watched battle comes to over many seeds: who wins, the losses of each side, where arrows went through and what killed. A measurement, never a check and never a
    /// target (outcomes follow the men, their armour and the ground). Run by name: <c>dotnet test unity/dotnet-sim -c Release --filter Name~ABattleOverManySeeds</c>, with
    /// HACS_BATTLE (agincourt; customN: N men), HACS_SEEDS (20), HACS_SECONDS (240) and HACS_BENCH_OUT for the file the lines are added to.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class AgincourtBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private sealed class Outcome
        {
            public string Winner;
            public double Seconds, Milliseconds;
            public readonly SortedDictionary<string, int> Counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public void Add(string key, int by = 1) => Counts[key] = (Counts.TryGetValue(key, out int was) ? was : 0) + by;
        }

        private static string Part(string key) => key != null && key.Length > 1 && (key[0] == 'l' || key[0] == 'r') && char.IsUpper(key[1]) ? key.Substring(1) : key ?? "none";

        // (his kit as the counts name it: the outfit's set)
        private static string KitOf(World world, Fighter fighter)
        {
            OutfitWorn worn = Outfits.OutfitOf(world.Tables, world.Memo, fighter.Body.Inputs);
            return worn.Kind + ":" + worn.SetKey;
        }

        private static Outcome Fought(string battle, int seed, double most)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + (battle.StartsWith("custom", StringComparison.Ordinal)
                ? "{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(int.Parse(battle.Substring(6), CultureInfo.InvariantCulture) / 2) + "}"
                : "{\"mode\":\"battle\",\"key\":\"" + battle + "\"}") + ",\"seed\":" + seed + ",\"playAs\":-1}");
            // (the content's own caches are filled as a battle is made: one at a time; the fights then share nothing)
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start");
            World world = host.World;
            SimHost sim = host.Host;
            ControlPlay play = BigBattleBench.HostData.Value.Play.Fresh();
            var outcome = new Outcome();
            string[] kits = world.Fighters.Select(fighter => fighter.Corner + " " + KitOf(world, fighter)).ToArray();
            foreach (string kit in kits) outcome.Add(kit + " men");
            int read = 0;
            var met = new HashSet<double>();
            // (how long each man on his feet has stood at a wall's face, no enemy near him, going nowhere: a man stuck)
            var held = new double[world.Fighters.Count];
            // (Agincourt's French on foot by the rank they began in, the foremost first, twelve to a rank: how deep in the mud each stood on the way and when he met the enemy, his wind then.)
            var rank = new Dictionary<double, int>();
            if (battle == "agincourt")
                foreach (var each in world.Fighters.Where(f => f.Corner == "red" && f.Mount == null).OrderByDescending(f => f.Root[0]).Select((f, i) => (f.Id, i / 12 + 1))) rank[each.Id] = each.Item2;
            var where = world.Fighters.Select(f => (double[])f.Root.Clone()).ToArray();
            GridWorks works = Hacs.Sim.Physics.FieldWorks.WorksOf(world.Memo, world.Arena);
            int steps = 0;
            var watch = new System.Diagnostics.Stopwatch();
            while (world.Time < most && world.Verdict == null)
            {
                watch.Start();
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                watch.Stop();
                // (the men ordered to run with a weapon in hand whose real pace is a walk's or less, and how many of them are in the run's carry)
                if (steps % 30 == 0)
                    foreach (Fighter man in world.Fighters)
                    {
                        // (the wind he has left while the battle lasts: percent of his bar, and the looks he is under a fifth of it)
                        if (man.State == "out") continue;
                        // (his bar the first time an enemy is within three metres of him: how he came to the fight)
                        if (rank.TryGetValue(man.Id, out int behind) && man.State == "up" && !met.Contains(man.Id) && man.Mired != null)
                        {
                            outcome.Add("rank " + behind + " looks on the way");
                            outcome.Add("rank " + behind + " mm deep on the way", (int)Math.Round(1000 * man.Mired.Sunk));
                        }
                        if (man.NearestFoe < 3 && met.Add(man.Id))
                        {
                            if (behind > 0)
                            {
                                outcome.Add("rank " + behind + " met");
                                outcome.Add("rank " + behind + " met, bar percent", (int)Math.Round(100 * man.Stamina));
                                outcome.Add("rank " + behind + " met, at seconds", (int)Math.Round(world.Time));
                                outcome.Add("rank " + behind + " met, mm deep", (int)Math.Round(1000 * (man.Mired?.Sunk ?? 0)));
                            }
                            outcome.Add(man.Corner + " met");
                            outcome.Add(man.Corner + " met, bar percent", (int)Math.Round(100 * man.Stamina));
                            if (man.Stamina < 0.3) outcome.Add(man.Corner + " met spent");
                        }
                        outcome.Add(man.Corner + " bar looks");
                        outcome.Add(man.Corner + " bar percent", (int)Math.Round(100 * man.Stamina));
                        if (man.Stamina < 0.2) outcome.Add(man.Corner + " bar under a fifth");
                    }
                if (steps++ % 30 == 0)
                    foreach (Fighter man in world.Fighters)
                    {
                        if (man.State != "up" || man.Mount != null || man.Running != true && man.RunMode != true || man.Weapon == null || !man.Weapon.Held || Math.Sqrt(man.RootVelocity[0] * man.RootVelocity[0] + man.RootVelocity[1] * man.RootVelocity[1]) > 1) continue;
                        outcome.Add("slow runners seen");
                        if (man.RunPose > 0.5) outcome.Add("slow runners seen in the run's carry");
                    }
                BattleEnd.JudgeBattle(play.Ai, world);
                if (works != null) Held(world, works, held, where, kits, outcome);
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind == "arrow" && e.Defender.HasValue)
                    {
                        string who = kits[(int)e.Defender.Value], place = Part(e.Target.Kind == JsKind.String ? e.Target.Text : null);
                        // (by his set, and by his outfit whatever the set)
                        foreach (string of in new[] { who, who.Substring(0, who.IndexOf(':')) + ", all" })
                        {
                            outcome.Add(of + " arrows");
                            if (!(e.Harm > 0)) continue;
                            outcome.Add(of + " arrow wounds");
                            outcome.Add(of + " arrow in " + place);
                            if (e.Effects.Exists(f => f.Contains("through a gap"))) outcome.Add(of + " arrow through gap");
                        }
                    }
                    else if (e.Kind == "landed" && e.Weapon != null && e.Defender.HasValue)
                    {
                        string of = kits[(int)e.Defender.Value], place = Part(e.Target.Kind == JsKind.String ? e.Target.Text : null);
                        outcome.Add(of + " blows");
                        if (e.Pierce > 0.5) outcome.Add(of + " run through by hand in " + place + (e.Effects.Exists(f => f.Contains("into a gap")) ? ", a gap" : ""));
                        if (e.PointJoules > 0) outcome.Add("point of " + Math.Min(9, (int)(e.PointJoules / 100)) + "00 J by " + e.Weapon);
                    }
                    else if (e.Kind == "horseHit")
                    {
                        outcome.Add("horse of " + (e.Rider.HasValue ? kits[(int)e.Rider.Value].Split(' ')[0] : "nobody") + " struck by " + (e.Weapon ?? "a man"));
                        if (e.Effects.Count > 0) outcome.Add("horse struck: " + e.Effects[0]);
                    }
                    else if (e.Kind != null && (e.Kind.StartsWith("horse", StringComparison.Ordinal) && e.Kind != "horseCrash" || e.Kind == "unhorsed"))
                    {
                        // (what became of the horses and their riders: by side, the reason, and whether it was in the first minute)
                        string side = e.Horse.HasValue && world.Horses != null ? world.Horses.Find(h => h.Id == e.Horse.Value)?.Corner ?? "none" : "none";
                        string why = e.Effects != null && e.Effects.Count > 0 ? System.Text.RegularExpressions.Regex.Replace(e.Effects[0], @" \([\d.]+ m/s\)", "") : "";
                        outcome.Add("horses " + side + ", " + e.Kind + ": " + why);
                        if (e.Kind == "horseDown" && world.Time < 60) outcome.Add("horses " + side + " down in the first minute");
                    }
                    else if ((e.Kind == "killed" || e.Kind == "drowned") && e.Fighter.HasValue)
                        outcome.Add(kits[(int)e.Fighter.Value].Split(' ')[0] + " by " + (e.Effects.Count > 0 ? e.Effects[0] : e.Kind));
                }
            }
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].State == "out") { outcome.Add(kits[i] + " lost"); outcome.Add(kits[i].Substring(0, kits[i].IndexOf(':')) + ", all lost"); }
            foreach (var each in rank) { outcome.Add("rank " + each.Value + " men"); if (world.Fighters.Find(f => f.Id == each.Key).State == "out") outcome.Add("rank " + each.Value + " lost"); }
            if (world.WorksState?.Passes != null)
            {
                // (what the feet made of the ground: the mean and the most of the passes and of the pan broken)
                outcome.Add("trodden: passes a hundredth, mean", (int)Math.Round(100 * world.WorksState.Passes.Average())); outcome.Add("trodden: passes a hundredth, most", (int)Math.Round(100 * world.WorksState.Passes.Max()));
                outcome.Add("trodden: pan broken mm, mean", (int)Math.Round(1000 * world.WorksState.Pans.Average())); outcome.Add("trodden: pan broken mm, most", (int)Math.Round(1000 * world.WorksState.Pans.Max()));
            }
            foreach (string corner in new[] { "red", "blue" })
            {
                outcome.Add(corner + " men", kits.Count(k => k.StartsWith(corner + " ", StringComparison.Ordinal)));
                outcome.Add(corner + " lost", world.Fighters.Count(f => f.Corner == corner && f.State == "out"));
            }
            if (world.Horses != null) { outcome.Add("horses", world.Horses.Count); outcome.Add("horses down", world.Horses.Count(h => h.State == "down")); foreach (string c in new[] { "red", "blue" }) { outcome.Add("horses of " + c, world.Horses.Count(h => h.Corner == c)); outcome.Add("horses of " + c + " down", world.Horses.Count(h => h.Corner == c && h.State != "up")); } }
            outcome.Add("missiles stopped by the works", (int)world.Screened);
            outcome.Milliseconds = watch.Elapsed.TotalMilliseconds / Math.Max(1, steps);
            outcome.Winner = world.Verdict == null ? "undecided" : world.Verdict.Winner ?? "draw";
            outcome.Seconds = world.Time;
            return outcome;
        }

        private static void Held(World world, GridWorks works, double[] held, double[][] where, string[] kits, Outcome outcome)
        {
            for (int i = 0; i < held.Length; i++)
            {
                Fighter man = world.Fighters[i];
                bool at = false;
                if (man.State == "up" && man.Crawling != true)
                    foreach (Wall w in works.Walls)
                    {
                        double t = Math.Max(0, Math.Min(w.Length, (man.Root[0] - w.A[0]) * w.U[0] + (man.Root[1] - w.A[1]) * w.U[1]));
                        at |= Math.Sqrt(Math.Pow(man.Root[0] - w.A[0] - w.U[0] * t, 2) + Math.Pow(man.Root[1] - w.A[1] - w.U[1] * t, 2)) < Hacs.Sim.Physics.FieldWorks.HalfThick(w) + 0.5;
                    }
                if (at) at = !world.Fighters.Exists(f => f.Corner != man.Corner && f.State != "out" && Math.Abs(f.Root[0] - man.Root[0]) + Math.Abs(f.Root[1] - man.Root[1]) < 4);
                if (!at || Math.Abs(man.Root[0] - where[i][0]) + Math.Abs(man.Root[1] - where[i][1]) > 0.4) { held[i] = 0; where[i] = (double[])man.Root.Clone(); continue; }
                double was = held[i];
                held[i] += SimStep.Step;
                if (was < 8 && held[i] >= 8) outcome.Add(kits[i].Split(' ')[0] + " men eight seconds at a wall going nowhere");
            }
        }

        [Test, Timeout(7200000)]
        public void ABattleOverManySeeds()
        {
            string battle = Environment.GetEnvironmentVariable("HACS_BATTLE") ?? "agincourt";
            int seeds = Env("HACS_SEEDS", 20);
            var outcomes = new Outcome[seeds];
            _ = BigBattleBench.HostData.Value;
            Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, i => outcomes[i] = Fought(battle, i + Env("HACS_FROM", 1), Env("HACS_SECONDS", 240)));
            var o = new StringBuilder();
            string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            o.Append("### ").Append(battle).Append(", ").Append(seeds).Append(" seeds from ").Append(Env("HACS_FROM", 1)).Append("\n");
            foreach (var won in outcomes.GroupBy(x => x.Winner)) o.Append("won by ").Append(won.Key).Append(": ").Append(won.Count()).Append('\n');
            o.Append("seconds: mean ").Append(F(outcomes.Average(x => x.Seconds))).Append('\n');
            o.Append("ms a step: ").Append(F(outcomes.Average(x => x.Milliseconds))).Append('\n');
            foreach (string key in outcomes.SelectMany(x => x.Counts.Keys).Distinct().OrderBy(k => k, StringComparer.Ordinal))
            {
                double[] all = outcomes.Select(x => x.Counts.TryGetValue(key, out int n) ? (double)n : 0).ToArray();
                double mean = all.Average(), error = Math.Sqrt(all.Sum(v => (v - mean) * (v - mean)) / Math.Max(1, seeds - 1) / seeds);
                o.Append(key).Append(": ").Append(F(mean)).Append(" +- ").Append(F(error)).Append('\n');
            }
            Console.WriteLine(o.ToString());
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, o.ToString() + "\n");
        }
    }
}
