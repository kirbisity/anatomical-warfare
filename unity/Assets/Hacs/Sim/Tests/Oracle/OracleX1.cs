// ORACLE-2 (slice O2-4a): the x1 job set fought by the C#, line for line the JS's (unity/Tools~/oracle2/jobs-x1.mjs, fought by ledger.mjs
// --set x1). Its jobs file is unity/oracle2/x1-world0/index.json (`ledger.mjs --set x1 --world0`): the jobs in order, the roster men of its
// pairs, the oracle's wound words; and for each set piece its createWorld call: `args` (seed, artillery, corners, each man's kit level as its
// bits) and `rec`, the record file of the objects among the arguments (inputs, arena, rules, with the table objects listed), which the codec
// loads as World0Args loads a probe's argsrec. A pair is fought by OracleRunner.Fight as the 1,056's pairs are, from the roster; a set piece's
// world is that call made again, then its drive below (each one jobs-x1.mjs's CELLS drive, step for step), and its record is readBout from
// fighters[0]'s side against fighters[1].
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using ThinkFn = Hacs.Sim.Engine.Think;

namespace Hacs.Sim.Tests.Oracle
{
    /// <summary>What a set piece's drive is given (jobs-x1.mjs `ctx`): the watch armed on its world, and one `advance` of the source.</summary>
    public sealed class X1Context
    {
        /// <summary>ctx.begin(world): the world taken as the job's, its watch armed and world 0's hash taken.</summary>
        public Action<World> Begin;
        /// <summary>ctx.advance(seconds, think): `think` (or none) before each step, every step watched; false once a dense pass has its advance.</summary>
        public Func<double, ThinkFn, bool> Advance;
    }

