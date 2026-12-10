using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The workloads, the same as Tools~/bench/bench.mjs (same names, same inputs, same checksums): three warm-up runs (the tiered JIT
    /// has promoted the hot loops by then), then the median of 7. Prints one JSON line. Add one workload per ported module, in both files.
    /// </summary>
    internal sealed class MoveBody : IMoveBody
    {
        public double HeightM => 1.8;
        public double Reach => 0.75;
        public double Ankle => 0.08;
        public double Shank => 0.43;
        public double Thigh => 0.46;
        public double HeadRadius => 0.1;
    }

    internal static class Program
    {
        private const int Warmups = 3;
        private const int Runs = 7;
        private const int Draws = 10_000_000;
        private const int Hashes = 1_000_000;
        private const int Numbers = 200_000;
        private const int ConfigLoads = 50;
        private const int ConfigReads = 20_000_000;
        private const int ConfigPerturbs = 2000;

        private static int Main(string[] args)
        {
            // The whole-fight benches (PB0), each a mode of its own; with no mode, the leaf workloads below (run.ps1's).
            // - steps [--fight F] [--node FILE]: milestone (a)'s fights from world 0, think and step timed apart (StepBench.cs; Node: Tools~/bench/stepbench.mjs)
            // - alloc [--fight F]: bytes a step and a substep, by phase (StepAllocations.cs)
            // - sites [--fight F] [--top N]: the same in the counting build (unity/bench/count), by site, the roadmap's suspects, the field writes
            // - keylog [--writes N]: a field write against a key-logging property (KeyLogWriteBench.cs)
            // - battlestat --world0 DIR [--name F] ...: a battle's cost a step (BattleBench.cs)
            // - whole --fight DIR: a densely recorded fight from C#'s world 0, as far as it runs equal (Tests/Orc/BattleWhole.cs), one JSON line
            if (args.Length > 0)
            {
                switch (args[0])
                {
                    case "steps": return StepBench.Cli(args);
                    case "battle": return StepBench.Battle(args);
                    case "battlestat": return BattleBench.Cli(args);
                    case "whole": return BattleBench.Whole(args);
                    case "alloc": return StepAllocations.Cli(args, false);
                    case "sites": return StepAllocations.Cli(args, true);
                    case "keylog": return KeyLogWriteBench.Cli(args);
                    default: Console.Error.WriteLine("unknown mode " + args[0] + " (steps, alloc, sites, keylog; none: the leaf workloads)"); return 2;
                }
            }
            var keys = new string[1000];
            for (int i = 0; i < keys.Length; i++) keys[i] = "piece|" + i + "|steel|中";
            var texts = new string[Numbers];
            for (int i = 0; i < texts.Length; i++)
                texts[i] = i % 2 == 0 ? (i % 1000) + "." + (i * 7919L) % 1000003 : "0." + (i * 104729L) % 1000003 + (i * 7919L) % 1000003 + (i * 31L) % 1000003;
            string dataDir = FindData();

            Tables loaded = Tables.Load(name => File.ReadAllText(Path.Combine(dataDir, name)));
            Tables lowGravity = loaded.Perturbed("physics/config.js:WORLD.gravity*0.5");
            Moves moves = Moves.Load(Data.Parse(File.ReadAllText(Path.Combine(dataDir, "moves.json")), "moves.json")["tables"]);
            var moveList = new List<MoveSpec>();
            foreach (var m in moves.All) if (m.Value.Limb != null) moveList.Add(m.Value);
            var moveBody = new MoveBody();
            var moveForm = new KickForm { Ceiling = 1.4, KneeCeiling = 0.8, Chamber = 0.6 };

            var workloads = new List<KeyValuePair<string, Func<string>>>
            {
                // Every move with a limb, at three times (before, at and after its wind-up), for 100 aims; and its range.
                new KeyValuePair<string, Func<string>>("moves.targets", () =>
                {
                    double sum = 0;
                    var times = new double[3];
                    for (int round = 0; round < 100; round++)
                    {
                        double[] aim = { 0.6 + round * 0.005, 0.3 + round * 0.015, -0.2 + round * 0.004 };
                        for (int i = 0; i < moveList.Count; i++)
                        {
                            MoveSpec move = moveList[i];
                            double w = move.Windup ?? 0;
                            times[0] = 0; times[1] = w; times[2] = w + 0.1;
                            for (int k = 0; k < 3; k++)
                                foreach (var target in Moves.StrikeTargets(move, times[k], aim, moveBody, 0.2, moveForm)) sum += target.Value[0] + target.Value[1] + target.Value[2];
                            sum += Moves.MoveRange(move, moveBody, null);
                        }
                    }
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.rng", () =>
                {
                    var rng = Rng.Seeded(1);
                    double sum = 0;
                    for (int i = 0; i < Draws; i++) sum += rng.Next();
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.fnv", () =>
                {
                    uint x = 0;
                    for (int i = 0; i < Hashes; i++) x ^= Fnv.Hash(keys[i % keys.Length]);
                    return x.ToString(CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.parse", () =>
                {
                    double sum = 0;
                    for (int i = 0; i < texts.Length; i++) sum += Js.ParseNumber(texts[i]);
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.toFixed", () =>
                {
                    long length = 0;
                    for (int i = 0; i < Numbers; i++) length += Js.ToFixed(i * 0.37, 2).Length;
                    return length.ToString(CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.data", () =>
                {
                    long chars = 0;
                    foreach (string file in Directory.GetFiles(dataDir, "*.json"))
                    {
                        string text = File.ReadAllText(file);
                        Data.Parse(text, Path.GetFileName(file));
                        chars += text.Length;
                    }
                    return chars.ToString(CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("config.load", () =>
                {
                    double sum = 0;
                    for (int i = 0; i < ConfigLoads; i++)
                    {
                        Config config = Tables.Load(name => File.ReadAllText(Path.Combine(dataDir, name))).Config;
                        sum += Probe(config.World, config.Spacing, i);
                    }
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("config.read", () =>
                {
                    double sum = 0;
                    for (int i = 0; i < ConfigReads; i++) sum += Probe((i & 1) == 0 ? loaded.Config.World : lowGravity.Config.World, loaded.Config.Spacing, i);
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("config.perturb", () =>
                {
                    double sum = 0;
                    for (int i = 0; i < ConfigPerturbs; i++)
                    {
                        Config copy = loaded.Config.Clone();
                        copy.World.Fists.Bare.Radius *= 1 + (i & 3) / 8.0;
                        sum += Probe(copy.World, copy.Spacing, i);
                    }
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
            };

            LeafMathsBench.Add(workloads, loaded);
            LeafBodyBench.Register(workloads, dataDir);
            BodyTypesBench.Register(workloads, dataDir);

            var json = new StringBuilder("{\"runtime\":\"dotnet\",\"results\":[");
            foreach (var workload in workloads)
            {
                for (int i = 0; i < Warmups; i++) workload.Value();
                var times = new double[Runs];
                string checksum = null;
                for (int run = 0; run < Runs; run++)
                {
                    GC.Collect();
                    var watch = Stopwatch.StartNew();
                    checksum = workload.Value();
                    times[run] = watch.Elapsed.TotalMilliseconds;
                }
                Array.Sort(times);
                if (json[json.Length - 1] != '[') json.Append(',');
                json.Append("{\"workload\":\"").Append(workload.Key).Append("\",\"medianMs\":").Append(times[Runs / 2].ToString("F1", CultureInfo.InvariantCulture))
                    .Append(",\"checksum\":\"").Append(checksum).Append("\"}");
            }
            Console.WriteLine(json.Append("]}"));
            return 0;
        }

        // Seven leaves of WORLD and SPACING (same expression in Tools~/bench/bench.mjs).
        private static double Probe(CfgWorld w, CfgSpacing s, int i) =>
            w.Gravity + w.Substeps * (i & 3) + w.Fists.Bare.Radius + w.Fists.Gloved.ContactSeconds * (i & 7) + w.BlindsideAngle + w.Skill.EdgeTilt[1] + s.Foot;

        private static string FindData()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "Hacs", "Sim", "Data");
                if (Directory.Exists(candidate)) return candidate;
                candidate = Path.Combine(dir.FullName, "unity", "Assets", "Hacs", "Sim", "Data");
                if (Directory.Exists(candidate)) return candidate;
            }
            throw new DirectoryNotFoundException("Assets/Hacs/Sim/Data not found above " + AppContext.BaseDirectory);
        }
    }
}
