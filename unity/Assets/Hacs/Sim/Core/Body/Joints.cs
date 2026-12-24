// src/joints.js (slice C6a): how far a limb can turn about its own length, and the shoulder's range behind the trunk. Functions only: the
// source keeps no joint objects (limits are worked from particle positions each substep: ENGINE-DESIGN 3.1). A function that reads WORLD takes
// `Tables t` first. The arithmetic is the source's, in its order (it was itself written out in numbers to be vec's bit for bit).
using System;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim
{
    /// <summary>trunkAxes' result: unit vectors up the spine, to the left, and forward (= up x left).</summary>
    public sealed class TrunkAxes
    {
        public double[] Up;
        public double[] Left;
        public double[] Forward;
    }

    /// <summary>limbTwist's result: `{ twist (rad, + inward), elevation (rad), bend (rad, 0 straight) }`.</summary>
    public sealed class LimbTurn
    {
        public double Twist;
        public double Elevation;
        public double Bend;
    }

    /// <summary>twistRange's result: `{ inward, outward }` (rad).</summary>
    public sealed class TwistLimits
    {
        public double Inward;
        public double Outward;
    }

    public static partial class Joints
    {
        // joints.js:14 LIMB_BIND: the arm hangs 25 degrees out from the trunk in the rig's bind pose, the leg straight down; another kind is
        // undefined there (NaN in the arithmetic). LimbBind(kind) is generated (Tools~/gen-bodyconsts.mjs, Body/BodyConsts.g.cs).

        /// <summary>The trunk's axes from its particles: up the spine, to the left along the shoulders (or the hips), forward. Null if degenerate.</summary>
        public static TrunkAxes TrunkAxes(double[] pelvis, double[] neck, double[] leftPoint, double[] rightPoint)
        {
            double dx = neck[0] - pelvis[0];
            double dy = neck[1] - pelvis[1];
            double dz = neck[2] - pelvis[2];
            double length = Js.Or(JsMath.Sqrt(dx * dx + dy * dy + dz * dz), 1);
            double ux = dx / length;
            double uy = dy / length;
            double uz = dz / length;
            double ax = leftPoint[0] - rightPoint[0];
            double ay = leftPoint[1] - rightPoint[1];
            double az = leftPoint[2] - rightPoint[2];
            double along = ax * ux + ay * uy + az * uz;
            double fx = ax - ux * along;
            double fy = ay - uy * along;
            double fz = az - uz * along;
            double size = JsMath.Sqrt(fx * fx + fy * fy + fz * fz);
            if (size < 1e-6) return null;
            double inverse = 1 / size;
            double lx = fx * inverse;
            double ly = fy * inverse;
            double lz = fz * inverse;
            return new TrunkAxes { Up = new[] { ux, uy, uz }, Left = new[] { lx, ly, lz }, Forward = new[] { uy * lz - uz * ly, uz * lx - ux * lz, ux * ly - uy * lx } };
        }

        /// <summary>TrunkAxes' arithmetic written into <paramref name="into"/> (its three arrays reused), which it returns; null if degenerate.</summary>
        public static TrunkAxes TrunkAxesInto(TrunkAxes into, double[] pelvis, double[] neck, double[] leftPoint, double[] rightPoint)
        {
            double dx = neck[0] - pelvis[0];
            double dy = neck[1] - pelvis[1];
            double dz = neck[2] - pelvis[2];
            double length = Js.Or(JsMath.Sqrt(dx * dx + dy * dy + dz * dz), 1);
            double ux = dx / length;
            double uy = dy / length;
            double uz = dz / length;
            double ax = leftPoint[0] - rightPoint[0];
            double ay = leftPoint[1] - rightPoint[1];
            double az = leftPoint[2] - rightPoint[2];
            double along = ax * ux + ay * uy + az * uz;
            double fx = ax - ux * along;
            double fy = ay - uy * along;
            double fz = az - uz * along;
            double size = JsMath.Sqrt(fx * fx + fy * fy + fz * fz);
            if (size < 1e-6) return null;
            double inverse = 1 / size;
            double lx = fx * inverse;
            double ly = fy * inverse;
            double lz = fz * inverse;
            into.Up[0] = ux;
            into.Up[1] = uy;
            into.Up[2] = uz;
            into.Left[0] = lx;
            into.Left[1] = ly;
            into.Left[2] = lz;
            into.Forward[0] = uy * lz - uz * ly;
            into.Forward[1] = uz * lx - ux * lz;
            into.Forward[2] = ux * ly - uy * lx;
            return into;
        }

        /// <summary>v rotated about unit <paramref name="axis"/> by <paramref name="angle"/>.</summary>
        public static double[] TurnAbout(double[] v, double[] axis, double angle)
        {
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            return TurnedBy(v[0], v[1], v[2], axis[0], axis[1], axis[2], cos, sin);
        }

        // Rodrigues' rotation of (vx, vy, vz) about unit (ax, ay, az) by the angle of cos and sin (joints.js:58, private).
        private static double[] TurnedBy(double vx, double vy, double vz, double ax, double ay, double az, double cos, double sin)
        {
            double keep = (ax * vx + ay * vy + az * vz) * (1 - cos);
            return new[] { vx * cos + (ay * vz - az * vy) * sin + ax * keep, vy * cos + (az * vx - ax * vz) * sin + ay * keep, vz * cos + (ax * vy - ay * vx) * sin + az * keep };
        }

        /// <summary>
        /// A limb's turn about its upper bone: `kind` "arm" (the forearm flexes forward of the hanging upper arm) or "leg" (the shin flexes back);
        /// `side` "l" for the left limb, anything else the right. Null where the limb is too straight to say, or swung up near the opposite of hanging.
        /// </summary>
        public static LimbTurn LimbTwist(Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end) => LimbTwistInto(new LimbTurn(), t, axes, kind, side, root, middle, end);

        /// <summary>LimbTwist's result written into <paramref name="into"/>, which it returns (null where LimbTwist's is).</summary>
        public static LimbTurn LimbTwistInto(LimbTurn into, Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end)
        {
            if (axes == null) return null;
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            double upx = middle[0] - root[0];
            double upy = middle[1] - root[1];
            double upz = middle[2] - root[2];
            double lox = end[0] - middle[0];
            double loy = end[1] - middle[1];
            double loz = end[2] - middle[2];
            double upperLength = JsMath.Sqrt(upx * upx + upy * upy + upz * upz);
            double lowerLength = JsMath.Sqrt(lox * lox + loy * loy + loz * loz);
            if (upperLength < 1e-6 || lowerLength < 1e-6) return null;
            double upperInverse = 1 / upperLength;
            double lowerInverse = 1 / lowerLength;
            double ux = upx * upperInverse;
            double uy = upy * upperInverse;
            double uz = upz * upperInverse;
            double fx = lox * lowerInverse;
            double fy = loy * lowerInverse;
            double fz = loz * lowerInverse;
            double bend = JsMath.Acos(Js.Max(-1, Js.Min(1, ux * fx + uy * fy + uz * fz)));
            if (bend < spec.From) return null;
            double[] left = axes.Left;
            double[] up = axes.Up;
            double[] forward = axes.Forward;
            // Outward: his left for the left limb, else its opposite.
            double ox = side == "l" ? left[0] : left[0] * -1;
            double oy = side == "l" ? left[1] : left[1] * -1;
            double oz = side == "l" ? left[2] : left[2] * -1;
            double angle = LimbBind(kind);
            double down = -JsMath.Cos(angle);
            double outward = JsMath.Sin(angle);
            double bx = up[0] * down + ox * outward;
            double by = up[1] * down + oy * outward;
            double bz = up[2] * down + oz * outward;
            // Swung up near the opposite of hanging, the swing from hanging has no one way round, and the turn no meaning.
            if (ux * bx + uy * by + uz * bz < -spec.Reversed) return null;
            double kx = kind == "arm" ? forward[0] : forward[0] * -1;
            double ky = kind == "arm" ? forward[1] : forward[1] * -1;
            double kz = kind == "arm" ? forward[2] : forward[2] * -1;
            // Inward is positive whichever side: the sign a turn of the bent part towards the midline makes about the hanging bone.
            double nx = ox * -1;
            double ny = oy * -1;
            double nz = oz * -1;
            double sign = Js.Or(Js.Sign((ky * nz - kz * ny) * bx + (kz * nx - kx * nz) * by + (kx * ny - ky * nx) * bz), 1);
            // The flexing way carried by the smallest rotation taking hanging onto the upper bone (half-turned the other way: reversed).
            double sx = by * uz - bz * uy;
            double sy = bz * ux - bx * uz;
            double sz = bx * uy - by * ux;
            double swing = JsMath.Sqrt(sx * sx + sy * sy + sz * sz);
            double across = bx * ux + by * uy + bz * uz;
            double ex;
            double ey;
            double ez;
            if (swing < 1e-6)
            {
                ex = across > 0 ? kx : kx * -1;
                ey = across > 0 ? ky : ky * -1;
                ez = across > 0 ? kz : kz * -1;
            }
            else
            {
                double inverse = 1 / swing;
                double turn = JsMath.Atan2(swing, across);
                // (TurnedBy's arithmetic, in numbers.)
                double nax = sx * inverse;
                double nay = sy * inverse;
                double naz = sz * inverse;
                double ncos = JsMath.Cos(turn);
                double nsin = JsMath.Sin(turn);
                double nkeep = (nax * kx + nay * ky + naz * kz) * (1 - ncos);
                ex = kx * ncos + (nay * kz - naz * ky) * nsin + nax * nkeep;
                ey = ky * ncos + (naz * kx - nax * kz) * nsin + nay * nkeep;
                ez = kz * ncos + (nax * ky - nay * kx) * nsin + naz * nkeep;
            }
            double fu = fx * ux + fy * uy + fz * uz;
            double tx = fx - ux * fu;
            double ty = fy - uy * fu;
            double tz = fz - uz * fu;
            double twist = sign * JsMath.Atan2((ey * tz - ez * ty) * ux + (ez * tx - ex * tz) * uy + (ex * ty - ey * tx) * uz, ex * tx + ey * ty + ez * tz);
            into.Twist = twist;
            into.Elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, ux * up[0] + uy * up[1] + uz * up[2])));
            into.Bend = bend;
            return into;
        }

        /// <summary>
        /// The turn's limits at this elevation (WORLD.limbTwist[kind]): `kind` is "arm" or "leg". (Another kind reads a key of limbTwist that is not
        /// a range: the source throws or gives NaN there; this throws.)
        /// </summary>
        public static TwistLimits TwistRange(Tables t, string kind, double elevation)
        {
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            if (kind == "arm")
            {
                CfgWorldLimbTwistArm a = spec.Arm;
                return Range(a.Low.Inward, a.Low.Outward, a.High.Inward, a.High.Outward, a.LowAt, a.HighAt, elevation);
            }
            if (kind == "leg")
            {
                CfgWorldLimbTwistLeg l = spec.Leg;
                return Range(l.Low.Inward, l.Low.Outward, l.High.Inward, l.High.Outward, l.LowAt, l.HighAt, elevation);
            }
            throw new ArgumentException("WORLD.limbTwist." + kind + " is not a limb's range");
        }

        private static TwistLimits Range(double lowInward, double lowOutward, double highInward, double highOutward, double lowAt, double highAt, double elevation)
        {
            double share = Js.Max(0, Js.Min(1, (elevation - lowAt) / (highAt - lowAt)));
            return new TwistLimits { Inward = lowInward + (highInward - lowInward) * share, Outward = lowOutward + (highOutward - lowOutward) * share };
        }

        /// <summary>How far (rad) a turn is past its range, <paramref name="margin"/> inside it: + inward, - outward, 0 within (and for no turn).</summary>
        public static double TwistExcess(Tables t, string kind, LimbTurn turn, double margin = 0)
        {
            if (turn == null) return 0;
            TwistLimits range = TwistRange(t, kind, turn.Elevation);
            if (turn.Twist > range.Inward - margin) return turn.Twist - (range.Inward - margin);
            if (turn.Twist < -(range.Outward - margin)) return turn.Twist + (range.Outward - margin);
            return 0;
        }

        /// <summary>TwistExcess without the TwistLimits object (the same arithmetic).</summary>
        public static double TwistExcessFast(Tables t, string kind, LimbTurn turn, double margin = 0)
        {
            if (turn == null) return 0;
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            double inward;
            double outward;
            double elevation = turn.Elevation;
            if (kind == "arm")
            {
                CfgWorldLimbTwistArm a = spec.Arm;
                double share = Js.Max(0, Js.Min(1, (elevation - a.LowAt) / (a.HighAt - a.LowAt)));
                inward = a.Low.Inward + (a.High.Inward - a.Low.Inward) * share;
                outward = a.Low.Outward + (a.High.Outward - a.Low.Outward) * share;
            }
            else if (kind == "leg")
            {
                CfgWorldLimbTwistLeg l = spec.Leg;
                double share = Js.Max(0, Js.Min(1, (elevation - l.LowAt) / (l.HighAt - l.LowAt)));
                inward = l.Low.Inward + (l.High.Inward - l.Low.Inward) * share;
                outward = l.Low.Outward + (l.High.Outward - l.Low.Outward) * share;
            }
            else throw new ArgumentException("WORLD.limbTwist." + kind + " is not a limb's range");
            if (turn.Twist > inward - margin) return turn.Twist - (inward - margin);
            if (turn.Twist < -(outward - margin)) return turn.Twist + (outward - margin);
            return 0;
        }

        /// <summary>The angle (rad) between a held weapon and the forearm holding it.</summary>
        public static double WristAngle(double[] elbow, double[] hand, double[] bladeDir)
        {
            double[] forearm = V3.Normalize(V3.Sub(hand, elbow));
            return JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(forearm, V3.Normalize(bladeDir)))));
        }

        /// <summary>
        /// A body's shoulder range (WORLD.joint.shoulder), as its build has it: a build's own (`inputs.build.shoulder`) spread over a man's, a new
        /// object; else WORLD's own object (as the source returns it). A key the build's holds as undefined reads NaN, one it holds as null 0, as
        /// JS's arithmetic reads them.
        /// </summary>
        public static CfgWorldJointShoulder ShoulderRangeOf(Tables t, BodyModel body)
        {
            CfgWorldJointShoulder world = t.Config.World.Joint.Shoulder;
            BuildShoulder own = body?.Inputs?.Build?.Shoulder;
            if (own == null) return world;
            CfgWorldJointShoulder range = world.Clone();
            if (own.Has("hanging")) range.Hanging = Own(own, "hanging", own.Hanging);
            if (own.Has("level")) range.Level = Own(own, "level", own.Level);
            if (own.Has("overhead")) range.Overhead = Own(own, "overhead", own.Overhead);
            return range;
        }

        private static double Own(BuildShoulder own, string key, double? value) => own.IsUndefined(key) ? double.NaN : value ?? 0;

        /// <summary>
        /// How far (rad) the upper arm may point behind the trunk's coronal plane at this elevation (rad above the shoulders' level): hanging
        /// with the arm down, level out at the side, overhead raised; straight lines between.
        /// </summary>
        public static double ShoulderBehindLimit(CfgWorldJointShoulder range, double elevation)
        {
            double share = Js.Max(-1, Js.Min(1, elevation / (Math.PI / 2)));
            return share <= 0 ? range.Level + (range.Hanging - range.Level) * -share : range.Level + (range.Overhead - range.Level) * share;
        }

        /// <summary>How far (rad) an upper arm from <paramref name="shoulder"/> to <paramref name="elbow"/> points behind the trunk past its range: 0 within it.</summary>
        public static double ShoulderExcess(TrunkAxes axes, CfgWorldJointShoulder range, double[] shoulder, double[] elbow)
        {
            if (axes == null || range == null) return 0;
            double[] upper = V3.Sub(elbow, shoulder);
            double length = V3.Length(upper);
            if (length < 1e-6) return 0;
            double behind = JsMath.Asin(Js.Max(-1, Js.Min(1, -V3.Dot(upper, axes.Forward) / length)));
            double elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, V3.Dot(upper, axes.Up) / length)));
            return Js.Max(0, behind - ShoulderBehindLimit(range, elevation));
        }

        // joints.js:203 poseExcess (private): the turn's excess (unless `twist` is false), the blade past the wrist's reach, the upper arm behind
        // the trunk past `shoulder`. 0 within range.
        private static double PoseExcess(Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end, double[] bladeDir, double margin, CfgWorldJointShoulder shoulder, bool twist)
        {
            double excess = 0;
            if (twist) excess += Math.Abs(TwistExcess(t, kind, LimbTwist(t, axes, kind, side, root, middle, end), margin));
            if (bladeDir != null) excess += Js.Max(0, WristAngle(middle, end, bladeDir) - (t.Config.World.LimbTwist.WristBack - margin));
            if (shoulder != null && kind == "arm") excess += ShoulderExcess(axes, shoulder, root, middle);
            return excess;
        }

        // PoseExcess's arithmetic over the pool (a LimbTurn of the pool's, no new array or object), for the common case: the limb in range.
        private static double PoseExcessPooled(V3Pool pool, Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end, double[] bladeDir, double margin, CfgWorldJointShoulder shoulder, bool twist)
        {
            int mark = pool.Mark();
            double excess = 0;
            if (twist) excess += System.Math.Abs(TwistExcessFast(t, kind, LimbTwistInto(pool.TurnA, t, axes, kind, side, root, middle, end), margin));
            if (bladeDir != null)
            {
                // WristAngle
                double[] forearm = pool.Normalize(pool.Sub(end, middle));
                double wrist = JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(forearm, pool.Normalize(bladeDir)))));
                excess += Js.Max(0, wrist - (t.Config.World.LimbTwist.WristBack - margin));
            }
            if (shoulder != null && kind == "arm")
            {
                // ShoulderExcess (axes is not null here)
                double[] upper = pool.Sub(middle, root);
                double length = V3.Length(upper);
                if (length >= 1e-6)
                {
                    double behind = JsMath.Asin(Js.Max(-1, Js.Min(1, -V3.Dot(upper, axes.Forward) / length)));
                    double elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, V3.Dot(upper, axes.Up) / length)));
                    excess += Js.Max(0, behind - ShoulderBehindLimit(shoulder, elevation));
                }
            }
            pool.Release(mark);
            return excess;
        }

        /// <summary>
        /// SwivelIntoRange, the middle joint itself (no new array, as no object) while the limb is within range, its test run over <paramref name="pool"/>;
        /// out of range it is the same call as without the pool.
        /// </summary>
        public static double[] SwivelIntoRange(V3Pool pool, Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end,
            double[] bladeDir = null, double margin = 0, double samples = 24, CfgWorldJointShoulder shoulder = null, bool twist = true)
        {
            if (axes == null || PoseExcessPooled(pool, t, axes, kind, side, root, middle, end, bladeDir, margin, shoulder, twist) == 0) return middle;
            // (The search below, the same steps in the same order, its points in the pool and only the answer kept, a slot of the caller's.)
            double[] answer = pool.Take();
            int mark = pool.Mark();
            double[] line = pool.Sub(end, root);
            double length = V3.Length(line);
            if (length < 1e-6) { pool.Release(mark); return middle; }
            double[] axis = pool.Scale(line, 1 / length);
            double[] centre = pool.Add(root, pool.Scale(axis, V3.Dot(pool.Sub(middle, root), axis)));
            double[] offset = pool.Sub(middle, centre);
            if (V3.Length(offset) < 1e-6) { pool.Release(mark); return middle; }
            double[] At(double angle) => pool.Add(centre, pool.TurnAbout(offset, axis, angle));
            double ExcessAt(double angle)
            {
                int inner = pool.Mark();
                double excess = PoseExcessPooled(pool, t, axes, kind, side, root, At(angle), end, bladeDir, margin, shoulder, twist);
                pool.Release(inner);
                return excess;
            }
            double? best = null;
            double leastExcess = double.PositiveInfinity;
            double leastAngle = 0;
            for (double step = 1; step <= samples / 2 && best == null; step += 1)
            {
                for (int d = 0; d < 2; d++)
                {
                    double direction = d == 0 ? 1 : -1;
                    double angle = direction * step * 2 * Math.PI / samples;
                    double excess = ExcessAt(angle);
                    if (excess == 0)
                    {
                        best = angle;
                        break;
                    }
                    if (excess < leastExcess)
                    {
                        leastExcess = excess;
                        leastAngle = angle;
                    }
                }
            }
            double found = leastAngle;
            if (best != null)
            {
                double outside = best.Value - Js.Sign(best.Value) * (2 * Math.PI / samples);
                double inside = best.Value;
                for (int halving = 0; halving < 6; halving += 1)
                {
                    double mid = (outside + inside) / 2;
                    if (ExcessAt(mid) == 0) inside = mid;
                    else outside = mid;
                }
                found = inside;
            }
            double[] at = At(found);
            answer[0] = at[0]; answer[1] = at[1]; answer[2] = at[2];
            pool.Release(mark);
            return answer;
        }

        /// <summary>
        /// A middle joint (elbow, knee) swivelled about the root-end line, both ends kept, to the nearest place where the limb is within range
        /// (<paramref name="margin"/> inside it); where nowhere is, the least-out place. `shoulder` (a range) also keeps an elbow from pointing too far
        /// behind the trunk; `twist` false leaves the turn out. Returns the middle joint's position (<paramref name="middle"/> itself where it is in range).
        /// </summary>
        public static double[] SwivelIntoRange(Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end,
            double[] bladeDir = null, double margin = 0, double samples = 24, CfgWorldJointShoulder shoulder = null, bool twist = true)
        {
            if (axes == null || PoseExcess(t, axes, kind, side, root, middle, end, bladeDir, margin, shoulder, twist) == 0) return middle;
            double[] line = V3.Sub(end, root);
            double length = V3.Length(line);
            if (length < 1e-6) return middle;
            double[] axis = V3.Scale(line, 1 / length);
            double[] centre = V3.Add(root, V3.Scale(axis, V3.Dot(V3.Sub(middle, root), axis)));
            double[] offset = V3.Sub(middle, centre);
            if (V3.Length(offset) < 1e-6) return middle;
            double[] At(double angle) => V3.Add(centre, TurnAbout(offset, axis, angle));
            double ExcessAt(double angle) => PoseExcess(t, axes, kind, side, root, At(angle), end, bladeDir, margin, shoulder, twist);
            // The nearest angle either way that is in range: sampled, then the edge found by halving, so the joint moves no further round than it must.
            double? best = null;
            double leastExcess = double.PositiveInfinity;
            double leastAngle = 0;
            for (double step = 1; step <= samples / 2 && best == null; step += 1)
            {
                for (int d = 0; d < 2; d++)
                {
                    double direction = d == 0 ? 1 : -1;
                    double angle = direction * step * 2 * Math.PI / samples;
                    double excess = ExcessAt(angle);
                    if (excess == 0)
                    {
                        best = angle;
                        break;
                    }
                    if (excess < leastExcess)
                    {
                        leastExcess = excess;
                        leastAngle = angle;
                    }
                }
            }
            if (best == null) return At(leastAngle);
            double outside = best.Value - Js.Sign(best.Value) * (2 * Math.PI / samples);
            double inside = best.Value;
            for (int halving = 0; halving < 6; halving += 1)
            {
                double mid = (outside + inside) / 2;
                if (ExcessAt(mid) == 0) inside = mid;
                else outside = mid;
            }
            return At(inside);
        }
    }
}
