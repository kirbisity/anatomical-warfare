// What physics.js createWorld reads of HACS's content by import (slice C9m), which the engine takes in its WorldOptions: env/config.js PLACE_ENV's
// lie of a place (arenaOnItsGround :2303 via env/lie.js envLieOf: WorldOptions.PlaceLie, Places/PlaceLieTables) and armycost.js kitLevel
// (raiseStandards via sidegeneral.js defaultGeneralIndex: WorldOptions.KitLevel, Cost/ArmyCost). The source's modules share one process's memos,
// so the kit level reads the memos of the world being made (WorldOptions.Memo): given ones, or a fresh set as createWorld would make.
using Hacs.Sim.Engine;

namespace Hacs.Content
{
    public sealed class WorldContent
    {
        /// <summary>PLACE_ENV's lie, by place.</summary>
        public readonly PlaceLieTables Lies;

        /// <summary>armycost.js over the run's tables.</summary>
        public readonly ArmyCost Cost;
        public readonly ArmyFlags Flags;
        public readonly HelmetHeights Helmets;
        /// <summary>WorldOptions.HeadPieceRoom for every world given its content from here on (a bench's and a test's switch: false is the skull's ball alone).</summary>
        public static bool HeadPieceRoom = true;

        public WorldContent(PlaceLieTables lies, ArmyCost cost)
        {
            Lies = lies;
            Cost = cost;
            Flags = ArmyFlags.Load();
            Helmets = HelmetHeights.Load();
        }

        /// <summary>HACS's: the generated lies and prices, over one run's tables.</summary>
        public static WorldContent Load(Tables t) => new WorldContent(PlaceLieTables.Load(), new ArmyCost(t, ArmyCostTables.Load()));

        /// <summary>
        /// <paramref name="options"/> given what createWorld reads of the content: PlaceLie, and KitLevel over the world's memos (options.Memo,
        /// set to a fresh set where it is null: what createWorld makes when given none). Returns the same object.
        /// </summary>
        public WorldOptions Given(WorldOptions options)
        {
            if (options.Memo == null) options.Memo = new MemoTables();
            MemoTables memo = options.Memo;
            options.PlaceLie = Lies.Of;
            options.KitLevel = inputs => Cost.KitLevel(memo, inputs);
            options.FlagKind = cloth => Flags.Of(cloth)?.Kind;
            options.HelmetHigh = Helmets.Of;
            options.HeadPieceRoom = HeadPieceRoom;
            return options;
        }
    }
}
