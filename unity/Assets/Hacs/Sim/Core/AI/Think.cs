// The think's wiring (src/ai.js:896 thinkAll, :963 thinkEach, :988 thinkEachMan; slice C8b part 1): the source's order of calls, as far as
// the ported functions reach. Each step that needs a function or a type not yet merged throws NotPortedException naming the source line
// and the slice it waits for (no stand-ins): today thinkEachMan runs keepGenerals (C8b part 4), keepLeaders, keepSides and springAmbush
// (part 5) and stops at keepShock. seeingField runs the think
// inside the crowd grid since C8b part 2 (World is an ICrowdWorld since TA6). The ported steps between are called as the source calls them.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static class Think
    {
        private static NotPortedException Waits(string what) => new NotPortedException(what);

        /// <summary>ai.js:896 thinkAll: every man not played thinks, the field seen as it is now (seeingField).</summary>
        public static void ThinkAll(AiData d, World world, double dt, OrderedSet<double> playerIds = null)
        {
            if (playerIds == null) playerIds = new OrderedSet<double>();
            SeeingField(d, world, () => ThinkEach(d, world, dt, playerIds));
        }

        /// <summary>
        /// ai.js:911 seeingField: the think's world and corners, its two floor grids (AI.standing group + groupFade, and sight), then `think`
        /// inside crowdgrid.js withCrowdGrid('think') (C8b part 2: World is an ICrowdWorld since TA6).
        /// </summary>
        public static void SeeingField(AiData d, World world, System.Action think)
        {
            AiState state = world.Engine.Ai;
            try
            {
                state.FieldSeen = world;
                var corners = new List<string>();
                var seen = new OrderedSet<string>();
                for (int i = 0; i < world.Fighters.Count; i++) if (seen.Add(world.Fighters[i].Corner)) corners.Add(world.Fighters[i].Corner);
                state.FieldCorners = corners;
                var standing = d.Ai.Ai.Standing;
                if (state.NearGrid == null) state.NearGrid = Timers.NewFloorGrid();
                if (state.SightGrid == null) state.SightGrid = Timers.NewFloorGrid();
                Timers.FillGrid(state.NearGrid, world.Fighters, standing.Group + standing.GroupFade);
                Timers.FillGrid(state.SightGrid, world.Fighters, standing.Sight);
                // And the crowd grid (crowdgrid.js) for the looks along a line and round a point: teamSpacing, shotFouled, finishTarget.
                CrowdGridFns.WithCrowdGrid("think", world, think);
            }
            finally
            {
                state.FieldSeen = null;
            }
        }

        /// <summary>ai.js:963 thinkEach: the fear map of a table duel (keepFearMap over strengthNow and inFight), then every man.</summary>
        public static void ThinkEach(AiData d, World world, double dt, OrderedSet<double> playerIds)
        {
            AiState state = world.Engine.Ai;
            try
            {
                if (TableDuelFns.TableOn(world) && world.Tables.Config.TableDuel.FearMap)
                    throw Waits("ai.js:966 keepFearMap(world, AI.standing, strengthNow, inFight): ai.js:3103 strengthNow and physics.js inFight (C7.1)");
                state.FieldMap = null;
                ThinkEachMan(d, world, dt, playerIds);
            }
            finally
            {
                state.Headcount = null;
                state.FieldMap = null;
            }
        }

        /// <summary>ai.js:988 thinkEachMan: the sides' business first, in the source's order, then each man's think on his slot.</summary>
        public static void ThinkEachMan(AiData d, World world, double dt, OrderedSet<double> playerIds)
        {
            // (C8b part 4: keepGenerals, world.battleMode and world.commanders read as absent, D19.)
            AiFns.KeepGenerals(d, world, playerIds);
            // (C8b part 5: keepLeaders, keepSides, springAmbush; dropWeapon and shedStandard throw where a fallen leader holds the standard.)
            AiFns.KeepLeaders(d, world);
            AiFns.KeepSides(d, world);
            AiFns.SpringAmbush(d, world);
            throw Waits("ai.js:993 keepShock (ai.js:3638 recoilFrom, :3605 shakeComrades with physics/suppression.js; census inputs.relentless),"
                + " keepBraces :994 (physics/setpoint.js; census fighter.mayTarget), moveFormations :995 (formation.js), moveWings :996 (census"
                + " world.groupCommands), keepOrders :997 (command.js: census world.commands), keepDoctrine :998 (armycost.js kitLevel: C9a),"
                + " fightTier :999, perceptionOf :1000, countHeads :1001, keptInFull :1007 (tableduel.js), and each man's think :1014-1059"
                + " (ai.js:4543 think: C7.1, C7.3b)");
        }

        /// <summary>
        /// ai.js:1040-1059, one man's turn once his think is due, as far as it is ported: his owed time (owedBeforeSlot) and his slot
        /// (thinkSlot), then his think, which waits (ai.js:4543 think: C7.1, C7.3b). Returns false when his turn is not yet come.
        /// </summary>
        public static bool ThinkOnSlot(World world, Fighter fighter, double every, double dt)
        {
            fighter.AiOwed = (fighter.AiOwed ?? AiFns.OwedBeforeSlot(world, fighter, every, dt)) + dt;
            if (!AiFns.ThinkSlot(world, fighter, every, dt) && fighter.AiOwed < every - 1e-9) return false;
            throw Waits("ai.js:1054 think(world, fighter, fighter.aiOwed) (ai.js:4543: C7.1, C7.3b), keepPlace :1055 (C7.1), joinTable :1056 (C7.5e)");
        }
    }
}
