// Hacs.Repeat (README.md beside it): is a battle fought the same the second time in one process as the first time in a fresh one?
//
//   plan  [--count N] [--seed S] [--max-steps M] [--small]                 the plan, a JSON line a battle
//   one   --battle I [--runs K] [--plan FILE] [--out FILE]                 a fresh process: battle I, K times on one host ("Fight again")
//   chain [--plan FILE] [--out FILE]                                       one process: every battle twice, in order, as a session of play
//   seq   --battles 3,3,7 [--warmup on|off] [--fine A:B] [--plan FILE]     any sequence (the same index again at once: the same host)
//   all   --out DIR [--count N] [--seed S] [--max-steps M] [--jobs J] [--small]
//         chain and every battle's fresh run as child processes, compared; DIR/report.txt, report.json; exit 1 on a difference or an error
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Hacs.Game.Host;

namespace Hacs.Repeat
{
    internal static class Program
    {
        private static string Arg(string[] args, string name)
        {
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static bool Flag(string[] args, string name) => Array.IndexOf(args, name) >= 0;
        private static int Int(string[] args, string name, int or) => Arg(args, name) is string s ? int.Parse(s, CultureInfo.InvariantCulture) : or;

        private static int Main(string[] args)
        {
            // (the culture the tool runs in is the machine's, as the player's: a decimal comma there is the game's to bear)
            if (args.Length == 0) { Console.Error.WriteLine("repeat: plan | one | chain | seq | all (README.md)"); return 2; }
            switch (args[0])
            {
                case "plan":
                    foreach (Battle b in PlanOf(args, Runner.LoadData())) Console.WriteLine(b.Line());
                    return 0;
                case "one":
                {
                    int i = Int(args, "--battle", 0), runs = Int(args, "--runs", 2);
                    return Seq(args, Enumerable.Repeat(i, runs).ToList(), Flag(args, "--warmup") ? Arg(args, "--warmup") == "on" : false);
                }
                case "chain":
                {
                    LiveHostData data = Runner.LoadData();
                    List<Battle> plan = PlanOf(args, data);
                    var order = new List<int>();
                    for (int i = Int(args, "--from", 0); i < plan.Count; i++) { order.Add(i); order.Add(i); }
                    return Seq(args, order, Arg(args, "--warmup") != "off", data, plan);
                }
                case "seq":
                {
                    var order = (Arg(args, "--battles") ?? throw new ArgumentException("seq: --battles 1,1,2")).Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
                    return Seq(args, order, Arg(args, "--warmup") == "on");
                }
                case "all": return All(args);
                default: Console.Error.WriteLine("repeat: no mode " + args[0]); return 2;
            }
        }

        private static List<Battle> PlanOf(string[] args, LiveHostData data)
        {
            if (Arg(args, "--plan") is string file)
            {
                var list = new List<Battle>();
                foreach (string line in File.ReadAllLines(file)) if (line.Length > 0) list.Add(Battle.Read(line));
                return list;
            }
            return Plan.Make(data.Game, Int(args, "--count", 60), Int(args, "--seed", 1225), Int(args, "--max-steps", 7200), Flag(args, "--small"));
        }

        private static int Seq(string[] args, List<int> order, bool warmUp, LiveHostData data = null, List<Battle> plan = null)
        {
            data ??= Runner.LoadData();
            plan ??= PlanOf(args, data);
            int from = int.MaxValue, to = -1;
            if (Arg(args, "--fine") is string fine)
            {
                string[] parts = fine.Split(':');
                from = int.Parse(parts[0], CultureInfo.InvariantCulture);
                to = int.Parse(parts[1], CultureInfo.InvariantCulture);
            }
            string outPath = Arg(args, "--out");
            bool temp = outPath == null;
            if (temp) outPath = Path.GetTempFileName();
            else if (File.Exists(outPath) && !Flag(args, "--append")) File.WriteAllText(outPath, "");
            new Runner(data, warmUp, from, to).Sequence(plan, order, outPath);
            if (temp) { Console.Write(File.ReadAllText(outPath)); File.Delete(outPath); }
            return 0;
        }

        // ---- all: the children, the comparison, the report ----

        private sealed class Child { public string Name; public string[] Args; public string Out; public Process P; public int Exit = int.MinValue; }

        private static Process Spawn(string[] args, string log)
        {
            var info = new ProcessStartInfo { FileName = Environment.ProcessPath, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (string a in args) info.ArgumentList.Add(a);
            var p = new Process { StartInfo = info };
            var sink = new StreamWriter(log, false) { AutoFlush = true };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (sink) sink.WriteLine(e.Data); };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (sink) sink.WriteLine(e.Data); };
            p.Start();
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            return p;
        }

