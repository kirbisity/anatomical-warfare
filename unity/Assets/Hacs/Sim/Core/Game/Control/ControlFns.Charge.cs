// src/riding.js's player charge (B5t, the rest of B5s' I3), line for line in the source's order: saddleBlowAt (:392), swordSide (:411,
// RidingFns.SwordSide), closeIn (:425), closeOnHim (:454), chargeAt (:1029), blowInPassing (:1118). They live with control.js's orders
// (ControlFns) because they read and write `orders.charge` (ControlCharge), which the AI folder does not know; the rider's own pieces they call
// (contactTime, blowReach, steerBlow, strikeInPassing, couchLance, passWidth, keepLane, wheelPace, markZone) are RidingFns'.
using System;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    public static partial class ControlFns
    {
        /// <summary>His horse's goal, set: `horse.goal = { heading, speed }` (riding.js sets it whole each time).</summary>
        private static void SetHorseGoal(Horse horse, double heading, double speed)
        {
            horse.Goal = new Goal { Heading = heading, Speed = speed };
            horse.JsSet("goal");
        }

        // ---- riding.js:392 saddleBlowAt -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// A blow asked for from the saddle at a man already within its reach, in a mêlée (the two of them closing or passing no faster than
        /// RIDING.passing): made at once, at him (`zone`), aimed where he will be when it lands and steered on from there (steerBlow), the rider
        /// leaning out to him as far as it needs. Not a couched point (that is the charge's), nor a shot. True if thrown.
        /// </summary>
        public static bool SaddleBlowAt(ControlPlay k, World world, Fighter fighter, Fighter man, string move, string zone)
        {
            AiData d = k.Ai;
            MoveSpec spec = MoveOf(world.Tables, move);
            if (fighter.Mount == null || man == null || spec?.Kind != "strike" || spec.Path == "aim" || spec.Couched != null || fighter.Punch != null) return false;
            if (V3.Length(V3.Sub(RidingFns.GroundVelocity(man), RidingFns.GroundVelocity(fighter))) > d.Riding.Riding.Passing) return false;
            string aimZone = Array.IndexOf(spec.Zones, zone) >= 0 ? zone : spec.Zones[0];
            double t = RidingFns.ContactTime(d, world.Tables, fighter, spec);
            // (Asked for, at a man standing by him: as far as the arm and blade go, the lean's whole reach. RIDING.reachShare is the pass's, a
            // moment chosen with room to spare.)
            if (!RidingFns.BlowReach(d, world, fighter, man, spec, who => Arms.AimPoint(world.Tables, world.Memo, who, aimZone), t, 1).Reaches) return false;
            // (His man for the blow: throwPunch strikes at the man he fights.)
            fighter.Focus = man.Id;
            if (!IntentFns.ThrowPunch(world, fighter, move, zone) || fighter.Punch.Target != man.Id) return false;
            string punchZone = fighter.Punch.Zone;
            double[] mark = RidingFns.BlowReach(d, world, fighter, man, spec, who => Arms.AimPoint(world.Tables, world.Memo, who, punchZone), t).Mark;
            fighter.Punch.Aim = Fighters.ToLocal(fighter, V3.Add(V3.Sub(mark, V3.Scale(RidingFns.GroundVelocity(fighter), t)), fighter.Punch.Miss ?? new double[] { 0, 0, 0 }));
            fighter.Punch.RideOffset = fighter.Yaw - fighter.Mount.Yaw;
            return true;
        }

        // ---- riding.js:425 closeIn ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether a man out of the blow's reach (`move`) is come at as in a mêlée (chargeAt's 'close') rather than charged: one rule from the
        /// distance, the closing speed and the horse's turning. Already stepping in to him (`stepping`), only the man's own coming on counts and the
        /// horse is his to turn.
        /// </summary>
        public static bool CloseIn(ControlPlay k, World world, Fighter fighter, Fighter man, string move, bool stepping = false)
        {
            AiData d = k.Ai;
            Horse horse = fighter.Mount;
            MoveSpec spec = MoveOf(world.Tables, move);
            if (horse == null || man == null || spec?.Kind != "strike" || spec.Couched != null || spec.Path == "aim") return false;
            StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style);
            if (style?.CouchedCharge != null && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Kind == style.Weapon) return false;
            double[] at = man.Mount != null ? new[] { man.Mount.At[0], 0, man.Mount.At[1] } : Pelvis(man);
            double[] to = { at[0] - horse.At[0], at[2] - horse.At[1] };
            double distance = JsMath.Hypot(to[0], to[1]);
            if (distance < 1e-6) return true;
            double[] way = { to[0] / distance, to[1] / distance };
            double[] relative = V3.Sub(stepping ? new double[] { 0, 0, 0 } : RidingFns.GroundVelocity(fighter), RidingFns.GroundVelocity(man));
            double closing = Js.Max(0, relative[0] * way[0] + relative[2] * way[1]);
            double run = Js.Max(0, distance - RidingFns.ReachFromShoulder(fighter, spec));
            if (JsMath.Sqrt(closing * closing + 2 * horse.Accel * run) > d.Riding.Riding.Passing) return false;
            if (stepping) return true;
            // Inside the turning circle on his side (centre a radius off square to the horse's line): d < 2 R |sin θ|.
            double[] forward = RidingFns.AheadOf(horse.Yaw);
            double across = forward[0] * way[1] - forward[2] * way[0];
            return distance > 2 * Mounted.TurnRadius(horse, Math.Abs(horse.Speed)) * Math.Abs(across);
        }

        // ---- riding.js:454 closeOnHim -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The player's mêlée approach (chargeAt's 'close', closeIn): the blow made as soon as he is within its reach, standing or at a walk
        /// (saddleBlowAt); till then the horse walked in on the line that brings his man up on the sword side, at a pace that eases as it gets
        /// there, and once there turned on the spot to put him `side` off its head. Over once the blow is made and done ('beside'); given up after
        /// `ready` s without one ('lapsed'), or charged if he gets away out of a mêlée's distance. True while it goes on.
        /// </summary>
        private static bool CloseOnHim(ControlPlay k, World world, Fighter fighter, ControlCharge charge, Fighter opponent, Action<double, double, double> setGoal, double[] me, double[] target, double[] along, double distance)
        {
            Horse horse = fighter.Mount;
            var riding = k.Ai.Riding.Riding;
            var spec = riding.Assist;
            if (!charge.Struck && SaddleBlowAt(k, world, fighter, opponent, charge.Move, charge.Zone))
            {
                charge.Struck = true;
                charge.StruckAt = world.Time;
            }
            if (charge.Struck)
            {
                SetHorseGoal(horse, horse.Yaw, 0);
                if (fighter.Punch != null) return true;
                charge.End = "beside";
                return false;
            }
            if (world.Time - charge.At > spec.Ready)
            {
                SetHorseGoal(horse, horse.Yaw, 0);
                charge.End = "lapsed";
                return false;
            }
            if (!CloseIn(k, world, fighter, opponent, charge.Move, true))
            {
                charge.Phase = "charge";
                return true;
            }
            double sign = RidingFns.SwordSide(fighter);
            StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style) ?? world.Tables.Moves.Styles["mix"];
            double[] beside = V3.Add(target, V3.Scale(new[] { -along[2], 0, along[0] }, sign * RidingFns.PassWidth(world, fighter, opponent, style, null)));
            double[] aim = { beside[0] - me[0], beside[2] - me[2] };
            double gap = JsMath.Hypot(aim[0], aim[1]);
            // (There, or as near as the blow needs: stood, and turned on the spot to bring him round to the sword side.)
            double turned = RidingFns.HeadingOf(along[0], along[2]) - sign * spec.Side;
            if (gap < 0.4 || distance < RidingFns.PassWidth(world, fighter, opponent, style, null)) setGoal(turned, 0, double.PositiveInfinity);
            else setGoal(RidingFns.HeadingOf(aim[0], aim[1]), Js.Min(riding.Passing * 0.8, Js.Max(riding.Melee.Slowest, riding.Melee.CloseIn * gap)), gap);
            return true;
        }

        // ---- riding.js:1029 chargeAt --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The player's charge, one turn of it (riding.js:1010): sets the horse's goal (with the reins) and returns whether the charge goes on
        /// (false: done, and `charge.end` says how it ended: 'wheeled', 'beside', 'halted', 'struck', 'late' or 'lapsed').
        /// </summary>
        public static bool ChargeAt(ControlPlay k, World world, Fighter fighter, ControlCharge charge)
        {
            AiData d = k.Ai;
            Tables t = world.Tables;
            var riding = d.Riding.Riding;
            Horse horse = fighter.Mount;
            var spec = riding.Assist;
            Fighter opponent = charge.Target >= 0 && charge.Target < world.Fighters.Count ? world.Fighters[charge.Target] : null;
            if (fighter.Punch != null && opponent != null) RidingFns.SteerBlow(d, world, fighter, opponent);
            StyleSpec style = Arms.StyleOf(t, fighter.Style) ?? t.Moves.Styles["mix"];
            StyleCouchedCharge lance = style.CouchedCharge != null && fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Kind == style.Weapon ? style.CouchedCharge : null;
            if (!charge.Reins)
            {
                // Only the blow: made as he passes, steered on to him while it goes; over once it is, or given up.
                if (!charge.Struck && opponent?.State == "up" && world.Time - charge.At <= spec.Ready)
                {
                    BlowInPassing(k, world, fighter, charge, opponent, style, lance);
                    // Asked for too late for its moment (he will be abreast before a blow begun now could land): made at once all the same, at him.
                    double[] toHim = V3.Sub(Pelvis(opponent), Pelvis(fighter));
                    MoveSpec asked = MoveOf(t, charge.Move);
                    bool late = V3.Dot(toHim, RidingFns.AheadOf(fighter.Mount.Yaw)) < Math.Abs(fighter.Mount.Speed) * (asked?.Kind == "strike" ? RidingFns.ContactTime(d, t, fighter, asked) : 0);
                    if (!charge.Struck && fighter.Punch == null && !(fighter.Cooldown > 0) && late)
                    {
                        charge.Struck = IntentFns.ThrowPunch(world, fighter, charge.Move, charge.Zone);
                        charge.Late = charge.Struck;
                    }
                }
                if (fighter.Punch != null && charge.Struck) return true;
                charge.End = charge.Struck ? (charge.Late == true ? "late" : "struck") : "lapsed";
                return !charge.Struck && opponent?.State == "up" && world.Time - charge.At <= spec.Ready;
            }
            horse.GoalAt = world.Time;
            horse.JsSet("goalAt");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.Strafe = 0;
            if (opponent == null || opponent.State != "up")
            {
                charge.Phase = "halt";
                SetHorseGoal(horse, horse.Yaw, 0);
                if (fighter.Punch != null || Math.Abs(horse.Speed) > spec.Halted) return true;
                charge.End = "halted";
                return false;
            }
            double[] me = { horse.At[0], 0, horse.At[1] };
            double[] now = opponent.Mount != null ? new[] { opponent.Mount.At[0], 0, opponent.Mount.At[1] } : Pelvis(opponent);
            double[] theirs = RidingFns.GroundVelocity(opponent);
            double lead = Js.Min(riding.LeadMost, JsMath.Hypot(now[0] - me[0], now[2] - me[2]) / Js.Max(4, Math.Abs(horse.Speed)));
            double[] target = V3.Add(now, V3.Scale(theirs, lead));
            double[] to = { target[0] - me[0], 0, target[2] - me[2] };
            double distance = JsMath.Hypot(to[0], to[2]);
            double[] along = distance > 1e-6 ? new[] { to[0] / distance, 0, to[2] / distance } : RidingFns.AheadOf(horse.Yaw);
            double[] forward = RidingFns.AheadOf(horse.Yaw);
            double ahead = V3.Dot(along, forward);
            double toward = RidingFns.HeadingOf(along[0], along[2]);
            void SetGoal(double heading, double speed, double room)
            {
                double off = heading - horse.Yaw;
                off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
                if (Math.Abs(off) > riding.Wheel.From) speed = Js.Min(speed, RidingFns.WheelPace(d, t, horse, room));
                (double Heading, double Speed) clear = RidingFns.KeepLane(d, world, fighter, heading, speed);
                SetHorseGoal(horse, Mounted.SteerInside(world, horse, clear.Heading, null, new[] { target[0], target[2] }, opponent.Corner), clear.Speed);
            }
            if (charge.Phase == "close") return CloseOnHim(k, world, fighter, charge, opponent, SetGoal, me, target, along, distance);
            if (charge.Phase == "charge")
            {
                // His near side, on his weapon side, at the room the riding AI gives a pass (ride()); the player's horse is ridden straight at his
                // man, into him if he stands (a couched point still carried its own width off the horse's line).
                double width = fighter.Player == true ? (lance != null ? t.Config.World.Mount.PassLance : 0) : RidingFns.PassWidth(world, fighter, opponent, style, lance);
                double[] passAt = V3.Add(target, V3.Scale(new[] { -along[2], 0, along[0] }, width));
                // (Close in, the line is held: no swerve at the last moment.)
                SetGoal(distance > 3 ? RidingFns.HeadingOf(passAt[0] - me[0], passAt[2] - me[2]) : horse.Goal.Heading, horse.Paces.Gallop, double.PositiveInfinity);
                if (!charge.Struck) BlowInPassing(k, world, fighter, charge, opponent, style, lance);
                if (ahead < -0.1 || distance < 1) charge.Phase = "past";
                // The blow made beside him at a walk (he was there already): nothing to ride through, it is over once it is.
                else if (charge.Struck && fighter.Punch == null && Math.Abs(horse.Speed) < riding.Passing)
                {
                    SetHorseGoal(horse, horse.Yaw, 0);
                    charge.End = "beside";
                    return false;
                }
            }
            else if (charge.Phase == "past")
            {
                SetGoal(horse.Yaw, horse.Paces.Canter, double.PositiveInfinity);
                if (distance > spec.Through || horse.Goal.Heading != horse.Yaw) charge.Phase = "wheel";
            }
            else
            {
                SetGoal(toward, t.Config.World.Mount.TurnSpeed, distance);
                if (ahead > JsMath.Cos(spec.Face) && fighter.Punch == null)
                {
                    SetHorseGoal(horse, toward, 0);
                    charge.End = "wheeled";
                    return false;
                }
            }
            return true;
        }

        // ---- riding.js:1118 blowInPassing ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The blow of a charge, when its moment comes: a couched lance as the point is about to meet him; else the blow of his style the pass
        /// gives (strikeInPassing draws it by the style's weights), at the place on the man the player asked for (a man on foot, his head, unless
        /// the body was asked). Marks the charge struck once it is thrown.
        /// </summary>
        private static void BlowInPassing(ControlPlay k, World world, Fighter fighter, ControlCharge charge, Fighter opponent, StyleSpec style, StyleCouchedCharge lance)
        {
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            if (lance != null) charge.Struck = RidingFns.CouchLance(k.Ai, world, fighter, opponent, lance);
            else
            {
                string zone = charge.Zone == "head" || charge.Zone == "body" ? charge.Zone : RidingFns.MarkZone(opponent);
                Tables t = world.Tables;
                charge.Struck = RidingFns.StrikeInPassing(k.Ai, world, fighter, opponent, style.Attacks, who => Arms.AimPoint(t, world.Memo, who, zone),
                    made => Array.IndexOf(made.Zones, zone) >= 0 ? zone : made.Zones[0], RidingFns.AheadOf(fighter.Mount.Yaw));
            }
            if (charge.Struck) charge.StruckAt = world.Time;
        }
    }
}
