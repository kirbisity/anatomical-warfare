// src/riding.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line, in the source's order. Tables:
// d.Riding (RIDING), world.Tables / t (WORLD). The draws are the world's generator (world.Rng).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class RidingFns
    {
        // ---- riding.js:174 groundVelocity, :184 drawPass, :192 keepPatience --------------------------------------------------------------

        /// <summary>His velocity over the ground (x, y, z): his horse's, or his root's.</summary>
        public static double[] GroundVelocity(Fighter fighter)
        {
            if (fighter.Mount != null) return fighter.Mount.Velocity ?? new double[] { 0, 0, 0 };
            return new[] { fighter.RootVelocity[0], 0, fighter.RootVelocity[1] };
        }

        /// <summary>A pass's plan drawn (RIDING.noise): its aim off the man, its side, its pace, and the pause before it.</summary>
        public static void DrawPass(AiData d, World world, Ride ride, double now)
        {
            Rng random = world.Rng;
            var noise = d.Riding.Riding.Noise;
            double aim = (random.Next() * 2 - 1) * noise.Aim;
            double side = random.Next() < 0.5 ? -1 : 1;
            double pace = 1 - random.Next() * noise.Pace;
            ride.Plan = new RidePlan { Aim = aim, Side = side, Pace = pace };
            ride.JsSet("plan");
            ride.HoldUntil = now + random.Next() * noise.Pause;
            ride.JsSet("holdUntil");
        }

        /// <summary>Whether his patience with passes that come to nothing is out (RIDING.patience): counted from his last blow that did.</summary>
        public static bool KeepPatience(AiData d, World world, Fighter fighter, Ride ride)
        {
            double made = fighter.Stats.Landed + fighter.Stats.Blocked + fighter.Stats.StruckHorse;
            if (ride.Made == null || made != ride.Made.Value)
            {
                ride.Made = made;
                ride.Since = world.Time;
                ride.Passes = 0;
            }
            var patience = d.Riding.Riding.Patience;
            return ride.Passes >= patience.Passes || world.Time - ride.Since > patience.Seconds;
        }

        // ---- riding.js:276 roundOwnFoot --------------------------------------------------------------------------------------------------

        /// <summary>
        /// A point to ride for round his own men on foot in the way to `target` (RIDING.flank): past the last of them before a gap a horse goes
        /// through, the nearer way (kept a while once chosen: ride.flank), or null with the way clear.
        /// </summary>
        public static double[] RoundOwnFoot(AiData d, World world, Fighter fighter, double[] me, double[] target)
        {
            var spec = d.Riding.Riding.Flank;
            Ride ride = fighter.Ride;
            Flank kept = ride?.Flank;
            double corridor = spec.Corridor + (kept != null ? spec.Margin : 0);
            double[] to = { target[0] - me[0], target[2] - me[2] };
            double length = JsMath.Hypot(to[0], to[1]);
            if (length < spec.From)
            {
                if (ride != null)
                {
                    ride.Flank = null;
                    ride.JsSet("flank");
                }
                return null;
            }
            double[] along = { to[0] / length, to[1] / length };
            double[] left = { -along[1], along[0] };
            var across = new List<double>();
            bool blocked = false;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Mount != null || man.Corner != fighter.Corner || man.State != "up" || man.Dormant == true || man.Hidden == true) continue;
                double dx = man.X[P.Pelvis * 3] - me[0];
                double dz = man.X[P.Pelvis * 3 + 2] - me[2];
                double forward = dx * along[0] + dz * along[1];
                if (forward < 1 || forward > length + 1) continue;
                double side = dx * left[0] + dz * left[1];
                across.Add(side);
                if (Math.Abs(side) < corridor) blocked = true;
            }
            if (!blocked)
            {
                if (ride != null)
                {
                    ride.Flank = null;
                    ride.JsSet("flank");
                }
                return null;
            }
            Js.StableSort(across, (a, b) => a - b);
            Func<double, double> edge = (sign) =>
            {
                double reached = sign > 0 ? double.NegativeInfinity : double.PositiveInfinity;
                for (int i = 0; i < across.Count; i++)
                    if (Math.Abs(across[i]) < corridor) reached = sign > 0 ? Js.Max(reached, across[i]) : Js.Min(reached, across[i]);
                for (;;)
                {
                    bool any = false;
                    double next = sign > 0 ? double.NegativeInfinity : double.PositiveInfinity;
                    for (int i = 0; i < across.Count; i++)
                    {
                        double side = across[i];
                        if (!(sign * (side - reached) > 0 && sign * (side - reached) < spec.Hole)) continue;
                        any = true;
                        next = sign > 0 ? Js.Max(next, side) : Js.Min(next, side);
                    }
                    if (!any) return reached + sign * spec.Margin;
                    reached = next;
                }
            };
            double wayRight = edge(1);
            double wayLeft = edge(-1);
            double sign = Math.Abs(wayRight) <= Math.Abs(wayLeft) ? 1 : -1;
            if (kept != null && world.Time - kept.At < spec.Keep && Math.Abs(kept.Sign == 1 ? wayRight : wayLeft) < spec.Switch * Math.Abs(kept.Sign == 1 ? wayLeft : wayRight)) sign = kept.Sign;
            if (ride != null && (kept == null || kept.Sign != sign))
            {
                ride.Flank = new Flank { Sign = sign, At = world.Time };
            }
            double offset = sign == 1 ? wayRight : wayLeft;
            return new[] { target[0] + left[0] * offset, 0, target[2] + left[1] * offset };
        }

        // ---- riding.js:327 wheelPace, :411 swordSide, :582 markZone, :734 chargePace, :1130 holdWing ------------------------------------------

        /// <summary>The pace he wheels at to turn within `distance` (RIDING.wheel.room of it): slowed by 0.85 a time, to `slowest`.</summary>
        public static double WheelPace(AiData d, Tables t, Horse horse, double distance)
        {
            var wheel = d.Riding.Riding.Wheel;
            double room = distance * wheel.Room;
            double pace = t.Config.World.Mount.TurnSpeed;
            while (pace > wheel.Slowest && Mounted.TurnRadius(horse, pace) > room) pace = Js.Max(wheel.Slowest, pace * 0.85);
            return pace;
        }

        /// <summary>His sword arm's side: -1 with his weapon in his left hand, else 1.</summary>
        public static double SwordSide(Fighter fighter) => (fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Main : "r") == "l" ? -1 : 1;

        /// <summary>Where a rider aims at his man: a horse's body, a man's head, or (a bolted arm at a man on foot) the legs.</summary>
        public static string MarkZone(Fighter opponent, Fighter rider = null)
        {
            if (rider != null && rider.Body.Gear.Bolted && opponent.Mount == null) return "legs";
            return opponent.Mount != null ? "body" : "head";
        }

        /// <summary>His horse's pace in a charge (RIDING.wind): a gallop fresh, kept for less of the way as it tires, a canter before.</summary>
        public static double ChargePace(AiData d, Horse horse, double distance)
        {
            var spec = d.Riding.Riding.Wind;
            double tire = horse.Tire;
            if (tire <= spec.Fresh) return horse.Paces.Gallop;
            double within = spec.GallopWithin * Js.Max(spec.Least, 1 - (tire - spec.Fresh) / (1 - spec.Fresh));
            return distance <= within ? horse.Paces.Gallop : horse.Paces.Canter;
        }

        // ---- riding.js:207 reinFrom (B10a) --------------------------------------------------------------------------------------------------

        /// <summary>
        /// riding.js:207 reinFrom: a rider held from going nearer the enemy (ai.js keepWithHisMen: a leader out ahead of his men): of the way his
        /// horse is set to go, the part towards them (`toward`, [x, z], a unit way) is taken out, and he rides on across it at the pace he had;
        /// set to ride straight at them, he reins in to a stand.
        /// </summary>
        public static void ReinFrom(World world, Fighter fighter, double[] toward)
        {
            Horse horse = fighter.Mount;
            if (horse?.Goal == null) return;
            double[] way = AheadOf(horse.Goal.Heading);
            double into = way[0] * toward[0] + way[2] * toward[1];
            if (into <= 0) return;
            double[] across = { way[0] - into * toward[0], way[2] - into * toward[1] };
            if (JsMath.Hypot(across[0], across[1]) < 0.2)
            {
                horse.Goal = new Goal { Heading = horse.Goal.Heading, Speed = 0 };
                horse.JsSet("goal");
                return;
            }
            horse.Goal = new Goal { Heading = Mounted.SteerInside(world, horse, HeadingOf(across[0], across[1])), Speed = horse.Goal.Speed };
            horse.JsSet("goal");
        }

        /// <summary>A wing of horse held on the flank: his horse stands, facing as it is.</summary>
        public static void HoldWing(Fighter fighter, double now)
        {
            Horse horse = fighter.Mount;
            horse.GoalAt = now;
            horse.JsSet("goalAt");
            horse.Goal = new Goal { Heading = horse.Yaw, Speed = 0 };
            horse.JsSet("goal");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.JsSet("move");
        }
    }
}
