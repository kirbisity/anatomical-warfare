// ORACLE-CS's command line: the behaviour oracle's duel and reference jobs (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH) fought by the C#
// core and compared job by job with the JS's fight of each (unity/oracle/jobs-515af919-s32.json, unity/Tools~/oracle-jobs.mjs); the runner is
// Sim/Tests/Oracle/OracleRunner.cs.
//
//   dotnet run -c Release --project unity/dotnet-sim/oracle -- [--jobs <file>] [--threads 4] [--only <id prefix>] [--sample]
//                                                              [--table <md>] [--json <file>] [--candidate <file>] [--commit <sha>]
//       fights the jobs (--only: those whose id starts so; --sample: the gate's, OracleJobsTests'); the first line of the output is the
//       count (exact, differing, stopped, threw, not attempted), then every job that is not exact. --table: the exact table. --json: every
//       job's outcome, one a line. --candidate: the fought jobs' `{ job, out }` in the oracle's schema, for
//       `node tools/oracle.js --rebuild <file> --out <candidate>` and `node tools/oraclecheck.js <candidate> --baseline ... --only <prefix>`.
//   dotnet run -c Release --project unity/dotnet-sim/oracle -- --set x1 --ledger FILE | --ledger-check [--digest-file FILE] [--x1-dir DIR]
//       O2-4a: the x1 job set (unity/Tools~/oracle2/jobs-x1.mjs; its jobs file unity/oracle2/x1-world0/index.json) in ORACLE-2's ledger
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

        /// <summary>
        /// ORACLE-2's ledger (OracleLedger.cs): `--ledger FILE` writes every job's line; `--ledger-dense IDS --from SECOND --ledger FILE` the
        /// dense second pass (IDS comma-separated, each optionally `id@second`); `--perturb 'module.js:TABLE.key*factor'` scales a number first;
        /// `--ledger-check` fights the 1,056 jobs and compares each line's sha256 with unity/oracle2/ledger-515af919-s32.digest.json
        /// (`--digest-file` another), exit 1 on a difference. With `--set x1` the x1 jobs (OracleX1.cs), and `--ledger-check` against
        /// unity/oracle2/ledger-515af919-x1.digest.json unless `--digest-file` names another (the C#'s own: ledger-515af919-x1.cs.digest.json).
        /// </summary>
        private static int Ledger(string[] args, Tables tables, AiData ai, OracleCorpus corpus, List<OracleJob> jobs, int threads)
        {
            string perturb = Argument(args, "--perturb");
            tables = OracleLedger.Perturbed(tables, perturb);
            string file = Argument(args, "--ledger");
            string denseArg = Argument(args, "--ledger-dense");
            var clock = Stopwatch.StartNew();
            Action<int> progress = done =>
            {
                if (done % 100 == 0) Console.Error.WriteLine("ledger: " + done + " jobs, " + clock.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s");
            };
            if (denseArg != null)
            {
                if (file == null) { Console.Error.WriteLine("oracle: --ledger-dense needs --ledger FILE"); return 2; }
                string fromArg = Argument(args, "--from");
                var wanted = new List<KeyValuePair<OracleJob, int>>();
                foreach (string item in denseArg.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = item.Split('@');
                    OracleJob job = corpus.Jobs.Find(j => j.Id == parts[0]);
                    string second = parts.Length > 1 ? parts[1] : fromArg;
                    if (job == null || second == null || !int.TryParse(second, NumberStyles.None, CultureInfo.InvariantCulture, out int from))
                    {
                        Console.Error.WriteLine("oracle: --ledger-dense " + item + ": no such job, or no second (give id@second or --from)");
                        return 2;
                    }
                    wanted.Add(new KeyValuePair<OracleJob, int>(job, from));
                }
                var denseJobs = new List<OracleJob>();
                foreach (KeyValuePair<OracleJob, int> w in wanted) denseJobs.Add(w.Key);
                string[] dense = OracleLedger.Lines(tables, ai, corpus, denseJobs, threads, job => wanted.Find(w => w.Key == job).Value, progress);
                File.WriteAllText(file, OracleLedger.File(dense, perturb, denseJobs.Count, true), new System.Text.UTF8Encoding(false));
                Console.WriteLine("ledger --dense: " + denseJobs.Count + " jobs in " + clock.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s -> " + file);
                return 0;
            }
            // (O2-4a: the x1 set goes on past a job the C# stops in; each is listed, and its line is left out of the ledger)
            List<string> stops = Argument(args, "--set") == "x1" ? new List<string>() : null;
            string[] lines = OracleLedger.Lines(tables, ai, corpus, jobs, threads, null, progress, stops);
            double seconds = clock.Elapsed.TotalSeconds;
            long bytes = 0;
            int written = 0;
            foreach (string line in lines) if (line != null) { bytes += line.Length + 1; written += 1; }
            Console.WriteLine("ledger: " + jobs.Count + " jobs in " + seconds.ToString("0", CultureInfo.InvariantCulture) + " s on " + threads + " thread(s); " + (bytes / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB");
            if (stops != null)
            {
                stops.Sort(StringComparer.Ordinal);
                Console.WriteLine("ledger: " + stops.Count + " job(s) the C# stops in" + (stops.Count > 0 ? ":" : ""));
                foreach (string stop in stops) Console.WriteLine("  " + stop);
            }
            if (file != null)
            {
                File.WriteAllText(file, OracleLedger.File(lines, perturb, written, false), new System.Text.UTF8Encoding(false));
                Console.WriteLine("ledger: wrote " + file);
            }
            if (Array.IndexOf(args, "--ledger-check") >= 0)
            {
                if (perturb != null) { Console.Error.WriteLine("oracle: --ledger-check is the committed corpus only (no --perturb)"); return 2; }
                string digest = Argument(args, "--digest-file") ?? (Argument(args, "--set") == "x1" ? OracleX1.DefaultDigest : OracleLedger.DefaultDigest);
                List<string> differing = OracleLedger.CheckDigest(jobs, lines, digest, out int checkedJobs);
                Console.WriteLine("ledger-check: " + (checkedJobs - differing.Count) + " of " + checkedJobs + " lines' sha256 are the digest's (" + Path.GetFileName(digest) + "); " + differing.Count + " differ; " + seconds.ToString("0", CultureInfo.InvariantCulture) + " s on " + threads + " thread(s)");
                for (int i = 0; i < differing.Count && i < 20; i++) Console.WriteLine("  differs: " + differing[i]);
                if (checkedJobs == 0 || differing.Count > 0) return 1;
            }
            return 0;
        }

        public static int Main(string[] args)
        {
            if (Array.IndexOf(args, "--bench") >= 0) return OracleBench.Cli(args); // O2-3: the bench (unity/oracle2/bench; OracleBench.cs)
            // O2-4a: `--set x1` fights the x1 job set (unity/oracle2/x1-world0/index.json, or --x1-dir DIR; OracleX1.cs) in place of the 1,056.
            string set = Argument(args, "--set") ?? "s32";
            if (set != "s32" && set != "x1") { Console.Error.WriteLine("oracle: --set " + set + ": s32 (the 1,056, the default) or x1"); return 2; }
            OracleCorpus corpus = set == "x1" ? OracleX1.Load(Argument(args, "--x1-dir")) : OracleCorpus.Load(Argument(args, "--jobs"));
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
            if (only != null)
            {
                string[] prefixes = only.Split(',');
                jobs = jobs.FindAll(job => Array.Exists(prefixes, prefix => job.Id.StartsWith(prefix, StringComparison.Ordinal)));
            }
            if (Array.IndexOf(args, "--ledger-check") >= 0 || Argument(args, "--ledger") != null || Argument(args, "--ledger-dense") != null)
                return Ledger(args, tables, ai, corpus, jobs, threads);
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
