// A12 (W2c): the replay fights made by the C# from their world 0, and run whole to their verdict against the JS's dense recording.
//
// World 0. unity/Tools~/replay.mjs fights makes each fight with one createWorld call (duel-sengoku, duel-colosseum, duel-field: S.createWorld;
// 2v2: tools/simcases.js team; the staff smash: simcases.js duel) and no createSim: the C# makes it by Sim.CreateWorld from that call's
// recorded arguments (orc.mjs --dense writes them in <fight>/world0/, as probes-c7-1.mjs does: World0Args), then runs the set-up the fight
// has after it (the staff smash's, replay.mjs:162-171), so step 1's think starts from a world the C# made. The two flagship duels are made
// once more by C#'s own createSim (Game/FlagshipDuels.cs, Game/SimSetup.cs), as tools/livesim.mjs NAMED makes them.
//
// The whole fight (OrcWhole, the CLI's --whole on a dense corpus): world 0 compared with step 1's think.json at Carried (the JS's world as
// its first think finds it); then OrcChainRunner's legs from it (every step's two worldHashes, the records at each recorded step, compared
// whole, `engine.` included) and its run alone (the hashes only, never reloaded) to the last step; and there the verdict: world.over,
// world.verdict and boutWinner against the dense index's last line, the final worldHash with it.
//
// The CLI: `dotnet run -c Release --project unity/dotnet-sim/orc -- --whole --corpus <dense corpus> [--fight <name>] [--table <md>]`.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests.Orc
{
    public static class OrcFights
    {
        /// <summary>
        /// The men the driver's think leaves out (thinkAll's third argument). The replays think for every man but the staff smash's monk
        /// (unity/Tools~/replay.mjs:169 `S.thinkAll(current, dt, new Set([monk.id]))`, the monk being world.fighters[0]).
        /// </summary>
        public static OrderedSet<double> Still(string fight, World world)
        {
            var still = new OrderedSet<double>();
            if (fight == "staff") still.Add(world.Fighters[0].Id);
            return still;
        }

        /// <summary>
        /// A replay fight's world 0: createWorld call 0 of <paramref name="argsDir"/> made again (World0Args), then the fight's set-up
        /// (<see cref="SetUp"/>). <paramref name="codec"/> saves it.
        /// </summary>
        public static World Made(Tables tables, AiData ai, string fight, string argsDir, out SnapshotCodec codec)
        {
            World world = World0Args.Make(tables, argsDir, 0, out codec);
            SetUp(ai, fight, world);
            return world;
        }

        /// <summary>
        /// What a replay fight does to its world after createWorld, before the recorder is armed (replay.mjs fights): only the staff smash
        /// has a set-up (:162-171, tools/oracle.js:156-165 with gap 1.5 and the knight parrying): the monk and the knight placed 1.5 m apart,
        /// 0.3 s advanced with the think (the monk left out), the monk's cooldown 9, the smash thrown at the head.
        /// </summary>
        public static void SetUp(AiData ai, string fight, World world)
        {
            if (fight != "staff") return;
            Fighter monk = world.Fighters[0];
            Engine.Sim.PlaceFighter(world.Fighters[0], -0.75, 0);
            Engine.Sim.PlaceFighter(world.Fighters[1], 0.75, 0);
            Engine.Sim.Advance(world, 0.3, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(ai, current, dt, Still(fight, current)));
            monk.Cooldown = 9;
            IntentFns.ThrowPunch(world, monk, "staffSmash", "head");
        }

        /// <summary>
        /// A flagship duel by C#'s own createSim: FlagshipDuels.Named's setup (tools/livesim.mjs NAMED), SimSetup.CreateSim with the place's
        /// floor (PLACE_ARENAS), createWorld given the setup's call. Two things createWorld reads are content the core does not hold yet, and are
        /// handed in: the place's terrain (env/config.js PLACE_ENV[place], C9b: <paramref name="lie"/>, as lie-0.json records it), and the kit
        /// level a side's general is picked by (armycost.js kitLevel, C9a), which a side of one man does not need (sidegeneral.js:24: he is
        /// picked whatever it is), so a duel is made with none and anything else is refused. The engine state and the memos are fresh (a new
        /// process's).
        /// </summary>
        public static World Flagship(Tables tables, string fight, Func<string, PlaceLie> lie)
        {
            Func<string, string> read = name => SimFiles.Read("Data", name);
            var roster = new Roster(tables, RosterTables.Load(read));
            BoutSetup setup = FlagshipDuels.Named(roster, fight) ?? throw new ArgumentException("FlagshipDuels holds no " + fight);
            var places = new PlaceArenas(ArenaSizeTables.Load(read));
            return SimSetup.CreateSim(setup, places, call =>
            {
                int red = 0, blue = 0;
                var entries = new List<WorldEntry>();
                for (int i = 0; i < call.Entries.Count; i++)
                {
                    entries.Add(new WorldEntry { Inputs = call.Entries[i].Inputs, Corner = call.Entries[i].Corner });
                    if (call.Entries[i].Corner == "red") red += 1;
                    if (call.Entries[i].Corner == "blue") blue += 1;
                }
                if (red != 1 || blue != 1 || entries.Count != 2) throw new NotPortedException("armycost.js:253 kitLevel (C9a): a side of more than one man");
                if (call.Formation != null || call.General != null) throw new NotPortedException("createSim's formation or general for " + fight);
                return Engine.Sim.CreateWorld(tables, entries, new WorldOptions
                {
                    Seed = Js.ToUint32(call.Seed ?? 1),
                    Arena = call.Arena,
                    Rules = call.Rules,
                    Place = call.Place,
                    Climate = call.Climate,
                    KitLevel = inputs => double.NaN,
                    PlaceLie = lie,
                });
            });
        }
    }

    /// <summary>One fight run whole from C#'s world 0: what <see cref="OrcWhole"/> found.</summary>
    public sealed class OrcWholeFight
    {
        public string Fight;
        /// <summary>How world 0 was made: `args` (Sim.CreateWorld of the recorded call, the set-up in C#) or `createSim` (FlagshipDuels).</summary>
        public string Made;
        /// <summary>World 0 against step 1's think.json at Carried: the differences (none: equal), or why it could not be made.</summary>
        public readonly List<SnapshotDifference> World0 = new List<SnapshotDifference>();
        public string World0Failed;
        /// <summary>createSim's world 0: the differences told apart (under `memo.`, world.largeBattle, the rest, which <see cref="World0"/> lists).</summary>
        public string World0Said;
        /// <summary>The legs from world 0 (args only), and the last step every leg from it to there was equal (0: none).</summary>
        public List<OrcChainLeg> Legs = new List<OrcChainLeg>();
        public int Chain;
        /// <summary>The fight alone from world 0, by its hashes only.</summary>
        public OrcChainAlone Alone;
        /// <summary>The verdict at the last step: null where equal, else what differs (or why it was not read).</summary>
        public string Verdict;
        public string VerdictSaid;
        public double Ms;
    }

    public static class OrcWhole
    {
        private static SnapshotDoc Read(string dir, string file) => SnapshotDoc.Parse(File.ReadAllText(Path.Combine(dir, file)));

        /// <summary>The dense index's last line: { over, verdict, winner } and its hash after the step.</summary>
        private static DataNode LastLine(string fightDir)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            IReadOnlyList<DataNode> lines = index["dense"].Items;
            return lines[lines.Count - 1];
        }

        /// <summary>World 0 against the JS's world as step 1's think finds it (step1/think.json), at Carried, exactly.</summary>
        public static List<SnapshotDifference> World0Differences(string fightDir, World world, SnapshotCodec codec, int limit = 16) =>
            new SnapshotDiff { Relative = 0 }.Compare(Read(fightDir, Path.Combine("step1", "think.json")), codec.SaveProbe(world, Lifetime.Carried), limit);

        /// <summary>
        /// The verdict at the fight's end: <paramref name="world"/>'s over, verdict (whether one is given) and boutWinner against the JS's
        /// (<paramref name="end"/>: the dense index's last line, or the rows' `end`); null where all three are equal, else what differs.
        /// </summary>
        public static string VerdictDiffers(World world, DataNode end, out string said)
        {
            bool over = world.Over;
            bool verdict = world.Verdict != null;
            string winner = Engine.Sim.BoutWinner(world);
            said = "over " + (over ? "true" : "false") + ", verdict " + (verdict ? "given" : "none") + ", winner " + (winner ?? "none");
            var differs = new List<string>();
            if (end["over"].Bool() != over) differs.Add("over: the JS's " + end["over"].Bool() + ", C#'s " + over);
            if (end["verdict"].Bool() != verdict) differs.Add("verdict: the JS's " + end["verdict"].Bool() + ", C#'s " + verdict);
            string want = end["winner"].IsNull ? null : end["winner"].Text();
            if (want != winner) differs.Add("winner: the JS's " + (want ?? "none") + ", C#'s " + (winner ?? "none"));
            return differs.Count == 0 ? null : string.Join("; ", differs);
        }

        /// <summary>
        /// One dense fight whole. <paramref name="made"/> `args`: world 0 by Sim.CreateWorld from <fight>/world0/ and the set-up, then compared,
        /// chained (the legs) and run alone; `createSim`: by FlagshipDuels, compared and run alone (its records hold the memos of another
        /// process: the legs are the args world's).
        /// </summary>
        public static OrcWholeFight Run(Tables tables, AiData ai, string fightDir, string made, Action<string> say = null)
        {
            var clock = Stopwatch.StartNew();
            string fight = Path.GetFileName(fightDir);
            var whole = new OrcWholeFight { Fight = fight, Made = made };
            var runner = new OrcChainRunner(tables, ai);
            Func<(World, SnapshotCodec)> make = () =>
            {
                if (made == "args")
                {
                    World w = OrcFights.Made(tables, ai, fight, Path.Combine(fightDir, "world0"), out SnapshotCodec c);
                    return (w, c);
                }
                string liePath = Path.Combine(fightDir, "world0", "lie-0.json");
                DataNode lie = Data.Parse(File.ReadAllText(liePath), "lie-0.json")["tables"];
                PlaceLie entry = World0Args.LieOf(lie["entry"]);
                string at = lie["place"].Text();
                World f = OrcFights.Flagship(tables, fight, place => place == at ? entry : throw new InvalidOperationException("createWorld asked the lie of " + place + "; lie-0.json holds " + at));
                return (f, new SnapshotCodec(tables));
            };
            World world;
            SnapshotCodec codec;
            try
            {
                (world, codec) = make();
            }
            catch (Exception e)
            {
                whole.World0Failed = e.GetType().Name + ": " + e.Message + " @ " + OrcRunner.SiteOf(e);
                whole.Ms = clock.Elapsed.TotalMilliseconds;
                return whole;
            }
            if (made == "args") whole.World0.AddRange(World0Differences(fightDir, world, codec));
            else
            {
                // (createSim's world against the replay's, which createWorld alone made in the recorder's process: createSim writes
                // world.largeBattle (sim.js:88), and the memos are a fresh C# process's, not those the JS process had warmed; every other
                // difference is listed)
                List<SnapshotDifference> all = World0Differences(fightDir, world, codec, 100000);
                int memo = 0, own = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Path.StartsWith("memo.", StringComparison.Ordinal) || all[i].Path.StartsWith("tables(memo.", StringComparison.Ordinal)) memo += 1;
                    else if (all[i].Path == "world.largeBattle") own += 1;
                    else if (whole.World0.Count < 16) whole.World0.Add(all[i]);
                }
                whole.World0Said = memo + " under memo. (a fresh process's memos and the tables they hold), " + own + " world.largeBattle (createSim's, sim.js:88), " + (all.Count - memo - own) + " other";
            }
            say?.Invoke("whole " + fight + " (" + made + ") world 0: " + (whole.World0Said != null ? whole.World0Said + (whole.World0.Count > 0 ? ", the first " + OrcChainRunner.Told(whole.World0[0]) : "") + "; " : "")
                + (whole.World0.Count == 0 ? "equal" : whole.World0.Count + " difference(s), the first " + OrcChainRunner.Told(whole.World0[0])));
            if (made == "args")
            {
                whole.Legs = runner.Run(fightDir, world, codec, leg => say?.Invoke(OrcChainRunner.Line(leg)));
                for (int i = 0; i < whole.Legs.Count && whole.Legs[i].Outcome == OrcOutcome.Equal && whole.Legs[i].FromFirst; i++) whole.Chain = whole.Legs[i].To;
                (world, codec) = make();
            }
            whole.Alone = runner.Alone(fightDir, world, codec);
            say?.Invoke(OrcChainRunner.Line(whole.Alone));
            DataNode end = LastLine(fightDir);
            if (whole.Alone.Outcome != OrcOutcome.Equal || whole.Alone.Ran != whole.Alone.Steps) whole.Verdict = "not read: the fight alone stopped at step " + whole.Alone.At.ToString(CultureInfo.InvariantCulture);
            else whole.Verdict = VerdictDiffers(whole.Alone.World, end, out whole.VerdictSaid);
            say?.Invoke("whole " + fight + " (" + made + ") verdict: " + (whole.Verdict == null ? "equal (" + whole.VerdictSaid + "; worldHash " + end["hash"].Items[1].Text() + ")" : whole.Verdict));
            whole.Ms = clock.Elapsed.TotalMilliseconds;
            return whole;
        }

        private static string Cell(string text)
        {
            if (text == null) return "";
            string one = text.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
            return one.Length > 300 ? one.Substring(0, 300) + "..." : one;
        }

        /// <summary>The table: per fight and way world 0 was made, world 0, the chain from it, the run alone and the verdict.</summary>
        public static string Table(string corpus, List<OrcWholeFight> fights)
        {
            var md = new StringBuilder();
            md.Append("# A12: each fight whole, from C#'s world 0 to its verdict\n\n");
            md.Append("Corpus: `").Append(corpus.Replace('\\', '/')).Append("` (`node unity/Tools~/live/orc.mjs --dense --out <dir>`). World 0 by `args`: Sim.CreateWorld of the fight's ")
                .Append("recorded createWorld call (<fight>/world0/), the staff smash's set-up after it in C# (placed, 0.3 s advanced with the think, cooldown 9, the smash thrown); by ")
                .Append("`createSim`: Game/FlagshipDuels.cs through Game/SimSetup.cs CreateSim (the place's terrain from lie-0.json and no kit level: content the core does not hold; ")
                .Append("fresh engine state and memos). `World 0`: against step 1's think.json at Carried, exactly. `Chain from world 0`: the last step every leg from world 0 to it is ")
                .Append("equal (each step's two worldHashes; at each recorded step, after the think at Carried and after:step:end at Relative 0, `engine.` included). `Alone`: from world 0 to ")
                .Append("the last step by worldHash only. `Verdict`: world.over, world.verdict and boutWinner at the last step against the dense index's. ")
                .Append("Made by `dotnet run -c Release --project unity/dotnet-sim/orc -- --whole --corpus <dir> --table <md>`.\n\n");
            md.Append("| Fight | World 0 by | World 0 | Chain from world 0 | Legs equal | Alone (hashes) | Verdict | ms |\n|---|---|---|---:|---:|---|---|---:|\n");
            var bad = new StringBuilder();
            for (int i = 0; i < fights.Count; i++)
            {
                OrcWholeFight f = fights[i];
                int equal = 0;
                for (int l = 0; l < f.Legs.Count; l++)
                {
                    if (f.Legs[l].Outcome == OrcOutcome.Equal) equal += 1;
                    else bad.Append("| ").Append(f.Fight).Append(" | ").Append(Cell(OrcChainRunner.Line(f.Legs[l]))).Append(" |\n");
                }
                string world0 = f.World0Failed != null ? "not made: " + f.World0Failed : (f.World0Said != null ? f.World0Said + "; " : "")
                    + (f.World0.Count == 0 ? (f.World0Said != null ? "the rest equal" : "equal") : f.World0.Count + (f.World0.Count >= 16 ? "+" : "") + " differ: " + OrcChainRunner.Told(f.World0[0]));
                string alone = f.Alone == null ? "" : f.Alone.Outcome == OrcOutcome.Equal ? "equal at every half, to " + f.Alone.Ran.ToString(CultureInfo.InvariantCulture)
                    : OrcChainRunner.Line(f.Alone);
                string verdict = f.Verdict == null ? "equal (" + f.VerdictSaid + ")" : f.Verdict;
                md.Append("| ").Append(f.Fight).Append(" | ").Append(f.Made).Append(" | ").Append(Cell(world0)).Append(" | ")
                    .Append(f.Made == "args" ? f.Chain.ToString(CultureInfo.InvariantCulture) : "-").Append(" | ")
                    .Append(f.Made == "args" ? equal.ToString(CultureInfo.InvariantCulture) + " of " + f.Legs.Count.ToString(CultureInfo.InvariantCulture) : "-").Append(" | ")
                    .Append(Cell(alone)).Append(" | ").Append(Cell(verdict)).Append(" | ").Append(f.Ms.ToString("0", CultureInfo.InvariantCulture)).Append(" |\n");
                if (f.World0.Count > 1)
                {
                    var rest = new StringBuilder();
                    for (int d = 0; d < f.World0.Count; d++) rest.Append(OrcChainRunner.Told(f.World0[d])).Append("; ");
                    bad.Append("| ").Append(f.Fight).Append(" world 0 (").Append(f.Made).Append(") | ").Append(Cell(rest.ToString())).Append(" |\n");
                }
            }
            if (bad.Length > 0) md.Append("\n## What is not equal\n\n| Fight | Leg or world 0 |\n|---|---|\n").Append(bad);
            return md.ToString();
        }

        /// <summary>The CLI's --whole mode (Program.cs hands it the arguments): each dense fight with its world0/ folder, by args; the flagship duels by createSim too.</summary>
        public static int Main(string corpus, string only, string table)
        {
            Tables tables = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            AiData ai = AiData.Load(name => SimFiles.Read("Data", name));
            var dirs = new List<string>(Directory.GetDirectories(corpus));
            dirs.Sort(StringComparer.Ordinal);
            var fights = new List<OrcWholeFight>();
            for (int i = 0; i < dirs.Count; i++)
            {
                string fight = Path.GetFileName(dirs[i]);
                if (only != null && fight != only) continue;
                if (!File.Exists(Path.Combine(dirs[i], "world0", "args-0.json"))) continue;
                fights.Add(Run(tables, ai, dirs[i], "args", Console.WriteLine));
                if (FlagshipDuels.Named(new Roster(tables, RosterTables.Load(name => SimFiles.Read("Data", name))), fight) != null) fights.Add(Run(tables, ai, dirs[i], "createSim", Console.WriteLine));
            }
            if (table != null) File.WriteAllText(table, Table(corpus, fights));
            return 0;
        }
    }
}
