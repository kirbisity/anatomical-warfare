using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C8c, the mind (src/ai.js 2321-2364, 3191-3483, 3718-4065: fear, rout, nerve and quarter), against the functions' real calls in
    /// real fights (Tools~/golden/ai-mind.mjs -> Tests/Golden/ai-mind.json and the chained probe records Tests/Probes~/c8c-mind/<fight>.chain.gz,
    /// through a hash-checked load hook): each call's state rebuilt from the chain (its sha256 the JS's) and loaded, the call made on it with
    /// the same arguments, and its result (float64 by bits), the generator's state before and after, and the whole probe record after (sha256
    /// of the save: the touched objects, key order and all) the source's. A call whose path reaches another lane's placeholder
    /// (AiFns.MindPending, THINK-COMMON rule 3) is Inconclusive, and only as <see cref="Waits"/> lists it: an unlisted one fails, and so does a
    /// listed count that is not met.
    /// </summary>
    public class AiMindGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-mind");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>
        /// The rows that stop at another lane's placeholder (THINK-COMMON rule 4): function, fight, the placeholder's message (the first on
        /// the row's path; the join, C8j, swaps it and the row runs on), and the rows' n (the function's calls in the fight, from 0).
        /// </summary>
        private static readonly string[][] Waits =
        {
            // (C8j, the join: C8b6's standingOf, generalFear, shockFear and knowsNoFear, C8e's foeOf and C8d's crawlOnBrokenLimb are the ports
            // now, and finalChargeNerve reads world.finalCharge as absent: the 590 rows listed at them run exact.)
            // (feelFear sarhu60 #10825, the man who breaks and throws down what he holds, ai.js:4009 dropWeapon, stopped at releaseWeapon's
            // placeholder until A8b-1b's merge. It runs now and its record after is not the source's: not listed, a red row until the
            // mechanism is found in the drop and the rearm, Arms.DropWeapon, Hands.ReleaseWeapon; findings/c8j.md.)
        };

        /// <summary>Waits by row: "function fight #n" -> the placeholder it stops at.</summary>
        private static OrderedMap<string, string> WaitsByRow()
        {
            var byRow = new OrderedMap<string, string>();
            foreach (string[] wait in Waits)   // js-for-of
                foreach (string n in wait[3].Split(' '))   // js-for-of
                {
                    string row = wait[0] + " " + wait[1] + " #" + n;
                    if (byRow.ContainsKey(row)) throw new InvalidOperationException("Waits lists " + row + " twice");
                    byRow[row] = wait[2];
                }
            return byRow;
        }

        /// <summary>The golden's rows by function, in its order (so a golden that loses rows fails here).</summary>
        private static readonly string[] RowsPerFunction =
        {
            "pastFighting 4", "confidence 14", "numbersNerve 7", "feelFear 541", "fearTarget 6", "fieldFelt 4", "routFear 3", "companyFear 3",
            "standingFear 7", "standingFearNear 6", "knotEnemy 2", "exchangeFear 4", "sideBeaten 1", "crawlShare 1", "rout 6", "givesUp 5",
            "trappedShare 3", "standingFearMapped 1", "yieldTo 3", "rallyChanceNow 1",
        };

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        // ---- the chain of records ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// One fight's records, rebuilt in turn (ai-mind.mjs chainLine): a line is a header (sha, root, n, runs), a tab, and the snapshot rows
        /// it does not take from the record before. [i, n]: n rows from row i before, their references renumbered; [-1, n]: n rows of the
        /// document's; [-2 - i, 1]: one row of the document's, which is row i's object before.
        /// </summary>
        private sealed class Chain : IDisposable
        {
            private readonly FileStream _file;
            private readonly GZipStream _gzip;
            private readonly StreamReader _reader;
            private SnapshotDoc _was;

            public Chain(string fight)
            {
                _file = File.OpenRead(Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8c-mind", fight + ".chain.gz"));
                _gzip = new GZipStream(_file, CompressionMode.Decompress);
                _reader = new StreamReader(_gzip, Encoding.UTF8);
            }

            public void Dispose()
            {
                _reader.Dispose();
                _gzip.Dispose();
                _file.Dispose();
            }

            /// <summary>The next record's text, checked against the sha256 the JS wrote for it.</summary>
            public string Next()
            {
                string line = _reader.ReadLine() ?? throw new InvalidOperationException("the chain ended before the golden's calls");
                int tab = line.IndexOf('\t');
                // (Data.Parse reads a data file, {version: 1, ...}: the header is put in one.)
                DataNode header = Data.Parse("{\"version\":1,\"header\":" + line.Substring(0, tab) + "}", "chain")["header"];
                string rest = line.Substring(tab + 1);
                List<SnapshotRow> fresh = rest.Length == 0 ? new List<SnapshotRow>() : SnapshotDoc.Parse(rest).Rows;
                IReadOnlyList<DataNode> runs = header["runs"].Items;
                int n = header["n"].Int();
                var toNow = new Dictionary<int, int>();
                int k = 0;
                for (int r = 0; r < runs.Count; r++)
                {
                    int from = runs[r][0].Int();
                    int count = runs[r][1].Int();
                    if (from >= 0) for (int j = 0; j < count; j++) toNow[from + j] = k + j;
                    else if (from <= -2) toNow[-2 - from] = k;
                    k += count;
                }
                if (k != n) throw new InvalidOperationException("the chain's runs make " + k + " rows, not " + n);
                var rows = new List<SnapshotRow>(n);
                int next = 0;
                for (int r = 0; r < runs.Count; r++)
                {
                    int from = runs[r][0].Int();
                    int count = runs[r][1].Int();
                    for (int j = 0; j < count; j++) rows.Add(from >= 0 ? Renumbered(_was.Rows[from + j], toNow) : fresh[next++]);
                }
                if (next != fresh.Count) throw new InvalidOperationException("the chain's line holds " + fresh.Count + " rows, its runs take " + next);
                var doc = new SnapshotDoc { Root = header["root"].Int(), Rows = rows };
                string text = doc.ToJson();
                if (Sha256(text) != header["sha"].Text()) throw new InvalidOperationException("the chain's record is not the one the JS took (sha256)");
                _was = doc;
                return text;
            }

            private static SnapshotRow Renumbered(SnapshotRow row, Dictionary<int, int> toNow)
            {
                var copy = new SnapshotRow { Kind = row.Kind, TypedName = row.TypedName, Keys = row.Keys, Values = new List<SnapshotValue>(row.Values.Count) };
                foreach (SnapshotValue value in row.Values)   // js-for-of
                {
                    if (value.Kind != SnapshotValueKind.Ref) copy.Values.Add(value);
                    else if (toNow.TryGetValue(value.Row, out int now)) copy.Values.Add(SnapshotValue.Ref(now));
                    else throw new InvalidOperationException("a row taken from the record before refers to a row that is not in this one");
                }
                return copy;
            }
        }

        // ---- the calls --------------------------------------------------------------------------------------------------------------------

        private static readonly object Undefined = new object();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");

        private static Fighter Man(World world, IReadOnlyList<DataNode> a, int at) =>
            a.Count <= at || a[at].IsNull || IsUndefined(a[at]) ? null : world.Fighters[a[at]["f"].Int()];

        private static double Number(IReadOnlyList<DataNode> a, int at) => SimFiles.Double(a[at]);

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "confidence": return AiFns.Confidence(D, Man(world, a, 0), Man(world, a, 1), a.Count > 2 && a[2].Has("w") ? world : null);
                case "numbersNerve": return AiFns.NumbersNerve(D, world, a[1].Text(), a[2].Text());
                case "routFear": return AiFns.RoutFear(D, world, Man(world, a, 1));
                case "sideBeaten": return AiFns.SideBeaten(D, world, a[1].Text());
                case "pastFighting": return AiFns.PastFighting(Man(world, a, 0));
                case "companyFear": return AiFns.CompanyFear(D, world, Man(world, a, 1));
                case "exchangeFear": return AiFns.ExchangeFear(D, world, Man(world, a, 1));
                case "standingFear": return AiFns.StandingFear(D, world, Man(world, a, 1));
                case "standingFearNear": return AiFns.StandingFearNear(D, world, Man(world, a, 1));
                case "standingFearMapped":
                    Assert.That(a[2].Has("fieldMap"), Is.True, "standingFearMapped's map is ai.js's fieldMap");
                    return AiFns.StandingFearMapped(D, world, Man(world, a, 1), world.Engine.Ai.FieldMap);
                case "knotEnemy": return AiFns.KnotEnemy(Man(world, a, 0), Man(world, a, 1));
                case "nearestFoeAt": return AiFns.NearestFoeAt(D, world, Man(world, a, 1));
                case "rallyChanceNow": return AiFns.RallyChanceNow(D, world, Man(world, a, 1));
                case "crawlShare": return AiFns.CrawlShare(D, world, Man(world, a, 0), a.Count > 1 && !IsUndefined(a[1]) ? Number(a, 1) : (double?)null);
                case "rout": return AiFns.Rout(D, world, Man(world, a, 1), Man(world, a, 2), Number(a, 3));
                case "trappedShare": return AiFns.TrappedShare(D, world, Man(world, a, 1));
                case "givesUp": return AiFns.GivesUp(D, world, Man(world, a, 1), Number(a, 2));
                case "yieldTo":
                    AiFns.YieldTo(D, world, Man(world, a, 1), Man(world, a, 2));
                    return Undefined;
                case "fearTarget": return AiFns.FearTarget(D, world, Man(world, a, 1), Number(a, 2), Man(world, a, 3));
                case "fieldFelt": return AiFns.FieldFelt(D, world, Man(world, a, 1));
                case "feelFear":
                    AiFns.FeelFear(D, world, Man(world, a, 1), Number(a, 2), Number(a, 3), Man(world, a, 4));
                    return Undefined;
                default: throw new InvalidOperationException("ai-mind: no call " + fn);
            }
        }

        private int _doubles;
        private int _bitEqual;

        /// <summary>A result against the golden's encoding (ai-mind.mjs tag: f64 numbers, {f: id}, {o: [[key, value]...]}, {u: 0}).</summary>
        private void Same(object have, DataNode want, string where, List<string> differences)
        {
            if (IsUndefined(want))
            {
                if (have != Undefined) differences.Add(where + ": undefined, not " + have);
                return;
            }
            if (want.IsNull)
            {
                if (have != null) differences.Add(where + ": null, not " + have);
                return;
            }
            if (want.IsBool)
            {
                if (!(have is bool flag) || flag != want.Bool()) differences.Add(where + ": " + want.Bool() + ", not " + have);
                return;
            }
            if (want.IsString && F64.IsMatch(want.Text()))
            {
                _doubles++;
                if (have is double number && SimFiles.Canonical(number) == SimFiles.Bits(want)) _bitEqual++;
                else differences.Add(where + ": " + want.Text() + ", not " + (have is double d ? Js.ToFixed(d, 17) + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16") : have));
                return;
            }
            if (want.IsArray)
            {
                if (!(have is double[] list) || list.Length != want.Count)
                {
                    differences.Add(where + ": an array of " + want.Count + ", not " + have);
                    return;
                }
                for (int i = 0; i < list.Length; i++) Same(list[i], want[i], where + "[" + i + "]", differences);
                return;
            }
            if (want.IsObject && want.Has("f"))
            {
                if (!(have is Fighter man) || man.Id != want["f"].Number()) differences.Add(where + ": the man " + want["f"].Number() + ", not " + have);
                return;
            }
            if (want.IsObject && want.Has("o") && have is Trapped trapped)
            {
                DataNode o = want["o"];
                if (o.Count != 2 || o[0][0].Text() != "share" || o[1][0].Text() != "captor")
                {
                    differences.Add(where + ": trappedShare's keys are share, captor");
                    return;
                }
                Same(trapped.Share, o[0][1], where + ".share", differences);
                Same(trapped.Captor, o[1][1], where + ".captor", differences);
                return;
            }
            differences.Add(where + ": " + want + ", not " + have);
        }

        [Test]
        public void EveryCallOnItsRecordIsTheSourcesOrWaitsOnAListedPlaceholder()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            var failures = new List<string>();
            var waited = new OrderedMap<string, int>();
            var exact = new OrderedMap<string, int>();
            var rows = new OrderedMap<string, int>();
            var waitedRows = new List<string>();
            OrderedMap<string, string> listed = WaitsByRow();
            var met = new OrderedSet<string>();
            int at = 0;
            foreach (DataNode fightNode in Golden["fights"].Items)   // js-for-of
            {
                string fight = fightNode["fight"].Text();
                using (var chain = new Chain(fight))
                {
                    for (int record = 0; at < calls.Count && calls[at]["fight"].Text() == fight; at++, record++)
                    {
                        DataNode call = calls[at];
                        string fn = call["fn"].Text();
                        string row = fn + " " + fight + " #" + call["n"].Int();
                        string where = fight + " " + fn + " #" + call["n"].Int() + " (step " + call["step"].Int() + ")";
                        rows[fn] = (rows.TryGetValue(fn, out int had) ? had : 0) + 1;
                        Assert.That(call["rec"].Int(), Is.EqualTo(record), where + ": a call per record, in order");
                        string text = chain.Next();
                        var codec = new SnapshotCodec(T);
                        World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                        if (world.Rng.State != (uint)call["rng"][0].Number())
                        {
                            failures.Add(where + ": the generator as the call was entered");
                            continue;
                        }
                        object result;
                        try
                        {
                            result = Invoke(world, fn, call["args"].Items);
                        }
                        catch (NotPortedException e)
                        {
                            string key = fn + " | " + e.Message;
                            waited[key] = (waited.TryGetValue(key, out int w) ? w : 0) + 1;
                            waitedRows.Add(where + ": " + e.Message);
                            if (!listed.TryGetValue(row, out string stops)) failures.Add(where + ": Inconclusive and not on the list: " + e.Message);
                            else if (stops != e.Message) failures.Add(where + ": listed as stopping at " + stops + ", stops at " + e.Message);
                            else met.Add(row);
                            continue;
                        }
                        if (listed.TryGetValue(row, out string listedAt)) failures.Add(where + ": listed as Inconclusive (" + listedAt + "), and runs: take it off the list");
                        var differences = new List<string>();
                        Same(result, call["result"], "result", differences);
                        if (world.Rng.State != (uint)call["rng"][1].Number()) differences.Add("the generator after the call");
                        string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
                        string after = call["after"].Text();
                        if (Sha256(saved) != (after == "same" ? Sha256(text) : after))
                        {
                            // (HACS_AI_AFTER=DIR, where ai-mind.mjs wrote the record after under the same variable: the save against that record.)
                            string dir = Environment.GetEnvironmentVariable("HACS_AI_AFTER");
                            string afterFile = dir == null ? null : Path.Combine(dir, fn + "-" + fight + "-" + call["n"].Int() + ".json");
                            if (afterFile != null && File.Exists(afterFile))
                            {
                                List<SnapshotDifference> against = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(File.ReadAllText(afterFile)), SnapshotDoc.Parse(saved), 4000);
                                differences.Add("against the source's record after: " + (against.Count == 0 ? "no difference by value" : string.Join("; ", against.GetRange(0, Math.Min(40, against.Count)))));
                            }
                            List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(text), SnapshotDoc.Parse(saved));
                            differences.Add("the save is not the source's record after the call; against the record before: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved.GetRange(0, Math.Min(12, moved.Count)))));
                        }
                        if (differences.Count > 0) failures.Add(where + ": " + string.Join("; ", differences));
                        else exact[fn] = (exact.TryGetValue(fn, out int e2) ? e2 : 0) + 1;
                    }
                }
            }
            Assert.That(at, Is.EqualTo(calls.Count), "every call is a fight's, in the fights' order");
            var lines = new List<string>();
            foreach (var pair in rows) lines.Add(pair.Key + " " + pair.Value + ": exact " + (exact.TryGetValue(pair.Key, out int x) ? x : 0));   // js-for-of
            TestContext.WriteLine("ai-mind: " + calls.Count + " calls; " + string.Join(", ", lines) + "; " + _bitEqual + " of " + _doubles + " doubles bit-equal");
            foreach (var pair in waited) TestContext.WriteLine("  Inconclusive: " + pair.Key + ": " + pair.Value);   // js-for-of
            foreach (string row in waitedRows) TestContext.WriteLine("    " + row);   // js-for-of
            Assert.That(failures, Is.Empty, failures.Count + " calls are not the source's: " + string.Join("\n", failures.GetRange(0, Math.Min(20, failures.Count))));
            var counts = new List<string>();
            foreach (var pair in rows) counts.Add(pair.Key + " " + pair.Value);   // js-for-of
            Assert.That(counts, Is.EqualTo(RowsPerFunction), "rows per function, in the golden's order");
            var unmet = new List<string>();
            foreach (var pair in listed) if (!met.Contains(pair.Key)) unmet.Add(pair.Key);   // js-for-of
            Assert.That(unmet, Is.Empty, "listed Inconclusive rows the golden does not have");
            Assert.That(_bitEqual, Is.EqualTo(_doubles), "doubles bit-equal");
        }

        // ---- the stand-ins ---------------------------------------------------------------------------------------------------------------

        private static HashSet<string> KeysOf(Type type)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++)
            {
                if (fields[f].IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)fields[f].GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1));
            }
            return keys;
        }

        /// <summary>
        /// D19's tripwire for the mind: sideBeaten reads world.verdict and world.verdictPending (the battle's call, verdict.js), keys the field
        /// census never saw, as absent (AiFns.VerdictOf, VerdictPendingOf; needs/c8c.md). When the census gains one, a generated field binds it
        /// and this fails, naming the stand-in to swap for it.
        /// </summary>
        [Test]
        public void TheCensusHasNoneOfTheKeysTheMindStandsInFor()
        {
            HashSet<string> world = KeysOf(typeof(World));
            Assert.That(world, Does.Contain("sides"), "World no longer binds world.sides: point this test at the type that does");
            Assert.That(world, Does.Not.Contain("verdict"), "world.verdict is now World's: read it in AiFns.VerdictOf (ai.js:3226 sideBeaten) and drop the stand-in");
            Assert.That(world, Does.Not.Contain("verdictPending"), "world.verdictPending is now World's: read it in AiFns.VerdictPendingOf (ai.js:3226 sideBeaten) and drop the stand-in");
            var none = new World();
            Assert.That(AiFns.SideBeaten(D, none, "red"), Is.False, "no call made: no side beaten");
        }
    }
}
