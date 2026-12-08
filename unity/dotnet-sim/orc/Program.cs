// ORC's command line: every recorded step of a corpus (unity/Tools~/live/orc.mjs --corpus) run in C# and diffed against the JS (OrcRunner),
// the report written as TABLE.md and results.json.
//
//   dotnet run -c Release --project unity/dotnet-sim/orc -- --corpus <dir> [--table <md>] [--json <file>] [--no-walk] [--fight <name>]
//   dotnet run -c Release --project unity/dotnet-sim/orc -- --think --corpus <dir> [--table <md>] [--fight <name>]   the think between ORC's
//   records (Sim/Tests/Orc/ThinkParity.cs; the records chosen by unity/Tools~/golden/ai-thinkparity.mjs)
//   dotnet run -c Release --project unity/dotnet-sim/orc -- --chain --corpus <dir> [--table <md>] [--fight <name>]   a fight thought and stepped
//   in C# from its first record, compared at every recorded step (Sim/Tests/Orc/OrcChain.cs); on a dense corpus (unity/Tools~/live/orc.mjs
//   --dense) every step's worldHash after the think and after the step too, and each fight alone from its first record
//   dotnet run -c Release --project unity/dotnet-sim/orc -- --whole --corpus <dense dir> [--table <md>] [--fight <name>]   A12: each dense fight
//   from C#'s own world 0 (Sim.CreateWorld of its recorded createWorld call, the set-up in C#; the flagship duels by FlagshipDuels too) to
//   its verdict (Sim/Tests/Orc/OrcFights.cs)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Tests.Orc
{
    public static class Program
    {
        private static string Argument(string[] args, string name)
        {
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        public static int Main(string[] args)
        {
            string corpus = Argument(args, "--corpus");
            if (corpus == null)
            {
                Console.Error.WriteLine("orc: --corpus <dir> [--table <md>] [--json <file>] [--no-walk] [--fight <name>]");
                return 2;
            }
            corpus = Path.GetFullPath(corpus);
            string only = Argument(args, "--fight");
            // (C8b part 3's hook: the think between ORC's think.json and 000-before-begin.json records, Sim/Tests/Orc/ThinkParity.cs)
            if (Array.IndexOf(args, "--think") >= 0) return ThinkParityRunner.Main(args, Tables.Load(name => SimFiles.Read("Data", name)), corpus, only, Argument(args, "--table"));
            // (W1 round 2: a fight chained from its first record, Sim/Tests/Orc/OrcChain.cs)
            if (Array.IndexOf(args, "--chain") >= 0) return OrcChainRunner.Main(Tables.Load(name => SimFiles.Read("Data", name)), corpus, only, Argument(args, "--table"));
            // (A12, W2c: each dense fight whole from C#'s world 0 to its verdict, Sim/Tests/Orc/OrcFights.cs)
            if (Array.IndexOf(args, "--whole") >= 0) return OrcWhole.Main(corpus, only, Argument(args, "--table"));
            var options = new OrcOptions { Walk = Array.IndexOf(args, "--no-walk") < 0 };
            Tables tables = Tables.Load(name => SimFiles.Read("Data", name));
            var runner = new OrcRunner(tables, options);
            var results = new List<OrcStepResult>();
            List<OrcRecordedStep> steps = OrcCorpus.Steps(corpus);
            for (int i = 0; i < steps.Count; i++)
            {
                if (only != null && steps[i].Fight != only) continue;
                OrcStepResult result = runner.Run(steps[i]);
                results.Add(result);
                string what = result.Outcome == OrcOutcome.Equal ? "" : OrcClass.Ran(result.Outcome) ? result.Differences[0].ToString()
                    : result.Phase + ": " + result.Reason + " @ " + result.Site;
                Console.WriteLine(result.Fight + "@" + result.Step.ToString(CultureInfo.InvariantCulture) + " " + result.Outcome.ToString().ToLowerInvariant() + " " + what
                    + (result.DriftPhase != null ? " | drift after " + result.DriftPhase : "") + " (" + result.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms)");
            }
            string command = Argument(args, "--command") ?? "node unity/Tools~/live/orc.mjs --table --walk --out <dir>  (record and run; --no-record to run only)";
            string table = Argument(args, "--table");
            if (table != null) File.WriteAllText(table, OrcCorpus.Table(corpus, results, command));
            string json = Argument(args, "--json");
            if (json != null) File.WriteAllText(json, OrcCorpus.Json(results));
            var counts = new int[OrcClass.Count];
            for (int i = 0; i < results.Count; i++) counts[(int)results[i].Outcome] += 1;
            var line = new System.Text.StringBuilder("orc: " + results.Count + " steps:");
            for (int c = 0; c < OrcClass.Count; c++) line.Append(' ').Append(counts[c]).Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(c + 1 < OrcClass.Count ? "," : "");
            Console.WriteLine(line.ToString());
            return 0;
        }
    }
}
