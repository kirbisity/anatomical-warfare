// src/runsteer.js (slice B1a), whole, line for line: the player's run steered along walls, round a wall's end, with a winding stair, and round a man
// in his way. The player's side of the seam (Hacs.Game.Control): it reads the engine (Terrain.Feelers, Terrain.FloorAt, the world's men), the engine
// never reads it. Its table is RunSteerTables (gen-control.mjs): `spec`, RUN_STEER by default in the source, is passed in here.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    /// <summary>
    /// runsteer.js runSteer's `state` (control.js `orders.runSteer`): `{ bend }` from newOrders, `speedCap` set by the first steered step (null where the source
    /// has it null or not yet set: both are read only as falsy, control.js:384).
    /// </summary>
    public sealed class RunSteerState
    {
        public double Bend;
        public double? SpeedCap;
    }

    /// <summary>runsteer.js:68 wantedBend's `{ bend, engaged, glide, front }`.</summary>
    public sealed class SteerWallBend
    {
        public double Bend;
        public double Engaged;
        public double[] Glide;
        public double Front;
    }

    /// <summary>runsteer.js:106 menBend's `{ bend, blocked }`.</summary>
    public sealed class SteerMenBend
    {
        public double Bend;
        public double Blocked;
    }

    /// <summary>runsteer.js:126 stairLine's `{ way, steep }`.</summary>
    public sealed class SteerStairLine
    {
        public double[] Way;
        public double Steep;
    }

    public static class RunSteerFns
    {
        /// <summary>Number.isFinite.</summary>
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // ---- runsteer.js:57 wrapSteer, :58 smoothStep, :62 rotateWay --------------------------------------------------------------------------

        private static double WrapSteer(double angle) => JsMath.Atan2(JsMath.Sin(angle), JsMath.Cos(angle));

        private static double SmoothStep(double x)
        {
            double t = Js.Max(0, Js.Min(1, x));
            return t * t * (3 - 2 * t);
        }

        private static double[] RotateWay(double[] way, double angle) =>
            new[] { way[0] * JsMath.Cos(angle) - way[1] * JsMath.Sin(angle), way[0] * JsMath.Sin(angle) + way[1] * JsMath.Cos(angle) };

        // ---- runsteer.js:68 wantedBend ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The bend (rad, signed: positive turns from +x toward +z) the feelers ask of a heading `way`. `engaged` (0..1) is how much a wall ahead holds him
        /// now and `glide` the heading straight along that wall. `within`: spec.wallWithin when null (the source's default).
        /// </summary>
        public static SteerWallBend WantedBend(IList<Feeler> felt, double[] way, RunSteerTable spec, double? within = null)
        {
            double near0 = within ?? spec.WallWithin;
            Feeler centre = null;
            for (int i = 0; i < felt.Count; i++)
                if (felt[i].Angle == 0) { centre = felt[i]; break; }
            double bend = 0;
            double strength = 0;
            double engaged = 0;
            double[] glide = null;
            if (centre.Normal != null && centre.Free < near0)
            {
                double nx = centre.Normal[0], nz = centre.Normal[1];
                double into = -(way[0] * nx + way[1] * nz);
                double aim = JsMath.Acos(Js.Max(-1, Js.Min(1, into)));
                strength = SmoothStep((aim - spec.HeadOn) / (spec.Glancing - spec.HeadOn));
                double near = SmoothStep((near0 - centre.Free) / (near0 * (1 - spec.FullAt)));
                // Along the wall the way he was going, leaning out a little: the heading he would glide at.
                double tx = way[0] + nx * into;
                double tz = way[1] + nz * into;
                double length = JsMath.Hypot(tx, tz);
                if (length > 1e-6)
                {
                    tx /= length;
                    tz /= length;
                    double lean = JsMath.Atan2(tz + nz * spec.Clearance, tx + nx * spec.Clearance);
                    bend = WrapSteer(lean - JsMath.Atan2(way[1], way[0])) * strength * near;
                    engaged = strength * near;
                    glide = new[] { tx, tz };
                }
            }
            // A wall at the side, close: away from it.
            for (int i = 0; i < felt.Count; i++)
            {
                Feeler feeler = felt[i];
                if (feeler.Angle == 0 || feeler.Edge || feeler.Free >= spec.SideWithin || feeler.Normal == null) continue;
                bend -= Js.Sign(feeler.Angle) * (1 - feeler.Free / spec.SideWithin) * spec.SideGain;
            }
            return new SteerWallBend { Bend = Js.Max(-spec.MaxBend, Js.Min(spec.MaxBend, bend)), Engaged = engaged, Glide = glide, Front = centre.Free };
        }

        // ---- runsteer.js:106 menBend --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The bend (rad) that takes a heading `way` round the men on their feet in it, within `within` m ahead of `from` ([x, z]), and how far ahead the
        /// nearest man right on the line is (`blocked`, m; Infinity if none).
        /// </summary>
        public static SteerMenBend MenBend(World world, Fighter fighter, double[] from, double[] way, double within, RunSteerTable spec)
        {
            double bend = 0;
            double blocked = double.PositiveInfinity;
            List<Fighter> men = world.Fighters ?? new List<Fighter>();
            for (int i = 0; i < men.Count; i++)
            {
                Fighter other = men[i];
                if (other == fighter || other.Dormant == true || other.Mount != null || (other.State != "up" && other.State != "rising")) continue;
                double dx = other.Root[0] - from[0];
                double dz = other.Root[1] - from[1];
                double along = dx * way[0] + dz * way[1];
                if (along <= 0 || along > within) continue;
                double across = -dx * way[1] + dz * way[0];
                if (Math.Abs(across) >= spec.ManClear) continue;
                if (Math.Abs(across) < spec.ManBlock) blocked = Js.Min(blocked, along);
                // (Positive bend turns from +x toward +z, to the left of the way; a man to the left is passed on the right.)
                double side = across >= 0 ? -1 : 1;
                bend += side * spec.ManGain * (1 - Math.Abs(across) / spec.ManClear) * (1 - along / (within + 0.5));
            }
            return new SteerMenBend { Bend = bend, Blocked = blocked };
        }

        // ---- runsteer.js:126 stairLine ------------------------------------------------------------------------------------------------------

        /// <summary>The uphill way of the floor under him, a unit [x, z], and how steep (rise per m); null on the flat, or where a ledge's face is.</summary>
        public static SteerStairLine StairLine(Config config, TerrainData terrain, Fighter fighter, RunSteerTable spec)
        {
            CfgWorldTerrain world = config.World.Terrain;
            double y = (fighter.Lift ?? 0) + world.StepUp + world.SlopeHeadroom;
            double x = fighter.Root[0], z = fighter.Root[1];
            double d = spec.StairSpan;
            double gx = Terrain.FloorAt(terrain, x + d, z, y) - Terrain.FloorAt(terrain, x - d, z, y);
            double gz = Terrain.FloorAt(terrain, x, z + d, y) - Terrain.FloorAt(terrain, x, z - d, y);
            // (No floor one side, or a face of a ledge's height: not a stair.)
            if (!Finite(gx) || !Finite(gz) || Math.Abs(gx) > world.SlopeMost || Math.Abs(gz) > world.SlopeMost) return null;
            double steep = JsMath.Hypot(gx, gz) / (2 * d);
            if (steep < spec.StairRise) return null;
            return new SteerStairLine { Way = new[] { gx / (2 * d * steep), gz / (2 * d * steep) }, Steep = steep };
        }

        // ---- runsteer.js:141 stairBend ------------------------------------------------------------------------------------------------------

        /// <summary>The bend (rad) that turns a heading `way` towards the line of the stair he is on, if he pushes along it.</summary>
        public static double StairBend(SteerStairLine line, double[] way, RunSteerTable spec)
        {
            if (line == null) return 0;
            bool up = way[0] * line.Way[0] + way[1] * line.Way[1] >= 0;
            double[] target = up ? line.Way : new[] { -line.Way[0], -line.Way[1] };
            double off = WrapSteer(JsMath.Atan2(target[1], target[0]) - JsMath.Atan2(way[1], way[0]));
            double share = SmoothStep((spec.StairFrom - Math.Abs(off)) / (spec.StairFrom - spec.StairFull));
            return off * share;
        }

        // ---- runsteer.js:157 runSteer -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Steer a run: `way` is the floor way [x, z] (unit) the player's stick asks for; the heading he is to be given is returned, bent along a wall in the
        /// way. `state` is kept between steps (`orders.runSteer`). `drops(dir)` says whether a heading would take him off an edge (control.js dropsAhead; never,
        /// when null: the source's default): such a bend is not made. A world with no terrain, or a man in the air, is not steered.
        /// </summary>
        public static double[] RunSteer(RunSteerTable spec, World world, Fighter fighter, RunSteerState state, double[] way, double dt, Func<double[], bool> drops = null)
        {
            drops ??= _ => false;
            TerrainData terrain = world.Arena?.Terrain;
            if (terrain == null || fighter.Air == true || fighter.Root == null)
            {
                state.Bend = 0;
                state.SpeedCap = null;
                return way;
            }
            // On a stair, first along its line; then the walls are felt from there.
            double along = StairBend(StairLine(world.Tables.Config, terrain, fighter, spec), way, spec);
            double[] ahead = along != 0 && !double.IsNaN(along) ? RotateWay(way, along) : way;
            var fan = new double[1 + 2 * spec.Fan.Length];
            for (int i = 0; i < spec.Fan.Length; i++)
            {
                fan[1 + i] = spec.Fan[i];
                fan[1 + spec.Fan.Length + i] = -spec.Fan[i];
            }
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double within = Js.Max(spec.WallWithin, speed * spec.LookAhead);
            List<Feeler> felt = Terrain.Feelers(world.Tables.Config, terrain, fighter.Root, ahead, fighter.Lift ?? 0, fan, new FeelerOptions { Reach = Js.Max(spec.Reach, within + 0.3) });
            double wallBend = WantedBend(felt, ahead, spec, within).Bend;
            SteerMenBend men = MenBend(world, fighter, fighter.Root, ahead, within, spec);
            // A man right in his way: no faster than he can go by him with a brush.
            state.SpeedCap = Finite(men.Blocked) ? Js.Max(spec.PassSpeed, men.Blocked / spec.PassSeconds) : (double?)null;
            double wanted = Js.Max(-spec.MaxBend, Js.Min(spec.MaxBend, along + wallBend + men.Bend));
            state.Bend += (wanted - state.Bend) * (1 - JsMath.Exp(-spec.Rate * dt));
            double[] bent = RotateWay(way, state.Bend);
            if (Math.Abs(state.Bend) < 1e-3)
            {
                state.Bend = 0;
                return way;
            }
            // Never to an edge: a bend that would run him off a drop the straight way does not is not made.
            if (drops(bent) && !drops(way))
            {
                state.Bend = 0;
                return way;
            }
            return bent;
        }
    }
}
