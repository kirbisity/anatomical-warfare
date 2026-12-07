using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C8m (the ranged block, A10): ai.js:4120-4409 (switchArms ... spareTheBurning) and physics/display.js:46 displayMoves against their
    /// real calls in real fights (Golden/ai-ranged.json and its records, Probes~/c8m-ranged, written by unity/Tools~/golden/ai-ranged.mjs
    /// through a hash-checked load hook, inert by its own check): each call's state loaded from the probe record taken as the source's call was
    /// entered, the call made on it with the same arguments, and the result, the generator's state and the whole probe record after (sha256 of
    /// the save) the source's, bit for bit. A row that stops at a placeholder is Inconclusive only if it is on <see cref="Waiting"/>, with the
    /// placeholder it stops at: a row stopping off the list fails, and a listed row that no longer stops fails until it is taken off.
    /// </summary>
    public class AiRangedGoldenTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode Golden => Data.Parse(SimFiles.Read("Tests", "Golden", "ai-ranged.json"), "ai-ranged.json")["tables"];

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>
        /// The rows that stop at a placeholder, "fn fight #n", and the placeholder (the start of its NotPortedException message): the join's
        /// work list. Each is Inconclusive while it stops there.
        /// </summary>
        private static readonly Dictionary<string, string> Waiting = new Dictionary<string, string>
        {
            // A robot dog's turret laid (mounted.js:742 turretLaid, its weapon.turret branch): Mounted's, not ported yet.
            { "gunfight mirror:dogVision60 #135", "not ported: mounted.js:742 turretLaid: weapon.turret" },
        };

        /// <summary>
        /// The rows whose record the codec cannot load on this base, "fn fight #n", and the census key the load stops at (D19: a key the census
        /// lacks, its owner's to bind): Inconclusive while the load fails naming that key; a listed row that loads fails until it is taken off.
        /// - `body.inputs.pod` (a Kirbisity order man's pod, cast.js orderMan): A6b binds it (ccc6cd68, InputsPodOf), not merged on fd5b495b.
        /// </summary>
        private static readonly Dictionary<string, string> Unloadable = new Dictionary<string, string>
        {
            { "castAside mirror:orderEpsilon #0", "snapshot: world.fighters[0].body.inputs.pod: no field of BodyInputs binds this key" },
            { "effectiveRange mirror:orderEpsilon #0", "snapshot: world.fighters[0].body.inputs.pod: no field of BodyInputs binds this key" },
            { "gunfight mirror:orderEpsilon #0", "snapshot: world.fighters[0].body.inputs.pod: no field of BodyInputs binds this key" },
            { "gunfight mirror:orderEpsilon #2", "snapshot: world.fighters[0].body.inputs.pod: no field of BodyInputs binds this key" },
        };

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static string RecordText(string record)
        {
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8m-ranged", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string RowName(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " #" + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiRangedGolden " + RowName(calls[i]));
        }

        [Test]
        public void EveryWaitingRowIsAGoldenRow()
        {
            var rows = new HashSet<string>();
            foreach (DataNode call in Golden["calls"].Items) rows.Add(RowName(call));
            foreach (string row in Waiting.Keys) Assert.That(rows, Does.Contain(row), "Waiting names a row the golden no longer has: " + row);
            foreach (string row in Unloadable.Keys) Assert.That(rows, Does.Contain(row), "Unloadable names a row the golden no longer has: " + row);
        }

        [TestCaseSource(nameof(Calls))]
        public void EachCallOnItsRecordIsTheSources(int index)
        {
            DataNode call = Golden["calls"].Items[index];
            string fn = call["fn"].Text();
            string row = RowName(call);
            string text = RecordText(call["record"].Text());
            var codec = new SnapshotCodec(T);
            World world;
            try
            {
                world = codec.LoadProbe(SnapshotDoc.Parse(text));
            }
            catch (FormatException e) when (Unloadable.ContainsKey(row))
            {
                Assert.That(e.Message, Is.EqualTo(Unloadable[row]), row + " is listed as unloadable at another key");
                Assert.Inconclusive("the record does not load on this base: " + e.Message);
                return;
            }
            Assert.That(Unloadable.ContainsKey(row), Is.False, row + " loads now: take it off Unloadable");
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][0].Number()), "the generator as the call was entered");
            IReadOnlyList<DataNode> a = call["args"].Items;
            object result;
            bool jsThrew = call["result"].IsObject && call["result"].Has("threw");
            try
            {
                result = Invoke(world, fn, a);
            }
            catch (NotPortedException e)
            {
                if (!Waiting.TryGetValue(row, out string placeholder)) Assert.Fail("unlisted Inconclusive: " + row + " stops at " + e.Message);
                Assert.That(e.Message, Does.StartWith(placeholder), row + " is listed as waiting on another placeholder");
                Assert.Inconclusive("waiting on a placeholder: " + e.Message);
                return;
            }
            catch (Exception e) when (jsThrew)
            {
                Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops at its placeholder: take it off Waiting");
                Assert.Pass("the source threw too (" + call["result"]["threw"].Text() + "): " + e.GetType().Name + " " + e.Message);
                return;
            }
            Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops at its placeholder: take it off Waiting");
            Assert.That(jsThrew, Is.False, fn + ": the source threw (" + (jsThrew ? call["result"]["threw"].Text() : "") + "), the port did not");
            var differences = new List<string>();
            Match(world, call["result"], result, "result", differences);
            Assert.That(differences, Is.Empty, fn + ": the result is not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][1].Number()), fn + ": the generator after the call");
            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            string after = call["after"].Text();
            string want = after == "same" ? Sha256(text) : after;
            if (Sha256(saved) != want)
            {
                // (A bisect: the tool run with HACS_RANGED_AFTER_DIR wrote the source's record after; the save is diffed against it.)
                string dumps = Environment.GetEnvironmentVariable("HACS_RANGED_AFTER_DIR");
                string dumped = string.IsNullOrEmpty(dumps) ? null : Path.Combine(dumps, call["fight"].Text().Replace(':', '_') + "-" + fn + "-" + call["n"].Int() + ".json");
                if (dumped != null && File.Exists(dumped))
                    Assert.Fail(fn + ": the save is not the source's record after the call: " + string.Join("; ", new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(File.ReadAllText(dumped)), SnapshotDoc.Parse(saved), 200)));
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(text), SnapshotDoc.Parse(saved));
                Assert.Fail(fn + ": the save is not the source's record after the call; against the record before: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "switchArms": return AiFns.SwitchArms(D, world, Man(world, a[1]), Style(a[2]), Num(a[3]));
                case "castAside": return AiFns.CastAside(D, world, Man(world, a[1]), Style(a[2]));
                case "shotFouled": return AiFns.ShotFouled(D, world, Man(world, a[1]), Man(world, a[2]), OverHeads(a, 3));
                case "effectiveRange": return AiFns.EffectiveRange(D, world.Tables, WeaponOf(world, a[0]));
                case "laneFouled": return AiFns.LaneFouled(D, world, Man(world, a[1]), Man(world, a[2]));
                case "clearLane": return AiFns.ClearLane(D, world, Man(world, a[1]), Num(a[2]));
                case "leanForLane": AiFns.LeanForLane(D, Man(world, a[0]), Num(a[1]["lane"]["side"]), Num(a[2])); return Undefined;
                case "clearMark": return AiFns.ClearMark(D, world, Man(world, a[1]), OverHeads(a, 2));
                case "findClearMark": return AiFns.FindClearMark(D, world, Man(world, a[1]), OverHeads(a, 2));
                case "heldTooLong": return AiFns.HeldTooLong(D, world, Man(world, a[1]), a[2].IsNull ? null : a[2].Text());
                case "gunfight": AiFns.Gunfight(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), RangedOf(a[4]), Num(a[5])); return Undefined;
                case "spareTheBurning": return AiFns.SpareTheBurning(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), RangedOf(a[4]));
                case "displayMoves": DisplayFns.DisplayMoves(world, Man(world, a[1]), Man(world, a[2])); return Undefined;
                default: throw new InvalidOperationException("ai-ranged golden: no call " + fn);
            }
        }

        private static readonly object Undefined = new object();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static double Num(DataNode node) => SimFiles.Double(node);

        /// <summary>A STYLES entry by its tag `{style: key}`; undefined (STYLES[fighter.style] of a style STYLES lacks) is null.</summary>
        private static StyleSpec Style(DataNode node)
        {
            if (IsUndefined(node)) return null;
            if (!node.IsObject || !node.Has("style")) throw new InvalidOperationException("ai-ranged golden: a style that is no STYLES entry");
            return T.Moves.Styles[node["style"].Text()];
        }

        /// <summary>A STYLES entry's `ranged` by its tag `{ranged: key}`.</summary>
        private static StyleRanged RangedOf(DataNode node)
        {
            if (!node.IsObject || !node.Has("ranged")) throw new InvalidOperationException("ai-ranged golden: a gun that is no STYLES entry's ranged");
            return T.Moves.Styles[node["ranged"].Text()].Ranged;
        }

        /// <summary>A man's weapon by its tag `{weaponOf: id}`.</summary>
        private static Weapon WeaponOf(World world, DataNode node)
        {
            if (!node.IsObject || !node.Has("weaponOf")) throw new InvalidOperationException("ai-ranged golden: a weapon that is no man's");
            return world.Fighters[node["weaponOf"].Int()].Weapon;
        }

        /// <summary>
        /// The options `{ overHeads }` at `at` (shotFouled's, clearMark's, findClearMark's): absent or undefined is no options object (overHeads
        /// false), else the object's own overHeads, read as the source reads it (`options?.overHeads`; destructured with false for undefined).
        /// </summary>
        private static bool OverHeads(IReadOnlyList<DataNode> a, int at)
        {
            if (a.Count <= at || IsUndefined(a[at])) return false;
            DataNode options = a[at];
            if (!options.IsObject || !options.Has("plain")) throw new InvalidOperationException("ai-ranged golden: options that are no plain object");
            bool overHeads = false;
            foreach (DataNode pair in options["plain"]["o"].Items)
            {
                if (pair[0].Text() != "overHeads") throw new InvalidOperationException("ai-ranged golden: options with a key " + pair[0].Text());
                overHeads = !IsUndefined(pair[1]) && pair[1].Bool();
            }
            return overHeads;
        }

        // ---- the result ------------------------------------------------------------------------------------------------------------------------

        private static string Show(object have) => have == null ? "null" : ReferenceEquals(have, Undefined) ? "undefined" : have is Fighter man ? "man " + man.Id : have.ToString();

        private static void Match(World world, DataNode want, object have, string path, List<string> differences)
        {
            if (IsUndefined(want))
            {
                if (!ReferenceEquals(have, Undefined)) differences.Add(path + ": undefined, not " + Show(have));
                return;
            }
            if (want.IsNull)
            {
                if (have != null) differences.Add(path + ": null, not " + Show(have));
                return;
            }
            if (want.IsBool)
            {
                if (!(have is bool flag) || flag != want.Bool()) differences.Add(path + ": " + want.Bool() + ", not " + Show(have));
                return;
            }
            if (want.IsString && F64.IsMatch(want.Text()))
            {
                if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want))
                    differences.Add(path + ": " + want.Text() + ", not " + (have is double d ? d.ToString("R") + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16") : Show(have)));
                return;
            }
            if (want.IsString)
            {
                if (!(have is string text) || text != want.Text()) differences.Add(path + ": '" + want.Text() + "', not " + Show(have));
                return;
            }
            if (want.IsObject && want.Has("f"))
            {
                if (!(have is Fighter man) || man.Id != want["f"].Int()) differences.Add(path + ": man " + want["f"].Int() + ", not " + Show(have));
                return;
            }
            if (want.IsObject && want.Has("style"))
            {
                if (!ReferenceEquals(have, world.Tables.Moves.Styles[want["style"].Text()])) differences.Add(path + ": STYLES." + want["style"].Text() + ", not another");
                return;
            }
            if (want.IsObject && want.Has("lane"))
            {
                DataNode lane = want["lane"];
                if (!(have is LaneComrade comrade))
                {
                    differences.Add(path + ": a comrade in the lane, not " + Show(have));
                    return;
                }
                Match(world, lane["f"], comrade.Fighter == null ? null : (object)comrade.Fighter, path + ".fighter", differences);
                Match(world, lane["along"], comrade.Along, path + ".along", differences);
                Match(world, lane["side"], comrade.Side, path + ".side", differences);
                return;
            }
            if (want.IsNumber)
            {
                // ({ f: id }'s id, a plain JSON number.)
                if (!(have is Fighter man) || man.Id != want.Int()) differences.Add(path + ": man " + want.Int() + ", not " + Show(have));
                return;
            }
            differences.Add(path + ": a result this test does not read (" + want + ")");
        }
    }
}
