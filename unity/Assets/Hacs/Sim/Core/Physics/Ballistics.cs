// src/physics/ballistics.js (slice C3a): exterior ballistics, one model for everything that flies out of a barrel or off a string.
// BALLISTICS and BALL_GUN are BallisticsSpec and BallGunSpec (BallisticsTables.g.cs, generated; reached as tables.Ballistics, tables.BallGun).
// The source's two WeakMap memos (`curveOf` drag shape, `tables` range table, both keyed by projectile) are fields of the Projectile itself:
// the same per-object cache, no static state (ENGINE-DESIGN 1.4: transparent memos, pure of the projectile and of the spec at first use).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// A missile's description: { kg, velocity (m/s at the muzzle), calibre (m) or none (its size from its weight), curve: 'sphere' | 'g1' | 'g7' | a number
    /// (a constant Cd), bc (lb/in², for g1/g7) }. `Curve` is the name and `CurveCd` the number (the source's one `curve` field holds either); a null Curve and
    /// null CurveCd is 'sphere'. Absent optional numbers are null.
    /// </summary>
    public sealed class Projectile
    {
        public double Kg;
        public double Velocity;
        public double? Calibre;
        public double? Area;
        public double? Density;
        public double? Bc;
        public string Curve;
        public double? CurveCd;

        /// <summary>The WeakMap memos of the source, by this object: the drag shape and the range table (null until first asked).</summary>
        internal DragShape ShapeCache;
        internal RangeTable TableCache;
    }

    /// <summary>The constant part of a projectile's drag (`dragShape`): k, its curve (a table, or null with a constant Cd in CurveCd), its calibre and area.</summary>
    internal sealed class DragShape
    {
        public double K;
        public double[][] CurveTable;
        public double? CurveCd;
        public double Calibre;
        public double Area;
    }

    /// <summary>A projectile's range table: a shot fired level at its muzzle velocity, metre by metre (`[distance]`): speed (m/s), fall below the bore (m), time (s).</summary>
    public sealed class RangeTable
    {
        public readonly List<double> Speed = new List<double>();
        public readonly List<double> Drop = new List<double>();
        public readonly List<double> Time = new List<double>();
    }

    /// <summary>A row of the range table at a distance (atRange).</summary>
    public sealed class RangeRow
    {
        public double Speed, Drop, Time, Joules;
    }

    /// <summary>A chord of a traced flight (traceFlight).</summary>
    public sealed class FlightChord
    {
        public double[] From, To, Speeds;
        public double Time, Path;
    }

    /// <summary>The box a flight is kept within: `{ halfX, halfZ }`.</summary>
    public sealed class FlightBox
    {
        public double HalfX, HalfZ;
    }

    /// <summary>A flat-fire fall and slope (flatFall).</summary>
    public sealed class FlatFall
    {
        public double Fall, Slope;
    }

    /// <summary>The argument of ballGunVelocity.</summary>
    public sealed class BallGunShot
    {
        public double Barrel, Kg, Charge;
    }

    public static class Ballistics
    {
        /// <summary>The constant part of a projectile's drag, ρ·i·A / 2m (1/m; × Cd(M)·v² is its deceleration), and its curve.</summary>
        private static DragShape DragShapeOf(BallisticsSpec spec, Projectile projectile)
        {
            DragShape shape = projectile.ShapeCache;
            if (shape != null) return shape;
            double calibre = projectile.Calibre ?? 2 * JsMath.Cbrt((3 * projectile.Kg) / (4 * Math.PI * (projectile.Density ?? spec.Lead)));
            double area = projectile.Area ?? (Math.PI * calibre * calibre) / 4;
            // Against a standard projectile's curve, its form factor from its ballistic coefficient (i = m / (BC d²)).
            bool hasBc = projectile.Bc.HasValue && projectile.Bc.Value != 0 && !double.IsNaN(projectile.Bc.Value);
            double form = hasBc ? projectile.Kg / (projectile.Bc.Value * spec.BcUnit * calibre * calibre) : 1;
            shape = new DragShape
            {
                K = (spec.AirDensity * form * area) / (2 * projectile.Kg),
                CurveTable = projectile.CurveCd.HasValue ? null : spec.Curve(projectile.Curve ?? "sphere"),
                CurveCd = projectile.CurveCd,
                Calibre = calibre,
                Area = area,
            };
            projectile.ShapeCache = shape;
            return shape;
        }

        /// <summary>The drag coefficient on `curve` (a [Mach, Cd] table) at `mach`.</summary>
        public static double DragCoefficient(double[][] curve, double mach)
        {
            if (curve == null) throw new InvalidOperationException("ballistics: the projectile's curve is not one of BALLISTICS.curves");
            if (mach <= curve[0][0]) return curve[0][1];
            for (int index = 1; index < curve.Length; index += 1)
            {
                double m1 = curve[index][0], c1 = curve[index][1];
                if (mach <= m1)
                {
                    double m0 = curve[index - 1][0], c0 = curve[index - 1][1];
                    return c0 + ((c1 - c0) * (mach - m0)) / (m1 - m0);
                }
            }
            return curve[curve.Length - 1][1];
        }

        /// <summary>The drag coefficient of a constant `curve` (the source's `typeof curve === 'number'`): the number itself, whatever the Mach.</summary>
        public static double DragCoefficient(double curve, double mach) => curve;

        private static double DragCoefficient(DragShape shape, double mach) => shape.CurveCd.HasValue ? shape.CurveCd.Value : DragCoefficient(shape.CurveTable, mach);

        /// <summary>A projectile's drag rate at `speed` (m/s): k such that dv/dt = −k·v² (1/m).</summary>
        public static double DragRate(BallisticsSpec spec, Projectile projectile, double speed)
        {
            DragShape shape = DragShapeOf(spec, projectile);
            return shape.K * DragCoefficient(shape, speed / spec.AirSound);
        }

        /// <summary>A projectile's frontal area (m²).</summary>
        public static double ProjectileArea(BallisticsSpec spec, Projectile projectile) => DragShapeOf(spec, projectile).Area;

        /// <summary>A projectile's calibre (m).</summary>
        public static double ProjectileCalibre(BallisticsSpec spec, Projectile projectile) => DragShapeOf(spec, projectile).Calibre;

        /// <summary>
        /// One step of flight (`dt` s) of velocity `v` (world, m/s; changed in place): the drag first (implicit, v /= 1 + k|v|dt, which never reverses it
        /// however long the step), then gravity. Returns the share of its speed the drag left it.
        /// </summary>
        public static double FlightStep(BallisticsSpec spec, Projectile projectile, double[] v, double dt)
        {
            double speed = JsMath.Hypot(v[0], v[1], v[2]);
            double kept = 1 / (1 + DragRate(spec, projectile, speed) * speed * dt);
            v[0] *= kept;
            v[1] = v[1] * kept - spec.Gravity * dt;
            v[2] *= kept;
            return kept;
        }

        /// <summary>
        /// A missile's flight from `from` (world) at velocity `v0` (world, m/s), as chords (BALLISTICS.chord s of flight each) to test against what is on its way,
        /// until it comes down to `floor` (m, the ground's height), leaves the box `within` or meets BALLISTICS.cutoff.
        /// </summary>
        public static List<FlightChord> TraceFlight(BallisticsSpec spec, Projectile projectile, double[] from, double[] v0, double floor = 0, FlightBox within = null)
        {
            double steps = Js.Round(spec.Chord / spec.Step);
            var v = new double[] { v0[0], v0[1], v0[2] };
            double[] at = new double[] { from[0], from[1], from[2] };
            double speed = JsMath.Hypot(v[0], v[1], v[2]);
            double time = 0;
            double path = 0;
            var chords = new List<FlightChord>();
            while (time < spec.CutoffSeconds && path < spec.CutoffPath && speed > spec.CutoffSpent)
            {
                double[] start = at;
                double startSpeed = speed;
                double startTime = time;
                double startPath = path;
                double x = start[0];
                double y = start[1];
                double z = start[2];
                for (double k = 0; k < steps; k += 1)
                {
                    FlightStep(spec, projectile, v, spec.Step);
                    x += v[0] * spec.Step;
                    y += v[1] * spec.Step;
                    z += v[2] * spec.Step;
                }
                at = new double[] { x, y, z };
                speed = JsMath.Hypot(v[0], v[1], v[2]);
                time += steps * spec.Step;
                path += JsMath.Hypot(x - start[0], y - start[1], z - start[2]);
                chords.Add(new FlightChord { From = start, To = at, Speeds = new double[] { startSpeed, speed }, Time = startTime, Path = startPath });
                if (y <= floor) break;
                if (within != null && (Math.Abs(x) > within.HalfX || Math.Abs(z) > within.HalfZ)) break;
            }
            return chords;
        }

        private static void SetAt(List<double> column, double metre, double value)
        {
            // (JS's array assignment past the end leaves holes, which read as undefined: NaN in the sums.)
            int index = (int)metre;
            while (column.Count < index) column.Add(double.NaN);
            if (column.Count == index) column.Add(value);
            else column[index] = value;
        }

        /// <summary>
        /// A projectile's range table: a shot fired level at its muzzle velocity, metre by metre (`[distance]`): its speed (m/s), its fall below the line of
        /// the bore (m) and its time of flight (s), to BALLISTICS.cutoff (gravity on, no ground).
        /// </summary>
        public static RangeTable RangeTableOf(BallisticsSpec spec, Projectile projectile)
        {
            RangeTable table = projectile.TableCache;
            if (table != null) return table;
            var v = new double[] { projectile.Velocity, 0, 0 };
            double x = 0;
            double y = 0;
            double time = 0;
            table = new RangeTable();
            table.Speed.Add(projectile.Velocity);
            table.Drop.Add(0);
            table.Time.Add(0);
            while (time < spec.CutoffSeconds && x < spec.CutoffPath && JsMath.Hypot(v[0], v[1]) > spec.CutoffSpent)
            {
                FlightStep(spec, projectile, v, spec.Step);
                double before = x;
                x += v[0] * spec.Step;
                y += v[1] * spec.Step;
                time += spec.Step;
                for (double metre = Math.Floor(before) + 1; metre <= x; metre += 1)
                {
                    SetAt(table.Speed, metre, JsMath.Hypot(v[0], v[1]));
                    SetAt(table.Drop, metre, -y);
                    SetAt(table.Time, metre, time);
                }
            }
            projectile.TableCache = table;
            return table;
        }

        /// <summary>A row of the range table at `distance` m (interpolated), or null past where it is spent.</summary>
        public static RangeRow AtRange(BallisticsSpec spec, Projectile projectile, double distance)
        {
            RangeTable table = RangeTableOf(spec, projectile);
            double metre = Math.Floor(Js.Max(0, distance));
            if (metre + 1 >= table.Speed.Count) return null;
            double share = distance - metre;
            double speed = Mix(table.Speed, metre, share);
            return new RangeRow { Speed = speed, Drop = Mix(table.Drop, metre, share), Time = Mix(table.Time, metre, share), Joules = 0.5 * projectile.Kg * speed * speed };
        }

        private static double Mix(List<double> column, double metre, double share)
        {
            if (double.IsNaN(metre)) return double.NaN;
            int at = (int)metre;
            return column[at] + (column[at + 1] - column[at]) * share;
        }

        /// <summary>The angle (rad) to hold over a mark `distance` m off for the drop on the way (atRange), or for the whole cutoff.</summary>
        public static double Holdover(BallisticsSpec spec, Projectile projectile, double distance)
        {
            RangeRow row = AtRange(spec, projectile, distance);
            if (row == null)
            {
                RangeTable table = RangeTableOf(spec, projectile);
                return JsMath.Atan(table.Drop[table.Drop.Count - 1] / Js.Max(1, table.Drop.Count - 1));
            }
            return JsMath.Atan(row.Drop / Js.Max(0.5, distance));
        }

        /// <summary>A lead ball's diameter (m), the bore it fits, from its mass (kg).</summary>
        public static double BallBore(BallGunSpec gun, double kg) => JsMath.Cbrt((6 * kg) / (Math.PI * gun.Lead));

        /// <summary>A black-powder ball gun's muzzle velocity (m/s), BALL_GUN's rule: `barrel` m, ball `kg`, `charge` a share of its weight.</summary>
        public static double BallGunVelocity(BallGunSpec gun, BallGunShot shot)
        {
            double calibres = shot.Barrel / BallBore(gun, shot.Kg);
            double refCalibres = gun.RefBarrel / BallBore(gun, gun.RefKg);
            return gun.RefVelocity * JsMath.Pow(shot.Charge / gun.RefCharge, gun.ChargePower) * JsMath.Pow(calibres / refCalibres, gun.LengthPower);
        }

        /// <summary>A black-powder ball gun's spread (rad), BALL_GUN's rule: sighted at the cheek over its `barrel` (hold null or "cheek"), or pointed at the hip over its `piece` (default the barrel).</summary>
        public static double BallGunSpread(BallGunSpec gun, double barrel, string hold = null, double? piece = null)
        {
            double aim = (hold ?? "cheek") == "hip" ? gun.Pointing / (piece ?? barrel) : gun.Sighting / barrel;
            return JsMath.Hypot(gun.Wander, aim);
        }

        /// <summary>A projectile's muzzle energy (J).</summary>
        public static double MuzzleEnergy(Projectile projectile) => 0.5 * projectile.Kg * projectile.Velocity * projectile.Velocity;

        private static double JudgeAt(double[] range, double skill) => range[0] + (range[1] - range[0]) * Js.Max(0, Js.Min(1, skill));

        /// <summary>
        /// The share of the true distance a man of `skill` (0..1, default 0.5) judges it to be (BALLISTICS.judge): short by his `short`, off by a deviation of his
        /// `spread` drawn from `gauss` (a normal deviate; default 0, his judgement without its error).
        /// </summary>
        public static double JudgedShare(BallisticsSpec spec, double skill = 0.5, double gauss = 0)
            => Js.Max(0.3, (1 - JudgeAt(spec.JudgeShort, skill)) * (1 + JudgeAt(spec.JudgeSpread, skill) * gauss));

        /// <summary>
        /// The flat-fire fall of a missile with constant drag rate `k` (1/m along its path) at `distance` m on (horizontal) from where it leaves at elevation
        /// `angle`: F(x) = (e^{2κx} − 1 − 2κx) / 4κ², κ = k / cos(angle). k = 0: x²/2, the vacuum's parabola.
        /// </summary>
        public static FlatFall FlatFallOf(double k, double angle, double distance) => FlatFallOf(k, angle, distance, new FlatFall());

        /// <summary>FlatFallOf written into <paramref name="into"/> (a caller's own, reused between its calls) and returned.</summary>
        public static FlatFall FlatFallOf(double k, double angle, double distance, FlatFall into)
        {
            double kappa = k / Js.Max(0.2, JsMath.Cos(angle));
            if (kappa * distance < 1e-6)
            {
                into.Fall = (distance * distance) / 2;
                into.Slope = distance;
                return into;
            }
            double e = JsMath.Exp(2 * kappa * distance);
            into.Fall = (e - 1 - 2 * kappa * distance) / (4 * kappa * kappa);
            into.Slope = (e - 1) / (2 * kappa);
            return into;
        }
    }
}
