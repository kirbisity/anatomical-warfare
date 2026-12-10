using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests;
using Hacs.Sim.Tests.Orc;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The biggest-battle measure (RACE 2 phase 1a step 1): `battlestat --world0 DIR [--name custom500] [--steps 600] [--warm 60] [--check N]`.
    /// World 0 is made from the recorded createWorld call (DIR: orc.mjs --fight custom500 --steps 1,600 --dense-record --every 100000 --out D, then
    /// D/custom500/world0), and the fight's set-up after it (OrcFights.SetUp: world.largeBattle and the man played). --check N: the first N
    /// steps' two hashes against the dense index beside DIR first (untimed). Then a fresh world: `warm` untimed steps, `steps` timed ones,
    /// each step's think and step timed with Stopwatch and its allocated bytes (GC.GetAllocatedBytesForCurrentThread) taken; one run, one thread.
    /// </summary>
    internal static class BattleBench
    {
        private static string F(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture);
        private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        private static double Q(double[] sorted, double p) => sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * p))];
        private static double Mean(double[] x) { double s = 0; foreach (double v in x) s += v; return s / x.Length; }

        // (the fight's own set-up after createWorld, as the JS makes it, is OrcFights.SetUp's: simcases.js custom's world.largeBattle and red's
        // lead as the man played, scaledBattle's last red man)
        private static World Made(Tables tables, AiData ai, string name, string dir) => OrcFights.Made(tables, ai, name, dir, out SnapshotCodec _);

        public const string Custom500Stop = "custom500 (500 men, the game's biggest): the C# stops in the think, NotPortedException ai.js:1004 keptInFull(world, view, perceivedBy): "
            + "TableDuelFns.KeptInFull takes an IPerceptionView, which AiFns.Perception is not (Think.cs:108 ThinkEachMan): the large-battle perception path is not ported, so no figure";

        /// <summary>
        /// `whole --fight DIR`: the fight densely recorded in DIR (orc.mjs, its index.json and world0/) run from C#'s world 0 as far as it runs
        /// equal (BattleWhole.Run), one JSON line: { fight, men, steps, equal, world0, outcome, at, half, stop, stopType, site, verdict,
        /// verdictDiffers, ms }. unity/Tools~/probes-b10-whole.mjs --table reads it.
        /// </summary>
        public static int Whole(string[] args)
        {
            string dir = null;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--fight") dir = args[i + 1];
            if (dir == null) { Console.Error.WriteLine("whole: --fight DIR"); return 2; }
            Tables tables = Hacs.Content.HacsPack.LoadTables(file => SimFiles.Read("Data", file));
            AiData ai = AiData.Load(file => SimFiles.Read("Data", file));
            BattleWholeRow row = BattleWhole.Run(tables, ai, Path.GetFullPath(dir), line => Console.Error.WriteLine(line));
            var text = new MemoryStream();
            using (var json = new System.Text.Json.Utf8JsonWriter(text))
            {
                json.WriteStartObject();
                json.WriteString("fight", row.Fight);
                json.WriteNumber("men", row.Men);
                json.WriteNumber("steps", row.Steps);
                json.WriteNumber("equal", row.Equal);
                json.WriteString("world0", row.World0);
                json.WriteString("outcome", row.Outcome);
                json.WriteNumber("at", row.At);
                json.WriteString("half", row.Half);
                json.WriteString("stop", row.Stop);
                json.WriteString("stopType", row.StopType);
                json.WriteString("site", row.Site);
                json.WriteString("verdict", row.VerdictSaid);
                json.WriteString("verdictDiffers", row.VerdictDiffers);
                json.WriteNumber("ms", Math.Round(row.Ms));
                json.WriteEndObject();
            }
            Console.WriteLine(System.Text.Encoding.UTF8.GetString(text.ToArray()));
            return 0;
        }

        public static int Cli(string[] args)
        {
            try { return Run(args); }
            catch (Exception e) when (e.GetType().Name == "NotPortedException")
            {
                Console.WriteLine("{\"stop\":\"" + e.Message.Replace("\\", "/").Replace("\"", "'") + "\",\"note\":\"" + Custom500Stop.Replace("\"", "'") + "\"}");
                return 1;
            }
        }

        private static int Run(string[] args)
        {
            string dir = null, name = "custom500";
            int steps = 600, warm = 60, check = 0;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--world0") dir = args[i + 1];
                if (args[i] == "--name") name = args[i + 1];
                if (args[i] == "--steps") steps = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "--warm") warm = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "--check") check = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            if (dir == null) { Console.Error.WriteLine("battlestat: --world0 DIR"); return 2; }
            Tables tables = Hacs.Content.HacsPack.LoadTables(file => SimFiles.Read("Data", file));
            AiData ai = AiData.Load(file => SimFiles.Read("Data", file));
            var hashes = new List<string[]>();
            string index = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dir).TrimEnd('\\', '/')), "index.json");
            if (File.Exists(index))
                foreach (DataNode line in Data.Parse(File.ReadAllText(index), "index.json")["dense"].Items) hashes.Add(new[] { line["hash"][0].Text(), line["hash"][1].Text() });
            World world = Made(tables, ai, name, dir);
            int men = world.Fighters.Count;
            bool large = world.LargeBattle == true;
            OrderedSet<double> still = OrcFights.Still(name, world);
            if (check > 0)
            {
                int equal = 0;
                for (int k = 0; k < check && k < hashes.Count; k++)
                {
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60, still);
                    if (WorldHash.Of(world) != hashes[k][0]) { Console.WriteLine("check: step " + (k + 1) + " after the think differs from the JS's"); break; }
                    Stepping.Step(world, 1.0 / 60);
                    if (WorldHash.Of(world) != hashes[k][1]) { Console.WriteLine("check: step " + (k + 1) + " after the step differs from the JS's"); break; }
                    equal++;
                }
                Console.WriteLine("check: " + equal + " of " + Math.Min(check, hashes.Count) + " steps' hashes equal the JS's (index has " + hashes.Count + ")");
                world = Made(tables, ai, name, dir);
                still = OrcFights.Still(name, world);
            }
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            for (int k = 0; k < warm; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60, still);
                Stepping.Step(world, 1.0 / 60);
            }
            var tot = new double[steps];
            var th = new double[steps];
            var st = new double[steps];
            var bytes = new double[steps];
            int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
            for (int k = 0; k < steps; k++)
            {
                long m0 = GC.GetAllocatedBytesForCurrentThread();
                long a = Stopwatch.GetTimestamp();
                Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60, still);
                long b = Stopwatch.GetTimestamp();
                Stepping.Step(world, 1.0 / 60);
                long c = Stopwatch.GetTimestamp();
                bytes[k] = GC.GetAllocatedBytesForCurrentThread() - m0;
                th[k] = Ms(b - a);
                st[k] = Ms(c - b);
                tot[k] = Ms(c - a);
            }
            gen0 = GC.CollectionCount(0) - gen0; gen1 = GC.CollectionCount(1) - gen1; gen2 = GC.CollectionCount(2) - gen2;
            double meanTot = Mean(tot), meanTh = Mean(th), meanSt = Mean(st), meanBytes = Mean(bytes);
            Array.Sort(tot);
            Array.Sort(th);
            Array.Sort(st);
            int outCount = 0;
            foreach (Fighter f in world.Fighters) if (f.State == "out") outCount++;
            Process p = Process.GetCurrentProcess();
            Console.WriteLine("{\"fight\":\"" + name + "\",\"men\":" + men + ",\"largeBattle\":" + (large ? "true" : "false") + ",\"warm\":" + warm + ",\"steps\":" + steps
                + ",\"totalMs\":{\"mean\":" + F(meanTot, "0.000") + ",\"p50\":" + F(Q(tot, 0.5), "0.000") + ",\"p95\":" + F(Q(tot, 0.95), "0.000") + ",\"max\":" + F(tot[steps - 1], "0.000") + "}"
                + ",\"thinkMs\":{\"mean\":" + F(meanTh, "0.000") + ",\"p50\":" + F(Q(th, 0.5), "0.000") + ",\"p95\":" + F(Q(th, 0.95), "0.000") + "}"
                + ",\"stepMs\":{\"mean\":" + F(meanSt, "0.000") + ",\"p50\":" + F(Q(st, 0.5), "0.000") + ",\"p95\":" + F(Q(st, 0.95), "0.000") + "}"
                + ",\"bytesAStep\":" + F(meanBytes, "0") + ",\"gen0\":" + gen0 + ",\"gen1\":" + gen1 + ",\"gen2\":" + gen2
                + ",\"menOutAtEnd\":" + outCount + ",\"peakWorkingSetMB\":" + F(p.PeakWorkingSet64 / 1048576.0, "0") + "}");
            return 0;
        }
    }
}
