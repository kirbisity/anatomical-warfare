// Lane E-MODES: what the modes' tests read, made once a run as the source's modules load once a process: SetupsKit's content (factions, roster,
// scenarios, army costs, the custom battle), the AI and control tables, the places' floors, the rosters, the benches and the Random fight; and a
// bout's world as createSim makes it (SimSetup over SimWorld, Battle Mode's generals by SimGenerals).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Modes;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Tests
{
    internal static class ModesKit
    {
        private static SetupsKit.Kit K => SetupsKit.Get();

        internal static Tables T => K.T;
        internal static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        internal static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);
        internal static readonly PlaceArenas Places = new PlaceArenas(ArenaSizeTables.Load(name => SimFiles.Read("Data", name)));

        private static WorldContent _content;
        private static Rosters _rosters;
        private static Benches _benches;
        private static RandomFight _random;

        internal static WorldContent Content => _content ??= WorldContent.Load(T);
        internal static Rosters Rosters => _rosters ??= new Rosters(T, K.Cost, K.Roster, K.Custom, K.Factions);
        internal static Benches Benches => _benches ??= new Benches(Rosters, Places);
        internal static RandomFight Random => _random ??= new RandomFight(T, K.Cost, K.Roster);
        internal static CustomBattles Custom => K.Custom;
        internal static ArmyCost Cost => K.Cost;
        internal static MemoTables Memo => Rosters.Memo;

        /// <summary>
        /// sim.js:77 createSim(setup, level) over HACS's content (the level null: simLevel of a setup with no scenario); a custom battle's guards are
        /// the random armies' retainers (randomarmy.js guardRetainer, RandomArmy.GuardRetainer), as the game's host hands them.
        /// </summary>
        internal static World CreateSim(BoutSetup setup, IBoutLevel level = null) =>
            SimSetup.CreateSim(setup, level, Places, call => SimWorld.CreateWorld(T, call, Content), SimGenerals.Of(Ai, Content, K.Armies.GuardRetainer));

        /// <summary>sim.js:62 simLevel(setup) over the content: a custom battle's (or a set battle's) level.</summary>
        internal static IBoutLevel SimLevel(BoutSetup setup) => SimSetup.SimLevel(setup, K.Scenarios, K.Muster, K.Custom);
    }
}
