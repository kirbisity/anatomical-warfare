// src/ai.js 1297-1518 (slice C8b6, A10): the general and the standard as a man weighs them and keeps by them, and his place after his think:
// guardingAgainst (ai.js:1297), generalFear (:1309), takeUpStandard (:1343), keepPlace (:1375), keepByGeneral (:1413), generalCharging (:1467),
// drawAfterVolley (:1500); nearestTo (:1326) and holdsFire (:1486) are AiFns.World.cs's. Line for line in the source's order. fighter.guardOf,
// fighter.guardWay and world.commands are the census' fields since A6 (F5): keepByGeneral is false for a man of no guard, and a standing guard's
// duty throws NotPorted (needs/c8b6.md). formation.drill.sidearm, a key the census never saw, is read as absent (D19, AiStandInTests).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>`fighter.guardWay` (written only by keepByGeneral's duty): his way back to his place round the general, or undefined (null).</summary>
        internal static double[] GuardWayOf(Fighter fighter) => fighter.GuardWay;

        /// <summary>`fighter.guardOf` (battlegeneral.js, Battle Mode): the general whose standing guard he is, or undefined/null.</summary>
        internal static double? GuardOfOf(Fighter fighter) => fighter.GuardOf;

        /// <summary>`formation.drill.sidearm`: a key the census never saw, read as absent (D19, AiStandInTests).</summary>
        internal static bool DrillSidearmOf(Drill drill) => false;

        // ---- ai.js:1297 guardingAgainst, :1309 generalFear ------------------------------------------------------------------------------

        /// <summary>ai.js:1297 guardingAgainst: the enemy he goes for to guard his general (AI.general), if he is of the guard and that man is up.</summary>
        public static Fighter GuardingAgainst(World world, Fighter fighter)
        {
            General entry = world.Generals != null && world.Generals.TryGetValue(fighter.Corner, out General found) ? found : null;
            if (entry == null || entry.Threat == null || !JsObj.Includes(entry.Guards, fighter.Id)) return null;
            Fighter threat = JsObj.At(world.Fighters, entry.Threat.Value);
            return threat != null && threat.State == "up" && !IntentFns.CrawlingAway(threat) ? threat : null;
        }

        /// <summary>
        /// ai.js:1309 generalFear: fear from his general (AI.general): heart from seeing him on his feet near by; dread for a while after he fell
        /// (more for a man who saw it). On a side with a general only.
        /// </summary>
        public static double GeneralFear(AiData d, World world, Fighter fighter)
        {
            AiGeneral spec = d.Ai.Ai.General;
            General entry = world.Generals != null && world.Generals.TryGetValue(fighter.Corner, out General found) ? found : null;
            if (entry == null) return 0;
            double[] at = { HipX(fighter), HipZ(fighter) };
            double fear = 0;
            double since = entry.FellAt == null ? double.PositiveInfinity : world.Time - entry.FellAt.Value;
            if (since < spec.FellFor)
            {
                bool saw = JsMath.Hypot(entry.FellWhere[0] - at[0], entry.FellWhere[1] - at[1]) < spec.SawWithin;
                fear += (1 - since / spec.FellFor) * (spec.Fell + (saw ? spec.Saw : 0));
            }
            Fighter general = GeneralOf(world, fighter.Corner);
            if (general != null && general != fighter && JsMath.Hypot(HipX(general) - at[0], HipZ(general) - at[1]) < spec.HeartWithin) fear -= spec.Heart;
            return fear;
        }

        // ---- ai.js:1343 takeUpStandard --------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1343 takeUpStandard: the standard is down and he is the one going for it (world.leaders' taker): before anything else he goes to
        /// it and takes it up (physics.js startPickup once it rests). Returns whether he is on it.
        /// </summary>
        public static bool TakeUpStandard(AiData d, World world, Fighter fighter)
        {
            Leader side = world.Leaders != null && world.Leaders.TryGetValue(fighter.Corner, out Leader found) ? found : null;
            if (side?.Lying == null || side.Taker != fighter) return false;
            if (fighter.Pickup != null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return true;
            }
            // A blow already on its way is finished first; a shot not yet loosed is given up for the standard.
            if (fighter.Punch?.Spec.Path == "aim" && fighter.Punch.Fired != true) { fighter.Punch = null; fighter.JsSet("punch"); }
            if (fighter.Punch != null) return false;
            Debris debris = side.Lying;
            double distance = JsMath.Hypot(debris.X[0] - HipX(fighter), debris.X[2] - HipZ(fighter));
            fighter.GoTo = debris.X;
            fighter.Strafe = 0;
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            if (distance > d.Ai.Ai.Pickup.StoopAt)
            {
                fighter.Move = 1;
                fighter.Running = distance > d.Ai.Ai.Cohesion.RunFor;
                return true;
            }
            fighter.Move = 0;
            // Still tumbling: he waits over it.
            if (debris.Resting) Hands.StartPickup(world, fighter, debris);
            return true;
        }

        // ---- ai.js:1375 keepPlace -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1375 keepPlace: after his own decision: a general's guard by him (keepByGeneral); an order, a pod or his gun deciding where he
        /// stands; a man in the ranks back to his slot when out past his leash (DRILL.leash, more for a spear out to a man in his brush); anyone
        /// else his elbow room, near his leader and his men.
        /// </summary>
        public static void KeepPlace(AiData d, World world, Fighter fighter)
        {
            if (KeepByGeneral(d, world, fighter)) return;
            if (CommandFns.OrderKeepsPlace(d, world, fighter)) return;
            if (DoctrineFns.DoctrineKeepsPlace(d, world, fighter)) return;
            if (fighter.GunCrew != null && fighter.Panicked != true && Artillery.AtGun(world, fighter)) return;
            Formation formation = fighter.Slot != null && world.Formations != null && fighter.Formation != null && world.Formations.TryGetValue(fighter.Formation, out Formation found) ? found : null;
            if (formation == null)
            {
                KeepElbowRoom(d, world, fighter);
                KeepWithLeader(d, world, fighter);
                KeepWithHisMen(d, world, fighter);
                return;
            }
            if (fighter.State != "up" || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Panicked == true || fighter.Crawling == true) return;
            // Out past his leash: back to his place, still facing them and free to strike and guard as he goes.
            Fighter opponent = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
            double leash = opponent != null && HeldByMyBrush(d, world, fighter) == opponent ? d.Formation.Drill.Leash + d.Ai.Ai.Squad.Held : d.Formation.Drill.Leash;
            if (FormationFns.AheadOfSlot(fighter, formation) > leash)
            {
                FormationFns.WalkToSlot(d, fighter, formation, opponent);
                fighter.Running = false;
            }
        }

        // ---- ai.js:1413 keepByGeneral, :1467 generalCharging ----------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1413 keepByGeneral: one of a general's standing guard (Battle Mode: fighter.guardOf) keeps by him after his own decision. A man
        /// of no guard: false. The duty (the way back dropped and given again, his place round the general: battlegeneral.js guardSlot) is not
        /// ported, so a guard reaches a throw.
        /// </summary>
        public static bool KeepByGeneral(AiData d, World world, Fighter fighter)
        {
            if (GuardWayOf(fighter) != null) throw new NotPortedException("ai.js:1415 keepByGeneral: fighter.guardWay dropped (`= undefined`), the duty's way back (needs/c8b6.md)");
            if (GuardOfOf(fighter) == null) return false;
            throw new NotPortedException("ai.js:1420 keepByGeneral: a standing guard's duty (Battle Mode; battlegeneral.js guardSlot; needs/c8b6.md)");
        }

        /// <summary>
        /// ai.js:1467 generalCharging: a general at a run (his horse past a trot), or his own Charge over his side.
        /// </summary>
        public static bool GeneralCharging(World world, Fighter general)
        {
            Command order = world.Commands != null && world.Commands.TryGetValue(general.Corner, out Command found) ? found : null;
            if (order?.Kind == "charge" && order.By == general.Id) return true;
            if (general.Mount != null) return general.Mount.Speed > general.Mount.Paces.Trot;
            return general.Running == true && general.Move > 0;
        }

        // ---- ai.js:1500 drawAfterVolley -------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1500 drawAfterVolley: a squad's gunner whose volley is fired, the enemy too near to load again, in a drill with `sidearm`, drops
        /// the piece and draws his sidearm. `drill.sidearm` reads absent (D19): never; false.
        /// </summary>
        public static bool DrawAfterVolley(AiData d, World world, Fighter fighter, Formation formation, double distance)
        {
            Weapon weapon = fighter.Weapon;
            if (!DrillSidearmOf(formation.Drill)) return false;
            throw new NotPortedException("ai.js:1502 drawAfterVolley: formation.drill.sidearm, a key the census never saw (needs/c8b6.md)");
        }
    }
}
