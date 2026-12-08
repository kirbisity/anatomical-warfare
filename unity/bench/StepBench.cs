using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests;
using Hacs.Sim.Tests.Orc;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The battles roadmap 5.1's P0 names, and why they are not among the timed fights (PB0, on c59476fb). PLAN-b1 section 2 had them stop in the
    /// think; on c59476fb sarhu60 does not stop: StepBench `battle` ran its 1200 steps from C#'s world 0 with every hash the JS's (why it no
    /// longer stops was not looked into). What keeps it out of the committed bench is its fixture, not the core.
    /// </summary>
    internal static class StopSites
    {
        public const string Sarhu60 = "no stop: `battle --world0` ran its 1200 steps from C#'s world 0, every hash the JS's (world 0 from a scratch recording, "
            + "orc.mjs --fight sarhu60 --steps 1,1200 --dense-record; no committed fixture, so not a timed row: `battle --time` times it)";
        public const string Sarhu600 = "not made: no recorder writes its world 0 (orc.mjs and replay.mjs's fights hold no sarhu600; replay.mjs --men 600 makes it "
            + "with no createWorld record), so whether it stops is not measured";
    }

    /// <summary>One fight of the whole-fight bench as the committed fixture holds it (Tests/Probes~/a12-whole/&lt;fight&gt;/hashes.json).</summary>
    internal sealed class BenchFight
    {
        public string Name;
        public string Dir;
        public double Dt;
        public int Steps;
        /// <summary>The JS's worldHash per step: [after the think, after the step].</summary>
        public string[,] Hashes;

        public static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole");

        public static BenchFight Read(string name)
        {
            string dir = Path.Combine(Fixtures, name);
            DataNode head = Data.Parse(File.ReadAllText(Path.Combine(dir, "hashes.json")), "hashes.json");
            if (head["fight"].Text() != name) throw new InvalidDataException(dir + ": the fixture is " + head["fight"].Text());
            var fight = new BenchFight { Name = name, Dir = dir, Dt = head["dt"].Number(), Steps = head["steps"].Int() };
            IReadOnlyList<DataNode> lines = head["hashes"].Items;
            if (lines.Count != fight.Steps) throw new InvalidDataException(dir + ": " + lines.Count + " pairs of hashes for " + fight.Steps + " steps");
            fight.Hashes = new string[fight.Steps, 2];
            for (int k = 0; k < fight.Steps; k++)
            {
                fight.Hashes[k, 0] = lines[k][0].Text();
                fight.Hashes[k, 1] = lines[k][1].Text();
            }
            return fight;
        }

        /// <summary>World 0 as WholeFightTests makes it (OrcFights.Made: Sim.CreateWorld of the recorded call, then the fight's set-up).</summary>
        public World Make(Tables tables, AiData ai) => OrcFights.Made(tables, ai, Name, Dir, out SnapshotCodec _);
    }

    /// <summary>
    /// The whole-fight bench (PB0): milestone (a)'s five fights made by the C# from world 0 (OrcFights.Made, as WholeFightTests makes them),
    /// thought by Think.ThinkAll and stepped by Stepping.Step at the fixture's dt, for the fixture's steps. The Node side is
    /// unity/Tools~/bench/stepbench.mjs (the same fights as replay.mjs makes them, the same warm-ups and median).
    ///
    /// What the clock covers: each step's think (ThinkAll) and step (Stepping.Step), timed apart by Stopwatch.GetTimestamp around each call.
    /// Outside it: the tables' and the AI data's load (once, before any fight), the fixture's read, world 0's making (World0Args.Make, the
    /// staff smash's set-up), the set of men the think leaves out (made once a run; the JS makes `new Set([monk.id])` inside its think), a
    /// GC.Collect before each run, every worldHash.
    ///
    /// The checksum: a first, untimed run of each fight compares the world's two hashes at every step (after the think, after the step) with
    /// the fixture's dense hashes; then three warm-up runs; then seven timed runs, each from a world made afresh, whose worldHash after the
    /// last step (taken after the clock stops) must be the fixture's. A fight whose hashes differ prints no time. The number: the median of
    /// the seven runs' mean ms a step, think and step each.
    /// </summary>
    internal static class StepBench
    {
        public const int Warmups = 3;
        public const int Runs = 7;

        /// <summary>Milestone (a)'s five fights, in probes-a12-whole.mjs FIGHTS' order.</summary>
        public static readonly string[] Five = { "duel-sengoku", "duel-colosseum", "duel-field", "2v2", "staff" };

        /// <summary>
        /// The battles roadmap 5.1's P0 names, not among the timed rows (PLAN-b1 section 2): no committed fixture holds their world 0
        /// (replay.mjs sarhu60 is tools/simcases.js scaledBattle); <see cref="StopSites"/> says what is known of each.
        /// </summary>
        public static readonly string[][] NotRun =
        {
            new[] { "sarhu60", "60", "1200", StopSites.Sarhu60 },
            new[] { "sarhu600", "600", "-", StopSites.Sarhu600 },
        };

        private static string F(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture);

        private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        public sealed class Result
        {
            public string Fight;
            public int Men;
            public int Steps;
            /// <summary>Steps whose two hashes equal the fixture's, in the checking run (counted to the first that differs).</summary>
            public int Equal;
            public string Differs;
            public bool TimedEqual;
            public double ThinkMs, StepMs, ThinkMin, ThinkMax, StepMin, StepMax;
            /// <summary>Bytes allocated a step (think and step), the median run's; gen-0 collections over the seven runs.</summary>
            public double BytesAStep;
            public int Gen0;
        }

        /// <summary>The checking run: the fight from world 0, its two hashes at every step against the fixture's; untimed.</summary>
        public static int Check(Tables tables, AiData ai, BenchFight fight, out string differs, out int men)
        {
            World world = fight.Make(tables, ai);
            men = world.Fighters.Count;
            OrderedSet<double> still = OrcFights.Still(fight.Name, world);
            differs = null;
            try
            {
                for (int k = 0; k < fight.Steps; k++)
                {
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, fight.Dt, still);
                    string got = Hacs.Game.WorldHash.Of(world);
                    if (got != fight.Hashes[k, 0]) { differs = "step " + (k + 1) + " after the think: " + got + ", the JS's " + fight.Hashes[k, 0]; return k; }
                    Stepping.Step(world, fight.Dt);
                    got = Hacs.Game.WorldHash.Of(world);
                    if (got != fight.Hashes[k, 1]) { differs = "step " + (k + 1) + " after the step: " + got + ", the JS's " + fight.Hashes[k, 1]; return k; }
                }
            }
            catch (Exception e)
            {
                differs = e.GetType().Name + ": " + e.Message + " @ " + OrcRunner.SiteOf(e);
                return 0;
            }
            return fight.Steps;
        }

        /// <summary>One run: world 0 made, then the steps with the think and the step timed apart. Returns the worldHash at the end (untimed).</summary>
        public static string Run(Tables tables, AiData ai, BenchFight fight, out long thinkTicks, out long stepTicks, out long bytes, out int gen0)
        {
            World world = fight.Make(tables, ai);
            OrderedSet<double> still = OrcFights.Still(fight.Name, world);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            thinkTicks = 0;
            stepTicks = 0;
            int collections = GC.CollectionCount(0);
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            double dt = fight.Dt;
            for (int k = 0; k < fight.Steps; k++)
            {
                long a = Stopwatch.GetTimestamp();
                Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                long b = Stopwatch.GetTimestamp();
                Stepping.Step(world, dt);
                long c = Stopwatch.GetTimestamp();
                thinkTicks += b - a;
                stepTicks += c - b;
            }
            bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            gen0 = GC.CollectionCount(0) - collections;
            return Hacs.Game.WorldHash.Of(world);
        }

        public static Result Bench(Tables tables, AiData ai, string name, Action<string> say)
        {
            BenchFight fight = BenchFight.Read(name);
            var result = new Result { Fight = name, Steps = fight.Steps };
            result.Equal = Check(tables, ai, fight, out result.Differs, out result.Men);
            if (result.Differs != null)
            {
                say(name + ": NO TIME: " + result.Equal + " of " + fight.Steps + " steps equal; " + result.Differs);
                return result;
            }
            string want = fight.Hashes[fight.Steps - 1, 1];
            for (int i = 0; i < Warmups; i++)
            {
                if (Run(tables, ai, fight, out _, out _, out _, out _) != want) { result.Differs = "warm-up run " + (i + 1) + ": the last hash differs"; return result; }
            }
            var think = new double[Runs];
            var step = new double[Runs];
            var bytes = new double[Runs];
            for (int run = 0; run < Runs; run++)
            {
                string end = Run(tables, ai, fight, out long thinkTicks, out long stepTicks, out long allocated, out int gen0);
                if (end != want) { result.Differs = "timed run " + (run + 1) + ": worldHash " + end + " at the last step, the JS's " + want; say(name + ": NO TIME: " + result.Differs); return result; }
                think[run] = Ms(thinkTicks) / fight.Steps;
                step[run] = Ms(stepTicks) / fight.Steps;
                bytes[run] = (double)allocated / fight.Steps;
                result.Gen0 += gen0;
            }
            result.TimedEqual = true;
            var sortedThink = (double[])think.Clone();
            var sortedStep = (double[])step.Clone();
            var sortedBytes = (double[])bytes.Clone();
            Array.Sort(sortedThink);
            Array.Sort(sortedStep);
            Array.Sort(sortedBytes);
            result.ThinkMs = sortedThink[Runs / 2];
            result.StepMs = sortedStep[Runs / 2];
            result.ThinkMin = sortedThink[0];
            result.ThinkMax = sortedThink[Runs - 1];
            result.StepMin = sortedStep[0];
            result.StepMax = sortedStep[Runs - 1];
            result.BytesAStep = sortedBytes[Runs / 2];
            say(name + "\tmen " + result.Men + "\tsteps " + fight.Steps + "\tthink " + F(result.ThinkMs, "0.0000") + " ms (" + F(result.ThinkMin, "0.0000") + "-" + F(result.ThinkMax, "0.0000")
                + ")\tstep " + F(result.StepMs, "0.0000") + " ms (" + F(result.StepMin, "0.0000") + "-" + F(result.StepMax, "0.0000") + ")\t" + F(result.BytesAStep, "0") + " B a step\t"
                + result.Equal + " of " + fight.Steps + " steps' hashes equal");
            return result;
        }

        /// <summary>
        /// `steps [--fight F] [--node FILE]`: the bench; with --node (stepbench.mjs's JSON line, saved), the table with Node's numbers and the
        /// ratio beside .NET's.
        /// </summary>
        public static int Cli(string[] args)
        {
            string only = null, node = null;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--fight") only = args[i + 1];
                if (args[i] == "--node") node = args[i + 1];
            }
            var load = Stopwatch.StartNew();
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            Console.Error.WriteLine("tables and AI data loaded in " + F(load.Elapsed.TotalMilliseconds, "0") + " ms (outside every timed region)");
            var results = new List<Result>();
            foreach (string fight in Five)
            {
                if (only != null && fight != only) continue;
                results.Add(Bench(tables, ai, fight, Console.Error.WriteLine));
            }
            Console.Error.WriteLine(Table(results, node != null ? File.ReadAllText(node) : null));
            Console.WriteLine(Json(results));
            return 0;
        }

        /// <summary>
        /// `battle --world0 DIR [--name sarhu60] [--steps N]`: a battle's world 0 made from its recorded createWorld call (DIR: args-0.json,
        /// argsrec-0.json, lie-0.json, as `node unity/Tools~/live/orc.mjs --dense --fight sarhu60 --steps 1 --out D` writes them in
        /// D/sarhu60/world0), world.perceiver set as tools/simcases.js scaledBattle sets it (the last of red's men), then thought and stepped
        /// until it stops: where, and how far it ran (the dense index beside DIR, where there is one, checks the hashes it has). Untimed: what
        /// <see cref="NotRun"/> says is this mode's output.
        /// </summary>
        public static int Battle(string[] args)
        {
            string dir = null, name = "sarhu60";
            int steps = 1200;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--world0") dir = args[i + 1];
                if (args[i] == "--name") name = args[i + 1];
                if (args[i] == "--steps") steps = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            if (dir == null) { Console.Error.WriteLine("battle: --world0 DIR"); return 2; }
            Tables tables = Hacs.Content.HacsPack.LoadTables(file => SimFiles.Read("Data", file));
            AiData ai = AiData.Load(file => SimFiles.Read("Data", file));
            var hashes = new List<string[]>();
            string index = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dir).TrimEnd('\\', '/')), "index.json");
            if (File.Exists(index))
                foreach (DataNode line in Data.Parse(File.ReadAllText(index), "index.json")["dense"].Items) hashes.Add(new[] { line["hash"][0].Text(), line["hash"][1].Text() });
            World world;
            try
            {
                world = OrcFights.Made(tables, ai, name, dir, out SnapshotCodec _);
            }
            catch (Exception e)
            {
                Console.WriteLine(name + ": world 0 not made: " + e.GetType().Name + ": " + e.Message + " @ " + OrcRunner.SiteOf(e));
                return 1;
            }
            Fighter lastRed = null;
            foreach (Fighter f in world.Fighters) if (f.Corner == "red") lastRed = f;
            world.Perceiver = lastRed?.Id;
            OrderedSet<double> still = OrcFights.Still(name, world);
            int k = 0;
            string half = "think";
            try
            {
                for (k = 0; k < steps; k++)
                {
                    half = "think";
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60, still);
                    if (k < hashes.Count && Hacs.Game.WorldHash.Of(world) != hashes[k][0]) { Console.WriteLine(name + ": step " + (k + 1) + " after the think: the hash differs from the dense index's"); return 1; }
                    half = "step";
                    Stepping.Step(world, 1.0 / 60);
                    if (k < hashes.Count && Hacs.Game.WorldHash.Of(world) != hashes[k][1]) { Console.WriteLine(name + ": step " + (k + 1) + " after the step: the hash differs from the dense index's"); return 1; }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(name + " (" + world.Fighters.Count + " men): stops in the " + half + " of step " + (k + 1) + " (" + Math.Min(k, hashes.Count) + " steps' hashes checked equal before it): "
                    + e.GetType().Name + ": " + e.Message + " @ " + OrcRunner.SiteOf(e));
                return 0;
            }
            Console.WriteLine(name + " (" + world.Fighters.Count + " men): ran " + steps + " steps without a stop (" + Math.Min(steps, hashes.Count) + " steps' hashes checked equal)");
            if (Array.IndexOf(args, "--time") < 0) return 0;
            // (--time: the bench's own warm-ups and median over the same world 0, its last hash checked where the index has it)
            var think = new double[Runs];
            var step = new double[Runs];
            for (int run = -Warmups; run < Runs; run++)
            {
                world = OrcFights.Made(tables, ai, name, dir, out SnapshotCodec _);
                lastRed = null;
                foreach (Fighter f in world.Fighters) if (f.Corner == "red") lastRed = f;
                world.Perceiver = lastRed?.Id;
                still = OrcFights.Still(name, world);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long thinkTicks = 0, stepTicks = 0;
                for (k = 0; k < steps; k++)
                {
                    long a = Stopwatch.GetTimestamp();
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, 1.0 / 60, still);
                    long b = Stopwatch.GetTimestamp();
                    Stepping.Step(world, 1.0 / 60);
                    long c = Stopwatch.GetTimestamp();
                    thinkTicks += b - a;
                    stepTicks += c - b;
                }
                if (steps <= hashes.Count && Hacs.Game.WorldHash.Of(world) != hashes[steps - 1][1]) { Console.WriteLine(name + ": run " + run + ": the last hash differs; no time"); return 1; }
                if (run < 0) continue;
                think[run] = Ms(thinkTicks) / steps;
                step[run] = Ms(stepTicks) / steps;
            }
            Array.Sort(think);
            Array.Sort(step);
            Console.WriteLine(name + "\tmen " + world.Fighters.Count + "\tsteps " + steps + "\tthink " + F(think[Runs / 2], "0.0000") + " ms (" + F(think[0], "0.0000") + "-" + F(think[Runs - 1], "0.0000")
                + ")\tstep " + F(step[Runs / 2], "0.0000") + " ms (" + F(step[0], "0.0000") + "-" + F(step[Runs - 1], "0.0000") + ")\tthe last hash " + (steps <= hashes.Count ? "the JS's" : "not checked"));
            return 0;
        }

        public static string Json(List<Result> results)
        {
            var json = new StringBuilder("{\"version\":1,\"runtime\":\"dotnet\",\"dotnet\":\"").Append(Environment.Version).Append("\",\"warmups\":").Append(Warmups).Append(",\"runs\":").Append(Runs).Append(",\"results\":[");
            for (int i = 0; i < results.Count; i++)
            {
                Result r = results[i];
                if (i > 0) json.Append(',');
                json.Append("{\"fight\":\"").Append(r.Fight).Append("\",\"men\":").Append(r.Men).Append(",\"steps\":").Append(r.Steps).Append(",\"equal\":").Append(r.Equal);
                if (r.TimedEqual)
                    json.Append(",\"thinkMs\":").Append(F(r.ThinkMs, "0.0000")).Append(",\"stepMs\":").Append(F(r.StepMs, "0.0000"))
                        .Append(",\"thinkRange\":[").Append(F(r.ThinkMin, "0.0000")).Append(',').Append(F(r.ThinkMax, "0.0000")).Append(']')
                        .Append(",\"stepRange\":[").Append(F(r.StepMin, "0.0000")).Append(',').Append(F(r.StepMax, "0.0000")).Append(']')
                        .Append(",\"bytesAStep\":").Append(F(r.BytesAStep, "0")).Append(",\"gen0\":").Append(r.Gen0);
                else json.Append(",\"differs\":\"").Append((r.Differs ?? "").Replace("\\", "/").Replace("\"", "'")).Append('"');
                json.Append('}');
            }
            for (int i = 0; i < NotRun.Length; i++)
                json.Append(",{\"fight\":\"").Append(NotRun[i][0]).Append("\",\"men\":").Append(NotRun[i][1]).Append(",\"notRun\":\"").Append(NotRun[i][3].Replace("\"", "'")).Append("\"}");
            return json.Append("]}").ToString();
        }

        /// <summary>The markdown table; Node's columns from stepbench.mjs's JSON line where given.</summary>
        public static string Table(List<Result> results, string nodeJson)
        {
            var nodeThink = new Dictionary<string, double>();
            var nodeStep = new Dictionary<string, double>();
            var nodeEqual = new Dictionary<string, bool>();
            if (nodeJson != null)
            {
                string line = nodeJson.Trim();
                int last = line.LastIndexOf('\n');
                if (last >= 0) line = line.Substring(last + 1);
                foreach (DataNode r in Data.Parse(line, "stepbench.json")["results"].Items)
                {
                    string fight = r["fight"].Text();
                    nodeEqual[fight] = r["equal"].Bool();
                    if (!r["equal"].Bool()) continue;
                    nodeThink[fight] = r["thinkMs"].Number();
                    nodeStep[fight] = r["stepMs"].Number();
                }
            }
            var md = new StringBuilder();
            md.Append("| Fight | Men | Steps | Node think | Node step | .NET think | .NET step | Node / .NET (think, step) | Hashes equal | .NET B a step |\n");
            md.Append("|---|---:|---:|---:|---:|---:|---:|---:|---|---:|\n");
            foreach (Result r in results)
            {
                bool hasNode = nodeThink.ContainsKey(r.Fight);
                md.Append("| ").Append(r.Fight).Append(" | ").Append(r.Men).Append(" | ").Append(r.Steps).Append(" | ")
                    .Append(hasNode ? F(nodeThink[r.Fight], "0.0000") : (nodeEqual.ContainsKey(r.Fight) ? "hash differs" : "-")).Append(" | ")
                    .Append(hasNode ? F(nodeStep[r.Fight], "0.0000") : "-").Append(" | ");
                if (r.TimedEqual)
                {
                    md.Append(F(r.ThinkMs, "0.0000")).Append(" | ").Append(F(r.StepMs, "0.0000")).Append(" | ")
                        .Append(hasNode ? F(nodeThink[r.Fight] / r.ThinkMs, "0.00") + "x, " + F(nodeStep[r.Fight] / r.StepMs, "0.00") + "x" : "-").Append(" | ")
                        .Append(r.Equal).Append(" of ").Append(r.Steps).Append(" | ").Append(F(r.BytesAStep, "0")).Append(" |\n");
                }
                else md.Append("no time | no time | - | ").Append(r.Equal).Append(" of ").Append(r.Steps).Append(": ").Append(r.Differs).Append(" | - |\n");
            }
            foreach (string[] n in NotRun) md.Append("| ").Append(n[0]).Append(" | ").Append(n[1]).Append(" | ").Append(n[2]).Append(" | - | - | not run | not run | - | ").Append(n[3]).Append(" | - |\n");
            md.Append("\n(ms a step; the median of ").Append(Runs).Append(" runs after ").Append(Warmups).Append(" warm-ups; Node: stepbench.mjs, ").Append(".NET ").Append(Environment.Version).Append(")\n");
            return md.ToString();
        }
    }
}