    public static class OracleX1
    {
        /// <summary>unity/oracle2/x1-world0 beside the Unity project's Assets.</summary>
        public static string DefaultDir => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "oracle2", "x1-world0"));

        /// <summary>The x1 JS digest (ledger.mjs --set x1 --digest).</summary>
        public static string DefaultDigest => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "oracle2", "ledger-515af919-x1.digest.json"));

        /// <summary>The x1 jobs file as an OracleCorpus: its roster for the pairs, the wound words, the pairs' seconds, the jobs in order.</summary>
        public static OracleCorpus Load(string dir = null)
        {
            dir = dir ?? DefaultDir;
            string path = Path.Combine(dir, "index.json");
            var corpus = new OracleCorpus { Path = path, Root = Data.Parse(File.ReadAllText(path), "index.json") };
            DataNode c = corpus.Root["corpus"];
            corpus.PairSeconds = c["pairSeconds"].Number();
            foreach (KeyValuePair<string, DataNode> kind in c["woundKinds"].Members) // js-for-of
                corpus.WoundKinds.Add(new KeyValuePair<string, Regex>(kind.Key, new Regex(kind.Value.Text(), RegexOptions.ECMAScript)));
            IReadOnlyList<DataNode> jobs = corpus.Root["jobs"].Items;
            for (int i = 0; i < jobs.Count; i++)
            {
                DataNode n = jobs[i];
                DataNode j = n["job"];
                var job = new OracleJob { Index = i, Id = n["id"].Text(), Type = j["type"].Text(), Job = j, Seed = j["seed"].Number(), Hashes = new string[0] };
                if (job.Type == "pair")
                {
                    job.A = j["a"].Text();
                    job.B = j["b"].Text();
                }
                else if (job.Type == "x1")
                {
                    job.X1Args = n["args"];
                    job.X1Rec = Path.Combine(dir, n["rec"].Text());
                    job.X1Notes = n.Has("notes") ? n["notes"] : null;
                }
                else throw new FormatException(path + ": job " + job.Id + " of type " + job.Type);
                corpus.Jobs.Add(job);
            }
            return corpus;
        }

        /// <summary>
        /// The set piece's createWorld call made again (World0Args.Make's way, from the job's `args` and its record file): the record's
        /// inputs, arena and rules, the seed, the artillery, each man's kit level; a fresh engine and fresh memos (a fresh process's).
        /// </summary>
        public static World Make(Tables tables, OracleJob job)
        {
            DataNode args = job.X1Args;
            var codec = new SnapshotCodec(tables);
            World given = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(job.X1Rec)));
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
                KitLevel = inputs => levels[inputs],
            };
            if (args.Has("artillery") && !args["artillery"].IsNull) options.Artillery = Guns(args["artillery"]);
            foreach (string name in new[] { "place", "climate", "timeLimit", "general", "formation" })
                if (args.Has(name)) throw new NotSupportedException("x1 " + job.Id + ": createWorld's `" + name + "` is not read here (no x1 set piece gives it)");
            return Engine.Sim.CreateWorld(tables, entries, options);
        }

        /// <summary>`artillery` as the args hold it (World0Args.Guns's reading).</summary>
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

        // ---- the drives (jobs-x1.mjs CELLS, line for line) -----------------------------------------------------------------------------------

        private static readonly ThinkFn Still = (current, dt) => { };

        /// <summary>tools/oracle.js fightOut: whole seconds of thinkAll to `seconds` or a winner; false if a dense pass stopped it.</summary>
        private static bool FightOut(AiData ai, World world, X1Context ctx, double seconds)
        {
            for (int second = 0; second < seconds && string.IsNullOrEmpty(Engine.Sim.BoutWinner(world)); second += 1)
                if (!ctx.Advance(1, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(ai, current, dt))) return false;
            return true;
        }

        /// <summary>jobs-x1.mjs thinkOn: whole seconds of thinkAll, on past a winner.</summary>
        private static bool ThinkOn(AiData ai, X1Context ctx, double seconds)
        {
            for (int second = 0; second < seconds; second += 1)
                if (!ctx.Advance(1, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(ai, current, dt))) return false;
            return true;
        }

        /// <summary>jobs-x1.mjs onWorks: a man stood on the works' relief at (x, z).</summary>
        private static void OnWorks(World world, Fighter fighter, double x, double z) =>
            Fighters.PlaceOnFloor(fighter, x, z, FieldWorks.ReliefAt(FieldWorks.WorksOf(world.Memo, world.Arena), x, z), fighter.Yaw);

        /// <summary>The set piece's drive: false if a dense pass stopped it (the record is then not read).</summary>
        public static bool Drive(Tables tables, AiData ai, OracleJob job, X1Context ctx)
        {
            World world = Make(tables, job);
            switch (job.Cell)
            {
                case "kick/checked":
                {
                    Engine.Sim.PlaceFighter(world.Fighters[0], -0.45);
                    Engine.Sim.PlaceFighter(world.Fighters[1], 0.45);
                    ctx.Begin(world);
                    if (!ctx.Advance(0.6, null)) return false;
                    Fighter kicker = world.Fighters[0];
                    Fighter target = world.Fighters[1];
                    IntentFns.Perform(world, target, "check");
                    IntentFns.ThrowPunch(world, kicker, "lowKick", "legs");
                    return ctx.Advance(0.8, null);
                }
                case "kick/plate":
                {
                    Engine.Sim.PlaceFighter(world.Fighters[0], -0.45);
                    Engine.Sim.PlaceFighter(world.Fighters[1], 0.45);
                    ctx.Begin(world);
                    if (!ctx.Advance(0.6, null)) return false;
                    Fighter kicker = world.Fighters[0];
                    if (job.Seed % 2 == 1) IntentFns.ThrowPunch(world, kicker, "lowKick", "legs");
                    else IntentFns.ThrowPunch(world, kicker, "roundhouse", "body");
                    return ctx.Advance(0.8, null);
                }
                case "works/agincourt-pair":
                case "works/nagashino-pair":
                case "works/cerignola-ditch":
                {
                    bool cerignola = job.Cell == "works/cerignola-ditch";
                    OnWorks(world, world.Fighters[0], cerignola ? -0.5 : -8, 0);
                    OnWorks(world, world.Fighters[1], cerignola ? 4.5 : -6, 0);
                    ctx.Begin(world);
                    return FightOut(ai, world, ctx, 60);
                }
                case "works/agincourt-jump":
                case "works/cerignola-jump":
                case "works/nagashino-jump":
                {
                    Fighter me = world.Fighters[0];
                    me.Player = true;
                    double at = job.X1Notes["x"].Number();
                    OnWorks(world, me, at, 0);
                    OnWorks(world, world.Fighters[1], at > 0 ? at - 12 : at + 12, 6);
                    ctx.Begin(world);
                    if (!ctx.Advance(1.5, null)) return false;
                    Feet.StartJump(world, me);
                    return ctx.Advance(2.5, null);
                }
                case "knee/kits":
                    ctx.Begin(world);
                    return FightOut(ai, world, ctx, 60);
                case "riders/abreast":
                    ctx.Begin(world);
                    return ThinkOn(ai, ctx, 15);
                case "riders/knight-saladin":
                    ctx.Begin(world);
                    return ThinkOn(ai, ctx, 20);
                case "shot/footBow-footSpear":
                    Engine.Sim.PlaceFighter(world.Fighters[0], -10);
                    Engine.Sim.PlaceFighter(world.Fighters[1], 10);
                    ctx.Begin(world);
                    return FightOut(ai, world, ctx, 40);
                case "jump/knight":
                {
                    Fighter me = world.Fighters[0];
                    me.Player = true;
                    Engine.Sim.PlaceFighter(world.Fighters[1], 20, 0);
                    ctx.Begin(world);
                    if (!ctx.Advance(1.5, null)) return false;
                    Feet.StartJump(world, me);
                    return ctx.Advance(2.5, null);
                }
                case "mech/gun":
                    ctx.Begin(world);
                    return ThinkOn(ai, ctx, 10);
                case "mech/cannon":
                    Engine.Sim.PlaceFighter(world.Fighters[0], -13, 0);
                    for (int k = 0; k < 9; k += 1) Engine.Sim.PlaceFighter(world.Fighters[1 + k], 3, (k - 4) * 0.8);
                    ctx.Begin(world);
                    return ThinkOn(ai, ctx, 10);
                case "mech/torch":
                    ctx.Begin(world);
                    if (!ThinkOn(ai, ctx, 5)) return false;
                    Arms.DropOffWeapon(world, world.Fighters[0], "disarmed", new double[] { 0, 1, 1 });
                    return ThinkOn(ai, ctx, 5);
                case "mech/ladder":
                {
                    // (walls.wallWorks's `walk` is not among createWorld's arguments: the drive notes its first x, the index holds it)
                    double walk = job.X1Notes["walk"].Number();
                    OnWorks(world, world.Fighters[0], walk + 2, 6);
                    world.Fighters[0].Dormant = true;
                    for (int k = 0; k < 2; k += 1) OnWorks(world, world.Fighters[1 + k], -3 - 1.5 * k, 0.3 * k);
                    ctx.Begin(world);
                    ThinkFn toTheWall = (current, dt) =>
                    {
                        Fighter enemy = current.Fighters[0];
                        for (int m = 1; m < current.Fighters.Count; m++)
                        {
                            Fighter man = current.Fighters[m];
                            if (man.Climbing != null || (man.LadderPost != null && Ladders.RaiseLadder(current, man)) || Ladders.LadderApproach(current, man, enemy)) continue;
                            man.GoTo = new double[] { 4, 0, 0 };
                            man.Move = 1;
                        }
                    };
                    for (int second = 0; second < 15; second += 1) if (!ctx.Advance(1, toTheWall)) return false;
                    return true;
                }
                case "mech/flame-douse":
                {
                    Engine.Sim.PlaceFighter(world.Fighters[0], -3, 0);
                    Engine.Sim.PlaceFighter(world.Fighters[1], 3, 0);
                    world.Fighters[0].AimAt = world.Fighters[1].Id;
                    ctx.Begin(world);
                    Fighter shooter = world.Fighters[0];
                    if (!ctx.Advance(0.6, (current, dt) => Flame.FlamePulse(current, shooter, shooter.Weapon))) return false;
                    return ctx.Advance(3.4, null);
                }
                default: throw new ArgumentException("x1: no drive for " + job.Cell);
            }
        }
    }
}
