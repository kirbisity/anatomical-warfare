// src/riding.js's horse archer (slice B5), line for line in the source's order: standingAt (riding.js:788), threatsTo (:798), awayFrom (:825),
// offTheLine (:851), clearShot (:859), bodyOf (:887), skirmish (:903), resupply (:972). Tables: d.Riding (RIDING.archer), world.Tables (WORLD).
// A man's `refilling` and `resupplied` (resupply) are keys the census never saw (D19): read as absent, and the first write throws.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ride's `setGoal(heading, speed, room = Infinity)` as skirmish and resupply are handed it (the closure over his horse and his man).</summary>
    public delegate void RideGoalFn(double heading, double speed, double room);

    public static partial class RidingFns
    {
        /// <summary>threatsTo's `{ other, distance, unit }`.</summary>
        public sealed class Threat
        {
            public Fighter Other;
            public double Distance;
            public double[] Unit;
        }

        // ---- riding.js:788 standingAt, :798 threatsTo, :825 awayFrom -------------------------------------------------------------------------

        /// <summary>Where a man stands on the floor (his horse's place, if he rides).</summary>
        public static double[] StandingAt(Fighter fighter) =>
            fighter.Mount != null ? new[] { fighter.Mount.At[0], 0, fighter.Mount.At[1] } : Fighters.Point(fighter.X, P.Pelvis);

        /// <summary>
        /// The enemies a horse archer will not let come to him: riders within `waryHorse` m closing on him faster than `closing` m/s (or near
        /// enough that they need not), men on foot within `waryFoot` m; nearest first (spec.wary and spec.closing, passed as numbers).
        /// </summary>
        public static List<Threat> ThreatsTo(World world, Fighter fighter, double waryHorse, double waryFoot, double closing)
        {
            double[] me = StandingAt(fighter);
            double[] mine = GroundVelocity(fighter);
            var threats = new List<Threat>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == fighter.Corner || other.State != "up" || other.Fled == true || other.Panicked == true) continue;
                double[] at = StandingAt(other);
                double[] away = { me[0] - at[0], 0, me[2] - at[2] };
                double distance = Js.Or(JsMath.Hypot(away[0], away[2]), 1e-6);
                double[] unit = V3.Scale(away, 1 / distance);
                if (other.Mount != null)
                {
                    if (other.Mount.State != "up" || distance > waryHorse) continue;
                    double closes = V3.Dot(V3.Sub(GroundVelocity(other), mine), unit);
                    if (closes < closing && distance > waryHorse * 0.4) continue;
                }
                else if (distance > waryFoot) continue;
                threats.Add(new Threat { Other = other, Distance = distance, Unit = unit });
            }
            Js.StableSort(threats, (a, b) => a.Distance - b.Distance);
            return threats;
        }

        /// <summary>
        /// Away from them: each pushes him straight off it, the nearer the harder; the floor's edge within `wall` m pushes him back inside; a
        /// horse of his own side within `crowd` m pushes him off it (up to `crowdPush` of the threats' push). A heading.
        /// </summary>
        public static double AwayFrom(AiData d, World world, Fighter fighter, List<Threat> threats)
        {
            var spec = d.Riding.Riding.Archer;
            double[] me = StandingAt(fighter);
            double[] push = { 0, 0 };
            for (int i = 0; i < threats.Count; i++)
            {
                Threat threat = threats[i];
                double weight = 1 / Js.Max(1, threat.Distance);
                push = new[] { push[0] + threat.Unit[0] * weight, push[1] + threat.Unit[2] * weight };
            }
            double scale = Js.Or(JsMath.Hypot(push[0], push[1]), 1);
            push = new[] { push[0] / scale, push[1] / scale };
            // His own side's horses near him are ridden round, not into (turning about at the gallop into the rank behind him).
            Horse horse = fighter.Mount;
            for (int i = 0; i < world.Horses.Count; i++)
            {
                Horse other = world.Horses[i];
                if (other == horse || other.Corner != horse.Corner || other.State != "up") continue;
                double[] gap = { me[0] - other.At[0], me[2] - other.At[1] };
                double apart = JsMath.Hypot(gap[0], gap[1]);
                if (apart > spec.Crowd || apart < 1e-6) continue;
                double weight = (1 - apart / spec.Crowd) * spec.CrowdPush;
                push = new[] { push[0] + (gap[0] / apart) * weight, push[1] + (gap[1] / apart) * weight };
            }
            Arena arena = world.Arena;
            double Wall(double offset, double half) => Js.Max(0, (Math.Abs(offset) - (half - spec.Wall)) / spec.Wall) * -Js.Sign(offset);
            push = new[] { push[0] + Wall(me[0], arena.HalfX), push[1] + Wall(me[2], arena.HalfZ) };
            return HeadingOf(push[0], push[1]);
        }

        // ---- riding.js:851 offTheLine, :859 clearShot, :887 bodyOf ---------------------------------------------------------------------------

        /// <summary>Off the horse's line (rad, + to his left, the bow side) the way to a point lies.</summary>
        public static double OffTheLine(Fighter fighter, double[] at)
        {
            double[] from = StandingAt(fighter);
            double off = HeadingOf(at[0] - from[0], at[2] - from[2]) - fighter.Mount.Yaw;
            off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
            return off;
        }

        /// <summary>No friend of his within `friend` m of the arrow's line, short of the mark or `beyond` m past it, now or `ahead` s on.</summary>
        public static bool ClearShot(AiData d, World world, Fighter fighter, Fighter target)
        {
            var spec = d.Riding.Riding.Archer;
            double[] from = Fighters.Point(fighter.X, P.Pelvis);
            double[] to = Fighters.Point(target.X, P.Pelvis);
            double[] line = { to[0] - from[0], 0, to[2] - from[2] };
            double length = Js.Or(JsMath.Hypot(line[0], line[2]), 1e-6);
            double[] unit = V3.Scale(line, 1 / length);
            // Where each of his own is now, and where he will be when the arrow goes (`ahead` s): clear of the line at both.
            double[] mine = GroundVelocity(fighter);
            double[] times = { 0, spec.Ahead };
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter mate = world.Fighters[i];
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out") continue;
                double[] now = StandingAt(mate);
                double[] theirs = GroundVelocity(mate);
                for (int k = 0; k < times.Length; k++)
                {
                    double t = times[k];
                    double[] offset = { now[0] + (theirs[0] - mine[0]) * t - from[0], 0, now[2] + (theirs[2] - mine[2]) * t - from[2] };
                    double along = V3.Dot(offset, unit);
                    // (Short of the mark, or beyond it within `beyond` m: an arrow that misses flies on.)
                    if (along > 0 && along < length + spec.Beyond && JsMath.Hypot(offset[0] - unit[0] * along, offset[2] - unit[2] * along) < spec.Friend) return false;
                }
            }
            return true;
        }

        /// <summary>bodyOf's `{ at, radius }`.</summary>
        public sealed class BodyOfMen
        {
            public double[] At;
            public double Radius;
        }

        /// <summary>
        /// The body of men a man stands in, as a horse archer rides round it: the middle of his side's men on foot within `body` m of him (or of
        /// him alone, a rider or a man on his own), and how far its furthest man stands from that middle (m).
        /// </summary>
        public static BodyOfMen BodyOf(AiData d, World world, Fighter man)
        {
            var spec = d.Riding.Riding.Archer;
            double[] at = StandingAt(man);
            if (man.Mount != null) return new BodyOfMen { At = at, Radius = 0 };
            var near = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == man.Corner && other.Mount == null && other.State != "out" && other.Fled != true
                    && JsMath.Hypot(other.X[P.Pelvis * 3] - at[0], other.X[P.Pelvis * 3 + 2] - at[2]) < spec.Body) near.Add(other);
            }
            double[] middle = { 0, 0, 0 };
            for (int i = 0; i < near.Count; i++)
                middle = new[] { middle[0] + near[i].X[P.Pelvis * 3] / near.Count, 0, middle[2] + near[i].X[P.Pelvis * 3 + 2] / near.Count };
            double radius = 0;
            for (int i = 0; i < near.Count; i++) radius = Js.Max(radius, JsMath.Hypot(near[i].X[P.Pelvis * 3] - middle[0], near[i].X[P.Pelvis * 3 + 2] - middle[2]));
            return new BodyOfMen { At = middle, Radius = radius };
        }

        // ---- riding.js:903 skirmish -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The horse archer: he rides round his man at a canter and shoots, never lets heavier men come to him, and wheels back once they are
        /// left behind (RIDING.archer).
        /// </summary>
        public static void Skirmish(AiData d, World world, Fighter fighter, Fighter opponent, StyleRanged gun, double distance, double[] along, RideGoalFn setGoal)
        {
            var spec = d.Riding.Riding.Archer;
            var mount = world.Tables.Config.World.Mount;
            Horse horse = fighter.Mount;
            RideOrNew(fighter);
            Ride ride = fighter.Ride;
            if (ride.Plan == null) DrawPass(d, world, ride, world.Time);
            List<Threat> threats = ThreatsTo(world, fighter, spec.Wary.Horse, spec.Wary.Foot, spec.Closing);
            double nearest = threats.Count > 0 ? threats[0].Distance : double.PositiveInfinity;
            if (threats.Count > 0)
            {
                ride.Away = true;
                ride.JsSet("away");
                ride.AwayUntil = world.Time + spec.Away;
                ride.JsSet("awayUntil");
            }
            else if (ride.Away == true && world.Time >= N(ride.AwayUntil) && ThreatsTo(world, fighter, spec.Wary.Horse + spec.Clear, spec.Wary.Foot + spec.Clear, spec.Closing).Count == 0)
            {
                ride.Away = false;
                ride.JsSet("away");
            }
            if (ride.Away == true)
            {
                // Off at the gallop, away from what is coming (the last way he had, once it is behind him and he has not yet the room to turn).
                if (threats.Count > 0)
                {
                    ride.AwayHeading = AwayFrom(d, world, fighter, threats);
                    ride.JsSet("awayHeading");
                }
                setGoal(ride.AwayHeading ?? horse.Yaw, horse.Paces.Gallop, double.PositiveInfinity);
            }
            else
            {
                // His ring round the body of men his man stands in, `standoff` m off its edge, the body on his left.
                BodyOfMen body = BodyOf(d, world, opponent);
                double radius = (body.Radius + spec.Standoff) * (1 + ride.Plan.Aim * spec.Spread);
                double[] to = { body.At[0] - horse.At[0], body.At[2] - horse.At[1] };
                double apart = Js.Or(JsMath.Hypot(to[0], to[1]), 1e-6);
                double toward = HeadingOf(to[0], to[1]);
                setGoal(RingHeading(d, toward, apart, radius, null, spec.Inward, spec.Approach), horse.Paces.Canter, double.PositiveInfinity);
            }
            // The shot: any man in range within the sweep of his bow arm; his own man first, else whoever is nearest of those he can.
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            bool Reachable(Fighter other)
            {
                if (other.Corner == fighter.Corner || other.State != "up" || other.Fled == true) return false;
                double[] mark = Arms.AimPoint(world.Tables, world.Memo, other, "body");
                double[] from = Fighters.Point(fighter.X, P.Pelvis);
                if (JsMath.Hypot(mark[0] - from[0], mark[2] - from[2]) > spec.Range) return false;
                double off = OffTheLine(fighter, mark);
                return off <= mount.Twist + spec.Arc.Left && off >= -spec.Arc.Right && ClearShot(d, world, fighter, other);
            }
            Fighter target = Reachable(opponent) ? opponent : null;
            if (target == null)
            {
                double best = double.PositiveInfinity;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (other == opponent || !Reachable(other)) continue;
                    double apart = BearingOf(StandingAt(fighter), StandingAt(other)).Distance;
                    if (apart < best)
                    {
                        best = apart;
                        target = other;
                    }
                }
            }
            if (target == null) return;
            string zone = world.Rng.Next() < N(gun.HeadShare) ? "head" : "body";
            // (Turned to his mark for the shot: the punch's target is who it is aimed at.)
            if (target != opponent)
            {
                fighter.Focus = target.Id;
                fighter.JsSet("focus");
            }
            if (IntentFns.ThrowPunch(world, fighter, gun.Move ?? "loose", zone))
            {
                fighter.Punch.Quick = true;
                fighter.Cooldown = gun.Between[0] + world.Rng.Next() * gun.Between[1];
                fighter.JsSet("cooldown");
                ride.ShotAt = world.Time;
                ride.JsSet("shotAt");
                ride.Nearest = nearest;
                ride.JsSet("nearest");
            }
        }

        // ---- riding.js:972 resupply ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Out of arrows, back to his side's train for a fresh quiver: there, slowed to a stand, it takes him `resupply.seconds` s. Still kept
        /// clear of anyone coming at him on the way.
        /// </summary>
        public static void Resupply(AiData d, World world, Fighter fighter, RideGoalFn setGoal, double dt)
        {
            var spec = d.Riding.Riding.Archer;
            Horse horse = fighter.Mount;
            Train train = TrainOf(world, fighter.Corner);
            Bearing there = BearingOf(StandingAt(fighter), new[] { train.At[0], 0, train.At[1] });
            List<Threat> threats = ThreatsTo(world, fighter, spec.Wary.Horse, spec.Wary.Foot, spec.Closing);
            if (threats.Count > 0 && there.Distance > spec.Resupply.Radius)
            {
                setGoal(AwayFrom(d, world, fighter, threats), horse.Paces.Gallop, double.PositiveInfinity);
                return;
            }
            if (there.Distance > spec.Resupply.Radius)
            {
                fighter.Refilling = 0;
                fighter.JsSet("refilling");
                // (The last stretch at a trot straight in: the train stands near the floor's end, where a rider would otherwise be turned back off it.)
                if (there.Distance > spec.Resupply.Near) setGoal(there.Heading, horse.Paces.Gallop, double.PositiveInfinity);
                else GoalOf(horse, there.Heading, horse.Paces.Trot);
                return;
            }
            setGoal(horse.Yaw, 0, double.PositiveInfinity);
            fighter.Refilling = (fighter.Refilling ?? 0) + dt;
            fighter.JsSet("refilling");
            if (fighter.Refilling < spec.Resupply.Seconds) return;
            fighter.Refilling = 0;
            fighter.JsSet("refilling");
            fighter.Arrows = Ranged.AmmoCarried(fighter);
            fighter.JsSet("arrows");
            fighter.Resupplied = (fighter.Resupplied ?? 0) + 1;
            fighter.JsSet("resupplied");
            fighter.Weapon.Spent = false;
            fighter.Weapon.JsSet("spent");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "resupplied", Fighter = fighter.Id, Effects = new List<string> { "a fresh quiver from the train" } });
        }
    }
}
