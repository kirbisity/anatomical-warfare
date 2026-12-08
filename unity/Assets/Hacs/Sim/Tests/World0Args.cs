// A createWorld call made again from its recorded arguments (slice C7.1's files: unity/Tools~/probe/world0.mjs, written by probes-c7-1.mjs and,
// for a replay fight, by unity/Tools~/live/orc.mjs): `args-k.json` (the plain arguments), `argsrec-k.json` (the objects among them, and the
// process' engine state and identity memos as createWorld was entered, as a probe record), `lie-k.json` (the place's content, where a place
// is named). World0ParityTests compares the world with the JS's (`world0-k.json`); A12 (Tests/Orc/OrcFights.cs) runs the fight from it.
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    public static class World0Args
    {
        /// <summary>
        /// createWorld call <paramref name="call"/> of the files in <paramref name="dir"/>, made again by Sim.CreateWorld; <paramref name="codec"/>
        /// is the codec that loaded its arguments (it knows the tables' objects among them), the one to save the world with.
        /// </summary>
        public static World Make(Tables T, string dir, int call, out SnapshotCodec codec)
        {
            DataNode args = Data.Parse(File.ReadAllText(Path.Combine(dir, "args-" + call + ".json")), "args-" + call + ".json")["tables"];
            codec = new SnapshotCodec(T);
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
            return Engine.Sim.CreateWorld(T, entries, options);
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
        public static PlaceLie LieOf(DataNode n)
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
    }
}
