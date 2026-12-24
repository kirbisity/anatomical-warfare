// src/physics/footing.js (slice C7.3a), whole: footing on a body (WORLD.bodyFooting): a man's foot or a horse's hoof coming down on a man on
// the floor. No module state. physics.js's lyingOnFloor, crashOf, crashHarm (C7.4a: Contacts) and floorUnder (C7.2: GroundContact) are
// called; rising.js riseForces (C7.5a) is reached through a placeholder (RootsFeetPlaceholders) until the lead joins it; capsules,
// capsuleEnds (Capsules.cs) and fall (Balance.cs) are this slice's. treadOn's `by` is crashHarm's striker (`{ key, soft }`: CrashStriker).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// partUnder's answer (footing.js:79): the man, the part's key, the sole's height off the floor on it, the surface's outward normal there,
    /// the contact point, the part's radius, its height off the floor at its underside, and its velocity. Made fresh, never stored.
    /// </summary>
    public sealed class Underfoot
    {
        public Fighter Fighter;
        public string Key;
        public double Height;
        public double[] Normal;
        public double[] Point;
        public double Radius;
        public double Bottom;
        public double[] Velocity;
    }

    /// <summary>treadOn's answer (footing.js:120): `{ flattened, impulse, harm }` (harm: the crash event, or null if it did no harm).</summary>
    public sealed class Tread
    {
        public bool Flattened;
        public double Impulse;
        public SimEvent Harm;
    }

    /// <summary>footingOn's answer (footing.js:159): `{ knock, slipped, height, size }`.</summary>
    public sealed class FootingFound
    {
        public double[] Knock;
        public bool Slipped;
        public double Height;
        public double Size;
    }

    public static class Footing
    {
        /// <summary>lyingLow(fighter): a man on the floor: on his hands and knees crawling, or lying there come to rest.</summary>
        public static bool LyingLow(Config config, MemoTables memo, Fighter fighter) => (fighter.Crawling == true && fighter.State == FighterStates.Up) || Contacts.LyingOnFloor(config, memo, fighter, "trunk");

        /// <summary>The mass (kg) of a man that moves as one in a crash (WORLD.balance `massShare` of him).</summary>
        private static double WholeOf(Config config, Fighter fighter) => config.World.Balance.MassShare * fighter.Body.MassKg.Value;

        /// <summary>
        /// partUnder(fighters, near, x, z, sole, skip, legLength = Infinity): the part of a man on the floor that a sole of radius `sole` (m) coming
        /// down at (x, z) lands on: of the men in `fighters` (any the `skip` test leaves; `near` the indices to look at, or null for all), the part
        /// whose rounded top is highest there, at least WORLD.bodyFooting `least` off the floor and no higher than `most` of `legLength`. Null if
        /// it comes down on the floor.
        /// </summary>
        public static Underfoot PartUnder(Tables tables, MemoTables memo, List<Fighter> fighters, List<double> near, double x, double z, double sole, Func<Fighter, bool> skip, double legLength = double.PositiveInfinity, Fighter but = null)
        {
            Config config = tables.Config;
            CfgWorldBodyFooting spec = config.World.BodyFooting;
            double highest = spec.Most * legLength;
            double reach = config.World.BodyReach + sole;
            Underfoot best = null;
            int count = near != null ? near.Count : fighters.Count;
            for (int k = 0; k < count; k += 1)
            {
                int at = near != null ? (int)near[k] : k;
                Fighter fighter = at < fighters.Count ? fighters[at] : null;
                if (fighter == null || fighter.Mount != null || fighter == but || (skip != null && skip(fighter))) continue;
                int pelvis = P.Pelvis * 3;
                if (Math.Abs(fighter.X[pelvis] - x) > reach || Math.Abs(fighter.X[pelvis + 2] - z) > reach) continue;
                if (!LyingLow(config, memo, fighter)) continue;
                List<CapsuleCacheList> list = Capsules.Of(tables, fighter);
                for (int c = 0; c < list.Count; c += 1)
                {
                    CapsuleCacheList capsule = list[c];
                    double[][] ends = Capsules.CapsuleEnds(fighter, capsule);
                    double[] a = ends[0], b = ends[1];
                    double ax = b[0] - a[0];
                    double az = b[2] - a[2];
                    double span = ax * ax + az * az;
                    double t = span > 1e-9 ? Js.Max(0, Js.Min(1, ((x - a[0]) * ax + (z - a[2]) * az) / span)) : 0;
                    double[] axis = { a[0] + ax * t, a[1] + (b[1] - a[1]) * t, a[2] + az * t };
                    double radius = capsule.Radius * (capsule.Key == "head" ? fighter.Body.Gear.HeadBulk : 1); // census: always a number (`?? 1` moot)
                    double R = radius + sole;
                    double off = JsMath.Hypot(x - axis[0], z - axis[2]);
                    if (off >= R) continue;
                    double floor = GroundContact.FloorUnder(config, fighter.Arena, axis[2], axis[0], axis[1], memo);
                    double rise = JsMath.Sqrt(R * R - off * off);
                    double height = axis[1] + rise - sole - floor;
                    if (height < spec.Least || height > highest || (best != null && height <= best.Height)) continue;
                    double[] normal = { (x - axis[0]) / R, rise / R, (z - axis[2]) / R };
                    double[] velocity = V3.Scale(V3.Add(ParticleVelocity(fighter, (int)capsule.A), ParticleVelocity(fighter, (int)capsule.B)), 0.5);
                    best = new Underfoot { Fighter = fighter, Key = capsule.Key, Height = height, Normal = normal, Point = V3.Add(axis, V3.Scale(normal, radius)), Radius = radius, Bottom = axis[1] - radius - floor, Velocity = velocity };
                }
            }
            return best;
        }

        private static double[] ParticleVelocity(Fighter fighter, int index) => new[] { fighter.V[index * 3], fighter.V[index * 3 + 1], fighter.V[index * 3 + 2] };

        /// <summary>holdsUnder(fighter, load): whether a crawler holds `load` N on him on his hands and knees (his own weight with it): what his limbs push, yielding.</summary>
        public static bool HoldsUnder(World world, Fighter fighter, double load)
        {
            Config config = world.Tables.Config;
            RiseForcesFound forces = RootsFeetPlaceholders.RiseForces(world, fighter, Js.Max(0, fighter.MotorScale));
            double support = config.World.Jump.Land.Eccentric * (forces.ArmL + forces.ArmR + config.World.Rise.KneeShare * (forces.LegL + forces.LegR));
            return support >= forces.Weight + load;
        }

        /// <summary>
        /// treadOn(world, under, { mass, speed, weight, source = null, hard = 1, reason, by = null, face = null }): a sole of `mass` kg behind it
        /// coming down at `speed` m/s on `under`, with `weight` N of the stepper's weight on it: a crawler pressed flat if he cannot hold it, and the
        /// blunt crash on the part (crashHarm).
        /// </summary>
        public static Tread TreadOn(World world, Underfoot under, double mass, double speed, double weight, string reason, Fighter source = null, double hard = 1, CrashStriker by = null, double? face = null)
        {
            Config config = world.Tables.Config;
            Fighter man = under.Fighter;
            double whole = WholeOf(config, man);
            double restitution = config.World.Crash.Restitution;
            double held = Contacts.CrashOf(config, mass, whole, speed).Impulse;
            bool flattened = false;
            if (man.Crawling == true && man.State == FighterStates.Up)
            {
                double peak = ((Math.PI / 2) * held) / config.World.Crash.ContactSeconds;
                if (!HoldsUnder(world, man, weight + peak))
                {
                    Balance.Fall(world, man, reason);
                    flattened = true;
                }
            }
            // Caught between the sole and the floor, it stops all that comes down on it; a back held up gives under it.
            bool backed = flattened || under.Bottom < config.World.Crash.Lying;
            double impulse = backed ? mass * speed * (1 + restitution) : held;
            SimEvent harm = speed > 0
                ? Contacts.CrashHarm(world, man, under.Key, impulse, whole, impulse / whole, (impulse * impulse) / (2 * whole), under.Point, new double[] { 0, -1, 0 }, source, hard, false, by, face, backed ? mass : (mass * whole) / (mass + whole))
                : null;
            return new Tread { Flattened = flattened, Impulse = impulse, Harm = harm };
        }

        /// <summary>
        /// footingOn(under, { leg, velocity, legLength, mass, flattened }): the footing a sole finds on `under`: the speed change (m/s, a level world
        /// vector) it gives the stepper's hips. `leg` the unit vector from his hip to the sole, `velocity` his own, `mass` his (kg).
        /// </summary>
        public static FootingFound FootingOn(Config config, Underfoot under, double[] leg, double[] velocity, double legLength, double mass, bool flattened)
        {
            CfgWorldBodyFooting spec = config.World.BodyFooting;
            // Pressed flat, the body is no higher than its own thickness, and still under him.
            double height = flattened ? Js.Min(under.Height, 2 * under.Radius) : under.Height;
            double[] n = under.Normal;
            double[] knock = { 0, 0, 0 };
            // The vault: the hips' level speed checked by the height over the leg's length.
            double vault = Js.Min(1, height / legLength);
            knock[0] -= velocity[0] * vault;
            knock[2] -= velocity[2] * vault;
            // The leg's line against the surface: past the grip it slides off.
            double into = -V3.Dot(leg, n);
            double across = JsMath.Sqrt(Js.Max(0, 1 - into * into));
            double tan = into > 1e-6 ? across / into : double.PositiveInfinity;
            bool slipped = false;
            if (tan > spec.Grip)
            {
                slipped = true;
                double slide = JsMath.Sqrt(2 * config.World.Gravity * height * Js.Max(0, 1 - spec.Grip / tan));
                // Along the surface, the way the leg drives: the foot goes that way, his hips the other.
                double[] along = V3.Sub(leg, V3.Scale(n, V3.Dot(leg, n)));
                double size = V3.Length(along);
                if (size > 1e-6)
                {
                    knock[0] -= (slide * along[0]) / size;
                    knock[2] -= (slide * along[2]) / size;
                }
            }
            else if (!flattened)
            {
                // A body that holds moves on under the foot: he is carried with it by its share of the two masses.
                double share = WholeOf(config, under.Fighter) / (WholeOf(config, under.Fighter) + config.World.Balance.MassShare * mass);
                knock[0] += under.Velocity[0] * share;
                knock[2] += under.Velocity[2] * share;
            }
            return new FootingFound { Knock = knock, Slipped = slipped, Height = height, Size = JsMath.Hypot(knock[0], knock[2]) };
        }
    }
}
