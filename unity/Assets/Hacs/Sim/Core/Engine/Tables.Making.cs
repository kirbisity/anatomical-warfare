// Slice C7.1: the tables making a man and his world read that no data file holds yet: handling.js HANDLING (armFighter :331, armOffHand :422),
// life.js LIFE (lifePhases :38) and env/lie.js ENV_LIE (envLieField :49), each the source's values (HandlingTable, LifeTable, EnvLieTable).
// Readonly, as every Tables member.
using Hacs.Sim.AI;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>handling.js HANDLING.</summary>
        public readonly HandlingTable Handling = new HandlingTable();

        /// <summary>formation.js's tables (DRILL, WINGS: createWorld's formUp and wings), as AiData holds them.</summary>
        public readonly FormationTables Formation;

        /// <summary>
        /// finisher.js's tables (FINISHER), as AiData holds them: the Tables' own, because a punch holds FINISHER.profile itself (finisher.js:759),
        /// which a snapshot lists at `finisher.js:FINISHER.profile` (SnapshotTables' module finisher.js) and the finisher's blow puts there.
        /// </summary>
        public readonly FinisherTables Finisher;

        /// <summary>life.js LIFE (what lifePhases reads).</summary>
        public readonly LifeTable Life = new LifeTable();

        /// <summary>
        /// crowdgrid.js CROWD_GRID (the world's looks round a man: ICrowdWorld.CrowdGridTable). Its fields are the ones a test or the oracle sets
        /// (`CROWD_GRID.enabled = false`), as the source's module object is.
        /// </summary>
        public readonly CrowdGridTable CrowdGrid = new CrowdGridTable();

        /// <summary>sidegeneral.js SIDE_GENERAL (createWorld's rearGeneral).</summary>
        public readonly SideGeneralTable SideGeneral = new SideGeneralTable();

        /// <summary>env/lie.js ENV_LIE (createWorld's arenaOnItsGround: an open-air place's lie).</summary>
        public readonly EnvLieTable EnvLie = new EnvLieTable();
    }
}
