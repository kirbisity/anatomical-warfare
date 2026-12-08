// ORACLE-CS's rows: the behaviour oracle's duel and reference jobs fought by the C# core, exact against the JS's fight of each
// (unity/oracle/jobs-515af919-s32.json, written by unity/Tools~/oracle-jobs.mjs with --check; every `out` there is the committed oracle
// baseline's own). OracleRunner fights and compares; these rows hold the core to the C#'s committed measure of all 1,056
// (unity/oracle/csharp-515af919-s32.json, written by the CLI: `dotnet run -c Release --project unity/dotnet-sim/oracle -- --json <file>`):
//
// - the gate's sample (each matrix cell and each pair at seeds 1 and 2, each staff cell at seed 1, and the job a helmet comes off soonest
//   in, where ORACLE-CS found the core's one stop: 67 jobs): a job is exact, or it is not
//   and is what the measure holds for it (then the row is ignored, named as known with its stop or its first differing second: never a
//   pass); a job whose outcome is not the measure's fails, whichever way it moved (the measure is written again when the core is mended);
// - the whole 1,056 on four threads, explicit (minutes): every job's outcome the measure's line.
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Oracle
{
    public class OracleJobsTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly object Gate = new object();
        private static OracleCorpus _corpus;
        private static Dictionary<string, string> _measure;

        private static OracleCorpus Corpus
        {
            get
            {
                lock (Gate) return _corpus ?? (_corpus = OracleCorpus.Load());
            }
        }

        private static string MeasurePath => Path.Combine(Path.GetDirectoryName(OracleCorpus.DefaultPath), "csharp-515af919-s32.json");

        /// <summary>The C#'s committed measure: each job's line (OracleRunner.JsonLine), by its id.</summary>
        private static Dictionary<string, string> Measure
        {
            get
            {
                lock (Gate)
                {
                    if (_measure != null) return _measure;
                    var measure = new Dictionary<string, string>();
                    foreach (DataNode line in Data.Parse(File.ReadAllText(MeasurePath), "csharp-515af919-s32.json")["jobs"].Items) // js-for-of
                        measure[line["id"].Text()] = OracleOut.JsonOf(line);
                    return _measure = measure;
                }
            }
        }

        private static IEnumerable<string> SampleIds()
        {
            foreach (OracleJob job in Corpus.Sample()) yield return job.Id;
        }

        [Test]
        public void TheSampleIsEachCellFromBothCorners()
        {
            List<OracleJob> sample = Corpus.Sample();
            var cells = new HashSet<string>();
            var all = new HashSet<string>();
            for (int i = 0; i < sample.Count; i++) cells.Add(sample[i].Cell);
            for (int i = 0; i < Corpus.Jobs.Count; i++) all.Add(Corpus.Jobs[i].Cell);
            Assert.That(Corpus.Jobs.Count, Is.EqualTo(1056), "the duel and reference jobs at 32 seeds: matrix 768, pairs 224, staff 64");
            Assert.That(cells.Count, Is.EqualTo(all.Count), "every cell has a job in the sample");
            Assert.That(sample.Count, Is.EqualTo(24 * 2 + 7 * 2 + 4 + 1), "and the helmet job");
            Assert.That(Measure.Count, Is.EqualTo(Corpus.Jobs.Count), "the measure holds every job");
        }

        [TestCaseSource(nameof(SampleIds))]
        public void TheSampleJobIsTheJsFight(string id)
        {
            OracleJob job = Corpus.Jobs.Find(candidate => candidate.Id == id);
            OracleResult result = OracleRunner.Run(T, Ai, Corpus, job);
            string line = OracleRunner.JsonLine(result);
            Assert.That(Measure.ContainsKey(id), Is.True, id + ": not in the measure (" + MeasurePath + ")");
            string known = Measure[id];
            if (line != known)
                Assert.Fail(id + ": not what the measure holds for it. Now: " + OracleRunner.Line(result) + ". Line " + line + "; the measure's " + known
                    + " (when the core is mended, write the measure again: dotnet run -c Release --project unity/dotnet-sim/oracle -- --json unity/oracle/csharp-515af919-s32.json)");
            if (result.Outcome != OracleOutcome.Exact) Assert.Ignore("known, not exact (CORE-FIX's list): " + OracleRunner.Line(result));
        }

        [Test, Explicit("the whole 1,056 on four threads: minutes")]
        public void EveryJobIsWhatTheMeasureHolds()
        {
            var clock = Stopwatch.StartNew();
            OracleResult[] results = OracleRunner.RunAll(T, Ai, Corpus, Corpus.Jobs, 4);
            var moved = new List<string>();
            for (int i = 0; i < results.Length; i++)
            {
                string id = results[i].Job.Id;
                if (!Measure.ContainsKey(id) || OracleRunner.JsonLine(results[i]) != Measure[id]) moved.Add(OracleRunner.Line(results[i]));
            }
            TestContext.Progress.WriteLine(OracleRunner.Summary(Corpus, results) + "; " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
            Assert.That(moved, Is.Empty, moved.Count + " job(s) are not what the measure holds: " + string.Join(" | ", moved.GetRange(0, System.Math.Min(10, moved.Count))));
        }
    }
}
