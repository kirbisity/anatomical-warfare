// src/ai.js 1297-1518 (slice C8b6, A10): the general and the standard as a man weighs them and keeps by them, and his place after his think:
// guardingAgainst (ai.js:1297), generalFear (:1309), takeUpStandard (:1343), keepPlace (:1375), keepByGeneral (:1413), generalCharging (:1467),
// drawAfterVolley (:1500); nearestTo (:1326) and holdsFire (:1486) are AiFns.World.cs's. Line for line in the source's order. fighter.guardOf,
// fighter.guardWay and world.commands are the census' fields since A6 (F5); keepByGeneral's standing guard's duty is B5r's port. formation.drill.sidearm, a key the census never saw, is read as absent (D19, AiStandInTests).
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
            double[] wayTo = fighter.WayTo;
            fighter.WayTo = null;
            if (KeepByGeneral(d, world, fighter)) return;
            if (wayTo != null) CommandFns.KeepWay(d, world, fighter, wayTo);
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
            // (A shooter with nothing left to shoot who has joined the fight: loose, as long as there is one to join.)
            if (JoinsTheFight(d, world, fighter, formation))
            {
                KeepElbowRoom(d, world, fighter);
                return;
            }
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
        /// ai.js:1413 keepByGeneral (B5r): one of a general's standing guard (Battle Mode: fighter.guardOf), after his own decision, while that
        /// general fights: an enemy upon the general his first (guardingAgainst); with a man on him or the general charging he fights where he
        /// is, but no further than BATTLE_GENERAL `keep` m from him; with nothing to do he goes to his own place round him (guardSlot) and
        /// stands there, at a run from further than `keep`. Returns whether he is on that duty.
        /// </summary>
        public static bool KeepByGeneral(AiData d, World world, Fighter fighter)
        {
            // (The way back to his place given last time is dropped: given again below if he still needs it.)
            if (GuardWayOf(fighter) != null)
            {
                if (ReferenceEquals(fighter.GoTo, fighter.GuardWay)) fighter.GoTo = null;
                fighter.GuardWay = null;
                fighter.JsSetUndefined("guardWay");
            }
            if (GuardOfOf(fighter) == null) return false;
            Fighter general = JsObj.At(world.Fighters, GuardOfOf(fighter).Value);
            if (general == null || !(general.Player == true ? IntentFns.InFight(general) : StillFighting(general))) return false;
            if (fighter.State != "up" || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.Panicked == true || fighter.Crawling == true) return true;
            var spec = d.BattleGeneral.BattleGeneral;
            double[] Where(Fighter man) => man.Mount != null ? man.Mount.At : new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };
            double[] at = Where(general);
            double[] me = Where(fighter);
            double apart = JsMath.Hypot(at[0] - me[0], at[1] - me[1]);
            if (GuardingAgainst(world, fighter) != null)
            {
                KeepElbowRoom(d, world, fighter);
                return true;
            }
            Fighter foe = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
            bool onMe = foe != null && foe.State == "up"
                && JsMath.Hypot(foe.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], foe.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) < Wounding.ReachOf(fighter) + Wounding.ReachOf(foe) + d.Ai.Ai.General.Engaged;
            if ((onMe || GeneralCharging(world, general)) && apart <= spec.Keep)
            {
                KeepElbowRoom(d, world, fighter);
                return true;
            }
            Horse horse = fighter.Mount;
            double[] place = BattleGeneralFns.GuardSlot(d, at, general.Mount != null ? general.Mount.Yaw : general.Yaw, fighter.GuardIndex ?? 0, fighter.GuardRing ?? spec.Ring);
            double off = JsMath.Hypot(place[0] - me[0], place[1] - me[1]);
            if (off <= (horse != null ? spec.SettleRider : spec.Settle))
            {
                // At his place with nothing to do: he stands (still facing whoever he would fight).
                fighter.GoTo = null;
                fighter.Move = 0;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                fighter.Running = false;
                fighter.JsSet("running");
                if (horse != null)
                {
                    horse.GoalAt = world.Time;
                    horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
                }
                return true;
            }
            if (horse != null)
            {
                // (Unity's own, 12-25: he went straight for his place, through his own ranks, and rode a man down there. As any rider of his side he goes round their foot and gives way to its horses.)
                double[] round = RidingFns.RoundOwnFoot(d, world, fighter, new[] { me[0], 0, me[1] }, new[] { place[0], 0, place[1] });
                double[] to = round != null ? new[] { round[0], round[round.Length - 1] } : place;
                double pace = apart > spec.Keep ? horse.Paces.Canter : off > 2 * spec.SettleRider ? horse.Paces.Trot : horse.Paces.Walk;
                (double heading, double speed) = RidingFns.KeepLane(d, world, fighter, JsMath.Atan2(-(to[1] - me[1]), to[0] - me[0]), pace);
                horse.GoalAt = world.Time;
                horse.Goal = new Goal { Heading = heading, Speed = speed };
                return true;
            }
            fighter.GuardWay = new[] { place[0], 0, place[1] };
            fighter.GoTo = fighter.GuardWay;
            fighter.Move = 1;
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = apart > spec.Keep;
            fighter.JsSet("running");
            return true;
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
