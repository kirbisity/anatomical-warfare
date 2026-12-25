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
        public struct Threat
        {
            public Fighter Other;
            public double Distance;
            /// <summary>`unit`'s x and z (its y is 0).</summary>
            public double UnitX, UnitZ;
        }

        // ---- riding.js:788 standingAt, :798 threatsTo, :825 awayFrom -------------------------------------------------------------------------

        /// <summary>Where a man stands on the floor (his horse's place, if he rides).</summary>
        public static double[] StandingAt(Fighter fighter) =>
            fighter.Mount != null ? new[] { fighter.Mount.At[0], 0, fighter.Mount.At[1] } : Fighters.Point(fighter.X, P.Pelvis);

        /// <summary>StandingAt's x and z, no array made.</summary>
        private static void Stands(Fighter fighter, out double x, out double z)
        {
            x = fighter.Mount != null ? fighter.Mount.At[0] : fighter.X[P.Pelvis * 3];
            z = fighter.Mount != null ? fighter.Mount.At[1] : fighter.X[P.Pelvis * 3 + 2];
        }

        /// <summary>GroundVelocity's x and z.</summary>
        private static void Goes(Fighter fighter, out double x, out double z)
        {
            if (fighter.Mount == null) { x = fighter.RootVelocity[0]; z = fighter.RootVelocity[1]; return; }
            double[] velocity = fighter.Mount.Velocity;
            x = velocity != null ? velocity[0] : 0;
            z = velocity != null ? velocity[2] : 0;
        }

        /// <summary>
        /// The enemies a horse archer will not let come to him: riders within `waryHorse` m closing on him faster than `closing` m/s (or near
        /// enough that they need not), men on foot within `waryFoot` m; nearest first (spec.wary and spec.closing, passed as numbers).
        /// </summary>
        public static List<Threat> ThreatsTo(World world, Fighter fighter, double waryHorse, double waryFoot, double closing, bool wider = false)
        {
            Stands(fighter, out double meX, out double meZ);
            Goes(fighter, out double mineX, out double mineZ);
            // (One of the world's two lists: `wider`, the look past the first's, which is still being read.)
            AiScratch scratch = world.Engine.Ai.Scratch;
            List<Threat> threats = wider ? scratch.ThreatsWider : scratch.Threats;
            threats.Clear();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == fighter.Corner || other.State != "up" || other.Fled == true || other.Panicked == true) continue;
                Stands(other, out double atX, out double atZ);
                double awayX = meX - atX, awayZ = meZ - atZ;
                double distance = Js.Or(JsMath.Hypot(awayX, awayZ), 1e-6);
                double unitX = awayX * (1 / distance), unitZ = awayZ * (1 / distance);
                if (other.Mount != null)
                {
                    if (other.Mount.State != "up" || distance > waryHorse) continue;
                    Goes(other, out double goesX, out double goesZ);
                    double closes = (goesX - mineX) * unitX + (goesZ - mineZ) * unitZ;
                    if (closes < closing && distance > waryHorse * 0.4) continue;
                }
                else if (distance > waryFoot) continue;
                threats.Add(new Threat { Other = other, Distance = distance, UnitX = unitX, UnitZ = unitZ });
            }
            Js.StableSort(threats, (a, b) => a.Distance - b.Distance, ref scratch.ThreatsFrom, ref scratch.ThreatsTo);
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
                push = new[] { push[0] + threat.UnitX * weight, push[1] + threat.UnitZ * weight };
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
            Stands(fighter, out double fromX, out double fromZ);
            double off = HeadingOf(at[0] - fromX, at[2] - fromZ) - fighter.Mount.Yaw;
            off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
            return off;
        }

        /// <summary>No friend of his within `friend` m of the arrow's line, short of the mark or `beyond` m past it, now or `ahead` s on.</summary>
        public static bool ClearShot(AiData d, World world, Fighter fighter, Fighter target)
        {
            var spec = d.Riding.Riding.Archer;
            // (V3's Scale and Dot in numbers, term by term: asked of every man of his side for every mark he might shoot at.)
            double fromX = fighter.X[P.Pelvis * 3], fromZ = fighter.X[P.Pelvis * 3 + 2];
            double lineX = target.X[P.Pelvis * 3] - fromX, lineZ = target.X[P.Pelvis * 3 + 2] - fromZ;
            double length = Js.Or(JsMath.Hypot(lineX, lineZ), 1e-6);
            double unitX = lineX * (1 / length), unitZ = lineZ * (1 / length);
            // Where each of his own is now, and where he will be when the arrow goes (`ahead` s): clear of the line at both.
            Goes(fighter, out double mineX, out double mineZ);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter mate = world.Fighters[i];
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out") continue;
                Stands(mate, out double nowX, out double nowZ);
                Goes(mate, out double theirsX, out double theirsZ);
                for (int k = 0; k < 2; k++)
                {
                    double t = k == 0 ? 0 : spec.Ahead;
                    double offsetX = nowX + (theirsX - mineX) * t - fromX, offsetZ = nowZ + (theirsZ - mineZ) * t - fromZ;
                    double along = offsetX * unitX + offsetZ * unitZ;
                    // (Short of the mark, or beyond it within `beyond` m: an arrow that misses flies on.)
                    if (along > 0 && along < length + spec.Beyond && JsMath.Hypot(offsetX - unitX * along, offsetZ - unitZ * along) < spec.Friend) return false;
                }
            }
            return true;
        }

        /// <summary>bodyOf's `{ at, radius }`.</summary>
        public struct BodyOfMen
        {
            /// <summary>`at`'s x and z.</summary>
            public double X, Z;
            public double Radius;
        }

        /// <summary>
        /// The body of men a man stands in, as a horse archer rides round it: the middle of his side's men on foot within `body` m of him (or of
        /// him alone, a rider or a man on his own), and how far its furthest man stands from that middle (m).
        /// </summary>
        public static BodyOfMen BodyOf(AiData d, World world, Fighter man)
        {
            var spec = d.Riding.Riding.Archer;
            Stands(man, out double atX, out double atZ);
            if (man.Mount != null) return new BodyOfMen { X = atX, Z = atZ, Radius = 0 };
            var near = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == man.Corner && other.Mount == null && other.State != "out" && other.Fled != true
                    && JsMath.Hypot(other.X[P.Pelvis * 3] - atX, other.X[P.Pelvis * 3 + 2] - atZ) < spec.Body) near.Add(other);
            }
            double middleX = 0, middleZ = 0;
            for (int i = 0; i < near.Count; i++)
            {
                middleX = middleX + near[i].X[P.Pelvis * 3] / near.Count;
                middleZ = middleZ + near[i].X[P.Pelvis * 3 + 2] / near.Count;
            }
            double radius = 0;
            for (int i = 0; i < near.Count; i++) radius = Js.Max(radius, JsMath.Hypot(near[i].X[P.Pelvis * 3] - middleX, near[i].X[P.Pelvis * 3 + 2] - middleZ));
            return new BodyOfMen { X = middleX, Z = middleZ, Radius = radius };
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
                ride.AwayUntil = world.Time + spec.Away;
            }
            else if (ride.Away == true && world.Time >= N(ride.AwayUntil) && ThreatsTo(world, fighter, spec.Wary.Horse + spec.Clear, spec.Wary.Foot + spec.Clear, spec.Closing, true).Count == 0)
            {
                ride.Away = false;
            }
            if (ride.Away == true)
            {
                // Off at the gallop, away from what is coming (the last way he had, once it is behind him and he has not yet the room to turn).
                if (threats.Count > 0)
                {
                    ride.AwayHeading = AwayFrom(d, world, fighter, threats);
                }
                setGoal(ride.AwayHeading ?? horse.Yaw, horse.Paces.Gallop, double.PositiveInfinity);
            }
            else
            {
                // His ring round the body of men his man stands in, `standoff` m off its edge, the body on his left.
                BodyOfMen body = BodyOf(d, world, opponent);
                double radius = (body.Radius + spec.Standoff) * (1 + ride.Plan.Aim * spec.Spread);
                double toX = body.X - horse.At[0], toZ = body.Z - horse.At[1];
                double apart = Js.Or(JsMath.Hypot(toX, toZ), 1e-6);
                double toward = HeadingOf(toX, toZ);
                setGoal(RingHeading(d, toward, apart, radius, null, spec.Inward, spec.Approach), horse.Paces.Canter, double.PositiveInfinity);
            }
            // The shot: any man in range within the sweep of his bow arm; his own man first, else whoever is nearest of those he can.
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            if (fighter.Punch != null || fighter.Cooldown > 0) return;
            bool Reachable(Fighter other)
            {
                if (other.Corner == fighter.Corner || other.State != "up" || other.Fled == true) return false;
                V3Pool v = world.Engine.Physics.Vec;
                int slots = v.Mark();
                double[] mark = Arms.AimPoint(world.Tables, world.Memo, other, "body", null, v);
                bool far = JsMath.Hypot(mark[0] - fighter.X[P.Pelvis * 3], mark[2] - fighter.X[P.Pelvis * 3 + 2]) > spec.Range;
                double off = far ? 0 : OffTheLine(fighter, mark);
                v.Release(slots);
                if (far) return false;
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
                ride.Nearest = nearest;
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
                // (The last stretch at a trot straight in: the train stands near the floor's end, where a rider would otherwise be turned back off it.)
                if (there.Distance > spec.Resupply.Near) setGoal(there.Heading, horse.Paces.Gallop, double.PositiveInfinity);
                else GoalOf(horse, there.Heading, horse.Paces.Trot);
                return;
            }
            setGoal(horse.Yaw, 0, double.PositiveInfinity);
            fighter.Refilling = (fighter.Refilling ?? 0) + dt;
            if (fighter.Refilling < spec.Resupply.Seconds) return;
            fighter.Refilling = 0;
            fighter.Arrows = Ranged.AmmoCarried(fighter);
            fighter.JsSet("arrows");
            fighter.Resupplied = (fighter.Resupplied ?? 0) + 1;
            fighter.Weapon.Spent = false;
            fighter.Weapon.JsSet("spent");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "resupplied", Fighter = fighter.Id, Effects = new List<string> { "a fresh quiver from the train" } });
        }
    }
}
