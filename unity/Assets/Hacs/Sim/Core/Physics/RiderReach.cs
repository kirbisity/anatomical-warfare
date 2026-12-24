// Slice A2 (C7.1d): the rider's reach and the loose things on the floor (src/physics.js): shedStandard :2768, layWeapon :2787,
// nearestOpponent :2835, couchedGap :2897, couchedNear :2911, inRiderArc :2931, and crossingTools :4228 (the object planCrossing gets:
// StepOver.cs ICrossingTools).
// Content names held here (ENGINE-ARCHITECTURE rule 4; scratchpad/a2/DISPATCH.md): debris kind 'weapon', event kind 'disarmed', the arm sides
// 'l' and 'r', the body segment 'trunk'.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class RiderReach
    {
        private static double N(double? x) => x ?? double.NaN;

        private static double[] Point(double[] array, int index) => Fighters.Point(array, index);

        /// <summary>`world.fighters[index]`: null for an index that is none.</summary>
        private static Fighter FighterAt(World world, double? index)
        {
            if (!index.HasValue) return null;
            double at = index.Value;
            if (!(at >= 0) || at >= world.Fighters.Count || at != System.Math.Floor(at)) return null;
            return world.Fighters[(int)at];
        }

        /// <summary>shedStandard(world, fighter) (physics.js:2768): a worn standard come loose from a fallen leader's back, on the floor; null if
        /// none, or shed already.</summary>
        public static Debris ShedStandard(World world, Fighter fighter)
        {
            WornStandard worn = fighter.WornStandard;
            if (worn == null || worn.Shed == true) return null;
            worn.Shed = true;
            WeaponSpec spec = world.Tables.Weapons.Weapons[worn.Kind];
            var debris = new Debris
            {
                Id = world.Debris.Count, Kind = "weapon", Weapon = worn.Kind, Owner = fighter.Id, Colour = worn.Colour,
                X = V3.Add(Point(fighter.X, P.Neck), new double[] { 0, 0.2, 0 }),
                V = Point(fighter.V, P.Neck), Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, new double[] { 0, 1, 0 }), Spin = new double[] { 1.5, 0, 1 },
                Radius = N(spec.Radius) * 1.6, Axis = new double[] { 0, 1, 0 }, Half = (N(spec.Length) + N(spec.Handle)) / 2, Resting = false,
            };
            world.Debris.Add(debris);
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "disarmed", Fighter = fighter.Id, Weapon = worn.Kind, Point = debris.X,
                Effects = A2Pending.One("the " + spec.Label.ToLowerInvariant() + " falls"),
            });
            return debris;
        }

        /// <summary>layWeapon(world, kind, at, { offered, height, yaw }) (physics.js:2787): a weapon laid on the floor by no one (`owner: null`;
        /// `offered`, one laid out to be taken: true, else undefined), at [x, z] on the floor there, turned to `yaw`.</summary>
        public static Debris LayWeapon(World world, string kind, double[] at, bool offered = false, double height = 0.25, double yaw = 0)
        {
            WeaponSpec spec = world.Tables.Weapons.Weapons[kind];
            double floor = world.Arena?.Terrain != null ? Terrain.FloorAt(world.Arena.Terrain, at[0], at[1], 5) : 0;
            var debris = new Debris
            {
                Id = world.Debris.Count, Kind = "weapon", Weapon = kind, Owner = null, X = new[] { at[0], (Finite(floor) ? floor : 0) + height, at[1] },
                V = new double[] { 0, 0, 0 }, Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, new[] { JsMath.Cos(yaw), 0, -JsMath.Sin(yaw) }), Spin = new double[] { 0, 0, 0 },
                Radius = N(spec.Radius) * 1.6, Axis = new double[] { 0, 1, 0 }, Half = (N(spec.Length) + N(spec.Handle)) / 2, Resting = false,
                Offered = offered ? true : (bool?)null,
            };
            world.Debris.Add(debris);
            return debris;
        }

        // Number.isFinite.
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // How far a man hostile to `_fighter` and still in the fight is from him, hips to hips; Infinity for any other.
        private readonly struct HostileNear : CrowdGridFns.ICrowdMeasure
        {
            private readonly Fighter _fighter;
            private readonly double _x, _y, _z;

            public HostileNear(Fighter fighter)
            {
                _fighter = fighter;
                _x = fighter.X[P.Pelvis * 3];
                _y = fighter.X[P.Pelvis * 3 + 1];
                _z = fighter.X[P.Pelvis * 3 + 2];
            }

            public double Of(ICrowdFighter other)
            {
                var man = (Fighter)other;
                if (!(IntentFns.Hostile(man, _fighter) && IntentFns.InFight(man))) return double.PositiveInfinity;
                // (V3.Length(V3.Sub(Point(man.X, P.Pelvis), at)) as numbers.)
                double dx = man.X[P.Pelvis * 3] - _x;
                double dy = man.X[P.Pelvis * 3 + 1] - _y;
                double dz = man.X[P.Pelvis * 3 + 2] - _z;
                return JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
            }
        }

        /// <summary>nearestOpponent(world, fighter) (physics.js:2835): the nearest man hostile to him still in the fight (the crowd grid's in a
        /// step; else a walk over everyone), or null.</summary>
        public static Fighter NearestOpponent(World world, Fighter fighter)
        {
            if (CrowdGridFns.CrowdNearest(world, fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], new HostileNear(fighter), out ICrowdFighter gridded))
            {
                return (Fighter)gridded;
            }
            Fighter best = null;
            double bestDistance = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (!IntentFns.Hostile(other, fighter) || !IntentFns.InFight(other)) continue;
                double ex = other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3];
                double ey = other.X[P.Pelvis * 3 + 1] - fighter.X[P.Pelvis * 3 + 1];
                double ez = other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
                double distance = JsMath.Sqrt(ex * ex + ey * ey + ez * ez);
                if (distance < bestDistance)
                {
                    best = other;
                    bestDistance = distance;
                }
            }
            return best;
        }

        // How far a man hostile to `_fighter` and not out is from him over the floor, whatever he is doing: on his feet, down, crawling.
        private readonly struct HostileAwake : CrowdGridFns.ICrowdMeasure
        {
            private readonly Fighter _fighter;
            private readonly double _x, _z;

            public HostileAwake(Fighter fighter)
            {
                _fighter = fighter;
                _x = fighter.X[P.Pelvis * 3];
                _z = fighter.X[P.Pelvis * 3 + 2];
            }

            public double Of(ICrowdFighter other) => Of((Fighter)other);

            public double Of(Fighter man)
            {
                if (!IntentFns.Hostile(man, _fighter) || man.State == FighterStates.Out || man.Dormant == true) return double.PositiveInfinity;
                return JsMath.Hypot(man.X[P.Pelvis * 3] - _x, man.X[P.Pelvis * 3 + 2] - _z);
            }
        }

        /// <summary>
        /// The nearest man hostile to him who is not out (measureNearestFoes' foe: on his feet or not, in the fight or crawling from it), or null:
        /// the man a guard is kept for. NearestOpponent's is the man to go and fight, which a crawling or floored man is not.
        /// </summary>
        public static Fighter NearestFoe(World world, Fighter fighter)
        {
            var measure = new HostileAwake(fighter);
            if (CrowdGridFns.CrowdNearest(world, fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], measure, out ICrowdFighter gridded)) return (Fighter)gridded;
            Fighter best = null;
            double bestDistance = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                double distance = measure.Of(world.Fighters[i]);
                if (distance < bestDistance)
                {
                    best = world.Fighters[i];
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>couchedGap(world, fighter, punch) (physics.js:2897): how far (m) a couched point is from its man's front, along the lance
        /// (Infinity with no man or no lance).</summary>
        public static double CouchedGap(World world, Fighter fighter, Punch punch)
        {
            Fighter target = FighterAt(world, punch.Target);
            Weapon weapon = fighter.Weapon;
            if (target == null || weapon == null || !weapon.Held) return double.PositiveInfinity;
            return V3.Dot(V3.Sub(Arms.AimPoint(world.Tables, world.Memo, target, punch.Zone), weapon.Tip), weapon.Dir) - target.Body.Segments["trunk"].SkinRadius;
        }

        /// <summary>couchedNear(world, fighter, punch) (physics.js:2911): a couched point near enough its man to drive it home (true with no man
        /// to carry it at).</summary>
        public static bool CouchedNear(World world, Fighter fighter, Punch punch)
        {
            Fighter target = FighterAt(world, punch.Target);
            Weapon weapon = fighter.Weapon;
            if (target == null || weapon == null || !weapon.Held) return true;
            MoveSpec spec = punch.Spec;
            double gap = CouchedGap(world, fighter, punch);
            double closing = (fighter.RootVelocity[0] - target.RootVelocity[0]) * weapon.Dir[0] + (fighter.RootVelocity[1] - target.RootVelocity[1]) * weapon.Dir[2];
            return gap <= N(spec.Couched.Lead) * (N(spec.Couched.Drive) + Js.Max(0, closing) * (N(spec.ExtendUntil) - N(spec.Windup)));
        }

        /// <summary>inRiderArc(fighter, at) (physics.js:2931) with its hand the default: his weapon's main hand if held, else 'r'.</summary>
        public static bool InRiderArc(Tables t, Fighter fighter, double[] at) =>
            InRiderArc(t, fighter, at, fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Main : "r");

        /// <summary>inRiderArc(fighter, at, hand) (physics.js:2931): a place before a man in the saddle (WORLD.mount.arc, out to .armSide on the
        /// side of `hand`, 'l' or 'r'; null neither); a man on foot: anywhere.</summary>
        public static bool InRiderArc(Tables t, Fighter fighter, double[] at, string hand)
        {
            Horse horse = fighter.Mount;
            if (horse == null) return true;
            double dx = at[0] - horse.At[0];
            double dz = at[2] - horse.At[1];
            double length = JsMath.Hypot(dx, dz);
            if (length < 0.3) return true;
            double right = -JsMath.Sin(horse.Yaw) * dx - JsMath.Cos(horse.Yaw) * dz;
            bool armSide = hand == "l" ? right < 0 : hand == "r" ? right > 0 : false;
            CfgWorldMount mount = t.Config.World.Mount;
            return (JsMath.Cos(horse.Yaw) * dx - JsMath.Sin(horse.Yaw) * dz) / length >= JsMath.Cos(armSide ? mount.ArmSide : mount.Arc);
        }
    }

    /// <summary>
    /// physics.js:4228 crossingTools, the object planCrossing (StepOver.cs) is handed: `near` (set by its caller each time, physics.js:4226),
    /// `legsOf` (limbShares(fighter).leg), `jumpNow`, and `startLeap` (startJump with `{ leap: { ...leap, over: crossing.id } }`). The source
    /// keeps one for the module and sets its `near`; here its caller makes one for the world (no mutable statics) and sets `Near`.
    /// </summary>
    public sealed class CrossingTools : ICrossingTools
    {
        private readonly World world;

        public CrossingTools(World world)
        {
            this.world = world;
        }

        internal World World => world;

        /// <summary>`crossingTools.near`: the men near him (contactCache.near), or null for all.</summary>
        public IReadOnlyList<int> Near { get; set; }

        /// <summary>`legsOf: (fighter) => limbShares(fighter).leg`.</summary>
        public Sided<double> LegsOf(Fighter fighter) => Motors.LimbShares(world, fighter).Leg;

        /// <summary>`jumpNow`: the jump he has now (its model's numbers) and why he cannot make it (`blocked`: null if he can).</summary>
        public JumpModel JumpNow(World world, Fighter fighter, out string blocked)
        {
            JumpTry jump = Feet.JumpNow(world, fighter);
            if (jump.Blocked.Kind == JsKind.String) blocked = jump.Blocked.Text;
            else if (!JsTruth.Of(jump.Blocked)) blocked = null;
            else throw new NotPortedException("physics.js:4228 crossingTools.jumpNow: a `blocked` that is neither a reason nor none (" + jump.Blocked.Kind + ")");
            return new JumpModel { V = jump.V, Height = jump.Height, Flight = jump.Flight, Force = jump.Force, Push = jump.Push, Cost = jump.Cost, Can = jump.Can };
        }

        /// <summary>`startLeap: (world, fighter, leap, crossing) => startJump(world, fighter, { leap: { ...leap, over: crossing.id } })`.</summary>
        public bool StartLeap(World world, Fighter fighter, LeapPlan leap, Crossing crossing) =>
            Feet.StartJump(world, fighter, null, new JumpLeap { Cost = leap.Cost, Up = leap.Up, Rise = leap.Rise, Over = crossing.Id });
    }
}