        private static void RunAll(List<Child> children, int jobs, string dir)
        {
            var waiting = new Queue<Child>(children);
            var going = new List<Child>();
            int done = 0;
            while (waiting.Count > 0 || going.Count > 0)
            {
                while (going.Count < jobs && waiting.Count > 0)
                {
                    Child c = waiting.Dequeue();
                    c.P = Spawn(c.Args, Path.Combine(dir, c.Name + ".log"));
                    going.Add(c);
                }
                Thread.Sleep(200);
                for (int i = going.Count - 1; i >= 0; i--)
                {
                    if (!going[i].P.HasExited) continue;
                    going[i].P.WaitForExit();
                    going[i].Exit = going[i].P.ExitCode;
                    done++;
                    Console.Error.WriteLine("repeat: " + going[i].Name + " done (exit " + going[i].Exit + "), " + done + "/" + children.Count);
                    going.RemoveAt(i);
                }
            }
        }

        private static List<Trace> Traces(string file)
        {
            var list = new List<Trace>();
            if (!File.Exists(file)) return list;
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.Length == 0) continue;
                try { list.Add(Trace.Read(line)); }
                catch (Exception) { /* a line cut short by a process that died: the report says the run is missing */ }
            }
            return list;
        }

        /// <summary>Where two traces part: null if nowhere. The first window (steps) at which a hash differs, and which.</summary>
        private static string Differ(Trace a, Trace b, out int from, out int to)
        {
            from = to = -1;
            int n = Math.Min(a.Windows.Count, b.Windows.Count);
            for (int i = 0; i < n; i++)
            {
                Window x = a.Windows[i], y = b.Windows[i];
                bool world = x.World != y.World || x.Steps != y.Steps, packets = x.Packets != y.Packets;
                if (!world && !packets) continue;
                from = i > 0 ? a.Windows[i - 1].Steps : 0;
                to = Math.Max(x.Steps, y.Steps);
                string what = world && packets ? "world and packets" : world ? "world only" : x.Frames != y.Frames ? "packets only (frames among them)" : "packets only (no frame differs)";
                return what + (x.Steps != y.Steps ? " (steps " + x.Steps + " against " + y.Steps + ")" : "");
            }
            if (a.Windows.Count != b.Windows.Count || a.Steps != b.Steps) { from = n > 0 ? a.Windows[n - 1].Steps : 0; to = Math.Max(a.Steps, b.Steps); return "length (" + a.Steps + " steps against " + b.Steps + ", " + a.Stop + " against " + b.Stop + ")"; }
            if (a.Ended != b.Ended) return "verdict (" + a.Ended + " against " + b.Ended + ")";
            if (a.Recording != b.Recording) return "the bout's recording only (the packet the host sends as the bout ends)";
            if (a.Men != b.Men) return "men (" + a.Men + " against " + b.Men + ")";
            return null;
        }

        private static string KindsDiffer(Trace a, Trace b)
        {
            var names = new List<string>();
            foreach (int k in a.Kinds.Keys.Union(b.Kinds.Keys).OrderBy(k => k))
                if (!a.Kinds.TryGetValue(k, out string x) || !b.Kinds.TryGetValue(k, out string y) || x != y) names.Add(LivePackets.Name((byte)k));
            return string.Join(", ", names);
        }

        private static int All(string[] args)
        {
            string dir = Arg(args, "--out") ?? throw new ArgumentException("all: --out DIR");
            Directory.CreateDirectory(dir);
            int jobs = Int(args, "--jobs", 2);
            var clock = Stopwatch.StartNew();
            string planFile = Path.Combine(dir, "plan.jsonl");
            List<Battle> plan = PlanOf(args, Runner.LoadData());
            File.WriteAllLines(planFile, plan.Select(b => b.Line()));
            Console.Error.WriteLine("repeat: " + plan.Count + " battles planned (" + planFile + ")");
            string chainOut = Path.Combine(dir, "chain.jsonl");
            File.WriteAllText(chainOut, "");
            var children = new List<Child> { new Child { Name = "chain", Out = chainOut, Args = new[] { "chain", "--plan", planFile, "--out", chainOut } } };
            foreach (Battle b in plan)
            {
                string o = Path.Combine(dir, "fresh-" + b.I + ".jsonl");
                children.Add(new Child { Name = "fresh-" + b.I, Out = o, Args = new[] { "seq", "--battles", b.I.ToString(CultureInfo.InvariantCulture), "--warmup", "off", "--plan", planFile, "--out", o } });
            }
            RunAll(children, jobs, dir);
            var notes = new List<string>();
            // (a chain that died is taken up after the battle it died in, in a new process, and said)
            List<Trace> chain = Traces(chainOut);
            for (int tries = 0; tries < plan.Count; tries++)
            {
                int next = chain.Count == 0 ? 0 : chain[chain.Count - 1].Battle + 1;
                var have = new HashSet<int>(chain.Where(t => t.Run == 1).Select(t => t.Battle));
                if (plan.All(b => have.Contains(b.I)) || next >= plan.Count) break;
                int died = chain.Count == 0 ? 0 : chain[chain.Count - 1].Run == 1 ? next : next - 1;
                notes.Add("THE CHAIN'S PROCESS ENDED in battle " + died + " (" + plan[Math.Min(died, plan.Count - 1)].Label + "), see chain*.log; taken up from battle " + (died + 1) + " in a new process");
                if (died + 1 >= plan.Count) break;
                var again = new Child { Name = "chain-from-" + (died + 1), Args = new[] { "chain", "--plan", planFile, "--out", chainOut, "--append", "--from", (died + 1).ToString(CultureInfo.InvariantCulture) } };
                RunAll(new List<Child> { again }, 1, dir);
                chain = Traces(chainOut);
            }

            var report = new StringBuilder();
            var json = new StringBuilder("{\"battles\":").Append(plan.Count).Append(",\"findings\":[");
            int findings = 0;
            void Finding(Battle b, string kind, string text, string detail)
            {
                report.Append(kind).Append(": battle ").Append(b.I).Append(" (").Append(b.Label).Append(", seed ").Append(b.Seed).Append(", playAs ").Append(b.PlayAs).Append("): ").Append(text).Append('\n');
                if (!string.IsNullOrEmpty(detail)) report.Append("    ").Append(detail.Replace("\n", "\n    ")).Append('\n');
                json.Append(findings++ > 0 ? "," : "").Append("{\"battle\":").Append(b.I).Append(",\"kind\":").Append(Json.Str(kind)).Append(",\"text\":").Append(Json.Str(text)).Append(",\"detail\":").Append(Json.Str(detail)).Append(",\"plan\":").Append(b.Line()).Append('}');
            }
            int locates = 0;
            foreach (Battle b in plan)
            {
                Trace fresh = Traces(Path.Combine(dir, "fresh-" + b.I + ".jsonl")).FirstOrDefault();
                if (fresh == null) { Finding(b, "MISSING", "the fresh run wrote no trace (its process died: fresh-" + b.I + ".log)", null); continue; }
                foreach (string e in fresh.Errors) Finding(b, "ERROR", "fresh run", e);
                for (int run = 0; run < 2; run++)
                {
                    Trace t = chain.FirstOrDefault(x => x.Battle == b.I && x.Run == run);
                    string which = run == 0 ? "the chain's first run (after other battles)" : "the chain's second run (Fight again)";
                    if (t == null) { Finding(b, "MISSING", which + " wrote no trace", null); continue; }
                    for (int k = 0; k < t.Errors.Count; k++) if (k >= fresh.Errors.Count || t.Errors[k].Split('\n')[0] != fresh.Errors[k].Split('\n')[0]) Finding(b, "ERROR", which, t.Errors[k]);
                    string differ = Differ(t, fresh, out int from, out int to);
                    if (differ == null) continue;
                    string detail = "against the fresh process: " + differ + ", first in steps (" + from + ", " + to + "]; packet kinds that differ over the whole bout: " + KindsDiffer(t, fresh);
                    if (locates++ < Int(args, "--locate", 6)) detail += "\n" + Locate(dir, planFile, plan, b, run, t, from, to, chain);
                    Finding(b, "DIFFERENT", which, detail);
                }
            }
            json.Append("],\"notes\":[").Append(string.Join(",", notes.Select(Json.Str))).Append("],\"seconds\":").Append(((int)clock.Elapsed.TotalSeconds).ToString(CultureInfo.InvariantCulture)).Append('}');
            foreach (string note in notes) report.Append(note).Append('\n');
            string head = findings == 0 && notes.Count == 0
                ? "CLEAN: " + plan.Count + " battles, each twice in one process after one another, are the fresh process's runs hash for hash (world and packets every " + Runner.Every + " steps)\n"
                : findings + " finding(s) over " + plan.Count + " battles\n";
            long men = chain.Sum(t => (long)t.Men), steps = chain.Sum(t => (long)t.Steps);
            head += "chain: " + chain.Count + " runs, " + steps + " steps, most men " + (chain.Count > 0 ? chain.Max(t => t.Men) : 0) + ", " + chain.Count(t => t.Ended != null) + " to a verdict; " + (int)clock.Elapsed.TotalSeconds + " s in all\n";
            File.WriteAllText(Path.Combine(dir, "report.txt"), head + report);
            File.WriteAllText(Path.Combine(dir, "report.json"), json.ToString());
            Console.Write(head + report);
            return findings == 0 && notes.Count == 0 ? 0 : 1;
        }

        /// <summary>
        /// A difference looked at closer, by short sequences in new processes: whether the warm-up alone makes it; whether the short sequence
        /// (the battle twice; or the battle before twice, then it) makes it again; and if so, at which tick and in which men it begins.
        /// </summary>
        private static string Locate(string dir, string planFile, List<Battle> plan, Battle b, int run, Trace chainRun, int from, int to, List<Trace> chain)
        {
            string id = b.I.ToString(CultureInfo.InvariantCulture), fine = from + ":" + to;
            string F(string name) => Path.Combine(dir, "locate-" + b.I + "-" + run + "-" + name + ".jsonl");
            var kids = new List<Child>
            {
                new Child { Name = "locate-" + b.I + "-" + run + "-fresh", Out = F("fresh"), Args = new[] { "seq", "--battles", id, "--warmup", "off", "--fine", fine, "--plan", planFile, "--out", F("fresh") } },
                new Child { Name = "locate-" + b.I + "-" + run + "-warm", Out = F("warm"), Args = new[] { "seq", "--battles", id, "--warmup", "on", "--fine", fine, "--plan", planFile, "--out", F("warm") } },
            };
            string order;
            if (run == 1) order = id + "," + id;
            else
            {
                Trace before = chain.LastOrDefault(x => x.Pos < chainRun.Pos);
                order = before == null ? id : before.Battle + "," + before.Battle + "," + id;
            }
            kids.Add(new Child { Name = "locate-" + b.I + "-" + run + "-short", Out = F("short"), Args = new[] { "seq", "--battles", order, "--warmup", "on", "--fine", fine, "--plan", planFile, "--out", F("short") } });
            RunAll(kids, 1, dir);
            Trace fresh = Traces(F("fresh")).LastOrDefault(), warm = Traces(F("warm")).LastOrDefault(), shortRun = Traces(F("short")).LastOrDefault();
            var o = new StringBuilder();
            if (fresh == null || warm == null || shortRun == null) return "closer look: a short sequence wrote no trace (locate-*.log)";
            bool warmSame = Differ(warm, chainRun, out _, out _) == null, warmFresh = Differ(warm, fresh, out _, out _) == null;
            o.Append(warmFresh ? "the warm-up alone changes nothing (a fresh process with the warm-up is the fresh run)" : "THE WARM-UP ALONE changes the bout (a fresh process with LiveHost.WarmUp before the start differs from one without)");
            if (!warmFresh && warmSame) o.Append("; and with it the fresh process IS this run: the warm-up bout is the state kept");
            bool again = Differ(shortRun, chainRun, out _, out _) == null;
            o.Append("\nshort sequence `seq --battles ").Append(order).Append(" --warmup on --plan ").Append(planFile).Append("`: ").Append(again ? "makes this run again" : "does NOT make this run again (it needs more of the chain before it)");
            Trace near = again ? shortRun : !warmFresh ? warm : null;
            if (near != null)
            {
                int n = Math.Min(near.Fines.Count, fresh.Fines.Count);
                for (int i = 0; i < n; i++)
                {
                    Fine x = near.Fines[i], y = fresh.Fines[i];
                    var men = new List<int>();
                    for (int m = 0; m < Math.Min(x.Men.Count, y.Men.Count); m++) if (x.Men[m] != y.Men[m]) men.Add(m);
                    if (x.World == y.World && men.Count == 0 && x.Steps == y.Steps) continue;
                    o.Append("\nfirst tick apart: step ").Append(x.Steps).Append(x.Steps != y.Steps ? " (against " + y.Steps + ")" : "").Append("; men whose points differ (index in world.Fighters): ")
                        .Append(men.Count == 0 ? "none (the events' count, the steps or the generator's state)" : string.Join(",", men.Take(24)) + (men.Count > 24 ? " and " + (men.Count - 24) + " more" : "")).Append(" of ").Append(x.Men.Count);
                    break;
                }
            }
            return o.ToString();
        }
    }
}
