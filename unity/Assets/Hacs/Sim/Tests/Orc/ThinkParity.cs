// C8b's think parity on ORC's records (slice C8b part 3, A10): per recorded step k, the C# think (Hacs.Sim.AI.Think.ThinkAll) run on the
// JS's world before the think (ORC's step<k>/think.json, the Carried state between steps) and compared with the JS's world after it
// (step<k>/000-before-begin.json). Both sides go through the codec at Carried, the lifetime think.json holds: the after-think record is
// loaded and saved again at Carried (its Step-lifetime state, left from the step before and not the think's, is not in think.json, so the
// C# world loaded from it cannot hold it). Relative 0: every number by its bits, rng.state exact. Until the think runs whole, a step reports
// where it stopped (the NotPortedException's message and its Core frame, OrcRunner.SiteOf), as ORC's table does for the step.
//
// The records: unity/Tools~/golden/ai-thinkparity.mjs chooses the steps (scratchpad c8b2/HARNESS.md) and has ORC's recorder write them.
// The men played (THINK-R): the source's thinkAll(world, dt, playerIds) thinks for every man but those (ai.js:896; the fight's driver hands
// them: replay.mjs's staff the monk), and a record holds the world only, so the tool writes the ids each step's think was handed to
// <fight>/played.json; the C# think is handed the same (Think.ThinkAll's playerIds, in the set's order). A corpus recorded before it has no
// played.json: its steps are handed none (thinkAll's default), and the table says so.
// The CLI: `dotnet run -c Release --project unity/dotnet-sim/orc -- --think --corpus <dir> [--table <md>] [--json <file>] [--limit N]
// [--fight <name>]` (--limit: the differences kept per step, 16 by default).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests.Orc
{
    /// <summary>One recorded step's think: its records (directory-relative), dt, and the men its think was handed as played.</summary>
    public sealed class ThinkPair
    {
        public string Fight;
        public string Dir;
        public int Step;
        public double Dt;
        public string Before;
        public string After;
        /// <summary>The ids the source's thinkAll was handed at this step (played.json), in the set's order; null where the corpus has none.</summary>
        public List<double> Played;

        /// <summary>The steps of one fight's ORC index (index.json) that have a think record, each with its played ids (played.json).</summary>
        public static List<ThinkPair> Index(string fightDir)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            Dictionary<int, List<double>> played = PlayedOf(fightDir);
            var pairs = new List<ThinkPair>();
            IReadOnlyList<DataNode> list = index["steps"].Items;
            for (int i = 0; i < list.Count; i++)
            {
                DataNode s = list[i];
                if (!s.Has("think") || s["think"].IsNull) continue;
                int step = s["step"].Int();
                List<double> ids = null;
                if (played != null && !played.TryGetValue(step, out ids))
                    throw new InvalidDataException(Path.Combine(fightDir, "played.json") + " has no step " + step.ToString(CultureInfo.InvariantCulture) + " of index.json");
                pairs.Add(new ThinkPair { Fight = index["fight"].Text(), Dir = fightDir, Step = step, Dt = s["dt"].Number(), Before = s["think"].Text(), After = s["before"].Text(), Played = ids });
            }
            return pairs;
        }

        /// <summary>A fight's played.json (ai-thinkparity.mjs: { steps: [{ step, played: [id ...] }] }) by step, or null if it has none.</summary>
        private static Dictionary<int, List<double>> PlayedOf(string fightDir)
        {
            string file = Path.Combine(fightDir, "played.json");
            if (!File.Exists(file)) return null;
            var byStep = new Dictionary<int, List<double>>();
            IReadOnlyList<DataNode> steps = Data.Parse(File.ReadAllText(file), "played.json")["steps"].Items;
            for (int i = 0; i < steps.Count; i++)
            {
                var ids = new List<double>();
                IReadOnlyList<DataNode> list = steps[i]["played"].Items;
                for (int j = 0; j < list.Count; j++) ids.Add(list[j].Number());
                byStep[steps[i]["step"].Int()] = ids;
            }
            return byStep;
        }

        /// <summary>Every fight's think pairs under an ORC corpus directory, fights in name order.</summary>
        public static List<ThinkPair> Corpus(string corpusDir)
        {
            var fights = new List<string>(Directory.GetDirectories(corpusDir));
            fights.Sort(StringComparer.Ordinal);
            var pairs = new List<ThinkPair>();
            for (int i = 0; i < fights.Count; i++) if (File.Exists(Path.Combine(fights[i], "index.json"))) pairs.AddRange(Index(fights[i]));
            return pairs;
        }
    }

    public sealed class ThinkResult
    {
        public string Fight;
        public int Step;
        /// <summary>The played ids handed to the think (the pair's), null where the corpus has none.</summary>
        public List<double> Played;
        public OrcOutcome Outcome;
        public string Reason;
        public string Site;
        public readonly List<SnapshotDifference> Differences = new List<SnapshotDifference>();
        /// <summary>Differences between think.json and the C# world loaded from it and saved again (none: the codec reads it whole).</summary>
        public int RoundTrip;
        public double Ms;
    }

    public sealed class ThinkParityRunner
    {
        private readonly Tables _tables;
        private readonly AiData _ai;
        private readonly int _limit;

        public ThinkParityRunner(Tables tables, AiData ai, int limit = 16)
        {
            _tables = tables;
            _ai = ai;
            _limit = limit;
        }

        private static SnapshotDoc Read(ThinkPair pair, string file) => SnapshotDoc.Parse(File.ReadAllText(Path.Combine(pair.Dir, file)));

        public ThinkResult Run(ThinkPair pair)
        {
            var clock = Stopwatch.StartNew();
            var result = new ThinkResult { Fight = pair.Fight, Step = pair.Step, Played = pair.Played };
            var codec = new SnapshotCodec(_tables);
            World world;
            try
            {
                SnapshotDoc before = Read(pair, pair.Before);
                world = codec.LoadProbe(before);
                result.RoundTrip = new SnapshotDiff { Relative = 0 }.Compare(before, codec.SaveProbe(world, Lifetime.Carried), _limit).Count;
            }
            catch (Exception e)
            {
                return Done(result, OrcOutcome.Unloadable, "load: " + e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e), clock);
            }
            // (the men the source's think was handed as played, as it was handed them: none where the corpus has no played.json)
            OrderedSet<double> played = null;
            if (pair.Played != null)
            {
                played = new OrderedSet<double>();
                for (int i = 0; i < pair.Played.Count; i++) played.Add(pair.Played[i]);
            }
            try
            {
                Hacs.Sim.AI.Think.ThinkAll(_ai, world, pair.Dt, played);
            }
            catch (NotPortedException e)
            {
                return Done(result, OrcOutcome.Stopped, e.Message, OrcRunner.SiteOf(e), clock);
            }
            catch (Exception e)
            {
                return Done(result, OrcOutcome.Threw, e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e), clock);
            }
            var expectedCodec = new SnapshotCodec(_tables);
            SnapshotDoc expected = expectedCodec.SaveProbe(expectedCodec.LoadProbe(Read(pair, pair.After)), Lifetime.Carried);
            result.Differences.AddRange(new SnapshotDiff { Relative = 0 }.Compare(expected, codec.SaveProbe(world, Lifetime.Carried), _limit));
            return Done(result, OrcClass.Of(result.Differences), null, null, clock);
        }

        private static ThinkResult Done(ThinkResult result, OrcOutcome outcome, string reason, string site, Stopwatch clock)
        {
            result.Outcome = outcome;
            result.Reason = reason;
            result.Site = site;
            result.Ms = clock.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>The table: per fight the steps run; then each place the C# think stopped (or differed), with its count and steps.</summary>
        public static string Table(string corpusDir, List<ThinkResult> results)
        {
            var md = new StringBuilder();
            md.Append("# Think parity (C8b part 3): the C# think between ORC's records\n\n");
            md.Append("Corpus: `").Append(corpusDir.Replace('\\', '/')).Append("`. Per step: think.json (before the think) -> Think.ThinkAll -> compared at Carried with ")
                .Append("000-before-begin.json (after it), Relative 0. Made by `dotnet run -c Release --project unity/dotnet-sim/orc -- --think --corpus <dir> --table <md>`.\n\n");
            var counts = new int[OrcClass.Count];
            var byFight = new OrderedMap<string, List<int>>();
            var playedOf = new OrderedMap<string, List<string>>();
            int roundTripBad = 0, unplayed = 0;
            for (int i = 0; i < results.Count; i++)
            {
                counts[(int)results[i].Outcome] += 1;
                if (!byFight.TryGetValue(results[i].Fight, out List<int> steps)) byFight[results[i].Fight] = steps = new List<int>();
                steps.Add(results[i].Step);
                if (results[i].RoundTrip > 0) roundTripBad += 1;
                if (results[i].Played == null) unplayed += 1;
                if (!playedOf.TryGetValue(results[i].Fight, out List<string> kinds)) playedOf[results[i].Fight] = kinds = new List<string>();
                string ids = Ids(results[i].Played);
                if (!kinds.Contains(ids)) kinds.Add(ids);
            }
            md.Append("**").Append(results.Count).Append(" steps:");
            for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(counts[c]).Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(c + 1 < OrcClass.Count ? "," : "");
            md.Append(".** think.json not read back whole by the codec: ").Append(roundTripBad).Append(" steps. Steps with no played ids recorded (no played.json, ")
                .Append("so handed none): ").Append(unplayed).Append(".\n\n");
            md.Append("| Fight | Played (thinkAll's playerIds) | Steps |\n|---|---|---|\n");
            foreach (var pair in byFight) md.Append("| ").Append(pair.Key).Append(" | ").Append(string.Join(" ", playedOf[pair.Key])).Append(" | ").Append(pair.Value.Count).Append(": ").Append(string.Join(",", pair.Value)).Append(" |\n");   // js-for-of
            md.Append("\n## Where the C# think stops or differs\n\n| Outcome | Reason | Core site | Steps | Which |\n|---|---|---|---:|---|\n");
            var places = new OrderedMap<string, List<string>>();
            var thinkers = new StringBuilder();
            for (int i = 0; i < results.Count; i++)
            {
                ThinkResult r = results[i];
                // (A stop in a man's think names him: grouped by the place, the man in the table below.)
                string reason = r.Reason;
                int man = reason == null ? -1 : reason.IndexOf(ThinkerMark, StringComparison.Ordinal);
                if (man >= 0)
                {
                    thinkers.Append("| ").Append(r.Fight).Append(" | ").Append(r.Step.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                        .Append(Cell(reason.Substring(man + ThinkerMark.Length))).Append(" |\n");
                    reason = reason.Substring(0, man);
                }
                string key = r.Outcome.ToString().ToLowerInvariant() + " | " + Cell(reason ?? (r.Differences.Count > 0 ? r.Differences[0].Path : "")) + " | " + Cell(r.Site ?? "");
                if (!places.TryGetValue(key, out List<string> which)) places[key] = which = new List<string>();
                which.Add(r.Fight + "@" + r.Step.ToString(CultureInfo.InvariantCulture));
            }
            foreach (var place in places)   // js-for-of
            {
                string shown = place.Value.Count <= 8 ? string.Join(" ", place.Value) : string.Join(" ", place.Value.GetRange(0, 8)) + " ...";
                md.Append("| ").Append(place.Key).Append(" | ").Append(place.Value.Count).Append(" | ").Append(shown).Append(" |\n");
            }
            if (thinkers.Length > 0)
                md.Append("\n## The first man whose think stopped, step by step (the join's starting table)\n\n| Fight | Step | The man, the world's step, his dt |\n|---|---:|---|\n")
                    .Append(thinkers);
            return md.ToString();
        }

        /// <summary>Where a stop's message names the man thinking (AiFns.PreamblePending.cs Decide: ": fighter &lt;id&gt; at world.steps ...").</summary>
        private const string ThinkerMark = ": fighter ";

        private static string Cell(string text)
        {
            string one = text.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
            return one.Length > 220 ? one.Substring(0, 220) + "..." : one;
        }

        /// <summary>Played ids as the table shows them: "[0]", "[]", or "not recorded".</summary>
        private static string Ids(List<double> played)
        {
            if (played == null) return "not recorded";
            var text = new StringBuilder("[");
            for (int i = 0; i < played.Count; i++) text.Append(i == 0 ? "" : ",").Append(played[i].ToString("R", CultureInfo.InvariantCulture));
            return text.Append(']').ToString();
        }

        /// <summary>
        /// The results as JSON (--json): per step its fight, step, played ids (null: not recorded), outcome, reason, Core site, think.json's
        /// round-trip difference count, every difference found (up to the runner's limit) and ms.
        /// </summary>
        public static string Json(List<ThinkResult> results)
        {
            var json = new StringBuilder("{\"steps\":[\n");
            for (int i = 0; i < results.Count; i++)
            {
                ThinkResult r = results[i];
                json.Append(i == 0 ? "" : ",\n").Append("{\"fight\":").Append(Q(r.Fight)).Append(",\"step\":").Append(r.Step.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"played\":").Append(r.Played == null ? "null" : Ids(r.Played)).Append(",\"outcome\":").Append(Q(r.Outcome.ToString().ToLowerInvariant()))
                    .Append(",\"reason\":").Append(Q(r.Reason)).Append(",\"site\":").Append(Q(r.Site)).Append(",\"roundTrip\":").Append(r.RoundTrip.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"differences\":[");
                for (int d = 0; d < r.Differences.Count; d++) json.Append(d == 0 ? "" : ",").Append(Q(r.Differences[d].ToString()));
                json.Append("],\"ms\":").Append(r.Ms.ToString("0", CultureInfo.InvariantCulture)).Append('}');
            }
            return json.Append("\n]}\n").ToString();
        }

        private static string Q(string text)
        {
            if (text == null) return "null";
            var q = new StringBuilder("\"");
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\') q.Append('\\').Append(c);
                else if (c < ' ') q.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else q.Append(c);
            }
            return q.Append('"').ToString();
        }

        /// <summary>The CLI's --think mode (Program.cs hands it the arguments; --json &lt;file&gt; read here).</summary>
        public static int Main(string[] args, Tables tables, string corpus, string only, string table)
        {
            // (--limit N: the differences kept per step, 16 by default; the table shows the first, --json every one kept)
            int limitAt = Array.IndexOf(args, "--limit");
            int limit = limitAt >= 0 && limitAt + 1 < args.Length ? int.Parse(args[limitAt + 1], CultureInfo.InvariantCulture) : 16;
            var runner = new ThinkParityRunner(tables, AiData.Load(name => SimFiles.Read("Data", name)), limit);
            List<ThinkPair> pairs = ThinkPair.Corpus(corpus);
            var results = new List<ThinkResult>();
            for (int i = 0; i < pairs.Count; i++)
            {
                if (only != null && pairs[i].Fight != only) continue;
                ThinkResult r = runner.Run(pairs[i]);
                results.Add(r);
                string what = r.Outcome == OrcOutcome.Equal ? "" : OrcClass.Ran(r.Outcome) ? r.Differences[0].ToString() : r.Reason + " @ " + r.Site;
                Console.WriteLine("think " + r.Fight + "@" + r.Step.ToString(CultureInfo.InvariantCulture) + " " + r.Outcome.ToString().ToLowerInvariant() + " " + Cell(what)
                    + (r.RoundTrip > 0 ? " | think.json round trip: " + r.RoundTrip + " differences" : "") + " (" + r.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms)");
            }
            if (table != null) File.WriteAllText(table, Table(corpus, results));
            int at = Array.IndexOf(args, "--json");
            if (at >= 0 && at + 1 < args.Length) File.WriteAllText(args[at + 1], Json(results));
            var counts = new int[OrcClass.Count];
            for (int i = 0; i < results.Count; i++) counts[(int)results[i].Outcome] += 1;
            var line = new StringBuilder("think: " + results.Count + " steps:");
            for (int c = 0; c < OrcClass.Count; c++) line.Append(' ').Append(counts[c]).Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(c + 1 < OrcClass.Count ? "," : "");
            Console.WriteLine(line.ToString());
            return 0;
        }
    }
}
