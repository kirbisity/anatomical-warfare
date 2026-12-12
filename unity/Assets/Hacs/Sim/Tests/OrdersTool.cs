using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5s: tools/orders.js at 515af919, the helpers command.test.js takes from it (orderBattle, runOrders, towardEnemy), over C#'s own
    /// level worlds: scenarios.js:2786 scenarioWorld (battleOf, the cast at the seed, createWorld with the level's floor, rules, formation,
    /// scene and climate), made by the C# from the content (Scenarios, WorldContent) as LevelWorld0Tests makes a level's.
    /// </summary>
    internal static class OrdersTool
    {
        internal static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        internal static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly Lazy<Scenarios> Made = new Lazy<Scenarios>(() =>
            new Scenarios(T, new CastMakers(T, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(T, ArmyThemesTables.Load())));

        /// <summary>The content's levels (scenarios.js), made once: a level's cast is drawn from the seeded stream handed it.</summary>
        internal static Scenarios Levels => Made.Value;

        /// <summary>orders.js at: where a man stands on the floor, [x, z].</summary>
        internal static double[] At(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        internal static double Apart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        /// <summary>orders.js mean: the sum in order over at least one.</summary>
        internal static double Mean(IEnumerable<double> values)
        {
            double sum = 0;
            int count = 0;
            foreach (double value in values) // js-for-of (reduce)
            {
                sum = sum + value;
                count++;
            }
            return sum / Js.Max(1, count);
        }

        /// <summary>
        /// <paramref name="make"/>'s world, or the case skipped (Assert.Ignore) with the content it waits on: a level's cast or a place's lie
        /// the C# content does not hold yet throws NotPorted while the world is made, before anything the case proves runs.
        /// </summary>
        internal static World MadeOrWaits(Func<World> make)
        {
            try
            {
                return make();
            }
            catch (NotPortedException missing)
            {
                Assert.Ignore("waits on the content: " + missing.Message);
                return null;
            }
        }

        /// <summary>scenarios.js:2786 scenarioWorld(key, seed): the level's battle as battleOf makes it, its sides cast at the seed.</summary>
        internal static World ScenarioWorld(string key, int seed = 1) => MadeOrWaits(() => LevelWorld(key, seed));

        private static World LevelWorld(string key, int seed)
        {
            ScenarioLevel scenario = Levels.BattleOf(key);
            if (scenario.Cast == null) throw new ArgumentException("scenarioWorld of a level with no cast (scenarioFighters) is not a level command.test.js fights: " + key);
            CastSides cast = scenario.Cast(Rng.Seeded(seed));
            var entries = new List<BoutEntry>();
            foreach (string corner in cast.Corners) // js-for-of (Object.entries(cast))
                foreach (BodyInputs inputs in cast[corner]) entries.Add(new BoutEntry { Inputs = inputs, Corner = corner }); // js-for-of (flatMap)
            var level = new SimSetup.ScenarioBoutLevel(scenario, Levels);
            var call = new WorldCall { Entries = entries, Seed = seed, Arena = level.Arena, Rules = level.Rules, Formation = level.Formation, Place = scenario.Scene, Climate = level.Climate };
            return SimWorld.CreateWorld(T, call, WorldContent.Load(T));
        }

        /// <summary>orders.js orderBattle(level, seed): the level's battle, the player its red side's lead (as main.js plays it), and his men.</summary>
        internal static (World World, Fighter Player, List<Fighter> Men) OrderBattle(string level, int seed = 1)
        {
            World world = ScenarioWorld(level, seed);
            Fighter player = world.Fighters.Find(fighter => fighter.Corner == "red");
            List<Fighter> men = world.Fighters.FindAll(fighter => fighter.Corner == "red" && !ReferenceEquals(fighter, player));
            return (world, player, men);
        }

        /// <summary>
        /// orders.js runOrders(world, player, seconds): run with the player standing where he is (not thought for), `seconds` long; `tick`, if
        /// given, is called at the end of each tick's callback (RallyWalkGoldenTests' recording).
        /// </summary>
        internal static void RunOrders(World world, Fighter player, double seconds, Action<World> tick = null)
        {
            var players = new OrderedSet<double> { player.Id };
            Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, players);
                player.Move = 0;
                player.Strafe = 0;
                tick?.Invoke(current);
            });
        }

        /// <summary>orders.js towardEnemy(world, player): the way from the player to the middle of the enemy.</summary>
        internal static double[] TowardEnemy(World world, Fighter player)
        {
            List<Fighter> enemies = world.Fighters.FindAll(fighter => fighter.Corner != player.Corner);
            double[] middle = { Mean(enemies.ConvertAll(fighter => At(fighter)[0])), Mean(enemies.ConvertAll(fighter => At(fighter)[1])) };
            double length = Apart(middle, At(player));
            if (length == 0 || double.IsNaN(length)) length = 1;
            return new[] { (middle[0] - At(player)[0]) / length, (middle[1] - At(player)[1]) / length };
        }

        // ---- test/command.test.js's own helpers (legion, walkPlayer), shared by CommandSourceTests and RallyWalkGoldenTests -------------------

        /// <summary>
        /// `SCENARIOS[key]`, the level as the module holds it (Scenarios' Source), not battleOf's: legion()'s arena and formation are the
        /// module's own (the legion's: halfX 26, red's front 14), where battleOf draws the sides apart (halfX 59.5, front 31.5).
        /// </summary>
        internal static ScenarioLevel SourceLevel(string key)
        {
            LevelPlain source = Levels.BattleOf(key).Source;
            return new ScenarioLevel { Key = key, Data = source, Source = source };
        }

        /// <summary>command.test.js:16 legion(count, seed): Rome against Han, `count` a side (the player the legion's lead), quicker than the level's thirty-five.</summary>
        internal static (World World, Fighter Player, List<Fighter> Men) Legion(int count = 12, int seed = 3)
        {
            CastSides sides = Levels.LegionSidesOf(Rng.Seeded(seed), count);
            ScenarioLevel level = SourceLevel("legion");
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in sides["red"]) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" }); // js-for-of (map)
            foreach (BodyInputs inputs in sides["blue"]) entries.Add(new WorldEntry { Inputs = inputs, Corner = "blue" }); // js-for-of (map)
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = Levels.ArenaOf(level),
                Formation = Hacs.Content.LevelWorld.FormationOf(level.Formation, "legion")?.Orders,
            }));
            Fighter player = world.Fighters.Find(fighter => fighter.Corner == "red");
            return (world, player, world.Fighters.FindAll(fighter => fighter.Corner == "red" && !ReferenceEquals(fighter, player)));
        }

        /// <summary>
        /// command.test.js:44 walkPlayer(world, player, yaw, seconds): run with the player walking the way `yaw` faces (not thought for),
        /// `seconds` long; `tick`, if given, is called at the end of each tick's callback (RallyWalkGoldenTests' recording).
        /// </summary>
        internal static void WalkPlayer(World world, Fighter player, double yaw, double seconds, Action<World> tick = null)
        {
            var players = new OrderedSet<double> { player.Id };
            Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, players);
                player.Yaw = yaw;
                player.Move = 1;
                player.Strafe = 0;
                player.Running = false;
                tick?.Invoke(current);
            });
        }
    }
}
