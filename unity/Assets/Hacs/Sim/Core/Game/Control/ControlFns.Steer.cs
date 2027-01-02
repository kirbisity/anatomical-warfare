// src/control.js's footwork (slice B1b), line for line: who is near (foeNear), whether he squares up (facesFoe), the floor ahead (dropsAhead),
// the run (runStep), a long weapon's room (keepsRoom), the stick or the keys as footwork (steer) and on horseback as the reins (rideStick).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    public static partial class ControlFns
    {
        // ---- control.js:249 foeNear ---------------------------------------------------------------------------------------------------------

        /// <summary>Whether an enemy in the fight stands within `range` m of him (in a stage, only one hunting him: aggro or searching).</summary>
        private static bool FoeNear(World world, Fighter fighter, double range)
        {
            double[] at = Pelvis(fighter);
            List<Mind> minds = world.Stage?.Aware?.Minds;
            foreach (Fighter other in world.Fighters) // js-for-of (some: the predicate writes nothing)
            {
                if (!IntentFns.Hostile(other, fighter) || !IntentFns.InFight(other)) continue;
                if (minds != null)
                {
                    Mind mind = other.Id >= 0 && other.Id < minds.Count ? minds[(int)other.Id] : null;
                    if (mind?.State != "aggro" && mind?.State != "search") continue;
                }
                if (JsMath.Hypot(other.X[P.Pelvis * 3] - at[0], other.X[P.Pelvis * 3 + 2] - at[2]) <= range) return true;
            }
            return false;
        }

        // ---- control.js:260 facesFoe --------------------------------------------------------------------------------------------------------

        /// <summary>Whether he squares up to his man: locked on, armed with a gun or bow, or with a foe near. Otherwise he keeps his own heading.</summary>
        private static bool FacesFoe(ControlTables c, World world, Fighter fighter, ControlOrders orders)
        {
            if (orders.Lock != null) return true;
            if (Arms.StyleOf(world.Tables, fighter.Style)?.Ranged != null && (fighter.Weapon?.Held ?? false)) return true;
            return FoeNear(world, fighter, c.Control.Facing.FoeWithin);
        }

        // ---- control.js:267 dropsAhead ------------------------------------------------------------------------------------------------------

        /// <summary>Whether the floor ahead along `dir` falls away (a ledge, a stair's head, the sea's edge): RUN_STEER.edgeDrop m or more. A wall there is no edge.</summary>
        private static bool DropsAhead(RunSteerTable runSteer, World world, Fighter fighter, double[] dir)
        {
            TerrainData terrain = world.Arena?.Terrain;
            if (terrain == null) return false;
            double[] pelvis = Pelvis(fighter);
            double x = pelvis[0], y = pelvis[1], z = pelvis[2];
            double here = Terrain.FloorAt(terrain, x, z, y);
            double[] at = { x + dir[0] * runSteer.EdgeAhead, z + dir[1] * runSteer.EdgeAhead };
            double ahead = Terrain.FloorAt(terrain, at[0], at[1], y);
            if (here - ahead < runSteer.EdgeDrop) return false;
            // (Standing at the wall of a tower stair, the floor past the tread is the wall's footing: he cannot go there.)
            double lift = fighter.Lift ?? 0;
            CfgWorldTerrain spec = world.Tables.Config.World.Terrain;
            return !Terrain.PushOut(world.Tables.Config, terrain, at, spec.BodyRadius, lift + spec.Sag, lift + spec.Sag + spec.BodyHeight, spec.StepUp, lift + spec.Sag);
        }

        // ---- control.js:298 runStep ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether the stick runs him this step: at the run's throw, not broken (a guard, step out, an evasion or an action ends a run held on the
        /// stick until it is eased off), not winded, and able to run.
        /// </summary>
        private static bool RunStep(ControlTables c, Fighter fighter, ControlOrders orders, ControlStickInput stick)
        {
            bool breaks = orders.Guard || orders.StepOut == true || (orders.Evasions?.Count ?? 0) > 0 || (orders.Actions?.Count ?? 0) > 0;
            bool atRun = stick != null && stick.Amount >= c.Control.Stick.RunFrom;
            orders.RunBroken = atRun && (breaks || orders.RunBroken);
            orders.Winded = WindedLatch(c, fighter, orders.Winded);
            return atRun && !orders.RunBroken && !orders.Guard && !orders.Winded && !CannotRun(fighter);
        }

        // ---- control.js:323 keepsRoom -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether a long weapon gives ground to keep his man out at its head (CONTROL.spacing): kept in the orders (`spacing`) so the step back
        /// finishes rather than flickering at the line.
        /// </summary>
        private static bool KeepsRoom(ControlTables c, World world, Fighter fighter, ControlOrders orders, Fighter man)
        {
            ControlSpacing spec = c.Control.Spacing;
            double? inside = man != null ? world.Tables.Moves.PointRoomOf(new AiFns.MoveFighterOf(fighter), new AiFns.MoveFighterOf(man)) : null;
            bool able = inside != null && man.State == "up" && IntentFns.Hostile(man, fighter)
                && fighter.Punch == null && fighter.Mount == null && fighter.Crawling != true && fighter.Clinch == null && fighter.State == "up";
            if (!able)
            {
                orders.Spacing = false;
                return false;
            }
            double distance = ReachBetween(fighter, man);
            orders.Spacing = distance < inside.Value || (orders.Spacing && distance < inside.Value + spec.Room);
            return orders.Spacing;
        }

        // ---- control.js:338 steer -----------------------------------------------------------------------------------------------------------

        /// <summary>Footwork from the stick, the keys, or (locked on and idle) holding his range.</summary>
        private static void Steer(ControlPlay k, World world, Fighter fighter, ControlOrders orders, Fighter opponent, double dt)
        {
            ControlTables c = k.C;
            double[] pelvis = Pelvis(fighter);
            fighter.Strafe = 0;
            fighter.Running = false;
            fighter.RunMode = false;
            fighter.WalkSpeed = null;
            bool locked = orders.Lock != null && opponent != null && opponent.Id == orders.Lock.Value;
            ControlStickInput held = orders.Stick ?? orders.KeyStick;
            ControlStickInput stick = held != null && held.Amount >= c.Control.Stick.DeadZone ? held : null;
            bool running = RunStep(c, fighter, orders, stick);
            double slow = orders.Guard ? c.Control.GuardFootwork : 1;
            // On horseback the stick is the reins, locked on or not: the horse goes the way it points (rideStick).
            if (stick != null && fighter.Mount != null && c.Control.Ride.Reins == true)
            {
                RideStick(k, world, fighter, orders, stick, opponent, dt);
                return;
            }
            if (stick != null)
            {
                StickPace paced = StickPace(c, stick.Amount);
                double pace = paced.Pace, run = paced.Run;
                // Running, the throw is his speed: a jog at the threshold to his sprint at full throw (runShare).
                double runMove = running ? RunShare(world, fighter, run) : 0;
                double[] way = stick.Dir;
                if (locked)
                {
                    // Facing his man: the stick's way split into in-and-out and round him.
                    fighter.GoTo = null;
                    double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
                    double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
                    double ahead = way[0] * forward[0] + way[1] * forward[2];
                    fighter.Move = ahead * pace * slow;
                    fighter.Strafe = (way[0] * left[0] + way[1] * left[2]) * pace * slow;
                    fighter.Running = running && ahead > 0.7 && !orders.Guard;
                    if (fighter.Running == true) fighter.Move = ahead * runMove;
                    // Not pushed at him, a long weapon gives ground to keep him out at its head (CONTROL.spacing).
                    else if (ahead < c.Control.Spacing.PushFrom && KeepsRoom(c, world, fighter, orders, opponent)) fighter.Move = Js.Min(fighter.Move, -c.Control.Spacing.Pace * slow);
                }
                else
                {
                    // Free: he turns and goes that way (a run bent along any wall in his way: runsteer.js).
                    double[] go = way;
                    orders.RunSteer ??= new RunSteerState { Bend = 0 };
                    if (running && !orders.Guard && fighter.Mount == null && world.Arena?.Terrain != null)
                    {
                        go = RunSteerFns.RunSteer(k.RunSteer, world, fighter, orders.RunSteer, way, dt, dir => DropsAhead(k.RunSteer, world, fighter, dir));
                    }
                    else
                    {
                        orders.RunSteer.Bend = 0;
                        orders.RunSteer.SpeedCap = null;
                    }
                    fighter.GoTo = new[] { pelvis[0] + go[0] * 3, 0, pelvis[2] + go[1] * 3 };
                    fighter.Move = running && !orders.Guard ? runMove : pace * slow;
                    // A man in his way: the run held to a pace he can brush past him at (runsteer.js).
                    if (orders.RunSteer.SpeedCap is double cap && cap != 0 && !double.IsNaN(cap)) fighter.Move = Js.Min(fighter.Move, cap / GaitFns.RunSpeed(world, fighter, true));
                    fighter.Running = running && !orders.Guard;
                    // Walking free (no guard asked for, no man faced): his own walk at the stick's pace (walkPace), carried as a gait is.
                    if (fighter.Running != true && !orders.Guard && fighter.Mount == null && fighter.FaceFoe != true) fighter.WalkSpeed = WalkPace(c, world, fighter, stick.Amount);
                }
                // A run is another gait, not the guard hurrying: the weapon carried, nothing guarded, his heading his own. It costs breath.
                fighter.RunMode = fighter.Running == true && fighter.Mount == null;
                // (A slower run costs less: in proportion to his speed over his sprint.)
                if (fighter.RunMode == true) PayRun(c, fighter, dt);
                if (fighter.RunMode == true) { fighter.FaceFoe = locked; }
                return;
            }
            fighter.GoTo = null;
            // (On horseback, locked or not, the horse is not ridden at his man without the stick: it slows to a stand. CONTROL.ride.)
            if (!locked || opponent.State != "up" || fighter.Mount != null)
            {
                fighter.Strafe = 0;
                fighter.Move *= JsMath.Exp(-dt * 6);
                // The stick idle and his man faced inside a long weapon's head: a step back (CONTROL.spacing).
                if (!locked && fighter.FaceFoe == true && KeepsRoom(c, world, fighter, orders, opponent)) fighter.Move = -c.Control.Spacing.Pace * slow;
                return;
            }
            // Locked and idle: to the edge of his range, and there he stays (a long weapon never inside its head: CONTROL.spacing).
            if (KeepsRoom(c, world, fighter, orders, opponent))
            {
                fighter.Move = -c.Control.Spacing.Pace * slow;
                return;
            }
            double distance = JsMath.Hypot(opponent.X[P.Pelvis * 3] - pelvis[0], opponent.X[P.Pelvis * 3 + 2] - pelvis[2]);
            double hold = HoldDistance(c, world.Tables, fighter, opponent);
            double off = distance - hold;
            // (This port's: his weapon out of his hands and lying near, he does not walk away from it to his fists' range.)
            if (Math.Abs(off) <= c.Control.Hold.Slack || off > 0 && WeaponLiesNear(c, world, fighter)) fighter.Move *= JsMath.Exp(-dt * 6);
            else fighter.Move = Js.Max(-1, Js.Min(1, off * 2)) * slow;
        }

        /// <summary>His hands empty, and a weapon he let go of lies (or still falls) where he could take it up again.</summary>
        private static bool WeaponLiesNear(ControlTables c, World world, Fighter fighter)
        {
            if (fighter.Weapon?.Held ?? false) return false;
            for (int i = 0; world.Debris != null && i < world.Debris.Count; i++)
            {
                Debris debris = world.Debris[i];
                if (debris.Kind == "weapon" && debris.Owner == fighter.Id && debris.Taken != true
                    && JsMath.Hypot(debris.X[0] - fighter.X[P.Pelvis * 3], debris.X[2] - fighter.X[P.Pelvis * 3 + 2]) < c.Control.PickupFrom) return true;
            }
            return false;
        }

        // ---- control.js:454 rideStick -------------------------------------------------------------------------------------------------------

        /// <summary>On horseback, the stick as the reins: the horse goes the way it points (a ring round his man with a bow or gun), at a canter or a gallop.</summary>
        private static void RideStick(ControlPlay k, World world, Fighter fighter, ControlOrders orders, ControlStickInput stick, Fighter opponent, double dt)
        {
            ControlTables c = k.C;
            Horse horse = fighter.Mount;
            ControlRide spec = c.Control.Ride;
            double deadZone = c.Control.Stick.DeadZone, walkFrom = c.Control.Stick.WalkFrom;
            double pace = walkFrom + (1 - walkFrom) * Js.Min(1, Js.Max(0, (stick.Amount - deadZone) / (spec.CanterFrom - deadZone)));
            bool gallop = stick.Amount >= spec.GallopFrom && !orders.Guard;
            double heading = JsMath.Atan2(-stick.Dir[1], stick.Dir[0]);
            bool locked = orders.Lock != null && opponent != null && opponent.Id == orders.Lock.Value;
            if (locked && RidesRing(fighter, opponent))
            {
                double[] man = opponent.Mount != null ? opponent.Mount.At : new[] { opponent.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] };
                heading = CircleStick(c, k.Ai, orders, (int)opponent.Id, horse.At, man, stick.Dir, horse.Yaw, dt);
            }
            else orders.Circle = null;
            if (spec.Snap == true && locked && orders.Circle == null)
            {
                double[] at = Fighters.Point(opponent.X, P.Pelvis);
                double toward = JsMath.Atan2(-(at[2] - horse.At[1]), at[0] - horse.At[0]);
                if (Math.Abs(JsMath.Atan2(JsMath.Sin(toward - heading), JsMath.Cos(toward - heading))) < spec.SnapAngle) heading = toward;
            }
            double speed = pace * (gallop ? horse.Paces.Gallop : horse.Paces.Canter);
            double off = Math.Abs(JsMath.Atan2(JsMath.Sin(heading - horse.Yaw), JsMath.Cos(heading - horse.Yaw)));
            double hard = Js.Max(0, Js.Min(1, (off - spec.SlowFrom) / (Math.PI / 2 - spec.SlowFrom)));
            double turning = Js.Max(horse.Paces.Walk, horse.Spec.Lateral / horse.Spec.Spin);
            if (speed > turning) speed += (turning - speed) * hard;
            horse.Goal = new Goal { Heading = heading, Speed = speed };
            horse.GoalAt = world.Time;
            fighter.GoTo = null;
            fighter.Move = 0;
            fighter.Strafe = 0;
            fighter.Running = gallop;
            fighter.RunMode = false;
            fighter.WalkSpeed = null;
        }
    }
}
