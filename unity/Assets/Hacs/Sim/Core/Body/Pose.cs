// src/pose.js (slice C6b.3), all but vec and the yaw helpers (:114-159, C6a's V3 and Yaw): the desired pose in the fighter's own frame (x
// forward, y up, z to his left, the origin on the floor between his feet) that the motors chase, the rest pose the constraints are measured
// from, and the arm and leg helpers the physics' own poses share (twoBoneIK, clampReach, tiltToward, lockedHead, restArmAngle ...).
// POSE is gen-pose's (t.Pose.Pose); WORLD is t.Config.World. Every expression is the source's, in its order of evaluation.
//
// desiredPose reads the man's intent through IPoseIntent and its stance through IPoseStance (seams named after the JS keys, D10): the
// engine's Intent and Stance implement them (C7), and `{ stance }` is an intent with only its stance. A pose is a List of 15 points (the
// census's `fighter.desired`); a point the intent gives is placed as that array itself, as the source's `out[i] = intent.x` is.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim
{
    /// <summary>
    /// What desiredPose reads of `intent.stance` (a style's, blended: physics.js blendStance). The first five are spread over POSE's own
    /// (`{ blade, crouch, width: 1, lean, guardHeight: 0, ...intent.stance }`): null where the stance lacks the key; a key holding undefined
    /// is NaN there and one holding null 0, as the arithmetic reads them. The rest are read with `??`: null for undefined or null.
    /// </summary>
    // SEAM (C7): the engine's Stance implements this (its `guard` is a census need, scratchpad needs/c6b3.md).
    public interface IPoseStance
    {
        double? Blade { get; }
        double? Crouch { get; }
        double? Width { get; }
        double? Lean { get; }
        double? GuardHeight { get; }
        double? Stagger { get; }
        double? Even { get; }
        double? Weight { get; }
        /// <summary>`stance.guard?.lead`: the lead fist's place, relative to the head in heights.</summary>
        double[] GuardLead { get; }
        /// <summary>`stance.guard?.rear`.</summary>
        double[] GuardRear { get; }
    }

    /// <summary>
    /// What desiredPose reads of the intent (pose.js:211-218): numbers null for undefined or null (`?? d`, or a truth test of a number);
    /// points (number[3], his frame) null for undefined; flags read for their truth only.
    /// </summary>
    // SEAM (C7): the engine's Intent implements this (`check`, `lElbow` and `rElbow` are census needs, scratchpad needs/c6b3.md).
    public interface IPoseIntent
    {
        IPoseStance Stance { get; }
        double? Twist { get; }
        double? Dip { get; }
        /// <summary>A run's lean into a turn (rad, positive to his left); read for its truth and as a number.</summary>
        double? Bank { get; }
        double? HipYaw { get; }
        double? HipRoll { get; }
        double? Lean { get; }
        double? Roll { get; }
        double? Shift { get; }
        double? Sway { get; }
        double? KneeOut { get; }
        double? WeaponReach { get; }
        double? RunArms { get; }
        double[] HeadOffset { get; }
        double[] LHand { get; }
        double[] RHand { get; }
        double[] LElbow { get; }
        double[] RElbow { get; }
        double[] LFoot { get; }
        double[] RFoot { get; }
        double[] LKnee { get; }
        double[] RKnee { get; }
        double[] BladeDir { get; }
        double[] OffBladeDir { get; }
        bool Check { get; }
        bool GuardTight { get; }
        bool WindingUp { get; }
        bool Swinging { get; }
        bool OffWindingUp { get; }
        bool OffSwinging { get; }
        ReachOut ReachOut { get; }
        Sided<double[]> GuardOffset { get; }
        IReadOnlyList<string> WeaponArms { get; }
        string PolearmRear { get; }
        /// <summary>What each hand works against (Intent.LAgainst): the point it pulls from or pushes at, or null.</summary>
        double[] LAgainst { get; }
        double[] RAgainst { get; }
        string OffArm { get; }
        string ShieldArm { get; }
    }

    /// <summary>armClearance's result (pose.js:66): the trunk's half-width and half-depth a free arm's inner surface clears, plus that arm's girth (m).</summary>
    public sealed class TrunkClearance
    {
        public readonly double Across;
        public readonly double Fore;

        public TrunkClearance(double across, double fore)
        {
            Across = across;
            Fore = fore;
        }
    }

    public static class Pose
    {
        /// <summary>`{}`: the intent of restPose and of desiredPose called with none.</summary>
        private sealed class NoIntent : IPoseIntent
        {
            public IPoseStance Stance => null;
            public double? Twist => null;
            public double? Dip => null;
            public double? Bank => null;
            public double? HipYaw => null;
            public double? HipRoll => null;
            public double? Lean => null;
            public double? Roll => null;
            public double? Shift => null;
            public double? Sway => null;
            public double? KneeOut => null;
            public double? WeaponReach => null;
            public double? RunArms => null;
            public double[] HeadOffset => null;
            public double[] LHand => null;
            public double[] RHand => null;
            public double[] LElbow => null;
            public double[] RElbow => null;
            public double[] LFoot => null;
            public double[] RFoot => null;
            public double[] LKnee => null;
            public double[] RKnee => null;
            public double[] BladeDir => null;
            public double[] OffBladeDir => null;
            public bool Check => false;
            public bool GuardTight => false;
            public bool WindingUp => false;
            public bool Swinging => false;
            public bool OffWindingUp => false;
            public bool OffSwinging => false;
            public ReachOut ReachOut => null;
            public Sided<double[]> GuardOffset => null;
            public IReadOnlyList<string> WeaponArms => null;
            public string PolearmRear => null;
            public double[] LAgainst => null;
            public double[] RAgainst => null;
            public string OffArm => null;
            public string ShieldArm => null;
        }

        private static readonly NoIntent Empty = new NoIntent();

        /// <summary>A JS truth test of a number that may be undefined.</summary>
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        private static double HeightOf(BodyModel body) => body.HeightM ?? double.NaN;

        /// <summary>armClearance(body) (pose.js:66): the trunk's half-width and half-depth a free arm's inner surface clears, plus that arm's girth (m).</summary>
        public static TrunkClearance ArmClearance(Tables t, BodyModel body)
        {
            double trunk = body.Segments["trunk"].SkinRadius;
            double arm = body.Segments["lUpperArm"].SkinRadius;
            PoseArmClear spec = t.Pose.Pose.ArmClear;
            return new TrunkClearance(trunk * spec.WidthShare + arm + spec.Margin, trunk / spec.WidthShare + arm + spec.Margin);
        }

        /// <summary>
        /// restArmAngle(body) (pose.js:78): the angle (rad from the vertical) an upper arm hangs at, at rest: just enough that its elbow's inner
        /// surface clears the trunk's side, from the shoulder joint's own width; never under 3 degrees.
        /// </summary>
        public static double RestArmAngle(Tables t, BodyModel body)
        {
            const double least = (3 * Math.PI) / 180;
            double need = ArmClearance(t, body).Across - body.Lengths.ShoulderSpan / 2;
            return Js.Max(least, JsMath.Asin(Js.Min(0.9, Js.Max(0, need / body.Lengths.UpperArm))));
        }

        /// <summary>
        /// elbowClearOfTrunk(body, axes, pelvis, shoulder, elbow, hand) (pose.js:88): the elbow turned about the shoulder-hand line (its hand and
        /// shoulder kept) until it stands clear of the trunk (an ellipse round the pelvis-neck axis in the shoulders' frame), by the least turn
        /// either way; the elbow itself where it is clear, or nowhere is.
        /// </summary>
        public static double[] ElbowClearOfTrunk(Tables t, BodyModel body, TrunkAxes axes, double[] pelvis, double[] shoulder, double[] elbow, double[] hand)
        {
            if (axes == null) return elbow;
            TrunkClearance clear = ArmClearance(t, body);
            double Outside(double[] point)
            {
                double[] rel = V3.Sub(point, pelvis);
                double across = V3.Dot(rel, axes.Left);
                double fore = V3.Dot(rel, axes.Forward);
                return JsMath.Pow(across / clear.Across, 2) + JsMath.Pow(fore / clear.Fore, 2);
            }
            if (Outside(elbow) >= 1) return elbow;
            double[] line = V3.Sub(hand, shoulder);
            double length = V3.Length(line);
            if (length < 1e-6) return elbow;
            double[] axis = V3.Scale(line, 1 / length);
            double[] centre = V3.Add(shoulder, V3.Scale(axis, V3.Dot(V3.Sub(elbow, shoulder), axis)));
            double[] arm = V3.Sub(elbow, centre);
            double[] Turned(double angle) => V3.Add(centre, V3.Add(V3.Scale(arm, JsMath.Cos(angle)), V3.Scale(V3.Cross(axis, arm), JsMath.Sin(angle))));
            for (double step = 1; step <= 24; step += 1)
            {
                for (int s = 0; s < 2; s++)
                {
                    double sign = s == 0 ? 1 : -1;
                    double[] candidate = Turned((sign * step * Math.PI) / 24);
                    if (Outside(candidate) >= 1) return candidate;
                }
            }
            return elbow;
        }

        /// <summary>
        /// ElbowClearOfTrunk over the pool: the elbow itself where it is clear (the common case, nothing made), else a new array turned as the plain one
        /// turns it; its temporaries are slots, released before it returns.
        /// </summary>
        public static double[] ElbowClearOfTrunk(V3Pool pool, Tables t, BodyModel body, TrunkAxes axes, double[] pelvis, double[] shoulder, double[] elbow, double[] hand, V3Pool keep = null)
        {
            if (axes == null) return elbow;
            // ArmClearance(t, body), its two numbers.
            double trunkRadius = body.Segments["trunk"].SkinRadius;
            double armRadius = body.Segments["lUpperArm"].SkinRadius;
            PoseArmClear spec = t.Pose.Pose.ArmClear;
            double clearAcross = trunkRadius * spec.WidthShare + armRadius + spec.Margin;
            double clearFore = trunkRadius / spec.WidthShare + armRadius + spec.Margin;
            if (Outside(elbow, pelvis, axes, clearAcross, clearFore) >= 1) return elbow;
            int mark = pool.Mark();
            double[] line = pool.Sub(hand, shoulder);
            double length = V3.Length(line);
            if (length < 1e-6) { pool.Release(mark); return elbow; }
            double[] axis = pool.Scale(line, 1 / length);
            double[] centre = pool.Add(shoulder, pool.Scale(axis, V3.Dot(pool.Sub(elbow, shoulder), axis)));
            double[] arm = pool.Sub(elbow, centre);
            double[] result = elbow;
            for (double step = 1; step <= 24 && ReferenceEquals(result, elbow); step += 1)
            {
                for (int s = 0; s < 2; s++)
                {
                    double sign = s == 0 ? 1 : -1;
                    double angle = (sign * step * Math.PI) / 24;
                    int inner = pool.Mark();
                    double[] candidate = pool.Add(centre, pool.Add(pool.Scale(arm, JsMath.Cos(angle)), pool.Scale(pool.Cross(axis, arm), JsMath.Sin(angle))));
                    if (Outside(candidate, pelvis, axes, clearAcross, clearFore) >= 1)
                    {
                        result = Own(keep, candidate[0], candidate[1], candidate[2]);
                        break;
                    }
                    pool.Release(inner);
                }
            }
            pool.Release(mark);
            return result;
        }

        /// <summary>The room (m) a pose leaves between an arm and the trunk or the head beyond touching, so that the solver's contact is not what holds a posed arm.</summary>
        private const double PosedArmRoom = 0.01;

        // How deep (m) an arm's two bones lie in the trunk, or its forearm in the head, in a pose (0 clear), and the way out (the pose's frame) for the deepest.
        private static double ArmInBody(BodyVolume volume, in SpineFrame spine, double[] head, double[] shoulder, double ex, double ey, double ez, double[] hand, out double wx, out double wy, out double wz)
        {
            wx = 0; wy = 0; wz = 0;
            double depth = 0;
            if (volume.Deepest(spine, true, volume.Forearm + PosedArmRoom, ex, ey, ez, hand[0], hand[1], hand[2], 0, out TrunkContact fore))
            {
                fore.Normal(out double across, out double ahead);
                depth = fore.Exit(across, ahead);
                spine.Outward(fore.U, across, ahead, out wx, out wy, out wz);
            }
            if (volume.Deepest(spine, true, volume.UpperArm + PosedArmRoom, shoulder[0], shoulder[1], shoulder[2], ex, ey, ez, BodyVolume.UpperArmFrom, out TrunkContact upper))
            {
                upper.Normal(out double across, out double ahead);
                double own = upper.Exit(across, ahead);
                if (own > depth) { depth = own; spine.Outward(upper.U, across, ahead, out wx, out wy, out wz); }
            }
            // The forearm against the head (a ball): the place on it nearest the head's middle.
            double fx = hand[0] - ex, fy = hand[1] - ey, fz = hand[2] - ez, size = fx * fx + fy * fy + fz * fz;
            double s = size < 1e-12 ? 0 : ((head[0] - ex) * fx + (head[1] - ey) * fy + (head[2] - ez) * fz) / size;
            if (s < 0) s = 0; else if (s > 1) s = 1;
            double hx = ex + fx * s - head[0], hy = ey + fy * s - head[1], hz = ez + fz * s - head[2];
            double apart = JsMath.Sqrt(hx * hx + hy * hy + hz * hz);
            double inHead = volume.Head + volume.Forearm + PosedArmRoom - apart;
            if (inHead > depth + 1e-6 && inHead > 1e-6)
            {
                depth = inHead;
                if (apart < 1e-6) { wx = 1; wy = 0; wz = 0; } else { wx = hx / apart; wy = hy / apart; wz = hz / apart; }
            }
            // And against what he wears on it (Body/HeadPiece.cs), where the forearm is within its furthest reach.
            HeadPiece piece = volume.Piece;
            if (piece != null)
            {
                piece.Looks += 1;
                if (apart < piece.Reach + volume.Forearm + PosedArmRoom
                    && HeadFrame.From(head[0], head[1], head[2], spine.Px + spine.Ux * spine.Length, spine.Py + spine.Uy * spine.Length, spine.Pz + spine.Uz * spine.Length, spine.Sx, spine.Sy, spine.Sz, out HeadFrame worn)
                    && piece.Deepest(worn, ex, ey, ez, hand[0], hand[1], hand[2], volume.Forearm + PosedArmRoom, out _, out double px, out double py, out double pz, out double deep) && deep > depth + 1e-6)
                {
                    depth = deep; wx = px; wy = py; wz = pz;
                }
            }
            return depth;
        }

        // The upper arm from the shoulder to (ex, ey, ez) past the shoulder's range, behind the trunk or across it (rad; 0 within).
        private static double ShoulderOut(TrunkAxes axes, CfgWorldJointShoulder range, bool left, double[] shoulder, double ex, double ey, double ez)
        {
            if (axes == null) return 0;
            double ux = ex - shoulder[0], uy = ey - shoulder[1], uz = ez - shoulder[2];
            double length = JsMath.Sqrt(ux * ux + uy * uy + uz * uz);
            if (length < 1e-6) return 0;
            // (An elbow forward of the shoulder and little across is within both, at any height: the common case, and no angle is taken.)
            double back = -(ux * axes.Forward[0] + uy * axes.Forward[1] + uz * axes.Forward[2]) / length, over = (left ? -1 : 1) * (ux * axes.Left[0] + uy * axes.Left[1] + uz * axes.Left[2]) / length;
            if (back <= 0 && over <= Hacs.Sim.Body.Anatomy.SinLeastAcross && range.Hanging >= 0 && range.Level >= 0 && range.Overhead >= 0) return 0;
            double elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, (ux * axes.Up[0] + uy * axes.Up[1] + uz * axes.Up[2]) / length)));
            double behind = JsMath.Asin(Js.Max(-1, Js.Min(1, back)));
            double across = JsMath.Asin(Js.Max(-1, Js.Min(1, over)));
            return Js.Max(0, behind - Joints.ShoulderBehindLimit(range, elevation)) + Js.Max(0, across - Hacs.Sim.Body.Anatomy.ShoulderAcrossLimit(elevation));
        }

        // An elbow at (ex, ey, ez) bent to the wrong side of the line from its shoulder to its hand, as the solver's hinge holds it (Solver.Hinge, the
        // same side; rad as it counts them, 0 within): an elbow is not turned to where the hinge would turn it back and count it wrenched.
        private static double ElbowOut(double sideX, double sideY, double sideZ, double forearm, double[] shoulder, double ex, double ey, double ez, double[] hand)
        {
            if (sideX == 0 && sideY == 0 && sideZ == 0) return 0;
            double lx = hand[0] - shoulder[0], ly = hand[1] - shoulder[1], lz = hand[2] - shoulder[2];
            double length = JsMath.Sqrt(lx * lx + ly * ly + lz * lz);
            if (length < 1e-6) return 0;
            lx /= length; ly /= length; lz /= length;
            double along = (ex - shoulder[0]) * lx + (ey - shoulder[1]) * ly + (ez - shoulder[2]) * lz;
            double bend = (ex - shoulder[0] - lx * along) * sideX + (ey - shoulder[1] - ly * along) * sideY + (ez - shoulder[2] - lz * along) * sideZ;
            return bend >= 0 ? 0 : 2 * JsMath.Asin(Js.Min(1, -bend / forearm));
        }

        /// <summary>
        /// An arm kept out of the trunk and the head in a pose: where its upper arm or its forearm (capsules, Body/BodyVolume.cs) would lie in them, the
        /// elbow is turned about the shoulder-hand line (both kept) until they clear with the shoulder still in its range: the lesser turn of the two
        /// ways round (and the elbow on the side of the arm's line that its hinge bends to), found to a fine angle so that it changes smoothly as he moves, and the way that takes the elbow out from his spine unless the
        /// other is under half as far (so two near-equal ways do not swap from step to step). Where no elbow clears, the one that lies least deep, and
        /// <paramref name="need"/>: how far the hand must give way, out of the body (else null). The elbow itself (no new array) where the arm is
        /// clear: the common case.
        /// </summary>
        private static double[] ArmClearOfTrunk(V3Pool pool, BodyVolume volume, in SpineFrame spine, double[] head, TrunkAxes axes, CfgWorldJointShoulder range, bool left, double[] shoulder, double[] elbow, double[] hand, out double[] need, bool last = true, TrunkAxes hips = null, bool weaponArm = false, double forearm = 1, V3Pool keep = null)
        {
            need = null;
            double depth = ArmInBody(volume, spine, head, shoulder, elbow[0], elbow[1], elbow[2], hand, out double wx, out double wy, out double wz);
            // (clear, and the shoulder within its range across him as well as behind: the limits the solver holds are never asked against)
            if (depth <= 0 && ShoulderOut(axes, range, left, shoulder, elbow[0], elbow[1], elbow[2]) <= 0) return elbow;
            // (The hand itself asked into the trunk: no elbow clears that. It gives way at once, and the arm is made again from where it then is.)
            if (!last && volume.Deepest(spine, true, volume.Forearm + PosedArmRoom, hand[0], hand[1], hand[2], hand[0], hand[1], hand[2], 0, out TrunkContact held))
            {
                held.Normal(out double heldAcross, out double heldAhead);
                double heldDepth = held.Exit(heldAcross, heldAhead);
                if (heldDepth > 1e-6)
                {
                    spine.Outward(held.U, heldAcross, heldAhead, out double gx, out double gy, out double gz);
                    need = pool.Of(gx * heldDepth, gy * heldDepth, gz * heldDepth);
                    return elbow;
                }
            }
            // (The side an elbow bends to, as the solver's hinge has it: down and out, a weapon's arm a little forward, a free one back.)
            double sideX = 0, sideY = 0, sideZ = 0;
            if (axes != null && hips != null)
            {
                double fore = weaponArm ? 0.15 : -0.4, outSide = left ? 0.5 : -0.5;
                sideX = hips.Forward[0] * fore - axes.Up[0] + axes.Left[0] * outSide; sideY = hips.Forward[1] * fore - axes.Up[1] + axes.Left[1] * outSide; sideZ = hips.Forward[2] * fore - axes.Up[2] + axes.Left[2] * outSide;
                double size = JsMath.Sqrt(sideX * sideX + sideY * sideY + sideZ * sideZ);
                if (size > 1e-9) { sideX /= size; sideY /= size; sideZ /= size; }
            }
            double lx = hand[0] - shoulder[0], ly = hand[1] - shoulder[1], lz = hand[2] - shoulder[2];
            double length = JsMath.Sqrt(lx * lx + ly * ly + lz * lz);
            double bestX = elbow[0], bestY = elbow[1], bestZ = elbow[2];
            if (length >= 1e-6)
            {
                lx /= length; ly /= length; lz /= length;
                double along = (elbow[0] - shoulder[0]) * lx + (elbow[1] - shoulder[1]) * ly + (elbow[2] - shoulder[2]) * lz;
                double cx = shoulder[0] + lx * along, cy = shoulder[1] + ly * along, cz = shoulder[2] + lz * along;
                double ax = elbow[0] - cx, ay = elbow[1] - cy, az = elbow[2] - cz;
                // (axis x arm)
                double tx = ly * az - lz * ay, ty = lz * ax - lx * az, tz = lx * ay - ly * ax;
                // (a radian out of the shoulder's range weighed as 0.3 m in the body)
                double least = depth + 0.3 * (ShoulderOut(axes, range, left, shoulder, elbow[0], elbow[1], elbow[2]) + ElbowOut(sideX, sideY, sideZ, forearm, shoulder, elbow[0], elbow[1], elbow[2], hand));
                const int Steps = 12;
                const double Step = Math.PI / Steps;
                // The first clear turn each way round (0: none), each then found finely between the last turn that was not clear and it.
                // (The way out from his spine is tried first; the other way only as far as it could still be chosen: under half the first's turn.)
                double clearUp = 0, clearDown = 0;
                double fromSpineX = elbow[0] - spine.Px, fromSpineY = elbow[1] - spine.Py, fromSpineZ = elbow[2] - spine.Pz;
                double upSpine = fromSpineX * spine.Ux + fromSpineY * spine.Uy + fromSpineZ * spine.Uz;
                fromSpineX -= spine.Ux * upSpine; fromSpineY -= spine.Uy * upSpine; fromSpineZ -= spine.Uz * upSpine;
                bool upIsOut = tx * fromSpineX + ty * fromSpineY + tz * fromSpineZ >= 0;
                for (int order = 0; order < 2; order++)
                {
                    int way = (order == 0) == upIsOut ? 0 : 1;
                    double sign = way == 0 ? 1 : -1;
                    double found = upIsOut ? clearUp : clearDown;
                    for (int step = 1; step <= Steps; step++)
                    {
                        if (order == 1 && found > 0 && (step - 1) * Step >= 0.5 * found) break;
                        double angle = sign * step * Step, cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
                        double ex = cx + ax * cos + tx * sin, ey = cy + ay * cos + ty * sin, ez = cz + az * cos + tz * sin;
                        double outOfRange = ShoulderOut(axes, range, left, shoulder, ex, ey, ez) + ElbowOut(sideX, sideY, sideZ, forearm, shoulder, ex, ey, ez, hand);
                        double deep = ArmInBody(volume, spine, head, shoulder, ex, ey, ez, hand, out double nx, out double ny, out double nz);
                        if (deep <= 0 && outOfRange <= 0)
                        {
                            double low = (step - 1) * Step, high = step * Step;
                            for (int halving = 0; halving < 5; halving++)
                            {
                                double mid = (low + high) / 2, c2 = JsMath.Cos(sign * mid), s2 = JsMath.Sin(sign * mid);
                                double mx = cx + ax * c2 + tx * s2, my = cy + ay * c2 + ty * s2, mz = cz + az * c2 + tz * s2;
                                if (ArmInBody(volume, spine, head, shoulder, mx, my, mz, hand, out _, out _, out _) <= 0 && ShoulderOut(axes, range, left, shoulder, mx, my, mz) <= 0 && ElbowOut(sideX, sideY, sideZ, forearm, shoulder, mx, my, mz, hand) <= 0) high = mid;
                                else low = mid;
                            }
                            if (way == 0) clearUp = high; else clearDown = high;
                            break;
                        }
                        if (deep + 0.3 * outOfRange < least)
                        {
                            least = deep + 0.3 * outOfRange;
                            bestX = ex; bestY = ey; bestZ = ez;
                            depth = deep; wx = nx; wy = ny; wz = nz;
                        }
                    }
                }
                if (clearUp > 0 || clearDown > 0)
                {
                    // (Which way takes the elbow out from his spine: the way the tangent there leaves the spine's line, upIsOut.)
                    double outward = upIsOut ? clearUp : clearDown, inward = upIsOut ? clearDown : clearUp;
                    bool takeOut = outward > 0 && (inward <= 0 || inward >= 0.5 * outward);
                    double angle = (takeOut == upIsOut ? 1 : -1) * (takeOut ? outward : inward), cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
                    return Own(keep, cx + ax * cos + tx * sin, cy + ay * cos + ty * sin, cz + az * cos + tz * sin);
                }
            }
            if (depth > 0) need = pool.Of(wx * depth, wy * depth, wz * depth);
            return bestX == elbow[0] && bestY == elbow[1] && bestZ == elbow[2] ? elbow : Own(keep, bestX, bestY, bestZ);
        }

        // elbowClearOfTrunk's `outside(point)`: how far a point is out of the trunk's ellipse in the shoulders' frame (1 on its edge).
        private static double Outside(double[] point, double[] pelvis, TrunkAxes axes, double clearAcross, double clearFore)
        {
            double r0 = point[0] - pelvis[0], r1 = point[1] - pelvis[1], r2 = point[2] - pelvis[2];
            double[] left = axes.Left, forward = axes.Forward;
            double across = r0 * left[0] + r1 * left[1] + r2 * left[2];
            double fore = r0 * forward[0] + r1 * forward[1] + r2 * forward[2];
            return JsMath.Pow(across / clearAcross, 2) + JsMath.Pow(fore / clearFore, 2);
        }

        /// <summary>`a + b * s` by element, a new array: V3.Add(a, V3.Scale(b, s)) with no scaled array between.</summary>
        private static double[] AddScaled(V3Pool keep, double[] a, double[] b, double s) => Own(keep, a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s);

        /// <summary>twoBoneIK(root, target, upperLength, lowerLength, pole) (pose.js:162): the middle joint of a two-bone chain from root to target, bending towards pole.</summary>
        public static double[] TwoBoneIK(double[] root, double[] target, double upperLength, double lowerLength, double[] pole)
        {
            double[] toTarget = V3.Sub(target, root);
            double reach = upperLength + lowerLength;
            double distance = Js.Min(V3.Length(toTarget), reach * 0.999);
            double[] axis = V3.Normalize(toTarget);
            // Law of cosines: how far along the axis, and how far off it, the joint sits.
            double along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            double off = JsMath.Sqrt(Js.Max(0, upperLength * upperLength - along * along));
            double[] poleOff = V3.Sub(pole, V3.Scale(axis, V3.Dot(pole, axis)));
            double[] bend = V3.Normalize(V3.Length(poleOff) > 1e-6 ? poleOff : new double[] { 0, -1, 0 });
            return V3.Add(root, V3.Add(V3.Scale(axis, along), V3.Scale(bend, off)));
        }

        /// <summary>TwoBoneIK's arithmetic over the pool's slots (valid until the caller's Release), no new array.</summary>
        public static double[] TwoBoneIK(V3Pool pool, double[] root, double[] target, double upperLength, double lowerLength, double[] pole)
        {
            double[] toTarget = pool.Sub(target, root);
            double reach = upperLength + lowerLength;
            double distance = Js.Min(V3.Length(toTarget), reach * 0.999);
            double[] axis = pool.Normalize(toTarget);
            double along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            double off = JsMath.Sqrt(Js.Max(0, upperLength * upperLength - along * along));
            double[] poleOff = pool.Sub(pole, pool.Scale(axis, V3.Dot(pole, axis)));
            double[] bend = pool.Normalize(V3.Length(poleOff) > 1e-6 ? poleOff : pool.Of(0, -1, 0));
            return pool.Add(root, pool.Add(pool.Scale(axis, along), pool.Scale(bend, off)));
        }

        /// <summary>
        /// tiltToward(v, toward, angle) (pose.js:179): v tipped over from the vertical by angle (rad) towards a way on the floor (`toward`, a unit
        /// vector with no height), by Rodrigues' formula about up x toward. v itself for an angle of 0 (or NaN).
        /// </summary>
        public static double[] TiltToward(double[] v, double[] toward, double angle)
        {
            if (!Truthy(angle)) return v;
            double[] axis = { toward[2], 0, -toward[0] };
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double[] across = V3.Cross(axis, v);
            double along = V3.Dot(axis, v) * (1 - cos);
            return new[] { v[0] * cos + across[0] * sin + axis[0] * along, v[1] * cos + across[1] * sin + axis[1] * along, v[2] * cos + across[2] * sin + axis[2] * along };
        }

        /// <summary>clampReach(shoulder, target, reach) (pose.js:190): a hand target clamped to what the arm can reach from the shoulder (target itself within it).</summary>
        public static double[] ClampReach(double[] shoulder, double[] target, double reach)
        {
            double[] offset = V3.Sub(target, shoulder);
            double distance = V3.Length(offset);
            if (distance <= reach) return target;
            return V3.Add(shoulder, V3.Scale(offset, reach / distance));
        }

        /// <summary>LockedHead over the pool: the same sums, the result a slot.</summary>
        public static double[] LockedHead(V3Pool pool, BodyModel body, double[] neck, double[] up, double[] forward, double restLean)
        {
            double reach = body.Lengths.NeckToHead;
            double ahead = 0.012 * HeightOf(body) - JsMath.Sin(restLean) * reach;
            return pool.Add(neck, pool.Add(pool.Scale(up, JsMath.Cos(restLean) * reach), pool.Scale(forward, ahead)));
        }

        /// <summary>ClampReach over the pool: <paramref name="target"/> itself within reach, else a slot (kept by the caller if it keeps it).</summary>
        public static double[] ClampReach(V3Pool pool, double[] shoulder, double[] target, double reach)
        {
            int mark = pool.Mark();
            double[] offset = pool.Sub(target, shoulder);
            double distance = V3.Length(offset);
            if (distance <= reach)
            {
                pool.Release(mark);
                return target;
            }
            return pool.Add(shoulder, pool.Scale(offset, reach / distance));
        }

        /// <summary>
        /// lockedHead(body, neck, up, forward, restLean) (pose.js:204): where a head locked to the trunk sits (a jousting helm bolted to the
        /// breastplate): on the trunk's axis above the neck, tilted back by the stance's own lean. `up`, `forward` unit vectors; restLean rad.
        /// </summary>
        public static double[] LockedHead(BodyModel body, double[] neck, double[] up, double[] forward, double restLean)
        {
            double reach = body.Lengths.NeckToHead;
            double ahead = 0.012 * HeightOf(body) - JsMath.Sin(restLean) * reach;
            return V3.Add(neck, V3.Add(V3.Scale(up, JsMath.Cos(restLean) * reach), V3.Scale(forward, ahead)));
        }

        /// <summary>leaning(body, bank, hipHeight)'s result (pose.js:227, private): `roll(point)`, `turn(direction, share)` and `inward`.</summary>
        private sealed class Leaning
        {
            private readonly double _floor;
            private readonly double _bank;
            public readonly double Inward;

            // (the pool its answers are slots of; null: arrays of their own)
            private readonly V3Pool _keep;

            public Leaning(BodyModel body, double bank, double hipHeight, V3Pool keep)
            {
                _keep = keep;
                _floor = body.Lengths.Ankle;
                _bank = bank;
                Inward = (hipHeight - _floor) * JsMath.Sin(bank);
            }

            /// <summary>A direction leaned by `share` of the lean (1 the body's).</summary>
            public double[] Turn(double[] v, double share = 1)
            {
                double sin = JsMath.Sin(_bank * share);
                double cos = JsMath.Cos(_bank * share);
                return Own(_keep, v[0], v[1] * cos - v[2] * sin, v[1] * sin + v[2] * cos);
            }

            /// <summary>A point rolled about the floor under him, the hips moved in towards the curve's centre.</summary>
            public double[] Roll(double[] p)
            {
                // (Turn's array is its own answer: the floor and the lean put on it in place)
                double[] rolled = Turn(Own(_keep, p[0], p[1] - _floor, p[2]));
                rolled[1] = rolled[1] + _floor;
                rolled[2] = rolled[2] - Inward;
                return rolled;
            }
        }

        /// <summary>
        /// unleaned(body, bank, desired) (pose.js:246): a pose's points as they were before it leaned (`bank`, rad: the pose's `intent.bank`),
        /// a function of a point of `desired`; the point itself where there is no lean.
        /// </summary>
        public static Func<double[], double[]> Unleaned(BodyModel body, double? bank, IReadOnlyList<double[]> desired)
        {
            if (!Truthy(bank)) return p => p;
            double angle = bank.Value;
            double floor = body.Lengths.Ankle;
            double hipHeight = floor + (desired[P.Pelvis][1] - floor) / JsMath.Cos(angle);
            double inward = (hipHeight - floor) * JsMath.Sin(angle);
            double sin = JsMath.Sin(-angle);
            double cos = JsMath.Cos(angle);
            return p =>
            {
                double y = p[1] - floor;
                double z = p[2] + inward;
                return new[] { p[0], y * cos - z * sin + floor, y * sin + z * cos };
            };
        }

        /// <summary>Unleaned's function of one point <paramref name="p"/>, in a slot of <paramref name="v"/> (no function made); the point itself where there is no lean.</summary>
        internal static double[] Unlean(V3Pool v, BodyModel body, double? bank, IReadOnlyList<double[]> desired, double[] p)
        {
            if (!Truthy(bank)) return p;
            double angle = bank.Value;
            double floor = body.Lengths.Ankle;
            double hipHeight = floor + (desired[P.Pelvis][1] - floor) / JsMath.Cos(angle);
            double inward = (hipHeight - floor) * JsMath.Sin(angle);
            double sin = JsMath.Sin(-angle);
            double cos = JsMath.Cos(angle);
            double y = p[1] - floor;
            double z = p[2] + inward;
            return v.Of(p[0], y * cos - z * sin + floor, y * sin + z * cos);
        }

        /// <summary>restPose(body) (pose.js:467): the guard pose with no intent, the constraint network's rest lengths are measured from.</summary>
        public static List<double[]> RestPose(Tables t, BodyModel body) => DesiredPose(t, body, null);

        /// <summary>
        /// desiredPose(body, intent = {}) (pose.js:260): the 15 desired particle positions in his own frame for this intent (null: `{}`). A
        /// point the intent gives (a foot, a knee, a hand within reach) is that array itself.
        /// </summary>
        public static List<double[]> DesiredPose(Tables t, BodyModel body, IPoseIntent intent = null) => DesiredPose(new V3Pool(), t, body, intent);

        /// <summary>
        /// DesiredPose with its temporaries (the rotations, the scaled vectors, the points an IK and a swivel pass between them) in
        /// <paramref name="pool"/>'s slots, released before it returns; every point it keeps is its own array (or the intent's, by reference, as before).
        /// The same arithmetic in the same order, so the same bits.
        /// </summary>
        public static List<double[]> DesiredPose(V3Pool pool, Tables t, BodyModel body, IPoseIntent intent) => DesiredPose(pool, t, body, intent, null, new List<double[]>(P.Count));

        // (`keep`: the pool the pose's own points are slots of, `out` the list they are put in: a man's room, Physics/PoseRoom.cs; null: arrays of their own.)
        internal static List<double[]> DesiredPose(V3Pool pool, Tables t, BodyModel body, IPoseIntent intent, V3Pool keep, List<double[]> @out)
        {
            int mark = pool.Mark();
            intent = intent ?? Empty;
            PoseTable pose = t.Pose.Pose;
            double H = HeightOf(body);
            Lengths L = body.Lengths;
            IPoseStance own = intent.Stance;
            // `{ blade: POSE.bladeAngle, crouch: POSE.crouch, width: 1, lean: POSE.forwardLean, guardHeight: 0, ...intent.stance }`.
            double stanceBlade = own?.Blade ?? pose.BladeAngle;
            double stanceCrouch = own?.Crouch ?? pose.Crouch;
            double stanceWidth = own?.Width ?? 1;
            double stanceLean = own?.Lean ?? pose.ForwardLean;
            double guardHeight = own?.GuardHeight ?? 0;
            @out.Clear();
            for (int i = 0; i < P.Count; i++) @out.Add(null);
            double twist = intent.Twist ?? 0;
            double blade = stanceBlade + twist;

            double hipHeight = L.Ankle + L.Shank + L.Thigh - stanceCrouch * H - (intent.Dip ?? 0) * H;
            // (Leaning into a turn: `leaned`, the roll about the floor; the hands, elbows and blades in his frame go with it: the source's
            // `{ ...intent }` with those six rolled, here as the six read from here on.)
            Leaning leaned = Truthy(intent.Bank) ? new Leaning(body, intent.Bank.Value, hipHeight, keep) : null;
            double[] lHand = intent.LHand, rHand = intent.RHand, lElbow = intent.LElbow, rElbow = intent.RElbow;
            double[] bladeDir = intent.BladeDir, offBladeDir = intent.OffBladeDir;
            if (leaned != null)
            {
                if (lHand != null) lHand = leaned.Roll(lHand);
                if (rHand != null) rHand = leaned.Roll(rHand);
                if (lElbow != null) lElbow = leaned.Roll(lElbow);
                if (rElbow != null) rElbow = leaned.Roll(rElbow);
                if (bladeDir != null) bladeDir = leaned.Turn(bladeDir);
                if (offBladeDir != null) offBladeDir = leaned.Turn(offBladeDir);
            }
            // (`stagger` scales how far one foot stands ahead of the other: 1 a fighter's guard, 0 side by side, as a runner's feet pass.)
            double stagger = own?.Stagger ?? 1;
            // (`even` evens the feet's distances from the middle: 1 the same either side, as a runner's; 0 a guard's, the lead foot nearer.)
            double even = own?.Even ?? 0;
            double middle = (pose.LeadFoot[1] - pose.RearFoot[1]) / 2;
            double leadSide = pose.LeadFoot[1] + (middle - pose.LeadFoot[1]) * even;
            double rearSide = pose.RearFoot[1] + (-middle - pose.RearFoot[1]) * even;
            @out[P.LFoot] = intent.LFoot ?? Own(keep, pose.LeadFoot[0] * H * stanceWidth * stagger, L.Ankle, leadSide * H * stanceWidth);
            @out[P.RFoot] = intent.RFoot ?? Own(keep, pose.RearFoot[0] * H * stanceWidth * stagger, L.Ankle, rearSide * H * stanceWidth);
            if (intent.Check && intent.LFoot == null)
            {
                // Checking a kick: the lead knee comes up and out, the shin a shield.
                @out[P.LFoot] = new[] { pose.LeadFoot[0] * H * stanceWidth + 0.04 * H, hipHeight * 0.42, pose.LeadFoot[1] * H + 0.03 * H };
            }
            // (Leaning, the feet stay on the floor and go out as far as the hips went in.)
            if (leaned != null)
            {
                for (int f = 0; f < 2; f++)
                {
                    int foot = f == 0 ? P.LFoot : P.RFoot;
                    @out[foot] = Own(keep, @out[foot][0], @out[foot][1], @out[foot][2] - leaned.Inward);
                }
            }
            double[] pelvis = Own(keep, 0, hipHeight, 0);
            @out[P.Pelvis] = pelvis;
            double[] hipAxis = pool.YawRotate(0, 0, 1, stanceBlade * pose.HipBladeShare + twist * 0.3 + (intent.HipYaw ?? 0));
            @out[P.LHip] = AddScaled(keep, pelvis, hipAxis, L.HipSpan / 2);
            @out[P.RHip] = AddScaled(keep, pelvis, hipAxis, -L.HipSpan / 2);
            // (`hipRoll`, rad: the pelvis tipped about its middle, the left hip up for positive: in a walk the swinging leg's hip drops.)
            if (Truthy(intent.HipRoll))
            {
                double rise = JsMath.Sin(intent.HipRoll.Value) * L.HipSpan / 2;
                // (Each hip is its own new array just above: V3.Add's sums with the literal { 0, rise, 0 }, made in place.)
                double[] lh = @out[P.LHip];
                lh[0] = lh[0] + 0;
                lh[1] = lh[1] + rise;
                lh[2] = lh[2] + 0;
                double[] rh = @out[P.RHip];
                rh[0] = rh[0] + 0;
                rh[1] = rh[1] + -rise;
                rh[2] = rh[2] + 0;
            }

            double lean = stanceLean + (intent.Lean ?? 0);
            double[] neck = Own(keep, pelvis[0] + JsMath.Sin(lean) * L.Trunk, pelvis[1] + JsMath.Cos(lean) * L.Trunk, pelvis[2] + (Truthy(intent.Roll) ? JsMath.Sin(intent.Roll.Value) * L.Trunk : 0));
            @out[P.Neck] = neck;
            double[] shoulderAxis = pool.YawRotate(0, 0, 1, blade);
            double[] shoulderBase = pool.Of(neck[0] + 0, neck[1] + -0.025 * H, neck[2] + 0);
            @out[P.LShoulder] = AddScaled(keep, shoulderBase, shoulderAxis, L.ShoulderSpan / 2);
            @out[P.RShoulder] = AddScaled(keep, shoulderBase, shoulderAxis, -L.ShoulderSpan / 2);
            double[] headOffset = intent.HeadOffset;
            double headOffset0 = headOffset != null ? headOffset[0] : 0, headOffset1 = headOffset != null ? headOffset[1] : 0, headOffset2 = headOffset != null ? headOffset[2] : 0;
            @out[P.Head] = Own(keep, neck[0] + (0.012 * H + headOffset0), neck[1] + (L.NeckToHead + headOffset1), neck[2] + headOffset2);
            // A locked head (OUTFITS headLocked) goes where the trunk takes it: no slip, roll or bob of its own.
            bool headLocked = body.Gear?.HeadLocked == true;
            if (headLocked) @out[P.Head] = LockedHead(body, neck, new[] { JsMath.Sin(lean), JsMath.Cos(lean), 0 }, new[] { JsMath.Cos(lean), -JsMath.Sin(lean), 0 }, stanceLean);
            // A rider leaning out of the saddle to his man (`reachOut`: { tilt rad, toward a way on the floor }, physics/mounted.js saddleReach):
            // his trunk, shoulders and head tipped over about his hips (held in the saddle) that way and down.
            ReachOut reachOut = intent.ReachOut;
            if (reachOut != null)
            {
                TiltAbout(@out, P.Neck, pelvis, reachOut);
                TiltAbout(@out, P.LShoulder, pelvis, reachOut);
                TiltAbout(@out, P.RShoulder, pelvis, reachOut);
                TiltAbout(@out, P.Head, pelvis, reachOut);
            }

            if (leaned != null)
            {
                double[] neckAt = @out[P.Neck];
                double[] headFrom = pool.Sub(@out[P.Head], neckAt);
                @out[P.Pelvis] = leaned.Roll(@out[P.Pelvis]);
                @out[P.LHip] = leaned.Roll(@out[P.LHip]);
                @out[P.RHip] = leaned.Roll(@out[P.RHip]);
                @out[P.Neck] = leaned.Roll(@out[P.Neck]);
                @out[P.LShoulder] = leaned.Roll(@out[P.LShoulder]);
                @out[P.RShoulder] = leaned.Roll(@out[P.RShoulder]);
                // The head: carried with the trunk if it is bolted to it, else leaning by what the neck lets the lean take back.
                @out[P.Head] = headLocked ? leaned.Roll(pool.Add(neckAt, headFrom)) : Sum(keep, @out[P.Neck], leaned.Turn(headFrom, 1 - t.Config.World.RunMode.Turn.Head));
            }

            // Weight shifts onto the front foot to extend a punch: everything above the feet moves forward; the knees go half as far.
            // (A stance's `weight`: the hips carried that share of the way from the middle towards the lead foot, positive, or the rear one,
            // negative. The knees follow half as far, as with `shift`.)
            double? weight = own?.Weight;
            double settle = (weight ?? 0) * (weight > 0 ? pose.LeadFoot[0] : -pose.RearFoot[0]) * H * stanceWidth * stagger;
            double shift = (intent.Shift ?? 0) * H + settle;
            // (`sway`, m to his left: walking, the body over the stance foot, the feet where they are.)
            double sway = intent.Sway ?? 0;
            // (Every point here but the feet is its own new array, made above or by leaned.Roll: V3.Add's sums with { shift, -|shift| * 0.3, sway }, in place.)
            double shiftDrop = -Math.Abs(shift) * 0.3;
            for (int index = 0; index < @out.Count; index += 1)
            {
                double[] moved = @out[index];
                if (moved != null && index != P.LFoot && index != P.RFoot)
                {
                    moved[0] = moved[0] + shift;
                    moved[1] = moved[1] + shiftDrop;
                    moved[2] = moved[2] + sway;
                }
            }

            // Elbows and knees swivel to where the shoulders and hips can turn them, short of the range's resisting band: the hands and feet
            // stay where the move wants them.
            double margin = t.Config.World.LimbTwist.SoftBand;
            IReadOnlyList<string> weaponArms = intent.WeaponArms;
            double[] weaponShift = weaponArms != null ? ClearOfTrunk(pool, t, body, @out, weaponArms, lHand, rHand) : null;
            TrunkAxes shoulderAxes = Joints.TrunkAxesInto(pool.AxesA, @out[P.Pelvis], @out[P.Neck], @out[P.LShoulder], @out[P.RShoulder]);
            double[] haftShift = PolearmForward(pool, t, body, @out, intent, lHand, rHand, shoulderAxes, weaponShift);
            CfgWorldJointShoulder shoulderRange = Joints.ShoulderRangeOf(t, body);
            TrunkAxes hipAxes = Joints.TrunkAxesInto(pool.AxesB, @out[P.Pelvis], @out[P.Neck], @out[P.LHip], @out[P.RHip]);
            // An arm asked to lie in his own trunk (a hand across the body whose elbow has nowhere to go but through the ribs) is not asked for: its
            // elbow swivels round to where the arm clears (ArmClearOfTrunk); where no elbow does, the hand gives way, out of the trunk by what is
            // left, a weapon's hands together, and the arms are made again (twice at most).
            BodyVolume volume = BodyVolume.Of(body);
            SpineFrame spine = default;
            bool spineMade = volume != null && SpineFrame.From(@out, out spine);
            double[] weaponGive = null, leftGive = null, rightGive = null;
            for (int pass = 0; pass < 3; pass++)
            {
            double[] weaponNeed = null, leftNeed = null, rightNeed = null;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                string side = left ? "l" : "r";
                int hipAt = left ? P.LHip : P.RHip, footAt = left ? P.LFoot : P.RFoot, kneeAt = left ? P.LKnee : P.RKnee;
                int shoulderAt = left ? P.LShoulder : P.RShoulder, elbowAt = left ? P.LElbow : P.RElbow, handAt = left ? P.LHand : P.RHand;
                // (The legs once: only the arms are made again.)
                if (pass == 0)
                {
                    double[] hip = @out[hipAt];
                    double[] foot = @out[footAt];
                    // (A runner's knee goes straight fore and aft: `kneeOut`, the run's, in place of the guard's turned-out knee.)
                    double outward = (left ? 1 : -1) * (intent.KneeOut ?? pose.KneeOut);
                    // A raised or kicking leg folds with its knee where the move puts it.
                    double[] kneeOverride = left ? intent.LKnee : intent.RKnee;
                    @out[kneeAt] = kneeOverride ?? pool.Keep(keep, mark, Joints.SwivelIntoRange(pool, t, hipAxes, "leg", side, hip,
                        TwoBoneIK(pool, hip, foot, L.Thigh, L.Shank, pool.Of(1, intent.Check && left ? 0.6 : 0, outward)), foot, margin: margin));
                    if (kneeOverride != null) @out[footAt] = (left ? intent.LFoot : intent.RFoot) ?? new[] { kneeOverride[0] + -0.2, kneeOverride[1] + -L.Shank * 0.8, kneeOverride[2] + 0 };
                }

                double[] shoulder = @out[shoulderAt];
                // (A style's own guard, `stance.guard` { lead, rear }, relative to the head in heights as POSE's: where its fists are held.)
                double[] guard = (left ? own?.GuardLead : own?.GuardRear) ?? (left ? pose.LeadGuard : pose.RearGuard);
                double tight = intent.GuardTight ? 0.6 : 1;
                Sided<double[]> offsets = intent.GuardOffset;
                double[] drift = offsets != null ? (left ? offsets.L : offsets.R) : null;
                double drift0 = drift != null ? drift[0] : 0, drift1 = drift != null ? drift[1] : 0, drift2 = drift != null ? drift[2] : 0;
                double[] headAt = @out[P.Head];
                double[] guardPoint = pool.Of(headAt[0] + (guard[0] * tight + drift0) * H, headAt[1] + (guard[1] + guardHeight + drift1) * H, headAt[2] + (guard[2] + drift2) * H);
                double[] elbowOverride = left ? lElbow : rElbow;
                if (elbowOverride != null)
                {
                    // Elbow strikes: the point of the elbow leads; the forearm folds back.
                    double[] strikingElbow = Sum(keep, shoulder, pool.Scale(pool.Normalize(pool.Sub(elbowOverride, shoulder)), L.UpperArm));
                    @out[elbowAt] = strikingElbow;
                    double[] fist = (left ? lHand : rHand) ?? pool.Of(strikingElbow[0] + 0, strikingElbow[1] + 0.1, strikingElbow[2] + 0);
                    @out[handAt] = Sum(keep, strikingElbow, pool.Scale(pool.Normalize(pool.Sub(fist, strikingElbow)), L.ForearmToFist));
                    continue;
                }
                bool weaponArm = weaponArms != null && Includes(weaponArms, side);
                // A second blade's arm (two blades: `offArm`) has its own stroke and blade direction.
                bool second = intent.OffArm == side;
                bool windingUp = second ? intent.OffWindingUp : intent.WindingUp;
                bool swinging = second ? intent.OffSwinging : intent.Swinging;
                double[] wanted = (left ? lHand : rHand) ?? guardPoint;
                if (weaponArm && weaponShift != null) wanted = pool.Add(wanted, weaponShift);
                if (weaponArm && haftShift != null) wanted = pool.Add(wanted, haftShift);
                double[] give = weaponArm ? weaponGive : left ? leftGive : rightGive;
                if (give != null) wanted = pool.Add(wanted, give);
                // A hand is not wanted in his own head (a ball, Body/BodyVolume.cs): one asked to his cheek or his ear lies against it.
                if (volume != null)
                {
                    double clear = volume.Head + volume.Forearm + PosedArmRoom;
                    double hx = wanted[0] - headAt[0], hy = wanted[1] - headAt[1], hz = wanted[2] - headAt[2], apart = JsMath.Sqrt(hx * hx + hy * hy + hz * hz);
                    if (apart < clear) wanted = apart < 1e-6 ? pool.Of(headAt[0] + clear, headAt[1], headAt[2]) : pool.Of(headAt[0] + hx * clear / apart, headAt[1] + hy * clear / apart, headAt[2] + hz * clear / apart);
                    // Nor in what he wears on it (Body/HeadPiece.cs: the helmet's own size): a hand asked to where the visor or the brim is lies against that. Where a
                    // helmet is wide the guard stands wider by this, and covers what it then covers.
                    HeadPiece piece = volume.Piece;
                    if (piece != null)
                    {
                        piece.Looks += 1;
                        double far = piece.Reach + volume.Forearm + PosedArmRoom;
                        if (apart < far && HeadFrame.From(@out, out HeadFrame worn))
                            for (int turn = 0; turn < 2; turn++)
                            {
                                if (!piece.Deepest(worn, wanted[0], wanted[1], wanted[2], wanted[0], wanted[1], wanted[2], volume.Forearm + PosedArmRoom, out _, out double px, out double py, out double pz, out double deep)) break;
                                wanted = pool.Of(wanted[0] + px * deep, wanted[1] + py * deep, wanted[2] + pz * deep);
                            }
                    }
                }
                // (The other hand on a weapon held in both is where the weapon has it, the main hand's place being kept ahead: kept ahead on its own it was moved off the weapon. Out of his trunk
                // the two go together, above and below.)
                if (weaponArm && !(weaponArms.Count == 2 && weaponArms[1] == side && intent.OffArm == null))
                {
                    double reach = windingUp ? pose.WeaponWindupReach : intent.PolearmRear == side ? pose.PolearmRearReach : intent.WeaponReach ?? pose.WeaponReach;
                    wanted = pool.Of(Js.Max(wanted[0], shoulder[0] + reach * H), wanted[1], wanted[2]);
                }
                // (A hand within reach is `wanted` itself: the intent's own array, or the guard point, kept as its own array.)
                double[] target = pool.Keep(keep, mark, ClampReach(pool, shoulder, wanted, (L.UpperArm + L.ForearmToFist) * 0.995));
                @out[handAt] = target;
                // (Running, `runArms` of the way to a runner's elbow: back and down, close to his side, not out like a guard's.)
                // A hand that pulls from a thing or pushes at it (the string hand from the bow's grip) has its forearm on the line of the force: the
                // elbow beyond the hand, away from the thing.
                double[] against = left ? intent.LAgainst : intent.RAgainst;
                if (against != null && V3.Length(pool.Sub(target, against)) < 1e-6) against = null;
                double[] ownPole = against != null ? pool.Sub(target, against) : weaponArm ? WeaponPole(pool, pose, shoulder, target, left) : pool.Of(-0.4, -1, left ? 0.5 : -0.5);
                double[] pole = Truthy(intent.RunArms)
                    ? pool.Lerp(ownPole, pool.Of(pose.RunElbow[0], pose.RunElbow[1], left ? pose.RunElbow[2] : -pose.RunElbow[2]), intent.RunArms.Value)
                    : ownPole;
                // A weapon's hand also turns its forearm so the wrist can point the blade.
                double[] elbow = TwoBoneIK(pool, shoulder, target, L.UpperArm, L.ForearmToFist, pole);
                // Not mid-stroke: a swing's own path through the arm is what drives the blade. A shield arm's forearm lies where the shield's
                // straps put it. Every arm's elbow within the shoulder's range behind the trunk (WORLD.joint.shoulder), whatever else holds it.
                @out[elbowAt] = pool.Keep(keep, mark, (weaponArm && (swinging || windingUp)) || intent.ShieldArm == side
                    ? Joints.SwivelIntoRange(pool, t, shoulderAxes, "arm", side, shoulder, elbow, target, shoulder: shoulderRange, twist: false)
                    : Joints.SwivelIntoRange(pool, t, shoulderAxes, "arm", side, shoulder, elbow, target, bladeDir: weaponArm ? (second ? offBladeDir : bladeDir) : null,
                        margin: weaponArm ? margin : 0, shoulder: shoulderRange));
                // (A free arm's elbow kept clear of the trunk's side: POSE.armClear.)
                if (!weaponArm && intent.ShieldArm != side && against == null) @out[elbowAt] = ElbowClearOfTrunk(pool, t, body, shoulderAxes, @out[P.Pelvis], shoulder, @out[elbowAt], target, keep);
                // (Every arm's bones out of the trunk itself: the limit the solver holds, Body/BodyVolume.cs.)
                if (spineMade)
                {
                    @out[elbowAt] = ArmClearOfTrunk(pool, volume, spine, headAt, shoulderAxes, shoulderRange, left, shoulder, @out[elbowAt], target, out double[] need, pass == 2, hipAxes, weaponArm, L.ForearmToFist, keep);
                    if (need != null)
                    {
                        if (!weaponArm) { if (left) leftNeed = need; else rightNeed = need; }
                        else if (weaponNeed == null || V3.Dot(need, need) > V3.Dot(weaponNeed, weaponNeed)) weaponNeed = need;
                    }
                }
            }
            if (weaponNeed == null && leftNeed == null && rightNeed == null) break;
            if (pass == 2) break;
            if (weaponNeed != null) weaponGive = weaponGive == null ? weaponNeed : pool.Add(weaponGive, weaponNeed);
            if (leftNeed != null) leftGive = leftGive == null ? leftNeed : pool.Add(leftGive, leftNeed);
            if (rightNeed != null) rightGive = rightGive == null ? rightNeed : pool.Add(rightGive, rightNeed);
            }
            pool.Release(mark);
            return @out;
        }

        // (a point of the pose's own: a slot of `keep`, or an array of its own where there is none)
        private static double[] Own(V3Pool keep, double x, double y, double z) => keep != null ? keep.Of(x, y, z) : new[] { x, y, z };
        private static double[] Sum(V3Pool keep, double[] a, double[] b) => keep != null ? keep.Add(a, b) : V3.Add(a, b);

        // reachOut's tilt of one point about the hips (pose.js:320).
        private static void TiltAbout(List<double[]> @out, int index, double[] pelvis, ReachOut reachOut) =>
            @out[index] = V3.Add(pelvis, TiltToward(V3.Sub(@out[index], pelvis), reachOut.Toward, reachOut.Tilt));

        // `intent.weaponArms?.includes(side)`.
        private static bool Includes(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return true;
            return false;
        }

        // `intent[`${side}Hand`]` of the (leaned) intent: undefined for a side that is neither.
        private static double[] HandOf(string side, double[] lHand, double[] rHand) => side == "l" ? lHand : side == "r" ? rHand : null;

        /// <summary>
        /// polearmForward(body, out, intent, axes, shift) (pose.js:415, private): how far to move both hands on a polearm (the haft with them) so
        /// that the rear hand is ahead of its shoulder's coronal plane by POSE.polearmRearAhead of the forearm (`polearmRearWindup` drawing a
        /// thrust back). Null if it is.
        /// </summary>
        private static double[] PolearmForward(V3Pool pool, Tables t, BodyModel body, List<double[]> @out, IPoseIntent intent, double[] lHand, double[] rHand, TrunkAxes axes, double[] shift)
        {
            string rear = intent.PolearmRear;
            double[] rearHand = HandOf(rear, lHand, rHand);
            if (string.IsNullOrEmpty(rear) || axes == null || rearHand == null || intent.Swinging) return null;
            PoseTable pose = t.Pose.Pose;
            double[] hand = shift != null ? pool.Add(rearHand, shift) : rearHand;
            double ahead = (intent.WindingUp ? pose.PolearmRearWindup : pose.PolearmRearAhead) * body.Lengths.ForearmToFist;
            double shortBy = ahead - V3.Dot(pool.Sub(hand, @out[rear == "l" ? P.LShoulder : P.RShoulder]), axes.Forward);
            // Straight ahead along his way (local +x), not along the trunk's front: a bladed trunk's front points out over the rear side.
            return shortBy > 0 ? pool.Of(shortBy / Js.Max(0.5, axes.Forward[0]), 0, 0) : null;
        }

        /// <summary>weaponPole(shoulder, hand, side) (pose.js:427, private): which way a weapon arm's elbow bends: down and out, and back as the hand comes in under the shoulder.</summary>
        private static double[] WeaponPole(V3Pool pool, PoseTable pose, double[] shoulder, double[] hand, bool left)
        {
            PoseWeaponPoleBack spec = pose.WeaponPoleBack;
            double down = -pool.Normalize(pool.Sub(hand, shoulder))[1];
            double share = Js.Max(0, Js.Min(1, (down - spec.From) / (spec.Full - spec.From)));
            return pool.Of(pose.WeaponPole[0] - spec.Back * share, pose.WeaponPole[1], pose.WeaponPole[2] * (left ? 1 : -1));
        }

        /// <summary>
        /// clearOfTrunk(body, out, intent) (pose.js:439, private): how far to move the hands on a weapon so that none is inside the trunk: out
        /// from the spine, the hands together (a two-handed weapon keeps its line). Null if they are clear.
        /// </summary>
        private static double[] ClearOfTrunk(V3Pool pool, Tables t, BodyModel body, List<double[]> @out, IReadOnlyList<string> weaponArms, double[] lHand, double[] rHand)
        {
            Segment trunk = null;
            if (body.Segments == null || !body.Segments.TryGetValue("trunk", out trunk) || trunk == null) return null;
            PoseWeaponClear spec = t.Pose.Pose.WeaponClear;
            double[] pelvis = @out[P.Pelvis];
            double[] axis = pool.Sub(@out[P.Neck], pelvis);
            double length = V3.Length(axis);
            double[] up = pool.Scale(axis, 1 / length);
            double radius = trunk.MuscleRadius + 0.5 * body.Segments["lUpperArm"].SkinRadius + spec.Clear;
            double[] shift = null;
            double deepest = 0;
            for (int i = 0; i < weaponArms.Count; i++)
            {
                double[] hand = HandOf(weaponArms[i], lHand, rHand);
                if (hand == null) continue;
                double[] offset = pool.Sub(hand, pelvis);
                double along = V3.Dot(offset, up);
                if (along < -spec.Below || along > length) continue;
                double[] radial = pool.Sub(offset, pool.Scale(up, along));
                double distance = V3.Length(radial);
                if (distance >= radius || radius - distance <= deepest) continue;
                deepest = radius - distance;
                // Dead on the spine's line: out in front.
                double[] outward = distance > 1e-6 ? pool.Scale(radial, 1 / distance) : pool.Of(1, 0, 0);
                shift = pool.Scale(outward, deepest);
            }
            return shift;
        }
    }
}
