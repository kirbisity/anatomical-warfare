using System;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A bone's frame: origin and axes (x forward, y along the bone, z = x × y), and the far end of its segment.</summary>
    public struct BoneFrame
    {
        public D3 Origin, X, Y, Z, End;
    }

    /// <summary>
    /// The rig of src/rig.js, ported line for line: bones laid over the 15 particles, each bone's frame computed from particle positions
    /// alone by the same rule in the bind pose and every frame after (<see cref="BoneFrames"/>), carried frame to frame so a limb never
    /// flips about its own length (<see cref="CoherentFrames"/>). Frames are written into the caller's arrays: nothing is allocated per frame.
    /// </summary>
    public sealed class Rig
    {
        /// <summary>rig.js BONES, in order.</summary>
        public const int Pelvis = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, LClavicle = 5, LUpperArm = 6, LForearm = 7,
            RClavicle = 8, RUpperArm = 9, RForearm = 10, LThigh = 11, LShin = 12, LFoot = 13, RThigh = 14, RShin = 15, RFoot = 16;
        public const int BoneCount = 17;

        /// <summary>rig.js RIG.maxTurnPerFrame (rad).</summary>
        public const double MaxTurnPerFrame = 0.45;

        // rig.js SPINE_SPLIT
        private const double SpineSplit0 = 0.36, SpineSplit1 = 0.68;

        /// <summary>rig.js BONES' names (for messages).</summary>
        public static readonly string[] Names =
        {
            "pelvis", "spine", "chest", "neck", "head", "lClavicle", "lUpperArm", "lForearm", "rClavicle", "rUpperArm", "rForearm",
            "lThigh", "lShin", "lFoot", "rThigh", "rShin", "rFoot",
        };

        /// <summary>A limb bone's side (bodymesh.js SIDE): 1 left, -1 right, 0 the trunk's.</summary>
        public static readonly int[] Side = { 0, 0, 0, 0, 0, 1, 1, 1, -1, -1, -1, 1, 1, 1, -1, -1, -1 };

        private readonly double _headRadius, _heightM, _ankleM;
        // bindRelations: each child bone's y and x in its parent's axes at the bind pose (index by the child bone; unused for the trunk's three)
        private readonly D3[] _relationY = new D3[BoneCount], _relationX = new D3[BoneCount];

        /// <summary>The man's rig: his bind pose's relations (rig.js bindRelations, from fixedReferenceFrames of bindPoints).</summary>
        public Rig(BodyRecord body)
        {
            _headRadius = body.Lengths[BodyRecord.HeadRadius];
            _heightM = body.HeightM;
            _ankleM = body.Lengths[BodyRecord.Ankle];
            var points = BindPoints(body);
            var frames = new BoneFrame[BoneCount];
            FixedReferenceFrames(points, frames);
            Relate(frames, Neck, Chest); Relate(frames, Head, Neck);
            Relate(frames, LClavicle, Chest); Relate(frames, LUpperArm, Chest); Relate(frames, LForearm, LUpperArm);
            Relate(frames, RClavicle, Chest); Relate(frames, RUpperArm, Chest); Relate(frames, RForearm, RUpperArm);
            Relate(frames, LThigh, Pelvis); Relate(frames, LShin, LThigh); Relate(frames, LFoot, LShin);
            Relate(frames, RThigh, Pelvis); Relate(frames, RShin, RThigh); Relate(frames, RFoot, RShin);
        }

        private void Relate(BoneFrame[] frames, int bone, int parent)
        {
            _relationY[bone] = ToLocalAxes(frames[parent], frames[bone].Y);
            _relationX[bone] = ToLocalAxes(frames[parent], frames[bone].X);
        }

        // ---- the bind pose

        /// <summary>rig.js bindPoints: a neutral A-pose for binding the skin (standing straight, arms 25° out), indexed by <see cref="P"/>.</summary>
        public static D3[] BindPoints(BodyRecord body)
        {
            double[] L = body.Lengths;
            double H = body.HeightM;
            var points = new D3[P.Count];
            double hipY = L[BodyRecord.Ankle] + L[BodyRecord.Shank] + L[BodyRecord.Thigh];
            points[P.Pelvis] = new D3(0, hipY, 0);
            points[P.Neck] = new D3(0, hipY + L[BodyRecord.Trunk], 0);
            points[P.Head] = new D3(0.012 * H, hipY + L[BodyRecord.Trunk] + L[BodyRecord.NeckToHead], 0);
            double armAngle = (25 * Math.PI) / 180;
            for (int s = 0; s < 2; s++)
            {
                double sign = s == 0 ? 1 : -1;
                bool left = s == 0;
                points[left ? P.LHip : P.RHip] = new D3(0, hipY, (sign * L[BodyRecord.HipSpan]) / 2);
                points[left ? P.LKnee : P.RKnee] = new D3(0.005, hipY - L[BodyRecord.Thigh], (sign * L[BodyRecord.HipSpan]) / 2);
                points[left ? P.LFoot : P.RFoot] = new D3(0, L[BodyRecord.Ankle], (sign * L[BodyRecord.HipSpan]) / 2);
                var shoulder = new D3(0, hipY + L[BodyRecord.Trunk] - 0.025 * H, (sign * L[BodyRecord.ShoulderSpan]) / 2);
                points[left ? P.LShoulder : P.RShoulder] = shoulder;
                var down = new D3(0, -JsMath.Cos(armAngle), sign * JsMath.Sin(armAngle));
                points[left ? P.LElbow : P.RElbow] = D3.Add(shoulder, D3.Scale(down, L[BodyRecord.UpperArm]));
                points[left ? P.LHand : P.RHand] = D3.Add(shoulder, D3.Scale(down, L[BodyRecord.UpperArm] + L[BodyRecord.ForearmToFist]));
            }
            return points;
        }

        // ---- frames

        private static BoneFrame FrameFrom(in D3 origin, in D3 along, in D3 reference, bool referenceIsForward)
        {
            D3 y = D3.Normalize(along);
            D3 reference2 = D3.Sub(reference, D3.Scale(y, D3.Dot(reference, y)));
            if (D3.Length(reference2) < 1e-6) reference2 = Math.Abs(y.Y) < 0.9 ? D3.UnitY : D3.UnitX;
            reference2 = D3.Normalize(reference2);
            if (referenceIsForward) return new BoneFrame { Origin = origin, X = reference2, Y = y, Z = D3.Cross(reference2, y) };
            D3 x = D3.Cross(y, reference2);
            return new BoneFrame { Origin = origin, X = x, Y = y, Z = reference2 };
        }

        /// <summary>rig.js swing: v rotated by the smallest rotation that takes unit vector a onto unit vector b.</summary>
        private static D3 Swing(in D3 v, in D3 a, in D3 b)
        {
            double cos = Math.Max(-1, Math.Min(1, D3.Dot(a, b)));
            D3 axis = D3.Cross(a, b);
            double sin = D3.Length(axis);
            if (sin < 1e-8)
            {
                if (cos > 0) return v;
                // exactly reversed: any axis across a will do
                axis = D3.Normalize(D3.Cross(a, Math.Abs(a.X) < 0.9 ? D3.UnitX : D3.UnitY));
                sin = 0;
            }
            else axis = D3.Scale(axis, 1 / sin);
            return D3.Add(D3.Add(D3.Scale(v, cos), D3.Scale(D3.Cross(axis, v), sin)), D3.Scale(axis, D3.Dot(axis, v) * (1 - cos)));
        }

        private static D3 ToLocalAxes(in BoneFrame frame, in D3 v) => new D3(D3.Dot(v, frame.X), D3.Dot(v, frame.Y), D3.Dot(v, frame.Z));

        private static D3 FromLocalAxes(in BoneFrame frame, in D3 v) =>
            D3.Add(D3.Add(D3.Scale(frame.X, v.X), D3.Scale(frame.Y, v.Y)), D3.Scale(frame.Z, v.Z));

        /// <summary>rig.js swungFrame: a child bone's frame from its parent's, swung to point from origin along <paramref name="along"/>.</summary>
        private BoneFrame SwungFrame(in BoneFrame parent, int bone, in D3 origin, in D3 along)
        {
            D3 y = D3.Normalize(along);
            D3 restY = FromLocalAxes(parent, _relationY[bone]);
            D3 x = D3.Normalize(Swing(FromLocalAxes(parent, _relationX[bone]), restY, y));
            return new BoneFrame { Origin = origin, X = x, Y = y, Z = D3.Cross(x, y) };
        }

        /// <summary>rig.js hingedFrame: a hinge's child (shin, forearm) turned about the parent's z by the bend, then swung by what is left.</summary>
        private BoneFrame HingedFrame(in BoneFrame parent, int bone, in D3 origin, in D3 along)
        {
            D3 y = D3.Normalize(along);
            D3 axis = parent.Z;
            D3 inPlane = D3.Sub(y, D3.Scale(axis, D3.Dot(y, axis)));
            if (D3.Length(inPlane) < 1e-6) return SwungFrame(parent, bone, origin, along);
            D3 restY = FromLocalAxes(parent, _relationY[bone]);
            D3 restInPlane = D3.Normalize(D3.Sub(restY, D3.Scale(axis, D3.Dot(restY, axis))));
            D3 bent = D3.Normalize(inPlane);
            double angle = JsMath.Atan2(D3.Dot(D3.Cross(restInPlane, bent), axis), D3.Dot(restInPlane, bent));
            double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
            D3 turnedY = Turn(restY, axis, cos, sin);
            D3 x = D3.Normalize(Swing(Turn(FromLocalAxes(parent, _relationX[bone]), axis, cos, sin), D3.Normalize(turnedY), y));
            return new BoneFrame { Origin = origin, X = x, Y = y, Z = D3.Cross(x, y) };
        }

        private static D3 Turn(in D3 v, in D3 axis, double cos, double sin) =>
            D3.Add(D3.Add(D3.Scale(v, cos), D3.Scale(D3.Cross(axis, v), sin)), D3.Scale(axis, D3.Dot(axis, v) * (1 - cos)));

        /// <summary>
        /// An upper arm turned about its own length till its elbow's hinge lies across the plane the arm is bent in. Swung from the chest the shortest way, as rig.js has it, an arm brought across the
        /// body bent sideways out of its own elbow: the crook of the sleeve and the wing of the plate over it faced the front. An arm nearly straight has no plane, and keeps the swing's.
        /// </summary>
        private static BoneFrame Rolled(in BoneFrame arm, in D3 forearm)
        {
            if (!RollOn) return arm;
            D3 across = D3.Cross(D3.Normalize(forearm), arm.Y);
            double bent = D3.Length(across), share = Math.Max(0, Math.Min(1, (bent - 0.15) / 0.35));
            if (share <= 0) return arm;
            share = share * share * (3 - 2 * share);
            across = D3.Scale(across, 1 / bent);
            double angle = Math.Max(-RollMost, Math.Min(RollMost, JsMath.Atan2(D3.Dot(D3.Cross(arm.Z, across), arm.Y), D3.Dot(arm.Z, across)))) * share;
            double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
            return new BoneFrame { Origin = arm.Origin, End = arm.End, X = D3.Normalize(Turn(arm.X, arm.Y, cos, sin)), Y = arm.Y, Z = D3.Normalize(Turn(arm.Z, arm.Y, cos, sin)) };
        }

        /// <summary>How far (rad) an upper arm turns about its own length from the swing: past it the forearm leans out of its hinge.</summary>
        private const double RollMost = 1.9;
        /// <summary>(a measure, <c>-hacsNoRoll</c>) Off: every upper arm as the swing leaves it.</summary>
        public static bool RollOn = true;

        /// <summary>rig.js boneFrames: the bone frames for particle positions (indexed by <see cref="P"/>), into <paramref name="frames"/> (17).</summary>
        /// <param name="floor">The floor he stands on (the height at x, z for one at y; NaN: none): his feet roll on it (<see cref="FootRoll"/>). Null: they are kept level.</param>
        public void BoneFrames(D3[] points, BoneFrame[] frames, Func<double, double, double, double> floor = null)
        {
            TrunkFrames(points, frames);
            D3 head = points[P.Head], neck = points[P.Neck];
            D3 neckAxis = D3.Sub(head, neck);
            BoneFrame f = SwungFrame(frames[Chest], Neck, neck, neckAxis);
            f.End = D3.Add(neck, D3.Scale(neckAxis, 0.55));
            frames[Neck] = f;
            f = SwungFrame(frames[Neck], Head, head, neckAxis);
            f.End = D3.Add(head, D3.Scale(D3.Normalize(neckAxis), _headRadius));
            frames[Head] = f;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                D3 shoulder = points[left ? P.LShoulder : P.RShoulder];
                D3 elbow = points[left ? P.LElbow : P.RElbow];
                D3 hand = points[left ? P.LHand : P.RHand];
                int clavicle = left ? LClavicle : RClavicle, upperArm = left ? LUpperArm : RUpperArm, forearm = left ? LForearm : RForearm;
                f = SwungFrame(frames[Chest], clavicle, neck, D3.Sub(shoulder, neck));
                f.End = shoulder;
                frames[clavicle] = f;
                f = Rolled(SwungFrame(frames[Chest], upperArm, shoulder, D3.Sub(elbow, shoulder)), D3.Sub(hand, elbow));
                f.End = elbow;
                frames[upperArm] = f;
                f = HingedFrame(frames[upperArm], forearm, elbow, D3.Sub(hand, elbow));
                f.End = hand;
                frames[forearm] = f;
                D3 hip = points[left ? P.LHip : P.RHip];
                D3 knee = points[left ? P.LKnee : P.RKnee];
                D3 foot = points[left ? P.LFoot : P.RFoot];
                int thighBone = left ? LThigh : RThigh, shinBone = left ? LShin : RShin, footBone = left ? LFoot : RFoot;
                BoneFrame thigh = SwungFrame(frames[Pelvis], thighBone, hip, D3.Sub(knee, hip));
                thigh.End = knee;
                frames[thighBone] = thigh;
                BoneFrame shin = HingedFrame(thigh, shinBone, knee, D3.Sub(foot, knee));
                shin.End = foot;
                frames[shinBone] = shin;
                frames[footBone] = FootFrame(shin, footBone, foot);
                if (floor != null) FootRoll.Turn(ref frames[footBone], shin, _ankleM, _heightM, floor);
            }
        }

        /// <summary>rig.js trunkFrames: pelvis, spine and chest, along the trunk, sideways by the hips and shoulders.</summary>
        private static void TrunkFrames(D3[] points, BoneFrame[] frames)
        {
            D3 pelvis = points[P.Pelvis];
            D3 trunk = D3.Sub(points[P.Neck], pelvis);
            D3 hipLeft = D3.Sub(points[P.LHip], points[P.RHip]);
            D3 shoulderLeft = D3.Sub(points[P.LShoulder], points[P.RShoulder]);
            BoneFrame f = FrameFrom(pelvis, trunk, D3.Add(D3.Normalize(hipLeft), D3.Scale(D3.Normalize(shoulderLeft), 0.5)), false);
            f.End = D3.Add(pelvis, D3.Scale(trunk, SpineSplit0));
            frames[Pelvis] = f;
            f = FrameFrom(D3.Add(pelvis, D3.Scale(trunk, SpineSplit0)), trunk, D3.Add(D3.Normalize(hipLeft), D3.Normalize(shoulderLeft)), false);
            f.End = D3.Add(pelvis, D3.Scale(trunk, SpineSplit1));
            frames[Spine] = f;
            f = FrameFrom(D3.Add(pelvis, D3.Scale(trunk, SpineSplit1)), trunk, shoulderLeft, false);
            f.End = points[P.Neck];
            frames[Chest] = f;
        }

        /// <summary>rig.js footFrame: level on the ground while the shin stands; carried rigidly with the shin as it tips towards lying flat.</summary>
        private BoneFrame FootFrame(in BoneFrame shin, int bone, in D3 foot)
        {
            BoneFrame rigid = SwungFrame(shin, bone, foot, FromLocalAxes(shin, _relationY[bone]));
            double standing = Math.Min(1, Math.Max(0, (Math.Abs(shin.Y.Y) - 0.5) / 0.35));
            D3 flattened = D3.Sub(rigid.Y, D3.Scale(D3.UnitY, rigid.Y.Y * standing));
            D3 toes = D3.Length(flattened) > 1e-6 ? D3.Normalize(flattened) : rigid.Y;
            D3 up = D3.Normalize(D3.Add(D3.Scale(rigid.X, 1 - standing), D3.Scale(D3.UnitY, standing)));
            BoneFrame f = FrameFrom(foot, toes, up, true);
            f.End = D3.Add(foot, D3.Scale(toes, 0.16 * _heightM / 1.8));
            return f;
        }

        /// <summary>rig.js fixedReferenceFrames: the original rule, a fixed reference per bone, used once on the bind pose.</summary>
        private void FixedReferenceFrames(D3[] points, BoneFrame[] frames)
        {
            TrunkFrames(points, frames);
            D3 neck = points[P.Neck];
            D3 chestForward = frames[Chest].X;
            D3 head = points[P.Head];
            D3 neckAxis = D3.Sub(head, neck);
            BoneFrame f = FrameFrom(neck, neckAxis, chestForward, true);
            f.End = D3.Add(neck, D3.Scale(neckAxis, 0.55));
            frames[Neck] = f;
            f = FrameFrom(head, neckAxis, chestForward, true);
            f.End = D3.Add(head, D3.Scale(D3.Normalize(neckAxis), _headRadius));
            frames[Head] = f;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                D3 shoulder = points[left ? P.LShoulder : P.RShoulder];
                D3 elbow = points[left ? P.LElbow : P.RElbow];
                D3 hand = points[left ? P.LHand : P.RHand];
                f = FrameFrom(neck, D3.Sub(shoulder, neck), chestForward, true);
                f.End = shoulder;
                frames[left ? LClavicle : RClavicle] = f;
                BoneFrame upper = FrameFrom(shoulder, D3.Sub(elbow, shoulder), chestForward, true);
                upper.End = elbow;
                frames[left ? LUpperArm : RUpperArm] = upper;
                f = FrameFrom(elbow, D3.Sub(hand, elbow), upper.X, true);
                f.End = hand;
                frames[left ? LForearm : RForearm] = f;
                D3 pelvisForward = frames[Pelvis].X;
                D3 hip = points[left ? P.LHip : P.RHip];
                D3 knee = points[left ? P.LKnee : P.RKnee];
                D3 foot = points[left ? P.LFoot : P.RFoot];
                BoneFrame thigh = FrameFrom(hip, D3.Sub(knee, hip), pelvisForward, true);
                thigh.End = knee;
                frames[left ? LThigh : RThigh] = thigh;
                BoneFrame shin = FrameFrom(knee, D3.Sub(foot, knee), thigh.X, true);
                shin.End = foot;
                frames[left ? LShin : RShin] = shin;
                D3 toes = D3.Normalize(new D3(shin.X.X, 0, shin.X.Z));
                f = FrameFrom(foot, toes, D3.UnitY, true);
                f.End = D3.Add(foot, D3.Scale(toes, 0.16 * _heightM / 1.8));
                frames[left ? LFoot : RFoot] = f;
            }
        }

        // ---- frame to frame

        /// <summary>
        /// rig.js coherentFrames, in place: each bone of <paramref name="frames"/> (this frame's, from <see cref="BoneFrames"/>) starts from where
        /// it was in <paramref name="previous"/> (last frame's as drawn), and turns about its own length towards the rule's answer by at most
        /// <paramref name="maxTurn"/>. A null <paramref name="previous"/> (the first frame) leaves them as they are.
        /// </summary>
        public static void CoherentFrames(BoneFrame[] frames, BoneFrame[] previous, double maxTurn = MaxTurnPerFrame)
        {
            if (previous == null) return;
            for (int index = 0; index < BoneCount; index++)
            {
                BoneFrame before = previous[index];
                BoneFrame frame = frames[index];
                // nearly every bone is within its turn: answered with no vectors made
                double quick = TwistAngle(before, frame, out bool defined);
                if (defined && Math.Abs(quick) <= maxTurn) continue;
                D3 carried = D3.Normalize(Swing(before.X, before.Y, frame.Y));
                double angle = JsMath.Atan2(D3.Dot(D3.Cross(carried, frame.X), frame.Y), D3.Dot(carried, frame.X));
                if (Math.Abs(angle) <= maxTurn) continue;
                double turn = Math.Sign(angle) * maxTurn;
                D3 axis = frame.Y;
                D3 x = D3.Normalize(D3.Add(D3.Add(D3.Scale(carried, JsMath.Cos(turn)), D3.Scale(D3.Cross(axis, carried), JsMath.Sin(turn))), D3.Scale(axis, D3.Dot(axis, carried) * (1 - JsMath.Cos(turn)))));
                frame.X = x;
                frame.Z = D3.Cross(x, frame.Y);
                frames[index] = frame;
            }
        }

        /// <summary>rig.js twistAngle: how far the new x is turned about its y from the old x carried over; undefined where the swing is degenerate.</summary>
        private static double TwistAngle(in BoneFrame before, in BoneFrame frame, out bool defined)
        {
            double ax = before.Y.X, ay = before.Y.Y, az = before.Y.Z;
            double bx = frame.Y.X, by = frame.Y.Y, bz = frame.Y.Z;
            double cos = Math.Max(-1, Math.Min(1, ax * bx + ay * by + az * bz));
            double kx = ay * bz - az * by;
            double ky = az * bx - ax * bz;
            double kz = ax * by - ay * bx;
            double sin = Math.Sqrt(kx * kx + ky * ky + kz * kz);
            if (sin < 1e-8) { defined = false; return 0; }
            kx /= sin;
            ky /= sin;
            kz /= sin;
            double vx = before.X.X, vy = before.X.Y, vz = before.X.Z;
            double along = (kx * vx + ky * vy + kz * vz) * (1 - cos);
            double cx = vx * cos + (ky * vz - kz * vy) * sin + kx * along;
            double cy = vy * cos + (kz * vx - kx * vz) * sin + ky * along;
            double cz = vz * cos + (kx * vy - ky * vx) * sin + kz * along;
            double length = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            if (length == 0 || double.IsNaN(length)) length = 1;
            cx /= length;
            cy /= length;
            cz /= length;
            double fx = frame.X.X, fy = frame.X.Y, fz = frame.X.Z;
            double across = (cy * fz - cz * fy) * bx + (cz * fx - cx * fz) * by + (cx * fy - cy * fx) * bz;
            defined = true;
            return JsMath.Atan2(across, cx * fx + cy * fy + cz * fz);
        }

        /// <summary>rig.js frameMatrix: the column-major 4×4 (three.js order) of a frame, into <paramref name="m"/> at <paramref name="at"/>.</summary>
        public static void FrameMatrix(in BoneFrame frame, double[] m, int at = 0)
        {
            m[at + 0] = frame.X.X; m[at + 1] = frame.X.Y; m[at + 2] = frame.X.Z; m[at + 3] = 0;
            m[at + 4] = frame.Y.X; m[at + 5] = frame.Y.Y; m[at + 6] = frame.Y.Z; m[at + 7] = 0;
            m[at + 8] = frame.Z.X; m[at + 9] = frame.Z.Y; m[at + 10] = frame.Z.Z; m[at + 11] = 0;
            m[at + 12] = frame.Origin.X; m[at + 13] = frame.Origin.Y; m[at + 14] = frame.Origin.Z; m[at + 15] = 1;
        }
    }
}
