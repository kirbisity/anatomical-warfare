using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice A11a: sim.js:347 worldHash (Game/WorldHash.cs) and battleend.js (Game/BattleEnd.cs) against the JS (Tools~/golden/verdict.mjs ->
    /// Tests/Golden/verdict.json), on committed records the golden's fights reach (sha256 of the same text). `hashes`: the JS's worldHash on the
    /// live world at B2's frames, the world.json records and ai-think's sites, the C#'s on the loaded record. `verdicts`: battleend.js's fixed
    /// sequences on B2's middle and last frames, every call's result EXACT (f64 by bits) and the record after it by sha256; a call that throws
    /// a placeholder's or a census stand-in's NotPortedException is Inconclusive by the owner listed here (an unlisted one fails), and so is
    /// every later step of its sequence unless the C#'s record after it is still the JS's (a read that throws writes nothing). With
    /// HACS_ORC_DIR, ORC's corpus too (the JS hashes in its index).
    /// </summary>
    public class VerdictGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("verdict");
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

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

        private static string Text(string path)
        {
            if (!path.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllText(path);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>A golden row's record, loaded as its kind is written: a world.json by Load (the source's format), a probe record by LoadProbe.</summary>
        private static World LoadRecord(SnapshotCodec codec, string kind, string text) =>
            kind == "world" ? codec.Load(SnapshotDoc.Parse(text)) : codec.LoadProbe(SnapshotDoc.Parse(text));

        // ---- BATTLE_END ---------------------------------------------------------------------------------------------------------------------

        private static double SpecValue(string key)
        {
            switch (key)
            {
                case "minSide": return BattleEndSpec.MinSide;
                case "remnant": return BattleEndSpec.Remnant;
                case "outnumbered": return BattleEndSpec.Outnumbered;
                case "spent": return BattleEndSpec.Spent;
                case "spentOutnumbered": return BattleEndSpec.SpentOutnumbered;
                case "holdFor": return BattleEndSpec.HoldFor;
                case "confirmFor": return BattleEndSpec.ConfirmFor;
                case "rally": return BattleEndSpec.Rally;
                case "against": return BattleEndSpec.Against;
                case "exchangeWeight": return BattleEndSpec.ExchangeWeight;
                case "prior": return BattleEndSpec.Prior;
                case "timeLimit": return BattleEndSpec.TimeLimit;
                case "contactRange": return BattleEndSpec.ContactRange;
                case "contactEvery": return BattleEndSpec.ContactEvery;
                case "approachMost": return BattleEndSpec.ApproachMost;
                case "drawWithin": return BattleEndSpec.DrawWithin;
                case "quiet": return BattleEndSpec.Quiet;
                case "chaseMost": return BattleEndSpec.ChaseMost;
                default: throw new InvalidOperationException("BATTLE_END has a key the C# does not hand-type: " + key);
            }
        }

        [Test]
        public void BattleEndTableIsTheJsByBits()
        {
            DataNode spec = Golden["battleEnd"];
            Assert.That(spec.Count, Is.EqualTo(18), "BATTLE_END's keys");
            for (int i = 0; i < spec.Count; i++)
            {
                string key = spec[i][0].Text();
                Assert.That(SimFiles.Canonical(SpecValue(key)), Is.EqualTo(SimFiles.Bits(spec[i][1])), "BATTLE_END." + key);
            }
        }

        // ---- worldHash --------------------------------------------------------------------------------------------------------------------

        [Test]
        public void WorldHashIsTheJsOnEveryCommittedRecord()
        {
            DataNode rows = Golden["hashes"];
            var codec = new SnapshotCodec(T);
            var fights = new OrderedSet<string>();
            int equal = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string record = row["record"].Text();
                string text = Text(Path.Combine(ProbeDir, record));
                Assert.That(Sha256(text), Is.EqualTo(row["sha"].Text()), record + ": not the record the golden was made on (rerun verdict.mjs)");
                World world = LoadRecord(codec, row["kind"].Text(), text);
                Assert.That(WorldHash.Of(world), Is.EqualTo(row["hash"].Text()), record + ": worldHash");
                fights.Add(row["fight"].Text());
                equal++;
            }
            TestContext.WriteLine("worldHash: " + equal + " of " + rows.Count + " records equal, " + fights.Count + " fights");
            Assert.That(rows.Count, Is.EqualTo(HashRecordsExpected), "the golden's records");
        }

        private const int HashRecordsExpected = 100;

        /// <summary>The gauge sees a bit: one ulp up on one particle coordinate (then on one last point) changes the hash; put back, it is the JS's.</summary>
        [Test]
        public void WorldHashSeesOneUlp()
        {
            DataNode row = Golden["hashes"][0];
            World world = LoadRecord(new SnapshotCodec(T), row["kind"].Text(), Text(Path.Combine(ProbeDir, row["record"].Text())));
            string want = row["hash"].Text();
            Assert.That(WorldHash.Of(world), Is.EqualTo(want));
            double[][] arrays = { world.Fighters[world.Fighters.Count - 1].X, world.Fighters[0].Prev };
            for (int a = 0; a < arrays.Length; a++)
            {
                double[] points = arrays[a];
                int at = points.Length / 2;
                double before = points[at];
                points[at] = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(before) + 1);
                Assert.That(WorldHash.Of(world), Is.Not.EqualTo(want), "one ulp on a coordinate");
                points[at] = before;
                Assert.That(WorldHash.Of(world), Is.EqualTo(want), "put back");
            }
            world.Rng.State ^= 1u;
            Assert.That(WorldHash.Of(world), Is.Not.EqualTo(want), "one bit of the generator's state");
        }

        [Test]
        public void WorldHashWritesEightLowercaseHexDigits()
        {
            Assert.That(WorldHash.Hex(0u), Is.EqualTo("00000000"));
            Assert.That(WorldHash.Hex(0xABCDEF01u), Is.EqualTo("abcdef01"));
            Assert.That(WorldHash.Hex(uint.MaxValue), Is.EqualTo("ffffffff"));
        }

        /// <summary>
        /// ORC's corpus (orc.mjs --corpus, HACS_ORC_DIR): each recorded step's two ends, the JS's worldHash as orc.mjs took it on the live world
        /// (index.json `hash`), against the C#'s on the record. A record the codec cannot load is counted and named, never a pass.
        /// </summary>
        [Test]
        public void WorldHashIsTheJsOnOrcsCorpus()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_ORC_DIR");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_ORC_DIR not set (node unity/Tools~/live/orc.mjs --corpus --out <dir>)");
            int tried = 0, equal = 0;
            var unloadable = new List<string>();
            var fights = new List<string>();
            string[] folders = Directory.GetDirectories(dir);
            Array.Sort(folders, StringComparer.Ordinal);
            for (int f = 0; f < folders.Length; f++)
            {
                string indexFile = Path.Combine(folders[f], "index.json");
                if (!File.Exists(indexFile)) continue;
                DataNode steps = Data.Parse(File.ReadAllText(indexFile), indexFile)["steps"];
                fights.Add(Path.GetFileName(folders[f]));
                for (int s = 0; s < steps.Count; s++)
                {
                    DataNode step = steps[s];
                    string[] ends = { step.Has("before") ? step["before"].Text() : null, step.Has("after") ? step["after"].Text() : null };
                    for (int e = 0; e < 2; e++)
                    {
                        if (ends[e] == null) continue;
                        tried++;
                        string where = Path.GetFileName(folders[f]) + "/" + ends[e];
                        World world;
                        try
                        {
                            world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(folders[f], ends[e]))));
                        }
                        catch (Exception error) when (error is FormatException || error is InvalidOperationException)
                        {
                            // (the codec's refusals: a key no field binds, a census gap; ORC's findings name them)
                            unloadable.Add(where + ": " + error.Message);
                            continue;
                        }
                        Assert.That(WorldHash.Of(world), Is.EqualTo(step["hash"][e].Text()), where + ": worldHash");
                        equal++;
                    }
                }
            }
            TestContext.WriteLine("ORC corpus: " + equal + " of " + tried + " records equal (" + fights.Count + " fights: " + string.Join(", ", fights) + "); " + unloadable.Count + " unloadable");
            for (int i = 0; i < unloadable.Count && i < 6; i++) TestContext.WriteLine("  unloadable " + unloadable[i]);
            Assert.That(equal + unloadable.Count, Is.EqualTo(tried));
            Assert.That(equal, Is.GreaterThan(0));
        }

        // ---- the verdict --------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The Inconclusive a row may end in: the NotPortedException's message start, and its owner. Each is BattleEnd's own placeholder or census
        /// stand-in, or the ported boutWinner's pending inFight; any other NotPorted, or a C# exception the JS did not throw, fails the row.
        /// </summary>
        private static readonly string[][] InconclusiveOwners =
        {
            new[] { "not ported: " + BattleEnd.StillFightingSite, "C8b part 5 (AiFns.Generals.cs StillFighting): swap when it merges" },
            new[] { "not ported: " + BattleEnd.StrengthOfSite, "C8b part 5 (AiFns.Generals.cs StrengthOf): swap when it merges" },
            new[] { "not ported: " + BattleEnd.PastFightingSite, "A10, the think (ai.js pastFighting)" },
            new[] { "not ported: " + BattleEnd.CanCommandSite, "A10, command.js" },
            new[] { "not ported: " + BattleEnd.GiveFinalChargeSite, "A10, command.js" },
            new[] { "not ported: " + BattleEnd.FinalChargeMadeSite, "finalcharge.js (A10)" },
            new[] { "not ported: " + BattleEnd.FinalChargeTraditionSite, "finalcharge.js (A10)" },
            new[] { "not ported: battleend.js:", "the lead: world keys the census never saw (gen-shape ADDED, engine types)" },
            new[] { "not ported: physics.js:3982 inFight (C7.3b)", "I1: WoundsPending.InFight -> IntentFns.InFight (boutWinner's)" },
        };

        private static string OwnerOf(NotPortedException error)
        {
            for (int i = 0; i < InconclusiveOwners.Length; i++) if (error.Message.StartsWith(InconclusiveOwners[i][0], StringComparison.Ordinal)) return InconclusiveOwners[i][1];
            return null;
        }

        private static object Invoke(World world, string fn, DataNode a)
        {
            switch (fn)
            {
                case "isBattle": return BattleEnd.IsBattle(world);
                case "battleTimeLimit": return BattleEnd.BattleTimeLimit(world);
                case "momentumOf": return BattleEnd.MomentumOf(D, world, a[0].Text());
                case "lastChargeDue": return BattleEnd.LastChargeDue(D, world, a[0].Text());
                case "pursuing": return BattleEnd.Pursuing(world, a[0].Text());
                case "chaseOver": return BattleEnd.ChaseOver(world);
                case "judgeBattle": return BattleEnd.JudgeBattle(D, world);
                case "concludeBattle": return BattleEnd.ConcludeBattle(world);
                default: throw new InvalidOperationException("verdict: no call " + fn);
            }
        }

        /// <summary>A result against the golden's encoding (verdict.mjs enc): f64 numbers, null, booleans, {o: [[key, value]...]} for the verdict.</summary>
        private static string Differs(object value, DataNode r)
        {
            switch (value)
            {
                case null: return r.IsNull ? null : "null, the JS " + r;
                case bool b: return r.IsBool && r.Bool() == b ? null : b + ", the JS " + r;
                case double d: return SimFiles.Canonical(d) == SimFiles.Bits(r) ? null : Js.ToFixed(d, 17) + ", the JS " + r.Text();
                case BattleVerdict verdict:
                    var pairs = new List<KeyValuePair<string, object>>
                    {
                        new KeyValuePair<string, object>("winner", verdict.Winner),
                        new KeyValuePair<string, object>("how", verdict.How),
                        new KeyValuePair<string, object>("since", verdict.Since),
                    };
                    if (verdict.Concluded != null) pairs.Add(new KeyValuePair<string, object>("concluded", verdict.Concluded.Value));
                    pairs.Add(new KeyValuePair<string, object>("time", verdict.Time));
                    if (!r.IsObject || !r.Has("o")) return "a verdict, the JS " + r;
                    DataNode o = r["o"];
                    if (o.Count != pairs.Count) return "a verdict of " + pairs.Count + " keys, the JS's has " + o.Count;
                    for (int i = 0; i < pairs.Count; i++)
                    {
                        if (o[i][0].Text() != pairs[i].Key) return "key " + i + " " + pairs[i].Key + ", the JS " + o[i][0].Text();
                        string inner = pairs[i].Value is string s ? (o[i][1].IsString && o[i][1].Text() == s ? null : s + ", the JS " + o[i][1]) : Differs(pairs[i].Value, o[i][1]);
                        if (inner != null) return pairs[i].Key + ": " + inner;
                    }
                    return null;
                default: return "a " + value.GetType().Name;
            }
        }

        private sealed class VerdictTally
        {
            public int Calls;
            public int Exact;
            public int Inconclusive;
            public readonly OrderedMap<string, int> ByOwner = new OrderedMap<string, int>();
            public readonly OrderedMap<string, int> ExactByFunction = new OrderedMap<string, int>();
            public readonly List<string> Failures = new List<string>();
        }

        private static VerdictTally RunVerdicts()
        {
            var tally = new VerdictTally();
            DataNode sites = Golden["verdicts"];
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode site = sites[s];
                string text = Text(Path.Combine(ProbeDir, site["record"].Text()));
                string name = site["fight"].Text() + "@" + site["frame"].Number() + " " + site["sequence"].Text();
                if (Sha256(text) != site["sha"].Text())
                {
                    tally.Failures.Add(name + ": not the record the golden was made on (rerun verdict.mjs)");
                    continue;
                }
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                string stopped = null;
                DataNode steps = site["steps"];
                for (int k = 0; k < steps.Count; k++)
                {
                    DataNode step = steps[k];
                    string op = step["op"].Text();
                    if (op == "time")
                    {
                        world.Time = SimFiles.Double(step["to"]);
                        continue;
                    }
                    if (op == "state")
                    {
                        DataNode men = step["men"];
                        for (int m = 0; m < men.Count; m++) world.Fighters[(int)men[m][0].Number()].State = men[m][1].Text();
                        continue;
                    }
                    string fn = step["fn"].Text();
                    string where = name + " step " + k + " " + fn + (step["a"].Count > 0 ? "(" + step["a"][0].Text() + ")" : "");
                    tally.Calls++;
                    if (stopped != null)
                    {
                        tally.Inconclusive++;
                        tally.ByOwner[stopped] = (tally.ByOwner.TryGetValue(stopped, out int had) ? had : 0) + 1;
                        continue;
                    }
                    if (step.Has("threw"))
                    {
                        tally.Failures.Add(where + ": the JS threw " + step["threw"].Text() + ", and no exact C# exception is named for it");
                        stopped = "a failed row";
                        continue;
                    }
                    object result;
                    try
                    {
                        result = Invoke(world, fn, step["a"]);
                    }
                    catch (NotPortedException error)
                    {
                        string owner = OwnerOf(error);
                        if (owner == null)
                        {
                            tally.Failures.Add(where + ": an unlisted NotPorted: " + error.Message);
                            stopped = "a failed row";
                            continue;
                        }
                        tally.Inconclusive++;
                        string key = owner + " [" + error.Message + "]";
                        tally.ByOwner[key] = (tally.ByOwner.TryGetValue(key, out int had) ? had : 0) + 1;
                        // The sequence goes on only while the two worlds are one: the C#'s record now is the JS's after the row (neither wrote,
                        // as a read that throws does not). Else every later step of it is Inconclusive too.
                        if (Sha256(codec.SaveProbe(world, Lifetime.Carried).ToJson()) != step["sha"].Text()) stopped = "after an Inconclusive row of its sequence (" + owner + ")";
                        continue;
                    }
                    string differs = Differs(result, step["r"]);
                    if (differs == null && Sha256(codec.SaveProbe(world, Lifetime.Carried).ToJson()) != step["sha"].Text()) differs = "the record after it is not the JS's (sha256)";
                    if (differs != null)
                    {
                        tally.Failures.Add(where + ": " + differs);
                        stopped = "a failed row";
                        continue;
                    }
                    tally.Exact++;
                    tally.ExactByFunction[fn] = (tally.ExactByFunction.TryGetValue(fn, out int was) ? was : 0) + 1;
                }
            }
            return tally;
        }

        [Test]
        public void VerdictRowsAreExactOrInconclusiveByAListedOwner()
        {
            VerdictTally tally = RunVerdicts();
            TestContext.WriteLine("verdict: " + tally.Calls + " calls in " + Golden["verdicts"].Count + " sequences: " + tally.Exact + " exact, " + tally.Inconclusive + " Inconclusive");
            foreach (var pair in tally.ExactByFunction) TestContext.WriteLine("  exact " + pair.Key + " " + pair.Value);   // js-for-of
            foreach (var pair in tally.ByOwner) TestContext.WriteLine("  Inconclusive " + pair.Value + ": " + pair.Key);   // js-for-of
            for (int i = 0; i < tally.Failures.Count && i < 12; i++) TestContext.WriteLine("  FAILED " + tally.Failures[i]);
            Assert.That(tally.Failures, Is.Empty, "rows neither exact nor Inconclusive by a listed owner");
            Assert.That(tally.Calls, Is.EqualTo(CallsExpected), "the golden's calls");
            Assert.That(tally.Exact + tally.Inconclusive, Is.EqualTo(tally.Calls));
            Assert.That(tally.Exact, Is.EqualTo(ExactExpected), "exact rows (a placeholder swapped in turns Inconclusive rows exact: raise this)");
        }

        private const int CallsExpected = 1082;
        private const int ExactExpected = 343;

        /// <summary>
        /// A duel's path (isBattle false): judgeBattle's first lines, then boutWinner. On each duel's frames it reaches none of BattleEnd's own
        /// placeholders: what it throws on this base is boutWinner's own pending inFight (C7.4b's WoundsPending), or the verdict's census key.
        /// </summary>
        [Test]
        public void ADuelsPathReachesNoPlaceholder()
        {
            string[] placeholders =
            {
                BattleEnd.StillFightingSite, BattleEnd.StrengthOfSite, BattleEnd.PastFightingSite, BattleEnd.CanCommandSite, BattleEnd.GiveFinalChargeSite,
                BattleEnd.FinalChargeMadeSite, BattleEnd.FinalChargeTraditionSite,
            };
            DataNode sites = Golden["verdicts"];
            int duels = 0;
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode site = sites[s];
                if (site["sequence"].Text() != "judge" || site["fight"].Text() == "sarhu60") continue;
                World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(Text(Path.Combine(ProbeDir, site["record"].Text()))));
                Assert.That(BattleEnd.IsBattle(world), Is.False, site["fight"].Text() + " is no battle");
                try
                {
                    BattleEnd.JudgeBattle(D, world);
                }
                catch (NotPortedException error)
                {
                    for (int p = 0; p < placeholders.Length; p++) Assert.That(error.Message, Does.Not.Contain(placeholders[p]), site["fight"].Text() + ": a duel reached a placeholder");
                    Assert.That(OwnerOf(error), Is.Not.Null, site["fight"].Text() + ": " + error.Message);
                }
                duels++;
            }
            Assert.That(duels, Is.EqualTo(14), "seven fights that are no battle, at the middle and the last frame");
        }
    }
}
