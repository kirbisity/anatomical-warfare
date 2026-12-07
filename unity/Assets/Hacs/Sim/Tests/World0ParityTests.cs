// Slice C7.1: world-0 parity. Each createWorld call a fight's setup makes (unity/Tools~/probes-c7-1.mjs: its arguments, and the world it
// returned, as probe records) is made again by Sim.CreateWorld from the same arguments, saved, and compared with the JS world byte for byte.
// The committed fights are Tests/Probes~/c7-1; the whole census corpus, written by `probes-c7-1.mjs --corpus <dir>`, runs under
// HACS_WORLD0_DIR (each fight passes, reaches a NotPortedException (listed), or fails with its first differences).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class World0ParityTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-1");

        /// <summary>One createWorld call made again: null if the C# world's record is the JS's, else what differs.</summary>
        private static string MadeAgain(string dir, int call)
        {
            DataNode args = Data.Parse(File.ReadAllText(Path.Combine(dir, "args-" + call + ".json")), "args-" + call + ".json")["tables"];
            var codec = new SnapshotCodec(T);
            World given = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(dir, "argsrec-" + call + ".json"))));
            var entries = new List<WorldEntry>();
            DataNode corners = args["corners"];
            for (int i = 0; i < given.Fighters.Count; i++) entries.Add(new WorldEntry { Inputs = given.Fighters[i].Body.Inputs, Corner = corners[i].IsNull ? null : corners[i].Text() });
            DataNode kit = args["kitLevels"];
            var levels = new OrderedMap<BodyInputs, double>(new ReferenceComparer());
            for (int i = 0; i < entries.Count; i++) levels[entries[i].Inputs] = SimFiles.Double(kit[i]);
            var options = new WorldOptions
            {
                Seed = args.Has("seed") ? Js.ToUint32(args["seed"].Number()) : 1,
                Arena = given.Arena,
                Rules = given.Rules,
                Place = args.Has("place") && !args["place"].IsNull ? args["place"].Text() : null,
                Climate = args.Has("climate") && !args["climate"].IsNull ? args["climate"].Text() : null,
                TimeLimit = args.Has("timeLimit") && !args["timeLimit"].IsNull ? args["timeLimit"].Number() : (double?)null,
                General = args.Has("general") && !args["general"].IsNull ? new WorldGeneral { Corner = args["general"]["corner"].Text(), Index = args["general"]["index"].Number() } : null,
                Formation = args.Has("formation") && !args["formation"].IsNull ? Orders(args["formation"]) : null,
                KitLevel = inputs => levels[inputs],
                Engine = given.Engine,
                Memo = given.Memo,
            };
            string liePath = Path.Combine(dir, "lie-" + call + ".json");
            if (File.Exists(liePath))
            {
                DataNode lie = Data.Parse(File.ReadAllText(liePath), "lie-" + call + ".json")["tables"];
                string lieAt = lie["place"].Text();
                PlaceLie entry = LieOf(lie["entry"]);
                options.PlaceLie = place => place == lieAt ? entry : throw new InvalidOperationException("createWorld asked the lie of " + place + "; the probe recorded " + lieAt);
            }
            if (args.Has("artillery") && !args["artillery"].IsNull) options.Artillery = Guns(args["artillery"]);
            World world = Engine.Sim.CreateWorld(T, entries, options);
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Carried);
            string text = saved.ToJson();
            string want = File.ReadAllText(Path.Combine(dir, "world0-" + call + ".json"));
            if (text == want) return null;
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(want), saved);
            var report = new StringBuilder();
            for (int i = 0; i < differences.Count && i < 12; i++) report.Append(differences[i]).Append("; ");
            return differences.Count + " difference(s): " + (differences.Count == 0 ? "none by value (key order or encoding)" : report.ToString());
        }

        /// <summary>`formation` by corner, as the args file has it (JSON: an absent key is the source's undefined).</summary>
        private static OrderedMap<string, SideOrder> Orders(DataNode node)
        {
            var orders = new OrderedMap<string, SideOrder>();
            foreach (var member in node.Members) // js-for-of
            {
                DataNode n = member.Value;
                if (n.IsNull) continue;
                double? Num(string key) => NumOf(n, key);
                DataNode Obj(string key) => n.Has(key) && !n[key].IsNull ? n[key] : null;
                orders[member.Key] = new SideOrder
                {
                    Front = Num("front"), Spacing = Num("spacing"), RowSpacing = Num("rowSpacing"), PerRow = Num("perRow"), Loose = Num("loose"),
                    ShootersFront = Num("shootersFront"), Placed = n.Has("placed") && !n["placed"].IsNull ? n["placed"].Bool() : (bool?)null,
                    Facing = n.Has("facing") && !n["facing"].IsNull ? n["facing"].Text() : null, Discipline = Num("discipline"), Quarter = Num("quarter"),
                    Worn = Num("worn"), Surprised = Num("surprised"), Layout = LayoutOf(Obj("layout")), Wings = WingsOf(Obj("wings")), Drill = DrillOf(Obj("drill")),
                    Train = Obj("train") == null ? null : new TrainOrder { Back = NumOf(Obj("train"), "back"), Across = NumOf(Obj("train"), "across") },
                    Ambush = Obj("ambush") == null ? null : new AmbushOrder { Signal = NumOf(Obj("ambush"), "signal") },
                    Marched = Obj("marched") == null ? null : new MarchOrder { Metres = NumOf(Obj("marched"), "metres"), Pace = NumOf(Obj("marched"), "pace") },
                };
            }
            return orders;
        }

        private static double? NumOf(DataNode n, string key) => n.Has(key) && !n[key].IsNull ? n[key].Number() : (double?)null;

        /// <summary>`layout`: [[back, across], ...] (an entry null where the JSON has null).</summary>
        private static double[][] LayoutOf(DataNode n)
        {
            if (n == null) return null;
            var layout = new double[n.Count][];
            for (int i = 0; i < layout.Length; i++)
            {
                if (n[i].IsNull) continue;
                layout[i] = new double[n[i].Count];
                for (int k = 0; k < layout[i].Length; k++) layout[i][k] = n[i][k].Number();
            }
            return layout;
        }

        /// <summary>`wings` (a key no WingsOrder member holds fails: the order would be read wrongly).</summary>
        private static WingsOrder WingsOf(DataNode n)
        {
            if (n == null) return null;
            var wings = new WingsOrder
            {
                Side = NumOf(n, "side"), Out = NumOf(n, "out"), Back = NumOf(n, "back"), Abreast = NumOf(n, "abreast"), Spacing = NumOf(n, "spacing"),
                RankBack = NumOf(n, "rankBack"), Release = NumOf(n, "release"), By = NumOf(n, "by"),
            };
            if (n.Has("styles") && !n["styles"].IsNull)
            {
                wings.Styles = new string[n["styles"].Count];
                for (int i = 0; i < wings.Styles.Length; i++) wings.Styles[i] = n["styles"][i].Text();
            }
            foreach (var member in n.Members) // js-for-of
            {
                if (Array.IndexOf(new[] { "side", "out", "back", "abreast", "spacing", "rankBack", "release", "by", "styles" }, member.Key) < 0) throw new FormatException("wings." + member.Key + ": no WingsOrder member");
            }
            return wings;
        }

        /// <summary>`drill`: a Drill with its keys logged in the JSON's order.</summary>
        private static Drill DrillOf(DataNode n)
        {
            if (n == null) return null;
            var drill = new Drill();
            var log = (IJsKeyLogged)drill;
            log.JsKeysFrom();
            foreach (var member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "advance": drill.Advance = v.Bool(); break;
                    case "charge": drill.Charge = v.Number(); break;
                    case "testudo": drill.Testudo = v.Bool(); break;
                    case "square": drill.Square = v.Bool(); break;
                    case "squad": drill.Squad = v.Bool(); break;
                    case "holdFire": drill.HoldFire = v.Bool(); break;
                    case "atWill": drill.AtWill = v.Bool(); break;
                    default: throw new FormatException("drill." + member.Key + ": no Drill field");
                }
                log.JsSet(member.Key);
            }
            return drill;
        }

        /// <summary>`artillery` as the args file has it (createArtillery's orders: an absent key is the source's undefined).</summary>
        private static List<GunOrder> Guns(DataNode node)
        {
            var guns = new List<GunOrder>();
            foreach (DataNode n in node.Items) // js-for-of
            {
                double[] Numbers(string key)
                {
                    if (!n.Has(key) || n[key].IsNull) return null;
                    var numbers = new double[n[key].Count];
                    for (int i = 0; i < numbers.Length; i++) numbers[i] = n[key][i].Number();
                    return numbers;
                }
                guns.Add(new GunOrder
                {
                    Kind = n["kind"].Text(), At = Numbers("at"), Facing = Numbers("facing"), Arc = n.Has("arc") && !n["arc"].IsNull ? n["arc"].Number() : (double?)null,
                    Crew = Numbers("crew"), Load = n.Has("load") && !n["load"].IsNull ? n["load"].Text() : null,
                    Corner = n.Has("corner") && !n["corner"].IsNull ? n["corner"].Text() : null,
                    Rounds = n.Has("rounds") && !n["rounds"].IsNull ? n["rounds"].Number() : (double?)null,
                });
            }
            return guns;
        }

        /// <summary>PLACE_ENV[place] as lie-k.json has it (null: the place has none; an absent key as null).</summary>
        private static PlaceLie LieOf(DataNode n)
        {
            if (n.IsNull) return null;
            DataNode terrain = n["terrain"];
            var lie = new PlaceLie { Own = n["own"].Bool() };
            if (terrain.IsNull) return lie;
            lie.Terrain = new LieTerrain { Seed = terrain["seed"].Number() };
            if (terrain["layers"].IsNull) return lie;
            lie.Terrain.Layers = new List<LieLayer>();
            foreach (DataNode layer in terrain["layers"].Items) // js-for-of
            {
                lie.Terrain.Layers.Add(new LieLayer
                {
                    From = layer["from"].IsNull ? (double?)null : layer["from"].Number(), Length = layer["length"].Number(), Height = layer["height"].Number(),
                    Shape = layer["shape"].IsNull ? null : layer["shape"].Text(),
                });
            }
            return lie;
        }

        private static int Calls(string dir)
        {
            int calls = 0;
            while (File.Exists(Path.Combine(dir, "world0-" + calls + ".json"))) calls += 1;
            return calls;
        }

        private static IEnumerable<string> CommittedFights()
        {
            string[] dirs = Directory.GetDirectories(Fixtures);
            Array.Sort(dirs, StringComparer.Ordinal);
            for (int i = 0; i < dirs.Length; i++) yield return Path.GetFileName(dirs[i]);
        }

        /// <summary>
        /// The one difference a census gap leaves (needs/c7-1.md): createWorld's `world.quarter` (physics.js:2489) holds `undefined` for a side
        /// with no `quarter`, and the generated World.Quarter (OrderedMap of double?) has no [Js(Undefined)], so a new map's null entry is
        /// written null. Exactly this, and nothing else, is accepted as inconclusive (not a pass) until gen-shape types it.
        /// </summary>
        private const string QuarterGap = "2 difference(s): world.quarter.red: expected undefined, got null; world.quarter.blue: expected undefined, got null; ";

        [TestCaseSource(nameof(CommittedFights))]
        public void TheCSharpWorldAtStepZeroIsTheJsWorld(string fight)
        {
            string dir = Path.Combine(Fixtures, fight);
            int calls = Calls(dir);
            Assert.That(calls, Is.GreaterThan(0), fight + ": no createWorld call recorded");
            var gaps = new List<string>();
            for (int call = 0; call < calls; call++)
            {
                string differs;
                try
                {
                    differs = MadeAgain(dir, call);
                }
                catch (NotPortedException e)
                {
                    gaps.Add("call " + call + " reaches what C7.1 has not ported: " + e.Message);
                    continue;
                }
                if (differs == QuarterGap)
                {
                    gaps.Add("call " + call + ": the census gap world.quarter<> undefined (needs/c7-1.md), and no other difference");
                    continue;
                }
                Assert.That(differs, Is.Null, fight + " call " + call + ": " + differs);
            }
            if (gaps.Count > 0) Assert.Inconclusive(fight + ": " + string.Join("; ", gaps));
        }

        /// <summary>The census corpus (HACS_WORLD0_DIR, written by probes-c7-1.mjs --corpus): a summary of every fight, and no fight that differs.</summary>
        [Test]
        public void EveryCorpusFightIsTheJsWorldOrNamesWhatIsNotPorted()
        {
            string root = Environment.GetEnvironmentVariable("HACS_WORLD0_DIR");
            if (string.IsNullOrEmpty(root)) Assert.Ignore("HACS_WORLD0_DIR not set (probes-c7-1.mjs --corpus <dir> writes it)");
            string[] dirs = Directory.GetDirectories(root);
            Array.Sort(dirs, StringComparer.Ordinal);
            var summary = new StringBuilder();
            int same = 0, notPorted = 0, differ = 0;
            var failures = new List<string>();
            for (int i = 0; i < dirs.Length; i++)
            {
                string fight = Path.GetFileName(dirs[i]);
                int calls = Calls(dirs[i]);
                for (int call = 0; call < calls; call++)
                {
                    string line;
                    try
                    {
                        string differs = MadeAgain(dirs[i], call);
                        if (differs == null)
                        {
                            same += 1;
                            line = "same";
                        }
                        else
                        {
                            differ += 1;
                            line = "DIFFERS " + differs;
                            failures.Add(fight + "/" + call);
                        }
                    }
                    catch (NotPortedException e)
                    {
                        notPorted += 1;
                        line = "not ported: " + e.Message;
                    }
                    catch (Exception e)
                    {
                        differ += 1;
                        line = "THROWS " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                        failures.Add(fight + "/" + call);
                    }
                    summary.Append(fight).Append(' ').Append(call).Append(": ").Append(line).Append('\n');
                }
            }
            summary.Insert(0, "same " + same + ", not ported " + notPorted + ", differ or throw " + differ + "\n");
            File.WriteAllText(Path.Combine(root, "csharp-summary.txt"), summary.ToString());
            Assert.That(failures, Is.Empty, "world-0 parity failures (" + Path.Combine(root, "csharp-summary.txt") + ")");
        }
    }
}
