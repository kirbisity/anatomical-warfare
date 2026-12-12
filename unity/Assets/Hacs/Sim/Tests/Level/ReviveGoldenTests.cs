// Slice B3-S against the JS on real calls (unity/Tools~/probes-b3-s.mjs -> Tests/Probes~/b3-s): physics.js reviveFighter, reclothe and
// joinWorld (refreshProps inside each) as the modes call them: the source's own test's call (overdraft), the shield option each way and a
// bare-headed reclothe on a fought duel, the Last Gate's wakes, a level's respawn, a loot's change of clothes and Battle Mode's guards. Each
// call is replayed on the probe record it was entered with (gzipped, by sha256): the record loads and saves back to its own bytes; the
// inputs load from their own record; the man and the options are the call's. Then the whole record after the call by value (RecordValues,
// the probe's `afterValue`): every object it touched, the revived man's keys in the JS's order included (reviveFighter's delete-then-assign,
// PLAN-B3 risk 4), and the stream's draws. Then which places share one object: the record's bytes (`after`) where the C# shares as the JS
// does; else its aliases (RecordValues.Aliases, the probe's `afterShared`), every one held but D16's named constants (NO_PROTECTION's
// bullet, NO_HELMET, GAITS: a body or horse made after a load holds the module's object, the loaded ones their copy) and the call's inputs'
// objects the JS run shares with its world (found by identity there: the inputs load from a record of their own, which cannot hold that).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class ReviveGoldenTests
    {
        private static readonly Tables T = HorsesFixture.T;

        internal static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b3-s");

        /// <summary>The probe's cases (probes-b3-s.mjs CASES), each a test.</summary>
        private static readonly string[] Cases = { "overdraft", "duel", "lastgate", "respawn", "loot", "guards" };

        /// <summary>
        /// The calls allowed to stop at a placeholder (another slice's code), by (case, call, function), with the placeholder's message whole.
        /// A call stopping where no entry names it fails; an entry whose call reaches no stop fails until it is taken out.
        /// </summary>
        private static readonly Dictionary<string, string> Stops = new Dictionary<string, string>();

        /// <summary>
        /// The calls whose record the codec cannot load, by (case, call, function), with its message whole (unity/Docs~/lead/needs/b3-s.md).
        /// After the respawn's first call the player's `body.inputs.outfit` is the checkpoint's `gear.inputs.outfit` (levelmode's respawn hands
        /// him the checkpoint's gear), one JS object the census types as two classes. A call failing to load where no entry names it fails;
        /// an entry whose record loads fails until it is taken out.
        /// </summary>
        private static readonly Dictionary<string, string> Unloadable = new Dictionary<string, string>
        {
            ["respawn call 1 reviveFighter"] = OutfitTwice,
            ["respawn call 2 reviveFighter"] = OutfitTwice,
        };

        private const string OutfitTwice = "snapshot: world.stage.level.checkpoint.gear.inputs.outfit: row 7 is a BodyOutfit here and a InputsOutfit where it was first met";

        internal static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>A record of a case by its sha256 (the file's name), checked to be that record.</summary>
        internal static string Record(string key, string id, string where)
        {
            string text;
            using (var file = File.OpenRead(Path.Combine(Dir, key, id + ".json.gz")))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                text = reader.ReadToEnd();
            Assert.That(Sha256(text), Is.EqualTo(id), where + ": the record is not the one its name says");
            return text;
        }

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");

        private static double[] Numbers(DataNode node)
        {
            var values = new double[node.Count];
            for (int i = 0; i < node.Count; i++) values[i] = SimFiles.Double(node[i]);
            return values;
        }

        /// <summary>The call's inputs: the one man's of the world its record holds (`{ fighters: [{ body: { inputs } }] }`).</summary>
        private static BodyInputs InputsOf(string key, DataNode call, string where) =>
            new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(Record(key, call["inputs"].Text(), where))).Fighters[0].Body.Inputs;

        /// <summary>reviveFighter's options as given: `at`, `yaw` (absent or undefined: his own), `shield` (absent or undefined: as styled).</summary>
        private static void ReviveCall(World world, Fighter fighter, BodyInputs inputs, DataNode o)
        {
            double? yaw = o.Has("yaw") && !IsUndefined(o["yaw"]) ? SimFiles.Double(o["yaw"]) : (double?)null;
            Revive.ShieldChoice shield = !o.Has("shield") || IsUndefined(o["shield"]) ? Revive.ShieldChoice.AsStyled
                : o["shield"].IsNull ? Revive.ShieldChoice.None : Revive.ShieldChoice.Of(o["shield"].Text());
            Revive.ReviveFighter(world, fighter, inputs, Numbers(o["at"]), yaw, shield);
        }

        [TestCaseSource(nameof(Cases))]
        [Timeout(1800000)]
        public void RealCalls(string key)
        {
            string indexPath = Path.Combine(Dir, key, "index.json");
            Assert.That(File.Exists(indexPath), Is.True, "no fixtures: run node unity/Tools~/probes-b3-s.mjs");
            DataNode calls = Data.Parse(File.ReadAllText(indexPath), key + "/index.json")["tables"]["calls"];
            Assert.That(calls.Count, Is.GreaterThan(0), key + ": no calls");
            var failures = new List<string>();
            var uncheckedCalls = new List<string>();
            var stopped = new HashSet<string>();
            var seen = new HashSet<string>();
            var unloaded = new HashSet<string>();
            int exact = 0;
            int byValue = 0;
            for (int i = 0; i < calls.Count; i++)
            {
                DataNode call = calls[i];
                string name = call["name"].Text();
                string id = key + " call " + i + " " + name;
                string where = id + " (step " + (call.Has("step") ? call["step"].Number().ToString(System.Globalization.CultureInfo.InvariantCulture) : "of world 0") + ")";
                seen.Add(id);
                string beforeId = call["before"].Text();
                string before = Record(key, beforeId, where);
                var codec = new SnapshotCodec(T);
                World world;
                try
                {
                    world = codec.LoadProbe(SnapshotDoc.Parse(before));
                }
                catch (FormatException e)
                {
                    if (Unloadable.TryGetValue(id, out string listed) && listed == e.Message)
                    {
                        uncheckedCalls.Add(id + " [unloadable: " + e.Message + "]");
                        unloaded.Add(id);
                    }
                    else failures.Add(where + ": its record does not load, and no entry of Unloadable names it so: " + e.Message);
                    continue;
                }
                Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(beforeId), where + ": the record does not round-trip as the JS wrote it");
                world = codec.LoadProbe(SnapshotDoc.Parse(before));
                BodyInputs inputs = InputsOf(key, call, where);
                try
                {
                    switch (name)
                    {
                        case "reviveFighter":
                            ReviveCall(world, world.Fighters[(int)call["fighter"].Number()], inputs, call["options"]);
                            break;
                        case "reclothe":
                            Revive.Reclothe(world, world.Fighters[(int)call["fighter"].Number()], inputs);
                            break;
                        case "joinWorld":
                        {
                            DataNode o = call["options"];
                            Fighter made = Revive.JoinWorld(world, inputs, o["corner"].Text(), Numbers(o["at"]), SimFiles.Double(o["yaw"]));
                            if (world.Fighters.IndexOf(made) != (int)call["result"].Number()) failures.Add(where + ": returned man " + world.Fighters.IndexOf(made) + ", the JS's " + call["result"].Number());
                            break;
                        }
                        default:
                            throw new InvalidOperationException(where + ": no replay for " + name);
                    }
                }
                catch (NotPortedException e)
                {
                    if (Stops.TryGetValue(id, out string listed) && listed == e.Message)
                    {
                        uncheckedCalls.Add(id + " [" + e.Message + "]");
                        stopped.Add(id);
                    }
                    else failures.Add(where + ": stops at a placeholder no entry of Stops names as so: " + e.Message);
                    continue;
                }
                string after = codec.SaveProbe(world, Lifetime.Step).ToJson();
                string dump = Environment.GetEnvironmentVariable("HACS_B3S_DUMP");
                var values = new RecordValues(after);
                if (values.Hash(0) != call["afterValue"].Text())
                {
                    failures.Add(where + ": the world after it is not the JS's by value");
                    if (!string.IsNullOrEmpty(dump))
                    {
                        Directory.CreateDirectory(dump);
                        File.WriteAllText(Path.Combine(dump, key + "-" + i + "-" + name + ".json"), after);
                    }
                    continue;
                }
                if (Sha256(after) == call["after"].Text())
                {
                    exact++;
                    continue;
                }
                // Not the JS's bytes: the same by value, so its sharing is what differs. Held to the JS's but for D16's named constants and
                // the call's inputs' objects the JS run shares with its world (RecordValues.Aliases).
                string man = "/o/world/o/fighters/a/" + (int)call[name == "joinWorld" ? "result" : "fighter"].Number() + "/o/body/o/inputs";
                var exempt = new List<string>();
                DataNode shared = call["inputsShared"];
                for (int k = 0; k < shared.Count; k++) exempt.Add(man + shared[k].Text());
                List<string> aliases = values.Aliases(exempt);
                if (Sha256(string.Join("\n", aliases)) != call["afterShared"].Text())
                {
                    failures.Add(where + ": the world after it is the JS's by value, but not its sharing (" + aliases.Count + " aliases, the JS's " + call["afterAliases"].Number() + ")");
                    if (!string.IsNullOrEmpty(dump))
                    {
                        Directory.CreateDirectory(dump);
                        File.WriteAllText(Path.Combine(dump, key + "-" + i + "-" + name + ".aliases.txt"), string.Join("\n", aliases));
                    }
                    continue;
                }
                byValue++;
            }
            foreach (KeyValuePair<string, string> entry in Stops) // js-for-of
            {
                if (!entry.Key.StartsWith(key + " ", StringComparison.Ordinal)) continue;
                if (!seen.Contains(entry.Key) || !stopped.Contains(entry.Key)) failures.Add(entry.Key + ": an entry of Stops whose call reaches no stop now: take it out");
            }
            foreach (KeyValuePair<string, string> entry in Unloadable) // js-for-of
            {
                if (!entry.Key.StartsWith(key + " ", StringComparison.Ordinal)) continue;
                if (!seen.Contains(entry.Key) || !unloaded.Contains(entry.Key)) failures.Add(entry.Key + ": an entry of Unloadable whose record loads now: take it out");
            }
            TestContext.WriteLine("b3-s " + key + ": " + calls.Count + " calls, " + exact + " exact by the whole record's bytes, " + byValue
                + " exact by value and by sharing but D16's and the inputs' (RecordValues.Aliases), " + uncheckedCalls.Count + " unchecked");
            for (int k = 0; k < failures.Count; k++) TestContext.WriteLine("b3-s MISMATCH " + failures[k]);
            Assert.That(failures, Is.Empty, failures.Count + " calls differ from the JS");
            if (uncheckedCalls.Count > 0) Assert.Inconclusive(uncheckedCalls.Count + " of " + calls.Count + " calls unchecked: " + string.Join("; ", uncheckedCalls));
        }
    }
}
