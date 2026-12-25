// physics.js:11342-11405 (slice C7.4b): loose things (dropped weapons, severed parts, a fallen piece of armour) fall, tumble, bounce and come to
// rest lying flat: moveDebris, the step's Debris phase (physics.js:5226), and flatOf. A part of the Wounding type (Wounds.*.cs): the
// physics.js wounds range, ENGINE-DESIGN 2.4's `Debris` and `Wounds` sections (a static type named Debris or Wounds would shadow the
// census's Engine.Debris and Engine.Wounds in every Physics file).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Wounding
    {
        // physics.js:11344 CLATTER_FROM: ClatterFrom, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        /// <summary>physics.js:11345 moveDebris(world, dt): loose things fall, tumble, bounce and come to rest lying flat.</summary>
        /// <summary>The floor's grip on a loose piece sliding on it, as a share of its weight: steel or wood on earth, sand or turf (chosen: 0.5).</summary>
        private const double FloorGrip = 0.5;
        /// <summary>A piece coming off the floor slower than this (m/s) does not leave it: it lies on it (the speed under which it is laid to rest).</summary>
        private const double LiesUnder = 0.35;

        /// <summary>
        /// A piece lying on the floor slides on it: its speed along it falls by the floor's grip (`cut`, m/s this step: FloorGrip of g
        /// over the step), each step it lies there, not only when it lands; its turning as it lies dies with it.
        /// </summary>
        private static void LieOnFloor(Debris piece, double cut)
        {
            double speed = JsMath.Hypot(piece.V[0], piece.V[2]);
            double keep = speed > cut ? (speed - cut) / speed : 0;
            piece.V = new[] { piece.V[0] * keep, 0, piece.V[2] * keep };
            piece.Spin = V3.Scale(piece.Spin, keep);
        }

        /// <summary>
        /// A piece landing and coming off again: the floor's push up on it in that meeting (the speed it met the floor with and the
        /// speed it leaves with) grips it along the floor by the same share (`cut`, m/s), as it does while it lies.
        /// </summary>
        private static void GripAtLanding(Debris piece, double cut)
        {
            double speed = JsMath.Hypot(piece.V[0], piece.V[2]);
            double keep = speed > cut ? (speed - cut) / speed : 0;
            piece.V[0] *= keep;
            piece.V[2] *= keep;
        }

        public static void MoveDebris(World world, double dt)
        {
            Tables t = world.Tables;
            var spec = t.Config.World.Props;
            List<Debris> all = world.Debris;
            for (int i = 0; i < all.Count; i++)
            {
                Debris piece = all[i];
                // (One left in a body rides it: physics/lodge.js carryStuck.)
                if (piece.Resting || piece.Taken == true || piece.Stuck != null) continue;
                piece.V[1] -= t.Config.World.Gravity * dt;
                piece.X = V3.Add(piece.X, V3.Scale(piece.V, dt));
                double rate = V3.Length(piece.Spin);
                if (rate > 1e-6)
                {
                    double half = (rate * dt) / 2;
                    double[] k = V3.Scale(piece.Spin, JsMath.Sin(half) / rate);
                    piece.Q = WeaponPose.QuatMultiply(new[] { k[0], k[1], k[2], JsMath.Cos(half) }, piece.Q);
                    double length = JsMath.Hypot(piece.Q[0], piece.Q[1], piece.Q[2], piece.Q[3]);
                    piece.Q = new[] { piece.Q[0] / length, piece.Q[1] / length, piece.Q[2] / length, piece.Q[3] / length };
                }
                double[] axis = WeaponPose.QuatRotate(piece.Q, piece.Axis);
                // A rod's lowest point is an end; a plate's (a shield) the rim, as far down as its face allows.
                bool plate = piece.Plate == true;
                double lowest = plate
                    ? piece.X[1] - piece.Radius * JsMath.Sqrt(Js.Max(0, 1 - axis[1] * axis[1])) - piece.Half * System.Math.Abs(axis[1])
                    : Js.Min(piece.X[1] + axis[1] * piece.Half, piece.X[1] - axis[1] * piece.Half) - piece.Radius;
                double ground = GroundContact.FloorUnder(t.Config, world.Arena, piece.X[2], piece.X[0], piece.X[1], world.Memo);
                if (lowest < ground && plate)
                {
                    piece.X[1] += ground - lowest;
                    if (System.Math.Abs(piece.V[1]) * spec.Restitution * 0.5 < LiesUnder) LieOnFloor(piece, FloorGrip * t.Config.World.Gravity * dt);
                    else
                    {
                        double met = System.Math.Abs(piece.V[1]);
                        piece.V = new[] { piece.V[0] * spec.Slide, met * spec.Restitution * 0.5, piece.V[2] * spec.Slide };
                        piece.Spin = V3.Scale(piece.Spin, spec.Slide);
                        GripAtLanding(piece, FloorGrip * met * (1 + spec.Restitution * 0.5));
                    }
                    // On its rim it falls over onto its face or its back, whichever it leans to.
                    double[] down = axis[1] >= 0 ? new double[] { 0, 1, 0 } : new double[] { 0, -1, 0 };
                    piece.Q = WeaponPose.QuatMultiply(WeaponPose.QuatFromTo(axis, V3.Normalize(V3.Lerp(axis, down, 0.3))), piece.Q);
                    if (System.Math.Abs(piece.V[1]) < 0.35 && JsMath.Hypot(piece.V[0], piece.V[2]) < 0.15)
                    {
                        piece.Q = WeaponPose.QuatMultiply(WeaponPose.QuatFromTo(WeaponPose.QuatRotate(piece.Q, piece.Axis), down), piece.Q);
                        piece.X[1] = ground + piece.Half;
                        piece.Resting = true;
                    }
                }
                else if (lowest < ground)
                {
                    // A weapon coming down hard on the floor clatters (each bounce while it still falls fast).
                    if (RootsFeetPlaceholders.Ear(world) && piece.Kind == "weapon" && piece.V[1] < -ClatterFrom)
                        SoundLog.SoundEvent(world, "clatter", new[] { piece.X[0], piece.X[1], piece.X[2] },
                            SoundLog.Data(new Sound { Speed = -piece.V[1], Mass = ClatterMass(world.Tables, piece) }, "at", "speed", "mass"));
                    piece.X[1] += ground - lowest;
                    bool lies = System.Math.Abs(piece.V[1]) * spec.Restitution < LiesUnder;
                    if (!lies)
                    {
                        double met = System.Math.Abs(piece.V[1]);
                        piece.V = new[] { piece.V[0] * spec.Slide, met * spec.Restitution, piece.V[2] * spec.Slide };
                        GripAtLanding(piece, FloorGrip * met * (1 + spec.Restitution));
                    }
                    // (The floor takes its tumbling: what is left is its turning as it lies, about the upright. It goes down by its own weight.)
                    piece.Spin = new[] { 0, piece.Spin[1] * (lies ? 1 : spec.Slide), 0 };
                    if (lies) LieOnFloor(piece, FloorGrip * t.Config.World.Gravity * dt);
                    // On the floor it topples flat.
                    piece.Q = WeaponPose.QuatMultiply(WeaponPose.QuatFromTo(axis, V3.Normalize(V3.Lerp(axis, FlatOf(axis), 0.35))), piece.Q);
                    if (System.Math.Abs(piece.V[1]) < 0.35 && JsMath.Hypot(piece.V[0], piece.V[2]) < 0.15)
                    {
                        piece.Q = WeaponPose.QuatMultiply(WeaponPose.QuatFromTo(axis, FlatOf(axis)), piece.Q);
                        piece.X[1] = ground + piece.Radius;
                        piece.Resting = true;
                    }
                }
                Arena arena = world.Arena;
                double halfX = arena.HalfX, halfZ = arena.HalfZ;
                Bounds(piece, 0, halfX + 0.3, halfX + 0.3, spec.Restitution);
                Bounds(piece, 2, arena.Drop != null && arena.Drop.Turned ? arena.Drop.To : halfZ + 0.3, arena.Drop != null && !arena.Drop.Turned ? arena.Drop.To : halfZ + 0.3, spec.Restitution);
            }
        }

        // `for (const [index, limit, far] of [[0, ...], [2, ...]])`: the arena's walls along x and z.
        /// <summary>`WEAPONS[piece.weapon]?.mass ?? 1`: the fallen weapon's mass (kg) for its clatter.</summary>
        private static double ClatterMass(Tables t, Debris piece) =>
            piece.Weapon != null && t.Weapons.Weapons.TryGetValue(piece.Weapon, out WeaponSpec spec) && spec != null ? spec.Mass ?? 1 : 1;

        private static void Bounds(Debris piece, int index, double limit, double far, double restitution)
        {
            if (piece.X[index] > far || piece.X[index] < -limit)
            {
                piece.X[index] = piece.X[index] > 0 ? far : -limit;
                piece.V[index] *= -restitution;
            }
        }

        /// <summary>physics.js:11402 flatOf(axis): the axis laid flat on the floor (a new array).</summary>
        public static double[] FlatOf(double[] axis)
        {
            double[] flat = { axis[0], 0, axis[2] };
            return V3.Length(flat) > 1e-4 ? V3.Normalize(flat) : new double[] { 1, 0, 0 };
        }
    }
}
