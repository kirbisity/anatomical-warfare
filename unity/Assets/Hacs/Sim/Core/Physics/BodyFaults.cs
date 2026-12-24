// How far a body is from what a body can be: a limb's bone in his own trunk, in his head or in another limb; a joint past its range; a part under the
// floor. A measure only (the bench and the light test read it; the solver holds the same limits through Body/BodyVolume.cs and Body/Anatomy.cs): it
// changes nothing, and nothing in the fight reads it. All of it 0 for a body within its limits.
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public struct BodyFault
    {
        /// <summary>How deep (m) an arm's bone (upper arm, forearm) and a leg's (thigh, shin) lies in the trunk: the capsule's skin under the trunk's.</summary>
        public double ArmInTrunk, LegInTrunk;
        /// <summary>The arm bone that is deepest (0 left upper, 1 right upper, 2 left forearm, 3 right forearm), and where round the trunk it is (rad: 0 before him, + to his left).</summary>
        public int ArmBone;
        public double ArmSide;
        /// <summary>A forearm in his own head, and a limb's bone in another limb's (m).</summary>
        public double ArmInHead, LimbInLimb;
        /// <summary>Folded tighter than the joint folds (rad).</summary>
        public double ElbowFold, KneeFold;
        /// <summary>Bent the wrong way: the joint on the wrong side of the line from the limb's root to its end, past the allowance (m).</summary>
        public double ElbowBack, KneeBack;
        /// <summary>The upper arm behind the trunk past the shoulder's range, and across the midline past it (rad).</summary>
        public double ShoulderBehind, ShoulderAcross;
        /// <summary>The thigh past the hip's range (rad).</summary>
        public double Hip;
        /// <summary>A limb turned about its upper bone past its range (rad).</summary>
        public double ArmTwist, LegTwist;
        /// <summary>The head past the neck's range, and the shoulders turned against the hips (rad, the whole turn).</summary>
        public double Neck, SpineTwist;
        /// <summary>The head past the neck's range (rad past it; Body/Anatomy.cs NeckReach).</summary>
        public double NeckOver;
        /// <summary>A part or a bone's middle under the floor (m).</summary>
        public double BelowGround;
    }

    public static class BodyFaults
    {
        // A limb's turn about its upper bone past its range (rad), counted as the solver counts it: a limb barely bent has no turn to speak of.
        private static double Twist(Tables t, TrunkAxes axes, string kind, string side, double[] root, double[] middle, double[] end)
        {
            LimbTurn turn = Joints.LimbTwist(t, axes, kind, side, root, middle, end);
            if (turn == null) return 0;
            double from = t.Config.World.LimbTwist.From;
            double bent = System.Math.Max(0, System.Math.Min(1, (turn.Bend - from) / from));
            return System.Math.Abs(Joints.TwistExcess(t, kind, turn)) * bent;
        }

        private static double Segments(double[] x, int a, int b, int c, int d)
        {
            // The least distance between the segments a-b and c-d (Ericson, Real-Time Collision Detection 5.1.9).
            double d1x = x[b * 3] - x[a * 3], d1y = x[b * 3 + 1] - x[a * 3 + 1], d1z = x[b * 3 + 2] - x[a * 3 + 2];
            double d2x = x[d * 3] - x[c * 3], d2y = x[d * 3 + 1] - x[c * 3 + 1], d2z = x[d * 3 + 2] - x[c * 3 + 2];
            double rx = x[a * 3] - x[c * 3], ry = x[a * 3 + 1] - x[c * 3 + 1], rz = x[a * 3 + 2] - x[c * 3 + 2];
            double aa = d1x * d1x + d1y * d1y + d1z * d1z, ee = d2x * d2x + d2y * d2y + d2z * d2z, f = d2x * rx + d2y * ry + d2z * rz;
            double s, t;
            if (aa < 1e-12 && ee < 1e-12) { s = 0; t = 0; }
            else if (aa < 1e-12) { s = 0; t = Clamp(f / ee); }
            else
            {
                double c1 = d1x * rx + d1y * ry + d1z * rz;
                if (ee < 1e-12) { t = 0; s = Clamp(-c1 / aa); }
                else
                {
                    double b1 = d1x * d2x + d1y * d2y + d1z * d2z, denom = aa * ee - b1 * b1;
                    s = denom > 1e-12 ? Clamp((b1 * f - c1 * ee) / denom) : 0;
                    t = (b1 * s + f) / ee;
                    if (t < 0) { t = 0; s = Clamp(-c1 / aa); }
                    else if (t > 1) { t = 1; s = Clamp((b1 - c1) / aa); }
                }
            }
            double px = rx + d1x * s - d2x * t, py = ry + d1y * s - d2y * t, pz = rz + d1z * s - d2z * t;
            return System.Math.Sqrt(px * px + py * py + pz * pz);
        }

        private static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static double Angle(double[] x, int a, int b, int c)
        {
            double ux = x[a * 3] - x[b * 3], uy = x[a * 3 + 1] - x[b * 3 + 1], uz = x[a * 3 + 2] - x[b * 3 + 2];
            double vx = x[c * 3] - x[b * 3], vy = x[c * 3 + 1] - x[b * 3 + 1], vz = x[c * 3 + 2] - x[b * 3 + 2];
            double size = System.Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz));
            return size < 1e-12 ? System.Math.PI : System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, (ux * vx + uy * vy + uz * vz) / size)));
        }

        private static double[] Point(double[] x, int i) => new[] { x[i * 3], x[i * 3 + 1], x[i * 3 + 2] };

        // Hinge's bend (Solver.Hinge): the middle joint's offset from the root-end line along its bending side.
        private static double Bend(double[] x, int root, int middle, int end, double[] side)
        {
            double dx = x[end * 3] - x[root * 3], dy = x[end * 3 + 1] - x[root * 3 + 1], dz = x[end * 3 + 2] - x[root * 3 + 2];
            double length = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 1e-9) return 0;
            dx /= length; dy /= length; dz /= length;
            double mx = x[middle * 3] - x[root * 3], my = x[middle * 3 + 1] - x[root * 3 + 1], mz = x[middle * 3 + 2] - x[root * 3 + 2];
            double along = mx * dx + my * dy + mz * dz;
            return (mx - dx * along) * side[0] + (my - dy * along) * side[1] + (mz - dz * along) * side[2];
        }

        /// <summary>The body's faults now; false for a body with no volume (a machine, a beast) or no trunk to speak of. Allocates: a measure, not a step.</summary>
        public static bool Measure(World world, Fighter fighter, out BodyFault fault)
        {
            fault = default;
            BodyVolume volume = BodyVolume.Of(fighter.Body);
            double[] x = fighter.X;
            if (volume == null || !SpineFrame.From(x, out SpineFrame frame)) return false;
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            Lengths L = fighter.Body.Lengths;
            // ---- the limbs' bones in the trunk ----
            for (int bone = 0; bone < 8; bone++)
            {
                bool arm = bone < 4, upper = bone % 4 < 2, left = bone % 2 == 0;
                int a = arm ? (upper ? (left ? P.LShoulder : P.RShoulder) : (left ? P.LElbow : P.RElbow)) : (upper ? (left ? P.LHip : P.RHip) : (left ? P.LKnee : P.RKnee));
                int b = arm ? (upper ? (left ? P.LElbow : P.RElbow) : (left ? P.LHand : P.RHand)) : (upper ? (left ? P.LKnee : P.RKnee) : (left ? P.LFoot : P.RFoot));
                double r = arm ? (upper ? volume.UpperArm : volume.Forearm) : (upper ? volume.Thigh : volume.Shank);
                double from = upper ? (arm ? BodyVolume.UpperArmFrom : BodyVolume.ThighFrom) : 0;
                if (!volume.Deepest(frame, arm, r, x[a * 3], x[a * 3 + 1], x[a * 3 + 2], x[b * 3], x[b * 3 + 1], x[b * 3 + 2], from, out TrunkContact c)) continue;
                c.Normal(out double across, out double fore);
                double depth = c.Exit(across, fore);
                if (arm && depth > fault.ArmInTrunk) { fault.ArmInTrunk = depth; fault.ArmBone = bone; fault.ArmSide = System.Math.Atan2(c.Across / c.Wide, c.Fore / c.Deep); }
                if (!arm && depth > fault.LegInTrunk) fault.LegInTrunk = depth;
            }
            // ---- a forearm in the head; a bone in another limb's ----
            double head = L.HeadRadius;
            fault.ArmInHead = System.Math.Max(0, System.Math.Max(head + volume.Forearm - Segments(x, P.LElbow, P.LHand, P.Head, P.Head), head + volume.Forearm - Segments(x, P.RElbow, P.RHand, P.Head, P.Head)));
            double limbs = 0;
            limbs = System.Math.Max(limbs, 2 * volume.Forearm - Segments(x, P.LElbow, P.LHand, P.RElbow, P.RHand));
            limbs = System.Math.Max(limbs, 2 * volume.Shank - Segments(x, P.LKnee, P.LFoot, P.RKnee, P.RFoot));
            for (int at = 0; at < 2; at++)
            {
                int elbow = at == 0 ? P.LElbow : P.RElbow, hand = at == 0 ? P.LHand : P.RHand, knee = at == 0 ? P.LKnee : P.RKnee, foot = at == 0 ? P.LFoot : P.RFoot;
                int otherShoulder = at == 0 ? P.RShoulder : P.LShoulder, otherElbow = at == 0 ? P.RElbow : P.LElbow, otherHip = at == 0 ? P.RHip : P.LHip, otherKnee = at == 0 ? P.RKnee : P.LKnee;
                limbs = System.Math.Max(limbs, volume.Forearm + volume.UpperArm - Segments(x, elbow, hand, otherShoulder, otherElbow));
                limbs = System.Math.Max(limbs, volume.Shank + volume.Thigh - Segments(x, knee, foot, otherHip, otherKnee));
                for (int leg = 0; leg < 2; leg++)
                {
                    int hip = leg == 0 ? P.LHip : P.RHip, k = leg == 0 ? P.LKnee : P.RKnee, f = leg == 0 ? P.LFoot : P.RFoot;
                    limbs = System.Math.Max(limbs, volume.Forearm + volume.Thigh - Segments(x, elbow, hand, hip, k));
                    limbs = System.Math.Max(limbs, volume.Forearm + volume.Shank - Segments(x, elbow, hand, k, f));
                }
            }
            fault.LimbInLimb = limbs;
            // ---- the joints ----
            double[] pelvis = Point(x, P.Pelvis), neck = Point(x, P.Neck);
            TrunkAxes shoulders = Joints.TrunkAxes(pelvis, neck, Point(x, P.LShoulder), Point(x, P.RShoulder));
            TrunkAxes hips = Joints.TrunkAxes(pelvis, neck, Point(x, P.LHip), Point(x, P.RHip));
            CfgWorldJointShoulder range = Joints.ShoulderRangeOf(t, fighter.Body);
            double[] trunkUp = V3.Normalize(V3.Sub(neck, pelvis));
            double[] across2 = V3.Sub(Point(x, P.LHip), Point(x, P.RHip));
            double[] forwardRaw = V3.Cross(trunkUp, across2);
            bool hinge = V3.Length(forwardRaw) > 0.3 * V3.Length(across2);
            double[] forward = V3.Normalize(forwardRaw);
            double[] leftward = V3.Normalize(V3.Sub(Point(x, P.LShoulder), Point(x, P.RShoulder)));
            for (int at = 0; at < 2; at++)
            {
                string side = at == 0 ? "l" : "r";
                double sign = at == 0 ? 1 : -1;
                int shoulder = at == 0 ? P.LShoulder : P.RShoulder, elbow = at == 0 ? P.LElbow : P.RElbow, hand = at == 0 ? P.LHand : P.RHand;
                int hip = at == 0 ? P.LHip : P.RHip, knee = at == 0 ? P.LKnee : P.RKnee, foot = at == 0 ? P.LFoot : P.RFoot;
                bool elbowBroken = fighter.Broken != null && fighter.Broken.Contains(side + "Elbow"), kneeBroken = fighter.Broken != null && fighter.Broken.Contains(side + "Knee");
                bool hipBroken = fighter.Broken != null && fighter.Broken.Contains(side + "Hip");
                if (!elbowBroken) fault.ElbowFold = System.Math.Max(fault.ElbowFold, Anatomy.ElbowFold - Angle(x, shoulder, elbow, hand));
                if (!kneeBroken) fault.KneeFold = System.Math.Max(fault.KneeFold, Anatomy.KneeFold - Angle(x, hip, knee, foot));
                if (hinge)
                {
                    bool weaponArm = fighter.Intent?.WeaponArms != null && fighter.Intent.WeaponArms.Contains(side);
                    double[] elbowSide = V3.Normalize(V3.Add(V3.Add(V3.Scale(forward, weaponArm ? 0.15 : -0.4), V3.Scale(trunkUp, -1)), V3.Scale(leftward, 0.5 * sign)));
                    if (!elbowBroken) fault.ElbowBack = System.Math.Max(fault.ElbowBack, -W.Joint.StraightAllowance - Bend(x, shoulder, elbow, hand, elbowSide));
                    if (!kneeBroken && !(fighter.RunPose > 0)) fault.KneeBack = System.Math.Max(fault.KneeBack, -W.Joint.StraightAllowance - Bend(x, hip, knee, foot, forward));
                }
                if (shoulders != null)
                {
                    double[] upper = V3.Sub(Point(x, elbow), Point(x, shoulder));
                    double length = V3.Length(upper);
                    if (length > 1e-6)
                    {
                        double elevation = System.Math.Asin(System.Math.Max(-1, System.Math.Min(1, V3.Dot(upper, shoulders.Up) / length)));
                        fault.ShoulderBehind = System.Math.Max(fault.ShoulderBehind, Joints.ShoulderExcess(shoulders, range, Point(x, shoulder), Point(x, elbow)));
                        double acrossAngle = System.Math.Asin(System.Math.Max(-1, System.Math.Min(1, -sign * V3.Dot(upper, shoulders.Left) / length)));
                        fault.ShoulderAcross = System.Math.Max(fault.ShoulderAcross, acrossAngle - Anatomy.ShoulderAcrossLimit(elevation));
                    }
                    if (!elbowBroken) fault.ArmTwist = System.Math.Max(fault.ArmTwist, Twist(t, shoulders, "arm", side, Point(x, shoulder), Point(x, elbow), Point(x, hand)));
                }
                if (hips != null)
                {
                    double[] thigh = V3.Sub(Point(x, knee), Point(x, hip));
                    double length = V3.Length(thigh);
                    if (length > 1e-6 && !hipBroken)
                    {
                        double down = -V3.Dot(thigh, hips.Up) / length, fore = V3.Dot(thigh, hips.Forward) / length, outward = sign * V3.Dot(thigh, hips.Left) / length;
                        fault.Hip = System.Math.Max(fault.Hip, System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, down))) - Anatomy.HipReach(fore, outward));
                    }
                    if (!kneeBroken) fault.LegTwist = System.Math.Max(fault.LegTwist, Twist(t, hips, "leg", side, Point(x, hip), Point(x, knee), Point(x, foot)));
                }
            }
            fault.ElbowFold = System.Math.Max(0, fault.ElbowFold);
            fault.KneeFold = System.Math.Max(0, fault.KneeFold);
            fault.ElbowBack = System.Math.Max(0, fault.ElbowBack);
            fault.KneeBack = System.Math.Max(0, fault.KneeBack);
            fault.ShoulderAcross = System.Math.Max(0, fault.ShoulderAcross);
            fault.Hip = System.Math.Max(0, fault.Hip);
            if (fighter.Broken == null || !fighter.Broken.Contains("neck"))
            {
                double[] headWay = V3.Sub(Point(x, P.Head), neck);
                double length = V3.Length(headWay);
                if (length > 1e-6)
                {
                    fault.Neck = System.Math.Acos(System.Math.Max(-1, System.Math.Min(1, V3.Dot(headWay, trunkUp) / length)));
                    double[] ahead = V3.Cross(trunkUp, leftward);
                    fault.NeckOver = System.Math.Max(0, fault.Neck - Anatomy.NeckReach(V3.Dot(headWay, ahead), V3.Dot(headWay, leftward)));
                }
            }
            if (shoulders != null && hips != null)
                fault.SpineTwist = System.Math.Abs(System.Math.Atan2(V3.Dot(V3.Cross(hips.Left, shoulders.Left), trunkUp), V3.Dot(hips.Left, shoulders.Left)));
            // ---- under the floor ----
            double below = 0;
            for (int i = 0; i < P.Count; i++)
                below = System.Math.Max(below, GroundContact.FloorUnder(t.Config, world.Arena, x[i * 3 + 2], x[i * 3], x[i * 3 + 1], world.Memo) + fighter.Radius[i] - x[i * 3 + 1]);
            for (int bone = 0; bone < 8; bone++)
            {
                bool arm = bone < 4, upper = bone % 4 < 2, left = bone % 2 == 0;
                int a = arm ? (upper ? (left ? P.LShoulder : P.RShoulder) : (left ? P.LElbow : P.RElbow)) : (upper ? (left ? P.LHip : P.RHip) : (left ? P.LKnee : P.RKnee));
                int b = arm ? (upper ? (left ? P.LElbow : P.RElbow) : (left ? P.LHand : P.RHand)) : (upper ? (left ? P.LKnee : P.RKnee) : (left ? P.LFoot : P.RFoot));
                double mx = (x[a * 3] + x[b * 3]) / 2, my = (x[a * 3 + 1] + x[b * 3 + 1]) / 2, mz = (x[a * 3 + 2] + x[b * 3 + 2]) / 2;
                below = System.Math.Max(below, GroundContact.FloorUnder(t.Config, world.Arena, mz, mx, my, world.Memo) + System.Math.Min(fighter.Radius[a], fighter.Radius[b]) - my);
            }
            fault.BelowGround = below;
            return true;
        }
    }
}
