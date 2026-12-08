using System;
using System.Collections.Generic;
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
    /// The buckets a byte or a write is put in: the think, the step's phases (Stepping.StepPhase), the substep phases (SubstepPhase), and the
    /// step's code between its phases (Stepping.Step's crowd grid and closure).
    /// </summary>
    internal static class Buckets
    {
        public const int None = 0;
        public const int Think = 1;
        public const int StepOther = 2;
        public static int Step(StepPhase phase) => 3 + (int)phase;
        public static int Sub(SubstepPhase phase) => 3 + Stepping.StepPhaseCount + (int)phase;
        public static readonly int Count = 3 + Stepping.StepPhaseCount + Stepping.SubstepPhaseCount;
        public static bool IsSub(int bucket) => bucket >= Sub(0);

        public static string Name(int bucket)
        {
            if (bucket == None) return "none";
            if (bucket == Think) return "think";
            if (bucket == StepOther) return "step (between its phases)";
            if (bucket < Sub(0)) return "step." + (StepPhase)(bucket - 3) + (bucket == Step(StepPhase.Substeps) ? " (the loop, between the substep phases)" : "");
            return "substep." + (SubstepPhase)(bucket - Sub(0));
        }
    }

    /// <summary>
    /// The phase probe that counts: the bytes the thread allocates in each step phase and each substep phase (GC.GetAllocatedBytesForCurrentThread
    /// at each edge; the probe itself allocates nothing), and the bucket the counting build's sites count into (<see cref="Sites.Bucket"/>).
    /// </summary>
    internal sealed class AllocationProbe : IPhaseProbe
    {
        public readonly long[] Bytes = new long[Buckets.Count];
        public long Substeps;
        private long _stepAt, _subAt;

        public void Before(World world, StepPhase phase)
        {
            Sites.Unwind();
            Sites.Bucket = Buckets.Step(phase);
            _stepAt = GC.GetAllocatedBytesForCurrentThread();
        }

        public void After(World world, StepPhase phase)
        {
            Bytes[Buckets.Step(phase)] += GC.GetAllocatedBytesForCurrentThread() - _stepAt;
            Sites.Unwind();
            Sites.Bucket = Buckets.StepOther;
        }

        public void Before(World world, SubstepPhase phase, in Substep substep)
        {
            if (phase == 0) Substeps += 1;
            Sites.Unwind();
            Sites.Bucket = Buckets.Sub(phase);
            _subAt = GC.GetAllocatedBytesForCurrentThread();
        }

        public void After(World world, SubstepPhase phase, in Substep substep)
        {
            Bytes[Buckets.Sub(phase)] += GC.GetAllocatedBytesForCurrentThread() - _subAt;
            Sites.Unwind();
            Sites.Bucket = Buckets.Step(StepPhase.Substeps);
        }
    }

    /// <summary>
    /// Allocations counted (PB0 item 3, roadmap 5.1 P1's first half), and the generated-field writes counted (item 4):
    /// - `alloc [--fight F]`: the fight (duel-sengoku by default) run whole once to warm it, then again from world 0 with the counting probe:
    ///   bytes a step in the think, in each step phase and between them, bytes a substep in each substep phase. Exact (CoreCLR's per-thread
    ///   count), in an ordinary build. Every hash checked against the fixture's, outside the counted regions.
    /// - `sites [--fight F] [--top N]`: the same run in the counting build (unity/bench/count: a rewritten copy of Hacs.Sim.dll beside a copy
    ///   of the bench), each byte put to the site that allocated it, and each write to a key-logged class's public field counted: the top
    ///   sources by phase, the roadmap's suspects each with its number, and the field writes a step.
    /// </summary>
    internal static class StepAllocations
    {
        private static string F(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>Bytes counted over one run from world 0 (a warm run before it, uncounted).</summary>
        public sealed class Count
        {
            public string Fight;
            public int Steps;
            public long Substeps;
            public long[] Bytes = new long[Buckets.Count];
            public long ThinkBytes, StepBytes;
            public string Differs;
        }

        public static Count Run(Tables tables, AiData ai, string name, Action before = null, int warm = 1)
        {
            BenchFight fight = BenchFight.Read(name);
            var count = new Count { Fight = name, Steps = fight.Steps };
            // (warm runs: the JIT's, the statics' and the shared tables' first-use allocations are not the step's)
            Sites.Bucket = Buckets.None;
            for (int i = 0; i < warm && count.Differs == null; i++) RunOnce(tables, ai, fight, null, count);
            if (count.Differs != null) return count;
            count.ThinkBytes = count.StepBytes = 0;
            before?.Invoke();
            var probe = new AllocationProbe();
            RunOnce(tables, ai, fight, probe, count);
            Sites.Bucket = Buckets.None;
            count.Substeps = probe.Substeps;
            count.Bytes = probe.Bytes;
            count.Bytes[Buckets.Think] = count.ThinkBytes;
            long phases = 0;
            for (int p = 0; p < Stepping.StepPhaseCount; p++) phases += probe.Bytes[Buckets.Step((StepPhase)p)];
            count.Bytes[Buckets.StepOther] = count.StepBytes - phases;
            // (the Substeps step phase holds the substep phases: its own bucket is the loop's code between them)
            long sub = 0;
            for (int q = 0; q < Stepping.SubstepPhaseCount; q++) sub += probe.Bytes[Buckets.Sub((SubstepPhase)q)];
            count.Bytes[Buckets.Step(StepPhase.Substeps)] -= sub;
            return count;
        }

        private static void RunOnce(Tables tables, AiData ai, BenchFight fight, AllocationProbe probe, Count count)
        {
            World world = fight.Make(tables, ai);
            OrderedSet<double> still = OrcFights.Still(fight.Name, world);
            for (int k = 0; k < fight.Steps; k++)
            {
                if (probe != null) { Sites.Unwind(); Sites.Bucket = Buckets.Think; }
                long a = GC.GetAllocatedBytesForCurrentThread();
                Hacs.Sim.AI.Think.ThinkAll(ai, world, fight.Dt, still);
                long b = GC.GetAllocatedBytesForCurrentThread();
                Sites.Bucket = Buckets.None;
                if (Hacs.Game.WorldHash.Of(world) != fight.Hashes[k, 0]) { count.Differs = "step " + (k + 1) + " after the think"; return; }
                if (probe != null) { Sites.Unwind(); Sites.Bucket = Buckets.StepOther; }
                long c = GC.GetAllocatedBytesForCurrentThread();
                Stepping.Step(world, fight.Dt, probe);
                long d = GC.GetAllocatedBytesForCurrentThread();
                Sites.Bucket = Buckets.None;
                count.ThinkBytes += b - a;
                count.StepBytes += d - c;
                if (Hacs.Game.WorldHash.Of(world) != fight.Hashes[k, 1]) { count.Differs = "step " + (k + 1) + " after the step"; return; }
            }
        }

        /// <summary>The by-phase report of <see cref="Run"/>.</summary>
        public static string Report(Count c)
        {
            var text = new StringBuilder();
            if (c.Differs != null) return c.Fight + ": the hashes differ at " + c.Differs + "; nothing counted\n";
            double perSub = c.Substeps > 0 ? (double)c.Steps / c.Substeps : 0;
            long substepPath = 0;
            for (int q = 0; q < Stepping.SubstepPhaseCount; q++) substepPath += c.Bytes[Buckets.Sub((SubstepPhase)q)];
            substepPath += c.Bytes[Buckets.Step(StepPhase.Substeps)];
            text.Append(c.Fight).Append(": ").Append(c.Steps).Append(" steps, ").Append(c.Substeps).Append(" substeps, every hash the fixture's (a warm run first, uncounted)\n");
            text.Append("think: ").Append(F((double)c.ThinkBytes / c.Steps, "0")).Append(" B a step\n");
            text.Append("step: ").Append(F((double)c.StepBytes / c.Steps, "0")).Append(" B a step, of which the substep path ").Append(F((double)substepPath / c.Steps, "0"))
                .Append(" (").Append(F((double)substepPath / c.Substeps, "0")).Append(" B a substep)\n");
            text.Append("\n| Bucket | B a step | B a substep |\n|---|---:|---:|\n");
            for (int b = 1; b < Buckets.Count; b++)
            {
                if (c.Bytes[b] == 0) continue;
                text.Append("| ").Append(Buckets.Name(b)).Append(" | ").Append(F((double)c.Bytes[b] / c.Steps, "0.0")).Append(" | ")
                    .Append(Buckets.IsSub(b) || b == Buckets.Step(StepPhase.Substeps) ? F((double)c.Bytes[b] / c.Substeps, "0.0") : "-").Append(" |\n");
            }
            return text.ToString();
        }

        /// <summary>The substep path's bytes over the run: the substep phases and the loop between them.</summary>
        public static long SubstepPath(Count c)
        {
            long sum = c.Bytes[Buckets.Step(StepPhase.Substeps)];
            for (int q = 0; q < Stepping.SubstepPhaseCount; q++) sum += c.Bytes[Buckets.Sub((SubstepPhase)q)];
            return sum;
        }

        // ---- the counting build's report ----

        private sealed class Site
        {
            public int Id;
            public string Kind, Method, Offset, Operand, Note;
        }

        private static List<Site> ReadSites(string file)
        {
            var list = new List<Site>();
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] cells = line.Split('\t');
                list.Add(new Site { Id = int.Parse(cells[0], CultureInfo.InvariantCulture), Kind = cells[1], Method = cells[2], Offset = cells[3], Operand = cells[4], Note = cells.Length > 5 ? cells[5] : "" });
            }
            return list;
        }

        private static string Short(string method)
        {
            // "System.Void Hacs.Sim.Physics.Contacts::CollideFighters(Hacs.Sim.Engine.World,...)" -> "Contacts::CollideFighters"
            int colons = method.IndexOf("::", StringComparison.Ordinal);
            if (colons < 0) return method;
            int space = method.LastIndexOf(' ', colons);
            string type = method.Substring(space + 1, colons - space - 1);
            int dot = type.LastIndexOf('.');
            if (dot >= 0) type = type.Substring(dot + 1);
            int paren = method.IndexOf('(', colons);
            return type + "::" + method.Substring(colons + 2, (paren < 0 ? method.Length : paren) - colons - 2);
        }

        public static int Cli(string[] args, bool counting)
        {
            string name = "duel-sengoku";
            int top = 12, warm = 1;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--fight") name = args[i + 1];
                if (args[i] == "--top") top = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "--warm") warm = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            Tables tables = Hacs.Content.HacsPack.LoadTables(file => SimFiles.Read("Data", file));
            AiData ai = AiData.Load(file => SimFiles.Read("Data", file));
            if (!counting)
            {
                Count c = Run(tables, ai, name, null, warm);
                Console.WriteLine(Report(c));
                return c.Differs == null ? 0 : 1;
            }

            bool instrumented = false;
            foreach (var reference in typeof(World).Assembly.GetReferencedAssemblies()) if (reference.Name == "Hacs.Sim.Bench") instrumented = true;
            string here = AppContext.BaseDirectory;
            if (!instrumented || !File.Exists(Path.Combine(here, "sites.tsv")))
            {
                Console.Error.WriteLine("sites: this Hacs.Sim.dll is not the counting build's (run unity/bench/count on the bench's output, then the bench from its counting/ folder)");
                return 2;
            }
            List<Site> sites = ReadSites(Path.Combine(here, "sites.tsv"));
            List<Site> stores = ReadSites(Path.Combine(here, "stores.tsv"));
            Count count = Run(tables, ai, name, () => Sites.Size(sites.Count, stores.Count, Buckets.Count), warm);
            Console.WriteLine(Report(count));
            if (count.Differs != null) return 1;
            Console.WriteLine(SitesReport(count, sites, stores, top));
            return 0;
        }

        private static string SitesReport(Count c, List<Site> sites, List<Site> stores, int top)
        {
            var text = new StringBuilder();
            int buckets = Buckets.Count;
            // Coverage: the sites' bytes against the exact count, per bucket group.
            long thinkSites = 0, stepSites = 0, subSites = 0;
            for (int s = 0; s < sites.Count; s++)
            {
                for (int b = 1; b < buckets; b++)
                {
                    long bytes = Sites.Bytes[s * buckets + b];
                    if (b == Buckets.Think) thinkSites += bytes;
                    else if (Buckets.IsSub(b) || b == Buckets.Step(StepPhase.Substeps)) subSites += bytes;
                    else stepSites += bytes;
                }
            }
            long substepPath = SubstepPath(c);
            text.Append("Sites' bytes against the exact count (the rest: allocations outside any bracketed site): think ").Append(thinkSites).Append(" of ").Append(c.ThinkBytes)
                .Append(", the substep path ").Append(subSites).Append(" of ").Append(substepPath).Append(", the step's other phases ").Append(stepSites).Append(" of ").Append(c.StepBytes - substepPath).Append("\n\n");

            // The top sites, in three groups.
            AppendTop(text, "think (B a step)", c, sites, top, b => b == Buckets.Think, c.Steps);
            AppendTop(text, "the step's phases but the substeps (B a step)", c, sites, top, b => b >= Buckets.StepOther && b < Buckets.Sub(0) && b != Buckets.Step(StepPhase.Substeps), c.Steps);
            AppendTop(text, "the substep path (B a substep)", c, sites, top, b => Buckets.IsSub(b) || b == Buckets.Step(StepPhase.Substeps), c.Substeps);

            // The suspects of roadmap 5.1.
            text.Append("## The roadmap's suspects\n\n| Suspect | Sites | Count a step | B a step | B a substep (on the substep path) |\n|---|---|---:|---:|---:|\n");
            Suspect(text, c, sites, "boxed enumerators of OrderedMap and OrderedSet (their GetEnumerator's iterator)",
                s => s.Kind == "newobj" && (s.Operand.Contains("OrderedMap`2/<GetEnumerator>") || s.Operand.Contains("OrderedSet`1/<GetEnumerator>") || s.Operand.Contains("OrderedMap`2/<ObjectKeys>")));
            Suspect(text, c, sites, "collideFighters' per-substep arrays (hips, beyond)", s => s.Kind == "newarr" && Short(s.Method) == "Contacts::CollideFighters");
            Suspect(text, c, sites, "a closure per call in Press (display class, delegate)", s => s.Kind == "newobj" && Short(s.Method).StartsWith("Press::", StringComparison.Ordinal) && (s.Operand.Contains("DisplayClass") || s.Operand.Contains("System.Func") || s.Operand.Contains("System.Action")));
            Suspect(text, c, sites, "new StanceFitTable() per man per step", s => s.Kind == "newobj" && s.Operand.Contains("StanceFitTable::.ctor"));
            Suspect(text, c, sites, "an adapter per think (new MoveWeaponOf)", s => s.Kind == "newobj" && s.Operand.Contains("MoveWeaponOf::.ctor"));
            Suspect(text, c, sites, "a fresh intent (new Intent)", s => s.Kind == "newobj" && s.Operand.Contains("Hacs.Sim.Engine.Intent::.ctor"));
            Suspect(text, c, sites, "key logs made (JsKeyLog: its object and its two lists, its params array; Copy)", s => Short(s.Method).StartsWith("JsKeyLog::", StringComparison.Ordinal) || (s.Kind == "newarr" && s.Note.Contains("JsKeysFrom")));
            Suspect(text, c, sites, "new double[3] (and three-element double array literals)", s => s.Kind == "newarr" && s.Note == "double[3]");
            Suspect(text, c, sites, "every other double[] (newarr System.Double of another or a computed length)", s => s.Kind == "newarr" && s.Operand == "System.Double" && s.Note != "double[3]");

            // The writes to the key-logged classes' generated fields.
            text.Append("\n## Writes to the key-logged classes' public fields (stfld; ldflda apart)\n\n");
            var byType = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
            long[] totals = new long[4];
            long nullableReads = 0;
            for (int s = 0; s < stores.Count; s++)
            {
                long think = Sites.Stores[s * buckets + Buckets.Think], step = 0;
                for (int b = Buckets.StepOther; b < buckets; b++) step += Sites.Stores[s * buckets + b];
                if (think == 0 && step == 0) continue;
                string type = stores[s].Operand;
                int colons = type.IndexOf("::", StringComparison.Ordinal);
                if (colons >= 0) type = type.Substring(0, colons);
                int space = type.LastIndexOf(' ');
                if (space >= 0) type = type.Substring(space + 1);
                bool address = stores[s].Kind == "ldflda";
                if (!byType.TryGetValue(type, out long[] row)) byType[type] = row = new long[4];
                row[address ? 2 : 0] += think;
                row[address ? 3 : 1] += step;
                totals[address ? 2 : 0] += think;
                totals[address ? 3 : 1] += step;
                // (an ldflda whose address goes to a Nullable's getter is a read of a double? or bool? field, never a write)
                if (address && stores[s].Note.StartsWith("call System.Nullable`1::get_", StringComparison.Ordinal) || address && stores[s].Note.StartsWith("call System.Nullable`1::GetValueOrDefault", StringComparison.Ordinal))
                    nullableReads += think + step;
            }
            text.Append("| Class | stfld a step, think | stfld a step, step | ldflda a step, think | ldflda a step, step |\n|---|---:|---:|---:|---:|\n");
            foreach (var row in byType)
                text.Append("| ").Append(row.Key).Append(" | ").Append(F((double)row.Value[0] / c.Steps, "0.0")).Append(" | ").Append(F((double)row.Value[1] / c.Steps, "0.0")).Append(" | ")
                    .Append(F((double)row.Value[2] / c.Steps, "0.0")).Append(" | ").Append(F((double)row.Value[3] / c.Steps, "0.0")).Append(" |\n");
            text.Append("| all | ").Append(F((double)totals[0] / c.Steps, "0.0")).Append(" | ").Append(F((double)totals[1] / c.Steps, "0.0")).Append(" | ")
                .Append(F((double)totals[2] / c.Steps, "0.0")).Append(" | ").Append(F((double)totals[3] / c.Steps, "0.0")).Append(" |\n");
            text.Append("\nGENERATED-FIELD WRITES A STEP (think + step, stfld): ").Append(F((double)(totals[0] + totals[1]) / c.Steps, "0.0"))
                .Append("; ldflda (an address taken) ").Append(F((double)(totals[2] + totals[3]) / c.Steps, "0.0")).Append(", of which a Nullable's getter (a read) ")
                .Append(F((double)nullableReads / c.Steps, "0.0")).Append(" and the rest (a ref, a struct's member: a write at most) ")
                .Append(F((double)(totals[2] + totals[3] - nullableReads) / c.Steps, "0.0")).Append('\n');
            return text.ToString();
        }

        private static void AppendTop(StringBuilder text, string title, Count c, List<Site> sites, int top, Func<int, bool> inGroup, long per)
        {
            int buckets = Buckets.Count;
            var rows = new List<KeyValuePair<long, string>>();
            for (int s = 0; s < sites.Count; s++)
            {
                for (int b = 1; b < buckets; b++)
                {
                    if (!inGroup(b)) continue;
                    long bytes = Sites.Bytes[s * buckets + b];
                    if (bytes == 0) continue;
                    long n = Sites.Count[s * buckets + b];
                    rows.Add(new KeyValuePair<long, string>(bytes, "| " + Buckets.Name(b) + " | " + Short(sites[s].Method) + " IL_" + sites[s].Offset + " | " + sites[s].Kind + " " + sites[s].Operand.Replace("|", "/")
                        + (sites[s].Note.Length > 0 ? " (" + sites[s].Note + ")" : "") + " | " + F((double)n / per, "0.00") + " | " + F((double)bytes / per, "0.0") + " |"));
                }
            }
            rows.Sort((x, y) => y.Key.CompareTo(x.Key));
            text.Append("## The top sources: ").Append(title).Append("\n\n| Bucket | Site | What | Count | Bytes |\n|---|---|---|---:|---:|\n");
            for (int i = 0; i < rows.Count && i < top; i++) text.Append(rows[i].Value).Append('\n');
            text.Append('\n');
        }

        private static void Suspect(StringBuilder text, Count c, List<Site> sites, string name, Func<Site, bool> match)
        {
            int buckets = Buckets.Count;
            long count = 0, bytes = 0, subBytes = 0;
            int matched = 0, live = 0;
            for (int s = 0; s < sites.Count; s++)
            {
                if (!match(sites[s])) continue;
                matched += 1;
                bool any = false;
                for (int b = 1; b < buckets; b++)
                {
                    long n = Sites.Count[s * buckets + b];
                    if (n == 0) continue;
                    any = true;
                    count += n;
                    bytes += Sites.Bytes[s * buckets + b];
                    if (Buckets.IsSub(b) || b == Buckets.Step(StepPhase.Substeps)) subBytes += Sites.Bytes[s * buckets + b];
                }
                if (any) live += 1;
            }
            text.Append("| ").Append(name).Append(" | ").Append(live).Append(" of ").Append(matched).Append(" reached | ").Append(F((double)count / c.Steps, "0.00")).Append(" | ")
                .Append(F((double)bytes / c.Steps, "0.0")).Append(" | ").Append(F((double)subBytes / c.Substeps, "0.0")).Append(" |\n");
        }
    }
}
