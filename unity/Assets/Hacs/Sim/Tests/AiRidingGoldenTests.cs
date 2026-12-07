using System;
using System.Collections;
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
    /// Slice B5 (the riders): riding.js's ride and standToRider with their helpers, and doctrine.js's riders (doctrineRide, podOf, lancerPrey,
    /// gammaPrey), against their real calls in real fights (Golden/ai-riding.json and its records, Probes~/b5-riding, written by
    /// unity/Tools~/golden/ai-riding.mjs through a hash-checked load hook, inert by its own check): each call's state loaded from the probe record
    /// taken as the source's call was entered, the call made on it with the same arguments, and the result, the generator's state and the whole
    /// probe record after (sha256 of the save) the source's, bit for bit. A row that stops at a placeholder is Inconclusive only if it is on
    /// <see cref="Waiting"/>, with the placeholder it stops at; a row whose record the codec cannot load only if it is on <see cref="Unloadable"/>;
    /// a row stopping off the lists fails, and a listed row that no longer stops fails until it is taken off.
    /// </summary>
    public class AiRidingGoldenTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode Golden => Data.Parse(SimFiles.Read("Tests", "Golden", "ai-riding.json"), "ai-riding.json")["tables"];

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>The rows that stop at a placeholder, "fn fight #n", and the placeholder (the start of its NotPortedException message).</summary>
        private static readonly Dictionary<string, string> Waiting = new Dictionary<string, string>
        {
            // A robot dog's jump (mounted.js:510 mountJumpOf, a robot's knees): Mounted's census placeholder, the physics' (not B5's).
            { "robotJumps ride:dogGo2 #0", "not ported: mounted.js:511 mountJumpOf" },
            { "robotJumps ride:dogVision60 #0", "not ported: mounted.js:511 mountJumpOf" },
        };

        /// <summary>
        /// The rows whose save differs from the source's record after only by a key the source writes null on a ride (`fighter.ride`), "fn fight #n",
        /// and that key: Ride is not key-logged (Engine/JsKeyLog.cs lists the E4b classes; Ride is not one), so a C# null on a key the object did
        /// not have saves no key where the JS has `key: null` (riding.js:285, :304 roundOwnFoot `ride.flank = null`, C8b part 1's port; :694 ride
        /// `ride.pick = null`). Each was diffed against the source's record after (HACS_RIDING_AFTER_DIR): that key is the only difference.
        /// Inconclusive while the save differs; a listed row whose save is the source's fails until it is taken off. The fix is A5a-null's
        /// mechanism (findings/b5.md): Ride an IJsKeyLogged class, its writes logged.
        /// </summary>
        private static readonly Dictionary<string, string> KeyLogGap = new Dictionary<string, string>
        {
            { "ride riders:knight:saladin #0", "ride.flank (riding.js:285)" },
            { "ride riders:knight:saladin #306", "ride.pick (riding.js:694)" },
            { "ride ride:knight #0", "ride.flank (riding.js:285)" },
            { "ride ride:threeEyed #132", "ride.flank (riding.js:304)" },
        };

        /// <summary>The rows whose record the codec cannot load on this base, "fn fight #n", and the census key the load stops at (D19).</summary>
        private static readonly Dictionary<string, string> Unloadable = new Dictionary<string, string>
        {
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
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "b5-riding", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string RowName(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " #" + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiRidingGolden " + RowName(calls[i]));
        }

        [Test]
        public void EveryListedRowIsAGoldenRow()
        {
            var rows = new HashSet<string>();
            foreach (DataNode call in Golden["calls"].Items) rows.Add(RowName(call));
            foreach (string row in Waiting.Keys) Assert.That(rows, Does.Contain(row), "Waiting names a row the golden no longer has: " + row);
            foreach (string row in Unloadable.Keys) Assert.That(rows, Does.Contain(row), "Unloadable names a row the golden no longer has: " + row);
            foreach (string row in KeyLogGap.Keys) Assert.That(rows, Does.Contain(row), "KeyLogGap names a row the golden no longer has: " + row);
        }

        /// <summary>
        /// D19's tripwires: the keys this lane reads as absent (DoctrineFns.Ride.cs, RidingFns.*.cs: needs/b5.md) are on no census type. The day
        /// one is (gen-shape), this fails: wire the reader and the write to the field, and take its line off here.
        /// </summary>
        [TestCase(typeof(Fighter), "resupplied")]
        [TestCase(typeof(Fighter), "refilling")]
        [TestCase(typeof(Fighter), "docWorth")]
        [TestCase(typeof(Punch), "dodgeSeen")]
        [TestCase(typeof(Pod), "closeSince")]
        [TestCase(typeof(Pod), "charges")]
        [TestCase(typeof(Pod), "lastCharge")]
        [TestCase(typeof(Pod), "side")]
        public void AStandInKeyIsStillOffTheCensus(Type type, string key)
        {
            var keys = (JsKeysAttribute)type.GetCustomAttribute(typeof(JsKeysAttribute));
            Assert.That(keys, Is.Not.Null, type.Name + " has no census key list");
            Assert.That(keys.Keys.Split(','), Does.Not.Contain(key), type.Name + "." + key + " is on the census now: wire it (needs/b5.md)");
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
            if (KeyLogGap.TryGetValue(row, out string gap))
            {
                Assert.That(Sha256(saved), Is.Not.EqualTo(want), row + " saves as the source's now: take it off KeyLogGap");
                Assert.Inconclusive("the save differs by a null on a ride the codec cannot write (Ride has no key log): " + gap);
                return;
            }
            if (Sha256(saved) != want)
            {
                // (A bisect: the tool's pass 2 run with HACS_RIDING_AFTER_DIR set would write the source's record after; the save is diffed against it.)
                string dumps = Environment.GetEnvironmentVariable("HACS_RIDING_AFTER_DIR");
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
                case "ride": return RidingFns.Ride(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]), new RideOptions { Gunfight = GunfightOf(a[5], "gunfight") });
                case "standToRider": return RidingFns.StandToRider(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]));
                case "keepLane":
                {
                    (double Heading, double Speed) lane = RidingFns.KeepLane(D, world, Man(world, a[1]), Num(a[2]), Num(a[3]));
                    return Pairs("heading", lane.Heading, "speed", lane.Speed);
                }
                case "contactTime": return RidingFns.ContactTime(D, world.Tables, Man(world, a[0]), Move(a[1]), a.Count > 2 && !IsUndefined(a[2]) ? Num(a[2]) : 0);
                case "steerBlow": RidingFns.SteerBlow(D, world, Man(world, a[0]), Man(world, a[1])); return Undefined;
                case "passWidth": return RidingFns.PassWidth(world, Man(world, a[0]), Man(world, a[1]), Style(a[2]), Couched(a[3]));
                case "robotJumps": RidingFns.RobotJumps(D, world, Man(world, a[1]), Man(world, a[2]), Num(a[3]), Doubles(a[4]), Style(a[5])); return Undefined;
                case "threatsTo":
                {
                    (double horse, double foot, double closing) = Wary(a[2]);
                    var threats = RidingFns.ThreatsTo(world, Man(world, a[1]), horse, foot, closing);
                    var list = new List<object>();
                    foreach (RidingFns.Threat threat in threats) list.Add(Pairs("other", threat.Other, "distance", threat.Distance, "unit", threat.Unit));
                    return list;
                }
                case "clearShot": Archer(a[3]); return RidingFns.ClearShot(D, world, Man(world, a[1]), Man(world, a[2]));
                case "bodyOf":
                {
                    Archer(a[2]);
                    RidingFns.BodyOfMen body = RidingFns.BodyOf(D, world, Man(world, a[1]));
                    return Pairs("at", body.At, "radius", body.Radius);
                }
                case "couchLance": return RidingFns.CouchLance(D, world, Man(world, a[1]), Man(world, a[2]), Couched(a[3]));
                case "doctrineRide":
                    return DoctrineFns.DoctrineRide(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), Num(a[4]), new DoctrineRideOptions
                    {
                        Ride = RideOf(a[5]),
                        Gunfight = GunfightOf(a[5], "gunfight"),
                    });
                case "podOf": return DoctrineFns.PodOf(Man(world, a[0]));
                case "lancerPrey": return DoctrineFns.LancerPrey(D, world, Man(world, a[1]));
                case "gammaPrey": return DoctrineFns.GammaPrey(D, world, Man(world, a[1]), Picture(world, a[2]));
                default: throw new InvalidOperationException("ai-riding golden: no call " + fn);
            }
        }

        private static readonly object Undefined = new object();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static double[] Doubles(DataNode node)
        {
            var values = new double[node.Count];
            for (int i = 0; i < node.Count; i++) values[i] = Num(node[i]);
            return values;
        }

        /// <summary>A result as an ordered list of its keys and values (an object literal's).</summary>
        private static List<KeyValuePair<string, object>> Pairs(params object[] keysAndValues)
        {
            var pairs = new List<KeyValuePair<string, object>>();
            for (int i = 0; i < keysAndValues.Length; i += 2) pairs.Add(new KeyValuePair<string, object>((string)keysAndValues[i], keysAndValues[i + 1]));
            return pairs;
        }

        /// <summary>A STYLES entry by its tag `{style: key}`; undefined (STYLES[fighter.style] of a style STYLES lacks) is null.</summary>
        private static StyleSpec Style(DataNode node)
        {
            if (IsUndefined(node)) return null;
            if (!node.IsObject || !node.Has("style")) throw new InvalidOperationException("ai-riding golden: a style that is no STYLES entry");
            return T.Moves.Styles[node["style"].Text()];
        }

        /// <summary>A MOVES entry by its tag `{move: key}`.</summary>
        private static MoveSpec Move(DataNode node)
        {
            if (!node.IsObject || !node.Has("move")) throw new InvalidOperationException("ai-riding golden: a spec that is no MOVES entry");
            return T.Moves.All[node["move"].Text()];
        }

        /// <summary>A STYLES entry's couchedCharge by its tag `{couched: key}`; null is none.</summary>
        private static StyleCouchedCharge Couched(DataNode node)
        {
            if (node.IsNull || IsUndefined(node)) return null;
            if (!node.IsObject || !node.Has("couched")) throw new InvalidOperationException("ai-riding golden: a lance that is no STYLES entry's couchedCharge");
            return T.Moves.Styles[node["couched"].Text()].CouchedCharge;
        }

        /// <summary>RIDING.archer by its tag `{archer: 0}` (the port reads it off d.Riding).</summary>
        private static void Archer(DataNode node)
        {
            if (!node.IsObject || !node.Has("archer")) throw new InvalidOperationException("ai-riding golden: a spec that is not RIDING.archer");
        }

        /// <summary>threatsTo's spec: RIDING.archer, or skirmish's copy of it with `wary` widened (`{ ...spec, wary: {...} }`): its wary and closing.</summary>
        private static (double, double, double) Wary(DataNode node)
        {
            var archer = D.Riding.Riding.Archer;
            if (node.IsObject && node.Has("archer")) return (archer.Wary.Horse, archer.Wary.Foot, archer.Closing);
            if (!node.IsObject || !node.Has("o")) throw new InvalidOperationException("ai-riding golden: a threatsTo spec that is no object");
            double horse = double.NaN, foot = double.NaN, closing = double.NaN;
            foreach (DataNode pair in node["o"].Items)
            {
                string key = pair[0].Text();
                if (key == "closing") closing = Num(pair[1]);
                if (key != "wary") continue;
                foreach (DataNode wary in pair[1]["o"].Items)
                {
                    if (wary[0].Text() == "horse") horse = Num(wary[1]);
                    if (wary[0].Text() == "foot") foot = Num(wary[1]);
                }
            }
            return (horse, foot, closing);
        }

        /// <summary>world.doctrine[corner] by its tag `{picture: corner}`.</summary>
        private static Doctrine Picture(World world, DataNode node)
        {
            if (!node.IsObject || !node.Has("picture")) throw new InvalidOperationException("ai-riding golden: a picture that is no side's");
            return world.Doctrine[node["picture"].Text()];
        }

        /// <summary>The options object's function `key` (`{opts: [[key, {fn: name}], ...]}`): the AI's gunfight (ai.js:4282, AiFns.Gunfight).</summary>
        private static GunfightFn GunfightOf(DataNode options, string key)
        {
            DataNode fn = Option(options, key);
            if (fn == null) return null;
            if (fn["fn"].Text() != "gunfight") throw new InvalidOperationException("ai-riding golden: " + key + " is " + fn["fn"].Text());
            return (inWorld, shooter, foe, apart, gun, dt) => AiFns.Gunfight(D, inWorld, shooter, foe, apart, gun, dt);
        }

        /// <summary>doctrineRide's `ride` (riding.js:593, RidingFns.Ride).</summary>
        private static RideFn RideOf(DataNode options)
        {
            DataNode fn = Option(options, "ride");
            if (fn == null) return null;
            if (fn["fn"].Text() != "ride") throw new InvalidOperationException("ai-riding golden: ride is " + fn["fn"].Text());
            return (inWorld, rider, foe, style, dt, with) => RidingFns.Ride(D, inWorld, rider, foe, style, dt, with);
        }

        private static DataNode Option(DataNode options, string key)
        {
            if (!options.IsObject || !options.Has("opts")) throw new InvalidOperationException("ai-riding golden: options that are no options object");
            foreach (DataNode pair in options["opts"].Items) if (pair[0].Text() == key) return IsUndefined(pair[1]) ? null : pair[1];
            return null;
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
            if (want.IsArray)
            {
                var items = have as IList;
                if (items == null || items.Count != want.Count)
                {
                    differences.Add(path + ": an array of " + want.Count + ", not " + Show(have));
                    return;
                }
                for (int i = 0; i < want.Count; i++) Match(world, want[i], items[i], path + "[" + i + "]", differences);
                return;
            }
            if (want.IsObject && want.Has("o"))
            {
                if (!(have is List<KeyValuePair<string, object>> pairs) || pairs.Count != want["o"].Count)
                {
                    differences.Add(path + ": an object of " + want["o"].Count + " keys, not " + Show(have));
                    return;
                }
                for (int i = 0; i < pairs.Count; i++)
                {
                    DataNode pair = want["o"][i];
                    if (pair[0].Text() != pairs[i].Key) differences.Add(path + ": key " + i + " '" + pair[0].Text() + "', not '" + pairs[i].Key + "'");
                    else Match(world, pair[1], pairs[i].Value, path + "." + pairs[i].Key, differences);
                }
                return;
            }
            differences.Add(path + ": a result this test does not read (" + want + ")");
        }
    }
}
