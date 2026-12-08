// ORACLE-CS's command line: the behaviour oracle's duel and reference jobs (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH) fought by the C#
// core and compared job by job with the JS's fight of each (unity/oracle/jobs-37c54d48-s32.json, unity/Tools~/oracle-jobs.mjs); the runner is
// Sim/Tests/Oracle/OracleRunner.cs.
//
//   dotnet run -c Release --project unity/dotnet-sim/oracle -- [--jobs <file>] [--threads 4] [--only <id prefix>] [--sample]
//                                                              [--table <md>] [--json <file>] [--candidate <file>] [--commit <sha>]
//       fights the jobs (--only: those whose id starts so; --sample: the gate's, OracleJobsTests'); the first line of the output is the
//       count (exact, differing, stopped, threw, not attempted), then every job that is not exact. --table: the exact table. --json: every
//       job's outcome, one a line. --candidate: the fought jobs' `{ job, out }` in the oracle's schema, for
//       `node tools/oracle.js --rebuild <file> --out <candidate>` and `node tools/oraclecheck.js <candidate> --baseline ... --only <prefix>`.
//   dotnet run -c Release --project unity/dotnet-sim/oracle -- --dense <id> --against <file>
//       one job against `node unity/Tools~/oracle-jobs.mjs --dense <id> --out <file>`: the first step and half whose worldHash differs.
// Exit 0 when the run was made (a job that is not exact is the run's finding, not its failure), 2 on a bad argument.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Tests.Oracle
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
            OracleCorpus corpus = OracleCorpus.Load(Argument(args, "--jobs"));
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            string denseId = Argument(args, "--dense");
            if (denseId != null)
            {
                string against = Argument(args, "--against");
                OracleJob one = corpus.Jobs.Find(job => job.Id == denseId);
                if (one == null || against == null)
                {
                    Console.Error.WriteLine("oracle: --dense <id> --against <file> (no job " + denseId + ", or no file)");
                    return 2;
                }
                Console.WriteLine(OracleRunner.Dense(tables, ai, corpus, one, against));
                return 0;
            }
            int threads = int.Parse(Argument(args, "--threads") ?? "4", CultureInfo.InvariantCulture);
            string only = Argument(args, "--only");
            List<OracleJob> jobs = Array.IndexOf(args, "--sample") >= 0 ? corpus.Sample() : corpus.Jobs;
            if (only != null) jobs = jobs.FindAll(job => job.Id.StartsWith(only, StringComparison.Ordinal));
            var clock = Stopwatch.StartNew();
            OracleResult[] results = OracleRunner.RunAll(tables, ai, corpus, jobs, threads, (result, done) =>
            {
                if (done % 50 == 0) Console.Error.WriteLine(done + "/" + jobs.Count + " jobs, " + clock.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
            });
            double seconds = clock.Elapsed.TotalSeconds;
            Console.WriteLine(OracleRunner.Summary(corpus, results));
            Console.WriteLine("oracle-cs: " + jobs.Count + " job(s) on " + threads + " thread(s) in " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            for (int i = 0; i < results.Length; i++)
                if (results[i].Outcome != OracleOutcome.Exact) Console.WriteLine(OracleRunner.Line(results[i]));
            string command = "dotnet run -c Release --project unity/dotnet-sim/oracle -- " + string.Join(" ", args);
            string table = Argument(args, "--table");
            if (table != null) File.WriteAllText(table, OracleRunner.Table(corpus, results, command, seconds, threads));
            string json = Argument(args, "--json");
            if (json != null) File.WriteAllText(json, OracleRunner.Json(results));
            string candidate = Argument(args, "--candidate");
            if (candidate != null) File.WriteAllText(candidate, OracleRunner.Candidate(corpus, results, Argument(args, "--commit"), seconds));
            return 0;
        }
    }
}
