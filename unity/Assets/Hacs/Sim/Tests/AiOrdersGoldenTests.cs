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
    /// Slice C8k (B5's part of decide that a foot fight reaches): command.js's orders and doctrine.js's pods on foot against their real calls
    /// in real fights (Golden/ai-orders.json and its records, Probes~/c8k-orders, written by unity/Tools~/golden/ai-orders.mjs through a
    /// hash-checked load hook, inert by its own check): each call's state loaded from the probe record taken as the source's call was entered,
    /// the call made on it with the same arguments, and the result, the generator's state and the whole probe record after (sha256 of the
    /// save) the source's, bit for bit. A row whose record the codec refuses (a key the census never saw) or that stops at a placeholder is
    /// Inconclusive only if it is on <see cref="Waiting"/>, with what it stops at: a row stopping off the list fails, and a listed row that no
    /// longer stops fails until it is taken off.
    /// </summary>
    public class AiOrdersGoldenTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static DataNode Golden => Data.Parse(SimFiles.Read("Tests", "Golden", "ai-orders.json"), "ai-orders.json")["tables"];

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        /// <summary>
        /// The rows that stop, "fn fight #n", and what they stop at: "load: " and the start of the codec's refusal for a record it cannot load,
        /// else the start of the NotPortedException's message. The join's work list. Each is Inconclusive while it stops there.
        /// </summary>
        private static readonly Dictionary<string, string> Waiting = new Dictionary<string, string>
        {
            // Every record of the order battle is refused by the codec: the census has no world.commands or fighter.commandArm (A6-3's census
            // keys). Since A6b binds BodyInputs.pod (MRG-B1), pistol-beta's records load; since B5 ports podOf (podNow, doctrine.js:172) its pod rows run
            // (betaFallsBack, which takes its pod as `state`, ran already), and pods-pavia's are refused at the next key, BodyInputs.doctrine
            // (AiStandInTests' tripwire). Since F5's census (world.commands, fighter.order, fighter.commandArm) and B5's orders past orderFor,
            // orders-wokou's rows run, and since CENSUS-3 (the order's places, Command) its To me (rally) too.
            { "betaFallsBack pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "betaFallsBack pods-pavia #2", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineFocus pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineFocus pods-pavia #1", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineHoldsFire pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineHoldsFire pods-pavia #27", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineKeepsPlace pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineKeepsPlace pods-pavia #1", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineMove pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "doctrineMove pods-pavia #2", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "fileBehindPikes pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "fileBehindPikes pods-pavia #104", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "lineMove pods-pavia #0", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
            { "lineMove pods-pavia #2", "load: snapshot: world.fighters[0].body.inputs.doctrine" },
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
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "c8k-orders", record);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static string RowName(DataNode call) => call["fn"].Text() + " " + call["fight"].Text() + " #" + call["n"].Int();

        public static IEnumerable<TestCaseData> Calls()
        {
            IReadOnlyList<DataNode> calls = Golden["calls"].Items;
            for (int i = 0; i < calls.Count; i++) yield return new TestCaseData(i).SetName("AiOrdersGolden " + RowName(calls[i]));
        }

        [Test]
        public void EveryWaitingRowIsAGoldenRow()
        {
            var rows = new HashSet<string>();
            foreach (DataNode call in Golden["calls"].Items) rows.Add(RowName(call));
            foreach (string row in Waiting.Keys) Assert.That(rows, Does.Contain(row), "Waiting names a row the golden no longer has: " + row);
        }

        private static void Stopped(string row, string at)
        {
            if (!Waiting.TryGetValue(row, out string placeholder)) Assert.Fail("unlisted Inconclusive: " + row + " stops at " + at);
            Assert.That(at, Does.StartWith(placeholder), row + " is listed as waiting on something else");
            Assert.Inconclusive("waiting: " + at);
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
            catch (Exception e) when (e is FormatException || e is InvalidOperationException)
            {
                Stopped(row, "load: " + e.Message);
                return;
            }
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
                Stopped(row, e.Message);
                return;
            }
            catch (Exception e) when (jsThrew)
            {
                Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops: take it off Waiting");
                Assert.Pass("the source threw too (" + call["result"]["threw"].Text() + "): " + e.GetType().Name + " " + e.Message);
                return;
            }
            Assert.That(Waiting.ContainsKey(row), Is.False, row + " no longer stops: take it off Waiting");
            Assert.That(jsThrew, Is.False, fn + ": the source threw (" + (jsThrew ? call["result"]["threw"].Text() : "") + "), the port did not");
            var differences = new List<string>();
            Match(call["result"], result, "result", differences);
            Assert.That(differences, Is.Empty, fn + ": the result is not the source's");
            Assert.That(world.Rng.State, Is.EqualTo((uint)call["rng"][1].Number()), fn + ": the generator after the call");
            string saved = codec.SaveProbe(world, Lifetime.Step).ToJson();
            string after = call["after"].Text();
            string want = after == "same" ? Sha256(text) : after;
            if (Sha256(saved) != want)
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(text), SnapshotDoc.Parse(saved));
                Assert.Fail(fn + ": the save is not the source's record after the call; against the record before: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        // ---- the census's gaps this lane stands in for or stops at (D19): tripwires ----------------------------------------------------------

        private static HashSet<string> KeysOf(Type type)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)field.GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1));
            }
            return keys;
        }

        /// <summary>
        /// DoctrineFns.Move.cs reads the pod's `spot` as absent and stops where it writes it, and stops where it makes a volley fresh (rank
        /// null, no count: DoctrineVolley's doubles). Each of those assertions fails the day the census types the key. The pod's `retargetAt`
        /// is the census' (CENSUS-3, pods:gamma): DoctrineFns.DoctrineFocus reads and writes it.
        /// </summary>
        [Test]
        public void TheCensusHasNoneOfTheKeysTheOrdersStandInForOrStopAt()
        {
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("pod"), "Fighter no longer binds world.fighters[].pod: point this test at the type that does");
            HashSet<string> pod = KeysOf(typeof(Pod));
            Assert.That(pod, Does.Contain("phase"), "Pod no longer binds fighter.pod.phase: point this test at the type that does");
            Assert.That(pod, Does.Not.Contain("spot"), "fighter.pod.spot is now Pod's: read and write it in DoctrineFns.Move.cs (PodSpotOf, SetPodKey)");
            Assert.That(pod, Does.Contain("retargetAt"), "fighter.pod.retargetAt: Pod binds it (CENSUS-3), DoctrineFns.DoctrineFocus reads and writes it (PodRetargetAtOf, SetPodRetargetAt)");
            Assert.That(typeof(DoctrineVolley).GetField("Rank").FieldType, Is.EqualTo(typeof(double)),
                "DoctrineVolley.rank can now hold null: make the volley fresh in DoctrineFns.DoctrineHoldsFire (doctrine.js:713)");
        }

        /// <summary>
        /// The order's keys CommandFns.Orders.cs once read as absent are the census' (CENSUS-3's order fights): FinalOf, OffsetOf, EngageOf, LeashOf,
        /// ShootWithinOf read them, marchPlace (command.js:815) `base` and `anchor`, placeFor `places`; and an arm's order over the shot or the
        /// horse is one class with the side's (command.js giveOrder's one literal: shape-overrides MERGE), which CommandFns.CommandOf reads.
        /// </summary>
        [Test]
        public void TheOrderKeysAreTheCensusNow()
        {
            HashSet<string> keys = KeysOf(typeof(Command));
            Assert.That(keys, Does.Contain("kind"), "Command no longer binds the order's kind: point this test at the type that does");
            foreach (string key in new[] { "final", "offset", "base", "anchor", "places", "engage", "leash", "shootWithin" })
                Assert.That(keys, Does.Contain(key), "Command." + key + ": the census binds it (CENSUS-3), CommandFns.Orders.cs reads it");
            HashSet<string> arms = KeysOf(typeof(GroupCommand));
            foreach (string arm in new[] { "foot", "shot", "horse" })
            {
                Assert.That(arms, Does.Contain(arm), "GroupCommand." + arm + ": the census binds it (CENSUS-3), CommandFns.CommandOf reads it");
                Assert.That(typeof(GroupCommand).GetProperty(char.ToUpperInvariant(arm[0]) + arm.Substring(1)).PropertyType, Is.EqualTo(typeof(Command)),
                    "an arm's order is the side's kind, Command (shape-overrides MERGE)");
            }
        }

        // ---- the call ---------------------------------------------------------------------------------------------------------------------------

        private static object Invoke(World world, string fn, IReadOnlyList<DataNode> a)
        {
            switch (fn)
            {
                case "orderedFocus": return CommandFns.OrderedFocus(D, world, Man(world, a[1]), ManOrNull(world, a[2]));
                case "obeyOrder": return CommandFns.ObeyOrder(D, world, Man(world, a[1]), ManOrNull(world, a[2]), Style(a[3]), Num(a[4]));
                case "orderKeepsPlace": return CommandFns.OrderKeepsPlace(D, world, Man(world, a[1]));
                case "placeFor": return CommandFns.PlaceFor(D, world, Given(a[1]), Man(world, a[2]));
                case "goToPlace": CommandFns.GoToPlace(D, Man(world, a[0]), Vector(a[1]), ManOrNull(world, a[2])); return Undefined;
                case "shootFromPlace":
                    CommandFns.ShootFromPlace(D, world, Man(world, a[1]), Man(world, a[2]), Style(a[3]), a.Count > 4 && !IsUndefined(a[4]) ? Num(a[4]) : double.PositiveInfinity);
                    return Undefined;
                case "doctrineFocus": return DoctrineFns.DoctrineFocus(D, world, Man(world, a[1]), ManOrNull(world, a[2]), FocusOptions(a.Count > 3 ? a[3] : null));
                case "doctrineMove": return DoctrineFns.DoctrineMove(D, world, Man(world, a[1]), ManOrNull(world, a[2]));
                case "doctrineHoldsFire": return DoctrineFns.DoctrineHoldsFire(D, world, Man(world, a[1]), ManOrNull(world, a[2]));
                case "fileBehindPikes": return DoctrineFns.FileBehindPikes(D, world, Man(world, a[1]), ManOrNull(world, a[2]));
                case "unhorsedMove": return DoctrineFns.UnhorsedMove(D, world, Man(world, a[1]), Man(world, a[2]));
                case "lineMove": return DoctrineFns.LineMove(D, world, Man(world, a[1]), ManOrNull(world, a[2]));
                case "betaFallsBack": return DoctrineFns.BetaFallsBack(D, world, Man(world, a[1]), Man(world, a[2]), world.Fighters[a[3]["pod"].Int()].Pod);
                case "doctrineKeepsPlace": return DoctrineFns.DoctrineKeepsPlace(D, world, Man(world, a[1]));
                default: throw new InvalidOperationException("ai-orders golden: no call " + fn);
            }
        }

        /// <summary>
        /// doctrineFocus' options as decide passes them, `{ fouled: laneFouled }` (ai.js:4191, the ranged block: C8m's, not on this base): a
        /// delegate that stops there.
        /// </summary>
        private static DoctrineFocusOptions FocusOptions(DataNode node)
        {
            if (node == null || IsUndefined(node)) return null;
            var options = new DoctrineFocusOptions();
            foreach (DataNode pair in node["opts"].Items)
            {
                if (pair[0].Text() != "fouled") throw new InvalidOperationException("doctrineFocus' options have a key " + pair[0].Text());
                if (pair[1]["fn"].Text() != "laneFouled") throw new InvalidOperationException("doctrineFocus' fouled is " + pair[1]["fn"].Text());
                options.Fouled = (inWorld, fighter, opponent) => throw new NotPortedException("ai.js:4191 laneFouled (ranged)");
            }
            return options;
        }

        private static readonly object Undefined = new object();

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static Fighter Man(World world, DataNode node) => world.Fighters[node["f"].Int()];

        private static Fighter ManOrNull(World world, DataNode node) => node.IsNull || IsUndefined(node) ? null : Man(world, node);

        private static double Num(DataNode node) => SimFiles.Double(node);

        private static double[] Vector(DataNode node)
        {
            var vector = new double[node.Items.Count];
            for (int i = 0; i < vector.Length; i++) vector[i] = Num(node.Items[i]);
            return vector;
        }

        /// <summary>
        /// The order placeFor is given, as the golden copies it (`{plain: {o: [[key, value]...]}}`, world.commands' entry): the census's seven
        /// keys; any other is a key no census type holds.
        /// </summary>
        private static OrderGiven Given(DataNode node)
        {
            var given = new OrderGiven();
            foreach (DataNode pair in node["plain"]["o"].Items)
            {
                DataNode value = pair[1];
                switch (pair[0].Text())
                {
                    case "kind": given.Kind = value.Text(); break;
                    case "by": given.By = Num(value); break;
                    case "at": given.At = Vector(value); break;
                    case "dir": given.Dir = Vector(value); break;
                    case "since": given.Since = Num(value); break;
                    case "serial": given.Serial = Num(value); break;
                    case "group": given.Group = value.Text(); break;
                    case "final": given.Final = value.IsNull || IsUndefined(value) ? (bool?)null : value.Bool(); break;
                    case "offset": given.Offset = value.IsNull || IsUndefined(value) ? null : Vector(value); break;
                    case "anchor": given.Anchor = value.IsNull || IsUndefined(value) ? null : Vector(value); break;
                    case "base": given.Base = Places(value); break;
                    case "places": given.Places = Places(value); break;
                    case "engage": given.Engage = value.IsNull || IsUndefined(value) ? (double?)null : Num(value); break;
                    case "leash": given.Leash = value.IsNull || IsUndefined(value) ? (double?)null : Num(value); break;
                    case "shootWithin": given.ShootWithin = value.IsNull || IsUndefined(value) ? (double?)null : Num(value); break;
                    default: throw new NotPortedException("ai-orders golden: the order holds " + pair[0].Text() + ", a key OrderGiven does not read");
                }
            }
            return given;
        }

        /// <summary>An order's `base` or `places` (`{ id: [x, z] }`, the golden's `{o: [[key, value], ...]}`).</summary>
        private static OrderedMap<string, double[]> Places(DataNode node)
        {
            if (node.IsNull || IsUndefined(node)) return null;
            var places = new OrderedMap<string, double[]>();
            foreach (DataNode pair in node["o"].Items) places[pair[0].Text()] = Vector(pair[1]);
            return places;
        }

        /// <summary>A STYLES entry by its tag `{style: key}`.</summary>
        private static StyleSpec Style(DataNode node)
        {
            if (!node.IsObject || !node.Has("style")) throw new InvalidOperationException("ai-orders golden: a style that is no STYLES entry");
            return T.Moves.Styles[node["style"].Text()];
        }

        // ---- the result, matched as the golden encodes it ------------------------------------------------------------------------------------

        private static void Match(DataNode want, object have, string path, List<string> differences)
        {
            if (IsUndefined(want))
            {
                if (!ReferenceEquals(have, Undefined)) differences.Add(path + ": undefined, not " + have);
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
            if (want.IsString && F64.IsMatch(want.Text()))
            {
                if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want))
                    differences.Add(path + ": " + want.Text() + ", not " + have);
                return;
            }
            if (want.IsString)
            {
                if (!(have is string s) || s != want.Text()) differences.Add(path + ": '" + want.Text() + "', not " + (have ?? "null"));
                return;
            }
            if (want.IsObject && want.Has("f"))
            {
                if (!(have is Fighter man) || man.Id != want["f"].Int()) differences.Add(path + ": man " + want["f"].Int() + ", not " + (have is Fighter other ? "man " + other.Id : have ?? "null"));
                return;
            }
            if (want.IsArray)
            {
                if (!(have is double[] numbers) || numbers.Length != want.Count)
                {
                    differences.Add(path + ": an array of " + want.Count + ", not " + (have ?? "null"));
                    return;
                }
                for (int i = 0; i < numbers.Length; i++) Match(want[i], numbers[i], path + "[" + i + "]", differences);
                return;
            }
            differences.Add(path + ": a result this test does not read (" + want + ")");
        }
    }
}
