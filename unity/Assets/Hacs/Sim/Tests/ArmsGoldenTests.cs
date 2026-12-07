using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Armour;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.1 part 3, the arms' functions other slices call, against their real calls in real fights (Golden/arms.json and its records,
    /// Probes~/c7-1-arms, written by unity/Tools~/golden/arms.mjs through hash-checked load hooks): each call's state loaded from the probe record
    /// taken as the source's call was entered, the call made on it with the same arguments, and the result (a reader's), the generator's state
    /// and the whole probe record after (sha256 of the save: the touched objects, key order and all) the source's, bit for bit. A call whose path
    /// reaches another slice's placeholder or a census gap is Inconclusive only where Unchecked lists it, at that placeholder; a call whose save
    /// misses the source's record after it, only where Differing lists it, with its first difference.
    /// </summary>
    public class ArmsGoldenTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static DataNode Golden => Data.Parse(SimFiles.Read("Tests", "Golden", "arms.json"), "arms.json")["tables"];

        /// <summary>
        /// The calls allowed to end Inconclusive (REVIEW-3 G2, REVIEW-2 F2), by (function, fight, n) as each case is named, with the placeholder
        /// each stops at (its NotPortedException's message, whole; the slice that owns it is in the message). A call stopping at a placeholder no
        /// entry names fails; a listed call stopping at another fails; a listed call that reaches no placeholder now fails until its entry is
        /// taken out. A listed call ends Inconclusive, never Passed.
        /// </summary>
        private static readonly Dictionary<string, string> Unchecked = new Dictionary<string, string>
        {
            // (None since A8b-0 swapped A2's ports in: its 18 were A2's releaseWeapon 13, quatFromBasis 2, nearestOpponent 2, styleForWeapon 1.)
        };

        /// <summary>
        /// The calls that reach no placeholder but whose save is not the source's record after the call, where the difference is not in the
        /// call's own swap (REVIEW-3 G1: left for W1), by name, with the first difference from the JS's record after the call (the save by
        /// HACS_ARMS_DUMP set beside the record golden/arms.mjs's pass 2 makes; A8b-0's handoff). A listed call ends Inconclusive only while its
        /// result and generator are the source's and its save still misses the record's hash; exact now, it fails until its entry is taken out.
        /// </summary>
        private static readonly Dictionary<string, string> Differing = new Dictionary<string, string>
        {
            // (releaseWeapon's debris, Hands.cs:189 (A2's port): `colour: weapon.colour, wear: weapon.wear` hold undefined there; Debris has no key
            // log (JsKeyLog.cs:117-130), so the codec writes it in a census order without them.)
            ["afoot ride-knight #0"] = "world.debris[1].colour: the JS's holds undefined after make (and wear after it), the save has neither",
            ["dropWeapon mirror-steppeShield #0"] = "world.debris[0].colour: the JS's holds undefined after make (and wear after it), the save has neither",
            ["dropWeapon riders-knight-saladin #1"] = "world.debris[2].colour: the JS's holds undefined after make (and wear after it), the save has neither",
            ["shakenLoose riders-knight-saladin #0"] = "world.debris[2].colour: the JS's holds undefined after make (and wear after it), the save has neither",
        };

        /// <summary>A call's name in Unchecked, in Differing and in its case's: "fn fight #n".</summary>
        private static string Key(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " #" + call["n"].Int();

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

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
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-1-arms", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++)
                yield return new TestCaseData(i).SetName("ArmsGolden " + Key(calls[i]));
        }

        [Test]
        public void EachListedEntryNamesACallOfTheGolden()
        {
            var keys = new HashSet<string>();
            foreach (DataNode call in Golden["calls"].Items) keys.Add(Key(call));
            foreach (string key in Unchecked.Keys) Assert.That(keys.Contains(key), Is.True, "Unchecked names no call of arms.json: " + key);
            foreach (string key in Differing.Keys)
            {
                Assert.That(keys.Contains(key), Is.True, "Differing names no call of arms.json: " + key);
                Assert.That(Unchecked.ContainsKey(key), Is.False, key + ": in both Unchecked and Differing");
            }
        }

        [Test]
        public void BlockingIsTheSourcesSet()
        {
            IReadOnlyList<DataNode> blocking = Golden["blocking"].Items;
            string[] parts = Arms.BlockingParts();
            Assert.That(parts.Length, Is.EqualTo(blocking.Count));
            for (int i = 0; i < blocking.Count; i++)
            {
                Assert.That(parts[i], Is.EqualTo(blocking[i].Text()));
                Assert.That(Arms.Blocking(blocking[i].Text()), Is.True);
            }
            foreach (string key in new[] { "head", "trunk", "lThigh", "rShank", "lHand", "Forearm", "" }) Assert.That(Arms.Blocking(key), Is.False, key);
        }

        [TestCaseSource(nameof(Calls))]
        public void EachCallOnItsRecordIsTheSources(int index)
        {
            DataNode call = Golden["calls"].Items[index];
            string fn = call["fn"].Text();
            string text = RecordText(call["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][0].Number()), "the generator as the call was entered");
            IReadOnlyList<DataNode> a = call["args"].Items;
            string key = Key(call);
            Unchecked.TryGetValue(key, out string listed);
            object result;
            Made.Clear();
            try
            {
                result = Invoke(world, fn, a);
            }
            catch (NotPortedException e)
            {
                Assert.That(listed, Is.Not.Null, key + ": stops at a placeholder no entry of Unchecked names: " + e.Message);
                Assert.That(e.Message, Is.EqualTo(listed), key + ": stops at another placeholder than its entry in Unchecked names");
                Assert.Inconclusive("listed in Unchecked: blocked by a placeholder: " + e.Message);
                return;
            }
            Assert.That(listed, Is.Null, key + ": listed in Unchecked as stopping at \"" + listed + "\", but it reaches no placeholder now: take its entry out");
            Differing.TryGetValue(key, out string differs);
            var differences = new List<string>();
            if (!IsUndefined(call["result"])) Match(call["result"], Encode(world, result), "result", differences);
            Assert.That(differences, Is.Empty, fn + ": the result is not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][1].Number()), fn + ": the generator after the call");
            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            string after = call["after"].Text();
            string want = after == "same" ? Sha256(text) : after;
            if (Sha256(saved) != want)
            {
                // (HACS_ARMS_DUMP: the save, to set beside the JS's record after the call, as A2GoldenTests' HACS_A2_DUMP.)
                string dump = Environment.GetEnvironmentVariable("HACS_ARMS_DUMP");
                if (!string.IsNullOrEmpty(dump))
                {
                    Directory.CreateDirectory(dump);
                    File.WriteAllText(Path.Combine(dump, call["fight"].Text() + "-" + fn + "-" + call["n"].Int() + ".after.json"), saved);
                }
                if (differs != null)
                {
                    Assert.Inconclusive("listed in Differing (W1): the save is not the source's record after the call; its first difference: " + differs);
                    return;
                }
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(text), SnapshotDoc.Parse(saved));
                Assert.Fail(fn + ": the save is not the source's record after the call; against the record before: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
            Assert.That(differs, Is.Null, key + ": listed in Differing (\"" + differs + "\"), but its save is the source's record after the call now: take its entry out");
        }

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "heldBlades": return Arms.HeldBlades(Man(world, a[0]));
                case "bladeFor": return Arms.BladeFor(Man(world, a[0]), (MoveSpec)Arg(world, a[1]));
                case "strokeOf": return Arms.StrokeOf(Man(world, a[0]), (Weapon)Arg(world, a[1]));
                case "afoot": Arms.Afoot(world, Man(world, a[1])); return null;
                case "dropWeapon": Arms.DropWeapon(world, Man(world, a[1]), (string)Arg(world, a[2]), Push(world, a, 3)); return null;
                case "dropOffWeapon": Arms.DropOffWeapon(world, Man(world, a[1]), (string)Arg(world, a[2]), Push(world, a, 3)); return null;
                case "fitToHands": Arms.FitToHands(world, Man(world, a[1])); return null;
                case "rearm": Arms.Rearm(world, Man(world, a[1]), (Weapon)Arg(world, a[2])); return null;
                case "shakenLoose": Arms.ShakenLoose(world, Man(world, a[1])); return null;
                case "dropShield": Arms.DropShield(world, Man(world, a[1]), (string)Arg(world, a[2]), Push(world, a, 3)); return null;
                case "updatePickup": Arms.UpdatePickup(world, Man(world, a[1]), (double)Arg(world, a[2])); return null;
                case "chip": Arms.Chip(world, Man(world, a[1])); return null;
                case "breakShield": Arms.BreakShield(world, Man(world, a[1])); return null;
                case "breakWeapon":
                    if (a.Count < 6 || IsUndefined(a[5])) Arms.BreakWeapon(world, Man(world, a[1]), (Weapon)Arg(world, a[2]), (string)Arg(world, a[3]), (string)Arg(world, a[4]));
                    else Arms.BreakWeapon(world, Man(world, a[1]), (Weapon)Arg(world, a[2]), (string)Arg(world, a[3]), (string)Arg(world, a[4]), (double[])Arg(world, a[5]));
                    return null;
                case "strainGrip":
                {
                    bool weaponGiven = a.Count > 4 && !IsUndefined(a[4]);
                    double? along = a.Count > 5 && !IsUndefined(a[5]) && !a[5].IsNull ? (double)Arg(world, a[5]) : (double?)null;
                    Arms.StrainGrip(world, Man(world, a[1]), (double)Arg(world, a[2]), Push(world, a, 3), weaponGiven ? (Weapon)Arg(world, a[4]) : null, along, weaponGiven);
                    return null;
                }
                case "protectionAt":
                    return Arms.ProtectionAt(T, ((Fighter)Owner(world, a[0])).Body.Gear, (string)Arg(world, a[1]), a.Count > 2 && !IsUndefined(a[2]) && !a[2].IsNull ? (double)Arg(world, a[2]) : (double?)null);
                case "armourPieceAt":
                    return Arms.ArmourPieceAt(T, ((Fighter)Owner(world, a[0])).Body.Gear, (string)Arg(world, a[1]), a.Count > 2 && !IsUndefined(a[2]) && !a[2].IsNull ? (double)Arg(world, a[2]) : (double?)null);
                case "wornProtection":
                    return Arms.WornProtection(T, ((Fighter)Owner(world, a[0])).Body.Gear, (string)Arg(world, a[1]), (GuardOver)Arg(world, a[2]), Worn(a[3]));
                case "alongPart": return Arms.AlongPart(T, Man(world, a[0]), (string)Arg(world, a[1]), (double[])Arg(world, a[2]));
                case "fistsOf": return Arms.FistsOf(T, world.Memo, ((Fighter)Owner(world, a[0])).Body);
                case "opponentFor": return Arms.OpponentFor(world, Man(world, a[1]));
                case "aimPoint": return Arms.AimPoint(T, world.Memo, Man(world, a[0]), (string)Arg(world, a[1]), a.Count > 2 && !IsUndefined(a[2]) && !a[2].IsNull ? (MoveSpec)Arg(world, a[2]) : null);
                default: throw new InvalidOperationException("arms golden: no call " + fn);
            }
        }

        /// <summary>The guards an argument's {protectionAt} tag made, by reference: a result that is one of them is tagged as its argument was.</summary>
        private static readonly List<KeyValuePair<GuardOver, DataNode>> Made = new List<KeyValuePair<GuardOver, DataNode>>();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        /// <summary>The fighter whose gear or body a tag names.</summary>
        private static object Owner(World world, DataNode node) => world.Fighters[(node.Has("gear") ? node["gear"] : node["body"]).Int()];

        private static double[] Push(World world, IReadOnlyList<DataNode> a, int at) => a.Count > at && !IsUndefined(a[at]) ? (double[])Arg(world, a[at]) : null;

        private static ArmourLeft Worn(DataNode node)
        {
            var worn = new ArmourLeft();
            foreach (DataNode pair in node["plain"]["o"].Items)
            {
                string key = pair[0].Text();
                if (key == "keep") worn.Keep = SimFiles.Double(pair[1]);
                else if (key == "gape") worn.Gape = SimFiles.Double(pair[1]);
                else if (key == "gone") worn.Gone = pair[1].Bool();
                else throw new InvalidOperationException("armourWornAt's result has a key " + key);
            }
            return worn;
        }

        /// <summary>An argument from its tag: the world, a man, his weapon, a move, a guard made by protectionAt, a number, a vector, a string.</summary>
        private static object Arg(World world, DataNode node)
        {
            if (node.IsNull) return null;
            if (node.IsString) return F64.IsMatch(node.Text()) ? (object)SimFiles.Double(node) : node.Text();
            if (node.IsBool) return node.Bool();
            if (node.IsArray)
            {
                var vector = new double[node.Items.Count];
                for (int i = 0; i < vector.Length; i++) vector[i] = SimFiles.Double(node.Items[i]);
                return vector;
            }
            if (node.Has("w")) return world;
            if (node.Has("f")) return world.Fighters[node["f"].Int()];
            if (node.Has("weapon")) return world.Fighters[node["weapon"].Int()].Weapon;
            if (node.Has("offWeapon")) return world.Fighters[node["offWeapon"].Int()].OffWeapon;
            if (node.Has("punchSpec")) return world.Fighters[node["punchSpec"].Int()].Punch.Spec;
            if (node.Has("withSpec")) return world.Fighters[node["withSpec"].Int()].Punch.With.Spec;
            if (node.Has("move")) return T.Moves.All[node["move"].Text()];
            if (node.Has("protectionAt"))
            {
                IReadOnlyList<DataNode> made = node["protectionAt"].Items;
                double? along = made.Count > 2 && !IsUndefined(made[2]) && !made[2].IsNull ? (double)Arg(world, made[2]) : (double?)null;
                GuardOver guard = Arms.ProtectionAt(T, ((Fighter)Owner(world, made[0])).Body.Gear, made[1].Text(), along);
                Made.Add(new KeyValuePair<GuardOver, DataNode>(guard, node));
                return guard;
            }
            throw new InvalidOperationException("arms golden: an argument tag this test does not read");
        }

        // ---- the result, encoded as the golden encodes it --------------------------------------------------------------------------------------

        /// <summary>A tag's or a value's encoding as a tree: an object as ordered pairs, a number as a double, undefined as Undefined.</summary>
        private sealed class Pairs : List<KeyValuePair<string, object>>
        {
        }

        private static readonly object Undefined = new object();

        private static bool SameNode(DataNode a, DataNode b)
        {
            if (a.IsNull || b.IsNull) return a.IsNull && b.IsNull;
            if (a.IsString || b.IsString) return a.IsString && b.IsString && a.Text() == b.Text();
            if (a.IsNumber || b.IsNumber) return a.IsNumber && b.IsNumber && a.Number() == b.Number();
            if (a.IsBool || b.IsBool) return a.IsBool && b.IsBool && a.Bool() == b.Bool();
            if (a.IsArray || b.IsArray)
            {
                if (!a.IsArray || !b.IsArray || a.Items.Count != b.Items.Count) return false;
                for (int i = 0; i < a.Items.Count; i++) if (!SameNode(a.Items[i], b.Items[i])) return false;
                return true;
            }
            var am = new List<KeyValuePair<string, DataNode>>(a.Members);
            var bm = new List<KeyValuePair<string, DataNode>>(b.Members);
            if (am.Count != bm.Count) return false;
            for (int i = 0; i < am.Count; i++) if (am[i].Key != bm[i].Key || !SameNode(am[i].Value, bm[i].Value)) return false;
            return true;
        }

        private static Pairs Tag(string key, object value) => new Pairs { new KeyValuePair<string, object>(key, value) };

        private static object Encode(World world, object value)
        {
            switch (value)
            {
                case null: return null;
                case Fighter f: return Tag("f", (double)f.Id);
                case Weapon w:
                    for (int i = 0; i < world.Fighters.Count; i++)
                    {
                        if (world.Fighters[i].Weapon == w) return Tag("weapon", (double)world.Fighters[i].Id);
                        if (world.Fighters[i].OffWeapon == w) return Tag("offWeapon", (double)world.Fighters[i].Id);
                    }
                    throw new InvalidOperationException("a weapon no man holds");
                case Punch p:
                    for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Punch == p) return Tag("punch", (double)world.Fighters[i].Id);
                    throw new InvalidOperationException("a punch no man throws");
                case List<Weapon> list:
                {
                    var items = new List<object>();
                    for (int i = 0; i < list.Count; i++) items.Add(Encode(world, list[i]));
                    return items;
                }
                case FistSpec fists: return Tag("fists", fists.Gloved ? "gloved" : "bare");
                case GuardOver guard when Made.Exists(made => ReferenceEquals(made.Key, guard)):
                    return Made.Find(made => ReferenceEquals(made.Key, guard)).Value;
                case GuardOver guard:
                {
                    var o = new Pairs();
                    for (int i = 0; i < guard.Count; i++) o.Add(new KeyValuePair<string, object>(guard.KeyAt(i), Plain(guard.ValueAt(i))));
                    return Tag("plain", Tag("o", o));
                }
                case CoverPiece piece:
                    return Tag("plain", Tag("o", new Pairs
                    {
                        new KeyValuePair<string, object>("from", piece.From), new KeyValuePair<string, object>("to", piece.To),
                        new KeyValuePair<string, object>("material", piece.Material), new KeyValuePair<string, object>("slot", piece.Slot),
                    }));
                case double[] vector:
                {
                    var items = new List<object>();
                    for (int i = 0; i < vector.Length; i++) items.Add(vector[i]);
                    return items;
                }
                case double number: return number;
                default: throw new InvalidOperationException("a result of type " + value.GetType().Name);
            }
        }

        /// <summary>A value of a guard as plain data: a table record (its kit's `bullet`, its `regions` and their guards) by its own keys.</summary>
        private static object Plain(object value)
        {
            switch (value)
            {
                case null: return Undefined;
                case double number: return number;
                case bool flag: return flag;
                case string text: return text;
                case TableRecord record:
                {
                    var o = new Pairs();
                    for (int i = 0; i < record.Keys.Count; i++)
                    {
                        string key = record.Keys[i];
                        o.Add(new KeyValuePair<string, object>(key, record.IsUndefined(key) ? Undefined : Plain(record.Get(key))));
                    }
                    return Tag("o", o);
                }
                default: throw new InvalidOperationException("a guard's value of type " + value.GetType().Name);
            }
        }

        private static void Match(DataNode want, object have, string path, List<string> differences)
        {
            if (have is DataNode same)
            {
                if (!SameNode(want, same)) differences.Add(path + ": not the argument's own object");
                return;
            }
            if (want.IsNull)
            {
                if (have != null) differences.Add(path + ": null, not " + have);
                return;
            }
            if (want.IsBool)
            {
                if (!(have is bool flag) || flag != want.Bool()) differences.Add(path + ": " + want.Bool() + ", not " + have);
                return;
            }
            if (want.IsNumber)
            {
                if (!(have is double number) || number != want.Number()) differences.Add(path + ": " + want.Number() + ", not " + have);
                return;
            }
            if (want.IsString)
            {
                string text = want.Text();
                if (F64.IsMatch(text))
                {
                    if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want)) differences.Add(path + ": " + text + ", not " + (have is double d ? d.ToString("R") + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16") : have));
                }
                else if (!(have is string got) || got != text) differences.Add(path + ": " + text + ", not " + have);
                return;
            }
            if (want.IsArray)
            {
                if (!(have is List<object> items) || items.Count != want.Items.Count)
                {
                    differences.Add(path + ": an array of " + want.Items.Count + ", not " + have);
                    return;
                }
                for (int i = 0; i < items.Count; i++) Match(want.Items[i], items[i], path + "[" + i + "]", differences);
                return;
            }
            if (IsUndefined(want))
            {
                if (have != Undefined) differences.Add(path + ": undefined, not " + have);
                return;
            }
            // An object: a tag `{ key: value }`, or `{ o: [[key, value], ...] }` (its pairs in order).
            var members = new List<KeyValuePair<string, DataNode>>(want.Members);
            if (!(have is Pairs pairs))
            {
                differences.Add(path + ": an object, not " + have);
                return;
            }
            if (members.Count == 1 && members[0].Key == "o" && pairs.Count == 1 && pairs[0].Key == "o")
            {
                IReadOnlyList<DataNode> wantPairs = members[0].Value.Items;
                var havePairs = (Pairs)pairs[0].Value;
                var wantKeys = new List<string>();
                var haveKeys = new List<string>();
                foreach (DataNode pair in wantPairs) wantKeys.Add(pair[0].Text());
                foreach (KeyValuePair<string, object> pair in havePairs) haveKeys.Add(pair.Key);
                if (string.Join(",", wantKeys) != string.Join(",", haveKeys))
                {
                    differences.Add(path + ": keys " + string.Join(",", wantKeys) + ", not " + string.Join(",", haveKeys));
                    return;
                }
                for (int i = 0; i < wantPairs.Count; i++) Match(wantPairs[i][1], havePairs[i].Value, path + "." + wantKeys[i], differences);
                return;
            }
            if (members.Count != pairs.Count)
            {
                differences.Add(path + ": " + members.Count + " keys, not " + pairs.Count);
                return;
            }
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].Key != pairs[i].Key)
                {
                    differences.Add(path + ": key " + members[i].Key + ", not " + pairs[i].Key);
                    return;
                }
                Match(members[i].Value, pairs[i].Value, path + "." + members[i].Key, differences);
            }
        }
    }
}
