// Slice B2-3: the ARMS channels (hrpl.mjs armsChannels :333-357): where the weapons and the shield are drawn, as weaponview.js updateArms leaves
// their matrices, made from the bout through the engine contract (IFighterView, IHeldView.Wield: Engine/ArmsViews.cs; IBoutView.ShieldFaceOf).
//
// What updateArms reaches for the channels written, and nothing else (the meshes it builds, a bow's string, a gun's reload pieces, the blade's
// glint, a forearm weapon not in use and a belt pistol are drawn and never recorded; the glint returns at once, the page view having no battle
// light):
//   rig.js boneFrames (:124-152) with trunkFrames, swungFrame, hingedFrame, footFrame, frameFrom, swing, toLocalAxes, fromLocalAxes,
//     bindRelations (fixedReferenceFrames of bindPoints, once a body) and coherentFrames (:226-242) with twistAngle: the bones' frames as drawn;
//   weaponview.js drawHeld (:2331-2392, the matrix: :2350-2381) for the main weapon and the second, leadingEdge (:2288-2307) for a polearm,
//     polegrip.js gripDrawing (:146-154, through the view's Wield.Grip), drawMounted's shield (:2595-2617, the matrix: :2609-2614, shieldDisc's
//     normal through IBoutView.ShieldFaceOf);
//   the arithmetic of three.js r128 as the recorder runs it (threelite.mjs Vector3: sub, multiplyScalar, dot, cross, normalize = multiplyScalar
//     by the reciprocal of length || 1, lerp, addScaledVector; Matrix4.makeBasis, setPosition) and of pose.js vec (normalize divides).
// The state updateArms keeps between frames is the producer's, per fighter (HrplArmsState, never the world's): the bones' frames as last drawn
// (`view.frames`, the base of the next frame's coherentFrames) and whether there are any (`view.stale`), and, per slot (his weapon's, the second's),
// the edge leadingEdge turned last and when (`arms.edge`, `arms.edgeAt`). Every transcendental is V8's (JsMath); the trig is Node's own, as the
// recorder runs updateArms (hrpl.mjs restores Node's sin and cos after threelite installs the page's).
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>A bone's frame (rig.js): its origin, its axes (x forward, y along the bone, z = x × y) and the far end of its segment.</summary>
    public sealed class HrplBone
    {
        public double[] Origin;
        public double[] X;
        public double[] Y;
        public double[] Z;
        public double[] End;

        /// <summary>`{ ...frame, x, z }`: the frame with its x and z replaced.</summary>
        public HrplBone With(double[] x, double[] z) => new HrplBone { Origin = Origin, X = x, Y = Y, Z = z, End = End };
    }

    /// <summary>One slot of updateArms' drawing (his weapon's, `arms`; the off hand's, `arms.second`): the edge leadingEdge last turned, and when (null: undefined).</summary>
    public sealed class HrplArmsSlot
    {
        public double[] Edge;
        public double? EdgeAt;
        /// <summary>The array its matrix is written in, frame after frame.</summary>
        internal readonly double[] Matrix = new double[16];
    }

    /// <summary>A fighter's drawing state between frames, as hrpl.mjs armsView keeps it for updateArms: the producer's, never the world's.</summary>
    public sealed class HrplArmsState
    {
        /// <summary>The bones' frames as last drawn (`view.frames`), or null.</summary>
        public HrplBone[] Frames;
        /// <summary>
        /// His particles' numbers when `Frames` were made, kept while those frames are exactly what BoneFramesInto made of them (no bone was turned back
        /// by coherentFrames, every number finite): the same particles again make the same frames, and coherentFrames of frames against themselves
        /// changes none, so the frame is the one drawn. Null: not known to be.
        /// </summary>
        internal double[] SettledJoints;
        /// <summary>No frames drawn yet (`view.stale`): the next are the rule's own, not carried.</summary>
        public bool Stale = true;
        public readonly HrplArmsSlot Main = new HrplArmsSlot();
        public readonly HrplArmsSlot Second = new HrplArmsSlot();
        /// <summary>What Update gives, written over by the next (its reader takes the numbers at once), and the shield's matrix.</summary>
        internal readonly HrplArmsMatrices Matrices = new HrplArmsMatrices();
        internal readonly double[] ShieldMatrix = new double[16];
        /// <summary>His body's bind relations (rig.js bindRelations: made once a body, as the source's WeakMap keeps them).</summary>
        public HrplRig Rig;
        // (the two sets of frames the producer's path writes in turn: the one not holding the frames drawn last frame, which are this frame's previous)
        private HrplBone[] _setA, _setB;

        /// <summary>The set of frames to make this frame's in: never the one `Frames` is (the last frame's, read as this one's previous).</summary>
        internal HrplBone[] Spare()
        {
            if (_setA == null) _setA = HrplRig.NewFrames();
            if (!ReferenceEquals(Frames, _setA)) return _setA;
            if (_setB == null) _setB = HrplRig.NewFrames();
            return _setB;
        }
    }

    /// <summary>The matrices updateArms left (16 elements each, column-major, as three.js holds them; null: none drawn): the weapon's, the second's, the shield's.</summary>
    public sealed class HrplArmsMatrices
    {
        public double[] Main;
        public double[] Off;
        public double[] Shield;
    }

    /// <summary>pose.js vec: each operation the source's own, a new array each time (normalize divides by `length || 1`).</summary>
    internal static class HrplVec
    {
        public static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        public static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        public static double[] Scale(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };
        public static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        public static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        public static double Length(double[] a) => JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);

        public static double[] Normalize(double[] a)
        {
            double length = Js.Or(JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]), 1);
            return new[] { a[0] / length, a[1] / length, a[2] / length };
        }
    }

    /// <summary>
    /// pose.js vec on three numbers held by value: each operation the very expression of <see cref="HrplVec"/>'s (the same operations in the same
    /// order, normalize dividing by `length || 1`), so what it makes is bit for bit what the arrays' make, with no array.
    /// </summary>
    internal readonly struct HrplHv
    {
        public readonly double X, Y, Z;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static HrplHv Of(double[] a) => new HrplHv(a[0], a[1], a[2]);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv Add(HrplHv b) => new HrplHv(X + b.X, Y + b.Y, Z + b.Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv Sub(HrplHv b) => new HrplHv(X - b.X, Y - b.Y, Z - b.Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv Scale(double s) => new HrplHv(X * s, Y * s, Z * s);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Dot(HrplHv b) => X * b.X + Y * b.Y + Z * b.Z;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv Cross(HrplHv b) => new HrplHv(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Length() => JsMath.Sqrt(X * X + Y * Y + Z * Z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplHv Normalize()
        {
            double length = Js.Or(JsMath.Sqrt(X * X + Y * Y + Z * Z), 1);
            return new HrplHv(X / length, Y / length, Z / length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void To(double[] a)
        {
            a[0] = X;
            a[1] = Y;
            a[2] = Z;
        }
    }

    /// <summary>A bone's frame held by value, as <see cref="HrplBone"/> holds it by array.</summary>
    internal struct HrplHf
    {
        public HrplHv Origin, X, Y, Z, End;
    }

    /// <summary>threelite.mjs Vector3 (three.js r128's), the operations drawHeld and leadingEdge use, each in place as the source's (a copy where it clones).</summary>
    internal struct HrplV3
    {
        public double X, Y, Z;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>weaponview.js toVector.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static HrplV3 Of(IReadOnlyList<double> a) => new HrplV3(a[0], a[1], a[2]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 Sub(HrplV3 v) => new HrplV3(X - v.X, Y - v.Y, Z - v.Z);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 MultiplyScalar(double s) => new HrplV3(X * s, Y * s, Z * s);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 AddScaledVector(HrplV3 v, double s) => new HrplV3(X + v.X * s, Y + v.Y * s, Z + v.Z * s);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Dot(HrplV3 v) => X * v.X + Y * v.Y + Z * v.Z;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double LengthSq() => X * X + Y * Y + Z * Z;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Length() => JsMath.Sqrt(LengthSq());

        /// <summary>divideScalar(length() || 1): multiplyScalar(1 / s).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 Normalize() => MultiplyScalar(1 / Js.Or(Length(), 1));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 Negate() => new HrplV3(-X, -Y, -Z);

        /// <summary>crossVectors(this, v).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 Cross(HrplV3 b) => new HrplV3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public HrplV3 Lerp(HrplV3 v, double a) => new HrplV3(X + (v.X - X) * a, Y + (v.Y - Y) * a, Z + (v.Z - Z) * a);
    }

    /// <summary>rig.js: the bones laid over the 15 particles (boneFrames), a body's bind relations (bindRelations), frames carried frame to frame (coherentFrames).</summary>
    public sealed class HrplRig
    {
        /// <summary>rig.js BONES' indices.</summary>
        public const int Pelvis = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, LClavicle = 5, LUpperArm = 6, LForearm = 7, RClavicle = 8, RUpperArm = 9, RForearm = 10,
            LThigh = 11, LShin = 12, LFoot = 13, RThigh = 14, RShin = 15, RFoot = 16;
        public const int Bones = 17;
        /// <summary>rig.js RIG.maxTurnPerFrame (rad).</summary>
        public const double MaxTurnPerFrame = 0.45;
        private const double SpineSplit0 = 0.36, SpineSplit1 = 0.68;

        /// <summary>rig.js BONES' names, in order.</summary>
        public static string[] Names() => new[]
        {
            "pelvis", "spine", "chest", "neck", "head", "lClavicle", "lUpperArm", "lForearm", "rClavicle", "rUpperArm", "rForearm", "lThigh", "lShin", "lFoot", "rThigh", "rShin", "rFoot",
        };

        private readonly double _headRadius;
        private readonly double _heightM;
        // bindRelations: each child bone's y and x in its parent's axes at the bind pose (by the child bone; the trunk's three have none)
        private readonly double[][] _relationY = new double[Bones][];
        private readonly double[][] _relationX = new double[Bones][];
        // the same relations by value, and the scratch the producer's path (BoneFramesInto) works in: this body's own, never shared
        private readonly HrplHv[] _ry = new HrplHv[Bones], _rx = new HrplHv[Bones];
        private readonly HrplHv[] _points = new HrplHv[15];
        private readonly HrplHf[] _made = new HrplHf[Bones];

        /// <summary>The body's rig: rig.js bindRelations (fixedReferenceFrames of bindPoints), its PARENT pairs in their order.</summary>
        public HrplRig(IRigView body)
        {
            _headRadius = body.Length("headRadius");
            _heightM = body.HeightM;
            HrplBone[] frames = FixedReferenceFrames(BindPoints(body));
            int[] pairs = { Neck, Chest, Head, Neck, LClavicle, Chest, LUpperArm, Chest, LForearm, LUpperArm, RClavicle, Chest, RUpperArm, Chest, RForearm, RUpperArm, LThigh, Pelvis, LShin, LThigh, LFoot, LShin, RThigh, Pelvis, RShin, RThigh, RFoot, RShin };
            for (int i = 0; i < pairs.Length; i += 2)
            {
                HrplBone child = frames[pairs[i]], parent = frames[pairs[i + 1]];
                _relationY[pairs[i]] = ToLocalAxes(parent, child.Y);
                _relationX[pairs[i]] = ToLocalAxes(parent, child.X);
                _ry[pairs[i]] = HrplHv.Of(_relationY[pairs[i]]);
                _rx[pairs[i]] = HrplHv.Of(_relationX[pairs[i]]);
            }
        }

        /// <summary>rig.js bindPoints: a neutral A-pose for binding the skin (standing straight, arms 25° out), indexed by P.</summary>
        public static double[][] BindPoints(IRigView body)
        {
            double H = body.HeightM;
            double ankle = body.Length("ankle"), shank = body.Length("shank"), thigh = body.Length("thigh"), trunk = body.Length("trunk"), neckToHead = body.Length("neckToHead");
            double hipSpan = body.Length("hipSpan"), shoulderSpan = body.Length("shoulderSpan"), upperArm = body.Length("upperArm"), forearmToFist = body.Length("forearmToFist");
            var points = new double[15][];
            double hipY = ankle + shank + thigh;
            points[P.Pelvis] = new[] { 0, hipY, 0 };
            points[P.Neck] = new[] { 0, hipY + trunk, 0 };
            points[P.Head] = new[] { 0.012 * H, hipY + trunk + neckToHead, 0 };
            double armAngle = (25 * Math.PI) / 180;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double sign = left ? 1 : -1;
                points[left ? P.LHip : P.RHip] = new[] { 0, hipY, (sign * hipSpan) / 2 };
                points[left ? P.LKnee : P.RKnee] = new[] { 0.005, hipY - thigh, (sign * hipSpan) / 2 };
                points[left ? P.LFoot : P.RFoot] = new[] { 0, ankle, (sign * hipSpan) / 2 };
                double[] shoulder = { 0, hipY + trunk - 0.025 * H, (sign * shoulderSpan) / 2 };
                points[left ? P.LShoulder : P.RShoulder] = shoulder;
                double[] down = { 0, -JsMath.Cos(armAngle), sign * JsMath.Sin(armAngle) };
                points[left ? P.LElbow : P.RElbow] = HrplVec.Add(shoulder, HrplVec.Scale(down, upperArm));
                points[left ? P.LHand : P.RHand] = HrplVec.Add(shoulder, HrplVec.Scale(down, upperArm + forearmToFist));
            }
            return points;
        }

        /// <summary>rig.js frameFrom.</summary>
        private static HrplBone FrameFrom(double[] origin, double[] along, double[] reference, bool referenceIsForward)
        {
            double[] y = HrplVec.Normalize(along);
            double[] reference2 = HrplVec.Sub(reference, HrplVec.Scale(y, HrplVec.Dot(reference, y)));
            if (HrplVec.Length(reference2) < 1e-6) reference2 = Math.Abs(y[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 };
            reference2 = HrplVec.Normalize(reference2);
            if (referenceIsForward) return new HrplBone { Origin = origin, X = reference2, Y = y, Z = HrplVec.Cross(reference2, y) };
            double[] x = HrplVec.Cross(y, reference2);
            return new HrplBone { Origin = origin, X = x, Y = y, Z = reference2 };
        }

        /// <summary>rig.js swing: v rotated by the smallest rotation that takes unit vector a onto unit vector b.</summary>
        private static double[] Swing(double[] v, double[] a, double[] b)
        {
            double cos = Js.Max(-1, Js.Min(1, HrplVec.Dot(a, b)));
            double[] axis = HrplVec.Cross(a, b);
            double sin = HrplVec.Length(axis);
            if (sin < 1e-8)
            {
                if (cos > 0) return v;
                // exactly reversed: any axis across a will do
                axis = HrplVec.Normalize(HrplVec.Cross(a, Math.Abs(a[0]) < 0.9 ? new double[] { 1, 0, 0 } : new double[] { 0, 1, 0 }));
                sin = 0;
            }
            else axis = HrplVec.Scale(axis, 1 / sin);
            return HrplVec.Add(HrplVec.Add(HrplVec.Scale(v, cos), HrplVec.Scale(HrplVec.Cross(axis, v), sin)), HrplVec.Scale(axis, HrplVec.Dot(axis, v) * (1 - cos)));
        }

        private static double[] ToLocalAxes(HrplBone frame, double[] v) => new[] { HrplVec.Dot(v, frame.X), HrplVec.Dot(v, frame.Y), HrplVec.Dot(v, frame.Z) };

        private static double[] FromLocalAxes(HrplBone frame, double[] v) =>
            HrplVec.Add(HrplVec.Add(HrplVec.Scale(frame.X, v[0]), HrplVec.Scale(frame.Y, v[1])), HrplVec.Scale(frame.Z, v[2]));

        /// <summary>rig.js swungFrame.</summary>
        private HrplBone SwungFrame(HrplBone parent, int bone, double[] origin, double[] along)
        {
            double[] y = HrplVec.Normalize(along);
            double[] restY = FromLocalAxes(parent, _relationY[bone]);
            double[] x = HrplVec.Normalize(Swing(FromLocalAxes(parent, _relationX[bone]), restY, y));
            return new HrplBone { Origin = origin, X = x, Y = y, Z = HrplVec.Cross(x, y) };
        }

        /// <summary>rig.js hingedFrame: a hinge's child turned about the parent's z by the bend, then swung by what is left out of that plane.</summary>
        private HrplBone HingedFrame(HrplBone parent, int bone, double[] origin, double[] along)
        {
            double[] y = HrplVec.Normalize(along);
            double[] axis = parent.Z;
            double[] inPlane = HrplVec.Sub(y, HrplVec.Scale(axis, HrplVec.Dot(y, axis)));
            if (HrplVec.Length(inPlane) < 1e-6) return SwungFrame(parent, bone, origin, along);
            double[] restY = FromLocalAxes(parent, _relationY[bone]);
            double[] restInPlane = HrplVec.Normalize(HrplVec.Sub(restY, HrplVec.Scale(axis, HrplVec.Dot(restY, axis))));
            double[] bent = HrplVec.Normalize(inPlane);
            double angle = JsMath.Atan2(HrplVec.Dot(HrplVec.Cross(restInPlane, bent), axis), HrplVec.Dot(restInPlane, bent));
            double[] turnedY = Turn(restY, axis, angle);
            double[] x = HrplVec.Normalize(Swing(Turn(FromLocalAxes(parent, _relationX[bone]), axis, angle), HrplVec.Normalize(turnedY), y));
            return new HrplBone { Origin = origin, X = x, Y = y, Z = HrplVec.Cross(x, y) };
        }

        /// <summary>hingedFrame's `turn`: v about the axis by the angle.</summary>
        private static double[] Turn(double[] v, double[] axis, double angle) =>
            HrplVec.Add(HrplVec.Add(HrplVec.Scale(v, JsMath.Cos(angle)), HrplVec.Scale(HrplVec.Cross(axis, v), JsMath.Sin(angle))), HrplVec.Scale(axis, HrplVec.Dot(axis, v) * (1 - JsMath.Cos(angle))));

        /// <summary>rig.js boneFrames: the bone frames for particle positions (indexed by P), one per BONES entry.</summary>
        public HrplBone[] BoneFrames(double[][] points)
        {
            HrplBone[] frames = TrunkFrames(points);
            double[] head = points[P.Head];
            double[] neck = points[P.Neck];
            double[] neckAxis = HrplVec.Sub(head, neck);
            frames[Neck] = Ended(SwungFrame(frames[Chest], Neck, neck, neckAxis), HrplVec.Add(neck, HrplVec.Scale(neckAxis, 0.55)));
            frames[Head] = Ended(SwungFrame(frames[Neck], Head, head, neckAxis), HrplVec.Add(head, HrplVec.Scale(HrplVec.Normalize(neckAxis), _headRadius)));
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double[] shoulder = points[left ? P.LShoulder : P.RShoulder];
                double[] elbow = points[left ? P.LElbow : P.RElbow];
                double[] hand = points[left ? P.LHand : P.RHand];
                int clavicle = left ? LClavicle : RClavicle, upperArm = left ? LUpperArm : RUpperArm, forearm = left ? LForearm : RForearm;
                frames[clavicle] = Ended(SwungFrame(frames[Chest], clavicle, neck, HrplVec.Sub(shoulder, neck)), shoulder);
                frames[upperArm] = Ended(SwungFrame(frames[Chest], upperArm, shoulder, HrplVec.Sub(elbow, shoulder)), elbow);
                frames[forearm] = Ended(HingedFrame(frames[upperArm], forearm, elbow, HrplVec.Sub(hand, elbow)), hand);
                double[] hip = points[left ? P.LHip : P.RHip];
                double[] knee = points[left ? P.LKnee : P.RKnee];
                double[] foot = points[left ? P.LFoot : P.RFoot];
                int thighBone = left ? LThigh : RThigh, shinBone = left ? LShin : RShin, footBone = left ? LFoot : RFoot;
                HrplBone thigh = SwungFrame(frames[Pelvis], thighBone, hip, HrplVec.Sub(knee, hip));
                frames[thighBone] = Ended(thigh, knee);
                HrplBone shin = HingedFrame(thigh, shinBone, knee, HrplVec.Sub(foot, knee));
                frames[shinBone] = Ended(shin, foot);
                frames[footBone] = FootFrame(shin, footBone, foot);
            }
            return frames;
        }

        /// <summary>`{ ...frame, end }`.</summary>
        private static HrplBone Ended(HrplBone frame, double[] end)
        {
            frame.End = end;
            return frame;
        }

        /// <summary>rig.js trunkFrames: pelvis, spine and chest.</summary>
        private static HrplBone[] TrunkFrames(double[][] points)
        {
            double[] pelvis = points[P.Pelvis];
            double[] trunk = HrplVec.Sub(points[P.Neck], pelvis);
            double[] hipLeft = HrplVec.Sub(points[P.LHip], points[P.RHip]);
            double[] shoulderLeft = HrplVec.Sub(points[P.LShoulder], points[P.RShoulder]);
            var frames = new HrplBone[Bones];
            frames[Pelvis] = Ended(FrameFrom(pelvis, trunk, HrplVec.Add(HrplVec.Normalize(hipLeft), HrplVec.Scale(HrplVec.Normalize(shoulderLeft), 0.5)), false), Along(pelvis, trunk, SpineSplit0));
            frames[Spine] = Ended(FrameFrom(Along(pelvis, trunk, SpineSplit0), trunk, HrplVec.Add(HrplVec.Normalize(hipLeft), HrplVec.Normalize(shoulderLeft)), false), Along(pelvis, trunk, SpineSplit1));
            frames[Chest] = Ended(FrameFrom(Along(pelvis, trunk, SpineSplit1), trunk, shoulderLeft, false), points[P.Neck]);
            return frames;
        }

        private static double[] Along(double[] pelvis, double[] trunk, double fraction) => HrplVec.Add(pelvis, HrplVec.Scale(trunk, fraction));

        /// <summary>rig.js footFrame.</summary>
        private HrplBone FootFrame(HrplBone shin, int bone, double[] foot)
        {
            HrplBone rigid = SwungFrame(shin, bone, foot, FromLocalAxes(shin, _relationY[bone]));
            double standing = Js.Min(1, Js.Max(0, (Math.Abs(shin.Y[1]) - 0.5) / 0.35));
            double[] flattened = HrplVec.Sub(rigid.Y, HrplVec.Scale(new double[] { 0, 1, 0 }, rigid.Y[1] * standing));
            double[] toes = HrplVec.Length(flattened) > 1e-6 ? HrplVec.Normalize(flattened) : rigid.Y;
            double[] up = HrplVec.Normalize(HrplVec.Add(HrplVec.Scale(rigid.X, 1 - standing), HrplVec.Scale(new double[] { 0, 1, 0 }, standing)));
            return Ended(FrameFrom(foot, toes, up, true), HrplVec.Add(foot, HrplVec.Scale(toes, 0.16 * _heightM / 1.8)));
        }

        /// <summary>rig.js fixedReferenceFrames: a fixed reference per bone, on the bind pose.</summary>
        private HrplBone[] FixedReferenceFrames(double[][] points)
        {
            HrplBone[] frames = TrunkFrames(points);
            double[] neck = points[P.Neck];
            double[] chestForward = frames[Chest].X;
            double[] head = points[P.Head];
            double[] neckAxis = HrplVec.Sub(head, neck);
            frames[Neck] = Ended(FrameFrom(neck, neckAxis, chestForward, true), HrplVec.Add(neck, HrplVec.Scale(neckAxis, 0.55)));
            frames[Head] = Ended(FrameFrom(head, neckAxis, chestForward, true), HrplVec.Add(head, HrplVec.Scale(HrplVec.Normalize(neckAxis), _headRadius)));
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                double[] shoulder = points[left ? P.LShoulder : P.RShoulder];
                double[] elbow = points[left ? P.LElbow : P.RElbow];
                double[] hand = points[left ? P.LHand : P.RHand];
                frames[left ? LClavicle : RClavicle] = Ended(FrameFrom(neck, HrplVec.Sub(shoulder, neck), chestForward, true), shoulder);
                HrplBone upper = FrameFrom(shoulder, HrplVec.Sub(elbow, shoulder), chestForward, true);
                frames[left ? LUpperArm : RUpperArm] = Ended(upper, elbow);
                frames[left ? LForearm : RForearm] = Ended(FrameFrom(elbow, HrplVec.Sub(hand, elbow), upper.X, true), hand);
                double[] pelvisForward = frames[Pelvis].X;
                double[] hip = points[left ? P.LHip : P.RHip];
                double[] knee = points[left ? P.LKnee : P.RKnee];
                double[] foot = points[left ? P.LFoot : P.RFoot];
                HrplBone thigh = FrameFrom(hip, HrplVec.Sub(knee, hip), pelvisForward, true);
                frames[left ? LThigh : RThigh] = Ended(thigh, knee);
                HrplBone shin = FrameFrom(knee, HrplVec.Sub(foot, knee), thigh.X, true);
                frames[left ? LShin : RShin] = Ended(shin, foot);
                double[] toes = HrplVec.Normalize(new[] { shin.X[0], 0, shin.X[2] });
                frames[left ? LFoot : RFoot] = Ended(FrameFrom(foot, toes, new double[] { 0, 1, 0 }, true), HrplVec.Add(foot, HrplVec.Scale(toes, 0.16 * _heightM / 1.8)));
            }
            return frames;
        }

        /// <summary>
        /// rig.js coherentFrames: each bone starts from where it was last frame (`previous`), carried to its new direction, and turns towards the
        /// rule's answer by at most `maxTurn` a frame; no previous: the frames as they are. A new array; a bone within its turn is the same frame.
        /// </summary>
        public static HrplBone[] CoherentFrames(HrplBone[] frames, HrplBone[] previous, double maxTurn = MaxTurnPerFrame)
        {
            if (previous == null) return frames;
            var drawn = new HrplBone[frames.Length];
            for (int index = 0; index < frames.Length; index++)
            {
                HrplBone frame = frames[index];
                HrplBone before = index < previous.Length ? previous[index] : null;
                drawn[index] = frame;
                if (before == null) continue;
                // nearly every bone is within its turn: answered with no arrays made
                double? quick = TwistAngle(before, frame);
                if (quick.HasValue && Math.Abs(quick.Value) <= maxTurn) continue;
                double[] carried = HrplVec.Normalize(Swing(before.X, before.Y, frame.Y));
                double angle = JsMath.Atan2(HrplVec.Dot(HrplVec.Cross(carried, frame.X), frame.Y), HrplVec.Dot(carried, frame.X));
                if (Math.Abs(angle) <= maxTurn) continue;
                double turn = Js.Sign(angle) * maxTurn;
                double[] axis = frame.Y;
                double[] x = HrplVec.Normalize(HrplVec.Add(HrplVec.Add(HrplVec.Scale(carried, JsMath.Cos(turn)), HrplVec.Scale(HrplVec.Cross(axis, carried), JsMath.Sin(turn))), HrplVec.Scale(axis, HrplVec.Dot(axis, carried) * (1 - JsMath.Cos(turn)))));
                drawn[index] = frame.With(x, HrplVec.Cross(x, frame.Y));
            }
            return drawn;
        }

        // ---- the producer's path: the same frames, made by value and written into frames already made (no array a frame) -------------------

        private static HrplHf EndedF(HrplHf frame, HrplHv end)
        {
            frame.End = end;
            return frame;
        }

        /// <summary>rig.js frameFrom, by value.</summary>
        private static HrplHf FrameFromF(HrplHv origin, HrplHv along, HrplHv reference, bool referenceIsForward)
        {
            HrplHv y = along.Normalize();
            HrplHv reference2 = reference.Sub(y.Scale(reference.Dot(y)));
            if (reference2.Length() < 1e-6) reference2 = Math.Abs(y.Y) < 0.9 ? new HrplHv(0, 1, 0) : new HrplHv(1, 0, 0);
            reference2 = reference2.Normalize();
            if (referenceIsForward) return new HrplHf { Origin = origin, X = reference2, Y = y, Z = reference2.Cross(y) };
            HrplHv x = y.Cross(reference2);
            return new HrplHf { Origin = origin, X = x, Y = y, Z = reference2 };
        }

        /// <summary>rig.js swing, by value.</summary>
        private static HrplHv SwingF(HrplHv v, HrplHv a, HrplHv b)
        {
            double cos = Js.Max(-1, Js.Min(1, a.Dot(b)));
            HrplHv axis = a.Cross(b);
            double sin = axis.Length();
            if (sin < 1e-8)
            {
                if (cos > 0) return v;
                axis = a.Cross(Math.Abs(a.X) < 0.9 ? new HrplHv(1, 0, 0) : new HrplHv(0, 1, 0)).Normalize();
                sin = 0;
            }
            else axis = axis.Scale(1 / sin);
            return v.Scale(cos).Add(axis.Cross(v).Scale(sin)).Add(axis.Scale(axis.Dot(v) * (1 - cos)));
        }

        private static HrplHv FromLocalAxesF(HrplHf frame, HrplHv v) => frame.X.Scale(v.X).Add(frame.Y.Scale(v.Y)).Add(frame.Z.Scale(v.Z));

        private HrplHf SwungFrameF(HrplHf parent, int bone, HrplHv origin, HrplHv along)
        {
            HrplHv y = along.Normalize();
            HrplHv restY = FromLocalAxesF(parent, _ry[bone]);
            HrplHv x = SwingF(FromLocalAxesF(parent, _rx[bone]), restY, y).Normalize();
            return new HrplHf { Origin = origin, X = x, Y = y, Z = x.Cross(y) };
        }

        private static HrplHv TurnF(HrplHv v, HrplHv axis, double angle)
        {
            double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
            return v.Scale(cos).Add(axis.Cross(v).Scale(sin)).Add(axis.Scale(axis.Dot(v) * (1 - cos)));
        }

        private HrplHf HingedFrameF(HrplHf parent, int bone, HrplHv origin, HrplHv along)
        {
            HrplHv y = along.Normalize();
            HrplHv axis = parent.Z;
            HrplHv inPlane = y.Sub(axis.Scale(y.Dot(axis)));
            if (inPlane.Length() < 1e-6) return SwungFrameF(parent, bone, origin, along);
            HrplHv restY = FromLocalAxesF(parent, _ry[bone]);
            HrplHv restInPlane = restY.Sub(axis.Scale(restY.Dot(axis))).Normalize();
            HrplHv bent = inPlane.Normalize();
            double angle = JsMath.Atan2(restInPlane.Cross(bent).Dot(axis), restInPlane.Dot(bent));
            HrplHv turnedY = TurnF(restY, axis, angle);
            HrplHv x = SwingF(TurnF(FromLocalAxesF(parent, _rx[bone]), axis, angle), turnedY.Normalize(), y).Normalize();
            return new HrplHf { Origin = origin, X = x, Y = y, Z = x.Cross(y) };
        }

        private HrplHf FootFrameF(HrplHf shin, int bone, HrplHv foot)
        {
            HrplHf rigid = SwungFrameF(shin, bone, foot, FromLocalAxesF(shin, _ry[bone]));
            double standing = Js.Min(1, Js.Max(0, (Math.Abs(shin.Y.Y) - 0.5) / 0.35));
            HrplHv flattened = rigid.Y.Sub(new HrplHv(0, 1, 0).Scale(rigid.Y.Y * standing));
            HrplHv toes = flattened.Length() > 1e-6 ? flattened.Normalize() : rigid.Y;
            HrplHv up = rigid.X.Scale(1 - standing).Add(new HrplHv(0, 1, 0).Scale(standing)).Normalize();
            return EndedF(FrameFromF(foot, toes, up, true), foot.Add(toes.Scale(0.16 * _heightM / 1.8)));
        }

        /// <summary>
        /// <see cref="BoneFrames"/> for the particles <paramref name="x"/> (indexed by P, three numbers each), written into <paramref name="bones"/>, which
        /// holds one frame per bone with its five arrays made: every number the arrays' path makes, bit for bit, the arrays reused.
        /// </summary>
        public void BoneFramesInto(IReadOnlyList<double> x, HrplBone[] bones)
        {
            HrplHv[] p = _points;
            // (the world's own X is a double[]: read straight, not through the interface, which Mono does not inline)
            if (x is double[] xs) for (int i = 0; i < 15; i++) p[i] = new HrplHv(xs[i * 3], xs[i * 3 + 1], xs[i * 3 + 2]);
            else for (int i = 0; i < 15; i++) p[i] = new HrplHv(x[i * 3], x[i * 3 + 1], x[i * 3 + 2]);
            HrplHf[] f = _made;
            HrplHv pelvis = p[P.Pelvis];
            HrplHv trunk = p[P.Neck].Sub(pelvis);
            HrplHv hipLeft = p[P.LHip].Sub(p[P.RHip]);
            HrplHv shoulderLeft = p[P.LShoulder].Sub(p[P.RShoulder]);
            HrplHv spineAt = pelvis.Add(trunk.Scale(SpineSplit0)), chestAt = pelvis.Add(trunk.Scale(SpineSplit1));
            f[Pelvis] = EndedF(FrameFromF(pelvis, trunk, hipLeft.Normalize().Add(shoulderLeft.Normalize().Scale(0.5)), false), spineAt);
            f[Spine] = EndedF(FrameFromF(spineAt, trunk, hipLeft.Normalize().Add(shoulderLeft.Normalize()), false), chestAt);
            f[Chest] = EndedF(FrameFromF(chestAt, trunk, shoulderLeft, false), p[P.Neck]);
            HrplHv head = p[P.Head];
            HrplHv neck = p[P.Neck];
            HrplHv neckAxis = head.Sub(neck);
            f[Neck] = EndedF(SwungFrameF(f[Chest], Neck, neck, neckAxis), neck.Add(neckAxis.Scale(0.55)));
            f[Head] = EndedF(SwungFrameF(f[Neck], Head, head, neckAxis), head.Add(neckAxis.Normalize().Scale(_headRadius)));
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                HrplHv shoulder = p[left ? P.LShoulder : P.RShoulder];
                HrplHv elbow = p[left ? P.LElbow : P.RElbow];
                HrplHv hand = p[left ? P.LHand : P.RHand];
                int clavicle = left ? LClavicle : RClavicle, upperArm = left ? LUpperArm : RUpperArm, forearm = left ? LForearm : RForearm;
                f[clavicle] = EndedF(SwungFrameF(f[Chest], clavicle, neck, shoulder.Sub(neck)), shoulder);
                f[upperArm] = EndedF(SwungFrameF(f[Chest], upperArm, shoulder, elbow.Sub(shoulder)), elbow);
                f[forearm] = EndedF(HingedFrameF(f[upperArm], forearm, elbow, hand.Sub(elbow)), hand);
                HrplHv hip = p[left ? P.LHip : P.RHip];
                HrplHv knee = p[left ? P.LKnee : P.RKnee];
                HrplHv foot = p[left ? P.LFoot : P.RFoot];
                int thighBone = left ? LThigh : RThigh, shinBone = left ? LShin : RShin, footBone = left ? LFoot : RFoot;
                HrplHf thigh = SwungFrameF(f[Pelvis], thighBone, hip, knee.Sub(hip));
                f[thighBone] = EndedF(thigh, knee);
                HrplHf shin = HingedFrameF(thigh, shinBone, knee, foot.Sub(knee));
                f[shinBone] = EndedF(shin, foot);
                f[footBone] = FootFrameF(shin, footBone, foot);
            }
            for (int i = 0; i < Bones; i++)
            {
                HrplBone bone = bones[i];
                f[i].Origin.To(bone.Origin);
                f[i].X.To(bone.X);
                f[i].Y.To(bone.Y);
                f[i].Z.To(bone.Z);
                f[i].End.To(bone.End);
            }
        }

        /// <summary>A set of frames for <see cref="BoneFramesInto"/>: each bone with its five arrays.</summary>
        public static HrplBone[] NewFrames()
        {
            var bones = new HrplBone[Bones];
            for (int i = 0; i < Bones; i++) bones[i] = new HrplBone { Origin = new double[3], X = new double[3], Y = new double[3], Z = new double[3], End = new double[3] };
            return bones;
        }

        /// <summary><see cref="CoherentFrames"/> in place: the frames given (made by <see cref="BoneFramesInto"/>) are the frames drawn, a bone turned too far having its x and z replaced.</summary>
        public static bool CoherentInPlace(HrplBone[] frames, HrplBone[] previous, double maxTurn = MaxTurnPerFrame)
        {
            bool turned = false;
            if (previous == null) return turned;
            for (int index = 0; index < frames.Length; index++)
            {
                HrplBone frame = frames[index];
                HrplBone before = index < previous.Length ? previous[index] : null;
                if (before == null) continue;
                double? quick = TwistAngle(before, frame);
                if (quick.HasValue && Math.Abs(quick.Value) <= maxTurn) continue;
                // (by value: the same operations in the same order as the arrays' path, which CoherentFrames keeps)
                HrplHv frameY = HrplHv.Of(frame.Y), frameX = HrplHv.Of(frame.X);
                HrplHv carried = SwingF(HrplHv.Of(before.X), HrplHv.Of(before.Y), frameY).Normalize();
                double angle = JsMath.Atan2(carried.Cross(frameX).Dot(frameY), carried.Dot(frameX));
                if (Math.Abs(angle) <= maxTurn) continue;
                double turn = Js.Sign(angle) * maxTurn;
                HrplHv x = TurnF(carried, frameY, turn).Normalize();
                x.To(frame.X);
                x.Cross(frameY).To(frame.Z);
                turned = true;
            }
            return turned;
        }

        /// <summary>rig.js twistAngle: the new x's turn about its y from the old x carried over; null where the swing is degenerate.</summary>
        private static double? TwistAngle(HrplBone before, HrplBone frame)
        {
            double ax = before.Y[0], ay = before.Y[1], az = before.Y[2];
            double bx = frame.Y[0], by = frame.Y[1], bz = frame.Y[2];
            double cos = Js.Max(-1, Js.Min(1, ax * bx + ay * by + az * bz));
            double kx = ay * bz - az * by;
            double ky = az * bx - ax * bz;
            double kz = ax * by - ay * bx;
            double sin = JsMath.Sqrt(kx * kx + ky * ky + kz * kz);
            if (sin < 1e-8) return null;
            kx /= sin;
            ky /= sin;
            kz /= sin;
            double vx = before.X[0], vy = before.X[1], vz = before.X[2];
            double along = (kx * vx + ky * vy + kz * vz) * (1 - cos);
            double cx = vx * cos + (ky * vz - kz * vy) * sin + kx * along;
            double cy = vy * cos + (kz * vx - kx * vz) * sin + ky * along;
            double cz = vz * cos + (kx * vy - ky * vx) * sin + kz * along;
            double length = Js.Or(JsMath.Sqrt(cx * cx + cy * cy + cz * cz), 1);
            cx /= length;
            cy /= length;
            cz /= length;
            double fx = frame.X[0], fy = frame.X[1], fz = frame.X[2];
            double across = (cy * fz - cz * fy) * bx + (cz * fx - cx * fz) * by + (cx * fy - cy * fx) * bz;
            return JsMath.Atan2(across, cx * fx + cy * fy + cz * fz);
        }
    }

    /// <summary>hrpl.mjs armsChannels and what it reaches of weaponview.js updateArms (the file's header lists it).</summary>
    public static class HrplArms
    {
        /// <summary>weaponview.js EDGE: below `leadsFrom` (m/s of the tip's sweep) a polearm's edge hangs down, past `leadsFully` it leads; it turns with `turnSeconds`.</summary>
        public const double EdgeLeadsFrom = 2, EdgeLeadsFully = 6, EdgeTurnSeconds = 0.03;

        private static int HandOf(string main) => main == "l" ? P.LHand : main == "r" ? P.RHand : throw new ArgumentException("arms: a weapon's hand " + main);

        private static int ForearmOf(string main) => main == "l" ? HrplRig.LForearm : main == "r" ? HrplRig.RForearm : throw new ArgumentException("arms: a weapon's hand " + main);

        /// <summary>
        /// hrpl.mjs:335-337: his bones' frames now (boneFrames of his particles, carried from those last drawn unless stale), kept as the frames
        /// drawn; then updateArms' matrices for the bout's time. The state is his drawing's between frames (the producer's).
        /// </summary>
        public static HrplArmsMatrices Update(IBoutView bout, IFighterView man, HrplArmsState state)
        {
            IReadOnlyList<double> x = man.Joints;
            state.Rig = state.Rig ?? new HrplRig(man.Rig);
            // (His particles the very numbers they were when the frames last drawn were made, those frames being what the rule made of them: the frames
            // are the same again, and drawn against themselves no bone turns: nothing to make.)
            if (!(state.SettledJoints != null && x is double[] same && SameBits(same, state.SettledJoints)))
            {
                HrplBone[] made = state.Spare();
                state.Rig.BoneFramesInto(x, made);
                bool turned = HrplRig.CoherentInPlace(made, state.Stale ? null : state.Frames);
                state.Frames = made;
                state.Stale = false;
                state.SettledJoints = !turned && x is double[] kept && AllDirected(made) ? Settled(kept, state.SettledJoints) : null;
            }
            double time = bout.Time;
            HrplArmsMatrices matrices = state.Matrices;
            matrices.Main = DrawHeld(man, state, state.Main, man.MainHeld, time);
            // (a second blade in the off hand: drawn the same way, in its own hand; with none held, its drawing goes)
            matrices.Off = DrawHeld(man, state, state.Second, man.OffHeld, time);
            matrices.Shield = DrawShield(bout, man, state.ShieldMatrix);
            return matrices;
        }

        /// <summary>Every bone's y is a unit vector, and its x a finite one (so a bone drawn against itself is within its turn: no zero axis to swing about).</summary>
        private static bool AllDirected(HrplBone[] frames)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                double[] y = frames[i].Y, x = frames[i].X;
                double along = y[0] * y[0] + y[1] * y[1] + y[2] * y[2], across = x[0] * x[0] + x[1] * x[1] + x[2] * x[2];
                if (!(along > 0.5 && along < 2) || !(across < 2)) return false;
            }
            return true;
        }

        private static bool SameBits(double[] a, double[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (BitConverter.DoubleToInt64Bits(a[i]) != BitConverter.DoubleToInt64Bits(b[i])) return false;
            return true;
        }

        /// <summary>A copy of the particles to compare with next frame (into <paramref name="into"/> if there is one), or null when one is not a finite number.</summary>
        private static double[] Settled(double[] x, double[] into)
        {
            for (int i = 0; i < x.Length; i++) if (double.IsNaN(x[i]) || double.IsInfinity(x[i])) return null;
            if (into == null || into.Length != x.Length) into = new double[x.Length];
            Array.Copy(x, into, x.Length);
            return into;
        }

        /// <summary>weaponview.js drawHeld's matrix (:2350-2381) for a weapon in the hand, or null for none (its drawing gone).</summary>
        private static double[] DrawHeld(IFighterView man, HrplArmsState state, HrplArmsSlot slot, IHeldView weapon, double time)
        {
            if (weapon == null || !weapon.InHand) return null;
            IReadOnlyList<double> x = man.Joints;
            int handAt = HandOf(weapon.Hand) * 3;
            double handX = x[handAt], handY = x[handAt + 1], handZ = x[handAt + 2];
            if (weapon.Along == null) throw new InvalidOperationException("arms: a weapon in the hand with no dir (weaponview.js toVector(weapon.dir) throws)");
            HrplV3 along = HrplV3.Of(weapon.Along).Normalize();
            IWieldView wield = weapon.Wield;
            HrplV3 edge;
            if (wield.Bow && wield.Facing != null)
            {
                // the bow's back to the mark
                HrplV3 facing = HrplV3.Of(wield.Facing);
                edge = facing.Sub(along.MultiplyScalar(HrplV3.Of(wield.Facing).Dot(along)));
                if (edge.LengthSq() < 1e-6) edge = new HrplV3(1, 0, 0);
                edge = edge.Normalize();
            }
            else if (wield.EdgeUp)
            {
                // sights up: the top of the gun to the sky
                edge = new HrplV3(0, 1, 0).Sub(along.MultiplyScalar(along.Y));
                if (edge.LengthSq() < 1e-6) edge = new HrplV3(1, 0, 0);
                edge = edge.Normalize();
            }
            else if (wield.EdgeLeads) edge = LeadingEdge(slot, weapon, along, time);
            else
            {
                // the edge turned the way the forearm's front faces
                HrplBone forearm = state.Frames[ForearmOf(weapon.Hand)];
                HrplV3 front = HrplV3.Of(forearm.X);
                edge = front.Sub(along.MultiplyScalar(front.Dot(along)));
                if (edge.LengthSq() < 1e-6) edge = new HrplV3(0, 1, 0).Cross(along);
                edge = edge.Normalize();
            }
            HrplV3 flat = along.Cross(edge);
            // (a staff held where the hands now have it, either end leading: drawn as listed, moved along and turned to that grip)
            HeldGrip? grip = wield.Grip;
            if (grip.HasValue)
            {
                HrplV3 endA = grip.Value.Flipped ? along.Negate() : along;
                double shift = grip.Value.Shift;
                return Basis(slot.Matrix, endA.Cross(edge), endA, edge, handX + endA.X * shift, handY + endA.Y * shift, handZ + endA.Z * shift);
            }
            return Basis(slot.Matrix, flat, along, edge, handX, handY, handZ);
        }

        /// <summary>Matrix4 makeBasis(x, y, z) then setPosition: column-major elements.</summary>
        private static double[] Basis(double[] into, HrplV3 xAxis, HrplV3 yAxis, HrplV3 zAxis, double px, double py, double pz)
        {
            into[0] = xAxis.X; into[1] = xAxis.Y; into[2] = xAxis.Z; into[3] = 0;
            into[4] = yAxis.X; into[5] = yAxis.Y; into[6] = yAxis.Z; into[7] = 0;
            into[8] = zAxis.X; into[9] = zAxis.Y; into[10] = zAxis.Z; into[11] = 0;
            into[12] = px; into[13] = py; into[14] = pz; into[15] = 1;
            return into;
        }

        /// <summary>
        /// weaponview.js leadingEdge: a polearm's edge, hanging down at rest and leading as the blade's own sweep quickens, turned toward that at a
        /// rate (EDGE.turnSeconds) from where it was last drawn (the slot's edge and its time, kept between frames).
        /// </summary>
        private static HrplV3 LeadingEdge(HrplArmsSlot slot, IHeldView weapon, HrplV3 along, double now)
        {
            HrplV3 Across(HrplV3 vector) => vector.Sub(along.MultiplyScalar(vector.Dot(along)));
            HrplV3 down = Across(new HrplV3(0, -1, 0));
            if (down.LengthSq() < 1e-8) down = new HrplV3(0, 1, 0).Cross(along);
            down = down.Normalize();
            HrplV3 sweep = Across(HrplV3.Of(weapon.Wield.Spin).Cross(along).MultiplyScalar(weapon.Length ?? double.NaN));
            double share = Js.Max(0, Js.Min(1, (sweep.Length() - EdgeLeadsFrom) / (EdgeLeadsFully - EdgeLeadsFrom)));
            double lead = share * share * (3 - 2 * share);
            HrplV3 wanted = down.MultiplyScalar(1 - lead);
            if (lead > 0) wanted = wanted.AddScaledVector(sweep.Normalize(), lead);
            if (wanted.LengthSq() < 1e-8) wanted = down;
            wanted = wanted.Normalize();
            double elapsed = !slot.EdgeAt.HasValue ? double.PositiveInfinity : Js.Max(0, now - slot.EdgeAt.Value);
            slot.EdgeAt = now;
            // (no edge yet: the wanted one itself, normalised again as `arms.edge = edge.normalize()` does to the same object)
            HrplV3 edge = slot.Edge != null ? Across(HrplV3.Of(slot.Edge).Lerp(wanted, 1 - JsMath.Exp(-elapsed / EdgeTurnSeconds))) : wanted;
            if (edge.LengthSq() < 1e-8) edge = wanted;
            edge = edge.Normalize();
            slot.Edge = new[] { edge.X, edge.Y, edge.Z };
            return edge;
        }

        /// <summary>weaponview.js drawMounted's shield (:2609-2614): makeBasis(across, upright, facing) at the disc's centre, facing its normal as given; null with no shield.</summary>
        private static double[] DrawShield(IBoutView bout, IFighterView man, double[] into)
        {
            if (man.ShieldWorn == null) return null;
            ShieldFace disc = bout.ShieldFaceOf(man);
            HrplV3 facing = HrplV3.Of(disc.Normal);
            HrplV3 up = new HrplV3(0, 1, 0);
            HrplV3 across = up.Cross(facing).Normalize();
            HrplV3 upright = facing.Cross(across).Normalize();
            return Basis(into, across, upright, facing, disc.Centre[0], disc.Centre[1], disc.Centre[2]);
        }

        /// <summary>
        /// hrpl.mjs armsChannels' 22 from the matrices: each weapon's origin, its y and z axes (elements 12-14, 4-6, 8-10), or none held its origin
        /// at the right hand and six zeros; the shield's facing (8-10) and its table index + 1 (shieldIndex: the table grows), or four zeros.
        /// </summary>
        public static double[] Channels(IBoutView bout, HrplFrameState frameState, int index, HrplArmsMatrices matrices)
        {
            IFighterView man = bout.Men[index];
            IReadOnlyList<double> x = man.Joints;
            var channel = new List<double>(HrplFrames.ArmsChannels);
            foreach (double[] matrix in new[] { matrices.Main, matrices.Off }) // js-for-of
            {
                if (matrix == null)
                {
                    for (int axis = 0; axis < 3; axis++) channel.Add(HrplFrames.Quantise(x[P.RHand * 3 + axis]));
                    for (int i = 0; i < 6; i++) channel.Add(0);
                    continue;
                }
                foreach (int at in new[] { 12, 13, 14, 4, 5, 6, 8, 9, 10 }) channel.Add(HrplFrames.Quantise(matrix[at])); // js-for-of
            }
            if (man.ShieldWorn != null && matrices.Shield != null)
            {
                foreach (int at in new[] { 8, 9, 10 }) channel.Add(HrplFrames.Quantise(matrices.Shield[at])); // js-for-of
                channel.Add(HrplFrames.ShieldIndex(bout, frameState, index));
            }
            else for (int i = 0; i < 4; i++) channel.Add(0);
            return channel.ToArray();
        }

        /// <summary><see cref="Channels"/> written into <paramref name="dest"/> from <paramref name="at"/> (the same 22 numbers, no list); returns 22.</summary>
        public static int ChannelsInto(IBoutView bout, HrplFrameState frameState, int index, HrplArmsMatrices matrices, double[] dest, int at)
        {
            IFighterView man = bout.Men[index];
            IReadOnlyList<double> x = man.Joints;
            int n = at;
            for (int slot = 0; slot < 2; slot++)
            {
                double[] matrix = slot == 0 ? matrices.Main : matrices.Off;
                if (matrix == null)
                {
                    for (int axis = 0; axis < 3; axis++) dest[n++] = HrplFrames.Quantise(x[P.RHand * 3 + axis]);
                    for (int i = 0; i < 6; i++) dest[n++] = 0;
                    continue;
                }
                // (elements 12-14, 4-6, 8-10)
                for (int k = 0; k < 3; k++) dest[n++] = HrplFrames.Quantise(matrix[12 + k]);
                for (int k = 0; k < 3; k++) dest[n++] = HrplFrames.Quantise(matrix[4 + k]);
                for (int k = 0; k < 3; k++) dest[n++] = HrplFrames.Quantise(matrix[8 + k]);
            }
            if (man.ShieldWorn != null && matrices.Shield != null)
            {
                for (int k = 0; k < 3; k++) dest[n++] = HrplFrames.Quantise(matrices.Shield[8 + k]);
                dest[n++] = HrplFrames.ShieldIndex(bout, frameState, index);
            }
            else for (int i = 0; i < 4; i++) dest[n++] = 0;
            return n - at;
        }
    }
}
