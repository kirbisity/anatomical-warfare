// The think's wiring (src/ai.js:896 thinkAll, :963 thinkEach, :988 thinkEachMan; slice C8b part 1): the source's order of calls, as far as
// the ported functions reach. Each step that needs a function or a type not yet merged throws NotPortedException naming the source line
// and the slice it waits for (no stand-ins): thinkEachMan runs the whole preamble (C8b parts 4 and 5, C8b6) and the loop to each man's
// think, whose decide (D1's AiFns.Decide.cs) waits on its callees' lanes (DecidePending.cs). seeingField runs the think
// inside the crowd grid since C8b part 2 (World is an ICrowdWorld since TA6). The ported steps between are called as the source calls them.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static class Think
    {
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
                // With the table on, the sides' strength over the field (fearmap.js), for the men the player does not perceive.
                Tables t = world.Tables;
                state.FieldMap = TableDuelFns.TableOn(world) && t.Config.TableDuel.FearMap
                    ? FearMapFns.KeepFearMap(d, world, d.Ai.Ai.Standing, fighter => AiFns.StrengthNow(d, t, fighter), IntentFns.InFight)
                    : null;
                ThinkEachMan(d, world, dt, playerIds);
            }
            finally
            {
                state.Headcount = null;
                state.FieldMap = null;
            }
        }

        /// <summary>
        /// ai.js:988 thinkEachMan: the sides' business first, in the source's order (keepGenerals to keepDoctrine), then each man not played on
        /// his beat: the skips (dormant, grey, driven, hidden, unaware, broken open), whether the player perceives him, the table's hold on him,
        /// his beat (`every`: every step, AI.idleThinkEvery, AI.perceive idleEvery, the table's ghost, shooter, far and unseen beats) and his slot
        /// of it (thinkSlot, owedBeforeSlot), then his think, his place (keepPlace), the table joined, and the headcount kept.
        /// </summary>
        public static void ThinkEachMan(AiData d, World world, double dt, OrderedSet<double> playerIds)
        {
            // (C8b part 4: keepGenerals, world.battleMode and world.commanders read as absent, D19.)
            AiFns.KeepGenerals(d, world, playerIds);
            // (C8b part 5: keepLeaders, keepSides, springAmbush; dropWeapon and shedStandard throw where a fallen leader holds the standard.)
            AiFns.KeepLeaders(d, world);
            AiFns.KeepSides(d, world);
            AiFns.SpringAmbush(d, world);
            // (C8b6: the rest of the preamble.)
            AiFns.KeepShock(d, world, dt);
            AiFns.KeepBraces(d, world, playerIds);
            Tables t = world.Tables;
            FormationFns.MoveFormations(d, world, dt, fighter => AiFns.HurtShare(d, t, fighter));
            FormationFns.MoveWings(d, world, dt);
            // The player's orders to his side (command.js).
            CommandFns.KeepOrders(d, world, dt);
            // A side that fights by doctrine: its picture of the field, for its pods (doctrine.js).
            DoctrineFns.KeepDoctrine(d, world);
            // In a big fight, a fighter with nothing happening near him thinks ten times a second (each on his own beat) rather than every
            // step; and one the player cannot see deciding, less (AI.perceive).
            bool staggered = IntentFns.FightTier(world) >= 3;
            Perception view = staggered ? AiFns.PerceptionOf(d, world) : null;
            bool everyById = true;
            for (int i = 0; i < world.Fighters.Count && everyById; i++) everyById = world.Fighters[i].Id == i;
            // (The JS's module `headcount`: the engine's AiState.Headcount, cleared in thinkEach's finally.)
            Headcount headcount = t.CrowdGrid.Enabled && everyById ? AiFns.CountHeads(world) : null;
            world.Engine.Ai.Headcount = headcount;
            TableDuelTable table = t.Config.TableDuel;
            // With the table on, only the most telling of the men he perceives are thought for and stepped in full (tableduel.js keptInFull).
            // (B10a: the view is perceptionOf's own object, an IPerceptionView.)
            OrderedSet<double> inFull = TableDuelFns.TableOn(world) && view != null ? TableDuelFns.KeptInFull(world, view, fighter => AiFns.PerceivedBy(d, view, fighter)) : null;
            // (One delegate for the men of this think, not one a man.)
            System.Action<Fighter, double, Fighter> openVessel = (loser, collapse, winner) => Wounding.OpenVessel(t, loser, collapse, winner);
            PaceNow pace = world.Engine.Pace;
            bool paced = pace.Level > 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (playerIds.Contains(fighter.Id)) continue;
                // By the neck from behind, he has nothing in his mind but the arm on his throat (Physics/NeckHold.cs), whoever moves him else.
                if (fighter.NeckHeldBy != null && NeckHold.Held(fighter)) continue;
                // Level mode: a dormant man, a neutral one (corner 'grey'), one levelmode drives itself (`driven`).
                if (fighter.Dormant == true || fighter.Corner == "grey" || fighter.Driven == true) continue;
                // A man lying in ambush waits where he is, unseen, for the signal (springAmbush).
                if (fighter.Hidden == true) continue;
                // Taken by surprise (WORLD.surprise): not yet awake to the fight, he stands where he was.
                if (fighter.UnawareUntil != null && AiFns.Unaware(world, fighter)) continue;
                // Broken open by a big deflect (physics/deflect.js breakOpen): he decides nothing until it passes.
                if (fighter.BrokenOpen > 0)
                {
                    fighter.GuardHeld = false;
                    fighter.Defence = null;
                    fighter.JsSet("defence");
                    continue;
                }
                bool seen = AiFns.PerceivedBy(d, view, fighter) && (inFull == null || inFull.Contains(fighter.Id));
                fighter.Unperceived = !seen;
                // An exchange far off and unperceived, decided by the table (tableduel.js): held to his man, no think step by step.
                if (TableDuelFns.TableOn(world) && TableDuelFns.KeepTable(world, fighter, dt, openVessel))
                {
                    if (headcount != null) AiFns.RecountHead(world, fighter);
                    continue;
                }
                // A ghost (tableduel.js): a man on foot with no missile, unperceived and far off, is a pose and thinks on a slow beat.
                if (TableDuelFns.TableOn(world) && staggered && TableDuelFns.GhostStill(world, fighter))
                {
                    fighter.Ghost = true;
                    fighter.JsSet("ghost");
                }
                else
                {
                    fighter.Ghost = null;
                    fighter.JsSetUndefined("ghost");
                }
                bool ghost = fighter.Ghost == true;
                bool exchanging = !ghost && (fighter.Detail == "full" || fighter.Detail == "unseen" || fighter.Detail == null);
                bool ranged = fighter.Style != null && t.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec style) && style.Ranged != null;
                bool shooter = TableDuelFns.TableOn(world) && table.ShooterEvery > 0 && staggered && !exchanging && fighter.Mount == null && ranged && TableDuelFns.TableEligible(world, fighter);
                // (And far from the fighting, on foot with no missile: on a slower beat still, TABLE_DUEL farEvery.)
                bool far = !ghost && !shooter && staggered && !exchanging && !seen && fighter.Mount == null && !ranged && AiFns.FarFromFoes(world, fighter);
                // (And in an exchange the player does not perceive, on foot, with the table on: on TABLE_DUEL `unseenEvery`.)
                double unseen = TableDuelFns.TableOn(world) && staggered && fighter.Detail == "unseen" && !ghost && fighter.Mount == null ? table.UnseenEvery : 0;
                double every = ghost && fighter.Mount == null ? table.GhostEvery : shooter ? table.ShooterEvery : !staggered || fighter.Mount != null || exchanging ? unseen
                    : seen ? d.Ai.Ai.IdleThinkEvery : far ? table.FarEvery : d.Ai.Ai.Perceive.IdleEvery;
                // (lane pace: with the battle paced, a man the player does not perceive thinks on a slower beat; one he perceives as he did)
                if (paced && !seen && every > 0) every *= pace.BeatScale;
                if (every == 0)
                {
                    // Cleared, so that once he is staggered he takes up his own beat, in his slot (owedBeforeSlot).
                    fighter.AiOwed = null;
                    fighter.JsSetUndefined("aiOwed");
                    if (headcount != null) headcount.Thinking = fighter;
                    AiFns.Think(d, world, fighter, dt);
                    AiFns.RunHimDown(world, fighter);
                    AiFns.KeepPlace(d, world, fighter);
                    AiFns.WalkBeforeHeRuns(world, fighter);
                    if (TableDuelFns.TableOn(world)) TableDuelFns.JoinTable(world, fighter);
                    if (headcount != null) AiFns.RecountHead(world, fighter);
                    continue;
                }
                // Each on his own beat, in his own slot of it (thinkSlot); come from thinking every step, owed as if his last think had been a
                // beat before his slot; from another beat, what he was owed carries over.
                fighter.AiOwed = (fighter.AiOwed ?? AiFns.OwedBeforeSlot(world, fighter, every, dt)) + dt;
                if (!AiFns.ThinkSlot(world, fighter, every, dt) && fighter.AiOwed < every - 1e-9) continue;
                if (headcount != null) headcount.Thinking = fighter;
                AiFns.Think(d, world, fighter, fighter.AiOwed.Value);
                AiFns.RunHimDown(world, fighter);
                AiFns.KeepPlace(d, world, fighter);
                AiFns.WalkBeforeHeRuns(world, fighter);
                if (TableDuelFns.TableOn(world)) TableDuelFns.JoinTable(world, fighter);
                if (headcount != null) AiFns.RecountHead(world, fighter);
                fighter.AiOwed = 0;
            }
        }
    }
}
