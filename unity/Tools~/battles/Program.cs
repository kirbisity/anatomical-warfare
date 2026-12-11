// Slice G10's runner (README.md beside it): a battle fought by the C# simulation from its world 0, to its verdict, and written as the replay
// the viewer plays.
//
//   dotnet run -c Release --project unity/Tools~/battles -- record --fight sarhu60 --world0 D/world0 --out D [--title T] [--place P]
//       [--steps N | --max-steps N] [--tail S] [--stride K] [--no-judge] [--js D/js.json] [--tree SHA] [--watch]
//   dotnet run ... -- record --fight duel-sengoku --flagship [--seed N] [--driver sim|replay] --out D ...
//   dotnet run ... -- compare A.bytes B.bytes          the two replays inflated, byte for byte (exit 1 if they differ)
//
// `record` writes D/cs.bytes (HRPL v12, gzip) and D/cs.json: the men and their sides, the steps and frames, the verdict (winner, how, the step
// it came at), what stopped it (a NotPortedException's text and its C# site), the time it took; with --js (jsbattle.mjs's js.json, which holds
// the JS's worldHash after every step) the steps the two runs stayed equal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Orc;
using Hacs.Viewer;

namespace Hacs.Battles
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 0) { Console.Error.WriteLine("battles: record | compare (README.md)"); return 2; }
            switch (args[0])
            {
                case "record": return Record(args);
                case "compare": return Compare(args[1], args[2]);
                default: Console.Error.WriteLine("battles: no mode " + args[0] + " (record, compare)"); return 2;
            }
        }

        private static string Arg(string[] args, string name)
        {
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static bool Flag(string[] args, string name) => Array.IndexOf(args, name) >= 0;

        private static int Int(string[] args, string name, int or) => Arg(args, name) is string s ? int.Parse(s, CultureInfo.InvariantCulture) : or;

        private static int Record(string[] args)
        {
            string fight = Arg(args, "--fight") ?? throw new ArgumentException("record: --fight");
            string outDir = Arg(args, "--out") ?? throw new ArgumentException("record: --out");
            bool judge = !Flag(args, "--no-judge");
            Directory.CreateDirectory(outDir);
            var load = System.Diagnostics.Stopwatch.StartNew();
            var data = new BattleData();
            Console.Error.WriteLine("battles: the tables, the AI's data and the faces loaded in " + load.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms");
            BattleStart start;
            if (Arg(args, "--world0") is string world0) start = BattleStarts.Args(data, fight, world0, Arg(args, "--title"), Arg(args, "--place"), judge);
            else if (Flag(args, "--flagship"))
            {
                double? seed = Arg(args, "--seed") is string s ? double.Parse(s, CultureInfo.InvariantCulture) : (double?)null;
                start = BattleStarts.CreateSim(data, fight, seed, Arg(args, "--title"), Arg(args, "--place"), Arg(args, "--driver") ?? "sim", judge);
            }
            else if (Arg(args, "--level") is string level) start = BattleStarts.Level(data, level, double.Parse(Arg(args, "--seed") ?? "1", CultureInfo.InvariantCulture));
            else throw new ArgumentException("record: --world0 DIR, --flagship or --level KEY");

            // --watch: each step looked at for what a watcher would see go wrong (Watch.cs), the world kept from its making
            Watch watch = Flag(args, "--watch") ? new Watch() : null;
            World made = null;
            if (watch != null)
            {
                Func<World> make = start.Make;
                Action<World> step = start.Step;
                start.Make = () => made = make();
                start.Step = world =>
                {
                    step(world);
                    watch.After(world);
                };
            }
            // --trace-man N [--trace-from A --trace-to B --trace-every K]: SRC-1's trace of one man (Src1Trace.cs)
            if (Arg(args, "--trace-man") is string traceMan)
            {
                var trace = new Src1Trace(int.Parse(traceMan, CultureInfo.InvariantCulture), Int(args, "--trace-from", 1), Int(args, "--trace-to", 1 << 30), Int(args, "--trace-every", 1));
                Action<World> stepped = start.Step;
                start.Step = world =>
                {
                    stepped(world);
                    trace.After(world);
                };
            }
            List<string> js = null;
            if (Arg(args, "--js") is string jsFile)
            {
                js = new List<string>();
                foreach (DataNode hash in Data.ParseJson(File.ReadAllText(jsFile), "js.json")["hashes"].Items) js.Add(hash.Text()); // js-for-of
            }
            var run = new BattleRun
            {
                Stride = Int(args, "--stride", 1),
                Steps = Int(args, "--steps", 0),
                MaxSteps = Int(args, "--max-steps", 54000),
                TailSeconds = Arg(args, "--tail") is string tail ? double.Parse(tail, CultureInfo.InvariantCulture) : 3,
                Hash = js != null ? world => Hacs.Game.WorldHash.Of(world) : (Func<World, string>)null,
                Progress = steps => Console.Error.WriteLine("battles: " + fight + ": step " + steps),
                SayEvery = 1800,
            };
            string bytesPath = Path.Combine(outDir, "cs.bytes");
            string spill = Path.Combine(outDir, "cs.frames.tmp");
            BattleResult result;
            using (var output = File.Create(bytesPath))
            using (var frames = new FileStream(spill, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose))
                result = BattleRecorder.Record(data.T, data.Faces, start, run, output, frames);
            int equal = -1;
            if (js != null)
            {
                equal = 0;
                while (equal < result.Hashes.Count && equal < js.Count && result.Hashes[equal] == js[equal]) equal++;
            }
            if (watch != null && made != null) File.WriteAllText(Path.Combine(outDir, "watch.json"), watch.Json(made));
            string summary = Summary(result, Arg(args, "--tree"), equal, js?.Count ?? -1);
            File.WriteAllText(Path.Combine(outDir, "cs.json"), summary);
            Console.WriteLine(summary);
            return 0;
        }

        private static string Str(string s)
        {
            if (s == null) return "null";
            var o = new StringBuilder("\"");
            foreach (char c in s) // js-for-of
            {
                if (c == '"' || c == '\\') o.Append('\\').Append(c);
                else if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else o.Append(c);
            }
            return o.Append('"').ToString();
        }

        private static string Num(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        private static string Summary(BattleResult r, string tree, int equal, int jsSteps)
        {
            var o = new StringBuilder("{");
            o.Append("\"fight\":").Append(Str(r.Key)).Append(",\"title\":").Append(Str(r.Title)).Append(",\"made\":").Append(Str(r.Made)).Append(",\"driver\":").Append(Str(r.Driver));
            o.Append(",\"tree\":").Append(Str(tree)).Append(",\"runtime\":").Append(Str(".NET " + Environment.Version));
            o.Append(",\"men\":").Append(r.Men).Append(",\"red\":").Append(r.Red).Append(",\"blue\":").Append(r.Blue).Append(",\"riders\":").Append(r.Riders);
            o.Append(",\"steps\":").Append(r.Steps).Append(",\"frames\":").Append(r.Frames).Append(",\"stride\":").Append(r.Stride).Append(",\"events\":").Append(r.Events);
            o.Append(",\"rawBytes\":").Append(r.RawBytes).Append(",\"fileBytes\":").Append(r.FileBytes);
            if (r.Verdict != null)
            {
                o.Append(",\"verdict\":{\"winner\":").Append(Str(r.Verdict.Winner)).Append(",\"how\":").Append(Str(r.Verdict.How)).Append(",\"since\":").Append(Num(r.Verdict.Since))
                    .Append(",\"time\":").Append(Num(r.Verdict.Time)).Append(",\"step\":").Append(r.VerdictStep).Append('}');
            }
            else o.Append(",\"verdict\":null");
            o.Append(",\"over\":").Append(r.Over ? "true" : "false");
            if (r.Stop != null)
            {
                o.Append(",\"stop\":{\"type\":").Append(Str(r.Stop.GetType().Name)).Append(",\"message\":").Append(Str(r.Stop.Message)).Append(",\"site\":").Append(Str(OrcRunner.SiteOf(r.Stop)))
                    .Append(",\"step\":").Append(r.StopStep).Append('}');
            }
            else o.Append(",\"stop\":null");
            if (equal >= 0) o.Append(",\"equalToJs\":").Append(equal).Append(",\"jsSteps\":").Append(jsSteps);
            o.Append(",\"wallMs\":").Append(Num(Math.Round(r.WallMs))).Append(",\"stepMs\":").Append(Num(Math.Round(r.StepMs))).Append(",\"msAStep\":")
                .Append(Num(r.Steps > 0 ? Math.Round(r.StepMs / r.Steps * 1000) / 1000 : 0)).Append(",\"encodeMs\":").Append(Num(Math.Round(r.EncodeMs)));
            return o.Append("}\n").ToString();
        }

        private static byte[] Inflate(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 2 || file[0] != 0x1f || file[1] != 0x8b) return file;
            using var input = new MemoryStream(file);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }

        /// <summary>Two replays inflated, byte for byte: the first byte that differs, or equal.</summary>
        private static int Compare(string a, string b)
        {
            byte[] x = Inflate(a), y = Inflate(b);
            int n = Math.Min(x.Length, y.Length), at = 0;
            while (at < n && x[at] == y[at]) at++;
            if (at == n && x.Length == y.Length)
            {
                Console.WriteLine("compare: equal, " + x.Length + " bytes inflated (" + Path.GetFileName(a) + ", " + Path.GetFileName(b) + ")");
                return 0;
            }
            Console.WriteLine("compare: DIFFERENT at byte " + at + " of " + x.Length + " and " + y.Length + " inflated");
            return 1;
        }
    }
}
